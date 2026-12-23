using System;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Data;

namespace PVZGodotZP.Level;

/// <summary>
/// r141 4-10 Stormy Night runtime (Challenge.cpp 124-129 InitLevel, 200-204 StartLevel,
/// 1712-1762 UpdateStormyNight, CutScene.cpp 1262-1267 AnimateBoard). State/random formulas
/// live in Core.StormyNightRules. This partial wires them into the same 100 Hz tick order as
/// the original: Board::Update always calls mChallenge->Update(), including during the
/// cutscene and the ZombiesWon house-entry scene, and while paused the Challenge::Update
/// stormy block still runs before the pause early return (with its 1/150 special cases).
/// </summary>
public sealed partial class LevelRuntime
{
    private StormyNightState _stormyState = StormyNightState.Normal;
    private int _stormyStateCounter;
    private SimClock? _stormyPauseClock;

    /// <summary>LawnApp::IsStormyNightLevel represented by the data block (never a level id).</summary>
    public bool IsStormyNight => Plan.StormyNight is { Enabled: true };
    public StormyNightState StormyState => _stormyState;
    public int StormyStateCounter => _stormyStateCounter;
    public string StormyStateName => _stormyState.ToString();
    /// <summary>Count of FOLEY_THUNDER requests raised by UpdateStormyNight.</summary>
    public int StormyThunderCueCount { get; private set; }
    /// <summary>Count of CutScene::AnimateBoard FLASH_2/310 overwrites (expected 2 per intro with Dave 1101).</summary>
    public int StormyIntroFlashResetCount { get; private set; }
    public int StormyLastCutsceneResetTick { get; private set; } = -1;
    public int StormyLastCutsceneResetCounter { get; private set; }
    /// <summary>True once Challenge::InitLevel's PlayFoley(FOLEY_RAIN) has been requested.</summary>
    public bool StormyRainCueRequested { get; private set; }
    /// <summary>Original mEffectCounter driving DrawRain: one increment per simulated 100 Hz Board::Update tick.</summary>
    public int EffectCounter => Tick;

    /// <summary>
    /// Board::InitLevel → Challenge::InitLevel (called after PickZombieWaves and before the
    /// CutScene preview placement): mChallengeState=FLASH_2; mChallengeStateCounter=100;
    /// PlayFoley(FOLEY_RAIN). The foley request goes through the shared board RNG bridge just
    /// like the original PlayFoley call.
    /// </summary>
    private void InitializeStormyNightLevel()
    {
        if (!IsStormyNight)
            return;
        StormyNightRules.Initialize(ref _stormyState, ref _stormyStateCounter);
        StormyRainCueRequested = true;
        Audio.PlayCue("rain");
        GD.Print($"LEVEL stormy init state={_stormyState} counter={_stormyStateCounter} foley=rain");
    }

    /// <summary>Challenge::StartLevel 200-204: FLASH_1 / counter 400 at the first PLAYING frame.</summary>
    private void StartStormyNightBattle()
    {
        if (!IsStormyNight)
            return;
        StormyNightRules.StartLevel(ref _stormyState, ref _stormyStateCounter);
        GD.Print($"LEVEL stormy startLevel state={_stormyState} counter={_stormyStateCounter}");
    }

    /// <summary>CutScene::AnimateBoard 1262-1267 (called right after TimelineTick advances in a cutscene phase).</summary>
    private void CheckStormyNightCutsceneFlash()
    {
        if (!IsStormyNight)
            return;
        var previous = _stormyStateCounter;
        if (!StormyNightRules.TryCutsceneFlashReset(TimelineTick, _daveShiftTicks, ref _stormyState, ref _stormyStateCounter))
            return;
        StormyIntroFlashResetCount++;
        StormyLastCutsceneResetTick = TimelineTick;
        StormyLastCutsceneResetCounter = _stormyStateCounter;
        GD.Print($"LEVEL stormy AnimateBoard cutscene={TimelineTick} daveShift={_daveShiftTicks} " +
                 $"state={_stormyState} counter {previous}->{_stormyStateCounter}");
    }

    /// <summary>
    /// Challenge::UpdateStormyNight 1712-1762. Called once per 100 Hz Board::Update tick
    /// (including SCENE_LEVEL_INTRO cutscene phases and SCENE_ZOMBIES_WON) and while paused
    /// (LevelScene.AdvanceRuntime -> AdvancePaused). A Yeti on the board (CountZombieByType) only
    /// affects the post-counter-0 duration draw; it never spawns here.
    /// </summary>
    private void UpdateStormyNightTick(bool paused)
    {
        if (!IsStormyNight)
            return;
        var scene = _houseEntryActive
            ? StormyNightScene.ZombiesWon
            : Phase == LevelPhase.Battle ? StormyNightScene.Playing : StormyNightScene.NonPlaying;
        var hasYeti = CountYetiOnBoard() > 0;
        StormyNightRules.Step(ref _stormyState, ref _stormyStateCounter, paused, scene, hasYeti, _rng, out var thunder);
        if (thunder)
        {
            StormyThunderCueCount++;
            Audio.PlayCue("thunder");
            GD.Print($"LEVEL stormy thunder state={_stormyState} counter={_stormyStateCounter} " +
                     $"battleTick={BattleTick} phase={Phase} paused={paused} count={StormyThunderCueCount}");
        }
    }

    /// <summary>Board::CountZombieByType(ZOMBIE_YETI) &gt; 0 over live actor snapshots (no preview).</summary>
    private int CountYetiOnBoard()
    {
        if (Bridge is not IActorCombatBridge combat)
            return 0;
        var yetiActorId = string.Empty;
        foreach (var zombie in Data.Zombies)
        {
            if (string.Equals(zombie.Id, "ZOMBIE_YETI", StringComparison.Ordinal))
            {
                yetiActorId = zombie.ActorId;
                break;
            }
        }
        if (yetiActorId.Length == 0)
            return 0;
        var count = 0;
        foreach (var snapshot in combat.SnapshotActors())
        {
            if (snapshot.IsZombie && snapshot.IsAlive &&
                string.Equals(snapshot.ActorId, yetiActorId, StringComparison.Ordinal))
                count++;
        }
        return count;
    }

    /// <summary>
    /// Paused Board::Update still invokes Challenge::Update -> UpdateStormyNight. LevelScene
    /// calls this once per rendered frame while the pause menu owns the game; the runtime's
    /// own 100 Hz accumulator yields the same fixed ticks the unpaused Step path uses. Only
    /// the storm state machine and its foley run: no game tick/mainCounter/effectCounter moves.
    /// </summary>
    public void AdvancePaused(double deltaSeconds)
    {
        if (!IsStormyNight || deltaSeconds <= 0 || double.IsNaN(deltaSeconds))
            return;
        _stormyPauseClock ??= new SimClock();
        _stormyPauseClock.Advance(deltaSeconds, _ => UpdateStormyNightTick(paused: true));
    }

    /// <summary>Test hook: one paused 100 Hz UpdateStormyNight tick without a SceneTree clock.</summary>
    public void StepStormyPausedForTest() => UpdateStormyNightTick(paused: true);

    /// <summary>Test hook: one unpaused UpdateStormyNight tick for a given synthetic scene.</summary>
    public void StepStormyForTest(StormyNightScene scene, bool hasYeti)
    {
        if (!IsStormyNight)
            return;
        StormyNightRules.Step(ref _stormyState, ref _stormyStateCounter, false, scene, hasYeti, _rng, out var thunder);
        if (!thunder)
            return;
        StormyThunderCueCount++;
        Audio.PlayCue("thunder");
    }

    /// <summary>Test hook: force the state pair for roll/distribution probes (does not consume RNG).</summary>
    public void SetStormyStateForTest(StormyNightState state, int counter)
    {
        _stormyState = state;
        _stormyStateCounter = counter;
    }
}
