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
/// r118: real-window probe for the plant-projectile despawn bound. Boots the shipped
/// LevelScene.tscn as 3-8 (pool, 24-card chooser pool) with the real embedded data and
/// asks ConfirmChooser for all the shooters used below, reaches real Battle, plants real
/// shooters, spawns pinned Z_01 targets via SpawnZombieAtForTest, and drives the real
/// LevelRuntime.Step() 100 Hz tick one at a time. Records every boundary tick, captures
/// window frames at the milestone ticks and measures the projectile layer's actual pixels
/// (layer visible vs hidden framebuffer diff) to prove the cull happens after the whole
/// visual has left the real screen.
///
/// Works on the pre-fix baseline too: the new runtime properties are read by reflection and
/// fall back to the legacy hard 800 contract when absent (--expect=legacy).
/// </summary>
public partial class R118ProjectileBoundsProbe : Node2D
{
    private const BindingFlags F = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;
    private const float LegacyRight = 800f;
    private const float WideMargin = 50f;
    private static readonly string[] Picks =
    {
        "PEASHOOTER", "SNOW_PEA", "PUFF_SHROOM", "SCAREDY_SHROOM", "THREEPEATER", "TORCHWOOD", "FUME_SHROOM",
    };
    private static readonly string[] PicksNight =
    {
        "PEASHOOTER", "SNOW_PEA", "PUFF_SHROOM", "SCAREDY_SHROOM", "FUME_SHROOM", "SUN_SHROOM",
    };

    private string _out = "out/default";
    private string _tag = "run";
    private string _expect = "new";
    private bool _shots = true;
    private bool _bbox = true;
    private string _only = "";
    private int _checks;
    private int _failures;
    private GameData _data = null!;
    private readonly List<string> _measureItems = new();

    private static string N(float v) => v.ToString("F3", CultureInfo.InvariantCulture);
    private void Log(string s) => GD.Print("R118 INFO " + s);
    private void Measure(string s) { _measureItems.Add(s); GD.Print("R118 INFO MEASURE " + s); }

    private void Check(string name, bool ok, string detail = "")
    {
        _checks++;
        if (!ok) _failures++;
        var line = "R118 " + (ok ? "PASS " : "FAIL ") + name + (detail.Length > 0 ? " | " + detail : "");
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
            else if (a.StartsWith("--only=", StringComparison.Ordinal)) _only = a[7..];
            else if (a == "--shots=0") _shots = false;
            else if (a == "--bbox=0") _bbox = false;
        }
        if (!Path.IsPathRooted(_out)) _out = Path.Combine(ProjectSettings.GlobalizePath("res://"), _out);
        Directory.CreateDirectory(_out);
        _data = GameDataLoader.LoadEmbedded();
        _ = RunAsync();
    }

    // ------------------------------------------------------------------ reflection helpers

    private static T? Field<T>(object o, string n) where T : class =>
        o.GetType().GetField(n, F)?.GetValue(o) as T;

    private static void SetField(object o, string n, object? v) =>
        (o.GetType().GetField(n, F) ?? throw new Exception("missing field " + n)).SetValue(o, v);

    private static float? RuntimeFloatProp(LevelRuntime rt, string name)
    {
        var p = typeof(LevelRuntime).GetProperty(name, F);
        if (p == null) return null;
        return Convert.ToSingle(p.GetValue(rt), CultureInfo.InvariantCulture);
    }

    private static float? RuntimeWindowSide(LevelRuntime rt, string side)
    {
        var p = typeof(LevelRuntime).GetProperty("ProjectileWindow", F);
        if (p == null) return null;
        var boxed = p.GetValue(rt);
        if (boxed == null) return null;
        return Convert.ToSingle(boxed.GetType().GetProperty(side)!.GetValue(boxed), CultureInfo.InvariantCulture);
    }

    private static bool IsHeadless => DisplayServer.GetName().Equals("headless", StringComparison.OrdinalIgnoreCase);

    private async Task Frames(int n = 1)
    {
        for (var i = 0; i < n; i++)
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    // ------------------------------------------------------------------ profile / boot

    private string Profile(string name, int levelOrdinal)
    {
        var unlocks = _data.Plants.Select(p => p.Id).Append("SHOVEL").Distinct().ToList();
        var payload = new Dictionary<string, object?>
        {
            ["Name"] = "R118ProjectileBoundsProbe", ["Language"] = "en", ["Level"] = levelOrdinal,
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
        public LevelProjectileLayer ProjectileLayer = null!;
        public bool Wide;
        public Vector2 Visible;
        public Vector2 RootPos;
        public Rect2 Span;
        public float EntityRootX;
        public float VisibleWorldLeft;
        public float VisibleWorldRight;
        public float Scale;
        public float WindowLeft = float.NaN;
        public float WindowRight = float.NaN;
    }

    private Rig BuildRig(LevelScene level, LevelRuntime rt)
    {
        var visible = level.GetViewport().GetVisibleRect().Size;
        var span = WidescreenLayout.VisibleSpanInContent(visible);
        var entityRoot = Field<Node2D>(level, "_entityRoot") ?? throw new Exception("missing _entityRoot");
        var layer = Field<LevelProjectileLayer>(level, "_projectileLayer") ?? throw new Exception("missing _projectileLayer");
        var shift = entityRoot.Position.X;
        var windowRight = RuntimeFloatProp(rt, "ProjectileVisibleWorldRight");
        var windowLeft = RuntimeFloatProp(rt, "ProjectileVisibleWorldLeft");
        return new Rig
        {
            Level = level, Runtime = rt, EntityRoot = entityRoot, ProjectileLayer = layer,
            Wide = visible.X > 801f, Visible = visible, RootPos = level.Position, Span = span,
            EntityRootX = shift, VisibleWorldLeft = span.Position.X - shift, VisibleWorldRight = span.End.X - shift,
            Scale = GetWindow().Size.X / visible.X,
            // baseline has no ProjectileWindow property: it still runs the hard 800 contract
            WindowLeft = RuntimeWindowSide(rt, "Left") ?? (windowLeft ?? 0f),
            WindowRight = RuntimeWindowSide(rt, "Right") ?? (windowRight ?? LegacyRight),
        };
    }

    private float ExpectedRight(Rig rig) =>
        _expect == "legacy" ? LegacyRight : (rig.Wide ? rig.VisibleWorldRight + WideMargin : LegacyRight);

    private float ExpectedLeft(Rig rig) =>
        _expect == "legacy" ? 0f : (rig.Wide ? rig.VisibleWorldLeft : 0f);

    private async Task<Rig> Boot(string name, string levelId = "3-8", int levelOrdinal = 28, string[]? picks = null)
    {
        picks ??= levelId == "3-8" ? Picks : PicksNight;
        OS.SetEnvironment("PVZ_PROFILE_PATH", Profile(name, levelOrdinal));
        Engine.TimeScale = 0;
        GetTree().Paused = false;
        var packed = GD.Load<PackedScene>("res://src/Scenes/LevelScene.tscn") ?? throw new Exception("missing LevelScene.tscn");
        var level = packed.Instantiate<LevelScene>();
        typeof(LevelScene).GetField("_levelId", F)!.SetValue(level, levelId);
        AddChild(level);
        await Frames(3);
        var rt = Field<LevelRuntime>(level, "_runtime") ?? throw new Exception("runtime missing");
        if (rt.Phase == LevelPhase.Intro) rt.SeekTo(rt.BattleStartTick);
        var confirmed = false;
        var guard = 0;
        while (rt.Phase != LevelPhase.Battle && guard++ < 50000)
        {
            if (rt.Phase == LevelPhase.Chooser && !confirmed)
            {
                rt.ConfirmChooser(picks);
                confirmed = true;
            }
            rt.Step();
        }
        if (rt.Phase != LevelPhase.Battle)
            throw new Exception($"{levelId} {name} did not reach Battle phase={rt.Phase}");
        // exactly the r113 / r64 probe wave freeze: keep the real wave scheduler booted but idle.
        SetField(rt, "_waveCountdown", 10_000_000);
        SetField(rt, "_zombieHealthToNextWave", -1);
        SetField(rt, "_hugeWaveCountdown", 0);
        SetField(rt, "_battleSun", 9999);
        await Frames(2);
        var rig = BuildRig(level, rt);
        Log($"BOOT name={name} level={rt.Definition.Id} phase={rt.Phase} tick={rt.Tick} battleTick={rt.BattleTick} " +
            $"terrain={rt.Plan.Terrain} rows={rt.Plan.Rows} cards=[{string.Join(",", rt.BattleCards.Select(c => c.SeedId))}] " +
            $"visible={N(rig.Visible.X)}x{N(rig.Visible.Y)} window={GetWindow().Size.X}x{GetWindow().Size.Y} scale={rig.Scale:F4} " +
            $"root=({N(rig.RootPos.X)},{N(rig.RootPos.Y)}) span=[{N(rig.Span.Position.X)},{N(rig.Span.End.X)}] entityRootX={N(rig.EntityRootX)} " +
            $"visibleWorld=[{N(rig.VisibleWorldLeft)},{N(rig.VisibleWorldRight)}] windowLeft={N(rig.WindowLeft)} windowRight={N(rig.WindowRight)} " +
            $"camera={N(rt.CameraX)} shift={N(rt.BoardShiftX)} clip={level.ClipContents} wide={rig.Wide}");
        return rig;
    }

    private static int Slot(LevelRuntime rt, string seedId)
    {
        for (var i = 0; i < rt.BattleCards.Count; i++)
            if (string.Equals(rt.BattleCards[i].SeedId, seedId, StringComparison.OrdinalIgnoreCase)) return i;
        return -1;
    }

    // ------------------------------------------------------------------ view assertions

    private void CheckView(Rig rig, string tag)
    {
        var level = rig.Level;
        var rt = rig.Runtime;
        var window = GetWindow().Size;
        if (rig.Wide)
        {
            Check($"{tag}: 16:9 real viewport: visible logical >800 wide, 800x600 content root centered, unclipped",
                rig.Visible.X > 800.5f && Mathf.Abs(rig.RootPos.X - (rig.Visible.X - 800f) * 0.5f) < 0.01f &&
                Mathf.Abs(rig.RootPos.Y) < 0.01f && !level.ClipContents,
                $"visible={N(rig.Visible.X)}x{N(rig.Visible.Y)} rootX={N(rig.RootPos.X)} clip={level.ClipContents}");
            Check($"{tag}: 16:9 window is real 1280x720 or 1920x1080 and physical/logical scale matches both axes",
                ((window.X == 1280 && window.Y == 720) || (window.X == 1920 && window.Y == 1080)) &&
                Mathf.Abs(rig.Scale - window.X / rig.Visible.X) < 0.0001f &&
                Mathf.Abs(rig.Scale - window.Y / rig.Visible.Y) < 0.002f,
                $"window={window.X}x{window.Y} visible={N(rig.Visible.X)}x{N(rig.Visible.Y)} scale={rig.Scale:F4}");
            Check($"{tag}: visible content span maps its right edge to the real logical screen width (world right 933 at 1066)",
                Mathf.Abs(rig.Span.Position.X + rig.RootPos.X) < 0.01f &&
                Mathf.Abs(rig.Span.End.X + rig.RootPos.X - rig.Visible.X) < 0.01f,
                $"span=[{N(rig.Span.Position.X)},{N(rig.Span.End.X)}] visibleWidth={N(rig.Visible.X)} rootX={N(rig.RootPos.X)}");
        }
        else
        {
            Check($"{tag}: 4:3 real viewport: visible 800x600, root at (0,0), clipped",
                Mathf.Abs(rig.Visible.X - 800f) < 0.05f && Mathf.Abs(rig.Visible.Y - 600f) < 0.05f &&
                Mathf.Abs(rig.RootPos.X) < 0.05f && level.ClipContents,
                $"visible={N(rig.Visible.X)}x{N(rig.Visible.Y)} rootX={N(rig.RootPos.X)} clip={level.ClipContents}");
        }
        Check($"{tag}: battle camera / board shift / entity-root X settled at 0",
            Mathf.Abs(rig.EntityRootX) < 0.001f && Mathf.Abs(rt.CameraX) < 0.001f && Mathf.Abs(rt.BoardShiftX) < 0.001f,
            $"entityRootX={N(rig.EntityRootX)} camera={N(rt.CameraX)} shift={N(rt.BoardShiftX)}");

        var expectedRight = ExpectedRight(rig);
        var expectedLeft = ExpectedLeft(rig);
        if (_expect == "legacy")
        {
            Check($"{tag}: pre-fix contract: no ProjectileWindow sync, effective bound is the hard 800",
                rt.GetType().GetProperty("ProjectileWindow", F) == null && Mathf.Abs(rig.WindowRight - LegacyRight) < 0.01f,
                $"windowProp={() => (rt.GetType().GetProperty("ProjectileWindow", F) != null)} windowRight={N(rig.WindowRight)} expected={N(expectedRight)}");
        }
        else if (rig.Wide)
        {
            Check($"{tag}: runtime projectile window == real visible world span with +50 right margin (16:9: [-133,983])",
                Mathf.Abs(rig.WindowRight - expectedRight) < 0.01f && Mathf.Abs(rig.WindowLeft - expectedLeft) < 0.01f &&
                Mathf.Abs(rig.WindowRight - 983f) < 0.01f && Mathf.Abs(rig.WindowLeft + 133f) < 0.01f,
                $"window=[{N(rig.WindowLeft)},{N(rig.WindowRight)}] expected=[{N(expectedLeft)},{N(expectedRight)}] visibleWorld=[{N(rig.VisibleWorldLeft)},{N(rig.VisibleWorldRight)}]");
            Check($"{tag}: same synced visible right as r113 bowling; bowling wide boundary still visibleRight+50 = 983",
                Mathf.Abs((RuntimeFloatProp(rt, "BowlingVisibleWorldRight") ?? float.NaN) - rig.VisibleWorldRight) < 0.01f &&
                Mathf.Abs((RuntimeFloatProp(rt, "BowlingDespawnRight") ?? float.NaN) - 983f) < 0.01f,
                $"bowlingVisibleRight={N(RuntimeFloatProp(rt, "BowlingVisibleWorldRight") ?? float.NaN)} bowlingDespawnRight={N(RuntimeFloatProp(rt, "BowlingDespawnRight") ?? float.NaN)}");
        }
        else
        {
            Check($"{tag}: 4:3 keeps the original window (0,800) exactly",
                Mathf.Abs(rig.WindowRight - LegacyRight) < 0.001f && Mathf.Abs(rig.WindowLeft) < 0.001f &&
                Mathf.Abs(rig.WindowRight - expectedRight) < 0.001f,
                $"window=[{N(rig.WindowLeft)},{N(rig.WindowRight)}] expected=[0,800]");
        }
    }

    // ------------------------------------------------------------------ capture / pixel measurement

    private async Task<Image?> Grab()
    {
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        var im = GetViewport().GetTexture()?.GetImage();
        if (im == null) return null;
        if (im.GetFormat() != Image.Format.Rgba8) im.Convert(Image.Format.Rgba8);
        return im;
    }

    private async Task<string> Capture(string file, string note)
    {
        if (!_shots) return "";
        if (IsHeadless) { Log("SHOT_SKIPPED_HEADLESS " + file); return ""; }
        var im = await Grab();
        if (im == null) { Check("capture " + file, false, "GetImage returned null"); return ""; }
        var path = Path.Combine(_out, file);
        var err = im.SavePng(path);
        if (err != Error.Ok) { Check("capture " + file, false, "SavePng error " + err); return ""; }
        return path;
    }

    private readonly Dictionary<string, object?> _pixelRows = new();

    /// <summary>Hide the projectile cel layer (+ the FirePea reanim players, which are the
    /// whole FIRE_PEA visual) for two frames and diff the window pixels against the visible
    /// frame. Returns the physical-pixel bbox of what that layer actually paints on screen.</summary>
    private async Task<(int Count, float LogLeft, float LogTop, float LogRight, float LogBottom)?> MeasureProjectilePixels(
        Rig rig, string key, bool includeFirePeaNodes, int[]? onlyIds = null)
    {
        if (IsHeadless || !_bbox) return null;
        var oldSource = rig.ProjectileLayer.Source;
        if (onlyIds != null)
        {
            // isolate the tracked shot: several bullets of the same shooter can be in flight
            var filter = new HashSet<int>(onlyIds);
            var leaders = rig.Runtime.Projectiles.Where(p => filter.Contains(p.Id)).ToList();
            rig.ProjectileLayer.Source = () => leaders;
            rig.ProjectileLayer.QueueRedraw();
            await Frames(2);
        }
        var on = await Grab();
        if (on == null) { rig.ProjectileLayer.Source = oldSource; return null; }
        var was = rig.ProjectileLayer.Visible;
        rig.ProjectileLayer.Visible = false;
        var fireNodes = new List<ReanimPlayer>();
        if (includeFirePeaNodes)
        {
            foreach (var p in rig.Level.FindChildren("FirePeaProjectile_*", "", true, false).OfType<ReanimPlayer>())
            {
                if (onlyIds != null && !onlyIds.Any(id => p.Name == "FirePeaProjectile_" + id)) continue;
                fireNodes.Add(p);
                p.Visible = false;
            }
        }
        await Frames(2);
        var off = await Grab();
        rig.ProjectileLayer.Visible = was;
        foreach (var p in fireNodes) p.Visible = true;
        if (onlyIds != null) { rig.ProjectileLayer.Source = oldSource; rig.ProjectileLayer.QueueRedraw(); }
        await Frames(2);
        if (off == null) return null;
        var w = on.GetWidth(); var h = on.GetHeight();
        if (off.GetWidth() != w || off.GetHeight() != h) return null;
        var a = on.GetData(); var b = off.GetData();
        int minX = w, minY = h, maxX = -1, maxY = -1, count = 0;
        for (var y = 0; y < h; y++)
        {
            var row = y * w * 4;
            for (var x = 0; x < w; x++)
            {
                var i = row + x * 4;
                var d = Math.Abs(a[i] - b[i]) + Math.Abs(a[i + 1] - b[i + 1]) + Math.Abs(a[i + 2] - b[i + 2]) + Math.Abs(a[i + 3] - b[i + 3]);
                if (d < 24) continue;
                count++;
                if (x < minX) minX = x; if (x > maxX) maxX = x; if (y < minY) minY = y; if (y > maxY) maxY = y;
            }
        }
        float left = float.NaN, top = float.NaN, right = float.NaN, bottom = float.NaN;
        if (count > 0)
        {
            var s = rig.Scale;
            left = minX / s; right = (maxX + 1) / s; top = minY / s; bottom = (maxY + 1) / s;
        }
        Log($"PIXELS tag={_tag} key={key} pixels={count} fireNodes={fireNodes.Count} " +
            $"logical=[{N(left)},{N(top)}..{N(right)},{N(bottom)}] visibleWidth={N(rig.Visible.X)}");
        var rowObj = new Dictionary<string, object?>
        {
            ["tag"] = _tag, ["key"] = key, ["pixels"] = count, ["fireNodes"] = fireNodes.Count,
            ["left"] = float.IsNaN(left) ? null : (object)Math.Round(left, 3), ["top"] = float.IsNaN(top) ? null : (object)Math.Round(top, 3),
            ["right"] = float.IsNaN(right) ? null : (object)Math.Round(right, 3), ["bottom"] = float.IsNaN(bottom) ? null : (object)Math.Round(bottom, 3),
            ["visibleWidth"] = rig.Visible.X, ["window"] = $"{GetWindow().Size.X}x{GetWindow().Size.Y}",
        };
        _pixelRows[key] = rowObj;
        return (count, left, top, right, bottom);
    }

    // ------------------------------------------------------------------ target helpers

    private sealed class PinnedTarget
    {
        public int Handle;
        public ActorInstance State = null!;
        public float X;
        public int Row;
    }

    private PinnedTarget SpawnPinned(Rig rig, string actorId, float x, int row)
    {
        var rt = rig.Runtime;
        var bridge = (ActorSceneBridge)rt.Bridge;
        if (!rt.SpawnZombieAtForTest(actorId, x, row)) throw new Exception("SpawnZombieAtForTest failed");
        ActorSnapshot? found = null;
        foreach (var s in bridge.SnapshotActors())
        {
            if (!s.IsZombie || !s.IsAlive || s.ActorId != actorId || s.Row != row) continue;
            if (found == null || s.Handle > found.Value.Handle) found = s;
        }
        if (found == null) throw new Exception("spawned zombie missing");
        var state = bridge.TryGetActorState(found.Value.Handle) ?? throw new Exception("zombie state missing");
        state.Speed = 0f; state.X = x;
        return new PinnedTarget { Handle = found.Value.Handle, State = state, X = x, Row = row };
    }

    private static void Pin(PinnedTarget z)
    {
        z.State.Speed = 0f;
        z.State.X = z.X;
    }

    private static void KillZombie(Rig rig, PinnedTarget z)
    {
        ((IActorCombatBridge)rig.Runtime.Bridge).KillActorWithLoot(z.Handle);
    }

    private static void ClearProjectiles(Rig rig)
    {
        var p = typeof(LevelRuntime).GetField("_projectiles", F)?.GetValue(rig.Runtime) as IList;
        p?.Clear();
        var t = typeof(LevelRuntime).GetField("_projectileTrails", F)?.GetValue(rig.Runtime) as IList;
        t?.Clear();
    }

    private List<BattleProjectile> NewProjectiles(Rig rig, HashSet<int> known)
    {
        return rig.Runtime.Projectiles.Where(p => !known.Contains(p.Id)).ToList();
    }

    private async Task<List<BattleProjectile>> StepUntilNewProjectiles(Rig rig, int row, int count, int maxSteps = 6000, PinnedTarget? pin = null)
    {
        var rt = rig.Runtime;
        var known = new HashSet<int>(rt.Projectiles.Select(p => p.Id));
        for (var i = 0; i < maxSteps; i++)
        {
            rt.Step();
            if (pin != null) Pin(pin);
            var fresh = rt.Projectiles.Where(p => !known.Contains(p.Id) && p.Row == row).ToList();
            if (fresh.Count >= count) return fresh;
        }
        return new List<BattleProjectile>();
    }

    // ------------------------------------------------------------------ boundary walk

    private sealed class WalkOutcome
    {
        public List<int> Ids = new();
        public List<string> Classes = new();
        public List<string> ProjectileIds = new();
        public float LaunchX;
        public int LaunchBattleTick;
        public float LastAliveX = float.NaN;
        public int LastAliveBattleTick = -1;
        public int LastAliveAge = -1;
        public float RemovedX = float.NaN;
        public int RemovedBattleTick = -1;
        public int RemovedStep = -1;
        public int StepCount;
        public float MaxStep;
        public int AwaitDrift;
        public int FirstOver800Tick = -1;
        public float FirstOver800X = float.NaN;
        public int ExitBeginTick = -1;
        public float ExitBeginX = float.NaN;
        public int FullyGoneTick = -1;
        public float FullyGoneX = float.NaN;
        public string TraceHash = "";
        public float Boundary;
        public bool PartialRemoval;
        public int PartialRemovalTick = -1;
        public List<int> PartialAliveAtRemoval = new();
        // pixel measurements at the milestones (null when not measured / headless)
        public int? Over800Pixels; public float? Over800Right;
        public int? ExitBeginPixels;
        public int? FullyGonePixels;
        public int? LastAlivePixels; public float? LastAliveLeft; public float? LastAliveRight;
        public bool? RemovedEqualsLastAlivePix;
    }

    private async Task<WalkOutcome> WalkRight(Rig rig, List<BattleProjectile> shots, string prefix,
        float visLeftRel, float visRightRel, Action? afterStep = null)
    {
        var rt = rig.Runtime;
        var o = new WalkOutcome { LaunchX = shots[0].X, LaunchBattleTick = rt.BattleTick, Boundary = ExpectedRight(rig) };
        foreach (var s in shots) { o.Ids.Add(s.Id); o.Classes.Add(s.GetType().Name); o.ProjectileIds.Add(s.ProjectileId); }
        var idSet = new HashSet<int>(o.Ids);
        var wide = rig.Wide;
        var vr = rig.VisibleWorldRight;
        var boundary = o.Boundary;
        var trace = 2166136261u;
        var prevX = shots[0].X;
        var done = new HashSet<string>();
        var leader = shots[0];

        async Task<bool> Snap(string key, float x, bool fire)
        {
            var bt = rt.BattleTick;
            await Frames(2);
            if (rt.BattleTick != bt) o.AwaitDrift++;
            var file = $"{_tag}_{prefix}_{key}_bt{bt}_x{x:F2}.png";
            await Capture(file, $"{prefix} {key} x={N(x)} bt={bt}");
            if (_bbox && !IsHeadless)
            {
                var m = await MeasureProjectilePixels(rig, $"{_tag}_{prefix}_{key}", fire, o.Ids.ToArray());
                if (m is { } mm)
                {
                    Log($"MEASURE {prefix} {key} bt={bt} x={N(x)} pixels={mm.Count} logical=[{N(mm.LogLeft)},{N(mm.LogTop)}..{N(mm.LogRight)},{N(mm.LogBottom)}]");
                    return true;
                }
            }
            return false;
        }

        for (var step = 0; step < 5000; step++)
        {
            rt.Step();
            afterStep?.Invoke();
            var live = rt.Projectiles.Where(p => idSet.Contains(p.Id)).ToList();
            var x = leader.X;
            if (live.Count == 0)
            {
                o.RemovedStep = step; o.RemovedX = x; o.RemovedBattleTick = rt.BattleTick; break;
            }
            if (live.Count != shots.Count && !o.PartialRemoval)
            {
                o.PartialRemoval = true; o.PartialRemovalTick = rt.BattleTick;
                o.PartialAliveAtRemoval = live.Select(p => p.Id).ToList();
            }
            var d = x - prevX; if (d > o.MaxStep) o.MaxStep = d; prevX = x;
            o.LastAliveX = x; o.LastAliveBattleTick = rt.BattleTick; o.LastAliveAge = leader.AgeTicks;
            o.StepCount = step;
            trace = (trace ^ BitConverter.SingleToUInt32Bits(x)) * 16777619u;

            var fire = leader is FirePeaProjectile || leader.IsFireball;
            if (o.FirstOver800Tick < 0 && x > 800f)
            {
                o.FirstOver800Tick = rt.BattleTick; o.FirstOver800X = x;
                await Snap("old800", x, fire);
                if (_bbox && !IsHeadless) { var r = _pixelRows[$"{_tag}_{prefix}_old800"] as Dictionary<string, object?>; if (r != null) { o.Over800Pixels = Convert.ToInt32(r["pixels"]); o.Over800Right = r["right"] == null ? null : Convert.ToSingle(r["right"]); } }
            }
            if (wide && o.ExitBeginTick < 0 && x + visRightRel >= vr)
            {
                o.ExitBeginTick = rt.BattleTick; o.ExitBeginX = x;
                await Snap("exit_begin", x, fire);
                if (_pixelRows.TryGetValue($"{_tag}_{prefix}_exit_begin", out var er) && er is Dictionary<string, object?> erd) o.ExitBeginPixels = Convert.ToInt32(erd["pixels"]);
            }
            if (wide && o.FullyGoneTick < 0 && x + visLeftRel > vr)
            {
                o.FullyGoneTick = rt.BattleTick; o.FullyGoneX = x;
                await Snap("fully_gone", x, fire);
                if (_pixelRows.TryGetValue($"{_tag}_{prefix}_fully_gone", out var gr) && gr is Dictionary<string, object?> grd) o.FullyGonePixels = Convert.ToInt32(grd["pixels"]);
            }
            if (x > boundary - 4.0f && !done.Contains("lastalive"))
            {
                done.Add("lastalive");
                await Snap("lastalive", x, fire);
                var r = _pixelRows.TryGetValue($"{_tag}_{prefix}_lastalive", out var rr) ? rr as Dictionary<string, object?> : null;
                if (r != null)
                {
                    o.LastAlivePixels = Convert.ToInt32(r["pixels"]);
                    o.LastAliveLeft = r["left"] == null ? null : Convert.ToSingle(r["left"]);
                    o.LastAliveRight = r["right"] == null ? null : Convert.ToSingle(r["right"]);
                }
            }
        }
        await Frames(2);
        await Capture($"{_tag}_{prefix}_removed_bt{rt.BattleTick}_x{leader.X:F2}.png", $"{prefix} removed");
        if (_bbox && !IsHeadless)
        {
            var m = await MeasureProjectilePixels(rig, $"{_tag}_{prefix}_removed", leader is FirePeaProjectile || leader.IsFireball, o.Ids.ToArray());
            if (m is { } mm) o.RemovedEqualsLastAlivePix = mm.Count == 0 && (o.LastAlivePixels ?? -1) == 0;
        }
        o.TraceHash = trace.ToString("X8", CultureInfo.InvariantCulture);
        Log($"WALK tag={_tag} prefix={prefix} ids=[{string.Join(",", o.Ids)}] classes=[{string.Join(",", o.Classes)}] pid=[{string.Join(",", o.ProjectileIds)}] " +
            $"launchX={N(o.LaunchX)} launchBt={o.LaunchBattleTick} boundary={N(o.Boundary)} " +
            $"firstOver800 bt={o.FirstOver800Tick} x={N(o.FirstOver800X)} exitBegin bt={o.ExitBeginTick} x={N(o.ExitBeginX)} " +
            $"fullyGone bt={o.FullyGoneTick} x={N(o.FullyGoneX)} lastAlive bt={o.LastAliveBattleTick} x={N(o.LastAliveX)} age={o.LastAliveAge} " +
            $"removed bt={o.RemovedBattleTick} x={N(o.RemovedX)} step={o.RemovedStep} steps={o.StepCount} maxStep={o.MaxStep:F4} drift={o.AwaitDrift} " +
            $"pixels(over800={o.Over800Pixels},exit={o.ExitBeginPixels},gone={o.FullyGonePixels},last={o.LastAlivePixels},removed==last={o.RemovedEqualsLastAlivePix}) trace={o.TraceHash}");
        return o;
    }

    private void CheckWideWalk(Rig rig, WalkOutcome o, string prefix)
    {
        var wide = rig.Wide;
        var boundary = ExpectedRight(rig);
        var isNewWide = wide && _expect != "legacy";
        Check($"{prefix}: cull happened on real 100Hz LevelRuntime.Step ticks; per-tick X step <= 3.34; no tick drift across capture awaits",
            o.RemovedStep > 0 && o.AwaitDrift == 0 && o.MaxStep <= 3.34f && o.MaxStep > 0f,
            $"removedStep={o.RemovedStep} maxStep={o.MaxStep:F4} drift={o.AwaitDrift} trace={o.TraceHash}");
        Check($"{prefix}: last alive tick is immediately before the removal tick and X was <= effective boundary",
            o.RemovedBattleTick == o.LastAliveBattleTick + 1 && o.LastAliveX <= boundary && o.RemovedX > boundary &&
            o.RemovedX - boundary <= 3.34f && !o.PartialRemoval,
            $"lastAliveBT={o.LastAliveBattleTick} x={N(o.LastAliveX)} boundary={N(boundary)} removedBT={o.RemovedBattleTick} x={N(o.RemovedX)} partial={o.PartialRemoval}");
        if (isNewWide)
        {
            Check($"{prefix}: 16:9 old rule gap is real: first tick X>800 the bullet is still alive (old boundary would have removed it)",
                o.FirstOver800Tick > 0 && o.FirstOver800X > 800f && o.FirstOver800X <= 803.34f,
                $"bt={o.FirstOver800Tick} x={N(o.FirstOver800X)}");
            Check($"{prefix}: at that X>800 tick the real projectile layer still paints pixels inside the screen (old rule pops a visible bullet)",
                (o.Over800Pixels ?? 0) > 0 && (o.Over800Right ?? 9999f) <= rig.Visible.X,
                $"pixels={o.Over800Pixels} rightLogical={N(o.Over800Right ?? float.NaN)} visibleWidth={N(rig.Visible.X)}");
            Check($"{prefix}: the bullet reaches the real screen right edge (exit_begin) before it dies, and is fully gone before the cull",
                o.ExitBeginTick > 0 && o.FullyGoneTick > 0 && o.FullyGoneTick < o.RemovedBattleTick &&
                o.ExitBeginTick <= o.FullyGoneTick,
                $"exitBegin bt={o.ExitBeginTick} x={N(o.ExitBeginX)} fullyGone bt={o.FullyGoneTick} x={N(o.FullyGoneX)} removed bt={o.RemovedBattleTick}");
            Check($"{prefix}: at the last alive tick (and after removal) the projectile layer paints zero visible pixels; cull is invisible",
                o.LastAlivePixels == 0 && o.RemovedEqualsLastAlivePix == true,
                $"lastAlivePixels={o.LastAlivePixels} removed==last {o.RemovedEqualsLastAlivePix} lastAliveLeft={N(o.LastAliveLeft ?? float.NaN)} visibleWidth={N(rig.Visible.X)}");
        }
        else if (wide)
        {
            Check($"{prefix}: pre-fix 16:9: last alive tick is at X<=800 and the next tick removes it; the bullet was fully inside the 1066 view",
                o.FirstOver800Tick < 0 && o.LastAliveX <= 800f && o.RemovedX > 800f && o.RemovedX - 800f <= 3.34f,
                $"lastAliveX={N(o.LastAliveX)} removedX={N(o.RemovedX)} firstOver800={o.FirstOver800Tick}");
            Check($"{prefix}: pre-fix 16:9: at the last alive tick the projectile layer paints pixels fully inside the real screen (the on-screen pop)",
                (o.LastAlivePixels ?? 0) > 0 && (o.LastAliveRight ?? 9999f) <= rig.Visible.X,
                $"pixels={o.LastAlivePixels} rightLogical={N(o.LastAliveRight ?? float.NaN)} visibleWidth={N(rig.Visible.X)}");
        }
        else
        {
            Check($"{prefix}: 4:3 keeps the original hard boundary: alive at X<=800, first post-move X>800 removed, never alive >800",
                Mathf.Abs(boundary - 800f) < 0.001f && o.FirstOver800Tick < 0 && o.LastAliveX <= 800f &&
                o.RemovedX > 800f && o.RemovedX - 800f <= 3.34f,
                $"boundary={N(boundary)} lastAliveX={N(o.LastAliveX)} removedX={N(o.RemovedX)} firstOver800={o.FirstOver800Tick}");
        }
    }

    private Dictionary<string, object?> OutcomeJson(string prefix, Rig rig, WalkOutcome o, Dictionary<string, object?>? extra = null)
    {
        var d = new Dictionary<string, object?>
        {
            ["tag"] = _tag, ["expect"] = _expect, ["prefix"] = prefix, ["wide"] = rig.Wide,
            ["visibleW"] = rig.Visible.X, ["visibleH"] = rig.Visible.Y,
            ["windowW"] = GetWindow().Size.X, ["windowH"] = GetWindow().Size.Y, ["scale"] = rig.Scale,
            ["rootX"] = rig.RootPos.X, ["spanLeft"] = rig.Span.Position.X, ["spanRight"] = rig.Span.End.X,
            ["entityRootX"] = rig.EntityRootX, ["visibleWorldLeft"] = rig.VisibleWorldLeft, ["visibleWorldRight"] = rig.VisibleWorldRight,
            ["windowLeft"] = rig.WindowLeft, ["windowRight"] = rig.WindowRight, ["boundary"] = o.Boundary,
            ["ids"] = o.Ids, ["classes"] = o.Classes, ["projectileIds"] = o.ProjectileIds,
            ["launchX"] = o.LaunchX, ["launchBattleTick"] = o.LaunchBattleTick,
            ["firstOver800Tick"] = o.FirstOver800Tick, ["firstOver800X"] = o.FirstOver800X,
            ["exitBeginTick"] = o.ExitBeginTick, ["exitBeginX"] = o.ExitBeginX,
            ["fullyGoneTick"] = o.FullyGoneTick, ["fullyGoneX"] = o.FullyGoneX,
            ["lastAliveBattleTick"] = o.LastAliveBattleTick, ["lastAliveX"] = o.LastAliveX, ["lastAliveAge"] = o.LastAliveAge,
            ["removedBattleTick"] = o.RemovedBattleTick, ["removedX"] = o.RemovedX, ["removedStep"] = o.RemovedStep,
            ["steps"] = o.StepCount, ["maxStep"] = o.MaxStep, ["awaitDrift"] = o.AwaitDrift, ["traceHash"] = o.TraceHash,
            ["over800Pixels"] = o.Over800Pixels, ["over800Right"] = o.Over800Right,
            ["lastAlivePixels"] = o.LastAlivePixels, ["lastAliveLeft"] = o.LastAliveLeft, ["lastAliveRight"] = o.LastAliveRight,
            ["pixelRows"] = _pixelRows,
        };
        if (extra != null) foreach (var kv in extra) d[kv.Key] = kv.Value;
        return d;
    }

    // ------------------------------------------------------------------ scenarios

    private async Task RunPeaLike(string prefix, string seedId, string expectClass, string projectileId, float visL, float visR, int row = 0, int col = 5, string levelId = "3-8", int levelOrdinal = 28)
    {
        var rig = await Boot(prefix, levelId, levelOrdinal);
        try
        {
            CheckView(rig, prefix);
            var slot = Slot(rig.Runtime, seedId);
            Check($"{prefix}: {seedId} card offered (slot {slot})", slot >= 0);
            if (slot < 0) return;
            var planted = rig.Runtime.TryPlant(slot, col, row);
            Check($"{prefix}: real TryPlant({seedId}, col {col}, row {row}) -> x~{40 + col * 80}", planted);
            if (!planted) return;
            var sunAfterPlant = rig.Runtime.Sun; var placedAfterPlant = rig.Runtime.PlantsPlaced;
            var z = SpawnPinned(rig, "Z_01", 1100f, row);
            var hp0 = z.State.Health; var hitBase = rig.Runtime.ProjectileHitCount;
            var fresh = await StepUntilNewProjectiles(rig, row, 1, 4000, z);
            if (fresh.Count == 0) { Check($"{prefix}: real shooter fired a projectile", false, "no projectile in 4000 steps"); return; }
            var shot = fresh[0];
            Log($"SHOT {prefix} id={shot.Id} class={shot.GetType().Name} pid={shot.ProjectileId} x={N(shot.X)} y={N(shot.Y)} vx={N(shot.VelocityX)} age={shot.AgeTicks} bt={rig.Runtime.BattleTick}");
            Check($"{prefix}: real {seedId} fires {expectClass} / {projectileId}",
                shot.GetType().Name == expectClass && shot.ProjectileId == projectileId && Mathf.Abs(shot.VelocityX - 3.33f) < 0.001f,
                $"class={shot.GetType().Name} pid={shot.ProjectileId} vx={N(shot.VelocityX)} dmg={shot.Damage}");
            var o = await WalkRight(rig, new List<BattleProjectile> { shot }, prefix, visL, visR, () =>
            {
                Pin(z); z.State.Speed = 0;
            });
            CheckWideWalk(rig, o, prefix);
            Check($"{prefix}: the far pinned target at 1100 was never hit (cull happened at the window, not by damage); HP 270 and hit count unchanged",
                z.State.Health == hp0 && hp0 == 270 && rig.Runtime.ProjectileHitCount == hitBase,
                $"hp={z.State.Health}/{hp0} hitDelta={rig.Runtime.ProjectileHitCount - hitBase}");
            Check($"{prefix}: no resource side effects during the boundary walk (sun/coins/placed unchanged since the plant went down)",
                rig.Runtime.Sun == sunAfterPlant && rig.Runtime.CoinsCollected == 0 && rig.Runtime.PlantsPlaced == placedAfterPlant,
                $"sun={rig.Runtime.Sun}/{sunAfterPlant} coins={rig.Runtime.CoinsCollected} placed={rig.Runtime.PlantsPlaced}/{placedAfterPlant}");
            Measure(JsonSerializer.Serialize(OutcomeJson(prefix, rig, o), new JsonSerializerOptions { NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals }));

            if (rig.Wide && _expect != "legacy")
            {
                // hit beyond the old 800 gate: zombie at 820 is visible in 16:9; contact X = 820+36-40 = 816
                KillZombie(rig, z);
                ClearProjectiles(rig);
                var z2 = SpawnPinned(rig, "Z_01", 820f, row);
                var hpBefore = z2.State.Health; var hitsBefore = rig.Runtime.ProjectileHitCount;
                var shot2List = await StepUntilNewProjectiles(rig, row, 1, 4000, z2);
                if (shot2List.Count == 0) { Check($"{prefix}: second shot for the >800 hit test", false); return; }
                var shot2 = shot2List[0];
                float hitX = float.NaN; var hitTick = -1; var hitSeen = false;
                for (var i = 0; i < 3000; i++)
                {
                    rig.Runtime.Step(); Pin(z2);
                    if (z2.State.Health < hpBefore) { hitSeen = true; hitX = shot2.X; hitTick = rig.Runtime.BattleTick; break; }
                    if (rig.Runtime.Projectiles.All(p => p.Id != shot2.Id)) break;
                }
                Check($"{prefix}: 16:9 shot now reaches and damages a zombie at 820 (contact X>800, impossible under the old gate): HP 270->250, hit count +1",
                    hitSeen && hitX > 800f && z2.State.Health == 250 && rig.Runtime.ProjectileHitCount == hitsBefore + 1,
                    $"hit={hitSeen} hitX={N(hitX)} bt={hitTick} hp={z2.State.Health} hits={rig.Runtime.ProjectileHitCount - hitsBefore}");
                if (projectileId == "SNOW_PEA")
                    Check($"{prefix}: snow-pea chill payload still applies on the >800 hit (ChilledTicks=1000)",
                        z2.State.ChilledTicks == 1000, $"chilled={z2.State.ChilledTicks}");
                Log($"HIT {prefix} hitSeen={hitSeen} hitX={N(hitX)} hitTick={hitTick} hp={z2.State.Health} chilled={z2.State.ChilledTicks}");
            }
            else
            {
                Log($"HIT {prefix} SKIPPED (needs 16:9 patched window; wide={rig.Wide} expect={_expect})");
            }
        }
        finally
        {
            rig.Level.QueueFree();
            await Frames(3);
        }
    }

    private async Task RunPuff()
    {
        const string prefix = "puff";
        var rig = await Boot(prefix, "2-7", 17);
        try
        {
            CheckView(rig, prefix);
            var slot = Slot(rig.Runtime, "PUFF_SHROOM");
            Check("puff: PUFF_SHROOM card offered", slot >= 0);
            if (slot < 0) return;
            // Attack rect of Puff is plantX+60 .. +230: from col8 (x=680) => [740,910]; z at 820 qualifies.
            // 2-7 is night (Puff is nocturnal) but has gravestones in columns 4..8: take the first free row.
            var puffRow = -1;
            for (var r = 0; r < rig.Runtime.Plan.Rows && puffRow < 0; r++)
            {
                rig.Runtime.BattleCards[slot].CooldownTicks = 0;
                if (rig.Runtime.TryPlant(slot, 8, r)) puffRow = r;
            }
            Check("puff: real TryPlant(PUFF_SHROOM, col 8, first grave-free 2-7 night row) -> x=680", puffRow >= 0, $"row={puffRow}");
            if (puffRow < 0) return;
            var z = SpawnPinned(rig, "Z_01", 820f, puffRow);
            var hp0 = z.State.Health; var hitBase = rig.Runtime.ProjectileHitCount;
            var fresh = await StepUntilNewProjectiles(rig, puffRow, 1, 4000, z);
            if (fresh.Count == 0) { Check("puff: real Puff-shroom fired", false, "no shot"); return; }
            var shot = fresh[0];
            Check("puff: real PUFF_SHROOM fires PuffProjectile / PUFF, age limit 75",
                shot is PuffProjectile && shot.ProjectileId == "PUFF" && shot.MaxAgeTicks == 75,
                $"class={shot.GetType().Name} pid={shot.ProjectileId} maxAge={shot.MaxAgeTicks} x={N(shot.X)}");
            var boundary = ExpectedRight(rig);
            if (rig.Wide && _expect != "legacy")
            {
                // The 16:9 window lets the real 75-tick spore reach a zombie whose contact X (~816)
                // the old 800 cull used to eat: it now lands 20 damage. In 4:3 / pre-fix the very
                // same shot is culled at 800 and the zombie keeps HP 270.
                float pLastX = shot.X; int pLastBt = rig.Runtime.BattleTick; int pLastAge = shot.AgeTicks;
                float endX = float.NaN; int endBt = -1; int firstOver800 = -1; float firstOver800X = float.NaN;
                for (var i = 0; i < 400; i++)
                {
                    rig.Runtime.Step(); Pin(z);
                    var live = rig.Runtime.Projectiles.FirstOrDefault(p => p.Id == shot.Id);
                    if (live == null) { endX = shot.X; endBt = rig.Runtime.BattleTick; break; }
                    pLastX = live.X; pLastBt = rig.Runtime.BattleTick; pLastAge = live.AgeTicks;
                    if (firstOver800 < 0 && live.X > 800f) { firstOver800 = rig.Runtime.BattleTick; firstOver800X = live.X; }
                }
                Check("puff 16:9: the real short-range spore survives past 800 (old rule would cull it on-screen at the first X>800 tick)",
                    firstOver800 > 0 && firstOver800X > 800f && firstOver800X <= 803.34f,
                    $"firstOver800 bt={firstOver800} x={N(firstOver800X)}");
                Check("puff 16:9: it now lands the hit the old 800 cull ate: zombie at 820 HP 270->250 at contact X~816 (>800), hit count +1",
                    z.State.Health == 250 && rig.Runtime.ProjectileHitCount == hitBase + 1 && endX > 800f && endX < boundary && endBt == pLastBt + 1,
                    $"hp={z.State.Health} endX={N(endX)} endBt={endBt} boundary={N(boundary)} hits={rig.Runtime.ProjectileHitCount - hitBase}");
                Check("puff 16:9: this shot ends by the hit (not by age 75 / not by the window): last alive age < 75 and removal X < boundary",
                    pLastAge < 75 && endX < boundary && endX > pLastX, $"lastAge={pLastAge} lastX={N(pLastX)} endX={N(endX)} boundary={N(boundary)}");
                Log($"PUFF169 tag={_tag} firstOver800 bt={firstOver800} x={N(firstOver800X)} lastX={N(pLastX)} lastAge={pLastAge} endX={N(endX)} hp={z.State.Health}");
                Measure(JsonSerializer.Serialize(new Dictionary<string, object?>
                {
                    ["tag"] = _tag, ["prefix"] = prefix, ["wide"] = rig.Wide, ["expect"] = _expect,
                    ["firstOver800Tick"] = firstOver800, ["firstOver800X"] = firstOver800X,
                    ["lastAliveX"] = pLastX, ["lastAliveAge"] = pLastAge, ["endX"] = endX, ["endBattleTick"] = endBt,
                    ["healthAfter"] = z.State.Health, ["hits"] = rig.Runtime.ProjectileHitCount - hitBase, ["boundary"] = boundary,
                    ["windowLeft"] = rig.WindowLeft, ["windowRight"] = rig.WindowRight,
                }, new JsonSerializerOptions { NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals }));
            }
            else
            {
                var o = await WalkRight(rig, new List<BattleProjectile> { shot }, prefix, 0f, 32f, () => Pin(z));
                Check("puff 4:3/pre-fix: the same shot is culled at 800 before it reaches the zombie (HP 270, no hit)",
                    z.State.Health == 270 && o.RemovedX > 800f && o.RemovedX <= 803.34f && rig.Runtime.ProjectileHitCount == hitBase,
                    $"hp={z.State.Health} removedX={N(o.RemovedX)} hits={rig.Runtime.ProjectileHitCount - hitBase} lastAge={o.LastAliveAge}");
                Check("puff 4:3/pre-fix: culled by the boundary before the age-75 limit (lastAliveAge<75)", o.LastAliveAge < 75,
                    $"lastAliveAge={o.LastAliveAge}");
                CheckWideWalk(rig, o, prefix);
                Measure(JsonSerializer.Serialize(OutcomeJson(prefix, rig, o), new JsonSerializerOptions { NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals }));
            }
            ClearProjectiles(rig);
            KillZombie(rig, z);

            // ---- age-75 death must not be extended by the wider window: a direct PUFF at x=700
            // (no target) reaches 75 ticks at x~949.75 < 983 in wide -> dies by AGE, not by bound.
            var y = BoardGeometry.GridToPixelY(0, 1, rig.Runtime.Plan.Terrain);
            rig.Runtime.SpawnProjectile(new ActorProjectileRequest(0, "PUFF", 700f, y, 1, 3.33f, 20));
            var ageShot = rig.Runtime.Projectiles[^1];
            var lastAge = 0; var lastAgeX = 0f; var removedAtAge = -1; var removedAgeX = 0f;
            for (var i = 0; i < 300; i++)
            {
                rig.Runtime.Step();
                var live = rig.Runtime.Projectiles.FirstOrDefault(p => p.Id == ageShot.Id);
                if (live == null) { removedAtAge = ageShot.AgeTicks; removedAgeX = ageShot.X; break; }
                lastAge = live.AgeTicks; lastAgeX = live.X;
            }
            Log($"PUFFAGE tag={_tag} lastAge={lastAge} lastX={N(lastAgeX)} removedAge={removedAtAge} removedX={N(removedAgeX)} boundary={N(ExpectedRight(rig))}");
            if (rig.Wide && _expect != "legacy")
                Check("puff 16:9: age-75 death is NOT extended by the wider window: a targetless PUFF at x=700 dies at AgeTicks=75 (x~949.75<983)",
                    removedAtAge == 75 && removedAgeX < boundary && removedAgeX > 900f,
                    $"removedAge={removedAtAge} removedX={N(removedAgeX)} boundary={N(boundary)}");
            else
                Check("puff 4:3/pre-fix: the same targetless PUFF dies at the 800 boundary before age 75",
                    removedAtAge > 0 && removedAtAge < 75 && removedAgeX > 800f && removedAgeX <= 803.34f,
                    $"removedAge={removedAtAge} removedX={N(removedAgeX)} boundary={N(boundary)}");
        }
        finally
        {
            rig.Level.QueueFree();
            await Frames(3);
        }
    }

    private async Task RunThreepeater()
    {
        const string prefix = "three";
        var rig = await Boot(prefix);
        try
        {
            CheckView(rig, prefix);
            var slot = Slot(rig.Runtime, "THREEPEATER");
            Check("three: THREEPEATER card offered", slot >= 0);
            if (slot < 0) return;
            var planted = rig.Runtime.TryPlant(slot, 5, 1);
            Check("three: real TryPlant(THREEPEATER, col 5, row 1) -> x=440", planted);
            if (!planted) return;
            var z = SpawnPinned(rig, "Z_01", 1100f, 1);
            var hp0 = z.State.Health;
            var known = new HashSet<int>(rig.Runtime.Projectiles.Select(p => p.Id));
            var fresh = new List<BattleProjectile>();
            for (var i = 0; i < 5000 && fresh.Count < 3; i++)
            {
                rig.Runtime.Step(); Pin(z);
                fresh = rig.Runtime.Projectiles.Where(p => !known.Contains(p.Id)).ToList();
            }
            Check("three: one Threepeater shot event spawns 3 projectiles (rows 0,1,2)", fresh.Count == 3,
                $"n={fresh.Count} rows=[{string.Join(",", fresh.Select(p => p.Row))}]");
            if (fresh.Count != 3) return;
            var ordered = fresh.OrderBy(p => p.Row).ToList();
            Check("three: middle row is the ordinary straight PeaProjectile; rows above/below are ThreepeaterPeaProjectile (MOTION_THREEPEATER)",
                ordered[1].GetType().Name == nameof(PeaProjectile) && ordered[0].GetType().Name == nameof(ThreepeaterPeaProjectile) &&
                ordered[2].GetType().Name == nameof(ThreepeaterPeaProjectile) &&
                ordered[0].Motion == ProjectileMotionKind.Threepeater && ordered[2].Motion == ProjectileMotionKind.Threepeater &&
                ordered[0].CanConvertAtTorchwood && ordered[2].CanConvertAtTorchwood,
                $"classes=[{string.Join(",", ordered.Select(p => p.GetType().Name))}] motion=[{string.Join(",", ordered.Select(p => p.Motion))}]");
            var vel0 = ((ThreepeaterPeaProjectile)ordered[0]).VelocityY;
            var vel2 = ((ThreepeaterPeaProjectile)ordered[2]).VelocityY;
            // the first AdvanceMotion already applied the 0.97 decay once: 3.0 * 0.97 = 2.91
            Check("three: off-row initial velocities are -3.0 (row above) and +3.0 (row below) with 0.97 decay (first tick = +-2.91)",
                Mathf.Abs(vel0 + 3f * 0.97f) < 0.001f && Mathf.Abs(vel2 - 3f * 0.97f) < 0.001f, $"v0={vel0:F3} v2={vel2:F3}");
            var o = await WalkRight(rig, ordered, prefix, 0f, 28f, () => Pin(z));
            Check("three: all 3 projectiles stayed alive together to the window boundary and were removed on the same tick (no early off-row cull)",
                !o.PartialRemoval && o.Ids.Count == 3 && o.Classes.Count == 3 && o.RemovedX > 800f,
                $"partial={o.PartialRemoval}@bt{o.PartialRemovalTick} lastX={N(o.LastAliveX)} removedX={N(o.RemovedX)} classes=[{string.Join(",", o.Classes)}]");
            CheckWideWalk(rig, o, prefix);
            Check("three: the row-1 target at 1100 stayed at HP 270 (all three were culled by the window, not by hits)",
                z.State.Health == hp0 && hp0 == 270, $"hp={z.State.Health} hits={rig.Runtime.ProjectileHitCount}");
            var extra = new Dictionary<string, object?>
            {
                ["offRowV0"] = vel0, ["offRowV2"] = vel2, ["rows"] = ordered.Select(p => p.Row).ToArray(),
                ["classesByRow"] = ordered.Select(p => p.GetType().Name).ToArray(),
            };
            Measure(JsonSerializer.Serialize(OutcomeJson(prefix, rig, o, extra), new JsonSerializerOptions { NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals }));
        }
        finally
        {
            rig.Level.QueueFree();
            await Frames(3);
        }
    }

    private async Task RunFirePea()
    {
        const string prefix = "fire";
        var rig = await Boot(prefix);
        try
        {
            CheckView(rig, prefix);
            var torchSlot = Slot(rig.Runtime, "TORCHWOOD");
            var peaSlot = Slot(rig.Runtime, "PEASHOOTER");
            Check("fire: TORCHWOOD and PEASHOOTER cards offered", torchSlot >= 0 && peaSlot >= 0);
            if (torchSlot < 0 || peaSlot < 0) return;
            var p1 = rig.Runtime.TryPlant(torchSlot, 6, 0);
            var p2 = rig.Runtime.TryPlant(peaSlot, 4, 0);
            Check("fire: real Torchwood at col6 row0 (x=520) and Peashooter at col4 row0 (x=360) planted (attack rect 420..1220 reaches the 1100 target)", p1 && p2);
            if (!p1 || !p2) return;
            var z = SpawnPinned(rig, "Z_01", 1100f, 0);
            var hp0 = z.State.Health;
            var fresh = await StepUntilNewProjectiles(rig, 0, 1, 5000, z);
            if (fresh.Count == 0) { Check("fire: peashooter fired towards the torchwood", false); return; }
            var shot = fresh[0];
            var id = shot.Id;
            BattleProjectile live = shot;
            var becameFire = false; float fireX = float.NaN; var fireTick = -1;
            for (var i = 0; i < 400; i++)
            {
                rig.Runtime.Step(); Pin(z);
                live = rig.Runtime.Projectiles.FirstOrDefault(p => p.Id == id);
                if (live is FirePeaProjectile)
                {
                    becameFire = true; fireX = live.X; fireTick = rig.Runtime.BattleTick; break;
                }
                if (live == null) break;
            }
            Check("fire: the real PEA converts at Torchwood into FirePeaProjectile/FIRE_PEA (same Id, dmg 40, rect 30 wide, anim rate 50..80)",
                becameFire && live!.ProjectileId == "FIRE_PEA" && live.Damage == 40 && live.CollisionLeftExtend == 0 &&
                Mathf.Abs(live.CollisionRightExtend - 30f) < 0.01f && ((FirePeaProjectile)live).FireAnimRate >= 50f &&
                ((FirePeaProjectile)live).FireAnimRate <= 80f,
                $"becameFire={becameFire} x={N(fireX)} bt={fireTick} rate={((FirePeaProjectile?)live)?.FireAnimRate ?? -1f}");
            if (!becameFire) return;
            var o = await WalkRight(rig, new List<BattleProjectile> { live! }, prefix, -46.1f, 41.86f, () => Pin(z));
            CheckWideWalk(rig, o, prefix);
            Check("fire: far target at 1100 never hit (HP 270) and the fireball was removed by the window gate",
                z.State.Health == hp0 && hp0 == 270, $"hp={z.State.Health}/{hp0}");
            Measure(JsonSerializer.Serialize(OutcomeJson(prefix, rig, o, new Dictionary<string, object?> { ["conversionX"] = fireX, ["conversionTick"] = fireTick }),
                new JsonSerializerOptions { NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals }));

            if (rig.Wide && _expect != "legacy")
            {
                // ---- FIRE_PEA splash beyond 800: two zombies at 820 / 870, direct 40 to the left one, 13 splash to the other
                KillZombie(rig, z); ClearProjectiles(rig);
                var zA = SpawnPinned(rig, "Z_01", 820f, 0);
                var zB = SpawnPinned(rig, "Z_01", 870f, 0);
                var hpA0 = zA.State.Health; var hpB0 = zB.State.Health;
                var fresh2 = await StepUntilNewProjectiles(rig, 0, 1, 5000, zA);
                if (fresh2.Count == 0) { Check("fire: second shot for splash test", false); return; }
                var shot2 = fresh2[0];
                var seenFire = false; var guard = 0; var lastSeen = float.NaN;
                while (guard++ < 500)
                {
                    rig.Runtime.Step(); Pin(zA); Pin(zB);
                    var s2 = rig.Runtime.Projectiles.FirstOrDefault(p => p.Id == shot2.Id);
                    if (s2 != null) { lastSeen = s2.X; if (s2 is FirePeaProjectile) seenFire = true; }
                    if (zA.State.Health != hpA0 || s2 == null) break;
                }
                // shot2 is the original PeaProjectile instance: ConvertTo replaced the list slot with a
                // new FirePeaProjectile object sharing the Id, so track the live s2.X above (not shot2.X).
                var hitX = lastSeen + 3.33f;
                Check("fire 16:9: fireball hits at X>800; direct 40 (820 zombie 270->230) + same-row splash 13 (870 zombie 270->257)",
                    seenFire && zA.State.Health == 230 && zB.State.Health == 257 && lastSeen > 800f,
                    $"seenFire={seenFire} A={zA.State.Health} B={zB.State.Health} lastSeenX={N(lastSeen)} hitX~{N(hitX)} guard={guard}");
                Log($"FIREHIT A={zA.State.Health} B={zB.State.Health} lastSeenX={N(lastSeen)} hitX~{N(hitX)} guard={guard}");
            }
        }
        finally
        {
            rig.Level.QueueFree();
            await Frames(3);
        }
    }

    private async Task RunLeftBoundary()
    {
        const string prefix = "left";
        var rig = await Boot(prefix);
        try
        {
            CheckView(rig, prefix);
            var rt = rig.Runtime;
            var defs = new[] { "PEA", "SNOW_PEA", "PUFF", "SCAREDY_PUFF", "FIRE_PEA" };
            var ids = new Dictionary<int, string>();
            foreach (var def in defs)
            {
                var y = BoardGeometry.GridToPixelY(0, 0, rt.Plan.Terrain);
                rt.SpawnProjectile(new ActorProjectileRequest(0, def, -20f, y, 0, -3.33f, 20));
                var s = rt.Projectiles[^1];
                ids[s.Id] = def;
            }
            Check("left: all 5 projectile definitions spawned at X=-20 with VelocityX=-3.33 (direct runtime spawn)", rt.Projectiles.Count == defs.Length,
                $"n={rt.Projectiles.Count}");
            var leftEdge = ExpectedLeft(rig);
            var lastAlive = new Dictionary<int, float>(); var removedAt = new Dictionary<int, float>(); var removedTick = new Dictionary<int, int>();
            for (var i = 0; i < 500; i++)
            {
                rt.Step();
                foreach (var kv in ids)
                {
                    var live = rt.Projectiles.FirstOrDefault(p => p.Id == kv.Key);
                    if (live != null) lastAlive[kv.Key] = live.X;
                    else if (!removedAt.ContainsKey(kv.Key)) { removedAt[kv.Key] = FindProjectileXAfterRemoval(rig, kv.Key, lastAlive[kv.Key]); removedTick[kv.Key] = rt.BattleTick; }
                }
                if (removedAt.Count == ids.Count) break;
            }
            var allOk = true; var detail = "";
            foreach (var kv in ids)
            {
                if (!lastAlive.TryGetValue(kv.Key, out var lx) || !removedAt.TryGetValue(kv.Key, out var rx)) { allOk = false; detail += kv.Value + ":missing;"; continue; }
                var expectAliveOk = lx + 40f >= leftEdge - 0.01f && rx + 40f < leftEdge && (lx - rx) <= 3.34f;
                allOk &= expectAliveOk;
                detail += $"{kv.Value}:last={N(lx)} removed={N(rx)};";
            }
            Check($"left: all 5 projectiles live until their 40px body is fully past the real visible left edge ({N(leftEdge)}) and are removed on the first tick X+40 < Left",
                allOk, $"leftEdge={N(leftEdge)} " + detail);
            if (rig.Wide && _expect != "legacy")
                Check("left 16:9: the old X<-40 cull used to sit 93px inside the visible [-133,933] band; now culled at X<-173 (left edge -133)",
                    Mathf.Abs(leftEdge + 133f) < 0.05f, $"leftEdge={N(leftEdge)}");
            Log($"LEFT tag={_tag} wide={rig.Wide} leftEdge={N(leftEdge)} removed={string.Join(",", removedAt.Select(kv => ids[kv.Key] + "@" + N(kv.Value)))}");
            Measure(JsonSerializer.Serialize(new Dictionary<string, object?>
            {
                ["tag"] = _tag, ["prefix"] = "left", ["wide"] = rig.Wide, ["visibleWorldLeft"] = rig.VisibleWorldLeft,
                ["leftEdge"] = leftEdge, ["windowLeft"] = rig.WindowLeft,
                ["lastAlive"] = lastAlive.ToDictionary(kv => ids[kv.Key], kv => (object?)kv.Value),
                ["removedAt"] = removedAt.ToDictionary(kv => ids[kv.Key], kv => (object?)kv.Value),
            }, new JsonSerializerOptions { NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals }));
        }
        finally
        {
            rig.Level.QueueFree();
            await Frames(3);
        }
    }

    private static float FindProjectileXAfterRemoval(Rig rig, int id, float fallback)
    {
        // The removed BattleProjectile object is no longer in the list once it expired; the
        // last observed X is from the previous tick. The runtime Step that removed it advanced
        // it by its constant VelocityX; all defs here move -3.33/tick.
        return fallback - 3.33f;
    }

    private async Task RunFume()
    {
        const string prefix = "fume";
        var rig = await Boot(prefix, "2-7", 17);
        try
        {
            CheckView(rig, prefix);
            var slot = Slot(rig.Runtime, "FUME_SHROOM");
            Check("fume: FUME_SHROOM card offered", slot >= 0);
            if (slot < 0) return;
            var fumeRow = -1;
            for (var r = 0; r < rig.Runtime.Plan.Rows && fumeRow < 0; r++)
            {
                rig.Runtime.BattleCards[slot].CooldownTicks = 0;
                if (rig.Runtime.TryPlant(slot, 8, r)) fumeRow = r;
            }
            Check("fume: real TryPlant(FUME_SHROOM, col 8, first grave-free 2-7 night row) -> x=680", fumeRow >= 0, $"row={fumeRow}");
            if (fumeRow < 0) return;
            var z = SpawnPinned(rig, "Z_01", 1000f, fumeRow); // inside fume attack rect [740,1080], far beyond the old 800 x
            var hp0 = z.State.Health;
            var guard = 0; var maxProjectiles = 0; var hitTick = -1;
            while (guard++ < 4000)
            {
                rig.Runtime.Step(); Pin(z);
                maxProjectiles = Math.Max(maxProjectiles, rig.Runtime.Projectiles.Count(p => p.ProjectileId == "FUME"));
                if (z.State.Health < hp0) { hitTick = rig.Runtime.BattleTick; break; }
            }
            Check("fume: FUME_SHROOM is an immediate row-area attack (RowAreaAttackComponent), not a pooled projectile; it damages a zombie at 1000 beyond the old 800 line with no FUME projectile ever spawned",
                z.State.Health == hp0 - 20 && maxProjectiles == 0 && hitTick > 0,
                $"hp={z.State.Health} hitTick={hitTick} maxFumeProjectiles={maxProjectiles}");
            Log($"FUME tag={_tag} hp={z.State.Health} hitTick={hitTick} maxFumeProjectiles={maxProjectiles}");
        }
        finally
        {
            rig.Level.QueueFree();
            await Frames(3);
        }
    }

    // ------------------------------------------------------------------ entry

    private async Task RunAsync()
    {
        try
        {
            Log($"START tag={_tag} expect={_expect} only='{_only}' display={DisplayServer.GetName()} window={GetWindow().Size.X}x{GetWindow().Size.Y} " +
                $"hasWindowProp={typeof(LevelRuntime).GetProperty("ProjectileWindow", F) != null}");
            var wanted = (Func<string, bool>)(n => _only.Length == 0 || _only.Split(',').Contains(n));
            if (wanted("pea")) await RunPeaLike("pea", "PEASHOOTER", nameof(PeaProjectile), "PEA", 0f, 28f);
            if (wanted("snow")) await RunPeaLike("snow", "SNOW_PEA", nameof(SnowPeaProjectile), "SNOW_PEA", 0f, 28f);
            if (wanted("scaredy")) await RunPeaLike("scaredy", "SCAREDY_SHROOM", nameof(StraightSporeProjectile), "SCAREDY_PUFF", 0f, 32f, 0, 3, "2-7", 17);
            if (wanted("puff")) await RunPuff();
            if (wanted("three")) await RunThreepeater();
            if (wanted("fire")) await RunFirePea();
            if (wanted("left")) await RunLeftBoundary();
            if (wanted("fume")) await RunFume();
            Log($"SUMMARY tag={_tag} expect={_expect} checks={_checks} failures={_failures}");
            GetTree().Quit(_failures == 0 && _checks > 0 ? 0 : 1);
        }
        catch (Exception ex)
        {
            Log("EXCEPTION " + ex);
            GD.PrintErr(ex.ToString());
            GetTree().Quit(2);
        }
    }
}
