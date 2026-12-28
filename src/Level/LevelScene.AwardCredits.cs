using System;
using System.IO;
using Godot;
using PVZGodotZP.Data;
using PVZGodotZP.UI.Menus;

namespace PVZGodotZP.Level;

/// <summary>
/// 1051 AwardScreen AWARD_CREDITS_ZOMBIENOTE presentation (AwardScreen.cpp 103-120, 205-220, 330-335).
/// The credits note uses its own button artwork/label/fonts and a blue-tinted background6 plus a
/// black alpha-64 band below y=525. Ordinary paper notes keep the existing white-tinted path.
/// Clicking / routing this button to CreditScreen is owned by the separate credits flow.
/// </summary>
public sealed partial class LevelScene
{
    // AwardScreen.cpp 114: mStartButton->Resize(325, 505, 190, 73).
    internal static readonly Rect2 AwardCreditsButtonRect = new(325f, 505f, 190f, 73f);
    // AwardScreen.cpp 212-215: Color(125,200,255) colorize on background6, then restore white.
    private static readonly Color AwardCreditsBackdropTint = new(125f / 255f, 200f / 255f, 1f, 1f);
    // AwardScreen.cpp 216-217: black alpha64 FillRect(0,525,BOARD_WIDTH,BOARD_HEIGHT).
    private static readonly Rect2 AwardCreditsShadeRect = new(0f, 525f, 800f, 75f);
    private static readonly Color AwardCreditsShadeColor = new(0f, 0f, 0f, 64f / 255f);
    // AwardScreen.cpp 219: DrawImage(IMAGE_CREDITS_ZOMBIENOTE,149,103,475,325).
    private static readonly Rect2 AwardCreditsInkRect = new(149f, 103f, 475f, 325f);

    private MenuFont? _awardCreditsFont;
    private bool _awardCreditsFontAttempted;

    /// <summary>True for the original AWARD_CREDITS_ZOMBIENOTE reward record (note kind, noteId=credits).</summary>
    public static bool IsAwardCreditsReward(LevelRewardDefinition? reward) =>
        reward is { EffectiveKind: "note" } &&
        string.Equals(reward.NoteId?.Trim(), "credits", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// AwardScreen.cpp 103-120: credits replaces the normal SeedChooser button with the native
    /// Credits_PlayButton at button offset (-2,+8), label ROLL_CREDITS in HouseofTerror20,
    /// white normally and gold (213,159,43) while hovered; there is no over-image or hover glow.
    /// </summary>
    private void DrawAwardCreditsPrimaryButton(CanvasItem canvas, Rect2 rect)
    {
        var art = _assets.Texture("Credits_PlayButton.png");
        if (art != null)
        {
            // Original GameButton::Draw: image is drawn at its native 59x61, shifted by
            // mButtonOffsetX/-2,mButtonOffsetY/+8 inside the logical (325,505,190,73) button.
            var artSize = new Vector2(art.GetWidth(), art.GetHeight());
            var artRect = new Rect2(rect.Position.X - 2f, rect.Position.Y + 8f, artSize.X, artSize.Y);
            canvas.DrawTextureRect(art, artRect, false, Colors.White);
        }

        var label = _loc.Text("ROLL_CREDITS", "Roll Credits!");
        if (string.IsNullOrWhiteSpace(label))
            label = "Roll Credits!";
        var hover = rect.HasPoint(GetLocalMousePosition());
        var ink = hover ? AwardGold : Colors.White; // mColors[COLOR_LABEL(_HILITE)] = 255,255,255 / 213,159,43.

        // FONT_HOUSEOFTERROR20. The startup-slice default page is pure-black RGB ink (alpha only),
        // so tinting it directly would paint black letters on the green PlayButton. Re-upload the
        // original .fnt/atlas with white RGB and original alpha, like StoreScreenOverlay's
        // HouseofTerror16 workaround, so the original white/gold label colours are preserved.
        var font = _loc.IsChinese ? null : LoadAwardCreditsFont();
        if (font != null && font.Covers(label))
        {
            var textWidth = (int)MathF.Round(font.Measure(label, 1f));
            // GameButton::Draw: aFontX = mTextOffsetX(33) + (190 - StringWidth)/2 (integer division).
            var originX = rect.Position.X + 33f + (int)((rect.Size.X - textWidth) * 0.5f);
            // mTextOffsetY=-2; FONT_HOUSEOFTERROR20 ascent=31, mHeight=73:
            // aFontY = -2 + (73 - 31/6 + 31 - 1)/2 = 47 -> baseline 505+47=552.
            DrawFontBaseline(canvas, font, label, originX, rect.Position.Y + 47f, 1f, ink);
            return;
        }

        // HouseofTerror20 has no CJK glyphs: the localized CN Win/CN dump uses the same
        // ROLL_CREDITS string with a Chinese dialog face. Keep mTextOffsetX=33 so the label
        // still clears the PlayButton, and centre the fallback ink box vertically in the button.
        var fallback = _loc.IsChinese
            ? _assets.Font("cn19") ?? _assets.Font("cn24b") ?? _fontSmall
            : _assets.Font("DwarvenTodcraft15") ?? _fontSmall;
        if (fallback == null)
            return;
        var bounds = fallback.InkBounds(label, 1f);
        var baseline = rect.Position.Y + (rect.Size.Y - (bounds.Bottom - bounds.Top)) * 0.5f - bounds.Top;
        DrawFontBaselineCentered(canvas, fallback, label,
            rect.Position.X + rect.Size.X * 0.5f + 33f, baseline, 1f, ink);
    }

    private MenuFont? LoadAwardCreditsFont()
    {
        if (_awardCreditsFontAttempted)
            return _awardCreditsFont;
        _awardCreditsFontAttempted = true;
        var fntPath = Path.Combine(_assets.AssetRoot, "fonts", "HouseofTerror20.fnt");
        if (!File.Exists(fntPath))
            return null;
        try
        {
            _awardCreditsFont = MenuFont.Load(fntPath, _assets.Menu, c => new Color(1f, 1f, 1f, c.A));
        }
        catch (Exception exception)
        {
            GD.PushWarning("AWARD credits HouseofTerror20 load failed: " + exception.Message);
            _awardCreditsFont = null;
        }
        return _awardCreditsFont;
    }
}
