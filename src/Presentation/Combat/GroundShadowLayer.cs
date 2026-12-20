using System;
using System.Collections.Generic;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;

namespace PVZGodotZP.Presentation.Combat;

/// <summary>One ground shadow's source draw-parameter point in world space (X,Y).</summary>
public readonly record struct GroundShadowItem(
    float X,
    float Y,
    float ScaleX,
    float ScaleY,
    GroundShadowKind Kind,
    int CelCol = 0,
    // r92: board row of the shadow owner (-1 = legacy layer-wide item). Row-ordered layers use
    // this to place a zombie/projectile shadow above the same-row graves and below its actor.
    int Row = -1,
    // r113: per-item alpha (1 = unchanged). The zombie wave entrance fade feeds its whole-actor
    // alpha here so the detached ground shadow fades with the body instead of popping in first.
    float Alpha = 1f);

public enum GroundShadowKind
{
    /// <summary>
    /// Zombie::DrawShadow: PvzpDrawImageCenterScaledF(cel, aShadowOffsetX, aShadowOffsetY+92,
    /// aScale) with aScale=mScaleZombie. X/Y are the world draw parameter: state.X/Y stays
    /// logical raw mPos; + visualRootOffset (r42 base +15,-8; r60 Z_05 (9,-19), Z_08 (15,-24))
    /// + actor-local spec offset (Z_01..04 (8,100), Z_06 (14,104), Z_07 (8,100), Z_08 (26,116),
    /// Z_05 (21,111), dancers (4,100) at scale .8). Scale 1: parameter is the drawn top-left.
    /// Other scales: the unscaled 86x36 cel centre stays at parameter+(43,18) and the drawn
    /// top-left is parameter + (43,18)*(1-scale). This kind stays in the r92 row*10 proxy below
    /// every actor/plant (only the r125 projectile kinds moved to their dedicated row*10+1 proxy).
    /// </summary>
    Zombie,
    /// <summary>
    /// Projectile::DrawShadow FUN_0046e8c0: IMAGE_PEA_SHADOWS top-left at (mPosX+3, mShadowY).
    /// mShadowY = GridToPixelY(row)+67 on flat day rows (rowY+67), never the flight Y.
    /// </summary>
    Pea,
    /// <summary>Snow pea: (mPosX-1, mShadowY), scale 1.3 on both axes.</summary>
    SnowPea,
}

/// <summary>Which ground-shadow items a GroundShadowRowLayer is allowed to draw.</summary>
public enum GroundShadowRowFilter
{
    /// <summary>Everything (legacy non-row-ordered layer; also the default of a hand-made proxy).</summary>
    All = 0,
    /// <summary>r92 zombie shadows only: the row*10 proxy below every actor/plant.</summary>
    Zombie = 1,
    /// <summary>r125 projectile shadows only (Pea/SnowPea): the dedicated row*10+1 proxy.</summary>
    Projectile = 2,
}

/// <summary>
/// Board::Draw's RENDER_LAYER_GROUND+3 items: zombie and projectile shadows are drawn
/// independently of the moving actor. The scene bridge installs this controller under
/// EntityRoot (z below EntityLayer) and feeds it world-space anchors; it never uses the
/// projectile's flight height.
///
/// r125 USER-REQUESTED LAYER ORDER (deliberate deviation from the reference):
/// the projectile shadows (PEA / ZOMBIE_PEA, SNOW_PEA and converted FIRE_PEA) must be visible
/// on top of LilyPad. They are therefore drawn by their own GroundShadowRowLayer per row at
/// ZIndex = row*10+1 (ProjectileShadowLayerRules.RowLayerZ), a child of EntityLayer installed
/// before any actor: strictly above every plant slot (row*10), tied in z with same-row zombies
/// and the +1 pool splashes which were all added later to the tree and therefore still paint
/// AFTER (on top of) the shadow. The r92 zombie-shadow RowLayers stay at row*10 and draw only
/// GroundShadowKind.Zombie items, so their order relative to graves (row*10-1), plants and
/// zombies is unchanged. Source PvZ-Portable Board.cpp:6232 places the projectile shadow below
/// plants; the user explicitly wants the opposite here - do not 'restore' the reference order.
/// </summary>
public partial class GroundShadowLayer : Node2D
{
    /// <summary>IMAGE_PLANTSHADOW for zombie ground shadows on ordinary daytime boards.</summary>
    public Texture2D? PlantShadow { get; set; }
    /// <summary>IMAGE_PLANTSHADOW2 selected for zombie shadows when StageIsNight is true.</summary>
    public Texture2D? NightPlantShadow { get; set; }
    /// <summary>Original Board::StageIsNight (project terrain: Night/Fog), supplied by the bridge.</summary>
    public bool StageIsNight { get; set; }
    /// <summary>Active zombie-shadow cel; nights use NightPlantShadow, with day as a missing-asset fallback.</summary>
    public Texture2D? ActiveZombieShadow => StageIsNight && NightPlantShadow is not null ? NightPlantShadow : PlantShadow;
    public Texture2D? PeaShadow { get; set; }
    public Func<IReadOnlyList<GroundShadowItem>>? Source { get; set; }

    // ---- r92 user-requested layer order -------------------------------------------------
    // PvZ-Portable draws zombie/projectile ground shadows at RENDER_LAYER_GROUND (200000) and
    // gravestones at RENDER_LAYER_GRAVE_STONE (301000), i.e. the original shadow is BELOW the
    // tombstone. The user explicitly wants the opposite in this port: zombie shadow above the
    // gravestone, below the actors/plants. Do not silently "restore" this from the reference
    // source without the user asking again.
    //
    // The bridge's actor z for row r is r*10 (plant) / r*10+1 (zombie); graves are r*10-1.
    // There is no free integer between the grave and actor slots, so this controller keeps its
    // legacy name/parent/ZIndex (-3, used by existing probes as a source object) and instead
    // draws through one GroundShadowRowLayer per row placed in the SAME parent as the actors
    // with ZIndex = row*10. Those row layers are added by ActorSceneBridge.Initialize before
    // any actor exists, so the equal-z tree order puts them after the graves (r*10-1) and
    // before the same-row plants (r*10) and zombies (r*10+1). Row=-1 items draw in every row
    // only for non-row-ordered legacy callers (Intro10's isolated pea shadow layer).
    //
    // ---- r125 user-requested projectile shadow order ------------------------------------
    // The RowLayers above keep drawing ONLY zombie shadows. Projectile shadows (Pea/SnowPea
    // items; every projectile with a ground shadow) get their own ProjectileRowLayers at
    // ZIndex = row*10+1, still in EntityLayer: above LilyPad / top plants / ordinary plants
    // (row*10), below the already-later same-z zombies and +1 splashes, below mower/armor/
    // raised Squash/particles, below preview and HUD. Source() and GroundShadowItem are
    // unchanged (both kinds are still listed there) so existing source-reading probes keep
    // their data; only the canvas that draws which kind changed.
    public bool RowOrdered { get; set; }
    public Node2D? RowLayerParent { get; set; }
    private GroundShadowRowLayer[]? _rowLayers;
    private GroundShadowRowLayer[]? _projectileRowLayers;
    /// <summary>r108: ActorState.Row of the off-board SeedChooser street preview zombies
    /// (LevelRuntime SpawnPreviewActors passes row -2). Their shadow items used to be filtered
    /// out by every board-row proxy (item.Row != row), so the previews drew no shadow at all.
    /// This sentinel selects them in their own proxy instead.</summary>
    public const int PreviewRow = -2;
    /// <summary>r108: proxy under EntityLayer that draws ONLY the off-board preview shadows
    /// (row == PreviewRow), below every preview actor. Not part of RowLayers, which stays one
    /// proxy per board row (R92GraveCoinProbe asserts RowLayers.Count == BoardGeometry.MaxRows).</summary>
    public GroundShadowRowLayer? PreviewLayer { get; private set; }
    /// <summary>r92 per-row zombie-shadow draw proxies (empty until _Ready / for legacy non-row-ordered callers).</summary>
    public IReadOnlyList<GroundShadowRowLayer> RowLayers =>
        _rowLayers is null ? Array.Empty<GroundShadowRowLayer>() : _rowLayers;
    /// <summary>r125 per-row projectile-shadow draw proxies at row*10+1 (empty until _Ready / for legacy callers).</summary>
    public IReadOnlyList<GroundShadowRowLayer> ProjectileRowLayers =>
        _projectileRowLayers is null ? Array.Empty<GroundShadowRowLayer>() : _projectileRowLayers;

    public override void _Ready()
    {
        if (RowOrdered)
            InstallRowLayers();
    }

    private void InstallRowLayers()
    {
        if (_rowLayers is not null || RowLayerParent is null)
            return;
        var layers = new GroundShadowRowLayer[BoardGeometry.MaxRows];
        var projectileLayers = new GroundShadowRowLayer[BoardGeometry.MaxRows];
        for (var row = 0; row < layers.Length; row++)
        {
            var layer = new GroundShadowRowLayer
            {
                Name = $"GroundShadowRow_{row}",
                Row = row,
                Owner = this,
                Filter = GroundShadowRowFilter.Zombie,
                ZIndex = row * 10,
            };
            RowLayerParent.AddChild(layer);
            layers[row] = layer;
            // r125: dedicated projectile shadow proxy. Inserted here, together with the zombie
            // proxy and before any actor spawns: at z=row*10+1 its equal-z tie with same-row
            // zombies and +1 pool splashes resolves to shadow first (below them).
            var projectileLayer = new GroundShadowRowLayer
            {
                Name = $"ProjectileShadowRow_{row}",
                Row = row,
                Owner = this,
                Filter = GroundShadowRowFilter.Projectile,
                ZIndex = ProjectileShadowLayerRules.RowLayerZ(row),
            };
            RowLayerParent.AddChild(projectileLayer);
            projectileLayers[row] = projectileLayer;
        }
        _rowLayers = layers;
        _projectileRowLayers = projectileLayers;
        // r108: preview/street shadows. Preview actors use ZIndex = 5 + clamp(y/20, 0, 40) under
        // EntityLayer, so ZIndex 4 keeps every preview shadow below every preview actor (the same
        // original ground-layer-below-body relationship as in-level shadows).
        PreviewLayer = new GroundShadowRowLayer
        {
            Name = "GroundShadowPreviewLayer",
            Row = PreviewRow,
            Owner = this,
            Filter = GroundShadowRowFilter.Zombie,
            ZIndex = 4,
        };
        RowLayerParent.AddChild(PreviewLayer);
    }

    public override void _ExitTree()
    {
        if (_rowLayers is null && _projectileRowLayers is null)
            return;
        if (_rowLayers is not null)
            foreach (var layer in _rowLayers)
                if (layer is not null && GodotObject.IsInstanceValid(layer))
                    layer.QueueFree();
        if (_projectileRowLayers is not null)
            foreach (var layer in _projectileRowLayers)
                if (layer is not null && GodotObject.IsInstanceValid(layer))
                    layer.QueueFree();
        if (PreviewLayer is not null && GodotObject.IsInstanceValid(PreviewLayer))
            PreviewLayer.QueueFree();
        PreviewLayer = null;
        _rowLayers = null;
        _projectileRowLayers = null;
    }

    public override void _Process(double delta)
    {
        _ = delta;
        if (RowOrdered)
        {
            if (_rowLayers is null)
                return;
            foreach (var layer in _rowLayers)
                if (layer is not null && GodotObject.IsInstanceValid(layer))
                    layer.QueueRedraw();
            if (_projectileRowLayers is not null)
                foreach (var layer in _projectileRowLayers)
                    if (layer is not null && GodotObject.IsInstanceValid(layer))
                        layer.QueueRedraw();
            if (PreviewLayer is not null && GodotObject.IsInstanceValid(PreviewLayer))
                PreviewLayer.QueueRedraw();
            return;
        }
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (RowOrdered)
            return; // the row-ordered proxies under RowLayerParent perform the visible draw
        DrawSource(this, -1, GroundShadowRowFilter.All);
    }

    /// <summary>Called by GroundShadowRowLayer._Draw for its board row and filter.</summary>
    public void DrawRow(CanvasItem canvas, int row, GroundShadowRowFilter filter) => DrawSource(canvas, row, filter);

    private static bool IsProjectileKind(GroundShadowKind kind) =>
        kind is GroundShadowKind.Pea or GroundShadowKind.SnowPea;

    private void DrawSource(CanvasItem canvas, int row, GroundShadowRowFilter filter)
    {
        if (Source is null)
            return;
        var zombieShadow = ActiveZombieShadow;
        foreach (var item in Source())
        {
            // r108: row = board row (>=0) -> only that row; PreviewRow -> only off-board preview
            // items; the legacy non-row-ordered -1 call keeps drawing every item.
            if (row >= 0) { if (item.Row != row) continue; }
            else if (row == PreviewRow) { if (item.Row != PreviewRow) continue; }
            // r125: the row*10 zombie proxies and the row*10+1 projectile proxies each draw
            // exactly one kind family; the legacy layer-wide call keeps All.
            var projectileItem = IsProjectileKind(item.Kind);
            if (filter == GroundShadowRowFilter.Zombie && projectileItem) continue;
            if (filter == GroundShadowRowFilter.Projectile && !projectileItem) continue;
            switch (item.Kind)
            {
                case GroundShadowKind.Zombie:
                    if (zombieShadow is null)
                        continue;
                    DrawZombieShadow(canvas, zombieShadow, item);
                    break;
                case GroundShadowKind.Pea:
                case GroundShadowKind.SnowPea:
                    if (PeaShadow is null)
                        continue;
                    DrawPeaCel(canvas, item);
                    break;
            }
        }
    }

    /// <summary>
    /// Zombie::DrawShadow FUN_005340C0 calls PvzpDrawImageCenterScaledF (PvzpCommon.cpp:799-824):
    /// for scale 1 the early DrawImageF path makes (X,Y) the top-left; for any other scale the
    /// matrix translation is the unscaled cel centre (pos+43,18) and the vertices are scaled
    /// ±cel/2, so the drawn top-left is pos + (43,18)*(1-scale). Same root as ActorShadow's
    /// PvzpDrawImageCelCenterScaledF (r60 F11): keeps Z_09/Z_10 (scale .8) centres fixed.
    /// Projectile shadows are drawn by the separate PvzpDrawImageCelScaledF top-left helper.
    /// </summary>
    private void DrawZombieShadow(CanvasItem canvas, Texture2D texture, in GroundShadowItem item)
    {
        var cel = new Vector2(texture.GetWidth(), texture.GetHeight());
        var scale = new Vector2(item.ScaleX, item.ScaleY);
        canvas.DrawTextureRect(texture, new Rect2(ZombieShadowTopLeft(new Vector2(item.X, item.Y), cel, scale), cel * scale), false,
            new Color(1f, 1f, 1f, Mathf.Clamp(item.Alpha, 0f, 1f)));
    }

    /// <summary>PvzpDrawImageCenterScaledF drawn top-left for a source parameter point and cel scale.</summary>
    public static Vector2 ZombieShadowTopLeft(Vector2 param, Vector2 celSize, Vector2 scale)
    {
        var topLeft = ShadowGeometry.CenterScaledTopLeft(param.X, param.Y, celSize.X, celSize.Y, scale.X, scale.Y);
        return new Vector2(topLeft.X, topLeft.Y);
    }

    private void DrawPeaCel(CanvasItem canvas, in GroundShadowItem item)
    {
        // IMAGE_PEA_SHADOWS is a 2-cel strip (0 day, 1 night), 21x9 per cel.
        var celWidth = PeaShadow!.GetWidth() / 2f;
        var celHeight = PeaShadow.GetHeight();
        var celCol = Mathf.Clamp(item.CelCol, 0, 1);
        var size = new Vector2(celWidth, celHeight) * new Vector2(item.ScaleX, item.ScaleY);
        canvas.DrawTextureRectRegion(PeaShadow, new Rect2(new Vector2(item.X, item.Y), size),
            new Rect2(celWidth * celCol, 0f, celWidth, celHeight));
    }
}

/// <summary>r92 per-row draw proxy for GroundShadowLayer. r125: Filter picks zombie (row*10) or projectile (row*10+1).</summary>
public partial class GroundShadowRowLayer : Node2D
{
    public GroundShadowLayer? Owner { get; set; }
    public int Row { get; set; } = -1;
    public GroundShadowRowFilter Filter { get; set; } = GroundShadowRowFilter.All;

    public override void _Draw()
    {
        Owner?.DrawRow(this, Row, Filter);
    }
}
