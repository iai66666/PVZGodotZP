using System;
using System.Linq;
using PVZGodotZP.Core;

namespace PVZGodotZP.Actors;

/// <summary>
/// r116 3-7 P_22 SPIKEWEED (Plant.cpp:1268-1312 UpdateSpikeweed, 4771-4905 FindTargetZombie,
/// 5138-5191 GetPlantRect/GetPlantAttackRect, 674-718 DoRowAreaDamage, 669-672 IsSpiky).
/// Data-driven: every number/animation/cue comes from the actors.json 'spikeweed' component.
/// The plant remains low-profile implicitly: ActorSceneBridge.TryGetPlantTarget never offers
/// a spiky plant as chew target unless it is a potted/water plant (none in 3-7) - the same
/// source CanTargetPlant 6366-6374 rule; walkers keep walking over it, this component then
/// finds them with the ordinary Plant::FindTargetZombie reach.
///
/// State machine (100 Hz):
///  - NOTREADY (0): when FindTargetZombie(row, WEAPON_PRIMARY) succeeds -> SpikeweedAttack():
///    PlayBodyReanim(anim_attack, PLAY_ONCE_AND_HOLD, 20, 18.0f), PlaySample(SOUND_THROW),
///    mState=ATTACKING(1), mStateCountdown=100. No damage on the start tick.
///  - ATTACKING: UpdateAbilities already decremented mStateCountdown before the call:
///    countdown 0 -> NOTREADY (the source else-if does NOT re-attack in that tick);
///    countdown 75 -> DoRowAreaDamage(20, flags 33).
///    Reanim loopCount > 0 -> PlayIdleAnim(RandRangeFloat(12,15)): the one shared board-RNG
///    draw happens at the tick the 10-frame clip completes at 18 fps (56 ticks).
///  - The state stays ATTACKING through the whole 100 ticks; the next attack starts on the
///    following tick if a target still exists.
/// </summary>
public sealed class SpikeweedComponent : IActorComponent
{
    public const int StateNotReady = 0;
    public const int StateAttacking = 1;
    private readonly int _attackTicks;
    private readonly int _damageAtCountdown;
    // R146 P47 SPIKEROCK: two hits per attack at countdown 70 and 32; each spike reaction
    // vehicle hit calls SpikeRockTakeDamage (restart attack + lose 50 HP) instead of Die.
    private readonly int[] _damageAtCountdowns;
    private readonly int _selfDamagePerVehicleHit;
    private readonly int _damage;
    private readonly DamageFlags _flags;
    private readonly DamageRangeFlags _rangeFlags;
    private readonly float _attackOffsetX;
    private readonly float _attackWidth;
    private readonly string _attackAnimation;
    private readonly float _attackRateFps;
    private readonly int _attackAnimationFrames;
    private readonly float _idleRateMinFps;
    private readonly float _idleRateMaxFps;
    private readonly string _attackCue;
    private readonly string _hitCue;
    private readonly int _attackClipTicks;

    public SpikeweedComponent(ComponentDefinition definition)
    {
        _attackTicks = Math.Max(1, definition.GetInt("attackTicks", 100));
        _damageAtCountdown = Math.Clamp(definition.GetInt("damageAtCountdown", 75), 1, _attackTicks);
        var countdowns = definition.GetIntList("damageAtCountdowns");
        _damageAtCountdowns = countdowns.Count > 0 ? countdowns.Where(c => c > 0 && c <= _attackTicks).Distinct().ToArray()
                                                    : new[] { _damageAtCountdown };
        _selfDamagePerVehicleHit = Math.Max(0, definition.GetInt("vehicleSelfDamage", 0));
        _damage = Math.Max(0, definition.GetInt("damage", 20));
        _flags = (DamageFlags)definition.GetInt("damageFlagsRaw", 33);
        _rangeFlags = (DamageRangeFlags)definition.GetInt("damageRangeFlags", 1);
        _attackOffsetX = definition.GetFloat("attackOffsetX", 20f);
        _attackWidth = Math.Max(1f, definition.GetFloat("attackWidth", 30f));
        _attackAnimation = definition.GetString("attackAnimation", "anim_attack");
        _attackRateFps = Math.Max(0.01f, definition.GetFloat("attackRateFps", 18f));
        _attackAnimationFrames = Math.Max(1, definition.GetInt("attackAnimationFrames", 10));
        _idleRateMinFps = definition.GetFloat("idleRateMinFps", 12f);
        _idleRateMaxFps = definition.GetFloat("idleRateMaxFps", 15f);
        _attackCue = definition.GetString("attackCue", "spikeweed_throw");
        _hitCue = definition.GetString("hitCue", "splat");
        // Reanimation::Update adds mAnimRate*0.01/mFrameCount per 100 Hz tick. A 10-frame clip
        // at 18 fps takes ceil(10*100/18)=56 ticks to reach loopCount 1.
        _attackClipTicks = (int)MathF.Ceiling(_attackAnimationFrames * 100f / _attackRateFps);
    }

    public string Type => "spikeweed";
    public int AttackClipTicks => _attackClipTicks;
    public string AttackAnimation => _attackAnimation;
    public float AttackRateFps => _attackRateFps;
    public int AttackTicks => _attackTicks;
    public int DamageAtCountdown => _damageAtCountdown;
    public int Damage => _damage;
    public float AttackOffsetX => _attackOffsetX;
    public float AttackWidth => _attackWidth;
    public DamageFlags Flags => _flags;
    public DamageRangeFlags RangeFlags => _rangeFlags;

    public void OnSpawn(ActorInstance actor, ActorContext context)
    {
        actor.State = StateNotReady;
        actor.StateTimer = 0;
        actor.SpikeweedAttackTicks = 0;
        actor.SpikeweedAttackClipDone = false;
        actor.SpikeweedIdleRateFps = 0f;
        actor.SpikeweedAttackCount = 0;
        actor.SpikeweedHitCount = 0;
        actor.SpikeweedVehicleHitCount = 0;
        actor.SpikeweedSelfDestructed = false;
    }

    public void Tick(ActorInstance actor, ActorContext context)
    {
        if (!actor.IsAlive || actor.RemoveRequested)
            return;
        if (actor.State == StateAttacking)
        {
            // Plant::UpdateAbilities 2547-2548 decrements mStateCountdown before UpdateSpikeweed.
            if (actor.StateTimer > 0)
                actor.StateTimer--;
            if (actor.StateTimer == 0)
            {
                actor.State = StateNotReady;
            }
            else if (Array.IndexOf(_damageAtCountdowns, actor.StateTimer) >= 0)
            {
                HitRow(actor, context);
            }
            // UpdateSpikeweed 1303-1306 (inside the original ATTACKING branch, after the
            // countdown work, including the tick that just switched to NOTREADY): once the
            // attack clip has completed, PlayIdleAnim(RandRangeFloat(12.0,15.0)).
            if (actor.StateTimer > 0)
            {
                actor.SpikeweedAttackTicks++;
                // At the entry tick the clip already received update #1. PlayIdleAnim is
                // observed at the top of the NEXT tick after the 84th/56th update completes,
                // so the one-shot must stay on its final authored frame through that tick.
                if (!actor.SpikeweedAttackClipDone && actor.SpikeweedAttackTicks > _attackClipTicks)
                {
                    actor.SpikeweedAttackClipDone = true;
                    var span = _idleRateMaxFps - _idleRateMinFps;
                    var idleRate = _idleRateMinFps +
                        (span > 0f ? (float)context.Rng.NextFloatRange(span) : 0f);
                    // UpdateSpikeweed 1300-1303: PlayIdleAnim(RandRangeFloat(12,15)) consumes the
                    // roll first; in IZ PlayIdleAnim then sets mAnimRate=0 (Plant.cpp 5270-5273).
                    actor.SpikeweedIdleRateFps = actor.IZombieFrozenAnimation ? 0f : idleRate;
                    if (actor.IZombieFrozenAnimation) actor.BodyAnimationRateFps = 0f;
                }
            }
            return; // the source 'else if (FindTargetZombie...)': no attack restart on the 0 tick
        }
        if (HasTarget(actor, context))
            StartAttack(actor, context);
    }

    private bool HasTarget(ActorInstance actor, ActorContext context)
    {
        var left = actor.X + _attackOffsetX;
        return context.Host.TryGetZombieTargetInAttackSpan(actor, left, left + _attackWidth, _rangeFlags, out _);
    }

    private void StartAttack(ActorInstance actor, ActorContext context)
    {
        // SpikeweedAttack 1268-1280: anim_attack PLAY_ONCE_AND_HOLD blend20 18 fps, throw sample,
        // mState=ATTACKING, mStateCountdown=100.
        actor.State = StateAttacking;
        actor.StateTimer = _attackTicks;
        // SpikeweedAttack plays before Plant::UpdateReanim at the end of this same tick;
        // source mAnimTime therefore has one 18fps/frameCount update already. Store the
        // 1-based number of completed updates so presentation seeks the pose actually
        // visible after the tick (entry frame cursor = 1*18/100*(N-1)/N, not 0).
        actor.SpikeweedAttackTicks = 1;
        actor.SpikeweedAttackClipDone = false;
        actor.SpikeweedAttackCount++;
        if (_attackCue.Length > 0)
            context.Cue(_attackCue);
    }

    /// <summary>Plant::SpikeRockTakeDamage 647-667 -> SpikeweedAttack 1272-1279: only enter
    /// ATTACKING (fresh countdown100/AttackCount++/cue) when state is not already ATTACKING.
    /// A vehicle hit lands during ATTACKING, so it loses50 HP without resetting countdown.
    /// Gargantuar SMASH can call this from another state, where it may start a new attack.</summary>
    public void SpikeRockTakeDamage(ActorInstance actor, int amount, IActorHost host)
    {
        if (actor.State != StateAttacking)
            StartAttack(actor, new ActorContext(actor, host));
        actor.ApplyDamage(amount, DamageKind.Normal);
        if (actor.Health <= 0 || !actor.IsAlive)
        {
            actor.SpikeweedSelfDestructed = true;
            // Plant::SpikeRockTakeDamage 642-646: lethal vehicle counterdamage plays
            // FOLEY_SQUISH before Die(). ApplyDamage alone is silent for plants.
            host.PlayCue("squish");
            actor.RequestRemove();
        }
    }

    private void HitRow(ActorInstance actor, ActorContext context)
    {
        var left = actor.X + _attackOffsetX;
        var spec = new SpikeweedAttackSpec(actor.Handle, actor.Row, left, left + _attackWidth,
            _damage, _flags, _rangeFlags, _hitCue);
        var result = context.Host.SpikeweedAttackRequest(actor, in spec);
        actor.SpikeweedHitCount += result.Hits;
        actor.SpikeweedVehicleHitCount += result.VehicleHits;
        if (_selfDamagePerVehicleHit > 0)
        {
            // Plant::SpikeRockTakeDamage 647-667 called inside the per-victim DoRowAreaDamage
            // loop for every reaction hit: restart SpikeweedAttack (state/countdown100), then
            // lose 50 HP. Hidden bigspike tracks at <=300/<=150 are applied presentation-side
            // from SpikeweedDefinition params. Never use reaction.DestroysPlant for Spikerock.
            for (var i = 0; i < result.VehicleHits; i++)
                SpikeRockTakeDamage(actor, _selfDamagePerVehicleHit, context.Host);
            return;
        }
        if (result.DestroysPlant)
        {
            // Plant::DoRowAreaDamage 703-710: plain Spikeweed Die() after the 1800-damage vehicle hit.
            actor.SpikeweedSelfDestructed = true;
            actor.RequestRemove();
        }
    }
}
