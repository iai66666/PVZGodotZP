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
/// r116 3-6 independent real-window probe (non-headless, fixed seed 20261213, Engine.TimeScale=0
/// with explicit LevelRuntime.Step through the real LevelScene/ActorSceneBridge/Actor pipeline).
///   A. 3-6 v3 chooser21 (JALAPENO last), battle reachable, 20 waves/1800 flag [9,19].
///   B. P_21 JALAPENO: fuse countdown 100 + anim_explode, detonation whole-row Burn (same-row
///      Z_01/Z_02 die, neighbours untouched), Fwoosh flame row, mIceTimer row=20, ShakeBoard
///      (3,-4), no flash, cues reverse_explosion/jalapeno/juicy.
///   C. Z_13 ZAMBONI: spawn, speed curve, ice trail, squish WALL_NUT, damage stages + hit cue,
///      low-health/death explosion particle, ice left on row (CanAddBobSled).
///   D. Z_14 BOBSLED: leader + 3 followers, slide 500 -> boarding -> helm 300 crash -> 4 walkers.
///   E. 20 real waves with seed 20261213: composed list honoured; ice gate / 4xZ_01 fallback;
///      w10/w19 forced+missing; w19 BOBSLED; rows land-only; then SPIKEWEED award, Level 27,
///      3-7 pending.
///   F. 3-1..3-5 routed pool regressions (chooser + battle reach + one key regression each).
/// </summary>
public partial class R116World3VehiclesProbe : Node2D
{
    private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;
    private string _outDir = "work/r116-vehicles-probe";
    private string _tag = "r116_36";
    private uint _seed = 20261213u;
    private int _passed, _failed;
    private static string F(float v) => v.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);

    private void Check(string name, bool ok, string detail = "")
    {
        if (ok) _passed++; else _failed++;
        GD.Print((ok ? "R116 VEHICLE PASS " : "R116 VEHICLE FAIL ") + name + (detail.Length > 0 ? " detail=" + detail : ""));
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

    private static readonly string[] Pool36 =
    {
        "PEASHOOTER", "SUNFLOWER", "CHERRY_BOMB", "WALL_NUT", "POTATO_MINE", "SNOW_PEA", "CHOMPER", "REPEATER",
        "PUFF_SHROOM", "SUN_SHROOM", "FUME_SHROOM", "GRAVE_BUSTER", "HYPNO_SHROOM", "SCAREDY_SHROOM", "ICE_SHROOM",
        "DOOM_SHROOM", "LILY_PAD", "SQUASH", "THREEPEATER", "TANGLE_KELP", "JALAPENO",
    };
    private static readonly string[] Picks36 = { "PEASHOOTER", "SUNFLOWER", "CHERRY_BOMB", "WALL_NUT", "JALAPENO", "LILY_PAD" };
    private async Task RunAsync()
    {
        LevelScene? scene = null, waveScene = null, pendingScene = null;
        LevelScene? reg31 = null, reg32 = null, reg33 = null, reg34 = null, reg35 = null;
        try
        {
            Directory.CreateDirectory(_outDir);
            Engine.TimeScale = 0.0;
            GetTree().Paused = false;
            var data = GameDataLoader.LoadEmbedded();
            var cat = ActorCatalog.LoadEmbedded();
            Check("fixed seed is 20261213", _seed == 20261213u, "seed=" + _seed);
            var c36 = data.GetLevel(26).Definition;
            Check("3-6 data: schemaVersion 3, capabilities.levelScene, pool rows 6, playableRows 0..5",
                c36.SchemaVersion == 3 && c36.Capabilities?.LevelScene == true && c36.Terrain.Kind == "pool" &&
                c36.Terrain.Rows == 6 && c36.Terrain.PlayableRows.Count == 6,
                "schema=" + c36.SchemaVersion + " cap=" + c36.Capabilities?.LevelScene + " terrain=" + c36.Terrain.Kind);
            Check("3-6 chooser pool 21 ending JALAPENO, allowedZombies [ZOMBIE,CONEHEAD,ZOMBONI,BOBSLED], next 3-7, reward SPIKEWEED",
                c36.SeedBank.Chooser!.Pool.Count == 21 && c36.SeedBank.Chooser.Pool[^1] == "JALAPENO" &&
                c36.SeedBank.Chooser.Pool.SequenceEqual(Pool36) &&
                c36.AllowedZombies.SequenceEqual(new[] { "ZOMBIE", "CONEHEAD_ZOMBIE", "ZOMBONI", "ZOMBIE_BOBSLED_TEAM" }) &&
                c36.NextLevel == "3-7" && c36.Reward!.Seeds.SequenceEqual(new[] { "SPIKEWEED" }),
                "pool=" + c36.SeedBank.Chooser.Pool.Count + " last=" + c36.SeedBank.Chooser.Pool[^1] + " next=" + c36.NextLevel);
            Check("P_21 JALAPENO and Z_13 ZOMBONI and Z_14 BOBSLED implemented; P_22 SPIKEWEED still dataOnly",
                cat.Get("P_21").Status == ActorImplementationStatus.Implemented &&
                cat.Get("Z_13").Status == ActorImplementationStatus.Implemented &&
                cat.Get("Z_14").Status == ActorImplementationStatus.Implemented &&
                cat.Get("P_22").Status == ActorImplementationStatus.DataOnly,
                "P21=" + cat.Get("P_21").Status + " Z13=" + cat.Get("Z_13").Status + " Z14=" + cat.Get("Z_14").Status);
            Check("route 26 implemented; 3-7 pending with schemaVersion 2 reason",
                LevelSceneRoute.IsImplemented("3-6", data) && !LevelSceneRoute.IsImplemented(data.GetLevel(27).Definition, data) &&
                (LevelSceneRoute.GetUnsupportedReason(data.GetLevel(27).Definition, data) ?? "").Contains("schemaVersion 2"),
                LevelSceneRoute.GetUnsupportedReason(data.GetLevel(27).Definition, data) ?? "null");

            var compRng = new Mt19937(_seed);
            var plan36 = LevelInterpreter.Interpret(c36, data);
            var composed = WaveBudgetComposer.Compose(plan36.Waves.Points!, data.Zombies.ToDictionary(z => z.TypeIndex), compRng);
            string ActorOfType(int ti) => cat.TryGetByLegacyId(data.GetZombie(ti).Id, out var ad) ? ad.Id : "?" + ti;
            var expectedByIds = composed.Select(w => w.Select(ActorOfType).ToList()).ToList();
            GD.Print("R116 VEHICLE COMPOSED " + string.Join(" | ", expectedByIds.Select(w => string.Join(",", w))));
            Check("composed 20 waves for seed 20261213; wave sizes recorded",
                expectedByIds.Count == 20 && expectedByIds[10].SequenceEqual(new[] { "Z_13" }),
                "w10=[" + string.Join(",", expectedByIds[10]) + "] w19n=" + expectedByIds[19].Count);

            // ==================================================== A. chooser21 + battle reach
            OS.SetEnvironment("PVZ_PROFILE_PATH", WriteProfile("r116_vehicle_a_" + _tag, 26, Pool36));
            (scene, var rt) = await BootAsync("3-6");
            var guard = 0;
            while (rt.Phase != LevelPhase.Chooser && rt.Phase != LevelPhase.Battle && guard++ < 100000) rt.Step();
            Check("3-6 real chooser: phase Chooser, 21 pool cards, JALAPENO card present (last), SPIKEWEED absent",
                rt.Phase == LevelPhase.Chooser && rt.ChooserPoolSeedIds.Count == 21 &&
                rt.ChooserPoolSeedIds[^1] == "JALAPENO" && rt.ChooserPoolSeedIds.Contains("JALAPENO") &&
                !rt.ChooserPoolSeedIds.Contains("SPIKEWEED"),
                "phase=" + rt.Phase + " n=" + rt.ChooserPoolSeedIds.Count + " last=" + (rt.ChooserPoolSeedIds.Count > 0 ? rt.ChooserPoolSeedIds[^1] : "-"));
            await Shot("chooser_21_jalapeno");
            await ConfirmChooserAndBattle(scene, rt, Picks36);
            Check("3-6 reaches real Battle: 6 battle cards incl JALAPENO, WaveCount 20, firstCountdown 1800, flags 9/19",
                rt.Phase == LevelPhase.Battle && rt.BattleCards.Count == 6 && Slot(rt, "JALAPENO") >= 0 &&
                rt.WaveCount == 20 && rt.WaveCountdownStart == 1800 &&
                plan36.Waves.Points!.FlagWaveIndices.SequenceEqual(new[] { 9, 19 }),
                Describe(rt) + " cards=" + rt.BattleCards.Count);
            FreezeWaves(rt);
            SetFld(rt, "_battleSun", 9999);
            await Shot("battle_36_start");
            // ==================================================== B. P_21 JALAPENO whole-row fuse
            var jSlot = Slot(rt, "JALAPENO");
            rt.Audio.CueLog.Clear();
            rt.ExtendIceTrail(1, 430f);
            rt.SetIceTimer(1, 3000);
            var (jRowA, jStateA) = SpawnAt(scene, rt, "Z_01", 520f, 1);
            var (jRowB, jStateB) = SpawnAt(scene, rt, "Z_02", 640f, 1);
            var (jRow0, jState0) = SpawnAt(scene, rt, "Z_01", 520f, 0);
            var (jRow2, jState2) = SpawnAt(scene, rt, "Z_01", 520f, 2);
            Check("JALAPENO setup: row1 Z_01+Z_02 + row0/row2 neighbours spawned",
                jRowA != 0 && jRowB != 0 && jRow0 != 0 && jRow2 != 0,
                "row1=[" + jRowA + "," + jRowB + "] row0=" + jRow0 + " row2=" + jRow2);
            jStateB!.ChilledTicks = 400;
            var plantedJ = rt.TryPlant(jSlot, 2, 1);
            var jSnap = Snap(rt).FirstOrDefault(s => s.IsPlant && s.IsAlive && s.ActorId == "P_21");
            Check("JALAPENO planted (125 sun) at col2 row1: StateTimer=100, cue reverse_explosion, sun 9999-125=9874",
                plantedJ && jSnap.Handle != 0 && jSnap.Row == 1 && Math.Abs(jSnap.X - 200f) < 0.01f &&
                StateOf(rt, jSnap.Handle)?.StateTimer == 100 && rt.Audio.CueLog.Contains("reverse_explosion") && rt.Sun == 9874,
                "planted=" + plantedJ + " timer=" + StateOf(rt, jSnap.Handle)?.StateTimer + " cues=[" + string.Join(",", rt.Audio.CueLog) + "] sun=" + rt.Sun);
            await Frames(2);
            var jNode = ActorNode(scene, jSnap.Handle) as PlantActor;
            Check("JALAPENO fuse body switches to anim_explode immediately (PLAY_ONCE_AND_HOLD)",
                jNode?.Sprite?.Body?.CurrentAnimation?.Name == "anim_explode",
                "anim=" + (jNode?.Sprite?.Body?.CurrentAnimation?.Name ?? "?"));
            await Shot("battle_36_jalapeno_fuse_anim_explode");
            rt.Audio.CueLog.Clear();
            var jState = StateOf(rt, jSnap.Handle);
            guard = 0;
            while (jState != null && jState.IsAlive && guard++ < 300) rt.Step();
            Check("JALAPENO fuse lasts exactly 100 100Hz ticks; the plant is removed on the same tick (Die())",
                guard == 100 && jState != null && !jState.IsAlive && jState.RemoveRequested,
                "steps=" + guard + " alive=" + (jState?.IsAlive) + " removed=" + (jState?.RemoveRequested));
            Check("JALAPENO detonation cues: jalapeno + juicy (no cherrybomb)",
                rt.Audio.CueLog.Contains("jalapeno") && rt.Audio.CueLog.Contains("juicy") && !rt.Audio.CueLog.Contains("cherrybomb"),
                "cues=[" + string.Join(",", rt.Audio.CueLog) + "]");
            Check("BurnRow(127) same row only: row1 Z_01 and Z_02 dead (AshDeathStarted), row0/row2 neighbours alive",
                !jStateA!.IsAlive && jStateA.AshDeathStarted && !jStateB.IsAlive && jStateB.AshDeathStarted &&
                jState0!.IsAlive && jState2!.IsAlive && !jState0.AshDeathStarted && !jState2.AshDeathStarted,
                "row1a=" + jStateA.IsAlive + "/ash=" + jStateA.AshDeathStarted + " row1b=" + jStateB.IsAlive + "/ash=" + jStateB.AshDeathStarted +
                " row0=" + jState0.IsAlive + " row2=" + jState2.IsAlive);
            Check("RemoveColdEffects before ApplyBurn: chilled row1 zombie's ChilledTicks == 0", jStateB.ChilledTicks == 0, "chilled=" + jStateB.ChilledTicks);
            Check("JALAPENO DoSpecial sets mIceTimer[row1] = 20; the same tick's AdvanceIce decrements it to 19 (was 3000)", rt.IceTimer(1) == 19, "iceTimer=" + rt.IceTimer(1));
            Check("ShakeBoard(3,-4) for 12 ticks (ScreenShakeSerial++); no fullscreen explosion flash (ScreenFlashCount 0)",
                rt.ScreenShakeSerial > 0 && rt.ScreenShakeDurationTicks == 12 && rt.ScreenShakeAmountX == 3 &&
                rt.ScreenShakeAmountY == -4 && rt.ScreenShakeCounter > 0 && rt.ScreenFlashCount == 0,
                "serial=" + rt.ScreenShakeSerial + " dur=" + rt.ScreenShakeDurationTicks + " x=" + rt.ScreenShakeAmountX +
                " y=" + rt.ScreenShakeAmountY + " counter=" + rt.ScreenShakeCounter + " flash=" + rt.ScreenFlashCount);
            var fwState = rt.FwooshStates.LastOrDefault(f => f.Row == 1);
            Check("Board::DoFwoosh runtime state: row1, 12 flames at x=10..760, remaining countdown < 100",
                fwState != null && fwState.Flames.Length == 12 && Math.Abs(fwState.Flames[0].X - 10f) < 0.01f &&
                Math.Abs(fwState.Flames[11].X - 760f) < 0.01f && fwState.CountdownTicks == 99,
                "flames=" + (fwState?.Flames.Length ?? -1) + " countdown=" + fwState?.CountdownTicks + " first=" + fwState?.Flames[0].X + " last=" + fwState?.Flames[11].X);
            await Frames(2);
            var fwooshDict = (IDictionary)typeof(LevelScene).GetField("_fwooshFlameNodes", Flags)!.GetValue(scene)!;
            var flameAnims = new List<string>();
            foreach (DictionaryEntry fe in fwooshDict)
                if (fe.Value is FwooshFlameNode fn) flameAnims.Add(fn.Player?.CurrentAnimation?.Name ?? "?");
            Check("LevelScene real Fwoosh nodes: 12 flames created with the JalapenoFire reanim, anim_flame playing",
                fwooshDict.Count == 12 && flameAnims.Count == 12 && flameAnims.All(a => a == "anim_flame"),
                "nodes=" + fwooshDict.Count + " anims=[" + string.Join(",", flameAnims.Distinct()) + "]");
            await Frames(2);
            var ashCount = scene.FindChildren("AshCorpse_*", "", true, false).Count;
            Check("JALAPENO burn spawns original charred corpse nodes (AshCorpse_*) for both row1 zombies",
                ashCount >= 2, "ashCorpseNodes=" + ashCount);
            await Shot("battle_36_jalapeno_burn_row_fwoosh");
            for (var i = 0; i < 60; i++) rt.Step();
            await Frames(2);
            var doneCount = 0; var doneAnims = new HashSet<string>();
            foreach (DictionaryEntry fe in fwooshDict)
                if (fe.Value is FwooshFlameNode fn) { if (fn.Done) doneCount++; doneAnims.Add(fn.Player?.CurrentAnimation?.Name ?? "?"); }
            Check("UpdateFwoosh after 60 ticks: first flames already switched to anim_done; runtime DoneAtTick populated",
                doneCount > 0 && doneAnims.Contains("anim_done") && fwState != null && fwState.CountdownTicks == 39,
                "doneNodes=" + doneCount + " anims=[" + string.Join(",", doneAnims) + "] countdown=" + fwState?.CountdownTicks);
            await Shot("battle_36_jalapeno_fwoosh_done");
            Check("JALAPENO burn leaves no extra screen flash after frames (still 0)", rt.ScreenFlashCount == 0, "flash=" + rt.ScreenFlashCount);
            for (var i = 0; i < 40; i++) rt.Step();
            Check("ice timer 20 melts: after 100 ticks row1 ice timer is 0 and mIceMinX reset to 800",
                rt.IceTimer(1) == 0 && Math.Abs(rt.IceMinX(1) - 800f) < 0.01f, "timer=" + rt.IceTimer(1) + " minX=" + rt.IceMinX(1));
            KillAliveZombies(rt);
            Check("JALAPENO scenario cleanup: neighbour zombies killed for isolation", Snap(rt).All(s => !(s.IsZombie && s.IsAlive)));
            // ==================================================== C. Z_13 ZAMBONI: drive, ice, squish, damage, death
            var wnSlot = Slot(rt, "WALL_NUT");
            Check("WALL_NUT card present in the 3-6 chosen 6 for the zamboni squish target", wnSlot >= 0, "slot=" + wnSlot);
            var wnPlanted = rt.TryPlant(wnSlot, 5, 0);
            var wnSnap = Snap(rt).FirstOrDefault(s => s.IsPlant && s.IsAlive && s.ActorId == "P_04");
            Check("WALL_NUT planted at col5 row0 for the zamboni drive-over test", wnPlanted && wnSnap.Handle != 0 && Math.Abs(wnSnap.X - 440f) < 0.01f,
                "planted=" + wnPlanted + " x=" + wnSnap.X + " row=" + wnSnap.Row);
            var (z13, z13State) = SpawnAt(scene, rt, "Z_13", 600f, 0);
            Check("Z_13 ZAMBONI spawned row0 X=600: ComponentOwnsWalk=true, Phase Walking, Speed rolled, BodySpan = (0,153)",
                z13 != 0 && z13State != null && z13State.ComponentOwnsWalk && z13State.Phase == ActorPhase.Walking &&
                z13State.Definition.Melee!.BodyWidth == 153f && z13State.Definition.Melee.BodyLeft == 0f,
                "handle=" + z13 + " ownswalk=" + z13State?.ComponentOwnsWalk + " phase=" + z13State?.Phase);
            await Frames(3);
            var z13Node = ActorNode(scene, z13) as ZombieActor;
            Check("Z_13 reanim clip anim_drive (12fps loop) playing on the real scene, overlay offset data (83,-31)",
                z13Node?.Sprite?.Body?.CurrentAnimation?.Name == "anim_drive" &&
                Math.Abs(z13Node!.State.Definition.VisualRootOffsetX - 83f) < 0.01f,
                "anim=" + z13Node?.Sprite?.Body?.CurrentAnimation?.Name);
            rt.Step();
            Check("Zamboni first tick: UpdateZamboni curve speed 0.2 at X=600 (700->.25, 300->.05), moves left 0.2, ice trail mIceMinX=600+118=718; AdvanceIce -> timer 2999",
                Math.Abs(z13State!.Speed - 0.2f) < 0.0005f && Math.Abs(z13State.X - 599.8f) < 0.0005f &&
                Math.Abs(rt.IceMinX(0) - 718f) < 0.01f && rt.IceTimer(0) == 2999,
                "speed=" + F(z13State.Speed) + " x=" + F(z13State.X) + " iceMinX=" + F(rt.IceMinX(0)) + " timer=" + rt.IceTimer(0));
            for (var i = 0; i < 199; i++) rt.Step();
            Check("Zamboni reaches real ice trail: after 200 ticks X~562 (decelerating), mIceMinX=X+118, CanAddBobSled() true (timer>0, minX<700)",
                z13State.X < 563f && z13State.X > 560f && Math.Abs(rt.IceMinX(0) - (z13State.X + 118f)) < 1.5f &&
                rt.CanAddBobSled() && rt.IceTimer(0) > 0,
                "x=" + F(z13State.X) + " iceMinX=" + F(rt.IceMinX(0)) + " timer=" + rt.IceTimer(0) + " canAdd=" + rt.CanAddBobSled());
            await Shot("battle_36_zamboni_ice_trail");
            rt.Audio.CueLog.Clear();
            var wnState = StateOf(rt, wnSnap.Handle);
            guard = 0;
            while (wnState != null && wnState.IsAlive && z13State.IsAlive && guard++ < 5000) rt.Step();
            Check("Zamboni CheckSquish(DRIVE_OVER): WALL_NUT in its path squished, Zamboni alive, cue squish played",
                wnState != null && !wnState.IsAlive && z13State.IsAlive && guard < 5000 && rt.Audio.CueLog.Contains("squish") &&
                !Snap(rt).Any(s => s.IsPlant && s.IsAlive && s.Row == 0),
                "steps=" + guard + " wallnutAlive=" + wnState?.IsAlive + " zamboniAlive=" + z13State.IsAlive + " cues=[" + string.Join(",", rt.Audio.CueLog) + "]");
            var combat = (IActorCombatBridge)rt.Bridge;
            rt.Audio.CueLog.Clear();
            combat.ApplyDamageToActor((int)z13, 500, DamageKind.Normal);
            Check("Zamboni TakeBodyDamage 500: HP 1350->850 (<2/3), ZamboniDamageStage=1, FOLEY_SHIELD_HIT cue shield_hit",
                z13State.Health == 850 && z13State.ZamboniDamageStage == 1 && rt.Audio.CueLog.Contains("shield_hit"),
                "hp=" + z13State.Health + " stage=" + z13State.ZamboniDamageStage + " cues=[" + string.Join(",", rt.Audio.CueLog) + "]");
            await Frames(2);
            Check("Zamboni stage1 sprite image override: Zombie_zamboni_1/2 -> IMAGE_REANIM_ZOMBIE_ZAMBONI_1/2_DAMAGE1",
                z13Node != null && z13Node.Sprite!.Body!.TrackImageOverrides.TryGetValue("Zombie_zamboni_1", out var dz1) &&
                dz1 == "IMAGE_REANIM_ZOMBIE_ZAMBONI_1_DAMAGE1" &&
                z13Node.Sprite.Body.TrackImageOverrides.TryGetValue("Zombie_zamboni_2", out var dz2) &&
                dz2 == "IMAGE_REANIM_ZOMBIE_ZAMBONI_2_DAMAGE1",
                "z1=" + (z13Node?.Sprite?.Body?.TrackImageOverrides.TryGetValue("Zombie_zamboni_1", out var a1) == true ? a1 : "?"));
            combat.ApplyDamageToActor((int)z13, 400, DamageKind.Normal);
            Check("Zamboni HP 850->450 still stage 1 (<2/3 and not <1/3)", z13State.Health == 450 && z13State.ZamboniDamageStage == 1, "hp=" + z13State.Health + " stage=" + z13State.ZamboniDamageStage);
            combat.ApplyDamageToActor((int)z13, 20, DamageKind.Normal);
            Check("Zamboni HP 450->430 (<1350/3) stage 2", z13State.Health == 430 && z13State.ZamboniDamageStage == 2, "hp=" + z13State.Health + " stage=" + z13State.ZamboniDamageStage);
            await Frames(2); await Shot("battle_36_zamboni_damage2");
            string? dz12 = null;
            var stage2Override = z13Node?.Sprite?.Body?.TrackImageOverrides.TryGetValue("Zombie_zamboni_1", out dz12) == true &&
                dz12 == "IMAGE_REANIM_ZOMBIE_ZAMBONI_1_DAMAGE2";
            Check("Zamboni stage2 sprite override DAMAGE2", stage2Override, "z1=" + (dz12 ?? "?"));
            rt.Audio.CueLog.Clear();
            var iceBeforeDeath = rt.IceTimer(0);
            var diedZ = combat.ApplyDamageToActor((int)z13, 500, DamageKind.Normal);
            Check("Zamboni lethal body hit: ZombieDeath via explosion -> HP0, RemoveRequested, ImmediateBodyRemoval, cue explosion",
                diedZ && !z13State.IsAlive && z13State.RemoveRequested && z13State.ImmediateBodyRemoval && rt.Audio.CueLog.Contains("explosion"),
                "died=" + diedZ + " alive=" + z13State.IsAlive + " removed=" + z13State.RemoveRequested + " cues=[" + string.Join(",", rt.Audio.CueLog) + "]");
            Check("ZamboniDeath explosion particle (ZamboniExplosion) spawned at mPos+(80,60)",
                ParticleCount(scene, "ParticleEffect_zamboni_explosion") >= 1, "nodes=" + ParticleCount(scene, "ParticleEffect_zamboni_explosion"));
            Check("Zamboni death leaves live ice (timer>0, same or lower) and CanAddBobSled still true", rt.IceTimer(0) > 0 && rt.CanAddBobSled(),
                "iceBefore=" + iceBeforeDeath + " after=" + rt.IceTimer(0));
            await Shot("battle_36_zamboni_death_explosion");
            rt.Step();
            Check("Zamboni actor gone from board snapshot after the death tick", !Snap(rt).Any(s => s.IsZombie && s.Handle == (int)z13),
                "stillThere=" + Snap(rt).Any(s => s.IsZombie && s.Handle == (int)z13));
            // ==================================================== D. Z_14 BOBSLED team of four
            // Extend the just-laid ice to the left edge for an isolated team-behaviour run:
            // otherwise the source "past ice start -> TakeDamage(6,SPIKE)/tick" rule kills the
            // sled helm in ~50 ticks (which is itself the faithful ice-end behaviour).
            rt.ExtendIceTrail(0, 25f);
            rt.SetIceTimer(0, 3000);
            Check("Bobsled scenario prep: ice extended to minX 25 so the team is not pre-crashed by the ice-end rule", rt.CanAddBobSled() && rt.IceMinX(0) == 25f,
                "minX=" + rt.IceMinX(0) + " timer=" + rt.IceTimer(0));
            var bBefore = Snap(rt).Where(s => s.IsZombie && s.IsAlive).Select(s => s.Handle).ToHashSet();
            var bSpawned = rt.SpawnZombieAtForTest("Z_14", 760f, 0);
            rt.Step();
            rt.Step();
            var bTeam = Snap(rt).Where(s => s.IsZombie && s.IsAlive && s.ActorId == "Z_14").OrderBy(s => s.X).ToList();
            Check("Z_14 spawned: leader + 3 followers (4 alive Z_14 actors) via SpawnSummonedZombie, slots 0..3",
                bSpawned && bTeam.Count == 4 && bTeam.Select(s => StateOf(rt, s.Handle)?.BobsledSlot ?? -9).OrderBy(x => x).SequenceEqual(new[] { 0, 1, 2, 3 }),
                "spawned=" + bSpawned + " count=" + bTeam.Count);
            var bStates = bTeam.Select(s => StateOf(rt, s.Handle)!).ToList();
            var lead = bStates.Single(s => s.BobsledSlot == 0);
            var followers = bStates.Where(s => s.BobsledSlot > 0).OrderBy(s => s.BobsledSlot).ToList();
            Check("Bobsled team state: sliding, speed 0.6, own walk; leader alt -10, followers alt 9/-7/9; X spaced 50",
                lead.BobsledState == 1 && lead.ComponentOwnsWalk && Math.Abs(lead.Speed - 0.6f) < 1e-4f && Math.Abs(lead.Altitude + 10f) < 0.01f &&
                followers.All(f => f.BobsledState == 1 && f.ComponentOwnsWalk && Math.Abs(f.Speed - 0.6f) < 1e-4f &&
                    Math.Abs(f.X - (lead.X + f.BobsledSlot * 50f)) < 1.2f && Math.Abs(f.Altitude - (f.BobsledSlot == 2 ? -7f : 9f)) < 0.01f),
                "leadAlt=" + F(lead.Altitude) + " fAlts=" + string.Join("/", followers.Select(f => F(f.Altitude))) +
                " dx=" + string.Join("/", followers.Select(f => F(f.X - lead.X))));
            Check("Bobsled protection: followers Phase=SledRiding not EffectedByDamage(Ground|All); leader targetable; lead Helm 300 type 7",
                lead.Phase == ActorPhase.Walking && lead.HelmetHealth == 300 && lead.HelmetType == 7 &&
                followers.All(f => f.Phase == ActorPhase.SledRiding && f.HelmetHealth == 0 &&
                    !CombatEligibility.EffectedByDamage(f.Phase, false, DamageRangeFlags.Ground) &&
                    !CombatEligibility.EffectedByDamage(f.Phase, false, DamageRangeFlags.All)) &&
                CombatEligibility.EffectedByDamage(lead.Phase, false, DamageRangeFlags.Ground),
                "leadPhase=" + lead.Phase + " followerPhase=" + followers[0].Phase);
            Check("Bobsled lead sled body span (-50,275) while sledding; normal 36/42 span only after crash",
                lead.HasBodySpanOverride && ZombieBodySpan.From(lead).Left == -50f && ZombieBodySpan.From(lead).Width == 275f,
                "span=" + ZombieBodySpan.From(lead));
            await Frames(3);
            var leadNode = ActorNode(scene, bTeam[0].Handle) as ZombieActor;
            var sledSprite = leadNode?.GetNodeOrNull<Sprite2D>("BobsledSled");
            Check("Bobsled lead clip anim_push on the real scene; sled sprite (Zombie_bobsled1.png) node visible with a texture",
                leadNode?.Sprite?.Body?.CurrentAnimation?.Name == "anim_push" &&
                sledSprite != null && sledSprite.Visible && sledSprite.Texture != null,
                "anim=" + leadNode?.Sprite?.Body?.CurrentAnimation?.Name + " sled=" + (sledSprite != null) + "/" + (sledSprite?.Visible));
            await Shot("battle_36_bobsled_slide");
            guard = 0;
            while (lead.BobsledState == 1 && guard++ < 700) rt.Step();
            Check("After the 500-tick slide the lead enters BOARDING (state 2, counter 0, anim_jump 20fps)",
                lead.BobsledState == 2 && lead.BobsledPhaseCounter == 0 && guard >= 490 && guard <= 520,
                "state=" + lead.BobsledState + " steps=" + guard + " counter=" + lead.BobsledPhaseCounter);
            guard = 0;
            while (followers[0].BobsledState == 1 && guard++ < 10) rt.Step();
            Check("Followers enter BOARDING too (all 4 states 2)", followers.All(f => f.BobsledState == 2),
                "f=" + string.Join(",", followers.Select(f => f.BobsledState)));
            for (var i = 0; i < 10; i++) rt.Step();
            await Frames(2);
            Check("Boarding altitude curve: leader altitude rose above -9 toward 18 range; anim_jump playing on the scene",
                lead.Altitude > -9f && lead.Altitude <= 18f && lead.Phase == ActorPhase.Walking &&
                leadNode?.Sprite?.Body?.CurrentAnimation?.Name == "anim_jump",
                "alt=" + F(lead.Altitude) + " anim=" + leadNode?.Sprite?.Body?.CurrentAnimation?.Name);
            await Shot("battle_36_bobsled_boarding_jump");
            rt.Audio.CueLog.Clear();
            combat.ApplyDamageToActor((int)bTeam[0].Handle, 300, DamageKind.Normal);
            Check("Sled helm takes 300: HelmetHealth 0, body HP still 300, helmetType cleared", lead.HelmetHealth == 0 && lead.Health == 300 && lead.HelmetType == 0,
                "helm=" + lead.HelmetHealth + " hp=" + lead.Health + " type=" + lead.HelmetType);
            rt.Step();
            Check("Helm 0 -> BobsledCrash: all 4 Phase=SledCrashing state 3, altitude 0, body span reset to 36/42 for lead",
                lead.BobsledState == 3 && lead.Phase == ActorPhase.SledCrashing && Math.Abs(lead.Altitude) < 0.01f &&
                followers.All(f => f.BobsledState == 3 && f.Phase == ActorPhase.SledCrashing && Math.Abs(f.Altitude) < 0.01f) &&
                !lead.HasBodySpanOverride && ZombieBodySpan.From(lead).Left == 36f && ZombieBodySpan.From(lead).Width == 42f,
                "leadState=" + lead.BobsledState + " leadPhase=" + lead.Phase + " fState=" + string.Join(",", followers.Select(f => f.BobsledState)));
            Check("Crashing is off-ground: Ground-not-hit / OffGround-hit via EffectedByDamage; leader Helm no longer set",
                !CombatEligibility.EffectedByDamage(lead.Phase, false, DamageRangeFlags.Ground) &&
                CombatEligibility.EffectedByDamage(lead.Phase, false, DamageRangeFlags.OffGround) && lead.HelmetHealth == 0,
                "phase=" + lead.Phase);
            await Shot("battle_36_bobsled_crash");
            for (var i = 0; i < 150; i++) rt.Step();
            Check("After 150 crash ticks the team is released: state 4 Walkers, Phase Walking, ComponentOwnsWalk=false, slots -1, 4 independent speeds .23...37",
                lead.BobsledState == 4 && lead.Phase == ActorPhase.Walking && !lead.ComponentOwnsWalk && lead.BobsledSlot == -1 &&
                lead.BobsledLeaderHandle == 0 && lead.Speed >= 0.23f && lead.Speed <= 0.37f &&
                followers.All(f => f.BobsledState == 4 && f.Phase == ActorPhase.Walking && !f.ComponentOwnsWalk && f.BobsledSlot == -1 &&
                    f.BobsledLeaderHandle == 0 && f.Speed >= 0.23f && f.Speed <= 0.37f),
                "leadState=" + lead.BobsledState + " leadPhase=" + lead.Phase + " speed=" + F(lead.Speed) +
                " fSpeeds=" + string.Join("/", followers.Select(f => F(f.Speed))));
            Check("Crashed walkers are ordinary targets again: EffectedByDamage(Ground) true for leader and followers",
                CombatEligibility.EffectedByDamage(lead.Phase, false, DamageRangeFlags.Ground) &&
                followers.All(f => CombatEligibility.EffectedByDamage(f.Phase, false, DamageRangeFlags.Ground)), "ok");
            var leadXBefore = lead.X;
            for (var i = 0; i < 40; i++) rt.Step();
            Check("Post-crash walkers walk left under the generic walker (leader X decreased; anim_walk)",
                lead.X < leadXBefore - 5f && (ActorNode(scene, bTeam[0].Handle) as ZombieActor)?.Sprite?.Body?.CurrentAnimation?.Name == "anim_walk",
                "dx=" + F(lead.X - leadXBefore) + " anim=" + (ActorNode(scene, bTeam[0].Handle) as ZombieActor)?.Sprite?.Body?.CurrentAnimation?.Name);
            await Shot("battle_36_bobsled_walkers");
            KillAliveZombies(rt);
            scene.QueueFree(); await Frames(3); scene = null;
            // ==================================================== E. 20 real waves, seed 20261213
            OS.SetEnvironment("PVZ_PROFILE_PATH", WriteProfile("r116_vehicle_wave_" + _tag, 26, Pool36));
            (waveScene, var wr) = await BootAsync("3-6");
            await ConfirmChooserAndBattle(waveScene, wr, Picks36);
            Check("3-6 wave scene reaches real Battle (no plant; harness paces/kills): 20 waves, 1800 firstCountdown",
                wr.Phase == LevelPhase.Battle && wr.WaveCount == 20 && wr.WaveIndex == 0 && wr.Seed == _seed,
                Describe(wr));
            var handleIds = new Dictionary<int, string>();
            var handleRows = new Dictionary<int, int>();
            void RecordVisible()
            {
                foreach (var s in Snap(wr))
                    if (s.IsZombie && s.IsAlive) { handleIds[s.Handle] = s.ActorId; handleRows[s.Handle] = s.Row; }
            }
            void SoftKill(LevelRuntime r)
            {
                if (r.Bridge is not IActorCombatBridge c) return;
                foreach (var s in c.SnapshotActors().ToList())
                {
                    if (!s.IsZombie || !s.IsAlive) continue;
                    // Keep ZAMBONI / BOBSLED alive while they lay ice & slide (they are the ice source);
                    // kill everything once it gets near the house so the board is not lost.
                    var heavy = s.ActorId == "Z_13" || s.ActorId == "Z_14";
                    var killX = s.ActorId == "Z_14" ? 100f : 200f;
                    if (!heavy || s.X < killX) c.KillActorWithLoot(s.Handle);
                }
            }
            var waveSeen = new List<int>(); var lastWave = 0; var wSteps = 0; var captured10 = false; var captured20 = false;
            var iceAtWave = new bool[21];
            while (wSteps < 400000 && wr.Phase == LevelPhase.Battle)
            {
                wr.Step(); wSteps++;
                RecordVisible();
                if (wr.WaveIndex != lastWave)
                {
                    lastWave = wr.WaveIndex; waveSeen.Add(lastWave);
                    if (lastWave >= 1 && lastWave <= 20) iceAtWave[lastWave - 1] = wr.CanAddBobSled();
                    GD.Print($"R116 VEHICLE WAVE reached={lastWave}/{wr.WaveCount} btick={wr.BattleTick} steps={wSteps} pending={wr.PendingWaveSpawnCount} ice={wr.CanAddBobSled()} iceRow0={wr.IceMinX(0):F0}/{wr.IceTimer(0)}");
                    if (lastWave == 10 && !captured10)
                    {
                        captured10 = true;
                        var g10 = 0; while (wr.PendingWaveSpawnCount > 0 && g10++ < 5000) { wr.Step(); wSteps++; RecordVisible(); SoftKill(wr); }
                        await Shot("wave10_index9_forced_zamboni");
                    }
                    if (lastWave == 20 && !captured20)
                    {
                        captured20 = true;
                        var g20 = 0; while (wr.PendingWaveSpawnCount > 0 && g20++ < 5000) { wr.Step(); wSteps++; RecordVisible(); SoftKill(wr); }
                        await Shot("wave20_index19_forced_missing");
                        GD.Print("R116 VEHICLE W20 alive=[" + string.Join(",", Snap(wr).Where(s => s.IsZombie && s.IsAlive).GroupBy(s => s.ActorId).OrderBy(g => g.Key).Select(g => g.Key + "x" + g.Count())) + "]");
                    }
                }
                SoftKill(wr);
                if (wr.WaveIndex >= 20 && wr.PendingWaveSpawnCount == 0 && Fld<bool>(wr, "_levelAwardActive")) break;
            }
            Check("20 real waves spawned in order (WaveIndex reached 1..20; wave counter 20)", waveSeen.Count == 20 && lastWave == 20 && wSteps < 400000,
                "seen=" + waveSeen.Count + " last=" + lastWave + " steps=" + wSteps + " phase=" + wr.Phase);
            var handlesByWave = Fld<Dictionary<int, List<int>>>(wr, "_waveZombieHandles");
            List<string> TypesForWave(int zeroBased) => handlesByWave[zeroBased].Select(h => handleIds.TryGetValue(h, out var id) ? id : "MISSING:" + h).ToList();
            var matchCount = 0;
            for (var i = 0; i < 20; i++)
            {
                var actual = TypesForWave(i);
                var exp = expectedByIds[i];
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
                    Check("wave " + (i + 1) + " BOBSLED ice gate: iceAtSpawn=" + iceAtWave[i] + " -> " + (exact ? "exact Z_14 team" : fallbackMatch ? "4xZ_01 fallback" : "MISMATCH"),
                        gateOk, "actual=[" + string.Join(",", actual) + "] expected=[" + string.Join(",", exp) + "]");
                    if (exact)
                        Check("wave " + (i + 1) + " BOBSLED actually spawned as Z_14 leader (4-member team) on an ice row",
                            actual.Count(x => x == "Z_14") == 1, "count=" + actual.Count(x => x == "Z_14"));
                }
                else if (!exact)
                {
                    GD.Print("R116 VEHICLE MISMATCH wave=" + i + " actual=[" + string.Join(",", actual) + "] exp=[" + string.Join(",", exp) + "]");
                }
            }
            Check("all 20 waves actual spawn kinds equal seed-20261213 composed lists (or the source 4xZ_01 ice-gate substitute)", matchCount == 20, "matched=" + matchCount + "/20");
            var allTypes = Enumerable.Range(0, 20).SelectMany(TypesForWave).ToList();
            Check("all 20 waves: every spawned handle maps to an observed snapshot of an implemented actor kind",
                allTypes.All(id => !id.StartsWith("MISSING:", StringComparison.Ordinal)) &&
                allTypes.All(id => ActorId.TryParse(id, out var aX) && cat.TryGet(aX, out var dX) && dX.Status == ActorImplementationStatus.Implemented) &&
                Enumerable.Range(0, 20).All(i => handlesByWave[i].All(h => handleIds.ContainsKey(h))),
                "mapped=" + handleIds.Count + " kinds=[" + string.Join(",", allTypes.Distinct().OrderBy(x => x)) + "]");
            var w10 = TypesForWave(10); var w19 = TypesForWave(19);
            Check("wave 11 (budget index 10) actual = [Z_13] forced ZAMBONI with spendBudget 0",
                w10.SequenceEqual(new[] { "Z_13" }), "w10=[" + string.Join(",", w10) + "]");
            Check("wave 20 (budget index 19) forced order: 7xZ_01 + FLAG + Z_13, then missing Z_02; last missing Z_14 bobsled slot obeys the source ice gate",
                w19.Count >= 10 && w19.Take(7).All(x => x == "Z_01") && w19[7] == "Z_04" && w19[8] == "Z_13" && w19[9] == "Z_02" &&
                (iceAtWave[19]
                    ? w19.Count == 11 && w19[10] == "Z_14"
                    : w19.Count == 14 && w19.Skip(10).All(x => x == "Z_01")),
                "w19=[" + string.Join(",", w19) + "] iceAt19=" + iceAtWave[19]);
            GD.Print("R116 VEHICLE W19 " + string.Join(",", w19) + " iceAt19=" + iceAtWave[19]);
            var z13Rows = new List<int>(); var z14Rows = new List<int>();
            for (var i = 0; i < 20; i++)
                for (var k = 0; k < handlesByWave[i].Count; k++)
                {
                    if (!handleIds.TryGetValue(handlesByWave[i][k], out var id)) continue;
                    if (id == "Z_13") z13Rows.Add(handleRows[handlesByWave[i][k]]);
                    if (id == "Z_11" || id == "Z_14") { if (id == "Z_14") z14Rows.Add(handleRows[handlesByWave[i][k]]); }
                }
            Check("all ZAMBONI spawned by 3-6 waves are on LAND rows only (0,1,4,5) - never pool water rows 2/3",
                z13Rows.Count > 0 && z13Rows.All(r => r is 0 or 1 or 4 or 5),
                "zamboniRows=[" + string.Join(",", z13Rows.OrderBy(r => r).Distinct()) + "] count=" + z13Rows.Count);
            Check("all BOBSLED spawned by 3-6 waves are on LAND rows only (same source ZombieTypeCanGoInPool exclusion)",
                z14Rows.Count > 0 && z14Rows.All(r => r is 0 or 1 or 4 or 5),
                "bobsledRows=[" + string.Join(",", z14Rows.OrderBy(r => r).Distinct()) + "] count=" + z14Rows.Count);
            GD.Print("R116 VEHICLE FINALSTATE " + Describe(wr) + " iceAtWave=[" + string.Join(",", iceAtWave) + "]");
            Check("clearing 20 waves activates SPIKEWEED award drop",
                Fld<bool>(wr, "_levelAwardActive") && Fld<string>(wr, "_levelAwardSeedId") == "SPIKEWEED",
                "active=" + Fld<bool>(wr, "_levelAwardActive") + " seed=" + Fld<string>(wr, "_levelAwardSeedId") + " phase=" + wr.Phase);
            guard = 0; while (!Fld<bool>(wr, "_levelAwardLanded") && guard++ < 6000 && wr.Phase == LevelPhase.Battle) wr.Step();
            Check("SPIKEWEED award packet landed", Fld<bool>(wr, "_levelAwardLanded") && Fld<string>(wr, "_levelAwardSeedId") == "SPIKEWEED",
                "landed=" + Fld<bool>(wr, "_levelAwardLanded") + " guard=" + guard);
            await Shot("award_packet_spikeweed");
            Check("CollectLevelAward starts fade", wr.CollectLevelAward());
            guard = 0; while (wr.Phase != LevelPhase.Won && guard++ < 4000) wr.Step();
            Check("Award screen reached (Phase.Won) for SPIKEWEED", wr.Phase == LevelPhase.Won, "phase=" + wr.Phase + " guard=" + guard);
            for (var i = 0; i < 220; i++) wr.Step();
            await Frames(4);
            await Shot("award_spikeweed");
            var loc = Fld<LevelLocalization>(waveScene, "_loc");
            string CallStaticString(string method, params object[] args) =>
                (string)typeof(LevelScene).GetMethod(method, Flags, null, args.Select(a => a.GetType()).ToArray(), null)!.Invoke(null, args)!;
            var awardName = CallStaticString("AwardPlantNameFor", loc, "SPIKEWEED");
            var awardDesc = CallStaticString("AwardDescriptionFor", loc, "SPIKEWEED");
            var renderer = Fld<RuntimeSeedPacketRenderer>(waveScene, "_packetRenderer");
            var awardCost = renderer.FindCost("SPIKEWEED") ?? -1;
            Check("Award SPIKEWEED text complete (zh-Hans): name 地刺, tooltip, cost 100",
                awardName == "地刺" && awardDesc == "扎破轮胎, 也能伤害走在上面的僵尸" && awardCost == 100,
                "name='" + awardName + "' desc='" + awardDesc + "' cost=" + awardCost + " isChinese=" + loc.IsChinese);
            var pose = typeof(LevelScene).GetField("_awardPlantPose", Flags)?.GetValue(waveScene) as LevelPlantPoseView;
            await Frames(3);
            bool spikeArtOk; string spikeArtDetail;
            if (pose is not null)
            {
                var poseTracks = pose.Body?.GetVisibleTrackNames() ?? new List<string>();
                spikeArtOk = pose.IsConfigured && pose.Visible && pose.Body?.CurrentAnimation?.Name == "anim_idle" &&
                    pose.Body.LastDrawnPartCount >= 1 && poseTracks.Count >= 1;
                spikeArtDetail = "livePose anim=" + pose.Body?.CurrentAnimation?.Name + " parts=" + pose.Body?.LastDrawnPartCount +
                    " tracks=[" + string.Join(",", poseTracks) + "]";
            }
            else
            {
                // SPIKEWEED has a cards.json actorCardArt override (scale .8 anchor +3,+4): the
                // award packet uses the cached Caltrop art via the shared packet compositor.
                var artOk = renderer.TryGetCardArt("SPIKEWEED", out var spikeArt);
                spikeArtOk = artOk && spikeArt.HasPlant && spikeArt.BodyDefinition == "Caltrop" &&
                    spikeArt.BodyAnimation == "anim_idle" && spikeArt.PartCount >= 1 && spikeArt.HasContentBounds;
                spikeArtDetail = "cachedCardArt ok=" + artOk + " body=" + spikeArt.BodyDefinition + "/" + spikeArt.BodyAnimation +
                    " parts=" + spikeArt.PartCount + " bounds=" + spikeArt.HasContentBounds + " symbols=" + spikeArt.ImageSymbols.Count;
            }
            Check("Award SPIKEWEED art = real Caltrop anim_idle reanim (cached Actor card art path; HasPlant + opaque content bounds)",
                spikeArtOk, spikeArtDetail);
            await Shot("award_spikeweed_packet");
            await Frames(6);
            var persisted = Fld<bool>(waveScene, "_awardCompletionPersisted");
            var savedLevel = Fld<int>(waveScene, "_awardSavedLevel");
            var nextId = Fld<string>(waveScene, "_awardNextLevelId");
            Check("LevelScene persisted 3-6 completion: _awardCompletionPersisted, savedLevel=27, next=3-7",
                persisted && savedLevel == 27 && nextId == "3-7", "persisted=" + persisted + " savedLevel=" + savedLevel + " next='" + nextId + "'");
            try
            {
                using var doc = JsonDocument.Parse(File.ReadAllText(_profilePath));
                var root = doc.RootElement;
                var prof = root.TryGetProperty("Profiles", out var profiles) ? profiles[0] : root;
                var unlocks = prof.GetProperty("Unlocks").EnumerateArray().Select(v => v.GetString() ?? "").ToList();
                var level = prof.GetProperty("Level").GetInt32();
                Check("profile on disk: Level=27 (3-7), Unlocks += SPIKEWEED (21 pool + SHOVEL = 22 -> 23 distinct)",
                    level == 27 && unlocks.Count == 23 && unlocks.Distinct(StringComparer.OrdinalIgnoreCase).Count() == 23 &&
                    unlocks.Contains("SPIKEWEED") && unlocks.Contains("JALAPENO") && unlocks.Contains("SHOVEL"),
                    "level=" + level + " unlockCount=" + unlocks.Count + " hasSpikeweed=" + unlocks.Contains("SPIKEWEED") + " path=" + _profilePath);
            }
            catch (Exception ex) { Check("profile persisted Level=27 + SPIKEWEED after 3-6", false, ex.Message); }
            Check("next 3-7 is still pending legacy v2 (not routed by completion)",
                !LevelSceneRoute.IsImplemented(data.GetLevel(27).Definition, data) && (LevelSceneRoute.GetUnsupportedReason(data.GetLevel(27).Definition, data) ?? "").Contains("schemaVersion 2"),
                LevelSceneRoute.GetUnsupportedReason(data.GetLevel(27).Definition, data) ?? "null");
            waveScene.QueueFree(); await Frames(3); waveScene = null;
            OS.SetEnvironment("PVZ_PROFILE_PATH", _profilePath);
            (pendingScene, _) = await BootAsync("3-7");
            Check("fresh LevelScene for next=3-7 after reload: _notMigrated rebuild page, no crash",
                Fld<bool>(pendingScene, "_notMigrated") && pendingScene.IsInsideTree() && !LevelSceneRoute.IsImplemented(data.GetLevel(27).Definition, data),
                "notMigrated=" + Fld<bool>(pendingScene, "_notMigrated"));
            await Frames(4); await Shot("next_37_pending_rebuild_page");
            pendingScene.QueueFree(); await Frames(3); pendingScene = null;
            // ==================================================== F. 3-1..3-5 pool regressions
            var reg = new (string Id, int Ordinal, int Pool, string Last, int Waves)[]
            {
                ("3-1", 21, 17, "LILY_PAD", 10),
                ("3-2", 22, 18, "SQUASH", 20),
                ("3-3", 23, 19, "THREEPEATER", 20),
                ("3-4", 24, 20, "TANGLE_KELP", 30),
                ("3-5", 25, 20, "TANGLE_KELP", 20),
            };
            for (var ri = 0; ri < reg.Length; ri++)
            {
                var spec = reg[ri];
                OS.SetEnvironment("PVZ_PROFILE_PATH", WriteProfile("r116_vehicle_reg_" + spec.Ordinal + "_" + _tag, spec.Ordinal, data.GetLevel(spec.Ordinal).Definition.SeedBank.Chooser!.Pool));
                (var rs, var rr) = await BootAsync(spec.Id);
                var g = 0; while (rr.Phase != LevelPhase.Chooser && rr.Phase != LevelPhase.Battle && g++ < 100000) rr.Step();
                Check(spec.Id + " still routes: chooser pool " + spec.Pool + " ending " + spec.Last + ", phase Chooser",
                    rr.Phase == LevelPhase.Chooser && rr.ChooserPoolSeedIds.Count == spec.Pool && rr.ChooserPoolSeedIds[^1] == spec.Last,
                    "phase=" + rr.Phase + " n=" + rr.ChooserPoolSeedIds.Count + " last=" + (rr.ChooserPoolSeedIds.Count > 0 ? rr.ChooserPoolSeedIds[^1] : "-"));
                if (spec.Id == "3-5")
                    Check("3-5 chooser (pool20) has no JALAPENO card; forward-only unlock 3-6 only", !rr.ChooserPoolSeedIds.Contains("JALAPENO"),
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
                    SetFld(rr, "_battleSun", 5000);
                    var lily = rr.TryPlant(Slot(rr, "LILY_PAD"), 2, 2);
                    var top = rr.TryPlant(Slot(rr, "PEASHOOTER"), 2, 2);
                    Check(spec.Id + " pool regression: LilyPad + top Peashooter on the same water cell still allowed",
                        lily && top && Snap(rr).Count(s => s.IsPlant && s.IsAlive && s.Row == 2 && Math.Abs(s.X - 200f) < 0.01f) == 2,
                        "lily=" + lily + " top=" + top);
                }
                await Shot("regression_" + spec.Ordinal + "_" + spec.Id.Replace("-", "") + "_pool_battle");
                rs.QueueFree(); await Frames(3);
            }
        }
        catch (Exception ex)
        {
            _failed++;
            GD.PrintErr("R116 VEHICLE EXCEPTION " + ex);
        }
        finally
        {
            Engine.TimeScale = 1.0;
            foreach (var s in new[] { scene, waveScene, pendingScene, reg31, reg32, reg33, reg34, reg35 })
            {
                try { if (s != null && GodotObject.IsInstanceValid(s)) { s.QueueFree(); await Frames(2); } } catch { }
            }
            GD.Print("R116 VEHICLE SUMMARY tag=" + _tag + " pass=" + _passed + " fail=" + _failed + " seed=" + _seed + " tagResolution=" + DisplayServer.WindowGetSize());
            try { File.WriteAllText(Path.Combine(_outDir, "summary_" + _tag + ".txt"), "pass=" + _passed + " fail=" + _failed + " seed=" + _seed); } catch { }
            GetTree().Quit(_failed == 0 ? 0 : 1);
        }
    }
}
