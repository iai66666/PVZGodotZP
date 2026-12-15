using System;
using System.Collections.Generic;
using System.Linq;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>source-r8: MowDown rate/timing, MOWERED limb particles, emitter offsets.</summary>
public class ZombieR8Tests
{
    private static ActorCatalog Catalog => ActorCatalog.LoadEmbedded();

    [Fact]
    public void MoweredParticleDefinitions_MatchDecodedCompiledXml()
    {
        var mower = Catalog.GetZombie(0).MowerSquash!;
        var head = mower.HeadParticle!;
        Assert.Equal("particles/ZombieHead.png", head.Image);
        Assert.Equal(180, head.DurationTicks);
        Assert.Equal(0.17f, head.GravityPerTick, 3);
        Assert.Equal(0f, head.GroundOffsetY, 3);
        Assert.Equal(3.3f, head.LaunchSpeed, 3);
        Assert.Equal(190f, head.LaunchAngleMin, 3);
        Assert.Equal(220f, head.LaunchAngleMax, 3);
        Assert.Equal(-720f, head.SpinSpeedMin, 3);
        Assert.Equal(720f, head.SpinSpeedMax, 3);
        Assert.Equal(0.3f, head.SpinSpeedStopAt, 3);
        Assert.Equal(0f, head.SpinAngleDegrees, 3); // particleSpinAngle default/empty track
        Assert.Equal(0.8f, head.Scale, 3);
        Assert.Equal(0.95f, head.AlphaHoldUntil, 3);
        Assert.Equal(0.3f, head.CollisionReflect, 3);
        Assert.Equal(0.4f, head.CollisionReflectFadeStart, 3);
        Assert.Equal(0.5f, head.CollisionReflectStopAt, 3);
        Assert.Equal(0f, head.CollisionSpinMin, 3);
        Assert.Equal(0f, head.CollisionSpinMax, 3);

        var arm = mower.ArmParticle!;
        Assert.Equal("particles/ZombieArm.png", arm.Image);
        Assert.Equal(60, arm.DurationTicks);
        Assert.Equal(0.15f, arm.GravityPerTick, 3);
        Assert.Equal(0f, arm.GroundOffsetY, 3);
        Assert.Equal(3.4f, arm.LaunchSpeed, 3);
        Assert.Equal(190f, arm.LaunchAngleMin, 3);
        Assert.Equal(220f, arm.LaunchAngleMax, 3);
        Assert.Equal(-360f, arm.SpinSpeedMin, 3);
        Assert.Equal(-180f, arm.SpinSpeedMax, 3);
        Assert.Equal(0.4f, arm.SpinSpeedStopAt, 3);
        Assert.Equal(-90f, arm.SpinAngleDegrees, 3); // particleSpinAngle constant, r10
        Assert.Equal(0.8f, arm.Scale, 3);
        Assert.Equal(0.9f, arm.AlphaHoldUntil, 3);
        Assert.Equal(0.5f, arm.CollisionReflect, 3);
        Assert.True(arm.CollisionReflectStopAt > 1f);
        Assert.Equal(15f, arm.CollisionSpinMin, 3);
        Assert.Equal(15f, arm.CollisionSpinMax, 3);
        Assert.True(arm.CollisionSpinStopAt > 1f);
        Assert.Equal(30f, arm.EmitterOffsetX, 3);
        Assert.Equal(0f, arm.EmitterOffsetY, 3);
    }

    [Fact]
    public void MoweredArmParticle_EmitterOffsetMovesSpawnNotGroundConstraint()
    {
        var arm = Catalog.GetZombie(0).MowerSquash!.ArmParticle!;
        var state = LimbParticleState.Spawn(arm, 100f, 200f, new Mt19937(7));
        // EmitterOffsetX=30 offsets the spawned particle, but FIELD_GROUND_CONSTRAINT=0 is
        // relative to the emitter centre (200), not to the offset position (230).
        Assert.Equal(130f, state.X, 3);
        Assert.Equal(200f, state.Y, 3);
        Assert.True(state.VX < 0f && state.VY < 0f, $"velocity ({state.VX},{state.VY}) must launch up-left");
        Assert.Equal(3.4f, MathF.Sqrt(state.VX * state.VX + state.VY * state.VY), 3);
        Assert.Equal(0f, state.Spin, 5);
        state.Step();
        Assert.True(state.X < 130f, "vx<0 moves left on first tick");
        // r10: original mSpinPosition is negative counter-clockwise-space radians. The first
        // update also applies particleSpinAngle -90 (lastTime=-1 -> 0), so the arm is laid
        // sideways at launch, with another -1.8..-3.6 deg from spinSpeed.
        Assert.True(state.Spin < -MathF.PI * 0.5f, "spinAngle -90 + negative spinSpeed after first tick");
        Assert.InRange(MathF.Abs(state.Spin) * 180f / MathF.PI, 91.8f, 93.7f);
        // Godot's Node2D.Rotation is clockwise-positive, opposite to mSpinPosition.
        Assert.Equal(-state.Spin, state.GodotRotation, 5);
        Assert.True(state.GodotRotation > MathF.PI * 0.5f, "arm renders ~92deg clockwise (laid sideways)");
        var maxY = state.Y;
        var minY = state.Y;
        for (var i = 0; i < 200 && !state.Expired; i++)
        {
            state.Step();
            maxY = MathF.Max(maxY, state.Y);
            minY = MathF.Min(minY, state.Y);
        }
        Assert.True(state.Expired);
        Assert.Equal(60, state.Age);
        // GROUND_CONSTRAINT is checked before position += velocity in the original, so the
        // particle may overshoot by one tick's velocity; it must stay around the emitter
        // Y=200, never fall toward the offset-position ground (230).
        Assert.True(maxY <= 201f, $"particle fell below emitter ground: maxY={maxY}");
        Assert.True(minY < 180f, $"particle should fly upward first: minY={minY}");
    }

    [Fact]
    public void MoweredHeadParticle_GroundConstraintAtEmitterZero()
    {
        var head = Catalog.GetZombie(0).MowerSquash!.HeadParticle!;
        var state = LimbParticleState.Spawn(head, 50f, 80f, new Mt19937(9));
        Assert.Equal(50f, state.X, 3);
        Assert.Equal(80f, state.Y, 3);
        Assert.True(state.VX < 0f && state.VY < 0f);
        Assert.Equal(3.3f, MathF.Sqrt(state.VX * state.VX + state.VY * state.VY), 3);
        var maxY = state.Y;
        for (var i = 0; i < 400 && !state.Expired; i++)
        {
            state.Step();
            maxY = MathF.Max(maxY, state.Y);
        }
        Assert.Equal(180, state.Age);
        // Check-before-integrate: one tick of overshoot is allowed; ground is emitter Y=80.
        Assert.True(maxY <= 84f, $"head fell below emitter ground: maxY={maxY}");
    }

    [Fact]
    public void UpdateMowered_DropsHeadThenArmThenRemoves_DuringFinalTick()
    {
        var host = new Host(123);
        var z = ActorSimulation.Spawn(Catalog, Catalog.GetZombie(0), 1, 700f, 280f, 2, 0, true, host);
        for (var i = 0; i < 10; i++) { host.Tick++; ActorSimulation.Step(z, host); }
        Assert.True(ActorSimulation.ApplyDamage(z, 1800, DamageKind.Mower, host));
        host.Events.Clear();
        host.Cues.Clear();
        var earlyX = z.X;
        var walkStart = z.WalkLocalFrame;
        var walkMoves = 0;
        // source-r13: the non-attachment overlay gets 2 Reanimation::Update calls/tick
        // (EffectSystem::Update + Zombie::UpdateReanim). T+1..T+50 = 100 calls, no cleanup.
        for (var tick = 1; tick <= 50; tick++)
        {
            var walkBeforeTick = z.WalkLocalFrame;
            host.Tick++;
            ActorSimulation.Step(z, host);
            Assert.False(z.ArmDropped || z.HeadDropped);
            Assert.False(z.RemoveRequested);
            Assert.Empty(host.Events);
            Assert.Empty(host.Cues);
            Assert.Equal(earlyX, z.X, 4);
            if (z.WalkLocalFrame != walkBeforeTick) walkMoves++;
        }
        // Body reanim is an attachment: one update per tick; overlay has 100 update calls.
        Assert.Equal(50, walkMoves);
        Assert.Equal(100, z.MowerSquashUpdates);
        Assert.Equal(50, z.MowerSquashTicks);
        Assert.False(z.RemoveRequested);
        Assert.NotEqual(walkStart, z.WalkLocalFrame);
        host.Tick++;
        ActorSimulation.Step(z, host);
        Assert.True(z.RemoveRequested);
        var dropTypes = host.Events.Where(e => e.Type is ActorEventType.HeadDropped or ActorEventType.ArmDropped or ActorEventType.Removed)
            .Select(e => e.Type).ToList();
        Assert.Equal(new[] { ActorEventType.HeadDropped, ActorEventType.ArmDropped, ActorEventType.Removed }, dropTypes);
        Assert.Equal(new[] { "zombie_died", "zombie_died" }, host.Cues);
    }

    private sealed class Host : IActorHost
    {
        public Host(uint seed) => Rng = new Mt19937(seed);
        public int Tick { get; set; }
        public bool IsNight => false;
        public Mt19937 Rng { get; }
        public List<ActorEvent> Events { get; } = new();
        public List<string> Cues { get; } = new();
        public float GetRowY(int row) => 80f + row * 100f;
        public bool TryGetZombieTarget(ActorInstance actor, out ActorTarget target) { target = default; return false; }
        public bool TryGetPlantTarget(ActorInstance actor, out ActorTarget target) { target = default; return false; }
        public void SpawnProjectileRequest(ActorInstance owner, ProjectileDefinition projectile, float x, float y, int row, int direction) { }
        public void DamageRequest(ActorInstance source, ActorTarget target, int damage, DamageKind kind) { }
        public void ExplosionRequest(ActorInstance source, int damage, int radiusColumns, int radiusRows) { }
        public void SunRequest(ActorInstance source, int value, float x, float y) { }
        public void ChompRequest(ActorInstance source, ActorTarget target) { }
        public void ReportActorEvent(in ActorEvent evt) => Events.Add(evt);
        public void PlayCue(string cue) => Cues.Add(cue);
    }
}
