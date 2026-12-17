using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Threading.Tasks;
using Godot;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.Level;
using PVZGodotZP.UI.Menus;

namespace PVZGodotZP.Dev;

/// <summary>
/// r41 B14 / F-03 / r56 F-05 probe: completion.finishesAdventure is generic level data driven
/// by JSON. Only the final embedded level (5-10, ordinal 50 = original FINAL_LEVEL) opts in.
/// r56: 5-10 stays schema v3 for that completion metadata but has capabilities.levelScene=false,
/// so real LevelScene startup must take the pending/rebuild screen and never build a runtime.
/// The completion semantics are checked by directly invoking the production
/// PersistLevelCompletion settlement writer with the real 5-10 definition (deliberately
/// bypassing the route gate only for that isolated persistence check); a fresh boot afterwards
/// still stays pending. For 1-10 the probe boots the real LevelScene, reaches Won through the
/// real runtime award flow (StartLevelAwardForTest -> CollectLevelAward -> 600 ticks -> Won),
/// then checks that 1-10 only advances Level to 11 and keeps AdventureFinished=false on disk
/// and reload, that 2-1 keeps the original grave seed (20261224) and rows
/// [(6,3),(7,4),(8,1),(8,4)], and that the natural new-profile nextLevel chain from 2-1 stops
/// at pending 3-1 and can never jump to 5-10. The default unlock-count seed-chooser policy is
/// unchanged. No production branch keys on a level id.
/// Run:
///   godot --path . --resolution 800x600 --fixed-fps 60 -- --scene=res://src/Dev/AdventureFinishR41Probe.tscn
///       --mute --r41-profiles=<output-dir>
/// </summary>
public partial class AdventureFinishR41Probe : Node
{
    private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    private const uint BoardSeed = 20261213u;
    private string _profileDir = "work/adventurefinish-r41/profiles";
    private int _checks;
    private int _failures;

    private static object? RawField(object target, string name) =>
        target.GetType().GetField(name, Flags)?.GetValue(target);

    private static T? Field<T>(object target, string name) where T : class =>
        target.GetType().GetField(name, Flags)?.GetValue(target) as T;

    private static object? Call(object target, string name, params object?[] args)
    {
        var method = target.GetType().GetMethod(name, Flags)
                     ?? throw new InvalidOperationException($"method {name} missing");
        return method.Invoke(target, args);
    }

    private static string AbsolutePath(string path) => Path.IsPathRooted(path)
        ? Path.GetFullPath(path)
        : Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), path));

    public override void _Ready()
    {
        foreach (var raw in OS.GetCmdlineUserArgs())
        {
            if (raw.StartsWith("--r41-profiles=", StringComparison.Ordinal)) _profileDir = raw["--r41-profiles=".Length..];
        }
        _profileDir = _profileDir.Replace('\\', '/');
        Directory.CreateDirectory(AbsolutePath(_profileDir));
        GD.Print($"R41 B14 PROBE ready profiles={_profileDir}");
        _ = RunAsync();
    }

    private async Task NextFrames(int count = 1)
    {
        for (var i = 0; i < count; i++)
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    private void Check(bool condition, string message)
    {
        _checks++;
        if (condition)
        {
            GD.Print($"R41 B14 CHECK ok {message}");
        }
        else
        {
            _failures++;
            GD.PrintErr($"R41 B14 CHECK FAIL {message}");
        }
    }

    private string WriteLegacyProfile(string fileName, int level, bool finished, params string[] unlocks)
    {
        var path = Path.Combine(AbsolutePath(_profileDir), fileName + ".json");
        if (File.Exists(path)) File.Delete(path);
        var payload = new Dictionary<string, object?>
        {
            ["Name"] = "Player",
            ["Language"] = "en",
            ["Level"] = level,
            ["Unlocks"] = unlocks,
            ["AdventureFinished"] = finished,
            ["Purchases"] = 0,
        };
        File.WriteAllText(path, JsonSerializer.Serialize(payload, new JsonSerializerOptions { WriteIndented = true }));
        return path;
    }

    /// <summary>Reads the persisted profile file directly (legacy single object or roster).</summary>
    private static (bool Finished, int Level, List<string> Unlocks, bool Found) ReadPersisted(string path)
    {
        if (!File.Exists(path))
            return (false, 0, new List<string>(), false);
        using var document = JsonDocument.Parse(File.ReadAllText(path));
        var root = document.RootElement;
        var profile = root;
        if (root.TryGetProperty("Profiles", out var profiles) && profiles.ValueKind == JsonValueKind.Array)
        {
            var found = false;
            foreach (var candidate in profiles.EnumerateArray())
            {
                if (candidate.TryGetProperty("Name", out var name) &&
                    string.Equals(name.GetString(), "Player", StringComparison.OrdinalIgnoreCase))
                {
                    profile = candidate;
                    found = true;
                    break;
                }
            }
            if (!found) return (false, 0, new List<string>(), false);
        }
        var finished = profile.TryGetProperty("AdventureFinished", out var f) && f.GetBoolean();
        var level = profile.TryGetProperty("Level", out var l) ? l.GetInt32() : 0;
        var unlocks = profile.TryGetProperty("Unlocks", out var u) && u.ValueKind == JsonValueKind.Array
            ? u.EnumerateArray().Select(item => item.GetString() ?? string.Empty).ToList()
            : new List<string>();
        return (finished, level, unlocks, true);
    }

    private LevelScene Boot(string levelId, string profilePath)
    {
        OS.SetEnvironment("PVZ_PROFILE_PATH", profilePath);
        Engine.TimeScale = 0.0;
        GetTree().Paused = false;
        var packed = GD.Load<PackedScene>("res://src/Scenes/LevelScene.tscn")
                     ?? throw new InvalidOperationException("LevelScene.tscn missing");
        var level = packed.Instantiate<LevelScene>();
        typeof(LevelScene).GetField("_levelId", Flags)!.SetValue(level, levelId);
        typeof(LevelScene).GetField("_seed", Flags)!.SetValue(level, BoardSeed);
        AddChild(level);
        return level;
    }

    private async Task<(LevelScene Level, LevelRuntime Runtime)> BootToBattleAsync(string levelId, string profilePath)
    {
        var level = Boot(levelId, profilePath);
        await NextFrames(2);
        var runtime = Field<LevelRuntime>(level, "_runtime")
                      ?? throw new InvalidOperationException($"LevelScene._runtime missing for {levelId}");
        var guard = 0;
        var chooserConfirms = 0;
        while (runtime.Phase != LevelPhase.Battle && guard++ < 40000)
        {
            if (runtime.Phase == LevelPhase.Chooser)
            {
                var pool = runtime.ChooserPoolSeedIds.ToList();
                runtime.ConfirmChooser(pool.Take(Math.Min(6, pool.Count)).ToList());
                chooserConfirms++;
                continue;
            }
            // r67: the natural unfinished 2-1 profile activates Dave first-201 (201..207),
            // which freezes Intro on dialogue. Use the documented dev fast-forward to consume
            // the tutorial and continue the real +2500-shifted timeline to Battle.
            if (runtime.Phase == LevelPhase.Intro && runtime.DaveTimelineFrozen)
            {
                runtime.DevSkipDaveToIdle();
                continue;
            }
            runtime.Step();
        }
        if (runtime.Phase != LevelPhase.Battle)
            throw new InvalidOperationException($"level {levelId} never reached Battle (phase={runtime.Phase}, guard={guard})");
        GD.Print($"R41 B14 BOOT level={levelId} phase={runtime.Phase} battleTick={runtime.BattleTick} guard={guard} chooserConfirms={chooserConfirms} seed={BoardSeed} terrain={runtime.Plan.Terrain} " +
                 $"policy={runtime.ChooserDecision?.PolicyName ?? "-"} showChooser={runtime.ChooserDecision?.ShowChooser} " +
                 $"pool={runtime.ChooserDecision?.Pool.Count} required={runtime.ChooserDecision?.Required} " +
                 $"retailAvailable={runtime.ChooserDecision?.RetailSeedsAvailable}");
        return (level, runtime);
    }

    private async Task CloseAsync(LevelScene level)
    {
        Engine.TimeScale = 1.0;
        GetTree().Paused = false;
        level.QueueFree();
        await NextFrames(2);
    }

    private static string UnlockSummary(IEnumerable<string> unlocks) => string.Join(",", unlocks);

    private async Task RunAsync()
    {
        try
        {
            ScenarioDataScope();
            await ScenarioNonFinal110WinAndGraveRngAsync();
            await ScenarioFinal510PendingRealBootAsync();
            await ScenarioFinal510CompletionSettlementAsync();
            await ScenarioNonFinalRealWinAsync();
            await ScenarioEarlierLevelsUnaffectedAsync();
            GD.Print($"R41 B14 PROBE DONE checks={_checks} pass={_checks - _failures} fail={_failures}");
            GetTree().Quit(_failures == 0 ? 0 : 1);
        }
        catch (Exception exception)
        {
            GD.PrintErr($"R41 B14 PROBE FAILED: {exception}");
            GetTree().Quit(2);
        }
    }

    private void ScenarioDataScope()
    {
        GD.Print("R41 B14 PHASE data-scope");
        var data = GameDataLoader.LoadEmbedded();
        var flagged = data.Levels.Where(level => level.Definition.Completion?.FinishesAdventure == true)
            .Select(level => level.Id).ToArray();
        Check(flagged.SequenceEqual(new[] { "5-10" }),
            $"embedded levels with completion.finishesAdventure=true: [{string.Join(",", flagged)}] (expected only final 5-10)");
        for (var index = 1; index < 50; index++)
        {
            var definition = data.GetLevel(index).Definition;
            var completion = definition.Completion;
            Check(completion == null || !completion.FinishesAdventure, $"{definition.Id} has no finishesAdventure=true");
        }
        var level110 = data.GetLevel(10).Definition;
        Check(level110.Completion == null, "1-10 JSON no longer carries completion / finishesAdventure");
        Check(level110.NextLevel == "2-1", $"1-10 still advances to {level110.NextLevel}");
        var final = data.GetLevel(50).Definition;
        Check(final.Id == "5-10" && final.Index == 50 && final.SchemaVersion == 3,
            $"final embedded level: id={final.Id} index={final.Index} schemaVersion={final.SchemaVersion} (original FINAL_LEVEL=50; completion needs v3)");
        Check(final.Completion?.FinishesAdventure == true,
            "5-10 JSON carries completion.finishesAdventure=true");
        Check(final.Capabilities is { LevelScene: false },
            $"5-10 JSON carries capabilities.levelScene=false (actual={final.Capabilities?.LevelScene.ToString() ?? "missing"})");
        var routeReason = LevelSceneRoute.GetUnsupportedReason(final, data);
        Check(routeReason is not null && routeReason.Contains("capabilities.levelScene", StringComparison.Ordinal),
            $"5-10 is pending for the generic capability gap: reason={routeReason ?? "<null: routable>"}");
        Check(!LevelSceneRoute.IsImplemented(final, data) && LevelSceneRoute.IsPendingMigration(final, data),
            "5-10 LevelSceneRoute.IsImplemented=false and IsPendingMigration=true");
        var routedIds = data.Levels.Where(level => LevelSceneRoute.IsImplemented(level.Definition, data))
            .Select(level => level.Id).ToArray();
        var baselineIds = Enumerable.Range(1, 20).Select(index => data.GetLevel(index).Id).ToArray();
        Check(routedIds.SequenceEqual(baselineIds),
            $"routed embedded levels are exactly 1-1..2-10 ({routedIds.Length}): [{string.Join(",", routedIds)}]");
        Check(!LevelSceneRoute.IsImplemented("3-1", data) && !LevelSceneRoute.IsImplemented("5-9", data),
            $"3-1 and 5-9 remain pending: 3-1={LevelSceneRoute.GetUnsupportedReason(data.GetLevel(21).Definition, data) ?? "<null>"}; 5-9={LevelSceneRoute.GetUnsupportedReason(data.GetLevel(49).Definition, data) ?? "<null>"}");
        var finalPlan = LevelInterpreter.Interpret(final, data);
        Check(finalPlan.Index == 50 && finalPlan.Id == "5-10",
            $"5-10 metadata remains valid/interpretable without being routed: plan id={finalPlan.Id} index={finalPlan.Index} terrain={finalPlan.Terrain}");
        Check(SeedChooserPolicy.DefaultPolicyName == "unlock-count",
            "product default SeedChooserPolicy remains unlock-count");
    }

    private async Task ScenarioNonFinal110WinAndGraveRngAsync()
    {
        GD.Print("R41 B14 PHASE non-final-1-10-win");
        var preUnlocks = new[]
        {
            "SUNFLOWER", "CHERRY_BOMB", "WALL_NUT", "SHOVEL", "POTATO_MINE",
            "SNOW_PEA", "CHOMPER", "REPEATER",
        };
        var profilePath = WriteLegacyProfile("before-1-10", 10, false, preUnlocks);
        var before = ReadPersisted(profilePath);
        Check(before.Found && !before.Finished && before.Level == 10,
            $"before 1-10 clear: file AdventureFinished={before.Finished} Level={before.Level}");

        var (level, runtime) = await BootToBattleAsync("1-10", profilePath);
        Check(runtime.Phase == LevelPhase.Battle && runtime.ChooserDecision == null,
            $"1-10 conveyor boots to Battle (no chooser decision: {runtime.ChooserDecision == null})");
        var preData = GameDataLoader.LoadEmbedded();
        var preSnapshot = new SeedChooserProfile
        {
            Unlocks = before.Unlocks.ToArray(),
            AdventureFinished = before.Finished,
            Purchases = 0,
            Level = before.Level,
        };
        var defaultBefore = SeedChooserPolicy.Evaluate(preData, preData.GetLevel(1).Definition, preSnapshot);
        Check(defaultBefore.Policy == SeedChooserPolicyKind.UnlockCount &&
              defaultBefore.RetailSeedsAvailable == 8 && defaultBefore.Pool.Count == 8 &&
              defaultBefore.ShowChooser && defaultBefore.Required == 6,
            $"before finish policy snapshot: policy={defaultBefore.PolicyName} finished={preSnapshot.AdventureFinished} retail={defaultBefore.RetailSeedsAvailable} pool={defaultBefore.Pool.Count} show={defaultBefore.ShowChooser} required={defaultBefore.Required}");
        var beforeAward = UserProfileStore.LoadOrCreate();
        Check(!beforeAward.AdventureFinished && beforeAward.Level == 10,
            $"before award store: AdventureFinished={beforeAward.AdventureFinished} Level={beforeAward.Level}");

        // Real award flow: StartLevelAwardForTest drops the reward packet, CollectLevelAward begins
        // the 600-tick collect animation, and manual Steps drive the runtime to CompleteLevel -> Won.
        Check(runtime.StartLevelAwardForTest(400f, 240f), "1-10 StartLevelAwardForTest started the reward packet");
        Check(runtime.CollectLevelAward(), "1-10 CollectLevelAward accepted the packet");
        var steps = 0;
        while (runtime.Phase == LevelPhase.Battle && steps < 5000)
        {
            runtime.Step();
            steps++;
        }
        Check(runtime.Phase == LevelPhase.Won,
            $"1-10 award flow reached Phase=Won after {steps} manual Steps (phase={runtime.Phase})");

        // LevelScene._Process detects Won and calls PersistLevelCompletion("won"); two frames later
        // the file/store must already show the 1-10 completion before any NEXT LEVEL click.
        await NextFrames(3);
        Check((bool?)RawField(level, "_awardCompletionPersisted") == true,
            "LevelScene._Process persisted 1-10 completion on Won without any NEXT LEVEL click");
        Check((bool?)RawField(level, "_awardSaveFailed") == false, "1-10 _awardSaveFailed=false");
        Check((int?)RawField(level, "_awardSavedLevel") == 11,
            $"_awardSavedLevel={RawField(level, "_awardSavedLevel")} (nextLevel 2-1 index 11)");
        Check((string?)RawField(level, "_awardNextLevelId") == "2-1",
            $"_awardNextLevelId={RawField(level, "_awardNextLevelId")}");

        var after = ReadPersisted(profilePath);
        GD.Print($"R41 B14 PROFILE 1-10 after-win finished={after.Finished} level={after.Level} unlocks=[{UnlockSummary(after.Unlocks)}]");
        Check(!after.Finished, "profile FILE after 1-10 win: AdventureFinished=false (only final 5-10 finishes)");
        Check(after.Level == 11, $"profile FILE after 1-10 win: Level={after.Level} (2-1 ordinal 11)");
        Check(after.Unlocks.Contains("PUFF_SHROOM", StringComparer.OrdinalIgnoreCase),
            "profile FILE after 1-10 win: reward PUFF_SHROOM added to Unlocks");
        Check(preUnlocks.All(id => after.Unlocks.Contains(id, StringComparer.OrdinalIgnoreCase)),
            $"profile FILE after 1-10 win keeps all earlier unlocks: [{UnlockSummary(after.Unlocks)}]");

        // Disk reload (new LoadOrCreate call reads the saved roster again).
        var reloaded = UserProfileStore.LoadOrCreate();
        Check(!reloaded.AdventureFinished, $"reload after 1-10 win: AdventureFinished={reloaded.AdventureFinished}");
        Check(reloaded.Level == 11 && reloaded.Unlocks.Contains("PUFF_SHROOM", StringComparer.OrdinalIgnoreCase),
            $"reload after 1-10 win: Level={reloaded.Level} Unlocks=[{UnlockSummary(reloaded.Unlocks)}]");

        // Policy consumers of the reloaded profile (pure evaluation, no policy change).
        var data = GameDataLoader.LoadEmbedded();
        var snapshot = new SeedChooserProfile
        {
            Unlocks = reloaded.Unlocks.ToArray(),
            AdventureFinished = reloaded.AdventureFinished,
            Purchases = reloaded.Purchases,
            Level = reloaded.Level,
        };
        var defaultAfter = SeedChooserPolicy.Evaluate(data, data.GetLevel(1).Definition, snapshot);
        Check(defaultAfter.Policy == SeedChooserPolicyKind.UnlockCount,
            $"reloaded unfinished profile default policy={defaultAfter.PolicyName} (product default unchanged)");
        Check(defaultAfter.RetailSeedsAvailable == 9,
            $"reloaded unfinished profile: RetailSeedsAvailable={defaultAfter.RetailSeedsAvailable} (Level=11 unfinished -> 9, not 49)");
        Check(defaultAfter.Pool.Count == 9 && defaultAfter.ShowChooser && defaultAfter.Required == 6,
            $"default unlock-count pool stays starter+Unlocks: pool={defaultAfter.Pool.Count} show={defaultAfter.ShowChooser} required={defaultAfter.Required}");
        Check(defaultAfter.Pool.Contains("PUFF_SHROOM", StringComparer.OrdinalIgnoreCase) && defaultAfter.Pool.Count != 49,
            "default unlock-count pool includes PUFF_SHROOM but is not forced to all 49 (policy not changed)");
        var firstTimeAfter = SeedChooserPolicy.Evaluate(data, data.GetLevel(1).Definition, snapshot, SeedChooserPolicyKind.FirstTime);
        Check(!firstTimeAfter.ShowChooser && firstTimeAfter.RetailSeedsAvailable == 9 &&
              firstTimeAfter.Required == 0 && firstTimeAfter.AutoSeeds.Count == 6,
            $"unfinished first-time replay of 1-1 stays auto-pick (not misclassified as replay): show={firstTimeAfter.ShowChooser} retail={firstTimeAfter.RetailSeedsAvailable} required={firstTimeAfter.Required} auto={firstTimeAfter.AutoSeeds.Count}");

        // In-scene rebuild after Won: the new runtime reads the unfinished profile from disk again.
        Call(level, "RebuildActorsAndRuntime");
        await NextFrames(2);
        var rebuilt = Field<LevelRuntime>(level, "_runtime")!;
        Check(!ReferenceEquals(rebuilt, runtime), "in-scene rebuild created a new LevelRuntime");
        Check((bool?)RawField(level, "_awardCompletionPersisted") == false,
            "in-scene rebuild reset _awardCompletionPersisted for the replayed level");
        var afterRebuild = UserProfileStore.LoadOrCreate();
        Check(!afterRebuild.AdventureFinished && afterRebuild.Level == 11,
            $"in-scene rebuild re-reads persisted 1-10 profile: AdventureFinished={afterRebuild.AdventureFinished} Level={afterRebuild.Level}");
        Check(rebuilt.Phase != LevelPhase.Won, $"rebuilt 1-10 runtime starts a fresh run (phase={rebuilt.Phase})");
        await CloseAsync(level);

        // Fresh scene instance = reload after restarting the game.
        var (level2, runtime2) = await BootToBattleAsync("1-10", profilePath);
        Check(runtime2.Phase == LevelPhase.Battle, $"fresh 1-10 boot after reload reached Battle (phase={runtime2.Phase})");
        var afterBootStore = UserProfileStore.LoadOrCreate();
        Check(!afterBootStore.AdventureFinished && afterBootStore.Level == 11,
            $"fresh 1-10 boot after reload: AdventureFinished={afterBootStore.AdventureFinished} Level={afterBootStore.Level}");
        await CloseAsync(level2);

        // Replay 1-1 with the reloaded unfinished profile through a real LevelScene boot.
        var (level3, runtime3) = await BootToBattleAsync("1-1", profilePath);
        var replayDecision = runtime3.ChooserDecision;
        Check(replayDecision != null && replayDecision.RetailSeedsAvailable == 9,
            $"reloaded unfinished profile replay 1-1: retailAvailable={replayDecision?.RetailSeedsAvailable} (not 49)");
        Check(replayDecision != null && replayDecision.Policy == SeedChooserPolicyKind.UnlockCount,
            $"replay 1-1 policy={replayDecision?.PolicyName} (unlock-count untouched)");
        Check(replayDecision != null && replayDecision.ShowChooser && replayDecision.Required == 6 &&
              replayDecision.Pool.Count == 9 && replayDecision.Pool.Contains("PUFF_SHROOM", StringComparer.OrdinalIgnoreCase),
            $"replay 1-1 default chooser: show={replayDecision?.ShowChooser} required={replayDecision?.Required} pool={replayDecision?.Pool.Count}");
        // In-scene rebuild of the replay scene reads the persisted flag into the new runtime snapshot.
        Call(level3, "RebuildActorsAndRuntime");
        await NextFrames(2);
        var rebuiltReplay = Field<LevelRuntime>(level3, "_runtime")!;
        Check(!ReferenceEquals(rebuiltReplay, runtime3), "replay 1-1 in-scene rebuild created a new LevelRuntime");
        Check(rebuiltReplay.ChooserDecision?.RetailSeedsAvailable == 9 &&
              rebuiltReplay.ChooserDecision?.Policy == SeedChooserPolicyKind.UnlockCount,
            $"replay 1-1 in-scene rebuild reads persisted unfinished flag: retail={rebuiltReplay.ChooserDecision?.RetailSeedsAvailable} policy={rebuiltReplay.ChooserDecision?.PolicyName}");
        await CloseAsync(level3);

        // Re-read once more after all scene reloads: nothing reverted or flipped the flag.
        var finalProfile = ReadPersisted(profilePath);
        Check(!finalProfile.Finished && finalProfile.Level == 11,
            $"after 1-10 reload/restart cycles file still AdventureFinished={finalProfile.Finished} Level={finalProfile.Level}");

        // The natural 1-10 win leaves the saved profile unfinished, so a following 2-1 boot must
        // restore the original grave placement seed and rows (not the finishedAdventure+101 stream).
        await ScenarioGraveSeedAfter110Async(profilePath);
    }

    private async Task ScenarioGraveSeedAfter110Async(string profilePath)
    {
        GD.Print("R41 B14 PHASE 2-1-grave-rng-after-natural-1-10-win");
        var persisted = ReadPersisted(profilePath);
        var stored = UserProfileStore.LoadOrCreate();
        Check(persisted.Found && !persisted.Finished && persisted.Level == 11 && !stored.AdventureFinished,
            $"profile saved by 1-10 before 2-1 boot: fileFinished={persisted.Finished} storeFinished={stored.AdventureFinished} Level={persisted.Level}");
        var seedFromPersisted = GravePlacementRules.LevelRandSeed(BoardSeed, 11, 0, persisted.Finished ? 1 : 0);
        Check(seedFromPersisted == 20261224u,
            $"2-1 level RNG seed after natural 1-10 win = {seedFromPersisted} (original unfinished seed 20261224)");
        var data = GameDataLoader.LoadEmbedded();
        var plan21 = LevelInterpreter.Interpret(data.GetLevel(11), data);
        var expected = GravePlacementRules.Place(plan21.Graves, plan21.Rows, new Mt19937(seedFromPersisted), new Mt19937(BoardSeed));
        var expectedRows = string.Join(";", expected.Select(grave => $"{grave.Column}:{grave.Row}"));
        var (level, runtime) = await BootToBattleAsync("2-1", profilePath);
        var actualRows = string.Join(";", runtime.Graves.Select(grave => $"{grave.Column}:{grave.Row}"));
        GD.Print($"R41 B14 2-1 runtime graves after 1-10: seed={seedFromPersisted} rows=[{actualRows}] expected=[{expectedRows}] finished={UserProfileStore.LoadOrCreate().AdventureFinished}");
        Check(runtime.Phase == LevelPhase.Battle && runtime.Plan.Id == "2-1" && runtime.GraveCount == 4 &&
            runtime.DaveVariantId == "first-201" && runtime.DaveShiftTicks == 2500 && runtime.BattleStartTick == 11880,
            $"2-1 boots to Dave first-201 shifted Battle (11880) after saved 1-10 win: phase={runtime.Phase} id={runtime.Plan.Id} graves={runtime.GraveCount} variant={runtime.DaveVariantId} shift={runtime.DaveShiftTicks} battleStart={runtime.BattleStartTick}");
        Check(actualRows == expectedRows && actualRows == "6:3;7:4;8:1;8:4",
            $"2-1 runtime grave rows after natural 1-10 win: actual=[{actualRows}] expected=[{expectedRows}]");

        var staleSeed = GravePlacementRules.LevelRandSeed(BoardSeed, 11, 0, 1);
        var stale = GravePlacementRules.Place(plan21.Graves, plan21.Rows, new Mt19937(staleSeed), new Mt19937(BoardSeed));
        var staleRows = string.Join(";", stale.Select(grave => $"{grave.Column}:{grave.Row}"));
        Check(staleSeed == 20261325u && staleRows == "6:0;7:0;8:4;8:0" && actualRows != staleRows,
            $"2-1 runtime rows are not the stale finished-adventure rows (stale seed={staleSeed} rows=[{staleRows}])");
        var still = ReadPersisted(profilePath);
        Check(!still.Finished && still.Level == 11,
            $"2-1 boot leaves the 1-10-saved finished flag alone: Finished={still.Finished} Level={still.Level}");
        await CloseAsync(level);

        // Positive control with the same board seed and unlocks: a genuinely finished profile does
        // select the +101 level RNG stream (the rows the old 1-10 bug wrongly produced). This
        // proves the runtime assertions above are sensitive to the persisted flag rather than
        // passing for a constant list of rows.
        var controlUnlocks = UserProfileStore.LoadOrCreate().Unlocks.ToArray();
        var finishedPath = WriteLegacyProfile("finished-control-2-1", 11, true, controlUnlocks);
        var (controlLevel, controlRuntime) = await BootToBattleAsync("2-1", finishedPath);
        var controlRows = string.Join(";", controlRuntime.Graves.Select(grave => $"{grave.Column}:{grave.Row}"));
        Check(controlRuntime.Phase == LevelPhase.Battle && controlRuntime.Plan.Id == "2-1" && controlRows == staleRows,
            $"positive control finished=true profile on 2-1: rows=[{controlRows}] expected stale=[{staleRows}]");
        await CloseAsync(controlLevel);

        // F-05 natural new-profile path: from the 1-10 save state (Level=11, unfinished)
        // follow the data-driven nextLevel chain through 2-1..2-10. The first non-routable
        // destination is 3-1 (legacy v2), never 5-10; a real boot of that next stop must show
        // the pending/rebuild screen instead of creating a battle runtime.
        var naturalOrdinal = 11;
        var naturalVisited = new List<string>();
        while (LevelSceneRoute.IsImplemented(data.GetLevel(naturalOrdinal).Definition, data))
        {
            naturalVisited.Add(data.GetLevel(naturalOrdinal).Id);
            var nextId = data.GetLevel(naturalOrdinal).Definition.NextLevel;
            if (string.IsNullOrWhiteSpace(nextId))
                throw new InvalidOperationException($"natural route unexpectedly dead-ended at {data.GetLevel(naturalOrdinal).Id}");
            naturalOrdinal = data.GetLevel(naturalOrdinal + 1).Index;
        }
        var naturalExpected = Enumerable.Range(11, 10).Select(index => data.GetLevel(index).Id).ToArray();
        Check(naturalVisited.SequenceEqual(naturalExpected),
            $"natural unfinished profile chain after 2-1 graves visits [{string.Join(",", naturalVisited)}] (expected 2-1..2-10)");
        var naturalStopReason = LevelSceneRoute.GetUnsupportedReason(data.GetLevel(naturalOrdinal).Definition, data);
        Check(naturalOrdinal == 21 && data.GetLevel(21).Id == "3-1" &&
              !LevelSceneRoute.IsImplemented(data.GetLevel(21).Definition, data) && naturalStopReason is not null &&
              naturalStopReason.Contains("schemaVersion 2", StringComparison.Ordinal),
            $"natural chain stops at ordinal {naturalOrdinal} id={data.GetLevel(naturalOrdinal).Id} pending reason={naturalStopReason ?? "<null>"}");
        Check(!naturalVisited.Contains("5-10") && !LevelSceneRoute.IsImplemented("5-10", data),
            "natural new-profile path never selects/routes 5-10");
        var naturalProfile = WriteLegacyProfile("natural-after-2-10", naturalOrdinal, false, controlUnlocks);
        var naturalLevel = Boot(data.GetLevel(naturalOrdinal).Id, naturalProfile);
        await NextFrames(2);
        Check((bool?)RawField(naturalLevel, "_notMigrated") == true && Field<LevelRuntime>(naturalLevel, "_runtime") == null,
            $"natural next stop {data.GetLevel(naturalOrdinal).Id} opens the pending/rebuild screen, not a Battle runtime");
        await CloseAsync(naturalLevel);
    }

    private async Task ScenarioFinal510PendingRealBootAsync()
    {
        GD.Print("R41 B14 PHASE final-5-10-pending-real-boot");
        var data = GameDataLoader.LoadEmbedded();
        var allPlants = data.Plants.Select(plant => plant.Id).Distinct().ToArray();
        var profilePath = WriteLegacyProfile("before-5-10", 50, false, allPlants);
        var before = ReadPersisted(profilePath);
        Check(before.Found && !before.Finished && before.Level == 50,
            $"before 5-10 pending boot: file AdventureFinished={before.Finished} Level={before.Level} plants={allPlants.Length}");
        var level = Boot("5-10", profilePath);
        await NextFrames(2);
        Check((bool?)RawField(level, "_notMigrated") == true,
            "_notMigrated=true: real 5-10 startup enters the pending/rebuild screen");
        Check(Field<LevelRuntime>(level, "_runtime") == null,
            "real 5-10 startup builds no LevelRuntime (no Chooser/Battle)");
        Check(level.GetNodeOrNull<Node>("NotMigratedLayer") != null && RawField(level, "_notMigratedLayer") != null,
            "real 5-10 startup mounts NotMigratedLayer (rebuild screen), not StageLayer/battle layers");
        Check(RawField(level, "_plan") == null && RawField(level, "_stageLayer") == null,
            "pending 5-10 has no LevelPlan and no StageLayer");
        var afterBoot = ReadPersisted(profilePath);
        var afterStore = UserProfileStore.LoadOrCreate();
        Check(!afterBoot.Finished && !afterStore.AdventureFinished && afterBoot.Level == 50 && afterStore.Level == 50,
            $"pending 5-10 boot leaves profile untouched: fileFinished={afterBoot.Finished} storeFinished={afterStore.AdventureFinished} fileLevel={afterBoot.Level} storeLevel={afterStore.Level}");
        await NextFrames(5);
        Check((bool?)RawField(level, "_notMigrated") == true && Field<LevelRuntime>(level, "_runtime") == null,
            "after 5 more frames real 5-10 remains pending (no delayed Battle entry)");
        await CloseAsync(level);
    }

    private async Task ScenarioFinal510CompletionSettlementAsync()
    {
        GD.Print("R41 B14 PHASE final-5-10-direct-completion-settlement");
        var data = GameDataLoader.LoadEmbedded();
        var allPlants = data.Plants.Select(plant => plant.Id).Distinct().ToArray();
        var final = data.GetLevel(50).Definition;
        var profilePath = WriteLegacyProfile("final-5-10-direct-settlement", 50, false, allPlants);
        var level = Boot("5-10", profilePath);
        await NextFrames(2);
        Check((bool?)RawField(level, "_notMigrated") == true && Field<LevelRuntime>(level, "_runtime") == null,
            "5-10 settlement fixture starts on the pending screen with no real runtime");
        Check(RawField(level, "_definition") == null,
            "route gate returned before assigning _definition; direct settlement injects final data only");
        Check(final.Reward == null,
            "5-10 data remains reward-less (no drop packet); completion is completion.finishesAdventure metadata");
        var beforeAward = UserProfileStore.LoadOrCreate();
        Check(!beforeAward.AdventureFinished && beforeAward.Level == 50,
            $"before 5-10 direct settlement store: AdventureFinished={beforeAward.AdventureFinished} Level={beforeAward.Level}");

        // Isolated direct settlement: exercise the production PersistLevelCompletion writer with
        // the real final definition, deliberately bypassing only the route gate. No LevelRuntime
        // is built and no Battle flow runs for 5-10.
        typeof(LevelScene).GetField("_definition", Flags)!.SetValue(level, final);
        var persisted = (bool)(Call(level, "PersistLevelCompletion", "r56-direct-settlement") ?? false);
        Check(persisted, "direct PersistLevelCompletion on real 5-10 data returned true");
        Check((bool?)RawField(level, "_awardCompletionPersisted") == true && (bool?)RawField(level, "_awardSaveFailed") == false,
            "direct settlement set _awardCompletionPersisted=true and _awardSaveFailed=false");
        Check(Field<LevelRuntime>(level, "_runtime") == null,
            "direct settlement created/left no LevelRuntime (5-10 stayed pending)");
        var after = ReadPersisted(profilePath);
        var afterStore = UserProfileStore.LoadOrCreate();
        GD.Print($"R41 B14 FINAL 5-10 after direct settlement: rawFinished={after.Finished} storeFinished={afterStore.AdventureFinished} rawLevel={after.Level} storeLevel={afterStore.Level} unlocks={after.Unlocks.Count} savedLevel={RawField(level, "_awardSavedLevel")} nextId='{RawField(level, "_awardNextLevelId")}'");
        Check(after.Found && after.Finished, "profile FILE after direct final 5-10 settlement: AdventureFinished=true (raw JsonDocument)");
        Check(after.Level == 50, $"profile FILE after direct final 5-10 settlement keeps normalized Level={after.Level} (50)");
        Check(afterStore.AdventureFinished && afterStore.Level == 50,
            $"reload after direct final 5-10 settlement: AdventureFinished={afterStore.AdventureFinished} Level={afterStore.Level}");
        Check(allPlants.All(id => after.Unlocks.Contains(id, StringComparer.OrdinalIgnoreCase)),
            $"profile FILE after final settlement keeps all earlier unlocks ({after.Unlocks.Count})");
        Check((string?)RawField(level, "_awardNextLevelId") == string.Empty && (int?)RawField(level, "_awardSavedLevel") == 50,
            $"final settlement nextId='{RawField(level, "_awardNextLevelId")}' savedLevel={RawField(level, "_awardSavedLevel")}");
        var snapshot = new SeedChooserProfile
        {
            Unlocks = afterStore.Unlocks.ToArray(),
            AdventureFinished = afterStore.AdventureFinished,
            Purchases = afterStore.Purchases,
            Level = afterStore.Level,
        };
        var policyAfter = SeedChooserPolicy.Evaluate(data, data.GetLevel(1).Definition, snapshot);
        Check(policyAfter.Policy == SeedChooserPolicyKind.UnlockCount && policyAfter.RetailSeedsAvailable == 49,
            $"finished profile policy after final settlement: policy={policyAfter.PolicyName} retail={policyAfter.RetailSeedsAvailable} (49)");
        await CloseAsync(level);

        // Fresh real LevelScene boot after settlement: finished=true cannot bypass the capability gate.
        var level2 = Boot("5-10", profilePath);
        await NextFrames(2);
        Check((bool?)RawField(level2, "_notMigrated") == true && Field<LevelRuntime>(level2, "_runtime") == null,
            "fresh real 5-10 boot after settlement still shows pending/rebuild (no Battle with finished=true)");
        var afterBoot = UserProfileStore.LoadOrCreate();
        Check(afterBoot.AdventureFinished,
            $"fresh 5-10 pending boot after settlement re-reads persisted AdventureFinished={afterBoot.AdventureFinished}");
        var finalProfile = ReadPersisted(profilePath);
        Check(finalProfile.Finished && finalProfile.Level == 50,
            $"after 5-10 settlement + reload cycles file still AdventureFinished={finalProfile.Finished} Level={finalProfile.Level}");
        await CloseAsync(level2);
    }

    private async Task ScenarioNonFinalRealWinAsync()
    {
        GD.Print("R41 B14 PHASE 1-1-real-win-not-finished");
        var profilePath = WriteLegacyProfile("real-win-1-1", 1, false);
        var (level, runtime) = await BootToBattleAsync("1-1", profilePath);
        Check(runtime.Phase == LevelPhase.Battle && runtime.ChooserDecision != null,
            $"1-1 boots to Battle with a policy decision (phase={runtime.Phase})");
        Check(runtime.ChooserDecision!.RetailSeedsAvailable == 1,
            $"1-1 before win retailAvailable={runtime.ChooserDecision.RetailSeedsAvailable} (AdventureFinished=false)");
        Check(runtime.StartLevelAwardForTest(400f, 240f) && runtime.CollectLevelAward(),
            "1-1 real award flow started and collected");
        var steps = 0;
        while (runtime.Phase == LevelPhase.Battle && steps < 5000)
        {
            runtime.Step();
            steps++;
        }
        Check(runtime.Phase == LevelPhase.Won, $"1-1 award flow reached Won after {steps} Steps");
        await NextFrames(3);
        Check((bool?)RawField(level, "_awardCompletionPersisted") == true,
            "1-1 real Won persisted completion through LevelScene._Process");
        var raw = ReadPersisted(profilePath);
        var reloaded = UserProfileStore.LoadOrCreate();
        Check(!raw.Finished && !reloaded.AdventureFinished,
            $"1-1 real Won: AdventureFinished stays false on disk+reload (raw={raw.Finished}, reload={reloaded.AdventureFinished})");
        Check(raw.Level == 2 && reloaded.Level == 2 &&
              raw.Unlocks.Contains("SUNFLOWER", StringComparer.OrdinalIgnoreCase),
            $"1-1 real Won: Level 1->{raw.Level} and reward SUNFLOWER persisted (unlocks=[{UnlockSummary(raw.Unlocks)}])");
        await CloseAsync(level);
    }

    private async Task ScenarioEarlierLevelsUnaffectedAsync()
    {
        GD.Print("R41 B14 PHASE 1-1..1-9-unaffected");
        var data = GameDataLoader.LoadEmbedded();
        for (var n = 1; n <= 9; n++)
        {
            var levelId = $"1-{n}";
            var definition = data.GetLevel(n).Definition;
            var profilePath = WriteLegacyProfile($"before-{levelId}", n, false, "SUNFLOWER");
            var (level, runtime) = await BootToBattleAsync(levelId, profilePath);
            var persisted = (bool)(Call(level, "PersistLevelCompletion", "r41-probe") ?? false);
            var raw = ReadPersisted(profilePath);
            var reloaded = UserProfileStore.LoadOrCreate();
            var expectedRewards = definition.Reward?.GetUnlockIds() ?? Array.Empty<string>();
            var expectedLevel = n + 1;
            Check(persisted, $"{levelId}: PersistLevelCompletion returned true");
            Check(!raw.Finished && !reloaded.AdventureFinished,
                $"{levelId}: AdventureFinished stays false on disk+reload (raw={raw.Finished}, reload={reloaded.AdventureFinished})");
            Check(raw.Level == expectedLevel && reloaded.Level == expectedLevel,
                $"{levelId}: Level still advances {n}->{raw.Level} (expected {expectedLevel})");
            Check(expectedRewards.All(id => raw.Unlocks.Contains(id, StringComparer.OrdinalIgnoreCase)),
                $"{levelId}: reward unlocks [{string.Join(",", expectedRewards)}] present (unlocks=[{UnlockSummary(raw.Unlocks)}])");
            await CloseAsync(level);
        }
    }
}
