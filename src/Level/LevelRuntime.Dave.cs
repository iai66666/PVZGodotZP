using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Data;

namespace PVZGodotZP.Level;

/// <summary>Original CrazyDaveState values (LawnApp.h): OFF..HANDING_IDLING.</summary>
public enum DavePhase
{
    Off = 0,
    Entering = 1,
    Leaving = 2,
    Idling = 3,
    Talking = 4,
    HandingTalking = 5,
    HandingIdling = 6,
}

/// <summary>Outcome of the modal seed-slot upsell, raised so the scene can persist it.</summary>
public readonly record struct DaveUpgradeResult(
    string OfferId,
    bool Accepted,
    int Cost,
    int CoinsAfter,
    int PurchasesAfter,
    int DeclinesAfter,
    int YesKey,
    int NoKey);

/// <summary>
/// r67 data-driven Crazy Dave intro director + original tutorial state machine (shovel 15..18,
/// More-Sun 9..12) + seed-slot upsell. Pure logic lives in the LevelRuntime 100 Hz clock; no
/// Godot nodes are touched here so SeekTo/silent replay stay deterministic. All level-specific
/// facts come from LevelDefinition.Dave (JSON), never from level ids in code.
/// </summary>
public sealed partial class LevelRuntime
{
    // Original CutScene::StartLevelIntro sets mCrazyDaveTime = 4000 - 1500 = 2500 whenever a
    // dialogue start key was selected. Every cutscene camera/sod/grave/mower/ready/chooser
    // boundary is shifted by that amount in Cutscene::AnimateBoard (aTime... = base + shift).
    private const int DaveTimeShiftTicks = LevelMidlevelCodec.DaveTimeShiftTicks;

    // ---- profile snapshot + selected variant -------------------------------------------
    private LevelDaveDefinition? _daveConfig;
    private DaveScriptVariantDefinition? _daveVariant;
    private bool _daveFeatureEnabled;
    private bool _daveProfileAvailable;
    private bool _daveAdventureFinished;
    private int _daveCoins;
    private int _davePurchases;
    private int _daveDeclines;
    private int _daveShiftTicks;
    private string _davePlayerName = "Player";
    private string _daveEvent = string.Empty;
    private Func<int, string?>? _daveTextOverride;
    // r69: immutable initial decision of this runtime (profile inputs + selected variant id +
    // shift), exported into mid-level snapshots and reused instead of re-selecting from a
    // profile the live run has since changed. Captured/tutorial fields are filled on export.
    private LevelDaveResumeBinding? _daveInitialBinding;
    private string _daveResumeBindingError = string.Empty;

    // ---- script / line state -----------------------------------------------------------
    private int _davePendingStartKey = -1;
    private int _daveMessageIndex = -1;
    private string _daveMessageRaw = string.Empty;
    private DaveLineStyle? _daveStyle;
    private DavePhase _davePhase = DavePhase.Off;
    private string _daveAnim = string.Empty;
    private bool _daveAnimLoop;
    private int _daveAnimTicks;
    private int _daveAnimRateFps = 12;
    private bool _daveSpeech;
    private bool _daveBossGrab;

    // ---- voice / blink (deterministic private streams; never the shared board RNG) ------
    private DaveVoicePicker? _daveVoicePicker;
    private string _daveVoiceFile = string.Empty;
    private int _daveVoiceSerial;
    // r80: a new sentence restarts/blends the Dave body reanim even when the animation name
    // stays the same. The clock counts 100 Hz Dave animation updates so the view steps StartBlend
    // on the simulation tick, not on the render frame rate.
    private int _daveDialogueClipSerial;
    private int _daveAnimationClock;
    // r96: every visible clip start (spoken line, automatic idle, leave) carries the original
    // Reanimation::PlayReanim blend duration and a serial. The view must not infer either from
    // animation-name changes: consecutive lines may reuse a clip, and idle transitions do not.
    private int _daveClipSerial;
    private int _daveClipBlendTicks;
    private DaveVoiceFamily? _daveVoiceFamily;
    private Mt19937? _daveRng;
    private int _daveBlinkCounter;
    private int _daveBlinkTicks = -1;

    // ---- article/advice display state --------------------------------------------------
    private string _daveAdviceKey = string.Empty;
    private int _daveAdviceRemaining;
    private int _daveAdviceTotal;
    private int _daveAdviceSerial;
    private DaveAdviceBandStyle _daveAdviceBandStyle = DaveAdviceBandStyle.HintStay;

    // ---- tutorials ---------------------------------------------------------------------
    private DaveShovelTutorialDefinition? _daveShovel;
    private DaveMoreSunDefinition? _daveMoreSun;
    private int _daveTutorialState;
    private int _daveTutorialTimer;
    private bool _daveMoreSunAdvice5Shown;
    private int _daveMoreSunArrowTicks;
    private static bool _moreSunShownThisProcess;

    // ---- upsell modal ------------------------------------------------------------------
    private DaveUpgradeOfferDefinition? _daveOffer;
    private bool _daveOfferPending;
    private int _daveOfferSerial;

    /// <summary>Raised when a YES/NO is resolved (scene persists wallet/Purchases/declines).</summary>
    public event Action<DaveUpgradeResult>? DaveUpgradeAnswered;

    // ---- public runtime surface used by LevelScene / probes -----------------------------
    public bool DaveAvailable => _daveFeatureEnabled;
    public bool DaveProfileAvailable => _daveProfileAvailable;
    public bool DaveScriptActive => _daveVariant != null;
    public int DaveShiftTicks => _daveShiftTicks;
    public int DaveCoins => _daveCoins;
    public int DavePurchases => _davePurchases;
    public int DaveDeclines => _daveDeclines;
    public DavePhase DavePhase => _davePhase;
    public bool DaveVisible => _davePhase != DavePhase.Off;
    public bool DaveDialogueActive => _daveMessageIndex >= 0;
    public int DaveMessageIndex => _daveMessageIndex;
    public string DaveMessageRaw => _daveMessageRaw;
    public string DaveAnimation => _daveAnim;
    public bool DaveAnimationLoop => _daveAnimLoop;
    public bool DaveSpeechAnimation => _daveSpeech;
    public string DaveVoiceFile => _daveVoiceFile;
    /// <summary>v1.0.14: final-boss adventure dialogue ended with the same CrazyDave reanim
    /// overridden to anim_grab@18fps; zombie hands lift Dave away. Completion is Off.</summary>
    public bool DaveBossGrab => _daveBossGrab;
    public int DaveVoiceSerial => _daveVoiceSerial;
    public int DaveDialogueClipSerial => _daveDialogueClipSerial;
    public int DaveAnimationClock => _daveAnimationClock;
    public int DaveClipSerial => _daveClipSerial;
    public int DaveClipBlendTicks => _daveClipBlendTicks;
    public int DaveAnimationTicks => _daveAnimTicks;
    public DaveVoiceFamily? DaveVoiceFamily => _daveVoiceFamily;
    public bool DaveBlinkActive => _daveBlinkTicks >= 0;
    public int DaveBlinkTicks => _daveBlinkTicks;
    public string DaveVariantId => _daveVariant?.Id ?? string.Empty;
    public string DaveEvent => _daveEvent;
    public int DaveTutorialState => _daveTutorialState;
    public int DaveTutorialTimer => _daveTutorialTimer;
    public string DaveAdviceKey => _daveAdviceRemaining > 0 ? _daveAdviceKey : string.Empty;
    public int DaveAdviceRemainingTicks => Math.Max(0, _daveAdviceRemaining);
    public int DaveAdviceTotalTicks => _daveAdviceTotal;
    public int DaveAdviceSerial => _daveAdviceSerial;
    /// <summary>Original MessageStyle geometry for the active advice key (set at DaveShowAdvice).</summary>
    public DaveAdviceBandStyle DaveAdviceBandStyle => _daveAdviceBandStyle;
    public bool DaveOfferPending => _daveOfferPending;
    public DaveUpgradeOfferDefinition? DavePendingOffer => _daveOfferPending ? _daveOffer : null;
    public int DaveOfferSerial => _daveOfferSerial;
    public bool DaveMoreSunArrowVisible => _daveMoreSun is { Enabled: true } && _daveTutorialState == 9;
    public int DaveMoreSunArrowTicks => _daveMoreSunArrowTicks;
    public bool DaveMoreSunArrowAvailable => MoreSunArrowSlotValid;
    public int DaveMoreSunSlotIndex => _daveMoreSun?.SlotIndex ?? 1;
    public string DaveMoreSunArrowTexture => _daveMoreSun?.ArrowTexture ?? "DownArrow.png";
    public int DaveStartingPurchases { get; private set; }
    public int DaveStartingCoins { get; private set; }
    public static bool MoreSunAdviceShownThisProcess => _moreSunShownThisProcess;
    /// <summary>Test isolation: original gShownMoreSunTutorial is a process-global byte.</summary>
    public static void DevResetMoreSunAdviceOnce() => _moreSunShownThisProcess = false;

    /// <summary>
    /// CutScene::Update freeze condition: mSeedChoosing || mCrazyDaveMessageIndex != -1 ||
    /// IsInShovelTutorial(). The modal blocks inside the same update (mMessageIndex kept).
    /// </summary>
    public bool DaveTimelineFrozen =>
        _daveMessageIndex >= 0 || _daveOfferPending || DaveShovelTutorialActive;

    public bool DaveShovelTutorialActive =>
        _daveShovel is { } shovel &&
        (_daveTutorialState == shovel.PickupState || _daveTutorialState == shovel.DigState ||
         _daveTutorialState == shovel.KeepDiggingState);

    public bool DaveShovelTutorialOwnsShovel => _daveShovel is { } shovel && _daveTutorialState == shovel.PickupState;
    public bool DaveShovelPickupState => _daveShovel is { } s && _daveTutorialState == s.PickupState;
    public bool DaveShovelDigState => _daveShovel is { } s && _daveTutorialState == s.DigState;
    public bool DaveShovelKeepDigState => _daveShovel is { } s && _daveTutorialState == s.KeepDiggingState;
    public bool DaveShovelCompletedState => _daveShovel is { } s && _daveTutorialState == s.CompletedState;

    /// <summary>Whether Esc / pause is meaningful during this intro (Dave/tutorial present).</summary>
    public bool DaveCanPause => Phase == LevelPhase.Intro && _daveFeatureEnabled &&
        (_davePhase != DavePhase.Off || _daveMessageIndex >= 0 || DaveShovelTutorialActive);

    /// <summary>Original CutScene::IsShowingCrazyDave(): intro + Dave still inside his entry window.</summary>
    public bool DaveShowing => Phase == LevelPhase.Intro && _daveFeatureEnabled;

    /// <summary>CutScene timeline minus mCrazyDaveTime for camera/chooser base-tick tracks.</summary>
    public int EffectiveCutsceneTick => Math.Max(0, TimelineTick - _daveShiftTicks);

    /// <summary>
    /// CutScene::AnimateBoard: at mCutsceneTime == 4000 (TimeEarlyDaveLeaveEnd) a non-scrolling
    /// cutscene with mCrazyDaveTime &gt; 0 jumps straight to 6000 + mCrazyDaveTime (8500).
    /// </summary>
    private void ApplyDaveTimelineJump()
    {
        if (!_daveFeatureEnabled || !_daveScriptActiveAtStart || _daveConfig is not { NonScrollingCutscene: true })
            return;
        if (TimelineTick == DaveRules.EarlyLeaveEndTick)
        {
            TimelineTick = 6000 + _daveShiftTicks;
            GD.Print($"LEVEL dave non-scrolling jump tick=4000 -> {TimelineTick}");
        }
    }

    /// <summary>Per-Battle-Step advice timer + More-Sun Advice state machine.</summary>
    private void DaveOnBattleStep()
    {
        if (!_daveProfileAvailable)
            return;
        // r141: 4-5 ScaryPotter stage-clear Dave is driven in Battle (Challenge::AdvanceCrazyDaveDialog).
        // Reuse the same anim/leave clock; Off returns immediately for all other levels.
        if (_davePhase != DavePhase.Off)
            DaveAdvanceAnimationTick();
        DaveAdvanceAdviceTick();
    }

    /// <summary>Override string resolver for headless tests (default: LevelLocalization).</summary>
    public void DaveSetTextResolver(Func<int, string?>? resolver) => _daveTextOverride = resolver;

    private bool TryGetDaveRaw(int index, out string raw)
    {
        raw = string.Empty;
        string? value = null;
        if (_daveTextOverride != null)
            value = _daveTextOverride(index);
        else if (Assets.Localization.TryCrazyDaveText(index, out var loc))
            value = loc;
        if (string.IsNullOrEmpty(value))
            return false;
        raw = value;
        return true;
    }

    private void InitializeDave(SeedChooserProfile? chooserProfile, string playerName,
        LevelDaveResumeBinding? resumeBinding = null)
    {
        _daveConfig = Definition.Dave;
        _daveProfileAvailable = chooserProfile != null;
        _daveAdventureFinished = chooserProfile?.AdventureFinished == true;
        _daveCoins = chooserProfile?.Coins ?? 0;
        _davePurchases = chooserProfile?.Purchases ?? 0;
        _daveDeclines = chooserProfile?.DidntPurchasePacketUpgrade ?? 0;
        DaveStartingPurchases = _davePurchases;
        DaveStartingCoins = _daveCoins;
        _davePlayerName = string.IsNullOrWhiteSpace(playerName) ? "Player" : playerName;
        _daveFeatureEnabled = _daveConfig != null && !_daveConfig.IsEmpty && _daveProfileAvailable;
        _daveBossGrab = false;
        _daveVoicePicker = new DaveVoicePicker(unchecked(_seed ^ 0x564F4943u));
        _daveRng = new Mt19937(unchecked(_seed ^ 0x0DA7E123u));
        _daveTutorialState = 0;
        _daveTutorialTimer = 0;
        _daveShovel = _daveConfig?.ShovelTutorial;
        _daveMoreSun = _daveConfig?.MoreSun;
        _daveVariant = null;
        _davePendingStartKey = -1;
        _daveMessageIndex = -1;
        _daveMessageRaw = string.Empty;
        _daveStyle = null;
        _davePhase = DavePhase.Off;
        _daveAnim = string.Empty;
        _daveAnimTicks = 0;
        _daveShiftTicks = 0;
        _daveEvent = string.Empty;
        _daveAdviceKey = string.Empty;
        _daveAdviceRemaining = 0;
        _daveAdviceTotal = 0;
        _daveAdviceBandStyle = DaveAdviceBandStyle.HintStay;
        _daveOffer = null;
        _daveOfferPending = false;
        _daveBlinkTicks = -1;
        _daveBlinkCounter = 600;
        _daveMoreSunAdvice5Shown = false;
        _daveVoiceFile = string.Empty;
        _daveVoiceFamily = null;
        _daveDialogueClipSerial = 0;
        _daveAnimationClock = 0;
        _daveClipSerial = 0;
        _daveClipBlendTicks = 0;
        _daveInitialBinding = null;
        _daveResumeBindingError = string.Empty;
        if (resumeBinding != null)
        {
            // r69 replay: bind the script that the captured run selected when it started.
            // Do not consult the current live profile's Dave predicates here: the live run's
            // own YES/NO already changed them and the fresh profile no longer describes the
            // captured script. A malformed binding is remembered and ReplayMidlevelSnapshot
            // rejects it before touching the board.
            if (!TryBindDaveResumeState(resumeBinding, out var bindingError))
                _daveResumeBindingError = bindingError;
            return;
        }
        if (!_daveFeatureEnabled)
            return;
        var selected = SelectDaveVariant();
        _daveScriptActiveAtStart = selected != null;
        if (selected != null)
        {
            ActivateDaveVariant(selected);
            _daveInitialBinding = BuildInitialDaveResumeBinding(selected.Id);
        }
    }

    /// <summary>r69: initialize Dave from the snapshot's captured decision instead of the live profile.</summary>
    private bool TryBindDaveResumeState(LevelDaveResumeBinding binding, out string error)
    {
        error = string.Empty;
        if (_daveConfig == null || _daveConfig.IsEmpty)
        {
            error = "level has no Dave configuration";
            return false;
        }
        if (!binding.ProfileAvailable)
        {
            error = "snapshot Dave binding has no profile decision";
            return false;
        }
        var initial = _daveConfig.Variants.FirstOrDefault(variant =>
            string.Equals(variant.Id, binding.InitialVariantId, StringComparison.Ordinal));
        if (initial == null)
        {
            error = "initial Dave variant '" + binding.InitialVariantId + "' not found in level data";
            return false;
        }
        if (!_daveConfig.Variants.Any(variant =>
                string.Equals(variant.Id, binding.CapturedVariantId, StringComparison.Ordinal)))
        {
            error = "captured Dave variant '" + binding.CapturedVariantId + "' not found in level data";
            return false;
        }
        var expectedShiftTicks = DaveTimeShiftTicks + BossDaveExtraTicks;
        if (binding.InitialShiftTicks != expectedShiftTicks)
        {
            error = "initial Dave shift " + binding.InitialShiftTicks + " != " + expectedShiftTicks;
            return false;
        }
        if (binding.InitialCoins < 0 || binding.InitialPurchases < 0 || binding.InitialDeclines < 0 ||
            binding.CapturedCoins < 0 || binding.CapturedPurchases < 0 || binding.CapturedDeclines < 0 ||
            binding.CapturedTutorialState < 0)
        {
            error = "negative Dave binding counter/state";
            return false;
        }
        // Restore the starting condition inputs (used by token substitution and by any later
        // AfterEvent reselection, e.g. 1-5 shovel completion -> shovel-resume).
        _daveProfileAvailable = true;
        _daveAdventureFinished = binding.AdventureFinished;
        _daveCoins = binding.InitialCoins;
        _davePurchases = binding.InitialPurchases;
        _daveDeclines = binding.InitialDeclines;
        DaveStartingPurchases = _davePurchases;
        DaveStartingCoins = _daveCoins;
        _daveFeatureEnabled = true;
        // Select by immutable variant id, never by re-evaluating When against the current profile.
        ActivateDaveVariant(initial);
        _daveScriptActiveAtStart = true;
        if (_daveShiftTicks != binding.InitialShiftTicks)
        {
            error = "bound Dave variant shift " + _daveShiftTicks + " != captured " + binding.InitialShiftTicks;
            return false;
        }
        _daveInitialBinding = BuildInitialDaveResumeBinding(initial.Id);
        return true;
    }

    /// <summary>r69: initial half of the snapshot binding, taken before any in-run answer changes the counters.</summary>
    private LevelDaveResumeBinding BuildInitialDaveResumeBinding(string initialVariantId) => new()
    {
        ProfileAvailable = _daveProfileAvailable,
        AdventureFinished = _daveAdventureFinished,
        InitialCoins = DaveStartingCoins,
        InitialPurchases = DaveStartingPurchases,
        InitialDeclines = _daveDeclines,
        InitialVariantId = initialVariantId,
        InitialShiftTicks = _daveShiftTicks,
    };

    /// <summary>r69: full snapshot binding (initial decision + capture-time script/tutorial state).</summary>
    private LevelDaveResumeBinding? ExportDaveResumeBinding()
    {
        if (_daveInitialBinding == null)
            return null;
        var binding = _daveInitialBinding.Clone();
        binding.CapturedVariantId = _daveVariant?.Id ?? string.Empty;
        binding.CapturedEvent = _daveEvent;
        binding.CapturedTutorialState = _daveTutorialState;
        binding.CapturedCoins = _daveCoins;
        binding.CapturedPurchases = _davePurchases;
        binding.CapturedDeclines = _daveDeclines;
        return binding;
    }

    /// <summary>r69: empty when the replayed Dave state equals the captured script/tutorial decision state.</summary>
    private string DescribeDaveReplayMismatch(LevelDaveResumeBinding binding)
    {
        var now = "variant=" + (_daveVariant?.Id ?? string.Empty) + " event='" + _daveEvent + "' tutorial=" +
                  _daveTutorialState + " coins=" + _daveCoins + " purchases=" + _davePurchases + " declines=" +
                  _daveDeclines + " shift=" + _daveShiftTicks + " scriptActiveAtStart=" + _daveScriptActiveAtStart +
                  " offerPending=" + _daveOfferPending + " message=" + _daveMessageIndex;
        var expected = "variant=" + binding.CapturedVariantId + " event='" + binding.CapturedEvent + "' tutorial=" +
                       binding.CapturedTutorialState + " coins=" + binding.CapturedCoins + " purchases=" +
                       binding.CapturedPurchases + " declines=" + binding.CapturedDeclines + " shift=" +
                       binding.InitialShiftTicks + " scriptActiveAtStart=True offerPending=False message=-1";
        var equal = string.Equals(_daveVariant?.Id ?? string.Empty, binding.CapturedVariantId, StringComparison.Ordinal) &&
                    string.Equals(_daveEvent, binding.CapturedEvent, StringComparison.Ordinal) &&
                    _daveTutorialState == binding.CapturedTutorialState &&
                    _daveCoins == binding.CapturedCoins && _davePurchases == binding.CapturedPurchases &&
                    _daveDeclines == binding.CapturedDeclines && _daveShiftTicks == binding.InitialShiftTicks &&
                    _daveScriptActiveAtStart && !_daveOfferPending && _daveMessageIndex < 0 &&
                    _daveProfileAvailable;
        return equal ? string.Empty : "got " + now + " expected " + expected;
    }

    private bool DaveConditionsMatch(DaveConditionsDefinition? when)
    {
        if (when == null)
            return true;
        if (when.FirstAdventure is { } first && first != !_daveAdventureFinished)
            return false;
        if (when.PurchasesEquals is { } purchases && purchases != _davePurchases)
            return false;
        if (when.MinCoins is { } minCoins && _daveCoins < minCoins)
            return false;
        if (when.MaxDeclines is { } maxDeclines && _daveDeclines > maxDeclines)
            return false;
        if (!string.IsNullOrEmpty(when.AfterEvent) && !string.Equals(when.AfterEvent, _daveEvent, StringComparison.Ordinal))
            return false;
        return true;
    }

    private DaveScriptVariantDefinition? SelectDaveVariant()
    {
        if (_daveConfig == null)
            return null;
        foreach (var variant in _daveConfig.Variants)
        {
            if (DaveConditionsMatch(variant.When))
                return variant;
        }
        return null;
    }

    private void ActivateDaveVariant(DaveScriptVariantDefinition variant)
    {
        _daveVariant = variant;
        _davePendingStartKey = variant.StartKey;
        if (_daveShiftTicks == 0)
            // R165 B3 CutScene 828-834: final boss adventure adds 4000 to mCrazyDaveTime.
            _daveShiftTicks = DaveTimeShiftTicks + BossDaveExtraTicks;
        ExecuteDaveActions(variant.OnStart, null);
        SpawnDavePreseed(variant);
        GD.Print($"LEVEL dave variant={variant.Id} startKey={variant.StartKey} shift={_daveShiftTicks} " +
                 $"profileFirst={( !_daveAdventureFinished ? 1 : 0 )} purchases={_davePurchases} coins={_daveCoins} declines={_daveDeclines}");
    }

    private void SpawnDavePreseed(DaveScriptVariantDefinition variant)
    {
        if (variant.Preseed.Count == 0)
            return;
        foreach (var plant in variant.Preseed)
        {
            try
            {
                var def = Data.GetPlant(plant.SeedId);
                if (!Bridge.TryGetActorIdForSeed(def.SeedIndex, out var actorId))
                {
                    GD.PushWarning($"LEVEL dave preseed: no actor for seed={plant.SeedId}");
                    continue;
                }
                var x = BoardGeometry.GridToPixelX(plant.Column);
                var y = BoardGeometry.GridToPixelY(0, plant.Row, Plan.Terrain);
                var handle = Bridge.Spawn(new ActorSpawnRequest(actorId, x, y, plant.Row, true, false,
                    string.Empty, Array.Empty<string>()));
                if (handle.Id != 0)
                {
                    _plantHandles.Add(handle);
                    GD.Print($"LEVEL dave preseed {plant.SeedId} at=({plant.Column},{plant.Row}) handle={handle.Id}");
                }
            }
            catch (KeyNotFoundException)
            {
                GD.PushWarning($"LEVEL dave preseed unknown seed={plant.SeedId}");
            }
        }
    }

    // ---- music override helpers (StartPreviewMusic / AdvanceAudioTimeline) --------------
    /// <summary>Original make-sure tune when mCrazyDaveTime &gt; 0: Crazy Dave main theme.</summary>
    public bool DaveMusicOverrideActive => _daveFeatureEnabled && _daveScriptActiveAtStart;
    private bool _daveScriptActiveAtStart;
    public string DaveMusicTrack => string.IsNullOrWhiteSpace(_daveConfig?.MusicTrack) ? "crazy_dave" : _daveConfig!.MusicTrack;

    // ---- per-step update (called from Step's LevelPhase.Intro branch) -------------------
    private void DaveOnIntroStep()
    {
        if (!_daveFeatureEnabled)
            return;
        // CutScene::AnimateBoard: t==2000 CrazyDaveEnter; t==2750 CrazyDaveTalkIndex(start).
        if (TimelineTick == DaveRules.EnterTick && _davePhase == DavePhase.Off && _daveMessageIndex < 0 &&
            _davePendingStartKey >= 0)
            DaveEnter();
        if (TimelineTick == DaveRules.TalkTick && _davePendingStartKey >= 0 && _daveMessageIndex < 0 &&
            _davePhase != DavePhase.Off)
        {
            var key = _davePendingStartKey;
            _davePendingStartKey = -1;
            DaveTalkIndex(key);
        }
        DaveAdvanceAnimationTick();
        DaveAdvanceAdviceTick();
    }

    private void DaveEnter()
    {
        _davePhase = DavePhase.Entering;
        _daveMessageIndex = -1;
        _daveMessageRaw = string.Empty;
        _daveStyle = null;
        _daveBlinkTicks = -1;
        _daveBlinkCounter = 400 + (_daveRng?.NextBelow(401) ?? 0);
        DaveStartClip("anim_enter", loop: false, rateFps: 24f, speech: false, blendTicks: 0);
        GD.Print($"LEVEL dave enter tick={TimelineTick}");
    }

    /// <summary>Start a source clip. blendTicks is LawnApp's PlayReanim blend argument:
    /// 50 for every talked line, 20 for automatic return to idle and for leaving, 0 for entering.</summary>
    private void DaveStartClip(string animation, bool loop, float rateFps, bool speech, int blendTicks)
    {
        _daveClipSerial++;
        _daveClipBlendTicks = blendTicks;
        _daveAnim = animation;
        _daveAnimLoop = loop;
        _daveAnimTicks = 0;
        _daveAnimRateFps = Math.Max(1, (int)MathF.Round(rateFps));
        _daveSpeech = speech;
    }

    private int DaveAnimFrameCount(string animation)
    {
        var def = Assets.Reanim("CrazyDave");
        return def?.FindAnimation(animation)?.FrameCount ?? 0;
    }

    /// <summary>Frame cursor for ReanimPlayer.SeekFramePosition; mirrors Reanimation::Update.</summary>
    public float DaveAnimationCursor
    {
        get
        {
            var frames = DaveAnimFrameCount(_daveAnim);
            if (frames <= 1)
                return 0f;
            var elapsed = _daveAnimTicks * 0.01f * _daveAnimRateFps;
            if (_daveAnimLoop)
            {
                var span = frames - 1f;
                return elapsed * (span / frames) % span;
            }
            // Reanimator GetFrameTime uses FrameCount-1 for PLAY_ONCE_AND_HOLD too, so
            // mAnimTime=elapsed/FrameCount maps to elapsed*(FrameCount-1)/FrameCount cursor.
            return Mathf.Min(elapsed * (frames - 1f) / frames, frames - 0.0001f);
        }
    }

    public float DaveBlinkCursor
    {
        get
        {
            var def = Assets.Reanim("CrazyDave");
            var clip = def?.FindAnimation("anim_blink");
            var frames = clip?.FrameCount ?? 6;
            if (!DaveBlinkActive)
                return 0f;
            return Mathf.Min(_daveBlinkTicks * 0.01f * 15f, frames - 0.0001f);
        }
    }

    private void DaveAdvanceAnimationTick()
    {
        if (_davePhase == DavePhase.Off)
            return;
        _daveAnimationClock++;
        _daveAnimTicks++;
        var frames = DaveAnimFrameCount(_daveAnim);
        if (!_daveAnimLoop && frames > 1 && _daveAnimTicks * 0.01f * _daveAnimRateFps >= frames)
        {
            switch (_davePhase)
            {
                case DavePhase.Entering:
                    _davePhase = DavePhase.Idling;
                    DaveStartClip("anim_idle", loop: true, rateFps: 12f, speech: false, blendTicks: 20);
                    break;
                case DavePhase.Talking:
                case DavePhase.HandingIdling:
                    _davePhase = DavePhase.Idling;
                    DaveStartClip("anim_idle", loop: true, rateFps: 12f, speech: false, blendTicks: 20);
                    break;
                case DavePhase.HandingTalking:
                    _davePhase = DavePhase.HandingIdling;
                    DaveStartClip("anim_idle_handing", loop: true, rateFps: 12f, speech: false, blendTicks: 20);
                    break;
                case DavePhase.Leaving:
                    _davePhase = DavePhase.Off;
                    _daveAnim = string.Empty;
                    _daveAnimLoop = false;
                    _daveAnimTicks = 0;
                    _daveSpeech = false;
                    _daveStyle = null;
                    _daveBlinkTicks = -1;
                    _daveBossGrab = false;
                    GD.Print($"LEVEL dave off tick={TimelineTick}");
                    return;
            }
        }
        // UpdateCrazyDave blink: only in IDLING/TALKING/HANDING_TALKING/HANDING_IDLING.
        if (_davePhase is DavePhase.Idling or DavePhase.Talking or DavePhase.HandingTalking or DavePhase.HandingIdling)
        {
            if (_daveBlinkTicks < 0)
            {
                _daveBlinkCounter--;
                if (_daveBlinkCounter <= 0)
                {
                    _daveBlinkCounter = 400 + (_daveRng?.NextBelow(401) ?? 0);
                    _daveBlinkTicks = 0;
                }
            }
            else
            {
                _daveBlinkTicks++;
                if (_daveBlinkTicks >= 40) // 6 frames @ 15 fps = 0.4 s
                    _daveBlinkTicks = -1;
            }
        }
    }

    private void DaveAdvanceAdviceTick()
    {
        if (_daveAdviceRemaining > 0)
        {
            _daveAdviceRemaining--;
            if (_daveAdviceRemaining == 0)
                GD.Print($"LEVEL tutorial advice expired key={_daveAdviceKey}");
        }
        if (Phase != LevelPhase.Battle)
            return;
        UpdateDaveMoreSunTutorial();
    }

    /// <summary>UpdateCrazyDave mouth override, only while idle (IDLING or HANDING_IDLING).</summary>
    public string DaveMouthOverride =>
        _daveStyle != null && _davePhase is DavePhase.Idling or DavePhase.HandingIdling
            ? DaveRules.MouthSymbol(_daveMessageRaw)
            : string.Empty;

    public string DaveHandProp =>
        _daveStyle != null && _davePhase is DavePhase.HandingTalking or DavePhase.HandingIdling
            ? _daveStyle.HandProp
            : string.Empty;

    /// <summary>Enter key: called once the message becomes current (CriticalDaveTalkIndex).</summary>
    private bool DaveTalkIndex(int index)
    {
        if (!SetDaveMessage(index))
        {
            GD.Print($"LEVEL dave missing text key={index}; leaving");
            DaveLeave(musicFade: false);
            return false;
        }
        return true;
    }

    private bool SetDaveMessage(int index)
    {
        if (!TryGetDaveRaw(index, out var rawTemplate))
            return false;
        _daveMessageIndex = index;
        _daveMessageRaw = DaveRules.ResolveTokens(rawTemplate, _davePlayerName, _daveCoins, _davePurchases);
        _daveStyle = DaveRules.Classify(_daveMessageRaw, Assets.Localization.IsChinese);
        _daveVoiceFile = string.Empty;
        _daveVoiceFamily = null;
        if (_daveStyle.Voice is { } family && _daveVoicePicker != null)
        {
            _daveVoiceFamily = family;
            _daveVoiceFile = _daveVoicePicker.Pick(family);
            // {NO_SOUND} has no voice; leaving the serial untouched also avoids stopping/replaying
            // the previous voice (LawnApp::CrazyDaveTalkMessage only restarts sound when doSound).
            _daveVoiceSerial++;
        }
        // LawnApp.cpp:2589: while already TALKING, a {NO_SOUND} line keeps the current clip
        // (no restart, no StartBlend, cursor continues); HANDING_TALKING is not exempt.
        var wasTalking = _davePhase == DavePhase.Talking;
        var restartAnimation = !(_daveStyle.NoSound && wasTalking);
        if (restartAnimation)
        {
            var handing = _daveStyle.HandProp.Length > 0;
            _davePhase = handing ? DavePhase.HandingTalking : DavePhase.Talking;
            // HANDING / SHOW_WALLNUT / SHOW_HAMMER all use anim_talk_handing with REANIM_LOOP.
            var loop = string.Equals(_daveStyle.Animation, "anim_talk_handing", StringComparison.Ordinal);
            DaveStartClip(_daveStyle.Animation, loop, rateFps: 12f, speech: true, blendTicks: 50);
            _daveDialogueClipSerial++;
        }
        GD.Print($"LEVEL dave msg={index} anim={_daveAnim} restart={restartAnimation} loop={_daveAnimLoop} voice={_daveVoiceFile} " +
                 $"hand={_daveStyle.HandProp} mouth={DaveRules.MouthSymbol(_daveMessageRaw)} rawLen={_daveMessageRaw.Length}");
        ExecuteDaveHooks(index, "enter");
        return true;
    }

    private void ExecuteDaveHooks(int key, string trigger)
    {
        if (_daveVariant == null)
            return;
        foreach (var hook in _daveVariant.Hooks)
        {
            if (hook.Key == key && string.Equals(hook.Trigger, trigger, StringComparison.OrdinalIgnoreCase))
                ExecuteDaveActions(hook.Actions, hook);
        }
    }

    private void ExecuteDaveActions(List<string> actions, DaveHookDefinition? hook)
    {
        foreach (var action in actions)
        {
            if (action == "showBowlingLine")
            {
                _bowlingLineVisible = true;
                GD.Print($"LEVEL dave action=showBowlingLine tick={TimelineTick}");
            }
            else if (action == "enableGraves")
            {
                DaveEnableGraves();
            }
            else if (action == "leave")
            {
                DaveLeave(musicFade: false);
            }
            else if (action.StartsWith("beginTutorial:", StringComparison.Ordinal))
            {
                BeginDaveShovelTutorial(action["beginTutorial:".Length..]);
            }
            else if (action.StartsWith("offerUpgrade:", StringComparison.Ordinal))
            {
                BeginDaveUpgradeOffer(action["offerUpgrade:".Length..]);
            }
            else
            {
                GD.PushWarning($"LEVEL dave unknown action '{action}'");
            }
        }
    }

    private void DaveEnableGraves()
    {
        if (_gravesEnabled)
            return;
        _gravesEnabled = true;
        _graveRevealStartTick = -1;
        _graveRevealEndTick = -1;
        // v1.0.28 CutScene.cpp 1690-1694 (message 406): mEnableGraveStones = true and
        // AddGraveStoneParticles() for every live stone: one PARTICLE_GRAVE_STONE_RISE at
        // (GridToPixelX+14, GridToPixelY+78, renderOrder+1) plus FOLEY_DIRT_RISE each.
        // PlayCue runs the original Foley pitch/slot draws; silent resume replays them muted.
        AddGraveStoneParticlesForAllLiveGraves();
        GD.Print($"LEVEL dave action=enableGraves tick={TimelineTick} graves={GraveCount} " +
                 $"counters=[{string.Join(",", _graves.Select(g => g.Counter))}]");
    }

    /// <summary>CrazyDaveLeave: play anim_leave, clear message/hand/mouth immediately.</summary>
    private void DaveLeave(bool musicFade)
    {
        if (_davePhase == DavePhase.Off)
            return;
        _daveMessageIndex = -1;
        _daveMessageRaw = string.Empty;
        _daveStyle = null;
        _daveOffer = null;
        _daveOfferPending = false;
        _daveVoiceFile = string.Empty;
        _daveVoiceFamily = null;
        _daveVoiceSerial++;
        _daveBlinkTicks = -1;
        _davePhase = DavePhase.Leaving;
        DaveStartClip("anim_leave", loop: false, rateFps: 24f, speech: false, blendTicks: 20);
        if (musicFade && ChooseSeedsOnCurrentLevel())
        {
            // CutScene.cpp:1560-1562: MakeSureMusicIsPlaying(MUSIC_TUNE_CHOOSE_YOUR_SEEDS).
            if (!ResumeAudioSilent &&
                !string.Equals(Audio.LastMusicTrack, "chooseyourseeds", StringComparison.OrdinalIgnoreCase))
            {
                var music = Definition.Intro?.Music;
                var defaults = new LevelPreviewMusicDefinition();
                var loopOffset = music?.LoopOffsetSeconds ?? defaults.LoopOffsetSeconds;
                var volumeDb = (float)(music?.VolumeDb ?? defaults.VolumeDb);
                var fadeSeconds = (music?.FadeInTicks ?? defaults.FadeInTicks) / 1000f;
                var ready = _readySetPlantActive ? Definition.ReadySetPlant : null;
                Audio.PlayPreviewMusic("chooseyourseeds", loopOffset, volumeDb, fadeSeconds, 0.0,
                    holdStopUntilReady: ready != null, readyCue: ready?.Cue ?? string.Empty);
                GD.Print($"LEVEL dave choose seeds music track=chooseyourseeds loopOffset={loopOffset:F6} tick={TimelineTick}");
            }
        }
        else if (musicFade && Definition.Dave is { NonScrollingCutscene: true })
        {
            Audio.StopMusic(0.05f);
            GD.Print($"LEVEL dave non-scrolling intro music fadeout=50ms tick={TimelineTick}");
        }
        GD.Print($"LEVEL dave leave tick={TimelineTick}");
    }

    /// <summary>Original Board::ChooseSeedsOnCurrentLevel (Board.cpp:1639-1655), data/profile driven.
    /// Whack-a-Zombie has no chooser seed bank; conveyor levels have no chooser; otherwise the
    /// first run auto-fills through level 7 and later/replay runs choose seeds.</summary>
    public bool ChooseSeedsOnCurrentLevel()
    {
        // Board.cpp 1641 IsChallengeWithoutSeedBank(): includes IsScaryPotterLevel (LawnApp 2166-2177).
        if (ScaryPotterActive || WhackAZombieActive || IsConveyorActive)
            return false;
        return _daveAdventureFinished || Definition.Index > SeedChooserPolicy.FirstTimeAutoMaxLevel;
    }

    /// <summary>Player click / Space / Return: AdvanceCrazyDaveDialog(false).</summary>
    public bool AdvanceDaveDialogue()
    {
        if (!_daveFeatureEnabled || _daveOfferPending || _daveMessageIndex < 0)
            return false;
        var current = _daveMessageIndex;
        var hooked = false;
        if (_daveVariant != null)
        {
            foreach (var hook in _daveVariant.Hooks)
            {
                if (hook.Key == current && string.Equals(hook.Trigger, "advance", StringComparison.OrdinalIgnoreCase))
                {
                    hooked = true;
                    ExecuteDaveActions(hook.Actions, hook);
                }
            }
        }
        if (hooked)
            return true;
        var next = current + 1;
        if (TryGetDaveRaw(next, out _))
        {
            SetDaveMessage(next);
            return true;
        }
        DaveLeave(musicFade: true);
        // 1051 CutScene::AdvanceCrazyDaveDialog 1602-1615: after the last first-time /
        // adventure final-boss line, CrazyDaveLeave is overridden IN THE SAME FRAME by
        // PlayReanim("anim_grab", ONCE_AND_HOLD, 0, 18f); FadeOut(50); PlaySample(SOUND_BUNGEE_SCREAM).
        if (IsBossLevelActive) BeginBossDaveGrab();
        return true;
    }

    /// <summary>CrazyDaveLeave 2585-2604 → PlayReanim anim_grab 1608. The grab hands and zombie
    /// body are all tracks of the SAME CrazyDave reanimation (frames 154-209), not a new Z_21.
    /// anim_grab completes at 56f/18fps=312 100Hz ticks; UpdateCrazyDave 2936-2939 then dies/Off.</summary>
    private void BeginBossDaveGrab()
    {
        _davePhase = DavePhase.Leaving;
        DaveStartClip("anim_grab", loop: false, rateFps: 18f, speech: false, blendTicks: 20);
        _daveBossGrab = true;
        // mMusic->FadeOut(50) = 50 updates = 0.5 s (same tick units as FadeOut(150)).
        // Must bypass the preview StopMusic Ready-hold: the source fades Dave's theme now.
        Audio.StopMusicNow(0.5f);
        Audio.PlaySfx("bungee_scream.ogg");
        GD.Print($"LEVEL dave boss grab anim=anim_grab rate=18fps ticks={_daveAnimTicks} tick={TimelineTick}");
    }

    // ---- shovel tutorial (TutorialState 15..18) ----------------------------------------
    private void BeginDaveShovelTutorial(string id)
    {
        if (_daveShovel == null || !string.Equals(_daveShovel.Id, id, StringComparison.Ordinal))
        {
            GD.PushWarning($"LEVEL dave beginTutorial unknown id='{id}'");
            return;
        }
        DaveSetTutorialState(_daveShovel.PickupState);
    }

    /// <summary>Board::SetTutorialState for the original shovel + More-Sun states.</summary>
    private void DaveSetTutorialState(int state)
    {
        var shovel = _daveShovel;
        if (shovel != null)
        {
            if (state == shovel.PickupState)
                DaveShowAdvice(shovel.PickupAdviceKey, 10000, DaveAdviceBandStyle.HintStay);
            else if (state == shovel.DigState)
                DaveShowAdvice(shovel.DigAdviceKey, 10000, DaveAdviceBandStyle.HintStay);
            else if (state == shovel.KeepDiggingState)
                DaveShowAdvice(shovel.KeepDiggingAdviceKey, 10000, DaveAdviceBandStyle.HintStay);
            else if (state == shovel.CompletedState)
            {
                DaveClearAdvice();
                _daveTutorialState = state;
                _daveShovel?.ToString();
                TimelineTick = shovel.RewindTimelineTick;
                _daveEvent = "tutorialCompleted:" + shovel.Id;
                // A fast tutorial could complete while anim_leave is still playing; the rewind
                // restarts the intro, so put Dave away (original CrazyDaveEnter asserts OFF).
                _davePhase = DavePhase.Off;
                _daveAnim = string.Empty;
                _daveAnimLoop = false;
                _daveAnimTicks = 0;
                _daveStyle = null;
                _daveBlinkTicks = -1;
                _daveMessageIndex = -1;
                _davePendingStartKey = -1;
                var next = SelectDaveVariant();
                if (next != null)
                    ActivateDaveVariant(next);
                GD.Print($"LEVEL tutorial shovel completed tick-rewind={TimelineTick} next={next?.Id ?? "<none>"} " +
                         $"startKey={next?.StartKey ?? -1}");
                return;
            }
        }
        if (state == 9)
            _daveMoreSunArrowTicks = 0;
        _daveTutorialState = state;
        GD.Print($"LEVEL tutorial state={state} tick={TimelineTick} advice={_daveAdviceKey}");
    }

    private void DaveShowAdvice(string key, int durationTicks, DaveAdviceBandStyle style)
    {
        _daveAdviceKey = key;
        _daveAdviceRemaining = durationTicks;
        _daveAdviceTotal = durationTicks;
        _daveAdviceBandStyle = style;
        _daveAdviceSerial++;
        GD.Print($"LEVEL tutorial advice key={key} duration={durationTicks} tick={TimelineTick}");
    }

    private void DaveClearAdvice()
    {
        if (_daveAdviceKey.Length == 0 && _daveAdviceRemaining == 0)
            return;
        _daveAdviceKey = string.Empty;
        _daveAdviceRemaining = 0;
        _daveAdviceTotal = 0;
        _daveAdviceBandStyle = DaveAdviceBandStyle.HintStay;
        _daveAdviceSerial++;
        GD.Print($"LEVEL tutorial advice cleared tick={TimelineTick}");
    }

    public bool DaveIntroShovelAvailable => Phase == LevelPhase.Intro && _daveShovel != null && ShovelAvailable;

    /// <summary>Called by SelectShovel after a successful pick-up in intro (state 15 -> 16).</summary>
    public void DaveOnShovelPickedUp()
    {
        if (_daveShovel == null || Phase != LevelPhase.Intro)
            return;
        if (_daveTutorialState == _daveShovel.PickupState)
            DaveSetTutorialState(_daveShovel.DigState);
    }

    /// <summary>Count living plants of the configured seed (original CountPlantByType).</summary>
    private int DaveCountPlants(string seedId)
    {
        if (Bridge is not IActorCombatBridge combat)
            return 0;
        try
        {
            var plant = Data.GetPlant(seedId);
            if (!Bridge.TryGetActorIdForSeed(plant.SeedIndex, out var actorId))
                return 0;
            var count = 0;
            foreach (var snapshot in combat.SnapshotActors())
            {
                if (snapshot.IsPlant && snapshot.IsAlive && string.Equals(snapshot.ActorId, actorId, StringComparison.OrdinalIgnoreCase))
                    count++;
            }
            return count;
        }
        catch (KeyNotFoundException)
        {
            return 0;
        }
    }

    /// <summary>Called after TryUseShovelAt succeeded (Board::MouseDownWithTool, tutorial branch).</summary>
    public void DaveOnShovelDug()
    {
        if (_daveShovel == null || Phase != LevelPhase.Intro)
            return;
        if (_daveTutorialState != _daveShovel.DigState && _daveTutorialState != _daveShovel.KeepDiggingState)
            return;
        var remaining = DaveCountPlants(_daveShovel.TargetSeedId);
        DaveSetTutorialState(remaining == 0 ? _daveShovel.CompletedState : _daveShovel.KeepDiggingState);
    }

    /// <summary>ClearCursor / failed tool use: SHOVEL_DIG returns to SHOVEL_PICKUP.</summary>
    public void DaveOnShovelCursorCleared()
    {
        if (_daveShovel == null || Phase != LevelPhase.Intro)
            return;
        if (_daveTutorialState == _daveShovel.DigState)
            DaveSetTutorialState(_daveShovel.PickupState);
    }

    // ---- More-Sun Advice (TutorialState 9..12) ------------------------------------------
    private bool MoreSunArrowSlotValid =>
        _daveMoreSun is { Enabled: true } cfg && _battleCards.Count > cfg.SlotIndex &&
        string.Equals(_battleCards[cfg.SlotIndex].SeedId, cfg.SeedId, StringComparison.OrdinalIgnoreCase);

    private bool MoreSunSunflowerCardCanPickUp(DaveMoreSunDefinition cfg)
    {
        if (_battleCards.Count <= cfg.SlotIndex)
            return false;
        var card = _battleCards[cfg.SlotIndex];
        if (!string.Equals(card.SeedId, cfg.SeedId, StringComparison.OrdinalIgnoreCase) || !card.Active)
            return false;
        if (card.FromConveyor)
            return true;
        // r80: same CanTakeSunMoney input as SelectBattleCard (banked + pending sun).
        return card.CooldownTicks <= 0 && SpendableSun >= GetCurrentPlantCost(card);
    }

    private void UpdateDaveMoreSunTutorial()
    {
        if (!_daveProfileAvailable || _daveMoreSun is not { Enabled: true } cfg)
            return;
        var state = _daveTutorialState;
        var active = state is 9 or 10 or 11;
        if (_daveTutorialTimer > 0)
        {
            _daveTutorialTimer--;
            if (_daveTutorialTimer == 0 && active && !_daveMoreSunAdvice5Shown)
            {
                _daveMoreSunAdvice5Shown = true;
                DaveShowAdvice(cfg.FinishedAdviceKey, 500, DaveAdviceBandStyle.TutorialLater); // MESSAGE_STYLE_TUTORIAL_LATER
                _daveTutorialTimer = -1;
            }
        }
        if (state == 9)
            _daveMoreSunArrowTicks++;
        if (state == 0)
        {
            if (_waveIndex <= cfg.MinWaveExclusive || _moreSunShownThisProcess)
                return;
            if (cfg.FirstAdventureOnly && _daveAdventureFinished)
                return;
            if (!MoreSunSunflowerCardCanPickUp(cfg) || DaveCountPlants(cfg.SeedId) >= cfg.TriggerBelowCount)
                return;
            _moreSunShownThisProcess = true;
            _daveMoreSunAdvice5Shown = false;
            _daveMoreSunArrowTicks = 0;
            _daveTutorialTimer = cfg.TimerTicks;
            _daveTutorialState = 9;
            DaveShowAdvice(cfg.StartAdviceKey, 10000, DaveAdviceBandStyle.TutorialLater); // MESSAGE_STYLE_TUTORIAL_LATER_STAY
            GD.Print($"LEVEL moresun trigger wave={_waveIndex} tick={BattleTick} sun={_battleSun} " +
                     $"sunflowers={DaveCountPlants(cfg.SeedId)} timer={cfg.TimerTicks}");
            return;
        }
        if (state == 11)
        {
            if (MoreSunSunflowerCardCanPickUp(cfg))
            {
                _daveTutorialState = 9;
                _daveMoreSunArrowTicks = 0;
                GD.Print("LEVEL moresun REFRESH -> PICK_UP");
            }
        }
    }

    /// <summary>SeedPacket::MouseDown: MORESUN_PICK_UP -> PLANT (sunflower) or REFRESH (other).</summary>
    public void DaveOnBattleCardSelected(int slot, string seedId)
    {
        if (_daveMoreSun is not { Enabled: true } cfg || _daveTutorialState != 9)
            return;
        if (slot == cfg.SlotIndex && string.Equals(seedId, cfg.SeedId, StringComparison.OrdinalIgnoreCase))
        {
            _daveTutorialState = 10;
            GD.Print("LEVEL moresun PICK_UP -> PLANT");
        }
        else
        {
            _daveTutorialState = 11;
            GD.Print("LEVEL moresun PICK_UP -> REFRESH");
        }
    }

    /// <summary>Board::Update tutorial branch after a plant was placed.</summary>
    public void DaveOnBattlePlantPlaced()
    {
        if (_daveMoreSun is not { Enabled: true } cfg || _daveTutorialState != 10)
            return;
        if (DaveCountPlants(cfg.SeedId) >= cfg.TargetCount)
        {
            _daveTutorialState = 12; // MORE_SUN_COMPLETED
            _daveTutorialTimer = -1;
            if (!_daveMoreSunAdvice5Shown)
            {
                _daveMoreSunAdvice5Shown = true;
                DaveShowAdvice(cfg.FinishedAdviceKey, 500, DaveAdviceBandStyle.TutorialLater);
            }
            GD.Print($"LEVEL moresun COMPLETED sunflowers={DaveCountPlants(cfg.SeedId)}");
        }
        else if (!MoreSunSunflowerCardCanPickUp(cfg))
        {
            _daveTutorialState = 11;
        }
        else
        {
            _daveTutorialState = 9;
        }
    }

    /// <summary>ClearCursor: MORESUN_PLANT / REFRESH -> PICK_UP or REFRESH on cancel.</summary>
    public void DaveOnBattleCursorCleared()
    {
        if (_daveMoreSun is not { Enabled: true } cfg)
            return;
        if (_daveTutorialState is 10 or 11)
            _daveTutorialState = MoreSunSunflowerCardCanPickUp(cfg) ? 9 : 11;
    }

    // ---- upsell modal (1503 / 1553) -----------------------------------------------------
    private void BeginDaveUpgradeOffer(string offerId)
    {
        var offer = _daveConfig?.UpgradeOffers.FirstOrDefault(o =>
            string.Equals(o.Id, offerId, StringComparison.Ordinal));
        if (offer == null)
        {
            GD.PushWarning($"LEVEL dave offerUpgrade unknown id='{offerId}'");
            return;
        }
        _daveOffer = offer;
        _daveOfferPending = true;
        _daveOfferSerial++;
        GD.Print($"LEVEL dave offer={offer.Id} pending coins={_daveCoins} purchases={_davePurchases} " +
                 $"cost={CoinRules.GetPacketUpgradeCost(_davePurchases)} declines={_daveDeclines}");
    }

    /// <summary>The modal price/body inputs for the generic LevelScene overlay.</summary>
    public int DaveOfferCost => CoinRules.GetPacketUpgradeCost(_davePurchases);
    public int DaveOfferSlots => _davePurchases + 7;

    /// <summary>Yes/No button of DIALOG_PURCHASE_PACKET_SLOT. Applies wallet/purchases/declines.</summary>
    public bool AnswerDaveUpgrade(bool yes)
    {
        if (!_daveOfferPending || _daveOffer is not { } offer)
            return false;
        _daveOfferPending = false;
        var cost = CoinRules.GetPacketUpgradeCost(_davePurchases);
        var accepted = yes && _daveCoins >= cost;
        if (accepted)
        {
            _daveCoins -= cost;
            _davePurchases++;
        }
        else
        {
            _daveDeclines++;
        }
        var next = accepted ? offer.YesKey : offer.NoKey;
        if (!SetDaveMessage(next))
            DaveLeave(musicFade: true);
        var result = new DaveUpgradeResult(offer.Id, accepted, cost, _daveCoins, _davePurchases, _daveDeclines,
            offer.YesKey, offer.NoKey);
        GD.Print($"LEVEL dave offer resolved id={offer.Id} yes={yes} accepted={accepted} cost={cost} " +
                 $"coins={_daveCoins} purchases={_davePurchases} declines={_daveDeclines} next={next}");
        DaveUpgradeAnswered?.Invoke(result);
        return true;
    }

    // ---- dev / probe helpers ------------------------------------------------------------
    /// <summary>
    /// Fast-forward helper for probes and SeekTo: consumes all pending Dave dialogue tutorial
    /// steps without user input (upsell is declined without persisting; preseeded plants are
    /// removed; the timeline jumps to the moment the cutscene becomes playable). Real input
    /// never calls this.
    /// </summary>
    public void DevSkipDaveToIdle(bool completeShovelTutorial = true)
    {
        if (!_daveFeatureEnabled)
            return;
        var guard = 0;
        while (guard++ < 64)
        {
            if (_daveOfferPending)
            {
                // Decline locally WITHOUT firing persistence (probe-only skip).
                _daveOfferPending = false;
                _daveOffer = null;
                _daveMessageIndex = -1;
                _daveMessageRaw = string.Empty;
                _daveStyle = null;
                _davePhase = DavePhase.Off;
                _daveAnim = string.Empty;
                _daveVoiceFile = string.Empty;
                _daveVoiceSerial++;
                break;
            }
            if (_daveMessageIndex >= 0)
            {
                var before = _daveMessageIndex;
                AdvanceDaveDialogue();
                if (DaveShovelTutorialActive && _daveMessageIndex < 0)
                {
                    // r69 replay: stop at the active tutorial when recorded shovel/dig actions
                    // will replay it; do not clear its state/advice. Default stays existing probe behavior.
                    if (!completeShovelTutorial)
                        return;
                    // 2406 hooked into the shovel tutorial: finish it (clear every target plant).
                    DevCompleteDaveShovelTutorial();
                    continue;
                }
                if (_daveMessageIndex == before)
                    break;
                continue;
            }
            if (DaveShovelTutorialActive)
            {
                if (!completeShovelTutorial)
                    return;
                DevCompleteDaveShovelTutorial();
                continue;
            }
            break;
        }
        if (_davePhase is DavePhase.Talking or DavePhase.HandingTalking or DavePhase.HandingIdling or DavePhase.Leaving)
        {
            _davePhase = DavePhase.Off;
            _daveAnim = string.Empty;
            _daveStyle = null;
            _daveBlinkTicks = -1;
            _daveVoiceFile = string.Empty;
            _daveVoiceSerial++;
        }
        else if (_davePhase == DavePhase.Entering)
        {
            _davePhase = DavePhase.Off;
            _daveAnim = string.Empty;
        }
        _davePendingStartKey = -1;
        _daveMessageIndex = -1;
        _daveMessageRaw = string.Empty;
        _daveStyle = null;
        _daveOfferPending = false;
        _daveOffer = null;
        _daveAdviceKey = string.Empty;
        _daveAdviceRemaining = 0;
        _daveTutorialState = Math.Max(_daveTutorialState, _daveShovel?.CompletedState ?? 0);
        _daveTutorialTimer = -1;
    }

    /// <summary>Probe helper: shovel tutorial state -> completed, removing preseeded target plants.</summary>
    public void DevCompleteDaveShovelTutorial()
    {
        if (_daveShovel == null || !DaveShovelTutorialActive)
            return;
        if (Bridge is IActorCombatBridge combat)
        {
            var plant = Data.GetPlant(_daveShovel.TargetSeedId);
            if (Bridge.TryGetActorIdForSeed(plant.SeedIndex, out var actorId))
            {
                var handles = new List<int>();
                foreach (var snapshot in combat.SnapshotActors())
                {
                    if (snapshot.IsPlant && snapshot.IsAlive &&
                        string.Equals(snapshot.ActorId, actorId, StringComparison.OrdinalIgnoreCase))
                        handles.Add(snapshot.Handle);
                }
                foreach (var handle in handles)
                    combat.ApplyDamageToActor(handle, 1_000_000, DamageKind.Shovel);
            }
        }
        DaveSetTutorialState(_daveShovel.CompletedState);
    }

    /// <summary>Probe helper: directly set the original tutorial state number (9/10/11/12/15..18).</summary>
    public bool DevSetDaveTutorialState(int state)
    {
        if (!_daveFeatureEnabled)
            return false;
        if (state is 15 or 16 or 17 or 18)
        {
            if (_daveShovel == null)
                return false;
            if (state == _daveShovel.CompletedState)
            {
                // Completion has side effects; use the documented completion helper instead.
                return false;
            }
            DaveSetTutorialState(state);
            return true;
        }
        if (state is 9 or 10 or 11 or 12)
        {
            if (_daveMoreSun is not { Enabled: true })
                return false;
            _daveTutorialState = state;
            if (state == 9)
                DaveShowAdvice(_daveMoreSun.StartAdviceKey, 10000, DaveAdviceBandStyle.TutorialLater);
            return true;
        }
        return false;
    }

    /// <summary>Probe helper: jump to a dialogue line (must already be showing or start pending).</summary>
    public bool DevSetDaveMessage(int index)
    {
        if (!_daveFeatureEnabled)
            return false;
        if (_daveMessageIndex < 0 && _davePhase == DavePhase.Off)
        {
            DaveEnter();
            _davePendingStartKey = -1;
        }
        return SetDaveMessage(index);
    }
}
