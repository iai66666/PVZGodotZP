using System;
using System.IO;
using Godot;
using PVZGodotZP.Core;
using PVZGodotZP.UI.Menus;
using PVZGodotZP.UI.Startup;

namespace PVZGodotZP.UI;

/// <summary>
/// r111: screen-space draw surface for the persistent FPS/TPS readout. Its parent is a
/// CanvasLayer, which in Godot 4.8 is not affected by the root canvas_items stretch, so all
/// coordinates here are real window pixels. The text is a 1:1 native bitmap face scaled by
/// the same factor as the UI (physical window height / logical visible height) and anchored
/// to the real bottom-left corner of the window, independent of the 800x600 content offset.
/// CN uses cn19 (More Settings button font, green 0,214,0). EN uses the original
/// DwarvenTodcraft18GreenInset glyphs (same face/size/primary green 0,196,0 as the button),
/// with the atlas's baked black Inset shadow stripped from the in-memory page and replaced by
/// a one-pixel black outline around the glyphs.
/// </summary>
public partial class PerformanceStatsView : Control
{
    public const float StatsMarginLogical = 8f;
    public const float LineGapLogical = 2f;
    public const int OutlinePixelsLogical = 1;
    public static readonly Color CnStatsGreen = new(0f, 214f / 255f, 0f, 1f);
    public static readonly Color EnStatsGreen = new(0f, 196f / 255f, 0f, 1f);

    public int Fps { get; private set; }
    public int Tps { get; private set; }
    public string TpsSource { get; private set; } = "physics";
    public string FpsLine => $"FPS:{Fps}";
    public string TpsLine => $"TPS:{Tps}";
    public string FontName => _font?.Name ?? "missing";
    public string Locale { get; private set; } = StartupLanguage.English;
    public bool IsChinese { get; private set; }
    public bool FillOnlyFont { get; private set; }
    public Color FillColor { get; private set; } = CnStatsGreen;
    public Vector2 PhysicalSize { get; private set; }
    public Vector2 LogicalSize { get; private set; } = new(800f, 600f);
    public float LayoutScale { get; private set; } = 1f;

    private MenuAssets? _assets;
    private MenuFont? _font;
    private string _fontResource = string.Empty;

    public void Configure(MenuAssets assets)
    {
        _assets = assets;
        MouseFilter = MouseFilterEnum.Ignore;
        FocusMode = FocusModeEnum.None;
        ProcessMode = ProcessModeEnum.Always;
        TextureFilter = TextureFilterEnum.Linear;
        ClipContents = false;
        SetAnchorsPreset(LayoutPreset.TopLeft);
    }

    /// <summary>Choose the same faces as the Options/More Settings stone button for the active UI locale.</summary>
    public void SetLocale(string language)
    {
        var normalized = StartupLanguage.Normalize(language);
        var chinese = StartupLanguage.IsChinese(normalized);
        var resource = chinese ? "cn19" : "DwarvenTodcraft18GreenInset";
        if (string.Equals(resource, _fontResource, StringComparison.Ordinal) && _font != null &&
            string.Equals(normalized, Locale, StringComparison.Ordinal))
            return;
        Locale = normalized;
        IsChinese = chinese;
        _fontResource = resource;
        _font = null;
        FillOnlyFont = false;
        if (_assets != null)
        {
            if (chinese)
            {
                _font = _assets.Font("cn19");
                FillColor = CnStatsGreen;
            }
            else
            {
                var fnt = Path.Combine(_assets.RootPath, "fonts", "DwarvenTodcraft18GreenInset.fnt");
                try
                {
                    // Keep only the original green glyph/antialias pixels: drop the baked
                    // black shadow and neutral highlight pixels, then draw our own outline.
                    _font = MenuFont.Load(fnt, _assets, c =>
                        c.A > 0f && c.G > c.R + 0.002f && c.G > c.B + 0.002f
                            ? c
                            : new Color(c.R, c.G, c.B, 0f));
                    FillOnlyFont = true;
                    FillColor = Colors.White;
                }
                catch (Exception exception)
                {
                    GD.PushWarning($"PERF stats EN font load failed: {exception.Message}");
                    _font = null;
                }
            }
        }
        if (_font == null)
            GD.PushWarning($"PERF stats font missing locale={normalized} resource={resource}");
        QueueRedraw();
    }

    public void SetLayout(Vector2 physicalSize, Vector2 logicalVisibleSize)
    {
        if (physicalSize.X <= 0f || physicalSize.Y <= 0f || logicalVisibleSize.X <= 0f || logicalVisibleSize.Y <= 0f)
            return;
        var scale = MathF.Min(physicalSize.X / logicalVisibleSize.X, physicalSize.Y / logicalVisibleSize.Y);
        if (scale <= 0f || !float.IsFinite(scale))
            scale = 1f;
        if (PhysicalSize == physicalSize && LogicalSize == logicalVisibleSize && MathF.Abs(LayoutScale - scale) < 0.0001f)
            return;
        PhysicalSize = physicalSize;
        LogicalSize = logicalVisibleSize;
        LayoutScale = scale;
        Position = Vector2.Zero;
        Size = physicalSize;
        QueueRedraw();
    }

    public void SetStats(int fps, int tps, string tpsSource)
    {
        fps = Math.Max(0, fps);
        tps = Math.Max(0, tps);
        if (Fps == fps && Tps == tps && string.Equals(TpsSource, tpsSource, StringComparison.Ordinal))
            return;
        Fps = fps;
        Tps = tps;
        TpsSource = tpsSource;
        QueueRedraw();
    }

    private float BlockHeightLogical => _font == null ? 0f : _font.LineHeight * 2f + LineGapLogical;

    /// <summary>v1.0.0: height of the two-line readout block in logical pixels (0 when no font).</summary>
    public float StatsBlockHeightLogical => BlockHeightLogical;

    /// <summary>
    /// v1.0.0: physical top edge of the FPS/TPS block including its 1px outline. The mobile
    /// speed button is anchored above this line: bottom = StatsTopPhysical - StatsMarginLogical * scale.
    /// </summary>
    public float StatsTopPhysical
    {
        get
        {
            if (PhysicalSize.Y <= 0f)
                return 0f;
            var s = LayoutScale;
            return PhysicalSize.Y - StatsMarginLogical * s - BlockHeightLogical * s - OutlinePixelsLogical * s;
        }
    }

    /// <summary>Physical-pixel ink rect of the two text lines, including the 1px logical outline.</summary>
    public Rect2 InkRectPhysical
    {
        get
        {
            if (_font == null || PhysicalSize.X <= 0f || PhysicalSize.Y <= 0f)
                return default;
            var s = LayoutScale;
            var margin = StatsMarginLogical * s;
            var blockHeight = BlockHeightLogical * s;
            var left = margin;
            var top = PhysicalSize.Y - margin - blockHeight;
            var right = margin;
            foreach (var text in new[] { FpsLine, TpsLine })
            {
                var bounds = _font.InkBounds(text, s);
                right = MathF.Max(right, left + (bounds.Right - bounds.Left));
            }
            var outline = OutlinePixelsLogical * s;
            return new Rect2(left - outline, top - outline, right - left + outline * 2f, blockHeight + outline * 2f);
        }
    }

    public override void _Draw()
    {
        if (_font == null || PhysicalSize.X <= 0f || PhysicalSize.Y <= 0f)
            return;
        var s = LayoutScale;
        var margin = StatsMarginLogical * s;
        var step = (_font.LineHeight + LineGapLogical) * s;
        var top = PhysicalSize.Y - margin - BlockHeightLogical * s;
        // Outline first in every neighbouring pixel, then the original green fill on top.
        // No shadow pass / shadow offset: this replaces the button caption's inset shadow.
        _font.DrawWithOutline(this, FpsLine, new Vector2(margin, top), s, FillColor, Colors.Black, OutlinePixelsLogical);
        _font.DrawWithOutline(this, TpsLine, new Vector2(margin, top + step), s, FillColor, Colors.Black, OutlinePixelsLogical);
    }
}
