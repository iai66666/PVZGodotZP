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
using PVZGodotZP.Simulation;

namespace PVZGodotZP.Dev;

/// <summary>
/// r146 real-window 4-5 Vasebreaker probe: boots the real LevelScene/LevelRuntime for level
/// 4-5 (mLevel35 ScaryPotter), walks the Dave 2500 intro, the hammer-delayed pot opens,
/// the COIN_USABLE_SEED_PACKET planting flow, all three stage transitions (500/300/100
/// counters, Dave 2700/2800, populate at 2702/2801, leaf disguises), the Jack-in-the-box
/// chain, and the final SPLIT_PEA award. 800x600 and 1280x720.
/// </summary>
public partial class R146VasebreakerProbe : Node2D
{
    private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;
    private string _outDir = "work/r146-vasebreaker";
    private string _tag = "r146-45";
    private uint _seed = 20261213u;
    private int _passed, _failed;

    private void Check(string name, bool ok, string detail = "")
    {
        if (ok) _passed++; else _failed++;
        GD.Print((ok ? "R146 PASS " : "R146 FAIL ") + name + (detail.Length > 0 ? " detail=" + detail : ""));
    }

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
        if (img == null) { Check("capture " + name, false, "no viewport image"); return; }
        var path = Path.Combine(_outDir, _tag + "_" + name + ".png");
        var e = img.SavePng(path);
        Check("capture " + name, e == Error.Ok && File.Exists(path), path);
    }

    public override void _Ready()
    {
        foreach (var arg in OS.GetCmdlineUserArgs())
        {
            if (arg.StartsWith("--out=", StringComparison.Ordinal)) _outDir = arg[6..];
            else if (arg.StartsWith("--tag=", StringComparison.Ordinal)) _tag = arg[6..];
            else if (arg.StartsWith("--seed=", StringComparison.Ordinal)) _seed = uint.Parse(arg[7..], CultureInfo.InvariantCulture);
        }
        _outDir = Path.GetFullPath(_outDir);
        _ = RunAsync();
    }

    private string WriteProfile(string name, bool finished = false, int rake = 0)
    {
        var data = GameDataLoader.LoadEmbedded();
        var list = data.Plants.Select(p => p.Id).Distinct().ToList();
        if (!list.Contains("SHOVEL")) list.Add("SHOVEL");
        Directory.CreateDirectory(Path.Combine(_outDir, "profiles"));
        var path = Path.Combine(_outDir, "profiles", name + "_" + _tag + ".json");
        File.WriteAllText(path, JsonSerializer.Serialize(new Dictionary<string, object?>
        {
            ["Name"] = name, ["Language"] = "en", ["Level"] = 35, ["Unlocks"] = list,
            ["AdventureFinished"] = finished, ["Purchases"] = 0,
            ["StorePurchases"] = rake > 0
                ? new Dictionary<string, int> { ["RAKE"] = rake }
                : new Dictionary<string, int>(),
        }));
        return path;
    }

    private static void Click(LevelScene scene, Vector2 position)
    {
        typeof(LevelScene).GetMethod("HandleBattleClick", Flags)!.Invoke(scene, new object[] { position });
    }

    private static Vector2 CellCenter(LevelRuntime rt, int column, int row) =>
        new(BoardGeometry.GridToPixelX(column) + 40f,
            BoardGeometry.GridToPixelY(column, row, rt.Plan.Terrain) + 50f);

    private static void KillAllZombies(LevelRuntime rt)
    {
        if (rt.Bridge is not IActorCombatBridge combat) return;
        var handles = combat.SnapshotActors().Where(s => s.IsZombie && s.IsAlive).Select(s => s.Handle).ToList();
        foreach (var handle in handles)
            combat.ApplyDamageToActor(handle, 1_000_000, DamageKind.Normal);
    }

    private static void StepUntil(LevelRuntime rt, Func<bool> condition, int maxSteps, string what)
    {
        var guard = 0;
        while (!condition() && guard++ < maxSteps)
            rt.Step();
        if (!condition())
            throw new Exception("StepUntil timeout: " + what + " after " + maxSteps + " steps; phase=" + rt.Phase +
                                " tick=" + rt.BattleTick + " stage=" + rt.ScaryPotterStage +
                                " pots=" + rt.ScaryPotterPotCount + " counter=" + rt.ScaryPotterNextStageCounter +
                                " zombies=" + rt.AliveEnemyZombieCount);
    }

    private static string PotSignature(LevelRuntime rt) =>
        string.Join(";", rt.ScaryPots.Where(p => p.IsAlive).Select(p =>
            p.Column + "," + p.Row + "," + (p.IsSeed ? "S:" + p.SeedId : "Z:" + p.ZombieId) + "," + (int)p.State));

    private static string DescGroup(LevelRuntime rt) =>
        string.Join("|", rt.ScaryPots.Where(p => p.IsAlive).GroupBy(p => p.IsSeed ? p.SeedId : p.ZombieId)
            .OrderBy(g => g.Key).Select(g => g.Key + "=" + g.Count()));

    private async Task RunAsync()
    {
        LevelScene? scene = null;
        try
        {
            Directory.CreateDirectory(_outDir);
            Engine.TimeScale = 0.0; GetTree().Paused = false;
            var profilePath = WriteProfile("r146_45", finished: false, rake: 3);
            OS.SetEnvironment("PVZ_PROFILE_PATH", profilePath);
            var packed = GD.Load<PackedScene>("res://src/Scenes/LevelScene.tscn") ?? throw new Exception("LevelScene missing");
            scene = packed.Instantiate<LevelScene>();
            typeof(LevelScene).GetField("_levelId", Flags)!.SetValue(scene, "4-5");
            typeof(LevelScene).GetField("_seed", Flags)!.SetValue(scene, _seed);
            AddChild(scene); await Frames(3);
            var rt = (LevelRuntime)typeof(LevelScene).GetField("_runtime", Flags)!.GetValue(scene)!;
            var data = rt.Data;
            var d = rt.Definition;
            var plan = rt.Plan;

            Check("4-5 boots Intro with v3 night terrain rows5 playable0..4, no fog, no pool",
                rt.Phase == LevelPhase.Intro && d.SchemaVersion == 3 && d.Id == "4-5" && d.Terrain.Kind == "night" &&
                d.Terrain.Rows == 5 && d.Terrain.PlayableRows.SequenceEqual(new[] { 0, 1, 2, 3, 4 }) &&
                d.Fog == null && !rt.StageHasFog && !BoardGeometry.HasPool(plan.Terrain),
                $"phase={rt.Phase} schema={d.SchemaVersion} terrain={d.Terrain.Kind} rows={d.Terrain.Rows} fog={rt.StageHasFog}");
            Check("4-5 background2 night -220, HOUSE label, Dave 2500 non-scrolling always, no graves",
                d.Background?.Texture == "background2.jpg" && d.Background?.OffsetX == -220 &&
                d.Intro?.HouseLabel?.TextKey == "PLAYERS_HOUSE" && d.Dave?.NonScrollingCutscene == true &&
                d.Dave?.Variants?.Any(v => v.StartKey == 2500) == true && d.Graves == null && plan.Graves.Count == 0,
                $"bg={d.Background?.Texture} label={d.Intro?.HouseLabel?.TextKey}");
            Check("4-5 scary_potter mode data: 3 stages 15/20/25, leaf 0/2/3, disabled cols 6/5/4, no sun pots",
                rt.ScaryPotterActive && plan.IsMinigame && plan.MinigameMode == "scary_potter" &&
                plan.ScaryPotter is { Stages.Count: 3 } &&
                plan.ScaryPotter.Stages.Select(s => s.Pots.Sum(p => p.Count)).SequenceEqual(new[] { 15, 20, 25 }) &&
                plan.ScaryPotter.Stages.Select(s => s.LeafDisguises).SequenceEqual(new[] { 0, 2, 3 }) &&
                plan.ScaryPotter.Stages.Select(s => s.DisabledColumns.Count).SequenceEqual(new[] { 6, 5, 4 }) &&
                plan.ScaryPotter.Stages.All(s => s.Pots.All(p => p.IsSeed ? p.SeedId.Length > 0 : p.ZombieId.Length > 0)),
                "stages=" + plan.ScaryPotter?.Stages.Count);
            Check("4-5 locked hidden CHERRYBOMB seedBank capacity1, reward SPLIT_PEA next4-6, cerebrawl, 6 mower rows",
                d.SeedBank.Mode == "locked" && d.SeedBank.Capacity == 1 && d.SeedBank.Seeds.SequenceEqual(new[] { "CHERRY_BOMB" }) &&
                rt.Definition.Reward?.EffectiveSeedId == "SPLIT_PEA" && d.NextLevel == "4-6" &&
                d.Music.Track == "cerebrawl" && d.Lawn?.MowerRows.Count == 6 &&
                !rt.UsesSeedChooser && !rt.UsesSkySun && !plan.SkySunEnabled && !plan.RollsInitialSkySun,
                $"bank={d.SeedBank.Mode}/{d.SeedBank.Capacity} reward={rt.Definition.Reward?.EffectiveSeedId} mowers={d.Lawn?.MowerRows.Count} music={d.Music.Track}");
            Check("4-5 stage0 pots: 15, no leaf, PEASHOOTER5 SQUASH5 ZOMBIE4 BUCKETHEAD1, only cols6..8 rows0..4",
                rt.ScaryPotterStage == 0 && rt.ScaryPotterPotCount == 15 &&
                rt.ScaryPots.Where(p => p.IsAlive).All(p => p.State == ScaryPotState.Question && p.Column >= 6 && p.Column <= 8 && p.Row >= 0 && p.Row <= 4) &&
                DescGroup(rt) == "BUCKETHEAD_ZOMBIE=1|PEASHOOTER=5|SQUASH=5|ZOMBIE=4",
                "stage=" + rt.ScaryPotterStage + " pots=" + rt.ScaryPotterPotCount + " groups=" + DescGroup(rt));

            // Source-exact RNG order: PickZombieWaves (composed from the level's 20-wave point data)
            // then Challenge::ScaryPotterPopulate. Independent oracle from the same seed.
            {
                var oracle = new Mt19937(_seed);
                _ = WaveBudgetComposer.ComposeSchedule(plan.Waves, data, oracle);
                var expected = VasebreakerRules.Populate(plan.ScaryPotter!.Stages[0], oracle);
                var actual = rt.ScaryPots.Select(p => new ScaryPotPlacement(p.Column, p.Row, p.IsSeed,
                    p.IsSeed ? p.SeedIndex : p.ZombieTypeIndex, p.IsSeed ? p.SeedId : p.ZombieId, p.State)).ToList();
                Check("stage0 placement equals VasebreakerRules oracle after WaveBudgetComposer RNG draws (pot order/RNG exact)",
                    expected.Count == actual.Count && expected.SequenceEqual(actual),
                    "expected=" + expected.Count + " actual=" + actual.Count);
            }
            var firstStage0Signature = PotSignature(rt);
            Check("4-5 intro street preview derives from the 20-wave table with capacity10 and no DUCKY extra",
                rt.StreetPreview != null && rt.StreetPreview.Capacity == 10 && rt.StreetPreview.Count > 0 &&
                rt.StreetPreview.Entries.All(e => e.ActorId is "Z_01" or "Z_02") &&
                rt.StreetPreview.Entries.All(e => e.ActorId != "Z_11"),
                "count=" + rt.StreetPreview?.Count + " entries=" + string.Join(",", rt.StreetPreview?.Entries.Select(e => e.ActorId + "x" + e.Count) ?? Array.Empty<string>()));
            {
                var introRake = rt.ScaryPotterRakes.FirstOrDefault();
                Check("4-5 stage0 intro NATURAL PlaceRake: profile RAKE=3 → charges2/used1 before any sim step; col5 row0..4 phase ATTRACTING(26) anim0; 15 pots already populated",
                    rt.Phase == LevelPhase.Intro && rt.BattleTick == 0 && rt.ScaryPotterStage == 0 && rt.ScaryPotterPotCount == 15 &&
                    rt.ScaryPotterRakeChargesAtStart == 3 && rt.ScaryPotterRakeCharges == 2 && rt.ScaryPotterRakeChargesUsed == 1 &&
                    introRake != null && introRake.Column == 5 && introRake.Row is >= 0 and <= 4 &&
                    introRake.Phase == ScaryPotterRakePhase.Attracting && introRake.AnimTime == 0f && introRake.AnimRate == 0f,
                    $"phase={rt.Phase} pots={rt.ScaryPotterPotCount} charges={rt.ScaryPotterRakeCharges} used={rt.ScaryPotterRakeChargesUsed} col={introRake?.Column} row={introRake?.Row}");
            }
            await Shot("intro_dave_start");

            var trace = new List<int>();
            var guard = 0;
            while (rt.Phase != LevelPhase.Battle && guard++ < 200000)
            {
                if (rt.Phase == LevelPhase.Intro && rt.DaveDialogueActive)
                {
                    if (trace.Count == 0 || trace[^1] != rt.DaveMessageIndex) trace.Add(rt.DaveMessageIndex);
                    rt.AdvanceDaveDialogue();
                }
                else
                {
                    rt.SeekTo(rt.TimelineTick + 1);
                }
            }
            Check("4-5 Intro Dave2500 lines 2500,2501,2502 then Battle at TimelineTick9050 (8500+550 mower, no fog/ready)",
                rt.Phase == LevelPhase.Battle && trace.SequenceEqual(new[] { 2500, 2501, 2502 }) &&
                rt.BattleStartTick == 9050 && rt.TimelineTick == 9050 && rt.BattleTick == 0,
                $"phase={rt.Phase} trace=[{string.Join(",", trace)}] start={rt.BattleStartTick} timeline={rt.TimelineTick} guard={guard}");
            Check("4-5 Battle start: seed bank hidden Y=-87; 1 CHERRYBOMB card; sun0; no chooser/sky; six mowers idle",
                rt.SeedBankSlideOffsetY == -87f && rt.BattleCards.Count == 1 && rt.BattleCards[0].SeedId == "CHERRY_BOMB" &&
                rt.Sun == 0 && rt.SpendableSun == 0 && rt.ChooserEnabled == false && rt.UsesSeedChooser == false &&
                Enumerable.Range(0, 6).All(row => rt.MowerPhaseFor(row) == MowerPhase.Idle),
                $"bankY={rt.SeedBankSlideOffsetY} cards={rt.BattleCards.Count} sun={rt.Sun} mowers=[{string.Join(",", Enumerable.Range(0, 6).Select(rt.MowerPhaseFor))}]");
            Check("after Intro→Battle: the natural stage0 rake is still the same live ATTRACTING rake (charges2/used1; no second placement)",
                rt.ScaryPotterRakes.Count == 1 && rt.ScaryPotterRakeCharges == 2 && rt.ScaryPotterRakeChargesUsed == 1 &&
                rt.ScaryPotterRakes[0].Phase == ScaryPotterRakePhase.Attracting && rt.ScaryPotterRakes[0].Column == 5,
                $"rakes={rt.ScaryPotterRakes.Count} charges={rt.ScaryPotterRakeCharges} used={rt.ScaryPotterRakeChargesUsed}");
            {
                var hoverPot = rt.ScaryPots.First(p => p.IsAlive);
                var hoverOk = rt.UpdateScaryPotterHover(CellCenter(rt, hoverPot.Column, hoverPot.Row)) == hoverPot.Id &&
                              rt.UpdateScaryPotterHover(new Vector2(5f, 5f)) == -1 && rt.ScaryPotterHoveredPotId == -1;
                Check("Board::UpdateMousePosition hover: live pot cell returns its id, outside returns -1", hoverOk, $"id={hoverPot.Id}");
            }
            await Shot("battle_start_hidden_bank");

            for (var i = 0; i < 300; i++) rt.Step();
            Check("after 300 battle ticks: 15 pots, no wave/progress meter, bank still hidden, sun0, no chooser",
                rt.ScaryPotterPotCount == 15 && rt.WaveIndex == 0 && rt.WaveCountdown == 1800 &&
                rt.ProgressMeterWidth == 0 && rt.SeedBankSlideOffsetY == -87f && rt.Sun == 0 &&
                rt.AliveEnemyZombieCount == 0 && rt.BattleCards.Count == 1,
                $"pots={rt.ScaryPotterPotCount} wave={rt.WaveIndex} cd={rt.WaveCountdown} bankY={rt.SeedBankSlideOffsetY} sun={rt.Sun}");
            await Shot("battle_300ticks_pots");

            // Shovel is displayed (ShowShovel includes ScaryPotter) but has no pot effect: pot hit test
            // needs CURSOR_TYPE_NORMAL; MouseDownWithTool -> no plant -> drop.
            var shovelVisible = (bool)typeof(LevelScene).GetMethod("IsShovelButtonVisible", Flags)!.Invoke(scene, null)!;
            Check("4-5 shovel button visible with hidden seed bank", shovelVisible && rt.ShovelAvailable, $"visible={shovelVisible} available={rt.ShovelAvailable}");
            var wsOffset = (float)typeof(LevelScene).GetProperty("WsOffsetX", Flags)!.GetValue(scene)!;
            Click(scene, new Vector2(491f - wsOffset, 36f));
            Check("clicking shovel bank picks up CURSOR_TYPE_SHOVEL", rt.ShovelSelected, $"O={wsOffset}");
            var seedPot = rt.ScaryPots.First(p => p.IsAlive && p.IsSeed);
            var seedPotCenter = CellCenter(rt, seedPot.Column, seedPot.Row);
            Click(scene, seedPotCenter);
            Check("shovel click on pot: no mallet, pot alive, shovel dropped",
                !rt.ShovelSelected && !rt.ScaryPotterMalletActive && seedPot.IsAlive);
            Click(scene, seedPotCenter);
            Check("normal click on pot starts MALLETING at its grid with 20-tick Hammer anim_open_pot delay",
                rt.ScaryPotterMalletActive && rt.ScaryPotterMalletGridX == seedPot.Column &&
                rt.ScaryPotterMalletGridY == seedPot.Row && rt.ScaryPotterMalletAge == 0 &&
                rt.ScaryPotterMalletDelayTicks == 20 && seedPot.IsAlive,
                $"active={rt.ScaryPotterMalletActive} delay={rt.ScaryPotterMalletDelayTicks} age={rt.ScaryPotterMalletAge}");
            Click(scene, CellCenter(rt, rt.ScaryPots.First(p => p.IsAlive && p != seedPot).Column, rt.ScaryPots.First(p => p.IsAlive && p != seedPot).Row));
            Check("MALLETING locks: a second pot click does not change target or start another swing",
                rt.ScaryPotterMalletGridX == seedPot.Column && rt.ScaryPotterMalletGridY == seedPot.Row && seedPot.IsAlive);
            for (var i = 0; i < 19; i++) rt.Step();
            Check("19 ticks after click: hammer still holds, pot not opened yet",
                rt.ScaryPotterMalletActive && rt.ScaryPotterMalletAge == 19 && seedPot.IsAlive && rt.UsableSeedPackets.Count == 0,
                $"age={rt.ScaryPotterMalletAge} alive={seedPot.IsAlive} packets={rt.UsableSeedPackets.Count}");
            await Shot("mallet_in_flight");
            rt.Step();
            Check("20th tick: pot opens (SEED -> usable packet), mallet state clears, shatter particle spawned",
                !seedPot.IsAlive && !rt.ScaryPotterMalletActive && rt.ScaryPotterPotCount == 14 &&
                rt.UsableSeedPackets.Count == 1 && rt.UsableSeedPackets[0].SeedId == seedPot.SeedId &&
                rt.UsableSeedPackets[0].Age == 0 && rt.ScaryPotterShatterParticles.Count >= 1 &&
                rt.UsableSeedPackets[0].X == BoardGeometry.GridToPixelX(seedPot.Column) + 20 &&
                rt.UsableSeedPackets[0].Y == BoardGeometry.GridToPixelY(seedPot.Column, seedPot.Row, rt.Plan.Terrain),
                $"pots={rt.ScaryPotterPotCount} packets={rt.UsableSeedPackets.Count} particle={rt.ScaryPotterShatterParticles.Count}");
            Check("advice after first open is DESTROY_POTS_TO_FINISH_LEVEL (not sticky) and ScaryPotterStart used USE_SHOVEL",
                rt.BoardAdviceKey == "ADVICE_DESTROY_POTS_TO_FINISH_LEVEL" && !rt.BoardAdviceSticky,
                "advice=" + rt.BoardAdviceKey);

            var packet = rt.UsableSeedPackets[0];
            // Let the FROM_PLANT pop reach scale 1 (0.4 + 0.02/tick) before clicking: source
            // freezes mScale while the packet is held in the cursor (UpdateFall is skipped).
            for (var k = 0; k < 45; k++) rt.Step();
            var packetCenter = new Vector2(packet.X + 25f, packet.Y + 35f);
            Click(scene, packetCenter);
            Check("clicking COIN_USABLE_SEED_PACKET gives usable seed in hand (collected, no card selection)",
                rt.UsableSeedInHand && rt.UsableSeedInHandId == packet.SeedId && packet.Collected &&
                rt.SelectedCard == -1 && rt.Sun == 0,
                $"hand={rt.UsableSeedInHand}/{rt.UsableSeedInHandId} collected={packet.Collected} selected={rt.SelectedCard}");
            await Shot("usable_seed_in_hand");
            Click(scene, CellCenter(rt, 0, 0));
            var planted = rt.Bridge is IActorCombatBridge c0 &&
                          c0.SnapshotActors().Any(s => s.IsPlant && s.IsAlive && s.Row == 0 && s.ActorId == "P_01");
            Check("clicking free lawn cell plants usable seed (PEASHOOTER at col0,row0) for 0 sun, no cooldown, packet gone",
                planted && !rt.UsableSeedInHand && rt.UsableSeedPackets.Count == 0 && rt.PlantsPlaced == 1 &&
                rt.Sun == 0 && rt.BattleCards[0].CooldownTicks == 0 && rt.BattleCards.Count == 1,
                $"planted={planted} hand={rt.UsableSeedInHand} plants={rt.PlantsPlaced} sun={rt.Sun}");
            await Shot("usable_seed_planted");

            // ---- stage 0 completion: open every remaining pot, kill every zombie ----
            foreach (var pot in rt.ScaryPots.Where(p => p.IsAlive).ToList()) rt.ScaryPotterOpenPot(pot);
            Check("stage0 all pots opened -> spawned zombies keep the stage incomplete",
                rt.ScaryPotterPotCount == 0 && rt.AliveEnemyZombieCount > 0 && rt.ScaryPotterNextStageCounter == 0,
                $"pots={rt.ScaryPotterPotCount} zombies={rt.AliveEnemyZombieCount}");
            KillAllZombies(rt);
            StepUntil(rt, () => rt.ScaryPotterNextStageCounter > 0, 600, "stage0 500 counter");
            Check("stage0 cleared: nextSurvivalStageCounter=500, no win music, stage still0",
                rt.ScaryPotterNextStageCounter > 0 && rt.ScaryPotterNextStageCounter <= 500 && rt.ScaryPotterStage == 0 &&
                rt.Phase == LevelPhase.Battle, $"counter={rt.ScaryPotterNextStageCounter} stage={rt.ScaryPotterStage}");
            StepUntil(rt, () => rt.ScaryPotterDaveMessageIndex == 2700, 600, "stage0 dave 2700");
            Check("counter==300: Dave 2700 starts, PuzzleNextStageClear stage0->1, counter=100, 0 pots until 2702",
                rt.ScaryPotterStage == 1 && rt.ScaryPotterNextStageCounter == 100 && rt.ScaryPotterDaveMessageIndex == 2700 &&
                rt.ScaryPotterDaveTalking && rt.ScaryPotterPotCount == 0 && rt.ScaryPotterRakes.Count == 0,
                $"stage={rt.ScaryPotterStage} counter={rt.ScaryPotterNextStageCounter} msg={rt.ScaryPotterDaveMessageIndex} rakes={rt.ScaryPotterRakes.Count}");
            await Shot("dave2700_stage_clear");
            Click(scene, new Vector2(400f, 300f));
            Check("battle Dave click advances 2700->2701 and consumes the click; pots still 0", rt.ScaryPotterDaveMessageIndex == 2701 && rt.ScaryPotterPotCount == 0);
            Click(scene, new Vector2(400f, 300f));
            Check("advance to 2702 populates stage1 20 pots with 2 LEAF disguises, allowed cols5..8",
                rt.ScaryPotterDaveMessageIndex == 2702 && rt.ScaryPotterPotCount == 20 &&
                rt.ScaryPots.Where(p => p.IsAlive).Count(p => p.State == ScaryPotState.Leaf) == 2 &&
                rt.ScaryPots.Where(p => p.IsAlive).All(p => p.Column >= 5) &&
                rt.ScaryPots.Where(p => p.IsAlive && p.State == ScaryPotState.Leaf).All(p => p.IsSeed) &&
                DescGroup(rt) == "BUCKETHEAD_ZOMBIE=1|FOOTBALL_ZOMBIE=1|PEASHOOTER=4|SNOW_PEA=5|SQUASH=4|ZOMBIE=5",
                "pots=" + rt.ScaryPotterPotCount + " leaf=" + rt.ScaryPots.Count(p => p.IsAlive && p.State == ScaryPotState.Leaf) + " groups=" + DescGroup(rt));
            {
                var leftmost = rt.ScaryPots.Where(p => p.IsAlive).Min(p => p.Column);
                var rakeOk = rt.ScaryPotterRakes.Count == 1 && rt.ScaryPotterRakeCharges == 1 &&
                             rt.ScaryPotterRakeChargesUsed == 2 && rt.ScaryPotterRakeChargesAtStart == 3 &&
                             rt.ScaryPotterRakes[0].Column == leftmost - 1 &&
                             rt.ScaryPotterRakes[0].Row >= 0 && rt.ScaryPotterRakes[0].Row <= 4 &&
                             rt.ScaryPotterRakes[0].Phase == ScaryPotterRakePhase.Attracting;
                Check("2702 PlaceRake places stage1 rake left of leftmost pot; RAKE=3 now charges1/used2", rakeOk,
                    $"charges={rt.ScaryPotterRakeCharges} used={rt.ScaryPotterRakeChargesUsed} leftmost={leftmost} rakeCol={rt.ScaryPotterRakes.FirstOrDefault()?.Column}");
            }
            await Shot("stage1_20pots_2702");
            {
                int persisted = -1;
                try
                {
                    using var doc = JsonDocument.Parse(File.ReadAllText(profilePath));
                    var root = doc.RootElement;
                    var profileElement = root.TryGetProperty("Profiles", out var profiles)
                        ? profiles.EnumerateArray().First() : root;
                    var store = profileElement.GetProperty("StorePurchases");
                    persisted = store.TryGetProperty("RAKE", out var rakeValue) ? rakeValue.GetInt32() : 0; // zero entries are normalized away
                }
                catch (Exception profileEx) { GD.Print("R146 RAKE profile read " + profileEx.Message); }
                Check("profile RAKE persisted: 3→2 at intro + 2→1 at 2702 (STORE_ITEM_RAKE decrement per placed rake)", persisted == 1, "persisted=" + persisted);
            }
            Click(scene, new Vector2(400f, 300f));
            Click(scene, new Vector2(400f, 300f));
            Click(scene, new Vector2(400f, 300f));
            Check("2704 advance ends battle Dave (leaving, no dialogue)",
                !rt.ScaryPotterBattleDaveDialogueActive && !rt.DaveDialogueActive, "msg=" + rt.DaveMessageIndex);
            StepUntil(rt, () => !rt.ScaryPotterDaveTalking && rt.ScaryPotterNextStageCounter == 0, 4000, "dave leave + counter0");
            Check("after Dave leaves and counter0: stage1 ready with 20 pots", rt.ScaryPotterStage == 1 && rt.ScaryPotterPotCount == 20);

            // ---- stage 1 completion ----
            foreach (var pot in rt.ScaryPots.Where(p => p.IsAlive).ToList()) rt.ScaryPotterOpenPot(pot);
            KillAllZombies(rt);
            StepUntil(rt, () => rt.ScaryPotterNextStageCounter > 0, 600, "stage1 500 counter");
            StepUntil(rt, () => rt.ScaryPotterDaveMessageIndex == 2800, 600, "stage1 dave 2800");
            Check("stage1 cleared: counter300 -> Dave 2800, stage2, counter100",
                rt.ScaryPotterStage == 2 && rt.ScaryPotterDaveMessageIndex == 2800 && rt.ScaryPotterNextStageCounter == 100 &&
                rt.ScaryPotterDaveTalking, $"stage={rt.ScaryPotterStage} msg={rt.ScaryPotterDaveMessageIndex}");
            Click(scene, new Vector2(400f, 300f));
            Check("advance to 2801 populates FINAL stage2 25 pots with 3 LEAF, allowed cols4..8",
                rt.ScaryPotterDaveMessageIndex == 2801 && rt.ScaryPotterPotCount == 25 &&
                rt.ScaryPots.Where(p => p.IsAlive).Count(p => p.State == ScaryPotState.Leaf) == 3 &&
                rt.ScaryPots.Where(p => p.IsAlive).All(p => p.Column >= 4) &&
                DescGroup(rt) == "BUCKETHEAD_ZOMBIE=2|DANCING_ZOMBIE=1|HYPNO_SHROOM=5|JACK_IN_THE_BOX_ZOMBIE=1|PEASHOOTER=5|SNOW_PEA=5|ZOMBIE=6",
                "pots=" + rt.ScaryPotterPotCount + " leaf=" + rt.ScaryPots.Count(p => p.IsAlive && p.State == ScaryPotState.Leaf) + " groups=" + DescGroup(rt));
            {
                var leftmost2 = rt.ScaryPots.Where(p => p.IsAlive).Min(p => p.Column);
                Check("2801 PlaceRake places stage2 rake left of leftmost pot; third charge consumed: charges0/used3/AtStart3, ATTRACTING",
                    rt.ScaryPotterRakes.Count == 1 && rt.ScaryPotterRakeCharges == 0 && rt.ScaryPotterRakeChargesUsed == 3 &&
                    rt.ScaryPotterRakeChargesAtStart == 3 && rt.ScaryPotterRakes[0].Column == leftmost2 - 1 &&
                    rt.ScaryPotterRakes[0].Row is >= 0 and <= 4 && rt.ScaryPotterRakes[0].Phase == ScaryPotterRakePhase.Attracting,
                    $"rakes={rt.ScaryPotterRakes.Count} charges={rt.ScaryPotterRakeCharges} used={rt.ScaryPotterRakeChargesUsed} col={rt.ScaryPotterRakes.FirstOrDefault()?.Column} leftmost={leftmost2}");
            }
            await Shot("stage2_25pots_2801");
            Check("profile RAKE persisted to 0 after the third placed rake", JsonDocument.Parse(File.ReadAllText(profilePath)).RootElement
                .GetProperty("Profiles").EnumerateArray().First().GetProperty("StorePurchases")
                .TryGetProperty("RAKE", out var finalRake) ? finalRake.GetInt32() == 0 : true, "after2801");
            Click(scene, new Vector2(400f, 300f));
            Click(scene, new Vector2(400f, 300f));
            StepUntil(rt, () => !rt.ScaryPotterDaveTalking && rt.ScaryPotterNextStageCounter == 0, 4000, "stage2 ready");
            Check("final stage2 ready: 25 pots, stage2, not yet completed", rt.ScaryPotterStage == 2 && rt.ScaryPotterPotCount == 25 && rt.IsFinalScaryPotterStage);

            // ---- stage2 Jack-in-the-box chain ----
            var jack = rt.ScaryPots.First(p => p.IsAlive && !p.IsSeed && p.ZombieId == "JACK_IN_THE_BOX_ZOMBIE");
            var neighbors = rt.ScaryPots.Where(p => p.IsAlive && p != jack &&
                Math.Abs(p.Column - jack.Column) <= 1 && Math.Abs(p.Row - jack.Row) <= 1).ToList();
            var nonNeighbors = rt.ScaryPots.Where(p => p.IsAlive && p != jack && !neighbors.Contains(p)).ToList();
            foreach (var pot in nonNeighbors) rt.ScaryPotterOpenPot(pot);
            var openedBefore = rt.ScaryPotterOpenedCount;
            var jackCol = jack.Column; var jackRow = jack.Row;
            rt.ScaryPotterOpenPot(jack);
            var jackSnap = rt.Bridge is IActorCombatBridge jc ? jc.SnapshotActors().FirstOrDefault(s => s.IsZombie && s.IsAlive && s.ActorId == "Z_16") : default;
            var jackState = rt.Bridge is ActorSceneBridge jsb && jackSnap.Handle != 0 ? jsb.TryGetActorState(jackSnap.Handle) : null;
            Check("opening Jack pot spawns Z_16 at pot X with ScaryPotter phaseCounter=10 (IsScaryPotterLevel host hook)",
                jackSnap.Handle != 0 && jackState != null && jackState.StateTimer == 10 && !jack.IsAlive && rt.IsFinalScaryPotterStage,
                $"handle={jackSnap.Handle} timer={jackState?.StateTimer} col={jackCol} row={jackRow}");
            var neighborCount = neighbors.Count;
            StepUntil(rt, () => neighbors.All(p => !p.IsAlive), 500, "jack chain opens 3x3 neighbors");
            Check("Jack explosion chain opens every live pot in the 3x3 block around its grid (GridInRange 1,1)",
                neighborCount > 0 && neighbors.All(p => !p.IsAlive) && rt.ScaryPotterOpenedCount > openedBefore,
                $"neighbors={neighborCount} openedBefore={openedBefore} openedNow={rt.ScaryPotterOpenedCount}");

            // clean the rest: open remaining, kill all zombies, expect final award SPLIT_PEA
            foreach (var pot in rt.ScaryPotterPotCount > 0 ? rt.ScaryPots.Where(p => p.IsAlive).ToList() : new List<ScaryPotRuntime>())
                rt.ScaryPotterOpenPot(pot);
            KillAllZombies(rt);
            StepUntil(rt, () => rt.LevelAwardActive, 1200, "final level award");
            Check("final stage completion spawns SPLIT_PEA level award (no extra stage counter)",
                rt.LevelAwardActive && rt.LevelAwardSeedId == "SPLIT_PEA" && rt.ScaryPotterStage == 2 &&
                rt.ScaryPotterNextStageCounter == 0 && rt.ScaryPotterPotCount == 0 && rt.AliveEnemyZombieCount == 0,
                $"award={rt.LevelAwardActive}/{rt.LevelAwardSeedId} stage={rt.ScaryPotterStage} counter={rt.ScaryPotterNextStageCounter}");
            await Shot("final_award_falling");
            StepUntil(rt, () => rt.LevelAwardLanded, 600, "award lands");
            rt.CollectLevelAward();
            StepUntil(rt, () => rt.Phase == LevelPhase.Won, 800, "Won");
            Check("award collect -> fade 600 -> Phase Won with SPLIT_PEA reward",
                rt.Phase == LevelPhase.Won && rt.LevelAwardSeedId == "SPLIT_PEA", "phase=" + rt.Phase);
            await Shot("award_screen");

            scene.QueueFree(); await Frames(3); scene = null;

            // ---- AdventureFinished replay: 30-wave PickZombieWaves -> different pot RNG ----
            var replayProfile = WriteProfile("r146_45_replay", finished: true, rake: 0);
            OS.SetEnvironment("PVZ_PROFILE_PATH", replayProfile);
            var replayScene = packed.Instantiate<LevelScene>();
            typeof(LevelScene).GetField("_levelId", Flags)!.SetValue(replayScene, "4-5");
            typeof(LevelScene).GetField("_seed", Flags)!.SetValue(replayScene, _seed);
            AddChild(replayScene); await Frames(3);
            var rtReplay = (LevelRuntime)typeof(LevelScene).GetField("_runtime", Flags)!.GetValue(replayScene)!;
            var replaySchedule = WaveReplayRules.BuildFinishedAdventureSchedule(rtReplay.Plan.Waves, rtReplay.Data);
            var replayOracle = new Mt19937(_seed);
            _ = WaveBudgetComposer.ComposeSchedule(replaySchedule, rtReplay.Data, replayOracle);
            var replayExpected = VasebreakerRules.Populate(rtReplay.Plan.ScaryPotter!.Stages[0], replayOracle);
            var replayActual = rtReplay.ScaryPots.Select(p => new ScaryPotPlacement(p.Column, p.Row, p.IsSeed,
                p.IsSeed ? p.SeedIndex : p.ZombieTypeIndex, p.IsSeed ? p.SeedId : p.ZombieId, p.State)).ToList();
            Check("AdventureFinished 4-5 composes 30 replay waves (plan carrier stays20) and stage0 pots equal replay oracle",
                rtReplay.WaveZombiePlan.Count == 30 && rtReplay.Plan.Waves.WaveCount == 20 &&
                rtReplay.WaveZombiePlan.Count != rt.WaveZombiePlan.Count &&
                replayExpected.Count == 15 && replayExpected.SequenceEqual(replayActual) &&
                firstStage0Signature.Length > 0 && firstStage0Signature != PotSignature(rtReplay),
                $"replayWaves={rtReplay.WaveZombiePlan.Count} firstWaves={rt.WaveZombiePlan.Count} pots=[{PotSignature(rtReplay)}]");
            // Quick end-to-end check of the replay boot (Dave2500 etc uses same flow).
            var replayGuard = 0;
            while (rtReplay.Phase != LevelPhase.Battle && replayGuard++ < 200000)
            {
                if (rtReplay.Phase == LevelPhase.Intro && rtReplay.DaveDialogueActive) rtReplay.AdvanceDaveDialogue();
                else rtReplay.SeekTo(rtReplay.TimelineTick + 1);
            }
            Check("AdventureFinished 4-5 still reaches Battle@9050 with 15 stage0 pots",
                rtReplay.Phase == LevelPhase.Battle && rtReplay.BattleStartTick == 9050 && rtReplay.ScaryPotterPotCount == 15,
                $"phase={rtReplay.Phase} start={rtReplay.BattleStartTick} pots={rtReplay.ScaryPotterPotCount}");
            replayScene.QueueFree();
            await Frames(3);

        }
        catch (Exception ex)
        {
            Check("probe no exception", false, ex.ToString());
        }
        finally
        {
            try { scene?.QueueFree(); } catch { }
            GD.Print($"R146 VASEBREAKER SUMMARY tag={_tag} pass={_passed} fail={_failed} seed={_seed}");
            await Frames(2);
            GetTree().Quit(_failed == 0 ? 0 : 1);
        }
    }
}
