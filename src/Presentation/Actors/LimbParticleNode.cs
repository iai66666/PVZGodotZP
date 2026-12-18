using System;
using Godot;
using PVZGodotZP.Actors;

namespace PVZGodotZP.Presentation.Actors;

/// <summary>
/// Draws one original zombie limb particle (ZombieHead/ZombieArm). Position, rotation,
/// scale and alpha come from the pure 100 Hz <see cref="LimbParticleState"/>; this node
/// is deliberately not parented to the walking zombie because the original particle
/// does not follow the emitter after launch.
/// r105: LimbParticleState.X/Y (and therefore Position) are STAGE-WORLD coordinates:
/// the actor layer's local space, identical to Actor.State.X/Y / Actor.Position. They are
/// not viewport-global screen pixels. Do not feed Sprite.ToGlobal() values into Spawn()
/// nor write GlobalPosition from them: at 16:9 the content root is offset (133,0) and
/// doing so shifted the detached limb by +133 px after the first 100 Hz step.
/// </summary>
public partial class LimbParticleNode : Node2D
{
    private Texture2D? _texture;
    private LimbParticleState? _state;
    private double _accumulator;
    private IActorHost? _tickHost;
    private int _spawnHostTick;
    private bool _frozen;

    public bool ManualStep { get; set; }
    public bool IsFrozen => _frozen;

    /// <summary>House-entry freeze (source particles update only when scene==3):
    /// stops the _Process tick sampling/accumulator without losing state. Explicit
    /// StepTick from a cutscene remains available.</summary>
    public void SetFrozen(bool frozen)
    {
        if (_frozen == frozen)
            return;
        _frozen = frozen;
        SetProcess(!frozen);
    }

    /// <summary>
    /// Mower DropHead/DropArm particles outlive the zombie (DieWithLoot removes it on the
    /// same tick). The original particles live in the app particle system and step once per
    /// 100 Hz board tick; mirror that by sampling the host's Tick in _Process so the
    /// trajectory stays tied to the simulation cursor rather than render delta.
    /// </summary>
    public void ConfigureTickDriven(IActorHost host, int spawnHostTick)
    {
        _tickHost = host;
        _spawnHostTick = spawnHostTick;
        ManualStep = false;
        // r10: PvzpParticleEmitter::SpawnParticle ends with UpdateParticle(aParticle)
        // (PvzpParticle.cpp:468), so the original's very first rendered frame is already
        // age 1 with launch speed, gravity and particleSpinAngle applied. Godot does not
        // call _Process on a node added during the current frame's process pass; without
        // this explicit spawn update the head/arm are shown once at the raw emitter
        // centre, upright and stationary (looks like the zombie is still there).
        if (_state is { Expired: false, Age: 0 })
            StepTick();
    }
    public LimbParticleState? State => _state;
    public bool Finished => _state is null || _state.Expired;

    /// <summary>
    /// Transfer an actor-owned manual particle to the host 100 Hz clock when its owner is
    /// removed (e.g. DieNoLoot). The original particle lives in the app particle system,
    /// not under the zombie, and keeps stepping until its own DurationTicks expires. Preserve
    /// the already-applied age by back-dating the virtual spawn tick so the next SyncToHostTick
    /// takes exactly one more step; without this the sibling node was never advanced again
    /// and stayed on screen forever after its owner was freed.
    /// </summary>
    public void ContinueAsTickDriven(IActorHost host, int nowHostTick)
    {
        ArgumentNullException.ThrowIfNull(host);
        if (_state is null || _state.Expired)
        {
            QueueFree();
            return;
        }
        _tickHost = host;
        // Age N (N >= 1) at the end of tick T maps to spawnHostTick = T - N + 1, so
        // SyncToHostTick(T) computes targetAge == N and does not double-step. Age 0 gets
        // its original immediate SpawnParticle update now (targetAge 1).
        _spawnHostTick = nowHostTick - Math.Max(0, _state.Age - 1);
        ManualStep = false;
        if (_state.Age == 0)
            SyncToHostTick(nowHostTick);
    }

    public void Configure(Texture2D texture, LimbParticleState state)
    {
        _texture = texture;
        _state = state;
        AddToGroup("zombie_limb_particle");
        ZAsRelative = true;
        ApplyTransform();
        QueueRedraw();
    }

    /// <summary>
    /// Bring this tick-driven particle up to the original's state after the given host
    /// tick: age = hostTick - spawnHostTick + 1. Called once per Bridge.Tick as well as
    /// from _Process so a particle created during the tick (or when several 100 Hz ticks
    /// execute inside one rendered frame) never lags behind the simulation until the next
    /// render frame.
    /// </summary>
    public void SyncToHostTick(int nowHostTick)
    {
        if (ManualStep || _state is null || _tickHost is null)
            return;
        var targetAge = Math.Max(1, nowHostTick - _spawnHostTick + 1);
        while (!_state.Expired && _state.Age < targetAge)
            StepTick();
    }

    public void StepTick()
    {
        if (_state is null || _state.Expired)
        {
            QueueFree();
            return;
        }

        _state.Step();
        ApplyTransform();
        QueueRedraw();
        if (_state.Expired)
            QueueFree();
    }

    public override void _Process(double delta)
    {
        if (_frozen)
            return;
        if (ManualStep || _state is null || _state.Expired)
            return;
        if (_tickHost is not null)
        {
            // SpawnParticle -> UpdateParticle runs once on the spawn tick; afterwards one
            // step per 100 Hz host tick. Render FPS only decides when we sample the age.
            SyncToHostTick(_tickHost.Tick);
            return;
        }
        _accumulator += delta * 100d;
        var steps = (int)Math.Floor(_accumulator);
        _accumulator -= steps;
        for (var i = 0; i < steps && _state is { Expired: false }; i++)
            StepTick();
    }

    private void ApplyTransform()
    {
        if (_state is null)
            return;
        // r105: state coordinates are stage-world == this node's parent-layer local space.
        Position = new Vector2(_state.X, _state.Y);
        // PvzpScaleRotateTransformMatrix uses m01=+sin, m10=-sin: original mSpinPosition
        // radians are mathematically opposite to Godot's clockwise Node2D.Rotation.
        Rotation = _state.GodotRotation;
        Scale = new Vector2(_state.Scale, _state.Scale);
    }

    public override void _Draw()
    {
        if (_texture is null || _state is null || _state.Expired)
            return;
        var size = _texture.GetSize();
        var destination = new Rect2(-size.X * 0.5f, -size.Y * 0.5f, size.X, size.Y);
        DrawTextureRect(_texture, destination, false, new Color(1f, 1f, 1f, _state.Alpha));
    }
}
