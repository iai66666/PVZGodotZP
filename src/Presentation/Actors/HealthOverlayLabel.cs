using System;
using System.IO;
using Godot;
using PVZGodotZP.Core;
using PVZGodotZP.UI;
using PVZGodotZP.UI.Menus;
using PVZGodotZP.UI.Startup;

namespace PVZGodotZP.Presentation.Actors;

/// <summary>
/// r139: loaded BMFont pair for the health readout, shared by every label of one LevelScene.
/// The plant face/colours mirror PerformanceStatsView exactly for the active locale:
///   CN: cn19 white page tinted CnStatsGreen (0,214,0) with a 1 logical-pixel black outline.
///   EN: DwarvenTodcraft18GreenInset, baked inset shadow stripped with the same green-only
///       pixel filter as the FPS/TPS readout, 1 logical-pixel black outline.
/// The zombie face is the SAME font/size/outline with a pure-red fill: CN tints cn19 red;
/// EN recolours each surviving green glyph pixel's luminance to red so antialiasing and
/// weight stay identical to the green face. No HD texture substitution is involved (fonts
/// are excluded from the HD pack, exactly like PerformanceStatsView).
/// </summary>
public sealed class HealthOverlayStyle
{
    public const int OutlinePixelsLogical = 1;
    public const float LineGapLogical = PerformanceStatsView.LineGapLogical;
    public const float FontScaleLogical = 1f;
    public static readonly Color ZombieRed = new(1f, 0f, 0f, 1f);
    public const string ChineseFontResource = "cn19";
    public const string EnglishFontResource = "DwarvenTodcraft18GreenInset";

    private const float EnGreenMax = 196f / 255f;

    private readonly MenuFont? _plantFont;
    private readonly MenuFont? _zombieFont;
    private readonly Color _plantFill;
    private readonly Color _zombieFill;

    private HealthOverlayStyle(string locale, bool chinese, MenuFont? plantFont, MenuFont? zombieFont,
        Color plantFill, Color zombieFill)
    {
        Locale = locale;
        IsChinese = chinese;
        _plantFont = plantFont;
        _zombieFont = zombieFont;
        _plantFill = plantFill;
        _zombieFill = zombieFill;
    }

    public string Locale { get; }
    public bool IsChinese { get; }
    public string Resource => IsChinese ? ChineseFontResource : EnglishFontResource;
    public bool FontsReady => _plantFont != null && _zombieFont != null;
    public Color PlantFillColor => _plantFill;
    public Color ZombieFillColor => _zombieFill;
    public MenuFont? PlantFont => _plantFont;
    public MenuFont? ZombieFont => _zombieFont;

    public static HealthOverlayStyle Create(MenuAssets assets, string language)
    {
        var locale = StartupLanguage.Normalize(language);
        var chinese = StartupLanguage.IsChinese(locale);
        if (chinese)
        {
            var font = assets.Font(ChineseFontResource);
            if (font == null)
                GD.PushWarning($"HEALTH overlay font missing locale={locale} resource={ChineseFontResource}");
            return new HealthOverlayStyle(locale, true, font, font,
                PerformanceStatsView.CnStatsGreen, ZombieRed);
        }

        MenuFont? plantFont = null;
        MenuFont? zombieFont = null;
        try
        {
            var fnt = Path.Combine(assets.RootPath, "fonts", EnglishFontResource + ".fnt");
            // Exactly the r111 PerformanceStatsView filter: keep only the original green
            // glyph/antialias pixels, strip the baked black inset shadow and neutral highlights.
            plantFont = MenuFont.Load(fnt, assets, c =>
                IsGreenGlyphPixel(c) ? c : new Color(c.R, c.G, c.B, 0f));
            // Same surviving pixels, remapped from the 196/255 green luminance to pure red.
            zombieFont = MenuFont.Load(fnt, assets, c =>
                IsGreenGlyphPixel(c)
                    ? new Color(Mathf.Clamp(c.G / EnGreenMax, 0f, 1f), 0f, 0f, c.A)
                    : new Color(c.R, c.G, c.B, 0f));
        }
        catch (Exception exception)
        {
            GD.PushWarning($"HEALTH overlay EN font load failed: {exception.Message}");
            plantFont = null;
            zombieFont = null;
        }
        if (plantFont == null || zombieFont == null)
            GD.PushWarning($"HEALTH overlay font missing locale={locale} resource={EnglishFontResource}");
        // The filtered page already carries the green/red glyph colours; draw it unmodulated.
        return new HealthOverlayStyle(locale, false, plantFont, zombieFont, Colors.White, Colors.White);
    }

    private static bool IsGreenGlyphPixel(Color c) =>
        c.A > 0f && c.G > c.R + 0.002f && c.G > c.B + 0.002f;

    public MenuFont? Font(bool zombie) => zombie ? _zombieFont : _plantFont;
    public Color FillColor(bool zombie) => zombie ? _zombieFill : _plantFill;
    public bool IsFillOnly(bool zombie) => !IsChinese;
    public string FontName(bool zombie) => Font(zombie)?.Name ?? "missing";
    public float LineHeight(bool zombie) => Font(zombie)?.LineHeight ?? 0f;
    public float LineStep(bool zombie) => LineHeight(zombie) + LineGapLogical;

    /// <summary>Local-space ink width/height of a complete block whose first line ink top is y=0 and centred at x=0.</summary>
    public (float Width, float Height) MeasureBlock(string[] lines, bool zombie)
    {
        var font = Font(zombie);
        if (font == null || lines.Length == 0)
            return (0f, 0f);
        var step = font.LineHeight + LineGapLogical;
        var maxWidth = 0f;
        var bottom = 0f;
        for (var i = 0; i < lines.Length; i++)
        {
            var b = font.InkBounds(lines[i], 1f);
            maxWidth = MathF.Max(maxWidth, b.Right - b.Left);
            bottom = MathF.Max(bottom, i * step + (b.Bottom - b.Top));
        }
        var outline = 2f * OutlinePixelsLogical;
        return (maxWidth + outline, bottom + outline);
    }

    /// <summary>Draw the whole block in the label's local space (origin = first ink top, horizontal centre x=0).</summary>
    public void DrawBlock(CanvasItem canvas, string[] lines, bool zombie)
    {
        var font = Font(zombie);
        if (font == null || lines.Length == 0)
            return;
        var fill = FillColor(zombie);
        var step = font.LineHeight + LineGapLogical;
        for (var i = 0; i < lines.Length; i++)
        {
            var b = font.InkBounds(lines[i], 1f);
            var left = -(b.Right - b.Left) * 0.5f;
            font.DrawWithOutline(canvas, lines[i], new Vector2(left, i * step), FontScaleLogical,
                fill, Colors.Black, OutlinePixelsLogical);
        }
    }
}

/// <summary>
/// r139: one health block. It is a direct child of its own Actor with ZIndex=0 / ZAsRelative=true
/// (same effective Z as the host), always kept as the actor's LAST child (see Actor).
/// Pure presentation: Actor pushes the formatted lines/placement while the host flag is on.
/// </summary>
public sealed partial class HealthOverlayLabel : Node2D
{
    public HealthOverlayStyle? Style { get; private set; }
    public bool IsZombieStyle { get; private set; }
    public string[] Lines { get; private set; } = Array.Empty<string>();
    public string DisplayText => string.Join("\n", Lines);
    public int LineCount => Lines.Length;
    public int OutlinePixelsLogical => HealthOverlayStyle.OutlinePixelsLogical;
    public float FontScaleLogical => HealthOverlayStyle.FontScaleLogical;
    public string Locale => Style?.Locale ?? string.Empty;
    public string FontName => Style?.FontName(IsZombieStyle) ?? "missing";
    public Color FillColor => Style?.FillColor(IsZombieStyle) ?? Colors.Transparent;
    public bool IsFillOnlyFont => Style?.IsFillOnly(IsZombieStyle) ?? false;
    public float LineStepLogical => Style?.LineStep(IsZombieStyle) ?? 0f;

    /// <summary>Ink rectangle in this node's local space, including the 1 px logical outline.</summary>
    public Rect2 LocalInkRect
    {
        get
        {
            if (Style == null || Lines.Length == 0)
                return default;
            var (width, height) = Style.MeasureBlock(Lines, IsZombieStyle);
            var outline = HealthOverlayStyle.OutlinePixelsLogical;
            return new Rect2(-width * 0.5f, -outline, width, height);
        }
    }

    public float BlockHeight => LocalInkRect.Size.Y;

    /// <summary>Board/content-space rectangle requested by the Actor before the per-frame non-overlap pass (r139).</summary>
    public Rect2 DesiredContentRect { get; private set; }

    public void SetDesiredContentRect(Rect2 rect) => DesiredContentRect = rect;

    public void Configure(HealthOverlayStyle style, bool zombie)
    {
        if (ReferenceEquals(Style, style) && IsZombieStyle == zombie)
            return;
        Style = style;
        IsZombieStyle = zombie;
        QueueRedraw();
    }

    public void SetLines(string[] lines)
    {
        Lines = lines;
        QueueRedraw();
    }

    /// <summary>Place the block's OUTER ink top edge (outline included) at outerTop, horizontally centred at centerX.</summary>
    public void PlaceTopCentered(float centerX, float outerTop)
    {
        // Local ink starts one outline pixel above the first glyph ink line (y=0).
        Position = new Vector2(centerX, outerTop + HealthOverlayStyle.OutlinePixelsLogical);
    }

    public override void _Ready()
    {
        TextureFilter = TextureFilterEnum.Linear;
    }

    public override void _Draw()
    {
        if (Style == null || Lines.Length == 0)
            return;
        Style.DrawBlock(this, Lines, IsZombieStyle);
    }
}
