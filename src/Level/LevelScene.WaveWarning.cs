using System;
using System.Collections.Generic;
using System.Text;
using Godot;
using PVZGodotZP.Core;
using PVZGodotZP.UI.Menus;

namespace PVZGodotZP.Level;

/// <summary>
/// HugeWave warning (ADVICE_HUGE_WAVE, source MessageWidget MESSAGE_STYLE_HUGE_WAVE +
/// REANIM_TEXT_FADE_ON). A dedicated linear-filtered draw layer renders the same
/// TextFadeOn timing as the original: each HouseofTerror28 glyph is scaled/faded/slid
/// by its own locator_text sample. The CN fan-translation U+0001 control
/// glyph is one whole-line 288x39 baked picture; it is animated as a single glyph unit
/// through the same timeline. Visibility stays driven only by the data-driven wave
/// warning window (no level-id or tutorial branches).
/// </summary>
public partial class LevelScene
{
    private const string HugeWaveWarningBakedTexture = "locale/cn_shared/images/HugeWaveAdvice_cn.png";
    private const string HugeWaveWarningFallbackEn = WaveWarningAnimation.EnglishText;
    private const string HugeWaveWarningFallbackZh = "一大波僵尸正在接近！";
    // CN BMFont glyph U+0001: xoffset -140, yoffset -41, advance 288 (ascent 41 / 28px face).
    // The baked PNG contains only the 288x39 ink rect, so its local top offset is the same -41.
    private const float HugeWaveWarningBakedTop = -41f;
    private static readonly Color HugeWaveWarningRed = new(1f, 0f, 0f, 1f);

    private readonly record struct WaveWarningTextUnit(
        Texture2D Texture,
        Rect2 Source,
        float Pen,
        float XOffset,
        float YOffset,
        float LineOffsetY,
        int GlyphIndex);

    /// <summary>
    /// Draw one HugeWave warning tick. Age is derived from the real runtime countdown
    /// (warning ticks - remaining ticks), so 30/60 fps, pause/seek and selftests share the
    /// same phase. The TextFadeOn MessageWidget style itself always lasts 750 ticks.
    /// </summary>
    private void DrawHugeWaveWarning(CanvasItem canvas)
    {
        if (!_runtime.HugeWaveWarningActive)
            return;
        var key = _runtime.HugeWaveWarningTextKey;
        if (string.IsNullOrWhiteSpace(key))
            return;
        var text = _loc.Text(key, HugeWaveWarningFallbackEn);
        if (string.IsNullOrWhiteSpace(text))
            return;

        var warningTicks = Math.Max(1, _plan.Waves.HugeWaveWarningTicks);
        var elapsedTicks = Math.Max(0, warningTicks - _runtime.HugeWaveCountdown);

        if (_loc.IsChinese && IsBakedWarningGlyph(text))
        {
            // CN LawnStrings: U+0001 is a single control glyph in the original CN
            // HouseofTerror28 descriptor (advance 288, ink rect 288x39). Localization special case,
            // not the EN algorithm: draw the original baked line as one glyph unit.
            var baked = _assets.Texture(HugeWaveWarningBakedTexture);
            if (baked != null)
            {
                // UTF-8 U+0001 is one byte in the original strlen(label)+100 rule.
                var labelByteLength = Encoding.UTF8.GetByteCount(text.Replace('\uE001', '\u0001'));
                DrawBakedHugeWaveWarning(canvas, baked, elapsedTicks, labelByteLength);
                return;
            }
            text = HugeWaveWarningFallbackZh;
        }

        if (_loc.IsChinese)
        {
            // v1.1.8 v118-fonts: FONT_HOUSEOFTERROR28 in CN_V2 is gdi42 font3 (cn36) at 7/9
            // (the same MessageWidget substitution proven for the Dave advice), with the
            // established 2px black outline. The old full-size cn36 was 36px vs the 28px face.
            var cnFont = _assets.Font("cn36") ?? _assets.Font("cn24b") ?? _loc.HintFont ?? _fontHint;
            DrawFontHugeWaveWarning(canvas, cnFont, text, elapsedTicks, outlinePixels: 2, scale: 7f / 9f);
            return;
        }

        // Original EN/global path: FONT_HOUSEOFTERROR28, pure red (255,0,0), no separate
        // outline pass. The glyph page itself carries the font's dark drop-shadow ink.
        var font = _assets.Font("HouseofTerror28") ?? _fontHint;
        DrawFontHugeWaveWarning(canvas, font, text, elapsedTicks, outlinePixels: 0);
    }

    private void DrawFontHugeWaveWarning(CanvasItem canvas, MenuFont? font, string text, int elapsedTicks,
        int outlinePixels, float scale = 1f)
    {
        if (font == null || string.IsNullOrEmpty(text))
            return;
        var labelByteLength = Encoding.UTF8.GetByteCount(text);
        var units = BuildWaveWarningUnits(font, text);
        if (units.Count == 0)
            return;

        // Original DrawReanimatedText quantizes alpha to 8 bits before drawing each glyph.
        if (outlinePixels > 0)
        {
            for (var dy = -outlinePixels; dy <= outlinePixels; dy++)
            for (var dx = -outlinePixels; dx <= outlinePixels; dx++)
            {
                if (dx == 0 && dy == 0)
                    continue;
                DrawWaveWarningUnits(canvas, units, elapsedTicks, labelByteLength, Colors.Black,
                    new Vector2(dx, dy), scale);
            }
        }
        DrawWaveWarningUnits(canvas, units, elapsedTicks, labelByteLength, HugeWaveWarningRed, Vector2.Zero, scale);
    }

    /// <summary>
    /// LayoutReanimText for the real BMFont: one unit per Unicode code point, laid out at
    /// CharWidth (xadvance) with each line centered on BOARD_WIDTH/2. HouseofTerror28 has
    /// no kerning; line spacing follows the font LineHeight. GlyphIndex counts every code
    /// point (including newlines) because the original indexes the reanim array by character.
    /// </summary>
    private static List<WaveWarningTextUnit> BuildWaveWarningUnits(MenuFont font, string text)
    {
        var units = new List<WaveWarningTextUnit>();
        var lines = text.Split('\n');
        var glyphIndex = 0;
        var lineOffsetY = 0f;
        for (var lineNumber = 0; lineNumber < lines.Length; lineNumber++)
        {
            var line = lines[lineNumber];
            var lineWidth = 0f;
            foreach (var rune in line.EnumerateRunes())
            {
                if (font.TryGetGlyph(rune.Value, out var advanceGlyph))
                    lineWidth += advanceGlyph.XAdvance;
            }

            var pen = -lineWidth * 0.5f;
            foreach (var rune in line.EnumerateRunes())
            {
                var covered = font.TryGetGlyph(rune.Value, out var glyph);
                units.Add(new WaveWarningTextUnit(
                    font.Page,
                    covered ? new Rect2(glyph.X, glyph.Y, glyph.Width, glyph.Height) : default,
                    pen,
                    covered ? glyph.XOffset : 0f,
                    covered ? glyph.YOffset : 0f,
                    lineOffsetY,
                    glyphIndex));
                if (covered)
                    pen += glyph.XAdvance;
                glyphIndex++;
            }
            if (lineNumber + 1 < lines.Length)
            {
                // Original still creates a glyph control for the newline code point.
                units.Add(new WaveWarningTextUnit(font.Page, default, pen, 0f, 0f, lineOffsetY, glyphIndex));
                glyphIndex++;
                lineOffsetY += font.LineHeight;
            }
        }
        return units;
    }

    private static void DrawWaveWarningUnits(CanvasItem canvas, List<WaveWarningTextUnit> units, int elapsedTicks,
        int labelByteLength, Color rgb, Vector2 outlineOffset, float scale)
    {
        for (var i = 0; i < units.Count; i++)
        {
            var unit = units[i];
            if (unit.Source.Size.X <= 0f || unit.Source.Size.Y <= 0f)
                continue;
            var state = WaveWarningAnimation.Evaluate(unit.GlyphIndex, elapsedTicks, labelByteLength);
            var alphaByte = WaveWarningAlphaByte(state.Alpha);
            if (alphaByte <= 0)
                continue;

            // DrawReanimatedText: locator x/y + overlay pen + slide stretch on enter only;
            // the glyph quad is scaled around the locator anchor (tx, baseline).
            // v1.1.8: optional font-size scale (FONT_HOUSEOFTERROR28 CN = cn36 x 7/9).
            var tx = WaveWarningAnimation.LocatorX + (unit.Pen + state.SlideStretch * unit.Pen) * scale;
            var ty = WaveWarningAnimation.BaselineY + unit.LineOffsetY * scale;
            var left = tx + unit.XOffset * state.ScaleX * scale + outlineOffset.X;
            var top = ty + unit.YOffset * state.ScaleY * scale + outlineOffset.Y;
            var destination = new Rect2(left, top,
                unit.Source.Size.X * state.ScaleX * scale, unit.Source.Size.Y * state.ScaleY * scale);
            var color = new Color(rgb.R, rgb.G, rgb.B, alphaByte / 255f);
            canvas.DrawTextureRectRegion(unit.Texture, destination, unit.Source, color);
        }
    }

    /// <summary>
    /// CN localization special case: the fan translation's whole 288x39 warning line is a
    /// single baked control glyph. LayoutReanimText would place one U+0001 reanim on screen;
    /// here it is one synthetic glyph unit whose advance-origin sits at the line center (local
    /// left offset = -half its advance), so the same TextFadeOn alpha/scale timeline blooms
    /// symmetrically about x=400 and fades out in place. There is no glyph pen spacing to
    /// slide, so the per-glyph slide term is zero. At rest it occupies x 255.86..544.14,
    /// baseline y 330 (source SCALE 1.001 at frame 19).
    /// </summary>
    private static void DrawBakedHugeWaveWarning(CanvasItem canvas, Texture2D baked, int elapsedTicks,
        int labelByteLength)
    {
        var state = WaveWarningAnimation.Evaluate(0, elapsedTicks, labelByteLength);
        var alphaByte = WaveWarningAlphaByte(state.Alpha);
        if (alphaByte <= 0)
            return;
        var width = baked.GetWidth();
        var height = baked.GetHeight();
        var left = WaveWarningAnimation.LocatorX - width * 0.5f * state.ScaleX;
        var top = WaveWarningAnimation.BaselineY + HugeWaveWarningBakedTop * state.ScaleY;
        var rect = new Rect2(left, top, width * state.ScaleX, height * state.ScaleY);
        canvas.DrawTextureRect(baked, rect, false, new Color(1f, 0f, 0f, alphaByte / 255f));
    }

    private static int WaveWarningAlphaByte(float alpha) =>
        Math.Clamp((int)MathF.Floor(Math.Clamp(alpha, 0f, 1f) * 255f + 0.5f), 0, 255);

    private static bool IsBakedWarningGlyph(string text)
    {
        foreach (var ch in text)
        {
            if (ch != '\u0001' && ch != '\uE001' && !char.IsWhiteSpace(ch))
                return false;
        }
        return text.Length > 0;
    }
}
