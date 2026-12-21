using System;
using System.Collections.Generic;
using System.Linq;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.Level;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>r132: adventure 3-5 is the original LittleTrouble mini-game. Data-driven rules from
/// PvZ-Portable LawnApp.cpp:2112, Board.cpp:632/700/5396/8634, Challenge.cpp:233/1525/2347,
/// CutScene.cpp:163/562, Zombie.cpp:876/4592/5328/7301/9385. Runtime real-window evidence lives
/// in src/Dev/R132LittleTroubleProbe.cs.</summary>
public class LittleTroubleR132Tests
{
    private static GameData Data => GameDataLoader.LoadEmbedded();
    private static ActorCatalog Catalog => ActorCatalog.LoadEmbedded();

    [Fact]
    public void Embedded35_IsLittleTrouble_ModeRulesAndOriginalDataSurface()
    {
        var data = Data;
        var def = data.GetLevel(25).Definition;
        var plan = LevelInterpreter.Interpret(def, data);
        Assert.Equal("3-5", plan.Id);
        Assert.True(plan.IsMinigame);
        Assert.Equal("little_trouble", plan.MinigameMode);
        Assert.Equal(CardSelectionMode.Conveyor, plan.CardSelection);
        Assert.Empty(plan.Cards);
        Assert.Equal(0, plan.ChooserRequired);
        Assert.Empty(plan.ChooserPoolSeedIndices);
        Assert.Equal("weighted_pool", plan.ConveyorMode);
        var lt = plan.LittleTrouble;
        Assert.NotNull(lt);
        Assert.True(lt!.Enabled);
        Assert.Equal(0.5f, lt.ZombieScale);
        Assert.Equal(4, lt.HealthDivisor);
        Assert.Equal(750, lt.InterWaveCountdownTicks);
        Assert.Equal(4, lt.LootSkipDenominator);
        Assert.Equal(40f, lt.GroanPitchMin);
        Assert.Equal(50f, lt.GroanPitchMax);
        // Original adventure first play: gZombieWaves[24] = 20 (Board.cpp 600-616); flags 9/19.
        Assert.Equal(20, plan.Waves.WaveCount);
        Assert.Equal(200, plan.Waves.FirstCountdownTicks);
        Assert.Equal(200, plan.Waves.FirstCountdownReplayTicks);
        Assert.Equal(new[] { 9, 19 }, plan.Waves.Points!.FlagWaveIndices.ToArray());
        Assert.Equal(new[] { 9, 19 }, Enumerable.Range(0, 20).Where(plan.Waves.IsFlagWave).ToArray());
        Assert.Equal(20, plan.Waves.Points.Budgets.Count);
        Assert.All(plan.Waves.Points.Budgets, b => Assert.Equal(4, b.PointMultiplier));
        Assert.Equal(new[] { "ZOMBIE", "CONEHEAD_ZOMBIE", "FOOTBALL_ZOMBIE", "SNORKEL_ZOMBIE" }, def.AllowedZombies.ToArray());
        var street = def.Intro!.StreetZombies!;
        Assert.Equal(15, street.Capacity);
        Assert.Equal(50, street.JitterX);
        Assert.Equal(50, street.JitterY);
        Assert.Equal(-25, street.JitterOffsetX);
        Assert.Equal(-25, street.JitterOffsetY);
        Assert.Equal("loonboon", def.Music.Track);
        Assert.Equal("chooseyourseeds", def.Intro.Music!.Track);
        Assert.Equal("JALAPENO", Assert.Single(def.Reward!.Seeds));
        Assert.Equal("3-6", def.NextLevel);
        Assert.True(def.ReadySetPlant!.Enabled);
        Assert.True(def.CoinDropEnabled);
    }

    [Fact]
    public void Embedded35_ValidatesStructurally_AndOtherLevelsRemainClean()
    {
        var data = Data;
        var problems = new List<LevelProblem>();
        LevelValidator.ValidateStructure(data.GetLevel(25).Definition, "embedded:3-5", problems);
        Assert.Empty(problems);
        foreach (var level in data.Levels)
        {
            var list = new List<LevelProblem>();
            LevelValidator.ValidateStructure(level.Definition, $"embedded:{level.Id}", list);
            Assert.Empty(list);
        }
    }

    [Fact]
    public void Validator_RejectsMalformedLittleTroubleFields()
    {
        AssertProblem(def => def.LittleTrouble = null, "$.littleTrouble");
        AssertProblem(def => def.LittleTrouble!.Enabled = false, "$.littleTrouble.enabled");
        AssertProblem(def => def.LittleTrouble!.ZombieScale = 0f, "$.littleTrouble.zombieScale");
        AssertProblem(def => def.LittleTrouble!.ZombieScale = 1.5f, "$.littleTrouble.zombieScale");
        AssertProblem(def => def.LittleTrouble!.HealthDivisor = 0, "$.littleTrouble.healthDivisor");
        AssertProblem(def => def.LittleTrouble!.InterWaveCountdownTicks = 0, "$.littleTrouble.interWaveCountdownTicks");
        AssertProblem(def => def.LittleTrouble!.LootSkipDenominator = -1, "$.littleTrouble.lootSkipDenominator");
        AssertProblem(def => def.LittleTrouble!.GroanPitchMax = 39f, "$.littleTrouble.groanPitchMin/groanPitchMax");
        AssertProblem(def => def.SeedBank.Mode = "chooser", "$.seedBank.mode");
        AssertProblem(def => def.ConveyorMode = string.Empty, "$.conveyorMode");
        AssertProblem(def => def.Waves.Mode = "script", "$.waves.mode");
        AssertProblem(def => def.Conveyor!.Pool[0].CountWeightRamp!.MaxCount = 0, "$.conveyor.pool[0].countWeightRamp");
        AssertProblem(def => def.Conveyor!.Pool[0].CountWeightRamp!.EndWeight = 26, "$.conveyor.pool[0].countWeightRamp.endWeight");
        AssertProblem(def => def.Intro!.StreetZombies!.JitterOffsetX = 1001, "$.intro.streetZombies.jitterOffset");

        // The block is only valid on the matching minigameMode (tested on 3-4, a regular chooser level).
        var other = Data.GetLevel(24).Definition;
        other.LittleTrouble = new LevelLittleTroubleDefinition();
        var problems = new List<LevelProblem>();
        LevelValidator.ValidateStructure(other, "test", problems);
        Assert.Contains(problems, p => p.Path == "$.littleTrouble");
    }

    [Fact]
    public void Interpreter_RequiresEnabledLittleTroubleBlock_ForTheMode()
    {
        var data = Data;
        var missing = data.GetLevel(25).Definition;
        missing.LittleTrouble = null;
        Assert.Throws<LevelInterpretationException>(() => LevelInterpreter.Interpret(missing, data));
        var disabled = Data.GetLevel(25).Definition;
        disabled.LittleTrouble!.Enabled = false;
        Assert.Throws<LevelInterpretationException>(() => LevelInterpreter.Interpret(disabled, data));
        var foreign = Data.GetLevel(24).Definition;
        foreign.LittleTrouble = new LevelLittleTroubleDefinition();
        Assert.Throws<LevelInterpretationException>(() => LevelInterpreter.Interpret(foreign, data));
        // Ordinary levels have no LittleTrouble plan.
        Assert.Null(LevelInterpreter.Interpret(Data.GetLevel(24).Definition, data).LittleTrouble);
        Assert.Null(LevelInterpreter.Interpret(Data.GetLevel(5).Definition, data).LittleTrouble);
    }

    [Fact]
    public void ConveyorWeight_LinearLilyPadRamp_MatchesOriginalAnimateCurveTable()
    {
        // PvzpAnimateCurve(0,18,total,25,1,CURVE_LINEAR) rounded by FloatRoundToInt.
        var expected = new[] { 25, 24, 22, 21, 20, 18, 17, 16, 14, 13, 12, 10, 9, 8, 6, 5, 4, 2, 1 };
        for (var total = 0; total < expected.Length; total++)
            Assert.Equal(expected[total], ConveyorWeightRules.LilyPadWeight(25, total));
        Assert.Equal(1, ConveyorWeightRules.LilyPadWeight(25, 18));
        Assert.Equal(1, ConveyorWeightRules.LilyPadWeight(25, 19));
        Assert.Equal(1, ConveyorWeightRules.LilyPadWeight(25, 100));
        // Generic data ramp (start weight is the pool entry weight).
        Assert.Equal(15, ConveyorWeightRules.Ramp(15, 0, 10, 3, 0));
        Assert.Equal(3, ConveyorWeightRules.Ramp(15, 0, 10, 3, 10));
        Assert.Equal(9, ConveyorWeightRules.Ramp(15, 0, 10, 3, 5));
        Assert.Equal(1, ConveyorWeightRules.Ramp(25, 0, 18, 1, 18));
    }

    [Fact]
    public void ConveyorPool35_UsesTheFourOriginalEntriesWeightsAndCrowdRule()
    {
        var candy = Data.GetLevel(25).Definition.Conveyor!;
        Assert.Equal(new[] { "LILY_PAD", "WALL_NUT", "PEASHOOTER", "CHERRY_BOMB" }, candy.Pool.Select(entry => entry.CardId).ToArray());
        Assert.Equal(new[] { 25, 15, 25, 35 }, candy.Pool.Select(entry => entry.Weight).ToArray());
        Assert.Equal(100, candy.Pool.Sum(entry => entry.Weight));
        Assert.Empty(candy.InitialCards);
        Assert.Equal(200, candy.StartCountdownTicks);
        Assert.Equal(10, candy.SlotCapacity);
        Assert.True(candy.Free);
        Assert.Equal(3, candy.CrowdWeightRule!.MinCountFor5);
        Assert.Equal(4, candy.CrowdWeightRule.MinCountFor1);
        Assert.True(candy.LastCardHalfWeight);
        // 1-5 must stay the generic WALL_NUT 85 / EXPLODE_O_NUT 15 pool with initial WALL_NUT.
        var bowling = Data.GetLevel(5).Definition.Conveyor!;
        Assert.Equal(new[] { "WALL_NUT", "EXPLODE_O_NUT" }, bowling.Pool.Select(entry => entry.CardId).ToArray());
        Assert.Equal(new[] { 85, 15 }, bowling.Pool.Select(entry => entry.Weight).ToArray());
        Assert.Equal(new[] { "WALL_NUT" }, bowling.InitialCards.ToArray());
        Assert.Null(bowling.CrowdWeightRule);
        Assert.False(bowling.LastCardHalfWeight);
        Assert.All(bowling.Pool, entry => Assert.Null(entry.CountWeightRamp));
        Assert.Equal(400, bowling.StartCountdownTicks);
    }

    [Theory]
    [InlineData("Z_01", 67, 0)]
    [InlineData("Z_02", 67, 92)]
    [InlineData("Z_08", 67, 350)]
    [InlineData("Z_12", 67, 0)]
    public void Spawn_TinyZombie_GetsHalfScaleAndQuarterHealthAndArmor(string actorId, int body, int helmet)
    {
        var catalog = Catalog;
        var host = new NullActorHost(77u);
        var preview = ActorSimulation.Spawn(catalog, catalog.Get(actorId), 1, 700f, 280f, 2, 0,
            aiEnabled: false, host, isPreview: true, rollInitializeSpawnX: false, isFlagWave: false,
            previewPosition: null, relatedLeaderHandle: 0, summonSlot: -1,
            zombieScale: 0.5f, zombieHealthDivisor: 4, groanPitchMin: 40f, groanPitchMax: 50f);
        Assert.Equal(0.5f, preview.ZombieScale);
        Assert.True(preview.HasRuntimeZombieScale);
        Assert.Equal(body, preview.MaxHealth);
        Assert.Equal(body, preview.Health);
        Assert.Equal(helmet, preview.HelmetHealth);
        Assert.Equal(helmet, preview.HelmetMaxHealth);
        Assert.Equal(helmet > 0, preview.ActiveHelmetType != 0);
        Assert.Equal(0, preview.ShieldHealth);
        Assert.Equal(40f, preview.GroanPitchMin);
        Assert.Equal(50f, preview.GroanPitchMax);
        Assert.True(preview.IsPreview);
        // Original Zombie::GetZombieRect/GetZombieAttackRect never multiply by mScaleZombie:
        // the hit/chew footprint stays the full-size data body span even for tiny zombies.
        Assert.Equal(ZombieBodySpan.From(catalog.Get(actorId)), ZombieBodySpan.From(preview));
        Assert.Equal(36f, ZombieBodySpan.DefaultLeft);
        Assert.Equal(42f, ZombieBodySpan.DefaultWidth);

        // A default spawn (no LittleTrouble modifiers) is byte-for-byte the old ordinary zombie.
        var ordinary = ActorSimulation.Spawn(catalog, catalog.Get(actorId), 2, 700f, 280f, 2, 0, true, host);
        Assert.Equal(1f, ordinary.ZombieScale);
        Assert.False(ordinary.HasRuntimeZombieScale);
        Assert.Equal(270, ordinary.MaxHealth);
        Assert.Equal(0f, ordinary.GroanPitchMin);
        Assert.Equal(0f, ordinary.GroanPitchMax);
        if (actorId == "Z_02") Assert.Equal(370, ordinary.HelmetHealth);
        if (actorId == "Z_08") Assert.Equal(1400, ordinary.HelmetHealth);
    }

    [Fact]
    public void PoolRiseScale_OriginalAltitudeAndScreenClipAtHalfScale()
    {
        // Zombie::UpdateZombieRiseFromGrave pool branch: curve -150..-40 times mScaleZombie.
        Assert.Equal(-150f, GraveRiseRules.PoolAltitudeForCounter(50, 1f), 3);
        Assert.Equal(-40f, GraveRiseRules.PoolAltitudeForCounter(0, 1f), 3);
        Assert.Equal(-75f, GraveRiseRules.PoolAltitudeForCounter(50, 0.5f), 3);
        Assert.Equal(-20f, GraveRiseRules.PoolAltitudeForCounter(0, 0.5f), 3);
        Assert.Equal(-47.5f, GraveRiseRules.PoolAltitudeForCounter(25, 0.5f), 3);
        // The waterline is a screen-space line; at s=.5 the local bottom compensates the pivot.
        Assert.Equal(101f, GraveRiseRules.PoolRiseClipBottomLocal(-20f), 3);
        Assert.Equal(82f, GraveRiseRules.PoolRiseClipBottomLocal(-20f, 0.5f), 3);
        // Ordinary PHASE_RISING_FROM_GRAVE clip: (121 - 120(1-s) + altitude - min(counter,40)) / s.
        Assert.Equal(76f, GraveRiseRules.RisingClipBottomLocal(-20f, 25), 3);
        Assert.Equal((121f - 60f - 20f - 25f) / 0.5f, GraveRiseRules.RisingClipBottomLocal(-20f, 25, 0.5f), 3);
    }

    [Fact]
    public void Spawn_HalfScale_DoublesGaitRate_AndKeepsWorldDisplacementPerTick()
    {
        var catalog = Catalog;
        var check = new List<string> { "Z_01", "Z_02", "Z_08" };
        foreach (var id in check)
        {
            var host = new NullActorHost(20261213u);
            var actor = ActorSimulation.Spawn(catalog, catalog.Get(id), 1, 700f, host.GetZombieRowY(700f, 2), 2, 0, true, host);
            var normalRate = actor.WalkRateFps;
            var normalX = actor.X;
            ActorSimulation.Step(actor, host);
            var normalMove = actor.X - normalX;

            var host2 = new NullActorHost(20261213u);
            var tiny = ActorSimulation.Spawn(catalog, catalog.Get(id), 1, 700f, host2.GetZombieRowY(700f, 2), 2, 0, true, host2,
                isPreview: false, rollInitializeSpawnX: false, isFlagWave: false, previewPosition: null,
                relatedLeaderHandle: 0, summonSlot: -1, zombieScale: 0.5f, zombieHealthDivisor: 4);
            Assert.True(normalRate > 1f, $"{id} normal rate {normalRate}");
            Assert.Equal(normalRate * 2f, tiny.WalkRateFps, 4);
            var tinyX = tiny.X;
            ActorSimulation.Step(tiny, host2);
            var tinyMove = tiny.X - tinyX;
            // Original UpdateAnimSpeed / mScaleZombie: animation runs twice as fast at half scale
            // while UpdateZombieWalking multiplies the _ground displacement by mScaleZombie, so
            // the world speed (and same-tick displacement) is unchanged.
            Assert.Equal(normalMove, tinyMove, 4);
            Assert.True(normalMove < 0f, $"{id} should walk left: {normalMove}");
        }
    }

    [Fact]
    public void RuntimeScaleShadowGeometry_MatchesOriginalDrawShadowBranches()
    {
        var catalog = Catalog;
        var z1 = catalog.Get("Z_01");
        var z8 = catalog.Get("Z_08");
        var z12 = catalog.Get("Z_12");
        // scale 1 remains the old data anchors.
        Assert.Equal(523f, z1.GroundShadowWorldX(500f));
        Assert.Equal(541f, z8.GroundShadowWorldX(500f));
        Assert.Equal(535f, z12.GroundShadowWorldX(500f));
        // At s=.5: ordinary branch = -10 + 23 = +13; Football forward = (10-20)+(20+10.5)=20.5;
        // Football backwards = (10-20)-5.5=-15.5; Snorkel = -10+35=25; normal backwards = -10+11=1.
        Assert.Equal(513f, z1.GroundShadowWorldX(500f, false, 0.5f));
        Assert.Equal(501f, z1.GroundShadowWorldX(500f, true, 0.5f));
        Assert.Equal(520.5f, z8.GroundShadowWorldX(500f, false, 0.5f));
        Assert.Equal(484.5f, z8.GroundShadowWorldX(500f, true, 0.5f), 3);
        Assert.Equal(525f, z12.GroundShadowWorldX(500f, false, 0.5f));
        // Shadow Y is not changed by mScaleZombie (source adds only constant type offsets).
        Assert.Equal(z1.GroundShadowWorldY(40f), z1.GroundShadowWorldY(40f));
        Assert.Equal(132f, z1.GroundShadowWorldY(40f));
        Assert.Equal(132f, z8.GroundShadowWorldY(40f));
        Assert.Equal(20f, z8.Reanim!.ZombieScaleOffsetY);
        Assert.Equal(0f, z1.Reanim!.ZombieScaleOffsetY);
        Assert.Equal(0f, z12.Reanim!.ZombieScaleOffsetY);
        Assert.Equal(21f, z8.Shadow!.ScaleZombieSlopeX);
        Assert.Equal(-11f, z8.Shadow.BackwardsScaleZombieSlopeX);
        Assert.Equal(0f, z1.Shadow!.ScaleZombieSlopeX);
        Assert.Equal(0f, z12.Shadow!.ScaleZombieSlopeX);
    }

    [Fact]
    public void StreetJitter_LittleTrouble_SignedRangeMatchesCutScenePlaceAZombie()
    {
        // CutScene::PlaceAZombie 163-167: base + Rand(50)-25 on Y then X (data driven).
        var cell = new LevelSceneMath.StreetZombieCell(1, 2);
        var rng = new Mt19937(20261213u);
        var oracle = new Mt19937(20261213u);
        var slot = LevelSceneMath.ApplyStreetZombieJitter(cell, 830, 70, 56, 90, 30, 50, 50, rng,
            actorTypeIndex: -1, poolStage: false, jitterMinX: -25, jitterMinY: -25);
        var drawY = oracle.NextBelow(50) - 25;
        var drawX = oracle.NextBelow(50) - 25;
        Assert.Equal((1, 2), (slot.Column, slot.Row));
        Assert.Equal(830 + 56 + drawX, (int)MathF.Round(slot.X));
        Assert.Equal(70 + 180 + 30 + drawY, (int)MathF.Round(slot.Y));
        Assert.Equal(oracle.NextUInt32(), rng.NextUInt32());
        Assert.InRange(drawX, -25, 24);
        Assert.InRange(drawY, -25, 24);
    }

    [Fact]
    public void LittleTrouble_IsRouted_WithLevelSceneCapabilityAndNoIdWhitelist()
    {
        var data = Data;
        Assert.True(LevelSceneRoute.IsImplemented("3-5", data));
        Assert.Null(LevelSceneRoute.GetUnsupportedReason(data.GetLevel(25).Definition, data));
        Assert.Equal("", LevelSceneRoute.GetUnsupportedReason(data.GetLevel(25).Definition, data) ?? string.Empty);
    }

    private static void AssertProblem(Action<LevelDefinition> mutate, string path)
    {
        var def = Data.GetLevel(25).Definition;
        mutate(def);
        var problems = new List<LevelProblem>();
        LevelValidator.ValidateStructure(def, "test", problems);
        Assert.Contains(problems, p => p.Path == path);
    }
}
