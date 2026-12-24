using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Godot;
using PVZGodotZP.Core;
using PVZGodotZP.Level;
using PVZGodotZP.UI;
using PVZGodotZP.UI.Menus;
using PVZGodotZP.UI.Startup;

namespace PVZGodotZP.Dev;

/// <summary>
/// r113 real-window probe for the global fullscreen hotkey (MenuSettings action 12, default F11).
///   --case=matrix43   fresh cfg, 800x600 4:3: real Title / selector / Almanac / Store / Options /
///                     MoreSettings / hotkeys subpage / FPS subpage / profile dialog (list + name
///                     edit) / help note / battle / GAME PAUSED dialog / pause menu / pause
///                     MoreSettings. Each page is entered and left with a real F11 key press.
///   --case=matrix169  same matrix at 1280x720 with video/widescreen16x9=true (EN captions):
///                     wide art/layout stays on entering and exiting fullscreen.
///   --case=rebind     real hotkey subpage UI: rebind fullscreen to F10, conflict swaps, capture
///                     priority while waiting (F11 binds instead of toggling), clear / reset.
///   --case=oldcfg     seeded old r109 cfg: 12 old keys without [hotkeys] fullscreen -> F11 fallback.
///   --case=persistfull next process after oldcfg left fullscreen on: Title restores fullscreen,
///                     F11 exits to the r108-restored windowed size.
///   --case=clearedcfg seeded [hotkeys] fullscreen=0: F11 is inert, rebind restores it.
/// Prints 'R113 SUMMARY ...' and quits; the runner stops the process after the summary if needed.
/// </summary>
public partial class R113FullscreenHotkeyProbe : Node2D
{
    private const BindingFlags F = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;
    private static readonly string[] s_rowIds =
    {
        "slot1", "slot2", "slot3", "slot4", "slot5", "slot6", "slot7", "slot8", "slot9", "slot10",
        "shovel", "slow", "fullscreen", "planthealth", "zombiehealth",
    };
    private static readonly Key[] s_defaultKeys =
    {
        Key.Key1, Key.Key2, Key.Key3, Key.Key4, Key.Key5, Key.Key6, Key.Key7, Key.Key8, Key.Key9, Key.Key0,
        Key.Q, Key.Tab, Key.F11, Key.A, Key.S,
    };

    [StructLayout(LayoutKind.Sequential)] private struct Win32Rect { public int Left, Top, Right, Bottom; }
    [DllImport("user32.dll")] private static extern bool GetClientRect(IntPtr hWnd, out Win32Rect rect);

    private string _out = "work/r113-fullscreen-hotkey/out/probe";
    private string _case = "matrix43";
    private string _tag = "run";
    private int _checks;
    private int _failures;
    private Vector2 _mouse;
    private bool _leftHeld;
    private bool _wide;
    private Vector2I _windowedSize;
    private Vector2 _visibleSize;
    private Vector2I _screen;

    private Vector2 Offset => WidescreenLayout.ContentOffset(_visibleSize);

    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        foreach (var raw in OS.GetCmdlineUserArgs())
        {
            if (raw.StartsWith("--out=", StringComparison.Ordinal)) _out = raw[6..];
            else if (raw.StartsWith("--case=", StringComparison.Ordinal)) _case = raw[7..];
            else if (raw.StartsWith("--tag=", StringComparison.Ordinal)) _tag = raw[6..];
        }
        if (!Path.IsPathRooted(_out))
            _out = Path.Combine(ProjectSettings.GlobalizePath("res://"), _out.Replace('/', Path.DirectorySeparatorChar));
        _out = Path.GetFullPath(_out);
        Directory.CreateDirectory(_out);
        if (DisplayServer.GetName() == "headless")
        {
            GD.PrintErr("R113 ABORT: real window required");
            GetTree().Quit(2);
            return;
        }
        MenuSettings.EnsureLoaded();
        _wide = MenuSettings.Widescreen16x9;
        _windowedSize = _wide ? new Vector2I(1280, 720) : new Vector2I(800, 600);
        _visibleSize = _wide ? new Vector2(1066f, 600f) : new Vector2(800f, 600f);
        _screen = DisplayServer.ScreenGetSize();
        if (_case is "matrix43" or "matrix169" or "rebind" or "oldcfg" or "persistfull" or "clearedcfg")
            WidescreenLayout.ApplyDisplayMode(_wide, resizeWindow: false);
        GD.Print($"R113 begin case={_case} tag={_tag} out={_out} window={DisplayServer.WindowGetSize()} screen={_screen} " +
                 $"visible={GetViewport().GetVisibleRect().Size} wide={_wide} full={MenuSettings.FullScreen} " +
                 $"mode={DisplayServer.WindowGetMode()} actionCount={MenuSettings.HotkeyActionCount} " +
                 $"fullscreenKey={MenuSettings.GetHotkey(MenuSettings.HotkeyFullscreenIndex)} locale={StartupLanguage.GetCommandLineOverride()} state=[{ModeSummary()}]");
        _ = RunAsync();
    }

    private void Check(string name, bool ok, string detail = "")
    {
        _checks++;
        if (!ok) _failures++;
        var line = $"R113 {(ok ? "PASS" : "FAIL")} {name}" + (detail.Length > 0 ? " | " + detail : "");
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

    private string ModeSummary() =>
        $"dsMode={DisplayServer.WindowGetMode()} winMode={GetWindow().Mode} dsSize={DisplayServer.WindowGetSize()} winSize={GetWindow().Size} " +
        $"visible={GetViewport().GetVisibleRect().Size} aspect={GetWindow().ContentScaleAspect} fullMode={WidescreenLayout.IsFullscreenMode} " +
        $"setting={MenuSettings.FullScreen} {WidescreenLayout.DescribeState()}";

    private static string ConfigText()
    {
        var path = ProjectSettings.GlobalizePath("user://menu_settings.cfg");
        return File.Exists(path) ? File.ReadAllText(path) : "<missing>";
    }

    private static long CfgHotkey(string key, long fallback = -999)
    {
        var config = new ConfigFile();
        if (config.Load("user://menu_settings.cfg") != Error.Ok) return fallback;
        if (!config.HasSectionKey("hotkeys", key)) return fallback;
        return config.GetValue("hotkeys", key, fallback).AsInt64();
    }

    private static bool CfgBool(string section, string key)
    {
        var config = new ConfigFile();
        if (config.Load("user://menu_settings.cfg") != Error.Ok) return false;
        return config.GetValue(section, key, false).AsBool();
    }

    private static Vector2I OsClientSize()
    {
        var hwnd = new IntPtr(DisplayServer.WindowGetNativeHandle(DisplayServer.HandleType.WindowHandle, 0));
        if (hwnd == IntPtr.Zero || !GetClientRect(hwnd, out var rect)) return Vector2I.Zero;
        return new Vector2I(rect.Right - rect.Left, rect.Bottom - rect.Top);
    }

    private async Task NextFrame() => await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    private async Task Frames(int n) { for (var i = 0; i < n; i++) await NextFrame(); }

    private async Task<bool> WaitUntil(Func<bool> condition, int maxFrames = 6000)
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

    private async Task PushTextKeyAsync(Key keycode, char unicode)
    {
        GetViewport().PushInput(new InputEventKey { Keycode = keycode, PhysicalKeycode = keycode, Unicode = unicode, Pressed = true }, true);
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
        GD.Print($"R113 SHOT {name}.png err={error} raw={image.GetWidth()}x{image.GetHeight()}");
        return image;
    }

    // ---------------------------------------------------------------- toggle helpers
    private async Task<bool> WaitFullscreenAsync(bool expected)
    {
        bool ok;
        if (expected)
            ok = await WaitUntil(() => WidescreenLayout.IsFullscreenMode &&
                DisplayServer.WindowGetMode() == DisplayServer.WindowMode.Fullscreen &&
                DisplayServer.WindowGetSize() == DisplayServer.ScreenGetSize(), 300);
        else
            ok = await WaitUntil(() => !WidescreenLayout.IsFullscreenMode &&
                DisplayServer.WindowGetMode() == DisplayServer.WindowMode.Windowed, 300);
        if (ok) await Frames(10);
        var aspect = _wide ? Window.ContentScaleAspectEnum.Expand : Window.ContentScaleAspectEnum.Keep;
        if (ok && expected)
            ok = await WaitUntil(() => DisplayServer.WindowGetSize() == DisplayServer.ScreenGetSize() &&
                Near(GetViewport().GetVisibleRect().Size, _visibleSize) && GetWindow().ContentScaleAspect == aspect, 180);
        if (ok && !expected)
            ok = await WaitUntil(() => DisplayServer.WindowGetSize() == _windowedSize &&
                GetWindow().Size == _windowedSize && OsClientSize() == _windowedSize &&
                Near(GetViewport().GetVisibleRect().Size, _visibleSize) && GetWindow().ContentScaleAspect == aspect, 180);
        await Frames(6);
        return ok;
    }

    private bool FullscreenFactsHold() =>
        WidescreenLayout.IsFullscreenMode && DisplayServer.WindowGetMode() == DisplayServer.WindowMode.Fullscreen &&
        DisplayServer.WindowGetSize() == _screen && Near(GetViewport().GetVisibleRect().Size, _visibleSize) &&
        GetWindow().ContentScaleAspect == (_wide ? Window.ContentScaleAspectEnum.Expand : Window.ContentScaleAspectEnum.Keep) &&
        MenuSettings.FullScreen && CfgBool("video", "fullscreen");

    private bool WindowedFactsHold() =>
        !WidescreenLayout.IsFullscreenMode && DisplayServer.WindowGetMode() == DisplayServer.WindowMode.Windowed &&
        DisplayServer.WindowGetSize() == _windowedSize && GetWindow().Size == _windowedSize &&
        OsClientSize() == _windowedSize && Near(GetViewport().GetVisibleRect().Size, _visibleSize) &&
        GetWindow().ContentScaleAspect == (_wide ? Window.ContentScaleAspectEnum.Expand : Window.ContentScaleAspectEnum.Keep) &&
        !MenuSettings.FullScreen && !CfgBool("video", "fullscreen");

    private async Task<bool> EnterFullscreenAsync(string page, Key key)
    {
        await PushKeyAsync(key);
        var ok = await WaitFullscreenAsync(true);
        Check($"{page}: {key} enters real fullscreen at desktop size, keeps the {(_wide ? "1066x600 Expand" : "800x600 Keep")} layout and persists video/fullscreen=true",
            ok && FullscreenFactsHold(), ModeSummary());
        return ok;
    }

    private async Task<bool> ExitFullscreenAsync(string page, Key key)
    {
        await PushKeyAsync(key);
        var ok = await WaitFullscreenAsync(false);
        Check($"{page}: {key} leaves fullscreen and restores the {_windowedSize.X}x{_windowedSize.Y} windowed client with the same layout, persists video/fullscreen=false",
            ok && WindowedFactsHold(), ModeSummary());
        return ok;
    }

    private async Task<SelectorMenuScreen?> NewMenuAsync(string label)
    {
        var menu = GD.Load<PackedScene>("res://src/Scenes/MainMenu.tscn")?.Instantiate<SelectorMenuScreen>();
        if (menu == null) { Check(label + ": MainMenu.tscn missing", false); return null; }
        AddChild(menu);
        var idle = await WaitUntil(() => Raw(menu, "_phase")?.ToString() == "Idle", 6000);
        Check(label + ": real selector menu reaches Idle", idle, $"phase={Raw(menu, "_phase")}");
        if (!idle) return null;
        await Frames(8);
        return menu;
    }

    private void CheckHotkeyRows(MoreSettingsPage page, bool chinese, string context)
    {
        var idsOk = page.HotkeyRowCount == 15 && MenuSettings.HotkeyActionCount == 15;
        for (var i = 0; i < 15 && i < page.HotkeyRowCount; i++)
            if (page.HotkeyRowId(i) != s_rowIds[i]) idsOk = false;
        Check($"{context}: subpage lists 15 rows slot1..slot10, shovel, slow, fullscreen, planthealth, zombiehealth", idsOk, $"rows={page.HotkeyRowCount}");
        var rowsOk = true;
        for (var i = 0; i < 15; i++)
        {
            var expected = new Rect2(68f + i % 3 * 227f, 124f + i / 3 * 50f, 209f, 46f);
            var rect = page.HotkeyRowRect(i);
            if (rect != expected || rect.Position.X < 0 || rect.Position.Y < 0 || rect.End.X > 800f || rect.End.Y > 600f) rowsOk = false;
        }
        Check($"{context}: 15 rows keep the original 209x46 stone in a 3x5 grid (r138 row top 124, step 50); fullscreen is (68,324,209,46)",
            rowsOk && page.HotkeyRowRect(12) == new Rect2(68f, 324f, 209f, 46f) &&
            page.HotkeyRowRect(13) == new Rect2(295f, 324f, 209f, 46f) &&
            page.HotkeyRowRect(14) == new Rect2(522f, 324f, 209f, 46f));
        Check($"{context}: Reset/Clear are below the last grid row at (295,376)/(522,376); Back slab is unchanged at (218,432,360,100)",
            MoreSettingsPage.HotkeyResetRect == new Rect2(295f, 376f, 209f, 46f) &&
            MoreSettingsPage.HotkeyClearRect == new Rect2(522f, 376f, 209f, 46f) &&
            MoreSettingsPage.BackButtonRect == new Rect2(218f, 432f, 360f, 100f) &&
            MoreSettingsPage.HotkeysButtonRect == new Rect2(295f, 372f, 209f, 46f) &&
            MoreSettingsPage.HotkeyResetRect.Position.Y >= page.HotkeyRowRect(14).End.Y &&
            MoreSettingsPage.HotkeyClearRect.Position.Y >= page.HotkeyRowRect(14).End.Y);
        var allRects = new List<Rect2>();
        for (var i = 0; i < 15; i++) allRects.Add(page.HotkeyRowRect(i));
        allRects.Add(MoreSettingsPage.HotkeyResetRect);
        allRects.Add(MoreSettingsPage.HotkeyClearRect);
        allRects.Add(MoreSettingsPage.BackButtonRect);
        var noOverlap = true;
        for (var i = 0; i < allRects.Count; i++)
        {
            var r = allRects[i];
            if (r.Position.X < 0 || r.Position.Y < 0 || r.End.X > 800f || r.End.Y > 600f) noOverlap = false;
            for (var j = i + 1; j < allRects.Count; j++)
                if (r.Intersects(allRects[j])) noOverlap = false;
        }
        Check($"{context}: all 15 hotkey stones + Reset + Clear + Back stay inside 800x600 without overlapping", noOverlap);
        var expectedText = chinese ? "全屏: F11" : "Fullscreen: F11";
        Check($"{context}: row 13 shows '{expectedText}' and owns default Key.F11",
            page.HotkeyRowCurrentKey(12) == Key.F11 && page.HotkeyRowDisplayText(12) == expectedText,
            $"text=[{page.HotkeyRowDisplayText(12)}] key={page.HotkeyRowCurrentKey(12)}");
        Check($"{context}: rows 14/15 show Plant HP / Zombie HP with default A / S (r138)",
            page.HotkeyRowCurrentKey(13) == Key.A && page.HotkeyRowCurrentKey(14) == Key.S &&
            page.HotkeyRowDisplayText(13) == (chinese ? "植物血量: A" : "Plant HP: A") &&
            page.HotkeyRowDisplayText(14) == (chinese ? "僵尸血量: S" : "Zombie HP: S"),
            $"r13=[{page.HotkeyRowDisplayText(13)}] r14=[{page.HotkeyRowDisplayText(14)}]");
        Check($"{context}: the other captions keep their positions/labels (slot1 at row 0, speed cycle at row 11)",
            page.HotkeyRowCurrentKey(0) == Key.Key1 && page.HotkeyRowCurrentKey(10) == Key.Q && page.HotkeyRowCurrentKey(11) == Key.Tab &&
            page.HotkeyRowDisplayText(0).StartsWith(chinese ? "植物槽 1: " : "Seed Slot 1: ", StringComparison.Ordinal) &&
            page.HotkeyRowDisplayText(11).StartsWith(chinese ? "速度循环: " : "Speed Cycle: ", StringComparison.Ordinal),
            $"r0=[{page.HotkeyRowDisplayText(0)}] r11=[{page.HotkeyRowDisplayText(11)}]");
        Check($"{context}: subpage is still the same normal non-draggable page",
            Near(page.Position, Vector2.Zero) && Near(page.Position, Vector2.Zero) &&
            typeof(MoreSettingsPage).GetField("_dialogDrag", F) == null &&
            typeof(MoreSettingsPage).GetProperty("DialogDragOffset", F) == null &&
            typeof(MoreSettingsPage).GetProperty("DialogDragging", F) == null &&
            !page.HotkeyAwaitingKey, $"pos={page.Position} size={page.Size}");
    }

    private bool AllBindingsUnique()
    {
        var seen = new HashSet<Key>();
        for (var i = 0; i < MenuSettings.HotkeyActionCount; i++)
        {
            var key = MenuSettings.GetHotkey(i);
            if (key == Key.None) continue;
            if (!seen.Add(key)) return false;
        }
        return true;
    }

    private static bool DefaultKeysMatch()
    {
        for (var i = 0; i < MenuSettings.HotkeyActionCount; i++)
            if (MenuSettings.GetHotkey(i) != s_defaultKeys[i]) return false;
        return true;
    }

    private static string HotkeySummary()
    {
        var parts = new List<string>();
        for (var i = 0; i < MenuSettings.HotkeyActionCount; i++)
            parts.Add(s_rowIds[i] + "=" + (long)MenuSettings.GetHotkey(i));
        return string.Join(",", parts);
    }

    // ---------------------------------------------------------------- matrix (all pages)
    private async Task RunMatrixAsync()
    {
        await Frames(4);
        var terminal = FullscreenHotkeyController.Instance;
        var locale = StartupLanguage.GetCommandLineOverride();
        GD.Print($"R113 matrix start case={_case} wide={_wide} locale={locale} autoload={(terminal != null)} " +
                 $"windowed={_windowedSize} visible={_visibleSize} screen={_screen}");
        Check("matrix: FullscreenHotkeyController autoload is alive and always-processing",
            terminal != null && terminal.ProcessMode == ProcessModeEnum.Always,
            $"terminal={(terminal != null)} mode={terminal?.ProcessMode} index={terminal?.GetIndex()}");
        Check("matrix: 15 hotkey actions (r138); action 12 = fullscreen F11; actions 13/14 = Plant HP A / Zombie HP S",
            MenuSettings.HotkeyActionCount == 15 && MenuSettings.HotkeyFullscreenIndex == 12 &&
            MenuSettings.HotkeyPlantHealthIndex == 13 && MenuSettings.HotkeyZombieHealthIndex == 14 &&
            MenuSettings.DefaultHotkey(12) == Key.F11 && MenuSettings.GetHotkey(12) == Key.F11 &&
            MenuSettings.DefaultHotkey(13) == Key.A && MenuSettings.GetHotkey(13) == Key.A &&
            MenuSettings.DefaultHotkey(14) == Key.S && MenuSettings.GetHotkey(14) == Key.S &&
            MenuSettings.DefaultHotkeys.Count == 15 && MenuSettings.Hotkeys.Count == 15, HotkeySummary());
        Check($"matrix: start is a normal {_windowedSize.X}x{_windowedSize.Y} windowed {(_wide ? "16:9 Expand" : "4:3 Keep")} session with fullscreen=false",
            WindowedFactsHold() && DisplayServer.WindowGetSize() == _windowedSize, ModeSummary());

        // ------------------------------------------------------------ 1. Title
        var title = GD.Load<PackedScene>("res://src/Scenes/TitleScene.tscn")?.Instantiate<TitleScreen>()
                    ?? throw new Exception("TitleScene.tscn missing");
        AddChild(title);
        var titleReady = await WaitUntil(() => Raw(title, "_phase")?.ToString() == "Title" &&
                                         (bool)(Raw(title, "_loadingComplete") ?? false), 4000);
        Check("title: real TitleScene reaches its ready Title phase", titleReady, $"phase={Raw(title, "_phase")}");
        if (!titleReady) return;
        await Frames(12);
        var titleKind = title.BackgroundKind;
        Check($"title windowed: {(_wide ? "native 1066x600 wide art at root 133" : "original 800x600 art at root 0")}",
            Near(GetViewport().GetVisibleRect().Size, _visibleSize) && Near(title.Position, Offset) &&
            titleKind == (_wide ? WidescreenArt.TitleWideKind : "original_800_blur_fallback"),
            $"kind={titleKind} pos={title.Position} visible={GetViewport().GetVisibleRect().Size}");
        var echoBefore = terminal?.IgnoredEchoCount ?? -1;
        GetViewport().PushInput(new InputEventKey { Keycode = Key.F11, PhysicalKeycode = Key.F11, Pressed = true, Echo = true }, true);
        await Frames(2);
        GetViewport().PushInput(new InputEventKey { Keycode = Key.F11, PhysicalKeycode = Key.F11, Pressed = false }, true);
        await Frames(10);
        Check("title: a key-repeat (Echo=true) F11 press is ignored and never toggles",
            WindowedFactsHold() && (terminal?.IgnoredEchoCount ?? -1) == echoBefore + 1,
            $"echo={terminal?.IgnoredEchoCount} before={echoBefore} {ModeSummary()}");
        await EnterFullscreenAsync("title", Key.F11);
        Check("title fullscreen: Title keeps its art, centered 800x600 root and stays on Title",
            title.BackgroundKind == titleKind && Near(title.Position, Offset) && Near(title.Size, new Vector2(800f, 600f)) &&
            Raw(title, "_phase")?.ToString() == "Title", $"kind={title.BackgroundKind} pos={title.Position}");
        await Shot("r113_" + _tag + "_title_fullscreen");
        await ExitFullscreenAsync("title", Key.F11);
        Check("title windowed again: Title art/root and windowed client are back to normal",
            title.BackgroundKind == titleKind && Near(title.Position, Offset) && WindowedFactsHold());
        await Shot("r113_" + _tag + "_title_windowed");
        title.QueueFree();
        await Frames(8);
        Check("title: leaving the title page did not alter fullscreen state", WindowedFactsHold());

        // A level-25 profile with coins makes Almanac + Store available for the page checks.
        var profile = UserProfileStore.LoadOrCreate();
        profile.Level = 25; profile.Coins = 500; profile.AdventureFinished = false;
        UserProfileStore.Save(profile);

        // ------------------------------------------------------------ 2. Main menu (selector / hub)
        var menu = await NewMenuAsync("main menu");
        if (menu == null) return;
        Check("main menu windowed: selector art mode and centered root match the seeded layout",
            menu.SelectorArtIsWide == _wide && Near(menu.Position, Offset),
            $"wideArt={menu.SelectorArtIsWide} pos={menu.Position}");
        await EnterFullscreenAsync("main menu", Key.F11);
        Check("main menu fullscreen: selector stays Idle on the same art with the centered root",
            Raw(menu, "_phase")?.ToString() == "Idle" && menu.SelectorArtIsWide == _wide && Near(menu.Position, Offset),
            $"phase={Raw(menu, "_phase")} wideArt={menu.SelectorArtIsWide} pos={menu.Position}");
        await Shot("r113_" + _tag + "_main_menu_fullscreen");
        await ExitFullscreenAsync("main menu", Key.F11);
        Check("main menu windowed again: selector art/root unchanged and Idle",
            Raw(menu, "_phase")?.ToString() == "Idle" && menu.SelectorArtIsWide == _wide && Near(menu.Position, Offset));
        await Shot("r113_" + _tag + "_main_menu_windowed");

        // ------------------------------------------------------------ 3. Options overlay
        Call(menu, "OpenOptions");
        await Frames(6);
        var options = Raw(menu, "_options") as OptionsOverlay;
        Check("options: real Options overlay opens on the selector", options != null && GodotObject.IsInstanceValid(options));
        if (options == null) return;
        await EnterFullscreenAsync("options overlay", Key.F11);
        Check("options fullscreen: Options dialog stays open and valid above the selector",
            GodotObject.IsInstanceValid(options) && ReferenceEquals(Raw(menu, "_options"), options) &&
            Raw(menu, "_phase")?.ToString() == "Idle");
        await Shot("r113_" + _tag + "_options_fullscreen");
        await ExitFullscreenAsync("options overlay", Key.F11);
        Check("options after exit: Options dialog is still open and valid",
            GodotObject.IsInstanceValid(options) && ReferenceEquals(Raw(menu, "_options"), options));

        // ------------------------------------------------------------ 4. More Settings main page
        await ClickAsync(Offset + OptionsOverlay.MoreSettingsButtonRect.GetCenter());
        await Frames(8);
        var page = menu.ActiveMoreSettings;
        Check("more settings: real click on Options' More Settings stone opens the normal page; Options closes",
            page != null && menu.IsMoreSettingsOpen() && Raw(menu, "_options") == null);
        if (page == null) return;
        Check("more settings: main page keeps the r111 layout (4 checkbox rows, FPS & Hotkeys stones, Back slab)",
            page.SettingRowCount == 4 && page.FirstSettingRowId == "widescreen16x9" && page.LastSettingRowId == "autoCollect" &&
            MoreSettingsPage.FpsDisplayButtonRect == new Rect2(70f, 372f, 209f, 46f) &&
            MoreSettingsPage.HotkeysButtonRect == new Rect2(295f, 372f, 209f, 46f) &&
            MoreSettingsPage.BackButtonRect == new Rect2(218f, 432f, 360f, 100f),
            $"rows={page.SettingRowCount} first={page.FirstSettingRowId} last={page.LastSettingRowId}");
        var expectedKind = _wide ? WidescreenArt.ChallengeWideKind : "original_800";
        var chinese = page.Localization?.IsChinese == true;
        Check("more settings: locale follows the seeded run (CN for matrix43, EN for matrix169)",
            chinese == (_case == "matrix43"), $"chinese={chinese} case={_case}");
        await EnterFullscreenAsync("more settings", Key.F11);
        Check("more settings fullscreen: page stays open at local (0,0) on the original 800/9-slice Challenge background",
            page.IsOpen && menu.IsMoreSettingsOpen() && Near(page.Position, Vector2.Zero) &&
            Near(page.Size, new Vector2(800f, 600f)) && page.BackgroundKind == expectedKind &&
            Raw(page, "_originalChallenge") is Texture2D bg0 && bg0.GetSize() == new Vector2(800f, 600f),
            $"kind={page.BackgroundKind} expected={expectedKind} pos={page.Position}");
        await Shot("r113_" + _tag + "_more_settings_fullscreen");
        await ExitFullscreenAsync("more settings", Key.F11);
        Check("more settings after exit: same live page and background kind",
            page.IsOpen && menu.IsMoreSettingsOpen() && Near(page.Position, Vector2.Zero) && page.BackgroundKind == expectedKind);

        // ------------------------------------------------------------ 5. Hotkeys subpage (15 rows, r138)
        await ClickAsync(Offset + MoreSettingsPage.HotkeysButtonRect.GetCenter());
        await Frames(5);
        Check("hotkeys: original-stone Hotkeys entry opens the subpage on the same live page",
            page.HotkeysPageOpen && page.IsOpen && menu.IsMoreSettingsOpen() && page.SettingRowCount == 4);
        CheckHotkeyRows(page, chinese, "hotkeys");
        Check("hotkeys: subpage keeps the original background kind and zero page position",
            page.BackgroundKind == expectedKind && Near(page.Position, Vector2.Zero) && Near(menu.Position, Offset),
            $"kind={page.BackgroundKind} pagePos={page.Position} menuPos={menu.Position}");
        await Shot("r113_" + _tag + "_hotkeys_windowed");
        await EnterFullscreenAsync("hotkeys subpage", Key.F11);
        Check("hotkeys subpage fullscreen: still on the hotkeys subpage, not waiting for a key, same background/root",
            page.HotkeysPageOpen && !page.HotkeyAwaitingKey && page.IsOpen && page.BackgroundKind == expectedKind &&
            Near(page.Position, Vector2.Zero) && Near(menu.Position, Offset));
        await Shot("r113_" + _tag + "_hotkeys_fullscreen");
        await ExitFullscreenAsync("hotkeys subpage", Key.F11);
        Check("hotkeys subpage windowed again: still open on the same page",
            page.HotkeysPageOpen && !page.HotkeyAwaitingKey && page.IsOpen && page.BackgroundKind == expectedKind);

        // ------------------------------------------------------------ 6. FPS & Display subpage (r111)
        await ClickAsync(Offset + MoreSettingsPage.BackButtonRect.GetCenter());
        await Frames(5);
        Check("hotkeys Back: returns to the main settings page (same page alive)",
            !page.HotkeysPageOpen && page.IsOpen && menu.IsMoreSettingsOpen());
        await ClickAsync(Offset + MoreSettingsPage.FpsDisplayButtonRect.GetCenter());
        await Frames(5);
        Check("fps display subpage: opens from the r111 stone", page.FpsDisplayPageOpen && page.IsOpen);
        await EnterFullscreenAsync("fps display subpage", Key.F11);
        Check("fps display subpage fullscreen: stays open on the same page/background",
            page.FpsDisplayPageOpen && page.IsOpen && page.BackgroundKind == expectedKind);
        await Shot("r113_" + _tag + "_fps_page_fullscreen");
        await ExitFullscreenAsync("fps display subpage", Key.F11);
        Check("fps display subpage after exit: stays open", page.FpsDisplayPageOpen && page.IsOpen);
        await ClickAsync(Offset + MoreSettingsPage.BackButtonRect.GetCenter());
        await Frames(5);
        Check("fps display Back: returns to the main settings page", !page.FpsDisplayPageOpen && page.IsOpen);
        await ClickAsync(Offset + MoreSettingsPage.BackButtonRect.GetCenter());
        await Frames(6);
        var optionsAgain = Raw(menu, "_options") as OptionsOverlay;
        Check("more settings Back: returns to Options overlay (same menu, settings page closed)",
            !menu.IsMoreSettingsOpen() && optionsAgain != null && GodotObject.IsInstanceValid(optionsAgain));
        await PushKeyAsync(Key.Escape);
        await Frames(6);
        Check("Esc on Options: returns to the selector Idle with no dialog",
            Raw(menu, "_options") == null && Raw(menu, "_phase")?.ToString() == "Idle");

        // ------------------------------------------------------------ 7. Almanac overlay
        Call(menu, "OpenAlmanac", false);
        await Frames(12);
        var almanac = Raw(menu, "_almanacOverlay") as AlmanacOverlay;
        Check("almanac: MainMenu Almanac overlay opens via the real menu flow",
            menu.IsAlmanacOverlayOpen() && almanac != null && GodotObject.IsInstanceValid(almanac) && almanac.IsVisibleInTree());
        if (almanac != null)
        {
            await EnterFullscreenAsync("almanac overlay", Key.F11);
            Check("almanac fullscreen: overlay remains open/visible and interactive on top of the selector",
                menu.IsAlmanacOverlayOpen() && GodotObject.IsInstanceValid(almanac) && ReferenceEquals(Raw(menu, "_almanacOverlay"), almanac) &&
                almanac.IsVisibleInTree());
            await Shot("r113_" + _tag + "_almanac_fullscreen");
            await ExitFullscreenAsync("almanac overlay", Key.F11);
            Check("almanac after exit: overlay is still open", menu.IsAlmanacOverlayOpen() && GodotObject.IsInstanceValid(almanac));
        }
        menu.QueueFree();
        await Frames(8);

        // ------------------------------------------------------------ 8. Store overlay
        menu = await NewMenuAsync("store menu");
        if (menu == null) return;
        Call(menu, "OpenStore");
        await Frames(12);
        var store = Raw(menu, "_storeOverlay") as StoreScreenOverlay;
        Check("store: MainMenu Store overlay opens via the real menu flow",
            store != null && GodotObject.IsInstanceValid(store) && store.IsVisibleInTree(),
            $"store={(store == null ? "null" : store.Name.ToString())}");
        if (store != null)
        {
            await EnterFullscreenAsync("store overlay", Key.F11);
            Check("store fullscreen: overlay remains open/visible above the selector",
                GodotObject.IsInstanceValid(store) && ReferenceEquals(Raw(menu, "_storeOverlay"), store) && store.IsVisibleInTree());
            await Shot("r113_" + _tag + "_store_fullscreen");
            await ExitFullscreenAsync("store overlay", Key.F11);
            Check("store after exit: overlay is still open", GodotObject.IsInstanceValid(store) && store.IsVisibleInTree());
        }
        menu.QueueFree();
        await Frames(8);

        // ------------------------------------------------------------ 9. Profile dialog: list mode + name edit
        menu = await NewMenuAsync("profile menu");
        if (menu == null) return;
        Call(menu, "OpenProfileDialog");
        await Frames(8);
        var dialog = Raw(menu, "_profileDialog") as ProfileDialogOverlay;
        Check("profile dialog: opens from the selector in user-list mode (not a text edit)",
            dialog != null && GodotObject.IsInstanceValid(dialog) && !dialog.IsEditingName && !ProfileDialogOverlay.AnyTextEditingActive);
        if (dialog != null)
        {
            await EnterFullscreenAsync("profile dialog user list", Key.F11);
            Check("profile dialog user list fullscreen: dialog stays open in list mode",
                GodotObject.IsInstanceValid(dialog) && ReferenceEquals(Raw(menu, "_profileDialog"), dialog) && !dialog.IsEditingName);
            await Shot("r113_" + _tag + "_profile_dialog_fullscreen");
            await ExitFullscreenAsync("profile dialog user list", Key.F11);
            Check("profile dialog user list after exit: dialog stays open", GodotObject.IsInstanceValid(dialog) && !dialog.IsEditingName);

            var createRow = (int)(Raw(dialog, "_createRowIndex") ?? -1);
            dialog.ProbeClickRow(createRow);
            await Frames(5);
            Check("profile dialog: clicking (Create a New User) enters the name edit box (text input owns the keyboard)",
                createRow >= 0 && dialog.IsEditingName && ProfileDialogOverlay.AnyTextEditingActive,
                $"row={createRow} editing={dialog.IsEditingName} any={ProfileDialogOverlay.AnyTextEditingActive}");
            var editBefore = (string)(Raw(dialog, "_editText") ?? "");
            await PushKeyAsync(Key.F11);
            await Frames(10);
            Check("text input: F11 during name editing does NOT toggle fullscreen and does not edit the text",
                WindowedFactsHold() && dialog.IsEditingName && (string)(Raw(dialog, "_editText") ?? "") == editBefore,
                $"editing={dialog.IsEditingName} text=[{Raw(dialog, "_editText")}] {ModeSummary()}");
            // r138: default A now belongs to Plant HP, so free that action first to keep this a
            // no-conflict printable-key test for the fullscreen action (Reset restores defaults below).
            MenuSettings.ClearHotkey(MenuSettings.HotkeyPlantHealthIndex);
            var bindConflict = MenuSettings.BindHotkey(MenuSettings.HotkeyFullscreenIndex, Key.A);
            Check("text input setup: fullscreen action rebound in memory to printable Key.A (no conflict after freeing Plant HP)",
                bindConflict == -1 && MenuSettings.GetHotkey(12) == Key.A && AllBindingsUnique(), HotkeySummary());
            await PushTextKeyAsync(Key.A, 'a');
            await Frames(8);
            Check("text input: the rebound printable fullscreen key A types its letter into the name instead of toggling",
                WindowedFactsHold() && dialog.IsEditingName &&
                ((string)(Raw(dialog, "_editText") ?? "")).EndsWith("a", StringComparison.Ordinal),
                $"text=[{Raw(dialog, "_editText")}] editing={dialog.IsEditingName} {ModeSummary()}");
            await PushKeyAsync(Key.Escape);
            await Frames(6);
            Check("profile dialog: Esc cancels the name edit back to the user list (still open, not closed)",
                GodotObject.IsInstanceValid(dialog) && !dialog.IsEditingName && !ProfileDialogOverlay.AnyTextEditingActive,
                $"editing={dialog.IsEditingName}");
            await EnterFullscreenAsync("profile dialog list with rebound A", Key.A);
            Check("profile dialog list: rebound fullscreen key A works again outside the text edit",
                GodotObject.IsInstanceValid(dialog) && !dialog.IsEditingName);
            await ExitFullscreenAsync("profile dialog list with rebound A", Key.A);
            dialog.ProbeActivateAction("Cancel");
            await Frames(6);
            Check("profile dialog: Cancel closes the dialog and restores the selector",
                Raw(menu, "_profileDialog") == null && Raw(menu, "_phase")?.ToString() == "Idle");
            MenuSettings.ResetHotkeysToDefaults();
            try { MenuSettings.Save(); } catch { }
            Check("profile dialog: defaults restored after the printable-key text input test (fullscreen=F11)",
                DefaultKeysMatch() && MenuSettings.GetHotkey(12) == Key.F11 && AllBindingsUnique(), HotkeySummary());
        }

        // ------------------------------------------------------------ 10. Award help note (swallows every key)
        Call(menu, "OpenHelp");
        await Frames(12);
        var help = Raw(menu, "_helpOverlay") as HelpNoteOverlay;
        Check("help note: opens from the selector via OpenHelp", help != null && GodotObject.IsInstanceValid(help),
            $"help={(help != null)}");
        if (help != null)
        {
            await EnterFullscreenAsync("help note", Key.F11);
            Check("help note fullscreen: the modal stays open; global F11 wins before the dialog swallows keys",
                ReferenceEquals(Raw(menu, "_helpOverlay"), help) && GodotObject.IsInstanceValid(help));
            await Shot("r113_" + _tag + "_help_note_fullscreen");
            await ExitFullscreenAsync("help note", Key.F11);
            Check("help note after exit: the modal is still open", ReferenceEquals(Raw(menu, "_helpOverlay"), help));
            await PushKeyAsync(Key.Space);
            await Frames(6);
            Check("help note: Space still dismisses it (existing key handling preserved)", Raw(menu, "_helpOverlay") == null);
        }
        menu.QueueFree();
        await Frames(8);

        // ------------------------------------------------------------ 11. Battle + pause states
        var level = GD.Load<PackedScene>("res://src/Scenes/LevelScene.tscn")?.Instantiate<LevelScene>()
                    ?? throw new Exception("LevelScene.tscn missing");
        SetRaw(level, "_levelId", "1-1");
        SetRaw(level, "_seed", 12345u);
        SetRaw(level, "_startPhase", "battle");
        SetRaw(level, "_autoChooser", true);
        AddChild(level);
        var reached = await WaitUntil(() => Raw(level, "_runtime") is LevelRuntime rt && rt.Phase == LevelPhase.Battle, 9000);
        Check("battle: real LevelScene 1-1 reaches Battle", reached, $"phase={Prop(Raw(level, "_runtime"), "Phase")}");
        if (!reached) return;
        await Frames(10);
        var runtime = (LevelRuntime)Raw(level, "_runtime")!;
        // R76/R75 VIS-03: runtime gameplay collect targets are original content coordinates on
        // both windows; the wide HUD offset is presentation-only.
        var battleWideOk = WidescreenArt.IsActive(level) == _wide &&
                           Near((Vector2)(Prop(runtime, "SunCollectTarget") ?? Vector2.Zero), new Vector2(45f, 30f), 0.05f) &&
                           Near((Vector2)(Prop(runtime, "CoinCollectTarget") ?? Vector2.Zero), new Vector2(39f, 558f), 0.05f);
        Check("battle windowed: Battle phase, level root at the centered offset, visible/aspect and wide-stage state match the seeded layout",
            runtime.Phase == LevelPhase.Battle && Near(level.Position, Offset) && Near(GetViewport().GetVisibleRect().Size, _visibleSize) &&
            battleWideOk && !(bool)(Raw(level, "_paused") ?? true),
            $"pos={level.Position} visible={GetViewport().GetVisibleRect().Size} wideActive={WidescreenArt.IsActive(level)} sunTarget={Prop(runtime, "SunCollectTarget")}");
        var tickBeforeFs = runtime.BattleTick;
        await EnterFullscreenAsync("battle", Key.F11);
        Check("battle fullscreen: still Battle, not paused, same centered root/visible/wide stage, and the board keeps advancing",
            runtime.Phase == LevelPhase.Battle && !(bool)(Raw(level, "_paused") ?? true) && Near(level.Position, Offset) &&
            WidescreenArt.IsActive(level) == _wide && battleWideOk && runtime.BattleTick > tickBeforeFs,
            $"battleTick={runtime.BattleTick} before={tickBeforeFs} pos={level.Position}");
        await Shot("r113_" + _tag + "_battle_fullscreen");
        await ExitFullscreenAsync("battle", Key.F11);
        Check("battle windowed again: still Battle with the wide/original stage and centered root",
            runtime.Phase == LevelPhase.Battle && !(bool)(Raw(level, "_paused") ?? true) && Near(level.Position, Offset) && battleWideOk);
        await Shot("r113_" + _tag + "_battle_windowed");

        await PushKeyAsync(Key.Space);
        await Frames(6);
        Check("battle: Space opens the GAME PAUSED dialog (paused, dialog=true, tree paused)",
            (bool)(Raw(level, "_paused") ?? false) && (bool)(Raw(level, "_pauseDialog") ?? false) && GetTree().Paused,
            $"paused={Raw(level, "_paused")} dialog={Raw(level, "_pauseDialog")} tree={GetTree().Paused}");
        var pausedTick = runtime.BattleTick;
        await EnterFullscreenAsync("battle GAME PAUSED dialog", Key.F11);
        Check("battle pause dialog fullscreen: still the GAME PAUSED dialog and the board stays frozen",
            (bool)(Raw(level, "_paused") ?? false) && (bool)(Raw(level, "_pauseDialog") ?? false) && GetTree().Paused &&
            runtime.BattleTick == pausedTick && Near(level.Position, Offset) && battleWideOk,
            $"pausedTick={runtime.BattleTick} before={pausedTick}");
        await Shot("r113_" + _tag + "_battle_pause_dialog_fullscreen");
        await ExitFullscreenAsync("battle GAME PAUSED dialog", Key.F11);
        Check("battle pause dialog after exit: still paused in the dialog",
            (bool)(Raw(level, "_paused") ?? false) && (bool)(Raw(level, "_pauseDialog") ?? false) && GetTree().Paused);
        await PushKeyAsync(Key.Space);
        await Frames(6);
        Check("battle: Space resumes from the pause dialog",
            !(bool)(Raw(level, "_paused") ?? true) && !GetTree().Paused);

        await PushKeyAsync(Key.Escape);
        await Frames(6);
        Check("battle: Escape opens the pause options menu (paused, no pause dialog)",
            (bool)(Raw(level, "_paused") ?? false) && !(bool)(Raw(level, "_pauseDialog") ?? true) && GetTree().Paused,
            $"paused={Raw(level, "_paused")} dialog={Raw(level, "_pauseDialog")}");
        await EnterFullscreenAsync("battle pause menu", Key.F11);
        Check("battle pause menu fullscreen: still paused options menu, centered root/wide stage preserved",
            (bool)(Raw(level, "_paused") ?? false) && !(bool)(Raw(level, "_pauseDialog") ?? true) && GetTree().Paused &&
            Near(level.Position, Offset) && battleWideOk);
        await Shot("r113_" + _tag + "_battle_pause_menu_fullscreen");
        await ExitFullscreenAsync("battle pause menu", Key.F11);
        Check("battle pause menu after exit: still paused options menu",
            (bool)(Raw(level, "_paused") ?? false) && !(bool)(Raw(level, "_pauseDialog") ?? true) && GetTree().Paused);

        Call(level, "OpenPauseMoreSettingsPage");
        await Frames(6);
        var lpage = level.ActiveMoreSettingsPage;
        Check("pause Options: the shared MoreSettings page opens from the paused level",
            lpage != null && level.IsMoreSettingsPageOpen && (bool)(Raw(level, "_paused") ?? false));
        if (lpage != null)
        {
            await EnterFullscreenAsync("pause MoreSettings page", Key.F11);
            Check("pause MoreSettings fullscreen: page stays open at (0,0) and the level stays paused on the same background",
                lpage.IsOpen && level.IsMoreSettingsPageOpen && (bool)(Raw(level, "_paused") ?? false) &&
                Near(lpage.Position, Vector2.Zero) && lpage.BackgroundKind == expectedKind);
            await Shot("r113_" + _tag + "_battle_pause_more_settings_fullscreen");
            await ExitFullscreenAsync("pause MoreSettings page", Key.F11);
            Check("pause MoreSettings after exit: page stays open and the level stays paused",
                lpage.IsOpen && level.IsMoreSettingsPageOpen && (bool)(Raw(level, "_paused") ?? false));
            Call(lpage, "ClosePage");
            await Frames(6);
            Check("pause MoreSettings closes back to the still-paused options menu",
                !level.IsMoreSettingsPageOpen && (bool)(Raw(level, "_paused") ?? false) && GetTree().Paused);
        }
        await PushKeyAsync(Key.Escape);
        await Frames(6);
        Check("battle: Escape resumes from the pause menu",
            !(bool)(Raw(level, "_paused") ?? true) && !GetTree().Paused);
        await Frames(10);
        Check("battle after all pause toggles: still Battle and running at the normal windowed layout",
            runtime.Phase == LevelPhase.Battle && !(bool)(Raw(level, "_paused") ?? true) && WindowedFactsHold());
        level.QueueFree();
        await Frames(8);
        if (MathF.Abs((float)Engine.TimeScale - 1f) > 1e-6f) Engine.TimeScale = 1.0;

        Check("final: all F11 toggles left the game windowed at its original size, persisted fullscreen=false, default F11 binding intact",
            WindowedFactsHold() && MenuSettings.GetHotkey(12) == Key.F11 && DefaultKeysMatch() && AllBindingsUnique() &&
            FullscreenHotkeyController.Instance != null && FullscreenHotkeyController.Instance.HandledCount > 0,
            $"handled={FullscreenHotkeyController.Instance?.HandledCount} {ModeSummary()}");
        await Shot("r113_" + _tag + "_final_windowed");
    }

    // ---------------------------------------------------------------- rebind / conflict / capture / clear / reset
    private async Task OpenHotkeysSubpageAsync(SelectorMenuScreen menu, string label)
    {
        Call(menu, "OpenOptions");
        await Frames(6);
        await ClickAsync(Offset + OptionsOverlay.MoreSettingsButtonRect.GetCenter());
        await Frames(8);
        var page = menu.ActiveMoreSettings;
        Check(label + ": real Options -> More Settings stone opens the normal page", page != null && menu.IsMoreSettingsOpen());
        if (page == null) return;
        await ClickAsync(Offset + MoreSettingsPage.HotkeysButtonRect.GetCenter());
        await Frames(5);
        Check(label + ": original-stone Hotkeys entry opens the 15-row subpage (r138)", page.HotkeysPageOpen && page.HotkeyRowCount == 15);
    }

    private async Task RunRebindAsync()
    {
        await Frames(4);
        var terminal = FullscreenHotkeyController.Instance;
        Check("rebind: fresh defaults hold (15 actions, fullscreen=F11, Plant HP=A, Zombie HP=S) and the window is windowed at 800x600",
            DefaultKeysMatch() && WindowedFactsHold(), HotkeySummary());
        var menu = await NewMenuAsync("rebind menu");
        if (menu == null) return;
        await OpenHotkeysSubpageAsync(menu, "rebind");
        var page = menu.ActiveMoreSettings;
        if (page == null) return;
        var chinese = page.Localization?.IsChinese == true;
        CheckHotkeyRows(page, chinese, "rebind");

        // 1) waiting on the Fullscreen row and pressing the same key: bind no-op, never toggle.
        await ClickAsync(Offset + page.HotkeyRowRect(12).GetCenter());
        await Frames(3);
        Check("rebind: clicking the Fullscreen row enters waiting-for-key state (capture owns the keyboard)",
            page.HotkeyAwaitingKey && page.HotkeyWaitingRow == 12 && page.HotkeySelectedRow == 12 &&
            MoreSettingsPage.AnyHotkeyCaptureActive && page.HotkeyRowDisplayText(12).EndsWith("..."));
        await PushKeyAsync(Key.F11);
        await Frames(8);
        Check("rebind capture: F11 while waiting on the Fullscreen row is consumed as the same-key binding and does NOT toggle fullscreen",
            !page.HotkeyAwaitingKey && !MoreSettingsPage.AnyHotkeyCaptureActive && MenuSettings.GetHotkey(12) == Key.F11 &&
            WindowedFactsHold(), $"keys=[{HotkeySummary()}] {ModeSummary()}");

        // 2) rebind Fullscreen -> F10.
        await ClickAsync(Offset + page.HotkeyRowRect(12).GetCenter());
        await Frames(2);
        await PushKeyAsync(Key.F10);
        await Frames(8);
        Check("rebind: waiting Fullscreen + F10 binds fullscreen=F10, persists hotkeys/fullscreen, updates row caption; the capturing key does not toggle",
            !page.HotkeyAwaitingKey && MenuSettings.GetHotkey(12) == Key.F10 && CfgHotkey("fullscreen") == (long)Key.F10 &&
            WindowedFactsHold() && page.HotkeyRowDisplayText(12).Contains("F10") && AllBindingsUnique(),
            $"text=[{page.HotkeyRowDisplayText(12)}] {HotkeySummary()}");
        await PushKeyAsync(Key.F11);
        await Frames(12);
        Check("rebind: old F11 is inert once fullscreen is rebound to F10", WindowedFactsHold(), ModeSummary());
        await EnterFullscreenAsync("rebound F10 on hotkeys subpage", Key.F10);
        await ExitFullscreenAsync("rebound F10 on hotkeys subpage", Key.F10);

        // 3) the rebound key works on another page (selector) too.
        await ClickAsync(Offset + MoreSettingsPage.BackButtonRect.GetCenter());
        await Frames(4);
        await ClickAsync(Offset + MoreSettingsPage.BackButtonRect.GetCenter());
        await Frames(8);
        await PushKeyAsync(Key.Escape);
        await Frames(6);
        Check("rebind: Back + Esc return to the selector Idle after the rebind",
            Raw(menu, "_options") == null && !menu.IsMoreSettingsOpen() && Raw(menu, "_phase")?.ToString() == "Idle");
        await EnterFullscreenAsync("rebound F10 on selector", Key.F10);
        await ExitFullscreenAsync("rebound F10 on selector", Key.F10);
        await PushKeyAsync(Key.F11);
        await Frames(12);
        Check("rebind: old F11 is also inert on the selector (the binding is global, not per page)", WindowedFactsHold());

        // reopen the subpage for conflict / clear / reset
        Call(menu, "OpenOptions");
        await Frames(6);
        await ClickAsync(Offset + OptionsOverlay.MoreSettingsButtonRect.GetCenter());
        await Frames(8);
        page = menu.ActiveMoreSettings;
        if (page == null) { Check("rebind: reopened MoreSettings page", false); return; }
        await ClickAsync(Offset + MoreSettingsPage.HotkeysButtonRect.GetCenter());
        await Frames(5);
        Check("rebind: hotkeys subpage reopened for conflict coverage", page.HotkeysPageOpen && page.HotkeyRowCount == 15);
        chinese = page.Localization?.IsChinese == true;

        // 4) conflict swap: Slot1 captures F10 (fullscreen's current key) -> slot1=F10, fullscreen=Key1.
        await ClickAsync(Offset + page.HotkeyRowRect(0).GetCenter());
        await Frames(2);
        await PushKeyAsync(Key.F10);
        await Frames(8);
        Check("rebind conflict: Slot1 captures F10 -> slot1=F10, fullscreen=old Slot1 Key1, both persisted and unique; no fullscreen toggle while capturing",
            MenuSettings.GetHotkey(0) == Key.F10 && MenuSettings.GetHotkey(12) == Key.Key1 && AllBindingsUnique() &&
            CfgHotkey("slot1") == (long)Key.F10 && CfgHotkey("fullscreen") == (long)Key.Key1 && WindowedFactsHold() &&
            !MoreSettingsPage.AnyHotkeyCaptureActive, $"keys=[{HotkeySummary()}] {ModeSummary()}");
        await PushKeyAsync(Key.F10);
        await Frames(12);
        Check("rebind conflict: F10 now belongs to Slot1 and no longer toggles fullscreen", WindowedFactsHold());
        await EnterFullscreenAsync("rebound Key1 (swap result) on hotkeys subpage", Key.Key1);
        await ExitFullscreenAsync("rebound Key1 (swap result) on hotkeys subpage", Key.Key1);

        // 5) Reset restores every default incl. fullscreen=F11.
        await ClickAsync(Offset + MoreSettingsPage.HotkeyResetRect.GetCenter());
        await Frames(5);
        Check("rebind reset: Reset restores all 15 defaults (fullscreen=F11, Plant HP=A, Zombie HP=S) in memory, cfg and captions",
            DefaultKeysMatch() && CfgHotkey("fullscreen") == (long)Key.F11 &&
            page.HotkeyRowDisplayText(12) == (chinese ? "全屏: F11" : "Fullscreen: F11"), HotkeySummary());

        // 6) explicit capture priority: while Slot1 is waiting, F11 must bind Slot1 (and swap), not toggle.
        await ClickAsync(Offset + page.HotkeyRowRect(0).GetCenter());
        await Frames(2);
        Check("rebind capture priority: Slot1 is waiting for a key and the capture guard is active",
            page.HotkeyAwaitingKey && page.HotkeyWaitingRow == 0 && MoreSettingsPage.AnyHotkeyCaptureActive);
        var handledBefore = terminal?.HandledCount ?? -1;
        await PushKeyAsync(Key.F11);
        await Frames(10);
        Check("rebind capture priority: F11 while waiting for Slot1 binds slot1=F11 / fullscreen=old Slot1 Key1 and does NOT toggle fullscreen",
            !page.HotkeyAwaitingKey && !MoreSettingsPage.AnyHotkeyCaptureActive &&
            MenuSettings.GetHotkey(0) == Key.F11 && MenuSettings.GetHotkey(12) == Key.Key1 && AllBindingsUnique() &&
            CfgHotkey("slot1") == (long)Key.F11 && CfgHotkey("fullscreen") == (long)Key.Key1 && WindowedFactsHold() &&
            (terminal?.HandledCount ?? -1) == handledBefore,
            $"keys=[{HotkeySummary()}] handled={terminal?.HandledCount} before={handledBefore} {ModeSummary()}");
        await PushKeyAsync(Key.F11);
        await Frames(12);
        Check("rebind capture priority: after the capture F11 belongs to Slot1 and is inert (no toggle)", WindowedFactsHold());
        await EnterFullscreenAsync("rebound Key1 after capture swap", Key.Key1);
        await ExitFullscreenAsync("rebound Key1 after capture swap", Key.Key1);
        await ClickAsync(Offset + MoreSettingsPage.HotkeyResetRect.GetCenter());
        await Frames(5);
        Check("rebind reset 2: defaults restored after the capture-swap test", DefaultKeysMatch() && CfgHotkey("fullscreen") == (long)Key.F11);

        // 7) conflict from the other side: Slow captures F11 -> slow=F11, fullscreen=Tab.
        await ClickAsync(Offset + page.HotkeyRowRect(11).GetCenter());
        await Frames(2);
        await PushKeyAsync(Key.F11);
        await Frames(10);
        Check("rebind conflict: Slow captures F11 -> slow=F11, fullscreen=old slow Tab, both persisted and unique; no toggle while capturing",
            MenuSettings.GetHotkey(11) == Key.F11 && MenuSettings.GetHotkey(12) == Key.Tab && AllBindingsUnique() &&
            CfgHotkey("slow") == (long)Key.F11 && CfgHotkey("fullscreen") == (long)Key.Tab && WindowedFactsHold(),
            $"keys=[{HotkeySummary()}] {ModeSummary()}");
        await PushKeyAsync(Key.F11);
        await Frames(12);
        Check("rebind conflict: F11 now belongs to Slow and no longer toggles fullscreen", WindowedFactsHold());
        await EnterFullscreenAsync("rebound Tab after slow swap", Key.Tab);
        await ExitFullscreenAsync("rebound Tab after slow swap", Key.Tab);
        await ClickAsync(Offset + MoreSettingsPage.HotkeyResetRect.GetCenter());
        await Frames(5);
        Check("rebind reset 3: defaults restored after the Slow-swap test", DefaultKeysMatch() && CfgHotkey("fullscreen") == (long)Key.F11);

        // 8) Clear -> Key.None / cfg 0 / F11 inert; then rebind from None via the UI.
        await ClickAsync(Offset + page.HotkeyRowRect(12).GetCenter());
        await Frames(3);
        await ClickAsync(Offset + MoreSettingsPage.HotkeyClearRect.GetCenter());
        await Frames(6);
        Check("rebind clear: Clear on the Fullscreen row unbinds it (Key.None, cfg hotkeys/fullscreen=0) and shows the unbound marker",
            page.HotkeySelectedRow == 12 && MenuSettings.GetHotkey(12) == Key.None && CfgHotkey("fullscreen") == 0 &&
            AllBindingsUnique() &&
            (page.HotkeyRowDisplayText(12).Contains("None") || page.HotkeyRowDisplayText(12).Contains("NONE") || page.HotkeyRowDisplayText(12).Contains("无")),
            $"text=[{page.HotkeyRowDisplayText(12)}] cfg={CfgHotkey("fullscreen")}");
        await PushKeyAsync(Key.F11);
        await Frames(12);
        Check("rebind clear: a cleared fullscreen action is inert for F11", WindowedFactsHold());
        await ClickAsync(Offset + page.HotkeyRowRect(12).GetCenter());
        await Frames(3);
        await PushKeyAsync(Key.F11);
        await Frames(8);
        Check("rebind after clear: clicking Fullscreen and pressing F11 binds it again (cfg saved); the capturing F11 does not toggle",
            !page.HotkeyAwaitingKey && MenuSettings.GetHotkey(12) == Key.F11 && CfgHotkey("fullscreen") == (long)Key.F11 &&
            WindowedFactsHold() && AllBindingsUnique(), HotkeySummary());
        await EnterFullscreenAsync("re-enabled F11 on hotkeys subpage", Key.F11);
        await ExitFullscreenAsync("re-enabled F11 on hotkeys subpage", Key.F11);
        await Shot("r113_" + _tag + "_rebind_final_subpage");

        // 9) F11 on the MoreSettings main page after the whole rebind cycle, then back to the selector.
        await ClickAsync(Offset + MoreSettingsPage.BackButtonRect.GetCenter());
        await Frames(5);
        await EnterFullscreenAsync("rebound F11 on MoreSettings main page", Key.F11);
        await ExitFullscreenAsync("rebound F11 on MoreSettings main page", Key.F11);
        await PushKeyAsync(Key.Escape);
        await Frames(6);
        await PushKeyAsync(Key.Escape);
        await Frames(6);
        Check("rebind: Esc twice closes MoreSettings + Options back to the selector Idle",
            Raw(menu, "_options") == null && !menu.IsMoreSettingsOpen() && Raw(menu, "_phase")?.ToString() == "Idle",
            $"options={Raw(menu, "_options") != null} more={menu.IsMoreSettingsOpen()} phase={Raw(menu, "_phase")}");
        await EnterFullscreenAsync("rebound F11 on selector after all rebinds", Key.F11);
        await ExitFullscreenAsync("rebound F11 on selector after all rebinds", Key.F11);
        Check("rebind final: default keys hold again, cfg fullscreen=F11, windowed at 800x600 with fullscreen=false",
            DefaultKeysMatch() && CfgHotkey("fullscreen") == (long)Key.F11 && WindowedFactsHold() && AllBindingsUnique(),
            $"keys=[{HotkeySummary()}] {ModeSummary()}");
        await Shot("r113_" + _tag + "_rebind_final_selector_windowed");
    }

    private static bool CfgHasHotkey(string key)
    {
        var config = new ConfigFile();
        if (config.Load("user://menu_settings.cfg") != Error.Ok) return false;
        return config.HasSectionKey("hotkeys", key);
    }

    // ---------------------------------------------------------------- old r109/r111 cfg (no fullscreen field)
    private async Task RunOldCfgAsync()
    {
        await Frames(4);
        var expected = new[]
        {
            Key.A, Key.Key2, Key.Key3, Key.Key4, Key.Key5, Key.Key6, Key.Key7, Key.Key8, Key.Key9, Key.Key0,
            Key.F, Key.S, Key.F11, Key.None, Key.None,
        };
        var loadedOk = MenuSettings.HotkeyActionCount == 15 && MenuSettings.Hotkeys.Count == 15 &&
                       MenuSettings.DefaultHotkeys.Count == 15;
        for (var i = 0; i < 15; i++)
            if (MenuSettings.GetHotkey(i) != expected[i]) loadedOk = false;
        Check("oldcfg: pre-r113 cfg (12 old custom bindings, no [hotkeys] fullscreen, no r138 health fields) loads all 12 old keys, falls back to Key.F11 for action 12, and leaves Plant HP/Zombie HP unbound because old slot1=A/slow=S already own A/S",
            loadedOk && !CfgHasHotkey("fullscreen") && MenuSettings.GetHotkey(12) == Key.F11 && MenuSettings.DefaultHotkey(12) == Key.F11 &&
            !CfgHasHotkey("planthealth") && !CfgHasHotkey("zombiehealth") && AllBindingsUnique(),
            $"hasFullscreenKey={CfgHasHotkey("fullscreen")} keys=[{HotkeySummary()}]");
        Check("oldcfg: windowed 800x600 4:3 baseline before the fallback F11 press",
            WindowedFactsHold() && !MenuSettings.Widescreen16x9, ModeSummary());
        await EnterFullscreenAsync("oldcfg fallback F11", Key.F11);
        Check("oldcfg: the first save after F11 wrote hotkeys/fullscreen=(long)F11 and kept every old custom key + video/fullscreen=true",
            CfgHotkey("fullscreen") == (long)Key.F11 && CfgHotkey("slot1") == 65 && CfgHotkey("shovel") == 70 &&
            CfgHotkey("slow") == 83 && CfgBool("video", "fullscreen"),
            $"cfg=[{ConfigText().Replace("\n", " ").Replace("\r", " ")}]");
        await Shot("r113_" + _tag + "_oldcfg_fullscreen");
        Check("oldcfg: leaving the process while fullscreen=true in cfg for the separate-process persistfull run",
            WidescreenLayout.IsFullscreenMode && CfgBool("video", "fullscreen") && MenuSettings.FullScreen);
        // The RunAsync cleanup only restores the OS window mode; it does not touch MenuSettings or the cfg.
    }

    // ---------------------------------------------------------------- next process: persisted fullscreen restores at startup
    private async Task RunPersistFullAsync()
    {
        await Frames(4);
        Check("persistfull: separate process loaded video/fullscreen=true from cfg with the hotkeys/fullscreen=F11 entry written by the oldcfg run",
            MenuSettings.FullScreen && CfgBool("video", "fullscreen") && MenuSettings.GetHotkey(12) == Key.F11 &&
            CfgHotkey("fullscreen") == (long)Key.F11 && MenuSettings.GetHotkey(0) == Key.A &&
            MenuSettings.GetHotkey(10) == Key.F && MenuSettings.GetHotkey(11) == Key.S, HotkeySummary());
        Check("persistfull: r138 Save wrote explicit planthealth=0 / zombiehealth=0 for the oldcfg-unbound actions and they reload as Key.None",
            CfgHotkey("planthealth") == 0 && CfgHotkey("zombiehealth") == 0 &&
            MenuSettings.GetHotkey(13) == Key.None && MenuSettings.GetHotkey(14) == Key.None, HotkeySummary());
        var title = GD.Load<PackedScene>("res://src/Scenes/TitleScene.tscn")?.Instantiate<TitleScreen>()
                    ?? throw new Exception("TitleScene.tscn missing");
        AddChild(title);
        var titleReady = await WaitUntil(() => Raw(title, "_phase")?.ToString() == "Title" &&
                                         (bool)(Raw(title, "_loadingComplete") ?? false), 4000);
        var entered = await WaitUntil(() => WidescreenLayout.IsFullscreenMode, 300);
        await Frames(12);
        Check("persistfull: Title's startup ApplySavedFullScreen restores a real Fullscreen at desktop size with the 800x600 Keep viewport",
            titleReady && entered && WidescreenLayout.IsFullscreenMode &&
            DisplayServer.WindowGetMode() == DisplayServer.WindowMode.Fullscreen && DisplayServer.WindowGetSize() == _screen &&
            Near(GetViewport().GetVisibleRect().Size, new Vector2(800f, 600f)) && MenuSettings.FullScreen &&
            Raw(title, "_phase")?.ToString() == "Title", ModeSummary());
        await Shot("r113_" + _tag + "_persistfull_title");
        await ExitFullscreenAsync("persistfull title", Key.F11);
        Check("persistfull: F11 exit restored windowed 800x600 and wrote video/fullscreen=false, keeping all custom keys",
            WindowedFactsHold() && CfgHotkey("slot1") == 65 && CfgHotkey("shovel") == 70 && CfgHotkey("slow") == 83 &&
            CfgHotkey("fullscreen") == (long)Key.F11 && MenuSettings.GetHotkey(12) == Key.F11, HotkeySummary());
        await Shot("r113_" + _tag + "_persistfull_windowed");
        title.QueueFree();
        await Frames(4);
    }

    // ---------------------------------------------------------------- explicit hotkeys/fullscreen=0 in cfg
    private async Task RunClearedCfgAsync()
    {
        await Frames(4);
        var othersDefault = true;
        for (var i = 0; i < 15; i++)
            if (i != 12 && MenuSettings.GetHotkey(i) != s_defaultKeys[i]) othersDefault = false;
        Check("clearedcfg: explicit hotkeys/fullscreen=0 is loaded as Key.None (not the missing-field F11 fallback); the other 14 keys (incl. r138 Plant HP=A / Zombie HP=S defaults) stay at their defaults",
            MenuSettings.GetHotkey(12) == Key.None && MenuSettings.HotkeyActionCount == 15 && othersDefault &&
            CfgHotkey("fullscreen") == 0 && CfgHasHotkey("fullscreen"), HotkeySummary());
        await PushKeyAsync(Key.F11);
        await Frames(12);
        Check("clearedcfg: F11 is inert while the fullscreen action is cleared (window stays 800x600 windowed)",
            WindowedFactsHold(), ModeSummary());
        var conflict = MenuSettings.BindHotkey(MenuSettings.HotkeyFullscreenIndex, Key.F11);
        try { MenuSettings.Save(); } catch { }
        Check("clearedcfg: BindHotkey(12, Key.F11) after clear rebinds without conflict and persists hotkeys/fullscreen=(long)F11",
            conflict == -1 && MenuSettings.GetHotkey(12) == Key.F11 && CfgHotkey("fullscreen") == (long)Key.F11 &&
            AllBindingsUnique(), HotkeySummary());
        await EnterFullscreenAsync("clearedcfg rebound F11", Key.F11);
        await ExitFullscreenAsync("clearedcfg rebound F11", Key.F11);
        Check("clearedcfg: final windowed state and default bindings", WindowedFactsHold() && DefaultKeysMatch());
    }

    private async Task RunAsync()
    {
        try
        {
            if (_case == "matrix43" || _case == "matrix169") await RunMatrixAsync();
            else if (_case == "rebind") await RunRebindAsync();
            else if (_case == "oldcfg") await RunOldCfgAsync();
            else if (_case == "persistfull") await RunPersistFullAsync();
            else if (_case == "clearedcfg") await RunClearedCfgAsync();
            else Check("known case", false, _case);
        }
        catch (Exception exception)
        {
            Check("unhandled exception", false, exception.ToString());
        }
        // Safety: never leave the real window fullscreen after a failed case. This restores only
        // the OS window mode; it deliberately does not rewrite MenuSettings / the cfg.
        try
        {
            if (WidescreenLayout.IsFullscreenMode)
            {
                WidescreenLayout.SetFullscreen(false, "r113-probe-cleanup");
                await Frames(12);
            }
        }
        catch { }
        GD.Print($"R113 SUMMARY case={_case} tag={_tag} checks={_checks} failures={_failures}");
        await Frames(2);
        GetTree().Quit(_failures == 0 ? 0 : 1);
    }
}
