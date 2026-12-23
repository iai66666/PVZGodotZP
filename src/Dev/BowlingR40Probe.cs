using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Threading.Tasks;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.Level;
using PVZGodotZP.Presentation.Reanim;
using PVZGodotZP.UI.Audio;

namespace PVZGodotZP.Dev;

/// <summary>
/// r40 Wall-nut Bowling acceptance probe (source-r40-ui §3/§4). Boots the real LevelScene
/// for 1-5 with a temporary profile and drives real input / runtime ticks:
///   * data & music: 1-5 battle tune is Loonboon (mainmusic order 0xA6); r67 Dave first-run uses
///     the crazy_dave preview theme (from start, loop 0), no ReadySetPlant, and the stripe is
///     revealed by the resume hook (2411), not at Intro start;
///   * stripe: runtime mShowBowlingLine is hidden during the Dave tutorial intro and visible in
///     Battle, drawn at (268,77) 22x502 in the backdrop; pixel-diff proves it is painted in Battle;
///   * cursor: real mouse click on the conveyor WALL_NUT packet -> held plant ghost at
///     mouse+(-35,-60) and translucent planting-cell ghost only on allowed columns 0..2;
///     after forcing an EXPLODE_O_NUT belt card the same real path shows the red-tinted
///     Wallnut anim_idle cached pose and its ghost; real click on column 2 launches;
///   * rolling: SetFramesForLayer("_ground") range 43..55, anim_face kx spin 0..360 via the
///     track matrix, mAnimTime clock rate*0.01/13, per-tick X displacement matches
///     GetTrackVelocity("_ground")* -1 (X+ to the right), including rate-dependent speed;
///   * shadow: 86x36 at root+(-3,+51), layer before every nut body, not rotated.
/// Run (windowed, 800x600 logical):
///   Godot_v4.8-stable_mono_win64_console.exe --path . --resolution 800x600 --fixed-fps 60 --
///     --scene=res://src/Dev/BowlingR40Probe.tscn --r40-out=work/r40-bowling/shots
/// </summary>
public partial class BowlingR40Probe : Node
{
    private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    private string _outDir = "work/r40-bowling/shots";
    private string _profileDir = "work/r40-bowling/profiles";
    private int _checks;
    private int _failures;
    private int _captures;
    private int _skipped;
    private bool _canCaptureFrames;

    private static T? Field<T>(object target, string name) where T : class =>
        target.GetType().GetField(name, Flags)?.GetValue(target) as T;

    private static object? RawField(object target, string name) =>
        target.GetType().GetField(name, Flags)?.GetValue(target);

    private static void SetField(object target, string name, object? value)
    {
        var field = target.GetType().GetField(name, Flags) ?? throw new InvalidOperationException($"field {name} missing");
        field.SetValue(target, value);
    }

    private static object? Call(object target, string name, params object?[] args)
    {
        var method = target.GetType().GetMethod(name, Flags)
                     ?? throw new InvalidOperationException($"method {name} missing on {target.GetType().Name}");
        return method.Invoke(target, args);
    }

    public override void _Ready()
    {
        foreach (var raw in OS.GetCmdlineUserArgs())
        {
            if (raw.StartsWith("--r40-out=", StringComparison.Ordinal)) _outDir = raw["--r40-out=".Length..];
            else if (raw.StartsWith("--r40-profiles=", StringComparison.Ordinal)) _profileDir = raw["--r40-profiles=".Length..];
        }
        _outDir = _outDir.Replace('\\', '/');
        _profileDir = _profileDir.Replace('\\', '/');
        Directory.CreateDirectory(AbsolutePath(_outDir));
        Directory.CreateDirectory(AbsolutePath(_profileDir));
        // --headless uses Godot's dummy renderer: runtime state is real, but viewport textures
        // do not exist. Keep pixel-only assertions for rendered runs and report them as skipped,
        // never as passes, when there is no viewport to sample.
        _canCaptureFrames = !string.Equals(DisplayServer.GetName(), "headless", StringComparison.OrdinalIgnoreCase);
        GD.Print($"R40 BOWLING PROBE ready out={_outDir} profiles={_profileDir} display={DisplayServer.GetName()} viewportCapture={_canCaptureFrames}");
        _ = RunAsync();
    }

    private static string AbsolutePath(string path) => Path.IsPathRooted(path)
        ? Path.GetFullPath(path)
        : Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), path));

    private async Task NextFrames(int count = 1)
    {
        for (var i = 0; i < count; i++)
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    private void Check(bool condition, string message)
    {
        _checks++;
        if (condition)
        {
            GD.Print($"R40 BOWLING CHECK ok {message}");
        }
        else
        {
            _failures++;
            GD.PrintErr($"R40 BOWLING CHECK FAIL {message}");
        }
    }

    private void Skip(string message)
    {
        _skipped++;
        GD.Print($"R40 BOWLING SKIP {message}");
    }

    private static bool Near(float a, float b, float tolerance = 0.001f) => MathF.Abs(a - b) <= tolerance;

    private static bool NearColor(Color a, Color b, float tolerance = 0.002f) =>
        Near(a.R, b.R, tolerance) && Near(a.G, b.G, tolerance) && Near(a.B, b.B, tolerance) && Near(a.A, b.A, tolerance);

    private string WriteProfile(string fileName, string language, int level, params string[] unlocks)
    {
        var path = Path.Combine(AbsolutePath(_profileDir), fileName + ".json");
        var payload = new Dictionary<string, object?>
        {
            ["Name"] = "Player",
            ["Language"] = language,
            ["Level"] = level,
            ["Unlocks"] = unlocks,
            ["AdventureFinished"] = false,
        };
        File.WriteAllText(path, JsonSerializer.Serialize(payload, new JsonSerializerOptions { WriteIndented = true }));
        return path;
    }

    private async Task<(LevelScene Level, LevelRuntime Runtime, LevelAudioBridge Audio)> BootIntroAsync(
        string levelId, string profilePath)
    {
        OS.SetEnvironment("PVZ_PROFILE_PATH", profilePath);
        Engine.TimeScale = 1.0;
        GetTree().Paused = false;
        var packed = GD.Load<PackedScene>("res://src/Scenes/LevelScene.tscn")
                     ?? throw new InvalidOperationException("LevelScene.tscn missing");
        var level = packed.Instantiate<LevelScene>();
        typeof(LevelScene).GetField("_levelId", Flags)!.SetValue(level, levelId);
        AddChild(level);
        var runtime = Field<LevelRuntime>(level, "_runtime")
                      ?? throw new InvalidOperationException("LevelScene._runtime missing");
        var audio = Field<LevelAudioBridge>(level, "_audio")
                    ?? throw new InvalidOperationException("LevelScene._audio missing");
        // Freeze at the constructor state: the probe drives every 100 Hz runtime tick itself.
        Engine.TimeScale = 0.0;
        await NextFrames(2);
        return (level, runtime, audio);
    }

    private async Task CloseAsync(LevelScene level)
    {
        Engine.TimeScale = 1.0;
        GetTree().Paused = false;
        level.QueueFree();
        await NextFrames(2);
    }

    private async Task<Image?> CaptureAsync(LevelScene level, string? fileName)
    {
        await NextFrames(2);
        if (!_canCaptureFrames)
        {
            if (fileName != null)
                GD.Print($"R40 BOWLING SHOT skipped {fileName} (display={DisplayServer.GetName()} has no viewport texture)");
            return null;
        }
        var image = GetViewport().GetTexture().GetImage()
                    ?? throw new InvalidOperationException("viewport image null");
        if (image.GetWidth() != 800 || image.GetHeight() != 600)
            image.Resize(800, 600, Image.Interpolation.Bilinear);
        if (fileName != null)
        {
            var path = Path.Combine(AbsolutePath(_outDir), fileName);
            var error = image.SavePng(path);
            if (error != Error.Ok)
                throw new InvalidOperationException($"SavePng {error} {path}");
            _captures++;
            GD.Print($"R40 BOWLING SHOT {fileName} path={path}");
        }
        return image;
    }

    private async Task<(int changed, int redDominant)?> StripePixelDiffAsync(LevelScene level, LevelRuntime runtime)
    {
        if (!_canCaptureFrames)
            return null;
        // Toggle only the runtime mShowBowlingLine bool, capture both states in the same
        // frozen frame, and compare the stripe rectangle (268,77,22,502) in 800x600 space.
        var camera = runtime.CameraX;
        var left = (int)MathF.Round(268 - camera);
        var withLine = (await CaptureAsync(level, null))!;
        SetField(runtime, "_bowlingLineVisible", false);
        var withoutLine = (await CaptureAsync(level, null))!;
        SetField(runtime, "_bowlingLineVisible", true);
        await NextFrames(2);
        var changed = 0;
        var redDominant = 0;
        for (var y = 78; y < 578; y += 2)
        {
            for (var x = Math.Max(0, left); x < Math.Min(800, left + 22); x += 2)
            {
                var a = withLine.GetPixel(x, y);
                var b = withoutLine.GetPixel(x, y);
                if (MathF.Abs(a.R - b.R) + MathF.Abs(a.G - b.G) + MathF.Abs(a.B - b.B) < 0.02f)
                    continue;
                changed++;
                if (a.R > a.G + 0.08f && a.R > a.B + 0.08f)
                    redDominant++;
            }
        }
        GD.Print($"R40 BOWLING STRIPE diff camera={camera:F1} left={left} changed={changed} redDominant={redDominant}");
        return (changed, redDominant);
    }

    private async Task<(int changed, int darker)?> ShadowPixelDiffAsync(LevelScene level, LevelRuntime runtime)
    {
        if (!_canCaptureFrames)
            return null;
        var layer = Field<LevelDrawLayer>(level, "_bowlingShadowLayer")!;
        var nut = runtime.BowlingNuts[0];
        var config = runtime.WallnutBowlingConfig;
        var left = (int)MathF.Round(nut.X + config.ShadowOffsetX);
        var top = (int)MathF.Round(nut.Y - 3f + config.ShadowOffsetY);
        var withShadow = (await CaptureAsync(level, null))!;
        layer.Visible = false;
        var withoutShadow = (await CaptureAsync(level, null))!;
        layer.Visible = true;
        await NextFrames(2);
        var changed = 0;
        var darker = 0;
        for (var y = Math.Max(0, top); y < Math.Min(600, top + 36); y += 2)
        {
            for (var x = Math.Max(0, left); x < Math.Min(800, left + 86); x += 2)
            {
                var a = withShadow.GetPixel(x, y);
                var b = withoutShadow.GetPixel(x, y);
                if (MathF.Abs(a.R - b.R) + MathF.Abs(a.G - b.G) + MathF.Abs(a.B - b.B) < 0.02f)
                    continue;
                changed++;
                if (a.R + a.G + a.B < b.R + b.G + b.B - 0.01f)
                    darker++;
            }
        }
        GD.Print($"R40 BOWLING SHADOW rect=({left},{top},86,36) changed={changed} darker={darker}");
        return (changed, darker);
    }

    private static void Click(LevelScene level, Vector2 pos)
    {
        level._GuiInput(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = true, Position = pos });
    }

    private static void SetDemoPointer(LevelScene level, Vector2 pos) => SetField(level, "_demoPointer", pos);

    private static Rect2 CardRect(LevelScene level, int slot) =>
        (Rect2)(Call(level, "CardArtRect", slot) ?? default(Rect2));

    private async Task RunAsync()
    {
        try
        {
            await Scenario15Async();
            GD.Print($"R40 BOWLING PROBE DONE checks={_checks} pass={_checks - _failures} fail={_failures} skipped={_skipped} captures={_captures}");
            GetTree().Quit(_failures == 0 ? 0 : 1);
        }
        catch (Exception exception)
        {
            GD.PrintErr($"R40 BOWLING PROBE FAILED: {exception}");
            GetTree().Quit(2);
        }
    }

    private async Task Scenario15Async()
    {
        GD.Print("R40 BOWLING PHASE 1-5 intro/music/stripe/cursor/roll/shadow");
        var profile = WriteProfile("bowling-en.json", "en", 5, "SUNFLOWER");
        var (level, runtime, audio) = await BootIntroAsync("1-5", profile);
        var definition = runtime.Definition;
        var director = AudioDirector.Instance;
        Check(runtime.WallnutBowlingActive && runtime.Plan.MinigameMode == "wallnut_bowling", "1-5 runs the generic wallnut_bowling mode");
        Check(definition.Music!.Track == "loonboon" && definition.Music.LoopOffsetSeconds == 0,
            $"1-5 battle music data = loonboon/0 (got {definition.Music.Track}/{definition.Music.LoopOffsetSeconds})");
        Check(definition.Intro?.Music is { Track: "crazy_dave", FromStart: true, LoopOffsetSeconds: 0 },
            $"1-5 Dave intro preview data = crazy_dave from start, loop 0 (got {definition.Intro?.Music?.Track}/{definition.Intro?.Music?.LoopOffsetSeconds})");
        // r67: first-adventure 1-5 is the original shovel tutorial, so ReadySetPlant is disabled.
        Check(definition.ReadySetPlant is not { Enabled: true },
            $"1-5 Dave tutorial disables ReadySetPlant (enabled={definition.ReadySetPlant?.Enabled})");
        Check(definition.WallnutBowling is { ShowStripe: true, ShowStripeFromIntro: false },
            "1-5 wallnutBowling data: showStripe, intro stripe hidden until Dave hook 2411");
        Check(new LevelWallnutBowlingDefinition().ShowStripeFromIntro == false,
            "generic bowling default: showStripeFromIntro=false (challenge-style intro hidden until Battle)");

        Check(runtime.Phase == LevelPhase.Intro && runtime.TimelineTick == 0,
            $"1-5 boots frozen at Intro tick 0 (phase={runtime.Phase} timeline={runtime.TimelineTick})");
        Check(!runtime.BowlingStripeVisible, "mShowBowlingLine=false at Intro start (Dave 2411 hook enables it later)");
        Check(audio.LastMusicTrack == "crazy_dave" && audio.MusicPlayCount == 1 &&
              Math.Abs(audio.LastMusicLoopOffset) < 1e-9 && Math.Abs(audio.LastMusicStartAt) < 1e-9,
            $"Intro preview music request = crazy_dave from start, loop 0 once (got {audio.LastMusicTrack} loop={audio.LastMusicLoopOffset} start={audio.LastMusicStartAt} count={audio.MusicPlayCount})");
        Check(director != null && director.CurrentMusic?.Track == "crazy_dave",
            $"AudioDirector current tune = crazy_dave (got {director?.CurrentMusic?.Track})");
        Check(director?.ResolveMusicPath("loonboon")?.EndsWith("loonboon.ogg", StringComparison.OrdinalIgnoreCase) == true &&
              director.ResolveMusicPath("conveyer")?.EndsWith("conveyer.ogg", StringComparison.OrdinalIgnoreCase) == true &&
              director.ResolveMusicPath("crazy_dave")?.EndsWith("crazy_dave.ogg", StringComparison.OrdinalIgnoreCase) == true,
            "AudioDirector resolves rendered loonboon/conveyer/crazy_dave OGGs");
        var loonPath = director?.ResolveMusicPath("loonboon");
        var convPath = director?.ResolveMusicPath("conveyer");
        var davePath = director?.ResolveMusicPath("crazy_dave");
        if (loonPath != null && convPath != null && davePath != null)
        {
            var loonStream = AudioStreamOggVorbis.LoadFromFile(loonPath);
            var convStream = AudioStreamOggVorbis.LoadFromFile(convPath);
            var daveStream = AudioStreamOggVorbis.LoadFromFile(davePath);
            GD.Print($"R40 BOWLING AUDIO lengths loonboon={loonStream?.GetLength():F3}s conveyer={convStream?.GetLength():F3}s crazy_dave={daveStream?.GetLength():F3}s");
            Check(loonStream != null && loonStream.GetLength() > 100f && loonStream.GetLength() < 110f,
                "loonboon.ogg decodes (~106.49s one loop)");
            Check(convStream != null && convStream.GetLength() > 115f && convStream.GetLength() < 125f,
                "conveyer.ogg decodes (order 0xD4 intro + loop tail ~119.99s)");
            Check(daveStream != null && daveStream.GetLength() > 82f && daveStream.GetLength() < 92f,
                "crazy_dave.ogg decodes (~87.37s one loop)");
        }

        // ---- Dave intro at tick 500: EffectiveCutsceneTick = 500 - 2500 clamps to the base
        // camera start, and the stripe stays hidden until the resume dialogue hook (2411).
        runtime.SeekTo(500);
        await NextFrames(2);
        Check(runtime.Phase == LevelPhase.Intro && Near(runtime.CameraX, 0f, 0.5f),
            $"Dave intro tick 500 camera={runtime.CameraX:F1} phase={runtime.Phase}");
        Check(!runtime.BowlingStripeVisible, "stripe hidden during Dave crazy_dave tutorial intro");
        await CaptureAsync(level, "01_intro_tick500_dave_theme_no_stripe.png");

        // ---- Intro end -> lawn lay (mower tail) -> Battle at 9050 (Dave shift 2500; no Ready).
        runtime.SeekTo(runtime.IntroEndTick);
        await NextFrames(2);
        Check(runtime.Phase == LevelPhase.LawnLay && runtime.TimelineTick == 8500 && runtime.IntroEndTick == 8500,
            $"Dave tutorial skipped by documented SeekTo -> lawn lay (phase={runtime.Phase} tick={runtime.TimelineTick} introEnd={runtime.IntroEndTick})");
        Check(runtime.DaveShiftTicks == 2500 && runtime.DaveVariantId == "shovel-resume" &&
              runtime.DaveTutorialState == 18 && runtime.DaveAdviceRemainingTicks == 0,
            $"SeekTo completed original shovel tutorial (shift={runtime.DaveShiftTicks} variant={runtime.DaveVariantId} state={runtime.DaveTutorialState} advice={runtime.DaveAdviceRemainingTicks})");
        var lawnEnd = runtime.LawnEndTick;
        Check(!runtime.ReadySetPlantEnabled && runtime.BattleStartTick == lawnEnd &&
              lawnEnd == runtime.IntroEndTick + 550 && runtime.BattleStartTick == 9050,
            $"Dave timeline has no Ready on 1-5: BattleStartTick={runtime.BattleStartTick} = LawnEndTick {lawnEnd} = IntroEnd {runtime.IntroEndTick} + 550");
        var guard = 0;
        var sawReady = false;
        while (runtime.Phase == LevelPhase.LawnLay && guard++ < 300)
        {
            runtime.Step();
            if (runtime.Phase == LevelPhase.ReadySetPlant) sawReady = true;
        }
        await NextFrames(2);
        Check(runtime.Phase == LevelPhase.Battle && !sawReady,
            $"1-5 lawn lay goes directly to Battle (phase={runtime.Phase} tick={runtime.TimelineTick} sawReady={sawReady})");
        Check(!audio.PreviewMusicHeld && audio.DeferredPreviewStops == 0 && !audio.PreviewStopPending,
            $"Ready disabled: no held/deferred preview stop (held={audio.PreviewMusicHeld} deferred={audio.DeferredPreviewStops} pending={audio.PreviewStopPending})");
        Check(!audio.CueLog.Any(cue => cue.Contains("readysetplant", StringComparison.OrdinalIgnoreCase)),
            "Ready disabled: no readysetplant cue emitted during the 1-5 Dave tutorial timeline");
        Check(runtime.Phase == LevelPhase.Battle && runtime.TimelineTick == 9050 && runtime.BattleTick == 1,
            $"1-5 reaches Battle at Dave-shifted timeline 9050 (phase={runtime.Phase} timeline={runtime.TimelineTick} battleTick={runtime.BattleTick})");
        Check(runtime.BattleMusicStarted && audio.LastMusicTrack == "loonboon" && Near((float)audio.LastMusicLoopOffset, 0f),
            $"Battle music request = loonboon loopOffset 0 (got {audio.LastMusicTrack}/{audio.LastMusicLoopOffset})");
        Check(director?.CurrentMusic?.Track == "loonboon" && director.CurrentMusic.Layers.Count == 0 &&
              director.CurrentMusic.LoopOffsetSeconds == 0,
            $"AudioDirector is playing single-stream loonboon (track={director?.CurrentMusic?.Track} layers={director?.CurrentMusic?.Layers.Count})");
        Check(director?.CurrentMusic?.Track != "mainmusic" && audio.LastMusicLoopOffset != 50.050635,
            "battle music is not mainmusic / not the 50.050635 day-tune loop offset");
        Check(runtime.BowlingStripeVisible, "stripe visible in Battle");
        await CaptureAsync(level, "02_battle_start_stripe.png");
        var battleDiff = await StripePixelDiffAsync(level, runtime);
        if (battleDiff is { } battlePixels)
        {
            var (battleChanged, battleRed) = battlePixels;
            Check(battleChanged > 200 && battleRed * 2 >= battleChanged,
                $"stripe painted in Battle backdrop [changed={battleChanged} red={battleRed}]");
        }
        else
        {
            Skip("Battle stripe pixel-diff assertion (needs rendered viewport; runtime BowlingStripeVisible checks still ran)");
        }

        // ---- Card bank / real selection.
        Check(runtime.BattleCards.Count == 1 && runtime.BattleCards[0].CardId == "WALL_NUT",
            $"battle starts with one conveyor WALL_NUT (cards={runtime.BattleCards.Count})");
        guard = 0;
        while (runtime.BattleCards.Count > 0 && CardRect(level, 0).End.X > 591.01f && guard++ < 1000)
            runtime.Step();
        await NextFrames(2);
        var wallRect = CardRect(level, 0);
        Check(wallRect.End.X <= 591.01f && wallRect.Position.X >= 90f,
            $"WALL_NUT belt card fully inside the clip rect after sliding: {wallRect}");
        GD.Print($"R40 BOWLING BELT tick={runtime.BattleTick} cardRect={wallRect} offset={runtime.BattleCards[0].OffsetX:F1}");
        Click(level, wallRect.GetCenter());
        Check(runtime.SelectedCard == 0, $"real _GuiInput click on belt card selects slot 0 (selected={runtime.SelectedCard})");

        var mouse = new Vector2(200f, 330f); // col 2 (x 200..280), row 2 (y 280..380): allowed column
        SetDemoPointer(level, mouse);
        await NextFrames(2);
        var ghost = Field<LevelPlantPoseView>(level, "_plantCursorGhost");
        var grid = Field<LevelPlantPoseView>(level, "_plantGridPreview");
        Check(ghost is { Visible: true, IsConfigured: true } && ghost.Body?.CurrentAnimation?.Name == "anim_idle",
            $"selected WALL_NUT shows held plant ghost anim_idle first frame (visible={ghost?.Visible} anim={ghost?.Body?.CurrentAnimation?.Name})");
        Check(ghost != null && ghost.Position == mouse + new Vector2(-35f, -60f),
            $"held WALL_NUT ghost top-left = mouse+(-35,-60) = {mouse + new Vector2(-35f, -60f)} (got {ghost?.Position})");
        Check(grid is { Visible: true, IsConfigured: true } && grid.Body?.CurrentAnimation?.Name == "anim_idle",
            $"WALL_NUT planting preview visible on allowed cell (2,2) anim_idle (visible={grid?.Visible})");
        // r60: the live plant root and its placement preview use original mY = rowY = 280
        // (no legacy -3 drawing offset); grid cell (col 2,row 2) => (200,280).
        Check(grid != null && grid.Position == new Vector2(200f, 280f) && Near(grid.Tint.A, 100f / 255f),
            $"grid ghost at GridToPixel(2,2)=(200,280), alpha 100/255 (pos={grid?.Position} a={grid?.Tint.A:F4})");
        await CaptureAsync(level, "03_wallnut_cursor_preview_allowed_col2.png");

        SetDemoPointer(level, new Vector2(360f, 330f)); // col 3: right of the stripe, not allowed
        await NextFrames(2);
        Check(runtime.CanPlantSelectedAt(2, 2) && !runtime.CanPlantSelectedAt(3, 2),
            "CanPlantSelectedAt: col 2 allowed, col 3 denied by allowedColumns");
        Check(ghost is { Visible: true } && grid is { Visible: false },
            "right of stripe: held ghost stays visible, planting preview hidden");
        SetDemoPointer(level, mouse);
        await NextFrames(2);

        // ---- Real click plants a rolling nut (X+ right).
        Click(level, mouse);
        await NextFrames(2);
        Check(runtime.BowlingNuts.Count == 1 && runtime.SelectedCard < 0 && runtime.BattleCards.Count == 0,
            $"real click on (2,2) launches nut, clears selection and consumes the belt card (nuts={runtime.BowlingNuts.Count} cards={runtime.BattleCards.Count})");
        var nut = runtime.BowlingNuts[0];
        Check(nut.CardId == "WALL_NUT" && !nut.Explosive && nut.X == 200f && nut.Y == 280f && nut.Row == 2 && nut.Direction == 0,
            $"nut starts at grid (2,2) x=200 y=280 row=2 direction=0 (got x={nut.X} y={nut.Y} row={nut.Row} dir={nut.Direction})");
        Check(nut.RateFps >= 12f && nut.RateFps <= 18f && Near(nut.RateFps * 100f, MathF.Round(nut.RateFps * 100f), 0.001f),
            $"mAnimRate = RandRangeFloat(12,18) inclusive 0.01 steps (got {nut.RateFps:F2})");
        Check(ghost is { Visible: false } && grid is { Visible: false }, "cursor ghost + preview hide after the seed is used");

        var player = Field<Dictionary<int, ReanimPlayer>>(level, "_bowlingNutNodes")![nut.Id];
        var shadowLayer = Field<LevelDrawLayer>(level, "_bowlingShadowLayer");
        var anim = player.CurrentAnimation;
        Check(anim != null && anim.Name == "_ground" && anim.StartFrame == 43 && anim.EndFrame == 55 && anim.FrameCount == 13,
            $"ReanimPlayer plays SetFramesForLayer(_ground) global range 43..55 count 13 (got {anim?.Name} {anim?.StartFrame}..{anim?.EndFrame} count={anim?.FrameCount})");
        Check(player.CurrentGlobalFrame == 43 && player.Cursor == 0f && Near(nut.AnimTime, 0f),
            $"fresh nut: cursor 0 -> global frame 43, AnimTime 0 (frame={player.CurrentGlobalFrame} cursor={player.Cursor} animTime={nut.AnimTime})");
        Check(shadowLayer != null && shadowLayer.GetParent() == Field<Node2D>(level, "_bowlingNutLayer") && shadowLayer.GetIndex() == 0 &&
              player.GetIndex() > shadowLayer.GetIndex(),
            "_bowlingShadowLayer is the first child of _bowlingNutLayer, before every nut body");
        Check(Near(shadowLayer!.Position.X, 0f) && Near(shadowLayer.Position.Y, 0f) &&
              Near(player.Position.X, nut.X) && Near(player.Position.Y, nut.Y - 3f),
            $"nut body root = (nut.X, nut.Y-3); shadow layer root untransformed (player={player.Position})");
        var shadowCfg = runtime.WallnutBowlingConfig;
        // Texture resolved through the same LevelAssets as the drawer.
        var levelAssets = Field<LevelAssets>(level, "_assets")!;
        var shadowTex = levelAssets.Texture(shadowCfg.ShadowTexture);
        Check(shadowCfg.ShadowTexture == "plantshadow.png" && shadowCfg.ShadowOffsetX == -3f && shadowCfg.ShadowOffsetY == 51f &&
              shadowTex != null && shadowTex.GetWidth() == 86 && shadowTex.GetHeight() == 36,
            $"generic plant shadow data: plantshadow.png 86x36 at root+(-3,+51) (tex={shadowTex?.GetSize()})");
        await CaptureAsync(level, "04_wallnut_launched_frame43.png");
        var shadowDiff = await ShadowPixelDiffAsync(level, runtime);
        if (shadowDiff is { } shadowPixels)
        {
            var (shadowChanged, shadowDarker) = shadowPixels;
            Check(shadowChanged > 100 && shadowDarker * 2 >= shadowChanged,
                $"86x36 ground shadow painted at root+(-3,+51) before the body [changed={shadowChanged} darker={shadowDarker}]");
        }
        else
        {
            Skip("Shadow paint pixel-diff assertion (needs rendered viewport; texture/offset/layer-order checks still ran and live anchor/no-rotation checks follow)");
        }

        // ---- Per-tick velocity / clock against the real _ground track.
        var definitionWallnut = runtime.Assets.Reanim("Wallnut");
        var groundTrack = definitionWallnut?.FindTrack("_ground");
        Check(groundTrack != null && definitionWallnut!.FindTrack("anim_face") is { } faceTrack &&
              Near(faceTrack.Frames[43].Kx, 0f) && Near(faceTrack.Frames[49].Kx, 180f) && Near(faceTrack.Frames[55].Kx, 360f),
            "Wallnut.json _ground + anim_face tracks available; anim_face kx 0@43 180@49 360@55");
        var rate = nut.RateFps;
        var nutLayer = Field<Node2D>(level, "_bowlingNutLayer")!;
        var xFormulasOk = 0;
        var clockOk = 0;
        var deltas = new List<float>();
        var expectedIntSum = 0f;
        var observedGlobalFrames = new HashSet<int>();
        var minSignedRotationSeen = 0f;
        var maxClockwiseRotationSeen = 0f;
        var totalClockwiseRotation = 0f;
        var clockwiseStepsOk = 0;
        var liveVisualSamples = 0;
        var liveRootPositionsOk = 0;
        var liveUnrotatedTransformsOk = 0;
        var liveFaceOriginsNonZero = 0;
        var finalLiveCursor = 0f;
        var finalLiveGlobalFrame = 0;
        var finalLiveFaceOrigin = Vector2.Zero;
        var startX = nut.X;
        const float nutExitX = 800f;
        // At the slowest valid rate (12 fps) the nut crosses the 800 px exit in about 267 ticks.
        // 480 leaves ample headroom for higher random rates and is a failure guard, not a stop point.
        const int rollTickLimit = 480;
        var previousClockwiseRotation = Mathf.PosMod(
            Mathf.RadToDeg(player.GetTrackTransform("anim_face").X.Angle()), 360f);
        var rollTicks = 0;
        var removedTick = -1;
        var removalX = 0f;
        var lastPreRemovalX = 0f;
        var unexpectedNodeLoss = false;
        while (rollTicks < rollTickLimit)
        {
            if (!runtime.BowlingNuts.Any(n => ReferenceEquals(n, nut)))
                break;
            var timeBefore = nut.AnimTime;
            var xBefore = nut.X;
            var pos = timeBefore * 12f;
            var before = Math.Clamp((int)MathF.Floor(pos), 0, 12);
            var after = Math.Min(before + 1, 12);
            var expectedDelta = -(groundTrack!.Frames[43 + after].X - groundTrack.Frames[43 + before].X) * 0.01f * rate;
            runtime.Step();
            rollTicks++;
            var actualDelta = nut.X - xBefore;
            deltas.Add(actualDelta);
            // r141: original Plant::mX is int: mX = (int)(mX - aSpeed), aSpeed negative =>
            // Truncate(mX + |speed|). The old float delta was 2.27; source int is 2, not 2.27.
            var expectedNextX = (int)MathF.Truncate(xBefore + expectedDelta);
            if (Near(nut.X, expectedNextX, 0.0005f)) xFormulasOk++;
            expectedIntSum += expectedNextX - xBefore;
            var expectedTime = timeBefore + rate * 0.01f / 13f;
            if (expectedTime >= 1f) expectedTime -= 1f;
            if (Near(nut.AnimTime, expectedTime, 0.000002f)) clockOk++;
            // The nut moves once more on its exit tick and is then removed from runtime.Nuts.
            var removedThisTick = !runtime.BowlingNuts.Any(n => ReferenceEquals(n, nut));
            // Drive the scene mirror exactly as _Process does, without letting the runtime advance again.
            Call(level, "SyncBowlingNutNodes");
            if (removedThisTick)
            {
                removedTick = rollTicks;
                removalX = nut.X;
                lastPreRemovalX = xBefore;
                break;
            }
            var nutNodes = Field<Dictionary<int, ReanimPlayer>>(level, "_bowlingNutNodes")!;
            if (!nutNodes.TryGetValue(nut.Id, out var currentPlayer) || !GodotObject.IsInstanceValid(currentPlayer))
            {
                unexpectedNodeLoss = true;
                break;
            }
            player = currentPlayer;
            liveVisualSamples++;
            observedGlobalFrames.Add(player.CurrentGlobalFrame);
            var faceTransform = player.GetTrackTransform("anim_face");
            var signedRotation = Mathf.RadToDeg(faceTransform.X.Angle());
            minSignedRotationSeen = MathF.Min(minSignedRotationSeen, signedRotation);
            // Vector2.Angle wraps at +/-180 deg. Normalize it to clockwise kx in [0,360) and
            // unwrap the per-tick step so passing the tail of the 360-degree spin cannot look
            // like a failed >180-degree rotation solely because of sampling near the branch cut.
            var clockwiseRotation = Mathf.PosMod(signedRotation, 360f);
            var clockwiseStep = Mathf.PosMod(clockwiseRotation - previousClockwiseRotation + 180f, 360f) - 180f;
            if (clockwiseStep > 0f && clockwiseStep < 15f)
                clockwiseStepsOk++;
            totalClockwiseRotation += clockwiseStep;
            previousClockwiseRotation = clockwiseRotation;
            maxClockwiseRotationSeen = MathF.Max(maxClockwiseRotationSeen, clockwiseRotation);
            if (Near(player.Position.X, nut.X) && Near(player.Position.Y, nut.Y - 3f))
                liveRootPositionsOk++;
            if (Near(player.Rotation, 0f) && Near(player.Scale.X, 1f) && Near(player.Scale.Y, 1f) &&
                Near(nutLayer.Rotation, 0f) && Near(nutLayer.Scale.X, 1f) && Near(nutLayer.Scale.Y, 1f) &&
                Near(shadowLayer!.Position.X, 0f) && Near(shadowLayer.Position.Y, 0f) && Near(shadowLayer.Rotation, 0f) &&
                Near(shadowLayer.Scale.X, 1f) && Near(shadowLayer.Scale.Y, 1f))
                liveUnrotatedTransformsOk++;
            finalLiveCursor = player.Cursor;
            finalLiveGlobalFrame = player.CurrentGlobalFrame;
            finalLiveFaceOrigin = faceTransform.Origin;
            if (faceTransform.Origin != Vector2.Zero)
                liveFaceOriginsNonZero++;
            if (rollTicks == 45)
                await CaptureAsync(level, "05_wallnut_mid_roll_timeline_pose.png");
        }
        await NextFrames(2);
        var removedFromRuntime = !runtime.BowlingNuts.Any(n => ReferenceEquals(n, nut));
        var nodeMapAfter = Field<Dictionary<int, ReanimPlayer>>(level, "_bowlingNutNodes")!;
        var nodeStillMapped = nodeMapAfter.ContainsKey(nut.Id);
        var playerStillValid = GodotObject.IsInstanceValid(player);
        var livePlayersInLayer = nutLayer.GetChildren().OfType<ReanimPlayer>().Count();
        Check(removedTick > 0 && rollTicks == removedTick && lastPreRemovalX <= nutExitX && removalX > nutExitX,
            $"runtime rolls until its X>800 exit and removes the nut on that tick (removedAt={removedTick}/{rollTickLimit}, x {lastPreRemovalX:F2}->{removalX:F2})");
        Check(removedTick > 0 && removedFromRuntime && !nodeStillMapped && !playerStillValid && livePlayersInLayer == 0,
            $"removed nut is gone from BowlingNuts, _bowlingNutNodes and the ReanimPlayer tree after sync (mapped={nodeStillMapped} valid={playerStillValid} livePlayers={livePlayersInLayer} unexpectedNodeLoss={unexpectedNodeLoss})");
        var avg = rollTicks > 0 ? (nut.X - startX) / rollTicks : 0f;
        var expectedAverage = rate * 0.187167f;
        var expectedIntAverage = rollTicks > 0 ? expectedIntSum / rollTicks : 0f;
        var distinct = deltas.Select(d => MathF.Round(d, 3)).Distinct().Count();
        GD.Print($"R40 BOWLING ROLL rate={rate:F2} ticks={rollTicks} startX={startX:F2} endX={nut.X:F2} avg={avg:F4} expectedAvg={expectedAverage:F4} distinctDeltas={distinct} minDelta={deltas.Min():F4} maxDelta={deltas.Max():F4} xFormula={xFormulasOk}/{rollTicks} clock={clockOk}/{rollTicks} removedAt={removedTick} removalX={removalX:F2}");
        Check(rollTicks > 0 && xFormulasOk == rollTicks, $"X step = original int mX: Truncate(mX + -GetTrackVelocity) every tick, including the exit tick ({xFormulasOk}/{rollTicks})");
        Check(deltas.All(d => d > 0f), "every tick moves right (X+); no inverted sign");
        Check(deltas.All(d => d == MathF.Truncate(d)), "mX int truncation yields integral per-tick delta (varied float speeds may collapse: distinct=" + distinct + ")");
        Check(deltas.Min() >= MathF.Floor(0.172f * rate) && deltas.Max() <= MathF.Ceiling(0.202f * rate),
            $"integer step sits in _ground delta band ~0.172R..0.202R px/tick (min={deltas.Min():F4} max={deltas.Max():F4})");
        Check(rollTicks > 0 && MathF.Abs(avg - expectedIntAverage) < 0.0005f,
            $"mean integer velocity matches source-truncated formula ({avg:F4} vs expectedInt={expectedIntAverage:F4}, rawFloat={expectedAverage:F4}) -> ~{avg * 100f:F1} px/s");
        Check(rollTicks > 0 && clockOk == rollTicks, $"mAnimTime += mAnimRate*0.01/13 with wrap each tick, including the exit tick ({clockOk}/{rollTicks})");
        GD.Print($"R40 BOWLING FACE rotation signedMin={minSignedRotationSeen:F1} maxClockwise={maxClockwiseRotationSeen:F1} totalClockwise={totalClockwiseRotation:F1} clockwiseSteps={clockwiseStepsOk}/{liveVisualSamples} finalCursor={finalLiveCursor:F3} finalFrame={finalLiveGlobalFrame} liveSamples={liveVisualSamples} observedFrames=[{string.Join(",", observedGlobalFrames.OrderBy(v => v))}]");
        Check(observedGlobalFrames.Count >= 10 && observedGlobalFrames.All(f => f >= 43 && f <= 55),
            $"global frames observed inside 43..55 (count={observedGlobalFrames.Count}, live visual samples={liveVisualSamples})");
        Check(liveVisualSamples > 0 && maxClockwiseRotationSeen > 180f,
            $"anim_face kx rotation driven by the same timeline passes 180deg clockwise (normalized max={maxClockwiseRotationSeen:F1}, total={totalClockwiseRotation:F1}, samples={liveVisualSamples})");
        Check(liveVisualSamples > 0 && clockwiseStepsOk == liveVisualSamples && totalClockwiseRotation > 360f,
            $"anim_face rotates clockwise continuously across loop wraps ({clockwiseStepsOk}/{liveVisualSamples} positive steps, cumulative={totalClockwiseRotation:F1}deg)");
        Check(finalLiveFaceOrigin != Vector2.Zero,
            $"anim_face translation also driven by the timeline at the last live sample (rolling body orbit origin={finalLiveFaceOrigin}, nonzero samples={liveFaceOriginsNonZero}/{liveVisualSamples})");
        Check(liveVisualSamples > 0 && liveRootPositionsOk == liveVisualSamples,
            $"live nut body root mirrors (nut.X,nut.Y-3) on every synced live tick ({liveRootPositionsOk}/{liveVisualSamples}); shared shadow anchor stays under the body");
        Check(liveVisualSamples > 0 && liveUnrotatedTransformsOk == liveVisualSamples,
            $"no external sprite rotation: body rotation lives inside anim_face; player/nutLayer/shadowLayer remain unrotated and unit-scaled ({liveUnrotatedTransformsOk}/{liveVisualSamples} live ticks)");
        Check(runtime.BowlingRollFrameStart == 43 && runtime.BowlingRollFrameCount == 13,
            $"runtime exposes data-driven roll frame range start=43 count=13 (got {runtime.BowlingRollFrameStart}/{runtime.BowlingRollFrameCount})");


        // ---- EXPLODE_O_NUT card: same cached Wallnut anim_idle pose tinted (255,64,64) + preview.
        // Replace the belt content with a forced EXPLODE_O_NUT packet through the conveyor's own AddCard.
        var cardsList = (List<BattleCardState>)(RawField(runtime, "_battleCards") ?? throw new InvalidOperationException("_battleCards"));
        cardsList.Clear();
        SetField(runtime, "_selectedCard", -1);
        var conveyor = RawField(runtime, "_conveyor") ?? throw new InvalidOperationException("_conveyor");
        var added = (bool)(Call(conveyor, "AddCard", "EXPLODE_O_NUT") ?? false);
        Check(added && runtime.BattleCards.Count == 1 && runtime.BattleCards[0].CardId == "EXPLODE_O_NUT",
            $"forced conveyor card EXPLODE_O_NUT added (count={runtime.BattleCards.Count})");
        guard = 0;
        while (runtime.BattleCards.Count > 0 && CardRect(level, 0).End.X > 591.01f && guard++ < 2000)
            runtime.Step();
        await NextFrames(2);
        var explodeRect = CardRect(level, 0);
        GD.Print($"R40 BOWLING EXPLODE cardRect={explodeRect} offset={runtime.BattleCards[0].OffsetX:F1}");
        Click(level, explodeRect.GetCenter());
        Check(runtime.SelectedCard == 0 && runtime.BattleCards[0].CardId == "EXPLODE_O_NUT",
            $"clicking belt EXPLODE_O_NUT selects it (selected={runtime.SelectedCard})");
        SetDemoPointer(level, mouse);
        await NextFrames(2);
        var red = new Color(1f, 64f / 255f, 64f / 255f, 1f);
        Check(ghost is { Visible: true, IsConfigured: true } && ghost.Body?.CurrentAnimation?.Name == "anim_idle" &&
              ghost.Head == null,
            $"EXPLODE_O_NUT held ghost uses Wallnut anim_idle cached pose (visible={ghost?.Visible} anim={ghost?.Body?.CurrentAnimation?.Name})");
        Check(ghost != null && ghost.Position == mouse + new Vector2(-35f, -60f) && NearColor(ghost.Tint, red),
            $"EXPLODE_O_NUT held ghost at mouse+(-35,-60) tinted 255,64,64 (pos={ghost?.Position} tint={ghost?.Tint})");
        Check(grid is { Visible: true, IsConfigured: true } && grid.Body?.CurrentAnimation?.Name == "anim_idle",
            $"EXPLODE_O_NUT planting preview visible on allowed cell (visible={grid?.Visible} anim={grid?.Body?.CurrentAnimation?.Name})");
        Check(grid != null && grid.Position == new Vector2(200f, 280f) &&
              NearColor(grid.Tint, new Color(1f, 64f / 255f, 64f / 255f, 100f / 255f)),
            $"EXPLODE_O_NUT grid ghost at (200,280), tint (1,64/255,64/255,100/255) (pos={grid?.Position} tint={grid?.Tint})");
        await CaptureAsync(level, "06_explode_onut_cursor_preview_tinted_red.png");

        var nutsBefore = runtime.BowlingNuts.Count;
        var explodeCardsBefore = runtime.BattleCards.Count(c => c.CardId == "EXPLODE_O_NUT");
        Click(level, mouse);
        await NextFrames(2);
        // The conveyor may legitimately add another WALL_NUT during these frames (it is a live
        // conveyor). Assert the clicked EXPLODE card is the one consumed, not that the belt is empty.
        Check(runtime.BowlingNuts.Count == nutsBefore + 1 && explodeCardsBefore == 1 &&
              runtime.BattleCards.Count(c => c.CardId == "EXPLODE_O_NUT") == 0 && runtime.SelectedCard < 0,
            $"real click launches EXPLODE_O_NUT and consumes that card; extra conveyor WALL_NUT allowed (nuts {nutsBefore}->{runtime.BowlingNuts.Count} cards={runtime.BattleCards.Count})");
        var explodeNut = runtime.BowlingNuts[^1];
        Check(explodeNut.Explosive && explodeNut.CardId == "EXPLODE_O_NUT" && explodeNut.X == 200f && explodeNut.Row == 2,
            $"explode nut state at (2,2) Explosive=true (x={explodeNut.X} row={explodeNut.Row})");
        var explodePlayer = Field<Dictionary<int, ReanimPlayer>>(level, "_bowlingNutNodes")!.TryGetValue(explodeNut.Id, out var ep) ? ep : null;
        Check(explodePlayer != null && explodePlayer.CurrentAnimation?.Name == "_ground" && explodePlayer.CurrentAnimation.StartFrame == 43 &&
              explodePlayer.CurrentAnimation.EndFrame == 55 && NearColor(explodePlayer.Modulate, red),
            $"explode nut body plays _ground 43..55 and tinted 255,64,64 (anim={explodePlayer?.CurrentAnimation?.Name} mod={explodePlayer?.Modulate})");
        Check(explodePlayer != null && explodePlayer.Position.X == explodeNut.X && explodePlayer.Position.Y == explodeNut.Y - 3f,
            "explode nut body root same (nut.X, nut.Y-3) so the shared shadow anchor matches");
        // Advance a bit: explode nut also rolls right with its own rate, both shadowed by the one layer.
        for (var i = 0; i < 24; i++) runtime.Step();
        await NextFrames(2);
        Check(explodeNut.X > 200f, $"explode nut rolled right after launch (x={explodeNut.X:F2})");
        await CaptureAsync(level, "07_explode_nut_rolling_with_shadow.png");

        await CloseAsync(level);
    }
}
