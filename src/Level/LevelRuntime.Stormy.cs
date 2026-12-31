using System;
using System.Collections.Generic;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Data;

namespace PVZGodotZP.Level;

/// <summary>One live Challenge::UpdateRain REANIM_RAIN_SPLASH / REANIM_RAIN_CIRCLE (4826-4854).</summary>
public sealed class RainEffect
{
    public int Serial;
    public bool IsCircle;
    public float X;
    public float Y;
    /// <summary>mColorOverride.a (white RGB): splash 50..200 per source overwrite; circle default 255.</summary>
    public int ColorAlpha = 255;
    public float ScaleX = 1f;
    public float ScaleY = 1f;
    /// <summary>Source Reanimation::mAnimTime (REANIM_PLAY_ONCE, starts at 0).</summary>
    public float AnimTime;
    public int AgeTicks;
}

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
    // Challenge::mRainCounter: ctor 0; UpdateRain decrements every non-paused Stormy tick
    // (including SCENE_LEVEL_INTRO and SCENE_ZOMBIES_WON) and spawns when it goes below 0.
    private int _rainCounter;
    private int _effectCounter;
    private readonly List<RainEffect> _rainEffects = new();
    private int _nextRainSerial;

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
    /// <summary>1051 Board::Update 5917 mEffectCounter: incremented by every non-paused simulated
    /// 100 Hz tick regardless of game scene (Intro, Chooser, Playing, Award, ZombiesWon).
    /// Step() increments it at the top; paused ticks never reach Step(). (1051 mTimeStopCounter
    /// is initialised 0 at Board.cpp:102 and never assigned anywhere in the 1051 sources, so
    /// no time-stop freeze exists in the original; Ice-shroom zombie freeze is mIceTrapCounter
    /// and does not gate Board::Update.) This is NOT Tick: Tick stops in Chooser/Won.</summary>
    public int EffectCounter => _effectCounter;
    /// <summary>Live mRainCounter (Challenge.cpp:87 / UpdateRain 4826-4854).</summary>
    public int RainCounter => _rainCounter;
    public IReadOnlyList<RainEffect> RainEffects => _rainEffects;
    public int RainSpawnCount { get; private set; }
    public int RainSplashSpawnCount { get; private set; }
    public int RainCircleSpawnCount { get; private set; }
    /// <summary>Counter&lt;0 while IsBeforePreloading was true (no draw/spawn, counter not reset).</summary>
    public int RainPreloadSkipCount { get; private set; }
    /// <summary>13 shared-board RNG draws per spawn cycle: 4+4+4+1 (see RollRainSpawn).</summary>
    public int RainRngDraws { get; private set; }
    public int RainLastSpawnTick { get; private set; } = -1;
    public int RainLastSpawnPhaseTick { get; private set; } = -1;
    /// <summary>Battle-tick ordered diagnostic trace: wave/conveyor/rain events for ordering probes.</summary>
    public List<string> BattleOrderTrace { get; } = new();
    internal void RecordBattleOrder(string token) => BattleOrderTrace.Add($"{token}@{BattleTick}");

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

    /// <summary>
    /// CutScene::IsBeforePreloading = mApp-&gt;mGameScene == SCENE_LEVEL_INTRO &amp;&amp; !mPreloaded.
    /// CutScene::Update defers PreloadResources until mBoardUpdateCounter &gt; 1 (CutScene.cpp:1373-1379),
    /// so on the first two Board::Update ticks (our Tick 1..2 at Intro) the rain spawn is suppressed
    /// while mRainCounter still decrements; UpdateRain then starts spawning on update #2.
    /// </summary>
    public bool IsRainBeforePreloading() => Phase == LevelPhase.Intro && Tick <= 1;

    /// <summary>
    /// Challenge::UpdateRain 4826-4854: mRainCounter-- every non-paused Challenge::Update
    /// (called after UpdateStormyNight and before the scene != PLAYING early return, so intro
    /// and SCENE_ZOMBIES_WON also run it). When &lt;0 and not before preloading, consumes the
    /// 13 shared-board RNG draws via StormyNightRules.RollRainSpawn and adds two rain splashes
    /// and one rain circle at RENDER_LAYER_GROUND (source assignment-overwrite order preserved).
    /// </summary>
    internal void UpdateRainTick()
    {
        // Challenge::Update 1905-1908 calls UpdateRain for RAINING_SEEDS as well as Stormy Night.
        if (!IsStormyNight && !RainingSeedsActive)
            return;
        _rainCounter--;
        if (_rainCounter >= 0)
            return;
        if (IsRainBeforePreloading())
        {
            RainPreloadSkipCount++;
            return;
        }
        var roll = StormyNightRules.RollRainSpawn(_rng);
        RainSpawnCount++;
        var spawnTick = BattleTick;
        foreach (var reanim in roll.Reanims)
        {
            _rainEffects.Add(new RainEffect
            {
                Serial = ++_nextRainSerial,
                IsCircle = reanim.IsCircle,
                X = reanim.X,
                Y = reanim.Y,
                ColorAlpha = reanim.ColorAlpha,
                ScaleX = reanim.Scale,
                ScaleY = reanim.Scale,
                AnimTime = 0f,
                AgeTicks = 0,
            });
            if (reanim.IsCircle) RainCircleSpawnCount++; else RainSplashSpawnCount++;
        }
        _rainCounter = roll.NextCounter;
        RainRngDraws += 13;
        RainLastSpawnTick = Tick;
        RainLastSpawnPhaseTick = Phase == LevelPhase.Battle ? spawnTick : TimelineTick;
        if (Phase == LevelPhase.Battle)
            RecordBattleOrder("rain");
        GD.Print($"LEVEL stormy UpdateRain spawn n={RainSpawnCount} tick={Tick} phase={Phase} " +
                 $"nextCounter={_rainCounter} x1y1=({roll.Reanims[0].X:F2},{roll.Reanims[0].Y:F2}) " +
                 $"circle=({roll.Reanims[1].X:F2},{roll.Reanims[1].Y:F2}) x3y3=({roll.Reanims[2].X:F2},{roll.Reanims[2].Y:F2})");
    }

    /// <summary>EffectSystem::Update for live rain reanims (REANIM_PLAY_ONCE, fps 12 from the
    /// EN 1.0.0.1051 Rain_splash (8 frames) / Rain_circle (19 frames) definitions). Newly added
    /// reanims during Challenge::Update receive their first update on the next board tick,
    /// because EffectSystem::Update runs earlier in Board::Update (line 5760 vs 5815).</summary>
    private void AdvanceRainEffects()
    {
        for (var i = _rainEffects.Count - 1; i >= 0; i--)
        {
            var effect = _rainEffects[i];
            effect.AgeTicks++;
            var frames = effect.IsCircle ? StormyNightRules.RainCircleFrames : StormyNightRules.RainSplashFrames;
            effect.AnimTime += 0.01f * StormyNightRules.RainFps / frames;
            if (!(effect.AnimTime >= 1f))
                continue;
            effect.AnimTime = 1f;
            _rainEffects.RemoveAt(i);
        }
    }

    /// <summary>Test hook: one Challenge::UpdateRain tick without the rest of Board::Update.</summary>
    public void StepRainForTest() => UpdateRainTick();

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
        // SCENE_ZOMBIES_WON includes both the house-entry cutscene (_houseEntryActive) and the
        // GameOver dialog that follows (Phase Lost); both still call Challenge::UpdateRain and
        // UpdateStormyNight in 1051 (Challenge.cpp 2152-2155, 1978-1982).
        var scene = _houseEntryActive || Phase == LevelPhase.Lost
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
        // v1.1.6 V116-saves: paused storm updates consume the shared board RNG in the source.
        // That real-time draw count and the state/counter result are not derivable from
        // seed+Tick, so journal them as a "stormpause" action at the current Tick; replay
        // restores the state/counter and discards the same number of draws before subsequent
        // Battle Steps, keeping actor/gameplay evolution identical after a pause.
        var drawsBefore = _rng.DrawCount;
        var stateBefore = _stormyState;
        var counterBefore = _stormyStateCounter;
        _stormyPauseClock.Advance(deltaSeconds, _ => UpdateStormyNightTick(paused: true));
        var drawn = _rng.DrawCount - drawsBefore;
        if (drawn > 0 || _stormyState != stateBefore || _stormyStateCounter != counterBefore)
        {
            // Journal the storm state/counter and shared-RNG draws consumed while paused, at
            // the current (frozen) gameplay Tick. Replay restores the same storm state and
            // discards the same draws before the next Battle Step, so post-pause weather and
            // actor RNG evolution match the live run exactly.
            LogResumeAction("stormpause", a: (int)_stormyState, b: _stormyStateCounter,
                c: (int)Math.Min(100_000, drawn));
        }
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
