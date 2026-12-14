using System.Text.Json.Nodes;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using Xunit;

namespace PVZGodotZP.Core.Tests;

public class LevelInterpreterTests
{
    private static GameData Data => GameDataLoader.LoadEmbedded();

    [Fact]
    public void Cards_ResolveFromExplicitSeedIds()
    {
        var data = Data;

        var level1 = LevelInterpreter.Interpret(data.GetLevel(1), data);
        var card1 = Assert.Single(level1.Cards);
        Assert.Equal(0, card1.Slot);
        Assert.Equal(SimCombat.SeedPeashooter, card1.SeedIndex);
        Assert.Equal("PEASHOOTER", card1.SeedId);

        var level2 = LevelInterpreter.Interpret(data.GetLevel(2), data);
        Assert.Equal(new[] { SimCombat.SeedPeashooter, SimCombat.SeedSunflower },
            level2.Cards.Select(card => card.SeedIndex).ToArray());

        var level3 = LevelInterpreter.Interpret(data.GetLevel(3), data);
        Assert.Equal(3, level3.Cards.Count);
        Assert.Equal(SimCombat.SeedCherryBomb, level3.Cards[2].SeedIndex);
    }

    [Fact]
    public void Level1_PlanIsFourPointWavesWithTutorial()
    {
        var data = Data;
        var plan = LevelInterpreter.Interpret(data.GetLevel(1), data);

        Assert.Equal(CardSelectionMode.Locked, plan.CardSelection);
        Assert.Equal(WaveMode.Points, plan.Waves.Mode);
        Assert.Equal(4, plan.Waves.WaveCount);
        Assert.Equal(1800, plan.Waves.FirstCountdownTicks);
        Assert.Equal(1800, plan.Waves.FirstCountdownReplayTicks);
        Assert.False(plan.Waves.IsFlagWave(0));
        Assert.False(plan.Waves.IsFlagWave(3));
        Assert.NotNull(plan.Waves.Points);
        Assert.Equal(4, plan.Waves.Points!.Budgets.Count);
        Assert.DoesNotContain(plan.Waves.Points.AllowedZombieTypeIndices, type => type != SimCombat.ZombieNormal);

        Assert.NotNull(plan.Tutorial);
        Assert.True(plan.Tutorial!.BlocksSpawning(1));
        Assert.True(plan.Tutorial.BlocksSpawning(2));
        Assert.True(plan.Tutorial.BlocksSpawning(3));
        Assert.False(plan.Tutorial.BlocksSpawning(4));
        Assert.Equal(2, plan.Tutorial.RequiredPlants);

        var unlockStep = plan.Tutorial.Steps[^1];
        Assert.Equal(4, unlockStep.State);
        Assert.Equal(100, unlockStep.ZombieCountdownTicks);
        Assert.Equal(100, unlockStep.ZombieCountdownStartTicks);
    }

    [Fact]
    public void Level2_ReplayCountdownIsExposed()
    {
        var plan = LevelInterpreter.Interpret(Data.GetLevel(2), Data);

        Assert.Equal(5000, plan.Waves.FirstCountdownTicks);
        Assert.Equal(1800, plan.Waves.FirstCountdownReplayTicks);
        Assert.True(plan.Waves.IsFlagWave(5));
        Assert.False(plan.Waves.IsFlagWave(4));
    }

    [Fact]
    public void Level3_ResolvesPointRulesAndBudgets()
    {
        var data = Data;
        var plan = LevelInterpreter.Interpret(data.GetLevel(3), data);
        var points = plan.Waves.Points!;

        Assert.Equal(WaveMode.Points, plan.Waves.Mode);
        Assert.Equal(8, plan.Waves.WaveCount);
        Assert.Equal(1.0, points.PointMultiplier);
        Assert.Equal(8, points.Budgets.Count);
        Assert.Equal(new[] { SimCombat.ZombieNormal, SimCombat.ZombieCone }, points.AllowedZombieTypeIndices.ToArray());
        Assert.Equal(SimCombat.ZombieCone, points.IntroducedZombieTypeIndex);

        var flagBudget = points.Budgets[7];
        Assert.True(flagBudget.IsFlag);
        Assert.Equal(5, flagBudget.ForcedZombieTypeIndices.Count);
        Assert.Contains(SimCombat.ZombieFlag, flagBudget.ForcedZombieTypeIndices);
        Assert.Contains(SimCombat.ZombieCone, flagBudget.ForcedZombieTypeIndices);
        Assert.Equal(1, flagBudget.SpendBudget);

        var introBudget = points.Budgets[4];
        Assert.Equal(SimCombat.ZombieCone, introBudget.IntroZombieTypeIndex);
        Assert.Equal(0, introBudget.SpendBudget);
    }

    [Fact]
    public void Level10_AppliesLevelPointMultiplier()
    {
        var plan = LevelInterpreter.Interpret(Data.GetLevel(10), Data);
        var points = plan.Waves.Points!;

        Assert.Equal(20, plan.Waves.WaveCount);
        Assert.Equal(3.0, points.PointMultiplier);
        Assert.True(plan.Waves.IsFlagWave(9));
        Assert.True(plan.Waves.IsFlagWave(19));
        Assert.Equal(19, points.Budgets[19].SpendBudget);
        Assert.Contains(SimCombat.ZombieBucket, points.Budgets[19].MissingZombieTypeIndices);
    }

    [Fact]
    public void ScriptMode_PlansExplicitWaves()
    {
        using var temp = new TempDirectory();
        var level = LevelJsonTestHelper.DefaultLevel();
        level["waves"] = new JsonObject
        {
            ["mode"] = "script",
            ["count"] = 2,
            ["firstCountdown"] = 50,
            ["script"] = new JsonArray(
                new JsonObject { ["countdown"] = 50, ["zombies"] = new JsonArray("ZOMBIE") },
                new JsonObject
                {
                    ["countdown"] = 10,
                    ["flag"] = true,
                    ["zombies"] = new JsonArray("ZOMBIE", "FLAG_ZOMBIE"),
                }),
        };
        var path = LevelJsonTestHelper.WriteFile(level, temp.Path);
        var data = GameDataLoader.LoadEmbedded(new LevelLoadOptions { FilePath = path });

        var plan = LevelInterpreter.Interpret(data.GetLevel(51), data);
        Assert.Equal(WaveMode.Script, plan.Waves.Mode);
        Assert.Equal(2, plan.Waves.WaveCount);
        Assert.Equal(50, plan.Waves.FirstCountdownTicks);
        Assert.Equal(2, plan.Waves.ScriptWaves.Count);
        Assert.Equal(new[] { SimCombat.ZombieNormal }, plan.Waves.ScriptWaves[0].ZombieTypeIndices.ToArray());
        Assert.Equal(new[] { SimCombat.ZombieNormal, SimCombat.ZombieFlag }, plan.Waves.ScriptWaves[1].ZombieTypeIndices.ToArray());
        Assert.False(plan.Waves.IsFlagWave(0));
        Assert.True(plan.Waves.IsFlagWave(1));
        Assert.True(plan.Waves.IsHugeWave(1));
        Assert.Null(plan.Waves.Points);
    }

    [Fact]
    public void LegacyLevelDef_IsSynthesizedIntoAPlan()
    {
        var data = Data;
        var source = data.GetLevel(1);
        var legacy = new LevelDef
        {
            Index = source.Index,
            Id = source.Id,
            Area = source.Area,
            Sub = source.Sub,
            Background = source.Background,
            Rows = source.Rows,
            PlayableRows = source.PlayableRows.ToList(),
            WaveCount = 4,
            StartingSun = 150,
            FirstWaveCountdownTicks = 1800,
            AvailableSeedCount = 1,
            AllowedZombies = source.AllowedZombies.ToList(),
            Waves =
            {
                new LevelWaveDef { CountdownTicks = 1800, Zombies = new List<int> { SimCombat.ZombieNormal } },
                new LevelWaveDef { CountdownTicks = 2700, Zombies = new List<int> { SimCombat.ZombieNormal } },
                new LevelWaveDef { CountdownTicks = 2700, Zombies = new List<int> { SimCombat.ZombieNormal } },
                new LevelWaveDef { CountdownTicks = 2700, Zombies = new List<int> { SimCombat.ZombieNormal } },
            },
        };
        var levels = data.Levels.Select(level => level.Index == 1 ? legacy : level).ToList();
        var legacyData = new GameData(data.VersionProfile, data.Plants, data.Zombies, levels, data.Waves);

        var plan = LevelInterpreter.Interpret(legacyData.GetLevel(1), legacyData);

        Assert.Equal(WaveMode.Script, plan.Waves.Mode);
        Assert.Equal(4, plan.Waves.WaveCount);
        Assert.Equal(1800, plan.Waves.FirstCountdownTicks);
        Assert.Single(plan.Cards);
        Assert.False(plan.Waves.IsFlagWave(0));
    }

    [Fact]
    public void LevelDefinition_ExposesPlan()
    {
        var level = Data.GetLevel(3);
        var plan = LevelInterpreter.Interpret(level, Data);

        Assert.Equal("1-3", level.Definition.Id);
        Assert.Equal("1-3", plan.Id);
        Assert.Equal(8, plan.Waves.WaveCount);
        Assert.Equal(BoardGeometry.RowsFor(plan.Terrain), plan.Rows);
        Assert.Equal(5, plan.PlayableRows.Count);
    }
}
