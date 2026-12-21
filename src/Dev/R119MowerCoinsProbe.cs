using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Threading.Tasks;
using Godot;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.Level;
using PVZGodotZP.Presentation.Actors;
using PVZGodotZP.UI.Menus;

namespace PVZGodotZP.Dev;

/// <summary>
/// r119 real-window probe for the original Board::UpdateLevelEndSequence mower -> gold coin
/// payout (PvZ-Portable Board.cpp:1757-1799, 1836-1944; Coin.cpp:363-368).
///   A. locked gate: fresh 1-7 profile (coinDropEnabled=false) -> award fade reaches Won but
///      no mower coin is spawned, mowers stay idle, wallet stays 0.
///   B. unlocked + bought POOL_CLEANER: fresh 3-1 profile; one land mower + one PoolCleaner
///      are triggered (excluding them); the 4 untriggered mowers (incl. PoolCleaner row 3)
///      become GOLD coins at x+40,y+40 sixty ticks per 40 ticks starting at fade tick 200,
///      bottom row first, pitch steps 2..5, credited 5 each on flight arrival, before the
///      AwardScreen (Phase.Won) at tick 600.
///   C. unlocked old-save profile WITHOUT StorePurchases: rows 2/3 are ordinary mowers, all
///      6 untriggered mowers paid (30 internal), pitch 0..5, no crash/defaults safe.
///   D. 2-10 (unlocked conveyor level) 6 mowers -> 30 coins, Award screen intact.
///   E. pause during the fade freezes the schedule (AdvanceRuntime gate).
/// </summary>
public partial class R119MowerCoinsProbe : Node2D
{
    private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;
    private string _outDir = "work/r119-mower-coins/runs/probe";
    private string _tag = "43";
    private int _passed, _failed;
    private static string F(float v) => v.ToString("0.#####", System.Globalization.CultureInfo.InvariantCulture);
    private static string V(Vector2 v) => "(" + F(v.X) + "," + F(v.Y) + ")";

    private void Check(string name, bool ok, string detail = "")
    {
        if (ok) _passed++; else _failed++;
        GD.Print((ok ? "R119 PASS " : "R119 FAIL ") + name + (detail.Length > 0 ? " detail=" + detail : ""));
    }

    private async Task Frames(int n)
    {
        for (var i = 0; i < n; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    public override void _Ready()
    {
        Engine.TimeScale = 0.0; // real window, explicit runtime.Step only (same as r118 probes)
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
    private static object? Call(object o, string name, params object[] a) =>
        o.GetType().GetMethod(name, Flags, null, a.Select(x => x.GetType()).ToArray(), null)?.Invoke(o, a);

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

    private string ProfilePath(string name) => Path.Combine(_outDir, "profiles", _tag + "_" + name + ".json");

    /// <summary>Legacy single-profile JSON (migrates on load). When poolCleaner is null the
    /// StorePurchases map is omitted entirely (old save without the registry).</summary>
    private string WriteProfile(string name, string levelId, int level, IReadOnlyList<string> unlocks,
        bool? poolCleaner)
    {
        var payload = new Dictionary<string, object?>
        {
            ["Name"] = name, ["Language"] = "zh-Hans", ["Level"] = level,
            ["Unlocks"] = unlocks.ToList(),
        };
        if (poolCleaner is { } bought)
        {
            payload["AdventureFinished"] = false;
            payload["Purchases"] = 0;
            payload["StorePurchases"] = new Dictionary<string, int> { ["POOL_CLEANER"] = bought ? 1 : 0 };
        }
        Directory.CreateDirectory(Path.GetDirectoryName(ProfilePath(name))!);
        var path = ProfilePath(name);
        File.WriteAllText(path, JsonSerializer.Serialize(payload));
        return path;
    }

    private static void ConfirmThroughScene(LevelScene scene, IReadOnlyList<string> picks)
    {
        var confirm = typeof(LevelScene).GetMethod("ConfirmChooser", Flags, null, new[] { typeof(IReadOnlyList<string>) }, null)!;
        confirm.Invoke(scene, new object[] { picks });
        typeof(LevelScene).GetMethod("AdvanceChooserForTest", Flags)!.Invoke(scene, new object[] { 200 });
    }

    /// <summary>Pump intro/chooser/lawn/ready to Battle (same loop as the r118 probes). Chooser
    /// picks the first required seeds of the policy pool; a frozen Dave timeline is skipped.</summary>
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
                typeof(LevelRuntime).GetMethod("DevSkipDaveToIdle", Flags)?.Invoke(rt, null);
        }
        await Frames(2);
        return rt.Phase == LevelPhase.Battle;
    }

    private async Task<(LevelScene scene, LevelRuntime rt)> Boot(string profilePath, string levelId)
    {
        OS.SetEnvironment("PVZ_PROFILE_PATH", profilePath);
        var packed = GD.Load<PackedScene>("res://src/Scenes/LevelScene.tscn") ?? throw new Exception("LevelScene missing");
        var scene = packed.Instantiate<LevelScene>();
        typeof(LevelScene).GetField("_levelId", Flags)!.SetValue(scene, levelId);
        AddChild(scene);
        await Frames(3);
        var rt = Fld<LevelRuntime>(scene, "_runtime");
        return (scene, rt);
    }

    private static int CountUntriggered(LevelRuntime rt) =>
        rt.Plan.PlayableRows.Count(r => rt.MowerPhaseFor(r) is MowerPhase.Hidden or MowerPhase.Intro or MowerPhase.Idle);
    private static string PhaseMap(LevelRuntime rt) =>
        string.Join(",", rt.Plan.PlayableRows.Select(r => r + ":" + rt.MowerPhaseFor(r) + (rt.MowerIsPoolCleaner(r) ? "(pc)" : "")));

    private static int RowY(LevelRuntime rt, int row) => (int)BoardGeometry.GridToPixelY(0, row, rt.Plan.Terrain) + 23;

    // ------------------------------------------------------------------ A. locked gate
    private async Task RunLockedAsync()
    {
        var data = GameDataLoader.LoadEmbedded();
        var def = data.GetLevel(7).Definition; // 1-7: normal 5-row day level, coinDropEnabled=false
        var profile = WriteProfile("r119_locked_" + _tag, "1-7", 7, Array.Empty<string>(), null);
        var (scene, rt) = await Boot(profile, "1-7");
        try
        {
            var battle = await PumpToBattle(scene, rt);
            Check("A 1-7 fresh profile reaches Battle", battle && rt.Phase == LevelPhase.Battle, PhaseMap(rt));
            Check("A locked gate: Definition.CoinDropEnabled=false, runtime CanDropLoot=false, MowerCoinsArmed=false",
                !rt.Definition.CoinDropEnabled && !rt.CanDropLoot && !rt.MowerCoinsArmed,
                $"coinDropEnabled={rt.Definition.CoinDropEnabled} canDropLoot={rt.CanDropLoot}");
            var phaseBefore = PhaseMap(rt);
            var mowerCount = CountUntriggered(rt);
            Check("A all mowers untriggered and idle before the win", mowerCount == 5, $"count={mowerCount} {phaseBefore}");
            var audio = Fld<LevelAudioBridge>(scene, "_audio");
            var pointsBefore = audio.CueLog.Count(c => c == "sfx:points.ogg");
            var started = rt.StartLevelAwardForTest(400f, 240f);
            var collected = rt.CollectLevelAward();
            Check("A 1-7 reward packet starts and is collected (normal award flow intact)", started && collected && rt.LevelAwardCollecting,
                $"started={started} collected={collected} collecting={rt.LevelAwardCollecting}");
            Check("A locked gate disarmed the mower schedule (counter 0, not armed)", !rt.MowerCoinsArmed && rt.MowerCoinScheduleCounter == 0,
                $"armed={rt.MowerCoinsArmed} counter={rt.MowerCoinScheduleCounter}");
            var wallet0 = rt.WalletCoins;
            for (var t = 1; t <= 250; t++) rt.Step();
            Check("A 250 fade ticks: zero mower coins, all mowers still idle, no points cue, wallet unchanged",
                rt.MowerCoinsSpawned == 0 && CountUntriggered(rt) == mowerCount && PhaseMap(rt) == phaseBefore &&
                rt.Coins.Count == 0 && rt.WalletCoins == wallet0 &&
                audio.CueLog.Count(c => c == "sfx:points.ogg") == pointsBefore,
                $"spawned={rt.MowerCoinsSpawned} coins={rt.Coins.Count} wallet={rt.WalletCoins} audioPoints={audio.CueLog.Count(c => c == "sfx:points.ogg") - pointsBefore} {PhaseMap(rt)}");
            var wonAt = -1;
            for (var t = 251; t <= 700; t++)
            {
                rt.Step();
                if (rt.Phase == LevelPhase.Won && wonAt < 0) { wonAt = t; break; }
            }
            Check("A locked gate: award fade still reaches Phase.Won at collect tick 600 (normal award timing intact)",
                rt.Phase == LevelPhase.Won && wonAt == 600 && rt.AwardScreenTicks == 0, $"wonAt={wonAt} phase={rt.Phase} ticks={rt.AwardScreenTicks}");
            Check("A locked gate: no mower coin ever spawned; all mowers remain idle; wallet/coins still 0",
                rt.MowerCoinsSpawned == 0 && CountUntriggered(rt) == mowerCount && PhaseMap(rt) == phaseBefore &&
                rt.WalletCoins == 0 && rt.CoinsCollected == 0 && rt.Coins.Count == 0,
                $"spawned={rt.MowerCoinsSpawned} wallet={rt.WalletCoins} {PhaseMap(rt)}");
            await Frames(6);
            var persisted = Fld<bool>(scene, "_awardCompletionPersisted");
            var savedLevel = Fld<int>(scene, "_awardSavedLevel");
            Check("A locked gate: completion persisted normally (Level 8, reward seed unlocked, wallet stays 0)",
                persisted && savedLevel == 8 && rt.WalletCoins == 0 && rt.Definition.Reward!.HasDrop,
                $"persisted={persisted} savedLevel={savedLevel} rewardSeed={rt.Definition.Reward!.EffectiveSeedId} wallet={rt.WalletCoins}");
            for (var i = 0; i < 220; i++) rt.Step(); // AwardScreen::Draw fades in over 180 ticks
            await Frames(2);
            await Shot("A_locked_1-7_awardscreen_no_mower_coins");
        }
        finally
        {
            scene.QueueFree(); await Frames(3);
        }
    }

    // ------------------------------------------------------------------ B/C/D generic unlocked fade
    private sealed record SpawnInfo(int Tick, int Row, int Id, CoinToken Coin, int PitchSteps, float PitchScale, int MowerX, int ExpectedX, int ExpectedY, int WalletBefore, int CoinsBefore, int PointsCueBefore);

    /// <summary>Drives the real award fade tick by tick and records every mower coin spawn and
    /// every wallet credit. Returns the list of spawns + per-tick states for assertions.</summary>
    private async Task<List<SpawnInfo>> DriveFadeAsync(LevelScene scene, LevelRuntime rt, List<(int Tick, int Wallet, int CoinCount, int Spawned)> trace)
    {
        var audio = Fld<LevelAudioBridge>(scene, "_audio");
        var spawns = new List<SpawnInfo>();
        var mowersXBefore = rt.Plan.PlayableRows.ToDictionary(r => r, r => rt.MowerX(r));
        var lastSpawned = rt.MowerCoinsSpawned;
        var startPhase = rt.Phase;
        for (var t = 1; t <= 700; t++)
        {
            var phaseBefore = rt.Phase;
            var coinsBefore = rt.Coins.Count;
            var walletBefore = rt.WalletCoins;
            var spawnedBefore = rt.MowerCoinsSpawned;
            var cueBefore = audio.CueLog.Count(c => c == "sfx:points.ogg");
            // Snapshot the candidate mower (idle) coordinates BEFORE the tick: x for the coin
            // position must be the value just before the mower is removed.
            var expectedRowBefore = rt.Plan.PlayableRows.Where(r => rt.MowerPhaseFor(r) is MowerPhase.Idle).OrderByDescending(r => r).Cast<int?>().FirstOrDefault();
            rt.Step();
            trace.Add((t, rt.WalletCoins, rt.Coins.Count, rt.MowerCoinsSpawned));
            if (rt.MowerCoinsSpawned > spawnedBefore)
            {
                var coin = rt.Coins.Count > 0 ? rt.Coins[rt.Coins.Count - 1] : default;
                var row = rt.LastMowerCoinRow;
                var expectedX = (int)(mowersXBefore[row] + 40f) - 10;
                var expectedY = RowY(rt, row) + 40 - 8;
                var cueAfter = audio.CueLog.Count(c => c == "sfx:points.ogg");
                spawns.Add(new SpawnInfo(t, row, coin.Id, coin, rt.LastMowerCoinPitchSteps, rt.LastMowerCoinPitchScale,
                    (int)mowersXBefore[row], expectedX, expectedY, walletBefore, coinsBefore, cueAfter - cueBefore));
            }
        }
        return spawns;
    }

    private async Task RunUnlockedPoolCleanerAsync()
    {
        var data = GameDataLoader.LoadEmbedded();
        var unlocks = data.GetLevel(21).Definition.SeedBank.Chooser!.Pool.ToList();
        var profile = WriteProfile("r119_bought_" + _tag, "3-1", 21, unlocks, true);
        var (scene, rt) = await Boot(profile, "3-1");
        try
        {
            var battle = await PumpToBattle(scene, rt);
            Check("B 3-1 bought-POOL_CLEANER profile reaches Battle", battle && rt.Phase == LevelPhase.Battle, PhaseMap(rt));
            Check("B PoolCleanerOwned=true; rows 2,3 are PoolCleaner; rows 0,1,4,5 ordinary mowers; all idle",
                rt.PoolCleanerOwned && rt.MowerIsPoolCleaner(2) && rt.MowerIsPoolCleaner(3) &&
                !rt.MowerIsPoolCleaner(0) && !rt.MowerIsPoolCleaner(1) && !rt.MowerIsPoolCleaner(4) && !rt.MowerIsPoolCleaner(5) &&
                CountUntriggered(rt) == 6, PhaseMap(rt));

            // Trigger land mower row 0 and PoolCleaner row 2 through the real overlap path.
            var z0 = rt.SpawnZombieAtForTest("Z_01", -10f, 0);
            var g0 = 0; while (g0++ < 60 && rt.MowerPhaseFor(0) == MowerPhase.Idle) rt.Step();
            var z2 = rt.SpawnZombieAtForTest("Z_01", -10f, 2);
            var g2 = 0; while (g2++ < 90 && rt.MowerPhaseFor(2) == MowerPhase.Idle) rt.Step();
            Check("B real overlap triggers land mower row0 and PoolCleaner row2 (both Running, kills>=1)",
                z0 && z2 && rt.MowerPhaseFor(0) == MowerPhase.Running && rt.MowerPhaseFor(2) == MowerPhase.Running &&
                rt.MowerKills(0) >= 1 && rt.MowerKills(2) >= 1,
                $"row0={rt.MowerPhaseFor(0)}/kills={rt.MowerKills(0)} row2={rt.MowerPhaseFor(2)}/kills={rt.MowerKills(2)} {PhaseMap(rt)}");
            var expectedUntriggered = CountUntriggered(rt);
            Check("B after two triggered mowers only 4 untriggered remain (rows 1,3,4,5)", expectedUntriggered == 4, PhaseMap(rt));

            var audio = Fld<LevelAudioBridge>(scene, "_audio");
            var cueStart = audio.CueLog.Count;
            var awardStarted = rt.StartLevelAwardForTest(400f, 260f);
            var collected = rt.CollectLevelAward();
            Check("B reward packet starts + CollectLevelAward accepted once (tick 0)", awardStarted && collected && rt.LevelAwardCollecting &&
                rt.MowerCoinsArmed && rt.MowerCoinScheduleCounter == 200 && rt.MowerCoinsSpawned == 0,
                $"armed={rt.MowerCoinsArmed} counter={rt.MowerCoinScheduleCounter}");
            Check("B repeated CollectLevelAward is rejected (no double arming/spawn)", !rt.CollectLevelAward() && rt.MowerCoinScheduleCounter == 200);

            // ---- exact-per-tick trace to tick 205: first coin exactly on the 200th fade tick.
            var trace = new List<(int Tick, int Wallet, int CoinCount, int Spawned)>();
            var spawns = new List<SpawnInfo>();
            var walletAtStart = rt.WalletCoins;
            var pointsCueAtStart = audio.CueLog.Count(c => c == "sfx:points.ogg");
            // record first spawn tick precisely from a fresh trace: step 1..199
            for (var t = 1; t <= 199; t++)
            {
                var before = rt.MowerCoinsSpawned;
                rt.Step();
                if (rt.MowerCoinsSpawned != before || rt.Coins.Count != 0) throw new Exception($"unexpected mower coin before tick 200 at t={t}");
            }
            Check("B fade tick 199: no coin yet, wallet still " + walletAtStart + ", counter=1",
                rt.MowerCoinsSpawned == 0 && rt.Coins.Count == 0 && rt.WalletCoins == walletAtStart && rt.MowerCoinScheduleCounter == 1,
                $"spawned={rt.MowerCoinsSpawned} counter={rt.MowerCoinScheduleCounter} wallet={rt.WalletCoins}");
            var phaseBeforeFirst = rt.Phase;
            var xBefore = rt.MowerX(5);

            // tick 200: first mower coin spawns
            rt.Step();
            Check("B fade tick 200: first mower coin spawns (row 5 bottom-most); schedule counter reloads 40",
                rt.MowerCoinsSpawned == 1 && rt.LastMowerCoinRow == 5 && rt.MowerCoinScheduleCounter == 40 &&
                rt.MowerPhaseFor(5) == MowerPhase.Finished && rt.Phase == LevelPhase.Battle && rt.Coins.Count == 1,
                $"spawned={rt.MowerCoinsSpawned} row={rt.LastMowerCoinRow} counter={rt.MowerCoinScheduleCounter} phase={rt.Phase} coinCount={rt.Coins.Count}");
            var c0 = rt.Coins[rt.Coins.Count - 1];
            Check("B first coin token: GOLD value=5 Collected=true FromPresent=false, pos=(mowerX+40-10,rowY+23+40-8), vel=0 groundY=600, age=0",
                c0.Kind == CoinKind.Gold && c0.Value == 5 && c0.Collected && !c0.FromPresent &&
                c0.VelocityX == 0f && c0.VelocityY == 0f && c0.GroundY == 600f && c0.Age == 0 &&
                MathF.Abs(c0.X - ((int)(xBefore + 40f) - 10f)) < 0.001f && MathF.Abs(c0.Y - (RowY(rt, 5) + 40 - 8)) < 0.001f,
                $"kind={c0.Kind} value={c0.Value} collected={c0.Collected} pos=({F(c0.X)},{F(c0.Y)}) want=({(int)(xBefore + 40) - 10},{RowY(rt, 5) + 32}) vel=({c0.VelocityX},{c0.VelocityY}) groundY={c0.GroundY} age={c0.Age}");
            Check("B at spawn: wallet NOT credited yet, coinsCollected=0 (credit only when the flight arrives), no coin_collected cue",
                rt.WalletCoins == walletAtStart && rt.CoinsCollected == 0 && rt.LevelCoinsCollected == 0 &&
                audio.CueLog.Count(c => c == "sfx:points.ogg") == pointsCueAtStart + 1 &&
                audio.CueLog.Skip(cueStart).Count(c => c == "coin_collected") == 0,
                $"wallet={rt.WalletCoins} collected={rt.CoinsCollected} pointsCue={audio.CueLog.Count(c => c == "sfx:points.ogg") - pointsCueAtStart} coinCue={audio.CueLog.Skip(cueStart).Count(c => c == "coin_collected")}");
            Check("B first mower pitch: 4 untriggered before Die -> clamp(6-4)=2 steps -> 1.122462",
                rt.LastMowerCoinPitchSteps == 2 && MathF.Abs(rt.LastMowerCoinPitchScale - 1.122462f) < 1e-5f,
                $"steps={rt.LastMowerCoinPitchSteps} scale={rt.LastMowerCoinPitchScale:F6}");
            Check("B mower visible flag flips off at payout (MowerPhase.Finished -> IsMowerVisible false)", !rt.IsMowerVisible(5));
            Check("B at spawn: Coin::Collect -> ShowCoinBank sets CoinBankFadeTicks=1000", rt.CoinBankFadeTicks == 1000,
                $"bankFade={rt.CoinBankFadeTicks}");
            await Shot("B_t200_first_mower_coin_in_flight");
            var coinViews = (IDictionary)typeof(LevelScene).GetField("_coinViews", Flags)!.GetValue(scene)!;
            var firstView = coinViews.Count == 1 ? coinViews.Values.Cast<object>().First() as CoinSprite : null;
            Check("B LevelScene.SyncCoinViews created the live CoinSprite for the gold coin (1 view, Kind Gold, dollar face, not reanim)",
                coinViews.Count == 1 && firstView != null && firstView.Kind == CoinKind.Gold && firstView.UsesDollarFace && firstView.Visible,
                $"views={coinViews.Count} kind={firstView?.Kind} dollarFace={firstView?.UsesDollarFace} visible={firstView?.Visible} alpha={F(firstView?.AppliedAlpha ?? -1)} scale={F(firstView?.AppliedScale ?? -1)}");

            // ---- continue tick by tick: 240/280/320 next three; credit arrivals; Won at 600.
            var nextSpawns = new List<SpawnInfo>();
            var mowerXSnapshot = rt.Plan.PlayableRows.ToDictionary(r => r, r => rt.MowerX(r));
            var spawnedSeen = rt.MowerCoinsSpawned;
            var creditedTicks = new List<(int Tick, int Value, int Row)>();
            var previousWallet = rt.WalletCoins;
            var previousCoinIds = rt.Coins.Select(c => c.Id).ToHashSet();
            var wonTick = -1; var walletAtWon = -1; var coinsAtWon = -1; var levelCoinsAtWon = -1;
            for (var t = 201; t <= 700; t++)
            {
                var rowBefore = rt.Plan.PlayableRows.Where(r => rt.MowerPhaseFor(r) is MowerPhase.Idle or MowerPhase.Intro or MowerPhase.Hidden).OrderByDescending(r => r).Cast<int?>().FirstOrDefault();
                var beforeWallet = rt.WalletCoins;
                var beforeCoins = rt.Coins.Count;
                var beforeCollected = rt.CoinsCollected;
                var beforeCueCount = audio.CueLog.Count(c => c == "sfx:points.ogg");
                rt.Step();
                if (wonTick < 0 && rt.Phase == LevelPhase.Won)
                {
                    wonTick = t; walletAtWon = rt.WalletCoins; coinsAtWon = rt.Coins.Count; levelCoinsAtWon = rt.LevelCoinsCollected;
                }
                if (rt.WalletCoins != beforeWallet)
                {
                    creditedTicks.Add((t, rt.WalletCoins - beforeWallet, rt.LastMowerCoinRow));
                    Check($"B credit at tick {t}: wallet +{rt.WalletCoins - beforeWallet} (gold 5), CoinsCollected {beforeCollected}->{rt.CoinsCollected}",
                        rt.WalletCoins - beforeWallet == 5 && rt.CoinsCollected == beforeCollected + 5,
                        $"wallet={beforeWallet}->{rt.WalletCoins} coinsCollected={rt.CoinsCollected} coins={rt.Coins.Count} phase={rt.Phase}");
                }
                if (rt.MowerCoinsSpawned != spawnedSeen)
                {
                    spawnedSeen = rt.MowerCoinsSpawned;
                    var coin = rt.Coins[rt.Coins.Count - 1];
                    var row = rt.LastMowerCoinRow;
                    var expRow = rowBefore ?? -1;
                    nextSpawns.Add(new SpawnInfo(t, row, coin.Id, coin, rt.LastMowerCoinPitchSteps, rt.LastMowerCoinPitchScale,
                        0, (int)(mowerXSnapshot[row] + 40f) - 10, RowY(rt, row) + 40 - 8, beforeWallet, beforeCoins, rt.WalletCoins != beforeWallet ? 1 : 0));
                }
            }
            var allSpawns = new[] { new SpawnInfo(200, 5, c0.Id, c0, 2, 1.122462f, (int)xBefore, (int)(xBefore + 40) - 10, RowY(rt, 5) + 32, walletAtStart, 0, 1) }.Concat(nextSpawns).ToList();
            Check("B spawn ticks = 200,240,280,320 only (four untriggered mowers); rows bottom-up 5,4,3,1 (row0 land mower + row2 PoolCleaner triggered => excluded)",
                allSpawns.Count == 4 && allSpawns.Select(s => s.Tick).SequenceEqual(new[] { 200, 240, 280, 320 }) &&
                nextSpawns.Select(s => s.Row).SequenceEqual(new[] { 4, 3, 1 }),
                $"spawns=[{string.Join(";", allSpawns.Select(s => $"t{s.Tick}:row{s.Row}:p{s.PitchSteps}:{s.Coin.Kind}/{s.Coin.Value}@({F(s.Coin.X)},{F(s.Coin.Y)})"))}]");
            Check("B each spawned coin is GOLD/5/Collected/not FromPresent and sits at (mowerX+40-10, rowY+23+40-8) of its own row",
                allSpawns.All(s => s.Coin.Kind == CoinKind.Gold && s.Coin.Value == 5 && s.Coin.Collected && !s.Coin.FromPresent &&
                    MathF.Abs(s.Coin.X - ((int)(rt.MowerX(s.Row) + 40f) - 10f)) < 0.001f && MathF.Abs(s.Coin.Y - (RowY(rt, s.Row) + 32)) < 0.001f),
                string.Join(";", allSpawns.Select(s => $"t{s.Tick}:row{s.Row} coin=({F(s.Coin.X)},{F(s.Coin.Y)}) exp=({(int)(rt.MowerX(s.Row)+40f)-10},{RowY(rt, s.Row)+32})")));
            Check("B pitch steps sequence for the 4 untriggered mowers = 2,3,4,5 (count read before Die)",
                allSpawns.Select(s => s.PitchSteps).SequenceEqual(new[] { 2, 3, 4, 5 }) &&
                MathF.Abs(allSpawns[3].PitchScale - 1.3348399f) < 1e-5f,
                $"steps=[{string.Join(",", allSpawns.Select(s => s.PitchSteps))}] scales=[{string.Join(",", allSpawns.Select(s => F(s.PitchScale)))}]");
            Check("B every spawn consumes exactly one sfx:points.ogg cue", audio.CueLog.Count(c => c == "sfx:points.ogg") - pointsCueAtStart == 4,
                $"pointsCues={audio.CueLog.Count(c => c == "sfx:points.ogg") - pointsCueAtStart}");
            Check("B four credits, 5 each, all before Phase.Won; wallet 0->20; CoinsCollected=20; LevelCoinsCollected=4",
                creditedTicks.Count == 4 && creditedTicks.All(c => c.Value == 5) && creditedTicks.All(c => c.Tick < 600) &&
                rt.WalletCoins == 20 && rt.CoinsCollected == 20 && rt.LevelCoinsCollected == 4 && rt.Coins.Count == 0 && rt.Phase == LevelPhase.Won,
                $"credited=[{string.Join(",", creditedTicks.Select(c => $"t{c.Tick}:+{c.Value}"))}] wallet={rt.WalletCoins} collected={rt.CoinsCollected} levelCoins={rt.LevelCoinsCollected} coins={rt.Coins.Count} phase={rt.Phase}");
            Check("B triggered mowers excluded (rows 0 land + 2 PoolCleaner never paid); the 4 untriggered mowers Finished incl. PoolCleaner row 3",
                rt.MowerPhaseFor(5) == MowerPhase.Finished && rt.MowerPhaseFor(4) == MowerPhase.Finished &&
                rt.MowerPhaseFor(3) == MowerPhase.Finished && rt.MowerPhaseFor(1) == MowerPhase.Finished &&
                rt.MowerIsPoolCleaner(3) && rt.Plan.PlayableRows.All(r => !rt.IsMowerVisible(r)) &&
                !allSpawns.Any(s => s.Row == 0 || s.Row == 2),
                PhaseMap(rt));
            Check("B Phase.Won reached at fade tick 600 with the normal award, wallet already 20 before AwardScreen",
                wonTick == 600 && walletAtWon == 20 && coinsAtWon == 0 && levelCoinsAtWon == 4 && rt.Phase == LevelPhase.Won,
                $"wonTick={wonTick} walletAtWon={walletAtWon} coinsAtWon={coinsAtWon} levelCoinsAtWon={levelCoinsAtWon} phase={rt.Phase} awardTicks={rt.AwardScreenTicks}");

            await Frames(6);
            var persisted = Fld<bool>(scene, "_awardCompletionPersisted");
            var savedLevel = Fld<int>(scene, "_awardSavedLevel");
            var nextId = Fld<string>(scene, "_awardNextLevelId");
            var awardLayer = scene.GetType().GetField("_awardScreenLayer", Flags)!.GetValue(scene) as CanvasItem;
            Check("B AwardScreen shown + completion persisted: 3-1 -> Level 22, next 3-2, SQUASH unlocked, wallet 20 on disk",
                persisted && savedLevel == 22 && nextId == "3-2" && awardLayer?.Visible == true,
                $"persisted={persisted} savedLevel={savedLevel} next={nextId} layer={awardLayer?.Visible}");
            var json = File.ReadAllText(profile);
            using (var doc = JsonDocument.Parse(json))
            {
                var root = doc.RootElement;
                var prof = root.TryGetProperty("Profiles", out var ps) ? ps[0] : root;
                var coins = prof.TryGetProperty("Coins", out var c) ? c.GetInt32() : -1;
                var lvl = prof.TryGetProperty("Level", out var l) ? l.GetInt32() : -1;
                var unlocksOut = prof.GetProperty("Unlocks").EnumerateArray().Select(v => v.GetString() ?? "").ToList();
                Check("B profile on disk: Coins=20, Level=22, SQUASH unlocked, POOL_CLEANER purchase preserved",
                    coins == 20 && lvl == 22 && unlocksOut.Contains("SQUASH") &&
                    prof.TryGetProperty("StorePurchases", out var sp) && sp.TryGetProperty("POOL_CLEANER", out var pc) && pc.GetInt32() == 1,
                    $"coins={coins} level={lvl} unlockedSQUASH={unlocksOut.Contains("SQUASH")} walletRuntime={rt.WalletCoins}");
            }
            await Shot("B_award_screen_after_mower_coins");

            // Post-Won: no extra coins/spawns, repeat click rejected, next-level not auto requested.
            var walletAfterWon = rt.WalletCoins;
            for (var i = 0; i < 300; i++) rt.Step();
            Check("B after Won (300 more ticks): no extra mower coins, wallet stays 20, NEXT not auto-clicked",
                rt.MowerCoinsSpawned == 4 && rt.WalletCoins == walletAfterWon && rt.Coins.Count == 0 &&
                !rt.CollectLevelAward() && !Fld<bool>(scene, "_awardNextLevelRequested"),
                $"spawned={rt.MowerCoinsSpawned} wallet={rt.WalletCoins} nextRequested={Fld<bool>(scene, "_awardNextLevelRequested")}");
        }
        finally
        {
            scene.QueueFree(); await Frames(3);
        }
    }

    private async Task RunOldSaveUnpurchasedAsync()
    {
        var data = GameDataLoader.LoadEmbedded();
        var unlocks = data.GetLevel(21).Definition.SeedBank.Chooser!.Pool.ToList();
        // Old save: legacy single-profile JSON WITHOUT StorePurchases / AdventureFinished / Purchases.
        var profile = WriteProfile("r119_oldsave_" + _tag, "3-1", 21, unlocks, null);
        var (scene, rt) = await Boot(profile, "3-1");
        try
        {
            var battle = await PumpToBattle(scene, rt);
            Check("C old-save 3-1 profile boots to Battle without StorePurchases", battle && rt.Phase == LevelPhase.Battle, PhaseMap(rt));
            Check("C old save defaults safe: PoolCleanerOwned=false; rows 2,3 ordinary land mowers; all 6 idle",
                !rt.PoolCleanerOwned && !rt.MowerIsPoolCleaner(2) && !rt.MowerIsPoolCleaner(3) && CountUntriggered(rt) == 6, PhaseMap(rt));
            var audio = Fld<LevelAudioBridge>(scene, "_audio");
            var startWallet = rt.WalletCoins;
            Check("C StartLevelAward+Collect accepted", rt.StartLevelAwardForTest(400f, 260f) && rt.CollectLevelAward());
            var spawnTicks = new List<int>(); var spawnRows = new List<int>(); var spawnSteps = new List<int>();
            var prevSpawn = 0; var credits = 0; var prevWallet = rt.WalletCoins;
            for (var t = 1; t <= 600; t++)
            {
                rt.Step();
                if (rt.WalletCoins != prevWallet) { credits += rt.WalletCoins - prevWallet; prevWallet = rt.WalletCoins; }
                if (rt.MowerCoinsSpawned > prevSpawn)
                {
                    prevSpawn = rt.MowerCoinsSpawned;
                    spawnTicks.Add(t); spawnRows.Add(rt.LastMowerCoinRow); spawnSteps.Add(rt.LastMowerCoinPitchSteps);
                }
            }
            Check("C all 6 untriggered mowers (incl. ordinary water-row mowers) -> gold at 200,240,280,320,360,400 bottom-up",
                spawnTicks.SequenceEqual(new[] { 200, 240, 280, 320, 360, 400 }) &&
                spawnRows.SequenceEqual(new[] { 5, 4, 3, 2, 1, 0 }) && spawnSteps.SequenceEqual(new[] { 0, 1, 2, 3, 4, 5 }),
                $"ticks=[{string.Join(",", spawnTicks)}] rows=[{string.Join(",", spawnRows)}] steps=[{string.Join(",", spawnSteps)}]");
            Check("C old save: wallet 0->30 (6x gold 5), all credited before Won, phase Won at 600, no crash",
                credits == 30 && rt.WalletCoins == 30 && rt.CoinsCollected == 30 && rt.LevelCoinsCollected == 6 &&
                rt.Coins.Count == 0 && rt.Phase == LevelPhase.Won && audio.CueLog.Count(c => c == "sfx:points.ogg") == 6,
                $"credits={credits} wallet={rt.WalletCoins} collected={rt.CoinsCollected} phase={rt.Phase} pointsCues={audio.CueLog.Count(c => c == "sfx:points.ogg")}");
            Check("C all six mowers Finished and invisible after payout", rt.Plan.PlayableRows.All(r => rt.MowerPhaseFor(r) == MowerPhase.Finished && !rt.IsMowerVisible(r)), PhaseMap(rt));
            await Frames(6);
            Check("C old-save profile completion: Level 22, next 3-2, persisted, wallet 30 on disk",
                Fld<bool>(scene, "_awardCompletionPersisted") && Fld<int>(scene, "_awardSavedLevel") == 22 &&
                Fld<string>(scene, "_awardNextLevelId") == "3-2" && rt.WalletCoins == 30,
                $"persisted={Fld<bool>(scene, "_awardCompletionPersisted")} saved={Fld<int>(scene, "_awardSavedLevel")} next={Fld<string>(scene, "_awardNextLevelId")}");
            for (var i = 0; i < 220; i++) rt.Step();
            await Frames(2);
            await Shot("C_oldsave_3-1_unpurchased_award_screen");
        }
        finally
        {
            scene.QueueFree(); await Frames(3);
        }
    }

    private async Task Run2_10Async()
    {
        var data = GameDataLoader.LoadEmbedded();
        var profile = WriteProfile("r119_2_10_" + _tag, "2-10", 20, Array.Empty<string>(), null);
        var (scene, rt) = await Boot(profile, "2-10");
        try
        {
            var battle = await PumpToBattle(scene, rt);
            Check("D 2-10 fresh profile reaches Battle; unlocked gate true; 5-row night layout, 5 mowers",
                battle && rt.Phase == LevelPhase.Battle && rt.Definition.CoinDropEnabled && rt.CanDropLoot && CountUntriggered(rt) == 5,
                $"phase={rt.Phase} gate={rt.Definition.CoinDropEnabled} mowers={CountUntriggered(rt)} {PhaseMap(rt)}");
            var started = rt.StartLevelAwardForTest(400f, 260f) && rt.CollectLevelAward();
            var ticks = new List<int>(); var rows = new List<int>(); var prev = 0; var prevWallet = rt.WalletCoins; var credits = 0;
            for (var t = 1; t <= 600; t++)
            {
                rt.Step();
                if (rt.WalletCoins != prevWallet) { credits += rt.WalletCoins - prevWallet; prevWallet = rt.WalletCoins; }
                if (rt.MowerCoinsSpawned > prev) { prev = rt.MowerCoinsSpawned; ticks.Add(t); rows.Add(rt.LastMowerCoinRow); }
            }
            Check("D 2-10 unlocked: 5 untriggered mowers -> gold at 200,240,280,320,360, rows 4,3,2,1,0, wallet +25 before Won",
                started && ticks.SequenceEqual(new[] { 200, 240, 280, 320, 360 }) && rows.SequenceEqual(new[] { 4, 3, 2, 1, 0 }) &&
                credits == 25 && rt.WalletCoins == 25 && rt.Coins.Count == 0 && rt.Phase == LevelPhase.Won &&
                rt.Plan.PlayableRows.All(r => rt.MowerPhaseFor(r) == MowerPhase.Finished),
                $"ticks=[{string.Join(",", ticks)}] rows=[{string.Join(",", rows)}] credits={credits} phase={rt.Phase} wallet={rt.WalletCoins}");
            await Frames(6);
            Check("D 2-10 award completion persisted (Level 21, next 3-1) with wallet 25",
                Fld<bool>(scene, "_awardCompletionPersisted") && Fld<int>(scene, "_awardSavedLevel") == 21 &&
                Fld<string>(scene, "_awardNextLevelId") == "3-1", $"saved={Fld<int>(scene, "_awardSavedLevel")} next={Fld<string>(scene, "_awardNextLevelId")}");
            for (var i = 0; i < 220; i++) rt.Step();
            await Frames(2);
            await Shot("D_2-10_award_screen_after_mower_coins");
        }
        finally
        {
            scene.QueueFree(); await Frames(3);
        }
    }

    // ------------------------------------------------------------------ F. note (black 500-tick fade)
    private async Task RunNoteFadeAsync()
    {
        var data = GameDataLoader.LoadEmbedded();
        var unlocks = data.GetLevel(29).Definition.SeedBank.Chooser!.Pool.ToList();
        var profile = WriteProfile("r119_note_" + _tag, "3-9", 29, unlocks, null);
        var (scene, rt) = await Boot(profile, "3-9");
        try
        {
            var battle = await PumpToBattle(scene, rt);
            var reward = rt.Definition.Reward;
            Check("F 3-9 note profile reaches Battle; Reward.Kind=note, IsBlackFade => 500-tick fade; coin gate true; 6 mowers",
                battle && rt.Phase == LevelPhase.Battle && reward is { EffectiveKind: "note", IsBlackFade: true } && rt.Definition.CoinDropEnabled && CountUntriggered(rt) == 6,
                $"phase={rt.Phase} kind={reward?.EffectiveKind} black={reward?.IsBlackFade} mowers={CountUntriggered(rt)}");
            var started = rt.StartLevelAwardForTest(400f, 260f) && rt.CollectLevelAward();
            Check("F note award starts + CollectLevelAward accepted; fadeTotal=500 (paper note)",
                started && rt.LevelAwardCollecting && Fld<int>(rt, "_levelAwardFadeTotal") == 500, $"fadeTotal={Fld<int>(rt, "_levelAwardFadeTotal")}");
            var ticks = new List<int>(); var rows = new List<int>(); var prev = 0; var prevWallet = rt.WalletCoins; var credits = 0;
            var wonTick = -1; var walletAtWon = -1; var coinsAtWon = -1;
            for (var t = 1; t <= 520; t++)
            {
                rt.Step();
                if (wonTick < 0 && rt.Phase == LevelPhase.Won) { wonTick = t; walletAtWon = rt.WalletCoins; coinsAtWon = rt.Coins.Count; }
                if (rt.WalletCoins != prevWallet) { credits += rt.WalletCoins - prevWallet; prevWallet = rt.WalletCoins; }
                if (rt.MowerCoinsSpawned > prev) { prev = rt.MowerCoinsSpawned; ticks.Add(t); rows.Add(rt.LastMowerCoinRow); }
            }
            Check("F note 500-tick fade: 6 untriggered mowers paid at 200,240,280,320,360,400 bottom-up; all 30 credited BEFORE Phase.Won at tick 500",
                ticks.SequenceEqual(new[] { 200, 240, 280, 320, 360, 400 }) && rows.SequenceEqual(new[] { 5, 4, 3, 2, 1, 0 }) &&
                credits == 30 && walletAtWon == 30 && coinsAtWon == 0 && wonTick == 500 && rt.Phase == LevelPhase.Won && rt.Coins.Count == 0,
                $"ticks=[{string.Join(",", ticks)}] rows=[{string.Join(",", rows)}] credits={credits} wonTick={wonTick} walletAtWon={walletAtWon} coinsAtWon={coinsAtWon} wallet={rt.WalletCoins} phase={rt.Phase}");
            await Frames(6);
            Check("F note completion persisted normally (Level 30, next 3-10, unlock TALL_NUT, wallet 30)",
                Fld<bool>(scene, "_awardCompletionPersisted") && Fld<int>(scene, "_awardSavedLevel") == 30 &&
                Fld<string>(scene, "_awardNextLevelId") == "3-10" && rt.WalletCoins == 30,
                $"persisted={Fld<bool>(scene, "_awardCompletionPersisted")} saved={Fld<int>(scene, "_awardSavedLevel")} next={Fld<string>(scene, "_awardNextLevelId")} wallet={rt.WalletCoins}");
            for (var i = 0; i < 220; i++) rt.Step();
            await Frames(2);
            await Shot("F_3-9_note_award_screen_after_mower_coins");
        }
        finally
        {
            scene.QueueFree(); await Frames(3);
        }
    }

    // ------------------------------------------------------------------ G. r132: 3-4 carkeys award -> 600-tick FadeOutLevel still pays mowers
    private async Task RunNoReward3_4Async()
    {
        var data = GameDataLoader.LoadEmbedded();
        var unlocks = data.GetLevel(24).Definition.SeedBank.Chooser!.Pool.ToList();
        var profile = WriteProfile("r119_noreward34_" + _tag, "3-4", 24, unlocks, null);
        var (scene, rt) = await Boot(profile, "3-4");
        try
        {
            var battle = await PumpToBattle(scene, rt);
            Check("G 3-4 fresh profile reaches Battle: original carkeys reward present, coin gate true, 6 untriggered mowers",
                battle && rt.Phase == LevelPhase.Battle && rt.Definition.Reward is { EffectiveKind: "carkeys" } && rt.Definition.CoinDropEnabled && CountUntriggered(rt) == 6,
                $"phase={rt.Phase} reward={rt.Definition.Reward?.EffectiveKind ?? "null"} mowers={CountUntriggered(rt)} {PhaseMap(rt)}");
            var audio = Fld<LevelAudioBridge>(scene, "_audio");
            var lightfillBefore = audio.CueLog.Count(c => c == "sfx:lightfill.ogg");
            // r132: clearing the last wave now runs the original WinLevel -> COIN_CARKEYS drop.
            SetFld(rt, "_waveIndex", rt.WaveCount);
            rt.Step();
            Check("G 3-4 all waves cleared drops COIN_CARKEYS before FadeOutLevel",
                rt.LevelAwardActive && rt.LevelAwardKind == "carkeys" && rt.LevelAwardSeedId.Length == 0 &&
                rt.CollectLevelAward() && rt.LevelAwardCollecting,
                $"active={rt.LevelAwardActive} kind={rt.LevelAwardKind} collecting={rt.LevelAwardCollecting}");
            var spawnTicks = new List<int>(); var spawnRows = new List<int>();
            var wonStep = -1; var walletAtWon = -1; var spawnedAtWon = -1;
            var prevSpawn = 0; var prevWallet = rt.WalletCoins; var credits = 0;
            var awardActiveEver = false;
            for (var step = 1; step <= 650; step++)
            {
                rt.Step();
                if (rt.LevelAwardActive) awardActiveEver = true;
                if (rt.WalletCoins != prevWallet) { credits += rt.WalletCoins - prevWallet; prevWallet = rt.WalletCoins; }
                if (rt.MowerCoinsSpawned > prevSpawn) { prevSpawn = rt.MowerCoinsSpawned; spawnTicks.Add(step); spawnRows.Add(rt.LastMowerCoinRow); }
                if (step == 470) await Shot("G_3-4_carkeys_fade_mid");
                if (wonStep < 0 && rt.Phase == LevelPhase.Won) { wonStep = step; walletAtWon = rt.WalletCoins; spawnedAtWon = rt.MowerCoinsSpawned; break; }
            }
            Check("G 3-4 carkeys CollectLevelAward starts the 600-tick FadeOutLevel and reaches Won at tick 600",
                awardActiveEver && rt.Phase == LevelPhase.Won && wonStep == 600,
                $"awardActiveEver={awardActiveEver} phase={rt.Phase} wonStep={wonStep}");
            Check("G 3-4: 6 untriggered mowers -> gold at collect ticks 200,240,280,320,360,400 bottom-up; 30 credited before Phase.Won",
                spawnTicks.SequenceEqual(new[] { 200, 240, 280, 320, 360, 400 }) && spawnRows.SequenceEqual(new[] { 5, 4, 3, 2, 1, 0 }) &&
                credits == 30 && walletAtWon == 30 && spawnedAtWon == 6 && rt.WalletCoins == 30 && rt.Coins.Count == 0,
                $"spawnTicks=[{string.Join(",", spawnTicks)}] rows=[{string.Join(",", spawnRows)}] credits={credits} wonStep={wonStep} walletAtWon={walletAtWon} spawnedAtWon={spawnedAtWon} phase={rt.Phase}");
            Check("G 3-4 award stays original car-key item (no seed packet fabricated)",
                rt.LevelAwardKind == "carkeys" && rt.LevelAwardSeedId.Length == 0 && rt.LevelAwardReward?.EffectiveDropTexture == "CarKeys.png",
                $"kind={rt.LevelAwardKind} seed='{rt.LevelAwardSeedId}' tex={rt.LevelAwardReward?.EffectiveDropTexture}");
            Check("G 3-4 lightfill.ogg played once at fade tick 300 (same white fade as the reward path)",
                audio.CueLog.Count(c => c == "sfx:lightfill.ogg") == lightfillBefore + 1,
                $"lightfillCues={audio.CueLog.Count(c => c == "sfx:lightfill.ogg") - lightfillBefore}");
            await Frames(6);
            var persisted = Fld<bool>(scene, "_awardCompletionPersisted");
            var savedLevel = Fld<int>(scene, "_awardSavedLevel");
            var nextId = Fld<string>(scene, "_awardNextLevelId");
            var awardLayer = scene.GetType().GetField("_awardScreenLayer", Flags)!.GetValue(scene) as CanvasItem;
            var saved = UserProfileStore.LoadOrCreate();
            Check("G 3-4 completion persisted: Level 25, next 3-5, Unlocks unchanged (no fake plant), Coins=30 on disk, AwardScreen car-key page shown",
                persisted && savedLevel == 25 && nextId == "3-5" && saved.Level == 25 && saved.Coins == 30 &&
                saved.Unlocks.OrderBy(x => x).SequenceEqual(unlocks.OrderBy(x => x)) && awardLayer?.Visible == true,
                $"persisted={persisted} saved={savedLevel} next={nextId} coins={saved.Coins} unlockCount={saved.Unlocks.Count}/{unlocks.Count} layer={awardLayer?.Visible} bonus={string.Join(",", saved.Unlocks.Except(unlocks))}");
            for (var i = 0; i < 220; i++) rt.Step(); // AwardScreen::Draw fade 180 ticks
            await Frames(2);
            await Shot("G_3-4_carkeys_awardscreen_after_mower_coins");
        }
        finally
        {
            scene.QueueFree(); await Frames(3);
        }
    }

    private async Task RunPauseDuringFadeAsync()
    {
        var data = GameDataLoader.LoadEmbedded();
        var unlocks = data.GetLevel(21).Definition.SeedBank.Chooser!.Pool.ToList();
        var profile = WriteProfile("r119_pause_" + _tag, "3-1", 21, unlocks, false);
        var (scene, rt) = await Boot(profile, "3-1");
        try
        {
            var battle = await PumpToBattle(scene, rt);
            var started = rt.StartLevelAwardForTest(400f, 260f) && rt.CollectLevelAward();
            for (var i = 0; i < 210; i++) rt.Step();
            var ticksBefore = rt.LevelAwardCollectTicks;
            var spawnedBefore = rt.MowerCoinsSpawned;
            SetFld(scene, "_paused", true);
            for (var i = 0; i < 20; i++) scene._Process(0.1);
            var frozen = rt.LevelAwardCollectTicks == ticksBefore && rt.MowerCoinsSpawned == spawnedBefore && rt.Phase == LevelPhase.Battle;
            SetFld(scene, "_paused", false);
            for (var i = 0; i < 20; i++) scene._Process(0.1);
            var resumed = rt.LevelAwardCollectTicks > ticksBefore && rt.Phase == LevelPhase.Battle;
            Check("E _paused=true freezes AdvanceRuntime (no fade tick, no mower coin during 2s of _Process); unpause resumes the fade",
                battle && started && frozen && resumed,
                $"before={ticksBefore} now={rt.LevelAwardCollectTicks} spawned={spawnedBefore}->{rt.MowerCoinsSpawned} phase={rt.Phase} paused={Fld<bool>(scene, "_paused")}");
        }
        finally
        {
            scene.QueueFree(); await Frames(3);
        }
    }

    private async Task RunAsync()
    {
        try
        {
            GD.Print($"R119 probe start tag={_tag} out={_outDir} timeScale={Engine.TimeScale}");
            await RunLockedAsync();
            await RunUnlockedPoolCleanerAsync();
            await RunOldSaveUnpurchasedAsync();
            await Run2_10Async();
            await RunNoteFadeAsync();
            await RunNoReward3_4Async();
            await RunPauseDuringFadeAsync();
            GD.Print($"R119 SUMMARY pass={_passed} fail={_failed}");
            await Frames(2);
            GetTree().Quit(_failed == 0 ? 0 : 1);
        }
        catch (Exception ex)
        {
            Check("probe exception", false, ex.ToString());
            GD.Print($"R119 SUMMARY pass={_passed} fail={_failed}");
            GetTree().Quit(1);
        }
    }
}