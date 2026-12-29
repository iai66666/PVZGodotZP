using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.Simulation;

namespace PVZGodotZP.Level;

/// <summary>
/// v1.0.21 LAST_STAND (MiniGames row15; 1051 GAMEMODE_CHALLENGE_LAST_STAND) runtime.
/// Reuses the ordinary board/seed-chooser/plant pipeline; only the challenge state machine,
/// 5x10-stage wave composition, onslaught button and sun reward are Last Stand-specific.
/// </summary>
public sealed partial class LevelRuntime
{
    private int _lastStandStage;
    private bool _lastStandOnslaught;
    private int _lastStandNextStageCounter;
    private int _lastStandStateCounter;
    private bool _lastStandOpeningAdviceShown;
    private IReadOnlyList<int> _lastStandAllowed = Array.Empty<int>();

    public bool IsLastStandMode => Definition.LastStand is { Enabled: true };
    public bool LastStandOnslaughtActive => _lastStandOnslaught;
    public int LastStandStage => _lastStandStage;
    public int LastStandNextStageCounter => _lastStandNextStageCounter;
    public int LastStandStateCounter => _lastStandStateCounter;
    public IReadOnlyList<int> LastStandAllowedZombieTypeIndices => _lastStandAllowed;
    public IReadOnlyList<IReadOnlyList<int>> LastStandWavePlan => _waveZombiePlan;
    public int LastStandWavesPerStage => Definition.LastStand?.WavesPerStage ?? 10;
    public int LastStandStages => Definition.LastStand?.Stages ?? 5;
    public bool LastStandFinalStage => IsLastStandMode && _lastStandStage >= LastStandStages - 1;

    /// <summary>LastStandUpdate 5226-5242: button appears while state NORMAL, mNextSurvivalStageCounter==0
    /// (and only in playing/battle). Label/rect depend on mSurvivalStage == 0 vs &gt; 0.</summary>
    public bool LastStandButtonAvailable =>
        IsLastStandMode && Phase == LevelPhase.Battle && !_lastStandOnslaught &&
        _lastStandNextStageCounter == 0 && !_levelAwardActive && !_levelAwardCollecting;
    public string LastStandButtonLabelKey => _lastStandStage == 0 ? "START_ONSLAUGHT" : "CONTINUE_ONSLAUGHT";
    public Rect2 LastStandButtonRect => _lastStandStage == 0
        ? new Rect2(300f, 559f, 210f, 46f)
        : new Rect2(270f, 559f, 257f, 46f);

    /// <summary>Board::GetSurvivalFlagsCompleted 5136-5145 as used by LAST_STAND:
    /// base = mSurvivalStage * GetNumWavesPerSurvivalStage()/10 = stage; current wave contributes
    /// mCurrentWave/10 after the just-spawned flag correction (fade counter negative, counter 0).
    /// At the moment LastStandCompletedStage is entered the 500 counter is already set, so the
    /// correction does NOT fire and the SUCCESSFULLY_DEFENDED text reads stage+1.</summary>
    public int LastStandFlagsCompleted
    {
        get
        {
            if (!IsLastStandMode) return 0;
            var current = _waveIndex;
            if (current > 0 && current <= LastStandWavesPerStage &&
                _waveSchedule.IsFlagWave(current - 1) && _lastStandNextStageCounter == 0 &&
                !_levelAwardCollecting && Phase != LevelPhase.Won)
                current -= 1;
            return _lastStandStage * (LastStandWavesPerStage / 10) + current / 10;
        }
    }

    /// <summary>Board::InitZombieWaves -> PickZombieWaves for LAST_STAND. Composes the next stage
    /// on the shared board RNG and installs it as the runtime wave plan (WaveSchedule keeps
    /// WaveCount=10 and flag wave index 9 from data).</summary>
    private void ApplyLastStandStageWaves(int stage)
    {
        var comp = LastStandWaveComposer.ComposeStage(stage, Data, _rng);
        _waveZombiePlan = comp.Waves;
        _lastStandAllowed = comp.AllowedZombieTypeIndices;
        GD.Print($"LEVEL laststand plan stage={stage} waves={comp.WaveCount} allowed=[{string.Join(",", _lastStandAllowed)}] " +
                 $"counts=[{string.Join(",", comp.Waves.Select(w => w.Count))}] " +
                 $"totals=[{string.Join(",", comp.Waves.Select(w => string.Join("/", w.Select(t => t == SurvivalWaveComposer.ZombieNormal ? "N" : t.ToString()))))}]");
    }

    private void ShowLastStandOpeningAdvice()
    {
        if (!IsLastStandMode || _lastStandOpeningAdviceShown) return;
        _lastStandOpeningAdviceShown = true;
        var loc = Assets.Localization;
        var flags = LastStandStages; // LAST_STAND_FLAGS = 5 (ConstEnums.h)
        var text = loc.Text("ADVICE_SURVIVE_FLAGS", "Can you survive for {FLAGS} flags?").Replace("{FLAGS}", flags.ToString());
        // Challenge::StartLevel 464-467 (1051): DisplayAdvice(ADVICE_SURVIVE_FLAGS,
        // MESSAGE_STYLE_BIG_MIDDLE_FAST, ADVICE_SURVIVE_FLAGS).
        ShowBoardAdviceBigMiddleFast("ADVICE_SURVIVE_FLAGS", text);
        GD.Print($"LEVEL laststand opening advice text={text} flags={flags}");
    }

    /// <summary>Board button press (Board.cpp 4742-4749): mChallengeState=ONSLAUGHT; hide button;
    /// mZombieCountDown=10; mZombieCountDownStart=10. Called by the LevelScene button hit test.</summary>
    public bool TryStartLastStandOnslaught()
    {
        if (!LastStandButtonAvailable) return false;
        _lastStandOnslaught = true;
        _lastStandStateCounter = 0;
        var initial = Definition.LastStand!.InitialCountdownTicks;
        _waveCountdown = initial;
        _waveCountdownStart = initial;
        // Board::MouseDown 4495-4504 (1051): LAST_STAND store-button press plays
        // PlaySample(SOUND_GRAVEBUTTON) = gravebutton.ogg (non-Foley sample, no RNG draw).
        if (!ResumeAudioSilent) Audio.PlaySfx("gravebutton.ogg", -6f);
        // Mid-level resume replays user inputs: record the onslaught click exactly like the
        // plant/select actions. The resume switch below re-enters this same production method.
        LogResumeAction("onslaught");
        GD.Print($"LEVEL laststand onslaught start stage={_lastStandStage} countdown={initial} tick={BattleTick}");
        return true;
    }

    /// <summary>Challenge::LastStandUpdate 5224-5246 + Board::UpdateLevelEndSequence's LAST_STAND half.
    /// Called once per 100 Hz battle tick after UpdateWaves (Challenge::Update order).</summary>
    private void TickLastStandBattle()
    {
        if (!IsLastStandMode) return;
        if (_lastStandOnslaught) _lastStandStateCounter++;
        if (_lastStandNextStageCounter > 0)
        {
            _lastStandNextStageCounter--;
            if (_lastStandNextStageCounter == 0)
            {
                // Board.cpp 1766-1769: only ClearAdvice(ADVICE_NONE); LastStandUpdate then exposes
                // the CONTINUE_ONSLAUGHT button (stage is already incremented).
                ClearBoardAdvice();
                GD.Print($"LEVEL laststand stage counter reached 0 stage={_lastStandStage} button={LastStandButtonLabelKey}");
            }
        }
    }

    /// <summary>Zombie::TrySpawnLevelAward 7163-7173 / Board::FadeOutLevel 1922-1927 for a non-final
    /// LAST_STAND stage: last enemy dies -> 500 counter -> LastStandCompletedStage; 10 sun coins
    /// drop at the last zombie centre. Final stage goes to WinLevel (generic mini-game award).
    /// </summary>
    private void OnLastStandAllEnemiesDefeated()
    {
        if (!IsLastStandMode || Phase != LevelPhase.Battle || _levelAwardActive || _levelAwardCollecting)
            return;
        if (_lastStandNextStageCounter > 0) return;
        if (LastStandFinalStage)
        {
            WinLevel();
            return;
        }
        LastStandFadeOutAndCompleteStage();
    }

    /// <summary>Board::FadeOutLevel(1922-1927) + Challenge::LastStandCompletedStage(5249-5272).</summary>
    private void LastStandFadeOutAndCompleteStage()
    {
        var cfg = Definition.LastStand!;
        var centerX = _lastZombieX + 40f;
        var centerY = _lastZombieY + 20f;
        // Board::FadeOutLevel sets the counter BEFORE calling LastStandCompletedStage; this matters
        // for GetSurvivalFlagsCompleted (flag correction requires !mNextSurvivalStageCounter).
        _lastStandNextStageCounter = Math.Max(1, cfg.StageClearCounterTicks);
        if (!ResumeAudioSilent)
        {
            Audio.PlaySfx("hugewave.ogg", -8f); // LastStandCompletedStage: PlaySample(SOUND_HUGE_WAVE)
        }
        _lastStandOnslaught = false;
        _lastStandStateCounter = 0; // optional; LastStandUpdate counts during SCENE_PLAYING only
        // mSeedBank->RefreshAllPackets(): every packet becomes instantly ready again.
        foreach (var card in _battleCards) card.CooldownTicks = 0;
        _selectedCard = -1;
        _shovelSelected = false;
        // LastStandCompletedStage 5255-5263: plants in one of the long special states get their
        // state countdown clamped to <= 200 so they recover soon after the next onslaught.
        // STATE_CHOMPER_DIGESTING=2, STATE_COBCANNON_ARMING=60, STATE_MAGNETSHROOM_SUCKING/CHARGING=26/27.
        ClampLastStandPlantStateCountdowns();

        // DisplayAdvice(SUCCESSFULLY_DEFENDED, MESSAGE_STYLE_BIG_MIDDLE_FAST, ADVICE_NONE):
        // 1051 Challenge.cpp 5267 passes ADVICE_NONE as the advice type; the localized message
        // text is the first argument. The port carries the type in BoardAdviceKey and the
        // already-replaced label in BoardAdviceText, so the key stays ADVICE_NONE.
        var loc = Assets.Localization;
        var flags = LastStandFlagsCompleted;
        var flagWord = flags == 1
            ? loc.Text("ONE_FLAG", "1 flag")
            : loc.Text("COUNT_FLAGS", "{COUNT} flags").Replace("{COUNT}", flags.ToString());
        var defended = loc.Text("SUCCESSFULLY_DEFENDED", "Successfully defended {FLAGS}").Replace("{FLAGS}", flagWord);
        ShowBoardAdviceBigMiddleFast("ADVICE_NONE", defended);

        // mSurvivalStage++; mBoard->mLevelComplete=false; mBoard->InitZombieWaves();
        _lastStandStage++;
        ApplyLastStandStageWaves(_lastStandStage);
        ResetLastStandRuntimeAfterStage();

        // Zombie::TrySpawnLevelAward 7168 (1051): after FadeOutLevel/LastStandCompletedStage
        // (which recomposes the next stage via InitZombieWaves) the original plays
        // PlayFoley(FOLEY_SPAWN_SUN) BEFORE the 10 AddCoin draws. PlayCue runs the shared-board
        // RNG pitch/guard/candidate plan (throw.ogg); silent resume keeps those draws muted.
        Audio.PlayCue("spawn_sun");

        // Zombie::TrySpawnLevelAward 7169-7172: for i in 0..9 AddCoin(aCenterX + i*5, aCenterY,
        // COIN_SUN, COIN_MOTION_COIN). SpawnWhackSunCoinMotion is the port's shared
        // CoinMotion::COIN_MOTION_COIN sun path (3 RNG draws per sun, same as a money coin).
        for (var i = 0; i < 10; i++)
            SpawnWhackSunCoinMotion(centerX + i * 5f, centerY);

        GD.Print($"LEVEL laststand stage complete old={_lastStandStage - 1} new={_lastStandStage} flags={flags} " +
                 $"advice={defended} counter={_lastStandNextStageCounter} suns=10 at=({centerX:F1},{centerY:F1}) " +
                 $"nextCounts=[{string.Join(",", _waveZombiePlan.Select(w => w.Count))}]");
    }

    /// <summary>Board::InitZombieWaves for LAST_STAND after LastStandCompletedStage's stage++/recompose.
    /// It resets mCurrentWave/mZombieCountDown/health/huge/pending etc but keeps the lawn: plants,
    /// sun, cards (now refreshed), mowers (none exist for last stand) all persist.</summary>
    private void ResetLastStandRuntimeAfterStage()
    {
        _waveIndex = 0;
        _waveCountdown = 1800; // InitZombieWaves: not SurvivalMode so ZOMBIE_COUNTDOWN_FIRST_WAVE; overridden to 10 on click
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
    }

    /// <summary>Challenge::LastStandCompletedStage 5255-5263: iterate plants; if state is one of
    /// CHOMPER_DIGESTING(2), COBCANNON_ARMING(60), MAGNETSHROOM_SUCKING(26), CHARGING(27),
    /// mStateCountdown = min(mStateCountdown, 200). Our ActorInstance owns State/StateTimer.</summary>
    private void ClampLastStandPlantStateCountdowns()
    {
        if (Bridge is not ActorSceneBridge bridge) return;
        foreach (var snapshot in bridge.SnapshotActors())
        {
            if (!snapshot.IsPlant || !snapshot.IsAlive) continue;
            var state = bridge.TryGetActorState(snapshot.Handle);
            if (state is null) continue;
            if (state.State is not (2 or 60 or 26 or 27)) continue;
            if (state.StateTimer > 200) state.StateTimer = 200;
        }
    }

    /// <summary>Extra piece of Board::InitLawnMowers 1646-1650: LAST_STAND returns before creating
    /// any mower. (UsesMowers check is in LevelRuntime.Mowers.cs; this documents the rule.)</summary>
    private bool LastStandSuppressesMowers => IsLastStandMode;

    /// <summary>Hook for TickModeBattle: Last Stand's LastStandUpdate state counter.</summary>
    private void TickLastStandMode() { if (IsLastStandMode) TickLastStandBattle(); }
}
