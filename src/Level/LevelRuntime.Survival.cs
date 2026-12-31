using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.Simulation;

namespace PVZGodotZP.Level;

/// <summary>
/// R165 Survival: the 11 original CHALLENGE_PAGE_SURVIVAL runs. Source anchors are the
/// 1.0.0.1051 Challenge.cpp / Board.cpp survival branches transcribed in
/// <see cref="SurvivalWaveComposer"/> and <see cref="SurvivalCatalog"/>:
///  * Board::GetNumWavesPerSurvivalStage (10 normal / 20 hard+endless), IsFlagWave %10==9;
///  * FadeOutLevel non-final: mNextSurvivalStageCounter=500 + ADVICE_MORE_ZOMBIES + huge wave;
///  * UpdateLevelEndSequence counter -> LawnApp::CheckForGameEnd -> InitSurvivalStage:
///    mSurvivalStage++, wave table recomposed, seed bank cleared and seed chooser shown again
///    (plants / sun / mowers / graves keep living);
///  * final stage: the last zombie drops the challenge trophy/money bag, after the award fade
///    CheckForGameEnd shows the AwardScreen (new trophy after AdventureFinished) or returns
///    to the Survival page;
///  * score: GetSurvivalFlagsCompleted -> ChallengeRecords[levelId] kept at the maximum.
/// </summary>
public sealed partial class LevelRuntime
{
    private SurvivalStageComposition? _survivalComposition;
    private IReadOnlySet<int> _survivalAllowedTypes = new HashSet<int>();
    private int _survivalStage;
    private int _survivalNextStageCounter;
    /// <summary>v1.1.4 V114-save: 1051 Board::UpdateLevelEndSequence 1745 calls TryToSaveGame
    /// synchronously when mNextSurvivalStageCounter==1 (while still in SCENE_PLAYING at that
    /// exact tick). The runtime has no scene reference, so it raises this event at that tick;
    /// LevelScene saves the current mode's resume slot inside the handler (synchronously,
    /// before the next tick can advance the stage). Suppressed while a snapshot is being
    /// replayed (the save already exists; replay must not overwrite it).</summary>
    public event Action? SurvivalCheckpointRequested;
    private bool _survivalFadeOutStarted;
    private bool _survivalFinalAwardStarted;
    private bool _survivalRepickPending;
    private bool _survivalOpeningAdviceShown;
    private int _survivalLastRecordedFlags;
    private readonly Dictionary<string, int> _survivalCarryCooldowns = new(StringComparer.OrdinalIgnoreCase);
    private int _survivalPlayerId;
    private LevelSceneMath.CameraTrack? _survivalRepickCameraTrack;
    private bool _survivalRepickCutscene;
    private readonly bool _survivalPreviouslyBeatenAtStart;
    private readonly int _survivalTrophiesBeforeAtStart;
    private readonly bool _survivalAdventureFinishedAtStart;
    private readonly int _survivalPageTrophiesBeforeAtStart;

    /// <summary>Raised whenever the best flag count of this run grows (after a stage is
    /// completed, at the TryToSaveGame point and for the final clear). LevelScene persists it
    /// with UserProfileStore.RecordChallenge(levelId, value, Maximum).</summary>
    public event Action<int>? SurvivalRecordProgress;

    public bool IsSurvivalMode => Definition.Survival is { Enabled: true } && Plan.Survival is not null;
    public LevelSurvivalDefinition? SurvivalDefinition => Plan.Survival;
    public bool SurvivalIsEndless => SurvivalDefinition?.IsEndless == true;
    public bool SurvivalIsHard => SurvivalDefinition?.IsHard == true;
    public bool SurvivalIsNormal => SurvivalDefinition?.IsNormal == true;
    public int SurvivalStage => _survivalStage;
    public int SurvivalNextStageCounter => _survivalNextStageCounter;
    public int SurvivalWavesPerStage => SurvivalDefinition?.WavesPerStage ?? Plan.Waves.WaveCount;
    public int SurvivalFlagsPerStage => Math.Max(1, SurvivalWavesPerStage / 10);
    public bool SurvivalStageClearing => _survivalNextStageCounter > 0;
    public bool SurvivalRepickPending => _survivalRepickPending;
    public bool SurvivalFadeOutStarted => _survivalFadeOutStarted;
    public bool SurvivalFinalAwardStarted => _survivalFinalAwardStarted;
    // v1.1.6 V116-save selftest accessors: SeedChooserScreen ctor (IsSurvivalRepick) copies the
    // current bank recharge state for the same seed type; AdvanceSurvivalStage records the
    // table and ApplySurvivalRepickCards re-applies it to the rebuilt packets.
    public IReadOnlyDictionary<string, int> SurvivalCarryCooldowns => _survivalCarryCooldowns;
    public int SurvivalCarryCooldownCount => _survivalCarryCooldowns.Count;
    public int SurvivalCarryCooldownFor(string seedId) =>
        !string.IsNullOrEmpty(seedId) && _survivalCarryCooldowns.TryGetValue(seedId, out var ticks) ? ticks : 0;
    public IReadOnlySet<int> SurvivalAllowedZombieTypes => _survivalAllowedTypes;
    public IReadOnlyList<IReadOnlyList<int>> SurvivalStageWavePlan =>
        _survivalComposition?.Waves ?? Array.Empty<IReadOnlyList<int>>();
    public IReadOnlyList<int> SurvivalAllowedZombieTypeIndices =>
        _survivalComposition?.AllowedZombieTypeIndices ?? Array.Empty<int>();

    /// <summary>Board::IsFinalSurvivalStage (normal after 5 flags, hard after 10; endless false).</summary>
    public bool IsFinalSurvivalStage => IsSurvivalMode &&
        SurvivalWaveComposer.IsFinalStage(SurvivalIsEndless, SurvivalIsHard, _survivalStage,
            SurvivalWavesPerStage);

    /// <summary>Board::GetSurvivalFlagsCompleted (5136-5146).</summary>
    public int SurvivalFlagsCompleted => IsSurvivalMode ? ComputeSurvivalFlagsCompleted() : 0;

    /// <summary>The value written to ChallengeScreen records (flags completed; endless best streak).</summary>
    public int SurvivalRecordValue => SurvivalFlagsCompleted;

    public bool SurvivalWasBeatenAtStart => _survivalPreviouslyBeatenAtStart;
    public bool SurvivalFirstClearThisSession => IsSurvivalMode && !_survivalPreviouslyBeatenAtStart;
    public bool SurvivalAdventureFinishedAtStart => _survivalAdventureFinishedAtStart;
    /// <summary>LawnApp::CheckForGameEnd 1491: ShowAwardScreen only when a new challenge was unlocked AND adventure is finished.</summary>
    public bool SurvivalAwardScreenExpected => SurvivalFirstClearThisSession && _survivalAdventureFinishedAtStart;

    private int ComputeSurvivalFlagsCompleted()
    {
        var wavesPerFlag = 10;
        var perStage = SurvivalWavesPerStage;
        var flags = _survivalStage * (perStage / wavesPerFlag);
        var currentWave = _waveIndex;
        // Board::GetSurvivalFlagsCompleted: a flag wave that has just been spawned does not count
        // until FadeOutLevel starts (mBoardFadeOutCounter / mNextSurvivalStageCounter) or the
        // final stage award-collection fade has begun.
        if (currentWave > 0 && currentWave <= WaveCount && _waveSchedule.IsFlagWave(currentWave - 1) &&
            _survivalNextStageCounter == 0 && !_levelAwardCollecting && Phase != LevelPhase.Won)
            currentWave -= 1;
        return flags + currentWave / wavesPerFlag;
    }

    /// <summary>Compose one stage's source-exact wave table + allowed pool (Board::InitZombieWaves).</summary>
    private void ApplySurvivalStageWaves(int stage)
    {
        var s = SurvivalDefinition ?? throw new InvalidOperationException("survival definition missing");
        var composition = SurvivalWaveComposer.ComposeStage(
            s.IsNormal, s.IsHard, s.IsEndless, stage, s.GameModeIndex, s.WavesPerStage,
            SurvivalLevelRandBase(), // BuildAllowedPool adds stage*101 + GameMode => GetLevelRandSeed()
            Plan.Terrain is TerrainKind.Pool or TerrainKind.Fog,
            Plan.Terrain == TerrainKind.Roof,
            Plan.Terrain == TerrainKind.Night,
            Data, _rng);
        _survivalComposition = composition;
        _survivalAllowedTypes = composition.AllowedZombieTypes;
        _waveZombiePlan = composition.Waves;
        GD.Print($"LEVEL survival stage plan stage={stage} kind={s.Kind} waves={composition.WaveCount} levelSeed={SurvivalLevelRandSeed(stage)} playerId={_survivalPlayerId} " +
                 $"flagsDuringPick={composition.FlagsCompletedAtStageStart} allowed=[{string.Join(",", composition.AllowedZombieTypeIndices)}] " +
                 $"counts=[{string.Join(",", composition.Waves.Select(w => w.Count))}] seed={_seed}");
    }

    /// <summary>Board::GetLevelRandSeed (798-812): playerInfo->mId + mBoardRandSeed + stage*101 + GameMode.
    /// This port passes the live profile id + the runtime board seed (original: mBoardRandSeed=mApp->mAppRandSeed
    /// for adventure; survival rolls its own Rand() once in Board ctor; here the CLI/runtime seed is that draw).</summary>
    private uint SurvivalLevelRandSeed(int stage)
    {
        var gameMode = SurvivalDefinition?.GameModeIndex ?? 0;
        return unchecked(SurvivalLevelRandBase() + (uint)(stage * 101) + (uint)gameMode);
    }

    /// <summary>mPlayerInfo->mId + mBoardRandSeed part of Board::GetLevelRandSeed; the
    /// composer's BuildAllowedPool adds stage*101 + GameMode itself (source MTRand(GetLevelRandSeed())).</summary>
    private uint SurvivalLevelRandBase() => unchecked(_seed + (uint)_survivalPlayerId);

    /// <summary>CutScene::StartLevel advice when mSurvivalStage == 0 (Challenge.cpp 456-463).</summary>
    private void ShowSurvivalOpeningAdvice()
    {
        if (!IsSurvivalMode || _survivalOpeningAdviceShown)
            return;
        _survivalOpeningAdviceShown = true;
        var loc = Assets.Localization;
        string text;
        string key;
        if (SurvivalIsEndless)
        {
            key = "ADVICE_SURVIVE_ENDLESS";
            text = loc.Text(key, "How many flags can you survive?");
        }
        else
        {
            key = "ADVICE_SURVIVE_FLAGS";
            var flags = (SurvivalDefinition?.StagesToWin ?? 5) * SurvivalFlagsPerStage;
            text = loc.Text(key, "Can you survive for {FLAGS} flags?").Replace("{FLAGS}", flags.ToString());
        }
        ShowBoardAdviceText(key, text);
        GD.Print($"LEVEL survival opening advice key={key} text={text.Replace("\n", " ")} wavesPerStage={SurvivalWavesPerStage} " +
                 $"finalFlags={(SurvivalIsEndless ? 0 : (SurvivalDefinition?.StagesToWin ?? 5) * SurvivalFlagsPerStage)}");
    }

    /// <summary>
    /// Board::UpdateZombieSpawning 5445-5469 / Zombie::TrySpawnLevelAward 7070-7146:
    /// for a non-final stage, the end-of-stage countdown starts when the last enemy dies
    /// (TrySpawnLevelAward -> FadeOutLevel). The timed fallback is the 5499-tick countdown
    /// after the last wave was spawned (handled in UpdateWaves).
    /// </summary>
    private void OnSurvivalAllEnemiesDefeated()
    {
        if (!IsSurvivalMode)
            return;
        if (_survivalNextStageCounter > 0 || _survivalFadeOutStarted)
            return;
        if (IsFinalSurvivalStage)
        {
            // Zombie::TrySpawnLevelAward: non-repick survival final -> trophy/money bag drop.
            if (!_survivalFinalAwardStarted)
                WinLevel();
            return;
        }
        // IsSurvivalStageWithRepick() -> aCoinType = COIN_NONE; mBoard->FadeOutLevel().
        SurvivalBeginStageFadeOut();
    }

    /// <summary>Board::FadeOutLevel survival repick branch (1925-1963): 500-tick stage clear.</summary>
    private void SurvivalBeginStageFadeOut()
    {
        if (!IsSurvivalMode || _survivalFadeOutStarted || _survivalNextStageCounter > 0)
            return;
        _survivalFadeOutStarted = true;
        _survivalNextStageCounter = SurvivalWaveComposer.StageClearCounterTicks;
        // v1.1.4 V114-save: the 500-tick stage-clear fade is a deterministic runtime event.
        // Record it in the resume journal so a snapshot captured at mNextSurvivalStageCounter==1
        // replays the same countdown (and the counter==1 TryToSaveGame state); replay calls
        // the same method, which is idempotent when the natural trigger already started it.
        LogResumeAction("survivalfade");
        // v1.0.28 Board::FadeOutLevel 1955: DisplayAdvice(_S("[ADVICE_MORE_ZOMBIES]"),
        // MESSAGE_STYLE_BIG_MIDDLE, ADVICE_NONE). MessageWidget::SetLabel BIG_MIDDLE = 1500
        // updates at 100 Hz = 15 s, band y300 h110, HouseofTerror28, (253,245,173).
        var moreZombies = Assets.Localization.Text("ADVICE_MORE_ZOMBIES", "More zombies approaching!");
        ShowBoardAdviceBigMiddle("ADVICE_MORE_ZOMBIES", moreZombies);
        if (!ResumeAudioSilent)
        {
            Audio.StopMusic(5f); // mApp->mMusic->FadeOut(500)
            Audio.PlaySfx("hugewave.ogg", -8f); // PlaySample(SOUND_HUGE_WAVE)
        }
        // v1.0.28 Board::FadeOutLevel 1958-1961: every row's mIceTimer is set to the 500-tick
        // stage-clear counter. Board::UpdateGame keeps running AdvanceIce during the clear, so
        // Zomboni/Bobsled trails expire exactly when the next stage begins. Without this the
        // port kept old ice across survival stages (Bobsled row gate HasIceAtRow stayed open
        // and the ice overlay remained). mIceMinX is intentionally left untouched; it returns
        // to BOARD_ICE_START (800) when the timer reaches zero, exactly like the source.
        for (var iceRow = 0; iceRow < BoardGeometry.MaxRows; iceRow++)
            SetIceTimer(iceRow, _survivalNextStageCounter);
        NotifySurvivalRecordProgress();
        GD.Print($"LEVEL survival stage clear stage={_survivalStage} flags={SurvivalFlagsCompleted} " +
                 $"nextStageCounter={_survivalNextStageCounter} tick={BattleTick}");
    }

    /// <summary>Once per 100Hz battle tick while the 500-tick stage-clear countdown is running.</summary>
    private void TickSurvivalStageCounter()
    {
        if (!IsSurvivalMode || _survivalNextStageCounter <= 0)
            return;
        _survivalNextStageCounter--;
        if (_survivalNextStageCounter == 1)
        {
            NotifySurvivalRecordProgress(); // Board::TryToSaveGame -> SurvivalSaveScore
            if (!_replayingResume)
                SurvivalCheckpointRequested?.Invoke(); // Board::TryToSaveGame (resume save) at mNextSurvivalStageCounter==1
        }
        if (_survivalNextStageCounter == 0)
            AdvanceSurvivalStage();
    }

    /// <summary>
    /// LawnApp::CheckForGameEnd 1484-1501 non-final survival branch: mSurvivalStage++;
    /// mBoard->InitSurvivalStage() (Board.cpp 1277-1306) — compose next stage + seed chooser.
    /// The lawn (plants, sun, mowers, graves, coins) is intentionally untouched; the seed bank
    /// packets are cleared and the chooser is shown again.
    /// </summary>
    private void AdvanceSurvivalStage()
    {
        if (!IsSurvivalMode) return;
        // v1.1.3 V113-cleanup: next-round boundary (LawnApp::CheckForGameEnd 1501 ->
        // Board::InitSurvivalStage 1277): drop every transient particle/trail/one-shot/loop
        // sound of the finished round before the repick cutscene and its preview music.
        ClearTransientEffectsAndAudio("survival-stage-advance");
        _survivalNextStageCounter = 0;
        _survivalFadeOutStarted = false;
        _survivalStage++;

        // SeedChooserScreen ctor for IsSurvivalRepick(): for every bank seed keep the current
        // recharge state for the same seed type; mSeedBank->mNumPackets=0.
        _survivalCarryCooldowns.Clear();
        foreach (var card in _battleCards)
        {
            if (card.CooldownTicks > 0)
                _survivalCarryCooldowns[card.SeedId] = Math.Max(
                    _survivalCarryCooldowns.TryGetValue(card.SeedId, out var old) ? old : 0,
                    card.CooldownTicks);
        }

        ApplySurvivalStageWaves(_survivalStage);
        ResetSurvivalStageRuntime();
        _battleCards.Clear();
        _selectedCard = -1;
        _shovelSelected = false;
        _chooserConfirmed = false;
        _chooserSelected.Clear();
        _survivalRepickPending = true;

        // InitSurvivalStage 1295-1298: fog blow countdown returns when StageHasFog.
        if (StageHasFog)
            ResetFogBlowCountdownForSurvivalStage();

        GD.Print($"LEVEL survival stage advanced stage={_survivalStage} flagsCompleted={SurvivalFlagsCompleted} " +
                 $"nextFirstCountdown={_waveCountdown} cardsCleared={_battleCards.Count} " +
                 $"tick={BattleTick}");
        BeginSurvivalRepickCutscene();
    }

    /// <summary>
    /// Board::InitSurvivalStage 1294-1300: SCENE_LEVEL_INTRO + ShowSeedChooserScreen + StartLevelIntro.
    /// CutScene::StartLevelIntro sees IsSurvivalRepick(): mSodTime=0, mGraveStoneTime=0,
    /// mLawnMowerTime=0, mReadySetPlantTime=1830, mFogTime=5950-0-0-6000+2000=1950 on fog,
    /// IsScrolledLeftAtStart()==false (board x=0; pan-right 0..380 then pan-left to 0).
    /// The chooser slides in at TimeSeedChoserSlideOnEnd=4250 exactly like the first intro; after
    /// Let's Rock the same timeline runs 4250..6000 (+1950 fog) then READY SET PLANT 1830 ticks.
    /// </summary>
    private void BeginSurvivalRepickCutscene()
    {
        var intro = Definition.Intro;
        _survivalRepickCutscene = true;
        // Board::InitSurvivalStage 1280-1281 (1051): GamePause(true) stops every live
        // FOLEYFLAGS_MUTE_ON_PAUSE foley instance, FreezeEffectsForCutscene(true) pins every
        // REANIM_SLEEPING (sleeping plant Zzz) animRate to 0 for the repick cutscene.
        if (!ResumeAudioSilent) Audio.GamePause(true);
        var frozenSleeps = Bridge is ActorSceneBridge sleepBridge ? sleepBridge.FreezeSleepingReanims(true) : 0;
        var lastTick = _cameraTrack?.LastTick ?? 0;
        _introEndTick = lastTick + _daveShiftTicks;
        _sodStartTick = _introEndTick;
        _sodEndTick = _introEndTick;
        _fogShiftTicks = StageHasFog ? (Plan.Fog!.FogTimeTicksOverride ?? FogRules.FogTimeTicks(0, 0)) : 0;
        _lawnEndTick = _introEndTick + _fogShiftTicks;
        _readyStartTick = _lawnEndTick;
        _battleStartTick = _readyStartTick + (Definition.ReadySetPlant is { Enabled: true } ready ? Math.Max(1, ready.DurationTicks) : 0);
        if (_cameraTrack != null)
        {
            // IsScrolledLeftAtStart()==false: the initial -BOARD_OFFSET plateau becomes 0;
            // the pan-right and pan-left keyframes keep their CutScene ticks/values.
            var px = _cameraTrack.ChooserPreviewX;
            _survivalRepickCameraTrack = new LevelSceneMath.CameraTrack(new List<(int Tick, float X)>
            {
                (0, 0f), (1500, 0f), (3500, px), (4500, px), (lastTick, 0f),
            }, intro?.Camera.Easing);
        }
        TimelineTick = 0;
        _chooserConfirmed = false;
        _chooserConfirmTick = -1;
        _readyCuePlayed = false;
        _previewFadeTriggered = false;
        RespawnSurvivalRepickPreviews();
        Phase = LevelPhase.Intro;
        LogPhase(Phase, "survival repick cutscene start (IsSurvivalRepick: board x=0; chooser at 4250)");
        // v1.1.3 V113-01: 1051 CutScene::StartLevelIntro 915 DisplayAdvice(challengeName,
        // MESSAGE_STYLE_HOUSE_NAME, ADVICE_NONE) replaces the single MessageWidget label — the
        // previous round's BIG_MIDDLE ADVICE_MORE_ZOMBIES is gone at the exact moment the next
        // round's preview music starts (930-940 MakeSureMusicIsPlaying(CHOOSE_YOUR_SEEDS), same
        // branch; mCrazyDaveTime<=0 for survival). The port draws the challenge name permanently
        // (DrawLevel) so clearing the board advice reproduces the visible result.
        ClearBoardAdvice();
        StartPreviewMusic();
        GD.Print($"LEVEL survival repick cutscene stage={_survivalStage} introEnd={_introEndTick} lawnEnd={_lawnEndTick} " +
                 $"readyStart={_readyStartTick} battleStart={_battleStartTick} fogShift={_fogShiftTicks} " +
                 $"cameraStart=0 chooserX={_cameraTrack?.ChooserPreviewX ?? 0f} previews={_previewHandles.Count} " +
                 $"gamePause=true frozenSleepingReanims={frozenSleeps}");
    }

    /// <summary>CutScene::PlaceStreetZombies runs again for each repick intro (mPlacedZombies=false in
    /// StartLevelIntro) and reads the freshly recomposed stage wave table (mZombiesInWave[0]).</summary>
    private void RespawnSurvivalRepickPreviews()
    {
        foreach (var handle in _previewHandles)
            Bridge.Remove(handle);
        _previewHandles.Clear();
        _previewSpawned = false;
        _previewRemoved = false;
        if (Definition.Intro?.StreetZombies is not { } street)
        {
            StreetPreview = null;
            StreetSlots = Array.Empty<LevelSceneMath.StreetZombieSlot>();
            return;
        }
        StreetPreview = StreetPreviewInterpreter.Interpret(street, _waveSchedule, Data, _seed, _waveZombiePlan,
            BoardGeometry.HasPool(Plan.Terrain), IsStormyNight, BungeeBlitzActive);
        StreetSlots = StreetPreview.Count > 0
            ? SpawnPreviewActors(street)
            : Array.Empty<LevelSceneMath.StreetZombieSlot>();
        _previewSpawned = _previewHandles.Count > 0;
        GD.Print($"LEVEL survival repick street previews count={_previewHandles.Count} stage={_survivalStage}");
    }

    private void ResetFogBlowCountdownForSurvivalStage()
    {
        // Board::InitSurvivalStage: mFogBlownCountDown = FOG_BLOW_RETURN_TIME (2000).
        SetFogBlownCountDown(FogRules.SlowReturnBand);
    }

    /// <summary>Board::InitSurvivalStage + InitZombieWaves after the stage++ reseed (no board reset).</summary>
    private void ResetSurvivalStageRuntime()
    {
        _waveIndex = 0;
        _waveCountdown = SurvivalWaveComposer.NextStageFirstCountdownTicks; // ZOMBIE_COUNTDOWN_RANGE 600
        _waveCountdownStart = _waveCountdown;
        _zombieHealthWaveStart = 0;
        _zombieHealthToNextWave = -1;
        _pendingWaveSpawns.Clear();
        _waveZombieHandles.Clear();
        _hugeWaveCountdown = 0;
        _finalWaveCueCountdown = 0;
        _finalWaveBannerTick = -1;
        _waveIncomingCount = 0;
        _finalWaveAnnounced = false;
        _riseFromGraveCounter = 0;
        _flagRaiseCounter = 0;
        _progressMeterWidth = 0;
        _survivalFinalAwardStarted = false;
        // v1.0.28 Board::InitSurvivalStage 1300-1303: every new survival stage clears
        // mWaveRowGotLawnMowered[row] = -100 (mower-loss row protection history). Only the
        // mower history is reset; the smooth picker last/second counters keep their values.
        _rowPicker.ResetMowerHistory();
    }

    /// <summary>Re-build the seed bank from the repick chooser confirmation; carry cooldowns.</summary>
    private void ApplySurvivalRepickCards()
    {
        _battleCards.Clear();
        var index = 0;
        foreach (var seedId in _chooserSelected)
            AddBattleCard(index++, seedId,
                string.Equals(seedId, "IMITATER", StringComparison.OrdinalIgnoreCase) ? _chooserImitaterTargetId : string.Empty,
                initialRefresh: false);
        foreach (var card in _battleCards)
        {
            if (_survivalCarryCooldowns.TryGetValue(card.SeedId, out var cooldown) && cooldown > 0)
                card.CooldownTicks = cooldown;
        }
        _selectedCard = -1;
        _shovelSelected = false;
        GD.Print($"LEVEL survival repick cards=[{string.Join(",", _battleCards.Select(c => c.SeedId))}] " +
                 $"carriedCooldowns={_survivalCarryCooldowns.Count} stage={_survivalStage} " +
                 $"sun={_battleSun} plants={_plantHandles.Count}");
    }

    private void StartSurvivalStageBattleMusic()
    {
        // v1.1.3 V113-cleanup: Board::StartLevel 1684-1706 boundary — nothing transient from the
        // repick intro/preview may leak into the next battle (source runs on the same board; the
        // port's transient lists/reanim nodes/loop foley are cleared here before battle music).
        ClearTransientEffectsAndAudio("survival-stage-start-level");
        // Board::StartLevel 1686-1695 (1051) for the survival stage>0 repick transition:
        // mCoinBankFadeCount = 0, FreezeEffectsForCutscene(false) (each REANIM_SLEEPING
        // re-rolls RandRangeFloat(6,8) on the shared board RNG), then GamePause(false).
        // Runs before the music branch so ResumeAudioSilent still gets the state/RNG resets.
        _coinBankFadeTicks = 0;
        var thawedSleeps = Bridge is ActorSceneBridge sceneBridge ? sceneBridge.FreezeSleepingReanims(false) : 0;
        if (!ResumeAudioSilent) Audio.GamePause(false);
        GD.Print($"LEVEL survival repick StartLevel resets coinBankFade={_coinBankFadeTicks} " +
                 $"sleepingReanims={thawedSleeps} gamePause=false stage={_survivalStage}");
        if (ResumeAudioSilent) return;
        var music = Definition.Music;
        Audio.PlayLevelMusic(music.Track, music.LoopOffsetSeconds, (float)music.VolumeDb, 0.5f);
    }

    /// <summary>Zombie::TrySpawnLevelAward 7248-7261 for the final normal/hard survival stage.</summary>
    private void BeginSurvivalFinalAward()
    {
        if (!IsSurvivalMode || _survivalFinalAwardStarted)
            return;
        _survivalFinalAwardStarted = true;
        var kind = MiniGameChallengeRules.SelectAwardKind(_survivalPreviouslyBeatenAtStart, _survivalTrophiesBeforeAtStart);
        var reward = MiniGameChallengeRules.BuildAwardReward(kind);
        if (string.Equals(kind, MiniGameChallengeRules.Trophy, StringComparison.OrdinalIgnoreCase))
        {
            // AwardScreen.cpp 240-255 survival-specific description: GetNumTrophies(SURVIVAL) after
            // this win (≤7 = new survival unlocked, 10 = Endless unlocked, otherwise earn more).
            var survivalTrophiesAfter = _survivalPageTrophiesBeforeAtStart + 1;
            reward.AwardNameKey = "TROPHY";
            reward.AwardDescriptionKey = survivalTrophiesAfter <= 7 ? "YOU_UNLOCKED_A_SURVIVAL"
                : survivalTrophiesAfter == 10 ? "YOU_UNLOCKED_ENDLESS_SURVIVAL"
                : "EARN_MORE_TROPHIES_FOR_ENDLESS_SURVIVAL";
            GD.Print($"LEVEL survival trophy page bookkeeping trophiesBefore={_survivalPageTrophiesBeforeAtStart} " +
                     $"trophiesAfter={survivalTrophiesAfter} descriptionKey={reward.AwardDescriptionKey}");
        }
        GD.Print($"LEVEL survival final award kind={reward.EffectiveKind} level={Definition.Id} " +
                 $"stage={_survivalStage} flags={SurvivalFlagsCompleted} previouslyBeaten={_survivalPreviouslyBeatenAtStart} " +
                 $"trophiesBefore={_survivalTrophiesBeforeAtStart} adventureFinished={_survivalAdventureFinishedAtStart} " +
                 $"awardScreen={SurvivalAwardScreenExpected}");
        NotifySurvivalRecordProgress();
        // Zombie::TrySpawnLevelAward 7104-7111 (1051): aCenterX/aCenterY = GetZombieRect()
        // centre (integer halves), then on the non-repick survival final mBoard->RemoveAllZombies()
        // BEFORE the award coin is added (7200-7204). The centre was captured by
        // TrackLastAliveZombie while the last zombie was still alive.
        var removed = Bridge is ActorSceneBridge sceneBridge ? sceneBridge.RemoveAllZombiesNoLoot() : 0;
        GD.Print($"LEVEL survival final award center=({_lastZombieAwardCenterX},{_lastZombieAwardCenterY}) " +
                 $"lastAlive=({_lastZombieX},{_lastZombieY}) removedLiveZombies={removed}");
        BeginLevelAward(reward, _lastZombieAwardCenterX, _lastZombieAwardCenterY);
    }

    private void NotifySurvivalRecordProgress()
    {
        if (!IsSurvivalMode) return;
        var flags = SurvivalFlagsCompleted;
        if (flags <= _survivalLastRecordedFlags) return;
        _survivalLastRecordedFlags = flags;
        GD.Print($"LEVEL survival record progress stage={_survivalStage} flags={flags} " +
                 $"bestSoFar={_survivalLastRecordedFlags}");
        SurvivalRecordProgress?.Invoke(flags);
    }

    /// <summary>Original PickGraveRisingZombieType candidates limited to this stage's allowed pool.</summary>
    private IReadOnlyList<GraveRisingZombieCandidate> SurvivalRisingCandidates()
    {
        var candidates = SurvivalWaveComposer.PickRisingCandidates(
            Plan.Terrain == TerrainKind.Night, _survivalAllowedTypes, Data);
        return candidates;
    }

    /// <summary>
    /// Challenge::SpawnZombieWave 3017-3025 + Challenge::GraveDangerSpawnRandomGrave 2959-2984
    /// + GraveDangerSpawnGraveAt 2939-2957: the night survival final wave adds one random grave
    /// while GraveCount < 8 (normal) / 12 (hard+endless). Candidate columns 4..8, all rows;
    /// weight = 1 when a plant occupies the cell else 100000; the chosen cell's plants die and
    /// AddAGraveStone gives Counter=-Rand(50) with the cell's visual look.
    /// </summary>
    private void SurvivalNightFinalWaveGrave()
    {
        var limit = SurvivalIsNormal
            ? SurvivalWaveComposer.NightNormalGraveLimit
            : SurvivalWaveComposer.NightHardGraveLimit;
        var before = GraveCount;
        if (before >= limit)
        {
            GD.Print($"LEVEL survival night final grave skipped count={before} limit={limit} stage={_survivalStage}");
            return;
        }
        var cols = new List<int>(); var rows = new List<int>(); var weights = new List<int>();
        for (var col = 4; col < BoardGeometry.Columns; col++)
        {
            for (var row = 0; row < Plan.Rows; row++)
            {
                if (!CanAddSurvivalGraveAt(col, row)) continue;
                var cellX = BoardGeometry.GridToPixelX(col);
                cols.Add(col); rows.Add(row);
                weights.Add(FindPlantSnapshotAt(cellX, row) != null ? 1 : 100000);
            }
        }
        if (cols.Count == 0)
        {
            GD.Print($"LEVEL survival night final grave no candidate count={before} limit={limit}");
            return;
        }
        var total = weights.Sum();
        var roll = _rng.NextBelow(total);
        var pick = 0;
        for (; pick < weights.Count - 1; pick++)
        {
            roll -= weights[pick];
            if (roll < 0) break;
        }
        var gridX = cols[pick]; var gridY = rows[pick];
        var cellPixelX = BoardGeometry.GridToPixelX(gridX);
        // GraveDangerSpawnGraveAt: every living plant on the cell dies first.
        if (Bridge is IActorCombatBridge combat)
        {
            foreach (var snapshot in combat.SnapshotActors().ToList())
            {
                if (!snapshot.IsPlant || !snapshot.IsAlive || snapshot.Row != gridY) continue;
                if (MathF.Abs(snapshot.X - cellPixelX) >= 30f) continue;
                combat.ApplyDamageToActor(snapshot.Handle, 1_800_000, DamageKind.Normal);
            }
        }
        _gravesEnabled = true;
        var counter = -_rng.NextBelow(50); // AddAGraveStone: mGridItemCounter = -Rand(50)
        var newGrave = new GraveRuntime
        {
            Column = gridX,
            Row = gridY,
            Counter = counter,
            IsSpecial = false,
            CelLook = _gridCelLook[gridX, gridY],
            CelOffsetX = _gridCelOffsetX[gridX, gridY],
            CelOffsetY = _gridCelOffsetY[gridX, gridY],
        };
        _graves.Add(newGrave);
        // v1.0.28 Challenge::GraveDangerSpawnGraveAt 2951-2955 ->
        // GridItem::AddGraveStoneParticles (GridItem.cpp 423-431): the newly added danger
        // grave gets its own PARTICLE_GRAVE_STONE_RISE at (gridX+14, gridY+78) and
        // FOLEY_DIRT_RISE, exactly like the timed night grave reveal.
        AddGraveStoneParticles(newGrave);
        GD.Print($"LEVEL survival night final grave added col={gridX} row={gridY} counter={counter} " +
                 $"graves={before}->{GraveCount} limit={limit} weight={weights[pick]} stage={_survivalStage} " +
                 $"stageWave={_waveIndex}/{WaveCount} tick={BattleTick}");
    }

    /// <summary>Board::CanAddGraveStoneAt for survival night: GRIDSQUARE_GRASS/HIGH_GROUND and no
    /// existing gravestone/crater/ladder in the cell.</summary>
    private bool CanAddSurvivalGraveAt(int col, int row)
    {
        if (col < 0 || col >= BoardGeometry.Columns || row < 0 || row >= Plan.Rows) return false;
        var plantRow = BoardGeometry.PlantRowFor(Plan.Terrain, row);
        if (plantRow is not (PlantRowType.Normal or PlantRowType.HighGround)) return false;
        if (GetGraveAt(col, row) != null) return false;
        if (HasCraterAt(col, row)) return false;
        if (HasLadderAt(col, row)) return false;
        return true;
    }
}
