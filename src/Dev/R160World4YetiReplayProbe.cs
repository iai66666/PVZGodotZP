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
using PVZGodotZP.Presentation.Actors;
using PVZGodotZP.Presentation.Combat;
using PVZGodotZP.UI.Menus;

namespace PVZGodotZP.Dev;

/// <summary>
/// R160 real-window Yeti replay probe for 4-10 (Stormy Night).
///   * profile condition: first-time (AdventureFinished=false) stays 20 waves/no Yeti preview;
///     an AdventureFinished profile with Level>=ZOMBIE_YETI.StartingLevel (40) replays the source
///     30-wave schedule (flags 9/19/29) with the introduced Yeti only at index 15.
///   * real street preview: capacity 18, replay has Z_20 x1 + Ducky x1 (and the real preview
///     ZombieActor is bound with Zombie_yeti anim_idle); first-time has no Z_20.
///   * real ActorSceneBridge/Lite Yeti actor: wave-15 spawn properties, timer decrement,
///     UpdateYeti NORMAL -> PHASE_YETI_RUNNING(91), fixed 0.4 -> 0.8 speed, walk direction flip,
///     IsWalkingBackwards body/attack rect mirror (live plant target with mirrored attack span),
///     eat loop, damage thresholds (arm/head particle images), death 14 fps + 0.68 fall cue,
///     Diamond x4 DropLoot + mKilledYeti + Zombologist award, and running-off-board DieNoLoot.
/// Usage: godot --path . --scene=res://src/Dev/R160World4YetiReplayProbe.tscn -- --out=DIR --tag=name --wide=0|1
/// </summary>
public partial class R160World4YetiReplayProbe : Node2D
{
    private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;
    private string _outDir = "work/w4-research/r160-yeti-replay-probe";
    private string _tag = "r160";
    private uint _seed = 20261213u;
    private bool _wide;
    private int _passed, _failed;

    private static string F(float v) => v.ToString("0.###", CultureInfo.InvariantCulture);

    private void Check(string name, bool ok, string detail = "")
    {
        if (ok) _passed++; else _failed++;
        GD.Print((ok ? "R160 PASS " : "R160 FAIL ") + name + (detail.Length > 0 ? " detail=" + detail : ""));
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
        var image = GetViewport().GetTexture()?.GetImage();
        if (image == null) { Check("capture " + name, false, "no viewport image"); return; }
        Directory.CreateDirectory(_outDir);
        var path = Path.Combine(_outDir, _tag + "_" + name + ".png");
        var e = image.SavePng(path);
        Check("capture " + name, e == Error.Ok && File.Exists(path), path);
    }

    /// <summary>Capture a lit real frame: the original Stormy Night fill is solid black unless a
    /// flash is active (Challenge::DrawStormNight 2857-2861). Flash3/76 is a nearly transparent
    /// tail (white alpha ~3, dark ~95) so the real actors are visible; afterwards the probe goes
    /// back to the non-flash Normal/1e6 test state used for deterministic manual stepping.</summary>
    private async Task ShotLit(LevelRuntime rt, string name)
    {
        rt.SetStormyStateForTest(StormyNightState.Flash3, 76);
        await Frames(2);
        await Shot(name);
        rt.SetStormyStateForTest(StormyNightState.Normal, 1_000_000);
        await Frames(1);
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
        var unlocks = data.Plants.Select(p => p.Id).Distinct().ToList();
        if (!unlocks.Contains("SHOVEL")) unlocks.Add("SHOVEL");
        Directory.CreateDirectory(Path.Combine(_outDir, "profiles"));
        var path = Path.Combine(_outDir, "profiles", name + "_" + _tag + ".json");
        File.WriteAllText(path, JsonSerializer.Serialize(new Dictionary<string, object?>
        {
            ["Name"] = name, ["Language"] = "en", ["Level"] = ordinal, ["Unlocks"] = unlocks,
            ["AdventureFinished"] = finished, ["Purchases"] = 0,
        }));
        return path;
    }

    private static T Fld<T>(object o, string name) => (T)o.GetType().GetField(name, Flags)!.GetValue(o)!;

    private static void SetFld(object o, string name, object? value) =>
        o.GetType().GetField(name, Flags)!.SetValue(o, value);

    private static Actor? NodeFor(LevelRuntime rt, int handle)
    {
        var dict = (System.Collections.IDictionary)typeof(ActorSceneBridge).GetField("_actors", Flags)!.GetValue(rt.Bridge)!;
        foreach (var value in dict.Values)
            if (value is Actor a && a.State.Handle == handle)
                return a;
        return null;
    }

    private static List<Actor> AllActors(LevelRuntime rt)
    {
        var list = new List<Actor>();
        var dict = (System.Collections.IDictionary)typeof(ActorSceneBridge).GetField("_actors", Flags)!.GetValue(rt.Bridge)!;
        foreach (var value in dict.Values)
            if (value is Actor a) list.Add(a);
        return list;
    }

    private static LevelRuntime RuntimeOf(LevelScene scene) =>
        (LevelRuntime)typeof(LevelScene).GetField("_runtime", Flags)!.GetValue(scene)!;

    private async Task<LevelScene> BootScene(string profileName, int profileLevel, bool finished)
    {
        OS.SetEnvironment("PVZ_PROFILE_PATH", WriteProfile(profileName, profileLevel, finished));
        var packed = GD.Load<PackedScene>("res://src/Scenes/LevelScene.tscn") ?? throw new Exception("LevelScene missing");
        var scene = packed.Instantiate<LevelScene>();
        typeof(LevelScene).GetField("_levelId", Flags)!.SetValue(scene, "4-10");
        typeof(LevelScene).GetField("_seed", Flags)!.SetValue(scene, _seed);
        AddChild(scene);
        await Frames(3);
        return scene;
    }

    private async Task RunAsync()
    {
        LevelScene? scene = null;
        try
        {
            Directory.CreateDirectory(_outDir);
            Engine.TimeScale = 0.0;
            GetTree().Paused = false;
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
            var def = level.Definition;
            var plan = LevelInterpreter.Interpret(def, data);
            var yetiDef = data.Zombies.Single(z => z.Id == "ZOMBIE_YETI");
            var yetiType = yetiDef.TypeIndex;
            Check("data: Z_20 implemented with Yeti block/reanim/walk/idle/death, 19 implemented zombies",
                ActorCatalog.LoadEmbedded().Get("Z_20").Status == ActorImplementationStatus.Implemented &&
                ActorCatalog.LoadEmbedded().Zombies.Count(z => z.Status == ActorImplementationStatus.Implemented) == 19 &&
                ActorCatalog.LoadEmbedded().Get("Z_20").Reanim is { Body: "Zombie_yeti", EatFrameCount: 29 } &&
                ActorCatalog.LoadEmbedded().Get("Z_20").Yeti is { WalkSpeed: 0.4f, RunningSpeed: 0.8f, RunningState: 91 } &&
                yetiDef.StartingLevel == 40 && yetiType == 19,
                $"yetiType={yetiType} start={yetiDef.StartingLevel}");
            Check("data: 4-10 street types include Z_20, stormy enabled, allowed has no YETI, Plan.Waves still 20 first-time",
                def.Intro!.StreetZombies!.Types!.Contains("Z_20") && plan.StormyNight is { Enabled: true } &&
                !def.AllowedZombies.Contains("ZOMBIE_YETI") && plan.Waves.WaveCount == 20,
                $"types={def.Intro.StreetZombies.Types!.Count} allowed={def.AllowedZombies.Count} planWaves={plan.Waves.WaveCount}");

            // ---------- first-time profile: unchanged 20-wave schedule, no Yeti preview ----------
            scene = await BootScene("r160_first_" + _tag, 40, false);
            var firstRt = RuntimeOf(scene);
            Check("first-time profile (AdventureFinished=false, Level40): WaveCount20, effective schedule is Plan.Waves, 20 composed, no Yeti",
                firstRt.WaveCount == 20 && firstRt.WaveSchedule == firstRt.Plan.Waves &&
                firstRt.WaveZombiePlan.Count == 20 && firstRt.WaveZombiePlan.All(w => !w.Contains(yetiType)) &&
                firstRt.Plan.Waves.Points!.Budgets.All(b => b.IntroZombieTypeIndex != yetiType && !b.ForcedZombieTypeIndices.Contains(yetiType)),
                $"waveCount={firstRt.WaveCount} composed={firstRt.WaveZombiePlan.Count} schedWaves={firstRt.WaveSchedule.WaveCount}");
            Check("first-time preview: capacity18, 18 actual, no Z_20 entry/candidate/actor; not killed/awarded",
                firstRt.StreetPreview is { Capacity: 18, Count: 18 } fp &&
                fp.CandidateTypeIndices.All(t => t != yetiType) && fp.ActorIds.All(id => id != "Z_20") &&
                fp.Entries.Any(e => e.ActorId == "Z_20" && e.Count == 0) &&
                !firstRt.KilledYeti && !firstRt.ZombologistAwarded &&
                AllActors(firstRt).All(a => a.State.IsPreview == false || a.State.Definition.Id != "Z_20"),
                $"preview={firstRt.StreetPreview?.Count}/{firstRt.StreetPreview?.Capacity} entries=[{string.Join(",", firstRt.StreetPreview?.Entries.Select(e => e.ActorId + "x" + e.Count) ?? Array.Empty<string>())}]");
            scene.QueueFree();
            await Frames(3);
            scene = null;

            // ---------- finished profile (Level>=40): 30 waves / Yeti index 15 / preview Yeti+Ducky ----------
            scene = await BootScene("r160_replay_" + _tag, 40, true);
            var rt = RuntimeOf(scene);
            // Test-only weather override so screenshots actually show the actors rather than the
            // full-black Stormy flash fill (R159 owns the weather-state evidence). Normal state
            // is never a flash; a huge counter keeps the state normal across manual Step calls
            // without consuming RNG. The cutscene AnimateBoard reset still fires at 5000/8500.
            rt.SetStormyStateForTest(StormyNightState.Normal, 1_000_000);
            await Frames(2);
            var replayFlags = rt.WaveSchedule.Flags.Select((flag, i) => (flag, i)).Where(x => x.flag).Select(x => x.i).ToArray();
            var yetiWaves = Enumerable.Range(0, rt.WaveSchedule.WaveCount)
                .Where(i => rt.WaveZombiePlan[i].Contains(yetiType)).ToArray();
            Check("replay profile (AdventureFinished=true, Level40): effective 30 waves, flags[9,19,29], points x3, Yeti only index15 (1)",
                rt.WaveCount == 30 && rt.WaveSchedule.WaveCount == 30 && rt.Plan.Waves.WaveCount == 20 &&
                rt.WaveSchedule.Points!.Budgets.Count == 30 && rt.WaveSchedule.Points.PointMultiplier == 3.0 &&
                replayFlags.SequenceEqual(new[] { 9, 19, 29 }) && rt.WaveSchedule.Points.Budgets[15].IntroZombieTypeIndex == yetiType &&
                yetiWaves.SequenceEqual(new[] { 15 }) && rt.WaveZombiePlan[15].Count(t => t == yetiType) == 1 &&
                rt.WaveZombiePlan[29].All(t => t != yetiType) && rt.WaveSchedule.Points.Budgets[29].IntroZombieTypeIndex != yetiType,
                $"waves={rt.WaveCount} flags={string.Join(",", replayFlags)} yetiWaves=[{string.Join(",", yetiWaves)}] w15yeti={rt.WaveZombiePlan[15].Count(t => t == yetiType)} w15budget intro={rt.WaveSchedule.Points.Budgets[15].IntroZombieTypeIndex} spend={rt.WaveSchedule.Points.Budgets[15].SpendBudget}");
            var previewPlan = rt.StreetPreview!;
            var yetiEntry = previewPlan.Entries.Single(e => e.ActorId == "Z_20");
            var duckyEntry = previewPlan.Entries.Single(e => e.ActorId == "Z_11");
            // CutScene::PlaceStreetZombies 572-590: per-type clamp(min(c, max(1, floor(c*capacity/total))))
            // with no global fill-to-capacity step; 555-558 overwrites the pool Ducky counter to 1.
            // The sum therefore depends on the seed (default seed 19; seed 424243 = 18 at the same
            // capacity 18). R5-P1: assert the source formula against the actual entries, never a fixed 19.
            var previewFormulaSum = 0;
            var previewFormulaOk = true;
            foreach (var entry in previewPlan.Entries)
            {
                int expected;
                if (StreetPreviewRules.IsLargeStreetPreviewZombie(entry.TypeIndex))
                    expected = entry.CandidateCount > 0 ? 1 : 0;
                else if (StreetPreviewRules.IsStageHasPoolForcedPreview(entry.TypeIndex))
                    expected = 1;
                else
                    expected = entry.CandidateCount == 0 ? 0 : Math.Min(entry.CandidateCount,
                        Math.Max(1, entry.CandidateCount * previewPlan.Capacity / previewPlan.TotalCandidateCount));
                previewFormulaSum += expected;
                previewFormulaOk &= entry.Count == expected && entry.DerivedCount == expected;
            }
            var previewEntrySum = previewPlan.Entries.Sum(e => e.Count);
            Check("replay preview: Capacity18, Yeti x1 + Ducky x1; per-type source clamp sum == entries sum == Count (seed-dependent, not fixed 19); candidate includes Yeti; ActorIds matches entries",
                previewPlan.Capacity == 18 && yetiEntry.Count == 1 && duckyEntry.Count == 1 &&
                previewFormulaOk && previewFormulaSum == previewEntrySum && previewPlan.Count == previewEntrySum &&
                previewPlan.ActorIds.Count == previewEntrySum &&
                previewPlan.ActorIds.Count(id => id == "Z_20") == 1 && previewPlan.ActorIds.Count(id => id == "Z_11") == 1 &&
                previewPlan.CandidateTypeIndices.Contains(yetiType),
                $"preview={previewPlan.Count}/{previewPlan.Capacity} formulaSum={previewFormulaSum} entriesSum={previewEntrySum} totalCandidates={previewPlan.TotalCandidateCount} yeti={yetiEntry.Count} ducky={duckyEntry.Count} entries=[{string.Join(",", previewPlan.Entries.Select(e => e.ActorId + "x" + e.Count))}]");
            var previewYetis = AllActors(rt).Where(a => a.State.IsPreview && a.State.Definition.Id == "Z_20").ToList();
            var previewYeti = previewYetis.FirstOrDefault();
            Check("real preview Yeti actor bound as ZombieActor: 1 actor, 1350 HP, idle anim_idle on Zombie_yeti, visible, HasObject, state timer 1500..2000",
                previewYetis.Count == 1 && previewYeti is ZombieActor && previewYeti!.State.Health == 1350 &&
                previewYeti.State.HasObject && previewYeti.State.State == 0 &&
                previewYeti.State.StateTimer is >= 1500 and <= 2000 && previewYeti.State.Speed == 0.4f &&
                previewYeti.Sprite?.Body is { } pvBody && pvBody.CurrentAnimation?.Name == "anim_idle" &&
                pvBody.Definition?.Name == "Zombie_yeti" && previewYeti.Sprite.Visible && !previewYeti.State.AiEnabled,
                $"count={previewYetis.Count} actor={previewYeti?.GetType().Name} anim={previewYeti?.Sprite?.Body?.CurrentAnimation?.Name} def={previewYeti?.Sprite?.Body?.Definition?.Name} timer={previewYeti?.State.StateTimer}");
            await ShotLit(rt, "replay_intro_preview_yeti_t0");

            // Move the intro camera to the street side so the Yeti preview is on-screen in the screenshot.
            rt.SeekTo(6000);
            rt.SetStormyStateForTest(StormyNightState.Normal, 1_000_000);
            await Frames(2);
            var pvScreenX = previewYeti!.GetGlobalTransformWithCanvas().Origin.X;
            Check("replay intro after SeekTo6000: preview actors still bound, Z_20 real sprite visible and on-screen in this window (screenshot follows)",
                previewYetis.Count == 1 && previewYeti.Sprite is { Visible: true } && previewYeti.IsVisibleInTree() &&
                pvScreenX >= 0f && pvScreenX < visible.X,
                $"timeline={rt.TimelineTick} stageX={previewYeti.Position.X} screenX={pvScreenX:F1} visibleW={visible.X}");

            await ShotLit(rt, "replay_street_preview_yeti");

            // ---------- to battle using the normal timeline (no state shortcut) ----------
            var guard = 0;
            while (rt.Phase != LevelPhase.Battle && guard++ < 40000) rt.SeekTo(rt.TimelineTick + 1);
            Check("replay reaches Battle through timeline; BattleTick1 full transition UpdateBattle, wcd199/200, 30-wave WaveCount, schedule not reset",
                rt.Phase == LevelPhase.Battle && rt.BattleTick == 1 && rt.WaveCountdown == 199 && rt.WaveIndex == 0 &&
                rt.WaveCount == 30 && rt.TimelineTick == 10880,
                $"phase={rt.Phase} bt={rt.BattleTick} wcd={rt.WaveCountdown} waveCount={rt.WaveCount} timeline={rt.TimelineTick} guard={guard}");
            // Again clear the Stormy flash fill (StartBattle set Flash1/400 in the transition tick)
            // so the following real-window captures show the Yeti actors and yard.
            rt.SetStormyStateForTest(StormyNightState.Normal, 1_000_000);
            await Frames(2);

            // Jump directly to the already composed index-15 wave (WaveBudgetComposer ran at init on the shared RNG).
            SetFld(rt, "_waveIndex", 15);
            var spawnWave = typeof(LevelRuntime).GetMethod("SpawnWave", Flags)!;
            spawnWave.Invoke(rt, new object[] { 15 });
            var snapshots = ((IActorCombatBridge)rt.Bridge).SnapshotActors().ToArray();
            var yetiSnaps = snapshots.Where(s => s.ActorId == "Z_20" && s.IsZombie).ToArray();
            Check("SpawnWave(15) through LevelRuntime: exactly one Z_20 from the 30-wave composition; WaveIndex 16; Zombologist award recorded once (adventure level == data startingLevel)",
                yetiSnaps.Length == 1 && rt.WaveIndex == 16 && rt.ZombologistAwarded && rt.ZombologistAwardCount == 1 &&
                yetiSnaps[0].Health == 1350 && !rt.KilledYeti,
                $"yetiSnaps={yetiSnaps.Length} waveIndex={rt.WaveIndex} awarded={rt.ZombologistAwarded}/{rt.ZombologistAwardCount} hp={yetiSnaps.FirstOrDefault().Health}");
            var yetiHandle = yetiSnaps[0].Handle;
            var yetiNode = NodeFor(rt, yetiHandle);
            var yeti = yetiNode?.State ?? throw new Exception("Yeti actor state missing after SpawnWave(15)");
            // Isolate this Yeti's behaviour from the other wave-15 zombies (no other waves were spawned).
            foreach (var s in snapshots)
            {
                if (s.IsZombie && s.Handle != yetiHandle)
                    rt.Bridge.SetAiEnabled(new ActorSceneHandle(s.Handle, s.ActorId, s.X, s.Y, s.Row, true), false);
            }
            // sanity: disable also any live zombie created by the wave after snapshot enumeration.
            foreach (var s in ((IActorCombatBridge)rt.Bridge).SnapshotActors())
                if (s.IsZombie && s.Handle != yetiHandle)
                    rt.Bridge.SetAiEnabled(new ActorSceneHandle(s.Handle, s.ActorId, s.X, s.Y, s.Row, true), false);

            var walk = yeti.Definition.Walk!;
            Check("real wave-15 Yeti spawn state: health1350, state0, timer1500..2000, HasObject=true, Speed .4 (fixed), anim_walk, rate=0.4*(34/115.6)*47, rects unmirrored 36..78 / 20..70",
                yeti.Health == 1350 && yeti.State == 0 && yeti.StateTimer is >= 1500 and <= 2000 && yeti.HasObject &&
                !yeti.WalkReverse && yeti.Speed == 0.4f && yeti.WalkAnimation == "anim_walk" &&
                MathF.Abs(yeti.WalkRateFps - walk.AnimRateFps(0.4f, "anim_walk")) < 0.01f &&
                ZombieBodySpan.From(yeti) == new ZombieBodySpan(36f, 42f) &&
                ZombieAttackRules.GetWorldAttackSpan(yeti).Left == MathF.Truncate(yeti.X) + 20f,
                $"hp={yeti.Health} state={yeti.State} timer={yeti.StateTimer} speed={F(yeti.Speed)} rate={F(yeti.WalkRateFps)} exp={F(walk.AnimRateFps(0.4f, "anim_walk"))} body={ZombieBodySpan.From(yeti)}");
            await Frames(2);
            var startTimer = yeti.StateTimer;
            Check("real wave-15 Yeti visual: ZombieActor visible, body anim_walk on Zombie_yeti, manual seek (AutoAdvance=false), ground shadow shows",
                yetiNode is ZombieActor && yetiNode.Sprite is { Visible: true } && yetiNode.Sprite.Body is { } body0 &&
                body0.CurrentAnimation?.Name == "anim_walk" && body0.Definition?.Name == "Zombie_yeti" && !body0.AutoAdvance &&
                yeti.ShowsGroundShadow,
                $"node={yetiNode?.GetType().Name} anim={yetiNode?.Sprite?.Body?.CurrentAnimation?.Name} auto={yetiNode?.Sprite?.Body?.AutoAdvance} shadow={yeti.ShowsGroundShadow}");
            // Spawn X is 780..819: at 4:3 a Yeti at the right board edge is just off-screen. Walk
            // it into the visible field before the first clear screenshot.

            // ---------- UpdateYeti timer -> PHASE_YETI_RUNNING in the untouched Runtime.Step path ----------
            var x0 = yeti.X;
            rt.Step();
            Check("one live Step: mPhaseCounter decrements by 1 before walking; still NORMAL, walks LEFT (x decreases) at .4",
                yeti.State == 0 && yeti.StateTimer == startTimer - 1 && yeti.X < x0,
                $"state={yeti.State} timer={yeti.StateTimer} x {F(x0)}->{F(yeti.X)}");
            for (var walkIn = 0; walkIn < 700; walkIn++) rt.Step();
            Check("normal walk-in enters the visible 4:3/16:9 field (X<720, whole sprite inside 800px) still NORMAL with HasObject=true",
                yeti.State == 0 && yeti.X < 720f && yeti.HasObject && yeti.StateTimer == startTimer - 701,
                $"X={F(yeti.X)} state={yeti.State} timer={yeti.StateTimer}/{startTimer}");
            await ShotLit(rt, "replay_yeti_walk_in");
            var yetiBaseSpriteX = yetiNode!.Sprite!.Position.X;
            var yetiBaseScaleX = yetiNode.Sprite.Scale.X;
            while (yeti.StateTimer > 1) rt.Step();
            Check("after walking to timer=1: NORMAL, still HasObject (not yet running)",
                yeti.State == 0 && yeti.StateTimer == 1 && yeti.HasObject && yeti.X < 800f,
                $"state={yeti.State} timer={yeti.StateTimer} X={F(yeti.X)}");
            var xBeforeRun = yeti.X;
            rt.Step();
            Check("timer hits 0 -> UpdateYeti sets PHASE_YETI_RUNNING(91), HasObject=false, WalkReverse, Speed 0.8, same tick moves RIGHT; no RNG reroll needed",
                yeti.State == 91 && yeti.StateTimer == 0 && !yeti.HasObject && yeti.WalkReverse && yeti.Speed == 0.8f &&
                yeti.X > xBeforeRun && MathF.Abs(yeti.WalkRateFps - walk.AnimRateFps(0.8f, "anim_walk")) < 0.02f,
                $"state={yeti.State} timer={yeti.StateTimer} hasObject={yeti.HasObject} reverse={yeti.WalkReverse} speed={F(yeti.Speed)} x {F(xBeforeRun)}->{F(yeti.X)} rate={F(yeti.WalkRateFps)} exp={F(walk.AnimRateFps(0.8f, "anim_walk"))}");
            var runningSnap = ((IActorCombatBridge)rt.Bridge).SnapshotActors().Single(s => s.Handle == yetiHandle);
            Check("running Yeti snapshot mirrors body 42..84 and attack span 50..100 around mWidth120; live IsWalkingBackwards true; shadow selects backwards (+20) branch",
                runningSnap.BodyLeft == 42f && runningSnap.BodyWidth == 42f && ZombieAttackRules.IsWalkingBackwards(yeti) &&
                ZombieAttackRules.GetWorldAttackSpan(yeti).Left == MathF.Truncate(yeti.X) + 50f &&
                ZombieAttackRules.GetWorldAttackSpan(yeti).Right == MathF.Truncate(yeti.X) + 100f &&
                yeti.Definition.GroundShadowWorldX(yeti.X, true) == yeti.X + 20f &&
                yeti.Definition.GroundShadowWorldX(yeti.X, false) == yeti.X + 3f,
                $"body={runningSnap.BodyLeft}/{runningSnap.BodyWidth} atk={ZombieAttackRules.GetWorldAttackSpan(yeti)} X={F(yeti.X)}");
            var bridgeShadowItems = (IReadOnlyList<GroundShadowItem>)typeof(ActorSceneBridge)
                .GetMethod("BuildGroundShadowItems", Flags)!.Invoke(rt.Bridge, null)!;
            var runningShadow = bridgeShadowItems.FirstOrDefault(item => item.Kind == GroundShadowKind.Zombie &&
                item.Row == yeti.Row && MathF.Abs(item.X - (yeti.X + 20f)) < 0.05f &&
                MathF.Abs(item.Y - (yeti.Y + 92f)) < 0.05f);
            Check("real GroundShadowLayer item for running Yeti uses DrawShadow IsWalkingBackwards X branch: world (state.X+20, state.Y+92) instead of +3",
                runningShadow.Kind == GroundShadowKind.Zombie && runningShadow.Row == yeti.Row,
                $"item=({F(runningShadow.X)},{F(runningShadow.Y)}) expected=({F(yeti.X + 20f)},{F(yeti.Y + 92f)}) kind={runningShadow.Kind} items={bridgeShadowItems.Count}");
            await Frames(2);
            Check("R3-V3 running Yeti(91) full-body mirror: IsWalkingBackwards true, Sprite.Scale.X=-baseScale, origin shifted +90*baseScale",
                ZombieAttackRules.IsWalkingBackwards(yeti) && yetiNode!.Sprite!.Scale.X < 0f &&
                MathF.Abs(yetiNode.Sprite.Scale.X + MathF.Abs(yetiBaseScaleX)) < 0.01f &&
                MathF.Abs(yetiNode.Sprite.Position.X - (yetiBaseSpriteX + 90f * MathF.Abs(yetiBaseScaleX))) < 0.05f,
                $"backwards={ZombieAttackRules.IsWalkingBackwards(yeti)} scale {F(yetiBaseScaleX)}->{F(yetiNode.Sprite.Scale.X)} posX {F(yetiBaseSpriteX)}->{F(yetiNode.Sprite.Position.X)} expected={F(yetiBaseSpriteX + 90f * MathF.Abs(yetiBaseScaleX))}");
            Check("running Yeti still draws the same Zombie_yeti anim_walk clip on its real sprite after the phase switch",
                yetiNode!.Sprite!.Body!.CurrentAnimation?.Name == "anim_walk" && yetiNode.Sprite.Visible,
                $"anim={yetiNode.Sprite.Body.CurrentAnimation?.Name}");
            await ShotLit(rt, "replay_yeti_running_91");

            // ---------- eating through the mirrored attack rect (real plant + real TryGetPlantTarget) ----------
            var terrain = rt.Plan.Terrain;
            var plantX = MathF.Truncate(yeti.X) + 60f; // [plant+10,plant+70] overlaps mirrored [X+50,X+100] by 30; unmirrored [X+20,X+70] by 0.
            var plantY = (float)BoardGeometry.GridToPixelY(0, yeti.Row, terrain);
            var plantHandle = rt.Bridge.Spawn(new ActorSpawnRequest("P_04", plantX, plantY, yeti.Row, true, false,
                string.Empty, Array.Empty<string>()));
            var plantState = NodeFor(rt, plantHandle.Id)?.State;
            Check("probe plant P_04 (Wall-nut) spawned in front of running Yeti at X+60", plantState is not null && plantState.Health == 4000,
                $"plant={(plantState is null ? "null" : plantState.Definition.Id + ":" + plantState.Health)} x={F(plantX)} yetiX={F(yeti.X)}");
            var eatGuard = 0;
            while (yeti.Phase != ActorPhase.Attacking && eatGuard++ < 120) rt.Step();
            Check("running Yeti acquires the plant using the mirrored attack rect (unmirrored overlap 0, mirrored overlap 30) -> Phase Attacking; walker stops moving",
                yeti.Phase == ActorPhase.Attacking && plantState is not null && yeti.AttackCooldown >= 0,
                $"phase={yeti.Phase} guard={eatGuard} X={F(yeti.X)} plantX={F(plantX)}");
            var hpBeforeEat = plantState!.Health;
            var xAtEat = yeti.X;
            for (var i = 0; i < 24; i++) rt.Step();
            Check("running Yeti actually chews: P_04 health drops (4 per 4-tick cadence), Yeti stays in place; eat uses 20fps source rate (EatAnimationRateFps)",
                plantState.Health < hpBeforeEat && yeti.Phase == ActorPhase.Attacking &&
                MathF.Abs(yeti.X - xAtEat) < 0.01f && yeti.Definition.EatAnimationRateFps == 20f,
                $"plantHp {hpBeforeEat}->{plantState.Health} yetiX={F(yeti.X)}/{F(xAtEat)} eatRate={yeti.Definition.EatAnimationRateFps}");
            await ShotLit(rt, "replay_yeti_eating_plant");
            ((IActorCombatBridge)rt.Bridge).ApplyDamageToActor(plantHandle.Id, 999999, DamageKind.Normal);
            var resumeGuard = 0;
            while (yeti.Phase != ActorPhase.Walking && resumeGuard++ < 80) rt.Step();
            Check("after plant dies: StopEating -> StartWalkAnim, Yeti returns Walking with PHASE_YETI_RUNNING still .8 and continues right",
                yeti.Phase == ActorPhase.Walking && yeti.State == 91 && yeti.Speed == 0.8f && yeti.WalkReverse,
                $"phase={yeti.Phase} state={yeti.State} speed={F(yeti.Speed)} guard={resumeGuard}");

            // ---------- escape test: running Yeti that passes X>850 is DieNoLoot (no diamonds, no mKilledYeti) ----------
            var coinsBeforeEscape = rt.Coins.Count;
            var escHandle = rt.Bridge.Spawn(new ActorSpawnRequest("Z_20", 820f, (float)BoardGeometry.GridToPixelY(0, yeti.Row, terrain),
                yeti.Row, true, false, string.Empty, Array.Empty<string>()));
            var escState = NodeFor(rt, escHandle.Id)?.State ?? throw new Exception("escape Yeti state missing");
            escState.StateTimer = 1;
            var escGuard = 0;
            while (NodeFor(rt, escHandle.Id) is { } still && still.State.IsAlive && escGuard++ < 400) rt.Step();
            Check("CheckForBoardEdge: running Yeti (IsWalkingBackwards, HasObject=false) past X>850 is removed by DieNoLoot: no DeathStarted, no diamonds, mKilledYeti stays false",
                escGuard < 400 && NodeFor(rt, escHandle.Id) is null && !rt.KilledYeti &&
                rt.Coins.Count == coinsBeforeEscape && escState.Phase == ActorPhase.Dead && escState.ImmediateBodyRemoval,
                $"guard={escGuard} removed={NodeFor(rt, escHandle.Id) is null} coins {coinsBeforeEscape}->{rt.Coins.Count} killed={rt.KilledYeti} phase={escState.Phase}");

            // ---------- damage thresholds, diamonds, mKilledYeti, death 14fps/.68, removal ----------
            var diamondsBefore = rt.Coins.Count(c => c.Kind == CoinKind.Diamond);
            var cueBefore = rt.Audio.CueLog.Count;
            var dmg = (IActorCombatBridge)rt.Bridge;
            var aliveHit1 = dmg.ApplyDamageToActor(yetiHandle, 451, DamageKind.Normal);
            Check("health 1350-451=899 < 2/3 -> DropArm only: ArmDropped, not HeadDropped, no diamonds yet, KilledYeti false",
                !aliveHit1 && yeti.Health == 899 && yeti.ArmDropped && !yeti.HeadDropped &&
                rt.Coins.Count(c => c.Kind == CoinKind.Diamond) == diamondsBefore && !rt.KilledYeti,
                $"hp={yeti.Health} arm={yeti.ArmDropped} head={yeti.HeadDropped} diamonds={rt.Coins.Count(c => c.Kind == CoinKind.Diamond)} killed={rt.KilledYeti}");
            var aliveHit2 = dmg.ApplyDamageToActor(yetiHandle, 450, DamageKind.Normal);
            var newDiamonds = rt.Coins.Where(c => c.Kind == CoinKind.Diamond).Skip(diamondsBefore).ToList();
            var expCenterX = (int)MathF.Truncate(yeti.X) + 42 + (int)42 / 2; // running: mirrored body left 42, width 42
            var expCenterY = (int)yeti.Y + 115 / 4;
            Check("health 449 < 1/3 -> DropHead: kills-yeti flag + DropLoot(Yeti branch) -> exactly 4 COIN_DIAMOND at center-20/-30/-40/-50 minus CoinInitialize(-15,-15); FOLEY_SPAWN_SUN cue; still alive",
                !aliveHit2 && yeti.Health == 449 && yeti.HeadDropped && rt.KilledYeti &&
                newDiamonds.Count == 4 && newDiamonds.All(c => c.Value == CoinRules.DiamondValue) &&
                newDiamonds.Select(c => c.X).SequenceEqual(new float[] { expCenterX - 35, expCenterX - 45, expCenterX - 55, expCenterX - 65 }) &&
                newDiamonds.All(c => MathF.Abs(c.Y - (expCenterY - 15)) < 0.01f) &&
                rt.Audio.CueLog.Skip(cueBefore).Contains("spawn_sun"),
                $"hp={yeti.Health} head={yeti.HeadDropped} killed={rt.KilledYeti} n={newDiamonds.Count} xs=[{string.Join(",", newDiamonds.Select(c => F(c.X)))}] expX={expCenterX - 35}..-65 y={F(newDiamonds.FirstOrDefault().Y)} expY={expCenterY - 15} cues={string.Join(",", rt.Audio.CueLog.Skip(cueBefore))}");
            await ShotLit(rt, "replay_yeti_damaged_head_diamonds");

            var coinsAfterHeadDrop = rt.Coins.Count;
            var died = dmg.ApplyDamageToActor(yetiHandle, 10000, DamageKind.Normal);
            Check("lethal hit: death starts with anim_death, fixed 14fps (27 frames ->193 ticks), no extra diamonds/mKilledYeti change (sticky one DropLoot)",
                died && yeti.Health == 0 && yeti.DeathStarted && yeti.DeathAnimation == "anim_death" && yeti.DeathRateFps == 14f &&
                yeti.DeathAnimationTicks == 193 && rt.Coins.Count == coinsAfterHeadDrop && rt.KilledYeti,
                $"died={died} hp={yeti.Health} anim={yeti.DeathAnimation} rate={F(yeti.DeathRateFps)} ticks={yeti.DeathAnimationTicks} coins={rt.Coins.Count} killed={rt.KilledYeti}");
            var fallGuard = 0;
            var fallCueBefore = rt.Audio.CueLog.Count(c => c == "zombie_falling");
            while (!yeti.FallingSoundTriggered && fallGuard++ < 200) rt.Step();
            Check("death timeline crosses Yeti fall time 0.68 -> zombie_falling cue (real Step/UpdateDeath), FallingSoundTriggered",
                yeti.FallingSoundTriggered && fallGuard > 0 && rt.Audio.CueLog.Count(c => c == "zombie_falling") == fallCueBefore + 1,
                $"fallGuard={fallGuard} triggered={yeti.FallingSoundTriggered} fallCues={rt.Audio.CueLog.Count(c => c == "zombie_falling")}");
            await ShotLit(rt, "replay_yeti_death_anim");
            var removeGuard = 0;
            while (NodeFor(rt, yetiHandle) is not null && removeGuard++ < 500) rt.Step();
            Check("after anim_death hold + 100-tick corpse fade the real Yeti actor is removed; WaveCount stays 30 and diamonds count unchanged",
                NodeFor(rt, yetiHandle) is null && yeti.RemoveRequested && rt.WaveCount == 30 &&
                rt.Coins.Count(c => c.Kind == CoinKind.Diamond) == 4,
                $"removeGuard={removeGuard} removed={NodeFor(rt, yetiHandle) is null} diamonds={rt.Coins.Count(c => c.Kind == CoinKind.Diamond)} waves={rt.WaveCount}");

            // ---------- R3-02/R3-V3: mind-controlled running Yeti stays rightward and mirrored ----------
            var mcHandle = rt.Bridge.Spawn(new ActorSpawnRequest("Z_20", 300f, (float)BoardGeometry.GridToPixelY(0, yeti.Row, terrain), yeti.Row, true, false, string.Empty, Array.Empty<string>()));
            var mcNode = NodeFor(rt, mcHandle.Id);
            var mcState = mcNode?.State;
            if (mcNode?.Sprite is null || mcState is null)
            {
                Check("R3-02 mind-controlled running Yeti node", false, "spawn/visual missing");
            }
            else
            {
                await Frames(2);
                var mcBaseSpriteX = mcNode.Sprite.Position.X;
                var mcBaseScaleX = mcNode.Sprite.Scale.X;
                mcState.StateTimer = 1;
                var mcPreX = mcState.X;
                rt.Step();
                var mcIsRunning = mcState.State == 91 && !mcState.HasObject && mcState.X > mcPreX;
                var mcCtl = ActorSimulation.StartMindControlled(mcState, (IActorHost)rt.Bridge);
                var mcX = mcState.X;
                for (var i = 0; i < 5; i++) rt.Step();
                Check("R3-02 real window: mind-controlled running Yeti(91) stays 91 and keeps moving RIGHT (IsWalkingBackwards OR, not WalkReverse XOR MC); still mirrored +90",
                    mcIsRunning && mcCtl && mcState.State == 91 && mcState.MindControlled && mcState.X > mcX &&
                    ZombieAttackRules.IsWalkingBackwards(mcState) && mcNode.Sprite.Scale.X < 0f &&
                    MathF.Abs(mcNode.Sprite.Scale.X + MathF.Abs(mcBaseScaleX)) < 0.01f &&
                    MathF.Abs(mcNode.Sprite.Position.X - (mcBaseSpriteX + 90f * MathF.Abs(mcBaseScaleX))) < 0.05f,
                    $"running={mcIsRunning} ctl={mcCtl} state={mcState.State} mc={mcState.MindControlled} x {F(mcX)}->{F(mcState.X)} scale={F(mcNode.Sprite.Scale.X)} posX={F(mcNode.Sprite.Position.X)} expectedPosX={F(mcBaseSpriteX + 90f * MathF.Abs(mcBaseScaleX))}");
                rt.Bridge.Remove(mcHandle);
                await Frames(2);
            }


            // ================= R3-D1: one-shot mSawYeti restart carry =================
            // Source: LawnApp::FinishRestartConfirmDialog 1000-1008 / NewOptionsDialog 374-381
            // set mSawYeti = mBoard->mKilledYeti on restart; Board::InitZombieWaves 1222 calls
            // PickZombieWaves BEFORE 1227 clears mSawYeti, and 728-733 places the index15 Yeti
            // only when !mSawYeti. The current board has KilledYeti=true (head threshold drop).
            Check("R3-D1 precondition: current replay board KilledYeti=true (Yeti DropLoot happened), index15 composed Yeti=1, 30 waves",
                rt.KilledYeti && rt.WaveCount == 30 && rt.WaveZombiePlan[15].Count(t => t == yetiType) == 1,
                $"killedYeti={rt.KilledYeti} waves={rt.WaveCount} w15yeti={rt.WaveZombiePlan[15].Count(t => t == yetiType)}");
            var carriedLevelId = scene.QueueRestartCarryForNextBoard();
            Check("QueueRestartCarryForNextBoard (the entry RestartLevel calls) reads KilledYeti=true and queues level 4-10 for the next LevelScene",
                carriedLevelId == "4-10", $"queuedLevel={carriedLevelId}");
            scene.QueueFree(); await Frames(3); scene = null;

            scene = await BootScene("r160_restart_suppressed_" + _tag, 40, true);
            var rtSupp = RuntimeOf(scene);
            var suppressedYetiWaves = Enumerable.Range(0, rtSupp.WaveZombiePlan.Count)
                .Where(i => rtSupp.WaveZombiePlan[i].Contains(yetiType)).ToArray();
            Check("R3-D1 restart-carried board: still 30 replay waves, SawYetiBeforePick=true, YetiReplaySuppressed=true, index15 YETI absent from schedule+composition, KilledYeti=false",
                rtSupp.WaveCount == 30 && rtSupp.WaveSchedule.WaveCount == 30 && rtSupp.SawYetiBeforePick &&
                rtSupp.YetiReplaySuppressed && !rtSupp.KilledYeti && !rtSupp.ZombologistAwarded &&
                rtSupp.WaveSchedule.Points!.IntroducedZombieTypeIndex == -1 && !rtSupp.WaveSchedule.Points.AddIntroducedAtHalf &&
                rtSupp.WaveSchedule.Points.Budgets[15].IntroZombieTypeIndex == -1 &&
                rtSupp.WaveSchedule.Points.Budgets[15].SpendBudget == 21 &&
                suppressedYetiWaves.Length == 0 && rtSupp.WaveZombiePlan[15].Count(t => t == yetiType) == 0,
                $"waves={rtSupp.WaveCount} saw={rtSupp.SawYetiBeforePick} suppressed={rtSupp.YetiReplaySuppressed} introduced={rtSupp.WaveSchedule.Points.IntroducedZombieTypeIndex} w15spend={rtSupp.WaveSchedule.Points.Budgets[15].SpendBudget} yetiWaves=[{string.Join(",", suppressedYetiWaves)}] killed={rtSupp.KilledYeti}");
            var suppPreview = rtSupp.StreetPreview!;
            Check("R3-D1 restart-carried preview comes from the same suppressed wave table: Capacity18, Z_20 entry/candidate/actor 0, Ducky still 1",
                suppPreview.Capacity == 18 && suppPreview.Entries.Single(e => e.ActorId == "Z_20").Count == 0 &&
                !suppPreview.CandidateTypeIndices.Contains(yetiType) && suppPreview.ActorIds.All(id => id != "Z_20") &&
                suppPreview.Entries.Single(e => e.ActorId == "Z_11").Count == 1 &&
                AllActors(rtSupp).All(a => a.State.Definition.Id != "Z_20"),
                $"previewCount={suppPreview.Count}/{suppPreview.Capacity} entries=[{string.Join(",", suppPreview.Entries.Select(e => e.ActorId + "x" + e.Count))}] actorZ20={AllActors(rtSupp).Count(a => a.State.Definition.Id == "Z_20")}");
            rtSupp.SeekTo(6000);
            rtSupp.SetStormyStateForTest(StormyNightState.Normal, 1_000_000);
            await Frames(2);
            await ShotLit(rtSupp, "restart_suppressed_street_preview_no_yeti");

            // One-shot: this board killed no Yeti (none exists), so another restart must carry false
            // and the post-InitZombieWaves reset (Board.cpp 1227) leaves the next board with Yeti again.
            var recoveredLevelId = scene.QueueRestartCarryForNextBoard();
            Check("R3-D1 carry is one-shot: suppressed board has KilledYeti=false; its restart queues 4-10 again with false",
                recoveredLevelId == "4-10" && !rtSupp.KilledYeti && !rtSupp.ZombologistAwarded,
                $"level={recoveredLevelId} killed={rtSupp.KilledYeti} awarded={rtSupp.ZombologistAwarded}");
            scene.QueueFree(); await Frames(3); scene = null;

            scene = await BootScene("r160_restart_recovered_" + _tag, 40, true);
            var rtRecover = RuntimeOf(scene);
            var recoverYetiWaves = Enumerable.Range(0, rtRecover.WaveZombiePlan.Count)
                .Where(i => rtRecover.WaveZombiePlan[i].Contains(yetiType)).ToArray();
            var recoverPreview = rtRecover.StreetPreview!;
            Check("R3-D1 next board after the one-shot (KilledYeti=false carry): SawYetiBeforePick=false, not suppressed, index15 Yeti=1 and preview Z_20x1 again",
                rtRecover.WaveCount == 30 && !rtRecover.SawYetiBeforePick && !rtRecover.YetiReplaySuppressed &&
                recoverYetiWaves.SequenceEqual(new[] { 15 }) && rtRecover.WaveZombiePlan[15].Count(t => t == yetiType) == 1 &&
                recoverPreview.Capacity == 18 && recoverPreview.Entries.Single(e => e.ActorId == "Z_20").Count == 1 &&
                recoverPreview.ActorIds.Count(id => id == "Z_20") == 1 &&
                recoverPreview.Entries.Single(e => e.ActorId == "Z_11").Count == 1,
                $"waves={rtRecover.WaveCount} saw={rtRecover.SawYetiBeforePick} suppressed={rtRecover.YetiReplaySuppressed} yetiWaves=[{string.Join(",", recoverYetiWaves)}] z20={recoverPreview.Entries.Single(e => e.ActorId == "Z_20").Count} preview={recoverPreview.Count}/{recoverPreview.Capacity}");

            GD.Print($"R160 DONE wide={_wide} seed={_seed} out={_outDir}");
            scene.QueueFree(); await Frames(3); scene = null;
        }
        catch (Exception ex)
        {
            Check("probe no exception", false, ex.ToString());
        }
        finally
        {
            try { if (scene != null) scene.QueueFree(); GetTree().Paused = false; } catch { }
            GD.Print($"R160 YETI REPLAY SUMMARY tag={_tag} pass={_passed} fail={_failed} seed={_seed} wide={_wide}");
            await Frames(2);
            GetTree().Quit(_failed == 0 ? 0 : 1);
        }
    }
}
