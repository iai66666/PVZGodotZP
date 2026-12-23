using System;
using System.Collections.Generic;
using System.Linq;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.Simulation;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>
/// r45 / critic-r44-a2 interim:
/// (1) LoadReanim 0x5244db..0x5244f5 (row -2/-3) always executes Rand(4) BEFORE it looks up
///     anim_idle2. Z_05 idle.variantAnimation is empty, so the draw is still consumed and the
///     clip/rate/start winner is always anim_idle using the primary 12..18 range. The old
///     C# short-circuit omitted that draw and desynced rate/start/branch and the next token.
/// (2) CutScene::PlaceStreetZombies 0x43a625..0x43a676 -> 0x439590 -> 0x4394a0 slot pick ->
///     0x439140 AddZombieInRow/Zombie::Initialize -> Y/X jitter. One preview at a time is
///     pick -> variant Rand(5) -> x Rand(40) -> groan Rand(101) -> speed1 -> idle Rand(4),
///     rate, start -> [data branch Rand(10)] -> jitterY Rand(15) -> jitterX Rand(15).
///     The old runtime drew every slot/jitter first, then spawned every actor.
/// These tests replay the original stream by hand from the shared Mt19937; the matching
/// real LevelRuntime + ActorSceneBridge probe is PreviewRngR45Probe (Godot headless).
/// </summary>
public class PreviewRngR45Tests
{
    private static ActorCatalog Catalog => ActorCatalog.LoadEmbedded();
    private static GameData Data => GameDataLoader.LoadEmbedded();

    private static float RollSpeed(Mt19937 rng, float min, float max) =>
        max > min ? min + (float)rng.NextFloatRange(max - min) : min;

    private static (float Min, float Max) PreviewSpeedRange(ActorDefinition definition)
    {
        if (definition.Vault is { EnterPreVaultOnSpawn: true } vault)
            return (vault.SpawnSpeedMin, vault.SpawnSpeedMax);
        var walker = definition.FindComponent("walker")!;
        return (walker.GetFloat("speedMin", 0.23f), walker.GetFloat("speedMax", 0.37f));
    }

    private sealed record PreviewOracle(
        int Column, int Row, float X, float Y, bool Variant, int GroanCounter, float Speed,
        string IdleAnimation, float IdleRateFps, float IdleStartNormalized,
        int IdleVariantRoll, bool IdleTrackExists, int BranchRoll);

    private sealed record ActualPreview(LevelSceneMath.StreetZombieSlot Slot, ActorInstance Actor);

    /// <summary>Original per-preview draw sequence, written explicitly from the disassembly notes.</summary>
    private static PreviewOracle StepOriginalOracle(
        Mt19937 rng,
        List<(int X, int Y)> available,
        ActorDefinition definition,
        LevelStreetZombiesDefinition street)
    {
        var pick = rng.NextBelow(available.Count);
        var (column, row) = available[pick];
        available.RemoveAt(pick);

        // 0x40ddf2 variant roll, then 0x522597 x Rand(40), then 0x522651 groan Rand(101).
        var variant = definition.Kind == ActorKind.Zombie &&
                      definition.Appearance is { VariantChance: > 0f } && rng.NextBelow(5) == 0;
        _ = rng.NextBelow(40); // Initialize rolls its own x; the off-board street slot discards it
        var groan = 400 + rng.NextBelow(101);

        // 0x52279d single off-board PickRandomSpeed; before phase 0xB a vault actor uses
        // Vault.SpawnSpeedMin/Max (.23...37), other walkers use the walker range.
        var (speedMin, speedMax) = PreviewSpeedRange(definition);
        var speed = RollSpeed(rng, speedMin, speedMax);

        // LoadReanim idle, row -2: Rand(4) is unconditional, THEN anim_idle2 is gated.
        var idle = definition.Idle!;
        var idleTrackExists = !string.IsNullOrWhiteSpace(idle.VariantAnimation);
        var idleRoll = rng.NextBelow(4);
        var useVariant = idleTrackExists && idleRoll > 0;
        var rateMin = useVariant ? idle.VariantRateMin : idle.AnimationRateMin;
        var rateMax = useVariant ? idle.VariantRateMax : idle.AnimationRateMax;
        var rate = rateMin + (float)rng.NextFloatRange(Math.Max(0f, rateMax - rateMin));
        var start = (float)rng.NextFloatRange(idle.StartTimeMax);

        // 0x522cb4 branch after LoadReanim returns: Rand(10) even off-board; no third speed.
        var branchRoll = -1;
        if (ZombieSpawnRules.HasInitializeBranch(definition, definition.Vault))
        {
            branchRoll = rng.NextBelow(10);
            if (definition.ForceNoVariant)
                variant = false;
        }

        // 0x439140 after AddZombieInRow/Zombie::Initialize: Y jitter first, then X jitter.
        var jitterY = rng.NextBelow(street.JitterY);
        var jitterX = rng.NextBelow(street.JitterX);
        var x = street.OriginX + column * street.StepX + jitterX;
        var y = street.OriginY + row * street.StepY +
                (column % 2 == 1 ? street.OddColumnYOffset : 0) + jitterY;
        return new PreviewOracle(column, row, x, y, variant, groan, speed,
            useVariant ? idle.VariantAnimation : idle.Animation, rate, start,
            idleRoll, idleTrackExists, branchRoll);
    }

    private sealed class SharedRngHost : IActorHost
    {
        public SharedRngHost(Mt19937 rng) => Rng = rng;
        public int Tick { get; set; }
        public bool IsNight => false;
        public Mt19937 Rng { get; }
        public List<ActorEvent> Events { get; } = new();
        public float GetRowY(int row) => 80f + row * 100f;
        public bool TryGetZombieTarget(ActorInstance actor, out ActorTarget target) { target = default; return false; }
        public bool TryGetPlantTarget(ActorInstance actor, out ActorTarget target) { target = default; return false; }
        public void SpawnProjectileRequest(ActorInstance owner, ProjectileDefinition projectile, float x, float y, int row, int direction) { }
        public void DamageRequest(ActorInstance source, ActorTarget target, int damage, DamageKind kind) { }
        public void ExplosionRequest(ActorInstance source, int damage, int radiusColumns, int radiusRows) { }
        public void SunRequest(ActorInstance source, int value, float x, float y) { }
        public void ChompRequest(ActorInstance source, ActorTarget target) { }
        public void ReportActorEvent(in ActorEvent evt) => Events.Add(evt);
        public void PlayCue(string cue) { }
    }

    /// <summary>
    /// Runs the same primitive sequence the real LevelRuntime preview loop uses
    /// (PickStreetZombieCell -> Spawn with PreviewPosition resolver -> ApplyStreetZombieJitter)
    /// on one shared Mt19937.
    /// </summary>
    private static List<ActualPreview> RunActualSequence(
        ActorCatalog catalog,
        LevelStreetZombiesDefinition street,
        IReadOnlyList<string> actorIds,
        Mt19937 rng)
    {
        var available = LevelSceneMath.CreateStreetZombieCells(street.GridColumns, street.GridRows);
        var result = new List<ActualPreview>();
        for (var i = 0; i < actorIds.Count; i++)
        {
            var cell = LevelSceneMath.PickStreetZombieCell(available, rng);
            var (baseX, baseY) = LevelSceneMath.StreetZombieBasePosition(cell,
                street.OriginX, street.OriginY, street.StepX, street.StepY, street.OddColumnYOffset);
            var host = new SharedRngHost(rng);
            LevelSceneMath.StreetZombieSlot resolved = default;
            var hasResolved = false;
            var actor = ActorSimulation.Spawn(catalog, catalog.Get(actorIds[i]), 500 + i, baseX, baseY,
                -2, 0, aiEnabled: false, host, isPreview: true, rollInitializeSpawnX: true,
                previewPosition: h =>
                {
                    resolved = LevelSceneMath.ApplyStreetZombieJitter(cell, street.OriginX, street.OriginY,
                        street.StepX, street.StepY, street.OddColumnYOffset, street.JitterX, street.JitterY, h.Rng);
                    hasResolved = true;
                    return (resolved.X, resolved.Y);
                });
            Assert.True(hasResolved, "preview position resolver must run inside Spawn");
            Assert.Equal(resolved.X, actor.X);
            Assert.Equal(resolved.Y, actor.Y);
            var spawned = Assert.Single(host.Events, e => e.Type == ActorEventType.Spawned);
            Assert.Equal(resolved.X, spawned.X);
            Assert.Equal(resolved.Y, spawned.Y);
            result.Add(new ActualPreview(resolved, actor));
        }
        return result;
    }

    [Fact]
    public void Z05_Preview_EmptyVariantTrack_StillDrawsRand4_MatchesCriticOracle()
    {
        var catalog = Catalog;
        var definition = catalog.Get("Z_05");
        var idle = definition.Idle!;
        var vault = definition.Vault!;
        Assert.Equal("anim_idle", idle.Animation);
        Assert.Equal(string.Empty, idle.VariantAnimation);

        const uint seed = 20261216u;
        var reference = new Mt19937(seed);
        var variantRoll = reference.NextBelow(5);
        var xRoll = reference.NextBelow(40);
        var groanRoll = reference.NextBelow(101);
        var speed = RollSpeed(reference, vault.SpawnSpeedMin, vault.SpawnSpeedMax);
        // 0x5244e0: Rand(4) is drawn even though anim_idle2 does not exist for Z_05.
        var idleVariantRoll = reference.NextBelow(4);
        var expectedRate = idle.AnimationRateMin +
            (float)reference.NextFloatRange(Math.Max(0f, idle.AnimationRateMax - idle.AnimationRateMin));
        var expectedStart = (float)reference.NextFloatRange(idle.StartTimeMax);
        var branchRoll = reference.NextBelow(10);
        var expectedNext = reference.NextUInt32();

        // Independent critic-r44-a2 rngprobe numbers for seed 20261216.
        Assert.Equal(3, variantRoll);
        Assert.Equal(17, xRoll);
        Assert.Equal(23, groanRoll);
        Assert.Equal(0.36839658f, speed, 7);
        Assert.Equal(1, idleVariantRoll);
        Assert.Equal(16.13996506f, expectedRate, 7);
        Assert.Equal(0.67092657f, expectedStart, 7);
        Assert.Equal(5, branchRoll);
        Assert.Equal(310765152u, expectedNext);

        var host = new NullActorHost(seed);
        var actor = ActorSimulation.Spawn(catalog, definition, seed, 1000f, 70f, -2, 0,
            aiEnabled: false, host, isPreview: true, rollInitializeSpawnX: true);
        Assert.Equal("anim_idle", actor.IdleAnimation);
        Assert.Equal(expectedRate, actor.IdleRateFps);
        Assert.Equal(16.13996506f, actor.IdleRateFps, 7);
        Assert.Equal(expectedStart, actor.IdleStartNormalized);
        Assert.Equal(0.67092657f, actor.IdleStartNormalized, 7);
        Assert.False(actor.InPreVaultPhase);
        Assert.False(actor.Vaulted);
        Assert.Equal(expectedNext, host.Rng.NextUInt32());

        // The pre-r45 short-circuit produced rate 14.92295647 / start .68309408 / next 2034303065.
        var old = new Mt19937(seed);
        old.NextBelow(5); old.NextBelow(40); old.NextBelow(101);
        _ = RollSpeed(old, vault.SpawnSpeedMin, vault.SpawnSpeedMax);
        var oldRate = idle.AnimationRateMin +
            (float)old.NextFloatRange(idle.AnimationRateMax - idle.AnimationRateMin);
        var oldStart = (float)old.NextFloatRange(idle.StartTimeMax);
        old.NextBelow(10);
        var oldNext = old.NextUInt32();
        Assert.Equal(14.92295647f, oldRate, 7);
        Assert.Equal(0.68309408f, oldStart, 7);
        Assert.Equal(2034303065u, oldNext);
        Assert.NotEqual(oldRate, actor.IdleRateFps);
        Assert.NotEqual(oldNext, expectedNext);
    }

    [Fact]
    public void ChooseIdle_UnconditionalRand4_IsDataDriven_ForSyntheticEmptyVariantTrack()
    {
        var catalog = Catalog;
        var definition = catalog.Get("Z_01");
        Assert.Equal("anim_idle2", definition.Idle!.VariantAnimation);
        definition.Idle.VariantAnimation = string.Empty; // only data mutates; no actor-id branch

        const uint seed = 20261216u;
        var reference = new Mt19937(seed);
        _ = reference.NextBelow(5); // variant (this seed is false)
        _ = reference.NextBelow(40);
        var groan = 400 + reference.NextBelow(101);
        var (speedMin, speedMax) = PreviewSpeedRange(definition);
        var speed = RollSpeed(reference, speedMin, speedMax);
        _ = reference.NextBelow(4); // unconditional idle variant roll, track check comes after
        var idle = definition.Idle;
        var expectedRate = idle.AnimationRateMin +
            (float)reference.NextFloatRange(Math.Max(0f, idle.AnimationRateMax - idle.AnimationRateMin));
        var expectedStart = (float)reference.NextFloatRange(idle.StartTimeMax);
        var expectedNext = reference.NextUInt32();

        var host = new NullActorHost(seed);
        var actor = ActorSimulation.Spawn(catalog, definition, 77, 1000f, 70f, -2, 0,
            aiEnabled: false, host, isPreview: true, rollInitializeSpawnX: true);
        Assert.Equal("anim_idle", actor.IdleAnimation);
        Assert.Equal(groan, actor.GroanCounter);
        Assert.Equal(speed, actor.Speed);
        Assert.Equal(expectedRate, actor.IdleRateFps);
        Assert.Equal(expectedStart, actor.IdleStartNormalized);
        Assert.Equal(expectedNext, host.Rng.NextUInt32());
    }

    [Fact]
    public void PreviewSequence_InterleavesSlotPick_Initialize_Jitter_PerPreview()
    {
        var data = Data;
        var catalog = Catalog;
        var level = data.GetLevel(10).Definition;
        Assert.Equal("1-10", level.Id);
        var plan = LevelInterpreter.Interpret(level, data);
        var street = level.Intro!.StreetZombies!;
        const uint seed = 20261216u;
        var preview = StreetPreviewInterpreter.Interpret(street, plan.Waves, data, seed);
        // R4-D2/r149: 1-10 is the adventure MiniBoss with capacity 18 (CutScene.cpp 566-569);
        // seed 20261216 composes 17 previews: Z_01x8, Z_02x4, Z_05x2, Z_03x3.
        Assert.Equal(17, preview.Count);
        Assert.Equal(new[]
        {
            "Z_01", "Z_01", "Z_01", "Z_01", "Z_01", "Z_01", "Z_01", "Z_01",
            "Z_02", "Z_02", "Z_02", "Z_02", "Z_05", "Z_05", "Z_03", "Z_03", "Z_03",
        },
            preview.ActorIds);

        // Same shared-RNG start as LevelRuntime: wave schedule composition is the first consumer.
        var rng = new Mt19937(seed);
        _ = WaveBudgetComposer.ComposeSchedule(plan.Waves, data, rng);
        var actual = RunActualSequence(catalog, street, preview.ActorIds, rng);

        var oracleRng = new Mt19937(seed);
        _ = WaveBudgetComposer.ComposeSchedule(plan.Waves, data, oracleRng);
        var available = LevelSceneMath.CreateStreetZombieCells(street.GridColumns, street.GridRows);
        for (var i = 0; i < preview.ActorIds.Count; i++)
        {
            var expected = StepOriginalOracle(oracleRng, available, catalog.Get(preview.ActorIds[i]), street);
            var observation = actual[i];
            var slot = observation.Slot;
            var actor = observation.Actor;
            Assert.Equal(expected.Column, slot.Column);
            Assert.Equal(expected.Row, slot.Row);
            Assert.Equal(expected.X, slot.X);
            Assert.Equal(expected.Y, slot.Y);
            Assert.Equal(expected.X, actor.X);
            Assert.Equal(expected.Y, actor.Y);
            Assert.Equal(expected.Variant, actor.Variant);
            Assert.Equal(expected.GroanCounter, actor.GroanCounter);
            Assert.Equal(expected.Speed, actor.Speed);
            Assert.Equal(expected.IdleAnimation, actor.IdleAnimation);
            Assert.Equal(expected.IdleRateFps, actor.IdleRateFps);
            Assert.Equal(expected.IdleStartNormalized, actor.IdleStartNormalized);
            Assert.False(actor.InPreVaultPhase);
            if (expected.IdleTrackExists) Assert.InRange(expected.IdleVariantRoll, 0, 3);
        }
        // First and last slots pin the expected interleaved stream for this seed/level.
        Assert.Equal((2, 3, 953f, 351f), (actual[0].Slot.Column, actual[0].Slot.Row, actual[0].Slot.X, actual[0].Slot.Y));
        Assert.Equal((3, 4, 1003f, 462f), (actual[16].Slot.Column, actual[16].Slot.Row, actual[16].Slot.X, actual[16].Slot.Y));
        Assert.Equal(1790231492u, oracleRng.NextUInt32());
        Assert.Equal(1790231492u, rng.NextUInt32());

        // The old runtime consumed all grid picks + Y/X jitter before spawning any actor.
        var oldRng = new Mt19937(seed);
        _ = WaveBudgetComposer.ComposeSchedule(plan.Waves, data, oldRng);
        var oldSlots = LevelSceneMath.CreateStreetZombieSlots(preview.Count, street.GridColumns, street.GridRows,
            street.OriginX, street.OriginY, street.StepX, street.StepY, street.OddColumnYOffset,
            street.JitterX, street.JitterY, oldRng);
        var oldNext = oldRng.Clone().NextUInt32();
        Assert.NotEqual(1790231492u, oldNext);
        Assert.NotEqual(
            string.Join(";", actual.Select(item => $"{item.Slot.X},{item.Slot.Y}")),
            string.Join(";", oldSlots.Select(slot => $"{slot.X},{slot.Y}")));
    }

    [Theory]
    [InlineData(20261213u)]
    [InlineData(20261216u)]
    public void PreviewStreams_Levels1_6_To1_10_AfterRuntimeWavePregeneration_MatchOriginalOracle(uint seed)
    {
        var data = Data;
        var catalog = Catalog;
        var seenMixedTypes = 0;
        var seenZ05 = 0;
        foreach (var levelIndex in new[] { 6, 7, 8, 9, 10 })
        {
            var level = data.GetLevel(levelIndex).Definition;
            Assert.Equal($"1-{levelIndex}", level.Id);
            var plan = LevelInterpreter.Interpret(level, data);
            var street = level.Intro!.StreetZombies!;
            var preview = StreetPreviewInterpreter.Interpret(street, plan.Waves, data, seed);
            // R4-D2/r149: 1-10 (MiniBoss) takes capacity 18; 1-6..1-9 remain default 10.
            Assert.True(preview.Count >= 8 && preview.Count <= preview.Capacity,
                $"{level.Id} preview count {preview.Count}/{preview.Capacity}");
            if (preview.ActorIds.Any(id => id == "Z_05")) seenZ05++;
            if (preview.ActorIds.Distinct().Count() >= 2) seenMixedTypes++;

            var rng = new Mt19937(seed);
            _ = WaveBudgetComposer.ComposeSchedule(plan.Waves, data, rng);
            var actual = RunActualSequence(catalog, street, preview.ActorIds, rng);

            var oracleRng = new Mt19937(seed);
            _ = WaveBudgetComposer.ComposeSchedule(plan.Waves, data, oracleRng);
            var available = LevelSceneMath.CreateStreetZombieCells(street.GridColumns, street.GridRows);
            var cells = new HashSet<(int, int)>();
            for (var i = 0; i < preview.ActorIds.Count; i++)
            {
                var definition = catalog.Get(preview.ActorIds[i]);
                var expected = StepOriginalOracle(oracleRng, available, definition, street);
                var observation = actual[i];
                var slot = observation.Slot;
                var actor = observation.Actor;
                Assert.True(cells.Add((slot.Column, slot.Row)), $"{level.Id} duplicate cell {slot.Column},{slot.Row}");
                Assert.False(slot.Column == 4 && slot.Row == 0);
                Assert.Equal(expected.Column, slot.Column);
                Assert.Equal(expected.Row, slot.Row);
                Assert.Equal(expected.X, slot.X);
                Assert.Equal(expected.Y, slot.Y);
                Assert.Equal(expected.X, actor.X);
                Assert.Equal(expected.Y, actor.Y);
                Assert.Equal(expected.Variant, actor.Variant);
                Assert.Equal(expected.GroanCounter, actor.GroanCounter);
                Assert.Equal(expected.Speed, actor.Speed);
                Assert.Equal(expected.IdleAnimation, actor.IdleAnimation);
                Assert.Equal(expected.IdleRateFps, actor.IdleRateFps);
                Assert.Equal(expected.IdleStartNormalized, actor.IdleStartNormalized);
                // Jitter is 0..14 for data JitterX/Y=15; base columns 0..4, rows 0..4.
                Assert.InRange(slot.X, street.OriginX + slot.Column * street.StepX,
                    street.OriginX + slot.Column * street.StepX + street.JitterX - 1);
                var baseY = street.OriginY + slot.Row * street.StepY +
                            (slot.Column % 2 == 1 ? street.OddColumnYOffset : 0);
                Assert.InRange(slot.Y, baseY, baseY + street.JitterY - 1);
                // Z_05 preview keeps anim_idle (empty variant track), consumes Rand(10) after idle.
                if (preview.ActorIds[i] == "Z_05")
                {
                    Assert.False(actor.Variant);
                    Assert.Equal("anim_idle", actor.IdleAnimation);
                    Assert.InRange(actor.IdleRateFps, definition.Idle!.AnimationRateMin, definition.Idle.AnimationRateMax);
                    Assert.InRange(expected.BranchRoll, 0, 9);
                    Assert.True(expected.IdleTrackExists == false);
                }
            }
            Assert.Equal(oracleRng.NextUInt32(), rng.NextUInt32());
        }
        Assert.True(seenMixedTypes >= 4);
        Assert.Equal(4, seenZ05); // 1-6, 1-7, 1-9, 1-10 carry Z_05 previews; 1-8 does not
    }
}
