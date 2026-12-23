using System.Linq;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>
/// r56 F-06 data contract: Plant::DrawShadow / StageIsNight. The night cel is data on
/// every shadow, and per-state DrawShadow aScale is data (Sun-shroom small/growing/big,
/// Puff static .5, Fume static 1.3). Runtime image selection and binding are verified by
/// NightShadowR56Probe in the real Godot window.
/// </summary>
public class NightShadowR56Tests
{
    private static ActorCatalog Catalog => ActorCatalog.LoadEmbedded();

    [Theory]
    [InlineData(TerrainKind.Day, false)]
    [InlineData(TerrainKind.Night, true)]
    [InlineData(TerrainKind.Pool, false)]
    [InlineData(TerrainKind.Fog, true)]
    [InlineData(TerrainKind.Roof, false)]
    public void StageIsNight_MatchesBoardStageSet(TerrainKind terrain, bool expected)
    {
        Assert.Equal(expected, BoardGeometry.StageIsNight(terrain));
        Assert.Equal(expected ? 1 : 0, ProjectileShadow.CelCol(terrain));
    }

    [Fact]
    public void EveryDeclaredActorShadow_HasDayAndNightCels()
    {
        var catalog = Catalog;
        var shadows = catalog.Plants.Concat(catalog.Zombies).Where(a => a.Shadow is not null).ToList();
        // r122 merged: 20 plant shadows (incl P_19 THREEPEATER generic (-3,51) scale 1)
        // + 13 zombie shadows (Z_12/Z_15 source branches; Z_13 Zamboni HasShadow=false);
        // W4 4-1 adds P_26 PLANTERN (-3,57) and Z_16 JACK_IN_THE_BOX_ZOMBIE (8,100).
        // r144 adds Z_11 DUCKY_TUBE (preview visual, same generic shadow (8,100) as Z_01).
        // r144 adds P_27 CACTUS (-8,50) -> 37 declared shadows (22 plants + 15 zombies).
        // r147 adds P_28 BLOVER (-3,51) and Z_17 BALLOON (8,130) -> 39 (23 plants + 16 zombies).
        Assert.Equal(45, shadows.Count); // r160: + Z_20 YETI shadow (26 plants + 19 zombies); r155: + P_32 MAGNET_SHROOM shadow + Z_19 POGO shadow; r153: + P_31 PUMPKIN shadow; r150: + P_29 SPLIT_PEA shadow, + Z_18 DIGGER shadow — r147 39
        foreach (var actor in shadows)
        {
            var shadow = actor.Shadow!;
            Assert.Equal("plantshadow.png", shadow.Texture);
            Assert.Equal("plantshadow2.png", shadow.NightTexture);
            Assert.Equal(shadow.Texture, shadow.TextureNameFor(stageIsNight: false));
            Assert.Equal(shadow.NightTexture, shadow.TextureNameFor(stageIsNight: true));
        }
    }

    [Fact]
    public void EmptyNightTexture_FallsBackToDayTexture()
    {
        var shadow = new ShadowDefinition { Texture = "custom.png", NightTexture = "" };
        Assert.Equal("custom.png", shadow.TextureNameFor(stageIsNight: true));
    }

    [Fact]
    public void PuffShroom_NowDeclaresHalfScaleShadow_AndGraveBusterStaysShadowless()
    {
        var catalog = Catalog;
        var puff = catalog.Plants.Single(p => p.LegacyId == "PUFF_SHROOM");
        var shadow = Assert.IsType<ShadowDefinition>(puff.Shadow);
        Assert.Equal("actor", shadow.Layer);
        Assert.Equal(-3f, shadow.OffsetX);
        // r60: raw DrawShadow (-3,42) + PlantDrawHeightOffset(+5) relative to original mY=rowY.
        Assert.Equal(47f, shadow.OffsetY);
        Assert.Equal(0.5f, shadow.ScaleX);
        Assert.Equal(0.5f, shadow.ScaleY);
        Assert.Equal(0, shadow.ZIndex);
        Assert.Equal(1f, shadow.ScaleFactorFor(0)); // no stage row: base .5 is already in ScaleX/Y
        Assert.Empty(shadow.StageScales);
        Assert.Null(catalog.Plants.Single(p => p.LegacyId == "GRAVE_BUSTER").Shadow);
        Assert.DoesNotContain(catalog.Warnings, w => w.Contains("PUFF_SHROOM") && w.Contains("shadow"));
    }

    [Fact]
    public void FumeShroom_StaticShadowScaleIsOnePointThree()
    {
        var fume = Catalog.Plants.Single(p => p.LegacyId == "FUME_SHROOM");
        var shadow = fume.Shadow!;
        Assert.Equal(-3f, shadow.OffsetX);
        // r60: raw DrawShadow (-3,47) relative to original mY=rowY (height offset 0).
        Assert.Equal(47f, shadow.OffsetY);
        Assert.Equal(1.3f, shadow.ScaleX, 4);
        Assert.Equal(1.3f, shadow.ScaleY, 4);
        Assert.Equal(1f, shadow.ScaleFactorFor(0, 0f), 4); // base 1.3 already in ScaleX/Y
        Assert.Equal(1f, shadow.ScaleFactorFor(1, 0.5f), 4);
        Assert.Empty(shadow.StageScales);
    }

    [Fact]
    public void SunShroom_ShadowScaleFollowsSmallGrowingBig_UsingSourceAnimTime()
    {
        var sun = Catalog.Plants.Single(p => p.LegacyId == "SUN_SHROOM");
        var shadow = sun.Shadow!;
        Assert.Equal(-3f, shadow.OffsetX);
        // r60: raw DrawShadow (-3,42) relative to original mY=rowY (height offset 0).
        Assert.Equal(42f, shadow.OffsetY);
        Assert.Equal(1f, shadow.ScaleX, 4);
        Assert.Equal(1f, shadow.ScaleY, 4);
        Assert.Equal(3, shadow.StageScales.Count);
        Assert.Equal(new[] { 0, 1, 2 }, shadow.StageScales.Select(s => s.State).ToArray());
        Assert.Equal(0.5f, shadow.ScaleFactorFor(0, 0f), 5);
        Assert.Equal(0.5f, shadow.ScaleFactorFor(0, 1f), 5);
        // .5 + .5 * mAnimTime, including clamping out-of-range mAnimTime.
        Assert.Equal(0.5f, shadow.ScaleFactorFor(1, 0f), 5);
        Assert.Equal(0.5275f, shadow.ScaleFactorFor(1, 0.055f), 5);
        Assert.Equal(0.75f, shadow.ScaleFactorFor(1, 0.5f), 5);
        Assert.Equal(1f, shadow.ScaleFactorFor(1, 1f), 5);
        Assert.Equal(1f, shadow.ScaleFactorFor(1, 2f), 5);
        Assert.Equal(1f, shadow.ScaleFactorFor(2, 0f), 5);
        Assert.Equal(1f, shadow.ScaleFactorFor(7, 0.25f), 5);
    }

    [Fact]
    public void ExistingDayPlantBaseScales_RemainUnchangedOutsideSourceSpecialCases()
    {
        var catalog = Catalog;
        foreach (var id in new[] { "P_01", "P_02", "P_03", "P_04", "P_05", "P_06", "P_07", "P_08", "P_13", "P_15", "P_16" })
        {
            var shadow = catalog.Get(id).Shadow!;
            Assert.Equal(1f, shadow.ScaleX);
            Assert.Equal(1f, shadow.ScaleY);
            Assert.Equal(1f, shadow.ScaleFactorFor(0));
            Assert.Equal(1f, shadow.ScaleFactorFor(1, 0.5f));
            Assert.Empty(shadow.StageScales);
        }
    }
}
