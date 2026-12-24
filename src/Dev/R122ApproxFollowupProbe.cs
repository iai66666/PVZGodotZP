using System;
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

namespace PVZGodotZP.Dev;

/// <summary>r122 approximation-followup real-window probe (Godot window, Engine.TimeScale=0 + explicit
/// LevelRuntime.Step). Verifies on the real LevelScene/ActorSceneBridge/LevelRuntime:
///  1. CheckForPool PoolSplash now emits REANIM_SPLASH (SplashEffects + real Splash node) at
///     zombie+(23,78), OverrideScale(.8,.8), z=row*10+1, plus PLANTING_POOL +(60,120), no
///     pool_splash particle stand-in; 40-tick sink + anim_swim and 40-tick rise still exact.
///  2. Pool grave rise: real Splash + planting_pool only (old pool_splash stand-in removed).
///  3. ApplyBurn in the pool / phase list: immediate DieWithLoot, no AshDeath event / no
///     AshCorpse node, Died event present; land control still charred + AshCorpse.
///  4. Hypno-charmed Snorkel in the pool: FindZombieTarget first -> UpToEat -> EatingInPool,
///     bites an opposing Z_01 for 4 damage on the shared eat beat, then DownFromEat when it dies.
///  5. Board::CanDropLoot: 1-1 fresh profile false; 1-1 after AdventureFinished=true true
///     even though the level data CoinDropEnabled stays false.
/// Screenshots of each state are written to --out as <tag>_*.png.</summary>
public partial class R122ApproxFollowupProbe : Node2D
{
    private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;
    private string _outDir = "work/r122-probe";
    private string _tag = "run";
    private int _passed, _failed;
    private static string F(float v) => v.ToString("0.#####", System.Globalization.CultureInfo.InvariantCulture);

    private void Check(string name, bool ok, string detail = "")
    {
        if (ok) _passed++; else _failed++;
        GD.Print((ok ? "R122 APPROX PASS " : "R122 APPROX FAIL ") + name + (detail.Length > 0 ? " detail=" + detail : ""));
    }

    private async Task Frames(int n)
    {
        for (var i = 0; i < n; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    public override void _Ready()
    {
        Engine.TimeScale = 0.0; // real window; every tick is an explicit LevelRuntime.Step()
        foreach (var arg in OS.GetCmdlineUserArgs())
        {
            if (arg.StartsWith("--out=", StringComparison.Ordinal)) _outDir = arg[6..];
            else if (arg.StartsWith("--tag=", StringComparison.Ordinal)) _tag = arg[6..];
        }
        _outDir = Path.GetFullPath(_outDir);
        Directory.CreateDirectory(_outDir);
        _ = RunAsync();
    }

    private static T Fld<T>(object o, string name) => (T)o.GetType().GetField(name, Flags)!.GetValue(o)!;
    private static void SetFld(object o, string name, object? value) => o.GetType().GetField(name, Flags)!.SetValue(o, value);
    private static LevelRuntime Runtime(LevelScene s) => Fld<LevelRuntime>(s, "_runtime");
    private static ActorSceneBridge Bridge(LevelRuntime rt) => (ActorSceneBridge)rt.Bridge;
    private static Actor? NodeFor(LevelRuntime rt, long handle)
    {
        var dict = (System.Collections.IDictionary)typeof(ActorSceneBridge).GetField("_actors", Flags)!.GetValue(rt.Bridge)!;
        foreach (var value in dict.Values) if (value is Actor a && a.State.Handle == handle) return a;
        return null;
    }
    private static int CountNodes(Node root, string pattern) => root.FindChildren(pattern, "", true, false).Count;
    private static int KillAllZombies(LevelRuntime rt)
    {
        if (rt.Bridge is not IActorCombatBridge combat) return 0;
        var n = 0;
        foreach (var s in combat.SnapshotActors())
            if (s.IsZombie && (s.IsAlive || !s.MowerSquashStarted) && combat.KillActorWithLoot(s.Handle)) n++;
        return n;
    }
    private async Task ClearZombies(LevelRuntime rt)
    {
        for (var i = 0; i < 4; i++)
        {
            KillAllZombies(rt);
            rt.Step();
            await Frames(1);
            if (Bridge(rt).OnBoardZombieCount == 0) break;
        }
        rt.Step(); await Frames(1);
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
        Check("capture " + name, err == Error.Ok && File.Exists(path), $"path={path} size={image.GetWidth()}x{image.GetHeight()}");
    }

    private string WriteProfile(string name, string levelId, int level, IReadOnlyList<string> unlocks, bool adventureFinished)
    {
        var payload = new Dictionary<string, object?>
        {
            ["Name"] = name, ["Language"] = "zh-Hans", ["Level"] = level,
            ["Unlocks"] = unlocks.ToList(), ["AdventureFinished"] = adventureFinished, ["Purchases"] = 0,
        };
        var dir = Path.Combine(_outDir, "profiles");
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, _tag + "_" + name + ".json");
        File.WriteAllText(path, JsonSerializer.Serialize(payload));
        return path;
    }

    private static void ConfirmThroughScene(LevelScene scene, IReadOnlyList<string> picks)
    {
        var confirm = typeof(LevelScene).GetMethod("ConfirmChooser", Flags, null, new[] { typeof(IReadOnlyList<string>) }, null)!;
        confirm.Invoke(scene, new object[] { picks });
        typeof(LevelScene).GetMethod("AdvanceChooserForTest", Flags)!.Invoke(scene, new object[] { 200 });
    }

    private async Task<(LevelScene, LevelRuntime)> Boot(string profilePath, string levelId)
    {
        OS.SetEnvironment("PVZ_PROFILE_PATH", profilePath);
        var packed = GD.Load<PackedScene>("res://src/Scenes/LevelScene.tscn") ?? throw new Exception("LevelScene missing");
        var scene = packed.Instantiate<LevelScene>();
        typeof(LevelScene).GetField("_levelId", Flags)!.SetValue(scene, levelId);
        AddChild(scene);
        await Frames(3);
        return (scene, Runtime(scene));
    }

    private async Task<bool> PumpToBattle(LevelScene scene, LevelRuntime rt)
    {
        var guard = 0;
        while (rt.Phase != LevelPhase.Battle && guard++ < 200000)
        {
            if (rt.Phase == LevelPhase.Chooser)
            {
                var picks = rt.ChooserPoolSeedIds.Take(Math.Max(0, rt.ChooserRequiredCount)).ToArray();
                ConfirmThroughScene(scene, picks);
                continue;
            }
            var beforeTick = rt.TimelineTick;
            var beforePhase = rt.Phase;
            rt.Step();
            if (rt.TimelineTick == beforeTick && rt.Phase == beforePhase)
                typeof(LevelRuntime).GetMethod("DevSkipDaveToIdle", Flags)?.Invoke(rt, new object[] { true }); // optional bool has no reflection default
        }
        await Frames(2);
        return rt.Phase == LevelPhase.Battle;
    }

    private static ActorInstance? NewZombie(LevelRuntime rt, HashSet<long> before) =>
        Bridge(rt).ZombieInstances.FirstOrDefault(z => !before.Contains(z.Handle));

    private static HashSet<long> ZombieHandles(LevelRuntime rt) =>
        Bridge(rt).ZombieInstances.Select(z => z.Handle).ToHashSet();

    private async Task RunAsync()
    {
        LevelScene? scene = null;
        try
        {
            var data = GameDataLoader.LoadEmbedded();
            var unlocks31 = data.GetLevel(21).Definition.SeedBank.Chooser!.Pool.ToList();
            unlocks31.Add("SHOVEL");
            var profile = WriteProfile("r122_main", "3-1", 21, unlocks31, false);
            LevelRuntime? rt;
            (scene, rt) = await Boot(profile, "3-1");
            var battle = await PumpToBattle(scene, rt);
            Check("3-1 real LevelScene reaches Battle (pool terrain rows 2,3)",
                battle && rt.Phase == LevelPhase.Battle && BoardGeometry.IsWaterRow(rt.Plan.Terrain, 2) && BoardGeometry.IsWaterRow(rt.Plan.Terrain, 3),
                $"phase={rt.Phase} terrain={rt.Plan.Terrain}");
            SetFld(rt, "_battleSun", 100000);

            // ================= 1. ordinary CheckForPool PoolSplash => real Splash =================
            await ClearZombies(rt);
            var hs0 = ZombieHandles(rt);
            var splash0 = rt.SplashSpawned;
            var splashNodesBefore = ((System.Collections.IDictionary)typeof(LevelScene).GetField("_splashNodes", Flags)!.GetValue(scene)!).Count;
            Check("Z_01 spawned at x=679 row3 (pool)", rt.SpawnZombieAtForTest("Z_01", 679f, 3));
            var z = NewZombie(rt, hs0);
            Check("spawned pool walker state found", z is not null, z is null ? "" : $"handle={z.Handle} row={z.Row} x={F(z.X)} y={F(z.Y)}");
            if (z is not null)
            {
                var eventsBefore = rt.ActorEvents.Count;
                var plantPoolBefore = CountNodes(scene, "ParticleEffect_planting_pool*");
                var poolSplashBefore = CountNodes(scene, "ParticleEffect_pool_splash*");
                rt.Step();
                var splash = rt.SplashEffects.Count > 0 ? rt.SplashEffects[^1] : null;
                Check("CheckForPool after 1 tick: InPool, PoolHeight.InToPool, altitude 0",
                    z.InPool && z.PoolHeight == PoolHeight.InToPool && z.Altitude == 0f,
                    $"inPool={z.InPool} height={z.PoolHeight} alt={z.Altitude}");
                Check("B-01 edge: CheckForPool PoolSplash requests REANIM_SPLASH at (x+23,y+78), z=RowBandZ.Particle(3)=370, scale .8/.8",
                    rt.SplashSpawned == splash0 + 1 && splash is not null &&
                    Math.Abs(splash!.X - (z.X + 23f)) < 0.01f && Math.Abs(splash.Y - (z.Y + 78f)) < 0.01f &&
                    splash.ZIndex == RowBandZ.Particle(3) && MathF.Abs(splash.ScaleX - 0.8f) < 1e-4f && MathF.Abs(splash.ScaleY - 0.8f) < 1e-4f,
                    splash is null ? "no splash" : $"spawned={rt.SplashSpawned - splash0} x={F(splash.X)} y={F(splash.Y)} z={splash.ZIndex} scale={F(splash.ScaleX)}/{F(splash.ScaleY)} zX={F(z.X)} zY={F(z.Y)}");
                Check("CheckForPool no longer emits the pool_splash particle stand-in",
                    CountNodes(scene, "ParticleEffect_pool_splash*") == poolSplashBefore,
                    $"before={poolSplashBefore} after={CountNodes(scene, "ParticleEffect_pool_splash*")}");
                Check("CheckForPool PLANTING_POOL particle added (+1)",
                    CountNodes(scene, "ParticleEffect_planting_pool*") == plantPoolBefore + 1,
                    $"before={plantPoolBefore} after={CountNodes(scene, "ParticleEffect_planting_pool*")}");
                await Frames(2);
                var splashNodes = (System.Collections.IDictionary)typeof(LevelScene).GetField("_splashNodes", Flags)!.GetValue(scene)!;
                SplashVisualNode? snode = null;
                foreach (var v in splashNodes.Values) { snode = v as SplashVisualNode; break; }
                Check("LevelScene has a live Splash ReanimPlayer node for the CheckForPool splash",
                    splashNodes.Count > splashNodesBefore && snode is not null &&
                    snode!.Player.Definition?.Name == "Splash" && snode.Player.CurrentAnimation?.FrameCount == 14 && snode.Player.ZIndex == RowBandZ.Particle(3),
                    $"nodes={splashNodes.Count} before={splashNodesBefore} def={snode?.Player.Definition?.Name} frames={snode?.Player.CurrentAnimation?.FrameCount} z={snode?.Player.ZIndex}");
                await Shot("01_checkforpool_splash");
                for (var i = 0; i < 10; i++) rt.Step();
                await Shot("01b_checkforpool_splash_mid");
                var sinkGuard = 0;
                while (z.PoolHeight == PoolHeight.InToPool && sinkGuard++ < 60) rt.Step();
                Check("A-02 unchanged: sink completes at altitude=-40, PoolHeight.Normal, InPool, anim_swim",
                    MathF.Abs(z.Altitude + 40f) < 1e-4f && z.PoolHeight == PoolHeight.Normal && z.InPool && z.WalkAnimation == "anim_swim",
                    $"alt={F(z.Altitude)} height={z.PoolHeight} inPool={z.InPool} walk={z.WalkAnimation}");
                var splashBeforeExit = rt.SplashSpawned;
                z.X = 700f;
                rt.Step();
                Check("CheckForPool exit: OUT_OF_POOL (InPool still true), second Splash request +1",
                    z.PoolHeight == PoolHeight.OutOfPool && z.InPool && rt.SplashSpawned == splashBeforeExit + 1,
                    $"height={z.PoolHeight} inPool={z.InPool} splash+={rt.SplashSpawned - splashBeforeExit}");
                for (var i = 0; i < 40; i++) rt.Step();
                Check("OUT_OF_POOL 40 ticks: altitude 0 and InPool false",
                    z.Altitude == 0f && !z.InPool && z.PoolHeight == PoolHeight.Normal,
                    $"alt={F(z.Altitude)} inPool={z.InPool} height={z.PoolHeight}");
            }
            await ClearZombies(rt);

            // ================= 2. pool grave rise: no pool_splash stand-in =================
            await ClearZombies(rt);
            var hs1 = ZombieHandles(rt);
            Check("Z_01 spawned at x=560 row3 for pool-rise", rt.SpawnZombieAtForTest("Z_01", 560f, 3));
            var zp = NewZombie(rt, hs1);
            if (zp is not null)
            {
                var worldX = zp.X; var worldY = zp.Y; var prow = zp.Row; var ph = zp.Handle;
                var splashBefore = rt.SplashSpawned;
                var poolSplashNodesBefore = CountNodes(scene, "ParticleEffect_pool_splash*");
                var plantPoolNodesBefore = CountNodes(scene, "ParticleEffect_planting_pool*");
                var fxBefore = Fld<List<ParticleEffectState>[]>(rt, "_graveRiseFxByRow")[prow].Count;
                typeof(LevelRuntime).GetMethod("BeginPoolGraveRise", Flags | BindingFlags.Instance)!
                    .Invoke(rt, new object[] { (int)ph, worldX, worldY, prow });
                var fx = Fld<List<ParticleEffectState>[]>(rt, "_graveRiseFxByRow")[prow];
                var newFx = fx.Skip(fxBefore).ToList();
                Check("pool rise PoolSplash(false): REANIM_SPLASH at (x+23,y+78), z=RowBandZ.Particle(row), scale .8/.8",
                    rt.SplashSpawned == splashBefore + 1 && Math.Abs(rt.SplashLastX - (worldX + 23f)) < 0.01f &&
                    Math.Abs(rt.SplashLastY - (worldY + 78f)) < 0.01f && rt.SplashLastZIndex == RowBandZ.Particle(prow),
                    $"x={F(rt.SplashLastX)} y={F(rt.SplashLastY)} z={rt.SplashLastZIndex}");
                Check("B-01 edge: pool rise has NO pool_splash particle stand-in",
                    !newFx.Any(s => string.Equals(s.Definition.Name, "pool_splash", StringComparison.Ordinal)) &&
                    CountNodes(scene, "ParticleEffect_pool_splash*") == poolSplashNodesBefore,
                    "newFx=[" + string.Join(",", newFx.Select(s => s.Definition.Name)) + "]");
                Check("pool rise still spawns PLANTING_POOL particle",
                    newFx.Any(s => string.Equals(s.Definition.Name, "planting_pool", StringComparison.Ordinal)),
                    "newFx=[" + string.Join(",", newFx.Select(s => s.Definition.Name)) + "]");
                Check("pool rise state: GraveRising+InPool, altitude -150, timer 50",
                    zp.GraveRising && zp.InPool && MathF.Abs(zp.Altitude + 150f) < 0.01f && zp.StateTimer == 50,
                    $"rising={zp.GraveRising} inPool={zp.InPool} alt={F(zp.Altitude)} timer={zp.StateTimer}");
                await Frames(2);
                await Shot("02_pool_rise_splash");
            }
            await ClearZombies(rt);

            // ================= 3. ApplyBurn in pool: immediate DieWithLoot, no charred =================
            await ClearZombies(rt);
            var hs2 = ZombieHandles(rt);
            Check("Z_01 spawned at x=500 row3 for in-pool burn", rt.SpawnZombieAtForTest("Z_01", 500f, 3));
            var zb = NewZombie(rt, hs2);
            if (zb is not null)
            {
                var bh = zb.Handle;
                rt.Step(); // CheckForPool -> InPool
                for (var i = 0; i < 5; i++) rt.Step();
                Check("burn fixture is in the pool (InPool, altitude < 0)", zb.InPool && zb.Altitude < 0f, $"inPool={zb.InPool} alt={F(zb.Altitude)}");
                var ev0 = rt.ActorEvents.Count;
                var ashBefore = CountNodes(scene, "AshCorpse_*");
                var poolBurnHandled = ActorSimulation.ApplyBurn(zb, Bridge(rt), DamageKind.Explosion);
                var newEvents = rt.ActorEvents.Skip(ev0).ToList();
                Check("ApplyBurn in pool: handled, RemoveRequested, IsAlive=false, Health=0",
                    poolBurnHandled && zb.RemoveRequested && !zb.IsAlive && zb.Health == 0,
                    $"handled={poolBurnHandled} remove={zb.RemoveRequested} alive={zb.IsAlive} hp={zb.Health}");
                Check("ApplyBurn in pool: NO AshDeath and NO Damaged event (source DieWithLoot branch)",
                    !newEvents.Any(e => e.Kind is "AshDeath" or "Damaged"),
                    "events=[" + string.Join(",", newEvents.Select(e => e.Kind)) + "]");
                Check("ApplyBurn in pool: Died event for this handle",
                    newEvents.Any(e => e.Kind == "Died" && e.ActorId == (int)bh),
                    "events=[" + string.Join(",", newEvents.Select(e => e.Kind + ":" + e.ActorId)) + "]");
                await Frames(2);
                rt.Step(); await Frames(1); rt.Step(); await Frames(1);
                Check("ApplyBurn in pool: actor removed, no AshCorpse node created",
                    NodeFor(rt, bh) is null && CountNodes(scene, "AshCorpse_*") == ashBefore,
                    $"node={(NodeFor(rt, bh) is null ? "gone" : "alive")} ash={CountNodes(scene, "AshCorpse_*")} before={ashBefore}");
            }
            await ClearZombies(rt);

            // land control: charred branch still works
            var hs3 = ZombieHandles(rt);
            Check("Z_01 spawned at x=500 row0 (land) for charred control", rt.SpawnZombieAtForTest("Z_01", 500f, 0));
            var zl = NewZombie(rt, hs3);
            if (zl is not null)
            {
                var lh = zl.Handle;
                rt.Step();
                var ev0 = rt.ActorEvents.Count;
                var landHandled = ActorSimulation.ApplyBurn(zl, Bridge(rt), DamageKind.Explosion);
                var newEvents = rt.ActorEvents.Skip(ev0).ToList();
                Check("ApplyBurn land control: charred branch reports AshDeath + Died and marks AshDeathStarted",
                    landHandled && zl.AshDeathStarted && newEvents.Any(e => e.Kind == "AshDeath") && newEvents.Any(e => e.Kind == "Died"),
                    $"handled={landHandled} ashStarted={zl.AshDeathStarted} events=[{string.Join(",", newEvents.Select(e => e.Kind))}]");
                await Frames(2);
                rt.Step(); await Frames(2);
                Check("ApplyBurn land control: an AshCorpse node exists (pool branch has none)",
                    CountNodes(scene, "AshCorpse_*") >= 1, $"ash={CountNodes(scene, "AshCorpse_*")}");
                await Shot("03_land_burn_charred_control");
            }
            await ClearZombies(rt);

            // ================= 4. Hypno-charmed Snorkel in pool vs opposing zombie =================
            await ClearZombies(rt);
            var hs4 = ZombieHandles(rt);
            Check("Z_12 Snorkel spawned at x=300 row3", rt.SpawnZombieAtForTest("Z_12", 300f, 3));
            var sn = NewZombie(rt, hs4);
            if (sn is not null)
            {
                sn.SnorkelPhase = SnorkelPhase.WalkingInPool; sn.InPool = true; sn.Phase = ActorPhase.Submerged;
                sn.ComponentOwnsWalk = true; sn.Altitude = -40f; sn.Speed = 0.3f;
                Check("StartMindControlled(Snorkel) succeeds", ActorSimulation.StartMindControlled(sn, Bridge(rt)));
                var hs5 = ZombieHandles(rt);
                Check("opposing Z_01 spawned at x=340 row3", rt.SpawnZombieAtForTest("Z_01", 340f, 3));
                var rival = NewZombie(rt, hs5);
                if (rival is not null)
                {
                    var rhp0 = rival.Health;
                    rt.Step();
                    Check("A-04 resid: charmed Snorkel takes Z_01 rival -> UpToEat/Attacking after 1 tick",
                        sn.SnorkelPhase == SnorkelPhase.UpToEat && sn.Phase == ActorPhase.Attacking && sn.IsEating,
                        $"phase={sn.SnorkelPhase} actorPhase={sn.Phase} eating={sn.IsEating} x={F(sn.X)} rivalX={F(rival.X)}");
                    for (var i = 0; i < 20; i++) rt.Step();
                    await Frames(2);
                    await Shot("04_charmed_snorkel_fighting_in_pool");
                    var dealt = rhp0 - rival.Health;
                    Check("A-04 resid: rival Z_01 lost health in 4-damage EatZombie bites on the shared beat",
                        dealt >= 4 && dealt % 4 == 0, $"before={rhp0} after={rival.Health} dealt={dealt} snHealth={sn.Health} snPhase={sn.SnorkelPhase}");
                    var guard = 0;
                    while (rival.IsAlive && guard++ < 1200) rt.Step();
                    Check("A-04 resid: rival Z_01 dies to the charmed Snorkel", !rival.IsAlive, $"guard={guard} rivalHp={rival.Health} snHp={sn.Health} snPhase={sn.SnorkelPhase}");
                    for (var i = 0; i < 10; i++) rt.Step();
                    Check("A-04 resid: after rival dies the Snorkel leaves eating (DownFromEat / swims on)",
                        sn.SnorkelPhase is SnorkelPhase.DownFromEat or SnorkelPhase.WalkingInPool,
                        $"phase={sn.SnorkelPhase} eating={sn.IsEating}");
                    await Frames(2);
                    await Shot("05_charmed_snorkel_after_rival_dead");
                }
            }
            await ClearZombies(rt);

            // ================= 5. Board::CanDropLoot: 1-1 replay after finished adventure =================
            scene.QueueFree(); await Frames(4); scene = null;
            var (sceneA, rtA) = await Boot(WriteProfile("r122_1_1_fresh", "1-1", 1, Array.Empty<string>(), false), "1-1");
            var battleA = await PumpToBattle(sceneA, rtA);
            Check("1-1 fresh profile: battle boots, Definition.CoinDropEnabled=false, runtime CanDropLoot=false",
                battleA && !rtA.Definition.CoinDropEnabled && !rtA.CanDropLoot,
                $"battle={battleA} dataGate={rtA.Definition.CoinDropEnabled} canDropLoot={rtA.CanDropLoot}");
            sceneA.QueueFree(); await Frames(4);
            var (sceneB, rtB) = await Boot(WriteProfile("r122_1_1_finished", "1-1", 50, unlocks31, true), "1-1");
            var battleB = await PumpToBattle(sceneB, rtB);
            Check("1-1 replay with AdventureFinished=true: Definition.CoinDropEnabled stays false yet runtime CanDropLoot=true",
                battleB && !rtB.Definition.CoinDropEnabled && rtB.CanDropLoot,
                $"battle={battleB} dataGate={rtB.Definition.CoinDropEnabled} canDropLoot={rtB.CanDropLoot}");
            sceneB.QueueFree(); await Frames(2);

            GD.Print($"R122 APPROX SUMMARY pass={_passed} fail={_failed}");
            await Frames(2);
            GetTree().Quit(_failed == 0 ? 0 : 1);
        }
        catch (Exception ex)
        {
            Check("probe exception", false, ex.ToString());
            GD.Print($"R122 APPROX SUMMARY pass={_passed} fail={_failed}");
            GetTree().Quit(1);
        }
    }
}
