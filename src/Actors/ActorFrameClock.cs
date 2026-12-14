using System;

namespace PVZGodotZP.Actors;

/// <summary>
/// Fixed 100 Hz actor clock with a render interpolation alpha. The same clock is
/// used at 30, 60 or 144 FPS; the number of simulation ticks over a time span is
/// frame-rate independent (covered by ActorRuntimeTests).
/// </summary>
public sealed class ActorFrameClock
{
    public const double StepSeconds = 0.01;
    public const double Epsilon = 1e-9;

    private double _accumulator;

    public long Tick { get; private set; }
    public float Alpha => (float)Math.Clamp(_accumulator / StepSeconds, 0d, 1d);

    /// <summary>Adds render delta seconds, returns how many fixed ticks were consumed.</summary>
    public int Advance(double deltaSeconds)
    {
        if (double.IsNaN(deltaSeconds) || deltaSeconds < 0d)
            throw new ArgumentOutOfRangeException(nameof(deltaSeconds));

        _accumulator += deltaSeconds;
        var steps = 0;
        while (_accumulator + Epsilon >= StepSeconds)
        {
            _accumulator -= StepSeconds;
            Tick++;
            steps++;
        }

        if (_accumulator < 0d)
            _accumulator = 0d;
        return steps;
    }

    /// <summary>Steps a fixed number of ticks (headless tests / replay).</summary>
    public void StepTicks(int count)
    {
        if (count < 0)
            throw new ArgumentOutOfRangeException(nameof(count));
        Tick += count;
    }

    public void Reset()
    {
        Tick = 0;
        _accumulator = 0d;
    }
}