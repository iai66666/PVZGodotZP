using System;
using System.Collections.Generic;

namespace PVZGodotZP.Core.ZenGarden;

public readonly record struct ZenGridPlacement(int PixelX, int PixelY, int GridX, int GridY);
public readonly record struct ZenGridPoint(int X, int Y);

/// <summary>Original BackgroundType values that select a Zen table (not a garden save kind).</summary>
public enum ZenGardenBackground
{
    Other = 0,
    Greenhouse,
    MushroomGarden,
    Zombiquarium,
}

/// <summary>
/// The three exact 1051 special grid placement tables (ZenGarden.cpp:22-78). All lookups
/// use the source order. Pixel hit rectangles are inclusive at both ends: [pixel,pixel+80]
/// x [pixel,pixel+85]. Grid coordinates are 0-based; the screen Y is NOT a row number.
/// </summary>
public static class ZenGardenGrid
{
    public const int MainColumns = 8;
    public const int MainRows = 4;
    public const int SideColumns = 8;
    public const int MainCapacity = 32;
    public const int HitWidth = 80;
    public const int HitHeight = 85;

    private static readonly ZenGridPlacement[] Greenhouse =
    {
        new(73, 73, 0, 0), new(155, 71, 1, 0), new(239, 68, 2, 0), new(321, 73, 3, 0),
        new(406, 71, 4, 0), new(484, 67, 5, 0), new(566, 70, 6, 0), new(648, 72, 7, 0),
        new(67, 168, 0, 1), new(150, 165, 1, 1), new(232, 170, 2, 1), new(314, 175, 3, 1),
        new(416, 173, 4, 1), new(497, 170, 5, 1), new(578, 164, 6, 1), new(660, 168, 7, 1),
        new(41, 268, 0, 2), new(130, 266, 1, 2), new(219, 260, 2, 2), new(310, 266, 3, 2),
        new(416, 267, 4, 2), new(504, 261, 5, 2), new(594, 265, 6, 2), new(684, 269, 7, 2),
        new(37, 371, 0, 3), new(124, 369, 1, 3), new(211, 368, 2, 3), new(302, 369, 3, 3),
        new(425, 375, 4, 3), new(512, 368, 5, 3), new(602, 365, 6, 3), new(691, 368, 7, 3),
    };

    private static readonly ZenGridPlacement[] Mushroom =
    {
        new(110, 441, 0, 0), new(237, 360, 1, 0), new(298, 458, 2, 0), new(355, 296, 3, 0),
        new(387, 203, 4, 0), new(460, 385, 5, 0), new(486, 478, 6, 0), new(552, 283, 7, 0),
    };

    private static readonly ZenGridPlacement[] Aquarium =
    {
        new(113, 185, 0, 0), new(306, 120, 1, 0), new(356, 270, 2, 0), new(622, 120, 3, 0),
        new(669, 270, 4, 0), new(122, 355, 5, 0), new(365, 458, 6, 0), new(504, 417, 7, 0),
    };

    public static IReadOnlyList<ZenGridPlacement> GreenhousePlacements => Greenhouse;
    public static IReadOnlyList<ZenGridPlacement> MushroomPlacements => Mushroom;
    public static IReadOnlyList<ZenGridPlacement> AquariumPlacements => Aquarium;

    /// <summary>GardenKind table selector. Wheelbarrow has no table and returns an empty list.</summary>
    public static IReadOnlyList<ZenGridPlacement> GetPlacements(GardenKind kind) => kind switch
    {
        GardenKind.Main => Greenhouse,
        GardenKind.Mushroom => Mushroom,
        GardenKind.Aquarium => Aquarium,
        _ => Array.Empty<ZenGridPlacement>(),
    };

    /// <summary>BackgroundKind -> table (D04): Zombiquarium selects the aquarium table independent of garden kind.</summary>
    public static IReadOnlyList<ZenGridPlacement> GetPlacements(ZenGardenBackground background) => background switch
    {
        ZenGardenBackground.Greenhouse => Greenhouse,
        ZenGardenBackground.MushroomGarden => Mushroom,
        ZenGardenBackground.Zombiquarium => Aquarium,
        _ => Array.Empty<ZenGridPlacement>(),
    };

    public static ZenGardenBackground BackgroundFor(GardenKind kind) => kind switch
    {
        GardenKind.Main => ZenGardenBackground.Greenhouse,
        GardenKind.Mushroom => ZenGardenBackground.MushroomGarden,
        GardenKind.Aquarium => ZenGardenBackground.Zombiquarium,
        _ => ZenGardenBackground.Other,
    };

    public static bool TryGetPlacement(GardenKind kind, int gridX, int gridY, out ZenGridPlacement placement)
    {
        foreach (var candidate in GetPlacements(kind))
        {
            if (candidate.GridX == gridX && candidate.GridY == gridY)
            {
                placement = candidate;
                return true;
            }
        }
        placement = default;
        return false;
    }

    /// <summary>True for a legal occupied coordinate. Wheelbarrow's only legal coordinate is (0,0).</summary>
    public static bool IsValidGrid(GardenKind kind, int gridX, int gridY)
    {
        if (kind == GardenKind.Wheelbarrow) return gridX == 0 && gridY == 0;
        if (!Enum.IsDefined(kind)) return false;
        return TryGetPlacement(kind, gridX, gridY, out _);
    }

    public static int GridToPixelX(GardenKind kind, int gridX, int gridY) =>
        TryGetPlacement(kind, gridX, gridY, out var p) ? p.PixelX : -1;

    public static int GridToPixelY(GardenKind kind, int gridX, int gridY) =>
        TryGetPlacement(kind, gridX, gridY, out var p) ? p.PixelY : -1;

    public static bool TryGridToPixel(GardenKind kind, int gridX, int gridY, out int pixelX, out int pixelY)
    {
        if (TryGetPlacement(kind, gridX, gridY, out var p))
        {
            pixelX = p.PixelX;
            pixelY = p.PixelY;
            return true;
        }
        pixelX = pixelY = -1;
        return false;
    }

    public static int PixelToGridX(GardenKind kind, int pixelX, int pixelY)
    {
        foreach (var p in GetPlacements(kind))
            if (pixelX >= p.PixelX && pixelX <= p.PixelX + HitWidth && pixelY >= p.PixelY && pixelY <= p.PixelY + HitHeight)
                return p.GridX;
        return -1;
    }

    public static int PixelToGridY(GardenKind kind, int pixelX, int pixelY)
    {
        foreach (var p in GetPlacements(kind))
            if (pixelX >= p.PixelX && pixelX <= p.PixelX + HitWidth && pixelY >= p.PixelY && pixelY <= p.PixelY + HitHeight)
                return p.GridY;
        return -1;
    }

    public static bool TryPixelToGrid(GardenKind kind, int pixelX, int pixelY, out int gridX, out int gridY)
    {
        foreach (var p in GetPlacements(kind))
        {
            if (pixelX >= p.PixelX && pixelX <= p.PixelX + HitWidth && pixelY >= p.PixelY && pixelY <= p.PixelY + HitHeight)
            {
                gridX = p.GridX;
                gridY = p.GridY;
                return true;
            }
        }
        gridX = gridY = -1;
        return false;
    }

    /// <summary>Candidate order is the source loop order: x outer 0..7, y inner 0..3.</summary>
    public static List<ZenGridPoint> GetOpenMainCandidates(ZenGardenState? state, bool daveSpeaking)
    {
        var picks = new List<ZenGridPoint>(MainCapacity);
        for (var x = 0; x < MainColumns; x++)
        {
            for (var y = 0; y < MainRows; y++)
            {
                if (daveSpeaking && (x < 2 || y < 1))
                    continue;
                var occupied = false;
                if (state?.Plants != null)
                {
                    foreach (var plant in state.Plants)
                    {
                        if (plant != null && plant.Garden == GardenKind.Main && plant.X == x && plant.Y == y)
                        {
                            occupied = true;
                            break;
                        }
                    }
                }
                if (!occupied) picks.Add(new ZenGridPoint(x, y));
            }
        }
        return picks;
    }

    /// <summary>Uniform pick from the remaining main-garden spots; consumes exactly one Rand(candidateCount).</summary>
    public static bool TryFindOpenMainSpot(ZenGardenState? state, bool daveSpeaking, Mt19937 rng, out ZenGridPoint spot)
    {
        ArgumentNullException.ThrowIfNull(rng);
        var candidates = GetOpenMainCandidates(state, daveSpeaking);
        if (candidates.Count == 0)
        {
            spot = default;
            return false;
        }
        spot = candidates[rng.NextBelow(candidates.Count)];
        return true;
    }

    public static ZenGridPoint FindOpenMainSpot(ZenGardenState? state, bool daveSpeaking, Mt19937 rng)
    {
        if (!TryFindOpenMainSpot(state, daveSpeaking, rng, out var spot))
            throw new InvalidOperationException("No open main Zen Garden spot (all 32 occupied or blocked by Dave).");
        return spot;
    }

    /// <summary>First open candidate in canonical source order; used only by compatibility overflow promotion.</summary>
    public static bool TryFindFirstOpenMainSpot(ZenGardenState? state, out ZenGridPoint spot)
    {
        var candidates = GetOpenMainCandidates(state, daveSpeaking: false);
        if (candidates.Count == 0)
        {
            spot = default;
            return false;
        }
        spot = candidates[0];
        return true;
    }
}
