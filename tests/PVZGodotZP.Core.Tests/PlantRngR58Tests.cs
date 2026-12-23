using System;
using System.Collections.Generic;
using System.Linq;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>
/// r58 / plantrng-r58: shared board RNG draws still missing after r57.
///  1) PlantInitialize 0x45db60 switch tail (ghidra_r21_plantall.txt:1032-1062; GOTY
///     Plant.cpp:372-400): Puff-shroom (P_09) Rand(10)-5 on X then Rand(6)-3 on Y;
///     Sun-shroom (P_10) Rand(10)-5 on X then Rand(10)-5 on Y. In-play plants only (previews
///     are seed packets), after the generic body rate / blink / component OnSpawn counters.
///  2) Plant::Animate 0x464db0 top (ghidra_r21_plantall.txt:5347-5352; GOTY Plant.cpp:3420-3426):
///     Cherry Bomb every simulated tick draws RandRangeFloat(-1,1) twice on the shared RNG
///     (mShakeOffsetX then mShakeOffsetY) before countdowns / AnimateNuts / UpdateBlink.
///     Plant::Update 0x463e40 calls Animate unconditionally (also asleep, also the detonation
///     tick whose DoSpecial->Die runs inside UpdateAbilities). Offsets are presentation-only.
/// Every oracle advances an independent Mt19937 in the exact original order.
/// </summary>
public class PlantRngR58Tests
{
    private static ActorCatalog Catalog => ActorCatalog.LoadEmbedded();

    private static ActorInstance Spawn(RateHost host, string actorId, long handle = 1,
        bool aiEnabled = true, bool preview = false, float x = 200f, float y = 277f)
    {
        host.Tick++;
        return ActorSimulation.Spawn(Catalog, Catalog.Get(actorId), handle, x, y, 2, 2,
            aiEnabled, host, isPreview: preview);
    }

    private static void Step(RateHost host, ActorInstance actor)
    {
        host.Tick++;
        ActorSimulation.Step(actor, host);
    }

    private static float Shake(Mt19937 rng) => -1f + (float)rng.NextFloatRange(2f);

    [Fact]
    public void Data_PuffAndSunShroomDeclareTheirOwnJitter_CherryDeclaresShake_AllOthersDoNot()
    {
        var catalog = Catalog;
        var jittered = catalog.Plants.Where(p => p.PlantInitializeJitter is not null).Select(p => p.Id).OrderBy(id => id).ToArray();
        Assert.Equal(new[] { "P_09", "P_10", "P_25" }, jittered); // W4 4-1: SEA_SHROOM shares Puff jitter
        var puff = catalog.Get("P_09").PlantInitializeJitter!;
        Assert.Equal((10, -5f, 6, -3f), (puff.XRandomRange, puff.XOffset, puff.YRandomRange, puff.YOffset));
        var sun = catalog.Get("P_10").PlantInitializeJitter!;
        Assert.Equal((10, -5f, 10, -5f), (sun.XRandomRange, sun.XOffset, sun.YRandomRange, sun.YOffset));

        var shaken = catalog.Plants.Where(p => p.PlantAnimateShake is not null).Select(p => p.Id).OrderBy(id => id).ToArray();
        Assert.Equal(new[] { "P_03" }, shaken);
        var cherry = catalog.Get("P_03").PlantAnimateShake!;
        Assert.Equal((-1f, 1f), (cherry.MinX, cherry.MaxX));
        Assert.Equal((-1f, 1f), (cherry.MinY, cherry.MaxY));
    }

    [Fact]
    public void PuffShroom_PlantInitialize_JitterXThenY_AfterLaunchCounter_AppliedToLogicalPosition()
    {
        const uint seed = 0x5801u;
        var host = new RateHost(seed);
        var reference = new Mt19937(seed);
        var expectedRate = 10f + (float)reference.NextFloatRange(5f);
        var expectedBlink = 400 + reference.NextBelow(400);
        var expectedLaunch = reference.NextBelow(151);
        var dx = reference.NextBelow(10) - 5;
        var dy = reference.NextBelow(6) - 3;
        var puff = Spawn(host, "P_09");
        Assert.Equal(expectedRate, puff.PlantInitializeRateFps, 5);
        Assert.Equal(expectedRate, puff.BodyAnimationRateFps, 5);
        Assert.Equal(expectedBlink, puff.PlantBlink!.Countdown);
        Assert.Equal(expectedLaunch, puff.AttackCooldown);
        Assert.Equal(200f + dx, puff.X);
        Assert.Equal(277f + dy, puff.Y);
        Assert.InRange(dx, -5, 4);
        Assert.InRange(dy, -3, 2);
        Assert.Equal(reference.StateHash(), host.Rng.StateHash());
    }

    [Fact]
    public void SunShroom_PlantInitialize_JitterXThenY_AfterFirstSunCounter_AppliedToLogicalPosition()
    {
        const uint seed = 0x5802u;
        var host = new RateHost(seed);
        var reference = new Mt19937(seed);
        var expectedRate = 10f + (float)reference.NextFloatRange(5f);
        var expectedBlink = 400 + reference.NextBelow(400);
        var expectedFirstCounter = reference.NextRange(300, 1251);
        var dx = reference.NextBelow(10) - 5;
        var dy = reference.NextBelow(10) - 5;
        var sun = Spawn(host, "P_10");
        Assert.Equal(expectedRate, sun.PlantInitializeRateFps, 5);
        Assert.Equal(expectedRate, sun.BodyAnimationRateFps, 5);
        Assert.Equal(expectedBlink, sun.PlantBlink!.Countdown);
        Assert.Equal(expectedFirstCounter, sun.StateTimer);
        Assert.Equal(200f + dx, sun.X);
        Assert.Equal(277f + dy, sun.Y);
        Assert.InRange(dx, -5, 4);
        Assert.InRange(dy, -5, 4);
        Assert.Equal(reference.StateHash(), host.Rng.StateHash());
    }

    [Fact]
    public void PreviewPuffAndSunShroom_DoNotDrawOrApplyPlantInitializeJitter()
    {
        // Pre-existing component OnSpawn rolls still happen for previews; the PlantInitialize
        // prologue and switch tail (body rate, blink, jitter) are the in-play plant's only.
        var puffHost = new RateHost(0x5811u);
        var puffReference = new Mt19937(0x5811u);
        _ = puffReference.NextBelow(151);
        var puff = Spawn(puffHost, "P_09", aiEnabled: false, preview: true);
        Assert.Equal(200f, puff.X);
        Assert.Equal(277f, puff.Y);
        Assert.Null(puff.PlantBlink);
        Assert.Equal(0f, puff.BodyAnimationRateFps);
        Assert.Equal(puffReference.StateHash(), puffHost.Rng.StateHash());

        var sunHost = new RateHost(0x5812u);
        var sunReference = new Mt19937(0x5812u);
        _ = sunReference.NextRange(300, 1251);
        var sun = Spawn(sunHost, "P_10", aiEnabled: false, preview: true);
        Assert.Equal(200f, sun.X);
        Assert.Equal(277f, sun.Y);
        Assert.Null(sun.PlantBlink);
        Assert.Equal(sunReference.StateHash(), sunHost.Rng.StateHash());
    }

    [Fact]
    public void CherryBomb_AnimateDrawsTwoFloatShakeTokensEveryTick_ThroughDetonation_NeverAfter()
    {
        const uint seed = 0x5821u;
        var host = new RateHost(seed);
        var reference = new Mt19937(seed);
        var expectedRate = 10f + (float)reference.NextFloatRange(5f);
        var initialBlink = 400 + reference.NextBelow(400);
        var cherry = Spawn(host, "P_03");
        Assert.Equal(expectedRate, cherry.BodyAnimationRateFps, 5);
        Assert.Equal(initialBlink, cherry.PlantBlink!.Countdown);
        Assert.Equal(reference.StateHash(), host.Rng.StateHash());
        Assert.Equal(0f, cherry.PlantShakeOffsetX);
        Assert.Equal(0f, cherry.PlantShakeOffsetY);

        var nonZeroShake = 0;
        for (var tick = 1; tick <= 100; tick++)
        {
            var before = host.Rng.Clone();
            var expectedX = Shake(before);
            var expectedY = Shake(before);
            Step(host, cherry);
            Assert.Equal(expectedX, cherry.PlantShakeOffsetX);
            Assert.Equal(expectedY, cherry.PlantShakeOffsetY);
            Assert.InRange(cherry.PlantShakeOffsetX, -1f, 1f);
            Assert.InRange(cherry.PlantShakeOffsetY, -1f, 1f);
            if (expectedX != 0f || expectedY != 0f) nonZeroShake++;
            Assert.Equal(before.StateHash(), host.Rng.StateHash());
            // Logical mPos is never changed by mShakeOffsetX/Y (Plant::Draw only).
            Assert.Equal(200f, cherry.X);
            Assert.Equal(277f, cherry.Y);
            // The same Animate still runs UpdateBlink's countdown decrement after the draws.
            Assert.Equal(initialBlink - tick, cherry.PlantBlink.Countdown);
            if (tick < 100)
            {
                Assert.True(cherry.IsAlive);
                Assert.Equal(100 - tick, cherry.StateTimer);
            }
            else
            {
                // UpdateAbilities DoSpecial->Die on tick 100 still falls through to Animate.
                Assert.True(cherry.RemoveRequested);
                Assert.Equal(0, cherry.StateTimer);
                Assert.True(cherry.PlantShakeOffsetX == expectedX && cherry.PlantShakeOffsetY == expectedY);
            }
        }
        Assert.True(nonZeroShake > 50);
        // Board::UpdateGameObjects skips mDead plants: the next call is StepDeath only.
        var lastX = cherry.PlantShakeOffsetX;
        var lastY = cherry.PlantShakeOffsetY;
        var deadHash = host.Rng.StateHash();
        Step(host, cherry);
        Assert.Equal(deadHash, host.Rng.StateHash());
        Assert.Equal(lastX, cherry.PlantShakeOffsetX);
        Assert.Equal(lastY, cherry.PlantShakeOffsetY);
    }

    [Fact]
    public void CherryBomb_AsleepOrChilled_StillDrawsShake_AsleepOnlyFreezesBlinkCountdown()
    {
        const uint seed = 0x5822u;
        var host = new RateHost(seed);
        var cherry = Spawn(host, "P_03");
        var countdown = cherry.PlantBlink!.Countdown;
        cherry.Sleeping = true;
        var asleepBefore = host.Rng.Clone();
        var asleepX = Shake(asleepBefore);
        var asleepY = Shake(asleepBefore);
        Step(host, cherry);
        // UpdateAbilities returns early on mIsAsleep, Animate (shake draws) still runs.
        Assert.Equal(asleepX, cherry.PlantShakeOffsetX);
        Assert.Equal(asleepY, cherry.PlantShakeOffsetY);
        Assert.Equal(asleepBefore.StateHash(), host.Rng.StateHash());
        Assert.Equal(countdown, cherry.PlantBlink.Countdown);
        Assert.Equal(99, cherry.StateTimer);

        cherry.Sleeping = false;
        cherry.ChilledTicks = 10;
        var chilledBefore = host.Rng.Clone();
        var chilledX = Shake(chilledBefore);
        var chilledY = Shake(chilledBefore);
        Step(host, cherry);
        Assert.Equal(chilledX, cherry.PlantShakeOffsetX);
        Assert.Equal(chilledY, cherry.PlantShakeOffsetY);
        Assert.Equal(chilledBefore.StateHash(), host.Rng.StateHash());
        Assert.Equal(9, cherry.ChilledTicks);
        Assert.Equal(countdown - 1, cherry.PlantBlink.Countdown);
        Assert.Equal(98, cherry.StateTimer);
    }

    [Fact]
    public void PlantWithoutShakeData_DrawsNothingFromAnimate_OnQuietTicks()
    {
        var host = new RateHost(0x5823u);
        var pea = Spawn(host, "P_01");
        pea.AttackCooldown = 1_000_000; // keep the shooter reset (Rand(15)) out of this window
        var quietHash = host.Rng.StateHash();
        for (var i = 0; i < 20; i++)
            Step(host, pea);
        Assert.Equal(quietHash, host.Rng.StateHash());
        Assert.Equal(0f, pea.PlantShakeOffsetX);
        Assert.Equal(0f, pea.PlantShakeOffsetY);
        Assert.Equal(0, pea.PlantBlink!.StartedBlinks);
        Assert.Equal(20, pea.AgeTicks);
    }

    /// <summary>Minimal deterministic IActorHost: only the plant components' RNG paths matter.</summary>
    private sealed class RateHost : IActorHost
    {
        public RateHost(uint seed) => Rng = new Mt19937(seed);
        public int Tick { get; set; }
        public bool IsNight { get; set; } = true;
        public Mt19937 Rng { get; }
        public List<string> Cues { get; } = new();
        public float GetRowY(int row) => 240f + row * 100f;
        public bool TryGetZombieTarget(ActorInstance actor, out ActorTarget target) { target = default; return false; }
        public bool TryGetPlantTarget(ActorInstance actor, out ActorTarget target) { target = default; return false; }
        public bool TryGetZombieNearPoint(ActorInstance actor, float centerX, float centerY, float radiusPixels, int rowSpan, out ActorTarget target)
        { target = default; return false; }
        public void SpawnProjectileRequest(ActorInstance owner, ProjectileDefinition projectile, float x, float y, int row, int direction) { }
        public void DamageRequest(ActorInstance source, ActorTarget target, int damage, DamageKind kind) { }
        public void ExplosionRequest(ActorInstance source, int damage, int radiusColumns, int radiusRows) { }
        public void SunRequest(ActorInstance source, int value, float x, float y) { }
        public void ChompRequest(ActorInstance source, ActorTarget target) { }
        public void ReportActorEvent(in ActorEvent evt) { }
        public void PlayCue(string cue) => Cues.Add(cue);
    }
}
