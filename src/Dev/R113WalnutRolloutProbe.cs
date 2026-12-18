using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.Tasks;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.Level;
using PVZGodotZP.Presentation.Reanim;
using PVZGodotZP.UI;

namespace PVZGodotZP.Dev;

/// <summary>
/// r113: real 1-5 Wall-nut Bowling despawn probe. Boots the shipped src/Scenes/LevelScene.tscn
/// as 1-5 with the real embedded level data / conveyor / Dave timeline, reaches Battle, launches
/// a real conveyor WALL_NUT through SelectBattleCard + TryPlantSelected, then drives the real
/// runtime.Step() 100 Hz tick one at a time and records world X and the projected screen X of
/// both the nut root and its visible body envelope at every boundary.
///
/// Run (two window shapes):
///   Godot...console.exe --path . --resolution 1280x720 --fixed-fps 60 --mute --
///     --scene=res://src/Dev/R113WalnutRolloutProbe.tscn --out=<shots dir> --tag=wide1280 --expect=new
///   ... --resolution 800x600 ... --tag=43 --expect=new
/// Pre-fix baseline runs use the same probe with --expect=legacy against the unmodified build.
/// The probe reads no production constants by reflection except the optional new runtime
/// properties (they are absent in the baseline build), so one probe source builds on both.
/// </summary>
public partial class R113WalnutRolloutProbe : Node2D
{
    private const BindingFlags F = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;
    // Real measured envelope of Wallnut.reanim anim_face frames 43..55 (continuous interpolation)
    // over opaque Wallnut_body.png pixels; also documented in BowlingRules.NutRadius.
    private const float NutRadius = 50f;
    private const float BodyLeftRel = -4.92f;
    private const float BodyRightRel = 93.21f;
    private const float BodyCenterRel = 45.92f;
    private const float LegacyRight = 800f;

    private string _out = "out/default";
    private string _tag = "run";
    private string _expect = "new";
    private bool _shots = true;
    private bool _bbox;
    private int _checks;
    private int _failures;
    private GameData _data = null!;

    private static string N(float v) => v.ToString("F3", CultureInfo.InvariantCulture);
    private void Log(string s) => GD.Print("R113 INFO " + s);

    private void Check(string name, bool ok, string detail = "")
    {
        _checks++;
        if (!ok) _failures++;
        var line = "R113 " + (ok ? "PASS " : "FAIL ") + name + (detail.Length > 0 ? " | " + detail : "");
        GD.Print(line);
        if (!ok) GD.PrintErr(line);
    }

    public override void _Ready()
    {
        foreach (var a in OS.GetCmdlineUserArgs())
        {
            if (a.StartsWith("--out=", StringComparison.Ordinal)) _out = a[6..];
            else if (a.StartsWith("--tag=", StringComparison.Ordinal)) _tag = a[6..];
            else if (a.StartsWith("--expect=", StringComparison.Ordinal)) _expect = a[9..];
            else if (a == "--bbox=1") _bbox = true;
            else if (a == "--shots=0") _shots = false;
        }
        if (!Path.IsPathRooted(_out)) _out = Path.Combine(ProjectSettings.GlobalizePath("res://"), _out);
        Directory.CreateDirectory(_out);
        _data = GameDataLoader.LoadEmbedded();
        _ = RunAsync();
    }

    private static T? Field<T>(object o, string n) where T : class =>
        o.GetType().GetField(n, F)?.GetValue(o) as T;

    private static void SetField(object o, string n, object? v) =>
        (o.GetType().GetField(n, F) ?? throw new Exception("missing field " + n)).SetValue(o, v);

    private static float RuntimeFloatProperty(LevelRuntime rt, string name, float fallback)
    {
        var p = typeof(LevelRuntime).GetProperty(name, F);
        return p == null ? fallback : Convert.ToSingle(p.GetValue(rt), CultureInfo.InvariantCulture);
    }

    private static ReanimPlayer? PlayerOf(LevelScene level, int id)
    {
        var dict = typeof(LevelScene).GetField("_bowlingNutNodes", F)?.GetValue(level) as IDictionary;
        return dict != null && dict.Contains(id) ? dict[id] as ReanimPlayer : null;
    }

    private async Task Frames(int n = 1)
    {
        for (var i = 0; i < n; i++)
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    private string Profile(string name, int level)
    {
        var unlocks = _data.Plants.Select(p => p.Id).Append("SHOVEL").Distinct().ToList();
        var payload = new Dictionary<string, object?>
        {
            ["Name"] = "R113WalnutRolloutProbe", ["Language"] = "en", ["Level"] = level,
            ["Unlocks"] = unlocks, ["AdventureFinished"] = false, ["Purchases"] = 0,
        };
        var dir = Path.Combine(_out, "profiles");
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, name + ".json");
        File.WriteAllText(path, JsonSerializer.Serialize(payload));
        return path;
    }

    private sealed class Rig
    {
        public LevelScene Level = null!;
        public LevelRuntime Runtime = null!;
        public Node2D EntityRoot = null!;
        public Node2D BowlingLayer = null!;
    }

    private async Task<Rig> Boot15(string name)
    {
        OS.SetEnvironment("PVZ_PROFILE_PATH", Profile(name, 5));
        Engine.TimeScale = 0;
        GetTree().Paused = false;
        var packed = GD.Load<PackedScene>("res://src/Scenes/LevelScene.tscn") ?? throw new Exception("missing LevelScene.tscn");
        var level = packed.Instantiate<LevelScene>();
        typeof(LevelScene).GetField("_levelId", F)!.SetValue(level, "1-5");
        AddChild(level);
        await Frames(3);
        var rt = Field<LevelRuntime>(level, "_runtime") ?? throw new Exception("LevelRuntime missing");
        // Same documented probe fast-forward as BowlingOriginalR60Probe: the first adventure
        // 1-5 runs the Dave shovel tutorial, which lands on the original Battle at tick 9050.
        if (rt.Phase == LevelPhase.Intro) rt.SeekTo(rt.BattleStartTick);
        var confirmed = false;
        var guard = 0;
        while (rt.Phase != LevelPhase.Battle && guard++ < 50000)
        {
            if (rt.Phase == LevelPhase.Chooser && !confirmed)
            {
                var pool = rt.ChooserPoolSeedIds.ToList();
                var picks = pool.Take(6).ToArray();
                Log($"chooser name={name} pool=[{string.Join(",", pool)}] picks=[{string.Join(",", picks)}]");
                rt.ConfirmChooser(picks);
                confirmed = true;
            }
            rt.Step();
        }
        if (rt.Phase != LevelPhase.Battle) throw new Exception($"1-5 {name} did not reach Battle phase={rt.Phase}");
        if (!rt.WallnutBowlingActive || rt.BattleCards.All(c => c.CardId != "WALL_NUT"))
            throw new Exception("not the real 1-5 wallnut bowling battle");
        // Freeze the wave scheduler exactly like BowlingOriginalR60Probe so the roll is observed
        // without a zombie hit/contact changing its path (the real wave system is still booted).
        SetField(rt, "_waveCountdown", 10_000_000);
        SetField(rt, "_zombieHealthToNextWave", -1);
        SetField(rt, "_hugeWaveCountdown", 0);
        SetField(rt, "_battleSun", 5000);
        // Production frame order: LevelScene._Process syncs viewport targets/bounds, then advances.
        // Let two frames run at TimeScale 0 so the boundary reflects the settled Battle stage.
        await Frames(2);
        var entityRoot = Field<Node2D>(level, "_entityRoot") ?? throw new Exception("missing _entityRoot");
        var bowlingLayer = Field<Node2D>(level, "_bowlingNutLayer") ?? throw new Exception("missing _bowlingNutLayer");
        Log($"BOOT name={name} level={rt.Definition.Id} phase={rt.Phase} active={rt.WallnutBowlingActive} rows={rt.Plan.Rows} " +
            $"tick={rt.Tick} battleTick={rt.BattleTick} battleStart={rt.BattleStartTick} cards=[{string.Join(",", rt.BattleCards.Select(c => c.CardId))}]");
        return new Rig { Level = level, Runtime = rt, EntityRoot = entityRoot, BowlingLayer = bowlingLayer };
    }

    private BowlingNutState LaunchReal(Rig rig, int col, int row)
    {
        var rt = rig.Runtime;
        var slot = -1;
        for (var i = 0; i < rt.BattleCards.Count; i++)
            if (string.Equals(rt.BattleCards[i].CardId, "WALL_NUT", StringComparison.OrdinalIgnoreCase)) { slot = i; break; }
        if (slot < 0) throw new Exception("no WALL_NUT conveyor card");
        var selected = rt.SelectBattleCard(slot);
        var ok = selected && rt.TryPlantSelected(col, row);
        if (!ok || rt.BowlingNuts.Count == 0) throw new Exception($"real launch failed selected={selected} ok={ok} nuts={rt.BowlingNuts.Count}");
        var nut = rt.BowlingNuts[^1];
        Log($"LAUNCH col={col} row={row} slot={slot} x={N(nut.X)} y={N(nut.Y)} row={nut.Row} dir={nut.Direction} " +
            $"rate={nut.RateFps:F4} id={nut.Id} tick={rt.Tick} battleTick={rt.BattleTick}");
        return nut;
    }

    private async Task<Image?> Grab()
    {
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        var im = GetViewport().GetTexture()?.GetImage();
        if (im == null) return null;
        if (im.GetFormat() != Image.Format.Rgba8) im.Convert(Image.Format.Rgba8);
        return im;
    }

    private async Task Capture(string file, string note)
    {
        if (!_shots) return;
        if (DisplayServer.GetName().Equals("headless", StringComparison.OrdinalIgnoreCase)) { Log("SHOT_SKIPPED_HEADLESS " + file); return; }
        var im = await Grab();
        if (im == null) { Check("capture " + file, false, "GetImage returned null"); return; }
        var path = Path.Combine(_out, file);
        var err = im.SavePng(path);
        Log($"SHOT {file} err={err} {im.GetWidth()}x{im.GetHeight()} note={note}");
    }

    /// <summary>
    /// Empirically measure the on-screen pixels owned by the rolling nut (+ its shadow layer):
    /// grab the framebuffer with _bowlingNutLayer visible, hide that layer for two frames, grab
    /// again, diff in the physical window pixels and convert the dirty bbox back to logical screen.
    /// </summary>
    private async Task MeasureVisualBbox(Rig rig, string label, float rootScreenX, float rootScreenY, float visibleX, float scale)
    {
        if (DisplayServer.GetName().Equals("headless", StringComparison.OrdinalIgnoreCase)) return;
        var on = await Grab();
        if (on == null) { Check("bbox " + label, false, "on image null"); return; }
        var was = rig.BowlingLayer.Visible;
        rig.BowlingLayer.Visible = false;
        await Frames(2);
        var off = await Grab();
        rig.BowlingLayer.Visible = was;
        await Frames(2);
        if (off == null) { Check("bbox " + label, false, "off image null"); return; }
        var w = on.GetWidth(); var h = on.GetHeight();
        if (off.GetWidth() != w || off.GetHeight() != h) { Check("bbox " + label, false, "image size changed"); return; }
        var a = on.GetData(); var b = off.GetData();
        int minX = w, minY = h, maxX = -1, maxY = -1, count = 0;
        for (var y = 0; y < h; y++)
        {
            var row = y * w * 4;
            for (var x = 0; x < w; x++)
            {
                var i = row + x * 4;
                var dr = Math.Abs(a[i] - b[i]); var dg = Math.Abs(a[i + 1] - b[i + 1]); var db = Math.Abs(a[i + 2] - b[i + 2]); var da = Math.Abs(a[i + 3] - b[i + 3]);
                if (dr + dg + db + da < 24) continue;
                count++;
                if (x < minX) minX = x; if (x > maxX) maxX = x; if (y < minY) minY = y; if (y > maxY) maxY = y;
            }
        }
        if (count == 0) { Check("bbox " + label + " found nut pixels", false, "no framebuffer diff when _bowlingNutLayer hidden"); return; }
        var leftLogical = minX / scale; var rightLogical = (maxX + 1) / scale;
        var topLogical = minY / scale; var bottomLogical = (maxY + 1) / scale;
        var predLeft = rootScreenX + BodyLeftRel; var predRight = rootScreenX + BodyRightRel;
        Log($"BBOX {label} img={w}x{h} scale={scale:F4} pixels={count} " +
            $"physical=[{minX},{minY}..{maxX},{maxY}] logical=[{N(leftLogical)},{N(topLogical)}..{N(rightLogical)},{N(bottomLogical)}] " +
            $"predictedBodyX=[{N(predLeft)},{N(predRight)}] rootScreen=({N(rootScreenX)},{N(rootScreenY)}) visibleRight={N(visibleX)}");
        Check("bbox " + label + ": on-screen nut+shadow pixels lie inside the measured max roll envelope root+[-4.92,+93.21] (3 logical px tolerance)",
            leftLogical >= predLeft - 3f && rightLogical <= predRight + 3f,
            $"diff bbox=[{N(leftLogical)},{N(rightLogical)}] maxEnvelope=[{N(predLeft)},{N(predRight)}]");
        Check("bbox " + label + ": this rotation-frame bbox is narrower than the 98.12 px max envelope (a single pose spans ~60..91 px among integer frames)",
            rightLogical - leftLogical >= 40f && rightLogical - leftLogical <= BodyRightRel - BodyLeftRel + 3f,
            $"diff bboxWidth={N(rightLogical - leftLogical)} maxEnvelopeWidth={N(BodyRightRel - BodyLeftRel)}");
        Check("bbox " + label + ": the whole visible nut is inside the real visible width at this tick",
            rightLogical < visibleX && leftLogical > 0f, $"bboxRight={N(rightLogical)} visible={N(visibleX)}");
    }

    private async Task RunAsync()
    {
        try
        {
            await RunRoll();
            Log($"SUMMARY tag={_tag} expect={_expect} checks={_checks} failures={_failures}");
            GetTree().Quit(_failures == 0 && _checks > 0 ? 0 : 1);
        }
        catch (Exception ex)
        {
            Log("EXCEPTION " + ex);
            GetTree().Quit(2);
        }
    }

    private async Task RunRoll()
    {
        var rig = await Boot15("roll");
        try
        {
            var rt = rig.Runtime;
            var level = rig.Level;
            var viewport = level.GetViewport();
            var visible = viewport.GetVisibleRect().Size;
            var span = WidescreenLayout.VisibleSpanInContent(visible);
            var wide = visible.X > 801f;
            var rootPos = level.Position;
            var windowSize = GetWindow().Size;
            var scale = windowSize.X / visible.X;
            var entityRootX = rig.EntityRoot.Position.X;
            var stageOffsetX = rootPos.X + entityRootX;
            var visibleWorldRight = span.End.X - entityRootX;
            Log($"VIEW tag={_tag} visible={N(visible.X)}x{N(visible.Y)} window={windowSize.X}x{windowSize.Y} scale={scale:F4} " +
                $"root=({N(rootPos.X)},{N(rootPos.Y)}) span=[{N(span.Position.X)},{N(span.End.X)}] clip={level.ClipContents} wide={wide} " +
                $"entityRootX={N(entityRootX)} stageOffsetX={N(stageOffsetX)} visibleWorldRight={N(visibleWorldRight)} " +
                $"camera={N(rt.CameraX)} shift={N(rt.BoardShiftX)} phase={rt.Phase}");

            if (wide)
            {
                Check("16:9 real viewport: wide logical visible rect (>800 wide), 800x600 content root centered at O=(visible-800)/2, unclipped",
                    visible.X > 800.5f && Mathf.Abs(rootPos.X - (visible.X - 800f) * 0.5f) < 0.01f &&
                    Mathf.Abs(rootPos.Y) < 0.01f && !level.ClipContents,
                    $"visible={N(visible.X)}x{N(visible.Y)} rootX={N(rootPos.X)} clip={level.ClipContents}");
                Check("16:9 visible content span is [-O,800+O]; its right edge equals the real logical screen width (measured: [-133,933] at 1066)",
                    Mathf.Abs(span.Position.X + rootPos.X) < 0.01f && Mathf.Abs(span.End.X + rootPos.X - visible.X) < 0.01f,
                    $"span=[{N(span.Position.X)},{N(span.End.X)}] visibleWidth={N(visible.X)} rootX={N(rootPos.X)}");
                Check("16:9 window is a real 16:9 physical window (1280x720 or 1920x1080), physical/logical scale matches both axes",
                    ((windowSize.X == 1280 && windowSize.Y == 720) || (windowSize.X == 1920 && windowSize.Y == 1080)) &&
                    Mathf.Abs(scale - windowSize.X / visible.X) < 0.0001f && Mathf.Abs(scale - windowSize.Y / visible.Y) < 0.002f,
                    $"window={windowSize.X}x{windowSize.Y} visible={N(visible.X)}x{N(visible.Y)} scale={scale:F4}");
            }
            else
            {
                Check("4:3 real viewport: visible 800x600, root control at (0,0), clipped",
                    Mathf.Abs(visible.X - 800f) < 0.05f && Mathf.Abs(visible.Y - 600f) < 0.05f &&
                    Mathf.Abs(rootPos.X) < 0.05f && level.ClipContents,
                    $"visible={N(visible.X)}x{N(visible.Y)} rootX={N(rootPos.X)} clip={level.ClipContents}");
                Check("4:3 visible content span right edge is the original 800",
                    Mathf.Abs(span.End.X - 800f) < 0.05f, $"spanRight={N(span.End.X)}");
            }

            Check("shipped 1-5 reaches real Battle in wallnut_bowling mode with a WALL_NUT conveyor card",
                rt.Definition.Id == "1-5" && rt.Phase == LevelPhase.Battle && rt.WallnutBowlingActive &&
                rt.Plan.Rows == 5 && rt.BattleCards.Any(c => c.CardId == "WALL_NUT"),
                $"id={rt.Definition.Id} phase={rt.Phase} active={rt.WallnutBowlingActive} rows={rt.Plan.Rows}");
            Check("battle camera and board shift are settled at 0 (entity root at content-local X=0; visibleWorldRight == visible content right)",
                Mathf.Abs(entityRootX) < 0.001f && Mathf.Abs(rt.CameraX) < 0.001f && Mathf.Abs(rt.BoardShiftX) < 0.001f,
                $"entityRootX={N(entityRootX)} camera={N(rt.CameraX)} shift={N(rt.BoardShiftX)}");

            var boundary = RuntimeFloatProperty(rt, "BowlingDespawnRight", LegacyRight);
            var runtimeVisibleRight = RuntimeFloatProperty(rt, "BowlingVisibleWorldRight", float.NaN);
            var expectedBoundary = wide ? visibleWorldRight + NutRadius : LegacyRight;
            Log($"BOUNDARY tag={_tag} wide={wide} boundary={N(boundary)} expected={N(expectedBoundary)} legacy={N(LegacyRight)} " +
                $"visibleWorldRight={N(visibleWorldRight)} runtimeVisibleWorldRight={N(runtimeVisibleRight)} density=({N(rootPos.X + span.Position.X)},{N(rootPos.X + span.End.X)})");
            if (_expect == "legacy")
                Check("pre-fix contract: runtime despawn boundary is the hard-coded 800",
                    Mathf.Abs(boundary - LegacyRight) < 0.001f, $"boundary={N(boundary)}");
            else if (wide)
                Check("new wide contract: runtime despawn boundary == real visible world right (933 at 1066 logical) + measured nut radius 50 = 983", // dynamic detail below
                    Mathf.Abs(boundary - expectedBoundary) < 0.01f && Mathf.Abs(runtimeVisibleRight - visibleWorldRight) < 0.01f,
                    $"boundary={N(boundary)} expected={N(expectedBoundary)} runtimeVisibleRight={N(runtimeVisibleRight)}");
            else
                Check("4:3 keeps the original hard 800 despawn boundary",
                    Mathf.Abs(boundary - LegacyRight) < 0.001f &&
                    (float.IsNaN(runtimeVisibleRight) ? _expect == "legacy" : Mathf.Abs(runtimeVisibleRight - 800f) < 0.001f),
                    $"boundary={N(boundary)} runtimeVisibleWorldRight={N(runtimeVisibleRight)}");

            var sunBefore = rt.Sun; var coinsBefore = rt.CoinsCollected; var placedBefore = rt.PlantsPlaced;
            var nut = LaunchReal(rig, 0, 2);
            var launchX = nut.X;
            var rate = nut.RateFps;
            var launchTick = rt.Tick;
            var launchBattleTick = rt.BattleTick;
            Check("a real conveyor WALL_NUT launch adds exactly one rolling nut and consumes no other resource than the card",
                rt.BowlingNuts.Count == 1 && rt.BowlingNuts[0] == nut && rt.PlantsPlaced == placedBefore + 1 && rt.Sun == sunBefore,
                $"nuts={rt.BowlingNuts.Count} x={N(launchX)} row={nut.Row} rate={rate:F4} sun={rt.Sun} placed={rt.PlantsPlaced}");

            int step = 0, lastAliveTick = -1, lastAliveBattleTick = -1, removedStep = -1, removedBattleTick = -1;
            float lastAliveX = float.NaN, removedX = float.NaN;
            int firstOver800BattleTick = -1; float firstOver800X = float.NaN;
            var traceHash = 2166136261u;
            var done = new HashSet<string>();
            var awaitTickDrift = 0;
            var maxStep = 0f; var prevX = launchX;
            var fullyGoneTick = -1; var fullyGoneX = float.NaN; var exitBeginTick = -1; var exitBeginX = float.NaN;
            float exitBeginRootScreen = float.NaN; float fullyGoneLeftScreen = float.NaN;
            float over800RootScreen = float.NaN; float over800LeftScreen = float.NaN; float over800RightScreen = float.NaN;

            async Task StateShot(string key, float x, string note)
            {
                var bt = rt.BattleTick;
                await Frames(2);
                if (rt.BattleTick != bt) awaitTickDrift++;
                var player = PlayerOf(level, nut.Id);
                var actualNodeX = player?.Position.X ?? float.NaN;
                var screenRoot = stageOffsetX + x;
                await Capture($"{key}_bt{bt}_x{x:F2}.png", note);
                Log($"STATE {key} tick={rt.Tick} battleTick={bt} worldX={N(x)} animTime={nut.AnimTime:F4} playerNodeX={N(actualNodeX)} " +
                    $"rootScreenX={N(screenRoot)} bodyLeftScreen={N(screenRoot + BodyLeftRel)} bodyRightScreen={N(screenRoot + BodyRightRel)} " +
                    $"visibleWidth={N(visible.X)} fullyInside={screenRoot + BodyRightRel <= visible.X} fullyOutsideLeft={screenRoot + BodyLeftRel > visible.X}");
                return;
            }

            while (step < 1500)
            {
                step++;
                rt.Step();
                var x = nut.X;
                var delta = x - prevX; if (delta > maxStep) maxStep = delta; prevX = x;
                traceHash = (traceHash ^ BitConverter.SingleToUInt32Bits(x)) * 16777619u;
                if (!rt.BowlingNuts.Contains(nut))
                {
                    removedStep = step; removedX = x; removedBattleTick = rt.BattleTick; break;
                }
                lastAliveX = x; lastAliveTick = rt.Tick; lastAliveBattleTick = rt.BattleTick;
                var rootScreen = stageOffsetX + x;
                if (wide && firstOver800BattleTick < 0 && x > LegacyRight)
                {
                    firstOver800BattleTick = rt.BattleTick; firstOver800X = x;
                    over800RootScreen = rootScreen; over800LeftScreen = rootScreen + BodyLeftRel; over800RightScreen = rootScreen + BodyRightRel;
                    await StateShot($"old800_alive", x, $"first alive tick with nut.X>800 (old boundary would have removed it here): x={N(x)} screenRoot={N(rootScreen)}");
                    if (_bbox)
                        await MeasureVisualBbox(rig, "old800_alive", rootScreen, rootPos.Y + nut.Y - 3f, visible.X, scale);
                    continue;
                }
                if (wide && exitBeginTick < 0 && rootScreen + BodyRightRel >= visible.X)
                {
                    exitBeginTick = rt.BattleTick; exitBeginX = x; exitBeginRootScreen = rootScreen;
                    await StateShot("exit_begin", x, $"nut body right edge first touches the real screen right edge: bodyRight={N(rootScreen + BodyRightRel)} visible={N(visible.X)}");
                    continue;
                }
                if (wide && !done.Contains("exit_half") && rootScreen + BodyCenterRel >= visible.X)
                {
                    done.Add("exit_half");
                    await StateShot("exit_half", x, $"nut visual center passes the real screen right edge: center={N(rootScreen + BodyCenterRel)} visible={N(visible.X)}");
                    continue;
                }
                if (wide && fullyGoneTick < 0 && rootScreen + BodyLeftRel > visible.X)
                {
                    fullyGoneTick = rt.BattleTick; fullyGoneX = x; fullyGoneLeftScreen = rootScreen + BodyLeftRel;
                    await StateShot("fully_gone", x, $"nut body left edge is first fully beyond the real screen right edge: bodyLeft={N(rootScreen + BodyLeftRel)} visible={N(visible.X)}");
                    continue;
                }
                if (x > boundary - 4.0f)
                {
                    await StateShot("lastalive", x, $"nut still alive at x={N(x)} (<= boundary {N(boundary)}); next tick crosses the cull");
                    continue;
                }
            }
            await Frames(2);
            await Capture($"removed_bt{removedBattleTick}.png", $"first frame after the despawn tick: nut removed from runtime, nodes synced");
            var remaining = rt.BowlingNuts.Count;
            var endTick = rt.Tick;
            Log($"REMOVED tag={_tag} step={removedStep} tick={endTick} battleTick={removedBattleTick} x={N(removedX)} remainingNuts={remaining} " +
                $"lastAliveBattleTick={lastAliveBattleTick} lastAliveX={N(lastAliveX)} sun={rt.Sun} coins={rt.CoinsCollected} placed={rt.PlantsPlaced}");

            Check("real 100Hz ticks: nut is removed from BowlingNuts exactly on the tick its X first exceeds the effective boundary",
                removedStep > 0 && lastAliveBattleTick > 0 && removedBattleTick == lastAliveBattleTick + 1 &&
                lastAliveX <= boundary && removedX > boundary && removedX - boundary <= 4.0f && rt.BowlingNuts.Count == 0,
                $"lastAliveBT={lastAliveBattleTick} lastAliveX={N(lastAliveX)} boundary={N(boundary)} removedBT={removedBattleTick} removedX={N(removedX)} step={removedStep}");
            Check("the rolling nut was driven by real runtime.Step ticks (no synthetic teleport); per-tick step stayed in the measured range",
                step > 200 && maxStep > 2.0f && maxStep < 4.0f && awaitTickDrift == 0,
                $"steps={step} maxStep={maxStep:F3} awaitTickDrift={awaitTickDrift}");
            Check("no side effects on sun/score resources: sun, coins, placed count unchanged across the whole roll",
                rt.Sun == sunBefore && rt.CoinsCollected == coinsBefore && rt.PlantsPlaced == placedBefore + 1,
                $"sun {sunBefore}->{rt.Sun} coins {coinsBefore}->{rt.CoinsCollected} placed {placedBefore}->{rt.PlantsPlaced}");

            var lastAliveRootScreen = stageOffsetX + lastAliveX;
            var lastAliveLeftScreen = lastAliveRootScreen + BodyLeftRel;
            var lastAliveRightScreen = lastAliveRootScreen + BodyRightRel;
            Log($"SCREEN tag={_tag} lastAlive worldX={N(lastAliveX)} rootScreenX={N(lastAliveRootScreen)} bodyLeftScreen={N(lastAliveLeftScreen)} bodyRightScreen={N(lastAliveRightScreen)} visibleWidth={N(visible.X)} removedWorldX={N(removedX)}");

            if (wide && _expect == "legacy")
            {
                Check("PRE-FIX 16:9: last alive nut is fully inside the real screen (bodyRight < visible width); the next tick removes it at X>800",
                    lastAliveRightScreen < visible.X && lastAliveRightScreen > 0f && lastAliveX <= LegacyRight && removedX > LegacyRight && firstOver800BattleTick < 0,
                    $"lastAliveX={N(lastAliveX)} rootScreen={N(lastAliveRootScreen)} bodyRightScreen={N(lastAliveRightScreen)} visible={N(visible.X)} removedX={N(removedX)}");
                Check("PRE-FIX 16:9: the entire visible body (left to right) lies within [0, visible width] at the last alive tick",
                    lastAliveLeftScreen >= 0f && lastAliveRightScreen <= visible.X,
                    $"bodyScreen=[{N(lastAliveLeftScreen)},{N(lastAliveRightScreen)}] visible=[0,{N(visible.X)}]");
            }
            else if (wide)
            {
                Check("NEW 16:9: old rule gap is real - at the first tick X>800 the still-alive nut is fully on screen (old code would have culled it here)",
                    firstOver800BattleTick > 0 && firstOver800X > LegacyRight && over800RightScreen < visible.X && over800LeftScreen > 0f,
                    $"bt={firstOver800BattleTick} x={N(firstOver800X)} bodyScreen=[{N(over800LeftScreen)},{N(over800RightScreen)}] visible=[0,{N(visible.X)}]");
                Check("NEW 16:9: the nut first reaches the real screen right edge at the measured half-width exit (bodyRight ~ visible width)",
                    exitBeginTick > 0 && exitBeginRootScreen + BodyRightRel >= visible.X && exitBeginRootScreen + BodyRightRel < visible.X + 4.0f,
                    $"bt={exitBeginTick} x={N(exitBeginX)} bodyRight={N(exitBeginRootScreen + BodyRightRel)} visible={N(visible.X)}");
                Check("NEW 16:9: the whole nut (body left edge) is off-screen at the fully_gone tick, before removal",
                    fullyGoneTick > 0 && fullyGoneLeftScreen > visible.X && fullyGoneTick < removedBattleTick,
                    $"bt={fullyGoneTick} x={N(fullyGoneX)} bodyLeft={N(fullyGoneLeftScreen)} visible={N(visible.X)} removedBT={removedBattleTick}");
                Check("NEW 16:9: at the last alive tick the whole body is beyond the real visible right edge (disappears off-screen)",
                    lastAliveLeftScreen > visible.X && lastAliveLeftScreen - visible.X < 60f,
                    $"lastAliveX={N(lastAliveX)} bodyScreen=[{N(lastAliveLeftScreen)},{N(lastAliveRightScreen)}] visible=[0,{N(visible.X)}] leftMargin={N(lastAliveLeftScreen - visible.X)}");
                Check("NEW 16:9: removal X equals visible world right + radius within one tick overshoot (983.333..+4)",
                    lastAliveX > boundary - 4.02f && removedX > boundary && removedX <= boundary + 4.0f,
                    $"lastAliveX={N(lastAliveX)} boundary={N(boundary)} removedX={N(removedX)}");
            }
            else
            {
                Check("4:3: last alive X is at the original hard boundary and next tick removes at X>800 (old position behaviour kept)",
                    lastAliveX <= 800f && removedX > 800f && removedX - 800f <= 4.0f && Mathf.Abs(boundary - 800f) < 0.001f,
                    $"lastAliveX={N(lastAliveX)} removedX={N(removedX)} boundary={N(boundary)} step={removedStep}");
            }

            var measure = new Dictionary<string, object?>
            {
                ["tag"] = _tag, ["expect"] = _expect, ["wide"] = wide,
                ["visibleWidth"] = visible.X, ["visibleHeight"] = visible.Y, ["windowWidth"] = windowSize.X, ["windowHeight"] = windowSize.Y,
                ["scale"] = scale, ["rootX"] = rootPos.X, ["spanLeft"] = span.Position.X, ["spanRight"] = span.End.X,
                ["entityRootX"] = entityRootX, ["visibleWorldRight"] = visibleWorldRight,
                ["cameraX"] = rt.CameraX, ["boardShiftX"] = rt.BoardShiftX,
                ["boundary"] = boundary, ["runtimeVisibleWorldRight"] = runtimeVisibleRight,
                ["nutRadius"] = NutRadius, ["bodyLeftRel"] = BodyLeftRel, ["bodyRightRel"] = BodyRightRel,
                ["launchX"] = launchX, ["rate"] = rate, ["launchBattleTick"] = launchBattleTick, ["launchTick"] = launchTick,
                ["removedStep"] = removedStep, ["removedBattleTick"] = removedBattleTick, ["removedTick"] = endTick, ["endTick"] = endTick,
                ["lastAliveBattleTick"] = lastAliveBattleTick, ["lastAliveTick"] = lastAliveTick,
                ["lastAliveX"] = lastAliveX, ["removedX"] = removedX, ["maxStep"] = maxStep,
                ["lastAliveRootScreenX"] = lastAliveRootScreen, ["lastAliveBodyLeftScreenX"] = lastAliveLeftScreen,
                ["lastAliveBodyRightScreenX"] = lastAliveRightScreen,
                ["firstOver800BattleTick"] = firstOver800BattleTick, ["firstOver800X"] = firstOver800X,
                ["over800BodyLeftScreenX"] = over800LeftScreen, ["over800BodyRightScreenX"] = over800RightScreen,
                ["exitBeginBattleTick"] = exitBeginTick, ["exitBeginX"] = exitBeginX,
                ["fullyGoneBattleTick"] = fullyGoneTick, ["fullyGoneX"] = fullyGoneX,
                ["fullyGoneBodyLeftScreenX"] = fullyGoneLeftScreen,
                ["sunBefore"] = sunBefore, ["sunAfter"] = rt.Sun, ["coinsBefore"] = coinsBefore, ["coinsAfter"] = rt.CoinsCollected,
                ["placedBefore"] = placedBefore, ["plantsPlacedAfter"] = rt.PlantsPlaced,
                ["traceHash"] = traceHash.ToString("X8", CultureInfo.InvariantCulture), ["traceSteps"] = step,
            };
            Log("MEASURE " + JsonSerializer.Serialize(measure, new JsonSerializerOptions { NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals }));
        }
        finally
        {
            rig.Level.QueueFree();
            await Frames(3);
        }
    }

}
