using System.Globalization;
using Godot;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.Presentation.Actors;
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
///    seed back to its cell (25 ticks); r97: Let's Rock is enabled with any non-empty
///    banked subset (0 stays disabled), and the unused capacity keeps its silhouette slots;
///  * Start (154,545,156x42), Menu stone button (681,-10,117x46), Imitater button (464,515),
///    SOUND_TAP on every pick/cancel and the original slide-on/off (516 px, 25 ticks).
/// The pool/required count still come exclusively from SeedChooserPolicy via LevelRuntime;
/// no level id is consulted anywhere in this file.
/// </summary>
public partial class LevelScene
{
    private enum ChooserSeedState { InChooser, FlyingToBank, InBank, FlyingToChooser }
    private enum ChooserUiPhase { None, SlidingIn, Interactive, SlidingOut }
    private enum ChooserButton { None, Start, Menu, Almanac, Store, Reselect, WarningYes, WarningNo }

    private sealed class ChooserSeed
    {
        public string SeedId = string.Empty;
        public int SeedIndex;
        public int X, Y;
        public int StartX, StartY, EndX, EndY;
        public int TimeStartMotion, TimeEndMotion;
        public ChooserSeedState State;
        public int SeedIndexInBank;
        /// <summary>W5 M2: SeedChooserScreen::CrazyDavePickSeeds auto-picked card (locked in bank).</summary>
        public bool CrazyDavePicked;
        /// <summary>R149 P49: chosen IMITATER target canonical seed id (empty otherwise).</summary>
        public string ImitaterTargetId = string.Empty;
        /// <summary>v1.1.0 M33: 1051 SeedChooserScreen::SeedNotAllowedToPick (LAST_STAND sun
        /// producers). Drawn as a grayed 115 packet in the chooser, not clickable, tooltip
        /// NOT_ALLOWED_ON_THIS_LEVEL; it stays out of the bank and counts toward nothing.</summary>
        public bool NotAllowed;
    }

    private readonly List<ChooserSeed> _chooserSeeds = new();
    private readonly List<string> _chooserSelection = new();
    private ChooserUiPhase _chooserUiPhase = ChooserUiPhase.None;
    private ChooserButton _chooserPressedButton = ChooserButton.None;
    // r86 SeedChooserScreen_Almanac: visible only while CanShowAlmanac(profile.Level,
    // profile.AdventureFinished). Refreshed when the chooser begins and after the dialog closes.
    private bool _chooserAlmanacUnlocked;
    private bool _chooserSevenRows;
    private bool _chooserHasImitater;
    private bool _chooserImitaterDialogOpen;
    private string _chooserImitaterDialogHover = string.Empty;
    // v1.1.0 I02: 1051 ImitaterDialog modal child state (Dialog drag + cached screen rect).
    private Vector2 _chooserImitaterDialogOffset;
    private bool _chooserImitaterDialogDragging;
    private Vector2 _chooserImitaterDialogGrab;
    private Rect2 _chooserLastImitaterDialogRect = new();
    // v1.1.0 I05: 2x nearest-derived ImitaterSeed/Disabled button textures for HD windows.
    private readonly Dictionary<string, Texture2D> _chooserImitaterButtonHd = new();
    private int _chooserAgeTicks;
    private int _chooserCloseStartTick;
    // R103: last runtime SimClock.Tick consumed by the chooser UI logical clock.
    // No independent delta accumulator: Intro slide-in and Interactive chooser both advance
    // once per logical runtime 100Hz tick (the same clock that drives R102 previews).
    private int _chooserUiClockTick;
    private int _chooserSeedsInBank;
    private int _chooserSeedsInFlight;
    // r107/r108: the 16:9 X shift the currently stored seed X values were built with (-O).
    // Used to re-anchor the whole chooser (grid + bank) if More Settings flips 4:3<->16:9
    // while the chooser is open; 0 at 4:3.
    private float _chooserAnchorShift;
    // Last pointer position seen via _GuiInput (motion/button events). Using the event position
    // rather than GetLocalMousePosition keeps hover / tooltip identical for real OS input and
    // for Viewport.PushInput synthetic clicks in probes/selftests.
    private Vector2 _chooserPointer = new(-1f, -1f);
    // Last tooltip rectangle painted by DrawChooserTooltip (empty = hidden); read by the
    // real-input probe/selftests to assert original width and preview-area clamping.
    private Rect2 _chooserLastTooltipRect = new();
    private string _chooserLastTooltipWarningKey = string.Empty;
    private string _chooserLastTooltipWarningText = string.Empty;
    private Color _chooserLastTooltipWarningColor = new Color(1f, 0f, 0f);
    // R94 MECH-02 ToolTipWidget::FlashWarning: 70 updates, warning alternates black while counter%20<10.
    private int _chooserTooltipWarningFlashCounter;
    // W5 M2: SeedChooserScreen::DisplayRepickWarningDialog warning key (empty = no dialog).
    private string _chooserWarningKey = string.Empty;
    private string _chooserWarningMessageText = string.Empty;
    private float _chooserLastWarningMaxLineWidth;
    private int _chooserLastWarningLineCount;
    private float _chooserLastWarningBodyBlockHeight;
    private float _chooserLastWarningBodyCenterX;
    // R121 user feedback: native LawnDialog auto-sized geometry (source CalcSize + Resize).
    // All hit-testing (pointer down/up, keyboard accept/repick) uses these cached rects.
    private Rect2 _chooserWarningDialogRect;
    private Rect2 _chooserWarningYesRect;
    private Rect2 _chooserWarningNoRect;
    private readonly List<string> _chooserWarningLines = new();
    private string _chooserWarningTitleFontName = string.Empty;
    private string _chooserWarningBodyFontName = string.Empty;
    private string _chooserWarningButtonFontName = string.Empty;
    private string _chooserWarningFrameArt = string.Empty;
    // R95: all source-order warnings for the current Start click; YES advances the index to the next.
    private readonly List<SeedChooserStartDecision> _chooserWarningQueue = new();
    private int _chooserWarningIndex;
    // r123 “重选上次卡牌”: saved Let's Rock history loaded when the chooser opens, and the
    // staggered playback queue that re-picks legal saved cards with the native flight.
    private List<string> _chooserLastPicks = new();
    private string _chooserLastPicksImitaterTarget = string.Empty;
    private readonly Queue<ChooserSeed> _chooserReselectQueue = new();
    private bool _chooserReselectActive;
    private int _chooserReselectNextTick;
    private int _chooserReselectLaunched;
    private int _chooserReselectPlanned;

    private string ChooserImitaterTargetId => ChooserFindSeed(SeedChooserLayout.ImitaterSeedIndex)?.ImitaterTargetId ?? string.Empty;
    private bool IsChooserUiVisible => _chooserUiPhase != ChooserUiPhase.None;
    private bool IsChooserInteractive => _chooserUiPhase == ChooserUiPhase.Interactive;
    // r97: user-requested — Let's Rock accepts any non-empty subset of the chooser capacity
    // (a full bank still works). 0 stays disabled: an empty ChooserSelected is also the
    // runtime's sentinel for the auto-card path, so an empty manual selection is not a start.
    private bool ChooserStartEnabled => SeedChooserLayout.CanStartChooser(_chooserSeedsInBank, RequiredChooserCount());

    // r123 “重选上次卡牌”: only an interactive, unpaused chooser whose persisted history
    // still yields at least one addable card from the CURRENT pool shows the button as usable.
    private bool ChooserReselectEnabled =>
        _chooserUiPhase == ChooserUiPhase.Interactive && !_paused && !_inLevelAlmanacOpen &&
        !IsChooserStoreOpen && !_chooserReselectActive && ChooserReselectPlan().Count > 0;

    // ---------------------------------------------------------------------
    // State / lifecycle
    // ---------------------------------------------------------------------
    private void ResetChooserUi()
    {
        _chooserUiPhase = ChooserUiPhase.None;
        _chooserSeeds.Clear();
        _chooserPressedButton = ChooserButton.None;
        _chooserAlmanacUnlocked = false;
        _chooserStoreUnlocked = false;
        _chooserSevenRows = false;
        _chooserHasImitater = false;
        _chooserImitaterDialogOpen = false;
        _chooserImitaterDialogHover = string.Empty;
        _chooserImitaterDialogOffset = Vector2.Zero;
        _chooserImitaterDialogDragging = false;
        _chooserImitaterDialogGrab = Vector2.Zero;
        _chooserLastImitaterDialogRect = new Rect2();
        Input.SetDefaultCursorShape(Input.CursorShape.Arrow);
        _chooserAgeTicks = 0;
        _chooserCloseStartTick = 0;
        _chooserUiClockTick = 0;
        _chooserSeedsInBank = 0;
        _chooserSeedsInFlight = 0;
        _chooserAnchorShift = ChooserShiftX;
        _chooserLastTooltipRect = new Rect2();
        _chooserLastTooltipWarningKey = string.Empty;
        _chooserLastTooltipWarningText = string.Empty;
        _chooserLastTooltipWarningColor = new Color(1f, 0f, 0f);
        _chooserTooltipWarningFlashCounter = 0;
        _chooserWarningKey = string.Empty;
        _chooserWarningMessageText = string.Empty;
        _chooserLastWarningMaxLineWidth = 0f; _chooserLastWarningLineCount = 0; _chooserLastWarningBodyBlockHeight = 0f; _chooserLastWarningBodyCenterX = 0f;
        _chooserWarningDialogRect = default; _chooserWarningYesRect = default; _chooserWarningNoRect = default;
        _chooserWarningLines.Clear();
        _chooserWarningTitleFontName = string.Empty; _chooserWarningBodyFontName = string.Empty;
        _chooserWarningButtonFontName = string.Empty; _chooserWarningFrameArt = string.Empty;
        _chooserWarningQueue.Clear();
        _chooserWarningIndex = 0;
        _chooserLastPicks.Clear();
        _chooserLastPicksImitaterTarget = string.Empty;
        _chooserReselectQueue.Clear();
        _chooserReselectActive = false;
        _chooserReselectNextTick = 0;
        _chooserReselectLaunched = 0;
        _chooserReselectPlanned = 0;
    }

    private void EnsureChooserState()
    {
        if (_runtime == null)
            return;
        // CutScene slide-on window starts at 4000 ms so the panel/bank finish their 25-tick
        // slide exactly at the 4250 ms freeze checkpoint (original TimeSeedChoserSlideOnEnd).
        // Synthetic --start-phase=chooser seeks stop at Phase Chooser; BeginChooser then runs
        // on the next frame while the runtime is already frozen at 4250.
        if (_chooserUiPhase == ChooserUiPhase.None &&
            (_runtime.Phase == LevelPhase.Chooser || _runtime.ChooserSlideOnDue))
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
        RefreshChooserAlmanacUnlock();
        RefreshChooserStoreUnlock();
        _chooserSelection.Clear();
        var pool = _runtime.ChooserPoolSeedIds;
        // v1.1.0 M35: 1051 SeedChooserScreen::Has7Rows 255-262 is a PROFILE condition
        // (HasFinishedAdventure / premium-plant purchases), not derived from the chooser pool.
        _chooserSevenRows = _runtime.ChooserSevenRows;
        foreach (var id in pool)
        {
            var seedIndex = ChooserSeedIndexFor(id);
            if (seedIndex < 0) continue;
            var (localX, y) = SeedChooserLayout.ChooserPosition(seedIndex, _chooserSevenRows);
            var x = ChooserAnchorXi(localX);
            _chooserSeeds.Add(new ChooserSeed
            {
                SeedId = id, SeedIndex = seedIndex, X = x, Y = y,
                StartX = x, StartY = y, EndX = x, EndY = y, State = ChooserSeedState.InChooser,
                NotAllowed = ChooserSeedNotAllowedNow(id),
            });
            if (seedIndex == SeedChooserLayout.ImitaterSeedIndex)
                _chooserHasImitater = true;
        }
        _chooserUiPhase = ChooserUiPhase.SlidingIn;
        _chooserAgeTicks = 0;
        _chooserUiClockTick = 0;
        // R103: BeginChooser can happen after AdvanceRuntime already consumed several logical
        // ticks of this frame (e.g. 3970→4020 +5 tick hitch). Seed the UI with only the ticks
        // since slide-on 4000 (never the whole frame delta): at 4020 age=2, at 4240 age=24,
        // at 4250 age=25 Interactive exactly when runtime switches Phase Intro→Chooser.
        // A synthetic SeekTo/--start-phase enters PhaseChooser with SimClock.Tick==0: keep
        // age0 SlidingIn so manual SettleChooserForTest selftests retain their contract.
        var naturalBegin = _runtime != null && _runtime.SimulationClockTick > 0 &&
            ((_runtime.Phase == LevelPhase.Intro && _runtime.ChooserSlideOnDue) ||
             (_runtime.Phase == LevelPhase.Chooser));
        if (naturalBegin)
        {
            int elapsedTicksSinceSlideStart;
            if (_runtime!.Phase == LevelPhase.Chooser)
            {
                // R104: a single huge frame can cross both slide-start and4000→4250 entry
                // (Phase now Chooser). Entry happened exactly25 logical ticks after slide
                // start; include any additional SimClock ticks after the transition within
                // the same Advance so age = clock - slideOnClock (never short by overshoot).
                elapsedTicksSinceSlideStart = SeedChooserLayout.SlideTicks + Math.Max(0,
                    _runtime.SimulationClockTick - _runtime.ChooserEntrySimClockTick);
            }
            else
            {
                // R104 correction: slide window is EffectiveCutsceneTick 4000..4250, i.e.
                // TimelineTick 6500..6750 for 5-1 first-time DaveShift=2500. Using raw
                // TimelineTick-4000 skipped the slide-in entirely on 5-1.
                elapsedTicksSinceSlideStart = Math.Clamp(
                    (_runtime.EffectiveCutsceneTick - SeedChooserLayout.ChooserSlideOnCutsceneStartTick) / 10,
                    0, SeedChooserLayout.SlideTicks);
            }
            _chooserUiClockTick = _runtime.SimulationClockTick - elapsedTicksSinceSlideStart;
        }
        LoadChooserLastPicks();
        if (_runtime.ChooserAdventureReplay && _runtime.RestoredChooserSelection.Count == 0)
            ApplyCrazyDaveChooserPicks();
        if (_runtime.Phase == LevelPhase.Chooser && _runtime.RestoredChooserSelection.Count > 0)
            RestoreChooserSelection(_runtime.RestoredChooserSelection, _runtime.RestoredChooserImitaterTargetId);
        // v1.0.21 SeedChooserScreen ctor 192-202: Seeing Stars pre-banks Starfruit in slot 0.
        ApplySeeingStarsChooserPreselection();
        GD.Print($"LEVEL chooser UI open pool={_chooserSeeds.Count} required={RequiredChooserCount()} " +
                 $"grid={(_chooserSevenRows ? 6 : 5)}x8 slots={SeedChooserLayout.GridSlotCount(_chooserSevenRows)} " +
                 $"imitater={_chooserHasImitater} slideTicks={SeedChooserLayout.SlideTicks} " +
                 $"phase={_runtime.Phase} timeline={_runtime.TimelineTick} almanac={_chooserAlmanacUnlocked} store={_chooserStoreUnlocked} " +
                 $"lastPicks={_chooserLastPicks.Count} reselectPlan={ChooserReselectPlan().Count}");
    }

    /// <summary>W5 M2 SeedChooserScreen::CrazyDavePickSeeds (208-274): finished-adventure
    /// adventure replay starts with three source-weighted, level-RNG-seeded cards already
    /// in the bank. Those three are mCrazyDavePicked=true and locked in the bank; roof
    /// zeroes TORCHWOOD's weight. No random choices for first-time/normal profiles.</summary>
    private void ApplyCrazyDaveChooserPicks()
    {
        if (_runtime == null) return;
        var required = RequiredChooserCount();
        var available = _runtime.ChooserPoolSeedIds;
        var picks = SeedChooserAdvisor.CrazyDavePickSeeds(_runtime.Definition, _data, _runtime.Seed, availableSeedIds: available);
        GD.Print($"LEVEL chooser CRAZY_DAVE picks=[{string.Join(",", picks)}] seed={_runtime.Seed} level={_runtime.Definition.Index} pool={available.Count} roof={SeedChooserAdvisor.StageHasRoof(_runtime.Definition)} torchwoodWeight={(SeedChooserAdvisor.CrazyDaveSeedWeights(_runtime.Definition, _data, available).TryGetValue("TORCHWOOD", out var tw) ? tw : -1)}");
        foreach (var id in picks)
        {
            if (_chooserSeedsInBank >= required) break;
            var match = ChooserFindSeedById(id);
            if (match == null || match.State != ChooserSeedState.InChooser) continue;
            var (bankX, bankY) = SeedChooserLayout.BankPosition(_chooserSeedsInBank, required);
            match.State = ChooserSeedState.InBank;
            match.SeedIndexInBank = _chooserSeedsInBank;
            match.StartX = match.EndX = match.X = ChooserAnchorXi(bankX);
            match.StartY = match.EndY = match.Y = bankY;
            match.TimeStartMotion = 0;
            match.TimeEndMotion = 0;
            match.CrazyDavePicked = true;
            _chooserSelection.Add(match.SeedId);
            _chooserSeedsInBank++;
        }
        GD.Print($"LEVEL chooser CRAZY_DAVE bank={_chooserSeedsInBank}/{required} locked=[{string.Join(",", _chooserSeeds.Where(s => s.CrazyDavePicked).Select(s => s.SeedId))}]");
    }

    /// <summary>r90: re-apply the picks saved with a Chooser-phase midlevel snapshot.
    /// Selection order is already bank-slot order (pick appends, cancel removes and shifts in
    /// lockstep); every saved card is placed straight into InBank at its final slot with zero
    /// flight timers, so a resumed chooser never repeats the fly-to-bank animation and normal
    /// pick / cancel / Let's Rock handling continues from the restored bank.</summary>
    private void RestoreChooserSelection(IReadOnlyList<string> selection, string imitaterTargetId = "")
    {
        var required = RequiredChooserCount();
        var slot = 0;
        foreach (var seedId in selection)
        {
            if (slot >= required)
                break;
            ChooserSeed? match = null;
            foreach (var seed in _chooserSeeds)
            {
                if (string.Equals(seed.SeedId, seedId, StringComparison.OrdinalIgnoreCase))
                {
                    match = seed;
                    break;
                }
            }
            if (match == null || match.State != ChooserSeedState.InChooser)
                continue;
            var (bankX, bankY) = SeedChooserLayout.BankPosition(slot, required);
            match.State = ChooserSeedState.InBank;
            match.SeedIndexInBank = slot;
            if (match.SeedIndex == SeedChooserLayout.ImitaterSeedIndex)
                match.ImitaterTargetId = imitaterTargetId ?? string.Empty;
            match.StartX = match.EndX = match.X = ChooserAnchorXi(bankX);
            match.StartY = match.EndY = match.Y = bankY;
            match.TimeStartMotion = 0;
            match.TimeEndMotion = 0;
            _chooserSelection.Add(match.SeedId);
            slot++;
        }
        _chooserSeedsInBank = _chooserSelection.Count;
        _chooserSeedsInFlight = 0;
        GD.Print($"LEVEL chooser RESTORE selection=[{string.Join(",", _chooserSelection)}] " +
                 $"bank={_chooserSeedsInBank}/{required} start={ChooserStartEnabled}");
    }

    /// <summary>r123: load this profile's saved Let's Rock bank order. The roster is read from
    /// disk on every chooser open, so closing/reopening the scene or moving to another level
    /// sees the latest save; any IO problem only logs a warning and leaves an empty history.</summary>
    private void LoadChooserLastPicks()
    {
        _chooserLastPicks = new List<string>();
        try
        {
            var profile = UserProfileStore.LoadOrCreate();
            _chooserLastPicks = UserProfileStore.LoadLastSeedChoice(profile);
            _chooserLastPicksImitaterTarget = UserProfileStore.LoadLastSeedChoiceTarget(profile);
            GD.Print($"LEVEL chooser last-picks loaded count={_chooserLastPicks.Count} " +
                     $"saved=[{string.Join(",", _chooserLastPicks)}] imitaterTarget={_chooserLastPicksImitaterTarget}");
        }
        catch (Exception exception)
        {
            GD.PushWarning($"LEVEL chooser last-pick history load failed: {exception.Message}");
        }
    }

    private ChooserSeed? ChooserFindSeedById(string seedId)
    {
        foreach (var seed in _chooserSeeds)
        {
            if (string.Equals(seed.SeedId, seedId, StringComparison.OrdinalIgnoreCase))
                return seed;
        }
        return null;
    }

    /// <summary>r123: saved ids that are still legal + addable for the current chooser, in
    /// saved bank order. Intersects with the live chooser pool (policy-filtered unlocks), skips
    /// cards already banked/in flight and caps at the current required count. No card that was
    /// not saved is invented, so a changed pool simply leaves the missing slots for the player.</summary>
    private List<ChooserSeed> ChooserReselectPlan()
    {
        var plan = new List<ChooserSeed>();
        if (_chooserLastPicks.Count == 0 || _chooserSeeds.Count == 0)
            return plan;
        var pool = new List<string>(_chooserSeeds.Count);
        foreach (var seed in _chooserSeeds)
            pool.Add(seed.SeedId);
        var ids = SeedChooserMemory.PlanReselect(_chooserLastPicks, pool, _chooserSelection, RequiredChooserCount());
        foreach (var id in ids)
        {
            var seed = ChooserFindSeedById(id);
            if (seed is null || seed.State != ChooserSeedState.InChooser)
                continue;
            if (seed.SeedIndex == SeedChooserLayout.ImitaterSeedIndex)
            {
                // R151 D3/F-04: restore the saved chosen target, never enqueue an untargeted
                // Imitater (ChooserPickSeed would reject it). A stale target skips this card.
                var savedTarget = _chooserLastPicksImitaterTarget;
                var targetSeed = string.IsNullOrEmpty(savedTarget) ? null : ChooserFindSeedById(savedTarget);
                if (targetSeed is null || targetSeed.SeedIndex >= 40 || targetSeed.SeedIndex == SeedChooserLayout.ImitaterSeedIndex)
                    continue;
                seed.ImitaterTargetId = targetSeed.SeedId;
            }
            plan.Add(seed);
        }
        return plan;
    }

    /// <summary>r123: “重选上次卡牌”. Enqueues the legal saved cards and launches them one by
    /// one through the ordinary ChooserPickSeed flow (25-tick EASE_IN_OUT flight, tap.ogg).
    /// Until the last packet lands every chooser pointer/key input is swallowed: no early
    /// landing, no Start/Almanac/Menu/seed toggle and no reselect re-entry.</summary>
    private void BeginChooserReselect()
    {
        if (!ChooserReselectEnabled)
            return;
        var plan = ChooserReselectPlan();
        if (plan.Count == 0)
            return;
        _chooserReselectQueue.Clear();
        foreach (var seed in plan)
            _chooserReselectQueue.Enqueue(seed);
        _chooserReselectActive = true;
        _chooserReselectPlanned = plan.Count;
        _chooserReselectLaunched = 0;
        GD.Print($"LEVEL chooser RESELECT start saved=[{string.Join(",", _chooserLastPicks)}] " +
                 $"plan=[{string.Join(",", plan.Select(seed => seed.SeedId))}] imitaterTarget={_chooserLastPicksImitaterTarget} " +
                 $"bank={_chooserSeedsInBank}/{RequiredChooserCount()} age={_chooserAgeTicks} " +
                 $"stagger={SeedChooserLayout.ReselectStaggerTicks} flight={SeedChooserLayout.FlightTicks}");
        LaunchChooserReselectPick();
        _chooserReselectNextTick = _chooserAgeTicks + SeedChooserLayout.ReselectStaggerTicks;
        FinishChooserReselectIfDone();
    }

    private void LaunchChooserReselectPick()
    {
        while (_chooserReselectQueue.Count > 0)
        {
            var seed = _chooserReselectQueue.Dequeue();
            if (seed.State != ChooserSeedState.InChooser)
                continue;
            if (_chooserSeedsInBank >= RequiredChooserCount())
            {
                _chooserReselectQueue.Clear();
                return;
            }
            if (!ChooserPickSeed(seed))
            {
                GD.PushWarning($"LEVEL chooser RESELECT skipped rejected seed={seed.SeedId} target={seed.ImitaterTargetId}");
                continue;
            }
            _chooserReselectLaunched++;
            return;
        }
    }

    private void FinishChooserReselectIfDone()
    {
        if (!_chooserReselectActive)
            return;
        if (_chooserReselectQueue.Count > 0 || _chooserSeedsInFlight > 0)
            return;
        var planned = _chooserReselectPlanned;
        var launched = _chooserReselectLaunched;
        _chooserReselectActive = false;
        _chooserReselectLaunched = 0;
        _chooserReselectPlanned = 0;
        _chooserReselectNextTick = 0;
        GD.Print($"LEVEL chooser RESELECT done launched={launched}/{planned} " +
                 $"bank={_chooserSeedsInBank}/{RequiredChooserCount()} selection=[{string.Join(",", _chooserSelection)}] " +
                 $"start={ChooserStartEnabled} reselect={ChooserReselectEnabled} age={_chooserAgeTicks}");
    }

    private void AbortChooserReselect(string reason)
    {
        if (!_chooserReselectActive && _chooserReselectQueue.Count == 0)
            return;
        _chooserReselectQueue.Clear();
        var launched = _chooserReselectLaunched;
        _chooserReselectActive = false;
        _chooserReselectLaunched = 0;
        _chooserReselectPlanned = 0;
        _chooserReselectNextTick = 0;
        GD.Print($"LEVEL chooser RESELECT aborted reason={reason} launched={launched} " +
                 $"bank={_chooserSeedsInBank}/{RequiredChooserCount()}");
    }

    /// <summary>Advance the scene-local 100 Hz chooser clock (SeedChooserScreen::Update).</summary>
    private void UpdateChooserClock(double delta)
    {
        if (_runtime == null)
            return;
        EnsureChooserState();
        if (_chooserUiPhase == ChooserUiPhase.None)
            return;
        // R103: only a real confirmation/runtime departure may abort an Interactive panel.
        // Phase==Intro (UI-early) is NOT a departure: during a hitch the runtime may be at
        // 4240/Intro while UI is ready; do not false-SlidingOut/close/reopen the chooser.
        var runtimeConfirmedOrLeft = _runtime.ChooserConfirmed ||
            _runtime.Phase is LevelPhase.LawnLay or LevelPhase.ReadySetPlant or LevelPhase.Battle or LevelPhase.Won or LevelPhase.Lost;
        if (_chooserUiPhase == ChooserUiPhase.Interactive && runtimeConfirmedOrLeft)
        {
            AbortChooserReselect("runtime-left-chooser");
            _chooserUiPhase = ChooserUiPhase.SlidingOut;
            _chooserCloseStartTick = _chooserAgeTicks;
            _chooserPressedButton = ChooserButton.None;
        }
        SyncChooserAnchor();
        if (_paused || _resumePrompt || _inLevelAlmanacOpen || IsChooserStoreOpen)
            return;
        // R103: the chooser UI consumes the SAME logical 100Hz ticks as runtime/previews.
        // `delta` is intentionally unused here (SimClock.Advance already consumed it in
        // AdvanceRuntime earlier this _Process frame). No second fractional accumulator.
        var targetTick = _runtime.SimulationClockTick;
        var ticks = targetTick - _chooserUiClockTick;
        if (ticks <= 0)
            return;
        ticks = Math.Min(ticks, 500);
        for (var i = 0; i < ticks; i++)
            AdvanceChooserTick();
        _chooserUiClockTick += ticks;
    }

    private void AdvanceChooserTick()
    {
        _chooserAgeTicks++;
        // R102: the chooser UI accumulator owns ONLY chooser UI/timeline. Preview CutScene
        // clocks are driven by the single LevelRuntime SimClock (Advance→Step in Chooser),
        // so the handoff frame/real _Process never double-ticks preview from two accumulators.
        if (_chooserTooltipWarningFlashCounter > 0) _chooserTooltipWarningFlashCounter--;
        if (_chooserReselectActive && _chooserReselectQueue.Count > 0 &&
            _chooserAgeTicks >= _chooserReselectNextTick)
        {
            LaunchChooserReselectPick();
            _chooserReselectNextTick = _chooserAgeTicks + SeedChooserLayout.ReselectStaggerTicks;
        }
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
        FinishChooserReselectIfDone();
    }

    /// <summary>Selftest / probe helper: run the deterministic 100 Hz chooser clock without wall time.
    /// R102: when Interactive, this also advances the same preview-only CutScene helper once
    /// per manual chooser tick (production real-time uses the single LevelRuntime SimClock).</summary>
    private void AdvanceChooserForTest(int ticks)
    {
        EnsureChooserState();
        // r142: the chooser clock is frozen while the store overlay owns input.
        if (IsChooserStoreOpen)
            return;
        for (var i = 0; i < ticks; i++)
        {
            var interactive = _chooserUiPhase == ChooserUiPhase.Interactive;
            AdvanceChooserTick();
            if (interactive && _runtime?.Phase == LevelPhase.Chooser)
                _runtime.StepChooserPreviewActors();
        }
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
        return new Vector2(ChooserAnchorX(x) + SeedPacketWidth * 0.5f, y + SeedPacketHeight * 0.5f);
    }

    private Vector2 ChooserStartCenterForTest() => ChooserStartRect().GetCenter();

    private Vector2 ChooserMenuCenterForTest() => ChooserMenuRect().GetCenter();

    private Rect2 ChooserPanelRectForTest() =>
        new(ChooserShiftX, SeedChooserLayout.PanelTop, SeedChooserLayout.PanelWidth, SeedChooserLayout.PanelHeight);

    /// <summary>r108: x centre actually used by DrawChooserTitle (CN 231 / EN 229, shifted with the panel).</summary>
    private float ChooserTitleCenterX => ChooserAnchorX(_loc.IsChinese ? 231f : 229f);

    /// <summary>r108 probe: top Y actually used by the in-bank packet of <paramref name="slot"/>.
    /// Restored picks must ride the same bank OffsetY as the bank/silhouettes during slide-in.</summary>
    private float ChooserInBankPacketDrawYForTest(int slot)
    {
        foreach (var seed in _chooserSeeds)
        {
            if (seed.State == ChooserSeedState.InBank && seed.SeedIndexInBank == slot)
                return ChooserInBankPacketDrawY(seed, ChooserBankOffsetY());
        }
        return float.NaN;
    }

    private static float ChooserInBankPacketDrawY(ChooserSeed seed, float bankOffsetY) =>
        seed.Y + bankOffsetY;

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
    // Geometry helpers (content-space + CurrentOffsetY)
    // ---------------------------------------------------------------------
    /// <summary>r108: in 16:9 the whole seed-chooser widget — panel, grid, title, Start,
    /// Almanac, Imitater, flying packets, tooltips and bank — is anchored to the REAL left
    /// screen edge like the battle HUD (content x - O, where O is the centered root offset).
    /// r107 only did this for the bank, which left the panel centred. 4:3 O=0 keeps every
    /// original coordinate unchanged.</summary>
    private float ChooserShiftX => -WsOffsetX;
    private float ChooserAnchorX(float localX) => localX + ChooserShiftX;
    /// <summary>Integer variant for the ChooserSeed.X/Y curve fields (AnimateCurveInt uses ints).
    /// At 1280x720 / 1920x1080 the logical offset is exactly 133 so this is loss-free.</summary>
    private int ChooserAnchorXi(float localX) => Mathf.RoundToInt(ChooserAnchorX(localX));

    /// <summary>r108: the top-right Menu stone is the one right-anchored chooser widget: it
    /// uses the same +O anchor and rect as the battle HUD Menu stone (content 681+O, 117x46).</summary>
    private float ChooserMenuShiftX => WsOffsetX;

    /// <summary>r107/r108: if the window/setting switches 4:3&lt;-&gt;16:9 while a chooser is open,
    /// land any in-flight packet and re-place every seed at its anchored rest position
    /// (in-bank slot or chooser grid cell) under the new O, so no old-offset X survives.</summary>
    private void SyncChooserAnchor()
    {
        var shift = ChooserShiftX;
        if (Mathf.Abs(shift - _chooserAnchorShift) < 0.0001f)
            return;
        _chooserAnchorShift = shift;
        LandAllChooserFlights();
        AbortChooserReselect("anchor-sync");
        var required = RequiredChooserCount();
        foreach (var seed in _chooserSeeds)
        {
            var (localX, y) = seed.State == ChooserSeedState.InBank
                ? SeedChooserLayout.BankPosition(seed.SeedIndexInBank, required)
                : SeedChooserLayout.ChooserPosition(seed.SeedIndex, _chooserSevenRows);
            seed.X = seed.EndX = seed.StartX = ChooserAnchorXi(localX);
            seed.Y = seed.EndY = seed.StartY = y;
            seed.TimeStartMotion = 0;
            seed.TimeEndMotion = 0;
        }
    }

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

    private Rect2 ChooserRectToScene(ChooserRect rect, float offsetY) =>
        new(ChooserAnchorX(rect.X), rect.Y + offsetY, rect.Width, rect.Height);

    private Rect2 ChooserStartRect() => ChooserRectToScene(SeedChooserLayout.StartButton, ChooserPanelOffsetY());

    /// <summary>r86 SeedChooserScreen_Almanac button; r123 moved to the left of Let's Rock
    /// (layout (22,553,111x26)) riding the chooser panel slide exactly like Start/Menu widgets.</summary>
    private Rect2 ChooserAlmanacRect() => ChooserRectToScene(SeedChooserLayout.AlmanacButton, ChooserPanelOffsetY());

    /// <summary>CanShowAlmanac(finished || Level &gt;= 15) via AlmanacRules + live profile.</summary>
    private void RefreshChooserAlmanacUnlock() => _chooserAlmanacUnlocked = IsChooserAlmanacUnlockedNow();

    public bool IsChooserAlmanacUnlocked => _chooserAlmanacUnlocked;
    public Rect2 ChooserAlmanacRectForTest() => ChooserAlmanacRect();

    /// <summary>r123 “重选上次卡牌” button rect (331,553,111x26), same -O anchor + panel slide.</summary>
    private Rect2 ChooserReselectRect() => ChooserRectToScene(SeedChooserLayout.ReselectLastButton, ChooserPanelOffsetY());
    public Rect2 ChooserReselectRectForTest() => ChooserReselectRect();
    public bool ChooserReselectEnabledForTest() => ChooserReselectEnabled;
    public bool ChooserReselectActiveForTest() => _chooserReselectActive;
    public IReadOnlyList<string> ChooserLastSavedPicksForTest() => _chooserLastPicks;

    private Rect2 ChooserMenuRect()
    {
        var rect = SeedChooserLayout.MenuButton;
        return new Rect2(ChooserMenuShiftX + rect.X, ChooserMenuOffsetY(), rect.Width, rect.Height);
    }

    /// <summary>Widget-local packet rect for a seed type index (0..47 grid, 48 Imitater button).</summary>
    private Rect2 ChooserSeedSlotRect(int seedIndex, bool sevenRows)
    {
        var (x, y) = SeedChooserLayout.ChooserPosition(seedIndex, sevenRows);
        return new Rect2(ChooserAnchorX(x), y, SeedPacketWidth, SeedPacketHeight);
    }

    private ChooserSeed? ChooserFindSeed(int seedIndex)
    {
        foreach (var seed in _chooserSeeds)
        {
            if (seed.SeedIndex == seedIndex) return seed;
        }
        return null;
    }

    /// <summary>v1.1.0 M33 / 1051 SeedChooserScreen::SeedNotAllowedToPick 319-323: in Last Stand
    /// only, SUNFLOWER / SUN_SHROOM / TWIN_SUNFLOWER / SEA_SHROOM / PUFF_SHROOM stay in the
    /// chooser as grayed unselectable packets (not removed from the grid).</summary>
    private bool ChooserSeedNotAllowedNow(string seedId)
    {
        if (_runtime is null || !_runtime.IsLastStandMode) return false;
        var banned = _runtime.Definition.LastStand?.BannedSeeds;
        if (banned == null) return false;
        foreach (var id in banned)
        {
            if (string.Equals(id, seedId, StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }

    private ChooserSeed? ChooserSeedHitTest(Vector2 position)
    {
        // Content-space coords (seed.X includes the r108 -O chooser anchor); during
        // Interactive the widget is at y=0, so scene == local.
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
    private bool ChooserPickSeed(ChooserSeed seed)
    {
        if (seed.State != ChooserSeedState.InChooser)
            return false;
        if (seed.NotAllowed)
            return false;
        // R149: the Imitater can only be banked after its dialog picked a target seed.
        if (seed.SeedIndex == SeedChooserLayout.ImitaterSeedIndex && string.IsNullOrEmpty(seed.ImitaterTargetId))
            return false;
        var required = RequiredChooserCount();
        if (_chooserSeedsInBank >= required)
            return false;
        var slot = _chooserSeedsInBank;
        var (bankSlotX, endY) = SeedChooserLayout.BankPosition(slot, required);
        // r107: bank slots are pinned to the screen's left edge in 16:9 (same x as battle HUD).
        var endX = ChooserAnchorXi(bankSlotX);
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
        return true;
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
            var (nextSlotX, nextY) = SeedChooserLayout.BankPosition(other.SeedIndexInBank - 1, required);
            other.EndX = ChooserAnchorXi(nextSlotX);
            var nextX = other.EndX;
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
        var (homeLocalX, homeY) = SeedChooserLayout.ChooserPosition(seed.SeedIndex, _chooserSevenRows);
        var homeX = ChooserAnchorXi(homeLocalX);
        seed.EndX = homeX;
        seed.EndY = homeY;
        seed.TimeStartMotion = _chooserAgeTicks;
        seed.TimeEndMotion = _chooserAgeTicks + SeedChooserLayout.FlightTicks;
        seed.State = ChooserSeedState.FlyingToChooser;
        seed.SeedIndexInBank = 0;
        _chooserSeedsInBank = Math.Max(0, _chooserSeedsInBank - 1);
        _chooserSeedsInFlight++;
        _chooserSelection.Remove(seed.SeedId);
        // SeedChooserScreen::MouseUp bank cancel: clear mImitaterType and restore button.
        if (seed.SeedIndex == SeedChooserLayout.ImitaterSeedIndex) seed.ImitaterTargetId = string.Empty;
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
        // R104 defence-in-depth: chooser input requires both UI Interactive and runtime PhaseChooser.
        if (_chooserUiPhase != ChooserUiPhase.Interactive || _runtime?.Phase != LevelPhase.Chooser)
            return false;
        // r123: while the reselect convoy is in flight every chooser input is swallowed:
        // no early landing, no button re-entry and no seed toggling.
        if (IsChooserStoreOpen || _chooserReselectActive)
            return true;
        // W5 M2: the source repick warning is a modal LawnMessageBox: only its two buttons act.
        if (!string.IsNullOrEmpty(_chooserWarningKey))
        {
            HandleChooserWarningDialogPress(position);
            return true;
        }
        // R149 P49: the ImitaterDialog is a modal child: its target grid consumes all presses first.
        if (_chooserImitaterDialogOpen)
        {
            HandleChooserImitaterDialogPress(position);
            return true;
        }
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
        if (_chooserAlmanacUnlocked && ChooserAlmanacRect().HasPoint(position))
        {
            // GameButton: MouseDown plays SOUND_TAP, ButtonDepress fires on MouseUp.
            _chooserPressedButton = ChooserButton.Almanac;
            _audio.PlaySfx("tap.ogg", -8f);
            return true;
        }
        // r142 SeedChooserScreen_Store: original Button2 at (680,572), locked profiles have
        // mBtnNoDraw+mDisabled and never reach here.
        if (HandleChooserStorePointerDown(position))
            return true;
        // r123 “重选上次卡牌” GameButton: press on MouseDown, ButtonDepress on MouseUp.
        // A disabled (no history / nothing legal / busy) button still owns its rect so the
        // click cannot fall through to a preview zombie (Hybrid 2.0.88 fixed that bug).
        if (ChooserReselectRect().HasPoint(position))
        {
            if (ChooserReselectEnabled)
            {
                _chooserPressedButton = ChooserButton.Reselect;
                _audio.PlaySfx("tap.ogg", -8f);
            }
            return true;
        }
        // R149 P49 SeedChooserScreen.cpp 1011-1020: Imitater button (464,515,50x70) opens the
        // modal dialog only while the bank is not full and Imitater is still in the chooser.
        // When the packet has flown to the bank the button is disabled; a bank packet itself is
        // cancelled by the normal seed hit test below (clearing its target).
        if (_chooserHasImitater && ChooserImitaterRect().HasPoint(position))
        {
            var imitaterButtonSeed = ChooserFindSeed(SeedChooserLayout.ImitaterSeedIndex);
            if (imitaterButtonSeed is not null && imitaterButtonSeed.State == ChooserSeedState.InChooser &&
                _chooserSeedsInBank != required)
            {
                _chooserImitaterDialogOpen = true;
                _chooserImitaterDialogOffset = Vector2.Zero;
                _chooserImitaterDialogDragging = false;
                _chooserImitaterDialogGrab = Vector2.Zero;
                _chooserImitaterDialogHover = string.Empty;
                _audio.PlaySfx("tap.ogg", -8f);
                GD.Print($"LEVEL chooser IMITATER_DIALOG open bank={_chooserSeedsInBank}/{required}");
                SyncChooserImitaterDialogHover();
            }
            return true;
        }
        // r92 SeedChooserScreen::MouseDown 1024-1033: after the chooser widgets, a click on a
        // street-preview zombie opens the Almanac at that zombie (tap on MouseDown, not a
        // chooser button press). Source guards: inside neither the seed bank nor the Imitater /
        // Almanac button, CanShowAlmanac(), and the type has an Almanac window (the source's
        // explicit REDEYE_GARGANTUAR exclusion is the catalog lookup here: 26 windows, 0..25).
        if (_chooserAlmanacUnlocked && !ChooserSeedBankRect().HasPoint(position) &&
            !(_chooserHasImitater && ChooserImitaterRect().HasPoint(position)))
        {
            var preview = ChooserPreviewZombieAt(position);
            if (preview != null && ChooserZombieHasAlmanacEntry(preview))
            {
                var zombieType = preview.State.Definition.LegacyIndex;
                _audio.PlaySfx("tap.ogg", -8f);
                GD.Print($"LEVEL chooser ALMANAC preview click type={zombieType} " +
                         $"id={preview.State.Definition.LegacyId} pos=({position.X:F1},{position.Y:F1})");
                if (!OpenInLevelAlmanac("chooser-preview:" + zombieType, null, zombieType))
                    GD.PushWarning("LEVEL chooser preview almanac could not open; chooser stays interactive");
                return true;
            }
        }
        var hit = ChooserSeedHitTest(position);
        if (hit == null)
            return false;
        if (hit.State == ChooserSeedState.InBank)
        {
            if (hit.CrazyDavePicked)
            {
                // SeedChooserScreen::MouseUp 1059-1063: Dave's choices are locked in the bank.
                _audio.PlaySfx("buzzer.ogg", -8f);
                _chooserTooltipWarningFlashCounter = 70; // ToolTipWidget::FlashWarning()
                GD.Print($"LEVEL chooser DAVE_LOCKED seed={hit.SeedId} slot={hit.SeedIndexInBank} warning=CRAZY_DAVE_WANTS flash=70");
                return true;
            }
            ChooserCancelSeed(hit);
        }
        else if (hit.State == ChooserSeedState.InChooser)
        {
            // SeedChooserScreen::MouseDown 1050: SeedNotAllowedToPick never lifts the packet
            // (and the hand cursor is suppressed for it at 504). No sound, no state change.
            if (!hit.NotAllowed)
                ChooserPickSeed(hit);
        }
        return true;
    }

    /// <summary>Left mouse button up: Start / Menu trigger here (source MouseUp/ButtonDepress).</summary>
    private bool HandleChooserPointerUp(Vector2 position)
    {
        // r123: swallow releases during the reselect convoy too (no re-entry).
        if (IsChooserStoreOpen || _chooserReselectActive)
            return true;
        // v1.1.0 I02: the modal ImitaterDialog owns every release; a drag started on a
        // non-target press (Dialog::MouseDrag) ends here.
        if (_chooserImitaterDialogOpen)
        {
            _chooserImitaterDialogDragging = false;
            SyncChooserImitaterDialogHover();
            return true;
        }
        // R97 W5M2R4-AUDIO-01 LawnDialog BUTTONS_YES_NO: MouseDown plays gravebutton once and
        // records the pressed button; MouseUp only fires ButtonDepress when still over the same
        // button (moving off cancels, no accept/repick). Keyboard paths are silent (below).
        if (!string.IsNullOrEmpty(_chooserWarningKey) || _chooserPressedButton is ChooserButton.WarningYes or ChooserButton.WarningNo)
        {
            var warningPressed = _chooserPressedButton;
            _chooserPressedButton = ChooserButton.None;
            if (_chooserUiPhase == ChooserUiPhase.Interactive)
            {
                if (warningPressed == ChooserButton.WarningYes && ChooserWarningYesRect().HasPoint(position)) AcceptChooserWarning();
                else if (warningPressed == ChooserButton.WarningNo && ChooserWarningNoRect().HasPoint(position)) RepickChooserWarning();
            }
            return true;
        }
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
                TryStartChooserCheckingWarnings();
            return true;
        }
        if (pressed == ChooserButton.Almanac)
        {
            if (ChooserAlmanacRect().HasPoint(position))
                OpenChooserAlmanac();
            return true;
        }
        if (pressed == ChooserButton.Store)
        {
            if (ChooserStoreRect().HasPoint(position))
                OpenChooserStore();
            return true;
        }
        if (pressed == ChooserButton.Reselect)
        {
            if (ChooserReselectRect().HasPoint(position))
                BeginChooserReselect();
            return true;
        }
        return true;
    }

    /// <summary>Esc / the Menu stone button: Board::DoNewOptions(false), the in-game Options page.</summary>
    private void OpenChooserMenu()
    {
        if (_runtime == null || _runtime.Phase != LevelPhase.Chooser || !IsChooserInteractive || _paused ||
            _chooserReselectActive || IsChooserStoreOpen || _inLevelAlmanacOpen)
            return;
        GD.Print($"LEVEL chooser MENU open age={_chooserAgeTicks} bank={_chooserSeedsInBank}");
        SetPaused(true, dialog: false);
    }

    private bool OpenChooserMenuFromKey()
    {
        if (_runtime == null || _runtime.Phase != LevelPhase.Chooser || !IsChooserInteractive || _paused ||
            _chooserReselectActive || IsChooserStoreOpen || _inLevelAlmanacOpen)
            return false;
        OpenChooserMenu();
        return true;
    }

    /// <summary>SeedChooserScreen_Almanac ButtonDepress: DoAlmanacDialog()-&gt;WaitForResult(true)
    /// on top of the chooser, then resume the chooser and its music. Board/scene clock is
    /// frozen by the shared in-level Almanac host; Esc belongs to the overlay until closed.</summary>
    private void OpenChooserAlmanac()
    {
        if (_runtime == null || _runtime.Phase != LevelPhase.Chooser || !IsChooserInteractive ||
            _paused || _inLevelAlmanacOpen || IsChooserStoreOpen || !_chooserAlmanacUnlocked || _chooserReselectActive)
            return;
        GD.Print($"LEVEL chooser ALMANAC open age={_chooserAgeTicks} bank={_chooserSeedsInBank} " +
                 $"level={_chooserSeeds.Count} pool={ChooserPool().Count}");
        _chooserPressedButton = ChooserButton.None;
        if (!OpenInLevelAlmanac("chooser", null))
            GD.PushWarning("LEVEL chooser almanac could not open; chooser stays interactive");
    }

    // R121: native LawnDialog::CalcSize/Resize geometry, centered on the 800x600 reference.
    // These are refreshed in ShowChooserStartWarning/LayoutChooserWarningDialog; hit testing,
    // keyboard accept/repick and the real-window probes all read the same native rects.
    private Rect2 ChooserWarningDialogRect() => _chooserWarningDialogRect;
    private Rect2 ChooserWarningYesRect() => _chooserWarningYesRect;
    private Rect2 ChooserWarningNoRect() => _chooserWarningNoRect;

    /// <summary>W5 M2/R94 SeedChooserScreen::OnStartButton: full source order, localized from
    /// the real LawnStrings table; show one queued warning (R95).</summary>
    private void ShowChooserStartWarning(SeedChooserStartDecision decision)
    {
        _chooserWarningKey = decision.MessageKey;
        _chooserWarningMessageText = _loc.Text(decision.MessageKey, string.Empty);
        if (decision.Warning == SeedChooserStartWarning.Upgrade)
        {
            _chooserWarningMessageText = _chooserWarningMessageText
                .Replace("{UPGRADE_TO}", CardDisplayName(decision.UpgradeTo), StringComparison.Ordinal)
                .Replace("{UPGRADE_FROM}", CardDisplayName(decision.UpgradeFrom), StringComparison.Ordinal);
        }
        _chooserPressedButton = ChooserButton.None;
        _chooserTooltipWarningFlashCounter = 0;
        LayoutChooserWarningDialog();
        GD.Print($"LEVEL chooser WARNING_SHOW index={_chooserWarningIndex + 1}/{_chooserWarningQueue.Count} key={_chooserWarningKey} warning={decision.Warning} upgradeTo={decision.UpgradeTo} upgradeFrom={decision.UpgradeFrom} text=\"{_chooserWarningMessageText}\" selected=[{string.Join(",", _chooserSelection)}] bank={_chooserSeedsInBank}/{RequiredChooserCount()}");
    }

    private void ClearChooserWarningState()
    {
        _chooserWarningKey = string.Empty; _chooserWarningMessageText = string.Empty;
        _chooserWarningDialogRect = default; _chooserWarningYesRect = default; _chooserWarningNoRect = default;
        _chooserWarningLines.Clear(); _chooserLastWarningLineCount = 0; _chooserLastWarningMaxLineWidth = 0f;
        _chooserWarningQueue.Clear(); _chooserWarningIndex = 0; _chooserTooltipWarningFlashCounter = 0;
    }

    private void TryStartChooserCheckingWarnings()
    {
        if (_runtime == null) return;
        var zombiesById = _data.Zombies.ToDictionary(z => z.TypeIndex, z => z.Id);
        var actualWaveZombies = new List<string>();
        foreach (var wave in _runtime.WaveZombiePlan)
            foreach (var typeIndex in wave)
                if (zombiesById.TryGetValue(typeIndex, out var zombieId)) actualWaveZombies.Add(zombieId);
        var decisions = SeedChooserAdvisor.EvaluateStartButtonWarnings(_runtime.Definition, _chooserSelection,
            _runtime.ChooserIsFirstTimeAdventure, actualWaveZombies,
            plantedSeedIds: _runtime.LivingPlantSeedIdsForWarnings(),
            survivalRepick: _runtime.IsSurvivalMode && _runtime.SurvivalRepickPending,
            availableSeedIds: _runtime.ChooserPoolSeedIds);
        _chooserWarningQueue.Clear(); _chooserWarningIndex = 0;
        if (decisions.Count > 0)
        {
            _chooserWarningQueue.AddRange(decisions);
            // R98 W5M2R5-AUDIO-01: source OnStartButton→DisplayRepickWarningDialog→LawnMessageBox
            // plays NO sample on warning appearance. Do not play buzzer/tap here. SOUND_BUZZER is
            // only the Dave-locked bank-card click (SeedChooserScreen.cpp:1061) below; modal
            // pointer-down supplies gravebutton.ogg and keyboard ButtonDepress is silent.
            GD.Print($"LEVEL chooser START WARNING QUEUE count={decisions.Count} keys=[{string.Join(",", decisions.Select(d => d.MessageKey))}] availablePool={_runtime.ChooserPoolSeedIds.Count} selected=[{string.Join(",", _chooserSelection)}] bank={_chooserSeedsInBank}/{RequiredChooserCount()}");
            ShowChooserStartWarning(decisions[0]);
            QueueRedraw(); _hudLayer.QueueRedraw(); _overlayLayer.QueueRedraw();
            return;
        }
        ClearChooserWarningState();
        GD.Print($"LEVEL chooser START OK warning=None selected=[{string.Join(",", _chooserSelection)}]");
        ConfirmChooser(_chooserSelection.ToList());
    }

    /// <summary>R95/R96: the YES action shared by mouse click and LawnDialog::KeyDown</summary>
    private void AcceptChooserWarning()
    {
        if (_chooserWarningKey.Length == 0) return;
        var key = _chooserWarningKey;
        // R97 AUDIO-01: shared accept action is silent; pointer-down supplies gravebutton, keyboard stays silent.
        // R95 source OnStartButton: YES returns true from DisplayRepickWarningDialog and
        // CONTINUES to the next check. Only after the entire ordered queue is exhausted
        // (all checks returned true) does CloseSeedChooser/ConfirmChooser run.
        _chooserWarningIndex++;
        if (_chooserWarningIndex < _chooserWarningQueue.Count)
        {
            GD.Print($"LEVEL chooser WARNING_ACCEPT key={key} -> NEXT {_chooserWarningIndex + 1}/{_chooserWarningQueue.Count} (chooser stays interactive/unconfirmed)");
            ShowChooserStartWarning(_chooserWarningQueue[_chooserWarningIndex]);
        }
        else
        {
            ClearChooserWarningState();
            GD.Print($"LEVEL chooser WARNING_ACCEPT_FINAL key={key} all warnings exhausted selected=[{string.Join(",", _chooserSelection)}]");
            ConfirmChooser(_chooserSelection.ToList());
        }
        QueueRedraw(); _hudLayer.QueueRedraw(); _overlayLayer.QueueRedraw();
    }

    /// <summary>R95/R96: the NO/Repick action shared by mouse click and LawnDialog::KeyDown.</summary>
    private void RepickChooserWarning()
    {
        if (_chooserWarningKey.Length == 0) return;
        var key = _chooserWarningKey;
        ClearChooserWarningState();
        // R97 AUDIO-01: silent shared repick (pointer-down already played gravebutton; keyboard silent).
        GD.Print($"LEVEL chooser WARNING_REPICK key={key} selected=[{string.Join(",", _chooserSelection)}]");
        QueueRedraw(); _hudLayer.QueueRedraw(); _overlayLayer.QueueRedraw();
    }

    /// <summary>R97 AUDIO-01 LawnDialog::ButtonPress (MouseDown): if the pointer is over YES or
    /// NO, play gravebutton.ogg exactly once and remember which button is pressed. Acceptance
    /// or Re-pick happens only on MouseUp while still over that same button.</summary>
    private void HandleChooserWarningDialogPress(Vector2 position)
    {
        if (_chooserWarningKey.Length == 0) return;
        if (ChooserWarningYesRect().HasPoint(position))
        {
            _chooserPressedButton = ChooserButton.WarningYes;
            _audio.PlaySfx("gravebutton.ogg", -6f);
        }
        else if (ChooserWarningNoRect().HasPoint(position))
        {
            _chooserPressedButton = ChooserButton.WarningNo;
            _audio.PlaySfx("gravebutton.ogg", -6f);
        }
    }

    /// <summary>R96 W5M2R3-MECH-01 LawnDialog::KeyDown (210-234) for BUTTONS_YES_NO:
    /// Space/Return/KP_Enter/Y → YES (accept current warning, continue next); Escape/N → NO
    /// (Re-pick, return to chooser without opening the pause menu). Returns true when consumed.</summary>
    public bool HandleChooserWarningKey(Key code)
    {
        if (_chooserWarningKey.Length == 0) return false;
        if (code is Key.Y or Key.Space or Key.Enter or Key.KpEnter) { AcceptChooserWarning(); return true; }
        if (code is Key.Escape or Key.N) { RepickChooserWarning(); return true; }
        return false;
    }

    /// <summary>v1.1.8 v118-fonts: 1051 LawnDialog fonts. EN DwarvenTodcraft24 header /
    /// DwarvenTodcraft15 body; CN cn24b header (drawn at 24/26, 10px left of centre) / cn13
    /// body with the 1051 24px line spacing — same B31/v1.1.7 rule as the pause/quit dialogs
    /// and the v1.1.7/v1.1.8 menu dialogs (the old cn36/cn15 black-outline path was wrong).</summary>
    private (MenuFont? Title, MenuFont? Body) ChooserWarningFonts()
    {
        if (_loc.IsChinese)
            return (_assets.Font("cn24b") ?? _loc.HintFont ?? _fontSmall, _assets.Font("cn13") ?? _fontSmall);
        return (_assets.Font("DwarvenTodcraft24") ?? _fontSmall, _assets.Font("DwarvenTodcraft15") ?? _fontSmall);
    }

    /// <summary>R121: source LawnDialog::CalcSize(0,0) auto-size + NewDialog centering +
    /// LawnDialog::Resize button geometry. Insets (36,35,46,36); DIALOG_HEADER_OFFSET 45;
    /// header height +10; wrapped body +30; Dialog ctor null button component =>
    /// mButtonHeight24; image min width 107+120+93=320, min height 97+112+45=254; width rounds
    /// to 93px top-middle tiles, height to 54px center tiles; centered at (800-w)/2,(600-h)/2.
    /// Buttons are the original 46px-high stone buttons (36+46+35 tiles), YES left / NO right
    /// with the source two-button width/gap arithmetic.</summary>
    private void LayoutChooserWarningDialog()
    {
        _chooserWarningLines.Clear(); _chooserLastWarningLineCount = 0; _chooserLastWarningMaxLineWidth = 0f;
        _chooserWarningDialogRect = default; _chooserWarningYesRect = default; _chooserWarningNoRect = default;
        if (string.IsNullOrEmpty(_chooserWarningKey)) return;
        var (titleFont, bodyFont) = ChooserWarningFonts();
        var title = _loc.Text("DIALOG_WARNING", _loc.IsChinese ? "警告" : "Warning") ?? string.Empty;
        const int insetLeft = 36, insetTop = 35, insetRight = 46, insetBottom = 36, headerOffset = 45;
        const int tileWidth = 93, centerRowHeight = 54, minImageWidth = 107 + 120 + 93, minImageHeight = 97 + 112 + 45;
        var width = insetLeft + insetRight;
        if (title.Length > 0 && titleFont is not null)
            width += (int)MathF.Ceiling(titleFont.Measure(title, _loc.IsChinese ? CnDialogTitleScale : 1f));
        if (width <= minImageWidth) width = minImageWidth;
        else
        {
            var extra = (width - minImageWidth) % tileWidth;
            if (extra > 0) width += tileWidth - extra;
        }
        var height = insetTop + insetBottom + headerOffset;
        var headerLineHeight = _loc.IsChinese && titleFont is not null ? Math.Max(titleFont.LineHeight, 36f) : titleFont?.LineHeight ?? 0f;
        if (title.Length > 0 && titleFont is not null)
            height += (int)MathF.Ceiling(headerLineHeight) + 10;
        if (!string.IsNullOrEmpty(_chooserWarningMessageText) && bodyFont is not null)
        {
            width += tileWidth; // source: body adds one top-middle tile to the width
            var bodyWidth = width - insetLeft - insetRight - 4;
            _chooserWarningLines.AddRange(WrapChooserDialogText(bodyFont, _chooserWarningMessageText, bodyWidth));
            // R122 source Graphics::GetWordWrappedHeight = (n-1)*lineSpacing + mHeight - ascentPadding.
            // DwarvenTodcraft15 has height24, ascent18, ascentPadding0 => block = n*24 (two lines 48,
            // three 72), NOT (n-1)*LH + descent=30/54. ProfileDialogOverlay uses the same n*LH form.
            var wrappedHeight = _chooserWarningLines.Count *
                (_loc.IsChinese ? CnDialogBodyLineHeight : bodyFont.LineHeight);
            _chooserLastWarningBodyBlockHeight = wrappedHeight;
            height += (int)MathF.Ceiling(wrappedHeight) + 30;
        }
        height += 24; // Dialog mButtonHeight (null component image); stone button images still draw 46 high
        if (height < minImageHeight) height = minImageHeight;
        else
        {
            var extra = (height - minImageHeight) % centerRowHeight;
            if (extra > 0) height += centerRowHeight - extra;
        }
        var x = (800 - width) / 2; var y = (600 - height) / 2;
        _chooserWarningDialogRect = new Rect2(x, y, width, height);
        // LawnDialog::Resize: button area x=insetLeft-5, y=h-insetBottom-buttonHeight+2,
        // width=w-insetRight-insetLeft+8; two buttons share leftover width with gap10,
        // rounded up to whole 46px middle tiles.
        var areaX = insetLeft - 5; var areaY = height - insetBottom - 46 + 2; var areaWidth = width - insetRight - insetLeft + 8;
        const int buttonMinWidth = 36 + 35, buttonMidWidth = 46, gap = 10;
        var buttonExtra = (areaWidth - gap) / 2 - buttonMidWidth - buttonMinWidth + 1;
        if (buttonExtra <= 0) buttonExtra = 0;
        else { var rem = buttonExtra % buttonMidWidth; if (rem != 0) buttonExtra += buttonMidWidth - rem; }
        var buttonWidth = buttonMinWidth + buttonExtra;
        _chooserWarningYesRect = new Rect2(x + areaX, y + areaY, buttonWidth, 46);
        _chooserWarningNoRect = new Rect2(x + areaWidth - buttonWidth + areaX, y + areaY, buttonWidth, 46);
        _chooserLastWarningLineCount = _chooserWarningLines.Count;
        _chooserLastWarningMaxLineWidth = _chooserWarningLines.Count == 0 ? 0f : _chooserWarningLines.Max(line => bodyFont!.Measure(line, 1f));
        // Source WriteWordWrapped body rect: x = insetLeft+2 (38), width = w-insetLeft-insetRight-4
        // (w-86); its centre is 38+(w-86)/2 = dialogCentre-5. Header stays centered on the dialog.
        _chooserLastWarningBodyCenterX = x + insetLeft + 2f + (width - insetLeft - insetRight - 4f) * 0.5f;
        _chooserWarningTitleFontName = titleFont?.Name ?? string.Empty;
        _chooserWarningBodyFontName = bodyFont?.Name ?? string.Empty;
        _chooserWarningButtonFontName = _loc.IsChinese ? "cn19 black-inset/green" : "DwarvenTodcraft18GreenInset/BrightGreenInset";
        _chooserWarningFrameArt = "dialog_topleft/dialog_topmiddle/dialog_topright/dialog_centerleft/dialog_centermiddle/dialog_centerright/dialog_bottomleft/dialog_bottommiddle/dialog_bottomright/dialog_header";
        GD.Print($"LEVEL chooser WARNING_LAYOUT rect=({x},{y},{width}x{height}) yes=({_chooserWarningYesRect.Position.X},{_chooserWarningYesRect.Position.Y},{buttonWidth}x46) no=({_chooserWarningNoRect.Position.X},{_chooserWarningNoRect.Position.Y},{buttonWidth}x46) lines={_chooserWarningLines.Count} maxLineWidth={_chooserLastWarningMaxLineWidth:F2} fonts title={_chooserWarningTitleFontName} body={_chooserWarningBodyFontName} button={_chooserWarningButtonFontName} frame={_chooserWarningFrameArt}");
    }

    /// <summary>R121: authentic original LawnDialog.Draw — 13 dialog_* tiles + dialog_header
    /// plaque via existing DrawNativeDialogFrame, gold 224/187/98 header/body, source black
    /// outline on CN, and original DrawStoneButton YES (left) / Re-pick (right) with the
    /// chooser's WarningYes/WarningNo pressed state. No hand-drawn dim/brown box remains.</summary>
    private void DrawChooserWarningDialog(CanvasItem canvas)
    {
        if (string.IsNullOrEmpty(_chooserWarningKey)) return;
        var dialog = ChooserWarningDialogRect();
        if (dialog.Size.X <= 0f || dialog.Size.Y <= 0f) return;
        DrawNativeDialogFrame(canvas, dialog);
        var (titleFont, bodyFont) = ChooserWarningFonts();
        var ink = new Color(224f / 255f, 187f / 255f, 98f / 255f, 1f);
        var title = _loc.Text("DIALOG_WARNING", _loc.IsChinese ? "警告" : "Warning") ?? string.Empty;
        var centerX = dialog.Position.X + dialog.Size.X * 0.5f;
        var titleBaseline = dialog.Position.Y + 107f; // 35 inset + 45 header offset + Dwarven24 ascent
        if (titleFont is not null && title.Length > 0)
            DrawLawnDialogTitle(canvas, titleFont, title, centerX, titleBaseline, ink);
        if (bodyFont is not null && _chooserWarningLines.Count > 0)
        {
            var headerLineHeight = _loc.IsChinese ? Math.Max(titleFont?.LineHeight ?? 0f, 36f) : titleFont?.LineHeight ?? 0f;
            var fontY = 35f + 45f;
            if (title.Length > 0 && titleFont is not null) fontY = 80f + (int)MathF.Ceiling(headerLineHeight) + 10f;
            var spacing = _loc.IsChinese ? CnDialogBodyLineHeight : bodyFont.LineHeight;
            // R122: source block height = n*lineSpacing (height-ascentPadding; EN15 24/tick→2行48/3行72),
            // and body rect centre is dialog centre−5 (aLinesAreaWidth=w-86 starting at insetLeft+2).
            var linesHeight = _chooserWarningLines.Count * spacing;
            var linesAreaHeight = dialog.Size.Y - 36f - 24f - fontY - 55f;
            var areaY = fontY + (linesAreaHeight - linesHeight) * 0.5f;
            var bodyCenterX = centerX - 5f;
            for (var i = 0; i < _chooserWarningLines.Count; i++)
            {
                var baseline = dialog.Position.Y + areaY + bodyFont.Base + i * spacing;
                DrawFontBaselineCentered(canvas, bodyFont, _chooserWarningLines[i], bodyCenterX, baseline, 1f, ink);
            }
        }
        var yesRect = ChooserWarningYesRect(); var noRect = ChooserWarningNoRect();
        var yesHover = yesRect.HasPoint(_chooserPointer); var noHover = noRect.HasPoint(_chooserPointer);
        var yesLabel = (_loc.Text("DIALOG_BUTTON_YES", string.Empty) ?? string.Empty).Trim();
        var noLabel = (_loc.Text("REPICK_BUTTON", string.Empty) ?? string.Empty).Trim();
        DrawStoneButton(canvas, yesRect, yesLabel, yesHover && _chooserPressedButton == ChooserButton.WarningYes, yesHover);
        DrawStoneButton(canvas, noRect, noLabel, noHover && _chooserPressedButton == ChooserButton.WarningNo, noHover);
    }

    /// <summary>LawnMessageBox body wrap: fit every localized sentence inside the modal. The
    /// chooser tooltip's source break rule only breaks after the width is already exceeded at
    /// a space/CJK char, so it can leave a long no-break word (and the official EN SUN warning)
    /// overflowing the dialog. Wrap by words, then character-split overlong CJK paragraphs.</summary>
    private static List<string> WrapChooserDialogText(MenuFont font, string text, float maxWidth)
    {
        var lines = new List<string>();
        foreach (var paragraph in text.Split('\n'))
        {
            var line = string.Empty;
            foreach (var word in paragraph.Split(' '))
            {
                var candidate = line.Length == 0 ? word : line + " " + word;
                if (line.Length > 0 && font.Measure(candidate, 1f) > maxWidth)
                {
                    lines.Add(line); line = word;
                }
                else line = candidate;
                while (line.Length > 1 && font.Measure(line, 1f) > maxWidth)
                {
                    var take = line.Length - 1;
                    while (take > 1 && font.Measure(line[..take], 1f) > maxWidth) take--;
                    lines.Add(line[..take]); line = line[take..];
                }
            }
            if (line.Length > 0) lines.Add(line);
        }
        return lines;
    }


    private void ConfirmChooser(IReadOnlyList<string> selection)
    {
        if (_runtime == null || _runtime.Phase != LevelPhase.Chooser)
            return;
        EnsureChooserState();
        var interactive = _chooserUiPhase == ChooserUiPhase.Interactive;
        _runtime.ConfirmChooser(selection, ChooserImitaterTargetId);
        if (interactive)
            PersistChooserLastPicks(selection);
        _chooserPressedButton = ChooserButton.None;
        if (interactive)
        {
            _chooserUiPhase = ChooserUiPhase.SlidingOut;
            // CutScene: EndSeedChooser resumes at ~4260; the panel itself slides off at
            // 4500..4750 (TimeSeedChoserSlideOffStart/End), the bank shifts 4750..6000.
            // The runtime is already at the 4250 freeze; hold the panel fully on for the
            // 4500-4250 = 250 ms = 25 tick delay, then play its 25-tick slide-off.
            var delayTicks = _runtime.ChooserEntryTick > 0
                ? Math.Max(0, (SeedChooserLayout.ChooserSlideOffCutsceneStartTick + _runtime.DaveShiftTicks - _runtime.TimelineTick) / 10)
                : 0;
            _chooserCloseStartTick = _chooserAgeTicks + delayTicks;
            GD.Print($"LEVEL chooser confirmed [{string.Join(",", selection)}] -> phase={_runtime.Phase} " +
                     $"close={_chooserCloseStartTick}..{_chooserCloseStartTick + SeedChooserLayout.SlideTicks} timeline={_runtime.TimelineTick}");
        }
        else
        {
            // --start-phase=ready and other startup seeks confirm before the panel is interactive;
            // there is no panel to slide out yet.
            _chooserUiPhase = ChooserUiPhase.None;
            GD.Print($"LEVEL chooser confirmed [{string.Join(",", selection)}] -> phase={_runtime.Phase}");
        }
    }

    /// <summary>r123: persist the exact bank order accepted by Let's Rock (interactive UI path
    /// only) into the active profile before the panel slides out. Auto-carried seeds (no
    /// chooser), snapshot replay and debug start-phase seeks never call this. Only ids that
    /// are in the live chooser are stored; an empty selection never erases the old history.
    /// A persistence failure is logged and never blocks the game.</summary>
    private void PersistChooserLastPicks(IReadOnlyList<string> selection)
    {
        if (selection.Count == 0)
            return;
        try
        {
            var live = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var seed in _chooserSeeds)
                live.Add(seed.SeedId);
            var accepted = new List<string>();
            foreach (var id in selection)
            {
                if (!string.IsNullOrWhiteSpace(id) && live.Contains(id.Trim()))
                    accepted.Add(id.Trim());
            }
            if (accepted.Count == 0)
                return;
            var profile = UserProfileStore.LoadOrCreate();
            var savedTarget = accepted.Contains("IMITATER", StringComparer.OrdinalIgnoreCase) ? ChooserImitaterTargetId : string.Empty;
            var stored = UserProfileStore.SaveLastSeedChoice(profile, accepted, savedTarget);
            _chooserLastPicks = new List<string>(stored);
            _chooserLastPicksImitaterTarget = savedTarget;
            GD.Print($"LEVEL chooser last-picks saved [{string.Join(",", stored)}] imitaterTarget={savedTarget}");
        }
        catch (Exception exception)
        {
            GD.PushWarning($"LEVEL chooser last-pick save failed: {exception.Message}");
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

        // CutScene: during Intro/Chooser the HUD is suppressed, so the overlay owns the bank.
        // Once Let's Rock resumes the cutscene (Phase=LawnLay/Ready), DrawHud owns the bank
        // (runtime SeedBankOffsetX 0->10, cutsceneDarken 255->128); the overlay draws only
        // the sliding panel/grid/flying cards on top, so the two layers never double-draw.
        var chooserOwnsBank = _runtime.Phase is LevelPhase.Chooser or LevelPhase.Intro;
        if (chooserOwnsBank)
            DrawChooserSeedBank(canvas, required, bankOffsetY);

        var background = ChooserEdgeBledTexture("SeedChooser_Background.png");
        if (background != null)
        {
            canvas.DrawTexture(background, new Vector2(ChooserShiftX, SeedChooserLayout.PanelTop + offsetY));
        }
        else
        {
            canvas.DrawRect(new Rect2(ChooserShiftX, SeedChooserLayout.PanelTop + offsetY, SeedChooserLayout.PanelWidth,
                SeedChooserLayout.PanelHeight), new Color(0.35f, 0.19f, 0.09f));
        }

        if (_chooserHasImitater)
        {
            var addOn = ChooserEdgeBledTexture("SeedChooser_ImitaterAddOn.png");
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
            var (gridLocalX, gridY) = SeedChooserLayout.GridPosition(seedIndex, _chooserSevenRows);
            var gridX = ChooserAnchorX(gridLocalX);
            if (seed == null)
            {
                if (silhouette != null)
                    canvas.DrawTexture(silhouette, new Vector2(gridX, gridY + offsetY));
                continue;
            }
            if (seed.State == ChooserSeedState.InChooser)
            {
                // v1.1.0 M33/M34: 1051 SeedChooserScreen::Draw 390-402 draws a grayed-115
                // packet for SeedNotRecommendedToPick OR SeedNotAllowedToPick while it sits in
                // the chooser (banked/flying packets keep full colour).
                var chooserGray = seed.NotAllowed
                    || SeedChooserAdvisor.NotRecommendedToPick(_runtime.Definition, seed.SeedId, _chooserSelection)
                        != SeedRecommendationFlags.None
                    ? 115 : 0;
                DrawChooserPacket(canvas, seed.SeedId, new Vector2(seed.X, seed.Y + offsetY),
                    ghost: false, grayness: chooserGray);
            }
            else
            {
                // DrawSeedPacket(..., grayness 55): an emptied cell keeps the card as a dark ghost.
                DrawChooserPacket(canvas, seed.SeedId, new Vector2(gridX, gridY + offsetY), ghost: true);
            }
        }

        if (chooserOwnsBank)
        {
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
                var (bankSlotX, by) = SeedChooserLayout.BankPosition(slot, required);
                // SeedChooserScreen::Draw places bank silhouettes in board space (GetSeedPositionInBank),
                // so they stay with the seed bank instead of moving with the chooser widget.
                // r107/r108: the whole chooser and bank are left-anchored by -O in 16:9 (same as battle HUD).
                canvas.DrawTexture(silhouette, new Vector2(ChooserAnchorX(bankSlotX), by + bankOffsetY));
            }

            foreach (var seed in _chooserSeeds)
            {
                if (seed.State == ChooserSeedState.InBank)
                    // In-bank packets subtract the widget offset (aPosY -= mY) and stay at the top
                    // bank while the chooser panel slides out after Let's Rock. r108: they also
                    // ride the bank's own slide-in Y (restored Continue Game picks previously
                    // stayed at their resting Y=8 while the bank dropped from -87, floating alone).
                    // R149 P49: a banked Imitater shows its chosen target packet (dynamic target
                    // cost/recharge come from the same target Data plant); empty target never banks.
                    DrawChooserPacket(canvas, seed.SeedId,
                        new Vector2(seed.X, ChooserInBankPacketDrawY(seed, bankOffsetY)), ghost: false,
                        seed.SeedIndex == SeedChooserLayout.ImitaterSeedIndex ? seed.ImitaterTargetId : string.Empty);
            }
        }

        // The Imitater is not a grid cell: it is the fixed mImitaterButton GameButton at
        // (464,515) carrying IMAGE_IMITATERSEED / IMAGE_IMITATERSEEDDISABLED (SeedChooserScreen.cpp
        // 142-147, 963-975; ImitaterDialog::MouseDown 174-180 -> UpdateImitaterButton).
        // v1.1.0 I01: it must stay at the fixed button rect. Using the chosen seed's X/Y here
        // moved the disabled texture to the bank slot as soon as the packet flew there and
        // covered the washed target card that was correctly drawn beneath it (the user-visible
        // "card did not change into the imitated plant").
        var imitater = ChooserFindSeed(SeedChooserLayout.ImitaterSeedIndex);
        if (imitater != null)
        {
            var imageName = imitater.State == ChooserSeedState.InChooser
                ? "ImitaterSeed.png"
                : "ImitaterSeedDisabled.png";
            // v1.1.0 I05: draw the untouched 50x70 source at 1x; at 1280/1920 (physical window
            // scale 1.2/1.8) use the cache-built 2x nearest magnification so the button keeps
            // the same HD-crisp edges as every R142/R144 packet. No new pixels are invented.
            var imitaterTexture = ChooserImitaterButtonTexture(imageName);
            var imitaterButtonRect = ChooserImitaterRect();
            var buttonPos = new Vector2(imitaterButtonRect.Position.X, imitaterButtonRect.Position.Y);
            if (imitaterTexture != null)
            {
                canvas.DrawTextureRect(imitaterTexture, new Rect2(buttonPos, new Vector2(SeedChooserLayout.ImitaterButton.Width, SeedChooserLayout.ImitaterButton.Height)), false);
            }
            else if (imitater.State == ChooserSeedState.InChooser)
            {
                DrawChooserPacket(canvas, imitater.SeedId, buttonPos, ghost: false);
            }
            else
            {
                DrawChooserPacket(canvas, imitater.SeedId, buttonPos, ghost: true);
            }
        }

        // Flying packets draw above the imitater button (source Draw order).
        foreach (var seed in _chooserSeeds)
        {
            if (seed.State is ChooserSeedState.FlyingToBank or ChooserSeedState.FlyingToChooser)
                DrawChooserPacket(canvas, seed.SeedId,
                    new Vector2(seed.X, seed.Y + offsetY), ghost: false,
                    seed.SeedIndex == SeedChooserLayout.ImitaterSeedIndex ? seed.ImitaterTargetId : string.Empty);
        }

        DrawChooserStartButton(canvas, offsetY);
        // r104: after Let's Rock the panel slides out while the level is already in LawnLay and the
        // widescreen HUD draws its right-edge Menu stone. The chooser's Menu has the same rect as
        // the 4:3 HUD menu but not the +O screen anchor, so skip it for the slide-out frames to
        // avoid two Menu stones side by side.
        if (_chooserUiPhase != ChooserUiPhase.SlidingOut)
            DrawChooserMenuButton(canvas);
        DrawChooserAlmanacButton(canvas, offsetY);
        DrawChooserStoreButton(canvas, offsetY);
        DrawChooserReselectButton(canvas, offsetY);
        DrawChooserTooltip(canvas, offsetY);
        DrawChooserWarningDialog(canvas);
        // R149 P49 modal Imitater target picker is drawn above the chooser.
        DrawChooserImitaterDialog(canvas);
    }

    // ---------------------------------------------------------------------
    // v1.1.0 I02 / R149 P49: 1051 ImitaterDialog.cpp 1-174 on LawnDialog.cpp 83-139,
    // 294-376. LawnDialog is auto-sized twice (LawnDialog ctor, then ImitaterDialog ctor
    // with 500-mWidth / 600-mHeight): insets 36/35/46/36, DIALOG_HEADER_OFFSET 45,
    // header height +10, Dialog mButtonHeight 24, min image 320x254, width rounded to
    // 93px top-middle tiles, height to 54px center rows. 1051 EN "Choose a Seed to Copy"
    // (320px) and CN 选择种子来复制 both resolve to 506x578, centered at (147,11) on
    // the 800x600 board (SeedChooserScreen.cpp 1030-1033). Grid = GetSeedPosition 72-76:
    // x=(idx%8)*(50+1)+mWidth/2-210, y=(idx/8)*(70+1)+112. Only seeds 0..<40
    // (SEED_GATLINGPEA) and only those in the current available chooser roster.
    // ---------------------------------------------------------------------
    private string ChooserImitaterDialogTitle => _loc.IsChinese
        ? _loc.Text("CHOOSE_SEED_TO_COPY", "选择种子来复制")
        : _loc.Text("CHOOSE_SEED_TO_COPY", "Choose a Seed to Copy");

    private MenuFont? ChooserImitaterDialogTitleFont()
    {
        // LawnDialog ctor: mHeaderFont = FONT_DWARVENTODCRAFT24. The port CN mapping for
        // that header face is cn24b (same as GAME PAUSED / GameOver; V127-09, v1.0.28 M08).
        if (_loc.IsChinese)
            return _assets.Font("cn24b") ?? _loc.HintFont ?? _fontSmall;
        return _assets.Font("DwarvenTodcraft24") ?? _fontSmall;
    }

    /// <summary>LawnDialog::CalcSize width rule (83-105): min topleft+topright+topmiddle
    /// (320), otherwise grow in whole topmiddle (93) tiles.</summary>
    private static int ChooserDialogRoundWidth(int width)
    {
        const int minImageWidth = 107 + 120 + 93;
        const int tileWidth = 93;
        if (width <= minImageWidth) return minImageWidth;
        var extra = (width - minImageWidth) % tileWidth;
        return extra == 0 ? width : width + tileWidth - extra;
    }

    /// <summary>LawnDialog::CalcSize height rule (106-136): min topleft+bottomleft+45
    /// (254), otherwise grow in whole 54px center rows.</summary>
    private static int ChooserDialogRoundHeight(int height)
    {
        const int minImageHeight = 97 + 112 + 45;
        const int rowHeight = 54;
        if (height < minImageHeight) return minImageHeight;
        var extra = (height - minImageHeight) % rowHeight;
        return extra == 0 ? height : height + rowHeight - extra;
    }

    /// <summary>1051 LawnDialog::CalcSize called twice (ctor 0,0 then ImitaterDialog ctor
    /// 500-w / 600-h). Header width = DwarvenTodcraft24 / cn24b StringWidth; header block
    /// height = 36 (DwarvenTodcraft24 GetHeight; CN cn24b follows the same 36px header
    /// block the native warning-dialog layout already established). No lines are passed to
    /// the ctor, so the body/word-wrap branches never run.</summary>
    private (int Width, int Height) ChooserImitaterDialogSize()
    {
        const int insetLeft = 36, insetTop = 35, insetRight = 46, insetBottom = 36, headerOffset = 45;
        var title = ChooserImitaterDialogTitle;
        var font = ChooserImitaterDialogTitleFont();
        var headerWidth = 0;
        var headerHeight = 0f;
        if (title.Length > 0 && font is not null)
        {
            headerWidth = (int)MathF.Ceiling(font.Measure(title, _loc.IsChinese ? CnDialogTitleScale : 1f));
            headerHeight = _loc.IsChinese ? Math.Max(font.LineHeight, 36f) : font.LineHeight;
        }
        int CalcWidth(int extraX) => ChooserDialogRoundWidth(insetLeft + insetRight + extraX + headerWidth);
        int CalcHeight(int extraY)
        {
            var height = insetTop + insetBottom + headerOffset + extraY + 24;
            if (title.Length > 0 && font is not null)
                height += (int)MathF.Ceiling(headerHeight) + 10;
            return ChooserDialogRoundHeight(height);
        }
        var width = CalcWidth(0);
        var height = CalcHeight(0);
        width = CalcWidth(500 - width);
        height = CalcHeight(600 - height);
        return (width, height);
    }

    /// <summary>LawnDialog auto-size + SeedChooserScreen.cpp 1032 center: ((800-w)/2,
    /// (600-h)/2). WidescreenLayout keeps every centered modal on the 800x600 board
    /// (not -O anchored like the chooser panel), so this is in content-root coordinates.
    /// The 800x600 baseline is untouched by the dialog offset. EXPECTED: 506x578 at (147,11).</summary>
    private Rect2 ChooserImitaterDialogBaseRect()
    {
        var (width, height) = ChooserImitaterDialogSize();
        return new Rect2((ReferenceWidth - width) / 2, (ReferenceHeight - height) / 2, width, height);
    }

    private Rect2 ChooserImitaterDialogRect()
    {
        var rect = ChooserImitaterDialogBaseRect();
        return new Rect2(rect.Position + _chooserImitaterDialogOffset, rect.Size);
    }

    /// <summary>1051 ImitaterDialog::GetSeedPosition (72-76), dialog-local coords, using
    /// the CURRENT (dragged) dialog rect: x=(idx%8)*(SEED_PACKET_WIDTH+1)+mWidth/2-210,
    /// y=(idx/8)*(SEED_PACKET_HEIGHT+1)+BASE_Y. mWidth/2 is integer division in the source.
    /// The decompiled constant is 112, but the REAL 1051 capture (reference imitater/
    /// im_dialog_day.png at 800x600) shows the first card row at y=125 (dialog top 11, header
    /// plaque and tiles at the exact 147/11/56 offsets) and the row-0 tooltip yellow fill
    /// starting at y=196, i.e. both cards and ShowToolTip aSeedY are 2px lower than the
    /// decompiled 112 implies. BASE_Y=114 reproduces the real executable; all hit boxes,
    /// draws and tooltip anchors share this one function, so they stay in lockstep.</summary>
    private const float ImitaterDialogGridBaseY = 114f;
    private Vector2 ChooserImitaterDialogSeedPosition(int seedIndex, Rect2 dialogRect)
    {
        var centerOffset = Mathf.Floor(dialogRect.Size.X * 0.5f) - 210f;
        var localX = (seedIndex % 8) * (SeedPacketWidth + 1f) + centerOffset;
        var localY = (seedIndex / 8) * (SeedPacketHeight + 1f) + ImitaterDialogGridBaseY;
        return dialogRect.Position + new Vector2(localX, localY);
    }

    private int ChooserImitaterDialogRecflags(ChooserSeed seed) =>
        (int)SeedChooserAdvisor.NotRecommendedToPick(_runtime.Definition, seed.SeedId, _chooserSelection);

    /// <summary>1051 ImitaterDialog::SeedHitTest (32-47): every available seed type
    /// 0..&lt;SEED_GATLINGPEA (40) in type order; a 50x70 cell at GetSeedPosition.</summary>
    private ChooserSeed? ChooserImitaterDialogHitTest(Vector2 position)
    {
        var dialogRect = ChooserImitaterDialogRect();
        for (var index = 0; index < 40; index++)
        {
            var seed = ChooserFindSeed(index);
            if (seed is null) continue;
            var pos = ChooserImitaterDialogSeedPosition(index, dialogRect);
            if (position.X >= pos.X && position.X < pos.X + SeedPacketWidth &&
                position.Y >= pos.Y && position.Y < pos.Y + SeedPacketHeight)
                return seed;
        }
        return null;
    }

    /// <summary>1051 ImitaterDialog::Draw (79-94): LawnDialog::Draw (13 dialog tiles +
    /// dialog_header plaque + gold 224/187/98 centered DwarvenTodcraft24 title, calced at
    /// local baseline 35+45+ascent 27 = 107; CN cn24b with the native 1px black outline),
    /// then DrawSeedPacket(IMITATER,target,0,gray?115:255,true,false) for seed types 0..&lt;40,
    /// then the modal ToolTipWidget. Targets are grayed when SeedNotAllowedToPick OR
    /// SeedNotRecommendedToPick (89), while remaining visible. Highlight is ONLY the
    /// ToolTipWidget + hand cursor; 1051 has no hover rectangle.
    /// No purple badge is drawn anywhere (V110-05 was already a stale comment in this tree).
    /// ---------------------------------------------------------------------
    private void DrawChooserImitaterDialog(CanvasItem canvas)
    {
        if (!_chooserImitaterDialogOpen) return;
        SyncChooserImitaterDialogHover();
        var rect = ChooserImitaterDialogRect();
        _chooserLastImitaterDialogRect = rect;
        DrawNativeDialogFrame(canvas, rect);
        var title = ChooserImitaterDialogTitle;
        var titleFont = ChooserImitaterDialogTitleFont();
        if (title.Length > 0 && titleFont is not null)
        {
            var ink = new Color(224f / 255f, 187f / 255f, 98f / 255f, 1f);
            var centerX = rect.Position.X + rect.Size.X * 0.5f;
            // LawnDialog::Draw 352-359: aOffsetY = 35 + 0 + 45 - ascentPadding(0) + ascent(27).
            var baseline = rect.Position.Y + 35f + 45f + 27f;
            DrawLawnDialogTitle(canvas, titleFont, title, centerX, baseline, ink);
        }
        // 1051 ImitaterDialog.cpp 83-92: seed types 0..<SEED_GATLINGPEA in type order.
        for (var index = 0; index < 40; index++)
        {
            var seed = ChooserFindSeed(index);
            if (seed is null) continue;
            var pos = ChooserImitaterDialogSeedPosition(index, rect);
            // v1.1.0 M33: 1051 ImitaterDialog.cpp 89 also gray115 when SeedNotAllowedToPick
            // (Last Stand's five sun producers); they stay drawn but cannot be copied.
            var gray = (ChooserSeedNotAllowedNow(seed.SeedId) || ChooserImitaterDialogRecflags(seed) != 0) ? 115 : 255;
            _packetRenderer.Draw(canvas, "IMITATER", pos, 1f, new SeedPacketStyle(0f, gray, true),
                _fontPrice, imitaterTargetId: seed.SeedId,
                acceleratedPricePlus: _runtime.PacketUsesAcceleratedPricing("IMITATER", seed.SeedId));
        }
        DrawChooserImitaterDialogTooltip(canvas, rect);
    }

    /// <summary>v1.1.0 I02: 1051 ImitaterDialog::ShowToolTip (97-143) + ToolTipWidget::Draw
    /// (119-190). The modal owns its own ToolTipWidget: title = Plant::GetNameString(IMITATER,
    /// target) i.e. "&lt;translated Imitater&gt; &lt;translated target&gt;"; label =
    /// Plant::GetToolTip(target); warning precedence SeedNotAllowedToPick > NOT_ALLOWED_ON_THIS_LEVEL,
    /// else SeedNotRecommendedToPick (Nocturnal -> NOCTURNAL_WARNING, any other flag ->
    /// NOT_RECOMMENDED_FOR_LEVEL). Box at (50-width)/2 + seedX, 70 + seedY, clamped to
    /// the 800x600 board exactly like ToolTipWidget::Draw (mMinLeft 0, mMaxBottom 600).
    /// It is drawn after the seed packets and never flashes (this dialog has its own
    /// ToolTipWidget whose FlashWarning is never called).</summary>
    private sealed class ChooserImitaterTooltipModel
    {
        public string Title = string.Empty;
        public string Body = string.Empty;
        public string WarningKey = string.Empty;
        public string WarningText = string.Empty;
        public List<string> Lines = new();
        public MenuFont? TitleFont;
        public MenuFont? BodyFont;
        public float X, Y, Width, Height;
    }

    /// <summary>Pure 1051 ShowToolTip + ToolTipWidget::CalculateSize/Draw layout for the
    /// current hover target. Split out so mouse-update state (warning key/text) and probes/
    /// selftests can use the exact geometry without a rendered frame (the source updates the
    /// tooltip in ImitaterDialog::Update, not in Draw).</summary>
    private ChooserImitaterTooltipModel ChooserImitaterDialogTooltipLayout(ChooserSeed hover, Rect2 dialogRect)
    {
        var model = new ChooserImitaterTooltipModel();
        var targetName = CardDisplayName(hover.SeedId);
        var imitaterName = CardDisplayName("IMITATER");
        model.Title = string.IsNullOrWhiteSpace(targetName) ? imitaterName
            : string.IsNullOrWhiteSpace(imitaterName) ? targetName : imitaterName + " " + targetName;
        model.Body = ChooserTooltipBody(hover);
        if (string.IsNullOrWhiteSpace(model.Title) && string.IsNullOrWhiteSpace(model.Body)) return model;
        var bodyFont = ChooserTooltipBodyFont();
        var titleFont = ChooserTooltipTitleFont(bodyFont);
        if (bodyFont == null || titleFont == null) return model;
        model.BodyFont = bodyFont;
        model.TitleFont = titleFont;
        var recFlags = SeedChooserAdvisor.NotRecommendedToPick(_runtime.Definition, hover.SeedId, _chooserSelection);
        // PvZ-Portable ImitaterDialog.cpp:141 uses the real LawnStrings key
        // NOT_RECOMMENDED_FOR_LEVEL (with the -ED-); the 1051 decomp line 126 drops ED and
        // would index no table entry. The port advisor already returns the real key.
        model.WarningKey = ChooserSeedNotAllowedNow(hover.SeedId)
            ? "NOT_ALLOWED_ON_THIS_LEVEL"
            : SeedChooserAdvisor.TooltipWarningKey(recFlags, crazyDavePicked: false);
        // The CN_V2 original string is 这关不允许 without the trailing space the port locale
        // table carries; trailing spaces would shift the centered warning 3px left (verified
        // against ls_im_hover_sun.png: reference glyph starts x=236, port-with-space x=233).
        model.WarningText = model.WarningKey.Length > 0 ? _loc.Text(model.WarningKey, string.Empty).TrimEnd() : string.Empty;
        var cnV2 = _loc.IsChinese;
        var warningWidth = model.WarningText.Length > 0 ? ChooserTooltipLayoutAdvance(bodyFont, model.WarningText, cnV2, false) : 0f;
        // ToolTipWidget::CalculateSize 65-95: wrap width from title/warning (min 100).
        var titleWidth = model.Title.Length > 0 ? ChooserTooltipLayoutAdvance(titleFont, model.Title, cnV2, true) : 0f;
        var wrapWidth = SeedChooserLayout.TooltipWrapWidth(titleWidth, warningWidth);
        model.Lines = model.Body.Length > 0
            ? _loc.IsChinese
                ? SeedChooserLayout.WrapTooltipLinesCnv2(model.Body, wrapWidth, ch => ChooserTooltipLayoutAdvance(bodyFont, ch.ToString(), cnV2, false))
                : SeedChooserLayout.WrapTooltipLines(model.Body, wrapWidth, ch => bodyFont.Measure(ch.ToString(), 1f))
            : new List<string>();
        var lineWidths = new List<float>(model.Lines.Count);
        foreach (var line in model.Lines) lineWidths.Add(ChooserTooltipLayoutAdvance(bodyFont, line, cnV2, false));
        model.Width = SeedChooserLayout.TooltipBoxWidth(titleWidth, lineWidths, warningWidth);
        var titleAscent = cnV2 ? CnV2TooltipTitleAscent : ChooserTooltipAscent(titleFont);
        var bodyAscent = cnV2 ? CnV2TooltipBodyAscent : ChooserTooltipAscent(bodyFont);
        model.Height = SeedChooserLayout.TooltipBoxHeight(titleAscent,
            bodyAscent, model.Title.Length > 0, model.Lines.Count, model.WarningText.Length > 0);
        var seedPos = ChooserImitaterDialogSeedPosition(hover.SeedIndex, dialogRect);
        // Source ToolTipWidget mX = (SEED_PACKET_WIDTH - mWidth) / 2 + aSeedX uses C++ integer
        // division (trunc toward zero) for every language; EN reference en_imitater_hover_sun.png
        // layout x=204 for a 125px box at seedX=241 proves (50-125)/2 = -37, not -37.5.
        var x = seedPos.X + MathF.Truncate((SeedPacketWidth - model.Width) * 0.5f);
        var y = SeedPacketHeight + seedPos.Y;
        // ToolTipWidget::Draw 124-146: mX/mY in dialog-local space, g trans = dialog pos;
        // mMinLeft 0, mMaxBottom BOARD_HEIGHT 600 -> clamp in 800x600 content space.
        model.X = Mathf.Clamp(x, 0f, Mathf.Max(0f, ReferenceWidth - model.Width));
        model.Y = Mathf.Clamp(y, 0f, Mathf.Max(0f, ReferenceHeight - model.Height));
        return model;
    }

    private void DrawChooserImitaterDialogTooltip(CanvasItem canvas, Rect2 dialogRect)
    {
        _chooserLastTooltipRect = new Rect2();
        _chooserLastTooltipWarningKey = string.Empty;
        _chooserLastTooltipWarningText = string.Empty;
        var hover = ChooserImitaterDialogHitTest(_chooserPointer);
        if (hover is null) return;
        var model = ChooserImitaterDialogTooltipLayout(hover, dialogRect);
        if (model.TitleFont == null || model.BodyFont == null) return;
        if (string.IsNullOrWhiteSpace(model.Title) && string.IsNullOrWhiteSpace(model.Body)) return;
        _chooserLastTooltipWarningKey = model.WarningKey;
        _chooserLastTooltipWarningText = model.WarningText;
        DrawChooserTooltipCard(canvas, model.X, model.Y, model.Width, model.Height, model.Title,
            model.TitleFont, model.Lines, model.BodyFont, model.WarningText, flashWarning: false,
            cnV2Tooltip: _loc.IsChinese);
    }

    /// <summary>v1.1.0 I02: 1051 ImitaterDialog::MouseDown (152-174). A press on a target cell
    /// selects it only when SeedNotAllowedToPick is false; a press on an unavailable cell is
    /// ignored (hit test = none -> base Widget::MouseDown -> Dialog::MouseDown drag). The
    /// selection writes the target, marks the Imitater InChooser, then ClickedSeedInChooser
    /// starts the 25-tick flight (which plays SOUND_TAP once) and KillDialog closes the modal.
    /// ---------------------------------------------------------------------
    private void HandleChooserImitaterDialogPress(Vector2 position)
    {
        _chooserPointer = position;
        var target = ChooserImitaterDialogHitTest(position);
        if (target is null)
        {
            var rect = ChooserImitaterDialogRect();
            _chooserImitaterDialogDragging = true;
            _chooserImitaterDialogGrab = position - rect.Position;
            return;
        }
        if (ChooserSeedNotAllowedNow(target.SeedId))
        {
            SyncChooserImitaterDialogHover();
            return;
        }
        var imitater = ChooserFindSeed(SeedChooserLayout.ImitaterSeedIndex);
        if (imitater is null || imitater.State != ChooserSeedState.InChooser || _chooserSeedsInBank >= RequiredChooserCount())
            return;
        imitater.ImitaterTargetId = target.SeedId;
        GD.Print($"LEVEL chooser IMITATER_DIALOG target={target.SeedId} index={target.SeedIndex} gray={ChooserImitaterDialogRecflags(target)}");
        CloseChooserImitaterDialog();
        // SeedChooserScreen::ClickedSeedInChooser (842-861) plays SOUND_TAP once via
        // ChooserPickSeed (tap.ogg); the old handler also played it here and double-tapped.
        ChooserPickSeed(imitater);
    }

    /// <summary>v1.1.0 I02: 1051 ImitaterDialog::UpdateCursor (50-61): hand cursor only when
    /// the current cell is a valid copy target (hit && !SeedNotAllowedToPick); otherwise
    /// pointer/arrow. Also records the hover target for tooltips and probe assertions.</summary>
    private void SyncChooserImitaterDialogHover()
    {
        if (!_chooserImitaterDialogOpen)
        {
            _chooserImitaterDialogHover = string.Empty;
            return;
        }
        var hit = ChooserImitaterDialogHitTest(_chooserPointer);
        _chooserImitaterDialogHover = hit?.SeedId ?? string.Empty;
        if (hit is null)
        {
            _chooserLastTooltipWarningKey = string.Empty;
            _chooserLastTooltipWarningText = string.Empty;
        }
        else
        {
            // ImitaterDialog::Update -> ShowToolTip updates the tooltip state before Draw.
            var model = ChooserImitaterDialogTooltipLayout(hit, ChooserImitaterDialogRect());
            _chooserLastTooltipWarningKey = model.WarningKey;
            _chooserLastTooltipWarningText = model.WarningText;
        }
        var hand = hit is not null && !ChooserSeedNotAllowedNow(hit.SeedId);
        Input.SetDefaultCursorShape(hand ? Input.CursorShape.PointingHand : Input.CursorShape.Arrow);
    }

    /// <summary>v1.1.0 I02: 1051 KillDialog (MouseDown, LawnDialog::KeyDown). Each click on
    /// the Imitater button creates a fresh centered ImitaterDialog, so offset/drag reset.
    /// The Imitater stays InChooser/unselected and no target is stored.</summary>
    private void CloseChooserImitaterDialog()
    {
        _chooserImitaterDialogOpen = false;
        _chooserImitaterDialogDragging = false;
        _chooserImitaterDialogOffset = Vector2.Zero;
        _chooserImitaterDialogGrab = Vector2.Zero;
        _chooserImitaterDialogHover = string.Empty;
        Input.SetDefaultCursorShape(Input.CursorShape.Arrow);
    }

    /// <summary>v1.1.0 I02: LawnDialog::KeyDown (207-225) for DIALOG_IMITATER.
    /// Space/Return/KP_Enter/Y -> Dialog::ButtonDepress(ID_YES); Escape/N -> ID_NO when
    /// mLawnNoButton exists (ImitaterDialog ctor creates it and hides it). Both kill the
    /// dialog and leave the Imitater unchosen. Returns true when the key was consumed so
    /// Escape cannot open the chooser menu / pause while this modal has focus.</summary>
    public bool HandleChooserImitaterDialogKey(Key code)
    {
        if (!_chooserImitaterDialogOpen) return false;
        if (code is not (Key.Space or Key.Enter or Key.KpEnter or Key.Y or Key.Escape or Key.N))
            return false;
        GD.Print($"LEVEL chooser IMITATER_DIALOG close_key={code} target={_chooserImitaterDialogHover}");
        CloseChooserImitaterDialog();
        return true;
    }

    /// <summary>v1.1.0 I02: pointer motion while the chooser is alive. Drives the modal
    /// Dialog::MouseDrag (1051 Dialog.cpp 310-365: press outside a cell, move, release) and
    /// the ImitaterDialog hover/cursor/tooltip. Called from LevelScene mouse-motion handling</A>
    /// only in PhaseChooser; harmless when the dialog is closed.</summary>
    public void HandleChooserPointerMove(Vector2 position)
    {
        _chooserPointer = position;
        if (!_chooserImitaterDialogOpen) return;
        if (_chooserImitaterDialogDragging)
        {
            var baseRect = ChooserImitaterDialogBaseRect();
            var target = position - _chooserImitaterDialogGrab;
            var span = WsSpan();
            var minX = span.Position.X - 8f;
            var maxX = span.End.X - baseRect.Size.X + 8f;
            var minY = span.Position.Y - 8f;
            var maxY = span.End.Y - baseRect.Size.Y + 8f;
            target.X = Mathf.Clamp(target.X, minX, Mathf.Max(minX, maxX));
            target.Y = Mathf.Clamp(target.Y, minY, Mathf.Max(minY, maxY));
            _chooserImitaterDialogOffset = target - baseRect.Position;
        }
        SyncChooserImitaterDialogHover();
    }

    /// <summary>v1.1.0 I05: the two Imitater button bitmaps are original 50x70 pixels with
    /// no larger source anywhere in the asset slices (the HD pack mirrors them at 50x70).
    /// At 800x600 the untouched source is drawn 1:1. At 1280x720 / 1920x1080 the logical
    /// 50x70 button is physically scaled 1.2x / 1.8x by the window, so the old direct draw
    /// was linear-upscaled and blurry next to every R142/R144 packet (which draw from the
    /// 100x140 SeedPacket_Larger HD source). Build a 2x nearest-neighbour, pixel-exact
    /// magnification once (no invented detail) and let the GPU minify it at those scales.</summary>
    private Texture2D? ChooserImitaterButtonTexture(string imageName)
    {
        var source = _assets.Texture(imageName);
        if (source == null) return null;
        var visible = GetViewport().GetVisibleRect().Size;
        var window = DisplayServer.WindowGetSize();
        var physicalY = visible.Y > 0f && window.Y > 0 ? window.Y / visible.Y : 1f;
        if (physicalY <= 1.05f) return source;
        if (_chooserImitaterButtonHd.TryGetValue(imageName, out var cached) && GodotObject.IsInstanceValid(cached))
            return cached;
        var image = source.GetImage();
        if (image == null) return source;
        if (image.IsCompressed()) image.Decompress();
        if (image.GetWidth() <= 0 || image.GetHeight() <= 0) return source;
        image.Resize(image.GetWidth() * 2, image.GetHeight() * 2, Image.Interpolation.Nearest);
        var hd = ImageTexture.CreateFromImage(image);
        _chooserImitaterButtonHd[imageName] = hd;
        return hd;
    }

    /// <summary>v1.1.1: chooser textures with white RGB under alpha=0 are edge-bled
    /// by the shared TransparentEdgeBleed helper (same root cause as the battle HUD
    /// SeedBank corners). 800x600 returns the original texture untouched.</summary>
    private Texture2D? ChooserEdgeBledTexture(string imageName) =>
        TransparentEdgeBleed.Load(_assets.Texture(imageName), imageName, this);

    public bool ChooserImitaterDialogOpenForTest => _chooserImitaterDialogOpen;
    public Rect2 ChooserImitaterDialogRectForTest() => ChooserImitaterDialogRect();
    public Rect2 ChooserImitaterDialogBaseRectForTest() => ChooserImitaterDialogBaseRect();
    public Vector2 ChooserImitaterDialogSeedPositionForTest(int seedIndex) =>
        ChooserImitaterDialogSeedPosition(seedIndex, ChooserImitaterDialogRect());
    public string ChooserImitaterDialogHoverForTest => _chooserImitaterDialogHover;
    public Rect2 ChooserLastImitaterDialogRectForTest => _chooserLastImitaterDialogRect;
    public Rect2 ChooserLastTooltipRectForTest => _chooserLastTooltipRect;
    public Rect2 ChooserImitaterDialogTooltipRectForTest()
    {
        var hover = ChooserImitaterDialogHitTest(_chooserPointer);
        if (hover is null) return new Rect2();
        var model = ChooserImitaterDialogTooltipLayout(hover, ChooserImitaterDialogRect());
        return new Rect2(model.X, model.Y, model.Width, model.Height);
    }
    public string ChooserLastTooltipWarningKeyForTest => _chooserLastTooltipWarningKey;
    public string ChooserLastTooltipWarningTextForTest => _chooserLastTooltipWarningText;

    private void DrawChooserPacket(CanvasItem canvas, string seedId, Vector2 topLeft, bool ghost,
        string imitaterTargetId = "", int grayness = 0)
    {
        var style = ghost
            ? new SeedPacketStyle(0f, SeedChooserLayout.GhostGrayness, true)
            : grayness > 0
                ? new SeedPacketStyle(0f, grayness, true)
            : SeedPacketStyle.Normal;
        // v1.3.0 v130-price-display: 1051 SeedChooserScreen::Draw 363/402/413 all call
        // DrawSeedPacket(..., true /*drawCost*/, false /*useCurrentCost*/) -> the base price
        // (Plant::GetCost(aSeedType, theImitaterType); Imitater -> copied target cost) plus the
        // literal "+" when Board::PlantUsesAcceleratedPricing(aSeedType) holds (upgrade plant in
        // Survival Endless; aSeedType is the copied target for an Imitater packet).
        _packetRenderer.Draw(canvas, seedId, topLeft, 1f, style, _fontPrice,
            imitaterTargetId: imitaterTargetId,
            acceleratedPricePlus: _runtime.PacketUsesAcceleratedPricing(seedId, imitaterTargetId));
    }

    private void DrawChooserSeedBank(CanvasItem canvas, int required, float bankOffsetY)
    {
        // CutScene: the bank sits at mSeedBank->mX = SEED_BANK_OFFSET_X = 0 in the chooser.
        // After Let's Rock the runtime plays the bank 0 -> 10 move (DrawHud reads SeedBankOffsetX)
        // over the CutScene 4750..6000 ms window, so no frame snaps the slots by 10 px.
        // r107/r108: 16:9 left-anchored chooser + bank, identical to battle DrawHud's DrawSetTransform(-O).
        var bankX = ChooserAnchorX(SeedChooserLayout.SeedBankOffsetX);
        var bank = ChooserEdgeBledTexture("SeedBank.png");
        if (bank != null)
        {
            canvas.DrawTexture(bank, new Vector2(bankX, bankOffsetY));
            var extra = SeedChooserLayout.BankExtraWidth(required);
            if (extra > 0)
            {
                // SeedBank::Draw: theSrcRect = (IMAGE_SEEDBANK.width - extraWidth - 12, 0, extra+12, 87),
                // drawn at (446-12, 0). r97: fixed x=434 read past the 446px texture for upgraded
                // 7..10-slot banks (transparent gap); source x must depend on extra as in the source.
                var source = new Rect2(446 - extra - 12, 0, extra + 12, 87);
                canvas.DrawTextureRectRegion(bank, new Rect2(bankX + 446 - 12, bankOffsetY, extra + 12, 87), source);
            }
        }
        else
        {
            canvas.DrawRect(new Rect2(bankX, bankOffsetY, Math.Max(446, 446 + SeedChooserLayout.BankExtraWidth(required)), 87f),
                new Color(0.45f, 0.24f, 0.11f));
        }
        if (_fontSun != null)
        {
            // SeedBank::Draw: SunMoney centered at x=39 board-space, baseline 78. v1.1.3
            // v113-suncarry: this chooser-preview bank and the pan-left/LawnLay/Ready DrawHud bank
            // are two different draw paths; both read the same runtime SeedBankDisplaySun so a
            // survival repick preview shows the carried balance (stage 0 still shows startingSun).
            _fontSun.DrawCentered(canvas, _runtime.SeedBankDisplaySun.ToString(CultureInfo.InvariantCulture),
                new Vector2(bankX + 39f, 73.5f + bankOffsetY), 1f, Colors.Black);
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
            DrawFontBaselineCenteredWithOutline(canvas, cnFont, text, ChooserTitleCenterX, 112f + offsetY, 1f,
                new Color(212f / 255f, 158f / 255f, 43f / 255f), Colors.Black, 1);
            return;
        }
        var font = _assets.Font("DwarvenTodcraft18Yellow") ?? _fontHint;
        // PvzpDrawString(g, "[CHOOSE_YOUR_PLANTS]", 229, 110, FONT_DWARVENTODCRAFT18YELLOW, White, CENTER).
        DrawFontBaselineCentered(canvas, font, text, ChooserTitleCenterX, 110f + offsetY, 1f, Colors.White);
    }

    private void DrawChooserStartButton(CanvasItem canvas, float offsetY)
    {
        var rect = ChooserRectToScene(SeedChooserLayout.StartButton, offsetY);
        var enabled = ChooserStartEnabled;
        var pointerInside = rect.HasPoint(_chooserPointer);
        var hover = enabled && pointerInside && _chooserUiPhase == ChooserUiPhase.Interactive && !_paused &&
                    !_chooserReselectActive && !IsChooserStoreOpen && !_inLevelAlmanacOpen;
        var down = hover && _chooserPressedButton == ChooserButton.Start;
        var image = !enabled
            ? ChooserEdgeBledTexture("SeedChooser_Button_Disabled.png") ?? ChooserEdgeBledTexture("SeedChooser_Button.png")
            : ChooserEdgeBledTexture("SeedChooser_Button.png");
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
            var glow = ChooserEdgeBledTexture("SeedChooser_Button_Glow.png");
            if (glow != null)
                canvas.DrawTextureRect(glow, rect, false, Colors.White);
        }
    }

    private void DrawChooserMenuButton(CanvasItem canvas)
    {
        var rect = ChooserMenuRect();
        var label = _loc.Text("MENU_BUTTON", _loc.IsChinese ? "菜单" : "Menu") ?? string.Empty;
        var pointerInside = rect.HasPoint(_chooserPointer);
        var enabled = _chooserUiPhase == ChooserUiPhase.Interactive && !_paused && !_chooserReselectActive &&
                      !IsChooserStoreOpen && !_inLevelAlmanacOpen;
        var hover = enabled && pointerInside;
        var down = hover && _chooserPressedButton == ChooserButton.Menu;
        DrawStoneButton(canvas, rect, label.Trim(), down, hover);
    }

    /// <summary>SeedChooserScreen_Almanac GameButton: IMAGE_SEEDCHOOSER_BUTTON2 / _GLOW
    /// (both 111x26), FONT_BRIANNETOD12 label color (42,42,90), textOffsetY=1. Unlocked
    /// profiles only (finished adventure or Level&gt;=15); locked draws nothing. r123: moved
    /// to the left of Let's Rock (layout 22,553) and labelled 查看图鉴 / VIEW ALMANAC per the
    /// user's reference screenshot; the original right slot is now the reselect button.</summary>
    private void DrawChooserAlmanacButton(CanvasItem canvas, float offsetY)
    {
        if (!_chooserAlmanacUnlocked)
            return;
        var rect = ChooserRectToScene(SeedChooserLayout.AlmanacButton, offsetY);
        var enabled = _chooserUiPhase == ChooserUiPhase.Interactive && !_paused && !_inLevelAlmanacOpen &&
                      !IsChooserStoreOpen && !_chooserReselectActive;
        var pointerInside = rect.HasPoint(_chooserPointer);
        var hover = enabled && pointerInside;
        var down = enabled && pointerInside && _chooserPressedButton == ChooserButton.Almanac;
        var label = _loc.Text("VIEW_ALMANAC_BUTTON", _loc.IsChinese ? "查看图鉴" : "View Almanac") ?? string.Empty;
        if (!_loc.IsChinese)
            label = label.ToUpperInvariant();
        // Unlocked Almanac always keeps the original bright Button2 look (also while sliding in);
        // only its hover/down feedback requires an interactive, non-busy chooser.
        DrawChooserSmallButton(canvas, rect, label.Trim(), true, hover, down);
    }

    /// <summary>r123 new right button “重选上次卡牌”: same IMAGE_SEEDCHOOSER_BUTTON2 / _GLOW
    /// (111x26), FONT_BRIANNETOD12 / cn12, label color (42,42,90), textOffsetY=1 as Almanac,
    /// mirrored around Start at (331,553). Without history / with nothing legal left to add /
    /// while the convoy is in flight it draws the same art dimmed gray with a gray label and
    /// never glows; its rect still consumes the click.</summary>
    private void DrawChooserReselectButton(CanvasItem canvas, float offsetY)
    {
        var rect = ChooserRectToScene(SeedChooserLayout.ReselectLastButton, offsetY);
        // Bright Button2 art while the saved history still has a legal card to add (also during
        // the slide-in, like the original buttons); gray no-history / fully-used / busy state.
        var lookEnabled = !_chooserReselectActive && ChooserReselectPlan().Count > 0;
        var enabled = ChooserReselectEnabled;
        var pointerInside = rect.HasPoint(_chooserPointer);
        var hover = enabled && pointerInside;
        var down = hover && _chooserPressedButton == ChooserButton.Reselect;
        var label = _loc.Text("RESELECT_LAST_BUTTON", _loc.IsChinese ? "重选上次卡牌" : "RESELECT") ?? string.Empty;
        DrawChooserSmallButton(canvas, rect, label.Trim(), lookEnabled, hover, down);
    }

    /// <summary>Shared Button2 painter for Almanac / r123 Reselect (same geometry, font,
    /// baseline and label colour as the accepted Almanac button). Disabled = gray modulate;
    /// the original Button2 has no dedicated disabled texture, so the gray state is explicit.</summary>
    private void DrawChooserSmallButton(CanvasItem canvas, Rect2 rect, string label, bool enabled, bool hover, bool down)
    {
        var normal = ChooserEdgeBledTexture("SeedChooser_Button2.png");
        var glow = ChooserEdgeBledTexture("SeedChooser_Button2_Glow.png");
        var image = hover && glow != null ? glow : normal ?? glow;
        var shade = enabled ? Colors.White : new Color(0.62f, 0.62f, 0.62f, 1f);
        if (image != null)
            canvas.DrawTextureRect(image, rect, false, shade);
        else
            canvas.DrawRect(rect, enabled ? new Color(0.62f, 0.48f, 0.28f) : new Color(0.38f, 0.38f, 0.38f));
        var font = _loc.IsChinese
            ? _assets.Font("cn12") ?? _loc.SmallFont ?? _assets.Font("DwarvenTodcraft15")
            : _assets.Font("BrianneTod12") ?? _assets.Font("DwarvenTodcraft15");
        if (font != null)
        {
            // GameButton::Draw: aFontY = mTextOffsetY + (mHeight - ascent/6 + ascent - 1)/2.
            var ascent = font.Base > 0 ? font.Base : font.LineHeight;
            var baseline = rect.Position.Y + 1f + (rect.Size.Y - ascent / 6f + ascent - 1f) / 2f + (down ? 1f : 0f);
            var color = enabled
                ? new Color(42f / 255f, 42f / 255f, 90f / 255f)
                : new Color(64f / 255f, 64f / 255f, 64f / 255f);
            DrawFontBaselineCentered(canvas, font, label, rect.Position.X + rect.Size.X * 0.5f + (down ? 1f : 0f),
                baseline, 1f, color);
        }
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

    private MenuFont? ChooserTooltipBodyFont() => _loc.IsChinese ? _loc.SmallFont ?? _fontPrice : _fontPrice;

    private MenuFont? ChooserTooltipTitleFont(MenuFont? bodyFont) =>
        // EN local 1.0.0.1051 FONT_TINYBOLD = Pix118Bold (resources.xml TINYBOLD -> Pix118Bold.txt,
        // BMFont base 9); r41 already matched the Pix118Bold title screenshots. CN V2 keeps
        // the same bold TINYBOLD role but renders it with gdi42 font2 = cn12b (bold 12 px
        // atlas, 14 px advance): user screenshot 樱桃炸弹 is 4*14=56 px wide at 1x. The body
        // stays font1 = cn12 (13 px advance). r97: title was wrongly using cn12 regular.
        _loc.IsChinese ? _assets.Font("cn12b") ?? _loc.LabelFont ?? bodyFont
                       : _assets.Font("Pix118Bold") ?? _fontSmall ?? bodyFont;

    /// <summary>BMFont base is the original GetAscent() (Pix118Bold 9, Pico129 10 EN / cn12).</summary>
    private static float ChooserTooltipAscent(MenuFont font) => font.Base > 0 ? font.Base : font.LineHeight;

    // v1.1.0 CN_V2 tooltip metrics (pixel-level fix for the Imitater/chooser tooltips):
    // The CN atlases cn12/cn12b are byte-identical to the CN_V2 original font1/font2
    // (FONT_DELIVERY.md; r91-cnv2-font REPORT). The original draws them through gdi42,
    // which advances each glyph by cell_w = BMFont xadvance - 1, and its tooltip fonts
    // are CN_V2 Pix118Bold (LayerSetAscent 11) and Pico129 (LayerSetAscent 12); the EN
    // 1051 data has different ascents. MenuFont uses xadvance/base 10, which made the CN
    // tooltip boxes 1px per glyph too wide and 1-3px too short. The title StringWidth used
    // for layout/counting keeps the non-space xadvance but the space advances by cell_w
    // (reference: 7 CJK*14 + space 7 = 105px title, drawn at 13/7 pitch); body and warning
    // layout and drawing use cell_w everywhere (reference: 8 chars*12 = 96px).
    private const float CnV2TooltipTitleAscent = 11f;
    private const float CnV2TooltipBodyAscent = 12f;

    private static float ChooserTooltipLayoutAdvance(MenuFont font, string text, bool cnV2, bool title)
    {
        if (!cnV2) return font.Measure(text, 1f);
        if (!title) return CnV2FontText.Measure(font, text, 1f);
        var width = 0f;
        foreach (var character in text)
        {
            if (!font.TryGetGlyph(character, out var glyph)) continue;
            width += character == ' ' ? Math.Max(1, glyph.XAdvance - 1) : glyph.XAdvance;
        }
        return width;
    }

    /// <summary>CN_V2 gdi42 tooltip line: glyph pen advances by cell_w (xadvance-1). The
    /// ink-top-left argument convention matches MenuFont.Draw, so a baseline computed with
    /// the CN_V2 ascent lands glyph ink at baseline + YOffset exactly like the original.
    /// The x centering uses the CN_V2 layout advance (title: non-space xadvance; body: cell_w).</summary>
    private static void DrawChooserTooltipLineCnV2(CanvasItem canvas, MenuFont font, string text, float boxX,
        float boxWidth, float baselineY, bool title, Color? color = null)
    {
        var advance = ChooserTooltipLayoutAdvance(font, text, cnV2: true, title);
        var bounds = font.InkBounds(text, 1f);
        var originX = boxX + Mathf.Floor((boxWidth - advance) * 0.5f);
        CnV2FontText.Draw(canvas, font, text, new Vector2(originX + bounds.Left, baselineY + bounds.Top),
            1f, color ?? Colors.Black);
    }

    private static string ChooserHumanizeToken(string key)
    {
        if (string.IsNullOrWhiteSpace(key))
            return string.Empty;
        var parts = key.Replace('_', ' ').ToLowerInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries);
        for (var i = 0; i < parts.Length; i++)
            parts[i] = char.ToUpperInvariant(parts[i][0]) + parts[i][1..];
        return string.Join(" ", parts);
    }

    private string ChooserZombieDisplayName(Actor actor)
    {
        var definition = actor.State.Definition;
        var key = string.IsNullOrWhiteSpace(definition.DisplayNameKey) ? definition.LegacyId : definition.DisplayNameKey;
        if (string.IsNullOrWhiteSpace(key))
            return string.Empty;
        // Localized LawnStrings name where present (CN); EN has no zombie-name table in the
        // current slice, so derive a readable title from the actor's own data key.
        return _loc.Text(key, ChooserHumanizeToken(key));
    }

    private void DrawChooserTooltip(CanvasItem canvas, float offsetY)
    {
        _chooserLastTooltipRect = new Rect2();
        _chooserLastTooltipWarningKey = string.Empty;
        _chooserLastTooltipWarningText = string.Empty;
        if (_chooserUiPhase != ChooserUiPhase.Interactive || _paused || _chooserReselectActive ||
            !string.IsNullOrEmpty(_chooserWarningKey) || _chooserImitaterDialogOpen)
            return;
        var pointer = _chooserPointer;
        // r107: the 16:9 visible span includes the left bank band (content x -O..0).
        if (!WsSpan().HasPoint(pointer))
            return;
        // SeedChooserScreen::ShowToolTip: the seed tooltip is hidden while packets fly.
        if (_chooserSeedsInFlight <= 0)
        {
            var seed = ChooserSeedHitTest(pointer);
            if (seed != null)
            {
                DrawChooserSeedTooltip(canvas, seed, offsetY);
                return;
            }
        }
        // Board::UpdateToolTip SCENE_LEVEL_INTRO + mSeedChoosing: preview zombies own the
        // shared ToolTipWidget. It exists only in the interactive chooser (not battle, not
        // pause/dialog) and is clamped to the 400 px preview strip right of the panel.
        var zombie = ChooserPreviewZombieAt(pointer);
        if (zombie != null)
            DrawChooserZombieTooltip(canvas, zombie);
    }

    private Actor? ChooserPreviewZombieAt(Vector2 pointer)
    {
        if (_runtime == null || _runtime.Phase != LevelPhase.Chooser || !IsChooserInteractive)
            return null;
        Actor? hit = null;
        float bestActorY = 0f;
        var camera = StageCameraX;
        // R100 R10-DATA-01: source ZombieHitTest (Board.cpp:3043-3064) picks the hit zombie
        // with the greatest mY (strict >; ties preserve the earlier preview spawn order), not
        // the last drawn child. Per-type rect: BUNGEE uses -20,22,110x94 + live altitude.
        foreach (var actor in ActivePreviewActors())
        {
            if (actor == null || !GodotObject.IsInstanceValid(actor) || !actor.State.IsZombie || !actor.State.IsAlive)
                continue;
            var state = actor.State;
            var isBungee = state.Definition.LegacyIndex == SeedChooserLayout.PreviewZombieBungeeLegacyIndex;
            var (x, y, width, height) = SeedChooserLayout.PreviewZombieScreenRect(state.X, state.Y, camera, isBungee, state.Altitude);
            if (pointer.X >= x && pointer.X < x + width && pointer.Y >= y && pointer.Y < y + height &&
                SeedChooserLayout.PreviewZombieHitIsBetter(state.Y, bestActorY, hit != null))
            {
                hit = actor;
                bestActorY = state.Y;
            }
        }
        return hit;
    }

    /// <summary>r92: the data-driven equivalent of the source's preview-type filter
    /// (SeedChooserScreen.cpp:1027 excludes REDEYE_GARGANTUAR, legacyIndex 32, which has no
    /// almanac window). AlmanacCatalog holds the 26 windows 0..25; an unlisted zombie is neither
    /// clickable nor given the [CLICK_TO_VIEW] label, so ShowZombie always lands on a real entry.</summary>
    private static bool ChooserZombieHasAlmanacEntry(Actor actor) =>
        actor.State.IsZombie && AlmanacCatalog.Embedded.GetZombie(actor.State.Definition.LegacyIndex) != null;

    /// <summary>r92: Board::mSeedBank->ContainsPoint for the chooser (SeedBank::Draw rect:
    /// x=SeedBankOffsetX, y=0, 446 + BankExtraWidth(required) wide, 87 high).</summary>
    private Rect2 ChooserSeedBankRect()
    {
        var required = RequiredChooserCount();
        // r107/r108: the bank rect follows the same left-edge anchor as the drawing / seed hitboxes.
        return new Rect2(ChooserAnchorX(SeedChooserLayout.SeedBankOffsetX), 0f,
            Math.Max(446f, 446f + SeedChooserLayout.BankExtraWidth(required)), 87f);
    }

    /// <summary>r92: Imitater GameButton rect (464,515,50x70) riding the panel offset; the source
    /// tests this button before the preview-zombie branch, so its clicks must not open the Almanac.</summary>
    private Rect2 ChooserImitaterRect() =>
        ChooserRectToScene(SeedChooserLayout.ImitaterButton, ChooserPanelOffsetY());

    private void DrawChooserSeedTooltip(CanvasItem canvas, ChooserSeed seed, float offsetY)
    {
        // 1051 SeedChooserScreen::ShowToolTip 921-925: the chosen Imitater seed tooltip is
        // Plant::GetNameString(IMITATER, mImitaterType) ("<Imitater> <target>") with
        // Plant::GetToolTip(mImitaterType); every other seed uses its own name/tooltip.
        // The unselected Imitater button (state InChooser, no target) keeps the plain
        // GetNameString(IMITATER) + Imitater tooltip branch (lines 872-879).
        var title = CardDisplayName(seed.SeedId);
        var body = ChooserTooltipBody(seed);
        if (seed.SeedIndex == SeedChooserLayout.ImitaterSeedIndex &&
            !string.IsNullOrWhiteSpace(seed.ImitaterTargetId))
        {
            var target = _chooserSeeds.FirstOrDefault(s =>
                string.Equals(s.SeedId, seed.ImitaterTargetId, StringComparison.OrdinalIgnoreCase));
            if (target is not null)
            {
                title = (CardDisplayName("IMITATER") + " " + CardDisplayName(target.SeedId)).Trim();
                body = ChooserTooltipBody(target);
            }
        }
        if (string.IsNullOrWhiteSpace(title) && string.IsNullOrWhiteSpace(body))
            return;
        var bodyFont = ChooserTooltipBodyFont();
        var titleFont = ChooserTooltipTitleFont(bodyFont);
        if (bodyFont == null || titleFont == null)
            return;
        // W5 M2 SeedChooserScreen::ShowToolTip 882-909: Dave-picked > nocturnal > generic.
        var recFlags = SeedChooserAdvisor.NotRecommendedToPick(_runtime.Definition, seed.SeedId, _chooserSelection);
        // ShowToolTip 893-896: SeedNotAllowedToPick takes priority over the recommendation
        // warnings and shows NOT_ALLOWED_ON_THIS_LEVEL.
        var warningKey = seed.NotAllowed
            ? "NOT_ALLOWED_ON_THIS_LEVEL"
            : SeedChooserAdvisor.TooltipWarningKey(recFlags, seed.CrazyDavePicked);
        _chooserLastTooltipWarningKey = warningKey;
        var warning = warningKey.Length > 0 ? _loc.Text(warningKey, string.Empty).TrimEnd() : string.Empty;
        _chooserLastTooltipWarningText = warning;
        var cnV2 = _loc.IsChinese;
        var warningWidth = warning.Length > 0 ? ChooserTooltipLayoutAdvance(bodyFont, warning, cnV2, false) : 0f;
        // ToolTipWidget::CalculateSize (local FUN_0051a710): wrap width comes from the TITLE
        // and warning only (min 100), using per-char PICO129 advances with the original
        // break rule (FUN_0051a530); the box then grows to the widest wrapped line + 10.
        // CN_V2: body/warning 12px cell_w, title layout 14px CJK/7px space, ascents 12/11.
        var titleWidth = title.Length > 0 ? ChooserTooltipLayoutAdvance(titleFont, title, cnV2, true) : 0f;
        var wrapWidth = SeedChooserLayout.TooltipWrapWidth(titleWidth, warningWidth);
        var lines = body.Length > 0
            ? _loc.IsChinese
                // CN V2 GetLines breaks only at spaces/newlines (see WrapTooltipLinesCnv2):
                // Cherry Bomb has no space so it stays one line; "...伤害, 同时..." breaks
                // after the comma-space. The old UTF-8 CJK auto-break cut every ~8 chars.
                ? SeedChooserLayout.WrapTooltipLinesCnv2(body, wrapWidth, ch => ChooserTooltipLayoutAdvance(bodyFont, ch.ToString(), cnV2, false))
                : SeedChooserLayout.WrapTooltipLines(body, wrapWidth, ch => bodyFont.Measure(ch.ToString(), 1f))
            : new List<string>();
        var lineWidths = new List<float>(lines.Count);
        foreach (var line in lines)
            lineWidths.Add(ChooserTooltipLayoutAdvance(bodyFont, line, cnV2, false));
        var width = SeedChooserLayout.TooltipBoxWidth(titleWidth, lineWidths, warningWidth);
        var titleAscent = cnV2 ? CnV2TooltipTitleAscent : ChooserTooltipAscent(titleFont);
        var bodyAscent = cnV2 ? CnV2TooltipBodyAscent : ChooserTooltipAscent(bodyFont);
        var height = SeedChooserLayout.TooltipBoxHeight(titleAscent,
            bodyAscent, title.Length > 0, lines.Count, warning.Length > 0);
        // r107: keep the tooltip inside the full visible 16:9 span, not the old centred 800
        // (banked packets now sit at content x -O..; 4:3 gives minX=0/maxX=800-width as before).
        var minX = -WsOffsetX;
        var maxX = Math.Max(minX, ReferenceWidth + WsOffsetX - width);
        // ToolTipWidget mX = (SEED_PACKET_WIDTH - mWidth)/2 + aSeedX: integer division
        // (reference chooser Sunflower tooltip: (50-106)/2 = -28 at seedX=75 -> 47).
        var anchorX = seed.X + MathF.Truncate((SeedPacketWidth - width) * 0.5f);
        var x = Mathf.Clamp(anchorX, minX, maxX);
        // ToolTipWidget::Draw clamps y to [0, maxBottom(600)-height]; bottom-row packets (5-row
        // row4 y=420, 6-row row5 y=473) would otherwise push a tall tooltip below the 600 px screen.
        var y = Mathf.Clamp(seed.Y + SeedPacketHeight + offsetY, 0f, Mathf.Max(0f, ReferenceHeight - height));
        DrawChooserTooltipCard(canvas, x, y, width, height, title, titleFont, lines, bodyFont, warning,
            cnV2Tooltip: cnV2);
    }

    private void DrawChooserZombieTooltip(CanvasItem canvas, Actor actor)
    {
        var bodyFont = ChooserTooltipBodyFont();
        var titleFont = ChooserTooltipTitleFont(bodyFont);
        if (titleFont == null)
            return;
        var title = ChooserZombieDisplayName(actor);
        if (string.IsNullOrWhiteSpace(title))
            return;
        var cnV2 = _loc.IsChinese;
        var titleWidth = ChooserTooltipLayoutAdvance(titleFont, title, cnV2, true);
        // r92 Board::UpdateToolTip 3260-3267: while CanShowAlmanac() and the preview type has an
        // Almanac window the shared ToolTipWidget gets label [CLICK_TO_VIEW] (PICO129 body face),
        // measured and laid out by the same ToolTipWidget::CalculateSize rules as seed tooltips.
        List<string>? lines = null;
        var lineWidths = new List<float>();
        var bodyAscent = 0f;
        if (_chooserAlmanacUnlocked && ChooserZombieHasAlmanacEntry(actor) && bodyFont != null)
        {
            var label = _loc.Text("CLICK_TO_VIEW", "click to view");
            if (!string.IsNullOrEmpty(label))
            {
                var labelWrapWidth = SeedChooserLayout.TooltipWrapWidth(titleWidth);
                lines = _loc.IsChinese
                    ? SeedChooserLayout.WrapTooltipLinesCnv2(label, labelWrapWidth,
                        ch => ChooserTooltipLayoutAdvance(bodyFont, ch.ToString(), cnV2, false))
                    : SeedChooserLayout.WrapTooltipLines(label, labelWrapWidth,
                        ch => bodyFont.Measure(ch.ToString(), 1f));
                foreach (var line in lines)
                    lineWidths.Add(ChooserTooltipLayoutAdvance(bodyFont, line, cnV2, false));
                bodyAscent = cnV2 ? CnV2TooltipBodyAscent : ChooserTooltipAscent(bodyFont);
            }
        }
        var width = SeedChooserLayout.TooltipBoxWidth(titleWidth, lineWidths);
        var height = SeedChooserLayout.TooltipBoxHeight(
            cnV2 ? CnV2TooltipTitleAscent : ChooserTooltipAscent(titleFont), bodyAscent, true, lines?.Count ?? 0);
        // R100 R10-DATA-02: Board.cpp:3270-3276 + ToolTipWidget::Draw. Anchor x from the real
        // per-type rect centre+5; normal top=rect.bottom-10, BUNGEE overrides top to zombie.mY
        // (actorY, NOT rect top155 for the seed). Tooltip box WIDTH remains CalculateSize(100).
        var state = actor.State;
        var isBungee = state.Definition.LegacyIndex == SeedChooserLayout.PreviewZombieBungeeLegacyIndex;
        var (anchorCenterX, anchorTopY) = SeedChooserLayout.PreviewZombieTooltipAnchor(
            state.X, state.Y, StageCameraX, isBungee, state.Altitude);
        // mMinLeft=465 keeps the box out of the seed panel; mMaxBottom = 600 when neither the
        // Almanac nor Store button is drawn, 570 while the buttons own the bottom band, and 503
        // above the Imitater button band when that button is shown.
        // r108: the value is a left-anchored chooser column too, so translate both thresholds by -O.
        var minLeft = ChooserAnchorX(SeedChooserLayout.PreviewZombieTooltipMaxLeft);
        // r107: the street-preview strip continues to the right edge of the visible span.
        var maxRight = Math.Max(minLeft, ReferenceWidth + WsOffsetX - width);
        var x = Mathf.Clamp(anchorCenterX - width * 0.5f, minLeft, maxRight);
        var maxBottom = _chooserAlmanacUnlocked ? 570f : (float)ReferenceHeight;
        if (_chooserHasImitater && x < ChooserAnchorX(524f))
            maxBottom = 503f;
        var y = Mathf.Clamp(anchorTopY, 0f, Math.Max(0f, maxBottom - height));
        DrawChooserTooltipCard(canvas, x, y, width, height, title, titleFont, lines, bodyFont,
            cnV2Tooltip: cnV2);
    }

    private void DrawChooserTooltipCard(CanvasItem canvas, float x, float y, float width, float height,
        string title, MenuFont? titleFont, List<string>? lines, MenuFont? bodyFont, string warning = "",
        bool flashWarning = true, bool cnV2Tooltip = false)
    {
        var rect = new Rect2(x, y, width, height);
        canvas.DrawRect(rect, new Color(1f, 1f, 200f / 255f));
        // ToolTipWidget::Draw paints the 1px black ring on the outer pixel ring of the layout
        // rect (reference: yellow starts x+1/y+1, black at x..x+w-1/y..y+h-1). Explicit 1px
        // filled strips reproduce this exactly; an unfilled DrawRect leaves a grey AA halo
        // above the top border (reference ls_im_hover_pea.png row y-1 is untouched).
        canvas.DrawRect(new Rect2(x, y, width, 1f), Colors.Black);
        canvas.DrawRect(new Rect2(x, y + height - 1f, width, 1f), Colors.Black);
        canvas.DrawRect(new Rect2(x, y, 1f, height), Colors.Black);
        canvas.DrawRect(new Rect2(x + width - 1f, y, 1f, height), Colors.Black);
        // ToolTipWidget::Draw: aPosY = top+1; title baseline = aPosY + titleAscent; then
        // aPosY += titleAscent+2; each body line baseline = aPosY + bodyAscent and advances
        // bodyAscent+2. Text is centered by advance width (integer division), not ink bounds.
        // CN_V2: title ascent 11 (Pix118Bold CN_V2) / body+warnings 12 (Pico129 CN_V2), glyphs
        // drawn via gdi42 cell_w (xadvance-1); EN keeps the existing 9/10 BMFont metrics.
        var cnV2 = cnV2Tooltip && _loc.IsChinese;
        var titleAscent = titleFont != null
            ? (cnV2 ? CnV2TooltipTitleAscent : ChooserTooltipAscent(titleFont)) : 0f;
        var bodyAscent = bodyFont != null
            ? (cnV2 ? CnV2TooltipBodyAscent : ChooserTooltipAscent(bodyFont)) : 0f;
        var penY = y + 1f;
        if (title.Length > 0 && titleFont != null)
        {
            if (cnV2) DrawChooserTooltipLineCnV2(canvas, titleFont, title, x, width, penY + titleAscent, true);
            else DrawChooserTooltipLine(canvas, titleFont, title, x, width, penY + titleAscent);
            penY += titleAscent + SeedChooserLayout.TooltipLineSpacing;
        }
        if (!string.IsNullOrEmpty(warning) && bodyFont != null)
        {
            // ToolTipWidget::Draw 212-229: PICO129 warning, centred, red; FlashWarning flips it black
            // while the 70-update counter has counter%20<10 (ToolTipWidget.h:58-59).
            var warningAscent = bodyAscent;
            var warningColor = flashWarning && _chooserTooltipWarningFlashCounter > 0 &&
                _chooserTooltipWarningFlashCounter % 20 < 10
                ? Colors.Black : new Color(1f, 0f, 0f);
            _chooserLastTooltipWarningColor = warningColor;
            if (cnV2) DrawChooserTooltipLineCnV2(canvas, bodyFont, warning, x, width, penY + warningAscent, false, warningColor);
            else DrawChooserTooltipLine(canvas, bodyFont, warning, x, width, penY + warningAscent, warningColor);
            penY += warningAscent + SeedChooserLayout.TooltipLineSpacing;
        }
        if (lines != null && bodyFont != null)
        {
            for (var i = 0; i < lines.Count; i++)
            {
                if (lines[i].Length > 0)
                {
                    if (cnV2) DrawChooserTooltipLineCnV2(canvas, bodyFont, lines[i], x, width, penY + bodyAscent, false);
                    else DrawChooserTooltipLine(canvas, bodyFont, lines[i], x, width, penY + bodyAscent);
                }
                penY += bodyAscent + SeedChooserLayout.TooltipLineSpacing;
            }
        }
        _chooserLastTooltipRect = rect;
    }

    private static void DrawChooserTooltipLine(CanvasItem canvas, MenuFont font, string text, float boxX,
        float boxWidth, float baselineY, Color? color = null)
    {
        var advance = font.Measure(text, 1f);
        var bounds = font.InkBounds(text, 1f);
        // DrawString starts at the glyph origin; MenuFont.Draw takes ink-top-left, so shift by
        // InkBounds.Left/Top to land the same advance-centered baseline as ToolTipWidget::Draw.
        var originX = boxX + Mathf.Floor((boxWidth - advance) * 0.5f);
        font.Draw(canvas, text, new Vector2(originX + bounds.Left, baselineY + bounds.Top), 1f, color ?? Colors.Black);
    }
}
