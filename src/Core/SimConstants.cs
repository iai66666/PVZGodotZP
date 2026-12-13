namespace PVZGodotZP.Core;

/// <summary>
/// Fixed simulation constants for the 1.0.0.1051 baseline.
/// Source: fixed timestep of the original game (mFrameTime = 10 ms, 100 Hz).
/// </summary>
public static class SimConstants
{
    public const int TickRate = 100;
    public const int TickMilliseconds = 1000 / TickRate;
    public const double SecondsPerTick = 1.0 / TickRate;

    /// <summary>Maximum amount of real time a single call may consume into ticks (avoids spiral of death).</summary>
    public const int MaxStepsPerAdvance = 100;

    public const int SeedBankCapacity = 10;
    public const int MaxZombiesInWave = 50;
    public const int MaxZombieWaves = 100;
}
