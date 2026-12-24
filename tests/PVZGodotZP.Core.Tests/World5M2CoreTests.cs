using System;
using System.Linq;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.Level;
using PVZGodotZP.Simulation;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>W5 M2 R93 facts: 5-2 v3 roof data, source chooser recommendation/warnings and
/// CrazyDave weights/auto-pick. Pure data/Core; real-window parity is the M2 probe.</summary>
public sealed class World5M2CoreTests
{
    [Fact]
    public void Level52_V3_Data_IsRoof20Waves_FullRoofIntro_NoDave_FourPotColumns_AndOnlyNewRoute()
    {
        var data = GameDataLoader.LoadEmbedded();
        var level = data.GetLevel(42); var d = level.Definition;
        Assert.Equal("5-2", level.Id); Assert.Equal(42, d.Index); Assert.Equal(5, d.Area); Assert.Equal(2, d.Sub); Assert.Equal("adventure", d.Type);
        Assert.Equal(3, d.SchemaVersion); Assert.True(d.Capabilities?.LevelScene == true);
        Assert.Null(LevelSceneRoute.GetUnsupportedReason(d, data)); Assert.True(LevelSceneRoute.IsImplemented("5-2", data));
        Assert.Equal("roof", d.Terrain.Kind); Assert.Equal(5, d.Terrain.Rows); Assert.Equal(new[] { 0, 1, 2, 3, 4 }, d.Terrain.PlayableRows.ToArray());
        Assert.Equal(50, d.StartingSun); Assert.True(d.CoinDropEnabled);
        // R94 DATA-F1: ordinary adventure5-2 still has the full roof intro; only2-5 has no street preview.
        Assert.NotNull(d.Intro); Assert.Equal(8380, d.Intro.DurationTicks);
        Assert.Equal(5, d.Intro.Camera.Keyframes.Count); Assert.Equal(0, d.Intro.Camera.Keyframes[0].Tick); Assert.Equal(-220f, d.Intro.Camera.Keyframes[0].X); Assert.Equal(6000, d.Intro.Camera.Keyframes[^1].Tick); Assert.Equal(0f, d.Intro.Camera.Keyframes[^1].X);
        Assert.Equal("PLAYERS_ROOF", d.Intro.HouseLabel!.TextKey); Assert.Equal(2900, d.Intro.HouseLabel.FadeOutTick);
        var street = d.Intro.StreetZombies!; Assert.Equal("Z_01", street.Type); Assert.Equal(new[] { "Z_01", "Z_02", "Z_05", "Z_03", "Z_21" }, street.Types.ToArray());
        Assert.Equal(5, street.GridColumns); Assert.Equal(5, street.GridRows); Assert.Equal(830f, street.OriginX); Assert.Equal(70f, street.OriginY); Assert.Equal(56f, street.StepX); Assert.Equal(90f, street.StepY); Assert.Equal(15f, street.JitterX); Assert.Equal(15f, street.JitterY); Assert.Equal(10, street.Capacity); Assert.True(street.RemoveWhenIntroEnds); Assert.False(street.AiEnabled);
        Assert.Equal("chooseyourseeds", d.Intro.Music.Track); Assert.True(d.Intro.Music.FromStart); Assert.Equal("hugewave.ogg", d.Intro.HugeWaveSound); Assert.Equal("siren.ogg", d.Intro.SirenSound);
        Assert.Null(d.Dave); // 5-2 has no Dave branch/variant; intro is still present (4-2 is the no-Dave template).
        Assert.NotNull(d.Lawn); Assert.Equal(550, d.Lawn.MowerEntryTicks); Assert.NotNull(d.ReadySetPlant); Assert.True(d.ReadySetPlant.Enabled); Assert.Equal(1830, d.ReadySetPlant.DurationTicks);
        Assert.Equal(1800, d.FirstCountdownReplay); Assert.True(d.FinishedAdventureReplaySchedule); Assert.False(data.GetLevel(41).Definition.FinishedAdventureReplaySchedule); Assert.Equal("grazetheroof", d.Music.Track); Assert.Equal(3.999637188208617d, d.Music.LoopOffsetSeconds, 9);
        Assert.Equal("background5.jpg", d.Presentation.Background); Assert.Equal(-220f, d.Presentation.BackgroundOffsetX); Assert.Equal(6, d.Presentation.SeedBankSlots);
        Assert.Equal("background5.jpg", d.Background.Texture); Assert.Equal(-220f, d.Background.OffsetX); Assert.Equal(0f, d.Background.OffsetY); Assert.Equal(0f, d.Background.CameraX);
        Assert.Equal("5-3", d.NextLevel); Assert.Equal("KERNEL_PULT", Assert.Single(d.Reward.Seeds));

        Assert.Equal("chooser", d.SeedBank.Mode); Assert.Equal(10, d.SeedBank.Capacity); Assert.Equal(6, d.SeedBank.Chooser!.Required);
        var pool = d.SeedBank.Chooser.Pool;
        var p51 = data.GetLevel(41).Definition.SeedBank.Chooser!.Pool;
        Assert.Equal(34, pool.Count); Assert.Equal(33, p51.Count); Assert.Equal(p51, pool.Take(33).ToArray()); Assert.Equal("FLOWER_POT", pool[^1]);
        Assert.Equal(pool.Count, pool.Distinct(StringComparer.OrdinalIgnoreCase).Count());
        Assert.Contains("CABBAGE_PULT", pool); Assert.Contains("FLOWER_POT", pool);
        Assert.DoesNotContain("KERNEL_PULT", pool); // reward after 5-2, not yet in the chooser
        Assert.Equal(new[] { "ZOMBIE", "CONEHEAD_ZOMBIE", "POLE_VAULTING_ZOMBIE", "BUCKETHEAD_ZOMBIE", "BUNGEE_ZOMBIE" }, d.AllowedZombies.ToArray());

        Assert.Equal(20, d.Waves.Count); Assert.Equal(1800, d.Waves.FirstCountdown); Assert.Equal("points", d.Waves.Mode);
        var pts = d.Waves.Points!; Assert.Equal(new[] { 9, 19 }, pts.FlagWaves.ToArray()); Assert.Equal(0, pts.FlagWaveEvery); Assert.Equal(1.0, pts.PointMultiplier); Assert.Equal("allowedZombies", pts.ZombiePool);
        Assert.Equal(20, pts.Budgets.Count);
        for (var i = 0; i < 20; i++)
        {
            var b = pts.Budgets[i]; Assert.Equal(i, b.Index); Assert.Equal(i is 9 or 19, b.IsFlag);
            Assert.True(string.IsNullOrEmpty(b.IntroZombie), $"5-2 wave {i} must have no intro");
        }
        // flags stay pure 4/7 normals + FLAG_ZOMBIE (no BUNGEE intro at non-flag indexes).
        Assert.Equal(new[] { "ZOMBIE", "ZOMBIE", "ZOMBIE", "ZOMBIE", "FLAG_ZOMBIE" }, pts.Budgets[9].ForcedZombies.ToArray());
        Assert.Equal(5, pts.Budgets[9].ForcedZombies.Count);
        Assert.Equal(8, pts.Budgets[19].ForcedZombies.Count); Assert.Equal("FLAG_ZOMBIE", pts.Budgets[19].ForcedZombies[^1]);
        Assert.Equal(5, pts.Budgets[9].PointsAfterMissing); Assert.Equal(-2, pts.Budgets[19].PointsAfterMissing);

        var placed = FlowerPotRules.PreplacedRoofCells(42, false, true); Assert.Equal(20, placed.Length);
        Assert.Equal(20, placed.Select(c => c.X * 10 + c.Y).Distinct().Count()); Assert.All(placed, c => Assert.InRange(c.X, 0, 3)); Assert.All(placed, c => Assert.InRange(c.Y, 0, 4));
        Assert.Equal(25, FlowerPotRules.PreplacedRoofCells(41).Length); Assert.Equal(20, FlowerPotRules.PreplacedRoofCells(42).Length); Assert.Equal(15, FlowerPotRules.PreplacedRoofCells(43).Length);

        // only 5-2 opened in W5 M2: 42 routed total; 5-1/4-10 intact; 5-3..5-9 legacy v2; 5-10 v3 metadata-only.
        Assert.Equal(42, data.Levels.Count(l => LevelSceneRoute.IsImplemented(l.Definition, data)));
        Assert.Equal("FLOWER_POT", Assert.Single(data.GetLevel(41).Definition.Reward.Seeds)); Assert.Equal("grazetheroof", data.GetLevel(41).Definition.Music.Track);
        Assert.True(LevelSceneRoute.IsImplemented("4-10", data)); Assert.True(LevelSceneRoute.IsImplemented("5-1", data));
        foreach (var idx in new[] { 43, 44, 45, 46, 47, 48, 49 }) { var p = data.GetLevel(idx).Definition; Assert.Equal(2, p.SchemaVersion); Assert.False(LevelSceneRoute.IsImplemented(p, data)); Assert.Contains("schemaVersion 2", LevelSceneRoute.GetUnsupportedReason(p, data)); }
        var final = data.GetLevel(50).Definition; Assert.Equal(3, final.SchemaVersion); Assert.False(final.Capabilities?.LevelScene == true); Assert.False(LevelSceneRoute.IsImplemented(final, data));
    }

    [Fact]
    public void SeedChooserAdvisor_RoofRecommendationsAndTooltipWarnings_MatchBoardSource()
    {
        var data = GameDataLoader.LoadEmbedded(); var d = data.GetLevel(42).Definition;
        Assert.Equal(SeedRecommendationFlags.None, SeedChooserAdvisor.NotRecommendedForLevel(d, "TORCHWOOD"));
        Assert.Equal(SeedRecommendationFlags.None, SeedChooserAdvisor.NotRecommendedForLevel(d, "FLOWER_POT"));
        Assert.Equal(SeedRecommendationFlags.Nocturnal, SeedChooserAdvisor.NotRecommendedForLevel(d, "PUFF_SHROOM"));
        Assert.Equal(SeedRecommendationFlags.Nocturnal, SeedChooserAdvisor.NotRecommendedForLevel(d, "SCAREDY_SHROOM"));
        Assert.Equal(SeedRecommendationFlags.NeedsGraves, SeedChooserAdvisor.NotRecommendedForLevel(d, "GRAVE_BUSTER"));
        Assert.Equal(SeedRecommendationFlags.NeedsFog, SeedChooserAdvisor.NotRecommendedForLevel(d, "PLANTERN"));
        Assert.Equal(SeedRecommendationFlags.OnRoof, SeedChooserAdvisor.NotRecommendedForLevel(d, "SPIKEWEED"));
        Assert.Equal(SeedRecommendationFlags.NeedsPool, SeedChooserAdvisor.NotRecommendedForLevel(d, "LILY_PAD"));
        Assert.Equal(SeedRecommendationFlags.NeedsPool, SeedChooserAdvisor.NotRecommendedForLevel(d, "TANGLE_KELP"));
        Assert.Equal(SeedRecommendationFlags.Nocturnal | SeedRecommendationFlags.NeedsPool, SeedChooserAdvisor.NotRecommendedForLevel(d, "SEA_SHROOM"));
        Assert.Equal(SeedRecommendationFlags.None, SeedChooserAdvisor.NotRecommendedForLevel(d, "PEASHOOTER"));
        // Roof warning tooltip priority + instant coffee only clears nocturnal.
        var sea = SeedChooserAdvisor.NotRecommendedForLevel(d, "SEA_SHROOM");
        Assert.Equal("NOCTURNAL_WARNING", SeedChooserAdvisor.TooltipWarningKey(sea, false));
        Assert.Equal("NOT_RECOMMENDED_FOR_LEVEL", SeedChooserAdvisor.TooltipWarningKey(SeedRecommendationFlags.OnRoof, false));
        Assert.Equal(string.Empty, SeedChooserAdvisor.TooltipWarningKey(SeedRecommendationFlags.None, false));
        Assert.Equal("CRAZY_DAVE_WANTS", SeedChooserAdvisor.TooltipWarningKey(sea, true));
        Assert.Equal(SeedRecommendationFlags.NeedsPool, SeedChooserAdvisor.NotRecommendedToPick(d, "SEA_SHROOM", new[] { "COFFEE_BEAN" })); // coffee clears only NOCTURNAL
        Assert.Equal(SeedRecommendationFlags.NeedsFog, SeedChooserAdvisor.NotRecommendedToPick(d, "PLANTERN", new[] { "COFFEE_BEAN" }));
        // Terrain stage flags: non-roof flower pot needs roof; night removes nocturnal flag and adds coffee AtNight.
        Assert.Equal(SeedRecommendationFlags.NeedsRoof, SeedChooserAdvisor.NotRecommendedForLevel(data.GetLevel(1).Definition, "FLOWER_POT"));
        Assert.Equal(SeedRecommendationFlags.None, SeedChooserAdvisor.NotRecommendedForLevel(data.GetLevel(11).Definition, "PUFF_SHROOM"));
        Assert.Equal(SeedRecommendationFlags.AtNight, SeedChooserAdvisor.NotRecommendedForLevel(data.GetLevel(11).Definition, "COFFEE_BEAN"));
        // 5-2 StartButton warning order: sun first, then roof if FLOWER_POT is available and not selected.
        Assert.Equal(SeedChooserStartWarning.Sun, SeedChooserAdvisor.CheckStartButton(d, new[] { "FLOWER_POT", "PEASHOOTER" }));
        Assert.Equal(SeedChooserStartWarning.Roof, SeedChooserAdvisor.CheckStartButton(d, new[] { "SUNFLOWER", "PEASHOOTER" }));
        Assert.Equal(SeedChooserStartWarning.None, SeedChooserAdvisor.CheckStartButton(d, new[] { "SUNFLOWER", "FLOWER_POT", "PEASHOOTER" }));
        Assert.Equal(SeedChooserStartWarning.None, SeedChooserAdvisor.CheckStartButton(data.GetLevel(41).Definition, new[] { "SUNFLOWER", "PEASHOOTER" })); // 5-1 pool has no FLOWER_POT seed / HasSeedType false
        Assert.Equal("SEED_CHOOSER_ROOF_WARNING", SeedChooserAdvisor.StartWarningTextKey(SeedChooserStartWarning.Roof));
        Assert.Equal("SEED_CHOOSER_SUN_WARNING", SeedChooserAdvisor.StartWarningTextKey(SeedChooserStartWarning.Sun));

        // R94 DATA-F3: NightSun/NightPuff/NightLily special wording is ONLY first-time mLevel==11 (2-1) /21 (3-1).
        var night21 = data.GetLevel(11).Definition; var night22 = data.GetLevel(12).Definition;
        Assert.True(SeedChooserAdvisor.StageIsNight(night21)); Assert.True(SeedChooserAdvisor.StageIsNight(night22));
        Assert.Equal(SeedChooserStartWarning.PuffShroom, SeedChooserAdvisor.CheckStartButton(night21, new[] { "SUNFLOWER" }, firstTimeAdventure: true));
        Assert.Equal(SeedChooserStartWarning.NightSun, SeedChooserAdvisor.CheckStartButton(night21, new[] { "PUFF_SHROOM" }, firstTimeAdventure: true));
        Assert.Equal(SeedChooserStartWarning.Sun, SeedChooserAdvisor.CheckStartButton(night21, new[] { "PUFF_SHROOM" }, firstTimeAdventure: false));
        Assert.Equal(SeedChooserStartWarning.Sun, SeedChooserAdvisor.CheckStartButton(night22, new[] { "PEASHOOTER" }, firstTimeAdventure: true));
        var pool31 = data.GetLevel(21).Definition; var pool32 = data.GetLevel(22).Definition;
        Assert.Equal(SeedChooserStartWarning.Lily, SeedChooserAdvisor.CheckStartButton(pool31, new[] { "SUNFLOWER" }, firstTimeAdventure: true));
        Assert.Equal(SeedChooserStartWarning.Pool, SeedChooserAdvisor.CheckStartButton(pool31, new[] { "SUNFLOWER" }, firstTimeAdventure: false));
        Assert.Equal(SeedChooserStartWarning.Pool, SeedChooserAdvisor.CheckStartButton(pool32, new[] { "SUNFLOWER" }, firstTimeAdventure: true));
        Assert.Equal("SEED_CHOOSER_NIGHT_SUN_WARNING", SeedChooserAdvisor.StartWarningTextKey(SeedChooserStartWarning.NightSun));
        Assert.Equal("SEED_CHOOSER_LILY_WARNING", SeedChooserAdvisor.StartWarningTextKey(SeedChooserStartWarning.Lily));

        // R94 DATA-F4: all eight CheckSeedUpgrade pairs, source order, only when chosen upgrade lacks its base.
        var pairs = new (string To, string From)[] { ("GATLING_PEA", "REPEATER"), ("WINTER_MELON", "MELON_PULT"), ("TWIN_SUNFLOWER", "SUNFLOWER"), ("SPIKEROCK", "SPIKEWEED"), ("COB_CANNON", "KERNEL_PULT"), ("GOLD_MAGNET", "MAGNET_SHROOM"), ("GLOOM_SHROOM", "FUME_SHROOM"), ("CATTAIL", "LILY_PAD") };
        foreach (var pair in pairs)
        {
            var upDecision = SeedChooserAdvisor.EvaluateStartButton(d, new[] { "SUN_SHROOM", "FLOWER_POT", pair.To });
            Assert.Equal(SeedChooserStartWarning.Upgrade, upDecision.Warning); Assert.Equal("SEED_CHOOSER_UPGRADE_WARNING", upDecision.MessageKey); Assert.Equal(pair.To, upDecision.UpgradeTo); Assert.Equal(pair.From, upDecision.UpgradeFrom);
            Assert.Equal(SeedChooserStartWarning.None, SeedChooserAdvisor.CheckStartButton(d, new[] { "SUN_SHROOM", "FLOWER_POT", pair.To, pair.From }));
        }
        Assert.Equal(("GATLING_PEA", "REPEATER"), SeedChooserAdvisor.FirstMissingUpgradeBase(new[] { "GATLING_PEA", "WINTER_MELON" }));
        Assert.Equal(("WINTER_MELON", "MELON_PULT"), SeedChooserAdvisor.FirstMissingUpgradeBase(new[] { "GATLING_PEA", "REPEATER", "WINTER_MELON" }));

        // FlyersAreComming scans the actual wave table; allowed-zombie presence alone is not enough.
        var roofOk = new[] { "SUNFLOWER", "FLOWER_POT" };
        Assert.Equal(SeedChooserStartWarning.Flyer, SeedChooserAdvisor.CheckStartButton(d, roofOk, true, new[] { "ZOMBIE", "ZOMBIE", "BALLOON_ZOMBIE" }));
        Assert.Equal(SeedChooserStartWarning.None, SeedChooserAdvisor.CheckStartButton(d, roofOk, true, new[] { "ZOMBIE", "CONEHEAD_ZOMBIE" }));
        foreach (var protector in new[] { "CATTAIL", "CACTUS", "BLOVER" })
        {
            var protectedPicks = roofOk.Append(protector);
            if (protector == "CATTAIL") protectedPicks = protectedPicks.Append("LILY_PAD"); // Cattail upgrade pair also checked
            Assert.Equal(SeedChooserStartWarning.None, SeedChooserAdvisor.CheckStartButton(d, protectedPicks, true, new[] { "BALLOON_ZOMBIE" }));
        }
        Assert.Equal(SeedChooserStartWarning.None, SeedChooserAdvisor.CheckStartButton(d, roofOk, true, new[] { "BALLOON_ZOMBIE" }, plantedSeedIds: new[] { "CACTUS" }));
        Assert.Equal(SeedChooserStartWarning.None, SeedChooserAdvisor.CheckStartButton(d, roofOk, true, new[] { "BALLOON_ZOMBIE" }, plantedSeedIds: new[] { "CATTAIL" }));
        // R95 R2-DATA-F2: planted BLOVER is NOT in FlyProtectionCurrentlyPlanted (only living CATTAIL/CACTUS); picked BLOVER still protects per source680.
        Assert.Equal(SeedChooserStartWarning.Flyer, SeedChooserAdvisor.CheckStartButton(d, roofOk, true, new[] { "BALLOON_ZOMBIE" }, plantedSeedIds: new[] { "BLOVER" }));
        Assert.Equal("SEED_CHOOSER_FLYER_WARNING", SeedChooserAdvisor.StartWarningTextKey(SeedChooserStartWarning.Flyer));
        Assert.Equal(SeedChooserStartWarning.SeeingStars, SeedChooserAdvisor.CheckStartButton(d, roofOk, true, gameMode: "seeing_stars"));
        Assert.Equal(SeedChooserStartWarning.ArtWallnut, SeedChooserAdvisor.CheckStartButton(d, roofOk, true, gameMode: "art_challenge_wallnut"));
        Assert.Equal(SeedChooserStartWarning.ArtSunflower, SeedChooserAdvisor.CheckStartButton(d, roofOk, true, gameMode: "art_challenge_sunflower"));
        Assert.Equal(SeedChooserStartWarning.None, SeedChooserAdvisor.CheckStartButton(d, new[] { "FLOWER_POT" }, true, gameMode: "last_stand"));

        // R95 R2-DATA-F1 ordered ALL-warning API: fresh roof no-sun/no-pot → SUN then ROOF (each YES continues).
        var noSunNoPot = new[] { "PEASHOOTER", "WALL_NUT", "CABBAGE_PULT", "SNOW_PEA", "CHERRY_BOMB", "SQUASH" };
        var freshAll = SeedChooserAdvisor.EvaluateStartButtonWarnings(d, noSunNoPot);
        Assert.Equal(new[] { SeedChooserStartWarning.Sun, SeedChooserStartWarning.Roof }, freshAll.Select(x => x.Warning).ToArray());
        Assert.Equal(new[] { "SEED_CHOOSER_SUN_WARNING", "SEED_CHOOSER_ROOF_WARNING" }, freshAll.Select(x => x.MessageKey).ToArray());
        Assert.Equal(SeedChooserStartWarning.Sun, SeedChooserAdvisor.EvaluateStartButton(d, noSunNoPot).Warning);
        var freshAllPlusFlyer = SeedChooserAdvisor.EvaluateStartButtonWarnings(d, noSunNoPot, true, new[] { "BALLOON_ZOMBIE" });
        Assert.Equal(new[] { SeedChooserStartWarning.Sun, SeedChooserStartWarning.Roof, SeedChooserStartWarning.Flyer }, freshAllPlusFlyer.Select(x => x.Warning).ToArray());
        Assert.Empty(SeedChooserAdvisor.EvaluateStartButtonWarnings(d, new[] { "SUNFLOWER", "FLOWER_POT", "PEASHOOTER" }));
        // Replay two missing upgrade bases: source pair order GATLING_PEA→REPEATER then WINTER_MELON→MELON_PULT (all returned, not only first).
        var multiUpgrade = SeedChooserAdvisor.EvaluateStartButtonWarnings(d, new[] { "SUN_SHROOM", "FLOWER_POT", "GATLING_PEA", "WINTER_MELON" });
        Assert.Equal(new[] { SeedChooserStartWarning.Upgrade, SeedChooserStartWarning.Upgrade }, multiUpgrade.Select(x => x.Warning).ToArray());
        Assert.Equal(("GATLING_PEA", "REPEATER"), (multiUpgrade[0].UpgradeTo, multiUpgrade[0].UpgradeFrom));
        Assert.Equal(("WINTER_MELON", "MELON_PULT"), (multiUpgrade[1].UpgradeTo, multiUpgrade[1].UpgradeFrom));
        Assert.Equal("SEED_CHOOSER_UPGRADE_WARNING", multiUpgrade[0].MessageKey);

        // R95 mechanism candidate: finished5-1 replay actual available tree has pool49 with FLOWER_POT although static pool is33.
        var p51 = data.GetLevel(41).Definition;
        var actual51Pool = data.Plants.Select(plant => plant.Id).ToList();
        var roofNoPot51 = new[] { "SUNFLOWER", "PEASHOOTER", "WALL_NUT", "SNOW_PEA", "CHERRY_BOMB", "SQUASH" };
        Assert.Equal(33, p51.SeedBank.Chooser!.Pool.Count); Assert.DoesNotContain("FLOWER_POT", p51.SeedBank.Chooser.Pool); Assert.Equal(49, actual51Pool.Count); Assert.Contains("FLOWER_POT", actual51Pool);
        Assert.Equal(SeedChooserStartWarning.None, SeedChooserAdvisor.CheckStartButton(p51, roofNoPot51, firstTimeAdventure: false)); // static legacy pool deliberately lacks POT
        var actualWarnings51 = SeedChooserAdvisor.EvaluateStartButtonWarnings(p51, roofNoPot51, firstTimeAdventure: false, availableSeedIds: actual51Pool);
        Assert.Equal(SeedChooserStartWarning.Roof, Assert.Single(actualWarnings51).Warning); Assert.Equal("SEED_CHOOSER_ROOF_WARNING", actualWarnings51[0].MessageKey);
        Assert.Empty(SeedChooserAdvisor.EvaluateStartButtonWarnings(p51, roofNoPot51.Append("FLOWER_POT"), firstTimeAdventure: false, availableSeedIds: actual51Pool));
    }

    [Fact]
    public void Level52_FinishedAdventureReplay_Is30Waves_SourceFormula_FlagsAndNoIntroducedZombie()
    {
        var data = GameDataLoader.LoadEmbedded(); var d = data.GetLevel(42).Definition;
        var firstPlan = LevelInterpreter.Interpret(d, data); var first = firstPlan.Waves;
        Assert.Equal(20, first.WaveCount); Assert.True(first.Points!.IntroducedZombieTypeIndex < 0);
        Assert.Equal(4, first.Points.Budgets[10 - 1].BasePoints); // wave index9 first-time: 9/3+1=4
        var replay = WaveReplayRules.BuildFinishedAdventureSchedule(first, data);
        Assert.Equal(30, replay.WaveCount); Assert.Equal(30, replay.Points!.Budgets.Count);
        Assert.Equal(Enumerable.Range(0, 30).Where(i => i is 9 or 19 or 29), replay.Points.FlagWaveIndices);
        Assert.Equal(Enumerable.Range(0, 30).Where(i => i is 9 or 19 or 29), replay.Flags.Select((flag, i) => (flag, i)).Where(t => t.flag).Select(t => t.i));
        Assert.All(replay.Points.Budgets, b => { Assert.Equal(b.Index * 2 / 5 + 1, b.BasePoints); Assert.Equal(-1, b.IntroZombieTypeIndex); Assert.Equal(1.0, b.PointMultiplier); });
        Assert.Equal(5, replay.Points.Budgets[10].BasePoints); // reviewer oracle: wave10 aWave*2/5+1 => 5
        Assert.Equal(8, replay.Points.Budgets[19].PlainNormals); // min(8, cap8)
        Assert.Equal(8, replay.Points.Budgets[29].PlainNormals);
        Assert.Equal(8, replay.Points.Budgets[29].ForcedZombieTypeIndices.Count(z => z == 0));
        Assert.Equal(9, replay.Points.Budgets[29].ForcedZombieTypeIndices.Count);
        Assert.All(replay.Points.Budgets[29].ForcedZombieTypeIndices, t => Assert.Contains(t, new[] { 0, 1 }));
        Assert.Equal(1800, replay.FirstCountdownTicks); Assert.Equal(1800, replay.FirstCountdownReplayTicks);
        // 5-1 boundary preserved: its introduced BUNGEE plan is not routed through the plain generator.
        var plan51 = LevelInterpreter.Interpret(data.GetLevel(41).Definition, data);
        Assert.True(plan51.Waves.Points!.IntroducedZombieTypeIndex >= 0);
        Assert.Throws<InvalidOperationException>(() => WaveReplayRules.BuildFinishedAdventureSchedule(plan51.Waves, data));
    }

    [Fact]
    public void SeedChooserAdvisor_CrazyDaveRoofWeights_ZeroTorchwood_AndSourceSeededThreeUniquePicks()
    {
        var data = GameDataLoader.LoadEmbedded(); var d = data.GetLevel(42).Definition;
        var weights = SeedChooserAdvisor.CrazyDaveSeedWeights(d, data);
        Assert.Equal(1, weights["PEASHOOTER"]); Assert.Equal(1, weights["SUNFLOWER"]); Assert.Equal(1, weights["CABBAGE_PULT"]); Assert.Equal(1, weights["FLOWER_POT"]);
        Assert.Equal(0, weights["TORCHWOOD"]); // roof override (source 250-253)
        Assert.Equal(0, weights["SPIKEWEED"]); // NOT_RECOMMENDED_ON_ROOF
        Assert.Equal(0, weights["PUFF_SHROOM"]); Assert.Equal(0, weights["GRAVE_BUSTER"]); Assert.Equal(0, weights["PLANTERN"]); Assert.Equal(0, weights["LILY_PAD"]);
        Assert.Equal(0, weights["UMBRELLA_LEAF"]); Assert.Equal(0, weights["BLOVER"]); // pool ends at FLOWER_POT in 5-2
        Assert.Equal(0, weights["IMITATER"]); Assert.Equal(0, weights["GATLING_PEA"]);
        Assert.Equal(18, weights.Values.Count(w => w == 1)); // eligible roof weights among the34-card pool

        // The override is roof-only: with the same pool on a day stage TORCHWOOD is weight1.
        var dayData = GameDataLoader.LoadEmbedded(); var day = dayData.GetLevel(42).Definition; day.Terrain.Kind = "day";
        var dayWeights = SeedChooserAdvisor.CrazyDaveSeedWeights(day, dayData); Assert.Equal(1, dayWeights["TORCHWOOD"]);
        // BUNGEE allowed re-enables UMBRELLA only if it is in HasSeedType/pool.
        var poolWithUmbrella = dayData.GetLevel(42).Definition; poolWithUmbrella.SeedBank.Chooser!.Pool.Add("UMBRELLA_LEAF");
        Assert.Equal(1, SeedChooserAdvisor.CrazyDaveSeedWeights(poolWithUmbrella, dayData)["UMBRELLA_LEAF"]);
        poolWithUmbrella.AllowedZombies.Remove("BUNGEE_ZOMBIE");
        Assert.Equal(0, SeedChooserAdvisor.CrazyDaveSeedWeights(poolWithUmbrella, dayData)["UMBRELLA_LEAF"]);

        foreach (var seed in new uint[] { 0u, 1u, 20261213u, 0xDEADBEEFu })
        {
            var picks = SeedChooserAdvisor.CrazyDavePickSeeds(d, data, seed);
            Assert.Equal(3, picks.Count); Assert.Equal(3, picks.Distinct(StringComparer.OrdinalIgnoreCase).Count());
            Assert.All(picks, id => Assert.Equal(1, weights[id])); Assert.DoesNotContain("TORCHWOOD", picks);
            Assert.Equal(picks, SeedChooserAdvisor.CrazyDavePickSeeds(d, data, seed));
        }
        // R94 MECH-03: MTRand::SRand(0)->4357. boardSeed4294967153 => LevelRandSeed0; 4214 =>4357 control.
        Assert.Equal(0u, GravePlacementRules.LevelRandSeed(4294967153u, 42, 0, 1));
        Assert.Equal(new[] { "PEASHOOTER", "THREEPEATER", "SQUASH" }, SeedChooserAdvisor.CrazyDavePickSeeds(d, data, 4294967153u, 0, 1));
        Assert.Equal(SeedChooserAdvisor.CrazyDavePickSeeds(d, data, 4294967153u, 0, 1), SeedChooserAdvisor.CrazyDavePickSeeds(d, data, 4214u, 0, 1));
        var many = Enumerable.Range(0, 200).SelectMany(s => SeedChooserAdvisor.CrazyDavePickSeeds(d, data, (uint)s)).ToList();
        Assert.DoesNotContain("TORCHWOOD", many); // roof picks never include Torchwood across 200 seeds
        var dayMany = Enumerable.Range(0, 200).SelectMany(s => SeedChooserAdvisor.CrazyDavePickSeeds(day, dayData, (uint)s)).ToList();
        Assert.Contains("TORCHWOOD", dayMany); // weight1 on the non-roof control can be selected
    }
}
