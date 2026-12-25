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

/// <summary>W5 M5 R133 mainline smoke: real LevelScene 5-5 Bungee Blitz, conveyor first card/take/plant, dropped waves, flag9, flag19, final sky.</summary>
public partial class R133BungeeBlitzProbe : Node2D
{
    private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;
    private string _outDir = "work/r133-probe"; private string _tag = "r133"; private uint _seed = 20261225u; private int _passed, _failed;
    private void Check(string n, bool ok, string d = "") { if (ok) _passed++; else _failed++; GD.Print((ok ? "R133 PASS " : "R133 FAIL ") + n + (d.Length > 0 ? " detail=" + d : "")); }
    private static T Fld<T>(object o, string n) { for (var t = o.GetType(); t != null; t = t.BaseType) { var f = t.GetField(n, Flags); if (f != null) return (T)f.GetValue(o)!; } throw new MissingFieldException(n); }
    private static void SetFld(object o, string n, object? v) { for (var t = o.GetType(); t != null; t = t.BaseType) { var f = t.GetField(n, Flags); if (f != null) { f.SetValue(o, v); return; } } throw new MissingFieldException(n); }
    private async Task Frames(int n) { for (var i = 0; i < n; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); }
    private static readonly BindingFlags SnapFlags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    private static IReadOnlyList<ActorSnapshot> Snap(LevelRuntime rt) => ((IActorCombatBridge)rt.Bridge).SnapshotActors();
    private static ActorInstance? StateOf(LevelRuntime rt, int handle) => rt.Bridge is ActorSceneBridge b ? b.TryGetActorState(handle) : null;
    private static int KillAll(LevelRuntime rt) { var c = (IActorCombatBridge)rt.Bridge; var hs = Snap(rt).Where(s => s.IsZombie && s.IsAlive).Select(s => s.Handle).ToList(); var n = 0; foreach (var h in hs) if (c.KillActorWithLoot(h)) n++; return n; }
    public override void _Ready()
    {
        foreach (var a in OS.GetCmdlineUserArgs()) { if (a.StartsWith("--out=")) _outDir = a[6..]; else if (a.StartsWith("--tag=")) _tag = a[6..]; else if (a.StartsWith("--seed=")) _seed = uint.Parse(a[7..], CultureInfo.InvariantCulture); }
        _outDir = Path.GetFullPath(_outDir); _ = RunAsync();
    }
    private async Task RunAsync()
    {
        try
        {
            Directory.CreateDirectory(_outDir); Engine.TimeScale = 0; GetTree().Paused = false;
            var data = GameDataLoader.LoadEmbedded(); var rd = data.GetLevel(45).Definition;
            var profile = new Dictionary<string, object?> { ["Name"] = "r133", ["Language"] = "en", ["Level"] = 45, ["Unlocks"] = data.Plants.Select(p => p.Id).Append("SHOVEL").Distinct().ToList(), ["AdventureFinished"] = false, ["Purchases"] = 3 };
            var prof = Path.Combine(_outDir, _tag + "_profile.json"); File.WriteAllText(prof, JsonSerializer.Serialize(profile)); OS.SetEnvironment("PVZ_PROFILE_PATH", prof);
            var packed = GD.Load<PackedScene>("res://src/Scenes/LevelScene.tscn") ?? throw new Exception("no LevelScene"); var scene = packed.Instantiate<LevelScene>(); SetFld(scene, "_levelId", "5-5"); SetFld(scene, "_seed", _seed); AddChild(scene); await Frames(4);
            var rt = Fld<LevelRuntime>(scene, "_runtime");
            Check("5-5 boots routed Intro (dave1301) with no chooser and generic conveyor active", rt.Phase == LevelPhase.Intro && rd.Dave is not null && !rt.UsesSeedChooser && rt.IsConveyorActive && rd.ConveyorMode == "weighted_pool", $"phase={rt.Phase} chooser={rt.UsesSeedChooser} conv={rt.IsConveyorActive} preview={rt.StreetPreview?.Count} previewBungee={rt.StreetPreview?.ActorIds.Count(x => x == "Z_21")}");
            Check("5-5 street preview includes triple Bungee extras (3 Z_21 previews)", rt.StreetPreview is not null && rt.StreetPreview.ActorIds.Count(x => x == "Z_21") == 3, $"count={rt.StreetPreview?.Count} bungee={rt.StreetPreview?.ActorIds.Count(x => x == "Z_21")} mix={(rt.StreetPreview == null ? "" : string.Join(",", rt.StreetPreview.Entries.Where(e => e.Count > 0).Select(e => e.ActorId + "x" + e.Count)))}");
            var guard = 0; while (rt.Phase != LevelPhase.Battle && guard++ < 50000) rt.SeekTo(rt.TimelineTick + 1);
            Check("5-5 reaches Battle with conveyor HUD (no sun counter/standard seed bank/chooser), empty belt, 10 slots, counter199 after btick1", rt.Phase == LevelPhase.Battle && rt.IsConveyorActive && !rt.UsesStandardSeedBankHud && !rt.UsesSunCounter && !rt.UsesSeedChooser && rt.BattleCards.Count == 0 && rt.ConveyorCapacity == 10 && rt.ConveyorCounter == 199, $"phase={rt.Phase} tick={rt.BattleTick} cards={rt.BattleCards.Count} cap={rt.ConveyorCapacity} counter={rt.ConveyorCounter} wave={rt.WaveIndex}/{rt.WaveCount} cd={rt.WaveCountdown}");
            var addTick = -1; var g2 = 0; while (rt.BattleCards.Count == 0 && g2++ < 400) { rt.Step(); if (rt.BattleCards.Count > 0) addTick = rt.BattleTick; }
            Check("5-5 conveyor: initial belt empty; first card arrives at BattleTick200; free FromConveyor card from 4-card pool", addTick == 200 && rt.BattleCards.Count == 1 && rt.BattleCards[0].FromConveyor && rt.BattleCards[0].Cost == 0 && !rt.BattleCards[0].ShowPrice && rt.BattleCards[0].CardId is "FLOWER_POT" or "CHOMPER" or "PUMPKIN" or "CHERRY_BOMB", $"tick={addTick} id={rt.BattleCards.FirstOrDefault()?.CardId} offset={rt.BattleCards.FirstOrDefault()?.OffsetX}");
            var firstId = rt.BattleCards[0].CardId; var col = firstId == "FLOWER_POT" ? 4 : 0; var sel = rt.SelectBattleCard(0); var planted = sel && rt.TryPlantSelected(col, 0);
            Check("5-5 conveyor take/plant: free first card planted on roof, removed from belt, sun stays50", sel && planted && rt.BattleCards.Count == 0 && rt.Sun == 50 && Snap(rt).Any(s => s.IsPlant && s.IsAlive && s.Row == 0 && Math.Abs(s.X - BoardGeometry.GridToPixelX(col)) < 0.01f), $"card={firstId} sel={sel} planted={planted} cards={rt.BattleCards.Count} sun={rt.Sun} col={col}");
            var firstDropOk = false; var flag9Ok = false; var flag19Ok = false; var finalTick = 0; var waveDrops = new int[20]; var waveDirect = new int[20];
            // BattleTick200 first countdown spawned wave0 concurrently with the first conveyor card (both 200).
            var wave0Live = Snap(rt).Where(s => s.IsZombie && s.IsAlive).ToList(); var wave0Drops = rt.BungeeDropDroppedHandles.Count; var wave0Direct = rt.BungeeBlitzDirectBungeeCount;
            var wave0DroppedLive = wave0Live.Where(s => StateOf(rt, s.Handle) is { BungeeCarrierHandle: not 0 }).ToList();
            firstDropOk = rt.WaveIndex == 1 && wave0Drops > 0 && wave0Drops == rt.BungeeDropCarrierHandles.Count && wave0Direct == 0 && wave0DroppedLive.Count == wave0Drops && wave0DroppedLive.All(s => StateOf(rt, s.Handle) is { BungeeDropImmune: true } && (s.ActorId == "Z_01" || s.ActorId == "Z_02" || s.ActorId == "Z_03" || s.ActorId == "Z_22"));
            for (var forced = 0; forced < 20 && rt.WaveIndex < 20; forced++)
            {
                var wi = rt.WaveIndex; KillAll(rt); var before = Snap(rt).Where(s => s.IsZombie && s.IsAlive).Select(s => s.Handle).ToHashSet(); var db = rt.BungeeDropDroppedHandles.Count; var bb = rt.BungeeBlitzDirectBungeeCount; SetFld(rt, "_waveCountdown", 0); rt.Step();
                var dd = rt.BungeeDropDroppedHandles.Count - db; var di = rt.BungeeBlitzDirectBungeeCount - bb; waveDrops[wi] = dd; waveDirect[wi] = di;
                var fresh = Snap(rt).Where(s => s.IsZombie && s.IsAlive && !before.Contains(s.Handle)).ToList();
                if (wi == 9) flag9Ok = di == 5 && dd == 0 && fresh.Count == 5 && fresh.All(s => s.ActorId == "Z_21") && rt.WaveIndex == 10;
                if (wi == 19) { finalTick = rt.BattleTick; flag19Ok = di == 5 && dd > 0 && fresh.Any(s => s.ActorId != "Z_21" && StateOf(rt, s.Handle) is { BungeeCarrierHandle: not 0 }); }
            }
            Check("5-5 wave0 Bungee Blitz: composed wave drops every zombie via 1:1 Bungee carrier Relation/DropImmune, no direct carrier counted as dropped", firstDropOk, $"wave0 drops={wave0Drops} direct={wave0Direct} carriers={rt.BungeeDropCarrierHandles.Count} dropped={rt.BungeeDropDroppedHandles.Count}");
            Check("5-5 flag9: exactly five directly-added BUNGEE zombies, zero BungeeDropDropped/normal/FLAG", flag9Ok, $"wave9 drops={waveDrops[9]} direct={waveDirect[9]} totalDropped={rt.BungeeDropSpawnedCount} totalDirect={rt.BungeeBlitzDirectBungeeCount}");
            Check("5-5 flag19: five direct BUNGEE + normal flag wave drops (non-Bungee via carriers)", flag19Ok, $"wave19 drops={waveDrops[19]} direct={waveDirect[19]} totalDropped={rt.BungeeDropSpawnedCount} totalDirect={rt.BungeeBlitzDirectBungeeCount}");
            // Final wave zombies must remain alive: with WinLevel's zero-enemy condition the
            // timer still reaches0 first (source Update order), but killing the whole wave makes
            // the runtime win immediately and no further SpawnZombiesFromGraves ticks occur.
            var skyGuard = 0; while (rt.SkyDropSpawnedCount == 0 && rt.Phase == LevelPhase.Battle && skyGuard++ < 350) { rt.Step(); }
            var delta = rt.BattleTick - finalTick;
            Check("5-5 final-wave +200t SpawnZombiesFromSky: 3 dropped, count3/points5 from BungeeBlitz data, carriers3, drop relation bound", rt.SkyDropSpawnedCount == 3 && rt.SkyDropCarrierHandles.Count == 3 && delta is >= 199 and <= 201, $"delta={delta} sky={rt.SkyDropSpawnedCount} carriers={rt.SkyDropCarrierHandles.Count} tick={rt.BattleTick} guard={skyGuard}");
            GD.Print($"R133 SUMMARY tag={_tag} pass={_passed} fail={_failed} seed={_seed} waveDrops=[{string.Join(",", waveDrops)}] waveDirect=[{string.Join(",", waveDirect)}] addTick={addTick} firstCard={firstId}");
        }
        catch (Exception e) { _failed++; GD.Print("R133 EXCEPTION " + e); GD.Print($"R133 SUMMARY tag={_tag} pass={_passed} fail={_failed}"); }
        await Frames(2); GetTree().Quit(_failed == 0 ? 0 : 1);
    }
}
