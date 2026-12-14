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

    public bool ManualStep { get; set; }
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
        if (ManualStep || _state is null || _state.Expired)
            return;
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