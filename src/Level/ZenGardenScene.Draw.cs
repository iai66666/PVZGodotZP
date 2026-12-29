using System;
using System.Collections.Generic;
using Godot;
using PVZGodotZP.Core;
using PVZGodotZP.Core.ZenGarden;
using PVZGodotZP.UI;
using PVZGodotZP.UI.Menus;

namespace PVZGodotZP.Level;

public partial class ZenGardenScene
{
    // ================================================================== 1051 UI constants

    private enum AdviceBandStyle { ZenGardenLong, HintTallFast, HintTallLong, HintLong, HintFast }
    private AdviceBandStyle _adviceBandStyle = AdviceBandStyle.ZenGardenLong;

    private static readonly Color DialogTextColor = new(224f / 255f, 187f / 255f, 98f / 255f);
    private static readonly Color AdviceBaseColor = new(253f / 255f, 245f / 255f, 173f / 255f);
    private static readonly Color MoneyTextColor = new(180f / 255f, 255f / 255f, 90f / 255f);
    private static readonly Color TooltipBackColor = new(1f, 1f, 200f / 255f);

    /// <summary>MessageWidget.cpp 320-390: the Zen Garden advice keys map to three exact
    /// band layouts. The style is a property of the message, not of the hint duration.</summary>
    private static AdviceBandStyle AdviceStyleForKey(string key) => key switch
    {
        "ADVICE_ZEN_GARDEN_PICK_UP_WATER" or "ADVICE_ZEN_GARDEN_WATER_PLANT" or
        "ADVICE_ZEN_GARDEN_KEEP_WATERING" or "ADVICE_ZEN_GARDEN_FERTILIZE" => AdviceBandStyle.ZenGardenLong,
        "ADVICE_ZEN_GARDEN_VISIT_STORE" => AdviceBandStyle.HintTallLong,
        "ADVICE_ZEN_GARDEN_CONTINUE_ADVENTURE" or "ADVICE_ZEN_GARDEN_NEED_MORE_FERTILIZER" or
        "ADVICE_NEED_WHEELBARROW" or "ZEN_ONLY_AQUATIC_PLANTS" => AdviceBandStyle.HintTallFast,
        "ADVICE_STINKY_SLEEPING" => AdviceBandStyle.HintLong,
        _ => AdviceBandStyle.HintFast,
    };

    private static (int Y, int Height) AdviceBandGeometry(AdviceBandStyle style) => style switch
    {
        AdviceBandStyle.ZenGardenLong => (514, 55),
        AdviceBandStyle.HintTallFast or AdviceBandStyle.HintTallLong => (476, 100),
        _ => (527, 55),
    };

    /// <summary>TodCommon.cpp GetFlashingColor(counter,75): grayscale 55..255, period 75 ticks.
    /// This is a colour multiply (SetColorizeImages(true)+SetColor), not an alpha pulse.</summary>
    internal static Color ZenFlashingColor(int counter, int flashTime = 75)
    {
        var age = ((counter % flashTime) + flashTime) % flashTime;
        var half = flashTime / 2;
        var gray = Math.Clamp(55 + 200 * Math.Abs(half - age) / Math.Max(1, half), 0, 255);
        return new Color(gray / 255f, gray / 255f, gray / 255f, 1f);
    }

    private static int AdviceAlphaAt(int tick)
    {
        const int period = 75, minAlpha = 192, maxAlpha = 255;
        var age = ((tick % period) + period) % period;
        var t = 1f - age / (float)period;
        var bounce = 1f - MathF.Abs(2f * t - 1f);
        var warped = 2f * bounce - bounce * bounce;
        return (int)MathF.Round(minAlpha + (maxAlpha - minAlpha) * warped, MidpointRounding.AwayFromZero);
    }

    private static Color AdviceColorAt(int tick) => new(AdviceBaseColor.R, AdviceBaseColor.G, AdviceBaseColor.B, AdviceAlphaAt(tick) / 255f);

    private static float AdviceGlyphHeight(MenuFont font)
    {
        var b = font.InkBounds("ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789", 1f);
        return b.Bottom - b.Top;
    }

    private static void DrawFontBaselineLeft(CanvasItem canvas, MenuFont? font, string text, float penX, float baselineY,
        float scale, Color color)
    {
        if (font == null || string.IsNullOrEmpty(text)) return;
        var b = font.InkBounds(text, scale);
        font.Draw(canvas, text, new Vector2(penX + b.Left, baselineY + b.Top), scale, color);
    }

    private static void DrawFontBaselineRight(CanvasItem canvas, MenuFont? font, string text, float rightX, float baselineY,
        float scale, Color color)
    {
        if (font == null || string.IsNullOrEmpty(text)) return;
        DrawFontBaselineLeft(canvas, font, text, rightX - font.Measure(text, scale), baselineY, scale, color);
    }

    private static void DrawFontBaselineCentered(CanvasItem canvas, MenuFont? font, string text, float centerX, float baselineY,
        float scale, Color color)
    {
        if (font == null || string.IsNullOrEmpty(text)) return;
        DrawFontBaselineLeft(canvas, font, text, centerX - font.Measure(text, scale) * 0.5f, baselineY, scale, color);
    }

    // ================================================================== backdrop

    internal Texture2D? BackdropTexture(GardenKind kind) => _assets.Texture(kind switch
    {
        GardenKind.Main => "images/Background_Greenhouse.jpg",
        GardenKind.Mushroom => "images/Background_MushroomGarden.jpg",
        GardenKind.Aquarium => "images/aquarium1.jpg",
        _ => "images/Background_Greenhouse.jpg",
    });

    private void DrawBackdropLayer(CanvasItem canvas)
    {
        if (!_started || _assetsFailed) return;
        var half = WsOffsetX;
        var wide = half > 0.01f ? TryZenWideArt(_garden, overlay: false) : null;
        if (wide != null)
        {
            canvas.DrawTextureRect(wide, new Rect2(WidescreenArt.Origin1066(this), new Vector2(wide.GetWidth(), wide.GetHeight())), false);
        }
        else
        {
            var tex = BackdropTexture(_garden);
            if (tex != null)
                ZenBackdropDraw.Draw(canvas, tex, half);
            else
                canvas.DrawRect(WsSpan(), new Color(0.10f, 0.14f, 0.11f)); // explicit fallback; missing image is logged
        }
        // ZenGarden.cpp DrawBackdrop 2045-2067: in the aquarium planting cursors show the
        // original 86x36 plantshadow scaled 1.7x at every EMPTY special grid slot.
        DrawAquariumCarryBackdrop(canvas);
    }

    private void DrawAquariumCarryBackdrop(CanvasItem canvas)
    {
        if (_garden != GardenKind.Aquarium) return;
        var carrying = _cursorTool == ZenTool.WheelBarrow ||
                       _cursorTool == ZenTool.GardeningGlove && _gloveIndex >= 0 ||
                       _gloveIndex >= 0;
        if (!carrying) return;
        var shadow = _assets.Texture("images/plantshadow.png");
        if (shadow == null) return;
        var state = State;
        foreach (var spot in ZenGardenGrid.AquariumPlacements)
        {
            if (state != null && ZenGardenRules.FindPottedPlantAt(state, _garden, spot.GridX, spot.GridY) >= 0) continue;
            // TodDrawImageCelScaled(86x36 cel,1.7): Round(86*1.7)=146, Round(36*1.7)=61.
            canvas.DrawTextureRect(shadow, new Rect2(spot.PixelX - 35f, spot.PixelY + 33f, 146f, 61f), false);
        }
    }

    private void DrawOverlayLayer(CanvasItem canvas)
    {
        if (!_started || _assetsFailed) return;
        // Board.cpp DrawUIBottom 7354-7377: aquarium sprite-strip water (12 cels) is drawn
        // additively at y=40 BEFORE the static additive greenhouse/zombiquarium overlay.
        if (_garden == GardenKind.Aquarium) DrawAquariumWaves(canvas);
        if (_garden != GardenKind.Main && _garden != GardenKind.Aquarium) return;
        var half = WsOffsetX;
        var wide = half > 0.01f ? TryZenWideArt(_garden, overlay: true) : null;
        if (wide != null)
        {
            canvas.DrawTextureRect(wide, new Rect2(WidescreenArt.Origin1066(this), new Vector2(wide.GetWidth(), wide.GetHeight())), false);
            return;
        }
        var overlay = _assets.Texture("images/Background_greenhouse_overlay.jpg");
        if (overlay != null)
            ZenBackdropDraw.Draw(canvas, overlay, half);
    }

    private void DrawAquariumWaves(CanvasItem canvas)
    {
        var side = _assets.Texture("images/waveside.png");
        var center = _assets.Texture("images/wavecenter.png");
        if (side == null && center == null) return;
        // Board::DrawUIBottom: aWaveTime=abs(mMainCounter/8%22-11); both strips are 160x324
        // with 12 rows => 160x27 cels.  The layer CanvasItem already has BlendMode.Add.
        var frame = Math.Abs((_sessionTick / 8) % 22 - 11);
        var sy = frame * 27f;
        if (side != null)
            canvas.DrawTextureRectRegion(side, new Rect2(0f, 40f, 160f, 27f), new Rect2(0f, sy, 160f, 27f));
        if (center != null)
            for (var i = 0; i < 3; i++)
                canvas.DrawTextureRectRegion(center, new Rect2(160f + i * 160f, 40f, 160f, 27f), new Rect2(0f, sy, 160f, 27f));
        if (side != null)
        {
            // TodDrawImageCelScaled(WAVESIDE,800,40,0,aWaveTime,-1,1)
            canvas.DrawSetTransform(new Vector2(800f, 0f), 0f, new Vector2(-1f, 1f));
            canvas.DrawTextureRectRegion(side, new Rect2(0f, 40f, 160f, 27f), new Rect2(0f, sy, 160f, 27f));
            canvas.DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
        }
    }

    // ================================================================== layer dispatch

    private void DrawBottomHudLayer(CanvasItem canvas)
    {
        if (!_started || _assetsFailed) return;
        DrawToolbar(canvas);
        DrawRightHud(canvas);
    }

    private void DrawPlantOverlayLayer(CanvasItem canvas)
    {
        if (!_started || _assetsFailed) return;
        DrawPlantOverlays(canvas);
    }

    private void DrawHudLayer(CanvasItem canvas)
    {
        if (!_started || _assetsFailed) return;
        DrawCoinBank(canvas);
        // Board::DrawUITop calls DrawLevel before DrawCrazyDave, so the title is in this
        // sub-layer (after coin bank) but below Dave's portrait in the next z level.
        DrawLevelTitle(canvas);
        DrawDaveBubble(canvas);
    }

    private void DrawTopHudLayer(CanvasItem canvas)
    {
        if (!_started || _assetsFailed) return;
        DrawAdviceBand(canvas);
        DrawCursor(canvas);
        DrawTooltip(canvas);
    }

    private void DrawDialogLayer(CanvasItem canvas)
    {
        if (!_started || _assetsFailed) return;
        DrawSellDialog(canvas);
    }

    // ================================================================== plant shadows / needs / highlights

    /// <summary>Plant::DrawShadow for non-main gardens. Main-garden pots have no actor shadow.</summary>
    private void DrawPlantShadows(CanvasItem canvas)
    {
        if (!_started || _assetsFailed || _garden == GardenKind.Main || _actorCatalog == null) return;
        foreach (var v in _views)
        {
            if (v.Dragging) continue;
            var p = GetPlant(v.Index);
            if (p == null || p.Age == PottedPlantAge.Sprout) continue;
            if (!_actorCatalog.TryGetByLegacyId(p.Seed, out var actor) || actor?.Shadow == null) continue;
            var s = actor.Shadow;
            var tex = _assets.Texture("images/" + s.Texture);
            if (tex == null) continue;
            var sx = s.ScaleX <= 0.001f ? 1f : s.ScaleX;
            var sy = s.ScaleY <= 0.001f ? 1f : s.ScaleY;
            var param = new Vector2(v.PixelX + s.OffsetX, v.PixelY + s.OffsetY);
            var topLeft = param + new Vector2(43f * (1f - sx), 18f * (1f - sy));
            canvas.DrawTextureRect(tex, new Rect2(topLeft, new Vector2(tex.GetWidth() * sx, tex.GetHeight() * sy)), false);
        }
    }

    private Vector2 _lastArrowCenter = new(-1f, -1f);

    private void DrawPlantOverlays(CanvasItem canvas)
    {
        var bubble = _assets.Texture("images/plantspeechbubble.png");
        var icons = _assets.Texture("images/zen_need_icons.png");
        var drop = _assets.Texture("images/waterdrop.png");
        var highlight = new Color(1f, 1f, 1f, 196f / 255f);
        foreach (var v in _views)
        {
            // Plant::UpdateReanimColor 2707-2715: mHighlighted is an additive copy of the
            // body AND its flower pot at (255,255,255,196), not an outline around the cell.
            var additive = _highlightedPlants.Contains(v.Index) ? highlight : Colors.Black;
            if (v.Plant != null && GodotObject.IsInstanceValid(v.Plant)) v.Plant.SetExtraAdditiveColor(additive);
            if (v.Pot != null && GodotObject.IsInstanceValid(v.Pot)) v.Pot.SetExtraAdditiveColor(additive);

            var p = GetPlant(v.Index);
            if (p == null) continue;
            var need = ZenGardenRules.GetPlantsNeed(p, _clock);
            if (need == PottedPlantNeed.None) continue;
            var bx = v.PixelX + 50f;
            var by = v.PixelY;
            if (bubble != null) canvas.DrawTexture(bubble, new Vector2(bx, by));
            if (need == PottedPlantNeed.Water)
            {
                if (drop != null) canvas.DrawTexture(drop, new Vector2(v.PixelX + 67f, v.PixelY + 9f));
            }
            else if (icons != null)
            {
                var cel = need switch
                {
                    PottedPlantNeed.Fertilizer => 0,
                    PottedPlantNeed.BugSpray => 1,
                    PottedPlantNeed.Phonograph => 2,
                    _ => -1,
                };
                if (cel >= 0)
                {
                    var dx = need == PottedPlantNeed.Phonograph ? 60f : 61f;
                    canvas.DrawTextureRectRegion(icons, new Rect2(v.PixelX + dx, v.PixelY + 7f, 30f, 30f),
                        new Rect2(cel * 30f, 0f, 30f, 30f));
                }
            }
        }
    }

    // ================================================================== tools

    internal static float ZenCurveS(float t) => 3f * t * t - 2f * t * t * t;

    internal static float AnimateEaseInOut(float timeStart, float timeEnd, float timeAge, float posStart, float posEnd)
    {
        if (MathF.Abs(timeEnd - timeStart) < 0.0001f) return posEnd;
        var t = Mathf.Clamp((timeAge - timeStart) / (timeEnd - timeStart), 0f, 1f);
        var warped = ZenCurveS(ZenCurveS(t));
        return posStart + (posEnd - posStart) * warped;
    }

    // TodAnimateCurve (TodCommon.cpp 413-416) returns FloatRoundToInt(...), so every HUD
    // fade offset is an integer pixel amount. Returning the raw float smeared the toolbar/
    // menu/store/title at fractional subpixel positions that the original never had.
    private static float CurveInt(float start, float end, float age, float from, float to) =>
        MathF.Round(AnimateEaseInOut(start, end, age, from, to), MidpointRounding.AwayFromZero);
    internal float FadeOffsetY => _zenFading ? CurveInt(50f, 0f, _stateCounter, 0f, -72f) : 0f;
    internal float FadeMenuY => _zenFading ? CurveInt(50f, 0f, _stateCounter, -10f, -50f) : -10f;
    internal float FadeStoreX => _zenFading ? CurveInt(50f, 0f, _stateCounter, 678f, 800f) : 678f;
    internal float FadeLevelY => _zenFading ? CurveInt(50f, 0f, _stateCounter, 0f, 50f) : 0f;

    private void DrawToolbar(CanvasItem canvas)
    {
        // Left group: whole strip translated by -O in widescreen; 4:3 O=0 exact.
        canvas.DrawSetTransform(new Vector2(-WsOffsetX, 0f), 0f, Vector2.One);
        var offsetY = FadeOffsetY;
        foreach (var tool in ZenToolOrder)
        {
            if (!IsToolUsable(tool)) continue;
            if (tool == ZenTool.NextGarden)
            {
                if (MenuButtonVisible)
                {
                    var next = _assets.Texture("images/Zen_NextGarden.png");
                    if (next != null) canvas.DrawTexture(next, new Vector2(NextGardenX + 2f, offsetY));
                }
                continue;
            }
            var rect = ToolRect(tool);
            var x = rect.Position.X;
            var y = rect.Position.Y + offsetY;
            var bank = _assets.Texture("images/ShovelBank.png");
            if (bank != null) canvas.DrawTexture(bank, new Vector2(x, y));

            // DrawZenButtons 6917-6920: the generic "cursor is this tool" check skips
            // bank+icon for the eight held-tool cursors. PLANT_FROM_WHEEL_BARROW is a
            // different cursor: it still draws the plain wheelbarrow button below.
            var cursorIsThisTool = _cursorTool == tool && !(tool == ZenTool.WheelBarrow && _cartCursorFromGlove);
            if (cursorIsThisTool) continue;
            // 1051 DrawZenButtons has no hover box on the toolbar; do not invent one.

            switch (tool)
            {
                case ZenTool.WateringCan:
                {
                    var gold = ZenGardenProfiles.GetInventory(_profile).HasGoldWateringCan;
                    var tex = _assets.Texture(gold ? "images/WateringCanGold.png" : "images/WateringCan.png");
                    if (tex != null) canvas.DrawTexture(tex, new Vector2(x - 2f, y - 6f));
                    break;
                }
                case ZenTool.Fertilizer:
                {
                    var charges = ZenInventoryView.Read(_profile.StorePurchases).FertilizerCharges;
                    var tint = Colors.White;
                    if (charges == 0) tint = new Color(96f / 255f, 96f / 255f, 96f / 255f);
                    else if (_tutorialMode && _tutorialState == ZenTutorialState.FertilizePlants)
                        tint = ZenFlashingColor(_sessionTick, 75);
                    DrawImageTinted(canvas, "images/Fertilizer.png", new Vector2(x - 6f, y - 7f), tint);
                    DrawCharges(canvas, charges, x + 64f, y + 65f);
                    break;
                }
                case ZenTool.BugSpray:
                {
                    var charges = ZenInventoryView.Read(_profile.StorePurchases).BugSprayCharges;
                    var tint = charges == 0 ? new Color(128f / 255f, 128f / 255f, 128f / 255f) : Colors.White;
                    DrawImageTinted(canvas, "reanim/textures/reanim/ZenGarden_bugspray_bottle.png", new Vector2(x, y - 1f), tint);
                    DrawCharges(canvas, charges, x + 64f, y + 65f);
                    break;
                }
                case ZenTool.Phonograph:
                    DrawImageTinted(canvas, "images/Phonograph.png", new Vector2(x + 2f, y + 2f), Colors.White);
                    break;
                case ZenTool.Chocolate:
                {
                    var charges = ZenInventoryView.Read(_profile.StorePurchases).ChocolateCharges;
                    var tint = charges == 0 ? new Color(128f / 255f, 128f / 255f, 128f / 255f) : Colors.White;
                    DrawImageTinted(canvas, "images/chocolate.png", new Vector2(x + 6f, y + 4f), tint);
                    DrawCharges(canvas, charges, x + 64f, y + 65f);
                    break;
                }
                case ZenTool.GardeningGlove:
                    if (_cursorTool != ZenTool.GardeningGlove || _gloveIndex < 0)
                        DrawImageTinted(canvas, "images/Zen_GardenGlove.png", new Vector2(x - 6f, y - 4f), Colors.White);
                    break;
                case ZenTool.MoneySign:
                    DrawImageTinted(canvas, "images/Zen_MoneySign.png", new Vector2(x - 5f, y - 4f), Colors.White);
                    break;
                case ZenTool.WheelBarrow:
                {
                    var cartIndex = State != null ? ZenGardenRules.GetPottedPlantInWheelbarrow(State) : -1;
                    var showLoadedArt = cartIndex >= 0 && _cursorTool != ZenTool.WheelBarrow && !_cartCursorFromGlove;
                    if (showLoadedArt)
                    {
                        // DrawZenWheelBarrowButton: loaded art jumps +4, but uses -3 while fading.
                        var imgY = _zenFading ? -3f : 4f;
                        DrawImageTinted(canvas, "images/Zen_WheelBarrow.png", new Vector2(x - 7f, y + imgY), Colors.White);
                    }
                    else
                    {
                        DrawImageTinted(canvas, "images/Zen_WheelBarrow.png", new Vector2(x - 7f, y - 3f), Colors.White);
                    }
                    break;
                }
            }
        }

        if (_tutorialArrowWatering)
        {
            // Board::TutorialArrowShow(rect.x+10,rect.y+10), SeedPacketPick emitter (25,80).
            var wr = ToolRect(ZenTool.WateringCan);
            var arrow = _assets.Texture("images/DownArrow.png");
            if (arrow != null)
            {
                var phase = (_sessionTick % 40) / 40f;
                var tri = phase <= 0.5f ? phase * 2f : (1f - phase) * 2f;
                var weak = tri * tri * (3f - 2f * tri);
                // DrawSetTransform replaces the toolbar's -O transform; include -O here.
                // (The old code updated _lastArrowCenter with -O but drew at the unshifted
                // coordinate, so the arrow detached from the shifted can in widescreen.)
                var center = new Vector2(wr.Position.X + 35f - WsOffsetX, wr.Position.Y + 90f + offsetY + 10f * weak);
                _lastArrowCenter = center;
                canvas.DrawSetTransform(center, 0f, new Vector2(1f, -1f));
                canvas.DrawTexture(arrow, new Vector2(-arrow.GetWidth() * 0.5f, -arrow.GetHeight() * 0.5f),
                    new Color(1f, 0.9f, 0.4f, 1f));
                canvas.DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
            }
        }
        canvas.DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
    }

    private void DrawImageTinted(CanvasItem canvas, string path, Vector2 pos, Color modulate)
    {
        var tex = _assets.Texture(path);
        if (tex != null) canvas.DrawTexture(tex, pos, modulate);
    }

    private void DrawCharges(CanvasItem canvas, int charges, float x, float y)
    {
        if (FontCharges == null) return;
        // TodDrawString(..., x, y, FONT_HOUSEOFTERROR16, White, DS_ALIGN_RIGHT): y is the
        // BASELINE, not the glyph top. DrawRightTop put every count about one ascent high.
        var text = "x" + charges.ToString(System.Globalization.CultureInfo.InvariantCulture);
        DrawFontBaselineRight(canvas, FontCharges, text, x, y, 1f, Colors.White);
    }

    // ================================================================== right HUD

    private bool HudHoverAllowed => _pointerInside && !_sellDialogOpen && !_storeOpen && !HasStoreOverlay && !_exitRequested;
    private int _pressedChrome = -1; // 0 menu, 1 store, held until mouse-up (real-window input path)

    private void DrawRightHud(CanvasItem canvas)
    {
        canvas.DrawSetTransform(new Vector2(WsOffsetX, 0f), 0f, Vector2.One);
        var rightPointer = WsRightHud(_pointer);
        var menuY = FadeMenuY;
        if (MenuButtonVisible)
        {
            var rect = new Rect2(MenuButtonRect.Position.X, menuY, MenuButtonRect.Size.X, MenuButtonRect.Size.Y);
            var over = HudHoverAllowed && rect.HasPoint(rightPointer);
            var down = over && _pressedChrome == 0;
            var label = (_strings.Get(_tutorialMode ? "CONTINUE_BUTTON" : "MAIN_MENU_BUTTON") ?? "Menu").Trim();
            // Board::DrawTopRightUI 7333-7339: tint the BUTTON IMAGES with the 75-tick
            // flashing grayscale while the tutorial is completed. The old yellow rectangle
            // was invented; the original multiplies the stone art (caption stays white).
            var tint = _tutorialMode && _tutorialState == ZenTutorialState.Completed
                ? ZenFlashingColor(_sessionTick, 75) : Colors.White;
            StoneButtonArt.Draw(canvas, rect, label, down, over, IsChinese,
                ZenButtonTexture, name => _assets.Font(name),
                new Color(0f, 214f / 255f, 0f), new Color(0f, 1f, 0f), null, tint);
        }
        if (StoreButtonVisible)
        {
            var sx = FadeStoreX;
            var overRect = new Rect2(sx, StoreButtonRect.Position.Y, 109f, 40f);
            var over = HudHoverAllowed && StoreButtonUsable && overRect.HasPoint(rightPointer);
            var down = over && _pressedChrome == 1;
            var tex = _assets.Texture(over || down ? "images/zenshopbutton_highlight.png" : "images/zenshopbutton.png");
            if (tex != null)
            {
                // GameButton::Draw draws the full 109x57 image at (x,y), while its hit rect
                // is only 109x40. Drawing it into a 109x40 rect squeezed the art vertically.
                // Pressed state uses the highlight at +1,+1 (GameButton 174-178).
                var pos = new Vector2(sx + (down ? 1f : 0f), StoreButtonRect.Position.Y + (down ? 1f : 0f));
                var tint = _tutorialMode && _tutorialState == ZenTutorialState.VisitStore
                    ? ZenFlashingColor(_sessionTick, 75) : Colors.White;
                canvas.DrawTexture(tex, pos, tint);
            }
        }
        canvas.DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
    }

    // ================================================================== coin bank / level title

    private void DrawCoinBank(CanvasItem canvas)
    {
        if (_profile == null || _coinBankFadeCount <= 0) return;
        var tex = _assets.Texture("images/coinbank.png");
        if (tex == null) return;
        var alpha = Math.Clamp(_coinBankFadeCount / 15f, 0f, 1f);
        var pos = new Vector2(450f, 599f - tex.GetHeight());
        canvas.DrawTexture(tex, pos, new Color(1f, 1f, 1f, alpha));
        if (FontMoney == null) return;
        // Board::DrawUICoinBank 7421-7424: ContinuumBold14, RGB(180,255,90), right
        // aligned to posX+116 at baseline posY+24. This is the sale's ONLY wallet readout.
        var label = CoinRules.GetMoneyString(_profile.Coins);
        DrawFontBaselineRight(canvas, FontMoney, label, pos.X + 116f, pos.Y + 24f, 1f,
            new Color(MoneyTextColor.R, MoneyTextColor.G, MoneyTextColor.B, alpha));
    }

    private void DrawLevelTitle(CanvasItem canvas)
    {
        // Board::DrawLevel 6800-6851 runs for SCENE_PLAYING incl. Zen Garden. Its title is
        // GetCurrentChallengeDef().mChallengeName = [ZEN_GARDEN], FONT_HOUSEOFTERROR16,
        // RGB(224,187,98), right aligned at (780,595); ZEN_FADING slides it +0..50 px.
        // EN uses FONT_HOUSEOFTERROR16; CN uses cn19 (HouseofTerror16 lacks all CJK glyphs).
        var font = FontLevelTitle;
        if (font == null) return;
        var text = _strings.Get("ZEN_GARDEN", "Zen Garden");
        if (string.IsNullOrEmpty(text)) return;
        DrawFontBaselineRight(canvas, font, text, 780f, 595f + FadeLevelY, 1f, DialogTextColor);
    }

    // ================================================================== advice band

    private void DrawAdviceBand(CanvasItem canvas)
    {
        if (string.IsNullOrEmpty(_adviceKey)) return;
        var text = _strings.Get(_adviceKey);
        if (string.IsNullOrEmpty(text)) return;
        var font = FontAdvice;
        if (font == null) return;
        var (bandY, bandHeight) = AdviceBandGeometry(_adviceBandStyle);
        var span = WsSpan();
        var centreX = span.GetCenter().X;
        // MessageWidget::Draw 413-422: 800x(h) RGBA(0,0,0,128) band, then text centred in
        // the rect shifted up by -4. The band geometry is fixed per MessageStyle.
        canvas.DrawRect(new Rect2(span.Position.X, bandY, span.Size.X, bandHeight),
            new Color(0f, 0f, 0f, 128f / 255f));

        var cnV2 = IsChinese;
        var scale = cnV2 ? CnV2FontText.AdviceScale : 1f;
        // PvzpDrawStringWrapped honours manual newlines; trim stray CR/edge spaces.
        var wrapped = ZenStrings.Wrap(font, text.Replace("\r", string.Empty).Trim(), span.Size.X, scale);
        var lines = new List<string>(wrapped.Count);
        foreach (var raw in wrapped)
        {
            var line = raw.Trim();
            if (line.Length > 0) lines.Add(line);
        }
        if (lines.Count == 0) return;
        var lineSpacing = font.LineHeight * scale;
        var glyphHeight = AdviceGlyphHeight(font) * scale;
        var inkBlock = glyphHeight + (lines.Count - 1) * lineSpacing;
        var bounds0 = font.InkBounds(lines[0], scale);
        float firstInkTop;
        if (cnV2)
        {
            firstInkTop = bandY + MathF.Floor((bandHeight - inkBlock) * 0.5f + CnV2FontText.AdviceYAdjust);
        }
        else
        {
            // PvzpDrawStringWrapped vertical centring (HouseofTerror28 ascentPadding=3).
            var blockHeight = inkBlock - 3f;
            var shift = (int)((bandHeight - blockHeight) / 2f);
            var firstOriginY = bandY - 4f + shift + (font.Base - 3f);
            firstInkTop = firstOriginY + bounds0.Top;
        }
        var color = AdviceColorAt(_sessionTick);
        // MessageWidget 402-406 copies the pulsing alpha into the text/outline colours;
        // the band stays at its fixed 128 alpha.
        for (var i = 0; i < lines.Count; i++)
        {
            var line = lines[i];
            var b = font.InkBounds(line, scale);
            var inkLeft = cnV2
                ? centreX - CnV2FontText.Measure(font, line, scale) * 0.5f + b.Left + CnV2FontText.AdviceXAdjust
                : centreX - (b.Right - b.Left) * 0.5f;
            var inkTop = firstInkTop + i * lineSpacing + (b.Top - bounds0.Top);
            if (cnV2)
                CnV2FontText.DrawWithOutline(canvas, font, line, new Vector2(inkLeft, inkTop), scale, color, Colors.Black, 1);
            else
                font.Draw(canvas, line, new Vector2(inkLeft, inkTop), scale, color);
        }
    }

    // ================================================================== Crazy Dave bubble

    private void DrawDaveBubble(CanvasItem canvas)
    {
        if (_daveMessageIndex < 0 && !_sellDialogOpen) return;
        var raw = _daveMessageIndex >= 0 ? _daveText : _sellDaveText;
        if (string.IsNullOrEmpty(raw)) return;
        const float bx = DaveRules.BubbleX, by = DaveRules.BubbleY;
        var bubble = _assets.Texture("images/Store_SpeechBubble2.png");
        if (bubble != null) canvas.DrawTexture(bubble, new Vector2(bx, by));
        else canvas.DrawRect(new Rect2(bx, by, 280f, 183f), new Color(1f, 1f, 0.9f, 0.9f));

        // LawnApp::DrawCrazyDave 2991-3043: bubble (285,20), wrapped black text in
        // (310,26,233,144), centred vertically; optional Pico129 prompt centred at (424,160).
        var style = DaveRules.Classify(raw, IsChinese);
        var display = DaveRules.DisplayText(raw.Replace("\r", string.Empty));
        var font = IsChinese ? _assets.Font("cn36") ?? _loc?.HintFont : _assets.Font("BrianneTod16") ?? _loc?.Font;
        if (font != null && display.Length > 0)
        {
            var cnV2 = IsChinese;
            var scale = cnV2 ? CnV2FontText.DialogScale : 1f;
            var rect = new Rect2(bx + DaveRules.BubbleTextRelX, by + DaveRules.BubbleTextRelY,
                DaveRules.BubbleTextWidth, DaveRules.BubbleTextHeight);
            if (style.Shake && cnV2) { /* message classification has no random phase here */ }
            else if (style.Shake) { rect.Position += new Vector2((_sessionTick & 1), ((_sessionTick >> 1) & 1)); }
            var lines = ZenStrings.Wrap(font, display, rect.Size.X, scale);
            var lineHeight = Math.Max(10f, font.LineHeight * scale);
            var total = lines.Count * lineHeight;
            var top = rect.Position.Y + MathF.Max(0f, (rect.Size.Y - total) * 0.5f);
            for (var i = 0; i < lines.Count; i++)
            {
                var line = lines[i];
                if (line.Length == 0) continue;
                var width = cnV2 ? CnV2FontText.Measure(font, line, scale) : font.Measure(line, scale);
                var x = rect.Position.X + (rect.Size.X - width) * 0.5f + (cnV2 ? CnV2FontText.DialogXAdjust : 0f);
                if (cnV2) CnV2FontText.Draw(canvas, font, line, new Vector2(x, top + i * lineHeight), scale, Colors.Black);
                else font.Draw(canvas, line, new Vector2(x, top + i * lineHeight), scale, Colors.Black);
            }
        }
        // _sellDaveText is already display-cleaned and no longer carries its {NO_CLICK} tag;
        // the ZEN_SELL template always has {NO_CLICK} (CrazyDave_1700) so never show a prompt.
        if (!style.NoClick && !_sellDialogOpen)
        {
            if (IsChinese)
            {
                var promptFont = _assets.Font("cn12") ?? _loc?.SmallFont;
                if (promptFont != null)
                {
                    const string prompt = "点击继续";
                    const float scale = CnV2FontText.PromptScale;
                    var bounds = promptFont.InkBounds(prompt, scale);
                    var width = CnV2FontText.Measure(promptFont, prompt, scale);
                    var cx = bx + DaveRules.ClickPromptRelX + CnV2FontText.PromptXAdjust;
                    CnV2FontText.Draw(canvas, promptFont, prompt,
                        new Vector2(cx - width * 0.5f + bounds.Left, by + DaveRules.ClickPromptRelY + bounds.Top),
                        scale, Colors.Black);
                }
            }
            else
            {
                var promptFont = _assets.Font("Pico129");
                DrawFontBaselineCentered(canvas, promptFont, "click to continue",
                    bx + DaveRules.ClickPromptRelX, by + DaveRules.ClickPromptRelY, 1f, Colors.Black);
            }
        }
    }

    // ================================================================== sell LawnDialog

    private readonly record struct SellDialogLayout(Rect2 Rect, Rect2 YesRect, Rect2 NoRect,
        List<string> Lines, int FontY, int AreaY, int Spacing);

    private SellDialogLayout BuildSellDialogLayout()
    {
        var title = _strings.Get("ZEN_SELL_HEADER", "Are you sure?");
        var body = _strings.Get("ZEN_SELL_LINES", "Sell this plant to Crazy Dave?");
        var titleFont = FontDialogTitle;
        var bodyFont = FontDialogBody;
        // LawnDialog::CalcSize (LawnDialog.cpp 83-139) with mContentInsets(36,35,46,36).
        var w = 36 + 46;
        if (!string.IsNullOrEmpty(title) && titleFont != null)
            w += (int)MathF.Round(titleFont.Measure(title, 1f));
        const int tileW = 93, minImageWidth = 107 + 120 + 93, minImageHeight = 97 + 112 + 45;
        if (w <= minImageWidth) w = minImageWidth;
        else
        {
            var extra = (w - minImageWidth) % tileW;
            if (extra > 0) w += tileW - extra;
        }
        var h = 35 + 36 + 45;
        if (!string.IsNullOrEmpty(title) && titleFont != null) h += titleFont.LineHeight + 10;
        var lines = new List<string>();
        if (!string.IsNullOrEmpty(body) && bodyFont != null)
        {
            w += tileW;
            var basicWidth = w - 36 - 46 - 4;
            lines = ZenStrings.Wrap(bodyFont, body, basicWidth, 1f);
            var wrappedHeight = (lines.Count - 1) * bodyFont.LineHeight + (bodyFont.LineHeight - bodyFont.Base);
            if (wrappedHeight < 0) wrappedHeight = 0;
            h += wrappedHeight + 30;
        }
        h += 24; // Dialog ctor: no component image -> mButtonHeight=24
        if (h < minImageHeight) h = minImageHeight;
        else
        {
            var extra = (h - minImageHeight) % 54;
            if (extra > 0) h += 54 - extra;
        }
        // LawnApp::CenterDialog then ZenGarden::MouseDownWithMoneySign mX+=120,mY+=60.
        var ox = (800 - w) / 2 + 120;
        var oy = (600 - h) / 2 + 60;
        // LawnDialog::Resize 232-265: button area starts at Left-5=31, spans
        // w-Right-Left+8, button height 46, min width 36+35, middle tile 46, gap 8.
        const int areaX = 36 - 5;
        var ay = h - 36 - 46 + 2;
        var aw = w - 46 - 36 + 8;
        var extraW = (aw - 10) / 2 - 46 - 71 + 1;
        if (extraW <= 0) extraW = 0;
        else { var rem = extraW % 46; if (rem > 0) extraW += 46 - rem; }
        var bw = 71 + extraW;
        var yes = new Rect2(ox + areaX, oy + ay, bw, 46);
        var no = new Rect2(ox + areaX + aw - bw, oy + ay, bw, 46);

        var fontY = 35 + 45;
        if (!string.IsNullOrEmpty(title) && titleFont != null)
        {
            var offsetY = fontY + titleFont.Base;
            fontY = offsetY - titleFont.Base + titleFont.LineHeight + 10;
        }
        var spacing = bodyFont?.LineHeight ?? 24;
        var lh = bodyFont != null && lines.Count > 0
            ? (lines.Count - 1) * spacing + (bodyFont.LineHeight - bodyFont.Base) : 0;
        var areaHeight = h - 36 - 24 - fontY - 55;
        var textAreaY = fontY + (areaHeight - lh) / 2;
        return new SellDialogLayout(new Rect2(ox, oy, w, h), yes, no, lines, fontY, textAreaY, spacing);
    }

    private void DrawStoneDialogFrame(CanvasItem canvas, Rect2 panel)
    {
        var x = panel.Position.X; var y = panel.Position.Y; var w = (int)panel.Size.X; var h = (int)panel.Size.Y;
        var tl = _assets.Texture("images/dialog_topleft.png"); var tm = _assets.Texture("images/dialog_topmiddle.png"); var tr = _assets.Texture("images/dialog_topright.png");
        var cl = _assets.Texture("images/dialog_centerleft.png"); var cm = _assets.Texture("images/dialog_centermiddle.png"); var cr = _assets.Texture("images/dialog_centerright.png");
        var bl = _assets.Texture("images/dialog_bottomleft.png"); var bm = _assets.Texture("images/dialog_bottommiddle.png"); var br = _assets.Texture("images/dialog_bottomright.png");
        var header = _assets.Texture("images/dialog_header.png");
        if (tl == null || tm == null || tr == null || cl == null || cm == null || cr == null || bl == null || bm == null || br == null)
        {
            canvas.DrawRect(panel, new Color(0.20f, 0.22f, 0.16f, 0.97f));
            canvas.DrawRect(panel, new Color(0.62f, 0.58f, 0.34f), false, 3f);
            return;
        }
        var repeatX = (w - (int)tr.GetWidth() - (int)tl.GetWidth()) / Math.Max(1, (int)tm.GetWidth());
        var repeatY = (h - (int)tl.GetHeight() - (int)bl.GetHeight() - 45) / Math.Max(1, (int)cl.GetHeight());
        var px = x; var py = y + 45f;
        canvas.DrawTexture(tl, new Vector2(px, py)); px += tl.GetWidth();
        for (var i = 0; i < repeatX; i++) { canvas.DrawTexture(tm, new Vector2(px, py)); px += tm.GetWidth(); }
        canvas.DrawTexture(tr, new Vector2(px, py));
        py += tr.GetHeight();
        for (var row = 0; row < repeatY; row++)
        {
            px = x;
            canvas.DrawTexture(cl, new Vector2(px, py)); px += cl.GetWidth();
            for (var i = 0; i < repeatX; i++) { canvas.DrawTexture(cm, new Vector2(px, py)); px += cm.GetWidth(); }
            canvas.DrawTexture(cr, new Vector2(px, py));
            py += cl.GetHeight();
        }
        px = x;
        canvas.DrawTexture(bl, new Vector2(px, py)); px += bl.GetWidth();
        for (var i = 0; i < repeatX; i++) { canvas.DrawTexture(bm, new Vector2(px, py)); px += bm.GetWidth(); }
        canvas.DrawTexture(br, new Vector2(px, py));
        if (header != null)
            canvas.DrawTexture(header, new Vector2(x + (w - (int)header.GetWidth()) / 2 - 5, y));
    }

    private void DrawSellDialog(CanvasItem canvas)
    {
        if (!_sellDialogOpen) return;
        var layout = BuildSellDialogLayout();
        var rect = layout.Rect;
        // Sexy modal LawnDialog draws only its stone frame and children. It does NOT
        // dim the board and uses no dark-green custom panel or gold 3px outline.
        DrawStoneDialogFrame(canvas, rect);
        var title = _strings.Get("ZEN_SELL_HEADER", "Are you sure?");
        var body = _strings.Get("ZEN_SELL_LINES", "Sell this plant to Crazy Dave?");
        if (FontDialogTitle != null && title.Length > 0)
            DrawFontBaselineCentered(canvas, FontDialogTitle, title, rect.Position.X + rect.Size.X * 0.5f,
                rect.Position.Y + 35f + 45f + FontDialogTitle.Base, 1f, DialogTextColor);
        if (FontDialogBody != null && layout.Lines.Count > 0)
        {
            var bodyFont = FontDialogBody;
            for (var i = 0; i < layout.Lines.Count; i++)
            {
                if (layout.Lines[i].Length == 0) continue;
                DrawFontBaselineLeft(canvas, bodyFont, layout.Lines[i], rect.Position.X + 38f,
                    rect.Position.Y + layout.AreaY + bodyFont.Base + i * layout.Spacing, 1f, DialogTextColor);
            }
        }
        var yesHover = _pointerInside && layout.YesRect.HasPoint(_pointer);
        var noHover = _pointerInside && layout.NoRect.HasPoint(_pointer);
        var yesLabel = _strings.Get("DIALOG_BUTTON_YES", "YES");
        var noLabel = _strings.Get("DIALOG_BUTTON_NO", "NO");
        StoneButtonArt.Draw(canvas, layout.YesRect, yesLabel, _sellPressedButton == 0 && yesHover, yesHover, IsChinese,
            ZenButtonTexture, name => _assets.Font(name), new Color(0f, 214f / 255f, 0f), new Color(0f, 1f, 0f));
        StoneButtonArt.Draw(canvas, layout.NoRect, noLabel, _sellPressedButton == 1 && noHover, noHover, IsChinese,
            ZenButtonTexture, name => _assets.Font(name), new Color(0f, 214f / 255f, 0f), new Color(0f, 1f, 0f));
    }

    private Texture2D? ZenButtonTexture(string name)
    {
        if (string.IsNullOrEmpty(name)) return null;
        var path = name.StartsWith("images/", StringComparison.OrdinalIgnoreCase) ? name : "images/" + name;
        return _assets.HasFile(path) ? _assets.Texture(path) : null;
    }

    // ================================================================== tooltip widget

    private static string TooltipKeyFor(ZenTool tool) => tool switch
    {
        ZenTool.WateringCan => "WATERING_CAN_TOOLTIP",
        ZenTool.Fertilizer => "FERTILIZER_TOOLTIP",
        ZenTool.BugSpray => "BUG_SPRAY_TOOLTIP",
        ZenTool.Phonograph => "PHONOGRAPH_TOOLTIP",
        ZenTool.Chocolate => "CHOCOLATE_TOOLTIP",
        ZenTool.GardeningGlove => "GLOVE_TOOLTIP",
        ZenTool.MoneySign => "MONEY_SIGN_TOOLTIP",
        ZenTool.WheelBarrow => "WHEELBARROW_TOOLTIP",
        ZenTool.NextGarden => "NEXT_GARDEN_TOOLTIP",
        _ => string.Empty,
    };

    private (ZenTool Tool, string Text, float CenterX, float Y)? ActiveTooltip()
    {
        if (!_pointerInside || !CanInteractWithBoardButtons) return null;
        var p = WsLeftHud(_pointer);
        foreach (var tool in ZenToolOrder)
        {
            if (!IsToolUsable(tool)) continue;
            if (tool == ZenTool.NextGarden && !MenuButtonVisible) continue;
            if (!ToolRect(tool).HasPoint(p)) continue;
            var text = _strings.Get(TooltipKeyFor(tool), string.Empty);
            if (string.IsNullOrEmpty(text)) return null;
            var cx = tool == ZenTool.NextGarden ? 599f : ToolRect(tool).Position.X + 35f;
            // The left tool group is shifted -O in widescreen (the original 4:3 cx is unchanged).
            return (tool, text, cx - WsOffsetX, tool == ZenTool.NextGarden ? 52f : 72f);
        }
        return null;
    }

    // ToolTipWidget::GetLines: word wrap at spaces/newlines using PICO129 char advances.
    private static List<string> WrapTooltip(MenuFont font, string text, float limit)
    {
        var lines = new List<string>();
        var start = 0; var i = 0; var lineWidth = 0f;
        while (i < text.Length)
        {
            while (i < text.Length && text[i] != ' ' && text[i] != '\n')
            {
                lineWidth += font.Measure(text[i].ToString(), 1f);
                i++;
            }
            if (i != text.Length && lineWidth < limit && text[i] != '\n')
            {
                lineWidth += font.Measure(text[i].ToString(), 1f);
                i++;
            }
            else
            {
                lines.Add(text.Substring(start, i - start));
                lineWidth = 0f;
                if (i < text.Length && text[i] == '\n') i++;
                while (i < text.Length && text[i] == ' ') i++;
                start = i;
            }
        }
        return lines;
    }

    private void DrawTooltip(CanvasItem canvas)
    {
        // Board::UpdateToolTip 3362-3457 + ToolTipWidget::Draw 119-189. The four tooltip
        // kinds used in Zen all have empty title/warning: pale-yellow box, 1px black
        // border, PICO129 black centre-aligned lines (CN V2 small face cn12).
        var active = ActiveTooltip();
        if (active == null) return;
        var font = IsChinese ? _assets.Font("cn12") ?? _loc?.SmallFont : _assets.Font("Pico129");
        if (font == null) return;
        var text = active.Value.Text.Replace("\r", string.Empty);
        var lines = WrapTooltip(font, text, 100f);
        if (lines.Count == 0) return;
        var maxWidth = 0f;
        foreach (var line in lines) maxWidth = MathF.Max(maxWidth, font.Measure(line, 1f));
        var width = maxWidth + 10f;
        var ascent = font.Base;
        var height = 6f + lines.Count * ascent + lines.Count * 2f - 2f;
        var span = WsSpan();
        var posX = active.Value.CenterX - width * 0.5f;
        if (posX < span.Position.X) posX = span.Position.X;
        else if (posX + width > span.End.X) posX = span.End.X - width;
        var posY = active.Value.Y;
        if (posY < 0f) posY = 0f;
        else if (posY + height > 600f) posY = 600f - height;
        canvas.DrawRect(new Rect2(posX, posY, width, height), TooltipBackColor);
        canvas.DrawRect(new Rect2(posX, posY, width - 1f, height - 1f), Colors.Black, false, 1f);
        var baseline = posY + 1f + ascent;
        foreach (var line in lines)
        {
            DrawFontBaselineCentered(canvas, font, line, posX + width * 0.5f, baseline, 1f, Colors.Black);
            baseline += ascent + 2f;
        }
    }

    // ================================================================== cursor (CursorObject::Update/Draw)

    // CursorObject::Update (1051 CursorObject.cpp 39-63) is a Widget positioned at
    // mX = mLastMouseX - 25; mY = mLastMouseY - 35.  Board::Draw calls
    // mCursorObject->BeginDraw(g), so Widget::Draw's Graphics is ALREADY translated by
    // that origin; every DrawImage x/y in CursorObject::Draw is relative to it.  The old
    // port treated the local x/y as relative to the mouse and was off by (+25,+35) for
    // every tool (gold reticle and every potted cursor preview included).
    internal static readonly Vector2 CursorWidgetOrigin = new(-25f, -35f);

    private static Vector2 CursorOffset(float localX, float localY) =>
        CursorWidgetOrigin + new Vector2(localX, localY);

    private Texture2D? _goldReticleTexture;
    private bool _goldReticleComposeAttempted;

    /// <summary>IMAGE_ZEN_GOLDTOOLRETICLE is a PopCap RGB+mask pair: Zen_GoldToolReticle.png
    /// is colour-only RGB (193x196, opaque); Zen_GoldToolReticle_.png is its luminance alpha
    /// mask (same size, mid-circle value 51/255, ring 255, outside 0). Sexy's resource loader
    /// applies the paired underscore mask. Drawing the colour image directly produced the
    /// solid grey/white square (the v1.0.11 screenshot). Compose an RGBA8 ImageTexture once,
    /// preserving the colour RGB and using the mask's red/luminance byte as alpha.</summary>
    internal Texture2D? GoldReticleTexture()
    {
        if (_goldReticleComposeAttempted) return _goldReticleTexture;
        _goldReticleComposeAttempted = true;
        var colorTexture = _assets.Texture("images/Zen_GoldToolReticle.png");
        if (colorTexture == null) return null;
        var maskTexture = _assets.Texture("images/Zen_GoldToolReticle_.png");
        if (maskTexture == null)
        {
            GD.PushWarning("ZEN cursor: Zen_GoldToolReticle_.png missing; keeping original opaque reticle");
            _goldReticleTexture = colorTexture;
            return _goldReticleTexture;
        }
        var colorImage = colorTexture.GetImage();
        var maskImage = maskTexture.GetImage();
        if (colorImage == null || maskImage == null)
        {
            _goldReticleTexture = colorTexture;
            return _goldReticleTexture;
        }
        var w = colorImage.GetWidth(); var h = colorImage.GetHeight();
        if (maskImage.GetWidth() != w || maskImage.GetHeight() != h)
        {
            GD.PushWarning($"ZEN cursor: reticle alpha mask {maskImage.GetWidth()}x{maskImage.GetHeight()} != RGB {w}x{h}");
            _goldReticleTexture = colorTexture;
            return _goldReticleTexture;
        }
        var rgba = Image.CreateEmpty(w, h, false, Image.Format.Rgba8);
        for (var y = 0; y < h; y++)
            for (var x = 0; x < w; x++)
            {
                var rgb = colorImage.GetPixel(x, y);
                var mask = maskImage.GetPixel(x, y).R; // ._ png is neutral gray; luminance == R.
                rgba.SetPixel(x, y, new Color(rgb.R, rgb.G, rgb.B, mask));
            }
        _goldReticleTexture = ImageTexture.CreateFromImage(rgba);
        GD.Print($"ZEN cursor gold reticle alpha composed {w}x{h} alpha=RGB*underscore-mask mid=51/255 ring=255");
        return _goldReticleTexture;
    }

    private void DrawCursor(CanvasItem canvas)
    {
        if (_cursorTool == null || !_pointerInside) return;
        var p = _pointer + CursorWidgetOrigin;
        switch (_cursorTool.Value)
        {
            case ZenTool.WateringCan:
                if (ZenGardenProfiles.GetInventory(_profile).HasGoldWateringCan)
                {
                    var ret = GoldReticleTexture();
                    if (ret != null) canvas.DrawTexture(ret, p + new Vector2(-62f, -37f));
                    DrawImageTinted(canvas, "images/WateringCanGold.png", p + new Vector2(-3f, 12f), Colors.White);
                }
                else
                {
                    DrawImageTinted(canvas, "images/WateringCan.png", p + new Vector2(-3f, 12f), Colors.White);
                }
                break;
            case ZenTool.Fertilizer:
                DrawImageTinted(canvas, "images/Fertilizer.png", p + new Vector2(-15f, 0f), Colors.White);
                break;
            case ZenTool.BugSpray:
                // CursorObject.cpp 95-97: IMAGE_BUG_SPRAY (=images/bug_spray.png, 72x72).
                DrawImageTinted(canvas, "images/bug_spray.png", p + new Vector2(-9f, -1f), Colors.White);
                break;
            case ZenTool.Phonograph:
                DrawImageTinted(canvas, "images/Phonograph.png", p + new Vector2(-17f, 10f), Colors.White);
                break;
            case ZenTool.Chocolate:
                DrawImageTinted(canvas, "images/chocolate.png", p + new Vector2(-2f, -8f), Colors.White);
                break;
            case ZenTool.GardeningGlove:
                // CURSOR_TYPE_GLOVE draws the glove; PLANT_FROM_GLOVE (dragging) does not.
                if (_gloveIndex < 0)
                    DrawImageTinted(canvas, "images/Zen_GardenGlove.png", p + new Vector2(-17f, 15f), Colors.White);
                break;
            case ZenTool.MoneySign:
                DrawImageTinted(canvas, "images/Zen_MoneySign.png", p + new Vector2(-17f, -10f), Colors.White);
                break;
            case ZenTool.WheelBarrow:
                if (!_cartCursorFromGlove)
                {
                    var hasPlant = State != null && ZenGardenRules.GetPottedPlantInWheelbarrow(State) >= 0;
                    DrawImageTinted(canvas, "images/Zen_WheelBarrow.png",
                        p + new Vector2(-20f, hasPlant ? -23f : -30f), Colors.White);
                }
                break;
        }
    }
}
