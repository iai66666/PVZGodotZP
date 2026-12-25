using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>Round112 W5-M3: source climb X gait displacement, pre-beat walk continuity, same-tick reanim, headless rival.</summary>
public class W5M3R112Tests
{
    private sealed class Host : NullActorHost, IActorHost
    {
        public bool LadderExists { get; set; }
        public ActorTarget? Rival { get; set; }
        public Host(uint seed) : base(seed) { Terrain = TerrainKind.Roof; }
        public bool HasLadderAt(int column, int row) => LadderExists && column == 2 && row == 0;
        public new bool TryGetZombieFoodTarget(ActorInstance actor, out ActorTarget target)
        {
            target = Rival.GetValueOrDefault();
            return Rival.HasValue;
        }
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

    private static (Host Host, ActorInstance Wall, ActorInstance Zombie) Setup(uint seed, bool ladder)
    {
        var catalog = ActorCatalog.LoadEmbedded();
        var host = new Host(seed) { LadderExists = ladder };
        var wall = ActorSimulation.Spawn(catalog, catalog.Get("P_04"), 0x112001, 200f, host.GetRowY(0), 0, 2, true, host);
        host.Plants.Add(wall);
        var z = ActorSimulation.Spawn(catalog, catalog.Get("Z_01"), 0x112002, 330f, host.GetRowY(0), 0, 0, true, host);
        host.Zombies.Add(z);
        z.GroanCounter = 1_000_000;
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

    private static float GaitDelta(ActorInstance z)
    {
        var walk = z.ActiveWalk!;
        var ground = walk.GroundFor(z.WalkAnimation);
        var frame = Math.Clamp(z.WalkFrame, 0, walk.FrameCount - 2);
        var gait = -(ground[frame + 1] - ground[frame]) * walk.PixelsPerUnit * (z.WalkRateFps / 100f) * z.ZombieScale;
        return gait * (ZombieAttackRules.IsWalkingBackwards(z) ? -1f : 1f);
    }

    [Fact]
    public void PreBeatAttacking_LadderArrives_ZeroRng_PreservesWalkContinuity_NoReset_NoBlend20()
    {
        var (host, _, z) = Setup(0x5A51u, ladder: false);
        var guard = 0;
        while (!(z.Phase == ActorPhase.Attacking && !z.EatingActive) && guard++ < 1600)
        { host.Advance(); ActorSimulation.Step(z, host); }
        Assert.Equal(ActorPhase.Attacking, z.Phase);
        Assert.False(z.EatingActive);
        var local0 = z.WalkLocalFrame;
        var anim0 = z.WalkAnimation;
        var speed0 = z.Speed;
        Assert.True(local0 > 0.0001f); // R112: pre-beat pose no longer resets walk cursor to 0
        z.WalkHardCutPending = false; // presentation would have consumed the walking hardCut
        host.LadderExists = true;
        var drawsAtClimb = -1; var transitionX0 = z.X; var xBefore = z.X; var rateBefore = z.WalkRateFps;
        guard = 0;
        while (!z.LadderClimbActive && guard++ < 12)
        {
            var rngBefore = host.Rng.Clone();
            xBefore = z.X; rateBefore = z.WalkRateFps;
            host.Advance(); ActorSimulation.Step(z, host);
            Assert.False(z.EatingActive);
            if (z.LadderClimbActive) drawsAtClimb = DrawsSince(rngBefore, host.Rng);
        }
        Assert.True(z.LadderClimbActive);
        Assert.Equal(0, drawsAtClimb);
        Assert.Equal(0, z.AgeTicks % 4);
        Assert.Equal(ActorPhase.Walking, z.Phase);
        Assert.False(z.EatingActive);
        Assert.Equal(speed0, z.Speed);
        Assert.Equal(anim0, z.WalkAnimation);
        Assert.True(z.WalkHardCutPending); // pose->walk hard cut (blend0), never blend20 from anim_eat
        Assert.NotEqual(local0, z.WalkLocalFrame); // same-tick source UpdateZombieWalking continued the original gait
        Assert.Equal(2, z.LadderUseCol);
        Assert.Equal(0f, z.Altitude); // first StepClimb altitude increment is the following tick
    }

    [Fact]
    public void AlreadyEating_LadderLater_SameTickUpdateReanimAdvancesCursor_Then4TicksWithGroundX()
    {
        var (host, _, z) = Setup(0x5A23u, ladder: false);
        var guard = 0;
        while (!z.EatingActive && guard++ < 1600) { host.Advance(); ActorSimulation.Step(z, host); }
        Assert.True(z.EatingActive);
        host.LadderExists = true;
        var draws = -1; guard = 0;
        while (!z.LadderClimbActive && guard++ < 20)
        {
            var rngBefore = host.Rng.Clone();
            host.Advance(); ActorSimulation.Step(z, host);
            if (z.LadderClimbActive) draws = DrawsSince(rngBefore, host.Rng);
        }
        Assert.True(z.LadderClimbActive);
        Assert.Equal(2, draws);
        Assert.False(z.EatingActive);
        Assert.False(z.WalkHardCutPending);
        var walk = z.ActiveWalk!;
        var span = walk.FrameCount - 1f;
        var perTick = z.WalkRateFps / 100f * (span / walk.FrameCount);
        // R112: source UpdateReanim runs at the END of the trigger tick; StartWalkAnim resets
        // the cursor to 0 then this same tick advances it once (≈0.1539), not waits a tick.
        Assert.True(perTick > 0.1f);
        Assert.Equal(perTick, z.WalkLocalFrame, 4);
        Assert.True(z.WalkLocalFrame > 0.1f);
        var expectedLocal = z.WalkLocalFrame;
        var expectedX = z.X;
        var spec = z.Definition.Ladder ?? new LadderDefinition();
        for (var i = 0; i < 4; i++)
        {
            var gait = GaitDelta(z);
            var slow = z.Speed < spec.ClimbSlowSpeedThreshold ? spec.ClimbSlowStepX : 0f;
            expectedX += gait - slow;
            expectedLocal += perTick;
            host.Advance(); ActorSimulation.Step(z, host);
            Assert.Equal(expectedX, z.X, 3);
            Assert.Equal(expectedLocal, z.WalkLocalFrame, 4);
        }
        // Four more Updates after the trigger tick: total five -> ≈0.769 (not 0.552 / 4 updates).
        Assert.True(z.WalkLocalFrame > 0.7f);
        Assert.Equal(3.2f, z.Altitude, 3);
        Assert.True(z.LadderClimbActive);
    }

    [Fact]
    public void PreBeatHeadlessRival_NeverSetsEatingActive_DeathOnly2Draws_RemoveRivalOnly1Bleed()
    {
        const uint seed = 0x6D441234u;
        var catalog = ActorCatalog.LoadEmbedded();
        Host NewRivalHost(out ActorInstance z)
        {
            var h = new Host(seed) { Terrain = TerrainKind.Roof };
            h.Rival = new ActorTarget(0x9911, ActorId.Zombie(1), 285f, h.GetRowY(0), 0, 270);
            z = ActorSimulation.Spawn(catalog, catalog.Get("Z_01"), 0x112010, 330f, h.GetRowY(0), 0, 0, true, h);
            h.Zombies.Add(z);
            z.GroanCounter = 1_000_000;
            return h;
        }
        var host = NewRivalHost(out var z);
        var guard = 0;
        while (!(z.Phase == ActorPhase.Attacking && !z.EatingActive) && guard++ < 1000)
        { host.Advance(); ActorSimulation.Step(z, host); }
        Assert.Equal(ActorPhase.Attacking, z.Phase);
        Assert.False(z.EatingActive);
        Assert.True(host.TryGetZombieFoodTarget(z, out _));
        _ = ActorSimulation.ApplyDamage(z, 200, DamageKind.Normal, host); // 270→70: HeadDropped, alive
        Assert.True(z.HeadDropped);
        Assert.False(z.EatingActive);
        var speed0 = z.Speed; var anim0 = z.WalkAnimation;
        // Cross the global eat beat with a rival still present: source !mHasHead returns first,
        // so the rival beat gate must NOT set EatingActive; only 1 bleed draw per tick.
        for (var i = 0; i < 8; i++)
        {
            var rngBefore = host.Rng.Clone();
            host.Advance(); ActorSimulation.Step(z, host);
            Assert.True(z.IsAlive);
            Assert.False(z.EatingActive);
            // R114: pre-beat fake Attacking + HeadDropped recovers to source Walking (not frozen Attacking).
            Assert.Equal(ActorPhase.Walking, z.Phase);
            Assert.Equal(speed0, z.Speed);
            Assert.Equal(anim0, z.WalkAnimation);
            Assert.Equal(1, DrawsSince(rngBefore, host.Rng));
        }
        var rngDeath = host.Rng.Clone();
        _ = ActorSimulation.ApplyDamage(z, 1000, DamageKind.Normal, host);
        Assert.True(z.DeathStarted);
        Assert.Equal(2, DrawsSince(rngDeath, host.Rng)); // no StopEating reroll (would be 4)
        Assert.Equal(speed0, z.Speed);
        Assert.Equal(anim0, z.WalkAnimation);

        var host2 = NewRivalHost(out var z2);
        guard = 0;
        while (!(z2.Phase == ActorPhase.Attacking && !z2.EatingActive) && guard++ < 1000)
        { host2.Advance(); ActorSimulation.Step(z2, host2); }
        _ = ActorSimulation.ApplyDamage(z2, 200, DamageKind.Normal, host2);
        Assert.True(z2.HeadDropped);
        Assert.False(z2.EatingActive);
        // let at least one eat beat pass while rival present (must stay inactive), then remove rival
        for (var i = 0; i < 4; i++) { var rngB = host2.Rng.Clone(); host2.Advance(); ActorSimulation.Step(z2, host2); Assert.Equal(1, DrawsSince(rngB, host2.Rng)); Assert.False(z2.EatingActive); }
        host2.Rival = null;
        var sp2 = z2.Speed; var an2 = z2.WalkAnimation;
        for (var i = 0; i < 4; i++)
        {
            var rngBefore = host2.Rng.Clone();
            host2.Advance(); ActorSimulation.Step(z2, host2);
            Assert.Equal(1, DrawsSince(rngBefore, host2.Rng)); // only bleed; no StopEating 2 extra draws
            Assert.Equal(ActorPhase.Walking, z2.Phase); // R114 pre-beat headless recovered walking
            Assert.False(z2.EatingActive);
            Assert.Equal(sp2, z2.Speed);
            Assert.Equal(an2, z2.WalkAnimation);
        }
    }
}
