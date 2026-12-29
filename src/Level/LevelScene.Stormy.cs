using System;
using System.Collections.Generic;
using Godot;
using PVZGodotZP.Core;
using PVZGodotZP.Presentation.Reanim;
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
    /// <summary>DrawRain aBoardOffsetX / complete board mX used on the last 3D draw (probe evidence).</summary>
    public int StormyLastRainBoardOffsetX { get; private set; }
    public float StormyLastRainBoardMx { get; private set; } = float.NaN;
    private readonly Dictionary<int, ReanimPlayer> _rainNodes = new();
    private readonly List<int> _rainDeadKeys = new();
    /// <summary>Live Rain_splash/Rain_circle ReanimPlayer nodes (probe evidence for UpdateRain visuals).</summary>
    public int StormyRainVisualNodeCount => _rainNodes.Count;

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
        // Challenge::Update 1905-1908 + DrawWeather 2777-2784: Raining Seeds renders rain too.
        var weather = _runtime is { IsStormyNight: true } or { RainingSeedsActive: true };
        var visible = weather && _runtime!.Phase is not (LevelPhase.Won or LevelPhase.Lost);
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
        StormyLastRainBoardOffsetX = 0;
        StormyLastRainBoardMx = float.NaN;
        if (_runtime is null || _assets is null)
            return;
        // Challenge::DrawWeather 2777-2784: RAINING_SEEDS draws DrawRain only (no storm night
        // flashes/blackness); Stormy Night draws rain then DrawStormNight.
        if (!_runtime.IsStormyNight && !_runtime.RainingSeedsActive)
            return;
        DrawRain(canvas);
        if (_runtime.IsStormyNight)
            DrawStormNight(canvas);
    }

    /// <summary>
    /// Challenge::DrawRain 2786-2834. Requires Is3DAccelerated (otherwise no rain images at
    /// all). 63 distant tiles (100px, integer offsets, hor 9..1, ver 7..1) then 63 nearby tiles
    /// scaled 1.5x (float offsets, hor 0..8, ver 0..6). Phases use mEffectCounter (runtime.EffectCounter),
     /// NOT mMainCounter. aBoardOffsetX = mBoard.mX/100*-100 uses the complete board mX
     /// (CutScene pan mX=-StageCameraX plus house-entry BoardShiftX; review F2).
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
        var boardMx = StormyNightRules.BoardMx(StageCameraX, _runtime.BoardShiftX);
        var boardOffsetX = StormyNightRules.BoardOffsetX(boardMx);
        StormyLastRainBoardMx = boardMx;
        StormyLastRainBoardOffsetX = boardOffsetX;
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

    /// <summary>
    /// r141 review F-01: render live Challenge::UpdateRain REANIM_RAIN_SPLASH / RAIN_CIRCLE
    /// entries (Rain_splash 8 frames, Rain_circle 19 frames @12 fps from the EN 1.0.0.1051
    /// reanim JSON). They use RENDER_LAYER_GROUND: children of _entityRoot with z=-3
    /// (effective z2), below actors and above the stage, following entityOffset automatically.
    /// The runtime list owns lifetime/frames; nodes are created/removed here like Splash.
    /// </summary>
    private void SyncRainEffectNodes()
    {
        if (_runtime is null) return;
        var states = _runtime.RainEffects;
        if (states.Count == 0 && _rainNodes.Count == 0) return;
        var live = new HashSet<int>();
        var visible = _runtime.Phase is not (LevelPhase.Won or LevelPhase.Lost);
        foreach (var state in states)
        {
            live.Add(state.Serial);
            if (!_rainNodes.TryGetValue(state.Serial, out var player))
            {
                if (_assets is null) continue;
                var definition = _assets.Reanim(state.IsCircle ? "Rain_circle" : "Rain_splash");
                if (definition is null) continue;
                player = new ReanimPlayer
                {
                    Name = $"RainEffect_{state.Serial}",
                    AutoAdvance = false,
                    ZIndex = -3,
                };
                var last = Math.Max(0, definition.TimelineFrames - 1);
                if (!player.ConfigureFrameRange(definition, "rain", 0, last, loop: false, speed: 1f))
                {
                    player.QueueFree();
                    continue;
                }
                player.AutoAdvance = false;
                _entityRoot.AddChild(player);
                _rainNodes[state.Serial] = player;
                GD.Print($"LEVEL rain reanim add {(state.IsCircle ? "Rain_circle" : "Rain_splash")} " +
                         $"serial={state.Serial} x={state.X:F2} y={state.Y:F2} alpha={state.ColorAlpha} " +
                         $"scale={state.ScaleX:F3} frames={definition.TimelineFrames}");
            }
            player.Visible = visible;
            player.Position = new Vector2(state.X, state.Y);
            player.Scale = new Vector2(state.ScaleX, state.ScaleY);
            if (state.ColorAlpha < 255)
                player.SetColorOverride(new Color(1f, 1f, 1f, state.ColorAlpha / 255f), Colors.Black);
            var frames = Math.Max(1, player.Definition?.TimelineFrames ?? (state.IsCircle ? 19 : 8));
            player.SeekFramePosition(Math.Clamp(state.AnimTime, 0f, 0.999999f) * (frames - 1));
        }
        if (_rainNodes.Count != live.Count)
        {
            _rainDeadKeys.Clear();
            foreach (var key in _rainNodes.Keys)
                if (!live.Contains(key)) _rainDeadKeys.Add(key);
            foreach (var key in _rainDeadKeys)
                if (_rainNodes.Remove(key, out var dead) && GodotObject.IsInstanceValid(dead))
                    dead.QueueFree();
        }
    }
}
