using Godot;
using PVZGodotZP.Data;
using PVZGodotZP.UI.Menus;
using PVZGodotZP.UI.Startup;

namespace PVZGodotZP.Boot;

public partial class Boot : Control
{
    private Label _status = null!;

    public override void _Ready()
    {
        AndroidAssetBootstrap.EnsureExtracted();
        var args = OS.GetCmdlineUserArgs();

        // Global frame-rate cap for the 30/60 fps GUI acceptance runs (title/menu/1-0 all use it).
        var maxFpsArg = FindArgValue(args, "--max-fps");
        if (int.TryParse(maxFpsArg, out var maxFps) && maxFps is >= 10 and <= 240)
        {
            Engine.MaxFps = maxFps;
            GD.Print($"BOOT maxFps={Engine.MaxFps}");
        }

        // External level overrides: `-- --level-file=path` replaces/extends a single level,
        // `-- --level-dir=path` overlays a directory of per-level JSON files. Both work
        // without rebuilding the game (see docs/LEVEL_FORMAT.md).
        var levelFile = FindArgValue(args, "--level-file");
        var levelDirectory = FindArgValue(args, "--level-dir");
        if (!string.IsNullOrWhiteSpace(levelFile) || !string.IsNullOrWhiteSpace(levelDirectory))
        {
            LevelLoader.ConfigureExternalOverrides(levelFile, levelDirectory);
            GD.Print($"BOOT level overrides: file={levelFile ?? "-"} dir={levelDirectory ?? "-"}");
        }

        // `-- --validate-levels` runs the schema/reference validation and exits
        // (0 = ok, 1 = problems). It loads embedded data plus the overrides above.
        if (HasFlag(args, "--validate-levels"))
        {
            GetTree().Quit(ValidateLevels());
            return;
        }

        // Dev/automation hook: an exported Godot template is built with
        // disable_path_overrides=yes, so `game.exe res://scene.tscn` and `--path` abort.
        // `game.exe -- --scene=res://...` lets self-tests pick a scene from the PCK instead.
        var requestedScene = FindSceneOverride(args);
        if (!string.IsNullOrWhiteSpace(requestedScene))
        {
            GD.Print($"BOOT scene override: {requestedScene}");
            GetTree().CallDeferred("change_scene_to_file", requestedScene);
            return;
        }

        // r99 save-replay golden gate: `-- --golden-saves` runs the frozen old-save fixtures
        // headless (see src/Dev/SaveGoldenProbe.cs, docs/SAVE_COMPATIBILITY.md).
        if (HasFlag(args, "--golden-saves"))
        {
            GD.Print("BOOT golden-saves probe");
            GetTree().CallDeferred("change_scene_to_file", "res://src/Dev/SaveGoldenProbe.tscn");
            return;
        }

        // Normal windowed launch (double-click / no arguments): enter the real title and
        // loading flow through Boot so --scene and --validate-levels keep working. Explicit
        // headless smoke runs can still use the lightweight Boot status screen.
        if (DisplayServer.GetName() != "headless")
        {
            const string defaultScene = "res://src/Scenes/TitleScene.tscn";
            GD.Print($"BOOT default scene: {defaultScene} assetRoot={MenuAssets.ResolveRoot(null)}");
            GetTree().CallDeferred("change_scene_to_file", defaultScene);
            return;
        }

        _status = GetNode<Label>("%Status");

        var versionInfo = Engine.GetVersionInfo();
        var godotVersion = versionInfo.TryGetValue("string", out var value)
            ? value.AsString()
            : "unknown";
        var localAssets = ProjectSettings.GlobalizePath("res://assets_local");
        var enDir = OS.GetEnvironment("PVZ_EN_DIR");
        var cnDir = OS.GetEnvironment("PVZ_CN_DIR");

        var lines = new[]
        {
            "PVZGodotZP — 工程骨架已启动",
            $"Godot: {godotVersion}",
            $"本地素材目录: {localAssets} ({(DirAccess.DirExistsAbsolute(localAssets) ? "ok" : "missing")})",
            $"PVZ_EN_DIR: {(string.IsNullOrWhiteSpace(enDir) ? "未设置" : enDir)}",
            $"PVZ_CN_DIR: {(string.IsNullOrWhiteSpace(cnDir) ? "未设置" : cnDir)}",
            "",
            "下一步：原版资源导入 + Reanim 动画管线 + 1-1 垂直切片",
        };

        _status.Text = string.Join("\n", lines);
        GD.Print(_status.Text);
    }

    private static string? FindSceneOverride(string[] args) => FindArgValue(args, "--scene");

    private static string? FindArgValue(string[] args, string key)
    {
        foreach (var arg in args)
        {
            if (arg.StartsWith(key + "=", StringComparison.Ordinal))
                return arg[(key.Length + 1)..];
        }

        return null;
    }

    private static bool HasFlag(string[] args, string flag) =>
        Array.Exists(args, arg => string.Equals(arg, flag, StringComparison.Ordinal));

    /// <summary>
    /// Loads and validates every level (embedded baseline + external overrides) and prints a
    /// one-line summary per level plus every locatable error. Returns a process exit code.
    /// </summary>
    private static int ValidateLevels()
    {
        var options = LevelLoader.CreateDefaultOptions();
        try
        {
            var catalog = LevelLoader.Load(options);
            var data = GameDataLoader.LoadEmbedded(options);
            GD.Print($"LEVELS OK levels={data.Levels.Count} plants={data.Plants.Count} " +
                     $"zombies={data.Zombies.Count} waveTable={data.Waves.Count}");
            foreach (var level in data.Levels)
            {
                var plan = LevelInterpreter.Interpret(level, data);
                var source = catalog.Sources.TryGetValue(level.Index, out var label) ? label : "?";
                var budgets = plan.Waves.Points?.Budgets.Count ?? 0;
                var tutorial = plan.Tutorial is null
                    ? "-"
                    : $"states=[{string.Join(",", plan.Tutorial.BlockSpawningStates)}] steps={plan.Tutorial.Steps.Count}";
                GD.Print($"LEVEL {level.Id} index={plan.Index} type={plan.Handler} terrain={plan.Terrain} " +
                         $"rows={plan.Rows} playable=[{string.Join(",", plan.PlayableRows)}] " +
                         $"sun={plan.StartingSun} cards={plan.Cards.Count} " +
                         $"waves={plan.Waves.Mode}/{plan.Waves.WaveCount} budgets={budgets} " +
                         $"first={plan.Waves.FirstCountdownTicks} replay={plan.Waves.FirstCountdownReplayTicks} " +
                         $"tutorial={tutorial} source={source}");
            }

            return 0;
        }
        catch (LevelLoadException exception)
        {
            foreach (var problem in exception.Problems)
                GD.PrintErr($"LEVEL ERROR {problem}");
            GD.PrintErr($"LEVELS FAILED problems={exception.Problems.Count}");
            return 1;
        }
        catch (GameDataValidationException exception)
        {
            foreach (var error in exception.Errors)
                GD.PrintErr($"LEVEL ERROR {error}");
            GD.PrintErr($"LEVELS FAILED problems={exception.Errors.Count}");
            return 1;
        }
        catch (Exception exception)
        {
            GD.PrintErr($"LEVEL ERROR {exception}");
            GD.PrintErr("LEVELS FAILED problems=1");
            return 1;
        }
    }
}
