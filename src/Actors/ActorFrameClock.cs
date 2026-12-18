using System;
using PVZGodotZP.Core;

namespace PVZGodotZP.Actors;

/// <summary>
/// r100: thin test/dev adapter over the one <see cref="SimClock"/> accumulator. Production
/// simulation advances only through LevelRuntime's SimClock; src/Level, presentation and UI do
/// not reference this class. Valid deltas reuse SimClock.Advance unchanged (same 10 ms tick,
/// 1e-9-tick tolerance, carry and MaxStepsPerAdvance bound); the historical
/// ArgumentOutOfRangeException for NaN/negative deltas stays here for probe callers.
/// <see cref="Alpha"/> only mirrors SimClock.Alpha and is NOT used for render interpolation.
/// </summary>
public sealed class ActorFrameClock
{
    public const double StepSeconds = SimConstants.SecondsPerTick;
    public const double Epsilon = SimClock.TickEpsilon;

    private readonly SimClock _clock = new();

    public long Tick => _clock.Tick;

    /// <summary>Same remainder as <see cref="SimClock.Alpha"/> (clamped, float). Informational/test only.</summary>
    public float Alpha => (float)Math.Clamp(_clock.Alpha, 0d, 1d);

    /// <summary>Adds render delta seconds, returns how many fixed ticks were consumed.</summary>
    public int Advance(double deltaSeconds)
    {
        if (double.IsNaN(deltaSeconds) || deltaSeconds < 0d)
            throw new ArgumentOutOfRangeException(nameof(deltaSeconds));

        return _clock.Advance(deltaSeconds, static _ => { });
    }

    /// <summary>Steps a fixed number of ticks (headless tests / replay) without accumulator time.</summary>
    public void StepTicks(int count)
    {
        if (count < 0)
            throw new ArgumentOutOfRangeException(nameof(count));
        _clock.StepTicks(count);
    }

    public void Reset() => _clock.Reset();
}
