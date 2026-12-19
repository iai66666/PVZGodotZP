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

/// <summary>r116 world-3 step 5 (3-5): v3 data migration (spendBudget x4 kept verbatim), P_21
/// JALAPENO award-card metadata only (still dataOnly; no burn component), the FOOTBALL/Snorkel
/// pool combo data and the 20-wave budget composition. Real-window evidence: R116World3JalapenoProbe.</summary>
public class World3JalapenoR116Tests
{
    private static GameData Data => GameDataLoader.LoadEmbedded();
    private static ActorCatalog Catalog => ActorCatalog.LoadEmbedded();
    private static readonly string[] Pool35 =
    {
        "PEASHOOTER", "SUNFLOWER", "CHERRY_BOMB", "WALL_NUT", "POTATO_MINE", "SNOW_PEA", "CHOMPER", "REPEATER",
        "PUFF_SHROOM", "SUN_SHROOM", "FUME_SHROOM", "GRAVE_BUSTER", "HYPNO_SHROOM", "SCAREDY_SHROOM", "ICE_SHROOM",
        "DOOM_SHROOM", "LILY_PAD", "SQUASH", "THREEPEATER", "TANGLE_KELP",
    };

    [Fact]
    public void P21_Jalapeno_IsImplemented_WithRowWideBurnFuseData()
    {
        var p = Catalog.Get("P_21");
        Assert.Equal("JALAPENO", p.LegacyId);
        Assert.Equal(20, p.LegacyIndex);
        Assert.Equal(ActorImplementationStatus.Implemented, p.Status);
        Assert.NotNull(p.Reanim);
        Assert.Equal("Jalapeno", p.Reanim!.Body);
        Assert.Equal("anim_idle", p.Reanim.BodyIdle);
        Assert.Equal(1f, p.Reanim.ScaleX);
        Assert.Equal(1f, p.Reanim.ScaleY);
        Assert.Equal(0f, p.Reanim.OffsetX);
        Assert.Equal(0f, p.Reanim.OffsetY);
        Assert.Empty(p.Reanim.HiddenTracks);
        Assert.Empty(p.Reanim.VisibleTracks);
        Assert.NotNull(p.Shadow);
        Assert.Equal(-3f, p.Shadow!.OffsetX);
        Assert.Equal(51f, p.Shadow.OffsetY);
        Assert.Equal(1f, p.Shadow.ScaleX);
        Assert.Equal(1f, p.Shadow.ScaleY);
        Assert.Equal("plantshadow.png", p.Shadow.Texture);
        Assert.Equal("plantshadow2.png", p.Shadow.NightTexture);
        Assert.NotNull(p.BodyRate);
        Assert.Equal(10f, p.BodyRate!.InitialMinFps);
        Assert.Equal(15f, p.BodyRate.InitialMaxFps);
        Assert.Null(p.BodyRate.OverrideMinFps);
        Assert.Null(p.BodyRate.OverrideMaxFps);
        Assert.Equal(0f, p.BodyRate.FixedFps);
        var blink = p.Blink!;
        Assert.NotNull(blink);
        Assert.Equal(15f, blink.RateFps);
        Assert.Equal(400, blink.InitialDelayMinTicks);
        Assert.Equal(400, blink.InitialDelayJitterTicks);
        Assert.Equal(0, blink.ClipRoll);
        Assert.Equal("body", blink.AttachTo);
        Assert.Equal("anim_idle", blink.AttachTrack); // Jalapeno.json has no anim_face (source fallback)
        var clip = Assert.Single(blink.Clips);
        Assert.Equal("anim_blink", clip.Animation);
        Assert.Equal(5, clip.Frames);
        Assert.Equal(1, clip.Weight);
        // r116 3-6: JALAPENO is implemented with the rowWideBurn fuseExplosion contract:
        // PlantInitialize 100-tick fuse/anim_explode, Board::DoFwoosh 12 flames, BurnRow(127),
        // mIceTimer[row]=20, ShakeBoard(3,-4); no Powie and no full-screen flash.
        var fuse = p.FindComponent("fuseExplosion");
        Assert.NotNull(fuse);
        Assert.Equal(100, fuse!.GetInt("fuseTicks", 0));
        Assert.Equal(1800, fuse.GetInt("damage", 0));
        Assert.Equal(127, fuse.GetInt("damageRangeFlags", 0));
        Assert.True(fuse.GetBool("burn", false));
        Assert.True(fuse.GetBool("rowWideBurn", false));
        Assert.Equal(20, fuse.GetInt("iceTimerTicks", 0));
        Assert.Equal("anim_explode", fuse.GetString("fuseAnimation", ""));
        Assert.Equal("JalapenoFire", fuse.GetString("fwooshReanim", ""));
        Assert.Equal(12, fuse.GetInt("fwooshCount", 0));
        Assert.Equal(12, fuse.GetInt("shakeTicks", 0));
        Assert.False(p.HasComponent("shooter"));
        Assert.False(p.HasComponent("sunProducer"));
        // 3-5-level card layout: original SeedPacket::DrawSeedPacket has no JALAPENO case, so the
        // generic cached-plant layout applies and no actorCardArt override is required.
        var card = CardCatalog.LoadEmbedded(Data).Get("JALAPENO");
        Assert.Equal(CardArtKind.Actor, card.ArtKind);
        Assert.False(card.HasActorArtOverride);
        Assert.Equal("P_21", card.ActorId);
        Assert.Equal(20, card.SeedIndex);
        Assert.Equal(125, card.Cost);
        Assert.True(card.ShowPrice);
    }

    [Fact]
    public void Level35_V3Migration_KeepsOriginalChooserAllowedBudgetsFlagMissingAndJalapenoReward()
    {
        var data = Data;
        var def = data.GetLevel(25).Definition;
        Assert.Equal("3-5", def.Id);
        Assert.Equal(3, def.SchemaVersion);
        Assert.True(def.Capabilities?.LevelScene == true);
        Assert.Equal("pool", def.Terrain.Kind);
        Assert.Equal(6, def.Terrain.Rows);
        Assert.Equal(new[] { 0, 1, 2, 3, 4, 5 }, def.Terrain.PlayableRows.ToArray());
        Assert.Equal(50, def.StartingSun);
        Assert.True(def.CoinDropEnabled);
        Assert.Equal(1800, def.FirstCountdownReplay);
        Assert.Equal("chooser", def.SeedBank.Mode);
        Assert.Equal(10, def.SeedBank.Capacity);
        Assert.Equal(6, def.SeedBank.Chooser!.Required);
        Assert.Equal(Pool35, def.SeedBank.Chooser.Pool.ToArray());
        Assert.DoesNotContain("JALAPENO", def.SeedBank.Chooser.Pool);
        Assert.Equal(new[] { "ZOMBIE", "CONEHEAD_ZOMBIE", "FOOTBALL_ZOMBIE", "SNORKEL_ZOMBIE" },
            def.AllowedZombies.ToArray());
        Assert.Equal("background3.jpg", def.Background!.Texture);
        Assert.Equal(-220, def.Background.OffsetX);
        Assert.Equal(0, def.Background.OffsetY);
        Assert.Equal(0, def.Background.CameraX);
        Assert.Equal("background3.jpg", def.Presentation.Background);
        Assert.Equal(-220, def.Presentation.BackgroundOffsetX);
        Assert.Equal(6, def.Presentation.SeedBankSlots);
        Assert.True(def.Presentation.ShowShovel);
        Assert.Equal("gameover_1_2.png", def.Presentation.GameOverArt);
        Assert.Equal(8380, def.Intro!.DurationTicks);
        Assert.Equal(new[] { -220f, -220f, 380f, 380f, 0f }, def.Intro.Camera.Keyframes.Select(k => k.X).ToArray());
        Assert.Equal(new[] { "Z_01", "Z_02" }, def.Intro.StreetZombies!.Types.ToArray());
        Assert.All(def.Intro.StreetZombies.Types, id => Assert.Equal(ActorImplementationStatus.Implemented, Catalog.Get(id).Status));
        Assert.Equal(550, def.Lawn!.MowerEntryTicks);
        Assert.Empty(def.Lawn.SodRows);
        Assert.True(def.ReadySetPlant!.Enabled);
        Assert.Equal(1830, def.ReadySetPlant.DurationTicks);
        Assert.Equal("readysetplant.ogg", def.ReadySetPlant.Cue);
        Assert.Null(def.Graves);
        Assert.Null(def.CoinDropRule);
        Assert.Equal("3-6", def.NextLevel);
        Assert.NotNull(def.Reward);
        Assert.Equal(new[] { "JALAPENO" }, def.Reward!.Seeds.ToArray());
        Assert.Equal("JALAPENO", def.Reward.EffectiveSeedId);
        Assert.Equal(0, def.Reward.Money);
        Assert.Equal("You got a new plant!", def.Reward.Text);
        Assert.Equal(20, def.Waves.Count);
        Assert.Equal(1800, def.Waves.FirstCountdown);
        var points = def.Waves.Points!;
        Assert.Equal(20, points.Budgets.Count);
        Assert.Equal(4, points.PointMultiplier);
        Assert.Equal(new[] { 9, 19 }, points.FlagWaves.ToArray());
        Assert.Equal(0, points.FlagWaveEvery);
        Assert.Equal("allowedZombies", points.ZombiePool);
        Assert.Equal(new[] { 1, 1, 1, 2, 2, 2, 3, 3, 3, 4, 4, 4, 5, 5, 5, 6, 6, 6, 7, 7 },
            points.Budgets.Select(b => b.BasePoints).ToArray());
        Assert.Equal(new[] { 4, 4, 4, 8, 8, 8, 12, 12, 12, 20, 16, 16, 20, 20, 20, 24, 24, 24, 28, 24 },
            points.Budgets.Select(b => b.SpendBudget).ToArray());
        // All original intermediate tables stay verbatim (no recomputation / smoothing of x4).
        Assert.Equal(new[] { 0, 0, 0, 0, 0, 0, 0, 0, 0, 4, 0, 0, 0, 0, 0, 0, 0, 0, 0, 7 },
            points.Budgets.Select(b => b.PlainNormals).ToArray());
        Assert.Equal(new[] { 1, 1, 1, 2, 2, 2, 3, 3, 3, 5, 4, 4, 5, 5, 5, 6, 6, 6, 7, 9 },
            points.Budgets.Select(b => b.PointsAfterFlag).ToArray());
        Assert.Equal(new[] { 4, 4, 4, 8, 8, 8, 12, 12, 12, 20, 16, 16, 20, 20, 20, 24, 24, 24, 28, 36 },
            points.Budgets.Select(b => b.PointsAfterMultiplier).ToArray());
        Assert.Equal(new[] { 4, 4, 4, 8, 8, 8, 12, 12, 12, 20, 16, 16, 20, 20, 20, 24, 24, 24, 28, 24 },
            points.Budgets.Select(b => b.PointsAfterMissing).ToArray());
        for (var i = 0; i < points.Budgets.Count; i++)
        {
            var b = points.Budgets[i];
            Assert.Equal(i, b.Index);
            Assert.Equal(i == 9 || i == 19, b.IsFlag);
            Assert.Equal(4, b.PointMultiplier);
            Assert.Equal(b.SpendBudget, b.PointsAfterMissing);
            Assert.Null(b.IntroZombie);
            if (i != 9 && i != 19)
            {
                Assert.Empty(b.ForcedZombies);
                Assert.Empty(b.MissingZombies);
            }
        }
        // w9 (budget index 9): forced 4xZOMBIE + FLAG_ZOMBIE, spend 20 (x4 of base 4 + flag).
        Assert.True(points.Budgets[9].IsFlag);
        Assert.Equal(new[] { "ZOMBIE", "ZOMBIE", "ZOMBIE", "ZOMBIE", "FLAG_ZOMBIE" }, points.Budgets[9].ForcedZombies.ToArray());
        Assert.Empty(points.Budgets[9].MissingZombies);
        Assert.Equal(20, points.Budgets[9].SpendBudget);
        // w19 (budget index 19): forced 7xZOMBIE + FLAG_ZOMBIE + missing CONEHEAD/FOOTBALL/SNORKEL, spend 24.
        Assert.True(points.Budgets[19].IsFlag);
        Assert.Equal(new[] { "ZOMBIE", "ZOMBIE", "ZOMBIE", "ZOMBIE", "ZOMBIE", "ZOMBIE", "ZOMBIE", "FLAG_ZOMBIE" },
            points.Budgets[19].ForcedZombies.ToArray());
        Assert.Equal(new[] { "CONEHEAD_ZOMBIE", "FOOTBALL_ZOMBIE", "SNORKEL_ZOMBIE" }, points.Budgets[19].MissingZombies.ToArray());
        Assert.Equal(24, points.Budgets[19].SpendBudget);
        var plan = LevelInterpreter.Interpret(def, data);
        Assert.Equal(20, plan.ChooserPoolSeedIndices.Count);
        Assert.Equal(6, plan.ChooserRequired);
        Assert.Equal(20, plan.Waves.WaveCount);
        Assert.Equal(new[] { 9, 19 }, plan.Waves.Points!.FlagWaveIndices.ToArray());
        Assert.Equal(5, plan.Waves.Points.Budgets[9].ForcedZombieTypeIndices.Count);
        Assert.Empty(plan.Waves.Points.Budgets[9].MissingZombieTypeIndices);
        Assert.Equal(8, plan.Waves.Points.Budgets[19].ForcedZombieTypeIndices.Count);
        Assert.Equal(3, plan.Waves.Points.Budgets[19].MissingZombieTypeIndices.Count);
        Assert.True(LevelSceneRoute.IsImplemented("3-5", data));
        Assert.Null(LevelSceneRoute.GetUnsupportedReason(def, data));
        Assert.True(LevelSceneRoute.IsImplemented("3-6", data));
        Assert.True(LevelSceneRoute.IsImplemented("3-7", data));
        Assert.True(LevelSceneRoute.IsImplemented("3-8", data));
        Assert.Contains("schemaVersion 2", LevelSceneRoute.GetUnsupportedReason(data.GetLevel(29).Definition, data));
        for (var index = 29; index <= 30; index++)
            Assert.False(LevelSceneRoute.IsImplemented(data.GetLevel(index).Definition, data));
        Assert.Equal(28, data.Levels.Count(l => LevelSceneRoute.IsImplemented(l.Definition, data)));
    }

    [Fact]
    public void Routed35_CrossValidationIsClean_WhileTheRewardedJalapenoStaysDataOnlyAndUngated()
    {
        var data = Data;
        var actors = Catalog;
        var issues = DataCrossValidator.Validate(data, actors, AlmanacCatalog.LoadEmbedded(), CardCatalog.LoadEmbedded(data));
        Assert.True(issues.Count == 0, string.Join("\n", issues.Select(i => i.ToString())));
        Assert.DoesNotContain(issues, i => i.Code.StartsWith("route.", StringComparison.Ordinal));
        // Reward side is not part of the routed-level dataOnly gate (ValidateRoutedLevels walks
        // cards / chooser pool / conveyor / waves only): 3-5 routes with its P_21 dataOnly reward.
        var def = data.GetLevel(25).Definition;
        Assert.Equal("JALAPENO", Assert.Single(def.Reward!.Seeds));
        Assert.Equal(ActorImplementationStatus.Implemented, actors.Get("P_21").Status);
        // r116 3-8: P_23 TORCHWOOD is now implemented and joins the 3-8 chooser pool; P_24
        // TALL_NUT is still dataOnly (award-card metadata only, behaviour 3-9).
        Assert.Equal(ActorImplementationStatus.Implemented, actors.Get("P_22").Status);
        Assert.Equal(ActorImplementationStatus.Implemented, actors.Get("P_23").Status);
        Assert.Equal(ActorImplementationStatus.DataOnly, actors.Get("P_24").Status);
        Assert.Contains(data.Plants.Single(p => p.Id == "JALAPENO").SeedIndex, data.GetLevel(26).Definition.SeedBank.Chooser!.Pool.Select(id => data.GetPlant(id).SeedIndex));
        Assert.Contains(data.Plants.Single(p => p.Id == "SPIKEWEED").SeedIndex, data.GetLevel(27).Definition.SeedBank.Chooser!.Pool.Select(id => data.GetPlant(id).SeedIndex));
        // A dataOnly plant slipped into a routed chooser/card list is still rejected.
        var baseline = Data;
        baseline.GetLevel(1).Definition.SeedBank.Seeds.Add("TALL_NUT");
        var issues2 = DataCrossValidator.Validate(baseline, ActorCatalog.LoadEmbedded(), AlmanacCatalog.LoadEmbedded(), CardCatalog.LoadEmbedded(baseline));
        Assert.Contains(issues2, i => i.Code == "route.plant.dataOnly" && i.Message.Contains("TALL_NUT", StringComparison.Ordinal));
    }

    [Fact]
    public void WaveBudgets_Seed20261213_SpendEachBudgetExactly_AndHonorForcedAndMissing()
    {
        var data = Data;
        var def = data.GetLevel(25).Definition;
        var plan = LevelInterpreter.Interpret(def, data);
        var points = plan.Waves.Points!;
        var rng = new Mt19937(20261213u);
        var waves = WaveBudgetComposer.Compose(points, data.Zombies.ToDictionary(z => z.TypeIndex), rng);
        Assert.Equal(20, waves.Count);
        var allowed = points.AllowedZombieTypeIndices.ToHashSet();
        var zombieById = data.Zombies.ToDictionary(z => z.Id, z => z.TypeIndex);
        var allowedZombieIds = new[] { "ZOMBIE", "CONEHEAD_ZOMBIE", "FOOTBALL_ZOMBIE", "SNORKEL_ZOMBIE" };
        Assert.Equal(allowedZombieIds.Select(id => zombieById[id]).OrderBy(i => i).ToArray(), allowed.OrderBy(i => i).ToArray());
        for (var i = 0; i < 20; i++)
        {
            var b = points.Budgets[i];
            var w = waves[i];
            var forced = b.ForcedZombieTypeIndices;
            var missing = b.MissingZombieTypeIndices;
            Assert.Equal(forced, w.Take(forced.Count).ToArray());
            Assert.Equal(missing, w.Skip(forced.Count).Take(missing.Count).ToArray());
            var spent = 0;
            for (var k = forced.Count + missing.Count; k < w.Count; k++)
            {
                Assert.Contains(w[k], allowed);
                var z = data.GetZombie(w[k]);
                Assert.True(z.PickWeight > 0, $"wave {i}: picked weight-0 type {w[k]}");
                Assert.True(z.FirstAllowedWave <= i + 1, $"wave {i}: picked type {w[k]} before firstAllowedWave");
                spent += z.Value;
            }
            Assert.Equal(b.SpendBudget, spent);
            Assert.True(w.Count <= points.MaxZombiesPerWave);
            Assert.All(w, type => Assert.True(Catalog.TryGetByLegacyId(data.GetZombie(type).Id, out var zombieActor) && zombieActor.Status == ActorImplementationStatus.Implemented,
                $"wave {i}: type {data.GetZombie(type).Id} is not an implemented actor"));
        }
        // w9 / w19 (1-based 10 / 20): forced spawn really composed in front, missing really appended.
        var w9 = waves[9];
        Assert.Equal(4, w9.Take(5).Count(t => t == zombieById["ZOMBIE"]));
        Assert.Equal(zombieById["FLAG_ZOMBIE"], w9[4]);
        Assert.Equal(20, w9.Skip(5).Sum(t => data.GetZombie(t).Value));
        var w19 = waves[19];
        Assert.Equal(7, w19.Take(8).Count(t => t == zombieById["ZOMBIE"]));
        Assert.Equal(zombieById["FLAG_ZOMBIE"], w19[7]);
        Assert.Equal(new[] { zombieById["CONEHEAD_ZOMBIE"], zombieById["FOOTBALL_ZOMBIE"], zombieById["SNORKEL_ZOMBIE"] }, w19.Skip(8).Take(3).ToArray());
        Assert.Equal(24, w19.Skip(11).Sum(t => data.GetZombie(t).Value));
        // The x4 budgets really push FOOTBALL / Snorkel into the composed pool.
        var all = waves.SelectMany(w => w).ToList();
        Assert.Contains(zombieById["FOOTBALL_ZOMBIE"], all);
        Assert.Contains(zombieById["SNORKEL_ZOMBIE"], all);
        // Every Snorkel type index is only composed at budget index >= 9 (firstAllowedWave 10).
        for (var i = 0; i < 20; i++)
            Assert.True(!waves[i].Contains(zombieById["SNORKEL_ZOMBIE"]) || i >= 9, $"snorkel too early in wave {i}");
        // Every FOOTBALL type index only from budget index >= 4 (firstAllowedWave 5).
        for (var i = 0; i < 20; i++)
            Assert.True(!waves[i].Contains(zombieById["FOOTBALL_ZOMBIE"]) || i >= 4, $"football too early in wave {i}");
        // Exact fixed-seed 20261213 composition size per wave (matches the real-window probe log).
        Assert.Equal(new[] { 3, 2, 2, 6, 6, 5, 5, 5, 4, 15, 9, 10, 6, 11, 11, 12, 10, 9, 15, 16 }, waves.Select(w => w.Count).ToArray());
        Assert.Equal(8, waves[9].Count(t => t == zombieById["ZOMBIE"])); // 4 forced + 4 random spend picks
        Assert.Equal(15, waves[9].Count);
        Assert.Equal(16, waves[19].Count);
    }
}
