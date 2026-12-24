using System;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Godot;
using PVZGodotZP.Level;
using PVZGodotZP.UI;
using PVZGodotZP.UI.Menus;

namespace PVZGodotZP.Dev;

/// <summary>
/// r114 real-window probe for the saved 16:9 windowed startup client area.
/// One process per case (run WITHOUT an engine --resolution unless the case says so):
///   wide_windowed  cfg wide=true/fullscreen=false, normal launch (no --resolution):
///                  Boot sizes the window to PreferredWidescreenWindowSize (1280x720) before
///                  the first screen; Title shows native wide art, the selector stays wide
///                  and level 1-1 stays wide; a later helper call never resizes again.
///   legacy_bat     same cfg with the old launcher's `-- --resolution 800x600` user args:
///                  those sit after -- and must NOT disable the 16:9 startup client.
///   wide43         cfg wide=false/fullscreen=false: default 800x600 4:3 window, Keep,
///                  original Title + original selector, no wide art loaded.
///   explicit800    cfg wide=true/fullscreen=false but engine `--resolution 800x600`
///                  before `--`: the explicit manual resolution wins, window stays 800x600.
///   savedfull      cfg wide=true/fullscreen=true, normal launch: startup sizing skips the
///                  saved-fullscreen session; Title enters real Fullscreen at desktop size;
///                  r108 SetFullscreen(false) restores/normalizes to 1280x720 wide as before.
/// Prints 'R114 SUMMARY case=... checks=N failures=N' and quits.
/// </summary>
public partial class R114StartupWindowProbe : Node2D
{
    private const BindingFlags F = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;
    private static readonly Vector2I WideClient = new(1280, 720);
    private static readonly Vector2I BaseClient = new(800, 600);
    private static readonly Vector2 WideVisible = new(1066f, 600f);
    private static readonly Vector2 BaseVisible = new(800f, 600f);

    [StructLayout(LayoutKind.Sequential)] private struct Win32Rect { public int Left, Top, Right, Bottom; }
    [DllImport("user32.dll")] private static extern bool GetClientRect(IntPtr hWnd, out Win32Rect rect);
    [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr hWnd, out Win32Rect rect);

    private string _out = "work/r114-startup-window/out/probe";
    private string _case = "wide_windowed";
    private int _checks;
    private int _failures;

    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        foreach (var raw in OS.GetCmdlineUserArgs())
        {
            if (raw.StartsWith("--out=", StringComparison.Ordinal)) _out = raw[6..];
            else if (raw.StartsWith("--case=", StringComparison.Ordinal)) _case = raw[7..];
        }
        if (!Path.IsPathRooted(_out))
            _out = Path.Combine(ProjectSettings.GlobalizePath("res://"), _out.Replace('/', Path.DirectorySeparatorChar));
        _out = Path.GetFullPath(_out);
        Directory.CreateDirectory(_out);
        if (DisplayServer.GetName() == "headless")
        {
            GD.PrintErr("R114 ABORT: real window required");
            GetTree().Quit(2);
            return;
        }
        MenuSettings.EnsureLoaded();
        GD.Print($"R114 begin case={_case} out={_out} wide={MenuSettings.Widescreen16x9} savedFull={MenuSettings.FullScreen} " +
                 $"ds={DisplayServer.WindowGetSize()} win={GetWindow().Size} osClient={OsClientSize()} mode={DisplayServer.WindowGetMode()} " +
                 $"engineArgs=[{string.Join(' ', OS.GetCmdlineArgs())}] userArgs=[{string.Join(' ', OS.GetCmdlineUserArgs())}] " +
                 $"processArgs=[{string.Join(' ', System.Environment.GetCommandLineArgs())}]");
        _ = RunAsync();
    }

    private void Check(string name, bool ok, string detail = "")
    {
        _checks++;
        if (!ok) _failures++;
        var line = $"R114 {(ok ? "PASS" : "FAIL")} {name}" + (detail.Length > 0 ? " | " + detail : "");
        GD.Print(line);
        if (!ok) GD.PrintErr(line);
    }

    private static object? Raw(object? target, string name) => target?.GetType().GetField(name, F)?.GetValue(target);
    private static object? Prop(object? target, string name) => target?.GetType().GetProperty(name, F)?.GetValue(target);
    private static void SetRaw(object target, string name, object? value) =>
        (target.GetType().GetField(name, F) ?? throw new Exception("missing field " + name)).SetValue(target, value);
    private static bool Near(Vector2 a, Vector2 b, float eps = 0.01f) => MathF.Abs(a.X - b.X) <= eps && MathF.Abs(a.Y - b.Y) <= eps;

    private string ModeSummary() =>
        $"dsMode={DisplayServer.WindowGetMode()} winMode={GetWindow().Mode} dsSize={DisplayServer.WindowGetSize()} winSize={GetWindow().Size} " +
        $"osClient={OsClientSize()} osOuter={OsOuterSize()} visible={GetViewport().GetVisibleRect().Size} aspect={GetWindow().ContentScaleAspect} " +
        $"{WidescreenLayout.DescribeState()}";

    private static Vector2I OsClientSize()
    {
        var hwnd = new IntPtr(DisplayServer.WindowGetNativeHandle(DisplayServer.HandleType.WindowHandle, 0));
        if (hwnd == IntPtr.Zero || !GetClientRect(hwnd, out var rect)) return Vector2I.Zero;
        return new Vector2I(rect.Right - rect.Left, rect.Bottom - rect.Top);
    }

    private static Vector2I OsOuterSize()
    {
        var hwnd = new IntPtr(DisplayServer.WindowGetNativeHandle(DisplayServer.HandleType.WindowHandle, 0));
        if (hwnd == IntPtr.Zero || !GetWindowRect(hwnd, out var rect)) return Vector2I.Zero;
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

    private async Task<Image?> Shot(string name)
    {
        await Frames(1);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        var image = GetViewport().GetTexture()?.GetImage();
        if (image == null) { Check("shot " + name, false, "null image"); return null; }
        var path = Path.Combine(_out, name + ".png");
        var error = image.SavePng(path);
        GD.Print($"R114 SHOT {name}.png err={error} raw={image.GetWidth()}x{image.GetHeight()} {WidescreenLayout.DescribeState()}");
        return image;
    }

    private async Task<TitleScreen> NewTitleAsync()
    {
        var title = GD.Load<PackedScene>("res://src/Scenes/TitleScene.tscn")?.Instantiate<TitleScreen>()
                    ?? throw new Exception("TitleScene.tscn missing");
        AddChild(title);
        var ready = await WaitUntil(() => Raw(title, "_phase")?.ToString() == "Title" &&
                                          (bool)(Raw(title, "_loadingComplete") ?? false), 5000);
        if (!ready) GD.Print($"R114 WARN title not ready phase={Raw(title, "_phase")} loading={Raw(title, "_loadingComplete")}");
        await Frames(12);
        return title;
    }

    private async Task<SelectorMenuScreen> NewMenuAsync()
    {
        var menu = GD.Load<PackedScene>("res://src/Scenes/MainMenu.tscn")?.Instantiate<SelectorMenuScreen>()
                   ?? throw new Exception("MainMenu.tscn missing");
        AddChild(menu);
        var idle = await WaitUntil(() => Raw(menu, "_phase")?.ToString() == "Idle", 9000);
        if (!idle) GD.Print($"R114 WARN menu not idle phase={Raw(menu, "_phase")}");
        await Frames(8);
        return menu;
    }

    private async Task<LevelScene> NewLevelAsync(string levelId)
    {
        var level = GD.Load<PackedScene>("res://src/Scenes/LevelScene.tscn")?.Instantiate<LevelScene>()
                    ?? throw new Exception("LevelScene.tscn missing");
        SetRaw(level, "_levelId", levelId);
        SetRaw(level, "_seed", 12345u);
        AddChild(level);
        await WaitUntil(() =>
        {
            var ph = Prop(Raw(level, "_runtime"), "Phase")?.ToString();
            return ph == "Battle" || ph == "Chooser";
        }, 7000);
        await Frames(10);
        return level;
    }

    private async Task RunAsync()
    {
        try
        {
            if (_case == "wide_windowed") await RunWideWindowedAsync(false);
            else if (_case == "legacy_bat") await RunWideWindowedAsync(true);
            else if (_case == "wide43") await Run43Async();
            else if (_case == "explicit800") await RunExplicit800Async();
            else if (_case == "savedfull") await RunSavedFullscreenAsync();
            else Check("known case", false, _case);
        }
        catch (Exception exception)
        {
            Check("unhandled exception", false, exception.ToString());
        }
        GD.Print($"R114 SUMMARY case={_case} checks={_checks} failures={_failures}");
        await Frames(2);
        GetTree().Quit(_failures == 0 ? 0 : 1);
    }

    // ------------------------------------------------------------ wide windowed startup
    private async Task RunWideWindowedAsync(bool legacyUserResolution)
    {
        var expected = WidescreenLayout.PreferredWidescreenWindowSize();
        var screen = DisplayServer.ScreenGetSize();
        if (legacyUserResolution)
        {
            var user = OS.GetCmdlineUserArgs();
            Check("fixture: legacy launcher resolution 800x600 arrives only after -- as a user argument",
                Array.IndexOf(user, "--resolution") >= 0 && Array.IndexOf(user, "800x600") >= 0,
                string.Join(" ", user));
        }
        Check("startup decision: saved wide=true/fullscreen=false with no explicit engine resolution chooses the canonical 16:9 client before any screen loads",
            MenuSettings.Widescreen16x9 && !MenuSettings.FullScreen && expected == WideClient &&
            WidescreenLayout.IsWidescreenWindowSize(expected) && expected.X <= screen.X && expected.Y <= screen.Y &&
            DisplayServer.WindowGetSize() == expected && GetWindow().Size == expected && OsClientSize() == expected &&
            DisplayServer.WindowGetMode() == DisplayServer.WindowMode.Windowed && GetWindow().Mode == Window.ModeEnum.Windowed,
            $"expected={expected} screen={screen} {ModeSummary()}");

        var title = await NewTitleAsync();
        var visible = GetViewport().GetVisibleRect().Size;
        var backdrop = GetTree().Root.GetNodeOrNull<WidescreenBackdrop>("WidescreenBackdrop");
        var wide = WidescreenArt.TitleBackground();
        Check("title: auto-sized wide window renders the native 1066x600 title at root (133,0), unclipped, black backdrop, no blur",
            Near(visible, WideVisible) && GetWindow().ContentScaleAspect == Window.ContentScaleAspectEnum.Expand &&
            Near(title.Position, new Vector2(133f, 0f)) && Near(title.Size, new Vector2(800f, 600f)) && !title.ClipContents &&
            title.BackgroundKind == WidescreenArt.TitleWideKind && WidescreenArt.IsActive(title) &&
            wide != null && wide.GetSize() == new Vector2(1066f, 600f) &&
            backdrop != null && (bool)(Raw(backdrop, "_black") ?? false) && Raw(backdrop, "_blurTexture") == null,
            $"kind={title.BackgroundKind} wide={wide?.GetSize()} visible={visible} pos={title.Position} clip={title.ClipContents} {WidescreenLayout.DescribeState()}");
        Check("title: window stays 1280x720 windowed after the Title screen loaded (no second resize)",
            DisplayServer.WindowGetSize() == expected && GetWindow().Size == expected && OsClientSize() == expected &&
            OsOuterSize().Y > expected.Y, ModeSummary());
        var titleImg = await Shot(_case + "_title_raw_1280x720");
        if (titleImg != null)
            Check("title raw: viewport capture is the real 1280x720 wide window", titleImg.GetWidth() == 1280 && titleImg.GetHeight() == 720,
                $"raw={titleImg.GetWidth()}x{titleImg.GetHeight()}");
        title.QueueFree();
        await Frames(8);

        var menu = await NewMenuAsync();
        Check("main menu: window still 1280x720, visible 1066x600 Expand, wide selector active at root 133 with black/no-blur backdrop",
            DisplayServer.WindowGetSize() == expected && GetWindow().Size == expected && OsClientSize() == expected &&
            Near(GetViewport().GetVisibleRect().Size, WideVisible) && GetWindow().ContentScaleAspect == Window.ContentScaleAspectEnum.Expand &&
            Near(menu.Position, new Vector2(133f, 0f)) && menu.SelectorArtIsWide && WidescreenArt.IsActive(menu) && !menu.ClipContents &&
            backdrop != null && (bool)(Raw(backdrop, "_black") ?? false) && Raw(backdrop, "_blurTexture") == null,
            $"wideArt={menu.SelectorArtIsWide} pos={menu.Position} clip={menu.ClipContents} {ModeSummary()}");
        var menuImg = await Shot(_case + "_main_menu_raw_1280x720");
        if (menuImg != null)
            Check("main menu raw: viewport capture is the real 1280x720 wide window", menuImg.GetWidth() == 1280 && menuImg.GetHeight() == 720,
                $"raw={menuImg.GetWidth()}x{menuImg.GetHeight()}");
        menu.QueueFree();
        await Frames(8);

        var level = await NewLevelAsync("1-1");
        var rt = Raw(level, "_runtime") ?? throw new Exception("level runtime missing");
        var sunTarget = (Vector2)(Prop(rt, "SunCollectTarget") ?? Vector2.Zero);
        Check("level 1-1: window still 1280x720, visible 1066x600 Expand, root 133, Battle phase, wide stage/HUD active",
            Prop(rt, "Phase")?.ToString() == "Battle" && DisplayServer.WindowGetSize() == expected && GetWindow().Size == expected &&
            OsClientSize() == expected && Near(GetViewport().GetVisibleRect().Size, WideVisible) &&
            GetWindow().ContentScaleAspect == Window.ContentScaleAspectEnum.Expand && Near(level.Position, new Vector2(133f, 0f)) &&
            Near(level.Size, new Vector2(800f, 600f)) && !level.ClipContents && WidescreenArt.IsActive(level) &&
            Near(sunTarget, new Vector2(45f, 30f), 0.05f) && DisplayServer.WindowGetMode() == DisplayServer.WindowMode.Windowed,
            $"phase={Prop(rt, "Phase")} sunTarget={sunTarget} pos={level.Position} clip={level.ClipContents} {ModeSummary()}");
        var levelImg = await Shot(_case + "_level_1-1_raw_1280x720");
        if (levelImg != null)
            Check("level raw: viewport capture is the real 1280x720 wide window", levelImg.GetWidth() == 1280 && levelImg.GetHeight() == 720,
                $"raw={levelImg.GetWidth()}x{levelImg.GetHeight()}");
        level.QueueFree();
        await Frames(8);

        // The startup helper is one-shot: after the session is running it must never reclaim
        // a later user/OS window size (e.g. a manually unsnapped or resized window).
        DisplayServer.WindowSetSize(BaseClient);
        await Frames(12);
        WidescreenLayout.ApplyStartupWindowSize();
        await Frames(12);
        Check("one-shot: a second startup-helper call never resizes the now 800x600 window again",
            DisplayServer.WindowGetSize() == BaseClient && GetWindow().Size == BaseClient && OsClientSize() == BaseClient,
            ModeSummary());
    }

    // ------------------------------------------------------------ 4:3 default unchanged
    private async Task Run43Async()
    {
        Check("startup decision: saved 16:9 OFF keeps the original 800x600 windowed 4:3 client",
            !MenuSettings.Widescreen16x9 && !MenuSettings.FullScreen && DisplayServer.WindowGetSize() == BaseClient &&
            GetWindow().Size == BaseClient && OsClientSize() == BaseClient && DisplayServer.WindowGetMode() == DisplayServer.WindowMode.Windowed,
            ModeSummary());
        var title = await NewTitleAsync();
        var backdrop = GetTree().Root.GetNodeOrNull<WidescreenBackdrop>("WidescreenBackdrop");
        Check("title 4:3: original 800x600 art at root (0,0), clipped, Keep, wide art not loaded",
            Near(GetViewport().GetVisibleRect().Size, BaseVisible) && GetWindow().ContentScaleAspect == Window.ContentScaleAspectEnum.Keep &&
            Near(title.Position, Vector2.Zero) && Near(title.Size, new Vector2(800f, 600f)) && title.ClipContents &&
            title.BackgroundKind == "original_800_blur_fallback" && !WidescreenArt.IsActive(title) &&
            WidescreenArt.Describe().Contains("loaded=0", StringComparison.Ordinal) &&
            DisplayServer.WindowGetSize() == BaseClient && OsClientSize() == BaseClient,
            $"kind={title.BackgroundKind} pos={title.Position} clip={title.ClipContents} {WidescreenArt.Describe()} {ModeSummary()}");
        var titleImg = await Shot("wide43_title_raw_800x600");
        if (titleImg != null)
            Check("title 4:3 raw: viewport capture is the original 800x600 window", titleImg.GetWidth() == 800 && titleImg.GetHeight() == 600,
                $"raw={titleImg.GetWidth()}x{titleImg.GetHeight()}");
        title.QueueFree();
        await Frames(8);

        var menu = await NewMenuAsync();
        Check("main menu 4:3: still 800x600 Keep, original selector at root 0, clipped, no wide art",
            DisplayServer.WindowGetSize() == BaseClient && OsClientSize() == BaseClient && Near(GetViewport().GetVisibleRect().Size, BaseVisible) &&
            GetWindow().ContentScaleAspect == Window.ContentScaleAspectEnum.Keep && Near(menu.Position, Vector2.Zero) && menu.ClipContents &&
            !menu.SelectorArtIsWide && !WidescreenArt.IsActive(menu),
            $"wideArt={menu.SelectorArtIsWide} pos={menu.Position} {ModeSummary()}");
        var menuImg = await Shot("wide43_main_menu_raw_800x600");
        if (menuImg != null)
            Check("main menu 4:3 raw: viewport capture is the original 800x600 window", menuImg.GetWidth() == 800 && menuImg.GetHeight() == 600,
                $"raw={menuImg.GetWidth()}x{menuImg.GetHeight()}");
    }

    // ------------------------------------------------------------ explicit --resolution wins
    private async Task RunExplicit800Async()
    {
        Check("explicit engine --resolution 800x600 + wide=true: manual resolution wins, window stays 800x600 windowed",
            MenuSettings.Widescreen16x9 && DisplayServer.WindowGetSize() == BaseClient && GetWindow().Size == BaseClient &&
            OsClientSize() == BaseClient && DisplayServer.WindowGetMode() == DisplayServer.WindowMode.Windowed,
            ModeSummary());
        var title = await NewTitleAsync();
        Check("title with explicit 800x600: still 800x600 Expand (wide art gate off), original art, root 0, clipped",
            DisplayServer.WindowGetSize() == BaseClient && OsClientSize() == BaseClient &&
            Near(GetViewport().GetVisibleRect().Size, BaseVisible) &&
            GetWindow().ContentScaleAspect == Window.ContentScaleAspectEnum.Expand &&
            Near(title.Position, Vector2.Zero) && title.ClipContents &&
            title.BackgroundKind == "original_800_blur_fallback" && !WidescreenArt.IsActive(title),
            $"kind={title.BackgroundKind} pos={title.Position} clip={title.ClipContents} {WidescreenArt.Describe()} {ModeSummary()}");
        var img = await Shot("explicit800_title_raw_800x600");
        if (img != null)
            Check("explicit 800x600 raw: viewport capture is still 800x600 (manual grid unaffected)", img.GetWidth() == 800 && img.GetHeight() == 600,
                $"raw={img.GetWidth()}x{img.GetHeight()}");
    }

    // ------------------------------------------------------------ saved fullscreen -> exit
    private async Task RunSavedFullscreenAsync()
    {
        var screen = DisplayServer.ScreenGetSize();
        Check("saved fullscreen: startup sizing does not pre-grow a saved-fullscreen session (still 800x600 windowed before Title applies it)",
            MenuSettings.Widescreen16x9 && MenuSettings.FullScreen && DisplayServer.WindowGetSize() == BaseClient &&
            DisplayServer.WindowGetMode() == DisplayServer.WindowMode.Windowed,
            ModeSummary());
        var title = await NewTitleAsync();
        var entered = await WaitUntil(() => WidescreenLayout.IsFullscreenMode, 480);
        await Frames(12);
        Check("saved fullscreen wide: Title really enters Fullscreen at desktop size, visible 1066x600 Expand, native wide title",
            entered && DisplayServer.WindowGetMode() == DisplayServer.WindowMode.Fullscreen && DisplayServer.WindowGetSize() == screen &&
            Near(GetViewport().GetVisibleRect().Size, WideVisible) && GetWindow().ContentScaleAspect == Window.ContentScaleAspectEnum.Expand &&
            Near(title.Position, new Vector2(133f, 0f)) && !title.ClipContents && title.BackgroundKind == WidescreenArt.TitleWideKind &&
            WidescreenArt.IsActive(title),
            $"screen={screen} entered={entered} kind={title.BackgroundKind} pos={title.Position} {ModeSummary()}");
        var fullImg = await Shot("savedfull_start_fullscreen_raw");
        if (fullImg != null)
            Check("saved fullscreen wide raw: full desktop-size viewport frame", fullImg.GetWidth() == screen.X && fullImg.GetHeight() == screen.Y,
                $"raw={fullImg.GetWidth()}x{fullImg.GetHeight()} screen={screen}");

        WidescreenLayout.SetFullscreen(false, "r114-probe");
        var exited = await WaitUntil(() => !WidescreenLayout.IsFullscreenMode, 240);
        await Frames(14);
        var client = OsClientSize(); var outer = OsOuterSize();
        Check("saved fullscreen wide exit: 1280x720 real 16:9 client restored (DisplayServer / Window.Size / OS client), normal chrome back",
            exited && DisplayServer.WindowGetMode() == DisplayServer.WindowMode.Windowed &&
            DisplayServer.WindowGetSize() == WideClient && GetWindow().Size == WideClient && client == WideClient && outer.Y > client.Y,
            $"exited={exited} osClient={client} osOuter={outer} {ModeSummary()}");
        Check("saved fullscreen wide exit: visible recomputed 1066x600 Expand, root 133, native wide title still active (r108 not regressed)",
            Near(GetViewport().GetVisibleRect().Size, WideVisible) && GetWindow().ContentScaleAspect == Window.ContentScaleAspectEnum.Expand &&
            Near(title.Position, new Vector2(133f, 0f)) && !title.ClipContents && title.BackgroundKind == WidescreenArt.TitleWideKind &&
            WidescreenArt.IsActive(title) && (bool)(Raw(GetTree().Root.GetNodeOrNull<WidescreenBackdrop>("WidescreenBackdrop"), "_black") ?? false),
            $"kind={title.BackgroundKind} pos={title.Position} {ModeSummary()}");
        var afterImg = await Shot("savedfull_after_exit_raw_1280x720");
        if (afterImg != null)
            Check("saved fullscreen wide exit raw: real 1280x720 16:9 frame after leaving fullscreen", afterImg.GetWidth() == 1280 && afterImg.GetHeight() == 720,
                $"raw={afterImg.GetWidth()}x{afterImg.GetHeight()}");
    }
}
