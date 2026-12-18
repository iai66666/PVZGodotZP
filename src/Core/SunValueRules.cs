namespace PVZGodotZP.Core;

/// <summary>
/// r109/r110 "Big Sun" difficulty option (gameplay setting, default OFF).
/// Only PRODUCED sun is doubled: sky/natural sun, plant-produced sun, Sun-shroom and whack
/// sun bursts. Starting sun and seed costs are deliberately NOT changed. The single
/// documented production exception is the small sun produced by Sun-shroom: its normal
/// value 15 becomes 25 instead of 30. The rule is intentionally value-driven (no plant,
/// actor or level id participates).
/// </summary>
public static class SunValueRules
{
    public const int SmallSunValue = 15;
    public const int BigSunSmallSunValue = 25;

    /// <summary>Normal sun value -> value used while "Big Sun" is enabled.</summary>
    public static int ApplyBigSun(int normalValue)
    {
        if (normalValue <= 0)
            return normalValue;
        if (normalValue == SmallSunValue)
            return BigSunSmallSunValue;
        return normalValue > int.MaxValue / 2 ? int.MaxValue : normalValue * 2;
    }
}
