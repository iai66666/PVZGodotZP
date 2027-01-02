using System;
using Godot;
using PVZGodotZP.UI.Menus;

namespace PVZGodotZP.Level;

/// <summary>v1.2.4 v1124-title-overlap: pure geometry / label rules of 1051 Board::DrawLevel
/// (Board.cpp 6800-6852). Every non-adventure title is FONT_HOUSEOFTERROR16, colour (224,187,98),
/// DS_ALIGN_RIGHT at aPosX = 780 (aPosY 595) or 593 while Board::HasProgressMeter() (6636-6656).
/// The progress meter (DrawProgressMeter 6677+) covers the FlagMeter cel at (600,575,158,27).</summary>
public static class LevelTitleLayout
{
    public const float NoMeterRightX = 780f;   // Board.cpp:6841
    public const float MeterRightX = 593f;     // Board.cpp:6845 (HasProgressMeter)
    public const float BaselineY = 595f;       // Board.cpp:6842 aPosY (EN)
    public const float ChineseBaselineY = 590f; // CN_V2 gdi42 calibration (v1.1.8; 2px outline ink y572..597)
    public const float ChineseOverhang = 3f;    // CN_V2 capture: right-aligned pen + 3px overhang (gold ink ends at aPosX+5)
    public const float ChineseOutline = 2f;
    public const float ScreenWidth = 800f;
    public const float ScreenHeight = 600f;

    /// <summary>1051 DrawProgressMeter: IMAGE_FLAGMETER cel 0 at (600,575); 158x27 cel.</summary>
    public static readonly Rect2 MeterFrameRect = new(600f, 575f, 158f, 27f);
    /// <summary>Meter components as bounding rects: frame 600..758 x 575..602; plaque 638..724 x 589..600;
    /// flag poles ~740..758 x 571..598; zombie head 603..763 x 572..597. A right-aligned title must
    /// not intersect any of them.</summary>
    public static readonly Rect2[] MeterParts =
    {
        MeterFrameRect,
        new(638f, 589f, 86f, 11f),
        new(740f, 571f, 18f, 27f),
        new(603f, 572f, 160f, 25f),
    };

    public static float RightX(bool meter) => meter ? MeterRightX : NoMeterRightX;

    /// <summary>1051 Board.cpp 6841-6851: right aligned for every mode except Adventure.</summary>
    public static bool RightAligned(bool isAdventureMode) => !isAdventureMode;

    /// <summary>1051 Board.cpp 6825-6829: aStreak = mSurvivalStage + (mNextSurvivalStageCounter > 0 ? 1 : 0).</summary>
    public static int EndlessStreak(int stage, int nextStageCounter) => stage + (nextStageCounter > 0 ? 1 : 0);

    /// <summary>1051 Board.cpp 6823-6835: the ENDLESS_STREAK suffix is appended only while
    /// aStreak > 0, for both Endless I, Zombie and Endless Scary Potter. The template text (incl.
    /// any padding spaces from the localised strings) is used verbatim.</summary>
    public static string EndlessTitle(string name, int stage, int nextStageCounter, string template)
    {
        var streak = EndlessStreak(stage, nextStageCounter);
        return streak > 0 ? name + " - " + template.Replace("{STREAK}", streak.ToString()) : name;
    }

    /// <summary>1051 Board.cpp 6813-6832: Survival / Last Stand append " - [FLAGS_COMPLETED]"
    /// (with [ONE_FLAG] / [COUNT_FLAGS]) only once at least one flag is completed; the
    /// templates are used verbatim (CN "1轮"/"{COUNT}轮"/"{FLAGS}完成").</summary>
    public static string FlagsTitle(string name, int completed, string oneFlag, string countFlags,
        string flagsCompleted)
    {
        if (completed <= 0)
            return name;
        var flagsText = completed == 1 ? oneFlag : countFlags.Replace("{COUNT}", completed.ToString());
        return name + " - " + flagsCompleted.Replace("{FLAGS}", flagsText);
    }

    /// <summary>CN_V2 FONT_HOUSEOFTERROR16 = gdi42 font3 (cn36) at 1/2, cell_w advances, right
    /// aligned at aPosX with the measured 3px overhang. Returns the ink top-left handed to
    /// CnV2FontText.DrawWithOutline (which adds the 2px black outline around the ink).</summary>
    public static Vector2 ChineseInkTopLeft(MenuFont font, string text, bool meter)
    {
        const float scale = 0.5f;
        var advance = CnV2FontText.Measure(font, text, scale);
        var bounds = font.InkBounds(text, scale);
        return new Vector2(RightX(meter) - advance + ChineseOverhang + bounds.Left, ChineseBaselineY + bounds.Top);
    }

    /// <summary>EN FONT_HOUSEOFTERROR16 (fill page): right aligned by advance width at aPosX,
    /// baseline 595; DrawFontBaseline draws at penX + bounds.Left / baseline + bounds.Top.</summary>
    public static Vector2 EnglishInkTopLeft(MenuFont font, string text, bool meter)
    {
        var penX = RightX(meter) - font.Measure(text, 1f);
        var bounds = font.InkBounds(text, 1f);
        return new Vector2(penX + bounds.Left, BaselineY + bounds.Top);
    }

    /// <summary>True gdi42 ink bounds of the CN font relative to the pen/baseline origin: glyphs
    /// advance by cell_w (= max(1, XAdvance - 1), exactly like CnV2FontText.Draw), not by the
    /// exported XAdvance that MenuFont.InkBounds uses. Returned in scaled pixels.</summary>
    private static (float Left, float Top, float Right, float Bottom) GdiInkBounds(MenuFont font, string text, float scale)
    {
        var left = float.MaxValue;
        var top = float.MaxValue;
        var right = float.MinValue;
        var bottom = float.MinValue;
        var pen = 0f;
        foreach (var character in text)
        {
            if (!font.TryGetGlyph(character, out var glyph))
                continue;
            if (glyph.Width > 0 && glyph.Height > 0)
            {
                left = Math.Min(left, pen + glyph.XOffset * scale);
                right = Math.Max(right, pen + (glyph.XOffset + glyph.Width) * scale);
                top = Math.Min(top, glyph.YOffset * scale);
                bottom = Math.Max(bottom, (glyph.YOffset + glyph.Height) * scale);
            }
            pen += Math.Max(1, glyph.XAdvance - 1) * scale;
        }
        if (left == float.MaxValue)
            return (0f, 0f, 0f, 0f);
        return (left, top, right, bottom);
    }

    /// <summary>Paint bbox of a right-aligned title: ink bounds (+ the CN 2px outline).
    /// CN: the actual cell_w draw origin (inkTopLeft.X - MenuFont bounds.Left) plus the glyph
    /// extents computed with the same cell_w stepping, then the 2px outline grown on all sides.
    /// EN: MenuFont.InkBounds stepping (which is what MenuFont.Draw does).</summary>
    public static Rect2 InkRect(MenuFont font, string text, bool chinese, bool meter)
    {
        if (chinese)
        {
            const float scale = 0.5f;
            var advance = CnV2FontText.Measure(font, text, scale);
            var originX = RightX(meter) - advance + ChineseOverhang;
            var gdi = GdiInkBounds(font, text, scale);
            var rect = new Rect2(originX + gdi.Left, ChineseBaselineY + gdi.Top,
                gdi.Right - gdi.Left, gdi.Bottom - gdi.Top);
            return rect.Grow(ChineseOutline);
        }
        var bounds = font.InkBounds(text, 1f);
        var topLeft = EnglishInkTopLeft(font, text, meter);
        return new Rect2(topLeft, new Vector2(bounds.Right - bounds.Left, bounds.Bottom - bounds.Top));
    }

    public static bool OverlapsMeter(Rect2 ink)
    {
        foreach (var part in MeterParts)
            if (ink.Intersects(part))
                return true;
        return false;
    }

    /// <summary>Screen fit: x from 0; with the meter the right edge must stay strictly left of
    /// the FlagMeter frame (600); without it the 800px screen edge. CN ink (+2 outline) ends at
    /// 596.5. EN HouseofTerror16 glyphs descend 8px below the 595 baseline (ink bottom 603),
    /// exactly as the 1051 drawing at aPosY=595 (the 600px viewport clips those 3 rows).</summary>
    public static bool FitsScreen(Rect2 ink, bool chinese, bool meter)
    {
        var xOk = ink.Position.X >= 0f && (meter ? ink.End.X < MeterFrameRect.Position.X : ink.End.X <= ScreenWidth);
        var yOk = ink.Position.Y >= 0f && ink.End.Y <= (chinese ? ScreenHeight : 604f);
        return xOk && yOk;
    }
}
