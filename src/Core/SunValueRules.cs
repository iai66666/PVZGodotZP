namespace PVZGodotZP.Core;

/// <summary>
/// r109 "Big Sun" difficulty option (gameplay setting, default OFF).
/// Every normal sun value is doubled. The single documented exception is the small sun
/// produced by Sun-shroom: its normal value 15 becomes 25 instead of 30. The rule is
/// intentionally value-driven (no plant, actor or level id participates), so any future
/// producer that emits a 15-value small sun receives the same exception and any other
/// value follows the generic x2 rule.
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
