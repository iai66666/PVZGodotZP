using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>Round113 W5-M3: ordinary/carrying StopEating same-tick UpdateReanim; headless Walking never acquires targets.</summary>
public class W5M3R113Tests
{
    private sealed class Host : NullActorHost, IActorHost
    {
        public Host(uint seed) : base(seed) { Terrain = TerrainKind.Roof; }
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

    private static (Host Host, ActorInstance Plant, ActorInstance Zombie) Setup(uint seed, string plantId, string zombieId, float zombieX = 330f)
    {
        var catalog = ActorCatalog.LoadEmbedded();
        var host = new Host(seed);
        var plant = ActorSimulation.Spawn(catalog, catalog.Get(plantId), 0x113001, 200f, host.GetRowY(0), 0, 2, true, host);
        host.Plants.Add(plant);
        var z = ActorSimulation.Spawn(catalog, catalog.Get(zombieId), 0x113002, zombieX, host.GetRowY(0), 0, 0, true, host);
        host.Zombies.Add(z);
        z.GroanCounter = 1_000_000;
        return (host, plant, z);
    }

    private static int DrawsSince(Mt19937 before, Mt19937 live)
    {
        var clone = before;
        for (var n = 0; n <= 16; n++)
        {
            if (clone.StateHash() == live.StateHash()) return n;
            clone.NextUInt32();
        }
        return -1;
    }

    private static float PerTick(ActorInstance z)
    {
        var walk = z.ActiveWalk!;
        return z.WalkRateFps / 100f * ((walk.FrameCount - 1f) / walk.FrameCount);
    }

    [Fact]
    public void OrdinaryZ01_TargetDies_StopEating_SameTickReanimLocalPerTick_NoX_BlendClock()
    {
        var (host, plant, z) = Setup(0x6C310001u, "P_04", "Z_01");
        var guard = 0;
        while (!z.EatingActive && guard++ < 1600) { host.Advance(); ActorSimulation.Step(z, host); }
        Assert.True(z.EatingActive);
        for (var i = 0; i < 5; i++) { host.Advance(); ActorSimulation.Step(z, host); }
        _ = ActorSimulation.ApplyDamage(plant, 1_000_000, DamageKind.Normal, host); // target dies between ticks
        var rngBefore = host.Rng.Clone();
        var xBefore = z.X;
        host.Advance(); ActorSimulation.Step(z, host);
        Assert.Equal(2, DrawsSince(rngBefore, host.Rng)); // PickRandomSpeed + Rand(2)
        Assert.Equal(ActorPhase.Walking, z.Phase);
        Assert.False(z.EatingActive);
        Assert.False(z.WalkHardCutPending);
        var perTick = PerTick(z);
        Assert.True(perTick > 0.1f);
        Assert.Equal(perTick, z.WalkLocalFrame, 4); // R113 same-tick UpdateReanim, not 0
        Assert.Equal(xBefore, z.X, 4); // this tick still mIsEating=true: no UpdateZombieWalking X
        Assert.Equal(0f, z.WalkDeltaX);
        host.Advance(); ActorSimulation.Step(z, host);
        Assert.Equal(2f * perTick, z.WalkLocalFrame, 4); // next tick adds exactly one more update
        Assert.True(z.X < xBefore); // walking/gait resumes on the following tick
    }

    [Fact]
    public void CarryingZ22_TargetDies_StopEating_SameTickReanimLocalPerTick_NoX_OneDraw()
    {
        var (host, plant, z) = Setup(0x6C320001u, "P_02", "Z_22");
        var guard = 0;
        while (!z.EatingActive && guard++ < 1600) { host.Advance(); ActorSimulation.Step(z, host); }
        Assert.True(z.EatingActive);
        Assert.True(z.LadderCarrying);
        for (var i = 0; i < 5; i++) { host.Advance(); ActorSimulation.Step(z, host); }
        _ = ActorSimulation.ApplyDamage(plant, 1_000_000, DamageKind.Normal, host);
        var rngBefore = host.Rng.Clone();
        var xBefore = z.X;
        host.Advance(); ActorSimulation.Step(z, host);
        Assert.Equal(1, DrawsSince(rngBefore, host.Rng)); // carrying StopEating: PickRandomSpeed only, no Rand2
        Assert.Equal(ActorPhase.Walking, z.Phase);
        Assert.False(z.EatingActive);
        Assert.True(z.LadderCarrying);
        Assert.False(z.WalkHardCutPending);
        Assert.Equal("anim_ladderwalk", z.WalkAnimation);
        Assert.InRange(z.Speed, 0.79f, 0.81f);
        var perTick = PerTick(z);
        Assert.True(perTick > 0.2f);
        Assert.Equal(perTick, z.WalkLocalFrame, 4);
        Assert.Equal(xBefore, z.X, 4);
        Assert.Equal(0f, z.WalkDeltaX);
        host.Advance(); ActorSimulation.Step(z, host);
        Assert.Equal(2f * perTick, z.WalkLocalFrame, 4);
    }

    [Fact]
    public void HeadDroppedWalkingZ01_NeverAcquiresPlantOrAttacks_ContinuesGaitOnlyBleedDraws_WallUnchanged()
    {
        var (host, plant, z) = Setup(0x8D010001u, "P_04", "Z_01");
        // Walk normally until the plant is inside the CHEW range, stopping BEFORE the Step
        // that would run the walk frameEvent target acquisition.
        var pre = 0;
        while (!host.TryGetPlantTarget(z, out _) && pre++ < 1200) { host.Advance(); ActorSimulation.Step(z, host); }
        Assert.Equal(ActorPhase.Walking, z.Phase);
        Assert.True(host.TryGetPlantTarget(z, out _)); // inside CHEW range, acquisition would happen without the gate
        _ = ActorSimulation.ApplyDamage(z, 200, DamageKind.Normal, host); // 270→70, HeadDropped, still Walking
        Assert.True(z.HeadDropped);
        Assert.Equal(ActorPhase.Walking, z.Phase);
        Assert.False(z.EatingActive);
        var hp0 = plant.Health;
        var x0 = z.X;
        for (var i = 0; i < 30; i++)
        {
            var rngBefore = host.Rng.Clone();
            host.Advance(); ActorSimulation.Step(z, host);
            Assert.True(z.IsAlive);
            Assert.True(z.HeadDropped);
            Assert.Equal(ActorPhase.Walking, z.Phase); // never frameEvent->Attacking
            Assert.False(z.EatingActive);
            Assert.Equal(hp0, plant.Health); // no bite damage (was 4000→4000 bug froze)
            Assert.Equal(1, DrawsSince(rngBefore, host.Rng)); // only headless bleed Rand(5)
            Assert.True(z.X < x0); // _ground gait continues every tick
        }
        Assert.True(z.X < x0 - 0.5f);
        Assert.Equal(hp0, plant.Health);
    }
}
