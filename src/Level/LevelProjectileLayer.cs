using System;
using System.Collections.Generic;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.Presentation.Actors;
using PVZGodotZP.Presentation.Combat;
using PVZGodotZP.Presentation.Reanim;
using PVZGodotZP.UI.Menus;
using PVZGodotZP.UI.Startup;

namespace PVZGodotZP.Level;

/// <summary>投射物池绘制层（挂在 Actor entityRoot 下，随相机移动）。
///
/// r134 (row-banded projectile body): the single global layer at Z=44 (effective 49) was below
/// row5's plant (50/eff55) and zombie (51/eff56). LevelScene now calls <see cref="EnableRowLayers"/>:
/// this node keeps its name, legacy ZIndex 44, Source/Visuals/Texture and Visible semantics as a
/// CONTROLLER (it no longer draws itself), and owns one child "ProjectileLayerRow_{row}" per
/// battle row. Each child is a normal LevelProjectileLayer with RowFilter = row and
/// ZIndex = row*10+2 - 44 (relative to this controller; effective 7,17,27,37,47,57 for rows 0..5).
/// The children read the controller's Source/Visuals/Texture through setters, so old probes that
/// swap _projectileLayer.Source or toggle _projectileLayer.Visible still affect every row; the
/// controller's LastDrawnCount aggregates the row children's counts.
/// A LevelProjectileLayer that is NOT row-layered (r130/r60 probes constructing their own,
/// Intro10Scene's diorama at Z=44) keeps the original single-layer behaviour unchanged.
/// </summary>
public partial class LevelProjectileLayer : Node2D
{
    private Func<IReadOnlyList<BattleProjectile>>? _source;
    private ProjectileVisualCatalog? _visuals;
    private Texture2D? _texture;
    private int _lastDrawnCount;
    private readonly List<LevelProjectileLayer> _rowLayers = new();

    /// <summary>Projectile pool source. Assigning it on a row controller forwards to every row child (old probe compatibility: Source = () =&gt; leaders).</summary>
    public Func<IReadOnlyList<BattleProjectile>>? Source
    {
        get => _source;
        set
        {
            _source = value;
            for (var i = 0; i < _rowLayers.Count; i++) _rowLayers[i]._source = value;
        }
    }

    /// <summary>Legacy/fallback projectile texture (used by Intro10 diorama and missing definitions).</summary>
    public Texture2D? Texture
    {
        get => _texture;
        set
        {
            _texture = value;
            for (var i = 0; i < _rowLayers.Count; i++) _rowLayers[i]._texture = value;
        }
    }

    /// <summary>Generic per-ProjectileDefinition resolver wired by LevelScene. Assignment on the controller forwards to every row child.</summary>
    public ProjectileVisualCatalog? Visuals
    {
        get => _visuals;
        set
        {
            _visuals = value;
            for (var i = 0; i < _rowLayers.Count; i++) _rowLayers[i]._visuals = value;
        }
    }

    /// <summary>r134: when non-null this layer only draws projectiles whose Row equals this value. null = legacy all-rows layer (row controller itself never draws when RowLayered).</summary>
    public int? RowFilter { get; set; }

    /// <summary>r134: true when this node is a row controller (has child row layers and does not draw itself).</summary>
    public bool RowLayered => _rowLayers.Count > 0;

    /// <summary>r134: the ProjectileLayerRow_0..5 child layers of a row controller (empty for legacy single layers).</summary>
    public IReadOnlyList<LevelProjectileLayer> RowLayers => _rowLayers;

    /// <summary>Number of projectile visuals drawn by the last draw: the legacy layer's own count, or the sum of the row children on a row controller (ScaredySporeR61Probe reads this).</summary>
    public int LastDrawnCount
    {
        get
        {
            if (_rowLayers.Count == 0) return _lastDrawnCount;
            var total = 0;
            for (var i = 0; i < _rowLayers.Count; i++) total += _rowLayers[i]._lastDrawnCount;
            return total;
        }
    }

    /// <summary>
    /// r134: turn this layer into the non-drawing row controller and add one drawing child per row:
    /// "ProjectileLayerRow_{row}", RowFilter=row, ZIndex = row*10+2 - this.ZIndex (legacy controller
    /// Z=44 =&gt; children -42,-32,-22,-12,-2,+8; effective 7,17,27,37,47,57 after EntityRoot 5).
    /// Source/Visuals/Texture are shared (by reference and through the forwarding setters).
    /// Idempotent; throws outside 1..BoardGeometry.MaxRows.
    /// </summary>
    public void EnableRowLayers(int rowCount = BoardGeometry.MaxRows)
    {
        if (_rowLayers.Count > 0) return;
        if (rowCount < 1 || rowCount > BoardGeometry.MaxRows)
            throw new ArgumentOutOfRangeException(nameof(rowCount), rowCount, "row count must be 1.." + BoardGeometry.MaxRows);
        var baseZ = ZIndex; // legacy controller Z (44) is kept for old probes; child effective z = baseZ + childZ + EntityRoot 5
        for (var row = 0; row < rowCount; row++)
        {
            var layer = new LevelProjectileLayer
            {
                Name = ProjectileRowLayerRules.RowLayerPrefix + row,
                RowFilter = row,
                ZIndex = ProjectileRowLayerRules.RowLayerZ(row) - baseZ,
                Source = _source,
                Visuals = _visuals,
                Texture = _texture,
            };
            AddChild(layer);
            _rowLayers.Add(layer);
        }
    }

    /// <summary>r134: a row controller redraws its children every frame (LevelScene still calls QueueRedraw on this node once per frame; the legacy single layer is drawn by that call as before).</summary>
    public override void _Process(double delta)
    {
        _ = delta;
        if (_rowLayers.Count == 0)
            return;
        for (var i = 0; i < _rowLayers.Count; i++)
            _rowLayers[i].QueueRedraw();
    }

    public override void _Draw()
    {
        _lastDrawnCount = 0;
        if (_rowLayers.Count > 0) // r134 controller: children draw; never paint all rows at the legacy Z=44
            return;
        if (_source == null)
            return;
        foreach (var projectile in _source())
        {
            // r134: a row child only accepts projectiles of its own row. A projectile has one
            // fixed Row for its lifetime (including a PeaProjectile converted in place to FIRE_PEA).
            if (RowFilter is { } row && !ProjectileRowLayerRules.Draws(row, projectile.Row))
                continue;
            // r116 3-8 FIREBALL: Projectile::Draw 996-998 uses aImage=nullptr; the looping FirePea
            // reanim (LevelScene.SyncFirePeaNodes) is the whole visual, so no static cel is drawn.
            if (projectile.IsFireball)
            {
                _lastDrawnCount++;
                continue;
            }
            var visual = _visuals?.Resolve(projectile.ProjectileId);
            var texture = visual?.Texture ?? _texture;
            var tint = visual?.Tint ?? Colors.White;
            if (texture != null)
            {
                // r60: the projectile subclass owns its draw placement. Pea/Snow: top-left at
                // (X,Y) native size. Puff: static puff1 centered at (X+16,Y+13.5), scaled
                // linearly from .3 to 1 over ages 0..30 (Projectile::Draw PUFF branch).
                var frame = projectile.ResolveDraw(texture.GetWidth(), texture.GetHeight());
                var rotation = projectile.DrawRotationRadians;
                var drawScale = projectile.DrawScale;
                // R107 Projectile.cpp 1052-1063: plain top-left draw is used only when
                // rotation≈0 AND scale≈1. KERNEL's first frame has rotation0 with aScale.95,
                // so it must still use the native-centre transform (avoiding a half-pixel
                // top-left scaling shift).
                if (MathF.Abs(rotation) > 0.000001f || MathF.Abs(drawScale - 1f) > 0.000001f)
                {
                    // W4 P_30 PROJECTILE_STAR: native-centre rotate; KERNEL/BUTTER also use
                    // aScale .95/.8 in the same centre-scale(-rotate) transform.
                    var center = new Vector2(frame.X + frame.Width * 0.5f, frame.Y + frame.Height * 0.5f);
                    DrawSetTransform(center, rotation, new Vector2(drawScale, drawScale));
                    DrawTextureRectRegion(texture,
                        new Rect2(-frame.Width * 0.5f, -frame.Height * 0.5f, frame.Width, frame.Height),
                        new Rect2(0f, 0f, texture.GetWidth(), texture.GetHeight()), tint);
                    DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
                }
                else
                {
                    DrawTextureRectRegion(texture, new Rect2(frame.X, frame.Y, frame.Width * drawScale, frame.Height * drawScale),
                        new Rect2(0f, 0f, texture.GetWidth(), texture.GetHeight()), tint);
                }
            }
            else
                DrawCircle(new Vector2(projectile.X, projectile.Y), 8f, new Color(0.55f, 0.9f, 0.2f));
            _lastDrawnCount++;
        }
    }
}
