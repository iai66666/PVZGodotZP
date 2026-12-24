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
/// r108 real-window probe: Title-only 16:9 illustration and Full Screen enter/exit client-size
/// persistence. Cases (run one process per case):
///   title                1280x720 (or 1920x1080) wide true: native 1066x600 title art, no blur
///   title43              800x600 wide false: original 800x600 title + r104 fallback state
///   titlefallback        wide true, empty asset-root env: missing title art -> 800 blur fallback
///   title_saved_full     launch already fullscreen + wide: Title wide, exit -> 1280x720 wide
///   menu_flow            windowed 16:9 -> Options Full Screen -> exit (real clicks)
///   menu_saved_full      launch fullscreen + wide -> exit via Options -> 1280x720 wide
///   menu_noncanonical    wide ON at 1018x600 (user screenshot state) -> Full Screen -> exit -> normalised 1280x720 wide
///   level_flow           in-level pause Options Full Screen enter/exit -> wide stage/HUD stays
///   menu_43              windowed 4:3 -> Full Screen -> exit -> 800x600 Keep original
///   menu_43_saved_full   launch fullscreen + 4:3 -> exit -> 800x600 Keep original
/// </summary>
public partial class R108TitleFullscreenProbe : Node2D
{
    private const BindingFlags F = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;
    private string _out = "r108-probe-out";
    private string _case = "title";
    private int _checks;
    private int _failures;
    private Vector2 _mouse;
    private bool _leftHeld;

    [StructLayout(LayoutKind.Sequential)]
    private struct Win32Rect { public int Left, Top, Right, Bottom; }
    [DllImport("user32.dll")] private static extern bool GetClientRect(IntPtr hWnd, out Win32Rect rect);
    [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr hWnd, out Win32Rect rect);

    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        foreach (var raw in OS.GetCmdlineUserArgs())
        {
            if (raw.StartsWith("--out=", StringComparison.Ordinal)) _out = raw[6..];
            else if (raw.StartsWith("--case=", StringComparison.Ordinal)) _case = raw[7..];
        }
        if (!Path.IsPathRooted(_out)) _out = Path.Combine(ProjectSettings.GlobalizePath("res://"), _out);
        _out = Path.GetFullPath(_out);
        Directory.CreateDirectory(_out);
        if (DisplayServer.GetName() == "headless")
        {
            GD.PrintErr("R108 ABORT: real window required");
            GetTree().Quit(2);
            return;
        }
        MenuSettings.EnsureLoaded();
        GD.Print($"R108 begin case={_case} out={_out} {WidescreenLayout.DescribeState()}");
        _ = RunAsync();
    }

    private void Check(string name, bool ok, string detail = "")
    {
        _checks++;
        if (!ok) _failures++;
        var line = $"R108 {(ok ? "PASS" : "FAIL")} {name}" + (detail.Length > 0 ? " | " + detail : "");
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
    private static bool Near(float a, float b, float eps = 0.01f) => MathF.Abs(a - b) <= eps;
    private static Rect2 StaticRect(Type type, string name)
    {
        var field = type.GetField(name, F) ?? throw new Exception("missing static rect " + name);
        return (Rect2)(field.GetValue(null) ?? default(Rect2));
    }
    private static string ConfigText() => File.ReadAllText(ProjectSettings.GlobalizePath("user://menu_settings.cfg"));

    private async Task NextFrame() => await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    private async Task Frames(int n) { for (var i = 0; i < n; i++) await NextFrame(); }
    private async Task<bool> WaitUntil(Func<bool> condition, int maxFrames = 4000)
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
    private async Task MoveHeldAsync(Vector2 point)
    {
        PushMotion(point);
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

    private void LogState(string tag)
    {
        var window = GetWindow();
        var visible = GetViewport().GetVisibleRect().Size;
        var client = OsClientSize(); var outer = OsOuterSize();
        GD.Print($"R108 STATE {tag} dsMode={DisplayServer.WindowGetMode()} winMode={window.Mode} dsSize={DisplayServer.WindowGetSize()} winSize={window.Size} " +
                 $"visible={visible.X:F3}x{visible.Y:F3} aspect={window.ContentScaleAspect} osClient={client.X}x{client.Y} osOuter={outer.X}x{outer.Y} " +
                 $"pos={window.Position} {WidescreenLayout.DescribeState()}");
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
        GD.Print($"R108 SHOT {name}.png err={error} raw={image.GetWidth()}x{image.GetHeight()} {WidescreenLayout.DescribeState()}");
        return image;
    }

    private async Task RunAsync()
    {
        try
        {
            var preferred = WidescreenLayout.PreferredWidescreenWindowSize();
            var screen = DisplayServer.ScreenGetSize();
            Check("r108 pure: 16:9 predicate accepts 1280x720/1920x1080, rejects restored 800x600/1018x600/1920x1200; preferred client is 16:9 (1280x720 here)",
                WidescreenLayout.IsWidescreenWindowSize(new Vector2I(1280, 720)) &&
                WidescreenLayout.IsWidescreenWindowSize(new Vector2I(1920, 1080)) &&
                !WidescreenLayout.IsWidescreenWindowSize(new Vector2I(800, 600)) &&
                !WidescreenLayout.IsWidescreenWindowSize(new Vector2I(1018, 600)) &&
                !WidescreenLayout.IsWidescreenWindowSize(new Vector2I(1920, 1200)) &&
                WidescreenLayout.IsWidescreenWindowSize(preferred) &&
                preferred.X <= screen.X && preferred.Y <= screen.Y && preferred == new Vector2I(1280, 720),
                $"preferred={preferred} screen={screen}");
            if (_case == "title") await RunTitleWideAsync();
            else if (_case == "title43") await RunTitle43Async();
            else if (_case == "titlefallback") await RunTitleFallbackAsync();
            else if (_case == "title_saved_full") await RunTitleSavedFullscreenAsync();
            else if (_case == "menu_flow") await RunMenuFlowAsync(false);
            else if (_case == "menu_saved_full") await RunMenuFlowAsync(true);
            else if (_case == "menu_noncanonical") await RunMenuNoncanonicalAsync();
            else if (_case == "level_flow") await RunLevelFlowAsync();
            else if (_case == "menu_43") await RunMenu43Async(false);
            else if (_case == "menu_43_saved_full") await RunMenu43Async(true);
            else Check("known case", false, _case);
        }
        catch (Exception exception)
        {
            Check("unhandled exception", false, exception.ToString());
        }
        GD.Print($"R108 SUMMARY case={_case} checks={_checks} failures={_failures}");
        await Frames(2);
        GetTree().Quit(_failures == 0 ? 0 : 1);
    }

    // ------------------------------------------------------------------ fixtures
    private async Task<TitleScreen> NewTitleAsync()
    {
        var title = GD.Load<PackedScene>("res://src/Scenes/TitleScene.tscn")?.Instantiate<TitleScreen>()
                    ?? throw new Exception("TitleScene.tscn missing");
        AddChild(title);
        var ready = await WaitUntil(() => Raw(title, "_phase")?.ToString() == "Title" &&
                                          (bool)(Raw(title, "_loadingComplete") ?? false), 3000);
        if (!ready) GD.Print($"R108 WARN title not ready phase={Raw(title, "_phase")} loading={Raw(title, "_loadingComplete")}");
        await Frames(12);
        return title;
    }

    private async Task<SelectorMenuScreen> NewMenuAsync()
    {
        var menu = GD.Load<PackedScene>("res://src/Scenes/MainMenu.tscn")?.Instantiate<SelectorMenuScreen>()
                   ?? throw new Exception("MainMenu.tscn missing");
        AddChild(menu);
        var idle = await WaitUntil(() => Raw(menu, "_phase")?.ToString() == "Idle", 7000);
        if (!idle) GD.Print($"R108 WARN menu not idle phase={Raw(menu, "_phase")}");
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
        }, 6000);
        await Frames(10);
        return level;
    }

    // ------------------------------------------------------------------ pixel evidence
    /// <summary>Mean abs RGB distance (0..255) between the raw window and the native 1066x600
    /// title illustration in both outer strips (pure illustration: no logo / loading bar / text).
    /// The r104 fallback (800 art + blurred mirrored sides) scores far above the pass bound.</summary>
    private static double WideArtMatch(Image raw, Image wide)
    {
        int[] xs = { 4, 12, 20, 28, 36, 44, 52, 1004, 1014, 1024, 1034, 1044, 1054, 1060 };
        double sum = 0; var n = 0;
        var sxScale = raw.GetWidth() / 1066f;
        var syScale = raw.GetHeight() / 600f;
        for (var sy = 28; sy < 580; sy += 24)
        {
            foreach (var sx in xs)
            {
                var rx = Math.Clamp((int)((sx + 0.5f) * sxScale), 0, raw.GetWidth() - 1);
                var ry = Math.Clamp((int)((sy + 0.5f) * syScale), 0, raw.GetHeight() - 1);
                var got = raw.GetPixel(rx, ry);
                var exp = wide.GetPixel(sx, sy);
                sum += (MathF.Abs(got.R - exp.R) + MathF.Abs(got.G - exp.G) + MathF.Abs(got.B - exp.B)) / 3.0 * 255.0;
                n++;
            }
        }
        return n == 0 ? 999.0 : sum / n;
    }

    private static double MeanRgb(Image img, int x0, int y0, int x1, int y1)
    {
        double sum = 0; var n = 0;
        for (var y = y0; y < y1; y += 3)
            for (var x = x0; x < x1; x += 3)
            {
                var p = img.GetPixel(x, y); sum += (p.R + p.G + p.B) / 3.0 * 255.0; n++;
            }
        return n == 0 ? 0 : sum / n;
    }

    // ------------------------------------------------------------------ title
    private async Task RunTitleWideAsync()
    {
        var window = DisplayServer.WindowGetSize();
        var title = await NewTitleAsync();
        LogState("titleReady");
        var visible = GetViewport().GetVisibleRect().Size;
        var wide = WidescreenArt.TitleBackground();
        var original = Raw(title, "_titleBackground") as Texture2D;
        var backdrop = GetTree().Root.GetNodeOrNull<WidescreenBackdrop>("WidescreenBackdrop");
        Check("title r108: launched at real 16:9 with wide setting ON -> visible 1066x600",
            MenuSettings.Widescreen16x9 && Near(visible, new Vector2(1066f, 600f)) &&
            window.X * 9 == window.Y * 16 && DisplayServer.WindowGetMode() == DisplayServer.WindowMode.Windowed,
            $"window={window} visible={visible} {WidescreenLayout.DescribeState()}");
        Check("title r108: 800x600 Title root stays centered at layout offset; overflow allowed only for wide",
            Near(title.Position, new Vector2(133f, 0f)) && Near(title.Size, new Vector2(800f, 600f)) && !title.ClipContents,
            $"pos={title.Position} size={title.Size} clip={title.ClipContents}");
        Check("title r108: Title-only dedicated 1066x600 illustration is selected (not a 9-slice, not the original 800 bitmap)",
            title.BackgroundKind == WidescreenArt.TitleWideKind && wide != null && wide.GetSize() == new Vector2(1066f, 600f) &&
            WidescreenArt.Describe().Contains("title/titlescreen.jpg", StringComparison.Ordinal) &&
            WidescreenArt.Describe().Contains("loaded=1", StringComparison.Ordinal),
            $"kind={title.BackgroundKind} wide={wide?.GetSize()} {WidescreenArt.Describe()}");
        Check("title r108: original 800x600 title art is still loaded for 4:3/fallback; logo/bar/text anchors unchanged",
            original != null && original.GetSize() == new Vector2(800f, 600f) &&
            (float)(typeof(TitleScreen).GetField("BarX", F)?.GetValue(null) ?? -1f) == 239f &&
            (float)(typeof(TitleScreen).GetField("BarWidth", F)?.GetValue(null) ?? -1f) == 314f &&
            Near((float)(Call(title, "TitleLogoY") ?? -1f), 15f) && Near((float)(Call(title, "StartButtonY") ?? -1f), 529f),
            $"orig={original?.GetSize()} logoY={Call(title, "TitleLogoY")} buttonY={Call(title, "StartButtonY")}");
        Check("title r108 wide: backdrop is plain black behind the native illustration (no blur texture/source/feather)",
            backdrop != null && (bool)(Raw(backdrop, "_black") ?? false) && Raw(backdrop, "_blurTexture") == null &&
            Raw(backdrop, "_sourceRef") == null && !(bool)(Raw(backdrop, "_feather") ?? true),
            $"black={Raw(backdrop, "_black")} blur={Raw(backdrop, "_blurTexture") != null} feather={Raw(backdrop, "_feather")}");
        var img = await Shot($"title_wide_{window.X}x{window.Y}");
        if (img != null && wide != null)
        {
            Check("title r108 raw: capture is the real window pixel size", img.GetWidth() == window.X && img.GetHeight() == window.Y,
                $"raw={img.GetWidth()}x{img.GetHeight()} window={window}");
            var match = WideArtMatch(img, wide.GetImage());
            Check("title r108 raw: both outer strips match the native 1066x600 illustration (wide art reaches both real screen edges, not blur)",
                match < 30.0, $"meanAbsDiffRGB={match:F2}/255 (threshold 30)");
            var left = img.GetPixel((int)(5f / 1066f * img.GetWidth()), img.GetHeight() / 2);
            var right = img.GetPixel((int)(1060f / 1066f * img.GetWidth()), img.GetHeight() / 2);
            Check("title r108 raw: left/right edge pixels are painted illustration, not black pillar",
                (left.R + left.G + left.B) > 0.15f && (right.R + right.G + right.B) > 0.15f, $"left={left} right={right}");
            GD.Print($"R108 TITLE pixels raw={img.GetWidth()}x{img.GetHeight()} meanLeft={MeanRgb(img, 0, 0, (int)(60f / 1066f * img.GetWidth()), img.GetHeight()):F2} meanRight={MeanRgb(img, img.GetWidth() - (int)(60f / 1066f * img.GetWidth()), 0, img.GetWidth(), img.GetHeight()):F2}");
        }
    }

    private async Task RunTitle43Async()
    {
        var title = await NewTitleAsync();
        LogState("title43Ready");
        var visible = GetViewport().GetVisibleRect().Size;
        var backdrop = GetTree().Root.GetNodeOrNull<WidescreenBackdrop>("WidescreenBackdrop");
        Check("title r108 4:3: OFF keeps original 800x600 title, root (0,0), clipped, no wide loader run",
            !MenuSettings.Widescreen16x9 && Near(visible, new Vector2(800f, 600f)) && Near(title.Position, Vector2.Zero) &&
            Near(title.Size, new Vector2(800f, 600f)) && title.ClipContents &&
            title.BackgroundKind == "original_800_blur_fallback" &&
            WidescreenArt.Describe().Contains("loaded=0", StringComparison.Ordinal),
            $"kind={title.BackgroundKind} visible={visible} pos={title.Position} clip={title.ClipContents} {WidescreenArt.Describe()}");
        Check("title r108 4:3: original 800x600 art loaded and r104 fallback state still built (never drawn at offset 0)",
            Raw(title, "_titleBackground") is Texture2D bg && bg.GetSize() == new Vector2(800f, 600f) &&
            backdrop != null && Raw(backdrop, "_blurTexture") is Texture2D && !(bool)(Raw(backdrop, "_black") ?? true) &&
            (bool)(Raw(backdrop, "_feather") ?? false),
            $"bg={(Raw(title, "_titleBackground") as Texture2D)?.GetSize()}");
        var img = await Shot("title_4x3_800x600");
        if (img != null) Check("title r108 4:3 raw: 800x600 original-size capture", img.GetWidth() == 800 && img.GetHeight() == 600,
            $"raw={img.GetWidth()}x{img.GetHeight()}");
    }

    private async Task RunTitleFallbackAsync()
    {
        var title = await NewTitleAsync();
        LogState("titleFallbackReady");
        var visible = GetViewport().GetVisibleRect().Size;
        var backdrop = GetTree().Root.GetNodeOrNull<WidescreenBackdrop>("WidescreenBackdrop");
        Check("title r108 fallback: 16:9 active but title illustration missing -> original 800 art + r104 blurred extension",
            MenuSettings.Widescreen16x9 && Near(visible, new Vector2(1066f, 600f)) &&
            title.BackgroundKind == "original_800_blur_fallback" && WidescreenArt.TitleBackground() == null &&
            backdrop != null && Raw(backdrop, "_blurTexture") is Texture2D && !(bool)(Raw(backdrop, "_black") ?? true) &&
            (bool)(Raw(backdrop, "_feather") ?? true) && Near(title.Position, new Vector2(133f, 0f)),
            $"kind={title.BackgroundKind} {WidescreenArt.Describe()} root={title.Position}");
        var img = await Shot("title_wide_missing_art_fallback_1280x720");
        if (img != null)
        {
            var leftMean = MeanRgb(img, 0, 0, 110, img.GetHeight());
            Check("title r108 fallback raw: 1280x720 soft side extension is painted (not flat black pillar)", leftMean > 10.0,
                $"leftBandMeanRGB={leftMean:F2}");
        }
    }

    private async Task RunTitleSavedFullscreenAsync()
    {
        var screen = DisplayServer.ScreenGetSize();
        var title = await NewTitleAsync();
        await WaitUntil(() => WidescreenLayout.IsFullscreenMode, 240);
        await Frames(10);
        LogState("titleSavedFullscreen");
        var wide = WidescreenArt.TitleBackground();
        var visible = GetViewport().GetVisibleRect().Size;
        Check("title r108 saved-fullscreen start: truly fullscreen at desktop size, 16:9 setting ON, visible 1066x600",
            WidescreenLayout.IsFullscreenMode && DisplayServer.WindowGetMode() == DisplayServer.WindowMode.Fullscreen &&
            DisplayServer.WindowGetSize() == screen && Near(visible, new Vector2(1066f, 600f)) && MenuSettings.Widescreen16x9,
            $"screen={screen} ds={DisplayServer.WindowGetSize()} visible={visible} {WidescreenLayout.DescribeState()}");
        Check("title r108 saved-fullscreen start: Title shows native wide art (root 133, overflow unclipped, backdrop black)",
            Near(title.Position, new Vector2(133f, 0f)) && Near(title.Size, new Vector2(800f, 600f)) && !title.ClipContents &&
            title.BackgroundKind == WidescreenArt.TitleWideKind &&
            (bool)(Raw(GetTree().Root.GetNodeOrNull<WidescreenBackdrop>("WidescreenBackdrop"), "_black") ?? false),
            $"kind={title.BackgroundKind} pos={title.Position} clip={title.ClipContents}");
        await Shot("title_savedfull_start_wide_2560x1440");

        WidescreenLayout.SetFullscreen(false, "r108-title-probe");
        await WaitUntil(() => !WidescreenLayout.IsFullscreenMode, 240);
        await Frames(12);
        LogState("titleAfterFullscreenExit");
        var osClient = OsClientSize();
        Check("title r108 fullscreen exit: OS client / Godot window / Window.Size all restored to 16:9 1280x720 (not 4:3 800x600)",
            !WidescreenLayout.IsFullscreenMode && DisplayServer.WindowGetSize() == new Vector2I(1280, 720) &&
            GetWindow().Size == new Vector2I(1280, 720) && osClient == new Vector2I(1280, 720),
            $"ds={DisplayServer.WindowGetSize()} win={GetWindow().Size} osClient={osClient} osOuter={OsOuterSize()}");
        Check("title r108 fullscreen exit: visible recomputed 1066x600 Expand, root 133, native wide title still active",
            Near(GetViewport().GetVisibleRect().Size, new Vector2(1066f, 600f)) &&
            GetWindow().ContentScaleAspect == Window.ContentScaleAspectEnum.Expand &&
            Near(title.Position, new Vector2(133f, 0f)) && !title.ClipContents &&
            title.BackgroundKind == WidescreenArt.TitleWideKind && WidescreenArt.IsActive(title) &&
            (bool)(Raw(GetTree().Root.GetNodeOrNull<WidescreenBackdrop>("WidescreenBackdrop"), "_black") ?? false),
            $"visible={GetViewport().GetVisibleRect().Size} aspect={GetWindow().ContentScaleAspect} kind={title.BackgroundKind} pos={title.Position}");
        var img = await Shot("title_after_fullscreen_exit_wide_1280x720");
        if (img != null && wide != null)
        {
            var match = WideArtMatch(img, wide.GetImage());
            Check("title r108 fullscreen exit raw: outer strips still match the native wide title illustration (no old blur cache)",
                img.GetWidth() == 1280 && img.GetHeight() == 720 && match < 30.0,
                $"raw={img.GetWidth()}x{img.GetHeight()} meanAbsDiffRGB={match:F2}");
        }
    }

    // ------------------------------------------------------------------ menu UI flow (windowed or saved-fullscreen start)
    private async Task RunMenuFlowAsync(bool savedFullscreen)
    {
        var screen = DisplayServer.ScreenGetSize();
        var prefix = savedFullscreen ? "menu_savedfull" : "menu_wide";
        var menu = await NewMenuAsync();
        if (savedFullscreen)
        {
            await WaitUntil(() => WidescreenLayout.IsFullscreenMode, 240);
            await WaitUntil(() => menu.SelectorArtIsWide, 4000);
            await Frames(12);
        }
        LogState(savedFullscreen ? "menuReadySavedFull" : "menuReadyWindowed");
        var visible = GetViewport().GetVisibleRect().Size;
        var backdrop = GetTree().Root.GetNodeOrNull<WidescreenBackdrop>("WidescreenBackdrop");
        Check("menu r108: 16:9 setting ON + real logical viewport 1066x600; root 133, wide selector active",
            MenuSettings.Widescreen16x9 && Near(visible, new Vector2(1066f, 600f)) && Near(menu.Position, new Vector2(133f, 0f)) &&
            menu.SelectorArtIsWide && WidescreenArt.IsActive(menu) && !menu.ClipContents,
            $"visible={visible} pos={menu.Position} wideArt={menu.SelectorArtIsWide} clip={menu.ClipContents}");
        if (savedFullscreen)
        {
            Check("menu r108 saved-fullscreen start: FullScreen mode at desktop size, visible 1066x600, 16:9 selector active before any click",
                WidescreenLayout.IsFullscreenMode && DisplayServer.WindowGetMode() == DisplayServer.WindowMode.Fullscreen &&
                DisplayServer.WindowGetSize() == screen && menu.SelectorArtIsWide,
                $"window={DisplayServer.WindowGetSize()} screen={screen}");
            await Shot(prefix + "_in_fullscreen_wide_2560x1440");
        }
        else
        {
            var osClient = OsClientSize();
            Check("menu r108 windowed-16:9 start: 1280x720 real client (Godot/Window/OS), wide selector active, no blur",
                !WidescreenLayout.IsFullscreenMode && DisplayServer.WindowGetSize() == new Vector2I(1280, 720) &&
                GetWindow().Size == new Vector2I(1280, 720) && osClient == new Vector2I(1280, 720) &&
                backdrop != null && (bool)(Raw(backdrop, "_black") ?? false) && Raw(backdrop, "_blurTexture") == null,
                $"ds={DisplayServer.WindowGetSize()} osClient={osClient} osOuter={OsOuterSize()}");
            await Shot(prefix + "_before_fullscreen_1280x720");
        }

        Call(menu, "OpenOptions");
        await Frames(5);
        var options = Raw(menu, "_options") as OptionsOverlay;
        Check("menu r108: main-menu Options opens for the real Full Screen checkbox click",
            options != null && GodotObject.IsInstanceValid(options), $"options={(options != null)}");
        if (options == null) return;
        var fullRect = StaticRect(typeof(OptionsOverlay), "FullCheckboxRect");
        var okRect = StaticRect(typeof(OptionsOverlay), "OkButtonRect");
        Check("menu r108: Full Screen checkbox rect is the original Options-local (472,277,46x45)",
            fullRect == new Rect2(472f, 277f, 46f, 45f), $"rect={fullRect}");

        if (savedFullscreen)
        {
            // The persisted setting is already Full Screen, so the first real checkbox click exits.
            Check("menu r108 saved-fullscreen: Full Screen setting is ON before the exit click",
                MenuSettings.FullScreen && WidescreenLayout.IsFullscreenMode, $"full={MenuSettings.FullScreen} {WidescreenLayout.DescribeState()}");
            await ClickAsync(menu.Position + options.DialogDragOffset + fullRect.GetCenter());
        }
        else
        {
            await ClickAsync(menu.Position + options.DialogDragOffset + fullRect.GetCenter());
            var entered = await WaitUntil(() => WidescreenLayout.IsFullscreenMode, 240);
            await Frames(12);
            LogState("menuAfterEnterFullscreen");
            Check("menu r108 click: Options Full Screen checkbox really enters engine Fullscreen at desktop size",
                entered && DisplayServer.WindowGetMode() == DisplayServer.WindowMode.Fullscreen && DisplayServer.WindowGetSize() == screen,
                $"entered={entered} mode={DisplayServer.WindowGetMode()} ds={DisplayServer.WindowGetSize()} screen={screen}");
            Check("menu r108 in fullscreen: wide selector stays active; visible 1066x600; root 133; fullscreen=true persisted, wide=true",
                Near(GetViewport().GetVisibleRect().Size, new Vector2(1066f, 600f)) && Near(menu.Position, new Vector2(133f, 0f)) &&
                menu.SelectorArtIsWide && WidescreenArt.IsActive(menu) && MenuSettings.FullScreen && MenuSettings.Widescreen16x9 &&
                ConfigText().Contains("fullscreen=true", StringComparison.Ordinal) && ConfigText().Contains("widescreen16x9=true", StringComparison.Ordinal),
                $"{WidescreenLayout.DescribeState()} wideArt={menu.SelectorArtIsWide}");
            Check("menu r108 in fullscreen: OS client covers the full desktop (>= screen), outer = client (title bar/borders gone)",
                OsClientSize().X >= screen.X && OsClientSize().Y >= screen.Y && OsOuterSize() == OsClientSize(),
                $"osClient={OsClientSize()} osOuter={OsOuterSize()} screen={screen}");
            await Shot(prefix + "_in_fullscreen_wide_2560x1440");

            options = Raw(menu, "_options") as OptionsOverlay;
            Check("menu r108: Options overlay survives fullscreen enter (same live dialog)",
                options != null && GodotObject.IsInstanceValid(options), $"alive={(options != null)}");
            if (options == null) return;
            await ClickAsync(menu.Position + options.DialogDragOffset + fullRect.GetCenter());
        }
        var exited = await WaitUntil(() => !WidescreenLayout.IsFullscreenMode, 240);
        await Frames(14);
        LogState("menuAfterExitFullscreen");
        visible = GetViewport().GetVisibleRect().Size;
        var client = OsClientSize(); var outer = OsOuterSize();
        Check("menu r108 click exit: mode Windowed; OS client = Window.Size = DisplayServer = 1280x720 (16:9, not 800x600)",
            exited && DisplayServer.WindowGetMode() == DisplayServer.WindowMode.Windowed &&
            DisplayServer.WindowGetSize() == new Vector2I(1280, 720) && GetWindow().Size == new Vector2I(1280, 720) &&
            client == new Vector2I(1280, 720),
            $"ds={DisplayServer.WindowGetSize()} win={GetWindow().Size} osClient={client} osOuter={outer}");
        Check("menu r108 exit: normal window chrome is back (outer window > client; title bar is outside the 16:9 client area)",
            outer.X >= client.X && outer.Y > client.Y, $"osClient={client} osOuter={outer} titleBarH={outer.Y - client.Y}");
        Check("menu r108 exit: visible recomputed to 1066x600 Expand; root 133; wide selector STILL active (not 4:3 / no stale material)",
            Near(visible, new Vector2(1066f, 600f)) && GetWindow().ContentScaleAspect == Window.ContentScaleAspectEnum.Expand &&
            Near(menu.Position, new Vector2(133f, 0f)) && !menu.ClipContents && menu.SelectorArtIsWide && WidescreenArt.IsActive(menu) &&
            backdrop != null && (bool)(Raw(backdrop, "_black") ?? false) && Raw(backdrop, "_blurTexture") == null,
            $"visible={visible} aspect={GetWindow().ContentScaleAspect} pos={menu.Position} wideArt={menu.SelectorArtIsWide} backdropBlur={Raw(backdrop, "_blurTexture") != null}");
        Check("menu r108 exit: settings persisted fullscreen=false + widescreen16x9=true; MenuSettings flags match",
            !MenuSettings.FullScreen && MenuSettings.Widescreen16x9 &&
            ConfigText().Contains("fullscreen=false", StringComparison.Ordinal) &&
            ConfigText().Contains("widescreen16x9=true", StringComparison.Ordinal),
            ConfigText().Replace("\n", " ").Replace("\r", " "));
        await Shot(prefix + "_after_exit_options_1280x720");

        options = Raw(menu, "_options") as OptionsOverlay;
        if (options != null)
        {
            await ClickAsync(menu.Position + options.DialogDragOffset + okRect.GetCenter());
            await WaitUntil(() => Raw(menu, "_options") == null, 120);
            await Frames(10);
        }
        Check("menu r108 exit: OK closes Options; unobstructed main menu still renders the wide 16:9 selector after fullscreen",
            Raw(menu, "_options") == null && menu.SelectorArtIsWide && WidescreenArt.IsActive(menu) &&
            Near(GetViewport().GetVisibleRect().Size, new Vector2(1066f, 600f)) && Near(menu.Position, new Vector2(133f, 0f)),
            $"options={(Raw(menu, "_options") != null)} wideArt={menu.SelectorArtIsWide}");
        await Shot(prefix + "_after_fullscreen_exit_1280x720");
        Check("menu r108: WidescreenArt loaded only the three main-menu wide files (title art not loaded by Selector)",
            WidescreenArt.Describe().Contains("loaded=3", StringComparison.Ordinal) &&
            !WidescreenArt.Describe().Contains("title/", StringComparison.Ordinal), WidescreenArt.Describe());
    }

    // ------------------------------------------------------------------ non-canonical restored window (user screenshot ~1018x600)
    private async Task RunMenuNoncanonicalAsync()
    {
        var screen = DisplayServer.ScreenGetSize();
        var menu = await NewMenuAsync();
        LogState("menuNoncanonicalStart");
        var visible = GetViewport().GetVisibleRect().Size;
        var backdrop = GetTree().Root.GetNodeOrNull<WidescreenBackdrop>("WidescreenBackdrop");
        Check("menu r108 non-16:9 start: 16:9 setting ON but real client is 1018x600 -> wide art gate OFF, original selector + blur extension (the user's broken-window state)",
            MenuSettings.Widescreen16x9 && DisplayServer.WindowGetSize() == new Vector2I(1018, 600) &&
            GetWindow().Size == new Vector2I(1018, 600) && Near(visible, new Vector2(1018f, 600f)) &&
            Near(menu.Position, new Vector2(109f, 0f)) && !menu.SelectorArtIsWide && !WidescreenArt.IsActive(menu) &&
            backdrop != null && Raw(backdrop, "_blurTexture") is Texture2D && !(bool)(Raw(backdrop, "_black") ?? true),
            $"visible={visible} pos={menu.Position} wideArt={menu.SelectorArtIsWide} {WidescreenLayout.DescribeState()}");
        await Shot("menu_noncanonical_before_fullscreen_1018x600");

        Call(menu, "OpenOptions");
        await Frames(5);
        var options = Raw(menu, "_options") as OptionsOverlay;
        if (options == null) { Check("menu r108 non-16:9: Options opens", false); return; }
        Check("menu r108 non-16:9: Options opens", options != null && GodotObject.IsInstanceValid(options));
        var fullRect = StaticRect(typeof(OptionsOverlay), "FullCheckboxRect");
        var okRect = StaticRect(typeof(OptionsOverlay), "OkButtonRect");
        await ClickAsync(menu.Position + options!.DialogDragOffset + fullRect.GetCenter());
        var entered = await WaitUntil(() => WidescreenLayout.IsFullscreenMode, 240);
        await Frames(12);
        LogState("menuNoncanonicalAfterEnterFullscreen");
        Check("menu r108 non-16:9: real Full Screen click -> desktop fullscreen, visible recomputed 1066x600, wide selector active",
            entered && DisplayServer.WindowGetSize() == screen && Near(GetViewport().GetVisibleRect().Size, new Vector2(1066f, 600f)) &&
            Near(menu.Position, new Vector2(133f, 0f)) && menu.SelectorArtIsWide && WidescreenArt.IsActive(menu),
            $"ds={DisplayServer.WindowGetSize()} visible={GetViewport().GetVisibleRect().Size} pos={menu.Position} wideArt={menu.SelectorArtIsWide}");
        await Shot("menu_noncanonical_in_fullscreen_wide_2560x1440");

        options = Raw(menu, "_options") as OptionsOverlay;
        if (options == null) return;
        await ClickAsync(menu.Position + options.DialogDragOffset + fullRect.GetCenter());
        var exited = await WaitUntil(() => !WidescreenLayout.IsFullscreenMode, 240);
        await Frames(14);
        LogState("menuNoncanonicalAfterExitFullscreen");
        visible = GetViewport().GetVisibleRect().Size;
        var client = OsClientSize(); var outer = OsOuterSize();
        Check("menu r108 non-16:9 exit: engine-restored 1018x600 client is normalised to 1280x720 (DisplayServer/Window.Size/OS client)",
            exited && DisplayServer.WindowGetSize() == new Vector2I(1280, 720) && GetWindow().Size == new Vector2I(1280, 720) &&
            client == new Vector2I(1280, 720) && outer.Y > client.Y,
            $"ds={DisplayServer.WindowGetSize()} win={GetWindow().Size} osClient={client} osOuter={outer}");
        Check("menu r108 non-16:9 exit: visible 1066x600 Expand, root 133, wide selector + clear wide art active again (no stale 4:3 material)",
            Near(visible, new Vector2(1066f, 600f)) && GetWindow().ContentScaleAspect == Window.ContentScaleAspectEnum.Expand &&
            Near(menu.Position, new Vector2(133f, 0f)) && menu.SelectorArtIsWide && WidescreenArt.IsActive(menu) &&
            backdrop != null && (bool)(Raw(backdrop, "_black") ?? false) && Raw(backdrop, "_blurTexture") == null,
            $"visible={visible} aspect={GetWindow().ContentScaleAspect} pos={menu.Position} wideArt={menu.SelectorArtIsWide} blur={Raw(backdrop, "_blurTexture") != null}");
        Check("menu r108 non-16:9 exit: persisted fullscreen=false widescreen16x9=true",
            !MenuSettings.FullScreen && MenuSettings.Widescreen16x9 &&
            ConfigText().Contains("fullscreen=false", StringComparison.Ordinal) &&
            ConfigText().Contains("widescreen16x9=true", StringComparison.Ordinal),
            ConfigText().Replace("\n", " ").Replace("\r", " "));
        await Shot("menu_noncanonical_after_exit_options_1280x720");
        options = Raw(menu, "_options") as OptionsOverlay;
        if (options != null)
        {
            await ClickAsync(menu.Position + options.DialogDragOffset + okRect.GetCenter());
            await WaitUntil(() => Raw(menu, "_options") == null, 120);
            await Frames(10);
        }
        Check("menu r108 non-16:9 exit: Options OK closes; unobstructed menu shows wide selector at 1280x720 (user-reported blur gone)",
            Raw(menu, "_options") == null && menu.SelectorArtIsWide && WidescreenArt.IsActive(menu) &&
            Near(GetViewport().GetVisibleRect().Size, new Vector2(1066f, 600f)) && Near(menu.Position, new Vector2(133f, 0f)),
            $"options={Raw(menu, "_options") != null} wideArt={menu.SelectorArtIsWide} pos={menu.Position}");
        await Shot("menu_noncanonical_after_fullscreen_exit_1280x720");
    }

    // ------------------------------------------------------------------ in-level pause Options flow
    private async Task RunLevelFlowAsync()
    {
        var screen = DisplayServer.ScreenGetSize();
        var level = await NewLevelAsync("1-1");
        var rt = Raw(level, "_runtime") ?? throw new Exception("runtime missing");
        Check("level r108: 1-1 reaches Battle at 16:9 1280x720 with root 133",
            Prop(rt, "Phase")?.ToString() == "Battle" && Near(GetViewport().GetVisibleRect().Size, new Vector2(1066f, 600f)) &&
            Near(level.Position, new Vector2(133f, 0f)), $"phase={Prop(rt, "Phase")} pos={level.Position} visible={GetViewport().GetVisibleRect().Size}");
        await Shot("level_wide_before_fullscreen_1280x720");
        Call(level, "SetPaused", true, false);
        await Frames(5);
        Check("level r108: pause Options panel open (paused, no pause dialog)",
            (bool)(Raw(level, "_paused") ?? false) && !(bool)(Raw(level, "_pauseDialog") ?? false));
        await Shot("level_pause_options_wide_1280x720");
        var fullRect = StaticRect(typeof(OptionsOverlay), "FullCheckboxRect");
        var targetBefore = (Vector2)(Prop(rt, "SunCollectTarget") ?? Vector2.Zero);
        GD.Print($"R108 LEVEL pause state before click pos={level.Position} offset={level.PauseOptionsDragOffset} target={targetBefore} {WidescreenLayout.DescribeState()}");

        await ClickAsync(level.Position + level.PauseOptionsDragOffset + fullRect.GetCenter());
        var entered = await WaitUntil(() => WidescreenLayout.IsFullscreenMode, 240);
        await Frames(12);
        LogState("levelAfterEnterFullscreen");
        Check("level r108 click: pause Options Full Screen enters real Fullscreen at desktop size",
            entered && DisplayServer.WindowGetMode() == DisplayServer.WindowMode.Fullscreen && DisplayServer.WindowGetSize() == screen,
            $"ds={DisplayServer.WindowGetSize()} screen={screen}");
        Check("level r108 in fullscreen: level still paused, root 133, visible 1066x600, wide runtime SunCollectTarget stays original (45,30), fullscreen=true persisted",
            (bool)(Raw(level, "_paused") ?? false) && Near(level.Position, new Vector2(133f, 0f)) &&
            Near(GetViewport().GetVisibleRect().Size, new Vector2(1066f, 600f)) && WidescreenArt.IsActive(level) &&
            Near((Vector2)(Prop(rt, "SunCollectTarget") ?? Vector2.Zero), new Vector2(45f, 30f), 0.05f) &&
            ConfigText().Contains("fullscreen=true", StringComparison.Ordinal) && ConfigText().Contains("widescreen16x9=true", StringComparison.Ordinal),
            $"target={Prop(rt, "SunCollectTarget")} {WidescreenLayout.DescribeState()}");
        await Shot("level_in_fullscreen_wide_2560x1440");

        await ClickAsync(level.Position + level.PauseOptionsDragOffset + fullRect.GetCenter());
        var exited = await WaitUntil(() => !WidescreenLayout.IsFullscreenMode, 240);
        await Frames(14);
        LogState("levelAfterExitFullscreen");
        var client = OsClientSize(); var outer = OsOuterSize();
        var targetAfter = (Vector2)(Prop(rt, "SunCollectTarget") ?? Vector2.Zero);
        Check("level r108 click exit: Windowed 1280x720 real OS client / Window.Size / DisplayServer (16:9, not 800x600)",
            exited && DisplayServer.WindowGetMode() == DisplayServer.WindowMode.Windowed &&
            DisplayServer.WindowGetSize() == new Vector2I(1280, 720) && GetWindow().Size == new Vector2I(1280, 720) &&
            client == new Vector2I(1280, 720) && outer.Y > client.Y,
            $"ds={DisplayServer.WindowGetSize()} win={GetWindow().Size} osClient={client} osOuter={outer}");
        Check("level r108 exit: level root/visible recomputed (133, 1066x600 Expand), game remains paused",
            Near(level.Position, new Vector2(133f, 0f)) && Near(level.Size, new Vector2(800f, 600f)) && !level.ClipContents &&
            Near(GetViewport().GetVisibleRect().Size, new Vector2(1066f, 600f)) && GetWindow().ContentScaleAspect == Window.ContentScaleAspectEnum.Expand &&
            (bool)(Raw(level, "_paused") ?? false) && Near(level.PauseOptionsDragOffset, Vector2.Zero),
            $"pos={level.Position} size={level.Size} clip={level.ClipContents} visible={GetViewport().GetVisibleRect().Size} paused={Raw(level, "_paused")}");
        Check("level r108 exit: wide state recomputed for the stage/UI; runtime targets remain original content (sun 45,30; coin 39,558), WidescreenArt active; backdrop not blur",
            WidescreenArt.IsActive(level) && Near(targetAfter, new Vector2(45f, 30f), 0.05f) &&
            Near((Vector2)(Prop(rt, "CoinCollectTarget") ?? Vector2.Zero), new Vector2(39f, 558f), 0.05f),
            $"sunTarget={targetAfter} coinTarget={Prop(rt, "CoinCollectTarget")}");
        Check("level r108 exit: fullscreen=false + widescreen16x9=true persisted",
            !MenuSettings.FullScreen && MenuSettings.Widescreen16x9 &&
            ConfigText().Contains("fullscreen=false", StringComparison.Ordinal) &&
            ConfigText().Contains("widescreen16x9=true", StringComparison.Ordinal),
            ConfigText().Replace("\n", " ").Replace("\r", " "));
        await Shot("level_pause_options_after_fullscreen_exit_wide_1280x720");
        Call(level, "SetPaused", false, false);
        await Frames(8);
        Check("level r108: after resume the level still runs wide 16:9 at 1280x720",
            !(bool)(Raw(level, "_paused") ?? false) && Near(level.Position, new Vector2(133f, 0f)) &&
            Near(GetViewport().GetVisibleRect().Size, new Vector2(1066f, 600f)) && DisplayServer.WindowGetSize() == new Vector2I(1280, 720),
            $"paused={Raw(level, "_paused")} pos={level.Position}");
        await Shot("level_after_fullscreen_exit_wide_1280x720");
    }

    // ------------------------------------------------------------------ 4:3 controls
    private async Task RunMenu43Async(bool savedFullscreen)
    {
        var screen = DisplayServer.ScreenGetSize();
        var prefix = savedFullscreen ? "menu43_savedfull" : "menu43_windowed";
        var menu = await NewMenuAsync();
        if (savedFullscreen)
        {
            await WaitUntil(() => WidescreenLayout.IsFullscreenMode, 240);
            await Frames(10);
        }
        LogState(savedFullscreen ? "menu43ReadySavedFull" : "menu43ReadyWindowed");
        var visible = GetViewport().GetVisibleRect().Size;
        Check("menu r108 4:3: wide OFF, original selector, visible 800x600 Keep, root (0,0), not clipped",
            !MenuSettings.Widescreen16x9 && !menu.SelectorArtIsWide && Near(visible, new Vector2(800f, 600f)) &&
            GetWindow().ContentScaleAspect == Window.ContentScaleAspectEnum.Keep && Near(menu.Position, Vector2.Zero) && menu.ClipContents,
            $"visible={visible} aspect={GetWindow().ContentScaleAspect} pos={menu.Position} wideArt={menu.SelectorArtIsWide}");
        if (savedFullscreen)
        {
            Check("menu r108 4:3 saved-fullscreen start: real Fullscreen at desktop size, logical viewport stays 800x600 Keep",
                WidescreenLayout.IsFullscreenMode && DisplayServer.WindowGetMode() == DisplayServer.WindowMode.Fullscreen &&
                DisplayServer.WindowGetSize() == screen && Near(visible, new Vector2(800f, 600f)) && !menu.SelectorArtIsWide,
                $"ds={DisplayServer.WindowGetSize()} screen={screen} visible={visible}");
            await Shot(prefix + "_start_fullscreen_2560x1440");
        }
        else
        {
            Check("menu r108 4:3 windowed start: OS client = Window.Size = DisplayServer = 800x600",
                !WidescreenLayout.IsFullscreenMode && DisplayServer.WindowGetSize() == new Vector2I(800, 600) &&
                GetWindow().Size == new Vector2I(800, 600) && OsClientSize() == new Vector2I(800, 600),
                $"ds={DisplayServer.WindowGetSize()} osClient={OsClientSize()} osOuter={OsOuterSize()}");
            await Shot(prefix + "_before_fullscreen_800x600");
        }

        Call(menu, "OpenOptions");
        await Frames(5);
        var options = Raw(menu, "_options") as OptionsOverlay;
        Check("menu r108 4:3: Options opens for the real Full Screen click", options != null && GodotObject.IsInstanceValid(options));
        if (options == null) return;
        var fullRect = StaticRect(typeof(OptionsOverlay), "FullCheckboxRect");

        if (!savedFullscreen)
        {
            await ClickAsync(menu.Position + options.DialogDragOffset + fullRect.GetCenter());
            var entered = await WaitUntil(() => WidescreenLayout.IsFullscreenMode, 240);
            await Frames(12);
            LogState("menu43AfterEnterFullscreen");
            Check("menu r108 4:3 click: enters real Fullscreen at desktop size, 800x600 Keep logical viewport retained (pillar bars), original selector active",
                entered && DisplayServer.WindowGetMode() == DisplayServer.WindowMode.Fullscreen && DisplayServer.WindowGetSize() == screen &&
                Near(GetViewport().GetVisibleRect().Size, new Vector2(800f, 600f)) &&
                GetWindow().ContentScaleAspect == Window.ContentScaleAspectEnum.Keep && !menu.SelectorArtIsWide &&
                MenuSettings.FullScreen && !MenuSettings.Widescreen16x9 && Near(menu.Position, Vector2.Zero),
                $"ds={DisplayServer.WindowGetSize()} visible={GetViewport().GetVisibleRect().Size} aspect={GetWindow().ContentScaleAspect}");
            await Shot(prefix + "_in_fullscreen_2560x1440");
            options = Raw(menu, "_options") as OptionsOverlay;
            if (options == null) return;
        }

        await ClickAsync(menu.Position + options.DialogDragOffset + fullRect.GetCenter());
        var exited = await WaitUntil(() => !WidescreenLayout.IsFullscreenMode, 240);
        await Frames(14);
        LogState("menu43AfterExitFullscreen");
        var client = OsClientSize(); var outer = OsOuterSize();
        visible = GetViewport().GetVisibleRect().Size;
        Check("menu r108 4:3 exit: Windowed 800x600 original window (DisplayServer/Window.Size/OS client), visible 800x600 Keep, root 0",
            exited && DisplayServer.WindowGetMode() == DisplayServer.WindowMode.Windowed &&
            DisplayServer.WindowGetSize() == new Vector2I(800, 600) && GetWindow().Size == new Vector2I(800, 600) &&
            client == new Vector2I(800, 600) && outer.Y > client.Y && Near(visible, new Vector2(800f, 600f)) &&
            GetWindow().ContentScaleAspect == Window.ContentScaleAspectEnum.Keep &&
            Near(menu.Position, Vector2.Zero) && menu.ClipContents && !menu.SelectorArtIsWide && !MenuSettings.Widescreen16x9,
            $"ds={DisplayServer.WindowGetSize()} win={GetWindow().Size} osClient={client} osOuter={outer} visible={visible} aspect={GetWindow().ContentScaleAspect} pos={menu.Position}");
        Check("menu r108 4:3 exit: persisted fullscreen=false + widescreen16x9=false; no wide art loaded",
            !MenuSettings.FullScreen && !MenuSettings.Widescreen16x9 &&
            ConfigText().Contains("fullscreen=false", StringComparison.Ordinal) &&
            ConfigText().Contains("widescreen16x9=false", StringComparison.Ordinal) &&
            WidescreenArt.Describe().Contains("loaded=0", StringComparison.Ordinal),
            $"cfg={ConfigText().Replace("\n", " ").Replace("\r", " ")} {WidescreenArt.Describe()}");
        await Shot(prefix + "_after_exit_800x600");
    }
}
