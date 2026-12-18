using PVZGodotZP.Actors;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>r113: the wave entrance fade is a fixed 30 x 100 Hz tick schedule, independent of render FPS / seconds.</summary>
public class WaveSpawnFadeRulesR113Tests
{
    [Fact]
    public void Schedule_IsThirtyFixedHundredHzTicks_EquivalentToPointThreeSecondsAtNormalSpeed()
    {
        Assert.Equal(30, WaveSpawnFadeRules.DurationTicks);
        Assert.Equal(100, WaveSpawnFadeRules.TickRateHz);
        Assert.Equal(0.3, WaveSpawnFadeRules.NormalDurationSeconds, 12);
        Assert.Equal(WaveSpawnFadeRules.DurationTicks / (double)WaveSpawnFadeRules.TickRateHz,
            WaveSpawnFadeRules.NormalDurationSeconds, 12);
    }

    [Fact]
    public void AlphaAt_StartsAtZero_IsLinearThroughThirtyTicks_AndHoldsAtOne()
    {
        Assert.Equal(0f, WaveSpawnFadeRules.AlphaAt(0));
        Assert.Equal(0f, WaveSpawnFadeRules.AlphaAt(-1));
        Assert.Equal(0f, WaveSpawnFadeRules.AlphaAt(int.MinValue));
        Assert.Equal(1f / 30f, WaveSpawnFadeRules.AlphaAt(1), 6);
        Assert.Equal(5f / 30f, WaveSpawnFadeRules.AlphaAt(5), 6);
        Assert.Equal(0.5f, WaveSpawnFadeRules.AlphaAt(15), 6);
        Assert.Equal(29f / 30f, WaveSpawnFadeRules.AlphaAt(29), 6);
        Assert.Equal(1f, WaveSpawnFadeRules.AlphaAt(30));
        Assert.Equal(1f, WaveSpawnFadeRules.AlphaAt(31));
        Assert.Equal(1f, WaveSpawnFadeRules.AlphaAt(int.MaxValue));
    }

    [Fact]
    public void AlphaAt_IsMonotonic_StrictlyIncreasingInsideTheFade_AndNeverOutsideZeroOne()
    {
        var previous = WaveSpawnFadeRules.AlphaAt(-3);
        for (var tick = -2; tick <= 40; tick++)
        {
            var alpha = WaveSpawnFadeRules.AlphaAt(tick);
            Assert.True(float.IsFinite(alpha));
            Assert.InRange(alpha, 0f, 1f);
            Assert.True(alpha >= previous, $"alpha fell at tick {tick}: {alpha} < {previous}");
            if (tick is >= 1 and <= 30) Assert.True(alpha > previous, $"alpha must rise at tick {tick}");
            previous = alpha;
        }
        Assert.Equal(1f, previous);
    }

    [Fact]
    public void IsActiveAt_IsTrueForElapsedZeroThroughTwentyNine_AndFalseAfterTheEndpoint()
    {
        Assert.False(WaveSpawnFadeRules.IsActiveAt(-100));
        Assert.False(WaveSpawnFadeRules.IsActiveAt(-1));
        for (var tick = 0; tick < WaveSpawnFadeRules.DurationTicks; tick++)
            Assert.True(WaveSpawnFadeRules.IsActiveAt(tick), $"tick {tick} should still be fading");
        Assert.False(WaveSpawnFadeRules.IsActiveAt(30));
        Assert.False(WaveSpawnFadeRules.IsActiveAt(31));
        Assert.False(WaveSpawnFadeRules.IsActiveAt(int.MaxValue));
    }

    [Fact]
    public void SlowMotion_DoesNotChangeTheSchedule_PerTickAlphaIsTheSameFraction()
    {
        // r113: Engine.TimeScale only changes how many wall-clock seconds elapse per tick.
        // For any frame pacing / time scale the rule itself is the same fixed-tick ramp.
        for (var elapsed = 0; elapsed <= WaveSpawnFadeRules.DurationTicks; elapsed++)
        {
            var expected = elapsed == 0 ? 0f : elapsed / (float)WaveSpawnFadeRules.DurationTicks;
            Assert.Equal(expected, WaveSpawnFadeRules.AlphaAt(elapsed), 6);
        }
    }
}
