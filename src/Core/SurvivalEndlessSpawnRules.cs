using System;

namespace PVZGodotZP.Core;

/// <summary>
/// R163: pure copies of the Survival-Endless-only branches of original Board::PickZombieType
/// (PvZ-Portable Board.cpp 2448-2510) and Board::RowCanHaveZombieType (2557-2563).
///
/// NOT WIRED: this port ships Adventure + adventure minigames only. The main-menu Survival
/// button is a locked placeholder and there is no Survival runtime/mode selector. These
/// helpers keep the source rule testable and ready for a future mode: unlike Adventure,
/// Survival Endless is allowed to spawn Gargantuar in the top row (row 0), moves a type's
/// first allowed wave earlier as flags are completed, and has per-wave Gargantuar / per-flag
/// Red-eyed Gargantuar caps. Adventure callers must keep isSurvival* == false.
/// </summary>
public static class SurvivalEndlessSpawnRules
{
    /// <summary>Board::RowCanHaveZombieType 2557-2563: the row-0 Gargantuar/Redeye refusal only
    /// exists when !mApp->IsSurvivalMode(). Adventure = false, Survival = true.</summary>
    public static bool AllowsGargantuarOnTopRow(bool isSurvivalMode) => isSurvivalMode;

    /// <summary>PickZombieType 2448-2455: Survival Endless moves a type's FirstAllowedWave
    /// earlier as flags are completed:
    ///   aAllowedWave = FirstAllowedWave - PvzpAnimateCurve(18, 50, flags, 0, 15, LINEAR);
    ///   aFirstAllowedWave = max(aAllowedWave, 1).
    /// Non-endless (including Adventure) returns the base value unchanged.</summary>
    public static int FirstAllowedWave(int baseFirstAllowedWave, bool isSurvivalEndless, int flagsCompleted)
    {
        if (!isSurvivalEndless)
            return baseFirstAllowedWave;
        return Math.Max(baseFirstAllowedWave - Curve(18, 50, flagsCompleted, 0, 15), 1);
    }

    /// <summary>PickZombieType 2466-2474: Survival per-wave Gargantuar and Zomboni cap =
    /// PvzpAnimateCurve(10, 50, flagsCompleted, 2, 50, LINEAR).</summary>
    public static int GargantuarOrZomboniPerWaveCap(int flagsCompleted) => Curve(10, 50, flagsCompleted, 2, 50);

    /// <summary>PickZombieType 2475-2483: Red-eyed Gargantuar cap on flag waves =
    /// PvzpAnimateCurve(14, 100, flagsCompleted, 1, 50, LINEAR).</summary>
    public static int RedeyeFlagWaveCap(int flagsCompleted) => Curve(14, 100, flagsCompleted, 1, 50);

    /// <summary>PickZombieType 2484-2492: Red-eyed Gargantuar total cap across non-flag waves =
    /// PvzpAnimateCurve(10, 110, flagsCompleted, 1, 50, LINEAR); non-flag pick weight 1000.</summary>
    public static int RedeyeNonFlagTotalCap(int flagsCompleted) => Curve(10, 110, flagsCompleted, 1, 50);

    /// <summary>PickZombieType 2491: red-eyed Gargantuar weight on non-flag Survival waves.</summary>
    public const int RedeyeNonFlagPickWeight = 1000;

    /// <summary>PvzpAnimateCurve(tStart,tEnd,age,start,end,CURVE_LINEAR) integer wrapper:
    /// float t=(age-start)/(float)(end-start), clamped 0..1, linear lerp, FloatRoundToInt
    /// (round half away from zero). Mirrors ConveyorWeightRules.Ramp's proven formula.</summary>
    public static int Curve(int timeStart, int timeEnd, int age, int start, int end)
    {
        var t = (age - timeStart) / (float)(timeEnd - timeStart);
        if (t <= 0f) return start;
        if (t >= 1f) return end;
        var value = start + (end - start) * t;
        return value >= 0f ? (int)(value + 0.5f) : (int)(value - 0.5f);
    }
}
