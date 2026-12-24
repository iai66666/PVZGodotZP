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
using PVZGodotZP.Presentation.Combat;
using PVZGodotZP.Presentation.Reanim;

namespace PVZGodotZP.Dev;

/// <summary>
/// r65 grave-rise probe. Drives the real LevelScene/LevelRuntime:
///  * 2-1/2-2 normal night: only the true last wave schedules the 200-tick grave pass;
///    eligible live stones (counter>=100) spawn one weighted NORMAL/CONE each; 150-tick
///    phase (100 ticks clamped at -200, 50 ticks -200..0), horizontal body clip, advancing
///    walk gait without X movement, gravestone_rumble Foley and 100 Hz zombie_rise particles.
///  * 2-5 Whack-a-Zombie: every group in every wave (incl. final) rises with phaseCounter=50,
///    speed roll, dirt_rise Foley and whack_a_zombie_rise particles.
/// Windowed runs capture real viewport snapshots at the rising ticks.
/// </summary>
public partial class GraveRiseR65Probe : Node
{
    private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;
    private static readonly FieldInfo ActorsField = typeof(ActorSceneBridge).GetField("_actors", Flags)
        ?? throw new InvalidOperationException("ActorSceneBridge._actors missing");
    private string _outDir = "work/r65-grave-rise/out";
    private bool _wantVisuals;
    private string _only = "all";
    private int _passed;
    private int _failed;
    private int _captures;
    private bool _finished;

    private static object? RawField(object target, string name) => target.GetType().GetField(name, Flags)?.GetValue(target);
    private static T? Field<T>(object target, string name) where T : class => RawField(target, name) as T;
    private static object? Call(object target, string name, params object?[] args) =>
        (target.GetType().GetMethod(name, Flags) ?? throw new InvalidOperationException("method " + name + " missing")).Invoke(target, args);
    private static void SetField(object target, string name, object? value) =>
        (target.GetType().GetField(name, Flags) ?? throw new InvalidOperationException("field " + name + " missing")).SetValue(target, value);
    private static string AbsolutePath(string path) => Path.IsPathRooted(path)
        ? Path.GetFullPath(path)
        : Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), path));
    private static Actor? ActorNodeFor(ActorSceneBridge bridge, long handle) =>
        ActorsField.GetValue(bridge) is IDictionary dict && dict[handle] is Actor actor ? actor : null;

    private void Check(string name, bool condition, string detail = "")
    {
        if (condition)
        {
            _passed++;
            GD.Print("R65 GRAVE PASS " + name + (detail.Length > 0 ? " detail=" + detail : string.Empty));
        }
        else
        {
            _failed++;
            GD.PrintErr("R65 GRAVE FAIL " + name + " detail=" + detail);
        }
    }

    private async Task NextFrames(int count = 1)
    {
        for (var i = 0; i < count; i++)
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    public override void _Ready()
    {
        ProcessPriority = 100;
        foreach (var raw in OS.GetCmdlineUserArgs())
        {
            if (raw.StartsWith("--r65-out=", StringComparison.Ordinal))
                _outDir = raw["--r65-out=".Length..];
            else if (raw == "--r65-visual")
                _wantVisuals = true;
            else if (raw.StartsWith("--r65-only=", StringComparison.Ordinal))
                _only = raw["--r65-only=".Length..];
        }
        _outDir = _outDir.Replace('\\', '/');
        var abs = AbsolutePath(_outDir);
        Directory.CreateDirectory(abs);
        Directory.CreateDirectory(Path.Combine(abs, "profiles"));
        _outDir = abs;
        GD.Print($"R65 GRAVE PROBE start out={_outDir} display={DisplayServer.GetName()} visual={_wantVisuals}");
        _ = RunAsync();
    }

    private void Finish()
    {
        if (_finished) return;
        _finished = true;
        GD.Print($"R65 GRAVE SUMMARY pass={_passed} fail={_failed} captures={_captures}");
        GetTree().Quit(_failed == 0 ? 0 : 1);
    }

    private string WriteProfile(string fileName, int level)
    {
        var data = GameDataLoader.LoadEmbedded();
        var unlocks = data.Plants.Select(plant => plant.Id).Append("SHOVEL").Distinct().ToList();
        var payload = new Dictionary<string, object?>
        {
            ["Name"] = "GraveRiseR65Probe", ["Language"] = "en", ["Level"] = level,
            ["Unlocks"] = unlocks, ["AdventureFinished"] = false, ["Purchases"] = 0,
        };
        var path = Path.Combine(_outDir, "profiles", fileName + ".json");
        File.WriteAllText(path, JsonSerializer.Serialize(payload, new JsonSerializerOptions { WriteIndented = true }));
        return path;
    }

    private async Task<(LevelScene Level, LevelRuntime Runtime, LevelAudioBridge Audio)> BootAsync(string levelId, int profileLevel, uint seed)
    {
        OS.SetEnvironment("PVZ_PROFILE_PATH", WriteProfile("profile_r65_" + levelId.Replace('-', '_') + "_" + seed, profileLevel));
        Engine.TimeScale = 0.0;
        GetTree().Paused = false;
        var packed = GD.Load<PackedScene>("res://src/Scenes/LevelScene.tscn")
                     ?? throw new InvalidOperationException("LevelScene.tscn missing");
        var level = packed.Instantiate<LevelScene>();
        typeof(LevelScene).GetField("_levelId", Flags)!.SetValue(level, levelId);
        typeof(LevelScene).GetField("_seed", Flags)!.SetValue(level, seed);
        AddChild(level);
        await NextFrames(2);
        var runtime = Field<LevelRuntime>(level, "_runtime") ?? throw new InvalidOperationException("LevelRuntime missing for " + levelId);
        var audio = Field<LevelAudioBridge>(level, "_audio") ?? throw new InvalidOperationException("LevelAudioBridge missing");
        return (level, runtime, audio);
    }

    private static int AdvanceToBattle(LevelRuntime runtime)
    {
        var guard = 0;
        while (runtime.Phase != LevelPhase.Battle && guard++ < 60000)
        {
            if (runtime.Phase == LevelPhase.Chooser)
            {
                var need = Math.Max(1, runtime.ChooserRequiredCount);
                runtime.ConfirmChooser(runtime.ChooserPoolSeedIds.Take(need).ToList());
                continue;
            }
            if (runtime.Phase is LevelPhase.Won or LevelPhase.Lost)
                break;
            // r67: 2-1/2-2 Dave first-run dialogue and 2-5 whack 401..406 freeze the intro.
            // Consume the pending Dave script via the documented dev helper, then drive the
            // real shifted timeline (2500ms added before the mower/graves/Ready/Battle).
            if (runtime.Phase == LevelPhase.Intro && runtime.DaveTimelineFrozen)
            {
                runtime.DevSkipDaveToIdle();
                continue;
            }
            runtime.Step();
        }
        return guard;
    }

    private static int KillAllZombies(LevelRuntime runtime)
    {
        if (runtime.Bridge is not IActorCombatBridge combat)
            return 0;
        var handles = new List<int>();
        foreach (var snapshot in combat.SnapshotActors())
            if (snapshot.IsZombie && snapshot.IsAlive)
                handles.Add(snapshot.Handle);
        var killed = 0;
        foreach (var handle in handles)
            if (combat.KillActorWithLoot(handle))
                killed++;
        return killed;
    }

    private async Task CaptureAsync(LevelScene level, string fileName)
    {
        if (!_wantVisuals || string.Equals(DisplayServer.GetName(), "headless", StringComparison.OrdinalIgnoreCase))
            return;
        await NextFrames(3);
        var image = GetViewport().GetTexture()?.GetImage();
        if (image == null) return;
        if (image.GetWidth() != 800 || image.GetHeight() != 600)
            image.Resize(800, 600, Image.Interpolation.Bilinear);
        var path = Path.Combine(_outDir, fileName);
        var error = image.SavePng(path);
        if (error != Error.Ok) throw new InvalidOperationException($"SavePng {error} {path}");
        _captures++;
        GD.Print($"R65 GRAVE SHOT {fileName} path={path}");
    }

    private static bool Near(float a, float b, float eps = 0.01f) => MathF.Abs(a - b) <= eps;

    private void VerifyStatic()
    {
        Check("static RiseFromGrave constants -200/50/150/200/40/121",
            GraveRiseRules.StartAltitude == -200f && GraveRiseRules.RiseTicks == 50 &&
            GraveRiseRules.NormalPhaseTicks == 150 && GraveRiseRules.FinalWaveDelayTicks == 200 &&
            GraveRiseRules.ClipCounterCap == 40 && GraveRiseRules.ClipBottomLocalBase == 121f);
        Check("static altitude curve: c150/100/50 = -200; c49=-196; c25=-100; c1=-4; c0=0",
            Near(GraveRiseRules.AltitudeForCounter(150), -200f) && Near(GraveRiseRules.AltitudeForCounter(100), -200f) &&
            Near(GraveRiseRules.AltitudeForCounter(50), -200f) && Near(GraveRiseRules.AltitudeForCounter(49), -196f) &&
            Near(GraveRiseRules.AltitudeForCounter(25), -100f) && Near(GraveRiseRules.AltitudeForCounter(1), -4f) &&
            Near(GraveRiseRules.AltitudeForCounter(0), 0f));
        Check("static DrawReanim clip: c150 bottom -119; c49 -115; c20 21; c10 71; c0 121",
            Near(GraveRiseRules.ClipBottomLocal(-200f, 150), -119f) &&
            Near(GraveRiseRules.ClipBottomLocal(-196f, 49), -115f) &&
            Near(GraveRiseRules.ClipBottomLocal(-80f, 20), 21f) &&
            Near(GraveRiseRules.ClipBottomLocal(-40f, 10), 71f) &&
            Near(GraveRiseRules.ClipBottomLocal(0f, 0), 121f));

        var catalog = ParticleCatalog.Default;
        Check("catalog has zombie_rise and whack_a_zombie_rise", ParticleCatalog.TryGet("zombie_rise", out var rise) &&
            ParticleCatalog.TryGet("whack_a_zombie_rise", out var whackRise));
        catalog.Systems.TryGetValue("zombie_rise", out rise);
        catalog.Systems.TryGetValue("whack_a_zombie_rise", out whackRise);
        Check("zombie_rise is decoded original id23 3 emitters, sha e3e299...",
            rise is not null && rise.EffectId == 23 && rise.Emitters.Count == 3 &&
            rise.SourceEntrySha256 == "e3e299d599610ff4bf309086a30580038f2ca9b32bdafd9a69c73c6ec365c17d",
            rise == null ? "null" : $"id={rise.EffectId} emitters={rise.Emitters.Count} sha={rise.SourceEntrySha256}");
        Check("zombie_rise emitters ZombieArm/DirtSplash/DirtClumps images+grids",
            rise is not null && rise.Emitters.Count == 3 &&
            rise.Emitters[0].Name == "ZombieArm" && rise.Emitters[0].Image == "IMAGE_ZOMBIEARM" && rise.Emitters[0].ImageFrames == 1 &&
            rise.Emitters[1].Name == "DirtSplash" && rise.Emitters[1].Image == "IMAGE_DIRTSMALL" && rise.Emitters[1].ImageRow == 1 && rise.Emitters[1].ImageFrames == 8 &&
            rise.Emitters[2].Name == "DirtClumps" && rise.Emitters[2].Image == "IMAGE_DIRTBIG" && rise.Emitters[2].ImageRow == 1 && rise.Emitters[2].ImageFrames == 4,
            rise == null ? "null" : string.Join(",", rise.Emitters.Select(e => e.Name + ":" + e.Image)));
        Check("whack_a_zombie_rise is decoded original id53 2 emitters, sha 9bde08...",
            whackRise is not null && whackRise.EffectId == 53 && whackRise.Emitters.Count == 2 &&
            whackRise.SourceEntrySha256 == "9bde082671fe205af069f3fd60e4fceff68d923b660e9bc6c28bd638be3fc48e" &&
            whackRise.Emitters[0].Name == "DirtSplash" && whackRise.Emitters[1].Name == "DirtClumps",
            whackRise == null ? "null" : $"id={whackRise.EffectId} emitters={whackRise.Emitters.Count}");
        Check("catalog textures: IMAGE_ZOMBIEARM 1x1, IMAGE_DIRTBIG 4x2, IMAGE_DIRTSMALL 8x2",
            catalog.Images.TryGetValue("IMAGE_ZOMBIEARM", out var armImg) && armImg.Columns == 1 && armImg.Rows == 1 &&
            armImg.File == "particles/ZombieArm.png" &&
            catalog.Images.TryGetValue("IMAGE_DIRTBIG", out var bigImg) && bigImg.Columns == 4 && bigImg.Rows == 2 &&
            bigImg.File == "images/dirtbig.png" &&
            catalog.Images.TryGetValue("IMAGE_DIRTSMALL", out var smallImg) && smallImg.Columns == 8 && smallImg.Rows == 2);

        Check("Foley gravestone_rumble type79 pitch10 one file; dirt_rise stays 80/5",
            FoleyCueTable.TryGet("gravestone_rumble", out var rumble) && rumble.FoleyType == 79 &&
            Near(rumble.PitchRange, 10f) && rumble.Candidates.SequenceEqual(new[] { "gravestone_rumble.ogg" }) &&
            FoleyCueTable.TryGet("dirt_rise", out var dirt) && dirt.FoleyType == 80 && Near(dirt.PitchRange, 5f));
        Check("gravestone_rumble.ogg exists in local generated sounds root",
            File.Exists(Path.Combine(AbsolutePath("assets_local/generated/startup_slice"), "sounds", "gravestone_rumble.ogg")));

        var data = GameDataLoader.LoadEmbedded();
        var allOk = true;
        var detail = new List<string>();
        foreach (var index in new[] { 11, 12, 13, 14, 16, 17, 18, 19, 20 })
        {
            var plan = LevelInterpreter.Interpret(data.GetLevelDefinition(index), data);
            var ok = plan.GraveRisingZombies.Count == 2 &&
                     plan.GraveRisingZombies[0].TypeIndex == 0 && plan.GraveRisingZombies[0].Weight == 4000 &&
                     plan.GraveRisingZombies[1].TypeIndex == 2 && plan.GraveRisingZombies[1].Weight == 4000;
            allOk &= ok;
            detail.Add(plan.Id + ":" + string.Join("/", plan.GraveRisingZombies.Select(c => c.TypeIndex + ":" + c.Weight)));
        }
        Check("normal night 2-x plans resolve grave pool NORMAL 4000 + CONE 4000 from zombie data", allOk, string.Join(" ", detail));
    }

    private async Task RunNormalAsync()
    {
        var (level, runtime, audio) = await BootAsync("2-1", 11, 20261217);
        try
        {
            var steps = AdvanceToBattle(runtime);
            Check("2-1 real LevelScene reaches Battle (Night, non-whack, 10 waves)",
                runtime.Phase == LevelPhase.Battle && runtime.Layout.Terrain == TerrainKind.Night &&
                !runtime.WhackAZombieActive && runtime.WaveCount == 10 && steps > 0 &&
                runtime.DaveShiftTicks == 2500 && runtime.DaveVariantId == "first-201" && runtime.BattleStartTick == 11880,
                $"phase={runtime.Phase} terrain={runtime.Layout.Terrain} waves={runtime.WaveCount} steps={steps} battleTick={runtime.BattleTick} variant={runtime.DaveVariantId} shift={runtime.DaveShiftTicks} battleStart={runtime.BattleStartTick}");
            Check("2-1 has 4 live fully-risen gravestones at Battle (counter>=100)",
                runtime.GraveCount == 4 && runtime.Graves.Where(g => g.IsAlive).All(g => g.Counter >= 100),
                string.Join(";", runtime.Graves.Select(g => $"({g.Column},{g.Row})c={g.Counter}")));
            var scene = (ActorSceneBridge)runtime.Bridge;
            var combat = (IActorCombatBridge)runtime.Bridge;
            var layers = Field<ParticleStateLayer[]>(level, "_graveRiseParticleLayers");
            Check("LevelScene created MaxRows=6 row-aware GraveRiseParticles layers at ZIndex RowBandZ.Particle(row)",
                layers is { Length: BoardGeometry.MaxRows } && Enumerable.Range(0, layers.Length).All(r =>
                    layers[r] is { ZIndex: var z } && z == RowBandZ.Particle(r) &&
                    layers[r].Source is not null && layers[r].TextureResolver is not null &&
                    layers[r].GetParent() == Field<Node2D>(level, "_entityRoot")),
                layers is null ? "null" : string.Join(",", layers.Select(l => l.Name + ":" + l.ZIndex)));

            Check("2-1 candidates 2: NORMAL(4000) + CONE(4000)",
                runtime.Plan.GraveRisingZombies.Count == 2 && runtime.Plan.GraveRisingZombies[0].Weight == 4000 &&
                runtime.Plan.GraveRisingZombies[1].Weight == 4000);
            SetField(runtime, "_hugeWaveCountdown", 0);
            SetField(runtime, "_zombieHealthToNextWave", -1);
            SetField(runtime, "_finalWaveCueCountdown", 0);
            SetField(runtime, "_waveCountdown", 1);
            SetField(runtime, "_waveIndex", runtime.WaveCount - 1);
            runtime.Step();
            Check("2-1 true final wave spawn sets FinalWaveGraveRiseCountdown=200 only (no grave zombie yet)",
                runtime.WaveIndex == runtime.WaveCount && runtime.FinalWaveGraveRiseCountdown == 200 &&
                runtime.FinalWaveGraveSpawnedTotal == 0 && runtime.GraveRiseParticleSystemsSpawned == 0 &&
                runtime.AliveEnemyZombieCount > 0,
                $"wave={runtime.WaveIndex}/{runtime.WaveCount} counter={runtime.FinalWaveGraveRiseCountdown} alive={runtime.AliveEnemyZombieCount} spawned={runtime.FinalWaveGraveSpawnedTotal}");
            await CaptureAsync(level, "normal21_01_final_wave_spawned_graves_waiting.png");

            var guard = 0;
            while (runtime.FinalWaveGraveRiseCountdown > 0 && guard++ < 500)
                runtime.Step();
            Check("normal final-wave grave pass fires after exactly 200 further ticks", guard == 200 && runtime.FinalWaveGraveRiseCountdown == 0,
                $"steps={guard} battleTick={runtime.BattleTick}");

            var eligible = runtime.Graves.Where(g => g.IsAlive && g.Counter >= 100).ToList();
            var handles = runtime.FinalWaveGraveSpawnedHandles.ToList();
            var cellToGrave = eligible.ToDictionary(g => (g.Column, g.Row));
            Check("2-1 SpawnZombiesFromGraves: one zombie per eligible live grave (4)",
                handles.Count == eligible.Count && handles.Count == 4 && runtime.FinalWaveGraveSpawnedTotal == handles.Count && handles.Distinct().Count() == handles.Count,
                $"handles={string.Join(",", handles)} eligible={string.Join(";", eligible.Select(g => $"({g.Column},{g.Row})"))}");
            Check("2-1 grave spawn creates one zombie_rise particle system per grave",
                runtime.GraveRiseParticleSystemsSpawned == handles.Count && handles.Count > 0);
            var states = new Dictionary<int, ActorInstance>();
            var nodes = new Dictionary<int, Actor>();
            var cells = new HashSet<(int Column, int Row)>();
            var typeCounts = new Dictionary<string, int>();
            var geometryOk = true;
            var geometryDetail = new List<string>();
            var poseOk = true;
            var clipOk = true;
            var particleOk = true;
            var particleDetail = new List<string>();
            foreach (var handle in handles)
            {
                var st = scene.TryGetActorState(handle);
                var node = ActorNodeFor(scene, handle);
                if (st is null || node is null) { geometryOk = poseOk = clipOk = false; continue; }
                states[handle] = st;
                nodes[handle] = node;
                var gridCol = BoardGeometry.PixelToGridX((int)MathF.Floor(st.X + 25f));
                var cell = (gridCol, st.Row);
                if (!cellToGrave.ContainsKey(cell)) geometryOk = false;
                cells.Add(cell);
                var expectedX = BoardGeometry.GridToPixelX(gridCol) - 25f;
                // Source Zombie::GetPosYBasedOnRow 8006-8031 = Board::GetPosYBasedOnRow - 30; RiseFromGrave 8196 uses it.
                var expectedY = BoardGeometry.GridToPixelY(0, st.Row, runtime.Layout.Terrain) - 30f;
                if (!Near(st.X, expectedX, 0.001f) || !Near(st.Y, expectedY, 0.001f)) geometryOk = false;
                if (st.Definition.Id != "Z_01" && st.Definition.Id != "Z_02") geometryOk = false;
                geometryDetail.Add($"h{handle} cell=({cell.gridCol},{cell.Row}) eligible={cellToGrave.ContainsKey(cell)} X={st.X:F3}/{expectedX:F3} Y={st.Y:F3}/{expectedY:F3} type={st.Definition.Id}");
                typeCounts[st.Definition.Id] = typeCounts.GetValueOrDefault(st.Definition.Id) + 1;
                node.SyncVisualFrame();
                var body = node.Sprite?.Body;
                if (!st.GraveRising || st.Altitude != -200f || st.StateTimer != 150 || !st.WalkBlocked || !st.GaitDriven) poseOk = false;
                if (body is null || !body.ClipMaterialActive || body.ClipBottomLocal is not float cb || !Near(cb, -119f) ||
                    (body.CurrentAnimation?.Name != "anim_walk" && body.CurrentAnimation?.Name != "anim_walk2"))
                    clipOk = false;
                var particleRow = runtime.GraveRiseParticlesForRow(st.Row);
                var expectedCenterX = st.X + 60f;
                // r87 Zombie::GetPosYBasedOnRow: board rowY - 30, +110 particle offset (RiseFromGrave).
                var expectedCenterY = BoardGeometry.GetZombieRiseParticleY(st.X, st.Row, runtime.Layout.Terrain);
                var matching = particleRow.Where(p => p.Name == "zombie_rise" && Near(p.CenterX, expectedCenterX) && Near(p.CenterY, expectedCenterY)).ToList();
                if (matching.Count != 1) particleOk = false;
                particleDetail.Add($"h{handle}:({gridCol},{st.Row})x={st.X:F1} y={st.Y:F1} p={particleRow.Count} c=({expectedCenterX:F1},{expectedCenterY:F1})");
            }
            Check("normal spawn cells distinct and equal eligible grave cells; X=gridX-25, Y=rowY-30 (Zombie::GetPosYBasedOnRow); types only NORMAL/CONE",
                geometryOk && cells.SetEquals(cellToGrave.Keys), $"cells={string.Join(";", cells.OrderBy(c => c.Row))} types={string.Join(",", typeCounts.Select(p => p.Key + "=" + p.Value))} geo=[{string.Join(" | ", geometryDetail)}]");
            Check("normal spawned pose: GraveRising, altitude -200, StateTimer 150, WalkBlocked, GaitDriven",
                poseOk && states.Count == handles.Count);
            Check("normal spawned body: anim_walk, clip shader active, bottomLocal -119 (full hidden at grave line)",
                clipOk && states.Count == handles.Count);
            Check("normal zombie_rise particles at (mPosX+60, mPosY+110), row layer, one per spawned zombie",
                particleOk && handles.Count > 0, string.Join(" | ", particleDetail));

            var spawnBattleTick = runtime.BattleTick;
            var initialFrames = states.ToDictionary(kv => kv.Key, kv => kv.Value.WalkLocalFrame);
            var initialX = states.ToDictionary(kv => kv.Key, kv => kv.Value.X);
            await CaptureAsync(level, "normal21_02_grave_spawn_t150_hidden.png");

            runtime.Step();
            var step1Ok = true;
            var gaitMoved = true;
            foreach (var kv in states)
            {
                var st = kv.Value;
                step1Ok &= st.GraveRising && st.StateTimer == 149 && st.Altitude == -200f && st.WalkBlocked &&
                           Near(st.X, initialX[kv.Key], 0.001f);
                gaitMoved &= !Near(st.WalkLocalFrame, initialFrames[kv.Key], 0.00001f);
            }
            Check("normal rise tick+1: phase 150->149, altitude stays -200, X stays graveX-25", step1Ok);
            Check("normal rise tick+1: walk gait advances on rising tick (original UpdateReanim)", gaitMoved);

            guard = 0;
            while (states.Values.Any(s => s.StateTimer > 50) && guard++ < 120)
                runtime.Step();
            var at50Ok = states.Values.All(s => s.GraveRising && s.StateTimer == 50 && s.Altitude == -200f &&
                Near(s.X, initialX[(int)s.Handle], 0.001f));
            var gaitAfter100 = states.Values.All(s => !Near(s.WalkLocalFrame, initialFrames[(int)s.Handle], 0.00001f));
            Check("normal phaseCounter 50 after 100 ticks: still fully hidden -200, no X movement, gait advanced", at50Ok && gaitAfter100,
                $"guard={guard} timers={string.Join(",", states.Values.Select(s => s.StateTimer))}");

            var wanted = new HashSet<int> { 20, 15, 10, 5 };
            guard = 0;
            while (runtime.FinalWaveRisingCount > 0 && guard++ < 120)
            {
                runtime.Step();
                var sample = states.Values.FirstOrDefault();
                if (sample is null) break;
                var timer = sample.StateTimer;
                if (runtime.FinalWaveRisingCount == 0) break;
                if (wanted.Remove(timer))
                {
                    var expectedAlt = GraveRiseRules.AltitudeForCounter(timer);
                    var expectedClip = GraveRiseRules.ClipBottomLocal(expectedAlt, timer);
                    states.Values.Select(s => ActorNodeFor(scene, (int)s.Handle)).ToList().ForEach(n => n?.SyncVisualFrame());
                    var curveOk = states.Values.All(s => s.GraveRising && s.StateTimer == timer && Near(s.Altitude, expectedAlt) && Near(s.X, initialX[(int)s.Handle], 0.001f));
                    var clipNowOk = states.Values.All(s => nodes[(int)s.Handle].Sprite?.Body?.ClipBottomLocal is float cb && Near(cb, expectedClip) &&
                        nodes[(int)s.Handle].Sprite?.Body?.ClipMaterialActive == true);
                    Check($"normal rise c={timer}: altitude={expectedAlt:F0}, clipBottomLocal={expectedClip:F0}, X still fixed", curveOk && clipNowOk);
                    await CaptureAsync(level, $"normal21_rise_t{timer:D3}_alt{expectedAlt:F0}_clip{expectedClip:F0}.png");
                }
            }
            Check("normal rises end after 150 ticks (final 50 above -200)", runtime.FinalWaveRisingCount == 0 && guard < 120 && runtime.FinalWaveGraveSpawnedTotal == 4,
                $"guard={guard} rising={runtime.FinalWaveRisingCount} tick={runtime.BattleTick}");
            foreach (var node in nodes.Values) node.SyncVisualFrame();
            Check("normal rise done: altitude 0, GraveRising false, WalkBlocked false, clip shader cleared",
                states.Values.All(s => !s.GraveRising && s.Altitude == 0f && s.StateTimer == 0 && !s.WalkBlocked) &&
                nodes.Values.All(n => n.Sprite?.Body is { ClipMaterialActive: false }),
                string.Join(",", states.Values.Select(s => $"{s.ActorId}:alt={s.Altitude}:rise={s.GraveRising}:block={s.WalkBlocked}:clip={nodes[(int)s.Handle].Sprite?.Body?.ClipMaterialActive}")));
            await CaptureAsync(level, "normal21_rise_t000_complete_walking.png");
            Check("normal zombie_rise particle systems still alive at T+150 (duration 200)", runtime.GraveRiseParticlesForRow(0).Any() || runtime.GraveRiseParticlesForRow(1).Any() || runtime.GraveRiseParticlesForRow(2).Any() || runtime.GraveRiseParticlesForRow(3).Any() || runtime.GraveRiseParticlesForRow(4).Any());

            var framesAtDone = states.ToDictionary(kv => kv.Key, kv => kv.Value.WalkLocalFrame);
            var xBeforeResume = states.ToDictionary(kv => kv.Key, kv => kv.Value.X);
            var resumeTicks = 0;
            // The _ground gait has zero-displacement toe-roll windows: allow up to 80 ticks.
            while (resumeTicks < 80 && !states.Values.All(s => s.X < xBeforeResume[(int)s.Handle] - 0.0001f)) { runtime.Step(); resumeTicks++; }
            var resumedDetail = string.Join(" | ", states.Values.Select(s => $"h{(int)s.Handle}:x {xBeforeResume[(int)s.Handle]:F2}->{s.X:F2} f {framesAtDone[(int)s.Handle]:F3}->{s.WalkLocalFrame:F3} phase={s.Phase} blocked={s.WalkBlocked} risk={s.GraveRising}"));
            Check("normal after rise: normal walker resumes X movement and gait (ground windows allowed)",
                states.Values.All(s => s.X < xBeforeResume[(int)s.Handle] - 0.0001f && !Near(s.WalkLocalFrame, framesAtDone[(int)s.Handle], 0.00001f)), $"ticks={resumeTicks} " + resumedDetail);
            await CaptureAsync(level, "normal21_after_rise_walking.png");

            // zombie_rise systems last 200 100Hz updates (constructor update at spawn + Steps T+1..T+200).
            guard = 0;
            while (GuardAnyGraveRiseParticles(runtime) && guard++ < 120) runtime.Step();
            Check("normal zombie_rise particle systems retire exactly 200 ticks after spawn", !GuardAnyGraveRiseParticles(runtime) && runtime.BattleTick - spawnBattleTick == GraveRiseRules.FinalWaveDelayTicks, $"remainingSteps={guard} spawnTick={spawnBattleTick} tick={runtime.BattleTick} delta={runtime.BattleTick - spawnBattleTick}");
            Check("normal Foley gravestone_rumble logged once per spawned zombie",
                audio.CueLog.Count(c => c == "gravestone_rumble") == handles.Count,
                $"rumble={audio.CueLog.Count(c => c == "gravestone_rumble")} spawned={handles.Count} dirt={audio.CueLog.Count(c => c == "dirt_rise")}");
        }
        finally
        {
            level.QueueFree();
            await NextFrames(2);
        }
    }

    private static bool GuardAnyGraveRiseParticles(LevelRuntime runtime)
    {
        for (var row = 0; row < BoardGeometry.MaxRows; row++)
            if (runtime.GraveRiseParticlesForRow(row).Count > 0)
                return true;
        return false;
    }

    private async Task RunFlagContrastAsync()
    {
        var (level, runtime, audio) = await BootAsync("2-2", 12, 20261217);
        try
        {
            AdvanceToBattle(runtime);
            Check("2-2 real battle: 20 waves, flags at 9 and 19, Dave first-1401 shifted timeline", runtime.Phase == LevelPhase.Battle && runtime.WaveCount == 20 &&
                runtime.Plan.Waves.IsFlagWave(9) && runtime.Plan.Waves.IsFlagWave(19) && Enumerable.Range(0, 20).Where(i => runtime.Plan.Waves.IsFlagWave(i)).SequenceEqual(new[] { 9, 19 }) &&
                runtime.DaveShiftTicks == 2500 && runtime.DaveVariantId == "first-1401" && runtime.BattleStartTick == 11880,
                $"phase={runtime.Phase} waves={runtime.WaveCount} flags=[{string.Join(",", Enumerable.Range(0, runtime.WaveCount).Where(i => runtime.Plan.Waves.IsFlagWave(i)))}] variant={runtime.DaveVariantId} shift={runtime.DaveShiftTicks} battleStart={runtime.BattleStartTick}");
            Check("2-2 4 fully risen graves before phase checks", runtime.GraveCount == 4 && runtime.Graves.Where(g => g.IsAlive).All(g => g.Counter >= 100),
                string.Join(";", runtime.Graves.Select(g => $"({g.Column},{g.Row})c={g.Counter}")));
            SetField(runtime, "_hugeWaveCountdown", 0);
            SetField(runtime, "_zombieHealthToNextWave", -1);
            SetField(runtime, "_finalWaveCueCountdown", 0);
            SetField(runtime, "_waveCountdown", 1);
            SetField(runtime, "_waveIndex", 9);
            runtime.Step();
            Check("2-2 flag wave index 9 (not final) spawns normally but does NOT schedule grave rise",
                runtime.WaveIndex == 10 && runtime.FinalWaveGraveRiseCountdown == 0 && runtime.FinalWaveGraveSpawnedTotal == 0 &&
                runtime.GraveRiseParticleSystemsSpawned == 0 && runtime.AliveEnemyZombieCount > 0,
                $"wave={runtime.WaveIndex} counter={runtime.FinalWaveGraveRiseCountdown} alive={runtime.AliveEnemyZombieCount}");
            var beforeTicks = runtime.BattleTick;
            for (var i = 0; i < 220; i++) runtime.Step();
            Check("2-2 after 220 more ticks past non-final flag: still no grave-spawned zombie/rumble/particles",
                runtime.FinalWaveGraveSpawnedTotal == 0 && runtime.GraveRiseParticleSystemsSpawned == 0 &&
                !audio.CueLog.Contains("gravestone_rumble"),
                $"battleTick={beforeTicks}->{runtime.BattleTick} spawned={runtime.FinalWaveGraveSpawnedTotal} calls={runtime.GraveRiseParticleSystemsSpawned}");
            SetField(runtime, "_hugeWaveCountdown", 0);
            SetField(runtime, "_zombieHealthToNextWave", -1);
            SetField(runtime, "_finalWaveCueCountdown", 0);
            SetField(runtime, "_waveIndex", 19);
            SetField(runtime, "_waveCountdown", 1);
            runtime.Step();
            Check("2-2 true final wave index 19 schedules grave rise counter 200",
                runtime.WaveIndex == 20 && runtime.FinalWaveGraveRiseCountdown == 200,
                $"wave={runtime.WaveIndex} counter={runtime.FinalWaveGraveRiseCountdown}");
            var guard = 0;
            while (runtime.FinalWaveGraveRiseCountdown > 0 && guard++ < 400) runtime.Step();
            Check("2-2 generic data path: 4 eligible graves spawn 4 rising NORMAL/CONE zombies after 200 ticks",
                guard == 200 && runtime.FinalWaveGraveSpawnedTotal == 4 && runtime.FinalWaveRisingCount == 4 &&
                runtime.GraveRiseParticleSystemsSpawned == 4 &&
                runtime.FinalWaveGraveSpawnedHandles.All(h => runtime.Bridge is ActorSceneBridge sb && sb.TryGetActorState(h) is { GraveRising: true, Altitude: -200f, StateTimer: 150 } && (sb.TryGetActorState(h)!.Definition.Id == "Z_01" || sb.TryGetActorState(h)!.Definition.Id == "Z_02")),
                $"guard={guard} spawned={runtime.FinalWaveGraveSpawnedTotal} rising={runtime.FinalWaveRisingCount} particles={runtime.GraveRiseParticleSystemsSpawned} types=[{string.Join(",", runtime.FinalWaveGraveSpawnedHandles.Select(h => runtime.Bridge is ActorSceneBridge sb ? sb.TryGetActorState(h)?.Definition.Id : "?"))}]");
            Check("2-2 gravestone_rumble logged exactly 4 times (same generic path for a second level)",
                audio.CueLog.Count(c => c == "gravestone_rumble") == 4, $"rumble={audio.CueLog.Count(c => c == "gravestone_rumble")}");
        }
        finally
        {
            level.QueueFree();
            await NextFrames(2);
        }
    }

    private async Task RunWhackAsync()
    {
        var (level, runtime, audio) = await BootAsync("2-5", 15, 20261213);
        try
        {
            var steps = AdvanceToBattle(runtime);
            Check("2-5 real LevelScene reaches Whack Battle (8 waves, 9 graves, fixed cards, 0 sun)",
                runtime.Phase == LevelPhase.Battle && runtime.WhackAZombieActive && runtime.Plan.MinigameMode == "whack_a_zombie" &&
                runtime.WaveCount == 8 && runtime.GraveCount == 9 && runtime.AutoCardSeedIds.Count == 3 && runtime.Sun == 0 && steps > 0 &&
                runtime.DaveShiftTicks == 2500 && runtime.DaveVariantId == "whack-any-round" && runtime.BattleStartTick == 9050 && runtime.DaveTutorialState == 0,
                $"phase={runtime.Phase} active={runtime.WhackAZombieActive} waves={runtime.WaveCount} graves={runtime.GraveCount} cards={runtime.AutoCardSeedIds.Count} sun={runtime.Sun} steps={steps} variant={runtime.DaveVariantId} shift={runtime.DaveShiftTicks} battleStart={runtime.BattleStartTick} tutorial={runtime.DaveTutorialState}");
            var scene = (ActorSceneBridge)runtime.Bridge;
            var combat = (IActorCombatBridge)runtime.Bridge;
            await CaptureAsync(level, "whack25_00_battle_start.png");

            var events = new List<string>();
            var wavesSeen = new HashSet<int>();
            var allEventsRising = true;
            var allEventsParticle = true;
            var allEventsCue = true;
            var allEventGeometry = true;
            var firstVisualDone = false;
            var finalVisualDone = false;
            var finalGroupCount = -1;
            var finalGraveCountAtSpawn = -1;
            var finalGroupTypes = new HashSet<string>();
            var firstSpawnTick = -1;
            var finalSpawnTick = -1;
            var guard = 0;
            while (runtime.Phase == LevelPhase.Battle && !runtime.LevelAwardActive && guard++ < 18000)
            {
                var totalBefore = runtime.WhackSpawnedTotal;
                var roundsBefore = runtime.WhackSpawnRounds;
                var particlesBefore = runtime.GraveRiseParticleSystemsSpawned;
                var dirtBefore = audio.CueLog.Count(c => c == "dirt_rise");
                runtime.Step();
                if (runtime.Phase != LevelPhase.Battle)
                    break;
                if (runtime.WhackSpawnedTotal <= totalBefore && runtime.WhackSpawnRounds <= roundsBefore)
                {
                    KillAllZombies(runtime);
                    continue;
                }
                var wave = runtime.WhackLastGroupWave;
                var count = runtime.WhackLastGroupCount;
                var particlesDelta = runtime.GraveRiseParticleSystemsSpawned - particlesBefore;
                var dirtDelta = audio.CueLog.Count(c => c == "dirt_rise") - dirtBefore;
                wavesSeen.Add(wave);
                var live = combat.SnapshotActors().Where(s => s.IsZombie && s.IsAlive).ToList();
                var statesNow = live.Select(z => scene.TryGetActorState(z.Handle)).Where(s => s is not null).Cast<ActorInstance>().ToList();
                var risingNow = statesNow.Count(s => s.GraveRising);
                var geometryNow = statesNow.All(s =>
                    s.GraveRising && s.Altitude == -200f && s.StateTimer == 50 && s.WalkBlocked &&
                    s.Speed >= 0.5f - 0.0001f && s.Speed <= runtime.WhackLastGroupMaxSpeed + 0.0001f &&
                    runtime.Graves.Any(g => g.IsAlive && g.Row == s.Row && g.Column == BoardGeometry.PixelToGridX((int)MathF.Floor(s.X + 25f))) &&
                    Near(s.X, BoardGeometry.GridToPixelX(BoardGeometry.PixelToGridX((int)MathF.Floor(s.X + 25f))) - 25f));
                allEventsRising &= risingNow == count && statesNow.Count == count && count > 0;
                allEventsParticle &= particlesDelta == count;
                allEventsCue &= dirtDelta == count;
                allEventGeometry &= geometryNow;
                events.Add($"w{wave}:n{count}:rise{risingNow}:p{particlesDelta}:d{dirtDelta}");
                if (wave == 1 && firstSpawnTick < 0) firstSpawnTick = runtime.BattleTick;
                if (wave == 8)
                {
                    finalSpawnTick = runtime.BattleTick;
                    finalGroupCount = count;
                    finalGraveCountAtSpawn = runtime.GraveCount;
                    foreach (var st in statesNow) finalGroupTypes.Add(st.Definition.Id);
                }
                var needFirstCapture = wave == 1 && !firstVisualDone;
                var needFinalCapture = wave == 8 && !finalVisualDone;
                if (needFirstCapture || needFinalCapture)
                {
                    var prefix = needFirstCapture ? "whack25_wave1" : "whack25_wave8_final";
                    foreach (var st in statesNow)
                        ActorNodeFor(scene, (int)st.Handle)?.SyncVisualFrame();
                    var allAtStart = statesNow.All(s => s.GraveRising && s.StateTimer == 50 && s.Altitude == -200f && s.WalkBlocked);
                    var clipAtStart = live.All(z => ActorNodeFor(scene, z.Handle)?.Sprite?.Body is { ClipMaterialActive: true } b && b.ClipBottomLocal is float cb && Near(cb, -119f));
                    Check($"{prefix}: all {count} spawned zombies rise at phase 50 altitude -200 on live grave cells, clip -119", allAtStart && clipAtStart,
                        $"count={count} rising={risingNow} types=[{string.Join(",", statesNow.Select(s => s.Definition.Id))}]");
                    var startX = statesNow.ToDictionary(s => (int)s.Handle, s => s.X);
                    var startFrames = statesNow.ToDictionary(s => (int)s.Handle, s => s.WalkLocalFrame);
                    if (needFirstCapture) await CaptureAsync(level, "whack25_wave1_rise_t050_hidden.png");
                    else await CaptureAsync(level, "whack25_wave8_final_rise_t050_hidden.png");
                    var wanted = new HashSet<int> { 20, 15, 10, 5 };
                    var inner = 0;
                    var xStayed = true;
                    while (runtime.WhackRisingCount > 0 && inner++ < 100)
                    {
                        runtime.Step();
                        foreach (var st in statesNow)
                            if (st.IsAlive && !Near(st.X, startX[(int)st.Handle], 0.001f)) xStayed = false;
                        var sample = statesNow.FirstOrDefault(s => s.IsAlive);
                        if (sample is null) break;
                        var timer = sample.StateTimer;
                        if (runtime.WhackRisingCount == 0) break;
                        if (wanted.Remove(timer))
                        {
                            var expectedAlt = GraveRiseRules.AltitudeForCounter(timer);
                            var expectedClip = GraveRiseRules.ClipBottomLocal(expectedAlt, timer);
                            var timelineOk = statesNow.All(s => s.GraveRising && s.StateTimer == timer && Near(s.Altitude, expectedAlt));
                            await CaptureAsync(level, $"{prefix}_rise_t{timer:D3}_alt{expectedAlt:F0}_clip{expectedClip:F0}.png");
                            foreach (var st in statesNow) ActorNodeFor(scene, (int)st.Handle)?.SyncVisualFrame();
                            var clipOk = statesNow.All(s => ActorNodeFor(scene, (int)s.Handle)?.Sprite?.Body is { ClipMaterialActive: true } b && b.ClipBottomLocal is float cb && Near(cb, expectedClip));
                            Check($"{prefix} c={timer}: altitude {expectedAlt:F0}, clipBottomLocal {expectedClip:F0}, no X drift", timelineOk && clipOk && xStayed);
                        }
                    }
                    foreach (var st in statesNow) ActorNodeFor(scene, (int)st.Handle)?.SyncVisualFrame();
                    var gaitAdvanced = statesNow.All(s => s.IsAlive && !Near(s.WalkLocalFrame, startFrames[(int)s.Handle], 0.00001f));
                    var ended = statesNow.All(s => s.IsAlive && !s.GraveRising && s.Altitude == 0f && !s.WalkBlocked && s.StateTimer == 0);
                    var clipCleared = statesNow.All(s => ActorNodeFor(scene, (int)s.Handle)?.Sprite?.Body is { ClipMaterialActive: false });
                    Check($"{prefix}: 50-tick rise ends, altitude 0, clip cleared, gait advanced without X drift", ended && gaitAdvanced && clipCleared && xStayed,
                        $"ended={ended} gait={gaitAdvanced} clip={clipCleared} xStayed={xStayed} inner={inner} rising={runtime.WhackRisingCount}");
                    await CaptureAsync(level, $"{prefix}_rise_t000_done_walking.png");
                    if (needFirstCapture) firstVisualDone = true; else finalVisualDone = true;
                    // Next tick: walking resumes in X and the particle system still advances independently.
                    var xAtDone = statesNow.ToDictionary(s => (int)s.Handle, s => s.X);
                    var framesAtDone = statesNow.ToDictionary(s => (int)s.Handle, s => s.WalkLocalFrame);
                    var resumeTicks = 0;
                    while (resumeTicks < 80 && !statesNow.All(s => s.IsAlive && s.X < xAtDone[(int)s.Handle] - 0.0001f)) { runtime.Step(); resumeTicks++; }
                    var resumed = statesNow.All(s => s.IsAlive && s.X < xAtDone[(int)s.Handle] - 0.0001f && !Near(s.WalkLocalFrame, framesAtDone[(int)s.Handle], 0.00001f));
                    Check($"{prefix}: normal walker resumes X movement after rise", resumed,
                        $"ticks={resumeTicks} " + string.Join(",", statesNow.Select(s => $"{s.Definition.Id}:{xAtDone[(int)s.Handle]:F2}->{s.X:F2}")));
                    if (needFinalCapture) await CaptureAsync(level, "whack25_wave8_final_after_rise_walking.png");
                }
                KillAllZombies(runtime);
            }
            Check("2-5 all 8 waves spawned with every group rising from grave (every spawn event: all count rising at phase50)",
                wavesSeen.SetEquals(Enumerable.Range(1, 8)) && allEventsRising,
                $"events={events.Count} waves=[{string.Join(",", wavesSeen.OrderBy(w => w))}] detail={string.Join(" ", events)}");
            Check("2-5 every spawn group created one whack_a_zombie_rise particle system and one dirt_rise cue per zombie",
                allEventsParticle && allEventsCue, $"particlesOk={allEventsParticle} cueOk={allEventsCue}");
            Check("2-5 every spawned riser: altitude -200, phase 50, blocked, speed in [0.5,max], live grave cell X=gridX-25",
                allEventGeometry);
            Check("2-5 first wave spawn at battle tick 200", firstSpawnTick == 200, $"firstSpawnTick={firstSpawnTick}");
            Check("2-5 final wave group = min(20, live eligible graves at spawn)=16 naturally refilled, all cone/pail rising from grave",
                finalGroupCount == Math.Min(20, finalGraveCountAtSpawn) && finalGroupCount == 16 && finalGroupTypes.SetEquals(new[] { "Z_02", "Z_03" }),
                $"finalSpawnTick={finalSpawnTick} rolled=20 count={finalGroupCount} liveGraves={finalGraveCountAtSpawn} types=[{string.Join(",", finalGroupTypes)}]");
            Check("2-5 final wave visual/rise capture ran and game awards after clearing",
                finalVisualDone && (runtime.LevelAwardActive || runtime.Phase == LevelPhase.Won),
                $"phase={runtime.Phase} award={runtime.LevelAwardActive} won={runtime.Phase == LevelPhase.Won} tick={runtime.BattleTick}");
        }
        finally
        {
            level.QueueFree();
            await NextFrames(2);
        }
    }

    private async Task RunAsync()
    {
        try
        {
            VerifyStatic();
            if (_only is "all" or "normal") await RunNormalAsync();
            if (_only is "all" or "flag") await RunFlagContrastAsync();
            if (_only is "all" or "whack") await RunWhackAsync();
        }
        catch (Exception exception)
        {
            _failed++;
            GD.PrintErr("R65 GRAVE EXCEPTION " + exception);
        }
        Finish();
    }
}
