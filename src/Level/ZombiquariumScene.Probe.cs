using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.UI.Audio;
using PVZGodotZP.UI.Menus;

namespace PVZGodotZP.Level;

/// <summary>
/// Command-line probe for Zombiquarium (only active with --zombiquarium-probe=full|award|lose|pause).
/// Runs the production scene/state and writes real-window screenshots + a PASS/FAIL report.
/// </summary>
internal sealed class ZombiquariumProbeDriver
{
    private readonly string _mode;
    private readonly string _shotDir;
    private readonly string _reportPath;
    private readonly List<string> _lines = new();
    private int _pass;
    private int _fail;
    private bool _started;

    public int SeedSalt => 0;
    public bool SuppressExit => true;

    private ZombiquariumProbeDriver(string mode, string shotDir, string reportPath)
    {
        _mode = mode;
        _shotDir = shotDir;
        _reportPath = reportPath;
    }

    public static ZombiquariumProbeDriver? TryCreate(ZombiquariumScene scene)
    {
        string? mode = null, shotDir = "", report = "";
        foreach (var raw in OS.GetCmdlineUserArgs())
        {
            if (!raw.StartsWith("--", StringComparison.Ordinal)) continue;
            var text = raw[2..];
            var eq = text.IndexOf('=');
            var key = (eq >= 0 ? text[..eq] : text).ToLowerInvariant();
            var value = eq >= 0 ? text[(eq + 1)..] : "true";
            if (key == "zombiquarium-probe") mode = value;
            else if (key == "zombiquarium-shot-dir") shotDir = value;
            else if (key == "zombiquarium-report") report = value;
        }
        if (string.IsNullOrWhiteSpace(mode) || mode is "off" or "0") return null;
        if (string.IsNullOrWhiteSpace(shotDir)) shotDir = Path.Combine(Path.GetTempPath(), "pvz_zombiquarium_shots");
        return new ZombiquariumProbeDriver(mode!, shotDir, report);
    }

    public void OnReady(ZombiquariumScene scene)
    {
        if (_started) return;
        _started = true;
        GD.Print($"ZOMBIQUARIUM probe start mode={_mode} shots={_shotDir}");
        // Freeze real-time stepping BEFORE any _Process frame mutates AutoCollectSuns/sun state.
        scene.ProbeManualClock = true;
        scene.SetProbeSuppressExit(true);
        scene.Simulation.AutoCollectSuns = false;
        _ = RunGuardedAsync(scene);
    }

    public void Tick(double delta) { }

    private void Check(string name, bool condition, string detail = "")
    {
        if (condition) _pass++; else _fail++;
        var line = (condition ? "PASS" : "FAIL") + " | " + name + (detail.Length > 0 ? " | " + detail : string.Empty);
        _lines.Add(line);
        GD.Print("ZQ_CHECK " + line);
    }

    private async Task RunGuardedAsync(ZombiquariumScene scene)
    {
        try { await RunAsync(scene); }
        catch (Exception exception)
        {
            Check("probe.exception", false, exception.GetType().Name + ": " + exception.Message + " | " + exception.StackTrace?.Split('\n')[0]);
            Finish(scene);
        }
    }

    private static async Task Frames(Node node, int count)
    {
        for (var i = 0; i < count; i++)
            await node.ToSignal(node.GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    private async Task Shot(ZombiquariumScene scene, string name)
    {
        await Frames(scene, 2);
        var image = scene.GetViewport().GetTexture().GetImage();
        if (image == null) { Check("shot." + name, false, "viewport image null"); return; }
        Directory.CreateDirectory(_shotDir);
        var path = Path.Combine(_shotDir, name + ".png");
        var error = image.SavePng(path);
        Check("shot." + name, error == Error.Ok && File.Exists(path), $"{path} {image.GetWidth()}x{image.GetHeight()}");
    }

    private void Finish(ZombiquariumScene scene)
    {
        var summary = $"ZOMBIQUARIUM_PROBE mode={_mode} pass={_pass} fail={_fail}";
        _lines.Add(summary);
        GD.Print(summary);
        if (!string.IsNullOrWhiteSpace(_reportPath))
        {
            try
            {
                var dir = Path.GetDirectoryName(_reportPath);
                if (!string.IsNullOrWhiteSpace(dir)) Directory.CreateDirectory(dir);
                File.WriteAllLines(_reportPath, _lines);
            }
            catch (Exception exception) { GD.PrintErr("probe report write failed: " + exception.Message); }
        }
        scene.GetTree().Quit(_fail == 0 ? 0 : 1);
    }

    private async Task RunAsync(ZombiquariumScene scene)
    {
        await Frames(scene, 4);
        if (!scene.IsStarted)
        {
            Check("scene.started", false, "_Ready failed before probe");
            Finish(scene);
            return;
        }
        scene.ProbeManualClock = true;
        scene.SetProbeSuppressExit(true);
        if (_mode == "full") await RunFull(scene);
        else if (_mode == "award") await RunAward(scene);
        else if (_mode == "lose") await RunLose(scene);
        else if (_mode == "pause") await RunPause(scene);
        else Check("probe.mode", false, "unknown mode " + _mode);
        Finish(scene);
    }

    // ---------------------------------------------------------------- pure simulation checks

    private void PureChecks()
    {
        // Initial state (Challenge::InitLevel 524-529).
        var s = new ZombiquariumSimulation(12345u, false, 0, 25);
        Check("sim.initial.zombies", s.Zombies.Count == 2, $"count={s.Zombies.Count}");
        Check("sim.initial.sun", s.SunMoney == 50, $"sun={s.SunMoney}");
        Check("sim.initial.advice", s.AdviceKey == "ADVICE_ZOMBIQUARIUM_CLICK_TO_FEED" && s.AdviceTicksRemaining == 500,
            $"key={s.AdviceKey} ticks={s.AdviceTicksRemaining}");
        Check("sim.initial.zombie_state", s.Zombies[0].Phase == ZombiquariumZombiePhase.Drift &&
            s.Zombies[0].PhaseCounter == 200 && s.Zombies[0].BodyHealth == 200 && s.Zombies[0].BodyMaxHealth == 300 &&
            s.Zombies[0].SummonCounter is >= 200 and <= 400 && s.Zombies[0].PosX is >= 50 and <= 650 &&
            s.Zombies[0].PosY is >= 100 and <= 400, $"z0=({s.Zombies[0].PosX:F1},{s.Zombies[0].PosY:F1}) summon={s.Zombies[0].SummonCounter} rate={s.Zombies[0].AnimRateFps:F2}");
        // Packets unaffordable at 50 sun.
        Check("sim.packet0.unaffordable", !s.TryClickPacket(0) && s.Zombies.Count == 2 && s.SunMoney == 50 && s.OutOfMoneyCounter == 70,
            $"sun={s.SunMoney} zombies={s.Zombies.Count} out={s.OutOfMoneyCounter}");
        // Brain feeding region/cost/max-3 (Challenge::ZombiquariumMouseDown).
        var fed = s.TryFeedAt(400, 260);
        Check("sim.feed.ok", fed && s.Brains.Count == 1 && s.SunMoney == 45 && s.Brains[0].PosX == 385f && s.Brains[0].PosY == 245f && s.Brains[0].Counter == 0,
            $"brains={s.Brains.Count} sun={s.SunMoney} pos=({s.Brains[0].PosX},{s.Brains[0].PosY})");
        Check("sim.feed.outside_tank", !s.TryFeedAt(79, 260) && !s.TryFeedAt(400, 89) && !s.TryFeedAt(721, 260) && s.Brains.Count == 1 && s.SunMoney == 45);
        Check("sim.feed.boundary_inclusive", s.TryFeedAt(80, 90) && s.TryFeedAt(720, 430) && s.Brains.Count == 3 && s.SunMoney == 35,
            $"brains={s.Brains.Count} sun={s.SunMoney}");
        Check("sim.feed.max3", !s.TryFeedAt(400, 260) && s.Brains.Count == 3 && s.SunMoney == 35, $"brains={s.Brains.Count} sun={s.SunMoney}");
        // Brain ageing/movement and zombie eating (+200 HP cap 300, bite hold, back to swim).
        var s2 = new ZombiquariumSimulation(777u, false, 0, 25) { BiteAnimTicks = 63, DeathAnimTicks = 265 };
        var z = s2.Zombies[0];
        z.BodyHealth = 140; z.PosX = 300f; z.PosY = 200f; z.VelX = 0f; z.VelZ = 0f; z.Phase = ZombiquariumZombiePhase.Drift; z.PhaseCounter = 999;
        Check("sim.eat.setup", s2.TryFeedAt(330, 255), $"brain=({s2.Brains[0].PosX},{s2.Brains[0].PosY})");
        s2.StepTicks(15);
        Check("sim.brain.counter15", s2.Brains.Count == 1 && s2.Brains[0].Counter == 15, $"counter={s2.Brains[0].Counter} y={s2.Brains[0].PosY:F2}");
        s2.StepTicks(1);
        Check("sim.eat.happens", s2.Brains.Count == 0 && z.Phase == ZombiquariumZombiePhase.Bite && z.BodyHealth == 300 && z.Anim == ZombiquariumAnim.Bite && z.AnimRateFps == 24f,
            $"brains={s2.Brains.Count} phase={z.Phase} hp={z.BodyHealth} anim={z.Anim} rate={z.AnimRateFps}");
        s2.StepTicks(63);
        Check("sim.bite.hold_then_swim", z.Phase == ZombiquariumZombiePhase.Drift && z.Anim == ZombiquariumAnim.Swim && z.PhaseCounter == 100,
            $"phase={z.Phase} anim={z.Anim} phaseCounter={z.PhaseCounter} rate={z.AnimRateFps:F2}");
        // SUN production + damage every 100 ticks + death timing.
        var s3 = new ZombiquariumSimulation(4242u, false, 0, 25);
        s3.StepTicks(400);
        Check("sim.sun_spawned_by_400", s3.SunsSpawned >= 1, $"sunsSpawned={s3.SunsSpawned}");
        Check("sim.zombie_damage_100ticks", s3.Zombies[0].BodyHealth <= 170 || s3.Zombies[0].Age < 100,
            $"age={s3.Zombies[0].Age} hp={s3.Zombies[0].BodyHealth}");
        var s4 = new ZombiquariumSimulation(99u, false, 0, 25);
        s4.StepTicks(3600);
        Check("sim.starve.lose", s4.Lost && s4.Zombies.Count == 0 && s4.SunsSpawned >= 2, $"lost={s4.Lost} zombies={s4.Zombies.Count} suns={s4.SunsSpawned}");
        // Award selection: fresh trophy (1 diamond, 100) vs repeat money bag (5 gold, 25).
        CheckAwardSimulation(false, ZombiquariumAwardKind.Trophy, 1, CoinKind.Diamond, 100);
        CheckAwardSimulation(true, ZombiquariumAwardKind.MoneyBag, 5, CoinKind.Gold, 25);
        // Trophy count does NOT turn the Zombiquarium packet into a gold-sunflower coin (Challenge::SpawnLevelAward).
        var s47 = new ZombiquariumSimulation(31337u, false, 47, 25);
        PumpTo1000(s47);
        s47.TryClickPacket(1);
        Check("sim.award.47th_trophy_coin_is_trophy", s47.AwardKind == ZombiquariumAwardKind.Trophy && s47.AwardCoin != null,
            $"awardKind={s47.AwardKind}");
    }

    private void PumpTo1000(ZombiquariumSimulation sim)
    {
        sim.AutoCollectSuns = true;
        for (var i = 0; i < 30; i++) sim.SpawnSnorkel();
        for (var i = 0; i < 120 && sim.SunMoney < 1000 && !sim.Lost; i++) sim.StepTicks(50);
    }

    private void CheckAwardSimulation(bool beaten, ZombiquariumAwardKind expectedKind, int count, CoinKind coinKind, int totalValue)
    {
        var sim = new ZombiquariumSimulation(20261229u, beaten, 0, 25);
        PumpTo1000(sim);
        Check($"sim.award.{(beaten ? "repeat" : "fresh")}.has1000", sim.SunMoney >= 1000, $"sun={sim.SunMoney} tick={sim.Tick}");
        var before = sim.SunMoney;
        var clicked = sim.TryClickPacket(1);
        var values = 0;
        foreach (var c in sim.Coins) values += c.Value;
        Check($"sim.award.{(beaten ? "repeat" : "fresh")}.kind", clicked && sim.AwardKind == expectedKind && sim.AwardCoin != null && sim.LevelAwardSpawned,
            $"kind={sim.AwardKind} awardCoin={(sim.AwardCoin != null)}");
        Check($"sim.award.{(beaten ? "repeat" : "fresh")}.fanout", sim.Coins.Count == count && values == totalValue && sim.Coins[0].Kind == coinKind && sim.Coins[0].FromPresent,
            $"coins={sim.Coins.Count} values={values} kind={(sim.Coins.Count > 0 ? sim.Coins[0].Kind.ToString() : "-")}");
        Check($"sim.award.{(beaten ? "repeat" : "fresh")}.cost_and_fade", sim.SunMoney == before - 1000 && sim.FadeCounter == 600,
            $"sun={sim.SunMoney} fade={sim.FadeCounter}");
        sim.StepTicks(600);
        Check($"sim.award.{(beaten ? "repeat" : "fresh")}.won_and_wallet", sim.Won && sim.Coins.Count == 0 && sim.CoinsScored == count && sum(sim.CoinScoredValues) == totalValue,
            $"won={sim.Won} coinsScored={sim.CoinsScored} values={string.Join(",", sim.CoinScoredValues)}");
    }

    private static int sum(List<int> values)
    {
        var total = 0;
        foreach (var value in values) total += value;
        return total;
    }

    // ---------------------------------------------------------------- scene: full fresh run

    private async Task RunFull(ZombiquariumScene scene)
    {
        PureChecks();
        var sim = scene.Simulation;
        var levelBefore = scene.Profile.Level;
        var unlocksBefore = scene.Profile.Unlocks?.Count ?? 0;
        var finishedBefore = scene.Profile.AdventureFinished;
        var recordBefore = UserProfileStore.GetChallengeRecord(scene.Profile, MiniGameCatalog.ZombiquariumLevelId);
        Check("scene.initial", sim.Zombies.Count == 2 && sim.SunMoney == 50 && sim.AdviceKey == "ADVICE_ZOMBIQUARIUM_CLICK_TO_FEED",
            $"zombies={sim.Zombies.Count} sun={sim.SunMoney} advice={sim.AdviceKey}");
        await Shot(scene, "01_initial");
        // Unaffordable packet click via the scene input path (buzzer + outOfMoneyCounter=70, no purchase).
        scene.ProbeLeftClick(new Vector2(110f, 40f));
        Check("scene.packet0.unaffordable_click", sim.Zombies.Count == 2 && sim.SunMoney == 50 && sim.OutOfMoneyCounter > 0,
            $"zombies={sim.Zombies.Count} sun={sim.SunMoney} out={sim.OutOfMoneyCounter}");
        // 650 ticks without clicks: zombies produce standing suns, advice cycles to COLLECT_SUN and then expires.
        scene.AdvanceFixedTicks(650);
        Check("scene.suns.spawned", sim.SunsSpawned > 0 && sim.Suns.Count > 0, $"spawned={sim.SunsSpawned} live={sim.Suns.Count}");
        Check("scene.advice.collect_sun_seen", sim.HelpWasDisplayed(ZombiquariumAdviceType.CollectSun));
        await Shot(scene, "02_suns_after_650");
        // Collect the first standing sun through the real coin hit-test (COIN_SUN 90x90 rect).
        if (sim.Suns.Count > 0)
        {
            var firstSun = sim.Suns[0];
            var sunId = firstSun.Id;
            var sunBefore = sim.SunMoney;
            scene.ProbeLeftClick(new Vector2(firstSun.X, firstSun.Y));
            var collectedFlag = false;
            foreach (var sun in sim.Suns) if (sun.Id == sunId && sun.Collected) collectedFlag = true;
            Check("scene.sun.click_starts_collect", collectedFlag, $"id={sunId} pos=({firstSun.X:F1},{firstSun.Y:F1})");
            scene.AdvanceFixedTicks(200);
            Check("scene.sun.click_credits_25", sim.SunMoney == sunBefore + sim.SunValue && sim.SunsCollected >= 1,
                $"sun {sunBefore}->{sim.SunMoney} collected={sim.SunsCollected}");
        }
        else Check("scene.sun.click_starts_collect", false, "no standing sun at tick 650");
        // Feed via real left click at the tank centre -> brain counter 0 and 5 sun spent.
        var sunBeforeFeed = sim.SunMoney;
        scene.ProbeLeftClick(new Vector2(400f, 260f));
        Check("scene.feed.click", sim.Brains.Count == 1 && sim.SunMoney == sunBeforeFeed - 5 && sim.Brains[0].PosX == 385f,
            $"brains={sim.Brains.Count} sun {sunBeforeFeed}->{sim.SunMoney}");
        scene.AdvanceFixedTicks(20);
        Check("scene.brain.falls", sim.Brains.Count == 1 && sim.Brains[0].Counter == 20 && sim.Brains[0].PosY >= 247.9f,
            $"counter={sim.Brains[0].Counter} y={sim.Brains[0].PosY:F2}");
        await Shot(scene, "03_brain_feed");
        // Right-click glass tap + pause dialog (menu click), resume via Escape.
        scene.ProbeRightClick(new Vector2(600f, 500f));
        scene.ProbeLeftClick(new Vector2(716f, 13f));
        Check("scene.pause.open", scene.IsPaused, $"paused={scene.IsPaused}");
        await Shot(scene, "04_pause_dialog");
        scene.ProbeEscape();
        Check("scene.pause.esc_resume", !scene.IsPaused);
        // Buy one Snorkel with real packet click after auto-collect fills the bank to 100.
        sim.AutoCollectSuns = true;
        for (var i = 0; i < 160 && sim.SunMoney < 100; i++) scene.AdvanceFixedTicks(20);
        var sunBeforeBuy = sim.SunMoney;
        var zombiesBeforeBuy = sim.Zombies.Count;
        scene.ProbeLeftClick(new Vector2(110f, 40f));
        Check("scene.packet0.buy_snorkel", sim.Zombies.Count == zombiesBeforeBuy + 1 && sim.SunMoney == sunBeforeBuy - 100 && sim.PlantingParticleSerial >= 1,
            $"zombies {zombiesBeforeBuy}->{sim.Zombies.Count} sun {sunBeforeBuy}->{sim.SunMoney} splash={sim.PlantingParticleSerial}");
        Check("scene.tutorial.bought_snorkel", sim.TutorialState is ZombiquariumTutorialState.BoughtSnorkel or ZombiquariumTutorialState.ClickTrophy,
            $"state={sim.TutorialState} arrow={sim.TutorialArrowPacket}");
        scene.AdvanceFixedTicks(8);
        await Shot(scene, "05_bought_snorkel");
        // Speed the aquarium up for the probe only: extra direct Snorkels, auto-collected suns until 1000.
        for (var i = 0; i < 26; i++) sim.SpawnSnorkel();
        for (var i = 0; i < 260 && sim.SunMoney < 1000; i++) scene.AdvanceFixedTicks(20);
        Check("scene.tutorial.click_trophy_ready", sim.SunMoney >= 1000 && sim.TutorialState is ZombiquariumTutorialState.BoughtSnorkel or ZombiquariumTutorialState.ClickTrophy,
            $"sun={sim.SunMoney} state={sim.TutorialState} arrow={sim.TutorialArrowPacket} progress={sim.ProgressMeterWidth}");
        // Advance one tick if arrow is between its Bought/Click alternation so the arrow is visible.
        if (sim.TutorialArrowPacket != 1) scene.AdvanceFixedTicks(1);
        Check("scene.tutorial.trophy_arrow", sim.TutorialArrowPacket == 1 || sim.SunMoney > 1000, $"arrow={sim.TutorialArrowPacket} sun={sim.SunMoney}");
        await Shot(scene, "06_trophy_ready");
        // Click the trophy packet at its real bank coordinates (x 144..194, y 8..78).
        var sunBeforeTrophy = sim.SunMoney;
        var coinsBefore = sim.Coins.Count;
        var tickBeforeTrophy = sim.Tick;
        scene.ProbeLeftClick(new Vector2(169f, 48f));
        Check("scene.trophy.click_spawns_award", sim.LevelAwardSpawned && sim.AwardKind == ZombiquariumAwardKind.Trophy && sim.AwardCoin != null && sim.FadeCounter == 600,
            $"kind={sim.AwardKind} fade={sim.FadeCounter} award={(sim.AwardCoin != null)}");
        Check("scene.trophy.cost_and_fanout", sim.SunMoney == sunBeforeTrophy - 1000 && sim.Coins.Count == coinsBefore + 1,
            $"sun {sunBeforeTrophy}->{sim.SunMoney} coins {coinsBefore}->{sim.Coins.Count}");
        if (sim.AwardCoin != null && sim.Coins.Count > 0)
        {
            var fan = sim.Coins[sim.Coins.Count - 1];
            Check("scene.trophy.fanout_geometry", fan.Kind == CoinKind.Diamond && fan.Value == 100 && fan.X == 245f && fan.Y == 105f && MathF.Abs(fan.VelocityX) < 0.001f && MathF.Abs(fan.VelocityY + 5f) < 0.001f,
                $"kind={fan.Kind} value={fan.Value} pos=({fan.X},{fan.Y}) vel=({fan.VelocityX:F2},{fan.VelocityY:F2})");
            Check("scene.trophy.award_origin", sim.AwardCoin.PosX == 240f && sim.AwardCoin.PosY == 120f && sim.AwardCoin.Width == 83 && sim.AwardCoin.Height == 63,
                $"award=({sim.AwardCoin.PosX},{sim.AwardCoin.PosY}) {sim.AwardCoin.Width}x{sim.AwardCoin.Height}");
        }
        if (sim.AwardCoin != null && sim.Coins.Count == 0) Check("scene.trophy.fanout_created", false, "no fanout coin");
        // EN1051 Challenge::SpawnLevelAward 2267: PARTICLE_SCREEN_FLASH at (400,300) on
        // RENDER_LAYER_TOP. The scene drains the award event after this single sim tick; the
        // fullscreen particle then waits for its first presented frame (shot below).
        scene.AdvanceFixedTicks(1);
        Check("scene.trophy.screen_flash_spawned", scene.ScreenFlashSpawnCount == 1 && scene.ActiveScreenFlashCount > 0,
            $"spawns={scene.ScreenFlashSpawnCount} live={scene.ActiveScreenFlashCount}");
        await Shot(scene, "07a_award_screen_flash");
        scene.AdvanceFixedTicks(11);
        await Shot(scene, "07_award_fanout");
        Check("scene.award.scale_curve", sim.AwardCoin != null && sim.AwardCoin.Scale > 1.0f && sim.AwardCoin.Counter == 12 && sim.FadeCounter == 588,
            $"scale={sim.AwardCoin?.Scale:F3} counter={sim.AwardCoin?.Counter} fade={sim.FadeCounter}");
        scene.AdvanceFixedTicks(120);
        Check("scene.trophy.screen_flash_finished", scene.ScreenFlashSpawnCount == 1 && scene.ActiveScreenFlashCount == 0,
            $"spawns={scene.ScreenFlashSpawnCount} live={scene.ActiveScreenFlashCount}");
        await Shot(scene, "08_award_collect");
        for (var i = 0; i < 20 && sim.Coins.Count > 0; i++) scene.AdvanceFixedTicks(20);
        Check("scene.award.fanout_scored", scene.CoinsScoredTotal == 100 && sim.Coins.Count == 0 && sim.CoinsScored == 1,
            $"sceneScored={scene.CoinsScoredTotal} simScored={sim.CoinsScored} live={sim.Coins.Count}");
        var remaining = Math.Max(0, sim.FadeCounter);
        if (remaining > 0) scene.AdvanceFixedTicks(remaining);
        Check("scene.win.completed", sim.Won, $"won={sim.Won} tick={sim.Tick}");
        Check("scene.win.record_persisted", scene.AwardCompletionPersisted && !scene.AwardSaveFailed, $"persisted={scene.AwardCompletionPersisted} failed={scene.AwardSaveFailed}");
        var after = UserProfileStore.LoadOrCreate();
        var recordAfter = UserProfileStore.GetChallengeRecord(after, MiniGameCatalog.ZombiquariumLevelId);
        Check("scene.win.record_add1", recordBefore == 0 && recordAfter == 1, $"record {recordBefore}->{recordAfter}");
        Check("scene.win.no_adventure_advance", after.Level == levelBefore && (after.Unlocks?.Count ?? 0) == unlocksBefore && after.AdventureFinished == finishedBefore,
            $"level {levelBefore}->{after.Level} unlocks {unlocksBefore}->{after.Unlocks?.Count ?? 0} finished={after.AdventureFinished}");
        Check("scene.win.wallet_persisted", after.Coins >= 100, $"profileCoins={after.Coins}");
        Check("scene.win.no_awardscreen_returns_page", !scene.IsAwardScreen && scene.ExitRequested, $"awardScreen={scene.IsAwardScreen} exit={scene.ExitRequested}");
        GD.Print($"ZOMBIQUARIUM full_ticks={sim.Tick} tickAtTrophy={tickBeforeTrophy} sun={sim.SunMoney}");
    }

    // ---------------------------------------------------------------- scene: award screen (AdventureFinished + first clear)

    private async Task RunAward(ZombiquariumScene scene)
    {
        var sim = scene.Simulation;
        var before = UserProfileStore.GetChallengeRecord(scene.Profile, MiniGameCatalog.ZombiquariumLevelId);
        var finishedBefore = scene.Profile.AdventureFinished;
        var levelBefore = scene.Profile.Level;
        var goldExpected = (scene.Profile.ChallengeRecords?.Count ?? 0) + 1 >= 48;
        sim.AutoCollectSuns = true;
        for (var i = 0; i < 30; i++) sim.SpawnSnorkel();
        for (var i = 0; i < 260 && sim.SunMoney < 1000; i++) scene.AdvanceFixedTicks(20);
        Check("award.pre.sun1000", sim.SunMoney >= 1000, $"sun={sim.SunMoney} tick={sim.Tick}");
        scene.ProbeLeftClick(new Vector2(169f, 48f));
        Check("award.pre.levelAward", sim.LevelAwardSpawned && sim.FadeCounter == 600, $"fade={sim.FadeCounter}");
        for (var guard = 0; guard < 8 && !sim.Won; guard++) scene.AdvanceFixedTicks(Math.Max(1, sim.FadeCounter));
        Check("award.won", sim.Won, $"tick={sim.Tick}");
        Check("award.classic_screen_expected", scene.IsAwardScreen && finishedBefore, $"show={scene.IsAwardScreen} finishedAtStart={finishedBefore}");
        Check("award.gold_screen_matches_48_trophies", scene.AwardGoldScreen == goldExpected, $"gold={scene.AwardGoldScreen} expected={goldExpected} totalAfter={scene.TotalTrophiesAfter} challengePage={scene.ChallengePageTrophiesAfter}");
        Check("award.record_saved", before == 0 && scene.AwardCompletionPersisted, $"before={before} persisted={scene.AwardCompletionPersisted}");
        var audio = AudioDirector.Instance;
        Check("award.music_zen", audio?.CurrentMusic?.Track == "zen_garden", $"track={audio?.CurrentMusic?.Track}");
        Check("award.no_adventure_advance", scene.Profile.Level == levelBefore && scene.Profile.AdventureFinished == finishedBefore, $"level={scene.Profile.Level}");
        // Let the 180-tick award fade-in finish on real frames, then capture the screen.
        await Shot(scene, "award_early_fade");
        for (var i = 0; i < 1400 && scene.AwardFadeInCounter > 0; i++) await Frames(scene, 1);
        Check("award.fadein_finished", scene.AwardFadeInCounter == 0, $"counter={scene.AwardFadeInCounter}");
        await Shot(scene, goldExpected ? "award_gold_screen" : "award_trophy_screen");
        scene.ProbeLeftClick(new Vector2(402f, 521f));
        Check("award.main_button_returns", scene.ExitRequested, $"exit={scene.ExitRequested}");
    }

    // ---------------------------------------------------------------- scene: loss flow

    private async Task RunLose(ZombiquariumScene scene)
    {
        var sim = scene.Simulation;
        var recordBefore = UserProfileStore.GetChallengeRecord(scene.Profile, MiniGameCatalog.ZombiquariumLevelId);
        Check("lose.initial", sim.Zombies.Count == 2 && sim.SunMoney == 50);
        sim.AutoCollectSuns = false;
        for (var i = 0; i < 80 && !scene.IsLostDialog; i++) scene.AdvanceFixedTicks(50);
        Check("lose.dialog", scene.IsLostDialog && sim.Lost && sim.Zombies.Count == 0, $"dialog={scene.IsLostDialog} lost={sim.Lost} zombies={sim.Zombies.Count} tick={sim.Tick}");
        Check("lose.no_record", UserProfileStore.GetChallengeRecord(scene.Profile, MiniGameCatalog.ZombiquariumLevelId) == recordBefore, $"record={recordBefore}");
        await Shot(scene, "gameover_dialog");
        scene.ProbeLeftClick(new Vector2(716f, 13f));
        Check("lose.main_menu_button", scene.ExitRequested, $"exit={scene.ExitRequested}");
    }

    private async Task RunPause(ZombiquariumScene scene)
    {
        scene.ProbeLeftClick(new Vector2(716f, 13f));
        Check("pause.menu_button_opens", scene.IsPaused, $"paused={scene.IsPaused}");
        await Shot(scene, "pause_dialog");
        scene.ProbeLeftClick(new Vector2(393f, 370f));
        Check("pause.resume_button", !scene.IsPaused, $"paused={scene.IsPaused}");
        scene.ProbeEscape();
        Check("pause.esc_opens", scene.IsPaused);
        scene.ProbeEscape();
        Check("pause.esc_resumes", !scene.IsPaused);
    }
}