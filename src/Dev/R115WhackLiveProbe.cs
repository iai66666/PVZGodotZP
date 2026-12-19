using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.Level;
using PVZGodotZP.Presentation.Combat;

namespace PVZGodotZP.Dev;

/// <summary>r115 diagnostic: real-time (Engine.TimeScale=1) 2-5 hammer hit with frame captures.</summary>
public partial class R115WhackLiveProbe : Node
{
    private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;
    private string _outDir = "work/r115-live";
    private string _tag = "live";
    private string _locale = "en";
    private bool _natural;
    private uint _seed = 20261213u;
    private int _stallMs;
    private int _passed, _failed, _captures;
    private bool _finished;
    private static object? RawField(object target, string name) => target.GetType().GetField(name, Flags)?.GetValue(target);
    private static T? Field<T>(object target, string name) where T : class => RawField(target, name) as T;
    private static object? Call(object target, string name, params object?[] args) => (target.GetType().GetMethod(name, Flags) ?? throw new InvalidOperationException("method " + name + " missing")).Invoke(target, args);
    private static string AbsolutePath(string path) => Path.IsPathRooted(path) ? Path.GetFullPath(path) : Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), path));
    private void Check(string name, bool ok, string detail = "") { if (ok) { _passed++; GD.Print($"R115 LIVE PASS {name} detail={detail}"); } else { _failed++; GD.PrintErr($"R115 LIVE FAIL {name} detail={detail}"); } }
    private async Task Frames(int n = 1) { for (var i = 0; i < n; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); }
    public override void _Ready()
    {
        ProcessPriority = 100;
        foreach (var raw in OS.GetCmdlineUserArgs()) {
            if (raw.StartsWith("--out=", StringComparison.Ordinal)) _outDir = raw[6..];
            else if (raw.StartsWith("--tag=", StringComparison.Ordinal)) _tag = raw[6..];
            else if (raw.StartsWith("--locale=", StringComparison.Ordinal)) _locale = raw[9..];
            else if (raw == "--natural") _natural = true;
            else if (raw.StartsWith("--seed=", StringComparison.Ordinal)) _seed = uint.Parse(raw[7..]);
            else if (raw.StartsWith("--stall-ms=", StringComparison.Ordinal)) _stallMs = Math.Max(0, int.Parse(raw[11..]));
        }
        _outDir = _outDir.Replace('\\', '/'); Directory.CreateDirectory(AbsolutePath(_outDir));
        Directory.CreateDirectory(AbsolutePath(Path.Combine(_outDir, "profiles")));
        GD.Print($"R115 LIVE PROBE start out={_outDir} tag={_tag} display={DisplayServer.GetName()} window={DisplayServer.WindowGetSize()} viewport={GetViewport().GetVisibleRect().Size}");
        _ = RunAsync();
    }
    private void Finish() { if (_finished) return; _finished = true; Engine.TimeScale = 1.0; GD.Print($"R115 LIVE SUMMARY pass={_passed} fail={_failed} captures={_captures}"); GetTree().Quit(_failed == 0 ? 0 : 1); }
    private string WriteProfile(string fileName, int level)
    {
        var data = GameDataLoader.LoadEmbedded();
        var unlocks = data.Plants.Select(plant => plant.Id).Append("SHOVEL").Distinct().ToList();
        var payload = new Dictionary<string, object?> { ["Name"] = "R115Live", ["Language"] = _locale, ["Level"] = level, ["Unlocks"] = unlocks, ["AdventureFinished"] = false, ["Purchases"] = 0 };
        var path = Path.Combine(AbsolutePath(Path.Combine(_outDir, "profiles")), fileName + ".json");
        File.WriteAllText(path, System.Text.Json.JsonSerializer.Serialize(payload, new System.Text.Json.JsonSerializerOptions { WriteIndented = true })); return path;
    }
    private async Task<(LevelScene Level, LevelRuntime Runtime, LevelAudioBridge Audio)> BootAsync(string levelId, int profileLevel, uint seed = 20261213)
    {
        OS.SetEnvironment("PVZ_PROFILE_PATH", WriteProfile("profile_" + levelId.Replace('-', '_'), profileLevel));
        Engine.TimeScale = 0.0; GetTree().Paused = false;
        var packed = GD.Load<PackedScene>("res://src/Scenes/LevelScene.tscn") ?? throw new InvalidOperationException("LevelScene.tscn missing");
        var level = packed.Instantiate<LevelScene>();
        typeof(LevelScene).GetField("_levelId", Flags)!.SetValue(level, levelId);
        typeof(LevelScene).GetField("_seed", Flags)!.SetValue(level, seed);
        AddChild(level); await Frames(2);
        return (level, Field<LevelRuntime>(level, "_runtime")!, Field<LevelAudioBridge>(level, "_audio")!);
    }
    private static Vector2 BodyClickPoint(ActorSnapshot zombie, WhackAZombiePlan cfg) => new(zombie.X + ExplosionGeometry.ZombieBodyLeft + ExplosionGeometry.ZombieBodyWidth / 2f, zombie.Y + ExplosionGeometry.ZombieBodyTop + ExplosionGeometry.ZombieBodyHeight / 2f - cfg.Hammer.CenterYOffset);
    private static void Click(LevelScene level, Vector2 point)
    {
        var press = new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = true, Position = point, GlobalPosition = point }; level._GuiInput(press);
        var release = new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = false, Position = point, GlobalPosition = point }; level._GuiInput(release);
    }
    private async Task<Image?> CaptureAsync(string fileName)
    {
        var image = GetViewport().GetTexture()?.GetImage(); if (image == null) return null;
        var path = Path.Combine(AbsolutePath(_outDir), fileName); image.SavePng(path); _captures++; GD.Print($"R115 LIVE SHOT {fileName} size={image.GetWidth()}x{image.GetHeight()}"); return image;
    }
    private sealed class DiffResult { public int Count; public int MinX = int.MaxValue, MinY = int.MaxValue, MaxX = -1, MaxY = -1; public int MaxDelta, MaxLum, Bright; public float CX => (MinX + MaxX) / 2f; public float CY => (MinY + MaxY) / 2f; public int W => MaxX - MinX + 1; public int H => MaxY - MinY + 1; }
    private static DiffResult DiffImages(Image a, Image b)
    {
        var r = new DiffResult(); var ia = (Image)a.Duplicate(); var ib = (Image)b.Duplicate();
        if (ia.GetFormat() != Image.Format.Rgba8) ia.Convert(Image.Format.Rgba8); if (ib.GetFormat() != Image.Format.Rgba8) ib.Convert(Image.Format.Rgba8);
        var w = ia.GetWidth(); var h = ia.GetHeight(); if (w != ib.GetWidth() || h != ib.GetHeight()) return r;
        var da = ia.GetData(); var db = ib.GetData();
        for (var y = 0; y < h; y++) for (var x = 0; x < w; x++) { var i = (y * w + x) * 4; var d = Math.Abs(da[i] - db[i]) + Math.Abs(da[i+1] - db[i+1]) + Math.Abs(da[i+2] - db[i+2]) + Math.Abs(da[i+3] - db[i+3]); if (d <= 4) continue; r.Count++; if (x < r.MinX) r.MinX = x; if (y < r.MinY) r.MinY = y; if (x > r.MaxX) r.MaxX = x; if (y > r.MaxY) r.MaxY = y; if (d > r.MaxDelta) r.MaxDelta = d; var lum = (db[i] * 299 + db[i+1] * 587 + db[i+2] * 114) / 1000; if (lum > r.MaxLum) r.MaxLum = lum; if (lum >= 200) r.Bright++; }
        return r;
    }
    private string LayerDump(string tag, LevelScene level, LevelRuntime rt, ParticleStateLayer layer)
    {
        var items = new List<ParticleRenderItem>(); if (rt.WhackPows.Count > 0) rt.WhackPows[0].FillRenderItems(items);
        var it = items.Count > 0 ? items[0] : default;
        var s = $"[{tag}] frames={_frames} tick={rt.Tick} btick={rt.BattleTick} powCount={rt.WhackPows.Count} spawned={rt.WhackPowSpawnCount} layerVis={layer.IsVisibleInTree()} ownVis={layer.Visible} z={layer.ZIndex} absZ={layer.GetGlobalTransform().Origin} pos={layer.Position} globalPos={layer.GlobalPosition} drawn={layer.LastDrawnCount} missing={layer.MissingTextureCount} items={items.Count} item=({it.X:F2},{it.Y:F2}) scale={it.ScaleX:F3} alpha={it.Alpha:F3} mod={layer.Modulate} selfmod={layer.SelfModulate} texmap={(RawField(layer, "_textures") is System.Collections.IDictionary d && d.Count > 0 ? "set" : "empty")} parent={layer.GetParent()?.Name} visRect={layer.GetViewportRect()}";
        GD.Print("R115 LIVE " + s); return s;
    }
    private int _frames;
    public override void _Process(double delta) { _frames++; }
    private async Task RunAsync()
    {
        LevelScene? level = null;
        try
        {
            var boot = await BootAsync("2-5", 15, _seed); level = boot.Level; var rt = boot.Runtime; var audio = boot.Audio;
            var cfg = rt.Plan.WhackAZombie!;
            if (rt.Phase == LevelPhase.Intro) rt.SeekTo(rt.BattleStartTick + (_natural ? 10 : 0));
            var guard = 0; while (rt.Phase != LevelPhase.Battle && guard++ < 30000) rt.Step();
            var layer = Field<ParticleStateLayer>(level, "_whackPowLayer") ?? throw new InvalidOperationException("pow layer null");
            var combat = (IActorCombatBridge)rt.Bridge;
            Check("2-5 battle", rt.Phase == LevelPhase.Battle && rt.WhackAZombieActive, $"phase={rt.Phase} tick={rt.TimelineTick}");
            if (_natural)
            {
                Engine.TimeScale = 1.0;
                var f0 = _frames;
                while (_frames - f0 < 800 && rt.WhackSpawnedTotal == 0) await Frames(1);
                GD.Print($"R115 LIVE natural spawned={rt.WhackSpawnedTotal} btick={rt.BattleTick} frames={_frames}");
                var f1 = _frames;
                ActorSnapshot? nat = null;
                while (_frames - f1 < 300) { await Frames(1); if (rt.BattleTick < 280) continue; nat = combat.SnapshotActors().FirstOrDefault(s => s.IsZombie && s.IsAlive && !s.HasHelmet); if (nat is { } ns && ns.Y < 500) break; }
                GD.Print($"R115 LIVE natural tickAtSelect={rt.BattleTick} frames={_frames}");
                var natZ = nat ?? throw new InvalidOperationException("no natural unhelmeted zombie found");
                GD.Print($"R115 LIVE natural target handle={natZ.Handle} id={natZ.ActorId} pos=({natZ.X:F1},{natZ.Y:F1}) row={natZ.Row}");
                Engine.TimeScale = 0.0; await Frames(2);
                await CaptureAsync($"{_tag}_00_before.png"); LayerDump("before", level, rt, layer); Engine.TimeScale = 1.0;
                var npoint = BodyClickPoint(natZ, cfg);
                GD.Print($"R115 LIVE target handle={natZ.Handle} pos=({natZ.X:F1},{natZ.Y:F1}) click=({npoint.X:F1},{npoint.Y:F1}) row={natZ.Row} layerZ={layer.ZIndex} layerPos={layer.Position} rootPos={level.Position} rootSize={level.Size}");
                var wallClick = Time.GetTicksMsec();
                Click(level, npoint);
                LayerDump("click", level, rt, layer);
                var powRef = rt.WhackPows.Count > 0 ? rt.WhackPows[0] : null;
                if (_stallMs > 0) { GD.Print($"R115 LIVE stall begin ms={_stallMs}"); System.Threading.Thread.Sleep(_stallMs); GD.Print($"R115 LIVE stall end wallMs={Time.GetTicksMsec() - wallClick}"); }
                for (var nf = 1; nf <= 8; nf++) { await Frames(1); var wl = Time.GetTicksMsec(); var pow = rt.WhackPows.Count > 0 ? rt.WhackPows[0] : null; var itms = new List<ParticleRenderItem>(); pow?.FillRenderItems(itms); GD.Print($"R115 LIVE FRAME nf={nf} wallMs={wl - wallClick} deltaMs={(nf == 1 ? wl - wallClick : 0)} btick={rt.BattleTick} powAlive={(pow != null && !pow.Finished)} powUpdates={pow?.Updates} live={pow?.LiveParticleCount} items={itms.Count} alpha={(itms.Count > 0 ? itms[0].Alpha : -1):F3} scale={(itms.Count > 0 ? itms[0].ScaleX : -1):F3} drawn={layer.LastDrawnCount} layerVis={layer.IsVisibleInTree()} layerPos={layer.Position} rootPos={level.Position}"); }
                Check("natural hit outcome killed and one pow spawned", rt.WhackLastHammerOutcome == "killed" && rt.WhackPows.Count == 1 && rt.WhackPowSpawnCount == 1, $"outcome={rt.WhackLastHammerOutcome} count={rt.WhackPows.Count} spawned={rt.WhackPowSpawnCount}");
                await Frames(2);
                Engine.TimeScale = 0.0; await Frames(1);
                LayerDump("t2_frozen", level, rt, layer);
                var nvis = await CaptureAsync($"{_tag}_01_hit_t2.png"); layer.Visible = false; await Frames(2); var nhid = await CaptureAsync($"{_tag}_02_hidden.png"); layer.Visible = true;
                if (nvis != null && nhid != null) { var d = DiffImages(nhid, nvis); GD.Print($"R115 LIVE AB pixels={d.Count} bbox=({d.MinX},{d.MinY})-({d.MaxX},{d.MaxY}) center=({d.CX:F2},{d.CY:F2}) size={d.W}x{d.H} maxDelta={d.MaxDelta} maxLum={d.MaxLum} bright={d.Bright}"); }
                Engine.TimeScale = 1.0;
                var retireGuard = 0; while (rt.WhackPows.Count > 0 && retireGuard++ < 300) await Frames(1);
                GD.Print($"R115 LIVE LIFECYCLE retired={rt.WhackPows.Count == 0} updates={powRef?.Updates} finished={powRef?.Finished} presented={powRef?.HasPresentedFirstFrame} guard={retireGuard} wallMs={Time.GetTicksMsec() - wallClick}");
                Check("POW first presented at age 0 and retired after the original 50 updates", powRef != null && powRef.HasPresentedFirstFrame && powRef.Finished && powRef.Updates == 50 && rt.WhackPows.Count == 0 && layer.LastDrawnCount == 0, $"updates={powRef?.Updates} finished={powRef?.Finished} presented={powRef?.HasPresentedFirstFrame} count={rt.WhackPows.Count}");
                return;
            }
            Check("spawn live target", rt.SpawnZombieAtForTest("Z_01", 420f, 2));
            var z = combat.SnapshotActors().First(s => s.IsZombie && s.IsAlive && s.ActorId == "Z_01");
            var point = BodyClickPoint(z, cfg);
            GD.Print($"R115 LIVE target handle={z.Handle} pos=({z.X:F1},{z.Y:F1}) click=({point.X:F1},{point.Y:F1}) row={z.Row} layerZ={layer.ZIndex} layerPos={layer.Position} rootPos={level.Position} rootSize={level.Size}");
            await Frames(2); await CaptureAsync($"{_tag}_00_before.png"); LayerDump("before", level, rt, layer);
            // Real play: TimeScale=1, normal _Process ticks (no manual rt.Step).
            Engine.TimeScale = 1.0;
            var tick0 = rt.BattleTick; await Frames(3); var tick1 = rt.BattleTick;
            Check("real-time ticks advancing before hit", tick1 > tick0, $"battleTick {tick0}->{tick1} frames={_frames}");
            Click(level, point);
            LayerDump("click", level, rt, layer);
            var item0 = level;
            Check("hit outcome killed and one pow spawned", rt.WhackLastHammerOutcome == "killed" && rt.WhackPows.Count == 1 && rt.WhackPowSpawnCount == 1, $"outcome={rt.WhackLastHammerOutcome} count={rt.WhackPows.Count} spawned={rt.WhackPowSpawnCount}");
            for (var f = 1; f <= 26; f++) {
                await Frames(1);
                if (f is 1 or 2 or 3 or 4 or 6 or 8 or 12 or 16 or 20 or 24 or 26) {
                    LayerDump($"f{f}", level, rt, layer);
                    await CaptureAsync($"{_tag}_f{f:00}.png");
                }
            }
            LayerDump("end", level, rt, layer);
            var vis = await CaptureAsync($"{_tag}_99_end.png");
            // frozen-frame visibility A/B if any state remains
            Engine.TimeScale = 0.0; await Frames(1);
            if (rt.WhackPows.Count > 0) {
                var visibleShot = await CaptureAsync($"{_tag}_ab_visible.png"); layer.Visible = false; await Frames(2); var hiddenShot = await CaptureAsync($"{_tag}_ab_hidden.png"); layer.Visible = true;
                if (visibleShot != null && hiddenShot != null) { var d = DiffImages(hiddenShot, visibleShot); GD.Print($"R115 LIVE AB pixels={d.Count} bbox=({d.MinX},{d.MinY})-({d.MaxX},{d.MaxY}) center=({d.CX:F2},{d.CY:F2}) size={d.W}x{d.H} maxDelta={d.MaxDelta} maxLum={d.MaxLum} bright={d.Bright}"); }
            }
        }
        catch (Exception ex) { _failed++; GD.PrintErr("R115 LIVE EXCEPTION " + ex); }
        finally { Engine.TimeScale = 1.0; if (level != null) { level.QueueFree(); await Frames(2); } Finish(); }
    }
}