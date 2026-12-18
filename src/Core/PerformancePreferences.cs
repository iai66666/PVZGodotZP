using System;
using System.Collections.Generic;

namespace PVZGodotZP.Core;

/// <summary>
/// r111: pure rules for the persisted FPS cap and the real-time performance overlay.
/// Kept engine-agnostic so the same four-tier contract is unit-tested without a window.
/// </summary>
public static class PerformancePreferences
{
    public const int DefaultFpsLimit = 60;
    public const int FirstFpsLimit = 30;
    public const int SecondFpsLimit = 60;
    public const int ThirdFpsLimit = 120;
    public const int FourthFpsLimit = 240;
    public const bool ShowStatsByDefault = false;

    /// <summary>Node group used by LevelScene to tell the overlay that real simulation ticks exist.</summary>
    public const string SimulationGroup = "level_simulation_runtime";

    private static readonly int[] s_fpsLimits = { FirstFpsLimit, SecondFpsLimit, ThirdFpsLimit, FourthFpsLimit };

    /// <summary>The only selectable caps, in menu order: 30 / 60 / 120 / 240.</summary>
    public static IReadOnlyList<int> FpsLimits => s_fpsLimits;

    public static bool IsValidFpsLimit(int fps) =>
        fps == FirstFpsLimit || fps == SecondFpsLimit || fps == ThirdFpsLimit || fps == FourthFpsLimit;

    /// <summary>Unknown persisted values fall back to the default 60 tier; never to unlimited.</summary>
    public static int NormalizeFpsLimit(int fps) => IsValidFpsLimit(fps) ? fps : DefaultFpsLimit;

    /// <summary>Single-button order: 30 -> 60 -> 120 -> 240 -> 30. Unknown input starts at 60.</summary>
    public static int NextFpsLimit(int current)
    {
        var index = 0;
        for (var i = 0; i < s_fpsLimits.Length; i++)
        {
            if (s_fpsLimits[i] == current)
            {
                index = i;
                break;
            }
        }
        return s_fpsLimits[(index + 1) % s_fpsLimits.Length];
    }

    public static bool TryParseFpsLimit(string? text, out int fps)
    {
        if (int.TryParse(text?.Trim(), System.Globalization.NumberStyles.Integer,
                System.Globalization.CultureInfo.InvariantCulture, out var parsed) && IsValidFpsLimit(parsed))
        {
            fps = parsed;
            return true;
        }
        fps = DefaultFpsLimit;
        return false;
    }

    /// <summary>
    /// True only for a real game run that owns its frame pacing. Headless runs, engine
    /// --fixed-fps acceptance runs and the explicit --max-fps CLI override keep the engine/
    /// caller's pacing. This is the single gate for every Engine.MaxFps write from the setting.
    /// </summary>
    public static bool ShouldApplyFpsLimit(bool headless, bool hasFixedFps, bool hasExplicitMaxFps) =>
        !headless && !hasFixedFps && !hasExplicitMaxFps;

    /// <summary>Matches both --flag value and --flag=value forms without prefix typos.</summary>
    public static bool HasCommandLineSwitch(IEnumerable<string>? args, string option)
    {
        if (args == null || string.IsNullOrEmpty(option))
            return false;
        foreach (var raw in args)
        {
            if (string.IsNullOrEmpty(raw))
                continue;
            if (string.Equals(raw, option, StringComparison.OrdinalIgnoreCase) ||
                raw.StartsWith(option + "=", StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }
}
