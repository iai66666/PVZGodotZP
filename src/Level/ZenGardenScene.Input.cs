using System;
using System.Collections.Generic;
using Godot;
using PVZGodotZP.Core;
using PVZGodotZP.Core.ZenGarden;
using PVZGodotZP.UI.Menus;

namespace PVZGodotZP.Level;

public partial class ZenGardenScene
{
    private static readonly ZenTool[] ZenToolOrder =
    {
        ZenTool.WateringCan, ZenTool.Fertilizer, ZenTool.BugSpray, ZenTool.Phonograph,
        ZenTool.Chocolate, ZenTool.GardeningGlove, ZenTool.MoneySign, ZenTool.WheelBarrow,
        ZenTool.NextGarden,
    };

    // Sell dialog geometry (content coordinates; kept centred in widescreen, see Wide.cs).
    internal static readonly Rect2 SellDialogRect = new(250f, 172f, 300f, 228f);
    internal static readonly Rect2 SellYesRect = new(298f, 344f, 92f, 38f);
    internal static readonly Rect2 SellNoRect = new(410f, 344f, 92f, 38f);

    internal bool CanInteractWithBoardButtons =>
        !_zenFading && _cursorTool == null && !_sellDialogOpen && !_storeOpen && !_exitRequested &&
        _daveMessageIndex < 0;

    internal bool IsToolUsable(ZenTool tool) =>
        ZenGardenTools.CanUse(tool, _profile?.StorePurchases, _profile?.AdventureFinished ?? false);

    /// <summary>Board::GetZenButtonRect: x=30 when any tool is unavailable, x=0 when all are
    /// usable, plus 70 per earlier usable tool. Next Garden keeps its fixed x=564.</summary>
    internal Rect2 ToolRect(ZenTool tool)
    {
        if (tool == ZenTool.NextGarden)
            return new Rect2(NextGardenX, 0f, ToolSlotWidth, ToolSlotHeight);
        var allUsable = true;
        foreach (var t in ZenToolOrder)
            if (!IsToolUsable(t)) { allUsable = false; break; }
        var x = allUsable ? 0f : 30f;
        foreach (var t in ZenToolOrder)
        {
            if (t == tool) break;
            if (IsToolUsable(t)) x += 70f;
        }
        return new Rect2(x, 0f, ToolSlotWidth, ToolSlotHeight);
    }

    internal Rect2 MenuHitRect => new(MenuButtonRect.Position.X, 0f, MenuButtonRect.Size.X, 36f);

    public override void _GuiInput(InputEvent @event)
    {
        if (!_started || _assetsFailed) return;
        if (@event is InputEventMouseMotion motion)
        {
            if (_probe?.HasPointerOverride != true)
            {
                _pointer = motion.Position;
                _pointerInside = true;
            }
            if (!_sellDialogOpen && !_storeOpen) ResetFade(); // modal dialogs consume mouse move
            AcceptEvent();
        }
        else if (@event is InputEventMouseButton button &&
                 (button.ButtonIndex == MouseButton.Left || button.ButtonIndex == MouseButton.Right))
        {
            if (_probe?.HasPointerOverride != true)
            {
                _pointer = button.Position;
                _pointerInside = true;
            }
            if (button.Pressed)
                HandlePointerDown(_pointer, button.ButtonIndex == MouseButton.Right);
            AcceptEvent();
        }
    }

    private void HandlePointerDown(Vector2 p, bool right)
    {
        if (_storeOpen || HasStoreOverlay) return;
        if (_sellDialogOpen)
        {
            // The DoDialog(DIALOG_ZEN_SELL) widget consumes the click before Board::MouseDown;
            // so no board MouseDown/ResetFade here (and the 3000 counter keeps counting down).
            HandleSellDialogClick(p);
            return;
        }
        ResetFade();
        if (_daveMessageIndex >= 0)
        {
            // A14: while Crazy Dave speaks every click only advances his text.
            AdvanceDaveDialogue();
            return;
        }
        if (right)
        {
            if (_cursorTool != null) { CancelTool(playDropSound: true); return; }
            // ZenGarden::MouseDownZenGarden: normal cursor right-click on empty aquarium
            // surface (theclickCount &lt;= -1) plays SOUND_TAPGLASS.
            if (_garden == GardenKind.Aquarium && !_storeOpen && FindViewAtPixel(p) == null)
                PlaySfx("tapglass.ogg", -6f);
            return;
        }
        if (_probe?.BlocksInput == true) return;

        if (_cursorTool == null)
        {
            HandleNormalClick(p);
            return;
        }

        switch (_cursorTool.Value)
        {
            case ZenTool.WateringCan:
            case ZenTool.Fertilizer:
            case ZenTool.BugSpray:
            case ZenTool.Phonograph:
            case ZenTool.Chocolate:
                HandleFeedingClick(p);
                break;
            case ZenTool.GardeningGlove:
                HandleGloveClick(p);
                break;
            case ZenTool.MoneySign:
                HandleMoneySignClick(p);
                break;
            case ZenTool.WheelBarrow:
                HandleWheelBarrowClick(p);
                break;
            default:
                CancelTool(playDropSound: true);
                break;
        }
    }

    private void HandleNormalClick(Vector2 p)
    {
        // Coin clicks are handled before board buttons (source Board::MouseDown order).
        if (TryClickCoin(p)) return;
        if (StinkyHitTest(p) && _stinky != null && _stinky.State == StinkyActivity.Sleeping)
        {
            WakeStinkyFromClick();
            return;
        }
        var rightHudPointer = WsRightHud(p);
        if (MenuButtonVisible && MenuHitRect.HasPoint(rightHudPointer))
        {
            OnZenMenuPressed();
            return;
        }
        if (StoreButtonVisible && StoreButtonUsable && StoreButtonRect.HasPoint(rightHudPointer))
        {
            PlaySfx("tap.ogg", -8f);
            OpenZenStore();
            return;
        }
        if (!CanInteractWithBoardButtons) return;
        var leftHudPointer = WsLeftHud(p);
        foreach (var tool in ZenToolOrder)
        {
            if (!IsToolUsable(tool)) continue;
            if (!ToolRect(tool).HasPoint(leftHudPointer)) continue;
            if (tool == ZenTool.NextGarden)
            {
                OnNextGardenPressed();
                return;
            }
            TryPickUpTool(tool);
            return;
        }
    }

    private void TryPickUpTool(ZenTool tool)
    {
        var outcome = ZenGardenTools.GetPickUpOutcome(tool, _profile.StorePurchases, _profile.AdventureFinished);
        if (outcome == ZenToolPickUpOutcome.NotAvailable) return;
        if (outcome == ZenToolPickUpOutcome.Buzzer)
        {
            PlaySfx("buzzer.ogg");
            return;
        }
        _cursorTool = tool;
        _gloveIndex = -1;
        _cartCursorFromGlove = false;
        PlaySfx("tap.ogg", -8f);
        if (tool == ZenTool.WateringCan && _tutorialMode && _tutorialState == ZenTutorialState.PickUpWater)
        {
            _tutorialArrowWatering = false;
            _tutorialState = ZenTutorialState.WaterPlant;
            ShowAdvice("ADVICE_ZEN_GARDEN_WATER_PLANT", ticks: 1500); // ZEN_GARDEN_LONG
            GD.Print("ZEN tutorial state=23 WATER_PLANT (watering can picked up)");
        }
    }

    private void CancelTool(bool playDropSound)
    {
        if (_gloveIndex >= 0)
        {
            var dragged = FindView(_gloveIndex);
            if (dragged != null) dragged.Dragging = false;
            _gloveIndex = -1;
        }
        _cursorTool = null;
        _cartCursorFromGlove = false;
        if (playDropSound) PlaySfx("shovel.ogg", -10f);
    }

    private bool IsPointerOverWheelBarrowButton(Vector2 p)
    {
        if (!IsToolUsable(ZenTool.WheelBarrow)) return false;
        return ToolRect(ZenTool.WheelBarrow).HasPoint(WsLeftHud(p));
    }

    private void HandleFeedingClick(Vector2 p)
    {
        var tool = _cursorTool!.Value;
        var view = FindViewAtPixel(p);
        var state = State;
        if (state == null) { CancelTool(false); return; }

        if (tool == ZenTool.Chocolate)
        {
            var inv = ZenInventoryView.Read(_profile.StorePurchases);
            if (inv.CanPickChocolate && StinkyHitTest(p) && _stinky != null &&
                !StinkyRules.IsStinkyHighOnChocolate(state, _clock))
            {
                // Z:899-909: stinky chocolate: wake, particle, lastStinkyChocolateTime=now, charge--.
                WakeStinkyFromClick();
                state.LastStinkyChocolateTime = _clock.UnixNow;
                ConsumeRaw(ZenStoreIds.Chocolate, 1);
                SpawnPresentPickupFx(_stinky.PosX + 40f, _stinky.PosY + 40f);
                PlaySfx("wakeup.ogg");
                PlaySfx("mindcontrolled.ogg");
                Persist();
                GD.Print("ZEN chocolate -> stinky (wake + 1h high)");
            }
            if (view != null)
            {
                var potted = GetPlant(view.Index);
                if (potted != null && ZenGardenRules.PlantCanHaveChocolate(potted, _clock))
                {
                    ConsumeRaw(ZenStoreIds.Chocolate, 1);
                    var outcome = ZenGardenRules.FeedChocolate(potted, _clock);
                    view.Runtime.LaunchCounter = outcome.LaunchCounter;
                    // ZenGarden.cpp:865-909: AddTodParticle(plant.X+40, plant.Y+40, renderOrder+1, PARTICLE_PRESENT_PICKUP)
                    SpawnPresentPickupFx(view.PixelX + 40f, view.PixelY + 40f);
                    PlaySfx("wakeup.ogg");
                    Persist();
                    GD.Print($"ZEN chocolate -> plant index={view.Index} launch={outcome.LaunchCounter}");
                }
            }
            CancelTool(playDropSound: false);
            return;
        }

        if (view != null && GetPlant(view.Index) != null)
        {
            BeginFeedingTool(view, tool);
        }
        else
        {
            PlaySfx("shovel.ogg", -10f);
        }
        // MouseDownWithFeedingTool always ClearCursor at the end.
        CancelTool(playDropSound: false);
    }

    private void HandleMoneySignClick(Vector2 p)
    {
        var view = FindViewAtPixel(p);
        if (view == null)
        {
            PlaySfx("shovel.ogg", -10f);
            CancelTool(playDropSound: false);
            return;
        }
        _sellIndex = view.Index;
        _sellDialogOpen = true;
        _cursorTool = null;
        _gloveIndex = -1;
        var sellPlant = GetPlant(_sellIndex);
        if (sellPlant != null)
        {
            // ZenGarden::MouseDownWithMoneySign: GetCrazyDaveText(1700), {SELL_PRICE} -> price
            // (the template has the trailing 0: $ {price}0), {PLANT_TYPE} -> localized name or
            // MARIGOLD_SPROUT for a marigold sprout; CrazyDaveEnter + anim_blahblah.
            var sellPrice = ZenGardenRules.GetPlantSellPrice(sellPlant.Seed, sellPlant.Age);
            var line = _strings.Get("CRAZY_DAVE_1700", "");
            line = line.Replace("{SELL_PRICE}", sellPrice.ToString());
            var plantName = sellPlant.Seed == "MARIGOLD" && sellPlant.Age == PottedPlantAge.Sprout
                ? _strings.Get("MARIGOLD_SPROUT", "Marigold Sprout")
                : _strings.Get(sellPlant.Seed, sellPlant.Seed);
            line = line.Replace("{PLANT_TYPE}", plantName);
            _sellDaveText = DaveRules.DisplayText(line);
            EnsureDaveActor();
            if (_davePlayer != null) _davePlayer.Play("anim_blahblah", false, 12f / MathF.Max(1f, _davePlayer.Definition?.Fps ?? 24f));
            GD.Print($"ZEN sell dave text=[{_sellDaveText}] price={sellPrice} plant={plantName}");
        }
        PlaySfx("tap.ogg");
        GD.Print($"ZEN sell dialog open index={_sellIndex} price={ZenGardenRules.GetPlantSellPrice(GetPlant(_sellIndex)?.Seed, GetPlant(_sellIndex)?.Age ?? PottedPlantAge.Sprout)}");
    }

    private void HandleSellDialogClick(Vector2 p)
    {
        if (SellYesRect.HasPoint(p))
        {
            var state = State;
            var plant = GetPlant(_sellIndex);
            if (state != null && plant != null)
            {
                var price = ZenGardenRules.GetPlantSellPrice(plant.Seed, plant.Age);
                UserProfileStore.AddCoins(_profile, price);
                _coinsCollected += price; // mCoinsCollected += aPrice (Board Bank)
                ZenGardenRules.RemovePlantAt(state, _sellIndex, out _);
                PlaySfx("shovel.ogg");
                GD.Print($"ZEN sold index={_sellIndex} price={price} wallet={_profile.Coins} plants={state.Plants.Count} coinsCollected={_coinsCollected}");
                _sellDialogOpen = false;
                _sellIndex = -1;
                _sellDaveText = string.Empty;
                RebuildViews();
                Persist();
            }
            else
            {
                _sellDialogOpen = false;
                _sellIndex = -1;
                _sellDaveText = string.Empty;
            }
            return;
        }
        if (SellNoRect.HasPoint(p) || !SellDialogRect.HasPoint(p))
        {
            _sellDialogOpen = false;
            _sellIndex = -1;
            _sellDaveText = string.Empty;
        }
    }

    private bool _draggingGloveDrag;

    private void HandleGloveClick(Vector2 p)
    {
        var state = State;
        if (state == null) return;

        // Dragging a plant already picked up with the glove.
        if (_gloveIndex >= 0)
        {
            var dragView = FindView(_gloveIndex);
            if (IsPointerOverWheelBarrowButton(p))
            {
                if (ZenGardenRules.GetPottedPlantInWheelbarrow(state) < 0 &&
                    ZenGardenRules.TryPutInWheelbarrow(state, _gloveIndex))
                {
                    if (dragView != null) dragView.Dragging = false;
                    _gloveIndex = -1;
                    _cursorTool = null;
                    PlaySfx("plant.ogg");
                    RebuildViews();
                    Persist();
                    GD.Print("ZEN glove -> wheelbarrow");
                }
                return;
            }
            if (ZenGardenGrid.TryPixelToGrid(_garden, Mathf.FloorToInt(p.X), Mathf.FloorToInt(p.Y), out var gx, out var gy) &&
                ZenGardenRules.TryMovePlanted(state, _gloveIndex, gx, gy))
            {
                if (dragView != null) dragView.Dragging = false;
                PlaySfx("plant.ogg");
                _gloveIndex = -1;
                _cursorTool = null;
                Persist();
                RebuildViews();
                GD.Print($"ZEN glove move -> ({gx},{gy})");
            }
            return;
        }

        // A plain glove cursor: hovering the wheelbarrow button with a cart plant takes it out.
        if (IsPointerOverWheelBarrowButton(p))
        {
            if (ZenGardenRules.GetPottedPlantInWheelbarrow(state) >= 0)
            {
                // CursorType PLANT_FROM_WHEEL_BARROW: no wheelbarrow image; the plant preview
                // uses the PLANT_FROM_GLOVE offsets (CursorObject::Draw 162-174).
                _cursorTool = ZenTool.WheelBarrow;
                _cartCursorFromGlove = true;
                PlaySfx("tap.ogg");
            }
            return;
        }
        var view = FindViewAtPixel(p);
        if (view == null)
        {
            PlaySfx("shovel.ogg", -10f);
            CancelTool(false);
            return;
        }
        _gloveIndex = view.Index;
        view.Dragging = true;
        PlaySfx("tap.ogg");
    }

    private void HandleWheelBarrowClick(Vector2 p)
    {
        var state = State;
        if (state == null) return;
        var cartIndex = ZenGardenRules.GetPottedPlantInWheelbarrow(state);
        if (cartIndex >= 0)
        {
            var cartPlant = state.Plants![cartIndex];
            if (_garden == GardenKind.Aquarium && !ZenGardenRules.IsAquaticSeed(cartPlant.Seed))
            {
                ShowAdvice("ZEN_ONLY_AQUATIC_PLANTS", ticks: 500); // HINT_TALL_FAST
                CancelTool(playDropSound: false);
                return;
            }
            if (ZenGardenGrid.TryPixelToGrid(_garden, Mathf.FloorToInt(p.X), Mathf.FloorToInt(p.Y), out var gx, out var gy))
            {
                if (ZenGardenRules.FindPottedPlantAt(state, _garden, gx, gy) < 0)
                {
                    var placedIndex = ZenGardenRules.TryTakeFromWheelbarrow(state, _garden, gx, gy);
                    if (placedIndex >= 0)
                    {
                        PlaySfx("plant.ogg");
                        RebuildViews();
                        Persist();
                        GD.Print($"ZEN wheelbarrow place index={placedIndex} -> {_garden} ({gx},{gy})");
                    }
                }
            }
            CancelTool(playDropSound: false);
            return;
        }

        // Empty cart: clicking a plant puts it inside (MouseDownWithEmptyWheelBarrow).
        var view = FindViewAtPixel(p);
        if (view == null)
        {
            PlaySfx("shovel.ogg", -10f);
            CancelTool(false);
            return;
        }
        if (ZenGardenRules.TryPutInWheelbarrow(state, view.Index))
        {
            PlaySfx("plant.ogg");
            RebuildViews();
            Persist();
        }
        CancelTool(false);
    }

    private void OnNextGardenPressed()
    {
        if (_garden == GardenKind.Wheelbarrow) return;
        var decision = ZenGardenRoute.Next(_garden, _profile.StorePurchases);
        if (decision.GoToTree)
        {
            LeaveGarden();
            ClearAdvice();
            GD.Print("ZEN next garden -> TOW");
            ZenGardenRouter.EnterTreeOfWisdom(_profile.Name, fromZen: true, source: "zen");
            return;
        }
        if (decision.NextGarden == _garden)
        {
            PlaySfx("buzzer.ogg");
            return;
        }
        var previous = _garden;
        SwitchGarden(decision.NextGarden);
        PlaySfx("tap.ogg");
        var inv = ZenGardenProfiles.GetInventory(_profile);
        if ((_garden == GardenKind.Mushroom || _garden == GardenKind.Aquarium) && !inv.HasWheelBarrow)
            ShowAdvice("ADVICE_NEED_WHEELBARROW", tall: true, ticks: 500); // HINT_TALL_FAST
        GD.Print($"ZEN next garden {previous} -> {_garden} wheelbarrow={inv.HasWheelBarrow}");
    }

    // ------------------------------------------------------------------ hover / highlight

    private void UpdateHover()
    {
        _highlightedPlants.Clear();
        _hoverStinky = false;
        if (_storeOpen || _sellDialogOpen || _daveMessageIndex >= 0) return;
        var view = FindViewAtPixel(_pointer);
        if (_cursorTool == null)
        {
            _hoverStinky = StinkyHitTest(_pointer);
            return;
        }
        if (_cursorTool == ZenTool.Chocolate || _cursorTool == ZenTool.WateringCan ||
            _cursorTool == ZenTool.Fertilizer || _cursorTool == ZenTool.BugSpray || _cursorTool == ZenTool.Phonograph)
        {
            _hoverStinky = _cursorTool == ZenTool.Chocolate && StinkyHitTest(_pointer);
            if (_cursorTool == ZenTool.WateringCan && ZenGardenProfiles.GetInventory(_profile).HasGoldWateringCan)
            {
                // Board::HighlightPlantsForMouse: gold watering highlights EVERY plant (and its
                // pot) in range; only DoFeedingTool applies the need check when watering.
                foreach (var v in _views)
                {
                    if (ZenGardenRules.IsInGoldWateringCanRange(Mathf.RoundToInt(_pointer.X), Mathf.RoundToInt(_pointer.Y), v.PixelX, v.PixelY))
                        _highlightedPlants.Add(v.Index);
                }
            }
            else if (view != null)
            {
                _highlightedPlants.Add(view.Index);
            }
            return;
        }
        if (view != null) _highlightedPlants.Add(view.Index);
    }
}
