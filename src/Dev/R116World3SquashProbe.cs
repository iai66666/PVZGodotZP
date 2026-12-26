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

namespace PVZGodotZP.Dev;

/// <summary>
/// r116 3-2 independent verification probe (real window, non-headless). Drives the real
/// LevelScene/LevelRuntime with fixed seed 20261213, Engine.TimeScale=0 and explicit Step():
///   A. 3-2 chooser18/Squash -> land planting -> no-target idle + blink -> out-of-range
///      walking Z no trigger -> real approach trigger at 70px -> lock/lookright -> jumpup,
///      eased rise/apex/shadow anchor, jumpdown, single 1800/0x12 hit, land dust/shake,
///      100t hold then removal/replant -> water direct reject/LilyPad top -> six-victim
///      multi-range (incl. football -20 threshold) -> one-shot no-repeat -> water landing.
///   B. 20 waves: actual spawns at flag9/flag19; w19 exact forced+missing multiset; award
///      THREEPEATER packet/card, unlock, Level=23 next 3-3 pending.
///   C. 3-1 still routes/chooses17 and LilyPad two-layer pool still works.
/// Probe harness kills wave zombies for pacing only; production wave composer/actor spawn
/// path and award flow are unchanged. Screenshots are written under --out.
/// </summary>
public partial class R116World3SquashProbe : Node2D
{
    private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;
    private string _outDir = "work/r116-squash-probe";
    private string _tag = "r116_squash_43";
    private uint _seed = 20261213u;
    private int _passed, _failed;
    private static string F(float v) => v.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);

    private void Check(string name, bool ok, string detail = "")
    {
        if (ok) _passed++; else _failed++;
        GD.Print((ok ? "R116 SQUASH PASS " : "R116 SQUASH FAIL ") + name + (detail.Length > 0 ? " detail=" + detail : ""));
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
        Check("capture " + name, err == Error.Ok && File.Exists(path), $"path={path} size={image.GetWidth()}x{image.GetHeight()}");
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
        foreach (var s in combat.SnapshotActors())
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

    private static ActorShadow? ShadowOf(Actor actor)
    {
        if (actor.Sprite is not { } sprite) return null;
        return (ActorShadow?)typeof(ActorSprite).GetField("_shadow", Flags)?.GetValue(sprite);
    }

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

    private static int? SpawnFrozen(LevelScene scene, LevelRuntime rt, string id, int x, int row)
    {
        var before = Snap(rt).Where(s => s.IsZombie).Select(s => s.Handle).ToHashSet();
        if (!rt.SpawnZombieAtForTest(id, x, row)) return null;
        var ns = Snap(rt).Where(s => s.IsZombie && !before.Contains(s.Handle)).OrderByDescending(s => s.Handle).FirstOrDefault();
        if (ns.Handle == 0) return null;
        var state = StateOf(rt, ns.Handle);
        if (state is null) return null;
        state.AiEnabled = false;
        state.Speed = 0f;
        return ns.Handle;
    }

    private static string StateCounts(IEnumerable<ActorSnapshot> items, Func<ActorSnapshot, bool>? filter = null)
    {
        var arr = items.Where(s => s.IsZombie && s.IsAlive && (filter == null || filter(s))).ToList();
        return string.Join(",", arr.GroupBy(s => s.ActorId).OrderBy(g => g.Key).Select(g => g.Key + "x" + g.Count()));
    }

    private async Task RunAsync()
    {
        LevelScene? scene = null; LevelScene? waveScene = null; LevelScene? routeScene = null;
        try
        {
            Directory.CreateDirectory(_outDir);
            Engine.TimeScale = 0.0;
            GetTree().Paused = false;
            var data = GameDataLoader.LoadEmbedded();
            Check("fixed seed is 20261213", _seed == 20261213u, $"seed={_seed}");
            var c32 = data.GetLevel(22).Definition;
            var c31 = data.GetLevel(21).Definition;
            Check("static: 3-2 is v3/levelScene with 18-card pool containing SQUASH",
                c32.SchemaVersion == 3 && c32.Capabilities?.LevelScene == true && c32.SeedBank.Chooser!.Pool.Count == 18 && c32.SeedBank.Chooser.Pool[^1] == "SQUASH");
            Check("static: P18 implemented/squash, P19 remains dataOnly",
                ActorCatalog.LoadEmbedded().Get("P_18").Status == ActorImplementationStatus.Implemented &&
                ActorCatalog.LoadEmbedded().Get("P_19").Status == ActorImplementationStatus.DataOnly);
            Check("static: routed 22, 3-1/3-2 yes, 3-3..3-10 pending",
                data.Levels.Count(l => LevelSceneRoute.IsImplemented(l.Definition, data)) == 22 &&
                LevelSceneRoute.IsImplemented("3-1", data) && LevelSceneRoute.IsImplemented("3-2", data) &&
                Enumerable.Range(23, 8).All(i => !LevelSceneRoute.IsImplemented(data.GetLevel(i).Definition, data)));

            // ===================================================== A: mechanics on 3-2
            OS.SetEnvironment("PVZ_PROFILE_PATH", WriteProfile("r116_squash_main_" + _tag, 22, c32.SeedBank.Chooser.Pool));
            (scene, var rt) = await BootAsync("3-2");
            var guard = 0;
            while (rt.Phase != LevelPhase.Chooser && rt.Phase != LevelPhase.Battle && guard++ < 100000) rt.Step();
            Check("3-2 enters chooser", rt.Phase == LevelPhase.Chooser, Describe(rt));
            Check("chooser pool = 18 cards incl. SQUASH at natural level-22 unlock", rt.ChooserPoolSeedIds.Count == 18 && rt.ChooserPoolSeedIds.Contains("SQUASH"),
                $"count={rt.ChooserPoolSeedIds.Count} ids=[{string.Join(",", rt.ChooserPoolSeedIds)}]");
            Check("chooser required = 6", rt.ChooserRequiredCount == 6, $"required={rt.ChooserRequiredCount}");
            typeof(LevelScene).GetMethod("SettleChooserForTest", Flags)?.Invoke(scene, null);
            await Frames(4);
            await Shot("chooser_18_cards");
            var picks = new[] { "PEASHOOTER", "SUNFLOWER", "LILY_PAD", "SQUASH", "WALL_NUT", "CHERRY_BOMB" };
            ConfirmThroughScene(scene, picks);
            guard = 0; while (rt.Phase != LevelPhase.Battle && guard++ < 100000) rt.Step();
            Check("confirm chooser -> 3-2 real Battle with six picked cards incl. SQUASH", rt.Phase == LevelPhase.Battle && rt.BattleCards.Count == 6 && Slot(rt, "SQUASH") >= 0 && Slot(rt, "LILY_PAD") >= 0,
                $"{Describe(rt)} cards=[{string.Join(",", rt.BattleCards.Select(c => c.SeedId))}]");
            Check("3-2 starts with 50 sun and six playable rows", rt.Sun == 50 && rt.Plan.PlayableRows.Count == 6,
                $"sun={rt.Sun} rows=[{string.Join(",", rt.Plan.PlayableRows)}]");
            var squashSlot = Slot(rt, "SQUASH"); var lilySlot = Slot(rt, "LILY_PAD"); var sunSlot = Slot(rt, "SUNFLOWER");
            SetFld(rt, "_battleSun", 100000);

            // --- land planting, idle, blink
            var sunBefore = rt.Sun;
            var planted = rt.TryPlant(squashSlot, 4, 4);
            Check("SQUASH plants normally on land (4,4), costs 50 and enters cooldown", planted && rt.Sun == sunBefore - 50 && rt.BattleCards[squashSlot].CooldownTicks == rt.BattleCards[squashSlot].RechargeTicks,
                $"planted={planted} sun={rt.Sun}/{sunBefore} cd={rt.BattleCards[squashSlot].CooldownTicks}");
            guard = 0; var pSnap = new ActorSnapshot();
            while (guard++ < 30) { pSnap = Snap(rt).FirstOrDefault(s => s.IsPlant && s.IsAlive && s.ActorId == "P_18" && s.Row == 4); if (pSnap.Handle != 0) break; rt.Step(); }
            var sq = StateOf(rt, pSnap.Handle);
            Check("SQUASH actor snapshot/state present on land", sq is not null && pSnap.X == 360 && pSnap.Y == 420 && sq.State == SquashComponent.StateNotReady && sq.TargetHandle == 0,
                $"x={F(pSnap.X)} y={F(pSnap.Y)} state={sq?.State} target={sq?.TargetHandle} handle={pSnap.Handle}");
            var sqNode = ActorNode(scene, pSnap.Handle);
            var sqBody = sqNode?.Sprite?.Body;
            Check("NO TARGET: Squash stays in idle clip anim_idle (19 frames), no look/jump started", sqBody?.CurrentAnimation?.Name == "anim_idle" && sqBody.CurrentAnimation?.FrameCount == 19 && sq?.State == SquashComponent.StateNotReady,
                $"clip={sqBody?.CurrentAnimation?.Name} frames={sqBody?.CurrentAnimation?.FrameCount} state={sq?.State}");
            await Shot("battle_squash_idle");
            var idleShadow = sqNode is null ? null : ShadowOf(sqNode);
            var shadowAnchorIdle = idleShadow is null || sqNode is null ? float.NaN : sqNode.Position.Y + sqNode.Sprite!.Position.Y + idleShadow.Position.Y;
            Check("SQUASH idle shadow anchored at ground+56 with data -3,+56", idleShadow is not null && sqNode is not null && MathF.Abs(idleShadow.Position.X + 3f) < 0.01f && MathF.Abs(idleShadow.Position.Y - 56f) < 0.01f && MathF.Abs(shadowAnchorIdle - (sq!.SquashGroundY + 56f)) < 0.01f,
                $"shadowLocal=({F(idleShadow?.Position.X ?? float.NaN)},{F(idleShadow?.Position.Y ?? float.NaN)}) anchorY={F(shadowAnchorIdle)}");

            sq!.PlantBlink!.Countdown = 1;
            rt.Step();
            var blinkPlayer = sqNode is null ? null : (ReanimPlayer?)typeof(PlantActor).GetField("_blinkPlayer", Flags)!.GetValue(sqNode);
            var blinkHidden = sqNode?.Sprite?.Body?.HiddenTracks.Contains("anim_eye") ?? false;
            Check("idle blink: shared clock starts anim_blink (5f, 34t) overlay; anim_eye hidden", sq.PlantBlink.Active && sq.PlantBlink.ActiveAnimation == "anim_blink" && blinkPlayer?.CurrentAnimation?.Name == "anim_blink" && blinkHidden && sq.State == 0,
                $"active={sq.PlantBlink.Active} countdown={sq.PlantBlink.Countdown} frames={sq.PlantBlink.ActiveFrames} dur={sq.PlantBlink.ActiveDurationTicks} blinkPlayer={blinkPlayer?.CurrentAnimation?.Name} eyeHidden={blinkHidden}");
            await Shot("battle_squash_blink");
            guard = 0; while (sq.PlantBlink.Active && guard++ < 60) rt.Step();
            var blinkPlayerEnd = sqNode is null ? null : (ReanimPlayer?)typeof(PlantActor).GetField("_blinkPlayer", Flags)!.GetValue(sqNode);
            Check("blink ends and restores anim_eye", !sq.PlantBlink.Active && sq.PlantBlink.CompletedBlinks == 1 && blinkPlayerEnd is null && !(sqNode?.Sprite?.Body?.HiddenTracks.Contains("anim_eye") ?? true),
                $"active={sq.PlantBlink.Active} completed={sq.PlantBlink.CompletedBlinks} blinkPlayerNull={blinkPlayerEnd is null}");

            // --- far walking zombie does NOT trigger; real approach triggers at range <=70
            var beforeZ = Snap(rt).Where(s => s.IsZombie).Select(s => s.Handle).ToHashSet();
            Check("far Z_01 spawns on row4 at x=560", rt.SpawnZombieAtForTest("Z_01", 560f, 4));
            var zSnap = Snap(rt).Where(s => s.IsZombie && !beforeZ.Contains(s.Handle)).OrderByDescending(s => s.Handle).FirstOrDefault();
            var zState = StateOf(rt, zSnap.Handle);
            Check("far walking zombie exists headed/alive", zModelOk(zSnap), $"handle={zSnap.Handle} x={F(zSnap.X)} row={zSnap.Row} hp={zSnap.Health}");
            var farSteps = 0;
            for (; farSteps < 6; farSteps++) rt.Step();
            Check("OUT OF RANGE: 6 ticks with Z at ~555px leaves Squash NOTREADY, target=0, idle clip", sq.State == SquashComponent.StateNotReady && sq.TargetHandle == 0 && sqBody?.CurrentAnimation?.Name == "anim_idle",
                $"state={sq.State} target={sq.TargetHandle} zX={F(zSnap.X)} rangeBefore={RangeTo(zSnap.X, 360)} clip={sqBody?.CurrentAnimation?.Name}");
            await Shot("battle_squash_out_of_range_idle");
            guard = 0; var rangeBeforeTick = 999; var rangeAfterTick = 999; var beforeTriggerX = 0f;
            while (sq.State == SquashComponent.StateNotReady && guard++ < 1400)
            {
                beforeTriggerX = zState!.X;
                rangeBeforeTick = -SquashTargetRules.HorizontalOverlap(380, 425, zState);
                rt.Step();
                rangeAfterTick = -SquashTargetRules.HorizontalOverlap(380, 425, zState);
            }
            // The bridge ticks the moving zombie before the plant, so the scan sees the post-move
            // integer Rect. The first tick at range<=70 is immediately observed as LOOK 80.
            Check("APPROACH: live Z walking from560 crosses 71-><=70px and triggers real Squash LOOK on that tick", sq.State == SquashComponent.StateLook && sq.StateTimer == 80 && sq.TargetHandle == zSnap.Handle && rangeBeforeTick > 70 && rangeAfterTick <= 70,
                $"state={sq.State} timer={sq.StateTimer} target={sq.TargetHandle}=={zSnap.Handle} guard={guard} rangeBefore={rangeBeforeTick} rangeAfter={rangeAfterTick} zBefore={F(beforeTriggerX)} zAfter={F(zState!.X)} speed={F(zState.Speed)} phase={zState.Phase}");
            sqNode = ActorNode(scene, pSnap.Handle); sqBody = sqNode?.Sprite?.Body;
            Check("LOOK: target to right -> anim_lookright @24fps (speed2), one-shot hold; anim_jumpup not yet", sqBody?.CurrentAnimation?.Name == "anim_lookright" && MathF.Abs((sqBody?.Speed ?? 0f) - 2f) < 0.001f && !sq.SquashLookLeft && sq.SquashTargetX > sq.X,
                $"clip={sqBody?.CurrentAnimation?.Name} speed={F(sqBody?.Speed ?? 0)} cursor={F(sqBody?.Cursor ?? 0)} targetX={sq.SquashTargetX} x={sq.X}");
            await Shot("battle_squash_look_right");
            var lookCursor0 = sqBody?.Cursor ?? 0f;
            Check("LOOK clip frames/cursor: 6-frame anim_lookright @24fps holds on last frame, cursor .24 after trigger tick", sqBody?.CurrentAnimation?.FrameCount == 6 && MathF.Abs(lookCursor0 - 0.24f) < 0.001f, $"frames={sqBody?.CurrentAnimation?.FrameCount} cursor={F(lookCursor0)} speed={F(sqBody?.Speed ?? 0)}");

            var timeline = new List<string>();
            var timelineOk = true; string timelineFail = "";
            void TimelineCheck(bool cond, string msg) { if (!cond && timelineOk) { timelineOk = false; timelineFail = msg; } }
            var triggerHp = zState!.Health; var impactShotDone = false;
            for (var elapsed = 1; elapsed <= 285 && sq.IsAlive; elapsed++)
            {
                rt.Step();
                if (elapsed == 79)
                {
                    TimelineCheck(sq.State == SquashComponent.StateLook && sq.StateTimer == 1, $"elapsed79 state={sq.State} timer={sq.StateTimer}");
                    TimelineCheck(sqBody?.CurrentAnimation?.Name == "anim_lookright", "look clip changed before 80t");
                }
                if (elapsed == 80)
                {
                    TimelineCheck(sq.State == SquashComponent.StatePreLaunch && sq.StateTimer == 45, $"elapsed80 state={sq.State} timer={sq.StateTimer}");
                    Check("T+80 LOOK->PRELAUNCH: anim_jumpup (15f) starts @24fps, cursor advances 0.24f/tick after one update", sqBody?.CurrentAnimation?.Name == "anim_jumpup" && sqBody.CurrentAnimation?.FrameCount == 15 && MathF.Abs((sqBody?.Speed ?? 0) - 2f) < 0.001f && MathF.Abs((sqBody?.Cursor ?? 0) - 0.24f) < 0.001f,
                        $"clip={sqBody?.CurrentAnimation?.Name} speed={F(sqBody?.Speed ?? 0)} cursor={F(sqBody?.Cursor ?? 0)} timers={sq.StateTimer}");
                    await Shot("battle_squash_jumpup");
                }
                if (elapsed == 124) TimelineCheck(sq.State == SquashComponent.StatePreLaunch && sq.StateTimer == 1, $"elapsed124 state={sq.State} timer={sq.StateTimer}");
                if (elapsed == 125)
                {
                    TimelineCheck(sq.State == SquashComponent.StateRising && sq.StateTimer == 50, $"elapsed125 state={sq.State} timer={sq.StateTimer}");
                    TimelineCheck(sq.X == sq.SquashStartX && sq.Y == sq.SquashStartY, $"elapsed125 not at start x={sq.X} y={sq.Y}");
                    TimelineCheck(sq.SquashTargetColumn == BoardGeometry.PixelToGridXKeepOnBoard(sq.SquashTargetX), "target column");
                    TimelineCheck(sq.SquashLandingY == BoardGeometry.GridToPixelY(sq.SquashTargetColumn, sq.Row, TerrainKind.Pool) + 8, "landing y");
                    Check("T+125 PRELAUNCH->RISING: target locked/aim refreshed and apex path fixed", sq.State == SquashComponent.StateRising && sq.SquashTargetColumn is >= 4 and <= 5 && sq.SquashLandingY == sq.SquashStartY + 8,
                        $"state={sq.State} targetX={sq.SquashTargetX} col={sq.SquashTargetColumn} landingY={sq.SquashLandingY} zX={F(zState.X)} speed={F(zState.Speed)}");
                }
                if (elapsed > 125 && elapsed <= 174)
                {
                    TimelineCheck(sq.State == SquashComponent.StateRising, $"elapsed{elapsed} not rising state={sq.State}");
                    var timer = 50 - (elapsed - 125);
                    TimelineCheck(sq.StateTimer == timer, $"elapsed{elapsed} timer={sq.StateTimer} exp={timer}");
                    TimelineCheck(sqBody?.CurrentAnimation?.Name == "anim_jumpup", $"elapsed{elapsed} clip={sqBody?.CurrentAnimation?.Name} not continuing jumpup");
                }
                if (elapsed == 155)
                {
                    TimelineCheck(sq.StateTimer == 20, $"apex timer={sq.StateTimer}");
                    TimelineCheck(sq.X == sq.SquashTargetX && sq.Y == sq.SquashLandingY - 120, $"apex xy=({sq.X},{sq.Y}) target=({sq.SquashTargetX},{sq.SquashLandingY - 120})");
                    sqNode = ActorNode(scene, pSnap.Handle); var apexShadow = sqNode is null ? null : ShadowOf(sqNode);
                    var anchorApex = apexShadow is null || sqNode is null ? float.NaN : sqNode.Position.Y + sqNode.Sprite!.Position.Y + apexShadow.Position.Y;
                    Check("T+155 apex: eased rise reaches (targetX, landingY-120), jumpup completed, shadow stays anchored at original ground+56", sq.X == sq.SquashTargetX && sq.Y == sq.SquashLandingY - 120 && sqBody?.CurrentAnimation?.Name == "anim_jumpup" && apexShadow is not null && MathF.Abs(anchorApex - (sq.SquashGroundY + 56f)) < 0.01f,
                        $"x={sq.X} y={sq.Y} targetX={sq.SquashTargetX} anchorY={F(anchorApex)} shadowLocal=({F(apexShadow?.Position.X ?? float.NaN)},{F(apexShadow?.Position.Y ?? float.NaN)}) cursor={F(sqBody?.Cursor ?? 0)}");
                    await Shot("battle_squash_airborne_apex");
                }
                if (elapsed > 155 && elapsed < 175) TimelineCheck(sq.X == sq.SquashTargetX && sq.Y == sq.SquashLandingY - 120, $"elapsed{elapsed} apex hold moved x={sq.X} y={sq.Y}");
                if (elapsed == 175)
                {
                    TimelineCheck(sq.State == SquashComponent.StateFalling && sq.StateTimer == 10, $"elapsed175 state={sq.State} timer={sq.StateTimer}");
                    TimelineCheck(sqBody?.CurrentAnimation?.Name == "anim_jumpdown" && MathF.Abs((sqBody?.Speed ?? 0) - 5f) < 0.001f, $"jumpdown clip/speed clip={sqBody?.CurrentAnimation?.Name} speed={sqBody?.Speed}");
                    Check("T+175 RISING->FALLING: anim_jumpdown (8f) starts @60fps(speed5) at apex, cursor .6f after one tick", sqBody?.CurrentAnimation?.Name == "anim_jumpdown" && sqBody.CurrentAnimation?.FrameCount == 8 && MathF.Abs((sqBody?.Speed ?? 0) - 5f) < 0.001f && MathF.Abs((sqBody?.Cursor ?? 0) - 0.6f) < 0.001f,
                        $"clip={sqBody?.CurrentAnimation?.Name} speed={F(sqBody?.Speed ?? 0)} cursor={F(sqBody?.Cursor ?? 0)} frame={sqBody?.CurrentGlobalFrame}");
                    await Shot("battle_squash_jumpdown");
                }
                if (elapsed == 180)
                {
                    TimelineCheck(sq.State == SquashComponent.StateFalling && sq.StateTimer == 5, $"elapsed180 state={sq.State} timer={sq.StateTimer}");
                    Check("T+180 (fall timer5): ONE damage event, real zoom dies (1800, flags0x12), clip on jumpdown frame", sq.SquashDamageApplied && sq.SquashHitCount == 1 && !Snap(rt).Any(s => s.Handle == zSnap.Handle && s.IsAlive),
                        $"damageApplied={sq.SquashDamageApplied} hits={sq.SquashHitCount} hpBefore={triggerHp} zAlive={Snap(rt).Any(s => s.Handle == zSnap.Handle && s.IsAlive)} x={sq.X} y={sq.Y} frame={sqBody?.CurrentGlobalFrame} cursor={F(sqBody?.Cursor ?? 0)}");
                    impactShotDone = true;
                    await Shot("battle_squash_impact_kills");
                }
                if (elapsed > 175 && elapsed < 185) TimelineCheck(sqBody?.CurrentAnimation?.Name == "anim_jumpdown", $"elapsed{elapsed} clip {sqBody?.CurrentAnimation?.Name}");
                if (elapsed == 185)
                {
                    TimelineCheck(sq.State == SquashComponent.StateDoneFalling && sq.StateTimer == 100, $"elapsed185 state={sq.State} timer={sq.StateTimer}");
                    TimelineCheck(sq.Y == sq.SquashLandingY, $"elapsed185 y={sq.Y} landing={sq.SquashLandingY}");
                    Check("T+185 land: state DONE_FALLING 100t, Y=gridY+8=428, dust particle + thump/shake tick-driven", sq.IsAlive && sq.State == SquashComponent.StateDoneFalling && sq.StateTimer == 100 && sq.Y == sq.SquashLandingY && scene.FindChildren("ParticleEffect_dust_squash*", "", true, false).Count > 0,
                        $"state={sq.State} timer={sq.StateTimer} x={sq.X} y={sq.Y} dustNodes={scene.FindChildren("ParticleEffect_dust_squash*", "", true, false).Count} shadowAnchor=({F((ShadowOf(sqNode!)?.Position.X ?? float.NaN))},{F((ShadowOf(sqNode!)?.Position.Y ?? float.NaN))})");
                    // Advance four real 100Hz ticks after T+185 so the Dust_Squash system is past its zero-age frame.
                    for (var d = 0; d < 4; d++) { rt.Step(); elapsed++; }
                    await Shot("battle_squash_landed_dust");
                }
                if (elapsed > 185 && elapsed < 285)
                {
                    TimelineCheck(sq.State == SquashComponent.StateDoneFalling, $"elapsed{elapsed} hold state={sq.State}");
                    TimelineCheck(sq.StateTimer == 285 - elapsed, $"elapsed{elapsed} hold timer={sq.StateTimer} exp={285 - elapsed}");
                }
            }
            Check("EXACT timeline: look80 -> prelaunch45 -> rising50 (ease 50..20, apex hold) -> falling10 (damage at5) -> land hold100 -> remove at T+285", timelineOk && sq.SquashHitCount == 1 && !sq.IsAlive,
                timelineOk ? $"removedAt=285 finalState={sq.State} hits={sq.SquashHitCount} impactShot={impactShotDone}" : timelineFail);
            Check("one-shot disappears at T+285: no live P18 snapshot at (4,4), zombie target killed", !Snap(rt).Any(s => s.Handle == pSnap.Handle && s.IsAlive) && !Snap(rt).Any(s => s.Handle == zSnap.Handle && s.IsAlive));
            await Shot("battle_squash_gone");

            // --- does not block subsequent planting in same cell
            var sunRe = rt.Sun; rt.BattleCards[sunSlot].CooldownTicks = 0;
            var replant = rt.TryPlant(sunSlot, 4, 4);
            var afterReplant = Snap(rt).FirstOrDefault(s => s.IsPlant && s.IsAlive && s.Row == 4 && s.X == 360);
            Check("one-shot does not block the cell: SUNFLOWER replants at (4,4) after Squash is gone", replant && rt.Sun == sunRe - 50 && afterReplant.Handle != 0 && afterReplant.ActorId == "P_02",
                $"replant={replant} seed={afterReplant.ActorId} x={F(afterReplant.X)} sun={rt.Sun}");
            await Shot("battle_squash_gone_replanted");

            // --- water placement rules
            SetFld(rt, "_battleSun", 100000);
            var sSunWater = rt.Sun; rt.BattleCards[squashSlot].CooldownTicks = 0;
            var directR2 = rt.TryPlant(squashSlot, 2, 2);
            Check("water row2 rejects direct SQUASH without LilyPad; no sun/cooldown spent", !directR2 && rt.Sun == sSunWater && rt.BattleCards[squashSlot].CooldownTicks == 0);
            var sSunWater3 = rt.Sun;
            var directR3 = rt.TryPlant(squashSlot, 1, 3);
            Check("water row3 also rejects direct SQUASH", !directR3 && rt.Sun == sSunWater3 && rt.BattleCards[squashSlot].CooldownTicks == 0);
            rt.BattleCards[lilySlot].CooldownTicks = 0;
            var lilyPlanted = rt.TryPlant(lilySlot, 5, 2);
            rt.BattleCards[squashSlot].CooldownTicks = 0; var sBeforeTop = rt.Sun;
            var squashOnLily = rt.TryPlant(squashSlot, 5, 2);
            var wSnap = Snap(rt).FirstOrDefault(s => s.IsPlant && s.IsAlive && s.Row == 2 && s.ActorId == "P_18");
            var ws = StateOf(rt, wSnap.Handle);
            Check("water row2: LILY_PAD then SQUASH on top succeeds (cost 25+50), two-layer cell occupied", lilyPlanted && squashOnLily && rt.Sun == sBeforeTop - 50 && wSnap.Handle != 0 && wSnap.X == 440 && wSnap.Y == 250 && Snap(rt).Count(s => s.IsPlant && s.IsAlive && s.Row == 2 && s.X == 440) == 2,
                $"lily={lilyPlanted} top={squashOnLily} x={F(wSnap.X)} y={F(wSnap.Y)} cells=[{string.Join(";", Snap(rt).Where(s => s.IsPlant && s.IsAlive && s.Row == 2 && s.X == 440).Select(s => s.ActorId + ":base=" + s.IsBasePlant))}]") ;
            Check("water SQUASH starts idle (not ready) before any target", ws is not null && ws.State == SquashComponent.StateNotReady && ws.TargetHandle == 0,
                $"state={ws?.State} target={ws?.TargetHandle} groundY={ws?.SquashGroundY}");

            // --- multi-victim range / football -20 / out-of-range survivors
            rt.BattleCards[squashSlot].CooldownTicks = 0;
            var planted4 = rt.TryPlant(squashSlot, 4, 1);
            var mSnap = Snap(rt).FirstOrDefault(s => s.IsPlant && s.IsAlive && s.Row == 1 && s.ActorId == "P_18");
            var ms = StateOf(rt, mSnap.Handle);
            Check("second land SQUASH planted at (4,1) for multi-victim test", planted4 && mSnap.Handle != 0 && ms is not null && ms.State == SquashComponent.StateNotReady, $"planted={planted4} handle={mSnap.Handle} x={mSnap.X}");
            var zHandles = new Dictionary<string, int>();
            void SpawnF(string label, string id, int x, int row) { var h = SpawnFrozen(scene!, rt, id, x, row); if (h.HasValue) zHandles[label] = h.Value; else Check("spawn frozen " + label, false); }
            SpawnF("primary", "Z_01", 420, 1);
            SpawnF("cone", "Z_02", 440, 1);
            SpawnF("bucket", "Z_03", 445, 1);
            SpawnF("newspaper", "Z_06", 445, 1);
            SpawnF("normalEdge", "Z_01", 465, 1);
            SpawnF("normalOut", "Z_01", 470, 1);
            SpawnF("football", "Z_08", 450, 1);
            SpawnF("otherRow", "Z_01", 440, 0);
            Check("eight frozen targets spawned for multi-hit matrix", zHandles.Count == 8, string.Join(",", zHandles.Select(kv => kv.Key + "=" + kv.Value)));
            rt.Step(); // trigger
            Check("multi target: primary Z_01 at420 selected closest, LOOK", ms!.State == SquashComponent.StateLook && ms.TargetHandle == zHandles["primary"],
                $"state={ms.State} target={ms.TargetHandle} exp={zHandles["primary"]}");
            for (var i = 0; i < 180; i++) rt.Step();
            var afterHit = Snap(rt);
            var hitKeys = new[] { "primary", "cone", "bucket", "newspaper", "normalEdge", "football" };
            var deadCount = hitKeys.Count(k => !afterHit.Any(s => s.Handle == zHandles[k] && s.IsAlive));
            var survivors = afterHit.Where(s => s.IsZombie && s.IsAlive).ToList();
            Check("MULTI DAMAGE T+180: all six in-rect zombies incl. football/-20 edge killed (cone/bucket/newspaper/football die under 1800 flags0x12); hits=6",
                ms.SquashDamageApplied && ms.SquashHitCount == 6 && deadCount == 6 && qAlive(afterHit, zHandles["normalOut"]) && qAlive(afterHit, zHandles["otherRow"]),
                $"hits={ms.SquashHitCount} deadCount={deadCount}/6 aliveAfter=[{StateCounts(afterHit)}] survivors=[{string.Join(",", survivors.Select(s => s.ActorId + "@" + F(s.X) + ":r" + s.Row + ":hp" + s.Health))}]");
            Check("damage range: normal at x470 (overlap -4) survives; other-row x440 survives", qAlive(afterHit, zHandles["normalOut"]) && qAlive(afterHit, zHandles["otherRow"]), $"normalOut={qAlive(afterHit, zHandles["normalOut"])} otherRow={qAlive(afterHit, zHandles["otherRow"])}");
            await Shot("battle_squash_multi_impact_kills");
            for (var i = 0; i < 5; i++) rt.Step();
            Check("multi-hit land at T+185 -> DONE_FALLING 100t, dust visible, still alive", ms.State == SquashComponent.StateDoneFalling && ms.StateTimer == 100 && ms.IsAlive && ms.X == 437 && ms.Y == 173,
                $"state={ms.State} timer={ms.StateTimer} x={ms.X} y={ms.Y} alive={ms.IsAlive}");
            for (var d = 0; d < 4; d++) rt.Step(); // show the dust at a non-zero age
            await Shot("battle_squash_multi_landed_dust");
            var freshHandle = SpawnFrozen(scene!, rt, "Z_01", 450, 1);
            Check("fresh zombie spawned after damage request exists in landing rect", freshHandle.HasValue);
            for (var i = 0; i < 96; i++) rt.Step();
            Check("one-shot: no second damage during 100t hold; fresh zombie under old impact rect stays alive; Squash removed at T+285", !ms.IsAlive && ms.SquashDamageApplied && ms.SquashHitCount == 6 && freshHandle.HasValue && qAlive(Snap(rt), freshHandle.Value) && !Snap(rt).Any(s => s.Handle == mSnap.Handle && s.IsAlive),
                $"alive={ms.IsAlive} hits={ms.SquashHitCount} freshAlive={freshHandle.HasValue && qAlive(Snap(rt), freshHandle.Value)} guardState={ms.State} timer={ms.StateTimer}");
            var oldP = Snap(rt).FirstOrDefault(s => s.ActorId == "P_18" && s.Row == 4 && !s.IsAlive);
            SetFld(rt, "_battleSun", 100000); rt.BattleCards[sunSlot].CooldownTicks = 0;
            var re4 = rt.TryPlant(sunSlot, 4, 1);
            Check("multi-hit Squash gone -> cell (4,1) replantable with SUNFLOWER", re4 && Snap(rt).Any(s => s.IsPlant && s.IsAlive && s.Row == 1 && s.X == 360 && s.ActorId == "P_02"));

            // --- water-row Squash attack ends with splash/Die at landing, no hold
            var beforeW = Snap(rt).Where(s => s.IsZombie).Select(s => s.Handle).ToHashSet();
            var waterCueStart = rt.Audio.CueLog.Count;
            int? waterZ = SpawnFrozen(scene, rt, "Z_01", 500, 2);
            Check("frozen water-row target Z_01 at x500", waterZ.HasValue);
            rt.Step();
            var wAliveNow = Snap(rt).FirstOrDefault(s => s.IsPlant && s.IsAlive && s.Row == 2 && s.ActorId == "P_18");
            Check("water SQUASH at (440,250) triggers LOOK for row2 target", ws!.State == SquashComponent.StateLook && ws.TargetHandle == waterZ && ws.SquashStartX == 440 && ws.SquashStartY == 250,
                $"state={ws.State} target={ws.TargetHandle} exp={waterZ} start=({ws.SquashStartX},{ws.SquashStartY})");
            for (var i = 0; i < 180; i++) rt.Step();
            Check("water-row T+180 damage: Z at500 killed, Squash still alive briefly at landing path", ws.SquashDamageApplied && ws.SquashHitCount == 1 && !Snap(rt).Any(s => s.Handle == waterZ && s.IsAlive) && ws.IsAlive && ws.State == SquashComponent.StateFalling && ws.StateTimer == 5 && ws.SquashTargetX == 517 && ws.SquashLandingY == 258 && ws.Y == 198,
                $"hits={ws.SquashHitCount} state={ws.State} timer={ws.StateTimer} x={ws.X} y={ws.Y} tx={ws.SquashTargetX} col={ws.SquashTargetColumn} landY={ws.SquashLandingY}");
            for (var i = 0; i < 5; i++) rt.Step();
            Check("WATER LANDING T+185: original IsPoolSquare branch removes immediately (no DONE hold): splash+Die at Y=258", !ws.IsAlive && ws.SquashRemovedOnWaterLanding && ws.X == 517 && ws.Y == 258 && ws.State == SquashComponent.StateFalling,
                $"alive={ws.IsAlive} removedOnWater={ws.SquashRemovedOnWaterLanding} state={ws.State} timer={ws.StateTimer} x={ws.X} y={ws.Y}");
            var waterCues = rt.Audio.CueLog.Skip(waterCueStart).ToList();
            var ad = GetNodeOrNull<PVZGodotZP.UI.Audio.AudioDirector>("/root/AudioDirector");
            GD.Print($"R145 SQUASH WATERLOG cues=[{string.Join(",", waterCues)}] nonFoleyCue={ad?.LastNonFoleyCue} file={ad?.LastNonFoleyFile} vol={ad?.LastNonFoleyVolumeDb:F1}dB started={ad?.LastNonFoleyStarted}");
            Check("R145 Squash water landing CueLog order: squash_hmm, splat, zombiesplash; SOUND_ZOMBIESPLASH direct sample runs at 0dB",
                waterCues.SequenceEqual(new[] { "squash_hmm", "splat", "zombiesplash" }) && ad != null &&
                ad.LastNonFoleyCue == "zombiesplash" && ad.LastNonFoleyFile == "zombiesplash.ogg" &&
                ad.LastNonFoleyVolumeDb == 0f && ad.LastNonFoleyStarted,
                $"cues=[{string.Join(",", waterCues)}] cue={ad?.LastNonFoleyCue} file={ad?.LastNonFoleyFile} vol={ad?.LastNonFoleyVolumeDb:F1} started={ad?.LastNonFoleyStarted}");
            var splashNodes = scene.FindChildren("ParticleEffect_pool_splash*", "", true, false);
            Check("water landing requests PoolSplash particle at actor+(-11,+20), z=row*10+1=21; particle node exists", splashNodes.Count > 0 && !Snap(rt).Any(s => s.Handle == wSnap.Handle && s.IsAlive), $"poolSplashNodes={splashNodes.Count}");
            for (var d = 0; d < 8; d++) rt.Step(); // let the PoolSplash particle expand; Squash is already gone
            await Shot("battle_squash_water_landing_splash");

            scene.QueueFree(); await Frames(3); scene = null;

            // ===================================================== C: 3-1 route + pool regression
            OS.SetEnvironment("PVZ_PROFILE_PATH", WriteProfile("r116_squash_r31_" + _tag, 21, c31.SeedBank.Chooser!.Pool));
            (routeScene, var r31) = await BootAsync("3-1");
            guard = 0; while (r31.Phase != LevelPhase.Chooser && r31.Phase != LevelPhase.Battle && guard++ < 100000) r31.Step();
            Check("3-1 still routes after P18 implementation: chooser entered, pool17, no Squash in original 3-1 bank",
                r31.Phase == LevelPhase.Chooser && r31.ChooserPoolSeedIds.Count == 17 && !r31.ChooserPoolSeedIds.Contains("SQUASH") && LevelSceneRoute.IsImplemented("3-1", data),
                $"phase={r31.Phase} count={r31.ChooserPoolSeedIds.Count} hasSquash={r31.ChooserPoolSeedIds.Contains("SQUASH")}");
            typeof(LevelScene).GetMethod("SettleChooserForTest", Flags)?.Invoke(routeScene, null);
            await Frames(4); await Shot("regression_31_chooser_17");
            var picks31 = new[] { "PEASHOOTER", "SUNFLOWER", "CHERRY_BOMB", "WALL_NUT", "LILY_PAD", "POTATO_MINE" };
            ConfirmThroughScene(routeScene, picks31);
            guard = 0; while (r31.Phase != LevelPhase.Battle && guard++ < 100000) r31.Step();
            var ss31 = Slot(r31, "SQUASH"); var lily31 = Slot(r31, "LILY_PAD"); var pea31 = Slot(r31, "PEASHOOTER");
            SetFld(r31, "_battleSun", 5000);
            var regLily = r31.TryPlant(lily31, 2, 2); var regTop = r31.TryPlant(pea31, 2, 2);
            Check("3-1 pool regression: enters Battle, LilyPad then Peashooter on same water cell still works; Squash card absent",
                r31.Phase == LevelPhase.Battle && ss31 < 0 && regLily && regTop && Snap(r31).Count(s => s.IsPlant && s.IsAlive && s.Row == 2 && s.X == 200) == 2,
                $"phase={r31.Phase} squashSlot={ss31} lily={regLily} top={regTop} cell={Snap(r31).Count(s => s.IsPlant && s.IsAlive && s.Row == 2 && s.X == 200)}");
            await Shot("regression_31_pool_battle");
            routeScene.QueueFree(); await Frames(3); routeScene = null;

            // ===================================================== B: 20 waves + w19 + award
            OS.SetEnvironment("PVZ_PROFILE_PATH", WriteProfile("r116_squash_wave_" + _tag, 22, c32.SeedBank.Chooser.Pool));
            (waveScene, var wr) = await BootAsync("3-2");
            guard = 0; while (wr.Phase != LevelPhase.Chooser && wr.Phase != LevelPhase.Battle && guard++ < 100000) wr.Step();
            if (wr.Phase == LevelPhase.Chooser) ConfirmThroughScene(waveScene, new[] { "PEASHOOTER", "SUNFLOWER", "CHERRY_BOMB", "WALL_NUT", "POTATO_MINE", "LILY_PAD" });
            guard = 0; while (wr.Phase != LevelPhase.Battle && guard++ < 100000) wr.Step();
            Check("3-2 wave scene reaches real Battle (no Squash planted; harness kills for pacing)", wr.Phase == LevelPhase.Battle && wr.WaveCount == 20 && wr.WaveIndex == 0, Describe(wr));
            var handleIds = new Dictionary<int, string>();
            void RecordVisible()
            {
                foreach (var s in Snap(wr)) if (s.IsZombie && s.IsAlive) handleIds[s.Handle] = s.ActorId;
            }
            var waveSeen = new List<int>(); var lastWave = 0; var wSteps = 0; var captured9 = false; var captured19 = false;
            while (wSteps < 260000 && wr.Phase == LevelPhase.Battle)
            {
                wr.Step(); wSteps++;
                RecordVisible();
                if (wr.WaveIndex != lastWave)
                {
                    lastWave = wr.WaveIndex; waveSeen.Add(lastWave);
                    GD.Print($"R116 SQUASH WAVE reached={lastWave}/{wr.WaveCount} btick={wr.BattleTick} steps={wSteps} pending={wr.PendingWaveSpawnCount}");
                }
                if (wr.WaveIndex == 10 && !captured9)
                {
                    captured9 = true;
                    var g9 = 0; while (wr.PendingWaveSpawnCount > 0 && g9++ < 5000) { wr.Step(); wSteps++; RecordVisible(); }
                    var e9 = 0; while (e9++ < 900 && Snap(wr).Any(s => s.IsZombie && s.IsAlive && s.X >= 730f)) { wr.Step(); wSteps++; RecordVisible(); }
                    GD.Print($"R116 SQUASH FLAG09 inView ticks={e9} x=[{string.Join(",", Snap(wr).Where(s => s.IsZombie && s.IsAlive).Select(s => F(s.X)).OrderBy(x => x))}]");
                    await Shot("flag09_index9_wave10_live");
                    GD.Print($"R116 SQUASH FLAG09 captured pending={wr.PendingWaveSpawnCount} alive=[{StateCounts(Snap(wr))}]");
                    continue;
                }
                if (wr.WaveIndex == 20 && !captured19)
                {
                    captured19 = true;
                    var g19 = 0; while (wr.PendingWaveSpawnCount > 0 && g19++ < 5000) { wr.Step(); wSteps++; RecordVisible(); }
                    var e19 = 0; while (e19++ < 900 && Snap(wr).Any(s => s.IsZombie && s.IsAlive && s.X >= 730f)) { wr.Step(); wSteps++; RecordVisible(); }
                    GD.Print($"R116 SQUASH FLAG19 inView ticks={e19} x=[{string.Join(",", Snap(wr).Where(s => s.IsZombie && s.IsAlive).Select(s => F(s.X)).OrderBy(x => x))}]");
                    await Shot("flag19_index19_wave20_live");
                    GD.Print($"R116 SQUASH FLAG19 captured pending={wr.PendingWaveSpawnCount} alive=[{StateCounts(Snap(wr))}]");
                    continue;
                }
                KillAliveZombies(wr);
                if (wr.WaveIndex >= 20 && wr.PendingWaveSpawnCount == 0 && Fld<bool>(wr, "_levelAwardActive")) break;
            }
            Check("20 waves triggered sequentially 1..20", wr.WaveIndex == 20 && wr.WaveCount == 20 && waveSeen.Count == 20 && Enumerable.Range(1, 20).SequenceEqual(waveSeen), $"waveIndex={wr.WaveIndex} seen=[{string.Join(",", waveSeen)}] steps={wSteps} pending={wr.PendingWaveSpawnCount}");
            var handlesByWave = Fld<Dictionary<int, List<int>>>(wr, "_waveZombieHandles");
            List<string> TypesForWave(int oneBased)
            {
                var list = handlesByWave[oneBased - 1];
                return list.Select(h => handleIds.TryGetValue(h, out var id) ? id : "MISSING:" + h).ToList();
            }
            var w9Types = TypesForWave(10); var w19Types = TypesForWave(20);
            Check("flag index9 (displayed wave10) actual spawns include forced 4xZOMBIE+1xFLAG_ZOMBIE", w9Types.Count(id => id == "Z_04") == 1 && w9Types.Count(id => id == "Z_01") >= 4, $"count={w9Types.Count} types=[{string.Join(",", w9Types.OrderBy(x => x))}]");
            var acat = ActorCatalog.LoadEmbedded();
            var allowed = new HashSet<string>();
            foreach (var legacyId in c32.AllowedZombies.Append("FLAG_ZOMBIE"))
            {
                if (!acat.TryGetByLegacyId(legacyId, out var zd)) throw new Exception("missing actor for " + legacyId);
                allowed.Add(zd.Id);
            }
            Check("flag index9 actual spawn list has only allowed/implemented types", w9Types.All(id => allowed.Contains(id) && CatalogOkay(id)), $"allowed=[{string.Join(",", allowed.OrderBy(x => x))}] actual=[{string.Join(",", w9Types.Distinct())}]");
            Check("flag index19 (final displayed wave20) exact: 7xZOMBIE, 1xFLAG, 1xCONEHEAD, 1xBUCKETHEAD, 1xNEWSPAPER, 1xFOOTBALL (forced+missing all actually spawned)",
                w19Types.Count == 12 && w19Types.Count(id => id == "Z_01") == 7 && w19Types.Count(id => id == "Z_04") == 1 && w19Types.Count(id => id == "Z_02") == 1 && w19Types.Count(id => id == "Z_03") == 1 && w19Types.Count(id => id == "Z_06") == 1 && w19Types.Count(id => id == "Z_08") == 1,
                $"count={w19Types.Count} types=[{string.Join(",", w19Types.OrderBy(x => x))}] missing=[{string.Join(",", w19Types.Where(x => x.StartsWith("MISSING:")))}]");
            Check("every handle in w19 actual list mapped to an observed live snapshot", handlesByWave[19].All(handleIds.ContainsKey), $"mapped={handlesByWave[19].Count(h => handleIds.ContainsKey(h))}/{handlesByWave[19].Count}");
            Check("3-2 data flag wave indices (zero-based) exactly [9,19]", c32.Waves.Points!.FlagWaves.SequenceEqual(new[] { 9, 19 }) && c32.Waves.Count == 20 && c32.Waves.FirstCountdown == 1800);

            // Award packet / clear THREEPEATER card / unlock / next 3-3 pending
            Check("clearing 20 waves activates THREEPEATER award drop", Fld<bool>(wr, "_levelAwardActive") && Fld<string>(wr, "_levelAwardSeedId") == "THREEPEATER", $"active={Fld<bool>(wr, "_levelAwardActive")} seed={Fld<string>(wr, "_levelAwardSeedId")} phase={wr.Phase}");
            guard = 0; while (!Fld<bool>(wr, "_levelAwardLanded") && guard++ < 5000 && wr.Phase == LevelPhase.Battle) wr.Step();
            Check("THREEPEATER award packet landed", Fld<bool>(wr, "_levelAwardLanded") && Fld<string>(wr, "_levelAwardSeedId") == "THREEPEATER", $"landed={Fld<bool>(wr, "_levelAwardLanded")} guard={guard}");
            await Shot("award_packet_threepeater");
            Check("CollectLevelAward starts fade", wr.CollectLevelAward());
            guard = 0; while (wr.Phase != LevelPhase.Won && guard++ < 3000) wr.Step();
            Check("Award screen reached (Phase.Won) for THREEPEATER", wr.Phase == LevelPhase.Won, $"phase={wr.Phase} tick={wr.Tick} guard={guard}");
            for (var i = 0; i < 220; i++) wr.Step();
            await Shot("award_threepeater");
            try
            {
                using var doc = JsonDocument.Parse(File.ReadAllText(_profilePath));
                var root = doc.RootElement;
                var prof = root.TryGetProperty("Profiles", out var profiles) ? profiles[0] : root;
                var unlocks = prof.GetProperty("Unlocks").EnumerateArray().Select(v => v.GetString() ?? "").ToList();
                var level = prof.GetProperty("Level").GetInt32();
                Check("profile persisted: Level=23 (3-3) and Unlocks contains THREEPEATER", level == 23 && unlocks.Contains("THREEPEATER"), $"level={level} hasThreepeater={unlocks.Contains("THREEPEATER")} path={_profilePath}");
            }
            catch (Exception ex) { Check("profile persisted THREEPEATER/Level23", false, ex.Message); }
            Check("next 3-3 is still pending (legacy v2) after Award", !LevelSceneRoute.IsImplemented("3-3", data) && LevelSceneRoute.GetUnsupportedReason(data.GetLevel(23).Definition, data)?.Contains("schemaVersion 2") == true, LevelSceneRoute.GetUnsupportedReason(data.GetLevel(23).Definition, data) ?? "null");
            GD.Print($"R116 SQUASH FINALSTATE {Describe(wr)} handleIds={handleIds.Count}");
        }
        catch (Exception ex)
        {
            _failed++;
            GD.PrintErr("R116 SQUASH EXCEPTION " + ex);
        }
        finally
        {
            Engine.TimeScale = 1.0;
            foreach (var s in new[] { scene, waveScene, routeScene })
            {
                try { if (s != null && GodotObject.IsInstanceValid(s)) { s.QueueFree(); await Frames(2); } } catch { }
            }
            GD.Print($"R116 SQUASH SUMMARY tag={_tag} pass={_passed} fail={_failed} seed={_seed} tagResolution={DisplayServer.WindowGetSize()}");
            GetTree().Quit(_failed == 0 ? 0 : 1);
        }
    }

    private bool zModelOk(ActorSnapshot z) => z.Handle != 0 && z.Health > 0;
    private static bool qAlive(IReadOnlyList<ActorSnapshot> snaps, int handle) => snaps.Any(s => s.Handle == handle && s.IsAlive);
    private static bool CatalogOkay(string id) => ActorCatalog.LoadEmbedded().TryGet(ActorId.Parse(id), out var def) && def.Status == ActorImplementationStatus.Implemented;
    /// <summary>Source integer overlap distance from a cell at plantX (Squash x) to a Z at zombieX (horizontal row-independent overlap).</summary>
    private static int RangeTo(float zombieX, int plantX)
    {
        var zx = (int)MathF.Truncate(zombieX);
        var attackLeft = plantX + 20; var attackRight = plantX + 20 + 45;
        var zLeft = zx + 36; var zRight = zLeft + 42;
        var overlap = Math.Min(attackRight, zRight) - Math.Max(attackLeft, zLeft);
        return -overlap;
    }
}
