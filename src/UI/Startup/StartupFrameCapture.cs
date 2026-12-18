using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.Json;
using Godot;

namespace PVZGodotZP.UI.Startup;

/// <summary>
/// 800x600 frame-sequence capture for startup verification:
///   --capture-dir=DIR --capture-fps=10 --capture-seconds=12
/// Writes frame_0000.png ... plus frames.json (wall-clock ms, scene, phase marks).
/// Used only after the reference recording is done; it is a test aid, not runtime art.
/// </summary>
public static class StartupFrameCapture
{
    private static bool _parsed;
    private static bool _prepared;
    private static bool _enabled;
    private static ulong _lastTickFrame = ulong.MaxValue;
    private static string _directory = string.Empty;
    private static float _fps = 10f;
    private static float _durationSeconds;
    private static float _elapsed;
    private static float _nextCapture;
    private static int _index;
    private static ulong _startMsec;
    private static string _phase = "";
    private static readonly List<Dictionary<string, object>> Frames = new();

    public static bool Enabled => _enabled;

    public static void Parse()
    {
        if (_parsed)
            return;
        _parsed = true;
        foreach (var raw in OS.GetCmdlineUserArgs())
        {
            if (!raw.StartsWith("--", StringComparison.Ordinal))
                continue;
            var text = raw[2..];
            var equals = text.IndexOf('=');
            var key = (equals >= 0 ? text[..equals] : text).ToLowerInvariant();
            var value = equals >= 0 ? text[(equals + 1)..] : "";
            switch (key)
            {
                case "capture-dir":
                    _directory = value;
                    break;
                case "capture-fps":
                    if (float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var fps))
                        _fps = Mathf.Clamp(fps, 1f, 60f);
                    break;
                case "capture-seconds":
                    if (float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var seconds))
                        _durationSeconds = Mathf.Clamp(seconds, 0.2f, 120f);
                    break;
            }
        }
        _enabled = !string.IsNullOrWhiteSpace(_directory);
    }

    public static void PrepareWindow()
    {
        if (!_enabled || _prepared)
            return;
        _prepared = true;
        // r102: native-resolution frames when --window-size=WxH is passed; otherwise the
        // historical forced 800x600 capture window stays unchanged.
        var explicitWindow = WidescreenLayout.WindowSizeArg;
        if (explicitWindow.HasValue)
            DisplayServer.WindowSetSize(explicitWindow.Value);
        else
            DisplayServer.WindowSetSize(new Vector2I(800, 600));
        _directory = ToAbsolutePath(_directory);
        Directory.CreateDirectory(_directory);
        _startMsec = Time.GetTicksMsec();
        _elapsed = 0f;
        _nextCapture = 0.25f;
        _index = 0;
        Frames.Clear();
        GD.Print($"STARTUP capture dir={_directory} fps={_fps:F1} seconds={_durationSeconds:F1}");
    }

    public static void Mark(string phase)
    {
        if (_phase == phase)
            return;
        _phase = phase;
        if (_enabled)
            GD.Print($"STARTUP capture mark t={_elapsed:F3} phase={phase}");
    }

    public static void Tick(Node owner, double delta)
    {
        if (!_enabled)
            return;
        var frame = Engine.GetProcessFrames();
        if (frame == _lastTickFrame)
            return;
        _lastTickFrame = frame;
        _elapsed += (float)delta;
        if (_elapsed >= _nextCapture)
        {
            Capture(owner);
            _nextCapture += 1f / _fps;
        }
        if (_durationSeconds > 0f && _elapsed >= _durationSeconds)
        {
            SaveMetadata(owner);
            GD.Print($"STARTUP capture done frames={_index} elapsed={_elapsed:F2}s");
            owner.GetTree().Quit();
        }
    }

    private static void Capture(Node owner)
    {
        var image = owner.GetViewport().GetTexture().GetImage();
        if (image == null)
            return;
        if (!WidescreenLayout.WindowSizeArg.HasValue && (image.GetWidth() != 800 || image.GetHeight() != 600))
            image.Resize(800, 600, Image.Interpolation.Bilinear);
        var name = $"frame_{_index:D4}.png";
        var path = Path.Combine(_directory, name);
        var error = image.SavePng(path);
        if (error != Error.Ok)
        {
            GD.PrintErr($"STARTUP capture save failed {path}: {error}");
            return;
        }
        Frames.Add(new Dictionary<string, object>
        {
            ["file"] = name,
            ["timeSeconds"] = _elapsed,
            ["timeMs"] = Time.GetTicksMsec() - _startMsec,
            ["phase"] = _phase,
            ["window"] = $"{DisplayServer.WindowGetSize().X}x{DisplayServer.WindowGetSize().Y}",
            ["visibleLogical"] = $"{owner.GetViewport().GetVisibleRect().Size.X:0.##}x{owner.GetViewport().GetVisibleRect().Size.Y:0.##}",
        });
        _index++;
    }

    private static void SaveMetadata(Node owner)
    {
        var meta = new Dictionary<string, object>
        {
            ["schemaVersion"] = 1,
            ["fps"] = _fps,
            ["seconds"] = _elapsed,
            ["scene"] = owner.GetTree().CurrentScene?.Name.ToString() ?? string.Empty,
            ["frames"] = Frames,
        };
        var path = Path.Combine(_directory, "frames.json");
        File.WriteAllText(path, JsonSerializer.Serialize(meta, new JsonSerializerOptions { WriteIndented = true }));
        GD.Print($"STARTUP capture metadata={path}");
    }

    private static string ToAbsolutePath(string path)
    {
        if (path.StartsWith("res://", StringComparison.OrdinalIgnoreCase) ||
            path.StartsWith("user://", StringComparison.OrdinalIgnoreCase))
            return ProjectSettings.GlobalizePath(path);
        return Path.IsPathRooted(path)
            ? Path.GetFullPath(path)
            : Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), path));
    }
}
