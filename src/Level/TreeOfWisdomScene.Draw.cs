using System;
using System.Collections.Generic;
using System.Globalization;
using Godot;
using PVZGodotZP.Core;
using PVZGodotZP.UI;
using PVZGodotZP.UI.Menus;

namespace PVZGodotZP.Level;

// TreeOfWisdomScene drawing: background (root _Draw), then the HUD layer (bubble text, height
// text, toolbar, shop/menu buttons, cursor). The reanimation players live between them in
// _world so the draw order is: bg -> clouds -> tree -> [hover] -> grass -> overlay -> [hover].
public partial class TreeOfWisdomScene
{
    private static readonly Color CnGreen = new(0f, 214f / 255f, 0f, 1f);
    private static readonly Color CnGreenHover = new(0f, 1f, 0f, 1f);

    // CN supplement (v1.0.24 i18n audit): the CN LawnStrings table has no
    // TREE_OF_WISDOM_101 row (the original CN V2 line is truncated/corrupted), so a
    // Chinese bubble at height >= 5 could fall through to the English table. Keep the
    // line localized in CN. This is our translation, not an original CN row.
    private static readonly Dictionary<string, string> CnSupplement = new(StringComparer.OrdinalIgnoreCase)
    {
        ["TREE_OF_WISDOM_101"] = "嗯，我确实需要一些\n美味的肥料！",
    };

    private float HalfWidth => WidescreenLayout.ContentOffset(WidescreenLayout.VisibleSize(this)).X;

    public override void _Draw()
    {
        var half = HalfWidth;
        var bg = _defTree?.GetTexture("IMAGE_REANIM_TREE_BG")?.Texture;
        if (bg != null)
        {
            // The bg track is a single static 800x600 image (track 'bg', frame 0, no transforms).
            // Draw it first (Challenge.cpp:5312 comment '绘制背景') with the standard Zen mirrored
            // mirrored wide wings (ZenBackdropDraw) so 16:9 fills without cropping the tree.
            ZenBackdropDraw.Draw(this, bg, half);
        }
        else
        {
            DrawRect(new Rect2(-half, 0f, WorldWidth + 2f * half, WorldHeight), new Color(0.12f, 0.18f, 0.09f));
        }
        if (_assetProblem.Length > 0)
        {
            DrawRect(new Rect2(-half, 0f, WorldWidth + 2f * half, WorldHeight), new Color(0f, 0f, 0f, 0.8f));
            DrawString(ThemeDB.FallbackFont, new Vector2(40f, 80f), "Tree of Wisdom asset error: " + _assetProblem,
                HorizontalAlignment.Left, -1, 16, Colors.White);
        }
    }

    // ------------------------------------------------------------------ HUD
    private void DrawHud(CanvasItem canvas)
    {
        if (_runtime == null || _assetProblem.Length > 0) return;
        DrawBubble(canvas);
        DrawHeightText(canvas);
        DrawToolbar(canvas);
        DrawCursor(canvas);
    }

    private string TowString(string key)
    {
        if (_strings != null && _strings.TryGet(key, out var value) && !string.IsNullOrEmpty(value)) return value;
        if (_chinese && CnSupplement.TryGetValue(key, out var cn) && !string.IsNullOrEmpty(cn)) return cn;
        if (_englishStrings != null && _englishStrings.TryGet(key, out var en) && !string.IsNullOrEmpty(en)) return en;
        return key;
    }

    private static string Sanitize(string text)
    {
        if (string.IsNullOrEmpty(text)) return string.Empty;
        var builder = new System.Text.StringBuilder(text.Length);
        foreach (var ch in text.Replace("\r", string.Empty))
        {
            if (ch == '\n' || ch == '\t' || ch >= ' ') builder.Append(ch);
        }
        return builder.ToString();
    }

    private bool UsesCnDialogStyle => _chinese && string.Equals(_fontBubble?.Name, CnV2FontText.DialogFontName, StringComparison.OrdinalIgnoreCase);

    /// <summary>Challenge::TreeOfWisdomDraw: bubble only in GIVE_WISDOM / BABBLING; image
    /// Store_SpeechBubble2 at the three height anchors; text rect +25,+6 233x144, black,
    /// FONT_BRIANNETOD16, DS_ALIGN_CENTER_VERTICAL_MIDDLE wrapped.</summary>
    private void DrawBubble(CanvasItem canvas)
    {
        if (_runtime.State != TreeOfWisdomState.Babbling && _runtime.State != TreeOfWisdomState.GiveWisdom) return;
        var point = TreeOfWisdomRules.BubblePosition(_runtime.Height);
        if (_texBubble != null) canvas.DrawTexture(_texBubble, new Vector2(point.X, point.Y));
        var text = Sanitize(TowString(TreeOfWisdomRules.TalkKey(_runtime.TalkIndex)));
        DrawWrappedBubbleText(canvas, text, TreeOfWisdomRules.BubbleTextRect(_runtime.Height));
    }

    private void DrawWrappedBubbleText(CanvasItem canvas, string text, TreeOfWisdomRect rect)
    {
        var font = _fontBubble;
        if (font == null || string.IsNullOrEmpty(text)) return;
        var cnV2 = UsesCnDialogStyle;
        var scale = cnV2 ? CnV2FontText.DialogScale : 1f;
        var lines = ZenStrings.Wrap(font, text, rect.Width / scale);
        var lineHeight = Math.Max(10f, font.LineHeight * scale);
        var total = lines.Count * lineHeight;
        var top = rect.Y + Math.Max(0f, (rect.Height - total) * 0.5f);
        for (var i = 0; i < lines.Count; i++)
        {
            var line = lines[i];
            if (line.Length == 0) continue;
            var width = cnV2 ? CnV2FontText.Measure(font, line, scale) : font.Measure(line, scale);
            var x = rect.X + (rect.Width - width) * 0.5f + (cnV2 ? CnV2FontText.DialogXAdjust : 0f);
            var pos = new Vector2(x, top + i * lineHeight);
            if (cnV2) CnV2FontText.Draw(canvas, font, line, pos, scale, Colors.Black);
            else font.Draw(canvas, line, pos, scale, Colors.Black);
        }
    }

    /// <summary>aCurSize &gt;= 50 shows [TREE_OF_WISDOM_HIEGHT] (original spelling), FONT_HOUSEOFTERROR16
    /// white, centred at x=400, y=20, scaled by the JUST_GREW bounce curve.</summary>
    private void DrawHeightText(CanvasItem canvas)
    {
        var size = TreeOfWisdomRules.DisplaySize(_runtime.Height, _runtime.State, _runtime.StateCounter);
        if (!TreeOfWisdomRules.ShowsHeightText(size)) return;
        var template = TowString("TREE_OF_WISDOM_HIEGHT");
        var text = Sanitize(TreeOfWisdomRules.FormatHeight(template, size));
        if (string.IsNullOrEmpty(text)) return;
        var scale = _runtime.State == TreeOfWisdomState.JustGrew ? TreeOfWisdomRules.JustGrewScale(_runtime.StateCounter) : 1f;
        var font = _fontHeight;
        if (font == null) return;
        // CN template is '{HEIGHT}' only after sanitising the stripped glyph; if a localized
        // template ever contains CJK, fall back to the dialog face (HouseofTerror16 is latin1).
        if (ZenStrings.ContainsCjk(text) && _fontBubble != null)
        {
            font = _fontBubble;
            scale = 1f;
        }
        // TodScaleTransformMatrix: baseline at 20 + mAscent/2 => the ink sits around the top 20px band.
        var center = new Vector2(TreeOfWisdomRules.HeightTextCenterX, TreeOfWisdomRules.HeightTextY + font.Base * scale * 0.5f);
        font.DrawCentered(canvas, text, center, scale, Colors.White);
    }

    /// <summary>Board::DrawZenButtons for TOW: only TREE_FOOD (x=30, greyed when no stock or
    /// CanFeed false, IMAGE_CHOCOLATE art and 'xN' charge text) and NEXT_GARDEN (x=564 hit,
    /// IMAGE_ZEN_NEXTGARDEN drawn at x=566). Then the shop image button and stone menu button.
    /// </summary>
    private void DrawToolbar(CanvasItem canvas)
    {
        // TREE_FOOD button (skipped while its tool is held: source `continue`).
        if (!_cursorFood)
        {
            if (_texShovelBank != null) canvas.DrawTexture(_texShovelBank, new Vector2(TreeOfWisdomRules.FoodButtonX, 0f));
            var charges = TreeOfWisdomRules.TreeFoodCharges(GetTreeFoodRaw());
            var grey = charges <= 0 || !_runtime.CanFeed;
            if (_texChocolate != null)
            {
                var tint = grey ? new Color(128f / 255f, 128f / 255f, 128f / 255f, 1f) : Colors.White;
                canvas.DrawTexture(_texChocolate, new Vector2(TreeOfWisdomRules.FoodButtonX - 6f, -7f), tint);
            }
            if (_fontHeight != null)
            {
                var label = "x" + charges.ToString(CultureInfo.InvariantCulture);
                // TodDrawString(y=65) is baseline-anchored: ink top = 65 - ascent(Base).
                _fontHeight.DrawRightTop(canvas, label, new Vector2(TreeOfWisdomRules.FoodButtonX + 64f, 65f - _fontHeight.Base), 1f, Colors.White);
            }
        }

        // NEXT_GARDEN: hit rect x=564..634 (width 70), drawn at x+2 = 566. DrawZenButtons skips it
        // while mMenuButton->mBtnNoDraw is set (StartLevelIntro / until the 3200 click).
        if (_texNextGarden != null && !_menuButtonHidden)
            canvas.DrawTexture(_texNextGarden, new Vector2(TreeOfWisdomRules.NextGardenDrawX, 0f));

        // Shop image button (678,33,109x40 hit; zenshopbutton(_highlight) 109x57).
        // mStoreButton->mBtnNoDraw = true while the first-entry Dave 3200 dialogue is active.
        if (!_storeButtonHidden)
        {
            var shopHover = _hoverChrome == 2;
            var shop = shopHover ? (_texShopHi ?? _texShop) : (_texShop ?? _texShopHi);
            if (shop != null) canvas.DrawTexture(shop, new Vector2(TreeOfWisdomRules.StoreButtonRect.X, TreeOfWisdomRules.StoreButtonRect.Y));
        }

        // Stone MAIN MENU button: GameButton rect (628,-10,163,46), label [MAIN_MENU_BUTTON].
        var menuRect = new Rect2(TreeOfWisdomRules.MenuButtonRect.X, TreeOfWisdomRules.MenuButtonRect.Y,
            TreeOfWisdomRules.MenuButtonRect.Width, TreeOfWisdomRules.MenuButtonRect.Height);
        var menuLabel = TowString("MAIN_MENU_BUTTON");
        if (!_menuButtonHidden)
            StoneButtonArt.Draw(canvas, menuRect, menuLabel, down: false, hover: _hoverChrome == 1, chinese: _chinese,
                texture: name => _menu.Texture("images/" + name) ?? _menu.Texture(name),
                font: name => _menu.Font(name), cnGreen: CnGreen, cnGreenHover: CnGreenHover);
    }

    /// <summary>CursorObject::Draw CURSOR_TYPE_TREE_FOOD: IMAGE_TREEFOOD local (-15,0)
    /// relative to the CursorObject widget, which Update pins at mouse+(-25,-35). The portrait
    /// origin is therefore mouse+(-40,-35); the old code missed the widget origin and drew
    /// every TOW tree-food cursor 25 px right and 35 px low.</summary>
    private void DrawCursor(CanvasItem canvas)
    {
        if (_cursorFood && _texTreeFoodCursor != null)
            canvas.DrawTexture(_texTreeFoodCursor, _mouse + ZenGardenScene.CursorWidgetOrigin + new Vector2(-15f, 0f));
    }

    // ------------------------------------------------------------------ probe helpers
    public void ProbePickUpTreeFood() => PickUpTreeFood();
    public IReadOnlyList<string> ProbeBubbleLines()
    {
        if (_fontBubble == null) return Array.Empty<string>();
        var text = Sanitize(TowString(TreeOfWisdomRules.TalkKey(_runtime.TalkIndex)));
        var rect = TreeOfWisdomRules.BubbleTextRect(_runtime.Height);
        var scale = UsesCnDialogStyle ? CnV2FontText.DialogScale : 1f;
        return ZenStrings.Wrap(_fontBubble, text, rect.Width / scale);
    }

    public string ProbeHeightText()
    {
        var size = TreeOfWisdomRules.DisplaySize(_runtime.Height, _runtime.State, _runtime.StateCounter);
        if (!TreeOfWisdomRules.ShowsHeightText(size)) return string.Empty;
        return Sanitize(TreeOfWisdomRules.FormatHeight(TowString("TREE_OF_WISDOM_HIEGHT"), size));
    }

    /// <summary>Recorded bubble rectangle for the current height (probe for K03).</summary>
    public Rect2 ProbeBubbleRect()
    {
        var p = TreeOfWisdomRules.BubblePosition(_runtime.Height);
        return new Rect2(p.X, p.Y, 280f, 183f);
    }

    /// <summary>Current screen-space local bubble text rect (probe for K03).</summary>
    public Rect2 ProbeBubbleTextRect()
    {
        var r = TreeOfWisdomRules.BubbleTextRect(_runtime.Height);
        return new Rect2(r.X, r.Y, r.Width, r.Height);
    }
}
