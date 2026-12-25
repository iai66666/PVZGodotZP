using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>Round120 W5-M3: ladder shield depletion while eating resets eat time and raises a pending anim_eat restart; same-tick butter freezes it without walk/RNG changes.</summary>
public class W5M3R120Tests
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

    private static int DrawsSince(Mt19937 before, Mt19937 live)
    {
        var clone = before;
        for (var n = 0; n <= 8; n++)
        {
            if (clone.StateHash() == live.StateHash()) return n;
            clone.NextUInt32();
        }
        return -1;
    }

    [Fact]
    public void LadderShieldDepletionWhileEating_ResetsEatAndPendingRestart_NoWalkNoRng_SameTickButterFreezes30()
    {
        var catalog = ActorCatalog.LoadEmbedded();
        var host = new Host(0x15013001u);
        var flower = ActorSimulation.Spawn(catalog, catalog.Get("P_02"), 0x120001, 200f, host.GetRowY(0), 0, 2, true, host);
        host.Plants.Add(flower);
        var z = ActorSimulation.Spawn(catalog, catalog.Get("Z_22"), 0x120002, 330f, host.GetRowY(0), 0, 0, true, host);
        host.Zombies.Add(z);
        z.GroanCounter = 1_000_000;
        var guard = 0;
        while (!z.EatingActive && guard++ < 1600) { host.Advance(); ActorSimulation.Step(z, host); }
        for (var i = 0; i < 30; i++) { host.Advance(); ActorSimulation.Step(z, host); }
        Assert.True(z.EatingActive);
        Assert.True(z.LadderCarrying);
        Assert.Equal(500, z.ShieldHealth);
        Assert.True(z.EatAnimTime > 0.1f);
        var eatBefore = z.EatAnimTime; var speed0 = z.Speed; var anim0 = z.WalkAnimation; var pending0 = z.EatRestartPending;
        Assert.False(pending0);
        var rngBreak = host.Rng.Clone();
        _ = ActorSimulation.ApplyDamage(z, 500, DamageKind.Normal, host);
        Assert.Equal(0, z.ShieldHealth); Assert.Equal(0, z.ShieldType);
        Assert.False(z.LadderCarrying); Assert.False(z.LadderClimbActive); Assert.False(z.LadderPlacing);
        Assert.Equal(ActorPhase.Attacking, z.Phase);
        Assert.True(z.EatingActive);
        Assert.Equal(0f, z.EatAnimTime); Assert.Equal(-1f, z.EatAnimLastTime);
        Assert.True(z.EatRestartPending); // R120 presentation consumes anim_eat frame0/blend20 before frozen hold
        Assert.Equal(speed0, z.Speed); Assert.Equal(anim0, z.WalkAnimation);
        Assert.Equal(0, DrawsSince(rngBreak, host.Rng)); // no StartWalkAnim/PickRandomSpeed/Rand2
        var rngButter = host.Rng.Clone();
        Assert.True(ActorSimulation.ApplyButter(z, host));
        Assert.Equal(400, z.ButteredCounter); Assert.True(z.Immobilized);
        Assert.Equal(ActorPhase.Attacking, z.Phase); Assert.True(z.EatingActive);
        Assert.Equal(0f, z.EatAnimTime); Assert.True(z.EatRestartPending);
        Assert.Equal(speed0, z.Speed); Assert.Equal(anim0, z.WalkAnimation);
        Assert.Equal(0, DrawsSince(rngButter, host.Rng));
        for (var k = 1; k <= 30; k++)
        {
            var rng = host.Rng.Clone();
            host.Advance(); ActorSimulation.Step(z, host);
            Assert.Equal(400 - k, z.ButteredCounter);
            Assert.Equal(ActorPhase.Attacking, z.Phase); Assert.True(z.EatingActive);
            Assert.Equal(0f, z.EatAnimTime); // eating clock frozen at rate0 until presentation consumes pending restart
            Assert.Equal(speed0, z.Speed); Assert.True(z.IsAlive);
            Assert.Equal(0, DrawsSince(rng, host.Rng));
        }
        Assert.True(z.EatRestartPending); // Core has no presentation sync; real-window consumes at same hit tick
    }
}
