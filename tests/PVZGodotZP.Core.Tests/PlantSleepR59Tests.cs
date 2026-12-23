using System;
using System.Collections.Generic;
using System.Linq;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>
/// r59 / R57-A04: Plant::SetSleeping (GOTY Plant.cpp:533-603; local EN FUN_0045e860).
/// Daytime PlantInitialize for nocturnal plants calls SetSleeping(true) AFTER the body rate
/// and generic blink draws and BEFORE component OnSpawn launch/first-sun counters and the
/// switch-tail Puff/Sun jitter. It consumes exactly two shared-board-RNG floats:
///   REANIM_SLEEPING animRate = RandRangeFloat(6,8), mAnimTime = RandRangeFloat(0,0.9).
/// Night boards never sleep: their previous draw order must stay byte-for-byte equivalent.
/// Every oracle below advances an independent Mt19937 in the source order.
/// </summary>
public class PlantSleepR59Tests
{
    private static ActorCatalog Catalog => ActorCatalog.LoadEmbedded();

    private static readonly string[] ImplementedNocturnal =
        { "P_09", "P_10", "P_11", "P_13", "P_14", "P_15", "P_16" };

    private static int DrawDelay(int minTicks, int jitterTicks, Mt19937 rng) =>
        jitterTicks > 0 ? Math.Max(0, minTicks) + rng.NextBelow(jitterTicks) : Math.Max(0, minTicks);

    /// <summary>Mirror the data-declared component OnSpawn rolls (launch counter / MakesSun first timer).</summary>
    private static int ExpectedOnSpawnRoll(ActorDefinition definition, Mt19937 rng)
    {
        var value = -1;
        foreach (var component in definition.Components)
        {
            if (component.Type is "shooter" or "rowAreaAttack")
            {
                var launchRate = Math.Max(1, component.GetInt("launchRate", definition.AttackInterval));
                value = rng.NextBelow(launchRate + 1);
            }
            else if (component.Type == "sunProducer")
            {
                var min = Math.Max(1, component.GetInt("initialMinTicks", 300));
                var max = Math.Max(min, component.GetInt("initialMaxTicks", 2500));
                value = rng.NextRange(min, max + 1);
            }
        }
        return value;
    }

    private static float ExpectedInitialRate(ActorDefinition definition, Mt19937 rng)
    {
        if (definition.BodyRate is not { } rate)
            return 0f;
        var min = MathF.Max(0f, rate.InitialMinFps);
        var max = MathF.Max(min, rate.InitialMaxFps);
        return min + (float)rng.NextFloatRange(max - min);
    }

    [Fact]
    public void Data_AllTenOriginalNocturnalPlants_DeclareNocturnalAndSleepContract()
    {
        var catalog = Catalog;
        var nocturnal = catalog.Plants.Where(p => p.Nocturnal).Select(p => p.Id).OrderBy(id => id).ToArray();
        Assert.Equal(new[] { "P_09", "P_10", "P_11", "P_13", "P_14", "P_15", "P_16", "P_25", "P_32", "P_43" }, nocturnal);
        foreach (var id in nocturnal)
        {
            var plant = catalog.Get(id);
            var sleep = Assert.IsType<PlantSleepDefinition>(plant.PlantSleep);
            Assert.Equal("anim_sleep", sleep.SleepAnimation);
            Assert.Equal("anim_idle", sleep.IdleAnimation);
            Assert.Equal("Z", sleep.SleepReanim);
            Assert.Equal("anim_all", sleep.SleepReanimAnimation);
            Assert.Equal(2, sleep.ReanimZOffset);
            Assert.Equal((6f, 8f), (sleep.ReanimRateMinFps, sleep.ReanimRateMaxFps));
            Assert.Equal((0f, 0.9f), (sleep.ReanimStartTimeMin, sleep.ReanimStartTimeMax));
            Assert.True(sleep.HasSleepTrack);
            Assert.Equal(1f, sleep.NoSleepTrackRateFps);
            Assert.Equal(2f, sleep.WakeRateThresholdFps);
            Assert.Equal((10f, 15f), (sleep.WakeRateMinFps, sleep.WakeRateMaxFps));
        }
        // GOTY Plant.cpp:541-548 / EN FUN_0045e860: base (+50,+40), Fume +12 X, Scaredy -20 Y, Gloom -12 Y.
        Assert.Equal((50f, 40f), (catalog.Get("P_09").PlantSleep!.ReanimOffsetX, catalog.Get("P_09").PlantSleep!.ReanimOffsetY));
        Assert.Equal((62f, 40f), (catalog.Get("P_11").PlantSleep!.ReanimOffsetX, catalog.Get("P_11").PlantSleep!.ReanimOffsetY));
        Assert.Equal((50f, 20f), (catalog.Get("P_14").PlantSleep!.ReanimOffsetX, catalog.Get("P_14").PlantSleep!.ReanimOffsetY));
        Assert.Equal((50f, 28f), (catalog.Get("P_43").PlantSleep!.ReanimOffsetX, catalog.Get("P_43").PlantSleep!.ReanimOffsetY));
        // Only the original nocturnal list is flagged; Grave Buster and all day plants are not.
        Assert.False(catalog.Get("P_12").Nocturnal);
        Assert.All(catalog.Plants.Where(p => !nocturnal.Contains(p.Id)), p =>
        {
            Assert.False(p.Nocturnal);
            Assert.Null(p.PlantSleep);
        });
    }

    [Fact]
    public void DaySpawn_AllImplementedNocturnalPlants_SleepTwoFloatsAfterBlinkBeforeLaunchAndJitter()
    {
        for (var index = 0; index < ImplementedNocturnal.Length; index++)
        {
            var id = ImplementedNocturnal[index];
            var seed = 0x59A100u + (uint)index * 0x101u;
            var host = new NullActorHost(seed) { IsNight = false };
            var reference = new Mt19937(seed);
            var definition = Catalog.Get(id);
            var expectedInitialRate = ExpectedInitialRate(definition, reference);
            var expectedBlink = definition.Blink is { } blink ? DrawDelay(blink.InitialDelayMinTicks, blink.InitialDelayJitterTicks, reference) : -1;
            var sleep = definition.PlantSleep!;
            var expectedSleepMin = sleep.ReanimRateMinFps;
            var expectedSleepRate = sleep.ReanimRateMinFps + (float)reference.NextFloatRange(sleep.ReanimRateMaxFps - sleep.ReanimRateMinFps);
            var expectedSleepStart = sleep.ReanimStartTimeMin + (float)reference.NextFloatRange(sleep.ReanimStartTimeMax - sleep.ReanimStartTimeMin);
            var expectedOnSpawn = ExpectedOnSpawnRoll(definition, reference);
            var expectedFinalRate = expectedInitialRate;
            if (definition.BodyRate is { } bodyRate && bodyRate.OverrideMinFps is { } overrideMin && bodyRate.OverrideMaxFps is { } overrideMax)
                expectedFinalRate = overrideMin + (float)reference.NextFloatRange(Math.Max(0f, overrideMax - overrideMin));
            else if (definition.BodyRate is { FixedFps: > 0f } fixedRate)
                expectedFinalRate = fixedRate.FixedFps;
            if (definition.Blink is { } blinkOverride &&
                (blinkOverride.InitialOverrideJitterTicks > 0 || blinkOverride.InitialOverrideMinTicks > 0))
                expectedBlink = DrawDelay(blinkOverride.InitialOverrideMinTicks, blinkOverride.InitialOverrideJitterTicks, reference);
            var expectedX = 200f;
            var expectedY = 277f;
            if (definition.PlantInitializeJitter is { } jitter)
            {
                if (jitter.XRandomRange > 0) expectedX += jitter.XOffset + reference.NextBelow(jitter.XRandomRange);
                if (jitter.YRandomRange > 0) expectedY += jitter.YOffset + reference.NextBelow(jitter.YRandomRange);
            }
            host.Advance();
            var plant = ActorSimulation.Spawn(Catalog, definition, 1, 200f, 277f, 2, 2, true, host);
            Assert.True(plant.Sleeping, id);
            Assert.Equal(expectedInitialRate, plant.PlantInitializeRateFps, 5);
            Assert.Equal(expectedFinalRate, plant.BodyAnimationRateFps, 5);
            Assert.Equal(expectedBlink, plant.PlantBlink?.Countdown ?? -1);
            Assert.Equal(expectedSleepRate, plant.SleepAnimationRateFps, 5);
            Assert.InRange(plant.SleepAnimationRateFps, 6f, 8f);
            Assert.True(plant.SleepAnimationRateFps >= expectedSleepMin);
            Assert.Equal(expectedSleepStart, plant.SleepAnimationStartTime, 5);
            Assert.InRange(plant.SleepAnimationStartTime, 0f, 0.9f);
            // The Zzz origin uses the pre-jitter position sampled when SetSleeping ran.
            Assert.Equal(200f + sleep.ReanimOffsetX, plant.SleepReanimX);
            Assert.Equal(277f + sleep.ReanimOffsetY, plant.SleepReanimY);
            Assert.Equal(expectedX, plant.X);
            Assert.Equal(expectedY, plant.Y);
            if (expectedOnSpawn >= 0)
            {
                if (definition.FindComponent("sunProducer") is not null)
                    Assert.Equal(expectedOnSpawn, plant.StateTimer);
                else
                    Assert.Equal(expectedOnSpawn, plant.AttackCooldown);
            }
            Assert.Equal(reference.StateHash(), host.Rng.StateHash());
            Assert.Empty(host.Cues);
            Assert.Equal(0, plant.AgeTicks);
        }
    }

    [Fact]
    public void PuffAndSun_JitterAfterSleep_KeepsZzzOriginAtPreJitterSetSleepingPosition()
    {
        var puffHost = new NullActorHost(0x59A201u) { IsNight = false };
        var puffRef = new Mt19937(0x59A201u);
        _ = puffRef.NextFloatRange(5f);
        _ = puffRef.NextBelow(400);
        _ = puffRef.NextFloatRange(2f);
        _ = puffRef.NextFloatRange(0.9f);
        _ = puffRef.NextBelow(151);
        var puffDx = puffRef.NextBelow(10) - 5;
        var puffDy = puffRef.NextBelow(6) - 3;
        var puff = ActorSimulation.Spawn(Catalog, Catalog.Get("P_09"), 1, 120f, 300f, 0, 2, true, puffHost);
        Assert.Equal(120f + puffDx, puff.X);
        Assert.Equal(300f + puffDy, puff.Y);
        Assert.Equal(170f, puff.SleepReanimX);
        Assert.Equal(340f, puff.SleepReanimY);
        Assert.Equal(puffRef.StateHash(), puffHost.Rng.StateHash());

        var sunHost = new NullActorHost(0x59A202u) { IsNight = false };
        var sunRef = new Mt19937(0x59A202u);
        _ = sunRef.NextFloatRange(5f);
        _ = sunRef.NextBelow(400);
        _ = sunRef.NextFloatRange(2f);
        _ = sunRef.NextFloatRange(0.9f);
        _ = sunRef.NextRange(300, 1251);
        var sunDx = sunRef.NextBelow(10) - 5;
        var sunDy = sunRef.NextBelow(10) - 5;
        var sun = ActorSimulation.Spawn(Catalog, Catalog.Get("P_10"), 1, 120f, 300f, 0, 2, true, sunHost);
        Assert.Equal(120f + sunDx, sun.X);
        Assert.Equal(300f + sunDy, sun.Y);
        Assert.Equal(170f, sun.SleepReanimX);
        Assert.Equal(340f, sun.SleepReanimY);
        Assert.Equal(sunRef.StateHash(), sunHost.Rng.StateHash());
    }

    [Fact]
    public void NightSpawn_AllNocturnalPlants_ConsumeNoSleepFloats_AndKeepOriginalStream()
    {
        var allNocturnal = Catalog.Plants.Where(p => p.Nocturnal).Select(p => p.Id).ToArray();
        Assert.Equal(10, allNocturnal.Length);
        for (var index = 0; index < allNocturnal.Length; index++)
        {
            var id = allNocturnal[index];
            var seed = 0x59B000u + (uint)index * 0x103u;
            var host = new NullActorHost(seed) { IsNight = true };
            var reference = new Mt19937(seed);
            var definition = Catalog.Get(id);
            var expectedInitialRate = ExpectedInitialRate(definition, reference);
            var expectedBlink = definition.Blink is { } blink ? DrawDelay(blink.InitialDelayMinTicks, blink.InitialDelayJitterTicks, reference) : -1;
            var expectedOnSpawn = ExpectedOnSpawnRoll(definition, reference);
            var expectedFinalRate = expectedInitialRate;
            if (definition.BodyRate is { } bodyRate && bodyRate.OverrideMinFps is { } overrideMin && bodyRate.OverrideMaxFps is { } overrideMax)
                expectedFinalRate = overrideMin + (float)reference.NextFloatRange(Math.Max(0f, overrideMax - overrideMin));
            else if (definition.BodyRate is { FixedFps: > 0f } fixedRate)
                expectedFinalRate = fixedRate.FixedFps;
            if (definition.Blink is { } blinkOverride &&
                (blinkOverride.InitialOverrideJitterTicks > 0 || blinkOverride.InitialOverrideMinTicks > 0))
                expectedBlink = DrawDelay(blinkOverride.InitialOverrideMinTicks, blinkOverride.InitialOverrideJitterTicks, reference);
            var expectedX = 200f; var expectedY = 277f;
            if (definition.PlantInitializeJitter is { } jitter)
            {
                if (jitter.XRandomRange > 0) expectedX += jitter.XOffset + reference.NextBelow(jitter.XRandomRange);
                if (jitter.YRandomRange > 0) expectedY += jitter.YOffset + reference.NextBelow(jitter.YRandomRange);
            }
            host.Advance();
            var plant = ActorSimulation.Spawn(Catalog, definition, 1, 200f, 277f, 2, 2, true, host);
            Assert.False(plant.Sleeping, id);
            Assert.Equal(0f, plant.SleepAnimationRateFps);
            Assert.Equal(0f, plant.SleepAnimationStartTime);
            Assert.Equal(0f, plant.SleepReanimX);
            Assert.Equal(0f, plant.SleepReanimY);
            Assert.Equal(expectedInitialRate, plant.PlantInitializeRateFps, 5);
            Assert.Equal(expectedFinalRate, plant.BodyAnimationRateFps, 5);
            Assert.Equal(expectedBlink, plant.PlantBlink?.Countdown ?? -1);
            Assert.Equal(expectedX, plant.X);
            Assert.Equal(expectedY, plant.Y);
            if (expectedOnSpawn >= 0)
            {
                if (definition.FindComponent("sunProducer") is not null)
                    Assert.Equal(expectedOnSpawn, plant.StateTimer);
                else
                    Assert.Equal(expectedOnSpawn, plant.AttackCooldown);
            }
            Assert.Equal(reference.StateHash(), host.Rng.StateHash());
        }
    }

    [Fact]
    public void Preview_NocturnalPlant_DoesNotSleepOrDrawSleepFloats()
    {
        var host = new NullActorHost(0x59C001u) { IsNight = false };
        var reference = new Mt19937(0x59C001u);
        _ = reference.NextBelow(151); // P_09 shooter OnSpawn still rolls for a preview
        host.Advance();
        var preview = ActorSimulation.Spawn(Catalog, Catalog.Get("P_09"), 1, 200f, 277f, 2, 2, false, host, isPreview: true);
        Assert.False(preview.Sleeping);
        Assert.Equal(0f, preview.SleepAnimationRateFps);
        Assert.Equal(0f, preview.SleepReanimX);
        Assert.Equal(reference.StateHash(), host.Rng.StateHash());
    }

    [Fact]
    public void DaySleep_FreezesBehaviorAndBlink_ConsumesNoDraws_UntilExplicitWake()
    {
        var sleepers = new[] { "P_09", "P_10", "P_11", "P_13", "P_14", "P_15", "P_16" };
        for (var index = 0; index < sleepers.Length; index++)
        {
            var id = sleepers[index];
            var host = new NullActorHost(0x59C100u + (uint)index * 17u) { IsNight = false };
            host.Advance();
            var plant = ActorSimulation.Spawn(Catalog, Catalog.Get(id), 1, 200f, 277f, 2, 2, true, host);
            var spawnHash = host.Rng.StateHash();
            // SetSleeping(true) when already asleep (mIsAsleep == theIsAsleep) draws nothing.
            Assert.False(PlantSleepRules.SetSleeping(plant, true, host), id);
            Assert.Equal(spawnHash, host.Rng.StateHash());
            var blink = plant.PlantBlink?.Countdown ?? -1;
            var cooldown = plant.AttackCooldown;
            var timer = plant.StateTimer;
            var state = plant.State;
            for (var tick = 0; tick < 40; tick++)
            {
                host.Advance();
                ActorSimulation.Step(plant, host);
            }
            Assert.True(plant.Sleeping, id);
            Assert.Equal(spawnHash, host.Rng.StateHash());
            Assert.Equal(blink, plant.PlantBlink?.Countdown ?? -1);
            Assert.Equal(cooldown, plant.AttackCooldown);
            Assert.Equal(timer, plant.StateTimer);
            Assert.Equal(state, plant.State);
            Assert.Equal(40, plant.AgeTicks);
            Assert.True(PlantSleepRules.SetSleeping(plant, false, host), id);
            // All implemented nocturnal bodies declare anim_sleep, so the rolled rate stays
            // >= 10 fps and SetSleeping(false)'s < 2 fps conditional roll must not happen.
            Assert.False(plant.Sleeping);
            Assert.Equal(0f, plant.SleepAnimationRateFps);
            Assert.Equal(spawnHash, host.Rng.StateHash());
            Assert.False(PlantSleepRules.SetSleeping(plant, false, host)); // idempotent, no draw
            Assert.Equal(spawnHash, host.Rng.StateHash());
            host.Advance();
            ActorSimulation.Step(plant, host);
            if (blink > 0) Assert.Equal(blink - 1, plant.PlantBlink?.Countdown ?? -1);
            if (cooldown > 0) Assert.Equal(cooldown - 1, plant.AttackCooldown);
        }
    }

    [Fact]
    public void Wake_BodyWithoutSleepTrack_PinsRateOne_ThenRolls10to15OnceOnWake()
    {
        var definition = new ActorDefinition
        {
            Id = "P_99", Kind = ActorKind.Plant, Health = 300,
            Nocturnal = true,
            Reanim = new ReanimVisualDefinition { Body = "Dummy" },
            BodyRate = new PlantBodyRateDefinition { InitialMinFps = 10f, InitialMaxFps = 15f },
            PlantSleep = new PlantSleepDefinition { HasSleepTrack = false, NoSleepTrackRateFps = 1f },
        };
        const uint seed = 0x59C201u;
        var host = new NullActorHost(seed) { IsNight = false };
        var reference = new Mt19937(seed);
        var initialRate = ExpectedInitialRate(definition, reference);
        var sleepRate = 6f + (float)reference.NextFloatRange(2f);
        var sleepStart = (float)reference.NextFloatRange(0.9f);
        host.Advance();
        var plant = ActorSimulation.Spawn(Catalog, definition, 1, 0f, 0f, 0, 0, true, host);
        Assert.True(plant.Sleeping);
        Assert.Equal(initialRate, plant.PlantInitializeRateFps, 5);
        // Plant::SetSleeping else branch: no anim_sleep track pins mAnimRate=1.0.
        Assert.Equal(1f, plant.BodyAnimationRateFps);
        Assert.Equal(sleepRate, plant.SleepAnimationRateFps, 5);
        Assert.Equal(sleepStart, plant.SleepAnimationStartTime, 5);
        Assert.Equal(reference.StateHash(), host.Rng.StateHash());

        var expectedWakeRate = 10f + (float)reference.NextFloatRange(5f);
        Assert.True(PlantSleepRules.SetSleeping(plant, false, host));
        Assert.Equal(expectedWakeRate, plant.BodyAnimationRateFps, 5);
        Assert.InRange(plant.BodyAnimationRateFps, 10f, 15f);
        Assert.Equal(reference.StateHash(), host.Rng.StateHash());
        // Repeated SetSleeping(false) hits mIsAsleep == target and draws nothing.
        Assert.False(PlantSleepRules.SetSleeping(plant, false, host));
        Assert.Equal(reference.StateHash(), host.Rng.StateHash());

        // Waking outside in-play mode does not re-roll (GOTY condition includes IsInPlay()).
        var host2 = new NullActorHost(seed) { IsNight = false };
        var plant2 = ActorSimulation.Spawn(Catalog, definition, 1, 0f, 0f, 0, 0, true, host2);
        plant2.BodyAnimationRateFps = 1f;
        var beforeNotInPlay = host2.Rng.Clone();
        Assert.True(PlantSleepRules.SetSleeping(plant2, false, host2.Rng, inPlay: false));
        Assert.False(plant2.Sleeping);
        Assert.Equal(1f, plant2.BodyAnimationRateFps);
        Assert.Equal(beforeNotInPlay.StateHash(), host2.Rng.StateHash());
    }

    [Fact]
    public void SleepingPlant_DamageEatRemoveDeath_DoesNotWakeOrConsumeSleepDraws()
    {
        const uint seed = 0x59C301u;
        var host = new NullActorHost(seed) { IsNight = false };
        host.Advance();
        var puff = ActorSimulation.Spawn(Catalog, Catalog.Get("P_09"), 1, 200f, 277f, 2, 2, true, host);
        var hash = host.Rng.StateHash();
        Assert.True(puff.Sleeping);
        Assert.False(ActorSimulation.ApplyDamage(puff, 20, DamageKind.Normal, host));
        Assert.Equal(280, puff.Health);
        Assert.True(puff.Sleeping);
        Assert.Equal(hash, host.Rng.StateHash());
        Assert.False(ActorSimulation.ApplyDamage(puff, 4, DamageKind.Eaten, host));
        Assert.Equal(276, puff.Health);
        Assert.True(puff.Sleeping);
        Assert.Equal(50, puff.RecentlyEatenCountdown);
        Assert.Equal(hash, host.Rng.StateHash());
        // Shovel: Board::MouseDownWithTool calls Plant::Die. No wake/sleep draw.
        ActorSimulation.Remove(puff, host);
        Assert.True(puff.RemoveRequested);
        Assert.True(puff.Sleeping);
        Assert.Equal(hash, host.Rng.StateHash());
        // NotOnGround (mDead) guard: a dead plant cannot be woken and consumes no wake roll.
        Assert.False(PlantSleepRules.SetSleeping(puff, false, host));
        Assert.True(puff.Sleeping);
        Assert.Equal(hash, host.Rng.StateHash());

        var host2 = new NullActorHost(seed + 1) { IsNight = false };
        host2.Advance();
        var dying = ActorSimulation.Spawn(Catalog, Catalog.Get("P_09"), 2, 200f, 277f, 2, 2, true, host2);
        var hash2 = host2.Rng.StateHash();
        Assert.True(ActorSimulation.ApplyDamage(dying, 300, DamageKind.Eaten, host2));
        Assert.True(dying.RemoveRequested);
        Assert.True(dying.Sleeping);
        Assert.Equal(hash2, host2.Rng.StateHash());
        Assert.False(PlantSleepRules.SetSleeping(dying, false, host2));
        Assert.Equal(hash2, host2.Rng.StateHash());
    }

    [Fact]
    public void SleepingHypno_RejectsCharm_AfterExplicitWakeCharmWorks()
    {
        var host = new NullActorHost(0x59C401u) { IsNight = false };
        host.Advance();
        var hypno = ActorSimulation.Spawn(Catalog, Catalog.Get("P_13"), 1, 120f, 240f, 2, 2, true, host);
        var zombie = ActorSimulation.Spawn(Catalog, Catalog.Get("Z_01"), 2, 200f, 240f, 2, 2, true, host);
        var hash = host.Rng.StateHash();
        Assert.True(hypno.Sleeping);
        Assert.False(ActorSimulation.Charm(hypno, zombie, host));
        Assert.True(hypno.IsAlive);
        Assert.False(zombie.MindControlled);
        Assert.Empty(host.Cues);
        Assert.Equal(hash, host.Rng.StateHash());

        Assert.True(PlantSleepRules.WakeUp(hypno, host));
        Assert.False(hypno.Sleeping);
        Assert.Equal(hash, host.Rng.StateHash()); // body rate 10..15: no wake re-roll
        Assert.True(ActorSimulation.Charm(hypno, zombie, host));
        Assert.True(hypno.RemoveRequested);
        Assert.True(zombie.MindControlled);
        Assert.Contains("floop", host.Cues);
        Assert.Contains("mindcontrolled", host.Cues);
        Assert.Equal(hash, host.Rng.StateHash());
    }

    [Fact]
    public void SleepingIceAndDoom_StayDormant_ThenWakeStartsTheirSpecial()
    {
        var specials = new[] { "P_15", "P_16" };
        for (var index = 0; index < specials.Length; index++)
        {
            var id = specials[index];
            var host = new NullActorHost(0x59C500u + (uint)index) { IsNight = false };
            host.Advance();
            var plant = ActorSimulation.Spawn(Catalog, Catalog.Get(id), 1, 200f, 277f, 2, 2, true, host);
            var hash = host.Rng.StateHash();
            Assert.True(plant.Sleeping);
            for (var i = 0; i < 120; i++) { host.Advance(); ActorSimulation.Step(plant, host); }
            Assert.True(plant.IsAlive && plant.Sleeping);
            Assert.Equal(0, plant.State);
            Assert.Equal(0, plant.StateTimer);
            Assert.Equal(hash, host.Rng.StateHash());
            Assert.DoesNotContain("frozen", host.Cues);
            Assert.DoesNotContain("reverse_explosion", host.Cues);
            Assert.True(PlantSleepRules.SetSleeping(plant, false, host));
            host.Advance();
            ActorSimulation.Step(plant, host);
            Assert.False(plant.Sleeping);
            Assert.Equal(1, plant.State);
            Assert.InRange(plant.StateTimer, 98, 99); // set delay 100 then decremented this tick
        }
    }

    [Fact]
    public void DaySpawn_DataOnlyNocturnalPlants_StillConsumeTheTwoFloatSleepContract()
    {
        // r116 3-10: P_25 SEA_SHROOM gained presentation-only award reanim/bodyRate/blink metadata
        // (still dataOnly). The no-body-reanim dataOnly nocturnal plants left are P_32 PLANTERN and
        // P_43 but their generic body-rate/blink contract is covered by PlantRateRngR56/BlinkClipsR58.
        var ids = new[] { "P_43" }; // r155: P_32 MAGNET_SHROOM implemented; P_43 GLOOM_SHROOM is the remaining DataOnly nocturnal bodyless plant
        for (var index = 0; index < ids.Length; index++)
        {
            var id = ids[index];
            var definition = Catalog.Get(id);
            Assert.Equal(ActorImplementationStatus.DataOnly, definition.Status);
            var seed = 0x59C600u + (uint)index;
            var host = new NullActorHost(seed) { IsNight = false };
            var reference = new Mt19937(seed);
            var sleep = definition.PlantSleep!;
            var expectedRate = sleep.ReanimRateMinFps + (float)reference.NextFloatRange(sleep.ReanimRateMaxFps - sleep.ReanimRateMinFps);
            var expectedStart = sleep.ReanimStartTimeMin + (float)reference.NextFloatRange(sleep.ReanimStartTimeMax - sleep.ReanimStartTimeMin);
            host.Advance();
            var plant = ActorSimulation.Spawn(Catalog, definition, 1, 200f, 277f, 2, 2, true, host);
            Assert.True(plant.Sleeping, id);
            Assert.Equal(expectedRate, plant.SleepAnimationRateFps, 5);
            Assert.Equal(expectedStart, plant.SleepAnimationStartTime, 5);
            Assert.Equal(200f + sleep.ReanimOffsetX, plant.SleepReanimX);
            Assert.Equal(277f + sleep.ReanimOffsetY, plant.SleepReanimY);
            Assert.Equal(0f, plant.BodyAnimationRateFps);
            Assert.Null(plant.PlantBlink);
            Assert.Equal(reference.StateHash(), host.Rng.StateHash());
        }
    }
}
