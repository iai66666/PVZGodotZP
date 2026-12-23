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
                    var copy = FogRules.DrawCel(x, y, look, opacity, offset, mainCounter, is3D, duplicate: true);
                    DrawFogCel(canvas, texture, copy, celWidth, celHeight);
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