using System;
using System.Collections.Generic;
using PVZGodotZP.Data;

namespace PVZGodotZP.Core;

/// <summary>
/// r107: pure 16:9 presentation-time remapping for the level/board camera.
///
/// The original 4:3 intro camera tracks are authored for an 800x600 crop (e.g. the standard
/// CutScene track: hold -220, ease to 380 over 1500..3500 ms, hold, then ease back to 0 over
/// 4500..6000 ms). At 16:9 the real 1400px background only covers a smaller camera interval
/// (standard day track at half=133: [-87, 247] = [-220+half, 380-half]).
///
/// r104/r106 clamped the *evaluated* camera value (Mathf.Clamp(raw, lo, hi)). On an
/// ease-in-out ramp that eats the zero-velocity head/tail of the curve: the picture sits
/// still, then starts at the curve's mid speed and finally stops dead at the boundary.
///
/// WidescreenMotion instead remaps the keyframe VALUES into the cover interval and evaluates
/// the SAME keyframe times and easing between them. Every in-range keyframe (battle 0,
/// chooser freeze hold, ...) stays exact; only the two ends of an over-long ramp are pulled
/// in, so the smoothstep runs unmodified from standstill to standstill over the full time
/// window. 4:3 callers bypass all of this (half = 0 -> identity).
///
/// All functions are pure math (no Godot types) so the Core tests pin the curves.
/// </summary>
public static class WidescreenMotion
{
    public const float ReferenceWidth = 800f;

    /// <summary>
    /// Allowed stage-texture origin interval in content-root local coordinates for a
    /// width-filling background texture. Visible content span is [-half, 800+half]; the
    /// texture (width textureWidth) must start at or left of -half and end at or right of
    /// 800+half. If the texture is narrower than the span the interval collapses to the
    /// centred point (mirrors WidescreenLayout.ClampOriginToCover).
    /// </summary>
    public static (float Low, float High) CoverOriginRange(float textureWidth, float half)
    {
        var low = ReferenceWidth + half - textureWidth;
        var high = -half;
        if (low > high)
        {
            var middle = (low + high) * 0.5f;
            return (middle, middle);
        }
        return (low, high);
    }

    /// <summary>
    /// Allowed camera interval for a stage drawn at origin = offsetX - camera:
    /// origin must be inside the texture coverage -> camera in [offsetX-high, offsetX-low].
    /// Standard 1-1 at 16:9 (offsetX=-220, texture 1400, half=133): [-87, 247];
    /// at 4:3 (half=0): [-220, 380] (the full authored track).
    /// </summary>
    public static (float Min, float Max) CoverCameraRange(float offsetX, float textureWidth, float half)
    {
        var (low, high) = CoverOriginRange(textureWidth, half);
        return (offsetX - high, offsetX - low);
    }

    /// <summary>
    /// Evaluates a camera keyframe track after remapping each keyframe X into [min, max].
    /// Times, tick-boundary semantics and the easing formula match LevelSceneMath.CameraTrack.
    /// Every value written by the interpolation lies in [min, max] because a monotone eased
    /// lerp between two clamped endpoints cannot leave their interval.
    /// </summary>
    public static float EvaluateCameraTrack(
        IReadOnlyList<LevelCameraKeyframeDefinition>? keyframes, string? easing, int tick,
        float min, float max)
    {
        if (keyframes == null || keyframes.Count == 0)
            return 0f;
        if (min > max)
            (min, max) = (max, min);
        var first = keyframes[0];
        var last = keyframes[keyframes.Count - 1];
        if (tick <= first.Tick)
            return Math.Clamp(first.X, min, max);
        if (tick >= last.Tick)
            return Math.Clamp(last.X, min, max);
        var linear = string.Equals(easing, "linear", StringComparison.OrdinalIgnoreCase);
        var segment = 0;
        while (segment < keyframes.Count - 2 && tick >= keyframes[segment + 1].Tick)
            segment++;
        var t0 = keyframes[segment].Tick;
        var t1 = keyframes[segment + 1].Tick;
        var u = (tick - t0) / (float)Math.Max(1, t1 - t0);
        u = Math.Clamp(u, 0f, 1f);
        var eased = linear ? u : u * u * (3f - 2f * u);
        var v0 = Math.Clamp(keyframes[segment].X, min, max);
        var v1 = Math.Clamp(keyframes[segment + 1].X, min, max);
        return v0 + (v1 - v0) * eased;
    }

    /// <summary>
    /// Remaps a linear value ramp (e.g. the 1-0 board pan 100 -> -100 driven by a linear
    /// progress) onto the allowed interval in the same time: the clamped start/end values are
    /// traversed linearly across the whole original window. Prevents a dead hold at the
    /// start followed by an abrupt linear start. rawValue is the original (raw) ramp value;
    /// rawFrom/rawTo are its original endpoints; allowedLow/allowedHigh bound the displayed value.
    /// </summary>
    public static float RemapLinearValue(float rawValue, float rawFrom, float rawTo, float allowedLow, float allowedHigh)
    {
        if (allowedLow > allowedHigh)
            (allowedLow, allowedHigh) = (allowedHigh, allowedLow);
        var a = Math.Clamp(rawFrom, allowedLow, allowedHigh);
        var b = Math.Clamp(rawTo, allowedLow, allowedHigh);
        var range = rawTo - rawFrom;
        if (Math.Abs(range) < 0.0000001f)
            return a;
        var progress = Math.Clamp((rawValue - rawFrom) / range, 0f, 1f);
        return a + (b - a) * progress;
    }

    /// <summary>
    /// r107: affine range compression used for the legacy StartupIntroOverlay house/street
    /// camera (a C1 cubic Hermite through 0 -> -214 -> -600 -> -220). Clamping its evaluated
    /// value left the camera parked at a boundary for ~55% of the shot. Mapping the whole
    /// curve's value range onto the covered interval keeps the Hermite continuity (and its
    /// speed/acceleration shape scaled uniformly) while never leaving the covered interval.
    /// </summary>
    public static float RemapValueRange(float rawValue, float rawMin, float rawMax, float allowedLow, float allowedHigh)
    {
        if (allowedLow > allowedHigh)
            (allowedLow, allowedHigh) = (allowedHigh, allowedLow);
        var range = rawMax - rawMin;
        if (Math.Abs(range) < 0.0000001f)
            return (allowedLow + allowedHigh) * 0.5f;
        var t = Math.Clamp((rawValue - rawMin) / range, 0f, 1f);
        return allowedLow + (allowedHigh - allowedLow) * t;
    }

    /// <summary>
    /// r107: the ZombiesWon cutscene shifts the whole board 0 -> fullShift with an ease-in-out
    /// curve. At 16:9 the shift has to stay inside the background coverage around baseOrigin.
    /// Instead of hard-clamping the evaluated shift (dead stop at the bound) this scales the
    /// whole shift curve by the available fraction of fullShift, so the same eased timing runs
    /// through the covered amount and still ends with zero velocity at the maximum.
    /// </summary>
    public static float RemapShiftToCover(float shift, float fullShift, float baseOrigin, float allowedOriginLow, float allowedOriginHigh)
    {
        if (allowedOriginLow > allowedOriginHigh)
            (allowedOriginLow, allowedOriginHigh) = (allowedOriginHigh, allowedOriginLow);
        if (fullShift <= 0f || Math.Abs(shift) < 0.0000001f)
            return 0f;
        var availableRight = Math.Max(0f, allowedOriginHigh - baseOrigin);
        var availableLeft = Math.Max(0f, baseOrigin - allowedOriginLow);
        if (shift > 0f)
        {
            var ratio = Math.Clamp(availableRight / fullShift, 0f, 1f);
            return Math.Clamp(shift * ratio, 0f, availableRight);
        }
        var leftRatio = Math.Clamp(availableLeft / fullShift, 0f, 1f);
        return -Math.Clamp(-shift * leftRatio, 0f, availableLeft);
    }
}
