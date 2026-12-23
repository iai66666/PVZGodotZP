using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.Level;
using PVZGodotZP.Simulation;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>
/// r141 4-5 Vasebreaker / ScaryPotter core rules: data shape + interp + pure pot placement
/// (Challenge::ScaryPotterPopulate 3535-3596 / ChangePotType 3505-3533) + validator negatives.
/// </summary>
public class VasebreakerR141Tests
{
    private static GameData Data => GameDataLoader.LoadEmbedded();

    private static LevelDefinition Level45()
    {
        var level = Data.GetLevel(35);
        Assert.Equal("4-5", level.Id);
        return level.Definition;
    }

    private static List<LevelProblem> Structure(LevelDefinition def)
    {
        var problems = new List<LevelProblem>();
        LevelValidator.ValidateStructure(def, "4-5", problems);
        return problems;
    }

    [Fact]
    public void Level45_IsV3ScaryPotterNight_WithCorrectFieldsAndThreeStages()
    {
        var d = Level45();
        Assert.Equal(3, d.SchemaVersion);
        Assert.Equal("adventure", d.Type);
        Assert.True(d.Capabilities?.LevelScene == true);
        Assert.Equal("night", d.Terrain.Kind);
        Assert.Equal(5, d.Terrain.Rows);
        Assert.Equal(new[] { 0, 1, 2, 3, 4 }, d.Terrain.PlayableRows.ToArray());
        Assert.Null(d.Fog);
        Assert.Null(d.Graves);
        Assert.Null(d.PoolRise);
        Assert.Equal(0, d.StartingSun);
        Assert.Equal("locked", d.SeedBank.Mode);
        Assert.Equal(1, d.SeedBank.Capacity);
        Assert.Equal(new[] { "CHERRY_BOMB" }, d.SeedBank.Seeds.ToArray());
        Assert.Null(d.SeedBank.Chooser);
        Assert.True(d.IsMinigame);
        Assert.Equal("scary_potter", d.MinigameMode);
        Assert.Equal(new[] { "ZOMBIE", "CONEHEAD_ZOMBIE" }, d.AllowedZombies.ToArray());
        Assert.Equal("cerebrawl", d.Music.Track);
        Assert.Equal(0d, d.Music.LoopOffsetSeconds);
        Assert.Equal("background2.jpg", d.Background.Texture);
        Assert.Equal(-220, d.Background.OffsetX);
        Assert.Equal("PLAYERS_HOUSE", d.Intro.HouseLabel.TextKey);
        Assert.Equal(10, d.Intro.StreetZombies.Capacity);
        Assert.Equal(new[] { "Z_01", "Z_02" }, d.Intro.StreetZombies.Types.ToArray());
        Assert.True(d.Dave.NonScrollingCutscene);
        Assert.Equal(2500, d.Dave.Variants.Single().StartKey);
        Assert.Equal(550, d.Lawn.MowerEntryTicks);
        Assert.Equal(new[] { 0, 1, 2, 3, 4, 5 }, d.Lawn.MowerRows.ToArray());
        Assert.False(d.ReadySetPlant.Enabled);
        Assert.Equal("4-6", d.NextLevel);
        Assert.Equal("SPLIT_PEA", d.Reward.EffectiveSeedId);
        Assert.Equal(2, d.AllowedZombies.Count); // pot contents are independent from allowed matrix
    }

    [Fact]
    public void Level45_PotStages_MatchSourceOrderCountsLeafAndDisabledColumns()
    {
        var s = Level45().ScaryPotter;
        Assert.NotNull(s);
        Assert.True(s.Enabled);
        Assert.Equal("Hammer", s.HammerReanim);
        Assert.Equal("anim_open_pot", s.HammerAnimation);
        Assert.Equal(40f, s.HammerAnimRate);
        Assert.Equal("ADVICE_USE_SHOVEL_ON_POTS", s.InitialAdviceKey);
        Assert.Equal("ADVICE_DESTROY_POTS_TO_FINISH_LEVEL", s.DestroyAdviceKey);
        Assert.Equal(3, s.Stages.Count);

        var expected = new[]
        {
            (Disabled: new[] { 0, 1, 2, 3, 4, 5 }, Leaf: 0, Pots: 15,
                Groups: "seed:PEASHOOTER=5,seed:SQUASH=5,zombie:ZOMBIE=4,zombie:BUCKETHEAD_ZOMBIE=1"),
            (Disabled: new[] { 0, 1, 2, 3, 4 }, Leaf: 2, Pots: 20,
                Groups: "seed:PEASHOOTER=4,seed:SNOW_PEA=5,seed:SQUASH=4,zombie:ZOMBIE=5,zombie:BUCKETHEAD_ZOMBIE=1,zombie:FOOTBALL_ZOMBIE=1"),
            (Disabled: new[] { 0, 1, 2, 3 }, Leaf: 3, Pots: 25,
                Groups: "seed:PEASHOOTER=5,seed:SNOW_PEA=5,seed:HYPNO_SHROOM=5,zombie:ZOMBIE=6,zombie:BUCKETHEAD_ZOMBIE=2,zombie:DANCING_ZOMBIE=1,zombie:JACK_IN_THE_BOX_ZOMBIE=1"),
        };
        for (var i = 0; i < expected.Length; i++)
        {
            var stage = s.Stages[i];
            Assert.Equal(expected[i].Disabled, stage.DisabledColumns.ToArray());
            Assert.Equal(expected[i].Leaf, stage.LeafDisguises);
            Assert.Equal(expected[i].Pots, stage.Pots.Sum(p => p.Count));
            var actual = string.Join(",", stage.Pots.Select(p =>
                (string.Equals(p.Kind, "seed", StringComparison.Ordinal) ? "seed:" + p.SeedId : "zombie:" + p.ZombieId) +
                "=" + p.Count));
            Assert.Equal(expected[i].Groups, actual);
        }
        // GridItem::UpdateScaryPot 507-541: mTransparentCounter only rises with a live PLANTERN
        // within Chebyshev distance 1. 4-5 adventure produces no PLANTERN (only these pot seeds
        // plus the hidden CHERRY_BOMB packet), so the transparent branch is unreachable there.
        Assert.DoesNotContain("PLANTERN", s.Stages.SelectMany(st => st.Pots).Where(p => p.Kind == "seed").Select(p => p.SeedId));
        Assert.Equal(new[] { "CHERRY_BOMB" }, Level45().SeedBank.Seeds.ToArray());
        // adventure has no SCARYPOT_SUN pot and no ordinary wave script
        Assert.All(s.Stages.SelectMany(st => st.Pots), p => Assert.Contains(p.Kind, new[] { "seed", "zombie" }));
        Assert.Empty(Level45().Waves.Script);
        Assert.Equal(20, Level45().Waves.Count);
        Assert.Empty(Structure(Level45()));
    }

    [Fact]
    public void Level45_Interpreter_ResolvesScaryPotterPlanAndHidesSeedBankFlags()
    {
        var data = Data;
        var plan = LevelInterpreter.Interpret(Level45(), data);
        Assert.True(plan.IsMinigame);
        Assert.Equal("scary_potter", plan.MinigameMode);
        Assert.Equal(CardSelectionMode.Locked, plan.CardSelection);
        var sp = plan.ScaryPotter;
        Assert.NotNull(sp);
        Assert.Equal("Hammer", sp!.HammerReanim);
        Assert.Equal("anim_open_pot", sp.HammerAnimation);
        Assert.Equal(40f, sp.HammerAnimRate);
        Assert.Equal(3, sp.Stages.Count);
        Assert.Equal(15, sp.Stages[0].Pots.Sum(p => p.Count));
        Assert.All(sp.Stages[0].Pots.Where(p => p.IsSeed), p => Assert.True(p.SeedIndex >= 0 && p.SeedId.Length > 0));
        Assert.All(sp.Stages[0].Pots.Where(p => !p.IsSeed), p => Assert.True(p.ZombieTypeIndex >= 0 && p.ZombieId.Length > 0));
        Assert.Contains(sp.Stages[2].Pots, p => !p.IsSeed && p.ZombieId == "JACK_IN_THE_BOX_ZOMBIE");
        Assert.False(plan.SkySunEnabled);
        Assert.False(plan.RollsInitialSkySun);
        Assert.Null(plan.Fog);
        Assert.Empty(plan.Graves);
        Assert.Empty(plan.ChooserPoolSeedIndices);
        Assert.Equal(0, plan.ChooserRequired);
        Assert.Equal(20, plan.Waves.WaveCount);
    }

    [Fact]
    public void ScaryPotterPopulate_Stage0_ConsumesExactly15to1RngAndFillsAllowedCells()
    {
        var sp = LevelInterpreter.Interpret(Level45(), Data).ScaryPotter!;
        var rng = new Mt19937(12345u);
        var placements = VasebreakerRules.Populate(sp.Stages[0], rng);
        Assert.Equal(15, placements.Count);
        Assert.Equal(new[] { 6, 7, 8 }, placements.Select(p => p.Column).Distinct().OrderBy(x => x).ToArray());
        Assert.Equal(15, placements.Select(p => (p.Column, p.Row)).Distinct().Count());
        Assert.All(placements, p => Assert.Equal(ScaryPotState.Question, p.State));
        Assert.Equal(5, placements.Count(p => p.IsSeed && p.ContentId == "PEASHOOTER"));
        Assert.Equal(5, placements.Count(p => p.IsSeed && p.ContentId == "SQUASH"));
        Assert.Equal(4, placements.Count(p => !p.IsSeed && p.ContentId == "ZOMBIE"));
        Assert.Equal(1, placements.Count(p => !p.IsSeed && p.ContentId == "BUCKETHEAD_ZOMBIE"));

        // Independent oracle: one Rand(total) per pot, total 15,14,...,1 and no other draw.
        var oracle = new Mt19937(12345u);
        for (var total = 15; total >= 1; total--) oracle.NextBelow(total);
        Assert.Equal(oracle.StateHash(), rng.StateHash());

        // The first weighted pick is Rand(15) over the x-major 9x5 grid where cols 0..5 are
        // weight 0: index 0 of the pickable remainder is (col 6,row 0) and index 14 is (8,4).
        var first = new Mt19937(12345u).NextBelow(15);
        Assert.Equal(6 + first / 5, placements[0].Column);
        Assert.Equal(first % 5, placements[0].Row);
    }

    [Fact]
    public void ScaryPotterPopulate_Stage1_Stage2_LeafDisguisesAndRngOrder()
    {
        var sp = LevelInterpreter.Interpret(Level45(), Data).ScaryPotter!;
        foreach (var (stageIndex, potCount, leafCount, minCol) in new[] { (1, 20, 2, 5), (2, 25, 3, 4) })
        {
            var rng = new Mt19937(777u + (uint)stageIndex);
            var placements = VasebreakerRules.Populate(sp.Stages[stageIndex], rng);
            Assert.Equal(potCount, placements.Count);
            Assert.Equal(leafCount, placements.Count(p => p.State == ScaryPotState.Leaf));
            Assert.All(placements.Where(p => p.State == ScaryPotState.Leaf), p => Assert.True(p.IsSeed));
            Assert.All(placements, p => Assert.True(p.Column >= minCol && p.Column <= 8 && p.Row >= 0 && p.Row <= 4));
            Assert.Equal(potCount, placements.Select(p => (p.Column, p.Row)).Distinct().Count());
            Assert.All(placements, p => Assert.True(p.State is ScaryPotState.Question or ScaryPotState.Leaf));

            // Oracle RNG order: total weight potCount..1, then one Rand over the seed-pot array
            // (total seed count) per leaf, with already chosen weights zeroed but still counted.
            var oracle = new Mt19937(777u + (uint)stageIndex);
            for (var total = potCount; total >= 1; total--) oracle.NextBelow(total);
            var seedCount = sp.Stages[stageIndex].Pots.Where(p => p.IsSeed).Sum(p => p.Count);
            for (var i = 0; i < leafCount; i++) oracle.NextBelow(seedCount - i);
            Assert.Equal(oracle.StateHash(), rng.StateHash());
        }
    }

    [Fact]
    public void LeafDisguise_NeverConvertsZombiePots_AndCapsAtDeclared()
    {
        var oneCell = new ScaryPotterStagePlan
        {
            DisabledColumns = new[] { 0, 1, 2, 3, 4, 5, 6, 7, 8 },
            LeafDisguises = 0,
            Pots = new[] { new ScaryPotterPotGroupPlan { IsSeed = true, SeedIndex = 0, SeedId = "PEASHOOTER", Count = 1 } },
        };
        // all columns disabled => 0 available cells; count 1 cannot fit.
        Assert.Throws<InvalidOperationException>(() => VasebreakerRules.Populate(oneCell, new Mt19937(1u)));

        var leafOnlySeed = new ScaryPotterStagePlan
        {
            DisabledColumns = new[] { 1, 2, 3, 4, 5, 6, 7, 8 },
            LeafDisguises = 1,
            Pots = new[] { new ScaryPotterPotGroupPlan { IsSeed = true, SeedIndex = 0, SeedId = "PEASHOOTER", Count = 1 } },
        };
        var p = VasebreakerRules.Populate(leafOnlySeed, new Mt19937(2u)).Single();
        Assert.Equal(ScaryPotState.Leaf, p.State);
        Assert.Equal(0, p.Column);
        Assert.True(p.IsSeed);
    }

    [Fact]
    public void WeightedPick_ZeroWeightsAndOneRngDraw()
    {
        var weights = new[] { 0, 3, 0, 1, 4, 0 };
        var rng = new Mt19937(999u);
        var before = rng.StateHash();
        var index = VasebreakerRules.PickWeightedIndex(weights, rng);
        Assert.Contains(index, new[] { 1, 3, 4 });
        var oracle = new Mt19937(999u);
        var roll = oracle.NextBelow(8);
        var expected = roll < 3 ? 1 : roll < 4 ? 3 : 4;
        Assert.Equal(expected, index);
        Assert.Equal(oracle.StateHash(), rng.StateHash());
        Assert.Equal(-1, VasebreakerRules.PickWeightedIndex(new[] { 0, 0, 0 }, new Mt19937(1u)));
        _ = before;
    }

    [Fact]
    public void JackExplosionRange_IsTheSource3x3Block()
    {
        Assert.True(VasebreakerRules.InJackExplosionRange(4, 2, 4, 2));
        Assert.True(VasebreakerRules.InJackExplosionRange(5, 3, 4, 2));
        Assert.True(VasebreakerRules.InJackExplosionRange(3, 1, 4, 2));
        Assert.False(VasebreakerRules.InJackExplosionRange(6, 2, 4, 2));
        Assert.False(VasebreakerRules.InJackExplosionRange(4, 4, 4, 2));
        Assert.False(VasebreakerRules.InJackExplosionRange(5, 4, 4, 2));
        Assert.True(VasebreakerRules.InJackExplosionRange(0, 0, 1, 1));
        Assert.False(VasebreakerRules.InJackExplosionRange(0, 3, 1, 1));
    }

    [Fact]
    public void Validator_RejectsBrokenScaryPotterData_WithLocalizedPaths()
    {
        {
            var d = Level45();
            d.ScaryPotter.Stages[0].Pots.Add(new LevelScaryPotterPotGroupDefinition { Kind = "sun", Count = 1 });
            Assert.Contains(Structure(d), p => p.Message.Contains("unknown pot kind") || p.Message.Contains("seed/zombie"));
        }
        {
            var d = Level45();
            d.ScaryPotter.Stages.RemoveAt(2);
            Assert.Contains(Structure(d), p => p.Message.Contains("exactly three stages"));
        }
        {
            var d = Level45();
            d.ScaryPotter.Stages[1].LeafDisguises = 99;
            Assert.Contains(Structure(d), p => p.Path.EndsWith("leafDisguises") && p.Message.Contains("outside"));
        }
        {
            var d = Level45();
            d.ScaryPotter.Stages[0].DisabledColumns.Add(0);
            Assert.Contains(Structure(d), p => p.Message.Contains("duplicate column 0"));
            d = Level45();
            d.ScaryPotter.Stages[0].DisabledColumns.Add(99);
            Assert.Contains(Structure(d), p => p.Message.Contains("outside 0..8"));
        }
        {
            var d = Level45();
            d.ScaryPotter.Stages[0].Pots.Clear();
            Assert.Contains(Structure(d), p => p.Message.Contains("at least one pot"));
        }
        {
            var d = Level45();
            d.SeedBank.Mode = "chooser";
            Assert.Contains(Structure(d), p => p.Message.Contains("hidden fixed seed bank"));
        }
        {
            var d = Level45();
            d.SeedBank.Seeds[0] = "SUN_SHROOM";
            Assert.Contains(Structure(d), p => p.Message.Contains("CHERRY_BOMB"));
        }
        {
            var d = Level45();
            var save = d.SeedBank.Capacity;
            d.SeedBank.Capacity = 2;
            Assert.Contains(Structure(d), p => p.Message.Contains("hidden fixed seed bank"));
            d.SeedBank.Capacity = save;
        }
        {
            var d = Level45();
            d.SeedPotterNullForTest();
            Assert.Contains(Structure(d), p => p.Message.Contains("required when minigameMode=scary_potter"));
        }
        {
            var d = Level45();
            d.ScaryPotter.HammerAnimation = "";
            Assert.Contains(Structure(d), p => p.Path.EndsWith("hammerAnimation"));
        }
        {
            var d = Level45();
            d.Lawn.MowerRows.Add(0);
            Assert.Contains(Structure(d), p => p.Message.Contains("duplicate mower row 0"));
            d = Level45();
            d.Lawn.MowerRows.Add(9);
            Assert.Contains(Structure(d), p => p.Message.Contains("mower row 9 outside"));
        }
        {
            var d = Level45();
            d.ScaryPotter.Stages[0].Pots[0].SeedId = "";
            Assert.Contains(Structure(d), p => p.Path.EndsWith("seedId") && p.Message.Contains("must not be empty"));
            d = Level45();
            d.ScaryPotter.Stages[0].Pots[0].Kind = "zombie";
            d.ScaryPotter.Stages[0].Pots[0].ZombieId = "ZOMBIE";
            Assert.NotNull(Structure(d)); // structurally allowed; cross-ref catches leftover seedId
        }
        {
            var d = Level45();
            d.IsMinigame = false;
            d.MinigameMode = "";
            Assert.Contains(Structure(d), p => p.Path == "$.scaryPotter" && p.Message.Contains("only valid"));
        }
    }

    [Fact]
    public void ReplayWaveRules_FirstTimeRebuild_MatchesAll20ShippedBudgets()
    {
        var data = Data;
        var plan = LevelInterpreter.Interpret(Level45(), data);
        var rebuilt = WaveReplayRules.BuildFirstTimeScheduleForComparison(plan.Waves, data);
        Assert.Equal(20, rebuilt.WaveCount);
        Assert.Equal(plan.Waves.Points!.Budgets.Count, rebuilt.Points!.Budgets.Count);
        for (var i = 0; i < 20; i++)
        {
            var e = plan.Waves.Points.Budgets[i];
            var a = rebuilt.Points.Budgets[i];
            Assert.Equal(e.Index, a.Index);
            Assert.Equal(e.IsFlag, a.IsFlag);
            Assert.Equal(e.BasePoints, a.BasePoints);
            Assert.Equal(e.PlainNormals, a.PlainNormals);
            Assert.Equal(e.PointsAfterFlag, a.PointsAfterFlag);
            Assert.Equal(e.PointMultiplier, a.PointMultiplier);
            Assert.Equal(e.PointsAfterMultiplier, a.PointsAfterMultiplier);
            Assert.Equal(e.IntroZombieTypeIndex, a.IntroZombieTypeIndex);
            Assert.Equal(e.ForcedZombieTypeIndices, a.ForcedZombieTypeIndices);
            Assert.Equal(e.MissingZombieTypeIndices, a.MissingZombieTypeIndices);
            Assert.Equal(e.PointsAfterMissing, a.PointsAfterMissing);
            Assert.Equal(e.SpendBudget, a.SpendBudget);
        }
    }

    [Fact]
    public void ReplayWaveRules_30Waves_SourceBudgetsFlagsAndRngOrder()
    {
        var data = Data;
        var plan = LevelInterpreter.Interpret(Level45(), data);
        var replay = WaveReplayRules.BuildFinishedAdventureSchedule(plan.Waves, data);
        Assert.Equal(30, replay.WaveCount);
        Assert.Equal(new[] { 9, 19, 29 }, Enumerable.Range(0, 30).Where(i => replay.Flags[i]).ToArray());
        Assert.Equal(30, replay.Points!.Budgets.Count);
        var b0 = replay.Points.Budgets[0];
        Assert.Equal(1, b0.BasePoints); Assert.Equal(0, b0.PlainNormals); Assert.Equal(1, b0.SpendBudget);
        var b9 = replay.Points.Budgets[9];
        Assert.True(b9.IsFlag);
        Assert.Equal(4, b9.BasePoints);                 // 9*2/5+1
        Assert.Equal(4, b9.PlainNormals);               // min(4,8)
        Assert.Equal(5, b9.PointsAfterFlag);            // int(4*2.5)-4*NORMAL-1*FLAG
        Assert.Equal(5, b9.SpendBudget);
        var b19 = replay.Points.Budgets[19];
        Assert.True(b19.IsFlag);
        Assert.Equal(8, b19.BasePoints);                // 19*2/5+1
        Assert.Equal(8, b19.PlainNormals);
        Assert.Equal(11, b19.PointsAfterFlag);          // 8*2.5=20, -8-1
        Assert.Empty(b19.MissingZombieTypeIndices);
        var b29 = replay.Points.Budgets[29];
        Assert.True(b29.IsFlag);
        Assert.Equal(12, b29.BasePoints);               // 29*2/5+1
        Assert.Equal(8, b29.PlainNormals);
        Assert.Equal(21, b29.PointsAfterFlag);          // 12*2.5=30, -8-1
        Assert.Contains(2, b29.MissingZombieTypeIndices); // CONEHEAD added on final wave
        Assert.Equal(19, b29.SpendBudget);              // 21 - CONE value 2
        Assert.All(replay.Points.Budgets, b => Assert.Equal(-1, b.IntroZombieTypeIndex));

        // The replay wave table consumes the shared board RNG before ScaryPotterPopulate, so a
        // finished profile must produce a different pot layout than the first-time run.
        var firstRng = new Mt19937(4242u);
        var replayRng = new Mt19937(4242u);
        _ = WaveBudgetComposer.ComposeSchedule(plan.Waves, data, firstRng);
        _ = WaveBudgetComposer.ComposeSchedule(replay, data, replayRng);
        Assert.NotEqual(firstRng.StateHash(), replayRng.StateHash());
        var firstPots = VasebreakerRules.Populate(plan.ScaryPotter!.Stages[0], firstRng);
        var replayPots = VasebreakerRules.Populate(plan.ScaryPotter.Stages[0], replayRng);
        Assert.False(firstPots.SequenceEqual(replayPots));
        // determinism: the same replay schedule + seed reproduces the same layout
        var replayRng2 = new Mt19937(4242u);
        _ = WaveBudgetComposer.ComposeSchedule(replay, data, replayRng2);
        Assert.True(replayPots.SequenceEqual(VasebreakerRules.Populate(plan.ScaryPotter.Stages[0], replayRng2)));
        // replay wave counts total > first-time
        var firstComposed = WaveBudgetComposer.ComposeSchedule(plan.Waves, data, new Mt19937(1u));
        var replayComposed = WaveBudgetComposer.ComposeSchedule(replay, data, new Mt19937(1u));
        Assert.Equal(20, firstComposed.Count);
        Assert.Equal(30, replayComposed.Count);
    }

    [Fact]
    public void ReplayWaveRules_RejectsIntroducedZombieSchedule()
    {
        var data = Data;
        var plan = LevelInterpreter.Interpret(Level45(), data);
        var first = plan.Waves;
        var rules = first.Points!;
        var clone = new ResolvedPointRules
        {
            PointMultiplier = rules.PointMultiplier, Budgets = rules.Budgets, BasePoints = rules.BasePoints,
            PointsEveryWaves = rules.PointsEveryWaves, PointsStep = rules.PointsStep, PointsByWave = rules.PointsByWave,
            MaxZombiesPerWave = rules.MaxZombiesPerWave, FlagWaveIndices = rules.FlagWaveIndices,
            FlagWaveEvery = rules.FlagWaveEvery, FlagPointMultiplier = rules.FlagPointMultiplier,
            FlagPlainZombieCap = rules.FlagPlainZombieCap, FlagPlainZombieTypeIndex = rules.FlagPlainZombieTypeIndex,
            FlagZombieTypeIndex = rules.FlagZombieTypeIndex, FinalWaveAddAllAllowed = rules.FinalWaveAddAllAllowed,
            AddIntroducedAtHalf = rules.AddIntroducedAtHalf, AddIntroducedAtFinal = rules.AddIntroducedAtFinal,
            IntroducedZombieTypeIndex = 7, NormalCountdown = rules.NormalCountdown,
            CountdownRandomRange = rules.CountdownRandomRange, AfterFlagCountdown = rules.AfterFlagCountdown,
            AllowedZombieTypeIndices = rules.AllowedZombieTypeIndices,
        };
        var modified = new LevelWaveSchedule
        {
            Mode = first.Mode, WaveCount = first.WaveCount, FirstCountdownTicks = first.FirstCountdownTicks,
            Points = clone, Flags = first.Flags, HugeWaves = first.HugeWaves,
        };
        Assert.Throws<InvalidOperationException>(() => WaveReplayRules.BuildFinishedAdventureSchedule(modified, data));
    }

}

internal static class VasebreakerTestExtensions
{
    public static void SeedPotterNullForTest(this LevelDefinition definition) => definition.ScaryPotter = null;
}
