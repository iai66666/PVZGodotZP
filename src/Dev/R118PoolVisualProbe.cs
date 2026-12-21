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
/// r118 pool-visual verification probe (real window, non-headless; Engine.TimeScale=0 and
/// explicit runtime.Step). Covers: composed pool alpha textures and water pixel average,
/// original +/-2px pool plant floating sine, PoolSparkly particle system, Board advice
/// strings/band for both planting directions, PoolCleaner purchase gate (default: ordinary
/// LawnMower on water rows falls into the pool at x>50; purchased: PoolCleaner anims/pos/clip),
/// and the original RowCanHaveZombieType early-wave water-row rule.
/// </summary>
public partial class R118PoolVisualProbe : Node2D
{
    private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;
    private string _outDir = "work/r118-probe";
    private string _tag = "43";
    private int _passed, _failed;
    private static string F(float v) => v.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);

    private void Check(string name, bool ok, string detail = "")
    {
        if (ok) _passed++; else _failed++;
        GD.Print((ok ? "R118 POOL PASS " : "R118 POOL FAIL ") + name + (detail.Length > 0 ? " detail=" + detail : ""));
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

    private string WriteProfile(string name, bool poolCleaner)
    {
        var data = GameDataLoader.LoadEmbedded();
        var unlocks = data.GetLevel(21).Definition.SeedBank.Chooser!.Pool.ToList();
        unlocks.Add("SHOVEL");
        var payload = new Dictionary<string, object?>
        {
            ["Name"] = name, ["Language"] = "zh-Hans", ["Level"] = 21, ["Unlocks"] = unlocks,
            ["AdventureFinished"] = false, ["Purchases"] = 0,
        };
        if (poolCleaner) payload["StorePurchases"] = new Dictionary<string, int> { ["POOL_CLEANER"] = 1 };
        var dir = Path.Combine(_outDir, "profiles");
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, name + ".json");
        File.WriteAllText(path, JsonSerializer.Serialize(payload));
        return path;
    }

    private Image? _lastShot;
    private async Task Shot(string name)
    {
        await Frames(2);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        var image = GetViewport().GetTexture()?.GetImage();
        if (image == null) { Check("capture " + name, false, "no viewport image"); return; }
        _lastShot = image;
        var path = Path.Combine(_outDir, _tag + "_" + name + ".png");
        var err = image.SavePng(path);
        Check("capture " + name, err == Error.Ok && File.Exists(path), $"path={path} size={image.GetWidth()}x{image.GetHeight()}");
    }

    private static T Fld<T>(object o, string name) => (T)o.GetType().GetField(name, Flags)!.GetValue(o)!;
    private static LevelRuntime Runtime(LevelScene s) => Fld<LevelRuntime>(s, "_runtime");
    private static IReadOnlyList<ActorSnapshot> Snap(LevelRuntime rt) => ((IActorCombatBridge)rt.Bridge).SnapshotActors();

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

    private static int KillAliveZombies(LevelRuntime rt)
    {
        if (rt.Bridge is not IActorCombatBridge combat) return 0;
        var n = 0;
        foreach (var s in combat.SnapshotActors())
            if (s.IsZombie && s.IsAlive && combat.KillActorWithLoot(s.Handle)) n++;
        return n;
    }

    private async Task<(LevelScene Scene, LevelRuntime Runtime)> OpenBattle(string profileName, bool poolCleaner, string[] picks)
    {
        OS.SetEnvironment("PVZ_PROFILE_PATH", WriteProfile(profileName, poolCleaner));
        var packed = GD.Load<PackedScene>("res://src/Scenes/LevelScene.tscn") ?? throw new Exception("LevelScene missing");
        var scene = packed.Instantiate<LevelScene>();
        typeof(LevelScene).GetField("_levelId", Flags)!.SetValue(scene, "3-1");
        AddChild(scene);
        await Frames(3);
        var rt = Runtime(scene);
        var guard = 0;
        // r134 test-harness compatibility: r132 added the Dave intro/dialogue/upsell flow to 3-1..3-5.
        // It freezes the timeline in Intro waiting for input, so this probe got stuck at phase=Intro.
        // Probe-only skip (same pattern as R122ApproxFollowupProbe): when a Step made no progress in
        // the same phase, consume the pending Dave dialogue/upsell locally and keep pumping. No
        // assertion about the pool visuals was changed.
        while (rt.Phase != LevelPhase.Chooser && rt.Phase != LevelPhase.Battle && guard++ < 100000)
        {
            var beforeTick = rt.TimelineTick;
            var beforePhase = rt.Phase;
            rt.Step();
            if (rt.TimelineTick == beforeTick && rt.Phase == beforePhase && rt.Phase != LevelPhase.Chooser && rt.Phase != LevelPhase.Battle)
                rt.DevSkipDaveToIdle();
        }
        if (rt.Phase == LevelPhase.Chooser) ConfirmThroughScene(scene, picks);
        guard = 0;
        while (rt.Phase != LevelPhase.Battle && guard++ < 100000)
        {
            var beforeTick = rt.TimelineTick;
            var beforePhase = rt.Phase;
            rt.Step();
            if (rt.TimelineTick == beforeTick && rt.Phase == beforePhase && rt.Phase != LevelPhase.Chooser && rt.Phase != LevelPhase.Battle)
                rt.DevSkipDaveToIdle();
        }
        return (scene, rt);
    }

    private static Actor? FindActor(LevelRuntime rt, string actorId, int row, float x, bool basePlant)
    {
        if (rt.Bridge is not ActorSceneBridge bridge) return null;
        var dict = (System.Collections.IDictionary)typeof(ActorSceneBridge).GetField("_actors", Flags)!.GetValue(bridge)!;
        foreach (var value in dict.Values)
        {
            if (value is Actor a && a.State.IsAlive && a.State.ActorId.Value == actorId && a.State.Row == row &&
                MathF.Abs(a.State.X - x) < 30f && (a.State.Definition.Placement?.IsAquaticBase == true) == basePlant) return a;
        }
        return null;
    }

    private async Task RunAsync()
    {
        LevelScene? scene = null;
        var picks = new[] { "PEASHOOTER", "SUNFLOWER", "CHERRY_BOMB", "WALL_NUT", "POTATO_MINE", "LILY_PAD" };
        try
        {
            Directory.CreateDirectory(_outDir);
            Engine.TimeScale = 0.0;
            GetTree().Paused = false;

            // ===================================================== A: default profile, NO PoolCleaner
            (scene, var rt) = await OpenBattle("r118_visual_a_" + _tag, false, picks);
            Check("A 3-1 battle reached", rt.Phase == LevelPhase.Battle, $"phase={rt.Phase} btick={rt.BattleTick}");
            Check("A default profile owns no POOL_CLEANER", !rt.PoolCleanerOwned && !rt.MowerIsPoolCleaner(2) && !rt.MowerIsPoolCleaner(3));
            var guard = 0;
            while (guard++ < 8000 && Enumerable.Range(0, 6).Any(r => rt.MowerPhaseFor(r) != MowerPhase.Idle)) rt.Step();
            Check("A all 6 rows use ordinary LawnMower (no PoolCleaner before purchase)",
                Enumerable.Range(0, 6).All(r => !rt.MowerIsPoolCleaner(r) && rt.MowerPhaseFor(r) == MowerPhase.Idle),
                string.Join(",", Enumerable.Range(0, 6).Select(r => $"{r}:{rt.MowerPhaseFor(r)}/pc={rt.MowerIsPoolCleaner(r)}")));
            var mowerNodes = Fld<Dictionary<int, ReanimPlayer>>(scene, "_mowerNodes");
            Check("A 6 mower nodes all LawnMower anim_normal scale .85",
                mowerNodes.Count == 6 && Enumerable.Range(0, 6).All(r => mowerNodes[r].CurrentAnimation?.Name == "anim_normal" && Math.Abs(mowerNodes[r].Scale.X - 0.85f) < 0.001f));
            await Shot("a_battle_no_poolcleaner");
            // water pixel average from the real frame: original measured (78.4,220.2,244.8) at 800x600.
            var shot = _lastShot!;
            double sr = 0, sg = 0, sb = 0; var n = 0;
            var w = shot.GetWidth(); var h = shot.GetHeight();
            var sx = w / 800f; var sy = h / 600f;
            for (var yy = 300; yy < 420; yy += 14)
                for (var xx = 60; xx < 720; xx += 14)
                {
                    var c = shot.GetPixel((int)(xx * sx), (int)(yy * sy));
                    sr += c.R8; sg += c.G8; sb += c.B8; n++;
                }
            var avgR = sr / n; var avgG = sg / n; var avgB = sb / n;
            Check("A pool water pixel average matches original (not the flat-blue r116 look)",
                avgG > 200 && avgR > 45 && avgR < 150 && avgB > 225,
                $"avg=({avgR:F1},{avgG:F1},{avgB:F1}) original=(78.4,220.2,244.8) r116=(19,178,248)");
            Check("A pool water effect ready/drawing 150 caustic triangles",
                Fld<PoolWaterEffect>(scene, "_poolWaterEffect").Ready && Fld<PoolWaterEffect>(scene, "_poolWaterEffect").LastDrawnTriangles == 150);
            Check("A PoolSparkly system spawned at source position",
                rt.PoolSparklySpawns > 0 && rt.PoolSparklyParticles.Count > 0,
                $"spawns={rt.PoolSparklySpawns} live={rt.PoolSparklyParticles.Count} center=({F(rt.PoolSparklyParticles[0].CenterX)},{F(rt.PoolSparklyParticles[0].CenterY)})");
            Check("A PoolSparkly layer exists", Fld<ParticleStateLayer>(scene, "_poolSparklyLayer") != null);

            // ---- floating +/-2px sine (LilyPad and the top plant)
            SetFld(rt, "_battleSun", 5000);
            var lilySlot = Slot(rt, "LILY_PAD");
            var peaSlot = Slot(rt, "PEASHOOTER");
            var mineSlot = Slot(rt, "POTATO_MINE");
            var lilyX = BoardGeometry.GridToPixelX(2);
            Check("A LILY_PAD planted on (2,2)", rt.TryPlant(lilySlot, 2, 2));
            var lilyActor = FindActor(rt, "P_17", 2, lilyX, true);
            Check("A LilyPad actor found", lilyActor != null);
            var baseFloats = new List<float>();
            var baseYs = new List<float>();
            for (var i = 0; i < 100; i++)
            {
                rt.Step();
                await Frames(1);
                var sp = lilyActor!.Sprite!;
                var tick = rt.BattleTick;
                var expected = MathF.Sin(2 * MathF.PI + 2 * 0.25f * MathF.PI + (tick % 200) * (2f * MathF.PI / 200f)) * 2f;
                if (i == 0 || i == 75) Check($"A LilyPad floating sine matches PlantDrawHeightOffset at tick {tick}", MathF.Abs(sp.FloatingOffsetY - expected) < 0.01f, $"float={F(sp.FloatingOffsetY)} expected={F(expected)}");
                baseFloats.Add(sp.FloatingOffsetY);
                baseYs.Add(sp.Position.Y);
            }
            Check("A LilyPad floating offset actually animates (+-2px sine over time)", baseFloats.Max() - baseFloats.Min() > 2.5f, $"min={F(baseFloats.Min())} max={F(baseFloats.Max())}");
            Check("A top plant on LilyPad planted", rt.TryPlant(peaSlot, 2, 2));
            var topActor = FindActor(rt, "P_01", 2, lilyX, false);
            await Frames(1);
            Check("A top plant shares the same cell floating sine", topActor != null && MathF.Abs(topActor.Sprite!.FloatingOffsetY - lilyActor!.Sprite!.FloatingOffsetY) < 0.01f,
                $"top={F(topActor?.Sprite?.FloatingOffsetY ?? 0)} lily={F(lilyActor!.Sprite!.FloatingOffsetY)}");

            // ---- LilyPad blink clip (anim_blink 3 frames @ 15fps; generic Plant::DoBlink)
            var blinkSeen = false; var blinkOverlay = false;
            var blinkCountdownBefore = lilyActor!.State.PlantBlink?.Countdown ?? -999;
            for (var i = 0; i < 1600 && !blinkSeen; i++)
            {
                rt.Step();
                if (lilyActor!.State.PlantBlink is { Active: true })
                {
                    blinkSeen = true;
                    blinkOverlay = (lilyActor as PlantActor)?.BlinkLayer != null &&
                        lilyActor.State.PlantBlink.ActiveAnimation == "anim_blink";
                }
            }
            Check("A LilyPad blink clip (anim_blink, generic Plant::DoBlink) fires with an active overlay", blinkSeen && blinkOverlay,
                $"active={lilyActor!.State.PlantBlink?.CompletedBlinks} started={lilyActor.State.PlantBlink?.StartedBlinks} before={blinkCountdownBefore} after={lilyActor.State.PlantBlink?.Countdown} asleep={lilyActor.State.Sleeping} ai={lilyActor.State.AiEnabled} overlay={blinkOverlay}");

            // ---- planting advice strings (Board::DisplayAdvice keys)
            rt.CancelBattleSelection();
            Check("A select SUNFLOWER", rt.SelectBattleCard(Slot(rt, "SUNFLOWER")));
            Check("A plain plant on water advice == ADVICE_PLANT_NOT_ON_WATER", rt.PlantingAdviceKeyForSelected(4, 3) == "ADVICE_PLANT_NOT_ON_WATER", $"key={rt.PlantingAdviceKeyForSelected(4, 3)}");
            Check("A advice only for failed water terrain: occupied cell gives no advice", rt.PlantingAdviceKeyForSelected(2, 2) == string.Empty);
            rt.ShowBoardAdvice(rt.PlantingAdviceKeyForSelected(4, 3));
            Check("A board advice active 500 ticks", rt.BoardAdviceKey == "ADVICE_PLANT_NOT_ON_WATER" && rt.BoardAdviceTicksRemaining == 500);
            var loc = Fld<LevelLocalization>(scene, "_loc");
            Check("A localized CN water advice is the original game string", loc.Text("ADVICE_PLANT_NOT_ON_WATER", "") == "请先种睡莲", loc.Text("ADVICE_PLANT_NOT_ON_WATER", ""));
            await Shot("a_advice_plant_not_on_water");
            rt.Step();
            Check("A advice countdown decrements per 100Hz tick", rt.BoardAdviceTicksRemaining == 499);
            rt.CancelBattleSelection();
            SetFld(rt, "_selectedCard", lilySlot);
            Check("A LilyPad on land advice == ADVICE_LILYPAD_ON_WATER", rt.PlantingAdviceKeyForSelected(1, 0) == "ADVICE_LILYPAD_ON_WATER", $"key={rt.PlantingAdviceKeyForSelected(1, 0)}");
            rt.ShowBoardAdvice("ADVICE_LILYPAD_ON_WATER");
            await Shot("a_advice_lilypad_on_water");
            rt.CancelBattleSelection();
            SetFld(rt, "_selectedCard", mineSlot);
            Check("A PotatoMine on LilyPad advice == ADVICE_POTATO_MINE_ON_LILY", rt.PlantingAdviceKeyForSelected(2, 2) == "ADVICE_POTATO_MINE_ON_LILY", $"key={rt.PlantingAdviceKeyForSelected(2, 2)}");
            rt.CancelBattleSelection();

            // ---- default (unpurchased) water-row lawn mower falls into the pool at x>50 and dies
            var mowerX2 = rt.MowerX(2);
            var spawnOk = rt.SpawnZombieAtForTest("Z_01", mowerX2 - 10f, 2);
            guard = 0;
            while (rt.MowerPhaseFor(2) != MowerPhase.Running && guard++ < 200) rt.Step();
            Check("A row2 ordinary mower triggers on overlap", spawnOk && rt.MowerPhaseFor(2) == MowerPhase.Running, $"phase={rt.MowerPhaseFor(2)} x={F(rt.MowerX(2))}");
            var sawFall = false; var maxX = -999f;
            for (var i = 0; i < 300 && rt.MowerPhaseFor(2) == MowerPhase.Running; i++) { rt.Step(); maxX = MathF.Max(maxX, rt.MowerX(2)); if (rt.MowerPhaseFor(2) == MowerPhase.Finished) sawFall = true; }
            Check("A unpurchased water-row mower falls into the pool at x>50 (source LawnMower::Update)",
                sawFall && rt.MowerPhaseFor(2) == MowerPhase.Finished && maxX <= 55f && rt.MowerKills(2) >= 1,
                $"phase={rt.MowerPhaseFor(2)} x={F(rt.MowerX(2))} maxX={F(maxX)} kills={rt.MowerKills(2)}");
            var afterFall = rt.SpawnZombieAtForTest("Z_01", 300f, 2);
            for (var i = 0; i < 40; i++) rt.Step();
            Check("A after the land mower sinks, row 2 zombies are no longer cleared",
                afterFall && Snap(rt).Any(s => s.IsZombie && s.IsAlive && s.Row == 2 && s.X >= 290f && s.X <= 330f),
                $"x={F(Snap(rt).FirstOrDefault(s => s.IsZombie && s.IsAlive && s.Row == 2).X)}");
            await Shot("a_after_land_mower_fell");
        }
        catch (Exception ex)
        {
            _failed++;
            GD.PrintErr("R118 POOL EXCEPTION A " + ex);
        }
        finally
        {
            try { if (scene != null && GodotObject.IsInstanceValid(scene)) { scene.QueueFree(); await Frames(3); } }
            catch (Exception ex) { GD.PrintErr("R118 POOL cleanupA " + ex.Message); }
        }

        // ===================================================== B: PoolCleaner purchased
        try
        {
            (scene, var rt) = await OpenBattle("r118_visual_b_" + _tag, true, picks);
            Check("B purchased profile: PoolCleanerOwned true", rt.PoolCleanerOwned);
            Check("B rows 2,3 are PoolCleaner; rows 0,1,4,5 LawnMower",
                rt.MowerIsPoolCleaner(2) && rt.MowerIsPoolCleaner(3) && !rt.MowerIsPoolCleaner(0) && !rt.MowerIsPoolCleaner(1) && !rt.MowerIsPoolCleaner(4) && !rt.MowerIsPoolCleaner(5));
            var guard = 0;
            while (guard++ < 8000 && Enumerable.Range(0, 6).Any(r => rt.MowerPhaseFor(r) != MowerPhase.Idle)) rt.Step();
            await Frames(2);
            var nodes = Fld<Dictionary<int, ReanimPlayer>>(scene, "_mowerNodes");
            Check("B purchased: rows 2,3 nodes PoolCleaner anim_land scale .8; row0 LawnMower .85",
                nodes[2].CurrentAnimation?.Name == "anim_land" && nodes[3].CurrentAnimation?.Name == "anim_land" &&
                nodes[0].CurrentAnimation?.Name == "anim_normal" && Math.Abs(nodes[2].Scale.X - 0.8f) < 0.001f && Math.Abs(nodes[0].Scale.X - 0.85f) < 0.001f,
                $"anims=[{string.Join(",", Enumerable.Range(0, 6).Select(r => nodes[r].CurrentAnimation?.Name))}]");
            // Original LawnMower::Draw LAWNMOWER_POOL idle anchor (cached mower frame): mPosX-4, mPosY+11.
            var row2Y = BoardGeometry.GridToPixelY(0, 2, TerrainKind.Pool);
            var expX = rt.MowerX(2) - 4f; var expY = row2Y + 23f + 11f;
            var cam = (float)typeof(LevelScene).GetProperty("StageCameraX", Flags)!.GetValue(scene)!;
            Check("B PoolCleaner idle anchor == mPosX-4, mPosY+11 (cached mower frame anchor)",
                MathF.Abs(nodes[2].Position.X - (expX - cam)) < 0.01f && MathF.Abs(nodes[2].Position.Y - expY) < 0.01f,
                $"pos=({F(nodes[2].Position.X)},{F(nodes[2].Position.Y)}) exp=({F(expX - cam)},{F(expY)}) moweX={F(rt.MowerX(2))} rowY={row2Y}");
            await Shot("b_pool_cleaner_idle");

            var spawnOk = rt.SpawnZombieAtForTest("Z_01", rt.MowerX(2) - 10f, 2);
            guard = 0;
            while (rt.MowerPhaseFor(2) != MowerPhase.Running && guard++ < 200) rt.Step();
            Check("B PoolCleaner triggers", spawnOk && rt.MowerPhaseFor(2) == MowerPhase.Running);
            var sawClip = false; var clipAtDown = 0f; var sawInPool = false; string clipAni = "";
            for (var i = 0; i < 400 && rt.MowerPhaseFor(2) == MowerPhase.Running; i++)
            {
                rt.Step();
                await Frames(1);
                if (rt.MowerPoolHeight(2) is PoolMowerHeight.DownToPool or PoolMowerHeight.UpToLand && nodes[2].ClipBottomLocal is { } clip)
                {
                    sawClip = true; clipAtDown = clip;
                    if (clipAni.Length == 0) clipAni = nodes[2].CurrentAnimation?.Name ?? "";
                }
                if (rt.MowerPoolHeight(2) == PoolMowerHeight.InPool && rt.MowerAnimation(2) == "anim_water")
                {
                    sawInPool = true;
                    if (nodes[2].ClipBottomLocal != null) { _failed++; GD.PrintErr("R118 POOL FAIL B clip still active in pool"); }
                    break;
                }
            }
            Check("B PoolCleaner DownToPool uses original clip line (82+altitude local => 80+1.25*altitude in scaled node)",
                sawClip && clipAtDown > 0f && clipAtDown < 80f, $"clip={F(clipAtDown)} anim={clipAni}");
            Check("B PoolCleaner reaches InPool + anim_water and clip cleared", sawInPool, $"height={rt.MowerPoolHeight(2)} anim={rt.MowerAnimation(2)}");
            await Shot("b_pool_cleaner_in_pool");
            for (var i = 0; i < 4000 && rt.MowerPhaseFor(2) == MowerPhase.Running; i++) rt.Step();
            Check("B PoolCleaner crosses the pool and finishes", rt.MowerPhaseFor(2) == MowerPhase.Finished && rt.MowerKills(2) >= 1,
                $"phase={rt.MowerPhaseFor(2)} kills={rt.MowerKills(2)} x={F(rt.MowerX(2))}");
        }
        catch (Exception ex)
        {
            _failed++;
            GD.PrintErr("R118 POOL EXCEPTION B " + ex);
        }
        finally
        {
            try { if (scene != null && GodotObject.IsInstanceValid(scene)) { scene.QueueFree(); await Frames(3); } }
            catch (Exception ex) { GD.PrintErr("R118 POOL cleanupB " + ex.Message); }
        }

        // ===================================================== C: RowCanHaveZombieType + early waves
        try
        {
            (scene, var rt) = await OpenBattle("r118_visual_c_" + _tag, false, picks);
            var data = GameDataLoader.LoadEmbedded();
            var rowMethod = typeof(LevelRuntime).GetMethod("RowCanHaveZombieType", Flags)!;
            bool RowOk(string id, int row, int wave)
            {
                if (!rt.Bridge.TryGetActorDefinition(id, out var def)) { _failed++; GD.PrintErr("no def " + id); return false; }
                return (bool)rowMethod.Invoke(rt, new object[] { def, row, wave })!;
            }
            Check("C normal Z_01: water rows forbidden in waves 0..4", !RowOk("Z_01", 2, 0) && !RowOk("Z_01", 2, 4) && !RowOk("Z_01", 3, 3) && RowOk("Z_01", 0, 0));
            Check("C normal Z_01: water rows allowed from wave index 5 (wave 6)", RowOk("Z_01", 2, 5) && RowOk("Z_01", 3, 5));
            Check("C SNORKEL pool-only: water rows allowed in wave 0, land rows never", RowOk("Z_12", 2, 0) && RowOk("Z_12", 3, 0) && !RowOk("Z_12", 0, 0));
            Check("C FOOTBALL (not ZombieTypeCanGoInPool): water rows never allowed", !RowOk("Z_08", 2, 10) && !RowOk("Z_08", 3, 20) && RowOk("Z_08", 0, 10));
            Check("C BOBSLED without ice: all rows refused", !RowOk("Z_14", 0, 10) && !RowOk("Z_14", 2, 10));

            var waveRows = new Dictionary<int, List<int>>();
            var lastWave = rt.WaveIndex; var steps = 0;
            while (steps < 140000 && rt.Phase == LevelPhase.Battle && rt.WaveIndex < rt.WaveCount)
            {
                rt.Step(); steps++;
                if (rt.WaveIndex != lastWave)
                {
                    lastWave = rt.WaveIndex;
                    waveRows[lastWave] = Snap(rt).Where(s => s.IsZombie && s.IsAlive).Select(s => s.Row).ToList();
                }
                KillAliveZombies(rt);
            }
            var earlyOk = true;
            for (var wave = 1; wave <= 5; wave++)
                if (waveRows.TryGetValue(wave, out var rows) && rows.Any(r => r == 2 || r == 3)) earlyOk = false;
            GD.Print("R118 POOL WAVE ROWS " + string.Join(" ", waveRows.OrderBy(kv => kv.Key).Select(kv => $"w{kv.Key}=[{string.Join(",", kv.Value)}]")));
            Check("C real 3-1 waves 1..5 never spawn an ordinary zombie on water rows (original aCurrentWave<5 rule)",
                earlyOk && waveRows.Keys.Count >= 5 && Enumerable.Range(1, 5).All(waveRows.ContainsKey));
            Check("C all 10 waves still triggered", rt.WaveIndex == 10 && rt.WaveCount == 10, $"waveIndex={rt.WaveIndex} steps={steps}");
            // NOTE: after the original RowCanHaveZombieType unlock at wave index 5 the 1.0.0.1051
            // smooth weights of the two water rows are still low for this seed (they never got
            // the ineligible-early positive-weight counter increments), so this seed can legally
            // finish all ten waves without a water-row ordinary zombie. Row eligibility itself is
            // already asserted above via the real RowCanHaveZombieType method.
        }
        catch (Exception ex)
        {
            _failed++;
            GD.PrintErr("R118 POOL EXCEPTION C " + ex);
        }
        finally
        {
            try { if (scene != null && GodotObject.IsInstanceValid(scene)) { scene.QueueFree(); await Frames(2); } }
            catch (Exception ex) { GD.PrintErr("R118 POOL cleanupC " + ex.Message); }
        }

        GD.Print($"R118 POOL SUMMARY tag={_tag} pass={_passed} fail={_failed}");
        await Frames(2);
        GetTree().Quit(_failed == 0 ? 0 : 1);
    }

    private static void SetFld(object o, string name, object value) => o.GetType().GetField(name, Flags)!.SetValue(o, value);
}
