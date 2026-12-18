using System;
using System.Collections.Generic;
using PVZGodotZP.Core;

namespace PVZGodotZP.Actors;

/// <summary>
/// Generic bite → chew → swallow plant. Local 1.0.0.1051 Plant::UpdateChomper 0x461320
/// (dispatched by UpdateAbilities 0x4632c0 for seed 6):
///   State 1 READY: FindTargetZombie → anim_bite PLAY_ONCE_AND_HOLD @24fps (25 frames),
///     machine state 0xA, mStateCountdown = 70. UpdateAbilities decrements mStateCountdown
///     BEFORE dispatch, and Plant::UpdateReanim advances anim_bite once at the end of the tick.
///   State 0xA BITING, countdown 0: PlayFoley(0x3D = FOLEY_BIGCHOMP), FindTargetZombie again.
///     Normal target → DieWithLoot (ChompRequest) and machine state 0xB; anim_bite KEEPS
///     RUNNING until its 105th update (mLoopCount>0), 35 ticks after the commit, and only then
///     switches to anim_chew. No target → machine state 0xC (MISSED): same anim_bite clip
///     simply finishes, no restart, no damage, and the plant is READY after those 35 ticks.
///     Gargantuar / Redeye Gargantuar / Boss (data: biteResistantLegacyIndices) take
///     FOLEY_SPLAT + TakeDamage(40) instead of DieWithLoot and enter state 0xC.
///   State 0xB GOT_ONE when anim_bite completes → anim_chew REANIM_LOOP @15fps (16 frames),
///     state 0xD DIGESTING, mStateCountdown = 4000.
///   State 0xD countdown 0 → anim_swallow PLAY_ONCE_AND_HOLD @12fps (28 frames), state 0xE.
///   State 0xE / 0xC when the one-shot clip completes → PlayIdleAnim(definition fps), READY.
///     (234 ticks for swallow from its start tick; local source plays NO swallow/gulp foley.)
/// Animation names/loops/rates come from the actor's stateAnimations data (PlantActor); clip
/// cursors are driven once per 100Hz simulation tick there. Public state values stay
/// 0/1/2/4/5; State 1 spans the wind-up and the post-chomp hold, as in the original
/// STATE_CHOMPER_BITING → STATE_CHOMPER_BITING_GOT_ONE pair. No actor/level id is branched
/// on here: the anti-swallow types and all timings/cues are component params in actors.json.
/// </summary>
public sealed class MeleeConsumeComponent : IActorComponent
{
    public const int StateReady = 0;
    public const int StateBiting = 1;
    public const int StateDigesting = 2;
    public const int StateSwallowing = 4;
    public const int StateMissed = 5;

    private readonly int _biteTicks;
    private readonly int _digestTicks;
    private readonly int _swallowTicks;
    // Original 0xB/0xC wait for anim_bite mLoopCount>0: ceil(25 frames / 24 fps * 100) = 105
    // body updates counted from the acquisition tick, i.e. 105 - 70 = 35 ticks after commit.
    private readonly int _biteRemainderTicks;
    private readonly float _attackOffsetX;
    private readonly float _attackWidth;
    private readonly float _bitingExtraRange;
    private readonly float _eatingExtraRange;
    private readonly string _biteCue;
    private readonly HashSet<int> _biteResistantLegacyIndices;
    private readonly int _biteResistantDamage;
    private readonly string _biteResistantCue;
    // Internal 0xB equivalent: chomp already landed, State still StateBiting while anim_bite
    // completes. OnSpawn resets it.
    private bool _gotOne;

    public MeleeConsumeComponent(ComponentDefinition definition)
    {
        _biteTicks = Math.Max(1, definition.GetInt("biteTicks", 70));
        _digestTicks = Math.Max(1, definition.GetInt("digestTicks", 4000));
        _swallowTicks = Math.Max(1, definition.GetInt("swallowTicks", 234));
        var biteAnimationTicks = Math.Max(_biteTicks, definition.GetInt("biteAnimationTicks", 105));
        _biteRemainderTicks = Math.Max(0, biteAnimationTicks - _biteTicks);
        // Local 1.0.0.1051 Plant::GetPlantAttackRect 0x467f90 seed 6 branch:
        // Rect(mX + 80, mY, 40, mHeight). Plant::FindTargetZombie 0x4675c0 compares its
        // horizontal GetRectOverlap (0x41c820) with the zombie body x+36..x+78 and allows
        // negative overlap down to -60 when the zombie IsEating or this plant's state is
        // STATE_CHOMPER_BITING (0xA); otherwise the allowance is 0. No plant or actor id
        // is branched on: every field comes from meleeConsume data.
        _attackOffsetX = definition.GetFloat("attackOffsetX", 80f);
        _attackWidth = Math.Max(1f, definition.GetFloat("attackWidth", 40f));
        _bitingExtraRange = Math.Max(0f, definition.GetFloat("bitingExtraRange", 60f));
        _eatingExtraRange = Math.Max(0f, definition.GetFloat("eatingExtraRange", 60f));
        _biteCue = definition.GetString("biteCue", string.Empty);
        _biteResistantLegacyIndices = new HashSet<int>(definition.GetIntList("biteResistantLegacyIndices"));
        _biteResistantDamage = Math.Max(0, definition.GetInt("biteResistantDamage", 40));
        _biteResistantCue = definition.GetString("biteResistantCue", "splat");
    }

    public string Type => "meleeConsume";

    public void OnSpawn(ActorInstance actor, ActorContext context)
    {
        actor.State = StateReady;
        actor.StateTimer = 0;
        actor.TargetHandle = 0;
        _gotOne = false;
    }

    /// <summary>
    /// Original FindTargetZombie candidate query (not a plain forward-X window). In READY
    /// only a zombie in its eating pose gets the 60 px extra allowance; while this plant
    /// is in state 0xA (our StateBiting wind-up / got-one hold) every candidate gets it.
    /// </summary>
    private bool TryFindTarget(ActorInstance actor, ActorContext context, out ActorTarget target)
    {
        var attackLeft = actor.X + _attackOffsetX;
        var attackRight = attackLeft + _attackWidth;
        var generalExtraRange = actor.State == StateBiting ? _bitingExtraRange : 0f;
        return context.Host.TryGetZombieTargetInAttackRect(actor, attackLeft, attackRight,
            generalExtraRange, _eatingExtraRange, out target);
    }

    private bool IsBiteResistant(ActorTarget target) =>
        target.Definition is { } definition && _biteResistantLegacyIndices.Contains(definition.LegacyIndex);

    private void EnterMissed(ActorInstance actor)
    {
        actor.TargetHandle = 0;
        if (_biteRemainderTicks <= 0)
        {
            actor.State = StateReady;
            actor.StateTimer = 0;
            return;
        }
        actor.State = StateMissed;
        actor.StateTimer = _biteRemainderTicks;
    }

    public void Tick(ActorInstance actor, ActorContext context)
    {
        switch (actor.State)
        {
            case StateReady:
            {
                if (!TryFindTarget(actor, context, out var target))
                    return;
                actor.TargetHandle = target.Handle;
                actor.State = StateBiting;
                actor.StateTimer = _biteTicks;
                _gotOne = false;
                return;
            }
            case StateBiting:
            {
                if (_gotOne)
                {
                    // State 0xB: chomp landed at countdown 0; hold anim_bite until its last
                    // update has been applied, then start anim_chew + 4000 digest countdown.
                    if (actor.StateTimer > 0)
                        actor.StateTimer--;
                    if (actor.StateTimer > 0)
                        return;
                    _gotOne = false;
                    actor.State = StateDigesting;
                    actor.StateTimer = _digestTicks;
                    return;
                }
                actor.StateTimer--;
                if (actor.StateTimer > 0)
                    return;
                if (_biteCue.Length > 0)
                    context.Cue(_biteCue);
                // Local source calls FindTargetZombie again; it stores no target handle.
                if (!TryFindTarget(actor, context, out var biteTarget))
                {
                    EnterMissed(actor);
                    return;
                }
                if (IsBiteResistant(biteTarget))
                {
                    // Local 0x46148e..0x4614e5: FOLEY_SPLAT then TakeDamage(40); state 0xC.
                    if (_biteResistantCue.Length > 0)
                        context.Cue(_biteResistantCue);
                    if (_biteResistantDamage > 0)
                        context.Host.DamageRequest(actor, biteTarget, _biteResistantDamage, DamageKind.Normal);
                    EnterMissed(actor);
                    return;
                }
                context.Host.ChompRequest(actor, biteTarget);
                context.Report(ActorEventType.Chomp, biteTarget.Handle, 0, 0, 0, biteTarget.X, biteTarget.Y);
                actor.TargetHandle = 0;
                if (_biteRemainderTicks <= 0)
                {
                    actor.State = StateDigesting;
                    actor.StateTimer = _digestTicks;
                }
                else
                {
                    _gotOne = true;
                    actor.StateTimer = _biteRemainderTicks;
                }
                return;
            }
            case StateDigesting:
            {
                actor.StateTimer--;
                if (actor.StateTimer > 0)
                    return;
                actor.State = StateSwallowing;
                actor.StateTimer = _swallowTicks;
                return;
            }
            case StateSwallowing:
            case StateMissed:
            {
                actor.StateTimer--;
                if (actor.StateTimer <= 0)
                {
                    actor.State = StateReady;
                    actor.StateTimer = 0;
                }
                return;
            }
        }
    }
}
