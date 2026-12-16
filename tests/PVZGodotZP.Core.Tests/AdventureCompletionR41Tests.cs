using System.Text.Json.Nodes;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>
/// r41 B14 + F-03: completion.finishesAdventure is generic level data (no level-id branch).
/// Only the final adventure level (5-10, ordinal 50 = original FINAL_LEVEL) opts in; 1-10
/// only advances to 2-1 and must not mark a completed adventure. Loading is strict and the
/// field is v3-only. The default product seed-chooser policy (unlock-count) is deliberately
/// NOT changed: AdventureFinished only feeds RetailSeedsAvailable and the opt-in first-time
/// replay rule.
/// </summary>
public class AdventureCompletionR41Tests
{
    private static GameData Data => GameDataLoader.LoadEmbedded();

    [Fact]
    public void EmbeddedLevels_OnlyFinal510OptsIntoFinishesAdventure()
    {
        var data = Data;
        var flagged = data.Levels
            .Where(level => level.Definition.Completion?.FinishesAdventure == true)
            .Select(level => level.Id)
            .ToArray();
        Assert.Equal(new[] { "5-10" }, flagged);
        for (var index = 1; index < 50; index++)
        {
            var level = data.GetLevel(index).Definition;
            var completion = level.Completion;
            Assert.True(completion is null || !completion.FinishesAdventure, $"{level.Id} must not finish the adventure");
        }
        var level110 = data.GetLevel(10).Definition;
        Assert.Null(level110.Completion); // F-03: 1-10 is not the final level; the old flag was removed.
        Assert.Equal("2-1", level110.NextLevel);

        var final = data.GetLevel(50).Definition;
        Assert.Equal("5-10", final.Id);
        Assert.Equal(3, final.SchemaVersion); // completion is v3-only; schemaVersion is the only migration needed.
        Assert.True(final.Completion?.FinishesAdventure == true);
    }

    [Fact]
    public void Finishing110_KeepsFinishedFalse_So21GraveSeedAndRowsStayOriginal()
    {
        const uint boardSeed = 20261213u;
        var data = Data;
        Assert.False(data.GetLevel(10).Definition.Completion?.FinishesAdventure == true);
        var plan21 = LevelInterpreter.Interpret(data.GetLevel(11), data);
        Assert.Equal(11, plan21.Index);

        // After the generic 1-10 completion, the profile is Level=11 and AdventureFinished=false.
        // GravePlacementRules consumes finishedAdventure as 0 for that profile.
        var finishesAfter110 = data.GetLevel(10).Definition.Completion?.FinishesAdventure == true;
        Assert.False(finishesAfter110);
        var seed = GravePlacementRules.LevelRandSeed(boardSeed, plan21.Index, 0, finishesAfter110 ? 1 : 0);
        Assert.Equal(20261224u, seed);
        var placed = GravePlacementRules.Place(plan21.Graves, plan21.Rows, new Mt19937(seed), new Mt19937(boardSeed));
        Assert.Equal(new[] { (6, 3), (7, 4), (8, 1), (8, 4) }, placed.Select(grave => (grave.Column, grave.Row)).ToArray());

        // Sensitivity: the stale 1-10 flag used to add 101 to the level seed and moved every row.
        var staleSeed = GravePlacementRules.LevelRandSeed(boardSeed, plan21.Index, 0, 1);
        Assert.Equal(20261325u, staleSeed);
        var stalePlaced = GravePlacementRules.Place(plan21.Graves, plan21.Rows, new Mt19937(staleSeed), new Mt19937(boardSeed));
        Assert.Equal(new[] { (6, 0), (7, 0), (8, 4), (8, 0) }, stalePlaced.Select(grave => (grave.Column, grave.Row)).ToArray());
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
