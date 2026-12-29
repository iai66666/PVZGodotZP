using System;

namespace PVZGodotZP.Core;

/// <summary>
/// Original Plant.cpp 2695-2717: Beghouled hint flash alpha =
/// PvzpAnimateCurve(50, 0, mBeghouledFlashCountdown % 50, 1, 128, PvzpCurves::CURVE_BOUNCE).
/// PvzpCommon: warped time t = (age - 50) / (0 - 50) = (50 - age) / 50 clamped 0..1;
/// CURVE_BOUNCE = 1 - |2t - 1|; t >= 1 (age 0) returns positionStart (1).
/// FloatRoundToInt is the project's floor(x + 0.5) positive rounding.
/// </summary>
public static class BeghouledFlashRules
{
    public const int HintCountdownTicks = 300;
    public const int PeriodTicks = 50;
    public const int AlphaStart = 1;
    public const int AlphaEnd = 128;

    public static int Alpha(int countdown)
    {
        if (countdown <= 0) return 0;
        var age = countdown % PeriodTicks;
        var t = (PeriodTicks - age) / (float)PeriodTicks;
        if (t <= 0f) return AlphaStart;
        if (t >= 1f) return AlphaStart; // CURVE_BOUNCE end clamp -> positionStart
        var bounce = 1f - MathF.Abs(2f * t - 1f);
        var value = AlphaStart + (AlphaEnd - AlphaStart) * bounce;
        return (int)MathF.Floor(value + 0.5f);
    }
}
