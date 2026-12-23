using System;
using System.Collections.Generic;
using System.Globalization;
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

namespace PVZGodotZP.Dev;

/// <summary>r139: real LevelRuntime timing check for the user-reported flag-wave stall.
/// 1-5 is Wall-nut Bowling: original Board.cpp:5388 excludes it from the nextIsFlag 0/4500
/// segment, so after wave 7/8 index6 spawns it must roll 50..65% HP and 2500+Rand(600).
/// With zombies kept alive (X reset to 700) the final flag wave must still arrive after the
/// normal countdown + 750 warning. Also locks the source 750-tick warning span (fall-through).
/// </summary>
public partial class R139FlagWaveDelayProbe : Node2D
{
    private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    private string _outDir = "work/r139-flag-wave";
    private string _tag = "r139";
    private uint _seed = 20261213u;
    private int _passed, _failed;
    private string _profilePath = string.Empty;

    private static string Describe(LevelRuntime rt) =>
        $"phase={rt.Phase} tick={rt.BattleTick} wave={rt.WaveIndex}/{rt.WaveCount} cd={rt.WaveCountdown}/{rt.WaveCountdownStart} huge={rt.HugeWaveCountdown} active={rt.HugeWaveWarningActive} health={rt.ZombieHealthWaveStart} threshold={rt.ZombieHealthToNextWave}";

    private void Check(string name, bool ok, string detail = "")
    {
        if (ok) _passed++; else _failed++;
        GD.Print((ok ? "R139 PASS " : "R139 FAIL ") + name + (detail.Length > 0 ? " detail=" + detail : ""));
    }

    private async Task Frames(int n)
    {
        for (var i = 0; i < n; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    public override void _Ready()
    {
        foreach (var arg in OS.GetCmdlineUserArgs())
        {
            if (arg.StartsWith("--out=", StringComparison.Ordinal)) _outDir = arg[6..];
            else if (arg.StartsWith("--tag=", StringComparison.Ordinal)) _tag = arg[6..];
            else if (arg.StartsWith("--seed=", StringComparison.Ordinal)) _seed = uint.Parse(arg[7..], CultureInfo.InvariantCulture);
        }
        _outDir = Path.GetFullPath(_outDir);
        _ = RunAsync();
    }

    private string WriteProfile(string name, int ordinal)
    {
        var data = GameDataLoader.LoadEmbedded();
        var list = data.Plants.Select(p => p.Id).Distinct().ToList();
        if (!list.Contains("SHOVEL")) list.Add("SHOVEL");
        Directory.CreateDirectory(Path.Combine(_outDir, "profiles"));
        var path = Path.Combine(_outDir, "profiles", name + ".json");
        File.WriteAllText(path, JsonSerializer.Serialize(new Dictionary<string, object?>
        {
            ["Name"] = name, ["Language"] = "en", ["Level"] = ordinal, ["Unlocks"] = list,
            ["AdventureFinished"] = false, ["Purchases"] = 0,
        }));
        return path;
    }

    private async Task<(LevelScene Scene, LevelRuntime Rt)> BootAsync(string levelId, string profileName, int ordinal)
    {
        _profilePath = WriteProfile(profileName + "_" + _tag, ordinal);
        OS.SetEnvironment("PVZ_PROFILE_PATH", _profilePath);
        var packed = GD.Load<PackedScene>("res://src/Scenes/LevelScene.tscn") ?? throw new Exception("LevelScene missing");
        var scene = packed.Instantiate<LevelScene>();
        typeof(LevelScene).GetField("_levelId", Flags)!.SetValue(scene, levelId);
        typeof(LevelScene).GetField("_seed", Flags)!.SetValue(scene, _seed);
        AddChild(scene);
        await Frames(3);
        var rt = (LevelRuntime)typeof(LevelScene).GetField("_runtime", Flags)!.GetValue(scene)!;
        var guard = 0;
        while (rt.Phase != LevelPhase.Battle && rt.Phase != LevelPhase.Chooser && guard++ < 50000)
            rt.SeekTo(rt.TimelineTick + 1);
        return (scene, rt);
    }

    private static IReadOnlyList<ActorSnapshot> Snap(LevelRuntime rt) => ((IActorCombatBridge)rt.Bridge).SnapshotActors();
    private static ActorInstance? StateOf(LevelRuntime rt, long handle) =>
        rt.Bridge is ActorSceneBridge b ? b.TryGetActorState((int)handle) : null;

    /// <summary>Keep wave zombies alive without kills/RNG: park their State.X back to 700.
    /// Only snapshot X changes; their State/health/RNG and wave accounting are untouched.</summary>
    private static void ParkWaveZombies(LevelRuntime rt)
    {
        foreach (var s in Snap(rt).Where(s => s.IsZombie && s.IsAlive))
        {
            var st = StateOf(rt, s.Handle);
            if (st is null || st.IsPreview || st.GraveRising) continue;
            if (st.X < 620f) st.X = 700f;
        }
    }

    private async Task RunAsync()
    {
        LevelScene? scene = null;
        try
        {
            Directory.CreateDirectory(_outDir);
            Engine.TimeScale = 0.0;
            GetTree().Paused = false;
            (scene, var rt) = await BootAsync("1-5", "r139_15", 5);
            Check("1-5 boots to Battle, WallnutBowlingActive, 8 waves", rt.Phase == LevelPhase.Battle && rt.WallnutBowlingActive && rt.WaveCount == 8 && rt.WaveIndex == 0, Describe(rt));
            Check("1-5 flagWaves = [7], final wave is the only flag index", rt.Plan.Waves.IsFlagWave(7) && !rt.Plan.Waves.IsFlagWave(6), Describe(rt));

            var guard = 0;
            while (rt.Phase == LevelPhase.Battle && rt.WaveIndex < 7 && guard++ < 100000)
            {
                rt.Step();
                ParkWaveZombies(rt);
            }
            var aliveAt7 = Snap(rt).Count(s => s.IsZombie && s.IsAlive);
            Check("1-5 advances to wave index 7/8 without killing: wave 7/8 was spawned (zombies parked alive)",
                rt.Phase == LevelPhase.Battle && rt.WaveIndex == 7 && aliveAt7 > 0,
                Describe(rt) + " steps=" + guard + " alive=" + aliveAt7);
            var hStart = rt.ZombieHealthWaveStart; var th = rt.ZombieHealthToNextWave; var cdStart = rt.WaveCountdownStart;
            Check("r139 FIX: after 1-5 wave index6 spawn, nextIsFlag is bypassed for Wallnut Bowling: threshold in (0,H) and countdownStart 2500..3099 (not 0/4500)",
                hStart > 0 && th > 0 && th < hStart && cdStart >= 2500 && cdStart <= 3099,
                $"H={hStart} threshold={th} countdownStart={cdStart} now={rt.WaveCountdown}");

            var wg = 0;
            while (rt.Phase == LevelPhase.Battle && !rt.HugeWaveWarningActive && wg++ < 5000)
            {
                rt.Step(); ParkWaveZombies(rt);
            }
            var warnTick = rt.BattleTick; var warnAlive = Snap(rt).Count(s => s.IsZombie && s.IsAlive);
            Check("r139: final 1-5 flag warning starts with zombies still alive (no full clear required), countdown==5",
                rt.HugeWaveWarningActive && rt.WaveIndex == 7 && rt.WaveCountdown == 5 && warnAlive > 0 && wg < 3400,
                $"warningTick={warnTick} steps={wg} alive={warnAlive} {Describe(rt)}");

            var sg = 0; while (rt.Phase == LevelPhase.Battle && rt.WaveIndex == 7 && sg++ < 900) { rt.Step(); ParkWaveZombies(rt); }
            var afterAlive = Snap(rt).Count(s => s.IsZombie && s.IsAlive);
            Check("r139: after the 750-tick huge-wave warning the flag wave spawns (warningTick+750) while earlier zombies are alive",
                rt.WaveIndex == 8 && rt.BattleTick - warnTick == 750 && afterAlive > 0,
                $"wave={rt.WaveIndex} delta={rt.BattleTick - warnTick} steps={sg} alive={afterAlive} {Describe(rt)}");

            scene.QueueFree(); await Frames(3); scene = null;
        }
        catch (Exception ex)
        {
            Check("probe no exception", false, ex.ToString());
        }
        finally
        {
            try { scene?.QueueFree(); } catch { }
            GD.Print($"R139 WAVE SUMMARY tag={_tag} pass={_passed} fail={_failed} seed={_seed}");
            await Frames(2);
            GetTree().Quit(_failed == 0 ? 0 : 1);
        }
    }
}
