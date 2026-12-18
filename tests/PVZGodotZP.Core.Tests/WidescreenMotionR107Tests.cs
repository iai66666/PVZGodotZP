using PVZGodotZP.Core;
using PVZGodotZP.Data;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>
/// r107: 16:9 camera/board motion remaps. Pins the cover geometry, the keyframe-time
/// preserving camera remap (no dead holds / velocity jumps from the old value clamp),
/// the linear Intro10 board-pan remap, the legacy house-camera range remap and the
/// ZombiesWon shift scaling. 4:3 must stay byte-identical to the original tracks.
/// </summary>
public class WidescreenMotionR107Tests
{
    private static List<LevelCameraKeyframeDefinition> StandardTrack() => new()
    {
        new() { Tick = 0, X = -220f },
        new() { Tick = 1500, X = -220f },
        new() { Tick = 3500, X = 380f },
        new() { Tick = 4500, X = 380f },
        new() { Tick = 6000, X = 0f },
    };

    [Fact]
    public void CoverRanges_Match800AndWideGeometry()
    {
        var (lowOrigin, highOrigin) = WidescreenMotion.CoverOriginRange(1400f, 0f);
        Assert.Equal(-600f, lowOrigin, 3);
        Assert.Equal(0f, highOrigin, 3);
        var (min43, max43) = WidescreenMotion.CoverCameraRange(-220f, 1400f, 0f);
        Assert.Equal(-220f, min43, 3);
        Assert.Equal(380f, max43, 3);

        var (wideLowOrigin, wideHighOrigin) = WidescreenMotion.CoverOriginRange(1400f, 133f);
        Assert.Equal(-467f, wideLowOrigin, 3);
        Assert.Equal(-133f, wideHighOrigin, 3);
        var (min, max) = WidescreenMotion.CoverCameraRange(-220f, 1400f, 133f);
        Assert.Equal(-87f, min, 3);
        Assert.Equal(247f, max, 3);
    }

    [Fact]
    public void FourThree_EvaluateCameraTrackEqualsOriginalCameraTrack()
    {
        var keys = StandardTrack();
        var raw = new LevelSceneMath.CameraTrack(keys, "easeInOut");
        var (min, max) = WidescreenMotion.CoverCameraRange(-220f, 1400f, 0f);
        for (var tick = 0; tick <= 6500; tick += 25)
            Assert.Equal(raw.Evaluate(tick), WidescreenMotion.EvaluateCameraTrack(keys, "easeInOut", tick, min, max), 3);
        // Out-of-range guard: at 4:3 the authored track is wholly inside (battle 0, preview 380).
        Assert.Equal(380f, WidescreenMotion.EvaluateCameraTrack(keys, "easeInOut", 4250, min, max), 3);
        Assert.Equal(0f, WidescreenMotion.EvaluateCameraTrack(keys, "easeInOut", 6000, min, max), 3);
    }

    [Fact]
    public void Wide_RemapsKeyframeValues_NotEvaluatedClamp_AndStaysCovered()
    {
        var keys = StandardTrack();
        var (min, max) = WidescreenMotion.CoverCameraRange(-220f, 1400f, 133f);
        Assert.Equal(-87f, WidescreenMotion.EvaluateCameraTrack(keys, "easeInOut", 0, min, max), 3);
        Assert.Equal(-87f, WidescreenMotion.EvaluateCameraTrack(keys, "easeInOut", 1500, min, max), 3);
        Assert.Equal(247f, WidescreenMotion.EvaluateCameraTrack(keys, "easeInOut", 3500, min, max), 3);
        Assert.Equal(247f, WidescreenMotion.EvaluateCameraTrack(keys, "easeInOut", 4250, min, max), 3);
        Assert.Equal(247f, WidescreenMotion.EvaluateCameraTrack(keys, "easeInOut", 4500, min, max), 3);
        Assert.Equal(0f, WidescreenMotion.EvaluateCameraTrack(keys, "easeInOut", 6000, min, max), 3);
        Assert.Equal(0f, WidescreenMotion.EvaluateCameraTrack(keys, "easeInOut", 9000, min, max), 3);

        // Midpoint of the 1500..3500 smoothstep is the midpoint of the covered camera range:
        // the old value-clamp was still pinned at -87 there (raw -220..380 had only reached -70).
        Assert.Equal(80f, WidescreenMotion.EvaluateCameraTrack(keys, "easeInOut", 2500, min, max), 2);
        // The full smoothstep is spread over the original time window: quarter-window progress
        // 1500 + 500 = 2000 ms -> smoothstep(.25)=0.15625 -> -87 + 334*.15625 = -34.8125.
        Assert.Equal(-34.8125f, WidescreenMotion.EvaluateCameraTrack(keys, "easeInOut", 2000, min, max), 2);
        // The post-confirm pan 247 -> 0 runs its smoothstep over the original 4500..6000 window.
        Assert.Equal(247f * 0.5f, WidescreenMotion.EvaluateCameraTrack(keys, "easeInOut", 5250, min, max), 2);

        var previous = WidescreenMotion.EvaluateCameraTrack(keys, "easeInOut", 0, min, max);
        var maxSpeed = 0f;
        var maxAccel = 0f;
        var prevSpeed = 0f;
        for (var tick = 1; tick <= 6500; tick++)
        {
            var value = WidescreenMotion.EvaluateCameraTrack(keys, "easeInOut", tick, min, max);
            Assert.InRange(value, min - 0.0001f, max + 0.0001f);
            var speed = value - previous; // px per 1 ms tick
            if (tick > 1)
            {
                maxAccel = MathF.Max(maxAccel, MathF.Abs(speed - prevSpeed));
                // No velocity discontinuity anywhere, including both clamp boundaries.
                Assert.True(MathF.Abs(speed - prevSpeed) < 0.001f, $"accel jump at {tick}: {speed - prevSpeed}");
            }
            maxSpeed = MathF.Max(maxSpeed, MathF.Abs(speed));
            prevSpeed = speed;
            previous = value;
        }
        // Peak smoothstep velocity = 1.5 * distance / duration = 1.5 * 334 / 2000 = 0.2505 px/ms.
        Assert.InRange(maxSpeed, 0.245f, 0.255f);
        Assert.True(maxAccel < 0.001f);
    }

    [Fact]
    public void Wide_OldValueClamp_ReallyHadTheVelocityJump_ThisRemapRemoves()
    {
        var keys = StandardTrack();
        var (min, max) = WidescreenMotion.CoverCameraRange(-220f, 1400f, 133f);
        var raw = new LevelSceneMath.CameraTrack(keys, "easeInOut");
        var oldApproachMaxStep = 0f;
        for (var tick = 1501; tick <= 3500; tick++)
        {
            var prev = Math.Clamp(raw.Evaluate(tick - 1), min, max);
            var now = Math.Clamp(raw.Evaluate(tick), min, max);
            oldApproachMaxStep = MathF.Max(oldApproachMaxStep, MathF.Abs(now - prev));
        }
        // The old value-clamp sits at -87 until raw crosses it, then leaves at the ramp's
        // boundary slope (~0.38 px/ms) and peaks at the smoothstep midpoint 0.45 px/ms.
        Assert.InRange(oldApproachMaxStep, 0.44f, 0.46f);
        var remapped = WidescreenMotion.EvaluateCameraTrack(keys, "easeInOut", 1501, min, max) -
                       WidescreenMotion.EvaluateCameraTrack(keys, "easeInOut", 1500, min, max);
        Assert.True(remapped < 0.0005f, $"remap starts smoothly, got {remapped}");
    }

    [Fact]
    public void LinearBoardPan_RemapsOntoCoveredRangeOverSameWindow()
    {
        // Intro10: raw pan 100 -> -100 linear, background offset -220, 1400px art at 16:9.
        var (lowOrigin, highOrigin) = WidescreenMotion.CoverOriginRange(1400f, 133f);
        var lowPan = lowOrigin + 220f; // -247
        var highPan = highOrigin + 220f; // -87
        Assert.Equal(87f, WidescreenMotion.RemapLinearValue(100f, 100f, -100f, lowPan, highPan), 2);
        Assert.Equal(-100f, WidescreenMotion.RemapLinearValue(-100f, 100f, -100f, lowPan, highPan), 2);
        // Halfway through the window the picture is halfway through the allowed pan range: no
        // dead hold at the start (the old clamp stayed at 87 for the first 0.4 s).
        Assert.Equal((87f - 100f) * 0.5f, WidescreenMotion.RemapLinearValue(0f, 100f, -100f, lowPan, highPan), 2);
        Assert.Equal(86.065f, WidescreenMotion.RemapLinearValue(99f, 100f, -100f, lowPan, highPan), 2);
        // 4:3 (half 0) leaves the authored linear ramp byte-identical.
        var (low43, high43) = WidescreenMotion.CoverOriginRange(1400f, 0f);
        for (var i = 0; i <= 20; i++)
        {
            var p = 100f - i * 10f;
            Assert.Equal(p, WidescreenMotion.RemapLinearValue(p, 100f, -100f, low43 + 220f, high43 + 220f), 3);
        }
    }

    [Fact]
    public void LegacyHouseCamera_RangeRemapKeepsCurveContinuousAndCovered()
    {
        var (low, high) = WidescreenMotion.CoverOriginRange(1400f, 133f);
        Assert.Equal(low, WidescreenMotion.RemapValueRange(-600f, -600f, 0f, low, high), 3);
        Assert.Equal(high, WidescreenMotion.RemapValueRange(0f, -600f, 0f, low, high), 3);
        Assert.Equal(low, WidescreenMotion.RemapValueRange(-700f, -600f, 0f, low, high), 3);
        Assert.Equal(high, WidescreenMotion.RemapValueRange(50f, -600f, 0f, low, high), 3);
        var mid = WidescreenMotion.RemapValueRange(-300f, -600f, 0f, low, high);
        Assert.Equal((low + high) * 0.5f, mid, 3);
        // Monotone affine mapping keeps the raw Hermite's C1 shape: 60 fps finite differences
        // have no step bigger than the scaled raw curve's maximum step.
        var prev = WidescreenMotion.RemapValueRange(0f, -600f, 0f, low, high);
        var maxStep = 0f;
        for (var i = 1; i <= 360; i++)
        {
            var t = 14.1f + i / 60f;
            var raw = RawHouseCamera(t);
            var v = WidescreenMotion.RemapValueRange(raw, -600f, 0f, low, high);
            Assert.InRange(v, low - 0.01f, high + 0.01f);
            maxStep = MathF.Max(maxStep, MathF.Abs(v - prev));
            prev = v;
        }
        Assert.True(maxStep < 3.0f, $"house camera step too abrupt: {maxStep}");
    }

    [Fact]
    public void ShiftScaling_KeepsEasedShapeAndEndAtCoveredMaximum()
    {
        var (low, high) = WidescreenMotion.CoverOriginRange(1400f, 133f);
        // Battle camera 0 -> base origin -220; right shift is available for 87 px of the raw 220.
        Assert.Equal(0f, WidescreenMotion.RemapShiftToCover(0f, 220f, -220f, low, high), 3);
        Assert.Equal(87f, WidescreenMotion.RemapShiftToCover(220f, 220f, -220f, low, high), 3);
        Assert.Equal(43.5f, WidescreenMotion.RemapShiftToCover(110f, 220f, -220f, low, high), 3);
        // At the right-end intro camera (origin -467) the full raw shift fits untouched.
        Assert.Equal(220f, WidescreenMotion.RemapShiftToCover(220f, 220f, -467f, low, high), 3);
        // A base origin already flush right has no room: the shift is neutral, never uncovered.
        Assert.Equal(0f, WidescreenMotion.RemapShiftToCover(220f, 220f, -133f, low, high), 3);
        // Negative shift (defensive) scales by the available left span and stays in coverage.
        Assert.Equal(-67f, WidescreenMotion.RemapShiftToCover(-220f, 220f, -400f, low, high), 3);
        // The eased raw curve S(S(u)) scaled by 87/220 reaches 87 with zero speed at both ends.
        float Eased(float u) { var s = u * u * (3f - 2f * u); return s * s * (3f - 2f * s); }
        var a = WidescreenMotion.RemapShiftToCover(220f * Eased(0.001f), 220f, -220f, low, high);
        var b = WidescreenMotion.RemapShiftToCover(220f * Eased(0.002f), 220f, -220f, low, high);
        Assert.True(b - a < 0.001f, $"shift starts smoothly, got {b - a}");
    }

    private static float RawHouseCamera(float elapsed)
    {
        float[] times = { 14.1f, 16.4f, 18.4f, 20.1f };
        float[] values = { 0f, -214f, -600f, -220f };
        if (elapsed <= times[0]) return values[0];
        if (elapsed >= times[^1]) return values[^1];
        var i = 0;
        while (i < times.Length - 2 && elapsed >= times[i + 1]) i++;
        var t0 = times[i]; var t1 = times[i + 1]; var v0 = values[i]; var v1 = values[i + 1];
        var m0 = i == 0 ? (v1 - v0) / (t1 - t0) : (values[i + 1] - values[i - 1]) / (times[i + 1] - times[i - 1]);
        var m1 = i + 2 >= values.Length ? (v1 - v0) / (t1 - t0) : (values[i + 2] - values[i]) / (times[i + 2] - t0);
        var dt = t1 - t0; var u = Math.Clamp((elapsed - t0) / dt, 0f, 1f);
        var u2 = u * u; var u3 = u2 * u;
        return (2 * u3 - 3 * u2 + 1) * v0 + (u3 - 2 * u2 + u) * dt * m0 + (-2 * u3 + 3 * u2) * v1 + (u3 - u2) * dt * m1;
    }
}
