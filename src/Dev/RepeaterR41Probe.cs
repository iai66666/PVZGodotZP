using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.Level;
using PVZGodotZP.Presentation.Actors;
using PVZGodotZP.Presentation.Reanim;

namespace PVZGodotZP.Dev;

/// <summary>
/// r41 Repeater probe. Local 1.0.0.1051 Plant::UpdateShooter 0x45F8A0 calls FindTargetAndFire
/// at mLaunchCounter==25 for Repeater (seed 7) as well as at the expiry reset; 0x464820
/// UpdateShooting fires when the decremented mShootingCounter==1. This probe drives the real
/// PlantActor/ReanimPlayer head animation and a real LevelRuntime+ActorSceneBridge with a
/// synthetic generic level (no shipped level id), comparing against the local original model.
/// Run: Godot --headless --path . res://src/Dev/RepeaterR41Probe.tscn
/// </summary>
public partial class RepeaterR41Probe : Node2D
{
    private int _checks;
    private int _failures;

    private void Check(string name, bool ok, string detail = "")
    {
        _checks++;
        if (!ok) _failures++;
        var line = "REPEATER41 " + (ok ? "PASS " : "FAIL ") + name + (detail.Length > 0 ? " | " + detail : "");
        GD.Print(line);
        if (!ok) GD.PrintErr(line);
    }

    private static void Note(string text) => GD.Print("REPEATER41 INFO " + text);

    public override void _Ready()
    {
        try
        {
            var assets = new LevelAssets();
            var data = GameDataLoader.LoadEmbedded();
            var catalog = ActorCatalog.LoadEmbedded();
            var library = assets.ReanimLibrary ?? throw new InvalidOperationException("ReanimLibrary missing");
            CheckData(catalog);
            RunDirectShooters(catalog, library);
            RunFpsInvariance(catalog, library);
            RunLevelRuntimeIntegration(assets, data);
        }
        catch (Exception ex)
        {
            _failures++;
            GD.PrintErr("REPEATER41 EXCEPTION " + ex);
        }
        GD.Print($"REPEATER41 DONE checks={_checks} failures={_failures}");
        GetTree().Quit(_failures == 0 && _checks > 0 ? 0 : 1);
    }

    // ------------------------------------------------------------------ data / original contract
    private void CheckData(ActorCatalog catalog)
    {
        var repeater = catalog.Plants.Single(p => p.Id == "P_08");
        var pea = catalog.GetPlant(0);
        var snow = catalog.Plants.Single(p => p.Id == "P_06");
        var rShooter = repeater.FindComponent("shooter")!;
        var rShoot = repeater.Shoot!;
        Check("P_08 data: burstCount 2, launchRate 150, reset jitter 15",
            rShooter.GetInt("burstCount", 0) == 2 && rShooter.GetInt("launchRate", 0) == 150 && rShooter.GetInt("launchResetJitter", 0) == 15);
        Check("P_08 original shooting contract: counter 26, rate 45 fps, FireTick 25, FireFrame 11.25, secondaryStartDelayTicks 125",
            rShoot.Counter == 26 && Math.Abs(rShoot.Rate - 45f) < 0.0001f && rShoot.FireTick == 25 &&
            Math.Abs(rShoot.FireFrame - 11.25f) < 0.0001f && rShoot.SecondaryStartDelayTicks == 125,
            $"counter={rShoot.Counter} rate={rShoot.Rate} fireTick={rShoot.FireTick} fireFrame={rShoot.FireFrame} secondaryDelay={rShoot.SecondaryStartDelayTicks}");
        Check("P_08 secondary trigger counter = launchRate - 125 = 25", 150 - rShoot.SecondaryStartDelayTicks == 25);
        Check("dead burstIntervalTicks field is absent from runtime data (only StartDelay+counter drive the burst)",
            !rShooter.TryGet("burstIntervalTicks", out _));
        Check("P_01 Pea unchanged: burstCount1, no secondary, counter35 rate35 FireTick34",
            pea.FindComponent("shooter")!.GetInt("burstCount", 0) == 1 && pea.Shoot!.SecondaryStartDelayTicks == 0 &&
            pea.Shoot.Counter == 35 && Math.Abs(pea.Shoot.Rate - 35f) < 0.0001f && pea.Shoot.FireTick == 34);
        Check("P_06 SnowPea unchanged: burstCount1, no secondary, counter35 rate35 FireTick34",
            snow.FindComponent("shooter")!.GetInt("burstCount", 0) == 1 && snow.Shoot!.SecondaryStartDelayTicks == 0 &&
            snow.Shoot.Counter == 35 && Math.Abs(snow.Shoot.Rate - 35f) < 0.0001f && snow.Shoot.FireTick == 34);
    }

    /// <summary>
    /// Independent model of local 0x464820 UpdateShooting + 0x45F8A0 UpdateShooter for a
    /// Repeater with a target always present: mShootingCounter=26 and rate=45 are started by
    /// FindTargetAndFire (trigger at launchCounter==25 OR at the expiry reset); every later
    /// tick UpdateShooting decrements first and calls Fire when the value is 1; FindTargetAndFire
    /// restarts the same 26-tick animation regardless of an already running shot.
    /// </summary>
    private static List<long> ReferenceRepeaterShotTicks(uint seed, int ticks)
    {
        var rng = new Mt19937(seed);
        // r57 / R56-A01-A02 PlantInitialize order: generic body rate RandRangeFloat(10,15),
        // generic blink 400+Rand(400), launch counter Rand(151) (ShooterComponent.OnSpawn),
        // then the pea-family rate override RandRangeFloat(15,20).
        _ = rng.NextFloatRange(5f);
        var blinkCountdown = 400 + rng.NextBelow(400);
        var launch = rng.NextBelow(151);
        _ = rng.NextFloatRange(5f);
        var shooting = 0;
        var shots = new List<long>();
        for (var tick = 1; tick <= ticks; tick++)
        {
            if (shooting > 0)
            {
                shooting--;
                if (shooting == 1)
                    shots.Add(tick);
            }
            launch--;
            if (launch <= 0)
            {
                launch = 150 - rng.NextBelow(15);
                shooting = 26;
            }
            if (launch == 25)
                shooting = 26;
            // UpdateBlink (after the shooter tick): the generic DoBlink pre-roll
            // 400+Rand(400) is unconditional when the awake countdown reaches zero.
            if (blinkCountdown > 0)
            {
                blinkCountdown--;
                if (blinkCountdown == 0)
                    blinkCountdown = 400 + rng.NextBelow(400);
            }
        }
        return shots;
    }

    private static bool GapsAlternate(List<long> gaps)
    {
        for (var i = 1; i < gaps.Count; i++)
            if ((gaps[i] == 25) == (gaps[i - 1] == 25))
                return false;
        return true;
    }

    private sealed class VisualRun
    {
        public List<long> ShotTicks { get; } = new();
        public List<ActorEvent> Events { get; } = new();
        public List<ProjectileRequest> Projectiles { get; } = new();
        public List<string> Cues { get; } = new();
        public List<string> Trace { get; } = new();
        public bool VisualBound;
        public bool HasHead;
    }

    private VisualRun RunVisualShooter(ActorCatalog catalog, ReanimAssetLibrary library, string actorId,
        uint seed, int ticks, out int initialCounter)
    {
        var host = new ProbeHost(seed)
        {
            Zombie = new ActorTarget(99, ActorId.Zombie(1), 500f, 280f, 2, 270),
        };
        var layer = new Node2D { Name = "RepeaterR41Direct_" + actorId };
        AddChild(layer);
        var actor = Actor.Spawn(ActorId.Parse(actorId), catalog, library, 40f, 280f, 2,
            aiEnabled: true, isPreview: false, host: host, handle: 1, parent: layer);
        actor.SetProcess(false);
        var run = new VisualRun { VisualBound = actor.State.VisualBound, HasHead = actor.Sprite?.Head is not null };
        initialCounter = actor.State.AttackCooldown;
        var lastProjectileCount = 0;
        for (var t = 1; t <= ticks; t++)
        {
            host.Tick = t;
            var beforeEvents = host.Events.Count;
            actor.Tick(host);
            var newEvents = host.Events.Skip(beforeEvents).Where(e => e.ActorHandle == actor.State.Handle).ToList();
            foreach (var evt in newEvents)
                run.Events.Add(evt);
            if (host.Projectiles.Count > lastProjectileCount)
            {
                lastProjectileCount = host.Projectiles.Count;
                run.ShotTicks.Add(t);
                var headNow = actor.Sprite?.Head;
                run.Trace.Add($"tick={t} cooldown={actor.State.AttackCooldown} shotActive={actor.State.ShotActive} " +
                    $"shotTick={actor.State.ShotTick} shotFrame={actor.State.ShotFrame:F2} shotsFired={actor.State.ShotsFired} " +
                    $"projectiles={host.Projectiles.Count} head={headNow?.CurrentAnimation?.Name}@{headNow?.Cursor:F2} " +
                    $"blend={headNow?.MaxBlendCounter} events=[{string.Join(",", newEvents.Select(e => e.Type + ":" + e.A))}]");
            }
        }
        run.Projectiles.AddRange(host.Projectiles);
        run.Cues.AddRange(host.Cues);
        actor.QueueFree();
        layer.QueueFree();
        return run;
    }

    private void RunDirectShooters(ActorCatalog catalog, ReanimAssetLibrary library)
    {
        const uint seed = 1234;
        const int ticks = 1200;
        var repeater = RunVisualShooter(catalog, library, "P_08", seed, ticks, out var initial);
        var expected = ReferenceRepeaterShotTicks(seed, ticks);
        Note($"P_08 seed={seed} initialLaunchCounter={initial} referenceShots=[{string.Join(",", expected)}]");
        Note($"P_08 seed={seed} actualShots=[{string.Join(",", repeater.ShotTicks)}]");
        foreach (var line in repeater.Trace)
            Note("P_08 " + line);
        Check("real PlantActor P_08 is visual-bound with a real ReanimPlayer head",
            repeater.VisualBound && repeater.HasHead);
        Check("visual-bound P_08 shot ticks equal local original UpdateShooting/UpdateShooter model (seed 1234)",
            repeater.ShotTicks.SequenceEqual(expected),
            $"actual=[{string.Join(",", repeater.ShotTicks)}] expected=[{string.Join(",", expected)}]");
        if (expected.Count >= 2)
            Check("original seed 1234 first burst is ticks 109 then 134 after r57's rate/blink/launch/override spawn order (25 ticks apart, not one pea per cadence)",
                expected[0] == 109 && expected[1] == 134 && repeater.ShotTicks.Count >= 2 &&
                repeater.ShotTicks[0] == 109 && repeater.ShotTicks[1] == 134);
        var starts = repeater.Events.Where(e => e.Type == ActorEventType.ShotStarted).ToList();
        var reached = repeater.Events.Where(e => e.Type == ActorEventType.ShotFrameReached).ToList();
        var shots = repeater.Events.Where(e => e.Type == ActorEventType.Shot).ToList();
        Check("every P_08 ShotStarted reports the original 26-tick animation counter",
            starts.Count == repeater.ShotTicks.Count && starts.All(e => e.A == 26),
            $"starts={starts.Count} shots={repeater.ShotTicks.Count} values=[{string.Join(",", starts.Select(e => e.A).Distinct())}]");
        Check("every P_08 ShotFrameReached/Shot reports ShotTick 25 (mShootingCounter decremented 26 -> 1)",
            reached.Count == repeater.ShotTicks.Count && shots.Count == repeater.ShotTicks.Count &&
            reached.All(e => e.A == 25) && shots.All(e => e.A == 25),
            $"reached={reached.Count} shot={shots.Count} reachedA=[{string.Join(",", reached.Select(e => e.A).Distinct())}] shotA=[{string.Join(",", shots.Select(e => e.A).Distinct())}]");
        var gaps = repeater.ShotTicks.Zip(repeater.ShotTicks.Skip(1), (a, b) => b - a).ToList();
        Note("P_08 seed=1234 gaps=[" + string.Join(",", gaps) + "]");
        Check("P_08 gaps alternate 25 ticks (second animation) and 111..125 ticks (RNG reset remainder), never a lone shot per cycle",
            gaps.Count >= 8 && gaps.All(g => g == 25 || (g >= 111 && g <= 125)) &&
            GapsAlternate(gaps) && gaps.Count(g => g == 25) >= 4,
            $"gaps=[{string.Join(",", gaps)}]");
        Check("P_08 every projectile request is one PEA (20 damage) and each release emits one cue",
            repeater.Projectiles.Count == repeater.ShotTicks.Count && repeater.Projectiles.All(p => p.ProjectileId == "PEA" && p.Damage == 20) &&
            repeater.Cues.Count(c => c == "shoot") == repeater.ShotTicks.Count,
            $"requests={repeater.Projectiles.Count} shots={repeater.ShotTicks.Count} cues={repeater.Cues.Count}");

        // Pea and SnowPea are single-shot shooters. They run through the same real Actor/Sprite path.
        var pea = RunVisualShooter(catalog, library, "P_01", seed, 1000, out var peaInitial);
        var snow = RunVisualShooter(catalog, library, "P_06", seed, 1000, out var snowInitial);
        long[] singleExpected = { 143, 282, 421, 567, 710, 858 };
        Note($"P_01 seed={seed} initial={peaInitial} shots=[{string.Join(",", pea.ShotTicks)}]");
        Note($"P_06 seed={seed} initial={snowInitial} shots=[{string.Join(",", snow.ShotTicks)}]");
        Check("visual-bound Pea P_01 keeps exactly its original single-shot schedule (no new Repeater burst)",
            pea.VisualBound && pea.ShotTicks.SequenceEqual(singleExpected) &&
            pea.Projectiles.All(p => p.ProjectileId == "PEA") && pea.Cues.SequenceEqual(Enumerable.Repeat("shoot", singleExpected.Length)),
            $"shots=[{string.Join(",", pea.ShotTicks)}] projectiles={pea.Projectiles.Count} cues={pea.Cues.Count}");
        Check("visual-bound SnowPea P_06 keeps exactly its original single-shot schedule and SNOW_PEA projectiles",
            snow.VisualBound && snow.ShotTicks.SequenceEqual(singleExpected) && snow.Projectiles.Count == singleExpected.Length &&
            snow.Projectiles.All(p => p.ProjectileId == "SNOW_PEA") &&
            snow.Cues.Count(c => c == "shoot") == singleExpected.Length &&
            snow.Cues.Count(c => c == "snow_pea_sparkles") == singleExpected.Length,
            $"shots=[{string.Join(",", snow.ShotTicks)}] ids=[{string.Join(",", snow.Projectiles.Select(p => p.ProjectileId).Distinct())}] cues={snow.Cues.Count}");
    }

    private void RunFpsInvariance(ActorCatalog catalog, ReanimAssetLibrary library)
    {
        var perFps = new Dictionary<int, List<long>>();
        var returnsToIdle = new Dictionary<int, int>();
        foreach (var fps in new[] { 30, 60, 144 })
        {
            var host = new ProbeHost(1234)
            {
                Zombie = new ActorTarget(99, ActorId.Zombie(1), 500f, 280f, 2, 270),
            };
            var layer = new Node2D { Name = "RepeaterR41Fps_" + fps };
            AddChild(layer);
            var actor = Actor.Spawn(ActorId.Parse("P_08"), catalog, library, 40f, 280f, 2,
                aiEnabled: true, isPreview: false, host: host, handle: 77, parent: layer);
            actor.SetProcess(false);
            var sprite = actor.Sprite!;
            var body = sprite.Body!;
            var head = sprite.Head!;
            var shoot = actor.State.Definition.Shoot!;
            var clock = new ActorFrameClock();
            var dt = 1d / fps;
            var shots = new List<long>();
            var last = 0;
            long simulationTick = 0;
            var returns = 0;
            for (var frame = 0; frame < fps * 6; frame++)
            {
                if (body.AutoAdvance)
                    body.Advance((float)dt);
                var steps = clock.Advance(dt);
                for (var step = 0; step < steps; step++)
                {
                    host.Tick = (int)++simulationTick;
                    actor.Tick(host);
                    while (host.Projectiles.Count > last)
                    {
                        last = host.Projectiles.Count;
                        shots.Add(simulationTick);
                    }
                }
                // Render-frame pass like the real scene: Actor._Process -> ActorSprite._Process -> seeking.
                actor.SyncVisualFrame();
                var before = head.CurrentAnimation?.Name;
                sprite._Process(dt);
                if (before == shoot.Animation && head.CurrentAnimation?.Name == "anim_head_idle")
                    returns++;
                if (head.AutoAdvance)
                    head.Advance((float)dt);
            }
            perFps[fps] = shots;
            returnsToIdle[fps] = returns;
            Note($"P_08 fps={fps} simulationTicks={simulationTick} shots=[{string.Join(",", shots)}] returnsToIdle={returns}");
            actor.QueueFree();
            layer.QueueFree();
        }
        var expected = ReferenceRepeaterShotTicks(1234, 600);
        Check("P_08 real Actor/Sprite/ReanimPlayer shot ticks are identical at 30/60/144 render FPS and match the original model",
            perFps[30].SequenceEqual(expected) && perFps[60].SequenceEqual(expected) && perFps[144].SequenceEqual(expected),
            $"expected=[{string.Join(",", expected)}] 30=[{string.Join(",", perFps[30])}] 60=[{string.Join(",", perFps[60])}] 144=[{string.Join(",", perFps[144])}]");
        Check("P_08 real head animation returns to anim_head_idle through ActorSprite._Process between bursts at all tested render FPS",
            returnsToIdle[30] > 0 && returnsToIdle[60] > 0 && returnsToIdle[144] > 0,
            $"returns30={returnsToIdle[30]} returns60={returnsToIdle[60]} returns144={returnsToIdle[144]}");
    }

    // ------------------------------------------------------------------ real LevelRuntime
    private void RunLevelRuntimeIntegration(LevelAssets assets, GameData data)
    {
        var definition = new LevelDefinition
        {
            SchemaVersion = LevelDefinition.CurrentSchemaVersion,
            Index = 1,
            Id = "r41-repeater-runtime-synthetic-test",
            Area = 1,
            Sub = 1,
            Type = "adventure",
            Terrain = new LevelTerrainDefinition { Kind = "day", Rows = 1, PlayableRows = new List<int> { 0 } },
            StartingSun = 1000,
            SeedBank = new LevelSeedBankDefinition { Mode = "locked", Capacity = 1, Seeds = new List<string> { "REPEATER" } },
            AllowedZombies = new List<string> { "ZOMBIE" },
            Waves = new LevelWavesDefinition
            {
                Mode = "script", Count = 1, FirstCountdown = 50000,
                Script = new List<LevelScriptWaveDefinition>
                {
                    new() { Countdown = 50000, Flag = false, HugeWave = false, Zombies = new List<string> { "ZOMBIE" } },
                },
            },
        };
        var plan = LevelInterpreter.Interpret(definition, data);
        var layer = new Node2D { Name = "RepeaterR41RuntimeLayer" };
        AddChild(layer);
        var bridge = new ActorSceneBridge(assets);
        IActorCombatBridge combat = bridge;
        var audio = new LevelAudioBridge(this);
        var runtime = new LevelRuntime(data, definition, plan, assets, audio, bridge, layer,
            seed: 0x41A1u, playerName: "Repeater41", deferStartupAudio: true,
            chooserProfile: new SeedChooserProfile { Level = 8, Unlocks = new[] { "REPEATER" } },
            chooserPolicy: SeedChooserPolicyKind.UnlockCount);
        Check("synthetic generic level enters chooser; confirming REPEATER gives one real card",
            runtime.Phase == LevelPhase.Chooser && runtime.ChooserEnabled,
            $"phase={runtime.Phase} chooser={runtime.ChooserEnabled} decision={runtime.ChooserDecision?.Reason}");
        runtime.ConfirmChooser(new[] { "REPEATER" });
        Check("LevelRuntime Battle card slot 0 is REPEATER and TryPlant(0,col=1,row=0) spawns a real PlantActor",
            runtime.Phase == LevelPhase.Battle && runtime.BattleCards.Count == 1 &&
            runtime.BattleCards[0].SeedId == "REPEATER" && runtime.TryPlant(0, 1, 0) && runtime.PlantsPlaced == 1,
            $"phase={runtime.Phase} cards=[{string.Join(",", runtime.BattleCards.Select(c => c.SeedId))}] plants={runtime.PlantsPlaced} sun={runtime.Sun}");
        var plant = layer.GetChildren().OfType<PlantActor>().FirstOrDefault(a => a.State.ActorId.ToString() == "P_08");
        Check("real LevelRuntime plant is a visual-bound PlantActor with real ReanimPlayer head",
            plant is not null && plant.State.VisualBound && plant.Sprite?.Head is not null,
            $"found={plant is not null} visualBound={plant?.State.VisualBound} head={plant?.Sprite?.Head?.CurrentAnimation?.Name}");
        if (plant is null) return;
        plant.SetProcess(false);
        var plantHandle = (int)plant.Handle;

        // Durable stationary target, spawned through the same bridge; AI disabled so it stays
        // a live same-row target instead of walking into the plant during this 100 Hz probe.
        var targetHandle = bridge.Spawn(new ActorSpawnRequest("Z_03", 760f, 280f, 0, true, false,
            string.Empty, Array.Empty<string>()));
        var target = layer.GetChildren().OfType<ZombieActor>().FirstOrDefault(z => z.Handle == targetHandle.Id);
        if (target is not null)
        {
            bridge.SetAiEnabled(targetHandle, false);
            target.SetProcess(false);
        }
        Check("real Buckethead target Z_03 is alive on the same row in the real bridge snapshot",
            target is not null && target.State.VisualBound && target.State.IsAlive && target.State.Row == 0 &&
            combat.SnapshotActors().Any(s => s.Handle == targetHandle.Id && s.IsZombie && s.IsAlive && s.Row == 0));
        var startCooldown = plant.State.AttackCooldown;
        var shotTicks = new List<long>();
        var startedTicks = new List<long>();
        var frameReachedTicks = new List<long>();
        var shotValues = new List<int>();
        var startedValues = new List<int>();
        var liveAtShot = new List<int>();
        var liveIdsAtShot = new List<int>();
        var reqs = new List<ActorProjectileRequest>();
        var traces = new List<string>();
        var lastReq = runtime.ProjectileRequests.Count;
        var lastEvent = runtime.ActorEvents.Count;
        const int ticks = 2600;
        for (var i = 0; i < ticks && runtime.Phase == LevelPhase.Battle; i++)
        {
            runtime.Step();
            var bt = (long)runtime.BattleTick;
            var newReqs = runtime.ProjectileRequests.Skip(lastReq).Where(r => r.OwnerActorId == plantHandle && r.ProjectileId == "PEA").ToList();
            lastReq = runtime.ProjectileRequests.Count;
            var newEvts = runtime.ActorEvents.Skip(lastEvent).Where(e => e.ActorId == plantHandle).ToList();
            lastEvent = runtime.ActorEvents.Count;
            foreach (var evt in newEvts)
            {
                if (evt.Kind == "ShotStarted") { startedTicks.Add(bt); startedValues.Add(evt.Value); }
                else if (evt.Kind == "ShotFrameReached") frameReachedTicks.Add(bt);
                else if (evt.Kind == "Shot") { shotTicks.Add(bt); shotValues.Add(evt.Value); }
            }
            foreach (var request in newReqs)
            {
                reqs.Add(request);
                liveAtShot.Add(runtime.Projectiles.Count(p => p.ProjectileId == "PEA" && p.Row == 0));
                liveIdsAtShot.Add(runtime.Projectiles.Where(p => p.ProjectileId == "PEA" && p.Row == 0).Select(p => p.Id).Distinct().Count());
                traces.Add($"battleTick={bt} cooldown={plant.State.AttackCooldown} shotActive={plant.State.ShotActive} " +
                    $"shotTick={plant.State.ShotTick} shotFrame={plant.State.ShotFrame:F2} shotsFired={plant.State.ShotsFired} " +
                    $"req=({request.ProjectileId},x={request.X:F2},y={request.Y:F2},dmg={request.Damage},vx={request.VelocityX:F2}) " +
                    $"livePeasNow={liveAtShot[^1]} distinctIds={liveIdsAtShot[^1]} head={plant.Sprite?.Head?.CurrentAnimation?.Name}@{plant.Sprite?.Head?.Cursor:F2}");
            }
        }
        Note($"LevelRuntime plantHandle={plantHandle} targetHandle={targetHandle.Id} seed=0x41A1 startCooldown={startCooldown} ticks={ticks} battleTick={runtime.BattleTick} phase={runtime.Phase}");
        Note("LevelRuntime shotTicks=[" + string.Join(",", shotTicks) + "]");
        Note("LevelRuntime startedTicks=[" + string.Join(",", startedTicks) + "]");
        foreach (var line in traces)
            Note("LevelRuntime " + line);
        var gaps = shotTicks.Zip(shotTicks.Skip(1), (a, b) => b - a).ToList();
        Note("LevelRuntime gaps=[" + string.Join(",", gaps) + "]");
        Check("real LevelRuntime+actor bridge fires many PEA projectile requests from the one Repeater",
            reqs.Count >= 12 && shotTicks.Count == reqs.Count && shotValues.Count == reqs.Count,
            $"requests={reqs.Count} shotEvents={shotTicks.Count} shotsFired={plant.State.ShotsFired}");
        Check("real LevelRuntime every PEA request belongs to the Repeater handle, row 0, damage 20, positive X speed, real muzzle origin",
            reqs.All(r => r.OwnerActorId == plantHandle && r.Row == 0 && r.Damage == 20 && r.VelocityX > 0f && r.X > plant.WorldX + 20f),
            reqs.Count > 0 ? $"first=({reqs[0].X:F2},{reqs[0].Y:F2}) plantX={plant.WorldX:F2} lastVX={reqs[^1].VelocityX:F2}" : "no request");
        Check("real LevelRuntime Shot events are at the original animation counter 1 => elapsed ShotTick 25",
            shotValues.All(v => v == 25) && frameReachedTicks.Count == shotTicks.Count &&
            startedValues.Count == shotTicks.Count && startedValues.All(v => v == 26),
            $"started={startedValues.Count} vals=[{string.Join(",", startedValues.Distinct())}] reached={frameReachedTicks.Count} shot={shotValues.Count} vals=[{string.Join(",", shotValues.Distinct())}]");
        Check("real LevelRuntime shots arrive in pairs 25 ticks apart, with 111..125 tick gaps to the next pair (alternating, not lone single shots)",
            gaps.Count >= 10 && gaps.All(g => g == 25 || (g >= 111 && g <= 125)) &&
            GapsAlternate(gaps) && gaps.Count(g => g == 25) >= 5,
            $"gaps=[{string.Join(",", gaps)}]");
        Check("real LevelRuntime at a pair's second shot has two distinct live PEA projectiles in the runtime pool (two peas observed, not one)",
            liveAtShot.Where((n, i) => i > 0 && shotTicks[i] - shotTicks[i - 1] == 25).Any(n => n >= 2) &&
            liveIdsAtShot.Where((n, i) => i > 0 && shotTicks[i] - shotTicks[i - 1] == 25).Any(n => n >= 2),
            $"liveAtPairedShots=[{string.Join(",", Enumerable.Range(0, liveAtShot.Count).Where(i => i > 0 && shotTicks[i] - shotTicks[i - 1] == 25).Select(i => liveAtShot[i] + "/" + liveIdsAtShot[i]))}]");
        Check("real LevelRuntime target stays alive for the observation; battle remains active",
            target is not null && target.State.IsAlive && runtime.Phase == LevelPhase.Battle &&
            runtime.AliveZombieCount == 1,
            $"targetAlive={target?.State.IsAlive} targetHealth={target?.State.Health} helmet={target?.State.HelmetHealth} phase={runtime.Phase} aliveZombies={runtime.AliveZombieCount}");

        // Re-run the critic baseline B05 setup from work/rv-r40-baseline/evidence/probe-repeater.log:
        // seed 0x41A1 (=16801), Z_03 spawned at (760,40) with AI ENABLED (walker RNG draws differ
        // from the stationary target above), 1400 battle ticks. The real runtime must show
        // repeated primary+secondary pairs, not the baseline lone-shot pattern 142,256,418,531...
        var criticLayer = new Node2D { Name = "RepeaterR41CriticSeedLayer" };
        AddChild(criticLayer);
        var criticBridge = new ActorSceneBridge(assets);
        var criticRuntime = new LevelRuntime(data, definition, plan, assets, new LevelAudioBridge(this), criticBridge, criticLayer,
            seed: 0x41A1u, playerName: "Repeater41", deferStartupAudio: true,
            chooserProfile: new SeedChooserProfile { Level = 8, Unlocks = new[] { "REPEATER" } },
            chooserPolicy: SeedChooserPolicyKind.UnlockCount);
        criticRuntime.ConfirmChooser(new[] { "REPEATER" });
        var plantedOk = criticRuntime.TryPlant(0, 1, 0);
        var criticPlant = criticLayer.GetChildren().OfType<PlantActor>().FirstOrDefault(a => a.State.ActorId.ToString() == "P_08");
        var criticTarget = criticBridge.Spawn(new ActorSpawnRequest("Z_03", 760f, 40f, 0, true, false,
            string.Empty, Array.Empty<string>()));
        var criticZombie = criticLayer.GetChildren().OfType<ZombieActor>().FirstOrDefault(z => z.Handle == criticTarget.Id);
        Note($"CriticSeed planted={plantedOk} plant={(criticPlant is not null)} target={(criticZombie is not null)} startCooldown={criticPlant?.State.AttackCooldown} ai={criticZombie?.AiEnabled}");
        if (criticPlant is not null && criticZombie is not null)
        {
            criticPlant.SetProcess(false);
            var cHandle = (int)criticPlant.Handle;
            var cShots = new List<long>();
            var cStarted = new List<long>();
            var cLive = new List<int>();
            var cLastReq = criticRuntime.ProjectileRequests.Count;
            var cLastEv = criticRuntime.ActorEvents.Count;
            const int criticTicks = 1400;
            for (var i = 0; i < criticTicks && criticRuntime.Phase == LevelPhase.Battle; i++)
            {
                criticRuntime.Step();
                var bt = (long)criticRuntime.BattleTick;
                var newReqs = criticRuntime.ProjectileRequests.Skip(cLastReq).Where(r => r.OwnerActorId == cHandle && r.ProjectileId == "PEA").ToList();
                cLastReq = criticRuntime.ProjectileRequests.Count;
                var newEvts = criticRuntime.ActorEvents.Skip(cLastEv).Where(e => e.ActorId == cHandle).ToList();
                cLastEv = criticRuntime.ActorEvents.Count;
                cStarted.AddRange(newEvts.Where(e => e.Kind == "ShotStarted").Select(_ => bt));
                cShots.AddRange(newEvts.Where(e => e.Kind == "Shot").Select(_ => bt));
                foreach (var ignored in newReqs)
                    cLive.Add(criticRuntime.Projectiles.Count(p => p.ProjectileId == "PEA" && p.Row == 0));
            }
            var cGaps = cShots.Zip(cShots.Skip(1), (a, b) => b - a).ToList();
            Note("CriticSeed shotTicks=[" + string.Join(",", cShots) + "]");
            Note("CriticSeed startedTicks=[" + string.Join(",", cStarted) + "]");
            Note("CriticSeed gaps=[" + string.Join(",", cGaps) + "]");
            Note("CriticSeed livePeasAtShot=[" + string.Join(",", cLive) + "]");
            Check("critic B05 seed16801 real LevelRuntime+walking Z_03: at least 3 complete primary/secondary pairs, gaps alternate 25 and 111..125",
                cShots.Count >= 8 && cGaps.Count(g => g == 25) >= 3 &&
                cGaps.All(g => g == 25 || (g >= 111 && g <= 125)) && GapsAlternate(cGaps),
                $"shots={cShots.Count} gaps=[{string.Join(",", cGaps)}]");
            var firstThreePairs = Enumerable.Range(0, Math.Min(6, cShots.Count)).Select(i => cShots[i]).ToArray();
            Check("critic B05 seed16801: every pair's second shot is 25 ticks after the first; two live PEA projectiles are visible in the runtime pool at that tick",
                cShots.Count >= 6 && Enumerable.Range(0, 3).All(i => cShots[2 * i + 1] - cShots[2 * i] == 25) &&
                Enumerable.Range(0, Math.Min(6, cLive.Count)).Any(i => i % 2 == 1 && cLive[i] >= 2),
                $"first6=[{string.Join(",", firstThreePairs)}] liveAtShots=[{string.Join(",", cLive)}]");
        }
    }

    private sealed class ProbeHost : IActorHost
    {
        public ProbeHost(uint seed) => Rng = new Mt19937(seed);
        public int Tick { get; set; }
        public bool IsNight => false;
        public Mt19937 Rng { get; }
        public ActorTarget? Zombie { get; set; }
        public List<ProjectileRequest> Projectiles { get; } = new();
        public List<ActorEvent> Events { get; } = new();
        public List<string> Cues { get; } = new();
        public float GetRowY(int row) => 280f;
        public bool TryGetZombieTarget(ActorInstance actor, out ActorTarget target)
        {
            target = Zombie.GetValueOrDefault();
            return Zombie.HasValue;
        }
        public bool TryGetPlantTarget(ActorInstance actor, out ActorTarget target) { target = default; return false; }
        public void SpawnProjectileRequest(ActorInstance owner, ProjectileDefinition projectile, float x, float y, int row, int direction) =>
            Projectiles.Add(new ProjectileRequest(owner.Handle, owner.ActorId, projectile.Id, projectile.Damage, x, y, row, direction));
        public void DamageRequest(ActorInstance source, ActorTarget target, int damage, DamageKind kind) { }
        public void ExplosionRequest(ActorInstance source, int damage, int radiusColumns, int radiusRows) { }
        public void SunRequest(ActorInstance source, int value, float x, float y) { }
        public void ChompRequest(ActorInstance source, ActorTarget target) { }
        public void ReportActorEvent(in ActorEvent evt) => Events.Add(evt);
        public void PlayCue(string cue) => Cues.Add(cue);
    }
}
