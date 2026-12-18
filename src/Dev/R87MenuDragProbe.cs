using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Threading.Tasks;
using Godot;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.UI.Menus;
using PVZGodotZP.UI.Startup;

namespace PVZGodotZP.Dev;

/// <summary>
/// r87-dialogs → r108-drag-policy real-window probe for the menu-hosted popups.
/// r108 default is NO DRAG: only the main-menu OptionsOverlay (the original stone/tombstone
/// Options panel) keeps DialogDrag and its r107 real-span clamp. HelpNoteOverlay,
/// ProfileDialogOverlay, AlmanacOverlay and StoreScreenOverlay (whole screen + modal) are
/// click-only again: a background press-move does nothing, while their buttons / rows /
/// page switches / close / modal paths still hit at the fixed rects.
/// Uses real 800x600 Windows window + Viewport.PushInput mouse press/move/release and PNGs.
/// </summary>
public partial class R87MenuDragProbe : Node2D
{
    private const BindingFlags F = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;
    private string _out = "work/r108-drag-policy/out/menu";
    private int _checks;
    private int _failures;
    private StartupAssets _startup = null!;
    private MenuAssets _menu = null!;
    private UserProfile _profile = null!;
    private string _profilePath = "";
    private Vector2 _mouse;
    private bool _leftHeld;

    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        foreach (var raw in OS.GetCmdlineUserArgs())
            if (raw.StartsWith("--out=", StringComparison.Ordinal)) _out = raw[6..];
        if (!Path.IsPathRooted(_out)) _out = Path.Combine(ProjectSettings.GlobalizePath("res://"), _out);
        _out = Path.GetFullPath(_out);
        Directory.CreateDirectory(_out);
        if (DisplayServer.GetName() == "headless")
        {
            GD.PrintErr("R87MENU ABORT: real window required");
            GetTree().Quit(2);
            return;
        }
        DisplayServer.WindowSetMode(DisplayServer.WindowMode.Windowed);
        DisplayServer.WindowSetSize(new Vector2I(800, 600));
        GD.Print($"R87MENU begin display={DisplayServer.GetName()} window={DisplayServer.WindowGetSize()} out={_out}");
        _ = RunAsync();
    }

    private void Check(string name, bool ok, string detail = "")
    {
        _checks++;
        if (!ok) _failures++;
        var line = $"R87MENU {(ok ? "PASS" : "FAIL")} {name}" + (detail.Length > 0 ? " | " + detail : "");
        GD.Print(line);
        if (!ok) GD.PrintErr(line);
    }

    private static object? Raw(object? target, string name) => target?.GetType().GetField(name, F)?.GetValue(target);
    private static bool Near(Vector2 a, Vector2 b, float eps = 0.01f) => MathF.Abs(a.X - b.X) <= eps && MathF.Abs(a.Y - b.Y) <= eps;
    private static bool Near(Rect2 a, Rect2 b, float eps = 0.01f) => Near(a.Position, b.Position, eps) && Near(a.Size, b.Size, eps);

    private async Task NextFrame() => await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    private async Task Frames(int n) { for (var i = 0; i < n; i++) await NextFrame(); }
    private async Task WaitSeconds(double s) => await ToSignal(GetTree().CreateTimer(s), SceneTreeTimer.SignalName.Timeout);
    private async Task<bool> WaitUntil(Func<bool> condition, double timeout = 10.0)
    {
        var until = Time.GetTicksMsec() + (ulong)(timeout * 1000.0);
        while (Time.GetTicksMsec() < until)
        {
            if (condition()) return true;
            await WaitSeconds(0.05);
        }
        return condition();
    }

    private void MoveMouse(Vector2 point)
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
        var image = GetViewport().GetTexture()?.GetImage();
        if (image == null) { Check("shot " + name, false, "null image"); return null; }
        if (image.GetFormat() != Image.Format.Rgba8) image.Convert(Image.Format.Rgba8);
        if (image.GetWidth() != 800 || image.GetHeight() != 600)
            image.Resize(800, 600, Image.Interpolation.Bilinear);
        var path = Path.Combine(_out, name + ".png");
        var error = image.SavePng(path);
        GD.Print($"R87MENU SHOT {name}.png err={error}");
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

    // ------------------------------------------------------------------ shared helper (pure state)
    private void RunPureStateTests()
    {
        var rect = new Rect2(100, 100, 300, 200);
        var view = new Vector2(800, 600);
        // r108: DEFAULT IS OFF. A bare DialogDrag never begins or moves a drag.
        var off = new DialogDrag();
        Check("r108 helper: new DialogDrag() defaults to Enabled=false / Target=Default (no implicit drag)",
            !off.Enabled && off.Target == DialogDragTarget.Default && !DialogDragPolicy.DefaultEnabled);
        Check("r108 helper: disabled DialogDrag rejects Begin at any dialog point (stays non-dragging, offset zero)",
            !off.Begin(new Vector2(150, 130), rect) && !off.IsDragging && off.Offset == Vector2.Zero && off.Target == DialogDragTarget.Default);
        Check("r108 helper: disabled DialogDrag never moves (Move returns false, offset stays zero)",
            !off.Move(new Vector2(170, 145), rect, view) && off.Offset == Vector2.Zero && !off.Moved);
        Check("r108 allow-list: ONLY MenuOptions / PauseOptions / GamePaused may drag; Default and unknown targets stay off",
            DialogDragPolicy.Allows(DialogDragTarget.MenuOptions) && DialogDragPolicy.Allows(DialogDragTarget.PauseOptions) &&
            DialogDragPolicy.Allows(DialogDragTarget.GamePaused) && !DialogDragPolicy.Allows(DialogDragTarget.Default) &&
            !DialogDragPolicy.Allows((DialogDragTarget)99) &&
            new DialogDrag(DialogDragTarget.MenuOptions).Enabled && new DialogDrag(DialogDragTarget.PauseOptions).Enabled &&
            new DialogDrag(DialogDragTarget.GamePaused).Enabled && !new DialogDrag(DialogDragTarget.Default).Enabled);
        Check("r108 menu policy: HelpNote / Profile / Almanac / Store carry no DialogDrag field or offset API",
            typeof(HelpNoteOverlay).GetField("_dialogDrag", F) == null && typeof(HelpNoteOverlay).GetProperty("DialogDragOffset", F) == null &&
            typeof(ProfileDialogOverlay).GetField("_dialogDrag", F) == null && typeof(ProfileDialogOverlay).GetProperty("DialogDragOffset", F) == null &&
            typeof(AlmanacOverlay).GetField("_dialogDrag", F) == null && typeof(AlmanacOverlay).GetProperty("DialogDragOffset", F) == null &&
            typeof(StoreScreenOverlay).GetField("_dialogDrag", F) == null && typeof(StoreScreenOverlay).GetField("_screenDrag", F) == null &&
            typeof(StoreScreenOverlay).GetProperty("DialogDragOffset", F) == null && typeof(StoreScreenOverlay).GetProperty("ScreenDragOffset", F) == null);

        // The opt-in helper keeps the original Sexy::Dialog math (explicit Enabled=true for this fixture).
        var d = new DialogDrag { Enabled = true };
        Check("helper: begin outside dialog rejected", !d.Begin(new Vector2(99, 100), rect) && !d.IsDragging);
        Check("helper: begin at non-control dialog point", d.Begin(new Vector2(150, 130), rect) && d.IsDragging && d.AnchorLocal == new Vector2(50, 30));
        Check("helper: move translates by pointer delta", d.Move(new Vector2(170, 145), rect, view) && d.Offset == new Vector2(20, 15) && d.Moved &&
            d.AnchorLocal == new Vector2(50, 30));
        Check("helper: anchor is dialog-local and current rect includes offset", !d.Begin(new Vector2(110, 105), rect) && d.IsDragging);
        Check("helper: move to top-left clamps overhang -8 and anchor to 8", d.Move(new Vector2(-500, -500), rect, view) &&
            new Vector2(rect.Position.X + d.Offset.X, rect.Position.Y + d.Offset.Y) == new Vector2(-8, -8) && d.AnchorLocal == new Vector2(8, 8),
            $"offset={d.Offset} anchor={d.AnchorLocal}");
        Check("helper: move to bottom-right clamps dialog right/bottom to screen+8", d.Move(new Vector2(2000, 2000), rect, view) &&
            new Vector2(rect.Position.X + d.Offset.X + rect.Size.X, rect.Position.Y + d.Offset.Y + rect.Size.Y) == new Vector2(808, 608) &&
            d.AnchorLocal == new Vector2(291, 191), $"offset={d.Offset} anchor={d.AnchorLocal}");
        Check("helper: clamped anchor stays [8,size-9] and pointer regains relative motion", d.Move(new Vector2(520, 420), rect, view) &&
            d.Offset == new Vector2(129, 129) && d.AnchorLocal == new Vector2(291, 191), $"offset={d.Offset} anchor={d.AnchorLocal}");
        Check("helper: end returns moved=true and keeps final offset", d.End() && !d.IsDragging && d.Moved && d.Offset == new Vector2(129, 129));
        d.Reset();
        Check("helper: reset returns default position", d.Offset == Vector2.Zero && !d.IsDragging && !d.Moved);
        d.Begin(new Vector2(250, 180), rect);
        Check("helper: press/release without movement is a click (End false, offset unchanged)", !d.End() && !d.Moved && d.Offset == Vector2.Zero);
        // Pointer travel still counts as a gesture when the dialog is already at the edge clamp
        // and cannot translate further (GAME PAUSED must not treat that as a stationary click).
        d.Begin(new Vector2(150, 150), rect);
        d.Move(new Vector2(0, 100), rect, view);
        d.End();
        Check("helper: first edge drag clamps at x=-8", d.Offset == new Vector2(-108, -50), $"offset={d.Offset}");
        d.Begin(new Vector2(20, 130), rect);
        var clampedMove = d.Move(new Vector2(15, 130), rect, view);
        Check("helper: pointer travel at edge marks Moved even with unchanged clamped offset", !clampedMove && d.Moved && d.Offset == new Vector2(-108, -50) && d.End());
        // Explicitly turning Enabled off makes the same instance inert again.
        var toggled = new DialogDrag { Enabled = true };
        toggled.Enabled = false;
        Check("r108 helper: Enabled=false disables an instance again (Begin false, Move false, no offset)",
            !toggled.Begin(new Vector2(150, 130), rect) && !toggled.Move(new Vector2(170, 145), rect, view) && toggled.Offset == Vector2.Zero);
    }

    // ------------------------------------------------------------------ OptionsOverlay (r108: the ONLY draggable menu-hosted overlay)
    private async Task RunOptionsAsync()
    {
        var panel = new Rect2(188, 51, 423, 498);
        var accel = new Rect2(471, 241, 46, 45);
        var full = new Rect2(472, 277, 46, 45);
        var ok = new Rect2(218, 432, 360, 100);
        var music = new Rect2(387, 172, 135, 40);
        MenuSettings.EnsureLoaded();
        var saved3D = MenuSettings.Acceleration3D;
        var savedFull = MenuSettings.FullScreen;
        var savedMusic = MenuSettings.MusicVolume;
        var savedSfx = MenuSettings.SfxVolume;

        var overlay = new OptionsOverlay { Name = "R87Options", Assets = _menu };
        AddChild(overlay);
        await Frames(3);
        Check("Options: opens at default offset zero", overlay.DialogDragOffset == Vector2.Zero && !overlay.DialogDragging);
        var dragState = Raw(overlay, "_dialogDrag") as DialogDrag;
        Check("r108 Options: explicit opt-in DialogDragTarget.MenuOptions (Enabled=true; the original stone/tombstone Options panel)",
            dragState != null && dragState.Enabled && dragState.Target == DialogDragTarget.MenuOptions,
            $"enabled={dragState?.Enabled} target={dragState?.Target}");
        var before = await Shot("options_before");

        // Child widget exclusion: OK button press + move must not start a dialog drag or click-close.
        await PressAsync(ok.GetCenter());
        await MoveHeldAsync(ok.GetCenter() + new Vector2(0, 80));
        Check("Options: OK press+move does not start dialog drag", overlay.DialogDragOffset == Vector2.Zero && !overlay.DialogDragging);
        await ReleaseAsync();
        await Frames(2);
        Check("Options: release away from OK leaves dialog open and at zero", GodotObject.IsInstanceValid(overlay) && Near(overlay.DialogDragOffset, Vector2.Zero));

        // Whole slider track is a child widget: moving must change value, not the dialog offset.
        await PressAsync(new Vector2(400, 192));
        await MoveHeldAsync(new Vector2(455, 200));
        Check("Options: dragging on Music slider track does not drag dialog", Near(overlay.DialogDragOffset, Vector2.Zero) &&
            MathF.Abs(MenuSettings.MusicVolume - savedMusic) > 0.05f, $"music={MenuSettings.MusicVolume:F3} saved={savedMusic:F3}");
        await ReleaseAsync();
        MenuAudio.SetMusicVolume(savedMusic); MenuAudio.SetSfxVolume(savedSfx); MenuSettings.Save();
        await Frames(2);

        // Background drag: any non-control point (here the panel's title band) moves the dialog.
        await PressAsync(new Vector2(260, 80));
        await MoveHeldAsync(new Vector2(320, 110));
        Check("Options: title/background press-move is a live drag", overlay.DialogDragging && overlay.DialogDragOffset == new Vector2(60, 30),
            $"dragging={overlay.DialogDragging} offset={overlay.DialogDragOffset}");
        var during = await Shot("options_dragging");
        await ReleaseAsync();
        await Frames(2);
        Check("Options: release leaves dragged offset (60,30)", overlay.DialogDragOffset == new Vector2(60, 30) && !overlay.DialogDragging);
        var after = await Shot("options_after");
        var changed = Diff(before, after);
        Check("Options: real screen pixels changed after drag", changed > 5000, $"changedPixels={changed}");

        // Hit tests follow the offset: shifted checkbox toggles; old unshifted position of Full Screen does not.
        var accelBefore = MenuSettings.Acceleration3D;
        await ClickAsync(accel.GetCenter() + overlay.DialogDragOffset);
        Check("Options: shifted 3D checkbox is hit after drag", MenuSettings.Acceleration3D == !accelBefore &&
            overlay.DialogDragOffset == new Vector2(60, 30), $"accel={MenuSettings.Acceleration3D}");
        await ClickAsync(accel.GetCenter() + overlay.DialogDragOffset);
        Check("Options: shifted checkbox toggles back", MenuSettings.Acceleration3D == accelBefore);
        var fullBefore = MenuSettings.FullScreen;
        await ClickAsync(full.GetCenter());
        await Frames(2);
        Check("Options: old unshifted Full Screen position no longer hits the checkbox", MenuSettings.FullScreen == fullBefore &&
            overlay.DialogDragOffset == new Vector2(60, 30), $"full={MenuSettings.FullScreen} offset={overlay.DialogDragOffset}");

        // OK button at its shifted location still closes the real dialog.
        await ClickAsync(ok.GetCenter() + overlay.DialogDragOffset);
        await Frames(3);
        Check("Options: shifted OK button closes dialog after drag", !GodotObject.IsInstanceValid(overlay));

        // Reopen -> defaults reset; second instance dragged to edge limits.
        var overlay2 = new OptionsOverlay { Name = "R87Options2", Assets = _menu };
        AddChild(overlay2);
        await Frames(3);
        Check("Options: reopened dialog starts at default offset zero", overlay2.DialogDragOffset == Vector2.Zero);
        await DragAsync(new Vector2(260, 80), new Vector2(799, 599));
        var maxPos = panel.Position + overlay2.DialogDragOffset;
        Check("Options: bridge clamps dragged panel to [-8, screen-size+8] on max drag",
            maxPos == new Vector2(800 - panel.Size.X + 8, 600 - panel.Size.Y + 8), $"pos={maxPos} offset={overlay2.DialogDragOffset}");
        var edgeShot = await Shot("options_max_clamped");
        Check("Options: max-clamped screenshot captured", edgeShot != null);
        overlay2.QueueFree();
        await Frames(2);

        MenuSettings.Acceleration3D = saved3D; MenuSettings.FullScreen = savedFull;
        MenuAudio.SetMusicVolume(savedMusic); MenuAudio.SetSfxVolume(savedSfx);
        try { MenuSettings.Save(); } catch { }
    }

    // ------------------------------------------------------------------ HelpNoteOverlay (r108: click-only)
    private async Task RunHelpAsync()
    {
        var overlay = new HelpNoteOverlay { Name = "R87Help", Assets = _menu };
        AddChild(overlay);
        await Frames(2);
        var ready = await WaitUntil(() => GodotObject.IsInstanceValid(overlay) && overlay.FadeTicksRemaining == 0, 8);
        Check("HelpNote: real fade completes before click test", ready, $"remaining={(GodotObject.IsInstanceValid(overlay) ? overlay.FadeTicksRemaining : -1)}");
        Check("r108 HelpNote: no DialogDrag field / offset API (drag opt-in default off)",
            typeof(HelpNoteOverlay).GetField("_dialogDrag", F) == null &&
            typeof(HelpNoteOverlay).GetProperty("DialogDragOffset", F) == null &&
            typeof(HelpNoteOverlay).GetProperty("DialogDragging", F) == null);
        var before = await Shot("help_before");
        var button = overlay.MainButtonRect;

        // Main Menu button is a child widget: press+move does not drag and release outside does not close.
        await PressAsync(button.GetCenter());
        await MoveHeldAsync(button.GetCenter() + new Vector2(0, -70));
        await ReleaseAsync();
        await Frames(2);
        Check("HelpNote: Main Menu press+move then release outside keeps the overlay alive (no drag state)",
            GodotObject.IsInstanceValid(overlay));

        // r108: the old any-background drag is inert at the fixed 800x600 surface.
        await PressAsync(new Vector2(450, 200));
        await MoveHeldAsync(new Vector2(650, 380));
        var during = await Shot("help_during_drag_attempt");
        Check("r108 HelpNote: background press-move does NOT drag; paper stays at its fixed rect (no pixel change)",
            GodotObject.IsInstanceValid(overlay) && Diff(before, during) == 0, $"changedPixels={Diff(before, during)}");
        await ReleaseAsync();
        await Frames(2);
        var after = await Shot("help_after_drag_attempt");
        Check("r108 HelpNote: release leaves the note alive and visually fixed",
            GodotObject.IsInstanceValid(overlay) && Diff(before, after) == 0, $"changedPixels={Diff(before, after)}");

        // The one interactive child still hits at its fixed (unshifted) rect.
        await ClickAsync(button.GetCenter());
        await Frames(3);
        Check("r108 HelpNote: Main Menu button at its fixed rect still closes the note", !GodotObject.IsInstanceValid(overlay));

        var reopened = new HelpNoteOverlay { Name = "R87Help2", Assets = _menu };
        AddChild(reopened);
        await Frames(2);
        Check("r108 HelpNote: reopened overlay is at the fixed 800x600 rect and has no drag state",
            GodotObject.IsInstanceValid(reopened) && reopened.Position == Vector2.Zero && reopened.Size == new Vector2(800f, 600f) &&
            typeof(HelpNoteOverlay).GetField("_dialogDrag", F) == null);
        reopened.QueueFree();
        await Frames(2);
    }

    // ------------------------------------------------------------------ ProfileDialogOverlay (r108: click-only)
    private async Task RunProfileAsync()
    {
        var overlay = new ProfileDialogOverlay { Name = "R87Profile", Assets = _startup };
        AddChild(overlay);
        await Frames(3);
        Check("Profile: opens UserList at default origin", overlay.ModeName == "UserList", $"{overlay.ModeName} rect={overlay.ProbeDialogRect}");
        Check("r108 Profile: no DialogDrag field / offset API (drag opt-in default off)",
            typeof(ProfileDialogOverlay).GetField("_dialogDrag", F) == null &&
            typeof(ProfileDialogOverlay).GetProperty("DialogDragOffset", F) == null &&
            typeof(ProfileDialogOverlay).GetProperty("DialogDragging", F) == null);
        var dialog = overlay.ProbeDialogRect;
        var cancel = overlay.ProbeButtonRect(ProfileDialogOverlay.DialogAction.Cancel);
        var before = await Shot("profile_list_before");

        // Stone button child: press on Cancel + move away -> no drag, no activation.
        await PressAsync(cancel.GetCenter());
        await MoveHeldAsync(cancel.GetCenter() + new Vector2(0, -70));
        Check("Profile: Cancel press+move starts no drag and keeps the UserDialog fixed",
            GodotObject.IsInstanceValid(overlay) && Near(overlay.ScreenDialogRect, dialog) && overlay.ModeName == "UserList");
        await ReleaseAsync();
        await Frames(2);
        Check("Profile: release away from Cancel keeps UserDialog open", GodotObject.IsInstanceValid(overlay) && overlay.ModeName == "UserList");

        // r108: title-band background press-move is inert (fixed dialog; no pixel change).
        var start = new Vector2(dialog.GetCenter().X, dialog.Position.Y + 108);
        await PressAsync(start);
        await MoveHeldAsync(start + new Vector2(50, 30));
        var during = await Shot("profile_list_during_drag_attempt");
        Check("r108 Profile: title-band press-move does NOT drag UserDialog (fixed rect, no pixel change)",
            Near(overlay.ScreenDialogRect, dialog) && Near(overlay.ProbeDialogRect, dialog) && Diff(before, during) == 0,
            $"rect={overlay.ScreenDialogRect} diff={Diff(before, during)}");
        await ReleaseAsync();
        await Frames(2);
        var after = await Shot("profile_list_after_drag_attempt");
        Check("r108 Profile: release leaves dialog fixed and pixels unchanged",
            Near(overlay.ScreenDialogRect, dialog) && Diff(before, after) == 0, $"rect={overlay.ScreenDialogRect} diff={Diff(before, after)}");

        // Cancel at the fixed rect still closes the real overlay.
        await ClickAsync(cancel.GetCenter());
        await Frames(3);
        Check("r108 Profile: Cancel button at its fixed rect still closes UserDialog", !GodotObject.IsInstanceValid(overlay));

        // Rename mode: Edit child and title band are plain widgets now (no drag state).
        var overlay2 = new ProfileDialogOverlay { Name = "R87Profile2", Assets = _startup };
        AddChild(overlay2);
        await Frames(3);
        overlay2.ProbeActivateAction("Rename");
        await Frames(2);
        var renameDialog = overlay2.ProbeDialogRect;
        Check("Profile: Rename mode opens at its fixed default rect", overlay2.ModeName == "RenameUser" && Near(overlay2.ScreenDialogRect, renameDialog),
            $"mode={overlay2.ModeName} rect={renameDialog}");
        var edit = overlay2.ProbeEditRect;
        await DragAsync(edit.GetCenter(), edit.GetCenter() + new Vector2(30, 20));
        Check("Profile: name Edit child press+move keeps the dialog fixed (no drag)",
            Near(overlay2.ScreenDialogRect, renameDialog) && overlay2.ModeName == "RenameUser", $"rect={overlay2.ScreenDialogRect}");
        var renameStart = new Vector2(renameDialog.GetCenter().X, renameDialog.Position.Y + 110);
        await PressAsync(renameStart);
        await MoveHeldAsync(renameStart + new Vector2(30, 20));
        Check("r108 Profile: Rename title-band press-move does NOT drag the dialog",
            Near(overlay2.ScreenDialogRect, renameDialog) && overlay2.ModeName == "RenameUser", $"rect={overlay2.ScreenDialogRect}");
        await ReleaseAsync();
        await Frames(2);
        var renameAfter = await Shot("profile_rename_after_drag_attempt");
        Check("Profile: Rename drag-attempt screenshot captured", renameAfter != null);
        overlay2.ProbeActivateAction("Cancel");
        await Frames(2);
        Check("Profile: returning to UserList keeps the plain fixed dialog",
            overlay2.ModeName == "UserList" && Near(overlay2.ScreenDialogRect, overlay2.ProbeDialogRect),
            $"mode={overlay2.ModeName} rect={overlay2.ScreenDialogRect}");
        overlay2.QueueFree();
        await Frames(2);

        var reopened = new ProfileDialogOverlay { Name = "R87Profile3", Assets = _startup };
        AddChild(reopened);
        await Frames(2);
        Check("Profile: reopened UserDialog is at its fixed default rect and has no drag state",
            reopened.ModeName == "UserList" && Near(reopened.ScreenDialogRect, reopened.ProbeDialogRect) &&
            typeof(ProfileDialogOverlay).GetField("_dialogDrag", F) == null);
        reopened.QueueFree();
        await Frames(2);
    }

    // ------------------------------------------------------------------ AlmanacOverlay (r108: click-only)
    private async Task RunAlmanacAsync()
    {
        var overlay = new AlmanacOverlay { Name = "R87Almanac", Assets = _startup, Profile = _profile };
        AddChild(overlay);
        await Frames(4);
        Check("Almanac: opens Index at fixed origin", overlay.Page == AlmanacPage.Index, $"page={overlay.Page}");
        Check("r108 Almanac: no DialogDrag field / offset API (drag opt-in default off)",
            typeof(AlmanacOverlay).GetField("_dialogDrag", F) == null &&
            typeof(AlmanacOverlay).GetProperty("DialogDragOffset", F) == null &&
            typeof(AlmanacOverlay).GetProperty("DialogDragging", F) == null);
        var layerBack = (Control)Raw(overlay, "_layerBack")!;
        var liveClip = (Control)Raw(overlay, "_liveClip")!;
        var layerFront = (Control)Raw(overlay, "_layerFront")!;
        var before = await Shot("almanac_index_before");

        // Button child: press on View Plants + drag off must not move dialog nor switch page.
        await PressAsync(AlmanacOverlay.PlantsButtonRect.GetCenter());
        await MoveHeldAsync(AlmanacOverlay.PlantsButtonRect.GetCenter() + new Vector2(0, -80));
        Check("Almanac: button press+move keeps page and fixed layers",
            overlay.Page == AlmanacPage.Index && Near(layerBack.Position, Vector2.Zero) && Near(layerFront.Position, Vector2.Zero));
        await ReleaseAsync();
        await Frames(2);
        Check("Almanac: button release outside still does not change page", overlay.Page == AlmanacPage.Index);

        // r108: non-control index background press-move used to drag all layers; now it is inert.
        await PressAsync(new Vector2(400, 200));
        await MoveHeldAsync(new Vector2(700, 400));
        Check("r108 Almanac: background press-move does NOT drag any layer (all stay at fixed origin)",
            Near(layerBack.Position, Vector2.Zero) && Near(liveClip.Position, Vector2.Zero) && Near(layerFront.Position, Vector2.Zero),
            $"back={layerBack.Position} live={liveClip.Position} front={layerFront.Position}");
        await ReleaseAsync();
        await Frames(2);
        Check("r108 Almanac: release after background press-move keeps Index page at origin",
            overlay.Page == AlmanacPage.Index && Near(layerBack.Position, Vector2.Zero) && Near(layerFront.Position, Vector2.Zero));
        var after = await Shot("almanac_index_after_drag_attempt");
        Check("Almanac: index drag-attempt screenshots captured", before != null && after != null);

        // Plain buttons at their fixed rect still switch pages (hit tests unchanged).
        await ClickAsync(AlmanacOverlay.PlantsButtonRect.GetCenter());
        await Frames(3);
        Check("Almanac: View Plants at its fixed rect switches to Plants page", overlay.Page == AlmanacPage.Plants, $"page={overlay.Page}");
        Check("Almanac: Plants page keeps live stage and all visual layers at origin",
            Near(layerBack.Position, Vector2.Zero) && Near(liveClip.Position, Vector2.Zero) && Near(layerFront.Position, Vector2.Zero),
            $"live={liveClip.Position} back={layerBack.Position}");
        var plantsBefore = await Shot("almanac_plants_after_page");

        // r108: Plants title-band press-move is inert (used to clamp the surface to -8,-8).
        await PressAsync(new Vector2(458, 78));
        await MoveHeldAsync(new Vector2(410, 60));
        Check("r108 Almanac: Plants-page title press-move does NOT move any layer",
            overlay.Page == AlmanacPage.Plants && Near(layerBack.Position, Vector2.Zero) && Near(liveClip.Position, Vector2.Zero) && Near(layerFront.Position, Vector2.Zero),
            $"back={layerBack.Position} live={liveClip.Position} front={layerFront.Position}");
        await ReleaseAsync();
        await Frames(2);
        var plantsAfter = await Shot("almanac_plants_after_drag_attempt");
        Check("Almanac: Plants drag-attempt screenshot captured", plantsAfter != null);

        // Plain seed-cell click still selects a different plant on the fixed page.
        var seedPoint = new Vector2(-1, -1);
        var seedIndex = -1;
        for (var y = 100; y < 580 && seedIndex < 0; y += 6)
        for (var x = 20; x < 780 && seedIndex < 0; x += 6)
        {
            var hit = overlay.SeedHitTest(new Vector2(x, y));
            if (hit >= 0 && hit != overlay.SelectedSeedIndex) { seedIndex = hit; seedPoint = new Vector2(x, y); }
        }
        Check("Almanac: an alternate plant seed cell exists for click-through test", seedIndex >= 0, $"index={seedIndex} at={seedPoint}");
        if (seedIndex >= 0)
        {
            await ClickAsync(seedPoint);
            await Frames(2);
            Check("Almanac: plain click on a seed cell at fixed coords selects that plant",
                overlay.SelectedSeedIndex == seedIndex, $"selected={overlay.SelectedSeedIndex} expected={seedIndex}");
        }

        await ClickAsync(AlmanacOverlay.IndexButtonRect.GetCenter());
        await Frames(3);
        Check("Almanac: Index button at fixed rect returns to Index", overlay.Page == AlmanacPage.Index);
        await ClickAsync(AlmanacOverlay.ZombiesButtonRect.GetCenter());
        await Frames(3);
        var layout = AlmanacCatalog.Embedded.Layout;
        var zombieLiveBase = new Vector2(layout.ZombiePositionX - 42f, layout.ZombiePositionY - 51f);
        Check("Almanac: View Zombies at fixed rect switches to Zombies page; live clip stays at its window rect",
            overlay.Page == AlmanacPage.Zombies && Near(liveClip.Position, zombieLiveBase) &&
            Near(layerBack.Position, Vector2.Zero) && Near(layerFront.Position, Vector2.Zero),
            $"page={overlay.Page} live={liveClip.Position} expected={zombieLiveBase}");
        var zombieShotBefore = await Shot("almanac_zombies_before_drag_attempt");
        var blank = new Vector2(-1, -1);
        for (var y = 30; y < 570 && blank.X < 0; y += 10)
        for (var x = 20; x < 780 && blank.X < 0; x += 10)
        {
            var p = new Vector2(x, y);
            if (overlay.ZombieHitTest(p) < 0 && !AlmanacOverlay.CloseButtonRect.HasPoint(p) && !AlmanacOverlay.IndexButtonRect.HasPoint(p))
                blank = p;
        }
        await PressAsync(blank);
        await MoveHeldAsync(blank + new Vector2(200, 100));
        Check("r108 Almanac: Zombies-page background press-move does NOT move the clipped live stage or layers",
            overlay.Page == AlmanacPage.Zombies && Near(liveClip.Position, zombieLiveBase) &&
            Near(layerBack.Position, Vector2.Zero) && Near(layerFront.Position, Vector2.Zero),
            $"blank={blank} live={liveClip.Position} back={layerBack.Position}");
        await ReleaseAsync();
        await Frames(2);
        var zombieShot = await Shot("almanac_zombies_after_drag_attempt");
        Check("Almanac: Zombies drag-attempt screenshot captured", zombieShot != null && zombieShotBefore != null);

        var zPoint = new Vector2(-1, -1);
        var zIndex = -1;
        for (var y = 80; y < 560 && zIndex < 0; y += 6)
        for (var x = 30; x < 770 && zIndex < 0; x += 6)
        {
            var hit = overlay.ZombieHitTest(new Vector2(x, y));
            if (hit >= 0 && hit != overlay.SelectedZombieType) { zIndex = hit; zPoint = new Vector2(x, y); }
        }
        Check("Almanac: an alternate zombie entry exists for click-through test", zIndex >= 0, $"index={zIndex} at={zPoint}");
        if (zIndex >= 0)
        {
            await ClickAsync(zPoint);
            await Frames(2);
            Check("Almanac: plain click on a zombie entry at fixed coords selects it and re-clips the live stage",
                overlay.SelectedZombieType == zIndex && Near(liveClip.Position, zombieLiveBase) &&
                Near(layerBack.Position, Vector2.Zero) && Near(layerFront.Position, Vector2.Zero),
                $"selected={overlay.SelectedZombieType} expected={zIndex} live={liveClip.Position}");
        }
        await ClickAsync(AlmanacOverlay.CloseButtonRect.GetCenter());
        await Frames(3);
        Check("Almanac: Close button at its fixed rect closes the overlay", !GodotObject.IsInstanceValid(overlay));

        var reopened = new AlmanacOverlay { Name = "R87Almanac2", Assets = _startup, Profile = _profile };
        AddChild(reopened);
        await Frames(4);
        Check("Almanac: reopened dialog starts at fixed origin with all layers at origin",
            Near(((Control)Raw(reopened, "_layerBack")!).Position, Vector2.Zero) &&
            Near(((Control)Raw(reopened, "_layerFront")!).Position, Vector2.Zero) &&
            Near(((Control)Raw(reopened, "_liveClip")!).Position, Vector2.Zero));
        reopened.QueueFree();
        await Frames(3);
    }

    // ------------------------------------------------------------------ StoreScreenOverlay (r108: click-only screen + modal)
    private async Task RunStoreAsync()
    {
        var overlay = new StoreScreenOverlay { Name = "R87Store", Assets = _startup, Profile = _profile };
        AddChild(overlay);
        await Frames(2);
        var ready = await WaitUntil(() => GodotObject.IsInstanceValid(overlay) && overlay.IsInteractive, 8);
        Check("Store: real overlay reaches interactive state", ready, $"page={overlay.Page} ticks={overlay.StoreTimeTicks} valid={GodotObject.IsInstanceValid(overlay)}");
        Check("r108 Store: no DialogDrag state / offset API for the screen OR its modal (drag opt-in default off)",
            typeof(StoreScreenOverlay).GetField("_screenDrag", F) == null &&
            typeof(StoreScreenOverlay).GetField("_dialogDrag", F) == null &&
            typeof(StoreScreenOverlay).GetProperty("ScreenDragOffset", F) == null &&
            typeof(StoreScreenOverlay).GetProperty("DialogDragOffset", F) == null &&
            typeof(StoreScreenOverlay).GetProperty("ScreenDragging", F) == null &&
            typeof(StoreScreenOverlay).GetProperty("DialogDragging", F) == null);
        var back = StoreScreenOverlay.BackButtonRect;
        var before = await Shot("store_before");
        var backdrop = (Control)Raw(overlay, "_backdrop")!;

        // Back button is a child widget: press+move off does not drag and does not activate on release.
        await PressAsync(back.GetCenter());
        await MoveHeldAsync(new Vector2(465, 480));
        Check("Store: Back press+move starts no drag and backdrop stays at origin", Near(backdrop.Position, Vector2.Zero));
        await ReleaseAsync();
        await Frames(2);
        Check("Store: release away from Back keeps store open", GodotObject.IsInstanceValid(overlay));

        // r108: whole-store background press-move is inert (was a screen drag in r87-r107).
        await PressAsync(new Vector2(100, 100));
        await MoveHeldAsync(new Vector2(270, 260));
        Check("r108 Store: background press-move does NOT move the store screen or backdrop",
            Near(backdrop.Position, Vector2.Zero) && GodotObject.IsInstanceValid(overlay) && overlay.IsInteractive);
        await ReleaseAsync();
        await Frames(2);
        var after = await Shot("store_after_drag_attempt");
        Check("Store: drag-attempt screenshot captured (store still open)", after != null && GodotObject.IsInstanceValid(overlay));

        // Plain item click at fixed coords still opens the modal confirmation.
        var slot = -1;
        for (var i = 0; i < 8; i++)
        {
            var candidate = overlay.GetItemAtSlot(i);
            if (candidate != null && overlay.GetStatus(candidate) == StoreItemStatus.Available) { slot = i; break; }
        }
        Check("Store: an Available item slot exists for click-through test", slot >= 0, $"slot={slot} coins={_profile.Coins}");
        var itemCenter = StoreScreenOverlay.GetItemClickRect(slot).GetCenter();
        await ClickAsync(itemCenter);
        await Frames(2);
        Check("Store: plain item click at fixed coords opens modal confirmation", overlay.HasDialog, $"dialog={overlay.DialogTitle} slot={slot}");
        var dialogBefore = await Shot("store_dialog_before");

        // OK button child of modal: press+move out must not drag or resolve.
        var button0 = overlay.GetDialogButtonRect(0);
        await PressAsync(button0.GetCenter());
        await MoveHeldAsync(button0.GetCenter() + new Vector2(0, -80));
        Check("Store dialog: OK press+move starts no drag and keeps the modal open", overlay.HasDialog && Near(backdrop.Position, Vector2.Zero));
        await ReleaseAsync();
        await Frames(2);
        Check("Store dialog: release away from OK keeps confirmation open", overlay.HasDialog);

        // r108: modal title-band press-move no longer drags the dialog; store/backdrop stay put.
        var dialogPanel = (Rect2)Raw(overlay, "DialogPanelRect")!;
        var dragStart = new Vector2(dialogPanel.GetCenter().X, dialogPanel.Position.Y + 48);
        await PressAsync(dragStart);
        await MoveHeldAsync(dragStart + new Vector2(120, 80));
        Check("r108 Store dialog: title-band press-move does NOT move the modal or the store",
            overlay.HasDialog && Near(backdrop.Position, Vector2.Zero));
        await ReleaseAsync();
        await Frames(2);
        var dialogAfter = await Shot("store_dialog_after_drag_attempt");
        Check("Store dialog: drag-attempt screenshot captured", dialogAfter != null && dialogBefore != null);

        // OK at the fixed rect resolves the modal; store/backdrop remain at origin.
        await ClickAsync(button0.GetCenter());
        await Frames(3);
        Check("Store dialog: OK at its fixed rect resolves modal", !overlay.HasDialog, $"hasDialog={overlay.HasDialog}");
        Check("Store dialog: closing modal leaves the backdrop at origin", Near(backdrop.Position, Vector2.Zero));

        // Back at its fixed rect still closes the store.
        await ClickAsync(back.GetCenter());
        await Frames(3);
        Check("Store: Back at fixed rect closes store after all click-through tests", !GodotObject.IsInstanceValid(overlay));

        var reopened = new StoreScreenOverlay { Name = "R87Store2", Assets = _startup, Profile = _profile };
        AddChild(reopened);
        await Frames(3);
        Check("Store: newly opened store starts with backdrop at origin (no drag state)",
            Near(((Control)Raw(reopened, "_backdrop")!).Position, Vector2.Zero) &&
            typeof(StoreScreenOverlay).GetField("_screenDrag", F) == null);
        reopened.ForceCloseStore();
        await Frames(3);
    }

    private async Task RunAsync()
    {
        try
        {
            RunPureStateTests();
            _profilePath = Path.Combine(_out, "profiles", "r87-menu-profile.json");
            Directory.CreateDirectory(Path.GetDirectoryName(_profilePath)!);
            if (File.Exists(_profilePath)) File.Delete(_profilePath);
            OS.SetEnvironment("PVZ_PROFILE_PATH", _profilePath);
            var data = GameDataLoader.LoadEmbedded();
            _profile = UserProfileStore.LoadOrCreate(newProfileName: "R87Menu");
            _profile.Name = "R87Menu";
            _profile.Language = "en";
            _profile.Level = 50;
            _profile.AdventureFinished = true;
            _profile.Purchases = 0;
            _profile.Coins = 0;
            _profile.CoinsEarnedTotal = 0;
            _profile.DidntPurchasePacketUpgrade = 0;
            _profile.Unlocks = data.Plants.Select(p => p.Id).Append("SHOVEL").Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            _profile.SeenPlants = data.Plants.Select(p => p.Id).ToList();
            _profile.SeenZombies = AlmanacCatalog.Embedded.Zombies.Select(z => z.Id).ToList();
            UserProfileStore.SetLanguage(_profile, "en");
            UserProfileStore.Save(_profile);
            _startup = new StartupAssets();
            _startup.Validate();
            _menu = _startup.MenuLayer ?? throw new InvalidOperationException("MenuLayer missing");
            // Synthetic PushInput does not move the OS pointer; park the real pointer outside every
            // dialog and flush its motion before mixing it with the synthetic hit tests.
            Input.WarpMouse(new Vector2(10, 590));
            await Frames(6);
            await RunOptionsAsync();
            await RunHelpAsync();
            await RunProfileAsync();
            await RunAlmanacAsync();
            await RunStoreAsync();
            Input.WarpMouse(new Vector2(10, 590));
            await Frames(2);
            GD.Print($"R87MENU SUMMARY checks={_checks} failures={_failures}");
            GetTree().Quit(_failures == 0 && _checks > 0 ? 0 : 1);
        }
        catch (Exception ex)
        {
            GD.PrintErr("R87MENU FATAL " + ex);
            GetTree().Quit(2);
        }
    }
}
