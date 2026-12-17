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
using PVZGodotZP.Presentation.Reanim;

namespace PVZGodotZP.Dev;

/// <summary>
/// r54 whack_a_zombie probe. Boots the real LevelScene/LevelRuntime for 2-5 and drives the
/// actual input/step path: fixed cards, weighted graves, hammer click (miss/helmet/kill),
/// swipe animation state, wave timeline, refills, final wave, delayed win and reward drop.
/// Also switches 2-1's definition to whack_a_zombie in memory to prove the mode is generic.
///   Godot_console.exe --headless --path . -- --scene=res://src/Dev/WhackR54Probe.tscn --whack-out=work/whack-r54
/// </summary>
public partial class WhackR54Probe : Node
{
    private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;
    private string _outDir = "work/whack-r54";
    private int _passed;
    private int _failed;
    private int _captures;
    private bool _visualMode;
    private bool _finished;

    private static object? RawField(object target, string name) =>
        target.GetType().GetField(name, Flags)?.GetValue(target);
    private static T? Field<T>(object target, string name) where T : class => RawField(target, name) as T;
    private static void SetField(object target, string name, object? value) =>
        (target.GetType().GetField(name, Flags) ?? throw new InvalidOperationException("field " + name + " missing")).SetValue(target, value);
    private static object? Call(object target, string name, params object?[] args) =>
        (target.GetType().GetMethod(name, Flags) ?? throw new InvalidOperationException("method " + name + " missing")).Invoke(target, args);
    private static string AbsolutePath(string path) => Path.IsPathRooted(path)
        ? Path.GetFullPath(path)
        : Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), path));

    private void Check(string name, bool condition, string detail = "")
    {
        if (condition)
        {
            _passed++;
            GD.Print("R54 WHACK PASS " + name + (detail.Length > 0 ? " detail=" + detail : string.Empty));
        }
        else
        {
            _failed++;
            GD.PrintErr("R54 WHACK FAIL " + name + " detail=" + detail);
        }
    }

    private async Task NextFrames(int count = 1)
    {
        for (var i = 0; i < count; i++)
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    public override void _Ready()
    {
        ProcessPriority = 100;
        foreach (var raw in OS.GetCmdlineUserArgs())
        {
            if (raw.StartsWith("--whack-out=", StringComparison.Ordinal))
                _outDir = raw["--whack-out=".Length..];
            else if (raw == "--whack-visual")
                _visualMode = true;
        }
        _outDir = _outDir.Replace('\\', '/');
        Directory.CreateDirectory(AbsolutePath(Path.Combine(_outDir, "profiles")));
        GD.Print($"R54 WHACK PROBE start out={_outDir} display={DisplayServer.GetName()}");
        _ = RunAsync();
    }

    private void Finish()
    {
        if (_finished) return;
        _finished = true;
        GD.Print($"R54 WHACK SUMMARY pass={_passed} fail={_failed}");
        GetTree().Quit(_failed == 0 ? 0 : 1);
    }

    private string WriteProfile(string fileName, int level)
    {
        var data = GameDataLoader.LoadEmbedded();
        var unlocks = data.Plants.Select(plant => plant.Id).Append("SHOVEL").Distinct().ToList();
        var payload = new Dictionary<string, object?>
        {
            ["Name"] = "WhackR54Probe", ["Language"] = "en", ["Level"] = level,
            ["Unlocks"] = unlocks, ["AdventureFinished"] = false, ["Purchases"] = 0,
        };
        var path = Path.Combine(AbsolutePath(Path.Combine(_outDir, "profiles")), fileName + ".json");
        File.WriteAllText(path, JsonSerializer.Serialize(payload, new JsonSerializerOptions { WriteIndented = true }));
        return path;
    }

    private async Task<(LevelScene Level, LevelRuntime Runtime, LevelAudioBridge Audio)> BootAsync(string levelId, int profileLevel, uint seed = 20261213)
    {
        OS.SetEnvironment("PVZ_PROFILE_PATH", WriteProfile("profile_" + levelId.Replace('-', '_'), profileLevel));
        Engine.TimeScale = 0.0;
        GetTree().Paused = false;
        var packed = GD.Load<PackedScene>("res://src/Scenes/LevelScene.tscn")
                     ?? throw new InvalidOperationException("LevelScene.tscn missing");
        var level = packed.Instantiate<LevelScene>();
        typeof(LevelScene).GetField("_levelId", Flags)!.SetValue(level, levelId);
        typeof(LevelScene).GetField("_seed", Flags)!.SetValue(level, seed);
        AddChild(level);
        await NextFrames(2);
        var runtime = Field<LevelRuntime>(level, "_runtime") ?? throw new InvalidOperationException("LevelRuntime missing for " + levelId);
        var audio = Field<LevelAudioBridge>(level, "_audio") ?? throw new InvalidOperationException("LevelAudioBridge missing");
        return (level, runtime, audio);
    }

    private static Vector2 BodyClickPoint(ActorSnapshot zombie, WhackAZombiePlan cfg) =>
        new(zombie.X + ExplosionGeometry.ZombieBodyLeft + ExplosionGeometry.ZombieBodyWidth / 2f,
            zombie.Y + ExplosionGeometry.ZombieBodyTop + ExplosionGeometry.ZombieBodyHeight / 2f - cfg.Hammer.CenterYOffset);

    private static void Click(LevelScene level, Vector2 point)
    {
        var press = new InputEventMouseButton
        {
            ButtonIndex = MouseButton.Left, Pressed = true, Position = point, GlobalPosition = point,
        };
        level._GuiInput(press);
        var release = new InputEventMouseButton
        {
            ButtonIndex = MouseButton.Left, Pressed = false, Position = point, GlobalPosition = point,
        };
        level._GuiInput(release);
    }

    private static ActorSnapshot? Snapshot(IActorCombatBridge combat, int handle)
    {
        foreach (var snapshot in combat.SnapshotActors())
            if (snapshot.Handle == handle)
                return snapshot;
        return null;
    }

    private static int KillAllZombies(LevelRuntime runtime)
    {
        if (runtime.Bridge is not IActorCombatBridge combat)
            return 0;
        var handles = new List<int>();
        foreach (var snapshot in combat.SnapshotActors())
            if (snapshot.IsZombie && snapshot.IsAlive)
                handles.Add(snapshot.Handle);
        var killed = 0;
        foreach (var handle in handles)
            if (combat.KillActorWithLoot(handle))
                killed++;
        return killed;
    }

    private void VerifyStatic()
    {
        var data = GameDataLoader.LoadEmbedded();
        var definition = data.GetLevelDefinition(15);
        var plan = LevelInterpreter.Interpret(definition, data);
        var cfg = plan.WhackAZombie;
        Check("plan 2-5 id/index", plan.Id == "2-5" && plan.Index == 15, $"id={plan.Id} index={plan.Index}");
        Check("plan 2-5 isMinigame whack_a_zombie", plan.IsMinigame && plan.MinigameMode == "whack_a_zombie", $"{plan.IsMinigame}/{plan.MinigameMode}");
        Check("plan 2-5 startingSun=0 skySun=false", plan.StartingSun == 0 && !plan.SkySunEnabled, $"sun={plan.StartingSun} sky={plan.SkySunEnabled}");
        Check("plan 2-5 cards 3 locked [POTATO_MINE,GRAVE_BUSTER,CHERRY_BOMB]",
            plan.CardSelection == CardSelectionMode.Locked && plan.Cards.Count == 3 &&
            string.Join(",", plan.Cards.Select(card => card.SeedId)) == "POTATO_MINE,GRAVE_BUSTER,CHERRY_BOMB",
            string.Join(",", plan.Cards.Select(card => card.SeedId)));
        Check("plan 2-5 no static graves/reveal", plan.Graves.Count == 0 && plan.GraveRevealTicks == 0, $"graves={plan.Graves.Count} reveal={plan.GraveRevealTicks}");
        Check("plan 2-5 carrier waves budgets empty", plan.Waves.WaveCount == 8 && plan.Waves.FirstCountdownTicks == 200 && plan.Waves.Points is { Budgets.Count: 0 },
            $"count={plan.Waves.WaveCount} first={plan.Waves.FirstCountdownTicks} budgets={plan.Waves.Points?.Budgets.Count}");
        Check("plan 2-5 whack block parsed", cfg is { Enabled: true, InitialGraves: 9, MinimumGraves: 5, GraveRefillCountdown: 100, WaveCount: 8, FirstWaveCountdown: 200, WaveIntervalTicks: 2000, FinalWaveCount: 20 },
            cfg == null ? "null" : $"initial={cfg.InitialGraves} min={cfg.MinimumGraves} refill={cfg.GraveRefillCountdown} interval={cfg.WaveIntervalTicks} final={cfg.FinalWaveCount}");
        Check("plan 2-5 whack grid 3..8 x 0..4 weights 1/100000", cfg != null && cfg.GraveColumnMin == 3 && cfg.GraveColumnMax == 8 && cfg.GraveRowMin == 0 && cfg.GraveRowMax == 4 && cfg.OccupiedCellWeight == 1 && cfg.EmptyCellWeight == 100000,
            cfg == null ? "null" : $"cols={cfg.GraveColumnMin}..{cfg.GraveColumnMax} rows={cfg.GraveRowMin}..{cfg.GraveRowMax} w={cfg.OccupiedCellWeight}/{cfg.EmptyCellWeight}");
        Check("plan 2-5 hammer 45/-20/900", cfg != null && MathF.Abs(cfg.Hammer.Radius - 45f) < 0.001f && MathF.Abs(cfg.Hammer.CenterYOffset + 20f) < 0.001f && cfg.Hammer.HelmetDamage == 900,
            cfg == null ? "null" : $"r={cfg.Hammer.Radius} y={cfg.Hammer.CenterYOffset} dmg={cfg.Hammer.HelmetDamage}");
        Check("plan 2-5 allowed type indices [0,2,4]", cfg != null && string.Join(",", cfg.AllowedZombieTypeIndices) == "0,2,4", cfg == null ? "null" : string.Join(",", cfg.AllowedZombieTypeIndices));
        Check("plan 2-5 final speed 2 chance tables", cfg != null && Math.Abs(cfg.FinalWaveMaxSpeed - 2.0) < 0.0001 &&
            string.Join(",", cfg.DoubleChance) == "0,30,10,10,15,18" && string.Join(",", cfg.TripleChance) == "0,0,0,0,10,13" &&
            string.Join(",", cfg.PailChance) == "0,0,0,10,15,15" && string.Join(",", cfg.ConeChance) == "0,0,30,30,30,30" &&
            string.Join(",", cfg.SpawnCounterStart) == "100,30" && string.Join(",", cfg.SpawnCounterEnd) == "200,60" &&
            cfg.MaxSpeedCurve.Count == 2 && cfg.MaxSpeedCurve[0] == 1 && cfg.MaxSpeedCurve[1] == 3,
            cfg == null ? "null" : "tables ok");
        Check("plan 2-5 reward HYPNO_SHROOM / music loonboon", plan.Definition.Reward?.EffectiveSeedId == "HYPNO_SHROOM" && plan.Definition.Music.Track == "loonboon",
            $"reward={plan.Definition.Reward?.EffectiveSeedId} music={plan.Definition.Music.Track}");
    }

    private async Task RunLevel25Async()
    {
        var (level, runtime, audio) = await BootAsync("2-5", 15);
        try
        {
            var cfg = runtime.WhackAZombieActive ? runtime.Plan.WhackAZombie! : throw new InvalidOperationException("2-5 not whack-active");
            Check("2-5 boot LevelScene creates runtime", runtime.Phase == LevelPhase.Intro && runtime.TimelineTick == 0, $"phase={runtime.Phase} timeline={runtime.TimelineTick}");
            Check("2-5 Dave whack tutorial active at intro start", runtime.DaveAvailable && runtime.DaveVariantId == "whack-any-round" &&
                runtime.DaveShiftTicks == 2500 && runtime.IntroEndTick == 8500 && runtime.BattleStartTick == 9050 && !runtime.ReadySetPlantEnabled,
                $"available={runtime.DaveAvailable} variant={runtime.DaveVariantId} shift={runtime.DaveShiftTicks} introEnd={runtime.IntroEndTick} battle={runtime.BattleStartTick} ready={runtime.ReadySetPlantEnabled}");
            Check("2-5 runtime mode flags", runtime.WhackAZombieActive && !runtime.UsesSkySun && !runtime.UsesSeedChooser && runtime.AutoCardSeedIds.Count == 3,
                $"active={runtime.WhackAZombieActive} sky={runtime.UsesSkySun} chooser={runtime.UsesSeedChooser} auto=[{string.Join(",", runtime.AutoCardSeedIds)}]");
            Check("2-5 no normal wave plan consumed", runtime.WaveZombiePlan.Count == 0, $"wavePlan={runtime.WaveZombiePlan.Count}");
            var graves = runtime.Graves.ToList();
            Check("2-5 initial weighted graves=9", runtime.GraveCount == 9 && graves.Count == 9, $"count={runtime.GraveCount}");
            Check("2-5 graves unique inside cols 3..8 rows 0..4", graves.All(g => g.Column is >= 3 and <= 8 && g.Row is >= 0 and <= 4) && graves.Select(g => (g.Column, g.Row)).Distinct().Count() == 9,
                string.Join(";", graves.Select(g => $"({g.Column},{g.Row}){g.Counter}{(g.IsSpecial ? "*" : "")}")));
            Check("2-5 grave counters -49..0", graves.All(g => g.Counter is <= 0 and >= -49), string.Join(",", graves.Select(g => g.Counter)));
            Check("2-5 exactly one special grave picked", graves.Count(g => g.IsSpecial) == 1, $"special={graves.Count(g => g.IsSpecial)}");
            Check("2-5 graves not yet enabled during intro", !runtime.GravesEnabled, $"enabled={runtime.GravesEnabled}");

            // r67 original 2-5 timeline: Dave 401..406 (405 shows hammer prop / bowling stripe,
            // 406 enables graves) -> leave -> non-scrolling jump -> mower -> Battle at 9050.
            // SeekTo is the documented probe fast-forward and walks those dialogue steps.
            var guard = 0;
            if (runtime.Phase == LevelPhase.Intro) runtime.SeekTo(runtime.BattleStartTick);
            while (runtime.Phase != LevelPhase.Battle && guard++ < 30000)
                runtime.Step();
            Check("2-5 Dave intro routes straight to Battle without chooser on the shifted timeline",
                runtime.Phase == LevelPhase.Battle && runtime.BattleStartTick == 9050 && runtime.IntroEndTick == 8500 &&
                runtime.TimelineTick == 9050 && runtime.DaveShiftTicks == 2500 && runtime.DaveVariantId == "whack-any-round" &&
                !runtime.ReadySetPlantEnabled && runtime.DaveTutorialState == 0,
                $"phase={runtime.Phase} battleStart={runtime.BattleStartTick} introEnd={runtime.IntroEndTick} timeline={runtime.TimelineTick} extraSteps={guard} variant={runtime.DaveVariantId} ready={runtime.ReadySetPlantEnabled} tutorial={runtime.DaveTutorialState}");
            Check("2-5 battle starts with 3 fixed cards and 0 sun", runtime.BattleCards.Count == 3 && runtime.Sun == 0 &&
                string.Join(",", runtime.BattleCards.Select(card => card.SeedId)) == "POTATO_MINE,GRAVE_BUSTER,CHERRY_BOMB" &&
                string.Join(",", runtime.BattleCards.Select(card => card.Cost)) == "25,75,150",
                $"cards=[{string.Join(",", runtime.BattleCards.Select(card => card.SeedId + ":" + card.Cost))}] sun={runtime.Sun}");
            Check("2-5 battle starts with wave 0 countdown 200 and graves enabled", runtime.WaveIndex == 0 && runtime.WaveCountdown == 200 && runtime.GravesEnabled && runtime.HammerSwingAge == -1,
                $"wave={runtime.WaveIndex} countdown={runtime.WaveCountdown} gravesEnabled={runtime.GravesEnabled} age={runtime.HammerSwingAge}");
            Check("2-5 sky sun never scheduled/fallen", runtime.SkySunCountdown == 0 && runtime.SkySunsFallen == 0, $"countdown={runtime.SkySunCountdown} fallen={runtime.SkySunsFallen}");
            Check("2-5 battle music loonboon", audio.LastMusicTrack == "loonboon", $"track={audio.LastMusicTrack}");
            Check("2-5 hammer cursor reanim built", Field<ReanimPlayer>(level, "_hammerCursor") is { } hc && hc.CurrentAnimation?.Name == "anim_whack_zombie" && hc.CurrentAnimation.FrameCount == 9,
                $"anim={Field<ReanimPlayer>(level, "_hammerCursor")?.CurrentAnimation?.Name} frames={Field<ReanimPlayer>(level, "_hammerCursor")?.CurrentAnimation?.FrameCount}");
            Call(level, "UpdateHammerCursor", (Vector2?)new Vector2(400, 300));
            var hammer = Field<ReanimPlayer>(level, "_hammerCursor")!;
            Check("2-5 hammer cursor visible at held last frame", hammer.Visible && hammer.Position == new Vector2(350, 281) && hammer.CurrentGlobalFrame == 8,
                $"visible={hammer.Visible} pos={hammer.Position} frame={hammer.CurrentGlobalFrame}");

            var combat = runtime.Bridge as IActorCombatBridge ?? throw new InvalidOperationException("combat bridge missing");
            var cues = audio.CueLog;

            // Miss + Hammer reanim reset on a real mouse-down routed through LevelScene._GuiInput.
            var swingsBefore = runtime.HammerSwingCount;
            Click(level, new Vector2(700, 500));
            Check("hammer miss swings + FOLEY_SWING", runtime.HammerSwingCount == swingsBefore + 1 && runtime.WhackLastHammerOutcome == "miss" && runtime.HammerSwingAge == 0 && cues.LastOrDefault() == "swing",
                $"swings={runtime.HammerSwingCount} outcome={runtime.WhackLastHammerOutcome} age={runtime.HammerSwingAge} lastCue={cues.LastOrDefault()}");
            Call(level, "UpdateHammerCursor", (Vector2?)new Vector2(700, 500));
            Check("hammer click resets anim to mAnimTime=0.2 (frame 1)", hammer.CurrentGlobalFrame == 1, $"frame={hammer.CurrentGlobalFrame} age={runtime.HammerSwingAge}");

            // Unarmoured normal zombie via real click: FOLEY_BONK + immediate DieWithLoot.
            Check("spawn test Z_01", runtime.SpawnZombieAtForTest("Z_01", 500f, 2));
            var z1 = combat.SnapshotActors().First(s => s.IsZombie && s.ActorId == "Z_01" && s.IsAlive);
            var click1 = BodyClickPoint(z1, cfg);
            var killsBefore = runtime.WhackKilledCount;
            Click(level, click1);
            Check("hammer kills unarmoured Z_01 via click", runtime.WhackLastHammerOutcome == "killed" && runtime.WhackKilledCount == killsBefore + 1 && cues.LastOrDefault() == "bonk" &&
                Snapshot(combat, z1.Handle) is not { IsAlive: true },
                $"outcome={runtime.WhackLastHammerOutcome} killed={runtime.WhackKilledCount} cue={cues.LastOrDefault()} hit={runtime.WhackLastHammerHitHandle}");
            runtime.Step();
            Check("hammer swing age advances one per battle tick", runtime.HammerSwingAge == 1, $"age={runtime.HammerSwingAge}");

            // Cone helmet: 900 damage removes the 370 HP cone but does not kill; second swing kills.
            Check("spawn test Z_02", runtime.SpawnZombieAtForTest("Z_02", 500f, 2));
            var cone = combat.SnapshotActors().First(s => s.IsZombie && s.ActorId == "Z_02" && s.IsAlive);
            var conePoint = BodyClickPoint(cone, cfg);
            var helmetBefore = runtime.WhackHelmetHitCount;
            Click(level, conePoint);
            var coneAfter = Snapshot(combat, cone.Handle)!.Value;
            Check("hammer helmet hit cone: 900 dmg, plastichit, survives", runtime.WhackLastHammerOutcome == "helmet" && runtime.WhackHelmetHitCount == helmetBefore + 1 &&
                cues.LastOrDefault() == "plastichit" && coneAfter.IsAlive && coneAfter.Health == 270 && !coneAfter.HasHelmet,
                $"outcome={runtime.WhackLastHammerOutcome} alive={coneAfter.IsAlive} health={coneAfter.Health} helmet={coneAfter.HelmetHealth} cue={cues.LastOrDefault()}");
            Click(level, conePoint);
            Check("hammer second cone hit kills", runtime.WhackLastHammerOutcome == "killed" && cues.LastOrDefault() == "bonk" && Snapshot(combat, cone.Handle) is not { IsAlive: true },
                $"outcome={runtime.WhackLastHammerOutcome} cue={cues.LastOrDefault()}");

            // Pail helmet (actor Z_03): 1100 HP needs two 900-damage helmet hits, third swing kills.
            Check("spawn test Z_03", runtime.SpawnZombieAtForTest("Z_03", 300f, 0));
            var pail = combat.SnapshotActors().First(s => s.IsZombie && s.ActorId == "Z_03" && s.IsAlive);
            var pailPoint = BodyClickPoint(pail, cfg);
            Click(level, pailPoint);
            var pail1 = Snapshot(combat, pail.Handle)!.Value;
            Check("pail hit 1: 1100->200, shield_hit, survives", runtime.WhackLastHammerOutcome == "helmet" && cues.LastOrDefault() == "shield_hit" && pail1.IsAlive && pail1.HelmetHealth == 200 && pail1.Health == 270,
                $"alive={pail1.IsAlive} helm={pail1.HelmetHealth} hp={pail1.Health} cue={cues.LastOrDefault()}");
            Click(level, pailPoint);
            var pail2 = Snapshot(combat, pail.Handle)!.Value;
            Check("pail hit 2: helmet drops, body survives", runtime.WhackLastHammerOutcome == "helmet" && cues.LastOrDefault() == "shield_hit" && pail2.IsAlive && !pail2.HasHelmet && pail2.Health == 270,
                $"alive={pail2.IsAlive} helm={pail2.HelmetHealth} hp={pail2.Health} cue={cues.LastOrDefault()}");
            Click(level, pailPoint);
            var pailKillCues = cues.Skip(Math.Max(0, cues.Count - 2)).ToList();
            Check("pail hit 3 kills with bonk (r66: followed by original DropLoot FOLEY_SPAWN_SUN / FOLEY_COIN when loot drops)",
                runtime.WhackLastHammerOutcome == "killed" && (cues.LastOrDefault() == "bonk" || (pailKillCues.Count == 2 && pailKillCues[0] == "bonk" && pailKillCues[1] == "spawn_sun")) &&
                Snapshot(combat, pail.Handle) is not { IsAlive: true },
                $"outcome={runtime.WhackLastHammerOutcome} lastCues=[{string.Join(",", pailKillCues)}]");

            // r66: killing can now leave real money coins / whack-window suns on the lawn.
            // They are clickable pickups with priority over the hammer, so isolate this next
            // render-order assertion from loot that happened to fall on its click point.
            if (RawField(runtime, "_coins") is System.Collections.IList coinList) coinList.Clear();
            if (RawField(runtime, "_suns") is System.Collections.IList sunList) sunList.Clear();

            // Render-order target: two overlapping rows, the higher row (larger render order) wins.
            Check("spawn topmost pair", runtime.SpawnZombieAtForTest("Z_01", 300f, 0) && runtime.SpawnZombieAtForTest("Z_01", 300f, 1));
            var row0 = combat.SnapshotActors().First(s => s.IsZombie && s.IsAlive && s.Row == 0 && s.ActorId == "Z_01");
            var row1 = combat.SnapshotActors().First(s => s.IsZombie && s.IsAlive && s.Row == 1 && s.ActorId == "Z_01");
            Click(level, new Vector2(357f, 187f));
            var row0After = Snapshot(combat, row0.Handle)!.Value;
            var row1After = Snapshot(combat, row1.Handle)!.Value;
            Check("hammer picks highest render order (row1 over row0) on circle overlap", runtime.WhackLastHammerOutcome == "killed" && row1After.IsAlive == false && row0After.IsAlive,
                $"outcome={runtime.WhackLastHammerOutcome} row0Alive={row0After.IsAlive} row1Alive={row1After.IsAlive} hit={runtime.WhackLastHammerHitHandle}");
            // Clean the leftover row0 and any survivor before the wave timeline.
            Click(level, BodyClickPoint(row0After, cfg));
            KillAllZombies(runtime);

            // DropLootPiece whack branch: repeated real hammer kills must eventually trigger the
            // 3-COIN_SUN burst (25 each); uncollected sun does not enter the bank by itself.
            var lootBefore = runtime.WhackLootDropCount;
            var sunTokensBefore = ((System.Collections.ICollection?)(RawField(runtime, "_suns")))?.Count ?? 0;
            var lootTries = 0;
            while (runtime.WhackLootDropCount == lootBefore && lootTries++ < 200)
            {
                if (!runtime.SpawnZombieAtForTest("Z_01", 650f, 4)) break;
                var lootTarget = combat.SnapshotActors().First(s => s.IsZombie && s.IsAlive && s.Row == 4);
                Click(level, BodyClickPoint(lootTarget, cfg));
            }
            var sunTokensAfter = ((System.Collections.ICollection?)(RawField(runtime, "_suns")))?.Count ?? 0;
            Check("hammer kill DropLootPiece can drop 3 sun coins (25 each)", runtime.WhackLootDropCount > lootBefore && sunTokensAfter >= sunTokensBefore + 3 && runtime.Sun == 0,
                $"tries={lootTries} drops={runtime.WhackLootDropCount - lootBefore} sunTokens={sunTokensBefore}->{sunTokensAfter} bankSun={runtime.Sun}");
            KillAllZombies(runtime);

            // Fixed cards + sun + rules: starting sun 0 cannot lift; grant sun via the real
            // collect pipeline (spawn a grounded token then CollectSunAt + flight ticks).
            var beforeSelect = runtime.SelectBattleCard(0);
            Check("card unaffordable at 0 sun", !beforeSelect && runtime.SelectedCard == -1, $"selected={runtime.SelectedCard}");
            runtime.SpawnSun(200, 45, 30);
            Check("collect sun token", runtime.CollectSunAt(new Vector2(45, 30)));
            for (var i = 0; i < 4 && runtime.Sun < 200; i++)
                runtime.Step();
            Check("sun collected reaches bank", runtime.Sun == 200, $"sun={runtime.Sun}");
            // Plant POTATO_MINE on an empty in-range cell, then fill all free in-range cells
            // with WhackAZombiePlaceGraves: the occupied cell must die + receive a grave.
            var chosen = graves.Select(g => (g.Column, g.Row)).ToList();
            int plantCol = -1, plantRow = -1;
            for (var col = cfg.GraveColumnMin; col <= cfg.GraveColumnMax && plantCol < 0; col++)
                for (var row = cfg.GraveRowMin; row <= cfg.GraveRowMax; row++)
                    if (!runtime.HasGraveAt(col, row)) { plantCol = col; plantRow = row; break; }
            Check("found empty in-range cell", plantCol >= 0, $"cell=({plantCol},{plantRow})");
            Check("select POTATO_MINE + plant", runtime.SelectBattleCard(0) && runtime.TryPlantSelected(plantCol, plantRow) && runtime.Sun == 175,
                $"selected={runtime.SelectedCard} sun={runtime.Sun}");
            var mine = combat.SnapshotActors().FirstOrDefault(s => s.IsPlant && s.IsAlive && s.Row == plantRow && MathF.Abs(s.X - BoardGeometry.GridToPixelX(plantCol)) < 30f);
            Check("potato mine actor placed in chosen cell", mine.IsPlant, $"handle={mine.Handle} row={mine.Row} x={mine.X}");
            var placedAll = (int)(Call(runtime, "WhackPlaceGraves", 30, false) ?? 0);
            var mineAfter = Snapshot(combat, mine.Handle);
            Check("WhackAZombiePlaceGraves fills free cells and kills occupied plant", runtime.GraveCount == 30 && placedAll == 21 && runtime.HasGraveAt(plantCol, plantRow) && mineAfter is not { IsAlive: true },
                $"liveGraves={runtime.GraveCount} placed={placedAll} occupiedHasGrave={runtime.HasGraveAt(plantCol, plantRow)} mineAlive={mineAfter?.IsAlive}");

            // GRAVE_BUSTER can be planted on a grave; spawn candidates exclude its cell while alive.
            runtime.SpawnSun(100, 45, 30);
            runtime.CollectSunAt(new Vector2(45, 30));
            for (var i = 0; i < 4 && runtime.Sun < 275; i++)
                runtime.Step();
            var gbGrave = runtime.Graves.First(g => g.IsAlive && g.Column == plantCol && g.Row == plantRow);
            var selectGb = runtime.SelectBattleCard(1);
            var plantGb = runtime.TryPlantSelected(gbGrave.Column, gbGrave.Row);
            var excluded = (bool)(Call(runtime, "WhackCellHasGraveConsumer", gbGrave.Column, gbGrave.Row) ?? false);
            Check("GRAVE_BUSTER planted on grave excluded from spawn candidates", selectGb && plantGb && excluded && runtime.BattleCards[1].CooldownTicks > 0,
                $"select={selectGb} plant={plantGb} excluded={excluded} sun={runtime.Sun}");
            var speedCueHasDirt = false;

            // ---------------- Wave timeline up to the delayed win + reward ----------------
            var expectedTransitions = new[] { 200, 2200, 4200, 6200, 8200, 10200, 12200, 14200 };
            var transitions = new List<(int Wave, int Tick)>();
            var lastWave = runtime.WaveIndex;
            var firstSpawnTick = -1;
            var finalSpawnTick = -1;
            var finalRolled = -1;
            var finalSpawned = -1;
            var finalHandles = new HashSet<int>();
            var finalTypes = new HashSet<string>();
            var finalSpeeds = new List<float>();
            var finalCells = new HashSet<(int, int)>();
            var finalRowsUnique = true;
            var finalPositionsValid = true;
            var finalRiskBefore = 0;
            var safety = 0;
            var wonTick = -1;
            while (safety++ < 17000 && runtime.Phase == LevelPhase.Battle)
            {
                runtime.Step();
                var tick = runtime.BattleTick;
                if (firstSpawnTick < 0 && runtime.WhackSpawnedTotal > 0)
                    firstSpawnTick = tick;
                if (runtime.WaveIndex != lastWave)
                {
                    lastWave = runtime.WaveIndex;
                    transitions.Add((lastWave, tick));
                }
                if (finalSpawnTick < 0 && runtime.WhackLastGroupWave == 8 && runtime.WhackSpawnedByWave.TryGetValue(8, out var w8) && w8 > 0)
                {
                    finalSpawnTick = tick;
                    finalRolled = runtime.WhackLastGroupRolledCount;
                    finalSpawned = runtime.WhackLastGroupCount;
                    var liveZombies = combat.SnapshotActors().Where(s => s.IsZombie && s.IsAlive).ToList();
                    foreach (var z in liveZombies)
                    {
                        finalHandles.Add(z.Handle);
                        finalTypes.Add(z.ActorId);
                        finalCells.Add((BoardGeometry.PixelToGridX((int)MathF.Floor(z.X + 25f)), z.Row));
                        finalRiskBefore++;
                    }
                    finalRowsUnique = finalCells.Count == liveZombies.Count;
                    var liveGraveCells = runtime.Graves.Where(g => g.IsAlive).Select(g => (g.Column, g.Row)).ToHashSet();
                    finalPositionsValid = liveZombies.All(z => liveGraveCells.Contains((BoardGeometry.PixelToGridX((int)MathF.Floor(z.X + 25f)), z.Row)));
                    var actorSpeeds = new List<float>();
                    if (runtime.Bridge is ActorSceneBridge sceneBridge)
                    {
                        foreach (var z in liveZombies)
                        {
                            if (sceneBridge.TryGetActorState(z.Handle) is { } st)
                                actorSpeeds.Add(st.Speed);
                        }
                    }
                    finalSpeeds.Clear();
                    finalSpeeds.AddRange(actorSpeeds);
                    speedCueHasDirt = audio.CueLog.Contains("dirt_rise");
                }
                if (runtime.LevelAwardActive)
                {
                    wonTick = tick;
                    break;
                }
                KillAllZombies(runtime);
            }
            Check("wave transitions at 200/2200/.../14200", transitions.Count == 8 && transitions.Select((pair, i) => pair.Wave == i + 1 && pair.Tick == expectedTransitions[i]).All(ok => ok),
                string.Join(",", transitions.Select(pair => $"{pair.Wave}@{pair.Tick}")));
            Check("first wave spawns at battle tick 200", firstSpawnTick == 200 && runtime.WhackSpawnedByWave.TryGetValue(1, out var wave1Count) && wave1Count >= 1,
                $"firstSpawnTick={firstSpawnTick} wave1={runtime.WhackSpawnedByWave.GetValueOrDefault(1)}");
            Check("final wave spawns 299 ticks after wave 8 transition (tick 14499), rolled 20", finalSpawnTick == 14499 && finalRolled == 20,
                $"finalSpawnTick={finalSpawnTick} rolled={finalRolled} spawned={finalSpawned} transitions={transitions.Count}");
            Check("final wave spawns 20 mixed cone/pail from distinct graves", finalSpawned == 20 && finalTypes.SetEquals(new[] { "Z_02", "Z_03" }) && finalRowsUnique && finalPositionsValid && finalSpeeds.Count == 20,
                $"spawned={finalSpawned} types=[{string.Join(",", finalTypes)}] rowsUnique={finalRowsUnique} posValid={finalPositionsValid} speeds={finalSpeeds.Count}");
            Check("final wave speeds within [0.5, 2] and roll maxSpeed 2", finalSpeeds.Count == 20 && finalSpeeds.All(s => s >= 0.5f && s <= 2f) && Math.Abs(runtime.WhackLastGroupMaxSpeed - 2f) < 0.001f && finalSpeeds.Any(s => s > 1.81f),
                $"min={finalSpeeds.DefaultIfEmpty().Min():F3} max={finalSpeeds.DefaultIfEmpty().Max():F3}");
            Check("spawn cues include FOLEY_DIRT_RISE", speedCueHasDirt, $"dirtRiseLogged={speedCueHasDirt}");
            Check("7 grave refill checks before final spawn, grave count grows", runtime.WhackGraveRefills == 7 && runtime.WhackGravesPlacedTotal > 30,
                $"refills={runtime.WhackGraveRefills} placedTotal={runtime.WhackGravesPlacedTotal} live={runtime.GraveCount}");
            Check("delayed win triggers one tick after final zombies cleared, reward HYPNO_SHROOM", wonTick == 14500 && runtime.LevelAwardActive && runtime.LevelAwardKind == "seed" && runtime.LevelAwardSeedId == "HYPNO_SHROOM",
                $"wonTick={wonTick} award={runtime.LevelAwardActive} kind={runtime.LevelAwardKind} seed={runtime.LevelAwardSeedId}");
            Check("win shows LevelAward packet via generic reward path", runtime.LevelAwardActive && runtime.LevelAwardReward?.EffectiveKind == "seed" && runtime.LevelAwardSeedId == "HYPNO_SHROOM",
                $"active={runtime.LevelAwardActive} seed={runtime.LevelAwardSeedId}");
            Check("collect award packet", runtime.CollectLevelAward());
            guard = 0;
            while (runtime.Phase == LevelPhase.Battle && guard++ < 2000)
                runtime.Step();
            Check("award collect completes to Won", runtime.Phase == LevelPhase.Won && runtime.AwardScreenTicks >= 0, $"phase={runtime.Phase} guard={guard} awardTicks={runtime.AwardScreenTicks}");
            Check("Won path keeps HYPNO seed id", runtime.LevelAwardSeedId == "HYPNO_SHROOM", runtime.LevelAwardSeedId);
        }
        finally
        {
            level.QueueFree();
            await NextFrames(2);
        }
    }

    private async Task RunGenericOverlayAsync()
    {
        // Switch the ordinary 2-1 definition (Id stays "2-1") to whack_a_zombie with the
        // same whackAZombie block: proves the mode is selected by plan fields, not by level id.
        var data = GameDataLoader.LoadEmbedded();
        var def25 = data.GetLevelDefinition(15);
        var def = data.GetLevelDefinition(11);
        def.IsMinigame = true;
        def.MinigameMode = "whack_a_zombie";
        def.SeedBank = def25.SeedBank;
        def.AllowedZombies = def25.AllowedZombies;
        def.WhackAZombie = def25.WhackAZombie;
        def.Waves = def25.Waves;
        def.FirstCountdownReplay = 200;
        def.StartingSun = 0;
        def.SkySunEnabled = false;
        def.Graves = null;
        def.Intro = null;
        def.Lawn = null;
        def.Chooser = null;
        def.ReadySetPlant = new LevelReadySetPlantDefinition { Enabled = false };
        def.Tutorial = null;
        def.Music = def25.Music;
        def.Reward = def25.Reward;
        def.Presentation.ShowShovel = false;
        def.Presentation.SeedBankSlots = 3;
        var plan = LevelInterpreter.Interpret(def, data);
        Check("overlay 2-1 keeps its own id and becomes whack mode", plan.Id == "2-1" && plan.IsMinigame && plan.MinigameMode == "whack_a_zombie" && plan.WhackAZombie is { Enabled: true },
            $"id={plan.Id} mode={plan.MinigameMode} whack={plan.WhackAZombie != null}");
        Check("overlay locked 3 cards", plan.Cards.Count == 3 && plan.CardSelection == CardSelectionMode.Locked && plan.StartingSun == 0 && !plan.SkySunEnabled,
            string.Join(",", plan.Cards.Select(card => card.SeedId)));
        var assets = new LevelAssets();
        var audio = new LevelAudioBridge(this);
        var bridge = new ActorSceneBridge(assets);
        var layer = new Node2D { Name = "WhackOverlayLayer" };
        AddChild(layer);
        var runtime = new LevelRuntime(data, def, plan, assets, audio, bridge, layer, seed: 424242,
            playerName: "WhackOverlay", chooserProfile: new SeedChooserProfile { Level = 15, Unlocks = Array.Empty<string>() });
        try
        {
            Check("overlay runtime starts directly in Battle with whack active", runtime.Phase == LevelPhase.Battle && runtime.WhackAZombieActive && runtime.GraveCount == 9 && runtime.BattleCards.Count == 3,
                $"phase={runtime.Phase} active={runtime.WhackAZombieActive} graves={runtime.GraveCount} cards=[{string.Join(",", runtime.BattleCards.Select(card => card.SeedId))}]");
            Check("overlay no chooser and no sky sun", !runtime.UsesSeedChooser && !runtime.UsesSkySun && runtime.BattleCards[0].Cost == 25,
                $"chooser={runtime.UsesSeedChooser} sky={runtime.UsesSkySun}");
            var safety = 0;
            while (runtime.BattleTick < 200 && runtime.Phase == LevelPhase.Battle && safety++ < 1000)
                runtime.Step();
            Check("overlay first wave at tick 200 (same rules on a different level id)", runtime.BattleTick == 200 && runtime.WaveIndex == 1 && runtime.WhackSpawnedTotal >= 1 && runtime.WhackLastGroupWave == 1,
                $"tick={runtime.BattleTick} wave={runtime.WaveIndex} spawned={runtime.WhackSpawnedTotal} lastWave={runtime.WhackLastGroupWave}");
            if (runtime.Bridge is IActorCombatBridge combat)
            {
                var z = combat.SnapshotActors().FirstOrDefault(s => s.IsZombie && s.IsAlive);
                Check("overlay spawned zombie rises from a live grave cell", z.IsZombie && z.Row is >= 0 and <= 4 && z.X >= BoardGeometry.GridToPixelX(3) - 25,
                    $"handle={z.Handle} id={z.ActorId} x={z.X:F1} row={z.Row} alive={z.IsAlive}");
                Check("overlay rising zombie altitude/blocked before tick 250", z.IsZombie && runtime.WhackRisingCount >= 1, $"rising={runtime.WhackRisingCount}");
                runtime.Step();
                var hammered = runtime.HammerAt(new Vector2(z.X + 57f, z.Y + 97.5f));
                var zAfter = Snapshot(combat, z.Handle);
                Check("overlay hammer kills spawned zombie via combat bridge", hammered && runtime.WhackKilledCount >= 1 && zAfter is not { IsAlive: true },
                    $"outcome={runtime.WhackLastHammerOutcome} kills={runtime.WhackKilledCount} targetAlive={zAfter?.IsAlive}");
            }
            Check("overlay graves enabled + counters rising", runtime.GravesEnabled && runtime.Graves.Where(g => g.IsAlive).All(g => g.Counter >= -49), $"enabled={runtime.GravesEnabled}");
        }
        finally
        {
            layer.QueueFree();
            audio.ReleaseFoleyBank();
            await NextFrames(2);
        }
    }

    private async Task<Image?> CaptureAsync(LevelScene level, string fileName)
    {
        if (string.Equals(DisplayServer.GetName(), "headless", StringComparison.OrdinalIgnoreCase)) return null;
        await NextFrames(3);
        var image = GetViewport().GetTexture()?.GetImage();
        if (image == null) return null;
        if (image.GetWidth() != 800 || image.GetHeight() != 600)
            image.Resize(800, 600, Image.Interpolation.Bilinear);
        var path = Path.Combine(AbsolutePath(_outDir), fileName);
        var error = image.SavePng(path);
        if (error != Error.Ok) throw new InvalidOperationException($"SavePng {error} {path}");
        _captures++;
        GD.Print($"R54 WHACK SHOT {fileName} path={path}");
        return image;
    }

    private async Task RunVisualShotsAsync()
    {
        var (level, runtime, audio) = await BootAsync("2-5", 15);
        try
        {
            if (runtime.Phase == LevelPhase.Intro) runtime.SeekTo(runtime.BattleStartTick);
            var visualGuard = 0;
            while (runtime.Phase != LevelPhase.Battle && visualGuard++ < 30000) runtime.Step();
            SetField(level, "_demoPointer", (Vector2?)new Vector2(690, 500));
            await NextFrames(4);
            await CaptureAsync(level, "whack25_00_battle_start.png");
            while (runtime.BattleTick < 236 && runtime.Phase == LevelPhase.Battle)
                runtime.Step();
            await CaptureAsync(level, "whack25_01_first_wave_rising.png");
            if (runtime.Bridge is IActorCombatBridge combat)
            {
                var target = combat.SnapshotActors().FirstOrDefault(s => s.IsZombie && s.IsAlive);
                if (target.IsZombie)
                {
                    var point = BodyClickPoint(target, runtime.Plan.WhackAZombie!);
                    SetField(level, "_demoPointer", (Vector2?)point);
                    await NextFrames(2);
                    await CaptureAsync(level, "whack25_02_hammer_hover.png");
                    Click(level, point);
                    await CaptureAsync(level, "whack25_03_hammer_swing.png");
                    GD.Print($"R54 WHACK SHOT swing target={target.ActorId} x={target.X:F1} y={target.Y:F1} point={point} outcome={runtime.WhackLastHammerOutcome} cue={audio.CueLog.LastOrDefault()}");
                }
            }
            while (runtime.BattleTick < 2320 && runtime.Phase == LevelPhase.Battle)
                runtime.Step();
            SetField(level, "_demoPointer", (Vector2?)new Vector2(690, 500));
            await NextFrames(3);
            await CaptureAsync(level, "whack25_04_wave2_walking.png");
        }
        finally
        {
            level.QueueFree();
            await NextFrames(2);
        }
    }

    private async Task RunAsync()
    {
        try
        {
            if (_visualMode)
            {
                await RunVisualShotsAsync();
                Finish();
                return;
            }
            VerifyStatic();
            await RunLevel25Async();
            await RunGenericOverlayAsync();
        }
        catch (Exception exception)
        {
            _failed++;
            GD.PrintErr("R54 WHACK EXCEPTION " + exception);
        }
        Finish();
    }
}
