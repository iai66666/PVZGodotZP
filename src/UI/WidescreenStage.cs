using System;
using Godot;

namespace PVZGodotZP.UI;

/// <summary>Geometry handed to the level's side-panel painter (logical root-canvas units).</summary>
public readonly struct WidescreenHudLayout
{
    public WidescreenHudLayout(Vector2 visible, Vector2 offset, Rect2 leftPanel, Rect2 rightPanel)
    {
        Visible = visible;
        Offset = offset;
        LeftPanel = leftPanel;
        RightPanel = rightPanel;
    }

    public Vector2 Visible { get; }
    public Vector2 Offset { get; }
    public Rect2 LeftPanel { get; }
    public Rect2 RightPanel { get; }
    public float PanelWidth => LeftPanel.Size.X;
}

/// <summary>A root-canvas draw layer owned by WidescreenStage.</summary>
public partial class WidescreenStageLayer : Control
{
    public Action<CanvasItem>? Paint;
    public override void _Draw() => Paint?.Invoke(this);
}

/// <summary>
/// r102: persistent root-canvas widescreen stage. Lives directly under the Window (NOT a
/// CanvasLayer) so it follows the root canvas_items stretch transform and uses the same
/// logical coordinates as the centered 800x600 content root.
///
/// Three layers:
///   Backdrop (z=-1000): fills ONLY the side bands (never covers the content root) with the
///       scene's backdrop texture continued from its real source pixels + edge smears, or a
///       solid gradient when no texture exists.
///   Hud (z=15000): left/right framed panels at x=8 and visible.X-8-panelW; the active scene
///       may register a painter for live, localized content. 4:3 (offset &lt;= 0) hides them.
///   Overlay (z=-500, above the backdrop and BELOW the opaque content root): mirrors the
///       full-screen fades/flashes onto the side bands only. Drawing it above the content would
///       double-fade the center (the content already draws its own fade, e.g. AwardScreenFade).
///       StartupTransition's CanvasLayer fade is resized separately to cover the physical window.
/// Every layer ignores the mouse; side bands never steal clicks or hover from the game.
/// </summary>
public partial class WidescreenStage : Control
{
    public const int MaskAwardFade = 0;
    public const int MaskAwardScreenFade = 1;
    public const int MaskCutsceneDark = 2;
    public const int MaskIntroFlash = 3;
    public const int MaskIntroFade = 4;
    private const int MaskCount = 5;

    private static WidescreenStage? _instance;

    private WidescreenStageLayer? _backdropLayer;
    private WidescreenStageLayer? _hudLayer;
    private WidescreenStageLayer? _overlayLayer;

    private bool _active;
    private ulong _ownerId;
    private Texture2D? _backdropTexture;
    private bool _hasBackdropTexture;
    private float _texOriginX;
    private float _texOriginY;
    private Color _solidTop = Colors.Black;
    private Color _solidBottom = Colors.Black;
    private readonly Color[] _masks = new Color[MaskCount];
    private Color _bandMask = Colors.Transparent;
    private float _bandCenterY = 300f;
    private float _bandHeight = 150f;
    private Action<CanvasItem, WidescreenHudLayout>? _hudPainter;
    private ulong _hudPainterOwnerId;
    private bool _hudVisible = true;
    private bool _backdropDirty = true;
    private bool _hudDirty = true;
    private bool _overlayDirty = true;
    private Vector2 _lastVisible = Vector2.Zero;

    public static bool Active => _instance != null && GodotObject.IsInstanceValid(_instance) && _instance._active;

    private static WidescreenStage? Ensure()
    {
        if (_instance != null && GodotObject.IsInstanceValid(_instance))
            return _instance;
        var window = WidescreenLayout.MainWindow;
        if (window == null)
            return null;
        _instance = new WidescreenStage
        {
            Name = "WidescreenStage",
            MouseFilter = MouseFilterEnum.Ignore,
            ProcessMode = ProcessModeEnum.Always,
        };
        window.AddChild(_instance);
        return _instance;
    }

    /// <summary>Starts a scene's stage: registers its owner and clears all previous theme state.</summary>
    public static void Begin(Control owner)
    {
        var stage = Ensure();
        stage?.BeginInternal(owner);
    }

    /// <summary>Marks a side backdrop texture. It is drawn 1:1 in content-local coordinates
    /// starting at (originX, originY); pixels outside the texture are filled with edge smears.
    /// Pass null to fall back to the solid gradient.</summary>
    public static void SetBackdropTexture(Texture2D? texture, float originX = 0f, float originY = 0f)
    {
        if (_instance == null || !GodotObject.IsInstanceValid(_instance))
            return;
        _instance.SetBackdropTextureInternal(texture, originX, originY);
    }

    public static void SetBackdropSolid(Color top, Color bottom)
    {
        if (_instance == null || !GodotObject.IsInstanceValid(_instance))
            return;
        if (_instance._solidTop != top || _instance._solidBottom != bottom)
        {
            _instance._solidTop = top;
            _instance._solidBottom = bottom;
            _instance._backdropDirty = true;
        }
    }

    public static void SetMask(int slot, Color color)
    {
        if (_instance == null || !GodotObject.IsInstanceValid(_instance))
            return;
        if (slot < 0 || slot >= MaskCount)
            return;
        if (_instance._masks[slot] != color)
        {
            _instance._masks[slot] = color;
            _instance._overlayDirty = true;
        }
    }

    /// <summary>A full-visible horizontal band (the intro's logo-darken strip around y=300).</summary>
    public static void SetBandMask(Color color, float centerY, float height)
    {
        if (_instance == null || !GodotObject.IsInstanceValid(_instance))
            return;
        var stage = _instance;
        if (stage._bandMask != color || stage._bandCenterY != centerY || stage._bandHeight != height)
        {
            stage._bandMask = color;
            stage._bandCenterY = centerY;
            stage._bandHeight = height;
            stage._overlayDirty = true;
        }
    }

    public static void SetHudPainter(Control owner, Action<CanvasItem, WidescreenHudLayout>? painter)
    {
        if (_instance == null || !GodotObject.IsInstanceValid(_instance))
            return;
        _instance._hudPainter = painter;
        _instance._hudPainterOwnerId = painter == null ? 0 : owner.GetInstanceId();
        _instance._hudDirty = true;
    }

    public static void SetHudVisible(bool visible)
    {
        if (_instance == null || !GodotObject.IsInstanceValid(_instance))
            return;
        if (_instance._hudVisible != visible)
        {
            _instance._hudVisible = visible;
            _instance._hudDirty = true;
        }
    }

    private void BeginInternal(Control owner)
    {
        _active = true;
        _ownerId = owner.GetInstanceId();
        _backdropTexture = null;
        _hasBackdropTexture = false;
        _texOriginX = 0f;
        _texOriginY = 0f;
        _solidTop = Colors.Black;
        _solidBottom = Colors.Black;
        Array.Clear(_masks, 0, _masks.Length);
        _bandMask = Colors.Transparent;
        _bandCenterY = 300f;
        _bandHeight = 150f;
        _hudPainter = null;
        _hudPainterOwnerId = 0;
        _hudVisible = true;
        _backdropDirty = true;
        _hudDirty = true;
        _overlayDirty = true;
        _lastVisible = Vector2.Zero;
        GD.Print($"WIDESCREEN stage begin owner={owner.Name}");
    }

    private void ResetAll()
    {
        _active = false;
        _ownerId = 0;
        _backdropTexture = null;
        _hasBackdropTexture = false;
        _solidTop = Colors.Black;
        _solidBottom = Colors.Black;
        Array.Clear(_masks, 0, _masks.Length);
        _bandMask = Colors.Transparent;
        _hudPainter = null;
        _hudPainterOwnerId = 0;
        _hudVisible = true;
        _backdropDirty = true;
        _hudDirty = true;
        _overlayDirty = true;
    }

    private void SetBackdropTextureInternal(Texture2D? texture, float originX, float originY)
    {
        if (texture == null)
        {
            if (_hasBackdropTexture)
            {
                _hasBackdropTexture = false;
                _backdropDirty = true;
            }
            return;
        }
        if (!_hasBackdropTexture || !ReferenceEquals(_backdropTexture, texture) ||
            _texOriginX != originX || _texOriginY != originY)
        {
            _backdropTexture = texture;
            _hasBackdropTexture = true;
            _texOriginX = originX;
            _texOriginY = originY;
            _backdropDirty = true;
        }
    }

    private static bool IsAlive(ulong instanceId)
    {
        if (instanceId == 0)
            return false;
        var instance = GodotObject.InstanceFromId(instanceId);
        return instance != null && GodotObject.IsInstanceValid(instance);
    }

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        ProcessMode = ProcessModeEnum.Always;
        _backdropLayer = new WidescreenStageLayer
        {
            Name = "Backdrop", ZIndex = -1000, MouseFilter = MouseFilterEnum.Ignore,
            TextureFilter = TextureFilterEnum.Linear, Paint = DrawBackdrop,
        };
        AddChild(_backdropLayer);
        _hudLayer = new WidescreenStageLayer
        {
            Name = "SideHud", ZIndex = 3600, MouseFilter = MouseFilterEnum.Ignore,
            TextureFilter = TextureFilterEnum.Linear, Paint = DrawHud,
        };
        AddChild(_hudLayer);
        _overlayLayer = new WidescreenStageLayer
        {
            Name = "Overlay", ZIndex = -500, MouseFilter = MouseFilterEnum.Ignore,
            TextureFilter = TextureFilterEnum.Linear, Paint = DrawOverlay,
        };
        AddChild(_overlayLayer);
        var viewport = GetViewport();
        if (viewport != null)
            viewport.SizeChanged += OnViewportSizeChanged;
        Layout();
    }

    public override void _ExitTree()
    {
        var viewport = GetViewport();
        if (viewport != null && GodotObject.IsInstanceValid(viewport))
            viewport.SizeChanged -= OnViewportSizeChanged;
        if (_instance == this)
            _instance = null;
    }

    private void OnViewportSizeChanged() => Layout();

    private void Layout()
    {
        if (!IsInsideTree())
            return;
        var visible = GetViewport().GetVisibleRect().Size;
        if (Size != visible)
        {
            Position = Vector2.Zero;
            Size = visible;
            _backdropDirty = true;
            _hudDirty = true;
            _overlayDirty = true;
        }
    }

    public override void _Process(double delta)
    {
        if (!_active)
            return;
        if (!IsAlive(_ownerId))
        {
            ResetAll();
            return;
        }
        var visible = GetViewport().GetVisibleRect().Size;
        if (visible != _lastVisible || Size != visible)
        {
            _lastVisible = visible;
            Layout();
            _backdropDirty = true;
            _hudDirty = true;
            _overlayDirty = true;
        }
        if (_backdropDirty && _backdropLayer != null)
        {
            _backdropLayer.QueueRedraw();
            _backdropDirty = false;
        }
        if (_overlayDirty && _overlayLayer != null)
        {
            _overlayLayer.QueueRedraw();
            _overlayDirty = false;
        }
        // The HUD shows live values (sun/coins/wave); repaint it every frame while a painter
        // is registered. Outside the wide layout DrawHud returns immediately.
        if (_hudLayer != null && (_hudDirty || (_hudPainter != null && _hudVisible)))
        {
            _hudLayer.QueueRedraw();
            _hudDirty = false;
        }
    }

    // ------------------------------------------------------------------ backdrop layer

    private void DrawBackdrop(CanvasItem canvas)
    {
        if (!_active)
            return;
        var visible = GetViewport().GetVisibleRect().Size;
        var offset = WidescreenLayout.ContentOffset(visible);
        var leftEnd = offset.X;
        var rightStart = offset.X + WidescreenLayout.ContentWidth;
        if (leftEnd < 0.5f || visible.X - rightStart < 0.5f)
            return;

        DrawVerticalGradient(canvas, new Rect2(0f, 0f, leftEnd, visible.Y), _solidTop, _solidBottom);
        DrawVerticalGradient(canvas, new Rect2(rightStart, 0f, visible.X - rightStart, visible.Y), _solidTop, _solidBottom);

        if (_hasBackdropTexture && _backdropTexture != null)
        {
            var texture = _backdropTexture;
            if (texture.GetWidth() > 0 && texture.GetHeight() > 0)
            {
                DrawTexturedBand(canvas, texture, 0f, leftEnd, visible, offset);
                DrawTexturedBand(canvas, texture, rightStart, visible.X, visible, offset);
            }
        }

        // Full black intro phases (presents/logo/hold) stay pure black edge to edge: no seam.
        if (_hasBackdropTexture || _solidTop != Colors.Black || _solidBottom != Colors.Black)
        {
            // Soft darkening + a thin gold seam just OUTSIDE the content edge so the 800x600
            // rectangle reads as a framed center stage; the content area itself is never touched.
            var shade = new Color(0f, 0f, 0f, 0.12f);
            canvas.DrawRect(new Rect2(0f, 0f, leftEnd, visible.Y), shade);
            canvas.DrawRect(new Rect2(rightStart, 0f, visible.X - rightStart, visible.Y), shade);
            var seam = new Color(0.95f, 0.86f, 0.5f, 0.42f);
            canvas.DrawRect(new Rect2(leftEnd - 2f, 0f, 2f, visible.Y), seam);
            canvas.DrawRect(new Rect2(rightStart, 0f, 2f, visible.Y), seam);
        }
    }

    private static void DrawVerticalGradient(CanvasItem canvas, Rect2 rect, Color top, Color bottom)
    {
        if (rect.Size.X <= 0f || rect.Size.Y <= 0f)
            return;
        var points = new[]
        {
            new Vector2(rect.Position.X, rect.Position.Y),
            new Vector2(rect.End.X, rect.Position.Y),
            new Vector2(rect.End.X, rect.End.Y),
            new Vector2(rect.Position.X, rect.End.Y),
        };
        var colors = new[] { top, top, bottom, bottom };
        canvas.DrawPolygon(points, colors);
    }

    /// <summary>
    /// Draws the slice of a backdrop texture that belongs to the side band x0..x1, clipped
    /// exactly to that band. Texture pixel (0,0) maps to content-local (originX, originY):
    /// stage position = offset + origin. Pixels of the band with no source pixel use the
    /// nearest edge column stretched horizontally (edge smear) so no band is ever left empty.
    /// </summary>
    private void DrawTexturedBand(CanvasItem canvas, Texture2D texture, float x0, float x1,
        Vector2 visible, Vector2 offset)
    {
        var tw = texture.GetWidth();
        var th = texture.GetHeight();
        if (tw <= 0 || th <= 0 || x1 - x0 <= 0.01f)
            return;
        var texLeft = offset.X + _texOriginX;
        var texTop = offset.Y + _texOriginY;
        var yStart = Mathf.Max(0f, texTop);
        var yEnd = Mathf.Min(visible.Y, texTop + th);
        if (yEnd - yStart <= 0.01f)
            return;
        var srcY = yStart - texTop;
        var destH = yEnd - yStart;

        var inStart = Mathf.Max(x0, texLeft);
        var inEnd = Mathf.Min(x1, texLeft + tw);
        if (inEnd > inStart + 0.01f)
        {
            canvas.DrawTextureRectRegion(texture,
                new Rect2(inStart, yStart, inEnd - inStart, destH),
                new Rect2(inStart - texLeft, srcY, inEnd - inStart, destH), Colors.White);
        }

        var leftSmearEnd = Mathf.Min(x1, texLeft);
        if (leftSmearEnd > x0 + 0.01f)
        {
            canvas.DrawTextureRectRegion(texture,
                new Rect2(x0, yStart, leftSmearEnd - x0, destH),
                new Rect2(0f, srcY, 1f, destH), Colors.White);
        }

        var rightSmearStart = Mathf.Max(x0, texLeft + tw);
        if (x1 > rightSmearStart + 0.01f)
        {
            canvas.DrawTextureRectRegion(texture,
                new Rect2(rightSmearStart, yStart, x1 - rightSmearStart, destH),
                new Rect2(Mathf.Max(0, tw - 1), srcY, 1f, destH), Colors.White);
        }
    }

    // ------------------------------------------------------------------ side HUD layer

    private void DrawHud(CanvasItem canvas)
    {
        if (!_active || !_hudVisible)
            return;
        // Only scenes that register a live painter (LevelScene) own side HUD panels; menus
        // and cutscenes use the clean backdrop-only frame.
        if (_hudPainter == null || !IsAlive(_hudPainterOwnerId))
            return;
        var visible = GetViewport().GetVisibleRect().Size;
        var offset = WidescreenLayout.ContentOffset(visible);
        var panelWidth = offset.X - 16f;
        if (panelWidth < 44f)
            return;
        var left = new Rect2(8f, 8f, panelWidth, visible.Y - 16f);
        var right = new Rect2(visible.X - 8f - panelWidth, 8f, panelWidth, visible.Y - 16f);
        DrawPanelChrome(canvas, left);
        DrawPanelChrome(canvas, right);
        if (_hudPainter != null && IsAlive(_hudPainterOwnerId))
            _hudPainter(canvas, new WidescreenHudLayout(visible, offset, left, right));
    }

    private static void DrawPanelChrome(CanvasItem canvas, Rect2 rect)
    {
        canvas.DrawRect(new Rect2(rect.Position + new Vector2(3f, 3f), rect.Size), new Color(0f, 0f, 0f, 0.28f));
        canvas.DrawRect(rect, new Color(0.030f, 0.060f, 0.055f, 0.88f));
        canvas.DrawRect(rect, new Color(0.86f, 0.78f, 0.44f, 0.55f), false, 1.5f);
        var accent = new Color(1f, 0.90f, 0.50f, 0.72f);
        canvas.DrawRect(new Rect2(rect.Position.X + 7f, rect.Position.Y + 6f, rect.Size.X - 14f, 2f), accent);
        canvas.DrawRect(new Rect2(rect.Position.X + 7f, rect.End.Y - 8f, rect.Size.X - 14f, 2f), accent);
        var inner = new Color(1f, 1f, 1f, 0.05f);
        canvas.DrawRect(new Rect2(rect.Position.X + 2f, rect.Position.Y + 2f, rect.Size.X - 4f, rect.Size.Y - 4f), inner, false, 1f);
    }

    // ------------------------------------------------------------------ overlay layer

    private void DrawOverlay(CanvasItem canvas)
    {
        if (!_active)
            return;
        var visible = GetViewport().GetVisibleRect().Size;
        var offset = WidescreenLayout.ContentOffset(visible);
        if (offset.X < 0.5f)
            return;
        var full = new Rect2(0f, 0f, visible.X, visible.Y);
        for (var i = 0; i < 3; i++)
        {
            var mask = _masks[i];
            if (mask.A > 0.001f)
                canvas.DrawRect(full, mask);
        }
        if (_bandMask.A > 0.001f && _bandHeight > 0.01f)
        {
            var center = offset.Y + _bandCenterY;
            canvas.DrawRect(new Rect2(0f, center - _bandHeight * 0.5f, visible.X, _bandHeight), _bandMask);
        }
        for (var i = 3; i < MaskCount; i++)
        {
            var mask = _masks[i];
            if (mask.A > 0.001f)
                canvas.DrawRect(full, mask);
        }
    }
}
