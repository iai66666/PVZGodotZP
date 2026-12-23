using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Threading.Tasks;
using Godot;
using PVZGodotZP.Level;
using PVZGodotZP.UI.Audio;

namespace PVZGodotZP.Dev;

/// <summary>
/// r52 acceptance probe for the opening timeline and intro preview music.
/// Boots the real LevelScene for shipped level data and drives the real 100 Hz runtime Step():
/// - 1-1 / 1-2 / 1-6: phase boundaries, first wave BattleTick and wall-clock Step count;
/// - 1-5: actual preview and battle music requests + AudioDirector current tune.
/// Run: Godot_v4.8-stable_mono_win64_console.exe --headless --path . \
///   --scene=res://src/Dev/EarlyMusicR52Probe.tscn --r52-out=work/early-music-r52
/// </summary>
public partial class EarlyMusicR52Probe : Node
{
    private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    private string _outDir = "work/early-music-r52";
    private int _checks;
    private int _failures;

    private static T? Field<T>(object target, string name) where T : class =>
        target.GetType().GetField(name, Flags)?.GetValue(target) as T;

    private string AbsolutePath(string path) => Path.IsPathRooted(path)
        ? Path.GetFullPath(path)
        : Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), path));

    public override void _Ready()
    {
        foreach (var raw in OS.GetCmdlineUserArgs())
        {
            if (raw.StartsWith("--r52-out=", StringComparison.Ordinal)) _outDir = raw["--r52-out=".Length..];
        }
        _outDir = _outDir.Replace('\\', '/');
        Directory.CreateDirectory(AbsolutePath(Path.Combine(_outDir, "profiles")));
        GD.Print($"R52 EARLY MUSIC PROBE start out={_outDir} display={DisplayServer.GetName()}");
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
        if (condition) GD.Print($"R52 CHECK ok {message}");
        else { _failures++; GD.PrintErr($"R52 CHECK FAIL {message}"); }
    }

    private string WriteProfile(string levelId, int level, params string[] unlocks)
    {
        var path = Path.Combine(AbsolutePath(_outDir), "profiles", levelId + ".json");
        var payload = new Dictionary<string, object?>
        {
            ["Name"] = "Player",
            ["Language"] = "en",
            ["Level"] = level,
            ["Unlocks"] = unlocks,
            ["AdventureFinished"] = false,
        };
        File.WriteAllText(path, JsonSerializer.Serialize(payload, new JsonSerializerOptions { WriteIndented = true }));
        return path;
    }

    private async Task<(LevelScene Level, LevelRuntime Runtime, LevelAudioBridge Audio)> BootAsync(string levelId, string profilePath)
    {
        OS.SetEnvironment("PVZ_PROFILE_PATH", profilePath);
        Engine.TimeScale = 1.0;
        GetTree().Paused = false;
        var packed = GD.Load<PackedScene>("res://src/Scenes/LevelScene.tscn")
                     ?? throw new InvalidOperationException("LevelScene.tscn missing");
        var level = packed.Instantiate<LevelScene>();
        typeof(LevelScene).GetField("_levelId", Flags)!.SetValue(level, levelId);
        AddChild(level);
        var runtime = Field<LevelRuntime>(level, "_runtime") ?? throw new InvalidOperationException("LevelScene._runtime missing");
        var audio = Field<LevelAudioBridge>(level, "_audio") ?? throw new InvalidOperationException("LevelScene._audio missing");
        Engine.TimeScale = 0.0; // freeze real-time _Process; this probe calls runtime.Step() itself.
        await NextFrames(2);
        return (level, runtime, audio);
    }

    private async Task CloseAsync(LevelScene level)
    {
        Engine.TimeScale = 1.0;
        GetTree().Paused = false;
        level.QueueFree();
        await NextFrames(2);
    }

    private sealed class TimelineResult
    {
        public string Id = string.Empty;
        public int FirstCountdown;
        public int FirstCountdownReplay;
        public int IntroEnd;
        public int LawnEnd;
        public int ReadyStart;
        public int BattleStart;
        public int Steps;
        public int TickAtBoot;
        public int BattleTickFirstSpawn;
        public int OverallTickFirstSpawn;
        public double WallSecondsFirstSpawn;
        public double BattleSecondsFirstSpawn;
        public int CountdownAtReadyProbe;
        public int CountdownAtBattleStart;
        public int Spawned;
        public string PreviewTrack = string.Empty;
        public string BattleTrack = string.Empty;
        public double PreviewLoopOffset;
        public double PreviewStartAt;
        public double BattleLoopOffset;
        public string DirectorPreviewTrack = string.Empty;
        public string DirectorBattleTrack = string.Empty;
        public string PhaseLog = string.Empty;
    }

    private static string TrackOf(AudioDirector? director) => director?.CurrentMusic?.Track ?? string.Empty;

    private async Task<TimelineResult> MeasureAsync(string levelId, int levelNumber, params string[] unlocks)
    {
        var profile = WriteProfile(levelId, levelNumber, unlocks);
        var (level, runtime, audio) = await BootAsync(levelId, profile);
        var director = AudioDirector.Instance;
        var result = new TimelineResult
        {
            Id = levelId,
            FirstCountdown = runtime.Plan.Waves.FirstCountdownTicks,
            FirstCountdownReplay = runtime.Plan.Waves.FirstCountdownReplayTicks,
            IntroEnd = runtime.IntroEndTick,
            LawnEnd = runtime.LawnEndTick,
            ReadyStart = runtime.ReadySetPlantStartTick,
            BattleStart = runtime.BattleStartTick,
            PreviewTrack = audio.LastMusicTrack,
            PreviewLoopOffset = audio.LastMusicLoopOffset,
            PreviewStartAt = audio.LastMusicStartAt,
            DirectorPreviewTrack = TrackOf(director),
        };
        var startOverallTick = runtime.Tick;
        result.TickAtBoot = startOverallTick;
        var steps = 0;
        var sawReady = false;
        var sawBattle = false;
        var countdownAtReady = -1;
        var countdownAtBattle = -1;
        while (runtime.WaveIndex == 0 && steps < 30000 && runtime.Phase != LevelPhase.Won && runtime.Phase != LevelPhase.Lost)
        {
            // r67: first-run 1-5 starts the original Dave/shovel tutorial and freezes the
            // cutscene clock on dialogue. This probe measures opening music/timeline, not
            // tutorial input; consume the pending tutorial through the documented dev helper.
            if (runtime.Phase == LevelPhase.Intro && runtime.DaveTimelineFrozen)
            {
                runtime.DevSkipDaveToIdle();
                continue;
            }
            if (!sawReady && runtime.ReadySetPlantEnabled && runtime.Phase == LevelPhase.ReadySetPlant && steps > 0)
            {
                sawReady = true;
                countdownAtReady = runtime.WaveCountdown;
            }
            if (!sawBattle && runtime.Phase == LevelPhase.Battle && steps > 0)
            {
                // The first Explicit Step() that starts Battle leaves BattleTick at 0 (Battle is entered at the end of the Ready step).
                sawBattle = true;
                countdownAtBattle = runtime.WaveCountdown;
            }
            runtime.Step();
            steps++;
            if (!sawBattle && runtime.Phase == LevelPhase.Battle && runtime.BattleTick == 1)
            {
                sawBattle = true;
                countdownAtBattle = runtime.WaveCountdown;
            }
        }
        // If Battle started on the last Step and Tick never incremented again before the spawn check: loop above observed spawn below.
        result.Steps = steps;
        result.OverallTickFirstSpawn = runtime.Tick;
        result.BattleTickFirstSpawn = runtime.BattleTick;
        result.WallSecondsFirstSpawn = result.OverallTickFirstSpawn / 100.0;
        result.BattleSecondsFirstSpawn = runtime.BattleTick / 100.0;
        result.CountdownAtReadyProbe = countdownAtReady;
        result.CountdownAtBattleStart = countdownAtBattle;
        result.Spawned = runtime.WaveIndex;
        result.BattleTrack = audio.LastMusicTrack;
        result.BattleLoopOffset = audio.LastMusicLoopOffset;
        result.DirectorBattleTrack = TrackOf(director);
        result.PhaseLog = string.Join(" | ", runtime.PhaseLog);
        GD.Print($"R52 TIMELINE {JsonSerializer.Serialize(result, new JsonSerializerOptions { IncludeFields = true })}");
        GD.Print($"R52 TIMELINE HUMAN {levelId}: firstCountdown={result.FirstCountdown} replay={result.FirstCountdownReplay} " +
                 $"IntroEnd={result.IntroEnd}ms LawnEnd={result.LawnEnd}ms ReadyStart={result.ReadyStart}ms BattleStart={result.BattleStart}ms " +
                 $"battleTick@spawn={result.BattleTickFirstSpawn} overallTick@spawn={result.OverallTickFirstSpawn} bootTick={result.TickAtBoot} explicitSteps={result.Steps} " +
                $"wall={result.WallSecondsFirstSpawn:F2}s (battle countdown {result.BattleSecondsFirstSpawn:F2}s) spawned={result.Spawned} preview={result.PreviewTrack} battle={result.BattleTrack}");
        await CloseAsync(level);
        return result;
    }

    private async Task RunAsync()
    {
        try
        {
            var r11 = await MeasureAsync("1-1", 1);
            var r12 = await MeasureAsync("1-2", 2, "SUNFLOWER");
            var r16 = await MeasureAsync("1-6", 6, "SUNFLOWER", "CHERRY_BOMB", "WALL_NUT", "POTATO_MINE", "SNOW_PEA");
            var r15 = await MeasureAsync("1-5", 5, "SUNFLOWER");

            Check(r16.FirstCountdown == 1800 && r16.FirstCountdownReplay == 1800 && r16.BattleStart == 8380,
                $"1-6 ordinary reference firstCountdown/replay=1800/1800 battleStart=8380 (got {r16.FirstCountdown}/{r16.FirstCountdownReplay}/{r16.BattleStart})");
            Check(r11.FirstCountdown == 1600 && r11.FirstCountdownReplay == 1800 && r11.BattleStart == 10380,
                $"1-1 data: firstCountdown=1600 compensates 2s sod prelude; replay stays 1800; BattleStart stays 10380 (got {r11.FirstCountdown}/{r11.FirstCountdownReplay}/{r11.BattleStart})");
            Check(r12.FirstCountdown == 1600 && r12.FirstCountdownReplay == 1800 && r12.BattleStart == 10380,
                $"1-2 data: firstCountdown=1600 replaces tutorial 5000; replay stays 1800; BattleStart stays 10380 (got {r12.FirstCountdown}/{r12.FirstCountdownReplay}/{r12.BattleStart})");
            // r141 F-08: transition tick itself is BattleTick1/UpdateGame tick, so overall Tick at first spawn is one earlier than pre-fix 2638.
            Check(r16.OverallTickFirstSpawn == 2637 && r11.OverallTickFirstSpawn == 2637 && r12.OverallTickFirstSpawn == 2637,
                $"ordinary target is overall Tick 2637 (26.37s, F-08 transition tick counts): 1-6={r16.OverallTickFirstSpawn}, 1-1={r11.OverallTickFirstSpawn}, 1-2={r12.OverallTickFirstSpawn}");
            Check(r11.OverallTickFirstSpawn == r16.OverallTickFirstSpawn,
                $"1-1 first wave enters at the same wall-clock step as 1-6 (got {r11.OverallTickFirstSpawn} vs {r16.OverallTickFirstSpawn})");
            Check(r12.OverallTickFirstSpawn == r16.OverallTickFirstSpawn,
                $"1-2 first wave enters at the same wall-clock step as 1-6 (got {r12.OverallTickFirstSpawn} vs {r16.OverallTickFirstSpawn})");
            Check(r16.Spawned == 1 && r11.Spawned == 1 && r12.Spawned == 1 && r15.Spawned == 1,
                "each real run reached the actual first SpawnWave (WaveIndex advanced)");
            Check(r16.CountdownAtReadyProbe == 0 && r11.CountdownAtReadyProbe == 0 && r12.CountdownAtReadyProbe == 0,
                $"wave countdown is not running during Ready (got {r11.CountdownAtReadyProbe}/{r12.CountdownAtReadyProbe}/{r16.CountdownAtReadyProbe})");
            Check(r11.PreviewTrack == "chooseyourseeds" && r12.PreviewTrack == "chooseyourseeds" && r16.PreviewTrack == "chooseyourseeds",
                $"normal preview stays chooseyourseeds (got {r11.PreviewTrack}/{r12.PreviewTrack}/{r16.PreviewTrack})");
            Check(r15.PreviewTrack == "crazy_dave" && r15.DirectorPreviewTrack == "crazy_dave",
                $"1-5 Dave intro real preview request and AudioDirector current tune = crazy_dave (got {r15.PreviewTrack}/{r15.DirectorPreviewTrack})");
            Check(r15.PreviewLoopOffset == 0 && r15.PreviewStartAt == 0 &&
                  r15.PreviewTrack != r16.PreviewTrack && r15.PreviewLoopOffset != r16.PreviewLoopOffset,
                $"1-5 Dave theme overrides normal chooseyourseeds preview from start at loop 0 (got track={r15.PreviewTrack} loop={r15.PreviewLoopOffset} start={r15.PreviewStartAt}, 1-6 loop={r16.PreviewLoopOffset} start={r16.PreviewStartAt})");
            Check(r15.BattleTrack == "loonboon" && r15.DirectorBattleTrack == "loonboon" && r15.BattleLoopOffset == 0,
                $"1-5 Battle music is still real loonboon loopOffset 0 (got {r15.BattleTrack}/{r15.DirectorBattleTrack}/{r15.BattleLoopOffset})");
            Check(r15.IntroEnd == 8500 && r15.BattleStart == 9050,
                $"1-5 Dave tutorial timeline: IntroEnd=8500 (6000+2500) and BattleStart=9050 (no Ready) (got introEnd={r15.IntroEnd} battleStart={r15.BattleStart})");
        }
        catch (Exception ex)
        {
            _failures++;
            GD.PrintErr("R52 PROBE EXCEPTION " + ex);
        }
        GD.Print($"R52 EARLY MUSIC PROBE done checks={_checks} failures={_failures}");
        GetTree().Quit(_failures == 0 ? 0 : 1);
    }
}
