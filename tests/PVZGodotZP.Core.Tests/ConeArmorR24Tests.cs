using System;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>
/// r24-cone: generic armor damage-stage appearance for Z_02. Covers the data contract
/// (original GetHelmDamageIndex boundaries, cone2/cone3 aliases and depleted drop),
/// the unchanged helmet-before-body absorption, and the 100 Hz ZombieTrafficCone
/// particle values decoded from the retail compiled particle.
/// </summary>
public class ConeArmorR24Tests
{
    private static ActorCatalog Catalog => ActorCatalog.LoadEmbedded();

    [Fact]
    public void Z02_ArmorAppearance_IsDataDrivenFromOriginalTrafficConeContract()
    {
        var definition = Catalog.Get("Z_02");
        var armor = definition.FindComponent("armor");
        Assert.NotNull(armor);
        Assert.Equal(370, armor!.GetInt("helmetHealth", 0));
        Assert.Equal(0, armor.GetInt("shieldHealth", 0));
        Assert.NotNull(definition.ArmorAppearance);
        var helmet = definition.ArmorAppearance!.Helmet;
        Assert.NotNull(helmet);
        Assert.Equal("anim_cone", helmet!.Track);
        Assert.Null(definition.ArmorAppearance.Shield);
        Assert.Equal(2, helmet.Stages.Count);

        var stage1 = Assert.Single(helmet.Stages, s => s.DamageIndex == 1);
        Assert.Equal(2, stage1.HealthBelowNumerator);
        Assert.Equal(3, stage1.HealthBelowDenominator);
        Assert.Equal("IMAGE_REANIM_ZOMBIE_CONE2", stage1.ImageSymbol);
        Assert.Equal("reanim/Zombie_cone2.png", stage1.ImageFile);

        var stage2 = Assert.Single(helmet.Stages, s => s.DamageIndex == 2);
        Assert.Equal(1, stage2.HealthBelowNumerator);
        Assert.Equal(3, stage2.HealthBelowDenominator);
        Assert.Equal("IMAGE_REANIM_ZOMBIE_CONE3", stage2.ImageSymbol);
        Assert.Equal("reanim/Zombie_cone3.png", stage2.ImageFile);

        var depleted = helmet.Depleted;
        Assert.NotNull(depleted);
        Assert.Equal(new[] { "anim_cone" }, depleted!.HideTrackPrefixes);
        Assert.Equal(new[] { "anim_hair" }, depleted.ShowTrackPrefixes);
        Assert.Empty(depleted.HideTracks);
        Assert.Equal("anim_cone", depleted.ParticleTrack);

        var particle = depleted.Particle;
        Assert.NotNull(particle);
        Assert.Equal("reanim/Zombie_cone3.png", particle!.Image);
        Assert.Equal(50, particle.DurationTicks);
        Assert.Equal(100, particle.ParticleDurationTicks);
        Assert.Equal(0.17f, particle.GravityPerTick, 4);
        Assert.Equal(90f, particle.GroundOffsetY, 3);
        Assert.Equal(2.0f, particle.LaunchSpeed, 4);
        Assert.Equal(100f, particle.LaunchAngleMin, 3);
        Assert.Equal(140f, particle.LaunchAngleMax, 3);
        Assert.Equal(-200f, particle.SpinSpeedMin, 3);
        Assert.Equal(-400f, particle.SpinSpeedMax, 3);
        Assert.Equal(0.4f, particle.SpinSpeedStopAt, 4);
        Assert.Equal(0f, particle.SpinSpeedEndFactor, 4);
        Assert.Equal(0f, particle.SpinAngleDegrees, 3);
        Assert.Equal(0.8f, particle.Scale, 4);
        Assert.Equal(0.8f, particle.AlphaHoldUntil, 4);
        Assert.Equal(0.3f, particle.CollisionReflect, 4);
        Assert.Equal(1.0f, particle.CollisionReflectFadeStart, 4);
        Assert.Equal(2.0f, particle.CollisionReflectStopAt, 4);
        Assert.Equal(-3f, particle.CollisionSpinMin, 3);
        Assert.Equal(-6f, particle.CollisionSpinMax, 3);
        Assert.Equal(1.0f, particle.CollisionSpinStopAt, 4);
        Assert.Equal(1.0f, particle.CollisionSpinEndFactor, 4);
        Assert.Equal(0f, particle.EmitterOffsetX, 3);
        Assert.Equal(0f, particle.EmitterOffsetY, 3);

        // The block is opt-in: untouched actors keep their legacy static armor art.
        // (Z_03 now opts in separately through its own bucket armorAppearance data.)
        Assert.Null(Catalog.Get("Z_01").ArmorAppearance);
        // r54: Z_06 newspaper opts into the same generic shield armor appearance (paper2/3, drop).
        Assert.NotNull(Catalog.Get("Z_06").ArmorAppearance);
        Assert.Equal("Zombie_paper_paper", Catalog.Get("Z_06").ArmorAppearance!.Shield!.Track);
        Assert.NotNull(Catalog.Get("Z_03").ArmorAppearance);

        // r24-cone follow-up from source-13-14 §6.1: conehead shares the ordinary body
        // contract. Body thresholds are body health, not helmet health.
        var bodyStates = definition.DamageStates;
        Assert.NotNull(bodyStates);
        Assert.Equal(2, bodyStates!.ArmNumerator);
        Assert.Equal(3, bodyStates.ArmDenominator);
        Assert.Equal(1, bodyStates.HeadNumerator);
        Assert.Equal(3, bodyStates.HeadDenominator);
        Assert.Equal("Zombie_outerarm_lower", bodyStates.ArmTrack);
        Assert.Equal("Zombie_outerarm_upper", bodyStates.ArmUpperTrack);
        Assert.Equal("IMAGE_REANIM_ZOMBIE_OUTERARM_UPPER2", bodyStates.ArmUpperImage);
        Assert.Equal("anim_head1", bodyStates.HeadTrack);
        Assert.NotNull(bodyStates.ArmParticle);
        Assert.NotNull(bodyStates.HeadParticle);
        Assert.NotNull(definition.Death);
        Assert.Equal("anim_death", definition.Death!.Animation);
        Assert.Equal("anim_death2", definition.Death.AlternativeAnimation);
        Assert.Equal(24f, definition.Death.RateMin, 3);
        Assert.Equal(30f, definition.Death.RateMax, 3);
        Assert.Equal(100, definition.Death.HoldTicks);
        Assert.NotNull(definition.MowerSquash);
        Assert.Equal(101, definition.MowerSquash!.UpdateTicks);
        Assert.Equal(51, definition.MowerSquash.DurationTicks);
        Assert.Equal(8, definition.MowerSquash.Frames.Count);
        Assert.NotNull(definition.MowerSquash.HeadParticle);
        Assert.NotNull(definition.MowerSquash.ArmParticle);
    }

    [Fact]
    public void Z02_HelmetDamageIndex_MatchesOriginalIntegerThresholds()
    {
        var helmet = Catalog.Get("Z_02").ArmorAppearance!.Helmet!;
        Assert.Equal(0, helmet.DamageIndexFor(370, 370));
        Assert.Equal(0, helmet.DamageIndexFor(246, 370)); // 370*2/3 = 246 (not below)
        Assert.Equal(1, helmet.DamageIndexFor(245, 370));
        Assert.Equal(1, helmet.DamageIndexFor(123, 370)); // 370/3 = 123 (not below)
        Assert.Equal(2, helmet.DamageIndexFor(122, 370));
        Assert.Equal(2, helmet.DamageIndexFor(1, 370));
        // Zero is the depleted transition, handled separately from the image stages.
        Assert.Equal(0, helmet.DamageIndexFor(0, 370));
        Assert.Equal(0, helmet.DamageIndexFor(10, 0));
        Assert.Equal("IMAGE_REANIM_ZOMBIE_CONE2", helmet.FindStage(1)!.ImageSymbol);
        Assert.Equal("IMAGE_REANIM_ZOMBIE_CONE3", helmet.FindStage(2)!.ImageSymbol);
        Assert.Null(helmet.FindStage(0));
    }

    [Fact]
    public void Z02_ArmorAbsorptionOrder_AndStageCrossings_StaySimulationExact()
    {
        var catalog = Catalog;
        var host = new NullActorHost(4242u);
        var state = ActorSimulation.Spawn(catalog, catalog.Get("Z_02"), 7001, 300f, 320f, 2, 0, true, host);
        var helmet = state.Definition.ArmorAppearance!.Helmet!;
        Assert.Equal((370, 370, 270), (state.HelmetHealth, state.HelmetMaxHealth, state.Health));
        Assert.Equal(0, helmet.DamageIndexFor(state.HelmetHealth, state.HelmetMaxHealth));

        // 370 -> 246: still pristine; body untouched.
        Assert.False(ActorSimulation.ApplyDamage(state, 124, DamageKind.Normal, host));
        Assert.Equal((246, 270), (state.HelmetHealth, state.Health));
        Assert.Equal(0, helmet.DamageIndexFor(state.HelmetHealth, state.HelmetMaxHealth));

        // 246 -> 245: crosses below 2/3; body untouched.
        Assert.False(ActorSimulation.ApplyDamage(state, 1, DamageKind.Normal, host));
        Assert.Equal((245, 270), (state.HelmetHealth, state.Health));
        Assert.Equal(1, helmet.DamageIndexFor(state.HelmetHealth, state.HelmetMaxHealth));

        // 245 -> 123: still stage 1 (123 is not below floor(370/3)=123).
        Assert.False(ActorSimulation.ApplyDamage(state, 122, DamageKind.Normal, host));
        Assert.Equal((123, 270), (state.HelmetHealth, state.Health));
        Assert.Equal(1, helmet.DamageIndexFor(state.HelmetHealth, state.HelmetMaxHealth));

        // 123 -> 122: crosses below 1/3; body still untouched.
        Assert.False(ActorSimulation.ApplyDamage(state, 1, DamageKind.Normal, host));
        Assert.Equal((122, 270), (state.HelmetHealth, state.Health));
        Assert.Equal(2, helmet.DamageIndexFor(state.HelmetHealth, state.HelmetMaxHealth));

        // 122 -> 0: armor depleted; all 370 absorbed, body still at 270.
        Assert.False(ActorSimulation.ApplyDamage(state, 122, DamageKind.Normal, host));
        Assert.Equal((0, 270), (state.HelmetHealth, state.Health));
        Assert.True(state.IsAlive);

        // The next point of damage finally reaches the body (helmet stays zero).
        Assert.False(ActorSimulation.ApplyDamage(state, 1, DamageKind.Normal, host));
        Assert.Equal((0, 269), (state.HelmetHealth, state.Health));
    }

    [Fact]
    public void Z02_BodyThresholds_Death_AndMower_UseOrdinaryZombieTimeline()
    {
        var catalog = Catalog;
        var definition = catalog.Get("Z_02");
        var host = new NullActorHost(8111u);
        var state = ActorSimulation.Spawn(catalog, definition, 8001, 300f, 320f, 2, 0, true, host);

        // Deplete only the 370 helmet first: the body must stay 270 and no limb drops.
        Assert.False(ActorSimulation.ApplyDamage(state, 370, DamageKind.Normal, host));
        Assert.Equal((0, 270), (state.HelmetHealth, state.Health));
        Assert.False(state.ArmDropped);
        Assert.False(state.HeadDropped);

        // Body max 270: <180 drops the arm, <90 drops the head, independent of helmet.
        Assert.False(ActorSimulation.ApplyDamage(state, 90, DamageKind.Normal, host));
        Assert.Equal(180, state.Health);
        Assert.False(state.ArmDropped);
        Assert.False(state.HeadDropped);

        Assert.False(ActorSimulation.ApplyDamage(state, 1, DamageKind.Normal, host));
        Assert.Equal(179, state.Health);
        Assert.True(state.ArmDropped);
        Assert.False(state.HeadDropped);
        Assert.Contains(host.Events, e => e.Type == ActorEventType.ArmDropped);

        Assert.False(ActorSimulation.ApplyDamage(state, 89, DamageKind.Normal, host));
        Assert.Equal(90, state.Health);
        Assert.False(state.HeadDropped);

        Assert.False(ActorSimulation.ApplyDamage(state, 1, DamageKind.Normal, host));
        Assert.Equal(89, state.Health);
        Assert.True(state.HeadDropped);
        Assert.Contains(host.Events, e => e.Type == ActorEventType.HeadDropped);

        // Remaining 89 damage kills the body and enters the ordinary death clip timeline.
        Assert.True(ActorSimulation.ApplyDamage(state, 89, DamageKind.Normal, host));
        Assert.Equal(ActorPhase.Dying, state.Phase);
        Assert.True(state.DeathStarted);
        Assert.False(state.MowerSquashStarted);
        Assert.Contains(state.DeathAnimation, new[] { "anim_death", "anim_death2" });
        Assert.InRange(state.DeathRateFps, 24f, 30f);
        Assert.InRange(state.DeathAnimationTicks, 110, 163);

        var deathSteps = 0;
        while (deathSteps < 400 && !state.RemoveRequested)
        {
            host.Advance();
            ActorSimulation.Step(state, host);
            deathSteps++;
        }
        Assert.True(state.RemoveRequested);
        Assert.Equal(ActorPhase.Dead, state.Phase);
        Assert.InRange(deathSteps, 210, 263); // R129: animation ticks (110..163) + one loopCount-observe tick + 99 fade ticks
        Assert.Contains(host.Events, e => e.Type == ActorEventType.Removed);

        // MowDown: no anim_death, no immediate limb drops; T+51 UpdateMowered drops both.
        var mowerHost = new NullActorHost(8222u);
        var mower = ActorSimulation.Spawn(catalog, definition, 8002, 300f, 320f, 2, 0, true, mowerHost);
        Assert.True(ActorSimulation.ApplyDamage(mower, 1800, DamageKind.Mower, mowerHost));
        Assert.True(mower.MowerSquashStarted);
        Assert.False(mower.DeathStarted);
        Assert.Equal((0, 0), (mower.HelmetHealth, mower.Health));
        Assert.False(mower.ArmDropped);
        Assert.False(mower.HeadDropped);
        mowerHost.Events.Clear();

        var mowerSteps = 0;
        while (mowerSteps < 80 && !mower.RemoveRequested)
        {
            mowerHost.Advance();
            ActorSimulation.Step(mower, mowerHost);
            mowerSteps++;
        }
        Assert.True(mower.RemoveRequested);
        Assert.Equal(51, mowerSteps);
        Assert.Equal(ActorPhase.Dead, mower.Phase);
        Assert.Contains(mowerHost.Events, e => e.Type == ActorEventType.ArmDropped);
        Assert.Contains(mowerHost.Events, e => e.Type == ActorEventType.HeadDropped);
        Assert.Contains(mowerHost.Events, e => e.Type == ActorEventType.Removed);
    }

    [Fact]
    public void TrafficConeParticle_UsesOriginal100HzTracks_ConstantBounce_AndExpiresAt50()
    {
        var spec = Catalog.Get("Z_02").ArmorAppearance!.Helmet!.Depleted!.Particle!;
        var state = LimbParticleState.Spawn(spec, 200f, 150f, new Mt19937(7u));
        Assert.Equal(0, state.Age);
        Assert.False(state.Expired);
        Assert.Equal(100, state.TrackDurationTicks);
        Assert.Equal(0.8f, state.Scale, 4);

        var startX = state.X;
        var startY = state.Y;
        state.Step(); // PvzpParticleEmitter::SpawnParticle runs the first update immediately
        Assert.Equal(1, state.Age);
        var launchVx = state.VX;
        var launchVy = state.VY - spec.GravityPerTick;
        Assert.InRange(MathF.Sqrt(launchVx * launchVx + launchVy * launchVy), 1.999f, 2.001f);
        Assert.True(launchVx > 0f); // angles 100..140 point right/up in y-down board space
        Assert.True(launchVy < 0f);
        Assert.Equal(startX + launchVx, state.X, 3);
        Assert.Equal(startY + launchVy + spec.GravityPerTick, state.Y, 3);
        Assert.Equal(1f, state.Alpha, 4); // systemAlpha holds until t=.8

        var bounced = false;
        while (state.Age < 49)
        {
            var ageBefore = state.Age;
            // Step(): gravity is applied first, then the ground check on the current Y.
            // A particle that crossed groundY on the previous move bounces on this step.
            var shouldBounce = state.Y > 240f;
            var vxBefore = state.VX;
            var gravityVy = state.VY + spec.GravityPerTick;
            state.Step();
            if (shouldBounce)
            {
                // Constant collisionReflect=.3 and collisionSpin=-3..-6 at every bounce.
                Assert.False(bounced, "unexpected second ground bounce within the first 49 ticks");
                bounced = true;
                Assert.Equal(vxBefore * 0.3f, state.VX, 3);
                Assert.Equal(-gravityVy * 0.3f, state.VY, 3);
                Assert.True(state.SpinVelocity < 0f);
                Assert.True(state.Y < 240f);
            }
            Assert.Equal(ageBefore + 1, state.Age);
        }
        Assert.True(bounced, "particle should reach the ground within the 50-tick emitter lifetime");
        Assert.False(state.Expired);
        Assert.Equal(1f, AlphaAt(spec, 40), 4);
        Assert.Equal((1f - 40f / 49f) / 0.2f, AlphaAt(spec, 41), 4);
        Assert.InRange(state.Alpha, 0.09f, 0.11f);

        state.Step(); // age 50 == systemDuration
        Assert.Equal(50, state.Age);
        Assert.True(state.Expired);
        Assert.Equal(0f, state.Alpha, 4);
        var xAtExpiry = state.X;
        state.Step(); // no update after expiry
        Assert.Equal(xAtExpiry, state.X, 4);
    }

    private static float AlphaAt(LimbParticleDefinition spec, int age)
    {
        var state = LimbParticleState.Spawn(spec, 200f, 150f, new Mt19937(11u));
        while (state.Age < age && !state.Expired)
            state.Step();
        return state.Alpha;
    }
}
