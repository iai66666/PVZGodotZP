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
    private float _pauseHeaderBaselineRel;
    private float _pauseBodyBaselineRel;
    private float _pauseBodyLineSpacing = 24f;
    private float _pauseBodyXRel = 38f;
    private float _pauseBodyWidth = 327f;
    private float _pauseHeaderHeight = 36f;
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
        // 1051 LawnDialog::CalcSize(0,0), LawnDialog.cpp 83-139 + ctor 16-57:
        //   width  = round_up(82 + headerWidth, 93) then +93 when dialog lines exist
        //            (the +93 is added after the rounding; with the DwarvenTodcraft24 header
        //            "CREDITS PAUSED" the real width is 506, not 413)
        //   height = 35+36+45 + (headerHeight+10) + wrappedBodyHeight+30 + 24 buttonHeight,
        //            min 97+112+45, then rounded up to a 54px center tile.
        // v1.0.27 (B31): reference s_credits_pause.png CN —— title ink y235..256 x270..506
        // (237px), line1 y272..284 x329..451, line2 y320..332 x266..523; title/line gap 48 =
        // 2x24 (1051 LawnDialog Dw15 line spacing). Our cn24b is font2 doubled with the
        // pipeline's 26px advance (2x13); the CN_V2 24px header face advances 24px -> scale
        // 24/26 = 0.923 yields the captured 237px-wide/22px-tall title. Body face = cn13
        // (9 chars "点击回到制作名单。" 123px ≈ cn13 126; 18 chars line2 258 ≈ cn13 252; ink 13px),
        // NOT cn15 (144/288, ink 15). Same 1051 CalcSize/insets/header formulas as EN; CN body
        // line spacing stays 1051 Dw15's 24 (not cn13's 19 line box).
        var zhPause = Loc.IsChinese;
        var headerScale = zhPause ? 24f / 26f : 1f;
        var headerFont = Loc.IsChinese ? Assets.Font("cn24b") ?? Loc.HintFont ?? _fontDialogHeader : _fontDialogHeader;
        var bodyFont = Loc.IsChinese ? Assets.Font("cn13") ?? Loc.SmallFont ?? _fontDialogBody : _fontDialogBody;
        var headerWidth = headerFont != null ? headerFont.Measure(_pauseHeader, headerScale) : 0f;
        var w = 82 + (int)MathF.Ceiling(headerWidth);
        const int imageWidth = TopLeftWidth + TopRightWidth + TopMidWidth; // 320
        if (w <= imageWidth) w = imageWidth;
        else
        {
            var extraW = (w - imageWidth) % TopMidWidth;
            if (extraW != 0) w += TopMidWidth - extraW;
        }
        w += TopMidWidth; // lines present -> aWidth += aTopMidWidth
        var basicWidth = w - 36 - 46 - 4;
        _pauseBodyLines = WrapDialogLines(_pauseBody, bodyFont, basicWidth);
        var headerH = zhPause ? 22 : (headerFont?.LineHeight ?? HeaderFontHeight);
        var bodyLineH = zhPause ? 24 : (bodyFont?.LineHeight ?? 24);
        var bodyAscent = bodyFont?.Base ?? 18;
        var bodyDescent = Math.Max(0, (bodyFont?.LineHeight ?? 24) - bodyAscent);
        var lineCount = Math.Max(1, _pauseBodyLines.Count);
        var wrappedHeight = bodyDescent + bodyAscent + (lineCount - 1) * bodyLineH;
        // Content insets are 35 top + 36 bottom (LawnDialog ctor line 32), NOT the 97/112
        // tile image heights (those only form the 254px minimum below).
        var h = 35 + 36 + DialogHeaderOffset + headerH + 10 + (int)MathF.Ceiling(wrappedHeight) + 30 + 24;
        const int minHeight = 97 + 112 + DialogHeaderOffset; // 254
        if (h < minHeight) h = minHeight;
        else
        {
            var extraH = (h - minHeight) % CenterRowHeight;
            if (extraH != 0) h += CenterRowHeight - extraH;
        }
        _dialogW = w;
        _dialogH = h;
        _dialogOrigin = new Vector2(Mathf.FloorToInt((BoardWidth - _dialogW) / 2f), Mathf.FloorToInt((BoardHeight - _dialogH) / 2f));
        _pauseHeaderHeight = headerH;
        // CN: header baseline rel = 35+45+29 -> abs y=255, scaled cn24b ink y235..256 (实拍).
        _pauseHeaderBaselineRel = 35 + DialogHeaderOffset + (zhPause ? 27f : (headerFont?.Base ?? headerH));
        var bodyTopRel = 35 + DialogHeaderOffset + headerH + 10;
        var linesAreaHeight = h - 36 - 24 - bodyTopRel - 55;
        var rectY = bodyTopRel + (linesAreaHeight - wrappedHeight) / 2;
        _pauseBodyBaselineRel = rectY + bodyAscent + (zhPause ? 3f : 0f); // CN ink top 272/320 (实拍)
        _pauseBodyLineSpacing = bodyLineH;
        _pauseBodyXRel = 38f;
        _pauseBodyWidth = w - 86f;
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

    private const int HeaderFontHeight = 36;

    /// <summary>LawnDialog body: explicit newlines split paragraphs and each paragraph is
    /// character-wrapped at the 1051 basic width (width - 36 - 46 - 4). The previous port split
    /// only on newlines even though it accepted a maxWidth argument, so long CJK lines overflowed
    /// the dialog.</summary>
    private static List<string> WrapDialogLines(string text, MenuFont? font, float maxWidth)
    {
        var result = new List<string>();
        foreach (var rawParagraph in (text ?? "").Replace("\r", "").Split('\n'))
        {
            var paragraph = rawParagraph.TrimEnd();
            if (paragraph.Length == 0) { result.Add(""); continue; }
            if (font == null || maxWidth <= 0f) { result.Add(paragraph); continue; }
            var pos = 0;
            while (pos < paragraph.Length)
            {
                while (pos < paragraph.Length && paragraph[pos] == ' ') pos++;
                if (pos >= paragraph.Length) break;
                var end = pos;
                var width = 0f;
                var previous = -1;
                var lastSpace = -1;
                while (end < paragraph.Length)
                {
                    var ch = paragraph[end];
                    int advance;
                    if (font.TryGetGlyph(ch, out var glyph))
                    {
                        advance = glyph.XAdvance + (previous >= 0 ? font.GetKerning(previous, ch) : 0);
                    }
                    else
                    {
                        advance = 0;
                    }
                    if (width + advance > maxWidth && end > pos)
                    {
                        if (lastSpace > pos) end = lastSpace;
                        break;
                    }
                    width += advance;
                    if (ch == ' ') lastSpace = end;
                    previous = ch;
                    end++;
                }
                var line = paragraph[pos..end].TrimEnd();
                result.Add(line);
                pos = end;
                if (pos < paragraph.Length && paragraph[pos] == ' ') pos++;
            }
            if (result.Count == 0 || result[^1].Length == 0) result.Add("");
        }
        return result;
    }

    // ---------------------------------------------------------------- root canvas
    /// <summary>v1.0.26 true 16:9: the original 800x600 CreditScreen stays centered inside the
    /// project content root (LevelScene positions that root at the widescreen offset, content
    /// overflow enabled). Full-screen layers - black base, strobe, END fade - cover the complete
    /// local visible span (-offsetX..800+offsetX). There is no black pillarbox: the MV's own wide
    /// 1400x600 backgrounds extend into those side bands exactly like LevelScene's lawn art.
    /// Genuinely black 1051 segments (spotlight opening, the ZombiesWon card, the END card) stay
    /// naturally black because nothing is painted there.</summary>
    private Rect2 VisibleLocalRect()
    {
        var viewport = GetViewport();
        var visible = viewport != null ? viewport.GetVisibleRect().Size : new Vector2(BoardWidth, BoardHeight);
        var offset = WidescreenLayout.ContentOffset(visible);
        return new Rect2(-offset.X, -offset.Y, visible.X, visible.Y);
    }

    public override void _Draw()
    {
        // 4:3: exactly the original 800x600 black fill. 16:9: full visible span black base; the
        // MV's 1400-wide background art (and the stage sprites) draw over the side bands.
        DrawRect(VisibleLocalRect(), Colors.Black);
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
        // 1051 CreditScreen::DrawFinalCredits 722-736 uses the same five keys for every locale.
        // The Chinese cn_shared table is NOT corrupt in the source text: its line " [CREDITS_NAMES2]"
        // has a leading space, which the 1051 TodStringFile parser (strchr('[') name lookup)
        // accepts. Only the port's JSON exporter keyed on line-start brackets and swallowed that
        // key into CREDITS_ROLES1. Parse the shipped CN text with the original delimiter rules
        // here, so CN END shows the real Chinese roles/names instead of the English fallback.
        var rawTitle = zh ? ChineseCreditString("CREDITS_GAMENAME", T("CREDITS_GAMENAME", "植物大战僵尸")) : T("CREDITS_GAMENAME", "PLANTS VS. ZOMBIES");
        var title = CleanCreditTokens(rawTitle);
        var names1Raw = zh ? ChineseCreditString("CREDITS_NAMES1", "") : T("CREDITS_NAMES1", "");
        var roles1Raw = zh ? ChineseCreditString("CREDITS_ROLES1", "") : T("CREDITS_ROLES1", "");
        var names2Raw = zh ? ChineseCreditString("CREDITS_NAMES2", "") : T("CREDITS_NAMES2", "");
        var roles2Raw = zh ? ChineseCreditString("CREDITS_ROLES2", "") : T("CREDITS_ROLES2", "");
        var thanksRaw = zh ? ChineseCreditString("CREDITS_THANKS", T("CREDITS_THANKS", "谢谢参与游戏")) : T("CREDITS_THANKS", "THANK YOU FOR PLAYING!");

        var names1 = ExtractCreditFormatOffset(names1Raw, out var offset1);
        var roles1 = ExtractCreditFormatOffset(roles1Raw, out _);
        var names2 = ExtractCreditFormatOffset(names2Raw, out var offset2);
        var roles2 = ExtractCreditFormatOffset(roles2Raw, out _);
        var thanks = CleanCreditTokens(thanksRaw);

        var titleFont = zh ? Assets.Font("cn36") ?? Loc.HintFont ?? _fontTitle : _fontTitle ?? _fontBody;
        if (titleFont != null)
        {
            // v1.0.27 (B30): reference f09740 CN END title ink = x318..480 (w163) y39..64 (h26)
            // vs cn36 at scale 1 = x290..504 (w215) y31..63 (h33): the CN_V2 build maps
            // FONT_HOUSEOFTERROR28 to the CN header face drawn at the 28px size, i.e. cn36
            // (36px) at 28/36*(163/215 correction) = 0.758 with the baseline 63.4 so the ink
            // box matches the capture (y39..64, w163).  EN keeps HouseofTerror28 @60.
            var titleScale = zh ? 0.758f : 1f;
            var titleBaseline = zh ? 63.4f : 60f;
            var w = titleFont.Measure(title, titleScale);
            DrawBaselineText(canvas, titleFont, title, BoardWidth * 0.5f - w * 0.5f, titleBaseline, titleScale, Colors.White);
        }
        if (zh)
        {
            // v1.0.27 (B30): CN END 最终名单按 1051 DrawFinalCredits (CreditScreen.cpp 722-736)
            // 原布局直画 —— 不再有 CN 专用左扩 rect / fitOverlongLines / 缩放 / 换行重排：
            //   roles1 (190,90,200,200) 右对齐 to 390; names1 (405,90,200,200) 左对齐;
            //   roles2 (30,280,300,250) 右对齐 to 330; names2 (340,280,450,250) 左对齐。
            // 字符串用 CN LawnStrings 原文（ChineseCreditString，按 1051 TodStringFile 规则解析
            // 带前导空格的 [CREDITS_NAMES2]）：roles1 6 行 / names1 7 行 / roles2 8 行 /
            // names2 9 行；长行（如 "WRITING  背景设计/界面设计/脚本" 与 roles2 的中文尾行）
            // 在 1051 的按空格 word-wrap 下不拆词、直接越出 rect 左侧被屏幕裁切 —— 保持原样。
            // 字体：FONT_HOUSEOFTERROR16 的 CN 替换字面 = cn15（实测 names2 "SUKHBIR SIDHU"
            // 128px ≈ cn15 129；names1 "LAURA SHIGIHARA" 154 ≈ cn15 154；正文 ink 高 12-15）。
            // 行距：1051 HouseofTerror16 GetLineSpacing = 32-11 = 21 + {CREDITS1}=3 / {CREDITS2}=2
            // -> 24 / 23；首 baseline 使 ink top 与实拍一致：block1 y95（base offset 17）、
            // block2 y289（offset 21）。thanks 与正文同字体（1051 735），ink top 510 -> baseline 522。
            // v1.0.27 (B30 rework, v103 终验 96fc89f): cn15 was too small/thin — reference
            // f09740 END body ink rows are 16..19px tall and bold, thanks ink 106x16 thick,
            // whole-screen white-pixel count 17474 (cn15 gave 10577). cn19 is the CN 19px
            // antialiased face (bold strokes); drawn at 0.88 it gives CN ink ~16px, Latin
            // caps ~12px, thanks 110x16 — matching the captured sizes/weight. Same 1051 rects,
            // no wrap, no fit; only the face + uniform 0.88 scale + baselines change.
            var bodyFont = Assets.Font("cn19") ?? Assets.Font("cn15") ?? Loc.SmallFont ?? _fontBody; /* B30b: cn19 x0.86 */
            const float bodyScale = 0.86f;
            DrawWrappedCreditBlock(canvas, roles1, bodyFont, new Rect2(190, 90, 200, 200), true, 24f, 18.5f,
                breakLongTokens: false, fitOverlongLines: false, wrapAtWidth: false, glyphScale: bodyScale);
            DrawWrappedCreditBlock(canvas, names1, bodyFont, new Rect2(405, 90, 200, 200), false, 24f, 18.5f,
                breakLongTokens: false, fitOverlongLines: false, wrapAtWidth: false, glyphScale: bodyScale);
            DrawWrappedCreditBlock(canvas, roles2, bodyFont, new Rect2(30, 280, 300, 250), true, 23f, 21.5f,
                breakLongTokens: false, fitOverlongLines: false, wrapAtWidth: false, glyphScale: bodyScale);
            DrawWrappedCreditBlock(canvas, names2, bodyFont, new Rect2(340, 280, 450, 250), false, 23f, 21.5f,
                breakLongTokens: false, fitOverlongLines: false, wrapAtWidth: false, glyphScale: bodyScale);
            if (bodyFont != null)
            {
                var tw = bodyFont.Measure(thanks, bodyScale);
                DrawBaselineText(canvas, bodyFont, thanks, BoardWidth * 0.5f - tw * 0.5f - 2f, 529f, bodyScale, Colors.White);
            }
            return;
        }
        var bodyFontEn = _fontBody;
        var bodyBaseSpacing = 32 - 11; // FONT_HOUSEOFTERROR16 32+(-11)
        var firstBaselineOffset = 22f;      // ascent(24)-ascentPadding(2)
        var spacing1 = bodyBaseSpacing + offset1;
        var spacing2 = bodyBaseSpacing + offset2;
        var roles1Rect = new Rect2(190, 90, 200, 200);
        var roles2Rect = new Rect2(30, 280, 300, 250);
        DrawWrappedCreditBlock(canvas, roles1, bodyFontEn, roles1Rect, true, spacing1, firstBaselineOffset);
        DrawWrappedCreditBlock(canvas, names1, bodyFontEn, new Rect2(405, 90, 200, 200), false, spacing1, firstBaselineOffset);
        DrawWrappedCreditBlock(canvas, roles2, bodyFontEn, roles2Rect, true, spacing2, firstBaselineOffset);
        DrawWrappedCreditBlock(canvas, names2, bodyFontEn, new Rect2(340, 280, 450, 250), false, spacing2, firstBaselineOffset);
        var thanksFont = _fontBody;
        if (thanksFont != null)
        {
            var w = thanksFont.Measure(thanks, 1f);
            DrawBaselineText(canvas, thanksFont, thanks, BoardWidth * 0.5f - w * 0.5f, 530f, 1f, Colors.White);
        }
    }

    private Dictionary<string, string>? _chineseCreditRawStrings;

    /// <summary>Read CREDITS_* values with 1051 TodStringFile rules: a name starts at the next
    /// '[' anywhere, a value runs to the next '[' (trimmed, CR removed), so a line-leading space
    /// before a name does not hide the key and the value never swallows the next block.</summary>
    private string ChineseCreditString(string key, string fallback)
    {
        if (_chineseCreditRawStrings == null)
        {
            _chineseCreditRawStrings = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                var path = Path.Combine(Assets.AssetRoot, "locale", "cn_shared", "strings", "LawnStrings.utf8.txt");
                if (File.Exists(path))
                {
                    var text = File.ReadAllText(path).Replace("\r", "").TrimStart('\uFEFF');
                    var ptr = 0;
                    while (ptr < text.Length)
                    {
                        var open = text.IndexOf('[', ptr);
                        if (open < 0) break;
                        var close = text.IndexOf(']', open + 1);
                        if (close < 0) break;
                        var name = text.Substring(open + 1, close - open - 1).Trim().ToUpperInvariant();
                        var valueStart = close + 1;
                        var next = text.IndexOf('[', valueStart);
                        var end = next < 0 ? text.Length : next;
                        var value = text.Substring(valueStart, end - valueStart).Trim();
                        if (name.Length > 0 && !_chineseCreditRawStrings.ContainsKey(name))
                            _chineseCreditRawStrings[name] = value;
                        ptr = end;
                    }
                }
            }
            catch (Exception e) { GD.PushWarning("CREDITS CN raw table failed: " + e.Message); }
        }
        return _chineseCreditRawStrings.TryGetValue(key, out var v) && !string.IsNullOrEmpty(v) ? v : fallback;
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
    private void DrawWrappedCreditBlock(CanvasItem canvas, string text, MenuFont? font, Rect2 rect, bool rightAlign,
        float lineSpacing, float firstBaselineOffset = 22f, bool breakLongTokens = true, bool fitOverlongLines = false,
        bool wrapAtWidth = true, float glyphScale = 1f)
    {
        if (font == null || text.Length == 0) return;
        // v1.0.27 (B30): 1051 CN END draws each \n line as-is; no CN line wraps (reference:
        // "WRITING  背景设计/界面设计/脚本" is one overflowing right-aligned line ending at 390,
        // roles2 "工作室监督；…" overflows left to x<0 and is clipped, "POPCAP BETA TESTERSPOPCAP
        // 测试员" runs past x=660). wrapAtWidth=false keeps every authored line whole.
        var lines = wrapAtWidth ? WrapCreditBlock(text, font, rect.Size.X, breakLongTokens)
            : text.Replace("\r", "").Split('\n').ToList();
        var y = rect.Position.Y + firstBaselineOffset;
        foreach (var line in lines)
        {
            if (line.Length > 0)
            {
                var w = font.Measure(line, glyphScale);
                // F-01 CN: the 15px substitute face measures the last Chinese roles2 line at
                // 336px inside the original 300px column. Fit that single line to the column
                // instead of wrapping (would change 8 roles rows to 9) or overlapping names2.
                // v1.0.27 (B30b): CN END no longer uses this fit (fitOverlongLines=false).
                var scale = fitOverlongLines && w > rect.Size.X && w > 0f ? rect.Size.X / w : glyphScale;
                var drawnW = w * (fitOverlongLines && w > rect.Size.X && w > 0f ? scale / glyphScale : 1f);
                var x = rightAlign ? rect.Position.X + rect.Size.X - drawnW : rect.Position.X;
                DrawBaselineText(canvas, font, line, x, y, scale, Colors.White);
            }
            y += lineSpacing;
        }
    }

    private static List<string> WrapCreditBlock(string text, MenuFont font, float maxWidth, bool breakLongTokens = true)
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
            // 1051 TodDrawStringWrapped breaks a single word that exceeds the rect at the
            // current character (the old word-split only overflowed the column). Apply it to
            // the accumulated line as well so a long CJK role never runs off-screen.
            if (breakLongTokens && font.Measure(line, 1f) > maxWidth)
            {
                var chunk = "";
                foreach (var ch in line)
                {
                    var candidate = chunk + ch;
                    if (chunk.Length > 0 && font.Measure(candidate, 1f) > maxWidth)
                    {
                        result.Add(chunk.TrimEnd());
                        chunk = ch.ToString();
                    }
                    else chunk = candidate;
                }
                line = chunk;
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
                canvas.DrawRect(VisibleLocalRect(), new Color(0, 0, 0, alpha / 255f));
        }
        // Fog and brain are no longer painted here: the 1051 order is particles -> fog ->
        // second group3 -> brain and they live inside the stage layer sequence.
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
            // 1051 NewLawnButton::Draw: mTranslateX/Y=1 (MakeNewButton) and the pressed branch
            // moves the image by (mTranslateX, mTranslateY) = (+1,+1).
            var dst = new Rect2(replayRect.Position + new Vector2(_pressedReplay ? 1f : 0f, _pressedReplay ? 1f : 0f),
                new Vector2(_replayArt.GetWidth(), _replayArt.GetHeight()));
            canvas.DrawTextureRect(_replayArt, dst, false, Colors.White);
        }
        var replayLabel = T("CREDITS_REPLAY_BUTTON", "REPLAY");
        // v1.0.27 (B32): CN_V2 的 NewLawnButton FONT_HOUSEOFTERROR16 标签实拍 "重播" ink
        // x83..115 (33px) y553..567 (15px) = cn15（advance 32，ink 高 15；cn19 是 42px 宽/17高）。
        // 位置仍用 1051 NewLawnButton::Draw 317-333 的居中公式，但 CN 标签实拍比 EN 的
        // cn19 结果左移 8px（x83 vs 91）；颜色：reference §3.6 在未悬停的 f09740 上取色为金
        // ≈(205,156,48)（CN_V2 的 normal 为金），hover 用 1051 CreditScreen.cpp 333 的
        // COLOR_LABEL_HILITE (213,159,43)；EN 保持 1051 332 白 / 333 金不变。
        // v1.0.27 (B32): reference §3.6 CN "重播" gold ink bbox x83..115 (w33) y553..567 (h15).
        // cn19 native = 36x17 (older port), cn15 = 27x11 (too small); cn19 at 0.90 gives
        // 32.4x15.3 = the captured 33x15. 1051 NewLawnButton::Draw 317-333 centering is kept;
        // CN pen shift -7px / baseline +1.5px aligns the ink bbox to (83,553). Colour: the
        // un-hovered CN_V2 END capture is gold (205,156,48); hover uses 1051 line 333
        // (213,159,43). EN stays 1051 332 White / 333 Gold.
        var replayFont = Loc.IsChinese ? Assets.Font("cn19") ?? Assets.Font("cn15") ?? Loc.SmallFont ?? _fontReplayLabel : _fontReplayLabel;
        var replayScale = Loc.IsChinese ? 0.90f : 1f;
        if (replayFont != null)
        {
            var color = Loc.IsChinese
                ? (_hoverReplay || _pressedReplay ? new Color(213f / 255f, 159f / 255f, 43f / 255f) : new Color(205f / 255f, 156f / 255f, 48f / 255f))
                : (_hoverReplay || _pressedReplay ? CreditGold : Colors.White);
            var w = replayFont.Measure(replayLabel, replayScale);
            var cnShift = Loc.IsChinese ? -7f : 0f;
            var x = replayRect.Position.X + 33f + cnShift + (replayRect.Size.X - w) * 0.5f + 1f + (_pressedReplay ? 1f : 0f);
            var y = replayRect.Position.Y + -5f + 1f + (replayRect.Size.Y - replayFont.Base / 6f + replayFont.Base - 1f) * 0.5f +
                    (_pressedReplay ? 1f : 0f) + (Loc.IsChinese ? 1.5f : 0f);
            DrawBaselineText(canvas, replayFont, replayLabel, x, y, replayScale, color);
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
        // v1.0.27 (CN stone buttons): original DrawStoneButton sets FONT_DWARVENTODCRAFT18
        // GREEN/BRIGHTGREENINSET with Color::White. The slice PNGs bake green glyphs only for
        // the EN font; the CN build maps those font ids to the plain cn19 face, so CN must
        // paint the glyphs itself: normal Color(0,214,0), hover/down Color(0,255,0), black
        // Inset shadow at (-2,-1), per-character width-1 spacing, cell top = y+9 (+1 when down).
        // Previously this branch passed cn19 + Colors.White, so CN MAIN MENU / pause buttons
        // rendered white instead of green.
        if (Loc.IsChinese)
        {
            var cnFont = normalFont ?? Assets.Font("cn19") ?? Loc.SmallFont;
            if (cnFont == null) return;
            var fill = hover || pressed ? new Color(0f, 1f, 0f) : new Color(0f, 214f / 255f, 0f);
            var nativeWidth = 0f;
            foreach (var character in label)
                nativeWidth += Math.Max(1f, cnFont.Measure(character.ToString(), 1f) - 1f);
            var cnPenX = rect.Position.X + (pressed ? 1f : 0f) + (rect.Size.X - nativeWidth) * 0.5f + 1f;
            var cellTop = rect.Position.Y + 9f + (pressed ? 1f : 0f);
            StoneButtonArt.DrawCnGlyphPass(canvas, cnFont, label, cnPenX - 2f, cellTop - 1f, Colors.Black);
            StoneButtonArt.DrawCnGlyphPass(canvas, cnFont, label, cnPenX, cellTop, fill);
            return;
        }
        var font = hover || pressed ? hoverFont ?? normalFont : normalFont;
        if (font == null) return;
        var baseline = rect.Position.Y + (pressed ? 1f : 0f) +
                       (rect.Size.Y - font.Base / 6f - 1f + font.Base) / 2f - 4f;
        // 1051 DrawStoneButton 43-47 ALWAYS centres with the normal green-inset font width,
        // even while the highlight face (bright green inset) is used to draw.
        var measureFont = normalFont ?? font;
        var penX = rect.Position.X + (pressed ? 1f : 0f) + (rect.Size.X - measureFont.Measure(label, 1f)) * 0.5f + 1f;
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
        var headerScale = Loc.IsChinese ? 24f / 26f : 1f;
        if (headerFont != null)
        {
            var hw = headerFont.Measure(_pauseHeader, headerScale);
            var baseline = origin.Y + _pauseHeaderBaselineRel;
            // reference CN pause title centre x=388 (ink 270..506), 10px left of the dialog centre.
            DrawBaselineText(canvas, headerFont, _pauseHeader, origin.X + (w - hw) * 0.5f - (Loc.IsChinese ? 10f : 0f), baseline, headerScale, DialogTextColor);
        }
        var bodyFont = Loc.IsChinese ? Assets.Font("cn13") ?? Loc.SmallFont ?? _fontDialogBody : _fontDialogBody;
        if (bodyFont != null && _pauseBodyLines.Count > 0)
        {
            for (var i = 0; i < _pauseBodyLines.Count; i++)
            {
                var line = _pauseBodyLines[i];
                if (line.Length == 0) continue;
                var lw = bodyFont.Measure(line, 1f);
                // LawnDialog::Draw 364-376: centered in the (38, width-86) rect, baseline at
                // rect.y + (ascent - ascentPadding), +lineSpacing per wrapped line.
                var penX = origin.X + _pauseBodyXRel + (_pauseBodyWidth - lw) * 0.5f;
                DrawBaselineText(canvas, bodyFont, line, penX,
                    origin.Y + _pauseBodyBaselineRel + i * _pauseBodyLineSpacing, 1f, DialogTextColor);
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
        // 1051 PARTICLE_CREDIT_STROBE FullScreen emitter: white alpha .5 for 6 updates. v1.0.26:
        // true 16:9 has no pillarbox bars, so the full-screen flash covers the complete visible
        // span (the 1051 FullScreen particle is a screen-space white overlay, not 800-wide art).
        // The 4:3 800x600 case is unchanged.
        var color = new Color(1f, 1f, 1f, 0.5f);
        foreach (var ticks in _creditStrobeTicks)
        {
            // Fresh entries (7) were spawned later in this same tick (1051 AddTodParticle is
            // after EffectSystem::Update): first visible fill is the next tick. 6..1 draw.
            if (ticks > 6) continue;
            canvas.DrawRect(VisibleLocalRect(), color);
        }
    }
}
