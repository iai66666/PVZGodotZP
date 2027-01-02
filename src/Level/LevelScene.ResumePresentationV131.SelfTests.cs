using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.Json.Nodes;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Presentation.Actors;
using PVZGodotZP.Presentation.Reanim;
using PVZGodotZP.UI.Startup;

namespace PVZGodotZP.Level;

/// <summary>v1.3.1 v131-resume-generic: resume presentation is DERIVED from generic state.
/// No plant/zombie species branch anywhere: the rules exercised here are the same generic
/// ones the live game uses (Actor.SyncVisualFrame / PlantActor state-driven sleep visuals /
/// Actor.SyncHealthOverlay / ActorRenderOrderRules.BattleZIndex / HealthOverlayRules).
/// Scenarios use a single plant species + a single zombie species each; a data-driven scan
/// then walks every plant (49) and zombie (33) definition one at a time and asserts the same
/// generic invariants after capture -> restore -> refresh.</summary>
public sealed partial class LevelScene
{
    private const BindingFlags V131Flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;

    private void V131Check(string name, bool ok, string detail = "")
    {
        Check(name, ok);
        GD.Print($"V1131 {(ok ? "ok" : "fail")} {name} :: {detail}");
    }

    private ActorSceneBridge V131Bridge => (ActorSceneBridge)_bridge;

    private static Actor? V131FindActor(ActorSceneBridge bridge, long handle)
    {
        var dict = typeof(ActorSceneBridge).GetField("_actors", V131Flags)?.GetValue(bridge) as System.Collections.IDictionary;
        return dict != null && dict.Contains(handle) ? dict[handle] as Actor : null;
    }

    private static List<Actor> V131ActorsInTree(ActorSceneBridge bridge)
    {
        var layer = typeof(ActorSceneBridge).GetField("_entityLayer", V131Flags)?.GetValue(bridge) as Node;
        var list = new List<Actor>();
        if (layer != null) foreach (var child in layer.GetChildren()) if (child is Actor a) list.Add(a);
        return list;
    }

    private static List<ReanimPlayer> V131SleepPlayers(Node root)
    {
        var list = new List<ReanimPlayer>();
        void Walk(Node n)
        {
            foreach (var child in n.GetChildren())
            {
                if (child is ReanimPlayer rp && rp.Name.ToString().Contains("Sleep", StringComparison.Ordinal)) list.Add(rp);
                Walk(child);
            }
        }
        Walk(root);
        return list;
    }

    private static int V131HealthLabelsUnder(Node root)
    {
        var n = 0;
        void Walk(Node node)
        {
            foreach (var child in node.GetChildren())
            {
                if (child is HealthOverlayLabel) n++;
                Walk(child);
            }
        }
        Walk(root);
        return n;
    }

    private static int V131CountCanvasItems(Node node)
    {
        var n = 0;
        foreach (var child in node.GetChildren())
        {
            if (child is CanvasItem) n++;
            n += V131CountCanvasItems(child);
        }
        return n;
    }

    private static int V131CountPlayers(Node root)
    {
        var n = 0;
        void Walk(Node node)
        {
            foreach (var child in node.GetChildren())
            {
                if (child is ReanimPlayer) n++;
                Walk(child);
            }
        }
        Walk(root);
        return n;
    }

    /// <summary>Generic per-actor resume invariants (no species switch).</summary>
    private static string V131Invariant(ActorSceneBridge bridge, Actor actor, bool requireHealth)
    {
        var st = actor.State;
        var derivedZ = ActorRenderOrderRules.BattleZIndex(st);
        if (actor.ZIndex != derivedZ) return $"ZIndex={actor.ZIndex} derived={derivedZ}";
        if (actor.Position.DistanceTo(new Vector2(st.X, st.Y)) > 0.01f) return "node position != State.X/Y";
        if (V131HealthLabelsUnder(actor) != 0) return "health label still parented under Actor";
        if (actor is PlantActor plantActor && plantActor.IsSleepingBody != st.Sleeping)
            return $"IsSleepingBody={plantActor.IsSleepingBody} State.Sleeping={st.Sleeping}";
        var visibleSleep = V131SleepPlayers(actor).Where(p => p.Visible).ToList();
        if (!st.IsZombie)
        {
            if (!st.Sleeping && visibleSleep.Count > 0) return "awake plant still shows Zzz";
            if (st.Sleeping && st.SleepAnimationRateFps > 0f && st.Definition.PlantSleep != null &&
                !string.IsNullOrWhiteSpace(st.Definition.PlantSleep.SleepReanim) &&
                !visibleSleep.Any(p => p.IsPlaying)) return "sleeping plant missing Zzz reanim";
        }
        else if (visibleSleep.Count > 0) return "zombie has a SleepReanimation player";
        if (requireHealth)
        {
            var label = actor.HealthOverlay;
            var hasVisibleBody = st.IsAlive || st.IsBurnedPhase || st.IsBobsledBurned;
            var ruleVisible = HealthOverlayRules.ShouldShow(st.IsPlant, st.IsZombie, hasVisibleBody, st.IsPreview, actor.Visible,
                bridge.PlantHealthDisplayEnabled, bridge.ZombieHealthDisplayEnabled, st.Health);
            var airborne = HealthOverlayRules.IsBungeeAirborneForHealthOverlay(st.IsBungeeZombie, st.Altitude, st.BungeeDropImmune);
            if (!ruleVisible || airborne)
            {
                // The generic overlay rule itself hides this actor (e.g. a Bungee airborne off-board).
                if (label != null && GodotObject.IsInstanceValid(label) && label.Visible)
                    return $"health label visible although ruleVisible={ruleVisible} bungeeAirborne={airborne}";
                return string.Empty;
            }
            if (label == null || !GodotObject.IsInstanceValid(label)) return "health label missing";
            if (!label.Visible) return "health label hidden";
            var style = bridge.HealthOverlayStyle;
            if (style == null) return "health style missing";
            var expected = st.IsZombie
                ? HealthOverlayRules.BuildZombieLines(st.BodyHealth, st.BodyMaxHealth, st.HelmetHealth, st.HelmetMaxHealth, st.ShieldHealth, st.ShieldMaxHealth, style.IsChinese)
                : HealthOverlayRules.BuildPlantLines(st.Health, st.MaxHealth);
            if (!label.Lines.SequenceEqual(expected)) return $"label lines [{string.Join("|", label.Lines)}] != [{string.Join("|", expected)}]";
            var row = Math.Clamp(st.Row, 0, HealthOverlayRules.MaxRows - 1);
            var parent = label.GetParent() as Node2D;
            var pname = st.IsZombie ? HealthOverlayRules.ZombieHealthLayerName(row) : HealthOverlayRules.PlantHealthLayerName(row);
            var pz = st.IsZombie ? HealthOverlayRules.ZombieHealthLayerZ(row) : HealthOverlayRules.PlantHealthLayerZ(row);
            if (parent == null || parent.Name != pname) return $"label parent {(parent?.Name.ToString() ?? "null")} != {pname}";
            if (parent!.ZIndex != pz) return $"label parent Z={parent.ZIndex} != {pz}";
            if (pz <= actor.ZIndex) return $"health layer Z={pz} <= actor Z={actor.ZIndex}";
            if (parent.GetParent() is not Node2D root2 || root2.Name != "EntityRoot") return "health layer not under EntityRoot";
        }
        return string.Empty;
    }

    private void V131EnableHealth(ActorSceneBridge bridge)
    {
        var style = bridge.HealthOverlayStyle ?? _healthOverlayStyle ?? HealthOverlayStyle.Create(_assets.Menu,
            _loc.IsChinese ? StartupLanguage.SimplifiedChinese : StartupLanguage.English);
        bridge.ConfigureHealthOverlay(style, true, true);
    }

    private bool V131CaptureAndRestore(bool reverseActorArray, out string savedJson, out string error)
    {
        savedJson = string.Empty; error = string.Empty;
        var bridge = V131Bridge;
        var json = bridge.CaptureActorStateJson();
        if (reverseActorArray)
        {
            if (JsonNode.Parse(json) is not JsonObject root || root["actors"] is not JsonArray arr) { error = "no actors array"; return false; }
            var items = arr.ToList();
            arr.Clear();
            for (var i = items.Count - 1; i >= 0; i--) arr.Add(items[i]!.DeepClone());
            json = root.ToJsonString();
        }
        savedJson = json;
        V126LoadLevel("1-1");
        var fresh = V131Bridge;
        V131EnableHealth(fresh);
        if (!fresh.RestoreActorStateJson(json, out error)) return false;
        RefreshPresentationAfterResumeRestore("v131-selftest");
        return true;
    }

    /// <summary>Canonical digest of ONLY the generic actor domain (ActorInstance stateFields,
    /// components, stateRefs, spawn/wave data, attached fx state, dying timers). Mirrors the
    /// v1125 selftest canonical contract: derived snapshots are excluded.</summary>
    private static string V131GenericDigest(string json)
    {
        static string Canon(JsonNode? n)
        {
            if (n is null) return "null";
            if (n is JsonObject o)
            {
                var sb = new StringBuilder("{");
                foreach (var key in o.Select(p => p.Key).OrderBy(k => k, StringComparer.Ordinal))
                {
                    if (key is "actorFields" or "spriteFields" or "actorNode" or "spriteNode" or "nodes" or "players" or "attachedOneShotCount") continue;
                    sb.Append(key).Append(':').Append(Canon(o[key])).Append(',');
                }
                return sb.Append('}').ToString();
            }
            if (n is JsonArray arr) return "[" + string.Join(",", arr.Select(Canon)) + "]";
            return n.ToJsonString();
        }
        var root = JsonNode.Parse(json) as JsonObject;
        var actors = root?["actors"] as JsonArray ?? new JsonArray();
        var sb = new StringBuilder();
        foreach (var actor in actors)
        {
            if (actor is not JsonObject ao) continue;
            if (ao["handle"] is not null && actors.IndexOf(actor) >= 0) sb.Append(ao["handle"]?.ToJsonString()).Append('|');
            sb.Append(Canon(actor)).Append('\n');
        }
        return Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes(sb.ToString()))).ToLowerInvariant();
    }

    /// <summary>Pollution fixture: tamper DERIVED presentation data inside a valid V2 actor-state
    /// JSON while the generic simulation state stays untouched. A state-derived restore must
    /// ignore every tampered node/actor/sprite field. No species branch: the first actor is used.</summary>
    private static JsonObject V131PolluteDerived(string json)
    {
        var root = (JsonObject)JsonNode.Parse(json)!;
        var actors = root["actors"] as JsonArray ?? new JsonArray();
        foreach (var node in actors)
        {
            if (node is not JsonObject actor) continue;
            {
                var an = actor["actorNode"] as JsonObject ?? new JsonObject();
                actor["actorNode"] = an;
                an["zIndex"] = 999; an["zAsRelative"] = false; an["visible"] = false;
                an["position"] = new JsonObject { ["x"] = 12345f, ["y"] = 6789f };
                an["rotation"] = 1.5f; an["scale"] = new JsonObject { ["x"] = 7f, ["y"] = 7f };
                an["skew"] = 0.7f; an["modulate"] = new JsonObject { ["r"] = 1f, ["g"] = 0f, ["b"] = 0f, ["a"] = 0.25f };
            }
            {
                var sn = actor["spriteNode"] as JsonObject ?? new JsonObject();
                actor["spriteNode"] = sn;
                sn["zIndex"] = 777; sn["visible"] = false; sn["position"] = new JsonObject { ["x"] = -9999f, ["y"] = -9999f };
                sn["modulate"] = new JsonObject { ["r"] = 0f, ["g"] = 0f, ["b" ] = 1f, ["a"] = 0.1f };
            }
            {
                var nodes = actor["nodes"] as JsonArray ?? new JsonArray();
                actor["nodes"] = nodes;
                if (nodes.Count == 0) nodes.Add(new JsonObject { ["path"] = "Sprite", ["type"] = "ActorSprite", ["props"] = new JsonObject() });
                foreach (var nn in nodes) if (nn is JsonObject no && (no["props"] = no["props"] as JsonObject ?? new JsonObject()) is JsonObject props)
                {
                    props["zIndex"] = 888; props["visible"] = false; props["position"] = new JsonObject { ["x"] = 5555f, ["y"] = 5555f };
                    props["rotation"] = 2f; props["scale"] = new JsonObject { ["x"] = 9f, ["y"] = 9f };
                }
            }
            if (actor["players"] is JsonArray players)
                foreach (var pn in players) if (pn is JsonObject po && po["state"] is JsonObject ps)
                {
                    var pnode = ps["node"] as JsonObject ?? new JsonObject();
                    ps["node"] = pnode;
                    pnode["zIndex"] = 666; pnode["visible"] = true; pnode["position"] = new JsonObject { ["x"] = 4321f, ["y"] = 4321f };
                    pnode["rotation"] = 0.9f; pnode["scale"] = new JsonObject { ["x"] = 0.1f, ["y"] = 0.1f };
                    ps["isPlaying"] = true;
                }
            if (actor["nodeRefs"] is JsonObject refs)
                foreach (var pair in refs.ToList())
                {
                    if (pair.Value is not JsonObject nr || nr["fx"] is not JsonObject fx) continue;
                    if (fx["node"] is JsonObject fnode)
                    {
                        fnode["visible"] = false; fnode["zIndex"] = 555; fnode["zAsRelative"] = false;
                        fnode["position"] = new JsonObject { ["x"] = 9999f, ["y"] = 9999f };
                        fnode["scale"] = new JsonObject { ["x"] = 4f, ["y"] = 4f }; fnode["rotation"] = 1.2f;
                        fnode["modulate"] = new JsonObject { ["r"] = 0.1f, ["g"] = 0.1f, ["b"] = 0.1f, ["a"] = 0.1f };
                    }
                }
            {
                var af = actor["actorFields"] as JsonObject ?? new JsonObject();
                actor["actorFields"] = af;
                af["_sleeping"] = true;
                af["_healthOverlayHasText"] = true; af["_healthOverlayLastHealth"] = 1; af["_healthOverlayLastMaxHealth"] = 1;
                af["_healthOverlayLastZombie"] = true; af["_healthOverlayLastChinese"] = false;
                af["_wasShotActive"] = true; af["_shootPlaying"] = true;
                af["_animationsFrozen"] = true;
            }
            {
                var sf = actor["spriteFields"] as JsonObject ?? new JsonObject();
                actor["spriteFields"] = sf;
                sf["_lastSeekGeneration"] = 12345; sf["_shootPlaying"] = true;
            }
            // Stale Zzz on a plant whose generic state is awake: append a SleepReanimation player snapshot.
            if (actor["players"] is JsonArray pl &&
                actor["stateFields"] is JsonObject stf && stf["Sleeping"] is JsonValue sl && sl.TryGetValue<bool>(out var sleeping) && !sleeping)
            {
                pl.Add(new JsonObject
                {
                    ["path"] = "SleepReanimation",
                    ["state"] = new JsonObject
                    {
                        ["node"] = new JsonObject { ["visible"] = true, ["isPlaying"] = true, ["zIndex"] = 0, ["position"] = new JsonObject { ["x"] = 1f, ["y"] = 1f } },
                        ["isPlaying"] = true, ["autoAdvance"] = false, ["cursor"] = 3.0, ["speed"] = 1.0,
                    },
                });
            }
        }
        return root;
    }
    private void RunResumePresentationV131SelfTests()
    {
        GD.Print("LEVEL RESUME PRESENTATION V131 SELFTEST begin");
        var prevDefinition = _definition; var prevPlan = _plan; var prevLevelId = _levelId; var prevResume = _pendingResume;
        var prevChooserSelection = _chooserSelection.ToList(); var prevChooserPolicy = _chooserPolicyOverride; var prevSelfTest = _selfTest;
        try
        {
            // ================= A. one plant (P_11 Fume, nocturnal) + one zombie (Z_01) ==================
            V126LoadLevel("2-1");
            var bridge = V131Bridge;
            V131EnableHealth(bridge);
            var p11 = (long)bridge.Spawn(new ActorSpawnRequest("P_11", BoardGeometry.GridToPixelX(2), BoardGeometry.GridToPixelY(2, 2, _runtime!.Plan.Terrain), 2, true, false, string.Empty, Array.Empty<string>())).Id;
            if (!_runtime.SpawnZombieAtForTest("Z_01", 520f, 2)) { V131Check("v131 fixture zombie spawn", false, "Z_01 spawn failed"); return; }
            var z01 = bridge.SnapshotActors().First(s => s.IsZombie).Handle;
            var fumeNight = V131FindActor(bridge, p11)!; var walker = V131FindActor(bridge, z01)!;
            fumeNight.SyncVisualFrame(); walker.SyncVisualFrame();
            var nightSleeping = fumeNight.State.Sleeping;
            var nightJson = bridge.CaptureActorStateJson();
            var handlesInCapture = (JsonNode.Parse(nightJson)!["actors"] as JsonArray)!.Select(a => a!["handle"]!.GetValue<long>()).ToList();
            V131Check("v131 capture writes actors in creation/handle order (canonical tree order for same-Z siblings)",
                handlesInCapture.SequenceEqual(handlesInCapture.OrderBy(h => h)) && handlesInCapture.Count == 2, $"handles=[{string.Join(",", handlesInCapture)}]");
            V131Check("v131 night Fume is awake and has no visible Zzz before capture", !nightSleeping && V131SleepPlayers(fumeNight).All(p => !p.Visible), $"sleeping={nightSleeping} sleepPlayers={V131CountPlayers(fumeNight)}");
            // Restore the NIGHT (awake) save into a fresh DAY runtime: Bind there creates the Zzz node from the day default.
            V126LoadLevel("1-1");
            bridge = V131Bridge; V131EnableHealth(bridge);
            var okA = bridge.RestoreActorStateJson(nightJson, out var errA);
            RefreshPresentationAfterResumeRestore("v131-selftest-A");
            var fumeRestored = V131FindActor(bridge, p11); var walkerRestored = V131FindActor(bridge, z01);
            var sleepLeft = fumeRestored == null ? -1 : V131SleepPlayers(fumeRestored).Count(p => p.Visible);
            V131Check("v131 Zzz: awake Fume restored from a night save into a day runtime (Bind default sleeping) ends awake with ZERO visible SleepReanimation (old code kept the Bind-created Zzz forever)",
                okA && fumeRestored != null && errA.Length == 0 && fumeRestored.State.Sleeping == false &&
                fumeRestored is PlantActor pa && pa.IsSleepingBody == false && sleepLeft == 0,
                $"ok={okA} err={errA} sleeping={fumeRestored?.State.Sleeping} isSleepingBody={(fumeRestored as PlantActor)?.IsSleepingBody} visibleZzz={sleepLeft}");
            V131Check("v131 restored actors derive ZIndex from ActorRenderOrderRules.BattleZIndex(State), never from the saved node snapshot",
                fumeRestored != null && walkerRestored != null && fumeRestored.ZIndex == ActorRenderOrderRules.BattleZIndex(fumeRestored.State) &&
                walkerRestored.ZIndex == ActorRenderOrderRules.BattleZIndex(walkerRestored.State),
                $"fumeZ={fumeRestored?.ZIndex}/{ActorRenderOrderRules.BattleZIndex(fumeRestored!.State)} walkerZ={walkerRestored?.ZIndex}/{ActorRenderOrderRules.BattleZIndex(walkerRestored!.State)}");
            V131Check("v131 health overlay text is derived from the restored state (saved Actor text caches captured with the overlay ON must not suppress SetLines)",
                fumeRestored != null && walkerRestored != null &&
                V131Invariant(bridge, fumeRestored, true).Length == 0 && V131Invariant(bridge, walkerRestored, true).Length == 0 &&
                fumeRestored.HealthOverlay != null && fumeRestored.HealthOverlay.Lines.Length > 0 && walkerRestored.HealthOverlay != null && walkerRestored.HealthOverlay.Lines.Length > 0 &&
                fumeRestored.HealthOverlay!.DisplayText == string.Join("\n", HealthOverlayRules.BuildPlantLines(fumeRestored.State.Health, fumeRestored.State.MaxHealth)) &&
                walkerRestored.HealthOverlay!.DisplayText == string.Join("\n", HealthOverlayRules.BuildZombieLines(walkerRestored.State.BodyHealth, walkerRestored.State.BodyMaxHealth, walkerRestored.State.HelmetHealth, walkerRestored.State.HelmetMaxHealth, walkerRestored.State.ShieldHealth, walkerRestored.State.ShieldMaxHealth, bridge.HealthOverlayStyle!.IsChinese)),
                $"plantText='{fumeRestored?.HealthOverlay?.DisplayText.Replace("\n", "|")}' zombieText='{walkerRestored?.HealthOverlay?.DisplayText.Replace("\n", "|")}' invP='{V131Invariant(bridge, fumeRestored!, true)}' invZ='{V131Invariant(bridge, walkerRestored!, true)}'");
            V131Check("v131 health label layers are above every actor core (EntityRoot child Z 583/584 rel vs actor row*10, parent EntityRoot)",
                fumeRestored != null && walkerRestored != null &&
                HealthOverlayRules.PlantHealthEffectiveZ(fumeRestored.State.Row) > HealthOverlayRules.EntityRootEffectiveZ + fumeRestored.ZIndex &&
                HealthOverlayRules.ZombieHealthEffectiveZ(walkerRestored.State.Row) > HealthOverlayRules.EntityRootEffectiveZ + walkerRestored.ZIndex &&
                HealthOverlayRules.PlantHealthLayerZ(fumeRestored.State.Row) > 485 && HealthOverlayRules.ZombieHealthLayerZ(walkerRestored.State.Row) > 485,
                $"plantLayerZ={HealthOverlayRules.PlantHealthLayerZ(fumeRestored!.State.Row)} zombieLayerZ={HealthOverlayRules.ZombieHealthLayerZ(walkerRestored!.State.Row)} actorZ={fumeRestored.ZIndex}");
            V131Check("v131 generic redraw: paused-prompt refresh runs the state pipeline on every actor and QueueRedraw on every CanvasItem descendant (all particle/flash/health/HUD layers, not a hard-coded 3-layer list)",
                ResumePresentationSyncedActors == 2 && ResumePresentationRedrawCount == V131CountCanvasItems(this) && ResumePresentationRedrawCount > 20,
                $"synced={ResumePresentationSyncedActors} redrawn={ResumePresentationRedrawCount} canvasItems={V131CountCanvasItems(this)}");
            // ---- polluted archive: derived snapshots tampered, generic state untouched ----
            var polluted = V131PolluteDerived(nightJson);
            var pollutedStr = polluted.ToJsonString();
            var pollutedFirst = (polluted["actors"] as JsonArray)?[0] as JsonObject;
            var pollutedTampered = pollutedFirst?["actorNode"]?["zIndex"]?.GetValue<int>() == 999;
            V126LoadLevel("1-1");
            bridge = V131Bridge; V131EnableHealth(bridge);
            var okP = bridge.RestoreActorStateJson(pollutedStr, out var errP);
            RefreshPresentationAfterResumeRestore("v131-selftest-polluted");
            var fumeP = V131FindActor(bridge, p11); var walkerP = V131FindActor(bridge, z01);
            var invFP = fumeP == null ? "missing" : V131Invariant(bridge, fumeP, true);
            var invWP = walkerP == null ? "missing" : V131Invariant(bridge, walkerP, true);
            var fumeNodeOk = fumeP != null &&
                fumeP.ZIndex == ActorRenderOrderRules.BattleZIndex(fumeP.State) &&
                MathF.Abs(fumeP.Position.X - fumeP.State.X) < 0.01f && MathF.Abs(fumeP.Position.Y - fumeP.State.Y) < 0.01f &&
                fumeP.Visible && MathF.Abs(fumeP.Rotation) < 1e-4f && MathF.Abs(fumeP.Scale.X - 1f) < 1e-3f && MathF.Abs(fumeP.Scale.Y - 1f) < 1e-3f &&
                fumeP.Modulate.R > 0.99f && fumeP.Modulate.G > 0.99f && fumeP.Modulate.B > 0.99f && fumeP.Modulate.A > 0.99f &&
                fumeP is PlantActor fpa && fpa.IsSleepingBody == false && fumeP.State.Sleeping == false &&
                V131SleepPlayers(fumeP).All(p => !p.Visible);
            V131Check("v131 POLLUTION: tampered actorNode/spriteNode/nodes/player-node Zzz(visible=true)/zIndex=999/visible=false/position/rotation/scale/modulate + stale _sleeping/_healthOverlay caches + _animationsFrozen are ALL ignored; restored presentation equals the state-derived result",
                pollutedTampered && okP && errP.Length == 0 && fumeP != null && walkerP != null && invFP.Length == 0 && invWP.Length == 0 && fumeNodeOk &&
                walkerP!.ZIndex == ActorRenderOrderRules.BattleZIndex(walkerP.State) && walkerP.Visible &&
                MathF.Abs(walkerP.Position.X - walkerP.State.X) < 0.01f && fumeP!.HealthOverlay != null && fumeP.HealthOverlay.Lines.Length > 0 &&
                walkerP.HealthOverlay != null && walkerP.HealthOverlay.Lines.Length > 0,
                $"tampered={pollutedTampered} ok={okP} err={errP} fumeZ={fumeP?.ZIndex}/{ActorRenderOrderRules.BattleZIndex(fumeP!.State)} fumeVisible={fumeP?.Visible} pos=({fumeP?.Position.X:F1},{fumeP?.Position.Y:F1}) rot={fumeP?.Rotation:F3} scale=({fumeP?.Scale.X:F2},{fumeP?.Scale.Y:F2}) modulate=({fumeP?.Modulate.R:F2},{fumeP?.Modulate.G:F2},{fumeP?.Modulate.B:F2},{fumeP?.Modulate.A:F2}) isSleepingBody={(fumeP as PlantActor)?.IsSleepingBody} zzzVisible={(fumeP == null ? -1 : V131SleepPlayers(fumeP).Count(p => p.Visible))} invF='{invFP}' invW='{invWP}'");
            // recapture convergence: capture -> restore -> capture keeps the generic actor domain identical.
            var recaptured = bridge.CaptureActorStateJson();
            var savedGeneric = V131GenericDigest(pollutedStr);
            var recapturedGeneric = V131GenericDigest(recaptured);
            var nightCleanGeneric = V131GenericDigest(nightJson);
            V131Check("v131 recapture convergence: fresh capture -> restore (old-style snapshot incl. tampered derived fields) -> re-capture has an identical GENERIC actor-domain digest (stateFields/components/stateRefs/fx/staged; derived snapshots excluded)",
                savedGeneric == recapturedGeneric && nightCleanGeneric == recapturedGeneric,
                $"saved={savedGeneric[..16]} recaptured={recapturedGeneric[..16]} clean={nightCleanGeneric[..16]}");

            // PLANTERN attached ParticleEffectNode (lantern_shine) pollution: fx node visible=false/zIndex=555.
            V126LoadLevel("1-1");
            bridge = V131Bridge; V131EnableHealth(bridge);
            var planHandle = (long)bridge.Spawn(new ActorSpawnRequest("P_26", BoardGeometry.GridToPixelX(2), BoardGeometry.GridToPixelY(2, 2, _runtime!.Plan.Terrain), 2, true, false, string.Empty, Array.Empty<string>())).Id;
            var planActor = V131FindActor(bridge, planHandle)!; planActor.SyncVisualFrame();
            var planJson = bridge.CaptureActorStateJson();
            var pollutedPlan = V131PolluteDerived(planJson).ToJsonString();
            V126LoadLevel("1-1");
            bridge = V131Bridge;
            var okPlan = bridge.RestoreActorStateJson(pollutedPlan, out var errPlan);
            RefreshPresentationAfterResumeRestore("v131-selftest-fx");
            var planRestored = V131FindActor(bridge, planHandle);
            var fxNodes = new List<ParticleEffectNode>();
            var entityLayer2 = typeof(ActorSceneBridge).GetField("_entityLayer", V131Flags)?.GetValue(bridge) as Node;
            void CollectFx(Node node)
            {
                foreach (var child in node.GetChildren())
                {
                    if (child is ParticleEffectNode fxNode && fxNode.Name.ToString().Contains("lantern_shine", StringComparison.OrdinalIgnoreCase)) fxNodes.Add(fxNode);
                    CollectFx(child);
                }
            }
            if (entityLayer2 != null) CollectFx(entityLayer2);
            V131Check("v131 POLLUTION attached fx: PLANTERN lantern_shine ParticleEffectNode saved node visible=false/zIndex=555/zAsRelative=false/position/scale/rotation/modulate tampering is ignored; the state-created ParticleEffectNode (Bind/state pipeline) exists visible with derived props (ZAsRelative derived from the particle z band)",
                okPlan && errPlan.Length == 0 && planRestored != null && fxNodes.Count > 0 && fxNodes.All(fx => fx.Visible && fx.ZIndex != 555 && MathF.Abs(fx.Rotation) < 1e-4f),
                $"ok={okPlan} err={errPlan} fxNodes={fxNodes.Count} visible={string.Join(",", fxNodes.Select(f => f.Visible ? 1 : 0))} z={string.Join(",", fxNodes.Select(f => f.ZIndex))} zr={string.Join(",", fxNodes.Select(f => f.ZAsRelative ? 1 : 0))} rot={string.Join(",", fxNodes.Select(f => f.Rotation.ToString("F2")))}");

            // Sleeping restore: day capture of Fume (asleep) -> fresh NIGHT runtime: Zzz must exist and play.
            V126LoadLevel("1-1");
            bridge = V131Bridge;
            var sleepHandle = (long)bridge.Spawn(new ActorSpawnRequest("P_11", BoardGeometry.GridToPixelX(2), BoardGeometry.GridToPixelY(2, 2, _runtime!.Plan.Terrain), 2, true, false, string.Empty, Array.Empty<string>())).Id;
            var dayFume = V131FindActor(bridge, sleepHandle)!;
            dayFume.SyncVisualFrame();
            var daySleeping = dayFume.State.Sleeping;
            var dayJson = bridge.CaptureActorStateJson();
            V126LoadLevel("2-1");
            bridge = V131Bridge;
            var okS = bridge.RestoreActorStateJson(dayJson, out var errS);
            RefreshPresentationAfterResumeRestore("v131-selftest-sleep");
            var sleepingRestored = V131FindActor(bridge, sleepHandle);
            var zzz = sleepingRestored == null ? new List<ReanimPlayer>() : V131SleepPlayers(sleepingRestored);
            V131Check("v131 Zzz (other direction): day(daytime-asleep) Fume save restored into a night runtime keeps State.Sleeping, IsSleepingBody and a visible/playing SleepReanimation",
                daySleeping && okS && sleepingRestored != null && sleepingRestored.State.Sleeping &&
                sleepingRestored is PlantActor spa && spa.IsSleepingBody && zzz.Any(p => p.Visible),
                $"daySleeping={daySleeping} ok={okS} err={errS} restoredSleeping={sleepingRestored?.State.Sleeping} zzz={zzz.Count(p => p.Visible)}");

            // ================= B. tree order: two same-species plants (P_02) + one zombie (Z_01) ==================
            V126LoadLevel("1-1");
            bridge = V131Bridge; V131EnableHealth(bridge);
            var terrain = _runtime!.Plan.Terrain;
            var hA = (long)bridge.Spawn(new ActorSpawnRequest("P_02", BoardGeometry.GridToPixelX(2), BoardGeometry.GridToPixelY(2, 2, terrain), 2, true, false, string.Empty, Array.Empty<string>())).Id;
            var hB = (long)bridge.Spawn(new ActorSpawnRequest("P_02", BoardGeometry.GridToPixelX(3), BoardGeometry.GridToPixelY(3, 2, terrain), 2, true, false, string.Empty, Array.Empty<string>())).Id;
            _runtime.SpawnZombieAtForTest("Z_01", 520f, 2);
            var hZ = bridge.SnapshotActors().First(s => s.IsZombie).Handle;
            // Same generic render-order sort gameplay runs after every plant spawn.
            typeof(ActorSceneBridge).GetMethod("SortPlantActorsBySourceRenderOrder", V131Flags)!.Invoke(bridge, null);
            foreach (var a in V131ActorsInTree(bridge)) a.SyncVisualFrame();
            var tracked = new HashSet<long> { hA, hB, hZ };
            var preOrder = V131ActorsInTree(bridge).Select(a => a.State.Handle).Where(tracked.Contains).ToList();
            var orderJson = bridge.CaptureActorStateJson();
            var okB = V131CaptureAndRestore(reverseActorArray: true, out _, out var errB);
            bridge = V131Bridge;
            var treeAfter = V131ActorsInTree(bridge).Select(a => a.State.Handle).Where(tracked.Contains).ToList();
            var expectedZombies = new[] { hZ }.OrderBy(h => h).ToList();
            var plantStackOk = true;
            var plantsPre = V131ActorsInTree(bridge).Where(a => a.State.IsPlant).ToList();
            var expectedPlantOrder = plantsPre.Select(a => a.State.Handle).OrderBy(h => V131FindActor(bridge, h) == null ? 0 : PlantStackRules.RenderOrderOffset(V131FindActor(bridge, h)!.State.Definition, V131FindActor(bridge, h)!.State.X)).ToList();
            var postPlants = V131ActorsInTree(bridge).Where(a => a.State.IsPlant).ToList();
            for (var i = 1; i < postPlants.Count; i++)
                if (PlantStackRules.RenderOrderOffset(postPlants[i - 1].State.Definition, postPlants[i - 1].State.X) > PlantStackRules.RenderOrderOffset(postPlants[i].State.Definition, postPlants[i].State.X)) plantStackOk = false;
            V131Check("v131 tree order: saved actors array deliberately REVERSED; restore re-runs the SAME generic Plant::CalcRenderOrder sort (SortPlantActorsBySourceRenderOrder, PlantStackRules.RenderOrderOffset) so the per-row plant sibling order equals the original tree order (not a handle/dictionary guess); zombies stay handle-ordered",
                okB && errB.Length == 0 && treeAfter.SequenceEqual(preOrder) && treeAfter.Count == 3 && plantStackOk &&
                treeAfter.Where(h => h != hZ).SequenceEqual(expectedPlantOrder) && treeAfter.Last() == hZ && hA != 0 && hB != 0,
                $"ok={okB} err={errB} tree=[{string.Join(",", treeAfter)}] pre=[{string.Join(",", preOrder)}] plantStackOk={plantStackOk}");
            var sameZ = V131ActorsInTree(bridge).Where(a => a.State.IsPlant).ToList();
            V131Check("v131 two same-row P_02 share the derived same Z and have no presentation-parented labels; their sibling order is the Plant::CalcRenderOrder offset order (larger X first for equal kind)",
                sameZ.Count == 2 && sameZ[0].ZIndex == sameZ[1].ZIndex && sameZ[0].ZIndex == ActorRenderOrderRules.BattleZIndex(sameZ[0].State) &&
                PlantStackRules.RenderOrderOffset(sameZ[0].State.Definition, sameZ[0].State.X) <= PlantStackRules.RenderOrderOffset(sameZ[1].State.Definition, sameZ[1].State.X) &&
                sameZ[0].GetIndex() < sameZ[1].GetIndex() && sameZ.All(a => V131Invariant(bridge, a, true).Length == 0),
                $"z0={sameZ[0].ZIndex} z1={sameZ[1].ZIndex} idx={sameZ[0].GetIndex()}/{sameZ[1].GetIndex()} inv='{V131Invariant(bridge, sameZ[0], true)}'");

            // ================= C. data-driven invariant scan: all plant (49) and zombie (33) definitions ==================
            var plantFailures = new List<string>(); var zombieFailures = new List<string>();
            var plantCount = 0; var zombieCount = 0;
            foreach (var def in _data.Zombies)
            {
                if (string.IsNullOrWhiteSpace(def.ActorId)) continue;
                zombieCount++;
                var why = V131ScanDefinition(def.ActorId, false);
                if (why.Length > 0) zombieFailures.Add(def.ActorId + ":" + why);
            }
            foreach (var def in _data.Plants)
            {
                if (string.IsNullOrWhiteSpace(def.ActorId)) continue;
                plantCount++;
                var why = V131ScanDefinition(def.ActorId, true);
                if (why.Length > 0) plantFailures.Add(def.ActorId + ":" + why);
            }
            V131Check($"v131 data-driven scan: all {plantCount} plant definitions (one plant species per scenario) capture -> fresh restore -> refresh satisfy the generic invariants",
                plantCount == 49 && plantFailures.Count == 0, $"defs={plantCount} failures={plantFailures.Count} {string.Join(" | ", plantFailures.Take(6))}");
            V131Check($"v131 data-driven scan: all {zombieCount} zombie definitions (one zombie species per scenario) capture -> fresh restore -> refresh satisfy the generic invariants",
                zombieCount == 33 && zombieFailures.Count == 0, $"defs={zombieCount} failures={zombieFailures.Count} {string.Join(" | ", zombieFailures.Take(6))}");
        }
        catch (Exception exception)
        {
            V131Check("v131 resume presentation selftest did not throw", false, exception.GetType().Name + ": " + exception.Message + " @" + exception.StackTrace?.Split('\n').FirstOrDefault()?.Trim());
        }
        finally
        {
            _definition = prevDefinition; _plan = prevPlan; _levelId = prevLevelId; _pendingResume = prevResume;
            _chooserSelection.Clear(); _chooserSelection.AddRange(prevChooserSelection); _chooserPolicyOverride = prevChooserPolicy;
            _selfTest = prevSelfTest;
            RebuildActorsAndRuntime();
            if (_runtime is not null) _runtime.AutoDemo = false;
        }
        GD.Print($"LEVEL RESUME PRESENTATION V131 SELFTEST done passes={_selftestPasses} failures={_selftestFailures}");
    }

    /// <summary>One-species scenario: spawn one actor definition in a fresh 1-1, capture, restore
    /// into another fresh 1-1, run the generic refresh, then check the generic invariants.</summary>
    private string V131ScanDefinition(string actorId, bool isPlant)
    {
        V126LoadLevel("1-1");
        var bridge = V131Bridge;
        V131EnableHealth(bridge);
        var terrain = _runtime!.Plan.Terrain;
        var x = BoardGeometry.GridToPixelX(2);
        var y = isPlant ? BoardGeometry.GridToPixelY(2, 2, terrain) : BoardGeometry.GetZombiePosYBasedOnRow(x, 2, terrain);
        var handle = (long)bridge.Spawn(new ActorSpawnRequest(actorId, x, y, 2, true, false, string.Empty, Array.Empty<string>())).Id;
        if (handle == 0) return "spawn failed";
        var actor = V131FindActor(bridge, handle);
        if (actor == null) return "spawn produced no actor";
        actor.SyncVisualFrame();
        var json = bridge.CaptureActorStateJson();
        V126LoadLevel("1-1");
        bridge = V131Bridge;
        V131EnableHealth(bridge);
        if (!bridge.RestoreActorStateJson(json, out var err)) return "restore: " + err;
        RefreshPresentationAfterResumeRestore("v131-scan");
        var restored = V131FindActor(bridge, handle);
        if (restored == null) return "restored actor missing";
        if (V131ActorsInTree(bridge).Count != 1) return "actor count " + V131ActorsInTree(bridge).Count;
        var inv = V131Invariant(bridge, restored, true);
        return inv;
    }
}
