using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using PVZGodotZP.Core;
using PVZGodotZP.Actors;

namespace PVZGodotZP.Level;

public sealed partial class LevelRuntime
{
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

    /// <summary>r100: pure DTO/codec/validation lives in PVZGodotZP.Core (LevelMidlevelCodec);
    /// these static entry points keep the historical LevelRuntime API for callers and probes.</summary>
    public static bool TryParseMidlevelSnapshot(string? payload, out LevelMidlevelSnapshot snapshot, out string error)
        => LevelMidlevelCodec.TryParse(payload, out snapshot, out error);

    public static string SerializeMidlevelSnapshot(LevelMidlevelSnapshot snapshot)
        => LevelMidlevelCodec.Serialize(snapshot);

    private static bool ValidateSnapshot(LevelMidlevelSnapshot snapshot, out string error)
        => LevelMidlevelCodec.Validate(snapshot, out error);

    /// <summary>Captures the current mid-level state: Battle, or the seed-chooser freeze before the
    /// first battle tick (the chooser is a mid-level UI pause of the Intro cutscene; leaving from it
    /// must save just like leaving from the board). The optional <paramref name="chooserSelection"/>
    /// is the scene's ordered pending pick list while Phase == Chooser (r90); other phases store
    /// an empty list.</summary>
    public bool TryCaptureMidlevelSnapshot(out LevelMidlevelSnapshot snapshot, out string error,
        IReadOnlyList<string>? chooserSelection = null, string chooserImitaterTargetId = "")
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
            ScaryPotterStage = _scaryPotterStage,
            ScaryPotterPots = ScaryPotterPotCount,
            ScaryPotterNextStageCounter = _scaryPotterNextStageCounter,
            ScaryPotterMalletState = _scaryPotterMalletState,
            ScaryPotterMalletAge = _scaryPotterMalletAge + 1,
            ScaryPotterUsableSeeds = _usableSeedPackets.Count,
            ScaryPotterRakeChargesInitial = _scaryPotterRakeChargesAtStart,
            ScaryPotterRakeCharges = _scaryPotterRakeCharges,
            ScaryPotterRakeCount = _scaryPotterRakes.Count(r => r.IsAlive),
            SurvivalStage = _survivalStage,
            SurvivalNextStageCounter = _survivalNextStageCounter,
            LastStandStage = _lastStandStage,
            LastStandOnslaught = _lastStandOnslaught,
            LastStandNextStageCounter = _lastStandNextStageCounter,
            LastStandStateCounter = _lastStandStateCounter,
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
            ChooserImitaterTargetId = Phase == LevelPhase.Chooser
                ? (NormalizeImitaterTarget(chooserSelection ?? Array.Empty<string>(), chooserImitaterTargetId) is { Length: > 0 } chooserTarget ? chooserTarget : null)
                : null,
            // r109: record the same-wave stagger this run actually used (0 for a legacy replay).
            WaveSpawnStaggerTicks = _legacyWaveSpawnTiming ? 0 : _waveSpawnStaggerTicks,
            BattleUpdateOnTransitionTick = _battleUpdateOnTransitionTick,
            PlantsFirstTickOrder = _plantsFirstTickOrder,
            // v1.1.6 V116-save: deterministic IZ / WNB summaries (null for other board modes).
            IZombie = IZombieActive ? ExportIZombieResume() : null,
            WallnutBowling = WallnutBowlingActive ? ExportWallnutBowlingResume() : null,
            // v1.1.6 V116-save: full gameplay-state digest; old snapshots without it stay valid.
            StateDigest = ComputeResumeStateDigest(),
            SimulationClockTick = SimulationClockTick,
            ChooserEntrySimClockTick = ChooserEntrySimClockTick,
            RngState = Rng.ExportState(),
            RngIndex = Rng.StateIndex,
            EffectCounter = _effectCounter,
            OutOfMoneyCounter = _outOfMoneyCounter,
            StormyState = (int)_stormyState,
            StormyStateCounter = _stormyStateCounter,
            RainCounter = _rainCounter,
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
        _restoredChooserImitaterTargetId = string.Empty;
        if (_replayingResume)
        {
            error = "already replaying a resume";
            return false;
        }
        if (!ValidateSnapshot(snapshot, out error))
            return false;
        // r109: the snapshot carries the same-wave stagger interval of the captured run. Every
        // pre-r109 payload omits it (0) -> replay with the old all-at-once wave algorithm so old
        // mid-level saves (and the frozen 30 save-replay goldens) stay bit-identical.
        _legacyWaveSpawnTiming = snapshot.WaveSpawnStaggerTicks <= 0;
        _replayedWaveSpawnStaggerTicks = snapshot.WaveSpawnStaggerTicks;
        _waveSpawnStaggerTicks = _legacyWaveSpawnTiming ? 0 : snapshot.WaveSpawnStaggerTicks;
        // r141 review6 F-08 follow-up: absent/false = legacy snapshot captured before the
        // transition tick ran the full Battle update. Replaying it with the new convention would
        // add one extra BattleTick (state mismatch) and shift the Dave frozen-wait alignment by
        // one tick (chooser levels then reach Chooser before the recorded chooser action tick).
        _battleUpdateOnTransitionTick = snapshot.BattleUpdateOnTransitionTick;
        _pendingWaveSpawns.Clear();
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
        // v1.1.6 V116-save: modes whose constructor enters Battle directly (Wall-nut Bowling,
        // Wall-nut Bowling Extreme, Whack-a-Zombie, ...) call StartBattle() while the runtime is
        // being constructed, so a pristine replay base already has _battleMusicStarted=true
        // with Tick==0 (Step has not run; InitializeBattle ran once, exactly like the capture
        // run). Only that construction-time direct-Battle state is exempt. A progressed run
        // (Tick != 0), a removed street preview, or battle music on while not in a Tick==0
        // Battle phase is still rejected.
        var directBattleAtConstruction = Tick == 0 && BattleTick == 0 && Phase == LevelPhase.Battle;
        if (Tick != 0 || _previewRemoved || (_battleMusicStarted && !directBattleAtConstruction))
        {
            error = "resume replay requires a freshly constructed runtime";
            return false;
        }
        if (snapshot.Actions.Count > 0 && snapshot.Actions[0].AtTick < 0)
        {
            error = "resume action tick out of range";
            return false;
        }

        // R73 review12 / F08-style additive snapshot mode: absent/false = old snapshot, replay
        // with legacy dictionary insertion tick order; true = source plants→zombies order. Apply
        // only after validation/fresh-runtime guards so a rejected replay cannot mutate the live
        // bridge; remember it for later captures of this resumed session.
        var previousPlantsFirstOrder = _plantsFirstTickOrder;
        var orderBridge = Bridge as ActorSceneBridge;
        var previousBridgeLegacy = orderBridge?.PreserveLegacyInsertionTickOrder ?? false;
        _plantsFirstTickOrder = snapshot.PlantsFirstTickOrder;
        if (orderBridge is not null)
            orderBridge.PreserveLegacyInsertionTickOrder = !_plantsFirstTickOrder;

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
                    action.AtTick < LevelMidlevelCodec.BattleStartGlobalTick(snapshot));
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
                        // v1.1.6 V116-saves: the live run's frozen-Intro wait ticks are full
                        // 100 Hz Step() ticks (Stormy Night/UpdateRain shared-RNG draws, weather
                        // timers, effect systems, Bridge.Tick, mowers, Dave/audio timeline), while
                        // Tick keeps advancing even though TimelineTick is frozen. Reproduce that
                        // wait budget BEFORE the replay-only Dave skip by running real Step()
                        // ticks, instead of fast-forwarding Tick and dropping the side effects
                        // (the old helper reset the shared RNG stream at the first post-freeze
                        // draw, so Stormy Night 4-10 wave/conveyor/plant state diverged).
                        var frozenWaitTicks = 0;
                        if (snapshot.Phase == nameof(LevelPhase.Battle) && snapshot.BattleTick >= 0)
                        {
                            frozenWaitTicks = LevelMidlevelCodec.BattleStartGlobalTick(snapshot) -
                                (Tick + ReplayStepsToBattleAfterDaveSkip());
                        }
                        else if (snapshot.Phase == nameof(LevelPhase.Chooser) && snapshot.BattleTick == 0 && ChooserEnabled)
                        {
                            frozenWaitTicks = snapshot.TargetTick - (Tick + ReplayStepsToChooserAfterDaveSkip());
                        }
                        if (frozenWaitTicks > 0)
                        {
                            for (var w = 0; w < frozenWaitTicks; w++)
                                Step();
                            GD.Print($"LEVEL resume replay frozen-Intro wait at tick={beforeSkipTick} fullSteps={frozenWaitTicks} -> tick={Tick}");
                        }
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
                            // and the snapshot knows the Battle start global tick through the codec
                            // (new: TargetTick-BattleTick+1; legacy: TargetTick-BattleTick).
                            // Align that wait budget in place before resuming normal Step progression so
                            // action AtTick values and all later hammer/replay timing stay aligned.
                            if (snapshot.Phase == nameof(LevelPhase.Battle) && snapshot.BattleTick >= 0)
                            {
                                AlignReplayFrozenIntroWait(LevelMidlevelCodec.BattleStartGlobalTick(snapshot),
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
            if (ScaryPotterActive)
            {
                if (_scaryPotterStage != snapshot.ScaryPotterStage ||
                    ScaryPotterPotCount != snapshot.ScaryPotterPots ||
                    _scaryPotterNextStageCounter != snapshot.ScaryPotterNextStageCounter ||
                    _scaryPotterMalletState != snapshot.ScaryPotterMalletState ||
                    _scaryPotterMalletAge + 1 != snapshot.ScaryPotterMalletAge ||
                    _usableSeedPackets.Count != snapshot.ScaryPotterUsableSeeds ||
                    _scaryPotterRakeChargesAtStart != snapshot.ScaryPotterRakeChargesInitial ||
                    _scaryPotterRakeCharges != snapshot.ScaryPotterRakeCharges ||
                    _scaryPotterRakes.Count(r => r.IsAlive) != snapshot.ScaryPotterRakeCount)
                {
                    error = "resume replay ScaryPotter state mismatch: " +
                            $"stage={_scaryPotterStage}/{snapshot.ScaryPotterStage} pots={ScaryPotterPotCount}/{snapshot.ScaryPotterPots} " +
                            $"counter={_scaryPotterNextStageCounter}/{snapshot.ScaryPotterNextStageCounter} " +
                            $"mallet={_scaryPotterMalletState}/{snapshot.ScaryPotterMalletState}@{_scaryPotterMalletAge}/{snapshot.ScaryPotterMalletAge} " +
                            $"usable={_usableSeedPackets.Count}/{snapshot.ScaryPotterUsableSeeds} " +
                            $"rakeCharges={_scaryPotterRakeCharges}/{snapshot.ScaryPotterRakeCharges} " +
                            $"rakeCount={_scaryPotterRakes.Count(r => r.IsAlive)}/{snapshot.ScaryPotterRakeCount}";
                    return false;
                }
            }
            // R165 survival: the 500-tick stage-clear / repick chooser must replay to the same stage.
            if (IsSurvivalMode && (_survivalStage != snapshot.SurvivalStage ||
                                   _survivalNextStageCounter != snapshot.SurvivalNextStageCounter))
            {
                error = "resume replay survival state mismatch: " +
                        $"stage={_survivalStage}/{snapshot.SurvivalStage} " +
                        $"nextStageCounter={_survivalNextStageCounter}/{snapshot.SurvivalNextStageCounter}";
                return false;
            }
            // v1.0.21 LAST_STAND: replay must rebuild the same stage, onslaught state and
            // counters; the onslaught button clicks are replayed as "onslaught" actions.
            if (IsLastStandMode && (_lastStandStage != snapshot.LastStandStage ||
                                    _lastStandOnslaught != snapshot.LastStandOnslaught ||
                                    _lastStandNextStageCounter != snapshot.LastStandNextStageCounter ||
                                    _lastStandStateCounter != snapshot.LastStandStateCounter))
            {
                error = "resume replay last stand state mismatch: " +
                        $"stage={_lastStandStage}/{snapshot.LastStandStage} " +
                        $"onslaught={_lastStandOnslaught}/{snapshot.LastStandOnslaught} " +
                        $"nextStageCounter={_lastStandNextStageCounter}/{snapshot.LastStandNextStageCounter} " +
                        $"stateCounter={_lastStandStateCounter}/{snapshot.LastStandStateCounter}";
                return false;
            }
            if (IZombieActive && snapshot.IZombie is { } izExpected)
            {
                var izMismatch = DescribeIZombieReplayMismatch(izExpected);
                if (izMismatch.Length > 0)
                {
                    error = "resume replay IZombie state mismatch: " + izMismatch;
                    return false;
                }
            }
            // v1.1.6 V116-save: WNB replay must rebuild the same rolling nuts + plant actor
            // handles, same belt counters/last card and the same belt packets. A snapshot from
            // before this field (null) skips the mode-specific comparison for compatibility.
            if (WallnutBowlingActive && snapshot.WallnutBowling is { } wnbCheck)
            {
                var wnbMismatch = DescribeWallnutBowlingReplayMismatch(wnbCheck);
                if (wnbMismatch.Length > 0)
                {
                    error = "resume replay WallnutBowling state mismatch: " + wnbMismatch;
                    return false;
                }
            }
            // v1.1.6 V116-save: presentation/weather state advanced by chooser/pause real time is
            // restored exactly (not validated by the strict digest). The RNG stream must be
            // restored before future draws; malformed stored RNG state rejects the snapshot.
            if (snapshot.RngState is { Length: 624 } savedRng && snapshot.RngIndex is int savedRngIndex)
            {
                if (!_rng.TryRestoreState(savedRng, savedRngIndex))
                {
                    error = "resume RNG state is invalid";
                    return false;
                }
            }
            if (snapshot.EffectCounter is int savedEffectCounter) _effectCounter = savedEffectCounter;
            if (snapshot.OutOfMoneyCounter is int savedOutOfMoney) _outOfMoneyCounter = savedOutOfMoney;
            if (snapshot.StormyState is int savedStormyState) _stormyState = (StormyNightState)savedStormyState;
            if (snapshot.StormyStateCounter is int savedStormyCounter) _stormyStateCounter = savedStormyCounter;
            if (snapshot.RainCounter is int savedRainCounter) _rainCounter = savedRainCounter;
            // v1.1.6 V116-save: compare the full gameplay-state digest when present. Older
            // snapshots omit it and retain their previous summary-only validation.
            if (!string.IsNullOrEmpty(snapshot.StateDigest))
            {
                var actualDigest = ComputeResumeStateDigest();
                if (!string.Equals(actualDigest, snapshot.StateDigest, StringComparison.Ordinal))
                {
                    var actorCount = (Bridge as IActorCombatBridge)?.SnapshotActors().Count ?? -1;
                    error = $"resume replay state digest mismatch: expected={snapshot.StateDigest} replayed={actualDigest} " +
                            $"rng={Rng.StateHash():x16} actors={actorCount} cards={_battleCards.Count} " +
                            $"projectiles={_projectiles.Count} suns={_suns.Count} coins={_coins.Count} mowers={_mowers.Count} " +
                            $"sections={ResumeDigestSections}";
                    return false;
                }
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
                // v1.1.6 V116-saves: replay uses Step() directly, so the separate runtime SimClock
                // (UI timers / chooser animation ages) must be restored to the captured value.
                _clock.Reset();
                _clock.StepTicks(snapshot.SimulationClockTick ?? snapshot.TargetTick);
                if (snapshot.ChooserEntrySimClockTick is int chooserEntryClock)
                    ChooserEntrySimClockTick = chooserEntryClock;
                _resumeActions.Clear();
                foreach (var action in snapshot.Actions)
                    _resumeActions.Add(action.Clone());
            }
            else
            {
                _resumeActions.Clear();
                _resumeActions.AddRange(recordedSoFar);
                // R75 REVIEW13-VIS-02: late validation/action failure rolls the tick-order
                // mode back with the other replay state; the live bridge is not left legacy
                // while the runtime still reports source plants-first.
                _plantsFirstTickOrder = previousPlantsFirstOrder;
                if (orderBridge is not null)
                    orderBridge.PreserveLegacyInsertionTickOrder = previousBridgeLegacy;
            }
        }
        _deferResumeAudio = false;
        Audio.SetOutputSilent(false);
        if (snapshot.Phase == nameof(LevelPhase.Chooser))
        {
            _restoredChooserSelection.Clear();
            _restoredChooserSelection.AddRange(snapshot.ChooserSelection);
            _restoredChooserImitaterTargetId = NormalizeImitaterTarget(snapshot.ChooserSelection,
                snapshot.ChooserImitaterTargetId ?? string.Empty);
        }
        if (_battleMusicStarted)
        {
            var music = Definition.Music;
            if (IsStormyNight)
                Audio.StopMusic(0f);
            else
                Audio.PlayLevelMusic(music.Track, music.LoopOffsetSeconds, (float)music.VolumeDb, 0.5f);
        }
        else if (snapshot.Phase == nameof(LevelPhase.Chooser))
        {
            // r108: the silent replay constructor deliberately skipped the intro/preview tune.
            // Once replay ends and audio is live again, a restored chooser must resume the
            // original preview music exactly like a fresh run (same data block, same Dave
            // override / loop offset). Without this, Continue Game reopened the chooser mute
            // until battle music. No save field or snapshot schema changes.
            StartPreviewMusic();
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
                    ok = _selectedCard >= 0 || _shovelSelected || UsableSeedInHand;
                    if (ok) CancelBattleSelection();
                    ok = ok && _selectedCard < 0 && !_shovelSelected && !UsableSeedInHand;
                    break;
                case "plant":
                    // v1.1.6 V116-save: WNB cards are placed through the board mode, exactly
                    // like a real card click (TryPlantSelected -> WallnutBowlingMode.TryUseCard):
                    // rolls the nut speed from the shared board RNG, removes the conveyor packet,
                    // spawns the real P_04/P_50/P_51 plant actor, increments PlantsPlaced and
                    // clears SelectedCard. The old generic TryPlant path rejected
                    // EXPLODE_O_NUT/GIANT_WALLNUT (their cards have no ActorId) and silently
                    // planted a static WALL_NUT (no BowlingNutState) for the plain card.
                    ok = WallnutBowlingActive
                        ? _selectedCard == action.A && _boardMode.TryUseCard(action.A, action.B, action.C)
                        : TryPlant(action.A, action.B, action.C);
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
                case "pot":
                    ok = ScaryPotterClickAt(new Vector2(action.X, action.Y));
                    break;
                case "useed":
                    ok = TryCollectUsableSeedAt(new Vector2(action.X, action.Y));
                    break;
                case "uplant":
                    ok = TryPlantUsableSeedAt(action.A, action.B);
                    break;
                case "chooser":
                    ok = Phase == LevelPhase.Chooser && action.Items.Count > 0;
                    if (ok) ConfirmChooser(action.Items, action.ImitaterTargetId ?? string.Empty);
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
                case "onslaught":
                    // v1.0.21 LAST_STAND store-button click (Board::MouseDown 4742-4749).
                    // Replays the same production path; LastStandButtonAvailable must hold at
                    // the recorded tick exactly as it did in the captured run.
                    ok = TryStartLastStandOnslaught();
                    break;
                case "beghcard":
                    // v1.1.4 V114-save Beghouled seed-bank purchase (Shuffle / Crater / upgrade).
                    // Production accepted paths always spend the card cost; denied/no-op clicks
                    // were never journaled, so require the banked sun to decrease.
                    ok = BeghouledActive && Phase == LevelPhase.Battle &&
                        action.A >= 0 && action.A < _battleCards.Count && SpendableSun >= _battleCards[action.A].Cost;
                    if (ok)
                    {
                        var sunBefore = _battleSun;
                        BeghouledCardClicked(action.A);
                        ok = _battleSun < sunBefore;
                    }
                    break;
                case "beghswap":
                    // A,B = dragged-from cell; C = toX; X = toY. Re-run the same validated swap.
                    ok = BeghouledActive && Phase == LevelPhase.Battle && !BeghouledTwist &&
                        action.A >= 0 && action.A < BeghouledCols &&
                        action.B >= 0 && action.B < BeghouledRows &&
                        action.C >= 0 && action.C < BeghouledCols &&
                        float.IsFinite(action.X) && MathF.Truncate(action.X) == action.X &&
                        action.X >= 0 && action.X < BeghouledRows;
                    if (ok) ok = BeghouledExecuteSwap(action.A, action.B, action.C, (int)action.X);
                    break;
                case "beghrot":
                    // A,B = top-left of the 2x2 Twist square. Re-run the same validated rotation.
                    ok = BeghouledActive && BeghouledTwist && Phase == LevelPhase.Battle &&
                        action.A >= 0 && action.A < BeghouledCols - 1 &&
                        action.B >= 0 && action.B < BeghouledRows - 1;
                    if (ok) ok = BeghouledExecuteTwist(action.A, action.B);
                    break;
                case "slotpull":
                    // v1.1.4 V114-save Slot Machine handle pull; same production click path.
                    ok = SlotMachineActive && Phase == LevelPhase.Battle && !_slotMachineRolling;
                    if (ok)
                    {
                        var rollsBefore = _slotMachineRollCount;
                        ok = TryPullSlotMachineHandle(SlotMachineHandleRect.GetCenter()) &&
                            _slotMachineRollCount == rollsBefore + 1 && _slotMachineRolling;
                    }
                    break;
                case "stormpause":
                    // v1.1.6 V116-saves: paused Stormy Night updates changed storm state/counter
                    // and consumed C shared-RNG draws at this gameplay Tick. Restore both so
                    // subsequent rain/thunder draws and actor evolution match the live run.
                    ok = IsStormyNight && action.A >= 0 && action.A <= 64 && action.B >= 0 &&
                        action.C >= 0 && action.C <= 100_000;
                    if (ok)
                    {
                        _stormyState = (StormyNightState)action.A;
                        _stormyStateCounter = action.B;
                        _rng.Skip(action.C);
                    }
                    break;
                case "rngskip":
                    // v1.1.6 V116-saves: discard shared-RNG draws consumed by real-time paused
                    // Stormy Night updates, journaled at the pause Tick so pre-pause actor state
                    // and post-pause gameplay RNG stream both match.
                    ok = action.A > 0 && action.A <= 100_000;
                    if (ok) _rng.Skip(action.A);
                    break;
                case "wtut":
                    // v1.1.6 V116-saves Whack-a-Zombie tutorial packet click (completes the
                    // BEFORE_PICK_SEED/PICK_SEED tutorial exactly once when the state changes).
                    ok = WhackAZombieActive && WhackTutorialState is WhackTutorialRules.BeforePickSeed or WhackTutorialRules.PickSeed;
                    if (ok)
                    {
                        NotifyWhackTutorialPacketClicked();
                        ok = WhackTutorialState == WhackTutorialRules.Completed;
                    }
                    break;
                case "slotpacket":
                    // v1.1.6 V116-saves Slot Machine fixed packet click (advice + rollCount clamp).
                    ok = SlotMachineActive && Phase == LevelPhase.Battle && !_slotMachineRolling &&
                        !SlotMachineLevelAwardDropped && action.A >= 0 && action.A < 3;
                    if (ok)
                    {
                        TryClickSlotMachinePacket(SlotMachinePacketRect(action.A).GetCenter(), out var packetConsumed);
                        ok = packetConsumed;
                    }
                    break;
                case "spdave":
                    // v1.1.6 V116-saves Scary Potter battle Dave line advance (click/Space/Enter).
                    ok = ScaryPotterActive && ScaryPotterBattleDaveDialogueActive;
                    if (ok) ok = AdvanceScaryPotterDaveDialogue();
                    break;
                case "useeddrop":
                    // v1.1.6 V116-saves usable seed (Scary Potter / Raining Seeds / Slot) dropped
                    // by an off-board or non-plantable left click.
                    ok = UsableSeedInHand;
                    if (ok) ok = DropUsableSeedFromInput();
                    break;
                case "cobpick":
                    // v1.1.6 V116-saves Cob Cannon READY target pick.
                    ok = Phase == LevelPhase.Battle && !CobCannonTargeting &&
                        float.IsFinite(action.X) && float.IsFinite(action.Y) &&
                        action.X >= -1000f && action.X <= 2000f && action.Y >= -1000f && action.Y <= 2000f;
                    if (ok)
                    {
                        TryPickCobCannonAt(new Vector2(action.X, action.Y));
                        ok = CobCannonTargeting;
                    }
                    break;
                case "cobfire":
                    ok = CobCannonTargeting && float.IsFinite(action.X) && float.IsFinite(action.Y) &&
                        action.X >= -1000f && action.X <= 2000f && action.Y >= -1000f && action.Y <= 2000f;
                    if (ok)
                    {
                        var firesBefore = _cobCannonFireSerial;
                        TryFireCobCannonTargetAt(new Vector2(action.X, action.Y));
                        ok = _cobCannonFireSerial == firesBefore + 1 && !CobCannonTargeting;
                    }
                    break;
                case "cobcancel":
                    ok = CobCannonTargeting;
                    if (ok) ok = CancelCobCannonTargetingFromInput() && !CobCannonTargeting;
                    break;
                case "survivalfade":
                    // v1.1.4 V114-save: survival 500-tick stage-clear fade start (1051
                    // Board::FadeOutLevel 1951-1962). Idempotent when the natural last-enemy
                    // trigger already started it at this tick.
                    SurvivalBeginStageFadeOut();
                    ok = _survivalFadeOutStarted;
                    break;
                case "izpick":
                    // v1.1.4 V114-save I,Zombie packet pick: same production path as the click.
                    ok = IZombieActive && Phase == LevelPhase.Battle && _izombieSelectedSlot < 0 &&
                        action.A >= 0 && action.A < _battleCards.Count &&
                        _battleCards[action.A].CooldownTicks <= 0 && SpendableSun >= _battleCards[action.A].Cost;
                    if (ok)
                    {
                        IZombieCardClicked(action.A);
                        ok = _izombieSelectedSlot == action.A;
                    }
                    break;
                case "izcancel":
                    // Clicking the held packet again / right-click / off-board click drops it.
                    ok = _izombieSelectedSlot >= 0;
                    if (ok)
                    {
                        IZombieCardClicked(_izombieSelectedSlot);
                        ok = _izombieSelectedSlot < 0;
                    }
                    break;
                case "izplace":
                    // v1.1.4 V114-save I,Zombie placement: click the recorded grid cell through
                    // the production board-click path (same sun spend, RNG spawn roll and events).
                    ok = IZombieActive && Phase == LevelPhase.Battle && _izombieSelectedSlot >= 0 &&
                        action.B >= 0 && action.B < BoardGeometry.Columns && action.C >= 0 && action.C < Plan.Rows;
                    if (ok)
                    {
                        var placedBefore = _izombieZombiesPlaced;
                        var cellX = BoardGeometry.GridToPixelX(action.B) + 40f;
                        var cellY = BoardGeometry.GridToPixelY(action.B, action.C, Plan.Terrain) + 50f;
                        ok = IZombieBoardClick(new Vector2(cellX, cellY));
                        ok = ok && _izombieZombiesPlaced == placedBefore + 1 && _izombieSelectedSlot < 0;
                    }
                    break;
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

    // ---- v1.1.6 V116-save: I,Zombie resume summary ---------------------------------------
    private LevelIZombieResume ExportIZombieResume() => new()
    {
        Stage = _izombieStage,
        NextStageCounter = _izombieNextStageCounter,
        Score = _izombieScore,
        ClearedStages = _izombieClearedStages,
        SelectedSlot = _izombieSelectedSlot,
        ZombiesPlaced = _izombieZombiesPlaced,
        BrainsEaten = _izombieBrainsEaten,
        BrainsLeft = IZombieBrainsLeft,
        PlantsSpawned = _izombiePlantsSpawned,
        EndlessAwardPending = _izombieEndlessAwardPending,
        ReplayAwardPending = _izombieReplayAwardPending,
        AwardSpawned = _izombieAwardSpawned,
    };

    private string DescribeIZombieReplayMismatch(LevelIZombieResume expected)
    {
        var a = ExportIZombieResume();
        var parts = new List<string>();
        if (a.Stage != expected.Stage) parts.Add($"stage={a.Stage}/{expected.Stage}");
        if (a.NextStageCounter != expected.NextStageCounter) parts.Add($"nextCounter={a.NextStageCounter}/{expected.NextStageCounter}");
        if (a.Score != expected.Score) parts.Add($"score={a.Score}/{expected.Score}");
        if (a.ClearedStages != expected.ClearedStages) parts.Add($"cleared={a.ClearedStages}/{expected.ClearedStages}");
        if (a.SelectedSlot != expected.SelectedSlot) parts.Add($"selected={a.SelectedSlot}/{expected.SelectedSlot}");
        if (a.ZombiesPlaced != expected.ZombiesPlaced) parts.Add($"zombiesPlaced={a.ZombiesPlaced}/{expected.ZombiesPlaced}");
        if (a.BrainsEaten != expected.BrainsEaten) parts.Add($"brainsEaten={a.BrainsEaten}/{expected.BrainsEaten}");
        if (a.BrainsLeft != expected.BrainsLeft) parts.Add($"brainsLeft={a.BrainsLeft}/{expected.BrainsLeft}");
        if (a.PlantsSpawned != expected.PlantsSpawned) parts.Add($"plants={a.PlantsSpawned}/{expected.PlantsSpawned}");
        if (a.EndlessAwardPending != expected.EndlessAwardPending) parts.Add("endlessAwardFlag");
        if (a.ReplayAwardPending != expected.ReplayAwardPending) parts.Add("replayAwardFlag");
        if (a.AwardSpawned != expected.AwardSpawned) parts.Add("awardSpawnedFlag");
        return string.Join("; ", parts);
    }

    // ---- v1.1.6 V116-save: Wall-nut Bowling resume summary -------------------------------

    /// <summary>Exports the WNB mode summary (rolling nuts + their real plant actor handles,
    /// raw belt counters/last card, belt packets). Cloned so later ticks cannot mutate it.</summary>
    private LevelWallnutBowlingResume ExportWallnutBowlingResume()
    {
        var state = new LevelWallnutBowlingResume
        {
            NextNutId = _nextBowlingNutId,
            ConveyorCounter = ConveyorCounter,
            ConveyorBeltCounter = ConveyorBeltCounter,
            LastCardId = ConveyorLastCardId,
            StripeVisible = BowlingStripeVisible,
        };
        foreach (var nut in BowlingNuts)
        {
            state.Nuts.Add(new LevelWallnutBowlingNut
            {
                Id = nut.Id, CardId = nut.CardId, Explosive = nut.Explosive, Giant = nut.Giant,
                X = nut.X, Y = nut.Y, Row = nut.Row, Direction = nut.Direction,
                RateFps = nut.RateFps, AnimTime = nut.AnimTime,
                RenderOrder = nut.RenderOrder, RenderRow = nut.RenderRow,
                ActorHandle = nut.ActorHandle,
                LaunchCounter = nut.LaunchCounter,
            });
        }
        foreach (var card in _battleCards)
        {
            state.Cards.Add(new LevelWallnutBowlingCard
            {
                Slot = card.Slot, CardId = card.CardId, SeedId = card.SeedId,
                ActorId = card.ActorId, SeedIndex = card.SeedIndex,
                FromConveyor = card.FromConveyor, Active = card.Active,
                OffsetX = card.OffsetX, CooldownTicks = card.CooldownTicks,
                Cost = card.Cost, RechargeTicks = card.RechargeTicks,
            });
        }
        return state;
    }

    /// <summary>Compares the replayed WNB state with the captured summary. Empty = identical.</summary>
    private string DescribeWallnutBowlingReplayMismatch(LevelWallnutBowlingResume expected)
    {
        var actual = ExportWallnutBowlingResume();
        var parts = new List<string>();
        if (actual.NextNutId != expected.NextNutId)
            parts.Add($"nextNutId={actual.NextNutId}/{expected.NextNutId}");
        if (actual.ConveyorCounter != expected.ConveyorCounter)
            parts.Add($"beltCounter={actual.ConveyorCounter}/{expected.ConveyorCounter}");
        if (actual.ConveyorBeltCounter != expected.ConveyorBeltCounter)
            parts.Add($"beltClock={actual.ConveyorBeltCounter}/{expected.ConveyorBeltCounter}");
        if (!string.Equals(actual.LastCardId, expected.LastCardId, StringComparison.OrdinalIgnoreCase))
            parts.Add($"lastCard={actual.LastCardId}/{expected.LastCardId}");
        if (actual.StripeVisible != expected.StripeVisible)
            parts.Add($"stripe={actual.StripeVisible}/{expected.StripeVisible}");
        if (actual.Nuts.Count != expected.Nuts.Count)
        {
            parts.Add($"nuts={actual.Nuts.Count}/{expected.Nuts.Count}");
        }
        else
        {
            for (var i = 0; i < expected.Nuts.Count; i++)
            {
                var a = actual.Nuts[i];
                var e = expected.Nuts[i];
                if (a.Id != e.Id || a.Explosive != e.Explosive || a.Giant != e.Giant ||
                    !string.Equals(a.CardId, e.CardId, StringComparison.OrdinalIgnoreCase) ||
                    a.Row != e.Row || a.Direction != e.Direction ||
                    a.RenderOrder != e.RenderOrder || a.RenderRow != e.RenderRow ||
                    a.LaunchCounter != e.LaunchCounter ||
                    // ActorHandle is a per-bridge allocation, not persistent identity: a fresh
                    // process or a rebuilt bridge may hand out different numbers. The handle is
                    // still checked below for liveness/geometry against the live replay actor.
                    MathF.Abs(a.X - e.X) > 0.0005f || MathF.Abs(a.Y - e.Y) > 0.0005f ||
                    MathF.Abs(a.RateFps - e.RateFps) > 0.0001f ||
                    MathF.Abs(a.AnimTime - e.AnimTime) > 0.0001f)
                {
                    parts.Add($"nut[{i}] id={a.Id}/{e.Id} card={a.CardId}/{e.CardId} x={a.X:F3}/{e.X:F3} " +
                              $"y={a.Y:F3}/{e.Y:F3} row={a.Row}/{e.Row} dir={a.Direction}/{e.Direction} " +
                              $"launches={a.LaunchCounter}/{e.LaunchCounter} " +
                              $"rate={a.RateFps:F3}/{e.RateFps:F3} anim={a.AnimTime:F4}/{e.AnimTime:F4} " +
                              $"handle={a.ActorHandle}/{e.ActorHandle}");
                    break;
                }
                // The replayed runtime's real plant actor must be alive and carry the same
                // geometry as its rolling nut (P_04/P_50/P_51, hidden presentation).
                if (a.ActorHandle != 0 && Bridge is ActorSceneBridge scene)
                {
                    var actor = scene.TryGetActorState(a.ActorHandle);
                    if (actor is not { IsAlive: true, IsPlant: true })
                    {
                        parts.Add($"nut[{i}] actor handle={a.ActorHandle} missing/dead");
                        break;
                    }
                    var s = actor;
                    if (MathF.Abs(s.X - a.X) > 0.0005f || MathF.Abs(s.Y - a.Y) > 0.0005f || s.Row != a.Row)
                    {
                        parts.Add($"nut[{i}] actor handle={a.ActorHandle} x={s.X:F3}/{a.X:F3} y={s.Y:F3}/{a.Y:F3} row={s.Row}/{a.Row}");
                        break;
                    }
                }
            }
        }
        if (actual.Cards.Count != expected.Cards.Count)
        {
            parts.Add($"cards={actual.Cards.Count}/{expected.Cards.Count}");
        }
        else
        {
            for (var i = 0; i < expected.Cards.Count; i++)
            {
                var a = actual.Cards[i];
                var e = expected.Cards[i];
                if (a.Slot != e.Slot || !string.Equals(a.CardId, e.CardId, StringComparison.OrdinalIgnoreCase) ||
                    !string.Equals(a.SeedId, e.SeedId, StringComparison.OrdinalIgnoreCase) ||
                    !string.Equals(a.ActorId, e.ActorId, StringComparison.OrdinalIgnoreCase) ||
                    a.SeedIndex != e.SeedIndex || a.FromConveyor != e.FromConveyor || a.Active != e.Active ||
                    a.CooldownTicks != e.CooldownTicks || a.Cost != e.Cost || a.RechargeTicks != e.RechargeTicks ||
                    MathF.Abs(a.OffsetX - e.OffsetX) > 0.01f)
                {
                    parts.Add($"card[{i}] slot={a.Slot}/{e.Slot} id={a.CardId}/{e.CardId} offset={a.OffsetX:F2}/{e.OffsetX:F2}");
                    break;
                }
            }
        }
        return string.Join("; ", parts);
    }

    private void LogResumeAction(string kind, int a = 0, int b = 0, int c = 0, float x = 0f, float y = 0f,
        IEnumerable<string>? items = null, string imitaterTargetId = "")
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
            ImitaterTargetId = string.IsNullOrEmpty(imitaterTargetId) ? null : imitaterTargetId,
        });
    }
}
