using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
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
/// r58 visible idle-blink probe (critic-r57-a P3). Checks the data-driven AttachBlinkAnim contract
/// against the real startup_slice reanim JSONs/PNGs, then drives real LevelRuntime +
/// ActorSceneBridge + PlantActor/ReanimPlayer for every species with an anim_blink clip:
///   * plain plants: preRoll 400+Rand(400) is the ONLY DoBlink shared-RNG token (clipRoll 0,
///     no clip-selection draw), anim_blink plays 3 frames at 15 fps once-hold attached to the
///     body anim_face / anim_idle or the pea-family head anim_face;
///   * Wall-nut: unchanged Rand(10) weighted clip selection (clipRoll 10, weights 1/6/3);
///   * Potato Mine: buried/rising guard, armed 400+Rand(4000), body anim_armed attach base;
///   * Ice-shroom: the clip exists for the generic path, while the normal night runtime dies
///     at its 100-tick fuse before any blink; its overlay is additionally driven directly;
///   * Three-peater: residual (dataOnly three-head branch; assets exist but head layers do not).
/// Run headless: Godot --headless --path . res://src/Dev/BlinkClipsR58Probe.tscn
/// Window shots: Godot --path . --resolution 800x600 --fixed-fps 60 --mute res://src/Dev/BlinkClipsR58Probe.tscn -- --shot=D:/.../blink-stage.png
/// </summary>
public partial class BlinkClipsR58Probe : Node2D
{
    private int _checks;
    private int _failures;
    private GameData _data = null!;
    private LevelAssets _assets = null!;
    private ActorCatalog _catalog = null!;
    private string _shot = string.Empty;
    private readonly List<Node2D> _transientLayers = new();

    private void Check(string name, bool ok, string detail = "")
    {
        _checks++;
        if (!ok) _failures++;
        var line = "BLINK58 " + (ok ? "PASS " : "FAIL ") + name + (detail.Length > 0 ? " | " + detail : "");
        GD.Print(line);
        if (!ok) GD.PrintErr(line);
    }

    private static string F(float v) => v.ToString("0.########", CultureInfo.InvariantCulture);

    private sealed class Rig
    {
        public required LevelRuntime Runtime { get; init; }
        public required ActorSceneBridge Bridge { get; init; }
        public required Node2D Layer { get; init; }
    }

    private static LevelDefinition SyntheticLevel(string id, params string[] seeds) => new()
    {
        SchemaVersion = LevelDefinition.CurrentSchemaVersion,
        Index = 1,
        Id = id,
        Area = 1,
        Sub = 1,
        Type = "adventure",
        Terrain = new LevelTerrainDefinition { Kind = "night", Rows = 1, PlayableRows = new List<int> { 0 } },
        StartingSun = 2000,
        SeedBank = new LevelSeedBankDefinition { Mode = "locked", Capacity = seeds.Length, Seeds = seeds.ToList() },
        AllowedZombies = new List<string> { "ZOMBIE" },
        Waves = new LevelWavesDefinition
        {
            Mode = "script", Count = 1, FirstCountdown = 50000,
            Script = new List<LevelScriptWaveDefinition>
            {
                new() { Countdown = 50000, Flag = false, HugeWave = false, Zombies = new List<string> { "ZOMBIE" } },
            },
        },
    };

    private Rig NewRig(string tag, uint seed, params string[] cards)
    {
        var definition = SyntheticLevel("r58-blink-" + tag, cards);
        var plan = LevelInterpreter.Interpret(definition, _data);
        var layer = new Node2D { Name = "R58Layer_" + tag };
        AddChild(layer);
        _transientLayers.Add(layer);
        var bridge = new ActorSceneBridge(_assets);
        var runtime = new LevelRuntime(_data, definition, plan, _assets, new LevelAudioBridge(this), bridge, layer,
            seed: seed, playerName: "BlinkClipsR58Probe", deferStartupAudio: true,
            chooserProfile: new SeedChooserProfile { Level = 8, Unlocks = cards },
            chooserPolicy: SeedChooserPolicyKind.UnlockCount);
        runtime.ConfirmChooser(cards);
        return new Rig { Runtime = runtime, Bridge = bridge, Layer = layer };
    }

    private static int Slot(LevelRuntime runtime, string seed) =>
        runtime.BattleCards.ToList().FindIndex(c => string.Equals(c.SeedId, seed, StringComparison.OrdinalIgnoreCase));

    private static PlantActor? FindPlant(Rig rig, string actorId) =>
        rig.Layer.GetChildren().OfType<PlantActor>().FirstOrDefault(a =>
            a.State.IsPlant && a.State.IsAlive && string.Equals(a.State.ActorId.Value, actorId, StringComparison.Ordinal));

    private static float BodyFps(Actor actor)
    {
        var body = actor.Sprite?.Body;
        return body?.Definition is null ? -1f : body.Speed * body.Definition.Fps;
    }

    private static HashSet<string> VisibleTracksAt(ReanimDefinition def, int frame)
    {
        var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (frame < 0 || frame >= def.TimelineFrames)
            return set;
        foreach (var track in def.Tracks)
        {
            var fr = track.Frames[frame];
            if (Mathf.RoundToInt(fr.F) >= 0 && !string.IsNullOrEmpty(fr.Image) && def.GetTexture(fr.Image) is not null)
                set.Add(track.Name);
        }
        return set;
    }

    private static HashSet<string> VisibleTracksUnion(ReanimDefinition def, ReanimAnimation anim)
    {
        var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (var f = anim.StartFrame; f <= anim.EndFrame; f++)
            foreach (var t in VisibleTracksAt(def, f))
                set.Add(t);
        return set;
    }

    private static bool Approx(Transform2D a, Transform2D b)
    {
        const float eps = 0.001f;
        return MathF.Abs(a.X.X - b.X.X) < eps && MathF.Abs(a.X.Y - b.X.Y) < eps &&
               MathF.Abs(a.Y.X - b.Y.X) < eps && MathF.Abs(a.Y.Y - b.Y.Y) < eps &&
               MathF.Abs(a.Origin.X - b.Origin.X) < eps && MathF.Abs(a.Origin.Y - b.Origin.Y) < eps;
    }

    /// <summary>Same expression as PlantActor.UpdateBlinkLayerPose, re-derived from the real players.</summary>
    private static Transform2D ExpectedOverlay(PlantActor actor, BlinkDefinition blink)
    {
        var sprite = actor.Sprite!;
        var body = sprite.Body!;
        if (string.Equals(blink.AttachTo, "head", StringComparison.OrdinalIgnoreCase) && sprite.Head is { } head && head.HasTrack(blink.AttachTrack))
        {
            var headDelta = head.GetAttachOverlayTransform(blink.AttachTrack, head.CurrentAnimation?.StartFrame ?? 0);
            return head.OverlayTransform * headDelta;
        }
        return body.HasTrack(blink.AttachTrack)
            ? body.GetAttachOverlayTransform(blink.AttachTrack, body.CurrentAnimation?.StartFrame ?? 0)
            : Transform2D.Identity;
    }

    public override void _Ready()
    {
        foreach (var arg in OS.GetCmdlineUserArgs())
            if (arg.StartsWith("--shot=", StringComparison.Ordinal))
                _shot = arg["--shot=".Length..];
        try
        {
            _data = GameDataLoader.LoadEmbedded();
            _assets = new LevelAssets();
            _catalog = ActorCatalog.LoadEmbedded();
            Check("game data + startup_slice assets + actor catalog loaded", _catalog.Plants.Count == 49, $"plants={_catalog.Plants.Count}");
            RunCatalogChecks();
            RunRuntimeBlinkCases();
            RunMineRuntime();
            RunIceReachability();
            RunIceDirectOverlay();
            if (_shot.Length > 0)
            {
                // Real-runtime rigs were only logical/presentation probes; hide their leftover
                // layer actors immediately (before the first frame) so the stage shows one clean set.
                foreach (var layer in _transientLayers) layer.Visible = false;
                var host = new NullActorHost(0x58DAu) { IsNight = true };
                var actors = BuildStage(host);
                _ = CaptureStageAsync(actors, host);
                return;
            }
        }
        catch (Exception exception)
        {
            _failures++;
            GD.PrintErr("BLINK58 EXCEPTION " + exception);
        }
        GD.Print($"BLINK58 SUMMARY checks={_checks} pass={_checks - _failures} fail={_failures}");
        GetTree().Quit(_failures == 0 && _checks > 0 ? 0 : 1);
    }

    // ------------------------------------------------------------------ catalog / assets

    private void RunCatalogChecks()
    {
        var bodyReanim = _catalog.Plants.Where(p => p.Reanim is not null).ToList();
        Check("catalog: 20 body-reanim plant definitions", bodyReanim.Count == 20, $"count={bodyReanim.Count}");
        var visiblePlants = new List<string>();
        foreach (var def in bodyReanim)
        {
            var blink = def.Blink;
            if (blink is null)
            {
                Check(def.Id + ": blink data block exists", false);
                continue;
            }
            var visual = def.Reanim!;
            var bodyDef = _assets.Reanim(visual.Body);
            Check($"{def.Id} {def.LegacyId}: startup_slice reanim '{visual.Body}' loaded", bodyDef is not null);
            if (bodyDef is null) continue;
            var blinkAnims = bodyDef.Animations.Where(a => a.Name.StartsWith("anim_blink", StringComparison.OrdinalIgnoreCase))
                .Select(a => a.Name).ToList();
            if (blink.Clips.Count > 0)
            {
                var headDef = string.IsNullOrWhiteSpace(visual.Head) ? bodyDef : _assets.Reanim(visual.Head);
                var attachDef = blink.AttachTo == "head" ? (headDef ?? bodyDef) : bodyDef;
                Check($"{def.Id}: attachTo={blink.AttachTo} track '{blink.AttachTrack}' exists on target reanim {attachDef.Name}",
                    attachDef.FindTrack(blink.AttachTrack) is not null);
            }
            if (def.Id == "P_19")
            {
                GD.Print($"BLINK58 INFO P_19 THREEPEATER: assets have [{string.Join(",", blinkAnims)}] but clips stay empty; dataOnly three-head branch has no head layers / attachment=null");
                Check("P_19: residual three-head branch documented (clips empty, no floating overlay)", blink.Clips.Count == 0 && blinkAnims.Count == 3,
                    $"assets=[{string.Join(",", blinkAnims)}]");
                continue;
            }
            Check($"{def.Id}: clip presence matches asset anim_blink layers [{string.Join(",", blinkAnims)}]",
                (blink.Clips.Count > 0) == (blinkAnims.Count > 0));
            if (blink.Clips.Count == 0) continue;
            visiblePlants.Add(def.Id);
            foreach (var clip in blink.Clips)
            {
                var anim = bodyDef.FindAnimation(clip.Animation);
                Check($"{def.Id}: clip '{clip.Animation}' exists in {visual.Body}.json", anim is not null);
                if (anim is null) continue;
                Check($"{def.Id}: clip '{clip.Animation}' frames {clip.Frames} == asset span {anim.StartFrame}..{anim.EndFrame} ({anim.FrameCount} frames)",
                    clip.Frames == anim.FrameCount,
                    $"asset=[{anim.StartFrame}..{anim.EndFrame}] frameCount={anim.FrameCount}");
                var tracks = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                var drawable = 0;
                for (var f = anim.StartFrame; f <= anim.EndFrame; f++)
                {
                    var any = false;
                    foreach (var tracker in bodyDef.Tracks)
                    {
                        var fr = tracker.Frames[f];
                        if (Mathf.RoundToInt(fr.F) >= 0 && !string.IsNullOrEmpty(fr.Image) && bodyDef.GetTexture(fr.Image) is not null)
                        {
                            any = true;
                            tracks.Add(tracker.Name);
                        }
                    }
                    if (any) drawable++;
                }
                Check($"{def.Id}: '{clip.Animation}' has loaded textures on {drawable}/{anim.FrameCount} frames via [{string.Join(",", tracks)}]",
                    drawable > 0 && tracks.Count > 0);
            }
        }
        Check("catalog: visible clip set = 14 (12 plain anim_blink + Wall-nut Rand(10) + Potato Mine armed)",
            visiblePlants.Count == 14, string.Join(",", visiblePlants));
    }

    // ------------------------------------------------------------------ real LevelRuntime cases

    private void RunRuntimeBlinkCases()
    {
        RunRuntimeBlinkCase("P_01", "PEASHOOTER", 0x58A1u);
        RunRuntimeBlinkCase("P_02", "SUNFLOWER", 0x58A2u);
        RunRuntimeBlinkCase("P_04", "WALL_NUT", 0x58A4u);
        RunRuntimeBlinkCase("P_06", "SNOW_PEA", 0x58A6u);
        RunRuntimeBlinkCase("P_08", "REPEATER", 0x58A8u);
        RunRuntimeBlinkCase("P_09", "PUFF_SHROOM", 0x58A9u);
        RunRuntimeBlinkCase("P_10", "SUN_SHROOM", 0x58AAu);
        RunRuntimeBlinkCase("P_11", "FUME_SHROOM", 0x58ABu);
        RunRuntimeBlinkCase("P_14", "SCAREDY_SHROOM", 0x58AEu);
        RunRuntimeBlinkCase("P_17", "LILY_PAD", 0x58B1u);
        RunRuntimeBlinkCase("P_22", "SPIKEWEED", 0x58B6u);
        RunRuntimeBlinkCase("P_23", "TORCHWOOD", 0x58B7u);
    }

    private void RunRuntimeBlinkCase(string id, string card, uint seed)
    {
        var rig = NewRig("blink-" + id, seed, card);
        var runtime = rig.Runtime;
        var planted = runtime.TryPlant(Slot(runtime, card), 1, 0);
        var actor = FindPlant(rig, id);
        Check($"{id}: real LevelRuntime TryPlant creates a visual-bound PlantActor", planted && actor is not null && actor.State.VisualBound);
        if (actor is null) return;
        actor.SetProcess(false);
        // Isolate the blink RNG from shooter / rowAreaAttack / production / ice timers.
        actor.State.AttackCooldown = 1_000_000;
        actor.State.StateTimer = 1_000_000;
        var state = actor.State.PlantBlink;
        var blink = actor.State.Definition.Blink!;
        if (state is null)
        {
            Check($"{id}: PlantBlink state exists", false);
            return;
        }
        var clock = runtime.Rng;
        var initial = state.Countdown;
        var quietHash = clock.StateHash();
        for (var tick = 1; tick < initial; tick++) runtime.Step();
        Check($"{id}: first {initial - 1} awake ticks decrement the shared-RNG countdown with no draw and no layer",
            state.Countdown == 1 && !state.Active && actor.BlinkLayer is null && clock.StateHash() == quietHash,
            $"initial={initial} countdown={state.Countdown} rngEqual={clock.StateHash() == quietHash} active={state.Active} layer={actor.BlinkLayer is not null}");
        actor.SyncVisualFrame();
        var body = actor.Sprite!.Body!;
        var bodyDef = actor.Sprite.BodyDefinition!;
        var restAnim = body.CurrentAnimation?.Name ?? "";
        var restFps = BodyFps(actor);
        var before = clock.Clone();
        var preRoll = 400 + before.NextBelow(400);
        var expectedCountdown = preRoll;
        var expectedAnimation = blink.Clips[0].Animation;
        var clipDriven = blink.ClipRoll > 0;
        if (clipDriven)
        {
            expectedCountdown = blink.RepeatDelayMinTicks + (blink.RepeatDelayJitterTicks > 0 ? before.NextBelow(blink.RepeatDelayJitterTicks) : 0);
            var hit = before.NextBelow(blink.ClipRoll);
            var cumulative = 0;
            foreach (var candidate in blink.Clips)
            {
                cumulative += candidate.Weight;
                if (hit < cumulative) { expectedAnimation = candidate.Animation; break; }
            }
        }
        runtime.Step();
        var clip = blink.Clips.First(c => c.Animation == expectedAnimation);
        var expectedDuration = (int)MathF.Ceiling(clip.Frames * 100f / blink.RateFps);
        var tokenDesc = clipDriven ? $"preRoll+repeat+Rand({blink.ClipRoll})" : "preRoll 400+Rand(400), NO clip draw";
        Check($"{id}: DoBlink tick consumes only the original shared-RNG tokens ({tokenDesc}) and starts {expectedAnimation}",
            state.Active && state.StartedBlinks == 1 && state.ActiveAnimation == expectedAnimation && state.ActiveFrames == clip.Frames &&
            state.ActiveDurationTicks == expectedDuration && state.Countdown == expectedCountdown && clock.StateHash() == before.StateHash(),
            $"anim={state.ActiveAnimation}/{expectedAnimation} frames={state.ActiveFrames} duration={state.ActiveDurationTicks}/{expectedDuration} countdown={state.Countdown}/{expectedCountdown} rngEqual={clock.StateHash() == before.StateHash()}");
        actor.SyncVisualFrame();
        var layer = actor.BlinkLayer;
        var layerFps = layer?.Speed * layer?.Definition?.Fps ?? -1f;
        Check($"{id}: real PlantActor owns Blink ReanimPlayer child (15 fps manual, cursor 0)",
            layer is not null && layer.Name == "Blink" && layer.GetParent() == actor.Sprite && !layer.AutoAdvance &&
            layer.CurrentAnimation?.Name == expectedAnimation && MathF.Abs(layerFps - 15f) < 0.01f &&
            MathF.Abs(layer.Cursor) < 0.01f && state.ActiveElapsedTicks == 0,
            $"layer={(layer is null ? "null" : layer.CurrentAnimation?.Name)} layerFps={F(layerFps)} cursor={layer?.Cursor:F3}");
        if (layer is not null)
        {
            var anim = bodyDef.FindAnimation(expectedAnimation);
            var exp0 = anim is null ? new HashSet<string>() : VisibleTracksAt(bodyDef, anim.StartFrame);
            var act0 = new HashSet<string>(layer.GetVisibleTrackNames(), StringComparer.OrdinalIgnoreCase);
            Check($"{id}: Blink layer draws the asset's frame-0 tracks [{string.Join(",", exp0)}]", exp0.SetEquals(act0), $"actual=[{string.Join(",", act0)}]");
            var expectedOverlay = ExpectedOverlay(actor, blink);
            Check($"{id}: overlay follows data target {blink.AttachTo}/{blink.AttachTrack} at the host current-animation start frame",
                Approx(layer.OverlayTransform, expectedOverlay), $"actual={layer.OverlayTransform} expected={expectedOverlay}");
            if (string.Equals(blink.AttachTo, "head", StringComparison.OrdinalIgnoreCase) && actor.Sprite.Head is { } attachedHead)
            {
                // Exercise the composed Head.OverlayTransform * head anim_face delta: move the
                // real head player to an animated pose and let ActorSprite recompute its attachment.
                attachedHead.SeekFramePosition(5f);
                actor.Sprite._Process(0.0);
                actor.SyncVisualFrame();
                var movedOverlay = ExpectedOverlay(actor, blink);
                Check($"{id}: head-attached blink follows the animated head layer pose (head cursor 5 => non-identity delta)",
                    !Approx(movedOverlay, Transform2D.Identity) && Approx(layer.OverlayTransform, movedOverlay),
                    $"actual={layer.OverlayTransform} expected={movedOverlay}");
                attachedHead.SeekFramePosition(0f);
                actor.Sprite._Process(0.0);
                actor.SyncVisualFrame();
            }
            var eyeTracks = bodyDef.Tracks.Where(t => t.Name.StartsWith(blink.HideTrackPrefix, StringComparison.OrdinalIgnoreCase)).Select(t => t.Name).ToList();
            Check($"{id}: hidden eye tracks while blinking [{string.Join(",", eyeTracks)}]", eyeTracks.All(t => body.HiddenTracks.Contains(t)));
            var seen = new HashSet<string>(act0, StringComparer.OrdinalIgnoreCase);
            var hashDuring = clock.StateHash();
            var cursorOk = true;
            for (var k = 1; k < expectedDuration; k++)
            {
                runtime.Step();
                var bl = actor.BlinkLayer;
                if (!state.Active || bl is null || state.ActiveElapsedTicks != k) { cursorOk = false; break; }
                var expectedLocal = MathF.Min(clip.Frames - 0.0001f, k * 0.15f);
                if (MathF.Abs(bl.Cursor - expectedLocal) > 0.001f) cursorOk = false;
                foreach (var tn in bl.GetVisibleTrackNames()) seen.Add(tn);
            }
            Check($"{id}: Blink cursor advances 0.15 frame/tick for {expectedDuration} ticks with zero shared draws",
                cursorOk && state.Active && clock.StateHash() == hashDuring, $"cursorOk={cursorOk} rngSame={clock.StateHash() == hashDuring}");
            var expectedUnion = anim is null ? new HashSet<string>() : VisibleTracksUnion(bodyDef, anim);
            Check($"{id}: real Blink ReanimPlayer drew every asset blink track [{string.Join(",", expectedUnion)}] over the clip",
                expectedUnion.Count > 0 && seen.SetEquals(expectedUnion), $"seen=[{string.Join(",", seen)}]");
        }
        runtime.Step();
        actor.SyncVisualFrame();
        var eyeTracksAfter = bodyDef.Tracks.Where(t => t.Name.StartsWith(blink.HideTrackPrefix, StringComparison.OrdinalIgnoreCase)).Select(t => t.Name).ToList();
        Check($"{id}: EndBlink removes layer, restores hidden tracks, keeps body '{restAnim}' at {F(restFps)} fps and rolled countdown",
            !state.Active && state.CompletedBlinks == 1 && actor.BlinkLayer is null && state.Countdown == expectedCountdown - expectedDuration &&
            eyeTracksAfter.All(t => !body.HiddenTracks.Contains(t)) && (body.CurrentAnimation?.Name ?? "") == restAnim && MathF.Abs(BodyFps(actor) - restFps) < 0.001f,
            $"active={state.Active} completed={state.CompletedBlinks} layer={(actor.BlinkLayer is null ? "null" : "present")} countdown={state.Countdown}/{expectedCountdown - expectedDuration} bodyAnim={body.CurrentAnimation?.Name} bodyFps={F(BodyFps(actor))}/{F(restFps)}");
    }

    // ------------------------------------------------------------------ Potato Mine real runtime flow

    private void RunMineRuntime()
    {
        var rig = NewRig("blink-mine", 0x58A5u, "POTATO_MINE");
        var runtime = rig.Runtime;
        var planted = runtime.TryPlant(Slot(runtime, "POTATO_MINE"), 1, 0);
        var mine = FindPlant(rig, "P_05");
        Check("mine P_05: real LevelRuntime TryPlant creates a visual-bound PlantActor", planted && mine is not null && mine.State.VisualBound);
        if (mine is null) return;
        mine.SetProcess(false);
        var state = mine.State.PlantBlink!;
        var blockedOk = true;
        var blockedExpiries = 0;
        var guard = 0;
        while (mine.State.State != ProximityMineComponent.StateArmed && guard++ < 2200)
        {
            var beforeC = state.Countdown;
            var beforeS = mine.State.State;
            var beforeRung = mine.State.State == ProximityMineComponent.StateArmed;
            runtime.Step();
            if (state.Active || mine.BlinkLayer is not null) blockedOk = false;
            if (beforeC == 1 && beforeS != ProximityMineComponent.StateArmed && mine.State.State != ProximityMineComponent.StateArmed)
            {
                blockedExpiries++;
                if (state.Countdown is < 400 or > 799) blockedOk = false;
            }
        }
        Check("mine P_05: buried/rising DoBlink guards never activate a clip; zero ticks only re-roll the 400+Rand(400) pre-roll",
            blockedOk && mine.State.State == ProximityMineComponent.StateArmed && blockedExpiries >= 1,
            $"ticks={guard} preRollReentries={blockedExpiries} state={mine.State.State} active={state.Active} layer={mine.BlinkLayer is not null}");
        var quietHash = runtime.Rng.StateHash();
        guard = 0;
        while (state.Countdown > 1 && guard++ < 5000) runtime.Step();
        Check("mine P_05: armed 400+Rand(4000) countdown ticks quietly to 1", state.Countdown == 1 && !state.Active && runtime.Rng.StateHash() == quietHash && mine.State.State == ProximityMineComponent.StateArmed,
            $"ticks={guard} countdown={state.Countdown} rngEqual={runtime.Rng.StateHash() == quietHash}");
        mine.SyncVisualFrame();
        var body = mine.Sprite!.Body!;
        var bodyDef = mine.Sprite.BodyDefinition!;
        Check("mine P_05: armed presentation is anim_armed (attach base must be its start frame 20, not anim_idle 0)",
            body.CurrentAnimation?.Name == "anim_armed" && body.CurrentAnimation?.StartFrame == 20,
            $"anim={body.CurrentAnimation?.Name} start={body.CurrentAnimation?.StartFrame}");
        var before = runtime.Rng.Clone();
        var preRoll = 400 + before.NextBelow(400);
        runtime.Step();
        Check("mine P_05: armed DoBlink draws only the pre-roll 400+Rand(400) then starts plain anim_blink without a clip draw",
            state.Active && state.StartedBlinks == 1 && state.ActiveAnimation == "anim_blink" && state.ActiveFrames == 3 &&
            state.ActiveDurationTicks == 20 && state.Countdown == preRoll && runtime.Rng.StateHash() == before.StateHash(),
            $"anim={state.ActiveAnimation} frames={state.ActiveFrames} countdown={state.Countdown}/{preRoll} rngEqual={runtime.Rng.StateHash() == before.StateHash()}");
        mine.SyncVisualFrame();
        var layer = mine.BlinkLayer;
        Check("mine P_05: Blink ReanimPlayer attaches with anim_armed's current-animation base frame; anim_eye hidden",
            layer is not null && layer.Name == "Blink" && layer.GetParent() == mine.Sprite && !layer.AutoAdvance &&
            layer.CurrentAnimation?.Name == "anim_blink" && Approx(layer.OverlayTransform, ExpectedOverlay(mine, mine.State.Definition.Blink!)) &&
            body.HiddenTracks.Contains("anim_eye") && layer.GetVisibleTrackNames().Contains("PotatoMine_blink"),
            $"visible=[{string.Join(",", layer?.GetVisibleTrackNames() ?? new List<string>())}] overlay={layer?.OverlayTransform}");
        if (layer is not null)
        {
            body.SeekFramePosition(5f);
            mine.SyncVisualFrame();
            var movedMine = ExpectedOverlay(mine, mine.State.Definition.Blink!);
            Check("mine P_05: armed blink overlay follows the anim_armed body pose (cursor 5 => non-identity delta, same 20..30 base start)",
                !Approx(movedMine, Transform2D.Identity) && Approx(layer.OverlayTransform, movedMine),
                $"actual={layer.OverlayTransform} expected={movedMine}");
        }
        var duration = state.ActiveDurationTicks;
        var hashDuring = runtime.Rng.StateHash();
        for (var k = 1; k < duration; k++) runtime.Step();
        Check("mine P_05: blink cursor advances without shared draws while armed body stays anim_armed", state.Active && state.ActiveElapsedTicks == duration - 1 && runtime.Rng.StateHash() == hashDuring,
            $"elapsed={state.ActiveElapsedTicks}/{duration} rngSame={runtime.Rng.StateHash() == hashDuring}");
        runtime.Step();
        mine.SyncVisualFrame();
        Check("mine P_05: EndBlink removes layer, restores anim_eye, body anim_armed/fps unchanged", !state.Active && state.CompletedBlinks == 1 && mine.BlinkLayer is null &&
            !body.HiddenTracks.Contains("anim_eye") && body.CurrentAnimation?.Name == "anim_armed" && MathF.Abs(BodyFps(mine) - mine.State.MineArmedRateFps) < 0.001f,
            $"active={state.Active} layer={(mine.BlinkLayer is null ? "null" : "present")} bodyAnim={body.CurrentAnimation?.Name} bodyFps={F(BodyFps(mine))}/{F(mine.State.MineArmedRateFps)}");
    }

    // ------------------------------------------------------------------ Ice-shroom reachability + direct overlay

    private void RunIceReachability()
    {
        var rig = NewRig("blink-ice", 0x58AFu, "ICE_SHROOM");
        var runtime = rig.Runtime;
        var planted = runtime.TryPlant(Slot(runtime, "ICE_SHROOM"), 1, 0);
        var ice = FindPlant(rig, "P_15");
        Check("ice P_15: real LevelRuntime TryPlant creates a visual-bound PlantActor", planted && ice is not null && ice.State.VisualBound);
        if (ice is null) return;
        ice.SetProcess(false);
        var state = ice.State.PlantBlink!;
        var initial = state.Countdown;
        var fuse = ice.State.StateTimer;
        for (var i = 0; i < 100; i++) runtime.Step();
        Check("ice P_15: normal night runtime self-destructs at the 100-tick iceBlast fuse before the 400..799 initial blink countdown can reach 0 (StartedBlinks stays 0)",
            initial is >= 400 and <= 799 && fuse == 100 && state.StartedBlinks == 0 && !state.Active && state.Countdown > 0 &&
            (ice.State.RemoveRequested || !ice.State.IsAlive),
            $"initial={initial} fuse={fuse} started={state.StartedBlinks} countdown={state.Countdown} remove={ice.State.RemoveRequested} alive={ice.State.IsAlive}");
    }

    private void RunIceDirectOverlay()
    {
        var host = new NullActorHost(0x58AF2u) { IsNight = true };
        var ice = (PlantActor)Actor.Spawn(ActorId.Parse("P_15"), _catalog, _assets.ReanimLibrary!, 200f, 300f, 0,
            aiEnabled: true, isPreview: false, host: host, handle: 0x58A15, parent: this);
        ice.SetProcess(false);
        ice.State.AttackCooldown = 1_000_000;
        ice.State.StateTimer = 1_000_000; // hold the fuse open to exercise the shared generic blink path directly
        var state = ice.State.PlantBlink!;
        state.Countdown = 1;
        host.Advance();
        ice.Tick(host);
        var layer = ice.BlinkLayer;
        Check("ice P_15 direct: generic anim_blink overlay works when the fuse is held open (3 frames, 15 fps, body anim_face)",
            state.Active && state.ActiveAnimation == "anim_blink" && state.ActiveFrames == 3 && state.ActiveDurationTicks == 20 &&
            layer is not null && layer.Name == "Blink" && layer.GetParent() == ice.Sprite &&
            Approx(layer.OverlayTransform, ExpectedOverlay(ice, ice.State.Definition.Blink!)) &&
            layer.GetVisibleTrackNames().Contains("anim_blink"),
            $"anim={state.ActiveAnimation} active={state.Active} visible=[{string.Join(",", layer?.GetVisibleTrackNames() ?? new List<string>())}]");
        ice.Visible = false;
        ice.QueueFree();
    }

    // ------------------------------------------------------------------ rendered stage (window run)

    private static readonly string[] StageIds =
    {
        "P_01", "P_02", "P_04", "P_05", "P_06", "P_08", "P_09", "P_10", "P_11", "P_14", "P_15", "P_17", "P_22", "P_23",
    };

    private static readonly Dictionary<string, string> StageNames = new()
    {
        ["P_01"] = "P_01 Peashooter\nblink [1..3] head",
        ["P_02"] = "P_02 Sunflower\nblink [1..3] anim_idle",
        ["P_04"] = "P_04 Wall-nut\nRand(10) twice/thrice",
        ["P_05"] = "P_05 Potato Mine\narmed blink [32..34]",
        ["P_06"] = "P_06 Snow Pea\nblink [1..3] head",
        ["P_08"] = "P_08 Repeater\nblink [1..3] head",
        ["P_09"] = "P_09 Puff-shroom\nblink [1..3]",
        ["P_10"] = "P_10 Sun-shroom\nblink [1..3]",
        ["P_11"] = "P_11 Fume-shroom\nblink [1..3]",
        ["P_14"] = "P_14 Scaredy-shroom\nblink [1..3] eye tracks",
        ["P_15"] = "P_15 Ice-shroom (direct)\nblink [1..3]",
        ["P_17"] = "P_17 Lily Pad\nblink [1..3] anim_idle",
        ["P_22"] = "P_22 Spikeweed\nblink [1..3]",
        ["P_23"] = "P_23 Torchwood\nblink [0..3] eyes 1..3",
    };

    private List<PlantActor> BuildStage(NullActorHost host)
    {
        AddChild(new ColorRect { Name = "Blink58Background", Color = new Color(0.08f, 0.17f, 0.12f, 1f), Size = new Vector2(800, 600), ZIndex = -100 });
        var title = new Label { Text = "r58 visible idle blink - startup_slice anim_blink @15fps (auto-hold, 3 frames; Torchwood 4)", Position = new Vector2(14, 8), Modulate = Colors.White, ZIndex = 90 };
        title.AddThemeFontSizeOverride("font_size", 14);
        AddChild(title);
        var actors = new List<PlantActor>();
        for (var i = 0; i < StageIds.Length; i++)
        {
            var id = StageIds[i];
            var col = i % 5;
            var row = i / 5;
            var x = 82f + col * 158f;
            var y = 108f + row * 188f;
            var actor = (PlantActor)Actor.Spawn(ActorId.Parse(id), _catalog, _assets.ReanimLibrary!, x, y, row,
                aiEnabled: true, isPreview: false, host: host, handle: 0x58D00 + i, parent: this);
            actor.State.AttackCooldown = 1_000_000;
            actor.State.StateTimer = 1_000_000;
            if (id == "P_05")
            {
                actor.State.State = ProximityMineComponent.StateArmed;
                actor.State.StateTimer = 0;
            }
            actor.SyncVisualFrame();
            var label = new Label
            {
                Text = StageNames[id],
                Position = new Vector2(x - 68, y + 62),
                Modulate = Colors.White,
                ZIndex = 90,
            };
            label.AddThemeFontSizeOverride("font_size", 10);
            AddChild(label);
            actors.Add(actor);
            GD.Print($"BLINK58 STAGE spawned {id} at ({x},{y}) state={actor.State.State} blinkCd={actor.State.PlantBlink?.Countdown}");
        }
        return actors;
    }

    private void TriggerStage(List<PlantActor> actors, NullActorHost host)
    {
        foreach (var actor in actors)
        {
            var id = actor.State.ActorId.Value;
            var blink = actor.State.PlantBlink!;
            blink.Countdown = 1;
            host.Advance();
            actor.Tick(host);
            if (id == "P_04")
            {
                var guard = 0;
                while (blink.Active && blink.ActiveAnimation == "anim_blink_twitch" && guard++ < 20)
                {
                    blink.Countdown = 1;
                    host.Advance();
                    actor.Tick(host);
                }
            }
            var targetElapsed = id == "P_09" ? 4 : 8;
            var guard2 = 0;
            while (blink.Active && blink.ActiveElapsedTicks < targetElapsed && guard2++ < 40)
            {
                host.Advance();
                actor.Tick(host);
            }
            actor.SyncVisualFrame();
            GD.Print($"BLINK58 STAGE ticked {id} active={blink.Active} anim={blink.ActiveAnimation} elapsed={blink.ActiveElapsedTicks} cursor={actor.BlinkLayer?.Cursor:F3} visible=[{string.Join(",", actor.BlinkLayer?.GetVisibleTrackNames() ?? new List<string>())}]");
        }
    }

    private bool SaveCapture(string path)
    {
        var image = GetViewport().GetTexture().GetImage();
        if (image is null)
        {
            Check("stage shot image not null", false, path);
            return false;
        }
        if (image.GetWidth() != 800 || image.GetHeight() != 600)
            image.Resize(800, 600, Image.Interpolation.Bilinear);
        var absolute = System.IO.Path.IsPathRooted(path) ? path : System.IO.Path.GetFullPath(System.IO.Path.Combine(ProjectSettings.GlobalizePath("res://"), path));
        var dir = System.IO.Path.GetDirectoryName(absolute);
        if (!string.IsNullOrEmpty(dir)) System.IO.Directory.CreateDirectory(dir);
        var error = image.SavePng(absolute);
        Check("stage shot saved " + absolute, error == Error.Ok, "error=" + error);
        GD.Print($"BLINK58 SHOT {absolute} error={error}");
        return error == Error.Ok;
    }

    private async Task CaptureStageAsync(List<PlantActor> actors, NullActorHost host)
    {
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        var idlePath = _shot.EndsWith(".png", StringComparison.OrdinalIgnoreCase)
            ? _shot[..^4] + "-idle.png"
            : _shot + "-idle.png";
        SaveCapture(idlePath);
        if (DisplayServer.GetName().Equals("headless", StringComparison.OrdinalIgnoreCase))
        {
            Check("windowed stage capture requires a rendering display (headless skips visible blink shots)", false, $"display={DisplayServer.GetName()}");
        }
        else
        {
            TriggerStage(actors, host);
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            SaveCapture(_shot);
        }
        GD.Print($"BLINK58 SUMMARY checks={_checks} pass={_checks - _failures} fail={_failures}");
        GetTree().Quit(_failures == 0 ? 0 : 4);
    }
}
