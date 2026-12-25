using System;
using System.Linq;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.Level;
using PVZGodotZP.Simulation;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>W5 M5 R133 focus: 5-5 Bungee Blitz schema3 data, generic weighted conveyor, budgets, preview, GARLIC reward.</summary>
public class W5M5R133Tests
{
    private static GameData Data => GameDataLoader.LoadEmbedded();

    [Fact]
    public void Level55_V3_BungeeBlitzData_ConveyorRoofAndReward()
    {
        var data = Data; var l = data.GetLevel(45).Definition;
        Assert.Equal("5-5", l.Id); Assert.Equal(45, l.Index); Assert.Equal(3, l.SchemaVersion); Assert.True(l.Capabilities?.LevelScene == true);
        Assert.True(LevelSceneRoute.IsImplemented(l, data)); Assert.True(LevelSceneRoute.IsImplemented(data.GetLevel(46).Definition, data)); Assert.True(LevelSceneRoute.IsImplemented(data.GetLevel(47).Definition, data)); Assert.True(LevelSceneRoute.IsImplemented(data.GetLevel(48).Definition, data)); Assert.True(LevelSceneRoute.IsImplemented(data.GetLevel(49).Definition, data)); Assert.False(LevelSceneRoute.IsImplemented(data.GetLevel(50).Definition, data));
        Assert.Equal("roof", l.Terrain.Kind); Assert.Equal(15, FlowerPotRules.PreplacedRoofCells(l.Index, false, true).Length);
        Assert.Equal(new[] { "ZOMBIE", "CONEHEAD_ZOMBIE", "BUCKETHEAD_ZOMBIE", "LADDER_ZOMBIE" }, l.AllowedZombies.ToArray());
        Assert.Equal(20, l.Waves.Count); Assert.Equal(200, l.Waves.FirstCountdown); Assert.Equal(new[] { 9, 19 }, l.Waves.Points!.FlagWaves.ToArray());
        Assert.Equal(2.0, l.Waves.Points.PointMultiplier);
        Assert.All(l.Waves.Points.Budgets, b => Assert.True(string.IsNullOrEmpty(b.IntroZombie), $"wave {b.Index} has no forced intro"));
        Assert.True(l.BungeeBlitz is { Enabled: true }); Assert.Equal("BUNGEE_ZOMBIE", l.BungeeBlitz!.CarrierZombieId);
        Assert.Equal(5, l.BungeeBlitz.ForcedCarrierCount); Assert.Equal(3, l.BungeeBlitz.FinalSkyCount); Assert.Equal(5, l.BungeeBlitz.FinalSkyPoints); Assert.Equal(200, l.BungeeBlitz.FinalSkyDelayTicks);
        Assert.Equal("loonboon", l.Music.Track); Assert.Equal("5-6", l.NextLevel); Assert.Equal(new[] { "GARLIC" }, l.Reward!.Seeds.ToArray());
        Assert.Equal(3, data.GetLevel(46).Definition.SchemaVersion); Assert.Equal(3, data.GetLevel(49).Definition.SchemaVersion); Assert.NotEqual(true, data.GetLevel(50).Definition.Capabilities?.LevelScene);
        // Conveyor, not chooser: 10 slots, initial empty, counter200, free, speed1, generic intervals.
        Assert.Equal("conveyor", l.SeedBank.Mode); Assert.Equal(10, l.SeedBank.Capacity); Assert.Null(l.SeedBank.Chooser);
        Assert.Equal("weighted_pool", l.ConveyorMode); var c = l.Conveyor!; Assert.True(c.Enabled && c.Free);
        Assert.Equal(10, c.SlotCapacity); Assert.Empty(c.InitialCards); Assert.Equal(200, c.StartCountdownTicks); Assert.Equal(1.0, c.SpeedMultiplier);
        Assert.Equal(new[] { 400, 425, 500, 1000 }, c.SpawnIntervalTicks.ByOnBeltCount.Select(x => x.Ticks).ToArray());
        Assert.Equal(new[] { "FLOWER_POT", "CHOMPER", "PUMPKIN", "CHERRY_BOMB" }, c.Pool.Select(x => x.CardId).ToArray());
        Assert.Equal(new[] { 50, 25, 15, 10 }, c.Pool.Select(x => x.Weight).ToArray());
        Assert.Equal((0, 35, 1), (c.Pool[0].CountWeightRamp!.MinCount, c.Pool[0].CountWeightRamp.MaxCount, c.Pool[0].CountWeightRamp.EndWeight));
        Assert.All(c.Pool.Skip(1), x => Assert.Null(x.CountWeightRamp));
        Assert.True(c.LastCardHalfWeight); Assert.Equal((3, 4), (c.CrowdWeightRule!.MinCountFor5, c.CrowdWeightRule.MinCountFor1));
        var plan = LevelInterpreter.Interpret(l, data); Assert.Equal(CardSelectionMode.Conveyor, plan.CardSelection); Assert.Equal(0, plan.ChooserRequired); Assert.Equal("weighted_pool", plan.ConveyorMode);
        Assert.True(l.Dave is not null); Assert.Equal(2, l.Dave!.Variants.Count);
        Assert.Equal(("first-1301", 1301, true), (l.Dave.Variants[0].Id, l.Dave.Variants[0].StartKey, l.Dave.Variants[0].When!.FirstAdventure));
        Assert.Equal(("replay-1304", 1304, false), (l.Dave.Variants[1].Id, l.Dave.Variants[1].StartKey, l.Dave.Variants[1].When!.FirstAdventure));
    }

    [Fact]
    public void Budgets_Flag9_OnlyFiveBungee_Flag19_FiveBungeePlusNormalFlagWave_NonFlagsDoublePoints()
    {
        var data = Data; var l = data.GetLevel(45).Definition; var b = l.Waves.Points!.Budgets; var plan = LevelInterpreter.Interpret(l, data);
        foreach (var budget in b.Where(x => !x.IsFlag))
        {
            var expected = 2 * (budget.Index / 3 + 1);
            Assert.Equal(expected, budget.SpendBudget); Assert.Equal(0, budget.PlainNormals);
            Assert.Equal(expected, budget.PointsAfterMultiplier);
        }
        var b9 = b.Single(x => x.Index == 9);
        Assert.True(b9.IsFlag); Assert.Equal(0, b9.SpendBudget); Assert.Equal(0, b9.PlainNormals); Assert.Empty(b9.MissingZombies);
        Assert.Equal(Enumerable.Repeat("BUNGEE_ZOMBIE", 5).ToArray(), b9.ForcedZombies.ToArray());
        var b19 = b.Single(x => x.Index == 19);
        Assert.True(b19.IsFlag); Assert.Equal(7, b19.PlainNormals); Assert.True(b19.SpendBudget > 0); Assert.True(b19.MissingZombies.Count > 0);
        Assert.Equal(13, b19.ForcedZombies.Count); Assert.Equal(5, b19.ForcedZombies.Count(z => z == "BUNGEE_ZOMBIE"));
        Assert.Contains("FLAG_ZOMBIE", b19.ForcedZombies); Assert.Equal(7, b19.ForcedZombies.Count(z => z == "ZOMBIE"));
        var composed = WaveBudgetComposer.ComposeSchedule(plan.Waves, data, new Mt19937(20261213u));
        var bungee = data.Zombies.Single(z => z.Id == "BUNGEE_ZOMBIE").TypeIndex;
        Assert.Equal(5, composed[9].Count); Assert.All(composed[9], t => Assert.Equal(bungee, t));
        Assert.True(composed[19].Count > 5); Assert.All(composed[19].Take(5), t => Assert.Equal(bungee, t));
        Assert.Contains(composed[19].Skip(5), t => t != bungee);
        Assert.Contains(b19.ForcedZombies, z => z == "ZOMBIE");
    }

    [Fact]
    public void StreetPreview_BungeeBlitz_AddsTwoExtraBungeeAfterEachBungeePreview_TotalTriple()
    {
        var data = Data; var l = data.GetLevel(45).Definition; var plan = LevelInterpreter.Interpret(l, data);
        var rid = l.Dave?.Variants[0].Id ?? "x"; _ = rid;
        var composed = WaveBudgetComposer.ComposeSchedule(plan.Waves, data, new Mt19937(20261213u));
        var street = l.Intro!.StreetZombies!;
        var normal = StreetPreviewInterpreter.Interpret(street, plan.Waves, data, 20261213u, composed, false, false, false);
        var blitz = StreetPreviewInterpreter.Interpret(street, plan.Waves, data, 20261213u, composed, false, false, true);
        var normalB = normal.ActorIds.Count(id => id == "Z_21"); var blitzB = blitz.ActorIds.Count(id => id == "Z_21");
        Assert.True(normalB > 0); Assert.Equal(normalB * 3, blitzB); Assert.Equal(normal.Count + normalB * 2, blitz.Count);
        Assert.Equal(blitz.Count, blitz.ActorIds.Count); Assert.Equal(normal.Count, normal.ActorIds.Count);
    }
}
