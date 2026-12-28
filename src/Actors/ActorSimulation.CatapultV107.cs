using System;
using PVZGodotZP.Core;

namespace PVZGodotZP.Actors;

/// <summary>v1.0.7 Z_23 CATAPULT death: Zombie::CatapultDeath 6541-6560 + UpdateDeath 9277-9286.</summary>
public static partial class ActorSimulation
{
    /// <summary>DAMAGE_SPIKE: FOLEY_TIRE_POP; PHASE_ZOMBIE_DYING; ZAMBONI_TIRE at +(29,114),
    /// renderOrder+1; attached ZAMBONI_SMOKE at +(47,77); mVelX=0; anim_bounce
    /// PLAY_ONCE_AND_HOLD blend10 @12fps; mPhaseCounter=280.</summary>
    private static void BeginCatapultSpikeDeath(ActorInstance actor, IActorHost host, ComponentDefinition profile)
    {
        var deathTicks = Math.Max(0, profile.GetInt("spikeDeathTicks", 280));
        var deathCue = profile.GetString("spikeDeathCue", "tire_pop");
        if (deathCue.Length > 0) host.PlayCue(deathCue);
        var tire = profile.GetString("spikeTireParticle", "zamboni_tire");
        if (tire.Length > 0)
            host.ReportActorEvent(new ActorEvent(ActorEventType.Particle, actor.Handle, actor.ActorId, 0,
                ActorRenderOrderRules.ZombieEffectZ(actor), 0, 0,
                actor.X + profile.GetFloat("spikeTireOffsetX", 29f),
                actor.Y + profile.GetFloat("spikeTireOffsetY", 114f), 0, tire));
        // AddAttachedParticle(47,77,ZAMBONI_SMOKE): one 20-tick system following the dying body.
        // mVelX becomes 0, so reporting its initial world position is equivalent to attachment.
        var smoke = profile.GetString("spikeSmokeParticle", "zamboni_smoke");
        if (smoke.Length > 0)
            host.ReportActorEvent(new ActorEvent(ActorEventType.Particle, actor.Handle, actor.ActorId, 0,
                ActorRenderOrderRules.ZombieEffectZ(actor, 0), 0, 0,
                actor.X + profile.GetFloat("spikeSmokeOffsetX", 47f),
                actor.Y + profile.GetFloat("spikeSmokeOffsetY", 77f), 0, smoke));
        actor.Speed = 0f;
        actor.ComponentOwnsWalk = true;
        actor.CatapultDamageStage = 2;
        actor.CatapultSpikeDeathActive = true;
        actor.CatapultSpikeDeathTicks = deathTicks;
        actor.CatapultSpikeDeathElapsed = 0;
    }

    /// <summary>UpdateDeath 9277-9286: counter-- every 100 Hz tick; at 0 Add CATAPULT_EXPLOSION at
    /// +(80,60) renderOrder+1, DieWithLoot, FOLEY_EXPLOSION. No fade, corpse or anim_death.</summary>
    private static void StepCatapultSpikeDeath(ActorInstance actor, IActorHost host)
    {
        actor.CatapultSpikeDeathElapsed++;
        if (actor.CatapultSpikeDeathTicks > 0) actor.CatapultSpikeDeathTicks--;
        if (actor.CatapultSpikeDeathTicks > 0)
        {
            CatapultShakeRules.Tick(actor, host.Rng);
            return;
        }
        var profile = actor.Definition.FindComponent("catapult");
        var explosion = profile?.GetString("explosionParticle", "catapult_explosion") ?? "catapult_explosion";
        if (explosion.Length > 0)
            host.ReportActorEvent(new ActorEvent(ActorEventType.Particle, actor.Handle, actor.ActorId, 0,
                ActorRenderOrderRules.ZombieEffectZ(actor), 0, 0,
                actor.X + (profile?.GetFloat("explosionOffsetX", 80f) ?? 80f),
                actor.Y + (profile?.GetFloat("explosionOffsetY", 60f) ?? 60f), 0, explosion));
        actor.FinishCatapultSpikeDeath();
        RequestZombieLoot(actor, host, ZombieLootReason.DieWithLoot);
        host.ReportActorEvent(new ActorEvent(ActorEventType.Died, actor.Handle, actor.ActorId, 0,
            actor.Definition.LegacyIndex, actor.Row, 0, actor.X, actor.Y));
        host.PlayCue(profile?.GetString("explosionCue", "explosion") ?? "explosion");
    }
}