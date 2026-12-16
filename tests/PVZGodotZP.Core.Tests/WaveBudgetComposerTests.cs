using System.Text.Json;
using System.Text.Json.Nodes;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.Simulation;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>
/// Conformance for the single production wave-composition path.
/// The 10 reverse-engineered vectors are executed through the same WaveBudgetComposer.ComposeWave
/// per-wave rule entry that ComposeSchedule (called once at LevelRuntime init since r41/B17) uses,
/// plus synthetic budgets for every selection rule and
/// regression tests that the embedded 1-1/1-2 JSON budgets remain RNG-compatible.
/// </summary>
public class WaveBudgetComposerTests
{
    [Fact]
    public void ComposesExactlyTheReverseEngineeredCompositionVectors_ThroughProductionEntry()
    {
        var data = GameDataLoader.LoadEmbedded();
        var fixturePath = Path.Combine(AppContext.BaseDirectory, "Fixtures", "wave_composition_vectors.json");
        Assert.True(File.Exists(fixturePath), $"missing fixture: {fixturePath}");

        var fixture = JsonNode.Parse(File.ReadAllText(fixturePath))!;
        var composition = fixture["composition"]!.AsArray();
        Assert.Equal(10, composition.Count);

        foreach (var vector in composition)
        {
            var levelId = vector!["level"]!.GetValue<string>();
            var seed = (uint)vector["seed"]!.GetValue<int>();
            var level = data.Levels.First(item => item.Id == levelId);
            var plan = LevelInterpreter.Interpret(level, data);
            Assert.NotNull(plan.Waves.Points);
            Assert.NotEmpty(plan.Waves.Points!.Budgets);

            // Historical lazy per-wave oracle: SpawnWave used to call ComposeWave on demand;
            // since r41/B17 LevelRuntime instead calls ComposeSchedule once at init (see
            // WavePregenR41Tests). The per-wave rules and one-draw-per-pick stream are unchanged.
            var rng = new Mt19937(seed);
            var waves = new List<int[]>();
            for (var waveIndex = 0; waveIndex < plan.Waves.WaveCount; waveIndex++)
            {
                var wave = WaveBudgetComposer.ComposeWave(plan.Waves, data, rng, waveIndex);
                waves.Add(wave.ToArray());
            }

            var expected = vector["waves"]!.AsArray();
            Assert.Equal(expected.Count, waves.Count);
            for (var waveIndex = 0; waveIndex < expected.Count; waveIndex++)
            {
                var expectedIds = expected[waveIndex]!.AsArray()
                    .Select(node => node!.GetValue<string>())
                    .ToArray();
                var actualIds = waves[waveIndex]
                    .Select(typeIndex => data.GetZombie(typeIndex).Id)
                    .ToArray();
                Assert.Equal(expectedIds, actualIds);
            }
        }
    }

    [Fact]
    public void WholeScheduleOverload_UsesTheSamePerWaveComposer()
    {
        var data = GameDataLoader.LoadEmbedded();
        var zombiesByType = data.Zombies.ToDictionary(zombie => zombie.TypeIndex);
        var plan = LevelInterpreter.Interpret(data.GetLevel(5), data);
        var points = plan.Waves.Points!;

        var viaWholeSchedule = WaveBudgetComposer.Compose(points, zombiesByType, new Mt19937(12345));
        var viaPerWave = new List<int[]>();
        var rng = new Mt19937(12345);
        for (var waveIndex = 0; waveIndex < plan.Waves.WaveCount; waveIndex++)
            viaPerWave.Add(WaveBudgetComposer.ComposeWave(plan.Waves, data, rng, waveIndex).ToArray());

        Assert.Equal(viaPerWave.Count, viaWholeSchedule.Count);
        for (var waveIndex = 0; waveIndex < viaPerWave.Count; waveIndex++)
            Assert.Equal(viaPerWave[waveIndex], viaWholeSchedule[waveIndex].ToArray());
    }

    [Fact]
    public void WeightedPick_UsesOneCumulativeRollOverEligibleWeights()
    {
        // 80% / 20% by PickWeight. The allowed list is deliberately reversed so ascending
        // type-index accumulation order is part of the asserted contract.
        var zombies = Defs(
            MakeZombie(typeIndex: 0, value: 1, weight: 4000),
            MakeZombie(typeIndex: 1, value: 1, weight: 1000));
        var rules = Rules(new[] { Budget(0, spend: 1) }, allowed: new[] { 1, 0 });
        var pickedWeightOne = 0;
        var pickedWeightFourThousand = 0;

        for (uint seed = 0; seed < 2000; seed++)
        {
            // Ghidra-verified model: one Rand(sumWeights) roll per spend pick, first cumulative
            // weight strictly above the roll wins.
            var roll = new Mt19937(seed).NextBelow(4000 + 1000);
            var expected = roll < 4000 ? 0 : 1;
            var wave = WaveBudgetComposer.ComposeWave(rules, zombies, new Mt19937(seed), rules.Budgets[0]);
            Assert.Equal(expected, Assert.Single(wave));
            if (expected == 0) pickedWeightFourThousand++; else pickedWeightOne++;
        }

        Assert.InRange(pickedWeightOne, 300, 500);
        Assert.True(pickedWeightFourThousand > pickedWeightOne * 3);
    }

    [Fact]
    public void ZeroWeightAndNotYetAllowedTypes_AreSkippedWithoutStealingWeight()
    {
        var zombies = Defs(
            MakeZombie(typeIndex: 0, value: 1, weight: 4000),
            MakeZombie(typeIndex: 1, value: 1, weight: 0),
            MakeZombie(typeIndex: 2, value: 1, weight: 4000));
        var rules = Rules(new[] { Budget(0, spend: 1) }, allowed: new[] { 2, 1, 0 });
        var sawZero = false;
        var sawTwo = false;

        for (uint seed = 0; seed < 600; seed++)
        {
            var roll = new Mt19937(seed).NextBelow(4000 + 4000);
            var expected = roll < 4000 ? 0 : 2;
            var wave = WaveBudgetComposer.ComposeWave(rules, zombies, new Mt19937(seed), rules.Budgets[0]);
            Assert.Equal(expected, Assert.Single(wave));
            sawZero |= expected == 0;
            sawTwo |= expected == 2;
        }

        Assert.True(sawZero && sawTwo);
    }

    [Fact]
    public void FirstAllowedWave_IsOneBasedAndExcludesFutureTypesFromTheWeightSum()
    {
        var ruleOne = MakeZombie(typeIndex: 0, value: 1, weight: 10, firstAllowedWave: 1);
        var ruleThree = MakeZombie(typeIndex: 1, value: 1, weight: 100_000, firstAllowedWave: 3);
        var zombies = Defs(ruleOne, ruleThree);
        var rules = Rules(
            new[] { Budget(0, spend: 2), Budget(1, spend: 2), Budget(2, spend: 2) },
            allowed: new[] { 1, 0 });
        var schedule = PointsSchedule(3, rules);

        // Waves 0 and 1 (budget.Index + 1 = 1 and 2) cannot pick the weight-100000 type.
        foreach (var waveIndex in new[] { 0, 1 })
        {
            for (uint seed = 0; seed < 16; seed++)
            {
                var wave = WaveBudgetComposer.ComposeWave(schedule, zombies, new Mt19937(seed), waveIndex);
                Assert.Equal(new[] { 0, 0 }, wave.ToArray());
            }
        }

        // Wave index 2 is the third wave: FirstAllowedWave=3 has now arrived and dominates.
        var pickedFutureType = 0;
        for (uint seed = 0; seed < 64; seed++)
        {
            var wave = WaveBudgetComposer.ComposeWave(schedule, zombies, new Mt19937(seed), 2);
            Assert.Equal(2, wave.Count);
            Assert.All(wave, typeIndex => Assert.InRange(typeIndex, 0, 1));
            pickedFutureType += wave.Count(typeIndex => typeIndex == 1);
        }
        Assert.True(pickedFutureType > 0);
    }

    [Fact]
    public void UnaffordableTypes_AreSkippedBeforeTheRoll_AndRemainingPointsMayStayUnspent()
    {
        var zombies = Defs(
            MakeZombie(typeIndex: 0, value: 1, weight: 4000),
            MakeZombie(typeIndex: 1, value: 3, weight: 1_000_000));
        var rules = Rules(new[] { Budget(0, spend: 2) }, allowed: new[] { 1, 0 });

        // The 3-point 1,000,000-weight type is not eligible while only 2 points remain.
        for (uint seed = 0; seed < 24; seed++)
        {
            var wave = WaveBudgetComposer.ComposeWave(rules, zombies, new Mt19937(seed), rules.Budgets[0]);
            Assert.Equal(new[] { 0, 0 }, wave.ToArray());
        }

        // No affordable extra type: stop legally with the forced zombie, spend nothing, draw nothing.
        var expensiveOnly = Defs(
            MakeZombie(typeIndex: 5, value: 4, weight: 0),
            MakeZombie(typeIndex: 1, value: 5, weight: 4000));
        var forcedOnlyRules = Rules(new[] { Budget(0, spend: 2, forced: new[] { 5 }) }, allowed: new[] { 1 });
        var forcedRng = new Mt19937(7);
        var hashBefore = forcedRng.StateHash();
        var forcedWave = WaveBudgetComposer.ComposeWave(
            forcedOnlyRules, expensiveOnly, forcedRng, forcedOnlyRules.Budgets[0]);
        Assert.Equal(new[] { 5 }, forcedWave.ToArray());
        Assert.Equal(hashBefore, forcedRng.StateHash());

        // 4 points buy one 3-point zombie; the leftover 1 point stays unspent (no overspend, no fallback).
        var leftoverZombies = Defs(MakeZombie(typeIndex: 2, value: 3, weight: 4000));
        var leftoverRules = Rules(new[] { Budget(0, spend: 4) }, allowed: new[] { 2 });
        var leftoverWave = WaveBudgetComposer.ComposeWave(
            leftoverRules, leftoverZombies, new Mt19937(11), leftoverRules.Budgets[0]);
        Assert.Equal(new[] { 2 }, leftoverWave.ToArray());
        Assert.True(leftoverZombies[2].Value <= 4);
    }

    [Fact]
    public void MaxZombiesPerWave_CapsPicksAndCountsForcedAndMissingZombies()
    {
        var zombies = Defs(
            MakeZombie(typeIndex: 0, value: 1, weight: 4000),
            MakeZombie(typeIndex: 4, value: 9, weight: 0),
            MakeZombie(typeIndex: 5, value: 9, weight: 0));

        var cappedRules = Rules(new[] { Budget(0, spend: 10) }, allowed: new[] { 0 }, maxZombies: 3);
        var cappedRng = new Mt19937(99);
        var capped = WaveBudgetComposer.ComposeWave(cappedRules, zombies, cappedRng, cappedRules.Budgets[0]);
        Assert.Equal(new[] { 0, 0, 0 }, capped.ToArray());
        // Exactly three rolls were consumed: no fourth roll and no 100-iteration guard.
        var oracle = new Mt19937(99);
        for (var i = 0; i < 3; i++) oracle.NextUInt31();
        Assert.Equal(oracle.StateHash(), cappedRng.StateHash());

        var withForcedRules = Rules(
            new[] { Budget(0, spend: 10, forced: new[] { 4, 4 }, missing: new[] { 5 }) },
            allowed: new[] { 0 },
            maxZombies: 4);
        var withForced = WaveBudgetComposer.ComposeWave(
            withForcedRules, zombies, new Mt19937(99), withForcedRules.Budgets[0]);
        Assert.Equal(new[] { 4, 4, 5, 0 }, withForced.ToArray());

        var fullRules = Rules(
            new[] { Budget(0, spend: 10, forced: new[] { 4, 4 }, missing: new[] { 5 }) },
            allowed: new[] { 0 },
            maxZombies: 3);
        var fullRng = new Mt19937(99);
        var fullHash = fullRng.StateHash();
        var full = WaveBudgetComposer.ComposeWave(fullRules, zombies, fullRng, fullRules.Budgets[0]);
        Assert.Equal(new[] { 4, 4, 5 }, full.ToArray());
        Assert.Equal(fullHash, fullRng.StateHash());
    }

    [Fact]
    public void ForcedThenMissing_KeepAuthoredOrderAndDoNotConsumeSpendPoints()
    {
        var zombies = Defs(
            MakeZombie(typeIndex: 0, value: 1, weight: 4000),
            MakeZombie(typeIndex: 4, value: 9, weight: 0),
            MakeZombie(typeIndex: 5, value: 9, weight: 0),
            MakeZombie(typeIndex: 6, value: 9, weight: 0));
        var rules = Rules(
            new[] { Budget(0, spend: 2, forced: new[] { 6, 4 }, missing: new[] { 5 }) },
            allowed: new[] { 0 });

        var wave = WaveBudgetComposer.ComposeWave(rules, zombies, new Mt19937(123), rules.Budgets[0]);

        // Forced (6,4), then missing (5), then two 1-point picks. Forced/missing values of 9
        // are not charged: 2 spend points remain and buy exactly two ordinary zombies.
        Assert.Equal(new[] { 6, 4, 5, 0, 0 }, wave.ToArray());
    }

    [Fact]
    public void Waves_AreLookedUpByDeclaredBudgetIndex_NotListPosition()
    {
        var zombies = Defs(
            MakeZombie(typeIndex: 0, value: 1, weight: 4000),
            MakeZombie(typeIndex: 6, value: 1, weight: 0),
            MakeZombie(typeIndex: 7, value: 1, weight: 0));
        var rules = Rules(
            new[] { Budget(1, spend: 0, forced: new[] { 6 }), Budget(0, spend: 0, forced: new[] { 7 }) },
            allowed: new[] { 0 });
        var schedule = PointsSchedule(2, rules);

        Assert.Equal(new[] { 7 }, WaveBudgetComposer.ComposeWave(schedule, zombies, new Mt19937(1), 0).ToArray());
        Assert.Equal(new[] { 6 }, WaveBudgetComposer.ComposeWave(schedule, zombies, new Mt19937(1), 1).ToArray());

        var whole = WaveBudgetComposer.Compose(rules, zombies, new Mt19937(1));
        Assert.Equal(new[] { 7 }, whole[0].ToArray());
        Assert.Equal(new[] { 6 }, whole[1].ToArray());
    }

    [Fact]
    public void EmptyOrMissingBudgets_FailLoudlyInsteadOfSpawningTypeZero()
    {
        var data = GameDataLoader.LoadEmbedded();
        var zombies = Defs(MakeZombie(typeIndex: 0, value: 1, weight: 4000));
        var emptyRules = Rules(Array.Empty<PlannedWaveBudget>(), allowed: new[] { 0 });

        var scheduleError = Assert.Throws<WaveCompositionException>(() =>
        {
            WaveBudgetComposer.Compose(emptyRules, zombies, new Mt19937(1));
        });
        Assert.Contains("budget", scheduleError.Message.ToLowerInvariant());

        var missingBudget = Assert.Throws<WaveCompositionException>(() =>
        {
            WaveBudgetComposer.ComposeWave(PointsSchedule(1, emptyRules), data, new Mt19937(1), 0);
        });
        Assert.Contains("Wave 0".ToLowerInvariant(), missingBudget.Message.ToLowerInvariant());
        Assert.Contains("budget", missingBudget.Message.ToLowerInvariant());

        // A hole in the budget indices must not fall through to type 0, and must not consume RNG.
        var holeRules = Rules(new[] { Budget(0, spend: 1), Budget(2, spend: 1) }, allowed: new[] { 0 });
        var holeSchedule = PointsSchedule(3, holeRules);
        var holeRng = new Mt19937(5);
        var hashBefore = holeRng.StateHash();
        var holeError = Assert.Throws<WaveCompositionException>(() =>
        {
            WaveBudgetComposer.ComposeWave(holeSchedule, zombies, holeRng, 1);
        });
        Assert.Contains("Wave 1".ToLowerInvariant(), holeError.Message.ToLowerInvariant());
        Assert.Equal(hashBefore, holeRng.StateHash());

        var withoutRules = new LevelWaveSchedule { Mode = WaveMode.Points, WaveCount = 1, Points = null };
        Assert.Throws<WaveCompositionException>(() =>
        {
            WaveBudgetComposer.ComposeWave(withoutRules, data, new Mt19937(1), 0);
        });

        // A budget with no forced/missing zombies and nothing affordable is also an explicit error.
        var unaffordableRules = Rules(new[] { Budget(0, spend: 2) }, allowed: new[] { 1 });
        var unaffordableZombies = Defs(MakeZombie(typeIndex: 1, value: 5, weight: 4000));
        var emptyError = Assert.Throws<WaveCompositionException>(() =>
        {
            WaveBudgetComposer.ComposeWave(unaffordableRules, unaffordableZombies, new Mt19937(1),
                unaffordableRules.Budgets[0]);
        });
        Assert.Contains("no zombies", emptyError.Message.ToLowerInvariant());
    }

    [Fact]
    public void MissingZombieDefinitions_ThrowBeforeConsumingRng()
    {
        var zombies = Defs(MakeZombie(typeIndex: 0, value: 1, weight: 4000));
        var rules = Rules(new[] { Budget(0, spend: 1) }, allowed: new[] { 0, 999 });
        var rng = new Mt19937(7);
        var hashBefore = rng.StateHash();

        var error = Assert.Throws<WaveCompositionException>(() =>
        {
            WaveBudgetComposer.ComposeWave(rules, zombies, rng, rules.Budgets[0]);
        });
        Assert.Contains("999", error.Message);
        Assert.Equal(hashBefore, rng.StateHash());

        var missingForced = Rules(new[] { Budget(0, spend: 1, forced: new[] { 777 }) }, allowed: new[] { 0 });
        Assert.Throws<WaveCompositionException>(() =>
        {
            WaveBudgetComposer.ComposeWave(missingForced, zombies, new Mt19937(7), missingForced.Budgets[0]);
        });
    }

    [Fact]
    public void ScriptWaves_UseTheirAuthoredListsAndNeverFabricateZombieZero()
    {
        var zombies = Defs(
            MakeZombie(typeIndex: 0, value: 1, weight: 0),
            MakeZombie(typeIndex: 1, value: 1, weight: 0));
        var schedule = new LevelWaveSchedule
        {
            Mode = WaveMode.Script,
            WaveCount = 3,
            ScriptWaves = new[]
            {
                new PlannedWave { Index = 0, ZombieTypeIndices = new[] { 1, 0 } },
                new PlannedWave { Index = 2, ZombieTypeIndices = Array.Empty<int>() },
            },
        };

        Assert.Equal(new[] { 1, 0 }, WaveBudgetComposer.ComposeWave(schedule, zombies, new Mt19937(1), 0).ToArray());
        Assert.Empty(WaveBudgetComposer.ComposeWave(schedule, zombies, new Mt19937(1), 2));
        Assert.Throws<WaveCompositionException>(() =>
        {
            WaveBudgetComposer.ComposeWave(schedule, zombies, new Mt19937(1), 1);
        });
    }

    [Fact]
    public void Embedded11And12_ComposeFromJsonBudgets_WithLegacyOneDrawPerPickRngStream()
    {
        var data = GameDataLoader.LoadEmbedded();
        var expectations = new Dictionary<int, int[][]>
        {
            [1] = new[]
            {
                new[] { 0 }, new[] { 0 }, new[] { 0 }, new[] { 0, 0 },
            },
            [2] = new[]
            {
                new[] { 0 }, new[] { 0 }, new[] { 0 }, new[] { 0, 0 }, new[] { 0, 0 },
                new[] { 0, 0, 1, 0, 0 },
            },
        };

        foreach (var pair in expectations)
        {
            var plan = LevelInterpreter.Interpret(data.GetLevel(pair.Key), data);
            Assert.Equal(WaveMode.Points, plan.Waves.Mode);
            var points = plan.Waves.Points!;
            Assert.Equal(pair.Value.Length, plan.Waves.WaveCount);
            Assert.Equal(plan.Waves.WaveCount, points.Budgets.Count);

            foreach (var seed in new uint[] { 42, 12345, 20261213 })
            {
                var rng = new Mt19937(seed);
                // Legacy SpawnWave used NextBelow(pool.Count) with pool=[ZOMBIE] (one raw
                // NextUInt31 per spend pick). The shared composer uses NextBelow(totalWeight)
                // with totalWeight=4000: still exactly one raw draw per spend pick.
                var legacyStream = new Mt19937(seed);
                for (var waveIndex = 0; waveIndex < plan.Waves.WaveCount; waveIndex++)
                {
                    var wave = WaveBudgetComposer.ComposeWave(plan.Waves, data, rng, waveIndex);
                    Assert.Equal(pair.Value[waveIndex], wave.ToArray());

                    var budget = points.Budgets.Single(item => item.Index == waveIndex);
                    var spendPicks = wave.Count - budget.ForcedZombieTypeIndices.Count
                                      - budget.MissingZombieTypeIndices.Count;
                    for (var draw = 0; draw < spendPicks; draw++)
                        legacyStream.NextUInt31();
                    Assert.Equal(legacyStream.StateHash(), rng.StateHash());
                }

                Assert.Equal(legacyStream.StateHash(), rng.StateHash());
            }
        }
    }

    [Fact]
    public void AllEmbeddedLevels_ComposeEveryBudgetWithinJsonLimits()
    {
        var data = GameDataLoader.LoadEmbedded();
        var zombies = data.Zombies.ToDictionary(zombie => zombie.TypeIndex);
        var rng = new Mt19937(12345);
        var levelCount = 0;
        var waveCount = 0;

        foreach (var level in data.Levels)
        {
            var plan = LevelInterpreter.Interpret(level, data);
            if (string.Equals(plan.MinigameMode, "whack_a_zombie", StringComparison.Ordinal))
            {
                // Whack-a-Zombie does not use point budgets; the empty carrier must stay empty.
                Assert.NotNull(plan.Waves.Points);
                Assert.Empty(plan.Waves.Points!.Budgets);
                continue;
            }
            Assert.Equal(WaveMode.Points, plan.Waves.Mode);
            var points = plan.Waves.Points!;
            Assert.Equal(plan.Waves.WaveCount, points.Budgets.Count);
            levelCount++;

            for (var waveIndex = 0; waveIndex < plan.Waves.WaveCount; waveIndex++)
            {
                var budget = points.Budgets.Single(item => item.Index == waveIndex);
                var wave = WaveBudgetComposer.ComposeWave(plan.Waves, data, rng, waveIndex);
                waveCount++;

                Assert.NotEmpty(wave);
                Assert.True(wave.Count <= points.MaxZombiesPerWave,
                    $"{level.Id} wave {waveIndex}: {wave.Count} zombies exceeds max {points.MaxZombiesPerWave}");
                Assert.True(wave.Count >= budget.ForcedZombieTypeIndices.Count + budget.MissingZombieTypeIndices.Count);
                Assert.Equal(budget.ForcedZombieTypeIndices.ToArray(),
                    wave.Take(budget.ForcedZombieTypeIndices.Count).ToArray());
                Assert.Equal(budget.MissingZombieTypeIndices.ToArray(),
                    wave.Skip(budget.ForcedZombieTypeIndices.Count)
                        .Take(budget.MissingZombieTypeIndices.Count).ToArray());

                var picked = wave.Skip(budget.ForcedZombieTypeIndices.Count + budget.MissingZombieTypeIndices.Count)
                    .ToArray();
                var spent = 0;
                foreach (var typeIndex in picked)
                {
                    Assert.Contains(typeIndex, points.AllowedZombieTypeIndices);
                    var def = zombies[typeIndex];
                    Assert.True(def.PickWeight > 0);
                    Assert.True(def.FirstAllowedWave <= budget.Index + 1,
                        $"{level.Id} wave {waveIndex}: type {def.Id} is not allowed before wave {def.FirstAllowedWave}");
                    Assert.True(def.Value <= budget.SpendBudget);
                    spent += def.Value;
                }
                Assert.True(spent <= budget.SpendBudget,
                    $"{level.Id} wave {waveIndex}: spent {spent} > budget {budget.SpendBudget}");
            }
        }

        Assert.Equal(49, levelCount);
        Assert.True(waveCount > 0);
    }

    [Fact]
    public void EditingJsonBudget_ChangesGeneratedWave_WithNoCodeChange()
    {
        var data = GameDataLoader.LoadEmbedded();
        var baselinePlan = LevelInterpreter.Interpret(data.GetLevel(1), data);
        var baseline = ComposeAllWaves(baselinePlan.Waves, data, seed: 42);
        Assert.Equal(new[] { 1, 1, 1, 2 }, baseline.Select(wave => wave.Length).ToArray());

        var assembly = typeof(GameDataLoader).Assembly;
        var resourceName = assembly.GetManifestResourceNames()
            .Single(name => name.EndsWith("Levels.1-1.json", StringComparison.Ordinal));
        using var stream = assembly.GetManifestResourceStream(resourceName)!;
        var root = JsonNode.Parse(stream)!.AsObject();
        // Only the JSON changes: wave 0's spendBudget goes from 1 point to 3 points.
        root["waves"]!["points"]!["budgets"]![0]!["spendBudget"] = 3;

        using var temp = new TempDirectory();
        var path = Path.Combine(temp.Path, "1-1.json");
        File.WriteAllText(path, root.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
        var changedData = GameDataLoader.LoadEmbedded(new LevelLoadOptions
        {
            IncludeEmbedded = true,
            ExtraFiles = new[] { path },
        });
        var changedPlan = LevelInterpreter.Interpret(changedData.GetLevel(1), changedData);
        var changed = ComposeAllWaves(changedPlan.Waves, changedData, seed: 42);

        Assert.Equal(new[] { 3, 1, 1, 2 }, changed.Select(wave => wave.Length).ToArray());
        Assert.NotEqual(baseline[0].Length, changed[0].Length);
        Assert.All(changed[0], typeIndex => Assert.Equal(SimCombat.ZombieNormal, typeIndex));
        // Unedited waves keep their JSON-driven counts.
        Assert.Equal(baseline.Skip(1).Select(wave => wave.Length), changed.Skip(1).Select(wave => wave.Length));
    }

    private static Dictionary<int, ZombieDef> Defs(params ZombieDef[] zombies) =>
        zombies.ToDictionary(zombie => zombie.TypeIndex);

    private static ZombieDef MakeZombie(
        int typeIndex,
        int value = 1,
        int weight = 4000,
        int firstAllowedWave = 1) =>
        new()
        {
            TypeIndex = typeIndex,
            Id = $"TEST_ZOMBIE_{typeIndex}",
            Value = value,
            PickWeight = weight,
            FirstAllowedWave = firstAllowedWave,
            StartingLevel = 1,
        };

    private static PlannedWaveBudget Budget(
        int index,
        int spend,
        int[]? forced = null,
        int[]? missing = null) =>
        new()
        {
            Index = index,
            SpendBudget = spend,
            ForcedZombieTypeIndices = forced ?? Array.Empty<int>(),
            MissingZombieTypeIndices = missing ?? Array.Empty<int>(),
        };

    private static ResolvedPointRules Rules(
        IEnumerable<PlannedWaveBudget> budgets,
        int[] allowed,
        int maxZombies = 50) =>
        new()
        {
            Budgets = budgets.ToArray(),
            AllowedZombieTypeIndices = allowed,
            MaxZombiesPerWave = maxZombies,
        };

    private static LevelWaveSchedule PointsSchedule(int waveCount, ResolvedPointRules rules) =>
        new()
        {
            Mode = WaveMode.Points,
            WaveCount = waveCount,
            Points = rules,
        };

    private static List<int[]> ComposeAllWaves(LevelWaveSchedule schedule, GameData data, uint seed)
    {
        var rng = new Mt19937(seed);
        var waves = new List<int[]>(schedule.WaveCount);
        for (var waveIndex = 0; waveIndex < schedule.WaveCount; waveIndex++)
            waves.Add(WaveBudgetComposer.ComposeWave(schedule, data, rng, waveIndex).ToArray());
        return waves;
    }
}
