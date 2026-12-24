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
/// Real-window widescreen probe (r102 base, kept current by r104/r105). Runs the real
/// MainMenu.tscn / LevelScene.tscn, pushes mouse events in LOGICAL viewport coordinates (the
/// engine stretch maps them into the centered 800x600 content root) and captures raw viewport
/// PNGs without resampling. r105 cases live in R102WidescreenProbe.R105.cs:
///   --case=menu        4-row OptionsOverlay regression (no 16:9 row) + wide selector variant.
///   --case=more        More Settings entry/page, migrated 16:9 toggle, drag, Back, cfg.
///   --case=more1920    same page flow at a real 1920x1080 ON window.
///   --case=level       in-level pause Options 4 rows, 3D + drag only.
///   --case=hud/cam     anchored HUD + wide 1666x600 stage backgrounds (offset -133).
///   --case=almanac     in-level Almanac Index/Plants/Zombies wide paper.
///   --case=almanacmenu wide Almanac opened from the native wide main menu.
///   --case=chooser     wide chooser modal regression.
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
    private static object? Prop(object? target, string name) => target?.GetType().GetProperty(name, F)?.GetValue(target);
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
            if (_case == "menu") await RunMenuV105Async();
            else if (_case == "level") await RunLevelV105Async();
            else if (_case == "hud") await RunHudAsync();
            else if (_case == "cam") await RunCamV105Async();
            else if (_case == "almanac") await RunAlmanacWideAsync();
            else if (_case == "chooser") await RunChooserAsync();
            else if (_case == "more") await RunMoreSettingsAsync();
            else if (_case == "more1920") await RunMore1920Async();
            else if (_case == "almanacmenu") await RunAlmanacMenuAsync();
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


    // ------------------------------------------------------------------ r104: anchored real HUD + real wide stage
    private async Task PushHover(Vector2 point)
    {
        _leftHeld = false;
        PushMotion(point);
        await NextFrame();
    }

    private async Task RunHudAsync()
    {
        var visible = GetViewport().GetVisibleRect().Size;
        var level = GD.Load<PackedScene>("res://src/Scenes/LevelScene.tscn")?.Instantiate<LevelScene>()
                    ?? throw new Exception("LevelScene.tscn missing");
        SetRaw(level, "_levelId", "1-1");
        SetRaw(level, "_seed", 12345u);
        AddChild(level);
        var battle = await WaitUntil(() => Raw(level, "_runtime")?.GetType().GetProperty("Phase")?.GetValue(Raw(level, "_runtime"))?.ToString() == "Battle", 6000);
        Check("hud: 1-1 reaches Battle", battle, $"phase={Prop(Raw(level, "_runtime"), "Phase")}");
        await Frames(8);
        visible = GetViewport().GetVisibleRect().Size;
        Check("hud: starts widescreen ON at 1280x720 (visible 1066x600)",
            MenuSettings.Widescreen16x9 && Near(visible, new Vector2(1066f, 600f)), WidescreenLayout.DescribeState());
        var rt = Raw(level, "_runtime")!;
        Check("hud: visible 1066x600, root (133,0) 800x600 and NOT clipped",
            Near(visible, new Vector2(1066f, 600f)) && Near(level.Position, new Vector2(133f, 0f)) &&
            Near(level.Size, new Vector2(800f, 600f)) && !level.ClipContents,
            $"visible={visible} pos={level.Position} size={level.Size} clip={level.ClipContents}");
        Check("hud: r102 side stage / side-HUD painter / side HUD are gone",
            GetTree().Root.GetNodeOrNull("WidescreenStage") == null &&
            GetTree().Root.GetNodeOrNull("WidescreenBackdrop") == null &&
            typeof(LevelScene).GetMethod("DrawWidescreenHud", F) == null &&
            typeof(LevelScene).GetMethod("UpdateWidescreenStage", F) == null,
            "no WidescreenStage node, no DrawWidescreenHud/UpdateWidescreenStage methods");
        Check("hud: root GUI hit area spans the whole visible view (left/right bands included)",
            level._HasPoint(new Vector2(-100f, 300f)) && level._HasPoint(new Vector2(900f, 300f)) &&
            !level._HasPoint(new Vector2(-160f, 300f)) && !level._HasPoint(new Vector2(950f, 300f)),
            $"HasPoint(-100,300)={level._HasPoint(new Vector2(-100f, 300f))} HasPoint(900,300)={level._HasPoint(new Vector2(900f, 300f))}");
        await Shot("hud_battle_on_1280x720");

        var card = (Rect2)(Call(level, "CardArtRect", 0) ?? default(Rect2));
        Check("hud: card 0 keeps its original orange-space rect (95,8,50,70) -> drawn at screen x=95",
            Near(card.Position, new Vector2(95f, 8f)) && Near(card.Size, new Vector2(50f, 70f)), $"card={card}");
        await ClickAsync(new Vector2(133f + 120f, 43f));
        Check("hud: clicking the old center-anchored card position does not select", (int)(Prop(rt, "SelectedCard") ?? -99) == -1,
            $"selected={Prop(rt, "SelectedCard")}");
        await ClickAsync(new Vector2(120f, 43f));
        Check("hud: clicking the true-screen-left card selects slot 0", (int)(Prop(rt, "SelectedCard") ?? -99) == 0,
            $"selected={Prop(rt, "SelectedCard")}");
        await Shot("hud_card_selected_on_1280x720");
        await ClickAsync(new Vector2(133f + 120f, 43f));
        Check("hud: old center position cancels the selection instead of re-selecting", (int)(Prop(rt, "SelectedCard") ?? -99) == -1,
            $"selected={Prop(rt, "SelectedCard")}");

        // right-anchored Menu stone: HUD x stays 681..798, screen x = hud + 2O (947..1064 at 1066 visible)
        var oldMenuPoint = new Vector2(133f + 739f, 14f);
        var newMenuPoint = new Vector2(739f + 266.6f, 14f);
        await ClickAsync(oldMenuPoint);
        Check("hud: old center-anchored Menu position does not pause", !(bool)(Raw(level, "_paused") ?? true),
            $"paused={Raw(level, "_paused")}");
        await ClickAsync(newMenuPoint);
        Check("hud: true-screen-right Menu stone pauses", (bool)(Raw(level, "_paused") ?? false),
            $"paused={Raw(level, "_paused")} point={newMenuPoint}");
        await Shot("hud_menu_paused_on_1280x720");
        if ((bool)(Raw(level, "_paused") ?? false))
            Call(level, "SetPaused", false, false);
        await Frames(3);
        Check("hud: resumed after the anchored Menu click", !(bool)(Raw(level, "_paused") ?? true));

        var sunTarget = (Vector2)(Prop(rt, "SunCollectTarget") ?? Vector2.Zero);
        var coinTarget = (Vector2)(rt.GetType().GetProperty("CoinCollectTarget")?.GetValue(rt) ?? Vector2.Zero);
        var halfW = WidescreenLayout.ContentOffset(GetViewport().GetVisibleRect().Size).X;
        // R76/R75 VIS-03: runtime gameplay targets stay the original content coordinates on
        // every window; the wide HUD offset applies only to the presentation sun/coin views.
        Check("hud: runtime sun / coin gameplay targets stay original content (45,30)/(39,558) on wide; HUD offset is presentation-only",
            Near(sunTarget, new Vector2(45f, 30f), 0.05f) && Near(coinTarget, new Vector2(39f, 558f), 0.05f),
            $"sunTarget={sunTarget} coinTarget={coinTarget} half={halfW}");
        var stageCam = (float)(Prop(level, "StageCameraX") ?? float.NaN);
        Check("hud: Battle StageCameraX is still 0 (800x600 stage centered & identical)", MathF.Abs(stageCam) < 0.01f, $"stageCam={stageCam}");
        var shiftWide = (float)(Call(level, "StageShiftFor", 220f) ?? float.NaN);
        Check("hud r106: original 1400px art again clamps the ZombiesWon 220px board shift to 220-half=87",
            MathF.Abs(shiftWide - (220f - halfW)) < 0.05f, $"StageShiftFor(220)={shiftWide} half={halfW}");
        var shiftZero = (float)(Call(level, "StageShiftFor", 0f) ?? float.NaN);
        Check("hud: StageShiftFor(0) is 0", MathF.Abs(shiftZero) < 0.001f, $"StageShiftFor(0)={shiftZero}");

        var pausedBefore = (bool)(Raw(level, "_paused") ?? false);
        await ClickAsync(new Vector2(30f, 300f));
        Check("hud: empty side-band click does not pause the level or select a card",
            pausedBefore == (bool)(Raw(level, "_paused") ?? false) && (int)(Prop(rt, "SelectedCard") ?? -99) == -1,
            $"paused={Raw(level, "_paused")} selected={Prop(rt, "SelectedCard")}");
    }


    // ------------------------------------------------------------------ r104: wide chooser stays an 800x600 modal, confirm works
    private async Task RunChooserAsync()
    {
        var level = GD.Load<PackedScene>("res://src/Scenes/LevelScene.tscn")?.Instantiate<LevelScene>()
                    ?? throw new Exception("LevelScene.tscn missing");
        SetRaw(level, "_levelId", "1-2");
        SetRaw(level, "_seed", 12345u);
        AddChild(level);
        var chooser = await WaitUntil(() => Prop(Raw(level, "_runtime"), "Phase")?.ToString() == "Chooser", 6000);
        Check("chooser: unlocked 1-2 reaches Phase.Chooser", chooser, $"phase={Prop(Raw(level, "_runtime"), "Phase")}");
        await Frames(40);
        Check("chooser: panel is interactive while the wide root stays unclipped 800x600@(133,0)",
            Raw(level, "_chooserUiPhase")?.ToString() == "Interactive" && Near(level.Position, new Vector2(133f, 0f)) && !level.ClipContents,
            $"ui={Raw(level, "_chooserUiPhase")} pos={level.Position} clip={level.ClipContents}");
        await Shot("chooser_interactive_on_1280x720");
        var pool = Call(level, "AllChooserPool");
        Check("chooser: AllChooserPool returns the original pick list", pool is System.Collections.Generic.IEnumerable<string>);
        Call(level, "ConfirmChooser", pool);
        await Frames(5);
        var afterPhase = Prop(Raw(level, "_runtime"), "Phase")?.ToString();
        Check("chooser: confirm (Let's Rock) leaves Chooser and resumes the wide cutscene/lawn", afterPhase != "Chooser" && afterPhase != null, $"phase={afterPhase}");
        await Shot("chooser_confirmed_on_1280x720");
    }


}
