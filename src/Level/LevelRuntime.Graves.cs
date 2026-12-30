using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using PVZGodotZP.Core;
using PVZGodotZP.Data;

namespace PVZGodotZP.Level;

/// <summary>
/// Runtime GridItem for one gravestone (original GRIDITEM_GRAVESTONE). It is created once at
/// board init, occupies its cell from that moment (even while still rising), and is removed
/// only by the generic grave-clear API (e.g. a plant component finishing its consume task).
/// </summary>
public sealed class GraveRuntime
{
    public int Column { get; init; }
    public int Row { get; init; }
    /// <summary>mGridItemCounter: starts at -Rand(range), rises +1 per 100Hz tick while enabled, caps 100.</summary>
    public int Counter { get; set; }
    /// <summary>GRIDITEM_STATE_GRAVESTONE_SPECIAL: uses row 0 of the Tombstones atlas (when Row != 0).</summary>
    public bool IsSpecial { get; set; }
    public int CelLook { get; init; }
    public int CelOffsetX { get; init; }
    public int CelOffsetY { get; init; }
    public bool IsAlive { get; set; } = true;
    public bool IsVisible => IsAlive && Counter > 0;
    public bool IsFullyRisen => IsAlive && Counter >= GravePlacementRules.MaxRiseCounter;
    public float RiseProgress => Math.Clamp(Counter / (float)GravePlacementRules.MaxRiseCounter, 0f, 1f);
}

public sealed partial class LevelRuntime
{
    private readonly List<GraveRuntime> _graves = new();
    private bool _gravesEnabled;
    private int _graveRevealStartTick = -1;
    private int _graveRevealEndTick = -1;
    private int _gravesCleared;
    // r87 Board ctor visual-only mGridCelLook/mGridCelOffset (9x6). An independent generator
    // seeded with _seed replays those 162 draws without ever consuming gameplay _rng.
    private readonly int[,] _gridCelLook = new int[BoardGeometry.Columns, BoardGeometry.MaxRows];
    private readonly int[,] _gridCelOffsetX = new int[BoardGeometry.Columns, BoardGeometry.MaxRows];
    private readonly int[,] _gridCelOffsetY = new int[BoardGeometry.Columns, BoardGeometry.MaxRows];

    /// <summary>Every grave created for this board, in creation order (dead/cleared entries stay for probes).</summary>
    public IReadOnlyList<GraveRuntime> Graves => _graves;
    /// <summary>GetGraveStoneCount(): live gravestones only.</summary>
    public int GraveCount => _graves.Count(grave => grave.IsAlive);
    public int GravesCleared => _gravesCleared;
    public bool GravesEnabled => _gravesEnabled;
    /// <summary>Timeline tick where the night cutscene enables the rising counters; -1 = no timed reveal.</summary>
    public int GraveRevealStartTick => _graveRevealStartTick;
    public int GraveRevealEndTick => _graveRevealEndTick;

    public bool HasGraveAt(int column, int row) => GetGraveAt(column, row) != null;

    public GraveRuntime? GetGraveAt(int column, int row)
    {
        foreach (var grave in _graves)
        {
            if (grave.IsAlive && grave.Column == column && grave.Row == row)
                return grave;
        }
        return null;
    }

    /// <summary>
    /// Remove the live gravestone occupying (column,row). Returns true only when a stone was
    /// actually cleared. The plant-side caller (e.g. GraveBuster at the end of its eat task)
    /// is responsible for checking this result and playing its own feedback.
    /// </summary>
    public bool TryConsumeGraveAt(int column, int row)
    {
        var grave = GetGraveAt(column, row);
        if (grave == null)
            return false;
        grave.IsAlive = false;
        grave.Counter = 0;
        _gravesCleared++;
        GD.Print($"LEVEL grave cleared col={column} row={row} remaining={GraveCount} cleared={_gravesCleared}");
        return true;
    }

    /// <summary>World-X overload for plant components: PixelToGridX(mPosX), same row.</summary>
    public bool TryConsumeGraveAt(float worldX, int row) =>
        TryConsumeGraveAt(BoardGeometry.PixelToGridX((int)MathF.Floor(worldX)), row);

    /// <summary>
    /// Board::InitLevel grave pass. MUST run before WaveBudgetComposer.ComposeSchedule because
    /// the original PickBackground creates gravestones (global Rand(50) per stone + special pick)
    /// before PickZombieWaves; the row choice itself uses a separate level RNG and never advances
    /// the shared board RNG. No graves = no RNG draw at all.
    /// </summary>
    private void InitializeGraves(SeedChooserProfile? chooserProfile)
    {
        InitializeGraveVisualTable();
        // Whack-a-Zombie: initial gravestones are placed by its own weighted 3..8 x 0..4
        // picker (source Challenge::WhackAZombiePlaceGraves(9)); Plan.Graves is empty.
        if (WhackAZombieActive)
        {
            InitializeWhackGraves();
            return;
        }
        if (Plan.Graves.Count == 0)
            return;
        var finishedAdventure = chooserProfile?.AdventureFinished == true ? 1 : 0;
        var levelSeed = GravePlacementRules.LevelRandSeed(_seed, Plan.Index, 0, finishedAdventure);
        var levelRng = new Mt19937(levelSeed);
        var placed = GravePlacementRules.Place(Plan.Graves, Plan.Rows, levelRng, _rng);
        foreach (var stone in placed)
        {
            // Board ctor rolls every grid cell's look/offset before any board action. Take this
            // cell's values from the independent visual table, never from the gameplay generator.
            _graves.Add(new GraveRuntime
            {
                Column = stone.Column,
                Row = stone.Row,
                Counter = stone.Counter,
                IsSpecial = stone.IsSpecial,
                CelLook = _gridCelLook[stone.Column, stone.Row],
                CelOffsetX = _gridCelOffsetX[stone.Column, stone.Row],
                CelOffsetY = _gridCelOffsetY[stone.Column, stone.Row],
            });
        }
        GD.Print($"LEVEL graves init count={_graves.Count} levelRngSeed={levelSeed} " +
                 $"positions=[{string.Join(";", _graves.Select(g => $"({g.Column},{g.Row}){g.Counter}{(g.IsSpecial ? "*" : string.Empty)}"))}]");
    }

    /// <summary>
    /// r87 Board::Board cpp:117-125 visual-only table: for i=0..8, j=0..5 draw
    /// mGridCelLook=Rand(20), mGridCelOffset[i][j][0]=Rand(10)-5, then [1] likewise.
    /// Independent Mt19937 seeded with the same board seed reproduces the original look
    /// and shifts without touching _rng, so every wave/speed/loot stream stays identical.
    /// </summary>
    private void InitializeGraveVisualTable()
    {
        var visualRng = new Mt19937(_seed);
        for (var column = 0; column < BoardGeometry.Columns; column++)
        {
            for (var row = 0; row < BoardGeometry.MaxRows; row++)
            {
                _gridCelLook[column, row] = visualRng.NextBelow(20);
                // Original PvZ-Portable Board.cpp:123-124 also rolls Rand(10)-5 for X/Y and
                // GridItem.cpp:196-198 adds it to the grave draw origin. User request (r92):
                // the tombstone must sit at the grid centre (zombie rise / Grave Buster align).
                // Keep consuming the same two draws so the per-cell look sequence is unchanged,
                // then force the placement offsets to 0 (no per-grave horizontal/vertical jitter).
                _ = visualRng.NextBelow(10);
                _ = visualRng.NextBelow(10);
                _gridCelOffsetX[column, row] = 0;
                _gridCelOffsetY[column, row] = 0;
            }
        }
    }

    /// <summary>Called from the constructor after camera/lawn parsing; sets the generic reveal window.</summary>
    private void ConfigureGraveReveal(int startTick, int revealTicks)
    {
        if (_graves.Count == 0 || revealTicks <= 0)
        {
            _graveRevealStartTick = -1;
            _graveRevealEndTick = -1;
            return;
        }
        _graveRevealStartTick = Math.Max(0, startTick);
        _graveRevealEndTick = _graveRevealStartTick + revealTicks;
    }

    /// <summary>
    /// Per-100Hz-step gravestone counter update (original Board::UpdateGridItems): only while
    /// mEnableGraveStones is true, every living stone increments toward 100.
    /// </summary>
    private void IncrementGraveCounters()
    {
        if (!_gravesEnabled)
            return;
        foreach (var grave in _graves)
        {
            if (grave.IsAlive && grave.Counter < GravePlacementRules.MaxRiseCounter)
                grave.Counter++;
        }
    }

    /// <summary>Called once at the end of every non-Battle Step while the intro/lawn/ready timeline advances.</summary>
    private void AdvanceGraveTimelineTick()
    {
        if (_graves.Count == 0)
            return;
        if (!_gravesEnabled && _graveRevealStartTick >= 0 && TimelineTick >= _graveRevealStartTick)
        {
            _gravesEnabled = true;
            // v1.0.28 CutScene.cpp 1246-1250: mEnableGraveStones = true; AddGraveStoneParticles()
            // (one PARTICLE_GRAVE_STONE_RISE + FOLEY_DIRT_RISE per live stone).
            AddGraveStoneParticlesForAllLiveGraves();
            GD.Print($"LEVEL graves reveal start tick={TimelineTick} count={GraveCount} " +
                     $"window={_graveRevealStartTick}..{_graveRevealEndTick}");
        }
        IncrementGraveCounters();
    }

    /// <summary>
    /// Battle entry fallback for data without a timed reveal window (e.g. legacy v2 graves):
    /// the stones are already fully risen. With a timed window this is a no-op so the cutscene
    /// timing stays authoritative.
    /// </summary>
    private void PrepareGravesForBattle()
    {
        if (WhackAZombieActive)
        {
            // Whack has no cutscene grave time: mEnableGraveStones flips true when PLAYING
            // starts. Stones keep their negative counter (-Rand(50)) and rise in the first
            // battle ticks; refills added later rise the same way.
            _gravesEnabled = true;
            return;
        }
        if (_graves.Count == 0 || _graveRevealStartTick >= 0)
            return;
        _gravesEnabled = true;
        foreach (var grave in _graves)
        {
            if (grave.IsAlive && grave.Counter < GravePlacementRules.MaxRiseCounter)
                grave.Counter = GravePlacementRules.MaxRiseCounter;
        }
    }
}
