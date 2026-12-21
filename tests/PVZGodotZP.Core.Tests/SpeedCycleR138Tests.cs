using PVZGodotZP.Core;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>r138: pure three-state battle speed cycle (100 → 30 → 200 → 100 TPS) + pause suspend/resume.</summary>
public class SpeedCycleR138Tests
{
    private const float Eps = 1e-6f;

    [Fact]
    public void Constants_MatchTheRequestedThreeStages()
    {
        Assert.Equal(1.0f, SpeedCycle.NormalTimeScale, Eps);
        Assert.Equal(0.3f, SpeedCycle.SlowTimeScale, Eps);
        Assert.Equal(2.0f, SpeedCycle.FastTimeScale, Eps);
        Assert.Equal(100, SpeedCycle.NormalTargetTps);
        Assert.Equal(30, SpeedCycle.SlowTargetTps);
        Assert.Equal(200, SpeedCycle.FastTargetTps);
    }

    [Fact]
    public void StartsNormal_WithTimeScaleOne()
    {
        var cycle = new SpeedCycle();
        Assert.Equal(SpeedStage.Normal, cycle.Stage);
        Assert.True(cycle.IsNormal);
        Assert.False(cycle.IsSlow);
        Assert.False(cycle.IsFast);
        Assert.False(cycle.Suspended);
        Assert.False(cycle.TimeScaleApplied);
        Assert.Equal(1.0f, cycle.TargetTimeScale, Eps);
        Assert.Equal(1.0f, cycle.AppliedTimeScale, Eps);
        Assert.Equal(100, cycle.TargetTps);
    }

    [Fact]
    public void Press_CyclesNormalSlowFastNormal_ThenRepeats()
    {
        var cycle = new SpeedCycle();

        Assert.True(cycle.Press());
        Assert.Equal(SpeedStage.Slow, cycle.Stage);
        Assert.True(cycle.IsSlow);
        Assert.False(cycle.IsNormal || cycle.IsFast);
        Assert.True(cycle.TimeScaleApplied);
        Assert.Equal(0.3f, cycle.TargetTimeScale, Eps);
        Assert.Equal(0.3f, cycle.AppliedTimeScale, Eps);
        Assert.Equal(30, cycle.TargetTps);

        Assert.True(cycle.Press());
        Assert.Equal(SpeedStage.Fast, cycle.Stage);
        Assert.True(cycle.IsFast);
        Assert.False(cycle.IsSlow || cycle.IsNormal);
        Assert.True(cycle.TimeScaleApplied);
        Assert.Equal(2.0f, cycle.TargetTimeScale, Eps);
        Assert.Equal(2.0f, cycle.AppliedTimeScale, Eps);
        Assert.Equal(200, cycle.TargetTps);

        Assert.True(cycle.Press());
        Assert.Equal(SpeedStage.Normal, cycle.Stage);
        Assert.True(cycle.IsNormal);
        Assert.False(cycle.IsSlow || cycle.IsFast);
        Assert.False(cycle.TimeScaleApplied);
        Assert.Equal(1.0f, cycle.TargetTimeScale, Eps);
        Assert.Equal(1.0f, cycle.AppliedTimeScale, Eps);
        Assert.Equal(100, cycle.TargetTps);

        // The next press starts the same cycle again: no 4x / residual state after a full lap.
        Assert.True(cycle.Press());
        Assert.Equal(SpeedStage.Slow, cycle.Stage);
        Assert.Equal(0.3f, cycle.AppliedTimeScale, Eps);
    }

    [Fact]
    public void ThreePresses_AreExactlyOneLap_ForManyLaps()
    {
        var cycle = new SpeedCycle();
        var expected = new[] { SpeedStage.Slow, SpeedStage.Fast, SpeedStage.Normal };
        for (var spread = 0; spread < 10; spread++)
        {
            for (var i = 0; i < 3; i++)
            {
                Assert.True(cycle.Press());
                Assert.Equal(expected[i], cycle.Stage);
            }
            Assert.Equal(1.0f, cycle.AppliedTimeScale, Eps);
            Assert.False(cycle.TimeScaleApplied);
        }
    }

    [Fact]
    public void Suspend_KeepsSlowStage_AppliesNormalTime_AndResumeRestoresPointThree()
    {
        var cycle = new SpeedCycle();
        cycle.Press(); // Slow
        Assert.Equal(SpeedStage.Slow, cycle.Stage);

        Assert.True(cycle.Suspend());
        Assert.True(cycle.Suspended);
        Assert.Equal(SpeedStage.Slow, cycle.Stage); // stage remembered while paused
        Assert.Equal(0.3f, cycle.TargetTimeScale, Eps);
        Assert.Equal(1.0f, cycle.AppliedTimeScale, Eps); // pause menus run at normal time
        Assert.False(cycle.TimeScaleApplied);
        Assert.Equal(30, cycle.TargetTps);

        // A key event while suspended cannot advance the cycle (the paused scene also blocks it).
        Assert.False(cycle.Press());
        Assert.Equal(SpeedStage.Slow, cycle.Stage);
        Assert.Equal(1.0f, cycle.AppliedTimeScale, Eps);
        // Suspending twice is a no-op.
        Assert.False(cycle.Suspend());
        Assert.Equal(SpeedStage.Slow, cycle.Stage);

        Assert.True(cycle.Resume());
        Assert.False(cycle.Suspended);
        Assert.Equal(SpeedStage.Slow, cycle.Stage);
        Assert.Equal(0.3f, cycle.AppliedTimeScale, Eps);
        Assert.True(cycle.TimeScaleApplied);
        Assert.False(cycle.Resume());
    }

    [Fact]
    public void Suspend_KeepsFastStage_AppliesNormalTime_AndResumeRestoresTwo()
    {
        var cycle = new SpeedCycle();
        cycle.Press(); // Slow
        cycle.Press(); // Fast
        Assert.Equal(SpeedStage.Fast, cycle.Stage);

        Assert.True(cycle.Suspend());
        Assert.True(cycle.Suspended);
        Assert.Equal(SpeedStage.Fast, cycle.Stage);
        Assert.Equal(2.0f, cycle.TargetTimeScale, Eps);
        Assert.Equal(1.0f, cycle.AppliedTimeScale, Eps);
        Assert.False(cycle.TimeScaleApplied);
        Assert.False(cycle.Press());
        Assert.Equal(SpeedStage.Fast, cycle.Stage);

        Assert.True(cycle.Resume());
        Assert.Equal(SpeedStage.Fast, cycle.Stage);
        Assert.Equal(2.0f, cycle.AppliedTimeScale, Eps);
        Assert.True(cycle.TimeScaleApplied);

        // Resumed cycle continues from the remembered Fast stage: next press goes back to 1.0.
        Assert.True(cycle.Press());
        Assert.Equal(SpeedStage.Normal, cycle.Stage);
        Assert.Equal(1.0f, cycle.AppliedTimeScale, Eps);
    }

    [Fact]
    public void Suspend_IsANoOpInNormal_AndResetClearsStageAndSuspension()
    {
        var cycle = new SpeedCycle();
        Assert.False(cycle.Suspend());
        Assert.False(cycle.Suspended);
        Assert.Equal(SpeedStage.Normal, cycle.Stage);
        Assert.False(cycle.Resume());

        cycle.Press(); // Slow
        cycle.Press(); // Fast
        Assert.True(cycle.Suspend());
        Assert.True(cycle.Reset()); // leaving Battle / restart / exit while paused+suspended
        Assert.Equal(SpeedStage.Normal, cycle.Stage);
        Assert.False(cycle.Suspended);
        Assert.Equal(1.0f, cycle.AppliedTimeScale, Eps);
        Assert.False(cycle.TimeScaleApplied);
        Assert.False(cycle.Reset()); // already clean
        Assert.Equal(SpeedStage.Normal, cycle.Stage);
        Assert.True(cycle.Press()); // next press after reset starts at 30 again
        Assert.Equal(SpeedStage.Slow, cycle.Stage);
    }

    [Fact]
    public void Reset_ClearsEveryStage_BackToNormal()
    {
        foreach (var presses in new[] { 0, 1, 2 })
        {
            var cycle = new SpeedCycle();
            for (var i = 0; i < presses; i++) cycle.Press();
            Assert.Equal(presses != 0, cycle.Reset());
            Assert.Equal(SpeedStage.Normal, cycle.Stage);
            Assert.False(cycle.Suspended);
            Assert.Equal(1.0f, cycle.AppliedTimeScale, Eps);
            Assert.False(cycle.TimeScaleApplied);
        }
    }

    [Fact]
    public void SuspendedStage_SurvivesRepeatedPauseResume_WithoutChangingCycleOrder()
    {
        var cycle = new SpeedCycle();
        cycle.Press(); // Slow
        for (var i = 0; i < 3; i++)
        {
            Assert.True(cycle.Suspend());
            Assert.Equal(1.0f, cycle.AppliedTimeScale, Eps);
            Assert.Equal(SpeedStage.Slow, cycle.Stage);
            Assert.True(cycle.Resume());
            Assert.Equal(0.3f, cycle.AppliedTimeScale, Eps);
        }
        Assert.True(cycle.Press()); // -> Fast
        Assert.True(cycle.Suspend());
        Assert.Equal(1.0f, cycle.AppliedTimeScale, Eps);
        Assert.True(cycle.Resume());
        Assert.Equal(2.0f, cycle.AppliedTimeScale, Eps);
        Assert.True(cycle.Press()); // -> Normal
        Assert.False(cycle.Suspend()); // nothing to suspend in Normal
        Assert.Equal(1.0f, cycle.AppliedTimeScale, Eps);
    }

    [Fact]
    public void SimClock_WithTheStageScaledDeltas_ProducesHundredThirtyTwoHundredTicksPerSecond()
    {
        // The real LevelRuntime.Advance feeds SimClock with the scaled Godot _Process delta
        // (Engine.TimeScale multiplies it). 60 rendered frames == one second at 60 FPS:
        // Normal 1.0 -> 100 ticks, Slow 0.3 -> 30 ticks, Fast 2.0 -> 200 ticks.
        static int TicksForOneSecond(float timeScale)
        {
            var clock = new SimClock();
            var executed = 0;
            for (var frame = 0; frame < 60; frame++)
                executed += clock.Advance(timeScale / 60.0, _ => { });
            return executed;
        }

        Assert.Equal(100, TicksForOneSecond(SpeedCycle.NormalTimeScale));
        Assert.Equal(30, TicksForOneSecond(SpeedCycle.SlowTimeScale));
        Assert.Equal(200, TicksForOneSecond(SpeedCycle.FastTimeScale));

        var cycle = new SpeedCycle();
        Assert.Equal(100, TicksForOneSecond(cycle.AppliedTimeScale));
        cycle.Press();
        Assert.Equal(30, TicksForOneSecond(cycle.AppliedTimeScale));
        cycle.Press();
        Assert.Equal(200, TicksForOneSecond(cycle.AppliedTimeScale));
        cycle.Press();
        Assert.Equal(100, TicksForOneSecond(cycle.AppliedTimeScale));
    }

    [Fact]
    public void SimClock_PausedSuspensionUsesScaleOne_ThenResumesTheRememberedStage()
    {
        static int TicksForOneSecond(float timeScale)
        {
            var clock = new SimClock();
            var executed = 0;
            for (var frame = 0; frame < 60; frame++)
                executed += clock.Advance(timeScale / 60.0, _ => { });
            return executed;
        }

        var cycle = new SpeedCycle();
        cycle.Press();
        cycle.Press(); // Fast
        cycle.Suspend();
        Assert.Equal(100, TicksForOneSecond(cycle.AppliedTimeScale));
        cycle.Resume();
        Assert.Equal(200, TicksForOneSecond(cycle.AppliedTimeScale));
        cycle.Press();
        Assert.Equal(100, TicksForOneSecond(cycle.AppliedTimeScale));
    }
}
