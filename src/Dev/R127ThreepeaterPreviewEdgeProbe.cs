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
using PVZGodotZP.Presentation.Actors;
using PVZGodotZP.Presentation.Reanim;
using PVZGodotZP.Simulation;

namespace PVZGodotZP.Dev;

/// <summary>
/// r127 real-window (non-headless) probe: Threepeater cursor ghost + planting preview
/// attachment layers and the port-only edge-lane compensation. Drives the real 3-3 / 3-9
/// LevelScene / LevelRuntime / ActorSceneBridge / Actor / ReanimPlayer with Engine.TimeScale=0
/// and explicit LevelRuntime.Step() (plus reflection only for read-only fields and the
/// private preview entry point). No production state is modified.
///   PART A (3-3): choose THREEPEATER; cursor ghost + grid preview at a land cell and on a
///     LilyPad-supported water cell; structural checks (body anim_idle@124 + three fresh
///     cached head layers anim_head_idle1/3/2 at their own start frames 4/45/86, identity
///     overlays, paint order, drawn part counts, tint/alpha, frozen cursors), per-layer
///     visible-pixel bboxes from screenshot diffs, plus single-head/headless/card-override
///     regression checks. Screenshots for independent Python oracle comparison.
///   PART B (3-3): real volleys at top row 0, bottom row 5 and interior row 2 with targets on
///     the shooter row and neighbouring row: exactly 3 real projectiles (two independent
///     straight peas on the shooter row + one ThreepeaterPea on the valid neighbour row),
///     3 Shot events, 3 cues, same origin/speed/damage, HP -40 from two separate 20 hits
///     on the shooter-row zombie and -20 from the single neighbour pea, all three heads
///     play anim_shooting1/2/3; edge projectiles expire normally past the window.
///   PART C (3-9): TORCHWOOD in the row: both straight peas (centre + compensated extra)
///     convert to FIRE_PEA; the off-row Threepeater pea does not convert there (no Torchwood on
///     its row); damage 40+40 / 20.
///   PART D (3-9, r143): TORCHWOOD on the adjacent row below the Threepeater. The off-row
///     ThreepeaterPea (mRow=1) converts to ThreepeaterFirePeaProjectile; mMotionType stays
///     THREEpeater, velY/decay/shadow and the original X/Y arc continue, damage 40, FireImpact.
/// </summary>
public partial class R127ThreepeaterPreviewEdgeProbe : Node2D
{
    private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;
    private string _outDir = "work/r127-probe";
    private string _tag = "r127";
    private uint _seed = 20261213u;
    private int _passed, _failed;

    private static readonly string[] Picks33 = { "PEASHOOTER", "POTATO_MINE", "WALL_NUT", "LILY_PAD", "THREEPEATER", "SUNFLOWER" };
    private static readonly string[] Picks310 = { "PEASHOOTER", "WALL_NUT", "LILY_PAD", "TORCHWOOD", "THREEPEATER", "SUNFLOWER" };

    private static string F(float v) => v.ToString("0.###", CultureInfo.InvariantCulture);
    private static string FF(float v) => v.ToString("0.#####", CultureInfo.InvariantCulture);

    private void Check(string name, bool ok, string detail = "")
    {
        if (ok) _passed++; else _failed++;
        GD.Print((ok ? "R127 PASS " : "R127 FAIL ") + name + (detail.Length > 0 ? " detail=" + detail : ""));
    }

    private void L(string s) => GD.Print("R127 LOG " + s);

    private async Task Frames(int n)
    {
        for (var i = 0; i < n; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    public override void _Ready()
    {
        foreach (var arg in OS.GetCmdlineUserArgs())
        {
            if (arg.StartsWith("--out=", StringComparison.Ordinal)) _outDir = arg[6..];
            else if (arg.StartsWith("--tag=", StringComparison.Ordinal)) _tag = arg[6..];
            else if (arg.StartsWith("--seed=", StringComparison.Ordinal)) _seed = uint.Parse(arg[7..]);
        }
        _outDir = Path.GetFullPath(_outDir);
        _ = RunAsync();
    }

    private string WriteProfile(string name, int levelOrdinal, IReadOnlyList<string> unlocks)
    {
        var list = unlocks.ToList();
        if (!list.Contains("SHOVEL")) list.Add("SHOVEL");
        var payload = new Dictionary<string, object?>
        {
            ["Name"] = name, ["Language"] = "zh-Hans", ["Level"] = levelOrdinal, ["Unlocks"] = list,
            ["AdventureFinished"] = false, ["Purchases"] = 0,
        };
        var dir = Path.Combine(_outDir, "profiles");
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, name + ".json");
        File.WriteAllText(path, JsonSerializer.Serialize(payload));
        return path;
    }

    private static T Fld<T>(object o, string name)
    {
        for (var t = o.GetType(); t != null; t = t.BaseType)
        {
            var f = t.GetField(name, Flags);
            if (f != null) return (T)f.GetValue(o)!;
        }
        throw new MissingFieldException(o.GetType().Name + "." + name);
    }

    private static void SetFld(object o, string name, object value)
    {
        for (var t = o.GetType(); t != null; t = t.BaseType)
        {
            var f = t.GetField(name, Flags);
            if (f != null) { f.SetValue(o, value); return; }
        }
        throw new MissingFieldException(o.GetType().Name + "." + name);
    }

    private static void SetProp(object o, string name, object value)
    {
        for (var t = o.GetType(); t != null; t = t.BaseType)
        {
            var p = t.GetProperty(name, Flags | BindingFlags.DeclaredOnly);
            if (p != null) { p.SetValue(o, value); return; }
        }
        throw new MissingMemberException(o.GetType().Name + "." + name);
    }

    private static void Call(object target, string name, params object?[] args)
    {
        var method = target.GetType().GetMethods(Flags).FirstOrDefault(m => m.Name == name && m.GetParameters().Length == args.Length)
                     ?? throw new MissingMethodException(target.GetType().Name + "." + name);
        method.Invoke(target, args);
    }

    private static LevelRuntime Runtime(LevelScene s) => Fld<LevelRuntime>(s, "_runtime");
    private static string Describe(LevelRuntime rt) => "phase=" + rt.Phase + " tick=" + rt.Tick + " btick=" + rt.BattleTick + " wave=" + rt.WaveIndex + "/" + rt.WaveCount + " seed=" + rt.Seed + " sun=" + rt.Sun;

    private static void ConfirmThroughScene(LevelScene scene, IReadOnlyList<string> picks)
    {
        var confirm = typeof(LevelScene).GetMethod("ConfirmChooser", Flags, null, new[] { typeof(IReadOnlyList<string>) }, null)!;
        confirm.Invoke(scene, new object[] { picks });
        typeof(LevelScene).GetMethod("AdvanceChooserForTest", Flags)!.Invoke(scene, new object[] { 200 });
    }

    private static int Slot(LevelRuntime rt, string seed)
    {
        for (var i = 0; i < rt.BattleCards.Count; i++)
            if (string.Equals(rt.BattleCards[i].SeedId, seed, StringComparison.Ordinal)) return i;
        return -1;
    }

    private static IReadOnlyList<ActorSnapshot> Snap(LevelRuntime rt) =>
        ((IActorCombatBridge)rt.Bridge).SnapshotActors();

    private static ActorInstance? StateOf(LevelRuntime rt, long handle) =>
        rt.Bridge is ActorSceneBridge b ? b.TryGetActorState((int)handle) : null;

    private static Actor? ActorNode(LevelScene scene, long handle)
    {
        if (Runtime(scene).Bridge is not ActorSceneBridge b) return null;
        var actors = (IDictionary)typeof(ActorSceneBridge).GetField("_actors", Flags)!.GetValue(b)!;
        foreach (DictionaryEntry e in actors)
            if (e.Value is Actor a && a.Handle == handle) return a;
        return null;
    }

    private async Task<(LevelScene Scene, LevelRuntime Rt)> BootBattleAsync(string levelId, int ordinal,
        IReadOnlyList<string> unlocks, IReadOnlyList<string> picks, string profileName)
    {
        OS.SetEnvironment("PVZ_PROFILE_PATH", WriteProfile(profileName + "_" + _tag, ordinal, unlocks));
        var packed = GD.Load<PackedScene>("res://src/Scenes/LevelScene.tscn")!;
        var scene = packed.Instantiate<LevelScene>();
        SetFld(scene, "_levelId", levelId);
        SetFld(scene, "_seed", _seed);
        AddChild(scene);
        await Frames(3);
        var rt = Runtime(scene);
        var guard = 0;
        while (rt.Phase != LevelPhase.Chooser && rt.Phase != LevelPhase.Battle && guard++ < 100000) rt.Step();
        if (rt.Phase == LevelPhase.Chooser) ConfirmThroughScene(scene, picks);
        guard = 0;
        while (rt.Phase != LevelPhase.Battle && guard++ < 100000) rt.Step();
        FreezeWaves(rt);
        SetFld(rt, "_battleSun", 999999);
        for (var r = 0; r < rt.Plan.Rows; r++) FinishMower(rt, r);
        Check(profileName + ": real " + levelId + " Battle with six picks incl THREEPEATER", rt.Phase == LevelPhase.Battle && Slot(rt, "THREEPEATER") >= 0, Describe(rt));
        return (scene, rt);
    }

    private static void FreezeWaves(LevelRuntime rt)
    {
        SetFld(rt, "_waveCountdown", 1000000);
        SetFld(rt, "_waveCountdownStart", 1000000);
        SetFld(rt, "_zombieHealthToNextWave", -1);
    }

    private static void FinishMower(LevelRuntime rt, int row)
    {
        var mowers = Fld<Dictionary<int, MowerRuntime>>(rt, "_mowers");
        if (mowers.TryGetValue(row, out var mower)) mower.Phase = MowerPhase.Finished;
    }

    private static bool Plant(LevelRuntime rt, string seed, int col, int row)
    {
        var slot = Slot(rt, seed);
        if (slot < 0) return false;
        rt.BattleCards[slot].CooldownTicks = 0;
        return rt.TryPlant(slot, col, row);
    }

    private async Task<(long Handle, ActorInstance? State)> WaitPlantAsync(LevelRuntime rt, int col, int row, int max = 60)
    {
        var x = BoardGeometry.GridToPixelX(col);
        for (var i = 0; i < max; i++)
        {
            foreach (var s in Snap(rt))
                if (s.IsPlant && s.IsAlive && s.Row == row && Math.Abs(s.X - x) < 0.5f && !s.IsBasePlant)
                    return (s.Handle, StateOf(rt, s.Handle));
            await Frames(1);
            rt.Step();
        }
        return (0, null);
    }

    private static (long Handle, ActorInstance? State) PlantAt(LevelRuntime rt, int col, int row, bool top = true)
    {
        var x = BoardGeometry.GridToPixelX(col);
        foreach (var s in Snap(rt))
            if (s.IsPlant && s.IsAlive && s.Row == row && Math.Abs(s.X - x) < 0.5f && (!top || !s.IsBasePlant))
                return (s.Handle, StateOf(rt, s.Handle));
        return (0, null);
    }

    private static (long Handle, ActorInstance? State) SpawnAt(LevelScene scene, LevelRuntime rt, string id, float x, int row)
    {
        var before = Snap(rt).Where(s => s.IsZombie).Select(s => s.Handle).ToHashSet();
        if (!rt.SpawnZombieAtForTest(id, x, row)) return (0, null);
        var ns = Snap(rt).Where(s => s.IsZombie && !before.Contains(s.Handle)).OrderByDescending(s => s.Handle).FirstOrDefault();
        if (ns.Handle == 0) return (0, null);
        return (ns.Handle, StateOf(rt, ns.Handle));
    }

    private static void Freeze(ActorInstance? state)
    {
        if (state is null) return;
        state.AiEnabled = false;
        state.Speed = 0f;
    }

    private static void KillAllZombies(LevelRuntime rt)
    {
        if (rt.Bridge is not IActorCombatBridge combat) return;
        foreach (var s in Snap(rt).Where(s => s.IsZombie).ToList())
            combat.KillActorWithLoot((int)s.Handle);
    }

    private async Task<Image> CaptureAsync(string name)
    {
        await Frames(2);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        var image = GetViewport().GetTexture()?.GetImage() ?? throw new InvalidOperationException("no viewport image for " + name);
        var path = Path.Combine(_outDir, _tag + "_" + name + ".png");
        var err = image.SavePng(path);
        if (err != Error.Ok) { _failed++; GD.Print("R127 FAIL capture " + name + " err=" + err); }
        return image;
    }

    /// <summary>r43: wait until the viewport has painted a settled frame (same RGBA image on stableFrames
    /// consecutive frames) while LevelScene._Process is left enabled. Used before the first isolated
    /// preview capture so the base and all ghost/grid variants are taken on the same Battle screen,
    /// never across the Intro-House -> Battle-HUD transition. Geometry assertions are unchanged.</summary>
    private async Task WaitForSettledViewportAsync(string label, int stableFrames = 3, int maxFrames = 240)
    {
        Image? prev = null;
        var stable = 0;
        for (var i = 0; i < maxFrames; i++)
        {
            await Frames(1);
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            var img = GetViewport().GetTexture()?.GetImage();
            if (img is null) continue;
            if (img.GetFormat() != Image.Format.Rgba8) img.Convert(Image.Format.Rgba8);
            var same = prev is not null && DiffBox(prev, img).Empty;
            stable = same ? stable + 1 : 0;
            prev = img;
            if (stable >= stableFrames)
            {
                L("SETTLE " + label + " frames=" + (i + 1) + " stable=" + stableFrames + " window=" + img.GetWidth() + "x" + img.GetHeight());
                return;
            }
        }
        throw new InvalidOperationException("viewport did not settle for " + label + " in " + maxFrames + " frames");
    }

    private sealed record Box(int Count, int MinX, int MinY, int MaxX, int MaxY)
    {
        public bool Empty => Count == 0;
        public override string ToString() => Empty ? "empty" : "x=" + MinX + " y=" + MinY + " x1=" + MaxX + " y1=" + MaxY + " w=" + (MaxX - MinX) + " h=" + (MaxY - MinY) + " count=" + Count;
    }

    /// <summary>Difference bbox (exclusive x1/y1 like PIL getbbox) of two same-sized screenshots.</summary>
    private static Box DiffBox(Image a, Image b)
    {
        var w = a.GetWidth(); var h = a.GetHeight();
        if (b.GetWidth() != w || b.GetHeight() != h) return new Box(-1, 0, 0, 0, 0);
        var da = a.GetData(); var db = b.GetData();
        var ch = da.Length / (w * h);
        if (ch <= 0) return new Box(-1, 0, 0, 0, 0);
        int minX = w, minY = h, maxX = -1, maxY = -1, count = 0;
        for (var y = 0; y < h; y++)
        {
            var row = y * w * ch;
            for (var x = 0; x < w; x++)
            {
                var i = row + x * ch;
                var diff = false;
                for (var c = 0; c < ch; c++) { if (da[i + c] != db[i + c]) { diff = true; break; } }
                if (!diff) continue;
                count++;
                if (x < minX) minX = x;
                if (x > maxX) maxX = x;
                if (y < minY) minY = y;
                if (y > maxY) maxY = y;
            }
        }
        if (count == 0) return new Box(0, 0, 0, 0, 0);
        return new Box(count, minX, minY, maxX + 1, maxY + 1);
    }

    private async Task RunAsync()
    {
        try
        {
            Directory.CreateDirectory(_outDir);
            Engine.TimeScale = 0.0;
            GetTree().Paused = false;
            L("start tag=" + _tag + " seed=" + _seed + " window=" + DisplayServer.WindowGetSize() + " visible=" + GetViewport().GetVisibleRect().Size + " project=" + ProjectSettings.GlobalizePath("res://"));
            await PartPreviewAsync();
            await PartEdgeAsync();
            await PartTorchwoodAsync();
            await PartSideTorchwoodAsync();
        }
        catch (Exception ex)
        {
            _failed++;
            GD.Print("R127 EXCEPTION " + ex);
        }
        GD.Print("R127 SUMMARY tag=" + _tag + " pass=" + _passed + " fail=" + _failed + " seed=" + _seed + " window=" + DisplayServer.WindowGetSize() + " visible=" + GetViewport().GetVisibleRect().Size);
        await Frames(2);
        GetTree().Quit(_failed == 0 ? 0 : 1);
    }
}
