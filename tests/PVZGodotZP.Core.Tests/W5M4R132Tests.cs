using System;
using System.Collections.Generic;
using System.Linq;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>W5 M4 R132 focus:5-4 v3 Watering Can reward, P_36 Coffee Bean, magnet×Z22 ladder debt.</summary>
public class W5M4R132Tests
{
    private static ActorCatalog Catalog => ActorCatalog.LoadEmbedded();
    private static GameData Data => GameDataLoader.LoadEmbedded();

    private sealed class M4Host : NullActorHost, IActorHost
    {
        public M4Host(uint seed) : base(seed) { Terrain = TerrainKind.Roof; }
        public List<MagnetLadderItem> Ladders { get; } = new();
        public List<MagnetLadderItem> LadderRequests { get; } = new();
        public IReadOnlyList<MagnetLadderItem> MagnetLadders => Ladders;
        public void MagnetLadderRequest(ActorInstance plant, in MagnetLadderItem ladder) => LadderRequests.Add(ladder);
        public bool TryGetPlantTarget(ActorInstance actor, out ActorTarget target)
        {
            var plant = Plants.FirstOrDefault(p => p.IsAlive);
            target = plant is null ? default : new ActorTarget(plant.Handle, plant.ActorId, plant.X, plant.Y, plant.Row, plant.Health, plant.Definition, plant.CanBeEaten, plant.Sleeping);
            return plant is not null;
        }
    }

    private static ActorInstance Plant(M4Host host, string id, int col, int row, long handle)
    {
        var def = Catalog.Get(id);
        var a = ActorSimulation.Spawn(Catalog, def, handle, BoardGeometry.GridToPixelX(col), BoardGeometry.GridToPixelY(col, row, host.Terrain), row, col, true, host);
        host.Plants.Add(a);
        return a;
    }

    [Fact]
    public void Level54_V3_WateringCanReward_And5_6StillPending()
    {
        var l = Data.GetLevel(44).Definition;
        Assert.Equal("5-4", l.Id); Assert.Equal(3, l.SchemaVersion); Assert.Equal(44, l.Index);
        Assert.True(l.Capabilities.LevelScene); Assert.Equal("roof", l.Terrain.Kind); Assert.Equal(5, l.Terrain.Rows);
        Assert.Equal(30, l.Waves.Count); Assert.Equal(new[] { 9, 19, 29 }, l.Waves.Points!.FlagWaves.ToArray());
        Assert.Equal(new[] { "ZOMBIE", "CONEHEAD_ZOMBIE", "FOOTBALL_ZOMBIE", "POGO_ZOMBIE", "LADDER_ZOMBIE" }, l.AllowedZombies.ToArray());
        Assert.All(l.Waves.Points.Budgets, b => Assert.Null(b.IntroZombie));
        Assert.Equal(36, l.SeedBank.Chooser!.Pool.Count); Assert.Equal("COFFEE_BEAN", l.SeedBank.Chooser.Pool[^1]);
        Assert.Equal(1800, l.Waves.FirstCountdown); Assert.Equal("grazetheroof", l.Music.Track); Assert.Equal("5-5", l.NextLevel);
        var r = l.Reward!; Assert.Equal("watering_can", r.EffectiveKind); Assert.Empty(r.Seeds);
        Assert.Contains("WATERING_CAN", r.UnlockIds); Assert.Contains("WATERING_CAN", r.GetUnlockIds());
        Assert.Equal("FOUND_WATERING_CAN", r.EffectiveAwardTitleKey); Assert.Equal("WATERING_CAN", r.EffectiveAwardNameKey);
        Assert.Equal("WATERING_CAN_DESCRIPTION", r.EffectiveAwardDescriptionKey); Assert.Equal("WateringCan.png", r.EffectiveAwardArt);
        Assert.Equal("WateringCan.png", r.EffectiveDropTexture); Assert.Equal("award_pickup_arrow", r.EffectiveDropPickupEffect);
        var next = Data.GetLevel(45).Definition; Assert.Equal("5-5", next.Id); Assert.Equal(3, next.SchemaVersion); Assert.True(next.Capabilities?.LevelScene == true); Assert.Equal("5-6", next.NextLevel);
        var pending = Data.GetLevel(50).Definition; Assert.Equal("5-10", pending.Id); Assert.Equal(3, pending.SchemaVersion); Assert.NotEqual(true, pending.Capabilities?.LevelScene);
    }

    [Fact]
    public void CoffeeBean_Data_AndCountdown_WakesSleepingTarget_ThenSelfRemovesAfterCrumbleLoop()
    {
        var d = Catalog.Get("P_36");
        Assert.Equal(ActorImplementationStatus.Implemented, d.Status); Assert.Equal(300, d.Health); Assert.True(d.PlantFlying);
        Assert.NotNull(d.CoffeeBean); Assert.Equal(100, d.CoffeeBean!.CountdownTicks); Assert.Equal(69, d.CoffeeBean.CrumbleTicks);
        Assert.Equal(22f, d.CoffeeBean.CrumbleRateFps); Assert.Equal("anim_crumble", d.CoffeeBean.CrumbleAnimation);
        Assert.Contains(d.Components, c => c.Type == "health"); Assert.NotNull(d.Reanim); Assert.Equal("Coffeebean", d.Reanim!.Body);
        // Sleeping target must be a real nocturnal plant at the same roof cell.
        var host = new M4Host(0x13201u); var target = Plant(host, "P_09", 0, 0, 0x132A);
        Assert.True(target.Sleeping); Assert.Equal(0, target.WakeUpCounter);
        var coffee = Plant(host, "P_36", 0, 0, 0x132B); var comp = coffee.GetComponent<CoffeeBeanComponent>()!;
        Assert.Equal(100, coffee.StateTimer); Assert.Equal(0, coffee.State); Assert.Equal(69, comp.Spec.CrumbleTicks);
        // first 99 ticks only count down; target still asleep and untouched
        for (var i = 0; i < 99; i++) ActorSimulation.Step(coffee, host);
        Assert.Equal(1, coffee.StateTimer); Assert.Equal(0, coffee.State); Assert.True(target.Sleeping); Assert.Equal(0, target.WakeUpCounter);
        // tick 100 -> DoSpecial: target WakeUpCounter100, STATE_DOINGSPECIAL, FOLEY_COFFEE, crumble clock69
        ActorSimulation.Step(coffee, host);
        Assert.Equal(0, coffee.StateTimer); Assert.Equal(2, coffee.State); Assert.Equal(100, target.WakeUpCounter); Assert.Equal(69, comp.CrumbleTicksRemaining);
        Assert.Equal(1, host.Cues.Count(c => c == "coffee"));
        // Target generic UpdateAbilities countdown: wakeup at60, still asleep until0 then SetSleeping(false)
        for (var i = 0; i < 40; i++) ActorSimulation.Step(target, host);
        Assert.Equal(60, target.WakeUpCounter); Assert.True(target.Sleeping); Assert.Equal(1, host.Cues.Count(c => c == "wakeup"));
        for (var i = 0; i < 59; i++) ActorSimulation.Step(target, host);
        Assert.Equal(1, target.WakeUpCounter); Assert.True(target.Sleeping);
        ActorSimulation.Step(target, host); Assert.Equal(0, target.WakeUpCounter); Assert.False(target.Sleeping);
        // Coffee anim_crumble loop completion (69 ticks after DoSpecial) -> Die/removal; earlier 68 not removed
        for (var i = 0; i < 68; i++) ActorSimulation.Step(coffee, host);
        Assert.False(coffee.RemoveRequested); Assert.Equal(1, comp.CrumbleTicksRemaining);
        ActorSimulation.Step(coffee, host); Assert.True(coffee.RemoveRequested); Assert.Equal(0, comp.CrumbleTicksRemaining);
    }

    [Fact]
    public void Magnet_LadderShield_ClearsCarryingAndRollsOrdinarySpeedAndWalkVariant()
    {
        var host = new M4Host(0x13202u); var magnet = Plant(host, "P_32", 3, 2, 0x132C);
        magnet.Sleeping = false; // day roof: force ready magnet for the debt exercise
        var z22 = ActorSimulation.Spawn(Catalog, Catalog.Get("Z_22"), 0x132D, 330f, 0f, 2, 0, true, host); host.Zombies.Add(z22);
        Assert.True(z22.LadderCarrying); Assert.Equal(500, z22.ShieldHealth); Assert.Equal("anim_ladderwalk", z22.WalkAnimation);
        var clone = host.Rng.Clone(); var expSpeed = 0.23f + (float)clone.NextFloatRange(0.14f); var pick = clone.NextBelow(2);
        var alt = z22.Definition.Walk!.AlternativeAnimation; var expWalk = pick == 1 && !string.IsNullOrEmpty(alt) ? alt : z22.Definition.Walk.Animation;
        ActorSimulation.Step(magnet, host);
        Assert.Equal(0, z22.ShieldHealth); Assert.Equal(0, z22.ShieldType); Assert.False(z22.LadderCarrying); Assert.False(z22.LadderPlacing); Assert.Null(z22.WalkOverride);
        Assert.Equal(expSpeed, z22.Speed); Assert.InRange(z22.Speed, 0.23f, 0.37f); Assert.Equal(expWalk, z22.WalkAnimation); Assert.StartsWith("anim_walk", z22.WalkAnimation);
        Assert.Equal(0f, z22.WalkFrameCursor); Assert.Equal(0f, z22.WalkDeltaX); Assert.True(z22.WalkHardCutPending);
        var mag = magnet.GetComponent<MagnetShroomComponent>()!; Assert.Equal(MagnetShroomComponent.StateSucking, magnet.State); Assert.True(mag.Items[0].ItemType is >= MagnetItemType.Ladder1 and <= MagnetItemType.Ladder3);
    }

    [Fact]
    public void Magnet_PlacedLadder_HostHookStartsSucking_AndRequestsGridItemDie()
    {
        var host = new M4Host(0x13203u); var magnet = Plant(host, "P_32", 3, 1, 0x132E); magnet.Sleeping = false;
        var ladder = new MagnetLadderItem(1L * BoardGeometry.Columns + 2, 2, 1); host.Ladders.Add(ladder);
        ActorSimulation.Step(magnet, host);
        var comp = magnet.GetComponent<MagnetShroomComponent>()!;
        Assert.Equal(MagnetShroomComponent.StateSucking, magnet.State); Assert.Single(host.LadderRequests); Assert.Equal(ladder, host.LadderRequests[0]);
        Assert.Equal(MagnetItemType.LadderPlaced, comp.Items[0].ItemType); Assert.True(comp.Items[0].PosX > 0f);
    }
}
