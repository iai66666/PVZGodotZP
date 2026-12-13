using PVZGodotZP.Core;
using Xunit;

namespace PVZGodotZP.Core.Tests;

public class SimClockTests
{
    [Fact]
    public void FiveHundredthsOfASecond_IsFiveTicks()
    {
        var clock = new SimClock();
        var observed = new List<int>();
        var steps = clock.Advance(0.05, observed.Add);

        Assert.Equal(5, steps);
        Assert.Equal(new[] { 1, 2, 3, 4, 5 }, observed);
        Assert.Equal(5, clock.Tick);
        Assert.InRange(clock.Alpha, 0.0, 0.001);
    }

    [Fact]
    public void OneSecond_IsOneHundredTicks()
    {
        var clock = new SimClock();
        var count = 0;
        var steps = clock.Advance(1.0, _ => count++);

        Assert.Equal(100, steps);
        Assert.Equal(100, count);
        Assert.Equal(100, clock.Tick);
    }

    [Fact]
    public void SubTickTime_CarriesOverToNextAdvance()
    {
        var clock = new SimClock();

        Assert.Equal(0, clock.Advance(0.009, _ => { }));
        Assert.Equal(1, clock.Advance(0.001, _ => { }));
        Assert.Equal(1, clock.Tick);
    }

    [Fact]
    public void Alpha_IsFractionOfNextTick()
    {
        var clock = new SimClock();
        clock.Advance(0.015, _ => { });

        Assert.Equal(1, clock.Tick);
        Assert.InRange(clock.Alpha, 0.49, 0.51);
    }

    [Fact]
    public void NonPositiveDelta_DoesNothing()
    {
        var clock = new SimClock();

        Assert.Equal(0, clock.Advance(0, _ => { }));
        Assert.Equal(0, clock.Advance(-1, _ => { }));
        Assert.Equal(0, clock.Tick);
    }

    [Fact]
    public void Reset_ClearsTickAndAccumulator()
    {
        var clock = new SimClock();
        clock.Advance(0.025, _ => { });

        clock.Reset();

        Assert.Equal(0, clock.Tick);
        Assert.Equal(0.0, clock.Alpha);
    }
}
