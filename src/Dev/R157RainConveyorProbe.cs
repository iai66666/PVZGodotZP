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
using PVZGodotZP.UI;
using PVZGodotZP.UI.Menus;

namespace PVZGodotZP.Dev;

/// <summary>R157 real-window 4-10 Stormy Night conveyor probe. Drives the real LevelScene /
/// LevelRuntime at 100Hz manual steps in a real window: measures spawn BattleTicks, reads the
/// real packed card offsets, checks the data pool includes PEASHOOTER, and plays free cards via
/// the normal TryPlant path until at least two rows hold plants.</summary>
public partial class R157RainConveyorProbe : Node2D
{
    private const BindingFlags BF = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;
    private string _outDir = "work/r157-rain"; private string _tag = "r157"; private int _pass, _fail;
    private async Task Frames(int n) { for (var i = 0; i < n; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); }
    private static T Fld<T>(object o, string n) => ((T?)o.GetType().GetField(n, BF)?.GetValue(o)) ?? throw new Exception("field " + n);
    private void Check(string n, bool ok, string d = "") { if (ok) _pass++; else _fail++; var l = (ok ? "R157C PASS " : "R157C FAIL ") + n + (d.Length > 0 ? " | " + d : ""); GD.Print(l); if (!ok) GD.PrintErr(l); }
    private async Task<Image> Shot(string name)
    {
        await Frames(2);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        await Frames(1);
        var img = GetViewport().GetTexture()?.GetImage() ?? throw new Exception("viewport");
        var p = Path.Combine(_outDir, _tag + "_" + name + ".png");
        GD.Print($"R157C SHOT {name} {img.GetWidth()}x{img.GetHeight()} save={img.SavePng(p)}");
        return img;
    }
    public override void _Ready()
    {
        foreach (var a in OS.GetCmdlineUserArgs()) { if (a.StartsWith("--out=", StringComparison.Ordinal)) _outDir = Path.GetFullPath(a[6..]); else if (a.StartsWith("--tag=", StringComparison.Ordinal)) _tag = a[6..]; }
        Directory.CreateDirectory(_outDir);
        if (DisplayServer.GetName() == "headless") { GD.PrintErr("R157C ABORT: real window required"); GetTree().Quit(2); return; }
        _ = RunAsync();
    }
    private async Task<(LevelRuntime Rt, LevelScene Scene)> New410Async()
    {
        Engine.TimeScale = 0.0; MenuSettings.EnsureLoaded();
        var data = PVZGodotZP.Data.GameDataLoader.LoadEmbedded(); var prof = Path.Combine(_outDir, "r157_profile.json");
        var payload = new Dictionary<string, object?> { ["Name"] = "r157rain", ["Language"] = "en", ["Level"] = 40, ["Unlocks"] = data.Plants.Select(p => p.Id).Append("SHOVEL").Distinct().ToList(), ["AdventureFinished"] = false, ["Purchases"] = 0, ["Coins"] = 5000 };
        File.WriteAllText(prof, JsonSerializer.Serialize(payload)); OS.SetEnvironment("PVZ_PROFILE_PATH", prof);
        var scene = GD.Load<PackedScene>("res://src/Scenes/LevelScene.tscn").Instantiate<LevelScene>();
        typeof(LevelScene).GetField("_levelId", BF)!.SetValue(scene, "4-10"); AddChild(scene); await Frames(5);
        var rt = Fld<LevelRuntime>(scene, "_runtime");
        if (rt.Phase == LevelPhase.Intro) rt.SkipIntro(); await Frames(2);
        if (rt.Phase == LevelPhase.Chooser)
        {
            var picks = rt.ChooserPoolSeedIds.Take(rt.ChooserRequiredCount).ToList();
            typeof(LevelScene).GetMethod("ConfirmChooser", BF, null, new[] { typeof(IReadOnlyList<string>) }, null)!.Invoke(scene, new object[] { picks });
            typeof(LevelScene).GetMethod("AdvanceChooserForTest", BF)!.Invoke(scene, new object[] { 200 });
        }
        var guard = 0; while (rt.Phase != LevelPhase.Battle && guard++ < 5000) rt.Step(); await Frames(3);
        return (rt, scene);
    }
    private static string Slots(LevelRuntime rt) => string.Join(";", rt.BattleCards.Select((c, i) => $"{i}:{c.SeedId}@off={c.OffsetX:F1},x={91f + i * 50f + c.OffsetX:F1},cost={c.Cost},price={c.ShowPrice}"));
    private async Task RunAsync()
    {
        try
        {
            GD.Print($"R157C START tag={_tag} viewport={GetViewport().GetVisibleRect().Size} window={DisplayServer.WindowGetSize()} wide={MenuSettings.Widescreen16x9}");
            // ---------------------------------------------------------- A. idle timing / packed belt
            var (rt, scene) = await New410Async();
            Check("real LevelScene 4-10 reaches Battle with StormyNight + conveyor active", rt.Phase == LevelPhase.Battle && rt.IsStormyNight && rt.IsConveyorActive && rt.Plan.Terrain == TerrainKind.Fog, $"phase={rt.Phase} stormy={rt.IsStormyNight} conveyor={rt.IsConveyorActive} terrain={rt.Plan.Terrain}");
            var cfg = rt.Definition.Conveyor!;
            var rules = cfg.SpawnIntervalTicks?.ByOnBeltCount ?? new List<LevelConveyorIntervalRuleDefinition>();
            var pool = cfg.Pool ?? new List<LevelConveyorPoolEntryDefinition>();
            GD.Print($"R157C DATA startCountdown={cfg.StartCountdownTicks} speedMultiplier={cfg.SpeedMultiplier} free={cfg.Free} cap={cfg.SlotCapacity} entryOffsetX={cfg.EntryOffsetX} spacingPx={cfg.SpacingPx} slide={cfg.SlideTicksPerPixel} intervals=[{string.Join(",", rules.Select(r => r.Max + ":" + r.Ticks))}] pool=[{string.Join(",", pool.Select(p => p.CardId + ":" + p.Weight))}]");
            Check("4-10 cadence data: 100 ticks in every on-belt bracket; startCountdown 100; speedMultiplier remains 1; free=true",
                rules.Count >= 4 && rules.All(x => x.Ticks == 100) && cfg.StartCountdownTicks == 100 && Math.Abs(cfg.SpeedMultiplier - 1.0) < 1e-9 && cfg.Free, $"ticks=[{string.Join(",", rules.Select(r => r.Ticks))}] start={cfg.StartCountdownTicks} speed={cfg.SpeedMultiplier} free={cfg.Free}");
            Check("4-10 pool now includes PEASHOOTER with weight20", pool.Any(p => string.Equals(p.CardId, "PEASHOOTER", StringComparison.OrdinalIgnoreCase) && p.Weight == 20), string.Join(",", pool.Select(p => p.CardId + ":" + p.Weight)));
            Check("4-10 packed belt config: entryOffsetX=225, spacingPx=25, slideTicksPerPixel=4 (10 cards fit HUD clip 90..591)", cfg.EntryOffsetX == 225 && cfg.SpacingPx == 25 && cfg.SlideTicksPerPixel == 4, $"entry={cfg.EntryOffsetX} spacing={cfg.SpacingPx} slide={cfg.SlideTicksPerPixel} clip=[{ConveyorHudLayout.ClipX},{ConveyorHudLayout.ClipRect.Right}]");

            var startBattleTick = rt.BattleTick; var startSun = rt.SpendableSun; var sunChangedEver = false;
            var arrivals = new List<(int Tick, string Id, int Count)>();
            var lastIds = new HashSet<string>();
            var prevCount = 0; var prevIds = new List<string>();
            var guard = 0;
            while (arrivals.Count < 10 && guard++ < 1500)
            {
                rt.Step();
                if (rt.SpendableSun != startSun) sunChangedEver = true;
                if (rt.BattleCards.Count > prevCount)
                {
                    var n = rt.BattleCards.Count;
                    arrivals.Add((rt.BattleTick, rt.BattleCards[n - 1].SeedId, n));
                }
                prevCount = rt.BattleCards.Count;
            }
            var ticks = arrivals.Select(a => a.Tick).ToList();
            var gaps = new List<int>(); for (var i = 1; i < ticks.Count; i++) gaps.Add(ticks[i] - ticks[i - 1]);
            var avgGap = gaps.Count > 0 ? gaps.Average() : 0;
            GD.Print($"R157C ARRIVALS startBattleTick={startBattleTick} ticksFromBattleStart=[{string.Join(",", ticks)}] ids=[{string.Join(",", arrivals.Select(a => a.Id))}] gaps=[{string.Join(",", gaps)}] avgGap={avgGap:F2} sun={startSun}->{rt.SpendableSun}");
            Check("ten real conveyor cards arrive at absolute BattleTick 100,200,...,1000 => first at100, every gap=100 ticks (1.0s), average100",
                ticks.Count == 10 && ticks[0] == 100 && gaps.All(g => g == 100) && Math.Abs(avgGap - 100) < 0.01, $"ticks=[{string.Join(",", ticks)}] gaps=[{string.Join(",", gaps)}] avg={avgGap:F2}");
            var sunOk = !sunChangedEver && rt.BattleCards.All(c => c.Cost == 0 && !c.ShowPrice);
            Check("conveyor cards are free: Cost=0/ShowPrice=false and SpendableSun did not change while receiving 10 cards", sunOk && !sunChangedEver, $"sun={startSun}->{rt.SpendableSun} costs=[{string.Join(",", rt.BattleCards.Select(c => c.Cost + "/" + c.ShowPrice))}]");
            var xs = rt.BattleCards.Select((c, i) => 91f + i * 50f + c.OffsetX).ToList();
            var cardGaps = new List<float>(); for (var i = 1; i < xs.Count; i++) cardGaps.Add(xs[i] - xs[i - 1]);
            GD.Print($"R157C PACKED fullBelt count={rt.BattleCards.Count} offsets=[{string.Join(",", rt.BattleCards.Select(c => c.OffsetX.ToString("F1", CultureInfo.InvariantCulture)))}] xs=[{string.Join(",", xs.Select(x => x.ToString("F1", CultureInfo.InvariantCulture)))}] gaps=[{string.Join(",", cardGaps.Select(x => x.ToString("F1", CultureInfo.InvariantCulture)))}]");
            Check("full idle belt: all 10 card slots packed at 50px pitch (<= SeedPacketWidth50) and fully inside the real HUD clip [90,591]",
                rt.BattleCards.Count == 10 && cardGaps.Count == 9 && cardGaps.All(g => g <= 50.01f && g > 0f) && xs[0] >= 90f && xs[^1] + 50f <= ConveyorHudLayout.ClipRect.Right + 0.01f,
                $"xs=[{string.Join(",", xs.Select(x => x.ToString("F1", CultureInfo.InvariantCulture)))}] gaps=[{string.Join(",", cardGaps.Select(x => x.ToString("F1", CultureInfo.InvariantCulture)))}] span={xs[0]:F1}..{xs[^1] + 50f:F1} clip={ConveyorHudLayout.ClipX}..{ConveyorHudLayout.ClipRect.Right}");
            Check("full belt keeps only the configured pool ids (no unknown/missing card drop)", rt.BattleCards.All(c => pool.Any(p => string.Equals(p.CardId, c.SeedId, StringComparison.OrdinalIgnoreCase))), Slots(rt));
            await Shot("rain_belt_full_10_packed");
            scene.QueueFree(); await Frames(4);

            // ---------------------------------------------------------- B. playing normally from the start
            var (rt2, scene2) = await New410Async();
            var plantedByRow = new Dictionary<int, List<string>>(); var occupied = new HashSet<(int, int)>(); var used = 0; var arrivals2 = 0; var prevC2 = 0; var peashooterSeen = 0;
            var stepsB = 0;
            while (stepsB++ < 2000)
            {
                rt2.Step();
                if (rt2.BattleCards.Count > prevC2) arrivals2++;
                prevC2 = rt2.BattleCards.Count;
                if (rt2.BattleCards.Any(c => c.SeedId == "PEASHOOTER")) peashooterSeen++;
                bool usedAny = true; var usesThisTick = 0;
                while (usedAny && usesThisTick++ < 4)
                {
                    usedAny = false;
                    for (var slot = 0; slot < rt2.BattleCards.Count && !usedAny; slot++)
                    {
                        var id = rt2.BattleCards[slot].SeedId;
                        // column outer, alternate top/bottom + middle rows so new cards spread across rows
                        for (var col = 0; col < 9 && !usedAny; col++)
                        {
                            foreach (var row in new[] { 0, 4, 1, 5, 2, 3 })
                            {
                                if (occupied.Contains((col, row))) continue;
                                if (!rt2.TryPlant(slot, col, row)) continue;
                                occupied.Add((col, row));
                                if (!plantedByRow.TryGetValue(row, out var list)) plantedByRow[row] = list = new List<string>();
                                list.Add($"{id}@({col},{row})"); used++; usedAny = true;
                                break;
                            }
                        }
                    }
                }
                if (stepsB >= 1300) break;
            }
            await Frames(3);
            var snaps = ((ActorSceneBridge)rt2.Bridge).SnapshotActors().Where(s => s.IsPlant && s.IsAlive).ToList();
            var liveRows = snaps.Select(s => s.Row).Distinct().OrderBy(r => r).ToList();
            GD.Print($"R157C PLAY steps={stepsB} arrivalsSeen={arrivals2} used={used} plantedSum={plantedByRow.Values.Sum(v => v.Count)} alivePlants={snaps.Count} liveRows=[{string.Join(",", liveRows)}] peashooterCardTicks={peashooterSeen} byRow=[{string.Join(" | ", plantedByRow.OrderBy(kv => kv.Key).Select(kv => kv.Key + ":" + string.Join(",", kv.Value)))}]");
            Check("real TryPlant on incoming free cards establishes plants in at least two distinct rows during the opening (~13s)",
                used >= 6 && liveRows.Count >= 2 && snaps.Count >= 4, $"used={used} alive={snaps.Count} rows=[{string.Join(",", liveRows)}]");
            Check("at least six cards were consumed through the normal conveyor-card TryPlant path (belt keeps refilling)", used >= 6 && arrivals2 >= 10, $"used={used} arrivalsSeen={arrivals2}");
            await Shot("rain_opening_plants_two_rows");
            scene2.QueueFree(); await Frames(2);
        }
        catch (Exception e) { _fail++; GD.Print("R157C EXCEPTION " + e); }
        GD.Print($"R157C SUMMARY tag={_tag} pass={_pass} fail={_fail}");
        await Frames(2); GetTree().Quit(_fail == 0 && _pass > 0 ? 0 : 1);
    }
}
