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

    // 1051 LawnDialog ZEN_SELL geometry: CalcSize gives 413x254, CenterDialog puts it at
    // (193,173), then ZenGarden::MouseDownWithMoneySign adds (+120,+60) => (313,233).
    // LawnDialog::Resize buttons are 163x46 at (344,407) and (520,407). These constants are
    // the EN/CN/current-slice values and keep the probe API stable; live geometry is rebuilt
    // from the same formula in BuildSellDialogLayout() for every language/font.
    internal static readonly Rect2 SellDialogRect = new(313f, 233f, 413f, 254f);
    internal static readonly Rect2 SellYesRect = new(344f, 407f, 163f, 46f);
    internal static readonly Rect2 SellNoRect = new(520f, 407f, 163f, 46f);
    private int _sellPressedButton = -1; // 0 YES, 1 NO while held (ButtonWidget down state)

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
            if (!button.Pressed)
            {
                if (button.ButtonIndex == MouseButton.Left)
                {
                    if (_sellDialogOpen)
                    {
                        var pressed = _sellPressedButton;
                        _sellPressedButton = -1;
                        if (_sellDialogOpen) DecideSellButtonOnRelease(pressed, _pointer);
                    }
                    else
                    {
                        var chrome = _pressedChrome;
                        _pressedChrome = -1;
                        var rp = WsRightHud(_pointer);
                        if (chrome == 0 && MenuButtonVisible && MenuHitRect.HasPoint(rp)) OnZenMenuPressed();
                        else if (chrome == 1 && StoreButtonVisible && StoreButtonUsable && StoreButtonRect.HasPoint(rp))
                        {
                            PlaySfx("tap.ogg", -8f);
                            OpenZenStore();
                        }
                    }
                }
                AcceptEvent();
                return;
            }
            if (_sellDialogOpen)
            {
                // GameButton/DialogButton activate on mouse-up; remember which child was
                // depressed so its original button_down_* art is shown while held.
                if (button.ButtonIndex == MouseButton.Left)
                {
                    var layout = BuildSellDialogLayout();
                    _sellPressedButton = layout.YesRect.HasPoint(_pointer) ? 0 : layout.NoRect.HasPoint(_pointer) ? 1 : -1;
                }
                AcceptEvent();
                return;
            }
            _pressedChrome = -1;
            if (button.ButtonIndex == MouseButton.Left && !_storeOpen && !HasStoreOverlay &&
                _daveMessageIndex < 0 && _cursorTool == null && HudHoverAllowed)
            {
                var rp = WsRightHud(_pointer);
                if (MenuButtonVisible && MenuHitRect.HasPoint(rp))
                {
                    ResetFade();
                    _pressedChrome = 0;
                    AcceptEvent();
                    return;
                }
                if (StoreButtonVisible && StoreButtonUsable && StoreButtonRect.HasPoint(rp))
                {
                    ResetFade();
                    _pressedChrome = 1;
                    AcceptEvent();
                    return;
                }
            }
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
            // surface (theclickCount &lt;= -1) plays SOUND_TAPGLASS. Board::MouseHitTest runs
            // first, so coins/menu/store/tools/stinky/plants make the hit non-empty.
            if (_garden == GardenKind.Aquarium && !_storeOpen && IsAquariumEmptySurface(p))
                PlaySfx("tapglass.ogg");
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
        // Board::MouseHitTest checks menu/store only while CanInteractWithBoardButtons()
        // (not during ZEN_FADING, a dialog, or a held tool).
        if (CanInteractWithBoardButtons && MenuButtonVisible && MenuHitRect.HasPoint(rightHudPointer))
        {
            OnZenMenuPressed();
            return;
        }
        if (CanInteractWithBoardButtons && StoreButtonVisible && StoreButtonUsable && StoreButtonRect.HasPoint(rightHudPointer))
        {
            PlaySfx("tap.ogg");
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
        // Board::PickUpTool: every successful Zen tool pickup uses FOLEY_DROP (tap2.ogg).
        PlayZenFoley("drop", "Board::PickUpTool");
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
        if (playDropSound) PlayZenFoley("drop", "Board::MouseDownWithTool right-click");
    }

    /// <summary>Board::MouseHitTest result is OBJECT_TYPE_NONE: not on menu/store, a coin,
    /// a sleeping Stinky, a usable Zen tool button or a plant cell (SOUND_TAPGLASS condition).</summary>
    private bool IsAquariumEmptySurface(Vector2 p)
    {
        var rightHud = WsRightHud(p);
        if (MenuButtonVisible && MenuHitRect.HasPoint(rightHud)) return false;
        if (StoreButtonVisible && StoreButtonUsable && StoreButtonRect.HasPoint(rightHud)) return false;
        foreach (var c in _coins)
        {
            if (c.Collected) continue;
            if (new Rect2(c.X, c.Y, 60f, 60f).HasPoint(p)) return false;
        }
        if (StinkyHitTest(p)) return false;
        if (CanInteractWithBoardButtons)
        {
            var leftHud = WsLeftHud(p);
            foreach (var tool in ZenToolOrder)
                if (IsToolUsable(tool) && ToolRect(tool).HasPoint(leftHud)) return false;
        }
        return FindViewAtPixel(p) == null;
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
                // ZenGarden.cpp:901-904: WakeStinky() SOUND_TAP (inside WakeStinkyFromClick),
                // then FOLEY_WAKEUP and PlaySample(SOUND_MINDCONTROLLED).
                PlayZenFoley("wakeup", "MouseDownWithFeedingTool:chocolate-stinky");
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
                    PlayZenFoley("wakeup", "MouseDownWithFeedingTool:chocolate-plant");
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
        // MouseDownWithFeedingTool with no highlighted plant: no PlayFoley/PlaySample at all.
        // (It is not Board::MouseDownWithTool's no-plant FOLEY_DROP path.)
        // MouseDownWithFeedingTool always ClearCursor at the end.
        CancelTool(playDropSound: false);
    }

    private void HandleMoneySignClick(Vector2 p)
    {
        var view = FindViewAtPixel(p);
        if (view == null)
        {
            // Board::MouseDownWithTool: ToolHitTest null -> FOLEY_DROP then ClearCursor.
            PlayZenFoley("drop", "Board::MouseDownWithTool money-sign empty");
            CancelTool(playDropSound: false);
            return;
        }
        _sellIndex = view.Index;
        _sellDialogOpen = true;
        _sellPressedButton = -1;
        _pressedChrome = -1;
        // ZenGarden::MouseDownWithMoneySign calls mBoard->ShowCoinBank() (default 1000).
        // Board::DrawUICoinBank then fades 128x31 coinbank.png in/out while showing the
        // wallet in ContinuumBold14 RGB(180,255,90).
        _coinBankFadeCount = 1000;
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
            PlayDaveLine(line); // CrazyDaveTalkMessage(raw 1700 with tokens replaced)
            GD.Print($"ZEN sell dave text=[{_sellDaveText}] price={sellPrice} plant={plantName}");
        }
        // ZenGarden::MouseDownWithMoneySign has no PlaySample; LawnDialog buttons sound on press.
        GD.Print($"ZEN sell dialog open index={_sellIndex} price={ZenGardenRules.GetPlantSellPrice(GetPlant(_sellIndex)?.Seed, GetPlant(_sellIndex)?.Age ?? PottedPlantAge.Sprout)}");
    }

    /// <summary>Real-window mouse-up activates the LawnDialog LawnStoneButton that was
    /// pressed (ButtonWidget semantics); ProbePointerDown keeps its direct inject path.</summary>
    private void DecideSellButtonOnRelease(int pressedButton, Vector2 p)
    {
        if (pressedButton < 0) return;
        var layout = BuildSellDialogLayout();
        if (pressedButton == 0 && layout.YesRect.HasPoint(p)) HandleSellDialogClick(p);
        else if (pressedButton == 1 && layout.NoRect.HasPoint(p)) HandleSellDialogClick(p);
    }

    private void HandleSellDialogClick(Vector2 p)
    {
        var layout = BuildSellDialogLayout();
        // LawnDialog::ButtonPress (LawnDialog.cpp:197-200) plays SOUND_GRAVEBUTTON on mouse press.
        // UI worktree supplies the calculated YES/NO rects; audio worktree supplies the cue.
        if (layout.YesRect.HasPoint(p) || layout.NoRect.HasPoint(p))
        {
            PlaySfx("gravebutton.ogg");
            StopDaveVoice();
        }
        if (layout.YesRect.HasPoint(p))
        {
            _sellPressedButton = -1;
            var state = State;
            var plant = GetPlant(_sellIndex);
            if (state != null && plant != null)
            {
                var price = ZenGardenRules.GetPlantSellPrice(plant.Seed, plant.Age);
                UserProfileStore.AddCoins(_profile, price);
                _coinsCollected += price; // mCoinsCollected += aPrice (Board Bank)
                ZenGardenRules.RemovePlantAt(state, _sellIndex, out _);
                // ZenGarden.cpp:492-523: after ID_YES -> CrazyDaveLeave (stop voice), FOLEY_USE_SHOVEL.
                PlayZenFoley("use_shovel", "MouseDownWithMoneySign:YES");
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
        // The modal LawnDialog consumes clicks elsewhere: only its NO button cancels.
        // Clicking outside (or on the dialog frame) does not dismiss it in 1051.
        if (layout.NoRect.HasPoint(p))
        {
            _sellPressedButton = -1;
            StopDaveVoice();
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
                    PlayZenFoley("plant_placed", "MouseDownWithEmptyWheelBarrow");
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
                PlayZenPlantingEffects(); // Board::DoPlantingEffects after MovePlant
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
                // MouseDownZenGarden's GLOVE->cart branch has no PlaySample.
            }
            return;
        }
        var view = FindViewAtPixel(p);
        if (view == null)
        {
            PlayZenFoley("drop", "Board::MouseDownWithTool glove empty");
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
                        PlayZenPlantingEffects(); // MouseDownWithFullWheelBarrow -> DoPlantingEffects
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
            PlayZenFoley("drop", "Board::MouseDownWithTool wheelbarrow empty");
            CancelTool(false);
            return;
        }
        if (ZenGardenRules.TryPutInWheelbarrow(state, view.Index))
        {
            PlayZenFoley("plant_placed", "MouseDownWithEmptyWheelBarrow");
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
            // Board::MouseDown NEXT_GARDEN: GotoNextGarden() then unconditional SOUND_TAP.
            ZenGardenRouter.EnterTreeOfWisdom(_profile.Name, fromZen: true, source: "zen");
            PlaySfx("tap.ogg");
            return;
        }
        if (decision.NextGarden == _garden)
        {
            // No buzzer in Board.cpp: ObjectTypeNEXT_GARDEN always ends with SOUND_TAP.
            PlaySfx("tap.ogg");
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
        // Board::UpdateMousePosition 3231-3244: PLANT_FROM_GLOVE (a plant is being
        // carried) and WHEEELBARROW with a loaded cart are excluded from the highlight
        // branch. An EMPTY wheelbarrow cursor still highlights its hovered plant.
        if (_cursorTool == ZenTool.WheelBarrow)
        {
            var cart = State == null ? -1 : ZenGardenRules.GetPottedPlantInWheelbarrow(State);
            if (_cartCursorFromGlove || cart >= 0) return;
        }
        if (_cursorTool == ZenTool.GardeningGlove && _gloveIndex >= 0) return;
        if (view != null) _highlightedPlants.Add(view.Index);
    }
}
