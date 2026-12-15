using System;
using System.Linq;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>r21-flag: FLAG_ZOMBIE independent flag-hand/FlagPole animation, drops and walk2.</summary>
public class FlagZombieR21Tests
{
    private static ActorCatalog Catalog => ActorCatalog.LoadEmbedded();
    private static ActorDefinition Flag => Catalog.GetZombie(1);

    [Fact]
    public void FlagVisual_UsesFlagHoldingArmTracksAndSeparatePoleReanim()
    {
        var visual = Flag.Reanim!;
        Assert.Equal("Zombie", visual.Body);
        foreach (var hidden in new[] { "anim_innerarm1", "anim_innerarm2", "anim_innerarm3" })
            Assert.Contains(hidden, visual.HiddenTracks);
        Assert.DoesNotContain("Zombie_innerarm_screendoor", visual.HiddenTracks);
        Assert.Contains("Zombie_flaghand", visual.VisibleTracks);
        Assert.Contains("Zombie_innerarm_screendoor", visual.VisibleTracks);
        // SetupReanimLayers baseline accessories stay hidden.
        foreach (var hidden in new[] { "anim_cone", "anim_bucket", "anim_screendoor", "Zombie_duckytube", "anim_tongue", "Zombie_mustache" })
            Assert.Contains(hidden, visual.HiddenTracks);

        var companion = visual.Companion!;
        Assert.Equal("Zombie_FlagPole", companion.Reanim);
        Assert.Equal("anim_all", companion.Animation);
        Assert.Equal(15f, companion.RateFps, 3);
        Assert.Equal("Zombie_flaghand", companion.AttachTrack);
        Assert.Equal(0, companion.AttachBaseFrame);
        Assert.True(companion.Behind);
        Assert.Equal("Zombie_flag", companion.ArmDropImage!.Track);
        Assert.Equal("IMAGE_REANIM_ZOMBIE_FLAG3", companion.ArmDropImage.ImageSymbol);
        Assert.Equal("reanim/Zombie_flag3.png", companion.ArmDropImage.ImageFile);
    }

    [Fact]
    public void FlagDropData_MatchesZombieFlagParticleDefinition()
    {
        var drop = Flag.Reanim!.Companion!.Drop!;
        Assert.Contains("Zombie_flaghand", drop.HideTracks);
        Assert.Contains("Zombie_innerarm_screendoor", drop.HideTracks);
        Assert.Contains("anim_innerarm", drop.ShowTrackPrefixes);
        Assert.Equal(6f, drop.OffsetX, 3);
        Assert.Equal(-45f, drop.OffsetY, 3);
        var p = drop.Particle!;
        Assert.Equal("reanim/Zombie_flag3.png", p.Image);
        Assert.Equal(50, p.DurationTicks);
        Assert.Equal(100, p.ParticleDurationTicks);
        Assert.Equal(0.17f, p.GravityPerTick, 3);
        Assert.Equal(90f, p.GroundOffsetY, 3);
        Assert.Equal(2f, p.LaunchSpeed, 3);
        Assert.Equal(120f, p.LaunchAngleMin, 3);
        Assert.Equal(160f, p.LaunchAngleMax, 3);
        Assert.Equal(30f, p.SpinAngleDegrees, 3);
        Assert.Equal(-200f, p.SpinSpeedMin, 3);
        Assert.Equal(-600f, p.SpinSpeedMax, 3);
        Assert.Equal(1f, p.SpinSpeedStopAt, 3);
        Assert.Equal(0.5f, p.SpinSpeedEndFactor, 3);
        Assert.Equal(0.8f, p.Scale, 3);
        Assert.Equal(0.8f, p.AlphaHoldUntil, 3);
        Assert.Equal(0.3f, p.CollisionReflect, 3);
        Assert.Equal(-3f, p.CollisionSpinMin, 3);
        Assert.Equal(-6f, p.CollisionSpinMax, 3);
        Assert.Equal(1f, p.CollisionSpinEndFactor, 3);
    }

    [Fact]
    public void FlagSharesZombieBodyDamageDeathAndMowerContracts_ButArmAloneDoesNotDropFlag()
    {
        Assert.Equal(270, Flag.Health);
        Assert.NotNull(Flag.DamageStates);
        Assert.NotNull(Flag.Death);
        Assert.NotNull(Flag.MowerSquash);
        var normal = Catalog.GetZombie(0);
        Assert.Equal(normal.DamageStates!.ArmNumerator, Flag.DamageStates!.ArmNumerator);
        Assert.Equal(normal.DamageStates.HeadDenominator, Flag.DamageStates.HeadDenominator);
        Assert.Equal(normal.DamageStates.HeadParticle!.Image, Flag.DamageStates.HeadParticle!.Image);
        Assert.Equal(normal.DamageStates.ArmParticle!.DurationTicks, Flag.DamageStates.ArmParticle!.DurationTicks);
        Assert.Equal(normal.Death!.HoldTicks, Flag.Death!.HoldTicks);
        Assert.Equal(normal.MowerSquash!.DurationTicks, Flag.MowerSquash!.DurationTicks);
        Assert.Equal(normal.MowerSquash.HeadParticle!.GroundOffsetY, Flag.MowerSquash.HeadParticle!.GroundOffsetY);

        var host = new NullActorHost(17);
        var actor = ActorSimulation.Spawn(Catalog, Flag, 1, 600f, 280f, 2, 0, true, host);
        Assert.False(actor.FlagDropped);
        ActorSimulation.ApplyDamage(actor, 100, DamageKind.Normal, host); // 270 -> 170 (<180 arm)
        Assert.True(actor.ArmDropped);
        Assert.False(actor.HeadDropped);
        Assert.False(actor.FlagDropped);
        Assert.True(actor.IsAlive);
        ActorSimulation.ApplyDamage(actor, 81, DamageKind.Normal, host); // 170 -> 89 (<90 head)
        Assert.True(actor.HeadDropped);
        Assert.True(actor.FlagDropped);
        Assert.True(actor.IsAlive);

        var lethal = ActorSimulation.Spawn(Catalog, Flag, 2, 600f, 280f, 2, 0, true, new NullActorHost(19));
        ActorSimulation.ApplyDamage(lethal, 270, DamageKind.Normal, new NullActorHost(23));
        Assert.False(lethal.ArmDropped); // arm threshold requires remaining health > 0
        Assert.True(lethal.HeadDropped);
        Assert.True(lethal.FlagDropped);
    }

    [Fact]
    public void MowDown_DropsFlagAtHitTick_HeadAndArmOnlyAtTPlus51()
    {
        var host = new NullActorHost(29);
        var actor = ActorSimulation.Spawn(Catalog, Flag, 3, 600f, 280f, 2, 0, true, host);
        Assert.True(ActorSimulation.ApplyDamage(actor, 1800, DamageKind.Mower, host));
        Assert.True(actor.MowerSquashStarted);
        Assert.True(actor.FlagDropped);
        Assert.False(actor.HeadDropped);
        Assert.False(actor.ArmDropped);
        for (var i = 1; i <= 50; i++)
        {
            host.Advance();
            ActorSimulation.Step(actor, host);
            Assert.True(actor.FlagDropped);
            Assert.False(actor.HeadDropped, $"head dropped too early at T+{i}");
            Assert.False(actor.ArmDropped, $"arm dropped too early at T+{i}");
            Assert.False(actor.RemoveRequested);
        }
        host.Advance();
        ActorSimulation.Step(actor, host);
        Assert.True(actor.HeadDropped);
        Assert.True(actor.ArmDropped);
        Assert.True(actor.RemoveRequested);
    }

    [Fact]
    public void FlagAlwaysWalksAnimWalk2_WithOriginalGroundDataAndStillBurnsRand2()
    {
        var walk = Flag.Walk!;
        Assert.True(walk.ForceAlternative);
        Assert.Equal("anim_walk2", walk.AlternativeAnimation);
        // Zombie.reanim is drawn 1:1 on the board; the old 100/47=2.1276 placeholder would
        // double world displacement and make the feet slide. Z_01 and Z_04 use 1.0.
        Assert.Equal(1f, walk.PixelsPerUnit, 4);
        Assert.Equal(walk.FrameCount, walk.AlternativeGroundX.Count);
        Assert.Equal(Catalog.GetZombie(0).Walk!.AlternativeGroundX, walk.AlternativeGroundX);
        Assert.Equal(walk.DistanceFor("anim_walk2"), walk.AlternativeGroundX[^1] - walk.AlternativeGroundX[0], 3);
        Assert.NotEqual(walk.GroundX[14], walk.AlternativeGroundX[14]); // using the wrong clip really differs

        foreach (var seed in new uint[] { 1, 7, 23, 100, 9999 })
        {
            var host = new NullActorHost(seed);
            var actor = ActorSimulation.Spawn(Catalog, Flag, seed + 10, 700f, 280f, 2, 0, true, host);
            Assert.Equal("anim_walk2", actor.WalkAnimation);
            Assert.Equal(0.45f, actor.Speed, 4);
            Assert.Equal(walk.AnimRateFps(0.45f, "anim_walk2"), actor.WalkRateFps, 3);
        }

        // r44 / R43A-02 original wave order for a flag wave: AddZombieInRow variant Rand(5)
        // -> Zombie::Initialize x = 780 + Rand(40) + 40 (IsFlagWave) -> groan Rand(101) ->
        // walker RollWalkAnimation Rand(2) (still consumed, anim_walk2 forced), no speed
        // range roll because the data range is fixed .45...45.
        var hostOne = new NullActorHost(2026);
        var flagActor = ActorSimulation.Spawn(Catalog, Flag, 50, 0f, 280f, 2, 0, true, hostOne,
            rollInitializeSpawnX: true, isFlagWave: true);
        var reference = new Mt19937(2026);
        var variantRoll = reference.NextBelow(5);
        var xRoll = reference.NextBelow(40);
        var groanRoll = reference.NextBelow(101); // Zombie::Initialize mGroanCounter=Rand(101)+400 (r43)
        var clipRoll = reference.NextBelow(2);
        Assert.Equal(780 + xRoll + 40, flagActor.X);
        Assert.InRange(flagActor.X, 820f, 859f);
        Assert.Equal(variantRoll == 0, flagActor.Variant);
        Assert.Equal(400 + groanRoll, flagActor.GroanCounter);
        Assert.Equal("anim_walk2", flagActor.WalkAnimation);
        _ = clipRoll;
        Assert.Equal(reference.NextBelow(1_000_000), hostOne.Rng.NextBelow(1_000_000));

        var moveHost = new NullActorHost(31);
        var moving = ActorSimulation.Spawn(Catalog, Flag, 51, 700f, 280f, 2, 0, true, moveHost);
        double firstStep = 0, laterStep = 0;
        for (var i = 0; i < 40; i++)
        {
            var frame = moving.WalkFrame;
            var before = moving.X;
            ActorSimulation.Step(moving, moveHost);
            var expected = -(walk.AlternativeGroundX[frame + 1] - walk.AlternativeGroundX[frame]) * walk.PixelsPerUnit * (moving.WalkRateFps / 100f);
            Assert.InRange(Math.Abs((moving.X - before) - expected), 0.0, 0.0015);
            if (i == 0) firstStep = expected;
            if (i == 39) laterStep = expected;
        }
        Assert.True(firstStep < 0 && laterStep < 0); // walks left
        // anim_walk's _ground at local 14/15 differs from anim_walk2; walker moved by walk2.
        Assert.NotEqual(walk.GroundX[15] - walk.GroundX[14], walk.AlternativeGroundX[15] - walk.AlternativeGroundX[14], 3);
        Assert.True(moving.X < 700f, "flag zombie must actually advance left using anim_walk2 ground samples");
    }

    [Fact]
    public void FlagShadow_RemainsNormalZombieTopLeft()
    {
        var shadow = Flag.Shadow!;
        Assert.Equal("plantshadow.png", shadow.Texture);
        Assert.Equal("ground", shadow.Layer);
        Assert.Equal(8f, shadow.OffsetX, 3);
        Assert.Equal(100f, shadow.OffsetY, 3);
        Assert.Equal(1f, shadow.ScaleX, 3);
        Assert.Equal(1f, shadow.ScaleY, 3);
    }

    [Fact]
    public void DroppedFlagParticle_UsesEmitterLifetime50AndParticleDuration100ForTracks()
    {
        var p = Flag.Reanim!.Companion!.Drop!.Particle!;
        const uint seed = 7;
        var rng = new Mt19937(seed);
        var expectedAngleDeg = 120f + (float)rng.NextFloatRange(40f);
        var spinR = (float)rng.NextFloatRange(1f);
        var collisionR = (float)rng.NextFloatRange(1f); // collisionSpin interpolation
        var spawnSpinDeg = -200f + (-600f - -200f) * spinR;
        var spawnCollisionSpin = -3f + (-6f - -3f) * collisionR;
        var state = LimbParticleState.Spawn(p, 100f, 200f, new Mt19937(seed));
        Assert.Equal(100f, state.X, 3);
        Assert.Equal(200f, state.Y, 3);
        Assert.Equal(100, state.TrackDurationTicks);
        var angle = expectedAngleDeg * MathF.PI / 180f;
        Assert.Equal(MathF.Sin(angle) * 2f, state.VX, 3);
        Assert.Equal(MathF.Cos(angle) * 2f, state.VY, 3);
        Assert.True(state.VX > 0f && state.VY < 0f, "launchAngle 120..160 sends the flag up-right (angle 90=right,180=up)");

        double expectedSpin = 0;
        double expectedX = 100;
        double expectedY = 200;
        double vx = MathF.Sin(angle) * 2f;
        double vy = MathF.Cos(angle) * 2f;
        double spinVelocity = 0; // LimbParticleState keeps the collision spin velocity after bounce
        var hitGround = false;
        var steps = 0;
        while (!state.Expired && steps < 200)
        {
            var ageBefore = state.Age;
            var t = ageBefore / 99f;
            var spinSpeedDeg = spawnSpinDeg * (1f - 0.5f * t);
            var spinAngleDelta = ageBefore == 0 ? 30f : 0f;
            vy += 0.17; // FIELD_ACCELERATION before ground check/integration
            if (expectedY > 290) // FIELD_GROUND_CONSTRAINT uses centre Y + 90 = 290
            {
                hitGround = true;
                expectedY = 290;
                var collisionSpin = spawnCollisionSpin / 1000.0; // constant track
                spinVelocity = vy * collisionSpin;
                vx *= 0.3;   // collisionReflect constant .3
                vy *= -0.3;
            }
            expectedX += vx;
            expectedY += vy;
            expectedSpin += (spinSpeedDeg * 0.01 + spinAngleDelta) * MathF.PI / 180f + spinVelocity;
            state.Step();
            steps++;
            Assert.InRange(Math.Abs(state.Spin - expectedSpin), 0.0, 0.003);
            Assert.InRange(Math.Abs(state.X - expectedX), 0.0, 0.04);
            Assert.InRange(Math.Abs(state.Y - expectedY), 0.0, 0.04);
            // systemAlpha uses emitter time (50): holds at 1 through system t=.8 (age 40), then ->0 at age 50.
            var expectedAlpha = state.Age <= 40 ? 1f : Math.Clamp((1f - (state.Age - 1) / 49f) / 0.2f, 0f, 1f);
            Assert.InRange(Math.Abs(state.Alpha - expectedAlpha), 0.0, 0.002);
            Assert.InRange(Math.Abs(state.SystemNormalizedTime - (steps - 1) / 49f), 0.0, 0.0001);
        }
        Assert.True(hitGround, "seed 7 flag should hit the ground constraint during its 50-tick life");
        Assert.Equal(0f, state.Alpha, 4); // age 50 = system t=1 (last, invisible tick)
        Assert.Equal(1f, state.SystemNormalizedTime, 4);
        Assert.Equal(50, steps);
        Assert.True(state.Expired);
        Assert.Equal(50, state.Age);
        Assert.Equal(50f / 99f, state.NormalizedTime, 4);
    }
}
