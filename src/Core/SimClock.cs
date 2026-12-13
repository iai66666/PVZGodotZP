namespace PVZGodotZP.Core;

/// <summary>
/// Fixed-step clock. Accumulates real seconds and yields whole 10 ms simulation ticks.
/// Rendering can use <see cref="Alpha"/> for interpolation between the previous and current tick.
/// </summary>
public sealed class SimClock
{
    private double _accumulatorTicks;

    public int Tick { get; private set; }

    /// <summary>Fraction (0..1) of the next tick already elapsed, for render interpolation.</summary>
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
        while (_accumulatorTicks + 1e-9 >= 1.0 && steps < SimConstants.MaxStepsPerAdvance)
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

    public void Reset()
    {
        _accumulatorTicks = 0;
        Tick = 0;
    }
}
