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
    // AwardScreen.cpp 114 Resize(325,505,190,73), then 152-156 IsPaperNote() (credits is a
    // paper note) does mStartButton->mY += 20 => the real credits button is (325,525,190,73).
    // 4:3 stays at content y525..598; at 16:9 the centred 800x600 content keeps these coords,
    // so the icon/label sit exactly on the full-width shade band starting at y=525.
    internal static readonly Rect2 AwardCreditsButtonRect = new(325f, 525f, 190f, 73f);
    // AwardScreen.cpp 212-215: Color(125,200,255) colorize on background6, then restore white.
    private static readonly Color AwardCreditsBackdropTint = new(125f / 255f, 200f / 255f, 1f, 1f);
    // AwardScreen.cpp 216-217: black alpha64 FillRect(0,525,BOARD_WIDTH,BOARD_HEIGHT).
    // v1.0.25: the 800x600 page stays centred 1:1, but the shade band spans the full visible
    // logical width (WS offset is 0 at 4:3, +133.333 at 16:9 => (-133.333,525,1066.667,75)).
    internal static Rect2 AwardCreditsShadeSpan(float wsOffsetX) =>
        new(-wsOffsetX, 525f, ReferenceWidth + 2f * wsOffsetX, ReferenceHeight - 525f);
    private static readonly Color AwardCreditsShadeColor = new(0f, 0f, 0f, 64f / 255f);
    // AwardScreen.cpp 219: DrawImage(IMAGE_CREDITS_ZOMBIENOTE,149,103,475,325).
    private static readonly Rect2 AwardCreditsInkRect = new(149f, 103f, 475f, 325f);

    private MenuFont? _awardCreditsFont;
    private bool _awardCreditsFontAttempted;
    private bool _awardCreditsButtonHeld;
    private Texture2D? _awardCreditsInkSource;
    private Texture2D? _awardCreditsInkTexture;
    private bool _awardCreditsInkConverted;
    private bool _awardCreditsInkLogged;

    /// <summary>GameButton::Draw: the 59x61 art is drawn at mButtonOffset(-2,+8); normal and
    /// pressed (1,1) states share this rect as the base.</summary>
    internal static Rect2 AwardCreditsButtonArtRect(Rect2 buttonRect) =>
        new(buttonRect.Position.X - 2f, buttonRect.Position.Y + 8f, 59f, 61f);

    /// <summary>GameButton::Draw normal label baseline: mY -2 + (73 - 31/6 + 31 - 1)/2 = mY + 47.</summary>
    internal static float AwardCreditsButtonLabelBaselineY(Rect2 buttonRect) => buttonRect.Position.Y + 47f;

    /// <summary>GameButton::Draw down branch draws both art and label shifted by (1,1).</summary>
    internal static Vector2 AwardCreditsButtonDownShift(bool down) => down ? new Vector2(1f, 1f) : Vector2.Zero;

    /// <summary>AwardScreen::Draw 333-335 final FillRect: IsPaperNote() fills BLACK alpha
    /// 255->0 over 180 updates; every other AwardScreen fills WHITE. (The board drop fade
    /// before the screen stays white per the R156 rule; only the AwardScreen page differs.)</summary>
    internal static Color AwardScreenFadeFill(LevelRewardDefinition? reward, float alpha) =>
        reward?.IsPaperAward == true ? new Color(0f, 0f, 0f, alpha) : new Color(1f, 1f, 1f, alpha);

    /// <summary>v1.0.25: the 1051 credits sheets (EN P-mode palette + CN RGB) are opaque
    /// white-on-black mattes, not alpha ink. Convert coverage=max(R,G,B) to black RGB + alpha,
    /// preserving antialias levels; textures that already carry transparency are returned as-is</summary>
    internal static Texture2D? CreditsMatteToBlackInk(Texture2D? source, out bool converted)
    {
        converted = false;
        if (source == null) return null;
        var image = source.GetImage();
        if (image == null || image.IsEmpty()) return source;
        image.Convert(Image.Format.Rgba8);
        var data = image.GetData();
        if (data.Length < 4) return source;
        for (var i = 3; i < data.Length; i += 4)
        {
            if (data[i] < 255) return source;
        }
        for (var i = 0; i + 3 < data.Length; i += 4)
        {
            var coverage = Math.Max(data[i], Math.Max(data[i + 1], data[i + 2]));
            data[i] = 0;
            data[i + 1] = 0;
            data[i + 2] = 0;
            data[i + 3] = coverage;
        }
        var ink = Image.CreateFromData(image.GetWidth(), image.GetHeight(), false, Image.Format.Rgba8, data);
        converted = true;
        return ImageTexture.CreateFromImage(ink);
    }

    private Texture2D? AwardCreditsInkFor(Texture2D? raw, out bool converted)
    {
        if (raw != null && ReferenceEquals(raw, _awardCreditsInkSource))
        {
            converted = _awardCreditsInkConverted;
            return _awardCreditsInkTexture;
        }
        _awardCreditsInkSource = raw;
        _awardCreditsInkTexture = CreditsMatteToBlackInk(raw, out converted);
        _awardCreditsInkConverted = converted;
        return _awardCreditsInkTexture;
    }

    /// <summary>True for the original AWARD_CREDITS_ZOMBIENOTE reward record (note kind, noteId=credits).</summary>
    public static bool IsAwardCreditsReward(LevelRewardDefinition? reward) =>
        reward is { EffectiveKind: "note" } &&
        string.Equals(reward.NoteId?.Trim(), "credits", StringComparison.OrdinalIgnoreCase);

    /// <summary>1051 AwardScreen.cpp 97-145: the top-right MAIN MENU is hidden for an unfinished
    /// adventure when profile level &lt;= 3, and for the non-credits aLevel==1 page (the first-clear
    /// silver-trophy Continue page). The credits-note branch is an else-if that does NOT hide it,
    /// so AWARD_CREDITS_ZOMBIENOTE keeps MAIN MENU visible for first clear and finished replay.</summary>
    internal static bool AwardMainMenuHiddenFor(int level, bool finished, LevelRewardDefinition? reward) =>
        (!finished && level <= 3) ||
        (finished && level == 1 && !IsAwardCreditsReward(reward));

    /// <summary>
    /// AwardScreen.cpp 103-120: credits replaces the normal SeedChooser button with the native
    /// Credits_PlayButton at button offset (-2,+8), label ROLL_CREDITS in HouseofTerror20,
    /// white normally and gold (213,159,43) while hovered; there is no over-image or hover glow.
    /// </summary>
    private void DrawAwardCreditsPrimaryButton(CanvasItem canvas, Rect2 rect)
    {
        var hover = rect.HasPoint(GetLocalMousePosition());
        var down = _awardCreditsButtonHeld && hover;
        var shift = AwardCreditsButtonDownShift(down);
        var art = _assets.Texture("Credits_PlayButton.png");
        if (art != null)
        {
            // Original GameButton::Draw: image is drawn at its native 59x61, shifted by
            // mButtonOffsetX/-2,mButtonOffsetY/+8 inside the logical (325,505,190,73) button.
            var artRect = AwardCreditsButtonArtRect(rect);
            if (down) artRect.Position += shift;
            canvas.DrawTextureRect(art, artRect, false, Colors.White);
        }

        var label = _loc.Text("ROLL_CREDITS", "Roll Credits!");
        if (string.IsNullOrWhiteSpace(label))
            label = "Roll Credits!";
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
            var textBaseline = AwardCreditsButtonLabelBaselineY(rect);
            if (down) { originX += shift.X; textBaseline += shift.Y; }
            DrawFontBaseline(canvas, font, label, originX, textBaseline, 1f, ink);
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
            rect.Position.X + rect.Size.X * 0.5f + 33f + (down ? shift.X : 0f), baseline + (down ? shift.Y : 0f), 1f, ink);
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

    /// <summary>v1.0.25 AwardScreen::MouseDown: pressing over the visible credits play button
    /// arms the held state (GameButton down art/label +1,+1) and plays SOUND_TAP. The action
    /// fires on MouseUp inside the button, matching AwardScreen.cpp MouseDown/MouseUp 459-473.</summary>
    private void HandleAwardCreditsPress(Vector2 position)
    {
        if (_runtime == null || _runtime.Phase != LevelPhase.Won || _awardNextLevelRequested ||
            _inLevelAlmanacOpen || IsAwardStoreOpen || IsAwardCreditsOpen)
            return;
        if (!IsAwardCreditsReward(_runtime.AwardScreenReward)) return;
        if (AwardMainMenuVisible && AwardMenuRect.HasPoint(position))
        {
            // 1051 credits-note keeps MAIN MENU: MouseDown plays SOUND_TAP; MouseUp routes.
            _awardCreditsButtonHeld = false;
            _audio.PlaySfx("tap.ogg", -8f);
            return;
        }
        if (!AwardPrimaryRectFor(_runtime.AwardScreenReward).HasPoint(position))
        {
            _awardCreditsButtonHeld = false;
            return;
        }
        _awardCreditsButtonHeld = true;
        _audio.PlaySfx("tap.ogg", -8f);
        _awardScreenLayer?.QueueRedraw();
    }

    /// <summary>v1.0.25 AwardScreen::MouseUp: activate ROLL_CREDITS only when the press was
    /// armed and released inside the same logical button rect.</summary>
    private void HandleAwardCreditsRelease(Vector2 position)
    {
        var held = _awardCreditsButtonHeld;
        _awardCreditsButtonHeld = false;
        _awardScreenLayer?.QueueRedraw();
        if (_runtime == null || _runtime.Phase != LevelPhase.Won || _awardNextLevelRequested ||
            _inLevelAlmanacOpen || IsAwardStoreOpen || IsAwardCreditsOpen)
            return;
        if (!IsAwardCreditsReward(_runtime.AwardScreenReward)) return;
        if (AwardMainMenuVisible && AwardMenuRect.HasPoint(position))
        {
            // Credits-note MAIN MENU: the normal AwardScreen_Menu route (KillAwardScreen +
            // ShowGameSelector). It is NOT the ROLL_CREDITS primary.
            HandleAwardScreenClick(position);
            return;
        }
        if (!held) return;
        if (!AwardPrimaryRectFor(_runtime.AwardScreenReward).HasPoint(position)) return;
        GD.Print($"LEVEL award ROLL_CREDITS click=({position.X:F0},{position.Y:F0})");
        OpenAwardCreditsScreen("click");
    }
}
