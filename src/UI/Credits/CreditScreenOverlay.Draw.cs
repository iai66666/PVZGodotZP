using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Godot;
using PVZGodotZP.UI.Menus;

namespace PVZGodotZP.UI.Credits;

public sealed partial class CreditScreenOverlay
{
    // ---------------------------------------------------------------- dialog state
    private string _pauseHeader = "";
    private string _pauseBody = "";
    private string _pauseResumeLabel = "";
    private string _pauseMainMenuLabel = "";
    private int _dialogW = 413;
    private int _dialogH = 308;
    private Vector2 _dialogOrigin;
    private Rect2 _dialogResumeRect;
    private Rect2 _dialogMainMenuRect;
    private bool _dialogTilesLoaded;
    private Texture2D? _dlgTopLeft, _dlgTopMid, _dlgTopRight, _dlgCenterLeft, _dlgCenterMid, _dlgCenterRight,
        _dlgBottomLeft, _dlgBottomMid, _dlgBottomRight;
    private List<string> _pauseBodyLines = new();
    private const int DialogHeaderOffset = 45;
    private const int CenterRowHeight = 54;
    private const int TopMidWidth = 93;
    private const int TopLeftWidth = 107;
    private const int TopRightWidth = 120;
    private const int TopHeight = 97;
    private const int BottomHeight = 112;
    private const int DialogButtonHeight = 46;
    private const int DialogButtonMidWidth = 46;
    private const int DialogButtonMinWidth = 71;
    private static readonly Color DialogTextColor = new(224f / 255f, 187f / 255f, 98f / 255f, 1f);
    private static readonly Color CreditGold = new(213f / 255f, 159f / 255f, 43f / 255f, 1f);

    private bool LoadDialogTiles()
    {
        _dlgTopLeft = Assets.Texture("images/dialog_topleft.png");
        _dlgTopMid = Assets.Texture("images/dialog_topmiddle.png");
        _dlgTopRight = Assets.Texture("images/dialog_topright.png");
        _dlgCenterLeft = Assets.Texture("images/dialog_centerleft.png");
        _dlgCenterMid = Assets.Texture("images/dialog_centermiddle.png");
        _dlgCenterRight = Assets.Texture("images/dialog_centerright.png");
        _dlgBottomLeft = Assets.Texture("images/dialog_bottomleft.png");
        _dlgBottomMid = Assets.Texture("images/dialog_bottommiddle.png");
        _dlgBottomRight = Assets.Texture("images/dialog_bottomright.png");
        return _dlgTopLeft != null && _dlgTopMid != null && _dlgTopRight != null &&
               _dlgCenterLeft != null && _dlgCenterMid != null && _dlgCenterRight != null &&
               _dlgBottomLeft != null && _dlgBottomMid != null && _dlgBottomRight != null;
    }

    private void LayoutPauseDialog()
    {
        // LawnDialog::CalcSize/Resize (1051 LawnDialog.cpp 83-285): 413 wide, tile rows of 54;
        // BUTTONS_YES_NO has two footer stones sharing the footer area in halves.
        var bodyFont = Loc.IsChinese ? Loc.SmallFont ?? _fontDialogBody : _fontDialogBody;
        _pauseBodyLines = WrapDialogLines(_pauseBody, bodyFont, 413 - 86);
        var h = TopHeight + BottomHeight + DialogHeaderOffset; // 254
        h += 24 + (int)MathF.Ceiling(Math.Max(1, _pauseBodyLines.Count) * 27f) + 30;
        var rem = (h - 254) % CenterRowHeight;
        if (rem != 0) h += CenterRowHeight - rem;
        _dialogW = 413;
        _dialogH = h;
        _dialogOrigin = new Vector2(Mathf.FloorToInt((BoardWidth - _dialogW) / 2f), Mathf.FloorToInt((BoardHeight - _dialogH) / 2f));
        var areaX = 31;
        var areaY = _dialogH - 36 - DialogButtonHeight + 2;
        var areaWidth = _dialogW - 46 - 36 + 8;
        var extra = (areaWidth - 10) / 2 - DialogButtonMidWidth - DialogButtonMinWidth + 1;
        if (extra <= 0) extra = 0;
        else if (extra % DialogButtonMidWidth != 0) extra += DialogButtonMidWidth - extra % DialogButtonMidWidth;
        var buttonW = DialogButtonMinWidth + extra;
        _dialogResumeRect = new Rect2(_dialogOrigin.X + areaX, _dialogOrigin.Y + areaY, buttonW, DialogButtonHeight);
        _dialogMainMenuRect = new Rect2(_dialogOrigin.X + areaX + areaWidth - buttonW, _dialogOrigin.Y + areaY, buttonW, DialogButtonHeight);
    }

    private static List<string> WrapDialogLines(string text, MenuFont? font, float maxWidth)
    {
        var result = new List<string>();
        foreach (var paragraph in (text ?? "").Replace("\r", "").Split('\n'))
        {
            var line = paragraph.TrimEnd();
            result.Add(line);
        }
        return result;
    }

    // ---------------------------------------------------------------- root canvas
    public override void _Draw()
    {
        DrawRect(new Rect2(0, 0, BoardWidth, BoardHeight), Colors.Black);
        if (_phase == PhaseEnd)
            DrawFinalCredits(this);
    }

    // 1051 ImageFont FONT_HOUSEOFTERROR16 layer metrics (orig1051/data/HouseofTerror16.txt):
    // Ascent 24, AscentPadding 2, mHeight 32, LineSpacingOffset -11 -> GetLineSpacing() = 21.
    // TodDrawStringWrapped: first baseline = rect.y + (ascent - ascentPadding) = rect.y + 22;
    // every next line adds GetLineSpacing() + format token offset (CREDITS1 +3, CREDITS2 +2).
    private const float CreditBodyAscent = 24f;
    private const float CreditBodyAscentPadding = 2f;
    private const float CreditBodyHeight = 32f;
    private const float CreditBodyLineSpacingOffset = -11f;

    /// <summary>1051 CreditScreen::DrawFinalCredits (CreditScreen.cpp 722-736).</summary>
    private void DrawFinalCredits(CanvasItem canvas)
    {
        var zh = Loc != null && Loc.IsChinese;
        var rawTitle = T("CREDITS_GAMENAME", "PLANTS VS. ZOMBIES");
        var title = CleanCreditTokens(rawTitle);
        // The CN cn_shared LawnStrings CREDITS_ROLES1/NAMES2 are structurally corrupt (ROLES1
        // contains the whole NAMES2 block and NAMES2 is empty). To keep the original two-column
        // 1051 layout truthful and readable in ZH, reuse the validated 1051 EN names/roles
        // blocks while the title/thanks/buttons stay localized.
        var names1Raw = zh ? EnglishCreditString("CREDITS_NAMES1", "") : T("CREDITS_NAMES1", "");
        var roles1Raw = zh ? EnglishCreditString("CREDITS_ROLES1", "") : T("CREDITS_ROLES1", "");
        var names2Raw = zh ? EnglishCreditString("CREDITS_NAMES2", "") : T("CREDITS_NAMES2", "");
        var roles2Raw = zh ? EnglishCreditString("CREDITS_ROLES2", "") : T("CREDITS_ROLES2", "");
        var thanksRaw = T("CREDITS_THANKS", "THANK YOU FOR PLAYING!");

        var names1 = ExtractCreditFormatOffset(names1Raw, out var offset1);
        var roles1 = ExtractCreditFormatOffset(roles1Raw, out _);
        var names2 = ExtractCreditFormatOffset(names2Raw, out var offset2);
        var roles2 = ExtractCreditFormatOffset(roles2Raw, out _);
        var thanks = CleanCreditTokens(thanksRaw);

        var titleFont = zh ? Assets.Font("cn36") ?? Loc.HintFont ?? _fontTitle : _fontTitle ?? _fontBody;
        if (titleFont != null)
        {
            var w = titleFont.Measure(title, 1f);
            DrawBaselineText(canvas, titleFont, title, BoardWidth * 0.5f - w * 0.5f, 60f, 1f, Colors.White);
        }
        var bodyFont = _fontBody;
        var spacing1 = CreditBodyHeight + CreditBodyLineSpacingOffset + offset1;
        var spacing2 = CreditBodyHeight + CreditBodyLineSpacingOffset + offset2;
        DrawWrappedCreditBlock(canvas, roles1, bodyFont, new Rect2(190, 90, 200, 200), true, spacing1);
        DrawWrappedCreditBlock(canvas, names1, bodyFont, new Rect2(405, 90, 200, 200), false, spacing1);
        DrawWrappedCreditBlock(canvas, roles2, bodyFont, new Rect2(30, 280, 300, 250), true, spacing2);
        DrawWrappedCreditBlock(canvas, names2, bodyFont, new Rect2(340, 280, 450, 250), false, spacing2);
        var thanksFont = zh ? Assets.Font("cn24b") ?? Loc.HintFont ?? Assets.Font("cn19") ?? _fontBody : _fontBody;
        if (thanksFont != null)
        {
            var w = thanksFont.Measure(thanks, 1f);
            DrawBaselineText(canvas, thanksFont, thanks, BoardWidth * 0.5f - w * 0.5f, 530f, 1f, Colors.White);
        }
    }

    private Dictionary<string, string>? _englishCreditStrings;
    private string EnglishCreditString(string key, string fallback)
    {
        if (_englishCreditStrings == null)
        {
            _englishCreditStrings = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                var path = System.IO.Path.Combine(Assets.AssetRoot, "text", "LawnStrings_almanac_en.json");
                if (System.IO.File.Exists(path))
                {
                    using var doc = System.Text.Json.JsonDocument.Parse(System.IO.File.ReadAllText(path));
                    foreach (var prop in doc.RootElement.EnumerateObject())
                        if (prop.Value.ValueKind == System.Text.Json.JsonValueKind.String)
                            _englishCreditStrings[prop.Name] = prop.Value.GetString() ?? "";
                }
            }
            catch (Exception e) { GD.PushWarning("CREDITS EN fallback table failed: " + e.Message); }
        }
        return _englishCreditStrings.TryGetValue(key, out var v) && !string.IsNullOrEmpty(v) ? v : fallback;
    }

    private static string ExtractCreditFormatOffset(string text, out int lineSpacingOffset)
    {
        lineSpacingOffset = 0;
        if (string.IsNullOrEmpty(text)) return "";
        var sb = new StringBuilder(text.Length);
        for (var i = 0; i < text.Length; i++)
        {
            if (text[i] == '{')
            {
                var close = text.IndexOf('}', i + 1);
                if (close > i)
                {
                    var token = text.Substring(i + 1, close - i - 1);
                    if (token.Equals("CREDITS1", StringComparison.OrdinalIgnoreCase)) lineSpacingOffset = 3;
                    else if (token.Equals("CREDITS2", StringComparison.OrdinalIgnoreCase)) lineSpacingOffset = 2;
                    i = close;
                    continue;
                }
            }
            sb.Append(text[i]);
        }
        return sb.ToString();
    }

    private static string CleanCreditTokens(string text)
    {
        if (string.IsNullOrEmpty(text)) return "";
        var sb = new StringBuilder(text.Length);
        for (var i = 0; i < text.Length; i++)
        {
            if (text[i] == '{')
            {
                var close = text.IndexOf('}', i + 1);
                if (close > i) { i = close; continue; }
            }
            sb.Append(text[i]);
        }
        return sb.ToString();
    }

    /// <summary>1051 TodDrawStringWrapped: x is the rect left, width the wrap width; right-aligned
    /// blocks right-align each line to the rect right edge. First baseline is rect.y + 22 and
    /// line spacing is the original HouseofTerror16 GetLineSpacing()+format offset.</summary>
    private void DrawWrappedCreditBlock(CanvasItem canvas, string text, MenuFont? font, Rect2 rect, bool rightAlign, float lineSpacing)
    {
        if (font == null || text.Length == 0) return;
        var lines = WrapCreditBlock(text, font, rect.Size.X);
        var y = rect.Position.Y + (CreditBodyAscent - CreditBodyAscentPadding);
        foreach (var line in lines)
        {
            if (line.Length > 0)
            {
                var w = font.Measure(line, 1f);
                var x = rightAlign ? rect.Position.X + rect.Size.X - w : rect.Position.X;
                DrawBaselineText(canvas, font, line, x, y, 1f, Colors.White);
            }
            y += lineSpacing;
        }
    }

    private static List<string> WrapCreditBlock(string text, MenuFont font, float maxWidth)
    {
        var result = new List<string>();
        foreach (var rawLine in text.Replace("\r", "").Split('\n'))
        {
            var line = "";
            foreach (var word in rawLine.Split(' '))
            {
                var candidate = line.Length == 0 ? word : line + " " + word;
                if (font.Measure(candidate, 1f) <= maxWidth || line.Length == 0)
                {
                    line = candidate;
                    continue;
                }
                result.Add(line);
                line = word;
            }
            result.Add(line);
        }
        return result;
    }

    private static void DrawBaselineText(CanvasItem canvas, MenuFont font, string text, float penX, float baseline,
        float scale, Color color)
    {
        if (string.IsNullOrEmpty(text)) return;
        var bounds = font.InkBounds(text, scale);
        font.Draw(canvas, text, new Vector2(penX + bounds.Left, baseline + bounds.Top), scale, color);
    }

    // ---------------------------------------------------------------- post layer: fade/brain/buttons/dialog
    private void DrawPostLayer(CanvasItem canvas)
    {
        if (_phase == PhaseEnd)
        {
            if (ButtonsVisible)
                DrawEndButtons(canvas);
            var alpha = _phaseCounter < EndFadeEndTick
                ? AnimateCurve(EndFadeStartTick, EndFadeEndTick, _phaseCounter, 255, 0, 1)
                : 0;
            if (alpha > 0)
                canvas.DrawRect(new Rect2(0, 0, BoardWidth, BoardHeight), new Color(0, 0, 0, alpha / 255f));
        }
        else
        {
            DrawFogGrid(canvas);
            if (_brainDraw && _brainTexture != null)
                canvas.DrawTexture(_brainTexture, new Vector2(_brainX, _brainY));
        }
        if (_pauseOpen)
            DrawPauseDialog(canvas);
    }

    private void DrawEndButtons(CanvasItem canvas)
    {
        // Replay button: NewLawnButton, Credits_PlayButton.png (59x61) at (10,530,125,65),
        // mTextOffsetX=33 mTextOffsetY=-5, font HouseofTerror16; white normal / gold hover.
        var replayRect = ReplayButtonRect;
        if (_replayArt != null)
        {
            var dst = new Rect2(replayRect.Position + new Vector2(_pressedReplay ? 1f : 0f, 0f),
                new Vector2(_replayArt.GetWidth(), _replayArt.GetHeight()));
            canvas.DrawTextureRect(_replayArt, dst, false, Colors.White);
        }
        var replayLabel = T("CREDITS_REPLAY_BUTTON", "REPLAY");
        var replayFont = Loc.IsChinese ? Assets.Font("cn19") ?? Loc.SmallFont ?? _fontReplayLabel : _fontReplayLabel;
        if (replayFont != null)
        {
            var color = _hoverReplay || _pressedReplay ? CreditGold : Colors.White;
            var w = replayFont.Measure(replayLabel, 1f);
            var x = replayRect.Position.X + 33f + (replayRect.Size.X - w) * 0.5f + (_pressedReplay ? 1f : 0f);
            var y = replayRect.Position.Y + -5f + (replayRect.Size.Y - replayFont.Base / 6f + replayFont.Base - 1f) * 0.5f +
                    (_pressedReplay ? 1f : 0f);
            DrawBaselineText(canvas, replayFont, replayLabel, x, y, 1f, color);
        }

        // Main Menu: LawnStoneButton MakeButton() at (298,554,209,46).
        var mainLabel = T("CREDITS_MAIN_MENU_BUTTON", "MAIN MENU");
        var stoneFont = Loc.IsChinese ? Assets.Font("cn19") ?? Loc.SmallFont ?? _fontStone : _fontStone;
        var stoneHoverFont = Loc.IsChinese ? stoneFont : _fontStoneHover;
        DrawStoneButton(canvas, MainMenuButtonRect, mainLabel, _pressedMainMenu, _hoverMainMenu, stoneFont, stoneHoverFont);
    }

    private void DrawStoneButton(CanvasItem canvas, Rect2 rect, string label, bool pressed, bool hover,
        MenuFont? normalFont, MenuFont? hoverFont)
    {
        var x = rect.Position.X + (pressed ? 1f : 0f);
        var y = rect.Position.Y;
        var left = pressed ? _buttonDownLeft ?? _buttonLeft : _buttonLeft;
        var mid = pressed ? _buttonDownMid ?? _buttonMid : _buttonMid;
        var right = pressed ? _buttonDownRight ?? _buttonRight : _buttonRight;
        if (left != null && mid != null && right != null)
        {
            var repeat = (int)((rect.Size.X - left.GetWidth() - right.GetWidth()) / mid.GetWidth());
            canvas.DrawTexture(left, new Vector2(x, y)); x += left.GetWidth();
            for (var i = 0; i < repeat; i++) { canvas.DrawTexture(mid, new Vector2(x, y)); x += mid.GetWidth(); }
            canvas.DrawTexture(right, new Vector2(x, y));
        }
        else canvas.DrawRect(rect, new Color(0.34f, 0.35f, 0.45f));
        var font = hover || pressed ? hoverFont ?? normalFont : normalFont;
        if (font == null) return;
        var baseline = rect.Position.Y + (pressed ? 1f : 0f) +
                       (rect.Size.Y - font.Base / 6f - 1f + font.Base) / 2f - 4f;
        var penX = rect.Position.X + (pressed ? 1f : 0f) + (rect.Size.X - font.Measure(label, 1f)) * 0.5f + 1f;
        DrawBaselineText(canvas, font, label, penX, baseline, 1f, Colors.White);
    }

    // ---------------------------------------------------------------- PauseCredits dialog
    private void DrawPauseDialog(CanvasItem canvas)
    {
        var origin = _dialogOrigin;
        var w = _dialogW;
        var h = _dialogH;
        if (_dialogTilesLoaded)
        {
            var repeatX = (w - TopRightWidth - TopLeftWidth) / TopMidWidth;
            var repeatY = (h - TopHeight - BottomHeight - DialogHeaderOffset) / CenterRowHeight;
            var tx = origin.X; var ty = origin.Y + DialogHeaderOffset;
            canvas.DrawTexture(_dlgTopLeft, new Vector2(tx, ty)); tx += TopLeftWidth;
            for (var i = 0; i < repeatX; i++) { canvas.DrawTexture(_dlgTopMid, new Vector2(tx, ty)); tx += TopMidWidth; }
            canvas.DrawTexture(_dlgTopRight, new Vector2(tx, ty));
            ty += TopHeight;
            for (var row = 0; row < repeatY; row++)
            {
                tx = origin.X;
                canvas.DrawTexture(_dlgCenterLeft, new Vector2(tx, ty)); tx += TopLeftWidth;
                for (var i = 0; i < repeatX; i++) { canvas.DrawTexture(_dlgCenterMid, new Vector2(tx, ty)); tx += TopMidWidth; }
                canvas.DrawTexture(_dlgCenterRight, new Vector2(tx, ty));
                ty += CenterRowHeight;
            }
            tx = origin.X;
            canvas.DrawTexture(_dlgBottomLeft, new Vector2(tx, ty)); tx += TopLeftWidth;
            for (var i = 0; i < repeatX; i++) { canvas.DrawTexture(_dlgBottomMid, new Vector2(tx, ty)); tx += TopMidWidth; }
            canvas.DrawTexture(_dlgBottomRight, new Vector2(tx, ty));
        }
        else
        {
            canvas.DrawRect(new Rect2(origin, new Vector2(w, h)), new Color(0.16f, 0.17f, 0.24f));
        }

        var headerFont = Loc.IsChinese ? Assets.Font("cn24b") ?? Loc.HintFont ?? _fontDialogHeader : _fontDialogHeader;
        if (headerFont != null)
        {
            var hw = headerFont.Measure(_pauseHeader, 1f);
            var baseline = origin.Y + 35f + DialogHeaderOffset + headerFont.Base;
            DrawBaselineText(canvas, headerFont, _pauseHeader, origin.X + (w - hw) * 0.5f, baseline, 1f, DialogTextColor);
        }
        var bodyFont = Loc.IsChinese ? Loc.SmallFont ?? _fontDialogBody : _fontDialogBody;
        if (bodyFont != null && _pauseBodyLines.Count > 0)
        {
            var top = origin.Y + 35f + DialogHeaderOffset + (headerFont?.LineHeight ?? 24) + 10f;
            var blockH = _pauseBodyLines.Count * 27f;
            var areaH = h - 36 - 24 - (top - origin.Y) - 55;
            top += (areaH - blockH) / 2f - 4f;
            for (var i = 0; i < _pauseBodyLines.Count; i++)
            {
                var line = _pauseBodyLines[i];
                if (line.Length == 0) continue;
                var lw = bodyFont.Measure(line, 1f);
                var penX = origin.X + 38f + (w - 86f - lw) * 0.5f;
                DrawBaselineText(canvas, bodyFont, line, penX, top + i * 27f + bodyFont.Base, 1f, DialogTextColor);
            }
        }

        var dialogButtonFont = Loc.IsChinese ? Assets.Font("cn19") ?? Loc.SmallFont ?? _fontDialogButton : _fontDialogButton;
        var dialogButtonHover = Loc.IsChinese ? dialogButtonFont : _fontDialogButtonHover;
        DrawStoneButton(canvas, _dialogResumeRect, _pauseResumeLabel, _pressedResume, _hoverResume || _pressedResume,
            dialogButtonFont, dialogButtonHover);
        DrawStoneButton(canvas, _dialogMainMenuRect, _pauseMainMenuLabel, _pressedPauseMain, _hoverPauseMain || _pressedPauseMain,
            dialogButtonFont, dialogButtonHover);
    }

    // ---------------------------------------------------------------- 1051 credit particles
    private Texture2D? LoadCreditEffectTexture(string relative)
    {
        if (_creditTextures.TryGetValue(relative, out var cached)) return cached;
        var path = Path.Combine(Assets.AssetRoot, relative.Replace('/', Path.DirectorySeparatorChar));
        Texture2D? texture = null;
        if (File.Exists(path))
        {
            var image = Image.LoadFromFile(path);
            if (image != null && !image.IsEmpty()) texture = ImageTexture.CreateFromImage(image);
        }
        _creditTextures[relative] = texture;
        return texture;
    }

    /// <summary>PopCap image-pair loader: RGB from <paramref name="rgbRel"/>, alpha from the
    /// underscore companion mask (luminance R). Used for IMAGE_FOG (1680x190, 8x210 cels).</summary>
    private Texture2D? LoadCreditEffectTextureMasked(string rgbRel, string alphaRel)
    {
        var key = "masked:" + rgbRel;
        if (_creditTextures.TryGetValue(key, out var cached)) return cached;
        Texture2D? texture = null;
        var rgbPath = Path.Combine(Assets.AssetRoot, rgbRel.Replace('/', Path.DirectorySeparatorChar));
        var alphaPath = Path.Combine(Assets.AssetRoot, alphaRel.Replace('/', Path.DirectorySeparatorChar));
        if (File.Exists(rgbPath) && File.Exists(alphaPath))
        {
            var rgbImage = Image.LoadFromFile(rgbPath);
            var alphaImage = Image.LoadFromFile(alphaPath);
            if (rgbImage != null && alphaImage != null && rgbImage.GetWidth() == alphaImage.GetWidth() &&
                rgbImage.GetHeight() == alphaImage.GetHeight())
            {
                if (rgbImage.IsCompressed()) rgbImage.Decompress();
                if (alphaImage.IsCompressed()) alphaImage.Decompress();
                if (rgbImage.GetFormat() != Image.Format.Rgb8) rgbImage.Convert(Image.Format.Rgb8);
                if (alphaImage.GetFormat() != Image.Format.Rgb8) alphaImage.Convert(Image.Format.Rgb8);
                var rgb = rgbImage.GetData();
                var alpha = alphaImage.GetData();
                var rgba = new byte[rgbImage.GetWidth() * rgbImage.GetHeight() * 4];
                var count = rgbImage.GetWidth() * rgbImage.GetHeight();
                for (var i = 0; i < count; i++)
                {
                    rgba[i * 4 + 0] = rgb[i * 3 + 0];
                    rgba[i * 4 + 1] = rgb[i * 3 + 1];
                    rgba[i * 4 + 2] = rgb[i * 3 + 2];
                    rgba[i * 4 + 3] = alpha[i * 3 + 0];
                }
                var composed = Image.CreateFromData(rgbImage.GetWidth(), rgbImage.GetHeight(), false, Image.Format.Rgba8, rgba);
                texture = ImageTexture.CreateFromImage(composed);
            }
        }
        _creditTextures[key] = texture;
        return texture;
    }

    /// <summary>1051 PARTICLE_CREDIT_STROBE: FullScreen=512 emitter is a FillRect(0,0,800,600)
    /// white alpha .5 for ParticleDuration 6 updates (ParticleEffectState skips flag-512 emitters).</summary>
    private void DrawCreditEffects(CanvasItem canvas)
    {
        if (_creditStrobeTicks.Count == 0) return;
        var color = new Color(1f, 1f, 1f, 0.5f);
        foreach (var _ in _creditStrobeTicks)
            canvas.DrawRect(new Rect2(0, 0, BoardWidth, BoardHeight), color);
    }
}
