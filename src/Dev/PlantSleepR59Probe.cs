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
/// r59 / R57-A04 real-runtime probe: day Planting of nocturnal plants calls Plant::SetSleeping(true)
/// in PlantInitialize (GOTY Plant.cpp:187-188,533-603; local EN FUN_0045e860).
///  - shared board RNG order: body rate 10..15, blink 400+Rand(400), sleep REANIM_SLEEPING rate
///    RandRangeFloat(6,8), start RandRangeFloat(0,0.9), component launch/first-sun counter,
///    then switch-tail rate/blink overrides and Puff/Sun jitter;
///  - real LevelRuntime + ActorSceneBridge + PlantActor/ReanimPlayer: body anim_sleep at the
///    rolled rate, Zzz REANIM_SLEEPING Z player visible with the rolled 6..8 fps rate and
///    0..0.9 start frame, at the SetSleeping origin (before jitter) with ZIndex+2;
///  - night boards keep the old draw sequence, awake body anim_idle and no Zzz player;
///  - explicit SetSleeping(false)/WakeUp restores anim_idle with no wake roll above 2 fps;
///    re-sleeping consumes two shared floats; real shovel removes a sleeping plant without
///    waking it; day mid-level snapshot replay keeps RNG hash, fields and Zzz cursor.
/// Run: Godot --headless --path . res://src/Dev/PlantSleepR59Probe.tscn
/// </summary>
public partial class PlantSleepR59Probe : Node2D
{
    private int _checks;
    private int _failures;
    private GameData _data = null!;
    private LevelAssets _assets = null!;
    private ActorCatalog _catalog = null!;

    private static readonly (string Id, string Card)[] ImplementedNocturnal =
    {
        ("P_09", "PUFF_SHROOM"), ("P_10", "SUN_SHROOM"), ("P_11", "FUME_SHROOM"),
        ("P_13", "HYPNO_SHROOM"), ("P_14", "SCAREDY_SHROOM"), ("P_15", "ICE_SHROOM"),
        ("P_16", "DOOM_SHROOM"),
    };

    private void Check(string name, bool ok, string detail = "")
    {
        _checks++;
        if (!ok) _failures++;
        var line = "PLANTSLEEP59 " + (ok ? "PASS " : "FAIL ") + name + (detail.Length > 0 ? " | " + detail : "");
        GD.Print(line);
        if (!ok) GD.PrintErr(line);
    }

    private static string F(float value) => value.ToString("0.########", CultureInfo.InvariantCulture);
    private static string Bits(float value) => BitConverter.SingleToInt32Bits(value).ToString("X8", CultureInfo.InvariantCulture);
    private static float BodyFps(PlantActor actor)
    {
        var body = actor.Sprite?.Body;
        return body?.Definition is null ? -1f : body.Speed * body.Definition.Fps;
    }
    private static float ZzzFps(ReanimPlayer? player) =>
        player?.Definition is null ? -1f : player.Speed * player.Definition.Fps;

    private sealed class Expected
    {
        public float InitialRate;
        public float FinalRate;
        public float SleepRate;
        public float SleepStart;
        public int Blink = -1;
        public int OnSpawn = -1;
        public float Dx;
        public float Dy;
    }

    private static int DrawDelay(int minTicks, int jitterTicks, Mt19937 rng) =>
        jitterTicks > 0 ? Math.Max(0, minTicks) + rng.NextBelow(jitterTicks) : Math.Max(0, minTicks);

    private static int ExpectedOnSpawnRoll(ActorDefinition definition, Mt19937 rng)
    {
        // Only the sleepers' drawing components are represented here: shooter/rowArea launch
        // counter (P_09/P_11/P_14) or SunProducer first timer (P_10); all other components silent.
        var value = -1;
        foreach (var component in definition.Components)
        {
            if (component.Type is "shooter" or "rowAreaAttack")
                value = rng.NextBelow(Math.Max(1, component.GetInt("launchRate", definition.AttackInterval)) + 1);
            else if (component.Type == "sunProducer")
            {
                var min = Math.Max(1, component.GetInt("initialMinTicks", 300));
                var max = Math.Max(min, component.GetInt("initialMaxTicks", 2500));
                value = rng.NextRange(min, max + 1);
            }
        }
        return value;
    }

    private Expected Oracle(ActorDefinition definition, Mt19937 reference, bool day)
    {
        var e = new Expected();
        var hasBody = definition.Reanim is { Body.Length: > 0 };
        if (hasBody && definition.BodyRate is { } rate)
        {
            var min = MathF.Max(0f, rate.InitialMinFps);
            var max = MathF.Max(min, rate.InitialMaxFps);
            e.InitialRate = min + (float)reference.NextFloatRange(max - min);
            e.FinalRate = e.InitialRate;
        }
        if (hasBody && definition.Blink is { } blink)
            e.Blink = DrawDelay(blink.InitialDelayMinTicks, blink.InitialDelayJitterTicks, reference);
        // r59: the two SetSleeping(true) floats sit immediately after the generic blink draw.
        if (day && definition.Nocturnal && definition.PlantSleep is { } sleep)
        {
            var rMin = MathF.Max(0f, sleep.ReanimRateMinFps);
            var rMax = MathF.Max(rMin, sleep.ReanimRateMaxFps);
            var tMin = sleep.ReanimStartTimeMin;
            var tMax = MathF.Max(tMin, sleep.ReanimStartTimeMax);
            e.SleepRate = rMin + (float)reference.NextFloatRange(rMax - rMin);
            e.SleepStart = tMin + (float)reference.NextFloatRange(tMax - tMin);
        }
        e.OnSpawn = ExpectedOnSpawnRoll(definition, reference);
        if (hasBody && definition.BodyRate is { } bodyRate)
        {
            if (bodyRate.OverrideMinFps is { } overrideMin && bodyRate.OverrideMaxFps is { } overrideMax)
                e.FinalRate = overrideMin + (float)reference.NextFloatRange(Math.Max(0f, overrideMax - overrideMin));
            else if (bodyRate.FixedFps > 0f)
                e.FinalRate = bodyRate.FixedFps;
        }
        if (hasBody && definition.Blink is { } blinkOverride &&
            (blinkOverride.InitialOverrideJitterTicks > 0 || blinkOverride.InitialOverrideMinTicks > 0))
            e.Blink = DrawDelay(blinkOverride.InitialOverrideMinTicks, blinkOverride.InitialOverrideJitterTicks, reference);
        if (definition.PlantInitializeJitter is { } jitter)
        {
            if (jitter.XRandomRange > 0) e.Dx = jitter.XOffset + reference.NextBelow(jitter.XRandomRange);
            if (jitter.YRandomRange > 0) e.Dy = jitter.YOffset + reference.NextBelow(jitter.YRandomRange);
        }
        return e;
    }

    private static LevelDefinition SyntheticLevel(string id, string terrainKind, params string[] seeds) => new()
    {
        SchemaVersion = LevelDefinition.CurrentSchemaVersion, Index = 1, Id = id, Area = 1, Sub = 1, Type = "adventure",
        Terrain = new LevelTerrainDefinition { Kind = terrainKind, Rows = 1, PlayableRows = new List<int> { 0 } },
        StartingSun = 5000,
        SeedBank = new LevelSeedBankDefinition { Mode = "locked", Capacity = seeds.Length, Seeds = seeds.ToList() },
        AllowedZombies = new List<string> { "ZOMBIE" },
        Waves = new LevelWavesDefinition { Mode = "script", Count = 1, FirstCountdown = 50000, Script = new List<LevelScriptWaveDefinition>
            { new() { Countdown = 50000, Flag = false, HugeWave = false, Zombies = new List<string> { "ZOMBIE" } } } },
        Presentation = new LevelPresentationDefinition { ShowShovel = terrainKind == "day", ShovelAccess = "always" },
    };

    private sealed class Rig
    {
        public required LevelRuntime Runtime { get; init; }
        public required ActorSceneBridge Bridge { get; init; }
        public required Node2D Layer { get; init; }
        public required LevelDefinition Definition { get; init; }
        public required LevelPlan Plan { get; init; }
    }

    private Rig NewRig(string tag, string terrainKind, uint seed, params string[] cards)
    {
        var definition = SyntheticLevel("r59-sleep-" + tag, terrainKind, cards);
        var plan = LevelInterpreter.Interpret(definition, _data);
        var layer = new Node2D { Name = "R59Layer_" + tag };
        AddChild(layer);
        var bridge = new ActorSceneBridge(_assets);
        var runtime = new LevelRuntime(_data, definition, plan, _assets, new LevelAudioBridge(this), bridge, layer,
            seed: seed, playerName: "PlantSleepR59Probe", deferStartupAudio: true,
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

    public override void _Ready()
    {
        try
        {
            _data = GameDataLoader.LoadEmbedded();
            _assets = new LevelAssets();
            _catalog = ActorCatalog.LoadEmbedded();
            RunAssets();
            RunBareDayOrder();
            RunRuntimeAllImplemented();
            RunRuntimeNightPreservesOrder();
            RunRuntimeWakeResleepShovel();
            RunRuntimeWakeStateAnimationPlants();
            RunDaySnapshotReplay();
        }
        catch (Exception exception)
        {
            _failures++;
            GD.PrintErr("PLANTSLEEP59 EXCEPTION " + exception);
        }
        GD.Print($"PLANTSLEEP59 SUMMARY checks={_checks} pass={_checks - _failures} fail={_failures}");
        GetTree().Quit(_failures == 0 && _checks > 0 ? 0 : 1);
    }

    private void RunAssets()
    {
        ReanimDefinition? z = null;
        try { z = _assets.ReanimLibrary?.LoadDefinition("Z"); } catch (Exception exception) { GD.PrintErr(exception.Message); }
        var texture = z?.GetTexture("IMAGE_REANIM_Z");
        Check("assets: REANIM_SLEEPING Z.reanim JSON + Z.png reachable in the real startup_slice reanim library",
            z is not null && z.TimelineFrames == 17 && z.Tracks.Count == 3 && z.Fps == 12f &&
            z.FindAnimation("anim_all") is not null && z.MissingImageSymbols.Count == 0 && texture is not null,
            z is null ? "missing Z" : $"name={z.Name} fps={F(z.Fps)} frames={z.TimelineFrames} tracks={z.Tracks.Count} anims=[{string.Join(",", z.Animations.Select(a => a.Name))}] missing={z.MissingImageSymbols.Count} tex={texture?.Texture?.GetWidth()}x{texture?.Texture?.GetHeight()}");
    }

    private void RunBareDayOrder()
    {
        // Three distinct shapes: Puff = shooter + switch jitter after sleep; Sun = MakesSun first
        // counter + switch jitter after sleep; Fume = special sleep offset and launch counter.
        var cases = new (string Card, string Id, uint Seed)[][]
        {
            new[] { ("PUFF_SHROOM", "P_09", 0x59E001u) },
            new[] { ("SUN_SHROOM", "P_10", 0x59E002u) },
            new[] { ("FUME_SHROOM", "P_11", 0x59E003u) },
            new[] { ("SCAREDY_SHROOM", "P_14", 0x59E004u) },
        };
        foreach (var one in cases)
        {
            var (_, id, seed) = one[0];
            var definition = _catalog.Get(id);
            var host = new NullActorHost(seed) { IsNight = false };
            var reference = new Mt19937(seed);
            var expected = Oracle(definition, reference, day: true);
            var sleep = definition.PlantSleep!;
            host.Advance();
            var plant = ActorSimulation.Spawn(_catalog, definition, 1, 200f, 277f, 2, 2, true, host);
            var ok = plant.Sleeping &&
                     MathF.Abs(plant.PlantInitializeRateFps - expected.InitialRate) < 0.00001f &&
                     MathF.Abs(plant.BodyAnimationRateFps - expected.FinalRate) < 0.00001f &&
                     plant.PlantBlink?.Countdown == expected.Blink &&
                     MathF.Abs(plant.SleepAnimationRateFps - expected.SleepRate) < 0.00001f &&
                     MathF.Abs(plant.SleepAnimationStartTime - expected.SleepStart) < 0.00001f &&
                     plant.SleepReanimX == 200f + sleep.ReanimOffsetX && plant.SleepReanimY == 277f + sleep.ReanimOffsetY &&
                     plant.X == 200f + expected.Dx && plant.Y == 277f + expected.Dy &&
                     host.Rng.StateHash() == reference.StateHash();
            var componentOk = expected.OnSpawn < 0 ||
                (definition.FindComponent("sunProducer") is not null ? plant.StateTimer == expected.OnSpawn : plant.AttackCooldown == expected.OnSpawn);
            Check($"bare day {id}: rate -> blink -> sleepRate(6..8) -> sleepStart(0..0.9) -> component counter -> jitter; Sleeping=true, body keeps rolled rate",
                ok && componentOk,
                $"init={F(plant.PlantInitializeRateFps)}/{F(expected.InitialRate)} blink={plant.PlantBlink?.Countdown}/{expected.Blink} sleepRate={F(plant.SleepAnimationRateFps)}/{F(expected.SleepRate)} start={F(plant.SleepAnimationStartTime)}/{F(expected.SleepStart)} xy=({F(plant.X)},{F(plant.Y)}) exp=({F(200 + expected.Dx)},{F(277 + expected.Dy)}) zzz=({F(plant.SleepReanimX)},{F(plant.SleepReanimY)}) expZ=({F(200 + sleep.ReanimOffsetX)},{F(277 + sleep.ReanimOffsetY)}) counter={expected.OnSpawn}/{plant.AttackCooldown}/{plant.StateTimer} hash={host.Rng.StateHash():X16}/{reference.StateHash():X16}");
        }
    }

    private void RunRuntimeAllImplemented()
    {
        for (var index = 0; index < ImplementedNocturnal.Length; index++)
        {
            var (id, card) = ImplementedNocturnal[index];
            var seed = 0x59D001u + (uint)index * 0x37u;
            var rig = NewRig("day-" + id, "day", seed, card);
            var runtime = rig.Runtime;
            var definition = _catalog.Get(id);
            var sleep = definition.PlantSleep!;
            var reference = runtime.Rng.Clone();
            var expected = Oracle(definition, reference, day: true);
            var baseX = BoardGeometry.GridToPixelX(1);
            // r60: live plant root Y is original mY = GridToPixelY(row 0) = 80; Zzz world = root + (50,40).
            var baseY = BoardGeometry.GridToPixelY(0, 0, rig.Plan.Terrain);
            var planted = runtime.TryPlant(Slot(runtime, card), 1, 0);
            var plant = FindPlant(rig, id);
            if (!planted || plant is null || plant is not { State.VisualBound: true })
            {
                Check($"runtime day {id}: real TryPlant binds a visual PlantActor", planted && plant is not null && plant.State.VisualBound,
                    $"planted={planted} plant={(plant is null ? "null" : plant.State.ActorId.Value)} bound={plant?.State.VisualBound}");
                continue;
            }
            plant.SetProcess(false);
            plant.SyncVisualFrame();
            var st = plant.State;
            var zzz = plant.SleepReanimation;
            var expectedZzzX = baseX + sleep.ReanimOffsetX;
            var expectedZzzY = baseY + sleep.ReanimOffsetY;
            var expectedCounterOk = expected.OnSpawn < 0 ||
                (definition.FindComponent("sunProducer") is not null ? st.StateTimer == expected.OnSpawn : st.AttackCooldown == expected.OnSpawn);
            Check($"runtime day {id}: real TryPlant State is asleep with shared-RNG fields, pre-jitter Zzz origin and original counter",
                st.Sleeping && MathF.Abs(st.PlantInitializeRateFps - expected.InitialRate) < 0.00001f &&
                MathF.Abs(st.BodyAnimationRateFps - expected.FinalRate) < 0.00001f && st.PlantBlink?.Countdown == expected.Blink &&
                MathF.Abs(st.SleepAnimationRateFps - expected.SleepRate) < 0.00001f &&
                MathF.Abs(st.SleepAnimationStartTime - expected.SleepStart) < 0.00001f &&
                MathF.Abs(st.SleepReanimX - expectedZzzX) < 0.001f && MathF.Abs(st.SleepReanimY - expectedZzzY) < 0.001f &&
                MathF.Abs(st.X - (baseX + expected.Dx)) < 0.001f && MathF.Abs(st.Y - (baseY + expected.Dy)) < 0.001f && expectedCounterOk,
                $"sleep={st.Sleeping} init={F(st.PlantInitializeRateFps)}/{F(expected.InitialRate)} body={F(st.BodyAnimationRateFps)}/{F(expected.FinalRate)} blink={st.PlantBlink?.Countdown}/{expected.Blink} sleepRate={F(st.SleepAnimationRateFps)}/{F(expected.SleepRate)} start={F(st.SleepAnimationStartTime)}/{F(expected.SleepStart)} xy=({F(st.X)},{F(st.Y)}) exp=({F(baseX + expected.Dx)},{F(baseY + expected.Dy)}) zzz=({F(st.SleepReanimX)},{F(st.SleepReanimY)}) expZ=({F(expectedZzzX)},{F(expectedZzzY)}) counter={st.StateTimer}/{st.AttackCooldown} exp={expected.OnSpawn}");

            Check($"runtime day {id}: real PlantActor body plays anim_sleep at the rolled PlantInitialize rate (not definition fps 12)",
                plant.IsSleepingBody && plant.Sprite?.Body?.CurrentAnimation?.Name == "anim_sleep" &&
                MathF.Abs(BodyFps(plant) - expected.FinalRate) < 0.001f,
                $"sleepingBody={plant.IsSleepingBody} anim={plant.Sprite?.Body?.CurrentAnimation?.Name} bodyFps={F(BodyFps(plant))} expected={F(expected.FinalRate)}");

            // r60-layers: original AddReanimation(..., mRenderOrder+2) stays inside the plant layer;
            // the Godot player is relative ZIndex 0 (not the raw data offset 2, which crossed zombies).
            Check($"runtime day {id}: real Zzz REANIM_SLEEPING Z player exists, anim_all@rolled 6..8 fps, starts at rolled mAnimTime, relative Z 0 (plant layer) at SetSleeping origin",
                zzz is not null && zzz.IsInsideTree() && zzz.Definition?.Name == "Z" && zzz.CurrentAnimation?.Name == "anim_all" &&
                zzz.ZIndex == 0 && zzz.ZAsRelative && MathF.Abs(zzz.Position.X - (expectedZzzX - st.X)) < 0.001f &&
                MathF.Abs(zzz.Position.Y - (expectedZzzY - st.Y)) < 0.001f &&
                MathF.Abs(ZzzFps(zzz) - expected.SleepRate) < 0.001f && !zzz.AutoAdvance &&
                MathF.Abs(zzz.Cursor - Mathf.Clamp(expected.SleepStart, 0f, 0.999999f) * 16f) < 0.002f,
                zzz is null ? "SleepReanimation=null" : $"def={zzz.Definition?.Name} anim={zzz.CurrentAnimation?.Name} fps={F(ZzzFps(zzz))}/{F(expected.SleepRate)} cursor={F(zzz.Cursor)} exp={F(expected.SleepStart * 16f)} pos=({F(zzz.Position.X)},{F(zzz.Position.Y)}) expRel=({F(expectedZzzX - st.X)},{F(expectedZzzY - st.Y)}) z={zzz.ZIndex}");

            if (zzz is null) continue;
            var cursorBefore = zzz.Cursor;
            var frameBefore = zzz.CurrentGlobalFrame;
            var cooldownBefore = st.AttackCooldown;
            var timerBefore = st.StateTimer;
            var stateBefore = st.State;
            var alive = true;
            for (var tick = 0; tick < 5; tick++)
            {
                runtime.Step();
                alive &= st.IsAlive;
            }
            var frames = 17f;
            var span = frames - 1f;
            var startCursor = Mathf.Clamp(expected.SleepStart, 0f, 0.999999f) * 16f;
            var step = expected.SleepRate * 0.01f * (span / frames);
            var expectedCursor = (startCursor + 5f * step) % span;
            var cursorNow = zzz.Cursor;
            Check($"runtime day {id}: 5 real runtime ticks freeze timers/blink/state, keep anim_sleep and advance the Zzz cursor once per tick",
                alive && st.Sleeping && zzz.CurrentAnimation?.Name == "anim_all" &&
                MathF.Abs(zzz.Cursor - expectedCursor) < 0.02f &&
                MathF.Abs(st.SleepAnimationRateFps - expected.SleepRate) < 0.00001f &&
                st.AttackCooldown == cooldownBefore && st.StateTimer == timerBefore && st.State == stateBefore &&
                plant.Sprite?.Body?.CurrentAnimation?.Name == "anim_sleep" && zzz.CurrentGlobalFrame >= 0,
                $"alive={alive} cursor={F(cursorBefore)}->{F(cursorNow)} expected={F(expectedCursor)} frame={frameBefore}->{zzz.CurrentGlobalFrame} cooldown={st.AttackCooldown}/{cooldownBefore} timer={st.StateTimer}/{timerBefore} state={st.State}/{stateBefore}");
            GD.Print($"PLANTSLEEP59 INFO runtime day {id} seed=0x{seed:X} initRate={F(st.PlantInitializeRateFps)} bodyFps={F(BodyFps(plant))} sleepRate={F(st.SleepAnimationRateFps)} start={F(st.SleepAnimationStartTime)} stateXY=({F(st.X)},{F(st.Y)}) zzzRel=({F(expectedZzzX - st.X)},{F(expectedZzzY - st.Y)}) zzzWorld=({F(expectedZzzX)},{F(expectedZzzY)})");
        }
    }

    private void RunRuntimeNightPreservesOrder()
    {
        for (var index = 0; index < ImplementedNocturnal.Length; index++)
        {
            var (id, card) = ImplementedNocturnal[index];
            var seed = 0x59D101u + (uint)index * 0x37u;
            var rig = NewRig("night-" + id, "night", seed, card);
            var runtime = rig.Runtime;
            var definition = _catalog.Get(id);
            var reference = runtime.Rng.Clone();
            var expected = Oracle(definition, reference, day: false);
            var baseX = BoardGeometry.GridToPixelX(1);
            // r60: live plant root Y is original mY = GridToPixelY(row 0) = 80 (no -3 offset).
            var baseY = BoardGeometry.GridToPixelY(0, 0, rig.Plan.Terrain);
            var planted = runtime.TryPlant(Slot(runtime, card), 1, 0);
            var plant = FindPlant(rig, id);
            if (!planted || plant is null)
            {
                Check($"runtime night {id}: real TryPlant binds PlantActor", planted && plant is not null);
                continue;
            }
            plant.SetProcess(false);
            plant.SyncVisualFrame();
            var st = plant.State;
            var counterOk = expected.OnSpawn < 0 ||
                (definition.FindComponent("sunProducer") is not null ? st.StateTimer == expected.OnSpawn : st.AttackCooldown == expected.OnSpawn);
            var oldStreamOk = MathF.Abs(st.PlantInitializeRateFps - expected.InitialRate) < 0.00001f &&
                             MathF.Abs(st.BodyAnimationRateFps - expected.FinalRate) < 0.00001f && st.PlantBlink?.Countdown == expected.Blink &&
                             MathF.Abs(st.X - (baseX + expected.Dx)) < 0.001f && MathF.Abs(st.Y - (baseY + expected.Dy)) < 0.001f && counterOk;
            Check($"runtime night {id}: no sleep draws/state; old rate->blink->launch/first-sun->jitter fields equal the independent oracle",
                oldStreamOk && !st.Sleeping && st.SleepAnimationRateFps == 0f && st.SleepAnimationStartTime == 0f &&
                st.SleepReanimX == 0f && st.SleepReanimY == 0f && plant.SleepReanimation is null && !plant.IsSleepingBody &&
                plant.Sprite?.Body?.CurrentAnimation?.Name == "anim_idle" && MathF.Abs(BodyFps(plant) - expected.FinalRate) < 0.001f,
                $"sleeping={st.Sleeping} init={F(st.PlantInitializeRateFps)}/{F(expected.InitialRate)} blink={st.PlantBlink?.Countdown}/{expected.Blink} xy=({F(st.X)},{F(st.Y)}) exp=({F(baseX + expected.Dx)},{F(baseY + expected.Dy)}) counter={st.StateTimer}/{st.AttackCooldown} exp={expected.OnSpawn} zzz={(plant.SleepReanimation is null ? "null" : "unexpected")} anim={plant.Sprite?.Body?.CurrentAnimation?.Name} bodyFps={F(BodyFps(plant))} expectedRate={F(expected.FinalRate)}");
        }
    }

    private void RunRuntimeWakeResleepShovel()
    {
        var rig = NewRig("day-wake", "day", 0x59D201u, "PUFF_SHROOM");
        var runtime = rig.Runtime;
        var planted = runtime.TryPlant(Slot(runtime, "PUFF_SHROOM"), 1, 0);
        var plant = FindPlant(rig, "P_09");
        Check("runtime wake: Puff-shroom planted asleep via real TryPlant", planted && plant is not null && plant.State.Sleeping);
        if (plant is null) return;
        plant.SetProcess(false);
        plant.SyncVisualFrame();
        var st = plant.State;
        var rate = st.BodyAnimationRateFps;
        var hashBeforeWake = runtime.Rng.StateHash();
        var woke = PlantSleepRules.SetSleeping(st, false, rig.Bridge);
        Check("runtime wake: SetSleeping(false) on body rate>=2 consumes no shared RNG",
            woke && !st.Sleeping && runtime.Rng.StateHash() == hashBeforeWake && st.BodyAnimationRateFps == rate &&
            st.SleepAnimationRateFps == 0f && st.SleepReanimX == 0f && st.SleepReanimY == 0f,
            $"woke={woke} sleeping={st.Sleeping} hashEqual={runtime.Rng.StateHash() == hashBeforeWake} rate={F(st.BodyAnimationRateFps)}/{F(rate)}");
        plant.SyncVisualFrame();
        Check("runtime wake: real PlantActor returns body to anim_idle at rolled rate, removes Zzz player and resets sleeping-body view",
            plant.SleepReanimation is null && !plant.IsSleepingBody && plant.Sprite?.Body?.CurrentAnimation?.Name == "anim_idle" &&
            MathF.Abs(BodyFps(plant) - rate) < 0.001f,
            $"zzz={(plant.SleepReanimation is null ? "null" : "present")} sleepingBody={plant.IsSleepingBody} anim={plant.Sprite?.Body?.CurrentAnimation?.Name} bodyFps={F(BodyFps(plant))}/{F(rate)}");
        var cooldownBefore = st.AttackCooldown;
        var blinkBefore = st.PlantBlink?.Countdown ?? -1;
        runtime.Step();
        Check("runtime wake: next real tick resumes attack cooldown and blink countdown (no longer frozen)",
            st.AttackCooldown == cooldownBefore - 1 && st.PlantBlink?.Countdown == blinkBefore - 1,
            $"cooldown={st.AttackCooldown}/{cooldownBefore} blink={st.PlantBlink?.Countdown}/{blinkBefore}");

        // Explicit SetSleeping(true) again: two shared floats at the current (jittered) position.
        var reference = runtime.Rng.Clone();
        var expectedRate = 6f + (float)reference.NextFloatRange(2f);
        var expectedStart = (float)reference.NextFloatRange(0.9f);
        var reslept = PlantSleepRules.SetSleeping(st, true, rig.Bridge);
        Check("runtime re-sleep: SetSleeping(true) consumes two shared floats (6..8 rate then 0..0.9 start) and captures current position",
            reslept && st.Sleeping && runtime.Rng.StateHash() == reference.StateHash() &&
            MathF.Abs(st.SleepAnimationRateFps - expectedRate) < 0.00001f && MathF.Abs(st.SleepAnimationStartTime - expectedStart) < 0.00001f &&
            MathF.Abs(st.SleepReanimX - (st.X + 50f)) < 0.001f && MathF.Abs(st.SleepReanimY - (st.Y + 40f)) < 0.001f,
            $"reslept={reslept} hashEqual={runtime.Rng.StateHash() == reference.StateHash()} rate={F(st.SleepAnimationRateFps)}/{F(expectedRate)} start={F(st.SleepAnimationStartTime)}/{F(expectedStart)} zzz=({F(st.SleepReanimX)},{F(st.SleepReanimY)}) pos=({F(st.X)},{F(st.Y)})");
        plant.SyncVisualFrame();
        var zzz2 = plant.SleepReanimation;
        Check("runtime re-sleep: real PlantActor restores anim_sleep at rolled rate and re-creates the Zzz player at actor-local (+50,+40)",
            plant.IsSleepingBody && plant.Sprite?.Body?.CurrentAnimation?.Name == "anim_sleep" && zzz2 is not null &&
            MathF.Abs(zzz2.Position.X - 50f) < 0.001f && MathF.Abs(zzz2.Position.Y - 40f) < 0.001f &&
            MathF.Abs(ZzzFps(zzz2) - expectedRate) < 0.001f && zzz2.CurrentAnimation?.Name == "anim_all",
            $"zzz={(zzz2 is null ? "null" : $"pos=({F(zzz2.Position.X)},{F(zzz2.Position.Y)}) fps={F(ZzzFps(zzz2))} anim={zzz2.CurrentAnimation?.Name}")} anim={plant.Sprite?.Body?.CurrentAnimation?.Name} sleeping={plant.IsSleepingBody}");

        // Real shovel path: SelectShovel -> TryUseShovelAt(grid cell centre). The plant is asleep.
        var shovelPos = new Vector2(BoardGeometry.GridToPixelX(1) + 40f, BoardGeometry.GridToPixelY(0, 0, rig.Plan.Terrain));
        var target = runtime.FindShovelTarget(shovelPos);
        var selected = runtime.SelectShovel();
        var dug = selected && runtime.TryUseShovelAt(shovelPos);
        Check("runtime shovel: real SelectShovel/TryUseShovelAt digs the sleeping Puff-shroom without waking it",
            selected && dug && st.RemoveRequested && !st.IsAlive && st.Sleeping && target?.Handle == st.Handle,
            $"selected={selected} target={target?.ActorId}/{target?.Handle} handle={st.Handle} dug={dug} removed={st.RemoveRequested} alive={st.IsAlive} sleeping={st.Sleeping}");
        runtime.Step();
        Check("runtime shovel: next real tick drops the sleeping actor; no sleeping plant remains",
            FindPlant(rig, "P_09") is null,
            $"remaining={(FindPlant(rig, "P_09") is null ? "none" : "P_09")}");
    }

    private static string PlantDigest(PlantActor plant)
    {
        var s = plant.State;
        var zzz = plant.SleepReanimation;
        var body = plant.Sprite?.Body;
        var zpos = zzz?.Position ?? new Vector2(float.NaN, float.NaN);
        return $"{s.ActorId.Value}|sleep={s.Sleeping}|x={Bits(s.X)}|y={Bits(s.Y)}|bodyRate={Bits(s.BodyAnimationRateFps)}|sleepRate={Bits(s.SleepAnimationRateFps)}|sleepStart={Bits(s.SleepAnimationStartTime)}|zx={Bits(s.SleepReanimX)}|zy={Bits(s.SleepReanimY)}|anim={body?.CurrentAnimation?.Name}|zAnim={zzz?.CurrentAnimation?.Name}|zCursor={Bits(zzz?.Cursor ?? float.NaN)}|zPos={Bits(zpos.X)}/{Bits(zpos.Y)}|zFps={Bits(ZzzFps(zzz))}|bodyFps={Bits(BodyFps(plant))}";
    }

    private void RunRuntimeWakeStateAnimationPlants()
    {
        // Sun-shroom and Scaredy-shroom have stateAnimations entry 0 (anim_idle with the rolled
        // range). After SetSleeping(false) the same frame must choose that idle clip at the
        // rolled body rate and resume their timers instead of remaining on sleeping-body state.
        var cards = new[] { "SUN_SHROOM", "SCAREDY_SHROOM" };
        for (var index = 0; index < cards.Length; index++)
        {
            var card = cards[index];
            var rig = NewRig("day-wake-" + index, "day", 0x59D211u + (uint)index, card);
            var runtime = rig.Runtime;
            var planted = runtime.TryPlant(Slot(runtime, card), 1, 0);
            var plant = rig.Layer.GetChildren().OfType<PlantActor>().FirstOrDefault(a => a.State.IsPlant && a.State.IsAlive);
            if (!planted || plant is null)
            {
                Check($"runtime wake {card}: planted via real TryPlant", planted && plant is not null);
                continue;
            }
            plant.SetProcess(false);
            plant.SyncVisualFrame();
            var st = plant.State;
            var rate = st.BodyAnimationRateFps;
            var wasSleepAnim = plant.Sprite?.Body?.CurrentAnimation?.Name == "anim_sleep";
            var hash = runtime.Rng.StateHash();
            var wake = PlantSleepRules.SetSleeping(st, false, rig.Bridge);
            plant.SyncVisualFrame();
            var bodyAnim = plant.Sprite?.Body?.CurrentAnimation?.Name;
            Check($"runtime wake {card}: stateAnimation plant switches anim_sleep -> anim_idle at rolled rate, removes Zzz, no shared RNG draw",
                wasSleepAnim && wake && !st.Sleeping && runtime.Rng.StateHash() == hash &&
                bodyAnim == "anim_idle" && !plant.IsSleepingBody && plant.SleepReanimation is null &&
                MathF.Abs(BodyFps(plant) - rate) < 0.001f,
                $"wasSleep={wasSleepAnim} wake={wake} sleeping={st.Sleeping} anim={bodyAnim} bodyFps={F(BodyFps(plant))}/{F(rate)} zzz={(plant.SleepReanimation is null ? "null" : "present")} hashEqual={runtime.Rng.StateHash() == hash}");
            var timerBefore = st.StateTimer;
            var cooldownBefore = st.AttackCooldown;
            runtime.Step();
            Check($"runtime wake {card}: next real tick resumes the sleeping-frozen counter and stays awake",
                !st.Sleeping && plant.Sprite?.Body?.CurrentAnimation?.Name == "anim_idle" &&
                (st.StateTimer == timerBefore - 1 || st.AttackCooldown == cooldownBefore - 1 || st.AttackCooldown == cooldownBefore),
                $"sleeping={st.Sleeping} timer={st.StateTimer}/{timerBefore} cooldown={st.AttackCooldown}/{cooldownBefore} anim={plant.Sprite?.Body?.CurrentAnimation?.Name}");
        }
    }

    private static string PlantsDigest(Rig rig)
    {
        var rows = new List<string>();
        foreach (var plant in rig.Layer.GetChildren().OfType<PlantActor>())
        {
            if (!plant.State.IsPlant || !plant.State.IsAlive) continue;
            rows.Add(PlantDigest(plant));
        }
        rows.Sort(StringComparer.Ordinal);
        return string.Join(";", rows);
    }

    private void RunDaySnapshotReplay()
    {
        const uint seed = 0x59D301u;
        var cards = new[] { "SUN_SHROOM", "PUFF_SHROOM", "SCAREDY_SHROOM" };
        var rig = NewRig("day-replay", "day", seed, cards);
        var runtime = rig.Runtime;
        var planted = new List<bool>
        {
            runtime.TryPlant(Slot(runtime, "SUN_SHROOM"), 0, 0),
            runtime.TryPlant(Slot(runtime, "PUFF_SHROOM"), 1, 0),
            runtime.TryPlant(Slot(runtime, "SCAREDY_SHROOM"), 2, 0),
        };
        Check("replay day: Sun/Puff/Scaredy all planted through real TryPlant and asleep", planted.All(x => x) &&
            new[] { "P_10", "P_09", "P_14" }.All(id => FindPlant(rig, id)?.State.Sleeping == true),
            string.Join(",", planted));
        if (!planted.All(x => x)) return;
        for (var i = 0; i < 25; i++) runtime.Step();
        var livePlants = new[] { "P_10", "P_09", "P_14" }.Select(id => FindPlant(rig, id)).ToArray();
        if (livePlants.Any(p => p is null))
        {
            Check("replay day: all three sleeping PlantActors alive after 25 real ticks", false);
            return;
        }
        foreach (var plant in livePlants)
        {
            plant!.SetProcess(false);
            plant.SyncVisualFrame();
        }
        var liveHash = runtime.Rng.StateHash();
        var liveDigest = PlantsDigest(rig);
        GD.Print($"PLANTSLEEP59 INFO live day tick={runtime.Tick} hash={liveHash:X16} digest={liveDigest}");
        var okCapture = runtime.TryCaptureMidlevelSnapshot(out var snapshot, out var captureError);
        Check("replay day: live mid-level snapshot captured at tick " + runtime.Tick, okCapture, captureError);
        if (!okCapture) return;
        var json = LevelRuntime.SerializeMidlevelSnapshot(snapshot);
        Check("replay day: snapshot JSON round-trips through TryParseMidlevelSnapshot",
            LevelRuntime.TryParseMidlevelSnapshot(json, out var parsed, out var parseError), parseError);
        if (parsed is null) return;
        // Replay requires a freshly constructed runtime (no ConfirmChooser yet): the snapshot's
        // recorded chooser/plant actions re-run from tick 0 on the same definition/plan/seed.
        var layer2 = new Node2D { Name = "R59Layer_day_replay2" };
        AddChild(layer2);
        var bridge2 = new ActorSceneBridge(_assets);
        var runtime2 = new LevelRuntime(_data, rig.Definition, rig.Plan, _assets, new LevelAudioBridge(this), bridge2, layer2,
            seed: seed, playerName: "PlantSleepR59Probe", deferStartupAudio: true,
            chooserProfile: new SeedChooserProfile { Level = 8, Unlocks = cards },
            chooserPolicy: SeedChooserPolicyKind.UnlockCount);
        var rig2 = new Rig { Runtime = runtime2, Bridge = bridge2, Layer = layer2, Definition = rig.Definition, Plan = rig.Plan };
        var okReplay = rig2.Runtime.ReplayMidlevelSnapshot(parsed, out var replayError);
        Check("replay day: fresh runtime replays the snapshot to the same tick",
            okReplay && rig2.Runtime.Tick == runtime.Tick, $"err={replayError} tick={rig2.Runtime.Tick}/{runtime.Tick}");
        if (!okReplay) return;
        foreach (var plant in rig2.Layer.GetChildren().OfType<PlantActor>())
        {
            if (!plant.State.IsAlive) continue;
            plant.SetProcess(false);
            plant.SyncVisualFrame();
        }
        var replayHash = rig2.Runtime.Rng.StateHash();
        var replayDigest = PlantsDigest(rig2);
        Check("replay day: RNG hash, Sleeping, sleep rolls/origins, body anim_sleep fps and Zzz cursor/location equal live after replay",
            replayHash == liveHash && replayDigest == liveDigest,
            $"hash={replayHash:X16}/{liveHash:X16} plantsEqual={replayDigest == liveDigest}" + (replayDigest == liveDigest ? string.Empty : " replay=" + replayDigest + " live=" + liveDigest));
        var continuedOk = true;
        var firstDiff = 0;
        for (var i = 1; i <= 20; i++)
        {
            runtime.Step();
            rig2.Runtime.Step();
            if (runtime.Rng.StateHash() != rig2.Runtime.Rng.StateHash() || PlantsDigest(rig) != PlantsDigest(rig2))
            {
                continuedOk = false; firstDiff = i; break;
            }
        }
        Check("replay day: 20 further ticks keep shared RNG hash and all sleeping plant/Zzz state identical live vs replay",
            continuedOk && firstDiff == 0 && runtime.Rng.StateHash() == rig2.Runtime.Rng.StateHash() && PlantsDigest(rig) == PlantsDigest(rig2),
            $"diffAt={firstDiff} tick={runtime.Tick}/{rig2.Runtime.Tick} hash={runtime.Rng.StateHash():X16}/{rig2.Runtime.Rng.StateHash():X16}");
        GD.Print($"PLANTSLEEP59 INFO replay day final tick={runtime.Tick} hash={runtime.Rng.StateHash():X16} digest={PlantsDigest(rig)}");
    }
}
