using System;
using System.Globalization;
using System.Linq;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>
/// r139: pure text/gating/layer-offset contract for the optional plant/zombie health readout.
/// The real-window z-order + pixels are covered by R139HealthOverlayProbe; these cases pin the
/// formatting rules (CN full-width colon, class-2 above class-1 above body, 0-armor omitted)
/// and the host-relative zero-Z layer contract.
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
        var lines = HealthOverlayRules.BuildZombieLines(270, 270, 370, 370, 0, 0, true);
        Assert.Equal(new[] { "一类：370/370", "270/270" }, lines);
    }

    [Fact]
    public void Conehead_HelmetClass1AboveBody_EN()
    {
        var lines = HealthOverlayRules.BuildZombieLines(270, 270, 370, 370, 0, 0, false);
        Assert.Equal(new[] { "Class 1: 370/370", "270/270" }, lines);
    }

    [Fact]
    public void ShieldOnly_ShieldClass2AboveBody_CN_And_EN()
    {
        Assert.Equal(new[] { "二类：1100/1100", "270/270" },
            HealthOverlayRules.BuildZombieLines(270, 270, 0, 0, 1100, 1100, true));
        Assert.Equal(new[] { "Class 2: 1100/1100", "270/270" },
            HealthOverlayRules.BuildZombieLines(270, 270, 0, 0, 1100, 1100, false));
    }

    [Fact]
    public void BothArmor_OrderIsClass2Shield_ThenClass1Helmet_ThenBody()
    {
        var cn = HealthOverlayRules.BuildZombieLines(270, 270, 120, 120, 220, 220, true);
        Assert.Equal(new[] { "二类：220/220", "一类：120/120", "270/270" }, cn);
        Assert.True(cn[0].StartsWith("二类", StringComparison.Ordinal));
        Assert.True(cn[1].StartsWith("一类", StringComparison.Ordinal));
        Assert.Equal("270/270", cn[2]);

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
        var lines = HealthOverlayRules.BuildZombieLines(270, 270, helmetHealth, helmetMax, shieldHealth, shieldMax, true);
        Assert.Equal(new[] { "270/270" }, lines);
    }

    [Fact]
    public void ArmorLines_UpdateLiveValues_AndDisappearOnlyAtZero()
    {
        Assert.Equal(new[] { "二类：170/220", "一类：100/120", "250/270" },
            HealthOverlayRules.BuildZombieLines(250, 270, 100, 120, 170, 220, true));
        // 1 HP of armor still shows.
        Assert.Equal(new[] { "二类：1/220", "一类：100/120", "250/270" },
            HealthOverlayRules.BuildZombieLines(250, 270, 100, 120, 1, 220, true));
        // 0 shield -> only helmet + body.
        Assert.Equal(new[] { "一类：100/120", "250/270" },
            HealthOverlayRules.BuildZombieLines(250, 270, 100, 120, 0, 220, true));
        // 0 helmet too -> only body.
        Assert.Equal(new[] { "250/270" },
            HealthOverlayRules.BuildZombieLines(250, 270, 0, 120, 0, 220, true));
    }

    [Fact]
    public void ChineseArmorPrefixesUseTheFullWidthColonU_FF1A_NotAsciiColon()
    {
        Assert.Equal("一类：", HealthOverlayRules.ChineseHelmetPrefix);
        Assert.Equal("二类：", HealthOverlayRules.ChineseShieldPrefix);
        Assert.Equal((int)'：', 0xFF1A);
        Assert.Contains('：', HealthOverlayRules.ChineseHelmetPrefix);
        Assert.Contains('：', HealthOverlayRules.ChineseShieldPrefix);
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
            Assert.DoesNotContain('.', HealthOverlayRules.BuildZombieLines(170, 270, 0, 0, 0, 0, true)[0]);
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
    [InlineData(true, false, true, false, true, true, false, 300, true)]  // live plant, plant on, zombie off
    [InlineData(false, true, true, false, true, false, true, 270, true)]  // live zombie, zombie on, plant off
    [InlineData(true, false, true, false, true, true, true, 300, true)]
    [InlineData(true, false, true, false, true, false, true, 300, false)] // plant switch off
    [InlineData(false, true, true, false, true, true, false, 270, false)] // zombie switch off
    [InlineData(false, true, true, false, true, true, true, 0, false)]     // 0 body health
    [InlineData(true, false, false, false, true, true, true, 0, false)]     // dead / removed
    [InlineData(true, false, true, true, true, true, true, 300, false)]     // preview never shows
    [InlineData(true, false, true, false, false, true, true, 300, false)]   // hidden actor never shows
    [InlineData(false, false, true, false, true, true, true, 300, false)]   // neither kind
    [InlineData(true, true, true, false, true, true, true, 300, false)]     // invalid both-kinds flag
    public void ShouldShow_GatesOnlyLiveNonPreviewBattleActors_WithTheirKindSwitch(
        bool isPlant, bool isZombie, bool isAlive, bool isPreview, bool hostVisible,
        bool plantOn, bool zombieOn, int bodyHealth, bool expected)
    {
        Assert.Equal(expected, HealthOverlayRules.ShouldShow(isPlant, isZombie, isAlive, isPreview, hostVisible,
            plantOn, zombieOn, bodyHealth));
    }

    [Fact]
    public void LabelIsSameEffectiveZAsItsHost_NeverHostPlusOne()
    {
        Assert.Equal(0, HealthOverlayRules.HostRelativeZIndex);
        for (var host = 0; host <= 70; host++)
        {
            Assert.Equal(host, HealthOverlayRules.OverlayEffectiveZForHost(host));
            Assert.NotEqual(host + 1, HealthOverlayRules.OverlayEffectiveZForHost(host));
        }
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    public void PlantAndZombieLabelsStayInsideTheirOwnTargetSlot_BelowEveryHigherBand(int row)
    {
        const int entityRoot = 5;
        var plantRel = row * 10;
        var zombieRel = row * 10 + 1;
        var plantLabelEff = entityRoot + HealthOverlayRules.OverlayEffectiveZForHost(plantRel);
        var zombieLabelEff = entityRoot + HealthOverlayRules.OverlayEffectiveZForHost(zombieRel);
        Assert.Equal(entityRoot + row * 10, plantLabelEff);       // same band as its plant, after it in tree
        Assert.Equal(entityRoot + row * 10 + 1, zombieLabelEff);  // same band as its zombie, after it in tree
        Assert.True(plantLabelEff < entityRoot + zombieRel);       // same-row zombie stays above plant label
        Assert.True(plantLabelEff < entityRoot + row * 10 + 2);    // hit/projectile/mower band
        Assert.True(zombieLabelEff < entityRoot + row * 10 + 2);   // hit particles, projectile, mower...
        Assert.True(zombieLabelEff < entityRoot + row * 10 + 3);   // grave-rise / raised squash
        Assert.True(zombieLabelEff < entityRoot + row * 10 + 4);   // dust
        Assert.True(zombieLabelEff < entityRoot + row * 10 + 8);   // fire impact/fwoosh
        Assert.True(plantLabelEff < entityRoot + (row + 1) * 10 - 3); // first slot of the next row
        Assert.True(plantLabelEff < entityRoot + 63 && zombieLabelEff < entityRoot + 63); // HighestBoardZ
        Assert.True(zombieLabelEff < 64); // CursorPreview
        Assert.True(zombieLabelEff < 65); // TopUi/Hud
        Assert.True(zombieLabelEff < 85); // Pause
    }

    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    [InlineData(5)]
    public void RaisedSquashAtPlus3_CarriesItsLabelToTheSameSlot_BelowDustAndNextRow(int row)
    {
        Assert.Equal(3, ActorRenderOrderRules.ParticleSlot);
        var raisedRel = row * 10 + ActorRenderOrderRules.ParticleSlot;
        var raisedEff = 5 + HealthOverlayRules.OverlayEffectiveZForHost(raisedRel);
        Assert.Equal(5 + row * 10 + 3, raisedEff);
        Assert.True(raisedEff > 5 + row * 10 + 2);  // above the zombie/hit/projectile band, like the raised squash
        Assert.True(raisedEff < 5 + row * 10 + 4);  // below dust
        Assert.True(raisedEff < 5 + row * 10 + 8);  // below fwoosh/fire impact
        Assert.True(raisedEff < 5 + (row + 1) * 10 - 3);
        Assert.True(raisedEff < 63 && raisedEff < 65);
    }

    [Fact]
    public void SafeLayoutConstants_KeepBlocksBelowTheHudBandAndInsideTheContentRect()
    {
        Assert.True(HealthOverlayRules.SafeTopLogical >= 87f);  // SeedBank.png height
        Assert.True(HealthOverlayRules.SafeBottomLogical <= 600f);
        Assert.Equal(2f, HealthOverlayRules.SafeLeftLogical);
        Assert.Equal(798f, HealthOverlayRules.SafeRightLogical);
        Assert.True(HealthOverlayRules.SafeRightLogical - HealthOverlayRules.SafeLeftLogical > 0f);
        Assert.True(HealthOverlayRules.HeadGapLogical > 0f);
    }
}
