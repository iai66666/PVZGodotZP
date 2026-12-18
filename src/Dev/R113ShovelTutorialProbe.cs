using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.Level;
using PVZGodotZP.UI;
using PVZGodotZP.UI.Menus;

namespace PVZGodotZP.Dev;

/// <summary>
/// r113 real-window acceptance probe for the 1-5 intro shovel tutorial.
/// Boots the real 1-5 LevelScene on a fresh profile, walks the real Dave lines and pushes
/// mouse/key events through Viewport.PushInput (they arrive in LevelScene's real _GuiInput /
/// _UnhandledKeyInput, with the engine's stretch and Control transforms applied). No runtime
/// SelectShovel / TryUseShovelAt / SkipIntro shortcut is called by the flow.
/// One boot covers: pre-tutorial Q lock, mouse pickup, right-click cancel, Q pickup, Q cancel,
/// mouse + Q dig of the three preseeded Peashooters, tutorial completion state 18, Q post-tutorial
/// lock, resumed Dave lines, Battle start and the existing Battle Q binding.
/// Run windowed (headless aborts):
///   Godot_v4.8-stable_mono_win64_console.exe --path . --resolution 1280x720 --fixed-fps 60 --mute
///     -- --scene=res://src/Dev/R113ShovelTutorialProbe.tscn --tag=169_hd0 --out=...
/// </summary>
public partial class R113ShovelTutorialProbe : Node2D
{
    private const BindingFlags F = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;
    private string _out = "work/r113-shovel-tutorial/shots/run";
    private string _case = "flow";
    private string _tag = "r113";
    private int _checks;
    private int _failures;
    private int _shots;
    private Vector2 _mouse;
    private bool _leftHeld;

    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        foreach (var raw in OS.GetCmdlineUserArgs())
        {
            if (raw.StartsWith("--out=", StringComparison.Ordinal)) _out = raw[6..];
            else if (raw.StartsWith("--case=", StringComparison.Ordinal)) _case = raw[7..];
            else if (raw.StartsWith("--tag=", StringComparison.Ordinal)) _tag = raw[6..];
        }
        if (!Path.IsPathRooted(_out))
            _out = Path.Combine(ProjectSettings.GlobalizePath("res://"), _out.Replace('/', Path.DirectorySeparatorChar));
        _out = Path.GetFullPath(_out);
        Directory.CreateDirectory(_out);
        if (DisplayServer.GetName() == "headless")
        {
            GD.PrintErr("R113 ABORT: real window required");
            GetTree().Quit(2);
            return;
        }
        MenuSettings.EnsureLoaded();
        WidescreenLayout.ApplyDisplayMode(MenuSettings.Widescreen16x9);
        GD.Print($"R113 begin case={_case} tag={_tag} out={_out} window={DisplayServer.WindowGetSize()} " +
                 $"visible={GetViewport().GetVisibleRect().Size} wide={MenuSettings.Widescreen16x9} hd={MenuSettings.HdTextures} " +
                 $"{WidescreenLayout.DescribeState()} {HdTexturePack.Describe()}");
        _ = RunAsync();
    }

    private void Check(bool ok, string name, string detail = "")
    {
        _checks++;
        if (!ok) _failures++;
        var line = $"R113 {(ok ? "PASS" : "FAIL")} {name}" + (detail.Length > 0 ? " | " + detail : "");
        GD.Print(line);
        if (!ok) GD.PrintErr(line);
    }

    private static object? Raw(object? target, string name) => target?.GetType().GetField(name, F)?.GetValue(target);
    private static object? Prop(object? target, string name) => target?.GetType().GetProperty(name, F)?.GetValue(target);
    private static object? Call(object target, string name, params object?[] args) =>
        (target.GetType().GetMethod(name, F) ?? throw new Exception("missing method " + name)).Invoke(target, args);
    private static void SetRaw(object target, string name, object? value) =>
        (target.GetType().GetField(name, F) ?? throw new Exception("missing field " + name)).SetValue(target, value);
    private static bool Near(float a, float b, float eps = 0.02f) => MathF.Abs(a - b) <= eps;
    private static bool Near(Vector2 a, Vector2 b, float eps = 0.02f) => Near(a.X, b.X, eps) && Near(a.Y, b.Y, eps);
    private static string RectText(Rect2 r) => $"({r.Position.X:F1},{r.Position.Y:F1},{r.Size.X:F1},{r.Size.Y:F1})";

    private async Task NextFrame() => await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    private async Task Frames(int n) { for (var i = 0; i < n; i++) await NextFrame(); }

    private async Task<bool> WaitUntil(Func<bool> condition, int maxFrames = 8000)
    {
        for (var i = 0; i < maxFrames; i++)
        {
            if (condition()) return true;
            await NextFrame();
        }
        return false;
    }

    // Viewport.PushInput coordinates are logical viewport pixels. The engine stretch maps them
    // through the centered content root into LevelScene._GuiInput's local position.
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

    private async Task RightClickAsync(Vector2 point)
    {
        PushMotion(point);
        await NextFrame();
        GetViewport().PushInput(new InputEventMouseButton
        {
            Position = point, GlobalPosition = point, ButtonIndex = MouseButton.Right,
            Pressed = true, ButtonMask = MouseButtonMask.Right,
        }, true);
        await NextFrame();
        GetViewport().PushInput(new InputEventMouseButton
        {
            Position = point, GlobalPosition = point, ButtonIndex = MouseButton.Right, Pressed = false,
        }, true);
        await Frames(2);
    }

    private async Task PushKeyAsync(Key keycode)
    {
        GetViewport().PushInput(new InputEventKey { Keycode = keycode, PhysicalKeycode = keycode, Pressed = true }, true);
        await Frames(2);
        GetViewport().PushInput(new InputEventKey { Keycode = keycode, PhysicalKeycode = keycode, Pressed = false }, true);
        await Frames(2);
    }

    private async Task<Image?> ShotAsync(string name)
    {
        await Frames(2);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        var image = GetViewport().GetTexture()?.GetImage();
        if (image == null)
        {
            Check(false, "screenshot " + name, "null viewport image");
            return null;
        }
        var file = $"{_tag}_{name}.png";
        var path = Path.Combine(_out, file);
        var error = image.SavePng(path);
        _shots++;
        GD.Print($"R113 SHOT {file} err={error} raw={image.GetWidth()}x{image.GetHeight()} {WidescreenLayout.DescribeState()}");
        return image;
    }

    private static bool ShovelHudVisible(LevelScene level) => (bool)(Call(level, "IsShovelButtonVisible") ?? false);
    private static Rect2 ShovelRect(LevelScene level) => (Rect2)(Call(level, "ShovelButtonRect") ?? default(Rect2));

    private static List<ActorSnapshot> LivingPlants(LevelRuntime runtime) =>
        runtime.Bridge is IActorCombatBridge combat
            ? combat.SnapshotActors().Where(s => s.IsPlant && s.IsAlive).ToList()
            : new List<ActorSnapshot>();

    private static Vector2 PlantClickLocal(LevelRuntime runtime, ActorSnapshot plant) =>
        new(plant.X + 40f, BoardGeometry.GridToPixelY(0, plant.Row, runtime.Plan.Terrain) + 50f);

    private static Vector2 ScreenPoint(LevelScene level, Vector2 contentLocal) => contentLocal + level.Position;

    private async Task RunAsync()
    {
        try
        {
            if (_case == "flow") await RunFlowAsync();
            else Check(false, "known case", _case);
        }
        catch (Exception exception)
        {
            Check(false, "unhandled exception", exception.ToString());
        }
        GD.Print($"R113 SUMMARY case={_case} tag={_tag} shots={_shots} checks={_checks} failures={_failures}");
        await Frames(2);
        GetTree().Quit(_failures == 0 ? 0 : 1);
    }

    private async Task RunFlowAsync()
    {
        await Frames(3);
        var visible = GetViewport().GetVisibleRect().Size;
        var window = DisplayServer.WindowGetSize();
        var offset = WidescreenLayout.ContentOffset(visible);
        var wide = MenuSettings.Widescreen16x9;
        var hd = MenuSettings.HdTextures;
        Check(wide == (offset.X > 0.5f) && wide == (visible.X > 800.5f),
            "layout: persisted widescreen setting matches the live visible viewport",
            $"window={window} visible={visible} offset={offset} wide={wide} {WidescreenLayout.DescribeState()}");
        Check(HdTexturePack.Requested == hd && HdTexturePack.Active == hd && (!hd || HdTexturePack.IsInstalled),
            "layout: requested HD mode is active exactly as persisted",
            $"requested={HdTexturePack.Requested} active={HdTexturePack.Active} installed={HdTexturePack.IsInstalled} {HdTexturePack.Describe()}");

        var level = GD.Load<PackedScene>("res://src/Scenes/LevelScene.tscn")?.Instantiate<LevelScene>()
                    ?? throw new Exception("LevelScene.tscn missing");
        SetRaw(level, "_levelId", "1-5");
        SetRaw(level, "_seed", 20261219u);
        AddChild(level);
        var runtime = Raw(level, "_runtime") as LevelRuntime
                      ?? throw new Exception("LevelScene._runtime missing");
        await Frames(2);
        Check(runtime.Phase == LevelPhase.Intro, "boot: 1-5 enters the real Intro (not skipped)",
            $"phase={runtime.Phase} timeline={runtime.TimelineTick} dave={runtime.DaveVariantId} tutorial={runtime.DaveTutorialState}");
        if (runtime.Phase != LevelPhase.Intro) return;
        Check(Near(level.Size, new Vector2(800, 600)) && Near(level.Position, offset),
            "layout: LevelScene content root stays 800x600 centered at O",
            $"root=({level.Position.X:F2},{level.Position.Y:F2}) size=({level.Size.X:F0},{level.Size.Y:F0}) offset=({offset.X:F2},{offset.Y:F2})");
        Check(!runtime.ShovelUnlocked && runtime.ShovelEnabled && runtime.ShovelAvailable && runtime.DaveIntroShovelAvailable,
            "gates: fresh profile has no SHOVEL token; 1-5 general always-access still makes the intro shovel available",
            $"unlocked={runtime.ShovelUnlocked} enabled={runtime.ShovelEnabled} access={runtime.ShovelAccess} available={runtime.ShovelAvailable} introAvailable={runtime.DaveIntroShovelAvailable}");

        var reachedLine2400 = await WaitUntil(() => runtime.Phase == LevelPhase.Intro &&
            runtime.DaveDialogueActive && runtime.DaveMessageIndex == 2400, 8000);
        Check(reachedLine2400, "intro: real Dave line 2400 reached before any input",
            $"phase={runtime.Phase} dave={runtime.DaveVariantId} msg={runtime.DaveMessageIndex} tick={runtime.TimelineTick} frozen={runtime.DaveTimelineFrozen}");
        if (!reachedLine2400) return;
        Check(runtime.DaveTutorialState == 0 && !runtime.DaveShovelTutorialActive && !runtime.ShovelSelected &&
              runtime.TimelineTick == 2750 && runtime.DaveTimelineFrozen,
            "intro: line 2400 is pre-tutorial state 0, frozen at tick 2750",
            $"state={runtime.DaveTutorialState} active={runtime.DaveShovelTutorialActive} selected={runtime.ShovelSelected} tick={runtime.TimelineTick}");
        Check(ShovelHudVisible(level), "intro: data showShovelInIntro draws the button before the tutorial becomes active",
            $"visible={ShovelHudVisible(level)} rect={RectText(ShovelRect(level))}");

        // Before the tutorial, Q is not a valid intro hotkey even while the intro HUD is visible.
        var msgBeforeQ = runtime.DaveMessageIndex;
        await PushKeyAsync(Key.Q);
        Check(!runtime.ShovelSelected && runtime.DaveTutorialState == 0 && runtime.DaveMessageIndex == msgBeforeQ &&
              runtime.TimelineTick == 2750 && !GetTree().Paused,
            "guard: Q in the pre-tutorial intro neither picks up the shovel nor advances/pauses the dialogue",
            $"selected={runtime.ShovelSelected} state={runtime.DaveTutorialState} msg={runtime.DaveMessageIndex} tick={runtime.TimelineTick} paused={GetTree().Paused}");

        var messages = new List<int> { runtime.DaveMessageIndex };
        var dialogueGuard = 0;
        while (!runtime.DaveShovelTutorialActive && dialogueGuard++ < 24)
        {
            if (runtime.DaveDialogueActive)
            {
                if (messages.Count == 0 || messages[^1] != runtime.DaveMessageIndex)
                    messages.Add(runtime.DaveMessageIndex);
                await ClickAsync(ScreenPoint(level, new Vector2(400f, 300f)));
            }
            else
            {
                await NextFrame();
            }
        }
        var expectedIntroLines = new[] { 2400, 2401, 2402, 2403, 2404, 2405, 2406 };
        Check(messages.SequenceEqual(expectedIntroLines) && runtime.DaveShovelTutorialActive,
            "intro: real clicks walk Dave lines 2400..2406 into tutorial state 15",
            $"visited=[{string.Join(",", messages)}] state={runtime.DaveTutorialState} msg={runtime.DaveMessageIndex} phase={runtime.Phase}");
        if (!runtime.DaveShovelTutorialActive) return;

        var rect = ShovelRect(level);
        var clickPoint = rect.GetCenter(); // logical viewport pixels of the drawn HUD button
        var localPoint = clickPoint - offset; // what _GuiInput receives at 16:9
        var shiftedDrawRect = new Rect2(rect.Position - new Vector2(offset.X, 0f), rect.Size);
        GD.Print($"R113 GEOM tag={_tag} offset={offset.X:F2} rect={RectText(rect)} rootLocal={RectText(shiftedDrawRect)} " +
                 $"viewportCenter=({clickPoint.X:F2},{clickPoint.Y:F2}) guiLocal=({localPoint.X:F2},{localPoint.Y:F2}) " +
                 $"guiLocalInRect={rect.HasPoint(localPoint)} hudMapped=({(localPoint + new Vector2(offset.X, 0f)).X:F2},{(localPoint + new Vector2(offset.X, 0f)).Y:F2})");
        Check(rect == new Rect2(609f, 0f, 70f, 72f),
            "tutorial state15: real intro shovel rect is (609,0,70,72) (10-slot bank), unchanged",
            $"rect={RectText(rect)}");
        Check(ShovelHudVisible(level) && runtime.DaveShovelPickupState && runtime.DaveTutorialState == 15 &&
              runtime.DaveAdviceKey == "ADVICE_CLICK_SHOVEL" && runtime.TimelineTick == 2750 && !runtime.ShovelSelected,
            "tutorial state15: pickup advice, frozen clock, 3 preseeded targets and visible HUD",
            $"visible={ShovelHudVisible(level)} state={runtime.DaveTutorialState} advice={runtime.DaveAdviceKey} tick={runtime.TimelineTick} plants={LivingPlants(runtime).Count} selected={runtime.ShovelSelected}");
        Check(offset.X <= 0.01f || !rect.HasPoint(localPoint),
            "geometry: at 16:9 the raw _GuiInput local point is outside the un-offset button rect (the old hit-test failure)",
            $"offset={offset.X:F2} local=({localPoint.X:F2},{localPoint.Y:F2}) rect={RectText(rect)}");
        var plants = LivingPlants(runtime).OrderBy(p => p.Row).ThenBy(p => p.X).ToList();
        Check(plants.Count == 3 && plants.All(p => string.Equals(p.ActorId, "P_01", StringComparison.OrdinalIgnoreCase)),
            "tutorial state15: 3 preseeded P_01 targets remain",
            $"plants=[{string.Join(",", plants.Select(p => $"{p.ActorId}@r{p.Row}:{p.X:F0}"))}]");
        if (plants.Count != 3) return;

        await ShotAsync("15_ready");

        // Other battle hotkeys must stay locked in Intro tutorial (only the shovel binding opens).
        await PushKeyAsync(Key.Key1);
        await PushKeyAsync(Key.Tab);
        Check(runtime.SelectedCard == -1 && !runtime.ShovelSelected && runtime.DaveTutorialState == 15 &&
              !level.SlowModeActive && Near((float)Engine.TimeScale, 1f) && !GetTree().Paused,
            "hotkeys: slot 1 and Tab remain inert in the Intro tutorial; only the shovel binding is allowed",
            $"selectedCard={runtime.SelectedCard} shovel={runtime.ShovelSelected} state={runtime.DaveTutorialState} slow={level.SlowModeActive} timeScale={Engine.TimeScale:F2} paused={GetTree().Paused}");

        // Generic ShovelAvailable gate: use existing unlock access with fresh profile (no SHOVEL token).
        var presentation = runtime.Definition.Presentation!;
        var restoreAccess = presentation.ShovelAccess;
        presentation.ShovelAccess = ShovelPolicy.AccessUnlock;
        Check(!runtime.ShovelAvailable && !ShovelHudVisible(level) && !runtime.DaveIntroShovelAvailable,
            "gate: switching level data to unlock-access with no SHOVEL token hides/disables the intro shovel",
            $"access={presentation.ShovelAccess} unlocked={runtime.ShovelUnlocked} available={runtime.ShovelAvailable} visible={ShovelHudVisible(level)}");
        await PushKeyAsync(Key.Q);
        await ClickAsync(clickPoint);
        Check(!runtime.ShovelSelected && runtime.DaveTutorialState == 15,
            "gate: Q and mouse cannot bypass ShovelAvailable / visible-shovel gates during the Intro tutorial",
            $"selected={runtime.ShovelSelected} state={runtime.DaveTutorialState}");
        presentation.ShovelAccess = restoreAccess;
        await NextFrame();
        Check(runtime.ShovelAvailable && ShovelHudVisible(level),
            "gate: restoring the level's always access re-enables the intro shovel",
            $"access={presentation.ShovelAccess} available={runtime.ShovelAvailable} visible={ShovelHudVisible(level)}");

        // Existing award collecting / fade guard is shared by the click and hotkey paths.
        var oldCollecting = (bool)(Raw(runtime, "_levelAwardCollecting") ?? false);
        var oldTicks = (int)(Raw(runtime, "_levelAwardCollectTicks") ?? 0);
        var oldTotal = (int)(Raw(runtime, "_levelAwardFadeTotal") ?? 600);
        SetRaw(runtime, "_levelAwardCollecting", true);
        SetRaw(runtime, "_levelAwardCollectTicks", 600);
        SetRaw(runtime, "_levelAwardFadeTotal", 600);
        await NextFrame();
        GD.Print($"R113 GATE award collecting={runtime.LevelAwardCollecting} fade={runtime.LevelAwardFadeAlpha:F3} state={runtime.DaveTutorialState}");
        await PushKeyAsync(Key.Q);
        await ClickAsync(clickPoint);
        Check(runtime.LevelAwardCollecting && runtime.LevelAwardFadeAlpha > 0.99f && !runtime.ShovelSelected && runtime.DaveTutorialState == 15,
            "gate: Q and mouse both refuse pickup while the level award is collecting/fading",
            $"collecting={runtime.LevelAwardCollecting} fade={runtime.LevelAwardFadeAlpha:F3} selected={runtime.ShovelSelected} state={runtime.DaveTutorialState}");
        SetRaw(runtime, "_levelAwardCollecting", oldCollecting);
        SetRaw(runtime, "_levelAwardCollectTicks", oldTicks);
        SetRaw(runtime, "_levelAwardFadeTotal", oldTotal);
        await NextFrame();

        // 1) Real mouse click on the drawn intro shovel at the visible viewport position.
        await ClickAsync(clickPoint);
        Check(runtime.DaveTutorialState == 16 && runtime.ShovelSelected && runtime.DaveShovelDigState &&
              runtime.DaveAdviceKey == "ADVICE_CLICK_PLANT",
            "mouse: viewport click at drawn shovel center picks it up in Intro -> state 16 + ShovelSelected",
            $"click=({clickPoint.X:F1},{clickPoint.Y:F1}) phase={runtime.Phase} selected={runtime.ShovelSelected} state={runtime.DaveTutorialState} advice={runtime.DaveAdviceKey}");
        if (!runtime.ShovelSelected) return;

        // Screenshot-only preview pointer: lets the held-shovel cursor paint over the target.
        SetRaw(level, "_demoPointer", PlantClickLocal(runtime, plants[0]));
        await Frames(2);
        await ShotAsync("16_mouse_picked");
        SetRaw(level, "_demoPointer", null);
        await NextFrame();

        // 2) Right click cancels pickup and returns to state 15.
        await RightClickAsync(clickPoint);
        Check(!runtime.ShovelSelected && runtime.DaveTutorialState == 15 && runtime.DaveShovelPickupState &&
              runtime.DaveAdviceKey == "ADVICE_CLICK_SHOVEL" && runtime.TimelineTick == 2750,
            "mouse: right-click cancels the held intro shovel, returning to pickup state 15 with advice",
            $"selected={runtime.ShovelSelected} state={runtime.DaveTutorialState} advice={runtime.DaveAdviceKey} tick={runtime.TimelineTick}");

        // 3) Default Q in the Intro tutorial picks up via the same visible/fade gates + SelectShovel.
        Check(MenuSettings.GetHotkey(MenuSettings.HotkeyShovelIndex) == Key.Q,
            "hotkey: shovel default binding is Q", $"binding={MenuSettings.GetHotkey(MenuSettings.HotkeyShovelIndex)}");
        await PushKeyAsync(Key.Q);
        Check(runtime.DaveTutorialState == 16 && runtime.ShovelSelected && runtime.DaveShovelDigState &&
              runtime.DaveAdviceKey == "ADVICE_CLICK_PLANT",
            "Q: real unhandled Q press picks up the intro tutorial shovel -> state 16 + ShovelSelected",
            $"phase={runtime.Phase} selected={runtime.ShovelSelected} state={runtime.DaveTutorialState} advice={runtime.DaveAdviceKey}");
        if (!runtime.ShovelSelected) return;

        // 4) Q again drops the held shovel (same cancel path as hotkey's click equivalent).
        await PushKeyAsync(Key.Q);
        Check(!runtime.ShovelSelected && runtime.DaveTutorialState == 15 && runtime.DaveShovelPickupState &&
              runtime.DaveAdviceKey == "ADVICE_CLICK_SHOVEL",
            "Q: pressing Q while holding cancels to pickup state 15 (original cursor-cleared flow)",
            $"selected={runtime.ShovelSelected} state={runtime.DaveTutorialState} advice={runtime.DaveAdviceKey}");
        await PushKeyAsync(Key.Q);
        Check(runtime.ShovelSelected && runtime.DaveTutorialState == 16,
            "Q: Q can pick the shovel up again after cancel", $"selected={runtime.ShovelSelected} state={runtime.DaveTutorialState}");
        if (!runtime.ShovelSelected) return;

        // 5) Dig the first preseeded Peashooter via a real viewport click on its board position.
        var firstLocal = PlantClickLocal(runtime, plants[0]);
        await ClickAsync(ScreenPoint(level, firstLocal));
        Check(runtime.ShovelSelected == false && runtime.DaveTutorialState == 17 && runtime.DaveShovelKeepDigState &&
              runtime.PlantsShoveled == 1 && LivingPlants(runtime).Count == 2 &&
              runtime.DaveAdviceKey == "ADVICE_KEEP_DIGGING",
            "tutorial: click first plant with Q-held shovel digs it -> state 17 + ADVICE_KEEP_DIGGING",
            $"screen=({(firstLocal+offset).X:F1},{(firstLocal+offset).Y:F1}) local=({firstLocal.X:F1},{firstLocal.Y:F1}) shoveled={runtime.PlantsShoveled} plants={LivingPlants(runtime).Count} state={runtime.DaveTutorialState} advice={runtime.DaveAdviceKey}");
        if (runtime.DaveTutorialState != 17) return;

        // 6) State 17: Q picks up, Q cancels back into the same state 17, Q picks up again.
        await PushKeyAsync(Key.Q);
        Check(runtime.ShovelSelected && runtime.DaveTutorialState == 17,
            "Q: picks the shovel up again in keep-digging state 17", $"selected={runtime.ShovelSelected} state={runtime.DaveTutorialState}");
        await PushKeyAsync(Key.Q);
        Check(!runtime.ShovelSelected && runtime.DaveTutorialState == 17 && runtime.DaveShovelKeepDigState,
            "Q: cancel in keep-digging state preserves tutorial state 17 and returns the cursor only",
            $"selected={runtime.ShovelSelected} state={runtime.DaveTutorialState}");
        await PushKeyAsync(Key.Q);
        Check(runtime.ShovelSelected && runtime.DaveTutorialState == 17,
            "Q: re-picks in state 17 after cancel", $"selected={runtime.ShovelSelected} state={runtime.DaveTutorialState}");
        if (!runtime.ShovelSelected) return;

        var second = LivingPlants(runtime).OrderBy(p => p.Row).ThenBy(p => p.X).First();
        await ClickAsync(ScreenPoint(level, PlantClickLocal(runtime, second)));
        Check(runtime.ShovelSelected == false && runtime.DaveTutorialState == 17 &&
              runtime.PlantsShoveled == 2 && LivingPlants(runtime).Count == 1,
            "tutorial: click second plant via Q-selected shovel digs it, state remains 17",
            $"shoveled={runtime.PlantsShoveled} plants={LivingPlants(runtime).Count} state={runtime.DaveTutorialState}");
        if (runtime.PlantsShoveled != 2) return;

        // 7) Third pickup uses the mouse again, last target completes the tutorial.
        await ClickAsync(clickPoint);
        Check(runtime.ShovelSelected && runtime.DaveTutorialState == 17,
            "mouse: visible intro shovel can be picked up again after two digs (state 17)",
            $"click=({clickPoint.X:F1},{clickPoint.Y:F1}) selected={runtime.ShovelSelected} state={runtime.DaveTutorialState}");
        if (!runtime.ShovelSelected) return;
        var third = LivingPlants(runtime).First();
        await ClickAsync(ScreenPoint(level, PlantClickLocal(runtime, third)));
        Check(!runtime.ShovelSelected && runtime.DaveTutorialState == 18 && runtime.DaveShovelCompletedState &&
              runtime.PlantsShoveled == 3 && LivingPlants(runtime).Count == 0 &&
              runtime.TimelineTick >= 1500 && runtime.TimelineTick < 1700 && runtime.DaveVariantId == "shovel-resume" &&
              runtime.DaveEvent == "tutorialCompleted:shovel_clear" && runtime.DaveAdviceKey.Length == 0,
            "tutorial: digging the last plant completes state 18 and rewinds the timeline to 1500, clears lawn and advances to shovel-resume",
            $"shoveled={runtime.PlantsShoveled} plants={LivingPlants(runtime).Count} state={runtime.DaveTutorialState} tick={runtime.TimelineTick} variant={runtime.DaveVariantId} event={runtime.DaveEvent}");
        if (runtime.DaveTutorialState != 18) return;
        await ShotAsync("18_completed");

        // 8) Post-tutorial intro Q must be inert; it must not restart the tutorial or undo completion.
        await PushKeyAsync(Key.Q);
        Check(!runtime.ShovelSelected && runtime.DaveTutorialState == 18 && runtime.Phase == LevelPhase.Intro,
            "guard: Q after tutorial completion (still Intro) does not pick up or replay the shovel",
            $"selected={runtime.ShovelSelected} state={runtime.DaveTutorialState} phase={runtime.Phase}");

        // 9) Real clicks resume Dave 2410..2415, then Battle starts naturally at 9050.
        var resumeMessages = new List<int>();
        var resumeGuard = 0;
        while (runtime.Phase != LevelPhase.Battle && resumeGuard++ < 12000)
        {
            if (runtime.DaveOfferPending)
            {
                Check(false, "resume: unexpected upsell modal in 1-5", "offer pending");
                return;
            }
            if (runtime.Phase == LevelPhase.Intro && runtime.DaveDialogueActive)
            {
                if (resumeMessages.Count == 0 || resumeMessages[^1] != runtime.DaveMessageIndex)
                    resumeMessages.Add(runtime.DaveMessageIndex);
                await ClickAsync(ScreenPoint(level, new Vector2(400f, 300f)));
            }
            else
            {
                await NextFrame();
            }
        }
        var expectedResume = new[] { 2410, 2411, 2412, 2413, 2414, 2415 };
        Check(runtime.Phase == LevelPhase.Battle && runtime.TimelineTick == 9050 &&
              runtime.DaveVariantId == "shovel-resume" && runtime.DaveTutorialState == 18 &&
              runtime.DaveEvent == "tutorialCompleted:shovel_clear" && !runtime.ReadySetPlantEnabled &&
              runtime.WallnutBowlingActive,
            "resume: clicks walk 2410..2415 and reach Battle at 9050 with completed tutorial data intact",
            $"phase={runtime.Phase} tick={runtime.TimelineTick} resume=[{string.Join(",", resumeMessages)}] variant={runtime.DaveVariantId} state={runtime.DaveTutorialState} cards=[{string.Join(",", runtime.BattleCards.Select(c => c.CardId))}]");
        Check(resumeMessages.SequenceEqual(expectedResume),
            "resume: real clicks walked every resumed Dave line 2410..2415",
            $"visited=[{string.Join(",", resumeMessages)}]");
        if (runtime.Phase != LevelPhase.Battle) return;
        await ShotAsync("battle_started");

        // 10) Battle Q remains the normal shovel hotkey (existing r109 behaviour).
        var battleButtonReady = await WaitUntil(() => ShovelHudVisible(level), 300);
        Check(battleButtonReady, "battle: HUD bank slides in and shovel button becomes visible", $"offsetY={runtime.SeedBankSlideOffsetY} visible={ShovelHudVisible(level)}");
        if (battleButtonReady)
        {
            await PushKeyAsync(Key.Q);
            Check(runtime.ShovelSelected && runtime.Phase == LevelPhase.Battle,
                "battle regression: Q still picks up the visible Battle shovel",
                $"selected={runtime.ShovelSelected} phase={runtime.Phase} selectedCard={runtime.SelectedCard}");
            if (runtime.ShovelSelected) await PushKeyAsync(Key.Q);
        }
    }
}
