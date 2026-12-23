using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.Level;
using PVZGodotZP.Presentation.Actors;
using PVZGodotZP.Presentation.Combat;
using PVZGodotZP.Presentation.Reanim;
using PVZGodotZP.UI;
using PVZGodotZP.UI.Menus;

namespace PVZGodotZP.Dev;

/// <summary>
/// r113 real-window acceptance probe (run with a REAL window; never headless):
///   --case=slow : real LevelScene + real Tab hotkey on 4:3 800x600 / 16:9 1280x720 / 1920x1080.
///                 r138 three-state cycle: Engine.TimeScale 1.0 -> 0.3 -> 2.0 -> 1.0; measured
///                 BattleTick TPS ~100 -> ~30 -> ~200 -> ~100; pause suspends either stage to
///                 1.0 (ticks frozen) and resume restores it (0.3 / 2.0); exit resets 1.0.
///   --case=fade : 30 x 100 Hz tick wave entrance alpha schedule. A synthetic wave with staggered
///                 followers (basic, cone armor, bucket armor, flag companion, dancer spotlight,
///                 shield zombie) gives an exact per-tick alpha table + screenshots; then the REAL
///                 1-2 LevelScene wave generator is stepped tick-by-tick in the real 16:9/4:3 window.
///                 Every tick is produced by LevelRuntime.Step() with Engine.TimeScale=0, so the
///                 only clock that can move the fade is the 100 Hz simulation tick.
///   --case=dave : real 1-5 first-run Dave dialogues (2400, 2406) + shovel advice (state 15), then
///                 real 1-3 MoreSun advice: checks the actual draw rectangles / actor layer / arrow
///                 pointer X against the original 4:3 screen positions for 1280x720, 1920x1080, 800x600.
/// --out=dir --tag=name
/// </summary>
public partial class R113LevelFeelProbe : Node2D
{
    private const BindingFlags F = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;
    private string _case = "smoke";
    private string _out = "work/r113-level-feel/out/probe";
    private string _tag = "run";
    private bool _zh;
    private int _checks;
    private int _failures;
    private GameData? _data;

    private static object? Raw(object? target, string name) => target?.GetType().GetField(name, F)?.GetValue(target);
    private static object? Prop(object? target, string name) => target?.GetType().GetProperty(name, F)?.GetValue(target);
    private static object? Call(object target, string name, params object?[] args) =>
        (target.GetType().GetMethod(name, F) ?? throw new Exception("missing method " + name)).Invoke(target, args);
    private static void SetRaw(object target, string name, object? value) =>
        (target.GetType().GetField(name, F) ?? throw new Exception("missing field " + name)).SetValue(target, value);
    private static bool Near(float a, float b, float eps = 0.0001f) => MathF.Abs(a - b) <= eps;

    private void Check(string name, bool ok, string detail = "")
    {
        _checks++;
        if (!ok) _failures++;
        var line = "R113 " + (ok ? "PASS " : "FAIL ") + name + (detail.Length > 0 ? " | " + detail : "");
        GD.Print(line);
        if (!ok) GD.PrintErr(line);
    }

    private void Log(string s) => GD.Print("R113 INFO " + s);

    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        foreach (var raw in OS.GetCmdlineUserArgs())
        {
            if (raw.StartsWith("--case=", StringComparison.Ordinal)) _case = raw[7..];
            else if (raw.StartsWith("--mode=", StringComparison.Ordinal)) _case = raw[7..];
            else if (raw.StartsWith("--out=", StringComparison.Ordinal)) _out = raw[6..];
            else if (raw.StartsWith("--tag=", StringComparison.Ordinal)) _tag = raw[6..];
            else if (raw.StartsWith("--locale=", StringComparison.Ordinal))
                _zh = raw[9..].StartsWith("zh", StringComparison.OrdinalIgnoreCase);
        }
        if (!Path.IsPathRooted(_out)) _out = Path.Combine(ProjectSettings.GlobalizePath("res://"), _out.Replace('/', Path.DirectorySeparatorChar));
        _out = Path.GetFullPath(_out);
        Directory.CreateDirectory(_out);
        if (DisplayServer.GetName() == "headless")
        {
            GD.PrintErr("R113 ABORT: a real window is required");
            GetTree().Quit(2);
            return;
        }
        MenuSettings.EnsureLoaded();
        WidescreenLayout.ApplyDisplayMode(MenuSettings.Widescreen16x9);
        GD.Print("R113 BEGIN case=" + _case + " tag=" + _tag + " out=" + _out +
                 " window=" + DisplayServer.WindowGetSize() + " visible=" + GetViewport().GetVisibleRect().Size +
                 " wideCfg=" + MenuSettings.Widescreen16x9 + " zh=" + _zh);
        _ = RunAsync();
    }

    private async Task RunAsync()
    {
        try
        {
            if (_case == "slow") await RunSlowAsync();
            else if (_case == "fade") await RunFadeAsync();
            else if (_case == "dave") await RunDaveAsync();
            else Check("known case", false, _case);
        }
        catch (Exception exception)
        {
            _failures++;
            GD.PrintErr("R113 EXCEPTION " + exception);
        }
        finally
        {
            if (Engine.TimeScale == 0 || Math.Abs(Engine.TimeScale - 1.0) > 1e-4) Engine.TimeScale = 1.0;
            GetTree().Paused = false;
        }
        GD.Print("R113 SUMMARY case=" + _case + " tag=" + _tag + " checks=" + _checks + " failures=" + _failures);
        await Frames(2);
        GetTree().Quit(_failures == 0 && _checks > 0 ? 0 : 1);
    }


    private async Task NextFrame() => await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    private async Task Frames(int n) { for (var i = 0; i < n; i++) await NextFrame(); }

    private async Task WaitSeconds(double seconds)
    {
        // Wall-clock wait, independent of Engine.TimeScale / tree timers.
        var sw = Stopwatch.StartNew();
        while (sw.Elapsed.TotalSeconds < seconds) await NextFrame();
    }

    private async Task<bool> WaitUntil(Func<bool> condition, int maxFrames = 4000)
    {
        for (var i = 0; i < maxFrames; i++)
        {
            if (condition()) return true;
            await NextFrame();
        }
        return false;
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
        GD.Print("R113 SHOT " + name + ".png err=" + error + " raw=" + image.GetWidth() + "x" + image.GetHeight());
        return image;
    }

    private async Task PushKeyAsync(Key keycode)
    {
        GetViewport().PushInput(new InputEventKey { Keycode = keycode, PhysicalKeycode = keycode, Pressed = true }, true);
        await NextFrame();
        GetViewport().PushInput(new InputEventKey { Keycode = keycode, PhysicalKeycode = keycode, Pressed = false }, true);
        await NextFrame();
    }

    // =========================================================================================
    // 1) Slow mode: Tab => Engine.TimeScale 0.3 (~30 TPS), normal 1.0, pause suspends, exit resets.
    // =========================================================================================
    private async Task<LevelScene?> SpawnSlowBattleAsync()
    {
        var level = GD.Load<PackedScene>("res://src/Scenes/LevelScene.tscn")?.Instantiate<LevelScene>()
                    ?? throw new Exception("LevelScene.tscn missing");
        SetRaw(level, "_levelId", "1-1");
        SetRaw(level, "_seed", 12345u);
        SetRaw(level, "_startPhase", "battle");
        SetRaw(level, "_autoChooser", true);
        AddChild(level);
        var reached = await WaitUntil(() => Raw(level, "_runtime") is LevelRuntime r && r.Phase == LevelPhase.Battle, 6000);
        Check("slow: real LevelScene 1-1 reaches Battle", reached, "phase=" + Prop(Raw(level, "_runtime"), "Phase"));
        if (!reached) return null;
        await Frames(4);
        return level;
    }

    private async Task RunSlowAsync()
    {
        var visible = GetViewport().GetVisibleRect().Size;
        var wide = WidescreenLayout.ContentOffset(visible).X > 0.01f;
        Check("slow: window shape is the requested mode", (wide && WidescreenLayout.IsWidescreenWindowSize(DisplayServer.WindowGetSize())) ||
                                                         (!wide && Mathf.Abs(visible.X - 800f) < 0.1f && Mathf.Abs(visible.Y - 600f) < 0.1f),
            "window=" + DisplayServer.WindowGetSize() + " visible=" + visible + " wide=" + wide);
        Check("slow: r138 three-state constants 0.3 (30 TPS) / 2.0 (200 TPS) / normal 1.0 (100 TPS)",
            Near(LevelScene.SlowModeTimeScale, 0.3f, 1e-6f) && Near(LevelScene.FastModeTimeScale, 2.0f, 1e-6f) &&
            Near((float)Engine.TimeScale, 1f, 1e-6f),
            "slowConst=" + LevelScene.SlowModeTimeScale + " fastConst=" + LevelScene.FastModeTimeScale + " engine=" + Engine.TimeScale);
        var level = await SpawnSlowBattleAsync();
        if (level == null) return;
        var runtime = (LevelRuntime)Raw(level, "_runtime")!;
        await Frames(5);
        Check("slow: battle starts at Normal 100 TPS with Engine.TimeScale 1.0 and no speed stage",
            level.BattleSpeedStage == SpeedStage.Normal && !level.SlowModeActive && !level.FastModeActive &&
            !level.SlowTimeScaleApplied && !level.SpeedTimeScaleApplied && Near((float)Engine.TimeScale, 1f, 1e-6f));

        await WaitSeconds(0.25);
        var normalSw = Stopwatch.StartNew();
        var normalTick0 = runtime.Tick;
        var normalFrames = 0;
        while (normalSw.ElapsedMilliseconds < 1100) { await NextFrame(); normalFrames++; }
        normalSw.Stop();
        var normalTps = (runtime.Tick - normalTick0) / normalSw.Elapsed.TotalSeconds;
        var normalFps = normalFrames / normalSw.Elapsed.TotalSeconds;
        GD.Print("R113 SLOW" + _tag + " normal ticks=" + (runtime.Tick - normalTick0) + " ms=" + normalSw.ElapsedMilliseconds +
                 " tps=" + normalTps.ToString("0.0") + " fps=" + normalFps.ToString("0.0") + " timeScale=" + Engine.TimeScale);
        Check("slow: normal cadence is ~100 TPS with live rendering", normalTps >= 80 && normalTps <= 115 && normalFps >= 20,
            "tps=" + normalTps.ToString("0.0") + " fps=" + normalFps.ToString("0.0"));

        await PushKeyAsync(Key.Tab);
        await Frames(2);
        Check("slow: 1st Tab = Slow stage with Engine.TimeScale == 0.3",
            level.SlowModeActive && level.BattleSpeedStage == SpeedStage.Slow && level.SlowTimeScaleApplied &&
            Near((float)Engine.TimeScale, 0.3f, 1e-5f),
            "active=" + level.SlowModeActive + " applied=" + level.SlowTimeScaleApplied + " engine=" + Engine.TimeScale);
        await WaitSeconds(0.35);
        var slowSw = Stopwatch.StartNew();
        var slowTick0 = runtime.Tick;
        var slowFrames = 0;
        while (slowSw.ElapsedMilliseconds < 1200) { await NextFrame(); slowFrames++; }
        slowSw.Stop();
        var slowTps = (runtime.Tick - slowTick0) / slowSw.Elapsed.TotalSeconds;
        var slowFps = slowFrames / slowSw.Elapsed.TotalSeconds;
        var ratio = slowTps / Math.Max(0.001, normalTps);
        GD.Print("R113 SLOW" + _tag + " slow ticks=" + (runtime.Tick - slowTick0) + " ms=" + slowSw.ElapsedMilliseconds +
                 " tps=" + slowTps.ToString("0.0") + " fps=" + slowFps.ToString("0.0") + " ratio=" + ratio.ToString("0.000") +
                 " timeScale=" + Engine.TimeScale);
        Check("slow: slow-mode simulation TPS is ~30 (about 0.3x normal, not 10)",
            slowTps >= 22 && slowTps <= 38 && ratio >= 0.22 && ratio <= 0.38,
            "tps=" + slowTps.ToString("0.0") + " ratio=" + ratio.ToString("0.000"));
        Check("slow: render loop keeps running during slow mode (FPS not scaled by 0.3)",
            slowFps >= 20 && slowFps >= normalFps * 0.6, "slowFps=" + slowFps.ToString("0.0") + " normalFps=" + normalFps.ToString("0.0"));
        await Shot("slow_tps30_" + _tag);

        await PushKeyAsync(Key.Tab);
        await Frames(2);
        Check("fast: 2nd Tab = Fast stage with Engine.TimeScale == 2.0 (SlowModeActive false)",
            level.FastModeActive && level.BattleSpeedStage == SpeedStage.Fast && level.FastTimeScaleApplied &&
            !level.SlowModeActive && Near((float)Engine.TimeScale, 2.0f, 1e-5f),
            "fast=" + level.FastModeActive + " applied=" + level.FastTimeScaleApplied + " engine=" + Engine.TimeScale);
        await WaitSeconds(0.35);
        var fastSw = Stopwatch.StartNew();
        var fastTick0 = runtime.Tick;
        var fastFrames = 0;
        while (fastSw.ElapsedMilliseconds < 1200) { await NextFrame(); fastFrames++; }
        fastSw.Stop();
        var fastTps = (runtime.Tick - fastTick0) / fastSw.Elapsed.TotalSeconds;
        var fastFps = fastFrames / fastSw.Elapsed.TotalSeconds;
        var fastRatio = fastTps / Math.Max(0.001, normalTps);
        GD.Print("R113 SLOW" + _tag + " fast ticks=" + (runtime.Tick - fastTick0) + " ms=" + fastSw.ElapsedMilliseconds +
                 " tps=" + fastTps.ToString("0.0") + " fps=" + fastFps.ToString("0.0") + " ratio=" + fastRatio.ToString("0.000") +
                 " timeScale=" + Engine.TimeScale);
        Check("fast: simulation TPS is ~200 (about 2.0x normal, not 4x)",
            fastTps >= 155 && fastTps <= 245 && fastRatio >= 1.6 && fastRatio <= 2.4,
            "tps=" + fastTps.ToString("0.0") + " ratio=" + fastRatio.ToString("0.000"));
        Check("fast: render loop keeps running at normal FPS (not doubled or dropped)",
            fastFps >= 20 && fastFps >= normalFps * 0.6, "fastFps=" + fastFps.ToString("0.0") + " normalFps=" + normalFps.ToString("0.0"));
        await Shot("fast_tps200_" + _tag);

        await PushKeyAsync(Key.Tab);
        await Frames(2);
        Check("slow: 3rd Tab restores Normal 100 TPS at Engine.TimeScale 1.0 and clears slow/fast flags",
            level.BattleSpeedStage == SpeedStage.Normal && !level.SlowModeActive && !level.FastModeActive &&
            !level.SlowTimeScaleApplied && !level.SpeedTimeScaleApplied && Near((float)Engine.TimeScale, 1f, 1e-6f));
        await WaitSeconds(0.3);
        var restoredSw = Stopwatch.StartNew();
        var restoredTick0 = runtime.Tick;
        while (restoredSw.ElapsedMilliseconds < 600) { await NextFrame(); }
        restoredSw.Stop();
        var restoredTps = (runtime.Tick - restoredTick0) / restoredSw.Elapsed.TotalSeconds;
        GD.Print("R113 SLOW" + _tag + " restored tps=" + restoredTps.ToString("0.0") + " timeScale=" + Engine.TimeScale);
        Check("slow: cadence returns to ~100 TPS after the third Tab (no 2x residue)", restoredTps >= 80 && restoredTps <= 115,
            "tps=" + restoredTps.ToString("0.0"));

        // Pause suspends the Slow scale (menus stay at normal speed) and resume restores 0.3.
        await PushKeyAsync(Key.Tab);
        await Frames(2);
        Check("slow: re-enabled at 0.3 before pausing", level.SlowModeActive && Near((float)Engine.TimeScale, 0.3f, 1e-5f));
        Call(level, "SetPaused", true, false);
        await Frames(3);
        Check("slow: pause suspends Engine.TimeScale to 1.0 while SlowModeActive stays true",
            (bool)(Raw(level, "_paused") ?? false) && Near((float)Engine.TimeScale, 1f, 1e-6f) &&
            level.SlowModeActive && level.SpeedCycleSuspended && !level.SlowTimeScaleApplied,
            "paused=" + Raw(level, "_paused") + " ts=" + Engine.TimeScale + " slow=" + level.SlowModeActive);
        var pausedTick = runtime.Tick;
        await WaitSeconds(0.45);
        Check("slow: paused battle is frozen (no sim ticks, TPS 0 reason)", runtime.Tick == pausedTick,
            "tick " + pausedTick + " -> " + runtime.Tick);
        await PushKeyAsync(Key.Tab);
        Check("slow: Tab is ignored while paused (slow state stays on, timeScale 1.0)",
            level.SlowModeActive && level.SpeedCycleSuspended && Near((float)Engine.TimeScale, 1f, 1e-6f));
        Call(level, "SetPaused", false, false);
        await Frames(3);
        Check("slow: resume restores Engine.TimeScale 0.3 and SlowTimeScaleApplied true",
            !(bool)(Raw(level, "_paused") ?? false) && level.SlowTimeScaleApplied && !level.SpeedCycleSuspended &&
            Near((float)Engine.TimeScale, 0.3f, 1e-5f),
            "ts=" + Engine.TimeScale + " applied=" + level.SlowTimeScaleApplied);

        // Pause suspends the Fast scale too: stage stays selected while paused, 2.0 returns on resume.
        await PushKeyAsync(Key.Tab);
        await Frames(2);
        Check("fast: Tab after resume enters Fast stage at 2.0", level.FastModeActive && Near((float)Engine.TimeScale, 2.0f, 1e-5f));
        Call(level, "SetPaused", true, false);
        await Frames(3);
        Check("fast: pause suspends Engine.TimeScale to 1.0 while FastModeActive stays true",
            (bool)(Raw(level, "_paused") ?? false) && Near((float)Engine.TimeScale, 1f, 1e-6f) &&
            level.FastModeActive && level.SpeedCycleSuspended && !level.FastTimeScaleApplied && !level.SpeedTimeScaleApplied,
            "paused=" + Raw(level, "_paused") + " ts=" + Engine.TimeScale + " fast=" + level.FastModeActive);
        var pausedFastTick = runtime.Tick;
        await WaitSeconds(0.3);
        Check("fast: paused battle is frozen (no sim ticks)", runtime.Tick == pausedFastTick, "tick " + pausedFastTick + " -> " + runtime.Tick);
        Call(level, "SetPaused", false, false);
        await Frames(3);
        Check("fast: resume restores Engine.TimeScale 2.0 and FastTimeScaleApplied true",
            !(bool)(Raw(level, "_paused") ?? false) && level.FastTimeScaleApplied && !level.SpeedCycleSuspended &&
            Near((float)Engine.TimeScale, 2.0f, 1e-5f), "ts=" + Engine.TimeScale + " applied=" + level.FastTimeScaleApplied);
        await PushKeyAsync(Key.Tab);
        await Frames(2);
        Check("slow: Tab after resume returns Fast -> Normal 1.0",
            level.BattleSpeedStage == SpeedStage.Normal && !level.FastModeActive && !level.SlowModeActive &&
            Near((float)Engine.TimeScale, 1f, 1e-6f));

        // Leaving the level while Fast is armed resets the engine scale.
        await PushKeyAsync(Key.Tab);
        await PushKeyAsync(Key.Tab);
        await Frames(2);
        Check("slow: Fast 2.0 armed immediately before leaving the level", level.FastModeActive && Near((float)Engine.TimeScale, 2.0f, 1e-5f));
        level.QueueFree();
        await Frames(4);
        Check("slow: leaving the level resets Engine.TimeScale to 1.0", Near((float)Engine.TimeScale, 1f, 1e-6f),
            "ts=" + Engine.TimeScale);
    }

    // =========================================================================================
    // 2) Wave right-entrance fade: 30 fixed 100 Hz simulation ticks, 16:9 only, whole zombie.
    // =========================================================================================
    private sealed class Rig
    {
        public required LevelRuntime Runtime;
        public required ActorSceneBridge Bridge;
        public required LevelAudioBridge Audio;
        public required Node2D Layer;
    }

    private static LevelDefinition SyntheticWaveDefinition(string id, IReadOnlyList<string> zombies, int interval)
    {
        return new LevelDefinition
        {
            SchemaVersion = LevelDefinition.CurrentSchemaVersion,
            Index = 1, Id = id, Area = 1, Sub = 1, Type = "adventure",
            Terrain = new LevelTerrainDefinition { Kind = "day", Rows = 1, PlayableRows = new List<int> { 0 } },
            StartingSun = 25,
            SeedBank = new LevelSeedBankDefinition { Mode = "locked", Capacity = 1, Seeds = new List<string> { "PEASHOOTER" } },
            AllowedZombies = zombies.Distinct(StringComparer.Ordinal).ToList(),
            Waves = new LevelWavesDefinition
            {
                Mode = "points", Count = 1, FirstCountdown = 1, SpawnStaggerTicks = interval,
                HugeWave = new LevelHugeWaveDefinition { WarningTicks = 750, TriggerAtCountdown = 5, WarningTextKey = "" },
                HealthAdvance = new LevelHealthAdvanceDefinition
                {
                    MinFraction = 0.5, MaxFraction = 0.65, FloorCountdown = 200, MinElapsedTicks = 100000,
                },
                Points = new LevelPointRulesDefinition
                {
                    BasePoints = 0, PointsEveryWaves = 1, PointsStep = 0, MaxZombiesPerWave = 50,
                    FlagWaveEvery = 0, FlagWaves = new List<int>(), FlagPlainZombieCap = 0,
                    FinalWaveAddAllAllowed = false,
                    Introduction = new LevelIntroductionDefinition { AddAtHalf = false, AddAtFinal = false },
                    Countdown = new LevelCountdownDefinition { Normal = 100000, RandomRange = 0, AfterFlag = 100000 },
                    Budgets = new List<LevelWaveBudgetDefinition>
                    {
                        new() { Index = 0, IsFlag = false, ForcedZombies = zombies.ToList(), SpendBudget = 0 },
                    },
                },
            },
        };
    }

    private Rig CreateRig(GameData data, LevelAssets assets, LevelDefinition definition, LevelPlan plan,
        uint seed, string name, SeedChooserProfile? profile)
    {
        var layer = new Node2D { Name = "R113Rig_" + name };
        AddChild(layer);
        var bridge = new ActorSceneBridge(assets);
        var audio = new LevelAudioBridge(this);
        var runtime = new LevelRuntime(data, definition, plan, assets, audio, bridge, layer,
            seed: seed, playerName: "R113", deferStartupAudio: true,
            chooserProfile: profile, chooserPolicy: SeedChooserPolicyKind.UnlockCount);
        return new Rig { Runtime = runtime, Bridge = bridge, Audio = audio, Layer = layer };
    }

    private static void DisposeRig(Rig rig)
    {
        try { rig.Audio.ReleaseFoleyBank(); } catch { /* audio bank release is best-effort in probe */ }
        if (GodotObject.IsInstanceValid(rig.Layer)) rig.Layer.QueueFree();
    }

    private static bool ToBattle(Rig rig)
    {
        var runtime = rig.Runtime;
        var guard = 0;
        while (runtime.Phase != LevelPhase.Battle && guard++ < 300000)
        {
            if (runtime.Phase == LevelPhase.Chooser)
            {
                var need = Math.Max(1, runtime.ChooserRequiredCount);
                runtime.ConfirmChooser(runtime.ChooserPoolSeedIds.Take(need).ToArray());
                continue;
            }
            runtime.Step();
        }
        return runtime.Phase == LevelPhase.Battle;
    }

    private static List<object> DictionaryValues(object? dict)
    {
        var result = new List<object>();
        if (dict is not IEnumerable entries) return result;
        foreach (var entry in entries)
        {
            var value = entry?.GetType().GetProperty("Value")?.GetValue(entry);
            if (value != null) result.Add(value);
        }
        return result;
    }

    private static List<Actor> LiveActors(ActorSceneBridge bridge)
    {
        var result = new List<Actor>();
        foreach (var value in DictionaryValues(Raw(bridge, "_actors")))
            if (value is Actor actor) result.Add(actor);
        return result.OrderBy(a => a.Handle).ToList();
    }

    private static List<Actor> StagedActors(ActorSceneBridge bridge)
    {
        var result = new List<Actor>();
        foreach (var value in DictionaryValues(Raw(bridge, "_stagedActors")))
        {
            var actor = value.GetType().GetField("Actor", F)?.GetValue(value) as Actor;
            if (actor != null) result.Add(actor);
        }
        return result;
    }

    private static float GroundShadowAlpha(ActorSceneBridge bridge, Actor actor)
    {
        if (Raw(bridge, "_groundShadows") is not GroundShadowLayer shadow || shadow.Source is null)
            return -1f;
        var state = actor.State;
        var x = state.Definition.GroundShadowWorldX(state.X, state.MindControlled);
        var y = state.Definition.GroundShadowWorldY(state.Y);
        foreach (var item in shadow.Source())
        {
            if (item.Kind != GroundShadowKind.Zombie || item.Row != state.Row) continue;
            if (MathF.Abs(item.X - x) < 0.05f && MathF.Abs(item.Y - y) < 0.05f) return item.Alpha;
        }
        return -1f;
    }

    private static float OwnOrOne(CanvasItem? item) => item?.Modulate.A ?? 1f;

    private static string CsvRow(string site, int offset, Actor actor, ActorSceneBridge bridge)
    {
        var s = actor.State;
        var sprite = actor.Sprite;
        var spriteA = sprite?.Modulate.A ?? -1f;
        var bodyEffective = spriteA * OwnOrOne(sprite?.Body);
        var headEffective = sprite?.Head != null ? spriteA * OwnOrOne(sprite.Head) : -1f;
        var companionEffective = sprite?.Companion != null ? spriteA * OwnOrOne(sprite.Companion) : -1f;
        var spotA = -1f;
        if (actor is ZombieActor zombie && zombie.DancerSpotlightFront is { Visible: true } spot)
            spotA = spot.Modulate.A;
        return string.Join(",", new[]
        {
            site, offset.ToString(), actor.Handle.ToString(), s.ActorId.Value, s.Row.ToString(),
            s.X.ToString("0.###"), s.Y.ToString("0.###"),
            actor.WaveSpawnFadeElapsedTicks.ToString(), actor.WaveSpawnFadeAlpha.ToString("0.######"),
            spriteA.ToString("0.######"), bodyEffective.ToString("0.######"),
            headEffective.ToString("0.######"), companionEffective.ToString("0.######"),
            GroundShadowAlpha(bridge, actor).ToString("0.######"),
            actor.WaveSpawnFadeActive ? "1" : "0", sprite?.Visible == true ? "1" : "0",
            s.HelmetHealth.ToString(), spotA.ToString("0.######"),
        });
    }

    private const string CsvHeader = "site,offset,handle,actorId,row,x,y,elapsed,alpha,spriteAlpha,bodyEffectiveAlpha,headEffectiveAlpha,companionEffectiveAlpha,groundShadowAlpha,active,visible,helmetHealth,spotlightAlpha";

    private async Task RunFadeAsync()
    {
        var visible = GetViewport().GetVisibleRect().Size;
        var offset = WidescreenLayout.ContentOffset(visible).X;
        var wide = offset > 0.01f;
        Check("fade: real window is in the expected 16:9/4:3 mode",
            (wide && WidescreenLayout.IsWidescreenWindowSize(DisplayServer.WindowGetSize()) &&
             Mathf.Abs(visible.X - 1066f) < 0.1f && Mathf.Abs(visible.Y - 600f) < 0.1f) ||
            (!wide && Mathf.Abs(visible.X - 800f) < 0.1f && Mathf.Abs(visible.Y - 600f) < 0.1f),
            "window=" + DisplayServer.WindowGetSize() + " visible=" + visible + " offset=" + offset + " wide=" + wide);

        Engine.TimeScale = 0f;
        GetTree().Paused = false;
        _data ??= GameDataLoader.LoadEmbedded();
        var data = _data!;
        var assets = new LevelAssets();
        var csv = new StringBuilder();
        csv.AppendLine(CsvHeader);
        var csvPath = Path.GetFullPath(Path.Combine(_out, "..", "fade_alpha_" + _tag + ".csv"));

        var forced = new List<string> { "ZOMBIE", "CONEHEAD_ZOMBIE", "BUCKETHEAD_ZOMBIE", "FLAG_ZOMBIE", "DANCING_ZOMBIE", "NEWSPAPER_ZOMBIE" };
        var synthDef = SyntheticWaveDefinition("r113-fade-synth", forced, 20);
        var synthPlan = LevelInterpreter.Interpret(synthDef, data);
        var synthProfile = new SeedChooserProfile
        {
            Level = 1,
            Unlocks = data.Plants.Select(p => p.Id).Append("SHOVEL").Distinct().ToArray(),
        };
        var rig = CreateRig(data, assets, synthDef, synthPlan, 0x113A1u, "fade", synthProfile);
        rig.Bridge.WidescreenStageActive = wide;
        // Mirror the real LevelScene content root: its children live at content-local (0,0)
        // while the root itself is at (O,0). At 4:43 O=0.
        rig.Layer.Position = new Vector2(offset, 0f);
        Check("fade synth: rig reaches Battle", ToBattle(rig));
        var rt = rig.Runtime;
        var bridge = rig.Bridge;
        Check("fade synth: stagger interval is 20 ticks and plan has all 6 zombies",
            rt.WaveSpawnStaggerTicks == 20 && rt.WaveZombiePlan.Count == 1 && rt.WaveZombiePlan[0].Count == 6,
            "stagger=" + rt.WaveSpawnStaggerTicks + " counts=" + string.Join(",", rt.WaveZombiePlan.Select(w => w.Count)));
        var guard = 0;
        while (rt.WaveIndex < 1 && guard++ < 5000) rt.Step();
        var triggerTick = rt.BattleTick;
        Check("fade synth: wave generator triggers exactly once at a real BattleTick",
            rt.WaveIndex == 1 && rt.Phase == LevelPhase.Battle, "tick=" + triggerTick + " waveIndex=" + rt.WaveIndex);
        var stagedAtTrigger = StagedActors(bridge);
        var liveAtTrigger = LiveActors(bridge);
        var first = liveAtTrigger.SingleOrDefault();
        Check("fade synth: trigger tick creates 1 live zombie + 5 staged followers",
            first != null && liveAtTrigger.Count == 1 && stagedAtTrigger.Count == 5 && bridge.StagedActorCount == 5,
            "live=" + liveAtTrigger.Count + " staged=" + stagedAtTrigger.Count);
        if (first == null)
        {
            DisposeRig(rig);
            await Frames(2);
            return;
        }
        Check("fade synth: SpawnWave request is marked WaveEntranceFade (and keeps RollInitializeSpawnX)",
            bridge.SpawnRequests.Count == 1 && bridge.SpawnRequests[0].WaveEntranceFade &&
            bridge.SpawnRequests[0].RollInitializeSpawnX && !bridge.SpawnRequests[0].IsPreview,
            "flag=" + bridge.SpawnRequests[0].WaveEntranceFade);
        var firstRowAtSpawn = first.State.Row;
        var firstXAtSpawn = first.State.X;

        if (wide)
        {
            Check("fade wide: immediate wave zombie starts at elapsed 0 / alpha 0 (body+sprite+shadow)",
                first.WaveSpawnFadeActive && first.WaveSpawnFadeElapsedTicks == 0 &&
                Near(first.WaveSpawnFadeAlpha, 0f) && Near(first.Sprite!.Modulate.A, 0f) &&
                Near(GroundShadowAlpha(bridge, first), 0f),
                "alpha=" + first.WaveSpawnFadeAlpha + " spriteA=" + first.Sprite?.Modulate.A + " shadowA=" + GroundShadowAlpha(bridge, first));
            Check("fade wide: the hidden staged follower has NOT started any fade before release",
                stagedAtTrigger.All(a => !a.WaveSpawnFadeActive && Near(a.WaveSpawnFadeAlpha, 1f)) &&
                !stagedAtTrigger[0].Visible,
                "stagedFade=" + string.Join("|", stagedAtTrigger.Select(a => a.WaveSpawnFadeAlpha + "/" + a.Visible)));
        }
        else
        {
            Check("fade 4:3: wave zombie is immediately fully opaque and never enters fade state",
                !first.WaveSpawnFadeActive && Near(first.WaveSpawnFadeAlpha, 1f) &&
                Near(first.Sprite!.Modulate.A, 1f) && Near(GroundShadowAlpha(bridge, first), 1f),
                "alpha=" + first.WaveSpawnFadeAlpha + " spriteA=" + first.Sprite?.Modulate.A + " shadowA=" + GroundShadowAlpha(bridge, first));
            Check("fade 4:3: request eligibility flag is true, but the bridge wide gate is off",
                bridge.SpawnRequests[0].WaveEntranceFade && !bridge.WidescreenStageActive);
        }

        var releaseTick = new Dictionary<long, int> { [first.Handle] = triggerTick };
        var rows = new List<string>();
        void Record(int offsetFromTrigger)
        {
            foreach (var a in LiveActors(bridge))
            {
                var row = CsvRow(wide ? "synth169" : "synth43", offsetFromTrigger, a, bridge);
                csv.AppendLine(row);
            }
        }
        Record(0);
        await Shot(_tag + "_fade_t00_alpha000");

        var mismatches = new List<string>();
        var badAlpha = 0;
        var shotOffsets = wide
            ? new HashSet<int> { 5, 10, 15, 20, 21, 25, 30, 35, 45, 50, 60, 75, 85, 105, 112, 131 }
            : new HashSet<int> { 1, 20, 21 };
        var maxOffset = wide ? 132 : 25;
        var releasedAt = new Dictionary<string, int>();
        foreach (var kv in releaseTick)
        {
            var a0 = LiveActors(bridge).FirstOrDefault(a => a.Handle == kv.Key);
            if (a0 != null) releasedAt[a0.State.ActorId.Value] = kv.Value - triggerTick;
        }
        for (var off = 1; off <= maxOffset; off++)
        {
            if (wide && off == 20)
            {
                var hidden = StagedActors(bridge).FirstOrDefault(a => a.State.ActorId.Value == "Z_02");
                Check("fade wide: cone follower is still hidden/staged at T+19 with fade inactive and alpha 1",
                    hidden != null && !hidden.Visible && !hidden.WaveSpawnFadeActive && Near(hidden.WaveSpawnFadeAlpha, 1f) &&
                    bridge.StagedActorCount == 5,
                    "stagedCount=" + bridge.StagedActorCount + " hiddenA=" + hidden?.WaveSpawnFadeAlpha);
            }
            rt.Step();
            var tick = rt.BattleTick;
            var now = LiveActors(bridge);
            foreach (var a in now)
            {
                if (releaseTick.ContainsKey(a.Handle)) continue;
                releaseTick[a.Handle] = tick;
                releasedAt[a.State.ActorId.Value] = tick - triggerTick;
            }
            Record(off);
            if (wide)
            {
                foreach (var a in now)
                {
                    var age = tick - releaseTick[a.Handle];
                    if (age < 0) age = 0;
                    var expectedAlpha = WaveSpawnFadeRules.AlphaAt(age);
                    var expectedElapsed = Math.Min(WaveSpawnFadeRules.DurationTicks, age);
                    var shadowAlpha = GroundShadowAlpha(bridge, a);
                    var spriteA = a.Sprite?.Modulate.A ?? -1f;
                    var ok = a.WaveSpawnFadeElapsedTicks == expectedElapsed &&
                             Near(a.WaveSpawnFadeAlpha, expectedAlpha, 0.00001f) &&
                             Near(spriteA, expectedAlpha, 0.00001f) &&
                             Near(shadowAlpha, expectedAlpha, 0.00001f) &&
                             a.WaveSpawnFadeActive == (age < WaveSpawnFadeRules.DurationTicks);
                    if (!ok && mismatches.Count < 12)
                        mismatches.Add("off=" + off + " id=" + a.State.ActorId.Value + " age=" + age +
                                       " elapsed=" + a.WaveSpawnFadeElapsedTicks + " alpha=" + a.WaveSpawnFadeAlpha +
                                       " spriteA=" + spriteA + " shadowA=" + shadowAlpha + " active=" + a.WaveSpawnFadeActive);
                    var bodyEffective = spriteA * OwnOrOne(a.Sprite?.Body);
                    if (!Near(bodyEffective, expectedAlpha, 0.00001f) || (a.Sprite?.Body == null)) badAlpha++;
                    if (a.Sprite?.Companion != null && !Near(spriteA * OwnOrOne(a.Sprite.Companion), expectedAlpha, 0.00001f)) badAlpha++;
                    if (a is ZombieActor zb && zb.DancerSpotlightFront is { Visible: true } spot &&
                        !Near(spot.Modulate.A, expectedAlpha, 0.00001f)) badAlpha++;
                }
            }
            else
            {
                foreach (var a in now)
                {
                    if (a.WaveSpawnFadeActive || !Near(a.WaveSpawnFadeAlpha, 1f) ||
                        !Near(a.Sprite?.Modulate.A ?? -1f, 1f) || !Near(GroundShadowAlpha(bridge, a), 1f))
                        mismatches.Add("43 off=" + off + " id=" + a.State.ActorId.Value + " alpha=" + a.WaveSpawnFadeAlpha);
                }
            }
            if (shotOffsets.Contains(off))
                await Shot(_tag + "_fade_t" + off.ToString("000"));
        }

        if (wide)
        {
            Check("fade wide: every live zombie-tick matches elapsed=min(30,ticks since spawn/release), alpha=elapsed/30, sprite=shadow=alpha",
                mismatches.Count == 0 && badAlpha == 0,
                mismatches.Count == 0 && badAlpha == 0 ? "132 ticks x all live zombies: 0 mismatches" : string.Join(" ; ", mismatches.Take(5)) + " badAlpha=" + badAlpha);
            var byId = LiveActors(bridge).ToDictionary(a => a.State.ActorId.Value, a => a);
            Check("fade wide: all 6 forced zombies released (staggered at +0,+20,+40,+60,+80,+100)",
                byId.Count == 6 && releasedAt.Count == 6 &&
                new[] { "Z_01", "Z_02", "Z_03", "Z_04", "Z_09", "Z_06" }.All(byId.ContainsKey) &&
                releasedAt.Values.OrderBy(v => v).SequenceEqual(new[] { 0, 20, 40, 60, 80, 100 }),
                "released=" + string.Join(",", releasedAt.OrderBy(k => k.Value).Select(k => k.Key + "@" + k.Value)));
            if (byId.TryGetValue("Z_01", out var basic))
            {
                Check("fade wide Z_01: T+1=1/30, T+15=0.5, T+29=29/30 active, T+30=1 inactive, T+31 stays 1",
                    Near(WaveSpawnFadeRules.AlphaAt(1), 1f / 30f) && Near(WaveSpawnFadeRules.AlphaAt(15), 0.5f) &&
                    Near(WaveSpawnFadeRules.AlphaAt(29), 29f / 30f) && Near(WaveSpawnFadeRules.AlphaAt(30), 1f) &&
                    !basic.WaveSpawnFadeActive && Near(basic.WaveSpawnFadeAlpha, 1f) && Near(basic.Sprite!.Modulate.A, 1f),
                    "end alpha=" + basic.WaveSpawnFadeAlpha + " active=" + basic.WaveSpawnFadeActive);
            }
            if (byId.TryGetValue("Z_02", out var cone))
            {
                var coneBody = cone.Sprite?.Body;
                var coneHasHelmetTrack = coneBody != null && coneBody.HasTrack("anim_cone");
                Check("fade wide Z_02 cone: armor-bearing body fades as a whole (helmet health>0, anim_cone track present, body inherited alpha==sprite alpha)",
                    cone.State.HelmetHealth > 0 && coneBody != null && coneHasHelmetTrack &&
                    Near(cone.WaveSpawnFadeAlpha, 1f) && Near(cone.Sprite!.Modulate.A, 1f) && Near(OwnOrOne(coneBody), 1f),
                    "helmet=" + cone.State.HelmetHealth + " track=" + coneHasHelmetTrack + " alpha=" + cone.Sprite!.Modulate.A);
            }
            if (byId.TryGetValue("Z_04", out var flag))
            {
                var comp = flag.Sprite?.Companion;
                Check("fade wide Z_04 flag: companion flag is a Sprite child and inherits the same fade alpha",
                    comp != null && comp.Visible && Near(flag.Sprite!.Modulate.A * OwnOrOne(comp), 1f) && Near(flag.WaveSpawnFadeAlpha, 1f),
                    "companion=" + (comp != null) + " visible=" + comp?.Visible + " effA=" + (flag.Sprite!.Modulate.A * OwnOrOne(comp)));
            }
            if (byId.TryGetValue("Z_09", out var dancer))
            {
                var za = dancer as ZombieActor;
                var spot = za?.DancerSpotlightFront;
                Check("fade wide Z_09 dancer: sibling spotlight (if drawn) is composed with the same fade alpha (1 when complete)",
                    za != null && (spot == null || !spot.Visible || Near(spot.Modulate.A, dancer.WaveSpawnFadeAlpha)),
                    "spotVisible=" + spot?.Visible + " spotA=" + spot?.Modulate.A + " fadeA=" + dancer.WaveSpawnFadeAlpha);
            }
            Check("fade wide: every zombie is fully opaque at T+131 (all 6 fades, including the last follower at +100, completed)",
                LiveActors(bridge).All(a => !a.WaveSpawnFadeActive && Near(a.WaveSpawnFadeAlpha, 1f) &&
                                            Near(a.Sprite!.Modulate.A, 1f) && Near(GroundShadowAlpha(bridge, a), 1f)),
                "alphas=" + string.Join(",", LiveActors(bridge).Select(a => a.WaveSpawnFadeAlpha.ToString("0.##"))));
        }
        else
        {
            Check("fade 4:3: all sampled actor-ticks remain alpha 1 / inactive (original immediate appearance)",
                mismatches.Count == 0 && GroundShadowAlpha(bridge, first) == 1f,
                mismatches.Count == 0 ? "25 ticks x live zombies: no fade" : string.Join(" ; ", mismatches.Take(5)));
            Check("fade 4:3: staged followers also appear immediately at alpha 1 after release",
                kBoard43AllOpaque(bridge), "count=" + LiveActors(bridge).Count);
        }

        GD.Print("R113 FADE" + _tag + " triggerTick=" + triggerTick + " firstId=" + first.State.ActorId.Value +
                 " firstX=" + firstXAtSpawn.ToString("0.###") + " row=" + firstRowAtSpawn + " wide=" + wide +
                 " released=" + string.Join(",", releasedAt.OrderBy(k => k.Value).Select(k => k.Key + "@" + k.Value)));

        // ---- Non-wave paths must never fade, even in the 16:9 window. The request shapes are the
        // exact SpawnWave-adjacent paths: RollInitializeSpawnX=true with the new flag absent.
        var plain = bridge.Spawn(new ActorSpawnRequest("Z_01", 0f, 150f, 0, true, false, string.Empty,
            Array.Empty<string>(), RollInitializeSpawnX: true));
        var plainActor = LiveActors(bridge).FirstOrDefault(a => a.Handle == plain.Id);
        Check("fade gate: tutorial/whack/grave-style roll request (WaveEntranceFade=false) at wide=" + wide + " has no fade",
            plainActor != null && !plainActor.WaveSpawnFadeActive && Near(plainActor.WaveSpawnFadeAlpha, 1f) &&
            Near(plainActor.Sprite!.Modulate.A, 1f) && Near(GroundShadowAlpha(bridge, plainActor), 1f),
            "handle=" + plain.Id + " alpha=" + plainActor?.WaveSpawnFadeAlpha);
        var preview = bridge.Spawn(new ActorSpawnRequest("Z_01", 300f, 300f, -2, false, true, "anim_idle",
            Array.Empty<string>(), RollInitializeSpawnX: true));
        var previewActor = LiveActors(bridge).FirstOrDefault(a => a.Handle == preview.Id);
        Check("fade gate: street/preview zombie request at wide=" + wide + " has no fade",
            previewActor != null && previewActor.State.IsPreview && !previewActor.WaveSpawnFadeActive &&
            Near(previewActor.Sprite!.Modulate.A, 1f),
            "handle=" + preview.Id + " preview=" + previewActor?.State.IsPreview + " alpha=" + previewActor?.WaveSpawnFadeAlpha);
        var forcedPreviewFlag = bridge.Spawn(new ActorSpawnRequest("Z_01", 300f, 340f, -2, false, true, "anim_idle",
            Array.Empty<string>(), RollInitializeSpawnX: true, WaveEntranceFade: true));
        var fp = LiveActors(bridge).FirstOrDefault(a => a.Handle == forcedPreviewFlag.Id);
        Check("fade gate: even a preview request carrying the flag is rejected as preview (defensive)",
            fp != null && fp.State.IsPreview && !fp.WaveSpawnFadeActive && Near(fp.Sprite!.Modulate.A, 1f),
            "preview=" + fp?.State.IsPreview + " alpha=" + fp?.WaveSpawnFadeAlpha);

        csv.AppendLine("# non-wave roll/preview end state (wide=" + wide + ", " + _tag + ")");
        csv.AppendLine(CsvHeader);
        foreach (var a in new[] { plainActor, previewActor, fp }.Where(a => a != null).Cast<Actor>())
            csv.AppendLine(CsvRow("nonwave" + (wide ? "169" : "43"), 200, a, bridge));

        DisposeRig(rig);
        await Frames(2);

        // ---- REAL shipped LevelScene 1-2 wave generator path. Engine.TimeScale=0 so no wall-clock
        // or render frame can advance the simulation; every tick below is an explicit Step().
        Engine.TimeScale = 0f;
        GetTree().Paused = false;
        var level = GD.Load<PackedScene>("res://src/Scenes/LevelScene.tscn")?.Instantiate<LevelScene>()
                    ?? throw new Exception("LevelScene.tscn missing");
        SetRaw(level, "_levelId", "1-2");
        SetRaw(level, "_seed", 12345u);
        SetRaw(level, "_startPhase", "battle");
        SetRaw(level, "_autoChooser", true);
        AddChild(level);
        await Frames(4);
        var rt2 = (LevelRuntime?)Raw(level, "_runtime");
        if (rt2 == null)
        {
            Check("fade real LevelScene 1-2 runtime exists", false);
            level.QueueFree();
            return;
        }
        var battleGuard = 0;
        while (rt2.Phase != LevelPhase.Battle && battleGuard++ < 10000)
        {
            if (rt2.Phase == LevelPhase.Chooser)
            {
                var need = Math.Max(1, rt2.ChooserRequiredCount);
                rt2.ConfirmChooser(rt2.ChooserPoolSeedIds.Take(need).ToArray());
                continue;
            }
            rt2.Step();
        }
        await Frames(2);
        Check("fade real: shipped 1-2 LevelScene reaches Battle", rt2.Phase == LevelPhase.Battle, "phase=" + rt2.Phase);
        var bridge2 = Raw(level, "_bridge") as ActorSceneBridge;
        Check("fade real: LevelScene synchronized its live wide gate from the real viewport",
            bridge2 != null && bridge2.WidescreenStageActive == wide,
            "bridgeWide=" + bridge2?.WidescreenStageActive + " expected=" + wide + " WsOffset=" + offset);
        if (bridge2 != null && rt2.Phase == LevelPhase.Battle)
        {
            var before = bridge2.SpawnRequests.Count(r => !r.IsPreview && r.ActorId.StartsWith("Z_", StringComparison.Ordinal));
            var stepGuard = 0;
            while (bridge2.SpawnRequests.Count(r => !r.IsPreview && r.ActorId.StartsWith("Z_", StringComparison.Ordinal)) == before && stepGuard++ < 6000)
                rt2.Step();
            var t2 = rt2.BattleTick;
            var requests = bridge2.SpawnRequests.Where(r => !r.IsPreview && r.ActorId.StartsWith("Z_", StringComparison.Ordinal)).ToList();
            var req = requests.Count > 0 ? requests[^1] : default;
            var liveZ = LiveActors(bridge2).Where(a => a.State.IsZombie && !a.State.IsPreview).OrderByDescending(a => a.Handle).FirstOrDefault();
            Check("fade real: first 1-2 wave zombie arrived via SpawnWave with WaveEntranceFade=true, RollInitializeSpawnX=true",
                requests.Count > before && req.WaveEntranceFade && req.RollInitializeSpawnX, "requests=" + requests.Count + " tick=" + t2);
            Check("fade real: the spawned actor is a live zombie whose tick-0 state matches the wide gate",
                liveZ != null && (wide ? liveZ.WaveSpawnFadeActive && Near(liveZ.WaveSpawnFadeElapsedTicks, 0) &&
                                          Near(liveZ.WaveSpawnFadeAlpha, 0f) && Near(liveZ.Sprite!.Modulate.A, 0f)
                                       : !liveZ.WaveSpawnFadeActive && Near(liveZ.WaveSpawnFadeAlpha, 1f) && Near(liveZ.Sprite!.Modulate.A, 1f)),
                "wide=" + wide + " alpha=" + liveZ?.WaveSpawnFadeAlpha + " x=" + liveZ?.State.X.ToString("0.###") + " row=" + liveZ?.State.Row);
            if (liveZ != null)
            {
                GD.Print("R113 REAL" + _tag + " spawn tick=" + t2 + " handle=" + liveZ.Handle + " id=" + liveZ.State.ActorId.Value +
                         " x=" + liveZ.State.X.ToString("0.###") + " y=" + liveZ.State.Y.ToString("0.###") + " row=" + liveZ.State.Row +
                         " wide=" + wide + " alpha0=" + liveZ.WaveSpawnFadeAlpha);
                csv.AppendLine(CsvHeader);
                csv.AppendLine(CsvRow("real" + (wide ? "169" : "43"), 0, liveZ, bridge2));
                await Shot(_tag + "_real_t00");
                var realMismatch = 0;
                var realMax = wide ? 31 : 5;
                for (var o = 1; o <= realMax; o++)
                {
                    rt2.Step();
                    if (!GodotObject.IsInstanceValid(liveZ)) break;
                    csv.AppendLine(CsvRow("real" + (wide ? "169" : "43"), o, liveZ, bridge2));
                    var expected = wide ? WaveSpawnFadeRules.AlphaAt(o) : 1f;
                    var sa = GroundShadowAlpha(bridge2, liveZ);
                    if (!Near(liveZ.WaveSpawnFadeAlpha, expected, 0.00001f) || !Near(liveZ.Sprite!.Modulate.A, expected, 0.00001f) ||
                        !Near(sa, expected, 0.00001f) || liveZ.WaveSpawnFadeActive != (wide && o < WaveSpawnFadeRules.DurationTicks))
                        realMismatch++;
                    if (wide && (o == 5 || o == 15 || o == 30)) await Shot(_tag + "_real_t" + o.ToString("00"));
                    if (!wide && o == 1) await Shot(_tag + "_real_t01");
                }
                Check("fade real: 1-2 actor follows the exact wide 30-tick schedule (or stays alpha 1 at 4:3) tick-by-tick",
                    realMismatch == 0, "mismatches=" + realMismatch + " alphaEnd=" + liveZ.WaveSpawnFadeAlpha +
                                        " activeEnd=" + liveZ.WaveSpawnFadeActive);
                Check("fade real: no fade state leaks into collision/simulation fields - actor is still alive in its original row",
                    liveZ.State.IsAlive && liveZ.State.Row == req.Row && liveZ.State.HelmetHealth == 0 && liveZ.State.IsZombie,
                    "alive=" + liveZ.State.IsAlive + " row=" + liveZ.State.Row + " x=" + liveZ.State.X.ToString("0.###"));
            }
        }
        await Frames(2);
        level.QueueFree();
        await Frames(4);
        Engine.TimeScale = 1.0;
        File.WriteAllText(csvPath, csv.ToString(), new UTF8Encoding(false));
        Log("alpha table written " + csvPath);
    }

    private static bool kBoard43AllOpaque(ActorSceneBridge bridge) =>
        LiveActors(bridge).All(a => !a.WaveSpawnFadeActive && Near(a.WaveSpawnFadeAlpha, 1f) &&
                                    Near(a.Sprite?.Modulate.A ?? -1f, 1f) && Near(GroundShadowAlpha(bridge, a), 1f));

    // =========================================================================================
    // 3) Dave in 16:9: portrait/bubble/advice text/pointer use the battle left-HUD -O anchor.
    // =========================================================================================
    private int _profileSeq;

    private string CreateDaveProfile(string name, int level, bool adventureFinished = false, int purchases = 0,
        int coins = 0, int declines = 0, bool shovel = true)
    {
        var data = _data ??= GameDataLoader.LoadEmbedded();
        var unlocks = data!.Plants.Select(p => p.Id).ToList();
        if (shovel) unlocks.Add("SHOVEL");
        var payload = new Dictionary<string, object?>
        {
            ["Name"] = "R113Dave", ["Language"] = _zh ? "zh-Hans" : "en", ["Level"] = level,
            ["Unlocks"] = unlocks.Distinct().ToList(), ["AdventureFinished"] = adventureFinished,
            ["Purchases"] = purchases, ["Coins"] = coins, ["CoinsEarnedTotal"] = coins,
            ["DidntPurchasePacketUpgrade"] = declines, ["UseSeq"] = 1,
        };
        var dir = Path.Combine(Path.GetDirectoryName(_out) ?? _out, "profiles");
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, name + "-" + (++_profileSeq) + ".json");
        File.WriteAllText(path, JsonSerializer.Serialize(payload));
        return path;
    }

    private async Task<LevelScene> BootDaveLevelAsync(string levelId, string profilePath)
    {
        OS.SetEnvironment("PVZ_PROFILE_PATH", profilePath);
        Engine.TimeScale = 0.0;
        GetTree().Paused = false;
        var level = GD.Load<PackedScene>("res://src/Scenes/LevelScene.tscn")?.Instantiate<LevelScene>()
                    ?? throw new Exception("LevelScene.tscn missing");
        SetRaw(level, "_levelId", levelId);
        AddChild(level);
        await Frames(4);
        return level;
    }

    private static void StepDaveTo(LevelRuntime rt, int timelineTick, int max = 200000)
    {
        var guard = 0;
        while (rt.TimelineTick < timelineTick && guard++ < max && rt.Phase == LevelPhase.Intro)
            rt.Step();
    }

    private static void StepDaveToBattle(LevelRuntime rt, int max = 400000)
    {
        var guard = 0;
        while (rt.Phase != LevelPhase.Battle && guard++ < max)
        {
            if (rt.Phase == LevelPhase.Chooser)
            {
                var need = Math.Max(1, rt.ChooserRequiredCount);
                rt.ConfirmChooser(rt.ChooserPoolSeedIds.Take(need).ToArray());
                continue;
            }
            rt.Step();
        }
    }

    private async Task RunDaveAsync()
    {
        var visible = GetViewport().GetVisibleRect().Size;
        var offset = WidescreenLayout.ContentOffset(visible).X;
        var wide = offset > 0.01f;
        Check("dave: real window is in the expected 16:9/4:3 mode",
            (wide && WidescreenLayout.IsWidescreenWindowSize(DisplayServer.WindowGetSize()) &&
             Mathf.Abs(visible.X - 1066f) < 0.1f && Mathf.Abs(visible.Y - 600f) < 0.1f) ||
            (!wide && Mathf.Abs(visible.X - 800f) < 0.1f && Mathf.Abs(visible.Y - 600f) < 0.1f),
            "window=" + DisplayServer.WindowGetSize() + " visible=" + visible + " O=" + offset + " wide=" + wide);
        Engine.TimeScale = 0.0;
        GetTree().Paused = false;
        _data ??= GameDataLoader.LoadEmbedded();

        // ---- A. 1-5 first adventure: Dave shuffle tutorial dialogues + advice CLICK_SHOVEL.
        var profile = CreateDaveProfile("r113-shovel-first", 5);
        var level = await BootDaveLevelAsync("1-5", profile);
        var rt = (LevelRuntime)Raw(level, "_runtime")!;
        Check("dave 1-5: first-run shovel variant active", rt.DaveAvailable && rt.DaveVariantId == "shovel-first" && rt.DaveShiftTicks == 2500,
            "variant=" + rt.DaveVariantId + " shift=" + rt.DaveShiftTicks);
        StepDaveTo(rt, 2750);
        await Frames(3);
        Check("dave 1-5: reaches the first real dialogue 2400 at timeline 2750",
            rt.DaveDialogueActive && rt.DaveMessageIndex == 2400 && rt.DaveVisible && rt.TimelineTick == 2750,
            "msg=" + rt.DaveMessageIndex + " phase=" + rt.DavePhase + " tick=" + rt.TimelineTick);
        var actorLayer = (Node2D?)Raw(level, "_daveActorLayer");
        var actorLayerPosition = actorLayer?.Position ?? new Vector2(float.NaN, float.NaN);
        var host = (ReanimPlayer?)Raw(level, "_daveHost");
        Check("dave: root is at centered content offset O and portrait actor layer is shifted back by -O (logical screen x 0)",
            actorLayer != null && host != null && Near(level.Position.X, offset, 0.05f) &&
            Near(actorLayer.Position.X, -offset, 0.05f) && Near(actorLayer.Position.Y, 0f, 0.05f) &&
            Near(level.Position.X + actorLayer.Position.X + host.Position.X, 0f, 0.05f) && host.Visible,
            "root=" + level.Position + " layer=" + actorLayer?.Position + " hostVisible=" + host?.Visible);
        var bubble0 = level.DaveBubbleLastDrawRect;
        Check("dave dialogue 2400: bubble draws at content x 285-O (logical screen x 285..565, same as 4:3)",
            bubble0.Size.X > 0 && Near(bubble0.Position.X, DaveRules.BubbleX - offset, 0.05f) &&
            Near(bubble0.Position.Y, DaveRules.BubbleY, 0.05f) &&
            Near(bubble0.Position.X + offset, DaveRules.BubbleX, 0.05f) &&
            Near(bubble0.End.X + offset, DaveRules.BubbleX + 280f, 0.05f),
            "contentRect=" + bubble0 + " logicalX=" + (bubble0.Position.X + offset) + ".." + (bubble0.End.X + offset));
        await Shot("dave_" + _tag + "_dialogue2400");

        // Advance real dialogue via the actual intro click handler; all different lines/styles share the anchor.
        Call(level, "HandleDaveIntroClick", new Vector2(10f, 10f), MouseButton.Left);
        await Frames(2);
        Check("dave dialogue: click advances 2400 -> 2401", rt.DaveMessageIndex == 2401 && rt.DaveDialogueActive, "msg=" + rt.DaveMessageIndex);
        for (var i = 0; i < 3; i++)
        {
            Call(level, "HandleDaveIntroClick", new Vector2(10f, 10f), MouseButton.Left);
            await Frames(2);
        }
        Check("dave dialogue: reaches 2404 (different line length / animation)", rt.DaveMessageIndex == 2404 && rt.DaveDialogueActive, "msg=" + rt.DaveMessageIndex);
        var bubble4 = level.DaveBubbleLastDrawRect;
        Check("dave dialogue 2404: same left-anchored bubble rect as 2400",
            Near(bubble4.Position.X, bubble0.Position.X, 0.05f) && Near(bubble4.Position.Y, bubble0.Position.Y, 0.05f) &&
            Near(bubble4.Size.X, bubble0.Size.X, 0.05f) && Near(bubble4.Size.Y, bubble0.Size.Y, 0.05f),
            "2404=" + bubble4);
        await Shot("dave_" + _tag + "_dialogue2404");
        Call(level, "HandleDaveIntroClick", new Vector2(10f, 10f), MouseButton.Left); await Frames(2);
        Call(level, "HandleDaveIntroClick", new Vector2(10f, 10f), MouseButton.Left); await Frames(2);
        Check("dave dialogue: reaches 2406 (scream style)", rt.DaveMessageIndex == 2406 && rt.DaveDialogueActive, "msg=" + rt.DaveMessageIndex);
        var bubble6 = level.DaveBubbleLastDrawRect;
        Check("dave dialogue 2406: same left-anchored bubble rect again (all dialogue variants consistent)",
            Near(bubble6.Position.X, bubble0.Position.X, 0.05f) && Near(bubble6.Position.Y, bubble0.Position.Y, 0.05f) &&
            Near(bubble6.Size.X, bubble0.Size.X, 0.05f) && Near(bubble6.Size.Y, bubble0.Size.Y, 0.05f),
            "2406=" + bubble6);

        Call(level, "HandleDaveIntroClick", new Vector2(10f, 10f), MouseButton.Left);
        await Frames(3);
        Check("dave advice: last dialogue click enters shovel tutorial state 15 with ADVICE_CLICK_SHOVEL",
            rt.DaveTutorialState == 15 && rt.DaveAdviceKey == "ADVICE_CLICK_SHOVEL" && rt.DaveShovelPickupState &&
            rt.DaveAdviceBandStyle == DaveAdviceBandStyle.HintStay,
            "state=" + rt.DaveTutorialState + " key=" + rt.DaveAdviceKey + " style=" + rt.DaveAdviceBandStyle);
        var adviceRect = level.DaveAdviceLastTextRect;
        var adviceCenterScreenX = adviceRect.GetCenter().X + offset;
        var visibleCentreX = visible.X * 0.5f;
        Check("dave advice CLICK_SHOVEL: text ink block is centred on the real visible screen (16:9 x533; 4:3 x400)",
            adviceRect.Size.X > 0 && MathF.Abs(adviceCenterScreenX - visibleCentreX) <= 8f &&
            MathF.Abs(adviceRect.GetCenter().X - (400f)) <= 8f,
            "contentRect=" + adviceRect + " centerContent=" + adviceRect.GetCenter().X.ToString("0.00") +
            " centerScreen=" + adviceCenterScreenX.ToString("0.00") + " expectedScreen=" + visibleCentreX);
        var shovelRect = (Rect2)(Call(level, "ShovelButtonRect") ?? default(Rect2));
        var arrow = level.DaveLastArrowCenter;
        var expectedArrowScreenX = shovelRect.Position.X + shovelRect.Size.X * 0.5f;
        Check("dave advice pointer: arrow centre is at the left-anchored shovel HUD button (same logical screen x as 4:3)",
            rt.DaveShovelPickupState && Near(arrow.X + offset, expectedArrowScreenX, 0.05f),
            "arrowContent=" + arrow + " arrowScreenX=" + (arrow.X + offset).ToString("0.00") +
            " expected=" + expectedArrowScreenX.ToString("0.00") + " shovelRectContent=" + shovelRect);
        await Shot("dave_" + _tag + "_advice_shovel");
        await Frames(2);
        level.QueueFree();
        await Frames(4);

        // ---- B. 1-3 first MoreSun advice (TUTORIAL_LATER style, 100px band + card pointer).
        LevelRuntime.DevResetMoreSunAdviceOnce();
        var profileMor = CreateDaveProfile("r113-moresun", 3);
        var level3 = await BootDaveLevelAsync("1-3", profileMor);
        var rt3 = (LevelRuntime)Raw(level3, "_runtime")!;
        StepDaveToBattle(rt3);
        Check("dave 1-3: real battle reached for MoreSun advice", rt3.Phase == LevelPhase.Battle, "phase=" + rt3.Phase);
        Check("dave 1-3: no Dave dialogue variant before MoreSun", rt3.DaveVariantId == "" && rt3.DaveShiftTicks == 0 && rt3.DaveAdviceKey == "");
        SetRaw(rt3, "_waveIndex", 5);
        rt3.Step();
        await Frames(3);
        Check("dave 1-3 MoreSun: Advice4 (TUTORIAL_LATER y476 h100) + sunflower pointer are active",
            rt3.DaveAdviceKey == "ADVICE_PLANT_SUNFLOWER4" && rt3.DaveAdviceBandStyle == DaveAdviceBandStyle.TutorialLater &&
            rt3.DaveMoreSunArrowVisible && rt3.DaveMoreSunArrowAvailable,
            "key=" + rt3.DaveAdviceKey + " style=" + rt3.DaveAdviceBandStyle + " arrow=" + rt3.DaveMoreSunArrowVisible);
        var advice2 = level3.DaveAdviceLastTextRect;
        var advice2ScreenCenter = advice2.GetCenter().X + offset;
        Check("dave 1-3 MoreSun advice: second band style is also centred on the real visible screen (16:9 x533)",
            advice2.Size.X > 0 && MathF.Abs(advice2ScreenCenter - visibleCentreX) <= 8f &&
            MathF.Abs(advice2.GetCenter().X - (400f)) <= 8f &&
            LevelScene.DaveAdviceBandYFor(rt3.DaveAdviceBandStyle) == 476,
            "contentRect=" + advice2 + " centerContent=" + advice2.GetCenter().X.ToString("0.00") +
            " centerScreen=" + advice2ScreenCenter.ToString("0.00") + " expectedScreen=" + visibleCentreX);
        var card1 = (Rect2)(Call(level3, "CardArtRect", 1) ?? default(Rect2));
        var arrow2 = level3.DaveLastArrowCenter;
        Check("dave 1-3 MoreSun pointer: arrow centre matches the left-anchored sunflower packet (card x+25 at logical screen)",
            Near(arrow2.X + offset, card1.Position.X + 25f, 0.05f),
            "arrowContent=" + arrow2 + " arrowScreenX=" + (arrow2.X + offset).ToString("0.00") +
            " cardContent=" + card1 + " expectedScreenX=" + (card1.Position.X + 25f).ToString("0.00"));
        await Shot("dave_" + _tag + "_advice_moresun");
        await Frames(2);
        level3.QueueFree();
        await Frames(4);
        Engine.TimeScale = 1.0;

        GD.Print("R113 DAVE" + _tag + " O=" + offset + " actorLayer=" + actorLayerPosition +
                 " bubble0=" + bubble0 + " bubble4=" + bubble4 + " bubble6=" + bubble6 +
                 " advice1=" + adviceRect + " arrow1=" + arrow + " advice2=" + advice2 + " arrow2=" + arrow2 + " card1=" + card1);
    }
}
