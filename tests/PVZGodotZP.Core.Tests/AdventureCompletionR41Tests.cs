using System.Text.Json.Nodes;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>
/// r41 B14: completion.finishesAdventure is generic level data (no level-id branch). Only the
/// embedded 1-10 opts in; loading is strict and the field is v3-only. The default product
/// seed-chooser policy (unlock-count) is deliberately NOT changed: AdventureFinished only
/// feeds RetailSeedsAvailable and the opt-in first-time replay rule.
/// </summary>
public class AdventureCompletionR41Tests
{
    private static GameData Data => GameDataLoader.LoadEmbedded();

    [Fact]
    public void EmbeddedLevels_Only110OptsIntoFinishesAdventure()
    {
        var data = Data;
        var flagged = data.Levels
            .Where(level => level.Definition.Completion?.FinishesAdventure == true)
            .Select(level => level.Id)
            .ToArray();
        Assert.Equal(new[] { "1-10" }, flagged);
        for (var n = 1; n <= 9; n++)
        {
            var completion = data.GetLevel(n).Definition.Completion;
            Assert.True(completion is null || !completion.FinishesAdventure, $"1-{n} must not finish the adventure");
        }
        Assert.True(data.GetLevel(10).Definition.Completion!.FinishesAdventure);
        Assert.Equal("2-1", data.GetLevel(10).Definition.NextLevel);
    }

    [Fact]
    public void Completion_V3Json_RoundTripsThroughStrictLoader()
    {
        using var temp = new TempDirectory();
        var level = LevelJsonTestHelper.DefaultV3Level();
        level["completion"] = new JsonObject { ["finishesAdventure"] = true };
        var path = LevelJsonTestHelper.WriteFile(level, temp.Path);

        var catalog = LevelLoader.Load(new LevelLoadOptions { IncludeEmbedded = false, FilePath = path });
        var loaded = Assert.Single(catalog.Levels);
        Assert.NotNull(loaded.Completion);
        Assert.True(loaded.Completion!.FinishesAdventure);

        // Absent block => null, i.e. legacy levels never finish the adventure implicitly.
        var plain = LevelJsonTestHelper.DefaultV3Level();
        var plainPath = LevelJsonTestHelper.WriteFile(plain, temp.Path, "plain.json");
        var plainLoaded = Assert.Single(LevelLoader.Load(new LevelLoadOptions
        {
            IncludeEmbedded = false,
            FilePath = plainPath,
        }).Levels);
        Assert.Null(plainLoaded.Completion);
    }

    [Fact]
    public void Completion_UnknownChildField_IsRejectedByStrictJson()
    {
        using var temp = new TempDirectory();
        var level = LevelJsonTestHelper.DefaultV3Level();
        level["completion"] = new JsonObject
        {
            ["finishesAdventure"] = true,
            ["levelId"] = "1-10",
        };
        var path = LevelJsonTestHelper.WriteFile(level, temp.Path);

        var exception = Assert.Throws<LevelLoadException>(() =>
            LevelLoader.Load(new LevelLoadOptions { IncludeEmbedded = false, FilePath = path }));
        Assert.Contains(exception.Problems, problem =>
            problem.Path.Contains("completion", StringComparison.Ordinal) &&
            problem.Message.Contains("levelId", StringComparison.Ordinal));
    }

    [Fact]
    public void Completion_RequiresSchemaV3()
    {
        using var temp = new TempDirectory();
        var level = LevelJsonTestHelper.DefaultLevel();
        level["completion"] = new JsonObject { ["finishesAdventure"] = true };
        var path = LevelJsonTestHelper.WriteFile(level, temp.Path);

        var exception = Assert.Throws<LevelLoadException>(() =>
            LevelLoader.Load(new LevelLoadOptions { IncludeEmbedded = false, FilePath = path }));
        Assert.Contains(exception.Problems, problem =>
            problem.Path == "$.completion" &&
            problem.Message.Contains("requires schemaVersion >= 3", StringComparison.Ordinal));
    }

    [Fact]
    public void FinishedProfile_DefaultUnlockCountPolicy_IsUnchanged_ButRetailCountIs49()
    {
        var data = Data;
        var definition = data.GetLevel(1).Definition;
        var unlocks = new[] { "SUNFLOWER" };
        var unfinished = SeedChooserPolicy.Evaluate(data, definition,
            new SeedChooserProfile { Level = 11, AdventureFinished = false, Unlocks = unlocks });
        var finished = SeedChooserPolicy.Evaluate(data, definition,
            new SeedChooserProfile { Level = 11, AdventureFinished = true, Unlocks = unlocks });

        // Product default stays unlock-count: the candidate pool is still starter + Unlocks.
        Assert.Equal(SeedChooserPolicyKind.UnlockCount, finished.Policy);
        Assert.Equal("unlock-count", SeedChooserPolicy.DefaultPolicyName);
        Assert.Equal(unfinished.Pool, finished.Pool);
        Assert.Equal(unfinished.ShowChooser, finished.ShowChooser);
        Assert.Equal(unfinished.Required, finished.Required);
        Assert.Equal(new[] { "PEASHOOTER", "SUNFLOWER" }, finished.Pool);
        Assert.Equal(9, unfinished.RetailSeedsAvailable); // Level=11 unfinished => retail table value 9
        Assert.Equal(49, finished.RetailSeedsAvailable);
    }

    [Fact]
    public void FinishedProfile_FirstTimePolicy_ReplayEntersChooser_WhileUnfinishedLowLevelAutoPicks()
    {
        var data = Data;
        var definition = data.GetLevel(1).Definition;
        var unlocks = new[] { "SUNFLOWER" };
        var unfinished = SeedChooserPolicy.Evaluate(data, definition,
            new SeedChooserProfile { Level = 11, AdventureFinished = false, Unlocks = unlocks },
            SeedChooserPolicyKind.FirstTime);
        var finished = SeedChooserPolicy.Evaluate(data, definition,
            new SeedChooserProfile { Level = 11, AdventureFinished = true, Unlocks = unlocks },
            SeedChooserPolicyKind.FirstTime);

        Assert.False(unfinished.ShowChooser);
        Assert.Equal(unfinished.Pool, unfinished.AutoSeeds);
        Assert.True(finished.ShowChooser);
        Assert.Equal(49, finished.RetailSeedsAvailable);
        Assert.Equal(finished.Pool.Count, finished.Required);
        Assert.Equal(new[] { "PEASHOOTER", "SUNFLOWER" }, finished.Pool);
    }
}
