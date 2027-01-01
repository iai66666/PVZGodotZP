using System;
using PVZGodotZP.Core;

namespace PVZGodotZP.Actors;

/// <summary>
/// W4 P_27 CACTUS (Plant.cpp: 434-436 initial mState=STATE_CACTUS_LOW; 605-610 flags;
/// 733-819 FindTargetAndFire; 946-998 UpdateShooter; 1708-1750 UpdateCactus;
/// 2545-2582 Plant::Update order UpdateShooting -> UpdateCactus -> UpdateShooter;
/// 3205-3418 UpdateShooting; 3901-3905 shadow; 4515-4538 / 4635-4647 Fire).
/// The component is data-driven from ActorDefinition.Cactus + ActorDefinition.Shoot
/// (low) and never reads actor / legacy / level ids. It owns the whole plant-side state
/// machine instead of ShooterComponent because the original interleaves UpdateShooting
/// (shot clip/fire), UpdateCactus (three-posture state) and UpdateShooter (cadence) in
/// that exact order inside one 100 Hz tick.
/// </summary>
public sealed class CactusComponent : IActorComponent
{
    public const int StateLow = 30;        // PlantState::STATE_CACTUS_LOW
    public const int StateRising = 31;     // PlantState::STATE_CACTUS_RISING
    public const int StateHigh = 32;       // PlantState::STATE_CACTUS_HIGH
    public const int StateLowering = 33;   // PlantState::STATE_CACTUS_LOWERING

    private readonly CactusDefinition _spec;
    private readonly ShootDefinition _lowShoot;
    private readonly ShootDefinition _highShoot;
    private readonly ProjectileDefinition _projectile;
    private readonly int _launchRate;
    private readonly int _launchResetJitter;
    private readonly DamageRangeFlags _lowFlags;
    private readonly DamageRangeFlags _highFlags;
    private readonly float _attackOffsetX;
    private readonly float _attackWidth;
    private readonly int _riseTicks;
    private readonly int _lowerTicks;
    private int _releasedShotGeneration;

    public CactusComponent(ComponentDefinition definition, ActorDefinition actor, ActorCatalog catalog)
    {
        _ = definition;
        _spec = actor.Cactus ?? throw new InvalidOperationException($"{actor.Id} cactus component has no cactus data block");
        _lowShoot = actor.Shoot ?? throw new InvalidOperationException($"{actor.Id} cactus needs ActorDefinition.Shoot as the low-posture shot");
        _highShoot = _spec.HighShoot ?? throw new InvalidOperationException($"{actor.Id} cactus needs cactus.highShoot");
        _projectile = catalog.GetProjectile(actor.Projectile);
        _launchRate = Math.Max(1, actor.AttackInterval);
        _launchResetJitter = Math.Max(1, _spec.LaunchResetJitter);
        _lowFlags = (DamageRangeFlags)_spec.LowDamageRangeFlags;
        _highFlags = (DamageRangeFlags)_spec.HighDamageRangeFlags;
        _attackOffsetX = _spec.AttackOffsetX;
        _attackWidth = Math.Max(1f, _spec.AttackWidth);
        _riseTicks = Math.Max(1, _spec.RiseTicks);
        _lowerTicks = Math.Max(1, _spec.LowerTicks);
    }

    public string Type => "cactus";
    /// <summary>Plant::UpdateShooting keeps mShootingCounter non-zero (1/0 bouncing) until the
    /// selected anim_shooting / anim_shootinghigh reaches loop end, and UpdateCactus returns
    /// while it is non-zero. ActorSimulation.ReleaseShot must therefore NOT clear ShotActive
    /// at the fire tick for Cactus; this component clears it at the clip-end tick.</summary>
    public bool HoldsShotUntilClipEnd => true;

    /// <summary>Plant::DoBlink 3025-3027 returns (after its unconditional pre-roll) during the
    /// three non-low cactus states.</summary>
    public static bool IsBlinkBlockedState(int state) =>
        state == StateRising || state == StateHigh || state == StateLowering;

    public void OnSpawn(ActorInstance actor, ActorContext context)
    {
        // Plant.cpp 129 initializes STATE_NOTREADY then switch 434-436 sets STATE_CACTUS_LOW.
        actor.State = StateLow;
        actor.StateTimer = 0;
        actor.DamageImmune = false;
        actor.ProjectileDefinition = _projectile;
        actor.ActiveShoot = null;
        actor.ActiveShotRangeFlags = null;
        actor.PendingShotRangeFlags = null;
        actor.ShotActive = false;
        actor.ShotTick = 0;
        actor.ShotFrame = 0f;
        actor.ShotReleasePending = false;
        actor.ShotGeneration = 0;
        actor.PendingShotTick = 0;
        actor.PendingShotFrame = 0f;
        actor.PendingShotGeneration = 0;
        actor.CactusIdleSnapshotPending = false;
        _releasedShotGeneration = 0;
        // PlantInitialize 190-196: mLaunchCounter = RandRangeInt(0, mLaunchRate) (150) for
        // Cactus. Previews are seed packets, not Plant objects: never consume a token for them.
        if (!actor.IsPreview)
            actor.AttackCooldown = context.Rng.NextBelow(_launchRate + 1);
        else
            actor.AttackCooldown = 0;
    }

    public void Tick(ActorInstance actor, ActorContext context)
    {
        if (actor.IsPreview || !actor.AiEnabled || actor.Sleeping || !actor.IsAlive)
            return;

        // Plant::Update 2545-2582: UpdateShooting runs FIRST, then the cactus state switch,
        // and UpdateShooter last. Reproduce all three in that order inside this one tick.
        if (actor.ShotActive)
            AdvanceShooting(actor, context);
        UpdateCactusState(actor, context);
        UpdateShooter(actor, context);
    }

    private bool HasTarget(ActorInstance actor, ActorContext context, DamageRangeFlags flags) =>
        context.Host.TryGetZombieTargetInAttackSpan(actor, actor.X + _attackOffsetX,
            actor.X + _attackOffsetX + _attackWidth, flags, out _);

    /// <summary>
    /// Plant::UpdateShooting 3205-3418 for Cactus. ShotTick is the elapsed 100 Hz ticks
    /// since FindTargetAndFire (0 on the start tick). The source decrements mShootingCounter
    /// every tick and fires in the branch where the decremented value == 1, i.e. Counter-1
    /// elapsed ticks (defined by ShootDefinition.FireTick). The reanimation's clip (selected
    /// anim_shooting layer, not the full 95-frame timeline) reaches mAnimTime>=1 after
    /// ceil(FrameCount*100/Rate) updates; that is the tick UpdateShooting restores idle and
    /// UpdateCactus may become active again (mShootingCounter==0).
    /// </summary>
    private void AdvanceShooting(ActorInstance actor, ActorContext context)
    {
        var shoot = actor.ActiveShoot ?? _lowShoot;
        var generation = actor.ShotGeneration;
        actor.ShotTick++;
        actor.ShotFrame = actor.ShotTick * shoot.Rate / 100f;
        if (actor.ShotTick >= shoot.FireTick && _releasedShotGeneration != generation)
        {
            _releasedShotGeneration = generation;
            actor.ShotReleasePending = true;
            actor.PendingShotTick = actor.ShotTick;
            actor.PendingShotFrame = actor.ShotFrame;
            actor.PendingShotGeneration = generation;
            actor.PendingShotRangeFlags = actor.ActiveShotRangeFlags;
            context.Report(ActorEventType.ShotFrameReached, 0, actor.PendingShotTick,
                (int)(actor.PendingShotFrame * 100f), 0,
                actor.X + (shoot.OriginX ?? actor.MuzzleLocalX),
                actor.Y + (shoot.OriginY ?? actor.MuzzleLocalY));
        }
        if (actor.ShotReleasePending && !actor.VisualBound)
            ActorSimulation.ReleaseShot(actor, context.Host, actor.MuzzleLocalX, actor.MuzzleLocalY);

        var clipTicks = ShotClipTicks(shoot);
        if (actor.ShotTick >= clipTicks)
        {
            // UpdateShooting 3374-3387 (HIGH: PlayBodyReanim anim_idlehigh, then rate=def FPS)
            // / 3411-3413 (LOW: PlayIdleAnim(def FPS)) happens BEFORE UpdateCactus in the same
            // tick. CactusIdleSnapshotPending tells the presentation to snapshot that idle call
            // (StartBlend captures the current shot pose) even if the state switches again or a
            // new shot starts in this same tick (a second StartBlend must then snapshot idle f0).
            actor.ShotActive = false;
            actor.ShotReleasePending = false;
            actor.ActiveShoot = null;
            actor.ActiveShotRangeFlags = null;
            actor.CactusIdleSnapshotPending = true;
            // v1.1.10 IZ: the source sets mAnimRate=0 after PlayIdleAnim (low) / the HIGH
            // anim_idlehigh restore (3374-3417); normal keeps definition fps (12).
            actor.BodyAnimationRateFps = actor.IZombieFrozenAnimation ? 0f : _spec.TransitionRateFps;
            // ClearShotReleasePending is not repeated: the pending release was delivered at
            // FireTick or here (headless hosts), exactly once via ShotGeneration/_releasedShotGeneration.
        }
    }

    public static int ShotClipTicks(ShootDefinition shoot) =>
        Math.Max(1, (int)MathF.Ceiling(Math.Max(0, shoot.FrameCount) * 100f / MathF.Max(0.001f, shoot.Rate)));

    /// <summary>Plant::UpdateCactus 1708-1750. Only runs while mShootingCounter==0 (ShotActive).</summary>
    private void UpdateCactusState(ActorInstance actor, ActorContext context)
    {
        if (actor.ShotActive)
            return;
        switch (actor.State)
        {
            case StateRising:
                if (actor.StateTimer > 0)
                    actor.StateTimer--;
                if (actor.StateTimer <= 0)
                {
                    actor.State = StateHigh;
                    actor.StateTimer = 0;
                    // 1718-1725: PlayBodyReanim("anim_idlehigh", LOOP, 20, 0.0f) [rate 0 keeps
                    // the previous def FPS] then mLaunchCounter=1. UpdateShooter below consumes
                    // that 1 on this same tick (first high shot starts immediately if target lives).
                    actor.AttackCooldown = 1;
                    actor.CactusIdleSnapshotPending = true;
                    // 1726-1733: PlayBodyReanim(anim_idlehigh, LOOP, 20, 0) leaves the previous
                    // rate (definition fps=12), then IZ explicitly sets mAnimRate=0.
                    actor.BodyAnimationRateFps = actor.IZombieFrozenAnimation ? 0f : _spec.TransitionRateFps;
                }
                break;
            case StateHigh:
                if (!HasTarget(actor, context, _highFlags))
                {
                    actor.State = StateLowering;
                    actor.StateTimer = _lowerTicks;
                    actor.BodyAnimationRateFps = _spec.TransitionRateFps;
                }
                break;
            case StateLowering:
                if (actor.StateTimer > 0)
                    actor.StateTimer--;
                if (actor.StateTimer <= 0)
                {
                    actor.State = StateLow;
                    actor.StateTimer = 0;
                    // 1738-1742: PlayIdleAnim(0.0f) -> PlayBodyReanim anim_idle LOOP blend20, rate unchanged.
                    actor.CactusIdleSnapshotPending = true;
                    // 1051 PlayIdleAnim(0.0f) in IZ still sets mAnimRate=0 (5270-5273); normal keeps
                    // the previous definition-fps rate from anim_lower.
                    actor.BodyAnimationRateFps = actor.IZombieFrozenAnimation ? 0f : _spec.TransitionRateFps;
                }
                break;
            default:
                // 1744-1749: LOW (or any non-transition state) checks the PRIMARY/flying target
                // live every tick; the FOLEY_PLANTGROW cue is on entering RISING.
                if (HasTarget(actor, context, _highFlags))
                {
                    actor.State = StateRising;
                    actor.StateTimer = _riseTicks;
                    actor.BodyAnimationRateFps = _spec.TransitionRateFps;
                    if (!string.IsNullOrEmpty(_spec.RiseCue))
                        context.Cue(_spec.RiseCue);
                }
                break;
        }
    }

    /// <summary>
    /// Plant::UpdateShooter 946-998 for Cactus: the launch counter always decrements and on
    /// expiry always resets mLaunchRate - Rand(15) (even with no target and in RISING/LOWERING,
    /// where no shot is started). HIGH fires PRIMARY, LOW fires SECONDARY; the Cactus branch
    /// does not run for the other two states. There is no ==25 / ==50 extra shot for Cactus.
    /// </summary>
    private void UpdateShooter(ActorInstance actor, ActorContext context)
    {
        actor.AttackCooldown--;
        if (actor.AttackCooldown > 0)
            return;
        actor.AttackCooldown = _launchRate - context.Rng.NextBelow(_launchResetJitter);
        if (actor.State == StateHigh)
        {
            if (HasTarget(actor, context, _highFlags))
                StartShot(actor, context, _highShoot, _highFlags);
        }
        else if (actor.State == StateLow)
        {
            if (HasTarget(actor, context, _lowFlags))
                StartShot(actor, context, _lowShoot, _lowFlags);
        }
    }

    private void StartShot(ActorInstance actor, ActorContext context, ShootDefinition shoot, DamageRangeFlags flags)
    {
        actor.ShotGeneration++;
        actor.ShotActive = true;
        actor.ShotTick = 0;
        actor.ShotFrame = 0f;
        actor.ActiveShoot = shoot;
        actor.ActiveShotRangeFlags = flags;
        context.Report(ActorEventType.ShotStarted, 0, shoot.Counter, 0, 0, actor.X, actor.Y);
    }
}
