using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.Level;
using PVZGodotZP.Presentation.Actors;
using PVZGodotZP.Presentation.Reanim;

namespace PVZGodotZP.Dev;

/// <summary>
/// r57 / R56-A01 + R56-A02 real-runtime probe: the generic PlantInitialize body-rate draw
/// RandRangeFloat(10,15) now runs for every in-play plant with a body reanim, then the generic
/// blink countdown 400+Rand(400), then the component OnSpawn rolls (launch counter), then the
/// data-driven switch overrides (pea family 15..20 / Potato Mine fixed 12 / Wall-nut blink
/// 1000+Rand(1000)). Blink countdown/DoBlink/clip state now lives on the simulation clock and
/// consumes the SHARED board RNG (no handle-local stream).
/// Drives the real LevelRuntime + ActorSceneBridge + PlantActor/ReanimPlayer for
/// P_01 Peashooter, P_02 Sunflower, P_04 Wall-nut, P_05 Potato Mine and P_06 Snow Pea with
/// synthetic levels (no shipped level id), comparing every stored value and the shared RNG
/// state hash against an independent Mt19937 advanced in the exact original order.
/// Run: Godot --headless --path . res://src/Dev/PlantRateRngR57Probe.tscn
/// </summary>
public partial class PlantRateRngR57Probe : Node2D
{
    private int _checks;
    private int _failures;
    private GameData _data = null!;
    private LevelAssets _assets = null!;

    private void Check(string name, bool ok, string detail = "")
    {
        _checks++;
        if (!ok) _failures++;
        var line = "PLANTRATE57 " + (ok ? "PASS " : "FAIL ") + name + (detail.Length > 0 ? " | " + detail : "");
        GD.Print(line);
        if (!ok) GD.PrintErr(line);
    }

    private static string F(float v) => v.ToString("0.########", CultureInfo.InvariantCulture);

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

    private sealed class Rig
    {
        public required LevelRuntime Runtime { get; init; }
        public required ActorSceneBridge Bridge { get; init; }
        public required Node2D Layer { get; init; }
    }

    private Rig NewRig(string tag, uint seed, params string[] cards)
    {
        var definition = SyntheticLevel("r57-plant-rate-" + tag, cards);
        var plan = LevelInterpreter.Interpret(definition, _data);
        var layer = new Node2D { Name = "R57Layer_" + tag };
        AddChild(layer);
        var bridge = new ActorSceneBridge(_assets);
        var runtime = new LevelRuntime(_data, definition, plan, _assets, new LevelAudioBridge(this), bridge, layer,
            seed: seed, playerName: "PlantRateRngR57Probe", deferStartupAudio: true,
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

    public override void _Ready()
    {
        try
        {
            _data = GameDataLoader.LoadEmbedded();
            _assets = new LevelAssets();
            RunPeashooter(0x57A1u);
            RunSnowPea(0x57A5u);
            RunSunflower(0x57A2u);
            RunWallNut(0x57A3u);
            RunPotatoMine(0x57A4u);
        }
        catch (Exception exception)
        {
            _failures++;
            GD.PrintErr("PLANTRATE57 EXCEPTION " + exception);
        }
        GD.Print($"PLANTRATE57 SUMMARY checks={_checks} pass={_checks - _failures} fail={_failures}");
        GetTree().Quit(_failures == 0 && _checks > 0 ? 0 : 1);
    }

    // ------------------------------------------------------------------ P_01 Peashooter
    private void RunPeashooter(uint seed)
    {
        var rig = NewRig("pea", seed, "PEASHOOTER");
        var runtime = rig.Runtime;
        var reference = runtime.Rng.Clone();
        var rate0 = 10f + (float)reference.NextFloatRange(5f);
        var blink0 = 400 + reference.NextBelow(400);
        var launch = reference.NextBelow(151);
        var over = 15f + (float)reference.NextFloatRange(5f);
        var planted = runtime.TryPlant(Slot(runtime, "PEASHOOTER"), 1, 0);
        var pea = FindPlant(rig, "P_01");
        Check("pea P_01: real TryPlant creates a visual-bound PlantActor", planted && pea is not null && pea.State.VisualBound);
        if (pea is null) return;
        pea.SetProcess(false);
        Check("pea P_01: first PlantInitialize token is RandRangeFloat(10,15) and is stored",
            MathF.Abs(pea.State.PlantInitializeRateFps - rate0) < 0.00001f && pea.State.PlantInitializeRateFps >= 10f && pea.State.PlantInitializeRateFps <= 15f,
            $"stored={F(pea.State.PlantInitializeRateFps)} firstDraw={F(rate0)}");
        Check("pea P_01: final body rate is the 15..20 switch override drawn AFTER blink Rand(400) and launch Rand(151)",
            MathF.Abs(pea.State.BodyAnimationRateFps - over) < 0.00001f && pea.State.BodyAnimationRateFps >= 15f && pea.State.BodyAnimationRateFps <= 20f &&
            pea.State.PlantBlink is not null && pea.State.PlantBlink.Countdown == blink0 && pea.State.AttackCooldown == launch,
            $"body={F(pea.State.BodyAnimationRateFps)} expectedOverride={F(over)} blink={pea.State.PlantBlink?.Countdown}/{blink0} cooldown={pea.State.AttackCooldown}/{launch} (post-spawn plant_placed Foley cue draws follow these tokens)");
        pea.SyncVisualFrame();
        Check("pea P_01: real ReanimPlayer body idle plays at the 15..20 override rate",
            pea.Sprite!.Body?.CurrentAnimation?.Name == "anim_idle" && MathF.Abs(BodyFps(pea) - over) < 0.001f,
            $"anim={pea.Sprite.Body?.CurrentAnimation?.Name} bodyFps={F(BodyFps(pea))}");

        // Isolate the shared UpdateBlink countdown from the shooter cadence (no target exists yet,
        // but the expiry reset would otherwise consume Rand(15) inside this 400..799 tick window).
        pea.State.AttackCooldown = 1_000_000;
        RunGenericBlinkWindow(rig, pea, "pea P_01", blink0, over);
    }

    // ------------------------------------------------------------------ P_06 Snow Pea
    private void RunSnowPea(uint seed)
    {
        var rig = NewRig("snow", seed, "SNOW_PEA");
        var runtime = rig.Runtime;
        var reference = runtime.Rng.Clone();
        var rate0 = 10f + (float)reference.NextFloatRange(5f);
        var blink0 = 400 + reference.NextBelow(400);
        var launch = reference.NextBelow(151);
        var over = 15f + (float)reference.NextFloatRange(5f);
        var planted = runtime.TryPlant(Slot(runtime, "SNOW_PEA"), 1, 0);
        var snow = FindPlant(rig, "P_06");
        Check("snow P_06: real TryPlant creates a visual-bound PlantActor", planted && snow is not null && snow.State.VisualBound);
        if (snow is null) return;
        snow.SetProcess(false);
        Check("snow P_06: first token generic RandRangeFloat(10,15), then generic blink 400+Rand(400), launch Rand(151), pea override RandRangeFloat(15,20)",
            MathF.Abs(snow.State.PlantInitializeRateFps - rate0) < 0.00001f &&
            MathF.Abs(snow.State.BodyAnimationRateFps - over) < 0.00001f && snow.State.BodyAnimationRateFps >= 15f && snow.State.BodyAnimationRateFps <= 20f &&
            snow.State.PlantBlink is not null && snow.State.PlantBlink.Countdown == blink0 && snow.State.AttackCooldown == launch,
            $"init={F(snow.State.PlantInitializeRateFps)}/{F(rate0)} body={F(snow.State.BodyAnimationRateFps)}/{F(over)} blink={snow.State.PlantBlink?.Countdown}/{blink0} cooldown={snow.State.AttackCooldown}/{launch}");
        snow.SyncVisualFrame();
        Check("snow P_06: real ReanimPlayer body idle plays at the 15..20 override rate",
            snow.Sprite!.Body?.CurrentAnimation?.Name == "anim_idle" && MathF.Abs(BodyFps(snow) - over) < 0.001f,
            $"anim={snow.Sprite.Body?.CurrentAnimation?.Name} bodyFps={F(BodyFps(snow))}");

        snow.State.AttackCooldown = 1_000_000;
        RunGenericBlinkWindow(rig, snow, "snow P_06", blink0, over);
    }

    /// <summary>Awake generic UpdateBlink/DoBlink 400+Rand(400) pre-roll on the shared board RNG.</summary>
    private void RunGenericBlinkWindow(Rig rig, PlantActor actor, string label, int initialCountdown, float expectedBodyFps)
    {
        var runtime = rig.Runtime;
        var state = actor.State.PlantBlink!;
        var quietHash = runtime.Rng.StateHash();
        for (var tick = 1; tick < initialCountdown; tick++)
        {
            runtime.Step();
            if (tick == 1)
                Check(label + ": first awake simulation tick decrements the shared-RNG blink countdown by 1 with no draw",
                    state.Countdown == initialCountdown - 1);
        }
        Check(label + ": countdown ticks down to 1 without any shared RNG draw",
            state.Countdown == 1 && runtime.Rng.StateHash() == quietHash && !state.Active && actor.BlinkLayer is null,
            $"countdown={state.Countdown} rngSame={runtime.Rng.StateHash() == quietHash} active={state.Active} layer={(actor.BlinkLayer is not null)}");
        var before = runtime.Rng.Clone();
        var expectedPreRoll = 400 + before.NextBelow(400);
        runtime.Step();
        // r58: these plain species now carry the original anim_blink clip (3 frames, clipRoll 0).
        // The default AttachBlinkAnim branch starts it deterministically: the only shared-RNG
        // token on this tick is still the unconditional 400+Rand(400) pre-roll (zero added draws).
        Check(label + ": DoBlink pre-roll 400+Rand(400) is the ONLY shared token when countdown reaches 0; plain anim_blink starts without a clip draw",
            state.Countdown == expectedPreRoll && state.Countdown is >= 400 and <= 799 &&
            runtime.Rng.StateHash() == before.StateHash() && state.StartedBlinks == 1 && state.Active &&
            state.ActiveAnimation == "anim_blink" && state.ActiveFrames == 3 && state.ActiveDurationTicks == 20,
            $"countdown={state.Countdown} expectedPreRoll={expectedPreRoll} rngEqual={runtime.Rng.StateHash() == before.StateHash()} started={state.StartedBlinks} active={state.Active} anim={state.ActiveAnimation} frames={state.ActiveFrames}");
        actor.SyncVisualFrame();
        var blinkLayer = actor.BlinkLayer;
        Check(label + ": presentation keeps the rolled body idle rate and attaches the real Blink overlay (anim_blink, 15 fps, manual cursor)",
            actor.Sprite!.Body?.CurrentAnimation?.Name == "anim_idle" && MathF.Abs(BodyFps(actor) - expectedBodyFps) < 0.001f &&
            blinkLayer is not null && blinkLayer.Name == "Blink" && blinkLayer.GetParent() == actor.Sprite && !blinkLayer.AutoAdvance &&
            blinkLayer.CurrentAnimation?.Name == "anim_blink" && MathF.Abs(blinkLayer.Speed * actor.Sprite.BodyDefinition!.Fps - 15f) < 0.01f &&
            blinkLayer.Definition!.Fps > 0f,
            $"anim={actor.Sprite.Body?.CurrentAnimation?.Name} bodyFps={F(BodyFps(actor))} expected={F(expectedBodyFps)} layer={(blinkLayer is null ? "null" : blinkLayer.CurrentAnimation?.Name)} layerFps={(blinkLayer is null ? 0f : blinkLayer.Speed * blinkLayer.Definition!.Fps)}");
    }

    // ------------------------------------------------------------------ P_02 Sunflower
    private void RunSunflower(uint seed)
    {
        var rig = NewRig("sun", seed, "SUNFLOWER");
        var runtime = rig.Runtime;
        var reference = runtime.Rng.Clone();
        var rate0 = 10f + (float)reference.NextFloatRange(5f);
        var blink0 = 400 + reference.NextBelow(400);
        var firstCounter = reference.NextRange(300, 1251);
        var planted = runtime.TryPlant(Slot(runtime, "SUNFLOWER"), 1, 0);
        var sun = FindPlant(rig, "P_02");
        Check("sunflower P_02: real TryPlant creates a visual-bound PlantActor", planted && sun is not null && sun.State.VisualBound);
        if (sun is null) return;
        sun.SetProcess(false);
        Check("sunflower P_02: generic RandRangeFloat(10,15) is first, generic blink 400+Rand(400) second, then the MakesSun first counter RandRangeInt(300,1250) third; no override draw",
            MathF.Abs(sun.State.PlantInitializeRateFps - rate0) < 0.00001f &&
            MathF.Abs(sun.State.BodyAnimationRateFps - rate0) < 0.00001f && sun.State.BodyAnimationRateFps >= 10f && sun.State.BodyAnimationRateFps <= 15f &&
            sun.State.PlantBlink is not null && sun.State.PlantBlink.Countdown == blink0 && sun.State.StateTimer == firstCounter,
            $"init={F(sun.State.PlantInitializeRateFps)}/{F(rate0)} body={F(sun.State.BodyAnimationRateFps)} blink={sun.State.PlantBlink?.Countdown}/{blink0} counter={sun.State.StateTimer}/{firstCounter}");
        sun.SyncVisualFrame();
        Check("sunflower P_02: real ReanimPlayer body idle plays at the rolled 10..15 rate (not fixed 12)",
            sun.Sprite!.Body?.CurrentAnimation?.Name == "anim_idle" && MathF.Abs(BodyFps(sun) - rate0) < 0.001f,
            $"anim={sun.Sprite.Body?.CurrentAnimation?.Name} bodyFps={F(BodyFps(sun))}");

        // Keep the first/periodic production counters from interleaving their reset draws.
        sun.State.StateTimer = 1_000_000;
        RunGenericBlinkWindow(rig, sun, "sunflower P_02", blink0, rate0);
    }

    // ------------------------------------------------------------------ P_04 Wall-nut (visible blink clip)
    private void RunWallNut(uint seed)
    {
        var rig = NewRig("walnut", seed, "WALL_NUT");
        var runtime = rig.Runtime;
        var reference = runtime.Rng.Clone();
        var rate0 = 10f + (float)reference.NextFloatRange(5f);
        var genericBlink = 400 + reference.NextBelow(400);
        var overrideBlink = 1000 + reference.NextBelow(1000);
        var planted = runtime.TryPlant(Slot(runtime, "WALL_NUT"), 1, 0);
        var walnut = FindPlant(rig, "P_04");
        Check("walnut P_04: real TryPlant creates a visual-bound PlantActor", planted && walnut is not null && walnut.State.VisualBound);
        if (walnut is null) return;
        walnut.SetProcess(false);
        Check("walnut P_04: generic body rate 10..15 first, generic blink 400+Rand(400) second (consumed), then the nut override 1000+Rand(1000) final",
            MathF.Abs(walnut.State.PlantInitializeRateFps - rate0) < 0.00001f &&
            MathF.Abs(walnut.State.BodyAnimationRateFps - rate0) < 0.00001f && walnut.State.BodyAnimationRateFps >= 10f && walnut.State.BodyAnimationRateFps <= 15f &&
            genericBlink is >= 400 and <= 799 && overrideBlink is >= 1000 and <= 1999 &&
            walnut.State.PlantBlink is not null && walnut.State.PlantBlink.Countdown == overrideBlink,
            $"init={F(walnut.State.PlantInitializeRateFps)}/{F(rate0)} body={F(walnut.State.BodyAnimationRateFps)} blink={walnut.State.PlantBlink?.Countdown}/{overrideBlink}");
        walnut.SyncVisualFrame();
        Check("walnut P_04: real ReanimPlayer body idle plays at the rolled 10..15 rate",
            walnut.Sprite!.Body?.CurrentAnimation?.Name == "anim_idle" && MathF.Abs(BodyFps(walnut) - rate0) < 0.001f,
            $"anim={walnut.Sprite.Body?.CurrentAnimation?.Name} bodyFps={F(BodyFps(walnut))}");
        var state = walnut.State.PlantBlink!;
        var postSpawnHash = runtime.Rng.StateHash();
        for (var tick = 1; tick < overrideBlink; tick++)
            runtime.Step();
        Check("walnut P_04: first blink fires on exactly the 1000+Rand(1000) initial countdown tick with no prior shared draw",
            state.Countdown == 1 && !state.Active && runtime.Rng.StateHash() == postSpawnHash && walnut.BlinkLayer is null,
            $"countdown={state.Countdown} active={state.Active} rngEqual={runtime.Rng.StateHash() == postSpawnHash}");

        var before = runtime.Rng.Clone();
        var preRoll = 400 + before.NextBelow(400);
        var repeat = 1000 + before.NextBelow(1000);
        var hit = before.NextBelow(10);
        var expectedAnimation = hit < 1 ? "anim_blink_twitch" : hit < 7 ? "anim_blink_twice" : "anim_blink_thrice";
        walnut.SyncVisualFrame();
        runtime.Step();
        var layer = walnut.BlinkLayer;
        var frames = state.ActiveFrames;
        walnut.SyncVisualFrame();
        Check("walnut P_04: DoBlink tick draws pre-roll 400+Rand(400), nut repeat 1000+Rand(1000), then weighted Rand(10) clip on the shared board RNG",
            state.Active && state.StartedBlinks == 1 && state.ActiveAnimation == expectedAnimation && state.Countdown == repeat &&
            preRoll is >= 400 and <= 799 && runtime.Rng.StateHash() == before.StateHash(),
            $"anim={state.ActiveAnimation}/{expectedAnimation} countdown={state.Countdown}/{repeat} rngEqual={runtime.Rng.StateHash() == before.StateHash()}");
        Check("walnut P_04: real PlantActor owns the Blink ReanimPlayer child (15 fps, child of Sprite, manual cursor 0 at clip start)",
            layer is not null && layer.Name == "Blink" && layer.GetParent() == walnut.Sprite && !layer.AutoAdvance &&
            layer.CurrentAnimation?.Name == expectedAnimation && MathF.Abs(layer.Speed * walnut.Sprite!.BodyDefinition!.Fps - 15f) < 0.01f &&
            MathF.Abs(layer.Cursor) < 0.01f && state.ActiveElapsedTicks == 0,
            $"layer={(layer is null ? "null" : layer.CurrentAnimation?.Name)} cursor={layer?.Cursor:F3} frames={frames}");
        var duration = state.ActiveDurationTicks;
        var hashDuringClip = runtime.Rng.StateHash();
        var cursorOk = true;
        for (var k = 1; k < duration; k++)
        {
            runtime.Step();
            var bl = walnut.BlinkLayer;
            if (bl is null || !state.Active) { cursorOk = false; break; }
            var expectedLocal = MathF.Min(frames - 0.0001f, k * 0.15f);
            if (MathF.Abs(bl.Cursor - expectedLocal) > 0.001f) cursorOk = false;
            if (state.ActiveElapsedTicks != k) cursorOk = false;
        }
        Check("walnut P_04: blink cursor advances 0.15 frame/tick at 100Hz for the full-last-frame duration with zero shared draws",
            cursorOk && state.Active && runtime.Rng.StateHash() == hashDuringClip,
            $"duration={duration} frames={frames} cursorOk={cursorOk} active={state.Active} rngSame={runtime.Rng.StateHash() == hashDuringClip}");
        runtime.Step();
        Check("walnut P_04: blink ends on the tick after the last shown frame; real Blink layer removed; body keeps anim_idle at rolled fps",
            !state.Active && state.CompletedBlinks == 1 && walnut.BlinkLayer is null && state.Countdown == repeat - duration &&
            walnut.Sprite!.Body?.CurrentAnimation?.Name == "anim_idle" && MathF.Abs(BodyFps(walnut) - rate0) < 0.001f,
            $"active={state.Active} completed={state.CompletedBlinks} layer={(walnut.BlinkLayer is null ? "null" : "present")} countdown={state.Countdown} bodyFps={F(BodyFps(walnut))}");

        // Second blink: armed repeat countdown from the DoBlink draws above.
        var guard = 0;
        while (state.StartedBlinks < 2 && guard++ < 2600)
            runtime.Step();
        // The repeat countdown runs concurrently with the active clip (duration ticks), so after
        // the clip ends the remaining quiet gap is repeat - duration.
        Check("walnut P_04: second blink starts after exactly the rolled 1000..1999 repeat countdown (minus the active clip's concurrent ticks) with a real layer",
            state.StartedBlinks == 2 && guard == repeat - duration && state.Active && walnut.BlinkLayer is not null && state.ActiveAnimation is "anim_blink_twitch" or "anim_blink_twice" or "anim_blink_thrice",
            $"guard={guard} expectedGap={repeat - duration} repeat={repeat} duration={duration} started={state.StartedBlinks} active={state.Active} layer={(walnut.BlinkLayer is not null)}");
    }

    // ------------------------------------------------------------------ P_05 Potato Mine
    private void RunPotatoMine(uint seed)
    {
        var rig = NewRig("mine", seed, "POTATO_MINE");
        var runtime = rig.Runtime;
        var reference = runtime.Rng.Clone();
        var rate0 = 10f + (float)reference.NextFloatRange(5f);
        var blink0 = 400 + reference.NextBelow(400);
        var planted = runtime.TryPlant(Slot(runtime, "POTATO_MINE"), 1, 0);
        var mine = FindPlant(rig, "P_05");
        Check("mine P_05: real TryPlant creates a visual-bound PlantActor (buried, State 0, timer 1500)", planted && mine is not null && mine.State.VisualBound && mine.State.State == 0 && mine.State.StateTimer == 1500);
        if (mine is null) return;
        mine.SetProcess(false);
        Check("mine P_05: first PlantInitialize token is RandRangeFloat(10,15); body mAnimRate is then fixed 12 fps without another draw; generic blink 400+Rand(400) is second",
            MathF.Abs(mine.State.PlantInitializeRateFps - rate0) < 0.00001f && mine.State.BodyAnimationRateFps == 12f &&
            mine.State.PlantBlink is not null && mine.State.PlantBlink.Countdown == blink0 && mine.State.MineArmedRateFps == 0f,
            $"init={F(mine.State.PlantInitializeRateFps)}/{F(rate0)} body={F(mine.State.BodyAnimationRateFps)} blink={mine.State.PlantBlink?.Countdown}/{blink0}");
        mine.SyncVisualFrame();
        Check("mine P_05: buried body shows anim_idle at fixed 12 fps (not the discarded generic roll)",
            mine.Sprite!.Body?.CurrentAnimation?.Name == "anim_idle" && MathF.Abs(BodyFps(mine) - 12f) < 0.001f,
            $"anim={mine.Sprite.Body?.CurrentAnimation?.Name} bodyFps={F(BodyFps(mine))}");

        // Buried ticks 1..1499: only the generic blink countdown/pre-roll touches the shared RNG.
        var state = mine.State.PlantBlink!;
        var buriedReference = runtime.Rng.Clone();
        var blinkCd = state.Countdown;
        var buriedBlinkDraws = 0;
        var buriedOk = true;
        for (var tick = 1; tick < 1500; tick++)
        {
            runtime.Step();
            if (blinkCd > 0)
            {
                blinkCd--;
                if (blinkCd == 0)
                {
                    var expectedPre = 400 + buriedReference.NextBelow(400);
                    if (mine.State.PlantBlink.Countdown != expectedPre) { buriedOk = false; break; }
                    blinkCd = expectedPre;
                    buriedBlinkDraws++;
                }
            }
            if (mine.State.PlantBlink.Countdown != blinkCd || runtime.Rng.StateHash() != buriedReference.StateHash() || mine.State.State != 0)
            {
                buriedOk = false;
                break;
            }
        }
        Check("mine P_05: buried ticks 1..1499 decrement the shared-RNG blink countdown; each zero tick draws only the generic pre-roll 400+Rand(400) (mine guard after the draw)",
            buriedOk && buriedBlinkDraws >= 1 && mine.State.State == 0 && mine.State.StateTimer == 1,
            $"buriedOk={buriedOk} preRolls={buriedBlinkDraws} state={mine.State.State} timer={mine.State.StateTimer} countdown={mine.State.PlantBlink.Countdown}/{blinkCd}");

        // Step through rising (dirt_rise cue and the armed transition). At the arming tick the
        // armed rate 12..15 is drawn first, then the armed blink countdown 400+Rand(4000) as the
        // second shared token; the same tick's UpdateBlink then decrements it by one.
        runtime.Step(); // tick 1500: Buried -> Rising (dirt_rise cue may draw audio RNG)
        Check("mine P_05: tick 1500 enters StateRising with timer 106", mine.State.State == 1 && mine.State.StateTimer == 106,
            $"state={mine.State.State} timer={mine.State.StateTimer}");
        var armedOk = false;
        var armedDetail = string.Empty;
        var guard = 0;
        while (mine.State.State != ProximityMineComponent.StateArmed && guard++ < 200)
        {
            var willArm = mine.State.State == 1 && mine.State.StateTimer == 1;
            var before = runtime.Rng.Clone();
            runtime.Step();
            if (willArm)
            {
                var expectedArmed = 12f + (float)before.NextFloatRange(3f);
                var expectedBlink = 400 + before.NextBelow(4000);
                armedOk = mine.State.State == 2 && MathF.Abs(mine.State.MineArmedRateFps - expectedArmed) < 0.00001f &&
                    mine.State.MineArmedRateFps is >= 12f and <= 15f &&
                    state.Countdown == expectedBlink - 1 &&
                    runtime.Rng.StateHash() == before.StateHash();
                armedDetail = $"armed={F(mine.State.MineArmedRateFps)}/{F(expectedArmed)} blink={state.Countdown}/{expectedBlink - 1} rngEqual={runtime.Rng.StateHash() == before.StateHash()}";
            }
        }
        Check("mine P_05: rise completes at +106 ticks; arming tick draws armed rate 12..15 first and armed blink 400+Rand(4000) second on the shared RNG",
            armedOk && mine.State.State == 2 && mine.State.MineArmedRateFps is >= 12f and <= 15f,
            $"ticks={guard} state={mine.State.State} {armedDetail}");
        mine.SyncVisualFrame();
        var glow = mine.Sprite!.GetNodeOrNull<ReanimPlayer>("MineGlow");
        Check("mine P_05: presentation anim_armed and MineGlow read the armed shared-RNG rate (-2 for glow); blink countdown is the 4000-range roll",
            mine.Sprite.Body?.CurrentAnimation?.Name == "anim_armed" && MathF.Abs(BodyFps(mine) - mine.State.MineArmedRateFps) < 0.001f &&
            glow is not null && MathF.Abs(BodyFps(mine) - 2f - glow.Speed * glow.Definition!.Fps) < 0.01f && state.Countdown is >= 399 and <= 4398,
            $"anim={mine.Sprite.Body?.CurrentAnimation?.Name} bodyFps={F(BodyFps(mine))} stored={F(mine.State.MineArmedRateFps)} glow={(glow is null ? "null" : F(glow.Speed * glow.Definition!.Fps))} blink={state.Countdown}");
        GD.Print($"PLANTRATE57 INFO mine rngHash={runtime.Rng.StateHash():X16} armed={F(mine.State.MineArmedRateFps)} blink={state.Countdown}");
    }
}
