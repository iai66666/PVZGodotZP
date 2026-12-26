using System;
using System.Collections.Generic;
using System.Linq;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>
/// O-01 / R56-A01-A02: plant body-reanim rates and idle-blink countdowns that used to come from
/// PlantActor's handle-hash local streams now consume the shared board RNG at the original
/// PlantInitialize / UpdateBlink / DoBlink / UpdatePotato call points and are stored on
/// ActorInstance for presentation to read.
/// Local EN 1.0.0.1051 (A) addresses: PlantInitialize 0x45db60 (generic 10..15 rate at
/// ghidra_r21_plantall.txt:837-844, generic blink 400+Rand(400) at :865-866, launch counter
/// :877-890, peanut-family rate override :904-919/:936-957, nut-family blink override :1164-1165),
/// UpdateSunShroom 0x45fb70, UpdatePotato 0x45fc70 (armed rate :2238, armed blink :2252-2253),
/// UpdateScaredyShroom 0x460060, AnimateNuts 0x464480, UpdateBlink 0x464410, DoBlink 0x464230.
/// Every oracle advances an independent Mt19937 with the exact original draws in order
/// (RandRangeFloat(min,max) = one NextFloatRange(max-min) token; Rand(N) = NextBelow(N)), so a
/// token consumed at the wrong tick, in the wrong order or twice fails.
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

    private static float F(float value) => MathF.Round(value, 5);

    // ------------------------------------------------------------ R56-A01: PlantInitialize body rate

    [Fact]
    public void AllBodyReanimPlants_PlantInitialize_DrawsGenericRateBlinkComponentsThenOverride()
    {
        var catalog = Catalog;
        var bodyReanimPlants = catalog.Plants.Where(p => p.Reanim is not null).ToList();
        // W4 4-1: P_25 SEA_SHROOM (already body-reanim) becomes implemented; P_26 PLANTERN
        // gains its body reanim + PlantInitialize rate/blink. r144: P_27 CACTUS gains its body
        // reanim -> the set grows to 27.
        Assert.Equal(49, bodyReanimPlants.Count); // R149 P3b adds Imitater (generic10..15 then override25..30)
        foreach (var def in bodyReanimPlants)
        {
            uint seed = 0x5700u + (uint)def.LegacyIndex;
            var host = new RateHost(seed);
            var reference = new Mt19937(seed);
            var expectedInitial = def.BodyRate!.InitialMinFps + (float)reference.NextFloatRange(def.BodyRate.InitialMaxFps - def.BodyRate.InitialMinFps);
            var expectedBlink = def.Blink!.InitialDelayMinTicks + reference.NextBelow(def.Blink.InitialDelayJitterTicks);
            // Component OnSpawn draws between the generic blink roll and the switch override:
            // shooter / rowAreaAttack mLaunchCounter = Rand(launchRate+1); sunProducer first
            // counter = RandRangeInt(firstMin, firstMax+1) (MakesSun halved launchRate window).
            int? expectedCooldown = null;
            int? expectedStateTimer = null;
            if (def.FindComponent("shooter") is { } shooter && def.Shoot is not null)
                expectedCooldown = reference.NextBelow(shooter.GetInt("launchRate", def.AttackInterval) + 1);
            // r144 P_27 CACTUS: PlantInitialize 190-196 rolls mLaunchCounter = RandRangeInt(0,150)
            // like a shooter, but the two-posture state machine is owned by CactusComponent.
            if (def.FindComponent("cactus") is not null || def.FindComponent("splitpea") is not null || def.FindComponent("starfruit") is not null)
                expectedCooldown = reference.NextBelow(def.AttackInterval + 1);
            // R148 P48: NORMAL CobCannon still consumes launchRate600 RandRangeInt(0,600)
            // in PlantInitialize; its own state machine starts ARMING countdown500.
            if (def.FindComponent("cobCannon") is not null)
            {
                expectedCooldown = reference.NextBelow(def.AttackInterval + 1);
                expectedStateTimer = 500;
            }
            if (def.FindComponent("rowAreaAttack") is { } row)
                expectedCooldown = reference.NextBelow(row.GetInt("launchRate", def.AttackInterval) + 1);
            if (def.FindComponent("marigold") is { } marigold)
            {
                // W5 M8 Marigold: PlantInitialize mLaunchCounter = RandRangeInt(0, mLaunchRate)
                // after the generic rate/blink draws and before the switch override body rate.
                expectedStateTimer = reference.NextRange(marigold.GetInt("initialMinTicks", 0), marigold.GetInt("initialMaxTicks", 2500) + 1);
            }
            if (def.FindComponent("sunProducer") is { } sun)
            {
                var firstMin = Math.Max(1, sun.GetInt("initialMinTicks", 300));
                var firstMax = firstMin;
                if (sun.TryGet("initialMaxTicks", out _))
                    firstMax = Math.Max(firstMin, sun.GetInt("initialMaxTicks", firstMin));
                else if (sun.GetInt("growthTicks", 0) <= 0)
                    firstMax = Math.Max(firstMin, def.AttackInterval / 2);
                expectedStateTimer = reference.NextRange(firstMin, firstMax + 1);
            }
            // W4 4-1 P_26 PLANTERN: mLaunchRate=2500 &gt; 0 but SUBClass NORMAL has no shooter.
            // PlantInitialize 190-196 still consumes RandRangeInt(0, 2500), then the countdown=50.
            int? expectedPlanternLaunchRoll = null;
            if (def.FindComponent("plantern") is not null)
                expectedPlanternLaunchRoll = reference.NextBelow(def.AttackInterval + 1);
            var expectedFinal = expectedInitial;
            if (def.BodyRate.OverrideMinFps is { } omin && def.BodyRate.OverrideMaxFps is { } omax)
                expectedFinal = omin + (float)reference.NextFloatRange(omax - omin);
            else if (def.BodyRate.FixedFps > 0f)
                expectedFinal = def.BodyRate.FixedFps;
            var expectedBlinkFinal = expectedBlink;
            if (def.Blink.InitialOverrideJitterTicks > 0)
                expectedBlinkFinal = def.Blink.InitialOverrideMinTicks + reference.NextBelow(def.Blink.InitialOverrideJitterTicks);
            // r58: PlantInitialize switch tail jitter (P_09 Puff Rand(10)-5/Rand(6)-3,
            // P_10 Sun-shroom Rand(10)-5/Rand(10)-5), X draw then Y draw, after the component
            // OnSpawn counter and after any override above.
            var expectedX = 200f;
            var expectedY = 277f;
            if (def.PlantInitializeJitter is { } jitter)
            {
                if (jitter.XRandomRange > 0) expectedX += jitter.XOffset + reference.NextBelow(jitter.XRandomRange);
                if (jitter.YRandomRange > 0) expectedY += jitter.YOffset + reference.NextBelow(jitter.YRandomRange);
            }

            var actor = Spawn(host, def.Id);

            Assert.True(actor.PlantInitializeRateFps >= 10f && actor.PlantInitializeRateFps <= 15f, def.Id);
            Assert.Equal(F(expectedInitial), F(actor.PlantInitializeRateFps));
            Assert.Equal(F(expectedFinal), F(actor.BodyAnimationRateFps));
            Assert.Equal(expectedBlinkFinal, actor.PlantBlink!.Countdown);
            Assert.Equal(expectedX, actor.X);
            Assert.Equal(expectedY, actor.Y);
            if (expectedCooldown is { } cooldown)
                Assert.True(cooldown == actor.AttackCooldown, $"{def.Id} expected cooldown {cooldown}, got {actor.AttackCooldown}");
            if (expectedStateTimer is { } timer)
                Assert.True(timer == actor.StateTimer, $"{def.Id} expected StateTimer {timer}, got {actor.StateTimer}");
            if (expectedPlanternLaunchRoll is not null)
                Assert.Equal(50, actor.StateTimer); // plantern initialCountdown, roll is consumed-only
            Assert.Equal(reference.StateHash(), host.Rng.StateHash());
        }

        // No non-reanim plant consumes the body-reanim PlantInitialize tokens.
        foreach (var def in catalog.Plants.Where(p => p.Reanim is null).Take(8))
        {
            var host = new RateHost(0x57A0u);
            var actor = Spawn(host, def.Id);
            Assert.Equal(0f, actor.PlantInitializeRateFps);
            Assert.Equal(0f, actor.BodyAnimationRateFps);
            Assert.Null(actor.PlantBlink);
            Assert.Equal(new Mt19937(0x57A0u).StateHash(), host.Rng.StateHash());
        }
    }

    [Fact]
    public void Peashooter_PlantInitialize_ConsumesBlinkAndLaunchBeforeThe150To200Override()
    {
        var host = new RateHost(0x5701u);
        var reference = new Mt19937(0x5701u);
        var expectedGeneric = 10f + (float)reference.NextFloatRange(5f);
        var expectedBlink = 400 + reference.NextBelow(400);
        var expectedCounter = reference.NextBelow(151);
        var expectedOverride = 15f + (float)reference.NextFloatRange(5f);
        var pea = Spawn(host, "P_01");

        Assert.Equal(F(expectedGeneric), F(pea.PlantInitializeRateFps));
        Assert.Equal(F(expectedOverride), F(pea.BodyAnimationRateFps));
        Assert.InRange(pea.BodyAnimationRateFps, 15f, 20f);
        Assert.Equal(expectedBlink, pea.PlantBlink!.Countdown);
        Assert.Equal(expectedCounter, pea.AttackCooldown);
        Assert.Equal(reference.StateHash(), host.Rng.StateHash());
    }

    // ------------------------------------------------------------ R56-A02: shared blink countdown

    [Fact]
    public void Sunflower_PlantInitialize_GenericRateBlinkThenFirstProductionCounter()
    {
        var host = new RateHost(0x5702u);
        var reference = new Mt19937(0x5702u);
        var expectedInitial = 10f + (float)reference.NextFloatRange(5f);
        var expectedBlink = 400 + reference.NextBelow(400);
        var expectedFirstCounter = reference.NextRange(300, 1251);
        var sun = Spawn(host, "P_02");

        Assert.Equal(F(expectedInitial), F(sun.PlantInitializeRateFps));
        Assert.Equal(F(expectedInitial), F(sun.BodyAnimationRateFps));
        Assert.Equal(expectedBlink, sun.PlantBlink!.Countdown);
        Assert.Equal(expectedFirstCounter, sun.StateTimer);
        Assert.Equal(-1f, sun.StateAnimationRateFps);
        Assert.Equal(reference.StateHash(), host.Rng.StateHash());

        // Suppress the production counter so this test isolates the generic UpdateBlink/DoBlink
        // 400+Rand(400) pre-roll. r58: Sunflower declares one anim_blink clip (3 frames) and
        // clipRoll=0: the original default AttachBlinkAnim branch starts that clip WITHOUT any
        // extra RNG draw, so the shared stream differs from the countdown-only r57 probe by zero tokens.
        sun.StateTimer = 1_000_000;
        var countdown = sun.PlantBlink.Countdown;
        var quietHash = host.Rng.StateHash();
        for (var tick = 1; tick < countdown; tick++)
        {
            Step(host, sun);
            Assert.Equal(countdown - tick, sun.PlantBlink.Countdown);
            Assert.Equal(quietHash, host.Rng.StateHash());
            Assert.False(sun.PlantBlink.Active);
        }
        var beforeRoll = host.Rng.Clone();
        var expectedNext = 400 + beforeRoll.NextBelow(400);
        Step(host, sun); // awake countdown reaches zero -> DoBlink pre-roll on the shared board RNG
        Assert.Equal(expectedNext, sun.PlantBlink.Countdown);
        Assert.Equal(beforeRoll.StateHash(), host.Rng.StateHash());
        Assert.True(sun.PlantBlink.Active); // r58: visible anim_blink clip now starts deterministically
        Assert.Equal(1, sun.PlantBlink.StartedBlinks);
        Assert.Equal("anim_blink", sun.PlantBlink.ActiveAnimation);
        Assert.Equal(3, sun.PlantBlink.ActiveFrames);
        Assert.Equal(20, sun.PlantBlink.ActiveDurationTicks); // ceil(3 / 15 fps * 100 Hz)

        // Sleeping freezes the countdown (Plant::UpdateBlink returns after Active progress).
        sun.Sleeping = true;
        var frozen = sun.PlantBlink.Countdown;
        var frozenHash = host.Rng.StateHash();
        for (var i = 0; i < 40; i++)
        {
            Step(host, sun);
            Assert.Equal(frozen, sun.PlantBlink.Countdown);
            Assert.Equal(frozenHash, host.Rng.StateHash());
        }
    }

    [Fact]
    public void Wallnut_PlantInitialize_GenericBlinkThenNutOverride_AndDoBlinkDrawsPreRollRepeatHit()
    {
        var host = new RateHost(0x5704u);
        var reference = new Mt19937(0x5704u);
        var expectedInitial = 10f + (float)reference.NextFloatRange(5f);
        var genericBlink = 400 + reference.NextBelow(400);
        var expectedOverride = 1000 + reference.NextBelow(1000);
        var walnut = Spawn(host, "P_04");

        Assert.Equal(F(expectedInitial), F(walnut.PlantInitializeRateFps));
        Assert.Equal(F(expectedInitial), F(walnut.BodyAnimationRateFps));
        Assert.Equal(expectedOverride, walnut.PlantBlink!.Countdown); // generic draw consumed but overwritten
        Assert.InRange(genericBlink, 400, 799);
        Assert.Equal(reference.StateHash(), host.Rng.StateHash());
        Assert.Equal(-1f, walnut.PlantIdleRateFps);

        // Quiet ticks count down; the clip-hit and next countdown are drawn when it reaches zero.
        for (var tick = 1; tick < expectedOverride; tick++)
        {
            Step(host, walnut);
            Assert.Equal(expectedOverride - tick, walnut.PlantBlink.Countdown);
            Assert.False(walnut.PlantBlink.Active);
            Assert.Equal(reference.StateHash(), host.Rng.StateHash());
        }
        var beforeBlink = reference.Clone();
        var preRoll = 400 + beforeBlink.NextBelow(400);
        Assert.InRange(preRoll, 400, 799);
        var expectedRepeat = 1000 + beforeBlink.NextBelow(1000);
        var hit = beforeBlink.NextBelow(10);
        var expectedAnimation = hit < 1 ? "anim_blink_twitch" : hit < 7 ? "anim_blink_twice" : "anim_blink_thrice";
        Step(host, walnut);
        Assert.True(walnut.PlantBlink.Active);
        Assert.Equal(expectedAnimation, walnut.PlantBlink.ActiveAnimation);
        Assert.Equal(expectedRepeat, walnut.PlantBlink.Countdown);
        Assert.Equal(1, walnut.PlantBlink.StartedBlinks);
        Assert.Equal(beforeBlink.StateHash(), host.Rng.StateHash());

        var duration = walnut.PlantBlink.ActiveDurationTicks;
        Assert.Equal((int)MathF.Ceiling(walnut.PlantBlink.ActiveFrames * 100f / 15f), duration);
        var hashDuringClip = host.Rng.StateHash();
        var repeatAtFire = walnut.PlantBlink.Countdown;
        for (var i = 1; i < duration; i++)
        {
            Step(host, walnut);
            Assert.True(walnut.PlantBlink.Active);
            Assert.Equal(i, walnut.PlantBlink.ActiveElapsedTicks);
            Assert.Equal(hashDuringClip, host.Rng.StateHash());
        }
        Step(host, walnut);
        Assert.False(walnut.PlantBlink.Active);
        Assert.Equal(1, walnut.PlantBlink.CompletedBlinks);
        Assert.Equal(repeatAtFire - duration, walnut.PlantBlink.Countdown);
    }

    [Fact]
    public void Wallnut_DoBlink_WhileShooting_DrawsOnlyTheUnconditionalPreRoll()
    {
        var host = new RateHost(0x5706u);
        var walnut = Spawn(host, "P_04");
        walnut.ShotActive = true;
        walnut.PlantBlink!.Countdown = 1;
        var before = host.Rng.Clone();
        var expectedPreRoll = 400 + before.NextBelow(400);
        Step(host, walnut);
        Assert.False(walnut.PlantBlink.Active);
        Assert.Equal(expectedPreRoll, walnut.PlantBlink.Countdown);
        Assert.Equal(before.StateHash(), host.Rng.StateHash()); // no repeat override, no clip hit draw
        Assert.Equal(0, walnut.PlantBlink.StartedBlinks);

        // Same tick with no shooting guard: pre-roll + nut override + weighted clip selection.
        walnut.ShotActive = false;
        walnut.PlantBlink.Countdown = 1;
        var before2 = host.Rng.Clone();
        _ = 400 + before2.NextBelow(400);
        var expectedRepeat = 1000 + before2.NextBelow(1000);
        _ = before2.NextBelow(10);
        Step(host, walnut);
        Assert.True(walnut.PlantBlink.Active);
        Assert.Equal(expectedRepeat, walnut.PlantBlink.Countdown);
        Assert.Equal(before2.StateHash(), host.Rng.StateHash());
    }

    [Fact]
    public void PotatoMine_PlantInitialize_GenericRateBlinkThenFixed12_AndArmedRollsArmThen4000Blink()
    {
        var host = new RateHost(0x5705u);
        var reference = new Mt19937(0x5705u);
        var rate0 = 10f + (float)reference.NextFloatRange(5f);
        var blinkCd = 400 + reference.NextBelow(400);
        var mine = Spawn(host, "P_05");
        Assert.Equal(F(rate0), F(mine.PlantInitializeRateFps));
        Assert.Equal(12f, mine.BodyAnimationRateFps); // switch constant, no extra draw
        Assert.Equal(blinkCd, mine.PlantBlink!.Countdown);
        Assert.Equal(0f, mine.MineArmedRateFps);
        Assert.Equal(0, mine.State);
        Assert.Equal(1500, mine.StateTimer);
        Assert.Equal(reference.StateHash(), host.Rng.StateHash());

        // Complete independent tick oracle: every awake tick decrements the countdown; at zero
        // DoBlink's pre-roll 400+Rand(400) is unconditional, also while the mine is buried or
        // rising (the armed-state guard runs AFTER that draw). On the rise-complete tick
        // UpdatePotato draws the armed rate 12..15 first and then the armed blink 400+Rand(4000).
        var expectedArmed = 0f;
        var armedTicks = 0;
        var guard = 0;
        while (mine.State != ProximityMineComponent.StateArmed && guard++ < 3000)
        {
            armedTicks++;
            var willArm = mine.State == ProximityMineComponent.StateRising && mine.StateTimer == 1;
            host.Tick++;
            ActorSimulation.Step(mine, host);
            if (willArm)
            {
                expectedArmed = 12f + (float)reference.NextFloatRange(3f);
                blinkCd = 400 + reference.NextBelow(4000);
            }
            // Same tick continues into UpdateBlink: decrement (or pre-roll at zero). On the
            // arming tick this simply decrements the freshly rolled 400+Rand(4000) countdown.
            if (blinkCd > 0)
            {
                blinkCd--;
                if (blinkCd == 0)
                    blinkCd = 400 + reference.NextBelow(400);
            }
            Assert.Equal(blinkCd, mine.PlantBlink.Countdown);
            Assert.Equal(reference.StateHash(), host.Rng.StateHash());
            if (willArm)
                Assert.Equal(ProximityMineComponent.StateArmed, mine.State);
        }
        Assert.Equal(1606, armedTicks);
        Assert.Equal(F(expectedArmed), F(mine.MineArmedRateFps));
        Assert.InRange(mine.MineArmedRateFps, 12f, 15f);

        // Once armed the tick continues into UpdateBlink: the fresh 400+Rand(4000) countdown is
        // decremented by one on the same tick (zero draws from UpdateBlink itself).
        Assert.InRange(mine.PlantBlink.Countdown, 399, 4398);
    }

    [Fact]
    public void WallNut_EatenResume_RollsSharedRngOnlyWhenCountdownReachesZero()
    {
        var host = new RateHost(0x569u);
        var reference = new Mt19937(0x569u);
        var rate0 = 10f + (float)reference.NextFloatRange(5f);
        _ = 400 + reference.NextBelow(400);
        _ = 1000 + reference.NextBelow(1000);
        var walnut = Spawn(host, "P_04");
        var spawnHash = reference.StateHash();
        Assert.Equal(spawnHash, host.Rng.StateHash());
        Assert.Equal(F(rate0), F(walnut.PlantInitializeRateFps));
        Assert.Equal(-1f, walnut.PlantIdleRateFps);

        // While mRecentlyEatenCountdown > 0 the rate is pinned to 0.1 with zero draws.
        walnut.RecentlyEatenCountdown = 25;
        for (var i = 0; i < 10; i++)
            Step(host, walnut);
        Assert.Equal(15, walnut.RecentlyEatenCountdown);
        Assert.Equal(0.1f, walnut.PlantIdleRateFps, 6);
        Assert.Equal(spawnHash, host.Rng.StateHash());

        // Let the countdown reach zero naturally: the draw happens on that exact tick, from
        // AnimateNuts BEFORE the same tick's blink countdown decrement.
        var reference2 = host.Rng.Clone();
        for (var remaining = walnut.RecentlyEatenCountdown; remaining > 0; remaining--)
            Step(host, walnut);
        Assert.Equal(0, walnut.RecentlyEatenCountdown);
        // GOTY Plant.cpp:3151-3154 / local 0x464480: rate was < 1.0 -> RandRangeFloat(10,15).
        var expected = 10f + (float)reference2.NextFloatRange(5f);
        Assert.Equal(expected, walnut.PlantIdleRateFps, 5);
        Assert.InRange(walnut.PlantIdleRateFps, 10f, 15f);
        Assert.Equal(reference2.StateHash(), host.Rng.StateHash());

        // Resumed rate >= 1.0: further quiet ticks never re-roll (blink countdown >= 1000 minus
        // elapsed < 200 ticks is still counting down silently here).
        for (var i = 0; i < 60; i++)
            Step(host, walnut);
        Assert.Equal(expected, walnut.PlantIdleRateFps, 5);
        Assert.Equal(reference2.StateHash(), host.Rng.StateHash());

        // Second eat cycle: 0.1 while countdown positive, one fresh 10..15 token on its zero tick.
        walnut.RecentlyEatenCountdown = 25;
        Step(host, walnut);
        Assert.Equal(0.1f, walnut.PlantIdleRateFps, 6);
        for (var k = 0; k < 23; k++)
            Step(host, walnut);
        var beforeResume2 = host.Rng.Clone();
        Step(host, walnut); // countdown 1 -> 0 then resume roll in the same tick
        Assert.Equal(0, walnut.RecentlyEatenCountdown);
        var expectedSecond = 10f + (float)beforeResume2.NextFloatRange(5f);
        Assert.Equal(expectedSecond, walnut.PlantIdleRateFps, 5);
        Assert.Equal(beforeResume2.StateHash(), host.Rng.StateHash());
    }

    // ------------------------------------------------------------ existing r56 transition rolls (now with blink order)

    [Fact]
    public void SunShroom_BigIdleRate_RollsSharedRngExactlyWhenGrowClipCompletes()
    {
        var host = new RateHost(0x562u);
        var reference = new Mt19937(0x562u);
        var expectedInitial = 10f + (float)reference.NextFloatRange(5f);
        var expectedBlink = 400 + reference.NextBelow(400);
        var expectedFirstCounter = reference.NextRange(300, 1251);
        // r58: Sun-shroom PlantInitialize switch tail jitter: X Rand(10)-5 then Y Rand(10)-5.
        var expectedJitterX = reference.NextBelow(10) - 5;
        var expectedJitterY = reference.NextBelow(10) - 5;
        var sun = Spawn(host, "P_10");
        Assert.Equal(0, sun.State);
        Assert.Equal(0, sun.StateAnimationRateState);
        Assert.Equal(expectedInitial, sun.StateAnimationRateFps, 5);
        Assert.Equal(expectedInitial, sun.BodyAnimationRateFps, 5);
        Assert.Equal(expectedBlink, sun.PlantBlink!.Countdown);
        Assert.Equal(expectedFirstCounter, sun.StateTimer);
        Assert.Equal(200f + expectedJitterX, sun.X);
        Assert.Equal(277f + expectedJitterY, sun.Y);
        Assert.Equal(reference.StateHash(), host.Rng.StateHash());

        var guard = 0;
        while (sun.State != SunProducerComponent.StateGrowing && guard++ < 14000)
            Step(host, sun);
        Assert.Equal(SunProducerComponent.StateGrowing, sun.State);
        Assert.Equal(100, sun.GetComponent<SunProducerComponent>()!.GrowAnimationTicks);

        // GROWING does not run the production RNG; the only shared draws in the 100 grow ticks
        // are the periodic generic blink pre-rolls (400+Rand(400)) at the bottom of each tick.
        var growBefore = host.Rng.Clone();
        var growBlink = sun.PlantBlink.Countdown;
        var ticksToBig = 0;
        var expectedBigRate = 0f;
        while (sun.State != SunProducerComponent.StateBig && ticksToBig < 200)
        {
            ticksToBig++;
            if (ticksToBig == 100)
            {
                // GOTY Plant.cpp:1095 / local 0x45fb70: grow loop completes -> RandRangeFloat(12,15)
                // as the FIRST draw of this tick (component tick before UpdateBlink).
                expectedBigRate = 12f + (float)growBefore.NextFloatRange(3f);
            }
            Step(host, sun);
            if (growBlink > 0)
            {
                growBlink--;
                if (growBlink == 0)
                    growBlink = 400 + growBefore.NextBelow(400);
            }
            Assert.Equal(growBlink, sun.PlantBlink.Countdown);
            Assert.Equal(growBefore.StateHash(), host.Rng.StateHash());
        }
        Assert.Equal(100, ticksToBig);
        Assert.Equal(SunProducerComponent.StateBig, sun.State);
        Assert.Equal(2, sun.StateAnimationRateState);
        Assert.Equal(expectedBigRate, sun.StateAnimationRateFps, 5);
        Assert.InRange(sun.StateAnimationRateFps, 12f, 15f);
        Assert.Equal(growBefore.StateHash(), host.Rng.StateHash());

        // The big-idle rate is persistent: later ticks/blink rolls never rewrite it.
        var storedAtBig = sun.StateAnimationRateFps;
        for (var i = 0; i < 10; i++)
            Step(host, sun);
        Assert.Equal(storedAtBig, sun.StateAnimationRateFps, 5);
    }

    [Fact]
    public void ScaredyShroom_RaiseAndReady_RollsSharedRngOnceEachAtTheOriginalTransitions()
    {
        var host = new RateHost(0x563u);
        var reference = new Mt19937(0x563u);
        var expectedInitialRate = 10f + (float)reference.NextFloatRange(5f);
        var expectedBlink = 400 + reference.NextBelow(400);
        var expectedLaunchCounter = reference.NextBelow(151);

        var plant = Spawn(host, "P_14");
        Assert.Equal(0, plant.State);
        Assert.Equal(expectedInitialRate, plant.StateAnimationRateFps, 5);
        Assert.Equal(expectedInitialRate, plant.BodyAnimationRateFps, 5);
        Assert.Equal(0, plant.StateAnimationRateState);
        Assert.Equal(expectedBlink, plant.PlantBlink!.Countdown);
        Assert.Equal(expectedLaunchCounter, plant.AttackCooldown);
        Assert.Equal(reference.StateHash(), host.Rng.StateHash());

        host.Threat = true;
        Step(host, plant);
        Assert.Equal(ThreatHideComponent.StateLowering, plant.State);
        Assert.Equal(130, plant.StateTimer);
        // Lowering ticks force mLaunchCounter=mLaunchRate before UpdateShooter decrements it,
        // so no expiry draw can slip into the wait. The initial blink countdown is >= 400 and
        // the whole hide/raise cycle below stays under 300 ticks, so no blink draw is due.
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
        // transition ticks; nothing on the SCARED ticks in between (still inside the initial
        // blink window).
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
    public void CherryBomb_FuseRate_IsGenericPlantInitializeRate_ThenBlink_ThenFuseCue()
    {
        var host = new RateHost(0x566u);
        var reference = new Mt19937(0x566u);
        var expectedRate = 10f + (float)reference.NextFloatRange(5f);
        _ = 400 + reference.NextBelow(400);

        var cherry = Spawn(host, "P_03");

        Assert.Equal(expectedRate, cherry.PlantInitializeRateFps, 5);
        Assert.Equal(expectedRate, cherry.BodyAnimationRateFps, 5);
        Assert.Equal(expectedRate, cherry.FuseAnimationRateFps, 5);
        Assert.InRange(cherry.FuseAnimationRateFps, 10f, 15f);
        Assert.Equal(new[] { "reverse_explosion" }, host.Cues);
        // PlayCue captured the RNG hash after the generic rate + generic blink tokens and
        // before the cue draw: the old fuse-local duplicate rate roll is gone.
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
        Assert.Equal(0f, cherry.BodyAnimationRateFps);
        Assert.Null(cherry.PlantBlink);
        Assert.Empty(cherryHost.Cues);

        var scaredyHost = new RateHost(0x568u);
        var scaredyReference = new Mt19937(0x568u);
        // Pre-existing ShooterComponent.OnSpawn launch-counter roll only; no PlantInitialize
        // body-rate or blink-countdown token is added for a preview.
        _ = scaredyReference.NextBelow(151);
        var scaredy = Spawn(scaredyHost, "P_14", aiEnabled: false, preview: true);
        Assert.Equal(scaredyReference.StateHash(), scaredyHost.Rng.StateHash());
        Assert.Equal(-1f, scaredy.StateAnimationRateFps);
        Assert.Equal(-1, scaredy.StateAnimationRateState);
        Assert.Null(scaredy.PlantBlink);
    }

    /// <summary>Minimal deterministic IActorHost: only the plant components' RNG paths matter.</summary>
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
