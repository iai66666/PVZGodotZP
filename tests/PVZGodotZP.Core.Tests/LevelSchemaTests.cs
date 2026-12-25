using System.Text.Json.Nodes;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using Xunit;

namespace PVZGodotZP.Core.Tests;

public class LevelSchemaTests
{
    private static GameData Data => GameDataLoader.LoadEmbedded();

    [Fact]
    public void EmbeddedBaseline_LoadsFiftySchemaLevels()
    {
        var data = Data;

        Assert.Equal(50, data.Levels.Count);
        for (var i = 0; i < data.Levels.Count; i++)
        {
            var level = data.Levels[i];
            Assert.Equal(i + 1, level.Index);
            Assert.True(level.Definition.IsDefined, $"level {level.Id} has no schema definition");
            Assert.Contains(LevelDefinition.SupportedSchemaVersions, version => version == level.Definition.SchemaVersion);
        }

        Assert.Equal("1-1", data.GetLevel(1).Id);
        Assert.Equal("5-10", data.GetLevel(50).Id);
    }

    [Fact]
    public void EmbeddedCatalog_ReportsOneSourcePerLevel()
    {
        var catalog = LevelLoader.Load(new LevelLoadOptions());

        Assert.Equal(50, catalog.Levels.Count);
        foreach (var level in catalog.Levels)
        {
            Assert.True(catalog.Sources.ContainsKey(level.Index));
            Assert.StartsWith("res://src/Data/Levels/", catalog.Sources[level.Index], StringComparison.Ordinal);
        }
    }

    [Fact]
    public void AllLevels_HavePreciseBudgetsAndAllowedZombies()
    {
        var data = Data;

        foreach (var level in data.Levels)
        {
            var definition = level.Definition;
            Assert.NotEmpty(definition.AllowedZombies);
            if (string.Equals(definition.MinigameMode, "whack_a_zombie", StringComparison.Ordinal))
            {
                // 2-5 is a generic Whack-a-Zombie minigame: waves/budgets are deliberately NOT
                // a normal point schedule. Its rules live in the whackAZombie block.
                Assert.True(definition.IsMinigame);
                var whack = Assert.IsType<LevelWhackAZombieDefinition>(definition.WhackAZombie);
                Assert.True(whack.Enabled);
                Assert.NotNull(definition.Waves.Points);
                Assert.Empty(definition.Waves.Points!.Budgets);
                Assert.Equal(definition.Waves.Count, whack.WaveCount);
                Assert.Equal(definition.Waves.FirstCountdown, whack.FirstWaveCountdown);
                continue;
            }
            Assert.NotNull(definition.Waves.Points);
            Assert.NotEmpty(definition.Waves.Points!.Budgets);
            Assert.Equal(definition.Waves.Count, definition.Waves.Points.Budgets.Count);
            for (var waveIndex = 0; waveIndex < definition.Waves.Points.Budgets.Count; waveIndex++)
            {
                Assert.Equal(waveIndex, definition.Waves.Points.Budgets[waveIndex].Index);
            }
        }
    }

    [Fact]
    public void GhidraWaveData_IsPresentInMigratedLevels()
    {
        var data = Data;

        var level1 = data.GetLevel(1).Definition;
        Assert.Equal("adventure", level1.Type);
        Assert.Equal(4, level1.Waves.Count);
        Assert.Equal(1600, level1.Waves.FirstCountdown);
        Assert.Equal(1800, level1.FirstCountdownReplay);
        Assert.Equal(0, level1.Waves.Points!.FlagWaveEvery);
        Assert.Equal(new[] { 1, 1, 1, 1 }, level1.Waves.Points.Budgets.Select(budget => budget.SpendBudget).ToArray());

        var level2 = data.GetLevel(2).Definition;
        Assert.Equal(1600, level2.Waves.FirstCountdown);
        Assert.Equal(1800, level2.FirstCountdownReplay);
        var finalBudget = level2.Waves.Points!.Budgets[5];
        Assert.Equal(5, finalBudget.Index);
        Assert.True(finalBudget.IsFlag);
        Assert.Equal(new[] { "ZOMBIE", "ZOMBIE", "FLAG_ZOMBIE" }, finalBudget.ForcedZombies.ToArray());

        Assert.Equal(4.0, data.GetLevel(5).Definition.Waves.Points!.PointMultiplier);
        Assert.Equal(3.0, data.GetLevel(10).Definition.Waves.Points!.PointMultiplier);
        Assert.Equal(3.0, data.GetLevel(20).Definition.Waves.Points!.PointMultiplier);
        Assert.Equal(2.0, data.GetLevel(45).Definition.Waves.Points!.PointMultiplier);
        Assert.Equal(20, data.GetLevel(10).Definition.Waves.Count);
    }

    [Fact]
    public void Level1_HasNoTutorialStateMachine()
    {
        // User rule: delete the 1-1 tutorial and play it like a normal level.
        Assert.Null(Data.GetLevel(1).Definition.Tutorial);
    }

    [Fact]
    public void SeedBanks_MatchOriginalUnlockProgress()
    {
        var data = Data;

        // 1-1..1-7: fixed bank, first N SeedTypes (N from GetAwardSeedForLevel).
        Assert.Equal(new[] { "PEASHOOTER" }, data.GetLevel(1).Definition.SeedBank.Seeds.ToArray());
        Assert.Equal(new[] { "PEASHOOTER", "SUNFLOWER" }, data.GetLevel(2).Definition.SeedBank.Seeds.ToArray());
        Assert.Equal(3, data.GetLevel(3).Definition.SeedBank.Seeds.Count);
        Assert.Equal("CHERRY_BOMB", data.GetLevel(3).Definition.SeedBank.Seeds[2]);
        Assert.Equal("locked", data.GetLevel(7).Definition.SeedBank.Mode);

        // 1-8 onward: Choose Your Plants; pool = all currently unlocked seeds.
        var level8 = data.GetLevel(8).Definition.SeedBank;
        Assert.Equal("chooser", level8.Mode);
        Assert.Equal(6, level8.Chooser!.Required);
        Assert.Equal(7, level8.Chooser.Pool.Count);
        var level11 = data.GetLevel(11).Definition.SeedBank;
        Assert.Equal("chooser", level11.Mode);
        Assert.Equal(6, level11.Chooser!.Required);
        Assert.Equal(9, level11.Chooser.Pool.Count);
        Assert.Contains("PUFF_SHROOM", level11.Chooser.Pool);
        Assert.Equal("conveyor", data.GetLevel(50).Definition.SeedBank.Mode); Assert.Equal(6, data.GetLevel(50).Definition.Conveyor!.Pool.Count);

        // Rewards follow the same unlock count: first level, shovel level, night transition, final.
        Assert.Equal("SUNFLOWER", data.GetLevel(1).Definition.Reward!.Seeds.Single());
        Assert.Equal("CHERRY_BOMB", data.GetLevel(2).Definition.Reward!.Seeds.Single());
        Assert.Equal("shovel", data.GetLevel(4).Definition.Reward!.EffectiveKind);
        Assert.Empty(data.GetLevel(4).Definition.Reward!.Seeds);
        Assert.Equal(new[] { "SHOVEL" }, data.GetLevel(4).Definition.Reward!.GetUnlockIds());
        Assert.Equal("POTATO_MINE", data.GetLevel(5).Definition.Reward!.Seeds.Single());
        Assert.Equal("PUFF_SHROOM", data.GetLevel(10).Definition.Reward!.Seeds.Single());
        Assert.NotNull(data.GetLevel(50).Definition.Reward); Assert.Equal("SILVER_SUNFLOWER_TROPHY", data.GetLevel(50).Definition.Reward!.AwardNameKey);
    }

    [Fact]
    public void Presentation_IsDataDriven()
    {
        var data = Data;
        var level1 = data.GetLevel(1).Definition.Presentation;
        Assert.Equal("background1unsodded.jpg", level1.Background);
        Assert.Equal(-220, level1.BackgroundOffsetX);
        var sod = Assert.Single(level1.SodRows);
        Assert.Equal(2, sod.Row);
        Assert.Equal("sod1row_masked.png", sod.Texture);
        Assert.Equal("always", level1.FlagMeter);
        Assert.False(level1.WaveStartedSound);
        Assert.Null(level1.HintBand);

        Assert.Equal("auto", data.GetLevel(2).Definition.Presentation.FlagMeter);
        // r40: showShovel is the generic per-level capability switch; the HUD additionally
        // requires the profile SHOVEL unlock (ShovelPolicy), so all levels opt in here.
        Assert.True(data.GetLevel(5).Definition.Presentation.ShowShovel);
        Assert.True(data.GetLevel(6).Definition.Presentation.ShowShovel);
        Assert.True(data.GetLevel(4).Definition.Presentation.ShowShovel);
    }

    [Fact]
    public void UiLabels_AndCardPackets_AreDataDriven()
    {
        var data = Data;

        // r21: seed packets are composed at runtime (seeds.png cel 2 + the plant reanim
        // idle first frame + Pico129 cost read from PlantDef.Cost). Levels must not pin
        // baked packet_*_cn.png images; the old files stay on disk but are unreferenced.
        Assert.Empty(data.GetLevel(1).Definition.Ui.CardPackets);
        var ready = data.GetLevel(1).Definition.ReadySetPlant!;
        Assert.True(ready.Enabled);
        Assert.Equal(400, ready.X);
        Assert.Equal(324, ready.Y);
        Assert.Equal(string.Empty, ready.TextZh);
        Assert.Equal(string.Empty, ready.TextEn);
        Assert.Equal("Level 1-2", data.GetLevel(2).Definition.Ui.Label);
        Assert.Equal("level_label_1_2.png", data.GetLevel(2).Definition.Ui.LabelArt);
        Assert.Empty(data.GetLevel(2).Definition.Ui.CardPackets);
        Assert.Equal("Level 2-1", data.GetLevel(11).Definition.Ui.Label);
        Assert.Equal("Level 5-10", data.GetLevel(50).Definition.Ui.Label);
    }

    [Fact]
    public void NextLevel_ChainIsComplete()
    {
        var data = Data;

        for (var i = 0; i < data.Levels.Count - 1; i++)
        {
            Assert.Equal(data.Levels[i + 1].Id, data.Levels[i].Definition.NextLevel);
        }

        Assert.Equal(string.Empty, data.Levels[^1].Definition.NextLevel);
    }

    [Fact]
    public void CustomLevelFile_LoadsAndRunsWithoutRebuild()
    {
        using var temp = new TempDirectory();
        var path = LevelJsonTestHelper.WriteFile(LevelJsonTestHelper.DefaultLevel(), temp.Path);

        var data = GameDataLoader.LoadEmbedded(new LevelLoadOptions { FilePath = path });
        Assert.Equal(51, data.Levels.Count);

        var level = data.GetLevel(51);
        Assert.Equal("6-1", level.Id);
        Assert.Equal(6, level.Rows);
        Assert.Equal(4, level.PlayableRows.Count);

        var plan = LevelInterpreter.Interpret(level.Definition, data);
        Assert.Equal(6, plan.Rows);
        Assert.Equal(4, plan.PlayableRows.Count);
        Assert.Equal(100, plan.StartingSun);
        Assert.Equal(2, plan.Cards.Count);
    }

    [Fact]
    public void CustomLevelFile_OverridesAnExistingLevel()
    {
        using var temp = new TempDirectory();
        var level = LevelJsonTestHelper.DefaultLevel(index: 1, id: "1-1", area: 1, sub: 1);
        level["startingSun"] = 999;
        level["seedBank"] = new JsonObject
        {
            ["mode"] = "locked",
            ["seeds"] = new JsonArray("WALL_NUT"),
        };
        level["waves"] = new JsonObject
        {
            ["mode"] = "points",
            ["count"] = 4,
            ["firstCountdown"] = 50,
            ["points"] = new JsonObject { ["zombiePool"] = "allowedZombies", ["flagWaveEvery"] = 0 },
        };
        var path = LevelJsonTestHelper.WriteFile(level, temp.Path);

        var data = GameDataLoader.LoadEmbedded(new LevelLoadOptions { FilePath = path });

        Assert.Equal(50, data.Levels.Count);
        Assert.Equal(999, data.GetLevel(1).StartingSun);
        Assert.Equal(999, data.GetLevel(1).Definition.StartingSun);
        var plan = LevelInterpreter.Interpret(data.GetLevel(1).Definition, data);
        Assert.Equal(999, plan.StartingSun);
        Assert.Single(plan.Cards);
        Assert.Equal(SimCombat.SeedWallNut, plan.Cards[0].SeedIndex);
    }

    [Fact]
    public void CustomLevelDirectory_OverlaysByIndex()
    {
        using var temp = new TempDirectory();
        var overrideLevel = LevelJsonTestHelper.DefaultLevel(index: 11, id: "2-1", area: 2, sub: 1);
        overrideLevel["startingSun"] = 321;
        // Must agree with the legacy waves table (2-1 has 10 waves) for the runnable game data.
        ((JsonObject)overrideLevel["waves"]!)["count"] = 10;
        LevelJsonTestHelper.WriteFile(overrideLevel, temp.Path, "2-1.json");

        var data = GameDataLoader.LoadEmbedded(new LevelLoadOptions { DirectoryPath = temp.Path });

        Assert.Equal(50, data.Levels.Count);
        Assert.Equal(321, data.GetLevel(11).StartingSun);
    }

    [Fact]
    public void UnknownField_IsRejectedWithFileAndPath()
    {
        using var temp = new TempDirectory();
        var level = LevelJsonTestHelper.DefaultLevel();
        level["bogusField"] = true;
        var path = LevelJsonTestHelper.WriteFile(level, temp.Path);

        var exception = Assert.Throws<LevelLoadException>(() =>
            LevelLoader.Load(new LevelLoadOptions { IncludeEmbedded = false, FilePath = path }));

        var problem = Assert.Single(exception.Problems);
        Assert.Contains("bogusField", problem.Message, StringComparison.Ordinal);
        Assert.Equal(path, problem.Source);
    }

    [Fact]
    public void MissingRequiredField_IsRejected()
    {
        using var temp = new TempDirectory();
        var level = LevelJsonTestHelper.DefaultLevel();
        level.Remove("startingSun");
        var path = LevelJsonTestHelper.WriteFile(level, temp.Path);

        var exception = Assert.Throws<LevelLoadException>(() =>
            LevelLoader.Load(new LevelLoadOptions { IncludeEmbedded = false, FilePath = path }));

        Assert.Contains(exception.Problems,
            problem => (problem.Path + " " + problem.Message).Contains("startingSun", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void UnsupportedSchemaVersion_IsRejected()
    {
        using var temp = new TempDirectory();
        var level = LevelJsonTestHelper.DefaultLevel();
        level["schemaVersion"] = 99;
        var path = LevelJsonTestHelper.WriteFile(level, temp.Path);

        var exception = Assert.Throws<LevelLoadException>(() =>
            LevelLoader.Load(new LevelLoadOptions { IncludeEmbedded = false, FilePath = path }));

        Assert.Contains(exception.Problems, problem =>
            problem.Path == "$.schemaVersion" && problem.Message.Contains("99", StringComparison.Ordinal));
    }

    [Fact]
    public void V2Level_WithV3Blocks_IsRejectedAndNestedFieldsAreStillValidated()
    {
        using var temp = new TempDirectory();
        var level = LevelJsonTestHelper.DefaultV3Level();
        level["schemaVersion"] = 2;
        ((JsonObject)level["background"]!)["texture"] = string.Empty;
        var path = LevelJsonTestHelper.WriteFile(level, temp.Path);

        var exception = Assert.Throws<LevelLoadException>(() =>
            LevelLoader.Load(new LevelLoadOptions { IncludeEmbedded = false, FilePath = path }));

        foreach (var block in new[] { "background", "intro", "lawn", "chooser", "readySetPlant" })
        {
            Assert.Contains(exception.Problems, problem =>
                problem.Path == "$." + block && problem.Message.Contains("schemaVersion >= 3", StringComparison.Ordinal));
        }
        // The old early return skipped ValidateV3 for v2 entirely; the bad nested field must be reported too.
        Assert.Contains(exception.Problems, problem =>
            problem.Path == "$.background.texture" && problem.Message.Contains("texture", StringComparison.Ordinal));
    }

    [Fact]
    public void V3Level_OverrideOfExistingIndex_IsAuthoritativeForItsOwnWaveCount()
    {
        using var temp = new TempDirectory();
        var level = LevelJsonTestHelper.DefaultV3Level(index: 1, id: "1-1", area: 1, sub: 1);
        ((JsonObject)level["waves"]!)["count"] = 7;
        var path = LevelJsonTestHelper.WriteFile(level, temp.Path);

        var data = GameDataLoader.LoadEmbedded(new LevelLoadOptions { FilePath = path });
        var loaded = data.GetLevel(1);

        Assert.Equal(7, loaded.WaveCount);
        Assert.Equal(7, loaded.Definition.Waves.Count);
        Assert.Equal(4, data.Waves[0]); // legacy companion table stays untouched
        Assert.Equal(7, LevelInterpreter.Interpret(loaded, data).Waves.WaveCount);
    }

    [Fact]
    public void UnknownSeedId_IsRejected()
    {
        using var temp = new TempDirectory();
        var level = LevelJsonTestHelper.DefaultLevel();
        level["seedBank"] = new JsonObject
        {
            ["mode"] = "locked",
            ["seeds"] = new JsonArray("NOT_A_PLANT"),
        };
        var path = LevelJsonTestHelper.WriteFile(level, temp.Path);

        var exception = Assert.Throws<GameDataValidationException>(() =>
            GameDataLoader.LoadEmbedded(new LevelLoadOptions { FilePath = path }));

        Assert.Contains(exception.Errors, error => error.Contains("NOT_A_PLANT", StringComparison.Ordinal));
    }

    [Fact]
    public void UnknownZombieInBudget_IsRejected()
    {
        using var temp = new TempDirectory();
        var level = LevelJsonTestHelper.DefaultLevel();
        level["waves"] = new JsonObject
        {
            ["mode"] = "points",
            ["count"] = 1,
            ["firstCountdown"] = 10,
            ["points"] = new JsonObject
            {
                ["zombiePool"] = "allowedZombies",
                ["flagWaveEvery"] = 0,
                ["budgets"] = new JsonArray(BudgetJson(0, isFlag: false, forced: new JsonArray("NOT_A_ZOMBIE"))),
            },
        };
        var path = LevelJsonTestHelper.WriteFile(level, temp.Path);

        var exception = Assert.Throws<GameDataValidationException>(() =>
            GameDataLoader.LoadEmbedded(new LevelLoadOptions { FilePath = path }));

        Assert.Contains(exception.Errors, error => error.Contains("NOT_A_ZOMBIE", StringComparison.Ordinal));
    }

    [Fact]
    public void BudgetFlagMismatch_IsRejected()
    {
        using var temp = new TempDirectory();
        var level = LevelJsonTestHelper.DefaultLevel();
        level["waves"] = new JsonObject
        {
            ["mode"] = "points",
            ["count"] = 2,
            ["firstCountdown"] = 10,
            ["points"] = new JsonObject
            {
                ["zombiePool"] = "allowedZombies",
                ["flagWaves"] = new JsonArray(1),
                ["budgets"] = new JsonArray(
                    BudgetJson(0, isFlag: true),
                    BudgetJson(1, isFlag: true)),
            },
        };
        var path = LevelJsonTestHelper.WriteFile(level, temp.Path);

        var exception = Assert.Throws<LevelLoadException>(() =>
            LevelLoader.Load(new LevelLoadOptions { IncludeEmbedded = false, FilePath = path }));

        Assert.Contains(exception.Problems, problem => problem.Message.Contains("isFlag", StringComparison.Ordinal));
    }

    [Fact]
    public void ScriptFirstCountdownMismatch_IsRejected()
    {
        using var temp = new TempDirectory();
        var level = LevelJsonTestHelper.DefaultLevel();
        level["waves"] = new JsonObject
        {
            ["mode"] = "script",
            ["count"] = 2,
            ["firstCountdown"] = 50,
            ["script"] = new JsonArray(
                new JsonObject { ["countdown"] = 10, ["zombies"] = new JsonArray("ZOMBIE") },
                new JsonObject { ["countdown"] = 20, ["zombies"] = new JsonArray("ZOMBIE") }),
        };
        var path = LevelJsonTestHelper.WriteFile(level, temp.Path);

        var exception = Assert.Throws<LevelLoadException>(() =>
            LevelLoader.Load(new LevelLoadOptions { IncludeEmbedded = false, FilePath = path }));

        Assert.Contains(exception.Problems, problem => problem.Message.Contains("firstCountdown", StringComparison.Ordinal));
    }

    [Fact]
    public void PointsPoolWithoutAllowedZombies_IsRejected()
    {
        using var temp = new TempDirectory();
        var level = LevelJsonTestHelper.DefaultLevel();
        level["allowedZombies"] = new JsonArray();
        var path = LevelJsonTestHelper.WriteFile(level, temp.Path);

        var exception = Assert.Throws<LevelLoadException>(() =>
            LevelLoader.Load(new LevelLoadOptions { IncludeEmbedded = false, FilePath = path }));

        Assert.Contains(exception.Problems, problem =>
            (problem.Path + " " + problem.Message).Contains("zombiePool", StringComparison.Ordinal));
    }

    [Fact]
    public void NextLevelMustExist()
    {
        using var temp = new TempDirectory();
        var level = LevelJsonTestHelper.DefaultLevel();
        level["nextLevel"] = "9-9";
        var path = LevelJsonTestHelper.WriteFile(level, temp.Path);

        // The loader validates nextLevel references while building the catalog.
        var exception = Assert.Throws<LevelLoadException>(() =>
            GameDataLoader.LoadEmbedded(new LevelLoadOptions { FilePath = path }));

        Assert.Contains(exception.Problems, problem =>
            problem.Path == "$.nextLevel" && problem.Message.Contains("9-9", StringComparison.Ordinal));
    }

    [Fact]
    public void UnknownTutorialTrigger_IsRejected()
    {
        using var temp = new TempDirectory();
        var level = LevelJsonTestHelper.DefaultLevel();
        level["tutorial"] = new JsonObject
        {
            ["enabled"] = true,
            ["steps"] = new JsonArray(new JsonObject
            {
                ["state"] = 1,
                ["trigger"] = "nope",
                ["action"] = "hint",
            }),
        };
        var path = LevelJsonTestHelper.WriteFile(level, temp.Path);

        var exception = Assert.Throws<LevelLoadException>(() =>
            LevelLoader.Load(new LevelLoadOptions { IncludeEmbedded = false, FilePath = path }));

        Assert.Contains(exception.Problems, problem => problem.Message.Contains("nope", StringComparison.Ordinal));
    }

    private static JsonObject BudgetJson(int index, bool isFlag, JsonArray? forced = null) =>
        new()
        {
            ["index"] = index,
            ["isFlag"] = isFlag,
            ["basePoints"] = 1,
            ["plainNormals"] = 0,
            ["pointsAfterFlag"] = 1,
            ["pointMultiplier"] = 1,
            ["pointsAfterMultiplier"] = 1,
            ["introZombie"] = null,
            ["forcedZombies"] = forced ?? new JsonArray(),
            ["missingZombies"] = new JsonArray(),
            ["pointsAfterMissing"] = 1,
            ["spendBudget"] = 1,
        };
}
