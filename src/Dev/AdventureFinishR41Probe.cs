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
/// r41 B14 probe: completion.finishesAdventure is generic level data (only 1-10 opts in).
/// Boots the real LevelScene with temporary profiles (PVZ_PROFILE_PATH), reaches Won through the
/// real runtime award flow (StartLevelAwardForTest → CollectLevelAward → 600 ticks → Won), then
/// checks that LevelScene._Process persisted AdventureFinished=true alongside Level/Unlocks,
/// that the value survives a disk reload, an in-scene rebuild and a fresh LevelScene boot, that
/// SeedChooserPolicy sees RetailSeedsAvailable=49 while the product-default unlock-count policy
/// is unchanged, and that PersistLevelCompletion on 1-1..1-9 never sets AdventureFinished.
/// Run:
///   godot --path . --resolution 800x600 --fixed-fps 60 -- --scene=res://src/Dev/AdventureFinishR41Probe.tscn
///       --auto-chooser --mute
/// </summary>
public partial class AdventureFinishR41Probe : Node
{
    private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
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

    private (LevelScene Level, LevelRuntime Runtime) Boot(string levelId, string profilePath)
    {
        OS.SetEnvironment("PVZ_PROFILE_PATH", profilePath);
        Engine.TimeScale = 1.0;
        var packed = GD.Load<PackedScene>("res://src/Scenes/LevelScene.tscn")
                     ?? throw new InvalidOperationException("LevelScene.tscn missing");
        var level = packed.Instantiate<LevelScene>();
        typeof(LevelScene).GetField("_levelId", Flags)!.SetValue(level, levelId);
        AddChild(level);
        var runtime = Field<LevelRuntime>(level, "_runtime")
                      ?? throw new InvalidOperationException("LevelScene._runtime missing");
        return (level, runtime);
    }

    private async Task<(LevelScene Level, LevelRuntime Runtime)> BootToBattleAsync(string levelId, string profilePath)
    {
        var (level, runtime) = Boot(levelId, profilePath);
        var guard = 0;
        while (runtime.Phase != LevelPhase.Battle && guard++ < 5000)
            await NextFrames(1);
        if (runtime.Phase != LevelPhase.Battle)
            throw new InvalidOperationException($"level {levelId} never reached Battle (phase={runtime.Phase})");
        Engine.TimeScale = 0.0;
        await NextFrames(2);
        GD.Print($"R41 B14 BOOT level={levelId} phase={runtime.Phase} battleTick={runtime.BattleTick} " +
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
            await ScenarioFinalLevelWinAndReloadAsync();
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
        Check(flagged.SequenceEqual(new[] { "1-10" }),
            $"embedded levels with completion.finishesAdventure=true: [{string.Join(",", flagged)}] (expected only 1-10)");
        for (var n = 1; n <= 9; n++)
        {
            var completion = data.GetLevel(n).Definition.Completion;
            Check(completion == null || !completion.FinishesAdventure, $"1-{n} has no finishesAdventure=true");
        }
        Check(data.GetLevel(10).Definition.Completion?.FinishesAdventure == true,
            "1-10 JSON carries completion.finishesAdventure=true");
        Check(SeedChooserPolicy.DefaultPolicyName == "unlock-count",
            "product default SeedChooserPolicy remains unlock-count");
    }

    private async Task ScenarioFinalLevelWinAndReloadAsync()
    {
        GD.Print("R41 B14 PHASE final-level-1-10-win");
        var preUnlocks = new[]
        {
            "SUNFLOWER", "CHERRY_BOMB", "WALL_NUT", "SHOVEL", "POTATO_MINE",
            "SNOW_PEA", "CHOMPER", "REPEATER",
        };
        var profilePath = WriteLegacyProfile("before-1-10", 10, false, preUnlocks);
        var before = ReadPersisted(profilePath);
        Check(before.Found && !before.Finished && before.Level == 10,
            $"before clear: file AdventureFinished={before.Finished} Level={before.Level}");

        var (level, runtime) = await BootToBattleAsync("1-10", profilePath);
        // 1-10 is a conveyor board: LevelRuntime has no SeedChooserDecision by design. Evaluate
        // the same persisted-profile snapshot through SeedChooserPolicy directly instead.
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

        // Real award flow: drop the final seed packet, collect it, run the 600-tick collect
        // animation to CompleteLevel → Phase=Won. TimeScale is 0 so only our Steps advance.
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

        // LevelScene._Process detects Won and calls PersistLevelCompletion('won'); two frames later
        // the file/store must already show the completion before any NEXT LEVEL click.
        await NextFrames(3);
        Check((bool?)RawField(level, "_awardCompletionPersisted") == true,
            "LevelScene._Process persisted completion on Won without any NEXT LEVEL click");
        Check((bool?)RawField(level, "_awardSaveFailed") == false, "_awardSaveFailed=false");
        Check((int?)RawField(level, "_awardSavedLevel") == 11,
            $"_awardSavedLevel={RawField(level, "_awardSavedLevel")} (nextLevel 2-1 index 11, unchanged)");
        Check((string?)RawField(level, "_awardNextLevelId") == "2-1",
            $"_awardNextLevelId={RawField(level, "_awardNextLevelId")}");

        var after = ReadPersisted(profilePath);
        GD.Print($"R41 B14 PROFILE after-win finished={after.Finished} level={after.Level} unlocks=[{UnlockSummary(after.Unlocks)}]");
        Check(after.Finished, "profile FILE after win: AdventureFinished=true (raw JsonDocument)");
        Check(after.Level == 11, $"profile FILE after win: Level={after.Level} (2-1 ordinal 11)");
        Check(after.Unlocks.Contains("PUFF_SHROOM", StringComparer.OrdinalIgnoreCase),
            "profile FILE after win: reward PUFF_SHROOM added to Unlocks");
        Check(preUnlocks.All(id => after.Unlocks.Contains(id, StringComparer.OrdinalIgnoreCase)),
            $"profile FILE after win keeps all earlier unlocks: [{UnlockSummary(after.Unlocks)}]");

        // Disk reload (new LoadOrCreate call reads the saved roster again).
        var reloaded = UserProfileStore.LoadOrCreate();
        Check(reloaded.AdventureFinished, $"reload: AdventureFinished={reloaded.AdventureFinished}");
        Check(reloaded.Level == 11 && reloaded.Unlocks.Contains("PUFF_SHROOM", StringComparer.OrdinalIgnoreCase),
            $"reload: Level={reloaded.Level} Unlocks=[{UnlockSummary(reloaded.Unlocks)}]");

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
            $"reloaded profile default policy={defaultAfter.PolicyName} (product default unchanged)");
        Check(defaultAfter.RetailSeedsAvailable == 49,
            $"reloaded finished profile: RetailSeedsAvailable={defaultAfter.RetailSeedsAvailable} (original GetSeedsAvailable 49)");
        Check(defaultAfter.Pool.Count == 9 && defaultAfter.ShowChooser && defaultAfter.Required == 6,
            $"default unlock-count pool stays starter+Unlocks: pool={defaultAfter.Pool.Count} show={defaultAfter.ShowChooser} required={defaultAfter.Required}");
        Check(defaultAfter.Pool.Contains("PUFF_SHROOM", StringComparer.OrdinalIgnoreCase) && defaultAfter.Pool.Count != 49,
            "default unlock-count pool includes PUFF_SHROOM but is not forced to all 49 (policy not changed)");
        var firstTimeAfter = SeedChooserPolicy.Evaluate(data, data.GetLevel(1).Definition, snapshot, SeedChooserPolicyKind.FirstTime);
        Check(firstTimeAfter.ShowChooser && firstTimeAfter.RetailSeedsAvailable == 49,
            $"first-time replay of 1-1 with finished profile: show={firstTimeAfter.ShowChooser} retail={firstTimeAfter.RetailSeedsAvailable}");

        // In-scene rebuild after Won (the RebuildActorsAndRuntime path used by selftests/restart
        // logic): the new runtime reads the profile from disk again.
        Call(level, "RebuildActorsAndRuntime");
        await NextFrames(2);
        var rebuilt = Field<LevelRuntime>(level, "_runtime")!;
        Check(!ReferenceEquals(rebuilt, runtime), "in-scene rebuild created a new LevelRuntime");
        Check((bool?)RawField(level, "_awardCompletionPersisted") == false,
            "in-scene rebuild reset _awardCompletionPersisted for the replayed level");
        var afterRebuild = UserProfileStore.LoadOrCreate();
        Check(afterRebuild.AdventureFinished,
            $"in-scene rebuild re-reads persisted profile: AdventureFinished={afterRebuild.AdventureFinished}");
        Check(rebuilt.Phase != LevelPhase.Won, $"rebuilt 1-10 runtime starts a fresh run (phase={rebuilt.Phase})");
        await CloseAsync(level);

        // Fresh scene instance = reload after restarting the game.
        var (level2, runtime2) = await BootToBattleAsync("1-10", profilePath);
        Check(runtime2.Phase == LevelPhase.Battle, $"fresh 1-10 boot after reload reached Battle (phase={runtime2.Phase})");
        var afterBootStore = UserProfileStore.LoadOrCreate();
        Check(afterBootStore.AdventureFinished && afterBootStore.Level == 11,
            $"fresh 1-10 boot after reload: AdventureFinished={afterBootStore.AdventureFinished} Level={afterBootStore.Level}");
        await CloseAsync(level2);

        // Replay 1-1 with the reloaded finished profile through a real LevelScene boot.
        var (level3, runtime3) = await BootToBattleAsync("1-1", profilePath);
        var replayDecision = runtime3.ChooserDecision;
        Check(replayDecision != null && replayDecision.RetailSeedsAvailable == 49,
            $"reloaded finished profile replay 1-1: retailAvailable={replayDecision?.RetailSeedsAvailable}");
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
        Check(rebuiltReplay.ChooserDecision?.RetailSeedsAvailable == 49 &&
              rebuiltReplay.ChooserDecision?.Policy == SeedChooserPolicyKind.UnlockCount,
            $"replay 1-1 in-scene rebuild reads persisted flag: retail={rebuiltReplay.ChooserDecision?.RetailSeedsAvailable} policy={rebuiltReplay.ChooserDecision?.PolicyName}");
        await CloseAsync(level3);

        // Re-read once more after all scene reloads: nothing reverted the flag.
        var finalProfile = ReadPersisted(profilePath);
        Check(finalProfile.Finished && finalProfile.Level == 11,
            $"after reload/restart cycles file still AdventureFinished={finalProfile.Finished} Level={finalProfile.Level}");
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
