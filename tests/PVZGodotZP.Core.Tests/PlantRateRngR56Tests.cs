using System;
using System.Collections.Generic;
using System.Linq;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>
/// r56 / O-01: the plant body-reanimation rate rolls that used to come from PlantActor's
/// handle-hash NextFeedbackUnit() now consume the shared board RNG at the original
/// Plant.cpp call points and are stored on ActorInstance for presentation to read.
/// Local EN 1.0.0.1051 (A) addresses: PlantInitialize 0x45db60, UpdateSunShroom 0x45fb70,
/// UpdatePotato 0x45fc70, UpdateScaredyShroom 0x460060, AnimateNuts 0x464480.
/// Every assertion compares the real host RNG state against an independent Mt19937
/// reference advanced by the exact original draws (RandRangeFloat(min,max) = one
/// NextFloatRange(max-min) token), so a token consumed at the wrong tick or twice fails.
/// </summary>
public class PlantRateRngR56Tests
{
    private static ActorCatalog Catalog => ActorCatalog.LoadEmbedded();

    private static ActorInstance Spawn(RateHost host, string actorId, long handle = 1,
        bool aiEnabled = true, bool preview = false)
    {
        host.Tick++;
        return ActorSimulation.Spawn(Catalog, Catalog.Get(actorId), handle, 200f, 277f, 2, 2,
            aiEnabled, host, isPreview: preview);
    }

    private static void Step(RateHost host, ActorInstance actor)
    {
        host.Tick++;
        ActorSimulation.Step(actor, host);
    }

    private static void Step(RateHost host, params ActorInstance[] actors)
    {
        host.Tick++;
        foreach (var actor in actors)
            ActorSimulation.Step(actor, host);
    }

    [Fact]
    public void SunShroom_InitialRateAndLaunchCounter_RollSharedRngAtSpawn_InThatOrder()
    {
        // Original PlantInitialize: mAnimRate RandRangeFloat(10,15) at 0x45db60 (GOTY 168)
        // before MakesSun's first mLaunchCounter roll (GOTY 193).
        var host = new RateHost(0x561u);
        var reference = new Mt19937(0x561u);
        var expectedInitialRate = 10f + (float)reference.NextFloatRange(5f);
        var expectedFirstCounter = reference.NextRange(300, 1251);

        var sun = Spawn(host, "P_10");

        Assert.Equal(0, sun.State);
        Assert.Equal(0, sun.StateAnimationRateState);
        Assert.Equal(expectedInitialRate, sun.StateAnimationRateFps, 5);
        Assert.InRange(sun.StateAnimationRateFps, 10f, 15f);
        Assert.Equal(SunProducerComponent.StateSmall, sun.State);
        Assert.Equal(expectedFirstCounter, sun.StateTimer);
        Assert.Equal(reference.StateHash(), host.Rng.StateHash());
    }

    [Fact]
    public void SunShroom_BigIdleRate_RollsSharedRngExactlyWhenGrowClipCompletes()
    {
        var host = new RateHost(0x562u);
        var sun = Spawn(host, "P_10");
        var guard = 0;
        while (sun.State != SunProducerComponent.StateGrowing && guard++ < 14000)
            Step(host, sun);
        Assert.Equal(SunProducerComponent.StateGrowing, sun.State);
        Assert.Equal(100, sun.GetComponent<SunProducerComponent>()!.GrowAnimationTicks);

        // GROWING does not run UpdateProductionPlant => zero shared draws for the 100 ticks.
        var before = host.Rng.Clone();
        var hashes = new List<ulong> { host.Rng.StateHash() };
        var ticksToBig = 0;
        while (sun.State != SunProducerComponent.StateBig && ticksToBig < 200)
        {
            Step(host, sun);
            ticksToBig++;
            if (sun.State != SunProducerComponent.StateBig)
                hashes.Add(host.Rng.StateHash());
        }
        Assert.Equal(100, ticksToBig);
        Assert.All(hashes, hash => Assert.Equal(before.StateHash(), hash));

        // GOTY Plant.cpp:1095 / local 0x45fb70: grow loop completes -> RandRangeFloat(12,15).
        var expectedBigRate = 12f + (float)before.NextFloatRange(3f);
        Assert.Equal(SunProducerComponent.StateBig, sun.State);
        Assert.Equal(2, sun.StateAnimationRateState);
        Assert.Equal(expectedBigRate, sun.StateAnimationRateFps, 5);
        Assert.InRange(sun.StateAnimationRateFps, 12f, 15f);
        Assert.Equal(before.StateHash(), host.Rng.StateHash());

        // The big-idle rate is persistent: the next production ticks must not re-roll it.
        for (var i = 0; i < 10; i++)
            Step(host, sun);
        Assert.Equal(expectedBigRate, sun.StateAnimationRateFps, 5);
    }

    [Fact]
    public void ScaredyShroom_RaiseAndReady_RollsSharedRngOnceEachAtTheOriginalTransitions()
    {
        var host = new RateHost(0x563u);
        var reference = new Mt19937(0x563u);
        var expectedInitialRate = 10f + (float)reference.NextFloatRange(5f);
        var expectedLaunchCounter = reference.NextBelow(151);

        var plant = Spawn(host, "P_14");
        Assert.Equal(0, plant.State);
        Assert.Equal(expectedInitialRate, plant.StateAnimationRateFps, 5);
        Assert.Equal(0, plant.StateAnimationRateState);
        Assert.Equal(expectedLaunchCounter, plant.AttackCooldown);
        Assert.Equal(reference.StateHash(), host.Rng.StateHash());

        host.Threat = true;
        Step(host, plant);
        Assert.Equal(ThreatHideComponent.StateLowering, plant.State);
        Assert.Equal(130, plant.StateTimer);
        // Lowering ticks force mLaunchCounter=mLaunchRate before UpdateShooter decrements it,
        // so no expiry draw can slip into the wait.
        var guard = 0;
        while (plant.State != ThreatHideComponent.StateScared && guard++ < 200)
        {
            Assert.Equal(149, plant.AttackCooldown);
            Step(host, plant);
        }
        Assert.Equal(ThreatHideComponent.StateScared, plant.State);
        Assert.Equal(reference.StateHash(), host.Rng.StateHash());

        host.Threat = false;
        var raiseBefore = host.Rng.Clone();
        Step(host, plant);
        // GOTY 1357 / local 0x460060: SCARED -> RAISING draws RandRangeFloat(7,12) once; the
        // same value feeds StateTimer and the anim_grow body rate.
        var expectedRaiseRate = 7f + (float)raiseBefore.NextFloatRange(5f);
        Assert.Equal(ThreatHideComponent.StateRaising, plant.State);
        Assert.Equal(3, plant.StateAnimationRateState);
        Assert.Equal(expectedRaiseRate, plant.StateAnimationRateFps, 5);
        Assert.InRange(plant.StateAnimationRateFps, 7f, 12f);
        Assert.Equal(Math.Max(1, (int)MathF.Ceiling(10 * 100f / expectedRaiseRate)), plant.StateTimer);
        Assert.Equal(raiseBefore.StateHash(), host.Rng.StateHash());
        var raiseTicks = plant.StateTimer;
        Assert.Equal(149, plant.AttackCooldown);

        for (var k = 1; k < raiseTicks; k++)
        {
            Step(host, plant);
            Assert.Equal(ThreatHideComponent.StateRaising, plant.State);
            Assert.Equal(raiseBefore.StateHash(), host.Rng.StateHash());
        }

        // GOTY 1367: RAISING -> READY draws RandRangeFloat(10,15) for idle. Exactly one token.
        var readyBefore = host.Rng.Clone();
        Step(host, plant);
        var expectedReadyRate = 10f + (float)readyBefore.NextFloatRange(5f);
        Assert.Equal(ThreatHideComponent.StateReady, plant.State);
        Assert.Equal(0, plant.StateAnimationRateState);
        Assert.Equal(expectedReadyRate, plant.StateAnimationRateFps, 5);
        Assert.InRange(plant.StateAnimationRateFps, 10f, 15f);
        Assert.Equal(readyBefore.StateHash(), host.Rng.StateHash());
        Assert.Equal(148, plant.AttackCooldown); // READY tick: no reset, UpdateShooter decrements

        // A second hide/raise cycle consumes one 7..12 and one 10..15 again at the two
        // transition ticks; nothing on the SCARED ticks in between.
        host.Threat = true;
        Step(host, plant);
        Assert.Equal(ThreatHideComponent.StateLowering, plant.State);
        var calmHash = host.Rng.StateHash();
        guard = 0;
        while (plant.State != ThreatHideComponent.StateScared && guard++ < 200)
            Step(host, plant);
        for (var i = 0; i < 10; i++)
            Step(host, plant);
        Assert.Equal(calmHash, host.Rng.StateHash());
        host.Threat = false;
        var secondRaiseRef = host.Rng.Clone();
        Step(host, plant);
        var expectedRaise2 = 7f + (float)secondRaiseRef.NextFloatRange(5f);
        Assert.Equal(ThreatHideComponent.StateRaising, plant.State);
        Assert.Equal(expectedRaise2, plant.StateAnimationRateFps, 5);
        Assert.Equal(secondRaiseRef.StateHash(), host.Rng.StateHash());
        var secondReadyRef = host.Rng.Clone();
        guard = 0;
        while (plant.State != ThreatHideComponent.StateReady && guard++ < 200)
            Step(host, plant);
        var expectedReady2 = 10f + (float)secondReadyRef.NextFloatRange(5f);
        Assert.Equal(ThreatHideComponent.StateReady, plant.State);
        Assert.Equal(0, plant.StateAnimationRateState);
        Assert.Equal(expectedReady2, plant.StateAnimationRateFps, 5);
        Assert.Equal(secondReadyRef.StateHash(), host.Rng.StateHash());
    }

    [Fact]
    public void ScaredyShroom_ShootingClipCompletion_RestoresDefinitionFps_WithoutRngDraw()
    {
        var host = new RateHost(0x564u) { HasTarget = true };
        var plant = Spawn(host, "P_14");
        Assert.Equal(0, plant.State);
        var guard = 0;
        while (!plant.ShotActive && guard++ < 300)
            Step(host, plant);
        Assert.True(plant.ShotActive);
        var shotGuard = 0;
        while (plant.ShotActive && shotGuard++ < 120)
            Step(host, plant);
        Assert.False(plant.ShotActive);
        // GOTY UpdateShooting 3411-3414: PlayIdleAnim(mDefinition->mFPS) restores the
        // definition-FPS idle with no fresh RandRangeFloat roll; presentation sees the -1
        // "definition fps" sentinel.
        Assert.Equal(0, plant.State);
        Assert.Equal(0, plant.StateAnimationRateState);
        Assert.Equal(-1f, plant.StateAnimationRateFps);
        Assert.True(shotGuard > 0);
    }

    [Fact]
    public void PotatoMine_ArmedRate_RollsSharedRngOnceWhenRiseClipCompletes()
    {
        var host = new RateHost(0x565u);
        var seedHash = new Mt19937(0x565u).StateHash();
        var mine = Spawn(host, "P_05");
        // No StateAnimations range for the mine: spawn consumes nothing (PlantInitialize's
        // generic roll is outside O-01; see REPORT residual notes).
        Assert.Equal(seedHash, host.Rng.StateHash());
        Assert.Equal(0f, mine.MineArmedRateFps);

        var guard = 0;
        while (mine.State != ProximityMineComponent.StateRising && guard++ < 2000)
            Step(host, mine);
        Assert.Equal(ProximityMineComponent.StateRising, mine.State);
        Assert.Equal(106, mine.StateTimer);
        Assert.Equal(seedHash, host.Rng.StateHash()); // dirt_rise cue in the bare host draws nothing

        var ticksToArmed = 0;
        while (mine.State != ProximityMineComponent.StateArmed && ticksToArmed < 200)
        {
            Step(host, mine);
            ticksToArmed++;
            if (mine.State != ProximityMineComponent.StateArmed)
                Assert.Equal(seedHash, host.Rng.StateHash());
        }
        // GOTY Plant.cpp:1164 / local 0x45fc70: rise loop completes -> RandRangeFloat(12,15).
        var expected = 12f + (float)new Mt19937(0x565u).NextFloatRange(3f);
        Assert.Equal(106, ticksToArmed);
        Assert.Equal(ProximityMineComponent.StateArmed, mine.State);
        Assert.Equal(expected, mine.MineArmedRateFps, 5);
        Assert.InRange(mine.MineArmedRateFps, 12f, 15f);
        var reference = new Mt19937(0x565u);
        _ = reference.NextFloatRange(3f);
        Assert.Equal(reference.StateHash(), host.Rng.StateHash());
    }

    [Fact]
    public void CherryBomb_FuseRate_RollsSharedRngAtSpawnBeforeTheFuseCue()
    {
        var host = new RateHost(0x566u);
        var reference = new Mt19937(0x566u);
        var expected = 10f + (float)reference.NextFloatRange(5f);

        var cherry = Spawn(host, "P_03");

        Assert.Equal(expected, cherry.FuseAnimationRateFps, 5);
        Assert.InRange(cherry.FuseAnimationRateFps, 10f, 15f);
        Assert.Equal(new[] { "reverse_explosion" }, host.Cues);
        // PlayCue captured the RNG hash after the rate token: the roll precedes the cue draw.
        Assert.Equal(reference.StateHash(), host.LastCueRngHash);
        Assert.Equal(reference.StateHash(), host.Rng.StateHash());
        Assert.Equal(100, cherry.StateTimer);
    }

    [Fact]
    public void PreviewPlants_DoNotConsumeTheSharedRng()
    {
        var cherryHost = new RateHost(0x567u);
        var cherry = Spawn(cherryHost, "P_03", aiEnabled: false, preview: true);
        Assert.Equal(new Mt19937(0x567u).StateHash(), cherryHost.Rng.StateHash());
        Assert.Equal(0f, cherry.FuseAnimationRateFps);
        Assert.Empty(cherryHost.Cues);

        var scaredyHost = new RateHost(0x568u);
        var scaredyReference = new Mt19937(0x568u);
        // Pre-existing ShooterComponent.OnSpawn launch-counter roll only; no PlantInitialize
        // body-rate token is added for a preview.
        _ = scaredyReference.NextBelow(151);
        var scaredy = Spawn(scaredyHost, "P_14", aiEnabled: false, preview: true);
        Assert.Equal(scaredyReference.StateHash(), scaredyHost.Rng.StateHash());
        Assert.Equal(-1f, scaredy.StateAnimationRateFps);
        Assert.Equal(-1, scaredy.StateAnimationRateState);
    }

    [Fact]
    public void WallNut_EatenResume_RollsSharedRngOnlyWhenCountdownReachesZero()
    {
        var host = new RateHost(0x569u);
        var walnut = Spawn(host, "P_04");
        var seedHash = new Mt19937(0x569u).StateHash();
        Assert.Equal(seedHash, host.Rng.StateHash());
        Assert.Equal(-1f, walnut.PlantIdleRateFps);

        // While mRecentlyEatenCountdown > 0 the rate is pinned to 0.1 with zero draws.
        walnut.RecentlyEatenCountdown = 25;
        for (var i = 0; i < 10; i++)
            Step(host, walnut);
        Assert.Equal(15, walnut.RecentlyEatenCountdown);
        Assert.Equal(0.1f, walnut.PlantIdleRateFps, 6);
        Assert.Equal(seedHash, host.Rng.StateHash());

        // Let the countdown reach zero naturally: the draw happens on that exact tick.
        var reference = new Mt19937(0x569u);
        for (var remaining = walnut.RecentlyEatenCountdown; remaining > 0; remaining--)
        {
            Step(host, walnut);
            if (walnut.RecentlyEatenCountdown > 0)
                Assert.Equal(seedHash, host.Rng.StateHash());
        }
        Assert.Equal(0, walnut.RecentlyEatenCountdown);
        // GOTY Plant.cpp:3151-3154 / local 0x464480: rate was < 1.0 -> RandRangeFloat(10,15).
        var expected = 10f + (float)reference.NextFloatRange(5f);
        Assert.Equal(expected, walnut.PlantIdleRateFps, 5);
        Assert.InRange(walnut.PlantIdleRateFps, 10f, 15f);
        Assert.Equal(reference.StateHash(), host.Rng.StateHash());

        // Resumed rate >= 1.0: further ticks never re-roll.
        for (var i = 0; i < 60; i++)
            Step(host, walnut);
        Assert.Equal(expected, walnut.PlantIdleRateFps, 5);
        Assert.Equal(reference.StateHash(), host.Rng.StateHash());

        // Second eat cycle: 0.1 while countdown positive, one fresh 10..15 token on its zero tick.
        walnut.RecentlyEatenCountdown = 25;
        Step(host, walnut);
        Assert.Equal(0.1f, walnut.PlantIdleRateFps, 6);
        Assert.Equal(reference.StateHash(), host.Rng.StateHash());
        for (var k = 0; k < 23; k++)
        {
            Step(host, walnut);
            Assert.Equal(0.1f, walnut.PlantIdleRateFps, 6);
            Assert.Equal(reference.StateHash(), host.Rng.StateHash());
        }
        Step(host, walnut); // countdown 1 -> 0 then resume roll in the same tick
        Assert.Equal(0, walnut.RecentlyEatenCountdown);
        var expectedSecond = 10f + (float)reference.NextFloatRange(5f);
        Assert.Equal(expectedSecond, walnut.PlantIdleRateFps, 5);
        Assert.Equal(reference.StateHash(), host.Rng.StateHash());
    }

    /// <summary>Minimal deterministic IActorHost: only our four plant components' RNG paths matter.</summary>
    private sealed class RateHost : IActorHost
    {
        public RateHost(uint seed) => Rng = new Mt19937(seed);
        public int Tick { get; set; }
        public bool IsNight { get; set; } = true;
        public Mt19937 Rng { get; }
        public bool Threat { get; set; }
        public bool HasTarget { get; set; }
        public ulong? LastCueRngHash { get; private set; }
        public List<string> Cues { get; } = new();
        public List<string> Suns { get; } = new();

        public float GetRowY(int row) => 240f + row * 100f;

        public bool TryGetZombieTarget(ActorInstance actor, out ActorTarget target)
        {
            if (!HasTarget)
            {
                target = default;
                return false;
            }
            target = new ActorTarget(99, ActorId.Zombie(1), actor.X + 320f, actor.Y, actor.Row, 270);
            return true;
        }

        public bool TryGetPlantTarget(ActorInstance actor, out ActorTarget target)
        {
            target = default;
            return false;
        }

        public bool TryGetZombieNearPoint(ActorInstance actor, float centerX, float centerY,
            float radiusPixels, int rowSpan, out ActorTarget target)
        {
            target = default;
            return Threat;
        }

        public void SpawnProjectileRequest(ActorInstance owner, ProjectileDefinition projectile, float x, float y,
            int row, int direction) { }
        public void DamageRequest(ActorInstance source, ActorTarget target, int damage, DamageKind kind) { }
        public void ExplosionRequest(ActorInstance source, int damage, int radiusColumns, int radiusRows) { }
        public void SunRequest(ActorInstance source, int value, float x, float y) => Suns.Add(source.ActorId.Value);
        public void ChompRequest(ActorInstance source, ActorTarget target) { }
        public void ReportActorEvent(in ActorEvent evt) { }

        public void PlayCue(string cue)
        {
            Cues.Add(cue);
            LastCueRngHash = Rng.StateHash();
        }
    }
}
