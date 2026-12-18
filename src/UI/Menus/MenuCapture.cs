using System;
using System.IO;
using Godot;

namespace PVZGodotZP.UI.Menus;

/// <summary>
/// Command-line automation shared by the title, main-menu and options scenes.
///
///   -- --scene=res://src/Scenes/TitleScene.tscn --screenshot=path.png [--keep-open] [--delay=0.8]
///
/// The window is forced to the 800x600 logical size before the capture so the
/// evidence PNGs can be compared pixel-for-pixel with the reference captures.
/// </summary>
public static class MenuCapture
{
    private static bool _parsed;

    public static bool Requested { get; private set; }
    public static string? ScreenshotPath { get; private set; }
    public static bool KeepOpen { get; private set; }
    public static float DelaySeconds { get; private set; } = 0.8f;
    public static bool OpenOptionsOnStart { get; private set; }
    public static bool UnlockedProfile { get; private set; }
    public static bool AutoAdventure { get; private set; }

    public static void Parse()
    {
        if (_parsed)
            return;
        _parsed = true;
        var arguments = OS.GetCmdlineUserArgs();
        foreach (var raw in arguments)
        {
            if (!raw.StartsWith("--", StringComparison.Ordinal))
                continue;
            var text = raw[2..];
            var equals = text.IndexOf('=');
            var key = (equals >= 0 ? text[..equals] : text).ToLowerInvariant();
            var value = equals >= 0 ? text[(equals + 1)..] : "true";
            switch (key)
            {
                case "screenshot":
                    ScreenshotPath = value;
                    Requested = true;
                    break;
                case "keep-open":
                    KeepOpen = !value.Equals("false", StringComparison.OrdinalIgnoreCase);
                    break;
                case "delay":
                    if (float.TryParse(value, out var delay))
                        DelaySeconds = Math.Clamp(delay, 0.1f, 10f);
                    break;
                case "options":
                case "show-options":
                    OpenOptionsOnStart = !value.Equals("false", StringComparison.OrdinalIgnoreCase);
                    break;
                case "profile":
                    UnlockedProfile = value.Equals("unlocked", StringComparison.OrdinalIgnoreCase);
                    break;
                case "auto-adventure":
                    AutoAdventure = !value.Equals("false", StringComparison.OrdinalIgnoreCase);
                    break;
            }
        }
    }

    public static void PrepareWindow()
    {
        if (!Requested)
            return;
        // r102: --window-size=WxH captures the native window pixels (16:9 evidence);
        // without it the historical 800x600 capture size is preserved bit-for-bit.
        var explicitWindow = WidescreenLayout.WindowSizeArg;
        if (explicitWindow.HasValue)
        {
            DisplayServer.WindowSetSize(explicitWindow.Value);
            GD.Print($"MENU capture window-size={explicitWindow.Value.X}x{explicitWindow.Value.Y}");
        }
        else
            DisplayServer.WindowSetSize(new Vector2I(800, 600));
        GD.Print($"MENU capture requested: {MenuAssets.ToAbsolutePath(ScreenshotPath ?? "<default>")} explicit={explicitWindow.HasValue}");
    }

    public static void Schedule(Node owner)
    {
        if (!Requested)
            return;
        CaptureAsync(owner);
    }

    private static async void CaptureAsync(Node owner)
    {
        try
        {
            await owner.ToSignal(owner.GetTree().CreateTimer(DelaySeconds), SceneTreeTimer.SignalName.Timeout);
            if (!GodotObject.IsInstanceValid(owner) || !owner.IsInsideTree())
                return;
            await owner.ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            if (!GodotObject.IsInstanceValid(owner) || !owner.IsInsideTree())
                return;
            var image = owner.GetViewport().GetTexture().GetImage();
            if (image == null)
            {
                GD.PrintErr("MENU SCREENSHOT failed: viewport image is null");
                owner.GetTree().Quit(1);
                return;
            }
            GD.Print($"MENU SCREENSHOT raw={image.GetWidth()}x{image.GetHeight()} " +
                     $"window={DisplayServer.WindowGetSize()} viewport={owner.GetViewport().GetVisibleRect().Size} " +
                     WidescreenLayout.DescribeState());
            var explicitWindow = WidescreenLayout.WindowSizeArg.HasValue;
            if (!explicitWindow && (image.GetWidth() != 800 || image.GetHeight() != 600))
                image.Resize(800, 600, Image.Interpolation.Bilinear);
            var path = MenuAssets.ToAbsolutePath(ScreenshotPath ?? "res://docs/evidence/menu_ui.png");
            var directory = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(directory))
                Directory.CreateDirectory(directory);
            var error = image.SavePng(path);
            GD.Print($"MENU SCREENSHOT path={path} size={image.GetWidth()}x{image.GetHeight()} error={error}");
            if (error != Error.Ok)
                GD.PrintErr($"MENU SCREENSHOT failed: {error}");
            if (!KeepOpen)
                owner.GetTree().Quit(error == Error.Ok ? 0 : 1);
        }
        catch (Exception exception)
        {
            GD.PrintErr($"MENU SCREENSHOT exception: {exception}");
            if (GodotObject.IsInstanceValid(owner) && owner.IsInsideTree())
                owner.GetTree().Quit(1);
        }
    }
}
