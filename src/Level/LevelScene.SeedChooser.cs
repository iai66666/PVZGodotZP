using System.Globalization;
using Godot;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.UI.Menus;

namespace PVZGodotZP.Level;

/// <summary>
/// r40: native SeedChooserScreen rebuilt from the local 1.0.0.1051 code (ctor 0x483380,
/// Draw 0x484690) and the PvZ-Portable reference. Replaces the former colour-block mock:
///  * IMAGE_SEEDCHOOSER_BACKGROUND 465x513 at (0,87), 8-column grid x=col*53+22,
///    y=row*73+128 (5 rows / 40 slots) or y=row*70+123 (6 rows / 48 slots);
///  * clicked seeds fly from their grid cell into the seed bank at the top (25 100 Hz
///    ticks EASE_IN_OUT); the emptied grid cell keeps a grayness-55 ghost packet;
///  * clicking a seed in the bank shifts the later slots left (15 ticks) and flies the
///    seed back to its cell (25 ticks); Let's Rock is enabled only when every slot is filled;
///  * Start (154,545,156x42), Menu stone button (681,-10,117x46), Imitater button (464,515),
///    SOUND_TAP on every pick/cancel and the original slide-on/off (516 px, 25 ticks).
/// The pool/required count still come exclusively from SeedChooserPolicy via LevelRuntime;
/// no level id is consulted anywhere in this file.
/// </summary>
public partial class LevelScene
{
    private enum ChooserSeedState { InChooser, FlyingToBank, InBank, FlyingToChooser }
    private enum ChooserUiPhase { None, SlidingIn, Interactive, SlidingOut }
    private enum ChooserButton { None, Start, Menu }

    private sealed class ChooserSeed
    {
        public string SeedId = string.Empty;
        public int SeedIndex;
        public int X, Y;
        public int StartX, StartY, EndX, EndY;
        public int TimeStartMotion, TimeEndMotion;
        public ChooserSeedState State;
        public int SeedIndexInBank;
    }

    private readonly List<ChooserSeed> _chooserSeeds = new();
    private readonly List<string> _chooserSelection = new();
    private ChooserUiPhase _chooserUiPhase = ChooserUiPhase.None;
    private ChooserButton _chooserPressedButton = ChooserButton.None;
    private bool _chooserSevenRows;
    private bool _chooserHasImitater;
    private int _chooserAgeTicks;
    private int _chooserCloseStartTick;
    private double _chooserTickAccumulator;
    private int _chooserSeedsInBank;
    private int _chooserSeedsInFlight;
    // Last pointer position seen via _GuiInput (motion/button events). Using the event position
    // rather than GetLocalMousePosition keeps hover / tooltip identical for real OS input and
    // for Viewport.PushInput synthetic clicks in probes/selftests.
    private Vector2 _chooserPointer = new(-1f, -1f);

    private bool IsChooserUiVisible => _chooserUiPhase != ChooserUiPhase.None;
    private bool IsChooserInteractive => _chooserUiPhase == ChooserUiPhase.Interactive;
    private bool ChooserStartEnabled => _chooserSeedsInBank == RequiredChooserCount() && RequiredChooserCount() > 0;

    // ---------------------------------------------------------------------
    // State / lifecycle
    // ---------------------------------------------------------------------
    private void ResetChooserUi()
    {
        _chooserUiPhase = ChooserUiPhase.None;
        _chooserSeeds.Clear();
        _chooserPressedButton = ChooserButton.None;
        _chooserSevenRows = false;
        _chooserHasImitater = false;
        _chooserAgeTicks = 0;
        _chooserCloseStartTick = 0;
        _chooserTickAccumulator = 0;
        _chooserSeedsInBank = 0;
        _chooserSeedsInFlight = 0;
    }

    private void EnsureChooserState()
    {
        if (_runtime == null)
            return;
        if (_runtime.Phase == LevelPhase.Chooser && _chooserUiPhase == ChooserUiPhase.None)
            BeginChooser();
    }

    private int ChooserSeedIndexFor(string seedId)
    {
        foreach (var plant in _data.Plants)
        {
            if (string.Equals(plant.Id, seedId, StringComparison.OrdinalIgnoreCase))
                return plant.SeedIndex;
        }
        return -1;
    }

    private void BeginChooser()
    {
        ResetChooserUi();
        _chooserSelection.Clear();
        var pool = _runtime.ChooserPoolSeedIds;
        var indices = new List<int>();
        foreach (var id in pool)
        {
            var seedIndex = ChooserSeedIndexFor(id);
            if (seedIndex >= 0) indices.Add(seedIndex);
        }
        _chooserSevenRows = SeedChooserLayout.Has7Rows(indices);
        foreach (var id in pool)
        {
            var seedIndex = ChooserSeedIndexFor(id);
            if (seedIndex < 0) continue;
            var (x, y) = SeedChooserLayout.ChooserPosition(seedIndex, _chooserSevenRows);
            _chooserSeeds.Add(new ChooserSeed
            {
                SeedId = id, SeedIndex = seedIndex, X = x, Y = y,
                StartX = x, StartY = y, EndX = x, EndY = y, State = ChooserSeedState.InChooser,
            });
            if (seedIndex == SeedChooserLayout.ImitaterSeedIndex)
                _chooserHasImitater = true;
        }
        _chooserUiPhase = ChooserUiPhase.SlidingIn;
        _chooserAgeTicks = 0;
        _chooserTickAccumulator = 0;
        GD.Print($"LEVEL chooser UI open pool={_chooserSeeds.Count} required={RequiredChooserCount()} " +
                 $"grid={(_chooserSevenRows ? 6 : 5)}x8 slots={SeedChooserLayout.GridSlotCount(_chooserSevenRows)} " +
                 $"imitater={_chooserHasImitater} slideTicks={SeedChooserLayout.SlideTicks}");
    }

    /// <summary>Advance the scene-local 100 Hz chooser clock (SeedChooserScreen::Update).</summary>
    private void UpdateChooserClock(double delta)
    {
        if (_runtime == null)
            return;
        EnsureChooserState();
        if (_chooserUiPhase == ChooserUiPhase.None)
            return;
        // Safety: if some other path confirmed the runtime directly (e.g. resume replay),
        // still play the panel slide-out instead of leaving a frozen interactive overlay.
        if (_chooserUiPhase == ChooserUiPhase.Interactive && _runtime.Phase != LevelPhase.Chooser)
        {
            _chooserUiPhase = ChooserUiPhase.SlidingOut;
            _chooserCloseStartTick = _chooserAgeTicks;
            _chooserPressedButton = ChooserButton.None;
        }
        if (_paused || _resumePrompt)
            return;
        _chooserTickAccumulator += delta;
        var ticks = (int)(_chooserTickAccumulator / 0.01);
        if (ticks <= 0)
            return;
        ticks = Math.Min(ticks, 500);
        _chooserTickAccumulator -= ticks * 0.01;
        for (var i = 0; i < ticks; i++)
            AdvanceChooserTick();
    }

    private void AdvanceChooserTick()
    {
        _chooserAgeTicks++;
        foreach (var seed in _chooserSeeds)
        {
            if (seed.State is not (ChooserSeedState.FlyingToBank or ChooserSeedState.FlyingToChooser))
                continue;
            seed.X = SeedChooserLayout.AnimateCurveInt(seed.TimeStartMotion, seed.TimeEndMotion, _chooserAgeTicks,
                seed.StartX, seed.EndX);
            seed.Y = SeedChooserLayout.AnimateCurveInt(seed.TimeStartMotion, seed.TimeEndMotion, _chooserAgeTicks,
                seed.StartY, seed.EndY);
            if (_chooserAgeTicks >= seed.TimeEndMotion)
                LandFlyingSeed(seed);
        }
        if (_chooserUiPhase == ChooserUiPhase.SlidingIn && _chooserAgeTicks >= SeedChooserLayout.SlideTicks)
        {
            _chooserUiPhase = ChooserUiPhase.Interactive;
            GD.Print($"LEVEL chooser UI ready age={_chooserAgeTicks} seeds={_chooserSeeds.Count} required={RequiredChooserCount()}");
        }
        else if (_chooserUiPhase == ChooserUiPhase.SlidingOut &&
                 _chooserAgeTicks - _chooserCloseStartTick >= SeedChooserLayout.SlideTicks)
        {
            _chooserUiPhase = ChooserUiPhase.None;
            _chooserPressedButton = ChooserButton.None;
            GD.Print($"LEVEL chooser UI closed age={_chooserAgeTicks} phase={_runtime.Phase}");
        }
    }

    /// <summary>Selftest / probe helper: run the deterministic 100 Hz chooser clock without wall time.</summary>
    private void AdvanceChooserForTest(int ticks)
    {
        EnsureChooserState();
        for (var i = 0; i < ticks; i++)
            AdvanceChooserTick();
    }

    /// <summary>Selftest: finish the 25-tick slide-in (if pending) so the chooser is interactive.</summary>
    private void SettleChooserForTest()
    {
        EnsureChooserState();
        if (_chooserUiPhase == ChooserUiPhase.SlidingIn)
            AdvanceChooserForTest(Math.Max(0, SeedChooserLayout.SlideTicks - _chooserAgeTicks));
    }

    /// <summary>Selftest: scene-space centre of a seed type's native chooser slot (grid or Imitater).</summary>
    private Vector2 ChooserSlotCenterForTest(int seedIndex)
    {
        EnsureChooserState();
        var (x, y) = SeedChooserLayout.ChooserPosition(seedIndex, _chooserSevenRows);
        return new Vector2(x + SeedPacketWidth * 0.5f, y + SeedPacketHeight * 0.5f);
    }

    private Vector2 ChooserStartCenterForTest() => ChooserStartRect().GetCenter();

    private Vector2 ChooserMenuCenterForTest() => ChooserMenuRect().GetCenter();

    private void LandFlyingSeed(ChooserSeed seed)
    {
        if (seed.State == ChooserSeedState.FlyingToBank)
        {
            seed.X = seed.EndX;
            seed.Y = seed.EndY;
            seed.TimeStartMotion = 0;
            seed.TimeEndMotion = 0;
            seed.State = ChooserSeedState.InBank;
            _chooserSeedsInFlight = Math.Max(0, _chooserSeedsInFlight - 1);
        }
        else if (seed.State == ChooserSeedState.FlyingToChooser)
        {
            seed.X = seed.EndX;
            seed.Y = seed.EndY;
            seed.TimeStartMotion = 0;
            seed.TimeEndMotion = 0;
            seed.State = ChooserSeedState.InChooser;
            seed.SeedIndexInBank = 0;
            _chooserSeedsInFlight = Math.Max(0, _chooserSeedsInFlight - 1);
        }
    }

    /// <summary>MouseDown: land every in-flight seed immediately (original MouseDown first lines).</summary>
    private void LandAllChooserFlights()
    {
        foreach (var seed in _chooserSeeds)
        {
            if (seed.State is ChooserSeedState.FlyingToBank or ChooserSeedState.FlyingToChooser)
                LandFlyingSeed(seed);
        }
        _chooserSeedsInFlight = 0;
    }

    // ---------------------------------------------------------------------
    // Geometry helpers (widget-local + CurrentOffsetY)
    // ---------------------------------------------------------------------
    private List<string> ChooserPool() => _runtime.ChooserPoolSeedIds.ToList();

    private int RequiredChooserCount() => Math.Min(_runtime.ChooserRequiredCount, ChooserPool().Count);

    private List<string> AllChooserPool() => ChooserPool().Take(RequiredChooserCount()).ToList();

    private float ChooserPanelOffsetY()
    {
        return _chooserUiPhase switch
        {
            ChooserUiPhase.SlidingIn => SeedChooserLayout.AnimateCurve(0, SeedChooserLayout.SlideTicks,
                _chooserAgeTicks, SeedChooserLayout.SlideOffsetY, 0),
            ChooserUiPhase.SlidingOut => SeedChooserLayout.AnimateCurve(_chooserCloseStartTick,
                _chooserCloseStartTick + SeedChooserLayout.SlideTicks, _chooserAgeTicks, 0, SeedChooserLayout.SlideOffsetY),
            _ => 0f,
        };
    }

    private float ChooserBankOffsetY()
    {
        // CutScene 4000..4250: the seed bank slides on from -height while the panel slides up.
        if (_chooserUiPhase == ChooserUiPhase.SlidingIn)
            return SeedChooserLayout.AnimateCurve(0, SeedChooserLayout.SlideTicks, _chooserAgeTicks, -87f, 0f);
        return 0f;
    }

    private float ChooserMenuOffsetY()
    {
        if (_chooserUiPhase == ChooserUiPhase.SlidingIn)
            return SeedChooserLayout.AnimateCurve(0, SeedChooserLayout.SlideTicks, _chooserAgeTicks, -50f, -10f);
        if (_chooserUiPhase is ChooserUiPhase.Interactive or ChooserUiPhase.SlidingOut)
            return -10f;
        return -50f;
    }

    private static Rect2 ChooserRectToScene(ChooserRect rect, float offsetY) =>
        new(rect.X, rect.Y + offsetY, rect.Width, rect.Height);

    private Rect2 ChooserStartRect() => ChooserRectToScene(SeedChooserLayout.StartButton, ChooserPanelOffsetY());

    private Rect2 ChooserMenuRect()
    {
        var rect = SeedChooserLayout.MenuButton;
        return new Rect2(rect.X, ChooserMenuOffsetY(), rect.Width, rect.Height);
    }

    /// <summary>Widget-local packet rect for a seed type index (0..47 grid, 48 Imitater button).</summary>
    private Rect2 ChooserSeedSlotRect(int seedIndex, bool sevenRows)
    {
        var (x, y) = SeedChooserLayout.ChooserPosition(seedIndex, sevenRows);
        return new Rect2(x, y, SeedPacketWidth, SeedPacketHeight);
    }

    private ChooserSeed? ChooserFindSeed(int seedIndex)
    {
        foreach (var seed in _chooserSeeds)
        {
            if (seed.SeedIndex == seedIndex) return seed;
        }
        return null;
    }

    private ChooserSeed? ChooserSeedHitTest(Vector2 position)
    {
        // Widget-local coords: during Interactive the widget is at y=0, so scene == local.
        var localY = position.Y - ChooserPanelOffsetY();
        var localX = position.X;
        foreach (var seed in _chooserSeeds)
        {
            if (localX >= seed.X && localX < seed.X + SeedPacketWidth &&
                localY >= seed.Y && localY < seed.Y + SeedPacketHeight)
                return seed;
        }
        return null;
    }

    // ---------------------------------------------------------------------
    // Picking / cancelling (ClickedSeedInChooser / ClickedSeedInBank)
    // ---------------------------------------------------------------------
    private void ChooserPickSeed(ChooserSeed seed)
    {
        if (seed.State != ChooserSeedState.InChooser)
            return;
        var required = RequiredChooserCount();
        if (_chooserSeedsInBank >= required)
            return;
        var slot = _chooserSeedsInBank;
        var (endX, endY) = SeedChooserLayout.BankPosition(slot, required);
        seed.StartX = seed.X;
        seed.StartY = seed.Y;
        seed.EndX = endX;
        seed.EndY = endY;
        seed.TimeStartMotion = _chooserAgeTicks;
        seed.TimeEndMotion = _chooserAgeTicks + SeedChooserLayout.FlightTicks;
        seed.State = ChooserSeedState.FlyingToBank;
        seed.SeedIndexInBank = slot;
        _chooserSeedsInFlight++;
        _chooserSeedsInBank++;
        if (!_chooserSelection.Contains(seed.SeedId))
            _chooserSelection.Add(seed.SeedId);
        _audio.PlaySfx("tap.ogg", -8f);
        GD.Print($"LEVEL chooser pick seed={seed.SeedId} index={seed.SeedIndex} slot={slot} " +
                 $"bank={_chooserSeedsInBank}/{required} flight=({seed.StartX},{seed.StartY})->({endX},{endY}) " +
                 $"ticks={seed.TimeStartMotion}..{seed.TimeEndMotion}");
    }

    private void ChooserCancelSeed(ChooserSeed seed)
    {
        if (seed.State != ChooserSeedState.InBank)
            return;
        var required = RequiredChooserCount();
        var oldSlot = seed.SeedIndexInBank;
        // Seeds behind the removed slot slide one slot to the left over 15 ticks.
        foreach (var other in _chooserSeeds)
        {
            if (other.State != ChooserSeedState.InBank || other.SeedIndexInBank <= oldSlot)
                continue;
            other.StartX = other.X;
            other.StartY = other.Y;
            var (nextX, nextY) = SeedChooserLayout.BankPosition(other.SeedIndexInBank - 1, required);
            other.EndX = nextX;
            other.EndY = nextY;
            other.TimeStartMotion = _chooserAgeTicks;
            other.TimeEndMotion = _chooserAgeTicks + SeedChooserLayout.BankShiftTicks;
            other.SeedIndexInBank -= 1;
            other.State = ChooserSeedState.FlyingToBank;
            _chooserSeedsInFlight++;
        }
        // The clicked seed returns to its chooser cell over 25 ticks.
        seed.StartX = seed.X;
        seed.StartY = seed.Y;
        var (homeX, homeY) = SeedChooserLayout.ChooserPosition(seed.SeedIndex, _chooserSevenRows);
        seed.EndX = homeX;
        seed.EndY = homeY;
        seed.TimeStartMotion = _chooserAgeTicks;
        seed.TimeEndMotion = _chooserAgeTicks + SeedChooserLayout.FlightTicks;
        seed.State = ChooserSeedState.FlyingToChooser;
        seed.SeedIndexInBank = 0;
        _chooserSeedsInBank = Math.Max(0, _chooserSeedsInBank - 1);
        _chooserSeedsInFlight++;
        _chooserSelection.Remove(seed.SeedId);
        _audio.PlaySfx("tap.ogg", -8f);
        GD.Print($"LEVEL chooser cancel seed={seed.SeedId} index={seed.SeedIndex} slot={oldSlot} " +
                 $"bank={_chooserSeedsInBank}/{required} return=({seed.StartX},{seed.StartY})->({homeX},{homeY}) " +
                 $"ticks={seed.TimeStartMotion}..{seed.TimeEndMotion}");
    }

    // ---------------------------------------------------------------------
    // Input
    // ---------------------------------------------------------------------
    private bool HandleChooserClick(Vector2 position)
    {
        var down = HandleChooserPointerDown(position);
        var up = HandleChooserPointerUp(position);
        return down || up;
    }

    /// <summary>Left mouse button down inside the chooser. Seeds act on down (source MouseDown).</summary>
    private bool HandleChooserPointerDown(Vector2 position)
    {
        EnsureChooserState();
        _chooserPointer = position;
        if (_chooserUiPhase != ChooserUiPhase.Interactive)
            return false;
        if (_chooserPressedButton != ChooserButton.None)
            return false;
        if (_chooserSeedsInFlight > 0)
            LandAllChooserFlights();
        var required = RequiredChooserCount();
        if (ChooserMenuRect().HasPoint(position))
        {
            _chooserPressedButton = ChooserButton.Menu;
            _audio.PlaySfx("gravebutton.ogg", -6f);
            return true;
        }
        if (ChooserStartRect().HasPoint(position))
        {
            if (ChooserStartEnabled)
            {
                _chooserPressedButton = ChooserButton.Start;
                _audio.PlaySfx("tap.ogg", -8f);
            }
            return true;
        }
        var hit = ChooserSeedHitTest(position);
        if (hit == null)
            return false;
        if (hit.State == ChooserSeedState.InBank)
            ChooserCancelSeed(hit);
        else if (hit.State == ChooserSeedState.InChooser)
            ChooserPickSeed(hit);
        return true;
    }

    /// <summary>Left mouse button up: Start / Menu trigger here (source MouseUp/ButtonDepress).</summary>
    private bool HandleChooserPointerUp(Vector2 position)
    {
        if (_chooserPressedButton == ChooserButton.None)
            return false;
        var pressed = _chooserPressedButton;
        _chooserPressedButton = ChooserButton.None;
        if (_chooserUiPhase != ChooserUiPhase.Interactive)
            return true;
        if (pressed == ChooserButton.Menu)
        {
            if (ChooserMenuRect().HasPoint(position))
                OpenChooserMenu();
            return true;
        }
        if (pressed == ChooserButton.Start)
        {
            if (ChooserStartRect().HasPoint(position) && ChooserStartEnabled && _chooserSeedsInFlight == 0)
                ConfirmChooser(_chooserSelection.ToList());
            return true;
        }
        return true;
    }

    /// <summary>Esc / the Menu stone button: Board::DoNewOptions(false), the in-game Options page.</summary>
    private void OpenChooserMenu()
    {
        if (_runtime == null || _runtime.Phase != LevelPhase.Chooser || !IsChooserInteractive || _paused)
            return;
        GD.Print($"LEVEL chooser MENU open age={_chooserAgeTicks} bank={_chooserSeedsInBank}");
        SetPaused(true, dialog: false);
    }

    private bool OpenChooserMenuFromKey()
    {
        if (_runtime == null || _runtime.Phase != LevelPhase.Chooser || !IsChooserInteractive || _paused)
            return false;
        OpenChooserMenu();
        return true;
    }

    private void ConfirmChooser(IReadOnlyList<string> selection)
    {
        if (_runtime == null || _runtime.Phase != LevelPhase.Chooser)
            return;
        EnsureChooserState();
        var interactive = _chooserUiPhase == ChooserUiPhase.Interactive;
        _runtime.ConfirmChooser(selection);
        _chooserPressedButton = ChooserButton.None;
        if (interactive)
        {
            _chooserUiPhase = ChooserUiPhase.SlidingOut;
            _chooserCloseStartTick = _chooserAgeTicks;
            GD.Print($"LEVEL chooser confirmed [{string.Join(",", selection)}] -> phase={_runtime.Phase} " +
                     $"close={_chooserCloseStartTick}..{_chooserCloseStartTick + SeedChooserLayout.SlideTicks}");
        }
        else
        {
            // --start-phase=ready and other startup seeks confirm before the panel is interactive;
            // there is no panel to slide out yet.
            _chooserUiPhase = ChooserUiPhase.None;
            GD.Print($"LEVEL chooser confirmed [{string.Join(",", selection)}] -> phase={_runtime.Phase}");
        }
    }

    // ---------------------------------------------------------------------
    // Drawing (SeedChooserScreen::Draw)
    // ---------------------------------------------------------------------
    private void DrawChooser(CanvasItem canvas)
    {
        if (_chooserUiPhase == ChooserUiPhase.None)
            return;
        EnsureChooserState();
        if (_chooserUiPhase == ChooserUiPhase.None)
            return;
        var offsetY = ChooserPanelOffsetY();
        var required = RequiredChooserCount();
        var bankOffsetY = ChooserBankOffsetY();

        // The board's seed bank sits behind the panel: at x=0 during seed choosing.
        DrawChooserSeedBank(canvas, required, bankOffsetY);

        var background = _assets.Texture("SeedChooser_Background.png");
        if (background != null)
        {
            canvas.DrawTexture(background, new Vector2(0f, SeedChooserLayout.PanelTop + offsetY));
        }
        else
        {
            canvas.DrawRect(new Rect2(0f, SeedChooserLayout.PanelTop + offsetY, SeedChooserLayout.PanelWidth,
                SeedChooserLayout.PanelHeight), new Color(0.35f, 0.19f, 0.09f));
        }

        if (_chooserHasImitater)
        {
            var addOn = _assets.Texture("SeedChooser_ImitaterAddOn.png");
            if (addOn != null)
            {
                var addOnRect = ChooserRectToScene(SeedChooserLayout.ImitaterAddOnRect, offsetY);
                canvas.DrawTextureRect(addOn, addOnRect, false);
            }
        }

        DrawChooserTitle(canvas, offsetY);

        var silhouette = _assets.Texture("SeedPacketSilhouette.png");
        var gridSlots = SeedChooserLayout.GridSlotCount(_chooserSevenRows);
        for (var seedIndex = 0; seedIndex < gridSlots; seedIndex++)
        {
            var seed = ChooserFindSeed(seedIndex);
            var (gridX, gridY) = SeedChooserLayout.GridPosition(seedIndex, _chooserSevenRows);
            if (seed == null)
            {
                if (silhouette != null)
                    canvas.DrawTexture(silhouette, new Vector2(gridX, gridY + offsetY));
                continue;
            }
            if (seed.State == ChooserSeedState.InChooser)
            {
                DrawChooserPacket(canvas, seed.SeedId, new Vector2(seed.X, seed.Y + offsetY), ghost: false);
            }
            else
            {
                // DrawSeedPacket(..., grayness 55): an emptied cell keeps the card as a dark ghost.
                DrawChooserPacket(canvas, seed.SeedId, new Vector2(gridX, gridY + offsetY), ghost: true);
            }
        }

        // Empty bank slots show IMAGE_SEEDPACKETSILHOUETTE, then every landed bank seed.
        for (var slot = 0; slot < required; slot++)
        {
            var occupied = false;
            foreach (var seed in _chooserSeeds)
            {
                if (seed.State == ChooserSeedState.InBank && seed.SeedIndexInBank == slot)
                {
                    occupied = true;
                    break;
                }
            }
            if (occupied || silhouette == null)
                continue;
            var (bx, by) = SeedChooserLayout.BankPosition(slot, required);
            // SeedChooserScreen::Draw places bank silhouettes in board space (GetSeedPositionInBank),
            // so they stay with the seed bank instead of moving with the chooser widget.
            canvas.DrawTexture(silhouette, new Vector2(bx, by + bankOffsetY));
        }

        foreach (var seed in _chooserSeeds)
        {
            if (seed.State == ChooserSeedState.InBank)
                // In-bank packets subtract the widget offset (aPosY -= mY) and stay at the top
                // bank while the chooser panel slides out after Let's Rock.
                DrawChooserPacket(canvas, seed.SeedId, new Vector2(seed.X, seed.Y), ghost: false);
        }

        // The Imitater is not a grid cell: it is IMAGE_IMITATERSEED at (464,515); the disabled
        // image is used while the Imitater has left the chooser (UpdateImitaterButton).
        var imitater = ChooserFindSeed(SeedChooserLayout.ImitaterSeedIndex);
        if (imitater != null)
        {
            var imageName = imitater.State == ChooserSeedState.InChooser
                ? "ImitaterSeed.png"
                : "ImitaterSeedDisabled.png";
            var imitaterTexture = _assets.Texture(imageName);
            if (imitaterTexture != null)
            {
                canvas.DrawTexture(imitaterTexture, new Vector2(imitater.X, imitater.Y + offsetY));
            }
            else if (imitater.State == ChooserSeedState.InChooser)
            {
                DrawChooserPacket(canvas, imitater.SeedId, new Vector2(imitater.X, imitater.Y + offsetY), ghost: false);
            }
            else
            {
                DrawChooserPacket(canvas, imitater.SeedId, new Vector2(imitater.X, imitater.Y + offsetY), ghost: true);
            }
        }

        // Flying packets draw above the imitater button (source Draw order).
        foreach (var seed in _chooserSeeds)
        {
            if (seed.State is ChooserSeedState.FlyingToBank or ChooserSeedState.FlyingToChooser)
                DrawChooserPacket(canvas, seed.SeedId, new Vector2(seed.X, seed.Y + offsetY), ghost: false);
        }

        DrawChooserStartButton(canvas, offsetY);
        DrawChooserMenuButton(canvas);
        DrawChooserTooltip(canvas, offsetY);
    }

    private void DrawChooserPacket(CanvasItem canvas, string seedId, Vector2 topLeft, bool ghost)
    {
        var style = ghost
            ? new SeedPacketStyle(0f, SeedChooserLayout.GhostGrayness, true)
            : SeedPacketStyle.Normal;
        _packetRenderer.Draw(canvas, seedId, topLeft, 1f, style, _fontPrice);
    }

    private void DrawChooserSeedBank(CanvasItem canvas, int required, float bankOffsetY)
    {
        var bank = _assets.Texture("SeedBank.png");
        if (bank != null)
        {
            canvas.DrawTexture(bank, new Vector2(0f, bankOffsetY));
            var extra = SeedChooserLayout.BankExtraWidth(required);
            if (extra > 0)
            {
                var source = new Rect2(446 - 12, 0, extra + 12, 87);
                canvas.DrawTextureRectRegion(bank, new Rect2(446 - 12, bankOffsetY, extra + 12, 87), source);
            }
        }
        else
        {
            canvas.DrawRect(new Rect2(0f, bankOffsetY, Math.Max(446, 446 + SeedChooserLayout.BankExtraWidth(required)), 87f),
                new Color(0.45f, 0.24f, 0.11f));
        }
        if (_fontSun != null)
        {
            // SeedBank::Draw: SunMoney centered at x=34 (bank-local; bank is at x=0), baseline 78.
            _fontSun.DrawCentered(canvas, _plan.StartingSun.ToString(CultureInfo.InvariantCulture),
                new Vector2(39f, 73.5f + bankOffsetY), 1f, Colors.Black);
        }
    }

    private void DrawChooserTitle(CanvasItem canvas, float offsetY)
    {
        var text = _loc.Text("CHOOSE_YOUR_PLANTS", "CHOOSE YOUR PLANTS!");
        if (_loc.IsChinese)
        {
            var cnFont = _assets.Font("cn19") ?? _loc.LabelFont ?? _fontHint;
            // CN capture cn_11: 117x19 px gold ink (212,158,43), 1 px black outline, centered on
            // x=231 with baseline 112.
            DrawFontBaselineCenteredWithOutline(canvas, cnFont, text, 231f, 112f + offsetY, 1f,
                new Color(212f / 255f, 158f / 255f, 43f / 255f), Colors.Black, 1);
            return;
        }
        var font = _assets.Font("DwarvenTodcraft18Yellow") ?? _fontHint;
        // PvzpDrawString(g, "[CHOOSE_YOUR_PLANTS]", 229, 110, FONT_DWARVENTODCRAFT18YELLOW, White, CENTER).
        DrawFontBaselineCentered(canvas, font, text, 229f, 110f + offsetY, 1f, Colors.White);
    }

    private void DrawChooserStartButton(CanvasItem canvas, float offsetY)
    {
        var rect = ChooserRectToScene(SeedChooserLayout.StartButton, offsetY);
        var enabled = ChooserStartEnabled;
        var pointerInside = rect.HasPoint(_chooserPointer);
        var hover = enabled && pointerInside && _chooserUiPhase == ChooserUiPhase.Interactive && !_paused;
        var down = hover && _chooserPressedButton == ChooserButton.Start;
        var image = !enabled
            ? _assets.Texture("SeedChooser_Button_Disabled.png") ?? _assets.Texture("SeedChooser_Button.png")
            : _assets.Texture("SeedChooser_Button.png");
        var shift = down ? 1f : 0f;
        var drawRect = new Rect2(rect.Position + new Vector2(shift, shift), rect.Size);
        if (image != null)
            canvas.DrawTextureRect(image, drawRect, false, Colors.White);
        else
            canvas.DrawRect(drawRect, new Color(0.55f, 0.3f, 0.12f));

        var label = _loc.Text("LETS_ROCK_BUTTON", "LET'S ROCK!");
        var labelColor = enabled ? Colors.White : new Color(64f / 255f, 64f / 255f, 64f / 255f);
        if (_loc.IsChinese)
        {
            var cnFont = _assets.Font("cn19") ?? _loc.LabelFont ?? _fontSmall;
            DrawFontBaselineCentered(canvas, cnFont, label, rect.Position.X + rect.Size.X * 0.5f + shift,
                rect.Position.Y + 27f + shift, 1f, labelColor);
        }
        else
        {
            var font = _assets.Font("DwarvenTodcraft18Yellow") ?? _fontSmall;
            // GameButton: centered, textOffsetY=-1; same 156x42/Y+27 baseline as AwardScreen primary.
            DrawFontBaselineCentered(canvas, font, label, rect.Position.X + rect.Size.X * 0.5f + shift,
                rect.Position.Y + 27f + shift, 1f, labelColor);
        }

        if (hover)
        {
            var glow = _assets.Texture("SeedChooser_Button_Glow.png");
            if (glow != null)
                canvas.DrawTextureRect(glow, rect, false, Colors.White);
        }
    }

    private void DrawChooserMenuButton(CanvasItem canvas)
    {
        var rect = ChooserMenuRect();
        var label = _loc.Text("MENU_BUTTON", _loc.IsChinese ? "菜单" : "Menu") ?? string.Empty;
        var pointerInside = rect.HasPoint(_chooserPointer);
        var enabled = _chooserUiPhase == ChooserUiPhase.Interactive && !_paused;
        var hover = enabled && pointerInside;
        var down = hover && _chooserPressedButton == ChooserButton.Menu;
        DrawStoneButton(canvas, rect, label.Trim(), down, hover);
    }

    private string ChooserTooltipBody(ChooserSeed seed)
    {
        if (_packetRenderer.CardCatalog.TryGet(seed.SeedId, out var identity))
        {
            var key = string.IsNullOrWhiteSpace(identity.TooltipKey) ? seed.SeedId + "_TOOLTIP" : identity.TooltipKey;
            var text = _loc.Text(key, string.Empty);
            if (!string.IsNullOrEmpty(text)) return text;
            if (!string.IsNullOrWhiteSpace(identity.FallbackTooltip)) return identity.FallbackTooltip;
        }
        return _loc.Text(seed.SeedId + "_TOOLTIP", string.Empty);
    }

    private void DrawChooserTooltip(CanvasItem canvas, float offsetY)
    {
        if (_chooserUiPhase != ChooserUiPhase.Interactive || _paused || _chooserSeedsInFlight > 0)
            return;
        var pointer = _chooserPointer;
        if (!new Rect2(0, 0, ReferenceWidth, ReferenceHeight).HasPoint(pointer))
            return;
        var seed = ChooserSeedHitTest(pointer);
        if (seed == null)
            return;
        var title = CardDisplayName(seed.SeedId);
        var body = ChooserTooltipBody(seed);
        if (string.IsNullOrWhiteSpace(title) && string.IsNullOrWhiteSpace(body))
            return;
        var bodyFont = _loc.IsChinese ? _loc.SmallFont ?? _fontPrice : _fontPrice;
        var titleFont = _loc.IsChinese ? _loc.LabelFont ?? bodyFont : _assets.Font("BrianneTod16") ?? bodyFont;
        if (bodyFont == null || titleFont == null)
            return;
        var maxWidth = Math.Max(titleFont.Measure(title, 1f), body.Length > 0 ? bodyFont.Measure(body, 1f) : 0f);
        var wrapWidth = Math.Max(maxWidth - 30f, 100f);
        var lines = body.Length > 0 ? WrapTooltipLines(bodyFont, body, wrapWidth) : new List<string>();
        foreach (var line in lines)
            maxWidth = Math.Max(maxWidth, bodyFont.Measure(line, 1f));
        const float titleSlot = 18f;
        const float bodySlot = 14f;
        var width = maxWidth + 10f;
        var height = 6f + (title.Length > 0 ? titleSlot : 0f);
        if (lines.Count > 0) height += lines.Count * bodySlot - 2f;
        var x = Mathf.Clamp((SeedPacketWidth - width) * 0.5f + seed.X, 0f, ReferenceWidth - width);
        var y = seed.Y + SeedPacketHeight + offsetY;
        var rect = new Rect2(x, y, width, height);
        canvas.DrawRect(rect, new Color(1f, 1f, 200f / 255f));
        canvas.DrawRect(new Rect2(x, y, width - 1f, height - 1f), Colors.Black, false, 1f);
        var penY = y + 1f;
        if (title.Length > 0)
        {
            titleFont.DrawCentered(canvas, title, new Vector2(x + width * 0.5f, penY + titleSlot * 0.5f - 1f), 1f, Colors.Black);
            penY += titleSlot;
        }
        for (var i = 0; i < lines.Count; i++)
        {
            if (lines[i].Length == 0) continue;
            bodyFont.DrawCentered(canvas, lines[i], new Vector2(x + width * 0.5f, penY + bodySlot * 0.5f), 1f, Colors.Black);
            penY += bodySlot;
        }
    }
}