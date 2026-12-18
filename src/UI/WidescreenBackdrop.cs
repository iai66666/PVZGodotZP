using System;
using Godot;
using PVZGodotZP.Presentation.Reanim;

namespace PVZGodotZP.UI;

/// <summary>A root-canvas draw layer owned by WidescreenBackdrop.</summary>
public partial class WidescreenBackdropLayer : Control
{
    public Action<CanvasItem>? Paint;
    public override void _Draw() => Paint?.Invoke(this);
}

/// <summary>
/// r104: menu-only full-window backdrop. Lives directly under the Window (NOT a CanvasLayer) so
/// it follows the root canvas_items stretch transform. It draws ONLY a soft ambient extension
/// of the scene's own original 800x600 artwork behind the unchanged centered content root:
///   under layer (z=-1000): the original art heavily downsampled/upsampled = soft blurred fill
///       covering the whole window (0.82 dim); flat black for boot/error pages.
///   over layer (high z): a short alpha-feathered strip just inside the 800 art's left/right
///       edges that fades the blurred fill into the sharp original, so there is no hard seam.
/// No text, no panel chrome, no extra HUD and no hand-painted art. It only runs for the three
/// static menus (Title / Selector / standalone Options); LevelScene and Intro10 show their
/// real wider world via WidescreenLayout.AttachContentRoot(allowOverflow:true).
/// </summary>
public partial class WidescreenBackdrop : Control
{
    private static WidescreenBackdrop? _instance;

    private WidescreenBackdropLayer? _under;
    private WidescreenBackdropLayer? _over;
    private bool _active;
    private ulong _ownerId;
    private Texture2D? _blurTexture;
    private Texture2D? _sourceRef;
    private string? _sourceKey;
    private bool _black = true;
    private bool _feather;
    private Vector2 _lastVisible;
    private bool _dirty = true;
    private readonly Color _fillTint = new(0.80f, 0.82f, 0.88f, 1f);
    private const float FeatherWidth = 64f;
    private const int FeatherStrips = 96;

    private static WidescreenBackdrop? Ensure()
    {
        if (_instance != null && GodotObject.IsInstanceValid(_instance))
            return _instance;
        var window = WidescreenLayout.MainWindow;
        if (window == null)
            return null;
        _instance = new WidescreenBackdrop
        {
            Name = "WidescreenBackdrop",
            MouseFilter = MouseFilterEnum.Ignore,
            ProcessMode = ProcessModeEnum.Always,
        };
        window.AddChild(_instance);
        return _instance;
    }

    /// <summary>Starts a menu scene's backdrop state (clears the previous scene's blur).</summary>
    public static void Begin(Control owner)
    {
        var backdrop = Ensure();
        if (backdrop == null)
            return;
        backdrop._active = true;
        backdrop._ownerId = owner.GetInstanceId();
        backdrop._blurTexture = null;
        backdrop._sourceRef = null;
        backdrop._sourceKey = null;
        backdrop._black = true;
        backdrop._feather = false;
        backdrop._dirty = true;
        GD.Print($"WIDESCREEN backdrop begin owner={owner.Name}");
    }

    /// <summary>Flat black/empty backdrop (boot logo, error page). No gradient, no art.</summary>
    public static void SetBlack()
    {
        var backdrop = _instance;
        if (backdrop == null || !GodotObject.IsInstanceValid(backdrop))
            return;
        if (!backdrop._black || backdrop._blurTexture != null || backdrop._sourceRef != null || backdrop._feather)
        {
            backdrop._black = true;
            backdrop._blurTexture = null;
            backdrop._sourceRef = null;
            backdrop._sourceKey = null;
            backdrop._feather = false;
            backdrop._dirty = true;
        }
    }

    /// <summary>Soft extension of the scene's own 800x600 texture (title background etc.).</summary>
    public static void SetBlurredExtension(Texture2D? source)
    {
        var backdrop = _instance;
        if (backdrop == null || !GodotObject.IsInstanceValid(backdrop))
            return;
        if (source == null) { backdrop.SetBlackInternal(); return; }
        if (ReferenceEquals(backdrop._sourceRef, source) && backdrop._sourceKey == null &&!backdrop._black)
            return;
        Image? image = null;
        try { image = source.GetImage(); } catch (Exception e) { GD.PushWarning($"WIDESCREEN backdrop GetImage failed: {e.Message}"); }
        backdrop.SetImageInternal(image, null, source);
    }

    /// <summary>Soft extension of a composed 800x600 original-art image (Selector background layers).</summary>
    public static void SetBlurredExtension(Image? source, string cacheKey)
    {
        var backdrop = _instance;
        if (backdrop == null || !GodotObject.IsInstanceValid(backdrop))
            return;
        if (source == null) { backdrop.SetBlackInternal(); return; }
        if (backdrop._sourceKey == cacheKey && backdrop._sourceRef == null && backdrop._blurTexture != null && !backdrop._black)
            return;
        backdrop.SetImageInternal(source, cacheKey, null);
    }

    private void SetBlackInternal()
    {
        _black = true; _blurTexture = null; _sourceRef = null; _sourceKey = null; _feather = false; _dirty = true;
    }

    private void SetImageInternal(Image? image, string? key, Texture2D? sourceRef)
    {
        _sourceRef = sourceRef;
        _sourceKey = key;
        _blurTexture = image == null ? null : Blur(image, 800, 600);
        _black = _blurTexture == null;
        _feather = _blurTexture != null;
        _dirty = true;
    }

    private static Texture2D? Blur(Image source, int width, int height)
    {
        if (source == null || source.IsEmpty())
            return null;
        try
        {
            var img = source.Duplicate() as Image;
            if (img == null)
                return null;
            if (img.IsCompressed()) img.Decompress();
            if (img.GetFormat() != Image.Format.Rgba8) img.Convert(Image.Format.Rgba8);
            var smallW = Math.Max(8, width / 16);
            var smallH = Math.Max(6, height / 16);
            img.Resize(smallW, smallH, Image.Interpolation.Lanczos);
            img.Resize(width, height, Image.Interpolation.Cubic);
            return ImageTexture.CreateFromImage(img);
        }
        catch (Exception exception)
        {
            GD.PushWarning($"WIDESCREEN backdrop blur failed: {exception.Message}");
            return null;
        }
    }

    /// <summary>Soft 800x600 blurred derivative of an original texture (used as an ambient wide fill).</summary>
    public static Texture2D? MakeBlurredCover(Texture2D? source)
    {
        if (source == null)
            return null;
        try { return Blur(source.GetImage(), 800, 600); }
        catch (Exception exception)
        {
            GD.PushWarning($"WIDESCREEN backdrop blurred cover failed: {exception.Message}");
            return null;
        }
    }

    /// <summary>
    /// r104: rebuilds the original 800x600 Selector main-menu ART (not UI) from the same four
    /// reanim background layers the real menu draws: tiny sky scaled 8x, then BG_Left at its
    /// anim_open resting transform (0,-79.8), BG_Center at (80,250), BG_Right at (71,41).
    /// Returns null when any original layer is unavailable (callers then stay black).
    /// </summary>
    public static Image? ComposeSelectorArt(ReanimDefinition selector)
    {
        try
        {
            var sky = LayerImage(selector, "IMAGE_REANIM_SELECTORSCREEN_BG");
            var left = LayerImage(selector, "IMAGE_REANIM_SELECTORSCREEN_BG_LEFT");
            var center = LayerImage(selector, "IMAGE_REANIM_SELECTORSCREEN_BG_CENTER");
            var right = LayerImage(selector, "IMAGE_REANIM_SELECTORSCREEN_BG_RIGHT");
            if (sky == null || left == null || center == null || right == null)
                return null;
            sky.Resize(800, 600, Image.Interpolation.Bilinear);
            // r105: r104 blended Left before Center, which leaves a vertical seam at x~213
            // when these source layers are viewed as a composed image. The real reanim z order
            // (and the wide variant) is Center(21) -> Left(22) -> Right(23); keep that in the
            // still-fallback too. This fallback is only used when no wide selector art exists.
            BlendClipped(sky, center, 80, 250);
            BlendClipped(sky, left, 0, -80);
            BlendClipped(sky, right, 71, 41);
            return sky;
        }
        catch (Exception exception)
        {
            GD.PushWarning($"WIDESCREEN selector art compose failed: {exception.Message}");
            return null;
        }
    }

    private static Image? LayerImage(ReanimDefinition selector, string symbol)
    {
        var texture = selector.GetTexture(symbol)?.Texture;
        if (texture == null)
            return null;
        var image = texture.GetImage();
        if (image == null || image.IsEmpty())
            return null;
        if (image.IsCompressed()) image.Decompress();
        if (image.GetFormat() != Image.Format.Rgba8) image.Convert(Image.Format.Rgba8);
        return image;
    }

    private static void BlendClipped(Image target, Image source, int dstX, int dstY)
    {
        var srcX = Math.Max(0, -dstX);
        var srcY = Math.Max(0, -dstY);
        var x = Math.Max(0, dstX);
        var y = Math.Max(0, dstY);
        var w = Math.Min(source.GetWidth() - srcX, target.GetWidth() - x);
        var h = Math.Min(source.GetHeight() - srcY, target.GetHeight() - y);
        if (w <= 0 || h <= 0)
            return;
        target.BlendRect(source, new Rect2I(srcX, srcY, w, h), new Vector2I(x, y));
    }

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        ProcessMode = ProcessModeEnum.Always;
        _under = new WidescreenBackdropLayer
        {
            Name = "Under", ZIndex = -1000, MouseFilter = MouseFilterEnum.Ignore,
            TextureFilter = TextureFilterEnum.Linear, Paint = DrawUnder,
        };
        AddChild(_under);
        _over = new WidescreenBackdropLayer
        {
            Name = "Feather", ZIndex = 2000, MouseFilter = MouseFilterEnum.Ignore,
            TextureFilter = TextureFilterEnum.Linear, Paint = DrawFeather,
        };
        AddChild(_over);
        var viewport = GetViewport();
        if (viewport != null)
            viewport.SizeChanged += QueueBoth;
        QueueBoth();
    }

    public override void _ExitTree()
    {
        var viewport = GetViewport();
        if (viewport != null && GodotObject.IsInstanceValid(viewport))
            viewport.SizeChanged -= QueueBoth;
        if (_instance == this)
            _instance = null;
    }

    private void QueueBoth()
    {
        _under?.QueueRedraw();
        _over?.QueueRedraw();
    }

    public override void _Process(double delta)
    {
        if (!_active)
            return;
        if (_ownerId == 0 || !GodotObject.IsInstanceValid(GodotObject.InstanceFromId(_ownerId)))
        {
            _active = false;
            _blurTexture = null;
            _sourceRef = null;
            _sourceKey = null;
            _black = true;
            _feather = false;
            _dirty = true;
        }
        var visible = GetViewport().GetVisibleRect().Size;
        if (visible != _lastVisible)
        {
            _lastVisible = visible;
            _dirty = true;
        }
        if (!_dirty)
            return;
        _dirty = false;
        _under?.QueueRedraw();
        _over?.QueueRedraw();
    }

    private void DrawUnder(CanvasItem canvas)
    {
        if (!_active)
            return;
        var visible = GetViewport().GetVisibleRect().Size;
        var offset = WidescreenLayout.ContentOffset(visible);
        if (offset.X <= 0.5f)
            return;
        canvas.DrawRect(new Rect2(0f, 0f, visible.X, visible.Y), _black ? Colors.Black : new Color(0.04f, 0.05f, 0.06f));
        if (_blurTexture != null)
            canvas.DrawTextureRect(_blurTexture, new Rect2(0f, 0f, visible.X, visible.Y), false, _fillTint);
    }

    private void DrawFeather(CanvasItem canvas)
    {
        if (!_active || _blurTexture == null || !_feather)
            return;
        var visible = GetViewport().GetVisibleRect().Size;
        var offset = WidescreenLayout.ContentOffset(visible);
        if (offset.X <= 0.5f)
            return;
        var feather = Mathf.Min(FeatherWidth, offset.X * 0.75f);
        if (feather < 2f)
            return;
        var texW = (float)_blurTexture.GetWidth();
        var texH = (float)_blurTexture.GetHeight();
        var step = feather / FeatherStrips;
        // 96 narrow strips give a smooth alpha ramp (<1 logical px each); adjacent strips abut
        // exactly (no overlap, which would double-blend seams into visible vertical bars).
        for (var i = 0; i < FeatherStrips; i++)
        {
            var t = (i + 0.5f) / FeatherStrips;
            var alpha = 1f - t;
            // left edge: alpha 1 at the seam (offset.X) fading to 0 inside the art
            var dx0 = offset.X + i * step;
            var leftColor = new Color(_fillTint.R, _fillTint.G, _fillTint.B, alpha);
            canvas.DrawTextureRectRegion(_blurTexture, new Rect2(dx0, 0f, step, visible.Y),
                new Rect2(texW * dx0 / visible.X, 0f, texW * step / visible.X, texH), leftColor);
            // right edge: alpha 0 inside the art rising to 1 at the seam (visible.X - offset.X)
            var rx0 = visible.X - offset.X - feather + i * step;
            var rightColor = new Color(_fillTint.R, _fillTint.G, _fillTint.B, t);
            canvas.DrawTextureRectRegion(_blurTexture, new Rect2(rx0, 0f, step, visible.Y),
                new Rect2(texW * rx0 / visible.X, 0f, texW * step / visible.X, texH), rightColor);
        }
    }
}
