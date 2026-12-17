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

namespace PVZGodotZP.Dev;

/// <summary>
/// r55 F-02 probe: real LevelScene/LevelRuntime for daytime conveyor (1-10) and
/// wallnut-bowling (1-5). Board::Initialize must still consume 425 + Rand(276) on those
/// non-night stages (r53: countdown 523 / 438 with seed 20261213), while UsesSkySun
/// remains false so no sky sun is ever scheduled or spawned. Night 2-x plans must not
/// roll the countdown RNG at all (runtime evidence in NightTerrainR54Probe).
/// </summary>
public partial class SkySunRngR55Probe : Node
{
    private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;
    private const uint Seed = 20261213u;
    private string _outDir = "work/skysun-r55";
    private int _passed;
    private int _failed;
    private bool _finished;

    private static object? RawField(object target, string name) =>
        target.GetType().GetField(name, Flags)?.GetValue(target);

    private static T? Field<T>(object target, string name) where T : class => RawField(target, name) as T;

    private static void SetField(object target, string name, object? value)
    {
        var field = target.GetType().GetField(name, Flags) ?? throw new InvalidOperationException($"field {name} missing");
        field.SetValue(target, value);
    }

    private static string AbsolutePath(string path) => Path.IsPathRooted(path)
        ? Path.GetFullPath(path)
        : Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), path));

    public override void _Ready()
    {
        ProcessPriority = 100;
        foreach (var raw in OS.GetCmdlineUserArgs())
            if (raw.StartsWith("--skysun-out=", StringComparison.Ordinal))
                _outDir = raw["--skysun-out=".Length..];
        _outDir = _outDir.Replace('\\', '/');
        Directory.CreateDirectory(AbsolutePath(_outDir));
        Directory.CreateDirectory(AbsolutePath(Path.Combine(_outDir, "profiles")));
        GD.Print($"R55 SKY PROBE start out={_outDir} display={DisplayServer.GetName()}");
        _ = RunAsync();
    }

    private void Check(string name, bool condition, string detail = "")
    {
        if (condition)
        {
            _passed++;
            GD.Print("R55 SKY PASS " + name + (detail.Length > 0 ? " detail=" + detail : string.Empty));
        }
        else
        {
            _failed++;
            GD.PrintErr("R55 SKY FAIL " + name + " detail=" + detail);
        }
    }

    private async Task NextFrames(int count = 1)
    {
        for (var i = 0; i < count; i++)
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    private void Finish()
    {
        if (_finished) return;
        _finished = true;
        GD.Print($"R55 SKY SUMMARY checks={_passed + _failed} pass={_passed} fail={_failed}");
        GetTree().Quit(_failed == 0 ? 0 : 1);
    }

    private string WriteProfile(string fileName, int level)
    {
        var data = GameDataLoader.LoadEmbedded();
        var unlocks = data.Plants.Select(plant => plant.Id).Append("SHOVEL").Distinct().ToList();
        var payload = new Dictionary<string, object?>
        {
            ["Name"] = "SkySunR55Probe",
            ["Language"] = "en",
            ["Level"] = level,
            ["Unlocks"] = unlocks,
            ["AdventureFinished"] = false,
            ["Purchases"] = 0,
        };
        var path = Path.Combine(AbsolutePath(Path.Combine(_outDir, "profiles")), fileName + ".json");
        File.WriteAllText(path, JsonSerializer.Serialize(payload, new JsonSerializerOptions { WriteIndented = true }));
        return path;
    }

    private async Task<(LevelScene Level, LevelRuntime Runtime)> BootAsync(string levelId, int profileLevel)
    {
        OS.SetEnvironment("PVZ_PROFILE_PATH", WriteProfile("profile_" + levelId.Replace('-', '_'), profileLevel));
        Engine.TimeScale = 0.0;
        GetTree().Paused = false;
        var packed = GD.Load<PackedScene>("res://src/Scenes/LevelScene.tscn")
                     ?? throw new InvalidOperationException("LevelScene.tscn missing");
        var level = packed.Instantiate<LevelScene>();
        typeof(LevelScene).GetField("_levelId", Flags)!.SetValue(level, levelId);
        typeof(LevelScene).GetField("_seed", Flags)!.SetValue(level, Seed);
        AddChild(level);
        await NextFrames(2);
        var runtime = Field<LevelRuntime>(level, "_runtime") ?? throw new InvalidOperationException("LevelRuntime missing");
        return (level, runtime);
    }

    private void VerifyStaticPlans()
    {
        var data = GameDataLoader.LoadEmbedded();

        var plan15 = LevelInterpreter.Interpret(data.GetLevel(5).Definition, data);
        Check("plan 1-5 is day wallnut_bowling with initial sky-roll enabled",
            plan15.Id == "1-5" && plan15.Terrain == TerrainKind.Day && plan15.MinigameMode == "wallnut_bowling" &&
            plan15.RollsInitialSkySun && plan15.SkySunEnabled,
            $"terrain={plan15.Terrain} mode={plan15.MinigameMode} roll={plan15.RollsInitialSkySun} sky={plan15.SkySunEnabled}");

        var plan110 = LevelInterpreter.Interpret(data.GetLevel(10).Definition, data);
        Check("plan 1-10 is day conveyor with initial sky-roll enabled",
            plan110.Id == "1-10" && plan110.Terrain == TerrainKind.Day && plan110.CardSelection == CardSelectionMode.Conveyor &&
            plan110.RollsInitialSkySun && plan110.SkySunEnabled,
            $"terrain={plan110.Terrain} selection={plan110.CardSelection} roll={plan110.RollsInitialSkySun} sky={plan110.SkySunEnabled}");

        var nightOk = true;
        var nightDetail = new List<string>();
        for (var index = 11; index <= 20; index++)
        {
            var plan = LevelInterpreter.Interpret(data.GetLevel(index).Definition, data);
            nightOk &= plan.Terrain == TerrainKind.Night && !plan.RollsInitialSkySun && !plan.SkySunEnabled;
            nightDetail.Add($"{plan.Id}:{plan.RollsInitialSkySun}/{plan.SkySunEnabled}");
        }
        Check("plans 2-1..2-10 are night and do not roll/spawn sky sun", nightOk, string.Join(",", nightDetail));

        var terrainExpectations = new (int Index, string Id, TerrainKind Terrain, bool NightLike)[]
        {
            (1, "1-1", TerrainKind.Day, false),
            (31, "4-1", TerrainKind.Fog, true),
            (21, "3-1", TerrainKind.Pool, false),
            (41, "5-1", TerrainKind.Roof, false),
        };
        foreach (var expectation in terrainExpectations)
        {
            var plan = LevelInterpreter.Interpret(data.GetLevel(expectation.Index).Definition, data);
            var shouldRoll = !expectation.NightLike;
            Check($"plan {expectation.Id} {expectation.Terrain}: original StageIsNight roll={shouldRoll}",
                plan.Id == expectation.Id && plan.Terrain == expectation.Terrain &&
                plan.RollsInitialSkySun == shouldRoll && plan.SkySunEnabled == shouldRoll,
                $"roll={plan.RollsInitialSkySun} sky={plan.SkySunEnabled}");
        }
    }

    private async Task VerifyDayLevelAsync(string levelId, int profileLevel, int r53Countdown, bool checkFirstConveyorCard)
    {
        var (level, rt) = await BootAsync(levelId, profileLevel);
        try
        {
            Check($"{levelId} boots intro", rt.Phase == LevelPhase.Intro && rt.TimelineTick == 0 && rt.Plan.RollsInitialSkySun,
                $"phase={rt.Phase} tick={rt.TimelineTick} roll={rt.Plan.RollsInitialSkySun}");
            var rng = rt.Rng;
            var guard = 0;
            var expectedCountdown = -1;
            var expectedAfterHash = 0UL;
            var hashBefore = 0UL;
            while (rt.Phase != LevelPhase.Battle && guard++ < 50000)
            {
                if (rt.Phase == LevelPhase.Chooser)
                    throw new InvalidOperationException($"unexpected chooser for {levelId}");
                // r67: first-run 1-5 freezes Intro on Dave dialogue/shovel tutorial. The
                // documented dev helper only advances the private Dave script; it must not
                // draw shared board RNG, so the countdown oracle below still sees the next draw.
                if (rt.Phase == LevelPhase.Intro && rt.DaveTimelineFrozen)
                {
                    rt.DevSkipDaveToIdle();
                    continue;
                }
                // Advance a private clone by exactly the one Initialize draw so the live
                // stream must match both its next countdown and its post-draw state hash.
                hashBefore = rng.StateHash();
                var oracle = rng.Clone();
                expectedCountdown = oracle.NextRange(425, 701);
                expectedAfterHash = oracle.StateHash();
                rt.Step();
            }
            Check($"{levelId} reaches battle", rt.Phase == LevelPhase.Battle, $"phase={rt.Phase} guard={guard} battleTick={rt.BattleTick}");
            if (rt.Phase != LevelPhase.Battle) return;
            if (levelId == "1-5")
                Check("1-5 Dave shovel tutorial completed; battle is on original shifted timeline 9050",
                    rt.DaveShiftTicks == 2500 && rt.DaveVariantId == "shovel-resume" && rt.DaveTutorialState == 18 &&
                    rt.IntroEndTick == 8500 && rt.BattleStartTick == 9050 && rt.TimelineTick == 9050 && !rt.ReadySetPlantEnabled,
                    $"variant={rt.DaveVariantId} shift={rt.DaveShiftTicks} tutorial={rt.DaveTutorialState} introEnd={rt.IntroEndTick} battleStart={rt.BattleStartTick} timeline={rt.TimelineTick} ready={rt.ReadySetPlantEnabled}");
            GD.Print($"R55 SKY {levelId} init countdown={rt.SkySunCountdown} expected={expectedCountdown} r53={r53Countdown} seed={Seed} hashBefore={hashBefore:X} after={rng.StateHash():X} expectedAfter={expectedAfterHash:X} usesSkySun={rt.UsesSkySun} roll={rt.Plan.RollsInitialSkySun}");
            Check($"{levelId} initial countdown matches post-tutorial baseline ({r53Countdown}) for seed {Seed}",
                rt.SkySunCountdown == r53Countdown && expectedCountdown == r53Countdown,
                $"actual={rt.SkySunCountdown} oracle={expectedCountdown} expected={r53Countdown}");
            Check($"{levelId} battle init consumed exactly one Rand(276) draw",
                hashBefore != 0 && rng.StateHash() == expectedAfterHash && rng.StateHash() != hashBefore,
                $"before={hashBefore:X} after={rng.StateHash():X} expectedAfter={expectedAfterHash:X}");
            Check($"{levelId} UsesSkySun=false despite initial countdown roll",
                !rt.UsesSkySun && rt.Plan.RollsInitialSkySun && rt.SkySunCountdown > 0,
                $"usesSkySun={rt.UsesSkySun} roll={rt.Plan.RollsInitialSkySun} countdown={rt.SkySunCountdown}");

            var battleStart = rt.BattleTick;
            var countdownAtBattle = rt.SkySunCountdown;
            if (checkFirstConveyorCard)
            {
                // Same probe-only quiet belt setup as r53's ConveyorR40Probe: park the next
                // normal wave so no spawn RNG interleaves with the first belt selection.
                // This makes the r53 baseline (CHERRY_BOMB at +200, countdown 523) comparable.
                SetField(rt, "_waveCountdown", 1_000_000_000);
                SetField(rt, "_waveCountdownStart", 1_000_000_000);
                for (var i = 0; i < 200 && rt.Phase == LevelPhase.Battle; i++) rt.Step();
                var first = rt.BattleCards.FirstOrDefault(card => card.FromConveyor);
                var firstId = first?.CardId ?? first?.SeedId ?? "<none>";
                Check($"{levelId} first conveyor card at +200 is r53 CHERRY_BOMB",
                    rt.BattleTick - battleStart >= 200 && firstId == "CHERRY_BOMB" && rt.BattleCards.Count == 1,
                    $"battleTick={rt.BattleTick} first={firstId} count={rt.BattleCards.Count} cards=[{string.Join(",", rt.BattleCards.Select(card => card.CardId))}]");
            }
            while (rt.BattleTick - battleStart < 1500 && rt.Phase == LevelPhase.Battle && guard++ < 100000)
                rt.Step();
            var skyFalling = rt.Suns.Count(sun => sun.Falling && !sun.FromPlant);
            Check($"{levelId} no sky sun generated or countdown decremented over 1500 ticks",
                rt.BattleTick - battleStart >= 1500 && !rt.UsesSkySun && rt.SkySunsFallen == 0 && skyFalling == 0 && rt.SkySunCountdown == countdownAtBattle,
                $"battleTick={rt.BattleTick} usesSkySun={rt.UsesSkySun} fallen={rt.SkySunsFallen} skyCoins={skyFalling} suns={rt.Suns.Count} countdown={rt.SkySunCountdown}/{countdownAtBattle}");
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
            VerifyStaticPlans();
            await VerifyDayLevelAsync("1-10", 10, 523, checkFirstConveyorCard: true);
            // r67: first-adventure 1-5 runs the original Dave/shovel tutorial first; its real
            // shared-RNG consumption moves the post-tutorial sky-sun countdown from the r53
            // no-tutorial baseline 438 to 648 (the live state and independent pre-battle oracle
            // below still have to agree exactly, as for every other level).
            await VerifyDayLevelAsync("1-5", 5, 648, checkFirstConveyorCard: false);
        }
        catch (Exception exception)
        {
            _failed++;
            GD.PrintErr("R55 SKY EXCEPTION " + exception);
        }
        Finish();
    }
}
