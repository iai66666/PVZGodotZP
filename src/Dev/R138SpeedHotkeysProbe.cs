using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Threading.Tasks;
using Godot;
using PVZGodotZP.Core;
using PVZGodotZP.Level;
using PVZGodotZP.UI;
using PVZGodotZP.UI.Menus;
using PVZGodotZP.UI.Startup;

namespace PVZGodotZP.Dev;

/// <summary>
/// r138 real-window acceptance probe (800x600, never headless).
///   --case=speed       : real LevelScene 1-1 Battle + real Tab pushes: 100 → 30 → 200 → 100 TPS,
///                        wall-clock measured ticks and the visible FPS/TPS overlay; pause
///                        suspends/resumes both Slow and Fast; Won + scene exit reset to 1.0.
///   --case=ui          : real MainMenu -> Options -> More Settings -> Hotkeys. 15-row layout,
///                        hover/hit/selection/waiting, rebind Plant HP / Zombie HP, conflict swap,
///                        immediate cfg save, Back/Esc navigation, Reset, rebind to A/S again;
///                        leaves PlantHP=P / ZombieHP=Z saved for --case=persist.
///   --case=persist     : next process loads P / Z saved by the ui case.
///   --case=oldcfg      : seeded legacy cfg (no planthealth/zombiehealth, slow=T) loads old slow key
///                        and appends the new defaults when free.
///   --case=oldconflict : seeded legacy cfg (slot1=A, slow=S, no health fields) keeps old keys and
///                        leaves the conflicting new actions unbound (unique); Reset restores A/S.
/// </summary>
public partial class R138SpeedHotkeysProbe : Node2D
{
    private const BindingFlags F = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;
    private const float SlowScale = 0.3f;
    private const float FastScale = 2.0f;
    private static readonly Key[] s_defaultKeys =
    {
        Key.Key1, Key.Key2, Key.Key3, Key.Key4, Key.Key5, Key.Key6, Key.Key7, Key.Key8, Key.Key9, Key.Key0,
        Key.Q, Key.Tab, Key.F11, Key.A, Key.S,
    };
    private static readonly string[] s_rowIds =
    {
        "slot1", "slot2", "slot3", "slot4", "slot5", "slot6", "slot7", "slot8", "slot9", "slot10",
        "shovel", "slow", "fullscreen", "planthealth", "zombiehealth",
    };

    private string _out = "work/r138-speed-hotkeys/out/probe";
    private string _case = "speed";
    private string _tag = "run";
    private int _checks;
    private int _failures;
    private Vector2 _mouse;
    private bool _leftHeld;

    private readonly record struct Measure(double Tps, double Fps, int Ticks, int Frames);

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
            GD.PrintErr("R138 ABORT: real window required");
            GetTree().Quit(2);
            return;
        }
        MenuSettings.EnsureLoaded();
        GD.Print($"R138 begin case={_case} tag={_tag} out={_out} window={DisplayServer.WindowGetSize()} " +
                 $"visible={GetViewport().GetVisibleRect().Size} locale={StartupLanguage.GetCommandLineOverride()} " +
                 $"hotkeys=[{HotkeySummary()}] timeScale={Engine.TimeScale}");
        _ = RunAsync();
    }

    private void Check(string name, bool ok, string detail = "")
    {
        _checks++;
        if (!ok) _failures++;
        var line = $"R138 {(ok ? "PASS" : "FAIL")} {name}" + (detail.Length > 0 ? " | " + detail : "");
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
    private static bool NearF(float a, float b, float eps = 1e-5f) => MathF.Abs(a - b) <= eps;
    private static bool IsCountLine(string text, string prefix, int expected) => text == prefix + expected;

    private static string HotkeySummary()
    {
        var parts = new List<string>();
        for (var i = 0; i < MenuSettings.HotkeyActionCount && i < s_rowIds.Length; i++)
            parts.Add(s_rowIds[i] + "=" + (long)MenuSettings.GetHotkey(i));
        return string.Join(",", parts);
    }

    private static string ConfigText()
    {
        var path = ProjectSettings.GlobalizePath("user://menu_settings.cfg");
        return File.Exists(path) ? File.ReadAllText(path) : "<missing>";
    }

    private static bool AllBindingsUnique()
    {
        var seen = new HashSet<Key>();
        for (var i = 0; i < MenuSettings.HotkeyActionCount; i++)
        {
            var key = MenuSettings.GetHotkey(i);
            if (key == Key.None) continue;
            if (!seen.Add(key)) return false;
        }
        return true;
    }

    private static bool DefaultKeysMatch()
    {
        if (MenuSettings.HotkeyActionCount != s_defaultKeys.Length) return false;
        for (var i = 0; i < MenuSettings.HotkeyActionCount; i++)
            if (MenuSettings.GetHotkey(i) != s_defaultKeys[i]) return false;
        return true;
    }

    private async Task NextFrame() => await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    private async Task Frames(int n) { for (var i = 0; i < n; i++) await NextFrame(); }

    private async Task WaitMs(int ms)
    {
        var sw = Stopwatch.StartNew();
        while (sw.ElapsedMilliseconds < ms) await NextFrame();
    }

    private async Task<bool> WaitUntil(Func<bool> condition, int maxFrames = 8000)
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

    private async Task ClickAsync(Vector2 point)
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
        _leftHeld = false;
        GetViewport().PushInput(new InputEventMouseButton
        {
            Position = point, GlobalPosition = point, ButtonIndex = MouseButton.Left, Pressed = false, ButtonMask = 0,
        }, true);
        await NextFrame();
        await Frames(2);
    }

    private async Task PushKeyAsync(Key keycode)
    {
        GetViewport().PushInput(new InputEventKey { Keycode = keycode, PhysicalKeycode = keycode, Pressed = true }, true);
        await NextFrame();
        GetViewport().PushInput(new InputEventKey { Keycode = keycode, PhysicalKeycode = keycode, Pressed = false }, true);
        await NextFrame();
    }

    private async Task Shot(string name)
    {
        await Frames(1);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        var image = GetViewport().GetTexture()?.GetImage();
        if (image == null) { Check("shot " + name, false, "null image"); return; }
        var path = Path.Combine(_out, name + ".png");
        var error = image.SavePng(path);
        GD.Print($"R138 SHOT {name}.png err={error} raw={image.GetWidth()}x{image.GetHeight()}");
    }

    private async Task<Measure> MeasureAsync(LevelRuntime runtime, int ms)
    {
        var sw = Stopwatch.StartNew();
        var tick0 = runtime.BattleTick;
        var frames = 0;
        while (sw.ElapsedMilliseconds < ms) { await NextFrame(); frames++; }
        var elapsed = sw.Elapsed.TotalMilliseconds;
        var ticks = runtime.BattleTick - tick0;
        return new Measure(ticks * 1000.0 / elapsed, frames * 1000.0 / elapsed, ticks, frames);
    }

    private async Task RunAsync()
    {
        try
        {
            if (_case == "speed") await RunSpeedAsync();
            else if (_case == "ui") await RunUiAsync();
            else if (_case == "persist") await RunPersistAsync();
            else if (_case == "oldcfg") await RunOldCfgAsync();
            else if (_case == "oldconflict") await RunOldConflictAsync();
            else Check("known case", false, _case);
        }
        catch (Exception exception)
        {
            Check("unhandled exception", false, exception.ToString());
        }
        if (Engine.TimeScale != 1.0f) Engine.TimeScale = 1.0f;
        GD.Print($"R138 SUMMARY case={_case} tag={_tag} checks={_checks} failures={_failures}");
        await Frames(2);
        GetTree().Quit(_failures == 0 ? 0 : 1);
    }

    // ====================================================================== speed case
    private async Task<LevelScene?> SpawnLevelAsync()
    {
        var level = GD.Load<PackedScene>("res://src/Scenes/LevelScene.tscn")?.Instantiate<LevelScene>()
                    ?? throw new Exception("LevelScene.tscn missing");
        SetRaw(level, "_levelId", "1-1");
        SetRaw(level, "_seed", 12345u);
        SetRaw(level, "_startPhase", "battle");
        SetRaw(level, "_autoChooser", true);
        AddChild(level);
        var reached = await WaitUntil(() => Raw(level, "_runtime") is LevelRuntime r && r.Phase == LevelPhase.Battle, 8000);
        Check("speed: real 1-1 LevelScene reaches Battle", reached, $"phase={Prop(Raw(level, "_runtime"), "Phase")}");
        if (!reached) return null;
        await Frames(4);
        return level;
    }

    private async Task RunSpeedAsync()
    {
        await Frames(4);
        Check("speed: real window is 800x600 with the 800x600 visible viewport",
            DisplayServer.WindowGetSize() == new Vector2I(800, 600) && Near(GetViewport().GetVisibleRect().Size, new Vector2(800f, 600f)),
            $"window={DisplayServer.WindowGetSize()} visible={GetViewport().GetVisibleRect().Size}");
        MenuSettings.ShowPerformanceStats = true;
        var display = PerformanceDisplay.Instance ?? throw new Exception("PerformanceDisplay autoload missing");
        display.RefreshFromSettings("r138-probe");
        await Frames(2);
        Check("speed: FPS/TPS overlay is ON and visible before the level spawns", display.StatsVisible);
        var level = await SpawnLevelAsync();
        if (level == null) return;
        var runtime = (LevelRuntime)Raw(level, "_runtime")!;
        Check("speed: normal start: stage Normal, Engine.TimeScale 1.0, target TPS 100, nothing applied",
            level.BattleSpeedStage == SpeedStage.Normal && NearF((float)Engine.TimeScale, 1f, 1e-6f) &&
            level.SpeedCycleTargetTps == 100 && !level.SpeedTimeScaleApplied && !level.SlowModeActive && !level.FastModeActive);
        await WaitMs(1400);
        await Shot("r138_" + _tag + "_tps100_normal");
        Check("speed: normal overlay reads ~100 TPS from real simulation ticks and live FPS (FPS:n / TPS:n text)",
            display.StatsVisible && display.IsSimulationTpsSource && display.DisplayedTpsSource == "simulation" &&
            display.DisplayedTps >= 70 && display.DisplayedTps <= 130 && display.DisplayedFps >= 20 &&
            IsCountLine(display.DisplayedFpsText, "FPS:", display.DisplayedFps) &&
            IsCountLine(display.DisplayedTpsText, "TPS:", display.DisplayedTps),
            $"fps={display.DisplayedFps}[{display.DisplayedFpsText}] tps={display.DisplayedTps}[{display.DisplayedTpsText}] source={display.DisplayedTpsSource}");
        var normal = await MeasureAsync(runtime, 1200);
        GD.Print($"R138 SPEED normal tps={normal.Tps:F1} fps={normal.Fps:F1} ticks={normal.Ticks} frames={normal.Frames} displayTps={display.DisplayedTps} displayFps={display.DisplayedFps}");
        Check("speed: wall-clock normal cadence is ~100 TPS with live rendering",
            normal.Tps >= 70 && normal.Tps <= 130 && normal.Fps >= 20, $"tps={normal.Tps:F1} fps={normal.Fps:F1}");

        await PushKeyAsync(Key.Tab);
        await Frames(1);
        Check("speed: 1st Tab -> Slow 30 TPS stage (SlowModeActive, Engine.TimeScale=0.3, target 30, applied)",
            level.BattleSpeedStage == SpeedStage.Slow && level.SlowModeActive && level.SlowTimeScaleApplied &&
            !level.FastModeActive && level.SpeedCycleTargetTps == 30 && NearF((float)Engine.TimeScale, SlowScale),
            $"stage={level.BattleSpeedStage} ts={Engine.TimeScale} slowApplied={level.SlowTimeScaleApplied}");
        await WaitMs(1400);
        await Shot("r138_" + _tag + "_tps30_slow");
        Check("speed: Slow overlay reads ~30 TPS while FPS stays live (no synthesized/multiplied value)",
            display.IsSimulationTpsSource && display.DisplayedTps >= 18 && display.DisplayedTps <= 45 && display.DisplayedFps >= 20,
            $"fps={display.DisplayedFps} tps={display.DisplayedTps} text=[{display.DisplayedTpsText}]");
        var slow = await MeasureAsync(runtime, 1200);
        GD.Print($"R138 SPEED slow tps={slow.Tps:F1} fps={slow.Fps:F1} ticks={slow.Ticks} frames={slow.Frames} displayTps={display.DisplayedTps} displayFps={display.DisplayedFps}");
        Check("speed: wall-clock Slow cadence is ~30 TPS (about 0.3x normal) and render FPS stays live",
            slow.Tps >= 18 && slow.Tps <= 42 && slow.Tps / Math.Max(0.001, normal.Tps) >= 0.18 &&
            slow.Tps / Math.Max(0.001, normal.Tps) <= 0.45 && slow.Fps >= 20, $"tps={slow.Tps:F1} fps={slow.Fps:F1}");
        Check("speed: overlay TPS tracks the measured Slow ticks within tolerance",
            Math.Abs(display.DisplayedTps - slow.Tps) <= 8.0, $"shown={display.DisplayedTps} measured={slow.Tps:F1}");

        await PushKeyAsync(Key.Tab);
        await Frames(1);
        Check("speed: 2nd Tab -> Fast 200 TPS stage (FastModeActive, Engine.TimeScale=2.0, target 200, applied)",
            level.BattleSpeedStage == SpeedStage.Fast && level.FastModeActive && level.FastTimeScaleApplied &&
            !level.SlowModeActive && level.SpeedCycleTargetTps == 200 && NearF((float)Engine.TimeScale, FastScale),
            $"stage={level.BattleSpeedStage} ts={Engine.TimeScale} fastApplied={level.FastTimeScaleApplied}");
        await WaitMs(1400);
        await Shot("r138_" + _tag + "_tps200_fast");
        Check("speed: Fast overlay reads ~200 TPS while FPS stays live",
            display.IsSimulationTpsSource && display.DisplayedTps >= 150 && display.DisplayedTps <= 255 && display.DisplayedFps >= 20,
            $"fps={display.DisplayedFps} tps={display.DisplayedTps} text=[{display.DisplayedTpsText}]");
        var fast = await MeasureAsync(runtime, 1200);
        GD.Print($"R138 SPEED fast tps={fast.Tps:F1} fps={fast.Fps:F1} ticks={fast.Ticks} frames={fast.Frames} displayTps={display.DisplayedTps} displayFps={display.DisplayedFps}");
        Check("speed: wall-clock Fast cadence is ~200 TPS (about 2x normal, NOT 4x) and render FPS stays live",
            fast.Tps >= 150 && fast.Tps <= 250 && fast.Tps / Math.Max(0.001, normal.Tps) >= 1.55 &&
            fast.Tps / Math.Max(0.001, normal.Tps) <= 2.5 && fast.Fps >= 20, $"tps={fast.Tps:F1} fps={fast.Fps:F1}");
        Check("speed: overlay TPS tracks the measured Fast ticks within tolerance",
            Math.Abs(display.DisplayedTps - fast.Tps) <= 15.0, $"shown={display.DisplayedTps} measured={fast.Tps:F1}");

        await PushKeyAsync(Key.Tab);
        await Frames(1);
        Check("speed: 3rd Tab -> Normal 100 TPS (stage Normal, Engine.TimeScale=1.0, no speed flags)",
            level.BattleSpeedStage == SpeedStage.Normal && !level.SlowModeActive && !level.FastModeActive &&
            !level.SpeedTimeScaleApplied && NearF((float)Engine.TimeScale, 1f, 1e-6f),
            $"stage={level.BattleSpeedStage} ts={Engine.TimeScale}");
        await WaitMs(1400);
        await Shot("r138_" + _tag + "_restored100");
        Check("speed: restored overlay reads ~100 TPS with live FPS again",
            display.IsSimulationTpsSource && display.DisplayedTps >= 70 && display.DisplayedTps <= 130 && display.DisplayedFps >= 20,
            $"fps={display.DisplayedFps} tps={display.DisplayedTps}");
        var restored = await MeasureAsync(runtime, 1200);
        GD.Print($"R138 SPEED restored tps={restored.Tps:F1} fps={restored.Fps:F1} ticks={restored.Ticks} frames={restored.Frames} displayTps={display.DisplayedTps} displayFps={display.DisplayedFps}");
        Check("speed: after the 3rd Tab wall-clock cadence is back to ~100 TPS (no 2x / 4x residue)",
            restored.Tps >= 70 && restored.Tps <= 130 && restored.Fps >= 20, $"tps={restored.Tps:F1} fps={restored.Fps:F1}");

        // ---- pause suspends the Slow stage, resume restores 0.3 ----
        await PushKeyAsync(Key.Tab);
        await Frames(1);
        Check("pause: Slow 30 TPS active before pausing", level.SlowModeActive && NearF((float)Engine.TimeScale, SlowScale));
        Call(level, "SetPaused", true, false);
        await Frames(3);
        Check("pause: opening pause suspends Engine.TimeScale to 1.0 while the Slow stage is remembered",
            (bool)(Raw(level, "_paused") ?? false) && NearF((float)Engine.TimeScale, 1f, 1e-6f) &&
            level.SlowModeActive && level.SpeedCycleSuspended && !level.SlowTimeScaleApplied && !level.SpeedTimeScaleApplied,
            $"paused={Raw(level, "_paused")} ts={Engine.TimeScale} slow={level.SlowModeActive} suspended={level.SpeedCycleSuspended}");
        var pausedTick = runtime.BattleTick;
        await WaitMs(1300);
        await Shot("r138_" + _tag + "_paused_slow");
        Check("pause: board tick is frozen while paused and the overlay TPS truthfully drops to 0",
            runtime.BattleTick == pausedTick && display.DisplayedTps <= 1,
            $"tick={runtime.BattleTick} frozenAt={pausedTick} tps={display.DisplayedTps}");
        await PushKeyAsync(Key.Tab);
        Check("pause: Tab is ignored while paused (Slow stage stays, suspended, TimeScale 1.0)",
            level.SlowModeActive && level.SpeedCycleSuspended && NearF((float)Engine.TimeScale, 1f, 1e-6f) &&
            runtime.BattleTick == pausedTick);
        Call(level, "SetPaused", false, false);
        await Frames(3);
        Check("pause: resuming restores Engine.TimeScale=0.3, SlowTimeScaleApplied and clears suspension",
            !(bool)(Raw(level, "_paused") ?? false) && level.SlowTimeScaleApplied && !level.SpeedCycleSuspended &&
            NearF((float)Engine.TimeScale, SlowScale), $"ts={Engine.TimeScale} applied={level.SlowTimeScaleApplied}");
        await WaitMs(1400);
        await Shot("r138_" + _tag + "_resumed_slow");
        Check("pause: after resuming Slow the overlay reads ~30 TPS again",
            display.DisplayedTps >= 18 && display.DisplayedTps <= 45, $"tps={display.DisplayedTps}");

        // ---- pause suspends the Fast stage, resume restores 2.0 ----
        await PushKeyAsync(Key.Tab);
        await Frames(1);
        Check("pause: Fast 200 TPS active before the second pause", level.FastModeActive && NearF((float)Engine.TimeScale, FastScale));
        Call(level, "SetPaused", true, false);
        await Frames(3);
        Check("pause: opening pause suspends Engine.TimeScale to 1.0 while the Fast stage is remembered",
            (bool)(Raw(level, "_paused") ?? false) && NearF((float)Engine.TimeScale, 1f, 1e-6f) &&
            level.FastModeActive && level.SpeedCycleSuspended && !level.FastTimeScaleApplied && !level.SpeedTimeScaleApplied,
            $"paused={Raw(level, "_paused")} ts={Engine.TimeScale} fast={level.FastModeActive} suspended={level.SpeedCycleSuspended}");
        var pausedTickFast = runtime.BattleTick;
        await WaitMs(1300);
        await Shot("r138_" + _tag + "_paused_fast");
        Check("pause: board tick is frozen while paused in Fast and the overlay TPS truthfully drops to 0",
            runtime.BattleTick == pausedTickFast && display.DisplayedTps <= 1,
            $"tick={runtime.BattleTick} frozenAt={pausedTickFast} tps={display.DisplayedTps}");
        Call(level, "SetPaused", false, false);
        await Frames(3);
        Check("pause: resuming restores Engine.TimeScale=2.0, FastTimeScaleApplied and clears suspension",
            !(bool)(Raw(level, "_paused") ?? false) && level.FastTimeScaleApplied && !level.SpeedCycleSuspended &&
            NearF((float)Engine.TimeScale, FastScale), $"ts={Engine.TimeScale} applied={level.FastTimeScaleApplied}");
        await WaitMs(1400);
        await Shot("r138_" + _tag + "_resumed_fast");
        Check("pause: after resuming Fast the overlay reads ~200 TPS again",
            display.DisplayedTps >= 150 && display.DisplayedTps <= 255, $"tps={display.DisplayedTps}");
        await PushKeyAsync(Key.Tab);
        await Frames(1);
        Check("pause: Tab after resume returns Fast -> Normal at 1.0",
            level.BattleSpeedStage == SpeedStage.Normal && !level.FastModeActive && !level.SlowModeActive &&
            NearF((float)Engine.TimeScale, 1f, 1e-6f));

        // ---- leaving Battle (real award path -> Won) gives 100 back ----
        await PushKeyAsync(Key.Tab);
        await PushKeyAsync(Key.Tab);
        await Frames(1);
        Check("phase: Fast 2.0 armed before the battle ends", level.FastModeActive && NearF((float)Engine.TimeScale, FastScale));
        var started = runtime.StartLevelAwardForTest(400f, 240f);
        var collected = runtime.CollectLevelAward();
        var steps = 0;
        while (runtime.Phase == LevelPhase.Battle && steps++ < 5000) runtime.Step();
        Check("phase: real level-award path reaches Won", started && collected && runtime.Phase == LevelPhase.Won,
            $"started={started} collected={collected} phase={runtime.Phase} steps={steps}");
        await Frames(3);
        Check("phase: non-Battle resets the cycle to Normal/100 TPS at Engine.TimeScale 1.0 with no residual flags",
            level.BattleSpeedStage == SpeedStage.Normal && !level.SlowModeActive && !level.FastModeActive &&
            !level.SpeedTimeScaleApplied && NearF((float)Engine.TimeScale, 1f, 1e-6f),
            $"stage={level.BattleSpeedStage} ts={Engine.TimeScale} applied={level.SpeedTimeScaleApplied}");
        await WaitMs(1400);
        await Shot("r138_" + _tag + "_won_reset100");
        Check("phase: overlay returns to ~100 TPS after the battle ended",
            display.DisplayedTps >= 70 && display.DisplayedTps <= 130, $"tps={display.DisplayedTps}");
        level.QueueFree();
        await Frames(2);
        Check("phase: the Won level was freed with Engine.TimeScale 1.0", NearF((float)Engine.TimeScale, 1f, 1e-6f));

        // ---- leaving the level while Fast is armed also resets ----
        var exitLevel = await SpawnLevelAsync();
        if (exitLevel == null) return;
        await PushKeyAsync(Key.Tab);
        await PushKeyAsync(Key.Tab);
        await Frames(2);
        Check("exit: Fast 2.0 armed before leaving the level", exitLevel.FastModeActive && NearF((float)Engine.TimeScale, FastScale));
        exitLevel.QueueFree();
        await Frames(2);
        Check("exit: leaving the level resets Engine.TimeScale to 1.0", NearF((float)Engine.TimeScale, 1f, 1e-6f), $"ts={Engine.TimeScale}");
        Check("exit: level instance was freed", !GodotObject.IsInstanceValid(exitLevel));
    }

    // ====================================================================== ui case
    private async Task RunUiAsync()
    {
        await Frames(4);
        var visible = GetViewport().GetVisibleRect().Size;
        var rootOffset = WidescreenLayout.ContentOffset(visible);
        Check("ui: real window is 800x600 with visible viewport 800x600",
            DisplayServer.WindowGetSize() == new Vector2I(800, 600) && Near(visible, new Vector2(800f, 600f)),
            $"window={DisplayServer.WindowGetSize()} visible={visible}");
        Check("ui: fresh cfg registers 15 actions; defaults: slow=Tab, fullscreen=F11, planthealth=A, zombiehealth=S",
            MenuSettings.HotkeyActionCount == 15 && MenuSettings.HotkeySlowIndex == 11 &&
            MenuSettings.HotkeyFullscreenIndex == 12 && MenuSettings.HotkeyPlantHealthIndex == 13 &&
            MenuSettings.HotkeyZombieHealthIndex == 14 && MenuSettings.GetHotkey(11) == Key.Tab &&
            MenuSettings.GetHotkey(12) == Key.F11 && MenuSettings.GetHotkey(13) == Key.A &&
            MenuSettings.GetHotkey(14) == Key.S && MenuSettings.DefaultHotkeys.Count == 15 &&
            MenuSettings.Hotkeys.Count == 15 && DefaultKeysMatch(), HotkeySummary());

        var menu = GD.Load<PackedScene>("res://src/Scenes/MainMenu.tscn")?.Instantiate<SelectorMenuScreen>()
                   ?? throw new Exception("MainMenu.tscn missing");
        AddChild(menu);
        var idle = await WaitUntil(() => Raw(menu, "_phase")?.ToString() == "Idle", 5000);
        Check("ui: real main menu reaches Idle", idle, $"phase={Raw(menu, "_phase")}");
        if (!idle) return;
        await Frames(5);
        visible = GetViewport().GetVisibleRect().Size;
        rootOffset = WidescreenLayout.ContentOffset(visible);
        Call(menu, "OpenOptions");
        await Frames(5);
        var options = Raw(menu, "_options") as OptionsOverlay;
        Check("ui: main menu Options overlay opens", options != null && GodotObject.IsInstanceValid(options));
        if (options == null) return;
        await ClickAsync(rootOffset + OptionsOverlay.MoreSettingsButtonRect.GetCenter());
        await Frames(6);
        var page = menu.ActiveMoreSettings;
        Check("ui: real click on Options' More Settings stone opens the normal page; Options closes",
            page != null && menu.IsMoreSettingsOpen() && Raw(menu, "_options") == null);
        if (page == null) return;
        await ClickAsync(rootOffset + MoreSettingsPage.HotkeysButtonRect.GetCenter());
        await Frames(4);
        Check("ui: original-stone Hotkeys entry opens the subpage on the same live page",
            page.HotkeysPageOpen && GodotObject.IsInstanceValid(page) && menu.IsMoreSettingsOpen());
        Check("ui: subpage reports 15 rows in the documented r138 order",
            page.HotkeyRowCount == 15 && MenuSettings.HotkeyActionCount == 15,
            $"rows={page.HotkeyRowCount} id0={page.HotkeyRowId(0)} id14={page.HotkeyRowId(14)}");
        var idsOk = page.HotkeyRowCount == 15;
        for (var i = 0; i < page.HotkeyRowCount; i++)
            if (page.HotkeyRowId(i) != s_rowIds[i]) idsOk = false;
        Check("ui: row ids are slot1..slot10, shovel, slow, fullscreen, planthealth, zombiehealth", idsOk);
        var rowsOk = true;
        for (var i = 0; i < 15; i++)
        {
            var expected = new Rect2(68f + i % 3 * 227f, 124f + i / 3 * 50f, 209f, 46f);
            var rect = page.HotkeyRowRect(i);
            if (rect != expected || rect.Position.X < 0 || rect.Position.Y < 0 || rect.End.X > 800f || rect.End.Y > 376f) rowsOk = false;
        }
        Check("ui: 15 rows use 209x46 stones in a 3x5 grid (top 124, step 50, 3 columns)", rowsOk);
        Check("ui: Reset/Clear sit below the last row at (295,376)/(522,376); Back slab is unchanged at (218,432,360,100)",
            MoreSettingsPage.HotkeyResetRect == new Rect2(295f, 376f, 209f, 46f) &&
            MoreSettingsPage.HotkeyClearRect == new Rect2(522f, 376f, 209f, 46f) &&
            MoreSettingsPage.BackButtonRect == new Rect2(218f, 432f, 360f, 100f) &&
            MoreSettingsPage.HotkeyResetRect.Position.Y >= page.HotkeyRowRect(14).End.Y &&
            MoreSettingsPage.HotkeyClearRect.Position.Y >= page.HotkeyRowRect(14).End.Y &&
            MoreSettingsPage.HotkeyResetRect.End.Y < MoreSettingsPage.BackButtonRect.Position.Y &&
            MoreSettingsPage.HotkeyClearRect.End.Y < MoreSettingsPage.BackButtonRect.Position.Y);
        var allRects = new List<Rect2>();
        for (var i = 0; i < 15; i++) allRects.Add(page.HotkeyRowRect(i));
        allRects.Add(MoreSettingsPage.HotkeyResetRect);
        allRects.Add(MoreSettingsPage.HotkeyClearRect);
        allRects.Add(MoreSettingsPage.BackButtonRect);
        var noOverlap = true;
        for (var i = 0; i < allRects.Count; i++)
        {
            var r = allRects[i];
            if (r.Position.X < 0 || r.Position.Y < 0 || r.End.X > 800f || r.End.Y > 600f) noOverlap = false;
            for (var j = i + 1; j < allRects.Count; j++)
                if (r.Intersects(allRects[j])) noOverlap = false;
        }
        Check("ui: all 15 hotkey rows + Reset + Clear + Back are inside 800x600 and pairwise non-overlapping", noOverlap);
        var chinese = page.Localization?.IsChinese == true;
        Check("ui: captions: Speed Cycle=11, Plant HP=13, Zombie HP=14 with default keys TAB/A/S",
            page.HotkeyRowDisplayText(11) == (chinese ? "速度循环: TAB" : "Speed Cycle: TAB") &&
            page.HotkeyRowDisplayText(13) == (chinese ? "植物血量: A" : "Plant HP: A") &&
            page.HotkeyRowDisplayText(14) == (chinese ? "僵尸血量: S" : "Zombie HP: S") &&
            page.HotkeyRowDisplayText(12) == (chinese ? "全屏: F11" : "Fullscreen: F11"),
            $"r11=[{page.HotkeyRowDisplayText(11)}] r12=[{page.HotkeyRowDisplayText(12)}] r13=[{page.HotkeyRowDisplayText(13)}] r14=[{page.HotkeyRowDisplayText(14)}] chinese={chinese}");
        var hitOk = true;
        for (var i = 0; i < 15; i++)
            if (MoreSettingsPage.HotkeyRowIndexAt(page.HotkeyRowRect(i).GetCenter()) != i) hitOk = false;
        Check("ui: hit-test helper maps every row centre to its own index (and Reset/Clear/gap to -1)",
            hitOk && MoreSettingsPage.HotkeyRowIndexAt(MoreSettingsPage.HotkeyResetRect.GetCenter()) == -1 &&
            MoreSettingsPage.HotkeyRowIndexAt(MoreSettingsPage.HotkeyClearRect.GetCenter()) == -1 &&
            MoreSettingsPage.HotkeyRowIndexAt(page.HotkeyRowRect(14).End + new Vector2(6f, 3f)) == -1);
        await Shot("r138_" + _tag + "_hotkeys_defaults");

        // Hover: the same painted rects resolve the mouse hover row (GetLocalMousePosition).
        PushMotion(rootOffset + page.HotkeyRowRect(13).GetCenter());
        await Frames(1);
        Check("ui: hover on the Plant HP stone resolves to row 13", page.HotkeyHoverRow == 13, $"hover={page.HotkeyHoverRow}");
        PushMotion(rootOffset + page.HotkeyRowRect(14).GetCenter());
        await Frames(1);
        Check("ui: hover on the Zombie HP stone resolves to row 14", page.HotkeyHoverRow == 14, $"hover={page.HotkeyHoverRow}");
        PushMotion(rootOffset + MoreSettingsPage.HotkeyResetRect.GetCenter());
        await Frames(1);
        Check("ui: hover on Reset/Clear is not a hotkey row", page.HotkeyHoverRow == -1, $"hover={page.HotkeyHoverRow}");

        // Waiting / cancel / rebind / immediate save on the two new actions.
        await ClickAsync(rootOffset + page.HotkeyRowRect(13).GetCenter());
        await Frames(1);
        Check("ui: clicking Plant HP selects the row and waits for a key (caption placeholder, capture guard active)",
            page.HotkeysPageOpen && page.HotkeyAwaitingKey && page.HotkeyWaitingRow == 13 && page.HotkeySelectedRow == 13 &&
            MoreSettingsPage.AnyHotkeyCaptureActive && page.HotkeyRowDisplayText(13).EndsWith("..."),
            $"awaiting={page.HotkeyAwaitingKey} row={page.HotkeyWaitingRow} text=[{page.HotkeyRowDisplayText(13)}]");
        await Shot("r138_" + _tag + "_waiting_plant_hp");
        await PushKeyAsync(Key.Escape);
        await Frames(2);
        Check("ui: Esc cancels the wait, stays in the subpage and leaves Plant HP=A unchanged",
            page.HotkeysPageOpen && !page.HotkeyAwaitingKey && MenuSettings.GetHotkey(13) == Key.A);
        await ClickAsync(rootOffset + page.HotkeyRowRect(13).GetCenter());
        await Frames(1);
        await PushKeyAsync(Key.P);
        await Frames(2);
        Check("ui: waiting Plant HP + P rebinds it and immediately saves hotkeys/planthealth=P (cfg checked before closing the page)",
            page.HotkeysPageOpen && !page.HotkeyAwaitingKey && MenuSettings.GetHotkey(13) == Key.P &&
            page.HotkeyRowDisplayText(13).EndsWith(": P") && ConfigText().Contains("planthealth=" + (long)Key.P) &&
            !MoreSettingsPage.AnyHotkeyCaptureActive, HotkeySummary());
        await ClickAsync(rootOffset + page.HotkeyRowRect(14).GetCenter());
        await Frames(1);
        await PushKeyAsync(Key.Z);
        await Frames(2);
        Check("ui: waiting Zombie HP + Z rebinds it and immediately saves hotkeys/zombiehealth=Z",
            !page.HotkeyAwaitingKey && MenuSettings.GetHotkey(14) == Key.Z &&
            page.HotkeyRowDisplayText(14).EndsWith(": Z") && ConfigText().Contains("zombiehealth=" + (long)Key.Z) &&
            AllBindingsUnique(), HotkeySummary());
        await ClickAsync(rootOffset + page.HotkeyRowRect(13).GetCenter());
        await Frames(1);
        await PushKeyAsync(Key.Z);
        await Frames(2);
        Check("ui: Plant HP capturing Zombie HP's Z swaps: planthealth=Z, zombiehealth=old P, persisted and unique",
            MenuSettings.GetHotkey(13) == Key.Z && MenuSettings.GetHotkey(14) == Key.P && AllBindingsUnique() &&
            ConfigText().Contains("planthealth=" + (long)Key.Z) && ConfigText().Contains("zombiehealth=" + (long)Key.P),
            HotkeySummary());
        await Shot("r138_" + _tag + "_hotkeys_rebound_pz_swapped");

        // Navigation: Back to the main settings page, reopen, Esc back, reopen.
        await ClickAsync(rootOffset + MoreSettingsPage.BackButtonRect.GetCenter());
        await Frames(3);
        Check("ui: subpage Back slab returns to the main settings page (same live page, no overlap hit)",
            !page.HotkeysPageOpen && GodotObject.IsInstanceValid(page) && menu.IsMoreSettingsOpen());
        await ClickAsync(rootOffset + MoreSettingsPage.HotkeysButtonRect.GetCenter());
        await Frames(2);
        Check("ui: Hotkeys subpage reopens from the main page", page.HotkeysPageOpen && page.HotkeyRowCount == 15);
        await PushKeyAsync(Key.Escape);
        await Frames(2);
        Check("ui: Esc on the subpage (not waiting) returns to the main settings page",
            !page.HotkeysPageOpen && GodotObject.IsInstanceValid(page) && menu.IsMoreSettingsOpen());
        await ClickAsync(rootOffset + MoreSettingsPage.HotkeysButtonRect.GetCenter());
        await Frames(2);
        Check("ui: Hotkeys subpage is reachable again for Reset / A-S rebind coverage", page.HotkeysPageOpen);

        // Reset returns all 15 defaults (incl. Plant HP=A / Zombie HP=S) in memory and cfg.
        await ClickAsync(rootOffset + MoreSettingsPage.HotkeyResetRect.GetCenter());
        await Frames(2);
        Check("ui: Reset restores all 15 defaults (Plant HP=A, Zombie HP=S, Speed=Tab, Fullscreen=F11) in memory and cfg",
            DefaultKeysMatch() && ConfigText().Contains("planthealth=" + (long)Key.A) &&
            ConfigText().Contains("zombiehealth=" + (long)Key.S) && ConfigText().Contains("slow=" + (long)Key.Tab) &&
            ConfigText().Contains("fullscreen=" + (long)Key.F11), HotkeySummary());
        await Shot("r138_" + _tag + "_hotkeys_reset_defaults");

        // Rebind Plant HP away and then literally bind it to A again; same for Zombie HP and S.
        await ClickAsync(rootOffset + page.HotkeyRowRect(13).GetCenter());
        await Frames(1);
        await PushKeyAsync(Key.X);
        await Frames(2);
        Check("ui: Plant HP can be moved off A to X (saved)",
            MenuSettings.GetHotkey(13) == Key.X && ConfigText().Contains("planthealth=" + (long)Key.X));
        await ClickAsync(rootOffset + page.HotkeyRowRect(13).GetCenter());
        await Frames(1);
        await PushKeyAsync(Key.A);
        await Frames(2);
        Check("ui: Plant HP rebound back to A from the settings page and saved (hotkeys/planthealth=65)",
            MenuSettings.GetHotkey(13) == Key.A && ConfigText().Contains("planthealth=" + (long)Key.A) &&
            page.HotkeyRowDisplayText(13).EndsWith(": A") && AllBindingsUnique(), HotkeySummary());
        await ClickAsync(rootOffset + page.HotkeyRowRect(14).GetCenter());
        await Frames(1);
        await PushKeyAsync(Key.C);
        await Frames(2);
        Check("ui: Zombie HP can be moved off S to C (saved)",
            MenuSettings.GetHotkey(14) == Key.C && ConfigText().Contains("zombiehealth=" + (long)Key.C));
        await ClickAsync(rootOffset + page.HotkeyRowRect(14).GetCenter());
        await Frames(1);
        await PushKeyAsync(Key.S);
        await Frames(2);
        Check("ui: Zombie HP rebound back to S from the settings page and saved (hotkeys/zombiehealth=83)",
            MenuSettings.GetHotkey(14) == Key.S && ConfigText().Contains("zombiehealth=" + (long)Key.S) &&
            page.HotkeyRowDisplayText(14).EndsWith(": S") && DefaultKeysMatch(), HotkeySummary());

        // Leave a non-default rebind persisted for the separate-process persist case.
        await ClickAsync(rootOffset + page.HotkeyRowRect(13).GetCenter());
        await Frames(1);
        await PushKeyAsync(Key.P);
        await Frames(2);
        await ClickAsync(rootOffset + page.HotkeyRowRect(14).GetCenter());
        await Frames(1);
        await PushKeyAsync(Key.Z);
        await Frames(2);
        Check("ui: final r138 rebinds persisted: planthealth=P (80), zombiehealth=Z (90), unique",
            MenuSettings.GetHotkey(13) == Key.P && MenuSettings.GetHotkey(14) == Key.Z && AllBindingsUnique() &&
            ConfigText().Contains("planthealth=" + (long)Key.P) && ConfigText().Contains("zombiehealth=" + (long)Key.Z),
            HotkeySummary());
        await Shot("r138_" + _tag + "_hotkeys_final_pz");
        await ClickAsync(rootOffset + MoreSettingsPage.BackButtonRect.GetCenter());
        await Frames(3);
        Check("ui: final Back returns to main settings page; Back/Esc closes it to a fresh Options overlay",
            !page.HotkeysPageOpen && GodotObject.IsInstanceValid(page) && menu.IsMoreSettingsOpen());
        await PushKeyAsync(Key.Escape);
        await Frames(5);
        var optionsAgain = Raw(menu, "_options") as OptionsOverlay;
        Check("ui: Esc on the main settings page closes it and returns a fresh Options overlay",
            !menu.IsMoreSettingsOpen() && !GodotObject.IsInstanceValid(page) && optionsAgain != null &&
            GodotObject.IsInstanceValid(optionsAgain));
        Check("ui: closing did not lose the persisted r138 rebinds", MenuSettings.GetHotkey(13) == Key.P && MenuSettings.GetHotkey(14) == Key.Z);
    }

    // ====================================================================== next-process persist
    private async Task RunPersistAsync()
    {
        await Frames(4);
        Check("persist: next process loaded the saved r138 rebinds Plant HP=P, Zombie HP=Z",
            MenuSettings.HotkeyActionCount == 15 && MenuSettings.GetHotkey(13) == Key.P && MenuSettings.GetHotkey(14) == Key.Z,
            HotkeySummary());
        Check("persist: untouched actions stayed at defaults (slot1=Key1, slow=Tab, fullscreen=F11) and all bindings are unique",
            MenuSettings.GetHotkey(0) == Key.Key1 && MenuSettings.GetHotkey(11) == Key.Tab &&
            MenuSettings.GetHotkey(12) == Key.F11 && AllBindingsUnique(), HotkeySummary());
        Check("persist: cfg text contains planthealth=80 and zombiehealth=90",
            ConfigText().Contains("planthealth=" + (long)Key.P) && ConfigText().Contains("zombiehealth=" + (long)Key.Z));
    }

    // ====================================================================== legacy cfg (old slow key)
    private async Task RunOldCfgAsync()
    {
        await Frames(4);
        Check("oldcfg: legacy cfg without planthealth/zombiehealth still loads the old slow=T key",
            MenuSettings.GetHotkey(MenuSettings.HotkeySlowIndex) == Key.T && MenuSettings.GetHotkey(1) == Key.Key2,
            HotkeySummary());
        Check("oldcfg: new health defaults A/S are appended when those keys are free (old bindings untouched)",
            MenuSettings.GetHotkey(13) == Key.A && MenuSettings.GetHotkey(14) == Key.S &&
            MenuSettings.GetHotkey(0) == Key.Key1 && MenuSettings.GetHotkey(11) == Key.T && AllBindingsUnique(), HotkeySummary());
        Check("oldcfg: missing health fields are still missing in the on-disk cfg until the next Save",
            !ConfigText().Contains("planthealth=") && !ConfigText().Contains("zombiehealth="));
    }

    private async Task RunOldConflictAsync()
    {
        await Frames(4);
        Check("oldconflict: legacy cfg keeps old slot1=A, shovel=F, slow=S and fullscreen=F11 untouched",
            MenuSettings.GetHotkey(0) == Key.A && MenuSettings.GetHotkey(10) == Key.F &&
            MenuSettings.GetHotkey(11) == Key.S && MenuSettings.GetHotkey(12) == Key.F11, HotkeySummary());
        Check("oldconflict: missing health fields do not duplicate A/S: both new actions load unbound (Key.None); all bindings unique",
            MenuSettings.GetHotkey(13) == Key.None && MenuSettings.GetHotkey(14) == Key.None && AllBindingsUnique(),
            HotkeySummary());
        MenuSettings.ResetHotkeysToDefaults();
        MenuSettings.Save();
        Check("oldconflict: explicit Reset restores all 15 defaults incl. Plant HP=A and Zombie HP=S and persists all 15 cfg keys",
            DefaultKeysMatch() && ConfigText().Contains("planthealth=" + (long)Key.A) &&
            ConfigText().Contains("zombiehealth=" + (long)Key.S) && ConfigText().Contains("slow=" + (long)Key.Tab),
            HotkeySummary());
    }
}
