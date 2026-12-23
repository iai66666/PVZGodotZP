using System;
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
/// r120 real-window probe: original pool ducky-tube appearance for plain-reanim zombies.
/// Source: PvZ-Portable Zombie.cpp SetupReanimLayers (932-971), LoadPlainZombieReanim
/// (1014-1037), SetupWaterTrack (10690-10697), PlayDeathAnim (9019-9023), UpdateDeath
/// (9101, 9287-9289). Nothing here reads a level id or an actor id to decide the appearance:
/// the only inputs are the data block reanim.poolWaterAppearance + Host.IsWaterRow(Row) at
/// Bind, mirroring the source mPlantRow[mRow] == PLANTROW_POOL row test.
/// </summary>
public partial class R120DuckyTubeProbe : Node2D
{
    private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;
    private static readonly string[] PoolIds = { "Z_01", "Z_02", "Z_03", "Z_04" };
    private static readonly string[] TrackNames = { "Zombie_duckytube", "Zombie_whitewater", "Zombie_whitewater2" };
    private static readonly (string Name, int Start, int End)[] SourceAnimations =
    {
        ("anim_idle", 0, 28), ("anim_idle2", 29, 43), ("anim_walk", 44, 90), ("anim_walk2", 91, 137),
        ("anim_eat", 138, 177), ("anim_death", 178, 216), ("anim_death2", 217, 249), ("anim_swim", 250, 291),
        ("anim_superlongdeath", 292, 428), ("anim_waterdeath", 429, 453), ("anim_dance", 454, 503),
    };
    private string _outDir = "work/r120-probe";
    private string _tag = "run";
    private string _level = "3-1";
    private int _passed, _failed;
    private Image? _lastShot;
    private static string F(float v) => v.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);
    private static string V(Vector2 v) => $"({F(v.X)},{F(v.Y)})";
    private void Check(string name, bool ok, string detail = "")
    {
        if (ok) _passed++; else _failed++;
        GD.Print((ok ? "R120 DUCK PASS " : "R120 DUCK FAIL ") + name + (detail.Length > 0 ? " detail=" + detail : ""));
    }
    private static void Log(string text) => GD.Print("R120 DUCK META " + text);
    private async Task Frames(int n) { for (var i = 0; i < n; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); }
    private static T Fld<T>(object o, string name) => (T)o.GetType().GetField(name, Flags)!.GetValue(o)!;
    private static void SetFld(object o, string name, object? value) => o.GetType().GetField(name, Flags)!.SetValue(o, value);
    private static LevelRuntime Runtime(LevelScene s) => Fld<LevelRuntime>(s, "_runtime");
    private static ActorSceneBridge Bridge(LevelRuntime rt) => (ActorSceneBridge)rt.Bridge;
    private static Actor? NodeFor(LevelRuntime rt, long handle)
    {
        var dict = (System.Collections.IDictionary)typeof(ActorSceneBridge).GetField("_actors", Flags)!.GetValue(rt.Bridge)!;
        foreach (var value in dict.Values) if (value is Actor a && a.State.Handle == handle) return a;
        return null;
    }
    private static int KillAllZombies(LevelRuntime rt)
    {
        if (rt.Bridge is not IActorCombatBridge combat) return 0;
        var n = 0;
        foreach (var s in combat.SnapshotActors())
            if (s.IsZombie && (s.IsAlive || !s.MowerSquashStarted) && combat.KillActorWithLoot(s.Handle)) n++;
        return n;
    }
    private async Task ClearZombies(LevelRuntime rt)
    {
        for (var i = 0; i < 4; i++)
        {
            KillAllZombies(rt);
            rt.Step();
            await Frames(1);
            if (Bridge(rt).OnBoardZombieCount == 0) break;
        }
        rt.Step(); await Frames(1);
    }

    // ---- original reanim frame oracle, read off Zombie.json tracks 26/27/37 (loader inherits a
    // missing keyframe field from the previous one, so the f=0/f=-1 spans below are contiguous):
    //   Zombie_duckytube  visible 0..177, 250..291, 429..450, 454..503
    //   Zombie_whitewater visible 250..291 (only anim_swim)
    //   Zombie_whitewater2 visible 429..453 (only anim_waterdeath)
    // Land anim_death 178..216, anim_death2 217..249 and anim_superlongdeath 292..428 carry no
    // ducky cels at all; anim_waterdeath hides the tube for its last 3 frames (451..453).
    private static bool InRange(int f, params (int Lo, int Hi)[] r) { foreach (var x in r) if (f >= x.Lo && f <= x.Hi) return true; return false; }
    private static bool OracleDucky(int f) => InRange(f, (0, 177), (250, 291), (429, 450), (454, 503));
    private static bool OracleWhitewater(int f) => f >= 250 && f <= 291;
    private static bool OracleWhitewater2(int f) => f >= 429 && f <= 453;
    private static bool Oracle(int track, int f) => track == 0 ? OracleDucky(f) : track == 1 ? OracleWhitewater(f) : OracleWhitewater2(f);

    private static bool FrameHasCel(ReanimTrack? track, int f) =>
        track is not null && f >= 0 && f < track.Frames.Length && Mathf.RoundToInt(track.Frames[f].F) >= 0 &&
        !string.IsNullOrEmpty(track.Frames[f].Image);

    private void CheckDefinitionFrames(ReanimPlayer body)
    {
        for (var t = 0; t < TrackNames.Length; t++)
        {
            var track = body.Definition!.FindTrack(TrackNames[t]);
            var bad = new List<string>();
            for (var f = 0; f < 504; f++)
                if (FrameHasCel(track, f) != Oracle(t, f)) bad.Add(f.ToString());
            Check($"reanim data {TrackNames[t]}: loaded cel presence matches original Zombie.json oracle on all 504 frames",
                track is not null && bad.Count == 0, "mismatchFrames=" + string.Join(",", bad.Take(20)));
        }
        var swimFrame = body.Definition!.FindTrack("Zombie_duckytube")!.Frames[260];
        var walkFrame = body.Definition!.FindTrack("Zombie_duckytube")!.Frames[60];
        Check("ducky image is DUCKYTUBE_INWATER during anim_swim (frame 260) and plain DUCKYTUBE in anim_walk (frame 60)",
            string.Equals(swimFrame.Image, "IMAGE_REANIM_ZOMBIE_DUCKYTUBE_INWATER", StringComparison.Ordinal) &&
            string.Equals(walkFrame.Image, "IMAGE_REANIM_ZOMBIE_DUCKYTUBE", StringComparison.Ordinal),
            $"swim={swimFrame.Image} walk={walkFrame.Image}");
    }

    /// <summary>Sweep the real ReanimPlayer over every authored frame of each source animation.
    /// For a pool-active zombie visibility must equal the original keyframe oracle; for a land or
    /// preview zombie HiddenTracks must suppress the ducky tube on every frame.</summary>
    private void SweepFrames(ZombieActor actor, bool poolActive, string prefix)
    {
        var body = actor.Sprite!.Body!;
        var duckyMis = 0; var whiteMis = 0; var white2Mis = 0;
        for (var t = 0; t < TrackNames.Length; t++)
        {
            var trackName = TrackNames[t];
            for (var a = 0; a < SourceAnimations.Length; a++)
            {
                var (an, start, end) = SourceAnimations[a];
                if (body.Definition!.FindAnimation(an) is null) { Check($"{prefix} animation {an} exists", false); continue; }
                body.Play(an, loop: true, speed: 0f);
                var count = end - start + 1;
                // Loop sampling reaches frames start..end-1 via SeekFramePosition (the last
                // frame is the interpolation target of the final interval only).
                for (var i = 0; i < count - 1; i++)
                {
                    body.SeekFramePosition(i);
                    var f = start + i;
                    // r128 USER-REQUESTED DEVIATION: pool-activated zombies keep the ducky ring
                    // on the two land death clips (anim_death/anim_death2), where the original
                    // data still has f=-1. Effective expected = original oracle OR that keep.
                    var keepOnLandDeath = poolActive && t == 0 && (an is "anim_death" or "anim_death2") && body.LandDeathKeep is not null;
                    var expected = poolActive && (Oracle(t, f) || keepOnLandDeath);
                    var vis = body.IsTrackVisibleNow(trackName);
                    var listed = body.GetVisibleTrackNames().Contains(trackName);
                    if (vis != expected || listed != expected)
                    {
                        if (t == 0) duckyMis++; else if (t == 1) whiteMis++; else white2Mis++;
                        if (duckyMis + whiteMis + white2Mis <= 8)
                            Log($"{prefix} sweep mismatch {trackName} {an} frame={f} vis={vis} listed={listed} exp={expected}");
                    }
                }
            }
        }
        Check($"{prefix}: ducky-tube visibility oracle over all 11 source clips x frames (pool={poolActive})", duckyMis == 0, $"mismatches={duckyMis}");
        Check($"{prefix}: Zombie_whitewater visibility oracle = anim_swim frames 250..291 only", whiteMis == 0, $"mismatches={whiteMis}");
        Check($"{prefix}: Zombie_whitewater2 visibility oracle = anim_waterdeath frames 429..453 only", white2Mis == 0, $"mismatches={white2Mis}");
        actor.SyncVisualFrame();
    }

    public override void _Ready()
    {
        foreach (var arg in OS.GetCmdlineUserArgs())
        {
            if (arg.StartsWith("--out=", StringComparison.Ordinal)) _outDir = arg[6..];
            else if (arg.StartsWith("--tag=", StringComparison.Ordinal)) _tag = arg[6..];
            else if (arg.StartsWith("--level=", StringComparison.Ordinal)) _level = arg[8..];
        }
        _outDir = Path.GetFullPath(_outDir);
        _ = RunAsync();
    }

    private string WriteProfile(string name, LevelDef level)
    {
        var unlocks = level.Definition.SeedBank?.Chooser?.Pool?.ToList() ?? new List<string>();
        if (!unlocks.Contains("SHOVEL")) unlocks.Add("SHOVEL");
        var payload = new Dictionary<string, object?>
        {
            ["Name"] = name, ["Language"] = "zh-Hans", ["Level"] = Math.Min(50, level.Definition.Index + 1),
            ["Unlocks"] = unlocks, ["AdventureFinished"] = false, ["Purchases"] = 0,
            ["StorePurchases"] = new Dictionary<string, int> { ["POOL_CLEANER"] = 1 },
        };
        var dir = Path.Combine(_outDir, "profiles");
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, name + ".json");
        File.WriteAllText(path, JsonSerializer.Serialize(payload));
        return path;
    }

    private async Task<Image?> Capture(string name)
    {
        await Frames(2);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        var image = GetViewport().GetTexture()?.GetImage();
        if (image == null) { Check("capture " + name, false, "no viewport image"); return null; }
        _lastShot = image;
        var path = Path.Combine(_outDir, _tag + "_" + name + ".png");
        var err = image.SavePng(path);
        Check("capture " + name, err == Error.Ok && File.Exists(path), $"path={path} size={image.GetWidth()}x{image.GetHeight()}");
        return image;
    }

    private static (int Count, int MinX, int MinY, int MaxX, int MaxY) PixelDiff(Image a, Image b, int threshold = 12)
    {
        if (a.GetWidth() != b.GetWidth() || a.GetHeight() != b.GetHeight()) return (0, 0, 0, 0, 0);
        var count = 0; int minX = int.MaxValue, minY = int.MaxValue, maxX = -1, maxY = -1;
        for (var y = 0; y < a.GetHeight(); y++)
        for (var x = 0; x < a.GetWidth(); x++)
        {
            var ca = a.GetPixel(x, y); var cb = b.GetPixel(x, y);
            var d = MathF.Abs(ca.R - cb.R) + MathF.Abs(ca.G - cb.G) + MathF.Abs(ca.B - cb.B) + MathF.Abs(ca.A - cb.A);
            if (d * 255f > threshold) { count++; if (x < minX) minX = x; if (y < minY) minY = y; if (x > maxX) maxX = x; if (y > maxY) maxY = y; }
        }
        return (count, minX == int.MaxValue ? 0 : minX, minY == int.MaxValue ? 0 : minY, maxX, maxY);
    }

    /// <summary>Hide the given tracks for one capture, restore, and return the pixel delta. This
    /// measures the actual painted pixels of a track in the real window (not just the flag).</summary>
    private async Task<(int Count, int MinX, int MinY, int MaxX, int MaxY)> MeasureTrackPixels(ZombieActor actor, string suffix, params string[] tracks)
    {
        var body = actor.Sprite!.Body!;
        var withTracks = await Capture(suffix + "_with");
        foreach (var t in tracks) body.HiddenTracks.Add(t);
        body.QueueRedraw();
        foreach (var tn in tracks) { var tr = body.Definition?.FindTrack(tn); string info = ""; if (tr is not null) { var fr = tr.Frames[Math.Max(0, Math.Min(tr.Frames.Length - 1, (int)MathF.Floor(body.Cursor)))]; var ti = body.Definition?.GetTexture(fr.Image); info = $"f={fr.F:.0} img={fr.Image} A={fr.A} tex={(ti is null ? "null" : ti.Texture.GetWidth() + "x" + ti.Texture.GetHeight() + " cols=" + ti.Columns)}"; } Log($"hide-diag {suffix} {tn} visNow={body.IsTrackVisibleNow(tn)} hidden={body.HiddenTracks.Contains(tn)} cursor={F(body.Cursor)} {info}"); }
        var without = await Capture(suffix + "_without");
        foreach (var t in tracks) body.HiddenTracks.Remove(t);
        body.QueueRedraw();
        await Frames(1);
        if (withTracks is null || without is null) return (0, 0, 0, 0, 0);
        return PixelDiff(withTracks, without);
    }

    private static void ConfirmThroughScene(LevelScene scene, IReadOnlyList<string> picks)
    {
        var confirm = typeof(LevelScene).GetMethod("ConfirmChooser", Flags, null, new[] { typeof(IReadOnlyList<string>) }, null)!;
        confirm.Invoke(scene, new object[] { picks });
        typeof(LevelScene).GetMethod("AdvanceChooserForTest", Flags)!.Invoke(scene, new object[] { 200 });
    }

    private async Task<(LevelScene? Scene, LevelRuntime? Runtime)> OpenBattle(LevelDef level)
    {
        OS.SetEnvironment("PVZ_PROFILE_PATH", WriteProfile("r120_" + _tag, level));
        var packed = GD.Load<PackedScene>("res://src/Scenes/LevelScene.tscn") ?? throw new Exception("LevelScene missing");
        var scene = packed.Instantiate<LevelScene>();
        typeof(LevelScene).GetField("_levelId", Flags)!.SetValue(scene, _level);
        AddChild(scene);
        await Frames(3);
        var runtimeField = typeof(LevelScene).GetField("_runtime", Flags)!.GetValue(scene);
        if (runtimeField is not LevelRuntime rt) return (scene, null);
        var guard = 0;
        while (rt.Phase != LevelPhase.Chooser && rt.Phase != LevelPhase.Battle && guard++ < 100000)
        {
            if (rt.DaveTimelineFrozen) rt.DevSkipDaveToIdle();
            rt.Step();
        }
        if (rt.Phase == LevelPhase.Chooser)
        {
            IReadOnlyList<string> pool = level.Definition.SeedBank?.Chooser?.Pool ?? new List<string>();
            var required = Math.Max(1, Math.Min(pool.Count, level.Definition.SeedBank?.Chooser?.Required ?? 6));
            ConfirmThroughScene(scene, pool.Take(required).ToArray());
        }
        guard = 0;
        while (rt.Phase != LevelPhase.Battle && guard++ < 100000)
        {
            if (rt.DaveTimelineFrozen) rt.DevSkipDaveToIdle();
            rt.Step();
        }
        return (scene, rt);
    }

    private static (int Handle, ZombieActor? Actor) SpawnZ(LevelRuntime rt, string id, float x, int row, bool preview = false, bool ai = true, bool waveFade = false)
    {
        var bridge = Bridge(rt);
        var y = BoardGeometry.GetZombiePosYBasedOnRow(x, row, rt.Plan.Terrain);
        var h = bridge.Spawn(new ActorSpawnRequest(id, x, y, row, ai, preview, string.Empty, Array.Empty<string>(), WaveEntranceFade: waveFade));
        return (h.Id, NodeFor(rt, h.Id) as ZombieActor);
    }

    private static void FinishMower(LevelRuntime rt, int row)
    {
        var mowers = Fld<Dictionary<int, MowerRuntime>>(rt, "_mowers");
        if (mowers.TryGetValue(row, out var m)) m.Phase = MowerPhase.Finished;
    }
    private static void SetMind(ActorInstance st, bool v) => typeof(ActorInstance).GetProperty("MindControlled", Flags)!.GetSetMethod(true)!.Invoke(st, new object[] { v });
    private static bool DuckyVisible(ZombieActor? a) => a?.Sprite?.Body is { } b && b.IsTrackVisibleNow("Zombie_duckytube");
    private static bool WhiteVisible(ZombieActor? a) => a?.Sprite?.Body is { } b && b.IsTrackVisibleNow("Zombie_whitewater");
    private static bool White2Visible(ZombieActor? a) => a?.Sprite?.Body is { } b && b.IsTrackVisibleNow("Zombie_whitewater2");
    private static bool HasHidden(ZombieActor? a, string t) => a?.Sprite?.Body?.HiddenTracks.Contains(t) ?? false;

    private async Task RunAsync()
    {
        LevelScene? scene = null;
        try
        {
            Directory.CreateDirectory(_outDir);
            Engine.TimeScale = 0.0; GetTree().Paused = false;
            var data = GameDataLoader.LoadEmbedded();
            var catalog = ActorCatalog.LoadEmbedded();
            var level = data.Levels.FirstOrDefault(l => l.Definition.Id == _level) ?? throw new Exception("missing level " + _level);
            var plan0 = LevelInterpreter.Interpret(level.Definition, data)!;
            GD.Print($"R120 DUCK META level={_level} terrain={plan0.Terrain} rows={BoardGeometry.RowsFor(plan0.Terrain)} tag={_tag} screen={DisplayServer.WindowGetSize()} windowmode=" + OS.GetCmdlineArgs().Length);

            // ---------- static data contract
            foreach (var id in PoolIds)
            {
                var d = catalog.Zombies.First(z => z.Id == id);
                var app = d.Reanim?.PoolWaterAppearance;
                Check($"data {id}: reanim.poolWaterAppearance exists and shows Zombie_duckytube + Zombie_whitewater",
                    app is not null && app.ShowTrackPrefixes.Contains("Zombie_duckytube") && app.ShowTrackPrefixes.Contains("Zombie_whitewater"),
                    "status=" + d.Status + " canGoInPool=" + d.CanGoInPool);
                Check($"data {id}: whitewater/whitewater2 ignore color override and extra additive (SetupWaterTrack)",
                    app is not null && app.IgnoreColorOverrideTracks.Contains("Zombie_whitewater") && app.IgnoreColorOverrideTracks.Contains("Zombie_whitewater2") &&
                    app.IgnoreExtraAdditiveTracks.Contains("Zombie_whitewater") && app.IgnoreExtraAdditiveTracks.Contains("Zombie_whitewater2"));
                Check($"data {id}: DeathDefinition water clip anim_waterdeath=25 frames; HoldTicks=100 PoolHoldTicks=10",
                    d.Death is not null && d.Death.WaterAnimation == "anim_waterdeath" && d.Death.FramesFor("anim_waterdeath") == 25 &&
                    d.Death.FramesFor("anim_death") == 39 && d.Death.FramesFor("anim_death2") == 33 && d.Death.PoolHoldTicks == 10 && d.Death.HoldTicks == 100);
            }
            var z5 = catalog.Zombies.First(z => z.Id == "Z_05"); var z6 = catalog.Zombies.First(z => z.Id == "Z_06"); var z8 = catalog.Zombies.First(z => z.Id == "Z_08");
            Check("different reanims (Z_05 pole, Z_06 paper, Z_08 football) carry no poolWaterAppearance",
                z5.Reanim?.PoolWaterAppearance is null && z6.Reanim?.PoolWaterAppearance is null && z8.Reanim?.PoolWaterAppearance is null);
            var z11 = catalog.Zombies.First(z => z.Id == "Z_11");
            Check("r144 Z_11 DUCKY_TUBE_ZOMBIE stays dataOnly but has the same-Zombie preview visual + always-active ducky type arm",
                z11.Status == ActorImplementationStatus.DataOnly && z11.Reanim?.Body == "Zombie" &&
                z11.Reanim?.PoolWaterAppearance?.AlwaysActive == true && z11.Idle is not null && z11.Shadow is not null);

            (scene, var rt) = await OpenBattle(level);
            if (rt is null) { Check($"LevelScene battle opened {_level}", false, "runtime null"); return; }
            Check($"battle reached {_level}, terrain Pool, rows 6", rt.Phase == LevelPhase.Battle && rt.Plan.Terrain == TerrainKind.Pool && rt.Layout.Rows == 6, $"phase={rt.Phase} terrain={rt.Plan.Terrain} rows={rt.Layout.Rows}");
            var killGuard = 0; while (rt.MowerPhaseFor(Math.Min(1, rt.Layout.Rows - 1)) != MowerPhase.Idle && killGuard++ < 3000) rt.Step();
            await ClearZombies(rt);
            var bridge = Bridge(rt);

            // ---------- frame oracle from the loaded reanim definition (Zombie.json)
            {
                var probeActor = SpawnZ(rt, "Z_01", 520f, 0).Actor!;
                CheckDefinitionFrames(probeActor.Sprite!.Body!);
                await ClearZombies(rt);
            }

            // ---------- A. spawn: four ids on pool rows 2/3, four on land rows 0/1/4/5
            var poolPlaces = new (string Id, float X, int Row)[] { ("Z_01", 500f, 2), ("Z_02", 570f, 2), ("Z_03", 500f, 3), ("Z_04", 570f, 3) };
            var landPlaces = new (string Id, float X, int Row)[] { ("Z_01", 460f, 0), ("Z_02", 540f, 1), ("Z_03", 500f, 4), ("Z_04", 580f, 5) };
            var poolActors = new List<(string Id, int Handle, ZombieActor Actor)>();
            var landActors = new List<(string Id, int Handle, ZombieActor Actor)>();
            foreach (var p in poolPlaces)
            {
                var s = SpawnZ(rt, p.Id, p.X, p.Row);
                if (s.Actor is null) { Check($"spawn {p.Id} row{p.Row}", false, "no actor"); continue; }
                s.Actor.SyncVisualFrame();
                poolActors.Add((p.Id, s.Handle, s.Actor));
                var a = s.Actor;
                Check($"spawn {p.Id} pool row{p.Row}: PoolWaterAppearanceActive=true, ducky/whitewater un-hidden",
                    a.PoolWaterAppearanceActive && !HasHidden(a, "Zombie_duckytube") && !HasHidden(a, "Zombie_whitewater") && !HasHidden(a, "Zombie_whitewater2"),
                    "hidden=[" + string.Join(",", a.Sprite!.Body!.HiddenTracks) + "]");
                Check($"spawn {p.Id} pool row{p.Row}: same actor type/health/armor/flag unchanged (no type swap to Z_11)",
                    a.State.ActorId.Value == p.Id && a.State.Definition.Reanim!.Body == "Zombie" && a.State.Health == 270);
                Check($"spawn {p.Id} pool row{p.Row}: ducky drawn now (initial walk clip)", DuckyVisible(a), "clip=" + a.Sprite.Body.CurrentAnimation?.Name);
            }
            foreach (var p in landPlaces)
            {
                var s = SpawnZ(rt, p.Id, p.X, p.Row);
                if (s.Actor is null) { Check($"spawn {p.Id} row{p.Row}", false, "no actor"); continue; }
                s.Actor.SyncVisualFrame();
                landActors.Add((p.Id, s.Handle, s.Actor));
                var a = s.Actor;
                Check($"spawn {p.Id} land row{p.Row}: PoolWaterAppearanceActive=false, all three tracks hidden",
                    !a.PoolWaterAppearanceActive && HasHidden(a, "Zombie_duckytube") && HasHidden(a, "Zombie_whitewater") && HasHidden(a, "Zombie_whitewater2"));
                Check($"spawn {p.Id} land row{p.Row}: ducky not drawn", !DuckyVisible(a), "clip=" + a.Sprite!.Body?.CurrentAnimation?.Name);
            }
            await Capture("A_spawn_pool4_land4");

            // frame sweep on real players while nothing has stepped yet
            SweepFrames(poolActors[0].Actor, true, "pool Z_01");
            SweepFrames(poolActors[1].Actor, true, "pool Z_02");
            SweepFrames(poolActors[2].Actor, true, "pool Z_03");
            SweepFrames(poolActors[3].Actor, true, "pool Z_04");
            SweepFrames(landActors[0].Actor, false, "land Z_01");
            SweepFrames(landActors[3].Actor, false, "land Z_04");

            // ---------- B. let the pool actors settle into the water (CheckForPool -> IN_TO_POOL 40 ticks -> NORMAL/anim_swim)
            for (var i = 0; i < 52; i++) rt.Step();
            await Frames(2);
            foreach (var item in poolActors)
            {
                var a = item.Actor; var st = a.State;
                a.SyncVisualFrame();
                Check($"pool {item.Id} after 52 ticks: InPool, PoolHeight Normal, altitude -40, waterline clip local=121-(-alt-7)=88",
                    st.InPool && st.PoolHeight == PoolHeight.Normal && MathF.Abs(st.Altitude + 40f) < 0.01f && st.IsAlive &&
                    a.Sprite?.Body is { } b && b.ClipMaterialActive && MathF.Abs((b.ClipBottomLocal ?? -999f) - (121f - (-st.Altitude - 7f))) < 0.05f,
                    $"inPool={st.InPool} height={st.PoolHeight} alt={F(st.Altitude)} clip={a.Sprite?.Body?.ClipBottomLocal} x={F(st.X)}");
                Check($"pool {item.Id} swimming: clip={a.Sprite?.Body?.CurrentAnimation?.Name}, ducky + whitewater drawn",
                    (a.Sprite?.Body?.CurrentAnimation?.Name ?? "") == "anim_swim" && DuckyVisible(a) && WhiteVisible(a) && !White2Visible(a),
                    "visible=[" + string.Join(",", a.Sprite?.Body?.GetVisibleTrackNames() ?? new List<string>()) + "]");
            }
            Check("land zombies still not InPool and ducky never drawn after 52 ticks",
                landActors.All(x => !x.Actor.State.InPool && !DuckyVisible(x.Actor) && HasHidden(x.Actor, "Zombie_duckytube")));
            await Capture("B_pool_swim_land_walk");

            // actual painted-pixel proof: hide the tracks for one frame and diff the viewport.
            // Other actors are hidden only for this measurement so a lower-row zombie cannot
            // occlude the measured track (the normal render is verified before/after).
            {
                foreach (var oth in poolActors.Skip(1)) oth.Actor.Visible = false;
                foreach (var oth in landActors) oth.Actor.Visible = false;
                // r122: ordinary PoolSplash now emits the real REANIM_SPLASH at row render-order+1
                // (source 6914), which paints over the swimming zombie while alive. Hide these
                // unrelated transient splash sprites for the whitewater pixel count only, exactly
                // like the other occluding actors above; restored before the next assertions.
                var hiddenSplashes = new List<ReanimPlayer>();
                var splashDict = (System.Collections.IDictionary)typeof(LevelScene).GetField("_splashNodes", Flags)!.GetValue(scene)!;
                foreach (var sv in splashDict.Values) if (sv is SplashVisualNode sn && GodotObject.IsInstanceValid(sn.Player) && sn.Player.Visible) { sn.Player.Visible = false; hiddenSplashes.Add(sn.Player); }
                var z = poolActors[0].Actor;
                // r122: CheckForPool now spawns real Splash visuals at each pool zombie (the old
                // pool_splash particle is gone). Hide those unrelated overlay nodes for the track
                // pixel diff so a white Splash frame cannot mask the whitewater measurement.
                // (SplashVisualNode is a plain holder; the scene-tree child is its ReanimPlayer
                // named Splash_<serial> under _entityRoot.)
                var splashNodeList = scene.FindChildren("Splash_*", "", true, false).OfType<ReanimPlayer>().ToList();
                foreach (var sv in splashNodeList) sv.Visible = false;
                var dDuck = await MeasureTrackPixels(z, "B_Z01_ducky_pixels", "Zombie_duckytube");
                Check("pool Z_01 swimming: painted pixels with ducky minus without ducky > 500 (real viewport diff)", dDuck.Count > 500,
                    $"count={dDuck.Count} bbox=({dDuck.MinX},{dDuck.MinY})-({dDuck.MaxX},{dDuck.MaxY})");
                var dWhite = await MeasureTrackPixels(z, "B_Z01_whitewater_pixels", "Zombie_whitewater", "Zombie_whitewater2");
                Check("pool Z_01 swimming: painted pixels with whitewater minus without > 50 (real viewport diff)", dWhite.Count > 50,
                    $"count={dWhite.Count} bbox=({dWhite.MinX},{dWhite.MinY})-({dWhite.MaxX},{dWhite.MaxY})");
                var zl = landActors[0].Actor;
                var dLand = await MeasureTrackPixels(zl, "B_land_Z01_ducky_should_be_zero", "Zombie_duckytube");
                Check("land Z_01: pixels with vs without ducky un-hidden = 0 (HiddenTracks still suppresses it)", dLand.Count == 0,
                    $"count={dLand.Count}");
                foreach (var p in hiddenSplashes) if (GodotObject.IsInstanceValid(p)) p.Visible = true;

            }
            // r120 clip exemption assertions on the live player already exercised above
            {
                var body = poolActors[0].Actor.Sprite!.Body!;
                Check("pool Z_01 body: IgnoreClipRectTracks holds ducky/outerarm_hand/whitewater/whitewater2 from poolWaterAppearance (ReanimIgnoreClipRect + SetupWaterTrack)",
                    body.IgnoreClipRectTracks.Contains("Zombie_duckytube") && body.IgnoreClipRectTracks.Contains("Zombie_outerarm_hand") && body.IgnoreClipRectTracks.Contains("Zombie_whitewater") && body.IgnoreClipRectTracks.Contains("Zombie_whitewater2"));
                Check("pool Z_01 with waterline clip active: clip-exempt tracks force the ordered per-track layer path (layers active, not body-wide clip material)",
                    body.ClipMaterialActive && body.InlineAdditiveLayerCount > 0 && body.HasExtraAdditivePass == false);
                var landBody = landActors[0].Actor.Sprite!.Body!;
                Check("land Z_01 body: no clip exemptions set", landBody.IgnoreClipRectTracks.Count == 0);
            }

            // ---------- C. armor stages / drops, head/arm/flag drops keep the tube
            {
                var cone = poolActors[1].Actor; var cs = cone.State;
                bridge.ApplyDamageToActor(poolActors[1].Handle, 130, DamageKind.Normal); cone.SyncVisualFrame(); await Frames(1);
                Check("Z_02 pool cone stage1: helmet 240 (<246), anim_cone -> IMAGE_REANIM_ZOMBIE_CONE2, ducky still visible",
                    cs.HelmetHealth == 240 && cone.Sprite!.Body!.TrackImageOverrides.TryGetValue("anim_cone", out var cimg1) && cimg1 == "IMAGE_REANIM_ZOMBIE_CONE2" && DuckyVisible(cone),
                    $"helmet={cs.HelmetHealth} override={(cone.Sprite!.Body!.TrackImageOverrides.TryGetValue("anim_cone", out var v1) ? v1 : "-")} ducky={DuckyVisible(cone)}");
                await Capture("C_cone_stage1");
                bridge.ApplyDamageToActor(poolActors[1].Handle, 120, DamageKind.Normal); cone.SyncVisualFrame(); await Frames(1);
                Check("Z_02 pool cone stage2: helmet 120 (<123), anim_cone -> IMAGE_REANIM_ZOMBIE_CONE3, ducky still visible",
                    cs.HelmetHealth == 120 && cone.Sprite!.Body!.TrackImageOverrides.TryGetValue("anim_cone", out var cimg2) && cimg2 == "IMAGE_REANIM_ZOMBIE_CONE3" && DuckyVisible(cone),
                    $"helmet={cs.HelmetHealth} override={(cone.Sprite!.Body!.TrackImageOverrides.TryGetValue("anim_cone", out var v2) ? v2 : "-")} ducky={DuckyVisible(cone)}");
                bridge.ApplyDamageToActor(poolActors[1].Handle, 130, DamageKind.Normal); cone.SyncVisualFrame(); await Frames(1);
                Check("Z_02 pool cone depleted: helmet 0/type 0, anim_cone hidden, anim_hair shown, ducky still visible",
                    cs.HelmetHealth == 0 && cs.HelmetType == 0 && HasHidden(cone, "anim_cone") && !HasHidden(cone, "anim_hair") && DuckyVisible(cone),
                    $"helmet={cs.HelmetHealth} type={cs.HelmetType} hidden=[{string.Join(",", cone.Sprite!.Body!.HiddenTracks)}] ducky={DuckyVisible(cone)}");
                await Capture("C_cone_depleted");

                var pail = poolActors[2].Actor; var ps = pail.State;
                bridge.ApplyDamageToActor(poolActors[2].Handle, 400, DamageKind.Normal); pail.SyncVisualFrame(); await Frames(1);
                Check("Z_03 pool pail stage1: helmet 700 (<733), anim_bucket -> IMAGE_REANIM_ZOMBIE_BUCKET2, ducky still visible",
                    ps.HelmetHealth == 700 && pail.Sprite!.Body!.TrackImageOverrides.TryGetValue("anim_bucket", out var bimg1) && bimg1 == "IMAGE_REANIM_ZOMBIE_BUCKET2" && DuckyVisible(pail),
                    $"helmet={ps.HelmetHealth} ducky={DuckyVisible(pail)}");
                bridge.ApplyDamageToActor(poolActors[2].Handle, 400, DamageKind.Normal); pail.SyncVisualFrame(); await Frames(1);
                Check("Z_03 pool pail stage2: helmet 300 (<366), anim_bucket -> IMAGE_REANIM_ZOMBIE_BUCKET3, ducky still visible",
                    ps.HelmetHealth == 300 && pail.Sprite!.Body!.TrackImageOverrides.TryGetValue("anim_bucket", out var bimg2) && bimg2 == "IMAGE_REANIM_ZOMBIE_BUCKET3" && DuckyVisible(pail),
                    $"helmet={ps.HelmetHealth} ducky={DuckyVisible(pail)}");
                bridge.ApplyDamageToActor(poolActors[2].Handle, 310, DamageKind.Normal); pail.SyncVisualFrame(); await Frames(1);
                Check("Z_03 pool pail depleted: helmet 0/type 0, anim_bucket hidden, anim_hair shown, ducky still visible",
                    ps.HelmetHealth == 0 && ps.HelmetType == 0 && HasHidden(pail, "anim_bucket") && !HasHidden(pail, "anim_hair") && DuckyVisible(pail),
                    $"helmet={ps.HelmetHealth} type={ps.HelmetType} ducky={DuckyVisible(pail)}");
                await Capture("C_pail_depleted_cone");

                var flag = poolActors[3].Actor; var fs = flag.State;
                bridge.ApplyDamageToActor(poolActors[3].Handle, 100, DamageKind.Normal); flag.SyncVisualFrame(); await Frames(1);
                Check("Z_04 pool flag arm drop (hp 170): ArmDropped, outerarm_lower/hand hidden, ducky + flag companion intact",
                    fs.ArmDropped && HasHidden(flag, "Zombie_outerarm_lower") && HasHidden(flag, "Zombie_outerarm_hand") && DuckyVisible(flag) && flag.Sprite!.Companion is { Visible: true },
                    $"hp={fs.Health} arm={fs.ArmDropped} head={fs.HeadDropped} flagDrop={fs.FlagDropped} ducky={DuckyVisible(flag)}");
                await Capture("C_flag_armdrop");
                bridge.ApplyDamageToActor(poolActors[3].Handle, 85, DamageKind.Normal); flag.SyncVisualFrame(); await Frames(1);
                Check("Z_04 pool flag head drop (hp 85): HeadDropped+FlagDropped, head prefixes locked, ducky STILL visible",
                    fs.HeadDropped && fs.FlagDropped && HasHidden(flag, "anim_head1") && HasHidden(flag, "anim_hair") && HasHidden(flag, "anim_tongue") && DuckyVisible(flag) && !White2Visible(flag),
                    $"hp={fs.Health} head={fs.HeadDropped} flagDrop={fs.FlagDropped} ducky={DuckyVisible(flag)} vis=[{string.Join(",", flag.Sprite!.Body!.GetVisibleTrackNames())}]");
                Check("Z_04 flag drop hides companion and flaghand; flag body ducky remains", !flag.Sprite!.Companion!.Visible && HasHidden(flag, "Zombie_flaghand"));
                await Capture("C_flag_headflagdrop");

                var normal = poolActors[0].Actor; var ns = normal.State;
                bridge.ApplyDamageToActor(poolActors[0].Handle, 100, DamageKind.Normal); normal.SyncVisualFrame(); await Frames(1);
                Check("Z_01 pool normal arm drop: ducky visible", ns.ArmDropped && DuckyVisible(normal), $"hp={ns.Health} arm={ns.ArmDropped}");
                bridge.ApplyDamageToActor(poolActors[0].Handle, 85, DamageKind.Normal); normal.SyncVisualFrame(); await Frames(1);
                Check("Z_01 pool normal head drop: head hidden, ducky visible", ns.HeadDropped && DuckyVisible(normal) && !White2Visible(normal), $"hp={ns.Health} head={ns.HeadDropped} ducky={DuckyVisible(normal)}");
                await Capture("C_normal_headless");
            }

            // ---------- D. chilled / mind controlled: whitewater ignores tint+additive; ducky follows the body tint
            {
                var a = poolActors[1].Actor; var st = a.State; var b = a.Sprite!.Body!;
                st.ChilledTicks = 2000; a.SyncVisualFrame(); await Frames(1);
                var chilled = b.Tint;
                Check("chilled pool Z_02: ducky tint = body chill tint (75,75,255)/255, additive = same; whitewater tint WHITE and additive BLACK (SetupWaterTrack)",
                    MathF.Abs(chilled.R - 75f / 255f) < 0.002f && b.EffectiveTintForTrack("Zombie_duckytube") == chilled &&
                    b.EffectiveAdditiveForTrack("Zombie_duckytube") == b.ExtraAdditiveColor &&
                    b.EffectiveTintForTrack("Zombie_whitewater") == Colors.White && b.EffectiveTintForTrack("Zombie_whitewater2") == Colors.White &&
                    b.EffectiveAdditiveForTrack("Zombie_whitewater") == Colors.Black && b.EffectiveAdditiveForTrack("Zombie_whitewater2") == Colors.Black &&
                    b.InlineAdditiveLayerCount > 0 && DuckyVisible(a) && WhiteVisible(a),
                    $"bodyTint={chilled} duckyTint={b.EffectiveTintForTrack("Zombie_duckytube")} wwTint={b.EffectiveTintForTrack("Zombie_whitewater")} wwAdd={b.EffectiveAdditiveForTrack("Zombie_whitewater")} layers={b.InlineAdditiveLayerCount}");
                await Capture("D_chilled_pool02");
                st.ChilledTicks = 0; SetMind(st, true); a.SyncVisualFrame(); await Frames(1);
                Check("mind-controlled pool Z_02: ducky tint = purple (128,64,192), whitewater still WHITE/Black additive, ducky+whitewater visible",
                    MathF.Abs(b.Tint.R - 128f / 255f) < 0.002f && b.EffectiveTintForTrack("Zombie_duckytube") == b.Tint &&
                    b.EffectiveTintForTrack("Zombie_whitewater") == Colors.White && b.EffectiveTintForTrack("Zombie_whitewater2") == Colors.White &&
                    b.EffectiveAdditiveForTrack("Zombie_whitewater") == Colors.Black && DuckyVisible(a) && WhiteVisible(a),
                    $"bodyTint={b.Tint} duckyTint={b.EffectiveTintForTrack("Zombie_duckytube")} wwTint={b.EffectiveTintForTrack("Zombie_whitewater")}");
                await Capture("D_mindcontrolled_pool02");
                SetMind(st, false); a.SyncVisualFrame(); await Frames(1);
                Check("restored pool Z_02: body tint white, ducky+whitewater still visible", b.Tint == Colors.White && DuckyVisible(a) && WhiteVisible(a) && !HasHidden(a, "Zombie_whitewater"));
            }

            // ---------- E. ice trap in pool: chilled only, no ice block (GetDrawPos/DrawIceTrap mInPool), tracks stay
            {
                var a = poolActors[2].Actor; var st = a.State;
                st.IceTrapTicks = 300; a.SyncVisualFrame(); await Frames(1);
                Check("frozen in pool Z_03: ice block overlay hidden (DrawIceTrap early return for mInPool), ducky+whitewater still drawn, body cursor frozen",
                    !a.IceOverlayVisible && DuckyVisible(a) && WhiteVisible(a) && a.Sprite!.Body!.AutoAdvance == false && st.IceTrapTicks == 300,
                    $"iceOverlay={a.IceOverlayVisible} ducky={DuckyVisible(a)} ww={WhiteVisible(a)} auto={a.Sprite!.Body!.AutoAdvance}");
                await Capture("E_frozen_inpool");
                st.IceTrapTicks = 0; a.SyncVisualFrame(); await Frames(1);
            }

            // ---------- F. preview on a pool row must NOT get the tube (mFromWave == CUTSCENE guard, PR #19)
            {
                var s = SpawnZ(rt, "Z_01", 620f, 2, preview: true); var a = s.Actor;
                if (a is null) Check("preview spawn", false);
                else
                {
                    a.SyncVisualFrame();
                    Check("pool-row preview Z_01: PoolWaterAppearanceActive=false, ducky hidden and not drawn (CUTSCENE guard)",
                        !a.PoolWaterAppearanceActive && HasHidden(a, "Zombie_duckytube") && !DuckyVisible(a) && !WhiteVisible(a));
                    SweepFrames(a, false, "pool preview Z_01");
                }
                await ClearZombies(rt);
            }
            // non-preview AiEnabled=false on a pool row still gets the tube (source only checks row + wave)
            {
                var s = SpawnZ(rt, "Z_01", 620f, 2, preview: false, ai: false); var a = s.Actor;
                if (a is null) Check("ai-disabled spawn", false);
                else { a.SyncVisualFrame(); Check("pool-row non-preview AiEnabled=false Z_01: ducky visible at bind", a.PoolWaterAppearanceActive && DuckyVisible(a)); }
                await ClearZombies(rt);
            }

            // ---------- G. in-pool death: anim_waterdeath (source PlayDeathAnim mInPool branch), pool fade hold 10, no falling cue
            {
                await ClearZombies(rt);
                var actors1 = new List<(string Id, int Handle, ZombieActor Actor)>();
                foreach (var (id, i) in PoolIds.Select((v, i) => (v, i)))
                {
                    var s = SpawnZ(rt, id, 470f + i * 68f, i % 2 == 0 ? 2 : 3);
                    if (s.Actor is not null) actors1.Add((id, s.Handle, s.Actor));
                }
                for (var i = 0; i < 46; i++) rt.Step();
                await Frames(1);
                Check("pool death lineup (all four ids) is swimming with ducky+whitewater before the kill",
                    actors1.Count == 4 && actors1.All(x => x.Actor.State.InPool && x.Actor.State.PoolHeight == PoolHeight.Normal && DuckyVisible(x.Actor) && WhiteVisible(x.Actor)),
                    string.Join(";", actors1.Select(x => $"{x.Id}:inPool={x.Actor.State.InPool},alt={F(x.Actor.State.Altitude)},ducky={DuckyVisible(x.Actor)},anim={x.Actor.Sprite?.Body?.CurrentAnimation?.Name}")));
                var cuesBefore = rt.Audio.CueLog.Count;
                foreach (var x in actors1) bridge.ApplyDamageToActor(x.Handle, 5000, DamageKind.Normal);
                await Frames(1);
                foreach (var x in actors1)
                {
                    var st = x.Actor.State; x.Actor.SyncVisualFrame();
                    Check($"{x.Id} killed in pool: anim_waterdeath selected (not anim_death/death2), rate 24..30 kept",
                        st.DeathStarted && st.DeathAnimation == "anim_waterdeath" && st.DeathRateFps >= 24f && st.DeathRateFps <= 30f &&
                        st.DeathAnimationTicks == (int)MathF.Ceiling(25f / st.DeathRateFps * 100f),
                        $"anim={st.DeathAnimation} rate={F(st.DeathRateFps)} ticks={st.DeathAnimationTicks} expected={Math.Ceiling(25f / st.DeathRateFps * 100f)}");
                    Check($"{x.Id} pool death frame0: body clip anim_waterdeath, ducky AND whitewater2 drawn",
                        (x.Actor.Sprite!.Body!.CurrentAnimation?.Name ?? "") == "anim_waterdeath" && DuckyVisible(x.Actor) && White2Visible(x.Actor),
                        "visible=[" + string.Join(",", x.Actor.Sprite!.Body!.GetVisibleTrackNames()) + "]");
                    var dbody = x.Actor.Sprite!.Body!;
                    Check($"{x.Id} waterdeath: in-pool waterline clip stays active (local=121-(-alt-7)) and ducky loses clip exemption (ReanimIgnoreClipRect false) while whitewater2 keeps it",
                        dbody.ClipMaterialActive && MathF.Abs((dbody.ClipBottomLocal ?? -999f) - (121f - (-x.Actor.State.Altitude - 7f))) < 0.05f && !dbody.IgnoreClipRectTracks.Contains("Zombie_duckytube") && dbody.IgnoreClipRectTracks.Contains("Zombie_whitewater2"),
                        $"clip={dbody.ClipBottomLocal} active={dbody.ClipMaterialActive} exempt=[{string.Join(",", dbody.IgnoreClipRectTracks)}] alt={F(x.Actor.State.Altitude)}");
                }
                await Capture("G_pool_death_frame0");
                var maxTicks = actors1.Max(x => x.Actor.State.DeathAnimationTicks);
                for (var i = 0; i < 11; i++) rt.Step();
                await Frames(1);
                Check("pool death mid-anim (11 ticks): all four still anim_waterdeath, ducky+whitewater2 drawn",
                    actors1.All(x => x.Actor.State.DeathAnimation == "anim_waterdeath" && DuckyVisible(x.Actor) && White2Visible(x.Actor)),
                    string.Join(";", actors1.Select(x => $"{x.Id}:tick={x.Actor.State.DeathTicks},frame={F(x.Actor.State.DeathAnimationFrame)},ducky={DuckyVisible(x.Actor)},ww2={White2Visible(x.Actor)}")));
                await Capture("G_pool_death_mid");
                // Advance one tick at a time and record each actor's first hold tick and removal tick
                // (actors die at different rates so their hold ticks differ by up to ~15 ticks).
                var holdFade = new Dictionary<string, int>(); var holdTick = new Dictionary<string, int>();
                var removeTick = new Dictionary<string, int>(); var shotHoldTaken = false;
                for (var i = 0; i < 300 && removeTick.Count < actors1.Count; i++)
                {
                    rt.Step();
                    foreach (var x in actors1)
                    {
                        var st = x.Actor.State;
                        if (st.CorpseFade >= 0 && !holdFade.ContainsKey(x.Id)) { holdFade[x.Id] = st.CorpseFade; holdTick[x.Id] = rt.Tick; }
                        if (st.RemoveRequested && !removeTick.ContainsKey(x.Id)) removeTick[x.Id] = rt.Tick;
                    }
                    if (!shotHoldTaken && holdFade.Count > 0) { shotHoldTaken = true; await Capture("G_pool_death_hold_fade"); }
                }
                Check("pool death hold tick: all four first observe CorpseFade=9 (PoolHoldTicks 10 minus the same-tick decrement)", actors1.All(x => holdFade.TryGetValue(x.Id, out var fv) && fv == 9),
                    string.Join(";", actors1.Select(x => $"{x.Id}:holdFade={(holdFade.TryGetValue(x.Id, out var fv0) ? fv0 : -99)},holdTick={(holdTick.TryGetValue(x.Id, out var ht0) ? ht0 : -1)},animTicks={x.Actor.State.DeathAnimationTicks}")));
                Check("pool corpse removed exactly 9 ticks after first observing hold (PoolHoldTicks=10 total, not 100)", actors1.All(x => removeTick.TryGetValue(x.Id, out var rtk) && holdTick.TryGetValue(x.Id, out var htk) && rtk - htk == 9 && x.Actor.State.CorpseFade == 0),
                    string.Join(";", actors1.Select(x => $"{x.Id}:removeTick={(removeTick.TryGetValue(x.Id, out var r0) ? r0 : -1)},holdTick={(holdTick.TryGetValue(x.Id, out var h0) ? h0 : -1)},fade={x.Actor.State.CorpseFade},remove={x.Actor.State.RemoveRequested}")));
                await Frames(1);
                var poolFalling = rt.Audio.CueLog.Skip(cuesBefore).Count(c => c == "zombie_falling");
                Check("in-pool death never plays the land zombie_falling cue (UpdateDeath if (!mInPool) gate)", poolFalling == 0, $"zombie_falling={poolFalling}");
                await ClearZombies(rt);
            }

            // ---------- H. land death stays anim_death/anim_death2 with no ducky, hold 100
            {
                var s = SpawnZ(rt, "Z_01", 600f, 1); var a = s.Actor!;
                a.SyncVisualFrame();
                bridge.ApplyDamageToActor(s.Handle, 900, DamageKind.Normal); a.SyncVisualFrame(); await Frames(1);
                var st = a.State;
                Check("land Z_01 killed: anim_death or anim_death2 (never anim_waterdeath), ducky not drawn",
                    st.DeathStarted && st.DeathAnimation is "anim_death" or "anim_death2" && !DuckyVisible(a) && !White2Visible(a),
                    $"anim={st.DeathAnimation} ducky={DuckyVisible(a)}");
                var g = 0; while (st.CorpseFade < 0 && g++ < 500) rt.Step();
                Check("land death holds 100 ticks (CorpseFade 99 at hold start), unchanged", st.CorpseFade == 99 && st.DeathAnimation is "anim_death" or "anim_death2",
                    $"fade={st.CorpseFade} anim={st.DeathAnimation}");
                await ClearZombies(rt);
            }

            // ---------- I. leaving water: source never hides the ducky tube; land death afterwards has none
            {
                FinishMower(rt, 2); FinishMower(rt, 3);
                var s = SpawnZ(rt, "Z_01", 40f, 2); var a = s.Actor!; var st = a.State;
                rt.Step(); await Frames(1);
                var entered = st.InPool;
                for (var i = 0; i < 45; i++) rt.Step();
                await Frames(1);
                Check("pool exit setup: Z_01 walking in pool anim_swim ducky visible before exit", entered && st.InPool && st.PoolHeight == PoolHeight.Normal && DuckyVisible(a) && (a.Sprite!.Body!.CurrentAnimation?.Name ?? "") == "anim_swim",
                    $"inPool={st.InPool} height={st.PoolHeight} alt={F(st.Altitude)} x={F(st.X)} anim={a.Sprite!.Body!.CurrentAnimation?.Name}");
                a.WorldX = -20f;
                rt.Step(); await Frames(1);
                Check("pool exit: CheckForPool sets HEIGHT_OUT_OF_POOL, StartWalkAnim picks anim_walk (mInPool still true), ducky stays",
                    st.PoolHeight == PoolHeight.OutOfPool && st.InPool && (a.Sprite!.Body!.CurrentAnimation?.Name is "anim_walk" or "anim_walk2") && DuckyVisible(a),
                    $"height={st.PoolHeight} inPool={st.InPool} alt={F(st.Altitude)} anim={a.Sprite!.Body!.CurrentAnimation?.Name} ducky={DuckyVisible(a)}");
                var g = 0; while (st.InPool && g++ < 100) rt.Step();
                await Frames(1); a.SyncVisualFrame();
                Check("pool exit done: InPool false, altitude 0, row still water row; source never hides ducky => still visible in anim_walk",
                    !st.InPool && st.PoolHeight == PoolHeight.Normal && MathF.Abs(st.Altitude) < 0.01f && a.PoolWaterAppearanceActive &&
                    (a.Sprite!.Body!.CurrentAnimation?.Name is "anim_walk" or "anim_walk2") && DuckyVisible(a) && !WhiteVisible(a) && !White2Visible(a),
                    $"inPool={st.InPool} alt={F(st.Altitude)} active={a.PoolWaterAppearanceActive} anim={a.Sprite!.Body!.CurrentAnimation?.Name} ducky={DuckyVisible(a)}");
                await Capture("I_after_pool_exit_walk_ducky_kept");
                bridge.ApplyDamageToActor(s.Handle, 900, DamageKind.Normal); a.SyncVisualFrame(); await Frames(1);
                Check("r128 ex-pool activated zombie dying on land: anim_death/anim_death2 + ducky ring kept (activation-based land-death deviation)",
                    st.DeathStarted && st.DeathAnimation is "anim_death" or "anim_death2" && DuckyVisible(a), $"anim={st.DeathAnimation} ducky={DuckyVisible(a)}");
                await ClearZombies(rt);
            }

            // ---------- J. real wave spawn + 3-10 final-wave pool rise (RiseFromGrave sets mInPool, row 2/3)
            {
                await ClearZombies(rt);
                // real SpawnWave(waveIndex) path: 3-1 wave indices 5..9 can contain pool-row ordinary zombies (r118 row rules)
                var waterSeen = 0; var landSeen = 0; var waterBad = 0; var landBad = 0;
                for (var wave = 5; wave <= 9; wave++)
                {
                    var beforeHandles = new HashSet<int>(bridge.SnapshotActors().Where(s => s.IsZombie).Select(s => s.Handle));
                    typeof(LevelRuntime).GetMethod("SpawnWave", Flags, null, new[] { typeof(int) }, null)!.Invoke(rt, new object[] { wave });
                    for (var i = 0; i < 25; i++) { rt.Step(); }
                    await Frames(1);
                    foreach (var snap in bridge.SnapshotActors().Where(s => s.IsZombie && !beforeHandles.Contains(s.Handle)))
                    {
                        var actor = NodeFor(rt, snap.Handle) as ZombieActor; if (actor is null) continue;
                        var waterRow = rt.Layout.IsWaterRow(actor.State.Row);
                        if (waterRow) { waterSeen++; if (!(actor.PoolWaterAppearanceActive && !HasHidden(actor, "Zombie_duckytube"))) waterBad++; }
                        else { landSeen++; if (actor.PoolWaterAppearanceActive || !HasHidden(actor, "Zombie_duckytube")) landBad++; }
                    }
                    if (wave == 5) await Capture("J_real_wave_spawn_sample");
                }
                Check("real SpawnWave(5..9) spawned zombies: every water-row ordinary zombie has pool appearance, every land-row one has none",
                    waterSeen > 0 && landSeen > 0 && waterBad == 0 && landBad == 0, $"waterSeen={waterSeen} waterBad={waterBad} landSeen={landSeen} landBad={landBad}");
                if (waterSeen == 0) Log("NOTE: this seed/wave run saw no water-row spawns; generic bridge.Spawn pool-row checks above still cover the appearance");
                await ClearZombies(rt);

                if (_level == "3-10")
                {
                    for (var i = 0; i < 1200 && rt.IceTrapCounter > 0; i++) rt.Step();
                    var baseTotal = rt.PoolRiseSpawnedTotal;
                    SetFld(rt, "_riseFromGraveCounter", 6);
                    var g = 0; while (rt.PoolRiseSpawnedTotal <= baseTotal && g++ < 80) rt.Step();
                    await Frames(2);
                    var handles = rt.PoolRiseSpawnedHandles.Skip(baseTotal).ToList();
                    Check("3-10 final-wave pool rise: risers spawned (count>0) on rows 2/3, InPool + GraveRising + waterline clip, ducky visible",
                        handles.Count > 0 && handles.All(hh => { var a = NodeFor(rt, hh) as ZombieActor; var st = a?.State; return a is not null && st is not null && (st.Row == 2 || st.Row == 3) && st.InPool && st.GraveRising && a.PoolWaterAppearanceActive && DuckyVisible(a); }),
                        "count=" + handles.Count + " " + string.Join(";", handles.Select(hh => { var a = NodeFor(rt, hh) as ZombieActor; var st = a?.State; return $"{a?.State.ActorId}:row={st?.Row},inPool={st?.InPool},rising={st?.GraveRising},alt={F(st?.Altitude ?? 0)},active={a?.PoolWaterAppearanceActive},ducky={DuckyVisible(a)}"; })));
                    Check("3-10 rising risers: GraveRising clears clip exemption on ducky/whitewater (ReanimIgnoreClipRect false) and waterline clip is active", handles.All(hh => { var a = NodeFor(rt, hh) as ZombieActor; var bd = a?.Sprite?.Body; return bd is not null && bd.ClipMaterialActive && !bd.IgnoreClipRectTracks.Contains("Zombie_duckytube") && !bd.IgnoreClipRectTracks.Contains("Zombie_whitewater"); }));
                    await Capture("J_310_pool_rise_rising");
                    for (var i = 0; i < 50; i++) rt.Step();
                    await Frames(2);
                    Check("3-10 pool risers after 50 ticks: risen, InPool normal alt -40, anim_swim, ducky+whitewater visible",
                        handles.All(hh => { var a = NodeFor(rt, hh) as ZombieActor; var st = a?.State; return a is not null && st is not null && st.InPool && !st.GraveRising && MathF.Abs(st.Altitude + 40f) < 0.01f && DuckyVisible(a) && WhiteVisible(a); }),
                        string.Join(";", handles.Select(hh => { var a = NodeFor(rt, hh) as ZombieActor; var st = a?.State; return $"{st?.ActorId}:row={st?.Row},alt={F(st?.Altitude ?? 0)},anim={a?.Sprite?.Body?.CurrentAnimation?.Name},ducky={DuckyVisible(a)},ww={WhiteVisible(a)}"; })));
                    Check("3-10 risen risers: clip exemptions restored (ducky/whitewater) and current clip is anim_swim with Whitewater", handles.All(hh => { var a = NodeFor(rt, hh) as ZombieActor; var bd = a?.Sprite?.Body; return bd is not null && bd.IgnoreClipRectTracks.Contains("Zombie_duckytube") && bd.IgnoreClipRectTracks.Contains("Zombie_whitewater") && a!.Sprite!.Body!.CurrentAnimation?.Name == "anim_swim"; }));
                    await Capture("J_310_pool_risers_swim");
                    await ClearZombies(rt);
                }
            }

            // ---------- K. charred (land) unchanged by this patch: visible body -> ash corpse, no tube involved
            {
                await ClearZombies(rt);
                var s = SpawnZ(rt, "Z_01", 600f, 1); var a = s.Actor!; a.SyncVisualFrame();
                var burned = ActorSimulation.ApplyDamage(a.State, 1800, DamageKind.Explosion, bridge, DamageFlags.Burn);
                a.SyncVisualFrame(); await Frames(1);
                Check("land Z_01 charred branch still works (AshDeathStarted, corpse spawned, body hidden, no ducky)",
                    burned && a.State.AshDeathStarted && a.AshCorpse is not null && a.Sprite?.Visible == false && !DuckyVisible(a),
                    $"burned={burned} ash={a.State.AshDeathStarted} corpse={a.AshCorpse is not null} spriteVisible={a.Sprite?.Visible}");
                await Capture("K_land_charred");
                await ClearZombies(rt);
            }

            Log($"END level={_level} tag={_tag} phase={rt.Phase} tick={rt.Tick}");
        }
        catch (Exception ex)
        {
            Check("probe exception", false, ex.ToString().Replace("\n", " | "));
        }
        finally
        {
            GD.Print($"R120 DUCK SUMMARY level={_level} tag={_tag} pass={_passed} fail={_failed}");
            await Frames(2);
            GetTree().Quit(_failed == 0 ? 0 : 2);
        }
    }
}
