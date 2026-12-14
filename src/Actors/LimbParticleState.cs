using System;
using PVZGodotZP.Core;

namespace PVZGodotZP.Actors;

/// <summary>
/// Pure 100 Hz simulation of one original zombie limb particle. The original runs
/// PvzpParticleEmitter::UpdateParticle every board tick: particle fields (gravity, then
/// ground constraint), position += velocity, then spin. The visual node only renders this
/// state, which is what makes the 30/60/144 screenshots share the same tick trajectory.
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

    public float NormalizedTime => Age / (float)Math.Max(1, _definition.DurationTicks - 1);

    /// <summary>systemAlpha: 1 until AlphaHoldUntil, then linearly to 0 at t=1.</summary>
    public float Alpha
    {
        get
        {
            var t = NormalizedTime;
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
        if (Y > _groundY)
        {
            Y = _groundY;
            var reflect = CollisionReflectAt(t);
            var collisionSpin = CollisionSpinAt(t) / 1000f;
            SpinVelocity = VY * collisionSpin;
            VX *= reflect;
            VY *= -reflect;
        }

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
        if (t >= _definition.SpinSpeedStopAt)
            return 0f;
        var fraction = _definition.SpinSpeedStopAt <= 1e-6f ? 1f : 1f - t / _definition.SpinSpeedStopAt;
        return _spinSpeedAtSpawn * fraction;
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
        if (t >= _definition.CollisionSpinStopAt)
            return 0f;
        var fraction = _definition.CollisionSpinStopAt <= 1e-6f ? 1f : 1f - t / _definition.CollisionSpinStopAt;
        return _collisionSpinAtSpawn * fraction;
    }
}