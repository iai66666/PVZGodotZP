using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Godot;
using PVZGodotZP.Presentation;

namespace PVZGodotZP.UI.Menus;

/// <summary>
/// Small BMFont renderer for the menu layer. The AssetForge .fnt output is a
/// standard BMFont text file, so the menus can use the original faces without
/// a Godot import step. All draw coordinates are ink-box based, which keeps
/// text aligned the way the 800x600 reference captures are laid out.
/// </summary>
public sealed class MenuFont
{
    private sealed class Glyph
    {
        public int X;
        public int Y;
        public int Width;
        public int Height;
        public int XOffset;
        public int YOffset;
        public int XAdvance;
    }

    private readonly Dictionary<int, Glyph> _glyphs = new();
    private readonly Dictionary<long, int> _kerning = new();

    public string Name { get; private set; } = "font";
    private static readonly HashSet<string> MissingGlyphLogged = new(StringComparer.Ordinal);
    public Texture2D Page { get; private set; } = null!;
    public int LineHeight { get; private set; } = 1;
    public int Base { get; private set; }

    public static MenuFont Load(string fntPath, MenuAssets assets, Func<Color, Color>? pagePixelFilter = null,
        string? pagePathOverride = null)
    {
        // R167: default BMFonts are immutable once parsed and their page PNG lives in the
        // shared texture cache. Reuse the whole parsed font on later menu/level scenes.
        var cacheable = pagePixelFilter == null && string.IsNullOrWhiteSpace(pagePathOverride);
        if (cacheable && AssetCache.TryGetFont(fntPath, out var sharedFont))
            return sharedFont;
        var directory = Path.GetDirectoryName(fntPath) ?? ".";
        var font = new MenuFont();
        var pageFile = string.Empty;
        var lineHeight = 0;
        var baseLine = 0;
        string? face = null;

        foreach (var rawLine in File.ReadAllLines(fntPath))
        {
            var line = rawLine.Trim();
            if (line.Length == 0)
                continue;
            var space = line.IndexOf(' ');
            var tag = space < 0 ? line : line[..space];
            var fields = ParseFields(line, space + 1);
            switch (tag)
            {
                case "info":
                    if (fields.TryGetValue("face", out var faceName))
                        face = faceName;
                    break;
                case "common":
                    if (fields.TryGetValue("lineHeight", out var lh) &&
                        int.TryParse(lh, NumberStyles.Integer, CultureInfo.InvariantCulture, out var lineHeightValue))
                        lineHeight = lineHeightValue;
                    if (fields.TryGetValue("base", out var b) &&
                        int.TryParse(b, NumberStyles.Integer, CultureInfo.InvariantCulture, out var baseValue))
                        baseLine = baseValue;
                    break;
                case "page":
                    if (fields.TryGetValue("file", out var file))
                        pageFile = file;
                    break;
                case "char":
                {
                    var glyph = new Glyph
                    {
                        X = IntField(fields, "x"),
                        Y = IntField(fields, "y"),
                        Width = IntField(fields, "width"),
                        Height = IntField(fields, "height"),
                        XOffset = IntField(fields, "xoffset"),
                        YOffset = IntField(fields, "yoffset"),
                        XAdvance = IntField(fields, "xadvance"),
                    };
                    font._glyphs[IntField(fields, "id")] = glyph;
                    break;
                }
                case "kerning":
                {
                    var first = IntField(fields, "first");
                    var second = IntField(fields, "second");
                    font._kerning[((long)first << 32) | (uint)second] = IntField(fields, "amount");
                    break;
                }
            }
        }

        if (font._glyphs.Count == 0)
            throw new InvalidDataException($"font has no glyphs: {fntPath}");
        if (string.IsNullOrEmpty(pageFile))
            throw new InvalidDataException($"font has no page: {fntPath}");
        // R143 optional page override (e.g. Store HouseofTerror16 uses the original fill page;
        // the generated default page is the outline/silhouette only). Existing callers omit it.
        var pagePath = string.IsNullOrWhiteSpace(pagePathOverride) ? Path.Combine(directory, pageFile) : pagePathOverride!;
        if (pagePixelFilter == null)
        {
            font.Page = assets.TextureAbsolute(pagePath)
                         ?? throw new InvalidDataException($"font page missing: {pagePath}");
        }
        else
        {
            // r111: derive a clean in-memory glyph page (e.g. strip a baked Inset shadow from
            // the original EN green font). The FNT metrics/atlas rects stay untouched and no
            // new asset file is written or shipped.
            var pageImage = Godot.Image.LoadFromFile(pagePath)
                            ?? throw new InvalidDataException($"font page missing: {pagePath}");
            // R143: a filter that writes per-pixel alpha needs an alpha-capable destination
            // format. Some original pages are RGB8 (opaque black background + luminance ink);
            // SetPixel alpha would be discarded and tint would fill the whole glyph quad.
            if (pageImage.IsCompressed()) pageImage.Decompress();
            if (pageImage.GetFormat() != Godot.Image.Format.Rgba8) pageImage.Convert(Godot.Image.Format.Rgba8);
            for (var y = 0; y < pageImage.GetHeight(); y++)
            {
                for (var x = 0; x < pageImage.GetWidth(); x++)
                    pageImage.SetPixel(x, y, pagePixelFilter(pageImage.GetPixel(x, y)));
            }
            font.Page = ImageTexture.CreateFromImage(pageImage);
        }
        font.Name = face ?? Path.GetFileNameWithoutExtension(fntPath);
        font.LineHeight = Math.Max(1, lineHeight);
        font.Base = baseLine;
        if (cacheable)
            AssetCache.StoreFont(fntPath, font);
        return font;
    }

    /// <summary>v1.0.3: resolve the BMFont page from the .fnt header so the preloader can decode
    /// the PNG on a worker; MenuFont.Load itself still parses metrics and validates the page.</summary>
    public static string? FindPagePath(string fntPath)
    {
        var directory = Path.GetDirectoryName(fntPath) ?? ".";
        foreach (var rawLine in File.ReadLines(fntPath))
        {
            var line = rawLine.Trim();
            if (!line.StartsWith("page ", StringComparison.Ordinal))
                continue;
            var fields = ParseFields(line, line.IndexOf(' ') + 1);
            if (fields.TryGetValue("file", out var file) && !string.IsNullOrWhiteSpace(file))
                return Path.GetFullPath(Path.Combine(directory, file));
        }
        return null;
    }

    public bool Covers(string text)
    {
        foreach (var character in text)
        {
            if (character == '\n' || character == '\r' || character == ' ' || character == '\t')
                continue;
            if (!_glyphs.ContainsKey(character))
                return false;
        }
        return true;
    }

    /// <summary>One BMFont glyph's atlas rect and ink offsets (pixels at scale 1).</summary>
    public readonly record struct GlyphMetrics(int X, int Y, int Width, int Height, int XOffset, int YOffset, int XAdvance);

    /// <summary>Public read-only glyph metrics for callers that animate individual glyphs.</summary>
    public bool TryGetGlyph(int codePoint, out GlyphMetrics metrics)
    {
        if (_glyphs.TryGetValue(codePoint, out var glyph))
        {
            metrics = new GlyphMetrics(glyph.X, glyph.Y, glyph.Width, glyph.Height,
                glyph.XOffset, glyph.YOffset, glyph.XAdvance);
            return true;
        }
        metrics = default;
        return false;
    }

    /// <summary>Kerning amount in pixels at scale 1 (0 when no pair exists).</summary>
    public int GetKerning(int firstCodePoint, int secondCodePoint) =>
        _kerning.TryGetValue(Key(firstCodePoint, secondCodePoint), out var amount) ? amount : 0;

    public float Measure(string text, float scale)
    {
        var width = 0f;
        var previous = -1;
        foreach (var character in text)
        {
            var id = (int)character;
            if (!_glyphs.TryGetValue(id, out var glyph))
            {
                ReportMissingGlyph(character);
                continue;
            }
            if (previous >= 0 && _kerning.TryGetValue(Key(previous, id), out var kern))
                width += kern;
            width += glyph.XAdvance;
            previous = id;
        }
        return width * scale;
    }

    /// <summary>Ink bounds in local units, relative to the drawn text origin.</summary>
    public (float Left, float Top, float Right, float Bottom) InkBounds(string text, float scale)
    {
        var left = float.MaxValue;
        var top = float.MaxValue;
        var right = float.MinValue;
        var bottom = float.MinValue;
        var pen = 0f;
        var previous = -1;
        foreach (var character in text)
        {
            var id = (int)character;
            if (!_glyphs.TryGetValue(id, out var glyph))
                continue;
            if (previous >= 0 && _kerning.TryGetValue(Key(previous, id), out var kern))
                pen += kern;
            left = Math.Min(left, pen + glyph.XOffset);
            right = Math.Max(right, pen + glyph.XOffset + glyph.Width);
            top = Math.Min(top, glyph.YOffset);
            bottom = Math.Max(bottom, glyph.YOffset + glyph.Height);
            pen += glyph.XAdvance;
            previous = id;
        }
        if (left == float.MaxValue)
            return (0f, 0f, 0f, LineHeight * scale);
        return (left * scale, top * scale, right * scale, bottom * scale);
    }

    /// <summary>Draws text with its ink box top-left at <paramref name="inkTopLeft"/>.</summary>
    public void Draw(CanvasItem canvas, string text, Vector2 inkTopLeft, float scale, Color color)
    {
        if (string.IsNullOrEmpty(text) || _glyphs.Count == 0)
            return;
        var bounds = InkBounds(text, scale);
        var originX = inkTopLeft.X - bounds.Left;
        var originY = inkTopLeft.Y - bounds.Top;
        var pen = 0f;
        var previous = -1;
        foreach (var character in text)
        {
            var id = (int)character;
            if (!_glyphs.TryGetValue(id, out var glyph))
                continue;
            if (previous >= 0 && _kerning.TryGetValue(Key(previous, id), out var kern))
                pen += kern;
            if (glyph.Width > 0 && glyph.Height > 0)
            {
                var destination = new Rect2(
                    originX + (pen + glyph.XOffset) * scale,
                    originY + glyph.YOffset * scale,
                    glyph.Width * scale,
                    glyph.Height * scale);
                var source = new Rect2(glyph.X, glyph.Y, glyph.Width, glyph.Height);
                canvas.DrawTextureRectRegion(Page, destination, source, color);
            }
            pen += glyph.XAdvance;
            previous = id;
        }
    }

    public void DrawRightTop(CanvasItem canvas, string text, Vector2 rightTop, float scale, Color color)
    {
        var bounds = InkBounds(text, scale);
        Draw(canvas, text, new Vector2(rightTop.X - (bounds.Right - bounds.Left), rightTop.Y), scale, color);
    }

    public void DrawCentered(CanvasItem canvas, string text, Vector2 center, float scale, Color color)
    {
        var bounds = InkBounds(text, scale);
        Draw(canvas, text, center - new Vector2((bounds.Right - bounds.Left) * 0.5f, (bounds.Bottom - bounds.Top) * 0.5f), scale, color);
    }

    public void DrawWithOutline(CanvasItem canvas, string text, Vector2 inkTopLeft, float scale, Color color,
        Color outline, int outlinePixels = 1)
    {
        if (outlinePixels <= 0)
        {
            Draw(canvas, text, inkTopLeft, scale, color);
            return;
        }
        for (var dx = -outlinePixels; dx <= outlinePixels; dx++)
        {
            for (var dy = -outlinePixels; dy <= outlinePixels; dy++)
            {
                if (dx == 0 && dy == 0)
                    continue;
                Draw(canvas, text, inkTopLeft + new Vector2(dx, dy), scale, outline);
            }
        }
        Draw(canvas, text, inkTopLeft, scale, color);
    }

    public void DrawRightTopWithOutline(CanvasItem canvas, string text, Vector2 rightTop, float scale, Color color,
        Color outline, int outlinePixels = 1)
    {
        var bounds = InkBounds(text, scale);
        DrawWithOutline(canvas, text, new Vector2(rightTop.X - (bounds.Right - bounds.Left), rightTop.Y), scale,
            color, outline, outlinePixels);
    }

    public void DrawCenteredWithOutline(CanvasItem canvas, string text, Vector2 center, float scale, Color color,
        Color outline, int outlinePixels = 1)
    {
        var bounds = InkBounds(text, scale);
        var topLeft = center - new Vector2((bounds.Right - bounds.Left) * 0.5f, (bounds.Bottom - bounds.Top) * 0.5f);
        DrawWithOutline(canvas, text, topLeft, scale, color, outline, outlinePixels);
    }

    private static long Key(int first, int second) => ((long)first << 32) | (uint)second;

    /// <summary>v1.0.24 i18n guard: log each unsupported character once per font, so a CN
    /// string routed through an English-only face is visible in the runtime log instead of
    /// silently disappearing. Rendering still skips the glyph exactly as before.</summary>
    public void ReportMissingGlyphs(string text)
    {
        if (string.IsNullOrEmpty(text)) return;
        foreach (var character in text)
            ReportMissingGlyph(character);
    }

    private void ReportMissingGlyph(char character)
    {
        if (character == '\n' || character == '\r' || character == ' ' || character == '\t') return;
        if (_glyphs.ContainsKey(character)) return;
        var key = Name + ":" + ((int)character).ToString("X4", CultureInfo.InvariantCulture);
        if (MissingGlyphLogged.Add(key))
            GD.Print($"missingGlyph.{Name} U+{(int)character:X4}");
    }

    private static int IntField(Dictionary<string, string> fields, string key) =>
        fields.TryGetValue(key, out var text) &&
        int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value)
            ? value
            : 0;

    private static Dictionary<string, string> ParseFields(string line, int start)
    {
        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        if (start >= line.Length)
            return result;
        var index = start;
        while (index < line.Length)
        {
            while (index < line.Length && char.IsWhiteSpace(line[index]))
                index++;
            var keyStart = index;
            while (index < line.Length && line[index] != '=')
                index++;
            if (index >= line.Length)
                break;
            var key = line[keyStart..index].Trim();
            index++;
            string value;
            if (index < line.Length && line[index] == '"')
            {
                index++;
                var valueStart = index;
                while (index < line.Length && line[index] != '"')
                    index++;
                value = line[valueStart..index];
                if (index < line.Length)
                    index++;
            }
            else
            {
                var valueStart = index;
                while (index < line.Length && !char.IsWhiteSpace(line[index]))
                    index++;
                value = line[valueStart..index];
            }
            if (key.Length > 0)
                result[key] = value;
        }
        return result;
    }
}
