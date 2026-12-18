using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.Level;
using PVZGodotZP.Simulation;

namespace PVZGodotZP.Dev;

/// <summary>
/// r41/B17 wave-pregen probe. Verifies with the real LevelRuntime that:
///  - every embedded level (all 50 JSON wave tables) constructs with a pregenerated table
///    identical to the original-ordered init-time oracle (graves first, then composition;
///    whack-a-zombie 2-5 keeps its empty carrier plan);
///  - points/script modes consume template RNG at init in the original order (composition
///    picks first, then sky-sun countdown) and SpawnWave only reads the table;
///  - 1-1..1-10 and the non-whack area-2 levels 2-1..2-4, 2-6..2-10 real battles can drive
///    every wave to victory with the pregenerated table (2-5 whack: WhackR54Probe/WhackResumeR55Probe).
/// Synthetic generic fixtures only; no level-id branch is added to production code.
/// Run: Godot_console.exe --headless --path . res://src/Dev/WavePregenR41Probe.tscn
/// </summary>
public partial class WavePregenR41Probe : Node2D
{
    private const uint DefaultSeed = 20261213u;
    private int _checks;
    private int _failures;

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
        var line = "WAVEPREGEN41 " + (ok ? "PASS " : "FAIL ") + name + (detail.Length > 0 ? " | " + detail : "");
        GD.Print(line);
        if (!ok) GD.PrintErr(line);
    }

    private static void Note(string text) => GD.Print("WAVEPREGEN41 INFO " + text);

    public override void _Ready()
    {
        try
        {
            var assets = new LevelAssets();
            var data = GameDataLoader.LoadEmbedded();
            RunAll50Embedded(assets, data);
            RunSyntheticRngOrder(assets, data);
            RunDriveLevels(assets, data);
        }
        catch (Exception ex)
        {
            _failures++;
            GD.PrintErr("WAVEPREGEN41 EXCEPTION " + ex);
        }
        GD.Print($"WAVEPREGEN41 DONE checks={_checks} failures={_failures}");
        GetTree().Quit(_failures == 0 && _checks > 0 ? 0 : 1);
    }

    private Rig CreateRig(LevelAssets assets, GameData data, LevelDefinition definition, LevelPlan plan,
        uint seed, string name, SeedChooserProfile? profile = null, SeedChooserPolicyKind? policy = null)
    {
        var layer = new Node2D { Name = "WavePregen41_" + name };
        AddChild(layer);
        var bridge = new ActorSceneBridge(assets);
        var audio = new LevelAudioBridge(this);
        var runtime = new LevelRuntime(data, definition, plan, assets, audio, bridge, layer,
            seed: seed, playerName: "WavePregen41", deferStartupAudio: true,
            chooserProfile: profile, chooserPolicy: policy);
        return new Rig { Runtime = runtime, Bridge = bridge, Audio = audio, Layer = layer, Combat = bridge };
    }

    private static void DisposeRig(Rig rig)
    {
        rig.Layer.QueueFree();
    }

    private static bool SameWaves(IReadOnlyList<IReadOnlyList<int>> left, IReadOnlyList<IReadOnlyList<int>> right)
    {
        if (left.Count != right.Count) return false;
        for (var i = 0; i < left.Count; i++)
            if (!left[i].SequenceEqual(right[i])) return false;
        return true;
    }

    /// <summary>
    /// Init-time oracle in original Board::InitLevel order: gravestones are created first
    /// (shared-board Rand(counterRange) per stone plus one Rand(count) PickSpecialGraveStone
    /// draw; the row pick uses the separate level RNG), then PickZombieWaves composes every
    /// point budget on the same shared board RNG. r60's night levels (2-1..2-4, 2-6..2-10)
    /// own graves, so the old fresh-RNG-only expectation is stale for them. Whack-a-Zombie
    /// (2-5) never runs the point-budget composer: it publishes an empty carrier plan and its
    /// challenge spawner is covered by WhackR54Probe / WhackResumeR55Probe.
    /// </summary>
    private static IReadOnlyList<IReadOnlyList<int>> ExpectedInitWavePlan(LevelPlan plan, GameData data, uint seed)
    {
        if (plan.WhackAZombie is { Enabled: true })
            return Array.Empty<IReadOnlyList<int>>();
        var rng = new Mt19937(seed);
        if (plan.Graves.Count > 0)
        {
            var levelRng = new Mt19937(GravePlacementRules.LevelRandSeed(seed, plan.Index, 0, 0));
            _ = GravePlacementRules.Place(plan.Graves, plan.Rows, levelRng, rng);
        }
        return WaveBudgetComposer.ComposeSchedule(plan.Waves, data, rng);
    }

    // ---------------------------------------------------------------- all 50 embedded levels
    private void RunAll50Embedded(LevelAssets assets, GameData data)
    {
        var okCount = 0;
        var totalWaves = 0;
        var graveFedCount = 0;
        var whackCarrierCount = 0;
        var failureMessages = new List<string>();
        foreach (var level in data.Levels)
        {
            var plan = LevelInterpreter.Interpret(level, data);
            Rig? rig = null;
            try
            {
                rig = CreateRig(assets, data, level.Definition, plan, DefaultSeed, "all50_" + level.Id);
                var actual = rig.Runtime.WaveZombiePlan;
                var expected = ExpectedInitWavePlan(plan, data, DefaultSeed);
                var same = SameWaves(actual, expected);
                var whack = plan.WhackAZombie is { Enabled: true };
                var ok = same && (whack
                    ? actual.Count == 0 && rig.Runtime.WhackAZombieActive
                    : actual.Count == plan.Waves.WaveCount &&
                      (plan.Waves.Points is null || plan.Waves.Points.Budgets.Count == plan.Waves.WaveCount));
                if (ok)
                {
                    okCount++;
                    totalWaves += actual.Count;
                    if (whack) whackCarrierCount++;
                    else if (plan.Graves.Count > 0) graveFedCount++;
                }
                else
                {
                    failureMessages.Add($"{level.Id}: same={same} planCount={actual.Count}/{plan.Waves.WaveCount} whack={whack}");
                    Check($"embedded {level.Id}: runtime WaveZombiePlan equals init oracle", false,
                        $"actualCount={actual.Count} expectedCount={expected.Count} counts=[{string.Join(",", actual.Select(w => w.Count))}] whack={whack}");
                }
                DisposeRig(rig);
            }
            catch (Exception ex)
            {
                failureMessages.Add($"{level.Id}: {ex.GetType().Name}: {ex.Message}");
                if (rig != null) DisposeRig(rig);
                Check($"embedded {level.Id}: construct runtime with pregenerated plan", false,
                    ex.GetType().Name + ": " + ex.Message);
            }
        }
        Check("all 50 embedded levels construct real LevelRuntime with original-order init WaveZombiePlan oracle (graves->composition; 2-5 whack empty carrier)",
            okCount == 50 && data.Levels.Count == 50 && graveFedCount == 9 && whackCarrierCount == 1,
            $"passed={okCount}/50 totalWaves={totalWaves} graveFedLevels={graveFedCount} whackCarriers={whackCarrierCount} failures=[{string.Join(" || ", failureMessages)}]");
    }

    // ---------------------------------------------------------------- synthetic points/script RNG order
    private static LevelDefinition PointDefinition(string id) => new()
    {
        SchemaVersion = LevelDefinition.CurrentSchemaVersion,
        Index = 1,
        Id = id,
        Area = 1,
        Sub = 1,
        Type = "adventure",
        Terrain = new LevelTerrainDefinition { Kind = "day", Rows = 1, PlayableRows = new List<int> { 0 } },
        StartingSun = 50,
        SeedBank = new LevelSeedBankDefinition { Mode = "locked", Capacity = 1, Seeds = new List<string> { "PEASHOOTER" } },
        AllowedZombies = new List<string> { "ZOMBIE", "CONEHEAD_ZOMBIE" },
        Waves = new LevelWavesDefinition
        {
            Mode = "points",
            Count = 3,
            FirstCountdown = 100000,
            HugeWave = new LevelHugeWaveDefinition { WarningTicks = 750, TriggerAtCountdown = 5, WarningTextKey = "" },
            Points = new LevelPointRulesDefinition
            {
                BasePoints = 0, PointsEveryWaves = 1, PointsStep = 0, MaxZombiesPerWave = 10,
                FlagWaveEvery = 0, FlagWaves = new List<int>(), FlagPlainZombieCap = 0,
                FinalWaveAddAllAllowed = false,
                Introduction = new LevelIntroductionDefinition { AddAtHalf = false, AddAtFinal = false },
                Countdown = new LevelCountdownDefinition { Normal = 2500, RandomRange = 600, AfterFlag = 4500 },
                Budgets = new List<LevelWaveBudgetDefinition>
                {
                    new() { Index = 0, IsFlag = false, ForcedZombies = new List<string>(), SpendBudget = 2 },
                    new() { Index = 1, IsFlag = false, ForcedZombies = new List<string> { "ZOMBIE" }, SpendBudget = 2 },
                    new() { Index = 2, IsFlag = false, ForcedZombies = new List<string>(), MissingZombies = new List<string> { "CONEHEAD_ZOMBIE" }, SpendBudget = 3 },
                },
            },
        },
    };

    private static LevelDefinition ScriptDefinition(string id) => new()
    {
        SchemaVersion = LevelDefinition.CurrentSchemaVersion,
        Index = 1,
        Id = id,
        Area = 1,
        Sub = 1,
        Type = "adventure",
        Terrain = new LevelTerrainDefinition { Kind = "day", Rows = 1, PlayableRows = new List<int> { 0 } },
        StartingSun = 50,
        SeedBank = new LevelSeedBankDefinition { Mode = "locked", Capacity = 1, Seeds = new List<string> { "PEASHOOTER" } },
        Waves = new LevelWavesDefinition
        {
            Mode = "script",
            Count = 2,
            FirstCountdown = 100000,
            Script = new List<LevelScriptWaveDefinition>
            {
                new() { Countdown = 100000, Flag = false, HugeWave = false, Zombies = new List<string> { "ZOMBIE", "ZOMBIE" } },
                new() { Countdown = 100000, Flag = true, HugeWave = false, Zombies = new List<string> { "CONEHEAD_ZOMBIE" } },
            },
        },
    };

    private void RunSyntheticRngOrder(LevelAssets assets, GameData data)
    {
        foreach (var pair in new[] { ("point", PointDefinition("wavepregen-r41-synthetic-points")),
                                    ("script", ScriptDefinition("wavepregen-r41-synthetic-script")) })
        {
            var name = pair.Item1;
            var definition = pair.Item2;
            var plan = LevelInterpreter.Interpret(definition, data);
            var seed = 0x41B17u;
            // Oracle for the original InitLevel order: every composition pick first (none for
            // script), then the first Board::Initialize sky-sun countdown draw.
            var oracle = new Mt19937(seed);
            var expectedWaves = WaveBudgetComposer.ComposeSchedule(plan.Waves, data, oracle);
            var expectedSunCountdown = oracle.NextRange(425, 701);

            Rig? rig = null;
            try
            {
                rig = CreateRig(assets, data, definition, plan, seed, "rng_" + name,
                    new SeedChooserProfile { Level = 1, Unlocks = Array.Empty<string>() },
                    SeedChooserPolicyKind.UnlockCount);
                var runtime = rig.Runtime;
                if (runtime.Phase == LevelPhase.Chooser)
                {
                    var pickCount = Math.Max(1, runtime.ChooserRequiredCount);
                    runtime.ConfirmChooser(runtime.ChooserPoolSeedIds.Take(pickCount).ToArray());
                }
                if (runtime.Phase != LevelPhase.Battle) runtime.SkipToBattle();
                Check($"synthetic {name}: real runtime reaches Battle", runtime.Phase == LevelPhase.Battle,
                    $"phase={runtime.Phase} chooser={runtime.ChooserEnabled}");
                Check($"synthetic {name}: WaveZombiePlan equals ComposeSchedule oracle",
                    SameWaves(runtime.WaveZombiePlan, expectedWaves),
                    $"counts=[{string.Join(",", runtime.WaveZombiePlan.Select(w => w.Count))}]");
                Check($"synthetic {name}: RNG = all composition picks first, then sky sun (no SpawnWave draw)",
                    runtime.SkySunCountdown == expectedSunCountdown && runtime.Rng.StateHash() == oracle.StateHash(),
                    $"sun={runtime.SkySunCountdown}/{expectedSunCountdown} hash={runtime.Rng.StateHash():X}/{oracle.StateHash():X}");
                DisposeRig(rig);
            }
            catch (Exception ex)
            {
                if (rig != null) DisposeRig(rig);
                Check($"synthetic {name}: construct/step real runtime", false, ex.GetType().Name + ": " + ex.Message);
            }
        }
    }

    // ---------------------------------------------------------------- real 1-1..2-10 wave drive
    // r60's shipped night levels belong to the same embedded set. 2-5 is Whack-a-Zombie: it has
    // no point budgets (empty carrier WaveZombiePlan) and its own spawner/win flow, verified by
    // WhackR54Probe (71 checks incl. award -> Won) and WhackResumeR55Probe (48 checks). Every
    // other area-1/2 adventure level is driven here through the real pregenerated plan.
    private void RunDriveLevels(LevelAssets assets, GameData data)
    {
        var driveLevels = data.Levels
            .Where(level => level.Area == 1 || (level.Area == 2 && level.Sub != 5))
            .OrderBy(level => level.Area).ThenBy(level => level.Sub)
            .ToList();
        var okCount = 0;
        foreach (var level in driveLevels)
        {
            var plan = LevelInterpreter.Interpret(level, data);
            var expected = ExpectedInitWavePlan(plan, data, DefaultSeed);
            var expectedTotal = expected.Sum(wave => wave.Count);
            Rig? rig = null;
            try
            {
                rig = CreateRig(assets, data, level.Definition, plan, DefaultSeed, "drive_" + level.Id);
                var runtime = rig.Runtime;
                runtime.AutoDemo = true;
                var approachGuard = 0;
                while (runtime.Phase != LevelPhase.Battle && approachGuard++ < 1_000_000)
                {
                    if (runtime.Phase == LevelPhase.Chooser)
                    {
                        var pickCount = Math.Max(1, runtime.ChooserRequiredCount);
                        runtime.ConfirmChooser(runtime.ChooserPoolSeedIds.Take(pickCount).ToArray());
                        continue;
                    }
                    runtime.Step();
                }
                if (runtime.Phase != LevelPhase.Battle)
                {
                    Check($"{level.Id}: real runtime reaches Battle", false,
                        $"phase={runtime.Phase} approachTicks={approachGuard} tutorialBlock={runtime.TutorialBlocksSpawning}");
                    DisposeRig(rig);
                    continue;
                }

                var ticks = 0;
                while (runtime.Phase == LevelPhase.Battle && ticks < 400000)
                {
                    runtime.Step();
                    ticks++;
                    if (runtime.Phase != LevelPhase.Battle) break;
                    foreach (var snapshot in rig.Combat.SnapshotActors())
                    {
                        if (snapshot.IsZombie && snapshot.IsAlive)
                            rig.Combat.ApplyDamageToActor(snapshot.Handle, 1_000_000, DamageKind.Normal);
                    }
                    // Conveyor/bowling AutoDemo branches return before the single-row award
                    // collection at the top of UpdateAutoDemo; collect the dropped award so
                    // the drive can reach Won after the final wave.
                    if (runtime.LevelAwardActive) runtime.CollectLevelAward();
                }
                var zombieRequests = rig.Bridge.SpawnRequests.Count(request =>
                    !request.IsPreview && request.ActorId.StartsWith("Z_", StringComparison.Ordinal));
                // r109: the same-wave stagger releases the final wave's followers over several
                // ticks. This probe kills every live zombie after each Step, so a final wave
                // with >10 zombies stays in flight past the original 200-tick grave-rise timer:
                // the night-level final-wave grave risers (SpawnZombiesFromGraves) now spawn
                // (in a real battle they always do - the old instant-clear made WinLevel hide
                // them). They are real board zombies recorded in SpawnRequests, so expect them.
                var graveRisers = runtime.FinalWaveGraveSpawnedTotal;
                var ok = runtime.Phase == LevelPhase.Won && runtime.WaveIndex == runtime.WaveCount &&
                         runtime.WaveCount == plan.Waves.WaveCount &&
                         zombieRequests == expectedTotal + graveRisers;
                if (ok) okCount++;
                Check($"{level.Id}: real battle drives all {expectedTotal} pregenerated zombies across {plan.Waves.WaveCount} waves to Won",
                    ok,
                    $"phase={runtime.Phase} wave={runtime.WaveIndex}/{runtime.WaveCount} spawned={zombieRequests}/{expectedTotal}+{graveRisers}risers " +
                    $"ticks={ticks} counts=[{string.Join(",", expected.Select(w => w.Count))}]");
                DisposeRig(rig);
            }
            catch (Exception ex)
            {
                if (rig != null) DisposeRig(rig);
                Check($"{level.Id}: real battle wave drive", false, ex.GetType().Name + ": " + ex.Message);
            }
        }
        Check("1-1..1-10 + 2-1..2-4,2-6..2-10 real battles complete every pregenerated wave to Won (2-5 whack: WhackR54Probe/WhackResumeR55Probe)",
            okCount == 19 && driveLevels.Count == 19, $"passed={okCount}/{driveLevels.Count}");
    }
}
