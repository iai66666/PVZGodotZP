using System;
using System.Collections.Generic;
using System.Linq;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>
/// Original critical HP / death / limb-drop contract for Z_01 (r3-critical-death).
/// A evidence: Zombie::UpdateDamageStates @0x52A470, DropArm @0x529EF0,
/// DropHead @0x529A30, PlayDeathAnim @0x533240, Update fade @0x52AFB0.
/// </summary>
public class ZombieCriticalDeathTests
{
    private static ActorCatalog Catalog => ActorCatalog.LoadEmbedded();

    [Fact]
    public void Z01_ToZ07_CarrySourceDamageAndDeathContracts_OnlyThoseOptIn()
    {
        var catalog = Catalog;
        var zombie = catalog.GetZombie(0);

        var damage = Assert.IsType<DamageStateDefinition>(zombie.DamageStates);
        Assert.Equal(2, damage.ArmNumerator);
        Assert.Equal(3, damage.ArmDenominator);
        Assert.Equal(1, damage.HeadNumerator);
        Assert.Equal(3, damage.HeadDenominator);
        Assert.Equal("anim_head1", damage.HeadTrack);
        Assert.Contains("anim_head", damage.HeadHidePrefixes);
        Assert.Contains("anim_hair", damage.HeadHidePrefixes);
        Assert.Contains("anim_tongue", damage.HeadHidePrefixes);
        Assert.Equal("IMAGE_REANIM_ZOMBIE_OUTERARM_UPPER2", damage.ArmUpperImage);
        Assert.Equal("zombie_died", damage.SoundCue);
        Assert.NotNull(damage.HeadParticle);
        Assert.Equal(180, damage.HeadParticle!.DurationTicks);
        Assert.Equal(90f, damage.HeadParticle.GroundOffsetY);
        Assert.Equal(0.17f, damage.HeadParticle.GravityPerTick, 3);
        Assert.Equal(3.3f, damage.HeadParticle.LaunchSpeed, 3);
        Assert.NotNull(damage.ArmParticle);
        Assert.Equal(60, damage.ArmParticle!.DurationTicks);
        Assert.Equal(60f, damage.ArmParticle.GroundOffsetY);

        var death = Assert.IsType<DeathDefinition>(zombie.Death);
        Assert.Equal("anim_death", death.Animation);
        Assert.Equal(39, death.AnimationFrames);
        Assert.Equal("anim_death2", death.AlternativeAnimation);
        Assert.Equal(33, death.AlternativeAnimationFrames);
        // A evidence: PlayDeathAnim overrides the 12 fps clip rate with 24..30 fps;
        // death2 is chosen 50% of the time; after the clip holds, mZombieFade=100 ticks
        // and the draw alpha is clamp(255*fade/10).
        Assert.Equal(50, death.AlternativeThreshold);
        Assert.Equal(24f, death.RateMin);
        Assert.Equal(30f, death.RateMax);
        Assert.Equal(100, death.HoldTicks);
        Assert.Equal(10, death.FadeAlphaTicks);

        // r21-flag: FLAG_ZOMBIE opts into the same critical-damage/death contract
        // (Zombie::UpdateDamageStates is shared; flag adds DropFlag and the damaged-flag art).
        // r24-cone: CONEHEAD_ZOMBIE (Z_02) also shares the ordinary zombie body contract;
        // its helmet thresholds are separate (armorAppearance) and never replace these.
        // r24/S15-110: BUCKETHEAD (Z_03) and POLE_VAULTING (Z_05) also opt into the ordinary
        // body contract (their own particles/tracks are data in DamageStates). Remaining 28 unchanged.
        // r80 newspaper: Z_06 also opts into the shared body contract with its own
        // Zombie_paper arm tracks/particle images and the 36-frame anim_death timeline.
        // r87 screen door: Z_07 uses the ordinary Zombie body reanim (39/33-frame anim_death),
        // so it carries the same body damage/death contract as Z_01; only its armor rows differ.
        Assert.NotNull(catalog.GetZombie(1).DamageStates);
        Assert.NotNull(catalog.GetZombie(1).Death);
        Assert.NotNull(catalog.Get("Z_02").DamageStates);
        Assert.NotNull(catalog.Get("Z_02").Death);
        Assert.NotNull(catalog.Get("Z_02").MowerSquash);
        Assert.NotNull(catalog.Get("Z_03").DamageStates);
        Assert.NotNull(catalog.Get("Z_03").Death);
        Assert.NotNull(catalog.Get("Z_03").MowerSquash);
        Assert.NotNull(catalog.Get("Z_05").DamageStates);
        Assert.NotNull(catalog.Get("Z_05").Death);
        Assert.NotNull(catalog.Get("Z_05").MowerSquash);
        Assert.NotNull(catalog.Get("Z_06").DamageStates);
        Assert.NotNull(catalog.Get("Z_06").Death);
        // R20/R9-M01: Z_06 now carries the same source generic LawnMoweredZombie
        // mowerSquash overlay as Z_01 (8 frames, 101 updates, 51 ticks), not the old fallback.
        Assert.NotNull(catalog.Get("Z_06").MowerSquash);
        Assert.Equal(8, catalog.Get("Z_06").MowerSquash!.Frames.Count);
        Assert.Equal(51, catalog.Get("Z_06").MowerSquash!.DurationTicks);
        Assert.NotNull(catalog.Get("Z_07").DamageStates);
        Assert.NotNull(catalog.Get("Z_07").Death);
        Assert.Equal("Zombie", catalog.Get("Z_07").Reanim!.Body);
        Assert.Equal(39, catalog.Get("Z_07").Death!.AnimationFrames);
        Assert.Equal(33, catalog.Get("Z_07").Death!.AlternativeAnimationFrames);
        // r92: all playable-zombie rows opt in. Football is the 18f fixed-24fps clip;
        // Dancer/Backup are the 35f anim_death clips with their own dancer limb data.
        Assert.NotNull(catalog.Get("Z_08").DamageStates);
        Assert.NotNull(catalog.Get("Z_08").Death);
        Assert.Equal(18, catalog.Get("Z_08").Death!.AnimationFrames);
        Assert.Equal("Zombie_football", catalog.Get("Z_08").Reanim!.Body);
        Assert.NotNull(catalog.Get("Z_09").DamageStates);
        Assert.NotNull(catalog.Get("Z_09").Death);
        Assert.Equal(35, catalog.Get("Z_09").Death!.AnimationFrames);
        Assert.NotNull(catalog.Get("Z_10").DamageStates);
        Assert.NotNull(catalog.Get("Z_10").Death);
        Assert.Equal(35, catalog.Get("Z_10").Death!.AnimationFrames);
        // r116 3-3 Z_12 SNORKEL: 35-frame anim_death at fixed 14fps (Zombie.cpp:8991-8994, no
        // anim_death2); damageStates use the snorkel arm tracks/head particles. Walking and
        // INTO_POOL deaths take the DieNoLoot branch before any clip (8923-8927).
        Assert.NotNull(catalog.Get("Z_12").DamageStates);
        Assert.NotNull(catalog.Get("Z_12").Death);
        Assert.NotNull(catalog.Get("Z_12").MowerSquash);
        Assert.Equal(35, catalog.Get("Z_12").Death!.AnimationFrames);
        Assert.Equal(0, catalog.Get("Z_12").Death!.AlternativeAnimationFrames);
        Assert.Equal(14f, catalog.Get("Z_12").Death!.RateMin);
        Assert.Equal(14f, catalog.Get("Z_12").Death!.RateMax);
        Assert.Equal("Zombie_snorkle", catalog.Get("Z_12").Reanim!.Body);
        Assert.Equal("Zombie_snorkle_outerarm_upper", catalog.Get("Z_12").DamageStates!.ArmUpperTrack);
        Assert.Equal("IMAGE_REANIM_ZOMBIE_SNORKLE_OUTERARM_UPPER2", catalog.Get("Z_12").DamageStates!.ArmUpperImage);
        // r116 3-6 Z_14: post-crash walkers use the generic 24..30fps anim_death (32 frames,
        // r122: crashed Bobsled walkers DO use the generic critical-damage contract; DropArm/
        // DropHead have bobsled-specific image overrides (Zombie.cpp:3604-3607, 3770-3773,
        // 3856-3858). The damageStates block is data on Z_14 now.
        var bobsledDamage = Assert.IsType<DamageStateDefinition>(catalog.Get("Z_14").DamageStates);
        Assert.Equal("Zombie_dolphinrider_outerarm_upper", bobsledDamage.ArmUpperTrack);
        Assert.Equal("IMAGE_REANIM_ZOMBIE_BOBSLED_OUTERARM_UPPER2", bobsledDamage.ArmUpperImage);
        Assert.Equal("particles/ZombieBobsledHead.png", bobsledDamage.HeadParticle!.Image);
        Assert.Equal("reanim/Zombie_bobsled_outerarm_hand.png", bobsledDamage.ArmParticle!.Image);
        Assert.NotNull(catalog.Get("Z_14").Death);
        Assert.Equal(32, catalog.Get("Z_14").Death!.AnimationFrames);
        Assert.Equal(0.81f, catalog.Get("Z_14").Death!.FallingSoundTime);
        // r116 3-8 Z_15 DOLPHIN_RIDER: generic 24..30fps anim_death (39 frames), damageStates
        // with the dolphin arm image override; only WALKING_IN_POOL reaches the death clip.
        Assert.NotNull(catalog.Get("Z_15").DamageStates);
        Assert.NotNull(catalog.Get("Z_15").Death);
        Assert.Equal(39, catalog.Get("Z_15").Death!.AnimationFrames);
        Assert.Equal(24f, catalog.Get("Z_15").Death!.RateMin);
        Assert.Equal(30f, catalog.Get("Z_15").Death!.RateMax);
        Assert.Equal("Zombie_dolphinrider", catalog.Get("Z_15").Reanim!.Body);
        Assert.Equal("Zombie_dolphinrider_outerarm_upper", catalog.Get("Z_15").DamageStates!.ArmUpperTrack);
        Assert.Equal("IMAGE_REANIM_ZOMBIE_DOLPHINRIDER_OUTERARM_UPPER2", catalog.Get("Z_15").DamageStates!.ArmUpperImage);
        // W4 4-1 Z_16 JACK: generic critical thresholds with jackbox-specific arm image/track.
        Assert.NotNull(catalog.Get("Z_16").DamageStates);
        Assert.NotNull(catalog.Get("Z_16").Death);
        Assert.Equal(23, catalog.Get("Z_16").Death!.AnimationFrames);
        Assert.Equal(0.64f, catalog.Get("Z_16").Death!.FallingSoundTime);
        Assert.Equal("Zombie_jackbox_outerarm_lower", catalog.Get("Z_16").DamageStates!.ArmUpperTrack);
        Assert.Equal("IMAGE_REANIM_ZOMBIE_JACKBOX_OUTERARM_LOWER2", catalog.Get("Z_16").DamageStates!.ArmUpperImage);
        Assert.Equal("particles/ZombieJackboxArm.png", catalog.Get("Z_16").DamageStates!.ArmParticle!.Image);
        // W5 M3 R106/R128 Z_22 LADDER: generic arm/head critical thresholds opt in and the
        // ordinary source death timeline is now modelled (anim_death36, 24..30fps, unconditional
        // Rand100 still drawn though no anim_death2/water clip exists; normal hold100/fade10).
        var ladderDamage = catalog.Get("Z_22").DamageStates;
        Assert.NotNull(ladderDamage);
        Assert.Equal("Zombie_ladder_outerarm_upper", ladderDamage!.ArmUpperTrack);
        Assert.Equal("anim_head1", ladderDamage.HeadTrack);
        var ladderDeath = Assert.IsType<DeathDefinition>(catalog.Get("Z_22").Death);
        Assert.Equal("anim_death", ladderDeath.Animation);
        Assert.Equal(36, ladderDeath.AnimationFrames);
        Assert.Equal(string.Empty, ladderDeath.AlternativeAnimation);
        Assert.Equal(0, ladderDeath.AlternativeAnimationFrames);
        Assert.Equal(string.Empty, ladderDeath.WaterAnimation);
        Assert.Equal(24f, ladderDeath.RateMin);
        Assert.Equal(30f, ladderDeath.RateMax);
        Assert.Equal(100, ladderDeath.HoldTicks);
        Assert.Equal(10, ladderDeath.PoolHoldTicks);
        Assert.Equal(10, ladderDeath.FadeAlphaTicks);
        Assert.Equal("zombie_falling", ladderDeath.FallingSoundCue);
        Assert.Equal(0.62f, ladderDeath.FallingSoundTime);
        Assert.All(catalog.Zombies.Where(other => other.Id is not ("Z_01" or "Z_02" or "Z_03" or "Z_04" or "Z_05" or "Z_06" or "Z_07" or "Z_08" or "Z_09" or "Z_10" or "Z_12" or "Z_14" or "Z_15" or "Z_16" or "Z_17" or "Z_18" or "Z_19" or "Z_20" or "Z_22")), other =>
        {
            Assert.Null(other.DamageStates);
            Assert.Null(other.Death);
        });
    }

    [Fact]
    public void CriticalThresholds_DropArmThenHead_WithLimbsPopCue()
    {
        var catalog = Catalog;
        var zombie = catalog.GetZombie(0);
        var host = new RecordingHost(20261214);
        var actor = ActorSimulation.Spawn(catalog, zombie, 1, 700f, 280f, 2, 0, true, host);

        Assert.False(ActorSimulation.ApplyDamage(actor, 91, DamageKind.Normal, host));
        Assert.Equal(179, actor.Health);
        Assert.True(actor.ArmDropped);
        Assert.False(actor.HeadDropped);
        Assert.Single(host.Events, e => e.Type == ActorEventType.ArmDropped);
        Assert.DoesNotContain(host.Events, e => e.Type == ActorEventType.HeadDropped);
        Assert.Single(host.Cues);
        Assert.Equal("zombie_died", host.Cues[0]);

        Assert.False(ActorSimulation.ApplyDamage(actor, 90, DamageKind.Normal, host));
        Assert.Equal(89, actor.Health);
        Assert.True(actor.HeadDropped);
        Assert.Single(host.Events, e => e.Type == ActorEventType.HeadDropped);
        Assert.Equal(2, host.Cues.Count);
        Assert.Equal("zombie_died", host.Cues[1]);

        Assert.True(ActorSimulation.ApplyDamage(actor, 89, DamageKind.Normal, host));
        Assert.Equal(0, actor.Health);
        Assert.Equal(ActorPhase.Dying, actor.Phase);
        Assert.True(actor.DeathStarted);
        Assert.Equal(ActorEventType.Died, host.Events[^1].Type);
    }

    [Fact]
    public void SingleLethalHit_DropsHeadButNotArm()
    {
        var catalog = Catalog;
        var zombie = catalog.GetZombie(0);
        var host = new RecordingHost(11);
        var actor = ActorSimulation.Spawn(catalog, zombie, 1, 700f, 280f, 2, 0, true, host);

        Assert.True(ActorSimulation.ApplyDamage(actor, 2000, DamageKind.Explosion, host));
        Assert.True(actor.HeadDropped);
        Assert.False(actor.ArmDropped);
        Assert.Equal(0, actor.Health);
        Assert.Equal(ActorPhase.Dying, actor.Phase);
        Assert.Single(host.Cues);
    }

    [Fact]
    public void ThresholdsAreStrictlyBelowTwoThirdsAndOneThird()
    {
        var catalog = Catalog;
        var zombie = catalog.GetZombie(0);
        var host = new RecordingHost(12);
        var actor = ActorSimulation.Spawn(catalog, zombie, 1, 700f, 280f, 2, 0, true, host);

        ActorSimulation.ApplyDamage(actor, 90, DamageKind.Normal, host); // 180 == 2/3 * 270
        Assert.Equal(180, actor.Health);
        Assert.False(actor.ArmDropped);
        Assert.False(actor.HeadDropped);

        ActorSimulation.ApplyDamage(actor, 90, DamageKind.Normal, host); // 90 == 1/3 * 270
        Assert.Equal(90, actor.Health);
        Assert.True(actor.ArmDropped); // 90 < 180
        Assert.False(actor.HeadDropped); // 90 is not < 90

        ActorSimulation.ApplyDamage(actor, 1, DamageKind.Normal, host); // 89 < 90
        Assert.Equal(89, actor.Health);
        Assert.True(actor.HeadDropped);
    }

    [Theory]
    [InlineData(30)]
    [InlineData(60)]
    [InlineData(144)]
    public void DeathTimeline_HasSameTicksAtEveryRenderRate(int fps)
    {
        var catalog = Catalog;
        var zombie = catalog.GetZombie(0);
        var host = new RecordingHost(99);
        var actor = ActorSimulation.Spawn(catalog, zombie, 1, 700f, 280f, 2, 0, true, host);
        ActorSimulation.ApplyDamage(actor, 2000, DamageKind.Explosion, host);

        var death = zombie.Death!;
        var expectedAnimTicks = (int)Math.Ceiling(
            death.FramesFor(actor.DeathAnimation) / (double)actor.DeathRateFps * 100d);
        Assert.Equal(expectedAnimTicks, actor.DeathAnimationTicks);

        var clock = new ActorFrameClock();
        var frames = 0;
        var fadeStartStep = -1;
        var removedStep = -1;
        var fade99 = -1;
        var fade10 = -1;
        var fade5 = -1;
        var fade1 = -1;
        var step = 0;

        // Render cadence must not affect the fixed 100 Hz actor ticks.
        while (removedStep < 0 && frames < fps * 8)
        {
            var ticks = clock.Advance(1d / fps);
            for (var i = 0; i < ticks; i++)
            {
                step++;
                host.Tick = step;
                ActorSimulation.Step(actor, host);
                if (actor.CorpseFade >= 0 && fadeStartStep < 0)
                {
                    fadeStartStep = step;
                    fade99 = actor.CorpseFade;
                }
                if (actor.CorpseFade == 10) fade10 = step;
                if (actor.CorpseFade == 5) fade5 = step;
                if (actor.CorpseFade == 1) fade1 = step;
                if (actor.RemoveRequested)
                {
                    removedStep = step;
                    break;
                }
            }
            frames++;
        }

        Assert.True(fadeStartStep > 0, "death fade never started");
        // R129 source UpdateDeath-before-UpdateReanim: loopCount is observed on the next tick.
        Assert.Equal(expectedAnimTicks + 1, fadeStartStep);
        var expectedRemoved = death.HoldTicks <= 0 ? fadeStartStep : fadeStartStep + death.HoldTicks - 1;
        Assert.Equal(expectedRemoved, removedStep);
        if (death.HoldTicks > 0)
        {
            Assert.Equal(99, fade99);
            Assert.True(fade10 > 0 && fade5 > fade10 && fade1 > fade5);
        }
        Assert.Equal(ActorPhase.Dead, actor.Phase);
        Assert.Equal(1, host.Events.Count(e => e.Type == ActorEventType.Removed));
    }

    [Fact]
    public void Z01_DeathFallingSound_ContractMatchesLocalUpdateDeath()
    {
        var death = Catalog.GetZombie(0).Death!;
        Assert.Equal("zombie_falling", death.FallingSoundCue);
        Assert.Equal(0.77f, death.FallingSoundTime, 3);
        Assert.Equal(0.71f, death.AlternativeFallingSoundTime, 3);
        Assert.Equal(0.788f, death.SuperLongFallingSoundTime, 3);
        Assert.Equal(0.77f, death.FallingSoundTimeFor("anim_death"), 3);
        Assert.Equal(0.71f, death.FallingSoundTimeFor("anim_death2"), 3);
        Assert.Equal(0.788f, death.FallingSoundTimeFor("anim_superlongdeath"), 3);
    }

    [Theory]
    [InlineData(30)]
    [InlineData(60)]
    public void DeathFallingCue_FiresOnceAtNormalizedFallTime_AtEveryRenderRate(int fps)
    {
        foreach (var expectedAnimation in new[] { "anim_death", "anim_death2" })
        {
            var seed = FindSeedForDeathAnimation(expectedAnimation);
            var host = new RecordingHost(seed);
            var actor = ActorSimulation.Spawn(Catalog, Catalog.GetZombie(0), 1, 700f, 280f, 2, 0, true, host);
            ActorSimulation.ApplyDamage(actor, 2000, DamageKind.Explosion, host);
            Assert.Equal(expectedAnimation, actor.DeathAnimation);
            Assert.False(actor.FallingSoundTriggered);
            Assert.DoesNotContain("zombie_falling", host.Cues);

            var death = actor.Definition.Death!;
            var threshold = death.FallingSoundTimeFor(expectedAnimation);
            var clock = new ActorFrameClock();
            var step = 0;
            var fallStep = -1;
            var lastAtFall = 0f;
            var currentAtFall = 0f;
            var frames = 0;
            while (!actor.RemoveRequested && frames < fps * 8)
            {
                var ticks = clock.Advance(1d / fps);
                for (var i = 0; i < ticks; i++)
                {
                    step++;
                    host.Tick = step;
                    var lastBeforeTick = actor.DeathAnimLastTime;
                    var currentBeforeTick = actor.DeathAnimTime;
                    ActorSimulation.Step(actor, host);
                    if (fallStep < 0 && actor.FallingSoundTriggered)
                    {
                        fallStep = step;
                        lastAtFall = lastBeforeTick;
                        currentAtFall = currentBeforeTick;
                    }

                    if (actor.RemoveRequested)
                        break;
                }
                frames++;
            }

            Assert.True(fallStep > 0, $"{expectedAnimation} {fps}fps never played zombie_falling");
            Assert.Equal(1, host.Cues.Count(c => c == "zombie_falling"));
            Assert.True(lastAtFall > 0f, "ShouldTriggerTimedEvent requires mLastFrameTime > 0");
            Assert.True(threshold >= lastAtFall && threshold < currentAtFall,
                $"{expectedAnimation} {fps}fps: {threshold} not in [{lastAtFall}, {currentAtFall})");
            Assert.Equal(ExpectedFallingStep(actor, threshold), fallStep);
            Assert.False(actor.DeathAnimTime > 1f);
            Assert.Equal(ActorPhase.Dead, actor.Phase);
        }
    }

    [Fact]
    public void MowerKill_NeverPlaysFallingCue_KeepsTwoLimbsPopCues()
    {
        var host = new RecordingHost(77);
        var actor = ActorSimulation.Spawn(Catalog, Catalog.GetZombie(0), 1, 700f, 280f, 2, 0, true, host);
        Assert.True(ActorSimulation.ApplyDamage(actor, 1800, DamageKind.Mower, host));
        Assert.True(actor.MowerSquashStarted);
        Assert.False(actor.DeathStarted);
        for (var tick = 0; tick < 60 && !actor.RemoveRequested; tick++)
            ActorSimulation.Step(actor, host);

        Assert.True(actor.RemoveRequested);
        Assert.DoesNotContain("zombie_falling", host.Cues);
        Assert.False(actor.FallingSoundTriggered);
        Assert.Equal(2, host.Cues.Count(c => c == "zombie_died"));
        Assert.Equal(2, host.Cues.Count);
    }

    private static uint FindSeedForDeathAnimation(string animation)
    {
        for (uint seed = 1; seed < 2000; seed++)
        {
            var host = new RecordingHost(seed);
            var actor = ActorSimulation.Spawn(Catalog, Catalog.GetZombie(0), 1, 700f, 280f, 2, 0, true, host);
            ActorSimulation.ApplyDamage(actor, 2000, DamageKind.Explosion, host);
            if (actor.DeathAnimation == animation)
                return seed;
        }
        throw new InvalidOperationException($"no deterministic RNG seed selected {animation}");
    }

    private static int ExpectedFallingStep(ActorInstance actor, float threshold)
    {
        // Independent mirror of the source tick: UpdateDeath's timed-event check happens
        // before this tick's UpdateReanim, using the previously completed [last,current) span.
        var frames = actor.Definition.Death!.FramesFor(actor.DeathAnimation);
        var stepSize = actor.DeathRateFps * 0.01f / frames;
        var last = -1f;
        var current = 0f;
        for (var step = 1; step < 600; step++)
        {
            if (last > 0f && threshold >= last && threshold < current)
                return step;
            last = current;
            current = MathF.Min(1f, current + stepSize);
        }
        return -1;
    }

    [Fact]
    public void DeathRateAndClip_AreSelectedAtTheDeathTick()
    {
        var catalog = Catalog;
        var zombie = catalog.GetZombie(0);
        var host = new RecordingHost(424242);
        var alternatives = 0;
        const int count = 300;

        for (var i = 0; i < count; i++)
        {
            var actor = ActorSimulation.Spawn(catalog, zombie, i + 1, 700f, 280f, 2, 0, true, host);
            ActorSimulation.ApplyDamage(actor, 2000, DamageKind.Explosion, host);
            Assert.InRange(actor.DeathRateFps, 24f, 30f);
            Assert.Contains(actor.DeathAnimation, new[] { "anim_death", "anim_death2" });
            if (actor.DeathAnimation == "anim_death2")
                alternatives++;
        }

        Assert.InRange(alternatives, 100, 200);
    }

    [Fact]
    public void LimbParticle_UsesOriginalTickPhysics_AndEndsAt180()
    {
        var head = new LimbParticleDefinition
        {
            DurationTicks = 180,
            GravityPerTick = 0.17f,
            GroundOffsetY = 90f,
            LaunchSpeed = 3.3f,
            LaunchAngleMin = 150f,
            LaunchAngleMax = 185f,
            SpinSpeedMin = -720f,
            SpinSpeedMax = 720f,
            SpinSpeedStopAt = 0.4f,
            Scale = 0.8f,
            AlphaHoldUntil = 0.95f,
            CollisionReflect = 0.3f,
            CollisionReflectFadeStart = 0.4f,
            CollisionReflectStopAt = 0.5f,
            CollisionSpinMin = -3f,
            CollisionSpinMax = -6f,
            CollisionSpinStopAt = 0.4f,
        };

        var a = LimbParticleState.Spawn(head, 100f, 100f, new Mt19937(7));
        var b = LimbParticleState.Spawn(head, 100f, 100f, new Mt19937(7));
        var maxY = a.Y;
        float landingAge = -1f;

        for (var tick = 0; tick < 180; tick++)
        {
            a.Step();
            b.Step();
            Assert.Equal(a.X, b.X, 4);
            Assert.Equal(a.Y, b.Y, 4);
            Assert.Equal(a.Spin, b.Spin, 4);
            maxY = Math.Max(maxY, a.Y);
            if (landingAge < 0 && a.Y >= 189.99f)
                landingAge = tick;
            // FIELD_GROUND_CONSTRAINT is applied before position += velocity, so the
            // original can overshoot the ground by up to one tick of velocity.
            Assert.InRange(a.Y, double.NegativeInfinity, 195f);
        }

        Assert.True(landingAge > 0, "head never reached the 90 px ground constraint");
        Assert.True(maxY <= 195f);
        Assert.True(a.Expired);
        Assert.Equal(0f, a.Alpha, 4);
        Assert.Equal(0.8f, a.Scale, 3);

        var arm = new LimbParticleDefinition
        {
            DurationTicks = 60,
            GravityPerTick = 0.15f,
            GroundOffsetY = 60f,
            LaunchSpeed = 0.4f,
            LaunchAngleMin = 90f,
            LaunchAngleMax = 185f,
            SpinSpeedMin = 0f,
            SpinSpeedMax = 360f,
            SpinSpeedStopAt = 0.4f,
            Scale = 0.8f,
            AlphaHoldUntil = 0.9f,
            CollisionReflect = 0.5f,
            CollisionReflectFadeStart = 2f,
            CollisionReflectStopAt = 3f,
            CollisionSpinMin = 3f,
            CollisionSpinMax = 6f,
            CollisionSpinStopAt = 2f,
        };
        var armState = LimbParticleState.Spawn(arm, 100f, 200f, new Mt19937(9));
        for (var tick = 0; tick < 60; tick++)
            armState.Step();
        Assert.True(armState.Expired);
        Assert.InRange(armState.Y, double.NegativeInfinity, 260.001f);
    }

    private sealed class RecordingHost : IActorHost
    {
        public RecordingHost(uint seed) => Rng = new Mt19937(seed);
        public int Tick { get; set; }
        public bool IsNight { get; set; } = true;
        public Mt19937 Rng { get; }
        public List<ActorEvent> Events { get; } = new();
        public List<string> Cues { get; } = new();
        public float GetRowY(int row) => 80f + row * 100f;
        public bool TryGetZombieTarget(ActorInstance actor, out ActorTarget target) { target = default; return false; }
        public bool TryGetPlantTarget(ActorInstance actor, out ActorTarget target) { target = default; return false; }
        public void SpawnProjectileRequest(ActorInstance owner, ProjectileDefinition projectile, float x, float y, int row, int direction) { }
        public void DamageRequest(ActorInstance source, ActorTarget target, int damage, DamageKind kind) { }
        public void ExplosionRequest(ActorInstance source, int damage, int radiusColumns, int radiusRows) { }
        public void SunRequest(ActorInstance source, int value, float x, float y) { }
        public void ChompRequest(ActorInstance source, ActorTarget target) { }
        public void ReportActorEvent(in ActorEvent evt) => Events.Add(evt);
        public void PlayCue(string cue) => Cues.Add(cue);
    }
}
