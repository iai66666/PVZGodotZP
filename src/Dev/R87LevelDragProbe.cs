using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Threading.Tasks;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.Level;
using PVZGodotZP.UI.Menus;

namespace PVZGodotZP.Dev;

/// <summary>
/// r87-dialogs real-window probe for the self-drawn LevelScene dialogs:
/// ESC Options / Restart? / Leave Game?, GAME PAUSED (frame+text+Zombie_paper), Continue Game?,
/// its nested Restart confirmation, Game Over (dialog + fixed MAIN MENU), and Dave's upsell.
/// Uses real LevelScene + LevelRuntime, Viewport.PushInput mouse press/move/release and 800x600 PNGs.
/// </summary>
public partial class R87LevelDragProbe : Control
{
    private const BindingFlags F = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;
    private string _out = "work/r87-dialogs/out/level";
    private int _checks;
    private int _failures;
    private int _profileSeq;
    private GameData _data = null!;
    private Vector2 _mouse;
    private bool _leftHeld;

    private sealed class Rig
    {
        public LevelScene Level = null!;
        public LevelRuntime Rt = null!;
        public string ProfilePath = "";
    }

    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        Position = Vector2.Zero;
        Size = new Vector2(800f, 600f);
        MouseFilter = MouseFilterEnum.Ignore;
        foreach (var raw in OS.GetCmdlineUserArgs())
            if (raw.StartsWith("--out=", StringComparison.Ordinal)) _out = raw[6..];
        if (!Path.IsPathRooted(_out)) _out = Path.Combine(ProjectSettings.GlobalizePath("res://"), _out);
        _out = Path.GetFullPath(_out);
        Directory.CreateDirectory(_out);
        if (DisplayServer.GetName() == "headless")
        {
            GD.PrintErr("R87LEVEL ABORT: real window required");
            GetTree().Quit(2);
            return;
        }
        DisplayServer.WindowSetMode(DisplayServer.WindowMode.Windowed);
        DisplayServer.WindowSetSize(new Vector2I(800, 600));
        _data = GameDataLoader.LoadEmbedded();
        GD.Print($"R87LEVEL begin display={DisplayServer.GetName()} window={DisplayServer.WindowGetSize()} out={_out}");
        _ = RunAsync();
    }

    private void Check(string name, bool ok, string detail = "")
    {
        _checks++;
        if (!ok) _failures++;
        var line = $"R87LEVEL {(ok ? "PASS" : "FAIL")} {name}" + (detail.Length > 0 ? " | " + detail : "");
        GD.Print(line);
        if (!ok) GD.PrintErr(line);
    }

    private static object? Raw(object? target, string name) => target?.GetType().GetField(name, F)?.GetValue(target);
    private static void SetRaw(object target, string name, object? value) =>
        (target.GetType().GetField(name, F) ?? throw new Exception("missing field " + name)).SetValue(target, value);
    private static object? Call(object target, string name, params object?[] args) =>
        (target.GetType().GetMethod(name, F) ?? throw new Exception("missing method " + name)).Invoke(target, args);
    private static bool Flag(object target, string name) => (bool)(Raw(target, name) ?? false);
    private static Rect2 Rect(string name) => (Rect2)(typeof(LevelScene).GetField(name, F)?.GetValue(null) ?? throw new Exception("missing rect " + name));
    private static Vector2 Vec(string name) => (Vector2)(typeof(LevelScene).GetField(name, F)?.GetValue(null) ?? throw new Exception("missing vec " + name));
    private static bool Near(Vector2 a, Vector2 b, float eps = 0.01f) => MathF.Abs(a.X - b.X) <= eps && MathF.Abs(a.Y - b.Y) <= eps;

    private async Task NextFrame() => await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    private async Task Frames(int n) { for (var i = 0; i < n; i++) await NextFrame(); }

    private void MoveMouse(Vector2 point)
    {
        GetViewport().PushInput(new InputEventMouseMotion
        {
            Position = point, GlobalPosition = point, Relative = point - _mouse,
            ButtonMask = _leftHeld ? MouseButtonMask.Left : 0,
        }, true);
        _mouse = point;
    }

    /// <summary>Real OS pointer movement (R52 pattern): synthetic PushInput does not update GetLocalMousePosition().</summary>
    private async Task<bool> WarpRealAsync(LevelScene level, Vector2 point)
    {
        Input.WarpMouse(point);
        for (var i = 0; i < 24; i++)
        {
            await NextFrame();
            if (level.GetLocalMousePosition().DistanceTo(point) <= 1.5f)
                return true;
        }
        return false;
    }

    private async Task PressAsync(Vector2 point)
    {
        MoveMouse(point);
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
        MoveMouse(point);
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

    private async Task DragAsync(Vector2 from, Vector2 to)
    {
        await PressAsync(from);
        await MoveHeldAsync(to);
        await ReleaseAsync();
    }

    private async Task ClickAsync(Vector2 point)
    {
        await PressAsync(point);
        await ReleaseAsync();
    }

    private async Task<Image?> Shot(string name)
    {
        await Frames(1);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        var image = GetViewport().GetTexture()?.GetImage();
        if (image == null) { Check("shot " + name, false, "null image"); return null; }
        if (image.GetFormat() != Image.Format.Rgba8) image.Convert(Image.Format.Rgba8);
        if (image.GetWidth() != 800 || image.GetHeight() != 600)
            image.Resize(800, 600, Image.Interpolation.Bilinear);
        var path = Path.Combine(_out, name + ".png");
        var error = image.SavePng(path);
        GD.Print($"R87LEVEL SHOT {name}.png err={error}");
        return image;
    }

    private static int Diff(Image? a, Image? b, Rect2I? roi = null)
    {
        if (a == null || b == null) return -1;
        if (a.GetFormat() != Image.Format.Rgba8) a.Convert(Image.Format.Rgba8);
        if (b.GetFormat() != Image.Format.Rgba8) b.Convert(Image.Format.Rgba8);
        if (a.GetWidth() != b.GetWidth() || a.GetHeight() != b.GetHeight()) return -1;
        var w = a.GetWidth(); var h = a.GetHeight();
        var r = roi ?? new Rect2I(0, 0, w, h);
        var ad = a.GetData(); var bd = b.GetData();
        var count = 0;
        for (var y = Math.Max(0, r.Position.Y); y < Math.Min(h, r.End.Y); y++)
        for (var x = Math.Max(0, r.Position.X); x < Math.Min(w, r.End.X); x++)
        {
            var i = (y * w + x) * 4;
            if (ad[i] != bd[i] || ad[i + 1] != bd[i + 1] || ad[i + 2] != bd[i + 2] || ad[i + 3] != bd[i + 3]) count++;
        }
        return count;
    }

    // ------------------------------------------------------------------ boot
    private string Profile(string name, int level, bool adventureFinished = false, int purchases = 0, int coins = 0, int declines = 0)
    {
        var unlocks = _data.Plants.Select(p => p.Id).ToList();
        unlocks.Add("SHOVEL");
        var payload = new Dictionary<string, object?>
        {
            ["Name"] = "R87Level", ["Language"] = "en", ["Level"] = level,
            ["Unlocks"] = unlocks.Distinct().ToList(), ["AdventureFinished"] = adventureFinished,
            ["Purchases"] = purchases, ["Coins"] = coins, ["CoinsEarnedTotal"] = coins,
            ["DidntPurchasePacketUpgrade"] = declines, ["UseSeq"] = 1,
        };
        var dir = Path.Combine(_out, "profiles"); Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, name + "-" + (++_profileSeq) + ".json");
        File.WriteAllText(path, JsonSerializer.Serialize(payload));
        return path;
    }

    private async Task<Rig> Boot(string levelId, string profilePath)
    {
        OS.SetEnvironment("PVZ_PROFILE_PATH", profilePath);
        Engine.TimeScale = 0; GetTree().Paused = false;
        var packed = GD.Load<PackedScene>("res://src/Scenes/LevelScene.tscn") ?? throw new Exception("missing LevelScene.tscn");
        var level = packed.Instantiate<LevelScene>();
        SetRaw(level, "_levelId", levelId);
        AddChild(level);
        await Frames(3);
        var rt = (LevelRuntime)(Raw(level, "_runtime") ?? throw new Exception("runtime missing for " + levelId));
        return new Rig { Level = level, Rt = rt, ProfilePath = profilePath };
    }

    private async Task Dispose(Rig rig)
    {
        rig.Level.QueueFree();
        GetTree().Paused = false;
        await Frames(4);
    }

    private static void StepToBattle(Rig rig, int max = 400000)
    {
        var guard = 0;
        while (rig.Rt.Phase != LevelPhase.Battle && guard++ < max)
        {
            if (rig.Rt.Phase == LevelPhase.Chooser)
            {
                var picks = rig.Rt.ChooserPoolSeedIds.Take(Math.Max(1, rig.Rt.ChooserRequiredCount)).ToArray();
                if (picks.Length == 0) picks = rig.Rt.ChooserPoolSeedIds.ToArray();
                rig.Rt.ConfirmChooser(picks);
            }
            rig.Rt.Step();
        }
    }

    private static void StepTo(Rig rig, int tick, int max = 200000)
    {
        var guard = 0;
        while (rig.Rt.TimelineTick < tick && guard++ < max && rig.Rt.Phase == LevelPhase.Intro) rig.Rt.Step();
    }

    // ------------------------------------------------------------------ ESC pause Options / confirms
    private async Task RunPauseMenusAsync(Rig rig)
    {
        var level = rig.Level;
        Call(level, "SetPaused", true, false);
        await Frames(3);
        Check("Pause Options: opens with paused=true dialog=false offsets zero",
            Flag(level, "_paused") && !Flag(level, "_pauseDialog") && GetTree().Paused &&
            level.PauseOptionsDragOffset == Vector2.Zero && level.PauseRestartDragOffset == Vector2.Zero &&
            level.LeaveGameDragOffset == Vector2.Zero, $"paused={Flag(level, "_paused")} tree={GetTree().Paused}");
        var before = await Shot("pause_options_before");
        await PressAsync(new Vector2(260, 80));
        await MoveHeldAsync(new Vector2(320, 110));
        Check("Pause Options: title/background press-move drags live by (60,30)",
            level.PauseOptionsDragging && level.PauseOptionsDragOffset == new Vector2(60, 30) && Flag(level, "_paused"),
            $"dragging={level.PauseOptionsDragging} offset={level.PauseOptionsDragOffset}");
        var during = await Shot("pause_options_dragging");
        await ReleaseAsync();
        await Frames(2);
        Check("Pause Options: release keeps offset (60,30) and remains paused",
            !level.PauseOptionsDragging && level.PauseOptionsDragOffset == new Vector2(60, 30) && Flag(level, "_paused") && GetTree().Paused);
        var after = await Shot("pause_options_after");
        var diff = Diff(before, after);
        Check("Pause Options: real screen pixels changed after drag", diff > 5000, $"changedPixels={diff}");

        var accel = Rect("OptionsAccelerationCheckRect");
        var accelBefore = MenuSettings.Acceleration3D;
        await ClickAsync(accel.GetCenter() + level.PauseOptionsDragOffset);
        await Frames(2);
        Check("Pause Options: shifted 3D checkbox toggles after drag",
            MenuSettings.Acceleration3D == !accelBefore && level.PauseOptionsDragOffset == new Vector2(60, 30) && Flag(level, "_paused"),
            $"accel={MenuSettings.Acceleration3D} offset={level.PauseOptionsDragOffset}");
        await ClickAsync(accel.GetCenter() + level.PauseOptionsDragOffset);
        await Frames(2);
        Check("Pause Options: shifted checkbox toggles back", MenuSettings.Acceleration3D == accelBefore);

        // Restart Level? confirmation opens from the shifted Options button; it is a separate top dialog.
        await ClickAsync(Rect("PauseRestartRect").GetCenter() + level.PauseOptionsDragOffset);
        await Frames(3);
        Check("Pause Options: shifted RESTART opens confirmation; Options offset retained, confirm starts zero",
            Flag(level, "_confirmRestart") && Flag(level, "_paused") && level.PauseOptionsDragOffset == new Vector2(60, 30) &&
            level.PauseRestartDragOffset == Vector2.Zero,
            $"confirm={Flag(level, "_confirmRestart")} options={level.PauseOptionsDragOffset} confirmOffset={level.PauseRestartDragOffset}");
        var restartBefore = await Shot("pause_restart_before");

        await PressAsync(new Vector2(399, 230));
        await MoveHeldAsync(new Vector2(429, 250));
        Check("Restart confirm: title/background drag live offset (30,20); Options stays (60,30)",
            level.PauseOptionsDragOffset == new Vector2(60, 30) && level.PauseRestartDragOffset == new Vector2(30, 20) && Flag(level, "_confirmRestart"),
            $"options={level.PauseOptionsDragOffset} restart={level.PauseRestartDragOffset}");
        await ReleaseAsync();
        await Frames(2);
        Check("Restart confirm: release keeps offset (30,20)", level.PauseRestartDragOffset == new Vector2(30, 20) && Flag(level, "_confirmRestart"));
        var restartAfter = await Shot("pause_restart_after");
        var restartDiff = Diff(restartBefore, restartAfter);
        Check("Restart confirm: real screen pixels changed after drag", restartDiff > 2000, $"changedPixels={restartDiff}");

        await ClickAsync(Rect("ConfirmRestartNoRect").GetCenter() + level.PauseRestartDragOffset);
        await Frames(3);
        Check("Restart confirm: shifted CANCEL returns to Options, preserving its offset",
            !Flag(level, "_confirmRestart") && Flag(level, "_paused") && level.PauseOptionsDragOffset == new Vector2(60, 30),
            $"confirm={Flag(level, "_confirmRestart")} options={level.PauseOptionsDragOffset}");

        await ClickAsync(Rect("PauseRestartRect").GetCenter() + level.PauseOptionsDragOffset);
        await Frames(3);
        Check("Restart confirm: reopening resets the new confirmation to offset zero",
            Flag(level, "_confirmRestart") && level.PauseRestartDragOffset == Vector2.Zero && level.PauseOptionsDragOffset == new Vector2(60, 30),
            $"confirmOffset={level.PauseRestartDragOffset}");
        await ClickAsync(Rect("ConfirmRestartNoRect").GetCenter());
        await Frames(3);
        Check("Restart confirm: fresh un-dragged CANCEL closes confirmation", !Flag(level, "_confirmRestart") && Flag(level, "_paused"));

        // Leave Game? confirm from shifted Options MAIN MENU button.
        await ClickAsync(Rect("PauseMainMenuRect").GetCenter() + level.PauseOptionsDragOffset);
        await Frames(3);
        Check("Leave Game: shifted MAIN MENU opens confirmation; Options offset retained, Leave starts zero",
            Flag(level, "_confirmLeaveGame") && level.PauseOptionsDragOffset == new Vector2(60, 30) && level.LeaveGameDragOffset == Vector2.Zero,
            $"leave={Flag(level, "_confirmLeaveGame")} options={level.PauseOptionsDragOffset} leaveOffset={level.LeaveGameDragOffset}");
        var leaveBefore = await Shot("pause_leave_before");

        await PressAsync(new Vector2(399, 230));
        await MoveHeldAsync(new Vector2(369, 250));
        Check("Leave Game: title/background drag live offset (-30,20); Options stays (60,30)",
            level.PauseOptionsDragOffset == new Vector2(60, 30) && level.LeaveGameDragOffset == new Vector2(-30, 20) && Flag(level, "_confirmLeaveGame"),
            $"options={level.PauseOptionsDragOffset} leave={level.LeaveGameDragOffset}");
        await ReleaseAsync();
        await Frames(2);
        Check("Leave Game: release keeps offset (-30,20)", level.LeaveGameDragOffset == new Vector2(-30, 20) && Flag(level, "_confirmLeaveGame"));
        var leaveAfter = await Shot("pause_leave_after");
        var leaveDiff = Diff(leaveBefore, leaveAfter);
        Check("Leave Game: real screen pixels changed after drag", leaveDiff > 2000, $"changedPixels={leaveDiff}");

        await ClickAsync(Rect("LeaveGameNoRect").GetCenter() + level.LeaveGameDragOffset);
        await Frames(3);
        Check("Leave Game: shifted CANCEL keeps paused, closes confirmation and resets its offset; Options stays (60,30)",
            !Flag(level, "_confirmLeaveGame") && Flag(level, "_paused") && level.LeaveGameDragOffset == Vector2.Zero &&
            level.PauseOptionsDragOffset == new Vector2(60, 30),
            $"leave={Flag(level, "_confirmLeaveGame")} leaveOffset={level.LeaveGameDragOffset} options={level.PauseOptionsDragOffset}");

        await ClickAsync(Rect("PauseMainMenuRect").GetCenter() + level.PauseOptionsDragOffset);
        await Frames(3);
        Check("Leave Game: reopening resets confirmation to zero", Flag(level, "_confirmLeaveGame") &&
            level.LeaveGameDragOffset == Vector2.Zero && level.PauseOptionsDragOffset == new Vector2(60, 30));
        await ClickAsync(Rect("LeaveGameNoRect").GetCenter());
        await Frames(3);
        Check("Leave Game: fresh un-dragged CANCEL closes confirmation", !Flag(level, "_confirmLeaveGame") && Flag(level, "_paused"));

        await ClickAsync(Rect("PauseBackToGameRect").GetCenter() + level.PauseOptionsDragOffset);
        await Frames(3);
        Check("Pause Options: shifted Back To Game closes pause and resets all offsets",
            !Flag(level, "_paused") && !GetTree().Paused && level.PauseOptionsDragOffset == Vector2.Zero,
            $"paused={Flag(level, "_paused")} offset={level.PauseOptionsDragOffset}");

        Call(level, "SetPaused", true, false);
        await Frames(3);
        Check("Pause Options: reopened dialog starts at default offset zero (no accumulation)",
            Flag(level, "_paused") && level.PauseOptionsDragOffset == Vector2.Zero);
        Call(level, "SetPaused", false, false);
        await Frames(2);
        Check("Pause Options: close resets offsets", !Flag(level, "_paused") && level.PauseOptionsDragOffset == Vector2.Zero);
    }

    // ------------------------------------------------------------------ GAME PAUSED (Space) dialog
    private async Task RunGamePausedAsync(Rig rig)
    {
        var level = rig.Level;
        var zombie = (Node2D?)Raw(level, "_pauseDialogZombie");
        var origin = Vec("PauseDialogZombieOrigin");
        Call(level, "SetPaused", true, true);
        await Frames(3);
        Check("GAME PAUSED: opens with paused dialog, zero offset, Zombie_paper at default origin",
            Flag(level, "_paused") && Flag(level, "_pauseDialog") && level.PauseGamePausedDragOffset == Vector2.Zero &&
            zombie != null && Near(zombie.Position, origin),
            $"dialog={Flag(level, "_pauseDialog")} offset={level.PauseGamePausedDragOffset} zombie={(zombie != null ? zombie.Position.ToString() : "null")}");
        var before = await Shot("pause_dialog_before");

        await PressAsync(new Vector2(399, 150));
        await MoveHeldAsync(new Vector2(439, 130));
        Check("GAME PAUSED: background drag is live at (40,-20), remains paused, zombie follows in same frame",
            level.PauseGamePausedDragging && level.PauseGamePausedDragOffset == new Vector2(40, -20) && Flag(level, "_paused") &&
            zombie != null && Near(zombie.Position, origin + new Vector2(40, -20)),
            $"offset={level.PauseGamePausedDragOffset} zombie={(zombie != null ? zombie.Position.ToString() : "null")}");
        var during = await Shot("pause_dialog_dragging");
        await ReleaseAsync();
        await Frames(2);
        Check("GAME PAUSED: release after movement keeps (40,-20) and does NOT resume on drag release",
            Flag(level, "_paused") && level.PauseGamePausedDragOffset == new Vector2(40, -20) && !level.PauseGamePausedDragging &&
            zombie != null && Near(zombie.Position, origin + new Vector2(40, -20)),
            $"paused={Flag(level, "_paused")} offset={level.PauseGamePausedDragOffset}");
        var after = await Shot("pause_dialog_after");
        var diff = Diff(before, after);
        Check("GAME PAUSED: real screen pixels changed after drag (frame, text and zombie moved)", diff > 5000, $"changedPixels={diff}");

        var shiftedResume = Rect("PauseDialogButtonRect").GetCenter() + level.PauseGamePausedDragOffset;
        await ClickAsync(shiftedResume);
        await Frames(3);
        Check("GAME PAUSED: shifted Resume Game stone button resumes and resets offsets/zombie",
            !Flag(level, "_paused") && !GetTree().Paused && level.PauseGamePausedDragOffset == Vector2.Zero &&
            zombie != null && Near(zombie.Position, origin),
            $"paused={Flag(level, "_paused")} offset={level.PauseGamePausedDragOffset} zombie={(zombie != null ? zombie.Position.ToString() : "null")}");

        Call(level, "SetPaused", true, true);
        await Frames(3);
        Check("GAME PAUSED: reopened dialog starts at zero and zombie back at origin",
            Flag(level, "_paused") && Flag(level, "_pauseDialog") && level.PauseGamePausedDragOffset == Vector2.Zero &&
            zombie != null && Near(zombie.Position, origin));
        await ClickAsync(new Vector2(399, 150));
        await Frames(3);
        Check("GAME PAUSED: stationary click on dialog background still resumes on release",
            !Flag(level, "_paused") && level.PauseGamePausedDragOffset == Vector2.Zero, $"paused={Flag(level, "_paused")} offset={level.PauseGamePausedDragOffset}");

        Call(level, "SetPaused", true, true);
        await Frames(3);
        await ClickAsync(Rect("PauseDialogButtonRect").GetCenter());
        await Frames(3);
        Check("GAME PAUSED: original Resume Game button click still resumes; close resets offset",
            !Flag(level, "_paused") && level.PauseGamePausedDragOffset == Vector2.Zero);
    }

    // ------------------------------------------------------------------ Continue Game? prompt + nested confirm
    private async Task RunResumePromptAsync(Rig rig)
    {
        var level = rig.Level;
        SetRaw(level, "_resumePrompt", true);
        SetRaw(level, "_confirmResumeRestart", false);
        SetRaw(level, "_paused", false);
        SetRaw(level, "_pauseDialog", false);
        SetRaw(level, "_confirmRestart", false);
        SetRaw(level, "_confirmLeaveGame", false);
        SetRaw(level, "_treePaused", true);
        SetRaw(level, "_pauseLeftHeld", false);
        Call(level, "ResetResumePromptDrags");
        GetTree().Paused = true;
        ((Control)Raw(level, "_pauseLayer")!).QueueRedraw();
        ((Control)Raw(level, "_pauseTextLayer")!).QueueRedraw();
        await Frames(3);
        Check("Continue prompt: opens at default offset zero (resumePrompt=true, tree paused)",
            Flag(level, "_resumePrompt") && !Flag(level, "_confirmResumeRestart") && level.ResumePromptDragOffset == Vector2.Zero && GetTree().Paused);
        var before = await Shot("resume_prompt_before");

        await PressAsync(new Vector2(400, 200));
        await MoveHeldAsync(new Vector2(360, 220));
        Check("Continue prompt: background drag live offset (-40,20), stays modal",
            level.ResumePromptDragging && level.ResumePromptDragOffset == new Vector2(-40, 20) && Flag(level, "_resumePrompt") && !Flag(level, "_confirmResumeRestart"),
            $"offset={level.ResumePromptDragOffset}");
        await ReleaseAsync();
        await Frames(2);
        Check("Continue prompt: release keeps (-40,20)", level.ResumePromptDragOffset == new Vector2(-40, 20) && !level.ResumePromptDragging && Flag(level, "_resumePrompt"));
        var after = await Shot("resume_prompt_after");
        var diff = Diff(before, after);
        Check("Continue prompt: real screen pixels changed after drag", diff > 5000, $"changedPixels={diff}");

        await ClickAsync(Rect("ResumePromptRestartRect").GetCenter() + level.ResumePromptDragOffset);
        await Frames(3);
        Check("Continue prompt: shifted Restart Level opens confirm; prompt offset stays (-40,20), confirm starts zero",
            Flag(level, "_confirmResumeRestart") && level.ResumePromptDragOffset == new Vector2(-40, 20) &&
            level.ResumeRestartDragOffset == Vector2.Zero,
            $"confirm={Flag(level, "_confirmResumeRestart")} prompt={level.ResumePromptDragOffset} confirmOffset={level.ResumeRestartDragOffset}");
        var confirmBefore = await Shot("resume_restart_before");

        await PressAsync(new Vector2(399, 230));
        await MoveHeldAsync(new Vector2(419, 245));
        Check("Resume Restart confirm: title drag live (+20,+15); prompt offset unchanged",
            level.ResumeRestartDragOffset == new Vector2(20, 15) && level.ResumePromptDragOffset == new Vector2(-40, 20) && Flag(level, "_confirmResumeRestart"));
        await ReleaseAsync();
        await Frames(2);
        Check("Resume Restart confirm: release keeps (20,15)", level.ResumeRestartDragOffset == new Vector2(20, 15) && Flag(level, "_confirmResumeRestart"));
        var confirmAfter = await Shot("resume_restart_after");
        var confirmDiff = Diff(confirmBefore, confirmAfter);
        Check("Resume Restart confirm: real screen pixels changed after drag", confirmDiff > 2000, $"changedPixels={confirmDiff}");

        await ClickAsync(Rect("ResumeRestartConfirmNoRect").GetCenter() + level.ResumeRestartDragOffset);
        await Frames(3);
        Check("Resume Restart confirm: shifted NO returns to Continue prompt preserving its (-40,20)",
            !Flag(level, "_confirmResumeRestart") && Flag(level, "_resumePrompt") && level.ResumePromptDragOffset == new Vector2(-40, 20),
            $"confirm={Flag(level, "_confirmResumeRestart")} promptOffset={level.ResumePromptDragOffset}");

        await ClickAsync(Rect("ResumePromptRestartRect").GetCenter() + level.ResumePromptDragOffset);
        await Frames(3);
        Check("Resume Restart confirm: reopening resets the confirmation to zero",
            Flag(level, "_confirmResumeRestart") && level.ResumeRestartDragOffset == Vector2.Zero && level.ResumePromptDragOffset == new Vector2(-40, 20));
        await ClickAsync(Rect("ResumeRestartConfirmNoRect").GetCenter());
        await Frames(3);
        Check("Resume Restart confirm: fresh un-dragged NO returns to Continue prompt", !Flag(level, "_confirmResumeRestart") && Flag(level, "_resumePrompt"));

        await ClickAsync(Rect("ResumePromptContinueRect").GetCenter() + level.ResumePromptDragOffset);
        await Frames(3);
        Check("Continue prompt: shifted Continue button completes prompt and resets offsets/tree pause",
            !Flag(level, "_resumePrompt") && !Flag(level, "_confirmResumeRestart") && !GetTree().Paused &&
            level.ResumePromptDragOffset == Vector2.Zero && level.ResumeRestartDragOffset == Vector2.Zero,
            $"prompt={Flag(level, "_resumePrompt")} offset={level.ResumePromptDragOffset} treePaused={GetTree().Paused}");
    }

    // ------------------------------------------------------------------ GameOverDialog
    private async Task RunGameOverAsync(Rig rig)
    {
        var level = rig.Level; var rt = rig.Rt;
        Call(rt, "EnterGameOver");
        await Frames(4);
        var layer = (Control?)Raw(level, "_gameOverLayer");
        Check("GameOver: real runtime enters Lost and GameOverDialog layer becomes visible",
            rt.Phase == LevelPhase.Lost && layer != null && layer.Visible && level.GameOverDragOffset == Vector2.Zero,
            $"phase={rt.Phase} layerVisible={(layer != null && layer.Visible)} offset={level.GameOverDragOffset}");
        var dialog = Rect("GameOverDialogRect");
        var tryAgain = Rect("GameOverTryAgainRect");
        var menu = Rect("GameOverMenuRect");
        var before = await Shot("gameover_before");

        await PressAsync(new Vector2(400, 250));
        await MoveHeldAsync(new Vector2(450, 275));
        Check("GameOver: title/background press-move drags live by (50,25)",
            level.GameOverDragging && level.GameOverDragOffset == new Vector2(50, 25) && rt.Phase == LevelPhase.Lost,
            $"dragging={level.GameOverDragging} offset={level.GameOverDragOffset}");
        await ReleaseAsync();
        await Frames(3);
        Check("GameOver: release keeps (50,25), still Lost", !level.GameOverDragging && level.GameOverDragOffset == new Vector2(50, 25) && rt.Phase == LevelPhase.Lost);
        var after = await Shot("gameover_after_drag");
        var fullDiff = Diff(before, after);
        Check("GameOver: real screen pixels changed after drag", fullDiff > 5000, $"changedPixels={fullDiff}");
        var menuRoi = new Rect2I(635, 0, 163, 36);
        var menuDiff = Diff(before, after, menuRoi);
        Check("GameOver: MAIN MENU button pixels stay pinned at screen top-right (635,-10,163,46)", menuDiff == 0, $"menuRoiDiff={menuDiff}");

        // Hover at the shifted TRY AGAIN location proves hit-testing follows the dialog offset.
        var shiftedTry = tryAgain.GetCenter() + level.GameOverDragOffset;
        var realAtShiftedTry = await WarpRealAsync(level, shiftedTry);
        Check("GameOver: real OS pointer reaches shifted TRY AGAIN location", realAtShiftedTry, $"warp={shiftedTry} local={level.GetLocalMousePosition()}");
        await Frames(3);
        var tryHover = await Shot("gameover_hover_shifted_tryagain");
        var tryRoi = new Rect2I((int)tryAgain.Position.X + 50, (int)tryAgain.Position.Y + 25, (int)tryAgain.Size.X, (int)tryAgain.Size.Y);
        var hoverDiff = Diff(after, tryHover, tryRoi);
        Check("GameOver: pointer over shifted TRY AGAIN repaints hover in its moved rect", hoverDiff > 100, $"hoverPixels={hoverDiff} rect={tryRoi}");

        var realAtOldTry = await WarpRealAsync(level, tryAgain.GetCenter());
        Check("GameOver: real OS pointer reaches old unshifted TRY AGAIN location", realAtOldTry, $"local={level.GetLocalMousePosition()}");
        await Frames(3);
        var oldTry = await Shot("gameover_hover_old_tryagain");
        var oldDiff = Diff(after, oldTry, tryRoi);
        Check("GameOver: old unshifted TRY AGAIN position no longer hovers", oldDiff < 50, $"oldPositionDiff={oldDiff}");

        var realAtMenu = await WarpRealAsync(level, menu.GetCenter());
        Check("GameOver: real OS pointer reaches fixed MAIN MENU button", realAtMenu, $"local={level.GetLocalMousePosition()}");
        await Frames(3);
        var menuHoverShot = await Shot("gameover_hover_fixed_menu");
        var menuHoverDiff = Diff(oldTry, menuHoverShot, menuRoi);
        Check("GameOver: MAIN MENU hover still responds at its fixed screen rect", menuHoverDiff > 100, $"menuHoverPixels={menuHoverDiff}");
        var menuAfterHoverDiff = Diff(after, menuHoverShot, menuRoi);
        Check("GameOver: fixed MAIN MENU rect did not move with the dialog", menuAfterHoverDiff > 100 && Diff(before, after, menuRoi) == 0);
    }

    // ------------------------------------------------------------------ Dave upsell modal
    private async Task RunDaveUpsellAsync()
    {
        var rig = await Boot("2-3", Profile("dave-up", 13, false, 0, 75, 0));
        try
        {
            var level = rig.Level; var rt = rig.Rt;
            Check("Dave upsell: 2-3 chooses upsell-tier7 variant", rt.DaveVariantId == "upsell-tier7", $"variant={rt.DaveVariantId}");
            StepTo(rig, 2750);
            await Frames(2);
            Call(level, "HandleDaveIntroClick", new Vector2(10, 10), MouseButton.Left);
            Call(level, "HandleDaveIntroClick", new Vector2(10, 10), MouseButton.Left);
            await Frames(3);
            Check("Dave upsell: real runtime presents modal at message 1503 with zero offset",
                rt.DaveOfferPending && rt.DaveMessageIndex == 1503 && rt.Phase == LevelPhase.Intro && level.DaveUpsellDragOffset == Vector2.Zero,
                $"pending={rt.DaveOfferPending} msg={rt.DaveMessageIndex} phase={rt.Phase} offset={level.DaveUpsellDragOffset}");
            var before = await Shot("dave_upsell_before");
            var dialog = Rect("DaveUpsellDialogRect");
            var start = new Vector2(dialog.GetCenter().X, dialog.Position.Y + 100);
            var target = start + new Vector2(-60, -30);

            await PressAsync(start);
            await MoveHeldAsync(target);
            Check("Dave upsell: title/background press-move drags live (-60,-30), offer still pending",
                level.DaveUpsellDragging && level.DaveUpsellDragOffset == new Vector2(-60, -30) && rt.DaveOfferPending && rt.DaveMessageIndex == 1503,
                $"dragging={level.DaveUpsellDragging} offset={level.DaveUpsellDragOffset} pending={rt.DaveOfferPending}");
            await ReleaseAsync();
            await Frames(3);
            Check("Dave upsell: release keeps (-60,-30) and does not answer or advance dialogue",
                !level.DaveUpsellDragging && level.DaveUpsellDragOffset == new Vector2(-60, -30) && rt.DaveOfferPending && rt.DaveMessageIndex == 1503 && rt.TimelineTick > 0,
                $"offset={level.DaveUpsellDragOffset} pending={rt.DaveOfferPending} msg={rt.DaveMessageIndex}");
            var after = await Shot("dave_upsell_after_drag");
            var diff = Diff(before, after);
            Check("Dave upsell: real screen pixels changed after modal drag", diff > 5000, $"changedPixels={diff}");

            var noButton = Rect("DaveUpsellNoRect").GetCenter() + level.DaveUpsellDragOffset;
            var declinesBefore = rt.DaveDeclines;
            await ClickAsync(noButton);
            await Frames(3);
            Check("Dave upsell: shifted NO button answers the modal and resets its offset after close",
                !rt.DaveOfferPending && rt.DaveMessageIndex == 1520 && rt.DaveDeclines == declinesBefore + 1 && level.DaveUpsellDragOffset == Vector2.Zero,
                $"pending={rt.DaveOfferPending} msg={rt.DaveMessageIndex} declines={rt.DaveDeclines} offset={level.DaveUpsellDragOffset}");
        }
        finally
        {
            await Dispose(rig);
        }
    }

    private async Task RunAsync()
    {
        try
        {
            var rig = await Boot("1-1", Profile("pause", 1));
            try
            {
                // Synthetic PushInput does not move the OS pointer; park it neutrally and flush.
                Input.WarpMouse(new Vector2(10, 590));
                await Frames(6);
                StepToBattle(rig);
                await Frames(3);
                Check("Level: real 1-1 runtime reaches Battle for modal tests", rig.Rt.Phase == LevelPhase.Battle,
                    $"phase={rig.Rt.Phase} tick={rig.Rt.TimelineTick}");
                await RunPauseMenusAsync(rig);
                await RunGamePausedAsync(rig);
                await RunResumePromptAsync(rig);
                await RunGameOverAsync(rig);
            }
            finally
            {
                await Dispose(rig);
            }
            await RunDaveUpsellAsync();
            // Park the real OS pointer at a neutral point (the hover checks warp it to the menu).
            Input.WarpMouse(new Vector2(10, 590));
            await Frames(3);
            GD.Print($"R87LEVEL SUMMARY checks={_checks} failures={_failures}");
            GetTree().Quit(_failures == 0 && _checks > 0 ? 0 : 1);
        }
        catch (Exception ex)
        {
            GD.PrintErr("R87LEVEL FATAL " + ex);
            GetTree().Quit(2);
        }
    }
}
