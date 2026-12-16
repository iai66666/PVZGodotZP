using System.Linq;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>
/// r42 zombie visual-root contract. Source Zombie::UpdateReanim (FUN_0052C310 / GetDrawPos
/// FUN_0052D9E0) draws the body reanim overlay at world (mPosX+15, mPosY-8) at scale 1 while
/// logical state and every hit rectangle stay relative to raw mPos. All 33 zombie actor data
/// entries carry visualRootOffset=(15,-8); plants carry none.
/// </summary>
public class ZombieVisualRootR42Tests
{
    private static ActorCatalog Catalog => ActorCatalog.LoadEmbedded();

    [Fact]
    public void All33Zombies_DeclareSourceVisualRootOffset_PlantsCarryNone()
    {
        var zombies = Catalog.Zombies;
        Assert.Equal(33, zombies.Count);
        for (var i = 0; i < zombies.Count; i++)
        {
            var zombie = zombies[i];
            Assert.Equal($"Z_{i + 1:00}", zombie.Id);
            Assert.NotNull(zombie.VisualRootOffset);
            Assert.Equal(15f, zombie.VisualRootOffset!.X);
            Assert.Equal(-8f, zombie.VisualRootOffset.Y);
            Assert.False(string.IsNullOrWhiteSpace(zombie.VisualRootOffset.Evidence));
            Assert.Equal(15f, zombie.VisualRootOffsetX);
            Assert.Equal(-8f, zombie.VisualRootOffsetY);
        }

        foreach (var plant in Catalog.Plants)
        {
            Assert.Null(plant.VisualRootOffset);
            Assert.Equal(0f, plant.VisualRootOffsetX);
            Assert.Equal(0f, plant.VisualRootOffsetY);
        }
    }

    [Fact]
    public void Z01_GroundShadowState520_40_ResolvesToOriginalWorldTopLeft543_132()
    {
        var z01 = Catalog.Zombies[0];
        Assert.Equal(8f, z01.Shadow!.OffsetX);
        Assert.Equal(100f, z01.Shadow.OffsetY);
        // Raw logical state (520,40): body root = (535,32), shadow TL = (543,132).
        Assert.Equal(535f, 520f + z01.VisualRootOffsetX);
        Assert.Equal(32f, 40f + z01.VisualRootOffsetY);
        Assert.Equal(543f, z01.GroundShadowWorldX(520f));
        Assert.Equal(132f, z01.GroundShadowWorldY(40f));
        // Hit rectangles stay on raw mPos: source ZombieRect = mPos + (36,0,42x115).
        Assert.Equal(36f, SeedChooserLayout.PreviewZombieHitOffsetX);
        Assert.Equal(0f, SeedChooserLayout.PreviewZombieHitOffsetY);
        Assert.Equal(42f, SeedChooserLayout.PreviewZombieHitWidth);
        Assert.Equal(115f, SeedChooserLayout.PreviewZombieHitHeight);
    }

    [Fact]
    public void AllZombieGroundShadows_ResolveFromStatePlusVisualRootPlusActorLocalOffset()
    {
        var shadowed = Catalog.Zombies.Where(z => z.Shadow is not null).ToList();
        // r54 adds the two generic Dancer/Backup shadows (Z_09/Z_10 shadow=(8,100), ground layer).
        Assert.Equal(7, shadowed.Count);
        foreach (var zombie in shadowed)
        {
            var shadow = zombie.Shadow!;
            Assert.Equal("ground", shadow.Layer);
            Assert.Equal(520f + 15f + shadow.OffsetX, zombie.GroundShadowWorldX(520f));
            Assert.Equal(40f - 8f + shadow.OffsetY, zombie.GroundShadowWorldY(40f));
        }

        // Z_01..Z_04 normal branch: source world TL = mPos+(23,92).
        foreach (var zombie in shadowed.Where(z => z.LegacyId is not ("POLE_VAULTING_ZOMBIE" or "DANCING_ZOMBIE" or "BACKUP_DANCER")))
        {
            Assert.Equal(23f, 15f + zombie.Shadow!.OffsetX);
            Assert.Equal(92f, -8f + zombie.Shadow.OffsetY);
        }
        // Dancer/Backup mScaleZombie=.8: DrawShadow scales by .8 and shifts X by .8*20-20 = -4.
        foreach (var zombie in shadowed.Where(z => z.LegacyId is "DANCING_ZOMBIE" or "BACKUP_DANCER"))
        {
            Assert.Equal(4f, zombie.Shadow!.OffsetX);
            Assert.Equal(100f, zombie.Shadow.OffsetY);
            Assert.Equal(0.8f, zombie.Shadow.ScaleX, 4);
            Assert.Equal(0.8f, zombie.Shadow.ScaleY, 4);
            Assert.Equal(19f, 15f + zombie.Shadow.OffsetX);
            Assert.Equal(92f, -8f + zombie.Shadow.OffsetY);
        }
        // Z_05 pole vaulter special branch: source world TL = mPos+(36,103).
        var pole = Catalog.Zombies.Single(z => z.LegacyId == "POLE_VAULTING_ZOMBIE");
        Assert.Equal(21f, pole.Shadow!.OffsetX);
        Assert.Equal(111f, pole.Shadow.OffsetY);
        Assert.Equal(36f, 15f + pole.Shadow.OffsetX);
        Assert.Equal(103f, -8f + pole.Shadow.OffsetY);
    }

    [Fact]
    public void ZombieReanimOffsetsStayZero_AndPlantVisualOffsetsAreUntouched()
    {
        foreach (var zombie in Catalog.Zombies.Where(z => z.Reanim is not null))
        {
            Assert.Equal(0f, zombie.Reanim!.OffsetX);
            Assert.Equal(0f, zombie.Reanim.OffsetY);
            // Dancer/Backup carry the original mScaleZombie=0.8; all other zombies are 1:1.
            var scaled = zombie.LegacyId is "DANCING_ZOMBIE" or "BACKUP_DANCER";
            Assert.Equal(scaled ? 0.8f : 1f, zombie.Reanim.ScaleX, 4);
            Assert.Equal(scaled ? 0.8f : 1f, zombie.Reanim.ScaleY, 4);
        }

        // P_05 Potato Mine carries its original reanim-local +12,+12 at scale 0.8; its shadow
        // remains the r41 actor-local (-3,54). The zombie root offset must not leak into plants.
        var mine = Catalog.Plants.Single(p => p.LegacyId == "POTATO_MINE");
        Assert.Equal(12f, mine.Reanim!.OffsetX);
        Assert.Equal(12f, mine.Reanim.OffsetY);
        Assert.Equal(0.8f, mine.Reanim.ScaleX, 3);
        Assert.Equal(-3f, mine.Shadow!.OffsetX);
        Assert.Equal(54f, mine.Shadow.OffsetY);
    }

    [Fact]
    public void BurnDefault_IsRelativeToVisualRoot_SoCharredWorldIsMposPlus22Minus10()
    {
        var z01 = Catalog.Zombies[0];
        var burn = BurnDefinition.Default;
        Assert.Equal(7f, burn.OffsetX);
        Assert.Equal(-2f, burn.OffsetY);
        Assert.Equal(542f, 520f + z01.VisualRootOffsetX + burn.OffsetX);
        Assert.Equal(30f, 40f + z01.VisualRootOffsetY + burn.OffsetY);
    }
}
