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
using PVZGodotZP.Presentation.Combat;
using PVZGodotZP.Presentation.Reanim;

namespace PVZGodotZP.Dev;

/// <summary>
/// r116 3-1 independent verification probe (real window, non-headless): drives the real
/// LevelScene/runtime through chooser -> battle -> pool planting/layering -> shovel ->
/// mowers/PoolCleaner -> water crater -> smoke -> 10th flag wave -> SQUASH award.
/// Deterministic: Engine.TimeScale=0 and every simulation step is an explicit runtime.Step().
/// The clean second scene reaches wave 10 by killing spawned zombies each tick (test harness
/// only) so the real wave timers/pickers/forced+missing spawn path runs unmodified.
/// </summary>
public partial class R116World3PoolProbe : Node2D
{
    private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;
    private string _outDir = "work/r116-probe";
    private string _tag = "43";
    private int _passed, _failed;
    private static string F(float v) => v.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);

    private void Check(string name, bool ok, string detail = "")
    {
        if (ok) _passed++; else _failed++;
        GD.Print((ok ? "R116 POOL PASS " : "R116 POOL FAIL ") + name + (detail.Length > 0 ? " detail=" + detail : ""));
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
        }
        _outDir = Path.GetFullPath(_outDir);
        _ = RunAsync();
    }

    private string _profilePath = string.Empty;
    private string WriteProfile(string name)
    {
        var data = GameDataLoader.LoadEmbedded();
        // A natural arrival at 3-1 has exactly the previous 16 rewards + LILY_PAD unlocked.
        var unlocks = data.GetLevel(21).Definition.SeedBank.Chooser!.Pool.ToList();
        unlocks.Add("SHOVEL");
        var payload = new Dictionary<string, object?>
        {
            ["Name"] = name, ["Language"] = "zh-Hans", ["Level"] = 21, ["Unlocks"] = unlocks,
            ["AdventureFinished"] = false, ["Purchases"] = 0,
            // r119 regression update: r118 restored the original rule that the PoolCleaner
            // exists on pool rows only after STORE_ITEM_POOL_CLEANER is purchased. This r116
            // scenario explicitly exercises the PoolCleaner path; without this it now correctly
            // gets six ordinary LawnMowers. Default/no-poolcleaner behavior is covered by
            // R118PoolVisualProbe (6 LawnMowers) and the purchased path here.
            ["StorePurchases"] = new Dictionary<string, int> { ["POOL_CLEANER"] = 1 },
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
        Check("capture " + name, err == Error.Ok && File.Exists(path), $"path={path} size={image.GetWidth()}x{image.GetHeight()}");
    }

    private static T Fld<T>(object o, string name) => (T)o.GetType().GetField(name, Flags)!.GetValue(o)!;
    private static void SetFld(object o, string name, object value) => o.GetType().GetField(name, Flags)!.SetValue(o, value);

    private static LevelRuntime Runtime(LevelScene s) => Fld<LevelRuntime>(s, "_runtime");

    private static string Describe(LevelRuntime rt)
    {
        var flags = new List<string>();
        for (var r = 0; r < 6; r++) flags.Add($"r{r}:{rt.MowerPhaseFor(r)}/{rt.MowerPoolHeight(r)}/x={F(rt.MowerX(r))}");
        return $"phase={rt.Phase} tick={rt.Tick} btick={rt.BattleTick} wave={rt.WaveIndex}/{rt.WaveCount} " +
               $"poolCounter={rt.PoolEffectCounter} lvl={string.Join(" ", flags)}";
    }

    /// <summary>Scene-level chooser confirm (closes the panel) followed by its deterministic chooser clock.</summary>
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
        {
            if (!s.IsZombie || !s.IsAlive) continue;
            if (combat.KillActorWithLoot(s.Handle)) n++;
        }
        return n;
    }

    private async Task RunAsync()
    {
        LevelScene? scene = null;
        LevelScene? waveScene = null;
        try
        {
            Directory.CreateDirectory(_outDir);
            Engine.TimeScale = 0.0;
            GetTree().Paused = false;
            var data = GameDataLoader.LoadEmbedded();
            var picks = new[] { "PEASHOOTER", "SUNFLOWER", "CHERRY_BOMB", "WALL_NUT", "POTATO_MINE", "LILY_PAD" };

            // =========================================================== scene 1
            OS.SetEnvironment("PVZ_PROFILE_PATH", WriteProfile("r116_pool_" + _tag));
            var packed = GD.Load<PackedScene>("res://src/Scenes/LevelScene.tscn") ?? throw new Exception("LevelScene missing");
            scene = packed.Instantiate<LevelScene>();
            typeof(LevelScene).GetField("_levelId", Flags)!.SetValue(scene, "3-1");
            AddChild(scene);
            await Frames(3);
            var rt = Runtime(scene);

            var guard = 0;
            while (rt.Phase != LevelPhase.Chooser && rt.Phase != LevelPhase.Battle && guard++ < 100000) rt.Step();
            Check("3-1 enters chooser", rt.Phase == LevelPhase.Chooser, $"phase={rt.Phase} tick={rt.Tick}");
            Check("chooser pool 17 cards", rt.ChooserPoolSeedIds.Count == 17, $"count={rt.ChooserPoolSeedIds.Count} ids=[{string.Join(",", rt.ChooserPoolSeedIds)}]");
            Check("chooser pool contains LILY_PAD", rt.ChooserPoolSeedIds.Contains("LILY_PAD"));
            Check("chooser required 6", rt.ChooserRequiredCount == 6, $"required={rt.ChooserRequiredCount}");
            typeof(LevelScene).GetMethod("SettleChooserForTest", Flags)?.Invoke(scene, null);
            await Frames(4);
            await Shot("chooser_17_cards");
            ConfirmThroughScene(scene, picks);
            guard = 0;
            while (rt.Phase != LevelPhase.Battle && guard++ < 100000) rt.Step();
            Check("confirm chooser -> battle", rt.Phase == LevelPhase.Battle, $"phase={rt.Phase} tick={rt.Tick} btick={rt.BattleTick}");
            Check("six picked cards in bank", rt.BattleCards.Count == 6 && picks.All(p => rt.BattleCards.Any(c => c.SeedId == p)),
                $"cards=[{string.Join(",", rt.BattleCards.Select(c => c.SeedId))}]");
            Check("starting sun 50", rt.Sun == 50, $"sun={rt.Sun}");
            Check("3-1 six playable rows", rt.BattleCards.Count == 6 && rt.Plan.PlayableRows.Contains(2) && rt.Plan.PlayableRows.Contains(3));

            // ---- planting state before any wave arrives
            SetFld(rt, "_battleSun", 5000);
            var peaSlot = Slot(rt, "PEASHOOTER");
            var sunSlot = Slot(rt, "SUNFLOWER");
            var mineSlot = Slot(rt, "POTATO_MINE");
            var lilySlot = Slot(rt, "LILY_PAD");
            var sunBefore = rt.Sun;
            var rejected = rt.TryPlant(peaSlot, 2, 2);
            Check("water row rejects plain PEASHOOTER (no lilypad)", !rejected && rt.Sun == sunBefore && rt.BattleCards[peaSlot].CooldownTicks == 0,
                $"rejected={!rejected} sun={rt.Sun}/{sunBefore} cooldown={rt.BattleCards[peaSlot].CooldownTicks}");
            var rejected3 = rt.TryPlant(peaSlot, 4, 3);
            Check("row 3 water also rejects plain plant", !rejected3 && rt.Sun == sunBefore && rt.BattleCards[peaSlot].CooldownTicks == 0);
            Check("land planting still works (POTATO_MINE at 0,0)", rt.TryPlant(mineSlot, 0, 0), $"sun={rt.Sun}");

            var sunBeforeLily = rt.Sun;
            Check("LILY_PAD plants on water (2,2), cost 25", rt.TryPlant(lilySlot, 2, 2) && rt.Sun == sunBeforeLily - 25,
                $"sun={rt.Sun} (expected {sunBeforeLily - 25})");
            Check("LILY_PAD card entered cooldown", rt.BattleCards[lilySlot].CooldownTicks == rt.BattleCards[lilySlot].RechargeTicks);
            var snap0 = Snap(rt);
            var baseSnap = snap0.FirstOrDefault(s => s.IsPlant && s.IsAlive && s.Row == 2 && s.ActorId == "P_17" &&
                                                     MathF.Abs(s.X - BoardGeometry.GridToPixelX(2)) < 30f);
            Check("LilyPad base snapshot present and flagged IsBasePlant", baseSnap.Handle != 0 && baseSnap.IsBasePlant && baseSnap.IsPlant,
                $"handle={baseSnap.Handle} base={baseSnap.IsBasePlant} x={F(baseSnap.X)} y={F(baseSnap.Y)}");
            var sun2 = rt.Sun;
            Check("PEASHOOTER planted on top of LilyPad", rt.TryPlant(peaSlot, 2, 2) && rt.Sun == sun2 - 100, $"sun={rt.Sun}");
            var snap1 = Snap(rt);
            var cellPlants = snap1.Where(s => s.IsPlant && s.IsAlive && s.Row == 2 && MathF.Abs(s.X - BoardGeometry.GridToPixelX(2)) < 30f).ToList();
            Check("same cell holds 2 plants: base + top", cellPlants.Count == 2 && cellPlants.Count(s => s.IsBasePlant) == 1 && cellPlants.Any(s => !s.IsBasePlant && s.ActorId == "P_01"),
                string.Join(";", cellPlants.Select(s => $"{s.ActorId}:base={s.IsBasePlant}")));
            var sun3 = rt.Sun;
            Check("third plant in same cell rejected (top occupied)", !rt.TryPlant(sunSlot, 2, 2) && rt.Sun == sun3);
            Check("LILY_PAD cannot be planted on land (1,0)", !rt.TryPlant(lilySlot, 1, 0), $"sun={rt.Sun}");

            // ---- pool planting particles + water layer state
            Check("pool planting particle system spawned", rt.PoolPlantingSpawned >= 2 && rt.PoolPlantingParticles.Count > 0,
                $"spawned={rt.PoolPlantingSpawned} live={rt.PoolPlantingParticles.Count} last=({F(rt.PoolPlantingLastX)},{F(rt.PoolPlantingLastY)}) row={rt.PoolPlantingLastRow}");
            var poolCounterBefore = rt.PoolEffectCounter;
            for (var i = 0; i < 2; i++) rt.Step();
            Check("pool effect counter advances with ticks", rt.PoolEffectCounter == poolCounterBefore + 2, $"before={poolCounterBefore} after={rt.PoolEffectCounter}");
            await Shot("battle_lilypad_top_splash");
            var water = Fld<PoolWaterEffect>(scene, "_poolWaterEffect");
            Check("pool water effect ready and drawing (3 layers x 150 triangles)", water.Ready && water.FramesDrawn > 0 && water.LastDrawnTriangles == 150,
                $"ready={water.Ready} frames={water.FramesDrawn} tris={water.LastDrawnTriangles} causticUploads={water.CausticUploads} lastCounter={water.LastCounter}");
            var uploadsBefore = water.CausticUploads;
            for (var i = 0; i < 3; i++) rt.Step();
            await Frames(2);
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            Check("caustic texture re-uploaded as pool counter changes", water.CausticUploads > uploadsBefore && water.LastCounter == rt.PoolEffectCounter,
                $"uploads={water.CausticUploads} last={water.LastCounter} counter={rt.PoolEffectCounter}");
            Check("pool planting particle layer exists", Fld<ParticleStateLayer>(scene, "_poolPlantingParticleLayer") != null);

            // ---- shovel top-first order
            var center = new Vector2(BoardGeometry.GridToPixelX(2) + 40, BoardGeometry.GridToPixelY(0, 2, TerrainKind.Pool) + 30);
            var targetTop = rt.FindShovelTarget(center);
            Check("shovel target picks top plant first", targetTop?.ActorId == "P_01", $"target={targetTop?.ActorId} base={targetTop?.IsBasePlant}");
            Check("shovel selectable", rt.SelectShovel(), $"selected={rt.ShovelSelected} available={rt.ShovelAvailable}");
            var dug = rt.TryUseShovelAt(center);
            var snap2 = Snap(rt);
            Check("shovel dig top plant; LilyPad base survives", dug && snap2.Any(s => s.IsPlant && s.IsAlive && s.ActorId == "P_17" && s.IsBasePlant) &&
                  !snap2.Any(s => s.IsPlant && s.IsAlive && s.ActorId == "P_01"), $"dug={dug}");
            var targetBase = rt.FindShovelTarget(center);
            Check("shovel target now finds LilyPad base", targetBase?.ActorId == "P_17" && targetBase?.IsBasePlant == true, $"target={targetBase?.ActorId}");
            Check("re-plant SUNFLOWER on the now-free LilyPad top", rt.TryPlant(sunSlot, 2, 2), $"sun={rt.Sun}");
            await Shot("battle_lilypad_top2");

            // ---- six mower nodes
            guard = 0;
            while (guard++ < 5000 && Enumerable.Range(0, 6).Any(r => rt.MowerPhaseFor(r) != MowerPhase.Idle &&
                       rt.MowerPhaseFor(r) != MowerPhase.Finished)) rt.Step();
            var phases = Enumerable.Range(0, 6).Select(r => rt.MowerPhaseFor(r).ToString()).ToArray();
            Check("6 mower slots all present and idle", phases.All(p => p == "Idle"), string.Join(",", phases));
            Check("rows 2,3 are PoolCleaner; rows 0,1,4,5 LawnMower",
                rt.MowerIsPoolCleaner(2) && rt.MowerIsPoolCleaner(3) && !rt.MowerIsPoolCleaner(0) && !rt.MowerIsPoolCleaner(1) &&
                !rt.MowerIsPoolCleaner(4) && !rt.MowerIsPoolCleaner(5));
            var mowerNodes = Fld<Dictionary<int, ReanimPlayer>>(scene, "_mowerNodes");
            Check("6 mower reanim nodes built", mowerNodes.Count == 6 && Enumerable.Range(0, 6).All(mowerNodes.ContainsKey), $"count={mowerNodes.Count}");
            var nodeAnims = Enumerable.Range(0, 6).Select(r => mowerNodes[r].CurrentAnimation?.Name ?? "?").ToArray();
            Check("pool cleaner nodes use anim_land scale .8; lawn mowers anim_normal scale .85",
                nodeAnims[2] == "anim_land" && nodeAnims[3] == "anim_land" && nodeAnims[0] == "anim_normal" && nodeAnims[1] == "anim_normal" &&
                nodeAnims[4] == "anim_normal" && nodeAnims[5] == "anim_normal" &&
                Math.Abs(mowerNodes[2].Scale.X - 0.8f) < 0.001f && Math.Abs(mowerNodes[0].Scale.X - 0.85f) < 0.001f,
                $"anims=[{string.Join(",", nodeAnims)}] scale2={mowerNodes[2].Scale.X} scale0={mowerNodes[0].Scale.X}");
            Check("6 mower nodes visible", Enumerable.Range(0, 6).All(r => mowerNodes[r].Visible));
            await Shot("battle_six_mowers");

            // ---- trigger the row-2 PoolCleaner with a real spawned zombie
            var mowerBefore = rt.MowerX(2);
            var spawnOk = rt.SpawnZombieAtForTest("Z_01", mowerBefore - 10f, 2);
            guard = 0;
            while (rt.MowerPhaseFor(2) != MowerPhase.Running && guard++ < 200) rt.Step();
            Check("row2 PoolCleaner triggered by zombie", spawnOk && rt.MowerPhaseFor(2) == MowerPhase.Running,
                $"spawn={spawnOk} phase={rt.MowerPhaseFor(2)} x={F(rt.MowerX(2))} kills={rt.MowerKills(2)}");
            Check("PoolCleaner instant-kills with DieWithLoot", rt.MowerKills(2) >= 1 && !Snap(rt).Any(s => s.IsZombie && s.IsAlive && s.Row == 2 && s.X < mowerBefore + 200),
                $"kills={rt.MowerKills(2)} zoom={string.Join(",", Snap(rt).Where(s => s.IsZombie).Select(s => s.ActorId + "@" + F(s.X)))}");
            guard = 0;
            while (rt.MowerPoolHeight(2) != PoolMowerHeight.InPool && guard++ < 300) rt.Step();
            Check("PoolCleaner sinks into pool (DownToPool->InPool) and uses anim_water", rt.MowerPoolHeight(2) == PoolMowerHeight.InPool && rt.MowerAnimation(2) == "anim_water",
                $"height={rt.MowerPoolHeight(2)} anim={rt.MowerAnimation(2)} x={F(rt.MowerX(2))} alt={F(rt.MowerAltitude(2))} animFrame={F(rt.MowerAnimFrame(2))}");
            await Shot("pool_cleaner_in_pool");
            guard = 0;
            while (rt.MowerPhaseFor(2) != MowerPhase.Finished && guard++ < 2000) rt.Step();
            Check("PoolCleaner crosses pool and finishes at right edge", rt.MowerPhaseFor(2) == MowerPhase.Finished && rt.MowerPoolHeight(2) == PoolMowerHeight.Land,
                $"phase={rt.MowerPhaseFor(2)} height={rt.MowerPoolHeight(2)} x={F(rt.MowerX(2))} kills={rt.MowerKills(2)} btick={rt.BattleTick}");

            // ---- trigger the row-3 PoolCleaner too
            var mower3 = rt.MowerX(3);
            rt.SpawnZombieAtForTest("Z_01", mower3 - 10f, 3);
            guard = 0;
            while (rt.MowerPhaseFor(3) != MowerPhase.Running && guard++ < 200) rt.Step();
            guard = 0;
            while (rt.MowerPoolHeight(3) != PoolMowerHeight.InPool && guard++ < 300) rt.Step();
            Check("row3 PoolCleaner also triggers/sinks/kills", rt.MowerKills(3) >= 1 && rt.MowerAnimation(3) == "anim_water",
                $"phase={rt.MowerPhaseFor(3)} height={rt.MowerPoolHeight(3)} anim={rt.MowerAnimation(3)} kills={rt.MowerKills(3)}");
            // land rows keep the original LawnMower path: trigger with a real spawned zombie in each row.
            var landMowers = new List<string>();
            foreach (var lr in new[] { 0, 1, 4, 5 })
            {
                rt.SpawnZombieAtForTest("Z_01", rt.MowerX(lr) - 10f, lr);
                var lg = 0;
                while (rt.MowerPhaseFor(lr) != MowerPhase.Running && lg++ < 120) rt.Step();
                landMowers.Add($"r{lr}:{rt.MowerPhaseFor(lr)}/k{rt.MowerKills(lr)}");
            }
            Check("land rows 0,1,4,5 LawnMower also trigger and kill", Enumerable.Range(0, 6).Where(r => r is 0 or 1 or 4 or 5)
                .All(r => rt.MowerPhaseFor(r) == MowerPhase.Running && rt.MowerKills(r) >= 1), string.Join(" ", landMowers));

            // ---- all 16 old plants + water crater
            var oldSeeds = new[] { "PEASHOOTER", "SUNFLOWER", "CHERRY_BOMB", "WALL_NUT", "POTATO_MINE", "SNOW_PEA", "CHOMPER",
                "REPEATER", "PUFF_SHROOM", "SUN_SHROOM", "FUME_SHROOM", "GRAVE_BUSTER", "HYPNO_SHROOM", "SCAREDY_SHROOM", "ICE_SHROOM", "DOOM_SHROOM" };
            var addCard = typeof(LevelRuntime).GetMethod("AddBattleCard", Flags)!;
            var nextSlot = rt.BattleCards.Count;
            foreach (var seed in oldSeeds)
            {
                if (Slot(rt, seed) >= 0) continue;
                addCard.Invoke(rt, new object[] { nextSlot++, seed });
            }
            Check("all 16 old plant cards available for smoke", oldSeeds.All(s => Slot(rt, s) >= 0));
            SetFld(rt, "_battleSun", 1000000);
            var doomSlot = Slot(rt, "DOOM_SHROOM");
            rt.BattleCards[lilySlot].CooldownTicks = 0;
            rt.BattleCards[doomSlot].CooldownTicks = 0;
            var doomPlanted = rt.TryPlant(lilySlot, 5, 2) && rt.TryPlant(doomSlot, 5, 2);
            var doomSnap = Snap(rt).FirstOrDefault(s => s.IsPlant && s.IsAlive && s.ActorId == "P_16" && s.Row == 2);
            Check("DOOM_SHROOM planted on LilyPad in water row", doomPlanted && doomSnap.Handle != 0, $"snap={doomSnap.ActorId}@{doomSnap.Row}");
            if (doomSnap.Handle != 0 && rt.Bridge is ActorSceneBridge bridge)
            {
                var doomState = bridge.TryGetActorState(doomSnap.Handle);
                if (doomState != null) doomState.Sleeping = false; // daytime sleep -> awake (Coffee-like test hook)
            }
            guard = 0;
            while (rt.CraterCount == 0 && guard++ < 600) rt.Step();
            var crater = rt.GetCraterAt(5, 2);
            Check("DoomShroom detonates in pool -> water crater at (5,2) row 2", crater != null && crater!.Row == 2 && crater.Column == 5 && rt.HasCraterAt(5, 2),
                $"craters={rt.CraterCount} row={crater?.Row} col={crater?.Column} counter={crater?.Counter} guard={guard}");
            Check("crater cell rejects planting", !rt.TryPlant(lilySlot, 5, 2) && !rt.TryPlant(doomSlot, 5, 2));
            // The r114 purple flash lasts 50 ticks; the Doom particle system lives 400 ticks
            // (DUSK cloud + DOOM!! word). Let both expire so the water crater art is visible.
            for (var i = 0; i < 430; i++) rt.Step();
            Check("water crater still alive after Doom cloud expires", rt.GetCraterAt(5, 2) != null && rt.GetCraterAt(5, 2)!.Counter > 17000,
                $"counter={rt.GetCraterAt(5, 2)?.Counter} count={rt.CraterCount} btick={rt.BattleTick}");
            await Shot("water_crater_day");

            // ---- 16 old plants in pool: reject direct water, allow LilyPad top except source exceptions
            var cells = new List<(int x, int y)>();
            for (var c = 0; c < 9; c++) { if (c != 2 && c != 5) cells.Add((c, 2)); cells.Add((c, 3)); }
            var cellIdx = 0;
            var topOk = 0; var rejectedDirect = 0; var onlyGroundRejected = 0; var graveRejected = 0;
            foreach (var seed in oldSeeds)
            {
                if (seed is "POTATO_MINE" or "GRAVE_BUSTER") continue;
                var slot = Slot(rt, seed);
                var cell = cells[cellIdx++];
                rt.BattleCards[lilySlot].CooldownTicks = 0;
                rt.BattleCards[slot].CooldownTicks = 0;
                var sb = rt.Sun;
                var direct = rt.TryPlant(slot, cell.x, cell.y);
                if (!direct && rt.Sun == sb) rejectedDirect++;
                rt.BattleCards[lilySlot].CooldownTicks = 0;
                var lily = rt.TryPlant(lilySlot, cell.x, cell.y);
                var planted = lily && rt.TryPlant(slot, cell.x, cell.y);
                if (planted) topOk++;
                GD.Print($"R116 POOL SMOKE plant={seed} cell=({cell.x},{cell.y}) directRejected={!direct} lily={lily} top={planted} sun={rt.Sun}");
            }
            Check("14 old non-grave seeds: direct water planting rejected (14/14)", rejectedDirect == 14, $"rejectedDirect={rejectedDirect}");
            Check("14 old plants plant on LilyPad top in water (all but source-only-ground POTATO_MINE)", topOk == 14, $"topOk={topOk}");
            var mineCell = cells[cellIdx++];
            rt.BattleCards[lilySlot].CooldownTicks = 0;
            rt.BattleCards[mineSlot].CooldownTicks = 0;
            if (rt.TryPlant(lilySlot, mineCell.x, mineCell.y))
            {
                var sm = rt.Sun;
                var mineOnLily = rt.TryPlant(mineSlot, mineCell.x, mineCell.y);
                if (!mineOnLily && rt.Sun == sm) onlyGroundRejected = 1;
                Check("source rule: POTATO_MINE rejected on a LilyPad (only on ground)", onlyGroundRejected == 1, $"cell=({mineCell.x},{mineCell.y})");
            }
            var graveCell = cells[cellIdx++];
            rt.BattleCards[lilySlot].CooldownTicks = 0;
            rt.TryPlant(lilySlot, graveCell.x, graveCell.y);
            var gbSlot = Slot(rt, "GRAVE_BUSTER");
            rt.BattleCards[gbSlot].CooldownTicks = 0;
            var sg = rt.Sun;
            if (!rt.TryPlant(gbSlot, graveCell.x, graveCell.y) && rt.Sun == sg) graveRejected = 1;
            Check("GRAVE_BUSTER rejected without a gravestone (also in pool)", graveRejected == 1);
            Check("plants on water rows total > 25 (top + base)", Snap(rt).Count(s => s.IsPlant && s.IsAlive && s.Row is 2 or 3) > 25,
                $"count={Snap(rt).Count(s => s.IsPlant && s.IsAlive && s.Row is 2 or 3)}");
            await Shot("battle_full_pool_smoke");

            // target order on a fresh stacked cell: zombie target is the top plant before LilyPad
            var anyStack = Snap(rt).Where(s => s.IsPlant && s.IsAlive && s.IsBasePlant && s.Row == 3).Select(s => s.X).FirstOrDefault();
            if (anyStack > 0)
            {
                var topAtStack = Snap(rt).FirstOrDefault(s => s.IsPlant && s.IsAlive && s.Row == 3 && !s.IsBasePlant && MathF.Abs(s.X - anyStack) < 1f);
                Check("smoke cell has base+top at same X", topAtStack.Handle != 0, $"x={F(anyStack)} top={topAtStack.ActorId}");
            }
        }
        catch (Exception ex)
        {
            _failed++;
            GD.PrintErr("R116 POOL EXCEPTION " + ex);
        }
        finally
        {
            try
            {
                if (scene != null && GodotObject.IsInstanceValid(scene)) { scene.QueueFree(); await Frames(3); }
            }
            catch (Exception ex) { GD.PrintErr("R116 POOL cleanup1 " + ex.Message); }
        }

        // =========================================================== scene 2: waves + award
        try
        {
            OS.SetEnvironment("PVZ_PROFILE_PATH", WriteProfile("r116_pool_wave_" + _tag));
            var packed = GD.Load<PackedScene>("res://src/Scenes/LevelScene.tscn") ?? throw new Exception("LevelScene missing");
            waveScene = packed.Instantiate<LevelScene>();
            typeof(LevelScene).GetField("_levelId", Flags)!.SetValue(waveScene, "3-1");
            AddChild(waveScene);
            await Frames(3);
            var rt = Runtime(waveScene);
            var guard = 0;
            while (rt.Phase != LevelPhase.Chooser && rt.Phase != LevelPhase.Battle && guard++ < 100000) rt.Step();
            var picks = new[] { "PEASHOOTER", "SUNFLOWER", "CHERRY_BOMB", "WALL_NUT", "POTATO_MINE", "LILY_PAD" };
            if (rt.Phase == LevelPhase.Chooser) ConfirmThroughScene(waveScene, picks);
            guard = 0;
            while (rt.Phase != LevelPhase.Battle && guard++ < 100000) rt.Step();
            Check("wave scene battle start", rt.Phase == LevelPhase.Battle, $"phase={rt.Phase} btick={rt.BattleTick}");

            var waveSeen = new List<int>();
            var steps = 0;
            var lastWave = rt.WaveIndex;
            while (steps < 160000 && rt.Phase == LevelPhase.Battle && rt.WaveIndex < rt.WaveCount)
            {
                rt.Step(); steps++;
                KillAliveZombies(rt);
                if (rt.WaveIndex != lastWave)
                {
                    lastWave = rt.WaveIndex;
                    waveSeen.Add(lastWave);
                    GD.Print($"R116 POOL WAVE reached={lastWave}/{rt.WaveCount} btick={rt.BattleTick} steps={steps}");
                }
            }
            Check("all 10 waves triggered (waveIndex 10/10)", rt.WaveIndex == 10 && rt.WaveCount == 10 && waveSeen.SequenceEqual(Enumerable.Range(1, 10)),
                $"waveIndex={rt.WaveIndex} count={rt.WaveCount} seen=[{string.Join(",", waveSeen)}] steps={steps} phase={rt.Phase}");
            // let the final flag wave's staged followers enter; do not kill them yet
            // final wave has 8 zombies: first live immediately, 7 staged followers at 20-tick intervals.
            // They spawn at x=825..856 (off the 800-wide board) so keep walking ~8s until visible.
            for (var i = 0; i < 1400 && rt.Phase == LevelPhase.Battle; i++) rt.Step();
            var finalZ = Snap(rt).Where(s => s.IsZombie && s.IsAlive).ToList();
            var ids = finalZ.GroupBy(s => s.ActorId).ToDictionary(g => g.Key, g => g.Count());
            GD.Print($"R116 POOL FINALWAVE actors={string.Join(",", ids.Select(kv => kv.Key + "x" + kv.Value))} btick={rt.BattleTick} " +
                     $"positions={string.Join(";", finalZ.Select(s => $"{s.ActorId}:r{s.Row}:x{F(s.X)}"))}");
            var waterlineClips = 0;
            try
            {
                if (rt.Bridge is ActorSceneBridge ab)
                {
                    var dict = (System.Collections.IDictionary)typeof(ActorSceneBridge).GetField("_actors", Flags)!.GetValue(ab)!;
                    foreach (var value in dict.Values)
                    {
                        if (value is not Actor a) continue;
                        var st = a.State;
                        if (!st.IsZombie || st.Row is not (2 or 3)) continue;
                        var sprite = (ActorSprite)typeof(Actor).GetProperty("Sprite", Flags)!.GetValue(a)!;
                        if (sprite.Body?.ClipBottomLocal != null) waterlineClips++;
                        GD.Print($"R116 POOL WATERLINE zombie={st.ActorId} r={st.Row} x={F(st.X)} bodyClip={sprite.Body?.ClipBottomLocal} worldY={sprite.Body?.GlobalPosition.Y} phase={st.Phase}");
                    }
                }
            }
            catch (Exception ex) { GD.Print("R116 POOL WATERLINE debug " + ex.Message); }
            Check("water-row zombies inside pool range are clipped at the waterline", waterlineClips > 0, $"clips={waterlineClips}");
            Check("final wave includes forced FLAG_ZOMBIE (Z_04) and missing CONEHEAD (Z_02)",
                ids.TryGetValue("Z_04", out var flags) && flags >= 1 && ids.TryGetValue("Z_02", out var cones) && cones >= 1,
                string.Join(",", ids.Select(kv => kv.Key + "x" + kv.Value)));
            await Shot("final_flag_wave");
            guard = 0;
            while (guard++ < 30000 && rt.Phase == LevelPhase.Battle && !Fld<bool>(rt, "_levelAwardActive"))
            {
                rt.Step();
                KillAliveZombies(rt);
            }
            Check("clearing wave 10 spawns SQUASH award drop", rt.Phase == LevelPhase.Battle && Fld<bool>(rt, "_levelAwardActive"),
                $"phase={rt.Phase} active={Fld<bool>(rt, "_levelAwardActive")} guard={guard}");
            guard = 0;
            while (!Fld<bool>(rt, "_levelAwardLanded") && guard++ < 5000 && rt.Phase == LevelPhase.Battle) rt.Step();
            Check("SQUASH award packet landed", Fld<bool>(rt, "_levelAwardLanded") && Fld<string>(rt, "_levelAwardSeedId") == "SQUASH",
                $"landed={Fld<bool>(rt, "_levelAwardLanded")} seed={Fld<string>(rt, "_levelAwardSeedId")}");
            await Shot("award_packet_squash");
            Check("CollectLevelAward starts fade", rt.CollectLevelAward());
            guard = 0;
            while (rt.Phase != LevelPhase.Won && guard++ < 3000) rt.Step();
            Check("Award screen reached (Phase.Won)", rt.Phase == LevelPhase.Won, $"phase={rt.Phase} tick={rt.Tick}");
            for (var i = 0; i < 220; i++) rt.Step();
            await Shot("award_squash");
            // unlock/persist snapshot
            try
            {
                using var doc = JsonDocument.Parse(File.ReadAllText(_profilePath));
                var root = doc.RootElement;
                // UserProfileStore wraps the profile: { Current, Profiles: [ { Level, Unlocks, ... } ] }
                var prof = root.TryGetProperty("Profiles", out var profiles) ? profiles[0] : root;
                var unlocks = prof.GetProperty("Unlocks").EnumerateArray().Select(v => v.GetString() ?? "").ToList();
                var level = prof.GetProperty("Level").GetInt32();
                Check("profile persisted: Level=22 (3-2) and Unlocks contains SQUASH", level == 22 && unlocks.Contains("SQUASH"),
                    $"level={level} hasSquash={unlocks.Contains("SQUASH")} path={_profilePath}");
            }
            catch (Exception ex) { Check("profile persisted SQUASH/Level22", false, ex.Message); }
            // r118: 3-2 was routed in r116 after this probe was written; check the current state.
            Check("3-2 is implemented/routable after Award (30-level state)", LevelSceneRoute.IsImplemented("3-2", GameDataLoader.LoadEmbedded()),
                LevelSceneRoute.GetUnsupportedReason(GameDataLoader.LoadEmbedded().GetLevel(22).Definition, GameDataLoader.LoadEmbedded()) ?? "null");
            GD.Print($"R116 POOL FINALSTATE {Describe(rt)}");
        }
        catch (Exception ex)
        {
            _failed++;
            GD.PrintErr("R116 POOL EXCEPTION wave/award " + ex);
        }
        finally
        {
            Engine.TimeScale = 1.0;
            try
            {
                if (waveScene != null && GodotObject.IsInstanceValid(waveScene)) { waveScene.QueueFree(); await Frames(2); }
                if (scene != null && GodotObject.IsInstanceValid(scene)) { scene.QueueFree(); await Frames(2); }
            }
            catch (Exception ex) { GD.PrintErr("R116 POOL cleanup " + ex.Message); }
            GD.Print($"R116 POOL SUMMARY tag={_tag} pass={_passed} fail={_failed}");
            GetTree().Quit(_failed == 0 ? 0 : 1);
        }
    }
}
