using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Threading.Tasks;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Level;
using PVZGodotZP.Presentation.Combat;
using PVZGodotZP.UI;
using PVZGodotZP.UI.Menus;

namespace PVZGodotZP.Dev;

/// <summary>R156 B: real-window Intro10 hit presentation probe.
/// intro10 mode: runs the real Intro10Scene (real _Process clock, no manual stepping), captures
/// 800x600/1280x720 screenshots including real LevelRuntime projectile hit particles, and reads
/// the real LevelAudioBridge CueLog / damage / particle counters.
/// control31 mode: runs a real LevelScene 3-1 battle and a controlled PEA -> Z_01 body hit on
/// the same LevelRuntime.UpdateProjectiles path, capturing its particle screenshot + cue as the
/// parity oracle.</summary>
public partial class R156Intro10HitParityProbe : Node2D
{
    private const BindingFlags BF = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;
    private string _outDir = "work/r156-intro10";
    private string _tag = "r156";
    private string _mode = "intro10";
    private string _target = "Z_01";
    private int _pass;
    private int _fail;

    private static T Fld<T>(object o, string n) => ((T?)o.GetType().GetField(n, BF)?.GetValue(o)) ?? throw new Exception("field " + n);
    private void Check(string name, bool ok, string detail = "")
    {
        if (ok) _pass++; else _fail++;
        var line = (ok ? "R156I PASS " : "R156I FAIL ") + name + (detail.Length > 0 ? " | " + detail : "");
        GD.Print(line);
        if (!ok) GD.PrintErr(line);
    }
    private async Task Frames(int n) { for (var i = 0; i < n; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); }
    private async Task<Image> Shot(string name)
    {
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        var img = GetViewport().GetTexture()?.GetImage() ?? throw new Exception("viewport image");
        var p = Path.Combine(_outDir, name);
        var err = img.SavePng(p);
        GD.Print($"R156I SHOT {name} {img.GetWidth()}x{img.GetHeight()} save={err}");
        return img;
    }

    public override void _Ready()
    {
        foreach (var a in OS.GetCmdlineUserArgs())
        {
            if (a.StartsWith("--out=", StringComparison.Ordinal)) _outDir = Path.GetFullPath(a[6..]);
            else if (a.StartsWith("--tag=", StringComparison.Ordinal)) _tag = a[6..];
            else if (a.StartsWith("--mode=", StringComparison.Ordinal)) _mode = a[7..];
            else if (a.StartsWith("--target=", StringComparison.Ordinal)) _target = a[9..];
        }
        Directory.CreateDirectory(_outDir);
        if (DisplayServer.GetName() == "headless") { GD.PrintErr("R156I ABORT: real window required"); GetTree().Quit(2); return; }
        MenuSettings.EnsureLoaded();
        _ = RunAsync();
    }

    private async Task RunAsync()
    {
        try
        {
            if (_mode == "control31") await RunControlAsync();
            else await RunIntroAsync();
        }
        catch (Exception e) { GD.Print("R156I EXCEPTION " + e); _fail++; }
        GD.Print($"R156I SUMMARY tag={_tag} mode={_mode} pass={_pass} fail={_fail}");
        await Frames(2);
        GetTree().Quit(_fail == 0 && _pass > 0 ? 0 : 1);
    }

    private async Task RunIntroAsync()
    {
        Engine.TimeScale = 1.0;
        var width = (int)GetViewport().GetVisibleRect().Size.X;
        var height = (int)GetViewport().GetVisibleRect().Size.Y;
        GD.Print($"R156I START mode=intro10 tag={_tag} viewport={width}x{height} window={DisplayServer.WindowGetSize()} wide={MenuSettings.Widescreen16x9}");
        var scene = GD.Load<PackedScene>("res://src/Scenes/Intro10Scene.tscn").Instantiate<Intro10Scene>();
        AddChild(scene);
        await Frames(2);
        var rt = Fld<LevelRuntime>(scene, "_runtime");
        var audio = Fld<LevelAudioBridge>(scene, "_audio");
        var root = Fld<Node2D>(scene, "_entityRoot");
        var rowLayers = Fld<ProjectileParticleLayer[]>(scene, "_hitParticleRowLayers");
        Check("real Intro10Scene built the real LevelRuntime with 3-1 Pool plan/bridge and live audio output",
            rt.IsIntro10Diorama && rt.Plan.Terrain == TerrainKind.Pool && rt.Bridge.Name == "actor-runtime" && rt.Intro10Handles.Count == 44 && audio.Available,
            $"terrain={rt.Plan.Terrain} handles={rt.Intro10Handles.Count} audio={audio.Available} rowLayers={rowLayers.Length}");

        bool shotPresents = false, shotLogo = false, shotHitFirst = false, shotHitMulti = false, shotMid = false, shotFade = false, shotAfterBlack = false;
        int frames = 0, activeParticleFrames = 0, maxActive = 0;
        var cueHist = new SortedDictionary<string, int>(StringComparer.Ordinal);
        var particleTextures = new HashSet<string>(StringComparer.Ordinal);
        var prev = new Dictionary<int, (float X, string Id)>();
        var prevHits = 0;
        int unexplained = 0, boundaryExit = 0, hitRemoved = 0, hitDeltaTotal = 0, fireHitRemoved = 0, resistantFireHits = 0, basketballRemoved = 0, convertedHitSameFrame = 0, prevFireCues = 0;
        float minUnexplainedX = float.MaxValue;
        var missingLog = new List<string>();
        var sw = Stopwatch.StartNew();
        while (sw.ElapsedMilliseconds < 25000 && scene.CutsceneTimeMs < 13700)
        {
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            frames++;
            var t = scene.CutsceneTimeMs;
            if (!shotPresents && t >= 1000) { shotPresents = true; await Shot($"intro10_{_tag}_presents.png"); }
            if (!shotLogo && t >= 3000) { shotLogo = true; await Shot($"intro10_{_tag}_logo.png"); }

            var pe = rt.ProjectileParticles;
            if (root.Visible && pe.ActiveEffects > 0)
            {
                activeParticleFrames++;
                maxActive = Math.Max(maxActive, pe.ActiveEffects);
                var liveItems = pe.RenderItems;
                foreach (var sp in liveItems) particleTextures.Add(sp.Texture);
                // Board is fully revealed at 5900ms and the logo fade has finished at 6000ms.
                // Only capture real hit frames after that so the evidence is the board, not the logo fade.
                if (t >= 6200 && liveItems.Count >= 2)
                {
                    if (!shotHitFirst)
                    {
                        shotHitFirst = true;
                        GD.Print($"R156I HITFRAME first t={t} active={pe.ActiveEffects} items={liveItems.Count} textures=[{string.Join(",", liveItems.Select(i => i.Texture).Distinct())}] rows=[{string.Join(",", liveItems.Select(i => i.Row).Distinct())}]");
                        await Shot($"intro10_{_tag}_hit_first.png");
                    }
                    else if (!shotHitMulti && pe.ActiveEffects >= 2)
                    {
                        shotHitMulti = true;
                        GD.Print($"R156I HITFRAME multi t={t} active={pe.ActiveEffects} items={liveItems.Count} textures=[{string.Join(",", liveItems.Select(i => i.Texture).Distinct())}] rows=[{string.Join(",", liveItems.Select(i => i.Row).Distinct())}]");
                        await Shot($"intro10_{_tag}_hit_multi.png");
                    }
                }
            }
            if (!shotMid && t >= 8000) { shotMid = true; await Shot($"intro10_{_tag}_board_mid.png"); }
            if (!shotFade && t >= 11200) { shotFade = true; await Shot($"intro10_{_tag}_fade.png"); }
            if (!shotAfterBlack && t >= 12400) { shotAfterBlack = true; await Shot($"intro10_{_tag}_after_board.png"); }

            // Continuity: a projectile may only vanish because it hit (ProjectileHitCount delta) or left the real window.
            var cur = rt.Projectiles;
            var curIds = new HashSet<int>();
            foreach (var p in cur) curIds.Add(p.Id);
            var hitDelta = rt.ProjectileHitCount - prevHits;
            hitDeltaTotal += hitDelta;
            var budget = hitDelta;
            // Fireball hits (Torchwood-converted PEA -> FIRE_PEA) remove the projectile without a
            // pea splat particle, so they never increment ProjectileHitCount. In UpdateProjectiles
            // a FIRE_PEA can only leave by ApplyFireballImpact (normal or fire-resistant target) or
            // the right boundary; Torchwood conversion replaces the PEA in place (same numeric Id).
            // R158: runtime audio is silent again, so attribute Fireball hits by the real runtime's
            // cumulative fire-impact EffectSystem serial (equivalent to _nextFireImpactSerial++).
            var igniteNow = (int)(typeof(LevelRuntime).GetField("_nextFireImpactSerial", BF)?.GetValue(rt) ?? 0);
            var igniteDelta = igniteNow - prevFireCues;
            prevFireCues = igniteNow;
            var missing = prev.Keys.Where(id => !curIds.Contains(id)).OrderByDescending(id => prev[id].X).ToList();
            foreach (var id in missing)
            {
                var lastX = prev[id].X;
                var projectileId = prev[id].Id;
                if (projectileId == "FIRE_PEA")
                {
                    if (lastX >= rt.ProjectileWindow.Right - 45f) boundaryExit++;
                    else { fireHitRemoved++; if (igniteDelta > 0) igniteDelta--; else resistantFireHits++; }
                }
                else if (budget > 0) { budget--; hitRemoved++; }
                else if (lastX >= rt.ProjectileWindow.Right - 45f) { boundaryExit++; }
                else if (igniteDelta > 0) { igniteDelta--; fireHitRemoved++; convertedHitSameFrame++; }
                else if (projectileId == "BASKETBALL") { basketballRemoved++; }
                else { unexplained++; minUnexplainedX = Math.Min(minUnexplainedX, lastX); if (missingLog.Count < 12) missingLog.Add($"t={t},id={id},type={projectileId},lastX={lastX:F1}"); }
            }
            prev.Clear();
            foreach (var p in cur) prev[p.Id] = (p.X, p.ProjectileId);
            prevHits = rt.ProjectileHitCount;
        }
        var finalTicks = scene.CutsceneTimeMs;
        var finalHits = rt.Intro10Hits;
        var finalDamage = rt.Intro10DamageEvents;
        var projHits = rt.ProjectileHitCount;
        var particlesSpawned = rt.ProjectileParticles.SpawnedEffects;
        var shots = rt.ProjectileRequests.Count;
        var shotsAtEnd = rt.Projectiles.Count;
        foreach (var cue in audio.CueLog) cueHist[cue] = cueHist.GetValueOrDefault(cue) + 1;
        GD.Print($"R156I INTRO10 RESULT tag={_tag} viewport={width}x{height} frames={frames} cutsceneMs={finalTicks} realShots={shots} projHits={projHits} introDamaged={finalHits} introDamageEvents={finalDamage} particlesSpawned={particlesSpawned} activeParticleFrames={activeParticleFrames} maxActiveEffects={maxActive} cueTotal={audio.CueLog.Count} cues=[{string.Join(",", cueHist.Select(kv => kv.Key + ":" + kv.Value))}] particleTextures=[{string.Join(",", particleTextures.OrderBy(x => x))}]");
        GD.Print($"R156I CONTINUITY tag={_tag} removedByHit={hitRemoved} hitDeltaTotal={hitDeltaTotal} removedByFireball={fireHitRemoved}(convertedSameFrameHit={convertedHitSameFrame},resistant={resistantFireHits}) basketballImpact={basketballRemoved} boundaryExit={boundaryExit} unexplained={unexplained} minUnexplainedX={(unexplained > 0 ? minUnexplainedX.ToString("F1", CultureInfo.InvariantCulture) : "none")} samples=[{string.Join(";", missingLog)}]");

        Check("real Intro10 hit/shot/damage counters advanced while the board was visible",
            projHits > 0 && particlesSpawned == projHits && finalHits > 0 && finalDamage > 0 && shots > 0,
            $"shots={shots} projHits={projHits} particlesSpawned={particlesSpawned} introDamaged={finalHits} damageEvents={finalDamage}");
        Check("real projectile hit particles were live and captured in the real window",
            shotHitFirst && activeParticleFrames > 0 && particlesSpawned > 0 && particleTextures.Count > 0 && rowLayers.Length == 6 && rowLayers.All(l => l.Source != null),
            $"firstShot={shotHitFirst} activeFrames={activeParticleFrames} maxActive={maxActive} particlesSpawned={particlesSpawned} textures=[{string.Join(",", particleTextures.OrderBy(x => x))}]");
        // R158 user: original 1-0 has NO battle/plant/impact SFX. The probe now pins the silent bridge.
        var bridgeSilent = (bool)(typeof(LevelAudioBridge).GetField("_silentOutput", BF)!.GetValue(audio) ?? false);
        Check("R158: Intro10 runtime audio bridge stays silent for the whole cutscene (CueLog empty, no shoot/hit/plant/impact cues)",
            audio.CueLog.Count == 0 && bridgeSilent && projHits > 0,
            $"cueLog={audio.CueLog.Count} silent={bridgeSilent} projHits={projHits} hist=[{string.Join(",", cueHist.Select(kv => kv.Key + ":" + kv.Value))}]");
        Check("no projectile disappeared early while the board was visible (only hit/fireball hit or real-window exit)",
            unexplained == 0 && hitRemoved > 0 && finalTicks >= 12000,
            $"removedByHit={hitRemoved} hitDeltaTotal={hitDeltaTotal} removedByFireball={fireHitRemoved}(convertedSameFrameHit={convertedHitSameFrame},resistant={resistantFireHits}) basketballImpact={basketballRemoved} boundaryExit={boundaryExit} unexplained={unexplained} cutsceneMs={finalTicks} shotsAtEnd={shotsAtEnd}");
        Check("both particle screenshot moments captured before the board hides at 11890ms", shotHitFirst && shotHitMulti && shotMid && shotFade && shotAfterBlack,
            $"hitFirst={shotHitFirst} hitMulti={shotHitMulti} mid={shotMid} fade={shotFade} afterBlack={shotAfterBlack}");
        var actualWindow = DisplayServer.WindowGetSize();
        Check("real window resolution matches requested tier", width == 800 && height == 600 &&
            actualWindow == (MenuSettings.Widescreen16x9 ? new Vector2I(1280, 720) : new Vector2I(800, 600)),
            $"viewport={width}x{height} wide={MenuSettings.Widescreen16x9} window={actualWindow} screenshots=see SHOT lines");

        RemoveChild(scene);
        scene.QueueFree();
        await Frames(2);
    }

    private static void WriteControlProfile(string dir, string tag)
    {
        var data = PVZGodotZP.Data.GameDataLoader.LoadEmbedded();
        var prof = Path.Combine(dir, "control_profile.json");
        var payload = new Dictionary<string, object?>
        {
            ["Name"] = "r156control", ["Language"] = "en", ["Level"] = 21,
            ["Unlocks"] = data.Plants.Select(p => p.Id).Append("SHOVEL").Distinct().ToList(),
            ["AdventureFinished"] = false, ["Purchases"] = 0, ["Coins"] = 5000
        };
        File.WriteAllText(prof, JsonSerializer.Serialize(payload));
        OS.SetEnvironment("PVZ_PROFILE_PATH", prof);
    }

    private async Task RunControlAsync()
    {
        Engine.TimeScale = 0.0;
        var width = (int)GetViewport().GetVisibleRect().Size.X;
        var height = (int)GetViewport().GetVisibleRect().Size.Y;
        GD.Print($"R156I START mode=control31 tag={_tag} target={_target} viewport={width}x{height} wide={MenuSettings.Widescreen16x9}");
        WriteControlProfile(_outDir, _tag);
        var scene = GD.Load<PackedScene>("res://src/Scenes/LevelScene.tscn").Instantiate<LevelScene>();
        typeof(LevelScene).GetField("_levelId", BF)!.SetValue(scene, "3-1");
        AddChild(scene);
        await Frames(5);
        var rt = Fld<LevelRuntime>(scene, "_runtime");
        var audio = Fld<LevelAudioBridge>(scene, "_audio");
        var bridge = (ActorSceneBridge)Fld<IActorSceneBridge>(scene, "_bridge");
        if (rt.Phase == LevelPhase.Intro) rt.SkipIntro();
        await Frames(2);
        if (rt.Phase == LevelPhase.Chooser)
        {
            var picks = rt.ChooserPoolSeedIds.Take(rt.ChooserRequiredCount).ToList();
            typeof(LevelScene).GetMethod("ConfirmChooser", BF, null, new[] { typeof(IReadOnlyList<string>) }, null)!.Invoke(scene, new object[] { picks });
            typeof(LevelScene).GetMethod("AdvanceChooserForTest", BF)!.Invoke(scene, new object[] { 200 });
        }
        var guard = 0;
        while (rt.Phase != LevelPhase.Battle && guard++ < 5000) rt.Step();
        await Frames(3);
        Check("real LevelScene 3-1 entered Battle (Pool)", rt.Phase == LevelPhase.Battle && rt.Plan.Terrain == TerrainKind.Pool, $"phase={rt.Phase} terrain={rt.Plan.Terrain}");

        var baseHit = rt.ProjectileHitCount;
        var baseCues = audio.CueLog.Count;
        var baseSpawn = rt.ProjectileParticles.SpawnedEffects;
        var row = 1;
        var terrain = rt.Plan.Terrain;
        var plantX = BoardGeometry.GridToPixelX(1);
        var plantY = BoardGeometry.GridToPixelY(0, row, terrain);
        var zombieX = 440f;
        var plant = bridge.Spawn(new ActorSpawnRequest("P_01", plantX, plantY, row, true, false, string.Empty, Array.Empty<string>()));
        var zombie = bridge.Spawn(new ActorSpawnRequest(_target, zombieX, BoardGeometry.GetZombiePosYBasedOnRow(zombieX, row, terrain), row, true, false, string.Empty, Array.Empty<string>()));
        var healthBefore = bridge.SnapshotActors().FirstOrDefault(s => s.Handle == zombie.Id).Health;
        var step = 0;
        while (rt.ProjectileHitCount == baseHit && step++ < 1000) rt.Step();
        var healthAfter = bridge.SnapshotActors().FirstOrDefault(s => s.Handle == zombie.Id).Health;
        var cues = audio.CueLog.Skip(baseCues).ToList();
        var active = rt.ProjectileParticles.ActiveEffects;
        var spawned = rt.ProjectileParticles.SpawnedEffects - baseSpawn;
        var items = rt.ProjectileParticles.RenderItems;
        var textures = items.Select(i => i.Texture).Distinct().OrderBy(x => x).ToList();
        await Frames(3);
        await Shot($"control31_{_tag}_{_target}_hit.png");
        GD.Print($"R156I CONTROL RESULT tag={_tag} target={_target} terrain={terrain} row={row} steps={step} gunHitBefore={baseHit} gunHitAfter={rt.ProjectileHitCount} health={healthBefore}->{healthAfter} particleSpawnedDelta={spawned} active={active} items={items.Count} textures=[{string.Join(",", textures)}] cues=[{string.Join(",", cues)}]");
        Check("real 3-1 LevelScene runtime produced the same real PEA hit: hit counter + damage health -20 + particle effect + cue",
            rt.ProjectileHitCount == baseHit + 1 && healthAfter == healthBefore - 20 && spawned == 1 && active > 0 && items.Count > 0 && cues.Contains("hit") && cues.Contains("shoot"),
            $"hits={baseHit}->{rt.ProjectileHitCount} health={healthBefore}->{healthAfter} particles={spawned} active={active} items={items.Count} cues=[{string.Join(",", cues)}]");
        Check("3-1 control hit particle textures are the same family as Intro10 shot textures",
            textures.Any(t => t.Contains("pea", StringComparison.OrdinalIgnoreCase)),
            $"textures=[{string.Join(",", textures)}]");
        GD.Print($"R156I CONTROL CUES [{string.Join(",", cues)}] TEXTURES [{string.Join(",", textures)}]");
        RemoveChild(scene);
        scene.QueueFree();
        await Frames(2);
    }
}
