using System.Collections.Generic;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>Round118 W5-M3: butter/IceTrap frozen walk and climb keep their source clocks frozen; thaw resumes once (presentation blend decrement is guarded per host tick).</summary>
public class W5M3R118Tests
{
    private sealed class Host : NullActorHost, IActorHost
    {
        private readonly HashSet<(int Column, int Row)> _ladders = new();
        public Host(uint seed) : base(seed) { Terrain = TerrainKind.Roof; }
        public bool HasLadderAt(int column, int row) => _ladders.Contains((column, row));
        public bool AddLadderAt(int column, int row) { _ladders.Add((column, row)); return true; }
        public new bool TryGetPlantTarget(ActorInstance actor, out ActorTarget target)
        {
            target = default;
            var found = PlantStackRules.FindPlantTarget(actor, ZombiePlantAttackType.Chew, Plants, this);
            if (found is null) return false;
            target = new ActorTarget(found.Handle, found.ActorId, found.X, found.Y, found.Row, found.Health,
                found.Definition, found.CanBeEaten, found.Sleeping);
            return true;
        }
    }

    private static (Host Host, ActorInstance Wall, ActorInstance Z) Spawn(uint seed)
    {
        var catalog = ActorCatalog.LoadEmbedded();
        var host = new Host(seed);
        var wall = ActorSimulation.Spawn(catalog, catalog.Get("P_04"), 0x118001, 200f, host.GetRowY(0), 0, 2, true, host);
        host.Plants.Add(wall);
        var z = ActorSimulation.Spawn(catalog, catalog.Get("Z_01"), 0x118002, 330f, host.GetRowY(0), 0, 0, true, host);
        host.Zombies.Add(z);
        z.GroanCounter = 1_000_000;
        return (host, wall, z);
    }

    private static void WalkToEating(Host host, ActorInstance z)
    {
        var guard = 0;
        while (!z.EatingActive && guard++ < 1600) { host.Advance(); ActorSimulation.Step(z, host); }
        Assert.True(z.EatingActive);
        for (var i = 0; i < 5; i++) { host.Advance(); ActorSimulation.Step(z, host); }
        Assert.True(z.EatingActive);
    }

    [Fact]
    public void ButterFrozenAfterStopEatingWalk_HoldsWalkClockX_399Ticks_ThawResumesGaitBlendAlreadyDrained()
    {
        var (host, wall, z) = Spawn(0xC1800001u);
        WalkToEating(host, z);
        _ = ActorSimulation.ApplyDamage(wall, 1_000_000, DamageKind.Normal, host); // whole cell empty (single plant in Core)
        host.Advance(); ActorSimulation.Step(z, host); // StopEating -> StartWalkAnim(20) trigger tick
        Assert.True(z.IsAlive);
        Assert.Equal(ActorPhase.Walking, z.Phase);
        Assert.False(z.EatingActive);
        Assert.False(z.WalkHardCutPending);
        var local0 = z.WalkLocalFrame; var x0 = z.X; var speed0 = z.Speed; var anim0 = z.WalkAnimation;
        Assert.True(local0 > 0.01f); // same-tick reanim advanced once; presentation blend already 19 at this point
        Assert.True(ActorSimulation.ApplyButter(z, host));
        Assert.Equal(400, z.ButteredCounter);
        Assert.True(z.Immobilized);
        for (var k = 1; k <= 399; k++)
        {
            host.Advance(); ActorSimulation.Step(z, host);
            Assert.Equal(400 - k, z.ButteredCounter);
            Assert.Equal(ActorPhase.Walking, z.Phase);
            Assert.Equal(local0, z.WalkLocalFrame); // walk clock frozen (rate0)
            Assert.Equal(x0, z.X, 4); // gait X frozen
            Assert.Equal(speed0, z.Speed);
            Assert.Equal(anim0, z.WalkAnimation);
            Assert.True(z.IsAlive);
        }
        host.Advance(); ActorSimulation.Step(z, host); // k400 thaw: butter hits0 at top, walking resumes this tick
        Assert.Equal(0, z.ButteredCounter);
        Assert.False(z.Immobilized);
        Assert.Equal(ActorPhase.Walking, z.Phase);
        Assert.True(z.X < x0); // gait resumes on thaw tick
        Assert.NotEqual(local0, z.WalkLocalFrame);
        Assert.True(z.IsAlive);
    }

    [Fact]
    public void ButterFrozenAfterEatingToLadderBeginClimb_HoldsClimbClockAltitudeX_399Ticks_ThawResumesAltitudeAndGait()
    {
        var (host, _, z) = Spawn(0xC1800002u);
        WalkToEating(host, z);
        Assert.True(host.AddLadderAt(2, 0));
        var guard = 0;
        while (!z.LadderClimbActive && guard++ < 16) { host.Advance(); ActorSimulation.Step(z, host); }
        Assert.True(z.LadderClimbActive);
        Assert.False(z.EatingActive);
        Assert.Equal(0f, z.Altitude); // BeginClimb transition tick; first StepClimb happens next non-frozen tick
        var local0 = z.WalkLocalFrame; var x0 = z.X; var speed0 = z.Speed; var anim0 = z.WalkAnimation;
        Assert.True(local0 > 0.01f); // R112 same-tick reanim once; presentation blend19
        Assert.True(ActorSimulation.ApplyButter(z, host));
        Assert.Equal(400, z.ButteredCounter);
        Assert.True(z.Immobilized);
        for (var k = 1; k <= 399; k++)
        {
            host.Advance(); ActorSimulation.Step(z, host);
            Assert.Equal(400 - k, z.ButteredCounter);
            Assert.True(z.LadderClimbActive);
            Assert.Equal(0f, z.Altitude); // StepClimb checks Immobilized at source before climbing
            Assert.Equal(local0, z.WalkLocalFrame);
            Assert.Equal(x0, z.X, 4);
            Assert.Equal(speed0, z.Speed);
            Assert.Equal(anim0, z.WalkAnimation);
            Assert.True(z.IsAlive);
        }
        host.Advance(); ActorSimulation.Step(z, host); // k400 thaw: StepClimb executes first at top (alt+.8, slow X-.5); Walker gait clock also resumes
        Assert.Equal(0, z.ButteredCounter);
        Assert.False(z.Immobilized);
        Assert.True(z.LadderClimbActive);
        Assert.Equal(0.8f, z.Altitude, 3);
        Assert.True(z.X < x0);
        Assert.NotEqual(local0, z.WalkLocalFrame);
        Assert.True(z.IsAlive);
    }
}
