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
///    identical to the original-ordered init-time ComposeSchedule oracle;
///  - points/script modes consume template RNG at init in the original order (composition
///    picks first, then sky-sun countdown) and SpawnWave only reads the table;
///  - 1-1..1-10 real battles can drive every wave to victory with the pregenerated table.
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

    // ---------------------------------------------------------------- all 50 embedded levels
    private void RunAll50Embedded(LevelAssets assets, GameData data)
    {
        var okCount = 0;
        var totalWaves = 0;
        var failureMessages = new List<string>();
        foreach (var level in data.Levels)
        {
            var plan = LevelInterpreter.Interpret(level, data);
            var expected = WaveBudgetComposer.ComposeSchedule(plan.Waves, data, new Mt19937(DefaultSeed));
            Rig? rig = null;
            try
            {
                rig = CreateRig(assets, data, level.Definition, plan, DefaultSeed, "all50_" + level.Id);
                var actual = rig.Runtime.WaveZombiePlan;
                var same = SameWaves(actual, expected);
                var ok = same && actual.Count == plan.Waves.WaveCount && actual.Count == plan.Waves.WaveCount &&
                         (plan.Waves.Points is null || plan.Waves.Points.Budgets.Count == plan.Waves.WaveCount);
                if (ok)
                {
                    okCount++;
                    totalWaves += actual.Count;
                }
                else
                {
                    failureMessages.Add($"{level.Id}: same={same} planCount={actual.Count}/{plan.Waves.WaveCount}");
                    Check($"embedded {level.Id}: runtime WaveZombiePlan equals init oracle", false,
                        $"actualCount={actual.Count} expectedCount={expected.Count} counts=[{string.Join(",", actual.Select(w => w.Count))}]");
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
        Check("all 50 embedded levels construct real LevelRuntime with WaveZombiePlan == per-seed init oracle",
            okCount == 50 && data.Levels.Count == 50,
            $"passed={okCount}/50 totalWaves={totalWaves} failures=[{string.Join(" || ", failureMessages)}]");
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

    // ---------------------------------------------------------------- real 1-1..1-10 wave drive
    private void RunDriveLevels(LevelAssets assets, GameData data)
    {
        var okCount = 0;
        foreach (var level in data.Levels.Where(level => level.Area == 1).OrderBy(level => level.Sub))
        {
            var plan = LevelInterpreter.Interpret(level, data);
            var expected = WaveBudgetComposer.ComposeSchedule(plan.Waves, data, new Mt19937(DefaultSeed));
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
                var ok = runtime.Phase == LevelPhase.Won && runtime.WaveIndex == runtime.WaveCount &&
                         runtime.WaveCount == plan.Waves.WaveCount && zombieRequests == expectedTotal;
                if (ok) okCount++;
                Check($"{level.Id}: real battle drives all {expectedTotal} pregenerated zombies across {plan.Waves.WaveCount} waves to Won",
                    ok,
                    $"phase={runtime.Phase} wave={runtime.WaveIndex}/{runtime.WaveCount} spawned={zombieRequests}/{expectedTotal} " +
                    $"ticks={ticks} counts=[{string.Join(",", expected.Select(w => w.Count))}]");
                DisposeRig(rig);
            }
            catch (Exception ex)
            {
                if (rig != null) DisposeRig(rig);
                Check($"{level.Id}: real battle wave drive", false, ex.GetType().Name + ": " + ex.Message);
            }
        }
        Check("1-1..1-10 real battles complete every pregenerated wave to Won", okCount == 10, $"passed={okCount}/10");
    }
}
