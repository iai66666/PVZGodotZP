using System;
using System.IO;
using Godot;
using PVZGodotZP.Core;
using PVZGodotZP.UI;
using PVZGodotZP.UI.Menus;
using PVZGodotZP.UI.Startup;

namespace PVZGodotZP.Presentation.Actors;

/// <summary>
/// r139/r141: loaded BMFont pair for the health readout, shared by every label of one LevelScene.
/// Faces/colours follow PerformanceStatsView exactly for the active locale, but r141 draws the
/// glyphs one size smaller at HealthOverlayRules.HealthTextScale (0.8) with the same 1 logical
/// pixel black outline (outline offsets are absolute logical pixels, not scaled glyph units):
///   CN: cn19 white page tinted CnStatsGreen (0,214,0) / zombie pure red (1,0,0).
///   EN: DwarvenTodcraft18GreenInset, baked inset shadow stripped with the same green-only
///       pixel filter as the FPS/TPS readout; plant keeps the original green pixels, zombie maps
///       their green luminance to red. Outline always black, 1 logical px.
/// The FPS/TPS readout itself is untouched. Fonts are excluded from the HD pack.
/// </summary>
public sealed class HealthOverlayStyle
{
    public const int OutlinePixelsLogical = HealthOverlayRules.OutlinePixelsLogical;
    public const float LineGapLogical = HealthOverlayRules.LineGapLogical;
    public const float FontScaleLogical = HealthOverlayRules.HealthTextScale;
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
    /// <summary>Logical distance between consecutive line ink tops: (font.LineHeight + gap) * 0.8.</summary>
    public float LineStep(bool zombie) => (LineHeight(zombie) + LineGapLogical) * FontScaleLogical;

    /// <summary>Local-space ink width/height of the scaled 0.8 block incl. the unscaled 1 px outline; first ink top y=0, centred x=0.</summary>
    public (float Width, float Height) MeasureBlock(string[] lines, bool zombie)
    {
        var font = Font(zombie);
        if (font == null || lines.Length == 0)
            return (0f, 0f);
        var step = LineStep(zombie);
        var maxWidth = 0f;
        var bottom = 0f;
        for (var i = 0; i < lines.Length; i++)
        {
            var b = font.InkBounds(lines[i], FontScaleLogical);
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
        var step = LineStep(zombie);
        for (var i = 0; i < lines.Length; i++)
        {
            var b = font.InkBounds(lines[i], FontScaleLogical);
            var inkTopLeft = new Vector2(-(b.Right - b.Left) * 0.5f, i * step);
            DrawScaledWithUnscaledOutline(canvas, font, lines[i], inkTopLeft, fill);
        }
    }

    /// <summary>
    /// r141: glyphs at 0.8 scale, but the black outline is stamped at literal +/-1 logical-pixel
    /// offsets in canvas space (8 neighbours), so it stays the same 1 px stroke as r139/stats.
    /// (MenuFont.DrawWithOutline would scale the offsets by 0.8 along with the glyphs.)
    /// </summary>
    private static void DrawScaledWithUnscaledOutline(CanvasItem canvas, MenuFont font, string text,
        Vector2 inkTopLeft, Color fill)
    {
        for (var dx = -OutlinePixelsLogical; dx <= OutlinePixelsLogical; dx++)
        {
            for (var dy = -OutlinePixelsLogical; dy <= OutlinePixelsLogical; dy++)
            {
                if (dx == 0 && dy == 0) continue;
                font.Draw(canvas, text, inkTopLeft + new Vector2(dx, dy), FontScaleLogical, Colors.Black);
            }
        }
        font.Draw(canvas, text, inkTopLeft, FontScaleLogical, fill);
    }
}

/// <summary>
/// r141: one health block, a child of its row's HealthOverlayPlantLayer_{row} or
/// HealthOverlayZombieLayer_{row} (NOT of the Actor). It is positioned in EntityRoot-local /
/// world coordinates with the block's centre on the actor's live ink-bounds centre; overlapping
/// blocks all keep drawing in their shared row layer (no dodge/clamp pass).
/// </summary>
public sealed partial class HealthOverlayLabel : Node2D
{
    public HealthOverlayStyle? Style { get; private set; }
    public bool IsZombieStyle { get; private set; }
    public string[] Lines { get; private set; } = Array.Empty<string>();
    public string DisplayText => string.Join("\n", Lines);
    public int LineCount => Lines.Length;
    public int OutlinePixelsLogical => HealthOverlayRules.OutlinePixelsLogical;
    public float FontScaleLogical => HealthOverlayStyle.FontScaleLogical;
    public string Locale => Style?.Locale ?? string.Empty;
    public string FontName => Style?.FontName(IsZombieStyle) ?? "missing";
    public Color FillColor => Style?.FillColor(IsZombieStyle) ?? Colors.Transparent;
    public bool IsFillOnlyFont => Style?.IsFillOnly(IsZombieStyle) ?? false;
    public float LineStepLogical => Style?.LineStep(IsZombieStyle) ?? 0f;

    /// <summary>Ink rectangle in this node's local space, including the unscaled 1 logical px outline.</summary>
    public Rect2 LocalInkRect
    {
        get
        {
            if (Style == null || Lines.Length == 0)
                return default;
            var (width, height) = Style.MeasureBlock(Lines, IsZombieStyle);
            var outline = HealthOverlayRules.OutlinePixelsLogical;
            return new Rect2(-width * 0.5f, -outline, width, height);
        }
    }

    public float BlockHeight => LocalInkRect.Size.Y;
    public Vector2 InkCenterLocal => LocalInkRect.Position + LocalInkRect.Size * 0.5f;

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

    /// <summary>r141: put the whole block centre (multi-line block as one unit) at a content/world-space point.</summary>
    public void PlaceCentered(Vector2 contentCenter)
    {
        Position = contentCenter - InkCenterLocal;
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
