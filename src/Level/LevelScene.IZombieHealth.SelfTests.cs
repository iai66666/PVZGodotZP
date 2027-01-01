using System;
using System.Linq;
using System.Reflection;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.Presentation.Actors;

namespace PVZGodotZP.Level;

/// <summary>v1.1.10 v1110-brain selftests: headless pure rules (run inside the 1-1 main suite) and
/// real LevelRuntime IZ checks (run right after the IZ suite on izombie-1 / izombie-endless).</summary>
public sealed partial class LevelScene
{
    /// <summary>Pure gate / text / style / anchor checks. No actor or runtime is touched, so these
    /// also prove that no Actor is required for the brain readout.</summary>
    private void RunIZombieBrainHealthV1110SelfTests()
    {
        var style = _healthOverlayStyle;
        Check("v1110 brain: readout is OFF by default with the plant health switch off",
            !_plantHealthDisplayEnabled &&
            !ShouldShowIZombieBrainHealth(false, true, LevelPhase.Battle, true, false, 70, true));
        Check("v1110 brain: gate needs plant switch + IZ active + Battle + alive + not squished + counter>0 + style",
            ShouldShowIZombieBrainHealth(true, true, LevelPhase.Battle, true, false, 70, true) &&
            ShouldShowIZombieBrainHealth(true, true, LevelPhase.Battle, true, false, 1, true) &&
            !ShouldShowIZombieBrainHealth(true, true, LevelPhase.Intro, true, false, 70, true) &&
            !ShouldShowIZombieBrainHealth(true, true, LevelPhase.Chooser, true, false, 70, true) &&
            !ShouldShowIZombieBrainHealth(true, true, LevelPhase.ReadySetPlant, true, false, 70, true) &&
            !ShouldShowIZombieBrainHealth(true, true, LevelPhase.Won, true, false, 70, true) &&
            !ShouldShowIZombieBrainHealth(true, true, LevelPhase.Lost, true, false, 70, true) &&
            !ShouldShowIZombieBrainHealth(true, false, LevelPhase.Battle, true, false, 70, true) &&
            !ShouldShowIZombieBrainHealth(true, true, LevelPhase.Battle, false, false, 70, true) &&
            !ShouldShowIZombieBrainHealth(true, true, LevelPhase.Battle, true, true, 70, true) &&
            !ShouldShowIZombieBrainHealth(true, true, LevelPhase.Battle, true, false, 0, true) &&
            !ShouldShowIZombieBrainHealth(true, true, LevelPhase.Battle, true, false, -3, true) &&
            !ShouldShowIZombieBrainHealth(true, true, LevelPhase.Battle, true, false, 70, false));
        Check("v1110 brain: text is the existing plant cur/max contract against IZombieRules.BrainHealth=70",
            IZombieRules.BrainHealth == 70 &&
            string.Join(",", BuildIZombieBrainHealthLines(70)) == "70/70" &&
            string.Join(",", BuildIZombieBrainHealthLines(69)) == "69/70" &&
            string.Join(",", BuildIZombieBrainHealthLines(1)) == "1/70" &&
            string.Join(",", BuildIZombieBrainHealthLines(0)) == "0/70" &&
            string.Join(",", BuildIZombieBrainHealthLines(-5)) == "0/70");
        var measured = style != null ? style.MeasureBlock(BuildIZombieBrainHealthLines(70), false) : (0f, 0f);
        Check("v1110 brain: level HealthOverlayStyle (cn19/EN inset, 0.8 scale, 1px outline, plant green) measures the readout",
            style != null && style.FontsReady &&
            style.FontName(false) == (style.IsChinese ? HealthOverlayStyle.ChineseFontResource : HealthOverlayStyle.EnglishFontResource) &&
            ((style.IsChinese && style.Resource == "cn19") || (!style.IsChinese && style.IsFillOnly(false))) &&
            style.FillColor(false) == style.PlantFillColor &&
            measured.Item1 > 0f && measured.Item2 > 0f);
        Check("v1110 brain: label anchors on the centre of the 32x31 Brain.png drawn from top-left brain.X/Y",
            IZombieBrainSpriteWidth == 32f && IZombieBrainSpriteHeight == 31f &&
            IZombieBrainHealthAnchor(0f, 120f) == new Vector2(16f, 135.5f) &&
            IZombieBrainHealthAnchor(10f, 20f) == new Vector2(26f, 35.5f));
    }

    /// <summary>Runs after RunIZombieSelfTest (which has already requested quit; the final Quit below
    /// re-applies the exit code so these checks can fail the process).</summary>
    internal void RunIZombieBrainHealthV1110RuntimeChecks()
    {
        if (_runtime is null || !_runtime.IZombieActive)
        {
            GD.Print("V1110 BRAIN HEALTH runtime: skip (not an IZ level)");
            return;
        }
        var id = _definition.Id;
        var endless = _runtime.IsIZombieEndless;
        var brains = _runtime.IZombieBrains;
        if (!endless)
        {
            // RunIZombieSelfTest finished izombie-1: all five brains were eaten and the level is Won.
            SetPlantHealthDisplayEnabled(true);
            var live = 0;
            var visible = 0;
            foreach (var b in brains)
            {
                if (b.Alive && !b.Squished) live++;
                if (IsIZombieBrainHealthVisible(b)) visible++;
            }
            Check("v1110 brain runtime: after the IZ level all brains are eaten/dead and no readout is drawn (even with switch on)",
                live == 0 && visible == 0 && _runtime.Phase != LevelPhase.Battle && brains.All(b => !b.Alive));
            // A live 70-HP brain would be visible in Battle; after Won the real runtime phase gate hides it.
            var ghost = new IZombieBrainRuntime { Row = 4, Counter = IZombieRules.BrainHealth, Alive = true, Squished = false };
            Check("v1110 brain runtime: after Won the real runtime phase gate hides even a live 70-HP brain",
                _runtime.Phase != LevelPhase.Battle && !IsIZombieBrainHealthVisible(ghost) &&
                !ShouldShowIZombieBrainHealth(true, true, _runtime.Phase, true, false, 70, true));
            // The squished state (production IZombieSquishBrain: Alive=false, Squished=true, Counter=500)
            // is hidden even in the Battle branch of the gate.
            ghost.Alive = false;
            ghost.Squished = true;
            ghost.Counter = 500;
            Check("v1110 brain runtime: squished state (Alive=false, Squished=true, Counter=500) is hidden by the gate",
                !ShouldShowIZombieBrainHealth(true, true, LevelPhase.Battle, ghost.Alive, ghost.Squished, ghost.Counter, true) &&
                !ShouldShowIZombieBrainHealth(true, true, LevelPhase.Battle, true, true, 70, true));
            // v1.2.1 v1111-brain-residual: the old bug left the last painted block on screen once no
            // live normal brain called the row hook. The layer must keep its self-repaint connection
            // even after every brain is dead, and the live draw list must be empty.
            Check("v1.2.1 brain residual: all brains dead/Won -> layer still self-repaints and paints zero entries",
                IZombieBrainHealthLayerSelfRepaintsForTest() && CollectIZombieBrainHealthLinesForTest().Length == 0);
            SetPlantHealthDisplayEnabled(false);
        }
        else
        {
            // RunIZombieSelfTest finished endless stage 2 entry: fresh Battle stage, five new 70-HP brains.
            var fresh = brains.FirstOrDefault(b => b.Alive && !b.Squished);
            Check("v1110 brain runtime: fresh endless stage is Battle with a live 70-HP brain",
                _runtime.Phase == LevelPhase.Battle && fresh != null && fresh.Counter == IZombieRules.BrainHealth);
            SetPlantHealthDisplayEnabled(false);
            var offVisible = fresh != null && IsIZombieBrainHealthVisible(fresh);
            SetPlantHealthDisplayEnabled(true);
            var onVisible = fresh != null && IsIZombieBrainHealthVisible(fresh);
            Check("v1110 brain runtime: plant health switch OFF -> brain hidden, ON -> brain visible (no actor involved)",
                !offVisible && onVisible && PlantHealthDisplayEnabled);
            var linesBefore = fresh != null ? string.Join(",", BuildIZombieBrainHealthLines(fresh.Counter)) : string.Empty;
            // Spawn a real walker through the production packet/board-click path, then call the exact
            // runtime hook the walker itself calls on the global eat beat (IZombieBrainBite) on that
            // real ActorInstance. Moving the actor into the brain column avoids the random stage-2
            // lane plants that can kill a walker before it arrives; Counter, the eat hook and the
            // readout are all production. (The walker-driven chew itself is covered by RunIZombieSelfTest.)
            var cards = _runtime.BattleCards.ToList();
            var zombieSlot = cards.FindIndex(c => string.Equals(c.SeedId, "CONEHEAD_ZOMBIE", StringComparison.OrdinalIgnoreCase));
            if (zombieSlot < 0) zombieSlot = cards.FindIndex(c => string.Equals(c.SeedId, "BUCKETHEAD_ZOMBIE", StringComparison.OrdinalIgnoreCase));
            if (zombieSlot < 0) zombieSlot = cards.FindIndex(c => string.Equals(c.SeedId, "ZOMBIE", StringComparison.OrdinalIgnoreCase));
            var limit = IZombieRules.ColumnLimit(id);
            ActorInstance? zombie = null;
            var placed = false;
            if (fresh != null && _bridge is ActorSceneBridge spawnScene && _bridge is IActorCombatBridge spawnCombat)
            {
                GrantIZombieSun(400);
                if (zombieSlot >= 0) _runtime.IZombieCardClicked(zombieSlot);
                var point = new Vector2(BoardGeometry.GridToPixelX(limit) + 40f,
                    BoardGeometry.GridToPixelY(limit, fresh.Row, _plan.Terrain) + 50f);
                placed = _runtime.IZombieBoardClick(point);
                if (placed)
                {
                    foreach (var snap in spawnCombat.SnapshotActors())
                    {
                        if (!snap.IsZombie || !snap.IsAlive || snap.Row != fresh.Row) continue;
                        if (spawnScene.TryGetActorState(snap.Handle) is { } spawned)
                            zombie = spawned;
                    }
                    if (zombie != null)
                    {
                        // Brain column: attack rect left <= 20 -> production IZombieGetBrainTarget finds the brain.
                        zombie.X = 0f;
                        if (_runtime.IZombieGetBrainTarget(zombie, out var reachable) && reachable != null)
                            fresh = reachable;
                    }
                }
            }
            var targeted = zombie != null && _runtime.IZombieGetBrainTarget(zombie, out _);
            if (targeted && zombie != null) _runtime.IZombieBrainBite(zombie); // 70 -> 69, walker eat-beat hook
            var linesAfterBite = fresh != null ? string.Join(",", BuildIZombieBrainHealthLines(fresh.Counter)) : string.Empty;
            var visibleAfterBite = fresh != null && IsIZombieBrainHealthVisible(fresh);
            Check("v1110 brain runtime: the walker's production IZombieBrainBite hook on a real zombie decrements Counter (70 -> 69) and the readout follows (70/70 -> 69/70)",
                placed && zombieSlot >= 0 && targeted && fresh != null && fresh.Alive && fresh.Counter == 69 &&
                linesBefore == "70/70" && linesAfterBite == "69/70" && linesAfterBite != linesBefore && visibleAfterBite);
            var hiddenMidChew = fresh != null;
            if (fresh != null)
            {
                SetPlantHealthDisplayEnabled(false);
                hiddenMidChew = !IsIZombieBrainHealthVisible(fresh);
                SetPlantHealthDisplayEnabled(true);
            }
            Check("v1110 brain runtime: turning the switch off hides the readout mid-chew and turning it on restores it",
                hiddenMidChew && fresh != null && IsIZombieBrainHealthVisible(fresh));
            if (targeted && zombie != null && fresh != null)
            {
                for (var bites = 1; bites < IZombieRules.BrainHealth && fresh.Alive; bites++)
                    _runtime.IZombieBrainBite(zombie);
            }
            Check("v1110 brain runtime: the full 70 bites run IZombieEatBrain (Alive=false, Counter=0) and the readout is hidden",
                fresh != null && !fresh.Alive && fresh.Counter == 0 && !IsIZombieBrainHealthVisible(fresh));
            var squishMethod = typeof(LevelRuntime).GetMethod("IZombieSquishBrain",
                BindingFlags.Instance | BindingFlags.NonPublic);
            var victim = brains.FirstOrDefault(b => b.Alive && !b.Squished && !ReferenceEquals(b, fresh));
            if (squishMethod != null && victim != null)
                squishMethod.Invoke(_runtime, new object[] { victim });
            Check("v1110 brain runtime: production IZombieSquishBrain (Alive=false, Squished=true, Counter=500) hides the readout",
                squishMethod != null && victim != null && !victim.Alive && victim.Squished && victim.Counter == 500 &&
                !IsIZombieBrainHealthVisible(victim));

            // ---- v1.2.1 v1111-brain-residual: the LAST live brain (eaten and squished) ------------
            Check("v1.2.1 brain residual: the readout layer has its per-frame process_frame self-repaint connection installed",
                IZombieBrainHealthLayerSelfRepaintsForTest());
            var liveBrains = brains.Where(b => b.Alive && !b.Squished).ToList();
            Check("v1.2.1 brain residual: other rows keep showing their readouts normally while several brains are live",
                liveBrains.Count == 3 && CollectIZombieBrainHealthLinesForTest().Length == 3 &&
                CollectIZombieBrainHealthLinesForTest().All(t => t == "70/70"));
            var last = liveBrains.FirstOrDefault();
            if (zombie != null && last != null)
            {
                // Eat every other live brain through the walker's production IZombieBrainBite hook (one
                // real ActorInstance; its Row is moved to each remaining row); keep the last one alive.
                foreach (var other in liveBrains)
                {
                    if (ReferenceEquals(other, last)) continue;
                    zombie.Row = other.Row;
                    zombie.X = 0f;
                    for (var i = 0; i < IZombieRules.BrainHealth && other.Alive; i++) _runtime.IZombieBrainBite(zombie);
                }
                Check("v1.2.1 brain residual: eating the other rows leaves exactly one live brain with a single 70/70 readout",
                    liveBrains.Where(b => !ReferenceEquals(b, last)).All(b => !b.Alive) &&
                    CollectIZombieBrainHealthLinesForTest().Length == 1 &&
                    CollectIZombieBrainHealthLinesForTest()[0] == "70/70");
                zombie.Row = last.Row;
                zombie.X = 0f;
                for (var i = 1; i < IZombieRules.BrainHealth && last.Alive; i++) _runtime.IZombieBrainBite(zombie);
                Check("v1.2.1 brain residual: THE LAST brain at 1 HP paints exactly one drawable entry 1/70",
                    last.Alive && last.Counter == 1 &&
                    CollectIZombieBrainHealthLinesForTest().Length == 1 &&
                    CollectIZombieBrainHealthLinesForTest()[0] == "1/70");
                _runtime.IZombieBrainBite(zombie); // final bite -> IZombieEatBrain; no Step in between
                Check("v1.2.1 brain residual: final bite (same tick, no Step) leaves ZERO drawable entries; layer keeps self-repainting",
                    !last.Alive && last.Counter == 0 &&
                    CollectIZombieBrainHealthLinesForTest().Length == 0 &&
                    IZombieBrainHealthLayerSelfRepaintsForTest());
            }
            else
            {
                Check("v1.2.1 brain residual: last-brain-eaten setup (real zombie + live brain available)", false);
            }
            // Endless: 5 brains scored -> fade -> next stage (stage 3) fresh Battle with five new brains.
            KillIZombieZombiesOnly();
            var fadeGuard = 0;
            while (_runtime.IZombieStage == 2 && _runtime.Phase == LevelPhase.Battle && fadeGuard++ < 700)
                _runtime.Step();
            Check("v1.2.1 brain residual: next endless stage is fresh Battle with 5 brains (setup for the squish-last case)",
                _runtime.IZombieStage == 3 && _runtime.Phase == LevelPhase.Battle && brains.Count == 5 &&
                brains.All(b => b.Alive && !b.Squished && b.Counter == 70));
            SetPlantHealthDisplayEnabled(false);
            var offEntries = CollectIZombieBrainHealthLinesForTest().Length;
            SetPlantHealthDisplayEnabled(true);
            Check("v1.2.1 brain residual: switch OFF paints nothing with 5 live brains; ON restores all 5 entries",
                offEntries == 0 && CollectIZombieBrainHealthLinesForTest().Length == 5);
            var squish2 = typeof(LevelRuntime).GetMethod("IZombieSquishBrain", BindingFlags.Instance | BindingFlags.NonPublic);
            var stage3Live = brains.Where(b => b.Alive && !b.Squished).ToList();
            if (squish2 != null && stage3Live.Count == 5)
            {
                foreach (var b in stage3Live.Take(4)) squish2.Invoke(_runtime, new object[] { b });
                Check("v1.2.1 brain residual: with four brains squished the last live brain still paints its 70/70 readout",
                    CollectIZombieBrainHealthLinesForTest().Length == 1 &&
                    CollectIZombieBrainHealthLinesForTest()[0] == "70/70" && stage3Live[4].Alive);
                squish2.Invoke(_runtime, new object[] { stage3Live[4] });
                Check("v1.2.1 brain residual: squishing THE LAST live brain leaves ZERO drawable entries (same tick, no Step)",
                    !stage3Live[4].Alive && stage3Live[4].Squished && stage3Live[4].Counter == 500 &&
                    CollectIZombieBrainHealthLinesForTest().Length == 0 &&
                    IZombieBrainHealthLayerSelfRepaintsForTest());
            }
            else
            {
                Check("v1.2.1 brain residual: stage-3 squish-last setup (5 live brains available)", false);
            }
        }
        GD.Print($"LEVEL IZOMBIE BRAIN HEALTH SELFTEST done passes={_selftestPasses} failures={_selftestFailures}");
        GetTree().Quit(_selftestFailures == 0 ? 0 : 1);
    }
}
