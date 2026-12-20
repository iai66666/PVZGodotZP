using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using System.Threading.Tasks;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.Level;
using PVZGodotZP.Presentation.Actors;
using PVZGodotZP.Presentation.Combat;
using PVZGodotZP.Presentation.Reanim;

namespace PVZGodotZP.Dev;

/// <summary>
/// r123 real-window probe: original pool-rise seaweed decoration (Zombie::RiseFromGrave pool
/// branch 8204-8249, PvZ-Portable). The decoration is the original PARTICLE_ZOMBIE_SEAWEED
/// particle system (particles/Zombie_seaweed.xml), attached to anim_cone(37,20) /
/// anim_bucket(37,20) / anim_head1(30,20) + Zombie_outerarm_upper(5,5) + Zombie_duckytube(77,20).
/// No level id / actor id switch is read here: the data block reanim.poolRiseAppearance and
/// State.PoolRiseAppearanceArmed are the only inputs of the runtime.
/// </summary>
public partial class R123CoralSeaweedProbe : Node2D
{
    private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;
    private static readonly string[] ThreeIds = { "Z_01", "Z_02", "Z_03" };
    private static readonly string[] ThreeHeadTracks = { "anim_head1", "anim_cone", "anim_bucket" };
    private static readonly float[] ThreeHeadOffsetsX = { 30f, 37f, 37f };
    private static readonly float[] ThreeHeadOffsetsY = { 20f, 20f, 20f };
    private static readonly string[] AllSourceAnims =
    {
        "anim_idle", "anim_idle2", "anim_walk", "anim_walk2", "anim_eat", "anim_death",
        "anim_death2", "anim_swim", "anim_superlongdeath", "anim_waterdeath", "anim_dance",
    };
    private static readonly Vector2[] AllOffsets =
    {
        new(30f, 20f), new(37f, 20f), new(37f, 20f), new(5f, 5f), new(77f, 20f),
    };
    private static readonly string[] AllTracks =
    {
        "anim_head1", "anim_cone", "anim_bucket", "Zombie_outerarm_upper", "Zombie_duckytube",
    };

    private string _outDir = "work/r123-probe";
    private string _tag = "run";
    private string _level = "3-10";
    private int _passed, _failed;
    private Image? _lastShot;
    private static string F(float v) => v.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);
    private static string V(Vector2 v) => "(" + F(v.X) + "," + F(v.Y) + ")";
    private void Check(string name, bool ok, string detail = "")
    {
        if (ok) _passed++; else _failed++;
        GD.Print((ok ? "R123 CORAL PASS " : "R123 CORAL FAIL ") + name + (detail.Length > 0 ? " detail=" + detail : ""));
    }
    private static void Log(string text) => GD.Print("R123 CORAL META " + text);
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
    /// <summary>Test isolation only: park the normal wave countdown so controlled risers / captures are not disturbed by routine waves. The final-wave rise counter and SpawnZombiesFromPool stay live.</summary>
    /// <summary>Kill all zombies, let limb/corpse particles finish (routine waves are frozen) and clear again: clean screenshot baseline.</summary>
    private async Task Settle(LevelRuntime rt)
    {
        await ClearZombies(rt);
        // Head/arm limb particles live 180 ticks (actors.json damageStates.*.durationTicks);
        // wait past that so the next screenshot shows only the controlled riser.
        for (var i = 0; i < 200; i++) rt.Step();
        await ClearZombies(rt);
    }
    private static void FreezeWaves(LevelRuntime rt)
    {
        SetFld(rt, "_waveCountdown", 1000000);
        SetFld(rt, "_hugeWaveCountdown", 0);
        SetFld(rt, "_zombieHealthToNextWave", -1);
    }
    private async Task ClearZombies(LevelRuntime rt)
    {
        for (var i = 0; i < 12; i++)
        {
            KillAllZombies(rt);
            rt.Step();
            await Frames(1);
            if (Bridge(rt).OnBoardZombieCount == 0) break;
        }
        rt.Step(); await Frames(1);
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
        Check("capture " + name, err == Error.Ok && File.Exists(path), "path=" + path + " size=" + image.GetWidth() + "x" + image.GetHeight());
        return image;
    }

    private static (int Before, int After, float Fraction) PairForLocalFrame(ReanimAnimation anim, int timelineFrames, float localFrame)
    {
        var count = anim.FrameCount;
        var cursor = Mathf.Clamp(localFrame, 0f, Mathf.Max(0f, count - 0.0001f));
        var offset = (int)Mathf.Floor(cursor);
        var fraction = cursor - offset;
        var last = Math.Min(anim.StartFrame + count - 1, timelineFrames - 1);
        var before = Math.Min(anim.StartFrame + offset, last);
        var after = Math.Min(before + 1, last);
        return (before, after, fraction);
    }

    /// <summary>Independent oracle: linear keyframe interpolation + PvZ transform matrix for one
    /// host track point. Does not call ReanimPlayer.GetTrackPointLocal / GetTrackTransform.</summary>
    private static Vector2 OracleTrackPoint(ReanimDefinition def, string animName, float localFrame,
        string trackName, Vector2 trackOffset, out bool celVisible)
    {
        var anim = def.FindAnimation(animName)!;
        var track = def.FindTrack(trackName)!;
        var (before, after, fraction) = PairForLocalFrame(anim, def.TimelineFrames, localFrame);
        var a = track.Frames[before];
        var b = track.Frames[after];
        var x = a.X + (b.X - a.X) * fraction;
        var y = a.Y + (b.Y - a.Y) * fraction;
        var kx = a.Kx + (b.Kx - a.Kx) * fraction;
        var ky = a.Ky + (b.Ky - a.Ky) * fraction;
        var sx = a.Sx + (b.Sx - a.Sx) * fraction;
        var sy = a.Sy + (b.Sy - a.Sy) * fraction;
        var rx = -kx * (MathF.PI / 180f);
        var ry = -ky * (MathF.PI / 180f);
        var xAxis = new Vector2(MathF.Cos(rx) * sx, -MathF.Sin(rx) * sx);
        var yAxis = new Vector2(MathF.Sin(ry) * sy, MathF.Cos(ry) * sy);
        celVisible = Mathf.RoundToInt(a.F) >= 0 && !string.IsNullOrEmpty(a.Image);
        return new Vector2(x, y) + xAxis * trackOffset.X + yAxis * trackOffset.Y;
    }

    private static void ConfirmThroughScene(LevelScene scene, IReadOnlyList<string> picks)
    {
        var confirm = typeof(LevelScene).GetMethod("ConfirmChooser", Flags, null, new[] { typeof(IReadOnlyList<string>) }, null)!;
        confirm.Invoke(scene, new object[] { picks });
        typeof(LevelScene).GetMethod("AdvanceChooserForTest", Flags)!.Invoke(scene, new object[] { 200 });
    }

    private async Task<(LevelScene? Scene, LevelRuntime? Runtime)> OpenBattle(LevelDef level)
    {
        OS.SetEnvironment("PVZ_PROFILE_PATH", WriteProfile("r123_" + _tag, level));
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

    private static (int Handle, ZombieActor? Actor) SpawnZ(LevelRuntime rt, string id, float x, int row,
        bool preview = false, bool ai = true)
    {
        var bridge = Bridge(rt);
        var y = BoardGeometry.GetZombiePosYBasedOnRow(x, row, rt.Plan.Terrain);
        var h = bridge.Spawn(new ActorSpawnRequest(id, x, y, row, ai, preview, string.Empty, Array.Empty<string>()));
        return (h.Id, NodeFor(rt, h.Id) as ZombieActor);
    }

    private static (int Handle, ZombieActor? Actor) MakePoolRiser(LevelRuntime rt, string id, float x, int row, float speed = 0.30f)
    {
        var s = SpawnZ(rt, id, x, row);
        if (s.Actor is null) return s;
        var st = s.Actor.State;
        st.BeginPoolGraveRise(GraveRiseRules.PoolRiseTicks);
        st.Speed = speed;
        st.ApplyPoolSwimGait();
        var rising = (Dictionary<int, int>)typeof(LevelRuntime).GetField("_finalWaveRising", Flags)!.GetValue(rt)!;
        rising[s.Handle] = GraveRiseRules.PoolRiseTicks;
        s.Actor.SyncVisualFrame();
        return s;
    }

    private static void FinishMower(LevelRuntime rt, int row)
    {
        var mowers = Fld<Dictionary<int, MowerRuntime>>(rt, "_mowers");
        if (mowers.TryGetValue(row, out var m)) m.Phase = MowerPhase.Finished;
    }
    private static void SetMind(ActorInstance st, bool v) => typeof(ActorInstance).GetProperty("MindControlled", Flags)!.GetSetMethod(true)!.Invoke(st, new object[] { v });
    private static List<ParticleRenderItem> ItemsOf(ReanimTrackParticleAttachment att)
    {
        var list = new List<ParticleRenderItem>();
        att.State.FillRenderItems(list);
        return list;
    }
    private static Vector2 StateCenter(ReanimTrackParticleAttachment att) => new(att.State.CenterX, att.State.CenterY);
    private static bool Near(Vector2 a, Vector2 b, float eps = 0.02f) => (a - b).Length() <= eps;

    /// <summary>Pixel diff of ShowTrackParticles on/off plus distance of every changed pixel to
    /// the nearest live attachment anchor (viewport pixel space from GetGlobalTransformWithCanvas).</summary>
    private sealed class WeedPixelMetric
    {
        public int Count;
        public int MinX, MinY, MaxX, MaxY;
        public float MaxAnchorDistance;
        public float MeanAnchorDistance;
        public int Anchors;
        public string AnchorScreen = "";
    }

    private async Task<WeedPixelMetric?> MeasureWeedPixels(ZombieActor actor, string suffix)
    {
        var body = actor.Sprite!.Body!;
        var canvasAnchors = new List<Vector2>();
        var anchorText = new List<string>();
        for (var i = 0; i < body.TrackParticles.Count; i++)
        {
            if (!actor.PoolRiseParticleShown(i)) continue;
            var a = body.TrackParticles[i];
            var canvasPoint = body.GetGlobalTransformWithCanvas() * new Vector2(a.State.CenterX, a.State.CenterY);
            canvasAnchors.Add(canvasPoint);
        }
        var with = await Capture(suffix + "_with");
        body.ShowTrackParticles = false;
        body.QueueRedraw();
        var without = await Capture(suffix + "_without");
        body.ShowTrackParticles = true;
        body.QueueRedraw();
        await Frames(1);
        var m = new WeedPixelMetric { Anchors = canvasAnchors.Count, MinX = int.MaxValue, MinY = int.MaxValue, MaxX = -1, MaxY = -1 };
        if (with is null || without is null) return m;
        if (with.GetWidth() != without.GetWidth() || with.GetHeight() != without.GetHeight()) return m;
        // Capture is the real window texture. GetGlobalTransformWithCanvas() returns canvas units:
        // at 1280x720 the 800x600 base viewport is content-scaled by 1.2, so convert with the
        // viewport visible-rect ratio before comparing with screenshot pixel coordinates.
        var visible = GetViewport().GetVisibleRect().Size;
        var pixelScale = new Vector2(with.GetWidth() / Math.Max(1f, visible.X), with.GetHeight() / Math.Max(1f, visible.Y));
        var anchors = canvasAnchors.Select(p => p * pixelScale).ToList();
        for (var i = 0; i < canvasAnchors.Count; i++) anchorText.Add(body.TrackParticles[i].TrackName + V(anchors[i]));
        m.AnchorScreen = string.Join(";", anchorText) + " pixelScale=" + F(pixelScale.X) + "," + F(pixelScale.Y) + " visible=" + F(visible.X) + "x" + F(visible.Y);
        double sumDist = 0;
        for (var y = 0; y < with.GetHeight(); y++)
        for (var x = 0; x < with.GetWidth(); x++)
        {
            var ca = with.GetPixel(x, y);
            var cb = without.GetPixel(x, y);
            var d = MathF.Abs(ca.R - cb.R) + MathF.Abs(ca.G - cb.G) + MathF.Abs(ca.B - cb.B) + MathF.Abs(ca.A - cb.A);
            if (d * 255f <= 12f) continue;
            m.Count++;
            if (x < m.MinX) m.MinX = x;
            if (y < m.MinY) m.MinY = y;
            if (x > m.MaxX) m.MaxX = x;
            if (y > m.MaxY) m.MaxY = y;
            var best = float.MaxValue;
            foreach (var an in anchors)
            {
                var dd = MathF.Sqrt((x - an.X) * (x - an.X) + (y - an.Y) * (y - an.Y));
                if (dd < best) best = dd;
            }
            if (best > m.MaxAnchorDistance) m.MaxAnchorDistance = best;
            sumDist += best;
        }
        if (m.Count > 0) m.MeanAnchorDistance = (float)(sumDist / m.Count);
        return m;
    }

    private void CheckPixelMetric(string name, WeedPixelMetric? m, bool expectNonZero, float maxAnchor = 48f)
    {
        if (m is null) { Check(name, false, "no metric"); return; }
        var ok = expectNonZero ? m.Count > 0 && m.MaxAnchorDistance <= maxAnchor : m.Count == 0;
        Check(name, ok, "px=" + m.Count + " bbox=(" + m.MinX + "," + m.MinY + ")-(" + m.MaxX + "," + m.MaxY +
            ") anchors=" + m.Anchors + " maxAnchorDist=" + F(m.MaxAnchorDistance) + " mean=" + F(m.MeanAnchorDistance) +
            " screenAnchors=" + m.AnchorScreen);
    }

    private string ExpectedTracksFor(string id)
    {
        return id switch
        {
            "Z_01" => "anim_head1,Zombie_outerarm_upper,Zombie_duckytube",
            "Z_02" => "anim_cone,Zombie_outerarm_upper,Zombie_duckytube",
            "Z_03" => "anim_bucket,Zombie_outerarm_upper,Zombie_duckytube",
            _ => "",
        };
    }

    private void CheckParticleDataShape(ZombieActor actor, string prefix)
    {
        var body = actor.Sprite!.Body!;
        var ps = actor.PoolRiseParticles;
        Check(prefix + ": 3 seaweed systems attached", ps.Count == 3, "count=" + ps.Count + " tracks=" + string.Join(",", ps.Select(p => p.TrackName)));
        var tracksOk = ps.Count == 3 && string.Join(",", ps.Select(p => p.TrackName)) == ExpectedTracksFor(actor.State.ActorId.Value);
        Check(prefix + ": host tracks = source type branch + outerarm_upper + duckytube", tracksOk);
        var expectedOffsets = new[] { new Vector2(ThreeHeadOffsetsX[Array.IndexOf(ThreeIds, actor.State.ActorId.Value)], 20f), new Vector2(5, 5), new Vector2(77, 20) };
        var offsetsOk = ps.Count == 3;
        for (var i = 0; i < ps.Count && i < 3; i++) offsetsOk &= ps[i].Offset == expectedOffsets[i];
        Check(prefix + ": track-space offsets = source literals (30/37,20), (5,5), (77,20)", offsetsOk);
        var singleOk = true; var propsOk = true; var loopOk = true; var whereOk = true;
        var detail = new List<string>();
        foreach (var a in ps)
        {
            var items = ItemsOf(a);
            singleOk &= a.State.LiveParticleCount == 1 && items.Count == 1 && a.State.TotalSpawned == 1;
            if (items.Count != 1) { propsOk = false; continue; }
            var it = items[0];
            var orbit = MathF.Sqrt((it.X - a.State.CenterX) * (it.X - a.State.CenterX) + (it.Y - a.State.CenterY) * (it.Y - a.State.CenterY));
            var ok = it.ImageSymbol == "IMAGE_ZOMBIE_SEAWEED" && it.Frame >= 0 && it.Frame <= 3 &&
                     it.ScaleX >= 0.599f && it.ScaleX <= 0.801f && MathF.Abs(it.ScaleX - it.ScaleY) < 0.001f &&
                     it.SpinRadians >= 0f && it.SpinRadians < MathF.Tau + 0.001f && orbit <= 5.001f &&
                     MathF.Abs(it.Alpha - 1f) < 0.001f && it.Red > 0.999f && it.Green > 0.999f && it.Blue > 0.999f &&
                     MathF.Abs(a.State.ScaleOverride - 1f) < 0.0001f;
            propsOk &= ok;
            var center = StateCenter(a);
            var anchor = body.GetTrackPointLocal(a.TrackName, a.Offset);
            whereOk &= Near(center, anchor, 0.01f);
            detail.Add(a.TrackName + ":frame=" + it.Frame + ",scale=" + F(it.ScaleX) + ",spin=" + F(it.SpinRadians) + ",orbit=" + F(orbit) + ",center=" + V(center) + ",anchor=" + V(anchor));
            if (a.State.LiveParticleCount != 1) loopOk = false;
        }
        Check(prefix + ": exactly one live particle per system (1 emitter, spawnMinActive/SpawnMaxLaunched=1)", singleOk);
        Check(prefix + ": IMAGE_ZOMBIE_SEAWEED frame 0..3, scale 0.6..0.8, random spin, orbit<=5, alpha 1, ScaleOverride 1", propsOk);
        Check(prefix + ": system centres equal their current track anchors", whereOk);
        if (detail.Count > 0) Log(prefix + " particle detail " + string.Join(" | ", detail));
    }

    private bool IsAttachmentDrawn(ReanimPlayer body, ReanimTrackParticleAttachment a) =>
        !body.HiddenTracks.Contains(a.TrackName);

    /// <summary>All 11 source clips, every local frame (plus half-frame poses), for every
    /// attached system: compare live centre to the independent keyframe/matrix oracle.</summary>
    private void SweepAllFrames(ZombieActor actor, string prefix)
    {
        var body = actor.Sprite!.Body!;
        var def = body.Definition!;
        var total = 0; var bad = 0; var maxErr = 0f;
        var detail = new List<string>();
        var celFrames = new Dictionary<string, int>();
        foreach (var animName in AllSourceAnims)
        {
            var anim = def.FindAnimation(animName);
            if (anim is null) { Check(prefix + " animation " + animName + " exists", false); continue; }
            body.AutoAdvance = false;
            body.Play(animName, loop: true, speed: 0f);
            for (var step = 0; step < anim.FrameCount * 2; step++)
            {
                var local = step / 2f;
                body.SeekFramePosition(local);
                body.SyncTrackParticlePositions();
                foreach (var a in body.TrackParticles)
                {
                    var expected = OracleTrackPoint(def, animName, local, a.TrackName, a.Offset, out var cel);
                    var actual = StateCenter(a);
                    var err = (actual - expected).Length();
                    if (err > maxErr) maxErr = err;
                    total++;
                    if (err > 0.02f)
                    {
                        bad++;
                        if (detail.Count < 10) detail.Add(animName + "@" + local + " " + a.TrackName + " actual=" + V(actual) + " expected=" + V(expected) + " err=" + F(err));
                    }
                    if (step % 2 == 1) continue; // count integer frames only for cel statistics
                    var key = animName + ":" + a.TrackName;
                    if (!celFrames.ContainsKey(key)) celFrames[key] = 0;
                    if (cel) celFrames[key]++;
                }
            }
        }
        Check(prefix + ": frame oracle = keyframe interpolation x PvZ matrix for 11 clips x every frame+half (3 systems)", bad == 0,
            "samples=" + total + " mismatches=" + bad + " maxErr=" + F(maxErr) + (detail.Count > 0 ? " " + string.Join(" ; ", detail) : ""));
        // Cel presence statistics document that the attachment is NOT gated by the host track cel
        // (source mDontDrawIfParentHidden=false): e.g. anim_death has zero anim_head1 cels yet
        // the particle is drawn at the held last track transform.
        foreach (var track in new[] { "anim_head1", "anim_cone", "anim_bucket", "Zombie_outerarm_upper", "Zombie_duckytube" })
        {
            var death = celFrames.TryGetValue("anim_death:" + track, out var d) ? d : -1;
            var water = celFrames.TryGetValue("anim_waterdeath:" + track, out var w) ? w : -1;
            Log(prefix + " cel oracle " + track + ": anim_death cels=" + death + "/39 anim_waterdeath cels=" + water + "/25");
        }
        actor.SyncVisualFrame();
    }

    private void CheckDataContract(ActorCatalog catalog)
    {
        foreach (var id in ThreeIds)
        {
            var d = catalog.Zombies.First(z => z.Id == id);
            var app = d.Reanim?.PoolRiseAppearance;
            var idx = Array.IndexOf(ThreeIds, id);
            Check("data " + id + ": reanim.poolRiseAppearance.particle=zombie_seaweed, particleScale=1, 3 attachments with source tracks/offsets",
                app is not null && app.Particle == "zombie_seaweed" && MathF.Abs(app.ParticleScale - 1f) < 0.0001f && app.Attachments.Count == 3 &&
                app.Attachments[0].Track == ThreeHeadTracks[idx] && app.Attachments[0].X == ThreeHeadOffsetsX[idx] && app.Attachments[0].Y == 20f &&
                app.Attachments[1].Track == "Zombie_outerarm_upper" && app.Attachments[1].X == 5f && app.Attachments[1].Y == 5f &&
                app.Attachments[2].Track == "Zombie_duckytube" && app.Attachments[2].X == 77f && app.Attachments[2].Y == 20f,
                app is null ? "null" : app.Particle + " n=" + app.Attachments.Count);
        }
        foreach (var other in catalog.Zombies.Where(z => !ThreeIds.Contains(z.Id)))
            Check("data " + other.Id + ": not a pool-rise candidate -> no poolRiseAppearance", other.Reanim?.PoolRiseAppearance is null);
        Check("data: no new zombie type: Z_11 still dataOnly without reanim; Z_01..Z_04 unchanged ids", catalog.Zombies.First(z => z.Id == "Z_11").Reanim is null && catalog.Zombies.Count == 33,
            "zombies=" + catalog.Zombies.Count);

        Check("ParticleCatalog has zombie_seaweed from original Zombie_seaweed compiled particle",
            ParticleCatalog.TryGet("zombie_seaweed", out var sys) && sys.Emitters.Count == 1 && sys.SourceName == "Zombie_seaweed" &&
            sys.EffectId == 95 && sys.Emitters[0].Name == "SeaweedHead" && sys.Emitters[0].Image == "IMAGE_ZOMBIE_SEAWEED" &&
            sys.Emitters[0].ImageFrames == 4 && sys.Emitters[0].Animated == 0 && sys.Emitters[0].ParticleFlags == 25 &&
            sys.Emitters[0].EmitterTypeId == 0 && sys.Emitters[0].SpawnMinActive.IsSet && sys.Emitters[0].SpawnMaxLaunched.IsSet &&
            sys.Emitters[0].ParticleDuration.Evaluate(0f, 0.5f) == 60f && sys.Emitters[0].EmitterRadius.Evaluate(0f, 1f) == 5f &&
            sys.Emitters[0].ParticleScale.Evaluate(0f, 0f) == 0.6f && sys.Emitters[0].ParticleScale.Evaluate(0f, 1f) == 0.8f,
            ParticleCatalog.TryGet("zombie_seaweed", out var s2) ? s2.Emitters[0].Name + " flags=" + s2.Emitters[0].ParticleFlags : "missing");
        Check("ParticleCatalog image IMAGE_ZOMBIE_SEAWEED = particles/Zombie_seaweed.png 4 columns x 1 row",
            ParticleCatalog.Default.Images.TryGetValue("IMAGE_ZOMBIE_SEAWEED", out var im) && im.File == "particles/Zombie_seaweed.png" && im.Columns == 4 && im.Rows == 1);
        // Original EN PNG bytes: sha256 daa2db...; 232x58 = 4 x 58px cels.
        var png = Path.Combine(ProjectSettings.GlobalizePath("res://"), "assets_local", "generated", "startup_slice", "images", "particles", "Zombie_seaweed.png");
        var exists = File.Exists(png);
        var hash = exists ? Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(png))) : "";
        var img = exists ? Image.LoadFromFile(png) : null;
        Check("overlay asset images/particles/Zombie_seaweed.png exists, original EN sha256 + 232x58 grid",
            exists && hash == "DAA2DB2785BA2732917BF812F5987AA6AB475A9D3543FB1EAB30DE4C65352FD8" && img is not null && img.GetWidth() == 232 && img.GetHeight() == 58,
            "hash=" + hash + " size=" + (img is null ? "null" : img.GetWidth() + "x" + img.GetHeight()));
    }

    private async Task TestRealPoolRise(LevelRuntime rt)
    {
        var bridge = Bridge(rt);
        for (var i = 0; i < 1200 && rt.IceTrapCounter > 0; i++) rt.Step();
        await Settle(rt);
        var baseTotal = rt.PoolRiseSpawnedTotal;
        SetFld(rt, "_riseFromGraveCounter", 6);
        var g = 0; while (rt.PoolRiseSpawnedTotal <= baseTotal && g++ < 80) rt.Step();
        await Frames(2);
        var handles = rt.PoolRiseSpawnedHandles.Skip(baseTotal).ToList();
        var actors = handles.Select(h => NodeFor(rt, h) as ZombieActor).Where(a => a is not null).Cast<ZombieActor>().ToList();
        Check("real final-wave pool rise: spawned Plan.PoolRiseCount risers on rows 2/3 with GraveRising+InPool+alt -150",
            handles.Count > 0 && handles.Count == rt.Plan.PoolRiseCount && actors.Count == handles.Count &&
            actors.All(a => (a.State.Row == 2 || a.State.Row == 3) && a.State.GraveRising && a.State.InPool && a.State.PoolRiseAppearanceArmed && MathF.Abs(a.State.Altitude + 150f) < 0.01f),
            "level=" + _level + " count=" + handles.Count + " plan=" + rt.Plan.PoolRiseCount + " " + string.Join(";", actors.Select(a => a.State.ActorId.Value + "@r" + a.State.Row + ":alt=" + F(a.State.Altitude) + ",armed=" + a.State.PoolRiseAppearanceArmed)));
        Check("real risers: all 3 seaweed systems created at rise start (not before), host tracks expected for each type",
            actors.All(a => a.PoolRiseParticlesCreated && a.PoolRiseParticles.Count == 3 &&
                            string.Join(",", a.PoolRiseParticles.Select(p => p.TrackName)) == ExpectedTracksFor(a.State.ActorId.Value)),
            string.Join(";", actors.Select(a => a.State.ActorId.Value + ":" + string.Join(",", a.PoolRiseParticles.Select(p => p.TrackName)))));
        foreach (var a in actors) CheckParticleDataShape(a, "real rise " + a.State.ActorId.Value);
        await Capture("real_rise_t0");
        for (var i = 0; i < 25; i++) rt.Step();
        await Frames(2);
        foreach (var a in actors) CheckParticleDataShape(a, "real rise t25 " + a.State.ActorId.Value);
        await Capture("real_rise_t25");
        for (var i = 0; i < 25; i++) rt.Step();
        await Frames(2);
        var allSwim = actors.All(a => a.State.InPool && !a.State.GraveRising && MathF.Abs(a.State.Altitude + 40f) < 0.01f &&
                                      a.Sprite?.Body?.CurrentAnimation?.Name == "anim_swim" && a.PoolRiseParticles.Count == 3);
        Check("real risers after 50 ticks: risen, InPool alt -40, anim_swim, 3 seaweed still attached", allSwim,
            string.Join(";", actors.Select(a => a.State.ActorId.Value + ":alt=" + F(a.State.Altitude) + ",anim=" + a.Sprite?.Body?.CurrentAnimation?.Name + ",n=" + a.PoolRiseParticles.Count)));
        await Capture("real_rise_swim");
        if (actors.Count > 0)
        {
            var m = await MeasureWeedPixels(actors[0], "real_rise_swim");
            CheckPixelMetric("real risen " + actors[0].State.ActorId.Value + ": painted seaweed pixels exist and every changed pixel is within 48px of a live track anchor", m, true);
        }
        await ClearZombies(rt);
    }

    private async Task TestControlledType(LevelRuntime rt, string id, float x, int row)
    {
        await Settle(rt);
        var s = MakePoolRiser(rt, id, x, row);
        if (s.Actor is null) { Check("controlled riser " + id, false, "no actor"); return; }
        var a = s.Actor; var st = a.State; var body = a.Sprite!.Body!;
        Log("controlled riser " + id + " handle=" + s.Handle + " x=" + F(st.X) + " row=" + row + " speed=" + F(st.Speed));
        Check(id + " controlled riser armed: PoolRiseAppearanceArmed, GraveRising, InPool, alt -150, attachments created once by visual sync",
            st.PoolRiseAppearanceArmed && st.PoolGraveRise && st.GraveRising && st.InPool && MathF.Abs(st.Altitude + 150f) < 0.01f &&
            a.PoolRiseParticlesCreated && a.PoolRiseParticles.Count == 3, "alt=" + F(st.Altitude) + " created=" + a.PoolRiseParticlesCreated);
        CheckParticleDataShape(a, id + "@rise0");
        // Zombie ground shadows live in the shared GroundShadowLayer (data layer=ground), not as
        // ActorSprite children. Seaweed adds no shadow item and no ActorShadow node.
        var shadowLayer = Fld<GroundShadowLayer>(Bridge(rt), "_groundShadows");
        var zombieShadowItems = shadowLayer.Source!().Where(it => it.Kind == GroundShadowKind.Zombie && it.Row == row).ToList();
        var spShadows = a.Sprite!.GetChildren().OfType<ActorShadow>().Count();
        var bdShadows = body.GetChildren().OfType<ActorShadow>().Count();
        Check(id + " rising: no ground shadow item while GraveRising (source ShowsGroundShadow), no ActorShadow nodes added to Sprite/Body",
            zombieShadowItems.Count == 0 && spShadows == 0 && bdShadows == 0,
            "groundShadowItems=" + zombieShadowItems.Count + " spriteActorShadow=" + spShadows + " bodyActorShadow=" + bdShadows);
        var chunks = body.InlineAdditiveLayerCount > 0 ? body.AdditiveLayerTrackOrder.Count : 0;
        Check(id + " rise0: ordered per-track layers active due to clip exemptions; weeds on their own particle layers",
            body.ClipMaterialActive && body.InlineAdditiveLayerCount > 0, "layers=" + body.InlineAdditiveLayerCount + " clip=" + body.ClipMaterialActive + " clipLocal=" + F(body.ClipBottomLocal ?? 0f));
        // Source clip: at alt -150 the visible line is local -29; all three anchors are below -> clipped.
        var m0 = await MeasureWeedPixels(a, "rise0_" + id);
        CheckPixelMetric(id + "@rise0 alt-150: clip line local -29 cuts every seaweed (0 changed pixels)", m0, false);
        // Check the clip is what cuts it: temporarily remove clip keeps pixels.
        // Freeze Actor._Process while overriding the clip: otherwise its per-frame SyncVisualFrame
        // would immediately restore the state-driven rising clip before the capture.
        a.SetProcess(false);
        var savedClip = body.ClipBottomLocal;
        body.ClipBottomLocal = null;
        var m0noclip = await MeasureWeedPixels(a, "rise0_noclip_" + id);
        body.ClipBottomLocal = savedClip;
        a.SetProcess(true);
        a.SyncVisualFrame();
        CheckPixelMetric(id + "@rise0 without clip: same systems paint (clip is the only reason the rise frame showed none)", m0noclip, true);

        for (var i = 0; i < 25; i++) rt.Step();
        await Frames(2);
        Check(id + "@t25: rising, alt -95, clip local 26, 3 systems alive with 1 looping particle each",
            st.GraveRising && MathF.Abs(st.Altitude + 95f) < 0.01f && a.PoolRiseParticles.Count == 3 && a.PoolRiseParticles.All(p => p.State.LiveParticleCount == 1),
            "alt=" + F(st.Altitude) + " clip=" + F(body.ClipBottomLocal ?? 0f));
        await Capture("rise25_" + id);
        var m25 = await MeasureWeedPixels(a, "rise25_" + id);
        CheckPixelMetric(id + "@t25: head seaweed visible at clip line 26, every changed pixel within 48px of a live anchor", m25, true);

        for (var i = 0; i < 25; i++) rt.Step();
        await Frames(2);
        Check(id + "@t50: risen in pool (alt -40, anim_swim, InPool, !GraveRising)",
            !st.GraveRising && st.InPool && MathF.Abs(st.Altitude + 40f) < 0.01f && body.CurrentAnimation?.Name == "anim_swim",
            "alt=" + F(st.Altitude) + " anim=" + body.CurrentAnimation?.Name + " inPool=" + st.InPool);
        CheckParticleDataShape(a, id + "@swim");
        await Capture("swim_" + id);
        var m50 = await MeasureWeedPixels(a, "swim_" + id);
        CheckPixelMetric(id + "@swim alt-40: seaweed pixels painted and all within 48px of live track anchors", m50, true);
        Log(id + "@swim: other zombie_limb_particle nodes=" + GetTree().GetNodesInGroup("zombie_limb_particle").Count + " onBoard=" + Bridge(rt).OnBoardZombieCount);
        var poolShadowItems = shadowLayer.Source!().Where(it => it.Kind == GroundShadowKind.Zombie && it.Row == row).ToList();
        Check(id + " swim: in-pool zombie has no ground shadow item (source HasShadow false for mInPool) and no ActorShadow nodes were introduced",
            poolShadowItems.Count == 0 && a.Sprite!.GetChildren().OfType<ActorShadow>().Count() == 0 && body.GetChildren().OfType<ActorShadow>().Count() == 0,
            "groundShadowItems=" + poolShadowItems.Count);

        // Looping particle: 130 further ticks never delete/re-spawn; frame/scale/spin/orbit stay identical.
        var beforeItems = a.PoolRiseParticles.Select(p => ItemsOf(p)).ToList();
        var beforeCenter = a.PoolRiseParticles.Select(p => StateCenter(p)).ToList();
        for (var i = 0; i < 130; i++) rt.Step();
        await Frames(1);
        var afterItems = a.PoolRiseParticles.Select(p => ItemsOf(p)).ToList();
        var afterCenter = a.PoolRiseParticles.Select(p => StateCenter(p)).ToList();
        var loopOk = a.PoolRiseParticles.All(p => p.State.LiveParticleCount == 1 && p.State.TotalSpawned == 1);
        for (var i = 0; i < beforeItems.Count && i < afterItems.Count; i++)
        {
            if (beforeItems[i].Count != 1 || afterItems[i].Count != 1) { loopOk = false; continue; }
            var bi = beforeItems[i][0]; var ai = afterItems[i][0];
            // Absolute positions follow the swimming body, so compare the orbit offset from the emitter centre.
            var boX = bi.X - beforeCenter[i].X; var boY = bi.Y - beforeCenter[i].Y;
            var aoX = ai.X - afterCenter[i].X; var aoY = ai.Y - afterCenter[i].Y;
            loopOk &= bi.Frame == ai.Frame && MathF.Abs(bi.ScaleX - ai.ScaleX) < 1e-4f && MathF.Abs(bi.SpinRadians - ai.SpinRadians) < 1e-4f &&
                      MathF.Abs(boX - aoX) < 0.01f && MathF.Abs(boY - aoY) < 0.01f;
        }
        Check(id + " +130 ticks: PARTICLE_PARTICLE_LOOPS keeps the same single particle alive (age cycles), same cel/scale/spin/orbit, TotalSpawned=1", loopOk,
            string.Join(";", a.PoolRiseParticles.Select(p => "age=" + p.State.ParticleAgeInEmitter(0) + ",upd=" + p.State.Updates + ",spawned=" + p.State.TotalSpawned)));

        // All 11 source clips, every frame + half frame: attach point follows the host track exactly.
        SweepAllFrames(a, id);

        // Deterministic pose screenshots on the real player (no sim stepping while posed).
        a.SetProcess(false);
        // only poses reachable with the host track render group shown (anim_death with anim_head1
        // still shown is not reachable: lethal damage drops the head first; see anim_waterdeath below).
        foreach (var (animName, frame, label) in new[] { ("anim_walk", 10, "pose_walk"), ("anim_eat", 12, "pose_eat") })
        {
            body.AutoAdvance = false;
            body.Play(animName, loop: true, speed: 0f);
            body.SeekFramePosition(frame);
            body.SyncTrackParticlePositions();
            await Capture(label + "_" + id);
            var mPose = await MeasureWeedPixels(a, label + "_" + id);
            CheckPixelMetric(id + " " + label + ": live attachments paint within 48px of their current anchors", mPose, true);
        }
        a.SetProcess(true);
        a.SyncVisualFrame();
        await Frames(1);

        if (id == "Z_01")
        {
            // Damage thresholds: 270 -> 170 drops the arm (outerarm_lower/hand hidden; upper kept as UPPER2 stump).
            Bridge(rt).ApplyDamageToActor(s.Handle, 100, DamageKind.Normal);
            a.SyncVisualFrame(); await Frames(1);
            Check("Z_01 100 dmg: ArmDropped, lower/hand hidden, outerarm_upper still shown -> arm seaweed kept on the upper-arm stump",
                st.ArmDropped && !st.HeadDropped && body.HiddenTracks.Contains("Zombie_outerarm_lower") && body.HiddenTracks.Contains("Zombie_outerarm_hand") &&
                !body.HiddenTracks.Contains("Zombie_outerarm_upper") && a.PoolRiseParticleShown(1) && a.PoolRiseParticleShown(0) && a.PoolRiseParticleShown(2),
                "hidden=[" + string.Join(",", body.HiddenTracks.Where(t => t.StartsWith("Zombie_outerarm", StringComparison.OrdinalIgnoreCase))) + "]");
            await Capture("armdrop_" + id);
            CheckPixelMetric("Z_01 armdrop: still 3 seaweed systems painted near anchors", await MeasureWeedPixels(a, "armdrop_" + id), true);
            // 170 -> 70 drops the head: anim_head* render-group hidden -> the head seaweed stops drawing.
            Bridge(rt).ApplyDamageToActor(s.Handle, 100, DamageKind.Normal);
            a.SyncVisualFrame(); await Frames(1);
            Check("Z_01 next 100 dmg: HeadDropped, anim_head1 hidden -> head seaweed not drawn; outerarm_upper+duckytube still drawn",
                st.HeadDropped && body.HiddenTracks.Contains("anim_head1") && !a.PoolRiseParticleShown(0) && a.PoolRiseParticleShown(1) && a.PoolRiseParticleShown(2),
                "headDropped=" + st.HeadDropped + " shown=[" + a.PoolRiseParticleShown(0) + "," + a.PoolRiseParticleShown(1) + "," + a.PoolRiseParticleShown(2) + "]");
            await Capture("head_dropped_" + id);
            CheckPixelMetric("Z_01 head dropped: exactly the two remaining seaweeds paint near their anchors", await MeasureWeedPixels(a, "headdrop_" + id), true);
            // Lethal: pool death anim_waterdeath; arm weed follows the arm track animation; ducky weed follows the sinking ducky tube.
            Bridge(rt).ApplyDamageToActor(s.Handle, 900, DamageKind.Normal);
            a.SyncVisualFrame(); await Frames(1);
            Check("Z_01 lethal in pool: anim_waterdeath, HeadDropped; arm+ducky seaweed still bound, head one hidden",
                st.DeathStarted && st.DeathAnimation == "anim_waterdeath" && !a.PoolRiseParticleShown(0) && a.PoolRiseParticleShown(1) && a.PoolRiseParticleShown(2),
                "death=" + st.DeathAnimation + " shown=[" + a.PoolRiseParticleShown(0) + "," + a.PoolRiseParticleShown(1) + "," + a.PoolRiseParticleShown(2) + "] dticks=" + st.DeathAnimationTicks);
            var fd = body.CurrentAnimation?.Name + "@" + F(body.Cursor);
            await Capture("waterdeath_" + id);
            CheckPixelMetric("Z_01 anim_waterdeath frame0: arm+ducky weeds painted, all pixels near live anchors", await MeasureWeedPixels(a, "waterdeath_" + id), true);
        }
        else
        {
            // Helmet-only damage: helmet drops, anim_cone/bucket render group hidden -> helmet seaweed stops.
            ActorSimulation.ApplyDamage(st, 9999, DamageKind.Normal, Bridge(rt), DamageFlags.HelmetOnly);
            a.SyncVisualFrame(); await Frames(1);
            var helmetTrack = id == "Z_02" ? "anim_cone" : "anim_bucket";
            Check(id + " helmet depleted: HelmetHealth=0, " + helmetTrack + " hidden -> helmet seaweed hidden; head+arm+ducky: " + "outerarm_upper/duckytube still drawn, head1 track is hidden for cone/pail setup",
                st.HelmetHealth == 0 && body.HiddenTracks.Contains(helmetTrack) && !a.PoolRiseParticleShown(0) && a.PoolRiseParticleShown(1) && a.PoolRiseParticleShown(2),
                "helm=" + st.HelmetHealth + " hidden=" + body.HiddenTracks.Contains(helmetTrack) + " shown=[" + a.PoolRiseParticleShown(0) + "," + a.PoolRiseParticleShown(1) + "," + a.PoolRiseParticleShown(2) + "]");
            await Capture("helmetdrop_" + id);
            CheckPixelMetric(id + " helmet dropped: remaining 2 seaweeds paint near anchors", await MeasureWeedPixels(a, "helmetdrop_" + id), true);
            Bridge(rt).ApplyDamageToActor(s.Handle, 900, DamageKind.Normal);
            a.SyncVisualFrame(); await Frames(1);
            Check(id + " lethal in pool after helmet: anim_waterdeath; only arm+ducky seaweed remain drawn",
                st.DeathStarted && st.DeathAnimation == "anim_waterdeath" && !a.PoolRiseParticleShown(0) && a.PoolRiseParticleShown(1) && a.PoolRiseParticleShown(2),
                "death=" + st.DeathAnimation + " shown=[" + a.PoolRiseParticleShown(0) + "," + a.PoolRiseParticleShown(1) + "," + a.PoolRiseParticleShown(2) + "]");
            await Capture("waterdeath_" + id);
            CheckPixelMetric(id + " anim_waterdeath frame0: arm+ducky weeds painted near anchors", await MeasureWeedPixels(a, "waterdeath_" + id), true);
        }
        await ClearZombies(rt);
    }

    private async Task TestStatusAndExit(LevelRuntime rt)
    {
        await Settle(rt);
        FinishMower(rt, 2); FinishMower(rt, 3);
        var s = MakePoolRiser(rt, "Z_02", 560f, 2);
        if (s.Actor is null) { Check("status riser", false, "no actor"); return; }
        var a = s.Actor; var st = a.State; var body = a.Sprite!.Body!;
        for (var i = 0; i < 50; i++) rt.Step();
        await Frames(2);
        Check("status riser ready: InPool alt -40 anim_swim with 3 seaweed", st.InPool && MathF.Abs(st.Altitude + 40f) < 0.01f && a.PoolRiseParticles.Count == 3);

        st.ChilledTicks = 2000; a.SyncVisualFrame(); await Frames(1);
        var chillTint = body.Tint;
        Check("chilled riser: body Tint=(75,75,255), extra additive blue enabled; seaweed additive pass shares the same tint (not hidden)",
            MathF.Abs(chillTint.R - 75f / 255f) < 0.01f && MathF.Abs(chillTint.G - 75f / 255f) < 0.01f && MathF.Abs(chillTint.B - 1f) < 0.01f &&
            body.HasExtraAdditivePass && body.HasTrackParticleAdditivePass && a.PoolRiseParticles.Count == 3 && a.PoolRiseParticles.All(p => p.State.LiveParticleCount == 1),
            "tint=(" + F(chillTint.R) + "," + F(chillTint.G) + "," + F(chillTint.B) + ") extraAdd=" + body.HasExtraAdditivePass + " particleAdd=" + body.HasTrackParticleAdditivePass);
        await Capture("chilled_" + _tag);
        var mChill = await MeasureWeedPixels(a, "chilled_" + _tag);
        CheckPixelMetric("chilled: weeds still painted, all pixels within 48px of anchors", mChill, true);
        st.ChilledTicks = 0; a.SyncVisualFrame(); await Frames(1);
        Check("chill ended: tint white, additive off, 3 seaweed unchanged", body.Tint == Colors.White && !body.HasExtraAdditivePass && !body.HasTrackParticleAdditivePass && a.PoolRiseParticles.Count == 3);

        SetMind(st, true); a.SyncVisualFrame(); await Frames(1);
        var mindTint = body.Tint;
        var mirrored = a.Sprite.Scale.X < 0f;
        var anchorsOk = a.Sprite.Body!.TrackParticles.All(p => Near(StateCenter(p), a.Sprite.Body.GetTrackPointLocal(p.TrackName, p.Offset), 0.01f));
        Check("mind-controlled riser: mirrored Sprite (Scale.X<0), Tint=(128,64,192), additive enabled; local track anchors unchanged, 3 seaweed still attached",
            mirrored && MathF.Abs(mindTint.R - 128f / 255f) < 0.01f && MathF.Abs(mindTint.G - 64f / 255f) < 0.01f && MathF.Abs(mindTint.B - 192f / 255f) < 0.01f &&
            body.HasExtraAdditivePass && body.HasTrackParticleAdditivePass && anchorsOk && a.PoolRiseParticles.Count == 3,
            "mirror=" + mirrored + " tint=(" + F(mindTint.R) + "," + F(mindTint.G) + "," + F(mindTint.B) + ") extraAdd=" + body.HasExtraAdditivePass);
        await Capture("mindcontrolled_" + _tag);
        CheckPixelMetric("mindcontrolled mirror: weeds painted at the mirrored track anchors (all pixels within 48px)", await MeasureWeedPixels(a, "mindcontrolled_" + _tag), true);
        SetMind(st, false); a.SyncVisualFrame(); await Frames(1);
        Check("mind control ended: scale restored, tint white, still 3 seaweed", a.Sprite.Scale.X > 0f && body.Tint == Colors.White && a.PoolRiseParticles.Count == 3);

        // Ice trap (frozen): body cursor must stay fixed while bridge ticks continue; weeds stay drawn/tinted.
        st.IceTrapTicks = 300; a.SyncVisualFrame(); await Frames(1);
        var frozenCursor = body.Cursor;
        var frozenFrame = body.CurrentAnimation?.Name;
        var upd0 = a.PoolRiseParticles[0].State.Updates;
        for (var i = 0; i < 4; i++) rt.Step();
        await Frames(1); a.SyncVisualFrame();
        var frozenTint = body.Tint;
        Check("frozen riser: body cursor/clip held for 4 ticks, Tint=(75,75,255), additive enabled, 3 seaweed still attached and stepping (attachment Update still runs)",
            MathF.Abs(body.Cursor - frozenCursor) < 0.001f && body.CurrentAnimation?.Name == frozenFrame && MathF.Abs(frozenTint.B - 1f) < 0.01f &&
            MathF.Abs(frozenTint.R - 75f / 255f) < 0.01f && body.HasExtraAdditivePass && a.PoolRiseParticles.Count == 3 &&
            a.PoolRiseParticles[0].State.Updates == upd0 + 4,
            "cursor=" + F(frozenCursor) + "->" + F(body.Cursor) + " tint=(" + F(frozenTint.R) + "," + F(frozenTint.G) + "," + F(frozenTint.B) + ") upd=" + upd0 + "->" + a.PoolRiseParticles[0].State.Updates);
        await Capture("frozen_" + _tag);
        CheckPixelMetric("frozen in pool: non-ice-overlay path still paints seaweed near anchors", await MeasureWeedPixels(a, "frozen_" + _tag), true);
        st.IceTrapTicks = 0; a.SyncVisualFrame(); await Frames(1);
        Check("frozen ended: tint white, additive off, 3 seaweed intact", body.Tint == Colors.White && !body.HasExtraAdditivePass && a.PoolRiseParticles.Count == 3);

        // Exit pool: source never hides attachments; anim_walk on land still has ducky cel so all 3 follow their tracks.
        a.WorldX = -20f;
        rt.Step(); await Frames(1);
        Check("pool exit start: CheckForPool sets OutOfPool, anim_walk/walk2, InPool still true; 3 seaweed still attached",
            st.PoolHeight == PoolHeight.OutOfPool && st.InPool && body.CurrentAnimation?.Name is "anim_walk" or "anim_walk2" && a.PoolRiseParticles.Count == 3,
            "height=" + st.PoolHeight + " inPool=" + st.InPool + " anim=" + body.CurrentAnimation?.Name);
        var g = 0; while (st.InPool && g++ < 100) rt.Step();
        await Frames(1); a.SyncVisualFrame(); await Frames(1);
        Check("pool exit done: InPool false, alt 0, anim_walk/walk2; source never removes seaweed -> 3 still attached",
            !st.InPool && MathF.Abs(st.Altitude) < 0.01f && body.CurrentAnimation?.Name is "anim_walk" or "anim_walk2" && a.PoolRiseParticles.Count == 3 && a.PoolRiseParticles.All(p => p.State.LiveParticleCount == 1),
            "inPool=" + st.InPool + " alt=" + F(st.Altitude) + " anim=" + body.CurrentAnimation?.Name);
        // Ground shadow after leaving water: still exactly the source DrawShadow item (unchanged
        // formula, no seaweed shadow/duplication).
        var shadowLayer = Fld<GroundShadowLayer>(Bridge(rt), "_groundShadows");
        var itemsNow = shadowLayer.Source!().Where(it => it.Kind == GroundShadowKind.Zombie && it.Row == 2).ToList();
        var shadowSpec = st.Definition.Shadow;
        var expectedShadowX = st.Definition.GroundShadowWorldX(st.X, st.MindControlled);
        var expectedShadowY = st.Y + st.Definition.VisualRootOffsetY + (shadowSpec?.OffsetY ?? 0f) - st.Altitude;
        Check("after pool exit on land: exactly one ground shadow item at the unchanged source DrawShadow parameter; no ActorShadow child on Sprite/Body",
            itemsNow.Count == 1 && shadowSpec is not null && MathF.Abs(itemsNow[0].X - expectedShadowX) < 0.05f && MathF.Abs(itemsNow[0].Y - expectedShadowY) < 0.05f &&
            a.Sprite!.GetChildren().OfType<ActorShadow>().Count() == 0 && body.GetChildren().OfType<ActorShadow>().Count() == 0,
            "items=" + itemsNow.Count + " got=" + (itemsNow.Count > 0 ? "(" + F(itemsNow[0].X) + "," + F(itemsNow[0].Y) + ")" : "") + " expected=(" + F(expectedShadowX) + "," + F(expectedShadowY) + ")");
        await Capture("exit_pool_walk_" + _tag);
        CheckPixelMetric("after pool exit on land: 3 seaweeds painted, all pixels within 48px of live anchors", await MeasureWeedPixels(a, "exit_pool_walk_" + _tag), true);
        await ClearZombies(rt);
    }

    private async Task TestNonRiseAndIceCancel(LevelRuntime rt)
    {
        await Settle(rt);
        // Ordinary pool-row spawns (never went through BeginPoolGraveRise): no seaweed at all.
        var normal = new List<ZombieActor>();
        foreach (var (id, x, row) in new[] { ("Z_01", 500f, 2), ("Z_02", 570f, 2), ("Z_03", 500f, 3) })
        {
            var s = SpawnZ(rt, id, x, row);
            if (s.Actor is not null) { normal.Add(s.Actor); s.Actor.SyncVisualFrame(); }
        }
        await Frames(1);
        Check("non-rise ordinary pool spawns Z_01/02/03: PoolRiseParticlesCreated=false, TrackParticles.Count=0, not armed",
            normal.Count == 3 && normal.All(a => !a.State.PoolRiseAppearanceArmed && !a.PoolRiseParticlesCreated && a.Sprite!.Body!.TrackParticles.Count == 0),
            string.Join(";", normal.Select(a => a.State.ActorId.Value + ":armed=" + a.State.PoolRiseAppearanceArmed + ",created=" + a.PoolRiseParticlesCreated + ",n=" + a.Sprite?.Body?.TrackParticles.Count)));
        for (var i = 0; i < 60; i++) rt.Step();
        await Frames(2);
        Check("non-rise pool zombies after 60 ticks (anim_swim): still zero seaweed systems, no level/actor special case",
            normal.All(a => !a.PoolRiseParticlesCreated && a.Sprite!.Body!.TrackParticles.Count == 0 && a.State.InPool),
            string.Join(";", normal.Select(a => a.State.ActorId.Value + ":anim=" + a.Sprite?.Body?.CurrentAnimation?.Name + ",n=" + a.Sprite?.Body?.TrackParticles.Count)));
        await Capture("nonrise_pool_" + _tag);
        await ClearZombies(rt);

        // Ice-shroom board counter cancels SpawnZombiesFromPool before any actor is created.
        await Settle(rt);
        var beforeTotal = rt.PoolRiseSpawnedTotal;
        var beforeActors = Bridge(rt).OnBoardZombieCount;
        typeof(LevelRuntime).GetMethod("RequestBoardIceTrap", Flags)!.Invoke(rt, new object[] { 300 });
        SetFld(rt, "_riseFromGraveCounter", 6);
        var g = 0; while (!rt.PoolRiseCancelledByIce && g++ < 80) rt.Step();
        await Frames(2);
        var afterActors = Bridge(rt).OnBoardZombieCount;
        var anyArmed = false;
        foreach (var snap in ((IActorCombatBridge)Bridge(rt)).SnapshotActors())
            if (NodeFor(rt, snap.Handle) is ZombieActor za && (za.State.PoolRiseAppearanceArmed || za.PoolRiseParticlesCreated || za.Sprite!.Body!.TrackParticles.Count > 0)) anyArmed = true;
        Check("ice cancels pool rise: PoolRiseCancelledByIce=true, spawned total unchanged, no new actor, zero armed/seaweed anywhere",
            rt.PoolRiseCancelledByIce && rt.PoolRiseSpawnedTotal == beforeTotal && afterActors == beforeActors && !anyArmed,
            "cancelled=" + rt.PoolRiseCancelledByIce + " total=" + rt.PoolRiseSpawnedTotal + "/" + beforeTotal + " actors=" + beforeActors + "->" + afterActors + " boardIce=" + rt.IceTrapCounter + " anyArmed=" + anyArmed);
        await Capture("ice_cancelled_" + _tag);
        var g2 = 0; while (rt.IceTrapCounter > 0 && g2++ < 500) rt.Step();
        for (var i = 0; i < 120; i++) rt.Step();
        await Frames(2);
        Check("after ice expires no delayed pool risers / seaweed appear (cancel is final; SpawnZombiesFromPool returns before creating anything)",
            rt.PoolRiseSpawnedTotal == beforeTotal && Bridge(rt).OnBoardZombieCount == beforeActors && !anyArmed,
            "total=" + rt.PoolRiseSpawnedTotal + " actors=" + Bridge(rt).OnBoardZombieCount + " ice=" + rt.IceTrapCounter);
        await ClearZombies(rt);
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
            var plan0 = LevelInterpreter.Interpret(level.Definition, data)!;
            GD.Print($"R123 CORAL META level={_level} terrain={plan0.Terrain} PoolRiseCount={plan0.PoolRiseCount} tag={_tag} screen={DisplayServer.WindowGetSize()}");
            CheckDataContract(catalog);

            (scene, var rt) = await OpenBattle(level);
            if (rt is null) { Check("LevelScene battle opened " + _level, false, "runtime null"); return; }
            Check("battle reached " + _level + ": terrain Pool, rows 6, Plan.PoolRiseCount=" + plan0.PoolRiseCount,
                rt.Phase == LevelPhase.Battle && rt.Plan.Terrain == TerrainKind.Pool && rt.Layout.Rows == 6 && rt.Plan.PoolRiseCount == plan0.PoolRiseCount);
            var killGuard = 0; while (rt.MowerPhaseFor(Math.Min(1, rt.Layout.Rows - 1)) != MowerPhase.Idle && killGuard++ < 3000) rt.Step();
            await ClearZombies(rt);
            FreezeWaves(rt);
            Log($"battle tick={rt.Tick} actors={Bridge(rt).OnBoardZombieCount}");

            await TestRealPoolRise(rt);
            await TestControlledType(rt, "Z_01", 500f, 2);
            await TestControlledType(rt, "Z_02", 560f, 2);
            await TestControlledType(rt, "Z_03", 500f, 3);
            await TestStatusAndExit(rt);
            await TestNonRiseAndIceCancel(rt);

            // Re-run a real pool rise after the ice test to prove the same run can still produce coral risers.
            rt.RequestBoardIceTrap(0);
            var bt = rt.PoolRiseSpawnedTotal;
            SetFld(rt, "_riseFromGraveCounter", 6);
            var gg = 0; while (rt.PoolRiseSpawnedTotal <= bt && gg++ < 80) rt.Step();
            await Frames(2);
            Check("after ice expiry a fresh final-wave pool rise still creates new coral risers with 3 seaweed each",
                rt.PoolRiseSpawnedTotal == bt + rt.Plan.PoolRiseCount && rt.PoolRiseSpawnedHandles.Skip(bt).All(hh => (NodeFor(rt, hh) as ZombieActor)?.PoolRiseParticles.Count == 3),
                "total=" + rt.PoolRiseSpawnedTotal + "/" + bt + "+" + rt.Plan.PoolRiseCount);
            await Capture("real_rise_after_ice_" + _tag);
            await ClearZombies(rt);
            Log($"END level={_level} tag={_tag} phase={rt.Phase} tick={rt.Tick} active={Bridge(rt).OnBoardZombieCount}");
        }
        catch (Exception ex)
        {
            Check("probe exception", false, ex.ToString().Replace("\n", " | "));
        }
        finally
        {
            GD.Print($"R123 CORAL SUMMARY level={_level} tag={_tag} pass={_passed} fail={_failed}");
            await Frames(2);
            GetTree().Quit(_failed == 0 ? 0 : 2);
        }
    }
}
