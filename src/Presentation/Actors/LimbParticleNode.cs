using System;
using Godot;
using PVZGodotZP.Actors;

namespace PVZGodotZP.Presentation.Actors;

/// <summary>
/// Draws one original zombie limb particle (ZombieHead/ZombieArm). Position, rotation,
/// scale and alpha come from the pure 100 Hz <see cref="LimbParticleState"/>; this node
/// is deliberately not parented to the walking zombie because the original particle
/// does not follow the emitter after launch.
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
    }
    public LimbParticleState? State => _state;
    public bool Finished => _state is null || _state.Expired;

    public void Configure(Texture2D texture, LimbParticleState state)
    {
        _texture = texture;
        _state = state;
        AddToGroup("zombie_limb_particle");
        ZAsRelative = true;
        ApplyTransform();
        QueueRedraw();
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
            var targetAge = Math.Max(1, _tickHost.Tick - _spawnHostTick + 1);
            while (!_state.Expired && _state.Age < targetAge)
                StepTick();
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
        Position = new Vector2(_state.X, _state.Y);
        Rotation = _state.Spin;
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
