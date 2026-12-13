using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Godot;

namespace PVZGodotZP.Presentation.Battle;

/// <summary>
/// Minimal BMFont (text format) renderer. AssetForge converts the PopCap image fonts
/// to this format, so the battle HUD can use the exact DwarvenTodcraft / HouseofTerror faces.
/// </summary>
public sealed class BitmapFont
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
    public Texture2D Page { get; private set; } = null!;
    public int LineHeight { get; private set; } = 1;
    public int Base { get; private set; }

    public static BitmapFont Load(string fntPath, BattleAssets assets)
    {
        var directory = Path.GetDirectoryName(fntPath) ?? ".";
        var font = new BitmapFont();
        var pageFile = "";
        var glyphs = new Dictionary<int, Glyph>();
        string? name = null;
        var lineHeight = 0;
        var baseLine = 0;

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
                    if (fields.TryGetValue("face", out var face))
                        name = face;
                    break;
                case "common":
                    if (fields.TryGetValue("lineHeight", out var lh) && int.TryParse(lh, NumberStyles.Integer, CultureInfo.InvariantCulture, out var lhv))
                        lineHeight = lhv;
                    if (fields.TryGetValue("base", out var b) && int.TryParse(b, NumberStyles.Integer, CultureInfo.InvariantCulture, out var bv))
                        baseLine = bv;
                    break;
                case "page":
                    if (fields.TryGetValue("file", out var file))
                        pageFile = file;
                    break;
                case "char":
                {
                    var glyph = new Glyph();
                    glyph.X = IntField(fields, "x");
                    glyph.Y = IntField(fields, "y");
                    glyph.Width = IntField(fields, "width");
                    glyph.Height = IntField(fields, "height");
                    glyph.XOffset = IntField(fields, "xoffset");
                    glyph.YOffset = IntField(fields, "yoffset");
                    glyph.XAdvance = IntField(fields, "xadvance");
                    var id = IntField(fields, "id");
                    glyphs[id] = glyph;
                    break;
                }
                case "kerning":
                {
                    var first = IntField(fields, "first");
                    var second = IntField(fields, "second");
                    var amount = IntField(fields, "amount");
                    font._kerning[((long)first << 32) | (uint)second] = amount;
                    break;
                }
            }
        }

        if (glyphs.Count == 0)
            throw new InvalidDataException($"font has no glyphs: {fntPath}");
        if (string.IsNullOrEmpty(pageFile))
            throw new InvalidDataException($"font has no page: {fntPath}");
        var pagePath = Path.Combine(directory, pageFile);
        var page = assets.TextureAbsolute(pagePath)
                   ?? throw new InvalidDataException($"font page missing: {pagePath}");

        font.Name = name ?? Path.GetFileNameWithoutExtension(fntPath);
        font.Page = page;
        font.LineHeight = Math.Max(1, lineHeight);
        font.Base = baseLine;
        foreach (var (id, glyph) in glyphs)
            font._glyphs[id] = glyph;
        return font;
    }

    public float Measure(string text, float scale)
    {
        var width = 0f;
        var previous = -1;
        foreach (var ch in text)
        {
            var id = (int)ch;
            if (!_glyphs.TryGetValue(id, out var glyph))
                continue;
            if (previous >= 0 && _kerning.TryGetValue(Key(previous, id), out var kern))
                width += kern;
            width += glyph.XAdvance;
            previous = id;
        }
        return width * scale;
    }

    public void Draw(CanvasItem canvas, string text, Vector2 position, float scale, Color color)
    {
        var penX = 0f;
        var previous = -1;
        foreach (var ch in text)
        {
            var id = (int)ch;
            if (!_glyphs.TryGetValue(id, out var glyph))
                continue;
            if (previous >= 0 && _kerning.TryGetValue(Key(previous, id), out var kern))
                penX += kern;
            if (glyph.Width > 0 && glyph.Height > 0)
            {
                var destination = new Rect2(
                    position.X + (penX + glyph.XOffset) * scale,
                    position.Y + glyph.YOffset * scale,
                    glyph.Width * scale,
                    glyph.Height * scale);
                var source = new Rect2(glyph.X, glyph.Y, glyph.Width, glyph.Height);
                canvas.DrawTextureRectRegion(Page, destination, source, color);
            }
            penX += glyph.XAdvance;
            previous = id;
        }
    }

    public void DrawWithOutline(
        CanvasItem canvas,
        string text,
        Vector2 position,
        float scale,
        Color color,
        Color outline,
        int outlinePixels = 2)
    {
        for (var dx = -outlinePixels; dx <= outlinePixels; dx++)
        {
            for (var dy = -outlinePixels; dy <= outlinePixels; dy++)
            {
                if (dx == 0 && dy == 0)
                    continue;
                if (Math.Abs(dx) + Math.Abs(dy) > outlinePixels + 1)
                    continue;
                Draw(canvas, text, position + new Vector2(dx, dy), scale, outline);
            }
        }
        Draw(canvas, text, position, scale, color);
    }

    public void DrawCentered(
        CanvasItem canvas,
        string text,
        Vector2 center,
        float scale,
        Color color,
        bool outline = false,
        Color? outlineColor = null,
        int outlinePixels = 2)
    {
        var (inkTop, inkBottom) = InkBounds(text, scale);
        if (outline)
        {
            inkTop -= outlinePixels;
            inkBottom += outlinePixels;
        }
        var position = new Vector2(
            center.X - Measure(text, scale) / 2f,
            center.Y - (inkTop + inkBottom) / 2f);
        if (outline)
            DrawWithOutline(canvas, text, position, scale, color, outlineColor ?? Colors.Black, outlinePixels);
        else
            Draw(canvas, text, position, scale, color);
    }

    public void DrawCenteredBold(
        CanvasItem canvas,
        string text,
        Vector2 center,
        float scale,
        Color color,
        Color outline,
        int outlinePixels = 2)
    {
        var (inkTop, inkBottom) = InkBounds(text, scale);
        var position = new Vector2(
            center.X - Measure(text, scale) / 2f,
            center.Y - (inkTop + inkBottom) / 2f);
        DrawBoldWithOutline(canvas, text, position, scale, color, outline, outlinePixels);
    }

    /// <summary>
    /// Vertical ink extent of a single line in font units, relative to the drawing origin.
    /// AssetForge now writes standard BMFont yoffsets (offsetY - ascent); centering the
    /// line box alone would push text up by one ascent.
    /// </summary>
    private (float Top, float Bottom) InkBounds(string text, float scale)
    {
        var top = float.MaxValue;
        var bottom = float.MinValue;
        foreach (var ch in text)
        {
            if (!_glyphs.TryGetValue((int)ch, out var glyph))
                continue;
            top = Math.Min(top, glyph.YOffset);
            bottom = Math.Max(bottom, glyph.YOffset + glyph.Height);
        }
        if (top == float.MaxValue)
            return (0f, LineHeight * scale);
        return (top * scale, bottom * scale);
    }

    /// <summary>Thicker fill than <see cref="DrawWithOutline"/> (used by the small level label).</summary>
    public void DrawBoldWithOutline(
        CanvasItem canvas,
        string text,
        Vector2 position,
        float scale,
        Color color,
        Color outline,
        int outlinePixels = 2)
    {
        for (var dx = -outlinePixels; dx <= outlinePixels; dx++)
        {
            for (var dy = -outlinePixels; dy <= outlinePixels; dy++)
            {
                if (dx == 0 && dy == 0)
                    continue;
                if (Math.Abs(dx) + Math.Abs(dy) > outlinePixels + 1)
                    continue;
                Draw(canvas, text, position + new Vector2(dx, dy), scale, outline);
            }
        }
        Draw(canvas, text, position, scale, color);
        Draw(canvas, text, position + new Vector2(1f, 0f), scale, color);
        Draw(canvas, text, position + new Vector2(0f, 1f), scale, color);
        Draw(canvas, text, position + new Vector2(1f, 1f), scale, color);
    }

    private static Dictionary<string, string> ParseFields(string line, int start)
    {
        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        if (start >= line.Length)
            return result;
        var i = start;
        while (i < line.Length)
        {
            while (i < line.Length && char.IsWhiteSpace(line[i]))
                i++;
            var keyStart = i;
            while (i < line.Length && line[i] != '=')
                i++;
            if (i >= line.Length)
                break;
            var key = line[keyStart..i].Trim();
            i++;
            string value;
            if (i < line.Length && line[i] == '"')
            {
                i++;
                var valueStart = i;
                while (i < line.Length && line[i] != '"')
                    i++;
                value = line[valueStart..i];
                if (i < line.Length)
                    i++;
            }
            else
            {
                var valueStart = i;
                while (i < line.Length && !char.IsWhiteSpace(line[i]))
                    i++;
                value = line[valueStart..i];
            }
            if (key.Length > 0)
                result[key] = value;
        }
        return result;
    }

    private static int IntField(Dictionary<string, string> fields, string key) =>
        fields.TryGetValue(key, out var text) &&
        int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value)
            ? value
            : 0;

    private static long Key(int first, int second) => ((long)first << 32) | (uint)second;
}
