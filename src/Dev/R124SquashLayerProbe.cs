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

namespace PVZGodotZP.Dev;

/// <summary>
/// r124 independent real-window probe (non-headless). Drives the real 3-2 LevelScene /
/// LevelRuntime / ActorSceneBridge / Actor nodes with Engine.TimeScale=0 and explicit Step().
///   P1 render-order timeline on land row 4: control Sunflower stays RowBandZ.Plant(4)=400; a same-row Z_01
///      covers the Squash while it is LOOK/PRE_LAUNCH; on the exact Step that switches
///      STATE_SQUASH_PRE_LAUNCH -> STATE_SQUASH_RISING the Actor root ZIndex goes
///      400 -> RowBandZ.Particle(4)=470; it stays 470 through RISING/FALLING/DONE_FALLING and is 400 again
///      for a replanted Squash. Pixels A/B against squash-only / zombie-only / background
///      captures prove who covers whom before and after the switch.
///   P2 neighbour rows: previous-row zombie (RowBandZ.ZombieBody(3)=310) is below the raised Squash, next-row
///      zombie (RowBandZ.ZombieBody(5)=510) is above it; pixel A/B at apex and at the landed hold.
///   P3 real Dolphin Rider flow on pool row 2: LilyPad + Squash at column 4; the rider walks
///      in, jumps over the plant and lands in PHASE_DOLPHIN_WALKING_IN_POOL to the LEFT of
///      the Squash. Ordinary zombies at the same left x and far right are NOT targets; the
///      landed WalkingInPool dolphin IS locked immediately at landing (x=289.359, right=351.359>=
///      aPlantX 320, range 28.64<=70; source Plant.cpp:1454-1465): StateLook, SquashLookLeft,
///      anim_lookleft, aim 290 (landed lead0), jump left with the raised layer 200 -> 270 and the
///      1800 squash hit. The later x=300 move keeps the same target/aim lock.
/// No production state is changed by this probe: it only spawns actors through the normal
/// LevelRuntime test hooks, sets AiEnabled/Speed to freeze them and (P1/P2 only) inflates the
/// target's Health via reflection so the one-shot 1800 hit does not remove the visual target
/// before the falling/landed pixel captures.
/// </summary>
public partial class R124SquashLayerProbe : Node2D
{
    private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;
    private string _outDir = "work/r124-probe";
    private string _tag = "r124";
    private uint _seed = 20261213u;
    private int _passed, _failed;

    private static readonly string[] Picks =
    {
        "PEASHOOTER", "SUNFLOWER", "LILY_PAD", "SQUASH", "WALL_NUT", "CHERRY_BOMB",
    };

    private static string F(float v) => v.ToString("0.###", CultureInfo.InvariantCulture);

    private void Check(string name, bool ok, string detail = "")
    {
        if (ok) _passed++; else _failed++;
        GD.Print((ok ? "R124 PASS " : "R124 FAIL ") + name + (detail.Length > 0 ? " detail=" + detail : ""));
    }

    private void L(string s) => GD.Print("R124 LOG " + s);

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

    private async Task RunAsync()
    {
        try
        {
            Directory.CreateDirectory(_outDir);
            Directory.CreateDirectory(Path.Combine(_outDir, "profiles"));
            Engine.TimeScale = 0.0;
            GetTree().Paused = false;
            L("start tag=" + _tag + " seed=" + _seed + " window=" + DisplayServer.WindowGetSize() + " project=" + ProjectSettings.GlobalizePath("res://"));
            await PartOneAsync();
            GC.Collect();
            await PartTwoAsync();
            GC.Collect();
            await PartThreeAsync();
        }
        catch (Exception ex)
        {
            _failed++;
            GD.Print("R124 EXCEPTION " + ex);
        }
        GD.Print("R124 SUMMARY tag=" + _tag + " pass=" + _passed + " fail=" + _failed + " seed=" + _seed + " resolution=" + DisplayServer.WindowGetSize());
        GetTree().Quit(_failed == 0 ? 0 : 1);
    }

    // ------------------------------------------------------------------ helpers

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

    private static ActorShadow? ShadowOf(Actor actor)
    {
        if (actor.Sprite is not { } sprite) return null;
        return (ActorShadow?)typeof(ActorSprite).GetField("_shadow", Flags)?.GetValue(sprite);
    }

    private static int EffectiveZ(Node node)
    {
        var sum = 0;
        for (Node? n = node; n is not null; n = n.GetParent())
        {
            if (n is CanvasItem ci)
            {
                sum += ci.ZIndex;
                if (!ci.ZAsRelative) break;
            }
        }
        return sum;
    }

    private static string ZInfo(Actor a)
    {
        var sh = ShadowOf(a);
        return "nodeZ=" + a.ZIndex + " eff=" + EffectiveZ(a) + " spriteZ=" + (a.Sprite?.ZIndex ?? -999) +
               " bodyZ=" + (a.Sprite?.Body?.ZIndex ?? -999) + " shadowZ=" + (sh?.ZIndex ?? -999) +
               " shadowVisible=" + (sh?.IsVisibleInTree() ?? false);
    }

    private static void Freeze(LevelRuntime rt, long handle)
    {
        var s = StateOf(rt, handle);
        if (s is null) return;
        s.AiEnabled = false;
        s.Speed = 0f;
    }

    private static void KillZombie(LevelRuntime rt, long handle)
    {
        if (rt.Bridge is IActorCombatBridge combat) combat.KillActorWithLoot((int)handle);
    }

    private static int WaitGone(LevelRuntime rt, long handle, int max = 800)
    {
        var g = 0;
        while (Snap(rt).Any(s => s.Handle == handle) && g++ < max) rt.Step();
        return g;
    }

    private bool Plant(LevelRuntime rt, string seed, int col, int row)
    {
        var slot = Slot(rt, seed);
        if (slot < 0) return false;
        rt.BattleCards[slot].CooldownTicks = 0;
        return rt.TryPlant(slot, col, row);
    }

    private static (long Handle, ActorInstance? State) PlantAt(LevelRuntime rt, int col, int row, bool top = false)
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

    private static void FinishMower(LevelRuntime rt, int row)
    {
        var mowers = Fld<Dictionary<int, MowerRuntime>>(rt, "_mowers");
        if (mowers.TryGetValue(row, out var mower)) mower.Phase = MowerPhase.Finished;
    }

    private static void FreezeWaves(LevelRuntime rt)
    {
        SetFld(rt, "_waveCountdown", 1000000);
        SetFld(rt, "_waveCountdownStart", 1000000);
        SetFld(rt, "_zombieHealthToNextWave", -1);
    }

    private async Task<(LevelScene Scene, LevelRuntime Rt)> BootBattleAsync(string profileName)
    {
        var data = GameDataLoader.LoadEmbedded();
        var def = data.GetLevel(22).Definition;
        OS.SetEnvironment("PVZ_PROFILE_PATH", WriteProfile(profileName + "_" + _tag, 22, def.SeedBank.Chooser!.Pool));
        var packed = GD.Load<PackedScene>("res://src/Scenes/LevelScene.tscn")!;
        var scene = packed.Instantiate<LevelScene>();
        SetFld(scene, "_levelId", "3-2");
        SetFld(scene, "_seed", _seed);
        AddChild(scene);
        await Frames(3);
        var rt = Runtime(scene);
        var guard = 0;
        while (rt.Phase != LevelPhase.Chooser && rt.Phase != LevelPhase.Battle && guard++ < 100000) rt.Step();
        if (rt.Phase == LevelPhase.Chooser)
        {
            ConfirmThroughScene(scene, Picks);
            guard = 0;
            while (rt.Phase != LevelPhase.Battle && guard++ < 100000) rt.Step();
        }
        FreezeWaves(rt);
        SetFld(rt, "_battleSun", 999999);
        for (var r = 0; r < 6; r++) FinishMower(rt, r);
        Check(profileName + ": 3-2 real Battle with six picks incl SQUASH", rt.Phase == LevelPhase.Battle && Slot(rt, "SQUASH") >= 0 && Slot(rt, "LILY_PAD") >= 0, Describe(rt));
        return (scene, rt);
    }

    private async Task<Image> CaptureAsync(string name)
    {
        await Frames(2);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        var image = GetViewport().GetTexture()?.GetImage() ?? throw new InvalidOperationException("no viewport image for " + name);
        var path = Path.Combine(_outDir, _tag + "_" + name + ".png");
        var err = image.SavePng(path);
        if (err != Error.Ok) { _failed++; GD.Print("R124 FAIL capture " + name + " err=" + err); }
        return image;
    }

    private static (int Overlap, int SquashTop, int OtherTop, int Neither, int Channels) CompareImages(Image bg, Image sq, Image other, Image both)
    {
        var w = bg.GetWidth(); var h = bg.GetHeight();
        if (sq.GetWidth() != w || sq.GetHeight() != h || other.GetWidth() != w || other.GetHeight() != h || both.GetWidth() != w || both.GetHeight() != h)
            return (-1, -1, -1, -1, -1);
        var dbg = bg.GetData(); var dsq = sq.GetData(); var dother = other.GetData(); var dboth = both.GetData();
        var n = Math.Min(dbg.Length, Math.Min(dsq.Length, Math.Min(dother.Length, dboth.Length)));
        var ch = dbg.Length / (w * h);
        if (ch <= 0) return (-1, -1, -1, -1, -1);
        // Pixel classifier: a fully opaque top sprite reproduces its single-actor capture
        // exactly; semi-transparent edges, the raised plant shadow over the zombie and the
        // renderer's 1..4-level rounding produce a small residue. Classify to the nearer
        // single capture when within PixelTolerance, and leave genuinely mixed pixels as
        // "neither" (reported, never counted as a top vote).
        const int tol = 8;
        int overlap = 0, sqTop = 0, otherTop = 0, neither = 0;
        for (var i = 0; i + ch <= n; i += ch)
        {
            var sPaints = false; var oPaints = false;
            for (var c = 0; c < ch; c++)
            {
                if (dsq[i + c] != dbg[i + c]) sPaints = true;
                if (dother[i + c] != dbg[i + c]) oPaints = true;
            }
            if (!sPaints || !oPaints) continue;
            overlap++;
            var dSq = 0; var dOther = 0;
            for (var c = 0; c < ch; c++)
            {
                dSq = Math.Max(dSq, Math.Abs(dboth[i + c] - dsq[i + c]));
                dOther = Math.Max(dOther, Math.Abs(dboth[i + c] - dother[i + c]));
            }
            if (dSq <= tol && dSq < dOther) sqTop++;
            else if (dOther <= tol && dOther < dSq) otherTop++;
            else neither++;
        }
        return (overlap, sqTop, otherTop, neither, ch);
    }

    /// <summary>A/B/C/D visibility experiment: both visible, squash-only, background, other-only.
    /// overlap = pixels painted by BOTH single-actor captures; SquashTop = both-visible pixels
    /// exactly equal to the squash-only capture; OtherTop = equal to the other-only capture.</summary>
    private async Task<(int Overlap, int SquashTop, int OtherTop, int Neither, int Channels)> PixelOrderAsync(string name, Actor squash, Actor other)
    {
        var both = await CaptureAsync(name + "_both");
        other.Visible = false;
        var sq = await CaptureAsync(name + "_squashOnly");
        squash.Visible = false;
        var bg = await CaptureAsync(name + "_bg");
        other.Visible = true;
        var ot = await CaptureAsync(name + "_otherOnly");
        squash.Visible = true;
        var r = CompareImages(bg, sq, ot, both);
        L("pixel " + name + " channels=" + r.Channels + " overlap=" + r.Overlap + " squashTop=" + r.SquashTop + " otherTop=" + r.OtherTop + " neither=" + r.Neither);
        return r;
    }

    private static string PoStr((int Overlap, int SquashTop, int OtherTop, int Neither, int Channels) p) =>
        "overlap=" + p.Overlap + " squashTop=" + p.SquashTop + " otherTop=" + p.OtherTop + " neither=" + p.Neither;

    private static bool SquashOnTop((int Overlap, int SquashTop, int OtherTop, int Neither, int Channels) p) =>
        p.Overlap > 0 && p.SquashTop > p.OtherTop * 2 && p.SquashTop * 2 > p.Overlap;

    private static bool OtherOnTop((int Overlap, int SquashTop, int OtherTop, int Neither, int Channels) p) =>
        p.Overlap > 0 && p.OtherTop > p.SquashTop * 2 && p.OtherTop * 2 > p.Overlap;

    // ------------------------------------------------------------------ P1
    private async Task PartOneAsync()
    {
        L("=== P1 render-order timeline: 3-2, Squash (4,4) x=360 y=420 row=4; same-row Z_01 x=350 ===");
        var (scene, rt) = await BootBattleAsync("r124_p1_zorder");
        Check("P1 control sunflower planted at (2,4)", Plant(rt, "SUNFLOWER", 2, 4));
        var (sunH, sunS) = PlantAt(rt, 2, 4);
        var sunNode = ActorNode(scene, sunH);
        await Frames(2);
        Check("P1 control sunflower is ordinary plant layer 40", sunNode != null && sunNode.ZIndex == RowBandZ.Plant(4) && sunNode.Sprite?.ZIndex == 0, "sun=" + (sunNode == null ? "null" : ZInfo(sunNode)));

        Check("P1 squash planted at (4,4)", Plant(rt, "SQUASH", 4, 4));
        var (sqH, sq) = PlantAt(rt, 4, 4);
        var sqNode = ActorNode(scene, sqH);
        await Frames(2);
        Check("P1 squash spawned NotReady with actor.ZIndex=40, sprite/body/shadow relative 0",
            sq != null && sq.State == SquashComponent.StateNotReady && sqNode != null && sqNode.ZIndex == RowBandZ.Plant(4) &&
            sqNode.Sprite?.ZIndex == 0 && sqNode.Sprite?.Body?.ZIndex == 0 && ShadowOf(sqNode) != null && ShadowOf(sqNode)!.ZIndex == 0,
            (sqNode == null ? "null" : ZInfo(sqNode)) + " state=" + sq?.State + " shadowSpecZ=" + (sq?.Definition.Shadow?.ZIndex ?? -999));
        if (sq is null || sqNode is null) { scene.QueueFree(); await Frames(3); return; }

        var (zH, zS) = SpawnAt(scene, rt, "Z_01", 350f, 4);
        Freeze(rt, zH);
        var zNode = ActorNode(scene, zH);
        await Frames(2);
        Check("P1 target Z_01 spawned at x=350 row4 with zombie layer 41", zS != null && zNode != null && zNode.ZIndex == RowBandZ.ZombieBody(4), "z=" + (zNode == null ? "null" : ZInfo(zNode)));
        if (zS is null || zNode is null) { scene.QueueFree(); await Frames(3); return; }
        Check("P1 at spawn: squash 40 < zombie 41 (same-row zombie above ordinary plant)", sqNode.ZIndex == RowBandZ.Plant(4) && zNode.ZIndex == RowBandZ.ZombieBody(4), ZInfo(sqNode) + " | " + ZInfo(zNode));

        var guard = 0;
        while (sq.State == SquashComponent.StateNotReady && guard++ < 30) rt.Step();
        var lookBody = sqNode.Sprite?.Body;
        Check("P1 LOOK entered for the right-side zombie: targetX 367 > 360 -> SquashLookLeft=false -> anim_lookright, z stays 40",
            sq.State == SquashComponent.StateLook && sq.TargetHandle == zS.Handle && !sq.SquashLookLeft && sq.SquashTargetX == 367 &&
            sqNode.ZIndex == RowBandZ.Plant(4) && lookBody?.CurrentAnimation?.Name == "anim_lookright",
            "state=" + sq.State + " targetX=" + sq.SquashTargetX + " left=" + sq.SquashLookLeft + " anim=" + lookBody?.CurrentAnimation?.Name + " z=" + sqNode.ZIndex + " guard=" + guard);
        L("P1 look tick=" + rt.Tick + " " + ZInfo(sqNode));
        await CaptureAsync("p1_look_right");

        // Probe-only: inflate the target's body health so the one-shot 1800 hit does not remove
        // the zombie before the falling/landed pixel captures. Hit accounting is still exact.
        SetProp(zS, "Health", 100000);
        var hp0 = zS.Health;

        guard = 0;
        while (!(sq.State == SquashComponent.StatePreLaunch && sq.StateTimer == 1) && guard++ < 300) rt.Step();
        var preBody = sqNode.Sprite?.Body;
        Check("P1 PRE_LAUNCH last tick (StateTimer=1): anim_jumpup is already playing but actor.ZIndex is STILL 40",
            sq.State == SquashComponent.StatePreLaunch && sq.StateTimer == 1 && sqNode.ZIndex == RowBandZ.Plant(4) &&
            preBody?.CurrentAnimation?.Name == "anim_jumpup" && zNode.ZIndex == RowBandZ.ZombieBody(4),
            "tick=" + rt.Tick + " state=" + sq.State + " timer=" + sq.StateTimer + " anim=" + preBody?.CurrentAnimation?.Name + " sq=" + ZInfo(sqNode) + " z=" + ZInfo(zNode));
        L("P1 prelaunch-last tick=" + rt.Tick + " state=" + sq.State + " timer=" + sq.StateTimer + " anim=" + preBody?.CurrentAnimation?.Name + "@" + F(preBody?.Cursor ?? -1) + " pos=(" + F(sq.X) + "," + F(sq.Y) + ") sq=" + ZInfo(sqNode) + " z=" + ZInfo(zNode));
        var pPre = await PixelOrderAsync("p1_prelaunch_t1", sqNode, zNode);
        Check("P1 PIXELS at PRE_LAUNCH last tick: same-row zombie (z41) covers the crouching squash (z40)",
            OtherOnTop(pPre), PoStr(pPre));

        // The transition tick: PRE_LAUNCH countdown hits 0 -> STATE_SQUASH_RISING and the layer
        // must rise on this same Step (Actor.Tick -> ActorSimulation.Step -> SyncVisualFrame).
        var tickBefore = rt.Tick;
        rt.Step();
        var riseBody = sqNode.Sprite?.Body;
        var effSq0 = EffectiveZ(sqNode);
        var effZ0 = EffectiveZ(zNode);
        Check("P1 SAME TICK Step -> RISING (timer 50): actor.ZIndex 40 -> 43 = row*10+3; zombie still 41",
            rt.Tick == tickBefore + 1 && sq.State == SquashComponent.StateRising && sq.StateTimer == 50 &&
            sqNode.ZIndex == RowBandZ.Particle(4) && zNode.ZIndex == RowBandZ.ZombieBody(4) && sqNode.Sprite?.ZIndex == 0 && sqNode.Sprite?.Body?.ZIndex == 0 &&
            ShadowOf(sqNode) != null && ShadowOf(sqNode)!.ZIndex == 0,
            "tick=" + tickBefore + "->" + rt.Tick + " state=" + sq.State + " timer=" + sq.StateTimer + " anim=" + riseBody?.CurrentAnimation?.Name + " sq=" + ZInfo(sqNode) + " z=" + ZInfo(zNode));
        Check("P1 effective CanvasItem Z: raised squash 48 > same-row zombie 46 (EntityRoot 5 + actor 43/41); shadow child follows root (shadowEff 48)",
            effSq0 == 5 + RowBandZ.Particle(4) && effZ0 == 5 + RowBandZ.ZombieBody(4) && effSq0 > effZ0 && ShadowOf(sqNode)!.IsVisibleInTree() && EffectiveZ(ShadowOf(sqNode)!) == 5 + RowBandZ.Particle(4) && ShadowOf(sqNode)!.ZIndex == 0,
            "effSq=" + effSq0 + " effZ=" + effZ0 + " shadowRel=" + ShadowOf(sqNode)!.ZIndex + " shadowEff=" + EffectiveZ(ShadowOf(sqNode)!));
        Check("P1 RISING t0 keeps anim_jumpup (same clip continues), actor root and sprite position unchanged",
            riseBody?.CurrentAnimation?.Name == "anim_jumpup" && Math.Abs(sq.X - 360f) < 0.01f && Math.Abs(sq.Y - 420f) < 0.01f,
            "anim=" + riseBody?.CurrentAnimation?.Name + "@" + F(riseBody?.Cursor ?? -1) + " pos=(" + F(sq.X) + "," + F(sq.Y) + ")");
        L("P1 rising-t0 tick=" + rt.Tick + " anim=" + riseBody?.CurrentAnimation?.Name + "@" + F(riseBody?.Cursor ?? -1) + " sq=" + ZInfo(sqNode) + " z=" + ZInfo(zNode));
        var pR0 = await PixelOrderAsync("p1_rising_t0", sqNode, zNode);
        Check("P1 PIXELS at RISING t0 (same tick): squash now covers the same-row zombie",
            SquashOnTop(pR0), PoStr(pR0));

        var raisedTicks = 1;
        guard = 0;
        while (sq.State == SquashComponent.StateRising && sq.StateTimer > 20 && guard++ < 100)
        {
            rt.Step();
            if (sqNode.ZIndex != RowBandZ.Particle(4)) { Check("P1 rising tick layer must stay 43 at tick " + rt.Tick, false, ZInfo(sqNode)); }
            raisedTicks++;
        }
        Check("P1 RISING apex: timer 20, x=367 (targetX for Z_01 at 350), y=308 (landingY 428 - 120), z=43",
            sq.State == SquashComponent.StateRising && sq.StateTimer == 20 && sqNode.ZIndex == RowBandZ.Particle(4) &&
            Math.Abs(sq.X - 367f) < 0.01f && Math.Abs(sq.Y - 308f) < 0.01f && Math.Abs(sqNode.Position.Y - 308f) < 0.01f,
            "timer=" + sq.StateTimer + " x=" + F(sq.X) + " y=" + F(sq.Y) + " nodePos=" + sqNode.Position + " " + ZInfo(sqNode));
        L("P1 apex tick=" + rt.Tick + " " + ZInfo(sqNode) + " anim=" + sqNode.Sprite?.Body?.CurrentAnimation?.Name + "@" + F(sqNode.Sprite?.Body?.Cursor ?? -1) + " raisedTicks=" + raisedTicks);
        await CaptureAsync("p1_rising_apex");
        var pApex = await PixelOrderAsync("p1_rising_apex", sqNode, zNode);
        // At the apex the squash BODY (y 308..388) no longer intersects the same-row zombie
        // (starts ~y 392). The remaining overlap is the squash's GROUND SHADOW, which moved
        // with the plant render item to row*10+3 and is now blended over the zombie: the
        // composite matches neither single capture. (Before rising the shadow lay under it.)
        Check("P1 apex overlap is the raised ground shadow over the same-row zombie: body has no overlap; composite is neither single -> shadow moved up with root",
            pApex.Overlap > 300 && pApex.Neither * 2 > pApex.Overlap && pApex.SquashTop + pApex.OtherTop < pApex.Overlap,
            PoStr(pApex) + " (old z-order shadow would be hidden under the opaque zombie: both==otherOnly)");

        guard = 0;
        while (sq.State == SquashComponent.StateRising && guard++ < 60) rt.Step();
        var fb = sqNode.Sprite?.Body;
        Check("P1 FALLING starts (timer 10) at apex with anim_jumpdown and z=43",
            sq.State == SquashComponent.StateFalling && sq.StateTimer == 10 && sqNode.ZIndex == RowBandZ.Particle(4) &&
            fb?.CurrentAnimation?.Name == "anim_jumpdown",
            "state=" + sq.State + " timer=" + sq.StateTimer + " anim=" + fb?.CurrentAnimation?.Name + " " + ZInfo(sqNode));
        L("P1 falling-t10 tick=" + rt.Tick + " " + ZInfo(sqNode) + " y=" + F(sq.Y));
        // Falling timer 10 keeps the apex Y (308): the body still does not reach the same-row
        // zombie; only the raised shadow overlaps exactly as at the apex test above. The
        // body-overlap pixel proof resumes at timer 6 (Y 356) below.

        guard = 0;
        while (sq.State == SquashComponent.StateFalling && sq.StateTimer > 6 && guard++ < 20) rt.Step();
        Check("P1 FALLING timer 6 (before damage): z=43, zombie still alive with inflated health",
            sq.State == SquashComponent.StateFalling && sq.StateTimer == 6 && sqNode.ZIndex == RowBandZ.Particle(4) && zS.IsAlive && !sq.SquashDamageApplied && zS.Health == hp0,
            "timer=" + sq.StateTimer + " z=" + sqNode.ZIndex + " alive=" + zS.IsAlive + " hp=" + zS.Health);
        var pF6 = await PixelOrderAsync("p1_falling_t6", sqNode, zNode);
        Check("P1 PIXELS at FALLING timer 6: squash on top of same-row zombie", SquashOnTop(pF6), PoStr(pF6));

        rt.Step(); // timer 5: DoSquashDamage
        Check("P1 FALLING timer 5 damage tick: z=43, one 1800 hit lands on the same-row zombie",
            sq.State == SquashComponent.StateFalling && sq.StateTimer == 5 && sqNode.ZIndex == RowBandZ.Particle(4) && sq.SquashDamageApplied &&
            zS.Health == hp0 - 1800 && zS.IsAlive,
            "timer=" + sq.StateTimer + " z=" + sqNode.ZIndex + " hp=" + zS.Health + "/" + hp0 + " hits=" + sq.SquashHitCount + " alive=" + zS.IsAlive);
        L("P1 falling-t5-damage tick=" + rt.Tick + " hp=" + zS.Health + " " + ZInfo(sqNode));
        await CaptureAsync("p1_falling_t5_damage");

        guard = 0;
        while (sq.State == SquashComponent.StateFalling && guard++ < 20) rt.Step();
        Check("P1 DONE_FALLING begins (timer 100) at landed y=428 with z=43, zombie still present",
            sq.State == SquashComponent.StateDoneFalling && sq.StateTimer == 100 && sqNode.ZIndex == RowBandZ.Particle(4) && Math.Abs(sq.Y - 428f) < 0.01f && zS.IsAlive,
            "state=" + sq.State + " timer=" + sq.StateTimer + " y=" + F(sq.Y) + " " + ZInfo(sqNode) + " zAlive=" + zS.IsAlive);
        L("P1 done-falling tick=" + rt.Tick + " " + ZInfo(sqNode) + " anim=" + sqNode.Sprite?.Body?.CurrentAnimation?.Name);
        var pDone = await PixelOrderAsync("p1_done_falling", sqNode, zNode);
        Check("P1 PIXELS at DONE_FALLING hold: landed squash still above same-row zombie", SquashOnTop(pDone), PoStr(pDone));

        guard = 0;
        var allRaised = sqNode.ZIndex == RowBandZ.Particle(4);
        while (Snap(rt).Any(s => s.Handle == sqH) && guard++ < 220)
        {
            rt.Step();
            if (Snap(rt).Any(s => s.Handle == sqH) && sqNode.ZIndex != RowBandZ.Particle(4)) allRaised = false;
        }
        Check("P1 removal: DONE_FALLING countdown ends -> actor freed after 100 ticks; z was 43 on every tick it existed",
            !Snap(rt).Any(s => s.Handle == sqH) && allRaised && guard >= 99 && guard <= 103 && ActorNode(scene, sqH) == null,
            "guard=" + guard + " allRaised=" + allRaised + " tick=" + rt.Tick);
        Check("P1 control sunflower unaffected (still 40) and target zombie still 41 after squash removal",
            sunNode.ZIndex == RowBandZ.Plant(4) && zNode.ZIndex == RowBandZ.ZombieBody(4) && EffectiveZ(sunNode) == 5 + RowBandZ.Plant(4), "sun=" + ZInfo(sunNode) + " z=" + ZInfo(zNode));

        // Remove the inflated target, then plant a fresh Squash on the same cell: state and layer reset.
        KillZombie(rt, zH);
        WaitGone(rt, zH);
        var (sq2H, sq2) = (0L, (ActorInstance?)null);
        if (Plant(rt, "SQUASH", 4, 4)) { for (var i = 0; i < 6; i++) rt.Step(); (sq2H, sq2) = PlantAt(rt, 4, 4); }
        var sq2Node = sq2H != 0 ? ActorNode(scene, sq2H) : null;
        Check("P1 replant new Squash on same (4,4): new handle, STATE_NOTREADY, actor.ZIndex restored to 40, shadow/body relative 0",
            sq2H != 0 && sq2H != sqH && sq2 != null && sq2.State == SquashComponent.StateNotReady && sq2Node != null && sq2Node.ZIndex == RowBandZ.Plant(4) &&
            sq2Node.Sprite?.ZIndex == 0 && ShadowOf(sq2Node)?.ZIndex == 0 && !sq2.SquashLookLeft && EffectiveZ(sq2Node) == 5 + RowBandZ.Plant(4),
            "old=" + sqH + " new=" + sq2H + " state=" + sq2?.State + " " + (sq2Node == null ? "null" : ZInfo(sq2Node)));
        for (var i = 0; i < 5; i++) rt.Step();
        Check("P1 replanted squash stays idle at plant layer 40 for 5 further ticks",
            sq2 != null && sq2.State == SquashComponent.StateNotReady && sq2Node != null && sq2Node.ZIndex == RowBandZ.Plant(4) && sunNode.ZIndex == RowBandZ.Plant(4),
            "state=" + sq2?.State + " z=" + sq2Node?.ZIndex);
        await CaptureAsync("p1_replant_idle");

        scene.QueueFree();
        await Frames(3);
    }

    // ------------------------------------------------------------------ P2
    private async Task PartTwoAsync()
    {
        L("=== P2 neighbouring rows: squash (4,4) z40->43; prev-row Z_01 row3 z31; next-row Z_01 row5 z51 ===");
        var (scene, rt) = await BootBattleAsync("r124_p2_neighbors");
        Check("P2 squash planted at (4,4)", Plant(rt, "SQUASH", 4, 4));
        var (sqH, sq) = PlantAt(rt, 4, 4);
        var sqNode = ActorNode(scene, sqH);
        if (sq is null || sqNode is null) { Check("P2 squash actor present", false); scene.QueueFree(); await Frames(3); return; }

        var (sameH, sameS) = SpawnAt(scene, rt, "Z_01", 350f, 4); Freeze(rt, sameH);
        var (upH, upS) = SpawnAt(scene, rt, "Z_01", 350f, 3); Freeze(rt, upH);
        var (dnH, dnS) = SpawnAt(scene, rt, "Z_01", 350f, 5); Freeze(rt, dnH);
        await Frames(3); // first SyncVisualFrame (spawn sets the transient 5+row*10)
        var sameNode = ActorNode(scene, sameH);
        var upNode = ActorNode(scene, upH);
        var dnNode = ActorNode(scene, dnH);
        Check("P2 three frozen Z_01 actors: same row4 41, previous row3 31, next row5 51 (after sync); squash 40",
            sameNode != null && upNode != null && dnNode != null && sameNode.ZIndex == RowBandZ.ZombieBody(4) && upNode.ZIndex == RowBandZ.ZombieBody(3) && dnNode.ZIndex == RowBandZ.ZombieBody(5) && sqNode.ZIndex == RowBandZ.Plant(4),
            "same=" + sameNode?.ZIndex + " up=" + upNode?.ZIndex + " dn=" + dnNode?.ZIndex + " sq=" + sqNode.ZIndex +
            " posUp=" + upS?.Y + " posSame=" + sameS?.Y + " posDn=" + dnS?.Y);
        if (sameNode is null || upNode is null || dnNode is null) { scene.QueueFree(); await Frames(3); return; }

        var guard = 0;
        while (!(sq.State == SquashComponent.StatePreLaunch && sq.StateTimer == 1) && guard++ < 400) rt.Step();
        Check("P2 PRE_LAUNCH last tick: sq 40, same 41, prev 31, next 51",
            sq.State == SquashComponent.StatePreLaunch && sq.StateTimer == 1 && sqNode.ZIndex == RowBandZ.Plant(4) &&
            sameNode.ZIndex == RowBandZ.ZombieBody(4) && upNode.ZIndex == RowBandZ.ZombieBody(3) && dnNode.ZIndex == RowBandZ.ZombieBody(5),
            "tick=" + rt.Tick + " sq=" + ZInfo(sqNode));
        rt.Step();
        Check("P2 RISING tick: sq 43 > same-row 41 > prev-row 31; sq 43 < next-row 51; next-row plant slot 50 > 43; HUD 65 > 43",
            sq.State == SquashComponent.StateRising && sqNode.ZIndex == RowBandZ.Particle(4) && sameNode.ZIndex == RowBandZ.ZombieBody(4) && upNode.ZIndex == RowBandZ.ZombieBody(3) && dnNode.ZIndex == RowBandZ.ZombieBody(5) &&
            sqNode.ZIndex > sameNode.ZIndex && sqNode.ZIndex > upNode.ZIndex && sqNode.ZIndex < dnNode.ZIndex && sqNode.ZIndex < RowBandZ.Plant(5) && EffectiveZ(sqNode) < LevelLayerZ.Hud,
            "tick=" + rt.Tick + " sq=" + ZInfo(sqNode) + " same=" + sameNode.ZIndex + " up=" + upNode.ZIndex + " dn=" + dnNode.ZIndex + " hud=" + LevelLayerZ.Hud);
        L("P2 rising-t0 tick=" + rt.Tick + " sq=" + ZInfo(sqNode) + " up=" + ZInfo(upNode) + " same=" + ZInfo(sameNode) + " dn=" + ZInfo(dnNode));
        var sameZAtRising = sameNode.ZIndex; // cached: the real 1800 hit frees this target later
        var upZAtRising = upNode.ZIndex; var dnZAtRising = dnNode.ZIndex;

        // Same-row at rising t0 (hide both neighbours for this A/B only).
        upNode.Visible = false; dnNode.Visible = false; sameNode.Visible = true;
        var pSame = await PixelOrderAsync("p2_rising_t0_same", sqNode, sameNode);
        Check("P2 PIXELS rising t0: raised squash covers same-row zombie", SquashOnTop(pSame), PoStr(pSame));

        guard = 0;
        while (sq.State == SquashComponent.StateRising && sq.StateTimer > 20 && guard++ < 100) rt.Step();
        Check("P2 apex reachable with z=43 at timer 20, y=" + F(sq.Y), sq.State == SquashComponent.StateRising && sq.StateTimer == 20 && sqNode.ZIndex == RowBandZ.Particle(4), "timer=" + sq.StateTimer + " y=" + F(sq.Y) + " z=" + sqNode.ZIndex);

        // Apex vs PREVIOUS-row zombie (row3 z31): raised squash (43) must cover it.
        sameNode.Visible = false; dnNode.Visible = false; upNode.Visible = true;
        var pPrevApex = await PixelOrderAsync("p2_apex_prevrow", sqNode, upNode);
        Check("P2 PIXELS at apex vs PREVIOUS-row zombie (31): raised squash (43) covers it", SquashOnTop(pPrevApex), PoStr(pPrevApex));

        // Apex vs NEXT-row zombie (row5 z51): next-row zombie must cover the raised squash (43).
        upNode.Visible = false; sameNode.Visible = false; dnNode.Visible = true;
        var pNextApex = await PixelOrderAsync("p2_apex_nextrow", sqNode, dnNode);
        if (pNextApex.Overlap > 0)
            Check("P2 PIXELS at apex vs NEXT-row zombie (51): next-row zombie covers raised squash (43)", OtherOnTop(pNextApex), PoStr(pNextApex));
        else
            L("P2 apex next-row has no pixel overlap; numeric z still 43 < 51");
        upNode.Visible = true; sameNode.Visible = true; dnNode.Visible = true;

        guard = 0;
        while (sq.State == SquashComponent.StateRising && guard++ < 60) rt.Step();
        guard = 0;
        while (sq.State == SquashComponent.StateFalling && sq.StateTimer > 6 && guard++ < 20) rt.Step();
        Check("P2 falling timer 6: z still 43", sq.State == SquashComponent.StateFalling && sq.StateTimer == 6 && sqNode.ZIndex == RowBandZ.Particle(4), "state=" + sq.State + " timer=" + sq.StateTimer + " z=" + sqNode.ZIndex);
        guard = 0;
        while (sq.State == SquashComponent.StateFalling && guard++ < 20) rt.Step();
        Check("P2 DONE_FALLING landed hold: z still 43; prev 31 / same 41 / next 51 unchanged",
            sq.State == SquashComponent.StateDoneFalling && sq.StateTimer == 100 && sqNode.ZIndex == RowBandZ.Particle(4) && upNode.ZIndex == RowBandZ.ZombieBody(3) && dnNode.ZIndex == RowBandZ.ZombieBody(5) && sameZAtRising == RowBandZ.ZombieBody(4),
            "state=" + sq.State + " timer=" + sq.StateTimer + " z=" + sqNode.ZIndex + " up=" + upNode.ZIndex + " dn=" + dnNode.ZIndex);

        // Landed hold vs NEXT-row zombie (row5 z51): it must still be above the raised squash.
        // sameNode is intentionally not touched again (it is already freed after the hit).
        upNode.Visible = false; dnNode.Visible = true;
        var pNextDone = await PixelOrderAsync("p2_done_nextrow", sqNode, dnNode);
        Check("P2 PIXELS at landed hold vs NEXT-row zombie (51): next-row zombie covers raised squash (43)", OtherOnTop(pNextDone), PoStr(pNextDone));
        upNode.Visible = true; dnNode.Visible = true;

        // (After landing the previous-row zombie no longer overlaps the squash on screen; its
        //  numeric z 31 < 43 was already asserted above. The apex A/B is the prev-row proof.)
        // The same-row target was killed by the real 1800 hit at Falling timer 5 (not inflated in
        // P2), so its node is already freed; use the cached z read while it was alive.
        Check("P2 neighbours never changed their own layer", upNode.ZIndex == RowBandZ.ZombieBody(3) && dnNode.ZIndex == RowBandZ.ZombieBody(5) && sameZAtRising == RowBandZ.ZombieBody(4) && upZAtRising == RowBandZ.ZombieBody(3) && dnZAtRising == RowBandZ.ZombieBody(5),
            "up=" + upNode.ZIndex + " sameAtRising=" + sameZAtRising + " dn=" + dnNode.ZIndex);
        scene.QueueFree();
        await Frames(3);
    }

    // ------------------------------------------------------------------ P3
    private async Task PartThreeAsync()
    {
        L("=== P3 real Dolphin Rider -> WalkingInPool left of LilyPad+Squash; natural flow, 3-2 pool row 2 col 4 ===");
        var (scene, rt) = await BootBattleAsync("r124_p3_dolphin");
        Check("P3 lilypad planted at (4,2)", Plant(rt, "LILY_PAD", 4, 2));
        var (lilyH, lilyS) = PlantAt(rt, 4, 2);
        Check("P3 squash planted on top of lilypad at (4,2)", Plant(rt, "SQUASH", 4, 2));
        var (sqH, sq) = PlantAt(rt, 4, 2, top: true);
        var sqNode = ActorNode(scene, sqH);
        var lilyNode = ActorNode(scene, lilyH);
        await Frames(2);
        Check("P3 pool cell holds LilyPad base + Squash top; squash NotReady at plant layer 20, lily also 20",
            lilyS != null && sq != null && sqH != 0 && sqH != lilyH && sq.State == SquashComponent.StateNotReady && sqNode != null && sqNode.ZIndex == RowBandZ.Plant(2) && lilyNode != null && lilyNode.ZIndex == RowBandZ.Plant(2) && Math.Abs(sq.X - 360f) < 0.01f && Math.Abs(sq.Y - 250f) < 0.01f,
            "lily=" + lilyH + " sq=" + sqH + " state=" + sq?.State + " x=" + F(sq?.X ?? -1) + " y=" + F(sq?.Y ?? -1) + " " + (sqNode == null ? "null" : ZInfo(sqNode)));
        if (sq is null || sqNode is null) { scene.QueueFree(); await Frames(3); return; }

        // Normal zombie too far to the right (body [516,558], range 91 > 70): no target.
        var (farH, farS) = SpawnAt(scene, rt, "Z_01", 480f, 2);
        Freeze(rt, farH);
        for (var i = 0; i < 12; i++) rt.Step();
        Check("P3 ordinary Z_01 too far on the right (x=480 row2) is NOT targeted: squash stays NotReady",
            farS != null && sq.State == SquashComponent.StateNotReady && sq.TargetHandle == 0 && sqNode.ZIndex == RowBandZ.Plant(2),
            "state=" + sq.State + " target=" + sq.TargetHandle + " z=" + sqNode.ZIndex);
        KillZombie(rt, farH); WaitGone(rt, farH);

        // Normal zombie to the LEFT at the same x a WalkingInPool dolphin will occupy: not a target.
        var (leftH, leftS) = SpawnAt(scene, rt, "Z_01", 300f, 2);
        Freeze(rt, leftH);
        for (var i = 0; i < 12; i++) rt.Step();
        Check("P3 ordinary Z_01 on the LEFT (x=300 row2, body [336,378] right < attackLeft 380) is NOT targeted",
            leftS != null && sq.State == SquashComponent.StateNotReady && sq.TargetHandle == 0 && sqNode.ZIndex == RowBandZ.Plant(2),
            "state=" + sq.State + " target=" + sq.TargetHandle + " z=" + sqNode.ZIndex);
        KillZombie(rt, leftH); WaitGone(rt, leftH);
        L("P3 dummies cleared tick=" + rt.Tick + " state=" + sq.State + " tick=" + rt.Tick);

        // Real dolphin rider, full natural flow: walk -> jump into pool -> ride -> vault over
        // the LilyPad+Squash -> land at x-94 in PHASE_DOLPHIN_WALKING_IN_POOL on the left.
        var (dH, dS) = SpawnAt(scene, rt, "Z_15", 780f, 2);
        Check("P3 real Z_15 spawned at x=780 row2 (AI enabled, normal speed roll)", dS != null && dS.IsAlive, dS == null ? "null" : "x=" + F(dS.X) + " dolphin=" + dS.DolphinPhase + " speed=" + F(dS.Speed));
        if (dS is null) { scene.QueueFree(); await Frames(3); return; }
        var guard = 0;
        float xAtJumpStart = -1f, xAtInJumpEnd = -1f;
        var prevPhase = dS.DolphinPhase;
        while (dS.DolphinPhase != DolphinRiderPhase.WalkingInPool && guard++ < 5000)
        {
            rt.Step();
            if (prevPhase != DolphinRiderPhase.InJump && dS.DolphinPhase == DolphinRiderPhase.InJump) xAtJumpStart = dS.X;
            if (prevPhase == DolphinRiderPhase.InJump && dS.DolphinPhase != DolphinRiderPhase.InJump) xAtInJumpEnd = dS.X;
            prevPhase = dS.DolphinPhase;
        }
        var landedX = dS.X;
        Check("P3 natural flow reaches PHASE_DOLPHIN_WALKING_IN_POOL after jumping over the squash (x shifted left by 94 on landing)",
            dS.DolphinPhase == DolphinRiderPhase.WalkingInPool && dS.Phase == ActorPhase.Walking && guard < 5000,
            "guard=" + guard + " tick=" + rt.Tick + " x=" + F(dS.X) + " speed=" + F(dS.Speed) + " dolphin=" + dS.DolphinPhase + " phase=" + dS.Phase + " sqState=" + sq.State);
        L("P3 natural flow: xAtJumpStart=" + F(xAtJumpStart) + " xAtInJumpEnd(before -94)=" + F(xAtInJumpEnd) + " landedX=" + F(landedX) + " delta=" + F(xAtInJumpEnd - landedX) + " tick=" + rt.Tick);
        L("P3 landed x=" + F(dS.X) + " body=[" + F(dS.X + 20f) + "," + F(dS.X + 62f) + "] attackLeft=380 facingAnchor=320 sqState=" + sq.State + " tick=" + rt.Tick);
        // Hold the rider exactly where it landed so the timing is deterministic; its state
        // stays PHASE_DOLPHIN_WALKING_IN_POOL/WALKING with the landed body rect [20,42].
        Freeze(rt, dH);
        var dNode = ActorNode(scene, dH);
        Check("P3 landed dolphin is PHASE_DOLPHIN_WALKING_IN_POOL with landed body span [20,42], zombie layer RowBandZ.ZombieBody(2)=210",
            dS.DolphinPhase == DolphinRiderPhase.WalkingInPool && dS.Phase == ActorPhase.Walking &&
            dS.HasBodySpanOverride && dS.BodySpanLeftOverride == 20f && dS.BodySpanWidthOverride == 42f && dNode != null && dNode.ZIndex == RowBandZ.ZombieBody(2),
            "x=" + F(landedX) + " right=" + F(landedX + 62f) + " body=" + dS.BodySpanLeftOverride + "/" + dS.BodySpanWidthOverride + " dZ=" + dNode?.ZIndex);
        // Source Plant.cpp:1454-1465 for PHASE_DOLPHIN_WALKING_IN_POOL: aPlantX = attackRect.mX - 60 = 320.
        // At the natural landing x=289.359 -> body [309.359,351.359], right=351.359 >= 320 and
        // range = 380-351.359 = 28.641 <= 70 -> the source rule DOES target this landed rider.
        var lookTimerAtLanding = sq.StateTimer;
        for (var i = 0; i < 8; i++) rt.Step();
        var landingAim = (int)MathF.Truncate(landedX) + 20 + 42 / 2 - 40; // ZombieTargetLeadX(target,0) - mWidth/2 at StateLook entry (landedX 289.359 -> 290)
        L("P3 at natural landing x=" + F(landedX) + ": right=" + F(landedX + 62f) + " facingAnchor 320 range=" + F(380f - (landedX + 62f)) + " -> source targets; sqState=" + sq.State + " target=" + sq.TargetHandle + " targetX=" + sq.SquashTargetX);
        Check("P3 source geometry: natural jump-over landing right>=facingAnchor 320 and range<=70 -> Squash locks the dolphin in StateLook (X 289.359 -> aim 290), not NotReady",
            sq.State == SquashComponent.StateLook && sq.TargetHandle == dH && sq.SquashLookLeft && sq.SquashTargetX == landingAim && lookTimerAtLanding == 80 && sq.StateTimer == lookTimerAtLanding - 8,
            "landedX=" + F(landedX) + " right=" + F(landedX + 62f) + " sqState=" + sq.State + " target=" + sq.TargetHandle + " targetX=" + sq.SquashTargetX + " landingAim=" + landingAim + " lookTimerAtLanding=" + lookTimerAtLanding + " timer=" + sq.StateTimer);

        // Move the SAME live WalkingInPool actor into the source's -60-only band (x=300):
        // right edge 362 is left of attackLeft 380 (no ordinary facing) but >= aPlantX 320.
        // The already-locked target keeps the landing aim (290) during StateLook: FindSquashTarget
        // returns the cached mTargetZombieID before any aim refresh. When StatePreLaunch timer
        // reaches 0 the source re-aims from the current x=300 (lead0 after Speed=0) -> 301.
        var probeX = 300f;
        dS.X = probeX;
        await Frames(2);
        var expectedAim = (int)MathF.Truncate(probeX) + 20 + 42 / 2 - 40; // StatePreLaunch completion re-aim = 301
        Check("P3 same dolphin state moved to x=300 (row2 pool, WalkingInPool): right=362 < attackLeft 380, >= facing anchor 320 (source -60 only)",
            Math.Abs(dS.X - 300f) < 0.001f && dS.X + 62f < 380f && dS.X + 62f >= 320f && dS.DolphinPhase == DolphinRiderPhase.WalkingInPool && dS.Phase == ActorPhase.Walking && dNode != null && Math.Abs(dNode.Position.X - 300f) < 0.01f,
            "x=" + F(dS.X) + " right=" + F(dS.X + 62f) + " nodePos=" + dNode?.Position + " state=" + sq.State);

        var dBody = sqNode.Sprite?.Body;
        Check("P3 DOLPHIN LEFT TARGET LOCK: StateLook target lock persists at x=300, target=dolphin handle, aim=290 (landing lead) < mX 360, SquashLookLeft=true, anim_lookleft, z=RowBandZ.Plant(2), look timer 72",
            sq.State == SquashComponent.StateLook && sq.TargetHandle == dH && sq.SquashLookLeft && sq.SquashTargetX == landingAim && sq.SquashTargetX < 360 &&
            dBody?.CurrentAnimation?.Name == "anim_lookleft" && sqNode.ZIndex == RowBandZ.Plant(2) && sq.StateTimer == lookTimerAtLanding - 8,
            "state=" + sq.State + " target=" + sq.TargetHandle + " dH=" + dH + " targetX=" + sq.SquashTargetX + " landingAim=" + landingAim + " left=" + sq.SquashLookLeft + " anim=" + dBody?.CurrentAnimation?.Name + " z=" + sqNode.ZIndex + " timer=" + sq.StateTimer);
        await CaptureAsync("p3_dolphin_lookleft");

        guard = 0;
        while (!(sq.State == SquashComponent.StatePreLaunch && sq.StateTimer == 1) && guard++ < 300) rt.Step();
        Check("P3 PRE_LAUNCH last tick on the left target: still z=20, anim_jumpup, target handle kept",
            sq.State == SquashComponent.StatePreLaunch && sq.StateTimer == 1 && sqNode.ZIndex == RowBandZ.Plant(2) && sq.TargetHandle == dH && sqNode.Sprite?.Body?.CurrentAnimation?.Name == "anim_jumpup",
            "state=" + sq.State + " timer=" + sq.StateTimer + " z=" + sqNode.ZIndex + " anim=" + sqNode.Sprite?.Body?.CurrentAnimation?.Name + " target=" + sq.TargetHandle);
        await CaptureAsync("p3_dolphin_prelaunch_t1");
        var tickBefore = rt.Tick;
        rt.Step();
        var hpBefore = dS.Health;
        Check("P3 SAME TICK Step -> RISING on the left: z 20 -> 23 (row2*10+3); timer 50; targetX=expectedAim < 360; anim_jumpup continues",
            rt.Tick == tickBefore + 1 && sq.State == SquashComponent.StateRising && sq.StateTimer == 50 && sqNode.ZIndex == RowBandZ.Particle(2) &&
            sq.SquashTargetX == expectedAim && sq.SquashTargetX < 360 && sqNode.Sprite?.Body?.CurrentAnimation?.Name == "anim_jumpup" && sq.TargetHandle == dH && dS.Health == hpBefore,
            "tick=" + tickBefore + "->" + rt.Tick + " state=" + sq.State + " timer=" + sq.StateTimer + " targetX=" + sq.SquashTargetX + " z=" + sqNode.ZIndex + " anim=" + sqNode.Sprite?.Body?.CurrentAnimation?.Name + " hp=" + dS.Health);
        await CaptureAsync("p3_dolphin_rising_t0");

        var allRaised = sqNode.ZIndex == RowBandZ.Particle(2);
        guard = 0;
        while (sq.State == SquashComponent.StateRising && sq.StateTimer > 20 && guard++ < 100)
        {
            rt.Step();
            if (sqNode.ZIndex != RowBandZ.Particle(2)) allRaised = false;
        }
        Check("P3 RISING apex is to the LEFT: x=expectedAim = SquashTargetX < plant start 360; y=" + F(sq.Y) + " (landingY 258-120=138); z=23 throughout",
            sq.State == SquashComponent.StateRising && sq.StateTimer == 20 && allRaised && Math.Abs(sq.X - expectedAim) < 0.01f && Math.Abs(sq.X - sq.SquashTargetX) < 0.01f && sq.X < 360f && Math.Abs(sq.Y - 138f) < 0.01f,
            "state=" + sq.State + " timer=" + sq.StateTimer + " x=" + F(sq.X) + " y=" + F(sq.Y) + " z=" + sqNode.ZIndex + " allRaised=" + allRaised);
        L("P3 rising-apex tick=" + rt.Tick + " x=" + F(sq.X) + " y=" + F(sq.Y) + " " + ZInfo(sqNode));
        await CaptureAsync("p3_dolphin_apex");

        guard = 0;
        while (sq.State == SquashComponent.StateRising && guard++ < 60) rt.Step();
        Check("P3 FALLING (timer 10) at left target: z still 23, anim_jumpdown, dolphin still alive before damage",
            sq.State == SquashComponent.StateFalling && sq.StateTimer == 10 && sqNode.ZIndex == RowBandZ.Particle(2) && sqNode.Sprite?.Body?.CurrentAnimation?.Name == "anim_jumpdown" && dS.Health == hpBefore,
            "state=" + sq.State + " timer=" + sq.StateTimer + " z=" + sqNode.ZIndex + " anim=" + sqNode.Sprite?.Body?.CurrentAnimation?.Name + " dHp=" + dS.Health);
        await CaptureAsync("p3_dolphin_falling_start");

        guard = 0;
        while (!sq.SquashDamageApplied && sq.State == SquashComponent.StateFalling && guard++ < 20) rt.Step();
        Check("P3 SQUASH HIT on the left dolphin at Falling timer 5: 1800 damage applied to the WalkingInPool target (500 HP killed)",
            sq.SquashDamageApplied && sq.State == SquashComponent.StateFalling && sq.StateTimer == 5 && sqNode.ZIndex == RowBandZ.Particle(2) && sq.SquashHitCount >= 1 && dS.Health == Math.Max(0, hpBefore - 1800) && !dS.IsAlive,
            "timer=" + sq.StateTimer + " hits=" + sq.SquashHitCount + " dHealth=" + dS.Health + "/" + hpBefore + " dAlive=" + dS.IsAlive + " z=" + sqNode.ZIndex);
        L("P3 damage tick=" + rt.Tick + " " + ZInfo(sqNode) + " dHealth=" + dS.Health + " dAlive=" + dS.IsAlive);
        await Frames(2);
        await CaptureAsync("p3_dolphin_hit");

        guard = 0;
        while (Snap(rt).Any(s => s.Handle == sqH) && guard++ < 30) rt.Step();
        Check("P3 water landing at timer 0: squash removed (pool cell), had stayed z=23 through Falling; RemovedOnWaterLanding=true",
            !Snap(rt).Any(s => s.Handle == sqH) && sq.SquashRemovedOnWaterLanding && sq.State == SquashComponent.StateFalling && guard <= 8 && guard >= 5,
            "guard=" + guard + " state=" + sq.State + " onWater=" + sq.SquashRemovedOnWaterLanding + " tick=" + rt.Tick);
        Check("P3 lilypad (untouched base plant) is still at z=20", lilyNode != null && lilyNode.ZIndex == RowBandZ.Plant(2), "lily=" + lilyNode?.ZIndex);

        scene.QueueFree();
        await Frames(3);
    }
}
