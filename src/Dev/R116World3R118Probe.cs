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
/// r116 3-8 independent real-window probe (non-headless, fixed seed 20261213, Engine.TimeScale=0
/// with explicit LevelRuntime.Step through the real LevelScene/ActorSceneBridge/Actor pipeline).
/// A. 3-8 v3 data, chooser 23 incl TORCHWOOD, battle reach.
/// B. P_23 TORCHWOOD: land + LilyPad-top, PEA->FIRE_PEA conversion (rate 50..80), 40/13 splash +
///    flags, FIRE_PEA reanim + impact, SNOW_PEA->PEA (no chill), PUFF/SCAREDY not converted,
///    torchwood clip skip, attack-zone conversion boundary, eaten by a walker, top-layer targeting.
/// C. Z_15 DOLPHIN_RIDER: ride in water rows (IntoPool/Riding), jump the first plant (top plant of
///    LilyPad cell), lose dolphin (WalkingInPool), exit pool (WalkingWithoutDolphin), waterline
///    clips + draw offsets, damage off-ground gates, hit/death differences, mind-controlled turn.
/// D. 20 real waves for seed 20261213: w10/w19 intro+forced DOLPHIN actual, water rows only.
/// E. TALL_NUT award text/art/persist Level 29, next 3-9 pending page.
/// F. 3-1..3-7 chooser/battle regressions incl LilyPad+top Peashooter and Spikeweed hit.
/// </summary>
public partial class R116World3R118Probe : Node2D
{
    private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;
    private string _outDir = "work/r116-torchwood-probe";
    private string _tag = "r118_38";
    private uint _seed = 20261213u;
    private int _passed, _failed;
    private static string F(float v) => v.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);

    private void Check(string name, bool ok, string detail = "")
    {
        if (ok) _passed++; else _failed++;
        GD.Print((ok ? "R118 TORCH PASS " : "R118 TORCH FAIL ") + name + (detail.Length > 0 ? " detail=" + detail : ""));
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

    private string WriteProfile(string name, int levelOrdinal, IReadOnlyList<string> unlocks)
    {
        var list = unlocks.ToList();
        if (!list.Contains("SHOVEL")) list.Add("SHOVEL");
        var payload = new Dictionary<string, object?>
        {
            ["Name"] = name, ["Language"] = "zh-Hans", ["Level"] = levelOrdinal, ["Unlocks"] = list,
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

    private static readonly string[] Pool38 =
    {
        "PEASHOOTER", "SUNFLOWER", "CHERRY_BOMB", "WALL_NUT", "POTATO_MINE", "SNOW_PEA", "CHOMPER", "REPEATER",
        "PUFF_SHROOM", "SUN_SHROOM", "FUME_SHROOM", "GRAVE_BUSTER", "HYPNO_SHROOM", "SCAREDY_SHROOM", "ICE_SHROOM",
        "DOOM_SHROOM", "LILY_PAD", "SQUASH", "THREEPEATER", "TANGLE_KELP", "JALAPENO", "SPIKEWEED", "TORCHWOOD",
    };
    private static readonly string[] Picks38 = { "PEASHOOTER", "SNOW_PEA", "TORCHWOOD", "LILY_PAD", "SUNFLOWER", "JALAPENO" };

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

    private async Task<(LevelScene Scene, LevelRuntime Runtime)> NewBattleAsync(string profileName, string levelId, int ordinal, IReadOnlyList<string> unlocks, IReadOnlyList<string> picks)
    {
        OS.SetEnvironment("PVZ_PROFILE_PATH", WriteProfile(profileName + "_" + _tag, ordinal, unlocks));
        var (scene, rt) = await BootAsync(levelId);
        await ConfirmChooserAndBattle(scene, rt, picks);
        FreezeWaves(rt);
        SetFld(rt, "_battleSun", 9999);
        return (scene, rt);
    }

    private static float RowTop(LevelRuntime rt, int row) => BoardGeometry.GridToPixelY(0, row, rt.Plan.Terrain);

    /// <summary>Spend a row's mower for probe scenarios that let a zombie walk all the way to the house edge.</summary>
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

            // ============================================ A. data
            var def38 = data.GetLevel(28).Definition;
            var plan38 = LevelInterpreter.Interpret(def38, data);
            Check("3-8 v3: schemaVersion 3, capabilities.levelScene, terrain pool 6 rows playable 0..5, background3",
                def38.SchemaVersion == 3 && def38.Capabilities?.LevelScene == true && def38.Terrain.Kind == "pool" &&
                def38.Terrain.Rows == 6 && def38.Terrain.PlayableRows.Count == 6 && def38.Background?.Texture == "background3.jpg" &&
                def38.Presentation?.Background == "background3.jpg" && def38.Presentation?.BackgroundOffsetX == -220 &&
                def38.Presentation?.SeedBankSlots == 6 && def38.FirstCountdownReplay == 1800 &&
                def38.Intro?.DurationTicks == 8380 && def38.ReadySetPlant?.Enabled == true && def38.Lawn?.MowerEntryTicks == 550,
                "schema=" + def38.SchemaVersion + " bg=" + def38.Background?.Texture + " intro=" + def38.Intro?.DurationTicks);
            Check("3-8 chooser: 23 cards, first 22 equal the 3-7 pool, last TORCHWOOD, required 6, capacity 10",
                def38.SeedBank.Chooser!.Pool.SequenceEqual(Pool38) && def38.SeedBank.Chooser.Required == 6 && def38.SeedBank.Capacity == 10 &&
                data.GetLevel(27).Definition.SeedBank.Chooser!.Pool.SequenceEqual(Pool38.Take(22)),
                "pool=" + def38.SeedBank.Chooser.Pool.Count + " last=" + def38.SeedBank.Chooser.Pool[^1]);
            Check("3-8 allowedZombies = ZOMBIE, CONEHEAD_ZOMBIE, DOLPHIN_RIDER_ZOMBIE; next 3-9; reward TALL_NUT",
                def38.AllowedZombies.SequenceEqual(new[] { "ZOMBIE", "CONEHEAD_ZOMBIE", "DOLPHIN_RIDER_ZOMBIE" }) &&
                def38.NextLevel == "3-9" && def38.Reward!.Seeds.SequenceEqual(new[] { "TALL_NUT" }) && def38.Reward.Money == 0,
                "allowed=" + string.Join(",", def38.AllowedZombies) + " next=" + def38.NextLevel);
            var budgets38 = plan38.Waves.Points!.Budgets;
            Check("3-8 waves: 20, 1800, flags [9,19]; spend budgets documented",
                plan38.Waves.WaveCount == 20 && plan38.Waves.FirstCountdownTicks == 1800 &&
                plan38.Waves.Points.FlagWaveIndices.SequenceEqual(new[] { 9, 19 }) &&
                budgets38.Select(b => b.SpendBudget).SequenceEqual(new[] { 1,1,1,2,2,2,3,3,3,5,1,4,5,5,5,6,6,6,7,4 }),
                "waves=" + plan38.Waves.WaveCount + " flags=" + string.Join(",", plan38.Waves.Points.FlagWaveIndices) + " budgets=" + string.Join(",", budgets38.Select(b => b.SpendBudget)));
            var dIdx = data.GetZombie("DOLPHIN_RIDER_ZOMBIE").TypeIndex;
            var coneIdx = data.GetZombie("CONEHEAD_ZOMBIE").TypeIndex;
            Check("3-8 budgets[10] & [19]: intro+forced DOLPHIN, no missing (idx10) / missing CONEHEAD (idx19), spend 1 / 4",
                budgets38[10].IntroZombieTypeIndex == dIdx && budgets38[10].ForcedZombieTypeIndices.SequenceEqual(new[] { dIdx }) && budgets38[10].MissingZombieTypeIndices.Count == 0 && budgets38[10].SpendBudget == 1 &&
                budgets38[19].IntroZombieTypeIndex == dIdx && budgets38[19].ForcedZombieTypeIndices.Count == 9 && budgets38[19].ForcedZombieTypeIndices[^1] == dIdx &&
                budgets38[19].MissingZombieTypeIndices.SequenceEqual(new[] { coneIdx }) && budgets38[19].SpendBudget == 4,
                "idx10 intro=" + budgets38[10].IntroZombieTypeIndex + " forced=" + string.Join(",", budgets38[10].ForcedZombieTypeIndices) +
                " idx19 forced=" + string.Join(",", budgets38[19].ForcedZombieTypeIndices) + " missing=" + string.Join(",", budgets38[19].MissingZombieTypeIndices));
            var torch = cat.Get("P_23");
            var tall = cat.Get("P_24");
            var dolphin = cat.Get("Z_15");
            Check("P_23 TORCHWOOD implemented (torchwood component, Torchwood reanim, generic shadow); P_24 TALL_NUT stays dataOnly with award metadata",
                torch.Status == ActorImplementationStatus.Implemented && torch.HasComponent("torchwood") && torch.Reanim?.Body == "Torchwood" && torch.Shadow != null &&
                tall.Status == ActorImplementationStatus.DataOnly && tall.LegacyId == "TALL_NUT" && tall.Reanim?.Body == "Tallnut" && tall.Reanim?.BodyIdle == "anim_idle",
                "P23=" + torch.Status + "/" + torch.Reanim?.Body + " P24=" + tall.Status);
            Check("P_23 torchwood params: attack rect +50/30/80, PEA/SNOW_PEA/FIRE_PEA ids, cues",
                torch.FindComponent("torchwood")!.GetFloat("attackOffsetX", 0) == 50f && torch.FindComponent("torchwood")!.GetFloat("attackWidth", 0) == 30f &&
                torch.FindComponent("torchwood")!.GetString("fireProjectile", "") == "FIRE_PEA" && torch.FindComponent("torchwood")!.GetString("peaProjectile", "") == "PEA" &&
                torch.FindComponent("torchwood")!.GetString("snowPeaProjectile", "") == "SNOW_PEA");
            var hasFireDef = cat.TryGetProjectile("FIRE_PEA", out var fpDef);
            Check("FIRE_PEA projectile data: family fireball, damage 40, splash 13, max 40, rect width 100, reanim FirePea/JalapenoFire",
                hasFireDef && fpDef.Family == ProjectileFamily.Fireball && fpDef.Damage == 40 &&
                fpDef.SplashDamage == 13 && fpDef.MaxSplashDamage == 40 && fpDef.SplashRadiusX == 100 && fpDef.Reanim == "FirePea" &&
                fpDef.Animation == "anim_all" && fpDef.FireReanimRateMin == 50f && fpDef.FireReanimRateMax == 80f &&
                fpDef.ImpactReanim == "JalapenoFire" && fpDef.ImpactReanimTime == 0.25f && fpDef.ImpactReanimRateFps == 24f &&
                fpDef.ClearColdOnHit && fpDef.RangeFlags == DamageRangeFlags.Ground,
                hasFireDef ? ("dmg=" + fpDef.Damage + " splash=" + fpDef.SplashDamage + " max=" + fpDef.MaxSplashDamage + " range=" + fpDef.RangeFlags) : "missing");
            Check("Z_15 DOLPHIN_RIDER implemented: poolOnly, walker+dolphinrider, Zombie_dolphinrider reanim, death 39 frames 24..30, damageStates arm override",
                dolphin.Status == ActorImplementationStatus.Implemented && dolphin.PoolOnly && dolphin.Components.Select(c => c.Type).SequenceEqual(new[] { "health", "armor", "dolphinrider", "walker" }) &&
                dolphin.Reanim?.Body == "Zombie_dolphinrider" && dolphin.Walk != null && dolphin.DolphinRider != null && dolphin.Death?.AnimationFrames == 39 &&
                dolphin.Death?.RateMin == 24f && dolphin.Death?.RateMax == 30f && dolphin.DamageStates?.ArmUpperImage == "IMAGE_REANIM_ZOMBIE_DOLPHINRIDER_OUTERARM_UPPER2" &&
                dolphin.DolphinRider!.WalkDolphin.FrameCount == 39 && dolphin.DolphinRider.WalkWithout.FrameCount == 39 && dolphin.Walk.FrameCount == 42,
                "status=" + dolphin.Status + " reanim=" + dolphin.Reanim?.Body + " comps=" + string.Join(",", dolphin.Components.Select(c => c.Type)));
            Check("routes: 28 implemented (3-1..3-8), 3-9 pending schemaVersion 2; capability report current",
                LevelSceneRoute.IsImplemented("3-8", data) && data.Levels.Count(l => LevelSceneRoute.IsImplemented(l.Definition, data)) == 28 &&
                !LevelSceneRoute.IsImplemented("3-9", data) && (LevelSceneRoute.GetUnsupportedReason(data.GetLevel(29).Definition, data) ?? "").Contains("schemaVersion 2") &&
                data.GetLevel(29).Definition.SchemaVersion == 2,
                "reason=" + (LevelSceneRoute.GetUnsupportedReason(data.GetLevel(29).Definition, data) ?? "null"));
            Check("fireball helpers: flags 2, splash cap arithmetic (3 others -> 13; 4 others -> 10, floor 1)",
                FirePeaProjectile.FireballDamageFlags == DamageFlags.HitsShieldAndBody &&
                FirePeaProjectile.ComputeSplashDamage(40, 13, 40, 0) == 13 && FirePeaProjectile.ComputeSplashDamage(40, 13, 40, 3) == 13 &&
                FirePeaProjectile.ComputeSplashDamage(40, 13, 40, 4) == 10 && FirePeaProjectile.ComputeSplashDamage(40, 13, 40, 1000) == 1,
                "3others=" + FirePeaProjectile.ComputeSplashDamage(40, 13, 40, 3) + " 4others=" + FirePeaProjectile.ComputeSplashDamage(40, 13, 40, 4));

            // ============================================ B. chooser23 + battle reach
            OS.SetEnvironment("PVZ_PROFILE_PATH", WriteProfile("r118_38_a_" + _tag, 28, Pool38));
            var (scene, rt) = await BootAsync("3-8");
            scenes.Add(scene);
            var guard = 0;
            while (rt.Phase != LevelPhase.Chooser && rt.Phase != LevelPhase.Battle && guard++ < 100000) rt.Step();
            Check("3-8 real chooser: pool 23, TORCHWOOD last & present, phase Chooser",
                rt.Phase == LevelPhase.Chooser && rt.ChooserPoolSeedIds.Count == 23 && rt.ChooserPoolSeedIds[^1] == "TORCHWOOD" && rt.ChooserPoolSeedIds.Contains("TORCHWOOD"),
                "phase=" + rt.Phase + " n=" + rt.ChooserPoolSeedIds.Count + " last=" + (rt.ChooserPoolSeedIds.Count > 0 ? rt.ChooserPoolSeedIds[^1] : "-"));
            typeof(LevelScene).GetMethod("SettleChooserForTest", Flags)?.Invoke(scene, null);
            await Frames(4);
            await Shot("chooser_23_torchwood");
            await ConfirmChooserAndBattle(scene, rt, Picks38);
            Check("3-8 reaches real Battle: 6 cards incl TORCHWOOD, WaveCount 20, firstCountdown 1800, flags [9,19]",
                rt.Phase == LevelPhase.Battle && rt.BattleCards.Count == 6 && Slot(rt, "TORCHWOOD") >= 0 &&
                rt.WaveCount == 20 && rt.WaveCountdownStart == 1800 && plan38.Waves.Points.FlagWaveIndices.SequenceEqual(new[] { 9, 19 }),
                Describe(rt) + " cards=" + rt.BattleCards.Count + " torchSlot=" + Slot(rt, "TORCHWOOD"));
            FreezeWaves(rt);
            SetFld(rt, "_battleSun", 9999);
            await Shot("battle_38_start");
            await RunTorchwoodAsync(scene, rt, data, cat);
            scene.QueueFree(); await Frames(3); scenes.Remove(scene);
            await RunDolphinAsync();
            await RunWavesAndAwardAsync(data, cat, plan38);
            await RunRegressionsAsync();
        }
        catch (Exception ex)
        {
            Check("probe exception", false, ex.GetType().Name + ": " + ex.Message + " | " + ex.StackTrace?.Split('\n').FirstOrDefault());
            GD.PrintErr("R118 TORCH EXCEPTION " + ex);
        }
        finally
        {
            GD.Print("R118 TORCH SUMMARY pass=" + _passed + " fail=" + _failed);
            foreach (var s in scenes) { if (GodotObject.IsInstanceValid(s)) s.QueueFree(); }
            await Frames(2);
            GetTree().Quit(_failed == 0 ? 0 : 1);
        }
    }
}
