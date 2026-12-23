using Godot;
using PVZGodotZP.Core;
using PVZGodotZP.UI.Menus;

namespace PVZGodotZP.Level;

/// <summary>
/// r141 fog presentation: original Board::DrawFog 7400-7446, rendered in the RENDER_LAYER_FOG
/// slot (LevelLayerZ.Fog = 64, a later sibling of PlantPreviewLayer at the same z; below HUD 65).
/// All geometry is stage-absolute (x*80 + mFogOffset - 15, y*85 + 20) and is translated by the
/// same root offset as EntityRoot (-StageCameraX + BoardShift + shake), so 16:9 only changes the
/// content-root display offset - never any fog coordinate/opacity/timing (no viewport pixels).
/// Formula/color/cel logic is the pure Core.FogRules; this file only issues the draw commands.
/// </summary>
public partial class LevelScene
{
    private LevelDrawLayer? _fogLayer;
    private string _fogAssetWarning = string.Empty;
    // r141 F1 presentation instrumentation (no gameplay reads): copies drawn for the last fog
    // column and the content-local right edge those copies cover on the latest DrawFog.
    private int _lastFogRightCopyCount;
    private float _lastFogCoveredRightX;

    /// <summary>Creates the single fog layer once (after PlantPreviewLayer: same z, later tree order).</summary>
    private void EnsureFogLayer()
    {
        if (_fogLayer != null)
            return;
        _fogLayer = new LevelDrawLayer
        {
            Name = "FogLayer",
            MouseFilter = Control.MouseFilterEnum.Ignore,
            Size = new Vector2(ReferenceWidth, ReferenceHeight),
            ZIndex = LevelLayerZ.Fog,
            DrawAction = DrawFog,
        };
        AddChild(_fogLayer);
    }

    /// <summary>Called from _Process next to the other board layers (cheap; skips drawing when no fog).</summary>
    private void QueueFogRedraw()
    {
        if (_fogLayer is null)
            return;
        var hasFog = _runtime is { StageHasFog: true };
        _fogLayer.Visible = hasFog;
        if (hasFog)
            _fogLayer.QueueRedraw();
    }

    /// <summary>
    /// Board::DrawFog. mMainCounter is the runtime BattleTick (increments once per 100 Hz playing
    /// tick, stays 0 through the cutscene: same phase as the original mMainCounter).
    /// </summary>
    private void DrawFog(CanvasItem canvas)
    {
        if (_runtime == null || _assets == null || !_runtime.StageHasFog)
            return;
        var is3D = MenuSettings.Acceleration3D;
        var relative = is3D ? "images/fog.jpg" : "images/fog_software.png";
        var texture = _assets.Texture(relative);
        if (texture == null)
        {
            if (!string.Equals(_fogAssetWarning, relative, StringComparison.Ordinal))
            {
                _fogAssetWarning = relative;
                GD.PushWarning($"LEVEL fog texture missing: {relative}");
            }
            return;
        }

        var mainCounter = _runtime.BattleTick;
        var offset = _runtime.FogOffset;
        var left = _runtime.FogLeftColumn;
        var (celWidth, celHeight) = FogRules.CelSize(is3D);
        // r141 F1: at 16:9 the centered 800 content root exposes extra world to the right
        // (WsSpan().End.X=933.33 at 1280x720). This is a render-only coverage edge in the fog
        // layer's local (stage) coordinates: content-local visible right edge minus the layer's
        // own content-root translation (same entityOffset as EntityRoot: -camera + shift + shake).
        // 4:3 never enters this branch: its original Board::DrawFog draw list (one x==8 +80
        // copy) is unchanged; the extra copies never touch runtime state, opacity or timing.
        var span = WsSpan();
        _lastFogRightCopyCount = 0;
        _lastFogCoveredRightX = 0f;
        var extendForWide = span.End.X > ReferenceWidth + 0.01f;
        var visibleRightLocal = span.End.X - (_fogLayer?.Position.X ?? 0f);
        for (var x = left; x < FogRules.Columns; x++)
        {
            for (var y = 0; y < FogRules.FogRows; y++)
            {
                var opacity = _runtime.FogOpacityAt(x, y);
                if (opacity == 0)
                    continue;
                var look = _runtime.GridCelLookAt(x, y);
                var cel = FogRules.DrawCel(x, y, look, opacity, offset, mainCounter, is3D);
                DrawFogCel(canvas, texture, cel, celWidth, celHeight);
                if (FogRules.HasExtraRightCopy(x))
                {
                    // Copy #1 is the original Board::DrawFog x==8 +80 duplicate. In widescreen,
                    // continue the same cel/tint at +160, +240 ... until the visible content
                    // right edge is covered (RightColumnCopyCount: 2 for both fog atlases at
                    // 1280x720; the same rule scales with the actual visible span).
                    var copies = extendForWide
                        ? FogRules.RightColumnCopyCount(cel.X, celWidth, visibleRightLocal)
                        : 1;
                    for (var copyIndex = 1; copyIndex <= copies; copyIndex++)
                    {
                        var copy = FogRules.DrawCel(x, y, look, opacity, offset, mainCounter, is3D,
                            duplicate: true, rightCopyIndex: copyIndex);
                        DrawFogCel(canvas, texture, copy, celWidth, celHeight);
                    }
                    _lastFogRightCopyCount = copies;
                    _lastFogCoveredRightX = FogRules.RightColumnCoveredRight(cel.X, celWidth, copies);
                }
            }
        }
    }

    private static void DrawFogCel(CanvasItem canvas, Texture2D texture, FogRules.FogCelDraw cel,
        int celWidth, int celHeight)
    {
        var source = new Rect2(cel.CelColumn * celWidth, 0f, celWidth, celHeight);
        var destination = new Rect2(cel.X, cel.Y, celWidth, celHeight);
        var tint = new Color(cel.Red / 255f, cel.Green / 255f, cel.Blue / 255f, cel.Alpha / 255f);
        canvas.DrawTextureRectRegion(texture, destination, source, tint);
    }
}