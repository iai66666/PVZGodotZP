using System;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Data;

namespace PVZGodotZP.Level;

/// <summary>
/// r141: fog (Board::StageHasFog / LeftFogColumn / mGridCelFog / mFogOffset / mFogBlownCountDown).
/// All formulas live in Core.FogRules; this partial owns the live per-battle state and wires it
/// into the same 100 Hz tick order as the original Board::Update / UpdateGame / UpdateFog:
///   intro tick:  CutScene::Update (timeline advance + roll-in decrement) -> UpdateGame offset
///                (intro curve 200..0) -> UpdateFog (refill + plant clearing)
///   battle tick: UpdateGame offset (2000..0 / linear) -> ... -> countdown-- -> UpdateFog
/// Original Board::InitLevel (before the cutscene) is the constructor call InitializeFogForLevel;
/// the project's InitializeBattle is the START of playing and must not re-init a fog state that
/// the intro already advanced (the original Board is InitLevel'd once). A runtime constructed
/// directly into Battle without an intro follows CutScene's fast-forward block: countdown=0,
/// offset=0, grid stays 0 and fades in at +3 per battle tick.
/// </summary>
public sealed partial class LevelRuntime
{
    // Board.h:151 int32_t mGridCelFog[MAX_GRID_SIZE_X][MAX_GRID_SIZE_Y + 1]; 9x7 (y=6 uses look row 0).
    private readonly int[,] _gridCelFog = new int[BoardGeometry.Columns, FogRules.FogRows];
    private float _fogOffset;
    private int _fogBlownCountDown;
    private int _fogRollInTick = -1;
    private int _fogShiftTicks;

    /// <summary>Board::StageHasFog: level data explicitly enabled a fog block (terrain.kind=fog).</summary>
    public bool StageHasFog => Plan.Fog is { Enabled: true };
    /// <summary>Board::LeftFogColumn (data: LevelDefinition.Fog.LeftColumn); 0 when no fog.</summary>
    public int FogLeftColumn => Plan.Fog?.LeftColumn ?? 0;
    /// <summary>Live mFogOffset (float, stage pixels).</summary>
    public float FogOffset => _fogOffset;
    /// <summary>Live mFogBlownCountDown (100 Hz ticks; 0 = normal speed).</summary>
    public int FogBlownCountDown => _fogBlownCountDown;
    /// <summary>Cutscene tick (ms, project TimelineTick units) where CutScene::Update starts the roll-in decrement.</summary>
    public int FogRollInTick => _fogRollInTick;
    /// <summary>r141 CutScene mFogTime (ticks) added before ReadySetPlantStart/BattleStart; 0 without fog.</summary>
    public int FogShiftTicks => _fogShiftTicks;

    /// <summary>mGridCelFog[column][row] (row 0..6). Out of range returns 0.</summary>
    public int FogOpacityAt(int column, int row) =>
        column >= 0 && column < BoardGeometry.Columns && row >= 0 && row < FogRules.FogRows
            ? _gridCelFog[column, row] : 0;

    /// <summary>mGridCelLook[column][row % 6] (Board.cpp 7417: y=6 reuses row 0's look).</summary>
    public int GridCelLookAt(int column, int row)
    {
        if (column < 0 || column >= BoardGeometry.Columns) return 0;
        var lookRow = row % BoardGeometry.MaxRows;
        if (lookRow < 0) lookRow += BoardGeometry.MaxRows;
        return _gridCelLook[column, lookRow];
    }

    /// <summary>
    /// Original Board::InitLevel 1547-1551 (called from LawnApp before the intro): zero the
    /// 9x7 grid, then if StageHasFog countdown=200 and offset=1065-LeftFogColumn()*80.
    /// </summary>
    private void InitializeFogForLevel(int graveRevealTicks)
    {
        Array.Clear(_gridCelFog);
        _fogOffset = 0f;
        _fogBlownCountDown = 0;
        _fogRollInTick = -1;
        if (!StageHasFog)
            return;
        _fogBlownCountDown = FogRules.InitialCountdown;
        _fogOffset = FogRules.MaxFogOffset(FogLeftColumn);
        // CutScene::Update 1251: TimeFogRollIn + mSodTime + mGraveStoneTime + mCrazyDaveTime.
        var sodTicks = HasSod ? _sodEndTick - _sodStartTick : 0;
        _fogRollInTick = Plan.Fog!.RollInTickOverride
            ?? FogRules.FogRollInTick(sodTicks, graveRevealTicks, _daveShiftTicks);
        GD.Print($"LEVEL fog init left={FogLeftColumn} countdown={_fogBlownCountDown} " +
                 $"offset={_fogOffset} rollInTick={_fogRollInTick} (sod={sodTicks} grave={graveRevealTicks} dave={_daveShiftTicks})");
    }

    /// <summary>
    /// CutScene.cpp 1009-1013 fast-forward: when the intro never runs (project runtime starts
    /// in Battle) or SkipIntro() jumps over the roll-in, countdown=0 and offset=0. The grid is
    /// left as-is (Board::InitLevel zeros), so the battle tick's UpdateFog fade (+3) fills it.
    /// </summary>
    private void SkipIntroFogRollIn()
    {
        if (!StageHasFog)
            return;
        if (_fogBlownCountDown > 0)
        {
            _fogBlownCountDown = 0;
            _fogOffset = 0f;
        }
    }

    /// <summary>
    /// CutScene::Update 1248-1260 one 100 Hz step: only after the roll-in tick; clamp >200 to 200,
    /// then decrement. Called after TimelineTick advanced by 10 in an intro-like phase.
    /// </summary>
    private void AdvanceFogCutsceneTick()
    {
        if (!StageHasFog)
            return;
        var next = FogRules.AdvanceCutsceneCountdown(_fogBlownCountDown, TimelineTick, _fogRollInTick);
        _fogBlownCountDown = next;
    }

    /// <summary>
    /// Board::UpdateGame 5662-5677 fog offset block. isIntro selects the SCENE_LEVEL_INTRO
    /// branch (the project Intro/Chooser/LawnLay/ReadySetPlant phases are all the original's
    /// one SCENE_LEVEL_INTRO cutscene). Call once per tick BEFORE the countdown decrement.
    /// </summary>
    private void UpdateFogOffsetStep(bool isIntro)
    {
        if (!StageHasFog || _fogBlownCountDown <= 0)
            return;
        _fogOffset = FogRules.UpdateFogOffset(_fogOffset, _fogBlownCountDown, FogLeftColumn, isIntro);
    }

    /// <summary>Board::UpdateGame 5699-5702: decrement once per playing 100 Hz tick.</summary>
    private void DecrementFogBlownCountdown()
    {
        if (_fogBlownCountDown > 0)
            _fogBlownCountDown--;
    }

    /// <summary>
    /// Board::UpdateFog 7356-7398: if StageHasFog, refill x=Left..8 / y=0..6 (left column caps
    /// at 200) and then let live on-ground PLANTERN (size 4) / TORCHWOOD (size 1) plants call
    /// ClearFogAroundPlant. Uses only absolute grid/plant data: no viewport/window pixels.
    /// </summary>
    private void UpdateFogGridStep()
    {
        if (!StageHasFog)
            return;
        FogRules.Refill(_gridCelFog, FogLeftColumn, _fogBlownCountDown);
        if (Bridge is not IActorCombatBridge combat)
            return;
        foreach (var snapshot in combat.SnapshotActors())
        {
            if (!snapshot.IsPlant || !snapshot.IsAlive)
                continue;
            var size = FogClearSizeFor(snapshot.ActorId);
            if (size == 0)
                continue;
            // Plant::NotOnGround() = squash states | mSquished | bungee-rising | mDead. The project
            // has no bungee plant state; mSquished is on ActorInstance (plants stay IsAlive during
            // the 500-tick squish). Bungee is not part of W4 4-1..4-10 (BUNGEE is 5-1).
            if (Bridge is ActorSceneBridge scene && scene.TryGetActorState(snapshot.Handle) is { Squished: true })
                continue;
            var column = BoardGeometry.PixelToGridX((int)MathF.Floor(snapshot.X));
            FogRules.ClearFogAroundPlant(_gridCelFog, FogLeftColumn, column, snapshot.Row, size,
                _fogOffset, _fogBlownCountDown);
        }
    }

    /// <summary>Original Board::UpdateFog seed switch: PLANTERN->4, TORCHWOOD->1, everything else 0.</summary>
    private int FogClearSizeFor(string actorId)
    {
        for (var i = 0; i < Data.Plants.Count; i++)
        {
            var plant = Data.Plants[i];
            if (!string.Equals(plant.ActorId, actorId, StringComparison.Ordinal))
                continue;
            if (string.Equals(plant.Id, "PLANTERN", StringComparison.Ordinal))
                return 4;
            if (string.Equals(plant.Id, "TORCHWOOD", StringComparison.Ordinal))
                return 1;
            return 0;
        }
        return 0;
    }

    /// <summary>
    /// r141 reserved Blover interface: Plant::BlowAwayFliers 4276 sets mFogBlownCountDown=4000.
    /// Blover's balloon logic/sound/card is NOT implemented here; a later task calls this on the
    /// same tick as its Blover. Sets the field unconditionally, exactly like the source line.
    /// </summary>
    public void BlowFogWithBlover() => _fogBlownCountDown = FogRules.BloverCountdown;

    /// <summary>Generic field writer reserved for Blover/debug (Board.cpp 'B' key sets 2200).</summary>
    public void SetFogBlownCountDown(int value) => _fogBlownCountDown = Math.Max(0, value);
}