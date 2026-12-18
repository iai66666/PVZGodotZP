using System;
using Godot;
using PVZGodotZP.UI.Menus;
using PVZGodotZP.UI.Startup;

namespace PVZGodotZP.UI;

/// <summary>
/// r104: 16:9 display-mode helpers.
///   OFF (MenuSettings.Widescreen16x9 == false): ContentScaleAspect=Keep -> 800x600 centered
///        with black pillar/letterbox bars in any window shape (fractional scaling).
///   ON : ContentScaleAspect=Expand -> at 1280x720 the logical viewport is 1066x600; the
///        original 800x600 stage stays centered at ((visible-800)/2,0) and is never scaled or
///        re-laid-out. Scenes whose real art extends beyond 800x600 (LevelScene background,
///        street and lawn; Intro10) pass allowOverflow=true so the existing world drawing
///        spills to the full visible view instead of showing a fabricated backdrop. Scenes
///        whose art is a fixed 800x600 illustration (title, selector, options) keep clipping
///        and use WidescreenBackdrop for a soft extension of that same art.
/// </summary>
public static class WidescreenLayout
{
    public const float ContentWidth = 800f;
    public const float ContentHeight = 600f;
    public const int BaseWidth = 800;
    public const int BaseHeight = 600;
    public const int ToggleWindowWidth = 1280;
    public const int ToggleWindowHeight = 720;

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
        window.ContentScaleMode = Window.ContentScaleModeEnum.CanvasItems;
        window.ContentScaleStretch = Window.ContentScaleStretchEnum.Fractional;
        window.ContentScaleSize = new Vector2I(BaseWidth, BaseHeight);
        var aspect = widescreen ? Window.ContentScaleAspectEnum.Expand : Window.ContentScaleAspectEnum.Keep;
        if (window.ContentScaleAspect != aspect)
            window.ContentScaleAspect = aspect;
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
        GD.Print($"WIDESCREEN toggle grew 4:3 window {size.X}x{size.Y} -> {ToggleWindowWidth}x{ToggleWindowHeight}");
    }

    public static void ApplyFromSettings(bool resizeWindow = false) =>
        ApplyDisplayMode(IsWidescreenEnabled, resizeWindow);

    /// <summary>
    /// Turns the scene's root Control into the fixed 800x600 content root at the centered offset.
    /// All child controls / overlays / dialogs stay in the original 800x600 coordinate space, so
    /// their drawing, hit rects, DialogDrag limits and GetLocalMousePosition() are unchanged.
    /// allowOverflow=true (LevelScene, Intro10): in widescreen the root is NOT clipped so the real
    /// wider world art (1400x600 backgrounds, actors in the extra area, full-width fades) shows
    /// through. Menus leave it false: their fixed illustration stays 800x600 and is extended by
    /// WidescreenBackdrop instead.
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
        return $"window={DisplayServer.WindowGetSize()} visible={visible.X:0.##}x{visible.Y:0.##} " +
               $"offset={offset.X:0.##},{offset.Y:0.##} mode={(window.ContentScaleAspect == Window.ContentScaleAspectEnum.Expand ? "expand" : "keep")} " +
               $"widescreen={IsWidescreenEnabled}";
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
