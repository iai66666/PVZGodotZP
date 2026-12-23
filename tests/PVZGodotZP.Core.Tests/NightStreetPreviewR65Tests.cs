using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.Simulation;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>
/// r65 night street previews: 2-1..2-4 and 2-6..2-10 now carry real intro.streetZombies data
/// derived from their allowed zombie types; 2-10 mini-boss uses the original capacity 18.
/// 2-5 Whack-a-Zombie intentionally has no visible street preview: its non-scrolling cutscene
/// never pans to the street (CutScene::IsNonScrollingCutscene + AnimateBoard Dave-leave jump).
/// </summary>
public class NightStreetPreviewR65Tests
{
    private static GameData Data => GameDataLoader.LoadEmbedded();

    private static readonly Dictionary<string, string[]> ExpectedTypes = new()
    {
        ["2-1"] = new[] { "Z_01", "Z_06" },
        ["2-2"] = new[] { "Z_01", "Z_02", "Z_03", "Z_06" },
        ["2-3"] = new[] { "Z_01", "Z_02", "Z_07" },
        ["2-4"] = new[] { "Z_01", "Z_02", "Z_05", "Z_07" },
        ["2-6"] = new[] { "Z_01", "Z_02", "Z_08" },
        ["2-7"] = new[] { "Z_01", "Z_02", "Z_07", "Z_08" },
        ["2-8"] = new[] { "Z_01", "Z_02", "Z_09" },
        ["2-9"] = new[] { "Z_01", "Z_02", "Z_07", "Z_09" },
        ["2-10"] = new[] { "Z_01", "Z_02", "Z_07", "Z_08", "Z_09" },
    };

    [Fact]
    public void NightLevels_HaveDataDrivenStreetPreviews_FromAllowedZombieTypes()
    {
        var data = Data;
        for (var index = 11; index <= 20; index++)
        {
            var level = data.GetLevel(index).Definition;
            var street = level.Intro!.StreetZombies;
            if (level.Id == "2-5")
            {
                Assert.True(level.WhackAZombie is { Enabled: true });
                Assert.Null(street);
                continue;
            }

            Assert.NotNull(street);
            var allowedActors = level.AllowedZombies.Select(id => data.GetZombie(id).ActorId).Distinct().ToArray();
            Assert.Equal(ExpectedTypes[level.Id], street!.Types.ToArray());
            Assert.Equal(ExpectedTypes[level.Id], allowedActors);
            Assert.Equal("Z_01", street.Type);
            Assert.Null(street.Count);
            Assert.Equal(level.Id == "2-10" ? 18 : 10, street.Capacity);

            var preview = StreetPreviewInterpreter.Interpret(
                street, LevelInterpreter.Interpret(level, data).Waves, data, 20261213u);
            Assert.False(preview.IsDataOverride);
            Assert.True(preview.Count > 0, $"{level.Id} must derive at least one preview zombie");
            Assert.Equal(street.Capacity, preview.Capacity);
            Assert.Equal(preview.Count, preview.ActorIds.Count);
            Assert.Equal(street.Types.ToArray(), preview.Entries.Select(entry => entry.ActorId).ToArray());
            Assert.All(preview.Entries, entry =>
            {
                Assert.True(entry.Count > 0);
                Assert.True(entry.CandidateCount > 0);
                Assert.Equal(
                    Math.Min(entry.CandidateCount, Math.Max(1, entry.CandidateCount * preview.Capacity / preview.TotalCandidateCount)),
                    entry.Count);
            });
            Assert.Equal(preview.Count, preview.Entries.Sum(entry => entry.Count));
            Assert.DoesNotContain(SimCombat.ZombieFlag, preview.CandidateCounts.Keys);
            Assert.Contains("Z_01", preview.ActorIds);
        }
    }

    [Fact]
    public void NightStreetPreviews_HideUnusedAccessories_AndKeepIncludedArmorTracks()
    {
        var data = Data;
        for (var index = 11; index <= 20; index++)
        {
            var level = data.GetLevel(index).Definition;
            if (level.Id == "2-5")
                continue;
            var expectedTypes = ExpectedTypes[level.Id];
            var street = level.Intro!.StreetZombies!;
            Assert.Contains("Zombie_mustache", street.HideTracks);
            Assert.Contains("anim_tongue", street.HideTracks);
            Assert.Equal(!expectedTypes.Contains("Z_02"), street.HideTracks.Contains("anim_cone"));
            Assert.Equal(!expectedTypes.Contains("Z_03"), street.HideTracks.Contains("anim_bucket"));
            foreach (var track in new[]
                     {
                         "anim_screendoor", "Zombie_innerarm_screendoor",
                         "Zombie_innerarm_screendoor_hand", "Zombie_outerarm_screendoor",
                     })
                Assert.Equal(!expectedTypes.Contains("Z_07"), street.HideTracks.Contains(track));
        }
    }

    [Fact]
    public void Capacity_DrivesMultiTypeDerivedCounts_AndComposedScheduleOverrideIsCountedDirectly()
    {
        var data = Data;
        var normal = data.GetZombie("ZOMBIE").TypeIndex;
        var cone = data.GetZombie("CONEHEAD_ZOMBIE").TypeIndex;
        var flag = data.GetZombie("FLAG_ZOMBIE").TypeIndex;
        var schedule = ScriptSchedule(Enumerable.Repeat(normal, 30).Concat(Enumerable.Repeat(cone, 10))
            .Concat(new[] { flag }).ToArray());
        var street = new LevelStreetZombiesDefinition { Type = "Z_01", Capacity = 18 };
        street.Types.AddRange(new[] { "Z_01", "Z_02" });
        var plan = StreetPreviewInterpreter.Interpret(street, schedule, data, 0);
        Assert.Equal(18, plan.Capacity);
        Assert.Equal(40, plan.TotalCandidateCount);
        Assert.Equal(13, plan.Entries.Single(entry => entry.ActorId == "Z_01").Count);
        Assert.Equal(4, plan.Entries.Single(entry => entry.ActorId == "Z_02").Count);
        Assert.Equal(17, plan.Count);

        street.Capacity = 10;
        var defaultPlan = StreetPreviewInterpreter.Interpret(street, schedule, data, 0);
        Assert.Equal(10, defaultPlan.Capacity);
        Assert.Equal(7, defaultPlan.Entries.Single(entry => entry.ActorId == "Z_01").Count);
        Assert.Equal(2, defaultPlan.Entries.Single(entry => entry.ActorId == "Z_02").Count);
        Assert.Equal(9, defaultPlan.Count);

        // Runtime passes its real composed PickZombieWaves schedule (after grave RNG draws);
        // candidates must come from those lists, not from replaying the composer from seed.
        var composed = new IReadOnlyList<int>[]
        {
            Enumerable.Repeat(normal, 3).ToArray(),
            new[] { cone, flag },
        };
        var actualPlan = StreetPreviewInterpreter.Interpret(street, schedule, data, 0, composed);
        Assert.Equal(4, actualPlan.TotalCandidateCount);
        Assert.Equal(3, actualPlan.Entries.Single(entry => entry.ActorId == "Z_01").CandidateCount);
        Assert.Equal(1, actualPlan.Entries.Single(entry => entry.ActorId == "Z_02").CandidateCount);
        Assert.Equal(4, actualPlan.Count);
        Assert.Equal(new[] { "Z_01", "Z_01", "Z_01", "Z_02" }, actualPlan.ActorIds.ToArray());
    }

    [Fact]
    public void Capacity_ValidatorRejectsOutOfRangeValues()
    {
        foreach (var bad in new[] { 0, 25 })
        {
            var def = Data.GetLevel(11).Definition;
            def.Intro!.StreetZombies!.Capacity = bad;
            var problems = new List<LevelProblem>();
            LevelValidator.ValidateStructure(def, "r65", problems);
            Assert.Contains(problems, problem => problem.Path == "$.intro.streetZombies.capacity");
        }

        var ok = Data.GetLevel(11).Definition;
        ok.Intro!.StreetZombies!.Capacity = 24;
        var okProblems = new List<LevelProblem>();
        LevelValidator.ValidateStructure(ok, "r65", okProblems);
        Assert.DoesNotContain(okProblems, problem => problem.Path == "$.intro.streetZombies.capacity");
    }

    [Fact]
    public void DayStreetPreviews_FollowSourcePreviewCapacity()
    {
        var data = Data;
        for (var index = 1; index <= 10; index++)
        {
            var level = data.GetLevel(index).Definition;
            // R4-D2/r149: CutScene.cpp 560-569: default 10, but adventure MiniBoss level 10
            // (LawnApp.cpp 2147-2153) takes capacity 18. The other day levels stay 10.
            var expected = index == 10 ? 18 : 10;
            Assert.Equal(expected, level.Intro!.StreetZombies!.Capacity);
            var plan = StreetPreviewInterpreter.Interpret(
                level.Intro.StreetZombies!, LevelInterpreter.Interpret(level, data).Waves, data, 20261213u);
            Assert.Equal(expected, plan.Capacity);
        }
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
}
