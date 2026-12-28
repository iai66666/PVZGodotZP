using System;
using PVZGodotZP.Core;

namespace PVZGodotZP.Actors;

/// <summary>
/// Pure 100 Hz simulation of one original zombie limb particle. The original runs
/// PvzpParticleEmitter::UpdateParticle every board tick: particle fields (gravity, then
/// ground constraint), position += velocity, then spin. The visual node only renders this
/// state, which is what makes the 30/60/144 screenshots share the same tick trajectory.
/// r105: X/Y are in the stage content/world coordinate space (the actor layer's local
/// coordinates: Actor.State.X/Y). They are NOT canvas/viewport-global: the widescreen
/// 16:9 content-root offset (133,0) must never be baked into these values or the particle
/// receives it twice on the next tick.
///
/// Evidence: particles/ZombieHead.xml.compiled and ZombieArm.xml.compiled (EN 1.0.0.1051),
/// cross-checked against PvZ-Portable PvzpParticle.cpp (GOTY source; not an original address).
/// </summary>
public sealed class LimbParticleState
{
    private readonly LimbParticleDefinition _definition;
    private readonly float _groundY;
    private readonly float _spinSpeedAtSpawn;
    private readonly float _collisionSpinAtSpawn;
    private float _lastSpinAngleDegrees;

    private LimbParticleState(LimbParticleDefinition definition, float x, float y, float groundY,
        float vx, float vy, float spinSpeedAtSpawn, float collisionSpinAtSpawn)
    {
        _definition = definition;
        X = x;
        Y = y;
        VX = vx;
        VY = vy;
        _groundY = groundY;
        _spinSpeedAtSpawn = spinSpeedAtSpawn;
        _collisionSpinAtSpawn = collisionSpinAtSpawn;
    }

    public float X { get; private set; }
    public float Y { get; private set; }
    public float VX { get; private set; }
    public float VY { get; private set; }
    /// <summary>
    /// Reanimation-space spin in radians, matching PvzpParticle::mSpinPosition. The original
    /// particle matrix uses m00=cos(rad), m01=+sin(rad), m10=-sin(rad), m11=cos(rad); in
    /// Godot's y-down space that is Node2D rotation <c>-Spin</c> (clockwise-positive).
    /// </summary>
    public float Spin { get; private set; }
    /// <summary>Rotation to assign to a Godot Node2D drawing the original texture upright.</summary>
    public float GodotRotation => -Spin;
    public float SpinVelocity { get; private set; }
    public int Age { get; private set; }

    public LimbParticleDefinition Definition => _definition;
    public bool Expired => Age >= _definition.DurationTicks;
    public float Scale => _definition.Scale;

    /// <summary>ParticleDuration track: 100 for ZombieFlag even though the emitter lifetime (DurationTicks) is 50.</summary>
    public int TrackDurationTicks => _definition.ParticleDurationTicks > 0
        ? _definition.ParticleDurationTicks
        : _definition.DurationTicks;

    public float NormalizedTime => Age / (float)Math.Max(1, TrackDurationTicks - 1);

    /// <summary>
    /// Emitter-time normalization for system tracks (systemAlpha): systemAge / (systemDuration-1).
    /// State Age is post-update (1 on the spawn tick, when the original mSystemAge is 0).
    /// ZombieFlag: systemDuration 50 / ParticleDuration 100, so alpha holds until age 40 then
    /// fades to 0 at age 50 while particle-time spin still runs over 99 intervals. Legacy
    /// head/arm particles (ParticleDurationTicks=0) keep their previously accepted Age/N
    /// alpha ramp.
    /// </summary>
    public float SystemNormalizedTime =>
        _definition.ParticleDurationTicks > 0
            ? Math.Clamp((Age - 1) / (float)Math.Max(1, _definition.DurationTicks - 1), 0f, 1f)
            : NormalizedTime;

    /// <summary>systemAlpha: 1 until AlphaHoldUntil, then linearly to 0 at system t=1.</summary>
    public float Alpha
    {
        get
        {
            var t = SystemNormalizedTime;
            if (t <= _definition.AlphaHoldUntil)
                return 1f;
            var span = Math.Max(1e-6f, 1f - _definition.AlphaHoldUntil);
            return Math.Clamp((1f - t) / span, 0f, 1f);
        }
    }

    /// <summary>
    /// Spawn one particle at the original emitter origin. The random values are the
    /// original launch angle and the per-particle spin/collision interpolation, taken
    /// from the board RNG so the same seed yields the same trajectory at any render FPS.
    /// </summary>
    public static LimbParticleState Spawn(LimbParticleDefinition definition, float x, float y, Mt19937 rng)
    {
        ArgumentNullException.ThrowIfNull(definition);
        ArgumentNullException.ThrowIfNull(rng);

        var angleDegrees = definition.LaunchAngleMin +
                           (float)rng.NextFloatRange(Math.Max(0f, definition.LaunchAngleMax - definition.LaunchAngleMin));
        var angle = angleDegrees * MathF.PI / 180f;
        var speed = definition.LaunchSpeed;
        var vx = MathF.Sin(angle) * speed;
        var vy = MathF.Cos(angle) * speed;

        var spinRandom = (float)rng.NextFloatRange(1f);
        var spinSpeed = definition.SpinSpeedMin + (definition.SpinSpeedMax - definition.SpinSpeedMin) * spinRandom;

        var collisionRandom = (float)rng.NextFloatRange(1f);
        var collisionSpin = definition.CollisionSpinMin +
                            (definition.CollisionSpinMax - definition.CollisionSpinMin) * collisionRandom;

        // Original: particle position = systemCenter + emitterOffset; FIELD_GROUND_CONSTRAINT
        // compares against systemCenter.y + y (the emitter origin, not the offset position).
        var startX = x + definition.EmitterOffsetX;
        var startY = y + definition.EmitterOffsetY;
        var groundY = y + definition.GroundOffsetY;
        return new LimbParticleState(definition, startX, startY, groundY, vx, vy, spinSpeed, collisionSpin);
    }

    /// <summary>One original 100 Hz particle update.</summary>
    public void Step()
    {
        if (Expired)
            return;

        var t = NormalizedTime;

        // FIELD_ACCELERATION (fieldType 2): velocity += 0.01 * y.
        VY += _definition.GravityPerTick;

        // FIELD_GROUND_CONSTRAINT (fieldType 8) is applied before position += velocity.
        if (_definition.GroundConstraint && Y > _groundY)
        {
            Y = _groundY;
            var reflect = CollisionReflectAt(t);
            var collisionSpin = CollisionSpinAt(t) / 1000f;
            SpinVelocity = VY * collisionSpin;
            VX *= reflect;
            VY *= -reflect;
        }

        // FIELD_VELOCITY (fieldType 5): direct position drift, evaluated after the
        // acceleration + ground-constraint fields in source array order, before the final
        // position += mVelocity. EN 1051 ZombieFlag x=100 => +1.0 px/tick constant drift;
        // it is not part of mVelocity so collision reflection does not scale it.
        X += _definition.DriftPerTickX;
        Y += _definition.DriftPerTickY;

        X += VX;
        Y += VY;

        // PvzpParticle::UpdateParticle:
        //   mSpinPosition += DEG_TO_RAD(spinSpeed * 0.01 + spinAngle - lastSpinAngle)
        //                    + mSpinVelocity
        // FloatTrackEvaluateFromLastTime(lastTime=-1) is 0, so the first update applies the
        // constant particleSpinAngle once (MoweredZombieArm: -90 degrees); later updates
        // apply its delta (zero for a constant track). Mower head/other particles default 0.
        var spinAngle = _definition.SpinAngleDegrees;
        var spinAngleDelta = spinAngle - _lastSpinAngleDegrees;
        _lastSpinAngleDegrees = spinAngle;
        var spinSpeed = SpinSpeedAt(t) * 0.01f;
        Spin += (spinSpeed + spinAngleDelta) * MathF.PI / 180f + SpinVelocity;

        Age++;
    }

    private float SpinSpeedAt(float t)
    {
        // Source particleSpinSpeed track: spawn speed at t=0 and a linearly interpolated
        // final value at StopAt. Normal limbs end at 0 (EndFactor=0); ZombieFlag's
        // -200..-600 → -100..-300 track ends at exactly 0.5 × its own sampled speed.
        var stopAt = _definition.SpinSpeedStopAt;
        var endFactor = _definition.SpinSpeedEndFactor;
        if (t >= stopAt)
            return _spinSpeedAtSpawn * endFactor;
        var fraction = stopAt <= 1e-6f ? 1f : t / stopAt;
        return _spinSpeedAtSpawn * (1f + (endFactor - 1f) * fraction);
    }

    private float CollisionReflectAt(float t)
    {
        if (t <= _definition.CollisionReflectFadeStart)
            return _definition.CollisionReflect;
        if (t >= _definition.CollisionReflectStopAt)
            return 0f;
        var span = Math.Max(1e-6f, _definition.CollisionReflectStopAt - _definition.CollisionReflectFadeStart);
        var fraction = 1f - (t - _definition.CollisionReflectFadeStart) / span;
        return _definition.CollisionReflect * fraction;
    }

    private float CollisionSpinAt(float t)
    {
        var stopAt = _definition.CollisionSpinStopAt;
        var endFactor = _definition.CollisionSpinEndFactor;
        if (stopAt <= 1e-6f)
            return _collisionSpinAtSpawn * endFactor;
        var progress = Math.Clamp(t / stopAt, 0f, 1f);
        return _collisionSpinAtSpawn * (1f + (endFactor - 1f) * progress);
    }
}
