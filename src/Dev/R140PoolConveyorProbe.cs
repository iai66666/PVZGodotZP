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

/// <summary>r140 real-window probe: original adventure 3-10 is a MiniBoss conveyor-belt
/// level (Zombie/LawnApp::IsMiniBossLevel; Challenge::UpdateConveyorBelt mLevel==30).
/// It boots without any seed chooser, reaches Battle directly via Intro/ReadySetPlant,
/// gets 10-slot conveyor HUD, first wave countdown 100 and first card at 200 ticks.</summary>
public partial class R140PoolConveyorProbe : Node2D
{
    private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    private string _outDir = "work/r140-pool-conveyor";
    private string _tag = "r140";
    private uint _seed = 20261213u;
    private int _passed, _failed;
    private string _profilePath = string.Empty;

    private void Check(string name, bool ok, string detail = "")
    {
        if (ok) _passed++; else _failed++;
        GD.Print((ok ? "R140 PASS " : "R140 FAIL ") + name + (detail.Length > 0 ? " detail=" + detail : ""));
    }

    private static T Fld<T>(object o, string name) =>
        (T)(o.GetType().GetField(name, Flags)?.GetValue(o) ?? throw new Exception("missing field " + name));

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
        Check("capture " + name, e == Error.Ok && File.Exists(path), "size=" + img.GetWidth() + "x" + img.GetHeight());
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

    private async Task RunAsync()
    {
        LevelScene? scene = null;
        try
        {
            Directory.CreateDirectory(_outDir);
            Engine.TimeScale = 0.0; GetTree().Paused = false;
            _profilePath = WriteProfile("r140_310", 30);
            OS.SetEnvironment("PVZ_PROFILE_PATH", _profilePath);
            var packed = GD.Load<PackedScene>("res://src/Scenes/LevelScene.tscn") ?? throw new Exception("LevelScene missing");
            scene = packed.Instantiate<LevelScene>();
            typeof(LevelScene).GetField("_levelId", Flags)!.SetValue(scene, "3-10");
            typeof(LevelScene).GetField("_seed", Flags)!.SetValue(scene, _seed);
            AddChild(scene); await Frames(3);
            var rt = (LevelRuntime)typeof(LevelScene).GetField("_runtime", Flags)!.GetValue(scene)!;

            var d = rt.Definition;
            Check("3-10 boots into Intro (no chooser yet), plan is conveyor weighted_pool, not minigame",
                rt.Phase == LevelPhase.Intro && rt.Plan.ConveyorMode == "weighted_pool" && rt.IsConveyorActive &&
                !rt.UsesSeedChooser && rt.Plan.IsMinigame == false && rt.Plan.MinigameMode.Length == 0 &&
                d.SeedBank.Mode == "conveyor" && d.SeedBank.Chooser is null && d.SeedBank.Capacity == 10,
                $"phase={rt.Phase} plan={rt.Plan.ConveyorMode} active={rt.IsConveyorActive} chooser={rt.UsesSeedChooser} bank={d.SeedBank.Mode}");

            Check("3-10 source conveyor config: 8 cards LILY_PAD/SQUASH/THREEPEATER/TANGLE_KELP/JALAPENO/SPIKEWEED/TORCHWOOD/TALL_NUT weights 25/5/25/5/10/10/10/10, LilyPad ramp 0..18->1, free 10 slots, start 200",
                d.Presentation?.SeedBankSlots == 10 && d.Conveyor is { Enabled: true, Free: true, SlotCapacity: 10, StartCountdownTicks: 200, LastCardHalfWeight: true } &&
                d.Conveyor.Pool.Select(p => p.CardId).SequenceEqual(new[] { "LILY_PAD", "SQUASH", "THREEPEATER", "TANGLE_KELP", "JALAPENO", "SPIKEWEED", "TORCHWOOD", "TALL_NUT" }) &&
                d.Conveyor.Pool.Select(p => p.Weight).SequenceEqual(new[] { 25, 5, 25, 5, 10, 10, 10, 10 }) &&
                d.Conveyor.Pool[0].CountWeightRamp is { MinCount: 0, MaxCount: 18, EndWeight: 1 } &&
                d.Conveyor.CrowdWeightRule is { MinCountFor5: 3, MinCountFor1: 4 } &&
                d.Conveyor.SpawnIntervalTicks.ByOnBeltCount.Select(r => (r.Max, r.Ticks)).SequenceEqual(new[] { (4, 400), (6, 425), (8, 500), (10, 1000) }),
                $"slots={d.Presentation?.SeedBankSlots} pool={d.Conveyor?.Pool.Count} start={d.Conveyor?.StartCountdownTicks}");

            Check("3-10 original MiniBoss timing/music: firstCountdown100, replay100, 30 waves flags 9/19/29, conveyer music 15.998549, intro readySetPlant 1830",
                rt.Plan.Waves.FirstCountdownTicks == 100 && d.FirstCountdownReplay == 100 &&
                rt.Plan.Waves.WaveCount == 30 && rt.Plan.Waves.Points!.FlagWaveIndices.SequenceEqual(new[] { 9, 19, 29 }) &&
                d.Music.Track == "conveyer" && Math.Abs(d.Music.LoopOffsetSeconds - 15.998549d) < 0.000001d &&
                d.ReadySetPlant?.Enabled == true && d.ReadySetPlant.DurationTicks == 1830,
                $"first={rt.Plan.Waves.FirstCountdownTicks} replay={d.FirstCountdownReplay} music={d.Music.Track} flags=[{string.Join(",", rt.Plan.Waves.Points.FlagWaveIndices)}]");

            var sawChooser = false; var sawReadySetPlant = false; var guard = 0;
            while (rt.Phase != LevelPhase.Battle && guard++ < 50000)
            {
                if (rt.Phase == LevelPhase.Chooser) sawChooser = true;
                if (rt.Phase == LevelPhase.ReadySetPlant) sawReadySetPlant = true;
                rt.SeekTo(rt.TimelineTick + 1);
            }
            Check("3-10 Intro/ReadySetPlant goes to Battle with NO Chooser phase and no seed chooser UI (not normal pick-6)",
                rt.Phase == LevelPhase.Battle && !sawChooser && sawReadySetPlant && !rt.UsesSeedChooser,
                $"phase={rt.Phase} guard={guard} sawChooser={sawChooser} sawReady={sawReadySetPlant} timeline={rt.TimelineTick} battle={rt.BattleTick}");
            Check("3-10 battle init: BattleTick1 full UpdateBattle on transition tick, waveCount30, countdownStart100, countdown99, empty conveyor (no initial cards), conveyor HUD active with no sun/sky-sun",
                rt.BattleTick == 1 && rt.WaveCount == 30 && rt.WaveCountdownStart == 100 && rt.WaveCountdown == 99 &&
                rt.BattleCards.Count == 0 && rt.IsConveyorActive && !rt.UsesStandardSeedBankHud && !rt.UsesSunCounter && !rt.UsesSkySun,
                $"tick={rt.BattleTick} cd={rt.WaveCountdown}/{rt.WaveCountdownStart} cards={rt.BattleCards.Count} conv={rt.IsConveyorActive} stdHud={rt.UsesStandardSeedBankHud} sunHud={rt.UsesSunCounter}");
            await Shot("battle_start_conveyor");

            var g1 = 0; while (rt.BattleCards.Count == 0 && rt.Phase == LevelPhase.Battle && g1++ < 400) rt.Step();
            var first = rt.BattleCards.Count > 0 ? rt.BattleCards[0] : null;
            Check("r140 first conveyor card arrives at BattleTick200 (startCountdownTicks), free FromConveyor, offset515, allowed pool card",
                rt.BattleTick == 200 && first is { FromConveyor: true, Cost: 0, ShowPrice: false } && Math.Abs(first.OffsetX - 515f) < 0.01f &&
                d.Conveyor.Pool.Any(p => string.Equals(p.CardId, first.SeedId, StringComparison.OrdinalIgnoreCase)),
                $"tick={rt.BattleTick} steps={g1} card={first?.SeedId} offset={first?.OffsetX} fromConv={first?.FromConveyor} cost={first?.Cost} showPrice={first?.ShowPrice}");
            await Shot("first_conveyor_card");

            var g2 = 0; while (rt.BattleCards.Count < 2 && rt.Phase == LevelPhase.Battle && g2++ < 500) rt.Step();
            var second = rt.BattleCards.Count > 1 ? rt.BattleCards[1] : null;
            Check("r140 conveyor keeps producing with original 400-tick interval at count<4: second card at BattleTick600, offset464 (515-51), still FromConveyor",
                rt.BattleTick == 600 && second is { FromConveyor: true } && rt.BattleCards.Count == 2 && Math.Abs(second.OffsetX - 464f) < 0.01f &&
                d.Conveyor.Pool.Any(p => string.Equals(p.CardId, second.SeedId, StringComparison.OrdinalIgnoreCase)),
                $"tick={rt.BattleTick} steps={g2} count={rt.BattleCards.Count} second={second?.SeedId} offset={second?.OffsetX}");
            await Shot("second_conveyor_card");

            // r140 screenshot proof: at tick200/600 the packet is still at its 515/464 slide-in
            // offset (outside the belt clip). Advance the real runtime until the first packet
            // physically slides to offset0 and is visible in the 10-slot conveyor HUD.
            var g3 = 0;
            while (rt.Phase == LevelPhase.Battle && rt.BattleCards.Count > 0 && rt.BattleCards[0].OffsetX > 0f && g3++ < 3000)
                rt.Step();
            Check("r140 first conveyor packet slides to offset0 in the real HUD after 515*4 ticks (BattleTick2260)",
                rt.Phase == LevelPhase.Battle && rt.BattleCards.Count > 0 && Math.Abs(rt.BattleCards[0].OffsetX) < 0.01f && rt.BattleTick == 2260,
                $"tick={rt.BattleTick} steps={g3} offset={rt.BattleCards[0].OffsetX} count={rt.BattleCards.Count} phase={rt.Phase}");
            await Shot("conveyor_cards_visible");

            scene.QueueFree(); await Frames(3); scene = null;
        }
        catch (Exception ex)
        {
            Check("probe no exception", false, ex.ToString());
        }
        finally
        {
            try { scene?.QueueFree(); } catch { }
            GD.Print($"R140 SUMMARY tag={_tag} pass={_passed} fail={_failed} seed={_seed}");
            await Frames(2);
            GetTree().Quit(_failed == 0 ? 0 : 1);
        }
    }
}
