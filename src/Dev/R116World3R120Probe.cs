using System;
using System.Collections;
using System.Collections.Generic;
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
using PVZGodotZP.Presentation.Actors;
using PVZGodotZP.Presentation.Reanim;
using PVZGodotZP.Simulation;

namespace PVZGodotZP.Dev;

/// <summary>
/// r116 3-10 (last world-3 level) independent real-window probe (non-headless, fixed seed 20261213,
/// Engine.TimeScale=0 with explicit LevelRuntime.Step through the real LevelScene/ActorSceneBridge/Actor pipeline).
/// A. 3-10 v3 data, chooser 24 (same pool as 3-9), route 30, P_25 SEA_SHROOM award presentation-only metadata.
/// B. Same-battle full mix: 10 chosen cards; TORCHWOOD+fire pea, JALAPENO row burn, SPIKEWEED, THREEPEATER
///    three-row volley, SQUASH one-shot, TANGLE_KELP grab/drag, TALL_NUT land + LilyPad-top blockers against
///    Z_05 pole vaulter / Z_15 dolphin, Z_12 Snorkel dive, Z_13 Zamboni ice, Z_14 Bobsled team on that ice.
/// C. 30 real waves seed 20261213 with the original x3 budgets: actual spawn kinds == composed lists
///    (or the source Z_14 ice-gate 4xZ_01 substitute with the live CanAddBobSled decision), forced w10/w20,
///    forced+missing w30, flags; then SEA_SHROOM award packet/fade/Award screenshot, zh+en text, Level 31,
///    Unlocks += SEA_SHROOM, next 4-1 is still a legacy pending rebuild page.
/// D. 3-1..3-9 chooser/battle pool regressions + 4-1..5-10 remain legacy pending.
/// </summary>
public partial class R116World3R120Probe : Node2D
{
    private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;
    private string _outDir = "work/r116-seashroom-probe";
    private string _tag = "r120_310";
    private uint _seed = 20261213u;
    private int _passed, _failed;
    private static string F(float v) => v.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);

    private void Check(string name, bool ok, string detail = "")
    {
        if (ok) _passed++; else _failed++;
        GD.Print((ok ? "R120 MIX PASS " : "R120 MIX FAIL ") + name + (detail.Length > 0 ? " detail=" + detail : ""));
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
            else if (arg.StartsWith("--seed=", StringComparison.Ordinal)) _seed = uint.Parse(arg[7..]);
        }
        _outDir = Path.GetFullPath(_outDir);
        _ = RunAsync();
    }

    private string WriteProfile(string name, int levelOrdinal, IReadOnlyList<string> unlocks, string language = "zh-Hans")
    {
        var list = unlocks.ToList();
        if (!list.Contains("SHOVEL")) list.Add("SHOVEL");
        var payload = new Dictionary<string, object?>
        {
            ["Name"] = name, ["Language"] = language, ["Level"] = levelOrdinal, ["Unlocks"] = list,
            ["AdventureFinished"] = false, ["Purchases"] = 0,
        };
        var dir = Path.Combine(_outDir, "profiles");
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, name + ".json");
        File.WriteAllText(path, JsonSerializer.Serialize(payload));
        return path;
    }

    private async Task Shot(string name)
    {
        await Frames(2);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        var image = GetViewport().GetTexture()?.GetImage();
        if (image == null) { Check("capture " + name, false, "no viewport image"); return; }
        var path = Path.Combine(_outDir, _tag + "_" + name + ".png");
        var err = image.SavePng(path);
        Check("capture " + name, err == Error.Ok && File.Exists(path), "size=" + image.GetWidth() + "x" + image.GetHeight());
    }

    private static T Fld<T>(object o, string name) => (T)o.GetType().GetField(name, Flags)!.GetValue(o)!;
    private static void SetFld(object o, string name, object value) => o.GetType().GetField(name, Flags)!.SetValue(o, value);
    private static LevelRuntime Runtime(LevelScene s) => Fld<LevelRuntime>(s, "_runtime");
    private static string Describe(LevelRuntime rt) => "phase=" + rt.Phase + " tick=" + rt.Tick + " btick=" + rt.BattleTick + " wave=" + rt.WaveIndex + "/" + rt.WaveCount + " seed=" + rt.Seed + " sun=" + rt.Sun;

    private static void ConfirmThroughScene(LevelScene scene, IReadOnlyList<string> picks)
    {
        var confirm = typeof(LevelScene).GetMethod("ConfirmChooser", Flags, null, new[] { typeof(IReadOnlyList<string>) }, null)!;
        confirm.Invoke(scene, new object[] { picks });
        typeof(LevelScene).GetMethod("AdvanceChooserForTest", Flags)!.Invoke(scene, new object[] { 200 });
    }

    private static int Slot(LevelRuntime rt, string seed)
    {
        for (var i = 0; i < rt.BattleCards.Count; i++)
            if (string.Equals(rt.BattleCards[i].SeedId, seed, StringComparison.Ordinal)) return i;
        return -1;
    }

    private static IReadOnlyList<ActorSnapshot> Snap(LevelRuntime rt) =>
        ((IActorCombatBridge)rt.Bridge).SnapshotActors();

    private static int KillAliveZombies(LevelRuntime rt)
    {
        if (rt.Bridge is not IActorCombatBridge combat) return 0;
        var n = 0;
        foreach (var s in combat.SnapshotActors().ToList())
            if (s.IsZombie && s.IsAlive && combat.KillActorWithLoot(s.Handle)) n++;
        return n;
    }

    private static ActorInstance? StateOf(LevelRuntime rt, long handle) =>
        rt.Bridge is ActorSceneBridge b ? b.TryGetActorState((int)handle) : null;

    private static Actor? ActorNode(LevelScene scene, long handle)
    {
        if (Runtime(scene).Bridge is not ActorSceneBridge b) return null;
        var actors = (IDictionary)typeof(ActorSceneBridge).GetField("_actors", Flags)!.GetValue(b)!;
        foreach (DictionaryEntry e in actors)
            if (e.Value is Actor a && a.Handle == handle) return a;
        return null;
    }

    private async Task<(LevelScene Scene, LevelRuntime Runtime)> BootAsync(string levelId)
    {
        var packed = GD.Load<PackedScene>("res://src/Scenes/LevelScene.tscn") ?? throw new Exception("LevelScene missing");
        var scene = packed.Instantiate<LevelScene>();
        typeof(LevelScene).GetField("_levelId", Flags)!.SetValue(scene, levelId);
        typeof(LevelScene).GetField("_seed", Flags)!.SetValue(scene, _seed);
        AddChild(scene);
        await Frames(3);
        return (scene, Runtime(scene));
    }

    private static (long Handle, ActorInstance? State) SpawnAt(LevelScene scene, LevelRuntime rt, string id, float x, int row)
    {
        var before = Snap(rt).Where(s => s.IsZombie).Select(s => s.Handle).ToHashSet();
        if (!rt.SpawnZombieAtForTest(id, x, row)) return (0, null);
        var ns = Snap(rt).Where(s => s.IsZombie && !before.Contains(s.Handle)).OrderByDescending(s => s.Handle).FirstOrDefault();
        if (ns.Handle == 0) return (0, null);
        return (ns.Handle, StateOf(rt, ns.Handle));
    }

    private async Task ConfirmChooserAndBattle(LevelScene scene, LevelRuntime rt, IReadOnlyList<string> picks)
    {
        var guard = 0;
        while (rt.Phase != LevelPhase.Chooser && rt.Phase != LevelPhase.Battle && guard++ < 100000) rt.Step();
        if (rt.Phase == LevelPhase.Chooser) ConfirmThroughScene(scene, picks);
        guard = 0;
        while (rt.Phase != LevelPhase.Battle && guard++ < 100000) rt.Step();
    }

    private static void FreezeWaves(LevelRuntime rt)
    {
        SetFld(rt, "_waveCountdown", 1000000);
        SetFld(rt, "_waveCountdownStart", 1000000);
        SetFld(rt, "_zombieHealthToNextWave", -1);
    }

    private static readonly string[] Pool310 =
    {
        "PEASHOOTER", "SUNFLOWER", "CHERRY_BOMB", "WALL_NUT", "POTATO_MINE", "SNOW_PEA", "CHOMPER", "REPEATER",
        "PUFF_SHROOM", "SUN_SHROOM", "FUME_SHROOM", "GRAVE_BUSTER", "HYPNO_SHROOM", "SCAREDY_SHROOM", "ICE_SHROOM",
        "DOOM_SHROOM", "LILY_PAD", "SQUASH", "THREEPEATER", "TANGLE_KELP", "JALAPENO", "SPIKEWEED", "TORCHWOOD", "TALL_NUT",
    };
    private static readonly string[] Picks310 = { "PEASHOOTER", "SUNFLOWER", "TALL_NUT", "LILY_PAD", "SQUASH", "JALAPENO" };
    private static readonly string[] PicksMixed = { "PEASHOOTER", "SUNFLOWER", "TALL_NUT", "LILY_PAD", "SQUASH", "JALAPENO", "SPIKEWEED", "TORCHWOOD", "THREEPEATER", "TANGLE_KELP" };

    private static (long Handle, ActorInstance? State) PlantAt(LevelRuntime rt, int gridX, int row)
    {
        var x = BoardGeometry.GridToPixelX(gridX);
        foreach (var s in Snap(rt))
            if (s.IsPlant && s.IsAlive && s.Row == row && Math.Abs(s.X - x) < 0.5f)
                return (s.Handle, StateOf(rt, s.Handle));
        return (0, null);
    }

    private static (long Handle, ActorInstance? State) TopPlantAt(LevelRuntime rt, int gridX, int row)
    {
        var x = BoardGeometry.GridToPixelX(gridX);
        var found = ((0L, (ActorInstance?)null));
        foreach (var s in Snap(rt))
            if (s.IsPlant && s.IsAlive && s.Row == row && Math.Abs(s.X - x) < 0.5f && !(s.IsBasePlant))
                found = (s.Handle, StateOf(rt, s.Handle));
        return found;
    }

    private async Task<(LevelScene Scene, LevelRuntime Runtime)> NewBattleAsync(string profileName, string levelId, int ordinal, IReadOnlyList<string> unlocks, IReadOnlyList<string> picks, string language = "zh-Hans")
    {
        OS.SetEnvironment("PVZ_PROFILE_PATH", WriteProfile(profileName + "_" + _tag, ordinal, unlocks, language));
        var (scene, rt) = await BootAsync(levelId);
        await ConfirmChooserAndBattle(scene, rt, picks);
        FreezeWaves(rt);
        SetFld(rt, "_battleSun", 9999);
        return (scene, rt);
    }

    private static float RowTop(LevelRuntime rt, int row) => BoardGeometry.GridToPixelY(0, row, rt.Plan.Terrain);

    private static void FinishMower(LevelRuntime rt, int row)
    {
        var mowers = Fld<Dictionary<int, MowerRuntime>>(rt, "_mowers");
        if (mowers.TryGetValue(row, out var mower)) mower.Phase = MowerPhase.Finished;
    }

    private async Task RunAsync()
    {
        var scenes = new List<LevelScene>();
        try
        {
            Directory.CreateDirectory(_outDir);
            Engine.TimeScale = 0.0;
            GetTree().Paused = false;
            var data = GameDataLoader.LoadEmbedded();
            var cat = ActorCatalog.LoadEmbedded();
            Check("fixed seed is 20261213", _seed == 20261213u, "seed=" + _seed);
            CheckData(data, cat);
            await RunMixedAsync(data, cat);
            await RunWavesAndSeaAsync(data, cat);
            await RunRegressionsAsync();
        }
        catch (Exception ex)
        {
            Check("probe exception", false, ex.GetType().Name + ": " + ex.Message + " | " + (ex.StackTrace?.Split('\n').FirstOrDefault() ?? ""));
            GD.PrintErr("R120 MIX EXCEPTION " + ex);
        }
        finally
        {
            GD.Print("R120 MIX SUMMARY pass=" + _passed + " fail=" + _failed);
            foreach (var s in scenes) { if (GodotObject.IsInstanceValid(s)) s.QueueFree(); }
            await Frames(2);
            GetTree().Quit(_failed == 0 ? 0 : 1);
        }
    }
}
