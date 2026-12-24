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
    /// <summary>Plant::Die 4946-4953 / mSquished 2348-2353: a ladder dies with the plant in its
    /// cell. Called after each Bridge.Tick so shovel/eat/explosion deaths all converge here.</summary>
    public void CleanupLaddersWithoutPlants()
    {
        if (_ladders.Count == 0) return;
        if (Bridge is not IActorCombatBridge combat) return;
        var live = new bool[_ladders.Count];
        foreach (var snapshot in combat.SnapshotActors())
        {
            // Ladder is placed only on WALL_NUT/TALL_NUT/PUMPKIN. When that host dies,
            // the underlying FLOWER_POT is still alive; Plant::Die still clears the ladder
            // (source checks the dying plant, not whether any lower plant remains).
            if (!snapshot.IsPlant || !snapshot.IsAlive) continue;
            var catalog = _ladderCleanupCatalog ??= ActorCatalog.LoadEmbedded();
            if (!catalog.Get(snapshot.ActorId).LadderTarget) continue;
            var col = PlantStackRules.CellColumn(snapshot.X);
            for (var i = 0; i < _ladders.Count; i++)
            {
                if (_ladders[i].Column == col && _ladders[i].Row == snapshot.Row) live[i] = true;
            }
        }
        for (var i = _ladders.Count - 1; i >= 0; i--)
        {
            if (live[i]) continue;
            _ladders[i].IsAlive = false;
            _ladders.RemoveAt(i);
        }
    }
}
