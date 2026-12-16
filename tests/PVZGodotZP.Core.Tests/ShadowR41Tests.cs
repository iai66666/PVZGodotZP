using System.Linq;
using PVZGodotZP.Actors;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>
/// r41 plant shadow anchor regression. Source FUN_005127c0 is top-left at scale 1, and
/// original Plant::DrawShadow anchors are relative to (mX,mY). Godot plants spawn at
/// rowY-3 (original mY=rowY), so every plant definition stores the actor-local top-left
/// with +3 on Y (generic (-3,51) -> (-3,54); Chomper (-21,57) -> (-21,60)).
/// </summary>
public class ShadowR41Tests
{
    private static ActorCatalog Catalog => ActorCatalog.LoadEmbedded();

    [Fact]
    public void EveryPlantShadow_UsesActorLocalTopLeft_WithRowYMinus3OriginCorrection()
    {
        var shadowed = Catalog.Plants.Where(p => p.Shadow is not null).ToList();
        // r54: the original r41 snapshot had 8 shadowed day plants; implemented night plants
        // now add their source shadow definitions (Hypno/Ice/Doom generic -3,54; Grave Buster
        // is explicitly shadowless). Keep checking every declared shadow uses actor-local top-left.
        Assert.True(shadowed.Count >= 8, $"expected at least the 8 r41 shadows, got {shadowed.Count}");
        foreach (var plant in shadowed)
        {
            var shadow = plant.Shadow!;
            Assert.Equal("actor", shadow.Layer);
            Assert.Equal("plantshadow.png", shadow.Texture);
            Assert.Equal("plantshadow2.png", shadow.NightTexture);
            // r56: base DrawShadow aScale by source branch (Puff .5, Fume 1.3); Sun's
            // small/growing stages are applied dynamically from StageScales below.
            var expectedBaseScale = plant.LegacyId switch
            {
                "PUFF_SHROOM" => 0.5f,
                "FUME_SHROOM" => 1.3f,
                _ => 1f,
            };
            Assert.Equal(expectedBaseScale, shadow.ScaleX);
            Assert.Equal(expectedBaseScale, shadow.ScaleY);
            Assert.Equal(0, shadow.ZIndex);
            if (plant.LegacyId == "CHOMPER")
            {
                // Source special branch (-21,57) + Godot rowY-3 plant origin.
                Assert.Equal(-21f, shadow.OffsetX);
                Assert.Equal(60f, shadow.OffsetY);
            }
            else if (plant.LegacyId == "SUN_SHROOM")
            {
                // r54 GOTY Plant::DrawShadow SEED_SUNSHROOM: default x=-3, y=42 (+3) => (-3,45).
                Assert.Equal(-3f, shadow.OffsetX);
                Assert.Equal(45f, shadow.OffsetY);
                Assert.Equal(0.5f, shadow.ScaleFactorFor(0, 0.4f));
                Assert.Equal(0.5f, shadow.ScaleFactorFor(1, 0f));
                Assert.Equal(0.7f, shadow.ScaleFactorFor(1, 0.4f), 5);
                Assert.Equal(1f, shadow.ScaleFactorFor(1, 1f), 5);
                Assert.Equal(1f, shadow.ScaleFactorFor(2, 0f));
            }
            else if (plant.LegacyId == "PUFF_SHROOM")
            {
                // r56 SEED_PUFFSHROOM: aScale=.5, y=42 (+3) => (-3,45).
                Assert.Equal(-3f, shadow.OffsetX);
                Assert.Equal(45f, shadow.OffsetY);
            }
            else if (plant.LegacyId == "FUME_SHROOM")
            {
                // r54 SEED_FUMESHROOM: default x=-3, y=47 (+3) => (-3,50).
                Assert.Equal(-3f, shadow.OffsetX);
                Assert.Equal(50f, shadow.OffsetY);
            }
            else if (plant.LegacyId == "SCAREDY_SHROOM")
            {
                // r54 SEED_SCAREDYSHROOM: x=-9, y=55 (+3) => (-9,58).
                Assert.Equal(-9f, shadow.OffsetX);
                Assert.Equal(58f, shadow.OffsetY);
            }
            else
            {
                // Source generic (-3,51) + Godot rowY-3 plant origin.
                Assert.Equal(-3f, shadow.OffsetX);
                Assert.Equal(54f, shadow.OffsetY);
            }
        }
    }

    [Fact]
    public void PotatoMine_BodyScaleAndOffset_DoNotChangeActorLocalShadowDefinition()
    {
        var mine = Catalog.Plants.Single(p => p.LegacyId == "POTATO_MINE");
        Assert.Equal(0.8f, mine.Reanim!.ScaleX, 3);
        Assert.Equal(0.8f, mine.Reanim.ScaleY, 3);
        Assert.Equal(12f, mine.Reanim.OffsetX, 3);
        Assert.Equal(12f, mine.Reanim.OffsetY, 3);
        Assert.Equal(-3f, mine.Shadow!.OffsetX, 3);
        Assert.Equal(54f, mine.Shadow.OffsetY, 3);
        Assert.Equal(1f, mine.Shadow.ScaleX, 3);
        Assert.Equal(1f, mine.Shadow.ScaleY, 3);
    }

    [Fact]
    public void Chomper_KeepsSpecialSourceTopLeft_ShiftedByPlantOriginOnly()
    {
        var chomper = Catalog.Plants.Single(p => p.LegacyId == "CHOMPER");
        Assert.Equal(-21f, chomper.Shadow!.OffsetX, 3);
        Assert.Equal(60f, chomper.Shadow.OffsetY, 3);
        Assert.Equal(57f + 3f, chomper.Shadow.OffsetY, 3);
        Assert.Equal(1f, chomper.Shadow.ScaleX, 3);
    }
}
