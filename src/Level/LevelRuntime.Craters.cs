using System;
using System.Collections.Generic;
using Godot;
using PVZGodotZP.Core;

namespace PVZGodotZP.Level;

/// <summary>
/// Runtime GridItem for GRIDITEM_CRATER (GOTY Board::AddACrater 492-500, UpdateGridItems 9341-9351,
/// DrawCrater 241-313). Counter starts at the caller duration (Doom-shroom 18000 ticks); while the
/// board is playing it decrements once per 100 Hz tick and the crater disappears at 0. Occupies its
/// cell for planting (CanPlant rejects), never touches gravestones. Added by DoomBlastComponent via
/// IActorHost.CraterRequest → ActorSceneBridge.CraterRequest → LevelRuntime.AddCrater.
/// </summary>
public sealed class CraterRuntime
{
    public int Column { get; init; }
    public int Row { get; init; }
    public int Counter { get; set; }
    /// <summary>Host Tick when the crater was added: UpdateGridItems runs before plants in the
    /// original Board::Update, so a crater created this tick must not decrement until next tick.</summary>
    public int CreatedTick { get; init; }
    public bool IsAlive => Counter > 0;
}

public sealed partial class LevelRuntime
{
    private readonly List<CraterRuntime> _craters = new();

    /// <summary>Every crater created on this board (including expired entries; IsAlive filters).</summary>
    public IReadOnlyList<CraterRuntime> Craters => _craters;
    public int CraterCount
    {
        get
        {
            var count = 0;
            foreach (var crater in _craters)
                if (crater.IsAlive) count++;
            return count;
        }
    }

    public bool HasCraterAt(int column, int row)
    {
        foreach (var crater in _craters)
            if (crater.IsAlive && crater.Column == column && crater.Row == row)
                return true;
        return false;
    }

    public CraterRuntime? GetCraterAt(int column, int row)
    {
        foreach (var crater in _craters)
            if (crater.IsAlive && crater.Column == column && crater.Row == row)
                return crater;
        return null;
    }

    /// <summary>GridItem::GRIDITEM_CRATER creation (AddACrater) at a grid cell.</summary>
    public CraterRuntime AddCrater(int column, int row, int durationTicks)
    {
        var crater = new CraterRuntime
        {
            Column = column,
            Row = row,
            Counter = Math.Max(0, durationTicks),
            CreatedTick = Tick,
        };
        _craters.Add(crater);
        GD.Print($"LEVEL crater added col={column} row={row} ticks={crater.Counter} tick={Tick}");
        return crater;
    }

    /// <summary>Doom-shroom passes its logical plant X (PixelToGridX(mX)); row = plant row.</summary>
    public CraterRuntime AddCrater(float worldX, int row, int durationTicks) =>
        AddCrater(BoardGeometry.PixelToGridX((int)MathF.Floor(worldX)), row, durationTicks);

    /// <summary>Board::UpdateGridItems crater counter pass (once per Battle 100 Hz tick).</summary>
    private void AdvanceCraters()
    {
        foreach (var crater in _craters)
        {
            if (!crater.IsAlive || crater.CreatedTick == Tick)
                continue;
            crater.Counter--;
            if (crater.Counter == 0)
                GD.Print($"LEVEL crater expired col={crater.Column} row={crater.Row} tick={Tick}");
        }
    }

    private void ClearCraters() => _craters.Clear();
}
