using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>
/// r54 whack_a_zombie pure-rule/data tests. Runtime integration lives in
/// src/Dev/WhackR54Probe.cs (real LevelScene + Actor runtime + Godot audio bridge).
/// Expected values come from PvZ-Portable Challenge::WhackAZombieSpawning and source-night.md §5.
/// </summary>
public class WhackR54Tests
{
    private static GameData Data => GameDataLoader.LoadEmbedded();

    [Fact]
    public void Embedded25_IsFixedCardWhackCarrier_WithAllDataFields()
    {
        var data = Data;
        var def = data.GetLevelDefinition(15);
        var plan = LevelInterpreter.Interpret(def, data);
        var cfg = plan.WhackAZombie;
        Assert.Equal("2-5", plan.Id);
        Assert.True(plan.IsMinigame);
        Assert.Equal("whack_a_zombie", plan.MinigameMode);
        Assert.Equal(0, plan.StartingSun);
        Assert.False(plan.SkySunEnabled);
        Assert.Equal(CardSelectionMode.Locked, plan.CardSelection);
        Assert.Equal(new[] { "POTATO_MINE", "GRAVE_BUSTER", "CHERRY_BOMB" }, plan.Cards.Select(c => c.SeedId).ToArray());
        Assert.Empty(plan.Graves);
        Assert.Equal(0, plan.GraveRevealTicks);
        Assert.Equal(8, plan.Waves.WaveCount);
        Assert.Equal(200, plan.Waves.FirstCountdownTicks);
        Assert.NotNull(plan.Waves.Points);
        Assert.Empty(plan.Waves.Points!.Budgets);
        Assert.Empty(plan.Waves.Points.FlagWaveIndices);
        Assert.Equal(0, plan.Waves.Points.FlagWaveEvery);
        Assert.All(plan.Waves.Flags, flag => Assert.False(flag));
        Assert.NotNull(cfg);
        Assert.True(cfg!.Enabled);
        Assert.Equal(9, cfg.InitialGraves);
        Assert.Equal(5, cfg.MinimumGraves);
        Assert.Equal(100, cfg.GraveRefillCountdown);
        Assert.Equal(3, cfg.GraveColumnMin);
        Assert.Equal(8, cfg.GraveColumnMax);
        Assert.Equal(0, cfg.GraveRowMin);
        Assert.Equal(4, cfg.GraveRowMax);
        Assert.Equal(1, cfg.OccupiedCellWeight);
        Assert.Equal(100000, cfg.EmptyCellWeight);
        Assert.Equal(8, cfg.WaveCount);
        Assert.Equal(200, cfg.FirstWaveCountdown);
        Assert.Equal(2000, cfg.WaveIntervalTicks);
        Assert.Equal(new[] { 0, 2, 4 }, cfg.AllowedZombieTypeIndices.ToArray());
        Assert.Equal(45f, cfg.Hammer.Radius);
        Assert.Equal(-20f, cfg.Hammer.CenterYOffset);
        Assert.Equal(900, cfg.Hammer.HelmetDamage);
        Assert.Equal(20, cfg.FinalWaveCount);
        Assert.Equal(2.0, cfg.FinalWaveMaxSpeed);
        Assert.Equal(new[] { 0, 30, 10, 10, 15, 18 }, cfg.DoubleChance.ToArray());
        Assert.Equal(new[] { 0, 0, 0, 0, 10, 13 }, cfg.TripleChance.ToArray());
        Assert.Equal(new[] { 0, 0, 0, 10, 15, 15 }, cfg.PailChance.ToArray());
        Assert.Equal(new[] { 0, 0, 30, 30, 30, 30 }, cfg.ConeChance.ToArray());
        Assert.Equal(new[] { 100, 30 }, cfg.SpawnCounterStart.ToArray());
        Assert.Equal(new[] { 200, 60 }, cfg.SpawnCounterEnd.ToArray());
        Assert.Equal(new[] { 1.0, 3.0 }, cfg.MaxSpeedCurve.ToArray());
        Assert.Equal("loonboon", def.Music.Track);
        Assert.Equal("HYPNO_SHROOM", def.Reward!.EffectiveSeedId);
        Assert.Equal("seed", def.Reward.EffectiveKind);
    }

    [Theory]
    [InlineData(1, 0)] [InlineData(2, 0)] [InlineData(3, 1)] [InlineData(4, 1)]
    [InlineData(5, 2)] [InlineData(6, 2)] [InlineData(7, 3)] [InlineData(8, 3)]
    [InlineData(9, 4)] [InlineData(10, 4)] [InlineData(11, 5)] [InlineData(12, 5)]
    public void PhaseForWave_MatchesIntegerCurve(int wave, int expected)
    {
        Assert.Equal(expected, WhackAZombieRules.PhaseForWave(wave));
    }

    [Fact]
    public void GroupRolls_UseTripleThenDouble_PailOnlyBelowThree_ConeThenNormal()
    {
        var d = new[] { 0, 30, 10, 10, 15, 18 };
        var t = new[] { 0, 0, 0, 0, 10, 13 };
        var p = new[] { 0, 0, 0, 10, 15, 15 };
        var c = new[] { 0, 0, 30, 30, 30, 30 };
        Assert.Equal((1, 0), WhackAZombieRules.DecideGroup(d, t, p, c, 0, 0, 0, false, 20));
        Assert.Equal((2, 0), WhackAZombieRules.DecideGroup(d, t, p, c, 1, 29, 0, false, 20));
        Assert.Equal((1, 0), WhackAZombieRules.DecideGroup(d, t, p, c, 1, 30, 99, false, 20));
        Assert.Equal((2, 1), WhackAZombieRules.DecideGroup(d, t, p, c, 2, 9, 0, false, 20));
        Assert.Equal((1, 1), WhackAZombieRules.DecideGroup(d, t, p, c, 2, 10, 29, false, 20));
        Assert.Equal((1, 0), WhackAZombieRules.DecideGroup(d, t, p, c, 2, 10, 30, false, 20));
        // Wave 7/8 phase 3: triple=0, double=10, pail=10, cone=30.
        Assert.Equal((2, 2), WhackAZombieRules.DecideGroup(d, t, p, c, 3, 9, 9, false, 20));
        Assert.Equal((1, 2), WhackAZombieRules.DecideGroup(d, t, p, c, 3, 10, 9, false, 20));
        Assert.Equal((1, 1), WhackAZombieRules.DecideGroup(d, t, p, c, 3, 10, 39, false, 20));
        // Phase 4 triple and pail trip: count 3 cannot roll a pail, typeHit<45 falls to cone.
        Assert.Equal((3, 1), WhackAZombieRules.DecideGroup(d, t, p, c, 4, 9, 0, false, 20));
        Assert.Equal((2, 2), WhackAZombieRules.DecideGroup(d, t, p, c, 4, 24, 14, false, 20));
        Assert.Equal((1, 0), WhackAZombieRules.DecideGroup(d, t, p, c, 4, 25, 45, false, 20));
        // Phase 5 full table.
        Assert.Equal((3, 1), WhackAZombieRules.DecideGroup(d, t, p, c, 5, 12, 14, false, 20));
        Assert.Equal((2, 2), WhackAZombieRules.DecideGroup(d, t, p, c, 5, 13, 14, false, 20));
        Assert.Equal((2, 1), WhackAZombieRules.DecideGroup(d, t, p, c, 5, 30, 44, false, 20));
        Assert.Equal((1, 0), WhackAZombieRules.DecideGroup(d, t, p, c, 5, 31, 45, false, 20));
        // Final wave forces count=20 regardless of aNumHit; the type is overwritten per zombie.
        Assert.Equal((20, 1), WhackAZombieRules.DecideGroup(d, t, p, c, 3, 0, 5, true, 20));
    }

    [Fact]
    public void Curves_MatchSourceEndpointsAndRounding()
    {
        Assert.Equal(1f, WhackAZombieRules.MaxSpeed(new[] { 1.0, 3.0 }, 1));
        Assert.Equal(1.0165289f, WhackAZombieRules.MaxSpeed(new[] { 1.0, 3.0 }, 2), 5);
        Assert.Equal(1 + 2f * (7f / 11f) * (7f / 11f), WhackAZombieRules.MaxSpeed(new[] { 1.0, 3.0 }, 8), 5);
        Assert.Equal(3f, WhackAZombieRules.MaxSpeed(new[] { 1.0, 3.0 }, 12));
        // Curve(1,12,wave,100,30,LINEAR) / Curve(...,200,60) integer-rounded halves away from zero.
        Assert.Equal(94, WhackAZombieRules.SpawnCounterMin(new[] { 100, 30 }, 2));
        Assert.Equal(187, WhackAZombieRules.SpawnCounterMax(new[] { 200, 60 }, 2));
        Assert.Equal(55, WhackAZombieRules.SpawnCounterMin(new[] { 100, 30 }, 8));
        Assert.Equal(111, WhackAZombieRules.SpawnCounterMax(new[] { 200, 60 }, 8));
        Assert.Equal(30, WhackAZombieRules.SpawnCounterMin(new[] { 100, 30 }, 12));
        Assert.Equal(60, WhackAZombieRules.SpawnCounterMax(new[] { 200, 60 }, 12));
        var rng = new Mt19937(12345u);
        for (var wave = 1; wave <= 8; wave++)
        {
            var min = WhackAZombieRules.SpawnCounterMin(new[] { 100, 30 }, wave);
            var max = WhackAZombieRules.SpawnCounterMax(new[] { 200, 60 }, wave);
            var value = WhackAZombieRules.NextSpawnCounter(rng, new[] { 100, 30 }, new[] { 200, 60 }, wave);
            Assert.InRange(value, min, max);
        }
    }

    [Fact]
    public void AllowedPool_IsOrderedNormalConePail_AndReducedPoolFallsBack()
    {
        var allowed = new[] { 0, 2, 4 };
        Assert.Equal(0, WhackAZombieRules.TypeIndexForRole(allowed, WhackAZombieRules.NormalRole));
        Assert.Equal(2, WhackAZombieRules.TypeIndexForRole(allowed, WhackAZombieRules.ConeRole));
        Assert.Equal(4, WhackAZombieRules.TypeIndexForRole(allowed, WhackAZombieRules.PailRole));
        Assert.Equal(7, WhackAZombieRules.TypeIndexForRole(new[] { 7 }, WhackAZombieRules.PailRole));
        // Missing pail role falls back to the cone entry, never outside the declared pool.
        Assert.Equal(9, WhackAZombieRules.TypeIndexForRole(new[] { 7, 9 }, WhackAZombieRules.PailRole));
        Assert.Equal(9, WhackAZombieRules.TypeIndexForRole(new[] { 7, 9 }, WhackAZombieRules.ConeRole));
    }

    [Fact]
    public void WeightedPick_ConsumesOneDrawAndZeroWeightIsNeverPicked()
    {
        var weights = new[] { 1, 1000, 1 };
        var rng = new Mt19937(7u);
        var sawOccupied = false;
        for (var i = 0; i < 256; i++)
        {
            var pick = WhackAZombieRules.PickWeightedIndex(weights, rng);
            Assert.InRange(pick, 0, 2);
            if (pick != 1) sawOccupied = true;
        }
        Assert.True(sawOccupied);
        Assert.Equal(-1, WhackAZombieRules.PickWeightedIndex(new[] { 0, 0, 0 }, rng));
        // Once the occupied hole has weight 0 in a per-cell array it cannot be picked again.
        Assert.Equal(-1, WhackAZombieRules.PickWeightedIndex(new[] { 0, 0 }, rng));
        // The picker equals the source subtract-until-negative loop for the same RNG state.
        for (var seed = 1u; seed <= 20u; seed++)
        {
            var w = new[] { 3, 5, 7, 11 };
            var total = w.Sum();
            var a = new Mt19937(seed);
            var b = new Mt19937(seed);
            var expected = -1;
            var roll = b.NextBelow(total);
            for (var k = 0; k < w.Length; k++)
            {
                roll -= w[k];
                if (roll < 0) { expected = k; break; }
            }
            Assert.Equal(expected, WhackAZombieRules.PickWeightedIndex(w, a));
        }
    }

    [Fact]
    public void HammerFoley_NewSwingBonkAndExistingDirtRiseRowsAreWired()
    {
        Assert.True(FoleyCueTable.TryGet("swing", out var swing));
        Assert.Equal(47, swing.FoleyType);
        Assert.Equal(2f, swing.PitchRange);
        Assert.Equal(new[] { "swing.ogg" }, swing.Candidates);
        Assert.True(FoleyCueTable.TryGet("bonk", out var bonk));
        Assert.Equal(48, bonk.FoleyType);
        Assert.Equal(2f, bonk.PitchRange);
        Assert.Equal(new[] { "bonk.ogg" }, bonk.Candidates);
        Assert.True(FoleyCueTable.TryGet("dirt_rise", out var dirt));
        Assert.Equal(80, dirt.FoleyType);
        Assert.Equal(new[] { "dirt_rise.ogg" }, dirt.Candidates);
    }

    [Fact]
    public void AnyOtherLevelDefinition_CanSwitchToWhackWithoutChangingItsId()
    {
        // Pure in-memory switch on 2-1: the definition id stays 2-1 while the mode fields
        // and whackAZombie block select the same generic runtime path as any JSON level.
        var data = Data;
        var def25 = data.GetLevelDefinition(15);
        var def = data.GetLevelDefinition(11);
        def.IsMinigame = true;
        def.MinigameMode = "whack_a_zombie";
        def.SeedBank = def25.SeedBank;
        def.AllowedZombies = def25.AllowedZombies;
        def.WhackAZombie = def25.WhackAZombie;
        def.Waves = def25.Waves;
        def.StartingSun = 0;
        def.SkySunEnabled = false;
        def.Graves = null;
        def.Intro = null;
        def.Lawn = null;
        def.Chooser = null;
        def.ReadySetPlant = new LevelReadySetPlantDefinition { Enabled = false };
        def.Tutorial = null;
        var plan = LevelInterpreter.Interpret(def, data);
        Assert.Equal("2-1", plan.Id);
        Assert.True(plan.IsMinigame);
        Assert.Equal("whack_a_zombie", plan.MinigameMode);
        Assert.NotNull(plan.WhackAZombie);
        Assert.Equal(3, plan.Cards.Count);
        Assert.Equal(CardSelectionMode.Locked, plan.CardSelection);
        Assert.Equal(0, plan.StartingSun);
        Assert.False(plan.SkySunEnabled);
    }
}
