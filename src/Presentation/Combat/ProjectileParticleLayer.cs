using System;
using System.Collections.Generic;
using Godot;
using PVZGodotZP.Actors;

namespace PVZGodotZP.Presentation.Combat;

/// <summary>
/// Draws ProjectileParticleSystem.RenderItems with the original particle cels.
/// The layer queues itself every frame, so LevelScene only has to install it once.
/// Render order: source Projectile 305000 -> impact particle 305001; our projectile
/// layer is Z=44 below EntityRoot(5), so 45 is the matching "projectile + 1".
/// </summary>
public sealed partial class ProjectileParticleLayer : Node2D
{
    public Func<IReadOnlyList<ProjectileParticleSprite>>? Source { get; set; }
    public Func<string, Texture2D?>? TextureResolver { get; set; }

    private readonly Dictionary<string, Texture2D?> _textures = new(StringComparer.OrdinalIgnoreCase);
    private bool _warnedMissingResolver;

    public override void _Process(double delta)
    {
        _ = delta;
        if (Source is not null)
            QueueRedraw();
    }

    public override void _Draw()
    {
        if (Source is null)
            return;
        foreach (var particle in Source())
        {
            var texture = Resolve(particle.Texture);
            if (texture is null)
                continue;
            DrawSetTransform(new Vector2(particle.X, particle.Y), particle.Rotation,
                new Vector2(particle.Scale, particle.Scale));
            DrawTextureRectRegion(texture,
                new Rect2(-particle.CelWidth * 0.5f, -particle.CelHeight * 0.5f,
                    particle.CelWidth, particle.CelHeight),
                new Rect2(particle.CelX, particle.CelY, particle.CelWidth, particle.CelHeight),
                new Color(1f, 1f, 1f, Math.Clamp(particle.Alpha, 0f, 1f)));
        }

        DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
    }

    private Texture2D? Resolve(string relative)
    {
        if (_textures.TryGetValue(relative, out var cached))
            return cached;
        Texture2D? texture = null;
        if (TextureResolver is null)
        {
            if (!_warnedMissingResolver)
            {
                _warnedMissingResolver = true;
                GD.PushWarning("ProjectileParticleLayer: TextureResolver is not set");
            }
        }
        else
        {
            texture = TextureResolver(relative);
            if (texture is null)
                GD.PushWarning($"ProjectileParticleLayer: missing particle texture '{relative}'");
        }

        _textures[relative] = texture;
        return texture;
    }
}

/// <summary>One-call LevelScene wiring: installs the original impact-particle draw layer.</summary>
public static class ProjectileParticleLayerInstaller
{
    public const int ParticleRenderOrder = 45;

    public static ProjectileParticleLayer Install(
        Node2D parent,
        Func<string, Texture2D?> textureResolver,
        Func<IReadOnlyList<ProjectileParticleSprite>> source,
        int zIndex = ParticleRenderOrder)
    {
        ArgumentNullException.ThrowIfNull(parent);
        var layer = new ProjectileParticleLayer
        {
            Name = "ProjectileParticles",
            ZIndex = zIndex,
            TextureResolver = textureResolver,
            Source = source,
        };
        parent.AddChild(layer);
        return layer;
    }
}
