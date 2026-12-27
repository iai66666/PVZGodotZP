using System;
using Godot;
using PVZGodotZP.Core;
using PVZGodotZP.UI.Menus;
using PVZGodotZP.UI.Startup;

namespace PVZGodotZP.UI;

/// <summary>
/// v1.0.1 multi-aspect display-mode helpers.
///   Target base: 4:3 mode -> 800x600, 16:9 mode -> 1066x600. The target ratio is compared
///   with the real window client ratio, re-evaluated whenever the window size/mode changes:
///     screen ratio &gt; target ratio  -> Aspect=Keep with the target base: the logical
///         visible rect is exactly the target base; the whole game is centered with pure
///         black pillar bars (e.g. 2400x1080 phone in 16:9 mode -> 1066x600 + side black).
///     screen ratio &lt;= target ratio -> Aspect=Expand with the original 800x600 base: the
///         old narrow-screen crop behaviour is kept (16:10 -> visible 960x600, 4:3 ->
///         800x600; a 16:9 1280x720/1920x1080 window -> 1066x600).
///   The original 800x600 stage stays centered at ((visible-800)/2,(visible-600)/2) and is
///   never scaled or re-laid-out. Scenes whose real art extends beyond 800x600 (LevelScene
///   background, street and lawn; Intro10) pass allowOverflow=true so the existing world
///   drawing spills to the full visible view. Wide menus draw their real 1066-wide local
///   illustration centered at content x=-133 and crop its sides on narrow screens; anything
///   not covered by artwork is pure solid black (WidescreenBackdrop no longer blurs).
/// r108/r114 behaviour retained: fullscreen exit restores a real 16:9 client when the
///   setting is ON, and a saved 16:9 windowed session opens with a 16:9 client area.
/// </summary>
public static class WidescreenLayout
{
    public const float ContentWidth = 800f;
    public const float ContentHeight = 600f;
    public const int BaseWidth = 800;
    public const int BaseHeight = 600;
    public const int ToggleWindowWidth = 1280;
    public const int ToggleWindowHeight = 720;
    public const int DefaultWindowWidth = 800;
    public const int DefaultWindowHeight = 600;
    /// <summary>v1.0.1: logical target base of 16:9 mode (native wide illustration width).</summary>
    public const int WideBaseWidth = 1066;
    /// <summary>Target ratio for the Keep decision: 1066/600 for 16:9 mode, 800/600 for 4:3.</summary>
    public static float TargetAspect(bool widescreen) =>
        widescreen ? WideBaseWidth / (float)BaseHeight : BaseWidth / (float)BaseHeight;
    public static Vector2I TargetBaseSize(bool widescreen) =>
        widescreen ? new Vector2I(WideBaseWidth, BaseHeight) : new Vector2I(BaseWidth, BaseHeight);

    private static bool _windowArgParsed;
    private static bool _hasWindowSizeArg;
    private static Vector2I _windowSizeArg;

    /// <summary>Explicit capture window size from `-- --window-size=WxH` (null when not given).</summary>
    public static Vector2I? WindowSizeArg
    {
        get
        {
            ParseWindowSizeArg();
            return _hasWindowSizeArg ? _windowSizeArg : null;
        }
    }

    private static void ParseWindowSizeArg()
    {
        if (_windowArgParsed)
            return;
        _windowArgParsed = true;
        foreach (var raw in OS.GetCmdlineUserArgs())
        {
            if (!raw.StartsWith("--window-size=", StringComparison.OrdinalIgnoreCase))
                continue;
            var value = raw["--window-size=".Length..].Trim();
            var parts = value.Split(new[] { 'x', 'X', '*', '×' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 2 &&
                int.TryParse(parts[0], out var width) && int.TryParse(parts[1], out var height) &&
                width >= 320 && width <= 7680 && height >= 240 && height <= 4320)
            {
                _hasWindowSizeArg = true;
                _windowSizeArg = new Vector2I(width, height);
            }
            else
            {
                GD.PushWarning($"WIDESCREEN ignoring invalid --window-size value '{value}'");
            }
        }
    }

    public static Window? MainWindow => (Engine.GetMainLoop() as SceneTree)?.Root;

    public static Vector2 VisibleSize(Control node) => node.GetViewport().GetVisibleRect().Size;

    public static Vector2 VisibleSize()
    {
        var window = MainWindow;
        return window != null ? window.GetVisibleRect().Size : new Vector2(ContentWidth, ContentHeight);
    }

    /// <summary>Logical offset that centers the 800x600 content in the visible logical rect.</summary>
    public static Vector2 ContentOffset(Vector2 visible) =>
        new(Mathf.Max(0f, (visible.X - ContentWidth) * 0.5f),
            Mathf.Max(0f, (visible.Y - ContentHeight) * 0.5f));

    /// <summary>Width of the full visible span in the content root's local coordinates (800 at 4:3).</summary>
    public static float VisibleSpanWidth(float visibleWidth) =>
        ContentWidth + 2f * Mathf.Max(0f, (visibleWidth - ContentWidth) * 0.5f);

    /// <summary>Full visible rect in content-root local coordinates: (-offset, visible size). At 4:3 = (0,0,800,600).</summary>
    public static Rect2 VisibleSpanInContent(Vector2 visible)
    {
        var offset = ContentOffset(visible);
        return new Rect2(-offset.X, -offset.Y, ContentWidth + 2f * offset.X, ContentHeight + 2f * offset.Y);
    }

    public static Rect2 VisibleSpanInContent(Control node) => VisibleSpanInContent(VisibleSize(node));

    /// <summary>
    /// r104: keeps a width-filling stage texture covering the whole visible span. 'origin' is the
    /// content-local x where the texture's pixel column 0 is drawn (4:3 origin=offsetX-camera).
    /// Visible span is [-half, 800+half]; the texture must start at or left of -half and end at or
    /// right of 800+half. Used to clamp the intro camera / ZombiesWon board shift to real art.
    /// If the texture is narrower than the span both sides are balanced around its midpoint.
    /// </summary>
    public static float ClampOriginToCover(float origin, float textureWidth, float visibleWidth)
    {
        if (textureWidth <= 0f || visibleWidth <= ContentWidth + 0.01f)
            return origin;
        var half = (visibleWidth - ContentWidth) * 0.5f;
        var low = ContentWidth + half - textureWidth;
        var high = -half;
        return low <= high ? Mathf.Clamp(origin, low, high) : (low + high) * 0.5f;
    }

    public static bool IsWidescreenEnabled
    {
        get
        {
            MenuSettings.EnsureLoaded();
            return MenuSettings.Widescreen16x9;
        }
    }

    /// <summary>
    /// Applies the stretch/aspect settings. resizeWindow is only true for the user toggling
    /// the checkbox at runtime: in a windowed 4:3 window turning 16:9 ON grows the client area
    /// to 1280x720 so the change is visible immediately (no scene reload). Turning it OFF keeps
    /// the window size: the 800x600 content falls back to centered 4:3 with black side bars.
    /// Capture/headless runs never auto-resize the window.
    /// </summary>
    public static void ApplyDisplayMode(bool widescreen, bool resizeWindow = false)
    {
        var window = MainWindow;
        if (window == null)
            return;
        ConfigureDisplayMode(window, widescreen);
        if (!widescreen || !resizeWindow)
            return;
        if (DisplayServer.GetName() == "headless")
            return;
        if (window.Mode != Window.ModeEnum.Windowed)
            return;
        if (MenuCapture.Requested || StartupFrameCapture.Enabled)
            return;
        var size = DisplayServer.WindowGetSize();
        if (size.X <= 0 || size.Y <= 0)
            return;
        var ratio = size.X / (float)size.Y;
        if (Mathf.Abs(ratio - 4f / 3f) > 0.035f)
            return;
        DisplayServer.WindowSetSize(new Vector2I(ToggleWindowWidth, ToggleWindowHeight));
        // The window just became a real 16:9 client: re-evaluate against its new ratio.
        ConfigureDisplayMode(window, widescreen);
        GD.Print($"WIDESCREEN toggle grew 4:3 window {size.X}x{size.Y} -> {ToggleWindowWidth}x{ToggleWindowHeight} {DescribeState()}");
    }

    private static Window? _trackedWindow;
    private static bool _applyingScale;

    /// <summary>
    /// v1.0.1: the one place that sets the canvas_items/fractional scale contract and picks
    /// between the two regimes using the REAL window client size:
    ///   screenRatio &gt; targetRatio  -> ContentScaleSize = target base (16:9:1066x600, 4:3:800x600),
    ///                             ContentScaleAspect = Keep  -> visible == target base, pure black bars.
    ///   screenRatio &lt;= targetRatio -> ContentScaleSize = 800x600, Aspect = Expand -> the original
    ///                             narrow-screen crop (visible width = 600 * screenRatio, height 600;
    ///                             at 16:9 1280x720/1920x1080 that is 1066.667/1066x600 class target).
    /// Tracks Window.SizeChanged so dragging/maximizing/fullscreen toggles re-evaluate too.
    /// </summary>
    private static void ConfigureDisplayMode(Window window, bool widescreen)
    {
        _applyingScale = true;
        try
        {
            window.ContentScaleMode = Window.ContentScaleModeEnum.CanvasItems;
            window.ContentScaleStretch = Window.ContentScaleStretchEnum.Fractional;
            var pixelSize = DisplayServer.WindowGetSize();
            if (pixelSize.X <= 0 || pixelSize.Y <= 0)
                pixelSize = window.Size;
            var screenRatio = pixelSize.X > 0 && pixelSize.Y > 0 ? pixelSize.X / (float)pixelSize.Y : 0f;
            var widerThanTarget = screenRatio > 0f && screenRatio > TargetAspect(widescreen) + 0.00001f;
            var baseSize = widerThanTarget ? TargetBaseSize(widescreen) : new Vector2I(BaseWidth, BaseHeight);
            var aspect = widerThanTarget ? Window.ContentScaleAspectEnum.Keep : Window.ContentScaleAspectEnum.Expand;
            if (window.ContentScaleSize != baseSize)
                window.ContentScaleSize = baseSize;
            if (window.ContentScaleAspect != aspect)
                window.ContentScaleAspect = aspect;
            TrackWindowSize(window);
        }
        finally
        {
            _applyingScale = false;
        }
    }

    private static void TrackWindowSize(Window window)
    {
        if (_trackedWindow != null && GodotObject.IsInstanceValid(_trackedWindow) &&
            _trackedWindow.GetInstanceId() == window.GetInstanceId())
            return;
        if (_trackedWindow != null && GodotObject.IsInstanceValid(_trackedWindow))
            _trackedWindow.SizeChanged -= OnWindowSizeChanged;
        _trackedWindow = window;
        window.SizeChanged += OnWindowSizeChanged;
    }

    private static void OnWindowSizeChanged()
    {
        if (_applyingScale)
            return;
        var window = MainWindow;
        if (window == null || !GodotObject.IsInstanceValid(window))
            return;
        ConfigureDisplayMode(window, IsWidescreenEnabled);
    }

    public static void ApplyFromSettings(bool resizeWindow = false) =>
        ApplyDisplayMode(IsWidescreenEnabled, resizeWindow);

    private static bool _startupWindowSettled;

    /// <summary>
    /// r114: normal windowed startup reads the saved 16:9 setting only after the window already
    /// exists at the Godot project default 800x600 (4:3) client size; ApplyDisplayMode only
    /// changed stretch/aspect, so a saved widescreen session still opened as an 800x600 window.
    /// Settle the startup client area exactly once per process, after the first screen loaded
    /// the settings: when the effective 16:9 mode is ON and the session is not saved fullscreen,
    /// grow a windowed 4:3 startup to the same 1280x720 (usable-desktop fitted) 16:9 client that
    /// SetFullscreen(false) restores / the Options toggle grows to (PreferredWidescreenWindowSize).
    /// 4:3 stays 800x600. Saved fullscreen is left alone: r108's SetFullscreen(true) then
    /// SetFullscreen(false) normalization owns the exit client size. Explicit engine
    /// --resolution (before `--`), --window-size capture sizing, --screenshot/--capture-dir
    /// automation, --headless and non-windowed modes (maximized/minimized/fullscreen) are
    /// never changed. The old launcher `-- --resolution 800x600` sits after `--` (a user arg,
    /// not an engine resolution) and therefore cannot pin the startup client to 4:3.
    /// </summary>
    public static void ApplyStartupWindowSize()
    {
        if (_startupWindowSettled)
            return;
        _startupWindowSettled = true;
        var window = MainWindow;
        if (window == null || DisplayServer.GetName() == "headless")
            return;
        // Parse first: capture runs force (or explicitly choose) their own window size below.
        MenuCapture.Parse();
        StartupFrameCapture.Parse();
        if (MenuCapture.Requested || StartupFrameCapture.Enabled || WindowSizeArg.HasValue)
            return;
        if (!IsWidescreenEnabled || MenuSettings.FullScreen)
            return;
        // Only a plain windowed startup is ours; --fullscreen/--maximized (engine args) are
        // explicit display choices, and r108's helpers own all later transitions.
        if (window.Mode != Window.ModeEnum.Windowed || IsFullscreenMode)
            return;
        if (HasExplicitResolutionArg())
            return;
        var before = DisplayServer.WindowGetSize();
        if (IsWidescreenWindowSize(before))
            return;
        var target = PreferredWidescreenWindowSize();
        DisplayServer.WindowSetSize(target);
        GD.Print($"WIDESCREEN startup window {before.X}x{before.Y} -> {target.X}x{target.Y} (16:9 windowed) {DescribeState()}");
    }

    /// <summary>
    /// r114: Godot 4.8 removes recognised engine switches (e.g. --resolution) from
    /// OS.GetCmdlineArgs() on Windows, so the real .NET process command line is consulted.
    /// Only tokens before the `--` separator are engine arguments; anything after `--` is a
    /// user/script argument and must not disable the saved 16:9 startup client size.
    /// </summary>
    private static bool HasExplicitResolutionArg()
    {
        if (PerformancePreferences.HasCommandLineSwitch(OS.GetCmdlineArgs(), "--resolution"))
            return true;
        foreach (var raw in System.Environment.GetCommandLineArgs())
        {
            if (raw == "--")
                break;
            if (PerformancePreferences.HasCommandLineSwitch(new[] { raw }, "--resolution"))
                return true;
        }
        return false;
    }

    /// <summary>r108: true while the root window is in either fullscreen mode.</summary>
    public static bool IsFullscreenMode
    {
        get
        {
            var window = MainWindow;
            return window != null &&
                   (window.Mode == Window.ModeEnum.Fullscreen || window.Mode == Window.ModeEnum.ExclusiveFullscreen);
        }
    }

    /// <summary>r108: a real 16:9 client size (1280x720, 1920x1080, or a DPI-fitted equivalent).</summary>
    public static bool IsWidescreenWindowSize(Vector2I size)
    {
        if (size.X <= 0 || size.Y <= 0)
            return false;
        return Mathf.Abs(size.X / (float)size.Y - 16f / 9f) <= 0.02f;
    }

    /// <summary>r108: canonical 1280x720 16:9 window, fitted to the usable desktop if it is smaller.</summary>
    public static Vector2I PreferredWidescreenWindowSize()
    {
        var width = ToggleWindowWidth;
        var height = ToggleWindowHeight;
        var usable = DisplayServer.ScreenGetUsableRect();
        if (usable.Size.X > 0 && usable.Size.Y > 0)
        {
            var maxHeight = Math.Min(height, Math.Min(usable.Size.Y, usable.Size.X * 9 / 16));
            if (maxHeight >= 240 && maxHeight < height)
            {
                height = maxHeight;
                width = (int)Math.Round(height * 16f / 9f);
            }
        }
        return new Vector2I(width, height);
    }

    /// <summary>
    /// r108: the single funnel for Full Screen toggles (startup saved setting, menu Options and
    /// pause Options). DisplayServer.WindowSetMode(Fullscreen) remembers the windowed client rect
    /// Godot last saw. When the game was launched already fullscreen, that rect is the 800x600
    /// project default; after leaving fullscreen the engine restored 800x600 while the 16:9
    /// setting stayed ON -> visible 800x600 -> IsWideViewport false -> every wide texture was
    /// lost. A windowed 16:9 session can also be restored to a non-16:9 DWM/DPI size. On both
    /// enter and exit v1.0.1 re-evaluates the stretch contract against the real window ratio
    /// (ConfigureDisplayMode): a fullscreen 4:3 OFF session on a 16:9 monitor now correctly uses
    /// Keep/800x600 instead of expanding to 1066; on exit, when the 16:9 setting is ON, keep a
    /// restored 16:9 client size or normalise it to 1280x720 (fitted to the screen). With the
    /// setting OFF the engine-restored 4:3 window stays 800x600 exactly as before. No scene
    /// reload: the root binder/backdrop/selector/title all recompute from the new visible rect.
    /// </summary>
    public static void SetFullscreen(bool enabled, string source = "options")
    {
        var window = MainWindow;
        if (window == null)
            return;
        var wasFullscreen = IsFullscreenMode;
        if (enabled == wasFullscreen)
            return;
        if (enabled)
        {
            DisplayServer.WindowSetMode(DisplayServer.WindowMode.Fullscreen);
            ConfigureDisplayMode(window, IsWidescreenEnabled);
            GD.Print($"WIDESCREEN fullscreen enter source={source} fixedWide={IsWidescreenEnabled} {DescribeState()}");
            return;
        }

        DisplayServer.WindowSetMode(DisplayServer.WindowMode.Windowed);
        var restored = DisplayServer.WindowGetSize();
        var wide = IsWidescreenEnabled;
        // Re-assert canvas_items/fractional + re-evaluate Keep/Expand against the restored client
        // ratio (the 16:9 setting alone no longer decides Keep: a 16:10 restored window crops).
        ConfigureDisplayMode(window, wide);

        if (!wide)
        {
            GD.Print($"WIDESCREEN fullscreen exit source={source} restored={restored.X}x{restored.Y} kept (4:3 mode) {DescribeState()}");
            return;
        }
        if (IsWidescreenWindowSize(restored))
        {
            GD.Print($"WIDESCREEN fullscreen exit source={source} restored={restored.X}x{restored.Y} kept (16:9 client) {DescribeState()}");
            return;
        }
        var target = PreferredWidescreenWindowSize();
        DisplayServer.WindowSetSize(target);
        ConfigureDisplayMode(window, wide);
        GD.Print($"WIDESCREEN fullscreen exit source={source} restored={restored.X}x{restored.Y} -> normalized={target.X}x{target.Y} (16:9 client) {DescribeState()}");
    }

    /// <summary>
    /// Turns the scene's root Control into the fixed 800x600 content root at the centered offset.
    /// All child controls / overlays / dialogs stay in the original 800x600 coordinate space, so
    /// their drawing, hit rects, DialogDrag limits and GetLocalMousePosition() are unchanged.
    /// allowOverflow=true (LevelScene, Intro10): in widescreen the root is NOT clipped so the real
    /// wider world art (1400x600 backgrounds, actors in the extra area, full-width fades) shows
    /// through. Menus leave it false: their fixed illustration stays 800x600; wide menus opt in
    /// to their real 1066-wide local art, and anything uncovered is pure solid black.
    /// </summary>
    public static void AttachContentRoot(Control root, bool allowOverflow = false)
    {
        root.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.TopLeft);
        root.Size = new Vector2(ContentWidth, ContentHeight);
        var offset = ContentOffset(VisibleSize(root));
        root.Position = offset;
        root.ClipContents = !(allowOverflow && offset.X > 0.01f);
        var existing = root.GetNodeOrNull<WidescreenRootBinder>("WidescreenRootBinder");
        if (existing == null)
            root.AddChild(new WidescreenRootBinder { Name = "WidescreenRootBinder", AllowOverflow = allowOverflow });
        else
            existing.AllowOverflow = allowOverflow;
        GD.Print($"WIDESCREEN attach root={root.Name} position={root.Position} size={root.Size} " +
                 $"visible={VisibleSize(root)} clip={root.ClipContents} overflow={allowOverflow}");
    }

    public static string DescribeState()
    {
        var window = MainWindow;
        if (window == null)
            return "window=null";
        var visible = window.GetVisibleRect().Size;
        var offset = ContentOffset(visible);
        var windowSize = DisplayServer.WindowGetSize();
        var baseSize = window.ContentScaleSize;
        return $"window={windowSize} visible={visible.X:0.##}x{visible.Y:0.##} " +
               $"offset={offset.X:0.##},{offset.Y:0.##} mode={(window.ContentScaleAspect == Window.ContentScaleAspectEnum.Expand ? "expand" : "keep")} " +
               $"base={baseSize.X}x{baseSize.Y} widescreen={IsWidescreenEnabled}";
    }
}

/// <summary>Keeps its parent content root centered at the 800x600 offset when the viewport changes.</summary>
public partial class WidescreenRootBinder : Node
{
    public bool AllowOverflow { get; set; }
    private Control? _root;
    private Viewport? _viewport;

    public override void _Ready()
    {
        _root = GetParentOrNull<Control>();
        _viewport = GetViewport();
        if (_viewport != null && GodotObject.IsInstanceValid(_viewport))
            _viewport.SizeChanged += Relayout;
        Relayout();
    }

    public override void _ExitTree()
    {
        if (_viewport != null && GodotObject.IsInstanceValid(_viewport))
            _viewport.SizeChanged -= Relayout;
        _viewport = null;
    }

    private void Relayout()
    {
        if (_root == null || !GodotObject.IsInstanceValid(_root))
            return;
        var viewport = _viewport ?? _root.GetViewport();
        if (viewport == null)
            return;
        var visible = viewport.GetVisibleRect().Size;
        var offset = WidescreenLayout.ContentOffset(visible);
        _root.Position = offset;
        _root.Size = new Vector2(WidescreenLayout.ContentWidth, WidescreenLayout.ContentHeight);
        _root.ClipContents = !(AllowOverflow && offset.X > 0.01f);
    }
}
