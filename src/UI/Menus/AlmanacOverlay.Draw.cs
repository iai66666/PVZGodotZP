using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using PVZGodotZP.Core;
using PVZGodotZP.Data;

namespace PVZGodotZP.UI.Menus;

public partial class AlmanacOverlay
{
    // ------------------------------------------------------------------ layer dispatch

    /// <summary>The original 800x600 page bitmap currently selected (never a wide-patch file).</summary>
    private Texture2D? CurrentOriginalBackground() => Page switch
    {
        AlmanacPage.Index => _texIndexBack,
        AlmanacPage.Plants => _texPlantBack,
        AlmanacPage.Zombies => _texZombieBack,
        _ => null,
    };

    /// <summary>
    /// r107: 16:9 wide page background. The SAME original 800x600 page bitmap is drawn across
    /// 1066x600 as content-aligned horizontal slices (see WidescreenArt.AlmanacWideSlices*):
    /// the outer frame stays 1:1 at both screen edges and only plain paper bands are widened;
    /// every panel/grid/sketch/frame line stays behind its original 800x600 content column
    /// (+133 = the centred content root). No ambient wash, no blur, no wide-patch bitmap.
    /// DrawIndexBack/DrawPlantsBack/DrawZombiesBack skip their 1:1 bitmap while this is active
    /// and still draw the same titles/grid packets/cards/buttons at the original coordinates.
    /// </summary>
    private void DrawWideBack(CanvasItem c)
    {
        if (!_ready) return;
        if (!IsWideBackdropActive) return;
        var original = CurrentOriginalBackground();
        if (original == null) return;
        if (!WidescreenArt.DrawOriginalAlmanacWide(c, Page, original, Vector2.Zero))
            c.DrawRect(new Rect2(0f, 0f, 1066f, 600f), new Color(0.10f, 0.07f, 0.05f, 1f));
    }

    /// <summary>True when the widened 1066 back layer owns the page bitmap (16:9 only).</summary>
    private bool WideBackdropOwnsBitmap => IsWideBackdropActive && CurrentOriginalBackground() != null;

    private void DrawBack(CanvasItem c)
    {
        if (!_ready) return;
        switch (Page)
        {
            case AlmanacPage.Index: DrawIndexBack(c); break;
            case AlmanacPage.Plants: DrawPlantsBack(c); break;
            case AlmanacPage.Zombies: DrawZombiesBack(c); break;
        }
    }

    private void DrawFront(CanvasItem c)
    {
        if (!_ready) return;
        switch (Page)
        {
            case AlmanacPage.Plants: DrawPlantsFront(c); break;
            case AlmanacPage.Zombies: DrawZombiesFront(c); break;
        }
        DrawButtons(c);
    }

    // ------------------------------------------------------------------ index page

    private void DrawIndexBack(CanvasItem c)
    {
        // AlmanacDialog::DrawIndex: Almanac_IndexBack.jpg at (0,0); title centered at x=400,
        // baseline y=60, HouseofTerror28, RGB(220,220,220).
        // r107: 16:9 = widened original back layer (never a 1:1 duplicate); 4:3 = original 800 1:1.
        if (!WideBackdropOwnsBitmap)
        {
            if (_texIndexBack != null)
                c.DrawTextureRect(_texIndexBack, new Rect2(0f, 0f, 800f, 600f), false, Colors.White);
            else
                c.DrawRect(new Rect2(0f, 0f, 800f, 600f), new Color(0.96f, 0.83f, 0.56f));
        }
        DrawBaselineCentered(c, _fontIndexTitle, CurrentTitle, 400f, 60f, TitleGrey);
    }

    // ------------------------------------------------------------------ plants page

    private void DrawPlantsBack(CanvasItem c)
    {
        // AlmanacDialog::DrawPlants: PlantBack.jpg; title centered x=400 baseline y=48,
        // HouseofTerror20, RGB(213,159,43).
        if (!WideBackdropOwnsBitmap)
        {
            if (_texPlantBack != null)
                c.DrawTextureRect(_texPlantBack, new Rect2(0f, 0f, 800f, 600f), false, Colors.White);
            else
                c.DrawRect(new Rect2(0f, 0f, 800f, 600f), new Color(0.93f, 0.78f, 0.55f));
        }
        DrawBaselineCentered(c, _fontPlantTitle, CurrentTitle, 400f, 48f, TitleGold, _plantTitleScale);

        // for seed 0..48: only HasSeedType entries are drawn; at (seed%8*52+26, seed/8*78+92)
        // (Imitater special cell (20,23) = Almanac_Imitater.png). DrawSeedPacket(g,x,y,seed,
        // NONE,0,255,true,false) == original packet base + cached frame + Pico129 cost.
        foreach (var seedIndex in _visibleSeeds)
        {
            var plant = _catalog.GetPlant(seedIndex);
            if (plant == null) continue;
            var pos = SeedPosition(plant);
            if (plant.UseImitaterCell)
            {
                // v1.1.0 V110-20 companion: 1051 AlmanacDialog.cpp 284-288 draws IMITATER at
                // full strength (255) and, when hovered, draws the same image once more in
                // DrawPlants (the front layer below). The old 0.78 alpha pass made the
                // non-hovered Imitater card dimmer than the original.
                if (_texImitater != null)
                    c.DrawTextureRect(_texImitater, new Rect2(pos.X, pos.Y, 34f, 43f), false, Colors.White);
                continue;
            }
            // v1.1.2: canonical CardCatalog identity -> shared resolver -> the same renderer as
            // chooser/HUD; the Almanac only supplies its own position/scale/style (Normal/price).
            _packet.Draw(c, plant.Id, pos, 1f, SeedPacketStyle.Normal, _fontPrice,
                acceleratedPricePlus: AcceleratedPricePlus?.Invoke(plant.Id) == true);
        }

        // Ground under the selected plant: original pool/night/roof/day rules come from the
        // catalog's ground field; drawn at (521,107) 200x200 before the live plant.
        if (_catalog.GetPlant(SelectedSeedIndex) is { } selected)
        {
            var ground = GroundTexture(selected.Ground);
            if (ground != null)
                c.DrawTextureRect(ground, new Rect2(_catalog.Layout.GroundPlantX, _catalog.Layout.GroundPlantY, 200f, 200f),
                    false, Colors.White);
        }
    }

    private void DrawPlantsFront(CanvasItem c)
    {
        // Hover: SeedPacketFlash.png at the hovered packet, or the Imitater overlay again.
        if (HoverSeedIndex >= 0 && _catalog.GetPlant(HoverSeedIndex) is { } hovered)
        {
            var pos = SeedPosition(hovered);
            if (hovered.UseImitaterCell)
            {
                if (_texImitater != null)
                    c.DrawTextureRect(_texImitater, new Rect2(pos.X, pos.Y, 34f, 43f), false, Colors.White);
            }
            else if (_texSeedPacketFlash != null)
            {
                c.DrawTextureRect(_texSeedPacketFlash, new Rect2(pos.X, pos.Y, 50f, 70f), false, Colors.White);
            }
        }

        // Almanac_PlantCard.png at (459,86) 324x484; name centered x=617 baseline y=288,
        // DwarvenTodcraft18Yellow white; description Rect(485,309,258,230) BrianneTod12
        // RGB(40,50,90); Cost Rect(485,520,134,50) white; Recharge Rect(600,520,139,50) right,
        // RGB(40,50,90). Imitater omits the cost/recharge lines.
        var layout = _catalog.Layout;
        if (_texPlantCard != null)
            c.DrawTextureRect(_texPlantCard, new Rect2(layout.PlantCardX, layout.PlantCardY, 324f, 484f), false, Colors.White);
        DrawBaselineCentered(c, _fontPlantName, CurrentNameText, 617f, 288f, Colors.White);
        // r86/r91: description (EN official copy on BrianneTod12; zh-Hans CN V2 copy on cn12) is
        // auto-fitted so long entries never overlap the cost row. zh-Hans adds the measured CN
        // 15 px pitch, 273 px authored wrap width and 260 px max line width; EN keeps r86 values.
        // Localized Cost/Recharge chrome stays on the cn12 chrome face when Chinese.
        DrawLawnWrapped(c, CurrentDescriptionRaw, PlantDescriptionRect, _fontDescription, TextBlue,
            HorizontalAlignment.Left, verticalMiddle: false, scale: CurrentDescriptionScale,
            lineHeight: DescriptionLineHeight, wrapWidth: DescriptionWrapWidth);
        if (!string.IsNullOrEmpty(CurrentCostText))
            DrawLawnWrapped(c, CurrentCostText, PlantCostRect, _fontChrome, Colors.White,
                HorizontalAlignment.Left, verticalMiddle: false);
        if (!string.IsNullOrEmpty(CurrentRechargeText))
            DrawLawnWrapped(c, CurrentRechargeText, PlantRechargeRect, _fontChrome, TextBlue,
                HorizontalAlignment.Right, verticalMiddle: false);
    }

    private Texture2D? GroundTexture(string ground) => ground switch
    {
        "pool" => _texGroundPool,
        "nightPool" => _texGroundNightPool,
        "roof" => _texGroundRoof,
        "night" => _texGroundNight,
        "ice" => _texGroundIce,
        _ => _texGroundDay,
    };

    // ------------------------------------------------------------------ zombies page

    private void DrawZombiesBack(CanvasItem c)
    {
        // AlmanacDialog::DrawZombies: ZombieBack.jpg; title centered x=400 baseline y=54,
        // DwarvenTodcraft24 RGB(0,196,0). 26 windows: x=type%5*85+22, y=type/5*80+86 (Boss 2,5).
        // Not shown -> Almanac_ZombieBlank.png; shown -> Almanac_ZombieWindow.png (+ live
        // cached-frame ReanimPlayer children of this layer, then Window2 on the front layer).
        if (!WideBackdropOwnsBitmap)
        {
            if (_texZombieBack != null)
                c.DrawTextureRect(_texZombieBack, new Rect2(0f, 0f, 800f, 600f), false, Colors.White);
            else
                c.DrawRect(new Rect2(0f, 0f, 800f, 600f), new Color(0.93f, 0.78f, 0.55f));
        }
        DrawBaselineCentered(c, _fontZombieTitle, CurrentTitle, 400f, 54f, TitleGreen, _zombieTitleScale);

        foreach (var zombie in _catalog.Zombies)
        {
            var pos = ZombiePosition(zombie);
            var rect = new Rect2(pos.X, pos.Y, 76f, 76f);
            if (!IsZombieShown(zombie.TypeIndex))
            {
                if (_texZombieBlank != null) c.DrawTextureRect(_texZombieBlank, rect, false, Colors.White);
            }
            else if (_texZombieWindow != null)
            {
                c.DrawTextureRect(_texZombieWindow, rect, false, Colors.White);
            }
        }

        // Ground: Ice for Zomboni/Bobsled Team, otherwise Day; drawn at (518,110) 200x200.
        if (_catalog.GetZombie(SelectedZombieType) is { } selected)
        {
            var ground = GroundTexture(selected.Ground);
            if (ground != null)
                c.DrawTextureRect(ground, new Rect2(_catalog.Layout.GroundZombieX, _catalog.Layout.GroundZombieY, 200f, 200f),
                    false, Colors.White);
        }
    }

    // v1.1.0 V110-20: the hover highlight is NOT drawn here any more. 1051 AlmanacDialog.cpp
    // 371-379 draws the window image again in DRAWMODE_ADDITIVE + colorize white alpha 48
    // right after the base window (and before the cached zombie), and 418-426 repeats that
    // with Window2 after the thumbnail. The old code redrew both with normal alpha 48/255,
    // which lerps toward the source instead of adding to it. DrawZombieHoverAdditiveBack /
    // DrawZombieHoverAdditiveFront below run on dedicated additive CanvasItem layers built in
    // BuildLayers; _layerFront only draws the normal Window2/card/text/buttons now.
    private void DrawZombieHoverAdditiveBack(CanvasItem c)
    {
        if (!_ready || Page != AlmanacPage.Zombies || _texZombieWindow == null) return;
        if (HoverZombieType < 0 || !IsZombieShown(HoverZombieType)) return;
        var zombie = _catalog.GetZombie(HoverZombieType);
        if (zombie == null) return;
        var pos = ZombiePosition(zombie);
        // Same image, same rect, additive white alpha 48 (AlmanacDialog.cpp 373-376).
        c.DrawTextureRect(_texZombieWindow, new Rect2(pos.X, pos.Y, 76f, 76f), false,
            new Color(1f, 1f, 1f, ZombieHoverAdditiveAlpha));
    }

    private void DrawZombieHoverAdditiveFront(CanvasItem c)
    {
        if (!_ready || Page != AlmanacPage.Zombies || _texZombieWindow2 == null) return;
        if (HoverZombieType < 0 || !IsZombieShown(HoverZombieType)) return;
        var zombie = _catalog.GetZombie(HoverZombieType);
        if (zombie == null) return;
        var pos = ZombiePosition(zombie);
        // Second additive pass over Window2 (AlmanacDialog.cpp 420-423).
        c.DrawTextureRect(_texZombieWindow2, new Rect2(pos.X, pos.Y, 76f, 76f), false,
            new Color(1f, 1f, 1f, ZombieHoverAdditiveAlpha));
    }

    private void DrawZombiesFront(CanvasItem c)
    {
        foreach (var zombie in _catalog.Zombies)
        {
            if (!IsZombieShown(zombie.TypeIndex)) continue;
            var pos = ZombiePosition(zombie);
            var rect = new Rect2(pos.X, pos.Y, 76f, 76f);
            if (_texZombieWindow2 != null)
                c.DrawTextureRect(_texZombieWindow2, rect, false, Colors.White);
        }

        var layout = _catalog.Layout;
        if (_texZombieCard != null)
            c.DrawTextureRect(_texZombieCard, new Rect2(layout.ZombieCardX, layout.ZombieCardY, 324f, 497f), false, Colors.White);

        var selected = _catalog.GetZombie(SelectedZombieType);
        if (selected == null) return;
        // Name centered x=613 baseline y=362, DwarvenTodcraft18GreenInset, RGB(190,255,235).
        // Silhouette (Yeti before it can spawn) shows the literal "???".
        DrawBaselineCentered(c, _fontZombieName, CurrentNameText, 613f, 362f, ZombieNameGreen);
        var rect2 = new Rect2(ZombieDescriptionRect.Position.X, selected.DescriptionY,
            ZombieDescriptionRect.Size.X, ZombieDescriptionRect.Size.Y);
        if (CurrentDescriptionIsNotEncountered)
            DrawLawnWrapped(c, CurrentDescriptionText, rect2, _fontChrome, TextBlue,
                HorizontalAlignment.Center, verticalMiddle: true);
        else
            DrawLawnWrapped(c, CurrentDescriptionRaw, rect2, _fontDescription, TextBlue,
                HorizontalAlignment.Left, verticalMiddle: false, scale: CurrentDescriptionScale,
                lineHeight: DescriptionLineHeight, wrapWidth: DescriptionWrapWidth);
    }

    // ------------------------------------------------------------------ buttons

    private void DrawButtons(CanvasItem c)
    {
        if (Page == AlmanacPage.Index)
        {
            DrawPlantButton(c);
            DrawZombieButton(c);
        }
        else
        {
            DrawIndexButton(c);
        }
        DrawCloseButton(c);
    }

    private void DrawCloseButton(CanvasItem c)
    {
        var hovered = HoverButton == "close";
        var tex = hovered && _texCloseHl != null ? _texCloseHl : _texClose;
        var rect = CloseButtonRect;
        if (tex != null)
            c.DrawTextureRect(tex, new Rect2(rect.Position, new Vector2(tex.GetWidth(), tex.GetHeight())), false, Colors.White);
        else
            c.DrawRect(rect, new Color(0.86f, 0.82f, 0.7f));
        DrawGameButtonLabel(c, _fontButtonSmall, _strings.Get("CLOSE_BUTTON", "CLOSE"), rect, -8f, 1f, ButtonLabelBlue);
    }

    private void DrawIndexButton(CanvasItem c)
    {
        var hovered = HoverButton == "index";
        var tex = hovered && _texIndexButtonHl != null ? _texIndexButtonHl : _texIndexButton;
        var rect = IndexButtonRect;
        if (tex != null)
            c.DrawTextureRect(tex, new Rect2(rect.Position, new Vector2(tex.GetWidth(), tex.GetHeight())), false, Colors.White);
        else
            c.DrawRect(rect, new Color(0.86f, 0.82f, 0.7f));
        DrawGameButtonLabel(c, _fontButtonSmall, _strings.Get("ALMANAC_INDEX", "ALMANAC INDEX"), rect, 8f, 1f, ButtonLabelBlue);
    }

    private void DrawPlantButton(CanvasItem c)
    {
        var rect = PlantsButtonRect;
        var hovered = HoverButton == "plant";
        if (_texPlantButton != null)
            c.DrawTextureRect(_texPlantButton, rect, false, Colors.White);
        else
            c.DrawRect(rect, new Color(0.80f, 0.60f, 0.25f));
        if (hovered && _texPlantButtonGlow != null)
            c.DrawTextureRect(_texPlantButtonGlow, rect, false, Colors.White);
        DrawGameButtonLabel(c, _fontPlantButton, _strings.Get("VIEW_PLANTS", "View Plants"), rect, 0f, -1f, Colors.White);
    }

    private void DrawZombieButton(CanvasItem c)
    {
        var rect = ZombiesButtonRect;
        var hovered = HoverButton == "zombie";
        var chinese = Localization?.IsChinese == true;
        // v1.0.27: GameButton.cpp DrawStoneButton 14-47 via the shared painter. EN keeps
        // DwarvenTodcraft18GreenInset / BrightGreenInset drawn White; CN previously drew a white
        // cn15 label and now uses the original cn19 RGB(0,214,0) / RGB(0,255,0) fill with the
        // native (-2,-1) black Inset shadow (AlmanacDialog.cpp 74-77 mDrawStoneButton=true).
        StoneButtonArt.Draw(c, rect, _strings.Get("VIEW_ZOMBIES", "View Zombies"), false, hovered, chinese,
            name => name switch
            {
                "button_left.png" => _texStoneLeft,
                "button_middle.png" => _texStoneMiddle,
                "button_right.png" => _texStoneRight,
                "button_down_left.png" => _texStoneDownLeft,
                "button_down_middle.png" => _texStoneDownMiddle,
                "button_down_right.png" => _texStoneDownRight,
                _ => null,
            },
            name => name == "cn19"
                ? (Localization?.Font ?? Localization?.OptionsFont)
                : (name == "DwarvenTodcraft18BrightGreenInset" ? _fontZombieButtonHot ?? _fontZombieButton : _fontZombieButton),
            new Color(0f, 214f / 255f, 0f, 1f), new Color(0f, 1f, 0f, 1f));
    }

    /// <summary>GameButton::Draw label formula: centered X, baseline from ascent.</summary>
    private static void DrawGameButtonLabel(CanvasItem c, MenuFont? font, string label, Rect2 rect,
        float textOffsetX, float textOffsetY, Color color)
    {
        if (font == null || string.IsNullOrEmpty(label)) return;
        var width = font.Measure(label, 1f);
        var ascent = font.Base;
        var x = rect.Position.X + textOffsetX + Mathf.Floor((rect.Size.X - width) / 2f);
        var baseline = rect.Position.Y + textOffsetY + Mathf.Floor((rect.Size.Y - ascent / 6f + ascent - 1f) / 2f);
        DrawBaseline(c, font, label, x, baseline, color);
    }

    // ------------------------------------------------------------------ text drawing

    /// <summary>Draws a single line the way PvzpDrawString -> ImageFont::DrawString does: the
    /// y argument is the BASELINE. AssetForge BMFont glyph yoffset is baseline-relative
    /// (negative = above the baseline), so the ink-box top-left for MenuFont.Draw is simply
    /// (x + bounds.Left, baseline + bounds.Top): Draw then subtracts bounds.Top again and
    /// lands every glyph at baseline + glyph.YOffset.</summary>
    private static void DrawBaseline(CanvasItem c, MenuFont? font, string text, float x, float baseline, Color color,
        float scale = 1f)
    {
        if (font == null || string.IsNullOrEmpty(text)) return;
        var bounds = font.InkBounds(text, scale);
        font.Draw(c, text, new Vector2(x + bounds.Left, baseline + bounds.Top), scale, color);
    }

    private static void DrawBaselineCentered(CanvasItem c, MenuFont? font, string text, float centerX,
        float baseline, Color color, float scale = 1f)
    {
        if (font == null || string.IsNullOrEmpty(text)) return;
        var width = font.Measure(text, scale);
        DrawBaseline(c, font, text, centerX - Mathf.Floor(width / 2f), baseline, color, scale);
    }

    private static Color ToneColor(LawnTextTone tone, Color baseColor) => tone switch
    {
        LawnTextTone.Flavor => FlavorBrown,
        LawnTextTone.Keyword => FlavorBrown,
        LawnTextTone.Nocturnal => NocturnalPurple,
        LawnTextTone.Aquatic => AquaticBlue,
        LawnTextTone.Stat => StatRed,
        _ => baseColor,
    };

    /// <summary>PvzpDrawStringWrapped equivalent for one text box: tokenize LawnStrings format
    /// codes, greedy wrap at the box width with the real BMFont advances, then draw each run at
    /// baseline y = top + font.Base advancing by the line pitch + the per-line offset
    /// ({SHORTLINE} gives a shorter blank separator line). r91: optional lineHeight/wrapWidth let
    /// CN descriptions use the measured 15 px pitch and 273 px authored wrap width; 0 keeps
    /// font.LineHeight / rect.Size.X (EN and all chrome/button labels are unchanged).</summary>
    private static float DrawLawnWrapped(CanvasItem c, string markup, Rect2 rect, MenuFont? font, Color baseColor,
        HorizontalAlignment alignment, bool verticalMiddle, float scale = 1f, float lineHeight = 0f, float wrapWidth = 0f)
    {
        if (font == null || string.IsNullOrEmpty(markup)) return 0f;
        var width = wrapWidth > 0f ? wrapWidth : rect.Size.X;
        var pitch = lineHeight > 0f ? lineHeight : font.LineHeight;
        var tokens = LawnTextMarkup.Tokenize(markup);
        var lines = LawnTextLayout.Wrap(tokens, width, text => font.Measure(text, scale));
        if (lines.Count == 0) return 0f;
        var heights = lines.Select(line => MathF.Max(1f, (pitch + line.LineSpacingOffset) * scale)).ToList();
        var total = heights.Sum();
        var y = verticalMiddle ? rect.Position.Y + (rect.Size.Y - total) / 2f : rect.Position.Y;
        for (var i = 0; i < lines.Count; i++)
        {
            var line = lines[i];
            var x = alignment switch
            {
                HorizontalAlignment.Center => rect.Position.X + (width - line.Width) / 2f,
                HorizontalAlignment.Right => rect.Position.X + width - line.Width,
                _ => rect.Position.X,
            };
            x = MathF.Round(x);
            var baseline = y + font.Base * scale;
            var pen = x;
            foreach (var run in line.Runs)
            {
                if (run.Text.Length == 0) continue;
                var color = ToneColor(run.Tone, baseColor);
                var bounds = font.InkBounds(run.Text, scale);
                // Glyph yoffset is baseline-relative: ink top-left = (pen + bounds.Left, baseline + bounds.Top).
                font.Draw(c, run.Text, new Vector2(pen + bounds.Left, baseline + bounds.Top), scale, color);
                pen += font.Measure(run.Text, scale);
            }
            y += heights[i];
        }
        return total;
    }
}
