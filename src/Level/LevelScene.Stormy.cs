using System;
using Godot;
using PVZGodotZP.Core;
using PVZGodotZP.UI.Menus;

namespace PVZGodotZP.Level;

/// <summary>
/// r141 4-10 Stormy Night presentation: original Board::Draw adds RENDER_ITEM_STORM at
/// RENDER_LAYER_FOG z=3 only when IsStormyNightLevel() (6359-6362), dispatched to
/// Challenge::DrawWeather (2777-2784): DrawRain then DrawStormNight. The storm layer is the
/// same z as FogLayer (LevelLayerZ.Fog=64), created after it, so it paints over the board and
/// BELOW HudLayer (65). DrawStormNight's final DrawUIBottom/DrawTopRightUI are therefore
/// supplied naturally by the independent HUD layer drawn afterwards — the black flash/full-
/// screen black never covers the seed bank or top-right UI. 4-10 has StageHasFog=false: no
/// FogLayer drawing is visible while this storm layer is. All formulas are pure Core rules.
/// </summary>
public partial class LevelScene
{
    private LevelDrawLayer? _stormLayer;
    private string _stormAssetWarning = string.Empty;
    /// <summary>Last DrawRain call tile count (126 when 3D acceleration is on, 0 when off/missing asset). Probe evidence.</summary>
    public int StormyLastRainTileCount { get; private set; }
    /// <summary>Last DrawStormNight branch: 1 flash (with Time/Max), 0 full-black, -1 no draw.</summary>
    public int StormyLastDrawIsFlash { get; private set; } = -1;
    public int StormyLastDrawTime { get; private set; } = -1;
    public int StormyLastDrawMaxAmount { get; private set; } = -1;

    private void EnsureStormyLayer()
    {
        if (_stormLayer != null)
            return;
        _stormLayer = new LevelDrawLayer
        {
            Name = "StormLayer",
            MouseFilter = Control.MouseFilterEnum.Ignore,
            Size = new Vector2(ReferenceWidth, ReferenceHeight),
            ZIndex = LevelLayerZ.Fog,
            DrawAction = DrawStormyWeather,
            Visible = false,
        };
        AddChild(_stormLayer);
    }

    /// <summary>Called from _Process next to QueueFogRedraw (cheap; skips drawing for other levels).</summary>
    private void QueueStormyRedraw()
    {
        if (_stormLayer is null)
            return;
        var stormy = _runtime is { IsStormyNight: true };
        var visible = stormy && _runtime!.Phase is not (LevelPhase.Won or LevelPhase.Lost);
        _stormLayer.Visible = visible;
        if (visible)
        {
            _stormLayer.QueueRedraw();
        }
    }

    /// <summary>Challenge::DrawWeather 2777-2784 (both only for IsStormyNightLevel here).</summary>
    private void DrawStormyWeather(CanvasItem canvas)
    {
        StormyLastRainTileCount = 0;
        StormyLastDrawIsFlash = -1;
        StormyLastDrawTime = -1;
        StormyLastDrawMaxAmount = -1;
        if (_runtime is null || _assets is null || !_runtime.IsStormyNight)
            return;
        DrawRain(canvas);
        DrawStormNight(canvas);
    }

    /// <summary>
    /// Challenge::DrawRain 2786-2834. Requires Is3DAccelerated (otherwise no rain images at
    /// all). 63 distant tiles (100px, integer offsets, hor 9..1, ver 7..1) then 63 nearby tiles
    /// scaled 1.5x (float offsets, hor 0..8, ver 0..6). Phases use mEffectCounter (runtime.EffectCounter),
    /// NOT mMainCounter. aBoardOffsetX = mBoard.mX/100*-100 uses the house-entry board shift.
    /// </summary>
    private void DrawRain(CanvasItem canvas)
    {
        if (!MenuSettings.Acceleration3D)
            return;
        var relative = "images/rain.png";
        var texture = _assets.Texture(relative);
        if (texture == null)
        {
            if (!string.Equals(_stormAssetWarning, relative, StringComparison.Ordinal))
            {
                _stormAssetWarning = relative;
                GD.PushWarning($"LEVEL storm rain texture missing: {relative}");
            }
            return;
        }

        var width = texture.GetWidth();
        var height = texture.GetHeight();
        var boardOffsetX = StormyNightRules.BoardOffsetX(_runtime.BoardShiftX);
        var tiles = StormyNightRules.EnumerateRainTiles(_runtime.EffectCounter, boardOffsetX);
        StormyLastRainTileCount = tiles.Length;
        for (var i = 0; i < tiles.Length; i++)
        {
            var tile = tiles[i];
            canvas.DrawTextureRect(texture,
                new Rect2(tile.X, tile.Y, width * tile.Scale, height * tile.Scale), false, Colors.White);
        }
    }

    /// <summary>
    /// Challenge::DrawStormNight 2836-2865. Dispatch is StormyNightRules.FlashFor; DrawStormFlash
    /// fills the ~fullscreen 2800x2600 rect at (-1000,-1000) with a seeded black alpha plus
    /// a white alpha, otherwise the whole screen is solid black. HUD is a later layer (65).
    /// </summary>
    private void DrawStormNight(CanvasItem canvas)
    {
        var spec = StormyNightRules.FlashFor(_runtime.StormyState, _runtime.StormyStateCounter);
        StormyLastDrawIsFlash = spec.IsFlash ? 1 : 0;
        StormyLastDrawTime = spec.Time;
        StormyLastDrawMaxAmount = spec.MaxAmount;
        var fill = new Rect2(-1000, -1000, 2800, 2600);
        if (!spec.IsFlash)
        {
            canvas.DrawRect(fill, Colors.Black);
            return;
        }
        var colors = StormyNightRules.FlashColors(spec.Time, spec.MaxAmount, _runtime.BattleTick);
        if (colors.DarkAlpha > 0)
            canvas.DrawRect(fill, new Color(0f, 0f, 0f, colors.DarkAlpha / 255f));
        if (colors.WhiteAlpha > 0)
            canvas.DrawRect(fill, new Color(1f, 1f, 1f, colors.WhiteAlpha / 255f));
    }
}
