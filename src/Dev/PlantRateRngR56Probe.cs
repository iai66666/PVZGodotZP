using System;
using System.Collections.Generic;
using System.Globalization;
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
/// r56 / O-01 probe: PlantActor used to draw its body-reanim rate rolls from a handle-hash
/// "NextFeedbackUnit()" stream that never touched the shared board RNG. The rolls now happen
/// in simulation at the original Plant.cpp call points:
///   PlantInitialize 0x45db60 (fuse 10..15 before the reverse-explosion cue),
///   UpdateSunShroom 0x45fb70 (grow completes -> 12..15 anim_bigidle),
///   UpdateScaredyShroom 0x460060 (SCARED->RAISING 7..12, RAISING->READY 10..15),
///   UpdatePotato 0x45fc70 (rise completes -> 12..15 armed, glow armed-2),
///   AnimateNuts 0x464480 (countdown zero while rate<1 -> 10..15).
/// Uses synthetic test levels (no shipped level id) through real LevelRuntime +
/// ActorSceneBridge + visual-bound PlantActor. Verifies stored rates equal the NEXT shared
/// board RNG token at the transition step and that the real ReanimPlayer body speed reads
/// the same value. Then captures a mid-level snapshot with all planted states and replays
/// it on a fresh runtime: RNG hash, rate fields and body speeds must match and stay equal
/// after 20 further ticks.
/// Run: Godot --headless --path . res://src/Dev/PlantRateRngR56Probe.tscn
/// </summary>
public partial class PlantRateRngR56Probe : Node2D
{
    private int _checks;
    private int _failures;
    private GameData _data = null!;
    private LevelAssets _assets = null!;

    private void Check(string name, bool ok, string detail = "")
    {
        _checks++;
        if (!ok) _failures++;
        var line = "PLANTRNG56 " + (ok ? "PASS " : "FAIL ") + name + (detail.Length > 0 ? " | " + detail : "");
        GD.Print(line);
        if (!ok) GD.PrintErr(line);
    }

    private static string F(float v) => v.ToString("0.########", CultureInfo.InvariantCulture);

    private static LevelDefinition SyntheticLevel(string id, string terrain, params string[] seeds) => new()
    {
        SchemaVersion = LevelDefinition.CurrentSchemaVersion,
        Index = 1,
        Id = id,
        Area = 1,
        Sub = 1,
        Type = "adventure",
        Terrain = new LevelTerrainDefinition { Kind = terrain, Rows = 1, PlayableRows = new List<int> { 0 } },
        StartingSun = 2000,
        SeedBank = new LevelSeedBankDefinition { Mode = "locked", Capacity = seeds.Length, Seeds = seeds.ToList() },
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

    private sealed class Rig
    {
        public required LevelRuntime Runtime { get; init; }
        public required ActorSceneBridge Bridge { get; init; }
        public required Node2D Layer { get; init; }
        public required LevelDefinition Definition { get; init; }
        public required LevelPlan Plan { get; init; }
    }

    private Rig NewRig(string tag, uint seed, params string[] cards)
    {
        var definition = SyntheticLevel("r56-plant-rate-" + tag, "night", cards);
        var plan = LevelInterpreter.Interpret(definition, _data);
        var layer = new Node2D { Name = "R56Layer_" + tag };
        AddChild(layer);
        var bridge = new ActorSceneBridge(_assets);
        var runtime = new LevelRuntime(_data, definition, plan, _assets, new LevelAudioBridge(this), bridge, layer,
            seed: seed, playerName: "PlantRateRngR56Probe", deferStartupAudio: true,
            chooserProfile: new SeedChooserProfile { Level = 8, Unlocks = cards },
            chooserPolicy: SeedChooserPolicyKind.UnlockCount);
        runtime.ConfirmChooser(cards);
        return new Rig { Runtime = runtime, Bridge = bridge, Layer = layer, Definition = definition, Plan = plan };
    }

    private static int Slot(LevelRuntime runtime, string seed) =>
        runtime.BattleCards.ToList().FindIndex(c => string.Equals(c.SeedId, seed, StringComparison.OrdinalIgnoreCase));

    private static PlantActor? FindPlant(Rig rig, string actorId) =>
        rig.Layer.GetChildren().OfType<PlantActor>().FirstOrDefault(a =>
            a.State.IsPlant && a.State.IsAlive && string.Equals(a.State.ActorId.Value, actorId, StringComparison.Ordinal));

    private static ZombieActor? FindZombie(Rig rig) =>
        rig.Layer.GetChildren().OfType<ZombieActor>().FirstOrDefault(a => a.State.IsZombie && a.State.IsAlive);

    private static float BodyFps(Actor actor)
    {
        var body = actor.Sprite?.Body;
        return body?.Definition is null ? -1f : body.Speed * body.Definition.Fps;
    }

    private static float FpsFrom(float min, float max, Mt19937 atState)
    {
        var copy = atState.Clone();
        return min + (float)copy.NextFloatRange(max - min);
    }

    public override void _Ready()
    {
        try
        {
            _data = GameDataLoader.LoadEmbedded();
            _assets = new LevelAssets();
            RunSunShroom();
            RunFuse();
            RunPotatoMine();
            RunWallNut();
            RunScaredy();
            RunSnapshotReplay();
        }
        catch (Exception exception)
        {
            _failures++;
            GD.PrintErr("PLANTRNG56 EXCEPTION " + exception);
        }
        GD.Print($"PLANTRNG56 SUMMARY checks={_checks} pass={_checks - _failures} fail={_failures}");
        GetTree().Quit(_failures == 0 && _checks > 0 ? 0 : 1);
    }

    private void RunSunShroom()
    {
        var rig = NewRig("sun", 0x56A1u, "SUN_SHROOM");
        var runtime = rig.Runtime;
        Check("sun: synthetic night level reaches Battle", runtime.Phase == LevelPhase.Battle,
            $"phase={runtime.Phase} tick={runtime.Tick}");
        var beforePlant = runtime.Rng.Clone();
        var expectedInitial = FpsFrom(10f, 15f, beforePlant);
        var planted = runtime.TryPlant(Slot(runtime, "SUN_SHROOM"), 1, 0);
        var sun = FindPlant(rig, "P_10");
        Check("sun: real TryPlant creates visual-bound PlantActor", planted && sun is not null && sun.State.VisualBound);
        if (sun is null) return;
        sun.SetProcess(false);
        sun.SyncVisualFrame();
        Check("sun: state-0 idle rate equals the FIRST shared board RNG draw at PlantInitialize (10..15)",
            sun.State.StateAnimationRateState == 0 &&
            MathF.Abs(sun.State.StateAnimationRateFps - expectedInitial) < 0.00001f,
            $"stored={F(sun.State.StateAnimationRateFps)} expectedFirstDraw={F(expectedInitial)}");
        var body = sun.Sprite!.Body!;
        Check("sun: PlantActor body plays anim_idle at stored state-0 rate (not definition fps 1.0)",
            body.CurrentAnimation?.Name == "anim_idle" &&
            MathF.Abs(BodyFps(sun) - sun.State.StateAnimationRateFps) < 0.001f,
            $"anim={body.CurrentAnimation?.Name} bodyFps={F(BodyFps(sun))} speed={F(body.Speed)}");
        Check("sun: stored initial rate is in the original 10..15 range",
            sun.State.StateAnimationRateFps >= 10f && sun.State.StateAnimationRateFps <= 15f);

        var guard = 0;
        var growTick = -1;
        var bigTick = -1;
        var bigExpected = 0f;
        var bigStepDrewFirst = false;
        while (runtime.Phase == LevelPhase.Battle && bigTick < 0 && guard++ < 13000)
        {
            var rngBefore = runtime.Rng.Clone();
            runtime.Step();
            if (sun.State.State == SunProducerComponent.StateGrowing && growTick < 0)
            {
                growTick = runtime.Tick;
                sun.SyncVisualFrame();
                Check("sun: GROWING uses anim_grow at fixed 12 fps (no rate roll)",
                    sun.Sprite!.Body?.CurrentAnimation?.Name == "anim_grow" &&
                    MathF.Abs(BodyFps(sun) - 12f) < 0.01f,
                    $"anim={sun.Sprite!.Body?.CurrentAnimation?.Name} bodyFps={F(BodyFps(sun))}");
            }
            if (sun.State.State == SunProducerComponent.StateBig)
            {
                bigTick = runtime.Tick;
                bigExpected = FpsFrom(12f, 15f, rngBefore);
                bigStepDrewFirst = MathF.Abs(sun.State.StateAnimationRateFps - bigExpected) < 0.00001f;
                sun.SyncVisualFrame();
            }
        }
        Check("sun: real runtime reaches StateBig about 12000+100 ticks after planting",
            bigTick > 0 && growTick > 0 && bigTick - growTick == 100, $"growTick={growTick} bigTick={bigTick}");
        Check("sun: at the grow->big transition the stored rate equals the FIRST shared draw of that tick (12..15)",
            bigStepDrewFirst && sun.State.StateAnimationRateState == 2 &&
            sun.State.StateAnimationRateFps >= 12f && sun.State.StateAnimationRateFps <= 15f,
            $"stored={F(sun.State.StateAnimationRateFps)} expectedFirstDraw={F(bigExpected)}");
        Check("sun: presentation anim_bigidle body speed reads the stored shared-RNG rate",
            sun.Sprite!.Body?.CurrentAnimation?.Name == "anim_bigidle" &&
            MathF.Abs(BodyFps(sun) - sun.State.StateAnimationRateFps) < 0.001f,
            $"anim={sun.Sprite!.Body?.CurrentAnimation?.Name} bodyFps={F(BodyFps(sun))} stored={F(sun.State.StateAnimationRateFps)}");
        var storedAtBig = sun.State.StateAnimationRateFps;
        for (var i = 0; i < 5; i++) runtime.Step();
        Check("sun: big-idle rate persists (not re-rolled on later ticks)",
            MathF.Abs(sun.State.StateAnimationRateFps - storedAtBig) < 0.00001f);
        GD.Print($"PLANTRNG56 INFO sun rngHash={runtime.Rng.StateHash():X16} rate0={F(expectedInitial)} rateBig={F(storedAtBig)}");
    }

    private void RunFuse()
    {
        var rig = NewRig("fuse", 0x56A2u, "CHERRY_BOMB");
        var runtime = rig.Runtime;
        var beforePlant = runtime.Rng.Clone();
        var expected = FpsFrom(10f, 15f, beforePlant);
        var planted = runtime.TryPlant(Slot(runtime, "CHERRY_BOMB"), 1, 0);
        var cherry = FindPlant(rig, "P_03");
        Check("fuse: real TryPlant creates CherryBomb PlantActor", planted && cherry is not null);
        if (cherry is null) return;
        cherry.SetProcess(false);
        cherry.SyncVisualFrame();
        Check("fuse: PlantInitialize fuse clip rate equals the FIRST shared draw of the in-play spawn (10..15)",
            MathF.Abs(cherry.State.FuseAnimationRateFps - expected) < 0.00001f &&
            cherry.State.FuseAnimationRateFps >= 10f && cherry.State.FuseAnimationRateFps <= 15f,
            $"stored={F(cherry.State.FuseAnimationRateFps)} expectedFirstDraw={F(expected)}");
        Check("fuse: presentation plays anim_explode at the stored shared-RNG rate",
            cherry.Sprite!.Body?.CurrentAnimation?.Name == "anim_explode" &&
            MathF.Abs(BodyFps(cherry) - cherry.State.FuseAnimationRateFps) < 0.001f,
            $"anim={cherry.Sprite!.Body?.CurrentAnimation?.Name} bodyFps={F(BodyFps(cherry))}");
        GD.Print($"PLANTRNG56 INFO fuse rngHash={runtime.Rng.StateHash():X16} rate={F(cherry.State.FuseAnimationRateFps)}");
    }

    private void RunPotatoMine()
    {
        var rig = NewRig("mine", 0x56A3u, "POTATO_MINE");
        var runtime = rig.Runtime;
        var planted = runtime.TryPlant(Slot(runtime, "POTATO_MINE"), 1, 0);
        var mine = FindPlant(rig, "P_05");
        Check("mine: real TryPlant creates PotatoMine PlantActor (buried, state 0)",
            planted && mine is not null && mine.State.State == 0 && mine.State.StateTimer == 1500);
        if (mine is null) return;
        mine.SetProcess(false);
        var guard = 0;
        var roseAt = -1;
        while (mine.State.State != ProximityMineComponent.StateRising && guard++ < 2000)
        {
            runtime.Step();
            if (mine.State.State == 1) roseAt = runtime.Tick;
        }
        Check("mine: buried countdown expires to StateRising at 1500 ticks with timer 106",
            mine.State.State == 1 && mine.State.StateTimer == 106 && roseAt == runtime.Tick,
            $"state={mine.State.State} timer={mine.State.StateTimer} roseAt={roseAt}");
        var armedExpected = 0f;
        var ticks = 0;
        while (mine.State.State != ProximityMineComponent.StateArmed && ticks < 200)
        {
            var rngBefore = runtime.Rng.Clone();
            runtime.Step();
            ticks++;
            if (mine.State.State == ProximityMineComponent.StateArmed)
                armedExpected = FpsFrom(12f, 15f, rngBefore);
        }
        mine.SyncVisualFrame();
        Check("mine: rise completes after 106 ticks and State is Armed",
            ticks == 106 && mine.State.State == ProximityMineComponent.StateArmed, $"ticks={ticks} state={mine.State.State}");
        Check("mine: armed rate equals the FIRST shared board RNG draw of the rise-complete tick (12..15)",
            MathF.Abs(mine.State.MineArmedRateFps - armedExpected) < 0.00001f &&
            mine.State.MineArmedRateFps >= 12f && mine.State.MineArmedRateFps <= 15f,
            $"stored={F(mine.State.MineArmedRateFps)} expectedFirstDraw={F(armedExpected)}");
        var glow = mine.Sprite!.GetNodeOrNull<ReanimPlayer>("MineGlow");
        Check("mine: presentation anim_armed + MineGlow read the same stored shared-RNG rate (-2 for glow)",
            mine.Sprite.Body?.CurrentAnimation?.Name == "anim_armed" &&
            MathF.Abs(BodyFps(mine) - mine.State.MineArmedRateFps) < 0.001f &&
            glow is not null && MathF.Abs(BodyFps(mine) - 2f - glow.Speed * glow.Definition!.Fps) < 0.01f,
            $"bodyFps={F(BodyFps(mine))} stored={F(mine.State.MineArmedRateFps)} glow={(glow is null ? "null" : F(glow.Speed * glow.Definition!.Fps))}");
        GD.Print($"PLANTRNG56 INFO mine rngHash={runtime.Rng.StateHash():X16} rate={F(mine.State.MineArmedRateFps)}");
    }

    private void RunWallNut()
    {
        var rig = NewRig("walnut", 0x56A4u, "WALL_NUT");
        var runtime = rig.Runtime;
        var planted = runtime.TryPlant(Slot(runtime, "WALL_NUT"), 1, 0);
        var walnut = FindPlant(rig, "P_04");
        Check("walnut: real TryPlant creates Wall-nut PlantActor", planted && walnut is not null);
        if (walnut is null) return;
        walnut.SetProcess(false);
        Check("walnut: fresh PlantIdleRateFps=-1 (original mAnimRate >= 10) and no roll at spawn",
            walnut.State.PlantIdleRateFps == -1f);

        // Real damage pipeline sets mRecentlyEatenCountdown=50 (Zombie::EatPlant bite).
        walnut.ApplyDamage(4, DamageKind.Eaten);
        Check("walnut: Eaten damage sets RecentlyEatenCountdown=50", walnut.State.RecentlyEatenCountdown == 50,
            $"countdown={walnut.State.RecentlyEatenCountdown}");
        var hashBeforeEat = runtime.Rng.StateHash();
        runtime.Step();
        walnut.SyncVisualFrame();
        Check("walnut: eaten tick (countdown 49) pins body to 0.1 fps with no shared-RNG draw",
            walnut.State.RecentlyEatenCountdown == 49 && MathF.Abs(walnut.State.PlantIdleRateFps - 0.1f) < 1e-6f &&
            MathF.Abs(BodyFps(walnut) - 0.1f) < 0.001f && runtime.Rng.StateHash() == hashBeforeEat,
            $"countdown={walnut.State.RecentlyEatenCountdown} rate={F(walnut.State.PlantIdleRateFps)} bodyFps={F(BodyFps(walnut))}");

        // Steps 2..49 (countdown 48..1): still pinned, still no draw.
        var drawsWhileSlow = 0;
        Mt19937? resumeBefore = null;
        while (walnut.State.RecentlyEatenCountdown > 0)
        {
            var beforeStep = runtime.Rng.Clone();
            runtime.Step();
            if (walnut.State.RecentlyEatenCountdown == 0)
                resumeBefore = beforeStep;
            if (walnut.State.RecentlyEatenCountdown > 0)
            {
                if (runtime.Rng.StateHash() != beforeStep.StateHash()) drawsWhileSlow++;
                if (MathF.Abs(walnut.State.PlantIdleRateFps - 0.1f) > 1e-6f) drawsWhileSlow++;
            }
        }
        walnut.SyncVisualFrame();
        var expectedResume = resumeBefore is null ? -1f : 10f + (float)resumeBefore.NextFloatRange(5f);
        Check($"walnut: countdown zero tick rolls the FIRST shared draw of that tick (10..15) and presentation reads it | rate={F(walnut.State.PlantIdleRateFps)} expected={F(expectedResume)} bodyFps={F(BodyFps(walnut))}",
            walnut.State.PlantIdleRateFps >= 10f && walnut.State.PlantIdleRateFps <= 15f &&
            MathF.Abs(walnut.State.PlantIdleRateFps - expectedResume) < 0.00001f &&
            MathF.Abs(BodyFps(walnut) - walnut.State.PlantIdleRateFps) < 0.001f);
        Check("walnut: no shared-RNG draw happened on the pinned ticks (countdown>0)", drawsWhileSlow == 0,
            $"violations={drawsWhileSlow}");
        var resumedHash = runtime.Rng.StateHash();
        for (var i = 0; i < 30; i++) runtime.Step();
        Check("walnut: resumed rate persists and no further draw occurs", runtime.Rng.StateHash() == resumedHash &&
            MathF.Abs(BodyFps(walnut) - walnut.State.PlantIdleRateFps) < 0.001f);
        GD.Print($"PLANTRNG56 INFO walnut rngHash={runtime.Rng.StateHash():X16} rate={F(walnut.State.PlantIdleRateFps)}");
    }

    private void RunScaredy()
    {
        var rig = NewRig("scaredy", 0x56A5u, "SCAREDY_SHROOM");
        var runtime = rig.Runtime;
        var beforePlant = runtime.Rng.Clone();
        var expectedInitial = FpsFrom(10f, 15f, beforePlant);
        var planted = runtime.TryPlant(Slot(runtime, "SCAREDY_SHROOM"), 2, 0);
        var plant = FindPlant(rig, "P_14");
        Check("scaredy: real TryPlant creates PlantActor", planted && plant is not null);
        if (plant is null) return;
        plant.SetProcess(false);
        plant.SyncVisualFrame();
        Check("scaredy: state-0 idle rate equals the FIRST shared draw at PlantInitialize (10..15)",
            MathF.Abs(plant.State.StateAnimationRateFps - expectedInitial) < 0.00001f &&
            plant.State.StateAnimationRateState == 0 &&
            MathF.Abs(BodyFps(plant) - expectedInitial) < 0.001f,
            $"stored={F(plant.State.StateAnimationRateFps)} expectedFirstDraw={F(expectedInitial)} bodyFps={F(BodyFps(plant))}");

        // Keep the shooter from firing during the threat circle scenario; the ThreatHide tail
        // resets AttackCooldown to 150 on every non-READY tick anyway.
        plant.State.AttackCooldown = 1000000;
        var spawned = runtime.SpawnZombieAtForTest("Z_01", plant.State.X + 84f, 0);
        var zombie = FindZombie(rig);
        Check("scaredy: a stationary live zombie inside the 120px circle is spawned", spawned && zombie is not null);
        if (zombie is null) return;
        zombie.AiEnabled = false; // static threat target: no zombie simulation ticks
        // First tick: READY -> LOWERING(130). The AI-disabled zombie's first visual sync runs
        // the pre-existing ChooseIdle draws (3 shared tokens) inside its own Actor.Tick, so
        // snapshot the RNG after this tick and require the remaining 130 LOWERING ticks to
        // draw nothing from the plant state machine.
        runtime.Step();
        var lowerOk = plant.State.State == ThreatHideComponent.StateLowering && plant.State.StateTimer == 130;
        var calmHash = runtime.Rng.StateHash();
        var guard = 1;
        var lowerHashChanges = 0;
        var lowerLastHash = calmHash;
        while (plant.State.State != ThreatHideComponent.StateScared && guard++ < 200)
        {
            runtime.Step();
            if (runtime.Rng.StateHash() != lowerLastHash)
            {
                lowerHashChanges++;
                lowerLastHash = runtime.Rng.StateHash();
            }
        }
        Check("scaredy: threat triggers READY->LOWERING(130)->SCARED with no plant shared-RNG draws during the 130 lowering ticks",
            lowerOk && plant.State.State == ThreatHideComponent.StateScared && plant.State.StateTimer == 0 &&
            runtime.Rng.StateHash() == calmHash,
            $"startedLowering={lowerOk} state={plant.State.State} timer={plant.State.StateTimer} loweringTicks={guard - 1} rngSame={runtime.Rng.StateHash() == calmHash} changes={lowerHashChanges} cooldown={plant.State.AttackCooldown}");
        plant.SyncVisualFrame();
        // r92: PlayBodyReanim("anim_scaredidle", REANIM_LOOP, 10, 0.0f) keeps the retained 10fps.
        Check("scaredy: SCARED body is anim_scaredidle looping at retained 10 fps",
            plant.Sprite!.Body?.CurrentAnimation?.Name == "anim_scaredidle" && MathF.Abs(BodyFps(plant) - 10f) < 0.01f,
            $"anim={plant.Sprite!.Body?.CurrentAnimation?.Name} bodyFps={F(BodyFps(plant))}");

        // Move the zombie out of the circle: SCARED -> RAISING draws RandRangeFloat(7,12) from shared RNG.
        zombie.State.X += 400f;
        var raiseBefore = runtime.Rng.Clone();
        runtime.Step();
        var expectedRaise = FpsFrom(7f, 12f, raiseBefore);
        var raiseTicks = plant.State.StateTimer;
        plant.SyncVisualFrame();
        Check("scaredy: SCARED->RAISING stored rate equals FIRST shared draw of that tick (7..12)",
            plant.State.State == ThreatHideComponent.StateRaising &&
            plant.State.StateAnimationRateState == 3 &&
            MathF.Abs(plant.State.StateAnimationRateFps - expectedRaise) < 0.00001f &&
            plant.State.StateAnimationRateFps >= 7f && plant.State.StateAnimationRateFps <= 12f,
            $"stored={F(plant.State.StateAnimationRateFps)} expectedFirstDraw={F(expectedRaise)} timer={raiseTicks}");
        Check("scaredy: raising timer is ceil(10 frames * 100 / rate) and anim_grow body speed matches rate",
            raiseTicks == Math.Max(1, (int)MathF.Ceiling(10 * 100f / expectedRaise)) &&
            plant.Sprite!.Body?.CurrentAnimation?.Name == "anim_grow" &&
            MathF.Abs(BodyFps(plant) - expectedRaise) < 0.001f,
            $"timer={raiseTicks} anim={plant.Sprite!.Body?.CurrentAnimation?.Name} bodyFps={F(BodyFps(plant))}");
        var raiseHash = runtime.Rng.StateHash();
        var raiseDrawViolations = 0;
        for (var k = 1; k < raiseTicks; k++)
        {
            runtime.Step();
            if (plant.State.State == ThreatHideComponent.StateRaising && runtime.Rng.StateHash() != raiseHash)
                raiseDrawViolations++;
        }
        Check("scaredy: no shared RNG draw happens on intermediate RAISING ticks", raiseDrawViolations == 0,
            $"violations={raiseDrawViolations} raiseTicks={raiseTicks}");
        var readyBefore = runtime.Rng.Clone();
        runtime.Step();
        var expectedReady = FpsFrom(10f, 15f, readyBefore);
        plant.SyncVisualFrame();
        Check("scaredy: RAISING->READY stored rate equals FIRST shared draw of that tick (10..15)",
            plant.State.State == ThreatHideComponent.StateReady &&
            plant.State.StateAnimationRateState == 0 &&
            MathF.Abs(plant.State.StateAnimationRateFps - expectedReady) < 0.00001f &&
            plant.State.StateAnimationRateFps >= 10f && plant.State.StateAnimationRateFps <= 15f,
            $"stored={F(plant.State.StateAnimationRateFps)} expectedFirstDraw={F(expectedReady)}");
        Check("scaredy: READY body plays anim_idle at the rolled 10..15 rate",
            plant.Sprite!.Body?.CurrentAnimation?.Name == "anim_idle" &&
            MathF.Abs(BodyFps(plant) - expectedReady) < 0.001f,
            $"anim={plant.Sprite!.Body?.CurrentAnimation?.Name} bodyFps={F(BodyFps(plant))}");
        GD.Print($"PLANTRNG56 INFO scaredy rate0={F(expectedInitial)} rateRaise={F(expectedRaise)} rateReady={F(expectedReady)} rngHash={runtime.Rng.StateHash():X16}");
    }

    private void RunSnapshotReplay()
    {
        var rig = NewRig("replay", 0x56A6u, "SUN_SHROOM", "CHERRY_BOMB", "POTATO_MINE", "WALL_NUT");
        var runtime = rig.Runtime;
        var planted = new List<bool>
        {
            runtime.TryPlant(Slot(runtime, "SUN_SHROOM"), 0, 0),
            runtime.TryPlant(Slot(runtime, "CHERRY_BOMB"), 1, 0),
            runtime.TryPlant(Slot(runtime, "POTATO_MINE"), 2, 0),
            runtime.TryPlant(Slot(runtime, "WALL_NUT"), 3, 0),
        };
        Check("replay: all four plants planted in synthetic runtime", planted.All(x => x));
        var guard = 0;
        while (runtime.Phase == LevelPhase.Battle && runtime.Tick < 12220 && guard++ < 12300)
            runtime.Step();
        var sun = FindPlant(rig, "P_10");
        var mine = FindPlant(rig, "P_05");
        var walnut = FindPlant(rig, "P_04");
        Check("replay: SunShroom reached big-idle with stored shared-RNG rate; mine armed; walnut alive",
            sun is not null && sun.State.State == SunProducerComponent.StateBig && sun.State.StateAnimationRateState == 2 &&
            sun.State.StateAnimationRateFps >= 12f && sun.State.StateAnimationRateFps <= 15f &&
            mine is not null && mine.State.State == ProximityMineComponent.StateArmed && mine.State.MineArmedRateFps >= 12f &&
            walnut is not null,
            $"sunBig={(sun?.State.State == SunProducerComponent.StateBig)} sunRate={F(sun?.State.StateAnimationRateFps ?? -1)} mineRate={F(mine?.State.MineArmedRateFps ?? -1)}");
        if (sun is null || mine is null || walnut is null) return;

        var okCapture = runtime.TryCaptureMidlevelSnapshot(out var snapshot, out var captureError);
        Check("replay: live mid-level snapshot captured at tick " + runtime.Tick, okCapture, captureError);
        if (!okCapture) return;
        var json = LevelRuntime.SerializeMidlevelSnapshot(snapshot);
        Check("replay: snapshot JSON round-trips through TryParseMidlevelSnapshot with r50/r51 Foley fields",
            LevelRuntime.TryParseMidlevelSnapshot(json, out var parsed, out var parseError), parseError);
        if (parsed is null) return;
        var liveHash = runtime.Rng.StateHash();
        var livePowers = new Dictionary<string, (float StateFps, int StateId, float Mine, float PlantIdle, float Fuse, float InitRate, float BodyRate, int BlinkCountdown, int BlinkStarted, int BlinkCompleted, bool BlinkActive)>();
        foreach (var plant in rig.Layer.GetChildren().OfType<PlantActor>())
        {
            if (!plant.State.IsPlant || !plant.State.IsAlive) continue;
            // r57: also pin the PlantInitialize generic/final body rates and the simulation-owned
            // shared-RNG blink clock across snapshot replay (never a handle-local stream).
            livePowers[plant.State.ActorId.Value] = (plant.State.StateAnimationRateFps, plant.State.StateAnimationRateState,
                plant.State.MineArmedRateFps, plant.State.PlantIdleRateFps, plant.State.FuseAnimationRateFps,
                plant.State.PlantInitializeRateFps, plant.State.BodyAnimationRateFps,
                plant.State.PlantBlink?.Countdown ?? -1, plant.State.PlantBlink?.StartedBlinks ?? -1,
                plant.State.PlantBlink?.CompletedBlinks ?? -1, plant.State.PlantBlink?.Active ?? false);
        }

        var layer2 = new Node2D { Name = "R56Layer_replay2" };
        AddChild(layer2);
        var bridge2 = new ActorSceneBridge(_assets);
        var runtime2 = new LevelRuntime(_data, rig.Definition, rig.Plan, _assets, new LevelAudioBridge(this), bridge2, layer2,
            seed: 0x56A6u, playerName: "PlantRateRngR56Probe", deferStartupAudio: true,
            chooserProfile: new SeedChooserProfile { Level = 8, Unlocks = new[] { "SUN_SHROOM", "CHERRY_BOMB", "POTATO_MINE", "WALL_NUT" } },
            chooserPolicy: SeedChooserPolicyKind.UnlockCount);
        var okReplay = runtime2.ReplayMidlevelSnapshot(parsed, out var replayError);
        Check("replay: fresh runtime replays snapshot to the same tick", okReplay && runtime2.Tick == runtime.Tick,
            "err=" + replayError + " tick=" + runtime2.Tick + "/" + runtime.Tick);
        if (!okReplay) return;
        Check("replay: shared board RNG state hash equals live after replay", runtime2.Rng.StateHash() == liveHash,
            $"live={liveHash:X16} replayed={runtime2.Rng.StateHash():X16}");
        var rateFieldsOk = true;
        var rateDetail = new List<string>();
        var bodiesOk = true;
        foreach (var plant in layer2.GetChildren().OfType<PlantActor>())
        {
            if (!plant.State.IsPlant || !plant.State.IsAlive) continue;
            if (!livePowers.TryGetValue(plant.State.ActorId.Value, out var live)) { rateFieldsOk = false; continue; }
            var now = (plant.State.StateAnimationRateFps, plant.State.StateAnimationRateState,
                plant.State.MineArmedRateFps, plant.State.PlantIdleRateFps, plant.State.FuseAnimationRateFps,
                plant.State.PlantInitializeRateFps, plant.State.BodyAnimationRateFps,
                plant.State.PlantBlink?.Countdown ?? -1, plant.State.PlantBlink?.StartedBlinks ?? -1,
                plant.State.PlantBlink?.CompletedBlinks ?? -1, plant.State.PlantBlink?.Active ?? false);
            if (now != live) { rateFieldsOk = false; rateDetail.Add(plant.State.ActorId.Value + " differs"); }
            var bodyFps = BodyFps(plant);
            if (plant.State.StateAnimationRateState == plant.State.State && plant.State.StateAnimationRateFps > 0f &&
                MathF.Abs(bodyFps - plant.State.StateAnimationRateFps) > 0.001f)
                bodiesOk = false;
        }
        Check("replay: every replayed plant's rate fields (state/mine/idle/fuse + r57 initial/body rate and blink countdown/active/clip counters) equal live", rateFieldsOk, string.Join(",", rateDetail));
        Check("replay: replayed PlantActor body speeds read the replayed rate fields", bodiesOk);
        for (var i = 0; i < 20; i++)
        {
            runtime.Step();
            runtime2.Step();
        }
        Check("replay: 20 further ticks keep RNG hash identical", runtime2.Rng.StateHash() == runtime.Rng.StateHash(),
            $"live={runtime.Rng.StateHash():X16} replayed={runtime2.Rng.StateHash():X16}");
        GD.Print($"PLANTRNG56 INFO replay tick={(int)runtime.Tick} rngHash={runtime.Rng.StateHash():X16} rates=[{string.Join(";", livePowers.Select(kv => kv.Key + ":state=" + F(kv.Value.StateFps) + "/mine=" + F(kv.Value.Mine) + "/idle=" + F(kv.Value.PlantIdle) + "/init=" + F(kv.Value.InitRate) + "/body=" + F(kv.Value.BodyRate) + "/blinkCd=" + kv.Value.BlinkCountdown + "/blinkStarted=" + kv.Value.BlinkStarted))}]");
    }
}
