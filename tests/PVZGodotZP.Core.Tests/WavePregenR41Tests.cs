using System.Text.Json.Nodes;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.Simulation;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>
/// r41/B17: production calls ComposeSchedule once at LevelRuntime construction (original
/// Board::InitLevel → PickZombieWaves). These tests pin the init-time table to the unchanged
/// per-wave rules: all 50 embedded point schedules, script schedules, forced/missing prefixes,
/// budget limits, and the RNG draw order (all composition draws first, in ascending wave index).
/// </summary>
public class WavePregenR41Tests
{
    [Fact]
    public void ComposeSchedule_ReproducesReverseEngineeredCompositionVectors()
    {
        var data = GameDataLoader.LoadEmbedded();
        var fixturePath = Path.Combine(AppContext.BaseDirectory, "Fixtures", "wave_composition_vectors.json");
        Assert.True(File.Exists(fixturePath), $"missing fixture: {fixturePath}");
        var composition = JsonNode.Parse(File.ReadAllText(fixturePath))!["composition"]!.AsArray();
        Assert.Equal(10, composition.Count);
        foreach (var vector in composition)
        {
            var levelId = vector!["level"]!.GetValue<string>();
            var seed = (uint)vector["seed"]!.GetValue<int>();
            var plan = LevelInterpreter.Interpret(data.Levels.First(level => level.Id == levelId), data);
            var waves = WaveBudgetComposer.ComposeSchedule(plan.Waves, data, new Mt19937(seed));
            var expectedWaves = vector["waves"]!.AsArray();
            Assert.Equal(expectedWaves.Count, waves.Count);
            for (var waveIndex = 0; waveIndex < expectedWaves.Count; waveIndex++)
            {
                var expectedIds = expectedWaves[waveIndex]!.AsArray()
                    .Select(node => node!.GetValue<string>()).ToArray();
                var actualIds = waves[waveIndex].Select(typeIndex => data.GetZombie(typeIndex).Id).ToArray();
                Assert.Equal(expectedIds, actualIds);
            }
        }
    }

    [Fact]
    public void ComposeSchedule_All50EmbeddedLevels_MatchesConsecutivePerWaveRules_AndBudgetInvariants()
    {
        var data = GameDataLoader.LoadEmbedded();
        var zombies = data.Zombies.ToDictionary(zombie => zombie.TypeIndex);
        Assert.Equal(50, data.Levels.Count);
        var totalWaves = 0;

        foreach (var level in data.Levels)
        {
            var plan = LevelInterpreter.Interpret(level, data);
            if (string.Equals(plan.MinigameMode, "whack_a_zombie", StringComparison.Ordinal))
            {
                Assert.NotNull(plan.Waves.Points);
                Assert.Empty(plan.Waves.Points!.Budgets);
                continue;
            }
            Assert.Equal(WaveMode.Points, plan.Waves.Mode);
            var points = plan.Waves.Points!;
            Assert.Equal(plan.Waves.WaveCount, points.Budgets.Count);

            var rng = new Mt19937(20261213);
            var schedule = WaveBudgetComposer.ComposeSchedule(plan.Waves, data, rng);
            Assert.Equal(plan.Waves.WaveCount, schedule.Count);

            // Oracle 1: the old per-wave entry called consecutively in wave-index order.
            var perWaveRng = new Mt19937(20261213);
            // Oracle 2: the pre-existing whole-budget Compose overload.
            var wholeRng = new Mt19937(20261213);
            var viaRules = WaveBudgetComposer.Compose(points, zombies, wholeRng);
            Assert.Equal(viaRules.Count, schedule.Count);

            for (var waveIndex = 0; waveIndex < schedule.Count; waveIndex++)
            {
                totalWaves++;
                var viaPerWave = WaveBudgetComposer.ComposeWave(plan.Waves, zombies, perWaveRng, waveIndex);
                Assert.Equal(viaPerWave.ToArray(), schedule[waveIndex].ToArray());
                Assert.Equal(viaRules[waveIndex].ToArray(), schedule[waveIndex].ToArray());

                var budget = points.Budgets.Single(item => item.Index == waveIndex);
                var wave = schedule[waveIndex];
                Assert.NotEmpty(wave);
                Assert.True(wave.Count <= points.MaxZombiesPerWave,
                    $"{level.Id} wave {waveIndex}: {wave.Count} exceeds {points.MaxZombiesPerWave}");
                Assert.True(wave.Count >= budget.ForcedZombieTypeIndices.Count + budget.MissingZombieTypeIndices.Count);
                Assert.Equal(budget.ForcedZombieTypeIndices.ToArray(),
                    wave.Take(budget.ForcedZombieTypeIndices.Count).ToArray());
                Assert.Equal(budget.MissingZombieTypeIndices.ToArray(),
                    wave.Skip(budget.ForcedZombieTypeIndices.Count)
                        .Take(budget.MissingZombieTypeIndices.Count).ToArray());

                var spent = 0;
                foreach (var typeIndex in wave.Skip(budget.ForcedZombieTypeIndices.Count + budget.MissingZombieTypeIndices.Count))
                {
                    Assert.Contains(typeIndex, points.AllowedZombieTypeIndices);
                    var def = zombies[typeIndex];
                    Assert.True(def.PickWeight > 0);
                    Assert.True(def.FirstAllowedWave <= waveIndex + 1);
                    Assert.True(def.Value <= budget.SpendBudget);
                    spent += def.Value;
                }
                Assert.True(spent <= budget.SpendBudget,
                    $"{level.Id} wave {waveIndex}: spent {spent} > {budget.SpendBudget}");
            }

            Assert.Equal(perWaveRng.StateHash(), rng.StateHash());
            Assert.Equal(wholeRng.StateHash(), rng.StateHash());
        }

        Assert.True(totalWaves > 800, $"expected the full embedded wave table, got {totalWaves}");
    }

    [Fact]
    public void ComposeSchedule_IsDeterministic_ConsumesAllPicksUpFront_UnlikePerWaveInterleaving()
    {
        var data = GameDataLoader.LoadEmbedded();
        var plan = LevelInterpreter.Interpret(data.GetLevel(3), data); // 1-3: mixed ZOMBIE/CONEHEAD pool
        var firstRng = new Mt19937(12345);
        var secondRng = new Mt19937(12345);
        var first = WaveBudgetComposer.ComposeSchedule(plan.Waves, data, firstRng);
        var second = WaveBudgetComposer.ComposeSchedule(plan.Waves, data, secondRng);
        Assert.Equal(Flatten(first), Flatten(second));
        Assert.Equal(firstRng.StateHash(), secondRng.StateHash());

        // Old lazy production composed wave k at spawn time, after row/x/threshold/countdown
        // draws from earlier waves. Simulate one such intervening battle draw per wave.
        var sawChangedTable = false;
        for (uint seed = 0; seed < 16 && !sawChangedTable; seed++)
        {
            var pregenerated = Flatten(WaveBudgetComposer.ComposeSchedule(plan.Waves, data, new Mt19937(seed)));
            var lazyRng = new Mt19937(seed);
            var lazy = new List<int>();
            for (var waveIndex = 0; waveIndex < plan.Waves.WaveCount; waveIndex++)
            {
                lazy.AddRange(WaveBudgetComposer.ComposeWave(plan.Waves, data, lazyRng, waveIndex));
                lazyRng.NextUInt31(); // e.g. the countdown/threshold roll between SpawnWave calls
            }
            if (!pregenerated.SequenceEqual(lazy))
                sawChangedTable = true;
        }
        Assert.True(sawChangedTable, "precomposing the whole table up front must differ from interleaved lazy composition");
    }

    [Fact]
    public void ComposeSchedule_ScriptMode_CopiesAuthoredLists_ConsumesNoRng_AndKeepsFailures()
    {
        var data = GameDataLoader.LoadEmbedded();
        var complete = new LevelWaveSchedule
        {
            Mode = WaveMode.Script,
            WaveCount = 3,
            ScriptWaves = new[]
            {
                new PlannedWave { Index = 0, ZombieTypeIndices = new[] { 2, 0 } },
                new PlannedWave { Index = 1, ZombieTypeIndices = Array.Empty<int>() },
                new PlannedWave { Index = 2, ZombieTypeIndices = new[] { 0, 0 } },
            },
        };
        var rng = new Mt19937(77);
        var hashBefore = rng.StateHash();
        var waves = WaveBudgetComposer.ComposeSchedule(complete, data, rng);
        Assert.Equal(hashBefore, rng.StateHash());
        Assert.Equal(new[] { 2, 0 }, waves[0].ToArray());
        Assert.Empty(waves[1]);
        Assert.Equal(new[] { 0, 0 }, waves[2].ToArray());

        var missingMiddle = new LevelWaveSchedule
        {
            Mode = WaveMode.Script,
            WaveCount = 3,
            ScriptWaves = new[]
            {
                new PlannedWave { Index = 0, ZombieTypeIndices = new[] { 0 } },
                new PlannedWave { Index = 2, ZombieTypeIndices = new[] { 0 } },
            },
        };
        var missingRng = new Mt19937(77);
        var missingHash = missingRng.StateHash();
        var error = Assert.Throws<WaveCompositionException>(() =>
            WaveBudgetComposer.ComposeSchedule(missingMiddle, data, missingRng));
        Assert.Contains("Wave 1", error.Message);
        Assert.Equal(missingHash, missingRng.StateHash());

        var duplicate = new LevelWaveSchedule
        {
            Mode = WaveMode.Script,
            WaveCount = 1,
            ScriptWaves = new[]
            {
                new PlannedWave { Index = 0, ZombieTypeIndices = new[] { 0 } },
                new PlannedWave { Index = 0, ZombieTypeIndices = new[] { 0 } },
            },
        };
        Assert.Throws<WaveCompositionException>(() =>
            WaveBudgetComposer.ComposeSchedule(duplicate, data, new Mt19937(1)));
    }

    [Fact]
    public void ComposeSchedule_PointsMode_ThrowsForMissingBudgetOrUnknownMode_NoFallback()
    {
        var data = GameDataLoader.LoadEmbedded();
        var hole = new LevelWaveSchedule { Mode = WaveMode.Points, WaveCount = 2, Points = null };
        var error = Assert.Throws<WaveCompositionException>(() =>
            WaveBudgetComposer.ComposeSchedule(hole, data, new Mt19937(5)));
        Assert.Contains("Wave 0", error.Message);

        var unknown = new LevelWaveSchedule { Mode = (WaveMode)99, WaveCount = 1 };
        Assert.Throws<WaveCompositionException>(() =>
            WaveBudgetComposer.ComposeSchedule(unknown, data, new Mt19937(5)));
    }

    [Fact]
    public void ComposeSchedule_UsesDeclaredWaveIndexOrder_NotBudgetListPosition()
    {
        var data = GameDataLoader.LoadEmbedded();
        var zombies = data.Zombies.ToDictionary(zombie => zombie.TypeIndex);
        // Budgets deliberately listed in reverse declared-index order.
        var rules = new ResolvedPointRules
        {
            AllowedZombieTypeIndices = new[] { 0 },
            MaxZombiesPerWave = 50,
            Budgets = new[]
            {
                new PlannedWaveBudget { Index = 1, SpendBudget = 1 },
                new PlannedWaveBudget { Index = 0, SpendBudget = 1 },
            },
        };
        var schedule = new LevelWaveSchedule { Mode = WaveMode.Points, WaveCount = 2, Points = rules };
        var rng = new Mt19937(7);
        var waves = WaveBudgetComposer.ComposeSchedule(schedule, data, rng);
        Assert.Equal(2, waves.Count);
        Assert.All(waves, wave => Assert.Single(wave, typeIndex => typeIndex == 0));

        // Declared index 0 is composed first; index 1 uses the next draw.
        var oracle = new Mt19937(7);
        WaveBudgetComposer.ComposeWave(schedule, zombies, oracle, 0);
        WaveBudgetComposer.ComposeWave(schedule, zombies, oracle, 1);
        Assert.Equal(oracle.StateHash(), rng.StateHash());
        var viaCompose = WaveBudgetComposer.Compose(rules, zombies, new Mt19937(7));
        Assert.Equal(viaCompose[0].ToArray(), waves[0].ToArray());
        Assert.Equal(viaCompose[1].ToArray(), waves[1].ToArray());
    }

    private static List<int> Flatten(IReadOnlyList<IReadOnlyList<int>> waves)
    {
        var flat = new List<int>();
        foreach (var wave in waves)
            flat.AddRange(wave);
        return flat;
    }
}
