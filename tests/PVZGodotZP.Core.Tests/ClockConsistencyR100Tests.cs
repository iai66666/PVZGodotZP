using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>
/// r100 / C: ActorFrameClock is now a thin test/dev adapter over the single Core SimClock.
/// These tests pin step counts, tick numbering and alpha remainder to SimClock for render-rate
/// delta streams and document the adapter's retained input validation and bounded catch-up.
/// </summary>
public class ClockConsistencyR100Tests
{
    [Theory]
    [InlineData(30)]
    [InlineData(60)]
    [InlineData(75)]
    [InlineData(120)]
    [InlineData(144)]
    [InlineData(240)]
    public void ActorFrameClock_MatchesSimClock_ForEveryAdvanceAtRenderRate(int fps)
    {
        var canonical = new SimClock();
        var adapter = new ActorFrameClock();
        var callbacks = 0;
        for (var frame = 0; frame < fps * 10; frame++)
        {
            var delta = 1d / fps;
            var expectedSteps = canonical.Advance(delta, _ => callbacks++);
            var actualSteps = adapter.Advance(delta);
            Assert.Equal(expectedSteps, actualSteps);
            Assert.Equal(canonical.Tick, adapter.Tick);
            Assert.InRange(Math.Abs(canonical.Alpha - adapter.Alpha), 0d, 1e-6);
        }
        Assert.Equal(1000, adapter.Tick);
        Assert.Equal(1000, callbacks);
        Assert.InRange(adapter.Alpha, 0f, 1f);
    }

    [Fact]
    public void ActorFrameClock_MatchesSimClock_ForMixedZeroTinyAndOvershootDeltas()
    {
        var deltas = new[]
        {
            0d, 1e-9, 0.0005, 0.0049, 0.005, 0.009, 0.009999, 0.01, 0.010001,
            0.015, 1d / 60d, 0.03333333333333333, 0.07, 0.1, 0.0000000005, 0d,
        };
        var canonical = new SimClock();
        var adapter = new ActorFrameClock();
        foreach (var delta in deltas)
        {
            var expected = canonical.Advance(delta, _ => { });
            var actual = adapter.Advance(delta);
            Assert.Equal(expected, actual);
            Assert.Equal(canonical.Tick, adapter.Tick);
            Assert.InRange(Math.Abs(canonical.Alpha - adapter.Alpha), 0d, 1e-6);
        }
        Assert.True(adapter.Tick > 0);
    }

    [Fact]
    public void ActorFrameClock_KeepsItsHistoricalInvalidDeltaContract()
    {
        var adapter = new ActorFrameClock();
        Assert.Throws<ArgumentOutOfRangeException>(() => adapter.Advance(double.NaN));
        Assert.Throws<ArgumentOutOfRangeException>(() => adapter.Advance(-0.001));
        Assert.Equal(0, adapter.Tick);

        // SimClock itself is the permissive production accumulator: non-positive/NaN is a no-op.
        var canonical = new SimClock();
        Assert.Equal(0, canonical.Advance(double.NaN, _ => { }));
        Assert.Equal(0, canonical.Advance(-0.001, _ => { }));
        Assert.Equal(0, canonical.Tick);
    }

    [Fact]
    public void ActorFrameClock_IsBoundedBySimClockMaxStepsPerAdvance()
    {
        var canonical = new SimClock();
        var adapter = new ActorFrameClock();
        var expected = canonical.Advance(10d, _ => { });
        var actual = adapter.Advance(10d);
        Assert.Equal(SimConstants.MaxStepsPerAdvance, expected);
        Assert.Equal(expected, actual);
        Assert.Equal(100, adapter.Tick);
        Assert.InRange(adapter.Alpha, 0f, 1f);
    }

    [Fact]
    public void StepTicks_AddsTickNumberWithoutAccumulatorTime_AndResetClearsBoth()
    {
        var adapter = new ActorFrameClock();
        adapter.StepTicks(5);
        Assert.Equal(5, adapter.Tick);
        Assert.Equal(0f, adapter.Alpha);
        Assert.Equal(2, adapter.Advance(0.02));
        Assert.Equal(7, adapter.Tick);
        Assert.Throws<ArgumentOutOfRangeException>(() => adapter.StepTicks(-1));

        adapter.Reset();
        Assert.Equal(0, adapter.Tick);
        Assert.Equal(0f, adapter.Alpha);
        var sim = new SimClock();
        sim.StepTicks(3);
        Assert.Equal(3, sim.Tick);
        sim.Reset();
        Assert.Equal(0, sim.Tick);
    }

    [Fact]
    public void ProductionLevelRuntime_UsesSimClock_NotActorFrameClock()
    {
        // Source-level contract: neither LevelRuntime nor LevelScene references the adapter;
        // LevelRuntime's sole accumulator stays Core.SimClock. Keep this text check narrow so
        // it fails only if the production path starts using the test/dev adapter.
        var root = FindRepoRoot();
        var levelDir = Path.Combine(root, "src", "Level");
        var offenders = Directory.EnumerateFiles(levelDir, "*.cs")
            .Where(path => File.ReadAllText(path).Contains("ActorFrameClock", StringComparison.Ordinal))
            .Select(path => Path.GetFileName(path)).ToArray();
        Assert.Empty(offenders);
        var runtime = File.ReadAllText(Path.Combine(levelDir, "LevelRuntime.cs"));
        Assert.Contains("private readonly SimClock _clock = new();", runtime);
    }

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "src", "Core", "PVZGodotZP.Core.csproj")))
                return dir.FullName;
            dir = dir.Parent;
        }
        throw new DirectoryNotFoundException("repo root not found above " + AppContext.BaseDirectory);
    }
}
