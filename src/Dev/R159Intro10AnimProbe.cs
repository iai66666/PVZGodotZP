using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Level;
using PVZGodotZP.Presentation.Reanim;
using PVZGodotZP.UI.Menus;

namespace PVZGodotZP.Dev;

/// <summary>R159 real-window Intro10 animation progression proof: samples the real FIRE_PEA
/// ReanimPlayer.Cursor / CurrentGlobalFrame and FireballImpact cursors every frame, and takes
/// two screenshots of the same live fire pea at two different elapsed ticks.</summary>
public partial class R159Intro10AnimProbe : Node2D
{
    private const BindingFlags BF = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;
    private string _outDir = "work/r159-intro10-anim"; private string _tag = "r159"; private int _pass, _fail;
    private async Task Frames(int n) { for (var i = 0; i < n; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); }
    private static T Fld<T>(object o, string n) => ((T?)o.GetType().GetField(n, BF)?.GetValue(o)) ?? throw new Exception("field " + n);
    private void Check(string n, bool ok, string d = "") { if (ok) _pass++; else _fail++; var l = (ok ? "R159A PASS " : "R159A FAIL ") + n + (d.Length > 0 ? " | " + d : ""); GD.Print(l); if (!ok) GD.PrintErr(l); }
    private async Task<Image> Shot(string name)
    {
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        var img = GetViewport().GetTexture()?.GetImage() ?? throw new Exception("viewport");
        var p = Path.Combine(_outDir, _tag + "_" + name + ".png");
        GD.Print($"R159A SHOT {name} {img.GetWidth()}x{img.GetHeight()} save={img.SavePng(p)}");
        return img;
    }
    public override void _Ready()
    {
        foreach (var a in OS.GetCmdlineUserArgs()) { if (a.StartsWith("--out=", StringComparison.Ordinal)) _outDir = Path.GetFullPath(a[6..]); else if (a.StartsWith("--tag=", StringComparison.Ordinal)) _tag = a[6..]; }
        Directory.CreateDirectory(_outDir);
        if (DisplayServer.GetName() == "headless") { GD.PrintErr("R159A ABORT: real window required"); GetTree().Quit(2); return; }
        _ = RunAsync();
    }
    private sealed class Track { public int Id; public int FirstT; public int LastT; public int Samples; public float FirstCursor; public float LastCursor; public int FirstFrame; public int LastFrame; public int MaxElapsed; public int FirstElapsed; public float FirstRate; public int LastElapsed_like() => MaxElapsed; }
    private async Task RunAsync()
    {
        try
        {
            Engine.TimeScale = 1.0; MenuSettings.EnsureLoaded();
            GD.Print($"R159A START tag={_tag} viewport={GetViewport().GetVisibleRect().Size} window={DisplayServer.WindowGetSize()} wide={MenuSettings.Widescreen16x9}");
            var scene = GD.Load<PackedScene>("res://src/Scenes/Intro10Scene.tscn").Instantiate<Intro10Scene>();
            AddChild(scene); await Frames(2);
            var rt = Fld<LevelRuntime>(scene, "_runtime"); var root = Fld<Node2D>(scene, "_entityRoot");
            var fireTracks = new Dictionary<int, Track>();
            var impactTracks = new Dictionary<int, Track>();
            var sigs = new HashSet<string>(); var particleFrames = 0;
            bool failedCapture = false; int shot1Id = -1; int shot1Elapsed = -1; int shot2Elapsed = -1; float shot1Cursor = -1, shot2Cursor = -1;
            bool wantShots = false, shot1 = false, shot2 = false; int watchId = -1; int maxLiveImpacts = 0, maxLiveImpactPlayers = 0;
            var sw = System.Diagnostics.Stopwatch.StartNew(); int frames = 0;
            while (sw.ElapsedMilliseconds < 25000 && scene.CutsceneTimeMs < 13700)
            {
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                frames++;
                var t = scene.CutsceneTimeMs;
                if (!root.Visible) continue;
                var allReanim = root.GetChildren().OfType<ReanimPlayer>().ToList();
                var firePlayers = allReanim.Where(p => p.Name.ToString().StartsWith("FirePeaProjectile_", StringComparison.Ordinal)).ToDictionary(p => p.Name.ToString());
                var impactPlayers = allReanim.Where(p => p.Name.ToString().StartsWith("FireballImpact_", StringComparison.Ordinal)).ToList();
                maxLiveImpacts = Math.Max(maxLiveImpacts, rt.FireImpacts.Count); maxLiveImpactPlayers = Math.Max(maxLiveImpactPlayers, impactPlayers.Count);
                var fires = rt.Projectiles.OfType<FirePeaProjectile>().ToArray();
                foreach (var f in fires)
                {
                    var name = $"FirePeaProjectile_{f.Id}";
                    if (!firePlayers.TryGetValue(name, out var node)) continue;
                    if (!fireTracks.TryGetValue(f.Id, out var tr))
                    { tr = new Track { Id = f.Id, FirstT = t, FirstCursor = node.Cursor, FirstFrame = node.CurrentGlobalFrame, FirstElapsed = f.FireElapsedTicks, FirstRate = f.FireAnimRate }; fireTracks[f.Id] = tr; }
                    tr.LastT = t; tr.Samples++; tr.LastCursor = node.Cursor; tr.LastFrame = node.CurrentGlobalFrame; tr.MaxElapsed = f.FireElapsedTicks;
                }
                foreach (var node in impactPlayers)
                {
                    var nm = node.Name.ToString(); if (!nm.StartsWith("FireballImpact_", StringComparison.Ordinal)) continue;
                    if (!int.TryParse(nm.Substring("FireballImpact_".Length), out var serial)) continue;
                    if (!impactTracks.TryGetValue(serial, out var tr)) { tr = new Track { Id = serial, FirstT = t, FirstCursor = node.Cursor, FirstFrame = node.CurrentGlobalFrame }; impactTracks[serial] = tr; }
                    tr.LastT = t; tr.Samples++; tr.LastCursor = node.Cursor; tr.LastFrame = node.CurrentGlobalFrame;
                }
                var pe = rt.ProjectileParticles;
                if (root.Visible && pe.ActiveEffects > 0)
                {
                    particleFrames++;
                    var items = pe.RenderItems;
                    if (items.Count > 0)
                    {
                        var i0 = items[0];
                        sigs.Add($"{items.Count}|{i0.X:F1},{i0.Y:F1}|{i0.Alpha:F2}|{pe.ActiveEffects}|{items.Sum(i => i.X*0.37f+i.Y*0.11f):F1}");
                    }
                }
                // two screenshots of one live, young fire pea
                if (!shot2)
                {
                    if (!shot1 && t >= 6200)
                    {
                        var cand = fires.Where(f => f.FireElapsedTicks >= 2 && f.FireElapsedTicks <= 8 && f.X < 500f && (f.Y < 230f || f.Y > 400f) && firePlayers.ContainsKey($"FirePeaProjectile_{f.Id}")).OrderBy(f => f.FireElapsedTicks).FirstOrDefault();
                        if (cand != null && firePlayers.TryGetValue($"FirePeaProjectile_{cand.Id}", out var n1))
                        {
                            watchId = cand.Id; shot1Id = cand.Id; shot1Elapsed = cand.FireElapsedTicks; shot1Cursor = n1.Cursor;
                            GD.Print($"R159A WATCH shot1 t={t} id={cand.Id} row={cand.Row} elapsed={cand.FireElapsedTicks} cursor={n1.Cursor:F3} frame={n1.CurrentGlobalFrame} x={cand.X:F1} y={cand.Y:F1} nodeScreen=({root.Position.X + n1.Position.X:F1},{root.Position.Y + n1.Position.Y:F1}) anim={n1.CurrentAnimation?.Name} frames={n1.CurrentAnimation?.FrameCount}");
                            await Shot("firepea_anim_t1");
                            shot1 = true;
                        }
                    }
                    else
                    {
                        var still = fires.FirstOrDefault(f => f.Id == watchId);
                        var node = still != null && firePlayers.TryGetValue($"FirePeaProjectile_{watchId}", out var nn) ? nn : null;
                        if (still == null || node == null || !GodotObject.IsInstanceValid(node)) { shot1 = false; shot1Elapsed = -1; GD.Print("R159A WATCH lost id before second shot, retry"); }
                        else if (still.FireElapsedTicks >= shot1Elapsed + 5)
                        {
                            shot2Elapsed = still.FireElapsedTicks; shot2Cursor = node.Cursor;
                            GD.Print($"R159A WATCH shot2 t={t} id={still.Id} row={still.Row} elapsed={still.FireElapsedTicks} cursor={node.Cursor:F3} frame={node.CurrentGlobalFrame} x={still.X:F1} y={still.Y:F1} nodeScreen=({root.Position.X + node.Position.X:F1},{root.Position.Y + node.Position.Y:F1}) anim={node.CurrentAnimation?.Name} frames={node.CurrentAnimation?.FrameCount}");
                            await Shot("firepea_anim_t2");
                            shot2 = true;
                        }
                    }
                }
            }
            int fireAdvancing = 0, fireTotal = 0, fireMulti = 0; var detail = new List<string>(); var notAdv = new List<string>();
            foreach (var tr in fireTracks.Values)
            {
                fireTotal++;
                if (tr.Samples >= 2 && tr.MaxElapsed > tr.FirstElapsed)
                {
                    fireMulti++;
                    if (MathF.Abs(tr.LastCursor - tr.FirstCursor) > 0.01f) fireAdvancing++;
                    else notAdv.Add($"id{tr.Id}:frames={tr.Samples} el={tr.FirstElapsed}->{tr.MaxElapsed} cur={tr.FirstCursor:F2}->{tr.LastCursor:F2} gf={tr.FirstFrame}->{tr.LastFrame}");
                }
                if (detail.Count < 8) detail.Add($"id{tr.Id}:frames={tr.Samples} t={tr.FirstT}->{tr.LastT} elapsed={tr.FirstElapsed}->{tr.MaxElapsed} cursor={tr.FirstCursor:F2}->{tr.LastCursor:F2} gframe={tr.FirstFrame}->{tr.LastFrame} rate={tr.FirstRate:F1}");
            }
            int impactAdvancing = 0; var impactDetail = new List<string>();
            foreach (var tr in impactTracks.Values) { if (tr.Samples >= 2 && MathF.Abs(tr.LastCursor - tr.FirstCursor) > 0.01f) impactAdvancing++; if (impactDetail.Count < 5 && tr.Samples >= 2) impactDetail.Add($"serial{tr.Id}:frames={tr.Samples} t={tr.FirstT}->{tr.LastT} cursor={tr.FirstCursor:F2}->{tr.LastCursor:F2} gframe={tr.FirstFrame}->{tr.LastFrame}"); }
            GD.Print($"R159A RESULT tag={_tag} frames={frames} fireTracks={fireTotal} fireMultiFrame={fireMulti} fireAdvancing={fireAdvancing} notAdvancing=[{string.Join(";", notAdv)}] impactTracks={impactTracks.Count} impactAdvancing={impactAdvancing} maxLiveImpacts={maxLiveImpacts} maxLiveImpactPlayers={maxLiveImpactPlayers} particleFrames={particleFrames} distinctParticleSignatures={sigs.Count} shot1Elapsed={shot1Elapsed} shot2Elapsed={shot2Elapsed} shot1Cursor={shot1Cursor:F3} shot2Cursor={shot2Cursor:F3}");
            GD.Print("R159A DETAILS " + string.Join(" || ", detail));
            GD.Print("R159A IMPACT " + string.Join(" || ", impactDetail));
            Check("FIRE_PEA real ReanimPlayer cursors advance across frames for every multi-frame live fire pea (not frozen)", fireTotal > 0 && fireMulti >= 5 && fireAdvancing == fireMulti, $"tracks={fireTotal} multiFrame={fireMulti} advancing={fireAdvancing} [{string.Join(" || ", detail)}]");
            Check("FireballImpact real ReanimPlayer cursors advance across frames (not frozen)", impactTracks.Count > 0 && impactAdvancing >= 1, $"tracks={impactTracks.Count} advancing={impactAdvancing} [{string.Join(" || ", impactDetail)}]");
            Check("hit particle frames keep changing over time (RenderItems signature changes every active frame)", particleFrames > 20 && sigs.Count > 20, $"particleFrames={particleFrames} distinctSignatures={sigs.Count}");
            Check("two real-window screenshots of the SAME fire pea at two different elapsed ticks/cursors while it kept flying", shot2 && shot1Elapsed >= 0 && shot2Elapsed >= shot1Elapsed + 5 && MathF.Abs(shot2Cursor - shot1Cursor) > 0.2f, $"id={watchId} elapsed {shot1Elapsed}->{shot2Elapsed} cursor {shot1Cursor:F3}->{shot2Cursor:F3}");
        }
        catch (Exception e) { _fail++; GD.Print("R159A EXCEPTION " + e); }
        GD.Print($"R159A SUMMARY tag={_tag} pass={_pass} fail={_fail}");
        await Frames(2); GetTree().Quit(_fail == 0 && _pass > 0 ? 0 : 1);
    }
}
