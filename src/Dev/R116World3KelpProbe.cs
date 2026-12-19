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
/// r116 3-4 independent real-window probe (non-headless, fixed seed 20261213, Engine.TimeScale=0
/// with explicit LevelRuntime.Step through the real LevelScene/ActorSceneBridge/Actor pipeline).
///   A. 3-4 chooser20 incl TANGLE_KELP; water-only planting rejects (land + LilyPad cell) without
///      spending sun / starting cooldown; valid water planting, idle body + anim_waterline
///      whitewater; zombie FindPlantTarget ignores TangleKelp; real grab: floop + attached
///      anim_grab (ZombieActor.TangleKelpGrabPlayer) + PoolSplash, 50 DragUnder (StopEating,
///      altitude--, waterline clip moves), 20 plant splash + zombie_entering_water, 0 Die+DieWithLoot,
///      both removed, cell released and replanted.
///   B. Boundary scene: X>=680 overlapping zombie not yet in pool is not targeted; X=679 is.
///      Two eligible targets -> leftmost zombieRect wins.
///   C. Pool vault regression: Z_05 over LilyPad+top plant (target = top P_01 at same X) and
///      over LilyPad alone; no TallNut in 3-4; both layers survive; vault lands at plantX-70.
///      Squash still triggers/kills on 3-4 land; Snorkel still dives/submerges in 3-4 pool.
///   D. 30 real waves: w9/w19/w29 budgets, w29 forced 8xZONE+FLAG + missing 5 classes all really
///      spawned; every Z_12 row in {2,3}; all types allowed+implemented. Clear all -> 3-4 has
///      no Reward: Phase.Won immediately (never _levelAwardActive), LevelScene persists
///      Level=25 next=3-5, unlocks unchanged; 3-5 still pending and its LevelScene shows the
///      rebuild page without crashing.
///   E. 3-1/3-2/3-3 pool regressions.
/// </summary>
public partial class R116World3KelpProbe : Node2D
{
    private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;
    private string _outDir = "work/r116-kelp-probe";
    private string _tag = "r116_kelp_43";
    private uint _seed = 20261213u;
    private int _passed, _failed;
    private static string F(float v) => v.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);

    private void Check(string name, bool ok, string detail = "")
    {
        if (ok) _passed++; else _failed++;
        GD.Print((ok ? "R116 KELP PASS " : "R116 KELP FAIL ") + name + (detail.Length > 0 ? " detail=" + detail : ""));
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

    private static int? SpawnFrozen(LevelScene scene, LevelRuntime rt, string id, int x, int row)
    {
        var (handle, state) = SpawnAt(scene, rt, id, x, row);
        if (handle == 0 || state is null) return null;
        state.AiEnabled = false; state.Speed = 0f;
        return (int)handle;
    }

    private static bool CatalogOkay(string id) => ActorCatalog.LoadEmbedded().TryGet(ActorId.Parse(id), out var def) && def.Status == ActorImplementationStatus.Implemented;

    private static string StateCounts(IEnumerable<ActorSnapshot> items, Func<ActorSnapshot, bool>? filter = null)
    {
        var arr = items.Where(s => s.IsZombie && s.IsAlive && (filter == null || filter(s))).ToList();
        return string.Join(",", arr.GroupBy(s => s.ActorId).OrderBy(g => g.Key).Select(g => g.Key + "x" + g.Count()));
    }

    private static int ParticleCount(LevelScene scene, string prefix) =>
        scene.FindChildren(prefix + "*", "", true, false).Count;

    private static string ParticleNames(LevelScene scene)
    {
        var names = new List<string>();
        foreach (var n in scene.FindChildren("ParticleEffect_*", "", true, false)) names.Add(n.Name.ToString());
        return string.Join(",", names.OrderBy(x => x));
    }

    private async Task ConfirmChooserAndBattle(LevelScene scene, LevelRuntime rt, IReadOnlyList<string> picks)
    {
        var guard = 0;
        while (rt.Phase != LevelPhase.Chooser && rt.Phase != LevelPhase.Battle && guard++ < 100000) rt.Step();
        if (rt.Phase == LevelPhase.Chooser) ConfirmThroughScene(scene, picks);
        guard = 0;
        while (rt.Phase != LevelPhase.Battle && guard++ < 100000) rt.Step();
    }

    private async Task RunAsync()
    {
        LevelScene? scene = null, boundaryScene = null, vaultScene = null, waveScene = null, reg31 = null, reg32 = null, reg33 = null, pendingScene = null;
        try
        {
            Directory.CreateDirectory(_outDir);
            Engine.TimeScale = 0.0;
            GetTree().Paused = false;
            var data = GameDataLoader.LoadEmbedded();
            var cat = ActorCatalog.LoadEmbedded();
            Check("fixed seed is 20261213", _seed == 20261213u, $"seed={_seed}");
            var c34 = data.GetLevel(24).Definition;
            Check("static: 3-4 v3/levelScene, pool, chooser20 ending TANGLE_KELP, 30 waves, reward null, next 3-5",
                c34.Id == "3-4" && c34.SchemaVersion == 3 && c34.Capabilities?.LevelScene == true && c34.Terrain.Kind == "pool" &&
                c34.SeedBank.Chooser!.Pool.Count == 20 && c34.SeedBank.Chooser.Pool[^1] == "TANGLE_KELP" && c34.Waves.Count == 30 &&
                c34.Reward is null && c34.NextLevel == "3-5",
                $"schema={c34.SchemaVersion} pool={c34.SeedBank.Chooser!.Pool.Count} last={c34.SeedBank.Chooser.Pool[^1]} waves={c34.Waves.Count} reward={(c34.Reward is null ? "null" : "set")} next={c34.NextLevel}");
            Check("static: P_20 implemented w/ tangleKelp+requiresWater (not base), P_21 dataOnly",
                cat.Get("P_20").Status == ActorImplementationStatus.Implemented && cat.Get("P_20").FindComponent("tangleKelp") is not null &&
                cat.Get("P_20").Placement?.RequiresWater == true && cat.Get("P_20").Placement?.IsAquaticBase != true &&
                cat.Get("P_21").Status == ActorImplementationStatus.DataOnly);
            Check("static: routed 24, 3-1..3-4 implemented, 3-5..3-10 pending schemaVersion 2",
                data.Levels.Count(l => LevelSceneRoute.IsImplemented(l.Definition, data)) == 24 &&
                Enumerable.Range(21, 4).All(i => LevelSceneRoute.IsImplemented(data.GetLevel(i).Definition, data)) &&
                Enumerable.Range(25, 6).All(i => !LevelSceneRoute.IsImplemented(data.GetLevel(i).Definition, data) &&
                    (LevelSceneRoute.GetUnsupportedReason(data.GetLevel(i).Definition, data) ?? "").Contains("schemaVersion 2")));

            // ==================================================== A. 3-4 chooser / planting / TANGLE_KELP full grab
            OS.SetEnvironment("PVZ_PROFILE_PATH", WriteProfile("r116_kelp_main_" + _tag, 24, c34.SeedBank.Chooser!.Pool));
            (scene, var rt) = await BootAsync("3-4");
            var guard = 0;
            while (rt.Phase != LevelPhase.Chooser && rt.Phase != LevelPhase.Battle && guard++ < 100000) rt.Step();
            Check("3-4 enters chooser", rt.Phase == LevelPhase.Chooser, Describe(rt));
            Check("chooser pool = 20 cards incl. TANGLE_KELP at natural level-24 unlock",
                rt.ChooserPoolSeedIds.Count == 20 && rt.ChooserPoolSeedIds.Contains("TANGLE_KELP"),
                $"count={rt.ChooserPoolSeedIds.Count} ids=[{string.Join(",", rt.ChooserPoolSeedIds)}]");
            Check("chooser required = 6", rt.ChooserRequiredCount == 6, $"required={rt.ChooserRequiredCount}");
            typeof(LevelScene).GetMethod("SettleChooserForTest", Flags)?.Invoke(scene, null);
            await Frames(4);
            await Shot("chooser_20_cards");
            var picks = new[] { "PEASHOOTER", "SUNFLOWER", "LILY_PAD", "SQUASH", "TANGLE_KELP", "WALL_NUT" };
            ConfirmThroughScene(scene, picks);
            guard = 0; while (rt.Phase != LevelPhase.Battle && guard++ < 100000) rt.Step();
            var kelpSlot = Slot(rt, "TANGLE_KELP"); var lilySlot = Slot(rt, "LILY_PAD"); var peaSlot = Slot(rt, "PEASHOOTER"); var squashSlot = Slot(rt, "SQUASH");
            Check("confirm chooser -> 3-4 real Battle with six picked cards incl. TANGLE_KELP/LILY_PAD/SQUASH",
                rt.Phase == LevelPhase.Battle && rt.BattleCards.Count == 6 && kelpSlot >= 0 && lilySlot >= 0 && peaSlot >= 0 && squashSlot >= 0,
                $"{Describe(rt)} cards=[{string.Join(",", rt.BattleCards.Select(c => c.SeedId))}]");
            Check("3-4 starts with 50 sun and six playable rows", rt.Sun == 50 && rt.Plan.PlayableRows.Count == 6, $"sun={rt.Sun} rows=[{string.Join(",", rt.Plan.PlayableRows)}]");
            SetFld(rt, "_battleSun", 100000);
            var sunBefore = rt.Sun;
            var landRejected = rt.TryPlant(kelpSlot, 3, 0);
            Check("TANGLE_KELP rejected on land row0: no sun spent, no cooldown, no plant",
                !landRejected && rt.Sun == sunBefore && rt.BattleCards[kelpSlot].CooldownTicks == 0 && !Snap(rt).Any(s => s.IsPlant && s.ActorId == "P_20"),
                $"rejected={!landRejected} sun={rt.Sun}/{sunBefore} cd={rt.BattleCards[kelpSlot].CooldownTicks}");
            var lilyOk = rt.TryPlant(lilySlot, 5, 3);
            var sunAfterLily = rt.Sun;
            var onLilyRejected = rt.TryPlant(kelpSlot, 5, 3);
            Check("TANGLE_KELP rejected on a water cell already holding LilyPad: no sun spent, no cooldown",
                lilyOk && !onLilyRejected && rt.Sun == sunAfterLily && rt.BattleCards[kelpSlot].CooldownTicks == 0 &&
                Snap(rt).Count(s => s.IsPlant && s.IsAlive && s.Row == 3 && s.X == 440) == 1,
                $"lily={lilyOk} rejected={!onLilyRejected} sun={rt.Sun}/{sunAfterLily} cd={rt.BattleCards[kelpSlot].CooldownTicks}");
            var tangleOk = rt.TryPlant(kelpSlot, 3, 2);
            Check("TANGLE_KELP plants on empty water cell (3,2): cost 25, enters cooldown",
                tangleOk && rt.Sun == sunAfterLily - 25 && rt.BattleCards[kelpSlot].CooldownTicks > 0,
                $"planted={tangleOk} sun={rt.Sun}/{sunAfterLily} cd={rt.BattleCards[kelpSlot].CooldownTicks}");
            guard = 0; var kelpSnap = new ActorSnapshot();
            while (guard++ < 40) { kelpSnap = Snap(rt).FirstOrDefault(s => s.IsPlant && s.IsAlive && s.ActorId == "P_20" && s.Row == 2); if (kelpSnap.Handle != 0) break; rt.Step(); }
            var kelpState = StateOf(rt, kelpSnap.Handle);
            var kelpNode = ActorNode(scene, kelpSnap.Handle) as PlantActor;
            Check("TANGLE_KELP actor present at x=280,row2 with tangleKelp component state idle",
                kelpSnap.Handle != 0 && MathF.Abs(kelpSnap.X - 280f) < 0.01f && kelpSnap.Row == 2 && kelpState is not null && kelpState.Definition.HasComponent("tangleKelp") && kelpState.State == TangleKelpComponent.StateIdle,
                $"x={F(kelpSnap.X)} y={F(kelpSnap.Y)} handle={kelpSnap.Handle} state={kelpState?.State}");
            await Frames(3);
            var kelpBody = kelpNode?.Sprite?.Body;
            var kelpTracks = kelpBody?.GetVisibleTrackNames() ?? new List<string>();
            Check("TANGLE_KELP idle body shows anim_idle and the simultaneous anim_waterline whitewater track",
                kelpBody is not null && kelpBody.CurrentAnimation?.Name == "anim_idle" && kelpTracks.Contains("anim_waterline") && kelpBody.LastDrawnPartCount > 0,
                $"anim={kelpBody?.CurrentAnimation?.Name} parts={kelpBody?.LastDrawnPartCount} tracks=[{string.Join(",", kelpTracks)}]");
            await Shot("battle_tanglekelp_idle_whitewater");

            // zombie FindPlantTarget must ignore TangleKelp (CanTargetPlant 6355).
            var (grabHandle, grabState) = SpawnAt(scene, rt, "Z_01", 320f, 2);
            Check("spawned Z_01 at x=320 row2 for the TangleKelp encounter", grabHandle != 0 && grabState is not null, $"handle={grabHandle}");
            grabState!.AiEnabled = false; grabState.Speed = 0f;
            var bridge = (ActorSceneBridge)rt.Bridge;
            var zombieSeesKelp = bridge.TryGetPlantTarget(grabState, out var seenTarget);
            Check("zombie FindPlantTarget ignores TANGLE_KELP (only plant in reach is the kelp)", !zombieSeesKelp,
                $"returned={zombieSeesKelp} target={seenTarget.ActorId}");
            // AI must tick so the held zombie's grab cursor / altitude run.
            grabState.AiEnabled = true; grabState.Speed = 0f;
            rt.Audio.CueLog.Clear();
            var propsBefore = ParticleCount(scene, "ParticleEffect_");
            rt.Step();
            Check("TANGLE_KELP locks the in-pool same-row target on its first tick: StateGrabbing, StateTimer=100, target handle",
                kelpState!.State == TangleKelpComponent.StateGrabbing && kelpState.StateTimer == 100 && kelpState.TargetHandle == grabState.Handle &&
                grabState.TangleKelpGrabberHandle == kelpState.Handle,
                $"state={kelpState.State} timer={kelpState.StateTimer} target={kelpState.TargetHandle}/{grabState.Handle} grabber={grabState.TangleKelpGrabberHandle}");
            Check("grab start cues floop then plant_water (FOLEY_FLOOP + PoolSplash(false))",
                rt.Audio.CueLog.Count(c => c == "floop") == 1 && rt.Audio.CueLog.Count(c => c == "plant_water") == 1,
                $"cues=[{string.Join(",", rt.Audio.CueLog)}]");
            Check("PoolSplash(false) emits pool_splash at zombie+(23,78) and planting_pool at zombie+(60,120)",
                ParticleCount(scene, "ParticleEffect_pool_splash") >= 1 && ParticleCount(scene, "ParticleEffect_planting_pool") >= 1 &&
                ParticleCount(scene, "ParticleEffect_") >= propsBefore + 2, $"nodes=[{ParticleNames(scene)}]");
            Check("target got the attached anim_grab contract (Tanglekelp, anim_grab, 24fps, 5f, offset -13,15)",
                grabState.TangleKelpGrabAnimation == "anim_grab" && grabState.TangleKelpGrabReanim == "Tanglekelp" &&
                MathF.Abs(grabState.TangleKelpGrabRateFps - 24f) < 0.001f && grabState.TangleKelpGrabFrames == 5 &&
                grabState.TangleKelpGrabOffsetX == -13f && grabState.TangleKelpGrabOffsetY == 15f);
            await Frames(2);
            var grabActor = ActorNode(scene, grabHandle) as ZombieActor;
            var grabPlayer = grabActor?.TangleKelpGrabPlayer;
            Check("ZombieActor has attached TangleKelpGrab ReanimPlayer playing anim_grab (child of Sprite, clipped)",
                grabPlayer is not null && grabPlayer.CurrentAnimation?.Name == "anim_grab" && grabPlayer.Visible && grabPlayer.ClipBottomLocal is { } gclip && MathF.Abs(gclip - 105f) < 0.05f,
                $"anim={grabPlayer?.CurrentAnimation?.Name} clip={(grabPlayer?.ClipBottomLocal is { } c ? F(c) : "null")} pos={(grabPlayer?.Position.ToString() ?? "null")}");
            await Shot("battle_tanglekelp_grab_lock");
            for (var i = 0; i < 20; i++) rt.Step();
            Check("attached anim_grab advances on the 100Hz grab cursor and holds the last frame after 5f@24fps",
                grabPlayer is not null && grabPlayer.CurrentAnimation?.Name == "anim_grab" && grabPlayer.SourceAnimTime > 0.95f && kelpState.StateTimer == 80,
                $"t={F(grabState.TangleKelpGrabTicks)} src={F(grabPlayer?.SourceAnimTime ?? -1f)} timer={kelpState.StateTimer}");
            await Shot("battle_tanglekelp_grab_anim");
            guard = 0; while (kelpState.StateTimer > 50 && guard++ < 200) rt.Step();
            Check("countdown 50 -> DragUnder: HEIGHT_DRAGGED_UNDER set, Phase Walking (StopEating on a non-eating zombie no-ops)",
                kelpState.StateTimer == 50 && grabState.TangleKelpDraggedUnder && grabState.Phase == ActorPhase.Walking,
                $"timer={kelpState.StateTimer} dragged={grabState.TangleKelpDraggedUnder} phase={grabState.Phase} alt={F(grabState.Altitude)}");
            // Actor tick order inside one board tick is dictionary order: the sink starts on the next
            // zombie 100 Hz update (altitude-- 1 per UpdateZombiePool call).
            rt.Step();
            var altitude50 = grabState.Altitude;
            Check("DragUnder sink after the next 100Hz zombie tick: altitude <= -1 and StateTimer 49",
                kelpState.StateTimer == 49 && altitude50 <= -1f && altitude50 >= -2f, $"timer={kelpState.StateTimer} alt={F(altitude50)} dragged={grabState.TangleKelpDraggedUnder}");
            Check("DragUnder PoolSplash(false) repeats the plant_water cue (2 total)",
                rt.Audio.CueLog.Count(c => c == "plant_water") == 2, $"cues=[{string.Join(",", rt.Audio.CueLog)}]");
            await Frames(2);
            var zSprite = grabActor?.Sprite;
            var zBodyClip = zSprite?.Body?.ClipBottomLocal ?? -999f;
            Check("sunken zombie waterline clip + body position include mAltitude (-1): clip 128+A, Sprite.Y=-8-A",
                zSprite is not null && MathF.Abs(zBodyClip - (128f + altitude50)) < 0.05f && MathF.Abs(zSprite.Position.Y - (-8f - altitude50)) < 0.05f,
                $"clip={F(zBodyClip)} expected={F(128f + altitude50)} spriteY={F(zSprite?.Position.Y ?? 0f)} alt={F(grabState.Altitude)}");
            await Shot("battle_tanglekelp_dragunder");
            guard = 0; while (kelpState.StateTimer > 20 && guard++ < 200) rt.Step();
            Check("countdown 20 -> plant splash (pool_splash at mX-23,mY+7) + PLANTING_POOL at +31,+64 + zombie_entering_water",
                kelpState.StateTimer == 20 && rt.Audio.CueLog.Count(c => c == "zombie_entering_water") == 1 && ParticleCount(scene, "ParticleEffect_pool_splash") >= 1 && ParticleCount(scene, "ParticleEffect_planting_pool") >= 1,
                $"timer={kelpState.StateTimer} cues=[{string.Join(",", rt.Audio.CueLog)}] nodes=[{ParticleNames(scene)}]");
            await Shot("battle_tanglekelp_splash20");
            guard = 0; while ((kelpState.IsAlive || grabState.IsAlive) && guard++ < 80) rt.Step();
            // DieWithLoot is raised from the plant's tick; when the zombie already ticked earlier in
            // this same bridge tick the bridge reaps its RemoveRequested entry on the next tick.
            var reapGuard = 0;
            while (Snap(rt).Any(s => s.Handle == grabHandle || s.Handle == kelpSnap.Handle) && reapGuard++ < 5) rt.Step();
            var snapAfterDeath = Snap(rt);
            var snapStillHasGrab = snapAfterDeath.Any(s => s.Handle == grabHandle);
            var snapStillHasKelp = snapAfterDeath.Any(s => s.Handle == kelpSnap.Handle);
            Check("countdown 0 -> plant Die + target DieWithLoot: both removed immediately, no death clip, health 0",
                !kelpState.IsAlive && !grabState.IsAlive && kelpState.RemoveRequested && grabState.RemoveRequested && grabState.Health == 0 && grabState.ImmediateBodyRemoval && !grabState.DeathStarted &&
                !snapStillHasGrab && !snapStillHasKelp,
                $"klepAlive={kelpState.IsAlive} zAlive={grabState.IsAlive} zHp={grabState.Health} immediate={grabState.ImmediateBodyRemoval} kReq={kelpState.RemoveRequested} zReq={grabState.RemoveRequested} zDeathStarted={grabState.DeathStarted} snapZ={snapStillHasGrab} snapK={snapStillHasKelp} steps={guard}");
            await Shot("battle_tanglekelp_grabbed_gone");
            rt.BattleCards[kelpSlot].CooldownTicks = 0; SetFld(rt, "_battleSun", 100000);
            var replant = rt.TryPlant(kelpSlot, 3, 2);
            Check("grab completion releases the water cell (same TANGLE_KELP card can be planted there again)",
                replant && Snap(rt).Any(s => s.IsPlant && s.IsAlive && s.ActorId == "P_20" && s.Row == 2), $"replant={replant} sun={rt.Sun}");
            await Frames(2); await Shot("battle_tanglekelp_cell_released_replanted");
            scene.QueueFree(); await Frames(3); scene = null;

            // ==================================================== B. boundary scene: CheckForPool X<680 + leftmost selection
            OS.SetEnvironment("PVZ_PROFILE_PATH", WriteProfile("r116_kelp_boundary_" + _tag, 24, c34.SeedBank.Chooser!.Pool));
            (boundaryScene, var br) = await BootAsync("3-4");
            await ConfirmChooserAndBattle(boundaryScene, br, picks);
            Check("boundary scene reaches Battle", br.Phase == LevelPhase.Battle, Describe(br));
            SetFld(br, "_battleSun", 100000);
            var edgeKelpOk = br.TryPlant(Slot(br, "TANGLE_KELP"), 8, 3); // X=680, attack [680,760]
            guard = 0; var edgeKelpSnap = new ActorSnapshot();
            while (guard++ < 40) { edgeKelpSnap = Snap(br).FirstOrDefault(s => s.IsPlant && s.IsAlive && s.ActorId == "P_20" && s.Row == 3); if (edgeKelpSnap.Handle != 0) break; br.Step(); }
            var edgeKelp = StateOf(br, edgeKelpSnap.Handle);
            var (edgeZHandle, edgeZ) = SpawnAt(boundaryScene, br, "Z_01", 700f, 3);
            edgeZ!.Speed = 0f;
            for (var i = 0; i < 4; i++) br.Step();
            Check("TANGLE_KELP at col8 does NOT target an overlapping zombie at X=700 (not yet in pool: CheckForPool needs X<680)",
                edgeKelpOk && edgeKelp!.State == TangleKelpComponent.StateIdle && edgeKelp.TargetHandle == 0 && !edgeZ.TangleKelpDraggedUnder,
                $"planted={edgeKelpOk} x={F(edgeZ.X)} state={edgeKelp?.State} target={edgeKelp?.TargetHandle}");
            edgeZ.X = 679f;
            br.Step();
            Check("the same zombie at X=679 is in pool -> TANGLE_KELP locks it immediately",
                edgeKelp!.State == TangleKelpComponent.StateGrabbing && edgeKelp.TargetHandle == edgeZ.Handle,
                $"x={F(edgeZ.X)} state={edgeKelp.State} target={edgeKelp.TargetHandle} z={edgeZ.Handle}");
            await Shot("battle_tanglekelp_edge_679_lock");
            boundaryScene!.QueueFree(); await Frames(3); boundaryScene = null;

            // leftmost real-bridge selection: fresh scene, two eligible Z_01 -> lower zombie X wins.
            OS.SetEnvironment("PVZ_PROFILE_PATH", WriteProfile("r116_kelp_leftmost_" + _tag, 24, c34.SeedBank.Chooser!.Pool));
            (boundaryScene, var lr) = await BootAsync("3-4");
            await ConfirmChooserAndBattle(boundaryScene, lr, picks);
            Check("leftmost scene reaches Battle", lr.Phase == LevelPhase.Battle, Describe(lr));
            SetFld(lr, "_battleSun", 100000);
            var leftKelpOk = lr.TryPlant(Slot(lr, "TANGLE_KELP"), 3, 2);
            guard = 0; var leftKelpSnap = new ActorSnapshot();
            while (guard++ < 40) { leftKelpSnap = Snap(lr).FirstOrDefault(s => s.IsPlant && s.IsAlive && s.ActorId == "P_20" && s.Row == 2); if (leftKelpSnap.Handle != 0) break; lr.Step(); }
            var leftKelp = StateOf(lr, leftKelpSnap.Handle);
            var (nearHandle, nearZ) = SpawnAt(boundaryScene, lr, "Z_01", 322f, 2); nearZ!.Speed = 0f; nearZ.AiEnabled = true;
            var (leftHandle, leftZ) = SpawnAt(boundaryScene, lr, "Z_01", 305f, 2); leftZ!.Speed = 0f; leftZ.AiEnabled = true;
            lr.Step();
            Check("two eligible pool zombies in attack rect: leftmost zombie rect (x=305) is locked, not the nearer x=322",
                leftKelpOk && leftKelp!.State == TangleKelpComponent.StateGrabbing && leftKelp.TargetHandle == leftZ.Handle && nearZ.TangleKelpGrabberHandle == 0 && leftZ.TangleKelpGrabberHandle == leftKelp.Handle,
                $"target={leftKelp?.TargetHandle} left={leftHandle} near={nearHandle} planted={leftKelpOk}");
            await Shot("battle_tanglekelp_leftmost_target");
            boundaryScene.QueueFree(); await Frames(3); boundaryScene = null;

            // ==================================================== C. pool vault regression + Squash/Snorkel legal in 3-4
            OS.SetEnvironment("PVZ_PROFILE_PATH", WriteProfile("r116_kelp_vault_" + _tag, 24, c34.SeedBank.Chooser!.Pool));
            (vaultScene, var vr) = await BootAsync("3-4");
            await ConfirmChooserAndBattle(vaultScene, vr, picks);
            Check("vault scene reaches Battle", vr.Phase == LevelPhase.Battle, Describe(vr));
            SetFld(vr, "_battleSun", 100000);
            var vlily = vr.TryPlant(Slot(vr, "LILY_PAD"), 3, 2);
            var vtop = vr.TryPlant(Slot(vr, "PEASHOOTER"), 3, 2);
            Check("pool cell (3,2): LilyPad base + Peashooter top stacked", vlily && vtop && Snap(vr).Count(s => s.IsPlant && s.IsAlive && s.Row == 2 && s.X == 280) == 2, $"lily={vlily} top={vtop}");
            var peaSnap = Snap(vr).FirstOrDefault(s => s.IsPlant && s.IsAlive && s.Row == 2 && s.ActorId == "P_01");
            var lilySnap = Snap(vr).FirstOrDefault(s => s.IsPlant && s.IsAlive && s.Row == 2 && s.ActorId == "P_17");
            var (vHandle, vz) = SpawnAt(vaultScene, vr, "Z_05", 300f, 2);
            vz!.Speed = 0.67f; // fixed pre-vault speed for a deterministic run
            var vBridge = (ActorSceneBridge)vr.Bridge;
            var seesTop = vBridge.TryGetPlantTarget(vz, out var vTarget);
            Check("Z_05 FindPlantTarget on LilyPad+top picks the TOP plant at the same cell X (source CanTargetPlant VAULT: top plant targetable -> LilyPad skipped)",
                seesTop && vTarget.Handle == peaSnap.Handle && vTarget.ActorId.Value == "P_01" && peaSnap.X == lilySnap.X,
                $"sees={seesTop} target={vTarget.ActorId}/{vTarget.Handle} top={peaSnap.Handle} lily={lilySnap.Handle} x={F(vTarget.X)}");
            var sawVault = false; var hitAttacking = false; var vaultShot = false;
            for (var i = 0; i < 700 && !vz.Vaulted && !vz.RemoveRequested; i++)
            {
                vr.Step();
                if (vz.Phase == ActorPhase.Vaulting) { sawVault = true; if (!vaultShot && vz.VaultElapsedTicks >= 70) { vaultShot = true; await Shot("battle_pool_polevault_over_lily_top_midair"); } }
                if (vz.Phase == ActorPhase.Attacking) hitAttacking = true;
            }
            Check("Z_05 no-TallNut: vaults over the LilyPad+top pair (Vaulting -> Vaulted, never Attacking), both layers survive full health",
                sawVault && vz.Vaulted && !hitAttacking && MathF.Abs(vz.X - 210f) <= 2f && vz.Health == 500 &&
                Snap(vr).Any(s => s.Handle == peaSnap.Handle && s.IsAlive && s.Health == 300) && Snap(vr).Any(s => s.Handle == lilySnap.Handle && s.IsAlive && s.Health == 300) && Snap(vr).Count(s => s.IsPlant && s.IsAlive && s.Row == 2 && s.X == 280) == 2,
                $"sawVault={sawVault} vaulted={vz.Vaulted} attacking={hitAttacking} x={F(vz.X)} hp={vz.Health} plants={Snap(vr).Count(s => s.IsPlant && s.IsAlive && s.Row == 2 && s.X == 280)}");
            await Shot("battle_pool_polevault_landed_past_lily_top");
            vr.BattleCards[Slot(vr, "LILY_PAD")].CooldownTicks = 0;
            var loneLily = vr.TryPlant(Slot(vr, "LILY_PAD"), 4, 3);
            guard = 0; while (guard++ < 30 && !Snap(vr).Any(s => s.IsPlant && s.IsAlive && s.ActorId == "P_17" && s.Row == 3 && s.X == 360)) vr.Step();
            var loneSnap = Snap(vr).FirstOrDefault(s => s.IsPlant && s.IsAlive && s.ActorId == "P_17" && s.Row == 3 && s.X == 360);
            var (v2Handle, v2) = SpawnAt(vaultScene, vr, "Z_05", 380f, 3);
            v2!.Speed = 0.67f;
            var sawVault2 = false; var hitAttacking2 = false;
            for (var i = 0; i < 700 && !v2.Vaulted && !v2.RemoveRequested; i++) { vr.Step(); if (v2.Phase == ActorPhase.Vaulting) sawVault2 = true; if (v2.Phase == ActorPhase.Attacking) hitAttacking2 = true; }
            Check("Z_05 also vaults a lone LilyPad (top plant absent -> LilyPad is the vault target); lands at plantX-70, LilyPad survives",
                loneLily && sawVault2 && v2.Vaulted && !hitAttacking2 && MathF.Abs(v2.X - 290f) <= 2f && Snap(vr).Any(s => s.Handle == loneSnap.Handle && s.IsAlive && s.Health == 300),
                $"loneLily={loneLily} sawVault={sawVault2} vaulted={v2.Vaulted} attacking={hitAttacking2} x={F(v2.X)} alive={Snap(vr).Any(s => s.Handle == loneSnap.Handle && s.IsAlive)}");
            await Shot("battle_pool_polevault_landed_past_lone_lilypad");

            // Squash still triggers/kills on 3-4 land.
            vr.BattleCards[Slot(vr, "SQUASH")].CooldownTicks = 0;
            var sqPlanted = vr.TryPlant(Slot(vr, "SQUASH"), 5, 4);
            guard = 0; while (guard++ < 40 && !Snap(vr).Any(s => s.IsPlant && s.IsAlive && s.ActorId == "P_18" && s.Row == 4)) vr.Step();
            var sqSnap = Snap(vr).FirstOrDefault(s => s.IsPlant && s.IsAlive && s.ActorId == "P_18" && s.Row == 4);
            var sqState = StateOf(vr, sqSnap.Handle);
            var (sqZ, sqZState) = SpawnAt(vaultScene, vr, "Z_01", 480f, 4); sqZState!.AiEnabled = false; sqZState.Speed = 0f;
            var sqTicks = 0; var sqShot=false;
            while (sqTicks++ < 500 && sqZState.IsAlive && sqState is not null && !sqState.RemoveRequested) { vr.Step(); if (!sqShot && sqState is not null && sqState.State == SquashComponent.StateDoneFalling) { sqShot=true; await Shot("battle_pool_34_squash_hit"); } }
            Check("SQUASH is legal in 3-4: planted on land, triggers on a nearby Z_01, applies 1800 and removes it (one-shot)",
                sqPlanted && sqSnap.Handle != 0 && sqState is not null && sqState.SquashHitCount >= 1 && !sqZState.IsAlive,
                $"planted={sqPlanted} hits={sqState?.SquashHitCount} state={sqState?.State} zAlive={sqZState.IsAlive} steps={sqTicks}");

            // Snorkel still enters the pool and submerges in 3-4.
            var (snHandle, snState) = SpawnAt(vaultScene, vr, "Z_12", 760f, 2);
            Check("Z_12 SNORKEL legal in 3-4 pool: spawned at x=760 row2", snHandle != 0 && snState is not null, $"handle={snHandle} x={F(snState?.X ?? 0f)}");
            guard = 0; while (guard++ < 1400 && snState!.SnorkelPhase == SnorkelPhase.Walking) vr.Step();
            Check("SNORKEL reaches INTO_POOL (700<x<=720, EnteringPool, speed 0.2)", snState!.SnorkelPhase == SnorkelPhase.IntoPool && snState.Phase == ActorPhase.EnteringPool && MathF.Abs(snState.Speed - 0.2f) < 0.001f, $"x={F(snState.X)} phase={snState.Phase} speed={F(snState.Speed)} guard={guard}");
            guard = 0; while (guard++ < 400 && snState.SnorkelPhase != SnorkelPhase.WalkingInPool) vr.Step();
            Check("SNORKEL still dives into the 3-4 pool: WalkingInPool + InPool + Submerged + speed 0.3", snState.SnorkelPhase == SnorkelPhase.WalkingInPool && snState.InPool && snState.Phase == ActorPhase.Submerged && MathF.Abs(snState.Speed - 0.3f) < 0.001f, $"phase={snState.Phase} x={F(snState.X)} speed={F(snState.Speed)} guard={guard}");
            await Shot("battle_pool_34_snorkel_swim");
            vaultScene.QueueFree(); await Frames(3); vaultScene = null;

            // ==================================================== D. 30 real waves + no-reward completion + save + pending 3-5
            OS.SetEnvironment("PVZ_PROFILE_PATH", WriteProfile("r116_kelp_wave_" + _tag, 24, c34.SeedBank.Chooser!.Pool));
            (waveScene, var wr) = await BootAsync("3-4");
            await ConfirmChooserAndBattle(waveScene, wr, new[] { "PEASHOOTER", "SUNFLOWER", "CHERRY_BOMB", "WALL_NUT", "POTATO_MINE", "LILY_PAD" });
            Check("3-4 wave scene reaches real Battle (no plant; harness kills for pacing)", wr.Phase == LevelPhase.Battle && wr.WaveCount == 30 && wr.WaveIndex == 0, Describe(wr));
            var handleIds = new Dictionary<int, string>();
            var waveSnorkelRows = new List<int>();
            void RecordVisible()
            {
                foreach (var s in Snap(wr))
                {
                    if (s.IsZombie && s.IsAlive)
                    {
                        handleIds[s.Handle] = s.ActorId;
                        if (s.ActorId == "Z_12") waveSnorkelRows.Add(s.Row);
                    }
                }
            }
            var waveSeen = new List<int>(); var lastWave = 0; var wSteps = 0; var captured29 = false; var awardActiveEver = false;
            while (wSteps < 420000 && wr.Phase == LevelPhase.Battle)
            {
                wr.Step(); wSteps++;
                RecordVisible();
                if (Fld<bool>(wr, "_levelAwardActive")) awardActiveEver = true;
                if (wr.WaveIndex != lastWave)
                {
                    lastWave = wr.WaveIndex; waveSeen.Add(lastWave);
                    GD.Print($"R116 KELP WAVE reached={lastWave}/{wr.WaveCount} btick={wr.BattleTick} steps={wSteps} pending={wr.PendingWaveSpawnCount}");
                }
                if (wr.WaveIndex == 30 && !captured29)
                {
                    captured29 = true;
                    var g29 = 0; while (wr.PendingWaveSpawnCount > 0 && g29++ < 8000) { wr.Step(); wSteps++; RecordVisible(); if (Fld<bool>(wr, "_levelAwardActive")) awardActiveEver = true; }
                    var e29 = 0; while (e29++ < 1500 && Snap(wr).Any(s => s.IsZombie && s.IsAlive && s.X >= 730f)) { wr.Step(); wSteps++; RecordVisible(); if (Fld<bool>(wr, "_levelAwardActive")) awardActiveEver = true; }
                    await Shot("wave30_index29_forced_missing");
                    GD.Print($"R116 KELP W30 captured pending={wr.PendingWaveSpawnCount} alive=[{StateCounts(Snap(wr))}]");
                    continue;
                }
                if (wr.WaveIndex > 1 && wr.WaveIndex < 30)
                {
                    // also take one mid-battle screenshot at the first flag wave (w10, budget index 9)
                    if (wr.WaveIndex == 10 && Snap(wr).Any(s => s.IsZombie && s.IsAlive && s.X < 740f) && !File.Exists(Path.Combine(_outDir, _tag + "_wave10_index9_flag.png")))
                        await Shot("wave10_index9_flag");
                }
                KillAliveZombies(wr);
            }
            Check("30 waves triggered sequentially 1..30", wr.WaveIndex == 30 && wr.WaveCount == 30 && waveSeen.Count == 30 && Enumerable.Range(1, 30).SequenceEqual(waveSeen),
                $"waveIndex={wr.WaveIndex} seen=[{string.Join(",", waveSeen)}] steps={wSteps} pending={wr.PendingWaveSpawnCount} phase={wr.Phase}");
            var handlesByWave = Fld<Dictionary<int, List<int>>>(wr, "_waveZombieHandles");
            List<string> TypesForWave(int oneBased)
            {
                var list = handlesByWave[oneBased - 1];
                return list.Select(h => handleIds.TryGetValue(h, out var id) ? id : "MISSING:" + h).ToList();
            }
            var w9Types = TypesForWave(10); var w19Types = TypesForWave(20); var w29Types = TypesForWave(30);
            Check("budget index9 (displayed wave10) forced 4xZOMBIE+FLAG actually spawned",
                w9Types.Count(id => id == "Z_01") >= 4 && w9Types.Count(id => id == "Z_04") == 1 && w9Types.Count >= 6,
                $"count={w9Types.Count} types=[{string.Join(",", w9Types.OrderBy(x => x))}]");
            Check("budget index19 (displayed wave20) forced 7xZOMBIE+FLAG actually spawned (spend 9)",
                w19Types.Count(id => id == "Z_01") >= 7 && w19Types.Count(id => id == "Z_04") == 1 && w19Types.Count >= 10,
                $"count={w19Types.Count} types=[{string.Join(",", w19Types.OrderBy(x => x))}]");
            Check("budget index29 (displayed wave30): forced 8xZOMBIE+FLAG + missing CONEHEAD/POLE_VAULTING/BUCKETHEAD/NEWSPAPER/SNORKEL all actually spawned",
                w29Types.Count(id => id == "Z_01") >= 8 && w29Types.Count(id => id == "Z_04") == 1 &&
                w29Types.Count(id => id == "Z_02") >= 1 && w29Types.Count(id => id == "Z_05") >= 1 && w29Types.Count(id => id == "Z_03") >= 1 &&
                w29Types.Count(id => id == "Z_06") >= 1 && w29Types.Count(id => id == "Z_12") >= 1 && w29Types.Count >= 15,
                $"count={w29Types.Count} types=[{string.Join(",", w29Types.OrderBy(x => x))}] missingMapped={(handlesByWave[29].Count(h => handleIds.ContainsKey(h)) + "/" + handlesByWave[29].Count)}");
            var acat = ActorCatalog.LoadEmbedded();
            var allowed = new HashSet<string>();
            foreach (var legacyId in c34.AllowedZombies.Append("FLAG_ZOMBIE"))
                if (acat.TryGetByLegacyId(legacyId, out var zd)) allowed.Add(zd.Id);
            var allWaveTypes = Enumerable.Range(1, 30).SelectMany(TypesForWave).ToList();
            Check("all 30 waves actual spawn list has only allowed/implemented types and every handle mapped",
                allWaveTypes.All(id => allowed.Contains(id) && CatalogOkay(id)),
                $"types=[{string.Join(",", allWaveTypes.Distinct().OrderBy(x => x))}] allowed=[{string.Join(",", allowed.OrderBy(x => x))}]");
            Check("all SNORKELs spawned by 3-4 wave budgets were on pool water rows only (2 or 3)",
                waveSnorkelRows.Count > 0 && waveSnorkelRows.All(r => r is 2 or 3), $"snorkelRows=[{string.Join(",", waveSnorkelRows.Distinct().OrderBy(x => x))}] samples={waveSnorkelRows.Count}");
            GD.Print($"R116 KELP FINALSTATE wavePhase={wr.Phase} {Describe(wr)} handleIds={handleIds.Count}");
            Check("3-4 no reward: all waves cleared -> CompleteLevel directly to Phase.Won, level-award packet never active",
                wr.Phase == LevelPhase.Won && wr.Definition.Reward is null && !awardActiveEver && !Fld<bool>(wr, "_levelAwardActive") && !Fld<bool>(wr, "_levelAwardLanded") &&
                string.IsNullOrEmpty(Fld<string>(wr, "_levelAwardSeedId")),
                $"phase={wr.Phase} awardEver={awardActiveEver} active={Fld<bool>(wr, "_levelAwardActive")} landed={Fld<bool>(wr, "_levelAwardLanded")} seed='{Fld<string>(wr, "_levelAwardSeedId")}'");
            await Frames(6); // LevelScene._Process persists completion once on the first Won frame
            var persisted = Fld<bool>(waveScene, "_awardCompletionPersisted");
            var savedLevel = Fld<int>(waveScene, "_awardSavedLevel");
            var nextId = Fld<string>(waveScene, "_awardNextLevelId");
            Check("LevelScene persisted 3-4 completion: _awardCompletionPersisted, savedLevel=25, next=3-5",
                persisted && savedLevel == 25 && nextId == "3-5", $"persisted={persisted} savedLevel={savedLevel} next='{nextId}'");
            try
            {
                using var doc = JsonDocument.Parse(File.ReadAllText(_profilePath));
                var root = doc.RootElement;
                var prof = root.TryGetProperty("Profiles", out var profiles) ? profiles[0] : root;
                var unlocks = prof.GetProperty("Unlocks").EnumerateArray().Select(v => v.GetString() ?? "").ToList();
                var level = prof.GetProperty("Level").GetInt32();
                Check("profile on disk: Level=25 (3-5) and Unlocks unchanged (20 pool seeds + SHOVEL, no new award unlock)",
                    level == 25 && unlocks.Count == c34.SeedBank.Chooser!.Pool.Count + 1 && unlocks.Distinct(StringComparer.OrdinalIgnoreCase).Count() == unlocks.Count && unlocks.Contains("TANGLE_KELP") && unlocks.Contains("SHOVEL"),
                    $"level={level} unlockCount={unlocks.Count} path={_profilePath}");
            }
            catch (Exception ex) { Check("profile persisted Level=25 after 3-4", false, ex.Message); }
            Check("next 3-5 is still pending legacy v2 (not routed by completion)",
                !LevelSceneRoute.IsImplemented("3-5", data) && (LevelSceneRoute.GetUnsupportedReason(data.GetLevel(25).Definition, data) ?? "").Contains("schemaVersion 2"),
                LevelSceneRoute.GetUnsupportedReason(data.GetLevel(25).Definition, data) ?? "null");
            // What does the missing-reward completion screen look like? Record it for the report.
            var awardLayer = waveScene.GetType().GetField("_awardScreenLayer", Flags)?.GetValue(waveScene) as CanvasItem;
            GD.Print($"R116 KELP AWARDSCREEN visible={(awardLayer?.Visible ?? false)} rewardNull={wr.Definition.Reward is null} phase={wr.Phase} awardNextRequested={Fld<bool>(waveScene, "_awardNextLevelRequested")} awardLayerType={awardLayer?.GetType().Name ?? "null"}");
            await Shot("after_win_34_no_reward_completion");
            for (var i = 0; i < 220; i++) wr.Step(); // AwardScreen fade 180 ticks (Phase.Won)
            await Frames(3);
            await Shot("after_win_34_level_complete_no_award_page");
            Check("missing-reward completion did not request NEXT or crash; AwardScreen layer state recorded above",
                !Fld<bool>(waveScene, "_awardNextLevelRequested") && GodotObject.IsInstanceValid(waveScene) && wr.Phase == LevelPhase.Won,
                $"nextRequested={Fld<bool>(waveScene, "_awardNextLevelRequested")} awardLayerVisible={awardLayer?.Visible ?? false}");
            waveScene.QueueFree(); await Frames(3); waveScene = null;
            // Reload from the persisted profile: the pending 3-5 LevelScene must show the rebuild page safely.
            OS.SetEnvironment("PVZ_PROFILE_PATH", _profilePath);
            (pendingScene, _) = await BootAsync("3-5");
            Check("fresh LevelScene for next=3-5 after reload: _notMigrated rebuild page, no crash", Fld<bool>(pendingScene, "_notMigrated") && pendingScene.IsInsideTree(), $"notMigrated={Fld<bool>(pendingScene, "_notMigrated")}");
            await Frames(4); await Shot("next_35_pending_rebuild_page");
            pendingScene.QueueFree(); await Frames(3); pendingScene = null;

            // ==================================================== E. 3-1..3-3 pool regressions
            var c31 = data.GetLevel(21).Definition; var c32 = data.GetLevel(22).Definition; var c33 = data.GetLevel(23).Definition;
            OS.SetEnvironment("PVZ_PROFILE_PATH", WriteProfile("r116_kelp_r31_" + _tag, 21, c31.SeedBank.Chooser!.Pool));
            (reg31, var r31) = await BootAsync("3-1");
            guard = 0; while (r31.Phase != LevelPhase.Chooser && r31.Phase != LevelPhase.Battle && guard++ < 100000) r31.Step();
            Check("3-1 still routes: chooser pool17 without TANGLE_KELP/SQUASH/THREEPEATER",
                r31.Phase == LevelPhase.Chooser && r31.ChooserPoolSeedIds.Count == 17 && !r31.ChooserPoolSeedIds.Contains("TANGLE_KELP") && !r31.ChooserPoolSeedIds.Contains("SQUASH") && !r31.ChooserPoolSeedIds.Contains("THREEPEATER"),
                $"phase={r31.Phase} count={r31.ChooserPoolSeedIds.Count}");
            await ConfirmChooserAndBattle(reg31, r31, new[] { "PEASHOOTER", "SUNFLOWER", "CHERRY_BOMB", "WALL_NUT", "LILY_PAD", "POTATO_MINE" });
            SetFld(r31, "_battleSun", 5000);
            var regLily = r31.TryPlant(Slot(r31, "LILY_PAD"), 2, 2); var regTop = r31.TryPlant(Slot(r31, "PEASHOOTER"), 2, 2);
            Check("3-1 pool regression: Battle reached, LilyPad then Peashooter on same water cell still works",
                r31.Phase == LevelPhase.Battle && regLily && regTop && Snap(r31).Count(s => s.IsPlant && s.IsAlive && s.Row == 2 && s.X == 200) == 2,
                $"phase={r31.Phase} lily={regLily} top={regTop} cell={Snap(r31).Count(s => s.IsPlant && s.IsAlive && s.Row == 2 && s.X == 200)}");
            await Shot("regression_31_pool_battle");
            reg31.QueueFree(); await Frames(3); reg31 = null;

            OS.SetEnvironment("PVZ_PROFILE_PATH", WriteProfile("r116_kelp_r32_" + _tag, 22, c32.SeedBank.Chooser!.Pool));
            (reg32, var r32) = await BootAsync("3-2");
            guard = 0; while (r32.Phase != LevelPhase.Chooser && r32.Phase != LevelPhase.Battle && guard++ < 100000) r32.Step();
            Check("3-2 still routes: chooser pool18 ending SQUASH without THREEPEATER/TANGLE_KELP",
                r32.Phase == LevelPhase.Chooser && r32.ChooserPoolSeedIds.Count == 18 && r32.ChooserPoolSeedIds[^1] == "SQUASH" && !r32.ChooserPoolSeedIds.Contains("THREEPEATER") && !r32.ChooserPoolSeedIds.Contains("TANGLE_KELP"),
                $"phase={r32.Phase} count={r32.ChooserPoolSeedIds.Count}");
            await ConfirmChooserAndBattle(reg32, r32, new[] { "PEASHOOTER", "SUNFLOWER", "LILY_PAD", "SQUASH", "WALL_NUT", "CHERRY_BOMB" });
            SetFld(r32, "_battleSun", 5000);
            var regSquash = r32.TryPlant(Slot(r32, "SQUASH"), 4, 4);
            guard = 0; while (guard++ < 30 && !Snap(r32).Any(s => s.IsPlant && s.IsAlive && s.ActorId == "P_18" && s.Row == 4)) r32.Step();
            var regSquashSnap = Snap(r32).FirstOrDefault(s => s.IsPlant && s.IsAlive && s.ActorId == "P_18" && s.Row == 4);
            Check("3-2 pool regression: Battle reached, SQUASH plants on land and its state machine is alive (State=0 idle)",
                regSquash && regSquashSnap.Handle != 0 && StateOf(r32, regSquashSnap.Handle)?.State == SquashComponent.StateNotReady,
                $"phase={r32.Phase} planted={regSquash} handle={regSquashSnap.Handle} state={StateOf(r32, regSquashSnap.Handle)?.State}");
            await Shot("regression_32_pool_squash");
            reg32.QueueFree(); await Frames(3); reg32 = null;

            OS.SetEnvironment("PVZ_PROFILE_PATH", WriteProfile("r116_kelp_r33_" + _tag, 23, c33.SeedBank.Chooser!.Pool));
            (reg33, var r33) = await BootAsync("3-3");
            guard = 0; while (r33.Phase != LevelPhase.Chooser && r33.Phase != LevelPhase.Battle && guard++ < 100000) r33.Step();
            Check("3-3 still routes: chooser pool19 ending THREEPEATER without TANGLE_KELP",
                r33.Phase == LevelPhase.Chooser && r33.ChooserPoolSeedIds.Count == 19 && r33.ChooserPoolSeedIds[^1] == "THREEPEATER" && !r33.ChooserPoolSeedIds.Contains("TANGLE_KELP"),
                $"phase={r33.Phase} count={r33.ChooserPoolSeedIds.Count}");
            await ConfirmChooserAndBattle(reg33, r33, new[] { "PEASHOOTER", "SUNFLOWER", "LILY_PAD", "THREEPEATER", "SQUASH", "WALL_NUT" });
            var (r33Sn, r33SnState) = SpawnAt(reg33, r33, "Z_12", 760f, 2);
            guard = 0; while (guard++ < 1400 && r33SnState!.SnorkelPhase == SnorkelPhase.Walking) r33.Step();
            guard = 0; while (guard++ < 400 && r33SnState!.SnorkelPhase != SnorkelPhase.WalkingInPool) r33.Step();
            Check("3-3 pool regression: Snorkel still dives and submerges (WalkingInPool, InPool, Submerged)",
                r33Sn != 0 && r33SnState!.SnorkelPhase == SnorkelPhase.WalkingInPool && r33SnState.InPool && r33SnState.Phase == ActorPhase.Submerged,
                $"phase={r33SnState?.Phase} snorkel={r33SnState?.SnorkelPhase} inPool={r33SnState?.InPool} x={F(r33SnState?.X ?? 0f)}");
            await Shot("regression_33_pool_snorkel_swim");
            reg33.QueueFree(); await Frames(3); reg33 = null;
        }
        catch (Exception ex)
        {
            _failed++;
            GD.PrintErr("R116 KELP EXCEPTION " + ex);
        }
        finally
        {
            Engine.TimeScale = 1.0;
            foreach (var s in new[] { scene, boundaryScene, vaultScene, waveScene, reg31, reg32, reg33, pendingScene })
            {
                try { if (s != null && GodotObject.IsInstanceValid(s)) { s.QueueFree(); await Frames(2); } } catch { }
            }
            GD.Print($"R116 KELP SUMMARY tag={_tag} pass={_passed} fail={_failed} seed={_seed} tagResolution={DisplayServer.WindowGetSize()}");
            GetTree().Quit(_failed == 0 ? 0 : 1);
        }
    }
}
