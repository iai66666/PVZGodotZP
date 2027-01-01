using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.UI.Menus;

namespace PVZGodotZP.Level;

/// <summary>v1.2.3 v1123-garg-smash-sfx: I,Zombie Gargantuar brain smash audio.
/// 1051 Zombie::UpdateZombieGargantuar: doSmash = FindPlantTarget(CHEW) else IZombieGetBrainTarget
/// (2234-2240) → State SMASHING + FOLEY_LOW_GROAN (2246) once; at the .64 timed event
/// (2034-2126) plant squish → IZombieSquishBrain (2114-2121, "squish") → FOLEY_THUMP (2124) →
/// ShakeBoard(0,3) (2125) unconditionally; loop end → Normal + StartWalkAnim(20).
/// The IZ brain paths now go through GargantuarComponent (IActorHost IZombieGargantuar* hooks),
/// so _fired is reset on every smash entry; the old IZ runtime branch set State directly and
/// left _fired=true from an earlier plant smash/throw, losing thump+shake on the brain smash.
/// This suite runs from the clean 1-1 selftest: a non-IZ control + real izombie-1 fixtures.
/// Cue counting is sampled ONLY on the targeted Gargantuar's entry tick and on the tick its
/// GargantuarAnimationTime crosses the .64 timed event: the shared cue names are also used by
/// unrelated events (zombie_low_groan = ambient Gargantuar groan, thump = Squash landing /
/// thrown Imp landing, squish = plant SquishPlant), so global raw string counts are polluted.
/// Fixtures: clear chosen rows via combat (Shovel), spawn Z_24 at chosen X/row, inject one
/// extra row-2 brain (consecutive brain smash), lower HP for the throw scenario, remove the
/// thrown Imp so the brain survives. Original scene fields are restored + runtime rebuilt.</summary>
public partial class LevelScene
{
    private const BindingFlags GargV1123Flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

    private sealed class GargV1123Smash
    {
        public bool Entry; public int EntryTicks = -1; public int EntryLowGroan;
        public bool Impact; public int ImpactTicks = -1;
        public int ImpactSquish; public int ImpactThump; public bool SquishBeforeThump;
        public int ImpactShake; public int ImpactShakeX; public int ImpactShakeY; public int ImpactShakeDuration;
        public bool Done; public int DoneTicks = -1;
    }

    /// <summary>Step the real runtime until the targeted Gargantuar enters SMASHING, crosses the
    /// .64 timed event and returns to Normal. Per-step cue/shake deltas are attributed only to
    /// the entry state transition and to the .64 crossing.</summary>
    private static GargV1123Smash GargV1123ObserveOneSmash(LevelRuntime rt, ActorInstance? g, List<string> cueLog, int maxSteps)
    {
        var ev = new GargV1123Smash();
        if (g is null) return ev;
        for (var i = 0; i < maxSteps; i++)
        {
            if (!g.IsAlive) break;
            var beforeState = g.State; var beforeTime = g.GargantuarAnimationTime;
            var cueBefore = cueLog.Count; var shakeBefore = rt.ScreenShakeSerial;
            rt.Step();
            var appended = new List<string>();
            for (var c = cueBefore; c < cueLog.Count; c++) appended.Add(cueLog[c]);
            if (beforeState != GargantuarComponent.StateSmashing && g.State == GargantuarComponent.StateSmashing)
            {
                ev.Entry = true; ev.EntryTicks = i;
                ev.EntryLowGroan = appended.Count(c => c == "zombie_low_groan");
            }
            if (beforeState == GargantuarComponent.StateSmashing && g.State == GargantuarComponent.StateSmashing &&
                beforeTime < 0.64f && g.GargantuarAnimationTime >= 0.64f)
            {
                ev.Impact = true; ev.ImpactTicks = i;
                ev.ImpactSquish = appended.Count(c => c == "squish");
                ev.ImpactThump = appended.Count(c => c == "thump");
                ev.ImpactShake = rt.ScreenShakeSerial - shakeBefore;
                ev.ImpactShakeX = rt.ScreenShakeAmountX; ev.ImpactShakeY = rt.ScreenShakeAmountY; ev.ImpactShakeDuration = rt.ScreenShakeDurationTicks;
                var lastSquish = appended.LastIndexOf("squish"); var lastThump = appended.LastIndexOf("thump");
                ev.SquishBeforeThump = ev.ImpactSquish == 0 || (lastSquish >= 0 && lastThump > lastSquish);
            }
            if (ev.Entry && g.State == GargantuarComponent.StateNormal && g.GargantuarAnimationTime == 0f)
            {
                ev.Done = true; ev.DoneTicks = i; break;
            }
        }
        return ev;
    }
    private static string GargV1123SmashDetail(GargV1123Smash e) =>
        $"entry={e.Entry} entryT={e.EntryTicks} entryLow={e.EntryLowGroan} impact={e.Impact} impactT={e.ImpactTicks} " +
        $"impactSquish={e.ImpactSquish} impactThump={e.ImpactThump} squishBeforeThump={e.SquishBeforeThump} " +
        $"shake={e.ImpactShake}({e.ImpactShakeX},{e.ImpactShakeY},{e.ImpactShakeDuration}) done={e.Done} doneT={e.DoneTicks}";
    private static bool GargV1123ImpactOk(GargV1123Smash e, int expectedSquish) =>
        e.Entry && e.EntryLowGroan == 1 && e.Impact && e.ImpactThump == 1 && e.ImpactSquish == expectedSquish &&
        e.SquishBeforeThump && e.ImpactShake == 1 && e.ImpactShakeX == 0 && e.ImpactShakeY == 3 && e.ImpactShakeDuration == 12 &&
        e.Done && e.DoneTicks > e.ImpactTicks;
    private static bool GargV1123SetField(object target, string name, object? value)
    {
        for (var t = target.GetType(); t != null; t = t.BaseType)
        {
            var f = t.GetField(name, GargV1123Flags);
            if (f != null) { f.SetValue(target, value); return true; }
        }
        return false;
    }
    private static void GargV1123FreezeBoard(LevelRuntime rt)
    {
        GargV1123SetField(rt, "_waveCountdown", 1000000); GargV1123SetField(rt, "_waveCountdownStart", 1000000);
        GargV1123SetField(rt, "_zombieHealthToNextWave", -1); GargV1123SetField(rt, "_hugeWaveCountdown", 1000000);
        GargV1123SetField(rt, "_tutorialBlocks", false); GargV1123SetField(rt, "_skySunCountdown", 1000000);
    }
    private void GargV1123LoadLevel(string levelId)
    {
        var level = ResolveLevel(levelId);
        _definition = level.Definition; _levelId = level.Id;
        _plan = LevelInterpreter.Interpret(_definition, _data);
        _pendingResume = null; _chooserSelection.Clear(); _chooserPolicyOverride = string.Empty;
        RebuildActorsAndRuntime();
        var rt = _runtime!; rt.AutoDemo = false;
        if (rt.Phase != LevelPhase.Battle) rt.SeekTo(rt.BattleStartTick + 5);
        GargV1123FreezeBoard(rt);
    }
    private static ActorInstance? GargV1123SpawnZombie(ActorSceneBridge scene, LevelRuntime rt, string actorId, float x, int row)
    {
        var before = new HashSet<int>(scene.SnapshotActors().Where(s => s.IsZombie).Select(s => s.Handle));
        if (!rt.SpawnZombieAtForTest(actorId, x, row)) return null;
        foreach (var s in scene.SnapshotActors())
            if (s.IsZombie && !before.Contains(s.Handle)) return scene.TryGetActorState(s.Handle);
        return null;
    }
    private void GargV1123KillZombies(ActorSceneBridge scene, LevelRuntime rt)
    {
        if (_bridge is not IActorCombatBridge combat) return;
        foreach (var s in scene.SnapshotActors().ToArray())
            if (s.IsZombie && s.IsAlive) combat.ApplyDamageToActor(s.Handle, 1_000_000, DamageKind.Normal);
        rt.Step();
    }
    private void GargV1123KillPlantsInRow(ActorSceneBridge scene, int row, int keepColumn = -1)
    {
        if (_bridge is not IActorCombatBridge combat) return;
        var keepX = keepColumn >= 0 ? BoardGeometry.GridToPixelX(keepColumn) : float.NaN;
        foreach (var s in scene.SnapshotActors().ToArray())
        {
            if (!s.IsPlant || !s.IsAlive || s.Row != row) continue;
            if (!float.IsNaN(keepX))
            {
                var st = scene.TryGetActorState(s.Handle);
                if (st is not null && MathF.Abs(st.X - keepX) < 2f) continue;
            }
            combat.ApplyDamageToActor(s.Handle, 1_000_000, DamageKind.Shovel);
        }
    }

    private void RunGargSmashV1123SelfTests()
    {
        GD.Print("LEVEL GARG SMASH V1123 SELFTEST begin");
        var prevDefinition = _definition; var prevPlan = _plan; var prevLevelId = _levelId; var prevResume = _pendingResume;
        var prevChooserSelection = _chooserSelection.ToList(); var prevChooserPolicy = _chooserPolicyOverride;
        var prevShakeEnabled = MenuSettings.ScreenShakeEnabled;
        MenuSettings.ScreenShakeEnabled = true;
        try
        {
            RunGargV1123NonIzControl();
            RunGargV1123IzTests();
        }
        finally
        {
            MenuSettings.ScreenShakeEnabled = prevShakeEnabled;
            _definition = prevDefinition; _plan = prevPlan; _levelId = prevLevelId; _pendingResume = prevResume;
            _chooserSelection.Clear(); _chooserSelection.AddRange(prevChooserSelection);
            _chooserPolicyOverride = prevChooserPolicy;
            RebuildActorsAndRuntime();
            if (_runtime is not null) _runtime.AutoDemo = false;
        }
        GD.Print($"LEVEL GARG SMASH V1123 SELFTEST done passes={_selftestPasses} failures={_selftestFailures}");
    }

    // ---- A. Non-IZ control: a plain 1-1 plant smash keeps the pre-existing cue counts ----
    private void RunGargV1123NonIzControl()
    {
        GargV1123LoadLevel("1-1");
        var rt = _runtime!; var scene = _bridge as ActorSceneBridge; var combat = _bridge as IActorCombatBridge;
        Check("v1123 garg: non-IZ 1-1 fixture reaches Battle", scene is not null && combat is not null && rt.Phase == LevelPhase.Battle && !rt.IZombieActive);
        if (scene is null || combat is null) return;
        var px = BoardGeometry.GridToPixelX(4);
        var py = BoardGeometry.GridToPixelY(4, 2, rt.Plan.Terrain);
        _bridge.Spawn(new ActorSpawnRequest("P_01", px, py, 2, true, false, string.Empty, Array.Empty<string>()));
        rt.Step();
        ActorInstance? plant = null;
        foreach (var s in scene.SnapshotActors())
        {
            if (!s.IsPlant || !s.IsAlive || s.Row != 2) continue;
            var st = scene.TryGetActorState(s.Handle);
            if (st is not null && MathF.Abs(st.X - px) < 2f) { plant = st; break; }
        }
        Check("v1123 garg non-IZ: fresh 1-1 PEASHOOTER alive at col4 row2", plant is { IsPlant: true, IsAlive: true });
        var z = GargV1123SpawnZombie(scene, rt, "Z_24", px + 30f, 2);
        var ev = GargV1123ObserveOneSmash(rt, z, _audio.CueLog, 700);
        Check("v1123 garg non-IZ control: plant smash entry zombie_low_groan x1; .64 plant squish + thump x1 + shake(0,3,12) x1; state back Normal",
            z is not null && GargV1123ImpactOk(ev, expectedSquish: 1) && z.State == GargantuarComponent.StateNormal && z.GargantuarAnimationTime == 0f &&
            plant is not null && plant.Squished);
        GD.Print($"V1123 non-IZ: {GargV1123SmashDetail(ev)} plantSquished={plant?.Squished} state={z?.State}");
        GargV1123KillZombies(scene, rt);
    }

    // ---- B. IZ: plant smash → brain smash (the reported bug), consecutive brain smash,
    //         simultaneous plant+brain, throw → brain smash ----
    private void RunGargV1123IzTests()
    {
        GargV1123LoadLevel("izombie-1");
        var rt = _runtime!; var scene = _bridge as ActorSceneBridge; var combat = _bridge as IActorCombatBridge;
        Check("v1123 garg IZ: izombie-1 fixture reaches Battle with 5 brains and 20 plants",
            scene is not null && combat is not null && rt.IZombieActive && rt.Phase == LevelPhase.Battle &&
            rt.IZombieBrains.Count(b => b.Alive) == 5 && rt.IZombiePlantsSpawned == 20);
        if (scene is null || combat is null) return;
        var brain2 = rt.IZombieBrains.FirstOrDefault(b => b.Alive && b.Row == 2);
        // Row 2 fixture: keep only the col1 plant (plant-only first smash); remove col0/2/3 so the
        // next smash (X<=50) is a pure brain smash.
        GargV1123KillPlantsInRow(scene, 2, keepColumn: 1);
        rt.Step();
        ActorInstance? keptPlant = null; var kept = 0; var removedRow2 = 0;
        foreach (var s in scene.SnapshotActors())
        {
            if (!s.IsPlant || !s.IsAlive || s.Row != 2) continue;
            var st = scene.TryGetActorState(s.Handle); if (st is null) continue;
            if (MathF.Abs(st.X - BoardGeometry.GridToPixelX(1)) < 2f) { kept++; keptPlant = st; }
            else removedRow2++;
        }
        Check("v1123 garg IZ fixture: row2 keeps only the col1 plant, other row2 plants removed (brain row2 alive)",
            brain2 is not null && kept == 1 && removedRow2 == 0 && keptPlant is { IsAlive: true });

        // Phase 1: pure plant smash at X=150 (brain target requires X<=50).
        var g = GargV1123SpawnZombie(scene, rt, "Z_24", 150f, 2);
        var e1 = GargV1123ObserveOneSmash(rt, g, _audio.CueLog, 900);
        Check("v1123 garg IZ plant-smash first (X=150, brain out of reach): entry low_groan x1; .64 plant squish + thump x1 + shake x1; col1 plant squished; state back Normal",
            g is not null && GargV1123ImpactOk(e1, expectedSquish: 1) && g.State == GargantuarComponent.StateNormal &&
            g.GargantuarAnimationTime == 0f && keptPlant is not null && keptPlant.Squished);
        GD.Print($"V1123 IZ plant smash: {GargV1123SmashDetail(e1)} plantSquished={keptPlant?.Squished} state={g?.State}");

        // Phase 2: walk to X<=50, brain smash after the plant smash (_fired was true).
        // 1051 order at .64: plant/none → IZombieSquishBrain (squish) → thump → ShakeBoard(0,3).
        var e2 = GargV1123ObserveOneSmash(rt, g, _audio.CueLog, 2400);
        Check("v1123 garg IZ plant→brain (the reported bug): brain smash after an earlier plant smash: entry low_groan x1; .64 brain squish x1 then thump x1 + shake x1; brain squished; state back Normal",
            g is not null && brain2 is not null && GargV1123ImpactOk(e2, expectedSquish: 1) && brain2.Squished &&
            g.State == GargantuarComponent.StateNormal && g.GargantuarAnimationTime == 0f);
        GD.Print($"V1123 IZ plant→brain: {GargV1123SmashDetail(e2)} brainSquished={brain2?.Squished} state={g?.State}");

        // Phase 3: consecutive brain smash — inject a second live row-2 brain (the Gargantuar is
        // already at X<=50 and StateNormal), so the next smash must fire everything again.
        var brainsField = typeof(LevelRuntime).GetField("_izombieBrains", BindingFlags.Instance | BindingFlags.NonPublic);
        var brainsList = brainsField?.GetValue(rt) as IList;
        IZombieBrainRuntime? brain3 = null;
        if (brainsList is not null)
        {
            brain3 = new IZombieBrainRuntime
            {
                Row = 2, Counter = 70, Alive = true, Squished = false, TransparentCounter = 0,
                X = BoardGeometry.GridToPixelX(0) - 40f, Y = BoardGeometry.GridToPixelY(0, 2, rt.Plan.Terrain) + 40f,
            };
            brainsList.Add(brain3);
        }
        var e3 = GargV1123ObserveOneSmash(rt, g, _audio.CueLog, 900);
        Check("v1123 garg IZ consecutive brain smash (second brain injected next to the same Gargantuar): entry low_groan x1; .64 squish x1 then thump x1 + shake x1; second brain squished; state back Normal",
            g is not null && brain3 is not null && GargV1123ImpactOk(e3, expectedSquish: 1) && brain3.Squished &&
            g.State == GargantuarComponent.StateNormal && g.GargantuarAnimationTime == 0f);
        GD.Print($"V1123 IZ consecutive brain: {GargV1123SmashDetail(e3)} brainSquished={brain3?.Squished}");
        GargV1123KillZombies(scene, rt);

        // Phase 4: plant + brain simultaneously reachable at .64 (row 3 intact, X=50): one smash
        // squishes the col-0 plant AND the brain (2 squish cues), in 1051 order squish → thump.
        var brain4 = rt.IZombieBrains.FirstOrDefault(b => b.Alive && b.Row == 3);
        ActorInstance? col0Plant4 = null;
        foreach (var s in scene.SnapshotActors())
        {
            if (!s.IsPlant || !s.IsAlive || s.Row != 3) continue;
            var st = scene.TryGetActorState(s.Handle);
            if (st is not null && MathF.Abs(st.X - BoardGeometry.GridToPixelX(0)) < 2f) { col0Plant4 = st; break; }
        }
        Check("v1123 garg IZ fixture: row3 col0 plant + live row3 brain available for the simultaneous plant+brain smash",
            brain4 is not null && col0Plant4 is { IsAlive: true });
        var g4 = GargV1123SpawnZombie(scene, rt, "Z_24", 50f, 3);
        var e4 = GargV1123ObserveOneSmash(rt, g4, _audio.CueLog, 700);
        Check("v1123 garg IZ plant+brain simultaneously reachable at X=50 row3: entry low_groan x1; .64 plant+brain squish x2 then thump x1 + shake x1; BOTH plant and brain squished; state back Normal",
            g4 is not null && brain4 is not null && col0Plant4 is not null && GargV1123ImpactOk(e4, expectedSquish: 2) &&
            col0Plant4.Squished && brain4.Squished && g4.State == GargantuarComponent.StateNormal && g4.GargantuarAnimationTime == 0f);
        GD.Print($"V1123 IZ plant+brain: {GargV1123SmashDetail(e4)} plantSquished={col0Plant4?.Squished} brainSquished={brain4?.Squished}");
        GargV1123KillZombies(scene, rt);

        // Phase 5: throw first (throw .74 sets _fired=true), then brain smash on the cleared row 4.
        GargV1123KillPlantsInRow(scene, 4);
        rt.Step();
        var brain5 = rt.IZombieBrains.FirstOrDefault(b => b.Alive && b.Row == 4);
        Check("v1123 garg IZ fixture: row4 cleared, live row4 brain for the throw→brain scenario", brain5 is not null);
        var g5 = GargV1123SpawnZombie(scene, rt, "Z_24", 600f, 4);
        if (g5 is not null) combat.ApplyDamageToActor((int)g5.Handle, 1600, DamageKind.Normal);
        var threw = false; var throwDone = false;
        for (var i = 0; i < 500 && g5 is not null; i++)
        {
            rt.Step();
            if (g5.State == GargantuarComponent.StateThrowing) threw = true;
            else if (threw && g5.State == GargantuarComponent.StateNormal && g5.GargantuarAnimationTime == 0f) { throwDone = true; break; }
        }
        Check("v1123 garg IZ fixture: Gargantuar at X=600 below half HP enters Throw and completes it (throw .74 leaves _fired=true)",
            g5 is not null && threw && throwDone && g5.X > 400f && g5.Health < g5.MaxHealth / 2);
        // Fixture: remove the thrown Imp so the brain stays alive until the Gargantuar arrives.
        foreach (var s in scene.SnapshotActors().ToArray())
        {
            if (!s.IsZombie || !s.IsAlive || g5 is null || s.Handle == (int)g5.Handle) continue;
            combat.ApplyDamageToActor(s.Handle, 1_000_000, DamageKind.Normal);
        }
        var e5 = GargV1123ObserveOneSmash(rt, g5, _audio.CueLog, 4000);
        Check("v1123 garg IZ throw→brain: after a completed Throw the brain smash still fires: entry low_groan x1; .64 brain squish x1 then thump x1 + shake x1; brain squished; state back Normal",
            g5 is not null && brain5 is not null && GargV1123ImpactOk(e5, expectedSquish: 1) && brain5.Squished &&
            g5.State == GargantuarComponent.StateNormal && g5.GargantuarAnimationTime == 0f);
        GD.Print($"V1123 IZ throw→brain: {GargV1123SmashDetail(e5)} brainSquished={brain5?.Squished} x={g5?.X:F1}");
        GargV1123KillZombies(scene, rt);
    }
}
