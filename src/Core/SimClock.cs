namespace PVZGodotZP.Core;

/// <summary>
/// Fixed-step clock. Accumulates real seconds and yields whole 10 ms simulation ticks.
/// This is the single fixed-step accumulator for production simulation (LevelRuntime owns one).
/// <see cref="Alpha"/> is a remainder reserved for a later render-interpolation experiment;
/// r100 does not feed it to any renderer.
/// </summary>
public sealed class SimClock
{
    // Same 100 Hz tolerance as the historical ActorFrameClock: a remainder within 1e-9 tick
    // of the next boundary counts as that tick.
    public const double TickEpsilon = 1e-9;

    private double _accumulatorTicks;

    public int Tick { get; private set; }

    /// <summary>
    /// Fraction (0..1) of the next tick already elapsed. Informational only: no production
    /// renderer reads it yet; drawing and hit-testing use the authoritative current-tick state.
    /// </summary>
    public double Alpha => _accumulatorTicks;

    /// <summary>
    /// Advances the clock and invokes <paramref name="onTick"/> once per whole simulation tick.
    /// Returns the number of ticks executed.
    /// </summary>
    public int Advance(double deltaSeconds, Action<int> onTick)
    {
        ArgumentNullException.ThrowIfNull(onTick);
        if (double.IsNaN(deltaSeconds) || deltaSeconds <= 0)
        {
            return 0;
        }

        _accumulatorTicks += deltaSeconds / SimConstants.SecondsPerTick;

        var steps = 0;
        while (_accumulatorTicks + TickEpsilon >= 1.0 && steps < SimConstants.MaxStepsPerAdvance)
        {
            _accumulatorTicks -= 1.0;
            Tick++;
            steps++;
            onTick(Tick);
        }

        if (steps >= SimConstants.MaxStepsPerAdvance)
        {
            // Drop the backlog instead of running an unbounded catch-up.
            _accumulatorTicks %= 1.0;
        }

        if (_accumulatorTicks < 0)
        {
            _accumulatorTicks = 0;
        }

        return steps;
    }

    /// <summary>
    /// Advances the fixed-step tick counter without consuming accumulator time. Used by the
    /// test/dev ActorFrameClock adapter for its historical StepTicks API (headless replay).
    /// </summary>
    public void StepTicks(int count)
    {
        if (count < 0)
            throw new ArgumentOutOfRangeException(nameof(count));
        Tick += count;
    }

    public void Reset()
    {
        _accumulatorTicks = 0;
        Tick = 0;
    }
}
