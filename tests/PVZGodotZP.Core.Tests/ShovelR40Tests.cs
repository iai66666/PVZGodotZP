using PVZGodotZP.Data;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>r40: generic SHOVEL profile capability + level showShovel switch (no level-id branches).</summary>
public class ShovelR40Tests
{
    private static GameData Data => GameDataLoader.LoadEmbedded();

    [Fact]
    public void HasShovelUnlock_IsCaseInsensitiveTrimmedAndIgnoresOtherTokens()
    {
        Assert.False(ShovelPolicy.HasShovelUnlock(null));
        Assert.False(ShovelPolicy.HasShovelUnlock(Array.Empty<string>()));
        Assert.False(ShovelPolicy.HasShovelUnlock(new[] { "SUNFLOWER", "WALL_NUT", "", "  ", "SHOVELS" }));
        Assert.True(ShovelPolicy.HasShovelUnlock(new[] { "SUNFLOWER", " shoveL " }));
        Assert.True(ShovelPolicy.HasShovelUnlock(new[] { "SHOVEL" }));
        Assert.True(ShovelPolicy.HasShovelUnlock(new[] { null!, "SHOVEL" }));
    }

    [Theory]
    [InlineData(true, true, true)]
    [InlineData(true, false, false)]
    [InlineData(false, true, false)]
    [InlineData(false, false, false)]
    public void IsAvailable_RequiresBothLevelCapabilityAndProfileUnlock(bool levelEnabled, bool unlocked, bool expected)
    {
        var unlocks = unlocked ? new[] { "SHOVEL" } : new[] { "SUNFLOWER" };
        Assert.Equal(expected, ShovelPolicy.IsAvailable(levelEnabled, unlocks));
        var profile = new SeedChooserProfile { Unlocks = unlocks };
        Assert.Equal(expected, ShovelPolicy.IsAvailable(levelEnabled, profile));
    }

    [Fact]
    public void Level4RewardUnlock_EnablesEveryEmbeddedLevel_AndOnlyAlwaysAccessBypassesUnlock()
    {
        var data = Data;
        var rewardUnlocks = data.GetLevel(4).Definition.Reward!.GetUnlockIds();
        Assert.Contains("SHOVEL", rewardUnlocks);
        // The 1-4 reward writes the generic SHOVEL capability token. Every level exposes the
        // generic showShovel switch, so after the reward all of them (1-5..1-10, replay 1-1) are
        // available with no per-level-id SHOVEL whitelist. Before the unlock only levels that opt
        // into the generic shovelAccess="always" mode (original StartLevelIntro explicit-show
        // levels, e.g. the first-time wall-nut bowling level) are available.
        foreach (var level in data.Levels)
        {
            var presentation = level.Definition.Presentation;
            if (string.Equals(level.Definition.MinigameMode, "whack_a_zombie", StringComparison.Ordinal))
            {
                // Whack-a-Zombie replaces the shovel with the hammer cursor.
                Assert.False(presentation.ShowShovel, $"{level.Id} whack has no shovel");
                continue;
            }
            Assert.True(presentation.ShowShovel, $"{level.Id} should enable presentation.showShovel");
            Assert.True(ShovelPolicy.IsAvailable(presentation.ShowShovel, presentation.ShovelAccess, rewardUnlocks),
                $"{level.Id} should show shovel after the 1-4 reward unlock");
            var availableWithoutToken = ShovelPolicy.IsAvailable(presentation.ShowShovel,
                presentation.ShovelAccess, Array.Empty<string>());
            Assert.Equal(ShovelPolicy.IsAlwaysAccess(presentation.ShovelAccess), availableWithoutToken);
        }
        Assert.Contains(data.Levels, level => ShovelPolicy.IsAlwaysAccess(level.Definition.Presentation.ShovelAccess));
    }

    [Theory]
    [InlineData(true, "always", false, true)]
    [InlineData(true, " ALWAYS ", false, true)]
    [InlineData(true, "always", true, true)]
    [InlineData(false, "always", false, false)]
    [InlineData(false, "always", true, false)]
    [InlineData(true, "unlock", false, false)]
    [InlineData(true, "unlock", true, true)]
    [InlineData(true, "", true, true)]
    [InlineData(true, "", false, false)]
    [InlineData(true, null, true, true)]
    [InlineData(true, null, false, false)]
    [InlineData(true, "bogus", true, true)]
    [InlineData(true, "bogus", false, false)]
    public void ShovelAccessMode_OnlyAlwaysIgnoresProfileUnlock_AndNeverBypassesShowShovel(
        bool levelEnabled, string? access, bool unlocked, bool expected)
    {
        var unlocks = unlocked ? new[] { "SHOVEL" } : Array.Empty<string>();
        Assert.Equal(expected, ShovelPolicy.IsAvailable(levelEnabled, access, unlocks));
        Assert.Equal(expected, ShovelPolicy.IsAvailable(levelEnabled, access, unlocked));
    }

    [Fact]
    public void ExplicitToggleOff_DisablesShovelEvenWhenUnlocked()
    {
        var unlocks = new[] { "SHOVEL" };
        Assert.True(ShovelPolicy.IsAvailable(true, unlocks));
        Assert.False(ShovelPolicy.IsAvailable(false, unlocks));
    }
}
