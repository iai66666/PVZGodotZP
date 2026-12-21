using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Threading.Tasks;
using Godot;
using PVZGodotZP.Core;
using PVZGodotZP.Level;
using PVZGodotZP.UI;
using PVZGodotZP.UI.Menus;
using PVZGodotZP.UI.Startup;

namespace PVZGodotZP.Dev;

/// <summary>r111 real-window probe for the FPS cap, persistent stats overlay and FPS &amp; Display page.</summary>
public partial class R111PerformanceDisplayProbe : Node2D
{
    private const BindingFlags F = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;
    private string _out = "work/r111-perf-display/out/probe";
    private string _case = "smoke";
    private string _tag = "run";
    private int _waitFrames = 90;
    private bool _expectFresh;
    private bool _vsyncOff;
    private int _expectFps = -1;
    private int _expectStats = -1;
    private string _expectLocale = string.Empty;
    private int _checks;
    private int _failures;
    private Vector2 _mouse;
    private bool _leftHeld;

    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        foreach (var raw in OS.GetCmdlineUserArgs())
        {
            if (raw.StartsWith("--out=", StringComparison.Ordinal)) _out = raw[6..];
            else if (raw.StartsWith("--case=", StringComparison.Ordinal)) _case = raw[7..];
            else if (raw.StartsWith("--tag=", StringComparison.Ordinal)) _tag = raw[6..];
            else if (raw.StartsWith("--wait-frames=", StringComparison.Ordinal) && int.TryParse(raw[14..], out var frames)) _waitFrames = Math.Max(1, frames);
            else if (raw == "--expect-fresh") _expectFresh = true;
            else if (raw == "--vsync-off") _vsyncOff = true;
            else if (raw.StartsWith("--expect-fps=", StringComparison.Ordinal) && int.TryParse(raw[13..], out var efps)) _expectFps = efps;
            else if (raw.StartsWith("--expect-stats=", StringComparison.Ordinal) && int.TryParse(raw[15..], out var estats)) _expectStats = estats;
            else if (raw.StartsWith("--expect-locale=", StringComparison.Ordinal)) _expectLocale = raw[16..];
        }
        if (!Path.IsPathRooted(_out))
            _out = Path.Combine(ProjectSettings.GlobalizePath("res://"), _out.Replace('/', Path.DirectorySeparatorChar));
        _out = Path.GetFullPath(_out);
        Directory.CreateDirectory(_out);
        if (DisplayServer.GetName() == "headless")
        {
            GD.PrintErr("R111 ABORT: real window required");
            GetTree().Quit(2);
            return;
        }
        MenuSettings.EnsureLoaded();
        WidescreenLayout.ApplyDisplayMode(MenuSettings.Widescreen16x9);
        GD.Print($"R111 begin case={_case} tag={_tag} out={_out} window={DisplayServer.WindowGetSize()} " +
                 $"visible={GetViewport().GetVisibleRect().Size} fps={MenuSettings.PerformanceFpsLimit} " +
                 $"showStats={MenuSettings.ShowPerformanceStats} wide={MenuSettings.Widescreen16x9} hd={MenuSettings.HdTextures} " +
                 $"engineMaxFps={Engine.MaxFps} locale={StartupLanguage.GetCommandLineOverride()}");
        _ = RunAsync();
    }

    private void Check(string name, bool ok, string detail = "")
    {
        _checks++;
        if (!ok) _failures++;
        var line = $"R111 {(ok ? "PASS" : "FAIL")} {name}" + (detail.Length > 0 ? " | " + detail : "");
        GD.Print(line);
        if (!ok) GD.PrintErr(line);
    }

    private static object? Raw(object? target, string name) => target?.GetType().GetField(name, F)?.GetValue(target);
    private static object? Prop(object? target, string name) => target?.GetType().GetProperty(name, F)?.GetValue(target);
    private static object? Call(object target, string name, params object?[] args) =>
        (target.GetType().GetMethod(name, F) ?? throw new Exception("missing method " + name)).Invoke(target, args);
    private static void SetRaw(object target, string name, object? value) =>
        (target.GetType().GetField(name, F) ?? throw new Exception("missing field " + name)).SetValue(target, value);
    private static bool Near(Vector2 a, Vector2 b, float eps = 0.01f) => MathF.Abs(a.X - b.X) <= eps && MathF.Abs(a.Y - b.Y) <= eps;

    private async Task NextFrame() => await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    private async Task Frames(int n) { for (var i = 0; i < n; i++) await NextFrame(); }

    private async Task WaitSeconds(double seconds)
    {
        // Wall-clock wait: independent of Engine.TimeScale so the Tab slow-motion probe really
        // samples one second of wall time. The tree timer would itself be slowed to 11 s there.
        var sw = System.Diagnostics.Stopwatch.StartNew();
        while (sw.Elapsed.TotalSeconds < seconds)
            await NextFrame();
    }

    private async Task<bool> WaitUntil(Func<bool> condition, int maxFrames = 8000)
    {
        for (var i = 0; i < maxFrames; i++)
        {
            if (condition()) return true;
            await NextFrame();
        }
        return false;
    }

    private void PushMotion(Vector2 point)
    {
        GetViewport().PushInput(new InputEventMouseMotion
        {
            Position = point, GlobalPosition = point, Relative = point - _mouse,
            ButtonMask = _leftHeld ? MouseButtonMask.Left : 0,
        }, true);
        _mouse = point;
    }

    private async Task PressAsync(Vector2 point)
    {
        PushMotion(point);
        await NextFrame();
        _leftHeld = true;
        GetViewport().PushInput(new InputEventMouseButton
        {
            Position = point, GlobalPosition = point, ButtonIndex = MouseButton.Left,
            Pressed = true, ButtonMask = MouseButtonMask.Left,
        }, true);
        await NextFrame();
    }

    private async Task ReleaseAsync()
    {
        var point = _mouse;
        _leftHeld = false;
        GetViewport().PushInput(new InputEventMouseButton
        {
            Position = point, GlobalPosition = point, ButtonIndex = MouseButton.Left,
            Pressed = false, ButtonMask = 0,
        }, true);
        await NextFrame();
    }

    private async Task ClickAsync(Vector2 point)
    {
        await PressAsync(point);
        await ReleaseAsync();
        await Frames(2);
    }

    private async Task PushKeyAsync(Key keycode)
    {
        GetViewport().PushInput(new InputEventKey { Keycode = keycode, PhysicalKeycode = keycode, Pressed = true }, true);
        await NextFrame();
        GetViewport().PushInput(new InputEventKey { Keycode = keycode, PhysicalKeycode = keycode, Pressed = false }, true);
        await NextFrame();
    }

    private async Task<Image?> Shot(string name)
    {
        await Frames(1);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        var image = GetViewport().GetTexture()?.GetImage();
        if (image == null) { Check("shot " + name, false, "null image"); return null; }
        var path = Path.Combine(_out, name + ".png");
        var error = image.SavePng(path);
        GD.Print($"R111 SHOT {name}.png err={error} raw={image.GetWidth()}x{image.GetHeight()}");
        return image;
    }

    private static string ConfigText()
    {
        var path = ProjectSettings.GlobalizePath("user://menu_settings.cfg");
        return File.Exists(path) ? File.ReadAllText(path) : "<missing>";
    }

    private void LogDisplay(string prefix)
    {
        var display = PerformanceDisplay.Instance;
        if (display == null) { GD.Print($"R111 {prefix} display=missing"); return; }
        GD.Print($"R111 {prefix} engine={Engine.MaxFps} applied={display.FpsLimitAppliedBySettings} limit={display.AppliedFpsLimit} " +
                 $"skip={display.FpsLimitSkipReason} stats={display.StatsVisible} fps={display.DisplayedFps} tps={display.DisplayedTps} " +
                 $"lines=[{display.DisplayedFpsText}|{display.DisplayedTpsText}] source={display.DisplayedTpsSource} " +
                 $"font={display.StatsFontName} locale={display.StatsLocale} fillOnly={display.StatsFontIsFillOnly} " +
                 $"scale={display.StatsLayoutScale:0.###} window={display.StatsPhysicalWindow} visible={display.StatsLogicalVisibleSize} " +
                 $"ink={display.StatsInkRectPhysical} marginPx={display.StatsMarginPixels:0.###}");
        var v = Raw(display, "_view") as Control;
        if (v != null)
        {
            var vp = GetViewport();
            GD.Print($"R111 {prefix} view pos={v.Position} size={v.Size} global={v.GetGlobalTransformWithCanvas()} " +
                     $"canvas={vp.GetCanvasTransform()} screen={vp.GetScreenTransform()} final={vp.GetFinalTransform()} " +
                     $"window={GetWindow().Size} contentScale={(int)GetWindow().ContentScaleMode}/{(int)GetWindow().ContentScaleAspect}/{GetWindow().ContentScaleStretch}");
        }
    }

    private static bool IsCountLine(string text, string prefix, int expected)
    {
        return text.StartsWith(prefix, StringComparison.Ordinal) &&
               int.TryParse(text[prefix.Length..], out var value) && value == expected;
    }

    private static string ExpectedLocaleArg()
    {
        foreach (var raw in OS.GetCmdlineUserArgs())
        {
            if (raw.StartsWith("--locale=", StringComparison.Ordinal)) return StartupLanguage.Normalize(raw[9..]);
            if (raw.StartsWith("--startup-language=", StringComparison.Ordinal)) return StartupLanguage.Normalize(raw[19..]);
        }
        return string.Empty;
    }

    private void CheckAnchor(string context, PerformanceDisplay display, Vector2 rootOffset)
    {
        var ink = display.StatsInkRectPhysical;
        var scale = display.StatsLayoutScale;
        var physical = display.StatsPhysicalWindow;
        var margin = PerformanceStatsView.StatsMarginLogical * scale;
        var outline = PerformanceStatsView.OutlinePixelsLogical * scale;
        Check(context + ": ink stays inside the physical window, hugging the bottom-left corner",
            ink.Position.X >= 0f && ink.Position.Y >= 0f && ink.End.X <= physical.X && ink.End.Y <= physical.Y &&
            ink.Position.X <= margin + outline + 0.01f && physical.Y - ink.End.Y <= margin + outline + 0.01f &&
            ink.Position.Y > physical.Y * 0.8f && ink.End.X < physical.X * 0.5f,
            $"ink={ink} window={physical} scale={scale:0.###} marginPx={margin:0.###} offset={rootOffset}");
        if (rootOffset.X > 0.01f)
            Check(context + ": bottom-left is the real viewport edge, not shifted by the optional content offset",
                ink.Position.X < rootOffset.X * scale, $"inkX={ink.Position.X:0.##} offsetPx={rootOffset.X * scale:0.##}");
    }

    private async Task RunUiAsync()
    {
        if (_vsyncOff)
        {
            DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled);
            GD.Print("R111 vsync disabled for FPS measurement case");
        }
        await Frames(4);
        var display = PerformanceDisplay.Instance ?? throw new Exception("PerformanceDisplay autoload missing");
        if (_expectFresh)
        {
            Check("fresh install defaults: fps tier=60, stats OFF",
                MenuSettings.PerformanceFpsLimit == 60 && !MenuSettings.ShowPerformanceStats && !display.StatsVisible,
                $"tier={MenuSettings.PerformanceFpsLimit} stats={MenuSettings.ShowPerformanceStats} visible={display.StatsVisible}");
            Check("fresh normal window applies Engine.MaxFps=60 at startup",
                display.FpsLimitAppliedBySettings && display.AppliedFpsLimit == 60 && Engine.MaxFps == 60,
                $"engine={Engine.MaxFps} applied={display.AppliedFpsLimit} owned={display.FpsLimitAppliedBySettings} skip={display.FpsLimitSkipReason}");
        }
        var locale = ExpectedLocaleArg();
        GD.Print($"R111 ui start localeArg={locale} wide={MenuSettings.Widescreen16x9} fps={MenuSettings.PerformanceFpsLimit} show={MenuSettings.ShowPerformanceStats} engine={Engine.MaxFps}");
        Check("stats autoload is the top CanvasLayer (above fade layer 100)",
            PerformanceDisplay.OverlayLayer > 100 && display.Layer == PerformanceDisplay.OverlayLayer,
            $"layer={display.Layer}");
        var menu = GD.Load<PackedScene>("res://src/Scenes/MainMenu.tscn")?.Instantiate<SelectorMenuScreen>()
                   ?? throw new Exception("MainMenu.tscn missing");
        AddChild(menu);
        var idle = await WaitUntil(() => Raw(menu, "_phase")?.ToString() == "Idle", 5000);
        Check("ui: main menu reaches Idle", idle, $"phase={Raw(menu, "_phase")}");
        if (!idle) return;
        await Frames(5);
        var visible = GetViewport().GetVisibleRect().Size;
        var rootOffset = WidescreenLayout.ContentOffset(visible);
        var wide = MenuSettings.Widescreen16x9;
        var expectedKind = wide ? WidescreenArt.ChallengeWideKind : "original_800";
        Check("ui: logical viewport and content offset match the persisted 16:9/4:3 mode",
            wide ? (visible.X >= 1065.5f && visible.X <= 1066.6667f && Mathf.Abs(visible.Y - 600f) < 0.1f && rootOffset.X > 0.5f && Near(menu.Position, rootOffset))
                 : (Near(visible, new Vector2(800f, 600f)) && Near(rootOffset, Vector2.Zero) && Near(menu.Position, Vector2.Zero)),
            $"window={DisplayServer.WindowGetSize()} visible={visible} offset={rootOffset} menuPos={menu.Position}");
        Check("ui: stats overlay stays hidden by default before the user opens it",
            _expectFresh ? !display.StatsVisible : display.StatsVisible == MenuSettings.ShowPerformanceStats);
        await Shot("r111_" + _tag + "_main_menu_before");

        Call(menu, "OpenOptions");
        await Frames(5);
        var options = Raw(menu, "_options") as OptionsOverlay;
        Check("ui: main Options overlay opens", options != null && GodotObject.IsInstanceValid(options));
        if (options == null) return;
        await ClickAsync(rootOffset + OptionsOverlay.MoreSettingsButtonRect.GetCenter());
        await Frames(6);
        var page = menu.ActiveMoreSettings;
        Check("ui: real click on Options' More Settings stone opens the normal page",
            page != null && menu.IsMoreSettingsOpen() && Raw(menu, "_options") == null);
        if (page == null) return;
        Check("r109 main rows and HotkeysButtonRect/Back rect remain byte-identical",
            page.SettingRowCount == 4 && page.FirstSettingRowId == "widescreen16x9" && page.LastSettingRowId == "autoCollect" &&
            MoreSettingsPage.HotkeysButtonRect == new Rect2(295f, 372f, 209f, 46f) &&
            MoreSettingsPage.BackButtonRect == new Rect2(218f, 432f, 360f, 100f),
            $"rows={page.SettingRowCount} hotkeys={MoreSettingsPage.HotkeysButtonRect} back={MoreSettingsPage.BackButtonRect}");
        var mainRects = new[]
        {
            MoreSettingsPage.WidescreenCheckboxRect, MoreSettingsPage.HdTexturesCheckboxRect,
            MoreSettingsPage.BigSunCheckboxRect, MoreSettingsPage.AutoCollectCheckboxRect,
            MoreSettingsPage.FpsDisplayButtonRect, MoreSettingsPage.HotkeysButtonRect, MoreSettingsPage.BackButtonRect,
        };
        var layoutOk = MoreSettingsPage.FpsDisplayButtonRect == new Rect2(70f, 372f, 209f, 46f);
        for (var i = 0; i < mainRects.Length; i++)
        {
            var r = mainRects[i];
            if (r.Position.X < 0f || r.Position.Y < 0f || r.End.X > 800f || r.End.Y > 600f) layoutOk = false;
            for (var j = i + 1; j < mainRects.Length; j++)
                if (r.Intersects(mainRects[j])) layoutOk = false;
        }
        Check("ui: new FPS & Display stone fits left of Hotkeys, inside 800x600, with no overlap", layoutOk,
            $"fps={MoreSettingsPage.FpsDisplayButtonRect} hotkeys={MoreSettingsPage.HotkeysButtonRect}");
        Check("ui: FPS subpage shares the original 800x600 / 9-slice background and zero page position (normal, not dragged)",
            page.BackgroundKind == expectedKind && Near(page.Position, Vector2.Zero) && Near(page.Size, new Vector2(800f, 600f)) &&
            typeof(MoreSettingsPage).GetField("_dialogDrag", F) == null,
            $"kind={page.BackgroundKind} expected={expectedKind} pos={page.Position}");
        await Shot("r111_" + _tag + "_more_settings_main");

        await ClickAsync(rootOffset + MoreSettingsPage.FpsDisplayButtonRect.GetCenter());
        await Frames(3);
        Check("ui: original-stone FPS & Display entry opens its subpage on the same live page",
            page.FpsDisplayPageOpen && !page.HotkeysPageOpen && GodotObject.IsInstanceValid(page) && menu.IsMoreSettingsOpen());
        var optionList = new List<int>();
        for (var i = 0; i < page.FpsLimitOptionCount; i++) optionList.Add(page.FpsLimitOptionAt(i));
        Check("ui: exactly four selectable tiers in order 30/60/120/240 with default 60 active",
            page.FpsLimitOptionCount == 4 && string.Join(",", optionList) == "30,60,120,240" && page.SelectedFpsLimit == 60,
            $"options=[{string.Join(",", optionList)}] selected={page.SelectedFpsLimit}");
        var cycleRect = MoreSettingsPage.FpsLimitCycleButtonRect;
        var subRects = new List<Rect2> { cycleRect, MoreSettingsPage.ShowPerformanceStatsCheckboxRect, MoreSettingsPage.BackButtonRect };
        var subLayoutOk = cycleRect == new Rect2(295f, 130f, 209f, 46f) &&
                         typeof(MoreSettingsPage).GetMethod("FpsLimitButtonRectAt", F) == null;
        for (var i = 0; i < subRects.Count; i++)
        {
            var r = subRects[i];
            if (r.Position.X < 0f || r.Position.Y < 0f || r.End.X > 800f || r.End.Y > 600f) subLayoutOk = false;
            for (var j = i + 1; j < subRects.Count; j++)
                if (r.Intersects(subRects[j])) subLayoutOk = false;
        }
        var pageChinese = page.Localization?.IsChinese == true;
        Check("ui: compact single 209x46 stone cycle button (no four-button row), with stats + Back non-overlapping", subLayoutOk,
            $"cycleRect={cycleRect} fpsRects=[{string.Join(";", subRects)}]");
        Check("ui: the single button initially shows the current value 60 in the locale-appropriate caption",
            page.FpsLimitCycleLabel == (pageChinese ? "帧率上限: 60" : "FPS Limit: 60"),
            $"label=[{page.FpsLimitCycleLabel}] chinese={pageChinese}");
        Check("ui: stats default OFF in the subpage; subpage retains zero position and no drag state",
            !page.ShowPerformanceStatsSetting && Near(page.Position, Vector2.Zero) && typeof(MoreSettingsPage).GetField("_dialogDrag", F) == null);
        await Shot("r111_" + _tag + "_fps_subpage_default");

        await ClickAsync(rootOffset + MoreSettingsPage.ShowPerformanceStatsCheckboxRect.GetCenter());
        await Frames(3);
        Check("ui: real stats checkbox click turns the setting ON and persists video/show_perf_stats=true",
            MenuSettings.ShowPerformanceStats && ConfigText().Contains("show_perf_stats=true") && display.StatsVisible,
            $"setting={MenuSettings.ShowPerformanceStats} overlay={display.StatsVisible}");
        var sampled = await WaitUntil(() => display.DisplayedFps > 0 && display.DisplayedTps > 0, 240);
        Check("ui: live readout samples both FPS and TPS within ~0.25s update cadence", sampled,
            $"fps={display.DisplayedFps} tps={display.DisplayedTps} source={display.DisplayedTpsSource}");
        await WaitSeconds(1.05);
        LogDisplay("ui-stats-on");
        Check("ui: two lines use the exact FPS:{n} / TPS:{n} text format and match the sampled properties",
            IsCountLine(display.DisplayedFpsText, "FPS:", display.DisplayedFps) &&
            IsCountLine(display.DisplayedTpsText, "TPS:", display.DisplayedTps));
        Check("ui: stats readout follows the configured locale font (CN cn19 / EN original Dwarven18 GreenInset)",
            locale.Length == 0 ? display.StatsLocale.Length > 0 :
                (StartupLanguage.IsChinese(locale)
                    ? display.StatsFontIsChinese && display.StatsFontName == "cn19" && !display.StatsFontIsFillOnly && display.StatsFillColor == PerformanceStatsView.CnStatsGreen
                    : !display.StatsFontIsChinese && display.StatsFontName == "DwarvenTodcraft18GreenInset" && display.StatsFontIsFillOnly && display.StatsFillColor == Colors.White),
            $"want={locale} locale={display.StatsLocale} font={display.StatsFontName} fillOnly={display.StatsFontIsFillOnly} fill={display.StatsFillColor}");
        Check("ui: text is rendered as fill + black outline (no shadow), with outline thickness 1 logical px",
            PerformanceStatsView.OutlinePixelsLogical == 1 && (display.StatsFontIsChinese || display.StatsFontIsFillOnly),
            $"outline={PerformanceStatsView.OutlinePixelsLogical}px fillOnly={display.StatsFontIsFillOnly}");
        CheckAnchor("ui: stats on menu overlay", display, rootOffset);
        var overlayView = Raw(display, "_view") as Control;
        Check("ui: stats surface ignores mouse input (all menus stay clickable)", overlayView != null && overlayView.MouseFilter == Control.MouseFilterEnum.Ignore);
        await Shot("r111_" + _tag + "_fps_subpage_stats_on");

        // Real clicks on the ONE cycle button: starting at default 60, the persisted order and the
        // visible caption must follow 60 -> 120 -> 240 -> 30 -> 60 -> 120 (all four plus wrap).
        var cycleSequence = new[] { 120, 240, 30, 60, 120 };
        for (var step = 0; step < cycleSequence.Length; step++)
        {
            var value = cycleSequence[step];
            var previous = MenuSettings.PerformanceFpsLimit;
            await ClickAsync(rootOffset + MoreSettingsPage.FpsLimitCycleButtonRect.GetCenter());
            await Frames(3);
            Check($"ui: cycle click {step + 1} advances {previous}->{value}, stores video/max_fps={value}, and shows {value} on the button",
                page.SelectedFpsLimit == value && page.FpsLimitCycleLabel.Contains(value.ToString()) && ConfigText().Contains("max_fps=" + value),
                $"label=[{page.FpsLimitCycleLabel}] selected={page.SelectedFpsLimit} engine={Engine.MaxFps} owned={display.FpsLimitAppliedBySettings} skip={display.FpsLimitSkipReason}");
            if (display.FpsLimitAppliedBySettings)
                Check($"ui: cycle tier {value} applies Engine.MaxFps={value}", Engine.MaxFps == value && display.AppliedFpsLimit == value,
                    $"engine={Engine.MaxFps} applied={display.AppliedFpsLimit}");
            else
                Check($"ui: fixed-fps/override run keeps Engine.MaxFps untouched when cycle reaches {value}",
                    display.FpsLimitSkipReason != "none", $"reason={display.FpsLimitSkipReason} engine={Engine.MaxFps}");
            await WaitSeconds(1.15);
            LogDisplay("ui-tier-" + value);
            if (display.FpsLimitAppliedBySettings)
                Check($"ui: measured stats FPS reflects the {value} cap after the cycle click",
                    display.DisplayedFps >= value - 4 && display.DisplayedFps <= value + 2,
                    $"shown={display.DisplayedFps} limit={value} vsync={DisplayServer.WindowGetVsyncMode()}");
            CheckAnchor($"ui: stats on tier {value}", display, rootOffset);
            await Shot($"r111_{_tag}_fps_cycle{step + 1}_{value}");
        }

        // The five-step sequence above ends on the well-known persisted state tier 120 + ON.
        Check("ui: final choice before leaving is persisted tier 120",
            MenuSettings.PerformanceFpsLimit == 120 && ConfigText().Contains("max_fps=120"), $"cfg=[{ConfigText().Replace('\n', ' ')}]");
        await ClickAsync(rootOffset + MoreSettingsPage.ShowPerformanceStatsCheckboxRect.GetCenter());
        await Frames(3);
        Check("ui: second click turns stats OFF, persists false, and hides the overlay immediately",
            !MenuSettings.ShowPerformanceStats && ConfigText().Contains("show_perf_stats=false") && !display.StatsVisible);
        await Shot("r111_" + _tag + "_fps_subpage_stats_off");
        await ClickAsync(rootOffset + MoreSettingsPage.ShowPerformanceStatsCheckboxRect.GetCenter());
        await WaitUntil(() => display.DisplayedFps > 0 && display.DisplayedTps > 0, 240);
        Check("ui: third click turns stats ON again and persists true",
            MenuSettings.ShowPerformanceStats && ConfigText().Contains("show_perf_stats=true") && display.StatsVisible);
        await WaitSeconds(1.15);
        LogDisplay("ui-stats-final");
        Check("ui: readout settles back at the persisted 120 tier after stats are re-enabled",
            display.DisplayedFps >= 116 && display.DisplayedFps <= 122 && display.DisplayedTps >= 80 && display.DisplayedTps <= 112,
            $"fps={display.DisplayedFps} tps={display.DisplayedTps} limit=120");
        CheckAnchor("ui: stats with tier 120 once re-enabled", display, rootOffset);
        await Shot("r111_" + _tag + "_fps_subpage_stats_final");

        await ClickAsync(rootOffset + MoreSettingsPage.BackButtonRect.GetCenter());
        await Frames(3);
        Check("ui: Back on FPS subpage returns to the main More Settings page (same page object, stats still visible)",
            !page.FpsDisplayPageOpen && GodotObject.IsInstanceValid(page) && menu.IsMoreSettingsOpen() && display.StatsVisible);
        await Shot("r111_" + _tag + "_more_settings_stats_on");
        await ClickAsync(rootOffset + MoreSettingsPage.HotkeysButtonRect.GetCenter());
        await Frames(2);
        Check("ui: r109 Hotkeys entry/geometry still opens its 15-row subpage with stats visible (r138)",
            page.HotkeysPageOpen && page.HotkeyRowCount == 15 && display.StatsVisible);
        await Shot("r111_" + _tag + "_hotkeys_stats_on");
        await ClickAsync(rootOffset + MoreSettingsPage.BackButtonRect.GetCenter());
        await Frames(2);
        Check("ui: Hotkeys Back returns to main page", !page.HotkeysPageOpen && GodotObject.IsInstanceValid(page));
        await ClickAsync(rootOffset + MoreSettingsPage.BackButtonRect.GetCenter());
        await Frames(5);
        var optionsAgain = Raw(menu, "_options") as OptionsOverlay;
        Check("ui: main page Back returns to Options; stats overlay remains on top of the Options dialog",
            !menu.IsMoreSettingsOpen() && optionsAgain != null && GodotObject.IsInstanceValid(optionsAgain) && display.StatsVisible);
        await Shot("r111_" + _tag + "_options_stats_on");
        LogDisplay("ui-end");
    }

    private async Task RunPersistAsync()
    {
        await Frames(4);
        var display = PerformanceDisplay.Instance ?? throw new Exception("PerformanceDisplay autoload missing");
        if (_expectFps >= 0)
        {
            Check("persist: next process loads video/max_fps from cfg and uses it at startup",
                MenuSettings.PerformanceFpsLimit == _expectFps && display.AppliedFpsLimit == _expectFps && Engine.MaxFps == _expectFps && display.FpsLimitAppliedBySettings,
                $"setting={MenuSettings.PerformanceFpsLimit} applied={display.AppliedFpsLimit} engine={Engine.MaxFps} owned={display.FpsLimitAppliedBySettings} skip={display.FpsLimitSkipReason}");
        }
        if (_expectStats >= 0)
        {
            var expected = _expectStats == 1;
            Check("persist: next process restores video/show_perf_stats from cfg and overlay visibility tracks it",
                MenuSettings.ShowPerformanceStats == expected && display.StatsVisible == expected,
                $"setting={MenuSettings.ShowPerformanceStats} overlay={display.StatsVisible} expected={expected}");
        }
        await WaitSeconds(1.1);
        LogDisplay("persist");
        if (display.StatsVisible)
        {
            var locale = _expectLocale.Length > 0 ? _expectLocale : ExpectedLocaleArg();
            if (locale.Length > 0)
                Check("persist: restored overlay picks the locale font without any More Settings page open",
                    StartupLanguage.IsChinese(locale)
                        ? display.StatsFontIsChinese && display.StatsFontName == "cn19"
                        : !display.StatsFontIsChinese && display.StatsFontName == "DwarvenTodcraft18GreenInset" && display.StatsFontIsFillOnly,
                    $"want={locale} locale={display.StatsLocale} font={display.StatsFontName}");
            Check("persist: restored overlay is live (real FPS and TPS samples, two formatted lines)",
                display.DisplayedFps > 0 && display.DisplayedTps > 0 &&
                IsCountLine(display.DisplayedFpsText, "FPS:", display.DisplayedFps) &&
                IsCountLine(display.DisplayedTpsText, "TPS:", display.DisplayedTps),
                $"fps={display.DisplayedFps} tps={display.DisplayedTps} source={display.DisplayedTpsSource}");
            CheckAnchor("persist: restored overlay on title/default boot screen", display, new Vector2(Math.Max(0f, (display.StatsLogicalVisibleSize.X - 800f) * 0.5f), 0f));
        }
        await Shot("r111_" + _tag + "_persist_boot");
    }

    private async Task<LevelScene?> SpawnBattleLevelAsync()
    {
        var level = GD.Load<PackedScene>("res://src/Scenes/LevelScene.tscn")?.Instantiate<LevelScene>()
                    ?? throw new Exception("LevelScene.tscn missing");
        SetRaw(level, "_levelId", "1-1");
        SetRaw(level, "_seed", 12345u);
        SetRaw(level, "_startPhase", "battle");
        SetRaw(level, "_autoChooser", true);
        AddChild(level);
        var reached = await WaitUntil(() =>
            Raw(level, "_runtime") is LevelRuntime rt && rt.Phase == LevelPhase.Battle, 8000);
        Check("battle: real LevelScene reaches Battle", reached, $"phase={Prop(Raw(level, "_runtime"), "Phase")}");
        if (!reached) return null;
        await Frames(4);
        return level;
    }

    private async Task RunBattleAsync()
    {
        await Frames(4);
        var display = PerformanceDisplay.Instance ?? throw new Exception("PerformanceDisplay autoload missing");
        Check("battle: stats setting is ON from cfg before spawning the level", MenuSettings.ShowPerformanceStats && display.StatsVisible,
            $"setting={MenuSettings.ShowPerformanceStats} overlay={display.StatsVisible}");
        var level = await SpawnBattleLevelAsync();
        if (level == null) return;
        var runtime = (LevelRuntime)Raw(level, "_runtime")!;
        Check("battle: persisted FPS tier survives LevelScene._Ready (scene no longer forces 60)",
            display.FpsLimitAppliedBySettings && Engine.MaxFps == MenuSettings.PerformanceFpsLimit && Engine.MaxFps == display.AppliedFpsLimit,
            $"engine={Engine.MaxFps} cfg={MenuSettings.PerformanceFpsLimit} applied={display.AppliedFpsLimit} owned={display.FpsLimitAppliedBySettings}");
        await WaitSeconds(0.5);
        var tick0 = runtime.Tick;
        var wallSw = System.Diagnostics.Stopwatch.StartNew();
        await WaitSeconds(1.1);
        wallSw.Stop();
        var actualTicks = runtime.Tick - tick0;
        var measuredTps = actualTicks / wallSw.Elapsed.TotalSeconds;
        LogDisplay("battle-normal");
        GD.Print($"R111 battle-normal actual ticks={actualTicks} elapsedMs={wallSw.ElapsedMilliseconds} avgTps={measuredTps:0.0} battleTick={runtime.BattleTick} engineTimeScale={Engine.TimeScale}");
        Check("battle normal: overlay switches to real simulation ticks, not engine physics frames",
            display.IsSimulationTpsSource && display.DisplayedTpsSource == "simulation" && display.StatsVisible);
        Check("battle normal: displayed TPS reflects the actual ~100 Hz runtime ticks",
            display.DisplayedTps >= 82 && display.DisplayedTps <= 112 && Math.Abs(display.DisplayedTps - measuredTps) <= 8.0,
            $"shown={display.DisplayedTps} measured={measuredTps:0.0} actual={actualTicks} over={wallSw.Elapsed.TotalSeconds:0.00}s");
        Check("battle normal: FPS readout tracks the configured 120 cap in-scene",
            display.DisplayedFps >= 108 && display.DisplayedFps <= 122 && Engine.MaxFps == 120,
            $"fps={display.DisplayedFps} engineMax={Engine.MaxFps} vsync={DisplayServer.WindowGetVsyncMode()}");
        CheckAnchor("battle normal", display, WidescreenLayout.ContentOffset(GetViewport().GetVisibleRect().Size));
        await Shot("r111_" + _tag + "_battle_normal");

        await PushKeyAsync(Key.Tab);
        await Frames(2);
        Check("battle slow: 1st real Tab enables Engine.TimeScale=0.3 (Slow stage, 30 TPS target)",
            level.SlowModeActive && level.BattleSpeedStage == SpeedStage.Slow && Math.Abs(Engine.TimeScale - LevelScene.SlowModeTimeScale) < 1e-5,
            $"active={level.SlowModeActive} timeScale={Engine.TimeScale}");
        await WaitSeconds(0.4);
        var slowTick0 = runtime.Tick;
        wallSw.Restart();
        await WaitSeconds(1.15);
        wallSw.Stop();
        var slowTicks = runtime.Tick - slowTick0;
        var slowMeasured = slowTicks / wallSw.Elapsed.TotalSeconds;
        LogDisplay("battle-slow");
        GD.Print($"R111 battle-slow actual ticks={slowTicks} elapsedMs={wallSw.ElapsedMilliseconds} avgTps={slowMeasured:0.0} battleTick={runtime.BattleTick} engineTimeScale={Engine.TimeScale}");
        Check("battle slow: overlay stays on actual simulation ticks and falls to ~30 TPS while rendering continues",
            display.IsSimulationTpsSource && display.DisplayedTpsSource == "simulation" && display.StatsVisible &&
            display.DisplayedTps >= 19 && display.DisplayedTps <= 43 && display.DisplayedTps * 2 < 100 &&
            Math.Abs(display.DisplayedTps - slowMeasured) <= 6.0,
            $"shown={display.DisplayedTps} measured={slowMeasured:0.0} actual={slowTicks} fps={display.DisplayedFps}");
        Check("battle slow: game clock slows while the measured render FPS stays near the 120 cap",
            display.DisplayedFps >= 105 && display.DisplayedFps <= 123, $"fps={display.DisplayedFps}");
        await Shot("r111_" + _tag + "_battle_slow");

        await PushKeyAsync(Key.Tab);
        await Frames(2);
        Check("battle fast: 2nd real Tab enters Engine.TimeScale=2.0 (Fast stage, 200 TPS target, r138)",
            level.FastModeActive && level.BattleSpeedStage == SpeedStage.Fast && !level.SlowModeActive &&
            Math.Abs(Engine.TimeScale - LevelScene.FastModeTimeScale) < 1e-5,
            $"fast={level.FastModeActive} timeScale={Engine.TimeScale}");
        await WaitSeconds(0.4);
        var fastTick0 = runtime.Tick;
        wallSw.Restart();
        await WaitSeconds(1.15);
        wallSw.Stop();
        var fastTicks = runtime.Tick - fastTick0;
        var fastMeasured = fastTicks / wallSw.Elapsed.TotalSeconds;
        LogDisplay("battle-fast");
        GD.Print($"R111 battle-fast actual ticks={fastTicks} elapsedMs={wallSw.ElapsedMilliseconds} avgTps={fastMeasured:0.0} battleTick={runtime.BattleTick} engineTimeScale={Engine.TimeScale}");
        Check("battle fast: overlay stays on actual simulation ticks and rises to ~200 TPS from the real 100 Hz ticks",
            display.IsSimulationTpsSource && display.DisplayedTpsSource == "simulation" && display.StatsVisible &&
            display.DisplayedTps >= 150 && display.DisplayedTps <= 250 && display.DisplayedTps > 130 &&
            Math.Abs(display.DisplayedTps - fastMeasured) <= 15.0,
            $"shown={display.DisplayedTps} measured={fastMeasured:0.0} actual={fastTicks} fps={display.DisplayedFps}");
        Check("battle fast: render FPS stays live and is not multiplied/divided by the 2.0 time scale",
            display.DisplayedFps >= 60 && display.DisplayedFps <= 130, $"fps={display.DisplayedFps}");
        await Shot("r111_" + _tag + "_battle_fast");

        await PushKeyAsync(Key.Tab);
        await Frames(2);
        Check("battle speed normal: 3rd real Tab restores Engine.TimeScale=1 (Normal stage)",
            level.BattleSpeedStage == SpeedStage.Normal && !level.SlowModeActive && !level.FastModeActive &&
            Math.Abs(Engine.TimeScale - 1.0) < 1e-5, $"timeScale={Engine.TimeScale}");
        await WaitSeconds(1.15);
        LogDisplay("battle-restored");
        Check("battle restored: TPS returns to ~100 from real ticks", display.DisplayedTpsSource == "simulation" && display.DisplayedTps >= 86 && display.DisplayedTps <= 112,
            $"shown={display.DisplayedTps}");

        Call(level, "SetPaused", true, false);
        await Frames(3);
        await WaitSeconds(1.25);
        LogDisplay("battle-paused");
        Check("battle pause overlay: stats remain visible and TPS truthfully falls to 0 because the board is frozen",
            display.StatsVisible && display.IsSimulationTpsSource && Raw(level, "_paused") is true && display.DisplayedTps <= 1,
            $"paused={Raw(level, "_paused")} tps={display.DisplayedTps} source={display.DisplayedTpsSource}");
        CheckAnchor("battle pause", display, WidescreenLayout.ContentOffset(GetViewport().GetVisibleRect().Size));
        await Shot("r111_" + _tag + "_battle_pause");
        Call(level, "SetPaused", false, false);
        await Frames(3);
        await WaitSeconds(1.15);
        LogDisplay("battle-unpaused");
        Check("battle unpause: real TPS returns to ~100", display.IsSimulationTpsSource && display.DisplayedTps >= 86 && display.DisplayedTps <= 112,
            $"tps={display.DisplayedTps}");

        // Native reward path used by r107: start/collect the actual level award, then let the
        // real frame loop advance the award fade for >230 ticks.
        var started = (bool)(Call(runtime, "StartLevelAwardForTest", 400f, 240f) ?? false);
        var collected = (bool)(Call(runtime, "CollectLevelAward") ?? false);
        var steps = 0;
        while (runtime.Phase == LevelPhase.Battle && steps++ < 5000) Call(runtime, "Step");
        Check("reward: native level award path reaches Won", started && collected && runtime.Phase == LevelPhase.Won,
            $"started={started} collected={collected} phase={runtime.Phase} steps={steps}");
        var awardReady = await WaitUntil(() => runtime.AwardScreenTicks >= 230, 3000);
        Check("reward: AwardScreen fade completes while the stats overlay stays visible", awardReady && display.StatsVisible,
            $"awardTicks={runtime.AwardScreenTicks} stats={display.StatsVisible}");
        await WaitSeconds(1.15);
        LogDisplay("battle-reward");
        Check("reward: real simulation ticks continue on AwardScreen and overlay still shows live ~100 TPS",
            display.StatsVisible && display.IsSimulationTpsSource && display.DisplayedTpsSource == "simulation" && display.DisplayedTps >= 84 && display.DisplayedTps <= 112,
            $"tps={display.DisplayedTps} fps={display.DisplayedFps} source={display.DisplayedTpsSource}");
        CheckAnchor("reward AwardScreen", display, WidescreenLayout.ContentOffset(GetViewport().GetVisibleRect().Size));
        await Shot("r111_" + _tag + "_reward");

        if (Math.Abs(Engine.TimeScale - 1.0) > 1e-5) Engine.TimeScale = 1.0;
        level.QueueFree();
        await Frames(4);
        await WaitSeconds(1.15);
        LogDisplay("after-level");
        Check("after leaving the level: overlay returns to engine physics sampling and stays visible",
            display.StatsVisible && !display.IsSimulationTpsSource && display.DisplayedTpsSource == "physics" && display.DisplayedTps >= 80 && display.DisplayedTps <= 115,
            $"tps={display.DisplayedTps} source={display.DisplayedTpsSource}");
    }

    private async Task RunPagesAsync()
    {
        _vsyncOff = false;
        await Frames(4);
        var display = PerformanceDisplay.Instance ?? throw new Exception("PerformanceDisplay autoload missing");
        GD.Print($"R111 pages start stats={display.StatsVisible} fps={MenuSettings.PerformanceFpsLimit} wide={MenuSettings.Widescreen16x9} engine={Engine.MaxFps}");
        Check("pages: stats are ON from cfg at boot", MenuSettings.ShowPerformanceStats && display.StatsVisible);

        // 1) Title.
        var title = GD.Load<PackedScene>("res://src/Scenes/TitleScene.tscn")?.Instantiate<TitleScreen>()
                    ?? throw new Exception("TitleScene.tscn missing");
        AddChild(title);
        var titleReady = await WaitUntil(() => Raw(title, "_phase")?.ToString() == "Title" &&
                                                 (bool)(Raw(title, "_loadingComplete") ?? false), 3500);
        Check("pages: real TitleScreen reaches its ready Title phase", titleReady, $"phase={Raw(title, "_phase")}");
        await WaitSeconds(0.55);
        LogDisplay("page-title");
        Check("pages: stats overlay visible with live readout on Title", display.StatsVisible && display.DisplayedFps > 0 && display.DisplayedTps > 0);
        CheckAnchor("title", display, WidescreenLayout.ContentOffset(GetViewport().GetVisibleRect().Size));
        await Shot("r111_" + _tag + "_title");
        title.QueueFree();
        await Frames(4);

        // Use an advanced profile so Store/Almanac entries are available in this isolated appdata.
        var profile = UserProfileStore.LoadOrCreate();
        profile.Level = 25;
        profile.Coins = 500;
        profile.AdventureFinished = false;
        UserProfileStore.Save(profile);

        // 2) Main menu (the level-selection hub).
        var menu = GD.Load<PackedScene>("res://src/Scenes/MainMenu.tscn")?.Instantiate<SelectorMenuScreen>()
                   ?? throw new Exception("MainMenu.tscn missing");
        AddChild(menu);
        var menuIdle = await WaitUntil(() => Raw(menu, "_phase")?.ToString() == "Idle", 5000);
        Check("pages: main menu reaches Idle", menuIdle, $"phase={Raw(menu, "_phase")}");
        if (!menuIdle) return;
        await WaitSeconds(0.5);
        LogDisplay("page-main-menu");
        Check("pages: stats overlay visible with live readout on MainMenu", display.StatsVisible && display.DisplayedFps > 0 && display.DisplayedTps > 0);
        CheckAnchor("main menu", display, WidescreenLayout.ContentOffset(GetViewport().GetVisibleRect().Size));
        await Shot("r111_" + _tag + "_main_menu");

        // 3) Almanac overlay.
        Call(menu, "OpenAlmanac", false);
        await Frames(8);
        var almanac = Raw(menu, "_almanacOverlay") as Control;
        Check("pages: MainMenu Almanac overlay opens via the real menu flow", almanac != null && GodotObject.IsInstanceValid(almanac) && almanac.IsVisibleInTree());
        if (almanac != null)
        {
            await WaitSeconds(1.25);
            LogDisplay("page-almanac");
            Check("pages: stats overlay stays visible above the Almanac overlay", display.StatsVisible && display.DisplayedFps > 0 && display.DisplayedTps > 0 && menu.IsAlmanacOverlayOpen());
            await Shot("r111_" + _tag + "_almanac");
        }
        menu.QueueFree();
        await Frames(4);

        // 4) Store overlay (new Menu with the already-saved level-25 profile).
        menu = GD.Load<PackedScene>("res://src/Scenes/MainMenu.tscn")?.Instantiate<SelectorMenuScreen>()
               ?? throw new Exception("MainMenu.tscn missing (store pass)");
        AddChild(menu);
        var storeMenuIdle = await WaitUntil(() => Raw(menu, "_phase")?.ToString() == "Idle", 5000);
        Check("pages: main menu restarts Idle for Store coverage", storeMenuIdle);
        if (!storeMenuIdle) return;
        Call(menu, "OpenStore");
        await Frames(8);
        var store = Raw(menu, "_storeOverlay") as Control;
        Check("pages: MainMenu Store overlay opens via the real menu flow", store != null && GodotObject.IsInstanceValid(store) && store.IsVisibleInTree(),
            $"store={(store == null ? "null" : store.Name.ToString())}");
        if (store != null)
        {
            await WaitSeconds(1.25);
            LogDisplay("page-store");
            Check("pages: stats overlay stays visible above the Store overlay", display.StatsVisible && display.DisplayedFps > 0 && display.DisplayedTps > 0);
            await Shot("r111_" + _tag + "_store");
        }
        menu.QueueFree();
        await Frames(4);
    }

    private async Task RunGuardAsync()
    {
        await Frames(3);
        var display = PerformanceDisplay.Instance ?? throw new Exception("PerformanceDisplay autoload missing");
        var before = Engine.MaxFps;
        var guarded = !display.FpsLimitAppliedBySettings && display.FpsLimitSkipReason != "none";
        Check("guard: persisted FPS tier did not claim ownership of Engine.MaxFps in a guarded run", guarded,
            $"engine={before} owned={display.FpsLimitAppliedBySettings} reason={display.FpsLimitSkipReason} cfgTier={MenuSettings.PerformanceFpsLimit}");
        var originalSetting = MenuSettings.PerformanceFpsLimit;
        foreach (var tier in new[] { 30, 60, 120, 240 })
        {
            MenuSettings.PerformanceFpsLimit = tier;
            var applied = display.ApplySettingsFpsLimit("guard-tier-" + tier);
            Check($"guard: selecting tier {tier} still leaves Engine.MaxFps at its caller-owned value",
                !applied && Engine.MaxFps == before && display.FpsLimitSkipReason != "none",
                $"applied={applied} engine={Engine.MaxFps} before={before} reason={display.FpsLimitSkipReason}");
        }
        MenuSettings.PerformanceFpsLimit = originalSetting;
        await Frames(2);
    }

    private async Task RunAsync()
    {
        try
        {
            if (_case == "smoke")
            {
                if (_vsyncOff) DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled);
                await Frames(_waitFrames);
                LogDisplay("smoke");
                await Shot("r111_" + _tag + "_smoke");
                LogDisplay("smoke-after");
            }
            else if (_case == "ui")
            {
                await RunUiAsync();
            }
            else if (_case == "persist")
            {
                await RunPersistAsync();
            }
            else if (_case == "battle")
            {
                await RunBattleAsync();
            }
            else if (_case == "pages")
            {
                await RunPagesAsync();
            }
            else if (_case == "guard")
            {
                await RunGuardAsync();
            }
            else
            {
                Check("known case", false, _case);
            }
        }
        catch (Exception exception)
        {
            Check("unhandled exception", false, exception.ToString());
        }
        GD.Print($"R111 SUMMARY case={_case} tag={_tag} checks={_checks} failures={_failures}");
        await Frames(2);
        GetTree().Quit(_failures == 0 ? 0 : 1);
    }
}
