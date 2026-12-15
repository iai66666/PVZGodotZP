using System;
using System.Globalization;
using Godot;

namespace PVZGodotZP.Dev;

/// <summary>
/// Launches the r23 restart acceptance harness as a root child so the harness survives
/// StartupTransition.RequestBattle and the real LevelScene ReloadCurrentScene calls.
/// Run: godot --path . --resolution 800x600 --fixed-fps 60 -- --scene=res://src/Dev/LevelRestartR23Probe.tscn
///      --r23-level=1-2 --r23-fps=60 --r23-out=work/r23-restart/manual/level-1-2-f60 --max-fps=60 --mute
/// Use an isolated PVZ_PROFILE_PATH. See work/r23-restart/run_restart.ps1.
/// </summary>
public partial class LevelRestartR23Probe : Node
{
    public override void _Ready()
    {
        var levelId = "1-2";
        var output = "work/r23-restart/manual";
        var fps = 60;
        foreach (var raw in OS.GetCmdlineUserArgs())
        {
            if (raw.StartsWith("--r23-level=", StringComparison.Ordinal))
                levelId = raw["--r23-level=".Length..].Trim();
            else if (raw.StartsWith("--r23-out=", StringComparison.Ordinal))
                output = raw["--r23-out=".Length..];
            else if (raw.StartsWith("--r23-fps=", StringComparison.Ordinal) &&
                     int.TryParse(raw["--r23-fps=".Length..], NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsedFps))
                fps = parsedFps;
            else if (raw.StartsWith("--max-fps=", StringComparison.Ordinal) &&
                     int.TryParse(raw["--max-fps=".Length..], NumberStyles.Integer, CultureInfo.InvariantCulture, out var maxFps))
                fps = maxFps;
        }
        var harness = new LevelRestartR23Harness
        {
            LevelId = levelId,
            OutputDirectory = output,
            Fps = fps,
        };
        GetTree().Root.AddChild(harness);
        GD.Print($"R23 RESTART launcher scene={Name} level={levelId} fps={fps} out={output}");
    }
}
