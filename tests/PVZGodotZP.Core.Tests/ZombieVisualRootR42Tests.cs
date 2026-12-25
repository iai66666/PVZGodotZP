using System.Linq;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>
/// r42/r60 zombie visual-root contract. Source Zombie::UpdateReanim (FUN_0052C310 / GetDrawPos
/// FUN_0052D9E0) draws the body reanim overlay at base world (mPosX+15, mPosY-8) at scale 1;
/// r60 local type branches: Z_05 pole vaulter (-6,-11) => (9,-19); Z_08 football (0,-16) =>
/// (15,-24). Logical state and every hit rectangle stay relative to raw mPos. All 33 zombie
/// actor data entries carry visualRootOffset; plants carry none (their r60 presentation
/// PlantDrawHeightOffset is a separate draw-only field).
/// Ground shadow offsets are the actor-local source DrawShadow parameter; world parameter =
/// state + visualRootOffset + shadow.Offset. Scale-1 parameter == drawn top-left; for the
/// dancer scale .8 the centre is parameter+(43,18) and top-left=parameter+(8.6,3.6).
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
            var (expectedX, expectedY) = zombie.LegacyId switch
            {
                "POLE_VAULTING_ZOMBIE" => (9f, -19f),
                "FOOTBALL_ZOMBIE" => (15f, -24f),
                // r116 3-6: Zombie::GetDrawPos 5991-5994 ZAMBONI imageOffset +=(68,-23).
                "ZOMBONI" => (83f, -31f),
                // r116 3-6: GetDrawPos 5999-6001 ZOMBIE_BOBSLED mImageOffsetY -= 12.
                "ZOMBIE_BOBSLED_TEAM" => (15f, -20f),
                // W4 r155 Z_19 POGO: GetDrawPos 5981-5983 adds mImageOffsetY += 16 because
                // GetPosYBasedOnRow 8025-8028 subtracts 16; visual root (15, -8+16=8).
                "POGO_ZOMBIE" => (15f, 8f),
                // W4 r160 Z_20 YETI: GetDrawPos 5974-5975 mImageOffsetY -= 20 -> (15,-28).
                "ZOMBIE_YETI" => (15f, -28f),
                // W5 M1 Z_21 BUNGEE: GetDrawPos 6151 mImageOffsetX -= 18 -> (15-18,-8).
                "BUNGEE_ZOMBIE" => (-3f, -8f),
                _ => (15f, -8f),
            };
            Assert.Equal(expectedX, zombie.VisualRootOffset!.X);
            Assert.Equal(expectedY, zombie.VisualRootOffset.Y);
            Assert.False(string.IsNullOrWhiteSpace(zombie.VisualRootOffset.Evidence));
            Assert.Equal(expectedX, zombie.VisualRootOffsetX);
            Assert.Equal(expectedY, zombie.VisualRootOffsetY);
        }

        foreach (var plant in Catalog.Plants)
        {
            Assert.Null(plant.VisualRootOffset);
            Assert.Equal(0f, plant.VisualRootOffsetX);
            Assert.Equal(0f, plant.VisualRootOffsetY);
            // r60: plant height offset is draw-only and never leaks into zombie root data.
            if (plant.PlantDrawHeightOffsetY is { } height)
                Assert.True(float.IsFinite(height));
        }
    }

    [Fact]
    public void Z01_GroundShadowState520_40_ResolvesToOriginalWorldParameter543_132()
    {
        var z01 = Catalog.Zombies[0];
        Assert.Equal(8f, z01.Shadow!.OffsetX);
        Assert.Equal(100f, z01.Shadow.OffsetY);
        // Raw logical state (520,40): body root = (535,32), shadow draw parameter = (543,132).
        // scale 1 => PvzpDrawImageCenterScaledF early path draws from the parameter as top-left.
        Assert.Equal(535f, 520f + z01.VisualRootOffsetX);
        Assert.Equal(32f, 40f + z01.VisualRootOffsetY);
        Assert.Equal(543f, z01.GroundShadowWorldX(520f));
        Assert.Equal(132f, z01.GroundShadowWorldY(40f));
        Assert.Equal((543f, 132f), ShadowGeometry.CenterScaledTopLeft(
            z01.GroundShadowWorldX(520f), z01.GroundShadowWorldY(40f), 86f, 36f, z01.Shadow.ScaleX, z01.Shadow.ScaleY));
        // Hit rectangles stay on raw mPos: source ZombieRect = mPos + (36,0,42x115).
        Assert.Equal(36f, SeedChooserLayout.PreviewZombieHitOffsetX);
        Assert.Equal(0f, SeedChooserLayout.PreviewZombieHitOffsetY);
        Assert.Equal(42f, SeedChooserLayout.PreviewZombieHitWidth);
        Assert.Equal(115f, SeedChooserLayout.PreviewZombieHitHeight);
    }

    [Fact]
    public void AllZombieGroundShadows_ResolveFromStatePlusVisualRootPlusActorLocalParameter()
    {
        var shadowed = Catalog.Zombies.Where(z => z.Shadow is not null).ToList();
        // r60 F11 data completion: Z_06 newspaper, Z_07 screen door, Z_08 football now declare shadows.
        // r122: +Snorkel, +Dolphin Rider (source type-specific DrawShadow branches), -Zamboni
        // (HasShadow false for ZOMBIE_ZAMBONI); W4 4-1 adds Z_16 JACK_IN_THE_BOX_ZOMBIE (ordinary
        // DrawShadow branch) => 14 declared zombie ground shadows. r144 adds Z_11 DUCKY_TUBE
        // (Zombie.cpp 9372-9560: no DUCKY branch, live body reanim => generic +23/+92 shadow)
        // => 15 declared zombie ground shadows.
        Assert.Equal(20, shadowed.Count); // R52 W5: + Z_21 BUNGEE altitude-scaled source shadow; r160: + Z_20 YETI; r155: + Z_19 POGO (r150: + Z_18 DIGGER; r147: + Z_17 BALLOON)
        foreach (var zombie in shadowed)
        {
            var shadow = zombie.Shadow!;
            Assert.Equal("ground", shadow.Layer);
            Assert.Equal("plantshadow.png", shadow.Texture);
            Assert.Equal("plantshadow2.png", shadow.NightTexture);
            Assert.Equal(520f + zombie.VisualRootOffsetX + shadow.OffsetX, zombie.GroundShadowWorldX(520f));
            Assert.Equal(40f + zombie.VisualRootOffsetY + shadow.OffsetY, zombie.GroundShadowWorldY(40f));
        }

        // Generic reanimation branch Z_01..Z_04 + screen-door Z_07 (GOTY Zombie.cpp:9506-9516):
        // world parameter = mPos+(23,92); actor-local (8,100) with visualRootOffset (15,-8).
        foreach (var zombie in shadowed.Where(z => z.Id is "Z_01" or "Z_02" or "Z_03" or "Z_04" or "Z_07" or "Z_11"))
        {
            Assert.Equal(new[] { 8f, 100f }, new[] { zombie.Shadow!.OffsetX, zombie.Shadow.OffsetY });
            Assert.Equal(23f, 15f + zombie.Shadow.OffsetX);
            Assert.Equal(92f, -8f + zombie.Shadow.OffsetY);
            Assert.Equal(1f, zombie.Shadow.ScaleX);
        }

        // Z_05 pole vaulter: local GetDrawPos (-6,-11) => visualRootOffset (9,-19); the existing
        // shadow actor-local (21,111) is kept and now resolves to source world parameter (30,92).
        var pole = Catalog.Zombies.Single(z => z.LegacyId == "POLE_VAULTING_ZOMBIE");
        Assert.Equal(new[] { 9f, -19f }, new[] { pole.VisualRootOffsetX, pole.VisualRootOffsetY });
        Assert.Equal(21f, pole.Shadow!.OffsetX);
        Assert.Equal(111f, pole.Shadow.OffsetY);
        Assert.Equal(30f, pole.GroundShadowWorldX(0f));
        Assert.Equal(92f, pole.GroundShadowWorldY(0f));

        // Z_06 newspaper: forward source parameter world mPos+(29,96); visualRootOffset (15,-8).
        var paper = Catalog.Zombies.Single(z => z.LegacyId == "NEWSPAPER_ZOMBIE");
        Assert.Equal(14f, paper.Shadow!.OffsetX);
        Assert.Equal(104f, paper.Shadow.OffsetY);
        Assert.Equal(29f, paper.GroundShadowWorldX(0f));
        Assert.Equal(96f, paper.GroundShadowWorldY(0f));
        Assert.Equal(1f, paper.Shadow.ScaleX);

        // Z_08 football: GetDrawPos -16Y => visualRootOffset (15,-24); type shadow +20+21*scale X,
        // +16 Y => source world parameter mPos+(41,92); actor-local (26,116).
        var football = Catalog.Zombies.Single(z => z.LegacyId == "FOOTBALL_ZOMBIE");
        Assert.Equal(new[] { 15f, -24f }, new[] { football.VisualRootOffsetX, football.VisualRootOffsetY });
        Assert.Equal(26f, football.Shadow!.OffsetX);
        Assert.Equal(116f, football.Shadow.OffsetY);
        Assert.Equal(41f, football.GroundShadowWorldX(0f));
        Assert.Equal(92f, football.GroundShadowWorldY(0f));
        Assert.Equal(1f, football.Shadow.ScaleX);

        // Z_09/Z_10 dancers: original mScaleZombie=.8; r94 product override raises the displayed
        // body/shadow scale to .9 for user preference. Source parameter world stays mPos+(19,92),
        // actor-local (4,100). PvzpDrawImageCenterScaledF keeps centre at parameter+(43,18):
        // top-left adds (43,18)*(1-.9)=(4.3,1.8); drawn size 86*.9 x 36*.9.
        foreach (var zombie in shadowed.Where(z => z.LegacyId is "DANCING_ZOMBIE" or "BACKUP_DANCER"))
        {
            Assert.Equal(4f, zombie.Shadow!.OffsetX);
            Assert.Equal(100f, zombie.Shadow.OffsetY);
            Assert.Equal(0.9f, zombie.Shadow.ScaleX, 4);
            Assert.Equal(0.9f, zombie.Shadow.ScaleY, 4);
            Assert.Equal(19f, zombie.GroundShadowWorldX(0f));
            Assert.Equal(92f, zombie.GroundShadowWorldY(0f));
            var (left, top) = ShadowGeometry.CenterScaledTopLeft(19f, 92f, 86f, 36f, 0.9f, 0.9f);
            Assert.Equal(23.3f, left, 3);
            Assert.Equal(93.8f, top, 3);
            Assert.Equal(19f + 43f, left + 43f * 0.9f, 3);
            Assert.Equal(92f + 18f, top + 18f * 0.9f, 3);
        }
    }

    [Fact]
    public void ZombieReanimOffsetsStayZero_AndPlantVisualOffsetsAreUntouched()
    {
        foreach (var zombie in Catalog.Zombies.Where(z => z.Reanim is not null))
        {
            if (zombie.LegacyId == "BOSS")
            {
                // R139 W5 M10 visual fix: Boss logical State.X=700/Y=210 is its hittable rect;
                // source Zombie_boss track coords are world absolute with mPosX=0, overlay root
                // (mPosX+15,mPosY-8). Cancel the artificial logical offset so ActorSprite root is
                // (15,-8) as source instead of drawing offscreen at x~1400.
                Assert.Equal(-700f, zombie.Reanim!.OffsetX);
                Assert.Equal(-210f, zombie.Reanim.OffsetY);
                Assert.Equal(15f, zombie.VisualRootOffsetX);
                Assert.Equal(-8f, zombie.VisualRootOffsetY);
            }
            else
            {
                Assert.Equal(0f, zombie.Reanim!.OffsetX);
                Assert.Equal(0f, zombie.Reanim.OffsetY);
            }
            // Dancer/Backup: original source mScaleZombie=.8 (kept in evidence/report), r94 product
            // override displays both at .9; all other zombies remain 1:1.
            var scaled = zombie.LegacyId is "DANCING_ZOMBIE" or "BACKUP_DANCER";
            Assert.Equal(scaled ? 0.9f : 1f, zombie.Reanim.ScaleX, 4);
            Assert.Equal(scaled ? 0.9f : 1f, zombie.Reanim.ScaleY, 4);
        }

        // P_05 Potato Mine carries its original reanim-local +12,+12 at scale 0.8; its shadow
        // remains the r60 actor-local source parameter (-3,51) relative to mY=rowY. The zombie
        // root offset must not leak into plants, and the plant height offset is 0 for P_05.
        var mine = Catalog.Plants.Single(p => p.LegacyId == "POTATO_MINE");
        Assert.Equal(12f, mine.Reanim!.OffsetX);
        Assert.Equal(12f, mine.Reanim.OffsetY);
        Assert.Equal(0.8f, mine.Reanim.ScaleX, 3);
        Assert.Equal(0f, mine.PlantDrawHeightOffset);
        Assert.Equal(-3f, mine.Shadow!.OffsetX);
        Assert.Equal(51f, mine.Shadow.OffsetY);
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
