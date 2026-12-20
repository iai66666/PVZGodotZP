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
/// r128 real-window probe: USER-REQUESTED DEVIATION — a pool-activated ducky-tube zombie keeps
/// its ring through the land death clips (anim_death / anim_death2), where the original
/// Zombie.json ducky track is f=-1 / has no cel. The ring is the same Sprite body player, kept
/// visible by a rigid Zombie_body anchor overlay, so death start-blend, chill tint/additive,
/// whole-sprite corpse fade and removal all match the body. Original data stays f=-1 (asserted).
/// </summary>
public partial class R128DuckyLandDeathProbe : Node2D
{
    private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;
    private string _outDir = "work/r128-probe";
    private string _tag = "run";
    private string _level = "3-1";
    private int _passed, _failed;
    private static string F(float v) => v.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);
    private void Check(string name, bool ok, string detail = "")
    {
        if (ok) _passed++; else _failed++;
        GD.Print((ok ? "R128 DEATH PASS " : "R128 DEATH FAIL ") + name + (detail.Length > 0 ? " detail=" + detail : ""));
    }
    private static void Log(string text) => GD.Print("R128 DEATH META " + text);
    private async Task Frames(int n) { for (var i = 0; i < n; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); }
    private static T Fld<T>(object o, string name) => (T)o.GetType().GetField(name, Flags)!.GetValue(o)!;
    private static Actor? NodeFor(LevelRuntime rt, int handle)
    {
        var dict = (System.Collections.IDictionary)typeof(ActorSceneBridge).GetField("_actors", Flags)!.GetValue(rt.Bridge)!;
        foreach (var value in dict.Values) if (value is Actor a && a.State.Handle == handle) return a;
        return null;
    }
    private static ActorSceneBridge Bridge(LevelRuntime rt) => (ActorSceneBridge)rt.Bridge;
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
    private static void FinishMower(LevelRuntime rt, int row)
    {
        var mowers = Fld<Dictionary<int, MowerRuntime>>(rt, "_mowers");
        if (mowers.TryGetValue(row, out var m)) m.Phase = MowerPhase.Finished;
    }
    private static (int Handle, ZombieActor? Actor) SpawnZ(LevelRuntime rt, string id, float x, int row, bool preview = false)
    {
        var y = BoardGeometry.GetZombiePosYBasedOnRow(x, row, rt.Plan.Terrain);
        var h = Bridge(rt).Spawn(new ActorSpawnRequest(id, x, y, row, !preview, preview, string.Empty, Array.Empty<string>()));
        return (h.Id, NodeFor(rt, h.Id) as ZombieActor);
    }
    private static bool DuckyVisible(ZombieActor? a) => a?.Sprite?.Body?.IsTrackVisibleNow("Zombie_duckytube") ?? false;
    private static bool WhiteVisible(ZombieActor? a) => a?.Sprite?.Body?.IsTrackVisibleNow("Zombie_whitewater") ?? false;
    private static bool White2Visible(ZombieActor? a) => a?.Sprite?.Body?.IsTrackVisibleNow("Zombie_whitewater2") ?? false;
    private static bool IsLandDeathClip(string clip) => clip is "anim_death" or "anim_death2";

    private static (int Before, int After, float Fraction) PairOf(ReanimPlayer p)
    {
        var a = p.CurrentAnimation!;
        var count = a.FrameCount;
        var local = Mathf.Clamp(p.Cursor, 0f, count - 0.0001f);
        var offset = Math.Min((int)MathF.Floor(local), count - 1);
        var fraction = Mathf.Clamp(local - offset, 0f, 1f);
        var last = Math.Min(a.StartFrame + count - 1, p.Definition!.TimelineFrames - 1);
        var before = Math.Min(a.StartFrame + offset, last);
        var after = Math.Min(before + 1, last);
        return (before, after, fraction);
    }

    /// <summary>Independent oracle for the rigid anchor overlay: B(cur) * inv(B(177)) * D(177).</summary>
    private static Transform2D ExpectedKeepQuad(ReanimPlayer body, out bool valid)
    {
        valid = false;
        var def = body.Definition!;
        var anchor = def.FindTrack("Zombie_body");
        var duck = def.FindTrack("Zombie_duckytube");
        if (anchor is null || duck is null) return default;
        const int rf = 177;
        var (before, after, frac) = PairOf(body);
        var ab = anchor.Frames[before]; var aa = anchor.Frames[after];
        var q = ReanimPlayer.BuildMatrix(Mathf.Lerp(ab.X, aa.X, frac), Mathf.Lerp(ab.Y, aa.Y, frac),
            Mathf.Lerp(ab.Kx, aa.Kx, frac), Mathf.Lerp(ab.Ky, aa.Ky, frac), Mathf.Lerp(ab.Sx, aa.Sx, frac), Mathf.Lerp(ab.Sy, aa.Sy, frac));
        var ar = anchor.Frames[rf]; var dr = duck.Frames[rf];
        q = q * ReanimPlayer.BuildMatrix(ar.X, ar.Y, ar.Kx, ar.Ky, ar.Sx, ar.Sy).AffineInverse() *
            ReanimPlayer.BuildMatrix(dr.X, dr.Y, dr.Kx, dr.Ky, dr.Sx, dr.Sy);
        valid = true;
        return q;
    }

    private static float MatrixDiff(Transform2D a, Transform2D b)
    {
        return MathF.Max(MathF.Max(MathF.Abs(a.X.X - b.X.X), MathF.Abs(a.X.Y - b.X.Y)),
            MathF.Max(MathF.Max(MathF.Abs(a.Y.X - b.Y.X), MathF.Abs(a.Y.Y - b.Y.Y)),
                MathF.Max(MathF.Abs(a.Origin.X - b.Origin.X), MathF.Abs(a.Origin.Y - b.Origin.Y))));
    }
    private static float QuadAngle(Transform2D q) => MathF.Atan2(q.X.Y, q.X.X) * 180f / MathF.PI;

    private static (float MinX, float MinY, float MaxX, float MaxY) QuadScreenBBox(ReanimPlayer body, Transform2D quad, Vector2 celSize)
    {
        var gt = body.GlobalTransform;
        float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
        foreach (var p in new[] { new Vector2(0, 0), new Vector2(celSize.X, 0), new Vector2(0, celSize.Y), new Vector2(celSize.X, celSize.Y) })
        {
            var w = gt * (quad * p);
            if (w.X < minX) minX = w.X; if (w.Y < minY) minY = w.Y; if (w.X > maxX) maxX = w.X; if (w.Y > maxY) maxY = w.Y;
        }
        return (minX, minY, maxX, maxY);
    }

    private async Task<Image?> Capture(string name)
    {
        await Frames(2);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        var image = GetViewport().GetTexture()?.GetImage();
        if (image == null) { Check("capture " + name, false, "no viewport image"); return null; }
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

    /// <summary>Same-frame viewport difference for the ducky ring on a dying zombie (no other
    /// actor visible so a lower-row zombie cannot hide the ring), plus bbox-vs-matrix proof.</summary>
    private async Task<(int Count, int MinX, int MinY, int MaxX, int MaxY)> MeasureDeathRing(ZombieActor actor, string label, bool expectPixels, bool checkQuadBBox)
    {
        var body = actor.Sprite!.Body!;
        actor.SyncVisualFrame(); await Frames(1);
        var with = await Capture(label + "_with");
        body.HiddenTracks.Add("Zombie_duckytube"); body.QueueRedraw();
        var without = await Capture(label + "_without");
        body.HiddenTracks.Remove("Zombie_duckytube"); body.QueueRedraw();
        await Frames(1);
        if (with is null || without is null) return (0, 0, 0, 0, 0);
        var d = PixelDiff(with, without);
        Check(label + ": viewport pixels with ducky minus without (real render)", expectPixels ? d.Count > 200 : d.Count == 0,
            $"count={d.Count} bbox=({d.MinX},{d.MinY})-({d.MaxX},{d.MaxY})");
        if (checkQuadBBox && d.Count > 0)
        {
            var info = body.Definition!.GetTexture("IMAGE_REANIM_ZOMBIE_DUCKYTUBE");
            var valid = body.TryGetLandDeathKeepMatrix("Zombie_duckytube", out var quad);
            if (info is not null && valid)
            {
                var eb = QuadScreenBBox(body, quad, new Vector2(info.CelWidth, info.CelHeight));
                // Wide mode: canvas logical space is 1066.67x600 while the viewport PNG is 1280x720
                // physical pixels (4:3: 800x600 PNG == 800x600 logical). Map with the uniform scale.
                var pxScale = with.GetWidth() / GetViewport().GetVisibleRect().Size.X;
                var ex0 = eb.MinX * pxScale; var ey0 = eb.MinY * pxScale; var ex1 = eb.MaxX * pxScale; var ey1 = eb.MaxY * pxScale;
                Check(label + ": ring pixel bbox lies inside the body-anchored quad screen bbox (+/-4px, bilinear; physical-scale mapped)",
                    d.MinX >= ex0 - 4 && d.MinY >= ey0 - 4 && d.MaxX <= ex1 + 4 && d.MaxY <= ey1 + 4,
                    $"pixels=({d.MinX},{d.MinY})-({d.MaxX},{d.MaxY}) quadBBoxPx=({F(ex0)},{F(ey0)})-({F(ex1)},{F(ey1)}) pxScale={F(pxScale)}");
            }
            else Check(label + ": TryGetLandDeathKeepMatrix/is texture valid for bbox proof", false);
        }
        return d;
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
        var dir = Path.Combine(_outDir, "profiles"); Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, name + ".json");
        File.WriteAllText(path, JsonSerializer.Serialize(payload));
        return path;
    }
    private static void ConfirmThroughScene(LevelScene scene, IReadOnlyList<string> picks)
    {
        var confirm = typeof(LevelScene).GetMethod("ConfirmChooser", Flags, null, new[] { typeof(IReadOnlyList<string>) }, null)!;
        confirm.Invoke(scene, new object[] { picks });
        typeof(LevelScene).GetMethod("AdvanceChooserForTest", Flags)!.Invoke(scene, new object[] { 200 });
    }
    private async Task<(LevelScene? Scene, LevelRuntime? Runtime)> OpenBattle(LevelDef level)
    {
        OS.SetEnvironment("PVZ_PROFILE_PATH", WriteProfile("r128_" + _tag, level));
        var packed = GD.Load<PackedScene>("res://src/Scenes/LevelScene.tscn") ?? throw new Exception("LevelScene missing");
        var scene = packed.Instantiate<LevelScene>();
        typeof(LevelScene).GetField("_levelId", Flags)!.SetValue(scene, _level);
        AddChild(scene); await Frames(3);
        var runtimeField = typeof(LevelScene).GetField("_runtime", Flags)!.GetValue(scene);
        if (runtimeField is not LevelRuntime rt) return (scene, null);
        var guard = 0;
        while (rt.Phase != LevelPhase.Chooser && rt.Phase != LevelPhase.Battle && guard++ < 100000)
        { if (rt.DaveTimelineFrozen) rt.DevSkipDaveToIdle(); rt.Step(); }
        if (rt.Phase == LevelPhase.Chooser)
        {
            IReadOnlyList<string> pool = level.Definition.SeedBank?.Chooser?.Pool ?? new List<string>();
            var required = Math.Max(1, Math.Min(pool.Count, level.Definition.SeedBank?.Chooser?.Required ?? 6));
            ConfirmThroughScene(scene, pool.Take(required).ToArray());
        }
        guard = 0;
        while (rt.Phase != LevelPhase.Battle && guard++ < 100000)
        { if (rt.DaveTimelineFrozen) rt.DevSkipDaveToIdle(); rt.Step(); }
        return (scene, rt);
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
            GD.Print($"R128 DEATH META level={_level} tag={_tag} screen={DisplayServer.WindowGetSize()}");

            // ---------- S0 static data contract (original f=-1 preserved; opt-in deviation data)
            foreach (var id in new[] { "Z_01", "Z_02", "Z_03", "Z_04", "Z_07" })
            {
                var d = catalog.Zombies.First(z => z.Id == id);
                var keep = d.Reanim?.PoolWaterAppearance?.LandDeathKeep;
                Check($"data {id}: landDeathKeep enabled, track Zombie_duckytube, anchor Zombie_body, ref 177, clips death+death2 only",
                    keep is { Enabled: true } && keep.Track == "Zombie_duckytube" && keep.AnchorTrack == "Zombie_body" && keep.ReferenceFrame == 177 &&
                    keep.Clips.Contains("anim_death") && keep.Clips.Contains("anim_death2") && !keep.Clips.Contains("anim_waterdeath"));
            }
            foreach (var id in new[] { "Z_05", "Z_06", "Z_08" })
            {
                var d = catalog.Zombies.First(z => z.Id == id);
                Check($"data {id}: no poolWaterAppearance/landDeathKeep (other reanims unaffected)", d.Reanim?.PoolWaterAppearance?.LandDeathKeep is null);
            }

            (scene, var rt) = await OpenBattle(level);
            if (rt is null) { Check($"LevelScene battle opened {_level}", false, "runtime null"); return; }
            Check($"battle reached {_level}, Pool 6 rows", rt.Phase == LevelPhase.Battle && rt.Plan.Terrain == TerrainKind.Pool && rt.Layout.Rows == 6, $"phase={rt.Phase} terrain={rt.Plan.Terrain} rows={rt.Layout.Rows}");
            var kg = 0; while (rt.MowerPhaseFor(Math.Min(1, rt.Layout.Rows - 1)) != MowerPhase.Idle && kg++ < 3000) rt.Step();
            await ClearZombies(rt);
            var bridge = Bridge(rt);

            // original reanim data is NOT edited: ducky track has no cel on 178..249
            {
                var probe = SpawnZ(rt, "Z_01", 520f, 0).Actor!;
                var def = probe.Sprite!.Body!.Definition!;
                var duck = def.FindTrack("Zombie_duckytube")!; var bodyT = def.FindTrack("Zombie_body")!;
                var hiddenDeath = 0; for (var f = 178; f <= 249; f++) if (Mathf.RoundToInt(duck.Frames[f].F) < 0 || string.IsNullOrEmpty(duck.Frames[f].Image)) hiddenDeath++;
                Check("original Zombie.json/reanim loaded data still has NO ducky cel on all 72 frames 178..249 (deviation is code/data-gated, not an asset edit)",
                    hiddenDeath == 72, $"hiddenDeathFrames={hiddenDeath}/72");
                Check("reference frame 177 is the last visible rest ducky cel (f=0, IMAGE_REANIM_ZOMBIE_DUCKYTUBE) and body 177==body 178 rest transform",
                    Mathf.RoundToInt(duck.Frames[177].F) == 0 && duck.Frames[177].Image == "IMAGE_REANIM_ZOMBIE_DUCKYTUBE" &&
                    MathF.Abs(bodyT.Frames[177].X - bodyT.Frames[178].X) < 0.001f && MathF.Abs(bodyT.Frames[177].Kx - 0f) < 0.001f);
                Check("land-spawned Z_01 never gets LandDeathKeep configured", probe.Sprite!.Body!.LandDeathKeep is null && !probe.PoolWaterAppearanceActive);
                await ClearZombies(rt);
            }

            // ---------- S1: pool-row born, killed on the deck BEFORE entering the water
            var s1 = SpawnZ(rt, "Z_01", 700f, 2); var a1 = s1.Actor!; var st1 = a1.State;
            await Frames(1); rt.Step(); rt.Step(); a1.SyncVisualFrame(); await Frames(1);
            Check("S1 pre-kill: pool-row Z_01 active, NOT InPool (x>680 deck), ducky visible in walk, clip not active",
                a1.PoolWaterAppearanceActive && !st1.InPool && st1.PoolHeight == PoolHeight.Normal && DuckyVisible(a1) && a1.Sprite!.Body!.LandDeathKeep is not null && !a1.Sprite!.Body!.ClipMaterialActive,
                $"inPool={st1.InPool} x={F(st1.X)} active={a1.PoolWaterAppearanceActive} clip={a1.Sprite!.Body!.ClipBottomLocal}");
            await Capture("S1_before_kill_pool_deck");
            bridge.ApplyDamageToActor(s1.Handle, 5000, DamageKind.Normal); a1.SyncVisualFrame(); await Frames(1);
            var clip1 = st1.DeathAnimation;
            Check("S1 pool-deck Z_01 killed pre-water: DeathStarted, land death clip anim_death/anim_death2 (not waterdeath), still !InPool",
                st1.DeathStarted && IsLandDeathClip(clip1) && !st1.InPool, $"clip={clip1} inPool={st1.InPool} started={st1.DeathStarted}");
            Check("S1 death tick0: ducky visible immediately (same body player, rigid overlay; original f=-1 would hide it)", DuckyVisible(a1) && a1.Sprite!.Body!.GetVisibleTrackNames().Contains("Zombie_duckytube"),
                "visible=[" + string.Join(",", a1.Sprite!.Body!.GetVisibleTrackNames()) + "]");
            var body1 = a1.Sprite!.Body!;
            await Capture("S1_death_t00");
            var ring = await MeasureDeathRing(a1, "S1_death_t00_ring_pixels", true, true);
            Log($"S1 clip={clip1} rate={F(st1.DeathRateFps)} animTicks={st1.DeathAnimationTicks} t00 ringPixels={ring.Count}");
            var t = 0; var allVisible = true; var alphaOk = 0; var alphaBad = 0; var quadChecked = 0; var quadBad = 0;
            var angles = new List<float>(); var origins = new List<Vector2>(); var holdFade = -1;
            var pixelTicks = new HashSet<int> { 12, 24, 48, 72 };
            var sampleLabels = new List<string>();
            while (!st1.RemoveRequested && t < 400)
            {
                if (!DuckyVisible(a1) || !body1.GetVisibleTrackNames().Contains("Zombie_duckytube")) allVisible = false;
                var expectedAlpha = st1.CorpseAlpha;
                if (MathF.Abs(a1.Sprite!.Modulate.A - expectedAlpha) > 0.002f) alphaBad++; else alphaOk++;
                if (!body1.HasActiveBlend)
                {
                    var valid = body1.TryGetLandDeathKeepMatrix("Zombie_duckytube", out var actual);
                    var expectedQuad = ExpectedKeepQuad(body1, out var expValid);
                    if (!valid || !expValid || MatrixDiff(actual, expectedQuad) > 2e-3f) { quadBad++; if (quadBad <= 3) Log($"S1 matrix mismatch t={t}: diff={(valid && expValid ? MatrixDiff(actual, expectedQuad) : -1)}"); }
                    else quadChecked++;
                    angles.Add(QuadAngle(actual)); origins.Add(actual.Origin);
                }
                if (pixelTicks.Contains(t) && (t - 24 <= 1 || t == 12 || t == 48 || t == 72))
                {
                    var rr = await MeasureDeathRing(a1, $"S1_death_t{t:000}_ring_pixels", true, true);
                    sampleLabels.Add($"t{t}={rr.Count}");
                }
                if (st1.CorpseFade == 5 && holdFade < 0)
                {
                    holdFade = st1.CorpseFade;
                    var rr = await MeasureDeathRing(a1, "S1_death_fade05_ring_pixels", true, true);
                    await Capture("S1_death_fade05");
                    Check("S1 fade tick (CorpseFade=5): Sprite.Modulate.A==CorpseAlpha==0.5 and the ring is still drawn and still anchored",
                        MathF.Abs(a1.Sprite!.Modulate.A - 0.5f) < 0.002f && st1.CorpseAlpha == 0.5f && DuckyVisible(a1) && rr.Count > 200,
                        $"modulate={F(a1.Sprite!.Modulate.A)} corpseAlpha={F(st1.CorpseAlpha)} ringPixels={rr.Count}");
                }
                if (t == 24) await Capture("S1_death_t24_blend_done");
                if (t == 48) await Capture("S1_death_t48_falling");
                rt.Step(); t++;
            }
            Check("S1: ducky visible via IsTrackVisibleNow and GetVisibleTrackNames on EVERY death tick until removal", allVisible, $"ticks={t} clip={clip1}");
            Check("S1: Sprite.Modulate.A == State.CorpseAlpha on every death tick (same whole-sprite fade for ring and body)", alphaBad == 0, $"ok={alphaOk} bad={alphaBad}");
            Check("S1: body-anchored ring matrix == independent oracle Body(cur)*inv(Body(177))*Ducky(177) after StartBlend (20 ticks)", quadChecked > 10 && quadBad == 0, $"checked={quadChecked} bad={quadBad}");
            Check("S1: ring is NOT static: follows the falling/rotating body (angle span >30deg, origin moved >40px)",
                angles.Count > 10 && angles.Max() - angles.Min() > 30f && (origins.Max(o => o.X) - origins.Min(o => o.X) > 40f || origins.Max(o => o.Y) - origins.Min(o => o.Y) > 40f),
                $"angle=[{F(angles.Min())},{F(angles.Max())}] originX=[{F(origins.Min(o=>o.X))},{F(origins.Max(o=>o.X))}] originY=[{F(origins.Min(o=>o.Y))},{F(origins.Max(o=>o.Y))}]");
            Check("S1: reached pool fade hold (CorpseFade=5 sampled), removed, no waterdeath", holdFade == 5 && st1.RemoveRequested && st1.DeathAnimation == clip1, $"remove={st1.RemoveRequested} t={t} pixels={string.Join(",", sampleLabels)}");
            Log($"S1 DONE clip={clip1} ticks={t} angleSpan={F((angles.Count>0? angles.Max()-angles.Min():0))} samples={string.Join(",",sampleLabels)}");
            await Frames(1);

            // ---------- S2: both land death clips covered; loop fresh pool-deck kills until the other clip appears
            var seen = new HashSet<string> { clip1 };
            for (var attempt = 0; attempt < 24 && seen.Count < 2; attempt++)
            {
                await ClearZombies(rt);
                var sx = SpawnZ(rt, "Z_01", 700f, 2); var ax = sx.Actor!; var stx = ax.State;
                rt.Step(); rt.Step(); ax.SyncVisualFrame();
                var preOk = !stx.InPool && ax.PoolWaterAppearanceActive;
                bridge.ApplyDamageToActor(sx.Handle, 5000, DamageKind.Normal); ax.SyncVisualFrame(); await Frames(1);
                var clipX = stx.DeathAnimation;
                if (!stx.DeathStarted || !IsLandDeathClip(clipX) || !preOk) { Check($"S2 attempt {attempt}: land death on pool deck", false, $"clip={clipX} inPool={stx.InPool}"); continue; }
                var vis = true; var gx = 0; var detailed = !seen.Contains(clipX);
                while (!stx.RemoveRequested && gx++ < 400)
                {
                    ax.SyncVisualFrame();
                    if (!DuckyVisible(ax)) vis = false;
                    if (detailed && gx == 24)
                    {
                        var valid = ax.Sprite!.Body!.TryGetLandDeathKeepMatrix("Zombie_duckytube", out var aq);
                        var eq = ExpectedKeepQuad(ax.Sprite!.Body!, out var ev);
                        Check($"S2 {clipX}: ducky visible through the clip, tick24 matrix equals body-anchor oracle (diff<=2e-3)", vis && valid && ev && MatrixDiff(aq, eq) <= 2e-3f, $"diff={(valid&&ev?MatrixDiff(aq,eq):-1)} hasBlend={ax.Sprite!.Body!.HasActiveBlend}");
                        var rr = await MeasureDeathRing(ax, $"S2_{clipX}_t24_ring_pixels", true, true);
                        await Capture($"S2_{clipX}_t24");
                        Check($"S2 {clipX}: ring pixels drawn at tick24 (count={rr.Count})", rr.Count > 200);
                    }
                    rt.Step();
                }
                Check($"S2 attempt {attempt} clip={clipX}: ducky visible every tick, actor removed after land death; pool deck pre-kill ok", vis && stx.RemoveRequested && preOk, $"ticks={gx} clip={clipX}");
                if (seen.Add(clipX)) Log($"S2 saw clip {clipX} attempt={attempt}");
            }
            Check("S2: both original land death clips observed and kept the ring (anim_death + anim_death2)", seen.Contains("anim_death") && seen.Contains("anim_death2"), $"seen=[{string.Join(",", seen)}]");
            await ClearZombies(rt);

            // ---------- S3: cone / pail / flag pool-deck land death still show the ring
            foreach (var id in new[] { "Z_02", "Z_03", "Z_04" })
            {
                await ClearZombies(rt);
                var sr = SpawnZ(rt, id, 700f, 2); var ar = sr.Actor!; var str = ar.State;
                rt.Step(); rt.Step(); ar.SyncVisualFrame();
                var pre = !str.InPool && ar.PoolWaterAppearanceActive;
                bridge.ApplyDamageToActor(sr.Handle, 5000, DamageKind.Normal); ar.SyncVisualFrame(); await Frames(1);
                var clipR = str.DeathAnimation;
                Check($"S3 {id} pool-deck pre-water kill: land death clip, !InPool, ducky visible at tick0", pre && str.DeathStarted && IsLandDeathClip(clipR) && DuckyVisible(ar), $"pre={pre} clip={clipR} inPool={str.InPool}");
                await Capture($"S3_{id}_t00");
                var visR = true; var gr = 0;
                while (!str.RemoveRequested && gr++ < 400)
                {
                    ar.SyncVisualFrame(); if (!DuckyVisible(ar)) visR = false;
                    if (gr == 26)
                    {
                        var valid = ar.Sprite!.Body!.TryGetLandDeathKeepMatrix("Zombie_duckytube", out var aq);
                        var eq = ExpectedKeepQuad(ar.Sprite!.Body!, out var ev);
                        Check($"S3 {id}: tick26 body-anchor matrix equals oracle, ring visible", valid && ev && visR && MatrixDiff(aq, eq) <= 2e-3f, $"diff={(valid&&ev?MatrixDiff(aq,eq):-1)}");
                        var rr = await MeasureDeathRing(ar, $"S3_{id}_t26_ring_pixels", true, true);
                        await Capture($"S3_{id}_t26");
                    }
                    rt.Step();
                }
                Check($"S3 {id}: ducky visible every death tick until removal", visR && str.RemoveRequested, $"ticks={gr} clip={clipR}");
            }
            await ClearZombies(rt);

            // ---------- S4: low health -> arm drop -> head drop -> land death; ring follows throughout
            {
                var sr = SpawnZ(rt, "Z_01", 700f, 3); var ar = sr.Actor!; var str = ar.State;
                rt.Step(); rt.Step(); ar.SyncVisualFrame();
                bridge.ApplyDamageToActor(sr.Handle, 100, DamageKind.Normal); ar.SyncVisualFrame(); await Frames(1);
                Check("S4 low health (hp 170) arm drop, head still on: ducky visible and still anchored only to body overlay",
                    str.ArmDropped && !str.HeadDropped && DuckyVisible(ar) && ar.Sprite!.Body!.LandDeathKeep is not null, $"hp={str.Health} arm={str.ArmDropped} head={str.HeadDropped}");
                await Capture("S4_armdrop_alive_lowhealth");
                bridge.ApplyDamageToActor(sr.Handle, 85, DamageKind.Normal); ar.SyncVisualFrame(); await Frames(1);
                Check("S4 critical health (hp 85) head drop: ducky still visible while alive (head tracks hidden, ring not)",
                    str.HeadDropped && DuckyVisible(ar) && !ar.Sprite!.Body!.GetVisibleTrackNames().Contains("anim_head1"), $"hp={str.Health} head={str.HeadDropped}");
                await Capture("S4_headless_alive");
                bridge.ApplyDamageToActor(sr.Handle, 5000, DamageKind.Normal); ar.SyncVisualFrame(); await Frames(1);
                var clipH = str.DeathAnimation;
                Check("S4 headless+armless low-health pool-deck Z_01 killed: land death clip, ducky visible tick0, ex-head/arm tracks stay hidden",
                    str.DeathStarted && IsLandDeathClip(clipH) && DuckyVisible(ar) && ar.Sprite!.Body!.GetVisibleTrackNames().Contains("Zombie_duckytube") && !ar.Sprite!.Body!.GetVisibleTrackNames().Contains("anim_head1"), $"clip={clipH}");
                await Capture("S4_death_t00");
                var gh = 0; var vh = true;
                while (!str.RemoveRequested && gh++ < 400)
                {
                    ar.SyncVisualFrame(); if (!DuckyVisible(ar)) vh = false;
                    if (gh == 28)
                    {
                        var valid = ar.Sprite!.Body!.TryGetLandDeathKeepMatrix("Zombie_duckytube", out var aq);
                        var eq = ExpectedKeepQuad(ar.Sprite!.Body!, out var ev);
                        Check("S4 headless death tick28: ducky matrix equals body-anchor oracle, head still hidden", valid && ev && vh && !ar.Sprite!.Body!.GetVisibleTrackNames().Contains("anim_head1") && MatrixDiff(aq, eq) <= 2e-3f, $"diff={(valid&&ev?MatrixDiff(aq,eq):-1)}");
                        await MeasureDeathRing(ar, "S4_headless_death_t28_ring_pixels", true, true);
                        await Capture("S4_headless_death_t28");
                    }
                    rt.Step();
                }
                Check("S4 headless death: ducky visible every tick until removal", vh && str.RemoveRequested, $"ticks={gh} clip={clipH}");
            }
            await ClearZombies(rt);

            // ---------- S4b: chilled state through land death (tint/additive follow the body)
            {
                var sr = SpawnZ(rt, "Z_01", 700f, 2); var ar = sr.Actor!; var str = ar.State; var b = ar.Sprite!.Body!;
                rt.Step(); rt.Step(); str.ChilledTicks = 2000; ar.SyncVisualFrame(); await Frames(1);
                bridge.ApplyDamageToActor(sr.Handle, 5000, DamageKind.Normal); ar.SyncVisualFrame(); await Frames(1);
                var clipC = str.DeathAnimation;
                Check("S4b chilled pool-deck Z_01 killed pre-water: land clip, ducky visible, tint==chilled blue and additive==same on ducky",
                    str.DeathStarted && IsLandDeathClip(clipC) && DuckyVisible(ar) && MathF.Abs(b.Tint.R - 75f / 255f) < 0.003f && b.EffectiveTintForTrack("Zombie_duckytube") == b.Tint && b.EffectiveAdditiveForTrack("Zombie_duckytube") == b.ExtraAdditiveColor,
                    $"clip={clipC} tint={b.Tint} add={b.ExtraAdditiveColor}");
                await Capture("S4b_chilled_death_t00");
                var gc = 0;
                while (!str.RemoveRequested && gc++ < 400) { rt.Step(); if (gc == 26) { ar.SyncVisualFrame(); await Frames(1); if (!DuckyVisible(ar)) Check("S4b chilled death tick26 ducky visible", false); } }
                await Capture("S4b_chilled_death_end");
                Check("S4b chilled land death completed with ring visible, removed", str.RemoveRequested && gc > 20, $"ticks={gc} clip={clipC}");
            }
            await ClearZombies(rt);

            // ---------- S4c: Ice-shroom frozen state then killed on the pool deck: ring still follows the body
            {
                var sr = SpawnZ(rt, "Z_01", 700f, 2); var ar = sr.Actor!; var str = ar.State; var b = ar.Sprite!.Body!;
                rt.Step(); rt.Step(); str.IceTrapTicks = 300; ar.SyncVisualFrame(); await Frames(1);
                Check("S4c frozen pool-deck Z_01 before death: ice overlay visible and ducky visible", ar.IceOverlayVisible && DuckyVisible(ar), $"iceOverlay={ar.IceOverlayVisible}");
                bridge.ApplyDamageToActor(sr.Handle, 5000, DamageKind.Normal); ar.SyncVisualFrame(); await Frames(1);
                var clipF = str.DeathAnimation;
                Check("S4c frozen pool-deck Z_01 killed pre-water: land clip, ducky visible tick0 under frozen tint", str.DeathStarted && IsLandDeathClip(clipF) && DuckyVisible(ar) && ar.Sprite!.Body!.Tint.R < 0.9f, $"clip={clipF} tint={ar.Sprite!.Body!.Tint}");
                await Capture("S4c_frozen_death_t00");
                var gf = 0; var vf = true;
                while (!str.RemoveRequested && gf++ < 400)
                {
                    ar.SyncVisualFrame(); if (!DuckyVisible(ar)) vf = false;
                    if (gf == 24)
                    {
                        var valid = b.TryGetLandDeathKeepMatrix("Zombie_duckytube", out var aq);
                        var eq = ExpectedKeepQuad(b, out var ev);
                        Check("S4c frozen death tick24: ducky visible and body-anchor matrix equals oracle (diff<=2e-3)", vf && valid && ev && MatrixDiff(aq, eq) <= 2e-3f, $"diff={(valid&&ev?MatrixDiff(aq,eq):-1)} blend={b.HasActiveBlend}");
                        await MeasureDeathRing(ar, "S4c_frozen_death_t24_ring_pixels", true, true);
                        await Capture("S4c_frozen_death_t24");
                    }
                    rt.Step();
                }
                Check("S4c frozen land death: ducky visible every tick until removal", vf && str.RemoveRequested, $"ticks={gf} clip={clipF}");
            }
            await ClearZombies(rt);

            // ---------- S5: ordinary land-spawned Z_01 has no ring in life or land death; preview also none
            {
                var sr = SpawnZ(rt, "Z_01", 600f, 1); var ar = sr.Actor!; var str = ar.State;
                rt.Step(); rt.Step(); ar.SyncVisualFrame();
                Check("S5 land-spawned Z_01: inactive, LandDeathKeep null, no ducky in life", !ar.PoolWaterAppearanceActive && ar.Sprite!.Body!.LandDeathKeep is null && !DuckyVisible(ar));
                bridge.ApplyDamageToActor(sr.Handle, 5000, DamageKind.Normal); ar.SyncVisualFrame(); await Frames(1);
                var clipL = str.DeathAnimation;
                Check("S5 land Z_01 killed: land clip, ducky never visible, TryGetLandDeathKeepMatrix false", str.DeathStarted && IsLandDeathClip(clipL) && !DuckyVisible(ar) && !ar.Sprite!.Body!.TryGetLandDeathKeepMatrix("Zombie_duckytube", out _), $"clip={clipL}");
                await MeasureDeathRing(ar, "S5_land_Z01_t00_ring_pixels_should_be_zero", false, false);
                var gl = 0; var everVisible = false;
                while (!str.RemoveRequested && gl++ < 400)
                {
                    ar.SyncVisualFrame(); if (DuckyVisible(ar) || ar.Sprite!.Body!.GetVisibleTrackNames().Contains("Zombie_duckytube")) everVisible = true;
                    if (gl == 24) await MeasureDeathRing(ar, "S5_land_Z01_t24_ring_pixels_should_be_zero", false, false);
                    rt.Step();
                }
                Check("S5 land Z_01 land death: ducky never visible on any tick, removed normally", !everVisible && str.RemoveRequested, $"ticks={gl} clip={clipL}");
                await ClearZombies(rt);
                var sp = SpawnZ(rt, "Z_01", 700f, 2, preview: true); var ap = sp.Actor!; ap.SyncVisualFrame(); await Frames(1);
                Check("S5 pool-row preview Z_01: inactive + LandDeathKeep null + ducky hidden (CUTSCENE rule preserved)",
                    ap is not null && !ap.PoolWaterAppearanceActive && ap.Sprite!.Body!.LandDeathKeep is null && !DuckyVisible(ap));
                await ClearZombies(rt);
            }

            // ---------- S6: in-pool waterdeath stays original (ducky hides for last 3 frames; whitewater2 visible; no overlay)
            {
                var sr = SpawnZ(rt, "Z_01", 600f, 2); var ar = sr.Actor!; var str = ar.State; var b = ar.Sprite!.Body!;
                for (var i = 0; i < 50; i++) rt.Step();
                ar.SyncVisualFrame(); await Frames(1);
                bridge.ApplyDamageToActor(sr.Handle, 5000, DamageKind.Normal); ar.SyncVisualFrame(); await Frames(1);
                Check("S6 in-pool Z_01: anim_waterdeath, NOT in landDeathKeep clips => overlay inactive, whitewater2 visible",
                    str.DeathStarted && str.DeathAnimation == "anim_waterdeath" && !b.TryGetLandDeathKeepMatrix("Zombie_duckytube", out _) && DuckyVisible(ar) && White2Visible(ar));
                await Capture("S6_waterdeath_t00");
                var gw = 0; var lateOk = false; var lateDuckyVisible = false; var visAll = true;
                while (!str.RemoveRequested && gw++ < 300)
                {
                    ar.SyncVisualFrame();
                    var frame = b.CurrentAnimation?.Name == "anim_waterdeath" ? (b.Cursor) : -1f;
                    if (frame >= 22f)
                    {
                        if (!lateOk) { lateOk = true; lateDuckyVisible = DuckyVisible(ar); lateOk = White2Visible(ar) && !DuckyVisible(ar) && !b.GetVisibleTrackNames().Contains("Zombie_duckytube"); Check("S6 waterdeath last frames (>=22): original data restored => ducky hidden, whitewater2 still visible, no overlay", White2Visible(ar) && !DuckyVisible(ar), $"cursor={F(frame)} ducky={DuckyVisible(ar)} ww2={White2Visible(ar)}"); await Capture("S6_waterdeath_late_no_ducky"); }
                        if (DuckyVisible(ar)) visAll = false;
                    }
                    rt.Step();
                }
                Check("S6 waterdeath: hit late hidden-frame check and removed; no ducky in those frames", lateOk && !lateDuckyVisible && visAll && str.RemoveRequested, $"ticks={gw} late={lateOk} lateDucky={lateDuckyVisible} visAll={visAll} remove={str.RemoveRequested} anim={str.DeathAnimation} cursor={F(b.Cursor)}");
            }
            await ClearZombies(rt);

            // ---------- S7: activated zombie that entered and LEFT the pool dies on land => ring still kept (r128 rule is activation, not current InPool)
            {
                FinishMower(rt, 2); FinishMower(rt, 3);
                var sr = SpawnZ(rt, "Z_01", 40f, 2); var ar = sr.Actor!; var str = ar.State;
                rt.Step(); for (var i = 0; i < 45; i++) rt.Step(); ar.SyncVisualFrame(); await Frames(1);
                Check("S7 setup: entered pool, swim, ducky+whitewater", str.InPool && DuckyVisible(ar) && WhiteVisible(ar));
                ar.WorldX = -20f; var gg = 0; while (str.InPool && gg++ < 120) rt.Step();
                ar.SyncVisualFrame(); await Frames(1);
                Check("S7 left pool: InPool false, alt 0, activated, ducky still visible (r120 no-hide)", !str.InPool && ar.PoolWaterAppearanceActive && DuckyVisible(ar), $"x={F(str.X)} alt={F(str.Altitude)}");
                bridge.ApplyDamageToActor(sr.Handle, 5000, DamageKind.Normal); ar.SyncVisualFrame(); await Frames(1);
                var clipE = str.DeathAnimation;
                Check("S7 ex-pool activated Z_01 dies on land: land clip, ring kept at tick0 (r128 activation-based, not InPool-based)",
                    str.DeathStarted && IsLandDeathClip(clipE) && DuckyVisible(ar), $"clip={clipE} ducky={DuckyVisible(ar)}");
                var ge = 0; var ve = true;
                while (!str.RemoveRequested && ge++ < 400)
                { ar.SyncVisualFrame(); if (!DuckyVisible(ar)) ve = false; if (ge == 26) { await MeasureDeathRing(ar, "S7_expool_land_death_t26_ring_pixels", true, true); await Capture("S7_expool_land_death_t26"); } rt.Step(); }
                Check("S7 ex-pool activated land death: ring visible every tick until removal", ve && str.RemoveRequested, $"ticks={ge} clip={clipE}");
            }

            Log($"END level={_level} tag={_tag} tick={rt.Tick}");
        }
        catch (Exception ex)
        {
            Check("probe exception", false, ex.ToString().Replace("\n", " | "));
        }
        finally
        {
            GD.Print($"R128 DEATH SUMMARY level={_level} tag={_tag} pass={_passed} fail={_failed}");
            await Frames(2);
            GetTree().Quit(_failed == 0 ? 0 : 2);
        }
    }
}
