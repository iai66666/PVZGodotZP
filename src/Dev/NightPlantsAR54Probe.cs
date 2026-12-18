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

namespace PVZGodotZP.Dev;

/// <summary>
/// r54 night plants A real-LevelScene probe: boots the actual LevelScene/runtime for 2-7
/// (night v3, chooser pool contains SUN_SHROOM/FUME_SHROOM/SCAREDY_SHROOM), confirms the
/// common chooser, plants through the real TryPlant / ActorSceneBridge / PlantActor path
/// and advances the 100 Hz runtime.Step loop:
///  1) P_10: first produced sun 15, small→GROWING exactly 12000 battle ticks after planting,
///     anim_grow clip, no sun while GROWING, BIG exactly 100 ticks later (anim_bigidle),
///     first big sun 25; night sky sun stays disabled.
///  2) P_11: real Z_07 screen door (shield+body) and Z_01 in-row both lose 20 body and the
///     door loses 20 shield from one Fume hit; other row/far zombie unchanged; anim_shooting.
///  3) P_14: real SCAREDY_PUFF (StraightSporeProjectile, r61) from mX+29,mY+21; waits out the shooting clip tail;
///     inclusive 120px boundary (zX+36 == plantX+120) lowers, 130 ticks to SCARED, stays
///     hidden and loses its launch charge; 1px outside raises, then ~149 reload ticks and
///     the next shot 172 ticks after READY.
/// Run: Godot --headless --path . res://src/Dev/NightPlantsAR54Probe.tscn -- --out=work/night-plants-a-r54
/// This probe is runtime evidence only; full level acceptance is outside this task.
/// </summary>
public partial class NightPlantsAR54Probe : Node
{
    private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    private static readonly FieldInfo ActorsField =
        typeof(ActorSceneBridge).GetField("_actors", Flags) ?? throw new InvalidOperationException("_actors missing");
    private string _outDir = "work/night-plants-a-r54";
    private int _checks;
    private int _failures;
    private readonly List<string> _metrics = new();

    public override void _Ready()
    {
        foreach (var raw in OS.GetCmdlineUserArgs())
        {
            if (raw.StartsWith("--out=", StringComparison.Ordinal))
                _outDir = raw["--out=".Length..];
        }
        Directory.CreateDirectory(AbsolutePath(_outDir));
        GD.Print($"NIGHTPLANTA54 ready out={_outDir} display={DisplayServer.GetName()}");
        _ = RunAsync();
    }

    private static T? Field<T>(object target, string name) where T : class =>
        target.GetType().GetField(name, Flags)?.GetValue(target) as T;

    private static void SetField(object target, string name, object? value)
    {
        var field = target.GetType().GetField(name, Flags) ?? throw new InvalidOperationException($"field {name} missing");
        field.SetValue(target, value);
    }

    private static string AbsolutePath(string path) => Path.IsPathRooted(path)
        ? Path.GetFullPath(path)
        : Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), path));

    private async Task NextFrames(int count = 1)
    {
        for (var i = 0; i < count; i++)
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    private void Check(string name, bool condition, string detail = "")
    {
        _checks++;
        if (!condition) _failures++;
        var line = $"NIGHTPLANTA54 {(condition ? "PASS" : "FAIL")} {name}" + (detail.Length > 0 ? " | " + detail : "");
        GD.Print(line);
        if (!condition) GD.PrintErr(line);
        _metrics.Add(line);
    }

    private static bool Near(float a, float b, float eps = 0.01f) => MathF.Abs(a - b) <= eps;

    private string WriteProfile(string fileName)
    {
        var data = GameDataLoader.LoadEmbedded();
        var unlocks = data.Plants.Select(plant => plant.Id).Append("SHOVEL").Distinct().ToList();
        var payload = new Dictionary<string, object?>
        {
            ["Name"] = "NightPlantsAR54Probe",
            ["Language"] = "en",
            ["Level"] = 17, // 2-7 progress: chooser pool has SUN_SHROOM, FUME_SHROOM, SCAREDY_SHROOM
            ["Unlocks"] = unlocks,
            ["AdventureFinished"] = false,
            ["Purchases"] = 0,
        };
        var dir = Path.Combine(AbsolutePath(_outDir), "profiles");
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, fileName + ".json");
        File.WriteAllText(path, JsonSerializer.Serialize(payload, new JsonSerializerOptions { WriteIndented = true }));
        return path;
    }

    private static Actor? ActorNodeFor(ActorSceneBridge bridge, long handle)
    {
        if (ActorsField.GetValue(bridge) is IDictionary dict && dict[handle] is Actor actor)
            return actor;
        return null;
    }

    private static ActorSnapshot Snapshot(IActorCombatBridge combat, int handle) =>
        combat.SnapshotActors().FirstOrDefault(s => s.Handle == handle);

    private static int SlotOf(LevelRuntime runtime, string seedId)
    {
        for (var i = 0; i < runtime.BattleCards.Count; i++)
        {
            if (string.Equals(runtime.BattleCards[i].SeedId, seedId, StringComparison.OrdinalIgnoreCase))
                return i;
        }
        return -1;
    }

    private async Task RunAsync()
    {
        LevelScene? level = null;
        try
        {
            var profile = WriteProfile("night-plants-a-2-7");
            OS.SetEnvironment("PVZ_PROFILE_PATH", profile);
            Engine.TimeScale = 0.0;
            GetTree().Paused = false;
            var packed = GD.Load<PackedScene>("res://src/Scenes/LevelScene.tscn")
                         ?? throw new InvalidOperationException("LevelScene.tscn missing");
            level = packed.Instantiate<LevelScene>();
            typeof(LevelScene).GetField("_levelId", Flags)!.SetValue(level, "2-7");
            AddChild(level);
            await NextFrames(2);
            var runtime = Field<LevelRuntime>(level, "_runtime")
                          ?? throw new InvalidOperationException("LevelRuntime missing");
            var chooserConfirmed = false;
            var guard = 0;
            while (runtime.Phase != LevelPhase.Battle && guard++ < 40000)
            {
                if (runtime.Phase == LevelPhase.Chooser && !chooserConfirmed)
                {
                    var pool = runtime.ChooserPoolSeedIds.ToList();
                    GD.Print($"NIGHTPLANTA54 CHOOSER pool=[{string.Join(",", pool)}]");
                    var picks = new List<string> { "SUN_SHROOM", "FUME_SHROOM", "SCAREDY_SHROOM", "PUFF_SHROOM", "SUNFLOWER", "WALL_NUT" };
                    Check("2-7 real chooser pool offers all three night plants",
                        new[] { "SUN_SHROOM", "FUME_SHROOM", "SCAREDY_SHROOM" }.All(id => pool.Contains(id, StringComparer.OrdinalIgnoreCase)),
                        string.Join(",", pool));
                    runtime.ConfirmChooser(picks);
                    chooserConfirmed = true;
                    GD.Print($"NIGHTPLANTA54 CHOOSER confirmed=[{string.Join(",", runtime.ChooserSelected)}]");
                }
                runtime.Step();
            }
            Check("real 2-7 LevelScene reaches Battle", runtime.Phase == LevelPhase.Battle, $"phase={runtime.Phase} guard={guard} tick={runtime.Tick}");
            var bridge = (ActorSceneBridge)runtime.Bridge;
            var combat = (IActorCombatBridge)runtime.Bridge;
            Check("real night terrain + no sky sun + all three battle cards present",
                runtime.Layout.Terrain == TerrainKind.Night && !runtime.UsesSkySun &&
                SlotOf(runtime, "SUN_SHROOM") >= 0 && SlotOf(runtime, "FUME_SHROOM") >= 0 && SlotOf(runtime, "SCAREDY_SHROOM") >= 0,
                $"terrain={runtime.Layout.Terrain} usesSkySun={runtime.UsesSkySun} skyCountdown={runtime.SkySunCountdown} cards=[{string.Join(",", runtime.BattleCards.Select(c => c.SeedId))}]");
            // Keep natural wave/health-advance and unrelated mowers from perturbing the deterministic tick loop.
            SetField(runtime, "_waveCountdown", 10_000_000);
            SetField(runtime, "_zombieHealthToNextWave", -1);
            SetField(runtime, "_hugeWaveCountdown", 0);
            SetField(runtime, "_battleSun", 5000);

            // ---------------------------------------------------------------- P_10 Sun-shroom
            var seenSuns = new HashSet<int>(runtime.Suns.Select(s => s.Id));
            var produced = new List<(int Tick, int Value, float X, float Y, bool FromPlant)>();
            void HarvestSuns()
            {
                foreach (var sunToken in runtime.Suns)
                {
                    if (seenSuns.Add(sunToken.Id))
                        produced.Add((runtime.BattleTick, sunToken.Value, sunToken.X, sunToken.Y, sunToken.FromPlant));
                }
            }
            var sunSlot = SlotOf(runtime, "SUN_SHROOM");
            var sunPlanted = runtime.TryPlant(sunSlot, 1, 0);
            var sunSnap = combat.SnapshotActors().FirstOrDefault(s => s.IsPlant && s.ActorId == "P_10");
            var sunHandle = sunSnap.Handle;
            var sunState = bridge.TryGetActorState(sunHandle);
            var sunActor = (PlantActor?)ActorNodeFor(bridge, sunHandle);
            var sunPlantedTick = runtime.BattleTick;
            HarvestSuns();
            // r58: PlantInitialize switch tail 0x45db60 lines 1032-1053 / GOTY Plant.cpp:372-391:
            // in-play Sun-shroom mX += Rand(10)-5, mY += Rand(10)-5 (X then Y). Baseline col1
            // row0 = (120,80) raw mY=rowY (r60 geometry); the integer jitter gives x in 115..124 and y in 75..84.
            Check("TryPlant P_10 Sun-shroom on real night board: col1 row0 base (120,80) + PlantInitialize Rand(10)-5 on X/Y, full HP, awake",
                sunPlanted && sunState is not null && sunSnap.X >= 115f && sunSnap.X <= 124f && sunSnap.Y >= 75f && sunSnap.Y <= 84f &&
                Near(sunSnap.X, MathF.Round(sunSnap.X)) && Near(sunSnap.Y, MathF.Round(sunSnap.Y)) && sunState.Health == 300 &&
                sunState.State == SunProducerComponent.StateSmall && !sunState.Sleeping && sunActor?.Sprite?.Body?.CurrentAnimation?.Name == "anim_idle",
                $"planted={sunPlanted} pos=({sunSnap.X},{sunSnap.Y}) state={sunState?.State} sleeping={sunState?.Sleeping} anim={sunActor?.Sprite?.Body?.CurrentAnimation?.Name} initialTimer={sunState?.StateTimer}");
            var growTick = -1;
            var bigTick = -1;
            string growAnim = string.Empty;
            string bigAnim = string.Empty;
            for (var i = 0; i < 20000; i++)
            {
                runtime.Step();
                HarvestSuns();
                var st = bridge.TryGetActorState(sunHandle);
                if (st is null) break;
                if (st.State == SunProducerComponent.StateGrowing && growTick < 0)
                {
                    growTick = runtime.BattleTick;
                    growAnim = sunActor?.Sprite?.Body?.CurrentAnimation?.Name ?? string.Empty;
                }
                if (st.State == SunProducerComponent.StateBig && bigTick < 0)
                {
                    bigTick = runtime.BattleTick;
                    bigAnim = sunActor?.Sprite?.Body?.CurrentAnimation?.Name ?? string.Empty;
                }
                if (bigTick > 0 && produced.Any(p => p.Value == 25)) break;
            }
            var smallSuns = produced.Where(p => p.Tick < growTick && p.FromPlant).ToList();
            var bigSuns = produced.Where(p => p.Value == 25 && p.FromPlant).ToList();
            Check("P_10 grows exactly 12000 battle ticks after planting, then BIG 100 ticks later",
                growTick > 0 && bigTick > 0 && growTick - sunPlantedTick == 12000 && bigTick - growTick == 100,
                $"planted={sunPlantedTick} grow={growTick}(+{growTick - sunPlantedTick}) big={bigTick}(+{bigTick - growTick})");
            Check("P_10 real actor clips: anim_grow during GROWING, anim_bigidle on entering BIG",
                growAnim == "anim_grow" && bigAnim == "anim_bigidle", $"growAnim={growAnim} bigAnim={bigAnim} finalAnim={sunActor?.Sprite?.Body?.CurrentAnimation?.Name}");
            Check("P_10 small phase produces 15-value plant suns; first within first 1250 ticks",
                smallSuns.Count > 0 && smallSuns.All(p => p.Value == 15) && smallSuns[0].Tick - sunPlantedTick <= 1250,
                $"smallSuns=[{string.Join(",", smallSuns.Select(p => p.Value + "@+" + (p.Tick - sunPlantedTick))) }]");
            // r58: SpawnProducedSun is called at the jittered actor mPos + (30,30); the same
            // runtime.Step then updates the coin physics once.
            var firstSunSpawnX = sunSnap.X + SunCoinRules.SunCenterOffset;
            var firstSunSpawnY = sunSnap.Y + SunCoinRules.SunCenterOffset;
            Check("P_10 first plant sun spawns at actor+(30,30) and is FromPlant (observed after same-tick coin physics)",
                produced.Count > 0 && produced[0].FromPlant && Near(produced[0].X, firstSunSpawnX, 1f) && produced[0].Y > firstSunSpawnY - 10f && produced[0].Y < firstSunSpawnY,
                produced.Count > 0 ? $"first=({produced[0].X},{produced[0].Y}) fromPlant={produced[0].FromPlant} value={produced[0].Value}" : "none");
            Check("P_10 produces nothing while anim_grow plays (ticks grow+1..big inclusive)",
                bigTick > growTick && !produced.Any(p => p.Tick > growTick && p.Tick <= bigTick),
                $"during=[{string.Join(",", produced.Where(p => p.Tick > growTick && p.Tick <= bigTick).Select(p => p.Value + "@" + p.Tick))}]");
            Check("P_10 first big-phase sun is value 25 (COIN_SUN), all post-growth suns 25",
                bigSuns.Count > 0 && produced.Where(p => p.Tick >= growTick && p.FromPlant).All(p => p.Value == 25),
                $"bigSuns=[{string.Join(",", bigSuns.Select(p => p.Value + "@+" + (p.Tick - sunPlantedTick))) }]");
            Check("P_10 only sun source on night board: no sky/non-plant suns in all recorded tokens",
                produced.Count > 0 && produced.All(p => p.FromPlant) && runtime.SkySunsFallen == 0,
                $"producedCount={produced.Count} skySunsFallen={runtime.SkySunsFallen} skyCountdown={runtime.SkySunCountdown}");
            _metrics.Add($"P10 produced=[{string.Join(",", produced.Select(p => p.Value + "@+" + (p.Tick - sunPlantedTick))) }] growTick=+{growTick - sunPlantedTick} bigTick=+{bigTick - sunPlantedTick}");

            // ---------------------------------------------------------------- P_11 Fume-shroom
            var fumeSlot = SlotOf(runtime, "FUME_SHROOM");
            var fumePlanted = runtime.TryPlant(fumeSlot, 1, 4);
            var fumeSnap = combat.SnapshotActors().FirstOrDefault(s => s.IsPlant && s.ActorId == "P_11");
            var fumeHandle = fumeSnap.Handle;
            var fumeState = bridge.TryGetActorState(fumeHandle)!;
            var fumeActor = (PlantActor?)ActorNodeFor(bridge, fumeHandle);
            Check("TryPlant P_11 Fume-shroom at col1 row4 x=120,y=480, awake at night",
                fumePlanted && Near(fumeSnap.X, 120f) && Near(fumeSnap.Y, 480f) && fumeState.Health == 300 && !fumeState.Sleeping,
                $"planted={fumePlanted} pos=({fumeSnap.X},{fumeSnap.Y}) hp={fumeState.Health} sleeping={fumeState.Sleeping}");
            var beforeZombieHandles = new HashSet<int>(combat.SnapshotActors().Where(s => s.IsZombie).Select(s => s.Handle));
            var spawnDoor = runtime.SpawnZombieAtForTest("Z_07", 300f, 4);
            var spawnPlain = runtime.SpawnZombieAtForTest("Z_01", 430f, 4);
            var spawnOtherRow = runtime.SpawnZombieAtForTest("Z_07", 430f, 3);
            var spawnFar = runtime.SpawnZombieAtForTest("Z_01", 720f, 4);
            var fresh = combat.SnapshotActors().Where(s => s.IsZombie && !beforeZombieHandles.Contains(s.Handle)).ToList();
            ActorSnapshot FindFresh(string id, int row, float x) => fresh.First(s => s.ActorId == id && s.Row == row && Near(s.X, x, 0.6f));
            var door0 = FindFresh("Z_07", 4, 300f);
            var plain0 = FindFresh("Z_01", 4, 430f);
            var other0 = FindFresh("Z_07", 3, 430f);
            var far0 = FindFresh("Z_01", 4, 720f);
            Check("real screened Z_07 + plain Z_01 spawn in Fume row4; another Z_07 row3 and Z_01 far right",
                spawnDoor && spawnPlain && spawnOtherRow && spawnFar && door0.ShieldHealth > 0 && plain0.Health > 0,
                $"door0={door0.Handle} hp={door0.Health} shield={door0.ShieldHealth}; plain0={plain0.Handle} hp={plain0.Health}; other0={other0.Handle} hp={other0.Health} shield={other0.ShieldHealth}; far0={far0.Handle} hp={far0.Health}");
            var hitTick = -1;
            for (var i = 0; i < 500 && hitTick < 0; i++)
            {
                runtime.Step();
                var d = Snapshot(combat, door0.Handle);
                var p = Snapshot(combat, plain0.Handle);
                if (d.Health != door0.Health || d.ShieldHealth != door0.ShieldHealth || p.Health != plain0.Health)
                    hitTick = runtime.Tick;
            }
            var door1 = Snapshot(combat, door0.Handle);
            var plain1 = Snapshot(combat, plain0.Handle);
            var other1 = Snapshot(combat, other0.Handle);
            var far1 = Snapshot(combat, far0.Handle);
            Check("P_11 fires a real row-area hit within the cadence window", hitTick > 0 && fumeState.ShotsFired == 1,
                $"hitTick={hitTick} shotsFired={fumeState.ShotsFired} shotActive={fumeState.ShotActive} shotTick={fumeState.ShotTick} anim={fumeActor?.Sprite?.Body?.CurrentAnimation?.Name}");
            Check("P_11 flags2: real Z_07 screen door loses 20 shield AND 20 body in the same hit",
                door1.ShieldHealth == door0.ShieldHealth - 20 && door1.Health == door0.Health - 20,
                $"Z_07 body {door0.Health}->{door1.Health} shield {door0.ShieldHealth}->{door1.ShieldHealth} (equipment shieldType={door1.ShieldType})");
            Check("P_11 hits second same-row Z_01 for 20; row3 Z_07 and far row4 Z_01 untouched",
                plain1.Health == plain0.Health - 20 && other1.Health == other0.Health && other1.ShieldHealth == other0.ShieldHealth && far1.Health == far0.Health,
                $"plain {plain0.Health}->{plain1.Health}; otherRow {other0.Health}/{other0.ShieldHealth}->{other1.Health}/{other1.ShieldHealth}; far {far0.Health}->{far1.Health}");
            Check("P_11 fires at animation counter==1 (ShotTick 49) and is in anim_shooting",
                fumeState.ShotTick == 49 && fumeState.ShotActive && fumeActor?.Sprite?.Body?.CurrentAnimation?.Name == "anim_shooting",
                $"shotTick={fumeState.ShotTick} active={fumeState.ShotActive} anim={fumeActor?.Sprite?.Body?.CurrentAnimation?.Name} shotFrame={fumeState.ShotFrame:F2}");
            Check("P_11 audio cues reached the real LevelAudioBridge (fume cue logged)",
                runtime.Audio.CueLog.Any(c => string.Equals(c, "fume", StringComparison.OrdinalIgnoreCase)),
                $"cueLogTail=[{string.Join(",", runtime.Audio.CueLog.Skip(Math.Max(0, runtime.Audio.CueLog.Count - 12)))}]");
            var arcHitEvents = runtime.ActorEvents.Where(e => e.Kind == "Shot" && e.ActorId == fumeHandle).ToList();
            Check("P_11 actor event reports hit count 2 (two in-range row4 zombies) for flags2",
                arcHitEvents.Count >= 1 && arcHitEvents.Any(e => e.Value == 2),
                $"shotEvents=[{string.Join(",", arcHitEvents.Select(e => e.Kind + ":" + e.Value))}]");

            // Remove the Fume test zombies so the Scaredy scenario sees only its own row-3 zombie.
            foreach (var z in new[] { door0.Handle, plain0.Handle, other0.Handle, far0.Handle })
                combat.ApplyDamageToActor(z, 100000, DamageKind.Shovel);
            for (var i = 0; i < 5; i++) runtime.Step();

            // ---------------------------------------------------------------- P_14 Scaredy-shroom
            var scaredySlot = SlotOf(runtime, "SCAREDY_SHROOM");
            var scaredyPlanted = runtime.TryPlant(scaredySlot, 1, 3);
            var scaredySnap = combat.SnapshotActors().FirstOrDefault(s => s.IsPlant && s.ActorId == "P_14");
            var scaredyHandle = scaredySnap.Handle;
            var scaredyState = bridge.TryGetActorState(scaredyHandle)!;
            var scaredyActor = (PlantActor?)ActorNodeFor(bridge, scaredyHandle);
            Check("TryPlant P_14 Scaredy-shroom at col1 row3 x=120,y=380, READY and awake at night",
                scaredyPlanted && Near(scaredySnap.X, 120f) && Near(scaredySnap.Y, 380f) && scaredyState.Health == 300 && !scaredyState.Sleeping && scaredyState.State == 0,
                $"planted={scaredyPlanted} pos=({scaredySnap.X},{scaredySnap.Y}) state={scaredyState.State} sleeping={scaredyState.Sleeping} cooldown={scaredyState.AttackCooldown}");
            var spawnScaredTarget = runtime.SpawnZombieAtForTest("Z_01", 500f, 3);
            var szSnap = combat.SnapshotActors().First(s => s.IsZombie && s.Row == 3 && s.ActorId == "Z_01" && Near(s.X, 500f, 0.6f));
            var szHandle = szSnap.Handle;
            var szState = bridge.TryGetActorState(szHandle)!;
            Check("real Z_01 target at x=500 row3 is far outside the 120px threat circle",
                spawnScaredTarget && !bridge.TryGetZombieNearPoint(scaredyState, scaredyState.X, scaredyState.Y + 20f, 120f, 1, out _),
                $"z=({szSnap.X},{szSnap.Y}) hp={szSnap.Health}");
            var shotsBeforeScaredy = scaredyState.ShotsFired;
            BattleProjectile? firstPuff = null;
            var firstPuffObserved = false;
            var firstPuffTick = -1;
            for (var i = 0; i < 400 && !firstPuffObserved; i++)
            {
                runtime.Step();
                if (runtime.Projectiles.Any(p => p.ProjectileId == "SCAREDY_PUFF"))
                {
                    firstPuff = runtime.Projectiles.First(p => p.ProjectileId == "SCAREDY_PUFF");
                    firstPuffObserved = true;
                    firstPuffTick = runtime.BattleTick;
                }
            }
            // Bridge actor step spawns at (plantX+29, plantY+21); UpdateProjectiles in the same Step advances X by 3.33.
            Check("P_14 fires real SCAREDY_PUFF StraightSporeProjectile at original origin mX+29,mY+21 (observed after same-tick projectile move +3.33)",
                firstPuffObserved && firstPuff is StraightSporeProjectile && firstPuff.ProjectileId == "SCAREDY_PUFF" && firstPuff.Row == 3 && firstPuff.Damage == 20 &&
                Near(firstPuff.X, 120f + 29f + 3.33f) && Near(firstPuff.Y, 380f + 21f) && firstPuff.VelocityX > 3.32f && firstPuff.VelocityX < 3.34f,
                firstPuff is not null ? $"{firstPuff.GetType().Name} {firstPuff.ProjectileId} x={firstPuff.X} y={firstPuff.Y} vx={firstPuff.VelocityX} dmg={firstPuff.Damage} row={firstPuff.Row}" : "no projectile");
            Check("P_14 fire released a SCAREDY_PUFF and shot clip is still active (ShotsFired=1, ShotTick=24)",
                scaredyState.ShotsFired == shotsBeforeScaredy + 1 && scaredyState.ShotActive && scaredyState.ShotTick == 24 &&
                scaredyActor?.Sprite?.Body?.CurrentAnimation?.Name == "anim_shooting",
                $"shots={scaredyState.ShotsFired} active={scaredyState.ShotActive} tick={scaredyState.ShotTick} anim={scaredyActor?.Sprite?.Body?.CurrentAnimation?.Name}");
            Check("P_14 audio cue puff logged on real LevelAudioBridge",
                runtime.Audio.CueLog.Any(c => string.Equals(c, "puff", StringComparison.OrdinalIgnoreCase)),
                $"cueLogTail=[{string.Join(",", runtime.Audio.CueLog.Skip(Math.Max(0, runtime.Audio.CueLog.Count - 10)))}]");
            // Move the real zombie body to the inclusive radius boundary: zX+36 = 120+120.
            szState.X = 120f + 84f;
            szState.Speed = 0f;
            var clearTick = -1;
            var lowerTick = -1;
            string lowerAnim = string.Empty;
            for (var i = 0; i < 120 && lowerTick < 0; i++)
            {
                runtime.Step();
                if (clearTick < 0 && !scaredyState.ShotActive) clearTick = runtime.BattleTick;
                if (scaredyState.State == ThreatHideComponent.StateLowering && lowerTick < 0)
                {
                    lowerTick = runtime.BattleTick;
                    lowerAnim = scaredyActor?.Sprite?.Body?.CurrentAnimation?.Name ?? string.Empty;
                }
            }
            Check("P_14 stays shooting through anim_shooting tail; hide starts the tick after ShotActive clears",
                clearTick > 0 && lowerTick == clearTick + 1 && clearTick > firstPuffTick,
                $"firstPuffSeenTick={firstPuffTick} clearTick={clearTick} lowerTick={lowerTick} delta={lowerTick - clearTick}");
            Check("P_14 inclusive 120px boundary triggers LOWERING: timer=130, launcher reset 150 -> 149, anim_scared, no new shot",
                lowerTick > 0 && scaredyState.State == ThreatHideComponent.StateLowering && scaredyState.StateTimer == 130 &&
                scaredyState.AttackCooldown == 149 && scaredyState.ShotsFired == shotsBeforeScaredy + 1 && lowerAnim == "anim_scared",
                $"state={scaredyState.State} timer={scaredyState.StateTimer} cooldown={scaredyState.AttackCooldown} shots={scaredyState.ShotsFired} anim={lowerAnim}");
            var lowerStart = lowerTick;
            for (var i = 0; i < 129; i++) runtime.Step();
            Check("P_14 still LOWERING 129 ticks later with timer 1 and launcher pinned to 149",
                scaredyState.State == ThreatHideComponent.StateLowering && scaredyState.StateTimer == 1 && scaredyState.AttackCooldown == 149,
                $"offset={runtime.BattleTick - lowerStart} state={scaredyState.State} timer={scaredyState.StateTimer} cooldown={scaredyState.AttackCooldown}");
            runtime.Step();
            var scaredAnim = scaredyActor?.Sprite?.Body?.CurrentAnimation?.Name ?? string.Empty;
            // r92: original PlayBodyReanim("anim_scaredidle", REANIM_LOOP, 10, 0.0f) keeps the
            // previous 10fps rate (mAnimRate is only assigned when theAnimRate > 0): 11-frame loop.
            Check("P_14 enters SCARED exactly after 130 lowering ticks: timer 0, anim_scaredidle loops at retained 10fps",
                runtime.BattleTick - lowerStart == 130 && scaredyState.State == ThreatHideComponent.StateScared && scaredyState.StateTimer == 0 &&
                scaredAnim == "anim_scaredidle" && Math.Abs((scaredyActor?.Sprite?.Body?.Speed ?? -1f) - 10f / 12f) < 0.001f,
                $"offset={runtime.BattleTick - lowerStart} state={scaredyState.State} anim={scaredAnim} speed={scaredyActor?.Sprite?.Body?.Speed}");
            for (var i = 0; i < 300; i++) runtime.Step();
            Check("P_14 while SCARED stays hidden and never starts/shoots a SCAREDY_PUFF (cooldown reset to149 each tick)",
                scaredyState.State == ThreatHideComponent.StateScared && scaredyState.ShotsFired == shotsBeforeScaredy + 1 && scaredyState.AttackCooldown == 149,
                $"state={scaredyState.State} shots={scaredyState.ShotsFired} cooldown={scaredyState.AttackCooldown}");
            // One pixel past the inclusive radius: body left=241 => dx=121 >120. Still within shooter range.
            szState.X = 120f + 85f;
            szState.Speed = 0f;
            runtime.Step();
            var raiseAnim = scaredyActor?.Sprite?.Body?.CurrentAnimation?.Name ?? string.Empty;
            var raiseTimer = scaredyState.StateTimer;
            Check("P_14 1px outside 120px circle enters RAISING with timer in [84,143], anim_grow, cooldown 149",
                scaredyState.State == ThreatHideComponent.StateRaising && raiseTimer >= 84 && raiseTimer <= 143 &&
                scaredyState.AttackCooldown == 149 && raiseAnim == "anim_grow" && scaredyState.ShotsFired == shotsBeforeScaredy + 1,
                $"state={scaredyState.State} timer={raiseTimer} cooldown={scaredyState.AttackCooldown} anim={raiseAnim}");
            for (var i = 1; i < raiseTimer; i++) runtime.Step();
            Check("P_14 still RAISING at timer 1, no shot",
                scaredyState.State == ThreatHideComponent.StateRaising && scaredyState.StateTimer == 1 && scaredyState.ShotsFired == shotsBeforeScaredy + 1,
                $"state={scaredyState.State} timer={scaredyState.StateTimer} shots={scaredyState.ShotsFired}");
            runtime.Step();
            var readyTick = runtime.BattleTick;
            Check("P_14 raising completion returns READY with idle clip and cooldown 148 (resumes previous 149)",
                scaredyState.State == ThreatHideComponent.StateReady && scaredyState.StateTimer == 0 && scaredyState.AttackCooldown == 148 &&
                scaredyActor?.Sprite?.Body?.CurrentAnimation?.Name == "anim_idle",
                $"state={scaredyState.State} cooldown={scaredyState.AttackCooldown} anim={scaredyActor?.Sprite?.Body?.CurrentAnimation?.Name}");
            for (var i = 0; i < 147; i++) runtime.Step();
            Check("P_14 does not regain its shot immediately: still ShotsFired=1 after 147 ready ticks",
                scaredyState.ShotsFired == shotsBeforeScaredy + 1,
                $"elapsed={runtime.BattleTick - readyTick} shots={scaredyState.ShotsFired} cooldown={scaredyState.AttackCooldown}");
            for (var i = 0; i < 60 && scaredyState.ShotsFired == shotsBeforeScaredy + 1; i++) runtime.Step();
            Check("P_14 second shot fires exactly 172 ticks after READY (148 reload + 24 shot animation)",
                scaredyState.ShotsFired == shotsBeforeScaredy + 2 && runtime.BattleTick - readyTick == 172,
                $"delta={runtime.BattleTick - readyTick} shots={scaredyState.ShotsFired}");
            _metrics.Add($"P14 lowerTick={lowerTick} lowerStart={lowerStart} raiseTimer={raiseTimer} readyTick={readyTick} secondShotDelta={runtime.BattleTick - readyTick}");

            GD.Print($"NIGHTPLANTA54 SUMMARY checks={_checks} failures={_failures}");
            _metrics.Add($"SUMMARY checks={_checks} failures={_failures}");
            File.WriteAllText(Path.Combine(AbsolutePath(_outDir), "probe-metrics.txt"), string.Join("\n", _metrics) + "\n");
        }
        catch (Exception exception)
        {
            _failures++;
            GD.PrintErr("NIGHTPLANTA54 EXCEPTION " + exception);
            _metrics.Add("EXCEPTION " + exception);
        }
        finally
        {
            Engine.TimeScale = 1.0;
            if (level is not null)
            {
                level.QueueFree();
                await NextFrames(2);
            }
        }
        GetTree().Quit(_failures == 0 && _checks > 0 ? 0 : 1);
    }
}
