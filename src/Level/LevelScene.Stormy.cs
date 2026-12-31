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
            // 1051 Board::Draw 7654 SetLinearBlend(true) + 3D linear texture stage; Godot's
            // canvas default is Linear too, set it explicitly so the nearby 1.5x sampling is
            // deterministic. Repeat disabled = D3D CLAMP address mode.
            TextureFilter = CanvasItem.TextureFilterEnum.Linear,
            TextureRepeat = CanvasItem.TextureRepeatEnum.Disabled,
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
        // v1.1.5 V115-02: 1051 Board::Draw always adds RENDER_ITEM_STORM (FOG z=3) and
        // DrawWeather draws rain for Raining Seeds/Stormy Night in every scene, including
        // SCENE_AWARD (Won) and SCENE_ZOMBIES_WON/GameOver (Lost). The award/dialog/HUD
        // layers are later tree siblings above it, so keep the weather layer visible.
        _stormLayer.Visible = weather;
        if (weather)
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
        if (_runtime is null)
            return;
        // 1051 Challenge.cpp 3061: 3D acceleration on and no rain while IsBeforePreloading.
        if (!StormyNightRules.RainDrawEnabled(MenuSettings.Acceleration3D, _runtime.IsRainBeforePreloading()))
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
        // 1051 g->mTransX = mBoard->mX. The port's storm layer is positioned at
        // ApplyBoardShift's entityOffset (-StageCameraX + StageShiftFor(BoardShiftX) + shake);
        // use that exact translation as the mBoard->mX equivalent (widescreen remap included).
        var boardMx = _stormLayer?.Position.X ?? 0f;
        var boardOffsetX = StormyNightRules.BoardOffsetX(boardMx);
        StormyLastRainBoardMx = boardMx;
        StormyLastRainBoardOffsetX = boardOffsetX;
        var tiles = StormyNightRules.EnumerateRainTiles(_runtime.EffectCounter, boardOffsetX);
        var extra = WsOffsetX > 0.01f
            ? StormyNightRules.EnumerateRainWideExtraTiles(_runtime.EffectCounter, boardOffsetX)
            : Array.Empty<RainTile>();
        StormyLastRainTileCount = tiles.Length + extra.Length;
        // v1.1.5 V115-02: wide-screen extras are additional lattice columns outside the
        // original 4:3 126-tile list; draw them first so the source 126 keep order/pixels.
        for (var i = 0; i < extra.Length; i++)
            DrawRainTile(canvas, texture, extra[i], width, height);
        for (var i = 0; i < tiles.Length; i++)
            DrawRainTile(canvas, texture, tiles[i], width, height);
    }

    /// <summary>One DrawRain tile: distant 1:1 at its integer source position; nearby 1.5x
    /// linear at its source lattice position too (V115-03 correction: the source D3D7 -0.5 is
    /// pixel-centre compensation, and the original reference frames put the near pattern
    /// origin at 1.5*nearX on screen).</summary>
    private static void DrawRainTile(CanvasItem canvas, Texture2D texture, RainTile tile, int width, int height)
    {
        var pos = StormyNightRules.RainTileDrawPosition(tile);
        canvas.DrawTextureRect(texture,
            new Rect2(pos.X, pos.Y, width * tile.Scale, height * tile.Scale), false, Colors.White);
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
    /// entries (Rain_splash 8 frames, Rain_circle 19 frames @12 fps from the 1.0.0.1051
    /// reanim JSON). The source AddReanimation(..., RENDER_LAYER_GROUND=200000, ...) passes the
    /// raw render order 200000 = row 0 / offset 0; RowBandZ.Ground(0, 0) maps it to local
    /// -12 under _entityRoot (effective -7), i.e. below every GROUND row item/plant/shadow and
    /// above the stage (the old local -3/effective 2 was too high).
    /// The runtime list owns lifetime/frames; nodes are created/removed here like Splash.
    /// </summary>
    private void SyncRainEffectNodes()
    {
        if (_runtime is null) return;
        var states = _runtime.RainEffects;
        if (states.Count == 0 && _rainNodes.Count == 0) return;
        var live = new HashSet<int>();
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
                    ZIndex = StormyNightRules.RainReanimLocalZ,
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
            // EffectSystem::Update/Draw run under the Award and GameOver/House-entry scenes too.
            player.Visible = true;
            player.Position = new Vector2(state.X, state.Y);
            player.Scale = new Vector2(state.ScaleX, state.ScaleY);
            if (state.ColorAlpha < 255)
                player.SetColorOverride(new Color(1f, 1f, 1f, state.ColorAlpha / 255f), Colors.Black);
            var frames = Math.Max(1, player.Definition?.TimelineFrames ??
                (state.IsCircle ? StormyNightRules.RainCircleFrames : StormyNightRules.RainSplashFrames));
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
