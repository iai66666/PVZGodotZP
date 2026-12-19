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
/// r116 3-5 independent real-window probe (non-headless, fixed seed 20261213, Engine.TimeScale=0
/// with explicit LevelRuntime.Step through the real LevelScene/ActorSceneBridge/Actor pipeline).
///   A. 3-5 chooser20 (same pool as 3-4, no JALAPENO card) + water-cell/LilyPad/top planting
///      rules, TANGLE_KELP 100-tick grab and SQUASH on land.
///   B1. Z_08 FOOTBALL in 3-5 pool: walking, X<680 waterline clip 128, eats WALL_NUT on LilyPad
///       with clip 121 + anim_eat, HP drops, helmet stays.
///   B2. CHOMPER on LilyPad eats FOOTBALL in the pool (DieWithLoot).
///   C1. Z_12 SNORKEL in 3-5: IntoPool -> WalkingInPool (clip 136) -> UpToEat -> EatingInPool.
///   C2. 3-5 TANGLE_KELP grabs and drags under a swimming SNORKEL.
///   D. 20 real waves with the authored x4 spendBudget: every wave's actual kind/count/rows
///      logged and matched with the seed-20261213 composed list; w9/w19 forced/missing and
///      spend totals are exact; then JALAPENO award packet -> Award screen (zh-Hans name/tooltip/
///      price, real plant pose), Unlocks += JALAPENO, Level=26, next 3-6 pending rebuild.
///   E. 3-1..3-4 pool regressions (LilyPad/top, Squash, Snorkel, TangleKelp, pool vault).
/// </summary>
public partial class R116World3JalapenoProbe : Node2D
{
    private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;
    private string _outDir = "work/r116-jalapeno-probe";
    private string _tag = "r116_jalapeno_43";
    private uint _seed = 20261213u;
    private int _passed, _failed;
    private static string F(float v) => v.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);

    private void Check(string name, bool ok, string detail = "")
    {
        if (ok) _passed++; else _failed++;
        GD.Print((ok ? "R116 JALAPENO PASS " : "R116 JALAPENO FAIL ") + name + (detail.Length > 0 ? " detail=" + detail : ""));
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

    private string _profilePath = string.Empty;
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
        _profilePath = Path.Combine(dir, name + ".json");
        File.WriteAllText(_profilePath, JsonSerializer.Serialize(payload));
        return _profilePath;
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
        Check("capture " + name, err == Error.Ok && File.Exists(path), $"size={image.GetWidth()}x{image.GetHeight()}");
    }

    private static T Fld<T>(object o, string name) => (T)o.GetType().GetField(name, Flags)!.GetValue(o)!;
    private static void SetFld(object o, string name, object value) => o.GetType().GetField(name, Flags)!.SetValue(o, value);
    private static LevelRuntime Runtime(LevelScene s) => Fld<LevelRuntime>(s, "_runtime");
    private static string Describe(LevelRuntime rt) => $"phase={rt.Phase} tick={rt.Tick} btick={rt.BattleTick} wave={rt.WaveIndex}/{rt.WaveCount} seed={rt.Seed} sun={rt.Sun}";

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
        foreach (var s in combat.SnapshotActors())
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

    private static int? SpawnFrozen(LevelScene scene, LevelRuntime rt, string id, int x, int row)
    {
        var (handle, state) = SpawnAt(scene, rt, id, x, row);
        if (handle == 0 || state is null) return null;
        state.AiEnabled = false; state.Speed = 0f;
        return (int)handle;
    }

    private static bool CatalogOkay(string id) => ActorCatalog.LoadEmbedded().TryGet(ActorId.Parse(id), out var def) && def.Status == ActorImplementationStatus.Implemented;

    private static string StateCounts(IEnumerable<ActorSnapshot> items, Func<ActorSnapshot, bool>? filter = null)
    {
        var arr = items.Where(s => s.IsZombie && s.IsAlive && (filter == null || filter(s))).ToList();
        return string.Join(",", arr.GroupBy(s => s.ActorId).OrderBy(g => g.Key).Select(g => g.Key + "x" + g.Count()));
    }

    private async Task ConfirmChooserAndBattle(LevelScene scene, LevelRuntime rt, IReadOnlyList<string> picks)
    {
        var guard = 0;
        while (rt.Phase != LevelPhase.Chooser && rt.Phase != LevelPhase.Battle && guard++ < 100000) rt.Step();
        if (rt.Phase == LevelPhase.Chooser) ConfirmThroughScene(scene, picks);
        guard = 0;
        while (rt.Phase != LevelPhase.Battle && guard++ < 100000) rt.Step();
    }


    private async Task RunAsync()
    {
        LevelScene? scene = null, waveScene = null, pendingScene = null;
        LevelScene? reg31 = null, reg32 = null, reg33 = null, reg34 = null, reg34v = null;
        try
        {
            Directory.CreateDirectory(_outDir);
            Engine.TimeScale = 0.0;
            GetTree().Paused = false;
            var data = GameDataLoader.LoadEmbedded();
            var cat = ActorCatalog.LoadEmbedded();
            Check("fixed seed is 20261213", _seed == 20261213u, $"seed={_seed}");
            var c35 = data.GetLevel(25).Definition;
            var c34 = data.GetLevel(24).Definition;
            var c33 = data.GetLevel(23).Definition;
            var c32 = data.GetLevel(22).Definition;
            var c31 = data.GetLevel(21).Definition;
            var pool35 = c35.SeedBank.Chooser!.Pool;
            Check("static: 3-5 v3/levelScene, pool, chooser20 ending TANGLE_KELP, 20 waves, JALAPENO reward, next 3-6",
                c35.Id == "3-5" && c35.SchemaVersion == 3 && c35.Capabilities?.LevelScene == true && c35.Terrain.Kind == "pool" &&
                c35.SeedBank.Chooser!.Pool.Count == 20 && c35.SeedBank.Chooser.Pool[^1] == "TANGLE_KELP" && c35.Waves.Count == 20 &&
                c35.Reward is not null && string.Join(",", c35.Reward.Seeds) == "JALAPENO" && c35.NextLevel == "3-6",
                $"schema={c35.SchemaVersion} pool={c35.SeedBank.Chooser!.Pool.Count} last={c35.SeedBank.Chooser.Pool[^1]} waves={c35.Waves.Count} reward={(c35.Reward is null ? "null" : string.Join("+", c35.Reward.Seeds))} next={c35.NextLevel}");
            Check("static: 3-5 chooser is exactly the 3-4 pool (no JALAPENO card), allowed = ZOMBIE/CONEHEAD/FOOTBALL/SNORKEL",
                c35.SeedBank.Chooser.Pool.SequenceEqual(c34.SeedBank.Chooser!.Pool) && !c35.SeedBank.Chooser.Pool.Contains("JALAPENO") &&
                string.Join(",", c35.AllowedZombies) == "ZOMBIE,CONEHEAD_ZOMBIE,FOOTBALL_ZOMBIE,SNORKEL_ZOMBIE",
                $"allowed=[{string.Join(",", c35.AllowedZombies)}]");
            var p21 = cat.Get("P_21");
            Check("static: P_21 JALAPENO stays dataOnly with reanim=Jalapeno metadata + health only (no fuseExplosion)",
                p21.Status == ActorImplementationStatus.DataOnly && p21.Reanim?.Body == "Jalapeno" && p21.Reanim!.BodyIdle == "anim_idle" &&
                p21.Blink is { Clips.Count: 1 } && p21.Blink.Clips[0].Animation == "anim_blink" && p21.Blink.Clips[0].Frames == 5 &&
                p21.Blink.AttachTrack == "anim_idle" && p21.BodyRate is not null && p21.Shadow is not null &&
                p21.Components.Count == 1 && p21.Components[0].Type == "health" && !p21.HasComponent("fuseExplosion"),
                $"status={p21.Status} reanim={p21.Reanim?.Body} components=[{string.Join(",", p21.Components.Select(c => c.Type))}]");
            Check("static: implemented plants=20, zombies=11 (P_21 not counted)",
                cat.Plants.Count(p => p.Status == ActorImplementationStatus.Implemented) == 20 &&
                cat.Zombies.Count(z => z.Status == ActorImplementationStatus.Implemented) == 11,
                $"plants={cat.Plants.Count(p => p.Status == ActorImplementationStatus.Implemented)} zombies={cat.Zombies.Count(z => z.Status == ActorImplementationStatus.Implemented)}");
            Check("static: routed 25, 3-1..3-5 implemented, 3-6..3-10 pending schemaVersion 2",
                data.Levels.Count(l => LevelSceneRoute.IsImplemented(l.Definition, data)) == 25 &&
                Enumerable.Range(21, 5).All(i => LevelSceneRoute.IsImplemented(data.GetLevel(i).Definition, data)) &&
                Enumerable.Range(26, 5).All(i => !LevelSceneRoute.IsImplemented(data.GetLevel(i).Definition, data) &&
                    (LevelSceneRoute.GetUnsupportedReason(data.GetLevel(i).Definition, data) ?? "").Contains("schemaVersion 2")));
            var spend35 = new[] { 4, 4, 4, 8, 8, 8, 12, 12, 12, 20, 16, 16, 20, 20, 20, 24, 24, 24, 28, 24 };
            Check("static: 3-5 spendBudget x4 array preserved verbatim; 20 budgets; flags [9,19]",
                c35.Waves.Points!.Budgets.Select(b => b.SpendBudget).SequenceEqual(spend35) &&
                c35.Waves.Points.FlagWaves.SequenceEqual(new[] { 9, 19 }) && c35.Waves.Points.Budgets.Count == 20,
                $"spend=[{string.Join(",", c35.Waves.Points.Budgets.Select(b => b.SpendBudget))}]");
            var plan35 = LevelInterpreter.Interpret(c35, data);
            var compRng = new Mt19937(_seed);
            var composed = WaveBudgetComposer.Compose(plan35.Waves.Points!, data.Zombies.ToDictionary(z => z.TypeIndex), compRng);
            string ActorOfType(int typeIndex) => cat.TryGetByLegacyId(data.GetZombie(typeIndex).Id, out var ad) ? ad.Id : "UNKNOWN:" + typeIndex;
            var expectedByIds = composed.Select(w => w.Select(ActorOfType).ToList()).ToList();
            Check("static: seed-20261213 composed wave counts = 3,2,2,6,6,5,5,5,4,15,9,10,6,11,11,12,10,9,15,16",
                string.Join(",", composed.Select(w => w.Count)) == "3,2,2,6,6,5,5,5,4,15,9,10,6,11,11,12,10,9,15,16",
                $"counts=[{string.Join(",", composed.Select(w => w.Count))}]");
            Check("static: seed-20261213 w9=8Z+1FLAG+2CONE+4SNORKEL (15), w19=8Z+1FLAG+2CONE+4FOOTBALL+1SNORKEL (16)",
                expectedByIds[9].Count(x => x == "Z_01") == 8 && expectedByIds[9].Count(x => x == "Z_04") == 1 && expectedByIds[9].Count(x => x == "Z_02") == 2 && expectedByIds[9].Count(x => x == "Z_12") == 4 &&
                expectedByIds[19].Count(x => x == "Z_01") == 8 && expectedByIds[19].Count(x => x == "Z_04") == 1 && expectedByIds[19].Count(x => x == "Z_02") == 2 && expectedByIds[19].Count(x => x == "Z_08") == 4 && expectedByIds[19].Count(x => x == "Z_12") == 1,
                $"w9=[{string.Join(",", expectedByIds[9])}] w19=[{string.Join(",", expectedByIds[19])}]");

            // ==================================================== A. 3-5 chooser + planting + TANGLE_KELP + SQUASH
            OS.SetEnvironment("PVZ_PROFILE_PATH", WriteProfile("r116_jalapeno_main_" + _tag, 25, pool35));
            (scene, var rt) = await BootAsync("3-5");
            var guard = 0;
            while (rt.Phase != LevelPhase.Chooser && rt.Phase != LevelPhase.Battle && guard++ < 100000) rt.Step();
            Check("3-5 enters chooser", rt.Phase == LevelPhase.Chooser, Describe(rt));
            Check("chooser pool = 20 cards, same set as 3-4, no JALAPENO",
                rt.ChooserPoolSeedIds.Count == 20 && rt.ChooserPoolSeedIds.OrderBy(x => x).SequenceEqual(pool35.OrderBy(x => x)) && !rt.ChooserPoolSeedIds.Contains("JALAPENO"),
                $"count={rt.ChooserPoolSeedIds.Count} ids=[{string.Join(",", rt.ChooserPoolSeedIds)}]");
            Check("chooser required = 6", rt.ChooserRequiredCount == 6, $"required={rt.ChooserRequiredCount}");
            typeof(LevelScene).GetMethod("SettleChooserForTest", Flags)?.Invoke(scene, null);
            await Frames(4);
            await Shot("chooser_20_cards");
            var picks = new[] { "PEASHOOTER", "SUNFLOWER", "LILY_PAD", "SQUASH", "TANGLE_KELP", "WALL_NUT" };
            ConfirmThroughScene(scene, picks);
            guard = 0; while (rt.Phase != LevelPhase.Battle && guard++ < 100000) rt.Step();
            var kelpSlot = Slot(rt, "TANGLE_KELP"); var lilySlot = Slot(rt, "LILY_PAD"); var peaSlot = Slot(rt, "PEASHOOTER"); var squashSlot = Slot(rt, "SQUASH");
            Check("confirm chooser -> 3-5 real Battle with six picked cards",
                rt.Phase == LevelPhase.Battle && rt.BattleCards.Count == 6 && kelpSlot >= 0 && lilySlot >= 0 && peaSlot >= 0 && squashSlot >= 0,
                $"{Describe(rt)} cards=[{string.Join(",", rt.BattleCards.Select(c => c.SeedId))}]");
            Check("3-5 starts with 50 sun and six playable rows", rt.Sun == 50 && rt.Plan.PlayableRows.Count == 6, $"sun={rt.Sun} rows=[{string.Join(",", rt.Plan.PlayableRows)}]");
            SetFld(rt, "_battleSun", 100000);
            var sunBefore = rt.Sun;
            var landRejected = rt.TryPlant(kelpSlot, 3, 0);
            Check("TANGLE_KELP rejected on land row0 in 3-5: no sun spent, no cooldown, no plant",
                !landRejected && rt.Sun == sunBefore && rt.BattleCards[kelpSlot].CooldownTicks == 0 && !Snap(rt).Any(s => s.IsPlant && s.ActorId == "P_20"),
                $"rejected={!landRejected} sun={rt.Sun}/{sunBefore} cd={rt.BattleCards[kelpSlot].CooldownTicks}");
            var lilyOk = rt.TryPlant(lilySlot, 5, 3);
            var sunAfterLily = rt.Sun;
            var onLilyRejected = rt.TryPlant(kelpSlot, 5, 3);
            Check("TANGLE_KELP rejected on a water cell already holding LilyPad in 3-5: no sun spent, no cooldown",
                lilyOk && !onLilyRejected && rt.Sun == sunAfterLily && rt.BattleCards[kelpSlot].CooldownTicks == 0 &&
                Snap(rt).Count(s => s.IsPlant && s.IsAlive && s.Row == 3 && s.X == 440) == 1,
                $"lily={lilyOk} rejected={!onLilyRejected} sun={rt.Sun}/{sunAfterLily} cd={rt.BattleCards[kelpSlot].CooldownTicks}");
            var topOk = rt.TryPlant(peaSlot, 5, 3);
            Check("3-5 pool: LilyPad base + Peashooter top stack on water cell (5,3) -> 2 plants survive",
                topOk && Snap(rt).Count(s => s.IsPlant && s.IsAlive && s.Row == 3 && s.X == 440) == 2,
                $"top={topOk} cell={Snap(rt).Count(s => s.IsPlant && s.IsAlive && s.Row == 3 && s.X == 440)} sun={rt.Sun}");
            await Frames(3); await Shot("battle_35_pool_lily_top");
            var sunAfterTop = rt.Sun;
            var tangleOk = rt.TryPlant(kelpSlot, 3, 2);
            Check("TANGLE_KELP plants on empty water cell (3,2) in 3-5: cost 25, enters cooldown",
                tangleOk && rt.Sun == sunAfterTop - 25 && rt.BattleCards[kelpSlot].CooldownTicks > 0,
                $"planted={tangleOk} sun={rt.Sun}/{sunAfterTop} cd={rt.BattleCards[kelpSlot].CooldownTicks}");
            guard = 0; var kelpSnap = new ActorSnapshot();
            while (guard++ < 40) { kelpSnap = Snap(rt).FirstOrDefault(s => s.IsPlant && s.IsAlive && s.ActorId == "P_20" && s.Row == 2); if (kelpSnap.Handle != 0) break; rt.Step(); }
            var kelpState = StateOf(rt, kelpSnap.Handle);
            Check("TANGLE_KELP actor present at x=280,row2 with tangleKelp state idle",
                kelpSnap.Handle != 0 && MathF.Abs(kelpSnap.X - 280f) < 0.01f && kelpSnap.Row == 2 && kelpState is not null && kelpState.Definition.HasComponent("tangleKelp") && kelpState.State == TangleKelpComponent.StateIdle,
                $"x={F(kelpSnap.X)} y={F(kelpSnap.Y)} handle={kelpSnap.Handle} state={kelpState?.State}");
            var (grabHandle, grabState) = SpawnAt(scene, rt, "Z_01", 320f, 2);
            grabState!.AiEnabled = false; grabState.Speed = 0f;
            var bridge = (ActorSceneBridge)rt.Bridge;
            var zombieSeesKelp = bridge.TryGetPlantTarget(grabState, out var seenTarget);
            Check("3-5: ordinary zombie FindPlantTarget still skips TANGLE_KELP", !zombieSeesKelp, $"returned={zombieSeesKelp} target={seenTarget.ActorId}");
            grabState.AiEnabled = true;
            rt.Step();
            Check("3-5 TANGLE_KELP locks in-pool target: StateGrabbing Timer=100 target handle",
                kelpState!.State == TangleKelpComponent.StateGrabbing && kelpState.StateTimer == 100 && kelpState.TargetHandle == grabState.Handle,
                $"state={kelpState.State} timer={kelpState.StateTimer} target={kelpState.TargetHandle}/{grabState.Handle}");
            guard = 0; while (kelpState.StateTimer > 50 && guard++ < 200) rt.Step();
            Check("3-5 TANGLE_KELP countdown 50 -> DragUnder (true) + altitude begins sinking",
                kelpState.StateTimer == 50 && grabState.TangleKelpDraggedUnder && grabState.Phase == ActorPhase.Walking, $"timer={kelpState.StateTimer} dragged={grabState.TangleKelpDraggedUnder}");
            await Shot("battle_35_tanglekelp_dragunder");
            guard = 0; while ((kelpState.IsAlive || grabState.IsAlive) && guard++ < 80) rt.Step();
            var reapGuard = 0; while (Snap(rt).Any(s => s.Handle == grabHandle || s.Handle == kelpSnap.Handle) && reapGuard++ < 5) rt.Step();
            Check("3-5 TANGLE_KELP full 100-tick grab -> DieWithLoot removes both (no death clip)",
                !kelpState.IsAlive && !grabState.IsAlive && grabState.ImmediateBodyRemoval && !grabState.DeathStarted &&
                !Snap(rt).Any(s => s.Handle == grabHandle || s.Handle == kelpSnap.Handle),
                $"kelpAlive={kelpState.IsAlive} zAlive={grabState.IsAlive} immediate={grabState.ImmediateBodyRemoval} steps={guard}");
            await Shot("battle_35_tanglekelp_gone");
            rt.BattleCards[squashSlot].CooldownTicks = 0; SetFld(rt, "_battleSun", 100000);
            var sqPlanted = rt.TryPlant(squashSlot, 5, 4);
            guard = 0; while (guard++ < 40 && !Snap(rt).Any(s => s.IsPlant && s.IsAlive && s.ActorId == "P_18" && s.Row == 4)) rt.Step();
            var sqSnap = Snap(rt).FirstOrDefault(s => s.IsPlant && s.IsAlive && s.ActorId == "P_18" && s.Row == 4);
            var sqState = StateOf(rt, sqSnap.Handle);
            var (sqZ, sqZState) = SpawnAt(scene, rt, "Z_01", 480f, 4); sqZState!.AiEnabled = false; sqZState.Speed = 0f;
            var sqTicks = 0; var sqShot = false;
            while (sqTicks++ < 500 && sqZState.IsAlive && sqState is not null && !sqState.RemoveRequested) { rt.Step(); if (!sqShot && sqState is not null && sqState.State == SquashComponent.StateDoneFalling) { sqShot = true; await Shot("battle_35_squash_hit"); } }
            Check("SQUASH is legal in 3-5: planted on land, triggers on a nearby Z_01, 1800 damage kills it (one-shot)",
                sqPlanted && sqSnap.Handle != 0 && sqState is not null && sqState.SquashHitCount >= 1 && !sqZState.IsAlive,
                $"planted={sqPlanted} hits={sqState?.SquashHitCount} state={sqState?.State} zAlive={sqZState.IsAlive} steps={sqTicks}");
            scene.QueueFree(); await Frames(3); scene = null;

            // ==================================================== B1. 3-5 FOOTBALL: walking + waterline clip + eats WALL_NUT
            OS.SetEnvironment("PVZ_PROFILE_PATH", WriteProfile("r116_jalapeno_football_" + _tag, 25, pool35));
            (scene, var fr) = await BootAsync("3-5");
            await ConfirmChooserAndBattle(scene, fr, new[] { "LILY_PAD", "WALL_NUT", "SQUASH", "TANGLE_KELP", "SUNFLOWER", "CHERRY_BOMB" });
            Check("3-5 FOOTBALL scene reaches Battle", fr.Phase == LevelPhase.Battle, Describe(fr));
            SetFld(fr, "_battleSun", 100000);
            var flily = fr.TryPlant(Slot(fr, "LILY_PAD"), 4, 2);
            var fnut = fr.TryPlant(Slot(fr, "WALL_NUT"), 4, 2);
            Check("3-5 FOOTBALL target: LilyPad + WALL_NUT stacked at (4,2) water row",
                flily && fnut && Snap(fr).Count(s => s.IsPlant && s.IsAlive && s.Row == 2 && s.X == 360) == 2,
                $"lily={flily} nut={fnut} cell={Snap(fr).Count(s => s.IsPlant && s.IsAlive && s.Row == 2 && s.X == 360)}");
            await Frames(2);
            var (footballHandle, football) = SpawnAt(scene, fr, "Z_08", 760f, 2);
            Check("Z_08 FOOTBALL spawns in 3-5 row2 at x=760: speed 0.66..0.68",
                footballHandle != 0 && football is not null && football.Speed >= 0.66f && football.Speed <= 0.68f,
                $"handle={footballHandle} x={F(football?.X ?? 0f)} speed={F(football?.Speed ?? 0f)}");
            await Frames(2);
            var fnode = ActorNode(scene, footballHandle) as ZombieActor;
            var fbody = fnode?.Sprite?.Body;
            Check("FOOTBALL before entering pool (X>=680) has no waterline clip",
                fbody is not null && fbody.ClipBottomLocal is null, $"x={F(football!.X)} clip={fbody?.ClipBottomLocal?.ToString() ?? "null"}");
            guard = 0; while (guard++ < 2000 && football!.X >= 680f) fr.Step();
            await Frames(2);
            var clipInPool = fbody?.ClipBottomLocal ?? -1f;
            Check("FOOTBALL walking in pool X<680: body waterline clip=128, Sprite.Y=-24 (Football visual root), clip material active",
                football!.X < 680f && MathF.Abs(clipInPool - 128f) < 0.05f && MathF.Abs(fnode!.Sprite.Position.Y - (-24f)) < 0.05f && fbody!.ClipMaterialActive,
                $"x={F(football.X)} clip={F(clipInPool)} spriteY={F(fnode.Sprite.Position.Y)} mat={fbody.ClipMaterialActive} steps={guard}");
            await Shot("battle_35_football_pool_walk");
            guard = 0; while (guard++ < 3000 && football.Phase != ActorPhase.Attacking) fr.Step();
            Check("FOOTBALL reaches the water-row WALL_NUT and starts eating: Phase.Attacking + IsEating",
                football.Phase == ActorPhase.Attacking && football.IsEating, $"phase={football.Phase} eating={football.IsEating} x={F(football.X)} steps={guard}");
            await Frames(2);
            var clipEating = fbody.ClipBottomLocal ?? -1f;
            Check("FOOTBALL eating in pool: waterline clip 121 (128-7), anim_eat playing",
                MathF.Abs(clipEating - 121f) < 0.05f && fbody.CurrentAnimation?.Name == "anim_eat",
                $"clip={F(clipEating)} anim={fbody.CurrentAnimation?.Name}");
            var nutBefore = Snap(fr).FirstOrDefault(s => s.IsPlant && s.IsAlive && s.ActorId == "P_04" && s.Row == 2);
            for (var i = 0; i < 40; i++) fr.Step();
            var nutAfter = Snap(fr).FirstOrDefault(s => s.IsPlant && s.IsAlive && s.ActorId == "P_04" && s.Row == 2);
            Check("while FOOTBALL eats: WALL_NUT HP drops, FOOTBALL stays alive at 270 body + 1400 helmet",
                nutAfter.Handle != 0 && nutAfter.Health < nutBefore.Health && football.IsAlive && football.Health == 270 && football.HelmetHealth == 1400,
                $"nutHp {nutBefore.Health}->{nutAfter.Health} footballHp={football.Health} helmet={football.HelmetHealth} alive={football.IsAlive}");
            await Shot("battle_35_football_eating_wallnut");
            scene.QueueFree(); await Frames(3); scene = null;

            // ==================================================== B2. CHOMPER on LilyPad eats FOOTBALL in 3-5 pool
            OS.SetEnvironment("PVZ_PROFILE_PATH", WriteProfile("r116_jalapeno_chomp_" + _tag, 25, pool35));
            (scene, var cr) = await BootAsync("3-5");
            await ConfirmChooserAndBattle(scene, cr, new[] { "LILY_PAD", "CHOMPER", "WALL_NUT", "SQUASH", "SUNFLOWER", "CHERRY_BOMB" });
            Check("3-5 CHOMPER scene reaches Battle", cr.Phase == LevelPhase.Battle, Describe(cr));
            SetFld(cr, "_battleSun", 100000);
            var clily = cr.TryPlant(Slot(cr, "LILY_PAD"), 4, 2);
            var chomperOk = cr.TryPlant(Slot(cr, "CHOMPER"), 4, 2);
            Check("CHOMPER top on LilyPad in 3-5 (4,2): 2 plants stacked", clily && chomperOk && Snap(cr).Count(s => s.IsPlant && s.IsAlive && s.Row == 2 && s.X == 360) == 2, $"lily={clily} chomper={chomperOk}");
            var chomperSnap = Snap(cr).FirstOrDefault(s => s.IsPlant && s.IsAlive && s.ActorId == "P_07" && s.Row == 2);
            var chomperState = StateOf(cr, chomperSnap.Handle);
            var (chompedHandle, chomped) = SpawnAt(scene, cr, "Z_08", 420f, 2);
            chomped!.AiEnabled = false; chomped.Speed = 0f;
            cr.Step();
            Check("3-5 CHOMPER targets the in-pool FOOTBALL (StateBiting)", chomperState is not null && chomperState.State == MeleeConsumeComponent.StateBiting && chomperState.TargetHandle == chompedHandle,
                $"state={chomperState?.State} target={chomperState?.TargetHandle}/{chompedHandle}");
            for (var i = 0; i < 85; i++) cr.Step();
            var chompReap = 0; while (Snap(cr).Any(s => s.Handle == chompedHandle) && chompReap++ < 5) cr.Step();
            Check("CHOMPER swallows the FOOTBALL in pool: DieWithLoot immediate removal, armour not damaged by bite",
                !chomped.IsAlive && chomped.ImmediateBodyRemoval && chomped.HelmetHealth == 1400 && !Snap(cr).Any(s => s.Handle == chompedHandle),
                $"alive={chomped.IsAlive} immediate={chomped.ImmediateBodyRemoval} helmet={chomped.HelmetHealth} snap={Snap(cr).Any(s => s.Handle == chompedHandle)}");
            await Shot("battle_35_chomper_eats_football");
            scene.QueueFree(); await Frames(3); scene = null;

            // ==================================================== C1. SNORKEL in 3-5: swim + clip + eat
            OS.SetEnvironment("PVZ_PROFILE_PATH", WriteProfile("r116_jalapeno_snorkel_" + _tag, 25, pool35));
            (scene, var sr) = await BootAsync("3-5");
            await ConfirmChooserAndBattle(scene, sr, new[] { "LILY_PAD", "PEASHOOTER", "SUNFLOWER", "SQUASH", "TANGLE_KELP", "WALL_NUT" });
            Check("3-5 SNORKEL scene reaches Battle", sr.Phase == LevelPhase.Battle, Describe(sr));
            SetFld(sr, "_battleSun", 100000);
            var slily = sr.TryPlant(Slot(sr, "LILY_PAD"), 3, 2);
            var speak = sr.TryPlant(Slot(sr, "PEASHOOTER"), 3, 2);
            Check("LilyPad + PEASHOOTER stacked at (3,2) for the Snorkel encounter", slily && speak && Snap(sr).Count(s => s.IsPlant && s.IsAlive && s.Row == 2 && s.X == 280) == 2, $"lily={slily} pea={speak}");
            var (snHandle, sn) = SpawnAt(scene, sr, "Z_12", 760f, 2);
            Check("Z_12 SNORKEL spawned on water row 2 at x=760: Walking 0.66..0.68", snHandle != 0 && sn is not null && sn.SnorkelPhase == SnorkelPhase.Walking && sn.Speed >= 0.66f && sn.Speed <= 0.68f,
                $"handle={snHandle} speed={F(sn?.Speed ?? 0f)}");
            guard = 0; while (guard++ < 600 && sn!.SnorkelPhase == SnorkelPhase.Walking) sr.Step();
            Check("3-5 SNORKEL enters INTO_POOL at 700<x<=720 (Phase.EnteringPool, speed 0.2)",
                sn!.SnorkelPhase == SnorkelPhase.IntoPool && sn.Phase == ActorPhase.EnteringPool && sn.X <= 720.01f && sn.X > 700f && MathF.Abs(sn.Speed - 0.2f) < 0.001f,
                $"x={F(sn.X)} phase={sn.Phase} speed={F(sn.Speed)}");
            guard = 0; while (guard++ < 400 && sn.SnorkelPhase != SnorkelPhase.WalkingInPool) sr.Step();
            Check("3-5 SNORKEL dives to WalkingInPool + InPool + Submerged, speed 0.3, altitude ~10",
                sn.SnorkelPhase == SnorkelPhase.WalkingInPool && sn.InPool && sn.Phase == ActorPhase.Submerged && MathF.Abs(sn.Speed - 0.3f) < 0.001f && sn.Altitude > 9.8f && sn.Altitude <= 10.01f,
                $"x={F(sn.X)} phase={sn.Phase} speed={F(sn.Speed)} alt={F(sn.Altitude)}");
            await Frames(2);
            var snNode = ActorNode(scene, snHandle) as ZombieActor;
            var snBody = snNode?.Sprite?.Body;
            Check("3-5 SNORKEL swim waterline clip = 136 (126+altitude) and Sprite.Y=-18",
                snBody is not null && snBody.ClipBottomLocal is { } snClip && MathF.Abs(snClip - (126f + sn.Altitude)) < 0.05f && MathF.Abs(snNode!.Sprite.Position.Y - (-8f - sn.Altitude)) < 0.05f,
                $"clip={F(snBody?.ClipBottomLocal ?? -1f)} expected={F(126f + sn.Altitude)} spriteY={F(snNode?.Sprite.Position.Y ?? 0f)}");
            await Shot("battle_35_snorkel_swim");
            guard = 0; while (guard++ < 4000 && sn.SnorkelPhase == SnorkelPhase.WalkingInPool) sr.Step();
            Check("3-5 SNORKEL reaches the plant and rises: UpToEat (Phase.Attacking, IsEating)",
                sn.SnorkelPhase == SnorkelPhase.UpToEat && sn.Phase == ActorPhase.Attacking && sn.IsEating, $"x={F(sn.X)} phase={sn.Phase} snorkel={sn.SnorkelPhase} guard={guard}");
            guard = 0; while (guard++ < 200 && sn.SnorkelPhase == SnorkelPhase.UpToEat) sr.Step();
            var peaHpRise = Snap(sr).FirstOrDefault(s => s.IsPlant && s.IsAlive && s.Row == 2 && s.ActorId == "P_01").Health;
            Check("3-5 SNORKEL UP_TO_EAT -> EATING_IN_POOL (IsEating)", sn.SnorkelPhase == SnorkelPhase.EatingInPool && sn.IsEating, $"phase={sn.SnorkelPhase}");
            for (var i = 0; i < 70; i++) sr.Step();
            var peaNow = Snap(sr).FirstOrDefault(s => s.IsPlant && s.IsAlive && s.Row == 2 && s.ActorId == "P_01");
            Check("3-5 while SNORKEL eats: PEASHOOTER HP drops", peaNow.Handle != 0 && peaNow.Health < peaHpRise, $"peaHp {peaHpRise}->{peaNow.Health}");
            await Shot("battle_35_snorkel_eating");
            scene.QueueFree(); await Frames(3); scene = null;

            // ==================================================== C2. 3-5 TANGLE_KELP + SNORKEL pool combo
            OS.SetEnvironment("PVZ_PROFILE_PATH", WriteProfile("r116_jalapeno_kelpsnorkel_" + _tag, 25, pool35));
            (scene, var kr) = await BootAsync("3-5");
            await ConfirmChooserAndBattle(scene, kr, new[] { "TANGLE_KELP", "LILY_PAD", "SQUASH", "WALL_NUT", "SUNFLOWER", "CHERRY_BOMB" });
            Check("3-5 TANGLE_KELP+SNORKEL scene reaches Battle", kr.Phase == LevelPhase.Battle, Describe(kr));
            SetFld(kr, "_battleSun", 100000);
            var kelpSnorkelPlanted = kr.TryPlant(Slot(kr, "TANGLE_KELP"), 4, 2);
            guard = 0; var kSnap = new ActorSnapshot();
            while (guard++ < 40) { kSnap = Snap(kr).FirstOrDefault(s => s.IsPlant && s.IsAlive && s.ActorId == "P_20" && s.Row == 2); if (kSnap.Handle != 0) break; kr.Step(); }
            var kState = StateOf(kr, kSnap.Handle);
            var (sn2Handle, sn2) = SpawnAt(scene, kr, "Z_12", 760f, 2);
            guard = 0; while (guard++ < 4000 && kState!.State == TangleKelpComponent.StateIdle) kr.Step();
            Check("3-5 TANGLE_KELP locks a swimming SNORKEL (StateGrabbing, target handle) in the pool",
                kelpSnorkelPlanted && kState is not null && kState.State == TangleKelpComponent.StateGrabbing && kState.TargetHandle == sn2!.Handle && sn2.InPool,
                $"state={kState?.State} target={kState?.TargetHandle}/{sn2?.Handle} x={F(sn2?.X ?? 0f)} steps={guard}");
            await Shot("battle_35_tanglekelp_snorkel_grab");
            guard = 0; while ((kState!.IsAlive || sn2!.IsAlive) && guard++ < 120) kr.Step();
            var snReap = 0; while (Snap(kr).Any(s => s.Handle == sn2Handle || s.Handle == kSnap.Handle) && snReap++ < 5) kr.Step();
            Check("3-5 TANGLE_KELP drags under and kills the SNORKEL by 100 ticks (both removed)",
                !sn2.IsAlive && !kState.IsAlive && sn2.ImmediateBodyRemoval && !Snap(kr).Any(s => s.Handle == sn2Handle || s.Handle == kSnap.Handle),
                $"snAlive={sn2.IsAlive} kelpAlive={kState.IsAlive} steps={guard}");
            await Shot("battle_35_tanglekelp_snorkel_gone");
            scene.QueueFree(); await Frames(3); scene = null;

            // ==================================================== D. 20 real waves + JALAPENO Award + next 3-6 pending
            OS.SetEnvironment("PVZ_PROFILE_PATH", WriteProfile("r116_jalapeno_wave_" + _tag, 25, pool35));
            (waveScene, var wr) = await BootAsync("3-5");
            await ConfirmChooserAndBattle(waveScene, wr, new[] { "PEASHOOTER", "SUNFLOWER", "CHERRY_BOMB", "WALL_NUT", "POTATO_MINE", "LILY_PAD" });
            Check("3-5 wave scene reaches real Battle (no plant; harness kills for pacing)", wr.Phase == LevelPhase.Battle && wr.WaveCount == 20 && wr.WaveIndex == 0, Describe(wr));
            var handleIds = new Dictionary<int, string>();
            var handleRows = new Dictionary<int, int>();
            void RecordVisible()
            {
                foreach (var s in Snap(wr))
                {
                    if (s.IsZombie && s.IsAlive)
                    {
                        handleIds[s.Handle] = s.ActorId;
                        handleRows[s.Handle] = s.Row;
                    }
                }
            }
            var waveSeen = new List<int>(); var lastWave = 0; var wSteps = 0; var captured10 = false; var captured20 = false;
            while (wSteps < 400000 && wr.Phase == LevelPhase.Battle)
            {
                wr.Step(); wSteps++;
                RecordVisible();
                if (wr.WaveIndex != lastWave)
                {
                    lastWave = wr.WaveIndex; waveSeen.Add(lastWave);
                    GD.Print($"R116 JALAPENO WAVE reached={lastWave}/{wr.WaveCount} btick={wr.BattleTick} steps={wSteps} pending={wr.PendingWaveSpawnCount}");
                }
                if (wr.WaveIndex == 10 && !captured10)
                {
                    captured10 = true;
                    var g10 = 0; while (wr.PendingWaveSpawnCount > 0 && g10++ < 5000) { wr.Step(); wSteps++; RecordVisible(); }
                    var e10 = 0; while (e10++ < 1500 && Snap(wr).Any(s => s.IsZombie && s.IsAlive && s.X >= 730f)) { wr.Step(); wSteps++; RecordVisible(); }
                    await Shot("wave10_index9_flag");
                    GD.Print($"R116 JALAPENO W10 captured pending={wr.PendingWaveSpawnCount} alive=[{StateCounts(Snap(wr))}]");
                    continue;
                }
                if (wr.WaveIndex == 20 && !captured20)
                {
                    captured20 = true;
                    var g20 = 0; while (wr.PendingWaveSpawnCount > 0 && g20++ < 5000) { wr.Step(); wSteps++; RecordVisible(); }
                    var e20 = 0; while (e20++ < 1500 && Snap(wr).Any(s => s.IsZombie && s.IsAlive && s.X >= 730f)) { wr.Step(); wSteps++; RecordVisible(); }
                    await Shot("wave20_index19_forced_missing");
                    GD.Print($"R116 JALAPENO W20 captured pending={wr.PendingWaveSpawnCount} alive=[{StateCounts(Snap(wr))}]");
                    continue;
                }
                KillAliveZombies(wr);
                if (wr.WaveIndex >= 20 && wr.PendingWaveSpawnCount == 0 && Fld<bool>(wr, "_levelAwardActive")) break;
            }
            Check("20 waves triggered sequentially 1..20", wr.WaveIndex == 20 && wr.WaveCount == 20 && waveSeen.Count == 20 && Enumerable.Range(1, 20).SequenceEqual(waveSeen),
                $"waveIndex={wr.WaveIndex} seen=[{string.Join(",", waveSeen)}] steps={wSteps} pending={wr.PendingWaveSpawnCount} phase={wr.Phase}");
            var handlesByWave = Fld<Dictionary<int, List<int>>>(wr, "_waveZombieHandles");
            List<string> TypesForWave(int zeroBased) => handlesByWave[zeroBased].Select(h => handleIds.TryGetValue(h, out var id) ? id : "MISSING:" + h).ToList();
            var allMatch = true;
            for (var i = 0; i < 20; i++)
            {
                var got = TypesForWave(i);
                var exp = expectedByIds[i];
                var ok = string.Join(",", got.OrderBy(x => x)) == string.Join(",", exp.OrderBy(x => x));
                if (!ok) allMatch = false;
                var cnt = string.Join(",", got.GroupBy(x => x).OrderByDescending(g => g.Count()).ThenBy(g => g.Key).Select(g => g.Key + "x" + g.Count()));
                var rows = string.Join(",", handlesByWave[i].Select(h => handleRows.TryGetValue(h, out var r) ? r.ToString() : "?"));
                GD.Print($"R116 JALAPENO WAVE idx={i} n={got.Count} kinds=[{cnt}] rows=[{rows}] match={ok}");
            }
            Check("all 20 waves' actual spawned kinds/counts equal seed-20261213 composition from the authored budgets", allMatch,
                $"actualTotal={Enumerable.Range(0, 20).Sum(i => handlesByWave[i].Count)} expectedTotal={expectedByIds.Sum(w => w.Count)}");
            var allTypes = Enumerable.Range(0, 20).SelectMany(TypesForWave).ToList();
            Check("all 20 waves only spawned allowed/implemented zombie kinds; every wave handle mapped to an observed snapshot",
                allTypes.All(id => !id.StartsWith("MISSING:", StringComparison.Ordinal) && CatalogOkay(id)) &&
                Enumerable.Range(0, 20).All(i => handlesByWave[i].All(h => handleIds.ContainsKey(h))),
                $"types=[{string.Join(",", allTypes.Distinct().OrderBy(x => x))}] mappedHandles={handleIds.Count}");
            var allowedIds = c35.AllowedZombies.Select(l => cat.TryGetByLegacyId(l, out var d) ? d.Id : "?").ToHashSet();
            var flagId = cat.TryGetByLegacyId("FLAG_ZOMBIE", out var flagActor) ? flagActor.Id : "?";
            Check("all 20 waves actual spawn kinds belong to allowedZombies or FLAG_ZOMBIE",
                allTypes.All(id => allowedIds.Contains(id) || id == flagId),
                $"allowed=[{string.Join(",", allowedIds)}] flag={flagId}");
            var w9 = TypesForWave(9); var w19 = TypesForWave(19);
            Check("wave 10 (budget index 9) actual = 8xZ_01 + 1xZ_04 + 2xZ_02 + 4xZ_12 (15): forced 4Z+FLAG, spend 20",
                w9.Count == 15 && w9.Count(x => x == "Z_01") == 8 && w9.Count(x => x == "Z_04") == 1 && w9.Count(x => x == "Z_02") == 2 && w9.Count(x => x == "Z_12") == 4 &&
                w9.Take(5).SequenceEqual(new[] { "Z_01", "Z_01", "Z_01", "Z_01", "Z_04" }),
                $"n={w9.Count} kinds={string.Join(",", w9.GroupBy(x => x).OrderBy(g => g.Key).Select(g => g.Key + "x" + g.Count()))}");
            Check("wave 20 (budget index 19) actual = 8xZ_01 + 1xZ_04 + 2xZ_02 + 4xZ_08 + 1xZ_12 (16): forced 7Z+FLAG then missing CONE/FOOTBALL/SNORKEL, spend 24",
                w19.Count == 16 && w19.Count(x => x == "Z_01") == 8 && w19.Count(x => x == "Z_04") == 1 && w19.Count(x => x == "Z_02") == 2 && w19.Count(x => x == "Z_08") == 4 && w19.Count(x => x == "Z_12") == 1 &&
                w19.Take(8).SequenceEqual(new[] { "Z_01", "Z_01", "Z_01", "Z_01", "Z_01", "Z_01", "Z_01", "Z_04" }) &&
                w19.Skip(8).Take(3).SequenceEqual(new[] { "Z_02", "Z_08", "Z_12" }),
                $"n={w19.Count} kinds={string.Join(",", w19.GroupBy(x => x).OrderBy(g => g.Key).Select(g => g.Key + "x" + g.Count()))}");
            var snorkelRows = new List<int>(); var footballRows = new List<int>();
            for (var i = 0; i < 20; i++)
                for (var k = 0; k < handlesByWave[i].Count; k++)
                {
                    if (!handleIds.TryGetValue(handlesByWave[i][k], out var id)) continue;
                    if (id == "Z_12") snorkelRows.Add(handleRows[handlesByWave[i][k]]);
                    if (id == "Z_08") footballRows.Add(handleRows[handlesByWave[i][k]]);
                }
            Check("all SNORKELs actually spawned by 3-5 wave budgets are on pool water rows only (2 or 3)",
                snorkelRows.Count > 0 && snorkelRows.All(r => r is 2 or 3),
                $"snorkelRows=[{string.Join(",", snorkelRows.OrderBy(r => r).Distinct())}] count={snorkelRows.Count}");
            Check("FOOTBALL really spawned in the 3-5 pool waves (x4 budgets); rows recorded",
                footballRows.Count > 0, $"footballRows=[{string.Join(",", footballRows.OrderBy(r => r).Distinct())}] count={footballRows.Count}");
            var rowSummary = new List<string>();
            foreach (var id in allTypes.Distinct().OrderBy(x => x))
            {
                var rset = new SortedSet<int>();
                for (var i = 0; i < 20; i++)
                {
                    var wt = TypesForWave(i);
                    for (var k = 0; k < wt.Count; k++)
                        if (wt[k] == id && handleRows.TryGetValue(handlesByWave[i][k], out var rowHit)) rset.Add(rowHit);
                }
                rowSummary.Add(id + ":" + string.Join("/", rset));
            }
            GD.Print("R116 JALAPENO ROWS " + string.Join(" | ", rowSummary));
            GD.Print($"R116 JALAPENO FINALSTATE {Describe(wr)} handleIds={handleIds.Count}");
            Check("clearing 20 waves activates JALAPENO award drop (seedId=JALAPENO)",
                Fld<bool>(wr, "_levelAwardActive") && Fld<string>(wr, "_levelAwardSeedId") == "JALAPENO",
                $"active={Fld<bool>(wr, "_levelAwardActive")} seed={Fld<string>(wr, "_levelAwardSeedId")} phase={wr.Phase}");
            guard = 0; while (!Fld<bool>(wr, "_levelAwardLanded") && guard++ < 6000 && wr.Phase == LevelPhase.Battle) wr.Step();
            Check("JALAPENO award packet landed", Fld<bool>(wr, "_levelAwardLanded") && Fld<string>(wr, "_levelAwardSeedId") == "JALAPENO", $"landed={Fld<bool>(wr, "_levelAwardLanded")} guard={guard}");
            await Shot("award_packet_jalapeno");
            Check("CollectLevelAward starts fade", wr.CollectLevelAward());
            guard = 0; while (wr.Phase != LevelPhase.Won && guard++ < 4000) wr.Step();
            Check("Award screen reached (Phase.Won) for JALAPENO", wr.Phase == LevelPhase.Won, $"phase={wr.Phase} tick={wr.Tick} guard={guard}");
            for (var i = 0; i < 220; i++) wr.Step();
            await Frames(4);
            await Shot("award_jalapeno");
            var loc = Fld<LevelLocalization>(waveScene, "_loc");
            string CallStaticString(string method, params object[] args) =>
                (string)typeof(LevelScene).GetMethod(method, Flags, null, args.Select(a => a.GetType()).ToArray(), null)!.Invoke(null, args)!;
            var awardName = CallStaticString("AwardPlantNameFor", loc, "JALAPENO");
            var awardDesc = CallStaticString("AwardDescriptionFor", loc, "JALAPENO");
            var renderer = Fld<RuntimeSeedPacketRenderer>(waveScene, "_packetRenderer");
            var awardCost = renderer.FindCost("JALAPENO") ?? -1;
            Check("Award JALAPENO text complete (zh-Hans): name 火爆辣椒 / tooltip 消灭整行的敌人 / price 125",
                awardName == "火爆辣椒" && awardDesc == "消灭整行的敌人" && awardCost == 125,
                $"name='{awardName}' desc='{awardDesc}' cost={awardCost} isChinese={loc.IsChinese}");
            var pose = typeof(LevelScene).GetField("_awardPlantPose", Flags)?.GetValue(waveScene) as LevelPlantPoseView;
            await Frames(3);
            var poseTracks = pose?.Body?.GetVisibleTrackNames() ?? new List<string>();
            Check("Award JALAPENO plant pose is the real 3-5 JALAPENO reanim: configured+visible, anim_idle, 8 image layers drawn",
                pose is not null && pose.IsConfigured && pose.Visible && pose.Body?.CurrentAnimation?.Name == "anim_idle" &&
                pose.Body.LastDrawnPartCount >= 8 && poseTracks.Contains("Jalapeno_body") && poseTracks.Contains("Jalapeno_stem") &&
                poseTracks.Contains("Jalapeno_eye1") && poseTracks.Contains("Jalapeno_eye2") && poseTracks.Contains("Jalapeno_mouth") &&
                poseTracks.Contains("Jalapeno_cheek") && poseTracks.Contains("Jalapeno_eyebrow1") && poseTracks.Contains("Jalapeno_eyebrow2"),
                $"pose={(pose is null ? "null" : pose.IsConfigured.ToString())} visible={pose?.Visible} anim={pose?.Body?.CurrentAnimation?.Name} parts={pose?.Body?.LastDrawnPartCount} tracks=[{string.Join(",", poseTracks)}]");
            var artOk = renderer.TryGetCardArt("JALAPENO", out var jalaArt);
            Check("JALAPENO cached packet frame also builds: body=Jalapeno anim_idle, all image symbols, opaque content bounds",
                artOk && jalaArt.HasPlant && jalaArt.BodyDefinition == "Jalapeno" && jalaArt.BodyAnimation == "anim_idle" && jalaArt.PartCount >= 8 && jalaArt.HasContentBounds,
                $"ok={artOk} body={jalaArt.BodyDefinition}/{jalaArt.BodyAnimation} parts={jalaArt.PartCount} bounds=({jalaArt.ContentLeft},{jalaArt.ContentTop},{jalaArt.ContentRight},{jalaArt.ContentBottom}) symbols=[{string.Join(",", jalaArt.ImageSymbols)}]");
            await Frames(6);
            var persisted = Fld<bool>(waveScene, "_awardCompletionPersisted");
            var savedLevel = Fld<int>(waveScene, "_awardSavedLevel");
            var nextId = Fld<string>(waveScene, "_awardNextLevelId");
            Check("LevelScene persisted 3-5 completion: _awardCompletionPersisted, savedLevel=26, next=3-6",
                persisted && savedLevel == 26 && nextId == "3-6", $"persisted={persisted} savedLevel={savedLevel} next='{nextId}'");
            try
            {
                using var doc = JsonDocument.Parse(File.ReadAllText(_profilePath));
                var root = doc.RootElement;
                var prof = root.TryGetProperty("Profiles", out var profiles) ? profiles[0] : root;
                var unlocks = prof.GetProperty("Unlocks").EnumerateArray().Select(v => v.GetString() ?? "").ToList();
                var level = prof.GetProperty("Level").GetInt32();
                Check("profile on disk: Level=26 (3-6), Unlocks += JALAPENO (20 pool + SHOVEL + JALAPENO = 22, distinct)",
                    level == 26 && unlocks.Count == 22 && unlocks.Distinct(StringComparer.OrdinalIgnoreCase).Count() == 22 && unlocks.Contains("JALAPENO") && unlocks.Contains("TANGLE_KELP") && unlocks.Contains("SHOVEL"),
                    $"level={level} unlockCount={unlocks.Count} hasJalapeno={unlocks.Contains("JALAPENO")} path={_profilePath}");
            }
            catch (Exception ex) { Check("profile persisted Level=26 + JALAPENO after 3-5", false, ex.Message); }
            Check("next 3-6 is still pending legacy v2 (not routed by completion)",
                !LevelSceneRoute.IsImplemented("3-6", data) && (LevelSceneRoute.GetUnsupportedReason(data.GetLevel(26).Definition, data) ?? "").Contains("schemaVersion 2"),
                LevelSceneRoute.GetUnsupportedReason(data.GetLevel(26).Definition, data) ?? "null");
            waveScene.QueueFree(); await Frames(3); waveScene = null;
            OS.SetEnvironment("PVZ_PROFILE_PATH", _profilePath);
            (pendingScene, _) = await BootAsync("3-6");
            Check("fresh LevelScene for next=3-6 after reload: _notMigrated rebuild page, no crash", Fld<bool>(pendingScene, "_notMigrated") && pendingScene.IsInsideTree() && !LevelSceneRoute.IsImplemented("3-6", data), $"notMigrated={Fld<bool>(pendingScene, "_notMigrated")}");
            await Frames(4); await Shot("next_36_pending_rebuild_page");
            pendingScene.QueueFree(); await Frames(3); pendingScene = null;

            // ==================================================== E. 3-1..3-4 pool regressions
            OS.SetEnvironment("PVZ_PROFILE_PATH", WriteProfile("r116_jalapeno_r31_" + _tag, 21, c31.SeedBank.Chooser!.Pool));
            (reg31, var r31) = await BootAsync("3-1");
            guard = 0; while (r31.Phase != LevelPhase.Chooser && r31.Phase != LevelPhase.Battle && guard++ < 100000) r31.Step();
            Check("3-1 still routes: chooser pool17 without TANGLE_KELP/SQUASH/THREEPEATER",
                r31.Phase == LevelPhase.Chooser && r31.ChooserPoolSeedIds.Count == 17 && !r31.ChooserPoolSeedIds.Contains("TANGLE_KELP") && !r31.ChooserPoolSeedIds.Contains("SQUASH") && !r31.ChooserPoolSeedIds.Contains("THREEPEATER"),
                $"phase={r31.Phase} count={r31.ChooserPoolSeedIds.Count}");
            await ConfirmChooserAndBattle(reg31, r31, new[] { "PEASHOOTER", "SUNFLOWER", "CHERRY_BOMB", "WALL_NUT", "LILY_PAD", "POTATO_MINE" });
            SetFld(r31, "_battleSun", 5000);
            var regLily = r31.TryPlant(Slot(r31, "LILY_PAD"), 2, 2); var regTop = r31.TryPlant(Slot(r31, "PEASHOOTER"), 2, 2);
            Check("3-1 pool regression: Battle reached, LilyPad then Peashooter on same water cell still works",
                r31.Phase == LevelPhase.Battle && regLily && regTop && Snap(r31).Count(s => s.IsPlant && s.IsAlive && s.Row == 2 && s.X == 200) == 2,
                $"phase={r31.Phase} lily={regLily} top={regTop} cell={Snap(r31).Count(s => s.IsPlant && s.IsAlive && s.Row == 2 && s.X == 200)}");
            await Shot("regression_31_pool_battle");
            reg31.QueueFree(); await Frames(3); reg31 = null;

            OS.SetEnvironment("PVZ_PROFILE_PATH", WriteProfile("r116_jalapeno_r32_" + _tag, 22, c32.SeedBank.Chooser!.Pool));
            (reg32, var r32) = await BootAsync("3-2");
            guard = 0; while (r32.Phase != LevelPhase.Chooser && r32.Phase != LevelPhase.Battle && guard++ < 100000) r32.Step();
            Check("3-2 still routes: chooser pool18 ending SQUASH without THREEPEATER/TANGLE_KELP",
                r32.Phase == LevelPhase.Chooser && r32.ChooserPoolSeedIds.Count == 18 && r32.ChooserPoolSeedIds[^1] == "SQUASH" && !r32.ChooserPoolSeedIds.Contains("THREEPEATER") && !r32.ChooserPoolSeedIds.Contains("TANGLE_KELP"),
                $"phase={r32.Phase} count={r32.ChooserPoolSeedIds.Count}");
            await ConfirmChooserAndBattle(reg32, r32, new[] { "PEASHOOTER", "SUNFLOWER", "LILY_PAD", "SQUASH", "WALL_NUT", "CHERRY_BOMB" });
            SetFld(r32, "_battleSun", 5000);
            var regSquash = r32.TryPlant(Slot(r32, "SQUASH"), 4, 4);
            guard = 0; while (guard++ < 30 && !Snap(r32).Any(s => s.IsPlant && s.IsAlive && s.ActorId == "P_18" && s.Row == 4)) r32.Step();
            var regSquashSnap = Snap(r32).FirstOrDefault(s => s.IsPlant && s.IsAlive && s.ActorId == "P_18" && s.Row == 4);
            Check("3-2 pool regression: Battle reached, SQUASH plants on land, state machine alive (State=0 idle)",
                regSquash && regSquashSnap.Handle != 0 && StateOf(r32, regSquashSnap.Handle)?.State == SquashComponent.StateNotReady,
                $"phase={r32.Phase} planted={regSquash} handle={regSquashSnap.Handle} state={StateOf(r32, regSquashSnap.Handle)?.State}");
            await Shot("regression_32_pool_squash");
            reg32.QueueFree(); await Frames(3); reg32 = null;

            OS.SetEnvironment("PVZ_PROFILE_PATH", WriteProfile("r116_jalapeno_r33_" + _tag, 23, c33.SeedBank.Chooser!.Pool));
            (reg33, var r33) = await BootAsync("3-3");
            guard = 0; while (r33.Phase != LevelPhase.Chooser && r33.Phase != LevelPhase.Battle && guard++ < 100000) r33.Step();
            Check("3-3 still routes: chooser pool19 ending THREEPEATER without TANGLE_KELP",
                r33.Phase == LevelPhase.Chooser && r33.ChooserPoolSeedIds.Count == 19 && r33.ChooserPoolSeedIds[^1] == "THREEPEATER" && !r33.ChooserPoolSeedIds.Contains("TANGLE_KELP"),
                $"phase={r33.Phase} count={r33.ChooserPoolSeedIds.Count}");
            await ConfirmChooserAndBattle(reg33, r33, new[] { "PEASHOOTER", "SUNFLOWER", "LILY_PAD", "THREEPEATER", "SQUASH", "WALL_NUT" });
            var (r33Sn, r33SnState) = SpawnAt(reg33, r33, "Z_12", 760f, 2);
            guard = 0; while (guard++ < 1400 && r33SnState!.SnorkelPhase == SnorkelPhase.Walking) r33.Step();
            guard = 0; while (guard++ < 400 && r33SnState!.SnorkelPhase != SnorkelPhase.WalkingInPool) r33.Step();
            Check("3-3 pool regression: Snorkel still dives and submerges (WalkingInPool, InPool, Submerged)",
                r33Sn != 0 && r33SnState!.SnorkelPhase == SnorkelPhase.WalkingInPool && r33SnState.InPool && r33SnState.Phase == ActorPhase.Submerged,
                $"phase={r33SnState?.Phase} snorkel={r33SnState?.SnorkelPhase} inPool={r33SnState?.InPool} x={F(r33SnState?.X ?? 0f)}");
            await Shot("regression_33_pool_snorkel_swim");
            reg33.QueueFree(); await Frames(3); reg33 = null;

            OS.SetEnvironment("PVZ_PROFILE_PATH", WriteProfile("r116_jalapeno_r34_" + _tag, 24, c34.SeedBank.Chooser!.Pool));
            (reg34, var r34) = await BootAsync("3-4");
            guard = 0; while (r34.Phase != LevelPhase.Chooser && r34.Phase != LevelPhase.Battle && guard++ < 100000) r34.Step();
            Check("3-4 still routes: chooser pool20 ending TANGLE_KELP, no JALAPENO card",
                r34.Phase == LevelPhase.Chooser && r34.ChooserPoolSeedIds.Count == 20 && r34.ChooserPoolSeedIds[^1] == "TANGLE_KELP" && !r34.ChooserPoolSeedIds.Contains("JALAPENO"),
                $"phase={r34.Phase} count={r34.ChooserPoolSeedIds.Count}");
            await ConfirmChooserAndBattle(reg34, r34, new[] { "PEASHOOTER", "SUNFLOWER", "LILY_PAD", "SQUASH", "TANGLE_KELP", "WALL_NUT" });
            SetFld(r34, "_battleSun", 100000);
            var r34kelpOk = r34.TryPlant(Slot(r34, "TANGLE_KELP"), 3, 2);
            guard = 0; var r34kSnap = new ActorSnapshot();
            while (guard++ < 40) { r34kSnap = Snap(r34).FirstOrDefault(s => s.IsPlant && s.IsAlive && s.ActorId == "P_20" && s.Row == 2); if (r34kSnap.Handle != 0) break; r34.Step(); }
            var r34k = StateOf(r34, r34kSnap.Handle);
            var (r34zh, r34z) = SpawnAt(reg34, r34, "Z_01", 320f, 2); r34z!.Speed = 0f;
            guard = 0; while (guard++ < 10 && r34k!.State == TangleKelpComponent.StateIdle) r34.Step();
            Check("3-4 pool regression: TANGLE_KELP still locks a same-row Z_01 in water (StateGrabbing)", r34kelpOk && r34k!.State == TangleKelpComponent.StateGrabbing, $"state={r34k?.State} target={r34k?.TargetHandle}");
            guard = 0; while ((r34k!.IsAlive || r34z.IsAlive) && guard++ < 140) r34.Step();
            var rr = 0; while (Snap(r34).Any(s => s.Handle == r34zh || s.Handle == r34kSnap.Handle) && rr++ < 5) r34.Step();
            Check("3-4 pool regression: TANGLE_KELP grab -> DragUnder -> DieWithLoot within 100 ticks (both removed)",
                !r34z.IsAlive && r34z.ImmediateBodyRemoval && !r34k.IsAlive && !Snap(r34).Any(s => s.Handle == r34zh || s.Handle == r34kSnap.Handle),
                $"zAlive={r34z.IsAlive} kelpAlive={r34k.IsAlive} steps={guard}");
            await Shot("regression_34_pool_tanglekelp");
            reg34.QueueFree(); await Frames(3); reg34 = null;

            OS.SetEnvironment("PVZ_PROFILE_PATH", WriteProfile("r116_jalapeno_r34v_" + _tag, 24, c34.SeedBank.Chooser!.Pool));
            (reg34v, var r34v) = await BootAsync("3-4");
            await ConfirmChooserAndBattle(reg34v, r34v, new[] { "PEASHOOTER", "SUNFLOWER", "LILY_PAD", "SQUASH", "TANGLE_KELP", "WALL_NUT" });
            SetFld(r34v, "_battleSun", 100000);
            var vLily = r34v.TryPlant(Slot(r34v, "LILY_PAD"), 3, 2);
            var vTop = r34v.TryPlant(Slot(r34v, "PEASHOOTER"), 3, 2);
            var vPea = Snap(r34v).FirstOrDefault(s => s.IsPlant && s.IsAlive && s.Row == 2 && s.ActorId == "P_01");
            var vLil = Snap(r34v).FirstOrDefault(s => s.IsPlant && s.IsAlive && s.Row == 2 && s.ActorId == "P_17");
            var (vzH, vz) = SpawnAt(reg34v, r34v, "Z_05", 300f, 2);
            vz!.Speed = 0.67f;
            var sawVault = false; var hitAttacking = false;
            for (var i = 0; i < 700 && !vz.Vaulted && !vz.RemoveRequested; i++)
            {
                r34v.Step();
                if (vz.Phase == ActorPhase.Vaulting) sawVault = true;
                if (vz.Phase == ActorPhase.Attacking) hitAttacking = true;
            }
            Check("3-4 pool regression: Z_05 vaults the LilyPad+top pair (Vaulting->Vaulted, never Attacking), both plants survive",
                vLily && vTop && sawVault && vz.Vaulted && !hitAttacking && MathF.Abs(vz.X - 210f) <= 2f && vz.Health == 500 &&
                Snap(r34v).Any(s => s.Handle == vPea.Handle && s.IsAlive && s.Health == 300) && Snap(r34v).Any(s => s.Handle == vLil.Handle && s.IsAlive && s.Health == 300),
                $"sawVault={sawVault} vaulted={vz.Vaulted} attacking={hitAttacking} x={F(vz.X)} hp={vz.Health}");
            await Shot("regression_34_pool_polevault");
            reg34v.QueueFree(); await Frames(3); reg34v = null;
        }
        catch (Exception ex)
        {
            _failed++;
            GD.PrintErr("R116 JALAPENO EXCEPTION " + ex);
        }
        finally
        {
            Engine.TimeScale = 1.0;
            foreach (var s in new[] { scene, waveScene, reg31, reg32, reg33, reg34, reg34v, pendingScene })
            {
                try { if (s != null && GodotObject.IsInstanceValid(s)) { s.QueueFree(); await Frames(2); } } catch { }
            }
            GD.Print($"R116 JALAPENO SUMMARY tag={_tag} pass={_passed} fail={_failed} seed={_seed} tagResolution={DisplayServer.WindowGetSize()}");
            GetTree().Quit(_failed == 0 ? 0 : 1);
        }
    }

}
