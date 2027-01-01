using Godot;
using PVZGodotZP.UI.Menus;

namespace PVZGodotZP.Level;

/// <summary>
/// CN V2 (PlantsVsZombies 1.0.0.1051 汉化第二版) teaching-text styles.
/// Evidence: gdi42.dll's TextOut hook stores the current style id in its shared word
/// (RVA 0x642000) and a 20-entry jump table selects the bitmap face and transform:
///   style 18 -> font/font3.dds (identical to cn36) at 7/9, y+4   (HINT_STAY and TUTORIAL_LATER Advice)
///   style 2  -> font/font3.dds at 1/2, x-4                       (Dave bubble message)
///   style 19 -> font/font1.dds (identical to cn12) at 1.0, x-1, y+1 (click-to-continue prompt)
/// gdi42 advances by the .bin cell_w = BMFont xadvance - 1; that is the same convention as
/// the already verified DrawCnGlyphPass path for the CN pause/options widgets.
/// </summary>
internal static class CnV2FontText
{
    public const string AdviceFontName = "cn36";
    public const string DialogFontName = "cn36";
    public const string PromptFontName = "cn12";
    /// <summary>v1.1.8 v118-fonts: CN_V2 packet cost face (gdi42 font1 = cn12 glyphs; the
    /// CN_V2 data/Pico129.txt ascent is 12). See SeedPacketLayout.CnCostAscent.</summary>
    public const string PriceFontName = "cn12";
    public const float AdviceScale = 7f / 9f;       // gdi42 style 18
    public const float DialogScale = 0.5f;          // gdi42 style 2 (font3 half size)
    public const float PromptScale = 1f;            // gdi42 style 19
    public const float DialogXAdjust = -3f;          // style 2 sub x,4 + half-pixel rounding seen in the CN V2 capture
    public const float PromptXAdjust = -3f;          // CN prompt reads 3px left of the EN anchor
    public const float AdviceXAdjust = 1f;           // rounded pen origin matches the CN V2 1-5 capture
    public const float AdviceYAdjust = 1.5f;        // integer shift; calibrated against the CN V2 1-5 capture

    /// <summary>gdi42-style advance: cell_w (= xadvance - 1) per glyph, then scaled.</summary>
    public static float Measure(MenuFont font, string text, float scale)
    {
        var width = 0f;
        foreach (var character in text)
        {
            if (font.TryGetGlyph(character, out var glyph))
                width += Math.Max(1, glyph.XAdvance - 1);
        }
        return width * scale;
    }

    /// <summary>MenuFont.Draw with the gdi42 cell_w advance instead of the exported xadvance.</summary>
    public static void Draw(CanvasItem canvas, MenuFont font, string text, Vector2 inkTopLeft, float scale, Color color)
    {
        if (string.IsNullOrEmpty(text))
            return;
        // v1.0.24 i18n guard: report unsupported glyphs once (Draw skips them silently otherwise).
        font.ReportMissingGlyphs(text);
        var bounds = font.InkBounds(text, scale);
        var pen = inkTopLeft.X - bounds.Left;
        var top = inkTopLeft.Y - bounds.Top;
        foreach (var character in text)
        {
            if (!font.TryGetGlyph(character, out var glyph))
                continue;
            if (glyph.Width > 0 && glyph.Height > 0)
            {
                canvas.DrawTextureRectRegion(font.Page,
                    new Rect2(pen + glyph.XOffset * scale, top + glyph.YOffset * scale,
                        glyph.Width * scale, glyph.Height * scale),
                    new Rect2(glyph.X, glyph.Y, glyph.Width, glyph.Height), color);
            }
            pen += Math.Max(1, glyph.XAdvance - 1) * scale;
        }
    }

    /// <summary>CN V2 bright Advice glyphs carry a black outline around the tinted fill.</summary>
    public static void DrawWithOutline(CanvasItem canvas, MenuFont font, string text, Vector2 inkTopLeft,
        float scale, Color color, Color outline, int outlinePixels = 1)
    {
        for (var dy = -outlinePixels; dy <= outlinePixels; dy++)
        {
            for (var dx = -outlinePixels; dx <= outlinePixels; dx++)
            {
                if (dx == 0 && dy == 0)
                    continue;
                Draw(canvas, font, text, inkTopLeft + new Vector2(dx, dy), scale, outline);
            }
        }
        Draw(canvas, font, text, inkTopLeft, scale, color);
    }
}
