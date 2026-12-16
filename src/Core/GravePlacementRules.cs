using System;
using System.Collections.Generic;
using PVZGodotZP.Data;

namespace PVZGodotZP.Core;

/// <summary>One gravestone placed during Board::InitLevel (row picked on the separate level RNG).</summary>
public readonly record struct PlacedGraveStone(int Column, int Row, int Counter, bool IsSpecial);

/// <summary>
/// Pure rules for generic gravestone placement (GOTY Board::InitLevel/AddGraveStones cross-check;
/// local 1.0.0.1051 column/count tables live in level JSON, never in code).
/// Two independent streams are consumed in source order:
///   * level RNG: Next(MAX_GRID_SIZE_Y=6) per candidate row until a valid row is found, one per grave;
///   * shared board RNG: Rand(counterRandomRange) per grave as AddAGraveStone runs, then Rand(count)
///     once for PickSpecialGraveStone.
/// </summary>
public static class GravePlacementRules
{
    public const int MaxRiseCounter = 100;
    public const int DefaultCounterRandomRange = 50;

    /// <summary>Original GetLevelRandSeed: playerId + boardRandSeed + finishedAdventure*101 + mLevel.</summary>
    public static uint LevelRandSeed(uint boardRandSeed, int levelIndex, int playerId = 0, int finishedAdventure = 0)
    {
        unchecked
        {
            return boardRandSeed + (uint)playerId + (uint)(finishedAdventure * 101) + (uint)levelIndex;
        }
    }

    /// <summary>
    /// Board::InitLevel grave pass. The returned list is in creation order (JSON column order, then
    /// rising order within each column). Returns an empty list when there are no sites.
    /// </summary>
    public static List<PlacedGraveStone> Place(
        IReadOnlyList<GraveSitePlan> sites, int rows, Mt19937 levelRng, Mt19937 boardRng)
    {
        ArgumentNullException.ThrowIfNull(sites);
        ArgumentNullException.ThrowIfNull(levelRng);
        ArgumentNullException.ThrowIfNull(boardRng);
        var placed = new List<PlacedGraveStone>();
        if (sites.Count == 0 || rows <= 0)
            return placed;
        rows = Math.Min(rows, BoardGeometry.MaxRows);
        // occupancy[column * MaxRows + row] mirrors Board::CanAddGraveStoneAt (no duplicate in a column).
        var occupied = new bool[BoardGeometry.Columns * BoardGeometry.MaxRows];
        foreach (var site in sites)
        {
            if (site.Count <= 0 || site.Column < 0 || site.Column >= BoardGeometry.Columns)
                continue;
            var column = site.Column;
            var allowed = 0;
            for (var y = 0; y < rows; y++)
            {
                if (!occupied[column * BoardGeometry.MaxRows + y])
                    allowed++;
            }
            // AddGraveStones clamps theCount to the number of cells that can hold a stone.
            var target = Math.Min(site.Count, allowed);
            var count = 0;
            var guard = 0;
            while (count < target && guard++ < 1_000_000)
            {
                // Source uses Next(MAX_GRID_SIZE_Y)=Next(6), including the dirt row 5 rejection.
                var y = levelRng.NextBelow(BoardGeometry.MaxRows);
                if (y >= rows || occupied[column * BoardGeometry.MaxRows + y])
                    continue;
                occupied[column * BoardGeometry.MaxRows + y] = true;
                var range = site.CounterRandomRange > 0 ? site.CounterRandomRange : 0;
                // Board::AddAGraveStone: mGridItemCounter = -Rand(range); global shared Rand.
                var counter = range > 0 ? -boardRng.NextBelow(range) : 0;
                placed.Add(new PlacedGraveStone(column, y, counter, false));
                count++;
            }
        }
        // Board::PickSpecialGraveStone: PvzpPickFromArray -> global Rand(count) once.
        if (placed.Count > 0)
        {
            var special = boardRng.NextBelow(placed.Count);
            placed[special] = placed[special] with { IsSpecial = true };
        }
        return placed;
    }
}
