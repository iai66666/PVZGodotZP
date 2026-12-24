namespace PVZGodotZP.Core;

/// <summary>W5 roof final-wave sky drop constants, transcribed from PvZ-Portable Board.cpp
/// 4793-4858 (SetupBungeeDrop / BungeeDropZombie / SpawnZombiesFromSky). Thresholds use the
/// original numeric mLevel (41..50), never a level-id string.</summary>
public readonly record struct RoofSkyDropSpec(int Count, int Points);

public static class RoofSkyDropRules
{
    public const int FirstX = 4;
    public const int LastX = 8;
    public const int FirstY = 0;
    public const int LastY = 4;
    public const int CellWeight = 10000;
    public const int FinalWaveDelayTicks = 200;

    /// <summary>Board.cpp 4828-4842: levels 41/42 count2/points3; 43..45 count3/points5; else 3/7.</summary>
    public static RoofSkyDropSpec ForLevel(int level)
    {
        if (level is 41 or 42) return new RoofSkyDropSpec(2, 3);
        if (level is >= 43 and <= 45) return new RoofSkyDropSpec(3, 5);
        return new RoofSkyDropSpec(3, 7);
    }

    /// <summary>Board.cpp 4793-4808: x=4..8 outer, y=0..4 inner, each weight 10000.</summary>
    public static (int X, int Y, int Weight)[] SetupBungeeDrop()
    {
        var cells = new List<(int X, int Y, int Weight)>(25);
        for (var x = FirstX; x <= LastX; x++)
            for (var y = FirstY; y <= LastY; y++)
                cells.Add((x, y, CellWeight));
        return cells.ToArray();
    }

    /// <summary>PvzpPickFromWeightedGridArray: one Rand(totalWeight) then subtract in order.</summary>
    public static int PickWeightedIndex(IReadOnlyList<int> weights, Mt19937 rng)
    {
        var total = 0;
        for (var i = 0; i < weights.Count; i++) total += Math.Max(0, weights[i]);
        if (total <= 0) return -1;
        var roll = rng.NextBelow(total);
        for (var i = 0; i < weights.Count; i++)
        {
            roll -= Math.Max(0, weights[i]);
            if (roll < 0) return i;
        }
        return -1;
    }
}
