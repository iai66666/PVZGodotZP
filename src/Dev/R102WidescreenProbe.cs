using System;
using System.IO;
using System.Reflection;
using System.Threading.Tasks;
using Godot;
using PVZGodotZP.Core;
using PVZGodotZP.Level;
using PVZGodotZP.UI;
using PVZGodotZP.UI.Menus;

namespace PVZGodotZP.Dev;

/// <summary>
/// r102 real-window widescreen probe. Runs the real MainMenu.tscn / LevelScene.tscn as children
/// of this scene, pushes mouse events in LOGICAL viewport coordinates (the engine stretch maps
/// them to the offset 800x600 content root), toggles the new 16:9 Options row, and captures raw
/// viewport PNGs without any resize.
///   --case=menu    main-menu Options 5th row at 800x600 OFF -> toggle -> 1280x720 ON -> ...
///   --case=level   1-1 battle, pause Options, toggle ON/OFF, drag exclusion.
/// </summary>
public partial class R102WidescreenProbe : Node2D
{
    private const BindingFlags F = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;
    private string _out = "work/r102-widescreen/probe_out";
    private string _case = "menu";
    private int _checks;
    private int _failures;
    private Vector2 _mouse;
    private bool _leftHeld;

    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        foreach (var raw in OS.GetCmdlineUserArgs())
        {
            if (raw.StartsWith("--out=", StringComparison.Ordinal)) _out = raw[6..];
            else if (raw.StartsWith("--case=", StringComparison.Ordinal)) _case = raw[7..];
        }
        if (!Path.IsPathRooted(_out)) _out = Path.Combine(ProjectSettings.GlobalizePath("res://"), _out);
        _out = Path.GetFullPath(_out);
        Directory.CreateDirectory(_out);
        if (DisplayServer.GetName() == "headless")
        {
            GD.PrintErr("R102 ABORT: real window required");
            GetTree().Quit(2);
            return;
        }
        GD.Print($"R102 begin case={_case} out={_out} {WidescreenLayout.DescribeState()}");
        _ = RunAsync();
    }

    private void Check(string name, bool ok, string detail = "")
    {
        _checks++;
        if (!ok) _failures++;
        var line = $"R102 {(ok ? "PASS" : "FAIL")} {name}" + (detail.Length > 0 ? " | " + detail : "");
        GD.Print(line);
        if (!ok) GD.PrintErr(line);
    }

    private static object? Raw(object? target, string name) => target?.GetType().GetField(name, F)?.GetValue(target);
    private static object? Call(object target, string name, params object?[] args) =>
        (target.GetType().GetMethod(name, F) ?? throw new Exception("missing method " + name)).Invoke(target, args);
    private static void SetRaw(object target, string name, object? value) =>
        (target.GetType().GetField(name, F) ?? throw new Exception("missing field " + name)).SetValue(target, value);
    private static bool Near(Vector2 a, Vector2 b, float eps = 0.01f) => MathF.Abs(a.X - b.X) <= eps && MathF.Abs(a.Y - b.Y) <= eps;

    private async Task NextFrame() => await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    private async Task Frames(int n) { for (var i = 0; i < n; i++) await NextFrame(); }

    private async Task<bool> WaitUntil(Func<bool> condition, int maxFrames = 4000)
    {
        for (var i = 0; i < maxFrames; i++)
        {
            if (condition()) return true;
            await NextFrame();
        }
        return false;
    }

    private void PushMotion(Vector2 point)
    {
        GetViewport().PushInput(new InputEventMouseMotion
        {
            Position = point, GlobalPosition = point, Relative = point - _mouse,
            ButtonMask = _leftHeld ? MouseButtonMask.Left : 0,
        }, true);
        _mouse = point;
    }

    private async Task PressAsync(Vector2 point)
    {
        PushMotion(point);
        await NextFrame();
        _leftHeld = true;
        GetViewport().PushInput(new InputEventMouseButton
        {
            Position = point, GlobalPosition = point, ButtonIndex = MouseButton.Left,
            Pressed = true, ButtonMask = MouseButtonMask.Left,
        }, true);
        await NextFrame();
    }

    private async Task MoveHeldAsync(Vector2 point)
    {
        PushMotion(point);
        await NextFrame();
    }

    private async Task ReleaseAsync()
    {
        var point = _mouse;
        _leftHeld = false;
        GetViewport().PushInput(new InputEventMouseButton
        {
            Position = point, GlobalPosition = point, ButtonIndex = MouseButton.Left,
            Pressed = false, ButtonMask = 0,
        }, true);
        await NextFrame();
    }

    private async Task ClickAsync(Vector2 point)
    {
        await PressAsync(point);
        await ReleaseAsync();
        await Frames(2);
    }

    private async Task<Image?> Shot(string name)
    {
        await Frames(1);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        var image = GetViewport().GetTexture()?.GetImage();
        if (image == null) { Check("shot " + name, false, "null image"); return null; }
        var path = Path.Combine(_out, name + ".png");
        var error = image.SavePng(path);
        GD.Print($"R102 SHOT {name}.png err={error} raw={image.GetWidth()}x{image.GetHeight()} {WidescreenLayout.DescribeState()}");
        return image;
    }

    private static string ConfigText()
    {
        var path = ProjectSettings.GlobalizePath("user://menu_settings.cfg");
        return File.Exists(path) ? File.ReadAllText(path) : "<missing>";
    }

    private async Task RunAsync()
    {
        try
        {
            if (_case == "menu") await RunMenuAsync();
            else if (_case == "level") await RunLevelAsync();
            else Check("known case", false, _case);
        }
        catch (Exception exception)
        {
            Check("unhandled exception", false, exception.ToString());
        }
        GD.Print($"R102 SUMMARY case={_case} checks={_checks} failures={_failures}");
        await Frames(2);
        GetTree().Quit(_failures == 0 ? 0 : 1);
    }

    // ------------------------------------------------------------------ main menu Options 5th row
    private async Task RunMenuAsync()
    {
        var startWindow = DisplayServer.WindowGetSize();
        var startOff = !MenuSettings.Widescreen16x9;
        var startup = GetNodeOrNull("/root/StartupTransition");
        var startupFade = startup != null ? Raw(startup, "_fade") as ColorRect : null;
        GD.Print($"R102 MENU start window={startWindow} off={startOff} visible={GetViewport().GetVisibleRect().Size} {WidescreenLayout.DescribeState()}");

        var menu = GD.Load<PackedScene>("res://src/Scenes/MainMenu.tscn")?.Instantiate<SelectorMenuScreen>()
                   ?? throw new Exception("MainMenu.tscn missing");
        AddChild(menu);
        var idle = await WaitUntil(() => Raw(menu, "_phase")?.ToString() == "Idle", 5000);
        Check("menu reaches Idle", idle, $"phase={Raw(menu, "_phase")}");
        await Frames(3);

        var offVisible = GetViewport().GetVisibleRect().Size;
        if (startOff)
        {
            Check("OFF: fixed 800x600 content root at (0,0) with ClipContents",
                Near(menu.Position, Vector2.Zero) && Near(menu.Size, new Vector2(800f, 600f)) && menu.ClipContents,
                $"pos={menu.Position} size={menu.Size} clip={menu.ClipContents}");
            Check("OFF: keep aspect => visible logical 800x600", Near(offVisible, new Vector2(800f, 600f)), $"visible={offVisible}");
            Check("StartupTransition fade rect equals the physical 800x600 window",
                startupFade != null && Near(startupFade.Size, new Vector2(800f, 600f)), $"fade={(startupFade != null ? startupFade.Size.ToString() : "null")}");
        }

        Call(menu, "OpenOptions");
        await Frames(4);
        var options = Raw(menu, "_options") as OptionsOverlay;
        Check("main-menu OptionsOverlay opened", options != null && GodotObject.IsInstanceValid(options));
        if (options == null) return;
        await Shot("menu_options_start");

        var center = new Vector2(494f, 346f);   // 16:9 checkbox rect (471,324,46,45)
        var offsetBefore = endOffset(options);

        // --- old 3D checkbox still works (its rect unchanged)
        var accelBefore = MenuSettings.Acceleration3D;
        await ClickAsync(center + new Vector2(0f, -83f)); // Accel center (494,263)
        Check("3D Acceleration row still toggles", MenuSettings.Acceleration3D == !accelBefore, $"accel={MenuSettings.Acceleration3D}");
        await ClickAsync(center + new Vector2(0f, -83f));
        Check("3D Acceleration toggles back", MenuSettings.Acceleration3D == accelBefore);

        if (!startOff)
        {
            // Already ON from config (e.g. --resolution 1280x720): verify layout and toggling both ways.
            Check("ON from config: expand visible 1066x600 offset 133,0",
                Near(GetViewport().GetVisibleRect().Size, new Vector2(1066f, 600f)) && Near(menu.Position, new Vector2(133f, 0f)),
                $"visible={GetViewport().GetVisibleRect().Size} pos={menu.Position} {WidescreenLayout.DescribeState()}");
            await ClickAsync(new Vector2(133f, 0f) + center);
            await Frames(4);
            Check("click 16:9 ON->OFF: visible back to 800x600 at offset 0, window stays",
                !MenuSettings.Widescreen16x9 && Near(GetViewport().GetVisibleRect().Size, new Vector2(800f, 600f)) &&
                Near(menu.Position, Vector2.Zero) && DisplayServer.WindowGetSize() == startWindow,
                $"{WidescreenLayout.DescribeState()} window={DisplayServer.WindowGetSize()}");
            await Shot("menu_options_off_after_toggle");
            // Toggle back ON for the drag tests below.
            await ClickAsync(center);
            await Frames(4);
            Check("click 16:9 OFF->ON at 1280x720: visible 1066x600 offset 133",
                MenuSettings.Widescreen16x9 && Near(GetViewport().GetVisibleRect().Size, new Vector2(1066f, 600f)) && Near(menu.Position, new Vector2(133f, 0f)),
                $"{WidescreenLayout.DescribeState()}");
        }
        else
        {
            // --- press the new 5th row: toggles immediately, grows the 4:3 window, never drags
            await PressAsync(center);
            await Frames(5);
            var grew = DisplayServer.WindowGetSize() == new Vector2I(1280, 720);
            var visibleOn = GetViewport().GetVisibleRect().Size;
            Check("click 16:9 ON: setting persisted true and applied immediately", MenuSettings.Widescreen16x9, $"config=\n{ConfigText()}");
            Check("click 16:9 ON in 800x600 window: grew to 1280x720", grew, $"window={DisplayServer.WindowGetSize()}");
            Check("ON visible logical = 1066x600, content root at (133,0) 800x600",
                Near(visibleOn, new Vector2(1066f, 600f)) && Near(menu.Position, new Vector2(133f, 0f)) && Near(menu.Size, new Vector2(800f, 600f)),
                $"visible={visibleOn} pos={menu.Position} size={menu.Size}");
            Check("StartupTransition fade covers the full physical 1280x720 window (CanvasLayer not stretched)",
                startupFade != null && Near(startupFade.Size, new Vector2(1280f, 720f)), $"fade={(startupFade != null ? startupFade.Size.ToString() : "null")} window={DisplayServer.WindowGetSize()}");
            Check("16:9 press did not start DialogDrag and dialog is still open",
                GodotObject.IsInstanceValid(options) && Near(options.DialogDragOffset, offsetBefore) && !options.DialogDragging,
                $"offset={options.DialogDragOffset} dragging={options.DialogDragging}");
            await Shot("menu_options_on_1280x720");

            // moving while the press is held must not drag either
            await MoveHeldAsync(center + new Vector2(40f, 20f));
            Check("move held after 16:9 press does not drag dialog", Near(options.DialogDragOffset, Vector2.Zero) && !options.DialogDragging);
            await ReleaseAsync();
            Check("release after 16:9 press leaves dialog open / offset zero",
                GodotObject.IsInstanceValid(options) && Near(options.DialogDragOffset, Vector2.Zero));

            await Shot("menu_options_on_after_release");

            // --- click ON->OFF using the offset logical coordinate: 800x600 content returns, window stays
            await ClickAsync(new Vector2(133f, 0f) + center);
            await Frames(5);
            Check("click 16:9 ON->OFF: false, visible 800x600, root (0,0); window 1280x720 stays",
                !MenuSettings.Widescreen16x9 && Near(GetViewport().GetVisibleRect().Size, new Vector2(800f, 600f)) &&
                Near(menu.Position, Vector2.Zero) && DisplayServer.WindowGetSize() == new Vector2I(1280, 720) &&
                GodotObject.IsInstanceValid(options) && Near(options.DialogDragOffset, Vector2.Zero),
                $"{WidescreenLayout.DescribeState()}");
            await Shot("menu_options_off_after_toggle");

            // --- OFF at 1280x720: old unshifted center must hit again (visible is 800x600 again) => ON
            await ClickAsync(center);
            await Frames(5);
            Check("click 16:9 OFF->ON at 1280x720: true, visible 1066x600, root (133,0)",
                MenuSettings.Widescreen16x9 && Near(GetViewport().GetVisibleRect().Size, new Vector2(1066f, 600f)) &&
                Near(menu.Position, new Vector2(133f, 0f)),
                $"{WidescreenLayout.DescribeState()}");
        }

        // --- dragging the dialog in wide mode uses local (offset-free) 800x600 coordinates
        var menuOffset = new Vector2(133f, 0f);
        await PressAsync(menuOffset + new Vector2(260f, 80f));
        await MoveHeldAsync(menuOffset + new Vector2(320f, 110f));
        Check("dragging dialog title in wide mode moves by local (60,30)", options.DialogDragging && Near(options.DialogDragOffset, new Vector2(60f, 30f)),
            $"offset={options.DialogDragOffset} dragging={options.DialogDragging}");
        await ReleaseAsync();
        await Shot("menu_options_on_dragged_1280x720");
        Check("no extra offset from root (133,0) after release", Near(options.DialogDragOffset, new Vector2(60f, 30f)));

        // --- clicked checkbox at shifted position still maps to the same local 800x600 rect
        await ClickAsync(menuOffset + options.DialogDragOffset + center);
        await Frames(4);
        Check("shifted (root+dialog drag) 16:9 click toggles ON->OFF",
            !MenuSettings.Widescreen16x9 && GodotObject.IsInstanceValid(options) && Near(options.DialogDragOffset, new Vector2(60f, 30f)),
            $"wide={MenuSettings.Widescreen16x9} offset={(GodotObject.IsInstanceValid(options) ? options.DialogDragOffset : new Vector2(-1,-1))}");
        await Shot("menu_options_off_dragged_1280x720");

        var cfg = ConfigText();
        Check("menu_settings.cfg persists video/widescreen16x9 and keeps acceleration3d/fullscreen",
            cfg.Contains("widescreen16x9=false", StringComparison.OrdinalIgnoreCase) &&
            cfg.Contains("acceleration3d=", StringComparison.OrdinalIgnoreCase) &&
            cfg.Contains("fullscreen=", StringComparison.OrdinalIgnoreCase), cfg.Replace("\n", " "));
    }

    private static Vector2 endOffset(OptionsOverlay options) => options.DialogDragOffset;

    // ------------------------------------------------------------------ in-level pause Options 5th row
    private async Task RunLevelAsync()
    {
        var startWindow = DisplayServer.WindowGetSize();
        var startOff = !MenuSettings.Widescreen16x9;
        GD.Print($"R102 LEVEL start window={startWindow} off={startOff} visible={GetViewport().GetVisibleRect().Size} {WidescreenLayout.DescribeState()}");
        // Ensure our probe argument parsing doesn't treat --screenshot etc.: probe is run without MenuCapture args.
        var level = GD.Load<PackedScene>("res://src/Scenes/LevelScene.tscn")?.Instantiate<LevelScene>()
                    ?? throw new Exception("LevelScene.tscn missing");
        SetRaw(level, "_levelId", "1-1");
        SetRaw(level, "_seed", 12345u);
        AddChild(level);
        var battle = await WaitUntil(() =>
        {
            var rt = Raw(level, "_runtime");
            return rt != null && rt.GetType().GetProperty("Phase")?.GetValue(rt)?.ToString() == "Battle";
        }, 6000);
        Check("1-1 reaches Battle", battle, $"phase={Raw(Raw(level, "_runtime"), "Phase")}");
        await Frames(8);

        if (startOff)
        {
            Check("OFF: LevelScene root at (0,0) 800x600 clip", Near(level.Position, Vector2.Zero) &&
                Near(level.Size, new Vector2(800f, 600f)) && level.ClipContents, $"pos={level.Position} size={level.Size}");
        }
        await Shot("level_battle_start");

        Call(level, "SetPaused", true, false);
        await Frames(4);
        Check("paused Options panel opened (paused, no pause dialog)", (bool)(Raw(level, "_paused") ?? false) && !(bool)(Raw(level, "_pauseDialog") ?? false));
        await Shot("level_pause_options_start");

        var center = new Vector2(494f, 319f); // OptionsWidescreenCheckRect center: (471,303,46,32)
        var rootOffset = WidescreenLayout.ContentOffset(GetViewport().GetVisibleRect().Size);
        Check("root offset matches layout helper", Near(level.Position, rootOffset), $"root={level.Position} helper={rootOffset}");

        // old 3D row still works: center (494, 248)
        var accelBefore = MenuSettings.Acceleration3D;
        await ClickAsync(rootOffset + new Vector2(494f, 248f));
        Check("in-level 3D Acceleration still toggles", MenuSettings.Acceleration3D == !accelBefore);
        await ClickAsync(rootOffset + new Vector2(494f, 248f));
        Check("in-level 3D Acceleration toggles back", MenuSettings.Acceleration3D == accelBefore);

        if (startOff)
        {
            await PressAsync(rootOffset + center);
            await Frames(6);
            Check("in-level 16:9 press: true + applied", MenuSettings.Widescreen16x9, ConfigText().Replace("\n", " "));
            Check("in-level toggle grew 800x600 -> 1280x720", DisplayServer.WindowGetSize() == new Vector2I(1280, 720),
                $"window={DisplayServer.WindowGetSize()}");
            Check("in-level ON: visible 1066x600; root at (133,0); still paused",
                Near(GetViewport().GetVisibleRect().Size, new Vector2(1066f, 600f)) && Near(level.Position, new Vector2(133f, 0f)) &&
                (bool)(Raw(level, "_paused") ?? false),
                $"visible={GetViewport().GetVisibleRect().Size} pos={level.Position}");
            Check("in-level 16:9 press is excluded from DialogDrag", Near(level.PauseOptionsDragOffset, Vector2.Zero) && !level.PauseOptionsDragging, $"offset={level.PauseOptionsDragOffset} dragging={level.PauseOptionsDragging}");
            await Shot("level_pause_options_on_1280x720");
            await MoveHeldAsync(rootOffset + center + new Vector2(40f, 20f));
            Check("move held after in-level 16:9 press does not drag the Options panel",
                Near(level.PauseOptionsDragOffset, Vector2.Zero) && !level.PauseOptionsDragging, $"offset={level.PauseOptionsDragOffset}");
            await ReleaseAsync();
            await Frames(2);
            Check("release leaves paused Options open at zero offset", (bool)(Raw(level, "_paused") ?? false) && Near(level.PauseOptionsDragOffset, Vector2.Zero));

            // ON -> OFF via shifted logical coordinate; window 1280x720 stays, content returns centered 4:3
            await ClickAsync(new Vector2(133f, 0f) + center);
            await Frames(5);
            Check("in-level click 16:9 ON->OFF: false, visible 800x600, root (0,0), window 1280x720 stays, still paused",
                !MenuSettings.Widescreen16x9 && Near(GetViewport().GetVisibleRect().Size, new Vector2(800f, 600f)) &&
                Near(level.Position, Vector2.Zero) && DisplayServer.WindowGetSize() == new Vector2I(1280, 720) &&
                (bool)(Raw(level, "_paused") ?? false),
                $"{WidescreenLayout.DescribeState()}");
            await Shot("level_pause_options_off_after_toggle");

            // OFF -> ON again (already 16:9 window) then drag the Options panel; the offset stays local.
            await ClickAsync(center);
            await Frames(5);
            Check("in-level click 16:9 OFF->ON at 1280x720: true, visible 1066x600, root (133,0)",
                MenuSettings.Widescreen16x9 && Near(level.Position, new Vector2(133f, 0f)));
        }
        else
        {
            Check("in-level ON from config: visible 1066x600, root (133,0)",
                Near(GetViewport().GetVisibleRect().Size, new Vector2(1066f, 600f)) && Near(level.Position, new Vector2(133f, 0f)),
                $"{WidescreenLayout.DescribeState()}");
            await Shot("level_pause_options_on_1280x720_config");
        }

        // Recompute the root offset after the toggle sequence (133,0 when ON).
        rootOffset = WidescreenLayout.ContentOffset(GetViewport().GetVisibleRect().Size);
        Check("level root is at the current layout offset before drag", Near(level.Position, rootOffset), $"root={level.Position} offset={rootOffset}");
        await PressAsync(rootOffset + new Vector2(260f, 80f));
        await MoveHeldAsync(rootOffset + new Vector2(320f, 110f));
        Check("in-level wide drag: panel drags by local (60,30)", level.PauseOptionsDragging && Near(level.PauseOptionsDragOffset, new Vector2(60f, 30f)),
            $"offset={level.PauseOptionsDragOffset} dragging={level.PauseOptionsDragging}");
        await ReleaseAsync();
        await Shot("level_pause_options_on_dragged_1280x720");

        await ClickAsync(rootOffset + level.PauseOptionsDragOffset + center);
        await Frames(4);
        Check("shifted 16:9 checkbox local hit maps correctly in-level", !MenuSettings.Widescreen16x9 &&
            Near(level.PauseOptionsDragOffset, new Vector2(60f, 30f)) && (bool)(Raw(level, "_paused") ?? false),
            $"wide={MenuSettings.Widescreen16x9} offset={level.PauseOptionsDragOffset}");

        // No side-band click: push a click at logical (30,300) far outside the 800x600 root; state stays as is.
        var pausedBefore = (bool)(Raw(level, "_paused") ?? false);
        var wideBefore = MenuSettings.Widescreen16x9;
        await ClickAsync(new Vector2(30f, 300f));
        Check("side band click does nothing to the level state", pausedBefore == (bool)(Raw(level, "_paused") ?? false) && wideBefore == MenuSettings.Widescreen16x9);
    }
}
