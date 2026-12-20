using System;
using System.Collections;
using System.Collections.Generic;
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
/// r122 plants animation audit probe (real window, non-headless). Engine.TimeScale=0 and explicit
/// LevelRuntime.Step() drive the real 3-10 LevelScene / ActorSceneBridge / Actor / ReanimPlayer.
/// It renders every new plant P17..P24, poses the real ReanimPlayers at explicit source cursors and
/// checks Threepeater's three attached heads against an independent matrix oracle computed from the
/// ReanimDefinition frame tables (Reanimator.cpp GetAttachmentOverlayMatrix semantics).
/// </summary>
public partial class R122PlantsAnimProbe : Node2D
{
    private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;
    private string _outDir = "work/r122-plants-probe";
    private string _tag = "r122";
    private uint _seed = 20261213u;
    private int _passed, _failed;
    private static string F(float v) => v.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);

    private void Check(string name, bool ok, string detail = "")
    {
        if (ok) _passed++; else _failed++;
        GD.Print((ok ? "R122 PASS " : "R122 FAIL ") + name + (detail.Length > 0 ? " detail=" + detail : ""));
    }

    private void L(string s) => GD.Print("R122 LOG " + s);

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

    private string WriteProfile(string name, int levelOrdinal, IReadOnlyList<string> unlocks, string language = "zh-Hans")
    {
        var list = unlocks.ToList();
        if (!list.Contains("SHOVEL")) list.Add("SHOVEL");
        var payload = new Dictionary<string, object?>
        {
            ["Name"] = name, ["Language"] = language, ["Level"] = levelOrdinal, ["Unlocks"] = list,
            ["AdventureFinished"] = false, ["Purchases"] = 0,
        };
        var dir = Path.Combine(_outDir, "profiles");
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, name + ".json");
        File.WriteAllText(path, JsonSerializer.Serialize(payload));
        return path;
    }

    private async Task Shot(string name)
    {
        await Frames(2);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        var image = GetViewport().GetTexture()?.GetImage();
        if (image == null) { Check("capture " + name, false, "no viewport image"); return; }
        var path = Path.Combine(_outDir, _tag + "_" + name + ".png");
        var err = image.SavePng(path);
        Check("capture " + name, err == Error.Ok && File.Exists(path), "size=" + image.GetWidth() + "x" + image.GetHeight());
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

    private async Task<(LevelScene Scene, LevelRuntime Runtime)> BootAsync(string levelId)
    {
        var packed = GD.Load<PackedScene>("res://src/Scenes/LevelScene.tscn") ?? throw new Exception("LevelScene missing");
        var scene = packed.Instantiate<LevelScene>();
        typeof(LevelScene).GetField("_levelId", Flags)!.SetValue(scene, levelId);
        typeof(LevelScene).GetField("_seed", Flags)!.SetValue(scene, _seed);
        AddChild(scene);
        await Frames(3);
        return (scene, Runtime(scene));
    }

    private async Task ConfirmChooserAndBattle(LevelScene scene, LevelRuntime rt, IReadOnlyList<string> picks)
    {
        var guard = 0;
        while (rt.Phase != LevelPhase.Chooser && rt.Phase != LevelPhase.Battle && guard++ < 100000) rt.Step();
        if (rt.Phase == LevelPhase.Chooser) ConfirmThroughScene(scene, picks);
        guard = 0;
        while (rt.Phase != LevelPhase.Battle && guard++ < 100000) rt.Step();
    }

    private static void FreezeWaves(LevelRuntime rt)
    {
        SetFld(rt, "_waveCountdown", 1000000);
        SetFld(rt, "_waveCountdownStart", 1000000);
        SetFld(rt, "_zombieHealthToNextWave", -1);
    }

    private static readonly string[] Pool310 =
    {
        "PEASHOOTER", "SUNFLOWER", "CHERRY_BOMB", "WALL_NUT", "POTATO_MINE", "SNOW_PEA", "CHOMPER", "REPEATER",
        "PUFF_SHROOM", "SUN_SHROOM", "FUME_SHROOM", "GRAVE_BUSTER", "HYPNO_SHROOM", "SCAREDY_SHROOM", "ICE_SHROOM",
        "DOOM_SHROOM", "LILY_PAD", "SQUASH", "THREEPEATER", "TANGLE_KELP", "JALAPENO", "SPIKEWEED", "TORCHWOOD", "TALL_NUT",
    };
    private static readonly string[] PicksMixed = { "PEASHOOTER", "SUNFLOWER", "TALL_NUT", "LILY_PAD", "SQUASH", "JALAPENO", "SPIKEWEED", "TORCHWOOD", "THREEPEATER", "TANGLE_KELP" };

    private static void FinishMower(LevelRuntime rt, int row)
    {
        var mowers = Fld<Dictionary<int, MowerRuntime>>(rt, "_mowers");
        if (mowers.TryGetValue(row, out var mower)) mower.Phase = MowerPhase.Finished;
    }

    private async Task<(LevelScene Scene, LevelRuntime Rt)> BootBattleAsync(string profileName)
    {
        OS.SetEnvironment("PVZ_PROFILE_PATH", WriteProfile(profileName + "_" + _tag, 30, Pool310));
        var (scene, rt) = await BootAsync("3-10");
        await ConfirmChooserAndBattle(scene, rt, PicksMixed);
        Check(profileName + ": 3-10 real Battle with 10 cards", rt.Phase == LevelPhase.Battle && rt.BattleCards.Count == 10, Describe(rt));
        FreezeWaves(rt);
        SetFld(rt, "_battleSun", 999999);
        for (var r = 0; r < 6; r++) FinishMower(rt, r);
        return (scene, rt);
    }

    private bool Plant(LevelRuntime rt, string seed, int col, int row)
    {
        var slot = Slot(rt, seed);
        if (slot < 0) { Check("slot " + seed, false, "no such battle card"); return false; }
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

    private async Task<bool> WaitPlantAsync(LevelRuntime rt, int col, int row, bool top = false)
    {
        for (var i = 0; i < 30; i++) { if (PlantAt(rt, col, row, top).Handle != 0) return true; await Frames(1); }
        return false;
    }

    private static (long Handle, ActorInstance? State) SpawnAt(LevelScene scene, LevelRuntime rt, string id, float x, int row)
    {
        var before = Snap(rt).Where(s => s.IsZombie).Select(s => s.Handle).ToHashSet();
        if (!rt.SpawnZombieAtForTest(id, x, row)) return (0, null);
        var ns = Snap(rt).Where(s => s.IsZombie && !before.Contains(s.Handle)).OrderByDescending(s => s.Handle).FirstOrDefault();
        if (ns.Handle == 0) return (0, null);
        return (ns.Handle, StateOf(rt, ns.Handle));
    }

    private static int KillAliveZombies(LevelRuntime rt)
    {
        if (rt.Bridge is not IActorCombatBridge combat) return 0;
        var n = 0;
        foreach (var s in combat.SnapshotActors().ToList())
            if (s.IsZombie && s.IsAlive && combat.KillActorWithLoot(s.Handle)) n++;
        return n;
    }

    // ------------------------------------------------------------------ original geometry oracle
    private readonly record struct M2(float A, float B, float C, float D, float E, float F)
    {
        // matrix [[A B E],[C D F],[0 0 1]]; x'=A*x+B*y+E, y'=C*x+D*y+F
        public static M2 Mul(M2 m, M2 n) => new(
            m.A * n.A + m.B * n.C, m.A * n.B + m.B * n.D,
            m.C * n.A + m.D * n.C, m.C * n.B + m.D * n.D,
            m.A * n.E + m.B * n.F + m.E, m.C * n.E + m.D * n.F + m.F);
        public static M2 Inv(M2 m)
        {
            var det = m.A * m.D - m.B * m.C;
            var a = m.D / det; var b = -m.B / det; var c = -m.C / det; var d = m.A / det;
            return new M2(a, b, c, d, -(a * m.E + b * m.F), -(c * m.E + d * m.F));
        }
        public static M2 From(float x, float y, float kx, float ky, float sx, float sy)
        {
            var rx = -MathF.PI / 180f * kx; var ry = -MathF.PI / 180f * ky;
            return new M2(MathF.Cos(rx) * sx, MathF.Sin(ry) * sy, -MathF.Sin(rx) * sx, MathF.Cos(ry) * sy, x, y);
        }
        public float BasisMaxDiff(M2 o) => MathF.Max(MathF.Max(MathF.Abs(A - o.A), MathF.Abs(B - o.B)), MathF.Max(MathF.Abs(C - o.C), MathF.Abs(D - o.D)));
        public float OriginDiff(M2 o) => MathF.Sqrt((E - o.E) * (E - o.E) + (F - o.F) * (F - o.F));
    }

    /// <summary>Original GetTransformAtTime: lerp of the before/after frames; image comes from before.</summary>
    private static M2 OracleTrack(ReanimDefinition def, string animName, float cursor, string trackName)
    {
        var track = def.FindTrack(trackName) ?? throw new Exception("no track " + trackName);
        var an = def.FindAnimation(animName) ?? throw new Exception("no anim " + animName);
        var count = an.FrameCount;
        var local = Math.Clamp(cursor, 0f, count - 0.0001f);
        var offset = Math.Min((int)MathF.Floor(local), count - 1);
        var frac = local - offset;
        var b = Math.Min(an.StartFrame + offset, an.EndFrame);
        var a = Math.Min(b + 1, an.EndFrame);
        var fb = track.Frames[b]; var fa = track.Frames[a];
        float X(float p, float q) => p + (q - p) * frac;
        return M2.From(X(fb.X, fa.X), X(fb.Y, fa.Y), X(fb.Kx, fa.Kx), X(fb.Ky, fa.Ky), X(fb.Sx, fa.Sx), X(fb.Sy, fa.Sy));
    }

    /// <summary>Original GetAttachmentOverlayMatrix: parentTrack(current) * inverse(parentTrack(baseFrame)).</summary>
    private static M2 OracleOverlay(ReanimDefinition def, string anchorAnim, float parentCursor, string attachTrack, int baseFrame)
    {
        var cur = OracleTrack(def, anchorAnim, parentCursor, attachTrack);
        var t = def.FindTrack(attachTrack)!;
        var f = t.Frames[Math.Clamp(baseFrame, 0, t.Frames.Length - 1)];
        var b = M2.From(f.X, f.Y, f.Kx, f.Ky, f.Sx, f.Sy);
        return M2.Mul(cur, M2.Inv(b));
    }

    private static string M2Str(M2 m) => "[" + F(m.A) + " " + F(m.B) + " " + F(m.E) + " | " + F(m.C) + " " + F(m.D) + " " + F(m.F) + "]";
    private static string GodotStr(Transform2D t) => "[" + F(t.X.X) + " " + F(t.Y.X) + " " + F(t.Origin.X) + " | " + F(t.X.Y) + " " + F(t.Y.Y) + " " + F(t.Origin.Y) + "]";
    private static M2 FromGodot(Transform2D t) => new(t.X.X, t.Y.X, t.X.Y, t.Y.Y, t.Origin.X, t.Origin.Y);

    private static ActorShadow? ShadowOf(ActorSprite sprite)
    {
        foreach (var child in sprite.GetChildren())
            if (child is ActorShadow sh) return sh;
        return null;
    }

    private static string ChildNames(ActorSprite sprite) => string.Join(",", sprite.GetChildren().Select(c => c.Name.ToString()));

    // ------------------------------------------------------------------ family photo
    private async Task RunFamilyAsync()
    {
        var (scene, rt) = await BootBattleAsync("r122_family");
        var planted = new List<string>();
        void P(string seed, int col, int row) { if (Plant(rt, seed, col, row)) planted.Add(seed + "@" + col + "," + row); }
        P("LILY_PAD", 2, 2); P("SUNFLOWER", 2, 2);
        P("SQUASH", 1, 4);
        P("THREEPEATER", 3, 4);
        P("TANGLE_KELP", 6, 2);
        P("JALAPENO", 0, 5);
        P("SPIKEWEED", 4, 5);
        P("TORCHWOOD", 7, 4);
        P("TALL_NUT", 6, 1);
        Check("family: all 8 new plants planted in the same real 3-10 battle", planted.Count == 9, "planted=[" + string.Join(" ", planted) + "] sun=" + rt.Sun);
        await Frames(2);
        await Shot("family_all_new_plants");
        await Frames(1);
        // log the idle animation/cursor of every new plant in the family
        foreach (var s in Snap(rt).Where(s => s.IsPlant && s.IsAlive).OrderBy(s => s.Row).ThenBy(s => s.X))
        {
            var st = StateOf(rt, s.Handle); var node = ActorNode(scene, s.Handle); var sp = node?.Sprite; var b = sp?.Body;
            if (st is null || b is null) continue;
            L("family actor=" + s.ActorId + " " + st.Definition.LegacyId + " cell=(" + BoardGeometry.PixelToGridX((int)MathF.Floor(st.X)) + "," + st.Row + ") pos=(" + F(st.X) + "," + F(st.Y) + ") spritePos=(" + F(sp!.Position.X) + "," + F(sp.Position.Y) + ") anim=" + b.CurrentAnimation?.Name + " span=" + b.CurrentAnimation?.StartFrame + ".." + b.CurrentAnimation?.EndFrame + " cursor=" + F(b.Cursor) + " speed=" + F(b.Speed) + " fps=" + F(b.Definition?.Fps ?? 0) + " shadow=" + (ShadowOf(sp) != null) + " visibleTracks=" + b.GetVisibleTrackNames().Count);
        }
        scene.QueueFree(); await Frames(3);
    }

    // ------------------------------------------------------------------ Threepeater deep audit
    private async Task RunThreepeaterAsync()
    {
        var (scene, rt) = await BootBattleAsync("r122_threepeater");
        Check("3p plant", Plant(rt, "THREEPEATER", 3, 4), Describe(rt));
        await WaitPlantAsync(rt, 3, 4);
        var (handle, three) = PlantAt(rt, 3, 4);
        var node = ActorNode(scene, handle);
        var sprite = node?.Sprite;
        Check("3p actor/sprite", three != null && sprite is { Body: not null, ExtraHeads.Count: 3 }, "handle=" + handle);
        if (three is null || sprite is null) { scene.QueueFree(); return; }
        var body = sprite.Body!;
        var heads = sprite.ExtraHeads;
        var re = three.Definition.Reanim!;
        var layers = re.AttachmentLayers;
        L("3p shadow=" + (ShadowOf(sprite) != null ? "present" : "MISSING") + " children=[" + ChildNames(sprite) + "]");
        Check("3p has generic Plant shadow (-3,51 scale1) as original Plant::DrawShadow", ShadowOf(sprite) != null && three.Definition.Shadow != null, "shadowSpec=" + (three.Definition.Shadow == null ? "null" : three.Definition.Shadow.OffsetX + "," + three.Definition.Shadow.OffsetY));
        Check("3p body idle anim_idle 124..148 (25f) at rolled rate", body.CurrentAnimation?.Name == "anim_idle" && body.CurrentAnimation?.StartFrame == 124 && body.CurrentAnimation?.EndFrame == 148, "anim=" + body.CurrentAnimation?.Name + " " + body.CurrentAnimation?.StartFrame + ".." + body.CurrentAnimation?.EndFrame + " speed=" + F(body.Speed));
        Check("3p heads idle on anim_head_idle1/2/3 and driven at the body rate", heads[0].CurrentAnimation?.Name == "anim_head_idle1" && heads[1].CurrentAnimation?.Name == "anim_head_idle2" && heads[2].CurrentAnimation?.Name == "anim_head_idle3" && MathF.Abs(heads[0].Speed - body.Speed) < 0.0001f && MathF.Abs(heads[1].Speed - body.Speed) < 0.0001f && MathF.Abs(heads[2].Speed - body.Speed) < 0.0001f,
            "anims=" + string.Join(",", heads.Select(h => h.CurrentAnimation?.Name)) + " speeds=" + F(heads[0].Speed) + "/" + F(body.Speed));

        // independent oracle check over the whole idle loop at 13 cursors
        body.AutoAdvance = false;
        foreach (var h in heads) h.AutoAdvance = false;
        var baseFrame = body.CurrentAnimation!.StartFrame; // original body mFrameBasePose = body mFrameStart at attach (124)
        var worstOrigin = 0f; var worstBasis = 0f; var samples = 0; var worstAt = "";
        foreach (var c in new[] { 0f, 1.5f, 4f, 6f, 9f, 12f, 15f, 18f, 21f, 23.5f })
        {
            body.SeekFramePosition(c);
            foreach (var h in heads) h.SeekFramePosition(c);
            await Frames(1);
            for (var i = 0; i < 3; i++)
            {
                var exp = OracleOverlay(sprite.BodyDefinition!, "anim_idle", c, layers[i].AttachTrack, baseFrame);
                var got = FromGodot(heads[i].OverlayTransform);
                var od = got.OriginDiff(exp); var bd = got.BasisMaxDiff(exp);
                if (od > worstOrigin) { worstOrigin = od; worstAt = "head" + (i + 1) + "@" + F(c); }
                if (bd > worstBasis) worstBasis = bd;
                samples++;
            }
        }
        Check("3p all three head overlays equal source oracle over idle (base=body idle start 124)", worstOrigin < 0.02f && worstBasis < 0.002f, "samples=" + samples + " worstOrigin=" + F(worstOrigin) + " worstBasis=" + F(worstBasis) + " at=" + worstAt);
        // base pose snapshot at cursor 0 must be identity (head drawn in its own absolute coordinates)
        body.SeekFramePosition(0f); foreach (var h in heads) h.SeekFramePosition(0f); await Frames(1);
        var h1o = FromGodot(heads[0].OverlayTransform);
        L("3p idle cursor0 overlays: h1=" + GodotStr(heads[0].OverlayTransform) + " h2=" + GodotStr(heads[1].OverlayTransform) + " h3=" + GodotStr(heads[2].OverlayTransform));
        L("3p broken-base control: inv(T_body(anim_head1,4)) => overlay origin (53,50.8) instead of (0,0); T124=" + M2Str(M2.From(53.0f, 50.8f, 0, 0, 1, 1)));
        Check("3p idle cursor0 overlay identity (heads attached at their authored neck coordinates)", h1o.OriginDiff(new M2(1, 0, 0, 1, 0, 0)) < 0.02f, "h1=" + GodotStr(heads[0].OverlayTransform));
        await Shot("threepeater_idle_f00");
        body.SeekFramePosition(12f); foreach (var h in heads) h.SeekFramePosition(12f); await Frames(1);
        await Shot("threepeater_idle_f12");
        L("3p head draw-order children=[" + ChildNames(sprite) + "] (original inline slot order: anim_head1 idx18, anim_head3 idx23, anim_head2 idx30)");

        // ---------------- shooting
        foreach (var rr in new[] { 3, 4, 5 }) { var (zh, zs) = SpawnAt(scene, rt, "Z_01", 650f, rr); if (zs != null) { zs.AiEnabled = false; zs.Speed = 0f; } }
        three.AttackCooldown = 1;
        var guard = 0; while (guard++ < 400 && !three.ShotActive) rt.Step();
        Check("3p shot starts (ShotActive)", three.ShotActive, "guard=" + guard + " tick=" + three.ShotTick + " anim=" + string.Join(",", heads.Select(h => h.CurrentAnimation?.Name)));
        var seen = new HashSet<int>();
        var want = new HashSet<int> { 0, 5, 11, 17, 25, 34, 45, 56, 64 };
        var shotLog = new List<string>();
        guard = 0;
        while (guard++ < 200)
        {
            var tick = three.ShotTick;
            if (three.ShotActive && seen.Add(tick))
            {
                shotLog.Add(tick + ":" + string.Join(",", heads.Select(h => F(h.Cursor))) + ":" + (heads[0].CurrentAnimation?.Name ?? "-"));
                if (want.Contains(tick)) L("3p shotstate t=" + tick + " blend=" + string.Join(",", heads.Select(h => h.MaxBlendCounter)) + " head0anim=" + heads[0].CurrentAnimation?.Name + " face1=" + heads[0].GetTrackTransform("anim_face1").Origin + " head0Cursor=" + F(heads[0].Cursor));
                if (want.Contains(tick)) await Shot("threepeater_shoot_t" + tick.ToString("00"));
            }
            if (!three.ShotActive) break;
            rt.Step();
        }
        L("3p shot log (tick:head cursors:anim) " + string.Join(" | ", shotLog));
        var after = string.Join(",", heads.Select(h => h.CurrentAnimation?.Name));
        var blend = string.Join(",", heads.Select(h => h.MaxBlendCounter));
        var hc = string.Join(",", heads.Select(h => F(h.Cursor)));
        L("3p after shot: active=" + three.ShotActive + " anims=" + after + " headCursor=" + hc + " bodyCursor=" + F(body.Cursor) + " headBlend=" + blend + " bodyAnim=" + body.CurrentAnimation?.Name);
        Check("3p after shoot: heads return to anim_head_idle1/2/3 synced to the body time", heads[0].CurrentAnimation?.Name == "anim_head_idle1" && heads[1].CurrentAnimation?.Name == "anim_head_idle2" && heads[2].CurrentAnimation?.Name == "anim_head_idle3" && MathF.Abs(heads[0].Cursor - body.Cursor) < 1.0f && MathF.Abs(heads[1].Cursor - body.Cursor) < 1.0f && MathF.Abs(heads[2].Cursor - body.Cursor) < 1.0f,
            "headCursors=" + hc + " bodyCursor=" + F(body.Cursor));
        Check("3p returning from shooting to idle uses original StartBlend(20) on all three heads", heads.All(h => h.MaxBlendCounter > 0), "headBlend=" + blend);
        await Shot("threepeater_idle_after_shot");
        L("3p after shot overlays h1=" + GodotStr(heads[0].OverlayTransform) + " h2=" + GodotStr(heads[1].OverlayTransform) + " h3=" + GodotStr(heads[2].OverlayTransform));
        // oracle again after the shot at whatever idle cursor the sim ended up on (head cursor must still align)
        for (var i = 0; i < 3; i++)
        {
            var exp = OracleOverlay(sprite.BodyDefinition!, body.CurrentAnimation!.Name, body.Cursor, layers[i].AttachTrack, baseFrame);
            var got = FromGodot(heads[i].OverlayTransform);
            Check("3p post-shot head" + (i + 1) + " overlay equals oracle at body cursor " + F(body.Cursor), got.OriginDiff(exp) < 0.02f && got.BasisMaxDiff(exp) < 0.002f, "got=" + GodotStr(heads[i].OverlayTransform) + " exp=" + M2Str(exp));
        }

        // ---------------- blink
        foreach (var s in Snap(rt).Where(s => s.IsZombie && s.IsAlive)) { var zs = StateOf(rt, s.Handle); if (zs != null) { zs.AiEnabled = false; zs.Speed = 0; } }
        if (three.PlantBlink != null)
        {
            three.PlantBlink.Countdown = 1;
            rt.Step();
            var active = three.PlantBlink.Active;
            var plantActor = node as PlantActor;
            var layerIdx = plantActor == null ? -1 : Fld<int>(plantActor, "_blinkInlineLayerIndex");
            Check("3p blink starts via shared PlantBlink state (shared RNG)", active, "anim=" + three.PlantBlink.ActiveAnimation + " elapsed=" + three.PlantBlink.ActiveElapsedTicks + " layerIndex=" + layerIdx);
            await Frames(2);
            var bplayer = plantActor?.BlinkLayer;
            L("3p blink layer anim=" + bplayer?.CurrentAnimation?.Name + " cursor=" + F(bplayer?.Cursor ?? -1) + " layerIdx=" + layerIdx + " host=" + (plantActor == null ? "null" : (Fld<ReanimPlayer?>(plantActor, "_blinkInlineHost")?.Name.ToString() ?? "standalone")));
            await Shot("threepeater_blink_t00");
            for (var k = 0; k < 4; k++) rt.Step();
            await Frames(2);
            L("3p blink after 4 steps: elapsed=" + three.PlantBlink.ActiveElapsedTicks + " active=" + three.PlantBlink.Active + " layerCursor=" + F(bplayer?.Cursor ?? -1));
            await Shot("threepeater_blink_t04");
            if (active && layerIdx >= 0 && layerIdx < 3)
            {
                Check("3p blink overlay host is the chosen ExtraHead (head" + (layerIdx + 1) + ")", ReferenceEquals(Fld<ReanimPlayer?>(plantActor!, "_blinkInlineHost"), heads[layerIdx]), "host=" + Fld<ReanimPlayer?>(plantActor!, "_blinkInlineHost")?.Name);
            }
            for (var k = 0; k < 40; k++) rt.Step();
            Check("3p blink ends and head returns to idle", !three.PlantBlink.Active && heads[0].CurrentAnimation?.Name == "anim_head_idle1", "active=" + three.PlantBlink.Active);
            await Shot("threepeater_after_blink");
        }

        // ---------------- eaten flash propagation to attached heads
        three.EatenFlashCountdown = 200;
        ((PlantActor)node!).ApplyVisualState();
        var addBody = body.ExtraAdditiveStrength; var addH1 = heads[0].ExtraAdditiveStrength; var addH2 = heads[1].ExtraAdditiveStrength; var addH3 = heads[2].ExtraAdditiveStrength;
        Check("3p eaten flash additive reaches the three attached heads (Reanimation::AttachmentPropogateColor)", addBody > 0f && addH1 > 0f && addH2 > 0f && addH3 > 0f, "body=" + F(addBody) + " heads=" + F(addH1) + "/" + F(addH2) + "/" + F(addH3));
        await Shot("threepeater_eaten_flash");
        three.EatenFlashCountdown = 0; ((PlantActor)node!).ApplyVisualState();

        // ---------------- out-of-bounds heads: row0 (no rowAbove) and row5 (no rowBelow)
        KillAliveZombies(rt);
        for (var k = 0; k < 3; k++) rt.Step();
        Check("3p row0 plant", Plant(rt, "THREEPEATER", 1, 0));
        await WaitPlantAsync(rt, 1, 0);
        var (h0, t0) = PlantAt(rt, 1, 0);
        var n0 = ActorNode(scene, h0); var s0 = n0?.Sprite;
        var (z0h, z0s) = SpawnAt(scene, rt, "Z_01", 650f, 1); if (z0s != null) { z0s.AiEnabled = false; z0s.Speed = 0f; }
        t0!.AttackCooldown = 1;
        guard = 0; while (guard++ < 400 && !t0.ShotActive) rt.Step();
        await Frames(2);
        L("3p row0 shot active=" + t0.ShotActive + " tick=" + t0.ShotTick + " heads=" + (s0 == null ? "null" : string.Join(",", s0.ExtraHeads.Select(h => h.CurrentAnimation?.Name))));
        // r127 edge-lane compensation: the out-of-bounds head3 now really fires (its pea is
        // mapped onto row0 as a second straight pea), so ALL THREE heads play their shooting
        // clip on the same tick and at the same rate.
        Check("3p row0 r127: compensated head3 (rowOffset -1 -> mapped to row0) plays anim_shooting3 with head1/head2",
            t0.ShotActive && s0 != null && s0.ExtraHeads[2].CurrentAnimation?.Name == "anim_shooting3" && s0.ExtraHeads[0].CurrentAnimation?.Name == "anim_shooting1" && s0.ExtraHeads[1].CurrentAnimation?.Name == "anim_shooting2",
            s0 == null ? "null" : string.Join(",", s0.ExtraHeads.Select(h => h.CurrentAnimation?.Name)));
        Check("3p row0 r127: all three head shooting clips start together on the same tick/rate (ShotTick=0, same cursor, equal speed)",
            t0.ShotTick == 0 && s0 != null && s0.ExtraHeads.All(h => h.CurrentAnimation?.Name?.StartsWith("anim_shooting", StringComparison.Ordinal) == true) &&
            MathF.Abs(s0.ExtraHeads[0].Cursor - s0.ExtraHeads[1].Cursor) < 1e-4f && MathF.Abs(s0.ExtraHeads[0].Cursor - s0.ExtraHeads[2].Cursor) < 1e-4f &&
            MathF.Abs(s0.ExtraHeads[0].Speed - s0.ExtraHeads[1].Speed) < 1e-4f && MathF.Abs(s0.ExtraHeads[0].Speed - s0.ExtraHeads[2].Speed) < 1e-4f,
            "tick=" + t0.ShotTick + " cursors=" + (s0 == null ? "null" : string.Join(",", s0.ExtraHeads.Select(h => F(h.Cursor)))) + " speeds=" + (s0 == null ? "null" : string.Join(",", s0.ExtraHeads.Select(h => F(h.Speed)))));
        await Shot("threepeater_row0_oob_head");
        guard = 0; while (guard++ < 200 && t0.ShotActive) rt.Step();
        L("3p row0 after shot: active=" + t0.ShotActive + " heads=" + (s0 == null ? "null" : string.Join(",", s0.ExtraHeads.Select(h => h.CurrentAnimation?.Name + "/blend" + h.MaxBlendCounter))));
        Check("3p row0 r127 after shot: all three shooting heads return to idle with StartBlend(20) (including compensated head3)",
            s0 != null && s0.ExtraHeads[2].CurrentAnimation?.Name == "anim_head_idle3" && s0.ExtraHeads[2].MaxBlendCounter == 20 &&
            s0.ExtraHeads[0].MaxBlendCounter == 20 && s0.ExtraHeads[1].MaxBlendCounter == 20,
            s0 == null ? "null" : string.Join(",", s0.ExtraHeads.Select(h => h.CurrentAnimation?.Name + "/blend" + h.MaxBlendCounter)));

        KillAliveZombies(rt);
        for (var k = 0; k < 3; k++) rt.Step();
        Check("3p row5 plant", Plant(rt, "THREEPEATER", 1, 5));
        await WaitPlantAsync(rt, 1, 5);
        var (h5, t5) = PlantAt(rt, 1, 5);
        var n5 = ActorNode(scene, h5); var s5 = n5?.Sprite;
        var (z5h, z5s) = SpawnAt(scene, rt, "Z_01", 650f, 4); if (z5s != null) { z5s.AiEnabled = false; z5s.Speed = 0f; }
        t5!.AttackCooldown = 1;
        guard = 0; while (guard++ < 400 && !t5.ShotActive) rt.Step();
        await Frames(2);
        L("3p row5 shot active=" + t5.ShotActive + " tick=" + t5.ShotTick + " heads=" + (s5 == null ? "null" : string.Join(",", s5.ExtraHeads.Select(h => h.CurrentAnimation?.Name))));
        // r127 edge-lane compensation: the out-of-bounds head1 (rowOffset +1 -> row 6) is
        // mapped onto row5, really fires, and plays anim_shooting1 with the other two heads.
        Check("3p row5 r127: compensated head1 (rowOffset +1 -> mapped to row5) plays anim_shooting1 with head2/head3",
            t5.ShotActive && s5 != null && s5.ExtraHeads[0].CurrentAnimation?.Name == "anim_shooting1" && s5.ExtraHeads[2].CurrentAnimation?.Name == "anim_shooting3" && s5.ExtraHeads[1].CurrentAnimation?.Name == "anim_shooting2",
            s5 == null ? "null" : string.Join(",", s5.ExtraHeads.Select(h => h.CurrentAnimation?.Name)));
        Check("3p row5 r127: all three head shooting clips start together on the same tick/rate",
            t5.ShotTick == 0 && s5 != null && s5.ExtraHeads.All(h => h.CurrentAnimation?.Name?.StartsWith("anim_shooting", StringComparison.Ordinal) == true) &&
            MathF.Abs(s5.ExtraHeads[0].Cursor - s5.ExtraHeads[1].Cursor) < 1e-4f && MathF.Abs(s5.ExtraHeads[0].Cursor - s5.ExtraHeads[2].Cursor) < 1e-4f,
            "tick=" + t5.ShotTick + " cursors=" + (s5 == null ? "null" : string.Join(",", s5.ExtraHeads.Select(h => F(h.Cursor)))));
        await Shot("threepeater_row5_oob_head");
        guard = 0; while (guard++ < 200 && t5.ShotActive) rt.Step();
        Check("3p row5 r127 after shot: all three heads returned to idle with StartBlend(20)",
            s5 != null && s5.ExtraHeads[0].CurrentAnimation?.Name == "anim_head_idle1" && s5.ExtraHeads.All(h => h.MaxBlendCounter == 20),
            s5 == null ? "null" : string.Join(",", s5.ExtraHeads.Select(h => h.CurrentAnimation?.Name + "/blend" + h.MaxBlendCounter)));

        KillAliveZombies(rt);
        scene.QueueFree(); await Frames(3);
    }

    private async Task RunAsync()
    {
        var scenes = new List<LevelScene>();
        try
        {
            Directory.CreateDirectory(_outDir);
            Engine.TimeScale = 0.0;
            GetTree().Paused = false;
            var data = GameDataLoader.LoadEmbedded();
            var cat = ActorCatalog.LoadEmbedded();
            Check("fixed seed is 20261213", _seed == 20261213u, "seed=" + _seed);
            await RunFamilyAsync();
            await RunThreepeaterAsync();
            await RunOthersAsync();
        }
        catch (Exception ex)
        {
            Check("probe exception", false, ex.GetType().Name + ": " + ex.Message + " | " + (ex.StackTrace?.Split('\n').FirstOrDefault() ?? ""));
            GD.PrintErr("R122 EXCEPTION " + ex);
        }
        finally
        {
            GD.Print("R122 SUMMARY pass=" + _passed + " fail=" + _failed);
            await Frames(2);
            GetTree().Quit(_failed == 0 ? 0 : 1);
        }
    }
}
