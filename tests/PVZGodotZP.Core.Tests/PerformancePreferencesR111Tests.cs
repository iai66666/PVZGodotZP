using PVZGodotZP.Core;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>r111: persisted FPS tiers and fixed-fps/headless guard rules.</summary>
public class PerformancePreferencesR111Tests
{
    [Fact]
    public void FpsLimitTiers_AreExactlyTheFourRequestedChoices_InOrder()
    {
        Assert.Equal(new[] { 30, 60, 120, 240 }, PerformancePreferences.FpsLimits);
        Assert.Equal(60, PerformancePreferences.DefaultFpsLimit);
        foreach (var value in new[] { 30, 60, 120, 240 })
            Assert.True(PerformancePreferences.IsValidFpsLimit(value));
        Assert.False(PerformancePreferences.IsValidFpsLimit(0));
        Assert.False(PerformancePreferences.IsValidFpsLimit(90));
        Assert.False(PerformancePreferences.IsValidFpsLimit(-60));
        Assert.False(PerformancePreferences.IsValidFpsLimit(480));
    }

    [Fact]
    public void NextFpsLimit_CyclesForeverInTheRequested30_60_120_240Order()
    {
        Assert.Equal(60, PerformancePreferences.NextFpsLimit(30));
        Assert.Equal(120, PerformancePreferences.NextFpsLimit(60));
        Assert.Equal(240, PerformancePreferences.NextFpsLimit(120));
        Assert.Equal(30, PerformancePreferences.NextFpsLimit(240));
        var value = PerformancePreferences.DefaultFpsLimit;
        for (var i = 0; i < 4; i++)
            value = PerformancePreferences.NextFpsLimit(value);
        Assert.Equal(60, value);
        Assert.Equal(120, PerformancePreferences.NextFpsLimit(value));
        Assert.Equal(60, PerformancePreferences.NextFpsLimit(30));
        Assert.Equal(60, PerformancePreferences.NextFpsLimit(0));
    }

    [Fact]
    public void InvalidPersistedOrParsedValues_FallBackToDefault60()
    {
        Assert.Equal(60, PerformancePreferences.NormalizeFpsLimit(0));
        Assert.Equal(60, PerformancePreferences.NormalizeFpsLimit(45));
        Assert.Equal(120, PerformancePreferences.NormalizeFpsLimit(120));
        Assert.True(PerformancePreferences.TryParseFpsLimit("240", out var parsed));
        Assert.Equal(240, parsed);
        Assert.False(PerformancePreferences.TryParseFpsLimit("240x", out parsed));
        Assert.Equal(60, parsed);
        Assert.False(PerformancePreferences.TryParseFpsLimit(null, out parsed));
        Assert.Equal(60, parsed);
        Assert.False(PerformancePreferences.TryParseFpsLimit("360", out parsed));
        Assert.Equal(60, parsed);
    }

    [Fact]
    public void FixedFps_Headless_AndExplicitMaxFps_NeverLetTheSettingTouchEnginePacing()
    {
        Assert.True(PerformancePreferences.ShouldApplyFpsLimit(headless: false, hasFixedFps: false, hasExplicitMaxFps: false));
        Assert.False(PerformancePreferences.ShouldApplyFpsLimit(headless: true, hasFixedFps: false, hasExplicitMaxFps: false));
        Assert.False(PerformancePreferences.ShouldApplyFpsLimit(headless: false, hasFixedFps: true, hasExplicitMaxFps: false));
        Assert.False(PerformancePreferences.ShouldApplyFpsLimit(headless: false, hasFixedFps: false, hasExplicitMaxFps: true));
        Assert.False(PerformancePreferences.ShouldApplyFpsLimit(headless: true, hasFixedFps: true, hasExplicitMaxFps: true));
    }

    [Fact]
    public void CommandLineSwitchScan_RecognizesSeparateAndEqualsForms_ButNotPrefixTypos()
    {
        Assert.True(PerformancePreferences.HasCommandLineSwitch(new[] { "--fixed-fps", "60" }, "--fixed-fps"));
        Assert.True(PerformancePreferences.HasCommandLineSwitch(new[] { "--fixed-fps=30" }, "--fixed-fps"));
        Assert.True(PerformancePreferences.HasCommandLineSwitch(new[] { "--max-fps=120" }, "--max-fps"));
        Assert.False(PerformancePreferences.HasCommandLineSwitch(new[] { "--fixed-fps-extra", "--max-fps-limit=120" }, "--fixed-fps"));
        Assert.False(PerformancePreferences.HasCommandLineSwitch(new[] { "--max-fps-limit=120" }, "--max-fps"));
        Assert.False(PerformancePreferences.HasCommandLineSwitch(null, "--fixed-fps"));
    }
}
