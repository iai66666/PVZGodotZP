using System;
using System.Collections.Generic;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;

namespace PVZGodotZP.Presentation.Combat;

/// <summary>
/// Draws one ProjectileParticleSystem.RenderItems stream with the original particle cels.
/// The layer queues itself while matching items are alive, so LevelScene only has to install it once.
///
/// r131 (row-banded hit particles): LevelScene installs one "ProjectileParticlesRow_{row}" child of
/// EntityLayer per row (see ProjectileParticleLayerInstaller.InstallRowLayers), with
/// RowFilter = row and ZIndex = ProjectileParticleLayerRules.RowLayerZ(row) = row*10+2.
/// Every sprite carries the hit row (ProjectileParticleSprite.Row = projectile.Row), so row5's
/// PEA / SNOW_PEA / PUFF splats now paint above row5's plant (50) and zombie (51) instead of
/// being hidden by the old global layer at relative 45 (effective 50). A row layer can never draw
/// another row's sprite: no cross-row bleed and the next row's actors stay above.
///
/// RowFilter == null keeps the legacy "draw every item" behaviour for hand-built single layers
/// (ProjectileParticleLayerInstaller.Install, z=45) and for the PARTICLE_PLANTING layers
/// (PlantingParticles / PoolPlantingParticles), whose items are top-layer planting dirt and are
/// not part of the hit-particle row bands.
/// </summary>
public sealed partial class ProjectileParticleLayer : Node2D
{
    public Func<IReadOnlyList<ProjectileParticleSprite>>? Source { get; set; }
    public Func<string, Texture2D?>? TextureResolver { get; set; }

    /// <summary>r131: when set, only sprites whose Row equals this value are drawn. null = legacy all-rows layer.</summary>
    public int? RowFilter { get; set; }
    /// <summary>R56: optional sprite predicate (Bungee-attached hit particles are routed to their own dynamic layer, not normal row layers).</summary>
    public Func<ProjectileParticleSprite, bool>? SpriteFilter { get; set; }

    private readonly Dictionary<string, Texture2D?> _textures = new(StringComparer.OrdinalIgnoreCase);
    private bool _warnedMissingResolver;
    private bool _drewItemsLastDraw;

    public override void _Process(double delta)
    {
        _ = delta;
        if (Source is null)
            return;
        // r131: only the layer(s) that actually own live sprites redraw. When the last matching
        // sprite disappears, one final redraw clears the canvas and the layer then goes idle.
        if (!_drewItemsLastDraw && !HasMatchingItem(Source()))
            return;
        QueueRedraw();
    }

    private bool HasMatchingItem(IReadOnlyList<ProjectileParticleSprite> items)
    {
        for (var i = 0; i < items.Count; i++)
        {
            if ((RowFilter is not { } row || ProjectileParticleLayerRules.Draws(row, items[i].Row)) &&
                (SpriteFilter is null || SpriteFilter(items[i])))
                return true;
        }
        return false;
    }

    public override void _Draw()
    {
        _drewItemsLastDraw = false;
        if (Source is null)
            return;
        foreach (var particle in Source())
        {
            if (RowFilter is { } row && !ProjectileParticleLayerRules.Draws(row, particle.Row))
                continue;
            if (SpriteFilter is not null && !SpriteFilter(particle))
                continue;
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
            _drewItemsLastDraw = true;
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

/// <summary>One-call LevelScene wiring for the original impact-particle draw layers.</summary>
public static class ProjectileParticleLayerInstaller
{
    /// <summary>Legacy single all-rows layer: EntityRoot-relative ZIndex 45 (effective 50). Kept for existing callers/tests; LevelScene uses the per-row layers below since r131.</summary>
    public const int ParticleRenderOrder = 45;
    public const string LegacyLayerName = "ProjectileParticles";
    public const string RowLayerPrefix = "ProjectileParticlesRow_";

    /// <summary>Legacy one-layer installer (all rows, relative Z=45 by default). Unchanged for legacy callers; not used by LevelScene since r131.</summary>
    public static ProjectileParticleLayer Install(
        Node2D parent,
        Func<string, Texture2D?> textureResolver,
        Func<IReadOnlyList<ProjectileParticleSprite>> source,
        int zIndex = ParticleRenderOrder)
    {
        ArgumentNullException.ThrowIfNull(parent);
        var layer = new ProjectileParticleLayer
        {
            Name = LegacyLayerName,
            ZIndex = zIndex,
            TextureResolver = textureResolver,
            Source = source,
        };
        parent.AddChild(layer);
        return layer;
    }

    /// <summary>
    /// r131: install one hit-particle layer per battle row: ProjectileParticlesRow_0..5 as direct
    /// children of <paramref name="rowLayerParent"/> (LevelScene passes _entityLayer during
    /// EnsureLayers, BEFORE the runtime/bridge creates any actor), each with
    /// ZIndex = row*10+2 and RowFilter = row. Equal-z items that must stay above the splat
    /// (mower, mower/dolphin splash, armor drop / limb particles) are created later in tree
    /// order and therefore still draw on top (see ProjectileParticleLayerRules).
    /// </summary>
    public static ProjectileParticleLayer[] InstallRowLayers(
        Node2D rowLayerParent,
        Func<string, Texture2D?> textureResolver,
        Func<IReadOnlyList<ProjectileParticleSprite>> source,
        int rowCount = BoardGeometry.MaxRows)
    {
        ArgumentNullException.ThrowIfNull(rowLayerParent);
        if (rowCount < 1 || rowCount > BoardGeometry.MaxRows)
            throw new ArgumentOutOfRangeException(nameof(rowCount), rowCount, "row count must be 1.." + BoardGeometry.MaxRows);
        var layers = new ProjectileParticleLayer[rowCount];
        for (var row = 0; row < rowCount; row++)
        {
            var layer = new ProjectileParticleLayer
            {
                Name = RowLayerPrefix + row,
                ZIndex = ProjectileParticleLayerRules.RowLayerZ(row),
                RowFilter = row,
                TextureResolver = textureResolver,
                Source = source,
            };
            rowLayerParent.AddChild(layer);
            layers[row] = layer;
        }
        return layers;
    }
}
