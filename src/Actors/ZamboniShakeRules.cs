using System;
using PVZGodotZP.Core;

namespace PVZGodotZP.Actors;

/// <summary>
/// r122 Zombie::UpdateReanim 5310-5327 for ZOMBIE_ZAMBONI (and CATAPULT): every 100 Hz zombie
/// update ends with UpdateReanim, which offsets the body overlay by two RandRangeFloat draws:
///   PHASE_ZOMBIE_DYING: aShakeRange = PvzpAnimateCurveFloatTime(0.7,1.0,aBodyReanim.mAnimTime,0,1,EASE_OUT);
///                       mAnimX/Y += RandRangeFloat(-aShakeRange,aShakeRange);
///   else bodyHealth < 200: mAnimX/Y += RandRangeFloat(-1,1);
/// The drawn position is GetDrawPosOrigin + (anOffsetX,anOffsetY) i.e. exactly the existing
/// visual-root base plus this shake delta. The draws use the shared board RNG and happen on
/// every awake tick (also while ice-immobilised: UpdateReanim still runs). For the spike
/// wheelie death the shake animTime is the wheelie clip mAnimTime = elapsed*rate*.01/frames.
/// The public state fields are read by ZombieActor.ApplyVisualState as an extra Sprite draw
/// offset (never alters State.X/Y, collision, shadow or RNG during rendering).
/// </summary>
public static class ZamboniShakeRules
{
    private static float Roll(Mt19937 rng, float min, float max)
    {
        if (max <= min) return min;
        return min + (float)rng.NextFloatRange(max - min);
    }

    public static void Tick(ActorInstance actor, Mt19937 rng)
    {
        actor.ZamboniShakeX = 0f;
        actor.ZamboniShakeY = 0f;
        if (actor is null || !actor.IsZombie || !actor.Definition.HasComponent("zamboni"))
            return;
        var profile = actor.Definition.FindComponent("zamboni");
        if (profile is null)
            return;
        if (actor.Phase == ActorPhase.Dying)
        {
            if (!actor.ZamboniSpikeDeathActive)
                return;
            var wheelie2 = actor.ZamboniWheelieKind == 2;
            var rate = wheelie2 ? profile.GetFloat("spikeWheelie2RateFps", 10f)
                : profile.GetFloat("spikeWheelie1RateFps", 12f);
            var frames = Math.Max(1, profile.GetInt(wheelie2 ? "spikeWheelie2Frames" : "spikeWheelie1Frames",
                wheelie2 ? 33 : 16));
            // The dying shake samples aBodyReanim->mAnimTime before its Update(), i.e. the
            // wheelie clip's normalized time at the start of this tick's draw pass.
            var animTime = Math.Min(1f, actor.ZamboniSpikeDeathElapsed * rate * 0.01f / frames);
            var start = profile.GetFloat("dyingShakeStart", 0.7f);
            var end = profile.GetFloat("dyingShakeEnd", 1.0f);
            var span = Math.Max(0.0001f, end - start);
            var u = Math.Clamp((animTime - start) / span, 0f, 1f);
            var easeOut = 2f * u - u * u;
            var range = easeOut; // 0..1
            actor.ZamboniShakeX = Roll(rng, -range, range);
            actor.ZamboniShakeY = Roll(rng, -range, range);
            return;
        }
        if (!actor.IsAlive || actor.AshDeathStarted)
            return;
        var threshold = profile.GetFloat("lowHealthThreshold", 200f);
        if (actor.BodyHealth < threshold)
        {
            var amp = profile.GetFloat("lowHealthShakeAmplitude", 1f);
            actor.ZamboniShakeX = Roll(rng, -amp, amp);
            actor.ZamboniShakeY = Roll(rng, -amp, amp);
        }
    }
}