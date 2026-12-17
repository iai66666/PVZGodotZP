using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Godot;
using PVZGodotZP.Actors;

namespace PVZGodotZP.Level;

/// <summary>One user action replayed from the beginning of the level on resume.</summary>
public sealed class LevelResumeAction
{
    public int AtTick { get; set; }
    public string Kind { get; set; } = string.Empty;
    public int A { get; set; }
    public int B { get; set; }
    public int C { get; set; }
    public float X { get; set; }
    public float Y { get; set; }
    public List<string> Items { get; set; } = new();

    public LevelResumeAction Clone() => new()
    {
        AtTick = AtTick, Kind = Kind, A = A, B = B, C = C, X = X, Y = Y,
        Items = new List<string>(Items ?? new List<string>()),
    };
}

/// <summary>
/// r69: immutable Dave binding stored in a mid-level snapshot. The initial half is the exact
/// decision state InitializeDave saw when the captured run started (profile conditions, the
/// selected variant id and the resulting timeline shift). The captured half records the
/// script/tutorial state when the snapshot was taken. Replay constructs its fresh runtime with
/// this binding so the original script is restored by identity instead of being re-selected
/// from a profile that the live run's YES charge / NO decline (or later progress) has changed.
/// Null for snapshots predating r69 and for levels without an active Dave script.
/// </summary>
public sealed class LevelDaveResumeBinding
{
    public bool ProfileAvailable { get; set; }
    public bool AdventureFinished { get; set; }
    public int InitialCoins { get; set; }
    public int InitialPurchases { get; set; }
    public int InitialDeclines { get; set; }
    public string InitialVariantId { get; set; } = string.Empty;
    public int InitialShiftTicks { get; set; }

    public string CapturedVariantId { get; set; } = string.Empty;
    public string CapturedEvent { get; set; } = string.Empty;
    public int CapturedTutorialState { get; set; }
    public int CapturedCoins { get; set; }
    public int CapturedPurchases { get; set; }
    public int CapturedDeclines { get; set; }

    public LevelDaveResumeBinding Clone() => new()
    {
        ProfileAvailable = ProfileAvailable,
        AdventureFinished = AdventureFinished,
        InitialCoins = InitialCoins,
        InitialPurchases = InitialPurchases,
        InitialDeclines = InitialDeclines,
        InitialVariantId = InitialVariantId,
        InitialShiftTicks = InitialShiftTicks,
        CapturedVariantId = CapturedVariantId,
        CapturedEvent = CapturedEvent,
        CapturedTutorialState = CapturedTutorialState,
        CapturedCoins = CapturedCoins,
        CapturedPurchases = CapturedPurchases,
        CapturedDeclines = CapturedDeclines,
    };

    /// <summary>True when this runtime's starting decision is the one stored in the snapshot.</summary>
    public bool InitialMatches(LevelDaveResumeBinding other) =>
        ProfileAvailable == other.ProfileAvailable &&
        AdventureFinished == other.AdventureFinished &&
        InitialCoins == other.InitialCoins &&
        InitialPurchases == other.InitialPurchases &&
        InitialDeclines == other.InitialDeclines &&
        string.Equals(InitialVariantId, other.InitialVariantId, StringComparison.Ordinal) &&
        InitialShiftTicks == other.InitialShiftTicks;
}

/// <summary>
/// The information kept in the profile's single mid-level resume slot. The original
/// 1.0.0.1051 saved the whole Board; this runtime is deterministic for a seed plus the
/// player's click stream, so the snapshot stores that click stream and the matching
/// summary fields (which also validate a replay before it is shown as resumed).
/// </summary>
public sealed class LevelMidlevelSnapshot
{
    public const int CurrentVersion = 1;
    public int Version { get; set; } = CurrentVersion;
    public string LevelId { get; set; } = string.Empty;
    public uint Seed { get; set; }
    public int TargetTick { get; set; }
    public int TimelineTick { get; set; }
    public int BattleTick { get; set; }
    public string Phase { get; set; } = string.Empty;
    public int Sun { get; set; }
    public int PlantsPlaced { get; set; }
    public int WaveIndex { get; set; }
    public int SelectedCard { get; set; } = -1;
    public int SunCollectedCount { get; set; }
    // r66: per-battle coin counters re-derived by deterministic replay. WalletCoinsAtCapture is
    // informational only (the persisted wallet is never credited by replay). Older snapshots
    // without these fields default to zero and still validate when no coin events happened.
    public int CoinsCollected { get; set; }
    public int LevelCoinsCollected { get; set; }
    public int DiamondsCollected { get; set; }
    public int CoinDropMoneyCount { get; set; }
    public int CoinDropSunBurstCount { get; set; }
    public bool DroppedFirstCoin { get; set; }
    public int WalletCoinsAtCapture { get; set; }
    public List<LevelResumeAction> Actions { get; set; } = new();
    /// <summary>r48: sparse replayable pre-guard (0x514f70) release directives from paused
    /// audible Foley play. Older snapshots without these fields stay valid and empty.</summary>
    public List<FoleyReleaseEvent> FoleyReleases { get; set; } = new();
    /// <summary>r48: pause-ended voices not yet consumed by a same-type request at capture.</summary>
    public List<FoleyPendingRelease> FoleyPending { get; set; } = new();
    /// <summary>r49 / R48A-01: still tick-live, originally audible voices at capture
    /// (Sounded + remaining 100 Hz life + real Playing observation). Replay restores them
    /// as audible playback bodies so a later real pause sees the same candidates/releases
    /// as the uninterrupted run. Older snapshots without this field stay valid and empty.</summary>
    public List<FoleyLiveVoice> FoleyLiveVoices { get; set; } = new();
    /// <summary>r50 / R49A-01: UTC Unix ms when FoleyLiveVoices measured real player progress.
    /// 0 for legacy snapshots (r47/r48/r49); FinishFoleyReplay then uses the tick-implied
    /// migration estimate with no elapsed wall-time advance.</summary>
    public long FoleyCapturedUnixMsec { get; set; }
    /// <summary>r69: immutable Dave script/decision binding captured with the snapshot. Older
    /// payloads have no such property (null) and keep their legacy replay path.</summary>
    public LevelDaveResumeBinding? Dave { get; set; }
    /// <summary>r90: seed-chooser picks already made before Let's Rock, in bank-slot order.
    /// Captured only while Phase == Chooser and restored directly into the bank without replaying
    /// the fly-to-bank flight. Older payloads omit this optional property and default to an empty
    /// list (normal chooser with no picks, Start disabled).</summary>
    public List<string> ChooserSelection { get; set; } = new();
}

public sealed partial class LevelRuntime
{
    private static readonly JsonSerializerOptions ResumeJsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        WriteIndented = false,
    };

    private readonly List<LevelResumeAction> _resumeActions = new();
    private bool _resumeRecording = true;
    private bool _replayingResume;
    private bool _deferResumeAudio;
    private readonly List<string> _restoredChooserSelection = new();

    /// <summary>Audio requests stay silent from resume construction through the replay.</summary>
    private bool ResumeAudioSilent => _replayingResume || _deferResumeAudio;

    /// <summary>Number of recorded user actions (diagnostics/self-test).</summary>
    public int ResumeActionCount => _resumeActions.Count;
    /// <summary>r90: chooser picks restored by a successful Chooser-phase snapshot replay.
    /// LevelScene consumes this when it opens the chooser; cards are already banked and the
    /// runtime's confirmed ChooserSelected stays empty until Let's Rock.</summary>
    public IReadOnlyList<string> RestoredChooserSelection => _restoredChooserSelection;

    /// <summary>True only while a saved game is fast-forwarding through the deterministic stream.</summary>
    public bool IsReplayingResume => _replayingResume;

    public static bool TryParseMidlevelSnapshot(string? payload, out LevelMidlevelSnapshot snapshot, out string error)
    {
        snapshot = null!;
        error = string.Empty;
        if (string.IsNullOrWhiteSpace(payload))
        {
            error = "empty resume payload";
            return false;
        }
        try
        {
            var parsed = JsonSerializer.Deserialize<LevelMidlevelSnapshot>(payload, ResumeJsonOptions);
            if (parsed == null)
            {
                error = "resume payload is null";
                return false;
            }
            parsed.Actions ??= new List<LevelResumeAction>();
            foreach (var action in parsed.Actions)
            {
                action.Kind ??= string.Empty;
                action.Items ??= new List<string>();
            }
            parsed.FoleyReleases ??= new List<FoleyReleaseEvent>();
            parsed.FoleyPending ??= new List<FoleyPendingRelease>();
            parsed.FoleyLiveVoices ??= new List<FoleyLiveVoice>();
            parsed.ChooserSelection ??= new List<string>();
            if (parsed.Dave != null)
            {
                parsed.Dave.InitialVariantId ??= string.Empty;
                parsed.Dave.CapturedVariantId ??= string.Empty;
                parsed.Dave.CapturedEvent ??= string.Empty;
            }
            if (!ValidateSnapshot(parsed, out error))
                return false;
            snapshot = parsed;
            return true;
        }
        catch (Exception exception)
        {
            error = "resume payload parse failed: " + exception.Message;
            return false;
        }
    }

    public static string SerializeMidlevelSnapshot(LevelMidlevelSnapshot snapshot) =>
        JsonSerializer.Serialize(snapshot, ResumeJsonOptions);

    private static bool ValidateSnapshot(LevelMidlevelSnapshot snapshot, out string error)
    {
        error = string.Empty;
        if (snapshot.Version != LevelMidlevelSnapshot.CurrentVersion)
        {
            error = $"unsupported resume version {snapshot.Version}";
            return false;
        }
        if (string.IsNullOrWhiteSpace(snapshot.LevelId))
        {
            error = "resume has no level id";
            return false;
        }
        if (snapshot.TargetTick < 0 || snapshot.TargetTick > 5_000_000)
        {
            error = $"resume target tick {snapshot.TargetTick} out of range";
            return false;
        }
        if (snapshot.Actions == null)
        {
            error = "resume has no actions";
            return false;
        }
        snapshot.FoleyReleases ??= new List<FoleyReleaseEvent>();
        snapshot.FoleyPending ??= new List<FoleyPendingRelease>();
        snapshot.FoleyLiveVoices ??= new List<FoleyLiveVoice>();
        snapshot.ChooserSelection ??= new List<string>();
        var chooserSelectionSeen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var seedId in snapshot.ChooserSelection)
        {
            if (string.IsNullOrWhiteSpace(seedId))
            {
                error = "resume chooser selection has an empty seed id";
                return false;
            }
            if (!chooserSelectionSeen.Add(seedId))
            {
                error = $"resume chooser selection has duplicate seed '{seedId}'";
                return false;
            }
        }
        if (snapshot.ChooserSelection.Count > 0 &&
            !string.Equals(snapshot.Phase, nameof(LevelPhase.Chooser), StringComparison.Ordinal))
        {
            error = $"resume chooser selection is only valid in Phase=Chooser (payload phase '{snapshot.Phase}')";
            return false;
        }
        if (snapshot.Dave is { } dave)
        {
            dave.InitialVariantId ??= string.Empty;
            dave.CapturedVariantId ??= string.Empty;
            dave.CapturedEvent ??= string.Empty;
            if (!dave.ProfileAvailable || string.IsNullOrWhiteSpace(dave.InitialVariantId) ||
                string.IsNullOrWhiteSpace(dave.CapturedVariantId))
            {
                error = "resume Dave binding is missing its initial/captured script";
                return false;
            }
            if (dave.InitialShiftTicks != DaveTimeShiftTicks)
            {
                error = $"resume Dave binding has invalid shift {dave.InitialShiftTicks}";
                return false;
            }
            if (dave.InitialCoins < 0 || dave.InitialPurchases < 0 || dave.InitialDeclines < 0 ||
                dave.CapturedCoins < 0 || dave.CapturedPurchases < 0 || dave.CapturedDeclines < 0 ||
                dave.CapturedTutorialState < 0)
            {
                error = "resume Dave binding has a negative counter/state";
                return false;
            }
        }
        var lastTick = -1;
        if (snapshot.FoleyCapturedUnixMsec < 0)
        {
            error = $"invalid foley capture timestamp {snapshot.FoleyCapturedUnixMsec}";
            return false;
        }
        foreach (var action in snapshot.Actions)
        {
            if (action.AtTick < 0 || action.AtTick > snapshot.TargetTick)
            {
                error = $"resume action '{action.Kind}' tick {action.AtTick} is outside 0..{snapshot.TargetTick}";
                return false;
            }
            if (action.AtTick < lastTick)
            {
                error = "resume actions are not in chronological order";
                return false;
            }
            lastTick = action.AtTick;
            switch (action.Kind)
            {
                case "select":
                case "cancel":
                case "plant":
                case "sun":
                case "coin":
                case "award":
                case "shovel":
                case "dig":
                case "chooser":
                case "skipintro":
                    break;
                case "hammer":
                    // r55: a whack_a_zombie hammer swing is a generic recorded input. X/Y are
                    // the raw pointer position passed to HammerAt; AtTick + list order are the
                    // execution time and order. Reject corrupt coordinates before replay.
                    if (!float.IsFinite(action.X) || !float.IsFinite(action.Y))
                    {
                        error = $"resume hammer action has a non-finite position ({action.X},{action.Y})";
                        return false;
                    }
                    break;
                default:
                    error = $"unknown resume action '{action.Kind}'";
                    return false;
            }
        }
        foreach (var release in snapshot.FoleyReleases)
        {
            if (release == null)
            {
                error = "resume has a null foley release record";
                return false;
            }
            if (release.FoleyType < 0 || release.TypeRequestIndex < 0 ||
                !FoleyPausePolicy.IsValidSlotMask(release.SlotMask))
            {
                error = $"invalid foley release record type={release.FoleyType} request={release.TypeRequestIndex} mask={release.SlotMask}";
                return false;
            }
        }
        foreach (var pending in snapshot.FoleyPending)
        {
            if (pending == null)
            {
                error = "resume has a null foley pending record";
                return false;
            }
            if (pending.FoleyType < 0 || !FoleyPausePolicy.IsValidSlotMask(pending.SlotMask))
            {
                error = $"invalid foley pending record type={pending.FoleyType} mask={pending.SlotMask}";
                return false;
            }
        }
        foreach (var live in snapshot.FoleyLiveVoices)
        {
            if (live == null)
            {
                error = "resume has a null foley live voice record";
                return false;
            }
            if (!FoleyPausePolicy.IsValidLiveVoice(live))
            {
                error = $"invalid foley live voice record type={live.FoleyType} slot={live.SlotIndex} remaining={live.RemainingUpdates} loop={live.Looping} pos={live.PlaybackPositionSeconds} len={live.StreamLengthSeconds} pitch={live.PitchScale}";
                return false;
            }
        }
        return true;
    }

    /// <summary>Captures the current mid-level state: Battle, or the seed-chooser freeze before the
    /// first battle tick (the chooser is a mid-level UI pause of the Intro cutscene; leaving from it
    /// must save just like leaving from the board). The optional <paramref name="chooserSelection"/>
    /// is the scene's ordered pending pick list while Phase == Chooser (r90); other phases store
    /// an empty list.</summary>
    public bool TryCaptureMidlevelSnapshot(out LevelMidlevelSnapshot snapshot, out string error,
        IReadOnlyList<string>? chooserSelection = null)
    {
        snapshot = null!;
        error = string.Empty;
        if (Phase is not (LevelPhase.Battle or LevelPhase.Chooser))
        {
            error = $"cannot save mid-level resume in phase {Phase}";
            return false;
        }
        var captured = new LevelMidlevelSnapshot
        {
            Version = LevelMidlevelSnapshot.CurrentVersion,
            LevelId = Plan.Id,
            Seed = _seed,
            TargetTick = Tick,
            TimelineTick = TimelineTick,
            BattleTick = BattleTick,
            Phase = Phase.ToString(),
            Sun = _battleSun,
            PlantsPlaced = _plantsPlaced,
            WaveIndex = _waveIndex,
            SelectedCard = _selectedCard,
            SunCollectedCount = SunCollectedCount,
            CoinsCollected = _coinsCollected,
            LevelCoinsCollected = _levelCoinsCollected,
            DiamondsCollected = _diamondsCollected,
            CoinDropMoneyCount = _coinDropMoneyCount,
            CoinDropSunBurstCount = _coinDropSunBurstCount,
            DroppedFirstCoin = _droppedFirstCoin,
            WalletCoinsAtCapture = _walletCoins,
            Actions = _resumeActions.Select(action => action.Clone()).ToList(),
            FoleyReleases = Audio.ExportFoleyReleases(),
            FoleyPending = Audio.ExportFoleyPendingReleases(),
            Dave = ExportDaveResumeBinding(),
            ChooserSelection = Phase == LevelPhase.Chooser && chooserSelection != null
                ? chooserSelection.ToList()
                : new List<string>(),
        };
        // r50: stamp the capture moment immediately before measuring real player progress.
        captured.FoleyCapturedUnixMsec = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        captured.FoleyLiveVoices = Audio.ExportFoleyLiveVoices();
        snapshot = captured;
        return true;
    }

    /// <summary>
    /// Restores a mid-level snapshot on a freshly constructed runtime by replaying the
    /// same tick stream and recorded user actions. No audio cues or recording happen
    /// while replaying; the result is verified against the saved summary fields.
    /// </summary>
    public bool ReplayMidlevelSnapshot(LevelMidlevelSnapshot snapshot, out string error)
    {
        error = string.Empty;
        _restoredChooserSelection.Clear();
        if (_replayingResume)
        {
            error = "already replaying a resume";
            return false;
        }
        if (!ValidateSnapshot(snapshot, out error))
            return false;
        if (!string.Equals(snapshot.LevelId, Plan.Id, StringComparison.Ordinal))
        {
            error = $"resume level mismatch: payload={snapshot.LevelId} requested={Plan.Id}";
            return false;
        }
        if (snapshot.Seed != _seed)
        {
            error = $"resume seed mismatch: payload={snapshot.Seed} runtime={_seed}";
            return false;
        }
        if (snapshot.ChooserSelection.Count > 0)
        {
            if (snapshot.ChooserSelection.Count > ChooserRequiredCount)
            {
                error = $"resume chooser selection count {snapshot.ChooserSelection.Count} exceeds chooser required {ChooserRequiredCount}";
                return false;
            }
            var chooserPool = new HashSet<string>(ChooserPoolSeedIds, StringComparer.OrdinalIgnoreCase);
            foreach (var seedId in snapshot.ChooserSelection)
            {
                if (!chooserPool.Contains(seedId))
                {
                    error = $"resume chooser selection seed '{seedId}' is not in the chooser pool";
                    return false;
                }
            }
        }
        if (snapshot.Dave is { } snapshotDave)
        {
            if (_daveResumeBindingError.Length > 0)
            {
                error = "resume Dave binding is invalid for this runtime: " + _daveResumeBindingError;
                return false;
            }
            if (_daveInitialBinding == null || !_daveInitialBinding.InitialMatches(snapshotDave))
            {
                error = "resume Dave binding mismatch: snapshot initialVariant='" + snapshotDave.InitialVariantId +
                        "' shift=" + snapshotDave.InitialShiftTicks + " profileFirst=" + (!snapshotDave.AdventureFinished ? 1 : 0) +
                        " purchases=" + snapshotDave.InitialPurchases + " coins=" + snapshotDave.InitialCoins +
                        " declines=" + snapshotDave.InitialDeclines + ", runtime initialVariant='" +
                        (_daveInitialBinding?.InitialVariantId ?? "<none>") + "' shift=" + (_daveInitialBinding?.InitialShiftTicks ?? 0) +
                        "; construct the replay runtime with snapshot.Dave";
                return false;
            }
        }
        if (Tick != 0 || _battleMusicStarted || _previewRemoved)
        {
            error = "resume replay requires a freshly constructed runtime";
            return false;
        }
        if (snapshot.Actions.Count > 0 && snapshot.Actions[0].AtTick < 0)
        {
            error = "resume action tick out of range";
            return false;
        }

        var buckets = new Dictionary<int, Queue<LevelResumeAction>>();
        foreach (var action in snapshot.Actions)
        {
            if (!buckets.TryGetValue(action.AtTick, out var queue))
            {
                queue = new Queue<LevelResumeAction>();
                buckets[action.AtTick] = queue;
            }
            queue.Enqueue(action);
        }

        var recordedSoFar = _resumeActions.ToList();
        _resumeActions.Clear();
        _resumeRecording = false;
        _replayingResume = true;
        // r48: the silent replay bank consumes the normal run's pause-boundary release
        // journal before it re-executes actions, so pre-guard releases/guard/RNG agree.
        Audio.PrepareFoleyReplay(snapshot.FoleyReleases);
        var foleyReplayCompleted = false;
        // r45: keep the replay muted, but let Foley requests still execute their shared-RNG
        // pitch/guard/slot/variant plan (muted voice bank) so the resumed stream stays identical.
        Audio.SetOutputSilent(true);
        string? failure = null;
        try
        {
            if (!ApplyResumeActions(buckets, Tick, out failure))
            {
                error = failure ?? "resume action failed before the first tick";
                return false;
            }
            var guard = 0;
            var maxSteps = snapshot.TargetTick + 8;
            // r69: a captured first-adventure shovel tutorial contains the live pick/dig/cancel
            // actions. Replay them at their recorded ticks (with Step supplying the frozen wait
            // ticks) instead of letting DevSkip auto-clear the tutorial before those actions run.
            // Applies to old payloads too (they also carry the recorded tutorial actions): this
            // makes legacy 1-5 snapshots resume instead of rejecting 'shovel' at its action tick.
            var replayShovelTutorial =
                snapshot.Actions.Any(action => (action.Kind == "shovel" || action.Kind == "dig") &&
                    action.AtTick < snapshot.TargetTick - snapshot.BattleTick);
            while (Tick < snapshot.TargetTick)
            {
                Step();
                // r68: a fresh snapshot replay has the profile snapshot again, so r67 Dave
                // scripts re-enter at tick 2750 and freeze Intro even though the captured
                // run had already finished the tutorial/modal. Resume is silent and must not
                // write the profile or fire upgrade/persistence callbacks: consume the pending
                // original Dave script with the replay-only local helper (tutorial completion,
                // local upsell decline, no repeat charge/reward), exactly like probes do after
                // reaching the freeze. Shared board RNG/timeline are advanced only by Step.
                if (Phase == LevelPhase.Intro && DaveTimelineFrozen)
                {
                    if (replayShovelTutorial && DaveShovelTutorialActive)
                    {
                        // r69: tutorial is active and recorded shovel/dig/cancel actions have not
                        // all run yet (or the live run waited between them): Step supplied one
                        // frozen tick; ApplyResumeActions below executes any action due at Tick.
                        // Do not auto-complete and do not move the wait budget yet.
                    }
                    else
                    {
                        var beforeSkipTick = Tick;
                        // r69: when recorded tutorial actions exist, stop DevSkip at the active
                        // tutorial and hand it to those actions; without them keep r68's
                        // auto-complete behaviour (probe-generated snapshots have no actions).
                        DevSkipDaveToIdle(completeShovelTutorial: !replayShovelTutorial);
                        if (replayShovelTutorial && DaveShovelTutorialActive)
                        {
                            // The tutorial just began (state 15..17). Its recorded actions will
                            // drive it; wait alignment happens after the final dialogue skip.
                        }
                        else
                        {
                            replayShovelTutorial = false;
                            // r69: DevSkip consumes an upsell locally without firing DaveUpgradeAnswered,
                            // so the live YES charge / NO decline was not re-executed (and must not be:
                            // the scene already persisted it). A live answer did change Dave's local
                            // counters and therefore BankSlotCount/DaveOffer*/token conditions; adopt
                            // only the captured local result so the resumed runtime behaves like the
                            // captured run. No wallet, profile, event or RNG is touched here.
                            if (snapshot.Dave is { } replayDave)
                            {
                                _daveCoins = replayDave.CapturedCoins;
                                _davePurchases = replayDave.CapturedPurchases;
                                _daveDeclines = replayDave.CapturedDeclines;
                            }
                            // A real player may have spent extra frozen Intro ticks reading dialogue or
                            // shovelling. Tick still advances during those waits (100 Hz wall-clock),
                            // and the snapshot knows the Battle start global tick as TargetTick-BattleTick.
                            // Align that wait budget in place before resuming normal Step progression so
                            // action AtTick values and all later hammer/replay timing stay aligned.
                            if (snapshot.Phase == nameof(LevelPhase.Battle) && snapshot.BattleTick >= 0)
                            {
                                AlignReplayFrozenIntroWait(snapshot.TargetTick - snapshot.BattleTick,
                                    ReplayStepsToBattleAfterDaveSkip(), beforeSkipTick, "expectedBattleStart");
                            }
                            else if (snapshot.Phase == nameof(LevelPhase.Chooser) && snapshot.BattleTick == 0 && ChooserEnabled)
                            {
                                // A seed-chooser snapshot freezes Tick the same way a Battle snapshot freezes
                                // BattleTick: live ticks spent in Dave's modal before the chooser are part of
                                // TargetTick. Pad that wait budget before Intro stepping resumes, otherwise the
                                // replay reaches Chooser (Step is a no-op there) a few ticks early and stalls
                                // until the step guard fails ("did not reach tick ...; clearing slot and starting fresh").
                                AlignReplayFrozenIntroWait(snapshot.TargetTick, ReplayStepsToChooserAfterDaveSkip(),
                                    beforeSkipTick, "expectedChooserTick");
                            }
                        }
                    }
                }
                if (!ApplyResumeActions(buckets, Tick, out failure))
                {
                    error = $"resume action failed at tick {Tick}: {failure}";
                    return false;
                }
                if (++guard > maxSteps)
                {
                    error = $"resume replay did not reach tick {snapshot.TargetTick} (now {Tick})";
                    return false;
                }
            }
            if (buckets.Count > 0)
            {
                var leftover = buckets.Keys.OrderBy(key => key).First();
                error = $"resume replay ended at tick {Tick} with actions still pending at tick {leftover}";
                return false;
            }
            if (!string.Equals(Phase.ToString(), snapshot.Phase, StringComparison.Ordinal) ||
                TimelineTick != snapshot.TimelineTick || BattleTick != snapshot.BattleTick ||
                _battleSun != snapshot.Sun || _plantsPlaced != snapshot.PlantsPlaced ||
                _waveIndex != snapshot.WaveIndex || _selectedCard != snapshot.SelectedCard ||
                SunCollectedCount != snapshot.SunCollectedCount ||
                _coinsCollected != snapshot.CoinsCollected ||
                _levelCoinsCollected != snapshot.LevelCoinsCollected ||
                _diamondsCollected != snapshot.DiamondsCollected ||
                _coinDropMoneyCount != snapshot.CoinDropMoneyCount ||
                _coinDropSunBurstCount != snapshot.CoinDropSunBurstCount ||
                _droppedFirstCoin != snapshot.DroppedFirstCoin)
            {
                error = "resume replay state mismatch: " +
                        $"phase={Phase}/{snapshot.Phase} timeline={TimelineTick}/{snapshot.TimelineTick} " +
                        $"battle={BattleTick}/{snapshot.BattleTick} sun={_battleSun}/{snapshot.Sun} " +
                        $"plants={_plantsPlaced}/{snapshot.PlantsPlaced} wave={_waveIndex}/{snapshot.WaveIndex} " +
                        $"selected={_selectedCard}/{snapshot.SelectedCard} suns={SunCollectedCount}/{snapshot.SunCollectedCount} " +
                        $"coins={_coinsCollected}/{snapshot.CoinsCollected} levelCoins={_levelCoinsCollected}/{snapshot.LevelCoinsCollected} " +
                        $"diamonds={_diamondsCollected}/{snapshot.DiamondsCollected} drops={_coinDropMoneyCount}/{snapshot.CoinDropMoneyCount} " +
                        $"sunBursts={_coinDropSunBurstCount}/{snapshot.CoinDropSunBurstCount} firstCoin={_droppedFirstCoin}/{snapshot.DroppedFirstCoin}";
                return false;
            }
            if (snapshot.Dave is { } daveCheck)
            {
                var daveMismatch = DescribeDaveReplayMismatch(daveCheck);
                if (daveMismatch.Length > 0)
                {
                    error = "resume replay Dave state mismatch: " + daveMismatch;
                    return false;
                }
            }
            // r51 / R50A-01: pass the saved pause-boundary semantics and capture timestamp through.
            // AudioDirector.FinishFoleyReplay keeps the recorded PauseCandidateAtCapture when the
            // snapshot was captured while paused (a reload, a return to the menu or a new process all
            // start observing the resume-prompt pause after the capture UTC), restores real playback
            // from the measured progress when the saved tail remains, and queues PendingRelease for a
            // saved candidate whose voice already ended during the capture-to-restore gap. The
            // resume-prompt pause that LevelScene.TryRestorePendingResume sets after this call is the
            // logical continuation of that captured pause; its unpause and the next same-type request
            // then follow the normal release / RNG / journal path.
            Audio.CompleteFoleyReplay(snapshot.FoleyPending, snapshot.FoleyLiveVoices, snapshot.FoleyCapturedUnixMsec);
            foleyReplayCompleted = true;
        }
        catch (Exception exception)
        {
            error = "resume replay threw: " + exception;
            return false;
        }
        finally
        {
            if (!foleyReplayCompleted)
                Audio.CompleteFoleyReplay(Array.Empty<FoleyPendingRelease>());
            _replayingResume = false;
            _resumeRecording = true;
            if (error.Length == 0)
            {
                _resumeActions.Clear();
                foreach (var action in snapshot.Actions)
                    _resumeActions.Add(action.Clone());
            }
            else
            {
                _resumeActions.Clear();
                _resumeActions.AddRange(recordedSoFar);
            }
        }
        _deferResumeAudio = false;
        Audio.SetOutputSilent(false);
        if (snapshot.Phase == nameof(LevelPhase.Chooser))
        {
            _restoredChooserSelection.Clear();
            _restoredChooserSelection.AddRange(snapshot.ChooserSelection);
        }
        if (_battleMusicStarted)
        {
            var music = Definition.Music;
            Audio.PlayLevelMusic(music.Track, music.LoopOffsetSeconds, (float)music.VolumeDb, 0.5f);
        }
        GD.Print($"LEVEL resume replay ok tick={Tick} timeline={TimelineTick} battle={BattleTick} " +
                 $"sun={_battleSun} plants={_plantsPlaced} wave={_waveIndex} selected={_selectedCard} " +
                 $"actions={snapshot.Actions.Count} phase={Phase}" +
                 (_restoredChooserSelection.Count > 0
                     ? $" chooserSelection=[{string.Join(",", _restoredChooserSelection)}]"
                     : string.Empty));
        return true;
    }

    /// <summary>Consume the captured frozen-Intro wait budget as silent wait ticks before the target phase.</summary>
    private void AlignReplayFrozenIntroWait(int expectedPhaseStartTick, int remainingSteps, int beforeSkipTick, string label)
    {
        var waitTicks = expectedPhaseStartTick - (Tick + remainingSteps);
        if (waitTicks <= 0)
            return;
        for (var w = 0; w < waitTicks; w++)
            ReplayFrozenDaveIntroWaitTick();
        GD.Print($"LEVEL resume replay Dave skip tick={beforeSkipTick}->{Tick} wait={waitTicks} remaining={remainingSteps} " +
                 $"{label}={expectedPhaseStartTick}");
    }

    /// <summary>Intro Steps still needed after the replay-only Dave skip to reach the seed-chooser freeze.</summary>
    private int ReplayStepsToChooserAfterDaveSkip()
    {
        if (Phase != LevelPhase.Intro || !ChooserEnabled)
            return 0;
        if (_daveScriptActiveAtStart && Definition.Dave is { NonScrollingCutscene: true } && TimelineTick <= 4000)
        {
            var toEarlyLeave = Math.Max(0, (4000 - TimelineTick) / 10);
            var afterJump = Math.Max(0, (ChooserEntryTick - (6000 + _daveShiftTicks) + 9) / 10);
            return toEarlyLeave + afterJump;
        }
        return Math.Max(0, (ChooserEntryTick - TimelineTick + 9) / 10);
    }

    /// <summary>r68: Steps still needed from the post-Dave-skip Intro to Battle, with no further waits.</summary>
    private int ReplayStepsToBattleAfterDaveSkip()
    {
        if (Phase != LevelPhase.Intro)
            return 0;
        if (_daveScriptActiveAtStart && Definition.Dave is { NonScrollingCutscene: true } && TimelineTick <= 4000)
        {
            var toEarlyLeave = Math.Max(0, (4000 - TimelineTick) / 10);
            var afterJump = Math.Max(0, (BattleStartTick - IntroEndTick) / 10);
            return toEarlyLeave + afterJump;
        }
        return Math.Max(0, (BattleStartTick - TimelineTick) / 10);
    }

    /// <summary>
    /// r68: one silent Intro Step without cutscene-time advance, used only by resume replay to
    /// reproduce extra frozen ticks a player spent in Dave dialogue/tutorial. Dave was locally
    /// consumed already (pending start cleared, phase Off), so dialogue cannot re-open.
    /// </summary>
    private void ReplayFrozenDaveIntroWaitTick()
    {
        Tick++;
        Bridge.Tick(Tick);
        AdvanceMowers();
        DaveOnIntroStep();
        AdvanceAudioTimeline();
        if (Phase == LevelPhase.Intro)
            AdvanceGraveTimelineTick();
    }

    private bool ApplyResumeActions(Dictionary<int, Queue<LevelResumeAction>> buckets, int tick, out string error)
    {
        error = string.Empty;
        if (!buckets.TryGetValue(tick, out var queue))
            return true;
        while (queue.Count > 0)
        {
            var action = queue.Dequeue();
            bool ok;
            switch (action.Kind)
            {
                case "select":
                    ok = SelectBattleCard(action.A) && _selectedCard == action.A;
                    break;
                case "cancel":
                    ok = _selectedCard >= 0 || _shovelSelected;
                    if (ok) CancelBattleSelection();
                    ok = ok && _selectedCard < 0 && !_shovelSelected;
                    break;
                case "plant":
                    ok = TryPlant(action.A, action.B, action.C);
                    break;
                case "shovel":
                    ok = _shovelSelected || SelectShovel();
                    break;
                case "dig":
                    ok = _shovelSelected && TryUseShovelAt(new Vector2(action.X, action.Y));
                    break;
                case "sun":
                    ok = CollectSunAt(new Vector2(action.X, action.Y));
                    break;
                case "coin":
                    ok = CollectCoinAt(new Vector2(action.X, action.Y));
                    break;
                case "award":
                    ok = CollectLevelAward();
                    break;
                case "chooser":
                    ok = Phase == LevelPhase.Chooser && action.Items.Count > 0;
                    if (ok) ConfirmChooser(action.Items);
                    ok = ok && Phase != LevelPhase.Chooser;
                    break;
                case "skipintro":
                    ok = Phase == LevelPhase.Intro;
                    if (ok) SkipIntro();
                    break;
                case "hammer":
                {
                    // r55: MouseDownWhackAZombie is an input like any other: re-run the exact
                    // same HammerAt path (hit test, helmet/kill, DieWithLoot, DropLootPiece RNG,
                    // loot suns, cues/events, cursor clear) at this tick in recorded order.
                    // HammerAt returns false for a miss as well as for a refused click, so
                    // require the accepted-swing counter to advance: misses are valid replays
                    // (they consumed the swing clock/cue), refused clicks are not.
                    var swingsBefore = _whackSwingCount;
                    HammerAt(new Vector2(action.X, action.Y));
                    ok = _whackSwingCount == swingsBefore + 1;
                    break;
                }
                default:
                    ok = false;
                    break;
            }
            if (!ok)
            {
                error = $"'{action.Kind}' rejected at tick {tick} " +
                        $"(a={action.A},b={action.B},c={action.C},x={action.X:F3},y={action.Y:F3})";
                return false;
            }
        }
        buckets.Remove(tick);
        return true;
    }

    private void LogResumeAction(string kind, int a = 0, int b = 0, int c = 0, float x = 0f, float y = 0f,
        IEnumerable<string>? items = null)
    {
        if (!_resumeRecording || _replayingResume)
            return;
        _resumeActions.Add(new LevelResumeAction
        {
            AtTick = Tick,
            Kind = kind,
            A = a,
            B = b,
            C = c,
            X = x,
            Y = y,
            Items = items == null ? new List<string>() : new List<string>(items),
        });
    }
}
