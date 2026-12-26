using System.Linq;
using PVZGodotZP.Actors;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>
/// r60 shadow anchor regression (supersedes r41's rowY-3 actor origin).
/// Original Plant::DrawShadow parameter is relative to (mX,mY) with mY=rowY;
/// PlantDrawHeightOffset is added to the drawn parameter: (mX-3, rowY+height+51) generic.
/// Puff .5 / Fume 1.3 / Sun .5→1 use PvzpDrawImageCelCenterScaledF: the unscaled
/// 86x36 cel centre stays fixed at param+(43,18); top-left=param+(43,18)*(1-scale).
/// </summary>
public class ShadowR41Tests
{
    private static ActorCatalog Catalog => ActorCatalog.LoadEmbedded();

    // GOTY Plant.cpp:3810-3935 raw DrawShadow (x,y) before PlantDrawHeightOffset.
    private static (float X, float Y) SourceRawDrawShadowOffset(string legacyId) => legacyId switch
    {
        "CHOMPER" => (-21f, 57f),
        "SUN_SHROOM" => (-3f, 42f),
        "PUFF_SHROOM" => (-3f, 42f),
        "FUME_SHROOM" => (-3f, 47f),
        "GLOOM_SHROOM" => (-3f, 47f),
        "WINTER_MELON" => (-3f, 47f),
        "SCAREDY_SHROOM" => (-9f, 55f),
        // r116 3-2: raw DrawShadow 51 + the SEED_SQUASH +5 ground compensation = 56 at rest.
        "SQUASH" => (-3f, 56f),
        // r116 3-9: raw DrawShadow TALLNUT branch aShadowOffsetY=54, aScale=1.3.
        "TALL_NUT" => (-3f, 54f),
        // W4 4-1: source DrawShadow PLANTERN branch sets aShadowOffsetY=57.0f (assignment).
        "PLANTERN" => (-3f, 57f),
        // r144 Cactus: Plant::DrawShadow 3901-3905 sets (-8,50), scale 1; height offset 0.
        "CACTUS" => (-8f, 50f),
        // r153 P_31: DrawShadow PUMPKINSHELL branch aShadowOffsetY=46 (assignment); height +15 → 61.
        "PUMPKIN" => (-3f, 46f),
        // W5 M1: DrawShadow 3886-3890 FLOWER_POT raw (-4,46); height +26 → 72.
        "FLOWER_POT" => (-4f, 46f),
        // W5 M2 R99: DrawShadow KERNELPULT branch sets (0,47); height offset 0.
        "KERNEL_PULT" => (0f, 47f),
        _ => (-3f, 51f),
    };

    // GOTY Plant.cpp:3538-3671 static PlantDrawHeightOffset(board=null,plant=null,seed,-1,-1).
    // Puff +5, Scaredy -14, Grave Buster -40, LilyPad +25, TangleKelp +24 and Spikeweed's
    // static board=null default +15 (per-cell overrides in plantRowDrawOffsets) are the
    // implemented non-zero cases; Spikerock (P_47) stays DataOnly.
    [Fact]
    public void ImplementedPlantDrawHeightOffset_IsDeclaredData_NotASeedSwitch()
    {
        var implemented = Catalog.Plants.Where(p => p.Status == ActorImplementationStatus.Implemented).ToList();
        Assert.Equal(45, implemented.Count); // R146 P1: + P_41 P_42 P_43 P_45 P_47
        foreach (var plant in implemented)
        {
            Assert.True(plant.PlantDrawHeightOffsetY.HasValue, plant.Id + " must declare plantDrawHeightOffsetY");
            var expected = plant.LegacyId switch
            {
                "PUFF_SHROOM" => 5f,
                "SCAREDY_SHROOM" => -14f,
                "GRAVE_BUSTER" => -40f,
                "LILY_PAD" => 25f,
                // r116 3-4: TangleKelp has PlantDrawHeightOffset 24 (source 3595-3598).
                "TANGLE_KELP" => 24f,
                // r116 3-7: Spikeweed static board=null PlantDrawHeightOffset 15 (source 3664-3667).
                "SPIKEWEED" => 15f,
                // R146 P47 Spikerock: base +21, row5 col0..6=18, col7..8=7.
                "SPIKEROCK" => 21f,
                // W4 4-1: SEASHROOM PlantDrawHeightOffset +28 (source 3599-3602); live doFloating
                // is an additional runtime sine term not in the static shadow data.
                "SEA_SHROOM" => 28f,
                // W4 r150 P_30 STARFRUIT source PlantDrawHeightOffset 10 (Plant.cpp 3606-3610).
                "STARFRUIT" => 10f,
                // r153 P_31 PUMPKIN: Plant.cpp 3615-3618 PlantDrawHeightOffset +15.
                "PUMPKIN" => 15f,
                // W5 M1 P_34 FLOWER_POT: Plant.cpp 3583-3586 +26.
                "FLOWER_POT" => 26f,
                // W5 M4 P_36 COFFEE_BEAN source PlantDrawHeightOffset -20 (Plant.cpp 3571-3572).
                "COFFEE_BEAN" => -20f,
                // r116 3-3: Threepeater uses the generic PlantDrawHeightOffset 0 (no override).
                _ => 0f,
            };
            Assert.Equal(expected, plant.PlantDrawHeightOffset, 3);
        }
        Assert.All(Catalog.Zombies, z => Assert.Null(z.PlantDrawHeightOffsetY));
        // Other static source values declared for the future-activated definitions.
        Assert.Equal(25f, Catalog.Get("P_17").PlantDrawHeightOffset); // LILYPAD
        Assert.Equal(24f, Catalog.Get("P_20").PlantDrawHeightOffset); // TANGLE_KELP
        Assert.Equal(28f, Catalog.Get("P_25").PlantDrawHeightOffset); // SEA_SHROOM
        Assert.Equal(10f, Catalog.Get("P_30").PlantDrawHeightOffset); // STARFRUIT
        Assert.Equal(15f, Catalog.Get("P_31").PlantDrawHeightOffset); // PUMPKIN
        Assert.Equal(26f, Catalog.Get("P_34").PlantDrawHeightOffset); // FLOWER_POT
        Assert.Equal(-20f, Catalog.Get("P_36").PlantDrawHeightOffset); // COFFEE_BEAN
        // r116 3-7: Spikeweed declares the static board=null value 15 plus the 6-row pool
        // bottom-row overrides (row 5 col<7 = 12, col>=7 = 1); Spikerock stays DataOnly/no static value.
        Assert.Equal(15f, Catalog.Get("P_22").PlantDrawHeightOffsetY);
        Assert.Equal(12f, Catalog.Get("P_22").PlantDrawHeightOffsetAt(5, 3));
        Assert.Equal(1f, Catalog.Get("P_22").PlantDrawHeightOffsetAt(5, 7));
        Assert.Equal(15f, Catalog.Get("P_22").PlantDrawHeightOffsetAt(4, 3));
        Assert.Equal(21f, Catalog.Get("P_47").PlantDrawHeightOffsetY);
        Assert.Equal(18f, Catalog.Get("P_47").PlantDrawHeightOffsetAt(5, 3));
        Assert.Equal(7f, Catalog.Get("P_47").PlantDrawHeightOffsetAt(5, 7));
        Assert.Equal(21f, Catalog.Get("P_47").PlantDrawHeightOffsetAt(4, 3));
    }

    [Fact]
    public void EveryPlantShadow_UsesSourceDrawParameterRelativeToOriginalRowY()
    {
        var shadowed = Catalog.Plants.Where(p => p.Shadow is not null).ToList();
        Assert.Equal(34, shadowed.Count); // R146 P1: + P_41 P_42 P_43 P_45 shadows (P_47 no shadow)
        foreach (var plant in shadowed)
        {
            var shadow = plant.Shadow!;
            Assert.Equal("actor", shadow.Layer);
            Assert.Equal("plantshadow.png", shadow.Texture);
            Assert.Equal("plantshadow2.png", shadow.NightTexture);
            var expectedBaseScale = plant.LegacyId switch
            {
                "PUFF_SHROOM" => 0.5f,
                "FUME_SHROOM" => 1.3f,
                "GLOOM_SHROOM" => 1.3f,
                "TALL_NUT" => 1.3f,
                // r153 P_31 PUMPKIN: DrawShadow 3896-3900 aScale=1.4.
                "PUMPKIN" => 1.4f,
                _ => 1f,
            };
            Assert.Equal(expectedBaseScale, shadow.ScaleX);
            Assert.Equal(expectedBaseScale, shadow.ScaleY);
            Assert.Equal(0, shadow.ZIndex);
            var raw = SourceRawDrawShadowOffset(plant.LegacyId);
            Assert.Equal(raw.X, shadow.OffsetX);
            Assert.Equal(raw.Y + plant.PlantDrawHeightOffset, shadow.OffsetY);
            if (plant.LegacyId == "CHOMPER")
            {
                Assert.Equal(-21f, shadow.OffsetX);
                Assert.Equal(57f, shadow.OffsetY);
            }
            else if (plant.LegacyId == "SUN_SHROOM")
            {
                Assert.Equal(-3f, shadow.OffsetX);
                Assert.Equal(42f, shadow.OffsetY);
                Assert.Equal(0.5f, shadow.ScaleFactorFor(0, 0.4f));
                Assert.Equal(0.5f, shadow.ScaleFactorFor(1, 0f));
                Assert.Equal(0.7f, shadow.ScaleFactorFor(1, 0.4f), 5);
                Assert.Equal(1f, shadow.ScaleFactorFor(1, 1f), 5);
                Assert.Equal(1f, shadow.ScaleFactorFor(2, 0f));
            }
            else if (plant.LegacyId == "PUFF_SHROOM")
            {
                // Raw DrawShadow (-3,42) + PlantDrawHeightOffset +5.
                Assert.Equal(-3f, shadow.OffsetX);
                Assert.Equal(47f, shadow.OffsetY);
                Assert.Equal(5f, plant.PlantDrawHeightOffset);
            }
            else if (plant.LegacyId == "FUME_SHROOM")
            {
                Assert.Equal(-3f, shadow.OffsetX);
                Assert.Equal(47f, shadow.OffsetY);
            }
            else if (plant.LegacyId == "SCAREDY_SHROOM")
            {
                // Raw DrawShadow (-9,55) + PlantDrawHeightOffset -14.
                Assert.Equal(-9f, shadow.OffsetX);
                Assert.Equal(41f, shadow.OffsetY);
                Assert.Equal(-14f, plant.PlantDrawHeightOffset);
            }
            else if (plant.LegacyId == "SQUASH")
            {
                // r116 3-2: generic (-3,51) + SEED_SQUASH ground compensation (+5 at rest).
                // The runtime (groundY-mY) part is added by PlantActor while rising/falling.
                Assert.Equal(-3f, shadow.OffsetX);
                Assert.Equal(56f, shadow.OffsetY);
                Assert.Equal(0f, plant.PlantDrawHeightOffset);
            }
            else if (plant.LegacyId == "TALL_NUT")
            {
                // r116 3-9: PvZ-Portable Plant.cpp DrawShadow TALLNUT branch: offsetY 54, scale 1.3.
                Assert.Equal(-3f, shadow.OffsetX);
                Assert.Equal(54f, shadow.OffsetY);
                Assert.Equal(1.3f, shadow.ScaleX);
                Assert.Equal(1.3f, shadow.ScaleY);
                Assert.Equal(0f, plant.PlantDrawHeightOffset);
            }
            else if (plant.LegacyId == "PLANTERN")
            {
                // W4 4-1: DrawShadow PLANTERN branch sets offsetY 57 (assignment), scale 1,
                // PlantDrawHeightOffset() = 0.
                Assert.Equal(-3f, shadow.OffsetX);
                Assert.Equal(57f, shadow.OffsetY);
                Assert.Equal(1f, shadow.ScaleX);
                Assert.Equal(0f, plant.PlantDrawHeightOffset);
            }
            else if (plant.LegacyId == "PUMPKIN")
            {
                // r153 P_31 PUMPKIN: DrawShadow 3896-3900 sets aShadowOffsetY=46, aScale=1.4.
                // Plant::Draw passes PlantDrawHeightOffset +15 → actor-root parameter (-3,61).
                Assert.Equal(-3f, shadow.OffsetX);
                Assert.Equal(61f, shadow.OffsetY);
                Assert.Equal(1.4f, shadow.ScaleX);
                Assert.Equal(1.4f, shadow.ScaleY);
                Assert.Equal(15f, plant.PlantDrawHeightOffset);
            }
            else if (plant.LegacyId == "CACTUS")
            {
                // r144: DrawShadow 3901-3905 CACTUS branch (-8,50), scale 1; height offset 0.
                Assert.Equal(-8f, shadow.OffsetX);
                Assert.Equal(50f, shadow.OffsetY);
                Assert.Equal(1f, shadow.ScaleX);
                Assert.Equal(1f, shadow.ScaleY);
                Assert.Equal(0f, plant.PlantDrawHeightOffset);
            }
            else if (plant.LegacyId == "FLOWER_POT")
            {
                // W5 M1: DrawShadow 3886-3890 FLOWER_POT raw (-4,46), scale 1; height +26 → 72.
                Assert.Equal(-4f, shadow.OffsetX);
                Assert.Equal(72f, shadow.OffsetY);
                Assert.Equal(1f, shadow.ScaleX);
                Assert.Equal(1f, shadow.ScaleY);
                Assert.Equal(26f, plant.PlantDrawHeightOffset);
            }
            else if (plant.LegacyId == "KERNEL_PULT")
            {
                // W5 M2 R99 art metadata: DrawShadow KERNELPULT branch raw (0,47), scale 1; height 0.
                Assert.Equal(0f, shadow.OffsetX);
                Assert.Equal(47f, shadow.OffsetY);
                Assert.Equal(1f, shadow.ScaleX);
                Assert.Equal(1f, shadow.ScaleY);
                Assert.Equal(0f, plant.PlantDrawHeightOffset);
            }
            else if (plant.LegacyId is "GLOOM_SHROOM" or "WINTER_MELON")
            {
                // R146 P43/P45 source DrawShadow branches raw (-3,47); Gloom scale1.3, Winter scale1.
                Assert.Equal(-3f, shadow.OffsetX);
                Assert.Equal(47f, shadow.OffsetY);
            }
            else
            {
                Assert.Equal(-3f, shadow.OffsetX);
                Assert.Equal(51f, shadow.OffsetY);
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
        Assert.Equal(51f, mine.Shadow.OffsetY, 3);
        Assert.Equal(1f, mine.Shadow.ScaleX, 3);
        Assert.Equal(1f, mine.Shadow.ScaleY, 3);
    }

    [Fact]
    public void Chomper_KeepsSpecialSourceParameter_RelativeToOriginalRowY()
    {
        var chomper = Catalog.Plants.Single(p => p.LegacyId == "CHOMPER");
        Assert.Equal(-21f, chomper.Shadow!.OffsetX, 3);
        Assert.Equal(57f, chomper.Shadow.OffsetY, 3);
        Assert.Equal(57f + chomper.PlantDrawHeightOffset, chomper.Shadow.OffsetY, 3);
        Assert.Equal(1f, chomper.Shadow.ScaleX, 3);
    }

    /// <summary>
    /// Independent source-math oracle for PvzpDrawImageCelCenterScaledF: the unscaled 86x36
    /// cel centre is param+(43,18) for every scale; drawn top-left = param+(43,18)*(1-scale).
    /// </summary>
    [Fact]
    public void CenterScaledShadows_KeepSourceCentreFixed_ForEveryScale()
    {
        const float w = 86f, h = 36f, cx = 43f, cy = 18f;
        (float PX, float PY)[] cases =
        {
            // (Puff/Fume/Sun param relative to actor mY=rowY) and the expected unscaled centre.
            (-3f, 47f), // Puff .5 / Fume 1.3
            (-3f, 42f), // Sun small .5 / growing .5+.5t / big 1
            (-3f, 51f), // generic scale 1
            (-21f, 57f), // Chomper scale 1
            (-9f, 41f), // Scaredy scale 1
        };
        float[] scales = { 0.5f, 0.5275f, 0.75f, 1f, 1.3f };
        foreach (var (px, py) in cases)
        {
            foreach (var s in scales)
            {
                var (left, top) = ShadowGeometry.CenterScaledTopLeft(px, py, w, h, s);
                // Drawn rectangle [left,left+w*s] x [top,top+h*s].
                Assert.Equal(px + cx, left + w * s * 0.5f, 3);
                Assert.Equal(py + cy, top + h * s * 0.5f, 3);
                Assert.Equal(px + cx * (1f - s), left, 3);
                Assert.Equal(py + cy * (1f - s), top, 3);
            }
        }
        // Scale 1 goes through the DrawImageF early path: parameter is the top-left.
        Assert.Equal((-3f, 47f), ShadowGeometry.CenterScaledTopLeft(-3f, 47f, w, h, 1f));
        // Puff .5 -> +21.5,+9 ; Fume 1.3 -> -12.9,-5.4 (source-b / audit-b F11).
        Assert.Equal((18.5f, 56f), ShadowGeometry.CenterScaledTopLeft(-3f, 47f, w, h, 0.5f));
        var fume = ShadowGeometry.CenterScaledTopLeft(-3f, 47f, w, h, 1.3f);
        Assert.Equal(-15.9f, fume.X, 3);
        Assert.Equal(41.6f, fume.Y, 3);
        // Sun growing midpoint .75 around its own fixed centre (40,60 relative to mY=rowY).
        var growing = ShadowGeometry.CenterScaledTopLeft(-3f, 42f, w, h, 0.75f);
        Assert.Equal(7.75f, growing.X, 3);
        Assert.Equal(46.5f, growing.Y, 3);
    }
}
