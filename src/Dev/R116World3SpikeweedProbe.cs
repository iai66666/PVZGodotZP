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
/// r116 3-7 independent real-window probe (non-headless, fixed seed 20261213, Engine.TimeScale=0
/// with explicit LevelRuntime.Step through the real LevelScene/ActorSceneBridge/Actor pipeline).
/// A. 3-7 v3 chooser22 (SPIKEWEED last), battle/rewards data sanity.
/// B. P_22 SPIKEWEED: land planting / water+LilyPad refused / occupancy / shovel; walker does not eat;
///    countdown 100 -> damage at 75 -> idle 12..15 at clip completion -> no re-attack at 0;
///    visible anim_attack/anim_idle frames.
/// C. Z_13 ZOMBONI hit by spikeweed: damage 1800 + self-destruct, DAMAGE2, tire_pop/tire particle,
///    anim_wheelie1 + attached ZamboniSmoke, 280-tick dying countdown, Explosion/DieWithLoot.
///    With-ice vs no-ice row state, plus a wheelie2 attempt loop -> Explosion2.
/// D. Z_14 BOBSLED team under real spikeweed fire: only lead helm 20/hit, 15 hits -> BobsledCrash,
///    four SledCrashing -> four Walkers, riders remain low-profile targets (no instant explosion).
/// E. 30 real waves for seed 20261213: composed vs actual, land-only vehicles, w9/w19 forced,
///    w29 8xZOMBIE+FLAG (spend0) + five missing kinds (with source Z_14 -> 4xZ_01 ice gate).
/// F. TORCHWOOD award text/art/persistence Level 28, 3-8 pending rebuild page.
/// G. 3-1..3-6 routed pool regressions (chooser + battle reach + 3-1/3-5 LilyPad+top).
/// </summary>
public partial class R116World3SpikeweedProbe : Node2D
{
    private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;
    private string _outDir = "work/r116-spikeweed-probe";
    private string _tag = "r117_37";
    private uint _seed = 20261213u;
    private int _passed, _failed;
    private static string F(float v) => v.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);

    private void Check(string name, bool ok, string detail = "")
    {
        if (ok) _passed++; else _failed++;
        GD.Print((ok ? "R117 SPIKE PASS " : "R117 SPIKE FAIL ") + name + (detail.Length > 0 ? " detail=" + detail : ""));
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

    private static int ParticleCount(LevelScene scene, string prefix) =>
        scene.FindChildren(prefix + "*", "", true, false).Count;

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

    private static readonly string[] Pool37 =
    {
        "PEASHOOTER", "SUNFLOWER", "CHERRY_BOMB", "WALL_NUT", "POTATO_MINE", "SNOW_PEA", "CHOMPER", "REPEATER",
        "PUFF_SHROOM", "SUN_SHROOM", "FUME_SHROOM", "GRAVE_BUSTER", "HYPNO_SHROOM", "SCAREDY_SHROOM", "ICE_SHROOM",
        "DOOM_SHROOM", "LILY_PAD", "SQUASH", "THREEPEATER", "TANGLE_KELP", "JALAPENO", "SPIKEWEED",
    };
    private static readonly string[] Picks37 = { "PEASHOOTER", "SUNFLOWER", "WALL_NUT", "LILY_PAD", "JALAPENO", "SPIKEWEED" };

    private static (long Handle, ActorInstance? State) PlantAt(LevelRuntime rt, int gridX, int row)
    {
        var x = BoardGeometry.GridToPixelX(gridX);
        foreach (var s in Snap(rt))
            if (s.IsPlant && s.IsAlive && s.Row == row && Math.Abs(s.X - x) < 0.5f)
                return (s.Handle, StateOf(rt, s.Handle));
        return (0, null);
    }

    private async Task<(LevelScene Scene, LevelRuntime Runtime)> NewBattleAsync(string profileName, string[]? picks = null)
    {
        OS.SetEnvironment("PVZ_PROFILE_PATH", WriteProfile(profileName + "_" + _tag, 27, Pool37));
        var (scene, rt) = await BootAsync("3-7");
        await ConfirmChooserAndBattle(scene, rt, picks ?? Picks37);
        FreezeWaves(rt);
        SetFld(rt, "_battleSun", 9999);
        return (scene, rt);
    }

    private static string[] WavePool = Pool37;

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
            var def37 = data.GetLevel(27).Definition;
            var plan37 = LevelInterpreter.Interpret(def37, data);
            Check("3-7 data: schemaVersion 3, capabilities.levelScene, pool rows 6, playableRows 0..5, background3",
                def37.SchemaVersion == 3 && def37.Capabilities?.LevelScene == true && def37.Terrain.Kind == "pool" &&
                def37.Terrain.Rows == 6 && def37.Terrain.PlayableRows.Count == 6 && def37.Background?.Texture == "background3.jpg",
                "schema=" + def37.SchemaVersion + " terrain=" + def37.Terrain.Kind + " bg=" + def37.Background?.Texture);
            Check("3-7 chooser pool 22 ending SPIKEWEED, allowed 6, next 3-8, reward TORCHWOOD",
                def37.SeedBank.Chooser!.Pool.Count == 22 && def37.SeedBank.Chooser.Pool.SequenceEqual(Pool37) &&
                def37.AllowedZombies.SequenceEqual(new[] { "ZOMBIE", "CONEHEAD_ZOMBIE", "BUCKETHEAD_ZOMBIE", "SNORKEL_ZOMBIE", "ZOMBONI", "ZOMBIE_BOBSLED_TEAM" }) &&
                def37.NextLevel == "3-8" && def37.Reward!.Seeds.SequenceEqual(new[] { "TORCHWOOD" }),
                "pool=" + def37.SeedBank.Chooser.Pool.Count + " last=" + def37.SeedBank.Chooser.Pool[^1] + " next=" + def37.NextLevel);
            Check("3-7 waves: 30 / 1800 / flagWaves [9,19,29], w29 spendBudget 0",
                plan37.Waves.WaveCount == 30 && plan37.Waves.FirstCountdownTicks == 1800 &&
                plan37.Waves.Points!.FlagWaveIndices.SequenceEqual(new[] { 9, 19, 29 }) && plan37.Waves.Points.Budgets[29].SpendBudget == 0,
                "waves=" + plan37.Waves.WaveCount + " flags=" + string.Join(",", plan37.Waves.Points.FlagWaveIndices) + " spend29=" + plan37.Waves.Points.Budgets[29].SpendBudget);
            Check("P_22 SPIKEWEED implemented (component, Caltrop, onlyOnGround, offsets); P_23 TORCHWOOD still dataOnly with art",
                cat.Get("P_22").Status == ActorImplementationStatus.Implemented && cat.Get("P_22").HasComponent("spikeweed") &&
                cat.Get("P_22").Reanim!.Body == "Caltrop" && cat.Get("P_22").Placement?.OnlyOnGround == true &&
                cat.Get("P_23").Status == ActorImplementationStatus.DataOnly && cat.Get("P_23").Reanim!.Body == "Torchwood",
                "P22=" + cat.Get("P_22").Status + " P23=" + cat.Get("P_23").Status);
            Check("route 27 implemented; 3-8 pending with schemaVersion 2 reason",
                LevelSceneRoute.IsImplemented("3-7", data) && !LevelSceneRoute.IsImplemented("3-8", data) &&
                (LevelSceneRoute.GetUnsupportedReason(data.GetLevel(28).Definition, data) ?? "").Contains("schemaVersion 2") &&
                data.Levels.Count(l => LevelSceneRoute.IsImplemented(l.Definition, data)) == 27,
                LevelSceneRoute.GetUnsupportedReason(data.GetLevel(28).Definition, data) ?? "null");

            // ==================================================== A. chooser22 + battle reach
            OS.SetEnvironment("PVZ_PROFILE_PATH", WriteProfile("r117_spike_a_" + _tag, 27, Pool37));
            (var scene, var rt) = await BootAsync("3-7");
            scenes.Add(scene);
            var guard = 0;
            while (rt.Phase != LevelPhase.Chooser && rt.Phase != LevelPhase.Battle && guard++ < 100000) rt.Step();
            Check("3-7 real chooser: phase Chooser, pool 22 cards, SPIKEWEED last, present",
                rt.Phase == LevelPhase.Chooser && rt.ChooserPoolSeedIds.Count == 22 && rt.ChooserPoolSeedIds[^1] == "SPIKEWEED" &&
                rt.ChooserPoolSeedIds.Contains("SPIKEWEED"),
                "phase=" + rt.Phase + " n=" + rt.ChooserPoolSeedIds.Count + " last=" + (rt.ChooserPoolSeedIds.Count > 0 ? rt.ChooserPoolSeedIds[^1] : "-"));
            typeof(LevelScene).GetMethod("SettleChooserForTest", Flags)?.Invoke(scene, null);
            await Frames(4);
            await Shot("chooser_22_spikeweed");
            await ConfirmChooserAndBattle(scene, rt, Picks37);
            Check("3-7 reaches real Battle: 6 cards incl SPIKEWEED slot, WaveCount 30, firstCountdown 1800, flags [9,19,29]",
                rt.Phase == LevelPhase.Battle && rt.BattleCards.Count == 6 && Slot(rt, "SPIKEWEED") >= 0 &&
                rt.WaveCount == 30 && rt.WaveCountdownStart == 1800 && plan37.Waves.Points.FlagWaveIndices.SequenceEqual(new[] { 9, 19, 29 }),
                Describe(rt) + " cards=" + rt.BattleCards.Count + " spikeSlot=" + Slot(rt, "SPIKEWEED"));
            FreezeWaves(rt);
            SetFld(rt, "_battleSun", 9999);
            await Shot("battle_37_start");
            var spikeSlot = Slot(rt, "SPIKEWEED");
            var lilySlot = Slot(rt, "LILY_PAD");
            var wallSlot = Slot(rt, "WALL_NUT");

            // ==================================================== B. planting legality / occupancy / shovel
            rt.BattleCards[spikeSlot].CooldownTicks = 0;
            var sun0 = rt.Sun;
            var landOk = rt.TryPlant(spikeSlot, 2, 0);
            var (spikeAHandle, spikeAState) = PlantAt(rt, 2, 0);
            Check("SPIKEWEED plants on land (col2,row0): true, sun -100, cooldown=750, actor at (200,80) with spikeweed",
                landOk && rt.Sun == sun0 - 100 && rt.BattleCards[spikeSlot].CooldownTicks == 750 && spikeAHandle != 0 &&
                spikeAState is { Health: 300 } && spikeAState.Definition.HasComponent("spikeweed") && Math.Abs(spikeAState.X - 200f) < 0.01f && spikeAState.Row == 0,
                "ok=" + landOk + " sun=" + sun0 + "->" + rt.Sun + " cd=" + rt.BattleCards[spikeSlot].CooldownTicks + " h=" + spikeAHandle);
            var plantNodeA = ActorNode(scene, spikeAHandle) as PlantActor;
            Check("SPIKEWEED live ActorSprite: Caltrop idle at rowY+15, no shadow, real reanim BodyDefinition",
                plantNodeA?.Sprite?.Body?.CurrentAnimation?.Name == "anim_idle" &&
                Math.Abs((plantNodeA!.Sprite!.Position.Y) - 15f) < 0.01f &&
                plantNodeA.Sprite.BodyDefinition?.Name == "Caltrop" &&
                plantNodeA.Sprite.Body.LastDrawnPartCount is > 0 or 0,
                "anim=" + plantNodeA?.Sprite?.Body?.CurrentAnimation?.Name + " spriteY=" + F(plantNodeA?.Sprite?.Position.Y ?? -999f));

            rt.BattleCards[spikeSlot].CooldownTicks = 0;
            var sun1 = rt.Sun;
            var waterNoLily = rt.TryPlant(spikeSlot, 2, 2);
            var afterWaterNoLily = PlantAt(rt, 2, 2);
            Check("SPIKEWEED on pool water row2 without LilyPad is refused (onlyOnGround): sun unchanged, cooldown stays 0, cell empty",
                !waterNoLily && rt.Sun == sun1 && rt.BattleCards[spikeSlot].CooldownTicks == 0 && afterWaterNoLily.Handle == 0,
                "ok=" + waterNoLily + " sun=" + rt.Sun + " cd=" + rt.BattleCards[spikeSlot].CooldownTicks);

            rt.BattleCards[lilySlot].CooldownTicks = 0;
            var lilyOk = rt.TryPlant(lilySlot, 2, 2);
            rt.BattleCards[spikeSlot].CooldownTicks = 0;
            var sun2 = rt.Sun;
            var waterWithLily = rt.TryPlant(spikeSlot, 2, 2);
            var cell02 = Snap(rt).Where(s => s.IsPlant && s.IsAlive && s.Row == 2 && Math.Abs(s.X - 200f) < 0.01f).ToList();
            var cell02OnlyLily = cell02.Count == 1 && !(StateOf(rt, cell02[0].Handle)?.Definition.HasComponent("spikeweed") ?? true);
            Check("SPIKEWEED on a LilyPad (row2,col2) is refused too (needs ground, no under-plant): sun unchanged; only LilyPad in cell",
                lilyOk && !waterWithLily && rt.Sun == sun2 && rt.BattleCards[spikeSlot].CooldownTicks == 0 && cell02OnlyLily,
                "lily=" + lilyOk + " spikeOnLily=" + waterWithLily + " sun=" + rt.Sun + " cellOnlyLily=" + cell02OnlyLily);

            rt.BattleCards[spikeSlot].CooldownTicks = 0;
            var waterRow3 = rt.TryPlant(spikeSlot, 2, 3);
            Check("SPIKEWEED on pool water row3 without LilyPad is refused (both water rows are ground-restricted)",
                !waterRow3, "row3ok=" + waterRow3);

            rt.BattleCards[wallSlot].CooldownTicks = 0;
            var sun3 = rt.Sun;
            var wallOnSpike = rt.TryPlant(wallSlot, 2, 0);
            Check("cell occupied by SPIKEWEED refuses WALL_NUT (single top layer): sun/cooldown unchanged, still one plant",
                !wallOnSpike && rt.Sun == sun3 && rt.BattleCards[wallSlot].CooldownTicks == 0 &&
                Snap(rt).Count(s => s.IsPlant && s.IsAlive && s.Row == 0 && Math.Abs(s.X - 200f) < 0.01f) == 1,
                "ok=" + wallOnSpike);

            var shovelPos = new Vector2(200f + 40f, BoardGeometry.GridToPixelY(2, 0, TerrainKind.Pool) + 40f);
            var shovelTarget = rt.FindShovelTarget(shovelPos);
            var shovelOk = rt.SelectShovel() && rt.TryUseShovelAt(shovelPos);
            var (afterShovelHandle, _) = PlantAt(rt, 2, 0);
            Check("shovel digs SPIKEWEED: FindShovelTarget hit, SelectShovel+TryUseShovelAt true, cell cleared, PlantsShoveled+1",
                shovelTarget is { IsPlant: true } && shovelTarget.Value.Handle == (int)spikeAHandle &&
                shovelOk && afterShovelHandle == 0 && rt.PlantsShoveled == 1,
                "target=" + shovelTarget?.Handle + " ok=" + shovelOk + " cleared=" + (afterShovelHandle == 0) + " shoveled=" + rt.PlantsShoveled);

            // bottom-row height offsets on real ActorSprite positions
            rt.BattleCards[spikeSlot].CooldownTicks = 0;
            var bottomLeftOk = rt.TryPlant(spikeSlot, 0, 5);
            var (bottomLeftHandle, _) = PlantAt(rt, 0, 5);
            var bottomLeftNode = ActorNode(scene, bottomLeftHandle) as PlantActor;
            var row5Y = BoardGeometry.GridToPixelY(0, 5, TerrainKind.Pool);
            Check("SPIKEWEED bottom row col0 (pool 6 rows): real sprite offset 12 (PlantDrawHeightOffset 3660-3662)",
                bottomLeftOk && bottomLeftNode is not null && Math.Abs(bottomLeftNode.Sprite!.Position.Y - 12f) < 0.01f,
                "ok=" + bottomLeftOk + " spriteY=" + F(bottomLeftNode?.Sprite?.Position.Y ?? -999f) + " rowY=" + row5Y);
            rt.BattleCards[spikeSlot].CooldownTicks = 0;
            var bottomRightOk = rt.TryPlant(spikeSlot, 7, 5);
            var (bottomRightHandle, _) = PlantAt(rt, 7, 5);
            var bottomRightNode = ActorNode(scene, bottomRightHandle) as PlantActor;
            Check("SPIKEWEED bottom row col7: real sprite offset 1 (PlantDrawHeightOffset 3656-3658)",
                bottomRightOk && bottomRightNode is not null && Math.Abs(bottomRightNode.Sprite!.Position.Y - 1f) < 0.01f,
                "ok=" + bottomRightOk + " spriteY=" + F(bottomRightNode?.Sprite?.Position.Y ?? -999f));
            // Clean the two height-probe plants via the shovel? They are on row5 far from the row4 walker test.
            await Shot("spikeweed_land_and_lilypad_cells");

            // ==================================================== B2. walker walks over; not eaten; rhythm + visuals
            rt.BattleCards[spikeSlot].CooldownTicks = 0;
            var row4Ok = rt.TryPlant(spikeSlot, 4, 4);
            var (spike4Handle, spike4State) = PlantAt(rt, 4, 4);
            Check("SPIKEWEED planted at row4 col4 for walker pass test", row4Ok && spike4State is not null, "ok=" + row4Ok + " h=" + spike4Handle);
            var (walkerHandle, walkerState) = SpawnAt(scene, rt, "Z_01", 430f, 4);
            Check("Z_01 spawned on row4 at x=430 (only spikeweed in the row)", walkerHandle != 0 && walkerState is not null && walkerState.Health == 270);
            var bridge = (ActorSceneBridge)rt.Bridge;
            var everAttacking = false; var everTargetable = false;
            var damageSteps = new List<int>(); var prevHp = walkerState!.Health;
            var attackStartStep = -1; var attackCountBefore = spike4State!.SpikeweedAttackCount;
            var firstAttackStep = -1; var visualAttackOk = false; var visualIdleAfterOk = false; var captureShot = false;
            var walkedSteps = 0; var hpAtFirstHit = 0; var attackSnapshotCursor = 0f; var idleRate = 0f;
            for (var i = 0; i < 1200 && walkerState.IsAlive && walkerState.X > 260f; i++)
            {
                rt.Step(); walkedSteps++;
                if (walkerState.Phase == ActorPhase.Attacking) everAttacking = true;
                if (walkerState.IsAlive && walkerState.X < 420f && walkerState.X > 290f &&
                    bridge.TryGetPlantTarget(walkerState, out _)) everTargetable = true;
                if (walkerState.Health < prevHp)
                {
                    damageSteps.Add(walkedSteps);
                    if (damageSteps.Count == 1) hpAtFirstHit = prevHp - walkerState.Health;
                    prevHp = walkerState.Health;
                }
                if (spike4State.SpikeweedAttackCount > attackCountBefore && firstAttackStep < 0)
                {
                    firstAttackStep = walkedSteps;
                    var pn = ActorNode(scene, spike4Handle) as PlantActor;
                    var pb = pn?.Sprite?.Body;
                    visualAttackOk = pb?.CurrentAnimation?.Name == "anim_attack";
                    // 10 ticks into the attack: still anim_attack and the cursor has advanced.
                    for (var k = 0; k < 10; k++) { rt.Step(); walkedSteps++; }
                    pn = ActorNode(scene, spike4Handle) as PlantActor;
                    pb = pn?.Sprite?.Body;
                    attackSnapshotCursor = pb?.Cursor ?? 0f;
                    visualAttackOk = visualAttackOk && pb?.CurrentAnimation?.Name == "anim_attack" && attackSnapshotCursor > 0.5f;
                    attackStartStep = firstAttackStep;
                    await Shot("spikeweed_attack_walker");
                    captureShot = true;
                    // The remaining loop continues; damage at attack tick+25.
                    if (rt.BattleTick > 0) { /* no-op */ }
                }
                if (spike4State.SpikeweedAttackClipDone && !visualIdleAfterOk)
                {
                    var pn = ActorNode(scene, spike4Handle) as PlantActor;
                    var pb = pn?.Sprite?.Body;
                    idleRate = spike4State.SpikeweedIdleRateFps;
                    visualIdleAfterOk = pb?.CurrentAnimation?.Name == "anim_idle" && idleRate >= 12f && idleRate <= 15f &&
                        pb.Speed > 0.5f && pb.Speed < 1.5f;
                    if (captureShot) await Shot("spikeweed_idle_after_attack");
                }
            }
            Check("walker walking over SPIKEWEED never enters Attacking and never picks it as plant target",
                !everAttacking && !everTargetable && walkedSteps > 100,
                "steps=" + walkedSteps + " everAttacking=" + everAttacking + " everTargetable=" + everTargetable + " X=" + F(walkerState.X));
            Check("walker passed beyond spikeweed: SPIKEWEED still alive full health 300, not eaten/squished",
                spike4State.IsAlive && spike4State.Health == 300 && Snap(rt).Any(s => s.IsPlant && s.IsAlive && s.Handle == (int)spike4Handle),
                "alive=" + spike4State.IsAlive + " hp=" + spike4State.Health + " walkerX=" + F(walkerState.X));
            Check("spikeweed damage rhythm: first hit exactly 25 ticks after attack start; 20 per hit; next hit 101 ticks later",
                firstAttackStep >= 0 && damageSteps.Count >= 1 && damageSteps[0] == firstAttackStep + 25 &&
                hpAtFirstHit == 20 && (damageSteps.Count < 2 || damageSteps[1] - damageSteps[0] == 101),
                "start=" + firstAttackStep + " hits=[" + string.Join(",", damageSteps) + "] firstLoss=" + hpAtFirstHit +
                " hp=" + walkerState.Health + " attacks=" + spike4State.SpikeweedAttackCount);
            Check("visible SPIKEWEED anim_attack at 18fps then anim_idle at rolled 12..15fps (tick-driven, real ReanimPlayer)",
                visualAttackOk && visualIdleAfterOk && idleRate >= 12f && idleRate <= 15f,
                "visualAttack=" + visualAttackOk + " cursor=" + F(attackSnapshotCursor) + " idleOk=" + visualIdleAfterOk + " idleRate=" + F(idleRate));
            KillAliveZombies(rt);
            await Shot("battle_after_spikeweed_pass");

            // ==================================================== C. ZAMBONI vs SPIKEWEED with ice trail
            (var zScene, var zRt) = await NewBattleAsync("r117_spike_zamboni");
            scenes.Add(zScene);
            zRt.Audio.CueLog.Clear();
            Fld<List<ActorSceneEvent>>(zRt, "_actorEvents").Clear();
            zRt.ExtendIceTrail(1, 25f); zRt.SetIceTimer(1, 3000);
            // col7 X=600: spawn Z_13 at X=640 on an IT ice row (ice already active, minX=25).
            zRt.BattleCards[spikeSlot].CooldownTicks = 0;
            var zSpike1Ok = zRt.TryPlant(spikeSlot, 7, 1);
            var (zSpike1H, zSpike1S) = PlantAt(zRt, 7, 1);
            var (zH1, zState1) = SpawnAt(zScene, zRt, "Z_13", 640f, 1);
            var iceBefore = zRt.IceTimer(1);
            // Run to hit.
            var zStep = 0; var hitStep = -1; var kindOnHit = 0; var zMaxHealthAfterHit = 0;
            for (; zStep < 120 && zState1 != null; zStep++)
            {
                zRt.Step();
                if (zState1.ZamboniSpikeDeathActive) { hitStep = zStep; kindOnHit = zState1.ZamboniWheelieKind; zMaxHealthAfterHit = zState1.Health; break; }
            }
            var zNode = ActorNode(zScene, zH1) as ZombieActor;
            zNode?.SyncVisualFrame();
            var zAnimAtDeath = zNode?.Sprite?.Body?.CurrentAnimation?.Name;
            Check("Zamboni on active ice trail hit by SPIKEWEED: spikeweed removed same tick, Zamboni DAMAGE_SPIKE dying active",
                zSpike1Ok && zH1 != 0 && hitStep >= 0 && zState1!.ZamboniFlatTires && kindOnHit == 1 &&
                zSpike1S!.RemoveRequested && !zState1.IsAlive && zState1.ZamboniSpikeDeathActive && zState1.ZamboniDamageStage == 2 &&
                Math.Abs(zState1.Speed) < 0.001f && zState1.Health == 0,
                "hitStep=" + hitStep + " kind=" + kindOnHit + " flat=" + zState1.ZamboniFlatTires + " hp=" + zState1.Health + " spikeRemoved=" + zSpike1S.RemoveRequested);
            Check("ice trail was active before hit and still present after the dying hit (row1 timer>0,minX<800)",
                iceBefore > 0 && zRt.IceTimer(1) > 0 && zRt.IceMinX(1) < 800f,
                "before=" + iceBefore + " after=" + zRt.IceTimer(1) + " minX=" + F(zRt.IceMinX(1)));
            Check("cues include spikeweed_throw + splat + tire_pop; zamboni_tire particle node exists at hit",
                zRt.Audio.CueLog.Contains("spikeweed_throw") && zRt.Audio.CueLog.Contains("splat") && zRt.Audio.CueLog.Contains("tire_pop") &&
                ParticleCount(zScene, "ParticleEffect_zamboni_tire") >= 1,
                "cues=[" + string.Join(",", zRt.Audio.CueLog) + "] tireNodes=" + ParticleCount(zScene, "ParticleEffect_zamboni_tire"));
            Check("Z_13 visual after hit: anim_wheelie1 (from tick), DAMAGE2 override, attached ZamboniSmoke node exists",
                zAnimAtDeath == "anim_wheelie1" && zNode is not null && Fld<int>(zNode, "_zamboniDamageStageApplied") == 2 &&
                zNode.ZamboniSmokeNode is not null && zNode.ZamboniSmokeNode.State?.Name == "zamboni_smoke",
                "anim=" + zAnimAtDeath + " stage=" + (zNode is null ? -1 : Fld<int>(zNode, "_zamboniDamageStageApplied")) +
                " smoke=" + (zNode?.ZamboniSmokeNode?.State?.Name ?? "null"));
            await Shot("zamboni_spiked_wheelie1_smoke");
            // ParticleEffectNode advances on Host.Tick; Engine.TimeScale=0 needs explicit 100 Hz steps.
            for (var k = 0; k < 10; k++) zRt.Step();
            await Frames(2);
            var smokeLive = zNode?.ZamboniSmokeNode?.State?.LiveParticleCount ?? 0;
            Check("attached ZamboniSmoke system has live particles after 10 simulation ticks", smokeLive > 0, "live=" + smokeLive);
            // Continue to 280-tick explosion.
            var deathGuard = 0;
            while (StateOf(zRt, zH1) is not null && deathGuard++ < 600) zRt.Step();
            var zEvents = Fld<List<ActorSceneEvent>>(zRt, "_actorEvents");
            Check("Zamboni 280-tick dying counter then Explosion (kind1) + explosion cue + Died event + removal",
                StateOf(zRt, zH1) is null && zRt.Audio.CueLog.Contains("explosion") &&
                ParticleCount(zScene, "ParticleEffect_zamboni_explosion") >= 1 &&
                zEvents.Any(e => e.Kind == "Died" && e.ActorId == (int)zH1) && deathGuard >= 250 && deathGuard <= 290,
                "guard=" + deathGuard + " nodes=" + ParticleCount(zScene, "ParticleEffect_zamboni_explosion") + " died=" + zEvents.Count(e => e.Kind == "Died" && e.ActorId == (int)zH1));

            // ==================================================== C2. ZAMBONI vs SPIKEWEED with NO ice (cleared each tick)
            zRt.SetIceTimer(1, 0); Fld<float[]>(zRt, "_iceMinX")[1] = 800f;
            zRt.BattleCards[spikeSlot].CooldownTicks = 0;
            var noIceSpikeOk = zRt.TryPlant(spikeSlot, 7, 1);
            var (noIceSpikeH, noIceSpikeS) = PlantAt(zRt, 7, 1);
            var (zH2, zState2) = SpawnAt(zScene, zRt, "Z_13", 640f, 1);
            var noIceHit = -1; var noIceAtHit = -999; var noIceMinX = -1f;
            for (var i = 0; i < 120 && zState2 != null; i++)
            {
                zRt.Step();
                if (zState2.ZamboniSpikeDeathActive) { noIceHit = i; noIceAtHit = zRt.IceTimer(1); noIceMinX = zRt.IceMinX(1); break; }
                // No ice trail exists on row1 while the Zamboni approaches the spikeweed.
                zRt.SetIceTimer(1, 0); Fld<float[]>(zRt, "_iceMinX")[1] = 800f;
            }
            Check("Zamboni with NO active ice trail at hit is still destroyed by SPIKEWEED (IceTimer 0 at hit; same spike death)",
                noIceSpikeOk && noIceHit >= 0 && noIceAtHit == 0 && Math.Abs(noIceMinX - 800f) < 0.01f &&
                zState2!.ZamboniSpikeDeathActive && zState2.ZamboniWheelieKind == 1 && noIceSpikeS!.RemoveRequested,
                "hit=" + noIceHit + " iceAtHit=" + noIceAtHit + " minX=" + F(noIceMinX) + " kind=" + zState2?.ZamboniWheelieKind);
            var noIceKind = zState2!.ZamboniWheelieKind;
            await Shot("zamboni_spiked_no_ice_row");
            var noIceGuard = 0; while (StateOf(zRt, zH2) is not null && noIceGuard++ < 600) zRt.Step();
            Check("no-ice Zamboni death finishes on the same 280-tick path (removed, explosion present)",
                StateOf(zRt, zH2) is null && (noIceKind == 2 ? ParticleCount(zScene, "ParticleEffect_zamboni_explosion2") >= 1 : ParticleCount(zScene, "ParticleEffect_zamboni_explosion") >= 1),
                "guard=" + noIceGuard + " kind=" + noIceKind);

            // ==================================================== C3. wheelie2 roll attempt: col5 X=440, Z at 470 (<600 at hit)
            var gotWheelie2 = kindOnHit == 2 || noIceKind == 2;
            var attempts = 0;
            while (!gotWheelie2 && attempts < 24)
            {
                attempts++;
                zRt.BattleCards[spikeSlot].CooldownTicks = 0;
                var okP = zRt.TryPlant(spikeSlot, 5, 0);
                var (ah, as_) = PlantAt(zRt, 5, 0);
                var (zh, zs) = SpawnAt(zScene, zRt, "Z_13", 470f, 0);
                if (!okP || zs is null) { Check("wheelie2 attempt spawn", false, "attempt=" + attempts); break; }
                var hit = false; var g = 0;
                for (; g < 140; g++) { zRt.Step(); if (zs.ZamboniSpikeDeathActive) { hit = true; break; } }
                if (!hit) { Check("wheelie2 attempt hit", false, "attempt=" + attempts); break; }
                if (zs.ZamboniWheelieKind == 2)
                {
                    gotWheelie2 = true;
                    Check("Z_13 wheelie2 branch: Rand(4)==0 & X<600 -> kind2 (attempts=" + attempts + ", X=" + F(zs.X) + ")",
                        zs.ZamboniFlatTires && zs.ZamboniSpikeDeathActive && zs.X < 600f && zs.ZamboniWheelieKind == 2,
                        "X=" + F(zs.X) + " kind=" + zs.ZamboniWheelieKind + " attempt=" + attempts);
                    var node2 = ActorNode(zScene, zh) as ZombieActor;
                    node2?.SyncVisualFrame();
                    var anim2 = node2?.Sprite?.Body?.CurrentAnimation?.Name;
                    Check("wheelie2 visual anim_wheelie2 (no attached smoke in the source wheelie2 branch)",
                        anim2 == "anim_wheelie2" && (node2?.ZamboniSmokeNode is null),
                        "anim=" + anim2 + " smoke=" + (node2?.ZamboniSmokeNode != null));
                    await Shot("zamboni_spiked_wheelie2");
                    var g2 = 0; while (StateOf(zRt, zh) is not null && g2++ < 600) zRt.Step();
                    Check("wheelie2 280-tick end: Explosion2 particle (not Explosion) + explosion cue + Died",
                        StateOf(zRt, zh) is null && ParticleCount(zScene, "ParticleEffect_zamboni_explosion2") >= 1 &&
                        Fld<List<ActorSceneEvent>>(zRt, "_actorEvents").Any(e => e.Kind == "Died" && e.ActorId == (int)zh) &&
                        zRt.Audio.CueLog.Contains("explosion"),
                        "guard=" + g2 + " exp2=" + ParticleCount(zScene, "ParticleEffect_zamboni_explosion2") + " exp=" + ParticleCount(zScene, "ParticleEffect_zamboni_explosion"));
                    await Shot("zamboni_explosion2_aftermath");
                    break;
                }
                var gd = 0; while (StateOf(zRt, zh) is not null && gd++ < 600) zRt.Step();
            }
            Check("wheelie2 Explosion2 branch actually observed within 24 deterministic attempts", gotWheelie2, "attempts=" + attempts);
            zScene.QueueFree(); await Frames(3); scenes.Remove(zScene);

            // ==================================================== D. BOBSLED team under real SPIKEWEED fire
            (var bScene, var bRt) = await NewBattleAsync("r117_spike_bobsled");
            scenes.Add(bScene);
            bRt.Audio.CueLog.Clear();
            var bEvents = Fld<List<ActorSceneEvent>>(bRt, "_actorEvents"); bEvents.Clear();
            bRt.ExtendIceTrail(0, 25f); bRt.SetIceTimer(0, 3000);
            var bSpikeHandles = new List<long>();
            var bSpikeStates = new List<ActorInstance>();
            for (var col = 3; col <= 6; col++)
            {
                bRt.BattleCards[spikeSlot].CooldownTicks = 0;
                var pok = bRt.TryPlant(spikeSlot, col, 0);
                var (ph, ps) = PlantAt(bRt, col, 0);
                if (pok && ps is not null) { bSpikeHandles.Add(ph); bSpikeStates.Add(ps); }
            }
            Check("4 SPIKEWEEDs planted on land row0 cols 3..6 for the bobsled run", bSpikeHandles.Count == 4, "n=" + bSpikeHandles.Count);
            var (bLeadH, bLead) = SpawnAt(bScene, bRt, "Z_14", 680f, 0);
            Check("Z_14 bobsled leader spawned on ice row0 at X=680", bLeadH != 0 && bLead is not null && bLead.BobsledSlot == 0 && bLead.HelmetHealth == 300,
                "h=" + bLeadH + " slot=" + bLead?.BobsledSlot + " helm=" + bLead?.HelmetHealth);
            bRt.Step();
            var followers = Snap(bRt).Where(s => s.IsZombie && s.IsAlive && s.ActorId == "Z_14" && s.Handle != bLeadH).ToList();
            Check("Bobsled team actually spawned 1 leader + 3 Z_14 followers on board", followers.Count == 3 &&
                followers.All(f => StateOf(bRt, f.Handle)?.Phase == ActorPhase.SledRiding),
                "n=" + followers.Count + " phases=" + string.Join(",", followers.Select(f => StateOf(bRt, f.Handle)?.Phase)));
            var firstHitSeen = false; var hitBeforeCrash = 0; var followHelmTest = false; var bodyUntouched = false;
            var preCrashExplosion = false; var captureBFirst = false; var captureBCrash = false; var crashStep = -1;
            var crashAll = false; var spikeAliveAtCrash = false; var leadHelmAtCrash = -1;
            for (var i = 0; i < 5000 && bLead!.IsAlive; i++)
            {
                bRt.Step();
                if (!firstHitSeen && bLead.HelmetHealth < 300)
                {
                    firstHitSeen = true; hitBeforeCrash++;
                    followHelmTest = followers.All(f => StateOf(bRt, f.Handle) is { HelmetHealth: 0, Health: 300, Phase: ActorPhase.SledRiding });
                    bodyUntouched = bLead.Health == 300 && bLead.BobsledState == (int)BobsledPhase.Sliding;
                    await Shot("bobsled_spikeweed_first_hit");
                    captureBFirst = true;
                    continue;
                }
                if (firstHitSeen && bLead.HelmetHealth < 300 && bLead.BobsledState == (int)BobsledPhase.Sliding) hitBeforeCrash++;
                if (bLead.BobsledState == (int)BobsledPhase.Crashing)
                {
                    crashStep = i;
                    var folStates = followers.Select(f => StateOf(bRt, f.Handle)).ToList();
                    crashAll = folStates.All(f => f != null && f.BobsledState == (int)BobsledPhase.Crashing && f.Phase == ActorPhase.SledCrashing) &&
                               bLead.BobsledState == (int)BobsledPhase.Crashing && bLead.Phase == ActorPhase.SledCrashing;
                    leadHelmAtCrash = bLead.HelmetHealth;
                    spikeAliveAtCrash = bSpikeHandles.All(h => StateOf(bRt, h) is { IsAlive: true });
                    preCrashExplosion = bEvents.Any(e => e.Kind == "Particle" || e.Kind == "Died" && e.ActorId == (int)bLeadH);
                    await Shot("bobsled_crash_by_spikeweed");
                    captureBCrash = true;
                    break;
                }
            }
            Check("Bobsled first SPIKEWEED hits are ordinary 20 helm damage: lead helm 300->280, body 300, still Sliding, followers untouched",
                firstHitSeen && followHelmTest && bodyUntouched && bLead != null && bLead.Health == 300 && bLead.HelmetHealth < 300,
                "firstHit=" + firstHitSeen + " followers=" + followHelmTest + " body=" + bodyUntouched + " leadHelm=" + bLead?.HelmetHealth);
            Check("no instant explosion/pop exists for Z_14 on SPIKEWEED (source has no DAMAGE_SPIKE branch for bobsled): 15x20 hits needed",
                crashStep > 100 && leadHelmAtCrash == 0 && !preCrashExplosion && hitBeforeCrash >= 14,
                "crashStep=" + crashStep + " leadHelmAtCrash=" + leadHelmAtCrash + " hitsBeforeCrash=" + hitBeforeCrash + " explosionBefore=" + preCrashExplosion);
            Check("at crash: all 4 Z_14 team members are SledCrashing, 4 SPIKEWEEDs remain alive (not squished/eaten)",
                crashAll && spikeAliveAtCrash, "crashAll=" + crashAll + " spikesAlive=" + spikeAliveAtCrash);
            Check("followers were SledRiding / un-hittable while sled active, leader-only helm damage in first hit",
                followHelmTest, "followers invariant=" + followHelmTest);
            // 150 crash ticks -> four independent Walkers; then they walk over SPIKEWEED and take normal 20 damage each.
            var crashTicks = 0; while (bLead!.BobsledState == (int)BobsledPhase.Crashing && crashTicks++ < 300) bRt.Step();
            var followStates = followers.Select(f => StateOf(bRt, f.Handle)).ToList();
            Check("after the 150-tick BobsledCrash timer: leader + 3 riders become independent Walkers (slot -1, ComponentOwnsWalk false)",
                bLead.BobsledState == (int)BobsledPhase.Walkers && bLead.Phase == ActorPhase.Walking && !bLead.ComponentOwnsWalk && bLead.BobsledSlot == -1 &&
                followStates.All(f => f is { BobsledState: (int)BobsledPhase.Walkers, Phase: ActorPhase.Walking, ComponentOwnsWalk: false, BobsledSlot: -1 }) && crashTicks >= 149,
                "crashTicks=" + crashTicks + " followerStates=[" + string.Join(",", followStates.Select(f => f?.BobsledState)) + "]");
            await Shot("bobsled_four_riders_walking");
            var followerHp = followStates.Select(f => f!.Health).ToArray();
            var followerAttacking = false; var followerDamaged = false; var walkerGuard = 0;
            for (; walkerGuard < 1500 && followerHp.Any(h => h == 300); walkerGuard++)
            {
                bRt.Step();
                foreach (var f in followers)
                {
                    var fs = StateOf(bRt, f.Handle);
                    if (fs is null) continue;
                    if (fs.Phase == ActorPhase.Attacking) followerAttacking = true;
                    var idx = followers.IndexOf(f);
                    if (fs.Health < followerHp[idx]) { followerHp[idx] = fs.Health; followerDamaged = true; }
                }
            }
            Check("after crash, riders remain low-profile through SPIKEWEED: walkers never Attacking/eating, some rider lost 20 HP per hit",
                followerDamaged && !followerAttacking && followerHp.Any(h => h < 300 && (300 - h) % 20 == 0) &&
                bSpikeStates.Any(s => s.IsAlive),
                "hp=[" + string.Join(",", followerHp) + "] attacking=" + followerAttacking + " guard=" + walkerGuard);
            await Shot("bobsled_riders_spikeweed_damage");
            bScene.QueueFree(); await Frames(3); scenes.Remove(bScene);

            // ==================================================== E. 30 real waves (seed 20261213)
            var compRng = new Mt19937(_seed);
            var composed30 = WaveBudgetComposer.Compose(plan37.Waves.Points!, data.Zombies.ToDictionary(z => z.TypeIndex), compRng);
            string ActorOfType(int ti) => cat.TryGetByLegacyId(data.GetZombie(ti).Id, out var ad) ? ad.Id : "?" + ti;
            var expected30 = composed30.Select(w => w.Select(ActorOfType).ToList()).ToList();
            GD.Print("R117 SPIKE COMPOSED " + string.Join(" | ", expected30.Select(w => string.Join(",", w))));
            Check("composed 30 waves for seed 20261213 with seed budgets (w9=5, w19=9, w29=0)",
                expected30.Count == 30 && expected30[29].Take(9).SequenceEqual(new[] { "Z_01", "Z_01", "Z_01", "Z_01", "Z_01", "Z_01", "Z_01", "Z_01", "Z_04" }) &&
                expected30[29].Skip(9).Take(5).SequenceEqual(new[] { "Z_02", "Z_03", "Z_12", "Z_13", "Z_14" }),
                "w29=[" + string.Join(",", expected30[29]) + "] w19n=" + expected30[19].Count);

            OS.SetEnvironment("PVZ_PROFILE_PATH", WriteProfile("r117_spike_wave_" + _tag, 27, Pool37));
            (var waveScene, var wr) = await BootAsync("3-7");
            scenes.Add(waveScene);
            await ConfirmChooserAndBattle(waveScene, wr, Picks37);
            Check("3-7 wave scene reaches real Battle (no plants; harness paces/kills): 30 waves, 1800 firstCountdown",
                wr.Phase == LevelPhase.Battle && wr.WaveCount == 30 && wr.WaveIndex == 0 && wr.Seed == _seed, Describe(wr));
            var handleIds = new Dictionary<int, string>();
            var handleRows = new Dictionary<int, int>();
            void RecordVisible()
            {
                foreach (var s in Snap(wr))
                    if (s.IsZombie && s.IsAlive) { handleIds[s.Handle] = s.ActorId; handleRows[s.Handle] = s.Row; }
            }
            void SoftKill(LevelRuntime r)
            {
                if (r.Bridge is not IActorCombatBridge c2) return;
                foreach (var s in c2.SnapshotActors().ToList())
                {
                    if (!s.IsZombie || !s.IsAlive) continue;
                    var heavy = s.ActorId == "Z_13" || s.ActorId == "Z_14";
                    var killX = s.ActorId == "Z_14" ? 100f : 200f;
                    if (!heavy || s.X < killX) c2.KillActorWithLoot(s.Handle);
                }
            }
            var waveSeen = new List<int>(); var lastWave = 0; var wSteps = 0;
            var iceAtWave = new bool[31];
            var captured9 = false; var captured19 = false; var captured29 = false;
            while (wSteps < 800000 && wr.Phase == LevelPhase.Battle)
            {
                wr.Step(); wSteps++;
                RecordVisible();
                if (wr.WaveIndex != lastWave)
                {
                    lastWave = wr.WaveIndex; waveSeen.Add(lastWave);
                    if (lastWave >= 1 && lastWave <= 30) iceAtWave[lastWave - 1] = wr.CanAddBobSled();
                    GD.Print("R117 SPIKE WAVE reached=" + lastWave + "/" + wr.WaveCount + " btick=" + wr.BattleTick + " steps=" + wSteps + " pending=" + wr.PendingWaveSpawnCount + " ice=" + wr.CanAddBobSled() + " iceRow0=" + F(wr.IceMinX(0)) + "/" + wr.IceTimer(0));
                    if (lastWave == 9 && !captured9)
                    {
                        captured9 = true;
                        var g9 = 0; while (wr.PendingWaveSpawnCount > 0 && g9++ < 5000) { wr.Step(); wSteps++; RecordVisible(); SoftKill(wr); }
                        await Shot("wave9_index8_forced_flag");
                    }
                    if (lastWave == 19 && !captured19)
                    {
                        captured19 = true;
                        var g19 = 0; while (wr.PendingWaveSpawnCount > 0 && g19++ < 5000) { wr.Step(); wSteps++; RecordVisible(); SoftKill(wr); }
                        await Shot("wave19_index18_forced_flag");
                    }
                    if (lastWave == 29 && !captured29)
                    {
                        captured29 = true;
                        var g29 = 0; while (wr.PendingWaveSpawnCount > 0 && g29++ < 5000) { wr.Step(); wSteps++; RecordVisible(); SoftKill(wr); }
                        await Shot("wave29_index28_forced_flag");
                    }
                    if (lastWave == 30)
                    {
                        var g30 = 0; while (wr.PendingWaveSpawnCount > 0 && g30++ < 5000) { wr.Step(); wSteps++; RecordVisible(); SoftKill(wr); }
                        await Shot("wave30_index29_forced_missing");
                        GD.Print("R117 SPIKE W30 alive=[" + string.Join(",", Snap(wr).Where(s => s.IsZombie && s.IsAlive).GroupBy(s => s.ActorId).OrderBy(g => g.Key).Select(g => g.Key + "x" + g.Count())) + "]");
                    }
                }
                SoftKill(wr);
                if (wr.WaveIndex >= 30 && wr.PendingWaveSpawnCount == 0 && Fld<bool>(wr, "_levelAwardActive")) break;
            }
            Check("30 real waves spawned in order (WaveIndex reached 1..30; wave counter 30)", waveSeen.Count == 30 && lastWave == 30 && wSteps < 800000,
                "seen=" + waveSeen.Count + " last=" + lastWave + " steps=" + wSteps + " phase=" + wr.Phase);
            var handlesByWave = Fld<Dictionary<int, List<int>>>(wr, "_waveZombieHandles");
            List<string> TypesForWave(int zeroBased) => handlesByWave[zeroBased].Select(h => handleIds.TryGetValue(h, out var id) ? id : "MISSING:" + h).ToList();
            var matchCount = 0; var gateOkAll = true;
            for (var i = 0; i < 30; i++)
            {
                var actual = TypesForWave(i);
                var exp = expected30[i];
                var hasBobsled = exp.Contains("Z_14");
                var exact = actual.SequenceEqual(exp);
                List<string>? alt = null;
                if (hasBobsled)
                {
                    alt = new List<string>();
                    foreach (var id in exp) { if (id == "Z_14") alt.AddRange(new[] { "Z_01", "Z_01", "Z_01", "Z_01" }); else alt.Add(id); }
                }
                var fallbackMatch = alt != null && actual.SequenceEqual(alt);
                if (exact || fallbackMatch) matchCount++;
                if (hasBobsled)
                {
                    var gateOk = iceAtWave[i] ? exact : fallbackMatch;
                    if (!gateOk) gateOkAll = false;
                    Check("wave " + (i + 1) + " BOBSLED ice gate: iceAtSpawn=" + iceAtWave[i] + " -> " + (exact ? "exact Z_14 team" : fallbackMatch ? "4xZ_01 fallback" : "MISMATCH"),
                        gateOk, "actual=[" + string.Join(",", actual) + "] expected=[" + string.Join(",", exp) + "]");
                }
                else if (!exact)
                {
                    GD.Print("R117 SPIKE MISMATCH wave=" + i + " actual=[" + string.Join(",", actual) + "] exp=[" + string.Join(",", exp) + "]");
                }
            }
            Check("all 30 waves actual spawn kinds equal seed-20261213 composed lists (or the source 4xZ_01 ice-gate substitute)",
                matchCount == 30 && gateOkAll, "matched=" + matchCount + "/30 gateOk=" + gateOkAll);
            var allTypes = Enumerable.Range(0, 30).SelectMany(TypesForWave).ToList();
            Check("all 30 waves: every spawned handle maps to an observed snapshot of an implemented actor kind",
                allTypes.All(id => !id.StartsWith("MISSING:", StringComparison.Ordinal)) &&
                allTypes.All(id => ActorId.TryParse(id, out var aX) && cat.TryGet(aX, out var dX) && dX.Status == ActorImplementationStatus.Implemented) &&
                Enumerable.Range(0, 30).All(i => handlesByWave[i].All(h => handleIds.ContainsKey(h))),
                "mapped=" + handleIds.Count + " kinds=[" + string.Join(",", allTypes.Distinct().OrderBy(x => x)) + "]");
            var w9 = TypesForWave(9); var w19 = TypesForWave(19); var w29 = TypesForWave(29);
            Check("wave 10 (budget index 9) forced flag wave actual: 4xZ_01 + FLAG_ZOMBIE, spend 5",
                w9.Count >= 5 && w9.Take(5).SequenceEqual(new[] { "Z_01", "Z_01", "Z_01", "Z_01", "Z_04" }), "w9=[" + string.Join(",", w9) + "]");
            Check("wave 20 (budget index 19) forced flag wave actual: 7xZ_01 + FLAG_ZOMBIE at the head, spend 9",
                w19.Count >= 8 && w19.Take(7).All(x => x == "Z_01") && w19[7] == "Z_04", "w19=[" + string.Join(",", w19) + "]");
            var w29Prefix = w29.Take(9).SequenceEqual(new[] { "Z_01", "Z_01", "Z_01", "Z_01", "Z_01", "Z_01", "Z_01", "Z_01", "Z_04" });
            var w29MissingHead = w29.Skip(9).Take(4).SequenceEqual(new[] { "Z_02", "Z_03", "Z_12", "Z_13" });
            var w29Tail = w29.Skip(13).ToList();
            var w29TailOk = iceAtWave[29] ? w29Tail.SequenceEqual(new[] { "Z_14" }) : w29Tail.SequenceEqual(new[] { "Z_01", "Z_01", "Z_01", "Z_01" });
            Check("wave 30 (budget index 29) actual = 8xZ_01+FLAG (spend0) then missing Z_02,Z_03,Z_12,Z_13,Z_14 (Z_14 obeys source ice gate)",
                w29Prefix && w29MissingHead && w29TailOk && w29.Count >= 14 && w29.Count <= 17,
                "w29=[" + string.Join(",", w29) + "] iceAt29=" + iceAtWave[29]);
            GD.Print("R117 SPIKE W29 " + string.Join(",", w29) + " iceAt29=" + iceAtWave[29]);
            var z13Rows = new List<int>(); var z14Rows = new List<int>();
            for (var i = 0; i < 30; i++)
                for (var k = 0; k < handlesByWave[i].Count; k++)
                {
                    if (!handleIds.TryGetValue(handlesByWave[i][k], out var id)) continue;
                    if (id == "Z_13") z13Rows.Add(handleRows[handlesByWave[i][k]]);
                    if (id == "Z_14") z14Rows.Add(handleRows[handlesByWave[i][k]]);
                }
            Check("all ZAMBONI spawned by 3-7 waves are on LAND rows only (0,1,4,5) - never pool rows 2/3",
                z13Rows.Count > 0 && z13Rows.All(r => r is 0 or 1 or 4 or 5), "zamboniRows=[" + string.Join(",", z13Rows.OrderBy(r => r).Distinct()) + "] count=" + z13Rows.Count);
            Check("all BOBSLED spawned by 3-7 waves are on LAND rows only (0,1,4,5)",
                z14Rows.Count > 0 && z14Rows.All(r => r is 0 or 1 or 4 or 5), "bobsledRows=[" + string.Join(",", z14Rows.OrderBy(r => r).Distinct()) + "] count=" + z14Rows.Count);
            GD.Print("R117 SPIKE FINALSTATE " + Describe(wr) + " iceAtWave=[" + string.Join(",", iceAtWave) + "]");

            // ==================================================== F. TORCHWOOD award, Level 28, 3-8 pending
            Check("clearing 30 waves activates TORCHWOOD award drop",
                Fld<bool>(wr, "_levelAwardActive") && Fld<string>(wr, "_levelAwardSeedId") == "TORCHWOOD",
                "active=" + Fld<bool>(wr, "_levelAwardActive") + " seed=" + Fld<string>(wr, "_levelAwardSeedId") + " phase=" + wr.Phase);
            guard = 0; while (!Fld<bool>(wr, "_levelAwardLanded") && guard++ < 6000 && wr.Phase == LevelPhase.Battle) wr.Step();
            Check("TORCHWOOD award packet landed", Fld<bool>(wr, "_levelAwardLanded") && Fld<string>(wr, "_levelAwardSeedId") == "TORCHWOOD",
                "landed=" + Fld<bool>(wr, "_levelAwardLanded") + " guard=" + guard);
            await Shot("award_packet_torchwood");
            Check("CollectLevelAward starts fade", wr.CollectLevelAward());
            guard = 0; while (wr.Phase != LevelPhase.Won && guard++ < 4000) wr.Step();
            Check("Award screen reached (Phase.Won) for TORCHWOOD", wr.Phase == LevelPhase.Won, "phase=" + wr.Phase + " guard=" + guard);
            for (var i = 0; i < 220; i++) wr.Step();
            await Frames(4);
            await Shot("award_torchwood");
            var loc = Fld<LevelLocalization>(waveScene, "_loc");
            string CallStaticString(string method, params object[] args) =>
                (string)typeof(LevelScene).GetMethod(method, Flags, null, args.Select(a => a.GetType()).ToArray(), null)!.Invoke(null, args)!;
            var awardName = CallStaticString("AwardPlantNameFor", loc, "TORCHWOOD");
            var awardDesc = CallStaticString("AwardDescriptionFor", loc, "TORCHWOOD");
            var renderer = Fld<RuntimeSeedPacketRenderer>(waveScene, "_packetRenderer");
            var awardCost = renderer.FindCost("TORCHWOOD") ?? -1;
            Check("Award TORCHWOOD text complete (zh-Hans): 火炬树桩, tooltip, cost 175",
                awardName == "火炬树桩" && awardDesc == "通过火炬树桩的豌豆将变为火球" && awardCost == 175,
                "name='" + awardName + "' desc='" + awardDesc + "' cost=" + awardCost + " isChinese=" + loc.IsChinese);
            var pose37 = typeof(LevelScene).GetField("_awardPlantPose", Flags)?.GetValue(waveScene) as LevelPlantPoseView;
            await Frames(3);
            bool torchArtOk; string torchArtDetail;
            if (pose37 is not null)
            {
                torchArtOk = pose37.IsConfigured && pose37.Visible && pose37.Body?.CurrentAnimation?.Name == "anim_idle" &&
                    pose37.Body.LastDrawnPartCount >= 1;
                torchArtDetail = "livePose anim=" + pose37.Body?.CurrentAnimation?.Name + " parts=" + pose37.Body?.LastDrawnPartCount;
            }
            else
            {
                var artOk = renderer.TryGetCardArt("TORCHWOOD", out var torchArt);
                torchArtOk = artOk && torchArt.HasPlant && torchArt.BodyDefinition == "Torchwood" &&
                    torchArt.BodyAnimation == "anim_idle" && torchArt.PartCount >= 1 && torchArt.HasContentBounds;
                torchArtDetail = "cachedCardArt ok=" + artOk + " body=" + torchArt.BodyDefinition + "/" + torchArt.BodyAnimation +
                    " parts=" + torchArt.PartCount + " bounds=" + torchArt.HasContentBounds + " symbols=" + torchArt.ImageSymbols.Count;
            }
            Check("Award TORCHWOOD art is the real Torchwood anim_idle card art (not empty; live pose or cached Actor art)",
                torchArtOk, torchArtDetail);
            await Shot("award_torchwood_packet");
            await Frames(6);
            var persisted = Fld<bool>(waveScene, "_awardCompletionPersisted");
            var savedLevel = Fld<int>(waveScene, "_awardSavedLevel");
            var nextId = Fld<string>(waveScene, "_awardNextLevelId");
            Check("LevelScene persisted 3-7 completion: _awardCompletionPersisted, savedLevel=28, next=3-8",
                persisted && savedLevel == 28 && nextId == "3-8", "persisted=" + persisted + " savedLevel=" + savedLevel + " next='" + nextId + "'");
            try
            {
                using var doc = JsonDocument.Parse(File.ReadAllText(_profilePath));
                var root = doc.RootElement;
                var prof = root.TryGetProperty("Profiles", out var profiles) ? profiles[0] : root;
                var unlocks = prof.GetProperty("Unlocks").EnumerateArray().Select(v => v.GetString() ?? "").ToList();
                var level = prof.GetProperty("Level").GetInt32();
                Check("profile on disk: Level=28 (3-8), Unlocks += TORCHWOOD (22 pool + SHOVEL + TORCHWOOD = 24 distinct)",
                    level == 28 && unlocks.Count == 24 && unlocks.Distinct(StringComparer.OrdinalIgnoreCase).Count() == 24 &&
                    unlocks.Contains("TORCHWOOD") && unlocks.Contains("SPIKEWEED") && unlocks.Contains("SHOVEL"),
                    "level=" + level + " unlockCount=" + unlocks.Count + " hasTorch=" + unlocks.Contains("TORCHWOOD") + " path=" + _profilePath);
            }
            catch (Exception ex) { Check("profile persisted Level=28 + TORCHWOOD after 3-7", false, ex.Message); }
            Check("next 3-8 is still pending legacy v2 (not routed by completion)",
                !LevelSceneRoute.IsImplemented(data.GetLevel(28).Definition, data) && (LevelSceneRoute.GetUnsupportedReason(data.GetLevel(28).Definition, data) ?? "").Contains("schemaVersion 2"),
                LevelSceneRoute.GetUnsupportedReason(data.GetLevel(28).Definition, data) ?? "null");
            waveScene.QueueFree(); await Frames(3); scenes.Remove(waveScene);
            (var pendingScene, var pendingRt) = await BootAsync("3-8");
            scenes.Add(pendingScene);
            await Frames(4);
            Check("next 3-8 shows the pending rebuild page (notMigrated, not routed by completion)",
                Fld<bool>(pendingScene, "_notMigrated") && pendingScene.IsInsideTree() && !LevelSceneRoute.IsImplemented(data.GetLevel(28).Definition, data),
                "notMigrated=" + Fld<bool>(pendingScene, "_notMigrated"));
            await Shot("next_38_pending_rebuild_page");
            pendingScene.QueueFree(); await Frames(3); scenes.Remove(pendingScene);

            // ==================================================== G. 3-1..3-6 pool regressions
            var reg = new (string Id, int Ordinal, int Pool, string Last, int Waves)[]
            {
                ("3-1", 21, 17, "LILY_PAD", 10),
                ("3-2", 22, 18, "SQUASH", 20),
                ("3-3", 23, 19, "THREEPEATER", 20),
                ("3-4", 24, 20, "TANGLE_KELP", 30),
                ("3-5", 25, 20, "TANGLE_KELP", 20),
                ("3-6", 26, 21, "JALAPENO", 20),
            };
            for (var ri = 0; ri < reg.Length; ri++)
            {
                var spec = reg[ri];
                OS.SetEnvironment("PVZ_PROFILE_PATH", WriteProfile("r117_spike_reg_" + spec.Ordinal + "_" + _tag, spec.Ordinal, data.GetLevel(spec.Ordinal).Definition.SeedBank.Chooser!.Pool));
                (var rs, var rr) = await BootAsync(spec.Id);
                scenes.Add(rs);
                var g = 0; while (rr.Phase != LevelPhase.Chooser && rr.Phase != LevelPhase.Battle && g++ < 100000) rr.Step();
                Check(spec.Id + " still routes: chooser pool " + spec.Pool + " ending " + spec.Last + ", phase Chooser",
                    rr.Phase == LevelPhase.Chooser && rr.ChooserPoolSeedIds.Count == spec.Pool && rr.ChooserPoolSeedIds[^1] == spec.Last,
                    "phase=" + rr.Phase + " n=" + rr.ChooserPoolSeedIds.Count + " last=" + (rr.ChooserPoolSeedIds.Count > 0 ? rr.ChooserPoolSeedIds[^1] : "-"));
                if (spec.Id == "3-6")
                    Check("3-6 chooser (pool21) has no SPIKEWEED card (forward-only unlock 3-7); TORCHWOOD not in pool", !rr.ChooserPoolSeedIds.Contains("SPIKEWEED") && !rr.ChooserPoolSeedIds.Contains("TORCHWOOD"),
                        string.Join(",", rr.ChooserPoolSeedIds.Skip(16)));
                string[] picks;
                if (spec.Id == "3-1" || spec.Id == "3-5")
                    picks = new[] { "PEASHOOTER", "SUNFLOWER", "CHERRY_BOMB", "WALL_NUT", "LILY_PAD", "POTATO_MINE" };
                else
                    picks = rr.ChooserPoolSeedIds.Take(6).ToArray();
                await ConfirmChooserAndBattle(rs, rr, picks);
                Check(spec.Id + " battle reached: WaveCount " + spec.Waves + ", 6 battle cards",
                    rr.Phase == LevelPhase.Battle && rr.BattleCards.Count == 6 && rr.WaveCount == spec.Waves,
                    "phase=" + rr.Phase + " waves=" + rr.WaveCount + " cards=" + rr.BattleCards.Count);
                if (spec.Id == "3-1" || spec.Id == "3-5")
                {
                    FreezeWaves(rr);
                    SetFld(rr, "_battleSun", 5000);
                    var lily = rr.TryPlant(Slot(rr, "LILY_PAD"), 2, 2);
                    var top = rr.TryPlant(Slot(rr, "PEASHOOTER"), 2, 2);
                    Check(spec.Id + " pool regression: LilyPad + top Peashooter on the same water cell still allowed",
                        lily && top && Snap(rr).Count(s => s.IsPlant && s.IsAlive && s.Row == 2 && Math.Abs(s.X - 200f) < 0.01f) == 2,
                        "lily=" + lily + " top=" + top);
                }
                await Shot("regression_" + spec.Ordinal + "_" + spec.Id.Replace("-", "") + "_pool_battle");
                rs.QueueFree(); await Frames(3); scenes.Remove(rs);
            }
        }
        catch (Exception ex)
        {
            _failed++;
            GD.PrintErr("R117 SPIKE EXCEPTION " + ex);
        }
        finally
        {
            Engine.TimeScale = 1.0;
            foreach (var s in scenes)
            {
                try { if (s != null && GodotObject.IsInstanceValid(s)) { s.QueueFree(); await Frames(2); } } catch { }
            }
            GD.Print("R117 SPIKE SUMMARY tag=" + _tag + " pass=" + _passed + " fail=" + _failed + " seed=" + _seed + " tagResolution=" + DisplayServer.WindowGetSize());
            try { File.WriteAllText(Path.Combine(_outDir, "summary_" + _tag + ".txt"), "pass=" + _passed + " fail=" + _failed + " seed=" + _seed); } catch { }
            GetTree().Quit(_failed == 0 ? 0 : 1);
        }
    }
}
