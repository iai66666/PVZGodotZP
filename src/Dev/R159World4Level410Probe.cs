using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Threading.Tasks;
using Godot;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.Level;
using PVZGodotZP.UI.Menus;

namespace PVZGodotZP.Dev;

/// <summary>
/// r141 real-window R159 probe for 4-10 Stormy Night (v3). Covers: data/shape, Dave 1101,
/// intro Flash2/100 → AnimateBoard flash resets at 5000/8500 → StartLevel Flash1/400,
/// no fog (StageHasFog=false) but pool rows 2/3, conveyor first-card timing/weights,
/// Stormy state machine/thunder/pause specials, full black flash draw vs flash branch,
/// rain 9x7+9x7 tile count gated by 3D acceleration, HUD z-order above storm layer,
/// screenshots at 800x600 and 1280x720. Deterministic manual stepping (Engine.TimeScale 0).
/// Usage: godot --path . --scene=res://src/Dev/R159World4Level410Probe.tscn -- --out=DIR --tag=name --wide=0
/// </summary>
public partial class R159World4Level410Probe : Node2D
{
    private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;
    private string _outDir = "work/w4-research/r159-level410-probe";
    private string _tag = "r159_410";
    private uint _seed = 20261213u;
    private bool _wide;
    private int _passed, _failed;
    private static readonly string[] PoolIds = { "LILY_PAD", "SEA_SHROOM", "MAGNET_SHROOM", "BLOVER", "CACTUS", "STARFRUIT", "SPLIT_PEA", "PUMPKIN" };
    private static readonly int[] PoolWeights = { 25, 10, 5, 5, 15, 25, 5, 10 };

    private void Check(string name, bool ok, string detail = "")
    {
        if (ok) _passed++; else _failed++;
        GD.Print((ok ? "R159 PASS " : "R159 FAIL ") + name + (detail.Length > 0 ? " detail=" + detail : ""));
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
            else if (arg == "--wide=1") _wide = true;
        }
        _outDir = Path.GetFullPath(_outDir);
        _ = RunAsync();
    }

    private string WriteProfile(string name, int ordinal, bool finished)
    {
        var data = GameDataLoader.LoadEmbedded();
        var list = data.Plants.Select(p => p.Id).Distinct().ToList();
        if (!list.Contains("SHOVEL")) list.Add("SHOVEL");
        Directory.CreateDirectory(Path.Combine(_outDir, "profiles"));
        var path = Path.Combine(_outDir, "profiles", name + "_" + _tag + ".json");
        File.WriteAllText(path, JsonSerializer.Serialize(new Dictionary<string, object?>
        {
            ["Name"] = name, ["Language"] = "en", ["Level"] = ordinal, ["Unlocks"] = list,
            ["AdventureFinished"] = finished, ["Purchases"] = 0,
        }));
        return path;
    }

    private static object? GetField(object target, string name) =>
        target.GetType().GetField(name, Flags)?.GetValue(target);

    private static void SetField(object target, string name, object? value) =>
        target.GetType().GetField(name, Flags)!.SetValue(target, value);

    private static T GetMember<T>(object target, string name) =>
        (T)target.GetType().GetField(name, Flags)!.GetValue(target)!;

    private async Task RunAsync()
    {
        LevelScene? scene = null;
        try
        {
            Directory.CreateDirectory(_outDir);
            Engine.TimeScale = 0.0; GetTree().Paused = false;
            MenuSettings.EnsureLoaded();
            MenuSettings.Widescreen16x9 = _wide;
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
            var d = level.Definition;
            var plan = LevelInterpreter.Interpret(d, data);
            Check("4-10 data v3: schema3, levelScene, index40, terrain fog6 playable6, poolRise3",
                d.SchemaVersion == 3 && d.Capabilities?.LevelScene == true && d.Index == 40 && d.Id == "4-10" &&
                d.Terrain.Kind == "fog" && d.Terrain.Rows == 6 && d.Terrain.PlayableRows.Count == 6 && d.PoolRise?.Count == 3,
                $"schema={d.SchemaVersion} index={d.Index} terrain={d.Terrain.Kind}/{d.Terrain.Rows} playable={d.Terrain.PlayableRows.Count} rise={d.PoolRise?.Count}");
            Check("4-10 Plan: stormy enabled, fog disabled/null, StageHasFog false path, pool rows 2/3",
                plan.StormyNight is { Enabled: true } && plan.Fog is null && d.Fog is { Enabled: false } &&
                BoardGeometry.IsWaterRow(plan.Terrain, 2) && BoardGeometry.IsWaterRow(plan.Terrain, 3),
                $"stormy={plan.StormyNight?.Enabled} fog={plan.Fog?.Enabled} dataFog={d.Fog?.Enabled} rows={d.Terrain.Rows}");
            Check("4-10 seed bank conveyor10 / weighted_pool: pool 8 types weights LILY25,SEA10,MAGNET5,BLOVER5,CACTUS15,STARFRUIT25,SPLIT5,PUMPKIN10; no chooser; no CABBAGE/YETI",
                d.SeedBank.Mode == "conveyor" && d.SeedBank.Capacity == 10 && d.SeedBank.Chooser == null && d.ConveyorMode == "weighted_pool" &&
                d.Conveyor is { Enabled: true, Free: true, SlotCapacity: 10, StartCountdownTicks: 200 } cv &&
                cv.Pool.Count == 8 && cv.Pool.Select(p => p.CardId).SequenceEqual(PoolIds) && cv.Pool.Select(p => p.Weight).SequenceEqual(PoolWeights) &&
                cv.Pool[0].CountWeightRamp is { MinCount: 0, MaxCount: 18, EndWeight: 1 } &&
                cv.CrowdWeightRule is { MinCountFor5: 3, MinCountFor1: 4 } && cv.LastCardHalfWeight &&
                cv.SpawnIntervalTicks.ByOnBeltCount.Select(r => (r.Max, r.Ticks)).SequenceEqual(new[] { (4, 400), (6, 425), (8, 500), (10, 1000) }) &&
                plan.CardSelection == CardSelectionMode.Conveyor && plan.Cards.Count == 0 &&
                !cv.Pool.Any(p => p.CardId == "CABBAGE_PULT" || p.CardId == "ZOMBIE_YETI"),
                $"bank={d.SeedBank.Mode}/{d.SeedBank.Capacity} pool={d.Conveyor?.Pool.Count} start={d.Conveyor?.StartCountdownTicks} sel={plan.CardSelection} cards={plan.Cards.Count}");
            Check("4-10 waves 20 flags[9,19] pointMultiplier3 firstCountdown200 replay200; budgets 20; no first-run intro/yeti anywhere",
                plan.Waves.WaveCount == 20 && plan.Waves.FirstCountdownTicks == 200 && d.FirstCountdownReplay == 200 &&
                plan.Waves.Points!.PointMultiplier == 3.0 && plan.Waves.Points.FlagWaveIndices.SequenceEqual(new[] { 9, 19 }) &&
                plan.Waves.Points.Budgets.Count == 20 && plan.Waves.Points.IntroducedZombieTypeIndex == -1 &&
                plan.Waves.Points.Budgets.All(b => b.IntroZombieTypeIndex == -1 && b.ForcedZombieTypeIndices.All(t => data.GetZombie(t).Id != "ZOMBIE_YETI") && b.MissingZombieTypeIndices.All(t => data.GetZombie(t).Id != "ZOMBIE_YETI")) &&
                d.AllowedZombies.SequenceEqual(new[] { "ZOMBIE", "CONEHEAD_ZOMBIE", "BUCKETHEAD_ZOMBIE", "JACK_IN_THE_BOX_ZOMBIE", "BALLOON_ZOMBIE", "DIGGER_ZOMBIE", "POGO_ZOMBIE" }) &&
                plan.Waves.Points.Budgets[10].PointsAfterMissing == 12 && plan.Waves.Points.Budgets[10].SpendBudget == 12 &&
                plan.Waves.Points.Budgets[19].ForcedZombieTypeIndices.All(t => data.GetZombie(t).Id != "ZOMBIE_YETI") &&
                plan.Waves.Points.Budgets[19].PointsAfterMissing == 8 && plan.Waves.Points.Budgets[19].SpendBudget == 8,
                $"waves={plan.Waves.WaveCount} flags={string.Join(",", plan.Waves.Points.FlagWaveIndices)} x{plan.Waves.Points.PointMultiplier} first={plan.Waves.FirstCountdownTicks} intro={plan.Waves.Points.IntroducedZombieTypeIndex} w10={plan.Waves.Points.Budgets[10].SpendBudget} w19={plan.Waves.Points.Budgets[19].SpendBudget}");
            Check("4-10 Dave 1101 every adventure; intro chooseyourseeds; battle music empty; reward seed CABBAGE_PULT; next 5-1; NOT finishesAdventure / NOT silver trophy",
                d.Dave is { Variants.Count: 1 } dave && dave.Variants[0].StartKey == 1101 && dave.Variants[0].When == null &&
                d.Intro?.Music?.Track == "chooseyourseeds" && d.Music.Track == "" &&
                d.Reward?.EffectiveKind == "seed" && d.Reward.EffectiveSeedId == "CABBAGE_PULT" && d.Reward.Seeds.SequenceEqual(new[] { "CABBAGE_PULT" }) &&
                d.NextLevel == "5-1" && (d.Completion?.FinishesAdventure ?? false) == false && data.Levels.Any(l => l.Id == "5-1"),
                $"dave={d.Dave?.Variants.FirstOrDefault()?.StartKey} introMusic={d.Intro?.Music?.Track} battleMusic='{d.Music.Track}' reward={d.Reward?.EffectiveKind}/{d.Reward?.EffectiveSeedId} next={d.NextLevel} finish={d.Completion?.FinishesAdventure}");
            Check("4-10 intro: house BACKYARD, bg4 -220, street types 7 + capacity18 (pool adds Ducky in runtime), lawn550, ready1830",
                d.Intro?.HouseLabel?.TextKey == "PLAYERS_BACKYARD" && d.Background?.Texture == "background4.jpg" && d.Background?.OffsetX == -220 &&
                d.Intro?.StreetZombies?.Capacity == 18 && d.Intro.StreetZombies.Types!.SequenceEqual(new[] { "Z_01", "Z_02", "Z_03", "Z_16", "Z_17", "Z_18", "Z_19", "Z_20" }) &&
                d.Lawn?.MowerEntryTicks == 550 && d.ReadySetPlant is { Enabled: true, DurationTicks: 1830 } && d.Presentation.SeedBankSlots == 10,
                $"label={d.Intro?.HouseLabel?.TextKey} bg={d.Background?.Texture}/{d.Background?.OffsetX} street={d.Intro?.StreetZombies?.Types?.Count} cap={d.Intro?.StreetZombies?.Capacity}");

            OS.SetEnvironment("PVZ_PROFILE_PATH", WriteProfile("r141_l410", 40, false));
            var packed = GD.Load<PackedScene>("res://src/Scenes/LevelScene.tscn") ?? throw new Exception("LevelScene missing");
            scene = packed.Instantiate<LevelScene>();
            typeof(LevelScene).GetField("_levelId", Flags)!.SetValue(scene, "4-10");
            typeof(LevelScene).GetField("_seed", Flags)!.SetValue(scene, _seed);
            AddChild(scene); await Frames(3);
            var rt = (LevelRuntime)typeof(LevelScene).GetField("_runtime", Flags)!.GetValue(scene)!;
            Check("4-10 booted Intro v3; InitLevel state FLASH_2/100 before cutscene ticks",
                rt.Phase == LevelPhase.Intro && rt.IsStormyNight && rt.StormyState == StormyNightState.Flash2 && rt.StormyStateCounter == 100 && rt.TimelineTick == 0 && rt.BattleTick == 0,
                $"phase={rt.Phase} state={rt.StormyState} counter={rt.StormyStateCounter} timeline={rt.TimelineTick}");
            Check("Stormy InitLevel requested FOLEY_RAIN once via audio bridge (rain.ogg); not yet thunder",
                rt.StormyRainCueRequested && rt.Audio.CueLog.Count(c => c == "rain") == 1 && rt.StormyThunderCueCount == 0 && rt.StageHasFog == false,
                $"cues={string.Join(",", rt.Audio.CueLog)} thunder={rt.StormyThunderCueCount} fog={rt.StageHasFog}");
            Check("first-time profile: no Yeti preview/spawn (street preview candidate types exclude Z_20; pool Ducky add allowed)",
                rt.StreetPreview != null && rt.StreetPreview.CandidateTypeIndices.All(t => data.GetZombie(t).Id != "ZOMBIE_YETI") && rt.StreetPreview.Capacity == 18 && rt.StreetPreview.Count > 0 && rt.StreetPreview.ActorIds.All(id => id != "Z_20") && rt.StreetPreview.Entries.Any(en => en.ActorId == "Z_20" && en.Count == 0),
                $"preview={rt.StreetPreview?.Count}/{rt.StreetPreview?.Capacity} cands=[{string.Join(",", rt.StreetPreview?.CandidateTypeIndices ?? Array.Empty<int>()).Replace("0", "normal")}] entries=[{string.Join(",", rt.StreetPreview?.Entries.Select(e => e.ActorId + "x" + e.Count) ?? Array.Empty<string>())}]");
            await Shot("intro_init_flash2_100");

            var saw5000 = false; var saw6000 = false; var saw8500 = false; var guard = 0;
            while (rt.Phase != LevelPhase.Battle && guard++ < 40000)
            {
                rt.SeekTo(rt.TimelineTick + 1);
                if (!saw5000 && rt.TimelineTick >= 5000)
                {
                    saw5000 = true;
                    Check("AnimateBoard #1 at Dave-shifted TimePanRightEnd-1000=5000: FLASH_2/310 assigned (post UpdateStormyNight 309), resetCount1",
                        rt.TimelineTick == 5000 && rt.StormyIntroFlashResetCount == 1 && rt.StormyLastCutsceneResetTick == 5000 && rt.StormyLastCutsceneResetCounter == 310 && rt.StormyState == StormyNightState.Flash2 && rt.StormyStateCounter == 309,
                        $"t={rt.TimelineTick} resets={rt.StormyIntroFlashResetCount} last={rt.StormyLastCutsceneResetTick}/c{rt.StormyLastCutsceneResetCounter} now={rt.StormyState}/{rt.StormyStateCounter}");
                }
                if (!saw6000 && rt.TimelineTick == 6000)
                {
                    saw6000 = true;
                    Check("unshifted 6000 is NOT a 4-10 AnimateBoard flash time (resetCount still1; state Flash2 with counter209)",
                        rt.StormyIntroFlashResetCount == 1 && rt.StormyState == StormyNightState.Flash2 && rt.StormyStateCounter == 209,
                        $"resets={rt.StormyIntroFlashResetCount} state={rt.StormyState}/{rt.StormyStateCounter}");
                }
                if (!saw8500 && rt.TimelineTick >= 8500)
                {
                    saw8500 = true;
                    Check("AnimateBoard #2 at Dave-shifted TimePanLeftEnd=8500: FLASH_2/310 assigned, resetCount2",
                        rt.TimelineTick == 8500 && rt.StormyIntroFlashResetCount == 2 && rt.StormyLastCutsceneResetTick == 8500 && rt.StormyLastCutsceneResetCounter == 310 && rt.StormyState == StormyNightState.Flash2 && rt.StormyStateCounter == 309,
                        $"t={rt.TimelineTick} resets={rt.StormyIntroFlashResetCount} last={rt.StormyLastCutsceneResetTick}/c{rt.StormyLastCutsceneResetCounter} now={rt.StormyState}/{rt.StormyStateCounter}");
                }
            }
            Check("4-10 Intro(Dave+2500) -> lawn -> Ready -> Battle; no chooser; timings IntroEnd8500 LawnEnd9050 ReadyStart9050 BattleStart10880; BattleTick0",
                rt.Phase == LevelPhase.Battle && rt.IntroEndTick == 8500 && rt.LawnEndTick == 9050 && rt.ReadySetPlantStartTick == 9050 && rt.BattleStartTick == 10880 && rt.TimelineTick == 10880 && rt.BattleTick == 0 && saw5000 && saw6000 && saw8500,
                $"phase={rt.Phase} introEnd={rt.IntroEndTick} lawnEnd={rt.LawnEndTick} ready={rt.ReadySetPlantStartTick} battleStart={rt.BattleStartTick} timeline={rt.TimelineTick} bt={rt.BattleTick} guard={guard}");
            Check("StartLevel: state FLASH_1 / counter400 at BattleTick0; wave countdown 200/200; conveyor 10 empty cards counter200; no BGM (StopAllMusic) and legacy mainmusic removed",
                rt.StormyState == StormyNightState.Flash1 && rt.StormyStateCounter == 400 && rt.WaveCountdown == 200 && rt.WaveCountdownStart == 200 &&
                rt.BattleCards.Count == 0 && rt.ConveyorCounter == 200 && rt.ConveyorCapacity == 10 && rt.IsConveyorActive &&
                rt.Audio.StopMusicCount > 0 && rt.Audio.LastMusicTrack != "mainmusic" && rt.Definition.Music.Track == "",
                $"state={rt.StormyState}/{rt.StormyStateCounter} wcd={rt.WaveCountdown}/{rt.WaveCountdownStart} cards={rt.BattleCards.Count} belt={rt.ConveyorCounter} stopCount={rt.Audio.StopMusicCount} lastMusic={rt.Audio.LastMusicTrack}");
            Check("Battle start weather is full-black else branch (Flash_1 400 >=300); layer z=64 below HUD z=65; FogLayer hidden; HUD unaffected (screen shot)",
                StormyNightRules.FlashFor(rt.StormyState, rt.StormyStateCounter).IsFlash == false &&
                GetMember<Control>(scene, "_stormLayer").ZIndex == LevelLayerZ.Fog &&
                GetMember<Control>(scene, "_hudLayer").ZIndex == LevelLayerZ.TopUi && LevelLayerZ.Fog < LevelLayerZ.TopUi &&
                !GetMember<Control>(scene, "_fogLayer").Visible && GetMember<Control>(scene, "_stormLayer").Visible,
                $"spec={StormyNightRules.FlashFor(rt.StormyState, rt.StormyStateCounter)} stormZ={GetMember<Control>(scene, "_stormLayer").ZIndex} hudZ={GetMember<Control>(scene, "_hudLayer").ZIndex} fogVisible={GetMember<Control>(scene, "_fogLayer").Visible}");
            MenuSettings.Acceleration3D = true;
            await Frames(2);
            Check("DrawRain real draw in 3D acceleration at BattleTick0: 126 tiles (63 far +63 near); black branch drawn over it; fog layer is not drawn",
                scene.StormyLastRainTileCount == 126 && scene.StormyLastDrawIsFlash == 0 && rt.StageHasFog == false,
                $"rainTiles={scene.StormyLastRainTileCount} isFlash={scene.StormyLastDrawIsFlash} fog={rt.StageHasFog}");
            await Shot("battle_start_black_hud");

            // Prevent wave spawning so conveyor/storm timings are isolated (original first wave also starts 200).
            SetField(rt, "_waveCountdown", 10_000_000);
            for (var i = 0; i < 99; i++) rt.Step();
            Check("conveyor tick99: no card yet, counter101 (StartLevel counter200 -> decrements); Stormy 400->301, intro thunder baseline2",
                rt.BattleTick == 99 && rt.BattleCards.Count == 0 && rt.ConveyorCounter == 101 && rt.StormyStateCounter == 301 && rt.StormyThunderCueCount == 2,
                $"bt={rt.BattleTick} cards={rt.BattleCards.Count} belt={rt.ConveyorCounter} stormy={rt.StormyStateCounter} thunder={rt.StormyThunderCueCount}");
            rt.Step();
            Check("conveyor tick100: still no card (counter100); Stormy 400->300 triggers battle FOLEY_THUNDER #1 (total3, stateFlash1)",
                rt.BattleTick == 100 && rt.BattleCards.Count == 0 && rt.ConveyorCounter == 100 && rt.StormyState == StormyNightState.Flash1 && rt.StormyStateCounter == 300 && rt.StormyThunderCueCount == 3 && rt.Audio.CueLog.Count(c => c == "thunder") == 3,
                $"bt={rt.BattleTick} cards={rt.BattleCards.Count} belt={rt.ConveyorCounter} stormy={rt.StormyState}/{rt.StormyStateCounter} thunder={rt.StormyThunderCueCount}");
            Check("conveyor tick100 pre-spawn gate: no card exists before counter reaches0 at tick200 (no static seeds leaked)",
                rt.BattleCards.Count == 0 && rt.AutoCardSeedIds.Count == 0 && !rt.UsesSeedChooser,
                "cards=" + string.Join(",", rt.BattleCards.Select(c => c.SeedId)) + " auto=" + string.Join(",", rt.AutoCardSeedIds));
            await Frames(2);
            Check("BattleTick100 counter300 is still full-black (needs <300); FlashFor says not flash",
                scene.StormyLastDrawIsFlash == 0 && StormyNightRules.FlashFor(rt.StormyState, rt.StormyStateCounter).IsFlash == false,
                $"isFlash={scene.StormyLastDrawIsFlash}");
            for (var i = 0; i < 100; i++) rt.Step();
            await Frames(2);
            Check("BattleTick200: Flash1/200 -> Flash(counter-150=50, max255); rain126; conveyor tick200 adds first pool-only free card, next counter400; thunder total3",
                rt.BattleTick == 200 && rt.StormyState == StormyNightState.Flash1 && rt.StormyStateCounter == 200 && rt.StormyThunderCueCount == 3 &&
                scene.StormyLastDrawIsFlash == 1 && scene.StormyLastDrawTime == 50 && scene.StormyLastDrawMaxAmount == 255 && scene.StormyLastRainTileCount == 126 && rt.BattleCards.Count == 1 && rt.ConveyorCounter == 400 &&
                rt.BattleCards.All(c => c.FromConveyor && PoolIds.Contains(c.SeedId) && c.Cost == 0 && c.CooldownTicks == 0),
                $"bt={rt.BattleTick} stormy={rt.StormyState}/{rt.StormyStateCounter} draw={scene.StormyLastDrawIsFlash}/{scene.StormyLastDrawTime}/{scene.StormyLastDrawMaxAmount} rain={scene.StormyLastRainTileCount} cards={rt.BattleCards.Count} belt={rt.ConveyorCounter}");
            await Shot("battle_tick200_flash_deg170_rain");
            MenuSettings.Acceleration3D = false;
            await Frames(2);
            Check("software rendering (3D accel off): DrawRain skipped (0 tiles) while DrawStormNight still flash; screenshot no_rain",
                scene.StormyLastRainTileCount == 0 && scene.StormyLastDrawIsFlash == 1 && scene.StormyLastDrawTime == 50,
                $"rain={scene.StormyLastRainTileCount} flash={scene.StormyLastDrawIsFlash} time={scene.StormyLastDrawTime}");
            await Shot("battle_tick200_flash_software_norain");
            MenuSettings.Acceleration3D = true;
            await Frames(2);
            Check("3D acceleration restored: DrawRain resumes 126 tiles", scene.StormyLastRainTileCount == 126, $"rain={scene.StormyLastRainTileCount}");

            for (var i = 0; i < 49; i++) rt.Step();
            Check("BattleTick249: counter151 (>150) uses max255 Flash(time1); no thunder yet",
                rt.BattleTick == 249 && rt.StormyState == StormyNightState.Flash1 && rt.StormyStateCounter == 151 && rt.StormyThunderCueCount == 3,
                $"bt={rt.BattleTick} stormy={rt.StormyState}/{rt.StormyStateCounter} thunder={rt.StormyThunderCueCount}");
            rt.Step();
            await Frames(2);
            Check("BattleTick250: counter151->150 triggers FOLEY_THUNDER #2; Flash1<=150 DrawStormFlash(150, max92)",
                rt.BattleTick == 250 && rt.StormyState == StormyNightState.Flash1 && rt.StormyStateCounter == 150 && rt.StormyThunderCueCount == 4 && rt.Audio.CueLog.Count(c => c == "thunder") == 4 &&
                scene.StormyLastDrawIsFlash == 1 && scene.StormyLastDrawTime == 150 && scene.StormyLastDrawMaxAmount == 92,
                $"bt={rt.BattleTick} stormy={rt.StormyState}/{rt.StormyStateCounter} thunder={rt.StormyThunderCueCount} draw={scene.StormyLastDrawIsFlash}/{scene.StormyLastDrawTime}/{scene.StormyLastDrawMaxAmount}");
            await Shot("battle_tick250_flash1_150_max92");
            for (var i = 0; i < 149; i++) rt.Step();
            Check("BattleTick399: counter1 Flash1 still (flash time1 max92); no extra thunder; conveyor next spawn at600 not yet",
                rt.BattleTick == 399 && rt.StormyState == StormyNightState.Flash1 && rt.StormyStateCounter == 1 && rt.StormyThunderCueCount == 4 && rt.BattleCards.Count == 1,
                $"bt={rt.BattleTick} stormy={rt.StormyState}/{rt.StormyStateCounter} thunder={rt.StormyThunderCueCount} cards={rt.BattleCards.Count}");
            rt.Step();
            Check("BattleTick400: counter0 PLAYING no Yeti -> next state in 1..3, counter 450..900 (150+RandRangeInt(300, rand2?400:750)); no new thunder",
                rt.BattleTick == 400 && rt.StormyState is StormyNightState.Flash1 or StormyNightState.Flash2 or StormyNightState.Flash3 && rt.StormyStateCounter is >= 450 and <= 900 && rt.StormyThunderCueCount == 4,
                $"bt={rt.BattleTick} next={rt.StormyState}/{rt.StormyStateCounter} thunder={rt.StormyThunderCueCount}");

            // --- pause specials through the real LevelScene AdvanceRuntime branch ---
            var pauseClockBefore = rt.BattleTick; var ticksBeforePause = rt.Tick;
            rt.SetStormyStateForTest(StormyNightState.Flash1, 400);
            typeof(LevelScene).GetMethod("SetPaused", Flags, null, new[] { typeof(bool), typeof(bool) }, null)!.Invoke(scene, new object[] { true, false });
            var advanceRuntime = typeof(LevelScene).GetMethod("AdvanceRuntime", Flags)!;
            for (var i = 0; i < 10; i++) advanceRuntime.Invoke(scene, new object[] { 0.01 });
            Check("paused: LevelScene.AdvanceRuntime drives 100Hz UpdateStormyNight (Flash1 400 -> 390) while BattleTick/Tick frozen",
                rt.StormyState == StormyNightState.Flash1 && rt.StormyStateCounter == 390 && rt.BattleTick == pauseClockBefore && rt.Tick == ticksBeforePause && rt.StormyThunderCueCount == 4,
                $"counter={rt.StormyStateCounter} bt={rt.BattleTick}/{pauseClockBefore} tick={rt.Tick}/{ticksBeforePause} thunder={rt.StormyThunderCueCount}");
            rt.SetStormyStateForTest(StormyNightState.Flash1, 150);
            advanceRuntime.Invoke(scene, new object[] { 0.01 });
            var pauseAt150 = rt.StormyStateCounter;
            for (var i = 0; i < 20; i++) advanceRuntime.Invoke(scene, new object[] { 0.01 });
            Check("paused special: Flash1 counter150 -> set counter1 and return (no decrement to0, no state change, no thunder), holds at1 for 20 more paused ticks",
                pauseAt150 == 1 && rt.StormyState == StormyNightState.Flash1 && rt.StormyStateCounter == 1 && rt.StormyThunderCueCount == 4,
                $"at150->{pauseAt150} now={rt.StormyState}/{rt.StormyStateCounter} thunder={rt.StormyThunderCueCount}");
            rt.SetStormyStateForTest(StormyNightState.Flash1, 1);
            for (var i = 0; i < 30; i++) advanceRuntime.Invoke(scene, new object[] { 0.01 });
            Check("paused special: counter1 returns forever while paused (30 paused ticks stay 1)",
                rt.StormyState == StormyNightState.Flash1 && rt.StormyStateCounter == 1, $"now={rt.StormyState}/{rt.StormyStateCounter}");
            typeof(LevelScene).GetMethod("SetPaused", Flags, null, new[] { typeof(bool), typeof(bool) }, null)!.Invoke(scene, new object[] { false, false });
            rt.Step();
            Check("unpause: counter1 decrements to0 and transitions (state1..3, counter450..900); no longer paused; BattleTick advances by1",
                !GetTree().Paused && rt.BattleTick == pauseClockBefore + 1 && rt.StormyState is StormyNightState.Flash1 or StormyNightState.Flash2 or StormyNightState.Flash3 && rt.StormyStateCounter is >= 450 and <= 900,
                $"bt={rt.BattleTick} expected={pauseClockBefore + 1} next={rt.StormyState}/{rt.StormyStateCounter} paused={GetTree().Paused}");

            // --- pure state machine draw distribution / RNG order (no live RNG use) ---
            var rng = new Mt19937(0x5A17u); var control = new Mt19937(0x5A17u);
            var state = StormyNightState.Flash3; var counter = 1;
            StormyNightRules.Step(ref state, ref counter, false, StormyNightScene.Playing, false, rng, out var thunder);
            var maxDur = control.NextBelow(2) != 0 ? 400 : 750;
            var expectCounter = 150 + 300 + control.NextBelow(maxDur - 300 + 1);
            var expectState = (StormyNightState)(1 + control.NextBelow(3));
            Check("RNG order Playing/!Yeti: counter0 -> Rand(2)?400:750, RandRangeInt(300,maxDur), RandRangeInt(1,3); exact draws match, no thunder",
                !thunder && counter == expectCounter && state == expectState && rng.StateHash() == control.StateHash() && counter is >= 450 and <= 900,
                $"got={state}/{counter} expect={expectState}/{expectCounter} hashEq={rng.StateHash() == control.StateHash()}");
            var yrng = new Mt19937(0x5A17u); var ycontrol = new Mt19937(0x5A17u); state = StormyNightState.Flash3; counter = 1;
            StormyNightRules.Step(ref state, ref counter, false, StormyNightScene.Playing, true, yrng, out thunder);
            var yCounter = 150 + 200 + ycontrol.NextBelow(300 - 200 + 1); var yState = (StormyNightState)(1 + ycontrol.NextBelow(3));
            Check("RNG order Playing/YETI present: counter0 -> RandRangeInt(200,300), RandRangeInt(1,3) (2 draws)",
                counter == yCounter && state == yState && yrng.StateHash() == ycontrol.StateHash() && counter is >= 350 and <= 450,
                $"got={state}/{counter} expect={yState}/{yCounter}");
            var wrng = new Mt19937(9u); var wcontrol = new Mt19937(9u); state = StormyNightState.Flash1; counter = 1;
            StormyNightRules.Step(ref state, ref counter, false, StormyNightScene.ZombiesWon, false, wrng, out thunder);
            var wCounter = 150 + (-50) + wcontrol.NextBelow(101);
            Check("scene ZOMBIES_WON counter0 -> FLASH_3, counter=150+RandRangeInt(-50,50) in 100..200 (1 draw)",
                state == StormyNightState.Flash3 && counter == wCounter && counter is >= 100 and <= 200 && wrng.StateHash() == wcontrol.StateHash(),
                $"got={state}/{counter} expect={wCounter}");
            var nrng = new Mt19937(7u); var ncontrol = new Mt19937(7u); state = StormyNightState.Flash1; counter = 1;
            StormyNightRules.Step(ref state, ref counter, false, StormyNightScene.NonPlaying, false, nrng, out thunder);
            Check("scene non-PLAYING counter0 -> NORMAL/0 with zero RNG draws",
                state == StormyNightState.Normal && counter == 0 && nrng.StateHash() == ncontrol.StateHash(), $"got={state}/{counter}");
            Check("thunder thresholds strict: Flash1/2 300 & Flash1/3 150 only; Flash2 150 and Flash3 300 do not thunder",
                ThunderAt(StormyNightState.Flash1, 301, true) && ThunderAt(StormyNightState.Flash2, 301, true) && ThunderAt(StormyNightState.Flash3, 301, false) &&
                ThunderAt(StormyNightState.Flash1, 151, true) && ThunderAt(StormyNightState.Flash3, 151, true) && ThunderAt(StormyNightState.Flash2, 151, false),
                "threshold matrix");
            Check("DrawRain pure phases: far x=-(t%100), y=-100+5*(t%20) ints; near x=-100*(t%161)/161, y=-100+100*(t%33)/33 float, scale1.5; 126 tiles",
                StormyNightRules.RainFarOffsetX(0) == 0 && StormyNightRules.RainFarOffsetX(50) == -50 && StormyNightRules.RainFarOffsetY(0) == -100 && StormyNightRules.RainFarOffsetY(19) == -5 && StormyNightRules.RainFarOffsetY(20) == -100 &&
                MathF.Abs(StormyNightRules.RainNearOffsetX(161) - 0f) < 1e-4f && MathF.Abs(StormyNightRules.RainNearOffsetX(1) + 100f / 161f) < 1e-4f && MathF.Abs(StormyNightRules.RainNearOffsetY(33) + 100f) < 1e-4f &&
                StormyNightRules.EnumerateRainTiles(0).Length == 126 && StormyNightRules.EnumerateRainTiles(0)[0].Scale == 1f && StormyNightRules.EnumerateRainTiles(0)[63].Scale == 1.5f,
                "phases/tile count");
            Check("DrawStormFlash noise: temp MTRand seeded mMainCounter/6; seed0->4357; Next(64) values0/5/6",
                StormyNightRules.FlashNoise(0) == new Mt19937(4357u).NextBelow(64) && StormyNightRules.FlashNoise(5) == new Mt19937(4357u).NextBelow(64) && StormyNightRules.FlashNoise(6) == new Mt19937(1u).NextBelow(64),
                $"noise0={StormyNightRules.FlashNoise(0)} expect4357={new Mt19937(4357u).NextBelow(64)} noise6={StormyNightRules.FlashNoise(6)} expect1={new Mt19937(1u).NextBelow(64)}");
            Check("DrawStormNight dispatch: FLASH1 151->time1 max255 / 150->time150 max92; FLASH2/299->149; FLASH3/149->149; FLASH3/150 not flash",
                StormyNightRules.FlashFor(StormyNightState.Flash1, 151).MaxAmount == 255 && StormyNightRules.FlashFor(StormyNightState.Flash1, 150).MaxAmount == 92 &&
                StormyNightRules.FlashFor(StormyNightState.Flash1, 151).Time == 1 && StormyNightRules.FlashFor(StormyNightState.Flash1, 150).Time == 150 &&
                StormyNightRules.FlashFor(StormyNightState.Flash2, 299).Time == 149 && StormyNightRules.FlashFor(StormyNightState.Flash3, 149).Time == 149 &&
                StormyNightRules.FlashFor(StormyNightState.Flash3, 150).IsFlash == false,
                $"f1_151={StormyNightRules.FlashFor(StormyNightState.Flash1, 151)} f1_150={StormyNightRules.FlashFor(StormyNightState.Flash1, 150)} f2={StormyNightRules.FlashFor(StormyNightState.Flash2, 299)} f3={StormyNightRules.FlashFor(StormyNightState.Flash3, 149)}");
            Check("DrawStormFlash alpha: dark linear 150->0 (+noise-32), white curve150->75; white(150)=255,149=252,76=3,75=0,50=0; dark(0)=255,(150,255)=0,(150,92)=163",
                StormyNightRules.FlashWhiteAlpha(150, 255) == 255 && StormyNightRules.FlashWhiteAlpha(75, 255) == 0 && StormyNightRules.FlashWhiteAlpha(149, 255) == 252 && StormyNightRules.FlashWhiteAlpha(76, 255) == 3 && StormyNightRules.FlashWhiteAlpha(50, 255) == 0 &&
                StormyNightRules.FlashDarkAlpha(0, 255, 32) == 255 && StormyNightRules.FlashDarkAlpha(150, 255, 32) == 0 && StormyNightRules.FlashDarkAlpha(150, 92, 32) == 163,
                $"w150={StormyNightRules.FlashWhiteAlpha(150, 255)} w149={StormyNightRules.FlashWhiteAlpha(149, 255)} w76={StormyNightRules.FlashWhiteAlpha(76, 255)} w75={StormyNightRules.FlashWhiteAlpha(75, 255)} w50={StormyNightRules.FlashWhiteAlpha(50, 255)} d0={StormyNightRules.FlashDarkAlpha(0, 255, 32)} d150={StormyNightRules.FlashDarkAlpha(150, 255, 32)} d92={StormyNightRules.FlashDarkAlpha(150, 92, 32)}");

            GD.Print($"R159 DONE wide={_wide} seed={_seed} stormyResets={rt.StormyIntroFlashResetCount} thunder={rt.StormyThunderCueCount} out={_outDir}");
            scene.QueueFree(); await Frames(3); scene = null;
        }
        catch (Exception ex)
        {
            Check("probe no exception", false, ex.ToString());
        }
        finally
        {
            try { if (scene != null) { scene.QueueFree(); } GetTree().Paused = false; } catch { }
            GD.Print($"R159 STORMY410 SUMMARY tag={_tag} pass={_passed} fail={_failed} seed={_seed} wide={_wide}");
            await Frames(2);
            GetTree().Quit(_failed == 0 ? 0 : 1);
        }
    }

    private static bool ThunderAt(StormyNightState state, int beforeCounter, bool expected)
    {
        var rng = new Mt19937(123u);
        StormyNightRules.Step(ref state, ref beforeCounter, false, StormyNightScene.Playing, false, rng, out var thunder);
        return thunder == expected;
    }
}
