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
using PVZGodotZP.Level;
using PVZGodotZP.Presentation.Reanim;

namespace PVZGodotZP.Dev;

/// <summary>
/// r162 Round8 ordinary-level RAKE real-window probe (1-1, no-chooser policy, RAKE=1):
/// source CutScene::Update 1384-1387 → PlaceLawnItems → Board::PlaceRake: the natural boot
/// must place at gridX 7, row = mPlantRow NORMAL only (1-1 first-time: row2), consume exactly
/// one charge and one Rnd(1) row-weight token. Then the natural first wave's zombie must be
/// pulled into the rake row (PickRowForNewZombie 2574-2583 ATTRACTING→WAITING, no row draw).
/// Also verifies the persisted StorePurchases RAKE 1→0. No reflection calls to product logic.
/// </summary>
public partial class R162OrdinaryRakeProbe : Node2D
{
    private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;
    private string _outDir = "work/r162-ordinary-rake";
    private string _tag = "r162-rake11";
    private uint _seed = 20261213u;
    private int _passed, _failed;

    private void Check(string name, bool ok, string detail = "")
    {
        if (ok) _passed++; else _failed++;
        GD.Print((ok ? "R162 PASS " : "R162 FAIL ") + name + (detail.Length > 0 ? " detail=" + detail : ""));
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

    private string WriteProfile(string name, int rake)
    {
        Directory.CreateDirectory(Path.Combine(_outDir, "profiles"));
        var path = Path.Combine(_outDir, "profiles", name + "_" + _tag + ".json");
        File.WriteAllText(path, JsonSerializer.Serialize(new Dictionary<string, object?>
        {
            ["Name"] = name, ["Language"] = "en", ["Level"] = 1,
            ["Unlocks"] = new[] { "PEASHOOTER", "SUNFLOWER" }, ["AdventureFinished"] = false,
            ["Purchases"] = 0,
            ["StorePurchases"] = rake > 0 ? new Dictionary<string, int> { ["RAKE"] = rake } : new Dictionary<string, int>(),
        }));
        return path;
    }

    private static int ReadPersistedRake(string path)
    {
        try
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(path));
            var root = doc.RootElement;
            var profile = root.TryGetProperty("Profiles", out var profiles) ? profiles.EnumerateArray().First() : root;
            if (!profile.TryGetProperty("StorePurchases", out var store)) return 0;
            return store.TryGetProperty("RAKE", out var v) ? v.GetInt32() : 0;
        }
        catch { return -1; }
    }

    private async Task<(LevelScene Scene, LevelRuntime Rt)> Boot(PackedScene packed, string profileName, int rake)
    {
        var path = WriteProfile(profileName, rake);
        OS.SetEnvironment("PVZ_PROFILE_PATH", path);
        var scene = packed.Instantiate<LevelScene>();
        typeof(LevelScene).GetField("_levelId", Flags)!.SetValue(scene, "1-1");
        typeof(LevelScene).GetField("_seed", Flags)!.SetValue(scene, _seed);
        AddChild(scene); await Frames(3);
        var rt = (LevelRuntime)typeof(LevelScene).GetField("_runtime", Flags)!.GetValue(scene)!;
        return (scene, rt);
    }

    private async Task RunAsync()
    {
        LevelScene? scene = null;
        try
        {
            Directory.CreateDirectory(_outDir);
            Engine.TimeScale = 0.0; GetTree().Paused = false;
            var packed = GD.Load<PackedScene>("res://src/Scenes/LevelScene.tscn") ?? throw new Exception("LevelScene missing");

            var (s1, rt) = await Boot(packed, "r162_rake", 1); scene = s1;
            Check("1-1 natural boot (RAKE=1, 2 unlocks → chooser decision hides chooser): Intro + PlaceRake placed rake BEFORE any simulation",
                rt.Phase == LevelPhase.Intro && !rt.ChooserEnabled && rt.ScaryPotterStage == 0 &&
                rt.ScaryPotterRakes.Count == 1 && rt.ScaryPotterRakeChargesAtStart == 1 &&
                rt.ScaryPotterRakeCharges == 0 && rt.ScaryPotterRakeChargesUsed == 1 &&
                rt.ScaryPotterRakes[0].Column == 7 && rt.ScaryPotterRakes[0].Row == 2 &&
                rt.ScaryPotterRakes[0].Phase == ScaryPotterRakePhase.Attracting &&
                rt.ScaryPotterRakes[0].AnimTime == 0f && rt.ScaryPotterRakes[0].AnimRate == 0f,
                $"phase={rt.Phase} chooser={rt.ChooserEnabled} rakes={rt.ScaryPotterRakes.Count} charges={rt.ScaryPotterRakeCharges} used={rt.ScaryPotterRakeChargesUsed} pos={(rt.ScaryPotterRakes.Count > 0 ? rt.ScaryPotterRakes[0].Column + "," + rt.ScaryPotterRakes[0].Row : "none")}");
            var rngField = typeof(LevelRuntime).GetField("_rng", Flags)!;
            var mainRng = (Mt19937)rngField.GetValue(rt)!;
            var mainRngHash = mainRng.StateHash();
            var profilePath = Path.Combine(_outDir, "profiles", "r162_rake_" + _tag + ".json");
            Check("ordinary-level RAKE charge persisted 1→0 in the real profile (same persistence as ScaryPotter)", ReadPersistedRake(profilePath) == 0, "persisted=" + ReadPersistedRake(profilePath));
            var players = (System.Collections.IList)typeof(LevelScene).GetField("_scaryPotterRakePlayers", Flags)!.GetValue(s1)!;
            var player = players.Count > 0 ? players[0] as ReanimPlayer : null;
            Check("ordinary-level view: RAKE ReanimPlayer exists/visible, Rake/anim_all 8 frames at col7+20,row2, z=row*10-1",
                player != null && player.Visible && player.CurrentAnimation?.Name == "anim_all" && player.CurrentAnimation.FrameCount == 8 &&
                Math.Abs(player.Position.X - (BoardGeometry.GridToPixelX(7) + 20f)) < 0.01f && player.ZIndex == RowBandZ.Grave(2),
                $"visible={player?.Visible} anim={player?.CurrentAnimation?.Name} pos={player?.Position} z={player?.ZIndex}");
            await Frames(2);
            var img = GetViewport().GetTexture()?.GetImage();
            var shot = Path.Combine(_outDir, _tag + "_ordinary_rake_intro_f0.png");
            var shotOk = img != null && img.SavePng(shot) == Error.Ok;
            Check("capture ordinary 1-1 RAKE intro frame0", shotOk, shot);
            s1.QueueFree(); await Frames(3); scene = null;

            // Baseline RAKE=0: same seed, same two unlocks. The only ctor RNG difference between the
            // two boots must be the rake row draw: NextBelow(1) for 1-1's single NORMAL row (row2).
            var (s0, rt0) = await Boot(packed, "r162_norake", 0); scene = s0;
            var baseline0 = rt0.Phase;
            var zeroRng = ((Mt19937)rngField.GetValue(rt0)!).Clone();
            Check("baseline 1-1 RAKE=0: Intro, no rake, no consumed charge",
                rt0.Phase == baseline0 && rt0.Phase == LevelPhase.Intro && rt0.ScaryPotterRakes.Count == 0 &&
                rt0.ScaryPotterRakeCharges == 0 && rt0.ScaryPotterRakeChargesUsed == 0,
                $"phase={rt0.Phase} rakes={rt0.ScaryPotterRakes.Count} used={rt0.ScaryPotterRakeChargesUsed}");
            var baselineHash = ((Mt19937)rngField.GetValue(rt0)!).StateHash();
            var oracle = zeroRng; _ = oracle.NextBelow(1);
            Check("RAKE=1 boot consumed exactly one extra row-weight Rnd(1) token vs RAKE=0 (oracle NextBelow(1) state hash equal)",
                mainRngHash != baselineHash && oracle.StateHash() == mainRngHash,
                $"main={mainRngHash} baseline={baselineHash} oracle={oracle.StateHash()}");
            s0.QueueFree(); await Frames(3); scene = null;

            // Fresh RAKE=1 natural scene through first wave (no reflection product calls).
            var (s2, rt2) = await Boot(packed, "r162_wave", 1); scene = s2;
            rt = rt2;
            var guard = 0;
            while (rt.Phase != LevelPhase.Battle && guard++ < 300000)
            {
                if (rt.Phase == LevelPhase.Intro && rt.DaveDialogueActive) rt.AdvanceDaveDialogue();
                else rt.SeekTo(rt.TimelineTick + 1);
            }
            Check("1-1 natural Intro→Battle reached with the intro rake alive (charges0/used1)",
                rt.Phase == LevelPhase.Battle && rt.ScaryPotterRakes.Count == 1 && rt.ScaryPotterRakeChargesUsed == 1,
                $"phase={rt.Phase} tick={rt.TimelineTick} start={rt.BattleStartTick} rakes={rt.ScaryPotterRakes.Count}");
            guard = 0;
            while (rt.WaveIndex < 1 && guard++ < 6000) rt.Step();
            var zombies = rt.Bridge is IActorCombatBridge cb
                ? cb.SnapshotActors().Where(z => z.IsZombie && z.IsAlive).ToList() : new List<ActorSnapshot>();
            Check("first natural wave: zombie pulled into rake row2 by PickRowForNewZombie; rake ATTRACTING→WAITING (26→27) without row draw",
                rt.WaveIndex >= 1 && rt.ScaryPotterRakes.Count == 1 &&
                rt.ScaryPotterRakes[0].Phase == ScaryPotterRakePhase.Waiting && rt.ScaryPotterRakes[0].Row == 2 &&
                zombies.Count >= 1 && zombies.Any(z => z.Row == 2),
                $"wave={rt.WaveIndex} steps={guard} rakePhase={(int)rt.ScaryPotterRakes[0].Phase} zombies=[{string.Join(",", zombies.Select(z => z.ActorId + "@row" + z.Row))}]");
            Check("rake row attraction did not consume another rake charge or alter the row (col7,row2,charges0,used1)",
                rt.ScaryPotterRakeChargesUsed == 1 && rt.ScaryPotterRakeCharges == 0 &&
                rt.ScaryPotterRakes[0].Column == 7 && rt.ScaryPotterRakes[0].Row == 2,
                $"used={rt.ScaryPotterRakeChargesUsed} col={rt.ScaryPotterRakes[0].Column} row={rt.ScaryPotterRakes[0].Row}");
            // R4-P1: at the spawn tick Z_01 is still at x~784 (off the 800px view). Let the
            // already row-pulled (WAITING) zombie walk into view, then wait for actual rendered
            // frames before GetImage so the capture is the real Battle HUD + Z_01, not Intro.
            var zHandle = zombies.First(z => z.Row == 2).Handle;
            var approach = 0; var nearX = 9999f;
            while (approach++ < 3000)
            {
                if (rt.Bridge is IActorCombatBridge cs)
                {
                    var near = cs.SnapshotActors().FirstOrDefault(z => z.Handle == zHandle && z.IsZombie);
                    nearX = near.X;
                    if (near.IsAlive && near.Row == 2 && near.X <= 650f) break;
                }
                rt.Step();
            }
            Check("row-attracted Z_01 walks into view at x<=650 (still row2, alive, rake WAITING, no extra charge)",
                nearX <= 650f && rt.ScaryPotterRakeChargesUsed == 1 && rt.ScaryPotterRakeCharges == 0 &&
                rt.ScaryPotterRakes.Count == 1 && rt.ScaryPotterRakes[0].Phase == ScaryPotterRakePhase.Waiting &&
                (rt.Bridge is IActorCombatBridge cn && cn.SnapshotActors().Any(z => z.Handle == zHandle && z.IsAlive && z.Row == 2)),
                $"approach={approach} nearX={nearX} phase={(int)rt.ScaryPotterRakes[0].Phase}");
            await Frames(2);
            var shot2 = Path.Combine(_outDir, _tag + "_ordinary_rake_wave_attract.png");
            var img2 = GetViewport().GetTexture()?.GetImage();
            Check("capture ordinary 1-1 RAKE wave attract frame", img2 != null && img2.SavePng(shot2) == Error.Ok, shot2);
            s2.QueueFree(); await Frames(3); scene = null;

            // ---- chooser-enabled path: 4-1, full unlocks → SeedChooserPolicy shows the chooser ----
            var data = PVZGodotZP.Data.GameDataLoader.LoadEmbedded();
            var all = data.Plants.Select(x => x.Id).Distinct().ToList();
            if (!all.Contains("SHOVEL")) all.Add("SHOVEL");
            Directory.CreateDirectory(Path.Combine(_outDir, "profiles"));
            var chooserProfile = Path.Combine(_outDir, "profiles", "r162_chooser_" + _tag + ".json");
            File.WriteAllText(chooserProfile, JsonSerializer.Serialize(new Dictionary<string, object?>
            {
                ["Name"] = "r162_chooser", ["Language"] = "en", ["Level"] = 31, ["Unlocks"] = all,
                ["AdventureFinished"] = false, ["Purchases"] = 0,
                ["StorePurchases"] = new Dictionary<string, int> { ["RAKE"] = 1 },
            }));
            OS.SetEnvironment("PVZ_PROFILE_PATH", chooserProfile);
            var chooserScene = packed.Instantiate<LevelScene>();
            typeof(LevelScene).GetField("_levelId", Flags)!.SetValue(chooserScene, "4-1");
            typeof(LevelScene).GetField("_seed", Flags)!.SetValue(chooserScene, _seed);
            AddChild(chooserScene); await Frames(3); scene = chooserScene;
            var crt = (LevelRuntime)typeof(LevelScene).GetField("_runtime", Flags)!.GetValue(chooserScene)!;
            Check("chooser-enabled 4-1 (all unlocks): ChooserEnabled=true; rake DEFERRED before confirm (0 rakes, charge1, not in ctor)",
                crt.ChooserEnabled && crt.Phase == LevelPhase.Intro && crt.ScaryPotterRakes.Count == 0 && crt.ScaryPotterRakeCharges == 1 &&
                crt.ScaryPotterRakeChargesUsed == 0,
                $"chooser={crt.ChooserEnabled} phase={crt.Phase} rakes={crt.ScaryPotterRakes.Count} charge={crt.ScaryPotterRakeCharges}");
            var sawChooser = false; var sawLawn = false; var placedAtConfirm = false; var placedTimeline = -1;
            var cguard = 0;
            while (crt.Phase != LevelPhase.Battle && cguard++ < 50000)
            {
                if (crt.Phase == LevelPhase.Chooser)
                {
                    if (sawChooser) throw new Exception("4-1 chooser stuck after confirm");
                    sawChooser = true;
                    var confirm = typeof(LevelScene).GetMethod("ConfirmChooser", Flags, null,
                        new[] { typeof(IReadOnlyList<string>) }, null)!;
                    confirm.Invoke(chooserScene, new object[] { (IReadOnlyList<string>)new[] { "PEASHOOTER", "SUNFLOWER", "WALL_NUT", "LILY_PAD", "SEA_SHROOM", "TORCHWOOD" } });
                    typeof(LevelScene).GetMethod("AdvanceChooserForTest", Flags)!.Invoke(chooserScene, new object[] { 200 });
                    placedAtConfirm = crt.ScaryPotterRakes.Count > 0;
                    if (placedAtConfirm) placedTimeline = crt.TimelineTick;
                    continue;
                }
                if (crt.Phase == LevelPhase.LawnLay) sawLawn = true;
                if (placedTimeline < 0 && crt.ScaryPotterRakes.Count > 0) placedTimeline = crt.TimelineTick;
                crt.SeekTo(crt.TimelineTick + 1);
            }
            if (placedTimeline < 0 && crt.ScaryPotterRakes.Count > 0) placedTimeline = crt.TimelineTick;
            Check("chooser 4-1: rake is NOT placed at Let's Rock; it is placed at the pan-left cutscene (before Battle); charge 1→0 used1 col7 row∈normal rows{0,1,4,5}",
                sawChooser && sawLawn && !placedAtConfirm && placedTimeline > 0 && crt.Phase == LevelPhase.Battle &&
                crt.ScaryPotterRakeCharges == 0 && crt.ScaryPotterRakeChargesUsed == 1 && crt.ScaryPotterRakes.Count == 1 &&
                crt.ScaryPotterRakes[0].Column == 7 && new[] { 0, 1, 4, 5 }.Contains(crt.ScaryPotterRakes[0].Row) &&
                crt.ScaryPotterRakes[0].Phase == ScaryPotterRakePhase.Attracting,
                $"sawChooser={sawChooser} sawLawn={sawLawn} placedAtConfirm={placedAtConfirm} placedTimeline={placedTimeline} phase={crt.Phase} charge={crt.ScaryPotterRakeCharges} used={crt.ScaryPotterRakeChargesUsed} col={crt.ScaryPotterRakes.FirstOrDefault()?.Column} row={crt.ScaryPotterRakes.FirstOrDefault()?.Row} battleTimeline={crt.TimelineTick}");
            Check("chooser 4-1: only one rake placed by Battle and charge stays 0 (mPlacedLawnItems one-shot)",
                crt.ScaryPotterRakes.Count == 1 && crt.ScaryPotterRakeChargesUsed == 1 && crt.ScaryPotterRakeCharges == 0,
                $"rakes={crt.ScaryPotterRakes.Count} used={crt.ScaryPotterRakeChargesUsed} charge={crt.ScaryPotterRakeCharges}");
        }
        catch (Exception ex)
        {
            Check("probe no exception", false, ex.ToString());
        }
        finally
        {
            try { scene?.QueueFree(); } catch { }
            GD.Print($"R162 ORDINARY RAKE SUMMARY tag={_tag} pass={_passed} fail={_failed} seed={_seed}");
            await Frames(2);
            GetTree().Quit(_failed == 0 ? 0 : 1);
        }
    }
}
