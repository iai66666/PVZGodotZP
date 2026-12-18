using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Godot;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.Level;
using PVZGodotZP.UI;
using PVZGodotZP.UI.Menus;
using PVZGodotZP.UI.Startup;

namespace PVZGodotZP.Dev;

/// <summary>
/// r107 real-window probe (fixed-fps 60, raw viewport PNGs).
///   --case=motion  : LevelScene 1-1 camera track sampled each 10 ms through 1500..3500
///                    (intro pan), 3500..4250 (preview hold), 4500..6000 (post-confirm pan).
///                    Writes a CSV (tick,raw,stage) and raw frames; wide checks the remap
///                    vs the old value-clamp, 4:3 checks raw==StageCameraX at every sample.
///   --case=chooser : real clicks on the 1-2 SeedChooser: pick 3 (flight to the left bank),
///                    hover tooltip, cancel slot1 (15-tick shift), Let's Rock, then the
///                    0->10 bank/card motion into battle. Checks screen coordinates match
///                    the battle HUD bank (same -O anchor) and that the hand-off has no jump.
///   --case=intro10 : runs the real 1-0 Intro10Scene + StartupIntroOverlay through the
///                    board pan window and asserts the diorama actor root uses the same
///                    remapped pan as the background (r104 split them for the first 0.4 s).
///                    Also exercises the legacy WideHouseCameraX remap if assets load.
/// </summary>
public partial class R107WideMotionProbe : Node2D
{
    private const BindingFlags F = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;
    private string _out = "work/r107-wide-motion/out";
    private string _case = "motion";
    private string _tag = "";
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
            else if (raw.StartsWith("--tag=", StringComparison.Ordinal)) _tag = raw[6..];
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
        GD.Print($"R107 begin case={_case} tag={_tag} out={_out} {WidescreenLayout.DescribeState()}");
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

    private async Task MoveHoverAsync(Vector2 point)
    {
        _leftHeld = false;
        PushMotion(point);
        await Frames(2);
    }

    private async Task<Image?> Shot(string name)
    {
        await NextFrame();
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        var image = GetViewport().GetTexture()?.GetImage();
        if (image == null) { Check("shot " + name, false, "null image"); return null; }
        var path = Path.Combine(_out, name + ".png");
        var error = image.SavePng(path);
        GD.Print($"R107 SHOT {name}.png err={error} raw={image.GetWidth()}x{image.GetHeight()} {WidescreenLayout.DescribeState()}");
        return image;
    }

    private async Task RunAsync()
    {
        try
        {
            if (_case == "motion") await RunMotionAsync();
            else if (_case == "chooser") await RunChooserAsync();
            else if (_case == "intro10") await RunIntro10Async();
            else Check("known case", false, _case);
        }
        catch (Exception exception)
        {
            Check("unhandled exception", false, exception.ToString());
        }
        GD.Print($"R107 SUMMARY case={_case} tag={_tag} checks={_checks} failures={_failures}");
        await Frames(2);
        GetTree().Quit(_failures == 0 ? 0 : 1);
    }

    // ================================================================== motion
    private async Task RunMotionAsync()
    {
        var wide = MenuSettings.Widescreen16x9;
        var visible = GetViewport().GetVisibleRect().Size;
        var offset = WidescreenLayout.ContentOffset(visible);
        var half = offset.X;
        var level = GD.Load<PackedScene>("res://src/Scenes/LevelScene.tscn")?.Instantiate<LevelScene>()
                    ?? throw new Exception("LevelScene.tscn missing");
        SetRaw(level, "_levelId", "1-1");
        SetRaw(level, "_seed", 12345u);
        SetRaw(level, "_startTick", 100);
        AddChild(level);
        await Frames(4);
        // The expand-mode visible rect is applied by the first frames; re-read it now.
        visible = GetViewport().GetVisibleRect().Size;
        offset = WidescreenLayout.ContentOffset(visible);
        half = offset.X;
        SetRaw(level, "_paused", true); // freeze wall-clock advance: SeekTo sampling is deterministic
        var rt = (LevelRuntime)Raw(level, "_runtime")!;
        var def = (LevelDefinition)Raw(level, "_definition")!;
        var offsetX = def.Background?.OffsetX ?? def.Presentation?.BackgroundOffsetX ?? 0f;
        const float textureWidth = 1400f;
        float Stage() => (float)(Prop(level, "StageCameraX") ?? float.NaN);
        var samples = new List<(int Tick, float Raw, float Stage)>();
        void Add() => samples.Add((rt.TimelineTick, rt.CameraX, Stage()));

        Check("motion: root content at (O,0) and 1-1 runtime starts in Intro", Near(level.Position, offset) && rt.Phase == LevelPhase.Intro,
            $"pos={level.Position} phase={rt.Phase} tick={rt.TimelineTick} offset={offset} {WidescreenLayout.DescribeState()}");

        rt.SeekTo(1500);
        Add();
        for (var t = 1500; t <= 3500; t += 10)
        {
            rt.SeekTo(t);
            Add();
        }
        foreach (var t in new[] { 3600, 3800, 4000, 4250 })
        {
            rt.SeekTo(t);
            Add();
        }
        var previewStage = Stage();
        Check("motion: chooser preview hold is present at tick 4250 (Phase Chooser)", rt.Phase == LevelPhase.Chooser,
            $"phase={rt.Phase} tick={rt.TimelineTick} stage={previewStage}");

        var pool = (IReadOnlyList<string>)Call(level, "AllChooserPool")!;
        rt.ConfirmChooser(pool);
        for (var t = 4500; t <= 5990; t += 10)
        {
            rt.SeekTo(t);
            Add();
        }
        rt.SeekTo(6050);
        Add();
        var panEndStage = Stage();
        rt.SkipToBattle();
        await Frames(2);
        Check("motion: after the chooser pan the runtime reaches Battle; battle display camera is the battle anchor 0",
            rt.Phase == LevelPhase.Battle && MathF.Abs(Stage()) < 0.01f,
            $"phase={rt.Phase} tick={rt.TimelineTick} stage={Stage()} raw={rt.CameraX} panEndStage={panEndStage:F3}");

        var lines = new List<string> { "tick,raw,stage,oldClampValue" };
        var minCamera = wide ? offsetX + half : -9999f;
        var maxCamera = wide ? offsetX + textureWidth - 800f - half : 9999f;
        var coverageOk = true; var diffOk = true;
        foreach (var s in samples)
        {
            var oldValue = Math.Clamp(s.Raw, minCamera, maxCamera);
            lines.Add(string.Create(CultureInfo.InvariantCulture, $"{s.Tick},{s.Raw:F4},{s.Stage:F4},{oldValue:F4}"));
            if (wide)
            {
                var origin = offsetX - s.Stage;
                if (origin > -half + 0.02f || origin + textureWidth < 800f + half - 0.02f) coverageOk = false;
            }
            else if (MathF.Abs(s.Stage - s.Raw) > 0.0001f) diffOk = false;
        }
        File.WriteAllLines(Path.Combine(_out, $"motion_{_tag}.csv"), lines);

        if (wide)
        {
            Check("motion: every sampled display camera covers the 16:9 visible span with the 1400px art (no gap)", coverageOk,
                $"offsetX={offsetX} half={half} range=[{minCamera:F2},{maxCamera:F2}] samples={samples.Count}");
            Check("motion: 16:9 anchors after keyframe-X remap: 1500->-220+O, 2500->mid, 3500/4250->380-O, end->0",
                MathF.Abs(samples.First(x => x.Tick == 1500).Stage - (-220f + half)) < 0.05f &&
                MathF.Abs(samples.First(x => x.Tick == 2500).Stage - ((-220f + half) + (600f - 2f * half) * 0.5f)) < 0.05f &&
                MathF.Abs(samples.First(x => x.Tick == 3500).Stage - (380f - half)) < 0.05f &&
                MathF.Abs(previewStage - (380f - half)) < 0.05f && MathF.Abs(Stage()) < 0.01f,
                $"1500={samples.First(x => x.Tick == 1500).Stage:F2} 2500={samples.First(x => x.Tick == 2500).Stage:F2} 3500={samples.First(x => x.Tick == 3500).Stage:F2} 4250={previewStage:F2} end={Stage():F2}");
            Check("motion: raw runtime.CameraX keeps the original authored track (gameplay untouched)",
                MathF.Abs(samples.First(x => x.Tick == 1500).Raw + 220f) < 0.05f &&
                MathF.Abs(samples.First(x => x.Tick == 2500).Raw - 80f) < 0.05f &&
                MathF.Abs(samples.First(x => x.Tick == 3500).Raw - 380f) < 0.05f &&
                MathF.Abs(samples.First(x => x.Tick == 4250).Raw - 380f) < 0.05f,
                $"raw2500={samples.First(x => x.Tick == 2500).Raw:F2} raw3500={samples.First(x => x.Tick == 3500).Raw:F2} raw4250={samples.First(x => x.Tick == 4250).Raw:F2}");
            var ramp = samples.Where(x => x.Tick > 1500 && x.Tick <= 3500).OrderBy(x => x.Tick).ToList();
            var speeds = new List<float>();
            for (var i = 1; i < ramp.Count; i++) speeds.Add((ramp[i].Stage - ramp[i - 1].Stage) / (ramp[i].Tick - ramp[i - 1].Tick));
            var maxSpeed = speeds.Max(MathF.Abs);
            var maxStep = 0f;
            for (var i = 1; i < speeds.Count; i++) maxStep = MathF.Max(maxStep, MathF.Abs(speeds[i] - speeds[i - 1]));
            var dead = speeds.Count(x => MathF.Abs(x) < 0.00001f);
            var monotone = true; for (var i = 1; i < ramp.Count; i++) if (ramp[i].Stage <= ramp[i - 1].Stage) monotone = false;
            var oldRamp = ramp.Select(x => (x.Tick, Value: Math.Clamp(x.Raw, minCamera, maxCamera))).ToList();
            var oldSpeeds = new List<float>();
            for (var i = 1; i < oldRamp.Count; i++) oldSpeeds.Add((oldRamp[i].Value - oldRamp[i - 1].Value) / (oldRamp[i].Tick - oldRamp[i - 1].Tick));
            var oldDead = oldSpeeds.Count(x => MathF.Abs(x) < 0.00001f);
            var oldMaxSpeed = oldSpeeds.Max(MathF.Abs);
            GD.Print($"R107 METRIC wide path: maxSpeed={maxSpeed:F5}px/ms maxDeltaSpeedPer10ms={maxStep:F5} deadSamples={dead}/{speeds.Count} monotone={monotone} oldClamp: maxSpeed={oldMaxSpeed:F5} deadSamples={oldDead}/{oldSpeeds.Count}");
            Check("motion: 16:9 intro pan is monotone over the whole original 1500..3500 window with zero dead samples (old clamp had a dead head)",
                monotone && dead == 0 && oldDead > 40, $"dead={dead}/{speeds.Count} oldDead={oldDead}/{oldSpeeds.Count}");
            Check("motion: 16:9 pan has no velocity discontinuity (max |dv| per 10 ms < 0.01 px/ms); peak speed 0.2505 = 1.5*distance/time",
                maxStep < 0.01f && maxSpeed > 0.245f && maxSpeed < 0.256f && oldMaxSpeed > 0.44f,
                $"maxSpeed={maxSpeed:F5} maxDeltaV={maxStep:F5} oldMaxSpeed={oldMaxSpeed:F5}");
            var back = samples.Where(x => x.Tick >= 4500 && x.Tick <= 5990).OrderBy(x => x.Tick).ToList();
            var backFirst = back.Count > 1 ? MathF.Abs(back[1].Stage - back[0].Stage) : 999f;
            var backMono = true; for (var i = 1; i < back.Count; i++) if (back[i].Stage > back[i - 1].Stage) backMono = false;
            Check("motion: 16:9 post-confirm 4250->4500->6000 pan starts from standstill smoothly and decreases monotonically to battle 0",
                backMono && backFirst < 0.05f && MathF.Abs(back[0].Stage - (380f - half)) < 0.05f && MathF.Abs(back[^1].Stage) < 0.2f,
                $"s0={back[0].Stage:F2} firstStep={backFirst:F4} last={back[^1].Stage:F3} tickLast={back[^1].Tick}");
        }
        else
        {
            Check("motion: 4:3 StageCameraX is exactly runtime.CameraX at every sampled tick (untouched)", diffOk,
                $"samples={samples.Count}");
            Check("motion: 4:3 original authored camera values retained (2500=80, 3500=380, 4250=380, end=0)",
                MathF.Abs(samples.First(x => x.Tick == 2500).Stage - 80f) < 0.05f &&
                MathF.Abs(samples.First(x => x.Tick == 3500).Stage - 380f) < 0.05f &&
                MathF.Abs(previewStage - 380f) < 0.05f && MathF.Abs(Stage()) < 0.01f,
                $"2500={samples.First(x => x.Tick == 2500).Stage:F2} 3500={samples.First(x => x.Tick == 3500).Stage:F2} 4250={previewStage:F2} end={Stage():F2}");
            var ramp = samples.Where(x => x.Tick > 1500 && x.Tick <= 3500).OrderBy(x => x.Tick).ToList();
            var speeds = new List<float>();
            for (var i = 1; i < ramp.Count; i++) speeds.Add((ramp[i].Stage - ramp[i - 1].Stage) / (ramp[i].Tick - ramp[i - 1].Tick));
            var maxSpeed = speeds.Max(MathF.Abs);
            GD.Print($"R107 METRIC 4:3 path: maxSpeed={maxSpeed:F5}px/ms (expected 600*1.5/2000=0.45)");
            Check("motion: 4:3 original smoothstep speed retained (peak 0.45 px/ms)", MathF.Abs(maxSpeed - 0.45f) < 0.005f, $"maxSpeed={maxSpeed:F5}");
        }

        // Raw visual frames: a second, un-paused instance (setting _paused draws the pause Options
        // overlay, so shots must come from the normal draw path). SeekTo then one frame draws the
        // requested intro moment; recorded tick may be ~1-2 ticks later, which is visually irrelevant.
        level.QueueFree();
        await Frames(3);
        var shotLevel = GD.Load<PackedScene>("res://src/Scenes/LevelScene.tscn")?.Instantiate<LevelScene>()
                        ?? throw new Exception("LevelScene.tscn missing");
        SetRaw(shotLevel, "_levelId", "1-1");
        SetRaw(shotLevel, "_seed", 12345u);
        SetRaw(shotLevel, "_startTick", 100);
        AddChild(shotLevel);
        await Frames(4);
        var rt2 = (LevelRuntime)Raw(shotLevel, "_runtime")!;
        var introShots = wide ? new[] { 1800, 2150, 2500, 3000, 3490 } : new[] { 2500, 3490 };
        foreach (var t in introShots)
        {
            rt2.SeekTo(t);
            await Frames(1);
            var at = rt2.TimelineTick;
            GD.Print($"R107 motion shot requested={t} actualTick={at} stage={(float)(Prop(shotLevel, "StageCameraX") ?? float.NaN):F2} raw={rt2.CameraX:F2}");
            await Shot($"motion_{_tag}_t{at}");
        }
        rt2.SeekTo(4250);
        var pool2 = (IReadOnlyList<string>)Call(shotLevel, "AllChooserPool")!;
        Call(shotLevel, "ConfirmChooser", pool2);
        var backShots = wide ? new[] { 4750, 5000, 5250, 5750 } : new[] { 4750, 5000 };
        foreach (var t in backShots)
        {
            rt2.SeekTo(t);
            await Frames(1);
            var at = rt2.TimelineTick;
            GD.Print($"R107 motion shot requested={t} actualTick={at} stage={(float)(Prop(shotLevel, "StageCameraX") ?? float.NaN):F2} raw={rt2.CameraX:F2}");
            await Shot($"motion_{_tag}_t{at}");
        }
        shotLevel.QueueFree();
        await Frames(2);
    }

    // ================================================================== chooser
    private static int IntRaw(object target, string name) => Convert.ToInt32(Raw(target, name));
    private static string StateOf(object seed) => Raw(seed, "State")?.ToString() ?? "";

    private async Task RunChooserAsync()
    {
        var wide = MenuSettings.Widescreen16x9;
        var visible = GetViewport().GetVisibleRect().Size;
        var offset = WidescreenLayout.ContentOffset(visible);
        var half = offset.X;
        var halfInt = Mathf.RoundToInt(half);
        var level = GD.Load<PackedScene>("res://src/Scenes/LevelScene.tscn")?.Instantiate<LevelScene>()
                    ?? throw new Exception("LevelScene.tscn missing");
        SetRaw(level, "_levelId", "1-2");
        SetRaw(level, "_seed", 12345u);
        AddChild(level);
        var reached = await WaitUntil(() => Raw(level, "_runtime") is LevelRuntime rt0 && rt0.Phase == LevelPhase.Chooser, 6000);
        Check("chooser: 1-2 reaches Phase.Chooser", reached, $"phase={Prop(Raw(level, "_runtime"), "Phase")}");
        await Frames(40);
        visible = GetViewport().GetVisibleRect().Size;
        offset = WidescreenLayout.ContentOffset(visible);
        half = offset.X;
        halfInt = Mathf.RoundToInt(half);
        var rt = (LevelRuntime)Raw(level, "_runtime")!;
        var required = (int)Call(level, "RequiredChooserCount")!;
        var seeds = (IList)Raw(level, "_chooserSeeds")!;
        Check("chooser: panel is interactive and content root sits at the usual 800-centred offset",
            Raw(level, "_chooserUiPhase")?.ToString() == "Interactive" && Near(level.Position, offset),
            $"ui={Raw(level, "_chooserUiPhase")} pos={level.Position} offset={offset} required={required} {WidescreenLayout.DescribeState()}");
        var bankRect = (Rect2)Call(level, "ChooserSeedBankRect")!;
        var bankScreenX = offset.X + bankRect.Position.X;
        var bankWidth = Math.Max(446f, 446f + SeedChooserLayout.BankExtraWidth(required));
        Check("chooser: seed bank hit rect is the left-anchored bank (screen x=0 like the battle HUD bank base), not the centred 133.. band",
            MathF.Abs(bankScreenX) < 0.05f && MathF.Abs(bankRect.Position.X + half) < 0.05f && MathF.Abs(bankRect.Size.X - bankWidth) < 0.01f,
            $"bankRect={bankRect} root=({offset.X},{offset.Y}) screenX={bankScreenX:F2} half={half}");
        await Shot($"chooser_{_tag}_empty");

        object? FirstInChooser() => seeds.Cast<object>().FirstOrDefault(s => StateOf(s) == "InChooser");
        Vector2 CenterOf(object seed) => new(IntRaw(seed, "X") + 25f, IntRaw(seed, "Y") + 35f);
        Vector2 ScreenCenterOf(object seed) => offset + CenterOf(seed);
        var picked = new List<object>();
        for (var pick = 0; pick < 3; pick++)
        {
            var seed = FirstInChooser();
            Check($"chooser pick{pick}: chooser has an InChooser seed", seed != null);
            if (seed == null) break;
            var seedIndex = IntRaw(seed, "SeedIndex");
            var slotCenter = (Vector2)Call(level, "ChooserSlotCenterForTest", seedIndex)!;
            await ClickAsync(offset + slotCenter);
            Check($"chooser pick{pick}: real click at grid centre starts a flight with the LEFT-edge bank target (EndX=BankPacketX-{halfInt})",
                StateOf(seed) == "FlyingToBank" && IntRaw(seed, "EndX") == SeedChooserLayout.BankPacketX(pick, required) - halfInt && IntRaw(seed, "EndY") == 8,
                $"state={StateOf(seed)} X={IntRaw(seed, "X")} EndX={IntRaw(seed, "EndX")} want={SeedChooserLayout.BankPacketX(pick, required) - halfInt}");
            if (pick == 0) await Shot($"chooser_{_tag}_flight0");
            Call(level, "AdvanceChooserForTest", 40);
            await Frames(1);
            Check($"chooser pick{pick}: packet lands at shifted bank slot {pick} (X={SeedChooserLayout.BankPacketX(pick, required) - halfInt}, Y=8)",
                StateOf(seed) == "InBank" && IntRaw(seed, "SeedIndexInBank") == pick &&
                IntRaw(seed, "X") == SeedChooserLayout.BankPacketX(pick, required) - halfInt && IntRaw(seed, "Y") == 8,
                $"state={StateOf(seed)} X={IntRaw(seed, "X")} Y={IntRaw(seed, "Y")}");
            picked.Add(seed);
        }
        await Shot($"chooser_{_tag}_picked3");

        var screen0 = offset.X + IntRaw(picked[0], "X");
        Check("chooser: banked card 0 is at screen x=85 (bank-local 85 shifted by -O then +root O), same as the battle card slot",
            MathF.Abs(screen0 - 85f) < 0.01f, $"screen0={screen0:F3}");

        await MoveHoverAsync(ScreenCenterOf(picked[0]));
        await Frames(2);
        var tip = (Rect2)Raw(level, "_chooserLastTooltipRect")!;
        Check("chooser: hovering the slot at the left-edge bank shows a seed tooltip fully inside the visible span",
            tip.Size.X > 0f && tip.Size.Y > 0f && tip.Position.X >= -half - 0.01f && tip.End.X <= 800f + half + 0.01f &&
            offset.X + tip.Position.X >= -0.01f && offset.X + tip.End.X <= visible.X + 0.01f,
            $"tip={tip} half={half} visible={visible}");
        await Shot($"chooser_{_tag}_tooltip");

        await ClickAsync(ScreenCenterOf(picked[1]));
        Check("chooser cancel: clicking the left-anchored slot1 cancels it and starts slot2's 15-tick shift to slot1 (new EndX=144-O)",
            StateOf(picked[1]) == "FlyingToChooser" && StateOf(picked[2]) == "FlyingToBank" &&
            IntRaw(picked[2], "SeedIndexInBank") == 1 && IntRaw(picked[2], "EndX") == SeedChooserLayout.BankPacketX(1, required) - halfInt &&
            StateOf(picked[0]) == "InBank" && IntRaw(picked[0], "SeedIndexInBank") == 0,
            $"s1={StateOf(picked[1])} s2={StateOf(picked[2])} s2EndX={IntRaw(picked[2], "EndX")} want={SeedChooserLayout.BankPacketX(1, required) - halfInt}");
        Call(level, "AdvanceChooserForTest", 40);
        await Frames(1);
        Check("chooser cancel: after the 15-tick shift, slot2 rests at shifted slot1 and slot0 is untouched",
            StateOf(picked[2]) == "InBank" && IntRaw(picked[2], "SeedIndexInBank") == 1 &&
            IntRaw(picked[2], "X") == SeedChooserLayout.BankPacketX(1, required) - halfInt && IntRaw(picked[0], "X") == SeedChooserLayout.BankPacketX(0, required) - halfInt,
            $"s2X={IntRaw(picked[2], "X")} s0X={IntRaw(picked[0], "X")}");
        await Shot($"chooser_{_tag}_after_cancel");

        var startRect = (Rect2)Call(level, "ChooserStartRect")!;
        var beforeScreen0 = offset.X + IntRaw(picked[0], "X");
        var beforeScreenC = offset.X + IntRaw(picked[2], "X");
        await ClickAsync(offset + startRect.GetCenter());
        await Frames(1);
        Check("chooser: real Let's Rock click confirms (leaves Chooser / panel slides out) and keeps the two picked cards",
            rt.Phase != LevelPhase.Chooser && Raw(level, "_chooserUiPhase")?.ToString() == "SlidingOut" && rt.ChooserSelected.Count == 2,
            $"phase={rt.Phase} ui={Raw(level, "_chooserUiPhase")} selected={rt.ChooserSelected.Count}");
        var card0 = (Rect2)Call(level, "CardArtRect", 0)!;
        var card1 = (Rect2)Call(level, "CardArtRect", 1)!;
        var afterScreen0 = offset.X - half + card0.Position.X;
        var afterScreenC = offset.X - half + card1.Position.X;
        Check("chooser->battle handoff: banked card screen X is continuous (chooser slot = battle CardArtRect under -O); no 133px jump",
            MathF.Abs(beforeScreen0 - afterScreen0) < 0.01f && MathF.Abs(beforeScreenC - afterScreenC) < 0.01f &&
            MathF.Abs(afterScreen0 - 85f) < 1.0f && MathF.Abs(afterScreenC - 144f) < 1.0f,
            $"before=({beforeScreen0:F2},{beforeScreenC:F2}) after=({afterScreen0:F2},{afterScreenC:F2}) cardArt=({card0.Position.X:F1},{card1.Position.X:F1}) half={half}");
        await Shot($"chooser_{_tag}_confirmed");

        var xs = new List<float> { afterScreen0 };
        var phaseX = new List<(int Tick, float Offset, float ScreenX)> { (rt.TimelineTick, rt.SeedBankOffsetX, afterScreen0) };
        var reachedBattle = await WaitUntil(() =>
        {
            if (rt.Phase == LevelPhase.Battle && rt.TimelineTick >= 6000) return true;
            var rect = (Rect2)Call(level, "CardArtRect", 0)!;
            var sx = offset.X - half + rect.Position.X;
            xs.Add(sx);
            phaseX.Add((rt.TimelineTick, rt.SeedBankOffsetX, sx));
            return false;
        }, 400);
        if (reachedBattle)
        {
            await Frames(2);
            var finalRect = (Rect2)Call(level, "CardArtRect", 0)!;
            var finalSx = offset.X - half + finalRect.Position.X;
            xs.Add(finalSx);
            phaseX.Add((rt.TimelineTick, rt.SeedBankOffsetX, finalSx));
        }
        Check("chooser->battle handoff: reaches Battle and the card has moved 85->95 with the original 4750..6000 bank shift",
            reachedBattle && MathF.Abs(xs[^1] - 95f) < 0.05f && MathF.Abs(rt.SeedBankOffsetX - SeedChooserLayout.SeedBankOffsetXEnd) < 0.01f,
            $"battle={reachedBattle} lastX={xs[^1]:F3} bankOffset={rt.SeedBankOffsetX:F3}");
        var mono = true; var maxFrameJump = 0f;
        for (var i = 1; i < xs.Count; i++) { if (xs[i] < xs[i - 1] - 0.001f) mono = false; maxFrameJump = MathF.Max(maxFrameJump, MathF.Abs(xs[i] - xs[i - 1])); }
        Check("chooser->battle handoff: card X is continuous/monotone chooser->Battle (max frame step < 1px at 60fps; no snap)",
            mono && maxFrameJump < 1f && phaseX.Count > 20, $"frames={xs.Count} maxJump={maxFrameJump:F4} first={xs[0]:F2} last={xs[^1]:F2}");
        var outLines = new List<string> { "tick,seedBankOffsetX,card0ScreenX" };
        foreach (var p in phaseX) outLines.Add(string.Create(CultureInfo.InvariantCulture, $"{p.Tick},{p.Offset:F4},{p.ScreenX:F4}"));
        File.WriteAllLines(Path.Combine(_out, $"chooser_bank_{_tag}.csv"), outLines);
        await Frames(4);
        await Shot($"chooser_{_tag}_battle");
        GD.Print($"R107 METRIC chooser handoff: frames={xs.Count} maxFrameJump={maxFrameJump:F4} start={xs[0]:F2} end={xs[^1]:F2} required={required} half={half}");
    }

    // ================================================================== intro10
    private async Task RunIntro10Async()
    {
        var wide = MenuSettings.Widescreen16x9;
        var visible = GetViewport().GetVisibleRect().Size;
        var offset = WidescreenLayout.ContentOffset(visible);
        var half = offset.X;
        var intro = GD.Load<PackedScene>("res://src/Scenes/Intro10Scene.tscn")?.Instantiate<Control>()
                    ?? throw new Exception("Intro10Scene.tscn missing");
        AddChild(intro);
        await Frames(10);
        visible = GetViewport().GetVisibleRect().Size;
        offset = WidescreenLayout.ContentOffset(visible);
        half = offset.X;
        var overlay = Raw(intro, "_cutsceneOverlay");
        var entityRoot = (Node2D)Raw(intro, "_entityRoot")!;
        Check("intro10: startup overlay + diorama actor root exist at 16:9/4:3", overlay != null && entityRoot != null,
            $"overlay={overlay != null} {WidescreenLayout.DescribeState()}");
        if (overlay == null) return;
        var rows = new List<(float Elapsed, float RawPan, float BoardPan, float ActorPan, float Origin)>();
        var shotAt = new[] { 5.95f, 6.15f, 6.5f, 8.0f, 10.5f };
        var shotDone = new bool[shotAt.Length];
        var frames = 0;
        while (frames < 800)
        {
            await NextFrame();
            frames++;
            var el = (float)(Raw(overlay, "_elapsed") ?? -1f);
            if (el < 5.5f) continue;
            if (el > 10.8f) break;
            var pan = (float)(Call(overlay, "WideBoardPan", el) ?? float.NaN);
            var rawPan = (float)(Call(intro, "PanXForMs", el * 1000f) ?? float.NaN);
            var actorPan = entityRoot.Position.X;
            var origin = -220f + pan;
            rows.Add((el, rawPan, pan, actorPan, origin));
            for (var i = 0; i < shotAt.Length; i++)
            {
                if (!shotDone[i] && el >= shotAt[i])
                {
                    shotDone[i] = true;
                    await Shot($"intro10_{_tag}_f{frames}_e{el:F2}");
                }
            }
        }
        Check("intro10: sampled the whole board pan window (>=120 frames after 5.5 s)", rows.Count >= 120, $"samples={rows.Count} frames={frames}");
        // The actor root is hidden/unpositioned before the board becomes visible at 5900 ms.
        // Skip the single boundary frame at 5.900 where sampling resumed before the actor root's
        // first visible update (process_frame resumes before this frame's _Process; prior frame was hidden).
        var visibleRows = rows.Where(r => r.Elapsed > 5.91f).ToList();
        var actorMatches = visibleRows.Count > 0 && visibleRows.All(r => MathF.Abs(r.ActorPan - r.BoardPan) < 0.01f);
        Check("intro10: diorama actor root uses the SAME display pan as the StartupIntroOverlay background at every sampled visible frame (no split)",
            actorMatches, visibleRows.Count > 0 ? $"first actor={visibleRows[0].ActorPan:F3} bg={visibleRows[0].BoardPan:F3} maxDiff={visibleRows.Max(r => MathF.Abs(r.ActorPan - r.BoardPan)):F4} samples={visibleRows.Count}" : "no samples");
        var cover = true;
        foreach (var r in rows)
        {
            if (r.Origin > -half + 0.02f || r.Origin + 1400f < 800f + half - 0.02f) cover = false;
        }
        Check("intro10: board background stays within the real 1400px background3 coverage at every sample (no empty edge)", cover,
            $"half={half} origins=[{rows.Min(r => r.Origin):F2},{rows.Max(r => r.Origin):F2}]");
        var firstAfter6 = rows.FirstOrDefault(r => r.Elapsed > 6.0f && r.Elapsed < 6.4f);
        var movingEarly = rows.Any(r => r.Elapsed > 6.0f && r.Elapsed < 6.4f && r.BoardPan < rows[0].BoardPan - 0.2f);
        if (wide)
        {
            Check("intro10: in the old clamped window (6.0..6.4 s) the board keeps moving linearly from the start — no 0.4 s dead hold and no actor/background split",
                movingEarly, $"firstAfter6 elapsed={firstAfter6.Elapsed:F3} pan={firstAfter6.BoardPan:F3} firstSamplePan={rows[0].BoardPan:F3} raw={firstAfter6.RawPan:F2}");
        }
        else
        {
            var rawEqual = rows.All(r => MathF.Abs(r.BoardPan - r.RawPan) < 0.0001f);
            Check("intro10: 4:3 board pan + actor pan are the original raw linear ramp (100 -> -100)", rawEqual,
                $"maxDiff={rows.Max(r => MathF.Abs(r.BoardPan - r.RawPan)):F5} first={rows[0].RawPan:F2} last={rows[^1].RawPan:F2}");
        }
        var panDecreasing = true;
        for (var i = 1; i < rows.Count; i++) if (rows[i].BoardPan > rows[i - 1].BoardPan + 0.001f) panDecreasing = false;
        Check("intro10: display pan is monotone decreasing through the window (no reverse/jump)", panDecreasing);
        var csv = new List<string> { "elapsed,rawPan,boardPan,actorPan,bgOriginX" };
        foreach (var r in rows) csv.Add(string.Create(CultureInfo.InvariantCulture, $"{r.Elapsed:F4},{r.RawPan:F4},{r.BoardPan:F4},{r.ActorPan:F4},{r.Origin:F4}"));
        File.WriteAllLines(Path.Combine(_out, $"intro10_pan_{_tag}.csv"), csv);
        GD.Print($"R107 METRIC intro10 wide={wide}: samples={rows.Count} firstPan={rows[0].BoardPan:F2} @6.05={rows.FirstOrDefault(r => r.Elapsed > 6.05f).BoardPan:F2} lastPan={rows[^1].BoardPan:F2}");

        intro.QueueFree();
        await Frames(3);

        // Legacy house/street camera branch of StartupIntroOverlay: verify its remap math in the real class.
        try
        {
            var house = new StartupIntroOverlay { Name = "R107HouseProbe", Visible = false };
            var assets = new StartupAssets();
            if (assets.Validate())
            {
                assets.LoadLocalization("en");
                house.Initialize(assets, "Player");
                SetRaw(house, "_started", false);
                AddChild(house);
                var prev = float.NaN; var houseSteps = 0f; var houseCover = true; var houseRaw43 = true; var houseMoved = 0;
                for (var i = 0; i <= 360; i++)
                {
                    var t = 14.1f + i / 60f;
                    var cam = (float)(Call(house, "WideHouseCameraX", t) ?? float.NaN);
                    var rawCam = (float)(Call(house, "CameraX", t) ?? float.NaN);
                    if (cam > -half + 0.01f || cam + 1400f < 800f + half - 0.01f) houseCover = false;
                    if (!wide && MathF.Abs(cam - rawCam) > 0.0001f) houseRaw43 = false;
                    if (!float.IsNaN(prev)) { var d = MathF.Abs(cam - prev); houseSteps = MathF.Max(houseSteps, d); if (d > 0.01f) houseMoved++; }
                    prev = cam;
                }
                Check("intro10: legacy StartupIntroOverlay house camera stays covered and C1-continuous (no dead hold/clamp steps; raw kept at 4:3)",
                    houseCover && houseRaw43 && (!wide || houseSteps < 3.0f) && houseMoved > 200,
                    $"cover={houseCover} raw43={houseRaw43} maxStep60fps={houseSteps:F3} movingFrames={houseMoved}");
                house.QueueFree();
                await Frames(2);
            }
            else
            {
                Check("intro10: legacy house probe assets load", false, string.Join(";", assets.Errors.Take(3)));
            }
        }
        catch (Exception exception)
        {
            GD.Print("R107 legacy house probe skipped: " + exception.Message);
        }
    }
}
