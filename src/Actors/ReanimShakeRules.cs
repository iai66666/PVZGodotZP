using System;
using PVZGodotZP.Core;

namespace PVZGodotZP.Actors;

/// <summary>
/// v1.0.10 Doom-shroom explosion track shake (1051 Reanimator.cpp 479-489 + 1043-1046;
/// Plant.cpp 1595-1600).
///
/// Plant::UpdateDoomShroom sets the live body reanimation to anim_explode @23fps,
/// PLAY_ONCE_AND_HOLD, and calls SetShakeOverride on three tracks:
///   DoomShroom_head1 = 1.0, DoomShroom_head2 = 2.0, DoomShroom_head3 = 2.0.
/// Reanimation::Update (one call per 100 Hz tick from Plant::UpdateReanim) then walks the
/// tracks in definition order and, for every track whose shake override is non-zero:
///   mShakeX = RandRangeFloat(-amount, amount);
///   mShakeY = RandRangeFloat(-amount, amount);
/// DrawTrack adds (mShakeX, mShakeY) to that track's final matrix in screen space.
///
/// RandRangeFloat(min,max) = Rand(max-min) + min = one 31-bit draw scaled to [0,max-min].
/// DoomShroom.json track order is anim_sleep, anim_explode, anim_idle, DoomShroom_body,
/// DoomShroom_head1, DoomShroom_head2, DoomShroom_head3, DoomShroom_sleepinghead: the three
/// shaken tracks are therefore consecutive (index 4,5,6), X then Y each. This rule consumes
/// exactly 6 draws per active tick on the shared board RNG, in the same place as the source
/// (end of Plant::Update, after Animate/UpdateBlink), and stores the offsets on ActorInstance.
/// The override only exists while the state that set it is live: it is applied when the
/// stateAnimations entry with shakeOverrides is the actor's current State, the actor is a live
/// awake in-play plant, its body reanimation still exists, and its removal has not been
/// requested. v1.0.27 A06: Plant::Squish already ran RemoveEffects(), and a lethal-health
/// plant gets Die()->RemoveEffects() before Plant::UpdateReanim; both therefore have no
/// body reanimation to consume the 2 draws per override track. The old early-exit set missed
/// both cases and advanced the shared RNG six extra times.
/// </summary>
public static class ReanimShakeRules
{
    public const int MaxSlots = 3;

    /// <summary>State entry that carries the shake override list for this actor (null when none).</summary>
    public static StateAnimationDefinition? ActiveEntry(ActorInstance? actor)
    {
        if (actor is null || !actor.IsPlant || actor.IsPreview || !actor.AiEnabled || !actor.IsAlive ||
            actor.RemoveRequested || actor.Sleeping || actor.Squished || actor.Health <= 0)
            return null;
        var entries = actor.Definition.StateAnimations;
        if (entries is null || entries.Count == 0)
            return null;
        for (var i = 0; i < entries.Count; i++)
        {
            var entry = entries[i];
            if (entry.State == actor.State && entry.ShakeOverrides is { Count: > 0 })
                return entry;
        }
        return null;
    }

    /// <summary>One Reanimation::Update pass (100 Hz): consume the two draws per override track.</summary>
    public static void Tick(ActorInstance actor, Mt19937 rng)
    {
        ArgumentNullException.ThrowIfNull(actor);
        ArgumentNullException.ThrowIfNull(rng);
        var entry = ActiveEntry(actor);
        if (entry?.ShakeOverrides is not { Count: > 0 } overrides)
        {
            Clear(actor);
            return;
        }
        var n = Math.Min(overrides.Count, MaxSlots);
        float x0 = 0f, y0 = 0f, x1 = 0f, y1 = 0f, x2 = 0f, y2 = 0f;
        for (var i = 0; i < n; i++)
        {
            var amount = overrides[i].Amount;
            float x, y;
            if (amount > 0f)
            {
                x = -amount + (float)rng.NextFloatRange(amount * 2f);
                y = -amount + (float)rng.NextFloatRange(amount * 2f);
            }
            else
            {
                x = 0f; y = 0f;
            }
            switch (i)
            {
                case 0: x0 = x; y0 = y; break;
                case 1: x1 = x; y1 = y; break;
                default: x2 = x; y2 = y; break;
            }
        }
        actor.ReanimShake0X = x0; actor.ReanimShake0Y = y0;
        actor.ReanimShake1X = x1; actor.ReanimShake1Y = y1;
        actor.ReanimShake2X = x2; actor.ReanimShake2Y = y2;
    }

    public static void Clear(ActorInstance actor)
    {
        actor.ReanimShake0X = 0f; actor.ReanimShake0Y = 0f;
        actor.ReanimShake1X = 0f; actor.ReanimShake1Y = 0f;
        actor.ReanimShake2X = 0f; actor.ReanimShake2Y = 0f;
    }

    public static float OffsetX(ActorInstance actor, int slot) => slot switch
    {
        0 => actor.ReanimShake0X,
        1 => actor.ReanimShake1X,
        2 => actor.ReanimShake2X,
        _ => 0f,
    };

    public static float OffsetY(ActorInstance actor, int slot) => slot switch
    {
        0 => actor.ReanimShake0Y,
        1 => actor.ReanimShake1Y,
        2 => actor.ReanimShake2Y,
        _ => 0f,
    };
}
