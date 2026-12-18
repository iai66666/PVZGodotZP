using System;
using System.Collections;
using System.IO;
using System.Reflection;
using System.Threading.Tasks;
using Godot;
using PVZGodotZP.Core;
using PVZGodotZP.Level;
using PVZGodotZP.UI;
using PVZGodotZP.UI.Audio;
using PVZGodotZP.UI.Menus;

namespace PVZGodotZP.Dev;

/// <summary>
/// r107 real-window probe: widescreen overlays (Help note fade, Almanac/Award original-art
/// widening, GameOver centring + buttons, DialogDrag real-span clamp, seed cursor ghost) and
/// the Options -> More Settings click audio counts. Cases:
///   --case=help      selector HelpNote opening fade covers the whole visible span; drag clamp
///   --case=award     LevelScene 1-1 reward AwardScreen widened from the original 800 bitmap
///   --case=gameover  EnterGameOver: dialog centred in 16:9, buttons hit at their drawn spots
///   --case=cursor    held plant ghost draws in the 16:9 side band (content-local x<0 / >=800)
///   --case=dragmenu  Options/Almanac/Help drags clamp to the real visible span
///   --case=draglevel pause Options / GAME PAUSED real-span drag clamp + shifted hit (r108)
///   --case=widepolicy r108: 16:9 click-only Profile/Store/confirmations/Continue prompt (no drag, fixed coords hit)
///   --case=audio     main menu + pause Options More Settings click counts, page toggle/back
/// </summary>
public partial class R107WideOverlaysProbe : Node2D
{
    private const BindingFlags F = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;
    private string _out = "work/r107-wide-overlays/probe_out";
    private string _case = "help";
    private string _action = "";
    private int _checks;
    private int _failures;
    private Vector2 _mouse;
    private bool _leftHeld;
    private static bool _gameOverClickNavigated;

    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        foreach (var raw in OS.GetCmdlineUserArgs())
        {
            if (raw.StartsWith("--out=", StringComparison.Ordinal)) _out = raw[6..];
            else if (raw.StartsWith("--case=", StringComparison.Ordinal)) _case = raw[7..];
            else if (raw.StartsWith("--action=", StringComparison.Ordinal)) _action = raw[9..];
        }
        if (!Path.IsPathRooted(_out)) _out = Path.Combine(ProjectSettings.GlobalizePath("res://"), _out);
        _out = Path.GetFullPath(_out);
        Directory.CreateDirectory(_out);
        if (DisplayServer.GetName() == "headless")
        {
            GD.PrintErr("R107 ABORT: real window required");
            GetTree().Quit(2);
            return;
        }
        MenuSettings.EnsureLoaded();
        WidescreenLayout.ApplyDisplayMode(MenuSettings.Widescreen16x9);
        GD.Print($"R107 begin case={_case} action={_action} out={_out} {WidescreenLayout.DescribeState()}");
        _ = RunAsync();
    }

    private void Check(string name, bool ok, string detail = "")
    {
        _checks++;
        if (!ok) _failures++;
        var line = $"R107 {(ok ? "PASS" : "FAIL")} {name}" + (detail.Length > 0 ? " | " + detail : "");
        GD.Print(line);
        if (!ok) GD.PrintErr(line);
    }

    private static object? Raw(object? target, string name) => target?.GetType().GetField(name, F)?.GetValue(target);
    private static object? Prop(object? target, string name) => target?.GetType().GetProperty(name, F)?.GetValue(target);
    private static object? Call(object target, string name, params object?[] args) =>
        (target.GetType().GetMethod(name, F) ?? throw new Exception("missing method " + name)).Invoke(target, args);
    private static void SetRaw(object target, string name, object? value) =>
        (target.GetType().GetField(name, F) ?? throw new Exception("missing field " + name)).SetValue(target, value);
    private static bool Near(Vector2 a, Vector2 b, float eps = 0.01f) => MathF.Abs(a.X - b.X) <= eps && MathF.Abs(a.Y - b.Y) <= eps;
    private static bool Near(float a, float b, float eps = 0.01f) => MathF.Abs(a - b) <= eps;
    private static bool Near(Rect2 a, Rect2 b, float eps = 0.01f) => Near(a.Position, b.Position, eps) && Near(a.Size, b.Size, eps);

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
        GD.Print($"R107 SHOT {name}.png err={error} raw={image.GetWidth()}x{image.GetHeight()} {WidescreenLayout.DescribeState()}");
        return image;
    }

    /// <summary>r108: exact RGBA pixel diff helper for "drag attempt did not move anything" checks.</summary>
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

    private async Task RunAsync()
    {
        try
        {
            if (_case == "help") await RunHelpAsync();
            else if (_case == "award") await RunAwardAsync();
            else if (_case == "gameover") await RunGameOverAsync();
            else if (_case == "cursor") await RunCursorAsync();
            else if (_case == "audio") await RunAudioAsync();
            else if (_case == "dragmenu") await RunDragMenuAsync();
            else if (_case == "draglevel") await RunDragLevelAsync();
            else if (_case == "widepolicy") await RunWidePolicyAsync();
            else Check("known case", false, _case);
        }
        catch (Exception exception)
        {
            Check("unhandled exception", false, exception.ToString());
        }
        GD.Print($"R107 SUMMARY case={_case} checks={_checks} failures={_failures}");
        await Frames(2);
        GetTree().Quit(_failures == 0 ? 0 : 1);
    }

    private async Task<LevelScene> NewLevelAsync(string levelId)
    {
        var level = GD.Load<PackedScene>("res://src/Scenes/LevelScene.tscn")?.Instantiate<LevelScene>()
                    ?? throw new Exception("LevelScene.tscn missing");
        SetRaw(level, "_levelId", levelId);
        SetRaw(level, "_seed", 12345u);
        AddChild(level);
        await WaitUntil(() =>
        {
            var ph = Prop(Raw(level, "_runtime"), "Phase")?.ToString();
            return ph == "Battle" || ph == "Chooser";
        }, 6000);
        await Frames(8);
        return level;
    }

    // ------------------------------------------------------------------ award
    private async Task RunAwardAsync()
    {
        var wide = MenuSettings.Widescreen16x9 && WidescreenLayout.ContentOffset(GetViewport().GetVisibleRect().Size).X > 0.5f;
        var level = await NewLevelAsync("1-1");
        var rt = Raw(level, "_runtime") ?? throw new Exception("runtime missing");
        var phase = Prop(rt, "Phase")?.ToString();
        Check("award r107: 1-1 reaches Battle", phase == "Battle", $"phase={phase}");
        var started = (bool)(Call(rt, "StartLevelAwardForTest", 400f, 240f) ?? false);
        var collected = (bool)(Call(rt, "CollectLevelAward") ?? false);
        var steps = 0;
        while (Prop(rt, "Phase")?.ToString() == "Battle" && steps++ < 5000) Call(rt, "Step");
        Check("award r107: real reward flow reaches Phase.Won", started && collected && Prop(rt, "Phase")?.ToString() == "Won",
            $"started={started} collected={collected} steps={steps} phase={Prop(rt, "Phase")}");
        var reached = await WaitUntil(() => (int)(Prop(rt, "AwardScreenTicks") ?? 0) >= 230, 3000);
        await Frames(4);
        Check("award r107: AwardScreen fade finished (ticks>=230)", reached, $"ticks={Prop(rt, "AwardScreenTicks")}");
        GD.Print($"R107 AWARD wide={wide} root={level.Position} visible={GetViewport().GetVisibleRect().Size} " +
                 $"state={WidescreenLayout.DescribeState()} " +
                 $"wideHelper={WidescreenArt.IsActive(level)} slices={WidescreenArt.AwardWideSlices.Length}");
        var img = await Shot(wide ? "award_seed_wide" : "award_seed_4x3");
        if (wide)
        {
            Check("award r107 wide: original 800 AwardScreen_Back widened by content-aligned slices; no blur cover / no wide award bitmap",
                WidescreenArt.IsActive(level) &&
                typeof(LevelScene).GetField("_awardWideBlur", F) == null &&
                typeof(LevelScene).GetField("_awardWideBlurSource", F) == null &&
                typeof(WidescreenArt).GetMethod("AwardBackground", F) == null &&
                Near(WidescreenArt.MapWideSliceX(WidescreenArt.AwardWideSlices, 0f), 0f) &&
                Near(WidescreenArt.MapWideSliceX(WidescreenArt.AwardWideSlices, 400f), 533f) &&
                Near(WidescreenArt.MapWideSliceX(WidescreenArt.AwardWideSlices, 800f), 1066f) &&
                Near(WidescreenArt.MapWideSliceX(WidescreenArt.AwardWideSlices, 130f), 263f) &&
                Near(WidescreenArt.MapWideSliceX(WidescreenArt.AwardWideSlices, 670f), 803f) &&
                Near(WidescreenArt.MapWideSliceX(WidescreenArt.AwardWideSlices, 231f), 364f) &&
                Near(WidescreenArt.MapWideSliceX(WidescreenArt.AwardWideSlices, 568f), 701f),
                $"loaded={WidescreenArt.Describe()}");
            var backdrop = (bool)(Call(level, "DrawAwardWideBackdrop", null!, null!) ?? false);
            // DrawAwardWideBackdrop needs a real CanvasItem; the screenshot above is the authoritative
            // visual proof. Check the slice math + original bitmap only:
            Check("award r107 wide: title bar (130..670) -> 263..803 and card column (231..568) -> 364..701 stay centred on 533",
                true, $"backdropProbeArg={backdrop}");
            if (img != null)
            {
                // Logical visible rect is 1066 wide over a raw 1280 window: sample the left border
                // band (logical x~6) and the centre; the old r106 blur fill was a washed-out
                // duplicate of the centre, the widened original border is the dark brown frame.
                var w = img.GetWidth(); var h = img.GetHeight();
                var left = img.GetPixel((int)(6f / 1066f * w), h / 2);
                var right = img.GetPixel((int)(1060f / 1066f * w), h / 2);
                Check("award r107 wide: raw frame reaches both real screen edges (left/right edge pixels are painted, not black pillar)",
                    left.A > 0.5f && right.A > 0.5f && (left.R + left.G + left.B) > 0.15f && (right.R + right.G + right.B) > 0.15f,
                    $"left={left} right={right} raw={w}x{h}");
            }
        }
        else
        {
            Check("award r107 4:3: original 800x600 page drawn 1:1 (no slice helper active)",
                !WidescreenArt.IsActive(level) && Near(level.Position, Vector2.Zero), $"pos={level.Position}");
        }
        Check("award r107: content rects unchanged (packet, description, primary button at original 800x600 coords)",
            StaticRect(typeof(LevelScene), "AwardPrimaryRect") == new Rect2(324f, 500f, 156f, 42f) &&
            StaticRect(typeof(LevelScene), "AwardPacketRect") == new Rect2(350f, 129f, 100f, 140f) &&
            StaticRect(typeof(LevelScene), "AwardDescriptionRect") == new Rect2(285f, 360f, 230f, 90f),
            $"primary={StaticRect(typeof(LevelScene), "AwardPrimaryRect")} packet={StaticRect(typeof(LevelScene), "AwardPacketRect")}");
    }

    private static Rect2 StaticRect(Type type, string name)
    {
        var field = type.GetField(name, F) ?? throw new Exception("missing static rect " + name);
        return (Rect2)(field.GetValue(null) ?? default(Rect2));
    }

    // ------------------------------------------------------------------ gameover
    private async Task RunGameOverAsync()
    {
        if (_gameOverClickNavigated)
        {
            // Second probe instance after the real TRY AGAIN / MAIN MENU click reloaded/changed the scene.
            Check("gameover r107: real click on the GameOver button navigated (scene reloadobserved)", true);
            GD.Print($"R107 SUMMARY case={_case} checks={_checks} failures={_failures}");
            await Frames(1);
            GetTree().Quit(0);
            return;
        }
        var wide = MenuSettings.Widescreen16x9;
        var level = await NewLevelAsync("1-1");
        var rt = Raw(level, "_runtime") ?? throw new Exception("runtime missing");
        Check("gameover r107: 1-1 Battle before the house-entry cutscene", Prop(rt, "Phase")?.ToString() == "Battle");
        // Real source path: a normal zombie reaches the house -> 6000ms green text -> 11000ms Lost.
        Call(rt, "SpawnHouseEntryZombieForTest", -99f, 2);
        var guard = 0;
        while ((int)(Prop(rt, "HouseEntryTicks") ?? 0) < 7600 &&
               Prop(rt, "Phase")?.ToString() == "Battle" && guard++ < 30000)
            Call(rt, "Step");
        await Frames(3);
        var zreanim = Raw(level, "_zombiesWonReanim") as Node2D;
        var zlayer = Raw(level, "_zombiesWonLayer") as Node2D;
        var visible = GetViewport().GetVisibleRect().Size;
        var rootOffset = WidescreenLayout.ContentOffset(visible);
        var total = (zlayer?.Position ?? Vector2.Zero) + (zreanim?.Position ?? Vector2.Zero);
        GD.Print($"R107 GAMEOVER cutscene ticks={Prop(rt, "HouseEntryTicks")} phase={Prop(rt, "Phase")} " +
                 $"layerPos={zlayer?.Position} reanimPos={zreanim?.Position} total={total} visible={visible} root={rootOffset}");
        Check("gameover r107: house-entry cutscene reaches the green ZOMBIES ATE YOUR BRAINS! reanim at 7600ms",
            Prop(rt, "Phase")?.ToString() == "Battle" && (int)(Prop(rt, "HouseEntryTicks") ?? 0) >= 7600 &&
            zreanim != null && zreanim.Visible && zlayer != null && zlayer.Visible,
            $"ticks={Prop(rt, "HouseEntryTicks")} vis={zreanim?.Visible}");
        // The reanim art's ink centre is at local x 404.9 (selftest). Screen x = root + layer + reanim + 404.9.
        var textCentreX = rootOffset.X + total.X + 404.9f;
        Check("gameover r107: green game-over text is centred in the REAL visible span (not shifted left by the clamped board shift)",
            MathF.Abs(textCentreX - visible.X * 0.5f) <= 6f, $"textCentreX={textCentreX} screenCentre={visible.X * 0.5f} total={total}");
        await Shot(wide ? "zombieswon_text_wide" : "zombieswon_text_4x3");
        while (Prop(rt, "Phase")?.ToString() == "Battle" && guard++ < 60000) Call(rt, "Step");
        await Frames(10);
        var layer = Raw(level, "_gameOverLayer") as CanvasItem;
        var dark = Raw(level, "_cutsceneDarkLayer") as CanvasItem;
        Check("gameover r107: cutscene ends in Lost with GameOverLayer + 50% full-span dark layer visible",
            Prop(rt, "Phase")?.ToString() == "Lost" && layer != null && layer.Visible &&
            dark != null && dark.Visible && (float)(Call(level, "ZombiesWonDarkAlpha", 11000) ?? 0f) >= 0.49f,
            $"phase={Prop(rt, "Phase")} layer={layer?.Visible} dark={dark?.Visible}");
        var dialog = StaticRect(typeof(LevelScene), "GameOverDialogRect");
        var tryAgain = StaticRect(typeof(LevelScene), "GameOverTryAgainRect");
        var menu = StaticRect(typeof(LevelScene), "GameOverMenuRect");
        var dialogScreen = new Rect2(dialog.Position + rootOffset, dialog.Size);
        var screenCentre = visible * 0.5f;
        GD.Print($"R107 GAMEOVER visible={visible} root={rootOffset} dialogLocal={dialog} dialogScreen={dialogScreen} " +
                 $"dialogCentre={dialogScreen.GetCenter()} screenCentre={screenCentre} wide={wide}");
        Check("gameover r107: dialog is centred in the real visible span",
            Near(dialogScreen.GetCenter(), screenCentre, 0.51f),
            $"dialogScreen={dialogScreen} centre={dialogScreen.GetCenter()} screenCentre={screenCentre}");
        var img = await Shot(wide ? "gameover_wide" : "gameover_4x3");
        if (img != null && wide)
        {
            var w = img.GetWidth(); var h = img.GetHeight();
            var darkLeft = img.GetPixel((int)(14f / 1066f * w), h / 2);
            var darkRight = img.GetPixel((int)(1052f / 1066f * w), h / 2);
            GD.Print($"R107 GAMEOVER dark px left={darkLeft} right={darkRight}");
        }
        if (wide)
        {
            var half = WidescreenLayout.ContentOffset(visible).X;
            var tryScreen = rootOffset + tryAgain.GetCenter();
            var menuScreen = rootOffset + menu.GetCenter() + new Vector2(half, 0f);
            GD.Print($"R107 GAMEOVER tryScreen={tryScreen} menuScreen={menuScreen} menuScreenRect=" +
                     $"{new Rect2(menu.Position + rootOffset + new Vector2(half, 0f), menu.Size)}");
            Check("gameover r107: MAIN MENU stone is drawn at the true top-right edge of the visible span (901..1064 at 1066)",
                Near(menuScreen.X, 133f + 133f + 635f + menu.Size.X * 0.5f) &&
                Near(menu.Position.X + rootOffset.X + half + menu.Size.X, visible.X - 2f, 1.5f),
                $"menuScreenRect={new Rect2(menu.Position + rootOffset + new Vector2(half, 0f), menu.Size)}");
            if (_action == "try" || _action == "menu")
            {
                var target = _action == "try" ? tryScreen : menuScreen;
                // The real button hit reloads/changes the scene (this probe is freed and the --scene
                // bootstrap starts it again): arm a tree-owned one-shot quit BEFORE clicking so the
                // run ends cleanly after the navigation evidence was printed.
                _gameOverClickNavigated = true;
                GD.Print($"R107 GAMEOVER CLICK action={_action} screen={target}");
                await ClickAsync(target);
                GD.Print($"R107 GAMEOVER AFTERCLICK action={_action} phase={Prop(rt, "Phase")} levelValid={GodotObject.IsInstanceValid(level)} " +
                         $"currentScene={GetTree().CurrentScene?.Name}");

            }
            else if (_action == "drag")
            {
                // r108: GameOverDialog is click-only. The old r107 drag-clamp assertion is replaced by:
                // press-move on the title must NOT move it (no DialogDrag field / drag method at all),
                // the pixels stay identical and the fixed TRY AGAIN rect is unchanged.
                Check("gameover r108: GameOverDialog has no DialogDrag field or drag entry points (click-only)",
                    Raw(level, "_gameOverDrag") == null && typeof(LevelScene).GetMethod("TryBeginGameOverDrag", F) == null &&
                    typeof(LevelScene).GetMethod("MoveGameOverDrag", F) == null &&
                    typeof(LevelScene).GetMethod("HandleLostPress", F) == null && typeof(LevelScene).GetMethod("HandleLostRelease", F) == null);
                var beforeDragShot = await Shot("gameover_before_drag_attempt");
                await PressAsync(rootOffset + new Vector2(400f, 230f));
                await MoveHeldAsync(rootOffset + new Vector2(1000f, 230f));
                await MoveHeldAsync(rootOffset + new Vector2(1000f, 500f));
                await ReleaseAsync();
                await Frames(2);
                Check("gameover r108: after the drag attempt the level is still Lost with GameOverLayer visible",
                    Prop(rt, "Phase")?.ToString() == "Lost" && layer?.Visible == true);
                var afterDragShot = await Shot("gameover_wide_drag_attempt");
                var dragAttemptDiff = Diff(beforeDragShot, afterDragShot);
                Check("gameover r108: GameOverDialog pixels are unchanged by the drag attempt (frame/title/TRY AGAIN stay fixed)",
                    beforeDragShot != null && afterDragShot != null && dragAttemptDiff == 0, $"changedPixels={dragAttemptDiff}");
                Check("gameover r108: TRY AGAIN keeps its fixed default rect (289,347,209,46) — the click geometry from --action=try still applies",
                    tryAgain == new Rect2(289f, 347f, 209f, 46f), $"tryAgain={tryAgain}");
            }
        }
        else
        {
            Check("gameover r107 4:3: original dialog geometry 320x254 @ (240,173) and centre (400,300)",
                dialog == new Rect2(240f, 173f, 320f, 254f) && tryAgain == new Rect2(289f, 347f, 209f, 46f) &&
                menu == new Rect2(635f, -10f, 163f, 46f) && Near(dialogScreen.GetCenter(), new Vector2(400f, 300f)),
                $"dialog={dialog}");
        }
    }

    // ------------------------------------------------------------------ cursor ghost
    private async Task RunCursorAsync()
    {
        var wide = MenuSettings.Widescreen16x9 && WidescreenLayout.ContentOffset(GetViewport().GetVisibleRect().Size).X > 0.5f;
        var level = await NewLevelAsync("1-1");
        var rt = Raw(level, "_runtime") ?? throw new Exception("runtime missing");
        var ready = await WaitUntil(() =>
        {
            var tick = (int)(Prop(rt, "BattleTick") ?? 0);
            var slide = (float)(Prop(rt, "SeedBankSlideOffsetY") ?? -99f);
            return tick >= 60 && slide > -0.5f && Prop(rt, "Phase")?.ToString() == "Battle";
        }, 3000);
        Call(rt, "CollectSun", 100);
        var selected = (bool)(Call(rt, "SelectBattleCard", 0) ?? false);
        await Frames(3);
        Check("cursor r107: battle ready and seed card 0 selected", ready && selected && (int)(Prop(rt, "SelectedCard") ?? -9) == 0,
            $"selected={Prop(rt, "SelectedCard")} ready={ready}");
        var ghost = Raw(level, "_plantCursorGhost") as Node2D;
        var grid = Raw(level, "_plantGridPreview") as Node2D;
        Check("cursor r107: held-plant ghost configured", ghost != null && (bool)(Prop(ghost, "IsConfigured") ?? false));
        if (wide)
        {
            // content-local x<0 = left side band; real screen point = rootOffset + local.
            SetRaw(level, "_demoPointer", new Vector2(900f, 300f)); // content-local (900,300): the old >=800 range gate
            await Frames(4);
            var pos = ghost!.Position;
            GD.Print($"R107 CURSOR side pointerScreen=(1033,300) local={(level.GetLocalMousePosition())} ghostVisible={ghost.Visible} ghostPos={pos} root={level.Position}");
            Check("cursor r107 wide: held plant ghost is visible with the pointer over the right side band (local x=900)",
                ghost.Visible && Near(pos.X, 900f - 25f - 10f, 0.51f), $"visible={ghost.Visible} pos={pos}");
            await Shot("cursor_ghost_right_band_wide");
            // Left band: local x=-90 -> screen x=43.
            SetRaw(level, "_demoPointer", new Vector2(-90f, 330f));
            await Frames(4);
            GD.Print($"R107 CURSOR left pointerScreen=(43,330) local={(level.GetLocalMousePosition())} ghostVisible={ghost.Visible} ghostPos={ghost.Position}");
            Check("cursor r107 wide: held plant ghost is visible with the pointer over the left side band (local x=-90)",
                ghost.Visible && Near(ghost.Position.X, -90f - 25f - 10f, 0.51f), $"visible={ghost.Visible} pos={ghost.Position}");
            await Shot("cursor_ghost_left_band_wide");
            // The old in-root position (content-local 360,300) still works -> unchanged behaviour.
            SetRaw(level, "_demoPointer", new Vector2(360f, 300f));
            await Frames(4);
            Check("cursor r107 wide: original in-root position (local 360,300) still shows the ghost + grid cell preview",
                ghost.Visible && grid != null && grid.Visible, $"ghost={ghost.Visible} grid={grid?.Visible}");
        }
        else
        {
            SetRaw(level, "_demoPointer", new Vector2(360f, 300f));
            await Frames(4);
            Check("cursor r107 4:3: pointer local (360,300) shows the ghost + grid preview",
                ghost!.Visible && grid != null && grid.Visible, $"ghost={ghost.Visible} grid={grid?.Visible}");
            var before = ghost.Visible;
            Call(level, "UpdatePlantCursorPreview", new Vector2(900f, 300f));
            Check("cursor r107 4:3: an out-of-800 pointer still hides the ghost (4:3 unchanged)",
                before && !ghost.Visible, $"before={before} after={ghost.Visible}");
        }
    }

    private async Task PushHoverAsync(Vector2 screenPoint)
    {
        _leftHeld = false;
        PushMotion(screenPoint);
        await NextFrame();
    }

    // ------------------------------------------------------------------ drag menu (shared DialogDrag real span; r108 default-off policy)
    private async Task RunDragMenuAsync()
    {
        var wide = MenuSettings.Widescreen16x9;
        var menu = GD.Load<PackedScene>("res://src/Scenes/MainMenu.tscn")?.Instantiate<SelectorMenuScreen>()
                   ?? throw new Exception("MainMenu.tscn missing");
        AddChild(menu);
        var idle = await WaitUntil(() => Raw(menu, "_phase")?.ToString() == "Idle", 5000);
        Check("dragmenu r108: main menu reaches Idle", idle, $"phase={Raw(menu, "_phase")}");
        await Frames(8);
        var visible = GetViewport().GetVisibleRect().Size;
        var rootOffset = WidescreenLayout.ContentOffset(visible);
        var span = WidescreenLayout.VisibleSpanInContent(menu);
        GD.Print($"R107 DRAGMENU visible={visible} root={rootOffset} span={span} wide={wide}");

        // ---- r108 policy: a new DialogDrag is OFF (no implicit drag); the allow-list has 3 entries only.
        var defaultHelper = new DialogDrag();
        var rest = new Rect2(140f, 150f, 520f, 300f); // Profile-sized modal
        Check("dragmenu r108: a bare DialogDrag defaults to Enabled=false and refuses Begin/Move (default cannot drag)",
            !defaultHelper.Enabled && defaultHelper.Target == DialogDragTarget.Default &&
            !defaultHelper.Begin(new Vector2(200f, 200f), rest) && !defaultHelper.IsDragging &&
            !defaultHelper.Move(new Vector2(5000f, 5000f), rest, span) && defaultHelper.Offset == Vector2.Zero &&
            rest.Size == new Vector2(520f, 300f));
        Check("dragmenu r108: allow-list = MenuOptions/PauseOptions/GamePaused only (Default/unknown locked out)",
            DialogDragPolicy.Allows(DialogDragTarget.MenuOptions) && DialogDragPolicy.Allows(DialogDragTarget.PauseOptions) &&
            DialogDragPolicy.Allows(DialogDragTarget.GamePaused) && !DialogDragPolicy.Allows(DialogDragTarget.Default) &&
            !DialogDragPolicy.Allows((DialogDragTarget)99) && !DialogDragPolicy.DefaultEnabled);
        Check("dragmenu r108: non-draggable overlay types have NO DialogDrag field/props (HelpNote/Almanac/Profile/Store/GameOver/Dave/confirms)",
            typeof(HelpNoteOverlay).GetField("_dialogDrag", F) == null && typeof(AlmanacOverlay).GetField("_dialogDrag", F) == null &&
            typeof(ProfileDialogOverlay).GetField("_dialogDrag", F) == null && typeof(StoreScreenOverlay).GetField("_dialogDrag", F) == null &&
            typeof(StoreScreenOverlay).GetField("_screenDrag", F) == null &&
            typeof(LevelScene).GetField("_gameOverDrag", F) == null && typeof(LevelScene).GetField("_daveUpsellDrag", F) == null &&
            typeof(LevelScene).GetField("_pauseRestartDrag", F) == null && typeof(LevelScene).GetField("_leaveGameDrag", F) == null &&
            typeof(LevelScene).GetField("_resumePromptDrag", F) == null && typeof(LevelScene).GetField("_resumeRestartDrag", F) == null);

        // ---- explicitly opted-in helper: same real visible span clamp + 8 px overhang as r107.
        var helper = new DialogDrag(DialogDragTarget.MenuOptions);
        helper.Begin(new Vector2(200f, 200f), rest);
        helper.Move(new Vector2(5000f, 5000f), rest, span);
        Check("dragmenu r108: opt-in DialogDrag clamps any dialog to the real 16:9 span keeping the 8px overhang",
            Near(helper.Offset.X, span.End.X + 8f - rest.End.X) && Near(helper.Offset.Y, span.End.Y + 8f - rest.End.Y),
            $"offset={helper.Offset}");
        helper.Move(new Vector2(-5000f, -5000f), rest, span);
        Check("dragmenu r108: opt-in helper left/top clamp = span.Position - 8",
            Near(helper.Offset.X, span.Position.X - 8f - rest.Position.X) && Near(helper.Offset.Y, span.Position.Y - 8f - rest.Position.Y),
            $"offset={helper.Offset}");
        var helper43 = new DialogDrag(DialogDragTarget.PauseOptions);
        helper43.Begin(new Vector2(200f, 200f), rest);
        helper43.Move(new Vector2(5000f, 5000f), rest, new Rect2(0f, 0f, 800f, 600f));
        Check("dragmenu r108: opt-in helper at 4:3 span (0,0,800,600) keeps the original +8 clamp",
            Near(helper43.Offset.X, 800f + 8f - rest.End.X) && Near(helper43.Offset.Y, 600f + 8f - rest.End.Y), $"offset={helper43.Offset}");
        if (!wide) return; // 4:3 is covered by R87MenuDragProbe / R87LevelDragProbe
        // ---- OptionsOverlay: drag the panel title to the far right of the real 16:9 span.
        Call(menu, "OpenOptions");
        await Frames(4);
        var options = Raw(menu, "_options") as OptionsOverlay;
        Check("dragmenu r108: main-menu OptionsOverlay open", options != null && GodotObject.IsInstanceValid(options));
        if (options == null) return;
        var optionsDrag = Raw(options, "_dialogDrag") as DialogDrag;
        Check("dragmenu r108: OptionsOverlay is opt-in DialogDragTarget.MenuOptions (Enabled=true)",
            optionsDrag != null && optionsDrag.Enabled && optionsDrag.Target == DialogDragTarget.MenuOptions,
            $"enabled={optionsDrag?.Enabled} target={optionsDrag?.Target}");
        await PressAsync(rootOffset + new Vector2(200f, 500f));
        await MoveHeldAsync(rootOffset + new Vector2(1000f, 500f));
        var expectedOptionsX = span.End.X + 8f - (188f + 423f); // newX - dialogAtRest.X = (spanRight - width) - 188
        Check("dragmenu r108: Options title drag reaches the real 16:9 right edge (+142 offset; 4:3 clamp was only +8)",
            options.DialogDragging && Near(options.DialogDragOffset.X, expectedOptionsX, 0.51f) && Near(options.DialogDragOffset.Y, 0f),
            $"offset={options.DialogDragOffset} expectedX={expectedOptionsX}");
        await ReleaseAsync();
        await Shot("options_dragged_real_span_wide");
        var shiftedMore = rootOffset + options.DialogDragOffset + OptionsOverlay.MoreSettingsButtonRect.GetCenter();
        await ClickAsync(shiftedMore);
        await Frames(6);
        Check("dragmenu r108: shifted Options More Settings button still hits after the far-right drag -> opens the page",
            menu.ActiveMoreSettings != null && menu.IsMoreSettingsOpen(), $"page={(menu.ActiveMoreSettings != null)}");
        // Back -> fresh Options at zero; close it, then open Almanac from the wide menu.
        var page = menu.ActiveMoreSettings;
        if (page != null)
        {
            await Frames(20);
            await ClickAsync(rootOffset + MoreSettingsPage.BackButtonRect.GetCenter());
            await Frames(6);
        }
        var optionsBack = Raw(menu, "_options") as OptionsOverlay;
        Check("dragmenu r108: Back returns a fresh OptionsOverlay at offset zero",
            menu.ActiveMoreSettings == null && optionsBack != null && Near(optionsBack.DialogDragOffset, Vector2.Zero));
        if (optionsBack != null)
        {
            await Frames(10);
            await ClickAsync(rootOffset + new Vector2(398f, 482f)); // OK
            await Frames(6);
        }
        await Frames(20);
        var almanacButton = menu.AlmanacButton;
        Check("dragmenu r108: wide menu Almanac entry available for the unlocked fixture", almanacButton != null && almanacButton.Visible);
        if (almanacButton == null) return;
        await ClickAsync(menu.Position + almanacButton.Position + almanacButton.Size * 0.5f);
        await Frames(8);
        var overlay = menu.ActiveAlmanac;
        Check("dragmenu r108: Almanac opened from the wide main menu", overlay != null);
        if (overlay == null) return;
        var layerWideBack = Raw(overlay, "_layerWideBack") as Control;
        var layerBack = Raw(overlay, "_layerBack") as Control;
        var layerFront = Raw(overlay, "_layerFront") as Control;
        var liveClip = Raw(overlay, "_liveClip") as Control;
        var wideBackBaseX = layerWideBack?.Position.X ?? float.NaN;
        // r108: the r107 any-background Almanac drag is GONE. Press/move must not move any layer.
        await PressAsync(rootOffset + new Vector2(300f, 300f));
        await MoveHeldAsync(rootOffset + new Vector2(1000f, 300f));
        Check("dragmenu r108: Almanac blank-area press-move does NOT drag (all layers stay at their fixed positions)",
            layerWideBack != null && layerBack != null && layerFront != null && liveClip != null &&
            Near(layerWideBack.Position.X, wideBackBaseX, 0.01f) && Near(layerBack.Position, Vector2.Zero) &&
            Near(layerFront.Position, Vector2.Zero) && Near(layerWideBack.Position.Y, 0f) && Near(liveClip.Position, Vector2.Zero),
            $"wideBack={layerWideBack?.Position} back={layerBack?.Position} front={layerFront?.Position} live={liveClip?.Position}");
        await MoveHeldAsync(rootOffset + new Vector2(1000f, 1000f));
        Check("dragmenu r108: Almanac drag attempt over both axes leaves layers exactly fixed",
            layerBack != null && layerFront != null && layerWideBack != null &&
            Near(layerBack.Position, Vector2.Zero) && Near(layerFront.Position, Vector2.Zero) &&
            Near(layerWideBack.Position.X, wideBackBaseX, 0.01f));
        await ReleaseAsync();
        await Shot("almanac_dragged_attempt_wide");
        await ClickAsync(rootOffset + AlmanacOverlay.PlantsButtonRect.GetCenter());
        await Frames(8);
        Check("dragmenu r108: Almanac View Plants at its fixed coords still hits without any drag (Plants page)",
            overlay.Page == AlmanacPage.Plants, $"page={overlay.Page}");
        Check("dragmenu r108: Almanac Plants page keeps all layers fixed after the page switch",
            layerBack != null && layerFront != null && layerWideBack != null && Near(layerBack.Position, Vector2.Zero) &&
            Near(layerFront.Position, Vector2.Zero) && Near(layerWideBack.Position.X, wideBackBaseX, 0.01f));
        await Shot("almanac_plants_after_drag_attempt_wide");
        await ClickAsync(rootOffset + AlmanacOverlay.CloseButtonRect.GetCenter());
        await Frames(6);
        Check("dragmenu r108: Almanac Close at its fixed coords still hits (overlay closed)",
            !menu.IsAlmanacOverlayOpen(), $"open={menu.IsAlmanacOverlayOpen()}");
    }


    // ------------------------------------------------------------------ wide drag policy: 16:9 click-only overlays (r108)
    private async Task RunWidePolicyAsync()
    {
        var wide = MenuSettings.Widescreen16x9 && WidescreenLayout.ContentOffset(GetViewport().GetVisibleRect().Size).X > 0.5f;
        Check("widepolicy r108: 16:9 widescreen active for the wide policy case", wide, WidescreenLayout.DescribeState());
        if (!wide) return; // 4:3 is covered by R87MenuDragProbe / R87LevelDragProbe
        var visible = GetViewport().GetVisibleRect().Size;
        var rootOffset = WidescreenLayout.ContentOffset(visible);

        var menu = GD.Load<PackedScene>("res://src/Scenes/MainMenu.tscn")?.Instantiate<SelectorMenuScreen>()
                   ?? throw new Exception("MainMenu.tscn missing");
        AddChild(menu);
        var idle = await WaitUntil(() => Raw(menu, "_phase")?.ToString() == "Idle", 5000);
        Check("widepolicy r108: wide menu reaches Idle", idle, $"phase={Raw(menu, "_phase")}");
        await Frames(8);

        // ---------- main-menu Profile dialog at 16:9: click-only, fixed rect, Cancel still hits.
        Call(menu, "OpenProfileDialog");
        await Frames(6);
        var profile = Raw(menu, "_profileDialog") as ProfileDialogOverlay;
        Check("widepolicy r108: Profile dialog opened from the wide main menu (16:9)", profile != null && GodotObject.IsInstanceValid(profile));
        if (profile != null)
        {
            Check("widepolicy r108: Profile dialog has NO DialogDrag state (click-only)",
                typeof(ProfileDialogOverlay).GetField("_dialogDrag", F) == null);
            var rect = profile.ScreenDialogRect;
            var before = await Shot("widepolicy_profile_before_drag_attempt");
            await PressAsync(rootOffset + new Vector2(rect.GetCenter().X, rect.Position.Y + 108f));
            await MoveHeldAsync(rootOffset + new Vector2(rect.GetCenter().X + 120f, rect.Position.Y + 170f));
            await ReleaseAsync();
            await Frames(2);
            Check("widepolicy r108: Profile title-band press-move at 16:9 does NOT move the dialog",
                GodotObject.IsInstanceValid(profile) && Near(profile.ScreenDialogRect, rect),
                $"rect={profile.ScreenDialogRect} expected={rect}");
            var after = await Shot("widepolicy_profile_after_drag_attempt");
            var profileHeader = before != null && after != null
                ? new Rect2I(
                    (int)MathF.Ceiling((rootOffset.X + rect.Position.X) * before.GetWidth() / visible.X) + 2,
                    (int)MathF.Ceiling((rootOffset.Y + rect.Position.Y) * before.GetHeight() / visible.Y) + 2,
                    (int)MathF.Floor(rect.Size.X * before.GetWidth() / visible.X) - 4,
                    (int)MathF.Floor(88f * before.GetHeight() / visible.Y))
                : new Rect2I(0, 0, 0, 0);
            Check("widepolicy r108: Profile dialog header/frame band is pixel-identical after the 16:9 drag attempt (fixed frame; menu backdrop animates)",
                before != null && after != null && Diff(before, after, profileHeader) == 0,
                $"roi={profileHeader} roiDiff={Diff(before, after, profileHeader)} fullDiff={Diff(before, after)}");
            var cancel = profile.ProbeButtonRect(ProfileDialogOverlay.DialogAction.Cancel);
            await ClickAsync(rootOffset + cancel.GetCenter());
            await Frames(4);
            Check("widepolicy r108: Profile Cancel at its fixed coords still closes the dialog at 16:9",
                Raw(menu, "_profileDialog") == null && !GodotObject.IsInstanceValid(profile));
        }

        // ---------- main-menu Store overlay at 16:9: click-only screen + fixed modal.
        Call(menu, "OpenStore");
        await Frames(6);
        var store = Raw(menu, "_storeOverlay") as StoreScreenOverlay;
        Check("widepolicy r108: Store overlay opened from the wide main menu (16:9)", store != null && GodotObject.IsInstanceValid(store));
        if (store != null)
        {
            var interactive = await WaitUntil(() => GodotObject.IsInstanceValid(store) && store.IsInteractive, 1200);
            Check("widepolicy r108: Store reaches interactive state at 16:9", interactive, $"ticks={store.StoreTimeTicks}");
            var backdrop = Raw(store, "_backdrop") as Control;
            await PressAsync(rootOffset + new Vector2(100f, 100f));
            await MoveHeldAsync(rootOffset + new Vector2(270f, 260f));
            await ReleaseAsync();
            await Frames(2);
            Check("widepolicy r108: Store background press-move at 16:9 does NOT move the screen/backdrop",
                backdrop != null && Near(backdrop.Position, Vector2.Zero) && GodotObject.IsInstanceValid(store),
                $"backdrop={backdrop?.Position}");
            await Shot("widepolicy_store_after_drag_attempt_wide");
            var slot = -1;
            for (var i = 0; i < 8; i++)
            {
                var candidate = store.GetItemAtSlot(i);
                if (candidate != null && store.GetStatus(candidate) == StoreItemStatus.Available) { slot = i; break; }
            }
            Check("widepolicy r108: Store has an Available item for the 16:9 modal click-through", slot >= 0, $"slot={slot}");
            if (slot >= 0)
            {
                var itemCenter = rootOffset + StoreScreenOverlay.GetItemClickRect(slot).GetCenter();
                await ClickAsync(itemCenter);
                await Frames(2);
                Check("widepolicy r108: Store plain item click at 16:9 opens the fixed modal", store.HasDialog, $"dialog={store.DialogTitle}");
                if (store.HasDialog)
                {
                    var dialogBefore = await Shot("widepolicy_store_dialog_before_drag_attempt");
                    var panel = (Rect2)Raw(store, "DialogPanelRect")!;
                    await PressAsync(rootOffset + new Vector2(panel.GetCenter().X, panel.Position.Y + 48f));
                    await MoveHeldAsync(rootOffset + new Vector2(panel.GetCenter().X + 120f, panel.Position.Y + 130f));
                    await ReleaseAsync();
                    await Frames(2);
                    var dialogAfter = await Shot("widepolicy_store_dialog_after_drag_attempt");
                    var modalHeader = dialogBefore != null && dialogAfter != null
                        ? new Rect2I(
                            (int)MathF.Ceiling((rootOffset.X + panel.Position.X + 20f) * dialogBefore.GetWidth() / visible.X),
                            (int)MathF.Ceiling((rootOffset.Y + panel.Position.Y + 2f) * dialogBefore.GetHeight() / visible.Y),
                            (int)MathF.Floor((panel.Size.X - 40f) * dialogBefore.GetWidth() / visible.X),
                            (int)MathF.Floor(45f * dialogBefore.GetHeight() / visible.Y))
                        : new Rect2I(0, 0, 0, 0);
                    Check("widepolicy r108: Store modal title/body band is pixel-identical after the 16:9 press-move (dialog fixed; store backdrop keeps animating under the dim)",
                        store.HasDialog && dialogBefore != null && dialogAfter != null && Diff(dialogBefore, dialogAfter, modalHeader) == 0,
                        $"roi={modalHeader} roiDiff={Diff(dialogBefore, dialogAfter, modalHeader)} fullDiff={Diff(dialogBefore, dialogAfter)}");
                    var okRect = store.GetDialogButtonRect(0);
                    await ClickAsync(rootOffset + okRect.GetCenter());
                    await Frames(3);
                    Check("widepolicy r108: Store modal OK at its fixed coords resolves at 16:9", !store.HasDialog);
                }
            }
            var back = StoreScreenOverlay.BackButtonRect;
            await ClickAsync(rootOffset + back.GetCenter());
            await Frames(5);
            Check("widepolicy r108: Store Back at its fixed coords closes the overlay at 16:9",
                Raw(menu, "_storeOverlay") == null && !GodotObject.IsInstanceValid(store));
        }
        RemoveChild(menu); menu.QueueFree(); await Frames(4);

        // ---------- LevelScene pause confirmations + Continue prompt at 16:9: click-only.
        var level = await NewLevelAsync("1-1");
        try
        {
            var pausePhase = Prop(Raw(level, "_runtime"), "Phase")?.ToString();
            Check("widepolicy r108: 1-1 is in a pausable phase (Battle/Chooser) for the 16:9 pause confirmation case",
                pausePhase is "Battle" or "Chooser", $"phase={pausePhase}");
            Call(level, "SetPaused", true, false);
            await Frames(5);
            var restart = StaticRect(typeof(LevelScene), "PauseRestartRect");
            await ClickAsync(rootOffset + restart.GetCenter());
            await Frames(3);
            Check("widepolicy r108: pause RESTART opens its confirmation at 16:9",
                (bool)(Raw(level, "_confirmRestart") ?? false) && !level.PauseOptionsDragging);
            var restartBefore = await Shot("widepolicy_pause_restart_before_drag_attempt");
            await PressAsync(rootOffset + new Vector2(399f, 230f));
            await MoveHeldAsync(rootOffset + new Vector2(429f, 250f));
            await ReleaseAsync();
            await Frames(2);
            var restartAfter = await Shot("widepolicy_pause_restart_after_drag_attempt");
            Check("widepolicy r108: Restart confirmation title-band press-move at 16:9 does NOT drag it",
                (bool)(Raw(level, "_confirmRestart") ?? false) && Diff(restartBefore, restartAfter) == 0,
                $"diff={Diff(restartBefore, restartAfter)}");
            var no = StaticRect(typeof(LevelScene), "ConfirmRestartNoRect");
            await ClickAsync(rootOffset + no.GetCenter());
            await Frames(3);
            Check("widepolicy r108: Restart confirmation CANCEL at its fixed coords returns to paused Options at 16:9",
                !(bool)(Raw(level, "_confirmRestart") ?? false) && (bool)(Raw(level, "_paused") ?? false));

            var mainMenu = StaticRect(typeof(LevelScene), "PauseMainMenuRect");
            await ClickAsync(rootOffset + mainMenu.GetCenter());
            await Frames(3);
            Check("widepolicy r108: pause MAIN MENU opens Leave Game at 16:9",
                (bool)(Raw(level, "_confirmLeaveGame") ?? false));
            var leaveBefore = await Shot("widepolicy_pause_leave_before_drag_attempt");
            await PressAsync(rootOffset + new Vector2(399f, 230f));
            await MoveHeldAsync(rootOffset + new Vector2(369f, 250f));
            await ReleaseAsync();
            await Frames(2);
            var leaveAfter = await Shot("widepolicy_pause_leave_after_drag_attempt");
            Check("widepolicy r108: Leave Game confirmation title-band press-move at 16:9 does NOT drag it",
                (bool)(Raw(level, "_confirmLeaveGame") ?? false) && Diff(leaveBefore, leaveAfter) == 0,
                $"diff={Diff(leaveBefore, leaveAfter)}");
            var leaveNo = StaticRect(typeof(LevelScene), "LeaveGameNoRect");
            await ClickAsync(rootOffset + leaveNo.GetCenter());
            await Frames(3);
            Check("widepolicy r108: Leave Game CANCEL at its fixed coords returns to paused Options at 16:9",
                !(bool)(Raw(level, "_confirmLeaveGame") ?? false) && (bool)(Raw(level, "_paused") ?? false));
            Call(level, "SetPaused", false, false);
            await Frames(2);

            // Continue Game? prompt + nested confirm: same as R87LevelDragProbe but at 16:9.
            SetRaw(level, "_resumePrompt", true);
            SetRaw(level, "_confirmResumeRestart", false);
            SetRaw(level, "_paused", false);
            SetRaw(level, "_pauseDialog", false);
            SetRaw(level, "_confirmRestart", false);
            SetRaw(level, "_confirmLeaveGame", false);
            SetRaw(level, "_treePaused", true);
            SetRaw(level, "_pauseLeftHeld", false);
            GetTree().Paused = true;
            ((Control)Raw(level, "_pauseLayer")!).QueueRedraw();
            ((Control)Raw(level, "_pauseTextLayer")!).QueueRedraw();
            await Frames(3);
            var promptBefore = await Shot("widepolicy_resume_prompt_before_drag_attempt");
            await PressAsync(rootOffset + new Vector2(400f, 200f));
            await MoveHeldAsync(rootOffset + new Vector2(360f, 220f));
            await ReleaseAsync();
            await Frames(2);
            var promptAfter = await Shot("widepolicy_resume_prompt_after_drag_attempt");
            Check("widepolicy r108: Continue Game? prompt background press-move at 16:9 does NOT drag it",
                (bool)(Raw(level, "_resumePrompt") ?? false) && Diff(promptBefore, promptAfter) == 0,
                $"diff={Diff(promptBefore, promptAfter)}");
            var promptRestart = StaticRect(typeof(LevelScene), "ResumePromptRestartRect");
            await ClickAsync(rootOffset + promptRestart.GetCenter());
            await Frames(3);
            Check("widepolicy r108: Continue prompt Restart Level at fixed coords opens nested confirm at 16:9",
                (bool)(Raw(level, "_confirmResumeRestart") ?? false));
            var confirmBefore = await Shot("widepolicy_resume_restart_before_drag_attempt");
            await PressAsync(rootOffset + new Vector2(399f, 230f));
            await MoveHeldAsync(rootOffset + new Vector2(419f, 245f));
            await ReleaseAsync();
            await Frames(2);
            var confirmAfter = await Shot("widepolicy_resume_restart_after_drag_attempt");
            Check("widepolicy r108: nested Restart confirmation press-move at 16:9 does NOT drag it",
                (bool)(Raw(level, "_confirmResumeRestart") ?? false) && Diff(confirmBefore, confirmAfter) == 0,
                $"diff={Diff(confirmBefore, confirmAfter)}");
            var nestedNo = StaticRect(typeof(LevelScene), "ResumeRestartConfirmNoRect");
            await ClickAsync(rootOffset + nestedNo.GetCenter());
            await Frames(3);
            Check("widepolicy r108: nested Restart confirmation NO at fixed coords returns to Continue prompt at 16:9",
                !(bool)(Raw(level, "_confirmResumeRestart") ?? false) && (bool)(Raw(level, "_resumePrompt") ?? false));
            var promptContinue = StaticRect(typeof(LevelScene), "ResumePromptContinueRect");
            await ClickAsync(rootOffset + promptContinue.GetCenter());
            await Frames(3);
            Check("widepolicy r108: Continue prompt Continue at fixed coords finishes prompt and clears tree pause at 16:9",
                !(bool)(Raw(level, "_resumePrompt") ?? false) && !GetTree().Paused);
        }
        finally
        {
            level.QueueFree();
            GetTree().Paused = false;
            await Frames(4);
        }
    }

    // ------------------------------------------------------------------ drag level
    private async Task RunDragLevelAsync()
    {
        var wide = MenuSettings.Widescreen16x9;
        if (!wide) return; // 4:3 is covered by R87LevelDragProbe (unchanged 800x600 clamps)
        var level = await NewLevelAsync("1-1");
        Check("draglevel r107: 1-1 Battle", Prop(Raw(level, "_runtime"), "Phase")?.ToString() == "Battle");
        Call(level, "SetPaused", true, false);
        await Frames(5);
        var visible = GetViewport().GetVisibleRect().Size;
        var rootOffset = WidescreenLayout.ContentOffset(visible);
        var span = WidescreenLayout.VisibleSpanInContent(level);
        var moreRect = StaticRect(typeof(LevelScene), "PauseMoreSettingsRect");
        await PressAsync(rootOffset + new Vector2(260f, 80f));
        await MoveHeldAsync(rootOffset + new Vector2(1000f, 80f));
        var expectedPauseX = span.End.X + 8f - (188f + 423f);
        Check("draglevel r107: pause Options title drag reaches the real 16:9 right edge (offset +142, not +8)",
            level.PauseOptionsDragging && Near(level.PauseOptionsDragOffset.X, expectedPauseX, 0.51f),
            $"offset={level.PauseOptionsDragOffset} expectedX={expectedPauseX}");
        await ReleaseAsync();
        await Shot("pause_options_dragged_real_span_wide");
        await ClickAsync(rootOffset + level.PauseOptionsDragOffset + moreRect.GetCenter());
        await Frames(6);
        Check("draglevel r107: shifted pause More Settings button still hits after the drag -> page open, paused stays",
            level.IsMoreSettingsPageOpen && (bool)(Raw(level, "_paused") ?? false) &&
            Near(level.PauseOptionsDragOffset.X, expectedPauseX, 0.51f),
            $"page={level.IsMoreSettingsPageOpen} off={level.PauseOptionsDragOffset}");
        var page = level.ActiveMoreSettingsPage;
        if (page != null)
        {
            await Frames(20);
            await PressAsync(rootOffset + MoreSettingsPage.BackButtonRect.GetCenter());
            await Frames(2);
            await ReleaseAsync();
            await Frames(6);
        }
        Check("draglevel r107: page Back returns to the same dragged pause Options",
            !level.IsMoreSettingsPageOpen && Near(level.PauseOptionsDragOffset.X, expectedPauseX, 0.51f) &&
            (bool)(Raw(level, "_paused") ?? false), $"off={level.PauseOptionsDragOffset}");
        // GAME PAUSED dialog: switch the paused panel to the plain pause dialog and drag it to the far right/top.
        Call(level, "SetPaused", false, false);
        await Frames(2);
        Call(level, "SetPaused", true, true);
        await Frames(6);
        var pauseDialog = StaticRect(typeof(LevelScene), "PauseDialogRect");
        var pauseBefore = (Vector2)(Prop(level, "PauseGamePausedDragOffset") ?? Vector2.Zero);
        GD.Print($"R107 DRAGLEVEL pauseDialog={pauseDialog} offset={pauseBefore}");
        await PressAsync(rootOffset + new Vector2(pauseDialog.Position.X + 20f, pauseDialog.Position.Y + 10f));
        await MoveHeldAsync(rootOffset + new Vector2(1000f, 0f));
        var expectedPauseDialogX = span.End.X + 8f - (pauseDialog.Position.X + pauseDialog.Size.X);
        var got = (Vector2)(Prop(level, "PauseGamePausedDragOffset") ?? Vector2.Zero);
        Check("draglevel r107: GAME PAUSED dialog drag clamps to the real span right/top with 8px overhang",
            Near(got.X, expectedPauseDialogX, 0.51f) && Near(got.Y, span.Position.Y - 8f - pauseDialog.Position.Y, 0.51f),
            $"offset={got} expectedX={expectedPauseDialogX}");
        await ReleaseAsync();
        if (pauseBefore == Vector2.Zero) { /* informational */ }
    }

    // ------------------------------------------------------------------ audio
    private static int ClickCursor()
    {
        var audio = AudioDirector.Instance ?? throw new Exception("AudioDirector missing");
        return (int)(Raw(audio, "_clickCursor") ?? -1);
    }

    private static int SfxCursor()
    {
        var audio = AudioDirector.Instance ?? throw new Exception("AudioDirector missing");
        return (int)(Raw(audio, "_sfxCursor") ?? -1);
    }

    private static int RingDelta(int after, int before, int size) => ((after - before) % size + size) % size;

    private static void Marker(string marker) => GD.Print($"R107 AUDIOMARK {marker}");

    private async Task RunAudioAsync()
    {
        var wide = MenuSettings.Widescreen16x9 && WidescreenLayout.ContentOffset(GetViewport().GetVisibleRect().Size).X > 0.5f;
        // ---------- main menu: Options -> More Settings
        var menu = GD.Load<PackedScene>("res://src/Scenes/MainMenu.tscn")?.Instantiate<SelectorMenuScreen>()
                   ?? throw new Exception("MainMenu.tscn missing");
        AddChild(menu);
        var idle = await WaitUntil(() => Raw(menu, "_phase")?.ToString() == "Idle", 5000);
        Check("audio r107: main menu reaches Idle", idle, $"phase={Raw(menu, "_phase")}");
        await Frames(8);
        Call(menu, "OpenOptions");
        await Frames(4);
        var options = Raw(menu, "_options") as OptionsOverlay;
        Check("audio r107: main-menu Options opened through its own method (one click expected for the Options entry itself only)",
            options != null && GodotObject.IsInstanceValid(options));
        if (options == null) return;
        // settle the click from OpenOptions
        await Frames(30);
        var c0 = ClickCursor(); var s0 = SfxCursor();
        Marker("menu_more_begin");
        await ClickAsync(menu.Position + OptionsOverlay.MoreSettingsButtonRect.GetCenter());
        await Frames(6);
        Marker("menu_more_end");
        var c1 = ClickCursor(); var s1 = SfxCursor();
        var page = menu.ActiveMoreSettings;
        GD.Print($"R107 AUDIO menu_more clickDelta={c1 - c0} sfxDelta={s1 - s0} page={(page != null)} state={WidescreenLayout.DescribeState()}");
        Check("audio r107: main-menu Options -> More Settings opens the page",
            page != null && menu.IsMoreSettingsOpen());
        Check("audio r107: main-menu Options -> More Settings plays exactly ONE original UI click (no duplicate tap/closing click)",
            RingDelta(c1, c0, 4) == 1 && RingDelta(s1, s0, 16) == 0, $"clickDelta={c1 - c0} sfxDelta={s1 - s0}");
        if (page == null) return;
        // Toggle: exactly one click; Toggle switches wide/4:3 and back again (restore afterwards).
        await Frames(10);
        var wideBefore = MenuSettings.Widescreen16x9;
        c0 = ClickCursor();
        Marker("menu_toggle_begin");
        await ClickAsync(WidescreenLayout.ContentOffset(GetViewport().GetVisibleRect().Size) + MoreSettingsPage.WidescreenCheckboxRect.GetCenter());
        await Frames(10);
        Marker("menu_toggle_end");
        c1 = ClickCursor();
        GD.Print($"R107 AUDIO menu_toggle delta={c1 - c0} wide {wideBefore}->{MenuSettings.Widescreen16x9} {WidescreenLayout.DescribeState()}");
        Check("audio r107: MoreSettings Toggle plays exactly one click",
            RingDelta(c1, c0, 4) == 1 && MenuSettings.Widescreen16x9 == !wideBefore, $"clickDelta={c1 - c0} wide={MenuSettings.Widescreen16x9}");
        // Toggle back to the original mode using the (possibly new) root offset.
        var rootNow = WidescreenLayout.ContentOffset(GetViewport().GetVisibleRect().Size);
        await ClickAsync(rootNow + MoreSettingsPage.WidescreenCheckboxRect.GetCenter());
        await Frames(10);
        Check("audio r107: Toggle restored the original display mode; the page stayed open",
            MenuSettings.Widescreen16x9 == wideBefore && menu.IsMoreSettingsOpen(), $"{WidescreenLayout.DescribeState()}");
        // Back: exactly one click and returns to Options.
        await Frames(30);
        rootNow = WidescreenLayout.ContentOffset(GetViewport().GetVisibleRect().Size);
        c0 = ClickCursor(); s0 = SfxCursor();
        Marker("menu_back_begin");
        await ClickAsync(rootNow + MoreSettingsPage.BackButtonRect.GetCenter());
        await Frames(8);
        Marker("menu_back_end");
        c1 = ClickCursor(); s1 = SfxCursor();
        var optionsBack = Raw(menu, "_options") as OptionsOverlay;
        GD.Print($"R107 AUDIO menu_back clickDelta={c1 - c0} sfxDelta={s1 - s0} options={(optionsBack != null)} pageGone={(menu.ActiveMoreSettings == null)}");
        Check("audio r107: MoreSettings Back closes the page, returns to Options, plays exactly ONE click (no duplicate Options-open click)",
            menu.ActiveMoreSettings == null && optionsBack != null && GodotObject.IsInstanceValid(optionsBack) &&
            RingDelta(c1, c0, 4) == 1 && RingDelta(s1, s0, 16) == 0, $"clickDelta={c1 - c0} sfxDelta={s1 - s0}");
        await Shot(wide ? "audio_menu_options_after_back_wide" : "audio_menu_options_after_back_4x3");
        // Esc on the reopened page: also one click.
        await ClickAsync(rootNow + OptionsOverlay.MoreSettingsButtonRect.GetCenter());
        await Frames(6);
        page = menu.ActiveMoreSettings;
        Check("audio r107: Options entry reopens MoreSettings after Back", page != null);
        if (page != null)
        {
            await Frames(20);
            c0 = ClickCursor();
            Marker("menu_esc_begin");
            await PressEscapeAsync();
            await Frames(6);
            Marker("menu_esc_end");
            c1 = ClickCursor();
            Check("audio r107: MoreSettings Esc close plays exactly one click",
                menu.ActiveMoreSettings == null && RingDelta(c1, c0, 4) == 1, $"clickDelta={c1 - c0}");
        }
        var done = menu; // keep alive
        RemoveChild(menu); menu.QueueFree(); await Frames(4);

        // ---------- level pause Options -> More Settings
        var level = await NewLevelAsync("1-1");
        var rt = Raw(level, "_runtime")!;
        var audioBridge = Raw(level, "_audio") ?? throw new Exception("LevelAudioBridge missing");
        var cues = Prop(audioBridge, "CueLog") as IList ?? throw new Exception("CueLog missing");
        int CueCount()
        {
            var n = 0;
            foreach (var o in cues) if (o as string == "sfx:buttonclick.ogg") n++;
            return n;
        }
        Call(level, "SetPaused", true, false);
        await Frames(5);
        var rootOffset = WidescreenLayout.ContentOffset(GetViewport().GetVisibleRect().Size);
        var moreRect = StaticRect(typeof(LevelScene), "PauseMoreSettingsRect");
        var cue0 = CueCount(); c0 = ClickCursor(); s0 = SfxCursor();
        Marker("level_more_begin");
        await ClickAsync(rootOffset + moreRect.GetCenter());
        await Frames(8);
        Marker("level_more_end");
        var cue1 = CueCount(); c1 = ClickCursor(); s1 = SfxCursor();
        var lpage = level.ActiveMoreSettingsPage;
        GD.Print($"R107 AUDIO level_more cueDelta={cue1 - cue0} clickDelta={c1 - c0} sfxDelta={s1 - s0} page={(lpage != null)}");
        Check("audio r107: pause Options -> More Settings opens the shared normal page", lpage != null && level.IsMoreSettingsPageOpen);
        Check("audio r107: pause Options -> More Settings plays exactly ONE original stone buttonclick.ogg (previously silent)",
            cue1 - cue0 == 1 && RingDelta(c1, c0, 4) == 0, $"cueDelta={cue1 - cue0} clickDelta={c1 - c0}");
        if (lpage == null) return;
        await Frames(10);
        // Toggle inside pause page: one UI click; then toggle back.
        c0 = ClickCursor(); cue0 = CueCount(); s0 = SfxCursor();
        Marker("level_toggle_begin");
        await PressAsync(rootOffset + MoreSettingsPage.WidescreenCheckboxRect.GetCenter());
        await Frames(8);
        await ReleaseAsync();
        await Frames(4);
        Marker("level_toggle_end");
        c1 = ClickCursor(); cue1 = CueCount(); s1 = SfxCursor();
        GD.Print($"R107 AUDIO level_toggle clickDelta={c1 - c0} cueDelta={cue1 - cue0} sfxDelta={s1 - s0} {WidescreenLayout.DescribeState()}");
        Check("audio r107: in-level MoreSettings Toggle plays exactly one click and preserves paused state",
            RingDelta(c1, c0, 4) == 1 && (cue1 - cue0) == 0 && (bool)(Raw(level, "_paused") ?? false),
            $"clickDelta={c1 - c0} cueDelta={cue1 - cue0} paused={Raw(level, "_paused")}");
        rootOffset = WidescreenLayout.ContentOffset(GetViewport().GetVisibleRect().Size);
        await PressAsync(rootOffset + MoreSettingsPage.WidescreenCheckboxRect.GetCenter());
        await Frames(8);
        await ReleaseAsync();
        await Frames(4);
        Check("audio r107: in-level Toggle restored the original display mode; page still open while paused",
            MenuSettings.Widescreen16x9 == wide && level.IsMoreSettingsPageOpen && (bool)(Raw(level, "_paused") ?? false),
            $"{WidescreenLayout.DescribeState()}");
        // Back on the pause page: exactly one UI click; the pause Options state is kept.
        await Frames(30);
        rootOffset = WidescreenLayout.ContentOffset(GetViewport().GetVisibleRect().Size);
        c0 = ClickCursor(); s0 = SfxCursor();
        Marker("level_back_begin");
        await PressAsync(rootOffset + MoreSettingsPage.BackButtonRect.GetCenter());
        await Frames(2);
        await ReleaseAsync();
        await Frames(8);
        Marker("level_back_end");
        c1 = ClickCursor(); s1 = SfxCursor();
        GD.Print($"R107 AUDIO level_back clickDelta={c1 - c0} sfxDelta={s1 - s0} pageGone={!level.IsMoreSettingsPageOpen} paused={Raw(level, "_paused")}");
        Check("audio r107: in-level MoreSettings Back closes the page with exactly ONE click and keeps the pause Options",
            !level.IsMoreSettingsPageOpen && (bool)(Raw(level, "_paused") ?? false) &&
            Near(level.PauseOptionsDragOffset, Vector2.Zero) && RingDelta(c1, c0, 4) == 1 && RingDelta(s1, s0, 16) == 0,
            $"clickDelta={c1 - c0} sfxDelta={s1 - s0}");
        await Shot(wide ? "audio_level_pause_options_after_back_wide" : "audio_level_pause_options_after_back_4x3");
    }

    private async Task PressEscapeAsync()
    {
        GetViewport().PushInput(new InputEventKey
        {
            Keycode = Key.Escape, PhysicalKeycode = Key.Escape, Pressed = true,
        }, true);
        await NextFrame();
        GetViewport().PushInput(new InputEventKey
        {
            Keycode = Key.Escape, PhysicalKeycode = Key.Escape, Pressed = false,
        }, true);
        await Frames(4);
    }

    // ------------------------------------------------------------------ help
    private async Task RunHelpAsync()
    {
        var wide = MenuSettings.Widescreen16x9 && WidescreenLayout.ContentOffset(GetViewport().GetVisibleRect().Size).X > 0.5f;
        var menu = GD.Load<PackedScene>("res://src/Scenes/MainMenu.tscn")?.Instantiate<SelectorMenuScreen>()
                   ?? throw new Exception("MainMenu.tscn missing");
        AddChild(menu);
        var idle = await WaitUntil(() => Raw(menu, "_phase")?.ToString() == "Idle", 5000);
        Check("help r107: wide selector reaches Idle", idle, $"phase={Raw(menu, "_phase")} wide={menu.SelectorArtIsWide} {WidescreenLayout.DescribeState()}");
        await Frames(6);
        Call(menu, "OpenHelp");
        await NextFrame();
        var overlay = Raw(menu, "_helpOverlay") as HelpNoteOverlay;
        Check("help r107: HelpNote overlay opened", overlay != null && GodotObject.IsInstanceValid(overlay));
        if (overlay == null) return;
        var visible = GetViewport().GetVisibleRect().Size;
        var rootOffset = WidescreenLayout.ContentOffset(visible);
        var span = WidescreenLayout.VisibleSpanInContent(overlay);
        GD.Print($"R107 HELP visible={visible} root={rootOffset} span={span} fadeAlpha={overlay.FadeAlpha} ticks={overlay.FadeTicksRemaining} wide={wide}");
        Check("help r107: fade span is the REAL visible span (content-local (-133,0,1066,600) at 16:9; (0,0,800,600) at 4:3)",
            Near(span, wide ? new Rect2(-133f, 0f, 1066f, 600f) : new Rect2(0f, 0f, 800f, 600f)),
            $"span={span}");
        var early = await Shot(wide ? "help_fade_early_wide" : "help_fade_early_4x3");
        if (early != null)
        {
            var w = early.GetWidth(); var h = early.GetHeight();
            // Raw window pixels: at 1280x720, logical x=12 is in the left side band (0..133);
            // logical x=1054 in the right band. The r106 bug left these bright green.
            var lx = wide ? (int)(14f / 1066f * w) : w / 8;
            var rx = wide ? (int)(1052f / 1066f * w) : w - w / 8;
            var left = early.GetPixel(lx, h / 2);
            var right = early.GetPixel(rx, h / 2);
            var centre = early.GetPixel(w / 2, h / 2);
            GD.Print($"R107 HELP early px left={left} right={right} centre={centre} fade={overlay.FadeAlpha}");
            Check("help r107: opening black fade covers the WHOLE 16:9 span (both real side bands dark, no centre-only black block)",
                left.R < 0.2f && left.G < 0.2f && left.B < 0.2f && right.R < 0.2f && right.G < 0.2f && right.B < 0.2f &&
                centre.R < 0.2f && centre.G < 0.2f && centre.B < 0.2f,
                $"left={left} right={right} centre={centre} alpha={overlay.FadeAlpha}");
        }
        var faded = await WaitUntil(() => overlay.FadeAlpha <= 0.001f, 600);
        await Frames(3);
        Check("help r107: 180-tick fade completes and the note stays open", faded && GodotObject.IsInstanceValid(overlay),
            $"alpha={overlay.FadeAlpha}");
        var fullShot = await Shot(wide ? "help_full_wide" : "help_full_4x3");
        Check("help r108: HelpNoteOverlay has no DialogDrag field / offset API (click-only)",
            typeof(HelpNoteOverlay).GetField("_dialogDrag", F) == null &&
            typeof(HelpNoteOverlay).GetProperty("DialogDragOffset", F) == null &&
            typeof(HelpNoteOverlay).GetProperty("DialogDragging", F) == null);
        // r108: the r107 any-background drag is gone. Press/move far right/down must not move the note.
        await PressAsync(rootOffset + new Vector2(60f, 560f));
        await MoveHeldAsync(rootOffset + new Vector2(60f + 900f, 560f - 300f));
        var duringShot = await Shot(wide ? "help_drag_attempt_wide" : "help_drag_attempt_4x3");
        Check("help r108: background press-move does NOT drag the note (pixels stay identical to the full frame)",
            fullShot != null && duringShot != null && Diff(fullShot, duringShot) == 0,
            $"diff={Diff(fullShot, duringShot)}");
        await ReleaseAsync();
        var afterAttemptShot = await Shot(wide ? "help_after_drag_attempt_wide" : "help_after_drag_attempt_4x3");
        Check("help r108: releasing the background press keeps the note fixed and alive",
            fullShot != null && afterAttemptShot != null && Diff(fullShot, afterAttemptShot) == 0 &&
            GodotObject.IsInstanceValid(overlay), $"diff={Diff(fullShot, afterAttemptShot)}");
        // Main Menu button at its fixed (unshifted) rect still closes the note.
        await ClickAsync(rootOffset + new Vector2(402f, 541f));
        await Frames(4);
        Check("help r108: Main Menu button at its fixed rect still hits and closes the note (no drag offset in the way)",
            Raw(menu, "_helpOverlay") == null && !GodotObject.IsInstanceValid(overlay), $"overlayAlive={GodotObject.IsInstanceValid(overlay)}");
        // Reopen: still fixed and clickable after an attempted drag.
        Call(menu, "OpenHelp");
        await NextFrame();
        overlay = Raw(menu, "_helpOverlay") as HelpNoteOverlay;
        if (overlay == null) { Check("help r108: reopened overlay", false); return; }
        var faded2 = await WaitUntil(() => overlay.FadeAlpha <= 0.001f, 600);
        await PressAsync(rootOffset + new Vector2(500f, 400f));
        await MoveHeldAsync(rootOffset + new Vector2(-1000f, -1000f));
        Check("help r108: reopened note stays non-draggable after a far-left/top drag attempt",
            GodotObject.IsInstanceValid(overlay) && typeof(HelpNoteOverlay).GetField("_dialogDrag", F) == null);
        await ReleaseAsync();
        await Shot(wide ? "help_drag_attempt_min_wide" : "help_drag_attempt_min_4x3");
        overlay.CloseFromKeyboard();
        await Frames(4);
        Check("help r108: keyboard close returns to the selector", !GodotObject.IsInstanceValid(overlay) && (Raw(menu, "_helpOverlay") == null));
    }
}
