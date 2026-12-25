using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>Round114 W5-M3: head lost during pre-beat fake Attacking recovers to source Walking gait (not permanent freeze).</summary>
public class W5M3R114Tests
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
        for (var n = 0; n <= 16; n++)
        {
            if (clone.StateHash() == live.StateHash()) return n;
            clone.NextUInt32();
        }
        return -1;
    }

    [Fact]
    public void PreBeatAttacking_HeadDropped_RecoversWalking_GaitClockContinue_BleedOnly_NoFreeze()
    {
        var catalog = ActorCatalog.LoadEmbedded();
        var host = new Host(0x6C330001u);
        var wall = ActorSimulation.Spawn(catalog, catalog.Get("P_04"), 0x114001, 200f, host.GetRowY(0), 0, 2, true, host);
        host.Plants.Add(wall);
        var z = ActorSimulation.Spawn(catalog, catalog.Get("Z_01"), 0x114002, 330f, host.GetRowY(0), 0, 0, true, host);
        host.Zombies.Add(z);
        z.GroanCounter = 1_000_000;
        var guard = 0;
        while (!(z.Phase == ActorPhase.Attacking && !z.EatingActive) && guard++ < 1600)
        { host.Advance(); ActorSimulation.Step(z, host); }
        Assert.Equal(ActorPhase.Attacking, z.Phase);
        Assert.False(z.EatingActive);
        Assert.NotEqual(0, z.AgeTicks % 4); // non-eat-beat pre-beat fake pose window
        var local0 = z.WalkLocalFrame; var x0 = z.X; var speed0 = z.Speed; var anim0 = z.WalkAnimation; var hp0 = wall.Health;
        var rngDrop = host.Rng.Clone();
        _ = ActorSimulation.ApplyDamage(z, 200, DamageKind.Normal, host); // 270→70, HeadDropped, still alive
        Assert.True(z.HeadDropped);
        Assert.Equal(ActorPhase.Attacking, z.Phase);
        Assert.False(z.EatingActive);
        var drawsDrop = DrawsSince(rngDrop, host.Rng);
        Assert.Equal(0, drawsDrop); // damage itself no carry RNG; bleed happens on Step
        var prevX = x0; var prevLocal = local0;
        for (var i = 0; i < 30; i++)
        {
            var rngBefore = host.Rng.Clone();
            host.Advance(); ActorSimulation.Step(z, host);
            Assert.True(z.IsAlive);
            Assert.True(z.HeadDropped);
            Assert.False(z.EatingActive);
            Assert.Equal(ActorPhase.Walking, z.Phase); // R114: no permanent Attacking freeze
            Assert.True(z.X < prevX); // _ground gait continues every tick
            Assert.True(z.WalkLocalFrame != prevLocal); // animation clock continues
            Assert.Equal(1, DrawsSince(rngBefore, host.Rng)); // only bleed Rand(5)
            Assert.Equal(speed0, z.Speed);
            Assert.Equal(anim0, z.WalkAnimation);
            Assert.Equal(hp0, wall.Health);
            if (i == 0)
            {
                Assert.True(z.WalkHardCutPending); // fake pose -> original walk hard cut
                Assert.True(z.ClearWalkBlendPending); // one-shot clear only for fake pose blend
            }
            prevX = z.X; prevLocal = z.WalkLocalFrame;
        }
        Assert.True(z.X < x0 - 1f);
        Assert.Equal(hp0, wall.Health);
    }
}
