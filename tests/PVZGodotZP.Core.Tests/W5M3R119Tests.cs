using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>Round119 W5-M3: butter freeze during Attacking eating holds eat clock/state for both pre-beat and EatingActive windows; thaw resumes normally (presentation blend guard stamp is covered by real-window probes).</summary>
public class W5M3R119Tests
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

    [Fact]
    public void ButterFrozenDuringAttackingEat_AtPreBeatAndEatingActive_HoldsEatClockX_399Ticks_ThawResumes()
    {
        var catalog = ActorCatalog.LoadEmbedded();
        foreach (var (seed, extra) in new[] { (0xC1900001u, 1), (0xC1900002u, 4) })
        {
            var host = new Host(seed);
            var wall = ActorSimulation.Spawn(catalog, catalog.Get("P_04"), 0x119001, 200f, host.GetRowY(0), 0, 2, true, host);
            host.Plants.Add(wall);
            var z = ActorSimulation.Spawn(catalog, catalog.Get("Z_01"), 0x119002, 330f, host.GetRowY(0), 0, 0, true, host);
            host.Zombies.Add(z);
            z.GroanCounter = 1_000_000;
            var guard = 0;
            while (z.Phase != ActorPhase.Attacking && guard++ < 1600) { host.Advance(); ActorSimulation.Step(z, host); }
            Assert.Equal(ActorPhase.Attacking, z.Phase);
            for (var i = 0; i < extra; i++) { host.Advance(); ActorSimulation.Step(z, host); }
            Assert.Equal(ActorPhase.Attacking, z.Phase);
            var eatingBefore = z.EatingActive;
            var eatTime0 = z.EatAnimTime; var x0 = z.X; var wallHp0 = wall.Health;
            Assert.True(ActorSimulation.ApplyButter(z, host));
            Assert.Equal(400, z.ButteredCounter);
            Assert.True(z.Immobilized);
            Assert.Equal(eatingBefore, z.EatingActive);
            for (var k = 1; k <= 399; k++)
            {
                host.Advance(); ActorSimulation.Step(z, host);
                Assert.Equal(400 - k, z.ButteredCounter);
                Assert.Equal(ActorPhase.Attacking, z.Phase);
                Assert.Equal(eatingBefore, z.EatingActive);
                Assert.Equal(eatTime0, z.EatAnimTime); // eating clock frozen at rate0
                Assert.Equal(x0, z.X, 4);
                Assert.Equal(wallHp0, wall.Health);
                Assert.True(z.IsAlive);
            }
            host.Advance(); ActorSimulation.Step(z, host); // k400 thaw resumes UpdateActions
            Assert.Equal(0, z.ButteredCounter);
            Assert.False(z.Immobilized);
            Assert.Equal(ActorPhase.Attacking, z.Phase);
            Assert.True(z.EatAnimTime != eatTime0 || z.EatingActive != eatingBefore || z.Health < 270); // clock/state or meal damage advanced again
            Assert.True(z.IsAlive);
        }
    }
}
