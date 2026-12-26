using System.Collections.Generic;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;

namespace PVZGodotZP.Level;

/// <summary>Runtime GridItem_LADDER (Board.cpp 440-490 AddALadder): cell, alive flag; draw at
/// GridToPixelX(col)+25, GridToPixelY(col,row)-4 scaled0.8 (GridItem::DrawLadder 403-410).</summary>
public sealed class LadderRuntime
{
    public int Column { get; init; }
    public int Row { get; init; }
    public bool IsAlive { get; set; } = true;
}

public sealed partial class LevelRuntime
{
    private readonly List<LadderRuntime> _ladders = new();
    private static ActorCatalog? _ladderCleanupCatalog;
    // R106 Plant::Die 4946-4953: ANY non-flying plant dying in a ladder cell calls
    // GridItemDie, independent of what other plant(s) remain in that cell. Track the
    // previous Battle tick's live handles and clear a ladder when any previous occupant
    // in its cell has disappeared (the Bridge.Tick snapshot is after all death paths).
    private readonly Dictionary<int, (int Column, int Row)> _ladderTrackedPlants = new();
    public IReadOnlyList<LadderRuntime> Ladders => _ladders;
    public bool HasLadderAt(int column, int row)
    {
        for (var i = 0; i < _ladders.Count; i++)
        {
            var ladder = _ladders[i];
            if (ladder.IsAlive && ladder.Column == column && ladder.Row == row) return true;
        }
        return false;
    }
    public LadderRuntime? GetLadderAt(int column, int row)
    {
        for (var i = 0; i < _ladders.Count; i++)
        {
            var ladder = _ladders[i];
            if (ladder.IsAlive && ladder.Column == column && ladder.Row == row) return ladder;
        }
        return null;
    }
    /// <summary>Board::AddALadder 482-490: a board cell gets one live ladder GridItem.</summary>
    public bool AddLadderAt(int column, int row)
    {
        if (column < 0 || column >= BoardGeometry.Columns || row < 0 || row >= BoardGeometry.MaxRows)
            return false;
        if (HasLadderAt(column, row)) return true;
        _ladders.Add(new LadderRuntime { Column = column, Row = row });
        return true;
    }
    public bool RemoveLadderAt(int column, int row)
    {
        var removed = false;
        for (var i = _ladders.Count - 1; i >= 0; i--)
        {
            var ladder = _ladders[i];
            if (!ladder.IsAlive || ladder.Column != column || ladder.Row != row) continue;
            ladder.IsAlive = false;
            _ladders.RemoveAt(i);
            removed = true;
        }
        return removed;
    }
    public int ClearLaddersInRow(int row)
    {
        var count = 0;
        for (var i = _ladders.Count - 1; i >= 0; i--)
        {
            if (_ladders[i].Row != row) continue;
            _ladders[i].IsAlive = false;
            _ladders.RemoveAt(i);
            count++;
        }
        return count;
    }
    public void ClearLadders() => _ladders.Clear();
    /// <summary>W5 M4: Board mGridItems GRIDITEM_LADDER candidates for Magnet-shroom 2118-2157.
    /// Handle is a stable cell id so the plant can consume the exact placed ladder.</summary>
    public IReadOnlyList<MagnetLadderItem> MagnetLadderItems()
    {
        var items = new List<MagnetLadderItem>(_ladders.Count);
        for (var i = 0; i < _ladders.Count; i++)
        {
            var ladder = _ladders[i];
            if (!ladder.IsAlive) continue;
            items.Add(new MagnetLadderItem((long)ladder.Row * BoardGeometry.Columns + ladder.Column, ladder.Column, ladder.Row));
        }
        return items;
    }
    /// <summary>MagnetLadderRequest -> GridItemDie: remove the picked placed ladder (and only it).</summary>
    public bool MagnetLadderRequest(in MagnetLadderItem ladder)
    {
        var expected = (long)ladder.Row * BoardGeometry.Columns + ladder.Column;
        if (ladder.Handle != expected) return false;
        return RemoveLadderAt(ladder.Column, ladder.Row);
    }
    /// <summary>Plant::Die 4946-4953 / mSquished 2348-2353: a ladder dies with the plant in its
    /// cell. Called after each Bridge.Tick so shovel/eat/explosion deaths all converge here.</summary>
    public void CleanupLaddersWithoutPlants()
    {
        if (Bridge is not IActorCombatBridge combat) return;
        var catalog = _ladderCleanupCatalog ??= ActorCatalog.LoadEmbedded();
        var current = new Dictionary<int, (int Column, int Row)>();
        foreach (var snapshot in combat.SnapshotActors())
        {
            if (!snapshot.IsPlant || !snapshot.IsAlive) continue;
            if (catalog.Get(snapshot.ActorId).PlantFlying) continue; // Plant::IsFlying excludes INSTANT_COFFEE
            // R163: Plant::Die uses the FIXED mPlantCol, not the live mX. A jumping Squash moves
            // mX across columns while mPlantCol stays its planting cell (PlantStackRules.CellColumn
            // prefers the stored PlantCellColumn). Using snapshot.X here tracked the airborne
            // squash in its landing column, so the original cell's ladder was never cleared when
            // the squash later died.
            var state = (Bridge as ActorSceneBridge)?.TryGetActorState(snapshot.Handle);
            var cellColumn = state is not null
                ? PlantStackRules.CellColumn(state)
                : PlantStackRules.CellColumn(snapshot.X);
            current[snapshot.Handle] = (cellColumn, snapshot.Row);
        }
        if (_ladders.Count > 0)
        {
            for (var i = _ladders.Count - 1; i >= 0; i--)
            {
                var ladder = _ladders[i];
                var anyDiedInCell = false;
                foreach (var previous in _ladderTrackedPlants)
                {
                    if (previous.Value.Column != ladder.Column || previous.Value.Row != ladder.Row) continue;
                    // Handle absent/dead this tick => that plant ran Plant::Die in this Tick.
                    if (current.ContainsKey(previous.Key)) continue;
                    anyDiedInCell = true;
                    break;
                }
                if (!anyDiedInCell) continue;
                ladder.IsAlive = false;
                _ladders.RemoveAt(i);
            }
        }
        _ladderTrackedPlants.Clear();
        foreach (var pair in current) _ladderTrackedPlants[pair.Key] = pair.Value;
    }
}
