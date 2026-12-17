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
/// r87-dialogs real-window probe for the shared DialogDrag helper and the menu-hosted popups:
/// Browser OptionsOverlay, HelpNoteOverlay, ProfileDialogOverlay, AlmanacOverlay and
/// StoreScreenOverlay (whole store + its purchase/error confirmation dialog).
/// Uses real 800x600 Windows window + Viewport.PushInput mouse press/move/release and PNGs.
/// </summary>
public partial class R87MenuDragProbe : Node2D
{
    private const BindingFlags F = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;
    private string _out = "work/r87-dialogs/out/menu";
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

    private async Task DragAsync(Vector2 from, Vector2 to, bool steps = false)
    {
        await PressAsync(from);
        if (steps)
        {
            for (var i = 1; i <= 4; i++) await MoveHeldAsync(from.Lerp(to, i / 4f));
        }
        else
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
        var d = new DialogDrag();
        var rect = new Rect2(100, 100, 300, 200);
        var view = new Vector2(800, 600);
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
    }

    // ------------------------------------------------------------------ OptionsOverlay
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

    // ------------------------------------------------------------------ HelpNoteOverlay
    private async Task RunHelpAsync()
    {
        var overlay = new HelpNoteOverlay { Name = "R87Help", Assets = _menu };
        AddChild(overlay);
        await Frames(2);
        var ready = await WaitUntil(() => GodotObject.IsInstanceValid(overlay) && overlay.FadeTicksRemaining == 0, 8);
        Check("HelpNote: real fade completes before drag test", ready, $"remaining={(GodotObject.IsInstanceValid(overlay) ? overlay.FadeTicksRemaining : -1)}");
        Check("HelpNote: opens at default offset zero", overlay.DialogDragOffset == Vector2.Zero);
        var before = await Shot("help_before");
        var button = overlay.MainButtonRect;

        // Main Menu button is a child widget: press+move does not drag and release outside does not close.
        await PressAsync(button.GetCenter());
        await MoveHeldAsync(button.GetCenter() + new Vector2(0, -70));
        Check("HelpNote: Main Menu press+move does not start dialog drag", overlay.DialogDragOffset == Vector2.Zero && !overlay.DialogDragging);
        await ReleaseAsync();
        await Frames(2);
        Check("HelpNote: release outside Main Menu keeps overlay alive", GodotObject.IsInstanceValid(overlay));

        // Anywhere else on the paper/background drags; 800x600 surface overhang is +-8.
        await DragAsync(new Vector2(450, 200), new Vector2(480, 180));
        Check("HelpNote: background drag clamps to +8,-8 for 800x600 popup", overlay.DialogDragOffset == new Vector2(8, -8) && !overlay.DialogDragging,
            $"offset={overlay.DialogDragOffset}");
        var after = await Shot("help_after_drag");
        var changed = Diff(before, after);
        Check("HelpNote: real screen pixels changed after paper drag", changed > 1000, $"changedPixels={changed}");

        var shiftedButton = button.GetCenter() + overlay.DialogDragOffset;
        await ClickAsync(shiftedButton);
        await Frames(3);
        Check("HelpNote: shifted Main Menu button closes after drag", !GodotObject.IsInstanceValid(overlay));

        var reopened = new HelpNoteOverlay { Name = "R87Help2", Assets = _menu };
        AddChild(reopened);
        await Frames(2);
        Check("HelpNote: reopened overlay starts at default offset zero", reopened.DialogDragOffset == Vector2.Zero);
        reopened.QueueFree();
        await Frames(2);
    }

    // ------------------------------------------------------------------ ProfileDialogOverlay
    private async Task RunProfileAsync()
    {
        var overlay = new ProfileDialogOverlay { Name = "R87Profile", Assets = _startup };
        AddChild(overlay);
        await Frames(3);
        Check("Profile: opens UserList at default offset zero", overlay.ModeName == "UserList" && overlay.DialogDragOffset == Vector2.Zero,
            $"mode={overlay.ModeName} rect={overlay.ProbeDialogRect}");
        var dialog = overlay.ProbeDialogRect;
        var cancel = overlay.ProbeButtonRect(ProfileDialogOverlay.DialogAction.Cancel);
        var before = await Shot("profile_list_before");

        // Stone button child: press on Cancel + move away -> no drag, no activation.
        await PressAsync(cancel.GetCenter());
        await MoveHeldAsync(cancel.GetCenter() + new Vector2(0, -70));
        Check("Profile: Cancel press+move does not start dialog drag", overlay.DialogDragOffset == Vector2.Zero && !overlay.DialogDragging);
        await ReleaseAsync();
        await Frames(2);
        Check("Profile: release away from Cancel keeps UserDialog open", GodotObject.IsInstanceValid(overlay) && overlay.ModeName == "UserList");

        // Title band background drags the whole UserDialog.
        var start = new Vector2(dialog.GetCenter().X, dialog.Position.Y + 108);
        await DragAsync(start, start + new Vector2(50, 30));
        Check("Profile: title-band drag moves UserDialog by (50,30)", overlay.DialogDragOffset == new Vector2(50, 30) && !overlay.DialogDragging,
            $"offset={overlay.DialogDragOffset} start={start}");
        var after = await Shot("profile_list_after_drag");
        var changed = Diff(before, after);
        Check("Profile: real screen pixels changed after drag", changed > 3000, $"changedPixels={changed}");

        // Hit test follows the dragged top dialog: shifted Cancel closes the real overlay.
        await ClickAsync(cancel.GetCenter() + overlay.DialogDragOffset);
        await Frames(3);
        Check("Profile: shifted Cancel button closes UserDialog after drag", !GodotObject.IsInstanceValid(overlay));

        // Mode change creates a fresh centered dialog: drag reset; edit child is excluded.
        var overlay2 = new ProfileDialogOverlay { Name = "R87Profile2", Assets = _startup };
        AddChild(overlay2);
        await Frames(3);
        overlay2.ProbeActivateAction("Rename");
        await Frames(2);
        Check("Profile: Rename mode opens at default offset zero", overlay2.ModeName == "RenameUser" && overlay2.DialogDragOffset == Vector2.Zero,
            $"mode={overlay2.ModeName} rect={overlay2.ProbeDialogRect} edit={overlay2.ProbeEditRect}");
        var edit = overlay2.ProbeEditRect;
        await DragAsync(edit.GetCenter(), edit.GetCenter() + new Vector2(30, 20));
        Check("Profile: name Edit child press+move never drags the dialog", overlay2.DialogDragOffset == Vector2.Zero &&
            overlay2.ModeName == "RenameUser", $"offset={overlay2.DialogDragOffset} edit={edit}");
        var renameDialog = overlay2.ProbeDialogRect;
        var renameStart = new Vector2(renameDialog.GetCenter().X, renameDialog.Position.Y + 110);
        await DragAsync(renameStart, renameStart + new Vector2(30, 20));
        Check("Profile: Rename title-band drag moves dialog by (30,20)", overlay2.DialogDragOffset == new Vector2(30, 20),
            $"offset={overlay2.DialogDragOffset} start={renameStart} rect={renameDialog}");
        var renameAfter = await Shot("profile_rename_after_drag");
        Check("Profile: Rename dragged screenshot captured", renameAfter != null);
        overlay2.ProbeActivateAction("Cancel");
        await Frames(2);
        Check("Profile: returning to UserList mode resets the new dialog to offset zero",
            overlay2.ModeName == "UserList" && overlay2.DialogDragOffset == Vector2.Zero, $"mode={overlay2.ModeName} offset={overlay2.DialogDragOffset}");
        overlay2.QueueFree();
        await Frames(2);

        var reopened = new ProfileDialogOverlay { Name = "R87Profile3", Assets = _startup };
        AddChild(reopened);
        await Frames(2);
        Check("Profile: reopened UserDialog starts at default offset zero", reopened.DialogDragOffset == Vector2.Zero && reopened.ModeName == "UserList");
        reopened.QueueFree();
        await Frames(2);
    }

    // ------------------------------------------------------------------ AlmanacOverlay
    private async Task RunAlmanacAsync()
    {
        var overlay = new AlmanacOverlay { Name = "R87Almanac", Assets = _startup, Profile = _profile };
        AddChild(overlay);
        await Frames(4);
        Check("Almanac: opens Index at default offset zero", overlay.Page == AlmanacPage.Index && overlay.DialogDragOffset == Vector2.Zero,
            $"page={overlay.Page} offset={overlay.DialogDragOffset}");
        var before = await Shot("almanac_index_before");

        // Button child: press on View Plants + drag off must not move dialog nor switch page.
        await PressAsync(AlmanacOverlay.PlantsButtonRect.GetCenter());
        await MoveHeldAsync(AlmanacOverlay.PlantsButtonRect.GetCenter() + new Vector2(0, -80));
        Check("Almanac: button press+move does not start dialog drag or change page",
            overlay.DialogDragOffset == Vector2.Zero && overlay.Page == AlmanacPage.Index && !overlay.DialogDragging);
        await ReleaseAsync();
        await Frames(2);
        Check("Almanac: button release outside still does not change page", overlay.Page == AlmanacPage.Index && overlay.DialogDragOffset == Vector2.Zero);

        // Non-control index background drags all layers; full-screen dialog clamps to +8,+8.
        await PressAsync(new Vector2(400, 200));
        await MoveHeldAsync(new Vector2(430, 230));
        Check("Almanac: background press-move drags to +8,+8", overlay.DialogDragging && overlay.DialogDragOffset == new Vector2(8, 8),
            $"dragging={overlay.DialogDragging} offset={overlay.DialogDragOffset}");
        Check("Almanac: all three visual layers moved by same offset",
            Near(((Control)Raw(overlay, "_layerBack")!).Position, new Vector2(8, 8)) &&
            Near(((Control)Raw(overlay, "_liveClip")!).Position, new Vector2(8, 8)) &&
            Near(((Control)Raw(overlay, "_layerFront")!).Position, new Vector2(8, 8)));
        var during = await Shot("almanac_index_dragging");
        await ReleaseAsync();
        await Frames(2);
        Check("Almanac: release keeps offset (8,8) on Index", overlay.Page == AlmanacPage.Index && overlay.DialogDragOffset == new Vector2(8, 8));
        var after = await Shot("almanac_index_after");
        var changed = Diff(before, after);
        Check("Almanac: real screen pixels changed after drag", changed > 5000, $"changedPixels={changed}");

        // MouseUp page switch uses shifted coordinates.
        await ClickAsync(AlmanacOverlay.PlantsButtonRect.GetCenter() + overlay.DialogDragOffset);
        await Frames(3);
        Check("Almanac: shifted View Plants button switches to Plants page", overlay.Page == AlmanacPage.Plants,
            $"page={overlay.Page} offset={overlay.DialogDragOffset}");
        Check("Almanac: page switch keeps the same dragged dialog position", overlay.DialogDragOffset == new Vector2(8, 8));
        Check("Almanac: Plants page keeps live stage and all visual layers registered to dragged position",
            Near(((Control)Raw(overlay, "_liveClip")!).Position, new Vector2(8, 8)) &&
            Near(((Control)Raw(overlay, "_layerBack")!).Position, new Vector2(8, 8)) &&
            Near(((Control)Raw(overlay, "_layerFront")!).Position, new Vector2(8, 8)),
            $"live={((Control)Raw(overlay, "_liveClip")!).Position} back={((Control)Raw(overlay, "_layerBack")!).Position}");

        // Second drag on Plants title band (left edge touch region), clamped to -8,-8.
        var plantsBefore = await Shot("almanac_plants_after_page");
        await DragAsync(new Vector2(458, 78), new Vector2(410, 60));
        Check("Almanac: Plants-page title drag reaches clamp (-8,-8)", overlay.DialogDragOffset == new Vector2(-8, -8) && overlay.Page == AlmanacPage.Plants,
            $"offset={overlay.DialogDragOffset} page={overlay.Page}");
        var plantsAfter = await Shot("almanac_plants_after_drag");
        var plantsChanged = Diff(plantsBefore, plantsAfter);
        Check("Almanac: Plants page pixels changed after second drag", plantsChanged > 5000, $"changedPixels={plantsChanged}");
        Check("Almanac: Plants live stage followed the second drag offset (-8,-8)",
            Near(((Control)Raw(overlay, "_liveClip")!).Position, new Vector2(-8, -8)) &&
            Near(((Control)Raw(overlay, "_layerFront")!).Position, new Vector2(-8, -8)) &&
            Near(((Control)Raw(overlay, "_layerBack")!).Position, new Vector2(-8, -8)),
            $"live={((Control)Raw(overlay, "_liveClip")!).Position} front={((Control)Raw(overlay, "_layerFront")!).Position}");

        await ClickAsync(AlmanacOverlay.IndexButtonRect.GetCenter() + overlay.DialogDragOffset);
        await Frames(3);
        Check("Almanac: shifted Index button returns to Index", overlay.Page == AlmanacPage.Index && overlay.DialogDragOffset == new Vector2(-8, -8),
            $"page={overlay.Page} offset={overlay.DialogDragOffset}");
        Check("Almanac: returning to Index keeps live stage and layers at dragged position",
            Near(((Control)Raw(overlay, "_liveClip")!).Position, new Vector2(-8, -8)) &&
            Near(((Control)Raw(overlay, "_layerBack")!).Position, new Vector2(-8, -8)) &&
            Near(((Control)Raw(overlay, "_layerFront")!).Position, new Vector2(-8, -8)));

        // Zombies page uses a clipped live stage whose base position is the zombie window rect;
        // the drag offset must be added to that page-local base, not replace it.
        await ClickAsync(AlmanacOverlay.ZombiesButtonRect.GetCenter() + overlay.DialogDragOffset);
        await Frames(3);
        var layout = AlmanacCatalog.Embedded.Layout;
        var zombieLiveBase = new Vector2(layout.ZombiePositionX - 42f, layout.ZombiePositionY - 51f);
        Check("Almanac: shifted View Zombies button switches to Zombies page at same dragged position",
            overlay.Page == AlmanacPage.Zombies && overlay.DialogDragOffset == new Vector2(-8, -8),
            $"page={overlay.Page} offset={overlay.DialogDragOffset}");
        Check("Almanac: Zombies live stage stays inside its dragged window (base window rect + offset)",
            Near(((Control)Raw(overlay, "_liveClip")!).Position, zombieLiveBase + overlay.DialogDragOffset) &&
            Near(((Control)Raw(overlay, "_layerBack")!).Position, overlay.DialogDragOffset) &&
            Near(((Control)Raw(overlay, "_layerFront")!).Position, overlay.DialogDragOffset),
            $"live={((Control)Raw(overlay, "_liveClip")!).Position} expected={zombieLiveBase + overlay.DialogDragOffset} base={zombieLiveBase}");
        var zombieShot = await Shot("almanac_zombies_after_drag");
        Check("Almanac: Zombies dragged screenshot captured", zombieShot != null);
        await ClickAsync(AlmanacOverlay.CloseButtonRect.GetCenter() + overlay.DialogDragOffset);
        await Frames(3);
        Check("Almanac: shifted Close button closes after drag", !GodotObject.IsInstanceValid(overlay));

        var reopened = new AlmanacOverlay { Name = "R87Almanac2", Assets = _startup, Profile = _profile };
        AddChild(reopened);
        await Frames(4);
        Check("Almanac: reopened dialog starts at default offset zero and layers at origin",
            reopened.DialogDragOffset == Vector2.Zero && Near(((Control)Raw(reopened, "_layerBack")!).Position, Vector2.Zero) &&
            Near(((Control)Raw(reopened, "_layerFront")!).Position, Vector2.Zero));
        reopened.QueueFree();
        await Frames(3);
    }

    // ------------------------------------------------------------------ StoreScreenOverlay
    private async Task RunStoreAsync()
    {
        var overlay = new StoreScreenOverlay { Name = "R87Store", Assets = _startup, Profile = _profile };
        AddChild(overlay);
        await Frames(2);
        var ready = await WaitUntil(() => GodotObject.IsInstanceValid(overlay) && overlay.IsInteractive, 8);
        Check("Store: real overlay reaches interactive state", ready, $"page={overlay.Page} ticks={overlay.StoreTimeTicks} valid={GodotObject.IsInstanceValid(overlay)}");
        Check("Store: opens with both drag offsets zero", overlay.ScreenDragOffset == Vector2.Zero && overlay.DialogDragOffset == Vector2.Zero);
        var back = StoreScreenOverlay.BackButtonRect;
        var before = await Shot("store_before");

        // Back button is a child widget: press+move off does not drag and does not activate on release.
        await PressAsync(back.GetCenter());
        await MoveHeldAsync(new Vector2(465, 480));
        Check("Store: Back press+move does not start dialog drag", overlay.ScreenDragOffset == Vector2.Zero && !overlay.ScreenDragging);
        await ReleaseAsync();
        await Frames(2);
        Check("Store: release away from Back keeps store open", GodotObject.IsInstanceValid(overlay) && overlay.ScreenDragOffset == Vector2.Zero);

        // Drag entire store surface from a non-control background point.
        await DragAsync(new Vector2(100, 100), new Vector2(130, 125));
        Check("Store: background drag clamps whole 800x600 surface to (8,8)", overlay.ScreenDragOffset == new Vector2(8, 8) && !overlay.ScreenDragging,
            $"offset={overlay.ScreenDragOffset}");
        var backdrop = (Control)Raw(overlay, "_backdrop")!;
        Check("Store: backdrop/Dave child layer follows the same screen offset", Near(backdrop.Position, new Vector2(8, 8)), $"backdrop={backdrop.Position}");
        var after = await Shot("store_after_drag");
        var changed = Diff(before, after);
        Check("Store: real screen pixels changed after store drag", changed > 5000, $"changedPixels={changed}");

        // Find a visible Available item; clicking it at shifted screen position opens the insufficient-funds dialog.
        var slot = -1;
        for (var i = 0; i < 8; i++)
        {
            var candidate = overlay.GetItemAtSlot(i);
            if (candidate != null && overlay.GetStatus(candidate) == StoreItemStatus.Available) { slot = i; break; }
        }
        Check("Store: an Available item slot exists for click-through test", slot >= 0, $"slot={slot} coins={_profile.Coins}");
        var itemCenter = StoreScreenOverlay.GetItemClickRect(slot).GetCenter() + overlay.ScreenDragOffset;
        await ClickAsync(itemCenter);
        await Frames(2);
        Check("Store: shifted item click opens modal confirmation", overlay.HasDialog, $"dialog={overlay.DialogTitle} slot={slot}");
        Check("Store: new modal starts centered (dialog offset zero) while store stays at (8,8)",
            overlay.DialogDragOffset == Vector2.Zero && overlay.ScreenDragOffset == new Vector2(8, 8),
            $"dialogOffset={overlay.DialogDragOffset} screenOffset={overlay.ScreenDragOffset}");
        var dialogBefore = await Shot("store_dialog_before");

        // OK button child of modal: press+move out must not drag or resolve.
        var button0 = overlay.GetDialogButtonRect(0);
        await PressAsync(button0.GetCenter());
        await MoveHeldAsync(button0.GetCenter() + new Vector2(0, -80));
        Check("Store dialog: OK press+move does not start dialog drag", overlay.DialogDragOffset == Vector2.Zero && !overlay.DialogDragging && overlay.HasDialog);
        await ReleaseAsync();
        await Frames(2);
        Check("Store dialog: release away from OK keeps confirmation open", overlay.HasDialog && overlay.DialogDragOffset == Vector2.Zero);

        // Drag the dialog itself by title/background. Only the modal moves; store + dim stay put.
        var dialogPanel = (Rect2)Raw(overlay, "DialogPanelRect")!;
        var dragStart = new Vector2(dialogPanel.GetCenter().X, dialogPanel.Position.Y + 48);
        await DragAsync(dragStart, dragStart + new Vector2(40, 25));
        Check("Store dialog: title-band drag moves modal by (40,25)", overlay.DialogDragOffset == new Vector2(40, 25) && !overlay.DialogDragging,
            $"offset={overlay.DialogDragOffset} start={dragStart}");
        Check("Store dialog: store screen does not move while modal is dragged", overlay.ScreenDragOffset == new Vector2(8, 8));
        Check("Store dialog: backdrop stays at store screen offset while modal moves", Near(backdrop.Position, new Vector2(8, 8)));
        var dialogAfter = await Shot("store_dialog_after_drag");
        var dialogChanged = Diff(dialogBefore, dialogAfter);
        Check("Store dialog: real screen pixels changed after modal drag", dialogChanged > 3000, $"changedPixels={dialogChanged}");

        // Shifted OK resolves the modal; both offsets afterwards: dialog reset zero, store retained.
        await ClickAsync(button0.GetCenter() + overlay.DialogDragOffset);
        await Frames(3);
        Check("Store dialog: shifted OK resolves modal", !overlay.HasDialog, $"hasDialog={overlay.HasDialog}");
        Check("Store dialog: closing modal resets dialog offset zero and preserves store offset",
            overlay.DialogDragOffset == Vector2.Zero && overlay.ScreenDragOffset == new Vector2(8, 8),
            $"dialogOffset={overlay.DialogDragOffset} screenOffset={overlay.ScreenDragOffset}");

        // Reopen at same shifted store: fresh modal defaults to zero; stationary OK click works.
        await ClickAsync(itemCenter);
        await Frames(2);
        var reopenedModal = overlay.HasDialog && overlay.DialogDragOffset == Vector2.Zero;
        Check("Store dialog: reopening presents a fresh centered modal (offset zero, no accumulation)", reopenedModal,
            $"hasDialog={overlay.HasDialog} dialogOffset={overlay.DialogDragOffset}");
        await ClickAsync(overlay.GetDialogButtonRect(0).GetCenter());
        await Frames(3);
        Check("Store dialog: un-dragged OK still resolves reopened modal", !overlay.HasDialog && overlay.DialogDragOffset == Vector2.Zero);

        // Store Back button at its shifted position still closes the store.
        await ClickAsync(back.GetCenter() + overlay.ScreenDragOffset);
        await Frames(3);
        Check("Store: shifted Back button closes store after all drag/click-through tests", !GodotObject.IsInstanceValid(overlay));

        var reopened = new StoreScreenOverlay { Name = "R87Store2", Assets = _startup, Profile = _profile };
        AddChild(reopened);
        await Frames(3);
        Check("Store: newly opened store starts again at zero screen/dialog offsets",
            reopened.ScreenDragOffset == Vector2.Zero && reopened.DialogDragOffset == Vector2.Zero);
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
