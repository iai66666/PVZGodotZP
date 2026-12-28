using System;
using PVZGodotZP.Core;

namespace PVZGodotZP.Actors;

/// <summary>Zombie::UpdateReanim 5310-5327 for ZOMBIE_CATAPULT: PHASE_ZOMBIE_DYING uses
/// EASE_OUT from animTime .7..1 (anim_bounce 15f at 12fps = 125 ticks); live body below
/// 200 HP gets ±1 px. Both branches consume two RandRangeFloat draws per tick from the
/// shared board RNG exactly as the source. Only the body overlay draw offset is changed.</summary>
public static class CatapultShakeRules
{
    private static float Roll(Mt19937 rng, float min, float max)
    {
        if (max <= min) return min;
        return min + (float)rng.NextFloatRange(max - min);
    }

    public static void Tick(ActorInstance actor, Mt19937 rng)
    {
        actor.CatapultShakeX = 0f;
        actor.CatapultShakeY = 0f;
        if (actor is null || !actor.IsCatapultZombie) return;
        var profile = actor.Definition.FindComponent("catapult");
        if (profile is null) return;
        if (actor.CatapultSpikeDeathActive)
        {
            var rate = profile.GetFloat("spikeBounceRateFps", 12f);
            var frames = Math.Max(1, profile.GetInt("spikeBounceFrames", 15));
            var animTime = Math.Min(1f, actor.CatapultSpikeDeathElapsed * rate * 0.01f / frames);
            var start = profile.GetFloat("dyingShakeStart", 0.7f);
            var end = profile.GetFloat("dyingShakeEnd", 1.0f);
            var span = Math.Max(0.0001f, end - start);
            var u = Math.Clamp((animTime - start) / span, 0f, 1f);
            var easeOut = 2f * u - u * u;
            actor.CatapultShakeX = Roll(rng, -easeOut, easeOut);
            actor.CatapultShakeY = Roll(rng, -easeOut, easeOut);
            return;
        }
        if (!actor.IsAlive || actor.AshDeathStarted) return;
        if (actor.BodyHealth < 200f)
        {
            var amp = profile.GetFloat("lowHealthShakeAmplitude", 1f);
            actor.CatapultShakeX = Roll(rng, -amp, amp);
            actor.CatapultShakeY = Roll(rng, -amp, amp);
        }
    }
}