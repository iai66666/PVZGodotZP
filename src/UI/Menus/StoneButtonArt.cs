using System;
using Godot;

namespace PVZGodotZP.UI.Menus;

/// <summary>
/// r106 shared painter for the original stone three-slice buttons (Lawn/Widget/GameButton):
/// button_left/middle/right + button_down_* (36/46/35 x 46), CN cn19 green glyphs with the
/// native (-2,-1) black Inset shadow, EN DwarvenTodcraft18GreenInset/BrightGreenInset.
/// Extracted unchanged from the in-level pause menu painter so the More Settings entry on
/// the main-menu Options panel uses the exact same size, material and caption colours as the
/// battle pause menu's Restart Level / Main Menu buttons.
/// </summary>
public static class StoneButtonArt
{
    /// <summary>
    /// v1.0.2: the original three-slice stone background only (button_* / button_down_*).
    /// StoneButtonArt.Draw uses it for the standard caption; the mobile HUD health buttons
    /// draw the same slices and supply their own cn19 caption pass because the shipped
    /// cn19 subset has no 血 glyph (see LevelScene.MobileButtons.cs).
    /// </summary>
    public static void DrawSlices(CanvasItem canvas, Rect2 rect, bool down, Func<string, Texture2D?> texture,
        Color? modulate = null)
    {
        var prefix = down ? "button_down_" : "button_";
        var left = texture(prefix + "left.png");
        var middle = texture(prefix + "middle.png");
        var right = texture(prefix + "right.png");
        var tint = modulate ?? Colors.White;
        var x = rect.Position.X + (down ? 1f : 0f);
        if (left != null && middle != null && right != null)
        {
            canvas.DrawTexture(left, new Vector2(x, rect.Position.Y), tint);
            x += left.GetWidth();
            var repeat = Math.Max(0, (int)((rect.Size.X - left.GetWidth() - right.GetWidth()) / middle.GetWidth()));
            for (var i = 0; i < repeat; i++)
            {
                canvas.DrawTexture(middle, new Vector2(x, rect.Position.Y), tint);
                x += middle.GetWidth();
            }
            canvas.DrawTexture(right, new Vector2(x, rect.Position.Y), tint);
        }
        else
        {
            canvas.DrawRect(rect, new Color(0.3f, 0.31f, 0.4f));
        }
    }

    public static void Draw(CanvasItem canvas, Rect2 rect, string label, bool down, bool hover, bool chinese,
        Func<string, Texture2D?> texture, Func<string, MenuFont?> font,
        Color cnGreen, Color cnGreenHover, float? cnPenXOverride = null, Color? imageModulate = null)
    {
        // Board::DrawTopRightUI sets Graphics::SetColorizeImages(true) + a flashing gray
        // colour before drawing the tutorial menu/store buttons. ColorizeImages tints images
        // only; SetColor(White) inside DrawStoneButton keeps the caption bright. Preserve that
        // split by tinting only the three stone slices here.
        DrawSlices(canvas, rect, down, texture, imageModulate);

        if (chinese)
        {
            var cnFont = font("cn19") ?? font("DwarvenTodcraft18GreenInset");
            if (cnFont == null)
                return;
            var fill = hover || down ? cnGreenHover : cnGreen;
            var nativeWidth = CnNativeWidth(cnFont, label);
            var penX = cnPenXOverride ??
                       rect.Position.X + (rect.Size.X - nativeWidth) * 0.5f + 1f;
            // cn_12 cell tops 344/387 = rect.y + 9; down keeps the original +1/+1 shift.
            var cellTop = rect.Position.Y + 9f + (down ? 1f : 0f);
            DrawCnGlyphText(canvas, cnFont, label, penX + (down ? 1f : 0f), cellTop, fill,
                -2f, -1f);
            return;
        }

        var textFont = font(hover || down ? "DwarvenTodcraft18BrightGreenInset" : "DwarvenTodcraft18GreenInset");
        if (textFont == null)
            return;
        var textWidth = textFont.Measure(label, 1f);
        // (height - ascent/6 - 1 + ascent)/2 - 4 : integer ascent/6; = y+27 for 46-high buttons.
        var baseline = rect.Position.Y + (down ? 1f : 0f) +
                       (rect.Size.Y - textFont.Base / 6 - 1 + textFont.Base) / 2f - 4f;
        DrawFontBaseline(canvas, textFont, label,
            rect.Position.X + (down ? 1f : 0f) + (rect.Size.X - textWidth) * 0.5f + 1f, baseline, 1f, Colors.White);
    }

    public static void DrawCnGlyphPass(CanvasItem canvas, MenuFont font, string text, float penX,
        float cellTop, Color color)
    {
        var pen = penX;
        foreach (var character in text)
        {
            var one = character.ToString();
            if (character != ' ' && character != '\t' && character != '\n' && character != '\r')
            {
                var bounds = font.InkBounds(one, 1f);
                font.Draw(canvas, one, new Vector2(pen + bounds.Left, cellTop), 1f, color);
            }
            pen += Math.Max(1f, font.Measure(one, 1f) - 1f);
        }
    }

    private static void DrawCnGlyphText(CanvasItem canvas, MenuFont? font, string text, float penX,
        float cellTop, Color fill, float shadowDx, float shadowDy)
    {
        if (font == null || string.IsNullOrEmpty(text))
            return;
        DrawCnGlyphPass(canvas, font, text, penX + shadowDx, cellTop + shadowDy, Colors.Black);
        DrawCnGlyphPass(canvas, font, text, penX, cellTop, fill);
    }

    private static float CnNativeWidth(MenuFont font, string text)
    {
        var width = 0f;
        foreach (var character in text)
            width += Math.Max(1f, font.Measure(character.ToString(), 1f) - 1f);
        return width;
    }

    private static void DrawFontBaseline(CanvasItem canvas, MenuFont? font, string text, float originX,
        float baselineY, float scale, Color color)
    {
        if (font == null || string.IsNullOrEmpty(text))
            return;
        var bounds = font.InkBounds(text, scale);
        font.Draw(canvas, text, new Vector2(originX + bounds.Left, baselineY + bounds.Top), scale, color);
    }
}
