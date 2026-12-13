using Godot;

namespace PVZGodotZP.Boot;

public partial class Boot : Control
{
    private Label _status = null!;

    public override void _Ready()
    {
        // Dev/automation hook: an exported Godot template is built with
        // disable_path_overrides=yes, so `game.exe res://scene.tscn` and `--path` abort.
        // `game.exe -- --scene=res://...` lets self-tests pick a scene from the PCK instead.
        var requestedScene = FindSceneOverride(OS.GetCmdlineUserArgs());
        if (!string.IsNullOrWhiteSpace(requestedScene))
        {
            GD.Print($"BOOT scene override: {requestedScene}");
            GetTree().CallDeferred("change_scene_to_file", requestedScene);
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

    private static string? FindSceneOverride(string[] args)
    {
        const string prefix = "--scene=";
        foreach (var arg in args)
        {
            if (arg.StartsWith(prefix, StringComparison.Ordinal))
                return arg[prefix.Length..];
        }
        return null;
    }
}
