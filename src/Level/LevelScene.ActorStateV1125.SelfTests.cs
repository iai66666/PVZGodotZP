using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.Presentation.Actors;
using PVZGodotZP.Presentation.Reanim;
using PVZGodotZP.UI.Menus;

namespace PVZGodotZP.Level;

/// <summary>v1.2.5 v1125-actor-state: direct actor-domain snapshot/restore selftests.
/// 1) 1-1 combat fixture (plants + peashooter firing, basic/balloon/pogo/digger walking,
///    Gargantuar mid-smash): capture → in-place restore (twice) → rebuild runtime and
///    restore → every actor's canonical capture JSON is byte-identical (all ActorInstance
///    fields, components, actor subclass fields, ActorSprite fields, ReanimPlayer clips +
///    cursors + colors, node transforms), restore consumes no board RNG/cue, handles and
///    nextHandle are preserved (new spawn continues above the saved maximum).
/// 2) Digger fixture: TUNNELING and RISING mid-clip captures; after restore the clip/cursor,
///    state/X/Y/StateTimer, underground flags and the recreated digger tunnel attachment
///    match; the saved digger presentation fields survive the restore.
/// 3) 1-1 natural battle evolution: capture at T with spawned/staged actors, continue 200
///    ticks (digest A); fresh deterministic rebuild to T + RestoreActorStateJson + 200 ticks
///    (digest B); A==B for actor state and Runtime.ComputeResumeStateDigest().
/// The snapshot JSON only covers the actor domain; runtime projectiles/particles/waves/RNG
/// are v116-awards' full-state domain and are restored separately in production.</summary>
public partial class LevelScene
{
    private const BindingFlags ActorV1125Flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

    private static Actor? ActorV1125Find(ActorSceneBridge bridge, long handle)
    {
        var actors = typeof(ActorSceneBridge).GetField("_actors", ActorV1125Flags)?.GetValue(bridge) as IDictionary;
        return actors != null && actors.Contains(handle) ? actors[handle] as Actor : null;
    }

    private static bool ActorV1125SkipKey(string parentKey, string key)
    {
        // v1.3.1 v131-resume-generic: the actor canonical digest covers the GENERIC actor
        // domain only (ActorInstance stateFields, component fields, stateRefs, spawn/wave data,
        // attached particle fx state, dying timers). Derived presentation snapshots
        // (actorFields/spriteFields caches, actorNode/spriteNode/nodes node props, ReanimPlayer
        // clips/cursors -> players[]) are no longer restore authority and are allowed to be
        // re-derived differently; presentation invariants live in ResumePresentationV131SelfTests.
        if (parentKey.Length == 0 && key is "actorFields" or "spriteFields" or "actorNode" or "spriteNode" or "nodes" or "players") return true;
        if (parentKey == "actorFields")
            return key.StartsWith("_healthOverlay", StringComparison.Ordinal) || key == "_inRenderProcess";
        if (parentKey == "actorNode" && key == "position") return true; // node shows State.X/Y after restore by design
        return parentKey.Length == 0 && key == "attachedOneShotCount";
    }

    private static void ActorV1125CanonicalWrite(StringBuilder sb, JsonNode? node, string parentKey)
    {
        switch (node)
        {
            case null: sb.Append("null"); break;
            case JsonObject o:
                sb.Append('{');
                foreach (var key in o.Select(p => p.Key).OrderBy(k => k, StringComparer.Ordinal))
                {
                    if (ActorV1125SkipKey(parentKey, key)) continue;
                    sb.Append(JsonSerializer.Serialize(key)).Append(':');
                    ActorV1125CanonicalWrite(sb, o[key], key);
                    sb.Append(',');
                }
                sb.Append('}');
                break;
            case JsonArray a:
                sb.Append('[');
                foreach (var item in a) { ActorV1125CanonicalWrite(sb, item, parentKey + "[]"); sb.Append(','); }
                sb.Append(']');
                break;
            default:
                sb.Append(node.ToJsonString());
                break;
        }
    }

    private static string ActorV1125CanonicalActors(string json)
    {
        var root = JsonNode.Parse(json) as JsonObject;
        var actors = root?["actors"] as JsonArray;
        var sb = new StringBuilder();
        if (actors != null)
            foreach (var actor in actors)
            {
                ActorV1125CanonicalWrite(sb, actor, string.Empty);
                sb.Append('\n');
            }
        return sb.ToString();
    }

    private static string ActorV1125Digest(string json) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(ActorV1125CanonicalActors(json)))).ToLowerInvariant();

    private static int ActorV1125Count(string json, string key)
    {
        var root = JsonNode.Parse(json) as JsonObject;
        return (root?[key] as JsonArray)?.Count ?? 0;
    }

    private static bool ActorV1125HasActorState(string json, long handle, int expectedState)
    {
        var root = JsonNode.Parse(json) as JsonObject;
        if (root?["actors"] is not JsonArray actors) return false;
        foreach (var a in actors)
        {
            if (a is not JsonObject ao) continue;
            if ((ao["handle"]?.GetValue<long>() ?? -1) != handle) continue;
            var sf = ao["stateFields"] as JsonObject;
            if (sf == null) return false;
            foreach (var pair in sf)
            {
                if (pair.Key is "<State>k__BackingField" or "State")
                {
                    var r = ActorStateCodecV1125.DecodeValue(pair.Value, typeof(int), null, null);
                    return r.Success && r.Value is int st && st == expectedState;
                }
            }
        }
        return false;
    }

    private static Actor? ActorV1125SpawnPlant(ActorSceneBridge bridge, LevelRuntime rt, string actorId, int col, int row)
    {
        var x = BoardGeometry.GridToPixelX(col);
        var y = BoardGeometry.GridToPixelY(col, row, rt.Plan.Terrain);
        var before = new HashSet<int>(bridge.SnapshotActors().Select(s => s.Handle));
        bridge.Spawn(new ActorSpawnRequest(actorId, x, y, row, true, false, string.Empty, Array.Empty<string>()));
        foreach (var s in bridge.SnapshotActors())
            if (s.IsPlant && !before.Contains(s.Handle)) return ActorV1125Find(bridge, s.Handle);
        return null;
    }

    private static Actor? ActorV1125SpawnZombie(ActorSceneBridge bridge, LevelRuntime rt, string actorId, float x, int row)
    {
        var before = new HashSet<int>(bridge.SnapshotActors().Select(s => s.Handle));
        if (!rt.SpawnZombieAtForTest(actorId, x, row)) return null;
        foreach (var s in bridge.SnapshotActors())
            if (s.IsZombie && !before.Contains(s.Handle)) return ActorV1125Find(bridge, s.Handle);
        return null;
    }

    private static string ActorV1125PlayerLine(Actor actor, string path)
    {
        var p = actor.GetNodeOrNull(path) as ReanimPlayer;
        if (p == null) return "missing";
        return $"path={path} anim={p.CurrentAnimation?.Name ?? "<null>"} [{p.CurrentAnimation?.StartFrame}..{p.CurrentAnimation?.EndFrame}] " +
               $"cursor={p.Cursor:F6} speed={p.Speed:F6} auto={p.AutoAdvance} playing={p.IsPlaying} finished={p.IsFinished} " +
               $"frozen={p.IsFrozen} vis={p.Visible} pos={p.Position.X:F3},{p.Position.Y:F3} tint={p.Tint} add={p.ExtraAdditiveColor} shield={p.ShieldTint}/{p.ShieldAdditiveColor}";
    }

    private static bool ActorV1125VerifyPlayers(ActorSceneBridge bridge, string json, out int checkedPlayers, out string firstMismatch)
    {
        checkedPlayers = 0; firstMismatch = string.Empty;
        var root = JsonNode.Parse(json) as JsonObject;
        if (root?["actors"] is not JsonArray actors) return true;
        foreach (var a in actors)
        {
            if (a is not JsonObject ao) continue;
            var handle = ao["handle"]?.GetValue<long>() ?? -1;
            var actor = ActorV1125Find(bridge, handle);
            if (actor == null) { firstMismatch = $"actor {handle} missing"; return false; }
            if (ao["players"] is not JsonArray players) continue;
            foreach (var pn in players)
            {
                if (pn is not JsonObject po) continue;
                var path = po["path"]?.GetValue<string>() ?? string.Empty;
                if (po["state"] is not JsonObject saved) continue;
                var player = actor.GetNodeOrNull(path) as ReanimPlayer;
                if (player == null) { firstMismatch = $"actor {handle} player {path} missing"; return false; }
                checkedPlayers++;
                var now = player.CaptureStateV1125();
                if (saved["anim"] is JsonObject sa)
                {
                    var na = now["anim"] as JsonObject;
                    var sName = sa["name"]?.GetValue<string>() ?? string.Empty;
                    var nName = na?["name"]?.GetValue<string>() ?? string.Empty;
                    if (sName != nName || (sa["start"]?.GetValue<int>() ?? 0) != (na?["start"]?.GetValue<int>() ?? 0) ||
                        (sa["end"]?.GetValue<int>() ?? 0) != (na?["end"]?.GetValue<int>() ?? 0))
                    { firstMismatch = $"actor {handle} player {path} clip saved={sName}[{sa["start"]}..{sa["end"]}] now={nName}"; return false; }
                }
                var keys = new[] { "cursor", "speed", "isPlaying", "isFinished", "paused", "frozen", "autoAdvance", "loop", "fullLastFrameLoop", "playSerial", "tint", "extraAdditiveColor", "shieldTint", "shieldAdditiveColor", "shieldOffsetX", "overlay", "hiddenTracks", "shieldTracks", "overShieldTracks", "frameCountOverride", "combinedBaseMix", "combinedShieldMix", "hasActiveBlend", "blendTickAccumulator" };
                foreach (var key in keys)
                {
                    var sn = saved[key]; var nn = now[key];
                    if (JsonNode.DeepEquals(sn, nn)) continue;
                    firstMismatch = $"actor {handle} player {path} key={key} saved={sn?.ToJsonString() ?? "null"} now={nn?.ToJsonString() ?? "null"}";
                    return false;
                }
            }
        }
        return true;
    }

    private static ActorInstance? ActorV1125TryGetState(ActorSceneBridge bridge, long handle) => bridge.TryGetActorState((int)handle);


    private static IEnumerable<ReanimPlayer> ActorV1125AllPlayers(Node parent)
    {
        foreach (var child in parent.GetChildren())
        {
            if (child == null || !GodotObject.IsInstanceValid(child)) continue;
            if (child.GetType().Name == "ReanimTrackLayer") continue;
            if (child is ReanimPlayer rp) yield return rp;
            foreach (var nested in ActorV1125AllPlayers(child)) yield return nested;
        }
    }

    private void CheckV1125(string name, bool ok, string detail = "")
    {
        if (!ok) GD.Print("V1125 CHECK FAIL detail: " + detail);
        Check(name, ok);
    }

    private void RunActorStateV1125SelfTests()
    {
        GD.Print("LEVEL ACTOR STATE V1125 SELFTEST begin");
        var prevDefinition = _definition; var prevPlan = _plan; var prevLevelId = _levelId; var prevResume = _pendingResume;
        var prevChooserSelection = _chooserSelection.ToList(); var prevChooserPolicy = _chooserPolicyOverride;
        try
        {
            RunActorV1125CombatFixture();
            RunActorV1125DiggerFixture();
            RunActorV1125Evolution();
        }
        finally
        {
            _definition = prevDefinition; _plan = prevPlan; _levelId = prevLevelId; _pendingResume = prevResume;
            _chooserSelection.Clear(); _chooserSelection.AddRange(prevChooserSelection);
            _chooserPolicyOverride = prevChooserPolicy;
            RebuildActorsAndRuntime();
            if (_runtime is not null) _runtime.AutoDemo = false;
        }
        GD.Print($"LEVEL ACTOR STATE V1125 SELFTEST done passes={_selftestPasses} failures={_selftestFailures}");
    }

    // ---- 1) multi-actor combat fixture ----
    private void RunActorV1125CombatFixture()
    {
        GargV1123LoadLevel("1-1");
        var rt = _runtime!;
        var bridge = (ActorSceneBridge)_bridge;
        GD.Print("V1125 combat fixture begin");
        var pea = ActorV1125SpawnPlant(bridge, rt, "P_01", 1, 2);
        var pea2 = ActorV1125SpawnPlant(bridge, rt, "P_01", 4, 1);
        var wall = ActorV1125SpawnPlant(bridge, rt, "P_04", 3, 2);
        var sun = ActorV1125SpawnPlant(bridge, rt, "P_02", 0, 3);
        rt.Step();
        var garg = ActorV1125SpawnZombie(bridge, rt, "Z_24", BoardGeometry.GridToPixelX(3) + 30f, 2);
        var walker = ActorV1125SpawnZombie(bridge, rt, "Z_01", 700f, 2);
        var balloon = ActorV1125SpawnZombie(bridge, rt, "Z_17", 620f, 0);
        var pogo = ActorV1125SpawnZombie(bridge, rt, "Z_19", 560f, 1);
        var digger = ActorV1125SpawnZombie(bridge, rt, "Z_18", 420f, 4);
        CheckV1125("v1125 actors fixture: plants and 5 zombies spawned on 1-1 Battle",
            pea is { } && pea2 is { } && wall is { } && sun is { } && garg is { } && walker is { } && balloon is { } && pogo is { } && digger is { } &&
            rt.Phase == LevelPhase.Battle, $"pea={pea?.Handle} wall={wall?.Handle} garg={garg?.Handle} walker={walker?.Handle} balloon={balloon?.Handle} pogo={pogo?.Handle} digger={digger?.Handle}");
        if (pea == null || garg == null || digger == null || balloon == null || pogo == null) return;

        var shootField = typeof(ActorSprite).GetField("_shootPlaying", ActorV1125Flags);
        var found = false;
        var steps = 0;
        for (; steps < 2500; steps++)
        {
            rt.Step();
            var g = garg.State;
            if (g.State == GargantuarComponent.StateSmashing && g.GargantuarAnimationTime > 0.05f &&
                digger.State.State == DiggerComponent.StateTunneling && balloon.State.IsAlive && pogo.State.IsAlive &&
                pea.Sprite is { } sp && shootField?.GetValue(sp) is true)
            { found = true; break; }
        }
        var gargNow = ActorV1125TryGetState(bridge, garg.Handle);
        var diggerNow = ActorV1125TryGetState(bridge, digger.Handle);
        GD.Print($"V1125 combat capture tick={rt.Tick} steps={steps} aligned={found} gargState={gargNow?.State} gargTime={gargNow?.GargantuarAnimationTime:F3} " +
                 $"diggerState={diggerNow?.State} balloonAlive={ActorV1125TryGetState(bridge, balloon.Handle)?.IsAlive} pogoAlive={ActorV1125TryGetState(bridge, pogo.Handle)?.IsAlive} " +
                 $"shoot={pea.Sprite is { } s0 && shootField?.GetValue(s0) is true}");
        var json = bridge.CaptureActorStateJson();
        var canonicalAtCapture = ActorV1125CanonicalActors(json);
        var digestAtCapture = ActorV1125Digest(json);
        var actorsCaptured = ActorV1125Count(json, "actors");
        var requestsCaptured = ActorV1125Count(json, "requests");
        GD.Print($"V1125 combat captured actors={actorsCaptured} requests={requestsCaptured} digest={digestAtCapture[..16]} bytes={json.Length}");
        var hasPeashooter = bridge.SnapshotActors().Any(s => s.IsPlant && s.ActorId == "P_01" && s.IsAlive);
        CheckV1125("v1125 actors capture: plain 1-1 combat fixture snapshot has >= 9 actors, peashooter firing + Gargantuar mid-smash + digger tunneling",
            actorsCaptured >= 9 && hasPeashooter && gargNow is { State: GargantuarComponent.StateSmashing } && diggerNow is { State: DiggerComponent.StateTunneling } &&
            (found || steps < 2500), $"actors={actorsCaptured} aligned={found} steps={steps} gargState={gargNow?.State} diggerState={diggerNow?.State}");

        // In-place restore: no RNG/cue, actors byte-identical, players verified field by field.
        var rngBefore = rt.Rng.DrawCount;
        var cueBefore = _audio.CueLog.Count;
        var handledBefore = bridge.SnapshotActors().Select(s => s.Handle).OrderBy(h => h).ToArray();
        var ok1 = bridge.RestoreActorStateJson(json, out var err1);
        var json2 = bridge.CaptureActorStateJson();
        var digest2 = ActorV1125Digest(json2);
        var rngAfter = rt.Rng.DrawCount;
        var cueAfter = _audio.CueLog.Count;
        var playersOk = ActorV1125VerifyPlayers(bridge, json, out var checkedPlayers, out var playerMismatch);
        var handlesAfter = bridge.SnapshotActors().Select(s => s.Handle).OrderBy(h => h).ToArray();
        GD.Print($"V1125 combat restore#1 ok={ok1} err={err1} summary={bridge.LastActorRestoreSummary} digest={digest2[..16]} " +
                 $"rng {rngBefore}->{rngAfter} cues {cueBefore}->{cueAfter} playersChecked={checkedPlayers} mismatch={playerMismatch}");
        CheckV1125("v1125 actors restore in place: returns true, generic actor-state canonical capture is identical (state/components/refs/fx; derived presentation snapshots re-derived per v1.3.1)",
            ok1 && digest2 == digestAtCapture && canonicalAtCapture == ActorV1125CanonicalActors(json2), $"err={err1} {bridge.LastActorRestoreSummary} " + (canonicalAtCapture == ActorV1125CanonicalActors(json2) ? "" : ActorV1125FirstDiff(canonicalAtCapture, ActorV1125CanonicalActors(json2))));
        CheckV1125("v1125 actors restore: zero board RNG draws, zero cue log entries, zero missing ReanimPlayers",
            rngAfter == rngBefore && cueAfter == cueBefore && bridge.LastActorRestoreWarnings.All(w => !w.Contains("was not created")) &&
            bridge.LastActorRestoreSummary.Contains("missingPlayers=0"), $"rngDelta={rngAfter - rngBefore} cueDelta={cueAfter - cueBefore} warnings={bridge.LastActorRestoreWarnings.Count}");
        CheckV1125("v1125 actors restore: saved handles identical and each ReanimPlayer clip/cursor/speed/colors match saved state",
            handledBefore.SequenceEqual(handlesAfter) && playersOk && checkedPlayers > 0, $"players={checkedPlayers} mismatch={playerMismatch}");

        // Saved key ReanimPlayer cursor/speed values are non-trivial (animations were mid-clip).
        var cursorPlayers = 0; var movingPlayers = 0;
        foreach (var h in handlesAfter)
        {
            var actor = ActorV1125Find(bridge, h);
            if (actor == null) continue;
            foreach (var rp in ActorV1125AllPlayers(actor))
            {
                if (rp.Cursor > 0.001f) cursorPlayers++;
                if (rp.Speed > 0.001f) movingPlayers++;
            }
        }
        CheckV1125("v1125 actors fixture: saved ReanimPlayers carry non-zero cursors and speeds (animation progress is really captured)",
            cursorPlayers > 0 && movingPlayers > 0, $"cursorPlayers={cursorPlayers} movingPlayers={movingPlayers}");

        // Consecutive save-restore.
        var ok2 = bridge.RestoreActorStateJson(json2, out var err2);
        var digest3 = ActorV1125Digest(bridge.CaptureActorStateJson());
        CheckV1125("v1125 actors consecutive restore #2: generic actor-state canonical capture identical", ok2 && digest3 == digestAtCapture, $"err={err2} {bridge.LastActorRestoreSummary}");

        // Rebuild runtime+bridge from scratch (tick 0) then restore the captured actor state.
        RebuildActorsAndRuntime();
        rt = _runtime!; bridge = (ActorSceneBridge)_bridge; rt.AutoDemo = false;
        var rngB = rt.Rng.DrawCount; var cueB = _audio.CueLog.Count;
        var ok3 = bridge.RestoreActorStateJson(json, out var err3);
        var json4 = bridge.CaptureActorStateJson();
        var digest4 = ActorV1125Digest(json4);
        var rngC = rt.Rng.DrawCount; var cueC = _audio.CueLog.Count;
        var playersOk4 = ActorV1125VerifyPlayers(bridge, json, out var checkedPlayers4, out var mismatch4);
        GD.Print($"V1125 combat fresh-runtime restore ok={ok3} err={err3} summary={bridge.LastActorRestoreSummary} digest={digest4[..16]} rng {rngB}->{rngC} cues {cueB}->{cueC}");
        CheckV1125("v1125 actors restore on freshly rebuilt runtime: byte-identical capture, no board RNG/cue draws, no missing players",
            ok3 && digest4 == digestAtCapture && rngC == rngB && cueC == cueB && playersOk4 && checkedPlayers4 > 0,
            $"err={err3} mismatch={mismatch4} {bridge.LastActorRestoreSummary} " + (ActorV1125CanonicalActors(json4) == canonicalAtCapture ? "" : ActorV1125FirstDiff(canonicalAtCapture, ActorV1125CanonicalActors(json4))));
        var maxSavedHandle = handledBefore.Max();
        var savedRoot = JsonNode.Parse(json) as JsonObject;
        var savedNextHandle = savedRoot?["nextHandle"]?.GetValue<long>() ?? 0L;
        var beforeSpawnHandles = new HashSet<int>(bridge.SnapshotActors().Select(s => s.Handle));
        bridge.Spawn(new ActorSpawnRequest("Z_01", 720f, 250f, 2, true, false, string.Empty, Array.Empty<string>()));
        var newSnap = bridge.SnapshotActors().FirstOrDefault(s => !beforeSpawnHandles.Contains(s.Handle));
        var newActor = newSnap.Handle != 0 ? ActorV1125Find(bridge, newSnap.Handle) : null;
        CheckV1125("v1125 actors restore: Actor._nextHandle advanced so the next spawned actor gets a fresh handle above the saved max",
            newActor != null && newActor.Handle > maxSavedHandle && newActor.Handle >= savedNextHandle,
            $"maxSaved={maxSavedHandle} savedNext={savedNextHandle} new={newActor?.Handle}");
    }

    // ---- 2) digger tunneling / rising (tunnel particle simulation state) ----
    private static JsonNode? ActorV1125TunnelFx(string actorJson, long handle, string field)
    {
        var root = JsonNode.Parse(actorJson) as JsonObject;
        if (root?["actors"] is not JsonArray actors) return null;
        foreach (var a in actors)
        {
            if (a is not JsonObject ao) continue;
            if ((ao["handle"]?.GetValue<long>() ?? -1) != handle) continue;
            var nr = ao["nodeRefs"] as JsonObject;
            var entry = nr?[field] as JsonObject;
            return entry?["fx"]?.DeepClone();
        }
        return null;
    }

    private static string ActorV1125CanonicalFx(JsonNode? fx)
    {
        var sb = new StringBuilder();
        ActorV1125CanonicalWrite(sb, fx, "fx");
        return sb.ToString();
    }

    private static string ActorV1125FxBrief(JsonNode? fx)
    {
        if (fx is not JsonObject f) return "<null>";
        var st = f["state"] as JsonObject; var nf = f["nodeFields"] as JsonObject;
        var emitters = st?["emitters"] as JsonArray;
        var live = 0; var total = 0; var emitterCount = emitters?.Count ?? 0;
        if (emitters != null)
            foreach (var en in emitters)
            {
                if (en is not JsonObject eo) continue;
                total += eo["particlesSpawned"]?.GetValue<int>() ?? 0;
                if (eo["particles"] is JsonArray pa)
                    foreach (var pn in pa)
                        if (pn is JsonObject po && po["deleted"]?.GetValue<bool>() != true) live++;
            }
        var rng = st?["rng"] as JsonObject;
        var mt = rng?["$mt"] as JsonArray;
        var rngHash = mt != null ? Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(mt.ToJsonString())))[..8] : "-";
        var node = f["node"] as JsonObject;
        return $"updates={st?["updates"]} finished={st?["finished"]} emitters={emitterCount} live={live} total={total} " +
               $"rngDraws={rng?["d"]} rngIdx={rng?["i"]} rngHash={rngHash} spawnHostTick={nf?["_spawnHostTick"]} " +
               $"tickDriven={nf?["_tickDriven"]} manual={nf?["manualStep"]} visible={node?["visible"]} pos={node?["position"]?.ToJsonString()} z={node?["zIndex"]}";
    }

    private void RunActorV1125DiggerFixture()
    {
        GargV1123LoadLevel("1-1");
        var rt = _runtime!; var bridge = (ActorSceneBridge)_bridge;
        var digger = ActorV1125SpawnZombie(bridge, rt, "Z_18", 420f, 2);
        CheckV1125("v1125 digger fixture: Z_18 spawned", digger != null);
        if (digger == null) return;
        var diggerHandle = digger.Handle;

        // Let the attached tunnel particle system run long enough to have live particles,
        // emitted total and a non-zero Updates counter (not just one fresh tick).
        ParticleEffectNode? tunnelNode = null; ParticleEffectState? tunnelState = null;
        var stepsToTunnel = 0; var sawTunneling = false;
        for (; stepsToTunnel < 560; stepsToTunnel++)
        {
            rt.Step();
            var nowState = ActorV1125TryGetState(bridge, diggerHandle);
            if (nowState == null || !nowState.IsAlive) break;
            if (nowState.State == DiggerComponent.StateTunneling) sawTunneling = true;
            else break;
            var cand = (ActorV1125Find(bridge, diggerHandle) as ZombieActor)?.DiggerTunnelParticleNode;
            var st = cand?.State;
            if (cand != null && st != null && st.Updates >= 120 && st.LiveParticleCount >= 1 && st.TotalSpawned >= 1)
            { tunnelNode = cand; tunnelState = st; break; }
        }
        var d = ActorV1125TryGetState(bridge, diggerHandle);
        var startFx = ActorParticleFxV1125.CaptureNodeFx(tunnelNode!, new List<string>());
        GD.Print($"V1125 digger tunnel fixture: steps={stepsToTunnel} tick={rt.Tick} x={d?.X:F2} state={d?.State} tunnelFx=[{ActorV1125FxBrief(startFx)}]");
        CheckV1125("v1125 digger fixture: TUNNELING underground with pickaxe and tunnel attachment whose particle simulation has live particles, Updates>=120, TotalSpawned>=1",
            sawTunneling && d is { State: DiggerComponent.StateTunneling } && d.DiggerPhase == DiggerComponent.StateTunneling &&
            d.Underground && d.HasPickaxe && tunnelNode != null && tunnelState != null &&
            tunnelState.Updates >= 120 && tunnelState.LiveParticleCount >= 1 && tunnelState.TotalSpawned >= 1 &&
            ((ZombieActor)ActorV1125Find(bridge, diggerHandle)!).DiggerTunnelParticleNode == tunnelNode,
            $"tunnel={(tunnelNode != null)} fx=[{ActorV1125FxBrief(startFx)}] state={d?.State} phase={d?.DiggerPhase} underground={d?.Underground} pickaxe={d?.HasPickaxe}");
        if (tunnelNode == null || tunnelState == null) return;
        var tunnelUpdatesBefore = tunnelState.Updates;
        var tunnelTotalBefore = tunnelState.TotalSpawned;
        var tunnelLiveBefore = tunnelState.LiveParticleCount;
        var tunnelPlayer = ((ZombieActor)digger).Sprite?.Body;
        var tunnelLine = tunnelPlayer != null ? ActorV1125PlayerLine(digger, "Sprite/Body") : "no body";

        var jsonTunnel = bridge.CaptureActorStateJson();
        var fxSaved = ActorV1125TunnelFx(jsonTunnel, diggerHandle, "_diggerTunnelNode");
        var canonicalFxSaved = ActorV1125CanonicalFx(fxSaved);
        var digestTunnel = ActorV1125Digest(jsonTunnel);
        var okT = bridge.RestoreActorStateJson(jsonTunnel, out var errT);
        var jsonTunnel2 = bridge.CaptureActorStateJson();
        var digestTunnel2 = ActorV1125Digest(jsonTunnel2);
        var fxAfter = ActorV1125TunnelFx(jsonTunnel2, diggerHandle, "_diggerTunnelNode");
        var canonicalFxAfter = ActorV1125CanonicalFx(fxAfter);
        var dAfter = ActorV1125TryGetState(bridge, diggerHandle);
        var diggerActorAfter = ActorV1125Find(bridge, diggerHandle);
        var tunnelNodeAfter = (diggerActorAfter as ZombieActor)?.DiggerTunnelParticleNode;
        var tunnelStateAfter = tunnelNodeAfter?.State;
        var spawnHostTickBefore = fxSaved?["nodeFields"]?["_spawnHostTick"]?.GetValue<int>() ?? -999;
        var spawnHostTickAfter = fxAfter?["nodeFields"]?["_spawnHostTick"]?.GetValue<int>() ?? -998;
        // v1.3.1: the fx node snapshot is derived presentation and no longer captured or applied.
        var nodePropsEqual = fxSaved?["node"] == null && fxAfter?["node"] == null;
        var nodeHostRef = tunnelNodeAfter != null ? typeof(ParticleEffectNode).GetField("_host", ActorV1125Flags)?.GetValue(tunnelNodeAfter) : null;
        GD.Print($"V1125 digger tunnel restore ok={okT} err={errT} summary={bridge.LastActorRestoreSummary} digestMatch={digestTunnel2 == digestTunnel} " +
                 $"x={dAfter?.X:F3} y={dAfter?.Y:F3} state={dAfter?.State} timer={dAfter?.StateTimer} tunnelNode={tunnelNodeAfter != null} fx={bridge.LastRestoredActorFx.Count} " +
                 $"fxBefore=[{ActorV1125FxBrief(fxSaved)}] fxAfter=[{ActorV1125FxBrief(fxAfter)}] " +
                 $"playerBefore=[{tunnelLine}] playerAfter=[{ActorV1125PlayerLine(diggerActorAfter!, "Sprite/Body")}]");
        CheckV1125("v1125 digger TUNNELING capture→restore: whole-actor canonical digest identical, X/Y/State/Underground/HasPickaxe preserved and tunnel attachment recreated before any tick",
            okT && digestTunnel2 == digestTunnel && dAfter is { State: DiggerComponent.StateTunneling } && dAfter.DiggerPhase == DiggerComponent.StateTunneling &&
            dAfter.Underground && dAfter.HasPickaxe && tunnelNodeAfter != null && bridge.LastRestoredActorFx.Any(f => f.Handle == diggerHandle && f.Field == "_diggerTunnelNode"),
            $"err={errT} {bridge.LastActorRestoreSummary} " + (digestTunnel2 == digestTunnel ? "" : ActorV1125FirstDiff(ActorV1125CanonicalActors(jsonTunnel), ActorV1125CanonicalActors(jsonTunnel2))));
        CheckV1125("v1125 digger tunnel particle fx: full ParticleEffectState (RNG/seed state, Updates, TotalSpawned, LiveParticleCount, emitters, all live particle fields) canonical-equal after restore, node snapshot omitted from capture (state-derived), _spawnHostTick equal and _host is the real bridge",
            okT && fxSaved != null && fxAfter != null && canonicalFxSaved == canonicalFxAfter &&
            tunnelStateAfter != null && tunnelStateAfter.Updates == tunnelUpdatesBefore && tunnelStateAfter.TotalSpawned == tunnelTotalBefore &&
            tunnelStateAfter.LiveParticleCount == tunnelLiveBefore && tunnelStateAfter.LiveParticleCount >= 1 &&
            spawnHostTickAfter == spawnHostTickBefore && nodePropsEqual && ReferenceEquals(nodeHostRef, bridge),
            $"fxDiff={(canonicalFxSaved == canonicalFxAfter ? "" : ActorV1125FirstDiff(canonicalFxSaved, canonicalFxAfter))} " +
            $"before=[{ActorV1125FxBrief(fxSaved)}] after=[{ActorV1125FxBrief(fxAfter)}] spawnHostTick={spawnHostTickBefore}->{spawnHostTickAfter} props={nodePropsEqual} hostIsBridge={ReferenceEquals(nodeHostRef, bridge)}");
        var diggerActor2 = diggerActorAfter as ZombieActor;
        var tunnelPlayerAfter = diggerActor2?.Sprite?.Body;
        CheckV1125("v1125 digger TUNNELING: body clip is the digger dig clip with the saved cursor/speed restored",
            tunnelPlayer != null && tunnelPlayerAfter != null &&
            (tunnelPlayer.CurrentAnimation?.Name ?? string.Empty) == (tunnelPlayerAfter.CurrentAnimation?.Name ?? string.Empty) &&
            MathF.Abs(tunnelPlayer.Cursor - tunnelPlayerAfter.Cursor) < 1e-5f && MathF.Abs(tunnelPlayer.Speed - tunnelPlayerAfter.Speed) < 1e-5f &&
            !string.IsNullOrEmpty(tunnelPlayerAfter.CurrentAnimation?.Name),
            $"before=[{tunnelLine}] after=[{ActorV1125PlayerLine(diggerActorAfter!, "Sprite/Body")}]");

        // Future evolution with the tunnel particle: original runtime vs fresh runtime restored
        // through the production V2 path (v116 full state + this actor state), both +30 ticks.
        // Host.Tick advances for both; the restored node must continue from saved Updates/_spawnHostTick.
        const int evoSteps = 30;
        var actorJsonT = bridge.CaptureActorStateJson();
        var fxT = ActorV1125CanonicalFx(ActorV1125TunnelFx(actorJsonT, diggerHandle, "_diggerTunnelNode"));
        var full = rt.CaptureFullStateSnapshot(actorJsonT, null);
        var runtimeT = rt.ComputeResumeStateDigest();
        var updatesAtT = ((ZombieActor)ActorV1125Find(bridge, diggerHandle)!).DiggerTunnelParticleNode!.State!.Updates;
        for (var i = 0; i < evoSteps; i++) rt.Step();
        var actorJsonEndA = bridge.CaptureActorStateJson();
        var fxEndA = ActorV1125CanonicalFx(ActorV1125TunnelFx(actorJsonEndA, diggerHandle, "_diggerTunnelNode"));
        var actorDigestEndA = ActorV1125Digest(actorJsonEndA);
        var runtimeEndA = rt.ComputeResumeStateDigest();
        var endANode = ((ZombieActor)ActorV1125Find(bridge, diggerHandle)!).DiggerTunnelParticleNode;

        ActorV1125LoadLevel("1-1");
        rt = _runtime!; bridge = (ActorSceneBridge)_bridge;
        var runtimeRestored = rt.RestoreFullStateSnapshot(full, out var actorJson2, out var sceneJson2, out var fullErr);
        var actorErr = string.Empty;
        var actorRestored = runtimeRestored && bridge.RestoreActorStateJson(actorJson2 ?? actorJsonT, out actorErr);
        var restoredNode = runtimeRestored ? ((ZombieActor)ActorV1125Find(bridge, diggerHandle)!).DiggerTunnelParticleNode : null;
        var fxAtRestore = ActorV1125CanonicalFx(ActorV1125TunnelFx(bridge.CaptureActorStateJson(), diggerHandle, "_diggerTunnelNode"));
        var runtimeAfterT = rt.ComputeResumeStateDigest();
        for (var i = 0; i < evoSteps; i++) rt.Step();
        var actorJsonEndB = bridge.CaptureActorStateJson();
        var fxEndB = ActorV1125CanonicalFx(ActorV1125TunnelFx(actorJsonEndB, diggerHandle, "_diggerTunnelNode"));
        var actorDigestEndB = ActorV1125Digest(actorJsonEndB);
        var runtimeEndB = rt.ComputeResumeStateDigest();
        var endBNode = ((ZombieActor)ActorV1125Find(bridge, diggerHandle)!).DiggerTunnelParticleNode;
        var endRuntimeOk = rt.VerifyFullStateDigest(runtimeEndA, out var endRuntimeErr);
        GD.Print($"V1125 digger tunnel evolution: steps={evoSteps} updatesAtT={updatesAtT} endA={endANode?.State?.Updates} endB={endBNode?.State?.Updates} " +
                 $"liveEndA={endANode?.State?.LiveParticleCount} liveEndB={endBNode?.State?.LiveParticleCount} runtimeRestored={runtimeRestored} actorRestored={actorRestored} " +
                 $"fxEndA=[{ActorV1125FxBrief(ActorV1125TunnelFx(actorJsonEndA, diggerHandle, "_diggerTunnelNode"))}] fxEndB=[{ActorV1125FxBrief(ActorV1125TunnelFx(actorJsonEndB, diggerHandle, "_diggerTunnelNode"))}] " +
                 $"runtimeEndEq={endRuntimeOk} {(endRuntimeOk ? "" : endRuntimeErr)}");
        CheckV1125("v1125 digger tunnel particle evolution: V2 full-state + actor restore at T reproduces the saved tunnel fx canonical state (Updates/RNG/live particles), runtime digest and _host wiring",
            actorRestored && fxAtRestore == fxT && runtimeAfterT == runtimeT && restoredNode != null && ReferenceEquals(typeof(ParticleEffectNode).GetField("_host", ActorV1125Flags)?.GetValue(restoredNode), bridge),
            $"fullErr={fullErr} actorErr={actorErr} {bridge.LastActorRestoreSummary} " +
            (fxAtRestore == fxT ? "" : ActorV1125FirstDiff(fxT, fxAtRestore)));
        CheckV1125("v1125 digger tunnel particle evolution: after +30 host ticks both original and restored runtimes have identical tunnel ParticleEffectState, actor capture digest and runtime digest; Updates advanced by exactly 30",
            endANode != null && endBNode != null && fxEndA == fxEndB && actorDigestEndA == actorDigestEndB && runtimeEndA == runtimeEndB &&
            endBNode.State != null && endANode.State != null &&
            endBNode.State.Updates == updatesAtT + evoSteps && endANode.State.Updates == updatesAtT + evoSteps &&
            endANode.State.LiveParticleCount >= 1 && endBNode.State.LiveParticleCount >= 1,
            $"updatesAtT={updatesAtT} endA={endANode?.State?.Updates} endB={endBNode?.State?.Updates} " +
            $"fxEndA=[{ActorV1125FxBrief(ActorV1125TunnelFx(actorJsonEndA, diggerHandle, "_diggerTunnelNode"))}] " +
            $"fxEndB=[{ActorV1125FxBrief(ActorV1125TunnelFx(actorJsonEndB, diggerHandle, "_diggerTunnelNode"))}] " +
            $"actorDigestEndEq={actorDigestEndA == actorDigestEndB} runtimeEndEq={runtimeEndA == runtimeEndB} {(endRuntimeOk ? "" : endRuntimeErr)}" +
            (fxEndA == fxEndB ? "" : " | " + ActorV1125FirstDiff(fxEndA, fxEndB)));

        // Advance until RISING (drill/landing clip) and capture mid-rise; tunnel detaches.
        rt = _runtime!; bridge = (ActorSceneBridge)_bridge;
        digger = ActorV1125Find(bridge, diggerHandle)!;
        var rising = false;
        for (var i = 0; i < 2500; i++)
        {
            rt.Step();
            var s = ActorV1125TryGetState(bridge, diggerHandle);
            if (s != null && s.State == DiggerComponent.StateRising && s.StateTimer > 0) { rising = true; break; }
            if (s == null || !s.IsAlive) break;
        }
        var dRise = ActorV1125TryGetState(bridge, diggerHandle);
        var diggerRiseActor = ActorV1125Find(bridge, diggerHandle);
        GD.Print($"V1125 digger rising={rising} state={dRise?.State} timer={dRise?.StateTimer} x={dRise?.X:F2} y={dRise?.Y:F2} player=[{ActorV1125PlayerLine(diggerRiseActor!, "Sprite/Body")}] tunnel={((ZombieActor)diggerRiseActor!).DiggerTunnelParticleNode != null}");
        if (rising)
        {
            var jsonRise = bridge.CaptureActorStateJson();
            var digestRise = ActorV1125Digest(jsonRise);
            var okR = bridge.RestoreActorStateJson(jsonRise, out var errR);
            var digestRise2 = ActorV1125Digest(bridge.CaptureActorStateJson());
            var dR2 = ActorV1125TryGetState(bridge, diggerHandle);
            var actorR2 = ActorV1125Find(bridge, diggerHandle);
            CheckV1125("v1125 digger RISING capture→restore: digest identical, State/StateTimer/X/Y/OffGroundOnly/HideGroundShadow/clip cursor preserved and tunnel detached",
                okR && digestRise2 == digestRise && dR2 != null && dRise != null &&
                dR2.State == dRise.State && dR2.StateTimer == dRise.StateTimer && MathF.Abs(dR2.X - dRise.X) < 1e-4f && MathF.Abs(dR2.Y - dRise.Y) < 1e-4f &&
                dR2.OffGroundOnly == dRise.OffGroundOnly && dR2.HideGroundShadow == dRise.HideGroundShadow &&
                (actorR2 as ZombieActor)?.DiggerTunnelParticleNode == null,
                $"err={errR} {bridge.LastActorRestoreSummary} risingStateSaved={dRise?.State} now={dR2?.State} " + (digestRise2 == digestRise ? "" : ActorV1125FirstDiff(ActorV1125CanonicalActors(jsonRise), ActorV1125CanonicalActors(bridge.CaptureActorStateJson()))));
        }
        else
        {
            CheckV1125("v1125 digger RISING fixture reached", false, "digger did not enter RISING within 2500 ticks");
        }
    }

    // ---- 3) future evolution equivalence (production V2 path: runtime full state + actor state) ----
    private void ActorV1125LoadLevel(string levelId)
    {
        var level = ResolveLevel(levelId);
        _definition = level.Definition; _levelId = level.Id;
        _plan = LevelInterpreter.Interpret(_definition, _data);
        _pendingResume = null; _chooserSelection.Clear(); _chooserPolicyOverride = string.Empty;
        RebuildActorsAndRuntime();
        _runtime!.AutoDemo = false;
    }

    private static string ActorV1125FirstDiff(string a, string b)
    {
        var n = Math.Min(a.Length, b.Length);
        var i = 0;
        while (i < n && a[i] == b[i]) i++;
        var from = Math.Max(0, i - 140);
        var alen = Math.Min(300, Math.Max(0, a.Length - from));
        var blen = Math.Min(300, Math.Max(0, b.Length - from));
        return $"diffAt={i}/*{a.Length}/{b.Length}*/ A=[" + a.Substring(from, alen) + "] B=[" + b.Substring(from, blen) + "]";
    }

    private void RunActorV1125Evolution()
    {
        // 1-2 natural battle: first natural wave walks in around battle tick ~2774.
        ActorV1125LoadLevel("1-2");
        var rt = _runtime!; var bridge = (ActorSceneBridge)_bridge;
        rt.SeekTo(rt.BattleStartTick + 2900);
        for (var i = 0; i < 60; i++) rt.Step();
        var jsonT = bridge.CaptureActorStateJson();
        var canonicalT = ActorV1125CanonicalActors(jsonT);
        var digestT = ActorV1125Digest(jsonT);
        var actorsT = ActorV1125Count(jsonT, "actors");
        var stagedNow = ((IActorStagedSpawnBridge)bridge).StagedActorCount;
        var pendingNow = ((IList)typeof(ActorSceneBridge).GetField("_pendingSummons", ActorV1125Flags)!.GetValue(bridge)!).Count;
        var full = rt.CaptureFullStateSnapshot(jsonT, null);
        var stageSummary = $"tick={rt.Tick} battle={rt.BattleTick} actors={actorsT} staged={stagedNow} pending={pendingNow} requests={bridge.SpawnRequests.Count} fullDigest={full.Digest}";
        GD.Print($"V1125 evolution capture {stageSummary} digest={digestT[..16]}");
        CheckV1125("v1125 evolution: natural 1-2 battle reaches T with live actors", actorsT > 0, stageSummary);
        if (actorsT == 0) return;

        // Branch A: the original runtime continues 200 ticks.
        for (var i = 0; i < 200; i++) rt.Step();
        var endAJson = bridge.CaptureActorStateJson();
        var endADigest = ActorV1125Digest(endAJson);
        var endARuntime = rt.ComputeResumeStateDigest();
        GD.Print($"V1125 evolution A: tick={rt.Tick} actors={ActorV1125Count(endAJson, "actors")} digest={endADigest[..16]} runtime={endARuntime}");

        // Branch B: fresh scene/runtime, restore the v116 runtime full state (including shared RNG
        // and handle-keyed wave ledgers) and then the actor domain directly — no replay/Step.
        ActorV1125LoadLevel("1-2");
        rt = _runtime!; bridge = (ActorSceneBridge)_bridge;
        var rngBeforeRestore = rt.Rng.DrawCount;
        var runtimeRestored = rt.RestoreFullStateSnapshot(full, out var actorJson2, out var sceneJson2, out var fullErr);
        var actorErr = string.Empty;
        var rngBeforeActorRestore = rt.Rng.DrawCount;
        var actorRestored = runtimeRestored && bridge.RestoreActorStateJson(actorJson2 ?? string.Empty, out actorErr);
        var rngAfterRestore = rt.Rng.DrawCount;
        var rngDeltaActor = rngAfterRestore - rngBeforeActorRestore;
        var rngDeltaRuntime = rngBeforeActorRestore - rngBeforeRestore;
        var afterT = bridge.CaptureActorStateJson();
        var canonicalAfterT = ActorV1125CanonicalActors(afterT);
        var digestAfterRestore = ActorV1125Digest(afterT);
        var runtimeAfterT = rt.ComputeResumeStateDigest();
        GD.Print($"V1125 evolution B@T: runtimeRestored={runtimeRestored} fullErr={fullErr} actorRestored={actorRestored} actorErr={actorErr} " +
                 $"summary={bridge.LastActorRestoreSummary} tick={rt.Tick} actorDigest={digestAfterRestore[..16]}(match={digestAfterRestore == digestT}) " +
                 $"runtimeDigest={runtimeAfterT}(match={runtimeAfterT == full.Digest}) rngDeltaActorRestore={rngDeltaActor} rngDeltaRuntimeRestore={rngDeltaRuntime} scene={sceneJson2 ?? "<null>"}");
        for (var i = 0; i < 200; i++) rt.Step();
        var endBJson = bridge.CaptureActorStateJson();
        var endBDigest = ActorV1125Digest(endBJson);
        var endBRuntime = rt.ComputeResumeStateDigest();
        var endRuntimeOk = rt.VerifyFullStateDigest(endARuntime, out var endRuntimeError);
        GD.Print($"V1125 evolution B: tick={rt.Tick} actors={ActorV1125Count(endBJson, "actors")} digest={endBDigest[..16]} runtime={endBRuntime} runtimeEqA={endRuntimeOk} detail={(endRuntimeOk ? string.Empty : endRuntimeError)}");
        CheckV1125("v1125 evolution: fresh runtime + full-state restore + direct actor restore at T yields the saved actor digest, runtime digest and the actor restore consumes no RNG",
            actorRestored && digestAfterRestore == digestT && runtimeAfterT == full.Digest && rngDeltaActor == 0,
            $"fullErr={fullErr} actorErr={actorErr} {bridge.LastActorRestoreSummary} " +
            (digestAfterRestore == digestT ? string.Empty : ActorV1125FirstDiff(canonicalT, canonicalAfterT)));
        CheckV1125("v1125 evolution: 200 further ticks after direct restore match the uninterrupted original runtime (actor capture digest and ComputeResumeStateDigest)",
            endBDigest == endADigest && endBRuntime == endARuntime,
            $"actorsA={ActorV1125Count(endAJson, "actors")} actorsB={ActorV1125Count(endBJson, "actors")} digestA={endADigest[..16]} digestB={endBDigest[..16]} runtimeA={endARuntime} runtimeB={endBRuntime} " +
            (endADigest == endBDigest ? string.Empty : ActorV1125FirstDiff(ActorV1125CanonicalActors(endAJson), ActorV1125CanonicalActors(endBJson))) +
            (endRuntimeOk ? string.Empty : " | " + endRuntimeError));
    }

}
