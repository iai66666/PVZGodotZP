using System;
using System.Linq;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>
/// r80 newspaper: Z_06 owns the original UpdateDamageStates / PlayDeathAnim data and
/// simulation contract. Covers the DropArm gates (DOOR/NEWSPAPER shield and
/// PHASE_NEWSPAPER_READING), the newspaper track/particle mapping, PlayDeathAnim's
/// unconditional second RNG draw, DropShield(1U) on a lethal hit, and the 100 Hz
/// 36-frame anim_death -> 100-tick mZombieFade timeline. No actor-id branches are added
/// to production code; Z_06 is just the data row that opts into the generic path.
/// </summary>
public class NewspaperDeathR80Tests
{
    private static ActorCatalog Catalog => ActorCatalog.LoadEmbedded();

    private static ActorInstance Spawn(string id, NullActorHost host, long handle = 1) =>
        ActorSimulation.Spawn(Catalog, Catalog.Get(id), handle, 520f, 240f, 2, 0, true, host);

    private static void StepToMad(ActorInstance actor, NullActorHost host)
    {
        var guard = 0;
        while (actor.State != NewspaperComponent.StateMad && guard++ < 500)
        {
            host.Advance();
            ActorSimulation.Step(actor, host);
        }
        Assert.Equal(NewspaperComponent.StateMad, actor.State);
    }

    [Fact]
    public void Z06_Data_UsesNewspaperTracksAndParticles_NotOrdinaryArmHeadCopies()
    {
        var def = Catalog.Get("Z_06");
        var ds = Assert.IsType<DamageStateDefinition>(def.DamageStates);
        Assert.Equal((2, 3, 1, 3), (ds.ArmNumerator, ds.ArmDenominator, ds.HeadNumerator, ds.HeadDenominator));

        // Zombie::SetupReanimForLostArm ZOMBIE_NEWSPAPER branch 3709-3712 / 3750-3753.
        Assert.Equal("Zombie_paper_leftarm_lower", ds.ArmTrack);
        Assert.Equal(new[] { "Zombie_paper_hands", "Zombie_paper_leftarm_lower" }, ds.ArmHideTracks);
        Assert.Equal("Zombie_paper_leftarm_upper", ds.ArmUpperTrack);
        Assert.Equal("IMAGE_REANIM_ZOMBIE_PAPER_LEFTARM_UPPER2", ds.ArmUpperImage);
        Assert.DoesNotContain("Zombie_outerarm_lower", ds.ArmHideTracks);
        Assert.Equal("anim_head1", ds.HeadTrack);
        Assert.Equal(new[] { "anim_head", "anim_hair", "anim_tongue" }, ds.HeadHidePrefixes);
        Assert.Equal("zombie_died", ds.SoundCue);

        var arm = ds.ArmParticle!;
        Assert.Equal("reanim/Zombie_paper_leftarm_lower.png", arm.Image);
        Assert.Equal((60, 60f, 0.15f), (arm.DurationTicks, arm.GroundOffsetY, arm.GravityPerTick));
        Assert.Equal((0.4f, 90f, 185f, 0.8f), (arm.LaunchSpeed, arm.LaunchAngleMin, arm.LaunchAngleMax, arm.Scale));
        Assert.Equal((0, 360, 0.4f, 0.9f), ((int)arm.SpinSpeedMin, (int)arm.SpinSpeedMax, arm.SpinSpeedStopAt, arm.AlphaHoldUntil));
        Assert.Equal((0.5f, 2f, 3f, 3f, 6f, 2f), (arm.CollisionReflect, arm.CollisionReflectFadeStart, arm.CollisionReflectStopAt, arm.CollisionSpinMin, arm.CollisionSpinMax, arm.CollisionSpinStopAt));

        // DropHead 3562-3564 -> PARTICLE_ZOMBIE_NEWSPAPER_HEAD has two emitters:
        // Head (identical ZombieHead params) + Glasses (Zombie_paper_glasses.png).
        var head = ds.HeadParticle!;
        Assert.Equal("particles/ZombieHead.png", head.Image);
        Assert.Equal((180, 180), (head.DurationTicks, head.ParticleDurationTicks));
        Assert.Equal((3.3f, 150f, 185f, 0.8f), (head.LaunchSpeed, head.LaunchAngleMin, head.LaunchAngleMax, head.Scale));
        Assert.Equal((-720, 720), ((int)head.SpinSpeedMin, (int)head.SpinSpeedMax));
        var extra = Assert.Single(ds.HeadParticleExtras);
        Assert.Equal("reanim/Zombie_paper_glasses.png", extra.Image);
        Assert.Equal((180, 180), (extra.DurationTicks, extra.ParticleDurationTicks));
        Assert.Equal((5.0f, 150f, 170f, 0.8f), (extra.LaunchSpeed, extra.LaunchAngleMin, extra.LaunchAngleMax, extra.Scale));
        Assert.Equal((-1720, 1720), ((int)extra.SpinSpeedMin, (int)extra.SpinSpeedMax));
        Assert.Equal((0.3f, 0.4f, 0.5f), (extra.CollisionReflect, extra.CollisionReflectFadeStart, extra.CollisionReflectStopAt));
        Assert.Equal((-300, -350, 0.4f), ((int)extra.CollisionSpinMin, (int)extra.CollisionSpinMax, extra.CollisionSpinStopAt));
        Assert.Equal(0.17f, extra.GravityPerTick, 4);
        Assert.Equal(90f, extra.GroundOffsetY, 3);
        Assert.Equal(0.95f, extra.AlphaHoldUntil, 4);

        // Zombie_paper.reanim has only anim_death (36 frames); the alternative track is
        // deliberately absent so the Rand(100) roll cannot select a non-existent clip.
        var death = Assert.IsType<DeathDefinition>(def.Death);
        Assert.Equal("anim_death", death.Animation);
        Assert.Equal(36, death.AnimationFrames);
        Assert.True(string.IsNullOrEmpty(death.AlternativeAnimation));
        Assert.Equal(0, death.AlternativeAnimationFrames);
        Assert.Equal((24f, 30f, 50), (death.RateMin, death.RateMax, death.AlternativeThreshold));
        Assert.Equal((100, 10, 10), (death.HoldTicks, death.PoolHoldTicks, death.FadeAlphaTicks));
        Assert.Equal(0.63f, death.FallingSoundTime, 4);
        Assert.Equal("zombie_falling", death.FallingSoundCue);
    }

    [Fact]
    public void ArmGate_BlocksDoorAndNewspaperShields_AndNewspaperReading()
    {
        Assert.True(ArmorFoley.BlocksArmDrop(ArmorFoley.ShieldDoor));
        Assert.True(ArmorFoley.BlocksArmDrop(ArmorFoley.ShieldNewspaper));
        Assert.False(ArmorFoley.BlocksArmDrop(ArmorFoley.ShieldLadder));
        Assert.False(ArmorFoley.BlocksArmDrop(ArmorFoley.ShieldNone));

        var host = new NullActorHost(80u);
        var actor = Spawn("Z_06", host, 8001);
        Assert.Equal(NewspaperComponent.StateReading, actor.State);
        Assert.Equal((150, 2, 270), (actor.ShieldHealth, actor.ShieldType, actor.Health));

        // BypassShield lowers the body below 2/3 while the paper is attached and READING.
        Assert.False(ActorSimulation.ApplyDamage(actor, 100, DamageKind.Normal, host, DamageFlags.BypassShield));
        Assert.Equal(170, actor.Health);
        Assert.Equal((150, 2, NewspaperComponent.StateReading), (actor.ShieldHealth, actor.ShieldType, actor.State));
        Assert.False(actor.ArmDropped);
        Assert.False(actor.ArmDropPending);
        Assert.False(actor.ArmDropParticleRequested);
        Assert.DoesNotContain(host.Events, e => e.Type == ActorEventType.ArmDropped);

        // HitsShieldAndBody also crosses the head threshold while paper remains (shield 50).
        // DropArm stays blocked by the attached NEWSPAPER shield; DropHead is not gated by it.
        Assert.False(ActorSimulation.ApplyDamage(actor, 100, DamageKind.Normal, host, DamageFlags.HitsShieldAndBody));
        Assert.Equal((70, 50, 2), (actor.Health, actor.ShieldHealth, actor.ShieldType));
        Assert.False(actor.ArmDropped);
        Assert.True(actor.HeadDropped);
        Assert.DoesNotContain(host.Events, e => e.Type == ActorEventType.ArmDropped);
    }

    [Fact]
    public void BreakingNewspaperHit_ClearsShieldGateImmediately_ThenMadArmsDropByThreshold()
    {
        // One hit breaks the paper AND lowers body 270 -> 179: TakeShieldDamage -> DropShield
        // changes phase to MADDENING and clears shield type before UpdateDamageStates runs,
        // so DropArm is allowed even though the component State is still READING until PreTick.
        var host = new NullActorHost(81u);
        var actor = Spawn("Z_06", host, 8002);
        Assert.False(ActorSimulation.ApplyDamage(actor, 241, DamageKind.Normal, host));
        Assert.Equal((179, 0, 0), (actor.Health, actor.ShieldHealth, actor.ShieldType));
        Assert.Equal(NewspaperComponent.StateReading, actor.State);
        Assert.True(actor.ArmDropped);
        Assert.False(actor.HeadDropped);
        Assert.True(actor.ArmDropParticleRequested);
        Assert.Single(host.Events, e => e.Type == ActorEventType.ArmDropped);
        Assert.Single(host.Cues, c => c == "newspaper_rip");
        StepToMad(actor, host);
        Assert.True(actor.IsAlive);
        Assert.True(actor.ArmDropped);
        Assert.Contains("newspaper_rarrgh", host.Cues);

        // Normal Read -> break shield -> gasp 163 ticks -> MAD, then body damage thresholds.
        var h2 = new NullActorHost(82u);
        var mad = Spawn("Z_06", h2, 8003);
        Assert.Equal(150, ActorSimulation.ApplyShieldOnlyDamage(mad, 150, h2));
        Assert.Equal((0, 0, 270), (mad.ShieldHealth, mad.ShieldType, mad.Health));
        Assert.Single(h2.Cues, c => c == "newspaper_rip");
        StepToMad(mad, h2);
        Assert.False(mad.ArmDropped);
        Assert.False(mad.HeadDropped);
        Assert.False(ActorSimulation.ApplyDamage(mad, 100, DamageKind.Normal, h2));
        Assert.Equal(170, mad.Health);
        Assert.True(mad.ArmDropped);
        Assert.True(mad.ArmDropParticleRequested);
        Assert.False(mad.HeadDropped);
        Assert.Contains(h2.Events, e => e.Type == ActorEventType.ArmDropped);
        Assert.False(ActorSimulation.ApplyDamage(mad, 80, DamageKind.Normal, h2));
        Assert.Equal(90, mad.Health);
        Assert.False(mad.HeadDropped);
        Assert.False(ActorSimulation.ApplyDamage(mad, 1, DamageKind.Normal, h2));
        Assert.Equal(89, mad.Health);
        Assert.True(mad.HeadDropped);
        Assert.True(mad.HeadDropParticleRequested);
        Assert.Contains(h2.Events, e => e.Type == ActorEventType.HeadDropped);
        Assert.True(mad.IsAlive);
    }

    [Fact]
    public void Z06_BeginDeath_AlwaysRollsRateAndRand100_ThenChoosesOnlyAnimDeath()
    {
        var clips = new System.Collections.Generic.HashSet<string>();
        var rates = new System.Collections.Generic.List<float>();
        for (uint seed = 1; seed <= 64; seed++)
        {
            var host = new NullActorHost(seed);
            var actor = Spawn("Z_06", host, 8010 + seed);
            var expectedRng = host.Rng.Clone();
            Assert.True(ActorSimulation.ApplyDamage(actor, 1000, DamageKind.Normal, host));

            // PlayDeathAnim 9013 default rate + 9017 unconditional Rand(100): exactly two draws.
            var expectedRate = 24f + (float)expectedRng.NextFloatRange(6f);
            var expectedHit = expectedRng.NextBelow(100);
            Assert.Equal(expectedRate, actor.DeathRateFps, 4);
            Assert.InRange(actor.DeathRateFps, 24f, 30f);
            Assert.Equal(expectedRng.StateHash(), host.Rng.StateHash());
            Assert.True(expectedHit is >= 0 and < 100);

            // Zombie_paper has no anim_death2 / anim_superlongdeath: even rolls > 50 and 99
            // keep the primary clip because TrackExists is false.
            Assert.Equal("anim_death", actor.DeathAnimation);
            Assert.Equal(36f, actor.Definition.Death!.FramesFor(actor.DeathAnimation));
            Assert.Equal((int)MathF.Ceiling(36f / actor.DeathRateFps * 100f), actor.DeathAnimationTicks);
            Assert.InRange(actor.DeathAnimationTicks, 120, 150);
            Assert.True(actor.DeathStarted);
            Assert.Equal(ActorPhase.Dying, actor.Phase);
            Assert.Equal(-1, actor.CorpseFade);
            Assert.Equal(0, actor.DeathTicks);
            Assert.Equal(1f, actor.CorpseAlpha);
            clips.Add(actor.DeathAnimation);
            rates.Add(actor.DeathRateFps);
        }

        Assert.Equal(new[] { "anim_death" }, clips.OrderBy(c => c).ToArray());
        Assert.Contains(rates, r => r < 25f);
        Assert.Contains(rates, r => r > 29f);
        Assert.True(rates.Max() - rates.Min() > 4f);
    }

    [Fact]
    public void Z06_DeathTimeline_Plays36FramesAtRate_ThenHoldsAndFades100Ticks()
    {
        var host = new NullActorHost(0x8006u);
        var actor = Spawn("Z_06", host, 8004);
        host.Events.Clear();
        host.Cues.Clear();
        Assert.True(ActorSimulation.ApplyDamage(actor, 1000, DamageKind.Normal, host));
        var animTicks = actor.DeathAnimationTicks;
        Assert.InRange(animTicks, 120, 150);
        Assert.Equal(1, host.Cues.Count(c => c == "newspaper_rip"));
        Assert.True(actor.HeadDropped);
        Assert.False(actor.ArmDropped);
        Assert.Equal(-1, actor.CorpseFade);
        Assert.Equal(0, actor.DeathTicks);
        Assert.False(actor.RemoveRequested);

        int landed = -1, firstFade = -1, removed = -1, fallingTick = -1;
        float alphaAtFade5 = -1f;
        for (var i = 1; i <= animTicks + 140 && removed < 0; i++)
        {
            host.Advance();
            ActorSimulation.Step(actor, host);
            if (actor.FallingSoundTriggered && fallingTick < 0)
                fallingTick = i;
            if (i < animTicks)
            {
                Assert.False(actor.RemoveRequested, $"removed early at T+{i}");
                Assert.Equal(-1, actor.CorpseFade);
                Assert.Equal(i, actor.DeathTicks);
                Assert.Equal(1f, actor.CorpseAlpha);
            }
            if (actor.CorpseFade >= 0 && landed < 0)
                landed = i;
            if (actor.CorpseFade > 0 && actor.CorpseFade < 10 && firstFade < 0)
                firstFade = i;
            if (actor.CorpseFade == 5)
                alphaAtFade5 = actor.CorpseAlpha;
            if (actor.CorpseFade >= 0 && actor.CorpseFade <= 100)
                Assert.Equal(Math.Clamp(actor.CorpseFade / 10f, 0f, 1f), actor.CorpseAlpha, 4);
            if (actor.RemoveRequested)
                removed = i;
        }

        Assert.Equal(animTicks, landed);          // clip completed: mZombieFade = 100 then decremented to 99
        Assert.Equal(animTicks + 90, firstFade); // alpha starts dropping below 1 at fade 9
        Assert.Equal(0.5f, alphaAtFade5, 4);      // 255*5/10 = mid fade
        Assert.Equal(animTicks + 99, removed);   // 99 additional fade steps; T+animTicks+99 requests removal
        Assert.True(removed > 202, $"legacy 200-tick bridge fallback would have removed at +201/202; got +{removed}");
        Assert.True(actor.RemoveRequested);
        Assert.Equal(ActorPhase.Dead, actor.Phase);
        Assert.Equal(animTicks + 99, actor.DeathTicks);
        Assert.Equal(0, actor.CorpseFade);
        Assert.Equal(0f, actor.CorpseAlpha);
        Assert.Equal(1f, actor.DeathAnimTime);
        Assert.Equal(1, host.Cues.Count(c => c == "zombie_falling"));
        Assert.InRange(fallingTick, 70, 100);
        Assert.Contains(host.Events, e => e.Type == ActorEventType.Removed);
        // Calling Step after the removal tick must not emit a second Removed or rewind state.
        host.Advance();
        ActorSimulation.Step(actor, host);
        Assert.Single(host.Events, e => e.Type == ActorEventType.Removed);
        Assert.Equal(animTicks + 99, actor.DeathTicks);
    }

    [Fact]
    public void Z06_LethalHit_DropsStillAttachedShieldWithRip_ImmediateDieNoLootDoesNot()
    {
        // BypassShield lethal hit: body dies while the 150 HP newspaper is untouched.
        // PlayDeathAnim 8959-8962 -> DropShield(1U) -> rip cue + detach; death still starts.
        var host = new NullActorHost(83u);
        var actor = Spawn("Z_06", host, 8005);
        Assert.True(ActorSimulation.ApplyDamage(actor, 400, DamageKind.Normal, host, DamageFlags.BypassShield));
        Assert.False(actor.IsAlive);
        Assert.Equal(0, actor.Health);
        Assert.Equal((0, 0), (actor.ShieldHealth, actor.ShieldType));
        Assert.False(actor.ShieldDropParticleSuppressed);
        Assert.Single(host.Cues, c => c == "newspaper_rip");
        Assert.True(actor.DeathStarted);
        Assert.Equal("anim_death", actor.DeathAnimation);
        Assert.True(actor.HeadDropped);
        Assert.False(actor.ArmDropped);

        // Normal lethal hit breaks the newspaper inside TakeDamage; the existing rip path
        // runs and PlayDeathAnim's DropShield(1U) must not emit a second rip.
        var h2 = new NullActorHost(84u);
        var normal = Spawn("Z_06", h2, 8006);
        Assert.True(ActorSimulation.ApplyDamage(normal, 1000, DamageKind.Normal, h2));
        Assert.Equal((0, 0), (normal.ShieldHealth, normal.ShieldType));
        Assert.Single(h2.Cues, c => c == "newspaper_rip");
        Assert.True(normal.DeathStarted);

        // DoesntLeaveBody: DieNoLoot returns before DropShield / StopEating in PlayDeathAnim.
        var h3 = new NullActorHost(85u);
        var gone = Spawn("Z_06", h3, 8007);
        Assert.True(ActorSimulation.ApplyDamage(gone, 400, DamageKind.Normal, h3,
            DamageFlags.BypassShield | DamageFlags.DoesntLeaveBody));
        Assert.True(gone.ImmediateBodyRemoval);
        Assert.False(gone.DeathStarted);
        Assert.Equal((150, 2), (gone.ShieldHealth, gone.ShieldType));
        Assert.DoesNotContain("newspaper_rip", h3.Cues);
    }
}
