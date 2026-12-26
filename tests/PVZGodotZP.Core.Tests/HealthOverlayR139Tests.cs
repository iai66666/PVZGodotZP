using System;
using System.Globalization;
using System.Linq;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>
/// r139/r141: pure text/gating/row-layer/scale contract for the optional plant/zombie health
/// readout. r141 replaces the per-actor same-Z child label with two dedicated row layers:
/// plant HP = row*10+5, zombie HP = row*10+6 (relative to EntityRoot=5). Both are above all
/// same-row plant/zombie/projectile/mower/hit/squash/dust bands, zombie HP is above plant HP,
/// and both sit below the next row's first board slot (+7) and all next-row core actors.
/// </summary>
public class HealthOverlayR139Tests
{
    [Theory]
    [InlineData(200, 300, "200/300")]
    [InlineData(300, 300, "300/300")]
    [InlineData(1, 300, "1/300")]
    [InlineData(0, 300, "0/300")]
    [InlineData(-7, 300, "0/300")]
    [InlineData(200, -3, "200/0")]
    public void PlantTextIsWholeCurrentOverMaximum(int current, int max, string expected)
    {
        Assert.Equal(expected, HealthOverlayRules.FormatPair(current, max));
        Assert.Equal(new[] { expected }, HealthOverlayRules.BuildPlantLines(current, max));
    }

    [Fact]
    public void PlainZombieIsJustBody_CN_And_EN()
    {
        Assert.Equal(new[] { "270/270" }, HealthOverlayRules.BuildZombieLines(270, 270, 0, 0, 0, 0, true));
        Assert.Equal(new[] { "270/270" }, HealthOverlayRules.BuildZombieLines(270, 270, 0, 0, 0, 0, false));
    }

    [Fact]
    public void Conehead_HelmetClass1AboveBody_CN()
    {
        Assert.Equal(new[] { "一类：370/370", "270/270" }, HealthOverlayRules.BuildZombieLines(270, 270, 370, 370, 0, 0, true));
    }

    [Fact]
    public void Conehead_HelmetClass1AboveBody_EN()
    {
        Assert.Equal(new[] { "Class 1: 370/370", "270/270" }, HealthOverlayRules.BuildZombieLines(270, 270, 370, 370, 0, 0, false));
    }

    [Fact]
    public void ShieldOnly_ShieldClass2AboveBody_CN_And_EN()
    {
        Assert.Equal(new[] { "二类：1100/1100", "270/270" }, HealthOverlayRules.BuildZombieLines(270, 270, 0, 0, 1100, 1100, true));
        Assert.Equal(new[] { "Class 2: 1100/1100", "270/270" }, HealthOverlayRules.BuildZombieLines(270, 270, 0, 0, 1100, 1100, false));
    }

    [Fact]
    public void BothArmor_OrderIsClass2Shield_ThenClass1Helmet_ThenBody()
    {
        var cn = HealthOverlayRules.BuildZombieLines(270, 270, 120, 120, 220, 220, true);
        Assert.Equal(new[] { "二类：220/220", "一类：120/120", "270/270" }, cn);
        var en = HealthOverlayRules.BuildZombieLines(270, 270, 120, 120, 220, 220, false);
        Assert.Equal(new[] { "Class 2: 220/220", "Class 1: 120/120", "270/270" }, en);
    }

    [Theory]
    [InlineData(0, 370, 0, 0)]
    [InlineData(370, 0, 0, 0)]
    [InlineData(-1, 370, 0, 0)]
    [InlineData(0, 0, 0, 1100)]
    [InlineData(0, 0, 1100, 0)]
    [InlineData(0, 370, 0, 1100)]
    public void ZeroOrMissingArmorPool_IsOmitted(int helmetHealth, int helmetMax, int shieldHealth, int shieldMax)
    {
        Assert.False(HealthOverlayRules.ShowsArmor(helmetHealth, helmetMax));
        Assert.False(HealthOverlayRules.ShowsArmor(shieldHealth, shieldMax));
        Assert.Equal(new[] { "270/270" },
            HealthOverlayRules.BuildZombieLines(270, 270, helmetHealth, helmetMax, shieldHealth, shieldMax, true));
    }

    [Fact]
    public void ArmorLines_UpdateLiveValues_AndDisappearOnlyAtZero()
    {
        Assert.Equal(new[] { "二类：170/220", "一类：100/120", "250/270" },
            HealthOverlayRules.BuildZombieLines(250, 270, 100, 120, 170, 220, true));
        Assert.Equal(new[] { "二类：1/220", "一类：100/120", "250/270" },
            HealthOverlayRules.BuildZombieLines(250, 270, 100, 120, 1, 220, true));
        Assert.Equal(new[] { "一类：100/120", "250/270" },
            HealthOverlayRules.BuildZombieLines(250, 270, 100, 120, 0, 220, true));
        Assert.Equal(new[] { "250/270" },
            HealthOverlayRules.BuildZombieLines(250, 270, 0, 120, 0, 220, true));
    }

    [Fact]
    public void ChineseArmorPrefixesUseTheFullWidthColonU_FF1A_NotAsciiColon()
    {
        Assert.Equal("一类：", HealthOverlayRules.ChineseHelmetPrefix);
        Assert.Equal("二类：", HealthOverlayRules.ChineseShieldPrefix);
        Assert.Equal((int)'：', 0xFF1A);
        Assert.DoesNotContain(':', HealthOverlayRules.ChineseHelmetPrefix);
        Assert.DoesNotContain(':', HealthOverlayRules.ChineseShieldPrefix);
        Assert.Equal("Class 1: ", HealthOverlayRules.EnglishHelmetPrefix);
        Assert.Equal("Class 2: ", HealthOverlayRules.EnglishShieldPrefix);
    }

    [Fact]
    public void NumbersAreIntegerAndCultureIndependent()
    {
        var previous = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("de-DE");
            Assert.Equal("200/300", HealthOverlayRules.FormatPair(200, 300));
            Assert.Equal("二类：170/220", HealthOverlayRules.BuildZombieLines(270, 270, 0, 0, 170, 220, true)[0]);
            Assert.DoesNotContain('.', HealthOverlayRules.FormatPair(200, 300));
            Assert.DoesNotContain(',', HealthOverlayRules.FormatPair(200, 300));
            Assert.Equal("0", HealthOverlayRules.FormatWhole(-99));
            Assert.Equal("2147483647", HealthOverlayRules.FormatWhole(int.MaxValue));
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }

    [Theory]
    [InlineData(true, false, true, false, true, true, false, 300, true)]
    [InlineData(false, true, true, false, true, false, true, 270, true)]
    [InlineData(true, false, true, false, true, true, true, 300, true)]
    [InlineData(true, false, true, false, true, false, true, 300, false)]
    [InlineData(false, true, true, false, true, true, false, 270, false)]
    [InlineData(false, true, true, false, true, true, true, 0, false)]
    [InlineData(true, false, false, false, true, true, true, 0, false)]
    [InlineData(true, false, true, true, true, true, true, 300, false)]
    [InlineData(true, false, true, false, false, true, true, 300, false)]
    [InlineData(false, false, true, false, true, true, true, 300, false)]
    [InlineData(true, true, true, false, true, true, true, 300, false)]
    public void ShouldShow_GatesOnlyLiveNonPreviewBattleActors_WithTheirKindSwitch(
        bool isPlant, bool isZombie, bool isAlive, bool isPreview, bool hostVisible,
        bool plantOn, bool zombieOn, int bodyHealth, bool expected)
    {
        Assert.Equal(expected, HealthOverlayRules.ShouldShow(isPlant, isZombie, isAlive, isPreview, hostVisible,
            plantOn, zombieOn, bodyHealth));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    public void HealthLayers_AreGlobalTopBands_AboveAllPlantProjectiles_AndBelowTopEffects(int row)
    {
        // R145 follow-up: all rows share global plant HP rel583/eff588 and zombie HP rel584/eff589.
        Assert.Equal(583, HealthOverlayRules.PlantHealthLayerZ(row));
        Assert.Equal(584, HealthOverlayRules.ZombieHealthLayerZ(row));
        Assert.Equal(588, HealthOverlayRules.PlantHealthEffectiveZ(row));
        Assert.Equal(589, HealthOverlayRules.ZombieHealthEffectiveZ(row));
        Assert.Equal(RowBandZ.GlobalPlantHealth(row), HealthOverlayRules.PlantHealthLayerZ(row));
        Assert.Equal(RowBandZ.GlobalZombieHealth(row), HealthOverlayRules.ZombieHealthLayerZ(row));
        Assert.True(HealthOverlayRules.ZombieAbovePlant(row));
        Assert.True(HealthOverlayRules.AboveSameRowCoreAndDust(row));
        Assert.True(HealthOverlayRules.AboveAllPlantProjectiles(row));
        Assert.True(HealthOverlayRules.BelowTopEffectsAndHud(row));
        // Above EVERY plant row / zombie row / legacy projectile effect / mower / particles / dust,
        // and strictly above the r145 global plant-projectile bodies (rel579/eff584).
        foreach (var r in Enumerable.Range(0, HealthOverlayRules.MaxRows))
        {
            Assert.True(HealthOverlayRules.PlantHealthLayerZ(row) > RowBandZ.Plant(r));
            Assert.True(HealthOverlayRules.PlantHealthLayerZ(row) > RowBandZ.ZombieBody(r));
            Assert.True(HealthOverlayRules.PlantHealthLayerZ(row) > RowBandZ.DancerArm(r));
            Assert.True(HealthOverlayRules.PlantHealthLayerZ(row) > RowBandZ.Projectile(r));
            Assert.True(HealthOverlayRules.PlantHealthLayerZ(row) > RowBandZ.Mower(r));
            Assert.True(HealthOverlayRules.PlantHealthLayerZ(row) > RowBandZ.HitParticle(r));
            Assert.True(HealthOverlayRules.PlantHealthLayerZ(row) > RowBandZ.Particle(r));
            Assert.True(HealthOverlayRules.PlantHealthLayerZ(row) > RowBandZ.Dust(r));
            Assert.True(HealthOverlayRules.ZombieHealthLayerZ(row) > RowBandZ.GlobalPlantHealth(r));
            Assert.True(HealthOverlayRules.ZombieHealthLayerZ(row) > ProjectileRowLayerRules.GlobalPlantProjectileZ);
            Assert.True(HealthOverlayRules.PlantHealthLayerZ(row) > ProjectileRowLayerRules.GlobalPlantProjectileZ);
            Assert.True(HealthOverlayRules.PlantHealthEffectiveZ(row) > ProjectileRowLayerRules.EffectiveRowLayerZ(r));
            Assert.True(HealthOverlayRules.ZombieHealthEffectiveZ(row) > ProjectileRowLayerRules.EffectiveRowLayerZ(r));
        }
        // The old row-local below-next-row contract is intentionally superseded by the global band.
        if (row < 5) Assert.False(HealthOverlayRules.BelowNextRowGroundAndCore(row)); // top row coincidentally below virtual row6
        // Still below top-row fwoosh/fire impact (rel585/eff590), preview591, Fog593, Hud595.
        Assert.True(HealthOverlayRules.ZombieHealthLayerZ(row) < RowBandZ.HighestEffect(5));
        Assert.True(HealthOverlayRules.ZombieHealthEffectiveZ(row) < 590);
        Assert.True(HealthOverlayRules.ZombieHealthEffectiveZ(row) < 591);
        Assert.True(HealthOverlayRules.ZombieHealthEffectiveZ(row) < 595);
    }

    [Fact]
    public void Row5_HealthLayersStayBelowCursorPreviewAndHud()
    {
        Assert.False(HealthOverlayRules.HasNextRow(5));
        Assert.Equal(588, HealthOverlayRules.PlantHealthEffectiveZ(5));
        Assert.Equal(589, HealthOverlayRules.ZombieHealthEffectiveZ(5));
        Assert.True(HealthOverlayRules.ZombieHealthEffectiveZ(5) < 590); // HighestBoardZ (and top fwoosh rel585/eff590)
        Assert.True(HealthOverlayRules.ZombieHealthEffectiveZ(5) < 591); // CursorPreview
        Assert.True(HealthOverlayRules.ZombieHealthEffectiveZ(5) < 595); // TopUi/Hud
        Assert.True(HealthOverlayRules.ZombieHealthEffectiveZ(5) < 612); // Pause (TopUi+20)
        Assert.True(HealthOverlayRules.PlantHealthEffectiveZ(5) < HealthOverlayRules.ZombieHealthEffectiveZ(5));
        Assert.True(HealthOverlayRules.PlantHealthEffectiveZ(5) > ProjectileRowLayerRules.EffectiveRowLayerZ(0));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    [InlineData(5)]
    public void RaisedSquashAtPlus3_IsBelowBothRowHealthLayers(int row)
    {
        Assert.Equal(70, ActorRenderOrderRules.ParticleSlot);
        var raisedRel = RowBandZ.Particle(row);
        Assert.True(HealthOverlayRules.PlantHealthLayerZ(row) > raisedRel);
        Assert.True(HealthOverlayRules.ZombieHealthLayerZ(row) > raisedRel);
        Assert.True(HealthOverlayRules.PlantHealthLayerZ(row) > RowBandZ.Dust(row));
        Assert.True(HealthOverlayRules.AboveAllPlantProjectiles(row));
        Assert.True(HealthOverlayRules.BelowTopEffectsAndHud(row));
    }

    [Fact]
    public void HealthTextScale_IsOneSizeSmaller_WithUnscaledOnePixelOutline()
    {
        Assert.Equal(0.8f, HealthOverlayRules.HealthTextScale);
        Assert.True(HealthOverlayRules.HealthTextScale < 1f);
        Assert.Equal(1, HealthOverlayRules.OutlinePixelsLogical);
        Assert.Equal(2f, HealthOverlayRules.LineGapLogical);
        // same faces as stats, but line advance is scaled by 0.8: (22+2)*0.8=19.2 CN, (28+2)*0.8=24 EN
        Assert.Equal(19.2f, (22f + 2f) * HealthOverlayRules.HealthTextScale, 3);
        Assert.Equal(24f, (28f + 2f) * HealthOverlayRules.HealthTextScale, 3);
    }

    [Fact]
    public void RowLayerNames_AndEdgeLimits_AreStable_NoHudSafeTopClamp()
    {
        for (var row = 0; row < HealthOverlayRules.MaxRows; row++)
        {
            Assert.Equal("HealthOverlayPlantLayer_" + row, HealthOverlayRules.PlantHealthLayerName(row));
            Assert.Equal("HealthOverlayZombieLayer_" + row, HealthOverlayRules.ZombieHealthLayerName(row));
            Assert.NotEqual(HealthOverlayRules.PlantHealthLayerZ(row), HealthOverlayRules.ZombieHealthLayerZ(row));
        }
        Assert.Equal(800f, HealthOverlayRules.ContentWidth);
        Assert.Equal(600f, HealthOverlayRules.ContentHeight);
        Assert.Equal(2f, HealthOverlayRules.DefaultLeftLimit);
        Assert.Equal(798f, HealthOverlayRules.DefaultRightLimit);
        Assert.Equal(2f, HealthOverlayRules.DefaultTopLimit);
        Assert.Equal(598f, HealthOverlayRules.DefaultBottomLimit);
        Assert.True(HealthOverlayRules.DefaultTopLimit < 90f); // no r139 HUD SafeTop clamp any more
    }
}
