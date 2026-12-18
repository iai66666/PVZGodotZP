namespace PVZGodotZP.Actors;

/// <summary>
/// r113 player-feel rule: a zombie created by the normal wave generator at the right-hand
/// entrance fades in over exactly 30 fixed 100 Hz simulation ticks (0.3 s at normal speed).
/// The fade is a pure function of the simulation tick counter - rendering FPS, wall-clock time
/// and Engine.TimeScale never enter the formula. At slow motion (0.3x) the same 30 ticks simply
/// take about one real second. This type is pure C# (no Godot dependency) so the schedule can be
/// unit-tested without a window.
/// </summary>
public static class WaveSpawnFadeRules
{
    /// <summary>Number of 100 Hz simulation ticks from alpha 0 to alpha 1 (inclusive endpoint).</summary>
    public const int DurationTicks = 30;
    /// <summary>The fixed simulation tick rate the duration is defined in.</summary>
    public const int TickRateHz = 100;
    /// <summary>Nominal wall-clock duration at normal speed (1.0x), for documentation/assertions.</summary>
    public const double NormalDurationSeconds = DurationTicks / (double)TickRateHz;

    /// <summary>
    /// Alpha schedule at elapsed ticks since the actor became live (its wave spawn tick or the
    /// stagger release tick): elapsed 0 = 0, elapsed k = k/30 for 1..29, elapsed 30+ = 1.
    /// Negative values are clamped to 0 so no caller can produce an out-of-range modulate.
    /// </summary>
    public static float AlphaAt(int elapsedTicks)
    {
        if (elapsedTicks <= 0) return 0f;
        if (elapsedTicks >= DurationTicks) return 1f;
        return elapsedTicks / (float)DurationTicks;
    }

    /// <summary>True while the linear fade is still consuming ticks (0..29 elapsed).</summary>
    public static bool IsActiveAt(int elapsedTicks) => elapsedTicks >= 0 && elapsedTicks < DurationTicks;
}
