using PVZGodotZP.Core;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>
/// r109 "Big Sun" difficulty option: all normal sun values double, with the single value-driven
/// Sun-shroom small-sun exception 15 -> 25 (not 30). No plant/actor/level id is involved.
/// </summary>
public class SunValueRulesR109Tests
{
    [Theory]
    [InlineData(25, 50)]
    [InlineData(50, 100)]
    [InlineData(100, 200)]
    [InlineData(123, 246)]
    public void EveryNonExceptionSunValue_Doubles(int normal, int expected)
    {
        Assert.Equal(expected, SunValueRules.ApplyBigSun(normal));
    }

    [Fact]
    public void SunShroomSmallSun_IsTheSingle15To25Exception_Not30()
    {
        Assert.Equal(15, SunValueRules.SmallSunValue);
        Assert.Equal(25, SunValueRules.ApplyBigSun(15));
        Assert.NotEqual(30, SunValueRules.ApplyBigSun(15));
        // Grown Sun-shroom's normal 25 is not the exception: it doubles to 50.
        Assert.Equal(50, SunValueRules.ApplyBigSun(25));
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(-1, -1)]
    [InlineData(-25, -25)]
    public void NonPositiveValues_StayUnchanged(int normal, int expected)
    {
        Assert.Equal(expected, SunValueRules.ApplyBigSun(normal));
    }

    [Fact]
    public void HugeValue_SaturatesInsteadOfWrappingNegative()
    {
        Assert.Equal(int.MaxValue, SunValueRules.ApplyBigSun(int.MaxValue));
        Assert.True(SunValueRules.ApplyBigSun(int.MaxValue / 2 + 1) >= 0);
    }
}
