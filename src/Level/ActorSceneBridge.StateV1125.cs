using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Text.Json.Nodes;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Presentation.Actors;
using PVZGodotZP.Presentation.Reanim;

namespace PVZGodotZP.Level;

/// <summary>
/// v1.2.5 v1125-actor-state: complete actor-domain snapshot/restore for the scene bridge.
/// Capture covers every live actor (_actors in insertion order), pending summons, staged
/// wave actors (with request + buffered events), the diagnostic spawn-request list, dying
/// timers, the bridge flags and Actor._nextHandle. Per actor it stores the whole
/// ActorInstance field set (auto-property backing fields + private fields), every component
/// (type + fields), the runtime actor subclass fields, all ActorSprite fields, every
/// ReanimPlayer descendant (path relative to the actor: clip + frame range, cursor, speed,
/// blend counters, colors, shield sets, overlay transform, node props) and non-player
/// presentation node props. Restore rebuilds the actors with the saved handles through
/// Actor.Spawn with a private NullActorHost (no audio/events/requests/board RNG), overwrites
/// every saved field, rebuilds dynamic ReanimPlayers from the saved simulation state and
/// re-applies the saved player state, then invalidates every derived cache, recreates the
/// health labels and refreshes the presentation once without advancing any clock.
/// Sibling transient FX nodes under _entityLayer (armed particle/one-shot/corpse nodes) are
/// NOT in this JSON; their owning actor fields are recorded under nodeRefs and the digger
/// tunnel attachment is recreated from the restored state (returned in LastRestoredActorFx)
/// so the scene-level snapshot can attach the captured particle simulation state.
/// </summary>
public sealed partial class ActorSceneBridge
{
    public const string ActorStateSchemaV1125 = "pvz.actorstate/1";
    private const BindingFlags V1125Flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static;
    private bool _restoringActorStateV1125;
    private readonly List<string> _lastActorRestoreWarnings = new();
    private readonly List<(long Handle, string Field, string NodeName)> _lastRestoredActorFx = new();
    public string LastActorRestoreSummary { get; private set; } = string.Empty;
    public IReadOnlyList<string> LastActorRestoreWarnings => _lastActorRestoreWarnings;
    public IReadOnlyList<(long Handle, string Field, string NodeName)> LastRestoredActorFx => _lastRestoredActorFx;

    // ------------------------------------------------------------------ capture

    public string CaptureActorStateJson()
    {
        var warnings = new List<string>();
        var root = new JsonObject
        {
            ["schema"] = ActorStateSchemaV1125,
            ["versionCode"] = 1205,
            ["nextHandle"] = GetActorNextHandleV1125(),
            ["activeCount"] = _activeCount,
            ["anyMindControlled"] = _anyMindControlledZombie,
            ["tick"] = _host?.Tick ?? 0,
        };
        var actors = new JsonArray();
        foreach (var pair in _actors)
            actors.Add(CaptureActorV1125(pair.Value, "active", warnings));
        foreach (var actor in _pendingSummons)
            actors.Add(CaptureActorV1125(actor, "pending", warnings));
        foreach (var pair in _stagedActors)
        {
            var staged = pair.Value;
            var entry = CaptureActorV1125(staged.Actor, "staged", warnings);
            if (entry != null)
            {
                entry["stagedRequest"] = CaptureRequestV1125(staged.Request, warnings);
                var events = new JsonArray();
                if (staged.Events != null)
                    foreach (var evt in staged.Events)
                        events.Add(new JsonObject { ["kind"] = evt.Kind, ["actorId"] = evt.ActorId, ["value"] = evt.Value, ["text"] = evt.Text });
                entry["stagedEvents"] = events;
            }
            actors.Add(entry);
        }
        root["actors"] = actors;

        var requests = new JsonArray();
        foreach (var request in _requests) requests.Add(CaptureRequestV1125(request, warnings));
        root["requests"] = requests;
        var dying = new JsonArray();
        foreach (var pair in _dyingTicks)
            dying.Add(new JsonObject { ["handle"] = pair.Key, ["ticks"] = pair.Value });
        root["dyingTicks"] = dying;
        if (warnings.Count > 0)
        {
            var wa = new JsonArray();
            foreach (var warning in warnings) wa.Add(warning);
            root["captureWarnings"] = wa;
        }
        return root.ToJsonString();
    }

    private JsonObject? CaptureActorV1125(Actor actor, string slot, List<string> warnings)
    {
        if (actor == null || !GodotObject.IsInstanceValid(actor)) { warnings.Add($"invalid actor in slot {slot}"); return null; }
        var state = actor.State;
        var entry = new JsonObject
        {
            ["handle"] = state.Handle,
            ["actorId"] = state.ActorId.Value,
            ["slot"] = slot,
        };
        try
        {
            var refs = ActorStateRefRegistry.Build(state.Definition, state.Components.Select(c => (object?)c));
            var stateFields = ActorStateCodecV1125.EncodeFields(state, refs, (f, _) =>
                f.Name is not ("_components" or "Definition" or "<Definition>k__BackingField" or "SimulationHost" or "<SimulationHost>k__BackingField") &&
                f.FieldType != typeof(ActorDefinition) && !typeof(IActorHost).IsAssignableFrom(f.FieldType));
            entry["stateFields"] = stateFields;
            entry["stateRefs"] = new JsonObject
            {
                ["ActiveShoot"] = state.ActiveShoot != null && refs.TryGetIndex(state.ActiveShoot, out var iAs) ? iAs : -1,
                ["ProjectileDefinition"] = state.ProjectileDefinition != null && refs.TryGetIndex(state.ProjectileDefinition, out var iProj) ? iProj : -1,
                ["WalkOverride"] = state.WalkOverride != null && refs.TryGetIndex(state.WalkOverride, out var iWalk) ? iWalk : -1,
            };

            var components = new JsonArray();
            foreach (var component in state.Components)
            {
                components.Add(new JsonObject
                {
                    ["type"] = component.GetType().FullName,
                    ["fields"] = ActorStateCodecV1125.EncodeFields(component, refs, (f, v) =>
                        !ActorStateCodecV1125.IsConfigRefType(f.FieldType) &&
                        !(v != null && ActorStateCodecV1125.IsConfigRefType(v.GetType()))),
                });
            }
            entry["components"] = components;

            // Runtime actor subclass fields (Actor + ZombieActor/PlantActor partials).
            var actorFields = ActorStateCodecV1125.EncodeFields(actor, null, (f, v) =>
                !typeof(GodotObject).IsAssignableFrom(f.FieldType) &&
                !typeof(IActorHost).IsAssignableFrom(f.FieldType) &&
                !typeof(Delegate).IsAssignableFrom(f.FieldType) &&
                f.FieldType != typeof(ActorInstance) && f.FieldType != typeof(ActorSprite) &&
                f.FieldType != typeof(ActorCatalog) && f.FieldType != typeof(ReanimAssetLibrary) &&
                (v == null || !ActorStateCodecV1125.IsConfigRefType(v.GetType())) &&
                f.Name != "_attachedOneShots");
            entry["actorFields"] = actorFields;

            var nodeRefs = new JsonObject();
            foreach (var field in ActorStateCodecV1125.OrderedFields(actor.GetType()))
            {
                if (!typeof(GodotObject).IsAssignableFrom(field.FieldType)) continue;
                if (field.FieldType == typeof(ActorSprite)) continue;
                var value = field.GetValue(actor);
                if (value != null)
                {
                    var nr = new JsonObject { ["type"] = value.GetType().Name };
                    // v1.2.5 fix-tunnel-particles: attached ParticleEffectNodes own their complete
                    // ParticleEffectState (particles/emitters/RNG/counters). It is not reachable
                    // from LevelRuntime, so it must travel with the actor snapshot.
                    if (value is ParticleEffectNode particleNode)
                    {
                        var fx = ActorParticleFxV1125.CaptureNodeFx(particleNode, warnings);
                        if (fx != null) nr["fx"] = fx;
                    }
                    nodeRefs[field.Name] = nr;
                }
            }
            entry["nodeRefs"] = nodeRefs;
            var oneShots = typeof(Actor).GetField("_attachedOneShots", V1125Flags)?.GetValue(actor) as System.Collections.ICollection;
            entry["attachedOneShotCount"] = oneShots?.Count ?? 0;

            if (actor.Sprite is { } sprite)
            {
                entry["spriteFields"] = ActorStateCodecV1125.EncodeFields(sprite, null, (f, v) =>
                    !typeof(GodotObject).IsAssignableFrom(f.FieldType) &&
                    !typeof(Delegate).IsAssignableFrom(f.FieldType) &&
                    !typeof(ReanimPlayer).IsAssignableFrom(f.FieldType) &&
                    (v == null || (!ActorStateCodecV1125.IsConfigRefType(v.GetType()) && v is not ReanimPlayer)) &&
                    f.Name is not ("_extraHeads" or "_shadowSpec" or "_visual" or "_muzzle" or "_appearance" or "_armorAppearance"));
                entry["spriteNode"] = ActorStateCodecV1125Encode.NodeProps(sprite);
            }
            entry["actorNode"] = ActorStateCodecV1125Encode.NodeProps(actor);

            var players = new JsonArray();
            var nodes = new JsonArray();
            CollectNodeTreeV1125(actor, string.Empty, players, nodes);
            entry["players"] = players;
            entry["nodes"] = nodes;
            entry["idleAnimationOverride"] = actor.IdleAnimationOverride ?? string.Empty;
        }
        catch (Exception ex)
        {
            warnings.Add($"capture actor {state.Handle} failed: {ex.GetType().Name}: {ex.Message}");
        }
        return entry;
    }

    private static void CollectNodeTreeV1125(Node parent, string parentPath, JsonArray players, JsonArray nodes)
    {
        foreach (var child in parent.GetChildren())
        {
            if (child == null || !GodotObject.IsInstanceValid(child)) continue;
            if (child.GetType().Name == "ReanimTrackLayer") continue;
            var name = child.Name.ToString();
            var path = parentPath.Length == 0 ? name : parentPath + "/" + name;
            if (child is ReanimPlayer player)
            {
                players.Add(new JsonObject { ["path"] = path, ["state"] = player.CaptureStateV1125() });
                CollectNodeTreeV1125(player, path, players, nodes);
                continue;
            }
            if (child is Node2D n2)
                nodes.Add(new JsonObject { ["path"] = path, ["type"] = child.GetType().FullName, ["props"] = ActorStateCodecV1125Encode.NodeProps(n2) });
            if (child is Node) CollectNodeTreeV1125(child, path, players, nodes);
        }
    }

    private static JsonObject CaptureRequestV1125(ActorSpawnRequest r, List<string> warnings)
    {
        var hide = new JsonArray();
        if (r.HideTracks != null) foreach (var t in r.HideTracks) hide.Add(t);
        if (r.PreviewPosition != null) warnings.Add("spawn request PreviewPosition delegate is not serialized");
        return new JsonObject
        {
            ["actorId"] = r.ActorId, ["worldX"] = r.WorldX, ["worldY"] = r.WorldY, ["row"] = r.Row,
            ["aiEnabled"] = r.AiEnabled, ["isPreview"] = r.IsPreview, ["idleAnimation"] = r.IdleAnimation ?? string.Empty,
            ["hideTracks"] = hide, ["rollInitializeSpawnX"] = r.RollInitializeSpawnX, ["isFlagWave"] = r.IsFlagWave,
            ["staged"] = r.Staged, ["waveEntranceFade"] = r.WaveEntranceFade, ["zombieScale"] = r.ZombieScale,
            ["zombieHealthDivisor"] = r.ZombieHealthDivisor, ["groanPitchMin"] = r.GroanPitchMin, ["groanPitchMax"] = r.GroanPitchMax,
            ["imitaterTargetId"] = r.ImitaterTargetId ?? string.Empty, ["isImitaterCopy"] = r.IsImitaterCopy,
            ["leftFacingShooter"] = r.LeftFacingShooter, ["bodyHealthOverride"] = r.BodyHealthOverride,
            ["previewPoolAppearance"] = r.PreviewPoolAppearance,
        };
    }

    private static ActorSpawnRequest RestoreRequestV1125(JsonObject o)
    {
        var hide = new List<string>();
        if (o["hideTracks"] is JsonArray ha) foreach (var t in ha) if (t != null) hide.Add(t.GetValue<string>());
        return new ActorSpawnRequest(
            o["actorId"]?.GetValue<string>() ?? string.Empty,
            o["worldX"]?.GetValue<float>() ?? 0f,
            o["worldY"]?.GetValue<float>() ?? 0f,
            o["row"]?.GetValue<int>() ?? 0,
            o["aiEnabled"]?.GetValue<bool>() ?? true,
            o["isPreview"]?.GetValue<bool>() ?? false,
            o["idleAnimation"]?.GetValue<string>() ?? string.Empty,
            hide,
            o["rollInitializeSpawnX"]?.GetValue<bool>() ?? false,
            o["isFlagWave"]?.GetValue<bool>() ?? false,
            null,
            o["staged"]?.GetValue<bool>() ?? false,
            o["waveEntranceFade"]?.GetValue<bool>() ?? false,
            o["zombieScale"]?.GetValue<float>() ?? 1f,
            o["zombieHealthDivisor"]?.GetValue<int>() ?? 1,
            o["groanPitchMin"]?.GetValue<float>() ?? 0f,
            o["groanPitchMax"]?.GetValue<float>() ?? 0f,
            o["imitaterTargetId"]?.GetValue<string>() ?? string.Empty,
            o["isImitaterCopy"]?.GetValue<bool>() ?? false,
            o["leftFacingShooter"]?.GetValue<bool>() ?? false,
            o["bodyHealthOverride"]?.GetValue<int>() ?? 0,
            o["previewPoolAppearance"]?.GetValue<bool>() ?? false);
    }

    private static long GetActorNextHandleV1125() =>
        (long)(typeof(Actor).GetField("_nextHandle", V1125Flags)?.GetValue(null) ?? 0L);

    private static void AdvanceActorNextHandleV1125(long saved)
    {
        var field = typeof(Actor).GetField("_nextHandle", V1125Flags);
        if (field == null) return;
        var current = (long)(field.GetValue(null) ?? 0L);
        if (saved > current) field.SetValue(null, saved);
    }

    // ------------------------------------------------------------------ restore

    private sealed class ActorRestoreEntryV1125
    {
        public long Handle;
        public string ActorId = string.Empty;
        public string Slot = "active";
        public JsonObject StateFields = new();
        public JsonObject? StagedRequest;
        public JsonArray? StagedEvents;
        public JsonArray? Components;
        public JsonObject? ActorFields;
        public JsonObject? SpriteFields;
        public JsonObject? ActorNode;
        public JsonObject? SpriteNode;
        public JsonObject? NodeRefs;
        public JsonArray? Players;
        public JsonArray? Nodes;
        public string IdleAnimation = string.Empty;
        public JsonObject? Source;
    }

    public bool RestoreActorStateJson(string json, out string error)
    {
        error = string.Empty;
        LastActorRestoreSummary = string.Empty;
        _lastActorRestoreWarnings.Clear();
        _lastRestoredActorFx.Clear();
        if (string.IsNullOrWhiteSpace(json)) { error = "actor state json is empty"; return false; }
        JsonObject? root;
        try { root = JsonNode.Parse(json) as JsonObject; }
        catch (Exception ex) { error = "actor state json parse failed: " + ex.Message; return false; }
        if (root == null) { error = "actor state json root is not an object"; return false; }
        var schema = root["schema"]?.GetValue<string>();
        if (!string.Equals(schema, ActorStateSchemaV1125, StringComparison.Ordinal))
        { error = $"unsupported actor state schema '{schema ?? "<null>"}'"; return false; }
        if (_restoringActorStateV1125) { error = "nested actor state restore is not reentrant"; return false; }
        if (_host == null || _entityLayer == null || _catalog == null || !RendersVisuals || _assets.ReanimLibrary == null)
        { error = "bridge not initialized: host/entityLayer/catalog/assets required"; return false; }
        if (root["actors"] is not JsonArray actorArray) { error = "actor state has no actors array"; return false; }

        var entries = new List<ActorRestoreEntryV1125>();
        var handles = new HashSet<long>();
        foreach (var node in actorArray)
        {
            if (node is not JsonObject ao) { error = "actor entry is not an object"; return false; }
            var e = new ActorRestoreEntryV1125
            {
                Handle = ao["handle"]?.GetValue<long>() ?? 0,
                ActorId = ao["actorId"]?.GetValue<string>() ?? string.Empty,
                Slot = ao["slot"]?.GetValue<string>() ?? "active",
                StateFields = ao["stateFields"] as JsonObject ?? new JsonObject(),
                StagedRequest = ao["stagedRequest"] as JsonObject,
                StagedEvents = ao["stagedEvents"] as JsonArray,
                Components = ao["components"] as JsonArray,
                ActorFields = ao["actorFields"] as JsonObject,
                SpriteFields = ao["spriteFields"] as JsonObject,
                ActorNode = ao["actorNode"] as JsonObject,
                SpriteNode = ao["spriteNode"] as JsonObject,
                NodeRefs = ao["nodeRefs"] as JsonObject,
                Players = ao["players"] as JsonArray,
                Nodes = ao["nodes"] as JsonArray,
                IdleAnimation = ao["idleAnimationOverride"]?.GetValue<string>() ?? string.Empty,
                Source = ao,
            };
            if (e.Handle <= 0) { error = $"invalid actor handle {e.Handle}"; return false; }
            if (!handles.Add(e.Handle)) { error = $"duplicate actor handle {e.Handle}"; return false; }
            if (!ActorId.TryParse(e.ActorId, out _)) { error = $"invalid actor id '{e.ActorId}' (handle {e.Handle})"; return false; }
            if (e.Slot is not ("active" or "pending" or "staged")) { error = $"invalid actor slot '{e.Slot}' (handle {e.Handle})"; return false; }
            if (e.Slot == "staged" && e.StagedRequest == null) { error = $"staged actor {e.Handle} has no stagedRequest"; return false; }
            if (e.Components == null || e.Players == null) { error = $"actor {e.Handle} state is incomplete"; return false; }
            entries.Add(e);
        }

        _restoringActorStateV1125 = true;
        var warnings = _lastActorRestoreWarnings;
        var failed = 0;
        var restoredPlayers = 0;
        var missingPlayers = 0;
        var actorsRestored = 0;
        try
        {
            ClearActorDomainForRestoreV1125();
            var silentHost = CreateSilentRestoreHostV1125(root, entries);
            foreach (var e in entries)
            {
                try
                {
                    var actor = RestoreOneActorV1125(e, silentHost, warnings, ref restoredPlayers, ref missingPlayers);
                    if (actor == null) { failed++; continue; }
                    actorsRestored++;
                    switch (e.Slot)
                    {
                        case "pending": _pendingSummons.Add(actor); break;
                        case "staged":
                            actor.Visible = false;
                            actor.SetProcess(false);
                            _stagedActors[e.Handle] = new StagedWaveActor
                            {
                                Actor = actor,
                                Request = RestoreRequestV1125(e.StagedRequest!) with { Staged = false },
                                Events = RestoreStagedEventsV1125(e.StagedEvents),
                            };
                            break;
                        default: _actors[e.Handle] = actor; break;
                    }
                }
                catch (Exception ex)
                {
                    failed++;
                    warnings.Add($"actor {e.Handle} ({e.ActorId}) restore failed: {ex.GetType().Name}: {ex.Message}");
                }
            }

            _requests.Clear();
            if (root["requests"] is JsonArray requests)
                foreach (var requestNode in requests)
                    if (requestNode is JsonObject ro) _requests.Add(RestoreRequestV1125(ro));
            _dyingTicks.Clear();
            if (root["dyingTicks"] is JsonArray dying)
                foreach (var dn in dying)
                    if (dn is JsonObject dO)
                        _dyingTicks[dO["handle"]?.GetValue<long>() ?? 0L] = dO["ticks"]?.GetValue<int>() ?? 0;
            _activeCount = root["activeCount"]?.GetValue<int>() ?? _actors.Count;
            _anyMindControlledZombie = root["anyMindControlled"]?.GetValue<bool>() ?? false;
            AdvanceActorNextHandleV1125(root["nextHandle"]?.GetValue<long>() ?? 0L);

            _snapshotCache = null;
            _tickSnapshotCache = null;
            _zombieInstancesCache = null;
            _plantInstancesCache = null;
            _tickDrivenChildren = null;
            _stagingEventsSink = null;
            InvalidateActorLists();
            RefreshHealthOverlays();

            LastActorRestoreSummary = $"actors={actorsRestored}/{entries.Count} active={_actors.Count} pending={_pendingSummons.Count} " +
                $"staged={_stagedActors.Count} requests={_requests.Count} dying={_dyingTicks.Count} " +
                $"players={restoredPlayers} missingPlayers={missingPlayers} fxNodes={_lastRestoredActorFx.Count} failed={failed} warnings={warnings.Count}";
            if (failed > 0)
            {
                error = $"actor state restore failed for {failed} actor(s); {LastActorRestoreSummary}";
                return false;
            }
            return true;
        }
        finally
        {
            _restoringActorStateV1125 = false;
        }
    }

    private static List<ActorSceneEvent> RestoreStagedEventsV1125(JsonArray? events)
    {
        var list = new List<ActorSceneEvent>();
        if (events != null)
            foreach (var n in events)
                if (n is JsonObject o)
                    list.Add(new ActorSceneEvent(o["kind"]?.GetValue<string>() ?? string.Empty,
                        o["actorId"]?.GetValue<int>() ?? 0, o["value"]?.GetValue<int>() ?? 0,
                        o["text"]?.GetValue<string>() ?? string.Empty));
        return list;
    }

    private void ClearActorDomainForRestoreV1125()
    {
        // Remove the old actors from the tree immediately before QueueFree so their node names
        // (Actor_<id>_<handle>) are free for the restored actors created later in this frame.
        void FreeActorV1125(Actor? actor)
        {
            if (actor == null || !GodotObject.IsInstanceValid(actor)) return;
            actor.GetParent()?.RemoveChild(actor);
            actor.QueueFree();
        }
        foreach (var actor in _actors.Values) FreeActorV1125(actor);
        foreach (var staged in _stagedActors.Values) FreeActorV1125(staged?.Actor);
        foreach (var actor in _pendingSummons) FreeActorV1125(actor);
        if (_entityLayer != null && GodotObject.IsInstanceValid(_entityLayer))
        {
            var stale = new List<Actor>();
            foreach (var child in _entityLayer.GetChildren()) if (child is Actor oldActor) stale.Add(oldActor);
            foreach (var oldActor in stale) FreeActorV1125(oldActor);
        }
        _actors.Clear();
        _stagedActors.Clear();
        _pendingSummons.Clear();
        _dyingTicks.Clear();
        _requests.Clear();
        _stagingEventsSink = null;
        _activeCount = 0;
        _anyMindControlledZombie = false;
        _snapshotCache = null;
        _tickSnapshotCache = null;
        _zombieInstancesCache = null;
        _plantInstancesCache = null;
        _tickDrivenChildren = null;
        ClearHealthOverlayLabels();
        InvalidateActorLists();
    }

    private NullActorHost CreateSilentRestoreHostV1125(JsonObject root, List<ActorRestoreEntryV1125> entries)
    {
        var host = new NullActorHost(0x5A1A7E5u);
        try { host.Terrain = (_host as LevelRuntime)?.Plan?.Terrain ?? TerrainKind.Day; } catch { }
        var night = false;
        var firstSprite = entries.FirstOrDefault()?.SpriteFields;
        if (firstSprite != null && firstSprite["_stageIsNight"] is JsonValue nv && nv.TryGetValue<bool>(out var nb)) night = nb;
        host.IsNight = night;
        var savedTick = root["tick"]?.GetValue<int>() ?? 0;
        typeof(NullActorHost).GetProperty("Tick", V1125Flags)?.SetValue(host, savedTick);
        return host;
    }

    private Actor? RestoreOneActorV1125(ActorRestoreEntryV1125 e, NullActorHost silentHost, List<string> warnings,
        ref int restoredPlayers, ref int missingPlayers)
    {
        ActorId.TryParse(e.ActorId, out var id);
        var stateType = typeof(ActorInstance);
        var x = ReadStateValueV1125<float>(e.StateFields, stateType, "X", 0f);
        var y = ReadStateValueV1125<float>(e.StateFields, stateType, "Y", 0f);
        var row = ReadStateValueV1125<int>(e.StateFields, stateType, "Row", 0);
        var aiEnabled = ReadStateValueV1125<bool>(e.StateFields, stateType, "AiEnabled", true);
        var isPreview = ReadStateValueV1125<bool>(e.StateFields, stateType, "IsPreview", false);
        var zombieScale = ReadStateValueV1125<float>(e.StateFields, stateType, "ZombieScale", 1f);
        var groanMin = ReadStateValueV1125<float>(e.StateFields, stateType, "GroanPitchMin", 0f);
        var groanMax = ReadStateValueV1125<float>(e.StateFields, stateType, "GroanPitchMax", 0f);

        // Hidden tracks are keyed by the sprite field captured from the source actor.
        List<string>? hideTracks = null;
        if (e.SpriteFields?["_lockedHidden"] is JsonArray hiddenArray)
        {
            hideTracks = new List<string>();
            foreach (var t in hiddenArray) if (t != null) hideTracks.Add(t.GetValue<string>());
        }
        ApplySavedNightV1125(e, silentHost);

        Actor actor;
        try
        {
            actor = Actor.Spawn(id, _catalog!, _assets.ReanimLibrary!, x, y, row, column: 0, aiEnabled: aiEnabled,
                isPreview: isPreview, host: silentHost, handle: e.Handle, idleAnimation: e.IdleAnimation,
                hideTracks: hideTracks, parent: _entityLayer, rollInitializeSpawnX: false, isFlagWave: false,
                previewPosition: null, relatedLeaderHandle: 0, summonSlot: -1, zombieScale: zombieScale,
                zombieHealthDivisor: 1, groanPitchMin: groanMin, groanPitchMax: groanMax, bodyHealthOverride: 0,
                previewPoolAppearance: false);
        }
        catch (Exception ex)
        {
            warnings.Add($"actor {e.Handle} ({e.ActorId}) Actor.Spawn failed: {ex.GetType().Name}: {ex.Message}");
            return null;
        }

        var state = actor.State;
        var refs = ActorStateRefRegistry.Build(state.Definition, state.Components.Select(c => (object?)c));

        // 1) ActorInstance fields (all auto-property backing fields + private fields).
        ActorStateCodecV1125.DecodeFields(state, e.StateFields, refs);

        // 2) Components: match by runtime type (same definition order) and restore fields.
        if (e.Components != null)
        {
            var used = new bool[state.Components.Count];
            foreach (var cn in e.Components)
            {
                if (cn is not JsonObject co) continue;
                var typeName = co["type"]?.GetValue<string>() ?? string.Empty;
                IActorComponent? match = null;
                for (var i = 0; i < state.Components.Count; i++)
                {
                    if (used[i]) continue;
                    if (string.Equals(state.Components[i].GetType().FullName, typeName, StringComparison.Ordinal))
                    { match = state.Components[i]; used[i] = true; break; }
                }
                if (match == null) { warnings.Add($"actor {e.Handle}: component {typeName} not found after spawn"); continue; }
                if (co["fields"] is JsonObject cf) ActorStateCodecV1125.DecodeFields(match, cf, refs);
            }
        }
        typeof(ActorInstance).GetProperty("SimulationHost", V1125Flags)?.SetValue(state, this);

        // 3) Actor/actor-subclass fields, then ActorSprite fields.
        if (e.ActorFields != null) ActorStateCodecV1125.DecodeFields(actor, e.ActorFields, null);
        if (actor.Sprite is { } sprite && e.SpriteFields != null)
            ActorStateCodecV1125.DecodeFields(sprite, e.SpriteFields, null);

        // 4) Health overlay label (Bind ran with the silent NullActorHost, so none was created).
        if (_healthOverlayStyle != null && !state.IsPreview && actor.HealthOverlay == null)
        {
            var label = CreateHealthOverlayLabel(actor);
            if (label != null)
                typeof(Actor).GetField("_healthOverlayLabel", V1125Flags)?.SetValue(actor, label);
        }

        // 5) Refresh the presentation once from the restored state (still with the silent host so
        //    no audio/events/requests can leak), then restore the saved player/node state on top.
        var frozen = ReadSavedBoolV1125(actor, "_animationsFrozen");
        if (!frozen)
        {
            try { actor.SyncVisualFrame(); }
            catch (Exception ex) { warnings.Add($"actor {e.Handle}: SyncVisualFrame failed: {ex.GetType().Name}: {ex.Message}"); }
        }

        // 5b) SyncVisualFrame is state-driven and may touch cached presentation fields
        //     (_last*Seek*, _shootPlaying, _lastMuzzle, _wasShotActive, anchor caches...). The
        //     saved fields are authoritative for the paused picture and for the next tick's
        //     dedupe, so write them back once more after the refresh pass.
        if (e.ActorFields != null) ActorStateCodecV1125.DecodeFields(actor, e.ActorFields, null);
        if (actor.Sprite is { } spriteAgain && e.SpriteFields != null)
            ActorStateCodecV1125.DecodeFields(spriteAgain, e.SpriteFields, null);
        // v1.2.6: SyncVisualFrame is state-driven and writes derived ActorInstance fields
        // (VisualMuzzleX/Y from the current visual pose in particular). The saved state fields
        // are authoritative for the paused picture and the next tick, so write them back once
        // more after the refresh pass (mirrored LEFTPEATER muzzle differed without this).
        ActorStateCodecV1125.DecodeFields(state, e.StateFields, refs);

        // 6) Dynamic player creation happened above; match saved players by relative node path.
        var restoredPaths = new HashSet<string>(StringComparer.Ordinal);
        if (e.Players != null)
        {
            foreach (var pn in e.Players)
            {
                if (pn is not JsonObject po) continue;
                var path = po["path"]?.GetValue<string>() ?? string.Empty;
                if (po["state"] is not JsonObject ps) continue;
                var player = string.IsNullOrEmpty(path) ? null : actor.GetNodeOrNull(path) as ReanimPlayer;
                if (player == null)
                {
                    missingPlayers++;
                    warnings.Add($"actor {e.Handle}: saved ReanimPlayer '{path}' was not created by the restored state");
                    continue;
                }
                restoredPaths.Add(path);
                if (!player.RestoreStateV1125(ps, out var perr))
                    warnings.Add($"actor {e.Handle} player '{path}': {perr}");
                else restoredPlayers++;
            }
        }
        var currentPlayers = new List<string>();
        var currentNodes = new List<(Node2D Node, string Path)>();
        CollectCurrentNodesV1125(actor, string.Empty, currentPlayers, currentNodes);
        foreach (var cp in currentPlayers)
            if (!restoredPaths.Contains(cp))
                warnings.Add($"actor {e.Handle}: player '{cp}' exists now but was not in the snapshot");

        // 7) Non-player node transforms/visibility (Sprite, butter overlay, digger tunnel wrapper...).
        if (e.Nodes != null)
        {
            foreach (var nn in e.Nodes)
            {
                if (nn is not JsonObject no) continue;
                var path = no["path"]?.GetValue<string>() ?? string.Empty;
                if (no["props"] is not JsonObject props) continue;
                var node = string.IsNullOrEmpty(path) ? null : actor.GetNodeOrNull(path) as Node2D;
                if (node != null) ActorStateCodecV1125Encode.ApplyNodeProps(node, props);
                else warnings.Add($"actor {e.Handle}: saved node '{path}' missing after restore");
            }
        }

        // 8) Root node props last. Position is owned by the simulation state: save can happen
        //    between ticks before a render frame moved the node, and the resume prompt expects
        //    the node to already show State.X/Y (the same value _Process would write). All
        //    other node properties (ZIndex/Visible/Modulate/Scale/Rotation) come from the saved
        //    node snapshot.
        if (e.ActorNode != null) ActorStateCodecV1125Encode.ApplyNodeProps(actor, e.ActorNode);
        actor.Position = new Vector2(state.X, state.Y);

        // 9) Bind the real bridge as the host for every subsequent tick/audio/event.
        typeof(Actor).GetField("Host", V1125Flags)?.SetValue(actor, this);

        // 10) Recreate actor-attached sibling FX nodes (digger tunnel) from the restored state so
        //     the board shows the attachment before the first tick; their internal particle
        //     simulation is restored by the scene-level snapshot through LastRestoredActorFx.
        RecreateAttachedEffectsV1125(actor, e, warnings);
        // The attachment creation consumed a particle ordinal; write the saved actor fields back
        // once more so _particleOrdinal and the attachment caches equal the save moment.
        if (e.ActorFields != null) ActorStateCodecV1125.DecodeFields(actor, e.ActorFields, null);
        if (actor.Sprite is { } spriteFinal && e.SpriteFields != null)
            ActorStateCodecV1125.DecodeFields(spriteFinal, e.SpriteFields, null);
        // v1.2.5 fix-tunnel-particles: write the complete attached ParticleEffectState back
        // into the (re)created ParticleEffectNode(s) and point their _host at the real bridge.
        RestoreAttachedEffectsV1125(actor, e, warnings);

        // The saved node properties are authoritative for staged/pending visibility.
        if (e.ActorNode?["visible"] is JsonValue vis && vis.TryGetValue<bool>(out var visible)) actor.Visible = visible;
        return actor;
    }

    private static void ApplySavedNightV1125(ActorRestoreEntryV1125 e, NullActorHost host)
    {
        if (e.SpriteFields?["_stageIsNight"] is JsonValue nv && nv.TryGetValue<bool>(out var nb)) host.IsNight = nb;
    }

    private static bool ReadSavedBoolV1125(Actor actor, string fieldName) =>
        typeof(Actor).GetField(fieldName, V1125Flags)?.GetValue(actor) is bool b && b;

    private static void CollectCurrentNodesV1125(Node parent, string parentPath, List<string> players, List<(Node2D Node, string Path)> nodes)
    {
        foreach (var child in parent.GetChildren())
        {
            if (child == null || !GodotObject.IsInstanceValid(child)) continue;
            if (child.GetType().Name == "ReanimTrackLayer") continue;
            var name = child.Name.ToString();
            var path = parentPath.Length == 0 ? name : parentPath + "/" + name;
            if (child is ReanimPlayer)
            {
                players.Add(path);
                CollectCurrentNodesV1125(child, path, players, nodes);
                continue;
            }
            if (child is Node2D n2) nodes.Add((n2, path));
            if (child is Node) CollectCurrentNodesV1125(child, path, players, nodes);
        }
    }

    private void RecreateAttachedEffectsV1125(Actor actor, ActorRestoreEntryV1125 e, List<string> warnings)
    {
        if (e.NodeRefs == null || e.NodeRefs.Count == 0) return;
        var state = actor.State;
        foreach (var pair in e.NodeRefs)
        {
            var fieldName = pair.Key;
            var savedType = (pair.Value as JsonObject)?["type"]?.GetValue<string>() ?? string.Empty;
            if (savedType != nameof(ParticleEffectNode)) continue; // one-shot/corpse nodes stay in the scene snapshot
            var field = ActorStateCodecV1125.FindField(actor.GetType(), fieldName);
            if (field == null) continue;
            if (field.GetValue(actor) is Node existing && GodotObject.IsInstanceValid(existing)) continue;
            try
            {
                if (fieldName == "_diggerTunnelNode" && state.Definition.Digger is { } digger &&
                    DiggerComponent.HasAttachedTunnelParticle(state))
                {
                    var m = actor.GetType().GetMethod("UpdateDiggerTunnelAttachment", V1125Flags);
                    if (m != null)
                    {
                        m.Invoke(actor, new object[] { digger });
                        if (field.GetValue(actor) is Node created && GodotObject.IsInstanceValid(created))
                            _lastRestoredActorFx.Add((e.Handle, fieldName, created.Name.ToString()));
                        else warnings.Add($"actor {e.Handle}: digger tunnel attachment not recreated");
                    }
                }
                else if (fieldName == "_catapultLowHealthSmokeNode")
                {
                    var m = actor.GetType().GetMethod("UpdateCatapultLowHealthSmoke", V1125Flags);
                    m?.Invoke(actor, null);
                    if (field.GetValue(actor) is Node created && GodotObject.IsInstanceValid(created))
                        _lastRestoredActorFx.Add((e.Handle, fieldName, created.Name.ToString()));
                }
                else if (fieldName == "_zamboniLowHealthSmokeNode")
                {
                    var m = actor.GetType().GetMethod("UpdateZamboniLowHealthSmoke", V1125Flags);
                    m?.Invoke(actor, null);
                    if (field.GetValue(actor) is Node created && GodotObject.IsInstanceValid(created))
                        _lastRestoredActorFx.Add((e.Handle, fieldName, created.Name.ToString()));
                }
                // Any other attached ParticleEffectNode field (e.g. _zamboniSmokeNode) is
                // created and restored generically by RestoreAttachedEffectsV1125 right after
                // the actor fields are written back.
            }
            catch (Exception ex)
            {
                warnings.Add($"actor {e.Handle}: recreate {fieldName} failed: {ex.GetType().Name}: {ex.Message}");
            }
        }
    }

    /// <summary>v1.2.5 fix-tunnel-particles: restore the full internal simulation state of every
    /// attached ParticleEffectNode recorded in nodeRefs (fx object). A node that the actor's own
    /// update path did not recreate (e.g. _zamboniSmokeNode) is created generically from the saved
    /// ParticleCatalog definition + saved transform, parented beside the actor exactly like
    /// Actor.SpawnActorParticle, and assigned back to the actor field so subsequent ticks and the
    /// bridge's SyncTickDrivenLimbParticles continue from the saved state (not from scratch).</summary>
    private void RestoreAttachedEffectsV1125(Actor actor, ActorRestoreEntryV1125 e, List<string> warnings)
    {
        if (e.NodeRefs == null || e.NodeRefs.Count == 0) return;
        foreach (var pair in e.NodeRefs)
        {
            if (pair.Value is not JsonObject nr) continue;
            if ((nr["type"]?.GetValue<string>() ?? string.Empty) != nameof(ParticleEffectNode)) continue;
            if (nr["fx"] is not JsonObject fx) continue;
            var field = ActorStateCodecV1125.FindField(actor.GetType(), pair.Key);
            if (field == null) { warnings.Add($"actor {e.Handle}: fx field '{pair.Key}' missing on {actor.GetType().Name}"); continue; }
            var node = field.GetValue(actor) as ParticleEffectNode;
            if (node == null || !GodotObject.IsInstanceValid(node))
            {
                node = CreateRestoredParticleNodeV1125(actor, pair.Key, fx, warnings);
                if (node == null) continue;
                field.SetValue(actor, node);
            }
            if (ActorParticleFxV1125.RestoreNodeFx(node, fx, this, warnings))
            {
                if (!_lastRestoredActorFx.Any(f => f.Handle == e.Handle && f.Field == pair.Key))
                    _lastRestoredActorFx.Add((e.Handle, pair.Key, node.Name.ToString()));
            }
            else
            {
                warnings.Add($"actor {e.Handle}: attached particle fx '{pair.Key}' state restore failed");
            }
        }
    }

    private ParticleEffectNode? CreateRestoredParticleNodeV1125(Actor actor, string fieldName, JsonObject fx, List<string> warnings)
    {
        if (fx["state"] is not JsonObject stateJson) return null;
        var defName = stateJson["definition"]?.GetValue<string>() ?? string.Empty;
        if (!ParticleCatalog.TryGet(defName, out var def))
        {
            warnings.Add($"actor {actor.State.Handle}: attached particle definition '{defName}' not found ({fieldName})");
            return null;
        }
        var cx = ActorParticleFxV1125.ReadFloatValue(stateJson["centerX"]);
        var cy = ActorParticleFxV1125.ReadFloatValue(stateJson["centerY"]);
        var state = new ParticleEffectState(def, cx, cy, 1u);
        var nf = fx["nodeFields"] as JsonObject;
        var spawnTick = nf?["_spawnHostTick"]?.GetValue<int>() ?? 0;
        var tickDriven = nf?["_tickDriven"]?.GetValue<bool>() ?? true;
        var node = new ParticleEffectNode { Name = fieldName.TrimStart('_') };
        node.Configure(state, _assets.ReanimLibrary, this, spawnTick, tickDriven);
        var parent = actor.GetParent();
        if (parent != null && actor.IsInsideTree())
        {
            parent.AddChild(node);
            node.Position = Vector2.Zero; // state coordinates are in the actor/parent world space
        }
        else
        {
            actor.AddChild(node);
            node.Position = new Vector2(-actor.State.X, -actor.State.Y);
        }
        return node;
    }

    private static T ReadStateValueV1125<T>(JsonObject fields, Type stateType, string propertyOrFieldName, T fallback)
    {
        try
        {
            var field = ActorStateCodecV1125.FindField(stateType, propertyOrFieldName) ??
                        ActorStateCodecV1125.FindField(stateType, "<" + propertyOrFieldName + ">k__BackingField");
            JsonNode? node = null;
            if (field != null)
            {
                if (!fields.TryGetPropertyValue(field.Name, out node))
                    node = null;
            }
            if (node == null && !fields.TryGetPropertyValue(propertyOrFieldName, out node)) node = null;
            if (node == null) return fallback;
            var result = ActorStateCodecV1125.DecodeValue(node, typeof(T), null, null);
            return result.Success && result.Value is T typed ? typed : fallback;
        }
        catch { return fallback; }
    }
}
