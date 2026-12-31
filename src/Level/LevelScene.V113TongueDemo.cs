using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Presentation.Actors;
using PVZGodotZP.Presentation.Reanim;

namespace PVZGodotZP.Level;

/// <summary>v1.1.3 evidence-only driver for the plant-zombie tongue fix (v113-plantzombie-tongue).
/// Enabled ONLY by the CLI flags --tongue-demo=spawn|control --tongue-demo-out=<dir> on a
/// normal level (e.g. --level=1-1 --start-phase=battle --max-fps=60, real window 1x).
/// spawn: clears existing zombies, spawns Z_27..Z_32 sixteen rounds plus Z_01 controls, then
/// inspects the LIVE presentation ReanimPlayer of every spawned actor each frame: variant
/// flag, anim_tongue hidden state, and HasTrack(anim_tongue). control: spawns one Z_27, forces
/// SetVariant(true) on the live sprite (the pre-fix state) and captures the tongue for contrast.
/// No gameplay effect when the flag is absent.</summary>
public sealed partial class LevelScene
{
    private static readonly string[] TongueDemoPlantHeadIds =
        { "Z_27", "Z_28", "Z_29", "Z_30", "Z_31", "Z_32" };
    private bool _tongueDemoInit;
    private string _tongueDemoMode = string.Empty;
    private string _tongueDemoOut = string.Empty;
    private int _tongueDemoStartFrame = -1;
    private int _tongueDemoRound;
    private int _tongueDemoPlantSpawns;
    private int _tongueDemoNormalSpawns;
    private int _tongueDemoChecks;
    private int _tongueDemoPlantVariantTrue;
    private int _tongueDemoPlantTongueVisibleChecks;
    private int _tongueDemoPlantTongueVisibleActors;
    private int _tongueDemoNormalVariantTrueActors;
    private int _tongueDemoNormalTongueVisibleActors;
    private int _tongueDemoMissingActors;
    private bool _tongueDemoControlForced;
    private const int TongueDemoRounds = 12;
    private const int TongueDemoRoundSpacing = 6;
    private const int TongueDemoHoldFrames = 240;
    private readonly List<int> _tongueDemoPlantHandles = new();
    private readonly List<int> _tongueDemoNormalHandles = new();
    private readonly HashSet<int> _tongueDemoNormalVariantSet = new();
    private readonly HashSet<int> _tongueDemoNormalTongueVisibleSet = new();
    private readonly HashSet<int> _tongueDemoPlantTongueActorsSet = new();
    private readonly HashSet<string> _tongueDemoShots = new();
    private readonly List<(string Name, int AtFrame)> _tongueDemoPending = new();
    private Dictionary<long, Actor>? _tongueDemoActorMap;

    private void TickPlantZombieTongueDemo()
    {
        if (!_tongueDemoInit)
        {
            _tongueDemoInit = true;
            foreach (var raw in OS.GetCmdlineUserArgs())
            {
                if (raw.StartsWith("--tongue-demo=", StringComparison.Ordinal))
                    _tongueDemoMode = raw["--tongue-demo=".Length..].Trim().ToLowerInvariant();
                else if (raw.StartsWith("--tongue-demo-out=", StringComparison.Ordinal))
                    _tongueDemoOut = raw["--tongue-demo-out=".Length..].Trim();
            }
            if (_tongueDemoMode.Length > 0 && _tongueDemoOut.Length > 0)
            {
                System.IO.Directory.CreateDirectory(_tongueDemoOut);
                GD.Print($"TONGUEDEMO begin mode={_tongueDemoMode} level={_definition.Id} out={_tongueDemoOut} " +
                         $"timeScale={Engine.TimeScale:F2} maxFps={Engine.MaxFps}");
            }
        }
        if (_tongueDemoMode.Length == 0 || _runtime == null || _tongueDemoOut.Length == 0) return;
        TongueDemoFlushShots();
        if (_runtime.Phase != LevelPhase.Battle) return;
        if (_bridge is not ActorSceneBridge scene) return;
        if (_tongueDemoStartFrame < 0) _tongueDemoStartFrame = _frames + 12;
        if (_frames < _tongueDemoStartFrame) return;

        if (_tongueDemoMode == "control")
        {
            if (_tongueDemoRound == 0)
            {
                scene.RemoveAllZombiesNoLoot();
                var h = _bridge.Spawn(new ActorSpawnRequest("Z_27", 520f, 0f, 2, true, false,
                    string.Empty, Array.Empty<string>()));
                _tongueDemoPlantHandles.Add(h.Id);
                _tongueDemoRound = 1;
            }
            if (_tongueDemoRound == 1 && !_tongueDemoControlForced && _frames >= _tongueDemoStartFrame + 12)
            {
                _tongueDemoControlForced = true;
                var state = scene.TryGetActorState(_tongueDemoPlantHandles[0]);
                var actor = TongueDemoFindActor(scene, _tongueDemoPlantHandles[0]);
                var body = actor?.Sprite?.Body;
                var before = body?.HiddenTracks.Contains("anim_tongue") ?? true;
                if (state != null) state.Variant = true;
                // Negative control: after the data fix Z_27's variantTracks is empty, so
                // SetVariant(true) correctly reveals nothing. Un-hide the body's anim_tongue
                // directly on the live presentation player (the pre-fix rendered state).
                actor?.Sprite?.SetVariant(true);
                body?.HiddenTracks.Remove("anim_tongue");
                GD.Print($"TONGUEDEMO control forced anim_tongue VISIBLE on Z_27: hasTrack={(body?.HasTrack("anim_tongue") ?? false)} " +
                         $"hiddenBefore={before} hiddenAfter={(body?.HiddenTracks.Contains("anim_tongue") ?? true)} " +
                         $"timeScale={Engine.TimeScale:F2}");
                TongueDemoShotOnce("tongue_control_forced");
            }
            if (_tongueDemoShots.Contains("tongue_control_forced"))
            {
                GD.Print($"TONGUEDEMO done mode=control shots={_tongueDemoShots.Count} timeScale={Engine.TimeScale:F2}");
                _tongueDemoMode = string.Empty;
                GetTree().Quit();
            }
            return;
        }

        if (_tongueDemoMode != "spawn" && _tongueDemoMode != "show") return;
        var showMode = _tongueDemoMode == "show";
        var roundTarget = showMode ? 1 : TongueDemoRounds;
        var spacing = showMode ? 2 : TongueDemoRoundSpacing;
        if (_tongueDemoRound == 0) scene.RemoveAllZombiesNoLoot();
        if (_tongueDemoRound < roundTarget &&
            _frames >= _tongueDemoStartFrame + (_tongueDemoRound + 1) * spacing)
        {
            var round = _tongueDemoRound;
            var baseX = showMode ? 210f : 470f + (round % 3) * 60f;
            for (var t = 0; t < TongueDemoPlantHeadIds.Length; t++)
            {
                var row = t % _plan.Rows;
                var h = _bridge.Spawn(new ActorSpawnRequest(TongueDemoPlantHeadIds[t],
                    showMode ? baseX + t * 78f : baseX + t * 22f, 0f,
                    row, true, false, string.Empty, Array.Empty<string>()));
                _tongueDemoPlantHandles.Add(h.Id);
                _tongueDemoPlantSpawns++;
            }
            if (!showMode)
            {
                for (var n = 0; n < 4; n++)
                {
                    var row = n % _plan.Rows;
                    var h = _bridge.Spawn(new ActorSpawnRequest("Z_01", baseX - 70f + n * 24f, 0f, row, true, false,
                        string.Empty, Array.Empty<string>()));
                    _tongueDemoNormalHandles.Add(h.Id);
                    _tongueDemoNormalSpawns++;
                }
            }
            _tongueDemoRound++;
        }

        TongueDemoInspect(scene);
        var firstShotAt = _tongueDemoStartFrame + roundTarget * spacing + (showMode ? 24 : 45);
        var lateShotAt = firstShotAt + TongueDemoHoldFrames;
        if (showMode)
        {
            if (_frames >= firstShotAt) TongueDemoShotOnce("tongue_plantzombies_clean");
            if (_tongueDemoShots.Contains("tongue_plantzombies_clean"))
            {
                GD.Print($"TONGUEDEMO summary mode=show rounds=1 plantHeadSpawns={_tongueDemoPlantSpawns} " +
                         $"plantHeadLiveChecks={_tongueDemoChecks} plantHeadVariantTrue={_tongueDemoPlantVariantTrue} " +
                         $"plantHeadTongueVisibleChecks={_tongueDemoPlantTongueVisibleChecks} " +
                         $"plantHeadTongueVisibleActors={_tongueDemoPlantTongueVisibleActors} " +
                         $"missingActors={_tongueDemoMissingActors} timeScale={Engine.TimeScale:F2} frames={_frames}");
                GD.Print($"TONGUEDEMO done mode=show shots={_tongueDemoShots.Count} timeScale={Engine.TimeScale:F2}");
                _tongueDemoMode = string.Empty;
                GetTree().Quit();
            }
            return;
        }
        if (_frames >= firstShotAt) TongueDemoShotOnce("tongue_plantzombies");
        if (_frames >= lateShotAt) TongueDemoShotOnce("tongue_plantzombies_late");
        if (_tongueDemoShots.Contains("tongue_plantzombies_late"))
        {
            GD.Print($"TONGUEDEMO summary mode=spawn rounds={roundTarget} plantHeadSpawns={_tongueDemoPlantSpawns} " +
                     $"normalSpawns={_tongueDemoNormalSpawns} plantHeadLiveChecks={_tongueDemoChecks} " +
                     $"plantHeadVariantTrue={_tongueDemoPlantVariantTrue} " +
                     $"plantHeadTongueVisibleChecks={_tongueDemoPlantTongueVisibleChecks} " +
                     $"plantHeadTongueVisibleActors={_tongueDemoPlantTongueVisibleActors} " +
                     $"normalVariantTrueActors={_tongueDemoNormalVariantTrueActors} " +
                     $"normalTongueVisibleActors={_tongueDemoNormalTongueVisibleActors} " +
                     $"missingActors={_tongueDemoMissingActors} timeScale={Engine.TimeScale:F2} frames={_frames}");
            GD.Print($"TONGUEDEMO done mode=spawn shots={_tongueDemoShots.Count} timeScale={Engine.TimeScale:F2}");
            _tongueDemoMode = string.Empty;
            GetTree().Quit();
        }
    }

    private void TongueDemoInspect(ActorSceneBridge scene)
    {
        foreach (var handle in _tongueDemoPlantHandles)
        {
            var state = scene.TryGetActorState(handle);
            var actor = TongueDemoFindActor(scene, handle);
            var body = actor?.Sprite?.Body;
            if (state == null || actor == null || body == null)
            {
                _tongueDemoMissingActors++;
                continue;
            }
            _tongueDemoChecks++;
            if (state.Variant) _tongueDemoPlantVariantTrue++;
            if (!body.HiddenTracks.Contains("anim_tongue"))
            {
                _tongueDemoPlantTongueVisibleChecks++;
                _tongueDemoPlantTongueActorsSet.Add(handle);
            }
        }
        _tongueDemoPlantTongueVisibleActors = _tongueDemoPlantTongueActorsSet.Count;
        foreach (var handle in _tongueDemoNormalHandles)
        {
            var state = scene.TryGetActorState(handle);
            var actor = TongueDemoFindActor(scene, handle);
            var body = actor?.Sprite?.Body;
            if (state == null || actor == null || body == null) continue;
            if (state.Variant) _tongueDemoNormalVariantSet.Add(handle);
            if (!body.HiddenTracks.Contains("anim_tongue")) _tongueDemoNormalTongueVisibleSet.Add(handle);
            if (!body.HiddenTracks.Contains("anim_tongue") && state.Variant) _tongueDemoNormalVariantSet.Add(handle);
        }
        _tongueDemoNormalVariantTrueActors = _tongueDemoNormalVariantSet.Count;
        _tongueDemoNormalTongueVisibleActors = _tongueDemoNormalTongueVisibleSet.Count;
    }

    private static Actor? TongueDemoFindActor(ActorSceneBridge scene, int handle)
    {
        var field = typeof(ActorSceneBridge).GetField("_actors", BindingFlags.Instance | BindingFlags.NonPublic);
        if (field?.GetValue(scene) is not Dictionary<long, Actor> actors) return null;
        return actors.TryGetValue(handle, out var actor) ? actor : null;
    }

    private void TongueDemoShotOnce(string name)
    {
        if (_tongueDemoShots.Contains(name)) return;
        foreach (var pending in _tongueDemoPending)
            if (pending.Name == name) return;
        _tongueDemoPending.Add((name, _frames + 2));
    }

    private void TongueDemoFlushShots()
    {
        if (_tongueDemoPending.Count == 0) return;
        for (var i = 0; i < _tongueDemoPending.Count; i++)
        {
            var (name, atFrame) = _tongueDemoPending[i];
            if (_frames < atFrame) continue;
            _tongueDemoPending.RemoveAt(i--);
            if (!_tongueDemoShots.Add(name)) continue;
            var image = GetViewport().GetTexture().GetImage();
            if (image == null) continue;
            var path = System.IO.Path.Combine(_tongueDemoOut, name + ".png");
            var err = image.SavePng(path);
            GD.Print($"TONGUEDEMO shot name={name} path={path} result={err} frames={_frames} timeScale={Engine.TimeScale:F2}");
        }
    }
}
