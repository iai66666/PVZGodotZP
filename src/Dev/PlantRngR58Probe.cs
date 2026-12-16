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

namespace PVZGodotZP.Dev;

/// <summary>
/// r58 / plantrng-r58 real-runtime probe for the two remaining plant shared-RNG sites:
///  1) PlantInitialize switch tail 0x45db60 (EN ghidra_r21_plantall.txt:1032-1062 / GOTY
///     Plant.cpp:372-400): in-play Puff-shroom mX += Rand(10)-5, mY += Rand(6)-3; Sun-shroom
///     mX += Rand(10)-5, mY += Rand(10)-5 (X draw first, after the launch/first-sun counter).
///  2) Plant::Animate 0x464db0 top (EN ghidra_r21_plantall.txt:5347-5352 / GOTY
///     Plant.cpp:3420-3426): Cherry Bomb draws RandRangeFloat(-1,1) twice per awake tick
///     (mShakeOffsetX then mShakeOffsetY) on the shared board RNG before AnimateNuts/UpdateBlink;
///     the presentation only copies the stored offsets to the Body player (shadow does not move).
/// Drives the real LevelRuntime + ActorSceneBridge + PlantActor/ReanimPlayer with synthetic
/// night levels (no shipped level id), plus bare NullActorHost order checks. Captures a mid-level
/// snapshot while Sun-shroom/Puff-shroom/CherryBomb are all alive and replays it on a fresh
/// runtime: RNG hash, jittered positions, shake offsets, Body local position and shared-RNG
/// state must match live and stay equal for 20 further ticks.
/// Run: Godot --headless --path . res://src/Dev/PlantRngR58Probe.tscn
/// </summary>
public partial class PlantRngR58Probe : Node2D
{
    private int _checks;
    private int _failures;
    private GameData _data = null!;
    private LevelAssets _assets = null!;
    private ActorCatalog _catalog = null!;

    private void Check(string name, bool ok, string detail = "")
    {
        _checks++;
        if (!ok) _failures++;
        var line = "PLANTRNG58 " + (ok ? "PASS " : "FAIL ") + name + (detail.Length > 0 ? " | " + detail : "");
        GD.Print(line);
        if (!ok) GD.PrintErr(line);
    }

    private static string F(float v) => v.ToString("0.########", CultureInfo.InvariantCulture);
    private static float ShakeNext(Mt19937 rng) => -1f + (float)rng.NextFloatRange(2f);

    private static LevelDefinition SyntheticLevel(string id, params string[] seeds) => new()
    {
        SchemaVersion = LevelDefinition.CurrentSchemaVersion, Index = 1, Id = id, Area = 1, Sub = 1, Type = "adventure",
        Terrain = new LevelTerrainDefinition { Kind = "night", Rows = 1, PlayableRows = new List<int> { 0 } },
        StartingSun = 5000,
        SeedBank = new LevelSeedBankDefinition { Mode = "locked", Capacity = seeds.Length, Seeds = seeds.ToList() },
        AllowedZombies = new List<string> { "ZOMBIE" },
        Waves = new LevelWavesDefinition { Mode = "script", Count = 1, FirstCountdown = 50000, Script = new List<LevelScriptWaveDefinition>
            { new() { Countdown = 50000, Flag = false, HugeWave = false, Zombies = new List<string> { "ZOMBIE" } } } },
    };

    private sealed class Rig
    {
        public required LevelRuntime Runtime { get; init; }
        public required ActorSceneBridge Bridge { get; init; }
        public required Node2D Layer { get; init; }
        public required LevelDefinition Definition { get; init; }
        public required LevelPlan Plan { get; init; }
    }

    private Rig NewRig(string tag, uint seed, params string[] cards)
    {
        var definition = SyntheticLevel("r58-plant-rng-" + tag, cards);
        var plan = LevelInterpreter.Interpret(definition, _data);
        var layer = new Node2D { Name = "R58Layer_" + tag };
        AddChild(layer);
        var bridge = new ActorSceneBridge(_assets);
        var runtime = new LevelRuntime(_data, definition, plan, _assets, new LevelAudioBridge(this), bridge, layer,
            seed: seed, playerName: "PlantRngR58Probe", deferStartupAudio: true,
            chooserProfile: new SeedChooserProfile { Level = 8, Unlocks = cards },
            chooserPolicy: SeedChooserPolicyKind.UnlockCount);
        runtime.ConfirmChooser(cards);
        return new Rig { Runtime = runtime, Bridge = bridge, Layer = layer, Definition = definition, Plan = plan };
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
            _catalog = ActorCatalog.LoadEmbedded();
            RunBarePuffSunOrder();
            RunBareCherry100Ticks();
            RunRuntimePuffJitter();
            RunRuntimeSunJitter();
            RunRuntimeCherryFuse();
            RunSnapshotReplay();
        }
        catch (Exception exception)
        {
            _failures++;
            GD.PrintErr("PLANTRNG58 EXCEPTION " + exception);
        }
        GD.Print($"PLANTRNG58 SUMMARY checks={_checks} pass={_checks - _failures} fail={_failures}");
        GetTree().Quit(_failures == 0 && _checks > 0 ? 0 : 1);
    }

    // ---------------------------------------------------------------- bare shared-RNG order

    private void RunBarePuffSunOrder()
    {
        const uint puffSeed = 0x58A1u;
        var puffHost = new NullActorHost(puffSeed) { IsNight = true };
        var pr = new Mt19937(puffSeed);
        var pRate = 10f + (float)pr.NextFloatRange(5f);
        var pBlink = 400 + pr.NextBelow(400);
        var pLaunch = pr.NextBelow(151);
        var pDx = pr.NextBelow(10) - 5;
        var pDy = pr.NextBelow(6) - 3;
        var puff = ActorSimulation.Spawn(_catalog, _catalog.Get("P_09"), 1, 120f, 300f, 0, 1, true, puffHost);
        Check("bare P_09: PlantInitialize order rate(10..15) -> blink 400+Rand(400) -> shooter launch Rand(151) -> jitter Rand(10)-5 on X then Rand(6)-3 on Y",
            MathF.Abs(puff.PlantInitializeRateFps - pRate) < 0.00001f && puff.PlantBlink is not null && puff.PlantBlink.Countdown == pBlink &&
            puff.AttackCooldown == pLaunch && puff.X == 120f + pDx && puff.Y == 300f + pDy && puffHost.Rng.StateHash() == pr.StateHash(),
            $"rate={F(puff.PlantInitializeRateFps)}/{F(pRate)} blink={puff.PlantBlink?.Countdown}/{pBlink} launch={puff.AttackCooldown}/{pLaunch} xy=({F(puff.X)},{F(puff.Y)}) expected=({120 + pDx},{300 + pDy}) hash={puffHost.Rng.StateHash():X16}/{pr.StateHash():X16}");

        const uint sunSeed = 0x58A2u;
        var sunHost = new NullActorHost(sunSeed) { IsNight = true };
        var sr = new Mt19937(sunSeed);
        var sRate = 10f + (float)sr.NextFloatRange(5f);
        var sBlink = 400 + sr.NextBelow(400);
        var sTimer = sr.NextRange(300, 1251);
        var sDx = sr.NextBelow(10) - 5;
        var sDy = sr.NextBelow(10) - 5;
        var sun = ActorSimulation.Spawn(_catalog, _catalog.Get("P_10"), 1, 120f, 300f, 0, 1, true, sunHost);
        Check("bare P_10: PlantInitialize order rate(10..15) -> blink 400+Rand(400) -> MakesSun first counter RandRangeInt(300,1250) -> jitter Rand(10)-5 on X then Rand(10)-5 on Y",
            MathF.Abs(sun.PlantInitializeRateFps - sRate) < 0.00001f && sun.PlantBlink is not null && sun.PlantBlink.Countdown == sBlink &&
            sun.StateTimer == sTimer && sun.X == 120f + sDx && sun.Y == 300f + sDy && sunHost.Rng.StateHash() == sr.StateHash(),
            $"rate={F(sun.PlantInitializeRateFps)}/{F(sRate)} blink={sun.PlantBlink?.Countdown}/{sBlink} timer={sun.StateTimer}/{sTimer} xy=({F(sun.X)},{F(sun.Y)}) expected=({120 + sDx},{300 + sDy}) hash={sunHost.Rng.StateHash():X16}/{sr.StateHash():X16}");

        // Previews (seed packets) are not in-play Plant objects: no PlantInitialize jitter and no
        // position change. Their pre-existing component OnSpawn counters still behave as before.
        var pvPuffHost = new NullActorHost(0x58A3u) { IsNight = true };
        var pvPr = new Mt19937(0x58A3u); _ = pvPr.NextBelow(151);
        var pvPuff = ActorSimulation.Spawn(_catalog, _catalog.Get("P_09"), 1, 120f, 300f, 0, 1, false, pvPuffHost, isPreview: true);
        var pvSunHost = new NullActorHost(0x58A4u) { IsNight = true };
        var pvSr = new Mt19937(0x58A4u); _ = pvSr.NextRange(300, 1251);
        var pvSun = ActorSimulation.Spawn(_catalog, _catalog.Get("P_10"), 1, 120f, 300f, 0, 1, false, pvSunHost, isPreview: true);
        Check("bare previews P_09/P_10: no PlantInitialize jitter draws, positions stay pinned 120/300",
            pvPuff.X == 120f && pvPuff.Y == 300f && pvPuffHost.Rng.StateHash() == pvPr.StateHash() &&
            pvSun.X == 120f && pvSun.Y == 300f && pvSunHost.Rng.StateHash() == pvSr.StateHash(),
            $"puffXY=({F(pvPuff.X)},{F(pvPuff.Y)}) puffHash={pvPuffHost.Rng.StateHash():X16}/{pvPr.StateHash():X16} sunXY=({F(pvSun.X)},{F(pvSun.Y)}) sunHash={pvSunHost.Rng.StateHash():X16}/{pvSr.StateHash():X16}");
    }

    private void RunBareCherry100Ticks()
    {
        const uint seed = 0x58C1u;
        var host = new NullActorHost(seed) { IsNight = true };
        var reference = new Mt19937(seed);
        var spawnRate = 10f + (float)reference.NextFloatRange(5f);
        var spawnBlink = 400 + reference.NextBelow(400);
        var cherry = ActorSimulation.Spawn(_catalog, _catalog.Get("P_03"), 1, 120f, 300f, 0, 1, true, host);
        var spawnHash = host.Rng.StateHash();
        if (cherry.PlantBlink is null)
        {
            Check("bare P_03: spawn binds PlantBlink", false);
            return;
        }
        var initialBlink = cherry.PlantBlink.Countdown;
        Check("bare P_03: spawn is unchanged (rate 10..15, blink 400+Rand(400)); shake offsets start at 0",
            MathF.Abs(cherry.PlantInitializeRateFps - spawnRate) < 0.00001f && initialBlink == spawnBlink &&
            spawnHash == reference.StateHash() && cherry.PlantShakeOffsetX == 0f && cherry.PlantShakeOffsetY == 0f,
            $"rate={F(cherry.PlantInitializeRateFps)}/{F(spawnRate)} blink={initialBlink}/{spawnBlink} hash={spawnHash:X16}/{reference.StateHash():X16}");

        var independent = new Mt19937(seed);
        _ = 10f + (float)independent.NextFloatRange(5f);
        _ = independent.NextBelow(400);
        for (var i = 0; i < 198; i++) _ = ShakeNext(independent);

        var everyTickOk = true;
        var firstBad = 0;
        var nonZeroTicks = 0;
        float lastX = 0f, lastY = 0f;
        for (var tick = 1; tick <= 99; tick++)
        {
            var before = host.Rng.Clone();
            var expectedX = ShakeNext(before);
            var expectedY = ShakeNext(before);
            host.Advance();
            ActorSimulation.Step(cherry, host);
            lastX = expectedX; lastY = expectedY;
            if (expectedX != 0f || expectedY != 0f) nonZeroTicks++;
            var ok = cherry.PlantShakeOffsetX == expectedX && cherry.PlantShakeOffsetY == expectedY &&
                     cherry.PlantShakeOffsetX is >= -1f and <= 1f && cherry.PlantShakeOffsetY is >= -1f and <= 1f &&
                     host.Rng.StateHash() == before.StateHash() && cherry.PlantBlink.Countdown == initialBlink - tick &&
                     cherry.IsAlive && cherry.StateTimer == 100 - tick && cherry.X == 120f && cherry.Y == 300f;
            if (!ok) { everyTickOk = false; firstBad = tick; break; }
        }
        Check("bare P_03: ticks 1..99 each draw mShakeOffsetX/mShakeOffsetY = RandRangeFloat(-1,1) x2 (198 floats) on shared RNG, before UpdateBlink; logical XY stays 120/300",
            everyTickOk && firstBad == 0 && host.Rng.StateHash() == independent.StateHash() && nonZeroTicks > 50,
            $"firstBad={firstBad} ticks=99 draws=198 hostHash={host.Rng.StateHash():X16} independent198Hash={independent.StateHash():X16} nonZeroTicks={nonZeroTicks} lastShake=({F(lastX)},{F(lastY)})");

        var before100 = host.Rng.Clone();
        var expected100X = ShakeNext(before100);
        var expected100Y = ShakeNext(before100);
        host.Advance();
        ActorSimulation.Step(cherry, host);
        Check("bare P_03 tick 100: UpdateAbilities DoSpecial->Die still falls through to Plant::Animate -> 2 more shared floats; timer=0, removed, XY unchanged",
            cherry.RemoveRequested && cherry.StateTimer == 0 && cherry.PlantShakeOffsetX == expected100X && cherry.PlantShakeOffsetY == expected100Y &&
            host.Rng.StateHash() == before100.StateHash() && cherry.X == 120f && cherry.Y == 300f &&
            host.Cues.Contains("cherrybomb") && host.Cues.Contains("juicy"),
            $"removed={cherry.RemoveRequested} timer={cherry.StateTimer} shake=({F(cherry.PlantShakeOffsetX)},{F(cherry.PlantShakeOffsetY)}) expected=({F(expected100X)},{F(expected100Y)}) hashEqual={host.Rng.StateHash() == before100.StateHash()} cues=[{string.Join(",", host.Cues)}]");

        var deadHash = host.Rng.StateHash();
        var deadX = cherry.PlantShakeOffsetX;
        var deadY = cherry.PlantShakeOffsetY;
        host.Advance();
        ActorSimulation.Step(cherry, host);
        Check("bare P_03 tick 101: dead plant skipped by Board update -> no more shared draws and offsets frozen",
            host.Rng.StateHash() == deadHash && cherry.PlantShakeOffsetX == deadX && cherry.PlantShakeOffsetY == deadY,
            $"hashEqual={host.Rng.StateHash() == deadHash} last=({F(deadX)},{F(deadY)})");
    }

    // ---------------------------------------------------------------- real LevelRuntime plants

    private void RunRuntimePuffJitter()
    {
        const uint seed = 0x58D1u;
        var rig = NewRig("puff", seed, "PUFF_SHROOM");
        var runtime = rig.Runtime;
        Check("runtime P_09: synthetic night level reaches Battle", runtime.Phase == LevelPhase.Battle, $"phase={runtime.Phase} tick={runtime.Tick}");
        var reference = runtime.Rng.Clone();
        var rate = 10f + (float)reference.NextFloatRange(5f);
        var blink = 400 + reference.NextBelow(400);
        var launch = reference.NextBelow(151);
        var dx = reference.NextBelow(10) - 5;
        var dy = reference.NextBelow(6) - 3;
        var baselineX = BoardGeometry.GridToPixelX(1);
        // r60: live plant root Y is original mY = GridToPixelY(row 0) = 80 (no -3 offset).
        var baselineY = BoardGeometry.GridToPixelY(0, 0, rig.Plan.Terrain);
        var planted = runtime.TryPlant(Slot(runtime, "PUFF_SHROOM"), 1, 0);
        var puff = FindPlant(rig, "P_09");
        Check("runtime P_09: real TryPlant creates a visual-bound PlantActor", planted && puff is not null && puff.State.VisualBound);
        if (puff is null) return;
        puff.SetProcess(false);
        Check("runtime P_09: real spawn State.X/Y = baseline + PlantInitialize Rand(10)-5 / Rand(6)-3; Actor node Position uses the same jittered State",
            MathF.Abs(puff.State.X - (baselineX + dx)) < 0.0001f && MathF.Abs(puff.State.Y - (baselineY + dy)) < 0.0001f &&
            puff.Position.X == puff.State.X && puff.Position.Y == puff.State.Y && puff.State.X is >= 115f and <= 124f && puff.State.Y is >= 77f and <= 82f,
            $"baseline=({F(baselineX)},{F(baselineY)}) delta={dx}/{dy} expected=({F(baselineX + dx)},{F(baselineY + dy)}) actual=({F(puff.State.X)},{F(puff.State.Y)}) node=({F(puff.Position.X)},{F(puff.Position.Y)})");
        Check("runtime P_09: jitter is after rate/blink/launch and does not alter them; body anim shows rolled rate",
            MathF.Abs(puff.State.PlantInitializeRateFps - rate) < 0.00001f && MathF.Abs(puff.State.BodyAnimationRateFps - rate) < 0.00001f &&
            puff.State.PlantBlink is not null && puff.State.PlantBlink.Countdown == blink && puff.State.AttackCooldown == launch,
            $"init={F(puff.State.PlantInitializeRateFps)}/{F(rate)} blink={puff.State.PlantBlink?.Countdown}/{blink} launch={puff.State.AttackCooldown}/{launch}");
        puff.SyncVisualFrame();
        Check("runtime P_09: real ReanimPlayer idle body still plays at the rolled 10..15 rate",
            puff.Sprite!.Body?.CurrentAnimation?.Name == "anim_idle" && MathF.Abs(BodyFps(puff) - rate) < 0.001f,
            $"anim={puff.Sprite.Body?.CurrentAnimation?.Name} bodyFps={F(BodyFps(puff))}");
        GD.Print($"PLANTRNG58 INFO puff xy=({F(puff.State.X)},{F(puff.State.Y)}) delta={dx}/{dy} rate={F(puff.State.PlantInitializeRateFps)} hash={runtime.Rng.StateHash():X16}");
    }

    private void RunRuntimeSunJitter()
    {
        const uint seed = 0x58D2u;
        var rig = NewRig("sun", seed, "SUN_SHROOM");
        var runtime = rig.Runtime;
        Check("runtime P_10: synthetic night level reaches Battle", runtime.Phase == LevelPhase.Battle, $"phase={runtime.Phase} tick={runtime.Tick}");
        var reference = runtime.Rng.Clone();
        var rate = 10f + (float)reference.NextFloatRange(5f);
        var blink = 400 + reference.NextBelow(400);
        var timer = reference.NextRange(300, 1251);
        var dx = reference.NextBelow(10) - 5;
        var dy = reference.NextBelow(10) - 5;
        var baselineX = BoardGeometry.GridToPixelX(1);
        // r60: live plant root Y is original mY = GridToPixelY(row 0) = 80 (no -3 offset).
        var baselineY = BoardGeometry.GridToPixelY(0, 0, rig.Plan.Terrain);
        var planted = runtime.TryPlant(Slot(runtime, "SUN_SHROOM"), 1, 0);
        var sun = FindPlant(rig, "P_10");
        Check("runtime P_10: real TryPlant creates a visual-bound PlantActor", planted && sun is not null && sun.State.VisualBound);
        if (sun is null) return;
        sun.SetProcess(false);
        Check("runtime P_10: real spawn State.X/Y = baseline + PlantInitialize Rand(10)-5 / Rand(10)-5; Actor node Position uses the same jittered State",
            MathF.Abs(sun.State.X - (baselineX + dx)) < 0.0001f && MathF.Abs(sun.State.Y - (baselineY + dy)) < 0.0001f &&
            sun.Position.X == sun.State.X && sun.Position.Y == sun.State.Y && sun.State.X is >= 115f and <= 124f && sun.State.Y is >= 75f and <= 84f,
            $"baseline=({F(baselineX)},{F(baselineY)}) delta={dx}/{dy} expected=({F(baselineX + dx)},{F(baselineY + dy)}) actual=({F(sun.State.X)},{F(sun.State.Y)}) node=({F(sun.Position.X)},{F(sun.Position.Y)})");
        Check("runtime P_10: jitter is after rate/blink/first-sun counter and does not alter them",
            MathF.Abs(sun.State.PlantInitializeRateFps - rate) < 0.00001f && MathF.Abs(sun.State.BodyAnimationRateFps - rate) < 0.00001f &&
            sun.State.StateAnimationRateState == 0 && MathF.Abs(sun.State.StateAnimationRateFps - rate) < 0.00001f &&
            sun.State.PlantBlink is not null && sun.State.PlantBlink.Countdown == blink && sun.State.StateTimer == timer,
            $"init={F(sun.State.PlantInitializeRateFps)}/{F(rate)} blink={sun.State.PlantBlink?.Countdown}/{blink} timer={sun.State.StateTimer}/{timer}");
        sun.SyncVisualFrame();
        Check("runtime P_10: real ReanimPlayer idle body still plays at the rolled 10..15 rate",
            sun.Sprite!.Body?.CurrentAnimation?.Name == "anim_idle" && MathF.Abs(BodyFps(sun) - rate) < 0.001f,
            $"anim={sun.Sprite.Body?.CurrentAnimation?.Name} bodyFps={F(BodyFps(sun))}");
        GD.Print($"PLANTRNG58 INFO sun xy=({F(sun.State.X)},{F(sun.State.Y)}) delta={dx}/{dy} rate={F(sun.State.PlantInitializeRateFps)} hash={runtime.Rng.StateHash():X16}");
    }

    private void RunRuntimeCherryFuse()
    {
        const uint seed = 0x58D3u;
        var rig = NewRig("cherry", seed, "CHERRY_BOMB");
        var runtime = rig.Runtime;
        var planted = runtime.TryPlant(Slot(runtime, "CHERRY_BOMB"), 1, 0);
        var cherry = FindPlant(rig, "P_03");
        Check("runtime P_03: real TryPlant creates a visual-bound PlantActor on anim_explode", planted && cherry is not null && cherry.State.VisualBound && cherry.Sprite!.Body?.CurrentAnimation?.Name == "anim_explode");
        if (cherry is null) return;
        cherry.SetProcess(false);
        var spawnX = cherry.State.X;
        var spawnY = cherry.State.Y;
        var body = cherry.Sprite!.Body!;
        var spriteRootPosition = cherry.Sprite.Position;
        var shadow = cherry.Sprite.GetNodeOrNull<ActorShadow>("Shadow");
        var shadowPosition = shadow?.Position ?? Vector2.Zero;
        var shadowScale = shadow?.ShadowScale ?? Vector2.Zero;
        var initialBlink = cherry.State.PlantBlink?.Countdown ?? -1;
        Check("runtime P_03: spawn shake offsets are zero; logical X/Y = TryPlant grid baseline (120,80)",
            cherry.State.PlantShakeOffsetX == 0f && cherry.State.PlantShakeOffsetY == 0f && spawnX == 120f && spawnY == 80f && body.Position == Vector2.Zero,
            $"xy=({F(spawnX)},{F(spawnY)}) shake=({F(cherry.State.PlantShakeOffsetX)},{F(cherry.State.PlantShakeOffsetY)}) bodyPos=({F(body.Position.X)},{F(body.Position.Y)})");

        var everyTickOk = true;
        var firstBad = 0;
        var visualOk = true;
        var shadowOk = true;
        var logicalOk = true;
        var nonZeroTicks = 0;
        for (var tick = 1; tick <= 99; tick++)
        {
            var before = runtime.Rng.Clone();
            var expectedX = ShakeNext(before);
            var expectedY = ShakeNext(before);
            runtime.Step();
            var st = cherry.State;
            if (expectedX != 0f || expectedY != 0f) nonZeroTicks++;
            if (st.PlantShakeOffsetX != expectedX || st.PlantShakeOffsetY != expectedY ||
                runtime.Rng.StateHash() != before.StateHash() || st.StateTimer != 100 - tick || !st.IsAlive ||
                st.PlantBlink is null || st.PlantBlink.Countdown != initialBlink - tick)
            {
                everyTickOk = false; firstBad = tick; break;
            }
            if (body.Position != new Vector2(expectedX, expectedY)) visualOk = false;
            if (shadow is not null && (shadow.Position != shadowPosition || shadow.ShadowScale != shadowScale)) shadowOk = false;
            if (cherry.Sprite.Position != spriteRootPosition || st.X != spawnX || st.Y != spawnY) logicalOk = false;
        }
        Check("runtime P_03: real runtime ticks 1..99 each consume exactly 2 shared RandRangeFloat(-1,1) draws in Plant::Animate and match the stored/visual offsets",
            everyTickOk && firstBad == 0 && nonZeroTicks > 50,
            $"firstBad={firstBad} ticks=99 draws=198 nonZeroTicks={nonZeroTicks} lastShake=({F(cherry.State.PlantShakeOffsetX)},{F(cherry.State.PlantShakeOffsetY)}) timer={cherry.State.StateTimer} hash={runtime.Rng.StateHash():X16}");
        Check("runtime P_03: presentation copies stored mShakeOffsetX/Y onto the real ReanimPlayer Body only (Sprite root, shadow, logical State.X/Y stay fixed)",
            visualOk && shadowOk && logicalOk && body.Position != Vector2.Zero,
            $"bodyPos=({F(body.Position.X)},{F(body.Position.Y)}) stored=({F(cherry.State.PlantShakeOffsetX)},{F(cherry.State.PlantShakeOffsetY)}) spriteRoot=({F(cherry.Sprite.Position.X)},{F(cherry.Sprite.Position.Y)}) shadowPos=({F(shadow?.Position.X ?? 0)},{F(shadow?.Position.Y ?? 0)}) logicalXY=({F(cherry.State.X)},{F(cherry.State.Y)})");

        var prevX = cherry.State.PlantShakeOffsetX;
        var prevY = cherry.State.PlantShakeOffsetY;
        runtime.Step(); // tick 100: detonation cues/explosion then Animate shake draws; bridge removes actor
        Check("runtime P_03: real runtime tick 100 detonates and removes the plant; final Animate offsets remain in [−1,1]",
            cherry.State.RemoveRequested && cherry.State.StateTimer == 0 && cherry.State.PlantShakeOffsetX is >= -1f and <= 1f && cherry.State.PlantShakeOffsetY is >= -1f and <= 1f,
            $"removed={cherry.State.RemoveRequested} timer={cherry.State.StateTimer} shake=({F(cherry.State.PlantShakeOffsetX)},{F(cherry.State.PlantShakeOffsetY)}) prev=({F(prevX)},{F(prevY)})");
        var deadHash = runtime.Rng.StateHash();
        var deadX = cherry.State.PlantShakeOffsetX;
        var deadY = cherry.State.PlantShakeOffsetY;
        runtime.Step(); // tick 101: no further draws
        Check("runtime P_03: tick 101 after removal performs no shared RNG draw and leaves shake offsets frozen",
            runtime.Rng.StateHash() == deadHash && cherry.State.PlantShakeOffsetX == deadX && cherry.State.PlantShakeOffsetY == deadY, "hashEqual=" + (runtime.Rng.StateHash() == deadHash));
    }

    // ---------------------------------------------------------------- snapshot replay with alive jittered plants

    private static string Bits(float value) => BitConverter.SingleToInt32Bits(value).ToString("X8", CultureInfo.InvariantCulture);

    private static string PlantDigest(PlantActor p)
    {
        var s = p.State;
        var bp = p.Sprite?.Body?.Position ?? new Vector2(float.NaN, float.NaN);
        return $"{s.ActorId.Value}|x={Bits(s.X)}|y={Bits(s.Y)}|sx={Bits(s.PlantShakeOffsetX)}|sy={Bits(s.PlantShakeOffsetY)}|init={Bits(s.PlantInitializeRateFps)}|body={Bits(s.BodyAnimationRateFps)}|stateRate={Bits(s.StateAnimationRateFps)}|state={s.StateAnimationRateState}|blink={(s.PlantBlink is null ? -1 : s.PlantBlink.Countdown)}|timer={s.StateTimer}|bp={Bits(bp.X)}/{Bits(bp.Y)}";
    }

    private static string PlantsDigest(Rig rig)
    {
        var rows = new List<string>();
        foreach (var p in rig.Layer.GetChildren().OfType<PlantActor>())
        {
            if (!p.State.IsPlant || !p.State.IsAlive) continue;
            rows.Add(PlantDigest(p));
        }
        rows.Sort(StringComparer.Ordinal);
        return string.Join(";", rows);
    }

    private void RunSnapshotReplay()
    {
        const uint seed = 0x58D4u;
        var cards = new[] { "SUN_SHROOM", "PUFF_SHROOM", "CHERRY_BOMB" };
        var rig = NewRig("replay", seed, cards);
        var runtime = rig.Runtime;
        var planted = new List<bool>
        {
            runtime.TryPlant(Slot(runtime, "SUN_SHROOM"), 0, 0),
            runtime.TryPlant(Slot(runtime, "PUFF_SHROOM"), 1, 0),
            runtime.TryPlant(Slot(runtime, "CHERRY_BOMB"), 2, 0),
        };
        Check("replay: Sun-shroom, Puff-shroom, CherryBomb all planted through real TryPlant", planted.All(x => x), string.Join(",", planted));
        if (!planted.All(x => x)) return;
        var sun = FindPlant(rig, "P_10");
        var puff = FindPlant(rig, "P_09");
        var cherry = FindPlant(rig, "P_03");
        if (sun is null || puff is null || cherry is null)
        {
            Check("replay: all three PlantActors alive", false);
            return;
        }
        for (var i = 0; i < 30; i++) runtime.Step();
        sun = FindPlant(rig, "P_10"); puff = FindPlant(rig, "P_09"); cherry = FindPlant(rig, "P_03");
        Check("replay: after 30 ticks all three jittered plants are alive and CherryBomb is mid-fuse",
            sun is not null && puff is not null && cherry is not null && cherry.State.StateTimer == 70 && cherry.State.PlantShakeOffsetX is >= -1f and <= 1f,
            $"sun={(sun is null ? "null" : F(sun.State.X) + "/" + F(sun.State.Y))} puff={(puff is null ? "null" : F(puff.State.X) + "/" + F(puff.State.Y))} cherryShake={(cherry is null ? "null" : F(cherry.State.PlantShakeOffsetX) + "/" + F(cherry.State.PlantShakeOffsetY))} timer={cherry?.State.StateTimer}");
        if (sun is null || puff is null || cherry is null) return;
        sun.SetProcess(false); puff.SetProcess(false); cherry.SetProcess(false);
        sun.SyncVisualFrame(); puff.SyncVisualFrame(); cherry.SyncVisualFrame();
        var liveDigest = PlantsDigest(rig);
        var liveHash = runtime.Rng.StateHash();
        GD.Print($"PLANTRNG58 INFO live snapshot tick={runtime.Tick} hash={liveHash:X16} sunXY=({F(sun.State.X)},{F(sun.State.Y)}) puffXY=({F(puff.State.X)},{F(puff.State.Y)}) cherryShake=({F(cherry.State.PlantShakeOffsetX)},{F(cherry.State.PlantShakeOffsetY)}) bodyPos=({F(cherry.Sprite!.Body!.Position.X)},{F(cherry.Sprite.Body.Position.Y)}) digest={liveDigest}");

        var okCapture = runtime.TryCaptureMidlevelSnapshot(out var snapshot, out var captureError);
        Check("replay: live mid-level snapshot captured at tick " + runtime.Tick, okCapture, captureError);
        if (!okCapture) return;
        var json = LevelRuntime.SerializeMidlevelSnapshot(snapshot);
        Check("replay: snapshot JSON round-trips through TryParseMidlevelSnapshot", LevelRuntime.TryParseMidlevelSnapshot(json, out var parsed, out var parseError), parseError);
        if (parsed is null) return;
        var layer2 = new Node2D { Name = "R58Layer_replay2" };
        AddChild(layer2);
        var bridge2 = new ActorSceneBridge(_assets);
        var runtime2 = new LevelRuntime(_data, rig.Definition, rig.Plan, _assets, new LevelAudioBridge(this), bridge2, layer2,
            seed: seed, playerName: "PlantRngR58Probe", deferStartupAudio: true,
            chooserProfile: new SeedChooserProfile { Level = 8, Unlocks = cards },
            chooserPolicy: SeedChooserPolicyKind.UnlockCount);
        var rig2 = new Rig { Runtime = runtime2, Bridge = bridge2, Layer = layer2, Definition = rig.Definition, Plan = rig.Plan };
        var okReplay = runtime2.ReplayMidlevelSnapshot(parsed, out var replayError);
        Check("replay: fresh runtime replays the snapshot to the same tick", okReplay && runtime2.Tick == runtime.Tick, "err=" + replayError + " tick=" + runtime2.Tick + "/" + runtime.Tick);
        if (!okReplay) return;
        var replayHash = runtime2.Rng.StateHash();
        var replayDigest = PlantsDigest(rig2);
        Check("replay: shared board RNG hash, jittered positions, shake offsets, Body draw offsets and rate/blink fields equal live",
            replayHash == liveHash && replayDigest == liveDigest,
            $"hash={replayHash:X16}/{liveHash:X16} plantsEqual={replayDigest == liveDigest}" + (replayDigest == liveDigest ? string.Empty : " replay=" + replayDigest + " live=" + liveDigest));

        var continuedOk = true;
        var firstDiff = 0;
        for (var i = 1; i <= 20; i++)
        {
            runtime.Step();
            runtime2.Step();
            if (runtime.Rng.StateHash() != runtime2.Rng.StateHash() || PlantsDigest(rig) != PlantsDigest(rig2))
            {
                continuedOk = false; firstDiff = i; break;
            }
        }
        var finalDigest = PlantsDigest(rig);
        Check("replay: 20 further ticks (CherryBomb still alive, every tick has 2 shake floats) keep RNG hash and all plant state identical live vs replay",
            continuedOk && firstDiff == 0 && runtime.Rng.StateHash() == runtime2.Rng.StateHash(),
            $"diffAt={firstDiff} tick={runtime.Tick}/{runtime2.Tick} hash={runtime.Rng.StateHash():X16}/{runtime2.Rng.StateHash():X16}");
        GD.Print($"PLANTRNG58 INFO replay final tick={runtime.Tick} hash={runtime.Rng.StateHash():X16} digest={finalDigest}");
    }
}
