using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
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
using PVZGodotZP.Presentation.Reanim;

namespace PVZGodotZP.Dev;

/// <summary>
/// r161 4-5 RAKE real-window probe (800x600 AND 1280x720 wide). Round8: stage0 rake is now
/// placed naturally by CutScene::PlaceLawnItems at StartLevelIntro (no reflection, no manual
/// PlaceRake call); the probe asserts that before any simulation and that 2702/2801 keep the
/// later-stage rake path. A second fresh RAKE=0 scene gives the placement baseline; a third
/// fresh RAKE=1 scene gives clean animation pixels. Pixel regions are mapped from content
/// coords through WidescreenLayout.ContentOffset (WsOffsetX) and the real viewport scale so
/// the same assertions work in 800x600 and 1280x720.
/// </summary>
public partial class R161RakeProbe : Node2D
{
    private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;
    private string _outDir = "work/r161-rake";
    private string _tag = "r161-rake";
    private uint _seed = 20261213u;
    private int _passed, _failed;

    private void Check(string name, bool ok, string detail = "")
    {
        if (ok) _passed++; else _failed++;
        GD.Print((ok ? "R161 PASS " : "R161 FAIL ") + name + (detail.Length > 0 ? " detail=" + detail : ""));
    }

    private async Task Frames(int n)
    {
        for (var i = 0; i < n; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    private async Task<string> Shot(string name)
    {
        await Frames(2);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        var img = GetViewport().GetTexture()?.GetImage();
        var path = Path.Combine(_outDir, _tag + "_" + name + ".png");
        var ok = img != null && img.SavePng(path) == Error.Ok && File.Exists(path);
        Check("capture " + name, ok, path);
        return ok ? path : string.Empty;
    }

    public override void _Ready()
    {
        foreach (var arg in OS.GetCmdlineUserArgs())
        {
            if (arg.StartsWith("--out=", StringComparison.Ordinal)) _outDir = arg[6..];
            else if (arg.StartsWith("--tag=", StringComparison.Ordinal)) _tag = arg[6..];
            else if (arg.StartsWith("--seed=", StringComparison.Ordinal)) _seed = uint.Parse(arg[7..], CultureInfo.InvariantCulture);
        }
        _outDir = Path.GetFullPath(_outDir);
        _ = RunAsync();
    }

    private string WriteProfile(string name, int rake)
    {
        var data = GameDataLoader.LoadEmbedded();
        var list = data.Plants.Select(p => p.Id).Distinct().ToList();
        if (!list.Contains("SHOVEL")) list.Add("SHOVEL");
        Directory.CreateDirectory(Path.Combine(_outDir, "profiles"));
        var path = Path.Combine(_outDir, "profiles", name + "_" + _tag + ".json");
        File.WriteAllText(path, JsonSerializer.Serialize(new Dictionary<string, object?>
        {
            ["Name"] = name, ["Language"] = "en", ["Level"] = 35, ["Unlocks"] = list,
            ["AdventureFinished"] = false, ["Purchases"] = 0,
            ["StorePurchases"] = rake > 0 ? new Dictionary<string, int> { ["RAKE"] = rake } : new Dictionary<string, int>(),
        }));
        return path;
    }

    private static int ReadPersistedRake(string path)
    {
        try
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(path));
            var root = doc.RootElement;
            var profile = root.TryGetProperty("Profiles", out var profiles) ? profiles.EnumerateArray().First() : root;
            if (!profile.TryGetProperty("StorePurchases", out var store)) return 0;
            return store.TryGetProperty("RAKE", out var rakeValue) ? rakeValue.GetInt32() : 0;
        }
        catch { return -1; }
    }

    private static bool Same(Color a, Color b) =>
        Math.Abs(a.R - b.R) < 0.0001f && Math.Abs(a.G - b.G) < 0.0001f &&
        Math.Abs(a.B - b.B) < 0.0001f && Math.Abs(a.A - b.A) < 0.0001f;

    private static (int Count, Rect2I Bounds) DiffRegion(string beforePath, string afterPath, Rect2I region)
    {
        var a = Image.LoadFromFile(beforePath);
        var b = Image.LoadFromFile(afterPath);
        if (a == null || b == null || a.GetWidth() != b.GetWidth() || a.GetHeight() != b.GetHeight())
            return (-1, default);
        var w = Math.Min(a.GetWidth(), region.End.X);
        var h = Math.Min(a.GetHeight(), region.End.Y);
        var minX = int.MaxValue; var minY = int.MaxValue; var maxX = -1; var maxY = -1; var count = 0;
        for (var y = Math.Max(0, region.Position.Y); y < h; y++)
        for (var x = Math.Max(0, region.Position.X); x < w; x++)
        {
            if (Same(a.GetPixel(x, y), b.GetPixel(x, y))) continue;
            count++;
            if (x < minX) minX = x; if (x > maxX) maxX = x;
            if (y < minY) minY = y; if (y > maxY) maxY = y;
        }
        return count == 0 || maxX < 0 ? (count, default) : (count, new Rect2I(minX, minY, maxX - minX + 1, maxY - minY + 1));
    }

    /// <summary>Count pixels that differ between placed and other AND belong to the placement
    /// footprint (before vs placed). Used on a fresh scene with no zombie near the rake, so
    /// the count is purely the REANIM_RAKE frames changing.</summary>
    private static int DiffOnPlacementMask(string beforePath, string placedPath, string otherPath, Rect2I region)
    {
        var a = Image.LoadFromFile(beforePath);
        var b = Image.LoadFromFile(placedPath);
        var c = Image.LoadFromFile(otherPath);
        if (a == null || b == null || c == null || a.GetWidth() != c.GetWidth() || a.GetHeight() != c.GetHeight()) return -1;
        var w = Math.Min(a.GetWidth(), region.End.X);
        var h = Math.Min(a.GetHeight(), region.End.Y);
        var count = 0;
        for (var y = Math.Max(0, region.Position.Y); y < h; y++)
        for (var x = Math.Max(0, region.Position.X); x < w; x++)
        {
            var pa = a.GetPixel(x, y); var pb = b.GetPixel(x, y); var pc = c.GetPixel(x, y);
            var mask = !Same(pa, pb);
            if (mask && !Same(pb, pc)) count++;
        }
        return count;
    }

    /// <summary>R5-P2: two frames are different when at least one pixel INSIDE the placement
    /// footprint differs between them. Comparing only the counts of covered pixels is a bad
    /// heuristic: HD resampling can produce exactly the same count for f20 and f40 even though
    /// the images (and the REANIM_RAKE frame) differ. This direct first-vs-second comparison on
    /// the mask is independent of how many pixels changed from the baseline.</summary>
    private static int MaskedPairDiff(string beforePath, string placedPath, string firstPath, string secondPath, Rect2I region)
    {
        var a = Image.LoadFromFile(beforePath);
        var b = Image.LoadFromFile(placedPath);
        var c = Image.LoadFromFile(firstPath);
        var d = Image.LoadFromFile(secondPath);
        if (a == null || b == null || c == null || d == null ||
            a.GetWidth() != d.GetWidth() || a.GetHeight() != d.GetHeight()) return -1;
        var w = Math.Min(a.GetWidth(), region.End.X);
        var h = Math.Min(a.GetHeight(), region.End.Y);
        var count = 0;
        for (var y = Math.Max(0, region.Position.Y); y < h; y++)
        for (var x = Math.Max(0, region.Position.X); x < w; x++)
        {
            if (Same(a.GetPixel(x, y), b.GetPixel(x, y))) continue; // placement footprint mask
            if (!Same(c.GetPixel(x, y), d.GetPixel(x, y))) count++;
        }
        return count;
    }

    /// <summary>Content-local rectangle → actual screenshot pixels. The real viewport is
    /// 800x600 at 4:3 and 1066.67x600 logical at 1280x720 wide; the board is shifted right by
    /// WsOffsetX in logical coords and the window texture is 1.2x (1280/1066.67). Review3
    /// R3-V4 failed because the old probe used the unmapped local rectangle as screenshot
    /// pixels. Width/height come from the actual viewport texture; offset from LevelScene.WsOffsetX.</summary>
    private static Rect2I PixelRegion(LevelScene scene, float originX, float originY)
    {
        var vp = scene.GetViewport();
        var visible = vp.GetVisibleRect().Size;
        var image = vp.GetTexture()?.GetImage();
        if (image == null || visible.X <= 0f || visible.Y <= 0f) return default;
        var kx = image.GetWidth() / visible.X;
        var ky = image.GetHeight() / visible.Y;
        var offset = (float)typeof(LevelScene).GetProperty("WsOffsetX", Flags)!.GetValue(scene)!;
        var region = new Rect2I(
            (int)Math.Floor((originX - 120f + offset) * kx),
            (int)Math.Floor((originY - 40f) * ky),
            (int)Math.Ceiling(240f * kx),
            (int)Math.Ceiling(190f * ky));
        return region.Intersection(new Rect2I(0, 0, image.GetWidth(), image.GetHeight()));
    }

    private static async Task DriveToBattle(LevelRuntime rt)
    {
        var guard = 0;
        while (rt.Phase != LevelPhase.Battle && guard++ < 200000)
        {
            if (rt.Phase == LevelPhase.Intro && rt.DaveDialogueActive) rt.AdvanceDaveDialogue();
            else rt.SeekTo(rt.TimelineTick + 1);
        }
    }

    private static Vector2 RakeOrigin(LevelRuntime rt, ScaryPotterRakeState rake) => new(
        BoardGeometry.GridToPixelX(rake.Column) + ScaryPotterRakeRules.RakeReanimXOffset,
        BoardGeometry.GridToPixelY(rake.Column, rake.Row, rt.Plan.Terrain));

    private async Task RunAsync()
    {
        LevelScene? scene = null;
        try
        {
            Directory.CreateDirectory(_outDir);
            Engine.TimeScale = 0.0; GetTree().Paused = false;
            var packed = GD.Load<PackedScene>("res://src/Scenes/LevelScene.tscn") ?? throw new Exception("LevelScene missing");

            // ================= main natural stage0 → trigger → timeline scene ==================
            var profilePath = WriteProfile("r161_rake", rake: 1);
            OS.SetEnvironment("PVZ_PROFILE_PATH", profilePath);
            scene = packed.Instantiate<LevelScene>();
            typeof(LevelScene).GetField("_levelId", Flags)!.SetValue(scene, "4-5");
            typeof(LevelScene).GetField("_seed", Flags)!.SetValue(scene, _seed);
            AddChild(scene); await Frames(3);
            var rt = (LevelRuntime)typeof(LevelScene).GetField("_runtime", Flags)!.GetValue(scene)!;
            Check("NATURAL stage0 intro: StartLevelIntro→PlaceLawnItems→PlaceRake already placed rake on 4-5 stage0 (charge 1→0, col5, row0..4, phase ATTRACTING=26, Anim0) before any sim step",
                rt.Phase == LevelPhase.Intro && rt.BattleTick == 0 && rt.ScaryPotterStage == 0 && rt.ScaryPotterPotCount == 15 &&
                rt.ScaryPotterRakes.Count == 1 && rt.ScaryPotterRakeCharges == 0 && rt.ScaryPotterRakeChargesUsed == 1 &&
                rt.ScaryPotterRakeChargesAtStart == 1 && rt.ScaryPotterRakes[0].Column == 5 &&
                rt.ScaryPotterRakes[0].Row is >= 0 and <= 4 && rt.ScaryPotterRakes[0].Phase == ScaryPotterRakePhase.Attracting &&
                rt.ScaryPotterRakes[0].Counter == 0 && rt.ScaryPotterRakes[0].AnimRate == 0f && rt.ScaryPotterRakes[0].AnimTime == 0f,
                $"phase={rt.Phase} tick={rt.BattleTick} stage={rt.ScaryPotterStage} pots={rt.ScaryPotterPotCount} rakes={rt.ScaryPotterRakes.Count} charges={rt.ScaryPotterRakeCharges} used={rt.ScaryPotterRakeChargesUsed} pos={(rt.ScaryPotterRakes.Count > 0 ? rt.ScaryPotterRakes[0].Column + "," + rt.ScaryPotterRakes[0].Row : "none")}");
            Check("profile RAKE charge persisted during intro (1→0) by SyncScaryPotterViews generic rake path",
                ReadPersistedRake(profilePath) == 0, "persisted=" + ReadPersistedRake(profilePath));

            await DriveToBattle(rt);
            Check("real 4-5 LevelScene Intro→Battle@9050 with 15 stage0 pots and the natural stage0 rake still alive (charges0, used1)",
                rt.Phase == LevelPhase.Battle && rt.BattleStartTick == 9050 && rt.ScaryPotterPotCount == 15 &&
                rt.ScaryPotterRakeCharges == 0 && rt.ScaryPotterRakeChargesUsed == 1 && rt.ScaryPotterRakes.Count == 1,
                $"phase={rt.Phase} start={rt.BattleStartTick} pots={rt.ScaryPotterPotCount} rakes={rt.ScaryPotterRakes.Count} charges={rt.ScaryPotterRakeCharges}");
            await Frames(2);
            var mainF0 = await Shot("rake_battle_f0");
            var rake = rt.ScaryPotterRakes[0];
            var origin = RakeOrigin(rt, rake);
            var region = PixelRegion(scene, origin.X, origin.Y);
            GD.Print($"R161 REGION tag={_tag} visible={GetViewport().GetVisibleRect().Size} img={GetViewport().GetTexture().GetImage().GetWidth()}x{GetViewport().GetTexture().GetImage().GetHeight()} origin={origin} region={region}");

            var players = (IList)typeof(LevelScene).GetField("_scaryPotterRakePlayers", Flags)!.GetValue(scene)!;
            var player = players.Count > 0 ? players[0] as ReanimPlayer : null;
            Check("view: live REANIM_RAKE player uses Rake/anim_all 8 frames, positioned at (GridToPixelX+20, GridToPixelY), z=row*10-1",
                player != null && player.Visible && player.CurrentAnimation?.Name == "anim_all" &&
                player.CurrentAnimation.FrameCount == 8 && player.ZIndex == RowBandZ.Grave(rake.Row) &&
                Math.Abs(player.Position.X - origin.X) < 0.01f && Math.Abs(player.Position.Y - origin.Y) < 0.01f,
                $"players={players.Count} visible={player?.Visible} anim={player?.CurrentAnimation?.Name}/{player?.CurrentAnimation?.FrameCount} " +
                $"pos={player?.Position} expected={origin} z={player?.ZIndex}");

            // Walk a real Z_01 into the rake row (no reflection PlaceRake anywhere in Round8).
            var spawnX = BoardGeometry.GridToPixelX(rake.Column) + 120f;
            var spawnY = BoardGeometry.GetZombiePosYBasedOnRow(spawnX, rake.Row, rt.Plan.Terrain);
            var handle = rt.Bridge.Spawn(new ActorSpawnRequest("Z_01", spawnX, spawnY, rake.Row, true, false,
                string.Empty, Array.Empty<string>()));
            Check("spawned Z_01 in rake row for a real walking trigger", handle.Id != 0 && rt.AliveEnemyZombieCount == 1,
                $"handle={handle.Id} x={spawnX} row={rake.Row} y={spawnY}");
            var walkSteps = 0;
            while (rake.Phase == ScaryPotterRakePhase.Attracting && walkSteps < 3000) { rt.Step(); walkSteps++; }
            var triggerTick = rt.BattleTick;
            Check("walking zombie overlaps Rake rect -> Tick sets rate20/counter200/TRIGGERED, AnimTime stays 0 on trigger tick, FOLEY_SWING",
                rake.Phase == ScaryPotterRakePhase.Triggered && rake.Counter == 200 && rake.AnimRate == 20f &&
                rake.AnimTime == 0f && rake.LastAnimTime == 0f && walkSteps > 0 && walkSteps < 3000 &&
                rt.Audio.CueLog.Contains("swing"),
                $"walkSteps={walkSteps} tick={triggerTick} counter={rake.Counter} animTime={rake.AnimTime:R}");
            await Shot("rake_triggered_f0");

            string shot20 = string.Empty, shot32 = string.Empty, shot33 = string.Empty, shot40 = string.Empty;
            var hitAt = -1; var deathAt = -1;
            for (var k = 1; k <= 200; k++)
            {
                rt.Step();
                if (k == 20)
                {
                    shot20 = await Shot("rake_triggered_f20");
                    Check("after20: AnimTime 0.5 (rate20/frames8), counter 180, zombie still alive",
                        Math.Abs(rake.AnimTime - 0.5f) < 0.0001f && rake.Counter == 180 && rt.AliveEnemyZombieCount == 1,
                        $"anim={rake.AnimTime:R} counter={rake.Counter}");
                }
                if (k == 32)
                {
                    var alive32 = rt.Bridge is IActorCombatBridge c32 &&
                        c32.SnapshotActors().Any(s => s.Handle == handle.Id && s.IsAlive);
                    shot32 = await Shot("rake_triggered_f32");
                    Check("tick32: ShouldTriggerTimedEvent(0.8) still false; counter168, zombie alive, AnimTime~0.7999998",
                        alive32 && rake.Counter == 168 && !ScaryPotterRakeRules.ShouldTriggerTimedEvent(rake, 0.8f) &&
                        Math.Abs(rake.AnimTime - 0.7999998f) < 0.000001f,
                        $"counter={rake.Counter} alive={alive32} anim={rake.AnimTime:R} last={rake.LastAnimTime:R}");
                }
                if (k == 33)
                {
                    var alive33 = rt.Bridge is IActorCombatBridge c33 &&
                        c33.SnapshotActors().Any(s => s.Handle == handle.Id && s.IsAlive);
                    shot33 = await Shot("rake_triggered_f33_hit");
                    Check("tick33 = source ShouldTrigger event: TakeDamage1800 kills Z_01, counter lands167, anim 0.82499975",
                        !alive33 && rake.Counter == 167 && rake.LastAnimTime <= 0.8f && rake.AnimTime > 0.8f &&
                        Math.Abs(rake.AnimTime - 0.82499975f) < 0.000001f && rake.IsAlive && rt.AliveEnemyZombieCount == 0 &&
                        rt.Audio.CueLog.Contains("bonk"),
                        $"counter={rake.Counter} alive={alive33} anim={rake.AnimTime:R} last={rake.LastAnimTime:R}");
                    hitAt = k;
                }
                if (k == 40)
                {
                    shot40 = await Shot("rake_triggered_f40_hold");
                    Check("tick40: AnimTime≈1.0 (PLAY_ONCE_AND_HOLD), counter160, rake still alive",
                        rake.AnimTime >= 0.999f && rake.Counter == 160 && rake.IsAlive,
                        $"anim={rake.AnimTime:R} counter={rake.Counter}");
                }
                if (k == 199)
                    Check("tick199: counter 1, rake still alive", rake.Counter == 1 && rake.IsAlive && rt.ScaryPotterRakes.Count == 1,
                        $"counter={rake.Counter} alive={rake.IsAlive}");
                if (k >= 33 && hitAt < 0 && rake.Counter < 167) hitAt = -2;
                if (!rake.IsAlive) { deathAt = k; break; }
            }
            await Shot("rake_gone");
            Check("timeline: single hit at tick33 (counter167), death at tick200 (counter0); removed from live rakes; stage still0 pots15",
                hitAt == 33 && deathAt == 200 && !rake.IsAlive && rake.Counter == 0 && rt.ScaryPotterRakes.Count == 0 &&
                rt.ScaryPotterStage == 0 && rt.ScaryPotterPotCount == 15,
                $"hitAt={hitAt} deathAt={deathAt} counter={rake.Counter} rakes={rt.ScaryPotterRakes.Count}");
            var hiddenAfter = players.Count > 0 && players[0] is ReanimPlayer rp && !rp.Visible;
            Check("view: dead rake's REANIM_RAKE player is hidden again", hiddenAfter,
                $"visible={(players.Count > 0 && players[0] is ReanimPlayer rp2 ? rp2.Visible : false)}");
            scene.QueueFree(); await Frames(3); scene = null;

            // ================= baseline RAKE=0 scene (placement pixel baseline) ==============
            OS.SetEnvironment("PVZ_PROFILE_PATH", WriteProfile("r161_baseline_norake", rake: 0));
            scene = packed.Instantiate<LevelScene>();
            typeof(LevelScene).GetField("_levelId", Flags)!.SetValue(scene, "4-5");
            typeof(LevelScene).GetField("_seed", Flags)!.SetValue(scene, _seed);
            AddChild(scene); await Frames(3);
            rt = (LevelRuntime)typeof(LevelScene).GetField("_runtime", Flags)!.GetValue(scene)!;
            await DriveToBattle(rt); await Frames(2);
            var baselineF0 = await Shot("rake_norake_battle_f0");
            Check("baseline scene RAKE=0: no rake, no charges consumed, Battle@9050 15 pots",
                rt.ScaryPotterRakes.Count == 0 && rt.ScaryPotterRakeCharges == 0 && rt.ScaryPotterRakeChargesUsed == 0 &&
                rt.Phase == LevelPhase.Battle && rt.ScaryPotterPotCount == 15,
                $"rakes={rt.ScaryPotterRakes.Count} used={rt.ScaryPotterRakeChargesUsed} pots={rt.ScaryPotterPotCount}");
            var dPlace = string.IsNullOrEmpty(mainF0) || string.IsNullOrEmpty(baselineF0)
                ? (-1, default) : DiffRegion(baselineF0, mainF0, region);
            Check("pixels: natural stage0 rake scene vs RAKE=0 baseline in same mapped region changes >100 px (mapped content→screenshot, works 4:3 & 16:9)",
                dPlace.Item1 > 100, $"changedPixels={dPlace.Item1} bbox={dPlace.Item2} region={region}");
            GD.Print($"R161 PLACEMENT PIXELS tag={_tag} region={region} changed={dPlace.Item1} bbox={dPlace.Item2} baseline={baselineF0} main={mainF0}");
            scene.QueueFree(); await Frames(3); scene = null;

            // ================= clean animation evidence: fresh RAKE=1 scene ================
            // After the trigger tick the Z_01 is moved far right; the rake continues animating
            // but its 0.8s RakeFindZombie sees no target (this part only measures the frames).
            OS.SetEnvironment("PVZ_PROFILE_PATH", WriteProfile("r161_rake_anim", rake: 1));
            scene = packed.Instantiate<LevelScene>();
            typeof(LevelScene).GetField("_levelId", Flags)!.SetValue(scene, "4-5");
            typeof(LevelScene).GetField("_seed", Flags)!.SetValue(scene, _seed);
            AddChild(scene); await Frames(3);
            rt = (LevelRuntime)typeof(LevelScene).GetField("_runtime", Flags)!.GetValue(scene)!;
            await DriveToBattle(rt); await Frames(2);
            rt = (LevelRuntime)typeof(LevelScene).GetField("_runtime", Flags)!.GetValue(scene)!;
            var rake2 = rt.ScaryPotterRakes.Single();
            var origin2 = RakeOrigin(rt, rake2);
            var region2 = PixelRegion(scene, origin2.X, origin2.Y);
            var animF0 = await Shot("rake_anim_f0");
            var maskPlace = DiffRegion(baselineF0, animF0, region2);
            var handle2 = rt.Bridge.Spawn(new ActorSpawnRequest("Z_01", BoardGeometry.GridToPixelX(rake2.Column) + 120f,
                BoardGeometry.GetZombiePosYBasedOnRow(BoardGeometry.GridToPixelX(rake2.Column) + 120f, rake2.Row, rt.Plan.Terrain),
                rake2.Row, true, false, string.Empty, Array.Empty<string>()));
            var guard = 0;
            while (rake2.Phase == ScaryPotterRakePhase.Attracting && guard++ < 3000) { rt.Step(); }
            var trigger2 = rake2.Phase == ScaryPotterRakePhase.Triggered;
            var moved = false;
            if (trigger2 && rt.Bridge is ActorSceneBridge realBridge) moved = realBridge.TryGetActorState(handle2.Id) is { } zs && (zs.X = 760f) >= 0f;
            Check("clean animation pass: fresh natural RAKE=1 scene triggered rake, Z_01 moved to x=760 out of the pixel region",
                trigger2 && rake2.Counter == 200 && moved && rake2.AnimTime == 0f, $"triggered={trigger2} moved={moved} counter={rake2.Counter}");
            var animStep0 = await Shot("rake_anim_step0");
            rt.Step(); // k=1
            var animF1 = await Shot("rake_anim_f1");
            for (var k = 2; k <= 20; k++) rt.Step();
            var animF20 = await Shot("rake_anim_f20");
            for (var k = 21; k <= 32; k++) rt.Step();
            var animF32 = await Shot("rake_anim_f32");
            rt.Step(); // k=33 no zombie in rect -> no hit; anim at event frame
            var animF33 = await Shot("rake_anim_f33");
            for (var k = 34; k <= 40; k++) rt.Step();
            var animF40 = await Shot("rake_anim_f40");
            var m1 = DiffOnPlacementMask(baselineF0, animF0, animF1, region2);
            var m20 = DiffOnPlacementMask(baselineF0, animF0, animF20, region2);
            var m32 = DiffOnPlacementMask(baselineF0, animF0, animF32, region2);
            var m33 = DiffOnPlacementMask(baselineF0, animF0, animF33, region2);
            var m40 = DiffOnPlacementMask(baselineF0, animF0, animF40, region2);
            // R5-P2: direct frame-vs-frame pixel inequality INSIDE the placement footprint
            // (not "changed-pixel counts happen to be different"). HD seed424243 had f20==f40
            // counts (1245) while the frames actually differ; these pair counts must be >0.
            var p0to1 = MaskedPairDiff(baselineF0, animF0, animF0, animF1, region2);
            var p1to20 = MaskedPairDiff(baselineF0, animF0, animF1, animF20, region2);
            var p20to32 = MaskedPairDiff(baselineF0, animF0, animF20, animF32, region2);
            var p32to33 = MaskedPairDiff(baselineF0, animF0, animF32, animF33, region2);
            var p33to40 = MaskedPairDiff(baselineF0, animF0, animF33, animF40, region2);
            var p20to40 = MaskedPairDiff(baselineF0, animF0, animF20, animF40, region2);
            Check("clean pixels: on the placement-footprint mask, fresh-scene REANIM_RAKE frames are pairwise inequivalent f0≠f1≠f20≠f32≠f33≠f40 (incl. f20≠f40; HD-safe)",
                maskPlace.Item1 > 100 && m1 > 0 && m20 > 0 && m32 > 0 && m33 > 0 && m40 > 0 &&
                p0to1 > 0 && p1to20 > 0 && p20to32 > 0 && p32to33 > 0 && p33to40 > 0 && p20to40 > 0,
                $"maskPlace={maskPlace.Item1} bbox={maskPlace.Item2} maskedVsF0 f1={m1} f20={m20} f32={m32} f33={m33} f40={m40}; " +
                $"maskedPairDiff f0→1={p0to1} 1→20={p1to20} 20→32={p20to32} 32→33={p32to33} 33→40={p33to40} 20→40={p20to40}");
            Check("clean animation pass: after moving the zombie away the 0.8s event causes no hit (counter 200-40=160, anim≈1)",
                rake2.Counter == 160 && Math.Abs(rake2.AnimTime - 1f) < 0.0001f && rt.AliveEnemyZombieCount == 1 && rake2.IsAlive,
                $"counter={rake2.Counter} anim={rake2.AnimTime:R} enemies={rt.AliveEnemyZombieCount}");
            GD.Print($"R161 ANIM PIXELS tag={_tag} region={region2} mask={maskPlace.Item1} f1={m1} f20={m20} f32={m32} f33={m33} f40={m40}");
        }
        catch (Exception ex)
        {
            Check("probe no exception", false, ex.ToString());
        }
        finally
        {
            try { scene?.QueueFree(); } catch { }
            GD.Print($"R161 RAKE SUMMARY tag={_tag} pass={_passed} fail={_failed} seed={_seed}");
            await Frames(2);
            GetTree().Quit(_failed == 0 ? 0 : 1);
        }
    }
}
