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

namespace PVZGodotZP.Dev;

/// <summary>
/// r87 probe (work copy only): real Windows window 800x600, real LevelScene / ActorSceneBridge /
/// LevelRuntime.Step 100Hz. A: controlled Z_01 grave rise proves the clip is one world-Y line
/// (pixels kept above the line are bit-identical to the unclipped frame; below is gone), every
/// tick. B: real 2-9 SpawnZombiesFromGraves (11 risers / 11 zombie_rise systems) checks the
/// Zombie::GetPosYBasedOnRow -30 particle centres and per-tick world clip on live risers.
/// C: real 2-9 planted FUME_SHROOM kills a real Z_07 through Fume's real HitsShieldAndBody shots:
/// door still 820 HP when the body reaches 0 -> DropShieldAtDeath/depleted arms/head particle,
/// 39/33-frame anim_death at 24..30 fps -> hold100 -> fade -> removed at animTicks+99 (>202).
/// D: real 1-5 (wall-nut bowling) boots and steps in the real window with the new data.
/// </summary>
public partial class R87ClipZ07Probe : Node
{
    private const BindingFlags F = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;
    private string _out = "out";
    private string _only = "all";
    private int _checks;
    private int _fails;
    private readonly List<string> _summary = new();

    private static T? Field<T>(object o, string n) where T : class => (T?)o.GetType().GetField(n, F)?.GetValue(o);
    private static object? Raw(object o, string n) => o.GetType().GetField(n, F)?.GetValue(o);
    private static void SetField(object o, string n, object? v) => (o.GetType().GetField(n, F) ?? throw new Exception("missing field " + n)).SetValue(o, v);

    private void Log(string s)
    {
        GD.Print("R87 " + s);
        _summary.Add(s);
    }

    private void Check(string name, bool ok, string detail = "")
    {
        _checks++;
        if (!ok) _fails++;
        Log((ok ? "CHECK-OK   " : "CHECK-FAIL ") + name + (detail.Length > 0 ? " | " + detail : ""));
    }

    private static bool Near(float a, float b, float eps = 0.001f) => MathF.Abs(a - b) <= eps;

    public override void _Ready()
    {
        foreach (var a in OS.GetCmdlineUserArgs())
        {
            if (a.StartsWith("--out=", StringComparison.Ordinal)) _out = a[6..];
            if (a.StartsWith("--only=", StringComparison.Ordinal)) _only = a[7..];
        }
        if (!Path.IsPathRooted(_out)) _out = Path.Combine(ProjectSettings.GlobalizePath("res://"), _out);
        Directory.CreateDirectory(_out);
        Directory.CreateDirectory(Path.Combine(_out, "profiles"));
        GD.Print($"R87 PROBE start out={_out} only={_only} display={DisplayServer.GetName()} window={DisplayServer.WindowGetSize()} renderer={RenderingServer.GetCurrentRenderingMethod()}");
        _ = RunAsync();
    }

    private async Task Frames(int n = 1)
    {
        for (var i = 0; i < n; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    private async Task<Image?> Capture(string? file = null)
    {
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        var im = GetViewport().GetTexture()?.GetImage();
        if (im is null) { Log("CAPTURE NULL " + file); return null; }
        if (im.GetFormat() != Image.Format.Rgba8) im.Convert(Image.Format.Rgba8);
        if (file is not null)
        {
            var p = Path.Combine(_out, file);
            var err = im.SavePng(p);
            Log($"SHOT {file} err={err} {im.GetWidth()}x{im.GetHeight()}");
        }
        return im;
    }

    private sealed class Booted
    {
        public LevelScene Lv = null!;
        public LevelRuntime Rt = null!;
        public ActorSceneBridge Bridge = null!;
        public IActorCombatBridge Combat => Bridge;
        public LevelAudioBridge? Audio;
    }

    private string WriteProfile(string name, int level)
    {
        var data = GameDataLoader.LoadEmbedded();
        var unlocks = data.Plants.Select(p => p.Id).Append("SHOVEL").Distinct().ToList();
        var payload = new Dictionary<string, object?>
        {
            ["Name"] = "R87ClipZ07", ["Language"] = "en", ["Level"] = level, ["Unlocks"] = unlocks,
            ["AdventureFinished"] = false, ["Purchases"] = 0, ["Coins"] = 0, ["CoinsEarnedTotal"] = 0,
            ["DidntPurchasePacketUpgrade"] = 0, ["UseSeq"] = 1,
        };
        var path = Path.Combine(_out, "profiles", name + ".json");
        File.WriteAllText(path, JsonSerializer.Serialize(payload));
        return path;
    }

    private async Task<Booted> NewBattle(string name, string levelId, int levelNumber, string[] wants, bool seekToBattle = false)
    {
        OS.SetEnvironment("PVZ_PROFILE_PATH", WriteProfile(name, levelNumber));
        Engine.TimeScale = 0;
        GetTree().Paused = false;
        var ps = GD.Load<PackedScene>("res://src/Scenes/LevelScene.tscn") ?? throw new Exception("missing LevelScene");
        var lv = ps.Instantiate<LevelScene>();
        typeof(LevelScene).GetField("_levelId", F)!.SetValue(lv, levelId);
        AddChild(lv);
        await Frames(3);
        var rt = Field<LevelRuntime>(lv, "_runtime") ?? throw new Exception("missing runtime " + levelId);
        if (seekToBattle && rt.Phase == LevelPhase.Intro) rt.SeekTo(rt.BattleStartTick);
        var confirmed = false;
        var guard = 0;
        while (rt.Phase != LevelPhase.Battle && guard++ < 120000)
        {
            if (rt.Phase == LevelPhase.Intro && rt.DaveTimelineFrozen) { rt.DevSkipDaveToIdle(); continue; }
            if (rt.Phase == LevelPhase.Chooser)
            {
                if (confirmed) break;
                var pool = rt.ChooserPoolSeedIds.ToList();
                var required = Math.Max(1, rt.ChooserRequiredCount);
                var picks = new List<string>();
                foreach (var w in wants)
                {
                    var m = pool.FirstOrDefault(x => string.Equals(x, w, StringComparison.OrdinalIgnoreCase));
                    if (m != null && !picks.Contains(m, StringComparer.OrdinalIgnoreCase)) picks.Add(m);
                }
                foreach (var id in pool)
                {
                    if (picks.Count >= required) break;
                    if (!picks.Contains(id, StringComparer.OrdinalIgnoreCase)) picks.Add(id);
                }
                if (picks.Count > required) picks = picks.Take(required).ToList();
                Log($"CHOOSER {levelId} pool=[{string.Join(",", pool)}] picks=[{string.Join(",", picks)}] required={required}");
                rt.ConfirmChooser(picks.ToArray());
                confirmed = true;
                continue;
            }
            rt.Step();
        }
        if (rt.Phase != LevelPhase.Battle)
            throw new Exception($"never reached Battle {levelId} phase={rt.Phase} tick={rt.TimelineTick}");
        await Frames(2);
        SetField(rt, "_waveCountdown", 10_000_000);
        SetField(rt, "_zombieHealthToNextWave", -1);
        SetField(rt, "_hugeWaveCountdown", 0);
        SetField(rt, "_finalWaveCueCountdown", 0);
        SetField(rt, "_skySunCountdown", 10_000_000);
        SetField(rt, "_battleSun", 5000);
        rt.Step();
        await Frames(2);
        var audio = Field<LevelAudioBridge>(lv, "_audio");
        Log($"BOOT {name} level={levelId} phase={rt.Phase} terrain={rt.Plan.Terrain} rows={rt.Plan.Rows} battleTick={rt.BattleTick} graves={rt.GraveCount} cards=[{string.Join(",", rt.BattleCards.Select(c => c.CardId))}]");
        return new Booted { Lv = lv, Rt = rt, Bridge = (ActorSceneBridge)(Field<IActorSceneBridge>(lv, "_bridge") ?? rt.Bridge), Audio = audio };
    }

    private static int SlotOf(LevelRuntime rt, string cardId)
    {
        for (var i = 0; i < rt.BattleCards.Count; i++)
            if (string.Equals(rt.BattleCards[i].CardId, cardId, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(rt.BattleCards[i].SeedId, cardId, StringComparison.OrdinalIgnoreCase)) return i;
        return -1;
    }

    private static void ResetCards(LevelRuntime rt)
    {
        foreach (var c in rt.BattleCards) c.CooldownTicks = 0;
    }

    private static Actor? ActorNodeFor(ActorSceneBridge bridge, int handle)
    {
        if (bridge.GetType().GetField("_actors", F)?.GetValue(bridge) is IDictionary dict && dict.Contains((long)handle))
            return dict[(long)handle] as Actor;
        return null;
    }

    private static int SpawnZombie(Booted b, string id, float x, int row)
    {
        var before = new HashSet<int>(b.Combat.SnapshotActors().Select(s => s.Handle));
        if (!b.Rt.SpawnZombieAtForTest(id, x, row)) throw new Exception("SpawnZombieAtForTest failed " + id);
        var snap = b.Combat.SnapshotActors().FirstOrDefault(s => s.IsZombie && !before.Contains(s.Handle));
        if (snap.Handle == 0) throw new Exception("spawned zombie not in snapshot " + id);
        return snap.Handle;
    }

    private static IReadOnlyList<ActorSnapshot> Snapshots(LevelRuntime rt) =>
        ((IActorCombatBridge)rt.Bridge).SnapshotActors();

    private static int CueCount(Booted b, string cue) => b.Audio?.CueLog.Count(c => c == cue) ?? 0;

    private static List<string> ParticleImages(ZombieActor view) =>
        view.LimbParticles.Where(p => GodotObject.IsInstanceValid(p) && p.State is not null)
            .Select(p => p.State!.Definition.Image).ToList();

    private static LimbParticleNode? ArmorDropNode(ZombieActor view, string slot, string track)
    {
        var parent = view.GetParent();
        if (parent is null) return null;
        return parent.GetChildren().OfType<LimbParticleNode>()
            .FirstOrDefault(n => n.Name.ToString() == $"ArmorDropParticle_{slot}_{track}");
    }

    private async Task Free(Booted b)
    {
        if (GodotObject.IsInstanceValid(b.Lv)) { b.Lv.QueueFree(); await Frames(3); }
        GetTree().Paused = false;
    }

    // ---------------------------------------------------------------- pixel masks
    private sealed class PixelMask
    {
        public int W, H, Count, MinX, MinY, MaxX, MaxY;
        public byte[] Bits = Array.Empty<byte>();
    }

    private static PixelMask DiffMask(Image? a, Image? b)
    {
        var r = new PixelMask();
        if (a is null || b is null) return r;
        var w = a.GetWidth(); var h = a.GetHeight();
        r.W = w; r.H = h;
        r.Bits = new byte[w * h];
        r.MinX = w; r.MinY = h; r.MaxX = -1; r.MaxY = -1;
        var da = a.GetData(); var db = b.GetData();
        if (da.Length < w * h * 4 || db.Length < w * h * 4) return r;
        for (var y = 0; y < h; y++)
        {
            var row = y * w * 4;
            for (var x = 0; x < w; x++)
            {
                var i = row + x * 4;
                var d = Math.Abs(da[i] - db[i]) + Math.Abs(da[i + 1] - db[i + 1]) + Math.Abs(da[i + 2] - db[i + 2]);
                if (d > 24)
                {
                    r.Bits[y * w + x] = 1; r.Count++;
                    if (x < r.MinX) r.MinX = x; if (x > r.MaxX) r.MaxX = x;
                    if (y < r.MinY) r.MinY = y; if (y > r.MaxY) r.MaxY = y;
                }
            }
        }
        if (r.Count == 0) { r.MinX = r.MinY = r.MaxX = r.MaxY = 0; }
        return r;
    }

    private static (int count, int x0, int y0, int x1, int y1) DiffBox(Image? a, Image? b, int rx0, int ry0, int rx1, int ry1)
    {
        if (a is null || b is null) return (0, 0, 0, 0, 0);
        rx0 = Math.Max(0, rx0); ry0 = Math.Max(0, ry0);
        rx1 = Math.Min(a.GetWidth() - 1, rx1); ry1 = Math.Min(a.GetHeight() - 1, ry1);
        int n = 0, x0 = 9999, y0 = 9999, x1 = -1, y1 = -1;
        var da = a.GetData(); var db = b.GetData(); var w = a.GetWidth();
        for (var y = ry0; y <= ry1; y++)
            for (var x = rx0; x <= rx1; x++)
            {
                var i = (y * w + x) * 4;
                var d = Math.Abs(da[i] - db[i]) + Math.Abs(da[i + 1] - db[i + 1]) + Math.Abs(da[i + 2] - db[i + 2]);
                if (d > 24)
                {
                    n++;
                    if (x < x0) x0 = x; if (x > x1) x1 = x;
                    if (y < y0) y0 = y; if (y > y1) y1 = y;
                }
            }
        return n == 0 ? (0, 0, 0, 0, 0) : (n, x0, y0, x1, y1);
    }

    private sealed class MaskResult
    {
        public Image? Clip;
        public Image? NoClip;
        public Image? Hidden;
        public PixelMask ClipMask = new();
        public PixelMask NoClipMask = new();
    }

    private async Task<MaskResult> CaptureMasksAsync(ZombieActor view, ReanimPlayer body, float? clipLocal, string? savePrefix)
    {
        var wasProcessing = view.IsProcessing();
        view.SetProcess(false);
        view.SyncVisualFrame();
        var original = body.ClipBottomLocal;
        body.ClipBottomLocal = clipLocal;
        body.QueueRedraw();
        await Frames(2);
        var clip = await Capture(savePrefix is null ? null : savePrefix + "_on.png");
        body.ClipBottomLocal = null;
        body.QueueRedraw();
        await Frames(2);
        var noClip = await Capture(savePrefix is null ? null : savePrefix + "_off.png");
        body.Visible = false;
        await Frames(2);
        var hidden = await Capture(savePrefix is null ? null : savePrefix + "_hidden.png");
        body.Visible = true;
        body.ClipBottomLocal = original;
        body.QueueRedraw();
        view.SetProcess(wasProcessing);
        view.SyncVisualFrame();
        var r = new MaskResult { Clip = clip, NoClip = noClip, Hidden = hidden };
        r.ClipMask = DiffMask(clip, hidden);
        r.NoClipMask = DiffMask(noClip, hidden);
        return r;
    }

    private bool AssertClipMask(string label, MaskResult m, float worldClipY)
    {
        var allowed = (int)MathF.Ceiling(worldClipY) - 1;
        var w = m.ClipMask.W; var h = m.Hidden?.GetHeight() ?? 0;
        var da = m.Clip?.GetData() ?? Array.Empty<byte>();
        var db = m.NoClip?.GetData() ?? Array.Empty<byte>();
        int restricted = 0, missing = 0, below = 0, outside = 0, colorBad = 0;
        if (w > 0 && h > 0)
        {
            for (var y = 0; y < h; y++)
            {
                var by = y <= allowed;
                for (var x = 0; x < w; x++)
                {
                    var idx = y * w + x;
                    var nb = m.NoClipMask.Bits[idx] == 1;
                    var cb = m.ClipMask.Bits[idx] == 1;
                    if (nb && by)
                    {
                        restricted++;
                        if (!cb) missing++;
                        else
                        {
                            var i = idx * 4;
                            var d = Math.Abs(da[i] - db[i]) + Math.Abs(da[i + 1] - db[i + 1]) + Math.Abs(da[i + 2] - db[i + 2]) + Math.Abs(da[i + 3] - db[i + 3]);
                            if (d > 6) colorBad++;
                        }
                    }
                    else if (nb && !by) { if (cb) below++; }
                    else if (cb) outside++;
                }
            }
        }
        var clipMaxY = m.ClipMask.Count == 0 ? -1 : m.ClipMask.MaxY;
        var ok = m.ClipMask.Count == restricted && missing == 0 && below == 0 && outside == 0 && colorBad == 0 &&
                 (m.ClipMask.Count == 0 || clipMaxY <= allowed);
        Check(label, ok,
            $"worldClipY={worldClipY:F2} allowedMaxY={allowed} clip=[{m.ClipMask.Count}px bbox=({m.ClipMask.MinX},{m.ClipMask.MinY})-({m.ClipMask.MaxX},{clipMaxY}) maxY={clipMaxY}] noclip=[{m.NoClipMask.Count}px bbox=({m.NoClipMask.MinX},{m.NoClipMask.MinY})-({m.NoClipMask.MaxX},{m.NoClipMask.MaxY}) maxY={m.NoClipMask.MaxY}] restrictedAbove={restricted} missing={missing} belowLine={below} outsideNoClip={outside} colorBad={colorBad}");
        return ok;
    }

    private bool AssertFullMask(string label, MaskResult m)
    {
        var same = m.ClipMask.Count == m.NoClipMask.Count && m.NoClipMask.Count > 0;
        if (same)
            for (var i = 0; i < m.ClipMask.Bits.Length; i++)
                if (m.ClipMask.Bits[i] != m.NoClipMask.Bits[i]) { same = false; break; }
        Check(label, same,
            $"noclip=[{m.NoClipMask.Count}px bbox=({m.NoClipMask.MinX},{m.NoClipMask.MinY})-({m.NoClipMask.MaxX},{m.NoClipMask.MaxY}) maxY={m.NoClipMask.MaxY}] sameClip={m.ClipMask.Count}");
        return same;
    }

    // ---------------------------------------------------------------- clip uniform readers
    private static List<ShaderMaterial> ClipMaterials(ReanimPlayer body)
    {
        var list = new List<ShaderMaterial>();
        void Add(CanvasItem? ci)
        {
            if (ci?.Material is ShaderMaterial sm && sm.Shader is not null && sm.Shader.Code.Contains("clip_bottom"))
                list.Add(sm);
        }
        Add(body);
        foreach (var child in body.GetChildren())
            if (child is CanvasItem ci2) Add(ci2);
        return list;
    }

    private static bool ClipUniformsMatch(ReanimPlayer body, float expected, out int count, out string detail)
    {
        var mats = ClipMaterials(body);
        count = mats.Count;
        var ok = mats.Count > 0;
        float min = float.MaxValue, max = float.MinValue;
        foreach (var m in mats)
        {
            var v = m.GetShaderParameter("clip_bottom").AsSingle();
            if (float.IsNaN(v)) ok = false;
            if (v < min) min = v; if (v > max) max = v;
            if (MathF.Abs(v - expected) > 0.01f) ok = false;
        }
        detail = $"clipMaterials={mats.Count} values=[{min:F2}..{max:F2}] expected={expected:F2}";
        return ok;
    }

    private bool NumericTickCheck(string label, ActorInstance st, ActorSprite spr, ReanimPlayer body, out string detail)
    {
        var expectedGlobal = st.Y + st.Definition.VisualRootOffsetY - st.Altitude;
        if (!st.GraveRising)
        {
            var cleared = body.ClipBottomLocal is null && !body.ClipMaterialActive && body.Material is null && ClipMaterials(body).Count == 0;
            detail = $"rising=false alt={st.Altitude:F1} clip={(body.ClipBottomLocal.HasValue ? body.ClipBottomLocal.Value.ToString("F2") : "null")} active={body.ClipMaterialActive} clipMaterials={ClipMaterials(body).Count} bodyGlobalY={body.GlobalPosition.Y:F2} expectedGlobalY={expectedGlobal:F2}";
            return cleared && Near(body.GlobalPosition.Y, expectedGlobal, 0.05f);
        }
        var local = st.GraveRiseClipBottomLocal;
        var expectedLine = expectedGlobal + local;
        var active = body.ClipBottomLocal is float bl && Near(bl, local, 0.01f) && body.ClipMaterialActive &&
                     Near(body.GlobalPosition.Y, expectedGlobal, 0.05f);
        var uni = ClipUniformsMatch(body, expectedLine, out var n, out var ud);
        detail = $"timer={st.StateTimer} alt={st.Altitude:F1} local={local:F2} bodyLocal={(body.ClipBottomLocal.HasValue ? body.ClipBottomLocal.Value.ToString("F2") : "null")} bodyGlobalY={body.GlobalPosition.Y:F2} expectedGlobalY={expectedGlobal:F2} line={expectedLine:F2} {ud}";
        return active && uni;
    }

    // ---------------------------------------------------------------- A: controlled clip
    private async Task ScenarioClipControlled()
    {
        Log("=== A: world-space clip shader, controlled 1-1 Z_01 grave rise ===");
        var b = await NewBattle("r87-clip", "1-1", 1, Array.Empty<string>());
        try
        {
            var rt = b.Rt;
            if (Raw(rt, "_coins") is IList cl) cl.Clear();
            if (Raw(rt, "_suns") is IList sl) sl.Clear();
            await Frames(2);
            var h = SpawnZombie(b, "Z_01", 500f, 2);
            var st = b.Bridge.TryGetActorState(h) ?? throw new Exception("Z_01 state missing");
            var actor = (ZombieActor)ActorNodeFor(b.Bridge, h)!;
            await Frames(3);
            var body = actor.Sprite!.Body!;
            Check("standing Z_01: no clip material, ClipBottomLocal null",
                !body.ClipMaterialActive && body.ClipBottomLocal is null && body.Material is null && ClipMaterials(body).Count == 0,
                $"active={body.ClipMaterialActive} material={(body.Material is null ? "null" : body.Material.GetType().Name)}");
            await Capture("r87_clip_00_normal.png");

            st.BeginGraveRise(150);
            for (var i = 0; i < 140; i++) st.AdvanceGraveRise();
            actor.SetProcess(false);
            actor.SyncVisualFrame();
            await Frames(2);
            var globalY = body.GlobalPosition.Y;
            var worldLine = globalY + (body.ClipBottomLocal ?? 0f);
            Log($"CLIP alt-40: timer={st.StateTimer} alt={st.Altitude:F1} rising={st.GraveRising} stateLocal={st.GraveRiseClipBottomLocal:F2} bodyLocal={body.ClipBottomLocal:F2} bodyGlobal=({body.GlobalPosition.X:F1},{globalY:F1}) worldLine={worldLine:F1} spritePos=({actor.Sprite.Position.X:F1},{actor.Sprite.Position.Y:F1})");
            Check("alt=-40/timer=10: local clip=71, Body.GlobalPosition.Y=272 -> world clip line 343",
                Near(st.Altitude, -40f) && st.StateTimer == 10 && st.GraveRising &&
                body.ClipBottomLocal is float cl71 && Near(cl71, 71f) && Near(globalY, 272f, 0.05f) && Near(worldLine, 343f, 0.05f),
                $"alt={st.Altitude:F1} timer={st.StateTimer} local={(body.ClipBottomLocal.HasValue ? body.ClipBottomLocal.Value.ToString("F2") : "null")} globalY={globalY:F2} line={worldLine:F2}");
            var uni71 = ClipUniformsMatch(body, 343f, out var n71, out var ud71);
            Check("active clip material(s) all carry world line 343 (ordinary untinted zombie draws single-pass here)", uni71, ud71);

            var m71 = await CaptureMasksAsync(actor, body, 71f, "r87_clip_01_alt-40_clip71");
            AssertClipMask("alt=-40 clip71: actor pixels are exactly the noclip pixels above world Y=343 (maxY=342), none below", m71, 343f);
            Check("alt=-40 clip71: noclip actor bbox reproduces the r84 baseline (count>4000, maxY=397) while clip maxY<=342",
                m71.NoClipMask.Count > 4000 && m71.NoClipMask.MaxY == 397 && (m71.ClipMask.Count == 0 || m71.ClipMask.MaxY <= 342) && m71.ClipMask.Count > 0,
                $"noclip={m71.NoClipMask.Count}/maxY={m71.NoClipMask.MaxY} clip={m71.ClipMask.Count}/maxY={(m71.ClipMask.Count == 0 ? -1 : m71.ClipMask.MaxY)}");
            var m30 = await CaptureMasksAsync(actor, body, 30f, "r87_clip_02_alt-40_clip30");
            AssertClipMask("alt=-40 clip30: world line 302 -> clipped exactly above maxY=301 (not per-cel top30)", m30, 302f);
            var m21 = await CaptureMasksAsync(actor, body, 21f, "r87_clip_03_alt-40_clip21");
            AssertClipMask("alt=-40 clip21: world line 293 -> clipped exactly above maxY=292 (not per-cel top21)", m21, 293f);
            var m0 = await CaptureMasksAsync(actor, body, 0f, "r87_clip_04_alt-40_clip0");
            AssertClipMask("alt=-40 clip0: world line 272 is above the whole body -> zero actor pixels, shadow-only hidden baseline", m0, 272f);
            Check("alt=-40 clip0 removes every actor pixel (clip mask count 0)", m0.ClipMask.Count == 0 && m0.NoClipMask.Count > 4000,
                $"clip={m0.ClipMask.Count} noclip={m0.NoClipMask.Count}");
            var mOff = await CaptureMasksAsync(actor, body, null, "r87_clip_05_alt-40_noclip");
            AssertFullMask("alt=-40 clip=null: full unclipped actor frame (mask equals clip=71's noclip reference)", mOff);

            // SetAltitude alone must move the uniform even when ClipBottomLocal is unchanged (r87 ActorSprite.SetAltitude).
            actor.Sprite.SetAltitude(-50f);
            var movedY = body.GlobalPosition.Y;
            var movedOk = ClipUniformsMatch(body, movedY + 71f, out var nMoved, out var udMoved) && Near(movedY + 71f, 353f, 0.05f);
            Check("SetAltitude(-50) with unchanged ClipBottomLocal=71 refreshes all clip uniforms to world line 353", movedOk,
                $"bodyGlobalY={movedY:F2} movedLine={movedY + 71f:F2} {udMoved}");
            actor.SyncVisualFrame(); // restore altitude -40 + state clip 71
            Check("SyncVisualFrame after SetAltitude restores line 343", ClipUniformsMatch(body, 343f, out var nR, out var udR),
                $"bodyGlobalY={body.GlobalPosition.Y:F2} {udR}");

            // Full per-tick controlled rise: numeric invariant EVERY tick + pixel masks at representative ticks.
            st.BeginGraveRise(150);
            actor.SetProcess(false);
            actor.SyncVisualFrame();
            var sampleTimers = new HashSet<int> { 149, 130, 110, 80, 50, 40, 30, 20, 15, 10, 5, 2, 1 };
            var saveTimers = new HashSet<int> { 130, 50, 30, 20, 10, 5, 1 };
            var numericOk = true;
            string firstNumericFail = string.Empty;
            var ticksChecked = 0;
            var maskSamples = 0;
            var maskFailsBefore = _fails;
            for (var step = 0; step <= 150; step++)
            {
                if (step > 0) st.AdvanceGraveRise();
                actor.SyncVisualFrame();
                var okTick = NumericTickCheck("clip", st, actor.Sprite!, body, out var td);
                ticksChecked++;
                if (!okTick && numericOk) { numericOk = false; firstNumericFail = $"step={step} {td}"; }
                if (step > 0 && st.GraveRising && sampleTimers.Contains(st.StateTimer))
                {
                    // Re-sync once more (SyncVisualFrame above already did), then isolate clip vs noclip vs hidden.
                    var localNow = st.GraveRiseClipBottomLocal;
                    // Use the state's current Body.GlobalPosition as the world line baseline for the mask comparison.
                    var worldNow = body.GlobalPosition.Y + localNow;
                    var m = await CaptureMasksAsync(actor, body, localNow, saveTimers.Contains(st.StateTimer) ? $"r87_clip_tick_t{st.StateTimer:D3}" : null);
                    // Body.GlobalPosition after helper restore is unchanged; recapture it through actor.SyncVisualFrame at end of helper.
                    var worldAfter = body.GlobalPosition.Y + (body.ClipBottomLocal ?? localNow);
                    AssertClipMask($"controlled tick timer={st.StateTimer} alt={st.Altitude:F0} local={localNow:F0} worldLine={worldNow:F2}: mask == noclip above line", m, worldNow);
                    maskSamples++;
                }
            }
            Check("controlled rise every tick (0..150): Body.ClipBottomLocal == 121-clipHeight, uniform == Body.GlobalPosition.Y + local, cleared at timer0",
                numericOk && ticksChecked == 151,
                firstNumericFail.Length > 0 ? firstNumericFail : $"ticksChecked={ticksChecked} maskSamples={maskSamples}");
            Check("controlled rise: all representative-tick pixel masks passed (no per-cel tops, no pixels below world line, kept pixels identical)",
                _fails == maskFailsBefore,
                $"maskSamples={maskSamples} timers=[{string.Join(",", sampleTimers.OrderByDescending(x => x))}]");
            Log($"CLIP controlled summary: ticksChecked={ticksChecked} maskSamples={maskSamples} numericOk={numericOk}");
            Check("after timer reaches 0: GraveRising false, altitude 0, clip shader cleared and body rendered normally",
                !st.GraveRising && Near(st.Altitude, 0f) && st.StateTimer == 0 && body.ClipBottomLocal is null && !body.ClipMaterialActive && ClipMaterials(body).Count == 0,
                $"rising={st.GraveRising} alt={st.Altitude:F1} timer={st.StateTimer} clip={(body.ClipBottomLocal.HasValue ? body.ClipBottomLocal.Value.ToString("F2") : "null")} materials={ClipMaterials(body).Count}");

            // r65/r80 additive regression path: a chilled zombie builds ordered normal + additive track
            // layers. Ensure both the mix (_clipMixMaterial) and blend_add (_clipAddMaterial) layers get
            // the same world-space clip line from the shared materials (no local_y left in either shader).
            st.BeginGraveRise(150);
            for (var i = 0; i < 140; i++) st.AdvanceGraveRise();
            ActorSimulation.ApplyChill(st, 500, 0.5f);
            actor.SyncVisualFrame();
            await Frames(1);
            var layerMats = ClipMaterials(body);
            var layerLineOk = ClipUniformsMatch(body, 343f, out var nLayerMats, out var udLayerMats);
            Check("chilled/additive zombie: clip material is on single-pass + every ordered normal/additive track layer, all uniforms == world line 343", layerMats.Count > 1 && layerLineOk, udLayerMats + $" HasExtraAdditivePass={body.HasExtraAdditivePass} InlineAdditiveLayerCount={body.InlineAdditiveLayerCount}");
            var mChill = await CaptureMasksAsync(actor, body, 71f, "r87_clip_06_alt-40_clip71_chilled_additive_layers");
            AssertClipMask("alt=-40 clip71 with active normal+additive track layers: mask still exactly noclip above maxY=342 (mix + blend_add shader both world Y)", mChill, 343f);
            Check("chilled/additive layer pixel proof is non-trivial", mChill.NoClipMask.Count > 4000 && mChill.ClipMask.Count > 1000, $"noclip={mChill.NoClipMask.Count} clip={mChill.ClipMask.Count}");
            actor.SetProcess(true);
        }
        finally { await Free(b); }
    }

    // ---------------------------------------------------------------- B: real 2-9 grave rise
    private async Task ScenarioParticles29()
    {
        Log("=== B: real 2-9 graves -> 11 SpawnZombiesFromGraves risers/particles, world clip each tick ===");
        var b = await NewBattle("r87-29rise", "2-9", 19, new[] { "FUME_SHROOM", "GRAVE_BUSTER", "WALL_NUT", "SUNFLOWER", "PUFF_SHROOM", "HYPNO_SHROOM" });
        try
        {
            var rt = b.Rt;
            var terrain = rt.Plan.Terrain;
            var before = rt.FinalWaveGraveSpawnedTotal;
            foreach (var g in rt.Graves) if (g.IsAlive) g.Counter = 100;
            typeof(LevelRuntime).GetMethod("SpawnZombiesFromGraves", F)!.Invoke(rt, null);
            await Frames(2);
            var handles = rt.FinalWaveGraveSpawnedHandles.ToList();
            Check("real 2-9 SpawnZombiesFromGraves: 11 live graves -> 11 risers and 11 zombie_rise particle systems",
                rt.GraveCount == 11 && handles.Count == 11 && before == 0 && rt.FinalWaveGraveSpawnedTotal == 11 && rt.GraveRiseParticleSystemsSpawned == 11,
                $"gravesNow={rt.GraveCount} spawned={rt.FinalWaveGraveSpawnedTotal} handles=[{string.Join(",", handles)}] particles={rt.GraveRiseParticleSystemsSpawned}");
            var rows = new List<(int Handle, ActorInstance State, ZombieActor View, ReanimPlayer Body)>();
            var particleOk = true;
            var angleOk = true;
            var allParticleLines = new List<string>();
            foreach (var handle in handles)
            {
                var st = b.Bridge.TryGetActorState(handle);
                var view = ActorNodeFor(b.Bridge, handle) as ZombieActor;
                if (st is null || view?.Sprite?.Body is null) { particleOk = false; continue; }
                view.SyncVisualFrame();
                rows.Add((handle, st, view, view.Sprite.Body));
                var expectedX = st.X + 60f;
                var expectedY = BoardGeometry.GetZombieRiseParticleY(st.X, st.Row, terrain);
                var expectedRowY = 160f + st.Row * 100f; // ordinary night rows: GridY 80+100r -30 +110
                var oldBuggyY = BoardGeometry.GetPosYBasedOnRow(st.X, st.Row, terrain) + 110f;
                var list = rt.GraveRiseParticlesForRow(st.Row);
                var matching = list.Where(p => p.Name == "zombie_rise" && Near(p.CenterX, expectedX, 0.01f) && Near(p.CenterY, expectedY, 0.01f)).ToList();
                var inRow = list.Count(p => p.Name == "zombie_rise");
                if (matching.Count != 1 || !Near(expectedY, expectedRowY, 0.01f)) particleOk = false;
                // state.Y is still the -40 actor snapshot (row top): r87 must not change state.Y.
                if (!Near(st.Y, 80f + st.Row * 100f - 40f, 0.01f)) angleOk = false;
                allParticleLines.Add($"h{handle}:{st.ActorId} row={st.Row} col={BoardGeometry.PixelToGridX((int)(st.X + 25f))} stateX={st.X:F1} stateY={st.Y:F1} particleCenter=({matching.FirstOrDefault()?.CenterX ?? float.NaN:F1},{matching.FirstOrDefault()?.CenterY ?? float.NaN:F1}) expected=({expectedX:F1},{expectedY:F1}) rowFormulaY={expectedRowY:F1} oldBuggyY={oldBuggyY:F1} inRow={inRow}");
            }
            Check("real 2-9 zombie_rise centres: X=graveX+60, Y=Zombie::GetPosYBasedOnRow+110 = rowY+80 -> [160,260,360,460,560] for rows 0..4 (all 11, not the old +30-low values)",
                particleOk && rows.Count == 11, string.Join(" | ", allParticleLines));
            Check("state.Y stays the battle snapshot rowTop-40 for every riser; actor state geometry untouched by particle fix",
                angleOk && rows.Count == 11, string.Join(",", rows.Select(r => $"{r.State.ActorId}:{r.State.Row}:{r.State.Y:F1}")));
            var perRow = rows.GroupBy(r => r.State.Row).OrderBy(g => g.Key).Select(g => $"row{g.Key}={g.Count()}").ToArray();
            Log("PARTICLE table: " + string.Join(" | ", allParticleLines));
            Log("PARTICLE row counts: " + string.Join(",", perRow));

            // Choose a simple ordinary/cone riser for the pixel mask proof (all 11 participate in numeric checks).
            var chosen = rows.FirstOrDefault(r => r.State.Definition.Id == "Z_01");
            if (chosen.View is null) chosen = rows.FirstOrDefault(r => r.State.Definition.Id == "Z_02");
            if (chosen.View is null) chosen = rows[0];
            var cst = chosen.State; var cview = chosen.View; var cbody = chosen.Body;
            Log($"REAL29 chosen riser handle={chosen.Handle} type={cst.ActorId} row={cst.Row} state=({cst.X:F1},{cst.Y:F1}) timer={cst.StateTimer} alt={cst.Altitude:F1} local={cbody.ClipBottomLocal:F0} bodyGlobalY={cbody.GlobalPosition.Y:F1} line={(cbody.ClipBottomLocal.HasValue ? cbody.GlobalPosition.Y + cbody.ClipBottomLocal.Value : float.NaN):F1}");
            var spawnLocal = cbody.ClipBottomLocal ?? float.NaN;
            Check("real 2-9 riser spawn pose: timer150, altitude -200, GraveRising true, clipLocal -119, clip materials active",
                cst.GraveRising && cst.StateTimer == 150 && Near(cst.Altitude, -200f) && cbody.ClipMaterialActive && Near(spawnLocal, -119f, 0.01f),
                $"rising={cst.GraveRising} timer={cst.StateTimer} alt={cst.Altitude:F1} active={cbody.ClipMaterialActive} local={(cbody.ClipBottomLocal.HasValue ? cbody.ClipBottomLocal.Value.ToString("F2") : "null")}");

            var sampleTimers = new HashSet<int> { 149, 120, 80, 50, 45, 40, 30, 20, 15, 10, 5, 2, 1 };
            var saveTimers = new HashSet<int> { 45, 30, 20, 10, 5, 1 };
            var firstFail = string.Empty;
            var ticksChecked = 0;
            var actorTicks = 0;
            var masksSampled = 0;
            var failsBefore = _fails;
            var particleAlive199 = -1; var particleAlive200 = -1; var particleAlive201 = -1;
            for (var step = 1; step <= 201; step++)
            {
                rt.Step();
                // LevelRuntime steps the risers after Bridge.Tick; the render frame then calls each
                // Actor._Process -> SyncVisualFrame with the post-step state. In this deterministic
                // loop no frame runs between rt.Step calls, so perform the same SyncVisualFrame here.
                foreach (var (_, _, rview, _) in rows) rview.SyncVisualFrame();
                var tickOk = true;
                foreach (var (handle, st, view, body) in rows)
                {
                    if (view is null || !GodotObject.IsInstanceValid(view) || b.Bridge.TryGetActorState(handle) is null) { tickOk = false; continue; }
                    if (!NumericTickCheck("real", st, view.Sprite!, body, out var td)) { tickOk = false; if (firstFail.Length == 0) firstFail = $"step={step} h{handle} {td}"; }
                }
                ticksChecked++;
                if (!tickOk) { /* firstFail records it; final check uses firstFail */ }
                if (cst.GraveRising) actorTicks++;
                if (cst.GraveRising && sampleTimers.Contains(cst.StateTimer))
                {
                    cview.SyncVisualFrame(); // current post-step state, same as the next rendered frame
                    var localNow = cst.GraveRiseClipBottomLocal;
                    var worldNow = cbody.GlobalPosition.Y + localNow;
                    var m = await CaptureMasksAsync(cview, cbody, localNow, saveTimers.Contains(cst.StateTimer) ? $"r87_real29_t{step:D3}_c{cst.StateTimer:D3}_row{cst.Row}" : null);
                    AssertClipMask($"real 2-9 tick+{step} timer={cst.StateTimer} alt={cst.Altitude:F0} local={localNow:F0} worldLine={worldNow:F2}: clip mask == live noclip above line", m, worldNow);
                    masksSampled++;
                }
                if (step == 199) particleAlive199 = Enumerable.Range(0, rt.Plan.Rows).Sum(r => rt.GraveRiseParticlesForRow(r).Count);
                if (step == 200) particleAlive200 = Enumerable.Range(0, rt.Plan.Rows).Sum(r => rt.GraveRiseParticlesForRow(r).Count);
                if (step == 201) particleAlive201 = Enumerable.Range(0, rt.Plan.Rows).Sum(r => rt.GraveRiseParticlesForRow(r).Count);
            }
            Check("real 2-9 rise all ticks 1..201 x all 11 risers: local clip / global anchor / every clip material uniform == world line; cleared after timer0",
                firstFail.Length == 0 && ticksChecked == 201 && rows.Count == 11,
                firstFail.Length > 0 ? firstFail : $"ticksChecked={ticksChecked} risers={rows.Count} actorRisingTicks={actorTicks}");
            Check("real 2-9 live pixel masks at representative rising timers pass against real noclip frames (no pixels below world line, above unchanged)",
                _fails == failsBefore && masksSampled > 0,
                $"masksSampled={masksSampled} timers=[{string.Join(",", sampleTimers.OrderByDescending(x => x))}] firstFail={(firstFail.Length > 0 ? firstFail : "none")}");
            Check("real 2-9 rise ends after 150 ticks: every riser GraveRising false, altitude 0, clip cleared; walker resumes normally",
                rows.All(r => !r.State.GraveRising && Near(r.State.Altitude, 0f) && r.State.StateTimer == 0) && rows.All(r => r.Body.ClipBottomLocal is null && !r.Body.ClipMaterialActive),
                string.Join(",", rows.Select(r => $"{r.State.ActorId}/{r.State.Row}:rise={r.State.GraveRising},alt={r.State.Altitude:F0},clip={(r.Body.ClipBottomLocal.HasValue ? r.Body.ClipBottomLocal.Value.ToString("F0") : "null")}")));
            Check("real 2-9 zombie_rise 100Hz systems: alive at T+199, retired at T+200, absent T+201 (duration 200 unchanged; only origin Y fixed)",
                particleAlive199 > 0 && particleAlive200 == 0 && particleAlive201 == 0,
                $"alive199={particleAlive199} alive200={particleAlive200} alive201={particleAlive201} spawnedTotal={rt.GraveRiseParticleSystemsSpawned}");
            Log($"REAL29 summary: ticksChecked={ticksChecked} risers={rows.Count} actorRisingTicks={actorTicks} masksSampled={masksSampled} firstFail={(firstFail.Length > 0 ? firstFail : "none")}");
        }
        finally { await Free(b); }
    }

    // ---------------------------------------------------------------- C: real 2-9 Fume -> Z_07 death
    private async Task ScenarioFumeDoor29()
    {
        Log("=== C1: real 2-9 planted FUME_SHROOM shoots a real Z_07 (AI enabled, real headless bleed) ===");
        var b = await NewBattle("r87-29fume", "2-9", 19, new[] { "FUME_SHROOM", "PUFF_SHROOM", "GRAVE_BUSTER", "HYPNO_SHROOM", "WALL_NUT", "SUNFLOWER" });
        try
        {
            var rt = b.Rt;
            var fumeSlot = SlotOf(rt, "FUME_SHROOM");
            Check("2-9 chooser picked FUME_SHROOM into the real seed bank", fumeSlot >= 0, $"slot={fumeSlot}");
            if (fumeSlot < 0) return;
            bool Free(int c, int r) => !rt.HasGraveAt(c, r) && !Snapshots(rt).Any(s => s.IsPlant && s.Row == r && MathF.Abs(s.X - BoardGeometry.GridToPixelX(c)) < 41f);
            var freeCols = Enumerable.Range(0, 9).Where(c => Free(c, 2)).ToList();
            // Prefer the right-most free column <= 3 so the target at fume.X+300 stays fully on screen.
            var fumeCol = -1;
            foreach (var c in freeCols.OrderByDescending(c => c)) { if (c <= 3) { fumeCol = c; break; } }
            if (fumeCol < 0 && freeCols.Count > 0) fumeCol = freeCols.OrderByDescending(c => c).First();
            ResetCards(rt);
            var planted = fumeCol >= 0 && rt.TryPlant(fumeSlot, fumeCol, 2);
            rt.Step();
            await Frames(2);
            var fumeSnap = Snapshots(rt).Where(s => s.IsPlant && s.ActorId == "P_11").OrderByDescending(s => s.Handle).FirstOrDefault();
            var fume = fumeSnap.Handle != 0 ? b.Bridge.TryGetActorState(fumeSnap.Handle) : null;
            Log($"FUME planted={planted} col={fumeCol} handle={fumeSnap.Handle} state={(fume is null ? "null" : $"({fume.X:F1},{fume.Y:F1}) row={fume.Row}")} freeCols=[{string.Join(",", freeCols)}]");
            Check("real P_11 Fume planted in row 2 of the real 2-9 board", planted && fume is not null, $"planted={planted} fume={(fume is not null)}");
            if (fume is null) return;

            var spawnX = MathF.Min(760f, fume.X + 300f);
            var h = SpawnZombie(b, "Z_07", spawnX, 2);
            var z = b.Bridge.TryGetActorState(h) ?? throw new Exception("Z_07 state missing");
            var view = ActorNodeFor(b.Bridge, h) as ZombieActor ?? throw new Exception("Z_07 view missing");
            await Frames(3);
            var body = view.Sprite!.Body!;
            Log($"DOOR86 spawn handle={h} x={z.X:F1} spawnX={spawnX:F1} row=2 hp={z.Health} shield={z.ShieldHealth}/{z.ShieldMaxHealth} type={z.ShieldType} damageStates={z.Definition.DamageStates is not null} death={z.Definition.Death is not null} fumeSpanStart={fume.X + 60f:F1}");
            Check("Z_07 data now opts in: damageStates+death loaded; hp270 shield1100 type1 ordinary Zombie body",
                z.Definition.DamageStates is not null && z.Definition.Death is not null && z.Health == 270 && z.ShieldHealth == 1100 && z.ShieldType == 1 && z.Definition.Reanim!.Body == "Zombie",
                $"damageStates={z.Definition.DamageStates is not null} death={z.Definition.Death is not null} hp={z.Health} shield={z.ShieldHealth}/{z.ShieldMaxHealth} type={z.ShieldType} body={z.Definition.Reanim!.Body}");
            Check("Z_07 alive visual before Fume: door track visible, ordinary arm tracks hidden by config, head present",
                body.IsTrackVisibleNow("anim_screendoor") && body.IsTrackVisibleNow("Zombie_outerarm_screendoor") && !body.IsTrackVisibleNow("Zombie_outerarm_lower") && body.IsTrackVisibleNow("anim_head1"),
                $"door={body.IsTrackVisibleNow("anim_screendoor")} doorArm={body.IsTrackVisibleNow("Zombie_outerarm_screendoor")} normalLower={body.IsTrackVisibleNow("Zombie_outerarm_lower")} head={body.IsTrackVisibleNow("anim_head1")} anim={body.CurrentAnimation?.Name}");
            await Capture("r87_29_door_00_alive.png");

            var fumeShots = new List<(int Step, int Hp, int Shield, int Type)>();
            var lastHp = z.Health; var lastShield = z.ShieldHealth;
            var bleedTicks = 0; var bleedDamage = 0;
            var lethalStep = -1; var lethalHpBefore = 0; var lethalShieldBefore = 0; var lethalTypeBefore = 0;
            for (var step = 1; step <= 6000; step++)
            {
                // Pin the target at spawnX every tick: Fume stays at its planted column, the zombie still
                // runs its real AI/visual updates but never reaches the plant/eats it before Fume kills it.
                var hpBefore = z.Health; var shieldBefore = z.ShieldHealth; var typeBefore = z.ShieldType;
                z.X = spawnX;
                rt.Step();
                if (z.Phase == ActorPhase.Dying || z.Health <= 0)
                {
                    lethalStep = step; lethalHpBefore = hpBefore; lethalShieldBefore = shieldBefore; lethalTypeBefore = typeBefore;
                    Log($"FUME-LETHAL step=+{step} before=(hp{hpBefore},shield{shieldBefore},type{typeBefore}) after=(hp{z.Health},shield{z.ShieldHealth},type{z.ShieldType}) deathStarted={z.DeathStarted} anim='{z.DeathAnimation}' arm={z.ArmDropped} head={z.HeadDropped}");
                    break;
                }
                if (shieldBefore - z.ShieldHealth == 20)
                {
                    fumeShots.Add((step, z.Health, z.ShieldHealth, z.ShieldType));
                    var n = fumeShots.Count;
                    Log($"FUME-SHOT#{n} step=+{step} hp={z.Health} shield={z.ShieldHealth}/{z.ShieldMaxHealth} type={z.ShieldType} phase={z.Phase} alive={z.IsAlive} deathStarted={z.DeathStarted} arm={z.ArmDropped} head={z.HeadDropped} bleedTicks={bleedTicks}");
                    if (n == 5 || n == 9 || n == 10)
                    {
                        z.X = spawnX;
                        view.SyncVisualFrame();
                        await Frames(2);
                        var visNow = body.GetVisibleTrackNames();
                        var imgsNow = ParticleImages(view);
                        Log($"FUME-VIS n={n}: hp={z.Health} shield={z.ShieldHealth} arm={z.ArmDropped} head={z.HeadDropped} headReq={z.HeadDropParticleRequested} particles=[{string.Join(",", imgsNow)}] doorTrack={body.IsTrackVisibleNow("anim_screendoor")} normalLower={body.IsTrackVisibleNow("Zombie_outerarm_lower")} headTrack={body.IsTrackVisibleNow("anim_head1")} anim={body.CurrentAnimation?.Name} visible=[{string.Join(",", visNow)}]");
                        if (n == 5)
                        {
                            Check("real Fume shot5 (hp170 < 180): arm NOT dropped while DOOR shield is attached; door+door arm still visible, head still present",
                                z.ArmDropped == false && z.HeadDropped == false && body.IsTrackVisibleNow("anim_screendoor") && body.IsTrackVisibleNow("Zombie_outerarm_screendoor") && !body.IsTrackVisibleNow("Zombie_outerarm_lower") && body.IsTrackVisibleNow("anim_head1"),
                                $"hp={z.Health} shield={z.ShieldHealth} arm={z.ArmDropped} door={body.IsTrackVisibleNow("anim_screendoor")} lower={body.IsTrackVisibleNow("Zombie_outerarm_lower")} head={body.IsTrackVisibleNow("anim_head1")}");
                            await Capture("r87_29_door_01_hit5_arm_gated.png");
                        }
                        if (n == 9)
                        {
                            Check("real Fume shot9 (hp90 == 1/3*270, strict <): head NOT dropped yet; arm still DOOR-gated",
                                z.Health == 90 && z.ShieldHealth == 920 && !z.HeadDropped && !z.ArmDropped && body.IsTrackVisibleNow("anim_head1"),
                                $"hp={z.Health} shield={z.ShieldHealth} head={z.HeadDropped} arm={z.ArmDropped} headTrack={body.IsTrackVisibleNow("anim_head1")}");
                        }
                        if (n == 10)
                        {
                            Check("real Fume shot10 (hp70 < 90): head dropped, head particle particles/ZombieHead.png spawned once, anim_head1 hidden; arm still blocked by DOOR, door still visible",
                                z.HeadDropped && z.HeadDropParticleRequested && !z.ArmDropped && imgsNow.Count(i => i == "particles/ZombieHead.png") == 1 && !body.IsTrackVisibleNow("anim_head1") && body.IsTrackVisibleNow("anim_screendoor"),
                                $"hp={z.Health} shield={z.ShieldHealth} head={z.HeadDropped} arm={z.ArmDropped} particles=[{string.Join(",", imgsNow)}] headTrack={body.IsTrackVisibleNow("anim_head1")} door={body.IsTrackVisibleNow("anim_screendoor")}");
                            await Capture("r87_29_door_02_hit10_head_dropped.png");
                        }
                        z.X = spawnX;
                        view.SyncVisualFrame();
                    }
                }
                else if (hpBefore - z.Health > 0)
                {
                    bleedTicks++; bleedDamage += hpBefore - z.Health;
                }
                if (!z.IsAlive) break;
                z.X = spawnX;
                view.SyncVisualFrame();
                lastHp = z.Health; lastShield = z.ShieldHealth;
            }
            var hs5 = fumeShots.Count >= 5 ? fumeShots[4] : default;
            var hs9 = fumeShots.Count >= 9 ? fumeShots[8] : default;
            var hs10 = fumeShots.Count >= 10 ? fumeShots[9] : default;
            Log($"FUME-REAL summary: fumeShots={fumeShots.Count} bleedTicks={bleedTicks} bleedDamage={bleedDamage} lethalStep=+{lethalStep} lethalBefore=(hp{lethalHpBefore},shield{lethalShieldBefore},type{lethalTypeBefore}) first5={string.Join(" ", fumeShots.Take(10).Select((x, i) => $"#{i + 1}@{x.Step}:hp{x.Hp}/sh{x.Shield}/t{x.Type}"))}");
            Check("real Fume HitsShieldAndBody: each shot removes 20 HP + 20 shield; hit5 hp170/shield1000 arm gated; hit9 hp90/shield920 no head; hit10 hp70/shield900 drops head",
                fumeShots.Count >= 10 && fumeShots.Count <= 14 && fumeShots.Take(10).All(x => x.Type == 1) &&
                hs5.Step > 0 && hs5.Hp == 170 && hs5.Shield == 1000 && hs9.Hp == 90 && hs9.Shield == 920 && hs10.Hp == 70 && hs10.Shield == 900,
                $"fumeShots={fumeShots.Count} hit5={hs5} hit9={hs9} hit10={hs10}");
            Check("real Fume + original headless bleed: body dies while door still attached (lethal shieldBefore >= 820, type1), then DropShieldAtDeath clears it (shield0/type0); death timeline starts with 24..30fps anim_death/anim_death2",
                lethalStep > 0 && lethalShieldBefore >= 820 && lethalTypeBefore == 1 && z.ShieldHealth == 0 && z.ShieldType == 0 && !z.ShieldDropParticleSuppressed &&
                !z.ArmDropped && z.HeadDropped && !z.IsAlive && z.Phase == ActorPhase.Dying && z.DeathStarted &&
                z.DeathAnimation is "anim_death" or "anim_death2" && z.DeathRateFps is >= 24f and <= 30f &&
                z.DeathAnimationTicks == (int)MathF.Ceiling((z.DeathAnimation == "anim_death2" ? 33f : 39f) / z.DeathRateFps * 100f) && z.DeathTicks == 0 && z.CorpseFade == -1 && !z.RemoveRequested,
                $"lethalStep=+{lethalStep} before=(hp{lethalHpBefore},shield{lethalShieldBefore},type{lethalTypeBefore}) after=(hp{z.Health},shield{z.ShieldHealth},type{z.ShieldType}) deathStarted={z.DeathStarted} anim={z.DeathAnimation} rate={z.DeathRateFps:F3} animTicks={z.DeathAnimationTicks} arm={z.ArmDropped} head={z.HeadDropped} fumeShots={fumeShots.Count} bleedTicks={bleedTicks}");

            await Frames(3);
            var limbImgs = ParticleImages(view);
            var armorNode = ArmorDropNode(view, "shield", "anim_screendoor");
            var armorImg = armorNode?.State?.Definition.Image ?? "<missing>";
            var visTracks = body.GetVisibleTrackNames();
            var deathAnim = body.CurrentAnimation?.Name ?? "";
            Log($"DOOR86 death0 visual: anim={deathAnim} auto={body.AutoAdvance} speed={body.Speed:F3} cursor={body.Cursor:F2} modulateA={view.Sprite.Modulate.A:F2} deathTicks={z.DeathTicks} frame={z.DeathAnimationFrame:F2}");
            Log($"DOOR86 death0 visibleTracks=[{string.Join(",", visTracks)}]");
            Log($"DOOR86 death0 particles=[{string.Join(",", limbImgs)}] armorDropTextures={view.GetParent().GetChildren().OfType<LimbParticleNode>().Count(n => n.Name.ToString().StartsWith("ArmorDropParticle_shield_", StringComparison.Ordinal))} armorDropImg={armorImg}");
            Check("Fume death t0 visual: seek-driven anim_death/anim_death2 (AutoAdvance=false), sprite visible, alpha1",
                view.Sprite.Visible && Near(view.Sprite.Modulate.A, 1f) && !body.AutoAdvance && deathAnim == z.DeathAnimation,
                $"anim={deathAnim} expected={z.DeathAnimation} auto={body.AutoAdvance} visible={view.Sprite.Visible} spriteA={view.Sprite.Modulate.A:F2}");
            Check("DropShieldAtDeath -> depleted appearance: door/door-arm tracks hidden, ordinary arm tracks restored during anim_death, head tracks hidden",
                !body.IsTrackVisibleNow("anim_screendoor") && !body.IsTrackVisibleNow("Zombie_innerarm_screendoor") && !body.IsTrackVisibleNow("Zombie_innerarm_screendoor_hand") && !body.IsTrackVisibleNow("Zombie_outerarm_screendoor") &&
                body.IsTrackVisibleNow("Zombie_outerarm_lower") && body.IsTrackVisibleNow("Zombie_outerarm_upper") && body.IsTrackVisibleNow("Zombie_outerarm_hand") &&
                !body.IsTrackVisibleNow("anim_head1"),
                $"door={body.IsTrackVisibleNow("anim_screendoor")} doorInner={body.IsTrackVisibleNow("Zombie_innerarm_screendoor")} doorInnerHand={body.IsTrackVisibleNow("Zombie_innerarm_screendoor_hand")} doorOuter={body.IsTrackVisibleNow("Zombie_outerarm_screendoor")} lower={body.IsTrackVisibleNow("Zombie_outerarm_lower")} upper={body.IsTrackVisibleNow("Zombie_outerarm_upper")} hand={body.IsTrackVisibleNow("Zombie_outerarm_hand")} head={body.IsTrackVisibleNow("anim_head1")} all=[{string.Join(",", visTracks)}]");
            Check("Fume death: no arm limb particle (arm never dropped); one door drop ArmorDropParticle_shield_anim_screendoor with reanim/Zombie_screendoor3.png; any surviving limb particle is only the head (expired after 180t when bleed took 263t)",
                limbImgs.All(i => i == "particles/ZombieHead.png") && limbImgs.Count(i => i == "particles/ZombieHead.png") <= 1 && armorNode is not null && armorImg == "reanim/Zombie_screendoor3.png",
                $"limbs=[{string.Join(",", limbImgs)}] armorNode={(armorNode is not null)} armorImg={armorImg} armorParticles={view.GetParent().GetChildren().OfType<LimbParticleNode>().Count(n => n.Name.ToString().StartsWith("ArmorDropParticle_shield_", StringComparison.Ordinal))}");
            await Capture("r87_29_door_03_death_t0_arms_door_dropped.png");

            var animTicks = z.DeathAnimationTicks;
            var fallingBefore = CueCount(b, "zombie_falling");
            int removedAt = -1, holdAt = -1, fade5At = -1;
            float holdAlpha = -1f, fade5Alpha = -1f, fadeSpriteAlpha = -1f;
            Image? holdShot = null, fadeShot = null, at202Shot = null, afterShot = null;
            var at202Present = false; var at202Fade = -1; var at202DeathTicks = -1; var at202Alpha = -1f;
            var at202RemoveRequested = true; var at202Phase = ActorPhase.Dead; var at202SpriteVisible = false; var at202SpriteAlpha = -1f;
            for (var i = 1; i <= animTicks + 150; i++)
            {
                rt.Step();
                if (i == Math.Max(1, animTicks / 2))
                {
                    await Frames(2);
                    await Capture("r87_29_door_04_death_mid.png");
                    Log($"FUME-DEATH mid +{i}: DeathTicks={z.DeathTicks} frame={z.DeathAnimationFrame:F2} animTime={z.DeathAnimTime:F4} fade={z.CorpseFade} alpha={z.CorpseAlpha:F2} anim={body.CurrentAnimation?.Name} auto={body.AutoAdvance}");
                }
                if (i == 202)
                {
                    at202Present = b.Bridge.TryGetActorState(h) is not null;
                    at202Fade = z.CorpseFade; at202DeathTicks = z.DeathTicks; at202Alpha = z.CorpseAlpha;
                    at202RemoveRequested = z.RemoveRequested; at202Phase = z.Phase;
                    await Frames(2);
                    at202SpriteVisible = view.Sprite.Visible; at202SpriteAlpha = view.Sprite.Modulate.A;
                    at202Shot = await Capture("r87_29_door_05_death_t202_still_present.png");
                    Log($"FUME-DEATH +202: present={at202Present} RemoveRequested={z.RemoveRequested} DeathTicks={z.DeathTicks} CorpseFade={z.CorpseFade} alpha={z.CorpseAlpha:F2} phase={z.Phase} spriteVisible={view.Sprite.Visible} modulateA={view.Sprite.Modulate.A:F2} anim={body.CurrentAnimation?.Name} frame={z.DeathAnimationFrame:F2}");
                }
                if (z.CorpseFade >= 0 && holdAt < 0)
                {
                    holdAt = i;
                    holdAlpha = z.CorpseAlpha;
                    await Frames(2);
                    holdShot = await Capture("r87_29_door_06_death_hold.png");
                    Log($"FUME-DEATH land/hold +{i}: DeathTicks={z.DeathTicks} animFrame={z.DeathAnimationFrame:F2} animTime={z.DeathAnimTime:F4} CorpseFade={z.CorpseFade} alpha={z.CorpseAlpha:F2} spriteModulateA={view.Sprite.Modulate.A:F2} anim={body.CurrentAnimation?.Name}");
                }
                if (z.CorpseFade == 5)
                {
                    fade5At = i; fade5Alpha = z.CorpseAlpha;
                    await Frames(2);
                    fadeSpriteAlpha = view.Sprite.Modulate.A;
                    fadeShot = await Capture("r87_29_door_07_death_fade_half.png");
                    Log($"FUME-DEATH fade5 +{i}: fade={z.CorpseFade} alpha={z.CorpseAlpha:F3} spriteA={fadeSpriteAlpha:F3} remove={z.RemoveRequested} inBridge={b.Bridge.TryGetActorState(h) is not null}");
                }
                if (b.Bridge.TryGetActorState(h) is null) { removedAt = i; break; }
            }
            await Frames(2);
            afterShot = await Capture("r87_29_door_08_death_removed.png");
            Log($"FUME-DEATH removedAt=+{removedAt} anim={z.DeathAnimation} frames={(z.DeathAnimation == "anim_death2" ? 33 : 39)} rate={z.DeathRateFps:F3} animTicks={animTicks} holdAt=+{holdAt} fade5At=+{fade5At} deathTicks={z.DeathTicks} fade={z.CorpseFade} animTime={z.DeathAnimTime} fallingCount={CueCount(b, "zombie_falling") - fallingBefore} viewBound={GetViewFor(b.Bridge, h) is not null}");
            Check("no legacy 200-tick bridge delete: at +202 corpse still in bridge, not RemoveRequested, DeathTicks=202, fade in 1..99, phase Dying, sprite visible, alpha=clamp(fade/10)",
                at202Present && !at202RemoveRequested && at202DeathTicks == 202 && at202Fade >= 1 && at202Fade <= 99 && at202Phase == ActorPhase.Dying && at202SpriteVisible && Near(at202SpriteAlpha, at202Alpha, 0.001f),
                $"present={at202Present} removeRequested={at202RemoveRequested} deathTicks={at202DeathTicks} fade={at202Fade} alpha={at202Alpha:F2} spriteVisible={at202SpriteVisible} spriteAlpha={at202SpriteAlpha:F2} phase={at202Phase}");
            Check("death timeline: clip lands at +animTicks -> hold starts (CorpseFade=99, alpha=1); alpha starts <1 at +animTicks+90; fade5 at +animTicks+94 => alpha 0.5; removed at +animTicks+99 (>202)",
                holdAt == animTicks && Near(holdAlpha, 1f) && fade5At == animTicks + 94 && Near(fade5Alpha, 0.5f, 0.001f) && Near(fadeSpriteAlpha, 0.5f, 0.001f) &&
                removedAt == animTicks + 99 && removedAt > 202 && at202Present && at202DeathTicks == 202 && at202Fade >= 1 && at202Fade <= 99,
                $"holdAt=+{holdAt} (animTicks={animTicks}) fade5At=+{fade5At} (want {animTicks + 94}) removedAt=+{removedAt} (want {animTicks + 99}; >202={removedAt > 202}) at202: present={at202Present}/ticks={at202DeathTicks}/fade={at202Fade}/alpha={at202Alpha:F2}");
            Check("after removal: RemoveRequested true, Phase Dead, CorpseFade 0, DeathTicks=animTicks+99, DeathAnimTime 1, view unbound and absent from bridge snapshots",
                z.RemoveRequested && z.Phase == ActorPhase.Dead && z.CorpseFade == 0 && z.CorpseAlpha == 0f && z.DeathTicks == animTicks + 99 && Near(z.DeathAnimTime, 1f) &&
                GetViewFor(b.Bridge, h) is null && !Snapshots(rt).Any(s => s.Handle == h),
                $"remove={z.RemoveRequested} phase={z.Phase} fade={z.CorpseFade} alpha={z.CorpseAlpha} ticks={z.DeathTicks} animTime={z.DeathAnimTime:F4} viewBound={GetViewFor(b.Bridge, h) is not null}");
            Check("zombie_falling cue fires exactly once on the real death timeline (39/33-frame clip, not 12fps auto-play)",
                CueCount(b, "zombie_falling") - fallingBefore == 1 && z.FallingSoundTriggered,
                $"fallingDelta={CueCount(b, "zombie_falling") - fallingBefore} triggered={z.FallingSoundTriggered}");
            if (holdShot is not null && fadeShot is not null && afterShot is not null && at202Shot is not null)
            {
                var rx0 = Math.Max(0, (int)spawnX - 90); var rx1 = Math.Min(799, (int)spawnX + 130);
                var dh = DiffBox(holdShot, afterShot, rx0, 180, rx1, 430);
                var df = DiffBox(fadeShot, afterShot, rx0, 180, rx1, 430);
                var d202 = DiffBox(at202Shot, afterShot, rx0, 180, rx1, 430);
                Log($"PIXEL fade ROI({rx0},180)-({rx1},430): hold-vs-after count={dh.count} bbox=({dh.x0},{dh.y0})-({dh.x1},{dh.y1}) | fade5-vs-after count={df.count} bbox=({df.x0},{df.y0})-({df.x1},{df.y1}) | at202-vs-after count={d202.count} | at202-vs-hold count={DiffBox(at202Shot, holdShot, rx0, 180, rx1, 430).count}");
                Check("real window pixels: corpse opaque at hold, half-faded at fade5, removed leaves the baseline; +202 still differs from removed frame",
                    dh.count > 0 && d202.count > 0 && df.count > 0 && df.count < dh.count,
                    $"hold={dh.count} at202={d202.count} fade5={df.count}");
            }

            // ------------------------------------------------------------ C2: exact Fume-flags 14-hit path, no bleed
            Log("--- C2: real 2-9 fresh Z_07 through the 14 Fume-flag hits with no rt.Step between hits (no headless bleed) ---");
            var h2 = SpawnZombie(b, "Z_07", spawnX, 2);
            var z2 = b.Bridge.TryGetActorState(h2) ?? throw new Exception("Z_07 #2 state missing");
            var view2 = ActorNodeFor(b.Bridge, h2) as ZombieActor ?? throw new Exception("Z_07 #2 view missing");
            await Frames(3);
            var body2 = view2.Sprite!.Body!;
            var hits2 = new List<(int Hit, int Hp, int Shield, int Type)>();
            for (var hit = 1; hit <= 14; hit++)
            {
                var died = b.Combat.ApplyDamageToActor(h2, 20, DamageKind.Normal, DamageFlags.HitsShieldAndBody);
                hits2.Add((hit, z2.Health, z2.ShieldHealth, z2.ShieldType));
                view2.SyncVisualFrame();
                await Frames(2);
                Log($"FUME-FLAGS hit#{hit} died={died} hp={z2.Health} shield={z2.ShieldHealth}/{z2.ShieldMaxHealth} type={z2.ShieldType} phase={z2.Phase} alive={z2.IsAlive} deathStarted={z2.DeathStarted} anim='{z2.DeathAnimation}' arm={z2.ArmDropped} head={z2.HeadDropped} particles=[{string.Join(",", ParticleImages(view2))}]");
                if (hit == 5)
                    Check("Fume-flags hit5 (hp170): arm blocked by attached DOOR; door visible, ordinary arms hidden, no arm particle",
                        !z2.ArmDropped && z2.ShieldHealth == 1000 && z2.ShieldType == 1 && body2.IsTrackVisibleNow("anim_screendoor") && !body2.IsTrackVisibleNow("Zombie_outerarm_lower") && ParticleImages(view2).Count == 0,
                        $"hp={z2.Health} shield={z2.ShieldHealth} arm={z2.ArmDropped} door={body2.IsTrackVisibleNow("anim_screendoor")} lower={body2.IsTrackVisibleNow("Zombie_outerarm_lower")} particles=[{string.Join(",", ParticleImages(view2))}]");
                if (hit == 10)
                    Check("Fume-flags hit10 (hp70/shield900): head drops first, head particle particles/ZombieHead.png spawned; DOOR blocks arm; door stays; head tracks hidden",
                        z2.HeadDropped && z2.HeadDropParticleRequested && !z2.ArmDropped && ParticleImages(view2).Count(i => i == "particles/ZombieHead.png") == 1 && !body2.IsTrackVisibleNow("anim_head1") && body2.IsTrackVisibleNow("anim_screendoor") && !body2.IsTrackVisibleNow("Zombie_outerarm_lower"),
                        $"hp={z2.Health} shield={z2.ShieldHealth} head={z2.HeadDropped} arm={z2.ArmDropped} particles=[{string.Join(",", ParticleImages(view2))}] door={body2.IsTrackVisibleNow("anim_screendoor")} headTrack={body2.IsTrackVisibleNow("anim_head1")}");
                if (hit == 14)
                    Check("Fume-flags hit14 lethal: body 270-14*20=0 while shield arithmetic left 1100-14*20=820; DropShieldAtDeath clears door (0/0, not suppressed), DeathStarted anim_death/anim_death2 24..30fps, ArmDropped false, HeadDropped true",
                        died && z2.Health == 0 && z2.Phase == ActorPhase.Dying && z2.DeathStarted && z2.DeathAnimation is "anim_death" or "anim_death2" && z2.DeathRateFps is >= 24f and <= 30f &&
                        z2.ShieldHealth == 0 && z2.ShieldType == 0 && !z2.ShieldDropParticleSuppressed && !z2.ArmDropped && z2.HeadDropped && !z2.RemoveRequested &&
                        z2.DeathAnimationTicks == (int)MathF.Ceiling((z2.DeathAnimation == "anim_death2" ? 33f : 39f) / z2.DeathRateFps * 100f) && z2.DeathTicks == 0 && z2.CorpseFade == -1,
                        $"died={died} hp={z2.Health} shieldBeforeDeath={hits2[12].Shield}->after={z2.ShieldHealth} type={z2.ShieldType} deathStarted={z2.DeathStarted} anim={z2.DeathAnimation} rate={z2.DeathRateFps:F3} animTicks={z2.DeathAnimationTicks} arm={z2.ArmDropped} head={z2.HeadDropped}");
            }
            Check("Fume-flags 14 hits sequence: hit5 hp170/shield1000, hit9 hp90/shield920 no head, hit10 hp70/shield900 head, hit13 hp10/shield840/type1 alive, hit14 lethal",
                hits2.Count == 14 && hits2[4] == (5, 170, 1000, 1) && hits2[8] == (9, 90, 920, 1) && hits2[9] == (10, 70, 900, 1) && hits2[12] == (13, 10, 840, 1) && hits2[13] == (14, 0, 0, 0),
                string.Join(" ", hits2.Select(x => $"#{x.Hit}:hp{x.Hp}/sh{x.Shield}/t{x.Type}")));
            var visTracks2 = body2.GetVisibleTrackNames();
            var limbImgs2 = ParticleImages(view2);
            var armorNode2 = ArmorDropNode(view2, "shield", "anim_screendoor");
            Log($"DOOR86 flags death0: anim={body2.CurrentAnimation?.Name} auto={body2.AutoAdvance} cursor={body2.Cursor:F2} particles=[{string.Join(",", limbImgs2)}] armorDrop={(armorNode2 is not null)} img={armorNode2?.State?.Definition.Image} visible=[{string.Join(",", visTracks2)}]");
            Check("Fume-flags lethal visuals: seek anim_death, arm restored during death, door tracks hidden, one head particle + one door particle (Zombie_screendoor3.png), no arm particle",
                body2.CurrentAnimation?.Name == z2.DeathAnimation && !body2.AutoAdvance && !body2.IsTrackVisibleNow("anim_screendoor") && body2.IsTrackVisibleNow("Zombie_outerarm_lower") && body2.IsTrackVisibleNow("Zombie_outerarm_upper") && body2.IsTrackVisibleNow("Zombie_outerarm_hand") &&
                limbImgs2.Count(i => i == "particles/ZombieHead.png") == 1 && limbImgs2.All(i => i == "particles/ZombieHead.png") && armorNode2?.State?.Definition.Image == "reanim/Zombie_screendoor3.png",
                $"anim={body2.CurrentAnimation?.Name} auto={body2.AutoAdvance} door={body2.IsTrackVisibleNow("anim_screendoor")} lower={body2.IsTrackVisibleNow("Zombie_outerarm_lower")} upper={body2.IsTrackVisibleNow("Zombie_outerarm_upper")} hand={body2.IsTrackVisibleNow("Zombie_outerarm_hand")} limbs=[{string.Join(",", limbImgs2)}] armorImg={armorNode2?.State?.Definition.Image}");
            var animTicks2 = z2.DeathAnimationTicks;
            int removed2 = -1, hold2 = -1, fade2 = -1; var at202b = false;
            for (var i = 1; i <= animTicks2 + 150; i++)
            {
                rt.Step();
                if (i == 202) at202b = b.Bridge.TryGetActorState(h2) is not null;
                if (z2.CorpseFade >= 0 && hold2 < 0) hold2 = i;
                if (z2.CorpseFade == 5) fade2 = i;
                if (b.Bridge.TryGetActorState(h2) is null) { removed2 = i; break; }
            }
            await Frames(2);
            await Capture("r87_29_door_09_flags14_removed.png");
            Log($"FUME-FLAGS timeline: anim={z2.DeathAnimation} rate={z2.DeathRateFps:F3} animTicks={animTicks2} holdAt=+{hold2} fade5At=+{fade2} removedAt=+{removed2} at202={at202b} deathTicks={z2.DeathTicks} fade={z2.CorpseFade} falling={CueCount(b, "zombie_falling") - fallingBefore}");
            Check("Fume-flags14 pure-Fume death timeline: lands at +animTicks, fade5 at +animTicks+94, removed at +animTicks+99 (>202), still present at +202; no 200-tick fallback, no 12fps auto-play",
                hold2 == animTicks2 && fade2 == animTicks2 + 94 && removed2 == animTicks2 + 99 && removed2 > 202 && at202b && z2.RemoveRequested && z2.Phase == ActorPhase.Dead && z2.CorpseFade == 0 && z2.DeathTicks == animTicks2 + 99,
                $"hold=+{hold2} fade5=+{fade2} removed=+{removed2} animTicks={animTicks2} >202={removed2 > 202} at202={at202b} deathTicks={z2.DeathTicks}");
            Check("Fume-flags14: zombie_falling exactly once across both deaths' cue counter", CueCount(b, "zombie_falling") - fallingBefore == 2, $"delta={CueCount(b, "zombie_falling") - fallingBefore}");
        }
        finally { await Free(b); }
    }

    // ---------------------------------------------------------------- E: real 2-9 Dancer summons Z_10 (PHASE_DANCER_RISING clip, r94 product scale .9)
    private async Task ScenarioZ10Real29()
    {
        Log("=== E: real 2-9 DANCING_ZOMBIE summons four Z_10 backup dancers: PHASE_DANCER_RISING clip through scaled GlobalTransform ===");
        var b = await NewBattle("r87-z10", "2-9", 19, new[] { "FUME_SHROOM", "PUFF_SHROOM", "GRAVE_BUSTER", "HYPNO_SHROOM", "WALL_NUT", "SUNFLOWER" });
        try
        {
            var rt = b.Rt;
            const float dancerX = 600f;
            const int dancerRow = 2;
            var dh = SpawnZombie(b, "Z_09", dancerX, dancerRow);
            var dancer = b.Bridge.TryGetActorState(dh) ?? throw new Exception("Z_09 state missing");
            var dview = ActorNodeFor(b.Bridge, dh) as ZombieActor;
            await Frames(2);
            var summonStep = -1;
            var backups = new List<int>();
            for (var step = 1; step <= 1200; step++)
            {
                // Keep the real dancer on screen; its component still owns moonwalk -> snap -> Hold -> summon.
                dancer.X = dancerX;
                if (dview is not null && GodotObject.IsInstanceValid(dview)) dview.SyncVisualFrame();
                rt.Step();
                var z10 = Snapshots(rt).Where(s => s.IsZombie && s.ActorId == "Z_10").Select(s => s.Handle).ToList();
                if (z10.Count > 0) { summonStep = step; break; }
            }
            await Frames(3);
            backups = Snapshots(rt).Where(s => s.IsZombie && s.ActorId == "Z_10").Select(s => s.Handle).ToList();
            Log($"Z10 summonStep=+{summonStep} backups=[{string.Join(",", backups)}] dancerState={dancer.State} related=[{string.Join(",", dancer.FollowerHandles)}]");
            Check("real 2-9 Z_09 snap drives the real ActorSceneBridge summon: four real Z_10 actors spawned (no direct Z_10 spawn)",
                summonStep > 0 && backups.Count == 4 && dancer.FollowerHandles.Length == 4 && dancer.FollowerHandles.All(f => f != 0),
                $"summonStep=+{summonStep} count={backups.Count} followers=[{string.Join(",", dancer.FollowerHandles)}]");
            if (backups.Count != 4) return;

            var rising = new List<(int Handle, ActorInstance State, ZombieActor View, ReanimPlayer Body)>();
            foreach (var handle in backups)
            {
                var st = b.Bridge.TryGetActorState(handle);
                var view = ActorNodeFor(b.Bridge, handle) as ZombieActor;
                if (st is null || view?.Sprite?.Body is null) throw new Exception("Z_10 view/state missing " + handle);
                view.SyncVisualFrame();
                rising.Add((handle, st, view, view.Sprite.Body));
            }
            var expectedCells = new HashSet<(int Row, float X)> { (dancerRow - 1, dancerX), (dancerRow + 1, dancerX), (dancerRow, dancerX - 100f), (dancerRow, dancerX + 100f) };
            var actualCells = rising.Select(r => (r.State.Row, MathF.Round(r.State.X))).ToHashSet();
            Check("real summon slots: rows [1,3,2,2] at X [600,600,500,700] (dancer row2 X600), all rows on-screen",
                actualCells.SetEquals(expectedCells), string.Join(";", rising.Select(r => $"h{r.Handle}:row{r.State.Row}/x{r.State.X:F1}")));
            var spawnStateOk = true;
            var spawnLines = new List<string>();
            foreach (var (handle, st, view, body) in rising)
            {
                var local = st.GraveRiseClipBottomLocal;
                const float productScale = 0.9f; // r94 user-preference override; source mScaleZombie=.8
                var expectedLocal = GraveRiseRules.DancerClipBottomLocal(st.Altitude, productScale);
                var expectedLine = (body.GlobalTransform * new Vector2(0f, local)).Y;
                var oldUnscaled = body.GlobalPosition.Y + local;
                var spawnUniformsOk = ClipUniformsMatch(body, expectedLine, out _, out var ud);
                var ok = st.State == BackupDancerComponent.StateRising && st.StateTimer == 150 && Near(st.Altitude, -200f) && st.GraveRising &&
                         Near(view.Sprite!.Scale.Y, productScale, 0.001f) && Near(body.GlobalScale.Y, productScale, 0.001f) &&
                         body.ClipBottomLocal is float bl && Near(bl, local, 0.01f) && Near(local, expectedLocal, 0.01f) && Near(local, -101.111f, 0.01f) &&
                         body.ClipMaterialActive && spawnUniformsOk && Near(expectedLine, st.Y + 113f, 0.05f);
                if (!ok) spawnStateOk = false;
                spawnLines.Add($"h{handle}:row{st.Row} x={st.X:F1} state={st.State} timer={st.StateTimer} alt={st.Altitude:F1} GraveRising={st.GraveRising} spriteScaleY={view.Sprite!.Scale.Y:F2} bodyGlobalScaleY={body.GlobalScale.Y:F2} bodyGlobalY={body.GlobalPosition.Y:F1} local={local:F2} (109+alt)/.9={expectedLocal:F2} worldLine={expectedLine:F2} fixedSourceLine=stateY+113={st.Y + 113f:F1} oldUnscaled={oldUnscaled:F2} {ud}");
            }
            Check("all four Z_10 at spawn timer150/alt-200: StateRising => GraveRising=true, r94 product-scale .9 pivot-corrected clip local (109+alt)/.9=-101.111 (source .8: -128.75), Body.GlobalScale.Y=.9, uniform=GlobalTransform*(0,local)=row stateY+113 (unscaled formula 10.11px off)",
                spawnStateOk, string.Join(" | ", spawnLines));
            Log("Z10 spawn: " + string.Join(" | ", spawnLines));

            // Pick the same-row backup at x=500 so every sampled frame is fully on-screen.
            var chosen = rising.FirstOrDefault(r => r.State.Row == dancerRow && r.State.X < dancerX);
            if (chosen.View is null) chosen = rising[0];
            var cst = chosen.State; var cview = chosen.View; var cbody = chosen.Body;
            Log($"Z10 chosen handle={chosen.Handle} row={cst.Row} x={cst.X:F1} stateY={cst.Y:F1}");
            var sampleTimers = new HashSet<int> { 149, 140, 130, 120, 110, 100, 90, 80, 75, 70, 60, 50, 40, 30, 20, 10, 5, 2, 1 };
            var saveTimers = new HashSet<int> { 130, 100, 75, 50, 10, 1 };
            var firstFail = string.Empty;
            var ticksChecked = 0;
            var masksSampled = 0;
            var failsBefore = _fails;
            var initialLine = (cbody.GlobalTransform * new Vector2(0f, cbody.ClipBottomLocal ?? 0f)).Y;
            var mInit = await CaptureMasksAsync(cview, cbody, cbody.ClipBottomLocal ?? float.NaN, "r87_z10_t150_spawn_hidden");
            AssertClipMask("Z_10 spawn timer150 alt-200: fully hidden below world line 353 (real noclip body is below, clip mask empty)", mInit, initialLine);
            masksSampled++;
            Log($"Z10 initial mask: line={initialLine:F2} clip={mInit.ClipMask.Count} noclip={mInit.NoClipMask.Count} noclipMaxY={mInit.NoClipMask.MaxY}");

            for (var step = 1; step <= 150; step++)
            {
                dancer.X = dancerX;
                rt.Step();
                foreach (var (_, _, rview, _) in rising) rview.SyncVisualFrame();
                var tickOk = true;
                foreach (var (handle, st, view, body) in rising)
                {
                    if (st.State == BackupDancerComponent.StateRising)
                    {
                        var local = st.GraveRiseClipBottomLocal;
                        var expectedGlobal = st.Y + st.Definition.VisualRootOffsetY + 12f - st.Altitude; // r94 product .9: +120*(1-.9) pivot (original .8: +24)
                        var expectedLine = (body.GlobalTransform * new Vector2(0f, local)).Y;
                        var unscaledLine = body.GlobalPosition.Y + local;
                        var ok = st.GraveRising && Near(local, (109f + st.Altitude) / 0.9f, 0.01f) &&
                                 body.ClipBottomLocal is float bl && Near(bl, local, 0.01f) && body.ClipMaterialActive &&
                                 Near(body.GlobalPosition.Y, expectedGlobal, 0.05f) && Near(body.GlobalScale.Y, 0.9f, 0.001f) &&
                                 ClipUniformsMatch(body, expectedLine, out _, out _) &&
                                 Near(expectedLine, body.GlobalPosition.Y + body.GlobalScale.Y * local, 0.02f) &&
                                 Near(expectedLine, st.Y + 113f, 0.05f);
                        if (!ok) { tickOk = false; if (firstFail.Length == 0) firstFail = $"step={step} h{handle} timer={st.StateTimer} alt={st.Altitude:F2} local={local:F2} bodyLocal={(body.ClipBottomLocal.HasValue ? body.ClipBottomLocal.Value.ToString("F2") : "null")} bodyGlobalY={body.GlobalPosition.Y:F2} expectedGlobal={expectedGlobal:F2} scaleY={body.GlobalScale.Y:F2} line={expectedLine:F2} unscaled={unscaledLine:F2} sourceLine={st.Y + 113f:F2}"; }
                    }
                    else
                    {
                        var cleared = !st.GraveRising && Near(st.Altitude, 0f, 0.001f) && st.State == BackupDancerComponent.StateDancingLeft &&
                                      body.ClipBottomLocal is null && !body.ClipMaterialActive && ClipMaterials(body).Count == 0;
                        if (!cleared) { tickOk = false; if (firstFail.Length == 0) firstFail = $"step={step} h{handle} not-rising state={st.State} GraveRising={st.GraveRising} alt={st.Altitude:F2} clip={(body.ClipBottomLocal.HasValue ? body.ClipBottomLocal.Value.ToString("F2") : "null")} active={body.ClipMaterialActive} mats={ClipMaterials(body).Count}"; }
                    }
                }
                if (!tickOk) { /* firstFail has details; final check asserts empty */ }
                ticksChecked++;
                if (cst.State == BackupDancerComponent.StateRising && sampleTimers.Contains(cst.StateTimer))
                {
                    cview.SyncVisualFrame();
                    var localNow = cst.GraveRiseClipBottomLocal;
                    var worldNow = (cbody.GlobalTransform * new Vector2(0f, localNow)).Y;
                    var m = await CaptureMasksAsync(cview, cbody, localNow, saveTimers.Contains(cst.StateTimer) ? $"r87_z10_t{step:D3}_c{cst.StateTimer:D3}" : null);
                    AssertClipMask($"real Z_10 tick+{step} timer={cst.StateTimer} alt={cst.Altitude:F1} local={localNow:F2} scaleY=.9 worldLine={worldNow:F2}: clip mask == noclip above that line", m, worldNow);
                    masksSampled++;
                    if (cst.StateTimer == 75 || cst.StateTimer == 1)
                        Log($"Z10 sample timer={cst.StateTimer}: stateY={cst.Y:F1} alt={cst.Altitude:F2} local={localNow:F2} bodyGlobalY={cbody.GlobalPosition.Y:F2} worldLine={worldNow:F2} oldUnscaled={cbody.GlobalPosition.Y + localNow:F2} clip={m.ClipMask.Count}px maxY={(m.ClipMask.Count == 0 ? -1 : m.ClipMask.MaxY)} noclip={m.NoClipMask.Count}px maxY={m.NoClipMask.MaxY}");
                }
            }
            Check("real Z_10 rise all ticks 1..150 x four backups: StateRising => GraveRising, r94 local=(109+alt)/.9, uniform == GlobalTransform*(0,local) == stateY+113, all four cleared to dancing at timer0",
                firstFail.Length == 0 && ticksChecked == 150 && rising.Count == 4, firstFail.Length > 0 ? firstFail : $"ticksChecked={ticksChecked} backups={rising.Count}");
            Check("real Z_10 pixel masks at spawn + representative rising timers: every clip frame equals the live noclip mask above the world line (none below); kept pixels identical (scale .9 GlobalTransform line)",
                _fails == failsBefore && masksSampled > 1, $"masksSampled={masksSampled} timers=[150,{string.Join(",", sampleTimers.OrderByDescending(x => x))}] firstFail={(firstFail.Length > 0 ? firstFail : "none")}");
            Check("real Z_10 rise end: all four State=DancingLeft, GraveRising false, altitude 0, clip shader/material cleared; clip local/line regression on scaled parent covered",
                rising.All(r => r.State.State == BackupDancerComponent.StateDancingLeft && !r.State.GraveRising && Near(r.State.Altitude, 0f, 0.001f) && r.Body.ClipBottomLocal is null && !r.Body.ClipMaterialActive && ClipMaterials(r.Body).Count == 0),
                string.Join(",", rising.Select(r => $"h{r.Handle}:state={r.State.State},rise={r.State.GraveRising},alt={r.State.Altitude:F2},clip={(r.Body.ClipBottomLocal.HasValue ? r.Body.ClipBottomLocal.Value.ToString("F2") : "null")}")));
            Log($"Z10 summary: summonStep=+{summonStep} ticksChecked={ticksChecked} masksSampled={masksSampled} firstFail={(firstFail.Length > 0 ? firstFail : "none")}");
        }
        finally { await Free(b); }
    }

    private static ZombieActor? GetViewFor(ActorSceneBridge bridge, int handle) => ActorNodeFor(bridge, handle) as ZombieActor;

    // ---------------------------------------------------------------- D: real 1-5 smoke
    private async Task ScenarioSmoke15()
    {
        Log("=== D: real 1-5 Wall-nut Bowling boot/step smoke (real window) ===");
        var b = await NewBattle("r87-15", "1-5", 5, Array.Empty<string>(), seekToBattle: true);
        try
        {
            var rt = b.Rt;
            Log($"BOOT15 battleStart={rt.BattleStartTick} daveTutorial={rt.DaveTutorialState} active={rt.WallnutBowlingActive} cards=[{string.Join(",", rt.BattleCards.Select(c => c.CardId))}]");
            Check("real 1-5 reaches Battle: WallnutBowlingActive, WALL_NUT card available, 5 day rows with no graves",
                rt.Phase == LevelPhase.Battle && rt.WallnutBowlingActive && SlotOf(rt, "WALL_NUT") >= 0 && rt.Plan.Rows == 5 && rt.GraveCount == 0,
                $"phase={rt.Phase} active={rt.WallnutBowlingActive} slot={SlotOf(rt, "WALL_NUT")} rows={rt.Plan.Rows} graves={rt.GraveCount} cards=[{string.Join(",", rt.BattleCards.Select(c => c.CardId))}]");
            var tick0 = rt.BattleTick;
            for (var i = 0; i < 180; i++) rt.Step();
            await Frames(2);
            await Capture("r87_15_smoke_after180.png");
            Log($"SMOKE15 battleTick {tick0}->{rt.BattleTick} phase={rt.Phase} active={rt.WallnutBowlingActive} aliveZombies={Snapshots(rt).Count(s => s.IsZombie && s.IsAlive)} plants={Snapshots(rt).Count(s => s.IsPlant && s.IsAlive)}");
            Check("real 1-5 steps 180 real 100Hz ticks without exception; battle still live and bowling mode intact",
                rt.BattleTick - tick0 >= 180 && rt.Phase is LevelPhase.Battle or LevelPhase.Won && rt.WallnutBowlingActive,
                $"tickDelta={rt.BattleTick - tick0} phase={rt.Phase} active={rt.WallnutBowlingActive}");
        }
        finally { await Free(b); }
    }

    private async Task RunAsync()
    {
        try
        {
            if (_only == "all" || _only.Contains("clip")) await ScenarioClipControlled();
            if (_only == "all" || _only.Contains("particles")) await ScenarioParticles29();
            if (_only == "all" || _only.Contains("door")) await ScenarioFumeDoor29();
            if (_only == "all" || _only.Contains("z10")) await ScenarioZ10Real29();
            if (_only == "all" || _only.Contains("smoke")) await ScenarioSmoke15();
            Log("DONE");
        }
        catch (Exception e)
        {
            _fails++;
            GD.PrintErr("R87 EXCEPTION " + e);
            _summary.Add("EXCEPTION " + e);
        }
        Log($"R87 SUMMARY checks={_checks} pass={_checks - _fails} fail={_fails}");
        File.WriteAllLines(Path.Combine(_out, "summary.txt"), _summary);
        Engine.TimeScale = 1;
        GetTree().Quit(_fails == 0 ? 0 : 1);
    }
}
