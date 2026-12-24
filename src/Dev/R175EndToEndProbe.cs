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
using PVZGodotZP.UI.Menus;
using PVZGodotZP.UI.Startup;

namespace PVZGodotZP.Dev;

/// <summary>
/// r175: real-window 4-10 first-run natural-20-wave E2E.
/// 1) A separate real 4-10 scene drives a real first-wave zombie (via real UpdateLoseCheck)
///    into the house and steps the full 11000 ms ZOMBIES_WON cutscene, checking pan/cues and
///    the Stormy FLASH_3 (counter 100..200) branch.
/// 2) A fresh first-run profile (Level 40, no CABBAGE_PULT unlock) boots shipped 4-10. The
///    real timeline (SeekTo only, no forced battle fields) reaches Battle. Every wave is allowed
///    to spawn naturally: the probe never writes _waveIndex/_waveCountdown/_waveCountdownStart.
///    It consumes natural conveyor cards with real TryPlant and kills living zombies through the
///    real IActorCombatBridge.KillActorWithLoot (ApplyDamageToActor 1e6) every tick. Then the
///    last zombie's actual seed packet must fall/land, real mouse click must collect it, the
///    600-tick white fade must reach Phase.Won, the AwardScreen must be CABBAGE_PULT and the
///    profile must persist Level41 + Unlock CABBAGE_PULT. A real Continue click must request
///    5-1; R50 updated: the root-level observer verifies the actual new LevelScene is a real
///    routed 5-1 runtime (Intro/roof), not the retired NotMigrated/rebuild screen.
/// Usage: R175EndToEndProbe.tscn -- --out=DIR --tag=name --wide=0
/// </summary>
public partial class R175EndToEndProbe : Node2D
{
    private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;
    private const uint Seed = 20261213u;
    private static int _passed, _failed;
    private static string _outDir = "work/w4-research/r175-level410-e2e";
    private static string _tag = "r175-410-e2e";
    private static SceneTree _tree = null!;
    internal static string OutDir => _outDir;
    internal static string TagName => _tag;
    private bool _wide;
    private Vector2 _mouse;
    private bool _leftHeld;

    internal static void Check(string name, bool ok, string detail = "")
    {
        if (ok) _passed++; else _failed++;
        var line = (ok ? "R175 PASS " : "R175 FAIL ") + name + (detail.Length > 0 ? " | " + detail : string.Empty);
        GD.Print(line);
        if (!ok) GD.PrintErr(line);
    }

    internal static void SummaryAndQuit()
    {
        GD.Print($"R175 SUMMARY tag={_tag} pass={_passed} fail={_failed} out={_outDir}");
        _tree.Quit(_failed == 0 ? 0 : 1);
    }

    internal static T Fld<T>(object o, string name)
    {
        var f = o.GetType().GetField(name, Flags) ?? throw new Exception("missing field " + name);
        return (T)f.GetValue(o)!;
    }

    internal static void SetFld(object o, string name, object? value)
    {
        var f = o.GetType().GetField(name, Flags) ?? throw new Exception("missing field " + name);
        f.SetValue(o, value);
    }

    internal static object? CallInstance(object target, string method, params object?[] args)
    {
        var m = target.GetType().GetMethod(method, Flags) ?? throw new Exception("missing method " + method);
        return m.Invoke(target, args);
    }

    private static string F(float v) => v.ToString("0.###", CultureInfo.InvariantCulture);

    private static UserProfile ReadProfile(string path)
    {
        OS.SetEnvironment("PVZ_PROFILE_PATH", path);
        return UserProfileStore.LoadOrCreate();
    }

    private string WriteProfile(string name, int ordinal, bool finished, bool excludeCabbage)
    {
        var data = GameDataLoader.LoadEmbedded();
        var list = data.Plants.Select(p => p.Id).Distinct().ToList();
        if (!list.Contains("SHOVEL")) list.Add("SHOVEL");
        if (excludeCabbage && list.Contains("CABBAGE_PULT")) list.Remove("CABBAGE_PULT");
        Directory.CreateDirectory(Path.Combine(_outDir, "profiles"));
        var path = Path.Combine(_outDir, "profiles", name + "_" + _tag + ".json");
        File.WriteAllText(path, JsonSerializer.Serialize(new Dictionary<string, object?>
        {
            ["Name"] = name, ["Language"] = "en", ["Level"] = ordinal, ["Unlocks"] = list,
            ["AdventureFinished"] = finished, ["Purchases"] = 0,
        }));
        return path;
    }

    private LevelScene Boot410(string profilePath)
    {
        OS.SetEnvironment("PVZ_PROFILE_PATH", profilePath);
        var packed = GD.Load<PackedScene>("res://src/Scenes/LevelScene.tscn") ?? throw new Exception("LevelScene.tscn missing");
        var scene = packed.Instantiate<LevelScene>();
        typeof(LevelScene).GetField("_levelId", Flags)!.SetValue(scene, "4-10");
        typeof(LevelScene).GetField("_seed", Flags)!.SetValue(scene, Seed);
        AddChild(scene);
        return scene;
    }

    public override void _Ready()
    {
        _tree = GetTree();
        foreach (var raw in OS.GetCmdlineUserArgs())
        {
            if (raw.StartsWith("--out=", StringComparison.Ordinal)) _outDir = raw[6..];
            else if (raw.StartsWith("--tag=", StringComparison.Ordinal)) _tag = raw[6..];
            else if (raw == "--wide=1") _wide = true;
        }
        _outDir = Path.GetFullPath(_outDir);
        Directory.CreateDirectory(_outDir);
        Directory.CreateDirectory(Path.Combine(_outDir, "profiles"));
        _ = RunAsync();
    }

    private async Task Frames(int n)
    {
        for (var i = 0; i < n; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    private void PushMouseMove(Vector2 pos)
    {
        GetViewport().PushInput(new InputEventMouseMotion
        {
            Position = pos, GlobalPosition = pos, Relative = pos - _mouse,
            ButtonMask = _leftHeld ? MouseButtonMask.Left : 0,
        }, true);
        _mouse = pos;
    }

    private async Task Click(Vector2 pos)
    {
        PushMouseMove(pos);
        await Frames(1);
        _leftHeld = true;
        GetViewport().PushInput(new InputEventMouseButton
        {
            Position = pos, GlobalPosition = pos, ButtonIndex = MouseButton.Left,
            Pressed = true, ButtonMask = MouseButtonMask.Left,
        }, true);
        await Frames(1);
        _leftHeld = false;
        GetViewport().PushInput(new InputEventMouseButton
        {
            Position = pos, GlobalPosition = pos, ButtonIndex = MouseButton.Left,
            Pressed = false, ButtonMask = 0,
        }, true);
        await Frames(1);
    }

    private async Task Shot(string name)
    {
        await Frames(2);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        var img = GetViewport().GetTexture()?.GetImage();
        if (img == null) { Check("capture " + name, false, "no viewport image"); return; }
        var path = Path.Combine(_outDir, _tag + "_" + name + ".png");
        var e = img.SavePng(path);
        Check("capture " + name, e == Error.Ok && File.Exists(path), path);
    }

    private async Task RunAsync()
    {
        try
        {
            Engine.TimeScale = 0.0; GetTree().Paused = false;
            MenuSettings.EnsureLoaded();
            MenuSettings.Widescreen16x9 = _wide;
            MenuSettings.Acceleration3D = true;
            DisplayServer.WindowSetSize(new Vector2I(_wide ? 1280 : 800, _wide ? 720 : 600));
            PVZGodotZP.UI.WidescreenLayout.ApplyDisplayMode(_wide, false);
            await Frames(4);
            var visible = GetViewport().GetVisibleRect().Size;
            Check("real window (not headless)", DisplayServer.GetName() != "headless", "display=" + DisplayServer.GetName());
            Check("window/visible size follows mode", _wide
                ? MathF.Abs(visible.X - 1066.667f) < 2f && MathF.Abs(visible.Y - 600f) < 1f
                : MathF.Abs(visible.X - 800f) < 1f && MathF.Abs(visible.Y - 600f) < 1f,
                $"visible={visible.X}x{visible.Y} window={DisplayServer.WindowGetSize()}");

            var data = GameDataLoader.LoadEmbedded();
            var level = data.Levels.FirstOrDefault(l => l.Definition.Id == "4-10") ?? throw new Exception("4-10 missing");
            var def = level.Definition;
            Check("shipped 4-10 first-run data: seed reward CABBAGE_PULT, next 5-1, no finishesAdventure",
                def.Id == "4-10" && def.SchemaVersion == 3 && def.Reward?.EffectiveKind == "seed" &&
                def.Reward.EffectiveSeedId == "CABBAGE_PULT" && def.NextLevel == "5-1" &&
                (def.Completion?.FinishesAdventure ?? false) == false,
                $"kind={def.Reward?.EffectiveKind} seed={def.Reward?.EffectiveSeedId} next={def.NextLevel} finishes={def.Completion?.FinishesAdventure}");

            var lossProfile = WriteProfile("R175Loss", 40, false, false);
            await RunHouseEntryLossAsync(lossProfile);

            var winProfile = WriteProfile("R175Win", 40, false, true);
            var initial = ReadProfile(winProfile);
            Check("win profile starts genuine first-run: Level40, not AdventureFinished, CABBAGE_PULT locked",
                initial.Level == 40 && !initial.AdventureFinished && !initial.Unlocks.Contains("CABBAGE_PULT", StringComparer.OrdinalIgnoreCase) &&
                initial.Unlocks.Count > 30,
                $"level={initial.Level} finished={initial.AdventureFinished} hasCabbage={initial.Unlocks.Contains("CABBAGE_PULT", StringComparer.OrdinalIgnoreCase)} unlocks={initial.Unlocks.Count}");
            await RunNaturalWinAsync(data, def, winProfile);
        }
        catch (Exception exception)
        {
            Check("R175 completed without exception", false, exception.ToString());
            try { Engine.TimeScale = 0.0; } catch { }
            SummaryAndQuit();
        }
    }

    private static int AdvanceToBattle(LevelRuntime rt)
    {
        var guard = 0;
        while (rt.Phase != LevelPhase.Battle && guard++ < 50000) rt.SeekTo(rt.TimelineTick + 1);
        return guard;
    }

    private async Task RunHouseEntryLossAsync(string profilePath)
    {
        OS.SetEnvironment("PVZ_PROFILE_PATH", profilePath);
        var scene = Boot410(profilePath);
        await Frames(3);
        var rt = Fld<LevelRuntime>(scene, "_runtime");
        Check("loss-cutscene scene boots real 4-10 Intro with no fake state", rt.Phase == LevelPhase.Intro && rt.Definition.Id == "4-10" && rt.BattleTick == 0,
            $"phase={rt.Phase} battleTick={rt.BattleTick} timeline={rt.TimelineTick}");
        var guard = AdvanceToBattle(rt);
        Check("loss-cutscene scene reaches natural Battle through timeline (no chooser/forced wave)", rt.Phase == LevelPhase.Battle && rt.WaveIndex == 0 && rt.BattleTick >= 1,
            $"phase={rt.Phase} bt={rt.BattleTick} wave={rt.WaveIndex}/{rt.WaveCount} guard={guard}");
        var waveGuard = 0;
        while (rt.Phase == LevelPhase.Battle && rt.WaveIndex < 1 && waveGuard++ < 2000) rt.Step();
        var combat = rt.Bridge as IActorCombatBridge ?? throw new Exception("IActorCombatBridge missing");
        var alive = combat.SnapshotActors().Where(s => s.IsZombie && s.IsAlive).ToList();
        Check("natural first wave spawns with no forced wave fields, real living zombie present", rt.WaveIndex == 1 && rt.BattleTick == 200 && alive.Count > 0,
            $"wave={rt.WaveIndex} bt={rt.BattleTick} alive={alive.Count} guard={waveGuard}");
        if (alive.Count == 0) throw new Exception("no living first-wave zombie for house-entry test");
        var zombie = alive[0];
        var mowers = (Dictionary<int, MowerRuntime>)typeof(LevelRuntime).GetField("_mowers", Flags)!.GetValue(rt)!;
        mowers[zombie.Row].Phase = MowerPhase.Finished; // simulate the row's mower already spent
        var actorBridge = rt.Bridge as ActorSceneBridge ?? throw new Exception("ActorSceneBridge missing");
        var actor = actorBridge.TryGetActorState(zombie.Handle) ?? throw new Exception("live zombie state missing");
        actor.X = -100.5f; // real CheckForBoardEdge sees a live zombie at the edge
        var stormBeforeState = rt.StormyState; var stormBeforeCounter = rt.StormyStateCounter;
        var chompBefore = rt.Audio.CueLog.Count(c => c == "chomp");
        rt.Step();
        Check("real UpdateLoseCheck (live zombie X<=-100, spent mower) calls BeginHouseEntry; not StartHouseEntryForTest; Phase stays Battle",
            rt.HouseEntryActive && rt.Phase == LevelPhase.Battle && rt.HouseEntryTicks == 0 && rt.HouseEntryHandle == zombie.Handle && rt.HouseEntryRow == 2,
            $"active={rt.HouseEntryActive} phase={rt.Phase} ticks={rt.HouseEntryTicks} handle={rt.HouseEntryHandle}/{zombie.Handle} row={rt.HouseEntryRow}/{zombie.Row}");
        float sh1500 = -1f, sh2500 = -1f, sh3500 = -1f, sh5000 = -1f;
        int ch5090 = -1, ch5100 = -1, ch5590 = -1, ch5600 = -1;
        bool screamBefore = false, screamAt = false;
        int frame6000 = -1, frame7000 = -1, frame10990 = -1;
        int firstFlash3Ms = -1, firstFlash3Counter = -1, flash3Resets = 0, lastFlash3ResetCounter = -1;
        var prevState = rt.StormyState; var prevCounter = rt.StormyStateCounter;
        for (var i = 1; i <= 1100; i++)
        {
            rt.Step();
            var t = rt.HouseEntryTicks;
            var ch = rt.Audio.CueLog.Count(c => c == "chomp");
            if (t == 1500) sh1500 = rt.BoardShiftX;
            if (t == 2500) sh2500 = rt.BoardShiftX;
            if (t == 3500) sh3500 = rt.BoardShiftX;
            if (t == 5000) sh5000 = rt.BoardShiftX;
            if (t == 5090) ch5090 = ch;
            if (t == 5100) ch5100 = ch;
            if (t == 5590) ch5590 = ch;
            if (t == 5600) ch5600 = ch;
            if (t == 5990) screamBefore = rt.HouseEntryScreamPlayed;
            if (t == 6000) { screamAt = rt.HouseEntryScreamPlayed; frame6000 = rt.HouseEntryReanimFrame; await Shot("loss_house_entry_6000_scream"); }
            if (t == 7000) frame7000 = rt.HouseEntryReanimFrame;
            if (t == 10990) frame10990 = rt.HouseEntryReanimFrame;
            if (rt.StormyState == StormyNightState.Flash3)
            {
                if (firstFlash3Ms < 0) { firstFlash3Ms = t; firstFlash3Counter = rt.StormyStateCounter; }
                if (prevState == StormyNightState.Flash3 && rt.StormyStateCounter > prevCounter)
                {
                    flash3Resets++;
                    lastFlash3ResetCounter = rt.StormyStateCounter;
                }
            }
            prevState = rt.StormyState; prevCounter = rt.StormyStateCounter;
        }
        await Shot("loss_house_entry_11000_gameover");
        Check("real ZOMBIES_WON 11000ms pan: shift 0 at1500, mid at2500, full220 at3500 and held5000",
            MathF.Abs(sh1500) < 0.01f && sh2500 > 1f && sh2500 < 219f && MathF.Abs(sh3500 - rt.HouseEntryBoardShiftMax) < 0.01f && MathF.Abs(sh5000 - rt.HouseEntryBoardShiftMax) < 0.01f,
            $"1500={F(sh1500)} 2500={F(sh2500)} 3500={F(sh3500)} 5000={F(sh5000)} max={F(rt.HouseEntryBoardShiftMax)}");
        Check("ZOMBIES_WON chomp cues exactly at t=5100 and t=5600 (+1 each), none at5090/5590",
            ch5090 == chompBefore && ch5100 == chompBefore + 1 && ch5590 == chompBefore + 1 && ch5600 == chompBefore + 2 && rt.HouseEntryChompCount == 2,
            $"before={chompBefore} 5090={ch5090} 5100={ch5100} 5590={ch5590} 5600={ch5600} count={rt.HouseEntryChompCount}");
        Check("ZOMBIES_WON scream starts at t=6000 (flag false at5990, true at6000; ZombiesWon reanim frame0@6000, 12@7000, 23@10990)",
            !screamBefore && screamAt && rt.HouseEntryScreamPlayed && frame6000 == 0 && frame7000 == 12 && frame10990 == 23,
            $"before={screamBefore} at6000={screamAt} frames=({frame6000},{frame7000},{frame10990})");
        Check("Stormy in ZOMBIES_WON switches to FLASH_3 with counter 100..200 (source branch) during the loss cutscene",
            firstFlash3Ms > 0 && firstFlash3Ms < 11000 && firstFlash3Counter is >= 100 and <= 200 &&
            prevState == StormyNightState.Flash3 && rt.StormyStateCounter is >= 1 and <= 200 &&
            (lastFlash3ResetCounter < 0 || lastFlash3ResetCounter is >= 100 and <= 200),
            $"firstFlash3Ms={firstFlash3Ms} firstCounter={firstFlash3Counter} resets={flash3Resets} lastReset={lastFlash3ResetCounter} end={rt.StormyState}/{rt.StormyStateCounter} before={stormBeforeState}/{stormBeforeCounter}");
        Check("full 11000ms cutscene closes: ticks11000, HouseEntryActive false, Phase Lost, screen shown, no movement from extra Step; no Yeti/Zombologist award in first-run loss",
            rt.HouseEntryTicks == 11000 && !rt.HouseEntryActive && rt.Phase == LevelPhase.Lost && rt.HouseEntryScreenShown && !rt.ZombologistAwarded && !rt.KilledYeti && rt.ZombologistAwardCount == 0,
            $"ticks={rt.HouseEntryTicks} active={rt.HouseEntryActive} phase={rt.Phase} screen={rt.HouseEntryScreenShown} zombo={rt.ZombologistAwarded}/{rt.ZombologistAwardCount} killedYeti={rt.KilledYeti}");
        var lostTick = rt.Tick; rt.Step();
        Check("after Lost further rt.Step is a no-op (no state mutates past the 11000ms screen)", rt.Phase == LevelPhase.Lost && rt.Tick == lostTick && rt.HouseEntryTicks == 11000,
            $"phase={rt.Phase} tick={rt.Tick}/{lostTick} ms={rt.HouseEntryTicks}");
        scene.QueueFree(); await Frames(3);
    }

    private static IEnumerable<(int X, int Y)> CandidateCells(string seedId)
    {
        if (seedId == "LILY_PAD")
        {
            foreach (var y in new[] { 2, 3 })
                foreach (var x in new[] { 6, 5, 4, 3 })
                    yield return (x, y);
            yield break;
        }
        if (seedId == "SEA_SHROOM")
        {
            foreach (var y in new[] { 2, 3 })
                foreach (var x in new[] { 8, 7, 2, 1, 0, 3, 4, 5, 6 })
                    yield return (x, y);
            yield break;
        }
        if (seedId == "PUMPKIN")
        {
            foreach (var y in new[] { 0, 1, 4, 5, 2, 3 })
                foreach (var x in new[] { 4, 5, 3, 6, 2, 7, 1, 8, 0 })
                    yield return (x, y);
            yield break;
        }
        foreach (var y in new[] { 0, 1, 4, 5 })
            foreach (var x in new[] { 4, 5, 3, 6, 2, 7, 1, 8, 0 })
                yield return (x, y);
    }

    private static void PlantAvailableCards(LevelRuntime rt, ref int planted, ref int attempts)
    {
        for (var round = 0; round < 30; round++)
        {
            var did = false;
            for (var slot = 0; slot < rt.BattleCards.Count; slot++)
            {
                var card = rt.BattleCards[slot];
                if (!card.FromConveyor || card.OffsetX > 0.01f) continue;
                foreach (var cell in CandidateCells(card.SeedId))
                {
                    attempts++;
                    if (rt.TryPlant(slot, cell.X, cell.Y))
                    {
                        planted++;
                        did = true;
                        break;
                    }
                }
                if (did) break;
            }
            if (!did) break;
        }
    }

    private async Task RunNaturalWinAsync(GameData data, LevelDefinition def, string winProfile)
    {
        OS.SetEnvironment("PVZ_PROFILE_PATH", winProfile);
        var scene = Boot410(winProfile);
        await Frames(3);
        var rt = Fld<LevelRuntime>(scene, "_runtime");
        Check("win E2E boots shipped 4-10 Intro (no shortcut): Phase Intro, TimelineTick0, Stormy Flash2/100",
            rt.Phase == LevelPhase.Intro && rt.TimelineTick == 0 && rt.StormyState == StormyNightState.Flash2 && rt.StormyStateCounter == 100,
            $"phase={rt.Phase} timeline={rt.TimelineTick} storm={rt.StormyState}/{rt.StormyStateCounter}");
        var guard = AdvanceToBattle(rt);
        await Frames(2);
        Check("4-10 reaches natural Battle via timeline only: BattleTick1, WaveCount20 waveIndex0, wcd199/200, conveyor active cards0; no WaveIndex/countdown writes",
            rt.Phase == LevelPhase.Battle && rt.BattleTick == 1 && rt.WaveCount == 20 && rt.WaveIndex == 0 && rt.WaveCountdown == 199 && rt.WaveCountdownStart == 200 &&
            rt.IsConveyorActive && rt.BattleCards.Count == 0 && rt.Definition.Id == "4-10",
            $"phase={rt.Phase} bt={rt.BattleTick} wave={rt.WaveIndex}/{rt.WaveCount} wcd={rt.WaveCountdown}/{rt.WaveCountdownStart} cards={rt.BattleCards.Count} guard={guard}");

        var combat = rt.Bridge as IActorCombatBridge ?? throw new Exception("IActorCombatBridge missing");
        var waveTicks = new List<int>();
        var killsByWave = new int[21];
        var lastWave = 0;
        var kills = 0; var planted = 0; var attempts = 0; var loop = 0; var sawAlive = false; var maxAlive = 0;
        var maxLoops = 120000;
        while (rt.Phase == LevelPhase.Battle && !rt.LevelAwardActive && loop++ < maxLoops)
        {
            rt.Step();
            if (rt.WaveIndex > lastWave)
            {
                while (lastWave < rt.WaveIndex && waveTicks.Count < 40)
                {
                    lastWave++;
                    waveTicks.Add(rt.BattleTick);
                }
            }
            if ((loop % 10) == 0 && !rt.LevelAwardActive) PlantAvailableCards(rt, ref planted, ref attempts);
            if (rt.AliveEnemyZombieCount > 0 && !rt.LevelAwardActive)
            {
                var alive = combat.SnapshotActors().Where(s => s.IsZombie && s.IsAlive).ToList();
                if (alive.Count > 0) { sawAlive = true; maxAlive = Math.Max(maxAlive, alive.Count); }
                foreach (var zombie in alive)
                {
                    if (combat.KillActorWithLoot(zombie.Handle))
                    {
                        kills++;
                        killsByWave[Math.Clamp(rt.WaveIndex, 0, 20)]++;
                    }
                }
            }
        }
        var trace = rt.BattleOrderTrace;
        var waveTraces = trace.Where(t => t.StartsWith("wave", StringComparison.Ordinal)).ToList();
        var conveyorTraces = trace.Where(t => t.StartsWith("conveyor:", StringComparison.Ordinal)).ToList();
        var livePlants = combat.SnapshotActors().Count(s => s.IsPlant && s.IsAlive);
        Check("natural 20-wave battle finishes at real seed-packet drop: Phase Battle, waveIndex20/20, alive0, pending0, LevelAwardActive, loop under limit",
            rt.Phase == LevelPhase.Battle && rt.LevelAwardActive && rt.WaveIndex == 20 && rt.WaveCount == 20 && rt.AliveEnemyZombieCount == 0 && rt.PendingWaveSpawnCount == 0 && loop < maxLoops,
            $"phase={rt.Phase} awardActive={rt.LevelAwardActive} wave={rt.WaveIndex}/{rt.WaveCount} alive={rt.AliveEnemyZombieCount} pending={rt.PendingWaveSpawnCount} loop={loop} bt={rt.BattleTick}");
        Check("all 20 waves spawned naturally (no forced fields): 20 wave-index increases, first at BattleTick200, ticks monotonic, trace has wave0..wave19",
            waveTicks.Count == 20 && waveTicks[0] == 200 && waveTicks.Zip(waveTicks.Skip(1), (a, b) => b > a).All(ok => ok) && waveTraces.Count == 20 &&
            Enumerable.Range(0, 20).All(i => waveTraces.Any(t => t.StartsWith("wave" + i + "@", StringComparison.Ordinal))),
            $"waveTicks=[{string.Join(",", waveTicks)}] waveTraces={waveTraces.Count} waveTraceTail=[{string.Join(",", waveTraces.Skip(Math.Max(0, waveTraces.Count - 4)))}] bt={rt.BattleTick}");
        Check("alive enemies were actually present and killed through real IActorCombatBridge.KillActorWithLoot damage; every wave 1..20 has kills; sawAlive, Phase still Battle",
            sawAlive && kills > 0 && Enumerable.Range(1, 20).All(i => killsByWave[i] > 0) && rt.Phase == LevelPhase.Battle,
            $"sawAlive={sawAlive} maxAlive={maxAlive} kills={kills} killsByWave=[{string.Join(",", killsByWave.Skip(1))}] phase={rt.Phase}");
        Check("real conveyor spawned cards and real LevelRuntime.TryPlant planted plants; conveyor trace exists and live plants remain",
            conveyorTraces.Count > 0 && planted > 0 && livePlants > 0 && attempts >= planted && rt.BattleCards.Any(c => c.FromConveyor),
            $"conveyorTraces={conveyorTraces.Count} planted={planted} attempts={attempts} livePlants={livePlants} remainingBelt={rt.BattleCards.Count} firstConveyor=[{conveyorTraces.FirstOrDefault()}]");
        var lastZx = Fld<float>(rt, "_lastZombieX"); var lastZy = Fld<float>(rt, "_lastZombieY");
        Check("last zombie death → WinLevel real COIN_FINAL_SEED_PACKET for CABBAGE_PULT at last zombie rect centre; no harvest/reset/skip",
            rt.LevelAwardActive && rt.LevelAwardKind == "seed" && rt.LevelAwardSeedId == "CABBAGE_PULT" && ReferenceEquals(rt.LevelAwardReward, rt.Definition.Reward) &&
            MathF.Abs(rt.LevelAwardX - (lastZx + 40f)) < 0.01f && MathF.Abs(rt.LevelAwardY - (lastZy + 20f)) < 0.01f && !rt.LevelAwardCollecting && !rt.LevelAwardLanded,
            $"kind={rt.LevelAwardKind} seed={rt.LevelAwardSeedId} active={rt.LevelAwardActive} landed={rt.LevelAwardLanded} pos=({F(rt.LevelAwardX)},{F(rt.LevelAwardY)}) exp=({F(lastZx + 40f)},{F(lastZy + 20f)})");
        await Shot("win_01_final_seed_packet_drop");

        var fallGuard = 0;
        while (!rt.LevelAwardLanded && fallGuard++ < 800 && rt.LevelAwardActive) rt.Step();
        var hit = (Rect2)CallInstance(scene, "LevelAwardHitRect")!;
        Check("FINAL_SEED_PACKET lands naturally and stays active in Battle; real logical hit rectangle is non-empty and contains packet centre",
            rt.LevelAwardLanded && rt.LevelAwardActive && rt.Phase == LevelPhase.Battle && hit.Size.X > 0 && hit.Size.Y > 0 && hit.HasPoint(new Vector2(rt.LevelAwardX + 30f, rt.LevelAwardY + 30f)),
            $"landed={rt.LevelAwardLanded} fallGuard={fallGuard} pos=({F(rt.LevelAwardX)},{F(rt.LevelAwardY)}) hit={hit}");
        await Shot("win_02_final_seed_packet_landed");

        var audio = rt.Audio;
        var cuesBefore = audio.CueLog.Count;
        // In 16:9 the centered 800x600 LevelScene Control is at Position.X=+WsOffsetX; raw _Input
        // button.Position is viewport space, while hit rects stay content-local. Convert explicitly.
        await Click(hit.GetCenter() + scene.Position);
        var newCues = audio.CueLog.Skip(cuesBefore).ToList();
        Check("real mouse click on landed FINAL_SEED_PACKET starts CollectLevelAward: collecting true, Phase Battle, seedlift+tap2 cues logged",
            rt.LevelAwardCollecting && rt.LevelAwardActive && rt.Phase == LevelPhase.Battle &&
            newCues.Any(c => c.Contains("seedlift", StringComparison.OrdinalIgnoreCase)) && newCues.Any(c => c.Contains("tap2", StringComparison.OrdinalIgnoreCase)),
            $"collecting={rt.LevelAwardCollecting} active={rt.LevelAwardActive} cues=[{string.Join(",", newCues)}]");

        var wonAt = -1;
        for (var t = 1; t <= 650; t++)
        {
            rt.Step();
            if (rt.Phase == LevelPhase.Won) { wonAt = t; break; }
        }
        Check("seed packet collection runs the full 600-tick white fade → Phase.Won with award inactive; no early/fake completion",
            wonAt == 600 && rt.Phase == LevelPhase.Won && !rt.LevelAwardActive && !rt.LevelAwardCollecting && rt.AwardScreenTicks == 0,
            $"wonAt={wonAt} phase={rt.Phase} active={rt.LevelAwardActive} collecting={rt.LevelAwardCollecting} awardTicks={rt.AwardScreenTicks}");

        await Frames(6);
        var saved = ReadProfile(winProfile);
        var persisted = Fld<bool>(scene, "_awardCompletionPersisted");
        Check("4-10 completion persisted immediately on Won: profile Level40→41, unlocks CABBAGE_PULT added once, AdventureFinished stays false, next5-1",
            persisted && saved.Level == 41 && saved.Unlocks.Contains("CABBAGE_PULT", StringComparer.OrdinalIgnoreCase) &&
            !saved.AdventureFinished && (def.Completion?.FinishesAdventure ?? false) == false &&
            saved.Unlocks.Count(u => string.Equals(u, "CABBAGE_PULT", StringComparison.OrdinalIgnoreCase)) == 1,
            $"persisted={persisted} level={saved.Level} hasCabbage={saved.Unlocks.Contains("CABBAGE_PULT", StringComparer.OrdinalIgnoreCase)} unlocks={saved.Unlocks.Count} finished={saved.AdventureFinished}");
        Check("win-state achievements are honest first-run: no Yeti, KilledYeti false, ZombologistAwarded false/count0; award still CABBAGE_PULT (not Taco/silver)",
            !rt.KilledYeti && !rt.ZombologistAwarded && rt.ZombologistAwardCount == 0 && rt.LevelAwardSeedId == "CABBAGE_PULT",
            $"killedYeti={rt.KilledYeti} zombo={rt.ZombologistAwarded}/{rt.ZombologistAwardCount} seed={rt.LevelAwardSeedId}");

        for (var i = 0; i < 220; i++) rt.Step();
        await Frames(2);
        var screenLayer = scene.GetType().GetField("_awardScreenLayer", Flags)!.GetValue(scene) as CanvasItem;
        var fadeLayer = scene.GetType().GetField("_awardScreenFadeLayer", Flags)!.GetValue(scene) as CanvasItem;
        var loc = Fld<LevelLocalization>(scene, "_loc");
        var title = (string)(typeof(LevelScene).GetMethod("AwardTitleFor", Flags)!.Invoke(null, new object?[] { loc, def.Reward }) ?? string.Empty);
        var name = (string)(typeof(LevelScene).GetMethod("AwardItemNameFor", Flags)!.Invoke(null, new object?[] { loc, def.Reward! }) ?? string.Empty);
        var desc = (string)(typeof(LevelScene).GetMethod("AwardItemDescriptionFor", Flags)!.Invoke(null, new object?[] { loc, def.Reward! }) ?? string.Empty);
        var button = (string)(typeof(LevelScene).GetMethod("AwardNextLevelLabelFor", Flags)!.Invoke(null, new object?[] { loc, def.Reward }) ?? string.Empty);
        var awardSeed = (string?)typeof(LevelScene).GetProperty("AwardSeedId", Flags)?.GetValue(scene) ?? string.Empty;
        var plantName = (string)(typeof(LevelScene).GetMethod("AwardPlantNameFor", Flags)!.Invoke(null, new object?[] { loc, "CABBAGE_PULT" }) ?? string.Empty);
        Check("real 4-10 AwardScreen: visible after fade-in, AwardSeedId CABBAGE_PULT, title NEW PLANT, description nonempty, button NEXT LEVEL!",
            rt.Phase == LevelPhase.Won && rt.AwardScreenTicks >= 180 && screenLayer?.Visible == true && fadeLayer?.Visible == false &&
            string.Equals(awardSeed, "CABBAGE_PULT", StringComparison.OrdinalIgnoreCase) && plantName.Contains("cabbage", StringComparison.OrdinalIgnoreCase) &&
            title.Contains("NEW PLANT", StringComparison.OrdinalIgnoreCase) && desc.Length > 0 && button.Contains("NEXT LEVEL", StringComparison.OrdinalIgnoreCase),
            $"ticks={rt.AwardScreenTicks} layer={screenLayer?.Visible} fade={fadeLayer?.Visible} seed={awardSeed} plantName='{plantName}' namedItem='{name}' title='{title}' desc='{desc}' button='{button}'");
        await Shot("win_03_award_cabbage_pult");

        var primary = (Rect2)typeof(LevelScene).GetMethod("AwardPrimaryRectFor", Flags)!.Invoke(null, new object?[] { def.Reward })!;
        await Click(primary.GetCenter() + scene.Position);
        await Frames(4);
        var transition = StartupTransition.Instance;
        var next510 = data.Levels.FirstOrDefault(l => l.Definition.Id == "5-1")?.Definition;
        var unsupported = LevelSceneRoute.GetUnsupportedReason(next510, data);
        Check("real NEXT LEVEL click requests next route 5-1: _awardNextLevelRequested true, id5-1, savedLevel41, selfTest false, StartupTransition pending5-1",
            Fld<bool>(scene, "_awardNextLevelRequested") && Fld<string>(scene, "_awardNextLevelId") == "5-1" && Fld<int>(scene, "_awardSavedLevel") == 41 &&
            !Fld<bool>(scene, "_selfTest") && !scene.IsAwardStoreOpen && transition != null && transition.IsTransitioning && transition.PendingLevelId == "5-1",
            $"requested={Fld<bool>(scene, "_awardNextLevelRequested")} next='{Fld<string>(scene, "_awardNextLevelId")}' saved={Fld<int>(scene, "_awardSavedLevel")} selftest={Fld<bool>(scene, "_selfTest")} transitioning={transition?.IsTransitioning} pending='{transition?.PendingLevelId}'");
        Check("R50: next 5-1 is now implemented/routed (v3 capability.levelScene=true); not pending/rebuild",
            LevelSceneRoute.IsImplemented("5-1", data) && !LevelSceneRoute.IsPendingMigration("5-1", data) && unsupported is null,
            $"implemented={LevelSceneRoute.IsImplemented("5-1", data)} reason='{unsupported ?? "<null>"}'");

        var observer = new R175NotMigratedObserver { Name = "R175NotMigratedObserver" };
        GetTree().Root.AddChild(observer);
        await Frames(1);
        Engine.MaxFps = 60;
        Engine.TimeScale = 1.0;
        // Return: StartupTransition's real ChangeSceneToFile will free this probe; the root-level observer survives and finishes.
    }
}

/// <summary>Survives the real Continue ChangeSceneToFile and verifies the real routed 5-1 Intro/roof runtime (R50).</summary>
public partial class R175NotMigratedObserver : Node
{
    private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;
    private bool _started;
    private double _waited;
    private int _waitedFrames;

    private async Task Frames(int n)
    {
        for (var i = 0; i < n; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    public override void _Process(double delta)
    {
        if (_started) return;
        _waited += delta; _waitedFrames++;
        var tree = GetTree();
        if (tree.CurrentScene is LevelScene scene)
        {
            _started = true;
            _ = RunAsync(scene);
            return;
        }
        if (_waited > 30.0)
        {
            _started = true;
            R175EndToEndProbe.Check("real StartupTransition delivered the next 5-1 LevelScene within 30s", false,
                $"current={tree.CurrentScene?.Name} frames={_waitedFrames} waited={_waited:F1}");
            R175EndToEndProbe.SummaryAndQuit();
        }
    }

    private async Task RunAsync(LevelScene scene)
    {
        try
        {
            await Frames(3);
            var tr = StartupTransition.Instance;
            for (var i = 0; i < 300 && tr != null && tr.IsTransitioning; i++) await Frames(1);
            var levelId = (string)typeof(LevelScene).GetField("_levelId", Flags)!.GetValue(scene)!;
            var notMigrated = (bool)typeof(LevelScene).GetField("_notMigrated", Flags)!.GetValue(scene)!;
            var rt = typeof(LevelScene).GetField("_runtime", Flags)!.GetValue(scene);
            var data = GameDataLoader.LoadEmbedded();
            var next510 = data.Levels.FirstOrDefault(l => l.Definition.Id == "5-1")?.Definition;
            var reason = LevelSceneRoute.GetUnsupportedReason(next510, data);
            var layer = scene.GetNodeOrNull("NotMigratedLayer");
            R175EndToEndProbe.Check("real Continue → ChangeSceneToFile loaded actual new LevelScene for next 5-1 (current scene is LevelScene)",
                scene.GetTree().CurrentScene == scene && levelId == "5-1",
                $"current={GetTree().CurrentScene?.Name}/{GetTree().CurrentScene?.GetType().Name} id={levelId} waitedFrames={_waitedFrames}");
            var nextRuntime = rt as LevelRuntime;
            R175EndToEndProbe.Check("R50: next 5-1 boots a real LevelRuntime (roof 5-1, Phase Intro/Chooser/Battle, not _notMigrated), no rebuild layer",
                !notMigrated && layer == null && nextRuntime != null && LevelSceneRoute.IsImplemented("5-1", data) && reason is null &&
                nextRuntime.Plan.Id == "5-1" && nextRuntime.Plan.Terrain == TerrainKind.Roof &&
                nextRuntime.Phase is LevelPhase.Intro or LevelPhase.Chooser or LevelPhase.Battle,
                $"id={levelId} notMigrated={notMigrated} layer={(layer != null)} runtime={(rt == null ? "null" : rt.GetType().Name)} implemented={LevelSceneRoute.IsImplemented("5-1", data)} reason='{reason ?? "<null>"}' phase={(nextRuntime != null ? nextRuntime.Phase.ToString() : "null")} terrain={(nextRuntime != null ? nextRuntime.Plan.Terrain.ToString() : "null")}");
            await Frames(2);
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            var img = GetViewport().GetTexture()?.GetImage();
            if (img != null)
            {
                var path = Path.Combine(R175EndToEndProbePath(), R175Tag() + "_win_04_next_51_real_intro.png");
                var e = img.SavePng(path);
                R175EndToEndProbe.Check("capture real 5-1 Intro/roof LevelScene after Continue", e == Error.Ok && File.Exists(path), path);
            }
            else R175EndToEndProbe.Check("capture real 5-1 Intro/roof LevelScene after Continue", false, "null viewport image");
        }
        catch (Exception ex)
        {
            R175EndToEndProbe.Check("5-1 observer finished without exception", false, ex.ToString());
        }
        R175EndToEndProbe.SummaryAndQuit();
    }

    private static string R175EndToEndProbePath()
    {
        // static probe fields are private; expose the paths via reflection-free helper methods on probe.
        return R175EndToEndProbe.OutDir;
    }

    private static string R175Tag() => R175EndToEndProbe.TagName;
}
