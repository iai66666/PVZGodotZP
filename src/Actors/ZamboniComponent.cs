using System;
using PVZGodotZP.Core;

namespace PVZGodotZP.Actors;

/// <summary>
/// r116 3-6 Z_13 ZOMBONI vehicle state machine. Source: PvZ-Portable Zombie.cpp 461-471
/// (Initialize: 1350 body, anim_drive LOOP 12 fps, mPosX=800+Rand(10)), 4030-4059 UpdateZamboni
/// (speed curve by X, mFlatTires decel, ice trail mIceMinX/mIceTimer), 4111-4255 walking +
/// CheckForZombieStep -> CheckSquish(DRIVE_OVER) + SquishAllInSquare, 6824-6863 CheckIfPreyCaught
/// (ZAMBONI never eats), 8039-8043 CanBeChilled false, 4664-4691 low-health bleed, 6505-6539
/// ZamboniDeath. The generic WalkerComponent is suspended (ComponentOwnsWalk); all values are
/// data parameters of the "zamboni" component. No actor/seed/level ids are read.
/// r143 wide audit: this is actor.X (Board::mPosX, the original 800-board absolute coordinate).
/// WidescreenLayout only shifts the rendered content root; State.X never changes, so 16:9
/// uses the same 700..400 curve without any viewport/screen-pixel scaling.
/// </summary>
public sealed class ZamboniComponent : IActorComponent
{
    private readonly float _speedHighX;
    private readonly float _speedLowX;
    private readonly float _speedHigh;
    private readonly float _speedLow;
    private readonly float _flatDecel;
    private readonly float _iceOffsetX;
    private readonly float _iceMinXClamp;
    private readonly int _lowHealthThreshold;
    private readonly int _lowHealthDamage;
    private readonly int _lowHealthChance;

    public ZamboniComponent(ComponentDefinition definition)
    {
        _speedHighX = definition.GetFloat("speedHighX", 700f);
        _speedLowX = definition.GetFloat("speedLowX", 300f);
        _speedHigh = definition.GetFloat("speedHigh", 0.25f);
        _speedLow = definition.GetFloat("speedLow", 0.05f);
        _flatDecel = definition.GetFloat("flatDecel", 0.0005f);
        _iceOffsetX = definition.GetFloat("iceOffsetX", 118f);
        _iceMinXClamp = definition.GetFloat("iceMinXClamp", 25f);
        _lowHealthThreshold = definition.GetInt("lowHealthThreshold", 200);
        _lowHealthDamage = Math.Max(0, definition.GetInt("lowHealthDamage", 3));
        _lowHealthChance = Math.Max(1, definition.GetInt("lowHealthChance", 5));
    }

    public string Type => "zamboni";

    public void OnSpawn(ActorInstance actor, ActorContext context)
    {
        // The walker stays in the definition (implemented zombie contract) but never moves,
        // eats or rolls a gait: this component owns the Zamboni body.
        actor.ComponentOwnsWalk = true;
        actor.ZamboniFlatTires = false;
        actor.ZamboniWheelieKind = 0;
        actor.ZamboniDamageStage = 0;
        actor.WalkAnimation = string.Empty;
        actor.WalkFrame = 0;
        actor.WalkFrameCursor = 0f;
        actor.WalkDeltaX = 0f;
        actor.Phase = ActorPhase.Walking;
        actor.Altitude = 0f;
    }

    public void Tick(ActorInstance actor, ActorContext context)
    {
        if (!actor.IsAlive || actor.Phase is ActorPhase.Dying or ActorPhase.Dead)
            return;
        // Zombie::UpdatePlaying skips UpdateActions/UpdateZombieWalking for ICE_TRAP.
        if (actor.IceTrapTicks > 0)
            return;
        // UpdateZamboni 4032-4058.
        if (actor.X > 400f && !actor.ZamboniFlatTires)
        {
            var span = MathF.Max(1f, _speedHighX - _speedLowX);
            var t = Math.Clamp((_speedHighX - actor.X) / span, 0f, 1f);
            actor.Speed = _speedHigh + (_speedLow - _speedHigh) * t;
        }
        else if (actor.ZamboniFlatTires && actor.Speed > 0.0005f)
        {
            actor.Speed = MathF.Max(0f, actor.Speed - _flatDecel);
        }
        var iceX = MathF.Max(actor.X + _iceOffsetX, _iceMinXClamp);
        context.Host.ZamboniIceRequest(actor, actor.Row, iceX);
        // UpdateZombieWalking 4129-4133: ZAMBONI aSpeed=mVelX (chill never applies:
        // CanBeChilled returns false for ZOMBONI - SnowPea cannot call ApplyChill).
        actor.X -= actor.Speed;
        // r119: mPosY follows in UpdateZombiePosition (ActorSimulation.StepZombieRowPosition),
        // using the post-move X and the original 1 px/tick slope step; no constant row snap.
        actor.WalkDeltaX = -actor.Speed;
        actor.Phase = ActorPhase.Walking;
        // UpdateZombiePosition -> CheckForZombieStep -> CheckSquish(ATTACKTYPE_DRIVE_OVER).
        if (!actor.ZamboniFlatTires)
        {
            var squished = context.Host.SquishRequest(actor, actor.Row);
            _ = squished;
        }
        // UpdatePlaying 4664-4691: a ZAMBONI with body health < 200 is already dying and
        // bleeds TakeDamage(3, 9) on Rand(5)==0 (flags 9 = BYPASS_SHIELD|DOESNT_CAUSE_FLASH).
        if (actor.Health < _lowHealthThreshold && _lowHealthDamage > 0 &&
            context.Host.Rng.NextBelow(_lowHealthChance) == 0)
        {
            ActorSimulation.ApplyDamage(actor, _lowHealthDamage, DamageKind.Normal, context.Host,
                DamageFlags.BypassShield | DamageFlags.DoesntCauseFlash);
        }
    }
}
