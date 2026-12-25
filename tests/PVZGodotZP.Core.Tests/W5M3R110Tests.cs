using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>Round110 W5-M3: true mIsEating determines StopEating RNG; first-entry existing ladder is 0 draw; headless never climbs.</summary>
public class W5M3R110Tests
{
    private sealed class LadderPlantHost : NullActorHost, IActorHost
    {
        public bool LadderExists { get; set; }
        public LadderPlantHost(uint seed) : base(seed) { Terrain = TerrainKind.Roof; }
        public bool HasLadderAt(int column, int row) => LadderExists && column == 2 && row == 0;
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

    private static (LadderPlantHost Host, ActorInstance Wall, ActorInstance Zombie) Setup(uint seed, bool ladder)
    {
        var catalog = ActorCatalog.LoadEmbedded();
        var host = new LadderPlantHost(seed) { LadderExists = ladder };
        var wall = ActorSimulation.Spawn(catalog, catalog.Get("P_04"), 0x110001, 200f, host.GetRowY(0), 0, 2, true, host);
        host.Plants.Add(wall);
        var z = ActorSimulation.Spawn(catalog, catalog.Get("Z_01"), 0x110002, 330f, host.GetRowY(0), 0, 0, true, host);
        host.Zombies.Add(z);
        z.GroanCounter = 1_000_000; // isolate the transition tick from ambient groan RNG
        return (host, wall, z);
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
    public void WalkingIntoExistingLadder_FirstEntry_ZeroStartWalkDraws_NoReroll_NoAttacking()
    {
        var (host, wall, z) = Setup(0x5A21u, ladder: true);
        var speed0 = z.Speed;
        var anim0 = z.WalkAnimation;
        var hp0 = wall.Health;
        var sawAttacking = false;
        var transitionDraws = -1;
        var guard = 0;
        while (!z.LadderClimbActive && guard++ < 1000)
        {
            var rngBefore = host.Rng.Clone();
            host.Advance();
            ActorSimulation.Step(z, host);
            if (z.Phase == ActorPhase.Attacking) sawAttacking = true;
            if (z.LadderClimbActive) transitionDraws = DrawsSince(rngBefore, host.Rng);
        }
        Assert.True(z.LadderClimbActive);
        Assert.True(guard < 1000);
        // R111 global eat beat: x=330 / seed0x5A21 first climb is the first %4==0 beat age820,
        // NOT the frame-event target tick age818 (%4==2).
        Assert.Equal(0, z.AgeTicks % 4);
        Assert.Equal(820, z.AgeTicks);
        Assert.Equal(0, transitionDraws);
        Assert.False(sawAttacking);
        Assert.False(z.EatingActive);
        Assert.Equal(ActorPhase.Walking, z.Phase);
        Assert.Equal(2, z.LadderUseCol);
        Assert.Equal(speed0, z.Speed);
        Assert.Equal(anim0, z.WalkAnimation);
        Assert.Equal(hp0, wall.Health);
    }

    [Fact]
    public void AlreadyEating_AtLeastOneBeat_ThenLadderAppears_ExactlyTwoDraws_Blend20()
    {
        var (host, wall, z) = Setup(0x5A22u, ladder: false);
        var guard = 0;
        while (!z.EatingActive && guard++ < 1000)
        {
            host.Advance();
            ActorSimulation.Step(z, host);
        }
        Assert.True(z.EatingActive);
        Assert.Equal(ActorPhase.Attacking, z.Phase);
        var speedBefore = z.Speed;
        var animBefore = z.WalkAnimation;
        var hpBefore = wall.Health;
        host.LadderExists = true;
        var transitionDraws = -1;
        guard = 0;
        while (!z.LadderClimbActive && guard++ < 20)
        {
            var rngBefore = host.Rng.Clone();
            host.Advance();
            ActorSimulation.Step(z, host);
            if (z.LadderClimbActive) transitionDraws = DrawsSince(rngBefore, host.Rng);
        }
        Assert.True(z.LadderClimbActive);
        Assert.Equal(2, transitionDraws);
        Assert.InRange(z.Speed, 0.23f, 0.37f);
        Assert.NotEqual(speedBefore, z.Speed);
        Assert.True(z.WalkAnimation is "anim_walk" or "anim_walk2");
        Assert.Equal("anim_walk", z.WalkAnimation);
        Assert.False(z.EatingActive);
        Assert.False(z.WalkHardCutPending);
        Assert.Equal(hpBefore, wall.Health);
    }

    [Fact]
    public void HeadDroppedStillAttacking_LadderAppears_StaysAttacking_NoClimb_OnlyOneBleedDrawPerTick()
    {
        var (host, wall, z) = Setup(0x5A540001u, ladder: false);
        var guard = 0;
        while (!z.EatingActive && guard++ < 1000)
        {
            host.Advance();
            ActorSimulation.Step(z, host);
        }
        Assert.True(z.EatingActive);
        _ = ActorSimulation.ApplyDamage(z, 200, DamageKind.Normal, host); // 270 -> 70, <1/3 => HeadDropped
        Assert.True(z.HeadDropped);
        Assert.True(z.EatingActive);
        Assert.Equal(ActorPhase.Attacking, z.Phase);
        var speed0 = z.Speed;
        var anim0 = z.WalkAnimation;
        var hp0 = wall.Health;
        host.LadderExists = true;
        for (var tick = 0; tick < 6; tick++)
        {
            var rngBefore = host.Rng.Clone();
            host.Advance();
            ActorSimulation.Step(z, host);
            Assert.True(z.IsAlive);
            Assert.True(z.HeadDropped);
            Assert.True(z.EatingActive);
            Assert.Equal(ActorPhase.Attacking, z.Phase);
            Assert.False(z.LadderClimbActive);
            Assert.Equal(-1, z.LadderUseCol);
            Assert.Equal(speed0, z.Speed);
            Assert.Equal(anim0, z.WalkAnimation);
            Assert.Equal(hp0, wall.Health);
            Assert.Equal(1, DrawsSince(rngBefore, host.Rng)); // only headless bleed Rand(5)
        }
    }
}
