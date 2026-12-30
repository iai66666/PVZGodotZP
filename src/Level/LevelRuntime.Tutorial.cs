using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Data;

namespace PVZGodotZP.Level;

/// <summary>1051 MessageStyle numeric values used by the shared Board advice widget.
/// MessageWidget::SetLabel durations (0x404330/0x404590): TUTORIAL_LEVEL1/LEVEL2/LATER=500,
/// TUTORIAL_LEVEL1_STAY/TUTORIAL_LATER_STAY/HINT_STAY=10000. Draw bands (0x4599e0):
/// styles 1/2 -> y400 h110; 3/4/5/9/10/11 -> y476 h100; 6/7/8 -> y527 h55; 0xc/0xd -> y300 h110.
/// All tutorial styles use textOffsetY=-4, HouseofTerror28/cn24b, (253,245,173) + 75t pulse.</summary>
public enum BoardAdviceStyle
{
    TutorialLevel1 = 1,
    TutorialLevel1Stay = 2,
    TutorialLevel2 = 3,
    TutorialLater = 4,
    TutorialLaterStay = 5,
    HintFast = 7,
    HintStay = 8,
    HintTallUnlock = 10,
    BigMiddle = 12,
    BigMiddleFast = 13,
    SlotMachine = 16,
}

/// <summary>v1.0.23 original 1051 1-1/1-2 tutorial (Board::SetTutorialState 0x414cb0,
/// Board::UpdateTutorial 0x4144e0, UpdateGame 0x415920, Board::Plant 0x40fd30,
/// SeedPacket::MouseDown 0x488590, SeedPacket::FlashIfReady 0x487190, ClearCursor 0x412330).
/// All texts/styles/timers/arrow slots/countdown values come from the level JSON tutorial block.</summary>
public sealed partial class LevelRuntime
{
    private int _tutorialState;
    private int _tutorialTimer = -1;
    private bool _tutorialStarted;
    private bool _tutorialDevSkipped;
    private int _tutorialArrowSlot = -1;
    private int _tutorialArrowStartTick;
    private BoardAdviceStyle _boardAdviceStyle = BoardAdviceStyle.HintFast;

    public BoardAdviceStyle BoardAdviceMessageStyle => _boardAdviceStyle;

    /// <summary>Enabled tutorial definition for this run: 1-1/1-2 family, first-adventure gate.
    /// Mirrors local 1051 UpdateGame 0x415920: app mode adventure (0x7f8==0) and
    /// PlayerInfo.playthrough (app+0x82c +0x2c) &lt; 1.</summary>
    private LevelTutorialDefinition? TutorialDef
    {
        get
        {
            if (Definition.Tutorial is not { Enabled: true } t)
                return null;
            if (t.Kind != "level1" && t.Kind != "level2")
                return null;
            if (t.FirstAdventureOnly && !IsFirstTimeAdventureMode)
                return null;
            return t;
        }
    }

    public bool TutorialEnabled => TutorialDef != null;
    public int TutorialState => _tutorialState;
    public int TutorialTimer => _tutorialTimer;
    public bool TutorialStarted => _tutorialStarted;
    public bool TutorialDone => TutorialDef is { } t &&
        ((t.Kind == "level1" && _tutorialState == 4) || (t.Kind == "level2" && _tutorialState == 8));
    /// <summary>Local UpdateZombieSpawning 0x413d00 first check: state == 1 || 2 || 3 || 0xd
    /// returns (1-1). 1-2 states 5..8 never block. Data drives the set via blockSpawningStates.</summary>
    public bool TutorialBlocksSpawning => TutorialDef is { } t && t.BlockSpawningStates.Contains(_tutorialState);
    public bool TutorialArrowVisible => TutorialEnabled && _tutorialArrowSlot >= 0 && Phase == LevelPhase.Battle;
    public int TutorialArrowSlot => _tutorialArrowSlot;
    public int TutorialArrowTicks => _tutorialArrowSlot >= 0 ? Math.Max(0, BattleTick - _tutorialArrowStartTick) : 0;

    /// <summary>SeedPacket::Draw tutorial gray flash (0x488220): 1-1 state 1 with timer==-1 and
    /// the peashooter packet; 1-2 state 5 with the sunflower packet. Flash gray =
    /// GetFlashingColor(mainCounter,75) = 55..255 triangle (75-tick period).</summary>
    public int TutorialFlashCardSlot
    {
        get
        {
            if (TutorialDef is not { } t || t.Flash is not { } flash || Phase != LevelPhase.Battle)
                return -1;
            if (_tutorialState != flash.State)
                return -1;
            if (flash.RequireTimerMinusOne && _tutorialTimer != -1)
                return -1;
            return flash.Slot;
        }
    }

    public int TutorialFlashGrayness
    {
        get
        {
            var age = ((BattleTick % 75) + 75) % 75;
            return Math.Clamp(200 * Math.Abs(37 - age) / 37 + 55, 0, 255);
        }
    }

    internal static int BoardAdviceDurationForStyle(BoardAdviceStyle style) => style switch
    {
        BoardAdviceStyle.TutorialLevel1Stay or BoardAdviceStyle.TutorialLaterStay or BoardAdviceStyle.HintStay => 10000,
        BoardAdviceStyle.BigMiddle => 1500,
        BoardAdviceStyle.SlotMachine => 750,
        _ => 500,
    };

    /// <summary>Test/dev helper: mark an active 1-1/1-2 tutorial complete without touching
    /// countdowns or plants (system tests for sky sun / flag meter run tutorial-independent).</summary>
    public void DevSkipTutorial()
    {
        if (TutorialDef == null) return;
        _tutorialDevSkipped = true;
        ApplyTutorialDevSkip();
    }

    private void ApplyTutorialDevSkip()
    {
        var t = TutorialDef;
        if (t == null) return;
        _tutorialState = t.Kind == "level1" ? 4 : 8;
        _tutorialTimer = -1;
        _tutorialStarted = true;
        _tutorialArrowSlot = -1;
        ClearBoardAdvice();
    }

    private void ResetTutorialState()
    {
        _tutorialState = 0;
        _tutorialTimer = -1;
        _tutorialStarted = false;
        _tutorialArrowSlot = -1;
        _tutorialArrowStartTick = 0;
        // InitializeBattle runs on the Intro->Battle transition; a test/dev skip requested
        // before that transition must survive this reset so the tutorial never starts.
        if (_tutorialDevSkipped)
            ApplyTutorialDevSkip();
    }

    /// <summary>Board::DisplayAdvice for the original tutorial MessageStyles (same shared
    /// BoardAdvice widget/queue as every other DisplayAdvice; replaced immediately because
    /// plain text labels have no REANIM_TEXT_FADE_ON).</summary>
    private void TutorialShowAdvice(LevelTutorialAdviceDefinition advice, bool showArrow = true)
    {
        if (string.IsNullOrEmpty(advice.AdviceKey))
            return;
        if (!Enum.TryParse<BoardAdviceStyle>(advice.MessageStyle, true, out var style))
            style = BoardAdviceStyle.TutorialLevel1;
        _boardAdviceStyle = style;
        BoardAdviceKey = advice.AdviceKey;
        BoardAdviceText = string.Empty;
        BoardAdviceSticky = false;
        BoardAdviceTallUnlock = false;
        BoardAdviceSlotMachine = false;
        BoardAdviceBigMiddleFast = false;
        BoardAdviceBigMiddle = false;
        BoardAdviceTicksRemaining = BoardAdviceDurationForStyle(style);
        BoardAdviceShownCount++;
        if (showArrow && advice.ArrowSlot >= 0)
            TutorialShowArrow(advice.ArrowSlot);
        GD.Print($"LEVEL board advice key={advice.AdviceKey} style={style} ticks={BoardAdviceTicksRemaining} shown={BoardAdviceShownCount}");
    }

    private void TutorialShowArrow(int slot)
    {
        _tutorialArrowSlot = slot;
        _tutorialArrowStartTick = BattleTick;
        GD.Print($"LEVEL tutorial arrow show slot={slot} tick={BattleTick}");
    }

    private void TutorialHideArrow()
    {
        if (_tutorialArrowSlot >= 0)
            GD.Print($"LEVEL tutorial arrow remove slot={_tutorialArrowSlot} tick={BattleTick}");
        _tutorialArrowSlot = -1;
    }

    private int TutorialCardPickupOk(int slot) =>
        slot >= 0 && slot < _battleCards.Count && GetCardPickupResult(slot) == CardPickupResult.Ok ? 1 : 0;

    private int TutorialLivePlantCount()
    {
        if (Bridge is not IActorCombatBridge combat) return 0;
        var count = 0;
        foreach (var snapshot in combat.SnapshotActors())
        {
            if (snapshot.IsPlant && snapshot.IsAlive)
                count++;
        }
        return count;
    }

    private int TutorialCountSeed(string seedId)
    {
        if (string.IsNullOrEmpty(seedId) || Bridge is not IActorCombatBridge combat)
            return 0;
        try
        {
            var plant = Data.GetPlant(seedId);
            if (!Bridge.TryGetActorIdForSeed(plant.SeedIndex, out var actorId))
                return 0;
            var count = 0;
            foreach (var snapshot in combat.SnapshotActors())
            {
                if (snapshot.IsPlant && snapshot.IsAlive &&
                    string.Equals(snapshot.ActorId, actorId, StringComparison.OrdinalIgnoreCase))
                    count++;
            }
            return count;
        }
        catch (KeyNotFoundException)
        {
            return 0;
        }
    }

    /// <summary>Board::CountSunFlowers: living plants with MakesSun (sunflower, twinsunflower,
    /// marigold). Local 0x40d3a0 counts seed types {1, 0x29, 9}.</summary>
    private int TutorialCountSunflowers(LevelTutorialDefinition t)
    {
        var total = 0;
        foreach (var id in new[] { t.SunflowerSeedId, "TWINSUNFLOWER", "MARIGOLD" }
                     .Where(id => !string.IsNullOrEmpty(id)).Distinct(StringComparer.OrdinalIgnoreCase))
            total += TutorialCountSeed(id);
        return total;
    }

    private LevelTutorialEntryDefinition? TutorialEntryFor(LevelTutorialDefinition t, int state)
    {
        var plants = TutorialLivePlantCount();
        foreach (var entry in t.Entries)
        {
            if (entry.State != state) continue;
            if (plants < entry.MinPlants) continue;
            if (entry.MaxPlants >= 0 && plants > entry.MaxPlants) continue;
            return entry;
        }
        return null;
    }

    /// <summary>Board::SetTutorialState 0x414cb0. Applies the matching data entry
    /// (advice/style/duration from the shared BoardAdvice widget, timer, arrow, countdowns).</summary>
    private void TutorialSetState(int state)
    {
        var t = TutorialDef;
        if (t == null) return;
        _tutorialState = state;
        var entry = TutorialEntryFor(t, state);
        if (entry != null)
        {
            if (entry.TimerTicks != -2)
                _tutorialTimer = entry.TimerTicks;
            if (entry.ArrowSlot == -1)
                TutorialHideArrow();
            else if (entry.ArrowSlot >= 0)
                TutorialShowArrow(entry.ArrowSlot);
            if (entry.ClearAdvice)
                ClearBoardAdvice();
            else if (!string.IsNullOrEmpty(entry.AdviceKey))
                TutorialShowAdvice(new LevelTutorialAdviceDefinition
                { AdviceKey = entry.AdviceKey, MessageStyle = entry.MessageStyle }, showArrow: false);
            if (entry.SunCountdownTicks >= 0)
            {
                _skySunCountdown = entry.SunCountdownTicks;
                GD.Print($"LEVEL tutorial sunCountDown={_skySunCountdown} state={state} tick={BattleTick}");
            }
            if (entry.ZombieCountdownTicks >= 0)
                _waveCountdown = entry.ZombieCountdownTicks;
            if (entry.ZombieCountdownStartTicks >= 0)
                _waveCountdownStart = entry.ZombieCountdownStartTicks;
            if (entry.ZombieCountdownIfWaveZeroTicks >= 0 && _waveIndex == 0)
            {
                _waveCountdown = entry.ZombieCountdownIfWaveZeroTicks;
                _waveCountdownStart = entry.ZombieCountdownIfWaveZeroTicks;
                GD.Print($"LEVEL tutorial state={state} wave=0 zombieCountDown={_waveCountdown} start={_waveCountdownStart} tick={BattleTick}");
            }
        }
        GD.Print($"LEVEL tutorial state={state} tick={BattleTick} plants={TutorialLivePlantCount()} timer={_tutorialTimer} advice={BoardAdviceKey} arrow={_tutorialArrowSlot}");
    }

    /// <summary>UpdateGame 0x415920 startup (mainCounter == 1, first-time adventure):
    /// 1-1 -> SetTutorialState(1); 1-2 -> SetTutorialState(5) + ADVICE_PLANT_SUNFLOWER1
    /// (TUTORIAL_LEVEL2, 500) + mTutorialTimer = 500. Called on the first Battle update tick.</summary>
    private void TutorialTick()
    {
        var t = TutorialDef;
        // v1.1.0 G07: 1051 Board::Update 5880 calls UpdateTutorial in every scene; the timer/
        // advice states only start at the first Battle tick (Board::UpdateGame 5822-5834), so
        // continue the same post-start state machine during SCENE_AWARD (Phase.Won) as well.
        if (t == null || Phase is not (LevelPhase.Battle or LevelPhase.Won)) return;
        if (!_tutorialStarted)
        {
            if (BattleTick != 1) return;
            _tutorialStarted = true;
            if (t.InitialState > 0)
                TutorialSetState(t.InitialState);
            if (t.StartAdvice != null)
                TutorialShowAdvice(t.StartAdvice, showArrow: false);
            if (t.StartTimerTicks != 0)
                _tutorialTimer = t.StartTimerTicks;
            // Original Board::Update calls UpdateTutorial BEFORE UpdateGame's startup block,
            // so the startup tick itself does not decrement the tutorial timer.
            GD.Print($"LEVEL tutorial start kind={t.Kind} state={_tutorialState} timer={_tutorialTimer} tick={BattleTick}");
            return;
        }
        if (_tutorialTimer > 0)
            _tutorialTimer--;
        if (t.Kind == "level1")
        {
            if (_tutorialState == 1 && _tutorialTimer == 0)
            {
                if (t.TimerAdvice != null) TutorialShowAdvice(t.TimerAdvice);
                _tutorialTimer = -1;
            }
            if (_tutorialState == 3 && TutorialCardPickupOk(0) == 1)
                TutorialSetState(1);
        }
        else
        {
            if (_tutorialState is 5 or 6 or 7)
            {
                if (_tutorialTimer == 0)
                {
                    if (t.TimerAdvice != null) TutorialShowAdvice(t.TimerAdvice, showArrow: false);
                    _tutorialTimer = -1;
                }
                else if (t.FirstWaveAdvice != null && _waveIndex == 0 && _waveCountdown == t.FirstWaveCountdownTicks)
                {
                    TutorialShowAdvice(t.FirstWaveAdvice, showArrow: false);
                }
            }
            if (_tutorialState == 7 && TutorialCardPickupOk(t.SunflowerPacketSlot) == 1)
                TutorialSetState(5);
        }
    }

    /// <summary>SeedPacket::MouseDown 0x488590: state 1 -> 2 (1-1); state 5 -> 6 with the
    /// sunflower packet, else 7 (1-2).</summary>
    private void OnTutorialCardSelected(int slot)
    {
        var t = TutorialDef;
        if (t == null || Phase != LevelPhase.Battle) return;
        if (t.Kind == "level1")
        {
            if (_tutorialState == 1) TutorialSetState(2);
        }
        else if (_tutorialState == 5)
        {
            TutorialSetState(slot == t.SunflowerPacketSlot ? 6 : 7);
        }
    }

    /// <summary>ClearCursor / RefreshSeedPacketFromCursor 0x412330: state 2 -> 1;
    /// states 6/7 -> 5 when the sunflower packet CanPickUp, else 7.</summary>
    private void OnTutorialCursorCleared()
    {
        var t = TutorialDef;
        if (t == null || Phase != LevelPhase.Battle) return;
        if (t.Kind == "level1")
        {
            if (_tutorialState == 2) TutorialSetState(1);
        }
        else if (_tutorialState is 6 or 7)
        {
            TutorialSetState(TutorialCardPickupOk(t.SunflowerPacketSlot) == 1 ? 5 : 7);
        }
    }

    /// <summary>Board::Plant 0x40fd30 tutorial branches after AddPlant:
    /// 1-1 state 2 -> live plants >= 2 ? state 4 (COMPLETED) : state 3 (REFRESH);
    /// 1-2 state 6 -> count sunflowers; planting SUNFLOWER with count == 2 shows
    /// ADVICE_MORE_SUNFLOWERS (TUTORIAL_LEVEL2, 500); then count < 3 -> state 5/7 by
    /// sunflower packet CanPickUp, else state 8 (COMPLETED).</summary>
    private void OnTutorialPlantPlaced(string plantedSeedId)
    {
        var t = TutorialDef;
        if (t == null || Phase != LevelPhase.Battle) return;
        if (t.Kind == "level1")
        {
            if (_tutorialState != 2) return;
            TutorialSetState(TutorialLivePlantCount() >= t.PlantsToComplete ? 4 : 3);
        }
        else
        {
            if (_tutorialState != 6) return;
            var sunflowers = TutorialCountSunflowers(t);
            if (string.Equals(plantedSeedId, t.SunflowerSeedId, StringComparison.OrdinalIgnoreCase) &&
                sunflowers == 2 && t.SecondSunflowerAdvice != null)
            {
                TutorialShowAdvice(t.SecondSunflowerAdvice, showArrow: false);
                GD.Print($"LEVEL tutorial advice key=ADVICE_MORE_SUNFLOWERS state={_tutorialState} sunflowers={sunflowers} tick={BattleTick}");
            }
            if (sunflowers < t.SunflowersToComplete)
                TutorialSetState(TutorialCardPickupOk(t.SunflowerPacketSlot) == 1 ? 5 : 7);
            else
                TutorialSetState(8);
        }
    }
}
