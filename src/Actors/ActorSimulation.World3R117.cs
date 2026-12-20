using System;

namespace PVZGodotZP.Actors;

/// <summary>
/// r116 3-7 Z_13 ZOMBONI DAMAGE_SPIKE death path. Source Zombie.cpp:
///  - TakeBodyDamage 7844-7857: on DAMAGE_SPIKE override the two body-damage images to
///    DAMAGE2 and call ZamboniDeath(flags) immediately (even if body health remains > 0).
///  - ZamboniDeath(SPIKE) 6505-6532: mFlatTires=true; FOLEY_TIRE_POP; PHASE_ZOMBIE_DYING;
///    PARTICLE_ZAMBONI_TIRE at mPos+(29,114), mRenderOrder+1; mVelX=0;
///    Rand(4)==0 &amp;&amp; mPosX&lt;600 -> anim_wheelie2@10fps else attached ZAMBONI_SMOKE on track
///    zombie_zamboni_1 + (35,85) &amp; anim_wheelie1@12fps; mPhaseCounter=280.
///  - UpdateDeath 9258-9276: decrement mPhaseCounter each 100 Hz tick; at 0:
///    anim_wheelie2 showing -> PARTICLE_ZAMBONI_EXPLOSION2, else ZAMBONI_EXPLOSION at
///    mPos+(80,60) renderOrder+1; DieWithLoot(); FOLEY_EXPLOSION.
/// The 280-tick countdown is owned here in StepDeath; all other (non-spike) deaths keep the
/// existing 3-6 immediate explosion branch untouched.
/// </summary>
public static partial class ActorSimulation
{
    private static void BeginZamboniSpikeDeath(ActorInstance actor, IActorHost host, ComponentDefinition profile)
    {
        var deathTicks = Math.Max(0, profile.GetInt("spikeDeathTicks", 280));
        var tireParticle = profile.GetString("spikeTireParticle", "zamboni_tire");
        var deathCue = profile.GetString("spikeDeathCue", "tire_pop");
        if (deathCue.Length > 0)
            host.PlayCue(deathCue);
        if (tireParticle.Length > 0)
        {
            host.ReportActorEvent(new ActorEvent(ActorEventType.Particle, actor.Handle, actor.ActorId, 0,
                actor.Row * 10 + profile.GetInt("spikeTireZOffset", 2), 0, 0,
                actor.X + profile.GetFloat("spikeTireOffsetX", 29f),
                actor.Y + profile.GetFloat("spikeTireOffsetY", 114f), 0, tireParticle));
        }
        actor.Speed = 0f; // mVelX = 0
        actor.ZamboniFlatTires = true;
        actor.ZamboniDamageStage = 2;
        actor.ZamboniSpikeDeathActive = true;
        actor.ZamboniSpikeDeathTicks = deathTicks;
        actor.ZamboniSpikeDeathElapsed = 0;
        // Source condition: Rand(4) == 0 && mPosX < 600. The draw always happens.
        var chance = Math.Max(1, profile.GetInt("spikeWheelieChance", 4));
        var roll = host.Rng.NextBelow(chance);
        var wheelie2 = roll == 0 && actor.X < profile.GetFloat("spikeWheelie2MaxX", 600f);
        actor.ZamboniWheelieKind = wheelie2 ? 2 : 1;
    }

    private static void StepZamboniSpikeDeath(ActorInstance actor, IActorHost host)
    {
        actor.ZamboniSpikeDeathElapsed++;
        if (actor.ZamboniSpikeDeathTicks > 0)
            actor.ZamboniSpikeDeathTicks--;
        if (actor.ZamboniSpikeDeathTicks > 0)
        {
            // r122 UpdateDeath tail still calls UpdateReanim for the live wheelie (shake).
            ZamboniShakeRules.Tick(actor, host.Rng);
            return;
        }
        var profile = actor.Definition.FindComponent("zamboni");
        var wheelie2 = actor.ZamboniWheelieKind == 2;
        var particle = wheelie2
            ? profile?.GetString("spikeExplosion2Particle", "zamboni_explosion2") ?? "zamboni_explosion2"
            : profile?.GetString("explosionParticle", "zamboni_explosion") ?? "zamboni_explosion";
        if (particle.Length > 0)
        {
            host.ReportActorEvent(new ActorEvent(ActorEventType.Particle, actor.Handle, actor.ActorId, 0,
                actor.Row * 10 + profile?.GetInt("spikeExplosionZOffset", 2) ?? actor.Row * 10 + 2, 0, 0,
                actor.X + profile?.GetFloat("explosionOffsetX", 80f) ?? actor.X + 80f,
                actor.Y + profile?.GetFloat("explosionOffsetY", 60f) ?? actor.Y + 60f, 0, particle));
        }
        host.PlayCue(profile?.GetString("explosionCue", "explosion") ?? "explosion");
        actor.FinishZamboniSpikeDeath();
        RequestZombieLoot(actor, host, ZombieLootReason.DieWithLoot);
        host.ReportActorEvent(new ActorEvent(ActorEventType.Died, actor.Handle, actor.ActorId, 0,
            actor.Definition.LegacyIndex, actor.Row, 0, actor.X, actor.Y));
    }
}
