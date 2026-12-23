using System;
using System.Collections.Generic;
using System.Globalization;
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

/// <summary>r141 real-window 4-8 probe: v3 fog level (leftColumn4) boots through chooser,
/// 10 waves first1800 flag[9], first POGO intro at budget5, reward MAGNET_SHROOM. Same
/// no-Dave timeline as 4-7: fog shift 1400, Ready 1830, Battle 9780. Real 4:3 + 16:9.</summary>
public partial class R157World4Level48Probe : Node2D
{
    private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;
    private string _outDir = "work/w4-research/r143-level41-probe";
    private string _tag = "r143-41";
    private uint _seed = 20261213u;
    private int _passed, _failed;

    private static readonly string[] Picks = { "PEASHOOTER", "SUNFLOWER", "WALL_NUT", "LILY_PAD", "SEA_SHROOM", "TORCHWOOD" };

    private void Check(string name, bool ok, string detail = "")
    {
        if (ok) _passed++; else _failed++;
        GD.Print((ok ? "R157 PASS " : "R157 FAIL ") + name + (detail.Length > 0 ? " detail=" + detail : ""));
    }

    private async Task Frames(int n)
    {
        for (var i = 0; i < n; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    private async Task Shot(string name)
    {
        await Frames(2);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        var img = GetViewport().GetTexture()?.GetImage();
        if (img == null) { Check("capture " + name, false, "no viewport image"); return; }
        var path = Path.Combine(_outDir, _tag + "_" + name + ".png");
        var e = img.SavePng(path);
        Check("capture " + name, e == Error.Ok && File.Exists(path), path);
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
        var path = Path.Combine(_outDir, "profiles", name + "_" + _tag + ".json");
        File.WriteAllText(path, JsonSerializer.Serialize(new Dictionary<string, object?>
        {
            ["Name"] = name, ["Language"] = "en", ["Level"] = ordinal, ["Unlocks"] = list,
            ["AdventureFinished"] = false, ["Purchases"] = 0,
        }));
        return path;
    }

    private void ConfirmThroughScene(LevelScene scene)
    {
        var confirm = typeof(LevelScene).GetMethod("ConfirmChooser", Flags, null, new[] { typeof(IReadOnlyList<string>) }, null)!;
        confirm.Invoke(scene, new object[] { Picks });
        typeof(LevelScene).GetMethod("AdvanceChooserForTest", Flags)!.Invoke(scene, new object[] { 200 });
    }

    private async Task RunAsync()
    {
        LevelScene? scene = null;
        try
        {
            Directory.CreateDirectory(_outDir);
            Engine.TimeScale = 0.0; GetTree().Paused = false;
            OS.SetEnvironment("PVZ_PROFILE_PATH", WriteProfile("r143_l48", 31));
            var packed = GD.Load<PackedScene>("res://src/Scenes/LevelScene.tscn") ?? throw new Exception("LevelScene missing");
            scene = packed.Instantiate<LevelScene>();
            typeof(LevelScene).GetField("_levelId", Flags)!.SetValue(scene, "4-8");
            typeof(LevelScene).GetField("_seed", Flags)!.SetValue(scene, _seed);
            AddChild(scene); await Frames(3);
            var rt = (LevelRuntime)typeof(LevelScene).GetField("_runtime", Flags)!.GetValue(scene)!;
            var d = rt.Definition;
            Check("4-8 booted Intro with v3 f3 terrain fog 6 playable rows", rt.Phase == LevelPhase.Intro && d.SchemaVersion == 3 && d.Id == "4-8" && d.Terrain.Kind == "fog" && d.Terrain.Rows == 6 && d.Terrain.PlayableRows.Count == 6, $"phase={rt.Phase} schema={d.SchemaVersion} terrain={d.Terrain.Kind} rows={d.Terrain.Rows}");
            Check("4-8 fog plan source values: enabled leftCol4 shift, poolRise count3, 10 waves first1800 flags[9], no Dave, reward MAGNET_SHROOM", rt.StageHasFog && rt.Plan.Fog!.Enabled && rt.Plan.Fog.LeftColumn == 4 && rt.Plan.PoolRiseCount == 3 && rt.WaveCount == 10 && rt.Plan.Waves.FirstCountdownTicks == 1800 && rt.Plan.Waves.Points!.FlagWaveIndices.SequenceEqual(new[] { 9 }) && rt.Definition.Dave == null && rt.Definition.Reward?.EffectiveSeedId == "MAGNET_SHROOM", $"fog={rt.StageHasFog} left={rt.Plan.Fog?.LeftColumn} rise={rt.Plan.PoolRiseCount} waves={rt.WaveCount} first={rt.Plan.Waves.FirstCountdownTicks} dave={rt.Definition.Dave != null} reward={rt.Definition.Reward?.EffectiveSeedId}");
            Check("4-8 background4 / back yard house label / intro street types Z_01,Z_02,Z_19 / POGO allowed", d.Background?.Texture == "background4.jpg" && d.Background?.OffsetX == -220 && d.Intro?.HouseLabel?.TextKey == "PLAYERS_BACKYARD" && d.Intro?.StreetZombies?.Types != null && d.Intro.StreetZombies.Types.SequenceEqual(new[] { "Z_01", "Z_02", "Z_19" }) && d.AllowedZombies.Contains("POGO_ZOMBIE"), $"bg={d.Background?.Texture}/{d.Background?.OffsetX} label={d.Intro?.HouseLabel?.TextKey} types={string.Join(",", d.Intro?.StreetZombies?.Types ?? new List<string>())} allowed={string.Join(",", d.AllowedZombies)}");
            Check("4-8 uses seed chooser with 31-source pool: includes prior PUMPKIN; excludes new reward MAGNET_SHROOM; required6", rt.UsesSeedChooser && d.SeedBank.Mode == "chooser" && d.SeedBank.Chooser?.Required == 6 && d.SeedBank.Chooser?.Pool.Count == 31 && d.SeedBank.Chooser.Pool.Contains("SEA_SHROOM") && d.SeedBank.Chooser.Pool.Contains("STARFRUIT") && d.SeedBank.Chooser.Pool.Contains("SPLIT_PEA") && d.SeedBank.Chooser.Pool.Contains("PUMPKIN") && !d.SeedBank.Chooser.Pool.Contains("MAGNET_SHROOM"), $"chooser={rt.UsesSeedChooser} mode={d.SeedBank.Mode} pool={d.SeedBank.Chooser?.Pool.Count}");

            Check("4-8 first POGO appears as wave budget5 intro/forced (first 5 budgets have no intro POGO)",
                d.Waves.Points.Budgets[5].IntroZombie == "POGO_ZOMBIE" &&
                d.Waves.Points.Budgets[5].ForcedZombies.Contains("POGO_ZOMBIE") &&
                d.Waves.Points.Budgets.Take(5).All(b => b.IntroZombie != "POGO_ZOMBIE"),
                "b5 intro=" + d.Waves.Points.Budgets[5].IntroZombie + " forced=" + string.Join(",", d.Waves.Points.Budgets[5].ForcedZombies));
            await Shot("4-8_intro_street");

            var sawChooser = false; var sawReady = false; var sawLawn = false; var guard = 0;
            while (rt.Phase != LevelPhase.Battle && guard++ < 50000)
            {
                if (rt.Phase == LevelPhase.Chooser)
                {
                    if (!sawChooser) { sawChooser = true; ConfirmThroughScene(scene); }
                    else throw new Exception("4-8 chooser stuck after confirm");
                }
                if (rt.Phase == LevelPhase.ReadySetPlant) sawReady = true;
                if (rt.Phase == LevelPhase.LawnLay) sawLawn = true;
                rt.SeekTo(rt.TimelineTick + 1);
            }
            Check("4-8 Intro -> Chooser -> after confirm reaches ReadySetPlant -> Battle (normal 4-8, not a conveyor)", rt.Phase == LevelPhase.Battle && sawChooser && sawReady, $"phase={rt.Phase} chooser={sawChooser} ready={sawReady} lawn={sawLawn} guard={guard} timeline={rt.TimelineTick}");
            Check("4-8 no-Dave Intro timing/fog shift: Battle start at TimelineTick 9780 (6000+550+1400+1830), BattleTick1 full UpdateGame on transition tick, seed cards=6, wcd1799/1800", rt.BattleTick == 1 && rt.TimelineTick == 9780 && rt.BattleCards.Count == 6 && rt.WaveCountdown == 1799 && rt.WaveCountdownStart == 1800, $"btick={rt.BattleTick} timeline={rt.TimelineTick} cards={rt.BattleCards.Count} cd={rt.WaveCountdown}/{rt.WaveCountdownStart}");
            Check("4-8 Battle start fog state after cutscene roll-in: countdown0, no fog columns <4 yet, fog is left-column 4..8 after update (transition tick offset may still be last intro value)", rt.FogBlownCountDown == 0 && Math.Abs(rt.FogOffset) <= 0.02f && Enumerable.Range(0, 4).All(c => rt.FogOpacityAt(c, 0) == 0), $"cd={rt.FogBlownCountDown} offset={rt.FogOffset} fog={string.Join(",", Enumerable.Range(0,9).Select(c=>rt.FogOpacityAt(c,0)))}");
            Check("4-8 water rows are StageHasPool pool rows 2/3; action row layout on fog equals pool", BoardGeometry.IsWaterRow(rt.Plan.Terrain, 2) && BoardGeometry.IsWaterRow(rt.Plan.Terrain, 3) && !BoardGeometry.IsWaterRow(rt.Plan.Terrain, 1) && rt.Plan.Fog!.Enabled, $"rows {d.Terrain.Rows}");
            await Shot("4-8_battle_start_fog");

            rt.Step();
            Check("Battle tick fog matches source order: after CutScene decremented countdown to0, UpdateGame skips the >0 offset block, so the last tiny residual stays (not forced to0)", rt.FogBlownCountDown == 0 && rt.FogOffset > 0f && rt.FogOffset < 0.02f, $"offset={rt.FogOffset} cd={rt.FogBlownCountDown}");
            for (var i = 0; i < 98; i++) rt.Step();
            Check("after 100 Battle ticks fog opacity is populated only from leftColumn4 (4..8 >0, 0..3=0), main counter/offset settled", Enumerable.Range(0, 4).All(c => rt.FogOpacityAt(c, 0) == 0) && Enumerable.Range(4, 5).All(c => rt.FogOpacityAt(c, 0) > 0), string.Join(",", Enumerable.Range(0,9).Select(c=>rt.FogOpacityAt(c,0))));
            await Shot("4-8_battle_fog_100ticks");

            scene.QueueFree(); await Frames(3); scene = null;
        }
        catch (Exception ex)
        {
            Check("probe no exception", false, ex.ToString());
        }
        finally
        {
            try { scene?.QueueFree(); } catch { }
            GD.Print($"R157 LEVEL48 SUMMARY tag={_tag} pass={_passed} fail={_failed} seed={_seed}");
            await Frames(2);
            GetTree().Quit(_failed == 0 ? 0 : 1);
        }
    }
}