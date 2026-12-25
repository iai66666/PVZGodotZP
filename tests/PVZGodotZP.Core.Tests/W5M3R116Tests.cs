using System.Collections.Generic;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>Round116 W5-M3: source float32 anim_placeladder time/loop clock, chilled×placement timing, next-tick completion.</summary>
public class W5M3R116Tests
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

    // Independent source oracle: float32 mAnimTime += double(0.01f)*mAnimRate/12;
    // ApplyAnimRate = 24 warm, 12 chilled; PLAY_ONCE_AND_HOLD clamps at1.0 / sets loopCount1.
    private static float NextAnimTime(float time, bool chilled)
    {
        if (time >= 1.0f) return 1.0f;
        var rate = chilled ? 12f : 24f;
        var next = (float)((double)time + (double)0.01f * (double)rate / 12.0);
        return next >= 1.0f ? 1.0f : next;
    }

    private static (Host Host, ActorInstance Wall, ActorInstance Z) Spawn(uint seed)
    {
        var catalog = ActorCatalog.LoadEmbedded();
        var host = new Host(seed);
        var wall = ActorSimulation.Spawn(catalog, catalog.Get("P_04"), 0x116001, 200f, host.GetRowY(0), 0, 2, true, host);
        host.Plants.Add(wall);
        var z = ActorSimulation.Spawn(catalog, catalog.Get("Z_22"), 0x116002, 330f, host.GetRowY(0), 0, 0, true, host);
        host.Zombies.Add(z);
        z.GroanCounter = 0;
        return (host, wall, z);
    }

    private static void ReachPlacing(Host host, ActorInstance z)
    {
        var guard = 0;
        while (!z.LadderPlacing && guard++ < 1600) { host.Advance(); ActorSimulation.Step(z, host); }
        Assert.True(z.LadderPlacing);
        Assert.Equal(1, z.LadderPlacingAnimTicks);
    }

    [Fact]
    public void WarmPlacing_Float32AnimTime_Update51Loops_AddALadderOnNextTick_Steps51()
    {
        var (host, _, z) = Spawn(0xA1100001u);
        ReachPlacing(host, z);
        var expected = NextAnimTime(0f, chilled: false);
        Assert.Equal(expected, z.LadderPlacingAnimTime);
        Assert.Equal(1, z.LadderPlacingAnimTicks);
        Assert.False(z.LadderPlacingLoopReached);
        Assert.Equal(50, z.LadderPlacementTicks);
        Assert.False(host.HasLadderAt(2, 0));
        var steps = 0; float lastTime = 0f; int lastTicks = 0; bool lastLoop = false;
        while (!host.HasLadderAt(2, 0) && steps < 200)
        {
            host.Advance(); ActorSimulation.Step(z, host); steps++;
            expected = NextAnimTime(expected, chilled: z.ChilledTicks > 0);
            if (!host.HasLadderAt(2, 0))
            {
                Assert.True(z.LadderPlacing);
                Assert.Equal(expected, z.LadderPlacingAnimTime);
                lastTime = z.LadderPlacingAnimTime; lastTicks = z.LadderPlacingAnimTicks; lastLoop = z.LadderPlacingLoopReached;
            }
        }
        Assert.Equal(51, steps);
        Assert.True(lastLoop);
        Assert.Equal(1f, lastTime);
        Assert.Equal(51, lastTicks);
        Assert.True(host.HasLadderAt(2, 0)); Assert.True(z.LadderClimbActive); Assert.False(z.LadderPlacing); Assert.Equal(0, z.ShieldHealth);
    }

    [Fact]
    public void ChilledAtEntry_FirstCursorsHalfRate_Update101Loops_AddALadderAtStep101()
    {
        var (host, _, z) = Spawn(0xA1110001u);
        Assert.True(ActorSimulation.ApplyChill(z, 6000, 0.4f));
        ReachPlacing(host, z);
        Assert.True(z.ChilledTicks > 0);
        var expected = NextAnimTime(0f, chilled: true);
        Assert.Equal(expected, z.LadderPlacingAnimTime);
        Assert.True(z.LadderPlacingAnimTime < 0.011f);
        Assert.False(z.LadderPlacingLoopReached);
        var steps = 0; float lastTime = 0f; int lastTicks = 0; bool lastLoop = false;
        while (!host.HasLadderAt(2, 0) && steps < 200)
        {
            host.Advance(); ActorSimulation.Step(z, host); steps++;
            expected = NextAnimTime(expected, chilled: z.ChilledTicks > 0);
            if (!host.HasLadderAt(2, 0))
            {
                Assert.True(z.LadderPlacing);
                Assert.Equal(expected, z.LadderPlacingAnimTime);
                lastTime = z.LadderPlacingAnimTime; lastTicks = z.LadderPlacingAnimTicks; lastLoop = z.LadderPlacingLoopReached;
            }
        }
        Assert.Equal(101, steps);
        Assert.True(lastLoop);
        Assert.Equal(1f, lastTime);
        Assert.Equal(101, lastTicks);
        Assert.True(host.HasLadderAt(2, 0)); Assert.True(z.LadderClimbActive); Assert.False(z.LadderPlacing); Assert.Equal(0, z.ShieldHealth);
    }

    [Fact]
    public void WarmTransition_ThenChillApplied_FirstUpdateWarmRestChilled_AddALadderAtStep100()
    {
        var (host, _, z) = Spawn(0xA1110002u);
        ReachPlacing(host, z);
        var expected = NextAnimTime(0f, chilled: false);
        Assert.Equal(expected, z.LadderPlacingAnimTime);
        Assert.True(ActorSimulation.ApplyChill(z, 1000, 0.4f));
        var steps = 0; float lastTime = 0f; int lastTicks = 0; bool lastLoop = false;
        while (!host.HasLadderAt(2, 0) && steps < 200)
        {
            host.Advance(); ActorSimulation.Step(z, host); steps++;
            expected = NextAnimTime(expected, chilled: z.ChilledTicks > 0);
            if (!host.HasLadderAt(2, 0))
            {
                Assert.True(z.LadderPlacing);
                Assert.Equal(expected, z.LadderPlacingAnimTime);
                lastTime = z.LadderPlacingAnimTime; lastTicks = z.LadderPlacingAnimTicks; lastLoop = z.LadderPlacingLoopReached;
            }
        }
        Assert.Equal(100, steps);
        Assert.True(lastLoop); Assert.Equal(1f, lastTime); Assert.Equal(100, lastTicks);
        Assert.True(host.HasLadderAt(2, 0)); Assert.True(z.LadderClimbActive); Assert.Equal(0, z.ShieldHealth);
    }

    [Fact]
    public void MidChill_After6WarmUpdates_ThenChilledFor90MoreSteps_TotalAddStep95()
    {
        var (host, _, z) = Spawn(0xA1110003u);
        ReachPlacing(host, z);
        var expected = NextAnimTime(0f, chilled: false);
        for (var i = 0; i < 5; i++)
        {
            host.Advance(); ActorSimulation.Step(z, host);
            expected = NextAnimTime(expected, chilled: z.ChilledTicks > 0);
            Assert.Equal(expected, z.LadderPlacingAnimTime);
        }
        Assert.Equal(6, z.LadderPlacingAnimTicks);
        Assert.Equal(45, z.LadderPlacementTicks); // legacy displayed countdown only: 50 - 5 extra ticks
        Assert.True(z.LadderPlacing);
        Assert.True(ActorSimulation.ApplyChill(z, 6000, 0.4f));
        var stepsAfterChill = 0; float lastTime = 0f; int lastTicks = 0; bool lastLoop = false;
        while (!host.HasLadderAt(2, 0) && stepsAfterChill < 200)
        {
            host.Advance(); ActorSimulation.Step(z, host); stepsAfterChill++;
            expected = NextAnimTime(expected, chilled: z.ChilledTicks > 0);
            if (!host.HasLadderAt(2, 0))
            {
                Assert.Equal(expected, z.LadderPlacingAnimTime);
                lastTime = z.LadderPlacingAnimTime; lastTicks = z.LadderPlacingAnimTicks; lastLoop = z.LadderPlacingLoopReached;
            }
        }
        Assert.Equal(90, stepsAfterChill);
        Assert.True(lastLoop); Assert.Equal(1f, lastTime); Assert.Equal(95, lastTicks);
        Assert.True(host.HasLadderAt(2, 0)); Assert.True(z.LadderClimbActive); Assert.Equal(0, z.ShieldHealth);
    }

    [Fact]
    public void Chill20AfterTransitionExpires_19ChilledUpdatesThenWarm_AddALadderAtStep60()
    {
        var (host, _, z) = Spawn(0xA1110004u);
        ReachPlacing(host, z);
        var expected = NextAnimTime(0f, chilled: false);
        Assert.True(ActorSimulation.ApplyChill(z, 20, 0.4f));
        var chilledUpdates = 0; var steps = 0; float lastTime = 0f; int lastTicks = 0; bool lastLoop = false;
        while (!host.HasLadderAt(2, 0) && steps < 200)
        {
            host.Advance(); ActorSimulation.Step(z, host); steps++;
            var wasChilled = z.ChilledTicks > 0;
            if (wasChilled) chilledUpdates++;
            expected = NextAnimTime(expected, chilled: wasChilled);
            if (!host.HasLadderAt(2, 0))
            {
                Assert.Equal(expected, z.LadderPlacingAnimTime);
                lastTime = z.LadderPlacingAnimTime; lastTicks = z.LadderPlacingAnimTicks; lastLoop = z.LadderPlacingLoopReached;
            }
        }
        Assert.Equal(19, chilledUpdates);
        Assert.Equal(60, steps);
        Assert.True(lastLoop); Assert.Equal(1f, lastTime); Assert.Equal(60, lastTicks);
        Assert.True(host.HasLadderAt(2, 0)); Assert.True(z.LadderClimbActive); Assert.Equal(0, z.ShieldHealth);
    }

    [Fact]
    public void ChilledPlacing_HeadDropped_AnimClockContinuesToLoopHold_NoCompletion_FrozenRemaining_BleedOnly()
    {
        var (host, _, z) = Spawn(0xA1110005u);
        Assert.True(ActorSimulation.ApplyChill(z, 6000, 0.4f));
        ReachPlacing(host, z);
        var expected = NextAnimTime(0f, chilled: true);
        for (var i = 0; i < 5; i++)
        {
            host.Advance(); ActorSimulation.Step(z, host);
            expected = NextAnimTime(expected, chilled: z.ChilledTicks > 0);
            Assert.Equal(expected, z.LadderPlacingAnimTime);
        }
        Assert.Equal(6, z.LadderPlacingAnimTicks);
        var remAtHit = z.LadderPlacementTicks; var xAtHit = z.X;
        _ = ActorSimulation.ApplyDamage(z, 400, DamageKind.Normal, host, DamageFlags.BypassShield);
        Assert.Equal(100, z.Health); Assert.True(z.HeadDropped); Assert.True(z.LadderPlacing); Assert.Equal(500, z.ShieldHealth);
        Assert.Equal(remAtHit, z.LadderPlacementTicks);
        for (var i = 0; i < 95; i++)
        {
            var rng = host.Rng.Clone();
            host.Advance(); ActorSimulation.Step(z, host);
            Assert.True(z.IsAlive);
            Assert.Equal(1, DrawsSince(rng, host.Rng));
            Assert.True(z.LadderPlacing); Assert.True(z.HeadDropped);
            Assert.Equal(remAtHit, z.LadderPlacementTicks);
            Assert.False(host.HasLadderAt(2, 0)); Assert.False(z.LadderClimbActive);
            Assert.Equal(xAtHit, z.X, 4);
            expected = NextAnimTime(expected, chilled: z.ChilledTicks > 0);
            Assert.Equal(expected, z.LadderPlacingAnimTime);
        }
        Assert.Equal(101, z.LadderPlacingAnimTicks);
        Assert.Equal(1f, z.LadderPlacingAnimTime); Assert.True(z.LadderPlacingLoopReached);
        Assert.True(z.LadderPlacing); Assert.False(host.HasLadderAt(2, 0)); Assert.False(z.LadderClimbActive);
        for (var i = 0; i < 10; i++) { host.Advance(); ActorSimulation.Step(z, host); Assert.Equal(1f, z.LadderPlacingAnimTime); Assert.Equal(101, z.LadderPlacingAnimTicks); Assert.False(host.HasLadderAt(2, 0)); Assert.True(z.LadderPlacing); Assert.Equal(remAtHit, z.LadderPlacementTicks); }
    }
}
