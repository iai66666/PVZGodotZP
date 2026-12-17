using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Godot;
using PVZGodotZP.Presentation.Reanim;
using PVZGodotZP.UI.Menus;
using PVZGodotZP.UI.Startup;
using MenuButton = PVZGodotZP.UI.Menus.MenuButton;

namespace PVZGodotZP.Dev;

/// <summary>
/// r65-menu-vases windowed probe: real Godot window, 800x600, 60 fixed fps, isolated profile.
///
/// Covers the three selector defects from r65:
///  1. Options/Help/Quit bag labels exist from the Opening phase and track the live
///     SelectorScreen_BG_Right transform every frame (non-interactive while Opening).
///  2. All three flower reanims draw their authored bloom (anim_flower1 -> flower3,
///     anim_flower2 -> flower2, anim_flower3 -> flower1), sit above the label/stone buttons
///     (r86: hand 60/rocks 61 above buttons 40 and text 50, leaves 62, flowers 63) and each
///     real pointer click at the original flower center
///     pops its own bloom once.
///  3. Help opens HelpNoteOverlay (original AWARD_HELP_ZOMBIENOTE page/fade/button/keys)
///     instead of the placeholder toast; Main Menu button, Escape, Enter and Space close
///     it back to the same Idle selector (and Escape does not leak into Options).
///
/// Run windowed (not --headless):
///   Godot_v4.8-stable_mono_win64_console.exe --path ROOT --resolution 800x600 --fixed-fps 60
///     -- '--scene=res://src/Dev/R65MenuVasesProbe.tscn' '--r65-out=ABS_DIR' '--r65-lang=en'
/// </summary>
public partial class R65MenuVasesProbe : Node
{
    private static readonly string[] LabelOrder = { "OptionsBag", "HelpBag", "QuitBag" };
    private static readonly Dictionary<string, Vector2> LabelOffsets = new(StringComparer.Ordinal)
    {
        ["OptionsBag"] = new(494f, 434f),
        ["HelpBag"] = new(576f, 458f),
        ["QuitBag"] = new(644f, 469f),
    };
    private static readonly Dictionary<string, Vector2> LabelSizes = new(StringComparer.Ordinal)
    {
        ["OptionsBag"] = new(81f, 54f),
        ["HelpBag"] = new(48f, 55f),
        ["QuitBag"] = new(57f, 37f),
    };
    private static readonly Vector2[] FlowerCenters = { new(765f, 483f), new(663f, 455f), new(701f, 439f) };
    private static readonly string[] FlowerVisibleTrack = { "flower3", "flower2", "flower1" };
    private static readonly Rect2 HelpMainButtonRect = new(324f, 520f, 156f, 42f);
    private const float BgRestX = 71f;
    private const float BgRestY = 41f;

    private string _language = "en";
    private string _outDir = string.Empty;
    private int _fps = 60;
    private int _passed;
    private int _failed;
    private bool _finished;
    private bool _tracing;
    private SelectorMenuScreen? _menu;
    private Vector2 _mouse;
    private bool _leftHeld;

    private long _traceFrames;
    private long _openingFrames;
    private long _openingLateFrames;
    private long _signIdleFrames;
    private long _openingAnchorBad;
    private long _openingFilterBad;
    private long _openingMissing;
    private long _postAnchorBad;
    private long _postFilterBad;
    private long _postMissing;
    private string _firstOpeningBad = string.Empty;
    private string _firstPostBad = string.Empty;
    private double _openingMaxBgY = -1;
    private double _openingMinBgY = 1e9;
    private double _openingLateMinBgY = 1e9;

    private bool IsChinese => StartupLanguage.IsChinese(_language);
    private string LangTag => IsChinese ? "zh" : "en";

    public override void _Ready()
    {
        ProcessPriority = 100;
        foreach (var raw in OS.GetCmdlineUserArgs())
        {
            if (raw.StartsWith("--r65-out=", StringComparison.Ordinal))
                _outDir = raw["--r65-out=".Length..];
            else if (raw.StartsWith("--r65-lang=", StringComparison.Ordinal))
                _language = StartupLanguage.Normalize(raw["--r65-lang=".Length..]);
            else if (raw.StartsWith("--max-fps=", StringComparison.Ordinal))
                int.TryParse(raw["--max-fps=".Length..], out _fps);
        }
        _fps = Math.Clamp(_fps, 10, 240);
        Engine.MaxFps = _fps;
        if (string.IsNullOrWhiteSpace(_outDir))
            _outDir = "work/r65-menu-vases/probe";
        if (!Path.IsPathRooted(_outDir))
            _outDir = ProjectSettings.GlobalizePath("res://" + _outDir.TrimStart('/'));
        _outDir = Path.GetFullPath(_outDir);
        if (UserProfileStore.ProfilePath == UserProfileStore.DefaultProfilePath)
        {
            GD.PrintErr("R65 ABORT: PVZ_PROFILE_PATH must point to an isolated profile");
            GetTree().Quit(2);
            return;
        }
        GD.Print($"R65 begin lang={_language} fps={_fps} out={_outDir} display={DisplayServer.GetName()} " +
                 $"window={DisplayServer.WindowGetSize()} profile={UserProfileStore.ProfilePath}");
        _ = RunAsync();
    }

    public override void _Process(double delta)
    {
        if (!_tracing || _menu == null || !GodotObject.IsInstanceValid(_menu))
            return;
        var reanim = Field<ReanimPlayer>(_menu, "_menu");
        if (reanim == null || !GodotObject.IsInstanceValid(reanim))
            return;
        var bg = reanim.GetTrackTransform("SelectorScreen_BG_Right").Origin;
        var phase = PhaseOf(_menu);
        var labels = LabelButtons(_menu);
        _traceFrames++;
        if (phase == "Opening")
        {
            _openingFrames++;
            _openingMaxBgY = Math.Max(_openingMaxBgY, bg.Y);
            _openingMinBgY = Math.Min(_openingMinBgY, bg.Y);
            if (bg.Y > 45f && bg.Y + LabelOffsets["OptionsBag"].Y + 15f < 600f)
            {
                _openingLateFrames++;
                _openingLateMinBgY = Math.Min(_openingLateMinBgY, bg.Y);
            }
            foreach (var name in LabelOrder)
            {
                if (!labels.TryGetValue(name, out var button) || !GodotObject.IsInstanceValid(button))
                {
                    _openingMissing++;
                    continue;
                }
                if (!button.Visible || Gap(button.Position, bg + LabelOffsets[name]) > 0.02f)
                {
                    _openingAnchorBad++;
                    if (_firstOpeningBad.Length == 0)
                        _firstOpeningBad = $"phase={phase} bg=({bg.X:F2},{bg.Y:F2}) {name}=({button.Position.X:F2},{button.Position.Y:F2}) visible={button.Visible}";
                }
                if (button.MouseFilter != Control.MouseFilterEnum.Ignore)
                    _openingFilterBad++;
            }
        }
        else if (phase == "Sign" || phase == "Idle")
        {
            _signIdleFrames++;
            foreach (var name in LabelOrder)
            {
                if (!labels.TryGetValue(name, out var button) || !GodotObject.IsInstanceValid(button))
                {
                    _postMissing++;
                    continue;
                }
                if (!button.Visible || Gap(button.Position, bg + LabelOffsets[name]) > 0.02f)
                {
                    _postAnchorBad++;
                    if (_firstPostBad.Length == 0)
                        _firstPostBad = $"phase={phase} bg=({bg.X:F2},{bg.Y:F2}) {name}=({button.Position.X:F2},{button.Position.Y:F2}) visible={button.Visible}";
                }
                if (button.MouseFilter != Control.MouseFilterEnum.Stop)
                    _postFilterBad++;
            }
        }
    }

    private void Check(string name, bool condition, string detail = "")
    {
        if (condition)
        {
            _passed++;
            GD.Print("R65 PASS " + name + (detail.Length > 0 ? " detail=" + detail : string.Empty));
        }
        else
        {
            _failed++;
            GD.PrintErr($"R65 FAIL {name} detail={detail}");
        }
    }

    private void Finish()
    {
        if (_finished)
            return;
        _finished = true;
        GD.Print($"R65 SUMMARY pass={_passed} fail={_failed} lang={_language} fps={_fps} " +
                 $"traceFrames={_traceFrames} openingFrames={_openingFrames} openingLateVisible={_openingLateFrames} signIdleFrames={_signIdleFrames}");
        GetTree().Quit(_failed == 0 ? 0 : 1);
    }

    private static object? Field(object target, string name) =>
        target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)?.GetValue(target);

    private static T? Field<T>(object target, string name) where T : class => Field(target, name) as T;

    private static bool Flag(object target, string name) => Field(target, name) is bool value && value;

    private static string PhaseOf(SelectorMenuScreen menu) => Field(menu, "_phase")?.ToString() ?? "?";

    private static float Gap(Vector2 a, Vector2 b) => Math.Max(Math.Abs(a.X - b.X), Math.Abs(a.Y - b.Y));

    private static Dictionary<string, MenuButton> LabelButtons(SelectorMenuScreen menu)
    {
        var result = new Dictionary<string, MenuButton>(StringComparer.Ordinal);
        if (Field(menu, "_labelButtons") is IEnumerable buttons)
            foreach (var item in buttons)
                if (item is MenuButton button)
                    result[button.Name.ToString()] = button;
        return result;
    }

    private static List<ReanimPlayer> FlowersOf(SelectorMenuScreen menu)
    {
        var result = new List<ReanimPlayer>();
        if (Field(menu, "_flowers") is IEnumerable flowers)
            foreach (var item in flowers)
                if (item is ReanimPlayer player)
                    result.Add(player);
        return result;
    }

    private async Task NextFrame() => await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

    private async Task<bool> WaitUntil(Func<bool> condition, int timeoutFrames)
    {
        for (var i = 0; i < timeoutFrames; i++)
        {
            if (condition())
                return true;
            await NextFrame();
        }
        return condition();
    }

    private async Task ShotNow(string name)
    {
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        var image = GetViewport().GetTexture().GetImage();
        if (image == null)
        {
            GD.PrintErr("R65 SHOT FAILED " + name + ": viewport image null");
            return;
        }
        if (image.GetWidth() != 800 || image.GetHeight() != 600)
            image.Resize(800, 600, Image.Interpolation.Bilinear);
        Directory.CreateDirectory(_outDir);
        var path = Path.Combine(_outDir, LangTag + "_" + name + ".png");
        var error = image.SavePng(path);
        GD.Print($"R65 SHOT name={name} path={path} error={error} raw={GetViewport().GetTexture().GetWidth()}x{GetViewport().GetTexture().GetHeight()}");
    }

    private void SeedProfile()
    {
        var path = ProjectSettings.GlobalizePath(UserProfileStore.ProfilePath);
        if (File.Exists(path))
            File.Delete(path);
        var profile = UserProfileStore.LoadOrCreate();
        profile.Name = "Player";
        profile.Level = 50;
        profile.Unlocks = new List<string> { "SUNFLOWER", "WALLNUT" };
        profile.AdventureFinished = true;
        UserProfileStore.SetLanguage(profile, _language);
        UserProfileStore.Save(profile);
        var saved = UserProfileStore.LoadOrCreate();
        GD.Print($"R65 seeded name={saved.Name} level={saved.Level} finished={saved.AdventureFinished} lang={saved.Language}");
    }

    private void MoveMouse(Vector2 point)
    {
        GetViewport().PushInput(new InputEventMouseMotion
        {
            Position = point,
            GlobalPosition = point,
            Relative = point - _mouse,
            ButtonMask = _leftHeld ? MouseButtonMask.Left : 0,
        }, true);
        _mouse = point;
    }

    private void PressMouse(Vector2 point)
    {
        _leftHeld = true;
        GetViewport().PushInput(new InputEventMouseButton
        {
            Position = point, GlobalPosition = point, ButtonIndex = MouseButton.Left,
            Pressed = true, ButtonMask = MouseButtonMask.Left,
        }, true);
    }

    private void ReleaseMouse(Vector2 point)
    {
        _leftHeld = false;
        GetViewport().PushInput(new InputEventMouseButton
        {
            Position = point, GlobalPosition = point, ButtonIndex = MouseButton.Left,
            Pressed = false, ButtonMask = 0,
        }, true);
    }

    private async Task Click(Vector2 point)
    {
        MoveMouse(point);
        await NextFrame();
        PressMouse(point);
        await NextFrame();
        ReleaseMouse(point);
        await NextFrame();
    }

    private void PushKey(Key keycode)
    {
        GetViewport().PushInput(new InputEventKey { Keycode = keycode, PhysicalKeycode = keycode, Pressed = true }, true);
        GetViewport().PushInput(new InputEventKey { Keycode = keycode, PhysicalKeycode = keycode, Pressed = false }, true);
    }

    private async Task RunAsync()
    {
        try
        {
            SeedProfile();
            var scene = GD.Load<PackedScene>("res://src/Scenes/MainMenu.tscn");
            _menu = scene.Instantiate<SelectorMenuScreen>();
            AddChild(_menu);
            var initialBg = Field<ReanimPlayer>(_menu, "_menu")!.GetTrackTransform("SelectorScreen_BG_Right").Origin;
            Check("first Opening frame starts at the off-screen tombstone and already owns 3 bag labels",
                PhaseOf(_menu) == "Opening" && Gap(initialBg, new Vector2(BgRestX, 600f)) <= 0.02f &&
                LabelButtons(_menu).Count == 3, $"phase={PhaseOf(_menu)} bg={initialBg} labels={LabelButtons(_menu).Count}");
            if (LabelButtons(_menu).Count == 3)
            {
                var lb = LabelButtons(_menu);
                Check("first Opening frame labels sit at BG_Right + original offsets while still off-screen",
                    LabelOrder.All(n => Gap(lb[n].Position, initialBg + LabelOffsets[n]) <= 0.02f) &&
                    LabelOrder.All(n => lb[n].MouseFilter == Control.MouseFilterEnum.Ignore),
                    string.Join(" | ", LabelOrder.Select(n => $"{n}={lb[n].Position}/{lb[n].MouseFilter}")));
            }
            _tracing = true;

            var early = false;
            var mid = false;
            var allThree = false;
            var late = false;
            var signShot = false;
            var idle = false;
            var timeout = _fps * 20;
            for (var i = 0; i < timeout; i++)
            {
                await NextFrame();
                var reanim = Field<ReanimPlayer>(_menu, "_menu");
                if (reanim == null || !GodotObject.IsInstanceValid(reanim))
                    continue;
                var phase = PhaseOf(_menu);
                var y = reanim.GetTrackTransform("SelectorScreen_BG_Right").Origin.Y;
                if (phase == "Opening" && !early && y < 310f && y > 200f)
                {
                    early = true;
                    await ShotNow("rise_01_early");
                }
                else if (phase == "Opening" && !mid && y < 160f && y > 50f)
                {
                    mid = true;
                    await ShotNow("rise_02_late_mid");
                }
                else if (phase == "Opening" && !allThree && y < 95f && y > 50f)
                {
                    // All three label inks (Options y+449, Help y+488, Quit y+474) are fully
                    // inside the 600px viewport here while BG_Right is still ~45px above rest.
                    allThree = true;
                    await ShotNow("rise_025_late_all3");
                }
                else if (phase == "Opening" && !late && y <= 50f)
                {
                    late = true;
                    await ShotNow("rise_03_late_end");
                }
                else if (phase == "Sign" && !signShot)
                {
                    signShot = true;
                    await ShotNow("rise_04_sign");
                }
                if (phase == "Idle")
                {
                    idle = true;
                    break;
                }
            }
            Check("reaches Idle before timeout", idle, PhaseOf(_menu));
            if (!idle)
            {
                Finish();
                return;
            }
            await NextFrame();
            await NextFrame();
            _tracing = false;

            GD.Print($"R65 TRACE opening={_openingFrames} lateVisible={_openingLateFrames} signIdle={_signIdleFrames} " +
                     $"bgY=[{_openingMaxBgY:F2}..{_openingMinBgY:F2}] lateMin={_openingLateMinBgY:F2} " +
                     $"badOpenAnchor={_openingAnchorBad} badOpenFilter={_openingFilterBad} missingOpen={_openingMissing} " +
                     $"badPostAnchor={_postAnchorBad} badPostFilter={_postFilterBad} missingPost={_postMissing}");
            Check("Opening trace contains >=10 rendered frames from y=600 up to y=41",
                _openingFrames >= 10 && _openingMaxBgY >= 570.0 && _openingMinBgY <= 42.0 && _openingAnchorBad == 0 && _openingMissing == 0,
                $"frames={_openingFrames} bgY=[{_openingMaxBgY:F2}..{_openingMinBgY:F2}] firstBad={_firstOpeningBad}");
            Check("every Opening frame: all 3 bag labels anchored to live BG_Right (not static rest, not delayed to Sign)",
                _openingAnchorBad == 0 && _openingMissing == 0) ;
            Check("every Opening frame: labels visible but non-interactive (MouseFilter Ignore)",
                _openingFilterBad == 0, $"violations={_openingFilterBad}");
            Check("labels are already on-screen while BG_Right is still rising during Opening",
                _openingLateFrames >= 2 && _openingLateMinBgY > 41.5f,
                $"lateFrames={_openingLateFrames} lateMinBgY={_openingLateMinBgY:F2}");
            Check("Sign+Idle: labels stay anchored to live BG_Right and become interactive",
                _signIdleFrames > 0 && _postAnchorBad == 0 && _postMissing == 0 && _postFilterBad == 0,
                $"frames={_signIdleFrames} badAnchor={_postAnchorBad} badFilter={_postFilterBad} firstBad={_firstPostBad}");
            Check("late-opening captures actually taken (mid-rise Options-only / all-3-labels / landing)", mid && allThree && late, $"mid={mid} allThree={allThree} late={late}");

            var reanimIdle = Field<ReanimPlayer>(_menu, "_menu")!;
            var bgRest = reanimIdle.GetTrackTransform("SelectorScreen_BG_Right").Origin;
            var labels = LabelButtons(_menu);
            var flowers = FlowersOf(_menu);
            var grass = Field<ReanimPlayer>(_menu, "_grass");
            Check("Idle: BG_Right at rest (71,41) and 3 bag labels present",
                Gap(bgRest, new Vector2(BgRestX, BgRestY)) <= 0.02f && LabelOrder.All(labels.ContainsKey),
                $"bg={bgRest} labels={string.Join(",", labels.Keys)}");
            Check("Idle: label control sizes equal source Resize rects",
                LabelOrder.All(n => Gap(labels[n].Size, LabelSizes[n]) <= 0.001f),
                string.Join(" ", LabelOrder.Select(n => $"{n}={labels[n].Size}")));
            Check("Idle: labels at BG_Right rest + TrackButton offsets, interactive",
                LabelOrder.All(n => Gap(labels[n].Position, bgRest + LabelOffsets[n]) <= 0.02f &&
                                    labels[n].MouseFilter == Control.MouseFilterEnum.Stop),
                string.Join(" | ", LabelOrder.Select(n => $"{n}={labels[n].Position}")));
            Check("Idle: 3 flower players and leaf player exist", flowers.Count == 3 && grass != null && GodotObject.IsInstanceValid(grass));
            Check("draw order above selector buttons: labels/buttons Z=40, leaves Z=62, flowers Z=63",
                labels.Values.All(b => b.ZIndex == 40) && grass!.ZIndex == 62 && flowers.All(f => f.ZIndex == 63),
                $"labels={string.Join(",", labels.Values.Select(b => b.ZIndex))} leaves={grass!.ZIndex} flowers={string.Join(",", flowers.Select(f => f.ZIndex))}");
            for (var i = 0; i < flowers.Count && i < 3; i++)
            {
                var expected = FlowerVisibleTrack[i];
                var others = FlowerVisibleTrack.Where(n => n != expected).ToArray();
                Check($"Flower{i + 1} (anim_flower{i + 1}) draws authored bloom track {expected} only",
                    flowers[i].CurrentAnimation?.Name == "anim_flower" + (i + 1) &&
                    flowers[i].IsTrackVisibleNow(expected) && others.All(n => !flowers[i].IsTrackVisibleNow(n)),
                    $"anim={flowers[i].CurrentAnimation?.Name} frame={flowers[i].CurrentGlobalFrame} visible={expected}:{flowers[i].IsTrackVisibleNow(expected)} " +
                    $"others=[{string.Join(",", others.Select(n => n + ":" + flowers[i].IsTrackVisibleNow(n)))}]");
                Check($"Flower{i + 1} stays attached to BG_Right live transform (origin offset)",
                    Gap(flowers[i].Position, bgRest - new Vector2(BgRestX, BgRestY)) <= 0.02f,
                    $"pos={flowers[i].Position}");
            }
            var played = Field(_menu, "_flowerPlaying") as IList;
            Check("Idle initial state: no flower popped yet", played != null && played.Cast<bool>().All(v => !v));
            await ShotNow("01_idle_all_blooms");

            // Click each bloom at the original fixed game coordinates (real viewport hit testing).
            for (var i = 0; i < 3; i++)
            {
                var flower = flowers[i];
                var center = FlowerCenters[i];
                var serialBefore = flower.PlaySerial;
                var flagsBefore = (Field(_menu, "_flowerPlaying") as IList)?.Cast<object>().ToArray() ?? Array.Empty<object>();
                await Click(center);
                var flags = Field(_menu, "_flowerPlaying") as IList;
                var started = flags != null && flags[i] is true && flower.IsPlaying && flower.PlaySerial > serialBefore &&
                              Enumerable.Range(0, 3).All(k => k == i || Equals(flags[k], flagsBefore[k]));
                Check($"flower{i + 1}: real click at ({center.X},{center.Y}) pops ONLY this bloom (anim_flower{i + 1})",
                    started, $"flags=[{string.Join(",", flags?.Cast<object>() ?? Array.Empty<object>())}] playing={flower.IsPlaying} serial={serialBefore}->{flower.PlaySerial} anim={flower.CurrentAnimation?.Name}");
                if (!started)
                    continue;
                await NextFrame();
                await NextFrame();
                await NextFrame();
                var cursorMoved = flower.Cursor > 0.01f;
                Check($"flower{i + 1}: pop animation advances at 24 fps (cursor>0)",
                    cursorMoved && flower.CurrentGlobalFrame > flower.CurrentAnimation?.StartFrame,
                    $"cursor={flower.Cursor:F2} frame={flower.CurrentGlobalFrame} start={flower.CurrentAnimation?.StartFrame}");
                await ShotNow($"02_flower{i + 1}_popping");
                var finished = await WaitUntil(() => flower.IsFinished, _fps * 6);
                Check($"flower{i + 1}: PLAY_ONCE_AND_HOLD pop reaches its last frame without loop count increasing",
                    finished && flower.CurrentGlobalFrame == flower.CurrentAnimation?.EndFrame,
                    $"finished={finished} frame={flower.CurrentGlobalFrame} end={flower.CurrentAnimation?.EndFrame}");
                await NextFrame();
                await ShotNow($"03_flower{i + 1}_popped");
                var serialAfter = flower.PlaySerial;
                await Click(center);
                var flagsAfter = Field(_menu, "_flowerPlaying") as IList;
                Check($"flower{i + 1}: second click after pop does not replay (original one-shot)",
                    flower.PlaySerial == serialAfter && !flower.IsPlaying && flagsAfter != null && flagsAfter[i] is true,
                    $"serial={serialAfter}->{flower.PlaySerial} playing={flower.IsPlaying}");
            }
            await ShotNow("04_all_flowers_popped");

            // Help button -> original generic note overlay.
            var help = labels["HelpBag"];
            var helpCenter = help.Position + help.Size * 0.5f;
            MoveMouse(helpCenter);
            await NextFrame();
            Check("after popping petals, HelpBag still receives real hover on its original rect",
                ReferenceEquals(GetViewport().GuiGetHoveredControl(), help) && Flag(help, "_hovered"),
                $"hovered={GetViewport().GuiGetHoveredControl()?.Name.ToString() ?? "null"}");
            PressMouse(helpCenter);
            await NextFrame();
            var helpDown = Flag(help, "_pressed") && help.IsPressedAndHovered;
            ReleaseMouse(helpCenter);
            await NextFrame();
            await NextFrame();
            var overlay = Field<HelpNoteOverlay>(_menu, "_helpOverlay");
            var toast = Field<MenuToast>(_menu, "_toast");
            Check("HelpBag click opens HelpNoteOverlay (no placeholder toast)",
                helpDown && overlay != null && GodotObject.IsInstanceValid(overlay) && overlay.IsInsideTree() &&
                (toast == null || (!toast.Message.Contains("placeholder", StringComparison.OrdinalIgnoreCase) &&
                                   !toast.Message.Contains("暂未实现", StringComparison.Ordinal))),
                $"down={helpDown} overlay={overlay != null} toast={toast?.Message ?? "<null>"}");
            if (overlay == null || !GodotObject.IsInstanceValid(overlay))
            {
                Finish();
                return;
            }
            Check("Help overlay is a full-screen modal at overlay Z=3000",
                overlay.Size == new Vector2(800f, 600f) && overlay.MouseFilter == Control.MouseFilterEnum.Stop && overlay.ZIndex == 3000,
                $"size={overlay.Size} filter={overlay.MouseFilter} z={overlay.ZIndex}");
            Check("Help overlay uses AWARD_HELP_ZOMBIENOTE layout: Main Menu button rect (324,520,156,42)",
                overlay.MainButtonRect == HelpMainButtonRect, $"rect={overlay.MainButtonRect}");
            var expectedLabel = IsChinese ? "主菜单" : "Main Menu";
            Check($"Help overlay [MAIN_MENU_BUTTON] label is localized text '{expectedLabel}'",
                overlay.MainButtonLabel == expectedLabel, $"label={overlay.MainButtonLabel}");
            Check("Help overlay loads background1 + ZombieNote paper + help ink textures",
                Field(overlay, "_background") is Texture2D && Field(overlay, "_paper") is Texture2D && overlay.InkTexture != null);
            Check("Help ink opaque matte was converted to transparent black ink alpha",
                overlay.InkConvertedFromMatte && InkStatsOk(overlay.InkTexture!),
                InkStats(overlay.InkTexture!));
            Check("Help overlay opens with the original 180-tick black fade still running",
                overlay.FadeTicksRemaining is > 150 and <= 180 && overlay.FadeAlpha > 0.8f,
                $"ticks={overlay.FadeTicksRemaining} alpha={overlay.FadeAlpha:F3}");
            Check("Help opens over Idle selector (phase/state preserved)",
                PhaseOf(_menu) == "Idle" && Field(_menu, "_options") == null, $"phase={PhaseOf(_menu)}");
            await ShotNow("05_help_open_fade_start");
            MoveMouse(helpCenter);
            await NextFrame();
            Check("Help overlay modal blocks hover on underlying selector buttons",
                !ReferenceEquals(GetViewport().GuiGetHoveredControl(), help) && !Flag(help, "_hovered"),
                $"hovered={GetViewport().GuiGetHoveredControl()?.Name.ToString() ?? "null"}");
            var midFade = await WaitUntil(() => overlay.FadeAlpha <= 0.55f, _fps * 4);
            await ShotNow("06_help_fade_mid");
            var fadedOut = await WaitUntil(() => overlay.FadeAlpha <= 0.001f, _fps * 5);
            Check("Help black fade runs 180 ticks to fully transparent (~1.8s)",
                midFade && fadedOut && overlay.FadeTicksRemaining == 0 && overlay.FadeAlpha == 0f,
                $"mid={midFade} faded={fadedOut} remaining={overlay.FadeTicksRemaining} alpha={overlay.FadeAlpha:F3}");
            await ShotNow("07_help_full");
            var buttonCenter = overlay.MainButtonRect.GetCenter();
            // The synthetic pointer can race a real OS mouse-motion event on the visible
            // window; retry the hover move a few frames before judging the glow state.
            var hoverOk = false;
            for (var tries = 0; tries < 6 && !hoverOk; tries++)
            {
                MoveMouse(buttonCenter);
                await NextFrame();
                hoverOk = Flag(overlay, "_buttonHovered");
            }
            Check("Help Main Menu button hover glow activates on pointer over button",
                hoverOk, $"hovered={Flag(overlay, "_buttonHovered")}");
            await ShotNow("08_help_hover_main_menu");
            // Press inside the button; dragging out and releasing must not close it.
            PressMouse(buttonCenter);
            await NextFrame();
            MoveMouse(new Vector2(80f, 300f));
            await NextFrame();
            ReleaseMouse(new Vector2(80f, 300f));
            await NextFrame();
            Check("Help Main Menu button: press then release outside does not dismiss",
                Field(_menu, "_helpOverlay") != null && GodotObject.IsInstanceValid(overlay),
                $"overlay={Field(_menu, "_helpOverlay") != null}");
            MoveMouse(buttonCenter);
            await NextFrame();
            PressMouse(buttonCenter);
            await NextFrame();
            ReleaseMouse(buttonCenter);
            await NextFrame();
            await NextFrame();
            Check("Help MAIN MENU button click dismisses overlay, returns to same Idle selector, Options stays closed",
                Field(_menu, "_helpOverlay") == null && !GodotObject.IsInstanceValid(overlay) &&
                PhaseOf(_menu) == "Idle" && Field(_menu, "_options") == null,
                $"field={Field(_menu, "_helpOverlay")?.GetType().Name ?? "null"} valid={GodotObject.IsInstanceValid(overlay)} phase={PhaseOf(_menu)}");
            await ShotNow("09_help_closed_by_button");
            MoveMouse(new Vector2(300f, 592f));
            await NextFrame();
            MoveMouse(helpCenter);
            await NextFrame();
            Check("after Help closes, selector buttons accept real hover again",
                ReferenceEquals(GetViewport().GuiGetHoveredControl(), help) && Flag(help, "_hovered"));
            MoveMouse(new Vector2(300f, 592f));
            await NextFrame();

            // Keyboard paths: reopen with a real click, then Escape / Enter / Space each dismiss.
            foreach (var key in new[] { Key.Escape, Key.Enter, Key.Space })
            {
                await Click(helpCenter);
                await NextFrame();
                var opened = Field<HelpNoteOverlay>(_menu, "_helpOverlay");
                var wasOpen = opened != null && GodotObject.IsInstanceValid(opened);
                PushKey(key);
                await NextFrame();
                await NextFrame();
                var closedAgain = Field(_menu, "_helpOverlay") == null && PhaseOf(_menu) == "Idle" && Field(_menu, "_options") == null;
                Check($"Help dismissed by {key} (AwardScreen KeyDown) returns to Idle; Escape does not open Options",
                    wasOpen && closedAgain,
                    $"wasOpen={wasOpen} field={Field(_menu, "_helpOverlay")?.GetType().Name ?? "null"} options={Field(_menu, "_options")?.GetType().Name ?? "null"} phase={PhaseOf(_menu)}");
                MoveMouse(new Vector2(300f, 592f));
                await NextFrame();
            }
            await ShotNow("10_after_help_keyboard_cycles");

            // Regression: escape from plain Idle still opens Options.
            PushKey(Key.Escape);
            await NextFrame();
            await NextFrame();
            Check("plain Idle Escape still opens OptionsOverlay (unrelated shortcut preserved)",
                Field(_menu, "_options") is OptionsOverlay, $"options={Field(_menu, "_options")?.GetType().Name ?? "null"}");
            PushKey(Key.Escape);
            await NextFrame();
            await NextFrame();
            Check("Options closed again and selector remains Idle",
                Field(_menu, "_options") == null && PhaseOf(_menu) == "Idle");
        }
        catch (Exception exception)
        {
            _failed++;
            GD.PrintErr("R65 EXCEPTION " + exception);
        }
        Finish();
    }

    private static string InkStats(Texture2D texture)
    {
        var image = texture.GetImage();
        image.Convert(Image.Format.Rgba8);
        var data = image.GetData();
        long transparent = 0;
        long ink = 0;
        long coloredInk = 0;
        for (var i = 0; i + 3 < data.Length; i += 4)
        {
            if (data[i + 3] == 0)
                transparent++;
            else
            {
                ink++;
                if (data[i] != 0 || data[i + 1] != 0 || data[i + 2] != 0)
                    coloredInk++;
            }
        }
        return $"size={image.GetWidth()}x{image.GetHeight()} transparentPixels={transparent} inkPixels={ink} nonBlackInk={coloredInk}";
    }

    private static bool InkStatsOk(Texture2D texture)
    {
        var image = texture.GetImage();
        image.Convert(Image.Format.Rgba8);
        if (image.GetWidth() != 529 || image.GetHeight() != 323)
            return false;
        var data = image.GetData();
        long transparent = 0;
        long ink = 0;
        long coloredInk = 0;
        for (var i = 0; i + 3 < data.Length; i += 4)
        {
            if (data[i + 3] == 0)
                transparent++;
            else
            {
                ink++;
                if (data[i] != 0 || data[i + 1] != 0 || data[i + 2] != 0)
                    coloredInk++;
            }
        }
        var total = (long)image.GetWidth() * image.GetHeight();
        return transparent > total / 2 && ink > 1000 && coloredInk == 0;
    }
}
