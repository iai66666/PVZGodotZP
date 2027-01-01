using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.Presentation.Actors;

namespace PVZGodotZP.Level;

/// <summary>
/// v1.1.10 I,Zombie plant animation (Actors side). Runs from the clean 1-1 selftest end and
/// rebuilds the real production runtime on izombie-1/5/7 via ResolveLevel + RebuildActorsAndRuntime
/// (no injected state). Verifies that the 1051 logic keeps running under IZ (Squash
/// look/pre-launch/rising/falling/done-falling; Peashooter shooting and return to idle; Cactus
/// rising/shot/lowering; Magnet suck/charge/ready; Chomper bite/chew/swallow) while the
/// presentation holds the IZ zero-rate points (PlayIdleAnim, HIGH idlehigh, Chomper chew,
/// Magnet nonactive_idle2/idle) and the Walker brain meal emits the 0.14/0.68 chew timed
/// events (chomp cue + TransparentCounter=max(25) decays per tick, never a constant flash).
/// The original 1-1 fields are restored and rebuilt in finally.</summary>
public partial class LevelScene
{
    private static ActorInstance? IzV1110Plant(ActorSceneBridge scene, string legacyId)
    {
        foreach (var snapshot in scene.SnapshotActors())
        {
            if (!snapshot.IsPlant || !snapshot.IsAlive) continue;
            var state = scene.TryGetActorState(snapshot.Handle);
            if (state is not null &&
                string.Equals(state.Definition.LegacyId, legacyId, StringComparison.OrdinalIgnoreCase))
                return state;
        }
        return null;
    }

    private static PlantActor? IzV1110Visual(ActorSceneBridge scene, int handle)
    {
        var actors = typeof(ActorSceneBridge)
            .GetField("_actors", BindingFlags.Instance | BindingFlags.NonPublic)?
            .GetValue(scene) as IDictionary;
        if (actors is null) return null;
        foreach (DictionaryEntry entry in actors)
            if (Convert.ToInt64(entry.Key) == handle)
                return entry.Value as PlantActor;
        return null;
    }

    private static bool IzV1110Wait(LevelRuntime rt, Func<bool> ready, int maxTicks)
    {
        for (var i = 0; i < maxTicks; i++)
        {
            if (ready()) return true;
            rt.Step();
        }
        return ready();
    }

    private static void IzV1110KillZombies(ActorSceneBridge scene, LevelRuntime rt)
    {
        if (scene is not IActorCombatBridge combat) return;
        foreach (var snapshot in scene.SnapshotActors().ToArray())
            if (snapshot.IsZombie && snapshot.IsAlive)
                combat.ApplyDamageToActor(snapshot.Handle, 1_000_000, DamageKind.Normal);
        rt.Step();
    }

    private static int IzV1110ZombieCount(ActorSceneBridge scene) =>
        scene.SnapshotActors().Count(s => s.IsZombie && s.IsAlive);

    private int IzV1110CueCount(string cue)
    {
        var n = 0;
        foreach (var c in _audio.CueLog)
            if (string.Equals(c, cue, StringComparison.Ordinal)) n++;
        return n;
    }

    private void RunIzPlantsV1110SelfTests()
    {
        GD.Print("LEVEL IZ PLANTS V1110 SELFTEST begin");
        var prevDefinition = _definition;
        var prevPlan = _plan;
        var prevLevelId = _levelId;
        var prevResume = _pendingResume;
        var prevChooserSelection = _chooserSelection.ToList();
        var prevChooserPolicy = _chooserPolicyOverride;
        try
        {
            IzV1110LoadLevel("izombie-1", IzV1110CheckIz1);
            IzV1110LoadLevel("izombie-5", IzV1110CheckIz5);
            IzV1110LoadLevel("izombie-7", IzV1110CheckIz7);
        }
        finally
        {
            _definition = prevDefinition;
            _plan = prevPlan;
            _levelId = prevLevelId;
            _pendingResume = prevResume;
            _chooserSelection.Clear();
            _chooserSelection.AddRange(prevChooserSelection);
            _chooserPolicyOverride = prevChooserPolicy;
            RebuildActorsAndRuntime();
            if (_runtime is not null) _runtime.AutoDemo = false;
        }
        GD.Print($"LEVEL IZ PLANTS V1110 SELFTEST done passes={_selftestPasses} failures={_selftestFailures}");
    }

    private void IzV1110LoadLevel(string levelId, Action<LevelRuntime, ActorSceneBridge> check)
    {
        var level = ResolveLevel(levelId);
        _definition = level.Definition;
        _levelId = level.Id;
        _plan = LevelInterpreter.Interpret(_definition, _data);
        _pendingResume = null;
        _chooserSelection.Clear();
        _chooserPolicyOverride = string.Empty;
        RebuildActorsAndRuntime();
        var rt = _runtime!;
        rt.AutoDemo = false;
        if (rt.Phase != LevelPhase.Battle)
            rt.SeekTo(rt.BattleStartTick + 5);
        var scene = _bridge as ActorSceneBridge;
        Check($"v1110 iz plants {levelId}: production-pipeline fixture reaches IZ Battle with placed plants",
            scene is not null && rt.Phase == LevelPhase.Battle && rt.IZombieActive && rt.IZombiePlantsSpawned > 0);
        if (scene is null || rt.Phase != LevelPhase.Battle) return;
        check(rt, scene);
    }

    private void IzV1110CheckIz1(LevelRuntime rt, ActorSceneBridge scene)
    {
        // ---- IZ setup marker: every live plant is flagged is-IZ and has blink countdown 0 ----
        var livePlants = scene.SnapshotActors().Where(s => s.IsPlant && s.IsAlive).ToList();
        var marked = 0;
        var blinkZero = 0;
        var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var snap in livePlants)
        {
            var st = scene.TryGetActorState(snap.Handle);
            if (st is null) continue;
            if (st.IZombieFrozenAnimation) marked++;
            if (st.PlantBlink is { Countdown: 0 }) blinkZero++;
            if (!string.IsNullOrEmpty(st.Definition.LegacyId)) ids.Add(st.Definition.LegacyId);
        }
        Check("v1110 iz plants iz1: every live plant is marked is-IZ and has blink countdown 0 (IZombieSetupPlant)",
            livePlants.Count > 0 && marked == livePlants.Count && blinkZero == livePlants.Count);
        Check("v1110 iz plants iz1: layout includes SQUASH, PEASHOOTER, SNOW_PEA, SUNFLOWER",
            ids.Contains("SQUASH") && ids.Contains("PEASHOOTER") && ids.Contains("SNOW_PEA") && ids.Contains("SUNFLOWER"));

        // ---- SQUASH: Look -> PreLaunch -> Rising -> Falling -> DoneFalling (squish hold) ----
        var squash = IzV1110Plant(scene, "SQUASH");
        Check("v1110 iz plants iz1 squash: live SQUASH with component starts NOTREADY",
            squash is not null && squash.GetComponent<SquashComponent>() is not null &&
            squash.State == SquashComponent.StateNotReady);
        if (squash is not null)
        {
            var h = (int)squash.Handle;
            var before = new HashSet<int>(scene.SnapshotActors().Where(s => s.IsZombie).Select(s => s.Handle));
            var spawned = rt.SpawnZombieAtForTest("Z_03", squash.X + 35f, squash.Row);
            var zombieHandle = 0;
            foreach (var s in scene.SnapshotActors())
                if (s.IsZombie && !before.Contains(s.Handle)) { zombieHandle = s.Handle; break; }
            var order = new List<int>();
            var clips = new Dictionary<int, HashSet<string>>();
            var damageApplied = false;
            var doneStart = -1;
            var removedAt = -1;
            var doneCursorSettled = float.NaN;
            var doneCursorEnd = float.NaN;
            for (var i = 0; i < 620; i++)
            {
                rt.Step();
                var st = scene.TryGetActorState(h);
                if (st is null) { removedAt = i; break; }
                if (!order.Contains(st.State)) order.Add(st.State);
                if (st.SquashDamageApplied) damageApplied = true;
                var body = IzV1110Visual(scene, h)?.Sprite?.Body;
                if (body?.CurrentAnimation?.Name is { Length: > 0 } clip)
                {
                    if (!clips.TryGetValue(st.State, out var set))
                        clips[st.State] = set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    set.Add(clip);
                }
                if (st.State == SquashComponent.StateDoneFalling)
                {
                    if (doneStart < 0) doneStart = i;
                    if (body is not null)
                    {
                        if (i == doneStart + 45) doneCursorSettled = body.Cursor;
                        doneCursorEnd = body.Cursor;
                    }
                }
            }
            bool HasClip(int state, params string[] names) =>
                clips.TryGetValue(state, out var set) && names.Any(set.Contains);
            var wantOrder = new[] { 1, 2, 3, 4, 5 };
            var doneTicks = removedAt >= 0 && doneStart >= 0 ? removedAt - doneStart : -1;
            var zombieDead = zombieHandle != 0 && scene.TryGetActorState(zombieHandle) is not { IsAlive: true };
            Check("v1110 iz plants iz1 squash: IZ does not freeze target look/jump: Look(1)→PreLaunch(2)→Rising(3)→Falling(4)→DoneFalling(5)",
                spawned && order.SequenceEqual(wantOrder));
            Check("v1110 iz plants iz1 squash: presentation clips are anim_look*/anim_jumpup/anim_jumpdown",
                HasClip(1, "anim_lookleft", "anim_lookright") && HasClip(2, "anim_jumpup") &&
                HasClip(3, "anim_jumpup") && HasClip(4, "anim_jumpdown") && HasClip(5, "anim_jumpdown"));
            Check("v1110 iz plants iz1 squash: 1800 damage lands on the buckethead (SquashDamageApplied, target dead)",
                damageApplied && squash.SquashHitCount > 0 && zombieDead);
            GD.Print($"V1110 squash doneTicks={doneTicks} doneStart={doneStart} removedAt={removedAt} cursorSettled={doneCursorSettled:F3} cursorEnd={doneCursorEnd:F3}");
            Check("v1110 iz plants iz1 squash: DoneFalling holds the squished jumpdown last frame ~100 ticks then removes",
                doneTicks >= 95 && doneTicks <= 115 && !float.IsNaN(doneCursorSettled) &&
                MathF.Abs(doneCursorEnd - doneCursorSettled) < 1e-4f);
            IzV1110KillZombies(scene, rt);
        }

        // ---- PEASHOOTER: shot clip runs, then idle returns at IZ speed 0 (eyes open) ----
        var pea = IzV1110Plant(scene, "PEASHOOTER");
        Check("v1110 iz plants iz1 peashooter: live PEASHOOTER with shooter component",
            pea is not null && pea.GetComponent<ShooterComponent>() is not null);
        if (pea is not null)
        {
            var h = (int)pea.Handle;
            var spawned = rt.SpawnZombieAtForTest("Z_03", pea.X + 150f, pea.Row);
            var sawShot = false;
            var sawShootingHead = false;
            var shotEnded = false;
            var guard = 0;
            while (guard++ < 500)
            {
                rt.Step();
                var st = scene.TryGetActorState(h);
                if (st is null) break;
                if (st.ShotActive)
                {
                    sawShot = true;
                    var headName = IzV1110Visual(scene, h)?.Sprite?.Head?.CurrentAnimation?.Name;
                    if (string.Equals(headName, "anim_shooting", StringComparison.OrdinalIgnoreCase))
                        sawShootingHead = true;
                }
                else if (sawShot)
                {
                    shotEnded = true;
                    break;
                }
            }
            if (shotEnded)
            {
                // Headless selftest blocks the SceneTree (no render frames). The one-shot head
                // clip is seek-driven on ShotTick and its last cursor is 0.9999; the real window
                // finishes it in the next ActorSprite._Process render frame (_shootPlaying=false ->
                // PlayIdle), then the next plant tick re-applies the IZ idle rate 0. Emulate that
                // single render-frame tail here so the idle/eye assertion is meaningful headless.
                var flushSprite = IzV1110Visual(scene, h)?.Sprite;
                if (flushSprite?.Head is { } shootHead)
                {
                    GD.Print($"V1110 peashooter flush before: clip={shootHead.CurrentAnimation?.Name} playing={shootHead.IsPlaying} paused?={shootHead.IsFrozen} cursor={shootHead.Cursor:F3} speed={shootHead.Speed:F3} finished={shootHead.IsFinished}");
                    for (var i = 0; i < 100 && !shootHead.IsFinished; i++) shootHead.Advance(0.02f);
                    GD.Print($"V1110 peashooter flush afterAdvance: clip={shootHead.CurrentAnimation?.Name} cursor={shootHead.Cursor:F3} finished={shootHead.IsFinished}");
                    flushSprite._Process(1.0 / 60.0);
                    GD.Print($"V1110 peashooter flush afterProcess: clip={shootHead.CurrentAnimation?.Name} speed={shootHead.Speed:F3} finished={shootHead.IsFinished}");
                }
                rt.Step();
                rt.Step();
            }
            var stAfter = scene.TryGetActorState(h);
            var visual = IzV1110Visual(scene, h);
            var body = visual?.Sprite?.Body;
            var head = visual?.Sprite?.Head;
            GD.Print($"V1110 peashooter after shot: shot={sawShot} headShoot={sawShootingHead} ended={shotEnded} body={body?.CurrentAnimation?.Name}/{body?.Speed:F3} head={head?.CurrentAnimation?.Name}/{head?.Speed:F3} auto={(head?.AutoAdvance)} finished={(head?.IsFinished)}");
            Check("v1110 iz plants iz1 peashooter: ShotActive runs with head anim_shooting and completes",
                spawned && sawShot && sawShootingHead && shotEnded && stAfter is { ShotActive: false });
            Check("v1110 iz plants iz1 peashooter: after the shot body=anim_idle and head=anim_head_idle (eyes open), both held at IZ speed 0",
                body?.CurrentAnimation?.Name == "anim_idle" &&
                head?.CurrentAnimation?.Name == "anim_head_idle" &&
                body is not null && MathF.Abs(body.Speed) < 1e-4f &&
                head is not null && MathF.Abs(head.Speed) < 1e-4f);
            IzV1110KillZombies(scene, rt);
        }

        // ---- BRAIN (pure): no plant target, zombie at the brain eats HP on the 4-tick beat and
        //      the 0.14/0.68 chew timed events pulse TransparentCounter=max(,25) then decay --
        var brain = rt.IZombieBrains.FirstOrDefault(b => b.Alive && b.Row == 2) ??
                    rt.IZombieBrains.FirstOrDefault(b => b.Alive);
        Check("v1110 iz plants iz1 brain: a live brain exists on the board", brain is not null);
        if (brain is not null)
        {
            var chompBefore = IzV1110CueCount("chomp");
            var counterStart = brain.Counter;
            var before = new HashSet<int>(scene.SnapshotActors().Where(s => s.IsZombie).Select(s => s.Handle));
            // X=-5: rect.x=15<=20 (brain target) but the truncated attack span [15,65] vs the
            // col-0 plant rect [50,110] overlaps only 15<20, so TryGetPlantTarget is false.
            var spawned = rt.SpawnZombieAtForTest("Z_01", -5f, brain.Row);
            var zombieHandle = 0;
            foreach (var s in scene.SnapshotActors())
                if (s.IsZombie && !before.Contains(s.Handle)) { zombieHandle = s.Handle; break; }
            var pulses = 0;
            var sawDecay = false;
            var sawZeroAfterPulse = false;
            var peak = 0;
            var prev = 0;
            var plantTargetAtStart = zombieHandle != 0 && scene.TryGetActorState(zombieHandle) is { } z0 &&
                                   scene.TryGetPlantTarget(z0, out _);
            for (var i = 0; i < 96 && brain.Alive; i++)
            {
                rt.Step();
                var cur = brain.TransparentCounter;
                // UpdateBattle order: Bridge.Tick (chew event arms 25) -> TickModeBattle ->
                // TickIZombieBrains decrements the same tick, so the observed peak is 24.
                if (cur > prev) pulses++;
                peak = Math.Max(peak, cur);
                if (pulses > 0 && cur > 0 && cur < peak) sawDecay = true;
                if (pulses > 0 && prev > 0 && cur == 0) sawZeroAfterPulse = true;
                prev = cur;
            }
            var chompAfter = IzV1110CueCount("chomp");
            GD.Print($"V1110 brain pure: spawned={spawned} plantTarget={plantTargetAtStart} counter={counterStart}->{brain.Counter} pulses={pulses} peak={peak} decay={sawDecay} zeroAfter={sawZeroAfterPulse} chomp+={chompAfter - chompBefore}");
            Check("v1110 iz plants iz1 brain: zombie at the brain (no plant target) eats on the 4-tick beat and drops brain HP",
                spawned && !plantTargetAtStart && counterStart == 70 && brain.Counter < counterStart && brain.Alive);
            Check("v1110 iz plants iz1 brain: chew timed events (0.14/0.68) arm TransparentCounter (25 then same-tick decay) and it decays per tick (not a constant flash)",
                pulses >= 2 && peak >= 24 && sawDecay && sawZeroAfterPulse);
            Check("v1110 iz plants iz1 brain: chew timed events play chomp (no plant target), never a plant chew flash",
                chompAfter - chompBefore >= 2);
            IzV1110KillZombies(scene, rt);
        }

        // ---- BRAIN priority: 1051 AnimateChewSound uses the PLANT sound while AnimateChewEffect
        //      checks IZombieGetBrainTarget FIRST. Hold a zombie in the attacking pose at X=-0.5
        //      on a row with a col-0 plant: truncated attack span [20,70] vs plant rect [50,110]
        //      overlaps 20 -> plant chew target; rect.x=19.5<=20 -> brain target too. The plant
        //      loses HP, the brain keeps 70 HP, the sound is the plant cue, and the brain flashes.
        var pairPlant = (ActorInstance?)null;
        var pairBrain = (IZombieBrainRuntime?)null;
        foreach (var snap in scene.SnapshotActors())
        {
            if (!snap.IsPlant || !snap.IsAlive) continue;
            var st = scene.TryGetActorState(snap.Handle);
            if (st is null || MathF.Abs(st.X - 40f) > 1f || !st.CanBeEaten) continue;
            var b = rt.IZombieBrains.FirstOrDefault(x => x.Alive && x.Row == st.Row);
            if (b is null) continue;
            pairPlant = st;
            pairBrain = b;
            break;
        }
        Check("v1110 iz plants iz1 brain priority: a chewable col-0 plant and live brain share a row",
            pairPlant is not null && pairBrain is not null);
        if (pairPlant is not null && pairBrain is not null)
        {
            var bBefore = new HashSet<int>(scene.SnapshotActors().Where(s => s.IsZombie).Select(s => s.Handle));
            var spawned = rt.SpawnZombieAtForTest("Z_01", -0.5f, pairPlant.Row);
            var zombieHandle = 0;
            foreach (var s in scene.SnapshotActors())
                if (s.IsZombie && !bBefore.Contains(s.Handle)) { zombieHandle = s.Handle; break; }
            var z = zombieHandle != 0 ? scene.TryGetActorState(zombieHandle) : null;
            var bothTargets = z is not null && scene.TryGetPlantTarget(z, out var pairTarget) &&
                              pairTarget.Handle == pairPlant.Handle && rt.IZombieBrainInReach(z);
            var brainHpBefore = pairBrain.Counter;
            var plantHpBefore = pairPlant.Health;
            var cueName = pairPlant.Definition.ChewFeedback?.SoundCue is { Length: > 0 } sc ? sc : "chomp";
            var cueBefore = IzV1110CueCount(cueName);
            if (z is not null && bothTargets)
            {
                // Test fixture: put the walker into the genuine StartEating pose without moving it
                // off X=-0.5 (the exact 1051 overlap point of plant chew rect and brain target).
                z.Phase = ActorPhase.Attacking;
                z.EatingActive = true;
                z.EatRestartPending = false;
                z.EatAnimTime = 0f;
                z.EatAnimLastTime = -1f;
                z.WalkDeltaX = 0f;
            }
            var pulses = 0;
            var prev = 0;
            for (var i = 0; i < 96 && z is not null && bothTargets; i++)
            {
                rt.Step();
                var cur = pairBrain.TransparentCounter;
                if (cur > prev) pulses++;
                prev = cur;
            }
            var cueAfter = IzV1110CueCount(cueName);
            GD.Print($"V1110 brain priority: both={bothTargets} plant={pairPlant.Definition.LegacyId} hp={plantHpBefore}->{pairPlant.Health} brainHp={brainHpBefore}->{pairBrain.Counter} pulses={pulses} cue={cueName}+{cueAfter - cueBefore}");
            Check("v1110 iz plants iz1 brain priority: plant chew target and brain target both present at X=-0.5 (col-0 truncated overlap)",
                bothTargets);
            Check("v1110 iz plants iz1 brain priority: 1051 AnimateChewEffect flashes the brain even while a plant target exists; plant takes the bite, brain HP stays",
                pairPlant.Health < plantHpBefore && pairBrain.Counter == brainHpBefore && pulses >= 2);
            Check("v1110 iz plants iz1 brain priority: the sound stays the plant cue (AnimateChewSound uses FindPlantTarget)",
                cueAfter - cueBefore >= 2);
            IzV1110KillZombies(scene, rt);
        }
    }

    private void IzV1110CheckIz5(LevelRuntime rt, ActorSceneBridge scene)
    {
        // ---- CACTUS: LOW -> RISING (12fps) -> HIGH -> shot -> HIGH idle held 0 -> LOWERING -> LOW ----
        var cactus = IzV1110Plant(scene, "CACTUS");
        Check("v1110 iz plants iz5 cactus: live CACTUS with component starts LOW",
            cactus is not null && cactus.GetComponent<CactusComponent>() is not null &&
            cactus.State == CactusComponent.StateLow);
        if (cactus is not null)
        {
            var h = (int)cactus.Handle;
            var transitionRate = cactus.Definition.Cactus?.TransitionRateFps ?? 12f;
            // 1051 Cactus PRIMARY (HIGH / rise trigger) uses GetDamageRangeFlags=2 (DAMAGES_FLYING):
            // ground zombies keep the plant LOW (secondary/ground shots); only a FLYING target makes
            // it rise. Spawn two Balloon zombies (Z_17): the near one may pop on the first high shot,
            // the far one keeps the HIGH target alive so the held anim_idlehigh is observable.
            var spawnedA = rt.SpawnZombieAtForTest("Z_17", cactus.X + 150f, cactus.Row);
            var spawnedB = rt.SpawnZombieAtForTest("Z_17", cactus.X + 400f, cactus.Row);
            IzV1110Wait(rt, () => cactus.State != CactusComponent.StateLow, 20);
            var riseVisual = IzV1110Visual(scene, h)?.Sprite?.Body;
            var riseClip = riseVisual?.CurrentAnimation?.Name == "anim_rise";
            var riseSpeedPositive = (riseVisual?.Speed ?? 0f) > 0.01f;
            var riseCursorA = riseVisual?.Cursor ?? float.NaN;
            for (var i = 0; i < 6; i++) rt.Step();
            var riseVisual2 = IzV1110Visual(scene, h)?.Sprite?.Body;
            var riseCursorMoved = !float.IsNaN(riseCursorA) && (riseVisual2?.Cursor ?? riseCursorA) > riseCursorA + 1e-5f;
            GD.Print($"V1110 cactus rise: spawnA={spawnedA} spawnB={spawnedB} state={cactus.State} clip={riseVisual?.CurrentAnimation?.Name} speed={riseVisual?.Speed:F3} cursor={riseCursorA:F3}->{riseVisual2?.Cursor:F3} bodyRate={cactus.BodyAnimationRateFps}");
            Check("v1110 iz plants iz5 cactus: LOW→RISING on a flying target; anim_rise @12fps advances in IZ (transition not frozen)",
                spawnedA && spawnedB && cactus.State == CactusComponent.StateRising && riseClip && riseSpeedPositive &&
                riseCursorMoved && MathF.Abs(cactus.BodyAnimationRateFps - transitionRate) < 0.01f);
            IzV1110Wait(rt, () => cactus.State != CactusComponent.StateRising, 220);
            Check("v1110 iz plants iz5 cactus: RISING→HIGH", cactus.State == CactusComponent.StateHigh);
            IzV1110Wait(rt, () => cactus.ShotActive, 12);
            var shotStarted = cactus.State == CactusComponent.StateHigh && cactus.ShotActive;
            var shotClipSeen = false;
            var guard = 0;
            while (guard++ < 80)
            {
                var shotVisual = IzV1110Visual(scene, h)?.Sprite?.Body;
                if (shotVisual?.CurrentAnimation?.Name == "anim_shootinghigh") shotClipSeen = true;
                if (!cactus.ShotActive) break;
                rt.Step();
            }
            rt.Step();
            rt.Step();
            var idleVisual = IzV1110Visual(scene, h)?.Sprite?.Body;
            GD.Print($"V1110 cactus high idle: shotStarted={shotStarted} shotClip={shotClipSeen} shotActive={cactus.ShotActive} state={cactus.State} bodyRate={cactus.BodyAnimationRateFps} clip={idleVisual?.CurrentAnimation?.Name} speed={idleVisual?.Speed:F3}");
            Check("v1110 iz plants iz5 cactus: HIGH shot plays anim_shootinghigh, then HIGH idle anim_idlehigh is held at IZ speed 0",
                shotStarted && shotClipSeen && !cactus.ShotActive && cactus.State == CactusComponent.StateHigh &&
                MathF.Abs(cactus.BodyAnimationRateFps) < 1e-4f &&
                idleVisual?.CurrentAnimation?.Name == "anim_idlehigh" && MathF.Abs(idleVisual.Speed) < 1e-4f);
            IzV1110KillZombies(scene, rt);
            IzV1110Wait(rt, () => cactus.State != CactusComponent.StateHigh, 8);
            var lowerVisual = IzV1110Visual(scene, h)?.Sprite?.Body;
            var lowerClip = lowerVisual?.CurrentAnimation?.Name == "anim_lower";
            var lowerSpeedPositive = (lowerVisual?.Speed ?? 0f) > 0.01f;
            var lowerCursorA = lowerVisual?.Cursor ?? float.NaN;
            for (var i = 0; i < 5; i++) rt.Step();
            var lowerVisual2 = IzV1110Visual(scene, h)?.Sprite?.Body;
            var lowerCursorMoved = !float.IsNaN(lowerCursorA) && (lowerVisual2?.Cursor ?? lowerCursorA) > lowerCursorA + 1e-5f;
            GD.Print($"V1110 cactus lower: state={cactus.State} clip={lowerVisual?.CurrentAnimation?.Name} speed={lowerVisual?.Speed:F3} cursor={lowerCursorA:F3}->{lowerVisual2?.Cursor:F3} bodyRate={cactus.BodyAnimationRateFps}");
            Check("v1110 iz plants iz5 cactus: HIGH→LOWERING anim_lower @12fps advances in IZ",
                cactus.State == CactusComponent.StateLowering && lowerClip && lowerSpeedPositive && lowerCursorMoved &&
                MathF.Abs(cactus.BodyAnimationRateFps - transitionRate) < 0.01f);
            IzV1110Wait(rt, () => cactus.State != CactusComponent.StateLowering, 160);
            rt.Step();
            rt.Step();
            var lowVisual = IzV1110Visual(scene, h)?.Sprite?.Body;
            Check("v1110 iz plants iz5 cactus: LOWERING→LOW returns anim_idle held at IZ speed 0",
                cactus.State == CactusComponent.StateLow && MathF.Abs(cactus.BodyAnimationRateFps) < 1e-4f &&
                lowVisual?.CurrentAnimation?.Name == "anim_idle" && MathF.Abs(lowVisual.Speed) < 1e-4f);
            // LOW posture keeps shooting GROUND zombies with the secondary anim_shooting clip.
            // Use an ordinary Z_01 here (not a Gargantuar): a Gargantuar can reach and smash
            // plants on its row within the remaining fixture time, which would squish the
            // Magnet-shroom before the next subtest. Z_01 survives one low shot and stays far.
            var lowSpawn = rt.SpawnZombieAtForTest("Z_01", cactus.X + 150f, cactus.Row);
            var lowShotSeen = false;
            var lowShotClip = false;
            for (var i = 0; i < 220; i++)
            {
                if (cactus.ShotActive && cactus.State == CactusComponent.StateLow)
                {
                    var lowBody = IzV1110Visual(scene, h)?.Sprite?.Body;
                    lowShotSeen = true;
                    lowShotClip = lowBody?.CurrentAnimation?.Name == "anim_shooting";
                    break;
                }
                if (cactus.State != CactusComponent.StateLow) break;
                rt.Step();
            }
            for (var i = 0; i < 90 && cactus.ShotActive; i++) rt.Step();
            rt.Step();
            rt.Step();
            var lowAfter = IzV1110Visual(scene, h)?.Sprite?.Body;
            Check("v1110 iz plants iz5 cactus: LOW ground target (secondary) fires anim_shooting and returns to LOW anim_idle at IZ speed 0",
                lowSpawn && lowShotSeen && lowShotClip && cactus.State == CactusComponent.StateLow &&
                MathF.Abs(cactus.BodyAnimationRateFps) < 1e-4f &&
                lowAfter?.CurrentAnimation?.Name == "anim_idle" && MathF.Abs(lowAfter.Speed) < 1e-4f);
        }
        IzV1110KillZombies(scene, rt);

        // ---- MAGNET-SHROOM: SUCKING anim_shooting advances -> CHARGING held -> READY idle held ----
        var magnet = IzV1110Plant(scene, "MAGNET_SHROOM");
        Check("v1110 iz plants iz5 magnet: live MAGNET_SHROOM with component",
            magnet is not null && magnet.GetComponent<MagnetShroomComponent>() is not null);
        if (magnet is not null)
        {
            var h = (int)magnet.Handle;
            var initialVisual = IzV1110Visual(scene, h)?.Sprite?.Body;
            Check("v1110 iz plants iz5 magnet: initial idle body anim_idle is held at IZ speed 0",
                initialVisual?.CurrentAnimation?.Name == "anim_idle" && MathF.Abs(initialVisual.Speed) < 1e-4f);
            var spawned = rt.SpawnZombieAtForTest("Z_03", magnet.X + 100f, magnet.Row);
            var sawSucking = IzV1110Wait(rt, () => magnet.State == MagnetShroomComponent.StateSucking, 12);
            ActorInstance? mz = null;
            foreach (var s in scene.SnapshotActors())
            {
                var st = scene.TryGetActorState(s.Handle);
                if (st is not null && st.IsZombie && s.IsAlive) { mz = st; break; }
            }
            GD.Print($"V1110 magnet suck: spawn={spawned} saw={sawSucking} state={magnet.State} x={magnet.X:F1} row={magnet.Row} zombies={IzV1110ZombieCount(scene)} sleep={magnet.Sleeping} ai={magnet.AiEnabled} sq={magnet.Squished} mz={mz?.Definition.LegacyId} mzX={mz?.X:F1} mzRow={mz?.Row} helm={mz?.HelmetType}/{mz?.HelmetHealth} elig={(mz is null ? false : MagnetShroomRules.IsEligibleTarget(mz))} circle={(mz is null ? false : MagnetShroomRules.CircleOverlapsZombie(magnet.X, magnet.Y + 20f, 270f, mz))}");
            var suckVisual = IzV1110Visual(scene, h)?.Sprite?.Body;
            var suckClip = suckVisual?.CurrentAnimation?.Name == "anim_shooting";
            var suckCursorA = suckVisual?.Cursor ?? float.NaN;
            for (var i = 0; i < 5; i++) rt.Step();
            var suckVisual2 = IzV1110Visual(scene, h)?.Sprite?.Body;
            var suckCursorMoved = !float.IsNaN(suckCursorA) && (suckVisual2?.Cursor ?? suckCursorA) > suckCursorA + 1e-5f;
            Check("v1110 iz plants iz5 magnet: SUCKING plays anim_shooting at 12fps (cursor advances, simulation speed kept)",
                spawned && sawSucking && magnet.State == MagnetShroomComponent.StateSucking && suckClip &&
                (suckVisual2?.Speed ?? 0f) > 0.01f && suckCursorMoved);
            IzV1110Wait(rt, () => magnet.State != MagnetShroomComponent.StateSucking, 260);
            Check("v1110 iz plants iz5 magnet: SUCKING clip end → CHARGING",
                magnet.State == MagnetShroomComponent.StateCharging);
            rt.Step();
            rt.Step();
            var chargeVisual = IzV1110Visual(scene, h)?.Sprite?.Body;
            Check("v1110 iz plants iz5 magnet: CHARGING anim_nonactive_idle2 is held at IZ speed 0 (not 2fps)",
                magnet.State == MagnetShroomComponent.StateCharging &&
                chargeVisual?.CurrentAnimation?.Name == "anim_nonactive_idle2" &&
                MathF.Abs(chargeVisual.Speed) < 1e-4f);
            // Test harness only: shorten the CHARGING countdown (source 1500 total from StartSucking).
            magnet.StateTimer = 3;
            IzV1110Wait(rt, () => magnet.State == MagnetShroomComponent.StateReady, 20);
            rt.Step();
            rt.Step();
            var readyVisual = IzV1110Visual(scene, h)?.Sprite?.Body;
            Check("v1110 iz plants iz5 magnet: READY anim_idle is held at IZ speed 0 (rolled rate consumed, BodyAnimationRateFps zeroed in IZ)",
                magnet.State == MagnetShroomComponent.StateReady &&
                readyVisual?.CurrentAnimation?.Name == "anim_idle" && MathF.Abs(readyVisual.Speed) < 1e-4f &&
                MathF.Abs(magnet.BodyAnimationRateFps) < 1e-4f);
        }
        IzV1110KillZombies(scene, rt);
    }

    private void IzV1110CheckIz7(LevelRuntime rt, ActorSceneBridge scene)
    {
        // ---- CHOMPER: READY idle held -> BITING anim_bite advances -> DIGESTING anim_chew held ->
        //      SWALLOWING anim_swallow advances -> READY idle held ----
        var plants = scene.SnapshotActors().Where(s => s.IsPlant && s.IsAlive).ToList();
        ActorInstance? chosen = null;
        var spawnX = 0f;
        foreach (var snap in plants)
        {
            var st = scene.TryGetActorState(snap.Handle);
            if (st is null || !string.Equals(st.Definition.LegacyId, "CHOMPER", StringComparison.OrdinalIgnoreCase))
                continue;
            var x = st.X + 50f;
            var risky = false;
            foreach (var other in plants)
            {
                if (other.Row != snap.Row) continue;
                var os = scene.TryGetActorState(other.Handle);
                if (os is null || !string.Equals(os.Definition.LegacyId, "POTATO_MINE", StringComparison.OrdinalIgnoreCase))
                    continue;
                if (MathF.Abs(os.X - x) < 110f) { risky = true; break; }
            }
            if (risky) continue;
            chosen = st;
            spawnX = x;
            break;
        }
        if (chosen is null)
        {
            chosen = IzV1110Plant(scene, "CHOMPER");
            spawnX = (chosen?.X ?? 0f) + 50f;
        }
        Check("v1110 iz plants iz7 chomper: live CHOMPER with meleeConsume component exists",
            chosen is not null && chosen.GetComponent<MeleeConsumeComponent>() is not null);
        if (chosen is null) return;
        var h = (int)chosen.Handle;
        var readyVisual = IzV1110Visual(scene, h)?.Sprite?.Body;
        Check("v1110 iz plants iz7 chomper: READY idle is anim_idle held at IZ speed 0",
            chosen.State == MeleeConsumeComponent.StateReady &&
            readyVisual?.CurrentAnimation?.Name == "anim_idle" && MathF.Abs(readyVisual.Speed) < 1e-4f);
        var spawned = rt.SpawnZombieAtForTest("Z_01", spawnX, chosen.Row);
        var sawBiting = IzV1110Wait(rt, () => chosen.State == MeleeConsumeComponent.StateBiting, 40);
        var biteClip = false;
        var biteCursorMoved = false;
        var prevBite = float.NaN;
        for (var i = 0; i < 6 && chosen.State == MeleeConsumeComponent.StateBiting; i++)
        {
            var body = IzV1110Visual(scene, h)?.Sprite?.Body;
            if (body?.CurrentAnimation?.Name == "anim_bite") biteClip = true;
            if (body is not null)
            {
                if (!float.IsNaN(prevBite) && body.Cursor > prevBite + 1e-5f) biteCursorMoved = true;
                prevBite = body.Cursor;
            }
            rt.Step();
        }
        Check("v1110 iz plants iz7 chomper: READY→BITING; anim_bite @24fps advances in IZ (cursor moves)",
            spawned && sawBiting && biteClip && biteCursorMoved);
        IzV1110Wait(rt, () => chosen.State != MeleeConsumeComponent.StateBiting, 150);
        rt.Step();
        rt.Step();
        var chewVisual = IzV1110Visual(scene, h)?.Sprite?.Body;
        Check("v1110 iz plants iz7 chomper: DIGESTING anim_chew is held at IZ speed 0 (1051 1826-1831, not 15fps)",
            chosen.State == MeleeConsumeComponent.StateDigesting &&
            chewVisual?.CurrentAnimation?.Name == "anim_chew" && MathF.Abs(chewVisual.Speed) < 1e-4f);
        if (chosen.State == MeleeConsumeComponent.StateDigesting)
        {
            // Test harness only: shorten the DIGESTING countdown (source 4000 ticks).
            chosen.StateTimer = 3;
            var sawSwallow = IzV1110Wait(rt, () => chosen.State == MeleeConsumeComponent.StateSwallowing, 12);
            var swallowClip = false;
            var swallowCursorMoved = false;
            var prevSwallow = float.NaN;
            for (var i = 0; i < 8 && chosen.State == MeleeConsumeComponent.StateSwallowing; i++)
            {
                var body = IzV1110Visual(scene, h)?.Sprite?.Body;
                if (body?.CurrentAnimation?.Name == "anim_swallow") swallowClip = true;
                if (body is not null && body.Speed > 0.01f)
                {
                    if (!float.IsNaN(prevSwallow) && body.Cursor > prevSwallow + 1e-5f) swallowCursorMoved = true;
                    prevSwallow = body.Cursor;
                }
                rt.Step();
            }
            Check("v1110 iz plants iz7 chomper: DIGESTING countdown → SWALLOWING; anim_swallow @12fps advances in IZ",
                sawSwallow && swallowClip && swallowCursorMoved);
            if (sawSwallow)
            {
                IzV1110Wait(rt, () => chosen.State != MeleeConsumeComponent.StateSwallowing, 280);
                rt.Step();
                rt.Step();
                var backIdle = IzV1110Visual(scene, h)?.Sprite?.Body;
                Check("v1110 iz plants iz7 chomper: swallow completes → READY anim_idle held at IZ speed 0",
                    chosen.State == MeleeConsumeComponent.StateReady &&
                    backIdle?.CurrentAnimation?.Name == "anim_idle" && MathF.Abs(backIdle.Speed) < 1e-4f);
            }
        }
        IzV1110KillZombies(scene, rt);
    }
}
