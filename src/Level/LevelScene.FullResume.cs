using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.Json;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Presentation.Actors;

namespace PVZGodotZP.Level;

/// <summary>v1.2.5 v1125-scene-resume: scene-side V2 full-state resume integration.
/// SaveCurrentLevelResume captures runtime full state + bridge actor state + this scene's
/// small scene-only state (chooser selection / imitater target; every gameplay value lives
/// in the runtime or bridge JSON). TryRestorePendingResume restores a V2 snapshot directly
/// (no ReplayMidlevelSnapshot, no simulation tick, no RNG draw, no audio) and only then opens
/// the existing Continue prompt; V1 snapshots keep the legacy replay path unchanged.</summary>
public sealed partial class LevelScene
{
    // v1.2.7 diagnostics: number of endless round auto-save events handled by this scene.
    private int _roundAutoSaveCount;
    private const BindingFlags FullResumeFlags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;

    /// <summary>Minimal scene-only resume state. All gameplay (tick, RNG, waves, cards,
    /// projectiles, particles, actors, animation cursors, HUD timers) is captured by the
    /// runtime and actor-scene bridge JSON; the chooser held list is kept here as a scene
    /// backup because it lives in the scene's seed-chooser UI.</summary>
    public string CaptureSceneResumeStateJson()
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
        {
            writer.WriteStartObject();
            writer.WriteString("schema", "pvz.scenestate/1");
            writer.WriteString("levelId", _definition?.Id ?? string.Empty);
            writer.WriteNumber("versionCode", 1205);
            writer.WriteStartArray("chooserSelection");
            for (var i = 0; i < _chooserSelection.Count; i++) writer.WriteStringValue(_chooserSelection[i]);
            writer.WriteEndArray();
            writer.WriteString("chooserImitaterTargetId", ChooserImitaterTargetId ?? string.Empty);
            writer.WriteString("chooserPolicyOverride", _chooserPolicyOverride ?? string.Empty);
            writer.WriteEndObject();
        }
        return Encoding.UTF8.GetString(stream.ToArray());
    }

    /// <summary>Restores the scene-only resume state. Only touches scene UI-held fields;
    /// never steps the runtime and never changes the profile.</summary>
    public bool RestoreSceneResumeStateJson(string json, out string error)
    {
        error = string.Empty;
        if (string.IsNullOrWhiteSpace(json)) { error = "scene resume state is empty"; return false; }
        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            if (root.TryGetProperty("schema", out var schema) &&
                !string.Equals(schema.GetString(), "pvz.scenestate/1", StringComparison.Ordinal))
            {
                error = "unsupported scene resume schema: " + (schema.GetString() ?? "<null>");
                return false;
            }
            var levelId = root.TryGetProperty("levelId", out var lv) ? lv.GetString() : null;
            if (!string.IsNullOrEmpty(levelId) && !string.Equals(levelId, _definition?.Id, StringComparison.Ordinal))
            {
                error = $"scene resume level mismatch: payload={levelId} scene={_definition?.Id}";
                return false;
            }
            _chooserSelection.Clear();
            if (root.TryGetProperty("chooserSelection", out var picks) && picks.ValueKind == JsonValueKind.Array)
                foreach (var pick in picks.EnumerateArray())
                    if (pick.ValueKind == JsonValueKind.String && pick.GetString() is { Length: > 0 } id) _chooserSelection.Add(id);
            if (root.TryGetProperty("chooserPolicyOverride", out var policy) && policy.ValueKind == JsonValueKind.String)
                _chooserPolicyOverride = policy.GetString() ?? string.Empty;
            return true;
        }
        catch (Exception exception)
        {
            error = "scene resume state parse failed: " + exception.Message;
            return false;
        }
    }

    /// <summary>v1.2.5: present the already-restored simulation state through every actor's
    /// normal render-frame visual path, without advancing any tick/RNG/audio. Actor.Tick(host)
    /// deliberately defers position/clip/tint to the render-frame Actor._Process; the resume
    /// prompt pauses the tree inside _Ready before such a frame can run, so the background board
    /// showed actors at their pre-replay/baseline positions (the reported wrong Digger position
    /// before Continue: State.X had advanced to 239 but the node stayed at its spawn X=300).
    /// Calling SyncVisualFrame here is the same presentation work _Process does every frame;
    /// it never mutates the simulation clock.</summary>
    // v1.3.1 v131-resume-generic: diagnostic counters of the generic resume presentation rederive pass.
    private int _resumePresentationRedrawCount;
    private int _resumePresentationSyncedActors;
    public int ResumePresentationRedrawCount => _resumePresentationRedrawCount;
    public int ResumePresentationSyncedActors => _resumePresentationSyncedActors;

    /// <summary>v1.3.1: queue a redraw on every CanvasItem descendant. Resume restores generic
    /// state only; every state-driven layer (actors, projectiles, planting/trail/pool/grave/whack
    /// particles, screen flashes, punctuation, health overlays, HUD) must be repainted from that
    /// state while the tree is still paused. Walking the whole tree avoids a hand-maintained
    /// layer list that misses newly added effects (the old refresh only queued 3 layers).</summary>
    private int QueueResumeRedraws(Node node)
    {
        var count = 0;
        foreach (var child in node.GetChildren())
        {
            if (child is CanvasItem ci) { ci.QueueRedraw(); count++; }
            count += QueueResumeRedraws(child);
        }
        return count;
    }

    /// <summary>v1.3.1 v131-resume-generic: presentation is derived, never restored. After the
    /// generic state (ActorInstance fields + components + spawn requests + particle states) is
    /// restored, run the SAME per-frame state->visual pipeline every actor uses, refresh the
    /// health overlay text/placement from state, and repaint every state-driven CanvasItem.
    /// Nothing here branches on plant/zombie ids: the rules live in Actor.SyncVisualFrame /
    /// ApplyVisualState / SyncHealthOverlay and ActorRenderOrderRules.</summary>
    private void RefreshPresentationAfterResumeRestore(string reason)
    {
        var synced = 0;
        if (_bridge is ActorSceneBridge bridge &&
            typeof(ActorSceneBridge).GetField("_actors", FullResumeFlags)?.GetValue(bridge) is IDictionary actors)
        {
            // Pass 1: state -> visuals (ZIndex from ActorRenderOrderRules, sleep/Zzz existence,
            // body clip, armor appearance, shadow, health text cache).
            var list = new List<Actor>();
            foreach (DictionaryEntry entry in actors)
                if (entry.Value is Actor actor && GodotObject.IsInstanceValid(actor)) list.Add(actor);
            foreach (var actor in list)
            {
                actor.SyncVisualFrame();
                synced++;
            }
            // The health overlay label text/placement is derived from the same state; force a
            // full recompute (restored text caches must never suppress the first draw).
            bridge.RefreshHealthOverlays();
            // Pass 2: let the freshly derived poses place the health labels and re-assert the
            // state-derived ZIndex / sleep visuals a second time (idempotent state pipeline).
            foreach (var actor in list)
                actor.SyncVisualFrame();
            // v1.3.1: the state-driven SyncVisualFrame selects each player's clip (including the
            // Boss multi-part players). Re-apply the saved GENERIC animation fields (anim range,
            // cursor, speed, loop, frozen, tint) by node path without any node arguments, then
            // place the health labels on the final pose.
            var animApplied = bridge.ApplyRestoredPlayerAnimations();
            bridge.RefreshHealthOverlays();
            GD.Print($"LEVEL resume player animations reapplied count={animApplied}");
        }
        // Every runtime-driven layer draws from the restored runtime collections in its own
        // _Draw; the paused prompt cannot wait for _Process, so repaint the whole scene tree.
        var redrawn = QueueResumeRedraws(this);
        _resumePresentationRedrawCount = redrawn;
        _resumePresentationSyncedActors = synced;
        UpdatePlantCursorPreview();
        GD.Print($"LEVEL resume presentation refreshed reason={reason} actors={synced} redrawn={redrawn} tick={_runtime?.Tick} battle={_runtime?.BattleTick}");
    }

    /// <summary>V2 direct restore (v1125-scene-resume): restore runtime full state, the tiny
    /// scene JSON, then the actor bridge state. No ReplayMidlevelSnapshot, no Step, no RNG draw,
    /// no profile write. The runtime was constructed fresh with the saved seed and deferStartupAudio
    /// (silent); FinishDirectResumeAudio releases the silent window and restarts the level music
    /// exactly like the legacy replay tail. Digest is verified after the actors are restored.</summary>
    private bool TryRestoreFullStateDirect(LevelMidlevelSnapshot snapshot, out string error)
    {
        error = string.Empty;
        var full = snapshot.FullState;
        if (full is null) { error = "full state is missing"; return false; }
        var autoDemoBefore = _runtime.AutoDemo;
        _runtime.AutoDemo = false;
        try
        {
            if (!_runtime.RestoreFullStateSnapshot(full, out var actorJson, out var sceneJson, out error))
                return false;
            if (!string.IsNullOrWhiteSpace(sceneJson) && !RestoreSceneResumeStateJson(sceneJson, out error))
                return false;
            if (!string.IsNullOrWhiteSpace(actorJson))
            {
                if (_bridge is not ActorSceneBridge actorBridge)
                {
                    error = "actor state present but the scene bridge is not an ActorSceneBridge";
                    return false;
                }
                if (!actorBridge.RestoreActorStateJson(actorJson, out error))
                    return false;
            }
            if (!_runtime.VerifyFullStateDigest(full.Digest, out error))
                return false;
            // The restored run already owns the persisted rake purchase; never subtract again.
            _scaryPotterRakeChargesApplied = _runtime.ScaryPotterRakeChargesUsed;
            _runtime.FinishDirectResumeAudio();
            return true;
        }
        catch (Exception exception)
        {
            error = "direct resume threw: " + exception.Message;
            return false;
        }
        finally
        {
            _runtime.AutoDemo = autoDemoBefore;
        }
    }

    /// <summary>Shared Continue-prompt state used by both the legacy replay and V2 direct
    /// restore: board already shows the saved state; only the prompt + pause are applied.</summary>
    private void OpenResumePrompt(bool treePaused)
    {
        _resumePrompt = true;
        _confirmResumeRestart = false;
        _confirmLeaveGame = false;
        _paused = false;
        _pauseDialog = false;
        _pauseLeftHeld = false;
        _treePaused = treePaused;
        if (treePaused) GetTree().Paused = true;
        _pauseLayer.QueueRedraw();
        _pauseTextLayer.QueueRedraw();
        UpdatePlantCursorPreview();
    }
}
