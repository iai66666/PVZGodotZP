using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.Level;

namespace PVZGodotZP.Dev;

/// <summary>
/// r41 independent wave-health verification. Unlike the armor probe's injected handle list,
/// this probe lets the real LevelRuntime.SpawnWave create two synthetic generic point-budget
/// waves and observes the public wave-start/threshold/HUD values plus the private current
/// sum through the production method. It checks armor-weighted start values, armor-only
/// damage affecting the current value and progress meter, same-wave filtering, dead exclusion,
/// and that a living headless zombie is still included.
/// Run: Godot_console.exe --headless --path . res://src/Dev/WaveHealthR41Probe.tscn
/// </summary>
public partial class WaveHealthR41Probe : Node2D
{
    private const int SpawnTickLimit = 2000;
    private int _checks;
    private int _failures;
    private static readonly MethodInfo WaveHealthMethod =
        typeof(LevelRuntime).GetMethod("TotalZombiesHealthInWave", BindingFlags.NonPublic | BindingFlags.Instance)
        ?? throw new InvalidOperationException("TotalZombiesHealthInWave not found");

    private sealed class Rig
    {
        public required LevelRuntime Runtime;
        public required ActorSceneBridge Bridge;
        public required LevelAudioBridge Audio;
        public required Node2D Layer;
        public required IActorCombatBridge Combat;
    }

    private void Check(string name, bool ok, string detail = "")
    {
        _checks++;
        if (!ok) _failures++;
        var line = "WAVEHEALTH41 " + (ok ? "PASS " : "FAIL ") + name + (detail.Length > 0 ? " | " + detail : "");
        GD.Print(line);
        if (!ok) GD.PrintErr(line);
    }

    private static void Note(string text) => GD.Print("WAVEHEALTH41 INFO " + text);

    private static readonly ActorCatalog Catalog = ActorCatalog.LoadEmbedded();

    public override void _Ready()
    {
        try
        {
            var assets = new LevelAssets();
            var data = GameDataLoader.LoadEmbedded();
            RunDataFlagChecks();
            RunSpawnArmorHudScenario(assets, data);
            RunArmorDamageAdvanceScenario(assets, data);
            RunBungeeExclusionScenario(assets, data);
        }
        catch (Exception ex)
        {
            _failures++;
            GD.PrintErr("WAVEHEALTH41 EXCEPTION " + ex);
        }
        GD.Print($"WAVEHEALTH41 DONE checks={_checks} failures={_failures}");
        GetTree().Quit(_failures == 0 && _checks > 0 ? 0 : 1);
    }

    private static int CurrentWaveHealth(LevelRuntime runtime, int waveIndex) =>
        (int)WaveHealthMethod.Invoke(runtime, new object[] { waveIndex })!;

    private static LevelDefinition PointsDefinition(string id, IReadOnlyList<string> wave0,
        IReadOnlyList<string> wave1, int minElapsedTicks, int normalCountdown) => new()
    {
        SchemaVersion = LevelDefinition.CurrentSchemaVersion,
        Index = 1,
        Id = id,
        Area = 1,
        Sub = 1,
        Type = "adventure",
        Terrain = new LevelTerrainDefinition { Kind = "day", Rows = 1, PlayableRows = new List<int> { 0 } },
        StartingSun = 25,
        SeedBank = new LevelSeedBankDefinition { Mode = "locked", Capacity = 1, Seeds = new List<string> { "PEASHOOTER" } },
        AllowedZombies = wave0.Concat(wave1).Distinct(StringComparer.Ordinal).ToList(),
        Waves = new LevelWavesDefinition
        {
            Mode = "points",
            Count = 2,
            FirstCountdown = 1,
            // r109: this probe asserts the trigger-tick wave-health oracle against all five
            // zombies already being live snapshots on that tick. Pin its synthetic level to the
            // legacy same-tick whole-wave path (0 disables the data-driven stagger); product
            // levels keep the default 20-tick stagger (covered by R109WaveStaggerProbe/selftests).
            SpawnStaggerTicks = 0,
            HugeWave = new LevelHugeWaveDefinition { WarningTicks = 750, TriggerAtCountdown = 5, WarningTextKey = "" },
            HealthAdvance = new LevelHealthAdvanceDefinition
            {
                MinFraction = 0.5,
                MaxFraction = 0.65,
                FloorCountdown = 200,
                MinElapsedTicks = minElapsedTicks,
            },
            Points = new LevelPointRulesDefinition
            {
                BasePoints = 0, PointsEveryWaves = 1, PointsStep = 0, MaxZombiesPerWave = 10,
                FlagWaveEvery = 0, FlagWaves = new List<int>(), FlagPlainZombieCap = 0,
                FinalWaveAddAllAllowed = false,
                Introduction = new LevelIntroductionDefinition { AddAtHalf = false, AddAtFinal = false },
                Countdown = new LevelCountdownDefinition { Normal = normalCountdown, RandomRange = 0, AfterFlag = normalCountdown },
                Budgets = new List<LevelWaveBudgetDefinition>
                {
                    new() { Index = 0, IsFlag = false, ForcedZombies = wave0.ToList(), SpendBudget = 0 },
                    new() { Index = 1, IsFlag = false, ForcedZombies = wave1.ToList(), SpendBudget = 0 },
                },
            },
        },
    };

    private Rig CreateRig(LevelAssets assets, GameData data, LevelDefinition definition, uint seed, string name)
    {
        var layer = new Node2D { Name = "WaveHealthR41_" + name };
        AddChild(layer);
        var bridge = new ActorSceneBridge(assets);
        var audio = new LevelAudioBridge(this);
        var plan = LevelInterpreter.Interpret(definition, data);
        var runtime = new LevelRuntime(data, definition, plan, assets, audio, bridge, layer,
            seed: seed, playerName: "WaveHealth41", deferStartupAudio: true,
            chooserProfile: new SeedChooserProfile { Level = 8, Unlocks = new[] { "PEASHOOTER" } },
            chooserPolicy: SeedChooserPolicyKind.UnlockCount);
        if (runtime.Phase == LevelPhase.Chooser)
            runtime.ConfirmChooser(new[] { "PEASHOOTER" });
        runtime.SkipToBattle();
        var rig = new Rig { Runtime = runtime, Bridge = bridge, Audio = audio, Layer = layer, Combat = bridge };
        Check($"{name}: real LevelRuntime reaches Battle through chooser/skip", runtime.Phase == LevelPhase.Battle,
            $"phase={runtime.Phase} chooser={runtime.ChooserEnabled} decision={runtime.ChooserDecision?.Reason}");
        return rig;
    }

    private static List<ActorSnapshot> StepToWave(LevelRuntime runtime, IActorCombatBridge combat, int expectedWaveIndex)
    {
        var guard = 0;
        while (runtime.WaveIndex < expectedWaveIndex && guard++ < SpawnTickLimit && runtime.Phase == LevelPhase.Battle)
            runtime.Step();
        if (runtime.WaveIndex < expectedWaveIndex || runtime.Phase != LevelPhase.Battle)
            throw new InvalidOperationException($"wave {expectedWaveIndex} did not spawn: index={runtime.WaveIndex} phase={runtime.Phase} tick={runtime.BattleTick}");
        return combat.SnapshotActors().Where(s => s.IsZombie && s.IsAlive).ToList();
    }

    private static ActorSnapshot Snap(Rig rig, int handle) =>
        rig.Combat.SnapshotActors().First(s => s.Handle == handle);

    private static bool Hit(Rig rig, int handle, int amount) =>
        rig.Combat.ApplyDamageToActor(handle, amount, DamageKind.Normal);

    private static void FreezeAi(Rig rig, IEnumerable<ActorSnapshot> zombies)
    {
        foreach (var zombie in zombies)
            rig.Bridge.SetAiEnabled(new ActorSceneHandle(zombie.Handle, zombie.ActorId, zombie.X, zombie.Y, zombie.Row, true), false);
    }

    private void RunSpawnArmorHudScenario(LevelAssets assets, GameData data)
    {
        var wave0 = new[] { "CONEHEAD_ZOMBIE", "BUCKETHEAD_ZOMBIE", "SCREEN_DOOR_ZOMBIE", "NEWSPAPER_ZOMBIE", "ZOMBIE" };
        // Wave 0: cone 270+370=640, bucket 270+1100=1370, screen-door 270+1100*0.2=490,
        // newspaper 270+150*0.2=300, plain 270; expected weighted total = 3070.
        var definition = PointsDefinition("wavehealth-r41-spawn-hud-synthetic", wave0, new[] { "ZOMBIE" }, 100000, 100000);
        var rig = CreateRig(assets, data, definition, 0x41E001u, "SpawnArmorHud");
        var runtime = rig.Runtime;
        var preWave = rig.Combat.SnapshotActors().Where(s => s.IsZombie && s.IsAlive).Select(s => s.Handle).ToHashSet();
        var aliveAfterSpawn = StepToWave(runtime, rig.Combat, 1);
        var waveZombies = aliveAfterSpawn.Where(s => !preWave.Contains(s.Handle)).ToList();
        var spawnTick = runtime.BattleTick;
        var start = runtime.ZombieHealthWaveStart;
        var threshold = runtime.ZombieHealthToNextWave;
        var currentAtSpawn = CurrentWaveHealth(runtime, 0);
        Note($"spawn tick={spawnTick} waveIndex={runtime.WaveIndex} count={waveZombies.Count} start={start} threshold={threshold} current={currentAtSpawn} meter={runtime.ProgressMeterWidth}");
        Check("real SpawnWave spawns exactly the five weighted wave-0 zombies",
            waveZombies.Count == 5 && waveZombies.Select(z => z.ActorId).OrderBy(x => x).SequenceEqual(new[] { "Z_01", "Z_02", "Z_03", "Z_06", "Z_07" }),
            $"count={waveZombies.Count} ids=[{string.Join(",", waveZombies.Select(z => z.ActorId).OrderBy(x => x))}]");
        Check("wave-start total = 3070 = cone640 + bucket1370 + door490 + newspaper300 + plain270 (not body-only 1350)",
            start == 3070 && currentAtSpawn == 3070, $"start={start} current={currentAtSpawn} bodyOnly=1350");
        Check("next-wave threshold is rolled from the armor-weighted wave start (1535..1995), not the body-only range 675..877",
            threshold >= 1535 && threshold <= 1995, $"threshold={threshold} start={start}");
        FreezeAi(rig, waveZombies);
        var byId = waveZombies.ToDictionary(z => z.ActorId, z => z.Handle);
        var cone = byId["Z_02"];
        var bucket = byId["Z_03"];
        var door = byId["Z_07"];
        var newspaper = byId["Z_06"];
        var plain = byId["Z_01"];

        for (var i = 0; i < 20; i++) runtime.Step();
        // UpdateProgressMeter clamps the minimum length to 1, so the first %20 catch-up
        // tick (BattleTick 20) moves width 0 -> 1 even without damage; with only the tiny
        // 1/100000 countdown fraction it then stays at 1 until something else advances it.
        Check("undamaged HUD baseline reaches only the clamped minimum width 1 by tick21 (no health progress)",
            runtime.ProgressMeterWidth == 1 && runtime.ZombieHealthWaveStart == 3070 && CurrentWaveHealth(runtime, 0) == 3070,
            $"meter={runtime.ProgressMeterWidth} start={runtime.ZombieHealthWaveStart} current={CurrentWaveHealth(runtime, 0)} tick={runtime.BattleTick}");

        var hitBucket = Hit(rig, bucket, 1100);
        var bucketAfter = Snap(rig, bucket);
        var afterBucket = CurrentWaveHealth(runtime, 0);
        Note($"bucket armor-only damage 1100 -> body={bucketAfter.Health} helmet={bucketAfter.HelmetHealth} current={afterBucket} meter={runtime.ProgressMeterWidth}");
        Check("bucket: 1100 armor-only damage leaves body270/helmet0/alive; current total drops 3070 -> 1970",
            !hitBucket && bucketAfter.IsAlive && bucketAfter.Health == 270 && bucketAfter.HelmetHealth == 0 && afterBucket == 1970,
            $"body={bucketAfter.Health} helmet={bucketAfter.HelmetHealth} alive={bucketAfter.IsAlive} current={afterBucket}");

        Hit(rig, cone, 370);
        var coneAfter = Snap(rig, cone);
        var afterCone = CurrentWaveHealth(runtime, 0);
        Check("cone: 370 armor-only damage leaves body270/helmet0/alive; current total drops 1970 -> 1600",
            coneAfter.IsAlive && coneAfter.Health == 270 && coneAfter.HelmetHealth == 0 && afterCone == 1600,
            $"body={coneAfter.Health} helmet={coneAfter.HelmetHealth} alive={coneAfter.IsAlive} current={afterCone}");

        Hit(rig, door, 1100);
        var doorAfter = Snap(rig, door);
        var afterDoor = CurrentWaveHealth(runtime, 0);
        Check("screen-door: 1100 shield-only damage leaves body270/shield0/alive; current total drops 1600 -> 1380 (weighted 220)",
            doorAfter.IsAlive && doorAfter.Health == 270 && doorAfter.ShieldHealth == 0 && afterDoor == 1380,
            $"body={doorAfter.Health} shield={doorAfter.ShieldHealth} alive={doorAfter.IsAlive} current={afterDoor}");

        Hit(rig, newspaper, 150);
        var paperAfter = Snap(rig, newspaper);
        var stripped = CurrentWaveHealth(runtime, 0);
        Check("newspaper: 150 shield-only damage leaves body270/shield0/alive; current total drops 1380 -> 1350 (weighted 30)",
            paperAfter.IsAlive && paperAfter.Health == 270 && paperAfter.ShieldHealth == 0 && stripped == 1350,
            $"body={paperAfter.Health} shield={paperAfter.ShieldHealth} alive={paperAfter.IsAlive} current={stripped}");
        Check("after stripping all armor only the five 270-HP bodies remain in the sum (1350); wave-start snapshot is unchanged",
            stripped == 1350 && runtime.ZombieHealthWaveStart == 3070 && runtime.ZombieHealthToNextWave == threshold,
            $"current={stripped} start={runtime.ZombieHealthWaveStart} threshold={runtime.ZombieHealthToNextWave}");

        // A manually spawned live bucket is not part of the tracked wave-0 handle set (the
        // same mFromWave gate as the original function); it must not enter the current sum.
        var rowY = BoardGeometry.GridToPixelY(0, 0, TerrainKind.Day) - 40f;
        var untrackedHandle = rig.Bridge.Spawn(new ActorSpawnRequest("Z_03", 700f, rowY, 0, false, false,
            string.Empty, Array.Empty<string>()));
        var untracked = untrackedHandle.Id;
        var withUntracked = CurrentWaveHealth(runtime, 0);
        Check("untracked live bucket1370 outside wave-0 handle set does not change current1350 (same-wave gate)",
            untracked != 0 && Snap(rig, untracked).IsAlive && Snap(rig, untracked).HelmetHealth == 1100 && withUntracked == 1350,
            $"untracked={untracked} alive={Snap(rig, untracked).IsAlive} helmet={Snap(rig, untracked).HelmetHealth} current={withUntracked}");

        for (var i = 0; i < 200; i++) runtime.Step();
        var meterAfter = runtime.ProgressMeterWidth;
        Check("HUD meter proves armor-aware current health: from undamaged baseline1, after armor-only damage it advances to 11 by +200 ticks (one +1 per 20 ticks), not a body-only frozen1",
            meterAfter == 11 && runtime.ZombieHealthWaveStart == 3070 && runtime.ZombieHealthToNextWave == threshold,
            $"meter={meterAfter} baseline=1 tick={runtime.BattleTick} start={runtime.ZombieHealthWaveStart} threshold={runtime.ZombieHealthToNextWave} countdown={runtime.WaveCountdown}");

        Hit(rig, plain, 190);
        var headless = Snap(rig, plain);
        var afterHeadDrop = CurrentWaveHealth(runtime, 0);
        Check("living headless tracked zombie (body80, HeadDropped=true, IsAlive=true) is still counted: current 1350 -> 1160",
            headless.IsAlive && headless.HeadDropped && headless.Health == 80 && afterHeadDrop == 1160,
            $"alive={headless.IsAlive} dropped={headless.HeadDropped} body={headless.Health} current={afterHeadDrop}");

        var died = Hit(rig, plain, 1000);
        var deadSnap = Snap(rig, plain);
        var afterDeath = CurrentWaveHealth(runtime, 0);
        Check("killing one tracked body excludes the dying/dead zombie immediately: 1160 -> 1080 while the 4 other bodies remain",
            died && !deadSnap.IsAlive && deadSnap.Health == 0 && afterDeath == 1080,
            $"died={died} alive={deadSnap.IsAlive} body={deadSnap.Health} current={afterDeath}");

        Hit(rig, untracked, 1100);
        var untrackedAfter = Snap(rig, untracked);
        Check("damage to untracked bucket never changes wave-0 current total (still 1080); its own armor is independent",
            untrackedAfter.IsAlive && untrackedAfter.Health == 270 && untrackedAfter.HelmetHealth == 0 && CurrentWaveHealth(runtime, 0) == 1080,
            $"untrackedBody={untrackedAfter.Health} untrackedHelmet={untrackedAfter.HelmetHealth} current={CurrentWaveHealth(runtime, 0)}");

        rig.Bridge.Clear();
        rig.Layer.QueueFree();
    }

    private void RunArmorDamageAdvanceScenario(LevelAssets assets, GameData data)
    {
        // Only a bucket in wave 0: body270 + helmet1100 = 1370 (body-only would be 270).
        var definition = PointsDefinition("wavehealth-r41-advance-synthetic", new[] { "BUCKETHEAD_ZOMBIE" }, new[] { "ZOMBIE" }, 0, 100000);
        var rig = CreateRig(assets, data, definition, 0x41E002u, "ArmorDamageAdvance");
        var runtime = rig.Runtime;
        var alive = StepToWave(runtime, rig.Combat, 1);
        var bucket = alive.Single(z => z.ActorId == "Z_03");
        var start = runtime.ZombieHealthWaveStart;
        var threshold = runtime.ZombieHealthToNextWave;
        var spawnTick = runtime.BattleTick;
        FreezeAi(rig, alive);
        Note($"advance spawn tick={spawnTick} start={start} threshold={threshold} current={CurrentWaveHealth(runtime, 0)} countdown={runtime.WaveCountdown} floor={runtime.ProgressMeterWidth}");
        Check("bucket-only wave start is 1370 and threshold is rolled from 1370 (685..890), not 270 body-only (135..175)",
            start == 1370 && threshold >= 685 && threshold <= 890 && CurrentWaveHealth(runtime, 0) == 1370,
            $"start={start} threshold={threshold} current={CurrentWaveHealth(runtime, 0)}");

        runtime.Step();
        var countdownBefore = runtime.WaveCountdown;
        Check("one elapsed tick with full 1370 health does not trigger early advance (countdown 99999)",
            runtime.WaveIndex == 1 && countdownBefore == 99999 && countdownBefore > 200,
            $"waveIndex={runtime.WaveIndex} countdown={countdownBefore} tick={runtime.BattleTick}");

        Hit(rig, bucket.Handle, 700);
        var afterHit = Snap(rig, bucket.Handle);
        var current = CurrentWaveHealth(runtime, 0);
        Check("bucket after 700 armor-only damage: body270 + helmet400 = 670; threshold untouched; current health is at or below threshold",
            afterHit.IsAlive && afterHit.Health == 270 && afterHit.HelmetHealth == 400 && current == 670 && current <= threshold,
            $"body={afterHit.Health} helmet={afterHit.HelmetHealth} current={current} threshold={threshold}");

        runtime.Step();
        var advancedCountdown = runtime.WaveCountdown;
        Check("next tick: armor-weighted current670 <= threshold snaps the inter-wave countdown to floor 200 (early wave advance uses armor)",
            runtime.WaveIndex == 1 && advancedCountdown == 200 && runtime.Phase == LevelPhase.Battle,
            $"waveIndex={runtime.WaveIndex} countdown={advancedCountdown} tick={runtime.BattleTick} current={CurrentWaveHealth(runtime, 0)} threshold={threshold}");

        var guard = 0;
        while (runtime.WaveIndex < 2 && guard++ < 1000 && runtime.Phase == LevelPhase.Battle) runtime.Step();
        var afterNext = CurrentWaveHealth(runtime, 1);
        var stillWave0 = CurrentWaveHealth(runtime, 0);
        Check("early-advanced wave 1 spawns after the 200-tick floor; its own start is plain270 while wave0 keeps bucket current670",
            runtime.WaveIndex == 2 && guard >= 199 && guard <= 201 && runtime.ZombieHealthWaveStart == 270 && afterNext == 270 && stillWave0 == 670,
            $"waveIndex={runtime.WaveIndex} steps={guard} nextStart={runtime.ZombieHealthWaveStart} wave1Current={afterNext} wave0Current={stillWave0} tick={runtime.BattleTick}");

        Note("thresholds used for early advance: " + $"wave0={threshold} next={runtime.ZombieHealthToNextWave}");
        Hit(rig, bucket.Handle, 400);
        Check("wave0 bucket armor break to body270: wave0 current ->270 while wave1 stays270",
            CurrentWaveHealth(runtime, 0) == 270 && CurrentWaveHealth(runtime, 1) == 270,
            $"wave0={CurrentWaveHealth(runtime, 0)} wave1={CurrentWaveHealth(runtime, 1)}");
        var killed = Hit(rig, bucket.Handle, 270);
        Check("wave0 bucket death: wave0 current ->0 while the already-spawned wave1 still contributes270",
            killed && CurrentWaveHealth(runtime, 0) == 0 && CurrentWaveHealth(runtime, 1) == 270,
            $"killed={killed} wave0={CurrentWaveHealth(runtime, 0)} wave1={CurrentWaveHealth(runtime, 1)}");

        rig.Bridge.Clear();
        rig.Layer.QueueFree();
    }

    private void RunDataFlagChecks()
    {
        var flagged = Catalog.Zombies.Where(z => z.ExcludeFromWaveHealth).Select(z => z.Id).ToArray();
        var bungee = Catalog.Get("Z_21");
        Check("actor data flag: only Z_21 BUNGEE_ZOMBIE declares ExcludeFromWaveHealth=true (no actor-id branch in LevelRuntime)",
            bungee.LegacyIndex == 20 && bungee.LegacyId == "BUNGEE_ZOMBIE" && flagged.SequenceEqual(new[] { "Z_21" }),
            $"flagged=[{string.Join(",", flagged)}] bungeeIndex={bungee.LegacyIndex} legacy={bungee.LegacyId}");
    }

    private void RunBungeeExclusionScenario(LevelAssets assets, GameData data)
    {
        // Both actors are alive in the same wave. Original Board::TotalZombiesHealthInWave
        // excludes ZOMBIE_BUNGEE (type 0x14) but counts the ordinary zombie's 270 body.
        var definition = PointsDefinition("wavehealth-r41-bungee-synthetic", new[] { "BUNGEE_ZOMBIE", "ZOMBIE" },
            new[] { "ZOMBIE" }, 100000, 100000);
        var rig = CreateRig(assets, data, definition, 0x41E003u, "BungeeExclusion");
        var runtime = rig.Runtime;
        var alive = StepToWave(runtime, rig.Combat, 1);
        var bungee = alive.SingleOrDefault(z => z.ActorId == "Z_21");
        var plain = alive.SingleOrDefault(z => z.ActorId == "Z_01");
        var start = runtime.ZombieHealthWaveStart;
        var threshold = runtime.ZombieHealthToNextWave;
        var current = CurrentWaveHealth(runtime, 0);
        Note($"bungee spawn tick={runtime.BattleTick} zombies={alive.Count} ids=[{string.Join(",", alive.Select(z => z.ActorId))}] " +
             $"bungeeAlive={bungee.IsAlive} bungeeHealth={bungee.Health} bungeeFlag={bungee.ExcludeFromWaveHealth} plainFlag={plain.ExcludeFromWaveHealth} start={start} threshold={threshold} current={current}");
        Check("real SpawnWave spawns both alive Z_21 Bungee(450, flagged) and Z_01 plain(270, not flagged) in wave0",
            alive.Count == 2 && bungee.Handle != 0 && bungee.IsAlive && bungee.Health == 450 && bungee.ExcludeFromWaveHealth &&
            plain.Handle != 0 && plain.IsAlive && plain.Health == 270 && !plain.ExcludeFromWaveHealth,
            $"ids=[{string.Join(",", alive.Select(z => z.ActorId))}] bungeeAlive={bungee.IsAlive} bungeeHealth={bungee.Health} flag={bungee.ExcludeFromWaveHealth} plainAlive={plain.IsAlive} plainFlag={plain.ExcludeFromWaveHealth}");
        Check("wave-start and current health count only the same-wave plain270; live Bungee450 is excluded, threshold rolls from270",
            start == 270 && current == 270 && threshold >= 135 && threshold <= 175,
            $"start={start} current={current} threshold={threshold} wouldIncludeBungee=720");
        Check("snapshot transport carries the data flag (Z_21 true, Z_01 false)",
            bungee.ExcludeFromWaveHealth && !plain.ExcludeFromWaveHealth,
            $"Z_21={bungee.ExcludeFromWaveHealth} Z_01={plain.ExcludeFromWaveHealth}");

        rig.Bridge.Clear();
        rig.Layer.QueueFree();
    }
}
