using System;

namespace PVZGodotZP.Core;

/// <summary>
/// Original Challenge::UpdateConveyorBelt 1631-1634 (PvZ-Portable) weight curve for a seed
/// whose pool weight shrinks as the total count (belt + live planted same seed) grows:
///   weight = PvzpAnimateCurve(0, 18, totalCount, weight, 1, CURVE_LINEAR)
/// PvzpAnimateCurve clamps t to 0..1, linearly interpolates start..end, then rounds with
/// FloatRoundToInt (half away from zero, i.e. +0.5 truncation for positive values).
/// The first LittleTrouble pool entry (LILY_PAD) is the original source of these numbers;
/// the runtime reads them from LevelConveyorPoolEntryDefinition.CountWeightRamp (data).
/// </summary>
public static class ConveyorWeightRules
{
    /// <summary>Original LilyPad ramp: weight 25 → 1 over total count 0..18 (inclusive endpoints).</summary>
    public const int LilyPadMinCount = 0;
    public const int LilyPadMaxCount = 18;
    public const int LilyPadEndWeight = 1;

    /// <summary>PvzpAnimateCurve(min,max,total,startWeight,endWeight,CURVE_LINEAR) with clamped t.
    /// Returns startWeight for total &lt;= min and endWeight for total &gt;= max.</summary>
    public static int Ramp(int startWeight, int minCount, int maxCount, int endWeight, int totalCount)
    {
        if (maxCount <= minCount)
            return endWeight;
        var t = (totalCount - minCount) / (float)(maxCount - minCount);
        if (t <= 0f) return startWeight;
        if (t >= 1f) return endWeight;
        var value = (endWeight - startWeight) * t + startWeight;
        // FloatRoundToInt in PvzpCommon.h: x > 0 ? (int)(x + 0.5f) : (int)(x - 0.5f).
        return value > 0f ? (int)(value + 0.5f) : (int)(value - 0.5f);
    }

    /// <summary>Original LilyPad curve with the data-specified start weight.</summary>
    public static int LilyPadWeight(int startWeight, int totalCount) =>
        Ramp(startWeight, LilyPadMinCount, LilyPadMaxCount, LilyPadEndWeight, totalCount);
}
