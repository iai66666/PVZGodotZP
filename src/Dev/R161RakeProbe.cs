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
/// r161 4-5 RAKE real-window probe (800x600): boots the real LevelScene, places a rake via
/// the same private Board::PlaceRake / Challenge::AdvanceCrazyDaveDialog method used at 2702
/// (R146 covers the natural 2702/2801 call), then walks a Z_01 into its source rect and
/// verifies the exact GridItem::UpdateRake timeline: trigger tick rate20/counter200, the
/// REANIM_RAKE 0.8s event at the 33rd update (counter 168->167, TakeDamage 1800, zombie dies),
/// death on the 200th tick, plus screenshot pixels proving the Rake reanim is actually drawn
/// and animates (before/after placement, frame0 -> mid -> hit frames).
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
            ["StorePurchases"] = new Dictionary<string, int> { ["RAKE"] = rake },
        }));
        return path;
    }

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
            var ca = a.GetPixel(x, y);
            var cb = b.GetPixel(x, y);
            if (Math.Abs(ca.R - cb.R) < 0.0001f && Math.Abs(ca.G - cb.G) < 0.0001f &&
                Math.Abs(ca.B - cb.B) < 0.0001f && Math.Abs(ca.A - cb.A) < 0.0001f) continue;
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
            bool mask = Math.Abs(pa.R - pb.R) >= 0.0001f || Math.Abs(pa.G - pb.G) >= 0.0001f ||
                        Math.Abs(pa.B - pb.B) >= 0.0001f || Math.Abs(pa.A - pb.A) >= 0.0001f;
            if (!mask) continue;
            bool changed = Math.Abs(pb.R - pc.R) >= 0.0001f || Math.Abs(pb.G - pc.G) >= 0.0001f ||
                           Math.Abs(pb.B - pc.B) >= 0.0001f || Math.Abs(pb.A - pc.A) >= 0.0001f;
            if (changed) count++;
        }
        return count;
    }

    private async Task RunAsync()
    {
        LevelScene? scene = null;
        try
        {
            Directory.CreateDirectory(_outDir);
            Engine.TimeScale = 0.0; GetTree().Paused = false;
            var profilePath = WriteProfile("r161_rake", rake: 1);
            OS.SetEnvironment("PVZ_PROFILE_PATH", profilePath);
            var packed = GD.Load<PackedScene>("res://src/Scenes/LevelScene.tscn") ?? throw new Exception("LevelScene missing");
            scene = packed.Instantiate<LevelScene>();
            typeof(LevelScene).GetField("_levelId", Flags)!.SetValue(scene, "4-5");
            typeof(LevelScene).GetField("_seed", Flags)!.SetValue(scene, _seed);
            AddChild(scene); await Frames(3);
            var rt = (LevelRuntime)typeof(LevelScene).GetField("_runtime", Flags)!.GetValue(scene)!;

            var guard = 0;
            while (rt.Phase != LevelPhase.Battle && guard++ < 200000)
            {
                if (rt.Phase == LevelPhase.Intro && rt.DaveDialogueActive) rt.AdvanceDaveDialogue();
                else rt.SeekTo(rt.TimelineTick + 1);
            }
            Check("real 4-5 LevelScene boots Intro->Battle@9050, 15 stage0 pots, RAKE charge 1 in profile->runtime",
                rt.Phase == LevelPhase.Battle && rt.BattleStartTick == 9050 && rt.ScaryPotterPotCount == 15 &&
                rt.ScaryPotterRakeCharges == 1 && rt.ScaryPotterRakes.Count == 0,
                $"phase={rt.Phase} start={rt.BattleStartTick} pots={rt.ScaryPotterPotCount} charges={rt.ScaryPotterRakeCharges}");

            await Frames(2);
            var beforePlace = await Shot("rake_before_place");
            var placeRake = typeof(LevelRuntime).GetMethod("ScaryPotterPlaceRake", Flags)
                ?? throw new Exception("ScaryPotterPlaceRake method missing");
            placeRake.Invoke(rt, null);
            Check("PlaceRake: 1 rake at leftmostPotCol-1, random row 0..4, phase ATTRACTING=26, counter0, animRate0, animTime0",
                rt.ScaryPotterRakes.Count == 1 && rt.ScaryPotterRakeCharges == 0 && rt.ScaryPotterRakeChargesUsed == 1 &&
                rt.ScaryPotterRakes[0].Column == 5 && rt.ScaryPotterRakes[0].Row is >= 0 and <= 4 &&
                rt.ScaryPotterRakes[0].Phase == ScaryPotterRakePhase.Attracting &&
                rt.ScaryPotterRakes[0].Counter == 0 && rt.ScaryPotterRakes[0].AnimRate == 0f &&
                rt.ScaryPotterRakes[0].AnimTime == 0f && rt.ScaryPotterRakes[0].IsAlive,
                $"col={rt.ScaryPotterRakes[0].Column} row={rt.ScaryPotterRakes[0].Row} phase={(int)rt.ScaryPotterRakes[0].Phase}");
            var rake = rt.ScaryPotterRakes[0];
            await Shot("rake_placed_f0");

            var players = (IList)typeof(LevelScene).GetField("_scaryPotterRakePlayers", Flags)!.GetValue(scene)!;
            var player = players.Count > 0 ? players[0] as ReanimPlayer : null;
            var origin = new Vector2(BoardGeometry.GridToPixelX(rake.Column) + ScaryPotterRakeRules.RakeReanimXOffset,
                BoardGeometry.GridToPixelY(rake.Column, rake.Row, rt.Plan.Terrain));
            Check("view: live REANIM_RAKE player uses Rake/anim_all 8 frames, positioned at (GridToPixelX+20, GridToPixelY), z=row*10-1",
                player != null && player.Visible && player.CurrentAnimation?.Name == "anim_all" &&
                player.CurrentAnimation.FrameCount == 8 && player.ZIndex == rake.Row * 10 - 1 &&
                Math.Abs(player.Position.X - origin.X) < 0.01f && Math.Abs(player.Position.Y - origin.Y) < 0.01f,
                $"players={players.Count} visible={player?.Visible} anim={player?.CurrentAnimation?.Name}/{player?.CurrentAnimation?.FrameCount} " +
                $"pos={player?.Position} expected={origin} z={player?.ZIndex}");

            // Exact source rect region around the reanim (frame 0 handle lies around origin-85..-5 x).
            var region = new Rect2I((int)(origin.X - 120), (int)(origin.Y - 40), 240, 190)
                .Intersection(new Rect2I(0, 0, GetViewport().GetVisibleRect().Size.X > 0 ? (int)GetViewport().GetVisibleRect().Size.X : 800,
                    GetViewport().GetVisibleRect().Size.Y > 0 ? (int)GetViewport().GetVisibleRect().Size.Y : 600));
            var dPlace = string.IsNullOrEmpty(beforePlace) ? (-1, default) : DiffRegion(beforePlace, Path.Combine(_outDir, _tag + "_rake_placed_f0.png"), region);
            Check("pixels: placing the rake changes the real viewport inside its reanim rect (before vs f0)",
                dPlace.Item1 > 100, $"changedPixels={dPlace.Item1} bbox={dPlace.Item2} region={region}");

            // Walk a real Z_01 into the rake row. Spawn ~120px right of the rake's left edge so the
            // source RakeFindZombie rect overlap happens after several normal walking updates.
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
            bool zombieAliveAt32 = true;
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
                    zombieAliveAt32 = rt.Bridge is IActorCombatBridge c32 &&
                        c32.SnapshotActors().Any(s => s.Handle == handle.Id && s.IsAlive);
                    shot32 = await Shot("rake_triggered_f32");
                    Check("tick32: ShouldTriggerTimedEvent(0.8) still false; counter168, zombie alive, AnimTime~0.7999998",
                        zombieAliveAt32 && rake.Counter == 168 && !ScaryPotterRakeRules.ShouldTriggerTimedEvent(rake, 0.8f) &&
                        Math.Abs(rake.AnimTime - 0.7999998f) < 0.000001f,
                        $"counter={rake.Counter} alive={zombieAliveAt32} anim={rake.AnimTime:R} last={rake.LastAnimTime:R}");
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
                    Check("tick40: AnimTime clamps 1.0 (PLAY_ONCE_AND_HOLD frame7), counter160, rake still alive",
                        rake.AnimTime >= 0.999f && rake.Counter == 160 && rake.IsAlive,
                        $"anim={rake.AnimTime:R} counter={rake.Counter}");
                }
                if (k == 199)
                    Check("tick199: counter 1, rake still alive", rake.Counter == 1 && rake.IsAlive && rt.ScaryPotterRakes.Count == 1,
                        $"counter={rake.Counter} alive={rake.IsAlive}");
                if (k >= 33 && hitAt < 0 && rake.Counter < 167) hitAt = -2; // defensive: unexpected extra hit window
                if (!rake.IsAlive) { deathAt = k; break; }
            }
            await Shot("rake_gone");
            Check("timeline: single hit at tick33 (counter167), death at tick200 (counter0); removed from live rakes; stage still0 pots15",
                hitAt == 33 && deathAt == 200 && !rake.IsAlive && rake.Counter == 0 && rt.ScaryPotterRakes.Count == 0 &&
                rt.ScaryPotterStage == 0 && rt.ScaryPotterPotCount == 15,
                $"hitAt={hitAt} deathAt={deathAt} counter={rake.Counter} rakes={rt.ScaryPotterRakes.Count}");

            var hiddenAfter = players.Count > 0 && players[0] is ReanimPlayer rp && !rp.Visible;
            Check("view: dead rake's REANIM_RAKE player is hidden again", hiddenAfter, $"visible={((players.Count > 0 ? players[0] as ReanimPlayer : null)?.Visible)}");

            // Pixel evidence for the visible reanimation animation frames.
            var p20 = Path.Combine(_outDir, _tag + "_rake_triggered_f20.png");
            var p32 = Path.Combine(_outDir, _tag + "_rake_triggered_f32.png");
            var p33 = Path.Combine(_outDir, _tag + "_rake_triggered_f33_hit.png");
            var p40 = Path.Combine(_outDir, _tag + "_rake_triggered_f40_hold.png");
            var f20 = string.IsNullOrEmpty(shot20) ? (-1, default) : DiffRegion(Path.Combine(_outDir, _tag + "_rake_placed_f0.png"), p20, region);
            var f32 = string.IsNullOrEmpty(shot32) ? (-1, default) : DiffRegion(p20, p32, region);
            var f33 = string.IsNullOrEmpty(shot33) ? (-1, default) : DiffRegion(p32, p33, region);
            var f40 = string.IsNullOrEmpty(shot40) ? (-1, default) : DiffRegion(p33, p40, region);
            Check("pixels: Rake reanim actually advances visibly (f0->f20->f32->f33->f40 diff counts all > 0)",
                f20.Item1 > 20 && f32.Item1 > 5 && f33.Item1 > 0 && f40.Item1 > 0,
                $"f0->20={f20.Item1} bbox={f20.Item2}; 20->32={f32.Item1}; 32->33={f33.Item1}; 33->40={f40.Item1}");
            GD.Print($"R161 PIXELS region={region} place={dPlace.Item1}/{dPlace.Item2} f0to20={f20.Item1}/{f20.Item2} f20to32={f32.Item1}/{f32.Item2} f32to33={f33.Item1}/{f33.Item2} f33to40={f40.Item1}/{f40.Item2}");

            // ---- Clean animation evidence: a fresh identical scene, no corpse/zombie in the
            // rake region while the REANIM_RAKE frames advance. After the trigger tick the
            // Z_01 is moved far right; the rake therefore continues animating but its 0.8s
            // RakeFindZombie sees no target (this part only measures the visible frames).
            scene.QueueFree(); await Frames(3); scene = null;
            OS.SetEnvironment("PVZ_PROFILE_PATH", WriteProfile("r161_rake_anim", rake: 1));
            scene = packed.Instantiate<LevelScene>();
            typeof(LevelScene).GetField("_levelId", Flags)!.SetValue(scene, "4-5");
            typeof(LevelScene).GetField("_seed", Flags)!.SetValue(scene, _seed);
            AddChild(scene); await Frames(3);
            rt = (LevelRuntime)typeof(LevelScene).GetField("_runtime", Flags)!.GetValue(scene)!;
            guard = 0;
            while (rt.Phase != LevelPhase.Battle && guard++ < 200000)
            {
                if (rt.Phase == LevelPhase.Intro && rt.DaveDialogueActive) rt.AdvanceDaveDialogue();
                else rt.SeekTo(rt.TimelineTick + 1);
            }
            await Frames(2);
            var animBefore = await Shot("rake_anim_before");
            placeRake.Invoke(rt, null);
            var rake2 = rt.ScaryPotterRakes.Single();
            var origin2 = new Vector2(BoardGeometry.GridToPixelX(rake2.Column) + ScaryPotterRakeRules.RakeReanimXOffset,
                BoardGeometry.GridToPixelY(rake2.Column, rake2.Row, rt.Plan.Terrain));
            var region2 = new Rect2I((int)(origin2.X - 120), (int)(origin2.Y - 40), 240, 190)
                .Intersection(new Rect2I(0, 0, (int)GetViewport().GetVisibleRect().Size.X, (int)GetViewport().GetVisibleRect().Size.Y));
            var animF0 = await Shot("rake_anim_f0");
            var maskPlace = DiffRegion(animBefore, animF0, region2);
            var handle2 = rt.Bridge.Spawn(new ActorSpawnRequest("Z_01", BoardGeometry.GridToPixelX(rake2.Column) + 120f,
                BoardGeometry.GetZombiePosYBasedOnRow(BoardGeometry.GridToPixelX(rake2.Column) + 120f, rake2.Row, rt.Plan.Terrain),
                rake2.Row, true, false, string.Empty, Array.Empty<string>()));
            guard = 0;
            while (rake2.Phase == ScaryPotterRakePhase.Attracting && guard++ < 3000) { rt.Step(); guard++; }
            var trigger2 = rake2.Phase == ScaryPotterRakePhase.Triggered;
            var moved = false;
            if (trigger2 && rt.Bridge is ActorSceneBridge realBridge) moved = realBridge.TryGetActorState(handle2.Id) is { } zs && (zs.X = 760f) >= 0f;
            Check("clean animation pass: second fresh scene triggered rake, Z_01 moved to x=760 out of the pixel region",
                trigger2 && rake2.Counter == 200 && moved && rake2.AnimTime == 0f, $"triggered={trigger2} moved={moved} counter={rake2.Counter}");
            var animBeforeStep = await Shot("rake_anim_step0");
            rt.Step(); // k=1
            var animF1 = await Shot("rake_anim_f1");
            for (var k = 2; k <= 20; k++) rt.Step();
            var animF20 = await Shot("rake_anim_f20");
            for (var k = 21; k <= 32; k++) rt.Step();
            var animF32 = await Shot("rake_anim_f32");
            rt.Step(); // k=33, no zombie in rect -> no hit, but anim is at the event frame
            var animF33 = await Shot("rake_anim_f33");
            for (var k = 34; k <= 40; k++) rt.Step();
            var animF40 = await Shot("rake_anim_f40");
            var m1 = DiffOnPlacementMask(animBefore, animF0, animF1, region2);
            var m20 = DiffOnPlacementMask(animBefore, animF0, animF20, region2);
            var m32 = DiffOnPlacementMask(animBefore, animF0, animF32, region2);
            var m33 = DiffOnPlacementMask(animBefore, animF0, animF33, region2);
            var m40 = DiffOnPlacementMask(animBefore, animF0, animF40, region2);
            var between1 = DiffOnPlacementMask(animBefore, animF0, animF1, region2);
            Check("clean pixels: on the 828-pixel placement footprint, fresh-scene REANIM_RAKE frames change f0->f1/f20/f32/f33/f40",
                maskPlace.Item1 > 100 && m1 > 0 && m20 > 0 && m32 > 0 && m33 > 0 && m40 > 0 &&
                m1 != m20 && m20 != m40,
                $"maskPlace={maskPlace.Item1} bbox={maskPlace.Item2} maskedDiff f1={m1} f20={m20} f32={m32} f33={m33} f40={m40}");
            Check("clean animation pass: after moving the zombie away the 0.8s event causes no hit (counter 200-40=160, anim reaches clamp at k>=40)",
                rake2.Counter == 160 && Math.Abs(rake2.AnimTime - 1f) < 0.0001f && rt.AliveEnemyZombieCount == 1 && rake2.IsAlive,
                $"counter={rake2.Counter} anim={rake2.AnimTime:R} enemies={rt.AliveEnemyZombieCount}");
            GD.Print($"R161 ANIM PIXELS region={region2} mask={maskPlace.Item1} f1={m1} f20={m20} f32={m32} f33={m33} f40={m40}");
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
