using System;
using System.Collections.Generic;

namespace PVZGodotZP.Core;

/// <summary>
/// Original SeedChooserScreen layout / animation math (local 1.0.0.1051, ctor 0x483380,
/// Draw 0x484690; cross-checked against PvZ-Portable SeedChooserScreen.cpp / CutScene.cpp).
/// Pure data so the Godot UI and the Core unit tests share one definition of the 8-column
/// seed grid, the seed bank slot positions, the 250 ms slide/flight timings and the
/// double-smoothstep EASE_IN_OUT curve. Nothing in here depends on a level id.
/// </summary>
public static class SeedChooserLayout
{
    // IMAGE_SEEDCHOOSER_BACKGROUND 465x513 is drawn at widget-local (0, 87).
    public const int PanelTop = 87;
    public const int PanelWidth = 465;
    public const int PanelHeight = 513;
    // SEED_CHOOSER_OFFSET_Y = 516: the whole chooser widget slides from 516 to 0.
    public const int SlideOffsetY = 516;
    // TimeSeedChoserSlideOn/Off: 4000..4250 / 4500..4750 (250 ms). Seed flights in
    // SeedChooserScreen::ClickedSeedInChooser/Bank use 25 updates; shifted bank seeds 15.
    public const int SlideTicks = 25;
    public const int FlightTicks = 25;
    public const int BankShiftTicks = 15;
    public const int GridColumns = 8;
    public const int GridStepX = 53;
    public const int GridOriginX = 22;
    public const int GridRows5StepY = 73;
    public const int GridRows5OriginY = 128;
    public const int GridRows6StepY = 70;
    public const int GridRows6OriginY = 123;
    public const int GridSlotCount5Rows = 40;
    public const int GridSlotCount6Rows = 48;
    public const int SeedTypeCount = 49;
    public const int ImitaterSeedIndex = 48;
    public const int SeedPacketWidth = 50;
    public const int SeedPacketHeight = 70;
    // DrawSeedPacket(g, x, y, seed, ..., 0, 55, true, false) leaves a grayness-55 ghost
    // in the original grid cell once a seed has left the chooser tray.
    public const int GhostGrayness = 55;
    public const int FullGrayness = 255;

    // Widget-local rects (ctor 0x483380). The chooser widget is offset by CurrentOffsetY.
    public static readonly ChooserRect StartButton = new(154, 545, 156, 42);
    public static readonly ChooserRect MenuButton = new(681, -10, 117, 46);
    public static readonly ChooserRect AlmanacButton = new(560, 572, 111, 26);
    public static readonly ChooserRect StoreButton = new(680, 572, 111, 26);
    // IMAGE_IMITATERSEED is 50x70 at (464, 515); IMAGE_SEEDCHOOSER_IMITATERADDON 66x93 at (459, 503).
    public static readonly ChooserRect ImitaterButton = new(464, 515, 50, 70);
    public static readonly ChooserRect ImitaterAddOnRect = new(459, 503, 66, 93);
    // ViewLawn / Random are source widgets kept for parity documentation only (not drawn).
    public static readonly ChooserRect ViewLawnButton = new(22, 561, 111, 26);

    /// <summary>Has7Rows(): finished adventure / bought a slot / any of Twin Sunflower..Gold Magnet.</summary>
    public static bool Has7Rows(IEnumerable<int>? availableSeedIndices)
    {
        if (availableSeedIndices == null) return false;
        foreach (var index in availableSeedIndices)
        {
            // The retail code asks HasSeedType() for seed types 41..45 (TWINSUNFLOWER..
            // GOLDMAGNET) and returns true for a finished adventure (all 49 seeds). The
            // union of those two conditions over our pool is: any grid seed type 40..47.
            if (index >= 40 && index <= 47)
                return true;
        }
        return false;
    }

    public static int GridSlotCount(bool has7Rows) => has7Rows ? GridSlotCount6Rows : GridSlotCount5Rows;

    /// <summary>GetSeedPositionInChooser for grid seed types (0..47).</summary>
    public static (int X, int Y) GridPosition(int seedIndex, bool has7Rows)
    {
        var row = seedIndex / GridColumns;
        var column = seedIndex % GridColumns;
        var x = column * GridStepX + GridOriginX;
        var y = has7Rows ? row * GridRows6StepY + GridRows6OriginY : row * GridRows5StepY + GridRows5OriginY;
        return (x, y);
    }

    /// <summary>GetSeedPositionInChooser for every seed type, including the hidden Imitater button.</summary>
    public static (int X, int Y) ChooserPosition(int seedIndex, bool has7Rows)
    {
        if (seedIndex == ImitaterSeedIndex)
            return (ImitaterButton.X, ImitaterButton.Y);
        return GridPosition(seedIndex, has7Rows);
    }

    /// <summary>GetSeedPositionInChooser's widget-local packet rect.</summary>
    public static ChooserRect ChooserRectFor(int seedIndex, bool has7Rows)
    {
        var (x, y) = ChooserPosition(seedIndex, has7Rows);
        return new ChooserRect(x, y, SeedPacketWidth, SeedPacketHeight);
    }

    /// <summary>Board::GetSeedPacketPositionX for a non-conveyor seed bank.</summary>
    public static int BankPacketX(int index, int count)
    {
        if (count <= 7) return index * 59 + 85;
        if (count == 8) return index * 54 + 81;
        if (count == 9) return index * 52 + 80;
        return index * 51 + 79;
    }

    /// <summary>Board::GetSeedBankExtraWidth (tiled copy of the bank's right side).</summary>
    public static int BankExtraWidth(int count) => count <= 6 ? 0 : count == 7 ? 60 : count == 8 ? 76 : count == 9 ? 112 : 153;

    /// <summary>Seed chooser bank packet position: bank moves to x=0 during chooser, y=8.</summary>
    public static (int X, int Y) BankPosition(int index, int count) => (BankPacketX(index, count), 8);

    public static ChooserRect BankRectFor(int index, int count)
    {
        var (x, y) = BankPosition(index, count);
        return new ChooserRect(x, y, SeedPacketWidth, SeedPacketHeight);
    }

    /// <summary>PvzpCurveS(PvzpCurveS(t)): CURVE_EASE_IN_OUT used by seed flight and chooser slide.</summary>
    public static float EaseInOut(float t)
    {
        t = Math.Clamp(t, 0f, 1f);
        var s = t * t * (3f - 2f * t);
        return s * s * (3f - 2f * s);
    }

    /// <summary>PvzpAnimateCurveFloat(start, end, age, from, to, CURVE_EASE_IN_OUT).</summary>
    public static float AnimateCurve(float start, float end, float age, float from, float to)
    {
        if (age <= start) return from;
        if (age >= end) return to;
        return from + (to - from) * EaseInOut((age - start) / (end - start));
    }

    /// <summary>FloatRoundToInt: C cast after +/-0.5, i.e. round half away from zero.</summary>
    public static int RoundToInt(float value) => (int)(value > 0f ? value + 0.5f : value - 0.5f);

    /// <summary>PvzpAnimateCurve integer variant used for mChosenSeed.mX/mY (rounded each tick).</summary>
    public static int AnimateCurveInt(int start, int end, int age, int from, int to) =>
        RoundToInt(AnimateCurve(start, end, age, from, to));
}

/// <summary>Integer pixel rect used by SeedChooserLayout (Godot independent).</summary>
public readonly record struct ChooserRect(int X, int Y, int Width, int Height)
{
    public int Right => X + Width;
    public int Bottom => Y + Height;
    public (float X, float Y) Center => (X + Width * 0.5f, Y + Height * 0.5f);
    public bool Contains(float x, float y) => x >= X && x < Right && y >= Y && y < Bottom;
    public bool Intersects(ChooserRect other) => X < other.Right && other.X < Right && Y < other.Bottom && other.Y < Bottom;
}
