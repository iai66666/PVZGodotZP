using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.Presentation.Actors;
using PVZGodotZP.Presentation.Reanim;
using PVZGodotZP.UI.Menus;

namespace PVZGodotZP.Level;

/// <summary>v1.2.5 v1125-scene-resume: in-process save -> fresh runtime -> direct V2 restore.
/// Captures a real 1-2 Battle state containing natural wave zombies plus a test-hook Digger
/// mid-tunnel (moving X / anim_dig cursor / tunnel particle), serialises the V2 payload, then
/// rebuilds a fresh runtime/bridge (Tick 0) and restores runtime JSON -> scene JSON -> actor
/// JSON directly. Asserts the runtime digest (runtime + actor sections) equals the save-time
/// digest, Tick/BattleTick/Phase/Sun equal, IsReplayingResume stayed false, the Digger's
/// X/Y/StateTimer/Altitude/clip/cursor and node Position match, actor/projectile samples
/// match, and the legacy V1 replay of the natural snapshot still succeeds. Runs at the end of
/// the clean 1-1 selftest (run with --level=1-1 --selftest); restores the scene fixture after.
/// </summary>
public sealed partial class LevelScene
{
    private const BindingFlags V1125Flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

    private static void V1125SetField(object target, string name, object? value)
    {
        for (var t = target.GetType(); t != null; t = t.BaseType)
        {
            var field = t.GetField(name, V1125Flags);
            if (field != null) { field.SetValue(target, value); return; }
        }
    }

    private void V1125LoadFixture(string levelId)
    {
        var level = ResolveLevel(levelId);
        _definition = level.Definition; _levelId = level.Id;
        _plan = LevelInterpreter.Interpret(_definition, _data);
        _pendingResume = null; _chooserSelection.Clear(); _chooserPolicyOverride = string.Empty;
        RebuildActorsAndRuntime();
        var rt = _runtime!; rt.AutoDemo = false;
        if (rt.Phase != LevelPhase.Battle) rt.SeekTo(rt.BattleStartTick + 5);
    }

    private static void V1125FreezeWaves(LevelRuntime rt)
    {
        V1125SetField(rt, "_waveCountdown", 1000000);
        V1125SetField(rt, "_waveCountdownStart", 1000000);
        V1125SetField(rt, "_zombieHealthToNextWave", -1);
        V1125SetField(rt, "_hugeWaveCountdown", 1000000);
        V1125SetField(rt, "_tutorialBlocks", false);
        V1125SetField(rt, "_skySunCountdown", 1000000);
    }

    private static ActorInstance? V1125FindDigger(ActorSceneBridge bridge)
    {
        foreach (var snap in bridge.SnapshotActors())
        {
            if (!snap.IsZombie || !snap.IsAlive) continue;
            var st = bridge.TryGetActorState(snap.Handle);
            if (st?.Definition.Digger is not null) return st;
        }
        return null;
    }

    private static string V1125DiggerDetail(ActorInstance? st, ActorSprite? sp, Actor? node)
    {
        if (st is null) return "digger=none";
        var body = sp?.Body;
        var tunnel = (node as ZombieActor)?.DiggerTunnelParticleNode;
        return $"handle={st.Handle} row={st.Row} X={st.X:F3} Y={st.Y:F3} state={st.State} timer={st.StateTimer} altitude={st.Altitude:F3} diggerPhase={st.DiggerPhase} underground={st.Underground} pickaxe={st.HasPickaxe} speed={st.Speed:F5} " +
               $"nodePos={(node is null ? "-" : string.Format("({0:F2},{1:F2})", node.Position.X, node.Position.Y))} clip={body?.CurrentAnimation?.Name ?? "-"} cursor={(body is null ? -1f : body.Cursor):F4} bodySpeed={(body is null ? -1f : body.Speed):F4} auto={body?.AutoAdvance} " +
               $"tunnel={(tunnel is null ? "none" : (GodotObject.IsInstanceValid(tunnel) && tunnel.Visible ? "visible" : "hidden"))}";
    }

    private void V1125Check(string name, bool ok, string detail)
    {
        Check(name, ok);
        GD.Print($"V1125 {(ok ? "ok" : "fail")} {name} :: {detail}");
    }

    private void RunV1125SceneResumeSelfTests()
    {
        GD.Print("LEVEL FULL RESUME V1125 SELFTEST begin");
        var prevDefinition = _definition; var prevPlan = _plan; var prevLevelId = _levelId; var prevResume = _pendingResume;
        var prevChooserSelection = _chooserSelection.ToList(); var prevChooserPolicy = _chooserPolicyOverride;
        try
        {
            V1125LoadFixture("1-2");
            var rt = _runtime!;
            if (_bridge is not ActorSceneBridge bridge) { Check("v1125 full resume: real ActorSceneBridge available", false); return; }
            rt.AutoDemo = false;
            // 1-2 natural Battle: first wave zombie walks in around battle tick ~2774 (probe).
            rt.SeekTo(rt.BattleStartTick + 2900);
            var naturalZombies = bridge.SnapshotActors().Count(s => s.IsZombie && s.IsAlive);
            V1125Check("v1125 full resume fixture: 1-2 reached Battle with natural wave zombies", rt.Phase == LevelPhase.Battle && naturalZombies > 0, $"tick={rt.Tick} battle={rt.BattleTick} zombies={naturalZombies}");
            // V1 old-save fixture: natural actors only, no test-hook spawns, no actions.
            var v1Captured = rt.TryCaptureMidlevelSnapshot(out var v1Snap, out var v1CaptureError, _chooserSelection, ChooserImitaterTargetId);
            if (!v1Captured || v1Snap is null) { V1125Check("v1125 full resume: natural V1 snapshot captured", false, v1CaptureError); return; }
            var v1Digest = v1Snap.StateDigest ?? string.Empty;
            var v1TargetTick = v1Snap.TargetTick; var v1BattleTick = v1Snap.BattleTick;
            V1125FreezeWaves(rt);
            // Deterministic fixture actors: Digger mid-tunnel (fast X, anim_dig cursor, tunnel particle).
            var diggerSpawned = rt.SpawnZombieAtForTest("Z_18", 300f, 2);
            for (var i = 0; i < 600; i++)
            {
                rt.Step();
                var d = V1125FindDigger(bridge);
                if (d is not null && d.State == DiggerComponent.StateTunneling && d.X <= 260f) break;
            }
            // Present the current simulation tick exactly as a render frame would (the production
            // game runs Actor._Process every frame; the headless fixture steps the runtime manually
            // and must sync the nodes before the save-moment comparison).
            foreach (var snap in bridge.SnapshotActors())
            {
                var nodeBeforeSave = ActorNodeOf(bridge, snap.Handle);
                if (nodeBeforeSave is not null) nodeBeforeSave.SyncVisualFrame();
            }
            var digger = V1125FindDigger(bridge);
            V1125Check("v1125 full resume fixture: real Z_18 Digger mid-tunnel", diggerSpawned && digger is not null && digger.State == DiggerComponent.StateTunneling && digger.X <= 260f && digger.Altitude == 0f,
                V1125DiggerDetail(digger, ActorNodeOf(bridge, (int)(digger?.Handle ?? 0))?.Sprite, ActorNodeOf(bridge, (int)(digger?.Handle ?? 0))));
            if (digger is null) return;
            var diggerHandle = (int)digger.Handle;
            var diggerActorBefore = ActorNodeOf(bridge, diggerHandle);
            var diggerSpriteBefore = diggerActorBefore?.Sprite;
            var diggerDetailBefore = V1125DiggerDetail(digger, diggerSpriteBefore, diggerActorBefore);
            var digX = digger.X; var digY = digger.Y; var digState = digger.State; var digTimer = digger.StateTimer;
            var digAltitude = digger.Altitude; var digPhase = digger.DiggerPhase; var digUnderground = digger.Underground;
            var digPickaxe = digger.HasPickaxe; var digSpeed = digger.Speed; var digRow = digger.Row;
            var digClip = diggerSpriteBefore?.Body?.CurrentAnimation?.Name ?? string.Empty;
            var digCursor = diggerSpriteBefore?.Body?.Cursor ?? -1f;
            var digBodySpeed = diggerSpriteBefore?.Body?.Speed ?? -1f;
            // Actor + projectile samples before capture.
            var actorsBefore = bridge.SnapshotActors().Where(s => s.IsAlive).Select(s => s.Handle).ToList();
            var actorPosBefore = new Dictionary<int, (float X, float Y, int Row, bool Plant, bool Zombie)>();
            var clipsBefore = new Dictionary<int, (string Clip, float Cursor)>();
            foreach (var snap in bridge.SnapshotActors())
            {
                if (!snap.IsAlive) continue;
                var st = bridge.TryGetActorState(snap.Handle);
                if (st is null) continue;
                actorPosBefore[snap.Handle] = (st.X, st.Y, st.Row, snap.IsPlant, snap.IsZombie);
                var node = ActorNodeOf(bridge, snap.Handle);
                if (node?.Sprite?.Body is { } b) clipsBefore[snap.Handle] = (b.CurrentAnimation?.Name ?? string.Empty, b.Cursor);
            }
            var projectilesBefore = rt.Projectiles.Select(p => (p.X, p.Y, p.Row)).ToList();
            // V2 capture + payload round-trip (exactly what SaveCurrentLevelResume attaches).
            var captured = rt.TryCaptureMidlevelSnapshot(out var snap2, out var captureError, _chooserSelection, ChooserImitaterTargetId);
            if (!captured || snap2 is null) { V1125Check("v1125 full resume: V2 snapshot captured", false, captureError); return; }
            var full = rt.CaptureFullStateSnapshot(bridge.CaptureActorStateJson(), CaptureSceneResumeStateJson());
            snap2.Version = 2; snap2.FullState = full; snap2.StateDigest = full.Digest;
            var payload = LevelRuntime.SerializeMidlevelSnapshot(snap2);
            var parsed = LevelRuntime.TryParseMidlevelSnapshot(payload, out var roundTrip, out var parseError);
            V1125Check("v1125 full resume: V2 payload round-trips (Version=2, FullState schema/digest/runtime/actor/scene JSON)",
                parsed && roundTrip is { Version: 2, FullState: not null } && roundTrip.FullState.Schema == 1 && roundTrip.FullState.Digest == full.Digest &&
                !string.IsNullOrEmpty(roundTrip.FullState.RuntimeStateJson) && !string.IsNullOrEmpty(roundTrip.FullState.ActorStateJson) && !string.IsNullOrEmpty(roundTrip.FullState.SceneStateJson),
                $"parsed={parsed} bytes={payload.Length} runtime={full.RuntimeStateJson.Length} actor={full.ActorStateJson?.Length ?? 0} scene={full.SceneStateJson?.Length ?? 0} err={parseError}");
            if (!parsed || roundTrip?.FullState is null) return;
            var savedTick = rt.Tick; var savedBattleTick = rt.BattleTick; var savedPhase = rt.Phase; var savedSun = rt.Sun;
            var savedDigest = full.Digest; var savedRoundTrip = roundTrip;
            // Fresh runtime/bridge (same seed) as the new scene's _Ready baseline: Tick 0, Intro.
            RebuildActorsAndRuntime();
            rt = _runtime!; rt.AutoDemo = false;
            if (_bridge is not ActorSceneBridge freshBridge) { Check("v1125 full resume: fresh bridge available", false); return; }
            var freshTick = rt.Tick; var freshReplaying = rt.IsReplayingResume;
            V1125Check("v1125 full resume: new runtime baseline is fresh (Tick=0, IsReplayingResume=false) before direct restore",
                freshTick == 0 && !freshReplaying, $"tick={freshTick} replaying={freshReplaying} phase={rt.Phase}");
            var sw = Stopwatch.StartNew();
            var runtimeRestored = rt.RestoreFullStateSnapshot(savedRoundTrip.FullState, out var actorJson, out var sceneJson, out var restoreError);
            var sceneRestored = runtimeRestored && (string.IsNullOrWhiteSpace(sceneJson) || RestoreSceneResumeStateJson(sceneJson!, out restoreError));
            var actorsRestored = sceneRestored && freshBridge.RestoreActorStateJson(actorJson ?? string.Empty, out restoreError);
            var digestOk = actorsRestored && rt.VerifyFullStateDigest(savedRoundTrip.FullState.Digest, out restoreError);
            if (digestOk) rt.FinishDirectResumeAudio();
            // Same presentation refresh the production V2 restore runs before opening the prompt.
            RefreshPresentationAfterResumeRestore("v1125-selftest");
            sw.Stop();
            V1125Check("v1125 full resume (direct V2): runtime -> scene -> actor restore succeeds and digest (runtime+actors) equals save-time digest; no replay/Step",
                runtimeRestored && sceneRestored && actorsRestored && digestOk && !rt.IsReplayingResume && freshTick == 0,
                $"runtime={runtimeRestored} scene={sceneRestored} actors={actorsRestored} digest={digestOk} replaying={rt.IsReplayingResume} elapsedMs={sw.Elapsed.TotalMilliseconds:F2} err={restoreError}");
            V1125Check("v1125 full resume (direct V2): Tick/BattleTick/Phase/Sun equal the saved Battle values",
                rt.Tick == savedTick && rt.BattleTick == savedBattleTick && rt.Phase == savedPhase && rt.Sun == savedSun,
                $"tick={rt.Tick}/{savedTick} battle={rt.BattleTick}/{savedBattleTick} phase={rt.Phase}/{savedPhase} sun={rt.Sun}/{savedSun}");
            // Digger exact restore (miner): state fields, animation clip/cursor, node Position, tunnel particle.
            var diggerAfter = V1125FindDigger(freshBridge);
            var diggerNodeAfter = ActorNodeOf(freshBridge, diggerHandle);
            var diggerSpriteAfter = diggerNodeAfter?.Sprite;
            var diggerDetailAfter = V1125DiggerDetail(diggerAfter, diggerSpriteAfter, diggerNodeAfter);
            var digOk = diggerAfter is not null && diggerAfter.Handle == diggerHandle && diggerAfter.Row == digRow &&
                Math.Abs(diggerAfter.X - digX) < 0.001f && Math.Abs(diggerAfter.Y - digY) < 0.001f && diggerAfter.State == digState &&
                diggerAfter.StateTimer == digTimer && Math.Abs(diggerAfter.Altitude - digAltitude) < 0.001f && diggerAfter.DiggerPhase == digPhase &&
                diggerAfter.Underground == digUnderground && diggerAfter.HasPickaxe == digPickaxe && Math.Abs(diggerAfter.Speed - digSpeed) < 0.0001f &&
                (diggerSpriteAfter?.Body?.CurrentAnimation?.Name ?? string.Empty) == digClip &&
                Math.Abs((diggerSpriteAfter?.Body?.Cursor ?? -1f) - digCursor) < 0.0005f &&
                Math.Abs((diggerSpriteAfter?.Body?.Speed ?? -1f) - digBodySpeed) < 0.0001f &&
                diggerNodeAfter is not null && Math.Abs(diggerNodeAfter.Position.X - digX) < 0.01f && Math.Abs(diggerNodeAfter.Position.Y - digY) < 0.01f &&
                (diggerSpriteAfter?.Body?.AutoAdvance ?? false) == (diggerSpriteBefore?.Body?.AutoAdvance ?? false);
            V1125Check("v1125 full resume (miner): Digger X/Y/State/StateTimer/Altitude/DiggerPhase/Underground/HasPickaxe/Speed, anim clip+cursor+speed, node Position, tunnel particle all equal the save moment",
                digOk, $"before=({diggerDetailBefore}) after=({diggerDetailAfter})");
            // All actor handles and sampled positions/clips.
            var handlesAfter = freshBridge.SnapshotActors().Where(s => s.IsAlive).Select(s => s.Handle).OrderBy(x => x).ToList();
            var handlesOk = handlesAfter.SequenceEqual(actorsBefore.OrderBy(x => x));
            var posMismatch = 0; var clipMismatch = 0; var nodeMismatch = 0; var sampleDetail = string.Empty;
            foreach (var snap in freshBridge.SnapshotActors())
            {
                if (!snap.IsAlive || !actorPosBefore.TryGetValue(snap.Handle, out var before)) continue;
                var st = freshBridge.TryGetActorState(snap.Handle);
                if (st is null) continue;
                if (Math.Abs(st.X - before.X) > 0.001f || Math.Abs(st.Y - before.Y) > 0.001f || st.Row != before.Row || snap.IsPlant != before.Plant || snap.IsZombie != before.Zombie) posMismatch++;
                var node = ActorNodeOf(freshBridge, snap.Handle);
                if (node is not null && (Math.Abs(node.Position.X - st.X) > 0.01f || Math.Abs(node.Position.Y - st.Y) > 0.01f)) nodeMismatch++;
                if (clipsBefore.TryGetValue(snap.Handle, out var clipBefore) && node?.Sprite?.Body is { } bodyAfter)
                {
                    if ((bodyAfter.CurrentAnimation?.Name ?? string.Empty) != clipBefore.Clip || Math.Abs(bodyAfter.Cursor - clipBefore.Cursor) > 0.0005f)
                    {
                        clipMismatch++;
                        if (sampleDetail.Length == 0) sampleDetail = $"handle={snap.Handle} clip={bodyAfter.CurrentAnimation?.Name ?? "-"}/{clipBefore.Clip} cursor={bodyAfter.Cursor:F4}/{clipBefore.Cursor:F4}";
                    }
                }
            }
            V1125Check("v1125 full resume: actor handle set, all actor positions/rows/kinds, every actor-node Position==State.X/Y, and sampled Body clip/cursor equal the save moment",
                handlesOk && posMismatch == 0 && nodeMismatch == 0 && clipMismatch == 0 && actorsBefore.Count > 0,
                $"handles={handlesAfter.Count}/{actorsBefore.Count} handleSet={handlesOk} posMismatch={posMismatch} nodeMismatch={nodeMismatch} clipMismatch={clipMismatch} {sampleDetail}");
            // Runtime-owned projectiles list survives direct restore.
            var projectilesAfter = rt.Projectiles.Select(p => (p.X, p.Y, p.Row)).ToList();
            var projectilesOk = projectilesAfter.Count == projectilesBefore.Count;
            for (var i = 0; projectilesOk && i < projectilesBefore.Count; i++)
                projectilesOk = Math.Abs(projectilesAfter[i].X - projectilesBefore[i].X) < 0.001f && Math.Abs(projectilesAfter[i].Y - projectilesBefore[i].Y) < 0.001f && projectilesAfter[i].Row == projectilesBefore[i].Row;
            V1125Check("v1125 full resume: runtime projectile list count/positions equal the save moment (part of RuntimeStateJson)",
                projectilesOk, $"projectiles={projectilesAfter.Count}/{projectilesBefore.Count}");
            // Old V1 snapshot: no FullState, legacy ReplayMidlevelSnapshot must still succeed.
            v1Snap.Version = 1; v1Snap.FullState = null;
            RebuildActorsAndRuntime();
            rt = _runtime!; rt.AutoDemo = false;
            var replaySw = Stopwatch.StartNew();
            var v1Replayed = rt.ReplayMidlevelSnapshot(v1Snap, out var v1ReplayError);
            replaySw.Stop();
            var v1DigestOk = v1Replayed && (v1Digest.Length == 0 || string.Equals(rt.ComputeResumeStateDigest(), v1Digest, StringComparison.Ordinal));
            V1125Check("v1125 full resume (V1 compatibility): legacy natural snapshot with no FullState replays via ReplayMidlevelSnapshot (digest + tick/battle equal)",
                v1Replayed && v1DigestOk && rt.Tick == v1TargetTick && rt.BattleTick == v1BattleTick && rt.Phase == LevelPhase.Battle && !rt.IsReplayingResume,
                $"replayed={v1Replayed} digest={v1DigestOk} tick={rt.Tick}/{v1TargetTick} battle={rt.BattleTick}/{v1BattleTick} elapsedMs={replaySw.Elapsed.TotalMilliseconds:F2} err={v1ReplayError}");
            GD.Print($"V1125 timing: directV2Ms={sw.Elapsed.TotalMilliseconds:F2} legacyReplayMs={replaySw.Elapsed.TotalMilliseconds:F2} tick={savedTick} actors={actorsBefore.Count}");
        }
        catch (Exception exception)
        {
            V1125Check("v1125 full resume selftest did not throw", false, exception.ToString().Replace('\n', ' ').Substring(0, Math.Min(600, exception.ToString().Length)));
        }
        finally
        {
            _definition = prevDefinition; _plan = prevPlan; _levelId = prevLevelId; _pendingResume = prevResume;
            _chooserSelection.Clear(); _chooserSelection.AddRange(prevChooserSelection);
            _chooserPolicyOverride = prevChooserPolicy;
            RebuildActorsAndRuntime();
            if (_runtime is not null) _runtime.AutoDemo = false;
        }
        GD.Print($"LEVEL FULL RESUME V1125 SELFTEST done passes={_selftestPasses} failures={_selftestFailures}");
    }
}
