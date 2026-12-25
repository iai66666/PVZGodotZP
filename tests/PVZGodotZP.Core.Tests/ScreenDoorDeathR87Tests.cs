using System;
using System.Collections.Generic;
using System.Linq;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>
/// r87 screen-door zombie: Z_07 uses the ordinary Zombie body reanimation, so it opts into the
/// generic Zombie::UpdateDamageStates / PlayDeathAnim data via actors.json only. Fume's
/// HitsShieldAndBody hits deplete body + 1100 HP door shield together; the body dies first
/// (shield still attached), then PlayDeathAnim's DropShield(1U) equivalent clears the door and
/// the depleted armor appearance restores the ordinary arms + drops Zombie_screendoor3.png.
/// The 39/33-frame anim_death clip runs at 24..30 fps, then holds 100 ticks and fades 10/10.
/// No actor-id or level-id branch is added to production code.
/// </summary>
public class ScreenDoorDeathR87Tests
{
    private static ActorCatalog Catalog => ActorCatalog.LoadEmbedded();

    private static ActorInstance Spawn(string id, NullActorHost host, long handle = 1) =>
        ActorSimulation.Spawn(Catalog, Catalog.Get(id), handle, 520f, 240f, 2, 0, true, host);

    private static bool FumeHit(ActorInstance actor, NullActorHost host) =>
        ActorSimulation.ApplyDamage(actor, 20, DamageKind.Normal, host, DamageFlags.HitsShieldAndBody);

    [Fact]
    public void Z07_Data_OptsIntoOrdinaryBodyCriticalDeath_AndKeepsDoorArmorAppearance()
    {
        var def = Catalog.Get("Z_07");
        var ds = Assert.IsType<DamageStateDefinition>(def.DamageStates);
        Assert.Equal((2, 3, 1, 3), (ds.ArmNumerator, ds.ArmDenominator, ds.HeadNumerator, ds.HeadDenominator));
        Assert.Equal("Zombie_outerarm_lower", ds.ArmTrack);
        Assert.Equal(new[] { "Zombie_outerarm_lower", "Zombie_outerarm_hand" }, ds.ArmHideTracks);
        Assert.Equal("Zombie_outerarm_upper", ds.ArmUpperTrack);
        Assert.Equal("IMAGE_REANIM_ZOMBIE_OUTERARM_UPPER2", ds.ArmUpperImage);
        Assert.Equal("anim_head1", ds.HeadTrack);
        Assert.Equal(new[] { "anim_head", "anim_hair", "anim_tongue" }, ds.HeadHidePrefixes);
        Assert.Equal("zombie_died", ds.SoundCue);
        Assert.Equal("particles/ZombieArm.png", ds.ArmParticle!.Image);
        Assert.Equal((60, 60f, 0.15f), (ds.ArmParticle.DurationTicks, ds.ArmParticle.GroundOffsetY, ds.ArmParticle.GravityPerTick));
        Assert.Equal("particles/ZombieHead.png", ds.HeadParticle!.Image);
        Assert.Equal((180, 90f, 0.17f), (ds.HeadParticle.DurationTicks, ds.HeadParticle.GroundOffsetY, ds.HeadParticle.GravityPerTick));
        Assert.Empty(ds.HeadParticleExtras);

        var death = Assert.IsType<DeathDefinition>(def.Death);
        Assert.Equal(("anim_death", 39, "anim_death2", 33), (death.Animation, death.AnimationFrames, death.AlternativeAnimation, death.AlternativeAnimationFrames));
        Assert.Equal((50, 24f, 30f), (death.AlternativeThreshold, death.RateMin, death.RateMax));
        Assert.Equal((100, 10, 10), (death.HoldTicks, death.PoolHoldTicks, death.FadeAlphaTicks));
        Assert.Equal("zombie_falling", death.FallingSoundCue);
        Assert.Equal((0.77f, 0.71f, 0.788f), (death.FallingSoundTime, death.AlternativeFallingSoundTime, death.SuperLongFallingSoundTime));

        // Z_07's own reanim/armor rows are unchanged: same ordinary Zombie body clip, DOOR shield
        // 1100 with the screen-door depleted appearance (hide door tracks, restore normal arms).
        Assert.Equal("Zombie", def.Reanim!.Body);
        Assert.Equal((270, 1100, 1), (def.Health, def.ShieldMaxHealthForTests(), def.ShieldTypeForTests()));
        var shield = Assert.IsType<ArmorLayerAppearanceDefinition>(def.ArmorAppearance!.Shield);
        Assert.Equal("anim_screendoor", shield.Track);
        var depleted = Assert.IsType<ArmorDepletedDefinition>(shield.Depleted);
        Assert.Contains("anim_screendoor", depleted.HideTrackPrefixes);
        Assert.Contains("Zombie_innerarm_screendoor", depleted.HideTrackPrefixes);
        Assert.Contains("Zombie_outerarm_screendoor", depleted.HideTrackPrefixes);
        Assert.Contains("anim_innerarm", depleted.ShowTrackPrefixes);
        Assert.Contains("Zombie_outerarm_lower", depleted.ShowTrackPrefixes);
        Assert.Contains("Zombie_outerarm_hand", depleted.ShowTrackPrefixes);
        Assert.Contains("Zombie_outerarm_upper", depleted.ShowTrackPrefixes);
        Assert.Equal("anim_screendoor", depleted.ParticleTrack);
        Assert.Equal("reanim/Zombie_screendoor3.png", depleted.Particle!.Image);
    }

    [Fact]
    public void Z07_FumeFlags_BodyDiesWhileShieldStillAttached_HeadDropsAtOneThird_ArmStaysDoorGated()
    {
        var host = new NullActorHost(0x8701u);
        var actor = Spawn("Z_07", host, 87001);
        Assert.Equal((270, 1100, 1, true), (actor.Health, actor.ShieldHealth, actor.ShieldType, actor.IsAlive));
        Assert.False(actor.ArmDropped || actor.HeadDropped || actor.DeathStarted);

        // Fume fires 20 damage with DAMAGE_HITS_SHIELD_AND_BODY (0x2): shield and body both lose 20.
        for (var hit = 1; hit <= 4; hit++)
            Assert.False(FumeHit(actor, host));
        Assert.Equal((190, 1020, 1, true), (actor.Health, actor.ShieldHealth, actor.ShieldType, actor.IsAlive));
        Assert.False(actor.ArmDropped || actor.HeadDropped);

        // Hit 5: body 170 < 2/3*270=180, but the DOOR shield is still attached -> DropArm returns.
        Assert.False(FumeHit(actor, host));
        Assert.Equal((170, 1000, 1), (actor.Health, actor.ShieldHealth, actor.ShieldType));
        Assert.True(actor.IsAlive && !actor.ArmDropped && !actor.ArmDropPending && !actor.ArmDropParticleRequested && !actor.HeadDropped);
        Assert.DoesNotContain("zombie_died", host.Cues);
        Assert.DoesNotContain(host.Events, e => e.Type is ActorEventType.ArmDropped or ActorEventType.HeadDropped);

        for (var hit = 6; hit <= 9; hit++)
            Assert.False(FumeHit(actor, host));
        // Hit 9: body 90 is not below 1/3*270=90 (strict <), so the head still holds.
        Assert.Equal((90, 920, 1), (actor.Health, actor.ShieldHealth, actor.ShieldType));
        Assert.False(actor.HeadDropped || actor.ArmDropped || actor.DeathStarted);

        // Hit 10: 70 < 90 -> DropHead; still shielded -> arm blocked.
        Assert.False(FumeHit(actor, host));
        Assert.Equal((70, 900, 1), (actor.Health, actor.ShieldHealth, actor.ShieldType));
        Assert.True(actor.IsAlive && actor.HeadDropped && actor.HeadDropParticleRequested && !actor.HeadDropPending);
        Assert.False(actor.ArmDropped || actor.DeathStarted);
        Assert.Single(host.Events, e => e.Type == ActorEventType.HeadDropped);
        Assert.DoesNotContain(host.Events, e => e.Type == ActorEventType.ArmDropped);
        Assert.Equal(1, host.Cues.Count(c => c == "zombie_died"));
        Assert.Single(host.LootRequests);
        Assert.Equal(ZombieLootReason.HeadThreshold, host.LootRequests[0].Reason);

        for (var hit = 11; hit <= 13; hit++)
            Assert.False(FumeHit(actor, host));
        // After 13 hits the body has 10 HP and the untouched-by-depletion door still has 840/1100.
        Assert.Equal((10, 840, 1, true), (actor.Health, actor.ShieldHealth, actor.ShieldType, actor.IsAlive));
        Assert.False(actor.DeathStarted || actor.ArmDropped);

        // Hit 14 is lethal to the body (270 - 14*20 = 0) while the door has 820 HP left.
        // ApplyDamage -> BeginDeath(death data now exists) -> PlayDeathAnim DropShield(1U) equivalent.
        Assert.True(FumeHit(actor, host));
        Assert.False(actor.IsAlive);
        Assert.Equal((0, ActorPhase.Dying), (actor.Health, actor.Phase));
        Assert.True(actor.DeathStarted);
        Assert.Contains(actor.DeathAnimation, new[] { "anim_death", "anim_death2" });
        Assert.InRange(actor.DeathRateFps, 24f, 30f);
        var frames = actor.DeathAnimation == "anim_death2" ? 33 : 39;
        Assert.Equal((int)MathF.Ceiling(frames / actor.DeathRateFps * 100f), actor.DeathAnimationTicks);
        Assert.InRange(actor.DeathAnimationTicks, 110, 163);
        Assert.Equal((-1, 0), (actor.CorpseFade, actor.DeathTicks));
        Assert.False(actor.RemoveRequested);
        // Door dropped by death, not by shield arithmetic: it still had 820 HP before DropShieldAtDeath.
        Assert.Equal((0, 0), (actor.ShieldHealth, actor.ShieldType));
        Assert.False(actor.ShieldDropParticleSuppressed);
        Assert.False(actor.ArmDropped);
        Assert.True(actor.HeadDropped);
        Assert.Equal(1, host.Cues.Count(c => c == "zombie_died"));
        Assert.Single(host.Events, e => e.Type == ActorEventType.Died);
        // The head-threshold DropLoot already fired on hit 10; death must not roll loot again.
        Assert.Single(host.LootRequests);
        Assert.Equal(ZombieLootReason.HeadThreshold, host.LootRequests[0].Reason);
    }

    [Fact]
    public void Z07_DeathTimeline_Plays39Or33FramesAtRate_ThenHolds100Ticks_Fades10_RemovedAfter202()
    {
        var host = new NullActorHost(0x8703u);
        var actor = Spawn("Z_07", host, 87003);
        host.Events.Clear();
        host.Cues.Clear();
        for (var hit = 1; hit <= 14; hit++)
        {
            var died = FumeHit(actor, host);
            Assert.Equal(hit == 14, died);
        }
        var animTicks = actor.DeathAnimationTicks;
        Assert.InRange(animTicks, 110, 163);
        Assert.True(animTicks + 99 > 202, "worst case (anim_death2 @30fps) must outlive the legacy 200-tick fallback");
        Assert.Equal(-1, actor.CorpseFade);
        Assert.Equal(0, actor.DeathTicks);
        Assert.False(actor.RemoveRequested);
        Assert.Equal((0, 0), (actor.ShieldHealth, actor.ShieldType));

        int landed = -1, firstFade = -1, removed = -1, fallingTick = -1;
        float alphaAtFade5 = -1f;
        for (var i = 1; i <= animTicks + 140 && removed < 0; i++)
        {
            host.Advance();
            ActorSimulation.Step(actor, host);
            if (actor.FallingSoundTriggered && fallingTick < 0) fallingTick = i;
            if (i < animTicks)
            {
                Assert.False(actor.RemoveRequested, $"removed early at T+{i}");
                Assert.Equal(-1, actor.CorpseFade);
                Assert.Equal(i, actor.DeathTicks);
                Assert.Equal(1f, actor.CorpseAlpha);
                Assert.Equal(Math.Min(actor.Definition.Death!.FramesFor(actor.DeathAnimation) - 1f, i * actor.DeathRateFps / 100f), actor.DeathAnimationFrame, 4);
            }
            if (actor.CorpseFade >= 0 && landed < 0) landed = i;
            if (actor.CorpseFade > 0 && actor.CorpseFade < 10 && firstFade < 0) firstFade = i;
            if (actor.CorpseFade == 5) alphaAtFade5 = actor.CorpseAlpha;
            if (actor.CorpseFade >= 0 && actor.CorpseFade <= 100)
                Assert.Equal(Math.Clamp(actor.CorpseFade / 10f, 0f, 1f), actor.CorpseAlpha, 4);
            if (actor.RemoveRequested) removed = i;
        }

        Assert.Equal(animTicks + 1, landed);      // R129: clip completes end of N; fade starts N+1 (100→99)
        Assert.Equal(animTicks + 91, firstFade);  // alpha first drops below 1 at fade=9 on N+91
        Assert.Equal(0.5f, alphaAtFade5, 4);
        Assert.Equal(animTicks + 100, removed);  // 99 further fade ticks after N+1 -> removal N+100
        Assert.True(removed > 202, $"legacy bridge fallback removed at +201/202; timeline removed at +{removed}");
        Assert.True(actor.RemoveRequested);
        Assert.Equal(ActorPhase.Dead, actor.Phase);
        Assert.Equal(animTicks + 100, actor.DeathTicks);
        Assert.Equal(0, actor.CorpseFade);
        Assert.Equal(0f, actor.CorpseAlpha);
        Assert.Equal(1f, actor.DeathAnimTime);
        Assert.Equal(1, host.Cues.Count(c => c == "zombie_falling"));
        Assert.InRange(fallingTick, 60, 110);
        Assert.Single(host.Events, e => e.Type == ActorEventType.Removed);
        // No duplicate Removed after the corpse is gone.
        host.Advance();
        ActorSimulation.Step(actor, host);
        Assert.Single(host.Events, e => e.Type == ActorEventType.Removed);
        Assert.Equal(animTicks + 100, actor.DeathTicks);
    }

    [Fact]
    public void Z07_BeginDeath_RollsRate24To30AndRandomlyPicksAnimDeathOrDeath2()
    {
        var host = new NullActorHost(0x8704u);
        var clips = new HashSet<string>();
        var rates = new List<float>();
        for (var i = 0; i < 64; i++)
        {
            var actor = Spawn("Z_07", host, 9000 + i);
            for (var hit = 1; hit <= 14; hit++) FumeHit(actor, host);
            Assert.True(actor.DeathStarted);
            clips.Add(actor.DeathAnimation);
            rates.Add(actor.DeathRateFps);
            var frames = actor.DeathAnimation == "anim_death2" ? 33 : 39;
            Assert.Equal(frames, actor.Definition.Death!.FramesFor(actor.DeathAnimation));
            Assert.Equal((int)MathF.Ceiling(frames / actor.DeathRateFps * 100f), actor.DeathAnimationTicks);
            Assert.Equal((0, 0), (actor.ShieldHealth, actor.ShieldType));
        }
        Assert.Equal(new[] { "anim_death", "anim_death2" }, clips.OrderBy(c => c, StringComparer.Ordinal).ToArray());
        Assert.Contains(rates, r => r < 25f);
        Assert.Contains(rates, r => r > 29f);
        Assert.True(rates.Max() - rates.Min() > 4f);
    }

    [Fact]
    public void Z07_ShieldDepletedWhileAlive_ThenBodyThresholdDropsArmNormally()
    {
        // Once the door is gone alive (shield-only path), the DOOR gate no longer blocks DropArm.
        var host = new NullActorHost(0x8705u);
        var actor = Spawn("Z_07", host, 87005);
        Assert.Equal(1100, ActorSimulation.ApplyShieldOnlyDamage(actor, 1100, host));
        Assert.Equal((0, 0, 270, true), (actor.ShieldHealth, actor.ShieldType, actor.Health, actor.IsAlive));
        Assert.False(FumeHit(actor, host)); // hp 270 -> 250: still above the arm threshold
        Assert.Equal(250, actor.Health);
        Assert.False(actor.ArmDropped || actor.HeadDropped);
        Assert.False(ActorSimulation.ApplyDamage(actor, 80, DamageKind.Normal, host)); // 170 < 180
        Assert.True(actor.IsAlive && actor.ArmDropped && actor.ArmDropParticleRequested && !actor.HeadDropped);
        Assert.Single(host.Cues, c => c == "zombie_died");
    }
}
