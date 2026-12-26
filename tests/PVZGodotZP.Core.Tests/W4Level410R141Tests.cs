using System;
using System.Collections.Generic;
using System.Linq;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.Actors;
using PVZGodotZP.Level;
using PVZGodotZP.Simulation;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>r141 4-10 Stormy Night: v3 data, conveyor-only bank, weather state machine,
/// draw formulas and the source-true replay schedule helper (Yeti at half of 30 waves).</summary>
public class W4Level410R141Tests
{
    private static GameData Data => GameDataLoader.LoadEmbedded();
    private static LevelDefinition Def(GameData data) => data.Levels.First(l => l.Id == "4-10").Definition;

    [Fact]
    public void Level410_V3Migration_RoutedStormyFogFalse_Pool_ConveyorOnly()
    {
        var data = Data; var def = Def(data);
        Assert.Equal("4-10", def.Id); Assert.Equal(40, def.Index); Assert.Equal(3, def.SchemaVersion);
        Assert.True(def.Capabilities?.LevelScene == true);
        Assert.True(LevelSceneRoute.IsImplemented(def, data));
        Assert.Null(LevelSceneRoute.GetUnsupportedReason(def, data));
        Assert.Equal("fog", def.Terrain.Kind); Assert.Equal(6, def.Terrain.Rows); Assert.Equal(6, def.Terrain.PlayableRows.Count);
        Assert.NotNull(def.Fog); Assert.False(def.Fog!.Enabled);
        Assert.NotNull(def.StormyNight); Assert.True(def.StormyNight!.Enabled);
        Assert.Equal(3, def.PoolRise!.Count);
        var plan = LevelInterpreter.Interpret(def, data);
        Assert.Null(plan.Fog); Assert.True(plan.StormyNight is { Enabled: true });
        Assert.True(BoardGeometry.IsWaterRow(plan.Terrain, 2)); Assert.True(BoardGeometry.IsWaterRow(plan.Terrain, 3));
        Assert.Equal(CardSelectionMode.Conveyor, plan.CardSelection); Assert.Empty(plan.Cards);
        Assert.Equal("conveyor", def.SeedBank.Mode); Assert.Equal(10, def.SeedBank.Capacity); Assert.Null(def.SeedBank.Chooser);
        Assert.Equal("weighted_pool", def.ConveyorMode);
        Assert.Equal(new[] { "ZOMBIE", "CONEHEAD_ZOMBIE", "BUCKETHEAD_ZOMBIE", "JACK_IN_THE_BOX_ZOMBIE", "BALLOON_ZOMBIE", "DIGGER_ZOMBIE", "POGO_ZOMBIE" }, def.AllowedZombies.ToArray());
        Assert.DoesNotContain("ZOMBIE_YETI", def.AllowedZombies);
        var problems = new List<LevelProblem>();
        LevelValidator.ValidateStructure(def, "test:4-10", problems);
        Assert.Empty(problems);
    }

    [Fact]
    public void Level410_Waves_20Flags919_Multiplier3_First200_NoFirstRunYeti()
    {
        var data = Data; var def = Def(data); var plan = LevelInterpreter.Interpret(def, data);
        Assert.Equal(20, plan.Waves.WaveCount); Assert.Equal(200, plan.Waves.FirstCountdownTicks);
        Assert.Equal(200, def.FirstCountdownReplay); Assert.Equal(200, def.Waves.FirstCountdown);
        var rules = plan.Waves.Points!;
        Assert.Equal(3.0, rules.PointMultiplier);
        Assert.Equal(new[] { 9, 19 }, rules.FlagWaveIndices.ToArray());
        Assert.Equal(20, rules.Budgets.Count);
        Assert.Equal(-1, rules.IntroducedZombieTypeIndex);
        Assert.All(rules.Budgets, b => {
            Assert.Equal(-1, b.IntroZombieTypeIndex);
            Assert.DoesNotContain(b.ForcedZombieTypeIndices, t => data.GetZombie(t).Id == "ZOMBIE_YETI");
            Assert.DoesNotContain(b.MissingZombieTypeIndices, t => data.GetZombie(t).Id == "ZOMBIE_YETI");
        });
        var w10 = rules.Budgets.Single(b => b.Index == 10);
        Assert.Equal(4, w10.BasePoints); Assert.Equal(12, w10.PointsAfterMultiplier); Assert.Empty(w10.ForcedZombieTypeIndices); Assert.Equal(12, w10.PointsAfterMissing); Assert.Equal(12, w10.SpendBudget);
        var w19 = rules.Budgets.Single(b => b.Index == 19);
        Assert.True(w19.IsFlag); Assert.Equal(7, w19.PlainNormals); Assert.Equal(9, w19.PointsAfterFlag); Assert.Equal(27, w19.PointsAfterMultiplier);
        Assert.Equal(new[] { "ZOMBIE", "ZOMBIE", "ZOMBIE", "ZOMBIE", "ZOMBIE", "ZOMBIE", "ZOMBIE", "FLAG_ZOMBIE" }, w19.ForcedZombieTypeIndices.Select(t => data.GetZombie(t).Id).ToArray());
        Assert.Equal(new[] { "CONEHEAD_ZOMBIE", "BUCKETHEAD_ZOMBIE", "JACK_IN_THE_BOX_ZOMBIE", "BALLOON_ZOMBIE", "DIGGER_ZOMBIE", "POGO_ZOMBIE" }, w19.MissingZombieTypeIndices.Select(t => data.GetZombie(t).Id).ToArray());
        Assert.Equal(8, w19.PointsAfterMissing); Assert.Equal(8, w19.SpendBudget);
    }

    [Fact]
    public void Level410_DaveAlways1101_BattleMusicEmpty_RewardCabbageSeed_Next51_NotFinal()
    {
        var data = Data; var def = Def(data);
        Assert.NotNull(def.Dave); Assert.Single(def.Dave!.Variants);
        Assert.Equal(1101, def.Dave.Variants[0].StartKey); Assert.Null(def.Dave.Variants[0].When);
        Assert.Equal("chooseyourseeds", def.Intro!.Music!.Track);
        Assert.Equal(string.Empty, def.Music.Track);
        Assert.Equal("seed", def.Reward!.EffectiveKind); Assert.Equal("CABBAGE_PULT", def.Reward.EffectiveSeedId);
        Assert.Equal(new[] { "CABBAGE_PULT" }, def.Reward.Seeds.ToArray());
        Assert.DoesNotContain("CABBAGE_PULT", def.Conveyor!.Pool.Select(p => p.CardId));
        Assert.Equal("5-1", def.NextLevel);
        Assert.NotEqual(true, def.Completion?.FinishesAdventure);
        Assert.Contains(data.Levels, l => l.Id == "5-1");
        // FINAL_LEVEL=50 owns the silver sunflower; 4-10 must NOT set the finishing flag.
        Assert.NotEqual(true, Def(data).Completion?.FinishesAdventure);
    }

    [Fact]
    public void Level410_Intro_Bg4Backyard_StreetCapacity18_SevenTypesAndPoolDucky()
    {
        var data = Data; var def = Def(data);
        Assert.Equal("PLAYERS_BACKYARD", def.Intro!.HouseLabel!.TextKey);
        Assert.Equal("background4.jpg", def.Background!.Texture); Assert.Equal(-220, def.Background.OffsetX);
        Assert.Equal(550, def.Lawn!.MowerEntryTicks); Assert.True(def.ReadySetPlant!.Enabled); Assert.Equal(1830, def.ReadySetPlant.DurationTicks);
        Assert.Equal(10, def.Presentation.SeedBankSlots);
        Assert.Equal(new[] { "Z_01", "Z_02", "Z_03", "Z_16", "Z_17", "Z_18", "Z_19", "Z_20" }, def.Intro.StreetZombies!.Types!.ToArray());
        Assert.Equal(18, def.Intro.StreetZombies.Capacity);
        var plan = LevelInterpreter.Interpret(def, data);
        var composed = WaveBudgetComposer.ComposeSchedule(plan.Waves, data, new Mt19937(20261213u));
        var preview = StreetPreviewInterpreter.Interpret(def.Intro.StreetZombies, plan.Waves, data, 20261213u, composed, poolStage: BoardGeometry.HasPool(plan.Terrain));
        Assert.Equal(18, preview.Capacity);
        Assert.DoesNotContain(preview.ActorIds, id => id == "Z_20"); // first-run: zero candidates, no actual Yeti preview
        Assert.Contains(preview.Entries, e => e.ActorId == "Z_20" && e.Count == 0);
        Assert.Contains(preview.Entries, e => e.ActorId == "Z_11" && e.Count == 1); // StageHasPool forced Ducky 1
        Assert.DoesNotContain(preview.CandidateTypeIndices, t => data.GetZombie(t).Id == "ZOMBIE_YETI");
    }

    [Fact]
    public void Level410_Conveyor_8PoolWeights_Rules_Ramp_Intervals()
    {
        var def = Def(Data); var c = def.Conveyor!;
        // R157 user acceptance: 4-10 is ~1 card/sec, packed within the 50px packet width and
        // includes PEASHOOTER; speedMultiplier stays 1 and cards remain free.
        Assert.True(c.Enabled); Assert.True(c.Free); Assert.Equal(10, c.SlotCapacity); Assert.Equal(100, c.StartCountdownTicks);
        Assert.Equal(1.0, c.SpeedMultiplier); Assert.Equal(225, c.EntryOffsetX); Assert.Equal(25, c.SpacingPx); Assert.Equal(4, c.SlideTicksPerPixel);
        Assert.Empty(c.InitialCards);
        Assert.Equal(new[] { "LILY_PAD", "PEASHOOTER", "SEA_SHROOM", "MAGNET_SHROOM", "BLOVER", "CACTUS", "STARFRUIT", "SPLIT_PEA", "PUMPKIN" }, c.Pool.Select(p => p.CardId).ToArray());
        Assert.Equal(new[] { 25, 20, 10, 5, 5, 15, 25, 5, 10 }, c.Pool.Select(p => p.Weight).ToArray());
        Assert.All(c.Pool.Skip(1), p => Assert.Null(p.CountWeightRamp));
        Assert.Equal(0, c.Pool[0].CountWeightRamp!.MinCount); Assert.Equal(18, c.Pool[0].CountWeightRamp.MaxCount); Assert.Equal(1, c.Pool[0].CountWeightRamp.EndWeight);
        Assert.Equal(3, c.CrowdWeightRule!.MinCountFor5); Assert.Equal(4, c.CrowdWeightRule.MinCountFor1); Assert.True(c.LastCardHalfWeight);
        Assert.Equal(new[] { (4, 100), (6, 100), (8, 100), (10, 100) }, c.SpawnIntervalTicks.ByOnBeltCount.Select(r => (r.Max, r.Ticks)).ToArray());
        Assert.Equal(25, ConveyorWeightRules.Ramp(25, 0, 18, 1, 0)); Assert.Equal(1, ConveyorWeightRules.Ramp(25, 0, 18, 1, 18)); Assert.Equal(13, ConveyorWeightRules.Ramp(25, 0, 18, 1, 9));
        Assert.Equal(25, ConveyorWeightRules.Ramp(25, 0, 18, 1, -3)); Assert.Equal(1, ConveyorWeightRules.Ramp(25, 0, 18, 1, 99));
    }

    [Fact]
    public void StormyRules_InitIntroMilestonesAndStartLevel()
    {
        var state = StormyNightState.Normal; var counter = 0;
        StormyNightRules.Initialize(ref state, ref counter);
        Assert.Equal(StormyNightState.Flash2, state); Assert.Equal(100, counter);
        Assert.False(StormyNightRules.TryCutsceneFlashReset(5990, 0, ref state, ref counter));
        // 4-10 always has Dave 1101 -> mCrazyDaveTime=2500; unshifted 3500/6000 must NOT fire.
        Assert.False(StormyNightRules.TryCutsceneFlashReset(3500, 2500, ref state, ref counter));
        Assert.False(StormyNightRules.TryCutsceneFlashReset(6000, 2500, ref state, ref counter));
        Assert.True(StormyNightRules.TryCutsceneFlashReset(5000, 2500, ref state, ref counter));
        Assert.Equal(StormyNightState.Flash2, state); Assert.Equal(310, counter);
        Assert.True(StormyNightRules.TryCutsceneFlashReset(8500, 2500, ref state, ref counter));
        Assert.Equal(StormyNightState.Flash2, state); Assert.Equal(310, counter);
        StormyNightRules.StartLevel(ref state, ref counter);
        Assert.Equal(StormyNightState.Flash1, state); Assert.Equal(400, counter);
        Assert.False(StormyNightRules.CanSpawnYetis(false, 40)); Assert.False(StormyNightRules.CanSpawnYetis(true, 39));
        Assert.True(StormyNightRules.CanSpawnYetis(true, 40));
    }

    [Fact]
    public void StormyRules_PlayingNoYeti_RngOrderAndRanges_YetiBranch_ZombiesWon_NonPlaying()
    {
        // Playing, no Yeti: Rand(2) -> maxDur; RandRangeInt(300,maxDur); RandRangeInt(1,3).
        foreach (var (seed, initial) in new[] { (0x5A17u, StormyNightState.Flash3), (11u, StormyNightState.Flash2), (99u, StormyNightState.Normal) })
        {
            var rng = new Mt19937(seed); var control = new Mt19937(seed);
            var state = initial; var counter = 1;
            StormyNightRules.Step(ref state, ref counter, false, StormyNightScene.Playing, false, rng, out var thunder);
            var maxDur = control.NextBelow(2) != 0 ? 400 : 750;
            Assert.Equal(150 + 300 + control.NextBelow(maxDur - 300 + 1), counter);
            Assert.Equal((StormyNightState)(1 + control.NextBelow(3)), state);
            Assert.InRange(counter, 450, 900); Assert.False(thunder); Assert.Equal(control.StateHash(), rng.StateHash());
        }
        // With Yeti: only two draws (RandRangeInt(200,300), RandRangeInt(1,3)); counter 350..450.
        {
            var rng = new Mt19937(0x5A17u); var control = new Mt19937(0x5A17u);
            var state = StormyNightState.Flash3; var counter = 1;
            StormyNightRules.Step(ref state, ref counter, false, StormyNightScene.Playing, true, rng, out var thunder);
            Assert.Equal(150 + 200 + control.NextBelow(101), counter);
            Assert.Equal((StormyNightState)(1 + control.NextBelow(3)), state);
            Assert.InRange(counter, 350, 450); Assert.False(thunder); Assert.Equal(control.StateHash(), rng.StateHash());
        }
        // ZOMBIES_WON -> FLASH_3, 150 + RandRangeInt(-50,50) = 100..200: one inclusive draw.
        {
            var rng = new Mt19937(9u); var control = new Mt19937(9u); var state = StormyNightState.Flash1; var counter = 1;
            StormyNightRules.Step(ref state, ref counter, false, StormyNightScene.ZombiesWon, false, rng, out _);
            Assert.Equal(StormyNightState.Flash3, state); Assert.Equal(150 - 50 + control.NextBelow(101), counter);
            Assert.InRange(counter, 100, 200); Assert.Equal(control.StateHash(), rng.StateHash());
        }
        {
            var rng = new Mt19937(7u); var control = new Mt19937(7u); var state = StormyNightState.Flash1; var counter = 1;
            StormyNightRules.Step(ref state, ref counter, false, StormyNightScene.NonPlaying, false, rng, out _);
            Assert.Equal(StormyNightState.Normal, state); Assert.Equal(0, counter); Assert.Equal(control.StateHash(), rng.StateHash());
        }
    }

    [Fact]
    public void StormyRules_PauseSpecial150And1_ThunderThresholdsStrict()
    {
        var rng = new Mt19937(1u);
        var state = StormyNightState.Flash1; var counter = 1;
        for (var i = 0; i < 20; i++) StormyNightRules.Step(ref state, ref counter, true, StormyNightScene.Playing, false, rng, out var t);
        Assert.Equal(StormyNightState.Flash1, state); Assert.Equal(1, counter);
        Assert.Equal(new Mt19937(1u).StateHash(), rng.StateHash()); // paused early-return consumes no RNG
        state = StormyNightState.Flash1; counter = 150;
        StormyNightRules.Step(ref state, ref counter, true, StormyNightScene.Playing, false, rng, out var thunder);
        Assert.Equal(1, counter); Assert.Equal(StormyNightState.Flash1, state); Assert.False(thunder);
        Assert.Equal(new Mt19937(1u).StateHash(), rng.StateHash());
        // Paused ticks still decrement normally when not at the two special values.
        state = StormyNightState.Flash1; counter = 400;
        StormyNightRules.Step(ref state, ref counter, true, StormyNightScene.Playing, false, rng, out thunder);
        Assert.Equal(399, counter); Assert.False(thunder);
        // Paused crossing 301->300 still fires thunder (PlayFoley happens before the paused return path? no special hit).
        state = StormyNightState.Flash1; counter = 301;
        StormyNightRules.Step(ref state, ref counter, true, StormyNightScene.Playing, false, rng, out thunder);
        Assert.Equal(300, counter); Assert.True(thunder);
        // Unpaused 1->0 transitions and consumes RNG.
        var fresh = new Mt19937(5u); state = StormyNightState.Flash1; counter = 1;
        StormyNightRules.Step(ref state, ref counter, false, StormyNightScene.Playing, false, fresh, out thunder);
        Assert.InRange(counter, 450, 900); Assert.True(state is StormyNightState.Flash1 or StormyNightState.Flash2 or StormyNightState.Flash3); Assert.False(thunder);
        bool Thunder(StormyNightState s, int before) { var r = new Mt19937(42u); StormyNightRules.Step(ref s, ref before, false, StormyNightScene.Playing, false, r, out var th); return th; }
        Assert.True(Thunder(StormyNightState.Flash1, 301)); Assert.True(Thunder(StormyNightState.Flash2, 301)); Assert.False(Thunder(StormyNightState.Flash3, 301));
        Assert.True(Thunder(StormyNightState.Flash1, 151)); Assert.True(Thunder(StormyNightState.Flash3, 151)); Assert.False(Thunder(StormyNightState.Flash2, 151));
        Assert.False(Thunder(StormyNightState.Flash1, 300)); Assert.False(Thunder(StormyNightState.Flash1, 150));
    }

    [Fact]
    public void StormyRules_DrawStormNightDispatch_RainTiles_FlashNoiseAndCurve()
    {
        Assert.Equal(new StormFlashSample(true, 1, 255), StormyNightRules.FlashFor(StormyNightState.Flash1, 151));
        Assert.Equal(new StormFlashSample(true, 150, 92), StormyNightRules.FlashFor(StormyNightState.Flash1, 150));
        Assert.Equal(new StormFlashSample(true, 1, 92), StormyNightRules.FlashFor(StormyNightState.Flash1, 1));
        Assert.False(StormyNightRules.FlashFor(StormyNightState.Flash1, 300).IsFlash);
        Assert.False(StormyNightRules.FlashFor(StormyNightState.Flash1, 400).IsFlash);
        Assert.Equal(new StormFlashSample(true, 149, 255), StormyNightRules.FlashFor(StormyNightState.Flash2, 299));
        Assert.False(StormyNightRules.FlashFor(StormyNightState.Flash2, 300).IsFlash);
        Assert.Equal(new StormFlashSample(true, 149, 255), StormyNightRules.FlashFor(StormyNightState.Flash3, 149));
        Assert.False(StormyNightRules.FlashFor(StormyNightState.Flash3, 150).IsFlash);
        Assert.False(StormyNightRules.FlashFor(StormyNightState.Normal, 0).IsFlash);
        // DrawStormFlash: temp MTRand(mMainCounter/6); seed 0 -> 4357; Next(64) 31-bit modulated.
        Assert.Equal(new Mt19937(4357u).NextBelow(64), StormyNightRules.FlashNoise(0));
        Assert.Equal(StormyNightRules.FlashNoise(0), StormyNightRules.FlashNoise(5));
        Assert.Equal(new Mt19937(1u).NextBelow(64), StormyNightRules.FlashNoise(6));
        Assert.Equal(255, StormyNightRules.FlashWhiteAlpha(150, 255)); Assert.Equal(252, StormyNightRules.FlashWhiteAlpha(149, 255));
        Assert.Equal(3, StormyNightRules.FlashWhiteAlpha(76, 255)); Assert.Equal(0, StormyNightRules.FlashWhiteAlpha(75, 255)); Assert.Equal(0, StormyNightRules.FlashWhiteAlpha(50, 255));
        Assert.Equal(255, StormyNightRules.FlashDarkAlpha(0, 255, 32)); Assert.Equal(0, StormyNightRules.FlashDarkAlpha(150, 255, 32)); Assert.Equal(163, StormyNightRules.FlashDarkAlpha(150, 92, 32));
        Assert.Equal(0, StormyNightRules.FlashDarkAlpha(150, 255, 0)); Assert.Equal(255, StormyNightRules.FlashDarkAlpha(0, 255, 64));
        var colors = StormyNightRules.FlashColors(149, 255, 600);
        Assert.Equal(Math.Clamp(StormyNightRules.AnimateCurveInt(150, 0, 149, 0, 255) + StormyNightRules.FlashNoise(600) - 32, 0, 255), colors.DarkAlpha);
        Assert.Equal(252, colors.WhiteAlpha);
        // Rain: far 9x7 (100px, int offsets), near 9x7 (1.5x, INT PvzpAnimateCurve offsets — review F-06);
        // phases are mEffectCounter mod 100/20 & 161/33.
        Assert.Equal(0, StormyNightRules.RainFarOffsetX(0)); Assert.Equal(-50, StormyNightRules.RainFarOffsetX(50)); Assert.Equal(0, StormyNightRules.RainFarOffsetX(100));
        Assert.Equal(-100, StormyNightRules.RainFarOffsetY(0)); Assert.Equal(-5, StormyNightRules.RainFarOffsetY(19)); Assert.Equal(-100, StormyNightRules.RainFarOffsetY(20));
        Assert.Equal(0, StormyNightRules.RainNearOffsetX(161)); Assert.Equal(-1, StormyNightRules.RainNearOffsetX(1));
        Assert.Equal(-50, StormyNightRules.RainNearOffsetX(80)); Assert.Equal(-99, StormyNightRules.RainNearOffsetX(160));
        Assert.Equal(-100, StormyNightRules.RainNearOffsetY(33)); Assert.Equal(-97, StormyNightRules.RainNearOffsetY(1));
        Assert.Equal(-52, StormyNightRules.RainNearOffsetY(16)); Assert.Equal(-3, StormyNightRules.RainNearOffsetY(32));
        var tiles = StormyNightRules.EnumerateRainTiles(0, 0);
        Assert.Equal(126, tiles.Length);
        Assert.All(tiles.Take(63), t => Assert.Equal(1f, t.Scale)); Assert.All(tiles.Skip(63), t => Assert.Equal(1.5f, t.Scale));
        Assert.Equal(9 * 100, tiles[0].X); Assert.Equal(6 * 100, tiles[0].Y); // far hor9..1, ver7..1 first tile: farY(0)=-100
        Assert.Equal(100, tiles[62].X); Assert.Equal(0, tiles[62].Y); // far last hor1, ver1: -100+100=0
        Assert.Equal(0 * 100 * 1.5f, tiles[63].X); Assert.Equal(-100f * 1.5f, tiles[63].Y); // near hor0, ver0
        Assert.Equal(8 * 100 * 1.5f, tiles[125].X); Assert.Equal((6 * 100 - 100) * 1.5f, tiles[125].Y);
        var tiles1 = StormyNightRules.EnumerateRainTiles(1, 0);
        Assert.Equal(-1.5f, tiles1[63].X); Assert.Equal(-97f * 1.5f, tiles1[63].Y); // int(-1,-97) then *1.5
        Assert.Equal(-200, StormyNightRules.BoardOffsetX(220f)); Assert.Equal(0, StormyNightRules.BoardOffsetX(99f)); Assert.Equal(-100, StormyNightRules.BoardOffsetX(100f));
        var shifted = StormyNightRules.EnumerateRainTiles(0, -100); Assert.Equal(tiles[0].X - 100, shifted[0].X); Assert.Equal(tiles[63].X - 100, shifted[63].X);
        // Complete board mX = -StageCameraX (intro pan) + house-entry BoardShiftX (review F2):
        // t0 camera -220 -> board mX +220 -> boardOffset -200; pan end camera 380 -> mX -380 -> +300.
        Assert.Equal(220f, StormyNightRules.BoardMx(-220f, 0f)); Assert.Equal(-380f, StormyNightRules.BoardMx(380f, 0f));
        Assert.Equal(-200, StormyNightRules.BoardOffsetX(StormyNightRules.BoardMx(-220f, 0f)));
        Assert.Equal(300, StormyNightRules.BoardOffsetX(StormyNightRules.BoardMx(380f, 0f)));
        Assert.Equal(-200, StormyNightRules.BoardOffsetX(StormyNightRules.BoardMx(0f, 220f)));
        Assert.Equal(0, StormyNightRules.BoardOffsetX(StormyNightRules.BoardMx(0f, 0f)));
    }

    [Fact]
    public void StormyRules_UpdateRainRoll_13Draws_ExactOrder_SourceSplashOverwrite()
    {
        const uint seed = 20261224u;
        var rng = new Mt19937(seed);
        var control = new Mt19937(seed);
        float RF(float min, float max) => (float)(control.NextUInt31() / 2147483647.0 * (max - min)) + min;
        int RI(int min, int max) => control.NextBelow(max - min + 1) + min;
        var x1 = RF(40f, 740f); var y1 = RF(90f, 240f); var alpha1 = RI(100, 200); var scale1 = RF(0.7f, 1.2f);
        var x2 = RF(40f, 740f); var y2 = RF(290f, 410f); var alpha2 = RI(50, 150); var scale2 = RF(0.7f, 1.1f);
        var x3 = RF(40f, 740f); var y3 = RF(450f, 580f); var alpha3 = RI(100, 200); var scale3 = RF(0.7f, 1.2f);
        var nextCounter = RI(10, 20);
        var roll = StormyNightRules.RollRainSpawn(rng);
        Assert.Equal(3, roll.Reanims.Count);
        Assert.Equal(nextCounter, roll.NextCounter);
        Assert.Equal(control.StateHash(), rng.StateHash()); // exactly the same 13 consecutive draws
        Assert.False(roll.Reanims[0].IsCircle); Assert.Equal(x1, roll.Reanims[0].X, 3); Assert.Equal(y1, roll.Reanims[0].Y, 3);
        // PvZ-Portable UpdateRain 4841/4843 and 4848/4850 both write through the SAME first
        // aSplashReanim pointer: group1 ends as alpha3/scale3. Circle and third splash defaults.
        Assert.Equal(alpha3, roll.Reanims[0].ColorAlpha); Assert.Equal(scale3, roll.Reanims[0].Scale, 4);
        Assert.NotEqual(alpha2.ToString() + "/" + scale2.ToString("R"), roll.Reanims[0].ColorAlpha + "/" + roll.Reanims[0].Scale.ToString("R"));
        Assert.True(roll.Reanims[1].IsCircle); Assert.Equal(x2, roll.Reanims[1].X, 3); Assert.Equal(y2, roll.Reanims[1].Y, 3);
        Assert.Equal(255, roll.Reanims[1].ColorAlpha); Assert.Equal(1f, roll.Reanims[1].Scale); // circle untouched default
        Assert.False(roll.Reanims[2].IsCircle); Assert.Equal(x3, roll.Reanims[2].X, 3); Assert.Equal(y3, roll.Reanims[2].Y, 3);
        Assert.Equal(255, roll.Reanims[2].ColorAlpha); Assert.Equal(1f, roll.Reanims[2].Scale);
        Assert.InRange(roll.NextCounter, 10, 20);
        // Different seed: still 13 draws and independent values.
        var rng2 = new Mt19937(7u); var control2 = new Mt19937(7u); var roll2 = StormyNightRules.RollRainSpawn(rng2);
        for (var i = 0; i < 13; i++) control2.NextUInt31();
        Assert.Equal(control2.StateHash(), rng2.StateHash()); Assert.Equal(3, roll2.Reanims.Count); Assert.InRange(roll2.NextCounter, 10, 20);
    }

    [Fact]
    public void FoleyCueTable_MuteOnPause_Flags_RainAndKnownRows()
    {
        Assert.True(FoleyCueTable.TryGet("rain", out var rain));
        Assert.True(rain.MuteOnPause); Assert.True(rain.Loop); Assert.Equal(FoleyCueTable.Rain, rain.FoleyType);
        Assert.True(FoleyCueTable.TryGet("thunder", out var thunder));
        Assert.False(thunder.MuteOnPause); Assert.Equal(FoleyCueTable.Thunder, thunder.FoleyType);
        Assert.True(FoleyCueTable.IsMuteOnPauseType(FoleyCueTable.Rain));
        Assert.False(FoleyCueTable.IsMuteOnPauseType(FoleyCueTable.Thunder));
        Assert.True(FoleyCueTable.Get("jackinthebox").MuteOnPause);
        Assert.True(FoleyCueTable.Get("foley_digger").MuteOnPause);
        Assert.True(FoleyCueTable.Get("gravebusterchomp").MuteOnPause);
        Assert.True(FoleyCueTable.Get("dancer").MuteOnPause);
    }

    [Fact]
    public void StormyReplayHelper_30Waves_YetiOnlyAtIndex15_NotFinal_NotInMissing_PreviewIncludesYeti()
    {
        var data = Data; var def = Def(data); var plan = LevelInterpreter.Interpret(def, data);
        var schedule = WaveReplayRules.BuildFinishedAdventureStormySchedule(plan.Waves, data);
        Assert.Equal(30, schedule.WaveCount); Assert.Equal(3.0, schedule.Points!.PointMultiplier);
        Assert.Equal(new[] { 9, 19, 29 }, schedule.Points.FlagWaveIndices.ToArray());
        var yetiType = data.Zombies.Single(z => z.Id == "ZOMBIE_YETI").TypeIndex;
        Assert.Equal(19, yetiType); Assert.Equal(4, data.GetZombie(yetiType).Value);
        var yetiBudgets = schedule.Points.Budgets.Where(b => b.IntroZombieTypeIndex == yetiType || b.ForcedZombieTypeIndices.Contains(yetiType)).ToArray();
        Assert.Single(yetiBudgets); Assert.Equal(15, yetiBudgets[0].Index);
        Assert.Equal(7, yetiBudgets[0].BasePoints); Assert.Equal(21, yetiBudgets[0].PointsAfterMultiplier);
        Assert.Equal(new[] { yetiType }, yetiBudgets[0].ForcedZombieTypeIndices.ToArray());
        Assert.Equal(17, yetiBudgets[0].PointsAfterMissing); Assert.Equal(17, yetiBudgets[0].SpendBudget);
        Assert.Equal(-1, schedule.Points.Budgets[29].IntroZombieTypeIndex);
        Assert.DoesNotContain(yetiType, schedule.Points.Budgets[29].ForcedZombieTypeIndices);
        Assert.DoesNotContain(yetiType, schedule.Points.Budgets[29].MissingZombieTypeIndices);
        Assert.Equal(6, schedule.Points.Budgets[29].MissingZombieTypeIndices.Count);
        Assert.Equal(44, schedule.Points.Budgets[29].SpendBudget);
        var composed = WaveBudgetComposer.ComposeSchedule(schedule, data, new Mt19937(20261213u));
        Assert.Equal(30, composed.Count);
        Assert.Equal(1, composed[15].Count(t => t == yetiType));
        for (var i = 0; i < 30; i++) if (i != 15) Assert.DoesNotContain(yetiType, composed[i]);
        // Replay preview capacity18 includes Stormy's Yeti exception (CutScene 524-527) + pool Ducky.
        var preview = StreetPreviewInterpreter.Interpret(def.Intro!.StreetZombies!, schedule, data, 20261213u, composed, poolStage: true, isStormyNight: true);
        Assert.Equal(18, preview.Capacity);
        Assert.Contains(preview.Entries, e => e.ActorId == "Z_20" && e.Count >= 1);
        Assert.Contains(preview.ActorIds, id => id == "Z_20");
        Assert.Contains(preview.Entries, e => e.ActorId == "Z_11" && e.Count == 1);
        // First-time schedule stays 20 waves with no Yeti anywhere and no Yeti preview.
        var composedFirst = WaveBudgetComposer.ComposeSchedule(plan.Waves, data, new Mt19937(20261213u));
        Assert.Equal(20, composedFirst.Count); Assert.All(composedFirst, w => Assert.DoesNotContain(yetiType, w));
    }

    [Fact]
    public void PauseAudioRules_IntroPauseSkipsGamePauseAndMusicPauseOnlyForIntroException()
    {
        // Board::Pause 4687-4691: !thePause || mGameScene != SCENE_LEVEL_INTRO calls both pause funcs.
        Assert.False(PauseAudioRules.ShouldApplyPauseAudio(treePaused: true, introPauseBypass: true));
        Assert.False(PauseAudioRules.ShouldPauseMusic(treePaused: true, musicKeepsPlayingInTreePause: false, introPauseBypass: true));
        // Battle pause / general scene pause keeps F-05 behavior.
        Assert.True(PauseAudioRules.ShouldApplyPauseAudio(true, false));
        Assert.True(PauseAudioRules.ShouldPauseMusic(true, false, false));
        // Existing Almanac keep-music guard wins for music but Foley still follows tree pause.
        Assert.True(PauseAudioRules.ShouldApplyPauseAudio(true, false));
        Assert.False(PauseAudioRules.ShouldPauseMusic(true, musicKeepsPlayingInTreePause: true, introPauseBypass: false));
        // Unpaused tree is never paused regardless of bypass flag.
        Assert.False(PauseAudioRules.ShouldApplyPauseAudio(false, false));
        Assert.False(PauseAudioRules.ShouldPauseMusic(false, false, false));
        Assert.False(PauseAudioRules.ShouldApplyPauseAudio(false, true));
        Assert.False(PauseAudioRules.ShouldPauseMusic(false, true, true));
    }
}
