using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.Level;
using PVZGodotZP.Simulation;
using PVZGodotZP.UI.Menus;
using PVZGodotZP.UI.Startup;

namespace PVZGodotZP.Dev;

/// <summary>
/// r150: real-4-4 taco end-to-end at 800x600 (EN, seed 20261213).
/// Real shipped 4-4.json (v3, reward kind=taco) -> chooser -> Battle -> force the real final
/// wave 20 (index 19) via the public wave pump -> kill every final-wave zombie through the
/// actor bridge (last one with loot) -> WinLevel COIN_TACO -> landing -> real mouse click ->
/// 600-tick white fade -> Won -> AwardScreen FOUND_TACO -> real CONTINUE click -> real
/// StoreScreenOverlay SetupForIntro(601) -> 601..606 -> 603 COIN_DIAMOND +100 -> close ->
/// AwardScreen ActivateAwardScreenNext (selfTest=false) -> StartupTransition.RequestBattle(4-5)
/// -> actual ChangeSceneToFile -> real 4-5 LevelScene -> Dave 2500 [2500,2501,2502] ->
/// ScaryPotter stage0 15 pots -> finish all 3 stages -> SPLIT_PEA award -> Won / Level 36 ->
/// no duplicate diamond (only expected mower coins) and NeedsMagicTacoReward stays false.
/// A root-level observer survives the real ChangeSceneToFile and drives the 4-5 leg.
/// </summary>
public partial class R150TacoEndToEndProbe : Node2D
{
    private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;
    private const uint Seed = 20261213u;
    private static readonly string[] Picks = { "PEASHOOTER", "SUNFLOWER", "WALL_NUT", "LILY_PAD", "SEA_SHROOM", "TORCHWOOD" };
    private static int _passed;
    private static int _failed;
    private static SceneTree? _tree;
    private static string _outDir = "work/w4-research/taco-reward-r141/e2e";
    private static string _tag = "r150-44-e2e";
    private static bool _canCapture = true;
    private Vector2 _mouse;
    private bool _leftHeld;

    internal static void Check(string name, bool ok, string detail = "")
    {
        if (ok) _passed++; else _failed++;
        var line = (ok ? "R150 TACO E2E PASS " : "R150 TACO E2E FAIL ") + name + (detail.Length > 0 ? " | " + detail : string.Empty);
        GD.Print(line);
        if (!ok) GD.PrintErr(line);
    }

    internal static void SummaryAndQuit()
    {
        GD.Print($"R150 TACO E2E SUMMARY pass={_passed} fail={_failed} tag={_tag} out={_outDir}");
        (_tree ?? throw new Exception("SceneTree not captured")).Quit(_failed == 0 ? 0 : 1);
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

    internal static object? CallStatic(Type type, string method, params object?[] args)
    {
        var m = type.GetMethod(method, Flags) ?? throw new Exception("missing static method " + method);
        return m.Invoke(null, args);
    }

    internal static string F(float v) => v.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);

    private static string ProfilePath => Path.Combine(_outDir, "profiles", _tag + "_profile.json");

    private static UserProfile ReadProfile()
    {
        OS.SetEnvironment("PVZ_PROFILE_PATH", ProfilePath);
        return UserProfileStore.LoadOrCreate();
    }

    public override void _Ready()
    {
        _tree = GetTree();
        foreach (var raw in OS.GetCmdlineUserArgs())
        {
            if (raw.StartsWith("--out=", StringComparison.Ordinal)) _outDir = raw[6..];
            else if (raw.StartsWith("--tag=", StringComparison.Ordinal)) _tag = raw[6..];
        }
        _outDir = Path.GetFullPath(_outDir);
        Directory.CreateDirectory(_outDir);
        _canCapture = !string.Equals(DisplayServer.GetName(), "headless", StringComparison.OrdinalIgnoreCase);
        DisplayServer.WindowSetSize(new Vector2I(800, 600));
        Engine.TimeScale = 0.0;
        GD.Print($"R150 TACO E2E PROBE start display={DisplayServer.GetName()} window={DisplayServer.WindowGetSize()} seed={Seed} out={_outDir} capture={_canCapture}");
        _ = RunOuterAsync();
    }

    private async Task RunOuterAsync()
    {
        try
        {
            await RunMainAsync();
        }
        catch (Exception exception)
        {
            Check("real 4-4 taco end-to-end completed without exception", false, exception.ToString());
            try { Engine.TimeScale = 0.0; } catch { }
            SummaryAndQuit();
        }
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

    private async Task<Image?> Capture(string name)
    {
        if (!_canCapture) return null;
        await Frames(2);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        var image = GetViewport().GetTexture()?.GetImage();
        if (image == null) { Check("capture " + name, false, "null viewport image"); return null; }
        if (image.GetFormat() != Image.Format.Rgba8) image.Convert(Image.Format.Rgba8);
        if (image.GetWidth() != 800 || image.GetHeight() != 600) image.Resize(800, 600, Image.Interpolation.Bilinear);
        var path = Path.Combine(_outDir, _tag + "_" + name + ".png");
        var error = image.SavePng(path);
        Check("capture " + name, error == Error.Ok && File.Exists(path), path);
        return image;
    }

    internal static void ConfirmChooser(LevelScene scene)
    {
        var confirm = typeof(LevelScene).GetMethod("ConfirmChooser", Flags, null, new[] { typeof(IReadOnlyList<string>) }, null)!;
        confirm.Invoke(scene, new object[] { Picks });
        typeof(LevelScene).GetMethod("AdvanceChooserForTest", Flags)!.Invoke(scene, new object[] { 200 });
    }

    private async Task<bool> PumpToBattle(LevelScene scene, LevelRuntime rt)
    {
        var guard = 0; var sawChooser = false;
        while (rt.Phase != LevelPhase.Battle && guard++ < 50000)
        {
            if (rt.Phase == LevelPhase.Chooser)
            {
                if (sawChooser) throw new Exception("4-4 chooser stuck after confirm");
                sawChooser = true;
                ConfirmChooser(scene);
            }
            rt.SeekTo(rt.TimelineTick + 1);
        }
        await Frames(2);
        return rt.Phase == LevelPhase.Battle;
    }

    private async Task RunMainAsync()
    {
        Directory.CreateDirectory(Path.Combine(_outDir, "profiles"));
        if (File.Exists(ProfilePath)) File.Delete(ProfilePath);
        OS.SetEnvironment("PVZ_PROFILE_PATH", ProfilePath);
        var data = GameDataLoader.LoadEmbedded();
        var unlocks = data.Plants.Select(p => p.Id).Distinct().ToList();
        if (!unlocks.Contains("SHOVEL")) unlocks.Add("SHOVEL");
        var p = UserProfileStore.LoadOrCreate(newProfileName: "TacoE2E");
        p.Name = "TacoE2E"; p.Level = 34; p.AdventureFinished = false; p.Coins = 0; p.CoinsEarnedTotal = 0;
        p.Purchases = 0; p.Unlocks = unlocks; p.NeedsMagicTacoReward = false; p.MagicTacoRewardLevel = 0;
        p.StorePurchases = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        UserProfileStore.SetLanguage(p, "en");
        UserProfileStore.Save(p);

        var packed = GD.Load<PackedScene>("res://src/Scenes/LevelScene.tscn") ?? throw new Exception("LevelScene.tscn missing");
        var scene = packed.Instantiate<LevelScene>();
        typeof(LevelScene).GetField("_levelId", Flags)!.SetValue(scene, "4-4");
        typeof(LevelScene).GetField("_seed", Flags)!.SetValue(scene, Seed);
        AddChild(scene);
        await Frames(3);
        var rt = Fld<LevelRuntime>(scene, "_runtime");
        var def = rt.Definition;
        Check("real shipped 4-4.json boots Intro: v3, taco reward, next 4-5",
            rt.Phase == LevelPhase.Intro && def.Id == "4-4" && def.SchemaVersion == 3 &&
            def.Reward?.EffectiveKind == "taco" && def.Reward.EffectiveAwardStoreIntro == 601 &&
            def.Reward.EffectiveAwardAction == "openStore" && def.Reward.EffectiveAwardTitleKey == "FOUND_TACO" &&
            def.NextLevel == "4-5", $"phase={rt.Phase} id={def.Id} schema={def.SchemaVersion} kind={def.Reward?.EffectiveKind} next={def.NextLevel}");
        Check("4-4 reward is not a seed: seeds empty, no unlock ids, Taco.png",
            def.Reward!.Seeds.Count == 0 && def.Reward.GetUnlockIds().Count == 0 &&
            def.Reward.EffectiveDropTexture == "Taco.png" && def.Reward.EffectiveAwardArt == "Taco.png",
            $"seeds={def.Reward.Seeds.Count} unlocks={def.Reward.GetUnlockIds().Count} drop={def.Reward.EffectiveDropTexture}");

        var battle = await PumpToBattle(scene, rt);
        Check("real 4-4 reaches Battle via chooser/ready (timeline 9780, 6 cards, 20 waves, no Dave)",
            battle && rt.Phase == LevelPhase.Battle && rt.TimelineTick == 9780 && rt.BattleTick == 1 &&
            rt.BattleCards.Count == 6 && rt.WaveCount == 20 && def.Dave == null,
            $"phase={rt.Phase} timeline={rt.TimelineTick} btick={rt.BattleTick} cards={rt.BattleCards.Count} waves={rt.WaveCount}");

        // ---- real final wave: wave index 19 -> SpawnWave(20); wait for all staged followers
        SetFld(rt, "_waveCountdownStart", 1);
        SetFld(rt, "_waveCountdown", 0);
        SetFld(rt, "_zombieHealthToNextWave", -1);
        SetFld(rt, "_hugeWaveCountdown", 0);
        SetFld(rt, "_waveIndex", rt.WaveCount - 1);
        rt.Step();
        var spawnGuard = 0;
        while (rt.PendingWaveSpawnCount > 0 && spawnGuard++ < 20000) rt.Step();
        rt.Step(); // TrackLastAliveZombie sees the released final wave
        Check("real 4-4 wave 20 (index 19) spawned: WaveIndex==WaveCount, pending=0, staged plan populated",
            rt.WaveIndex == rt.WaveCount && rt.PendingWaveSpawnCount == 0 && rt.WaveZombiePlan.Count > 0,
            $"wave={rt.WaveIndex}/{rt.WaveCount} pending={rt.PendingWaveSpawnCount} plan={rt.WaveZombiePlan.Count} pump={spawnGuard}");
        var combat = rt.Bridge as IActorCombatBridge ?? throw new Exception("IActorCombatBridge missing");
        var firstAlive = combat.SnapshotActors().Where(s => s.IsZombie && s.IsAlive).ToList();
        Check("final-wave living zombies exist on the 4-4 board", firstAlive.Count > 0,
            $"alive={firstAlive.Count} ids=[{string.Join(",", firstAlive.Select(a => a.ActorId).Distinct())}]");
        await Capture("01_44_final_wave_living");

        // kill all but one, re-evaluating the live snapshot in case a death spawns something
        var killGuard = 0;
        while (rt.AliveEnemyZombieCount > 1 && killGuard++ < 30)
        {
            var alive = combat.SnapshotActors().Where(s => s.IsZombie && s.IsAlive).ToList();
            if (alive.Count <= 1) break;
            for (var i = 0; i < alive.Count - 1; i++) combat.KillActorWithLoot(alive[i].Handle);
            rt.Step();
        }
        var aliveNow = combat.SnapshotActors().Where(s => s.IsZombie && s.IsAlive).ToList();
        Check("all final-wave zombies except one die through KillActorWithLoot; no award drop yet",
            aliveNow.Count == 1 && rt.AliveEnemyZombieCount == 1 && !rt.LevelAwardActive,
            $"alive={aliveNow.Count}/{rt.AliveEnemyZombieCount} award={rt.LevelAwardActive} loops={killGuard}");
        var last = aliveNow[^1];
        var lastKilled = combat.KillActorWithLoot(last.Handle);
        var awardWait = 0;
        while (!rt.LevelAwardActive && awardWait++ < 1000) rt.Step();
        var trackedX = Fld<float>(rt, "_lastZombieX");
        var trackedY = Fld<float>(rt, "_lastZombieY");
        Check("last real final-wave zombie death triggers COIN_TACO at the last zombie rect centre",
            lastKilled && rt.LevelAwardActive && rt.LevelAwardKind == "taco" && rt.LevelAwardSeedId.Length == 0 &&
            ReferenceEquals(rt.LevelAwardReward, def.Reward) && MathF.Abs(rt.LevelAwardX - (trackedX + 40f)) < 0.01f &&
            MathF.Abs(rt.LevelAwardY - (trackedY + 20f)) < 0.01f && rt.AliveEnemyZombieCount == 0,
            $"lastKilled={lastKilled} active={rt.LevelAwardActive} kind={rt.LevelAwardKind} seed='{rt.LevelAwardSeedId}' pos=({F(rt.LevelAwardX)},{F(rt.LevelAwardY)}) exp=({F(trackedX + 40f)},{F(trackedY + 20f)}) wait={awardWait}");

        // ---- COIN_TACO landing geometry
        var fallSteps = 0;
        while (!rt.LevelAwardLanded && fallSteps++ < 800) rt.Step();
        var lx = rt.LevelAwardX; var ly = rt.LevelAwardY;
        var vis = (Rect2)CallInstance(scene, "LevelAwardVisualRect")!;
        var hit = (Rect2)CallInstance(scene, "LevelAwardHitRect")!;
        var pick = (Vector2)CallStatic(typeof(LevelScene), "LevelAwardPickupOrigin", lx, ly, def.Reward)!;
        var centre = (Vector2)CallStatic(typeof(LevelScene), "LevelAwardCollectCenter", lx, ly, def.Reward)!;
        Check("COIN_TACO lands as 80x80 Taco.png at coin origin; pickup +40,-20; collect centre +40,+40; logical 80x80 hit rect",
            rt.LevelAwardLanded && MathF.Abs(vis.Position.X - lx) < 0.01f && MathF.Abs(vis.Position.Y - ly) < 0.01f &&
            MathF.Abs(vis.Size.X - 80f) < 0.01f && MathF.Abs(vis.Size.Y - 80f) < 0.01f &&
            hit == new Rect2(lx, ly, 80f, 80f) && pick == new Vector2(lx + 40f, ly - 20f) && centre == new Vector2(lx + 40f, ly + 40f),
            $"steps={fallSteps} coin=({F(lx)},{F(ly)}) rect={vis} hit={hit} pickup={pick} centre={centre}");
        await Capture("02_44_coin_taco_landed");

        // ---- real click on the landed coin: tap2 only, then 600-tick white fade -> Won
        var audio = Fld<LevelAudioBridge>(scene, "_audio");
        var cueBefore = audio.CueLog.Count;
        var coinCenter = new Vector2(lx + 40f, ly + 40f);
        await Click(coinCenter);
        var collectCues = audio.CueLog.Skip(cueBefore).ToList();
        Check("real mouse click on landed COIN_TACO starts Coin::Collect; cues tap2 only (no seedlift)",
            rt.LevelAwardCollecting && rt.Phase == LevelPhase.Battle &&
            collectCues.Count(c => c == "sfx:tap2.ogg") == 1 && !collectCues.Contains("sfx:seedlift.ogg"),
            $"collecting={rt.LevelAwardCollecting} cues=[{string.Join(",", collectCues)}]");
        var wonTick = -1;
        for (var t = 1; t <= 600; t++)
        {
            rt.Step();
            if (rt.Phase == LevelPhase.Won) { wonTick = t; break; }
        }
        Check("COIN_TACO collect -> 600-tick white fade -> Phase.Won", wonTick == 600 && rt.Phase == LevelPhase.Won,
            $"wonTick={wonTick} phase={rt.Phase}");
        await Frames(6);
        var saved = ReadProfile();
        var persisted = Fld<bool>(scene, "_awardCompletionPersisted");
        var coinsBeforeStore = saved.Coins;
        var earnedBeforeStore = saved.CoinsEarnedTotal;
        Check("4-4 completion persisted: Level 35, NeedsMagicTacoReward=true target 35, not finished, no seed unlock added",
            persisted && saved.Level == 35 && saved.NeedsMagicTacoReward && saved.MagicTacoRewardLevel == 35 &&
            !saved.AdventureFinished && saved.Unlocks.Count == unlocks.Count,
            $"persisted={persisted} level={saved.Level} flag={saved.NeedsMagicTacoReward} target={saved.MagicTacoRewardLevel} finished={saved.AdventureFinished} coins={coinsBeforeStore} earned={earnedBeforeStore}");
        GD.Print($"R150 after 4-4 win: level={saved.Level} flag={saved.NeedsMagicTacoReward} target={saved.MagicTacoRewardLevel} coins={coinsBeforeStore}");

        for (var i = 0; i < 220; i++) rt.Step();
        await Frames(2);
        var screenLayer = scene.GetType().GetField("_awardScreenLayer", Flags)!.GetValue(scene) as CanvasItem;
        var fadeLayer = scene.GetType().GetField("_awardScreenFadeLayer", Flags)!.GetValue(scene) as CanvasItem;
        var loc = Fld<LevelLocalization>(scene, "_loc");
        var title = (string)(CallStatic(typeof(LevelScene), "AwardTitleFor", loc, def.Reward) ?? string.Empty);
        var name = (string)(CallStatic(typeof(LevelScene), "AwardItemNameFor", loc, def.Reward) ?? string.Empty);
        var desc = (string)(CallStatic(typeof(LevelScene), "AwardItemDescriptionFor", loc, def.Reward) ?? string.Empty);
        var button = (string)(CallStatic(typeof(LevelScene), "AwardNextLevelLabelFor", loc, def.Reward) ?? string.Empty);
        Check("real 4-4 AwardScreen: layer visible/fade hidden; FOUND_TACO/TACO/TACO_DESCRIPTION + CONTINUE (EN)",
            rt.Phase == LevelPhase.Won && rt.AwardScreenTicks >= 180 && screenLayer?.Visible == true && fadeLayer?.Visible == false &&
            title == "You found a taco!" && name == "Taco" && desc == "What are you going to do with a taco?" && button == "Continue",
            $"ticks={rt.AwardScreenTicks} layer={screenLayer?.Visible} fade={fadeLayer?.Visible} title='{title}' name='{name}' desc='{desc}' button='{button}'");
        await Capture("03_44_award_found_taco");

        // ---- real CONTINUE click -> real StoreScreenOverlay SetupForIntro(601) (NO selfTest)
        var primary = (Rect2)typeof(LevelScene).GetMethod("AwardPrimaryRectFor", Flags)!.Invoke(null, new object?[] { def.Reward })!;
        await Click(primary.GetCenter());
        await Frames(4);
        var overlay = scene.AwardStoreOverlay;
        Check("real CONTINUE click opens the real store overlay at IntroDialogIndex 601 (AwardScreen aLevel35 path)",
            scene.IsAwardStoreOpen && overlay != null && GodotObject.IsInstanceValid(overlay) &&
            overlay.IntroMode && overlay.IntroDialogIndex == 601 && overlay.Profile.Level == 35 &&
            overlay.Profile.NeedsMagicTacoReward && !Fld<bool>(scene, "_awardNextLevelRequested"),
            $"open={scene.IsAwardStoreOpen} overlay={(overlay == null ? "null" : overlay.Name)} intro={overlay?.IntroDialogIndex} nextRequested={Fld<bool>(scene, "_awardNextLevelRequested")}");
        if (overlay == null) return;
        overlay.DevAdvanceTicks(200);
        Check("601 bubble after Dave enters; hatch closed/locked",
            overlay.DaveMessageIndex == 601 && overlay.BubbleClickToContinue && !overlay.HatchOpen && overlay.StoreDaveButtonsLocked &&
            overlay.DaveMessageRaw.Contains("MAGIC TACO", StringComparison.Ordinal),
            $"msg={overlay.DaveMessageIndex} raw='{overlay.DaveMessageRaw}' hatch={overlay.HatchOpen} locked={overlay.StoreDaveButtonsLocked}");
        await Capture("04_44_store_601_magic_taco");
        overlay.AdvanceStoreDaveDialogue(); // 602
        overlay.AdvanceStoreDaveDialogue(); // 603
        var disk603 = ReadProfile();
        Check("real 4-4 path 603: flag+target cleared and persisted; diamond coin spawned at (65,505) age 0; coins not yet credited",
            overlay.DaveMessageIndex == 603 && !disk603.NeedsMagicTacoReward && disk603.MagicTacoRewardLevel == 0 &&
            overlay.TacoDiamondActive && overlay.TacoDiamondAge == 0 && overlay.TacoDiamondPosition == new Vector2(65f, 505f) &&
            disk603.Coins == coinsBeforeStore && overlay.TacoDiamondPaidCount == 0,
            $"msg={overlay.DaveMessageIndex} flag={disk603.NeedsMagicTacoReward} target={disk603.MagicTacoRewardLevel} active={overlay.TacoDiamondActive} pos={overlay.TacoDiamondPosition} coins={disk603.Coins}/{coinsBeforeStore}");
        overlay.AdvanceStoreDaveDialogue(); // 604
        overlay.AdvanceStoreDaveDialogue(); // 605
        overlay.AdvanceStoreDaveDialogue(); // 606
        Check("604..606: trace 601..606; 606 opens hatch timer 150",
            overlay.DaveMessageIndex == 606 && overlay.HatchTicks == 150 && overlay.HatchOpen &&
            overlay.StoreDaveDialogueTrace.SequenceEqual(new[] { "601", "602", "603", "604", "605", "606" }),
            $"msg={overlay.DaveMessageIndex} hatch={overlay.HatchTicks} trace=[{string.Join(",", overlay.StoreDaveDialogueTrace)}]");
        overlay.AdvanceStoreDaveDialogue(); // end of 606 dialogue
        var payGuard = 0;
        while ((overlay.TacoDiamondActive || overlay.TacoDiamondPaidCount == 0 || overlay.HatchTicks > 0 || !overlay.IsInteractive) && payGuard++ < 600)
            overlay.DevAdvanceTicks(1);
        var afterDiamond = ReadProfile();
        Check("taco diamond scores once: +100 coins, persisted; store interactive after 606 hatch timer",
            overlay.TacoDiamondPaidCount == 1 && afterDiamond.Coins == coinsBeforeStore + 100 &&
            afterDiamond.CoinsEarnedTotal == earnedBeforeStore + 100 && overlay.State.Coins == afterDiamond.Coins &&
            overlay.HatchOpen && !overlay.StoreDaveButtonsLocked && overlay.IsInteractive && overlay.DaveMessageIndex == -1,
            $"paid={overlay.TacoDiamondPaidCount} coins={afterDiamond.Coins} before={coinsBeforeStore} earned={afterDiamond.CoinsEarnedTotal}/{earnedBeforeStore} ticks={overlay.StoreTimeTicks} interactive={overlay.IsInteractive} guard={payGuard}");
        await Capture("05_44_store_diamond_scored");
        var coinsAfterDiamond = afterDiamond.Coins;

        // ---- close store: AwardScreen starts the real 4-5 transition (selfTest false)
        await Click(StoreScreenOverlay.BackButtonRect.GetCenter());
        await Frames(4);
        var transition = StartupTransition.Instance;
        Check("store Back click -> AwardScreen next-level route requests RequestBattle(4-5); no selftest shortcut",
            scene.AwardStoreOverlay == null && !scene.IsAwardStoreOpen && Fld<bool>(scene, "_awardNextLevelRequested") &&
            Fld<string>(scene, "_awardNextLevelId") == "4-5" && !Fld<bool>(scene, "_selfTest") &&
            transition != null && transition.IsTransitioning && transition.PendingLevelId == "4-5",
            $"open={scene.IsAwardStoreOpen} requested={Fld<bool>(scene, "_awardNextLevelRequested")} next='{Fld<string>(scene, "_awardNextLevelId")}' selftest={Fld<bool>(scene, "_selfTest")} transitioning={transition?.IsTransitioning} pending='{transition?.PendingLevelId}'");
        var afterDiamond2 = ReadProfile();
        Check("after close (before 4-5): flag stays false, coins still = before+100, level 35",
            !afterDiamond2.NeedsMagicTacoReward && afterDiamond2.MagicTacoRewardLevel == 0 &&
            afterDiamond2.Coins == coinsBeforeStore + 100 && afterDiamond2.Level == 35,
            $"flag={afterDiamond2.NeedsMagicTacoReward} target={afterDiamond2.MagicTacoRewardLevel} coins={afterDiamond2.Coins} level={afterDiamond2.Level}");

        // ---- root-level observer survives the real ChangeSceneToFile and checks actual 4-5
        var observer = new TacoEndToEndObserver { Name = "R150TacoE2EObserver", OutDir = _outDir, Tag = _tag };
        GetTree().Root.AddChild(observer);
        GD.Print("R150 handoff: observer added to SceneTree.Root; letting StartupTransition ChangeSceneToFile(4-5) run at timeScale 1");
        Engine.MaxFps = 60;
        Engine.TimeScale = 1.0;
        // Return: this probe is the current scene and will be freed by ChangeSceneToFile.
    }
}

/// <summary>Survives the 4-4 AwardScreen RequestBattle scene change, then verifies the real 4-5.
/// Boot/ScaryPotter/Dave 2500 followed by a full 3-stage clear and the duplicate-diamond check.</summary>
public partial class TacoEndToEndObserver : Node
{
    private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;
    public string OutDir = "";
    public string Tag = "r150";
    private bool _started;
    private double _waited;
    private int _waitFrames;

    private async Task Frames(int n)
    {
        for (var i = 0; i < n; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    private async Task Shot(string name)
    {
        await Frames(2);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        var img = GetViewport().GetTexture()?.GetImage();
        if (img == null) { R150TacoEndToEndProbe.Check("capture " + name, false, "null viewport image"); return; }
        if (img.GetWidth() != 800 || img.GetHeight() != 600) img.Resize(800, 600, Image.Interpolation.Bilinear);
        var path = Path.Combine(OutDir, Tag + "_" + name + ".png");
        var e = img.SavePng(path);
        R150TacoEndToEndProbe.Check("capture " + name, e == Error.Ok && File.Exists(path), path);
    }

    public override void _Process(double delta)
    {
        if (_started) return;
        _waited += delta;
        _waitFrames++;
        var tree = GetTree();
        if (tree.CurrentScene is LevelScene scene)
        {
            var rt = scene.GetType().GetField("_runtime", Flags)?.GetValue(scene) as LevelRuntime;
            if (rt != null)
            {
                _started = true;
                GD.Print($"R150 observer: new current scene LevelScene after {_waitFrames} frames; runtime id={rt.Definition.Id} phase={rt.Phase}");
                // Keep time running until StartupTransition finished its fade-in, otherwise the black
                // fade ColorRect stays on top (and screenshots would be black). RunAsync zeroes it next.
                _ = RunAsync(scene, rt);
                return;
            }
        }
        if (_waited > 25.0)
        {
            _started = true;
            R150TacoEndToEndProbe.Check("real StartupTransition delivered the 4-5 LevelScene within 25s", false,
                $"current={tree.CurrentScene?.Name} frames={_waitFrames} waited={_waited:F1}");
            R150TacoEndToEndProbe.SummaryAndQuit();
        }
    }

    private async Task RunAsync(LevelScene scene, LevelRuntime rt)
    {
        try
        {
            await Frames(2);
            // Wait for the real StartupTransition fade-out + ChangeScene + fade-in to reach Idle at
            // timeScale 1 (otherwise its black fade layer would cover every 4-5 screenshot). The
            // 4-5 intro pauses at its first Dave dialogue until we click AdvanceDaveDialogue below.
            var trans = StartupTransition.Instance;
            var transGuard = 0;
            while (trans != null && trans.IsTransitioning && transGuard++ < 900) await Frames(1);
            Engine.TimeScale = 0.0;
            await Frames(2);
            GD.Print($"R150 observer: StartupTransition idle={trans != null && !trans.IsTransitioning} after {transGuard} fade frames; 4-5 phase={rt.Phase} timeline={rt.TimelineTick}");
            var def = rt.Definition;
            var startProfile = ReadProfile();
            var coinsAt45Start = startProfile.Coins;
            var earnedAt45Start = startProfile.CoinsEarnedTotal;
            R150TacoEndToEndProbe.Check("real ChangeSceneToFile delivered 4-5: v3 night, ScaryPotter active, 15 stage0 pots, Dave 2500 variant",
                def.Id == "4-5" && def.NextLevel == "4-6" && def.SchemaVersion == 3 && rt.Phase == LevelPhase.Intro &&
                rt.ScaryPotterActive && rt.Plan.MinigameMode == "scary_potter" && rt.ScaryPotterStage == 0 && rt.ScaryPotterPotCount == 15 &&
                def.Dave?.Variants?.Any(v => v.StartKey == 2500) == true &&
                def.Intro?.HouseLabel?.TextKey == "PLAYERS_HOUSE" && def.Background?.Texture == "background2.jpg",
                $"id={def.Id} phase={rt.Phase} scary={rt.ScaryPotterActive} mode={rt.Plan.MinigameMode} stage={rt.ScaryPotterStage} pots={rt.ScaryPotterPotCount} dave={def.Dave?.Variants?.Count}");
            R150TacoEndToEndProbe.Check("after entering 4-5: flag false, target 0, Level 35, coins = before+100 (no extra diamond on entry)",
                !startProfile.NeedsMagicTacoReward && startProfile.MagicTacoRewardLevel == 0 && startProfile.Level == 35 &&
                startProfile.Coins == coinsAt45Start,
                $"flag={startProfile.NeedsMagicTacoReward} target={startProfile.MagicTacoRewardLevel} level={startProfile.Level} coins={startProfile.Coins}");
            await Shot("06_45_intro_dave2500");

            // ---- real 4-5 Dave 2500 intro: [2500,2501,2502], BattleStartTick 9050
            var trace = new List<int>();
            var guard = 0;
            while (rt.Phase != LevelPhase.Battle && guard++ < 200000)
            {
                if (rt.Phase == LevelPhase.Intro && rt.DaveDialogueActive)
                {
                    if (trace.Count == 0 || trace[^1] != rt.DaveMessageIndex) trace.Add(rt.DaveMessageIndex);
                    rt.AdvanceDaveDialogue();
                }
                else rt.SeekTo(rt.TimelineTick + 1);
            }
            R150TacoEndToEndProbe.Check("4-5 Dave 2500 intro lines [2500,2501,2502] -> Battle at BattleStartTick 9050",
                rt.Phase == LevelPhase.Battle && trace.SequenceEqual(new[] { 2500, 2501, 2502 }) && rt.BattleStartTick == 9050,
                $"phase={rt.Phase} trace=[{string.Join(",", trace)}] start={rt.BattleStartTick} timeline={rt.TimelineTick} guard={guard}");
            R150TacoEndToEndProbe.Check("4-5 Battle start: ScaryPotter stage0 15 pots, hidden CHERRYBOMB seed bank (Y=-87, sun 0), 6 mowers idle",
                rt.ScaryPotterActive && rt.ScaryPotterStage == 0 && rt.ScaryPotterPotCount == 15 &&
                rt.SeedBankSlideOffsetY == -87f && rt.BattleCards.Count == 1 && rt.BattleCards[0].SeedId == "CHERRY_BOMB" &&
                rt.Sun == 0 && Enumerable.Range(0, 6).All(row => rt.MowerPhaseFor(row) == MowerPhase.Idle),
                $"stage={rt.ScaryPotterStage} pots={rt.ScaryPotterPotCount} bankY={rt.SeedBankSlideOffsetY} cards={rt.BattleCards.Count}/{rt.BattleCards.FirstOrDefault()?.SeedId} sun={rt.Sun}");
            await Shot("07_45_battle_scarypotter_stage0");

            // ---- drive the real 3-stage ScaryPotter to completion (Dave 2700/2800 dialogs included)
            var clearGuard = 0;
            var clickAt = new Vector2(400f, 300f);
            while (rt.Phase != LevelPhase.Won && clearGuard++ < 400000)
            {
                if (rt.LevelAwardActive)
                {
                    // Collect once when landed; while the 600-tick fade is collecting we must keep
                    // stepping (CollectLevelAward is a no-op while collecting; repeating it would
                    // spin the probe forever).
                    if (rt.LevelAwardLanded && !rt.LevelAwardCollecting) rt.CollectLevelAward();
                    else rt.Step();
                    continue;
                }
                if (rt.ScaryPotterDaveTalking)
                {
                    // HandleBattleClick only consumes a click while a DIALOGUE line is active; Dave can also
                    // be in the leaving animation (ScaryPotterDaveTalking true, dialogue false): then the board
                    // must keep ticking or the loop would stall in the leaving state (r146 steps in this case).
                    if (rt.ScaryPotterBattleDaveDialogueActive)
                        R150TacoEndToEndProbe.CallInstance(scene, "HandleBattleClick", clickAt);
                    else
                        rt.Step();
                    continue;
                }
                if (rt.ScaryPotterPotCount > 0)
                {
                    foreach (var pot in rt.ScaryPots.Where(x => x.IsAlive).ToList()) rt.ScaryPotterOpenPot(pot);
                    continue;
                }
                if (rt.AliveEnemyZombieCount > 0)
                {
                    var bridge = rt.Bridge as IActorCombatBridge ?? throw new Exception("IActorCombatBridge missing in 4-5");
                    foreach (var zombie in bridge.SnapshotActors().Where(s => s.IsZombie && s.IsAlive).Select(s => s.Handle).ToList())
                        bridge.ApplyDamageToActor(zombie, 1_000_000, DamageKind.Normal);
                    continue;
                }
                rt.Step();
            }
            R150TacoEndToEndProbe.Check("4-5 three ScaryPotter stages completed -> final SPLIT_PEA seed award -> Won",
                rt.Phase == LevelPhase.Won && rt.LevelAwardSeedId == "SPLIT_PEA" && rt.ScaryPotterStage == 2 &&
                rt.ScaryPotterPotCount == 0 && rt.AliveEnemyZombieCount == 0 &&
                def.Reward?.EffectiveKind == "seed" && def.Reward.EffectiveSeedId == "SPLIT_PEA",
                $"phase={rt.Phase} award={rt.LevelAwardSeedId} stage={rt.ScaryPotterStage} pots={rt.ScaryPotterPotCount} zombies={rt.AliveEnemyZombieCount} guard={clearGuard}");
            await Frames(6);
            var after45 = ReadProfile();
            var mowerAdded = rt.MowerCoinsSpawned * CoinRules.GoldValue;
            var walletDelta = rt.CoinsCollected; // money scored in the 4-5 battle (mower payout + any loot)
            R150TacoEndToEndProbe.Check("after finishing 4-5: Level 36, flag false/target 0, no duplicate COIN_DIAMOND; wallet delta == runtime CoinsCollected, DiamondsCollected==0",
                after45.Level == 36 && !after45.NeedsMagicTacoReward && after45.MagicTacoRewardLevel == 0 && !after45.AdventureFinished &&
                rt.DiamondsCollected == 0 && rt.WalletCoins == after45.Coins &&
                after45.Coins == coinsAt45Start + walletDelta && after45.CoinsEarnedTotal == earnedAt45Start + walletDelta &&
                after45.Coins < coinsAt45Start + 100 && rt.MowerCoinsSpawned == 6 && mowerAdded == 30 && walletDelta >= mowerAdded,
                $"level={after45.Level} flag={after45.NeedsMagicTacoReward} target={after45.MagicTacoRewardLevel} coins={after45.Coins} start={coinsAt45Start} delta={walletDelta} mowerAdded={mowerAdded} spawned={rt.MowerCoinsSpawned} diamonds={rt.DiamondsCollected} earned={after45.CoinsEarnedTotal}/{earnedAt45Start}");
            R150TacoEndToEndProbe.Check("4-5 end has no taco store overlay (the 601 intro is not re-triggered); 4-5 award is SPLIT_PEA, next 4-6",
                scene.AwardStoreOverlay == null && !scene.IsAwardStoreOpen && rt.LevelAwardSeedId == "SPLIT_PEA" &&
                def.NextLevel == "4-6" && def.Reward?.EffectiveAwardAction == string.Empty,
                $"storeOpen={scene.IsAwardStoreOpen} award={rt.LevelAwardSeedId} next={def.NextLevel} action='{def.Reward?.EffectiveAwardAction}'");
            for (var i = 0; i < 220; i++) rt.Step();
            await Frames(2);
            await Shot("08_45_won_split_pea_award");
        }
        catch (Exception exception)
        {
            R150TacoEndToEndProbe.Check("real 4-5 leg completed without exception", false, exception.ToString());
        }
        finally
        {
            Engine.TimeScale = 0.0;
            R150TacoEndToEndProbe.SummaryAndQuit();
        }
    }

    private UserProfile ReadProfile()
    {
        var path = Path.Combine(OutDir, "profiles", Tag + "_profile.json");
        OS.SetEnvironment("PVZ_PROFILE_PATH", path);
        return UserProfileStore.LoadOrCreate();
    }
}
