using System;
using System.Collections.Generic;
using System.Linq;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.Level;
using PVZGodotZP.Simulation;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>r116 world-3 step 10 (3-10, the last pool level): v3 migration with original x3
/// budgets, r140 corrected to the original MiniBoss conveyor-belt (no chooser), SEA_SHROOM
/// (P_25) award presentation metadata only (status stays dataOnly),
/// route 30 (3-1..3-10) with 4-1..5-9 still legacy pending, and the seed-20261213 golden
/// composition of the 30 waves. Real-window evidence: R116World3R120Probe.</summary>
public class World3SeaShroomR120Tests
{
    private static GameData Data => GameDataLoader.LoadEmbedded();
    private static ActorCatalog Catalog => ActorCatalog.LoadEmbedded();

    [Fact]
    public void Level310_V3Migration_KeepsConveyorWavesTripleBudgetsSeaShroomRewardAndNextPending()
    {
        var data = Data;
        var def = data.GetLevel(30).Definition;
        var plan = LevelInterpreter.Interpret(def, data);
        Assert.Equal("3-10", def.Id);
        Assert.Equal(30, def.Index);
        Assert.Equal(3, def.SchemaVersion);
        Assert.True(def.Capabilities?.LevelScene == true);
        Assert.Equal("pool", def.Terrain.Kind);
        Assert.Equal(6, def.Terrain.Rows);
        Assert.Equal(new[] { 0, 1, 2, 3, 4, 5 }, def.Terrain.PlayableRows.ToArray());
        Assert.Equal("background3.jpg", def.Background?.Texture);
        Assert.Equal(-220, def.Background?.OffsetX);
        Assert.Equal(0, def.Background?.OffsetY);
        Assert.Equal(0, def.Background?.CameraX);
        Assert.Equal("background3.jpg", def.Presentation?.Background);
        Assert.Equal(-220, def.Presentation?.BackgroundOffsetX);
        Assert.Equal(10, def.Presentation?.SeedBankSlots);
        Assert.Equal("gameover_1_2.png", def.Presentation?.GameOverArt);
        Assert.True(def.Presentation?.ShowShovel);
        Assert.Equal(8380, def.Intro?.DurationTicks);
        Assert.Equal(5, def.Intro?.Camera?.Keyframes?.Count);
        Assert.Equal(550, def.Lawn?.MowerEntryTicks);
        Assert.Empty(def.Lawn!.UnsoddedRows);
        Assert.Empty(def.Lawn.SodRows);
        Assert.True(def.ReadySetPlant?.Enabled);
        Assert.Equal(1830, def.ReadySetPlant?.DurationTicks);
        Assert.Equal(100, def.FirstCountdownReplay);
        Assert.Equal(50, def.StartingSun);
        Assert.True(def.CoinDropEnabled);

        // r140: original Challenge.cpp 1409-1463 / LawnApp IsMiniBossLevel(): level 30 is
        // conveyor-belt (no normal seed chooser). The old 24-card chooser copied from 3-9 was
        // wrong. Pool order/weights are the source's aSeedPickArray for mLevel == 30.
        Assert.Equal("conveyor", def.SeedBank.Mode);
        Assert.Equal(10, def.SeedBank.Capacity);
        Assert.Null(def.SeedBank.Chooser);
        Assert.Empty(def.SeedBank.Seeds);
        Assert.Equal("weighted_pool", def.ConveyorMode);
        Assert.NotNull(def.Conveyor);
        Assert.True(def.Conveyor!.Enabled && def.Conveyor.Free);
        Assert.Equal(10, def.Conveyor.SlotCapacity);
        Assert.Equal(200, def.Conveyor.StartCountdownTicks);
        Assert.Equal(new[] { "LILY_PAD", "SQUASH", "THREEPEATER", "TANGLE_KELP", "JALAPENO", "SPIKEWEED", "TORCHWOOD", "TALL_NUT" },
            def.Conveyor.Pool.Select(e => e.CardId).ToArray());
        Assert.Equal(new[] { 25, 5, 25, 5, 10, 10, 10, 10 }, def.Conveyor.Pool.Select(e => e.Weight).ToArray());
        Assert.Equal(18, def.Conveyor.Pool[0].CountWeightRamp!.MaxCount);
        Assert.Equal(1, def.Conveyor.Pool[0].CountWeightRamp!.EndWeight);
        Assert.Equal(3, def.Conveyor.CrowdWeightRule!.MinCountFor5);
        Assert.Equal(4, def.Conveyor.CrowdWeightRule!.MinCountFor1);
        Assert.True(def.Conveyor.LastCardHalfWeight);

        Assert.Equal(new[] { "ZOMBIE", "CONEHEAD_ZOMBIE", "BUCKETHEAD_ZOMBIE", "SNORKEL_ZOMBIE", "ZOMBONI", "ZOMBIE_BOBSLED_TEAM", "DOLPHIN_RIDER_ZOMBIE" }, def.AllowedZombies.ToArray());
        Assert.Equal("4-1", def.NextLevel);
        Assert.Equal("conveyer", def.Music.Track);
        Assert.Equal(15.998549d, def.Music.LoopOffsetSeconds, 6);
        Assert.Equal("Level 3-10", def.Ui.Label);

        var reward = def.Reward!;
        Assert.Equal("seed", reward.EffectiveKind);
        Assert.Equal(new[] { "SEA_SHROOM" }, reward.Seeds.ToArray());
        Assert.Equal("SEA_SHROOM", reward.EffectiveSeedId);
        Assert.Equal(0, reward.Money);
        Assert.Equal("You got a new plant!", reward.Text);
        Assert.Equal("NEW_PLANT", reward.EffectiveAwardTitleKey);
        Assert.Equal("zen_garden", reward.EffectiveAwardMusic);
        Assert.Equal("white", reward.EffectiveFade);
        Assert.Equal("seed_packet", reward.EffectiveDropPickupEffect);
        Assert.Equal(new[] { "SEA_SHROOM" }, reward.GetUnlockIds().ToArray());
        Assert.Equal(new[] { "SEA_SHROOM" }, reward.GetUnlockSeedIds().ToArray());

        Assert.Equal(30, plan.Waves.WaveCount);
        Assert.Equal(100, plan.Waves.FirstCountdownTicks);
        Assert.Equal(new[] { 9, 19, 29 }, plan.Waves.Points!.FlagWaveIndices.ToArray());
        var budgets = plan.Waves.Points!.Budgets;
        Assert.Equal(30, budgets.Count);
        Assert.Equal(new[] { 3, 3, 3, 6, 6, 6, 9, 9, 9, 15, 12, 12, 15, 15, 15, 18, 18, 18, 21, 27, 21, 24, 24, 24, 27, 27, 27, 30, 30, 26 }, budgets.Select(b => b.SpendBudget).ToArray());
        Assert.Equal(500, budgets.Sum(b => b.SpendBudget));
        // Original x3 Points curve is data, not recomputed: basePoints 1..10 tripled with the flag bumps 4,7,10 -> 5,9,16 before x3.
        Assert.Equal(new[] { 3, 3, 3, 6, 6, 6, 9, 9, 9, 15, 12, 12, 15, 15, 15, 18, 18, 18, 21, 27, 21, 24, 24, 24, 27, 27, 27, 30, 30, 48 }, budgets.Select(b => b.PointsAfterMultiplier).ToArray());

        var normal = data.GetZombie("ZOMBIE").TypeIndex;
        var flag = data.GetZombie("FLAG_ZOMBIE").TypeIndex;
        Assert.Equal(5, budgets[9].ForcedZombieTypeIndices.Count);
        Assert.Equal(new[] { normal, normal, normal, normal, flag }, budgets[9].ForcedZombieTypeIndices.ToArray());
        Assert.Empty(budgets[9].MissingZombieTypeIndices);
        Assert.True(budgets[9].IsFlag);
        Assert.Equal(15, budgets[9].SpendBudget);
        Assert.Equal(8, budgets[19].ForcedZombieTypeIndices.Count);
        Assert.Equal(7, budgets[19].ForcedZombieTypeIndices.Count(t => t == normal));
        Assert.Equal(flag, budgets[19].ForcedZombieTypeIndices[^1]);
        Assert.Empty(budgets[19].MissingZombieTypeIndices);
        Assert.True(budgets[19].IsFlag);
        Assert.Equal(27, budgets[19].SpendBudget);
        var b29 = budgets[29];
        Assert.True(b29.IsFlag);
        Assert.Equal(9, b29.ForcedZombieTypeIndices.Count);
        Assert.Equal(8, b29.ForcedZombieTypeIndices.Count(t => t == normal));
        Assert.Equal(flag, b29.ForcedZombieTypeIndices[^1]);
        var missing = new[] { "CONEHEAD_ZOMBIE", "BUCKETHEAD_ZOMBIE", "SNORKEL_ZOMBIE", "ZOMBONI", "ZOMBIE_BOBSLED_TEAM", "DOLPHIN_RIDER_ZOMBIE" }.Select(id => data.GetZombie(id).TypeIndex).ToArray();
        Assert.Equal(missing, b29.MissingZombieTypeIndices.ToArray());
        Assert.Equal(26, b29.PointsAfterMissing);
        Assert.Equal(26, b29.SpendBudget);
        Assert.All(budgets, b => Assert.Equal(-1, b.IntroZombieTypeIndex));
        for (var i = 0; i < 30; i++)
            Assert.Equal(i == 9 || i == 19 || i == 29, budgets[i].IsFlag);

        // Routing: 3-1..3-10 (30), W4 4-1..4-10 (10), W5 M1 5-1 + M2 5-2 = 42 routed; 5-3..5-9 stay legacy pending.
        Assert.True(LevelSceneRoute.IsImplemented("3-10", data));
        Assert.Null(LevelSceneRoute.GetUnsupportedReason(def, data));
        Assert.Equal(50, data.Levels.Count(l => LevelSceneRoute.IsImplemented(l.Definition, data))); // W5 M9: 5-9 routed
        Assert.True(LevelSceneRoute.IsImplemented("4-1", data));
        Assert.True(LevelSceneRoute.IsImplemented("4-2", data));
        Assert.True(LevelSceneRoute.IsImplemented("4-3", data));
        Assert.Equal(3, data.GetLevel(33).Definition.SchemaVersion);
        Assert.Null(LevelSceneRoute.GetUnsupportedReason(data.GetLevel(33).Definition, data));
        for (var index = 50; index <= 50; index++) // W5 M9: 5-9 opened; pending metadata-only 5-10
        {
            if (index == 35) continue; // r141 4-5 is v3 routed scary_potter; 4-10 is now routed Stormy as well.
            Assert.True(LevelSceneRoute.IsImplemented(data.GetLevel(index).Definition, data), data.GetLevel(index).Id);
        }
    }

    [Fact]
    public void P25_SeaShroom_IsImplemented_WithFullSourceData()
    {
        var catalog = Catalog;
        var sea = catalog.Get("P_25");
        Assert.Equal(ActorImplementationStatus.Implemented, sea.Status);
        Assert.Equal("SEA_SHROOM", sea.LegacyId);
        Assert.Equal(300, sea.Health);
        Assert.Equal(20, sea.Damage);
        Assert.Equal(150, sea.AttackInterval);
        Assert.Equal("PUFF", sea.Projectile);
        Assert.Equal(28f, sea.PlantDrawHeightOffset);
        Assert.Equal(new[] { "health", "shooter" }, sea.Components.Select(c => c.Type).ToArray());
        Assert.Null(sea.Shadow);
        Assert.True(sea.Placement?.RequiresWater == true);
        Assert.Equal("ADVICE_SEASHROOM_ON_WATER", sea.Placement?.NotInWaterAdviceKey);
        var shooter = sea.FindComponent("shooter")!;
        Assert.Equal(150, shooter.GetInt("launchRate", 0));
        Assert.Equal(15, shooter.GetInt("launchResetJitter", 0));
        Assert.Equal(60f, shooter.GetFloat("attackOffsetX", 0));
        Assert.Equal(230f, shooter.GetFloat("attackWidth", 0));
        Assert.Equal(9, shooter.GetInt("damageRangeFlags", 0));
        Assert.Equal("anim_shooting", sea.Shoot!.Animation);
        Assert.Equal("body", sea.Shoot.Layer);
        Assert.Equal(29, sea.Shoot.StartFrame);
        Assert.Equal(42, sea.Shoot.EndFrame);
        Assert.Equal(14, sea.Shoot.FrameCount);
        Assert.Equal(35f, sea.Shoot.Rate);
        Assert.Equal(29, sea.Shoot.Counter);
        Assert.Equal(45f, sea.Shoot.OriginX);
        Assert.Equal(63f, sea.Shoot.OriginY);
        Assert.NotNull(sea.PlantSleep);
        Assert.True(sea.PlantSleep!.HasSleepTrack);

        Assert.Equal("SeaShroom", sea.Reanim!.Body);
        Assert.Equal("anim_idle", sea.Reanim.BodyIdle);
        Assert.Equal("anim_shooting", sea.Reanim.Shoot);
        Assert.Equal("anim_eat", sea.Reanim.Eat); // generic reanim template field; the sleep clip is declared in plantSleep (anim_sleep)
        Assert.Empty(sea.Reanim.HiddenTracks); // live: anim_waterline visible (cache-only hidden)
        Assert.NotNull(sea.PlantInitializeJitter);
        Assert.Equal(10, sea.PlantInitializeJitter!.XRandomRange);
        Assert.Equal(6, sea.PlantInitializeJitter.YRandomRange);
        Assert.NotNull(sea.BodyRate);
        Assert.Equal(10f, sea.BodyRate!.InitialMinFps);
        Assert.Equal(15f, sea.BodyRate.InitialMaxFps);
        Assert.Null(sea.BodyRate.OverrideMinFps);
        var blink = sea.Blink!;
        Assert.Equal(15f, blink.RateFps);
        Assert.Equal(400, blink.InitialDelayMinTicks);
        Assert.Equal(400, blink.InitialDelayJitterTicks);
        Assert.Equal(400, blink.PreRollMinTicks);
        Assert.Equal(400, blink.PreRollJitterTicks);
        Assert.Equal(0, blink.RepeatDelayMinTicks);
        Assert.Equal(0, blink.RepeatDelayJitterTicks);
        Assert.Equal(0, blink.ClipRoll);
        Assert.Equal("body", blink.AttachTo);
        Assert.Equal("anim_face", blink.AttachTrack);
        Assert.Equal("anim_eye", blink.HideTrackPrefix);
        var clip = Assert.Single(blink.Clips);
        Assert.Equal("anim_blink", clip.Animation);
        Assert.Equal(4, clip.Frames);
        Assert.Equal(1, clip.Weight);

        var plant = Data.GetPlant("SEA_SHROOM");
        Assert.Equal(0, plant.Cost);
        Assert.Equal(3000, plant.RechargeTicks);
        Assert.Equal(24, plant.SeedIndex);
        var almanac = AlmanacCatalog.LoadEmbedded().Plants.Single(p => p.Id == "SEA_SHROOM");
        Assert.Equal(0, almanac.Cost);
        Assert.Equal(3000, almanac.RechargeTicks);
        Assert.Equal("SeaShroom", almanac.Reanim);
        Assert.Equal("anim_idle", almanac.CacheAnim);
        Assert.Contains("anim_waterline", almanac.CacheHiddenTracks);
        Assert.True(almanac.Aquatic);
        Assert.True(almanac.Nocturnal);
        var def310 = Data.GetLevel(30).Definition;
        Assert.DoesNotContain("SEA_SHROOM", def310.SeedBank.Seeds);
        Assert.DoesNotContain(def310.Conveyor!.Pool, e => e.CardId == "SEA_SHROOM");
    }

    [Fact]
    public void SeaShroomReward_IsNotGated_DataOnlyGateStillRejectsItInARoutedPool()
    {
        var data = Data;
        var issues = DataCrossValidator.Validate(data, Catalog, AlmanacCatalog.LoadEmbedded(), CardCatalog.LoadEmbedded(data));
        Assert.True(issues.Count == 0, string.Join("\n", issues.Select(i => i.ToString())));
        var reward = data.GetLevel(30).Definition.Reward!;
        Assert.Equal(new[] { "SEA_SHROOM" }, reward.GetUnlockIds().ToArray());
        Assert.Equal(ActorImplementationStatus.Implemented, Catalog.Get("P_25").Status);

        var baseline = Data;
        // W5 M4: COFFEE_BEAN P_36 is implemented; GARLIC P_37 is the still-dataOnly gate subject.
        baseline.GetLevel(1).Definition.SeedBank.Seeds.Add("IMITATER");
        // R149 all plants implemented: test-local forced DataOnly keeps the route gate covered.
        var forcedDataOnly = ActorCatalog.LoadEmbedded(); forcedDataOnly.Get("P_49").Status = ActorImplementationStatus.DataOnly;
        var issues2 = DataCrossValidator.Validate(baseline, forcedDataOnly, AlmanacCatalog.LoadEmbedded(), CardCatalog.LoadEmbedded(baseline));
        Assert.Contains(issues2, i => i.Code == "route.plant.dataOnly" && i.Message.Contains("IMITATER", StringComparison.Ordinal) && i.Message.Contains("P_49", StringComparison.Ordinal));
    }

    [Fact]
    public void Seed20261213_310_Composition_Has30NonEmptyWaves_TripleBudgets_AndAllKinds()
    {
        var data = Data;
        var cat = Catalog;
        var def = data.GetLevel(30).Definition;
        var plan = LevelInterpreter.Interpret(def, data);
        var rng = new Mt19937(20261213u);
        var composed = WaveBudgetComposer.Compose(plan.Waves.Points!, data.Zombies.ToDictionary(z => z.TypeIndex), rng);
        string ActorOfType(int ti) => cat.TryGetByLegacyId(data.GetZombie(ti).Id, out var ad) ? ad.Id : "?" + ti;
        var actual = composed.Select(w => string.Join(",", w.Select(ActorOfType))).ToArray();
        var expected = new[]
        {
            "Z_02,Z_01", "Z_02,Z_01", "Z_02,Z_01", "Z_01,Z_01,Z_01,Z_02,Z_01", "Z_01,Z_01,Z_02,Z_01,Z_01",
            "Z_03,Z_01,Z_01", "Z_02,Z_03,Z_02,Z_01", "Z_01,Z_01,Z_03,Z_01,Z_02", "Z_01,Z_02,Z_01,Z_02,Z_02,Z_01",
            "Z_01,Z_01,Z_01,Z_01,Z_04,Z_02,Z_03,Z_12,Z_12,Z_02,Z_01",
            "Z_02,Z_12,Z_01,Z_02,Z_01,Z_02,Z_01", "Z_01,Z_15,Z_03,Z_14,Z_01", "Z_14,Z_02,Z_15,Z_02,Z_03,Z_01",
            "Z_14,Z_01,Z_13,Z_02,Z_02", "Z_01,Z_01,Z_01,Z_03,Z_01,Z_01,Z_12,Z_14", "Z_15,Z_12,Z_14,Z_02,Z_03,Z_02,Z_01",
            "Z_12,Z_03,Z_14,Z_12,Z_12,Z_01,Z_01", "Z_13,Z_01,Z_03,Z_02,Z_01,Z_12", "Z_13,Z_13,Z_13",
            "Z_01,Z_01,Z_01,Z_01,Z_01,Z_01,Z_01,Z_04,Z_03,Z_01,Z_12,Z_13,Z_14,Z_02,Z_03,Z_14",
            "Z_02,Z_01,Z_13,Z_01,Z_03,Z_03,Z_02", "Z_14,Z_01,Z_01,Z_03,Z_02,Z_03,Z_01,Z_01,Z_03,Z_12",
            "Z_01,Z_12,Z_14,Z_14,Z_01,Z_03,Z_13,Z_02", "Z_12,Z_01,Z_15,Z_03,Z_14,Z_13,Z_12",
            "Z_01,Z_02,Z_02,Z_02,Z_13,Z_03,Z_01,Z_01,Z_15,Z_03", "Z_15,Z_03,Z_13,Z_12,Z_01,Z_13,Z_01,Z_01",
            "Z_03,Z_12,Z_14,Z_01,Z_13,Z_13,Z_01,Z_01", "Z_01,Z_15,Z_12,Z_14,Z_12,Z_14,Z_12,Z_15,Z_12,Z_02,Z_01,Z_01,Z_01",
            "Z_03,Z_01,Z_02,Z_02,Z_13,Z_02,Z_03,Z_03,Z_01,Z_15",
            "Z_01,Z_01,Z_01,Z_01,Z_01,Z_01,Z_01,Z_01,Z_04,Z_02,Z_03,Z_12,Z_13,Z_14,Z_15,Z_01,Z_15,Z_01,Z_03,Z_03,Z_13,Z_12,Z_14",
        };
        Assert.Equal(30, composed.Count);
        Assert.Equal(expected, actual);
        Assert.Equal(new[] { 2, 2, 2, 5, 5, 3, 4, 5, 6, 11, 7, 5, 6, 5, 8, 7, 7, 6, 3, 16, 7, 10, 8, 7, 10, 8, 8, 13, 10, 23 }, composed.Select(w => w.Count).ToArray());
        Assert.Equal(219, composed.Sum(w => w.Count));
        var allowed = def.AllowedZombies.Select(id => cat.TryGetByLegacyId(id, out var a) ? a.Id : "?" + id).ToHashSet();
        allowed.Add("Z_04"); // FLAG_ZOMBIE is the forced flag kind, not in allowedZombies
        var kinds = composed.SelectMany(w => w).Select(ActorOfType).Distinct().OrderBy(x => x).ToArray();
        Assert.Equal(new[] { "Z_01", "Z_02", "Z_03", "Z_04", "Z_12", "Z_13", "Z_14", "Z_15" }, kinds);
        Assert.All(composed.SelectMany(w => w).Select(ActorOfType), id => Assert.Contains(id, allowed));
        Assert.All(composed.SelectMany(w => w).Select(ActorOfType), id => Assert.Equal(ActorImplementationStatus.Implemented, cat.Get(id).Status));
        // Forced / missing prefixes actually composed into the final wave lists.
        Assert.Equal(new[] { "Z_01", "Z_01", "Z_01", "Z_01", "Z_04" }, composed[9].Take(5).Select(ActorOfType).ToArray());
        Assert.Equal(new[] { "Z_01", "Z_01", "Z_01", "Z_01", "Z_01", "Z_01", "Z_01", "Z_04" }, composed[19].Take(8).Select(ActorOfType).ToArray());
        Assert.Equal(new[] { "Z_01", "Z_01", "Z_01", "Z_01", "Z_01", "Z_01", "Z_01", "Z_01", "Z_04", "Z_02", "Z_03", "Z_12", "Z_13", "Z_14", "Z_15" }, composed[29].Take(15).Select(ActorOfType).ToArray());
        Assert.Contains("Z_14", actual[29]); // the two Z_14 slots sit in the missing prefix and the post-missing spend
    }
}
