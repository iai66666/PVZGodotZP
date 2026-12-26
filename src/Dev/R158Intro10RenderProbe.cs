using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Level;
using PVZGodotZP.Presentation.Combat;
using PVZGodotZP.Presentation.Reanim;
using PVZGodotZP.UI;
using PVZGodotZP.UI.Audio;
using PVZGodotZP.UI.Menus;

namespace PVZGodotZP.Dev;

/// <summary>R158 real-window Intro10 render/audio proof. Runs the real Intro10Scene clock;
/// freezes a live hit-particle frame and a live fire-pea frame, diffs screenshot pixels with
/// the real Canvas layers hidden to prove they are actually visible; also asserts the runtime
/// audio bridge stays silent (no combat/plant/impact cues, no chooseyourseeds) while the
/// original overlays own music still plays.</summary>
public partial class R158Intro10RenderProbe : Node2D
{
    private const BindingFlags BF = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;
    private string _outDir = "work/r158-intro10-render"; private string _tag = "r158"; private int _pass, _fail;
    private async Task Frames(int n) { for (var i = 0; i < n; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); }
    private static T Fld<T>(object o, string n) => ((T?)o.GetType().GetField(n, BF)?.GetValue(o)) ?? throw new Exception("field " + n);
    private void Check(string n, bool ok, string d = "") { if (ok) _pass++; else _fail++; var l = (ok ? "R158R PASS " : "R158R FAIL ") + n + (d.Length > 0 ? " | " + d : ""); GD.Print(l); if (!ok) GD.PrintErr(l); }
    private async Task<Image> Shot(string name)
    {
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        var img = GetViewport().GetTexture()?.GetImage() ?? throw new Exception("viewport");
        var p = Path.Combine(_outDir, _tag + "_" + name + ".png");
        GD.Print($"R158R SHOT {name} {img.GetWidth()}x{img.GetHeight()} save={img.SavePng(p)}");
        return img;
    }
    private static int Diff(Image a, Image b, out int x0, out int y0, out int x1, out int y1)
    {
        x0 = 99999; y0 = 99999; x1 = -1; y1 = -1; var count = 0;
        var w = Math.Min(a.GetWidth(), b.GetWidth()); var h = Math.Min(a.GetHeight(), b.GetHeight());
        for (var y = 0; y < h; y++)
            for (var x = 0; x < w; x++)
            {
                var p = a.GetPixel(x, y); var q = b.GetPixel(x, y);
                if (MathF.Abs(p.R - q.R) + MathF.Abs(p.G - q.G) + MathF.Abs(p.B - q.B) + MathF.Abs(p.A - q.A) > 0.06f)
                { count++; if (x < x0) x0 = x; if (y < y0) y0 = y; if (x > x1) x1 = x; if (y > y1) y1 = y; }
            }
        return count;
    }
    public override void _Ready()
    {
        foreach (var a in OS.GetCmdlineUserArgs()) { if (a.StartsWith("--out=", StringComparison.Ordinal)) _outDir = Path.GetFullPath(a[6..]); else if (a.StartsWith("--tag=", StringComparison.Ordinal)) _tag = a[6..]; }
        Directory.CreateDirectory(_outDir);
        if (DisplayServer.GetName() == "headless") { GD.PrintErr("R158R ABORT: real window required"); GetTree().Quit(2); return; }
        _ = RunAsync();
    }
    private async Task RunAsync()
    {
        try
        {
            Engine.TimeScale = 1.0; MenuSettings.EnsureLoaded();
            GD.Print($"R158R START tag={_tag} viewport={GetViewport().GetVisibleRect().Size} window={DisplayServer.WindowGetSize()} wide={MenuSettings.Widescreen16x9}");
            var scene = GD.Load<PackedScene>("res://src/Scenes/Intro10Scene.tscn").Instantiate<Intro10Scene>();
            AddChild(scene); await Frames(3);
            var rt = Fld<LevelRuntime>(scene, "_runtime"); var audio = Fld<LevelAudioBridge>(scene, "_audio"); var root = Fld<Node2D>(scene, "_entityRoot");
            var hitLayers = Fld<ProjectileParticleLayer[]>(scene, "_hitParticleRowLayers");
            var director = AudioDirector.Instance;
            var seenTracks = new HashSet<string>(); var sawChoose = false; var sawWatery = false;
            if (director?.CurrentMusic?.Track is { } initialTrack) seenTracks.Add(initialTrack);
            GD.Print($"R158R START state handles={rt.Intro10Handles.Count} handleLayerChild={hitLayers.Length} audioAvailable={audio.Available} cueLog={audio.CueLog.Count} track={director?.CurrentMusic?.Track}");

            bool hitTested = false, fireTested = false, impactTested = false;
            int hitDiff = 0, fireDiff = 0, impactDiff = 0;
            string hitDetail = "none", fireDetail = "none", impactDetail = "none";
            int maxEffects = 0, activeFrames = 0, fireFrames = 0, impactFrames = 0, maxCue = 0;
            int firstFireTick = -1, firstImpactTick = -1;
            float hitWorldX = 0, hitWorldY = 0;
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var frames = 0;
            while (sw.ElapsedMilliseconds < 25000 && scene.CutsceneTimeMs < 13700)
            {
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                frames++;
                var trackNow = director?.CurrentMusic?.Track ?? "";
                if (trackNow.Length > 0) seenTracks.Add(trackNow);
                if (trackNow == "chooseyourseeds") sawChoose = true;
                if (trackNow == "waterygraves") sawWatery = true;
                maxCue = Math.Max(maxCue, audio.CueLog.Count);
                var t = scene.CutsceneTimeMs;
                var pe = rt.ProjectileParticles;
                if (root.Visible && pe.ActiveEffects > 0)
                {
                    activeFrames++; maxEffects = Math.Max(maxEffects, pe.ActiveEffects);
                    var items = pe.RenderItems;
                    if (!hitTested && t >= 6200 && items.Count > 0 && items.Any(i => i.Alpha > 0.05f && (i.Y < 225f || i.Y > 405f)))
                    {
                        var snap = items.Select(i => i).ToList();
                        var candidate = snap.Where(i => i.Alpha > 0.05f && (i.Y < 225f || i.Y > 405f)).OrderByDescending(i => i.Alpha).First();
                        hitWorldX = candidate.X; hitWorldY = candidate.Y;
                        Engine.TimeScale = 0.0; scene.ProcessMode = ProcessModeEnum.Disabled; await Frames(2);
                        var imgWith = await Shot("hit_particles_visible");
                        foreach (var l in hitLayers) l.Visible = false;
                        await Frames(2);
                        var imgWithout = await Shot("hit_particles_layer_hidden");
                        foreach (var l in hitLayers) l.Visible = true;
                        hitDiff = Diff(imgWith, imgWithout, out var hx0, out var hy0, out var hx1, out var hy1);
                        hitDetail = $"t={t} items={snap.Count} candidate=({candidate.X:F1},{candidate.Y:F1}) tex={candidate.Texture} row={candidate.Row} a={candidate.Alpha:F2} diffPx={hitDiff} bbox=({hx0},{hy0})-({hx1},{hy1}) layerInTree={hitLayers.All(l => l.IsVisibleInTree())} layerZ=[{string.Join(",", hitLayers.Select(l => l.ZIndex))}]";
                        GD.Print("R158R HITFRAME " + hitDetail);
                        if (hitDiff > 0) hitTested = true;
                        scene.ProcessMode = ProcessModeEnum.Always; Engine.TimeScale = 1.0; await Frames(1);
                    }
                }
                var fires = rt.Projectiles.OfType<FirePeaProjectile>().ToArray();
                if (fires.Length > 0) fireFrames++;
                var firePlayers = root.GetChildren().OfType<ReanimPlayer>().Where(p => p.Name.ToString().StartsWith("FirePeaProjectile_", StringComparison.Ordinal)).ToList();
                if (root.Visible && firePlayers.Count > 0)
                {
                    if (firstFireTick < 0) firstFireTick = t;
                }
                if (!fireTested && root.Visible && t >= 6200 && fires.Any(f => f.X > 0f && f.X < 800f && (f.Y < 225f || f.Y > 405f)))
                {
                    var f = fires.First(f => f.X > 0f && f.X < 800f && (f.Y < 225f || f.Y > 405f));
                    var targetName = $"FirePeaProjectile_{f.Id}";
                    var player = root.GetChildren().OfType<ReanimPlayer>().FirstOrDefault(p => p.Name == targetName);
                    Engine.TimeScale = 0.0; scene.ProcessMode = ProcessModeEnum.Disabled; await Frames(2);
                    var imgWith = await Shot("firepea_visible");
                    var only = player != null && GodotObject.IsInstanceValid(player) ? player : null;
                    if (only != null) only.Visible = false;
                    await Frames(2);
                    var imgWithout = await Shot("firepea_layer_hidden");
                    if (only != null && GodotObject.IsInstanceValid(only)) only.Visible = true;
                    fireDiff = Diff(imgWith, imgWithout, out var fx0, out var fy0, out var fx1, out var fy1);
                    fireDetail = $"t={t} aliveFirePeas={fires.Length} id={f.Id} x={f.X:F1} y={f.Y:F1} row={f.Row} elapsed={f.FireElapsedTicks} rate={f.FireAnimRate:F1} playerFound={(player != null)} nodeVisible={player?.Visible} anim={player?.CurrentAnimation?.Name} frames={player?.CurrentAnimation?.FrameCount} pos={(player == null ? "-" : player.Position.ToString())} scale={(player == null ? "-" : player.Scale.ToString())} diffPx={fireDiff} bbox=({fx0},{fy0})-({fx1},{fy1})";
                    GD.Print("R158R FIREFRAME " + fireDetail);
                    var playerNow = GodotObject.IsInstanceValid(player) ? player : null;
                    var playerVisibleNow = playerNow != null && GodotObject.IsInstanceValid(playerNow) && playerNow.Visible;
                    if (fireDiff > 0 && playerVisibleNow) fireTested = true;
                    scene.ProcessMode = ProcessModeEnum.Always; Engine.TimeScale = 1.0; await Frames(1);
                }
                var impacts = rt.FireImpacts;
                if (root.Visible && impacts.Count > 0)
                {
                    impactFrames++;
                    if (firstImpactTick < 0) firstImpactTick = t;
                    var impactPlayers = root.GetChildren().OfType<ReanimPlayer>().Where(p => p.Name.ToString().StartsWith("FireballImpact_", StringComparison.Ordinal)).ToList();
                    if (!impactTested && t >= 6200 && impactPlayers.Count > 0)
                    {
                        Engine.TimeScale = 0.0; scene.ProcessMode = ProcessModeEnum.Disabled; await Frames(2);
                        var imgWith = await Shot("fire_impact_visible");
                        // R159: FireImpactEffects now advance and expire, so pick the YOUNGEST live
                        // impact (largest visible flames); oldest may be on its last tiny frame.
                        var youngState = impacts.OrderBy(s => s.AgeTicks).First();
                        var firstImpact = impactPlayers.FirstOrDefault(p => p.Name == $"FireballImpact_{youngState.Serial}") ?? impactPlayers[0];
                        firstImpact.Visible = false;
                        await Frames(2);
                        var imgWithout = await Shot("fire_impact_hidden");
                        firstImpact.Visible = true;
                        impactDiff = Diff(imgWith, imgWithout, out var ix0, out var iy0, out var ix1, out var iy1);
                        impactDetail = $"t={t} runtimeImpacts={impacts.Count} nodeCount={impactPlayers.Count} pick={firstImpact.Name} age={youngState.AgeTicks} animTime={youngState.AnimTime:F3}:{firstImpact.CurrentAnimation?.Name}:{firstImpact.CurrentAnimation?.FrameCount}f:pos={firstImpact.Position} scale={firstImpact.Scale} cursor={firstImpact.Cursor:F2} diffPx={impactDiff} bbox=({ix0},{iy0})-({ix1},{iy1})";
                        GD.Print("R158R IMPACTFRAME " + impactDetail);
                        if (impactDiff > 0) impactTested = true;
                        scene.ProcessMode = ProcessModeEnum.Always; Engine.TimeScale = 1.0; await Frames(1);
                    }
                }
                if (hitTested && fireTested && impactTested) { /* keep running for audio/music observations until 13700 */ }
            }
            var cueTotal = audio.CueLog.Count;
            GD.Print($"R158R RESULT tag={_tag} frames={frames} t={scene.CutsceneTimeMs} activeParticleFrames={activeFrames} maxEffects={maxEffects} hitTested={hitTested} fireFrames={fireFrames} firstFireTick={firstFireTick} firstImpactTick={firstImpactTick} impactFrames={impactFrames} cueLogCount={cueTotal} maxCueLog={maxCue} tracksSeen=[{string.Join(",", seenTracks)}] sawChoose={sawChoose} sawWatery={sawWatery} currentTrack={director?.CurrentMusic?.Track}");
            Check("hit particles are actually drawn in the real Intro10 window: identical frozen frame differs only when the real projectile-particle layers are hidden", hitTested && hitDiff > 20, hitDetail);
            Check("fire pea is actually drawn in the real Intro10 window (live REANIM_FIRE_PEA body): frozen frame differs when fire-pea nodes hidden", fireTested && fireDiff > 20, fireDetail);
            Check("fireball impact reanim exists and is actually drawn in the real Intro10 window", impactTested && impactDiff > 20, impactDetail);
            Check("Intro10 runtime audio bridge is silent for the whole cutscene: CueLog stays empty (no shoot/hit/plant/impact cues)", cueTotal == 0 && maxCue == 0, $"cueTotal={cueTotal} maxCue={maxCue}");
            Check("underlying LevelAudioBridge has Available=true but its silent gate is on", audio.Available && Fld<bool>(audio, "_silentOutput"), $"available={audio.Available} silent={Fld<bool>(audio, "_silentOutput")}");
            Check("original cutscene music waterygraves still plays during Intro10; chooseyourseeds preview/chooser music never plays", sawWatery && !sawChoose, $"tracksSeen=[{string.Join(",", seenTracks)}] sawWatery={sawWatery} sawChoose={sawChoose} current={director?.CurrentMusic?.Track}");
        }
        catch (Exception e) { _fail++; GD.Print("R158R EXCEPTION " + e); }
        GD.Print($"R158R SUMMARY tag={_tag} pass={_pass} fail={_fail}");
        await Frames(2); GetTree().Quit(_fail == 0 && _pass > 0 ? 0 : 1);
    }
}
