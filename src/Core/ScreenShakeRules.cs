using System;

namespace PVZGodotZP.Core;

/// <summary>
/// r114: deterministic original screen-shake envelope (PvZ-Portable Board::ShakeBoard 9508-9513 +
/// Board::Update 5772-5789; original EN Board.cpp DoShake/Update match).
///   ShakeBoard(x, y): mShakeCounter = 12, mShakeAmountX = x, mShakeAmountY = y.
///   Every following 100 Hz Board::Update: mShakeCounter--; at 0 mX/mY reset to 0; otherwise
///   maybe negate mShakeAmountX (1/3 chance) and set
///   mX = AnimateCurve(12, 0, mShakeCounter, 0, mShakeAmountX, CURVE_BOUNCE), same for Y.
/// CURVE_BOUNCE is the triangle 1-|2t-1| and AnimateCurve rounds half away from zero, so the
/// integer magnitudes for amount 3 are 1,1,2,2,3,3,3,2,2,1,1 and for amount 4 are
/// 1,1,2,3,3,4,3,3,2,1,1 over counters 11..1 (counter 12 and 0 give 0).
/// The original 1/3 X flip consumed the shared game RNG. This port must not change gameplay
/// RNG/state, so the flip decision is a pure hash of (shake serial, update step): identical
/// on every replay and independent from Mt19937. Only the visual offset uses the result.
/// </summary>
public static class ScreenShakeRules
{
    public const int DefaultDurationTicks = 12;
    public const int TickRateHz = 100;

    /// <summary>PvzpAnimateCurve(duration, 0, counter, 0, amount, CURVE_BOUNCE), integer-rounded.</summary>
    public static int CurveOffset(int amount, int counter, int duration = DefaultDurationTicks)
    {
        if (duration <= 0 || counter <= 0 || counter >= duration)
            return 0;
        // PvzpAnimateCurveFloatTime: warped age = (counter - duration) / (0 - duration).
        var t = 1.0 - counter / (double)duration;
        var bounce = 1.0 - Math.Abs(2.0 * t - 1.0);
        var value = amount * bounce;
        // FloatRoundToInt: value > 0 ? value + 0.5f : value - 0.5f, truncated by the int return.
        return value >= 0 ? (int)(value + 0.5) : (int)(value - 0.5);
    }

    /// <summary>
    /// Deterministic stand-in for the original `if (!Rand(3)) mShakeAmountX = -mShakeAmountX;`
    /// (one update in three negates the X amount). Pure function: never touches the game RNG.
    /// </summary>
    public static bool FlipX(int shakeSerial, int step)
    {
        var h = unchecked((uint)shakeSerial * 0x9E3779B1u + (uint)step * 0x85EBCA6Bu + 0x165667B1u);
        h ^= h >> 15;
        h *= 0x2C1B3C6Du;
        h ^= h >> 12;
        h *= 0x297A2D39u;
        h ^= h >> 15;
        return h % 3u == 0u;
    }
}
