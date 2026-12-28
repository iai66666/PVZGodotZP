using System;
using System.Collections.Generic;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Core.ZenGarden;
using PVZGodotZP.UI;
using PVZGodotZP.UI.Menus;

namespace PVZGodotZP.Level;

public partial class ZenGardenScene
{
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
            return;
        }
        var tex = BackdropTexture(_garden);
        if (tex != null)
            ZenBackdropDraw.Draw(canvas, tex, half);
        else
            canvas.DrawRect(WsSpan(), new Color(0.10f, 0.14f, 0.11f)); // explicit fallback; missing image is logged
    }

    private void DrawOverlayLayer(CanvasItem canvas)
    {
        if (!_started || _assetsFailed) return;
        // Background_greenhouse_overlay is additive over GREENHOUSE and ZOMBIQUARIUM (our aquarium);
        // the mushroom garden has no overlay (Board.cpp:7368-7377).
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

    // ================================================================== HUD

    private void DrawHudLayer(CanvasItem canvas)
    {
        if (!_started || _assetsFailed) return;
        DrawPlantOverlays(canvas);
        DrawToolbar(canvas);
        DrawRightHud(canvas);
        DrawAdviceBand(canvas);
        DrawDaveBubble(canvas);
        DrawSellDialog(canvas);
        DrawCursor(canvas);
    }

    /// <summary>Plant::DrawShadow (E22): main-garden potted plants have NO shadow; the
    /// mushroom and aquarium gardens draw the original 86x36 plantshadow.png per placed
    /// plant using actors.json Shadow offsets/scales (parameter mX+offX, mY+offY; centre-scaled
    /// top-left when scale != 1).</summary>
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

    private Rect2 ScreenRect => new(0f, 0f, RefWidth, RefHeight);

    private bool PointerIn(Rect2 contentRect, bool rightGroup = false)
    {
        if (!_pointerInside) return false;
        return contentRect.HasPoint(rightGroup ? WsRightHud(_pointer) : _pointer);
    }

    // ---- plant needs overlays (E16): bubble at (50,0), 30x30 cel of zen_need_icons at 61,7 etc.

    private void DrawPlantOverlays(CanvasItem canvas)
    {
        var bubble = _assets.Texture("images/plantspeechbubble.png");
        var icons = _assets.Texture("images/zen_need_icons.png");
        var drop = _assets.Texture("images/waterdrop.png");
        foreach (var v in _views)
        {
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
            if (_highlightedPlants.Contains(v.Index))
                canvas.DrawRect(new Rect2(v.PixelX, v.PixelY, 80f, 85f), new Color(1f, 1f, 1f, 0.20f), false, 2f);
        }
    }

    // ---- tools (F02-F04) ---------------------------------------------------------

    internal static float ZenCurveS(float t) => 3f * t * t - 2f * t * t * t;

    internal static float AnimateEaseInOut(float timeStart, float timeEnd, float timeAge, float posStart, float posEnd)
    {
        if (MathF.Abs(timeEnd - timeStart) < 0.0001f) return posEnd;
        var t = Mathf.Clamp((timeAge - timeStart) / (timeEnd - timeStart), 0f, 1f);
        var warped = ZenCurveS(ZenCurveS(t));
        return posStart + (posEnd - posStart) * warped;
    }

    internal float FadeOffsetY => _zenFading ? AnimateEaseInOut(50f, 0f, _stateCounter, 0f, -72f) : 0f;
    internal float FadeMenuY => _zenFading ? AnimateEaseInOut(50f, 0f, _stateCounter, -10f, -50f) : -10f;
    internal float FadeStoreX => _zenFading ? AnimateEaseInOut(50f, 0f, _stateCounter, 678f, 800f) : 678f;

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
            if (_cursorTool == tool)
                continue; // held cursor hides the icon (Board.cpp:6917)
            var hover = CanInteractWithBoardButtons && rect.HasPoint(WsLeftHud(_pointer)) && _pointerInside;
            if (hover)
                canvas.DrawRect(new Rect2(x + 2f, y + 2f, 66f, 68f), new Color(1f, 1f, 1f, 0.16f), false, 2f);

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
                    {
                        var pulse = 0.55f + 0.45f * MathF.Sin(_sessionTick * 0.25f);
                        tint = new Color(1f, 1f, 1f, pulse);
                    }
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
                    DrawImageTinted(canvas, "images/Zen_GardenGlove.png", new Vector2(x - 6f, y - 4f), Colors.White);
                    break;
                case ZenTool.MoneySign:
                    DrawImageTinted(canvas, "images/Zen_MoneySign.png", new Vector2(x - 5f, y - 4f), Colors.White);
                    break;
                case ZenTool.WheelBarrow:
                {
                    var cartIndex = State != null ? ZenGardenRules.GetPottedPlantInWheelbarrow(State) : -1;
                    if (cartIndex >= 0 && _cursorTool != ZenTool.WheelBarrow)
                    {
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

        // Tutorial arrow above the watering can (Shown at GetZenButtonRect(WATERING_CAN)+(10,10)).
        if (_tutorialArrowWatering)
        {
            // Board::TutorialArrowShow(buttonRect.x+10, buttonRect.y+10) -> AddTodParticle(
            // PARTICLE_SEED_PACKET_PICK): Arrow emitterOffset (25,80) = arrow centre at button
            // +(35,90); particleStretch=-1 flips IMAGE_DOWNARROW vertically; y bobs 0..10 over
            // a 40-tick CURVE_EASE_IN_OUT_WEAK cycle; particle rgb (1,.9,.4). Same helper
            // semantics as LevelScene's Dave arrow.
            var wr = ToolRect(ZenTool.WateringCan);
            var arrow = _assets.Texture("images/DownArrow.png");
            if (arrow != null)
            {
                var phase = (_sessionTick % 40) / 40f;
                var tri = phase <= 0.5f ? phase * 2f : (1f - phase) * 2f;
                var weak = tri * tri * (3f - 2f * tri);
                var center = new Vector2(wr.Position.X + 35f, wr.Position.Y + 90f + offsetY + 10f * weak);
                _lastArrowCenter = center + new Vector2(-WsOffsetX, 0f);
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
        var text = $"x{charges}";
        FontCharges.DrawRightTop(canvas, text, new Vector2(x, y), 1f, Colors.White);
    }

    // ---- right HUD: menu stone / store button (content coordinates +O transform) ---------

    private void DrawRightHud(CanvasItem canvas)
    {
        canvas.DrawSetTransform(new Vector2(WsOffsetX, 0f), 0f, Vector2.One);
        var rightPointer = WsRightHud(_pointer);
        var menuY = FadeMenuY;
        if (MenuButtonVisible)
        {
            var rect = new Rect2(MenuButtonRect.Position.X, menuY, MenuButtonRect.Size.X, MenuButtonRect.Size.Y);
            var hit = new Rect2(MenuButtonRect.Position.X, 0f, MenuButtonRect.Size.X, 36f);
            var hover = _pointerInside && CanInteractWithBoardButtons && hit.HasPoint(rightPointer);
            var label = (_strings.Get(_tutorialMode ? "CONTINUE_BUTTON" : "MAIN_MENU_BUTTON") ?? "Menu").Trim();
            var modulate = Colors.White;
            if (_tutorialMode && _tutorialState == ZenTutorialState.Completed)
            {
                var pulse = 0.62f + 0.38f * MathF.Abs(MathF.Sin(_sessionTick * 0.11f));
                modulate = new Color(1f, 1f, 1f, pulse);
            }
            StoneButtonArt.Draw(canvas, rect, label, false, hover, IsChinese,
                ZenButtonTexture, name => _assets.Font(name),
                new Color(0f, 214f / 255f, 0f), new Color(0f, 1f, 0f), null);
            if (_tutorialMode && _tutorialState == ZenTutorialState.Completed)
                DrawTopRightPulseOverlay(canvas, rect, modulate.A);
        }
        if (StoreButtonVisible)
        {
            var sx = FadeStoreX;
            var rect = new Rect2(sx, StoreButtonRect.Position.Y, 109f, 40f);
            var hover = _pointerInside && StoreButtonUsable && CanInteractWithBoardButtons &&
                        new Rect2(StoreButtonRect.Position.X, StoreButtonRect.Position.Y, 109f, 40f).HasPoint(rightPointer);
            var tex = _assets.Texture(hover ? "images/zenshopbutton_highlight.png" : "images/zenshopbutton.png");
            if (tex != null) canvas.DrawTextureRect(tex, rect, false);
        }
        canvas.DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
    }

    private void DrawTopRightPulseOverlay(CanvasItem canvas, Rect2 rect, float alpha)
    {
        canvas.DrawRect(rect.Grow(-2f), new Color(1f, 1f, 0.7f, (1f - alpha) * 0.3f), false, 2f);
    }

    // ---- advice band (MessageWidget) ----------------------------------------------------

    private void DrawAdviceBand(CanvasItem canvas)
    {
        if (string.IsNullOrEmpty(_adviceKey)) return;
        var text = _strings.Get(_adviceKey);
        if (string.IsNullOrEmpty(text)) return;
        var font = FontAdvice;
        if (font == null) return;
        var scale = IsChinese ? 0.72f : 0.82f;
        var span = WsSpan();
        var width = MathF.Min(span.Size.X - 32f, 760f);
        var lines = ZenStrings.Wrap(font, text.Trim(), width, scale);
        var lineHeight = font.LineHeight * scale;
        var height = MathF.Max(46f, lines.Count * lineHeight + 14f);
        var bandY = 600f - height - 12f;
        // The original advice band spans the visible screen and is centred (J08).
        canvas.DrawRect(new Rect2(span.Position.X, bandY, span.Size.X, height), new Color(0f, 0f, 0f, 0.55f));
        var centreX = span.GetCenter().X;
        var top = bandY + 7f;
        foreach (var line in lines)
        {
            if (line.Length == 0) { top += lineHeight; continue; }
            var w = font.Measure(line, scale);
            var pos = new Vector2(centreX - w * 0.5f, top);
            font.DrawWithOutline(canvas, line, pos, scale, new Color(1f, 0.97f, 0.82f), Colors.Black, 1);
            top += lineHeight;
        }
    }

    // ---- Crazy Dave bubble --------------------------------------------------------------

    private void DrawDaveBubble(CanvasItem canvas)
    {
        if (_daveMessageIndex < 0 && !_sellDialogOpen) return;
        // ZEN sell: CrazyDaveTalkMessage(GetCrazyDaveText(1700) with {SELL_PRICE}/{PLANT_TYPE}).
        var bubbleText = _daveMessageIndex >= 0 ? _daveText : _sellDaveText;
        var bubble = _assets.Texture("images/Store_SpeechBubble2.png");
        const float bx = 285f, by = 20f;
        if (bubble != null) canvas.DrawTexture(bubble, new Vector2(bx, by));
        else canvas.DrawRect(new Rect2(bx, by, 280f, 183f), new Color(1f, 1f, 0.9f, 0.9f));
        var font = IsChinese ? _assets.Font("cn36") ?? _loc?.Font : _assets.Font("BrianneTod16") ?? _loc?.Font;
        if (font == null) return;
        var scale = IsChinese ? 0.5f : 1f;
        var lines = ZenStrings.Wrap(font, DaveRules.DisplayText(bubbleText).Replace("\r", string.Empty), 233f / scale, 1f);
        var lineHeight = Math.Max(10f, font.LineHeight * scale);
        var total = lines.Count * lineHeight;
        var top = by + 27f + MathF.Max(0f, (144f - total) * 0.5f);
        var rectX = bx + 25f;
        foreach (var line in lines)
        {
            if (line.Length == 0) { top += lineHeight; continue; }
            var w = font.Measure(line, scale);
            var x = rectX + (233f - w) * 0.5f;
            font.Draw(canvas, line, new Vector2(x, top), scale, Colors.Black);
            top += lineHeight;
        }
        var prompt = IsChinese ? "点击继续" : "click to continue";
        var promptFont = _assets.Font("Pico129") ?? FontTiny;
        if (promptFont != null && _daveMessageIndex >= 0 && !_sellDialogOpen) // CRAZY_DAVE_1700 has {NO_CLICK}
        {
            var w = promptFont.Measure(prompt, 1f);
            promptFont.Draw(canvas, prompt, new Vector2(bx + 140f - w * 0.5f, by + 152f), 1f, Colors.Black);
        }
    }

    // ---- sell dialog (F16) ---------------------------------------------------------------

    private void DrawSellDialog(CanvasItem canvas)
    {
        if (!_sellDialogOpen) return;
        var rect = SellDialogRect;
        canvas.DrawRect(new Rect2(0f, 0f, 800f, 600f), new Color(0f, 0f, 0f, 0.35f));
        canvas.DrawRect(rect, new Color(0.20f, 0.22f, 0.16f, 0.97f));
        canvas.DrawRect(rect, new Color(0.62f, 0.58f, 0.34f, 1f), false, 3f);
        var title = _strings.Get("ZEN_SELL_HEADER", "Are you sure?");
        var body = _strings.Get("ZEN_SELL_LINES", "Sell this plant to Crazy Dave?");
        var plant = GetPlant(_sellIndex);
        var price = plant != null ? ZenGardenRules.GetPlantSellPrice(plant.Seed, plant.Age) : 0;
        if (FontDialogTitle != null)
        {
            var w = FontDialogTitle.Measure(title, 1f);
            FontDialogTitle.DrawWithOutline(canvas, title, new Vector2(rect.GetCenter().X - w * 0.5f, rect.Position.Y + 20f), 1f,
                new Color(0.88f, 0.73f, 0.38f), Colors.Black, 1);
        }
        if (FontDialogBody != null)
        {
            var lines = ZenStrings.Wrap(FontDialogBody, body, rect.Size.X - 44f, 1f);
            var y = rect.Position.Y + 72f;
            foreach (var line in lines)
            {
                var w = FontDialogBody.Measure(line, 1f);
                FontDialogBody.DrawWithOutline(canvas, line, new Vector2(rect.GetCenter().X - w * 0.5f, y), 1f, Colors.White, Colors.Black, 1);
                y += FontDialogBody.LineHeight;
            }
        }
        var yesHover = SellYesRect.HasPoint(_pointer);
        var noHover = SellNoRect.HasPoint(_pointer);
        DrawDialogButton(canvas, SellYesRect, "YES", yesHover);
        DrawDialogButton(canvas, SellNoRect, "NO", noHover);
    }

    private void DrawDialogButton(CanvasItem canvas, Rect2 rect, string label, bool hover)
    {
        StoneButtonArt.Draw(canvas, rect, label, false, hover, IsChinese,
            ZenButtonTexture, name => _assets.Font(name),
            new Color(0f, 214f / 255f, 0f), new Color(0f, 1f, 0f), null);
    }

    private Texture2D? ZenButtonTexture(string name)
    {
        if (string.IsNullOrEmpty(name)) return null;
        var path = name.StartsWith("images/", StringComparison.OrdinalIgnoreCase) ? name : "images/" + name;
        return _assets.HasFile(path) ? _assets.Texture(path) : null;
    }

    // ---- cursor (F19) ---------------------------------------------------------------------

    // ---- cursor (CursorObject::Draw, 1051 lines 71-214) ---------------------------------
    private void DrawCursor(CanvasItem canvas)
    {
        if (_cursorTool == null || !_pointerInside) return;
        var p = _pointer;
        switch (_cursorTool.Value)
        {
            case ZenTool.WateringCan:
                if (ZenGardenProfiles.GetInventory(_profile).HasGoldWateringCan)
                {
                    var ret = _assets.Texture("images/Zen_GoldToolReticle.png");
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
                // 1051 IMAGE_BUG_SPRAY (-9,-1): no separate image symbol exists in the slice;
                // the reanim's own bottle sprite is that art (DrawZenButtons uses the same).
                DrawImageTinted(canvas, "reanim/textures/reanim/ZenGarden_bugspray_bottle.png", p + new Vector2(-9f, -1f), Colors.White);
                break;
            case ZenTool.Phonograph:
                DrawImageTinted(canvas, "images/Phonograph.png", p + new Vector2(-17f, 10f), Colors.White);
                break;
            case ZenTool.Chocolate:
                DrawImageTinted(canvas, "images/chocolate.png", p + new Vector2(-2f, -8f), Colors.White);
                break;
            case ZenTool.GardeningGlove:
                // CURSOR_TYPE_PLANT_FROM_GLOVE draws only the potted preview (no glove image).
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
