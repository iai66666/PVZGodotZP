using System;
using Godot;
using PVZGodotZP.UI.Menus;
using PVZGodotZP.UI.Startup;

namespace PVZGodotZP.UI;

/// <summary>
/// r102: 16:9 widescreen display mode. The 800x600 logical content is never stretched or
/// re-laid-out: it stays an 800x600 clipped root centered in the logical visible rect.
///   OFF (MenuSettings.Widescreen16x9 == false): ContentScaleAspect=Keep  -> 800x600 centered
///        with black pillar/letterbox bars in any window shape (fractional scaling).
///   ON : ContentScaleAspect=Expand -> at 1280x720 the logical viewport is 1066x600, the
///        visible rect is >=800x600 and the content root sits at ((visible-800)/2,0).
/// The extra side bands are painted by WidescreenStage in the root canvas (NOT a CanvasLayer,
/// because CanvasLayers do not follow the root canvas_items stretch transform in Godot 4.8).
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
    /// Turns the scene's root Control into the fixed 800x600 content root: top-left anchors,
    /// explicit position offset and clip to the centered 800x600 rectangle. A tiny binder node
    /// re-centers it whenever the logical viewport changes (window resize or aspect toggle).
    /// All child controls / overlays / dialogs stay in the original 800x600 coordinate space,
    /// so their drawing, hit rects, DialogDrag limits and GetLocalMousePosition() are unchanged.
    /// </summary>
    public static void AttachContentRoot(Control root)
    {
        root.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.TopLeft);
        root.Size = new Vector2(ContentWidth, ContentHeight);
        root.Position = ContentOffset(VisibleSize(root));
        root.ClipContents = true;
        if (root.GetNodeOrNull<WidescreenRootBinder>("WidescreenRootBinder") == null)
            root.AddChild(new WidescreenRootBinder { Name = "WidescreenRootBinder" });
        GD.Print($"WIDESCREEN attach root={root.Name} position={root.Position} size={root.Size} " +
                 $"visible={VisibleSize(root)} clip={root.ClipContents}");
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
        _root.Position = WidescreenLayout.ContentOffset(visible);
        _root.Size = new Vector2(WidescreenLayout.ContentWidth, WidescreenLayout.ContentHeight);
    }
}
