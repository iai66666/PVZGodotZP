using System;
using System.Linq;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.Level;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>W5 M2 R93 facts: 5-2 v3 roof data, source chooser recommendation/warnings and
/// CrazyDave weights/auto-pick. Pure data/Core; real-window parity is the M2 probe.</summary>
public sealed class World5M2CoreTests
{
    [Fact]
    public void Level52_V3_Data_IsRoof20Waves_NoIntro_FourPotColumns_AndOnlyNewRoute()
    {
        var data = GameDataLoader.LoadEmbedded();
        var level = data.GetLevel(42); var d = level.Definition;
        Assert.Equal("5-2", level.Id); Assert.Equal(42, d.Index); Assert.Equal(5, d.Area); Assert.Equal(2, d.Sub); Assert.Equal("adventure", d.Type);
        Assert.Equal(3, d.SchemaVersion); Assert.True(d.Capabilities?.LevelScene == true);
        Assert.Null(LevelSceneRoute.GetUnsupportedReason(d, data)); Assert.True(LevelSceneRoute.IsImplemented("5-2", data));
        Assert.Equal("roof", d.Terrain.Kind); Assert.Equal(5, d.Terrain.Rows); Assert.Equal(new[] { 0, 1, 2, 3, 4 }, d.Terrain.PlayableRows.ToArray());
        Assert.Equal(50, d.StartingSun); Assert.True(d.CoinDropEnabled);
        Assert.Null(d.Intro); Assert.True(d.Dave is null || d.Dave.Variants.Count == 0); Assert.NotNull(d.Lawn); Assert.Equal(550, d.Lawn.MowerEntryTicks); Assert.NotNull(d.ReadySetPlant); Assert.True(d.ReadySetPlant.Enabled); Assert.Equal(1830, d.ReadySetPlant.DurationTicks);
        Assert.Equal(1800, d.FirstCountdownReplay); Assert.Equal("grazetheroof", d.Music.Track); Assert.Equal(3.999637188208617d, d.Music.LoopOffsetSeconds, 9);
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
        var many = Enumerable.Range(0, 200).SelectMany(s => SeedChooserAdvisor.CrazyDavePickSeeds(d, data, (uint)s)).ToList();
        Assert.DoesNotContain("TORCHWOOD", many); // roof picks never include Torchwood across 200 seeds
        var dayMany = Enumerable.Range(0, 200).SelectMany(s => SeedChooserAdvisor.CrazyDavePickSeeds(day, dayData, (uint)s)).ToList();
        Assert.Contains("TORCHWOOD", dayMany); // weight1 on the non-roof control can be selected
    }
}
