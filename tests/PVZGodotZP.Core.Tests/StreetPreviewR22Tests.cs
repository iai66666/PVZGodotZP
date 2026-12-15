using System.Text.Json.Nodes;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.Simulation;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>
/// r22 street preview: count comes from the wave table (flag candidates excluded),
/// positions land uniformly in the original 24 cells (5x5 minus (4,0)), and each
/// slot consumes the original Y-jitter then X-jitter RNG draws.
/// </summary>
public class StreetPreviewR22Tests
{
    private const uint DefaultSeed = 20261213u;
    private static GameData Data => GameDataLoader.LoadEmbedded();

    [Fact]
    public void Embedded11And12_DeriveCountsFromWaveTables_WithoutFixedJsonCount()
    {
        var data = Data;
        foreach (var (levelIndex, expectedCount, expectedCandidates) in new[] { (1, 5, 5), (2, 10, 11) })
        {
            var level = data.GetLevel(levelIndex).Definition;
            var street = level.Intro!.StreetZombies!;
            Assert.Null(street.Count);

            var waves = LevelInterpreter.Interpret(level, data).Waves;
            var preview = StreetPreviewInterpreter.Interpret(street, waves, data, DefaultSeed);
            Assert.False(preview.IsDataOverride);
            Assert.Equal(expectedCount, preview.Count);
            Assert.Equal(expectedCount, preview.DerivedCount);
            Assert.Equal(10, preview.Capacity);
            Assert.Equal(expectedCandidates, preview.CandidateCount);
            Assert.Equal(expectedCandidates, preview.TotalCandidateCount);
            Assert.Equal(SimCombat.ZombieNormal, preview.TypeIndex);
            Assert.Equal("Z_01", preview.ActorId);
            Assert.Equal(expectedCandidates, preview.CandidateTypeIndices.Count);
            Assert.All(preview.CandidateTypeIndices, type => Assert.Equal(SimCombat.ZombieNormal, type));
            Assert.Equal(expectedCandidates, preview.CandidateCounts[SimCombat.ZombieNormal]);
            Assert.DoesNotContain(SimCombat.ZombieFlag, preview.CandidateCounts.Keys);
            // The single-type pools of 1-1/1-2 give the same derived count on every seed.
            foreach (var seed in new uint[] { 0, 1, DefaultSeed + 1, 42 })
                Assert.Equal(expectedCount, StreetPreviewInterpreter.Interpret(street, waves, data, seed).Count);
        }
    }

    [Fact]
    public void Level12_FlagCandidateIsExcluded_SoElevenNormalsPreviewTenPlainZombies()
    {
        var data = Data;
        var level = data.GetLevel(2).Definition;
        var waves = LevelInterpreter.Interpret(level, data).Waves;
        var street = level.Intro!.StreetZombies!;

        // The real budget composition does contain one flag zombie in the final wave.
        var rng = new Mt19937(DefaultSeed);
        var composed = new List<int>();
        for (var waveIndex = 0; waveIndex < waves.WaveCount; waveIndex++)
            composed.AddRange(WaveBudgetComposer.ComposeWave(waves, data, rng, waveIndex));
        Assert.Equal(12, composed.Count);
        Assert.Equal(11, composed.Count(type => type == SimCombat.ZombieNormal));
        Assert.Equal(1, composed.Count(type => type == SimCombat.ZombieFlag));

        var preview = StreetPreviewInterpreter.Interpret(street, waves, data, DefaultSeed);
        Assert.False(preview.IsDataOverride);
        Assert.Equal(SimCombat.ZombieNormal, preview.TypeIndex);
        Assert.Equal("Z_01", preview.ActorId);
        Assert.Equal(11, preview.CandidateCount);
        Assert.Equal(11, preview.TotalCandidateCount);
        Assert.Equal(10, preview.Count); // floor(11 * 10 / 11); total/c both exclude the flag
        Assert.DoesNotContain(SimCombat.ZombieFlag, preview.CandidateTypeIndices);
        Assert.DoesNotContain(SimCombat.ZombieFlag, preview.CandidateCounts.Keys);
    }

    [Fact]
    public void ScriptSchedule_UsesTheSameGenericRatio_ExcludingFlag()
    {
        var data = Data;
        var normal = data.GetZombie("ZOMBIE").TypeIndex;
        var cone = data.GetZombie("CONEHEAD_ZOMBIE").TypeIndex;
        var flag = data.GetZombie("FLAG_ZOMBIE").TypeIndex;
        var street = new LevelStreetZombiesDefinition { Type = "Z_01" };

        // 1 of 11 non-flag candidates -> floor(10/11)=0 -> clamped to the source minimum 1.
        var sparse = ScriptSchedule(new[] { normal, cone, cone, cone, cone, cone, cone, cone, cone, cone, cone, flag });
        var sparsePreview = StreetPreviewInterpreter.Interpret(street, sparse, data, DefaultSeed);
        Assert.Equal(1, sparsePreview.Count);
        Assert.Equal(1, sparsePreview.CandidateCount);
        Assert.Equal(11, sparsePreview.TotalCandidateCount);

        // 4 of 8 non-flag candidates -> floor(40/8)=5, clamped to c=4.
        var capped = ScriptSchedule(new[] { normal, normal, normal, normal, cone, cone, cone, cone });
        var cappedPreview = StreetPreviewInterpreter.Interpret(street, capped, data, DefaultSeed);
        Assert.Equal(4, cappedPreview.Count);
        Assert.Equal(4, cappedPreview.CandidateCount);
        Assert.Equal(8, cappedPreview.TotalCandidateCount);

        // 6 of 10 non-flag candidates -> floor(60/10)=6, plus two flags that must not count.
        var reduced = ScriptSchedule(new[] { normal, normal, normal, normal, normal, normal, cone, cone, cone, cone, flag, flag });
        var reducedPreview = StreetPreviewInterpreter.Interpret(street, reduced, data, DefaultSeed);
        Assert.Equal(6, reducedPreview.Count);
        Assert.Equal(6, reducedPreview.CandidateCount);
        Assert.Equal(10, reducedPreview.TotalCandidateCount);
        Assert.DoesNotContain(flag, reducedPreview.CandidateTypeIndices);
    }

    [Fact]
    public void ExplicitCountOverrideAndOmittedJsonCount_AreBothSupported()
    {
        // Model-level override also works without using the wave table.
        var data = Data;
        var level = data.GetLevel(1).Definition;
        var street = level.Intro!.StreetZombies!;
        var waves = LevelInterpreter.Interpret(level, data).Waves;
        street.Count = 3;
        var overridden = StreetPreviewInterpreter.Interpret(street, waves, data, DefaultSeed);
        Assert.True(overridden.IsDataOverride);
        Assert.Equal(3, overridden.Count);
        Assert.Equal(0, overridden.DerivedCount);
        Assert.Empty(overridden.CandidateTypeIndices);

        street.Count = 0;
        var disabled = StreetPreviewInterpreter.Interpret(street, waves, data, DefaultSeed);
        Assert.True(disabled.IsDataOverride);
        Assert.Equal(0, disabled.Count);

        // JSON: explicit count overrides the derived count...
        using var temp = new ScratchDirectory();
        var overrideJson = EmbeddedLevelJson("1-1");
        var overrideStreet = overrideJson["intro"]!["streetZombies"]!.AsObject();
        Assert.False(overrideStreet.ContainsKey("count"));
        overrideStreet["count"] = 7;
        var overridePath = WriteJson(overrideJson, temp.Path, "override.json");
        var overrideData = GameDataLoader.LoadEmbedded(new LevelLoadOptions { FilePath = overridePath });
        var loadedOverride = overrideData.GetLevel(1).Definition;
        var overridePlan = StreetPreviewInterpreter.Interpret(
            loadedOverride.Intro!.StreetZombies!, LevelInterpreter.Interpret(loadedOverride, overrideData).Waves,
            overrideData, DefaultSeed);
        Assert.True(overridePlan.IsDataOverride);
        Assert.Equal(7, overridePlan.Count);

        // ...and an omitted count is derived from script waves in generic data.
        var derivedJson = EmbeddedLevelJson("1-1");
        derivedJson["intro"]!["streetZombies"]!.AsObject().Remove("count");
        derivedJson["waves"] = new JsonObject
        {
            ["mode"] = "script",
            ["count"] = 4,
            ["firstCountdown"] = 10,
            ["script"] = new JsonArray(
                new JsonObject
                {
                    ["countdown"] = 10,
                    ["zombies"] = new JsonArray("ZOMBIE", "ZOMBIE", "FLAG_ZOMBIE"),
                },
                new JsonObject
                {
                    ["countdown"] = 10,
                    ["zombies"] = new JsonArray("ZOMBIE"),
                },
                new JsonObject
                {
                    ["countdown"] = 10,
                    ["zombies"] = new JsonArray(),
                },
                new JsonObject
                {
                    ["countdown"] = 10,
                    ["zombies"] = new JsonArray(),
                }),
        };
        var derivedPath = WriteJson(derivedJson, temp.Path, "derived.json");
        var derivedData = GameDataLoader.LoadEmbedded(new LevelLoadOptions { FilePath = derivedPath });
        var loadedDerived = derivedData.GetLevel(1).Definition;
        Assert.Null(loadedDerived.Intro!.StreetZombies!.Count);
        var derivedPlan = StreetPreviewInterpreter.Interpret(
            loadedDerived.Intro.StreetZombies!, LevelInterpreter.Interpret(loadedDerived, derivedData).Waves,
            derivedData, DefaultSeed);
        Assert.False(derivedPlan.IsDataOverride);
        Assert.Equal(3, derivedPlan.CandidateCount);
        Assert.Equal(3, derivedPlan.TotalCandidateCount); // FLAG_ZOMBIE skipped
        Assert.Equal(3, derivedPlan.Count); // min(3, max(1, floor(3*10/3)))
    }

    [Theory]
    [InlineData(1, 5)]
    [InlineData(2, 10)]
    public void StreetSlots_ChangeWithSeed_AreReproducible_AndAvoidForbiddenCell(int levelIndex, int expectedCount)
    {
        var data = Data;
        var level = data.GetLevel(levelIndex).Definition;
        var street = level.Intro!.StreetZombies!;
        var preview = StreetPreviewInterpreter.Interpret(
            street, LevelInterpreter.Interpret(level, data).Waves, data, DefaultSeed);
        Assert.Equal(expectedCount, preview.Count);

        List<LevelSceneMath.StreetZombieSlot> Resolve(uint seed) => LevelSceneMath.CreateStreetZombieSlots(
            preview.Count, street.GridColumns, street.GridRows, street.OriginX, street.OriginY,
            street.StepX, street.StepY, street.OddColumnYOffset, street.JitterX, street.JitterY,
            new Mt19937(seed));

        var baseline = Resolve(DefaultSeed);
        Assert.Equal(expectedCount, baseline.Count);
        Assert.Equal(baseline, Resolve(DefaultSeed)); // same seed, same slots + jitter
        Assert.NotEqual(baseline.Select(slot => (slot.Column, slot.Row)).ToArray(),
            Resolve(DefaultSeed + 1).Select(slot => (slot.Column, slot.Row)).ToArray());

        var distinctLayouts = new HashSet<string>();
        foreach (var seed in new uint[] { 0, 1, 2, 3, 7, 8, 42, 12345, 20261213 })
        {
            var slots = Resolve(seed);
            Assert.Equal(expectedCount, slots.Count);
            Assert.Equal(expectedCount, slots.Select(slot => (slot.Column, slot.Row)).Distinct().Count());
            Assert.DoesNotContain(slots, slot => slot.Column == 4 && slot.Row == 0);
            distinctLayouts.Add(string.Join(";", slots.Select(slot => $"{slot.Column},{slot.Row}")));
        }
        Assert.True(distinctLayouts.Count >= 2, "different seeds must produce different street layouts");
    }

    [Fact]
    public void StreetGrid_HasExactly24ReachableCells_AndIsUniformWithForbiddenCellExcluded()
    {
        var allowed = Original24Cells();
        Assert.Equal(24, allowed.Count);
        Assert.DoesNotContain((4, 0), allowed);
        Assert.Equal(24, LevelSceneMath.StreetGridCellCount(5, 5));

        // Asking for every cell fills all 24 allowed cells exactly once; a 25th request is clamped.
        var all = LevelSceneMath.CreateStreetZombieSlots(24, 5, 5, 830, 70, 56, 90, 30, 15, 15, new Mt19937(42));
        Assert.Equal(24, all.Count);
        Assert.Equal(allowed.OrderBy(cell => cell.X).ThenBy(cell => cell.Y).ToArray(),
            all.Select(slot => (X: slot.Column, Y: slot.Row)).OrderBy(cell => cell.X).ThenBy(cell => cell.Y).ToArray());
        Assert.DoesNotContain(all, slot => slot.Column == 4 && slot.Row == 0);
        var clamped = LevelSceneMath.CreateStreetZombieSlots(25, 5, 5, 830, 70, 56, 90, 30, 15, 15, new Mt19937(7));
        Assert.Equal(24, clamped.Count);
        Assert.Equal(24, clamped.Select(slot => (slot.Column, slot.Row)).Distinct().Count());

        // First-pick sampling across many seeds: all 24 allowed cells appear, (4,0) never does,
        // and the 24 buckets are near the same mean (12000 / 24 = 500).
        const int samples = 12000;
        var histogram = new Dictionary<(int X, int Y), int>();
        for (uint seed = 0; seed < samples; seed++)
        {
            var one = LevelSceneMath.CreateStreetZombieSlots(1, 5, 5, 830, 70, 56, 90, 30, 15, 15, new Mt19937(seed));
            var cell = Assert.Single(one);
            var key = (cell.Column, cell.Row);
            Assert.NotEqual((4, 0), key);
            histogram[key] = histogram.GetValueOrDefault(key) + 1;
        }
        Assert.Equal(24, histogram.Count);
        Assert.Equal(allowed.OrderBy(cell => cell.X).ThenBy(cell => cell.Y).ToArray(),
            histogram.Keys.OrderBy(cell => cell.X).ThenBy(cell => cell.Y).ToArray());
        Assert.All(histogram.Values, count => Assert.InRange(count, 350, 650));
    }

    [Fact]
    public void StreetJitter_UsesOriginalYThenXOrder_AfterUniformCellPick()
    {
        var actual = LevelSceneMath.CreateStreetZombieSlots(
            5, 5, 5, 830, 70, 56, 90, 30, 15, 15, new Mt19937(DefaultSeed));

        // Replay the very same RNG stream with one NextBelow(15) for Y followed by one for X.
        var rng = new Mt19937(DefaultSeed);
        var available = Original24Cells();
        var expected = new List<LevelSceneMath.StreetZombieSlot>();
        for (var i = 0; i < 5; i++)
        {
            var pick = rng.NextBelow(available.Count);
            var (gridX, gridY) = available[pick];
            available.RemoveAt(pick);
            var jitterY = rng.NextBelow(15);
            var jitterX = rng.NextBelow(15);
            expected.Add(new LevelSceneMath.StreetZombieSlot(
                gridX, gridY,
                830 + gridX * 56 + jitterX,
                70 + gridY * 90 + (gridX % 2 == 1 ? 30 : 0) + jitterY));
        }
        Assert.Equal(expected, actual);

        // The first two jitter draws differ, so an X-then-Y implementation cannot pass this replay.
        var probe = new Mt19937(DefaultSeed);
        probe.NextBelow(24);
        var firstY = probe.NextBelow(15);
        var firstX = probe.NextBelow(15);
        Assert.NotEqual(firstY, firstX);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void StreetPreviewCountAndLayout_AreIdenticalAt30And60Fps(int levelIndex)
    {
        var at30 = ResolveDuringIntroAtCadence(30, levelIndex);
        var at60 = ResolveDuringIntroAtCadence(60, levelIndex);
        Assert.Equal(at30.Count, at60.Count);
        Assert.Equal(at30.Slots, at60.Slots);
        Assert.Equal(at30.SlotSignature, at60.SlotSignature);
        Assert.Equal(600, at30.LogicalTicks);
        Assert.Equal(600, at60.LogicalTicks);
        Assert.NotEmpty(at30.Slots);
    }

    private static (int Count, List<LevelSceneMath.StreetZombieSlot> Slots, string SlotSignature, int LogicalTicks)
        ResolveDuringIntroAtCadence(int fps, int levelIndex)
    {
        // LevelRuntime resolves preview count and slots once at construction. Mirror that
        // startup placement, then run the intro through the fixed 100 Hz SimClock at 30/60 fps:
        // render frames never re-roll or alter the resolved layout.
        var data = Data;
        var level = data.GetLevel(levelIndex).Definition;
        var street = level.Intro!.StreetZombies!;
        var preview = StreetPreviewInterpreter.Interpret(
            street, LevelInterpreter.Interpret(level, data).Waves, data, DefaultSeed);
        var slots = LevelSceneMath.CreateStreetZombieSlots(
            preview.Count, street.GridColumns, street.GridRows, street.OriginX, street.OriginY,
            street.StepX, street.StepY, street.OddColumnYOffset, street.JitterX, street.JitterY,
            new Mt19937(DefaultSeed));
        var signature = string.Join(";", slots.Select(slot => $"{slot.Column},{slot.Row}@{slot.X},{slot.Y}"));
        var clock = new SimClock();
        var frames = fps * 6;
        for (var frame = 0; frame < frames; frame++)
        {
            clock.Advance(1d / fps, _ =>
            {
                Assert.Equal(signature, string.Join(";", slots.Select(slot =>
                    $"{slot.Column},{slot.Row}@{slot.X},{slot.Y}")));
            });
        }
        return (preview.Count, slots, signature, clock.Tick);
    }

    private static LevelWaveSchedule ScriptSchedule(params int[][] waves) => new()
    {
        Mode = WaveMode.Script,
        WaveCount = waves.Length,
        ScriptWaves = waves.Select((types, index) => new PlannedWave
        {
            Index = index,
            ZombieTypeIndices = types,
        }).ToArray(),
    };

    private static JsonObject EmbeddedLevelJson(string levelId)
    {
        var assembly = typeof(GameDataLoader).Assembly;
        using var stream = assembly.GetManifestResourceStream($"PVZGodotZP.Data.Levels.{levelId}.json")
            ?? throw new InvalidOperationException($"missing embedded level {levelId}");
        using var reader = new StreamReader(stream);
        return JsonNode.Parse(reader.ReadToEnd())!.AsObject();
    }

    private static string WriteJson(JsonObject json, string directory, string fileName)
    {
        var path = Path.Combine(directory, fileName);
        File.WriteAllText(path, json.ToJsonString());
        return path;
    }

    private static List<(int X, int Y)> Original24Cells()
    {
        var cells = new List<(int X, int Y)>(24);
        for (var x = 0; x < 5; x++)
        {
            for (var y = 0; y < 5; y++)
            {
                if (x == 4 && y == 0)
                    continue;
                cells.Add((x, y));
            }
        }
        return cells;
    }

    private sealed class ScratchDirectory : IDisposable
    {
        public ScratchDirectory()
        {
            Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "pvz-street-r22-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Path);
        }

        public string Path { get; }

        public void Dispose()
        {
            try
            {
                if (Directory.Exists(Path))
                    Directory.Delete(Path, true);
            }
            catch (IOException)
            {
            }
        }
    }
}
