using System;
using Godot;

namespace PVZGodotZP.Level;

/// <summary>
/// Opt-in diagnostics for per-impact combat logging. These lines are numerous during a dense
/// final wave (every pea hit and every melon splash target); writing them synchronously to
/// stdout/logcat made the 100 Hz battle loop wall-clock bound. Keep the capability for
/// debugging, but default it OFF. Enable with environment PVZ_COMBAT_TRACE=1 or CLI
/// --combat-trace (the benchmark/probe can also set Enabled directly).
/// </summary>
public static class CombatTrace
{
    public static bool Enabled { get; set; } = DetectEnabled();

    private static bool DetectEnabled()
    {
        var env = System.Environment.GetEnvironmentVariable("PVZ_COMBAT_TRACE");
        if (string.Equals(env, "1", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(env, "true", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(env, "on", StringComparison.OrdinalIgnoreCase))
            return true;
        foreach (var raw in OS.GetCmdlineUserArgs())
            if (string.Equals(raw, "--combat-trace", StringComparison.OrdinalIgnoreCase))
                return true;
        return false;
    }
}
