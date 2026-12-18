using System;
using System.Collections.Generic;
using PVZGodotZP.Core;

namespace PVZGodotZP.Actors;

public sealed class ShooterComponent : IActorComponent
{
    private readonly ProjectileDefinition _projectile;
    private readonly ShootDefinition? _shoot;
    private readonly int _burstCount;
    // Local 1.0.0.1051: Plant::PlantInitialize 0x45DCB9..0x45DCE7 copies mLaunchRate from
    // the plant definition table at 0x69F2B0 (entry size 36, field +0x1C); entry 0
    // (PEASHOOTER) holds 0x96 = 150. Its +0x18 flag is 1, so Plant::Update calls
    // UpdateShooter 0x45F8A0 (0x4633F6), NOT the sun-producer routine 0x45F9A0.
    private readonly int _launchRate;
    private readonly int _launchResetJitter;
    // Local 1.0.0.1051 UpdateShooter 0x45F935..0x45F975: after the expiry block, when
    // mLaunchCounter==25 (0x19) Repeater (seed 7/0x34) calls FindTargetAndFire again.
    // That call is data-driven here by burstCount>1 + shoot.secondaryStartDelayTicks
    // (150-125=25). It restarts the 26-counter/45fps shooting animation; the shot itself
    // fires 25 ticks later when UpdateShooting decrements counter 26 to 1. There is no
    // ShotActive/prior-primary gate in the original. burstIntervalTicks is dead data.
    private readonly int _secondaryLaunchCounter;
    // Scaredy-shroom: FoundTargetAndFire sets mShootingCounter=25 but UpdateShooting keeps
    // the counter at 1 until anim_shooting completes (loopCount>0), so the plant cannot
    // start hiding during the tail of its shot clip. The generic flag keeps ShotActive
    // (the presentation/POSTFIRE counter) alive until the clip has run its frame count.
    private readonly bool _holdShotAfterRelease;
    private readonly int _shotClipTicks;
    private int _releasedShotGeneration;
    // r60 Plant::GetPlantAttackRect: default Rect(mX+60, mY, BOARD_WIDTH, mHeight); Puff-shroom
    // is data-driven 230 wide (attackWidth=230 in its shooter params). Targeting uses the SAME
    // attack rectangle as the original FindTargetZombie; firing is impossible outside it.
    private readonly float _attackOffsetX;
    private readonly float _attackWidth;
    private readonly DamageRangeFlags _rangeFlags;

    public ShooterComponent(ComponentDefinition definition, ActorDefinition actor, ActorCatalog catalog)
    {
        _projectile = catalog.GetProjectile(actor.Projectile);
        _shoot = actor.Shoot;
        _burstCount = Math.Max(1, definition.GetInt("burstCount", 1));
        _launchRate = Math.Max(1, definition.GetInt("launchRate", actor.AttackInterval));
        _launchResetJitter = Math.Max(1, definition.GetInt("launchResetJitter", 15));
        _secondaryLaunchCounter = _shoot is { SecondaryStartDelayTicks: > 0 }
            ? Math.Max(1, _launchRate - _shoot.SecondaryStartDelayTicks)
            : 0;
        _holdShotAfterRelease = definition.GetBool("holdShotAfterRelease", false) && _shoot is not null;
        _shotClipTicks = _shoot is null
            ? 0
            : (int)MathF.Ceiling(_shoot.FrameCount * 100f / MathF.Max(0.01f, _shoot.Rate));
        _attackOffsetX = definition.GetFloat("attackOffsetX", 60f);
        _attackWidth = Math.Max(1f, definition.GetFloat("attackWidth", 800f));
        _rangeFlags = (DamageRangeFlags)definition.GetInt("damageRangeFlags", (int)DamageRangeFlags.Ground);
    }

    public string Type => "shooter";
    /// <summary>True when this shooter's shot clip continues past ReleaseShot (Scaredy).</summary>
    internal bool HoldsShotUntilClipEnd => _holdShotAfterRelease;
    public float AttackOffsetX => _attackOffsetX;
    public float AttackWidth => _attackWidth;
    public DamageRangeFlags RangeFlags => _rangeFlags;

    /// <summary>Original FindTargetZombie against GetPlantAttackRect [actor.X+offset, +width], range flags gate included.</summary>
    internal bool HasTargetInAttackRect(ActorInstance actor, ActorContext context) =>
        context.Host.TryGetZombieTargetInAttackSpan(actor, actor.X + _attackOffsetX,
            actor.X + _attackOffsetX + _attackWidth, _rangeFlags, out _);

    public void OnSpawn(ActorInstance actor, ActorContext context)
    {
        // Plant::PlantInitialize 0x45DEAD..0x45DEEA: every shooter that is not a sun
        // producer rolls mLaunchCounter = Rand(mLaunchRate + 1) -> 0..150 for P_01.
        // (The halved first interval belongs to plant types 1/0x29/9, the sun producers
        // handled by UpdateProductionPlant 0x45F9A0; it is not the shooter path.)
        actor.AttackCooldown = _shoot is null ? 0 : context.Rng.NextBelow(_launchRate + 1);
        actor.ProjectileDefinition = _projectile;
        actor.ShotActive = false;
        actor.ShotTick = 0;
        actor.ShotFrame = 0f;
        actor.ShotReleasePending = false;
        actor.ShotGeneration = 0;
        actor.PendingShotTick = 0;
        actor.PendingShotFrame = 0f;
        actor.PendingShotGeneration = 0;
        _releasedShotGeneration = 0;
    }

    public void Tick(ActorInstance actor, ActorContext context)
    {
        // r59: Plant::UpdateAbilities returns early while mIsAsleep. The sleeping flag is
        // owned by PlantSleepRules (SetSleeping at PlantInitialize / wake), not re-derived
        // from the stage each tick; nothing wakes on its own on a fixed-stage board.
        if (actor.Sleeping)
            return;

        if (_shoot is null)
        {
            TickLegacy(actor, context);
            return;
        }

        // Plant::Update 0x46323E calls UpdateShooting (mShootingCounter--) BEFORE
        // UpdateShooter (0x45F8A0, mLaunchCounter--). Advance the running shot animation
        // first so its release is ordered exactly like the source.
        if (actor.ShotActive)
            AdvanceShot(actor, context);

        // Plant::UpdateShooter 0x45F8A9..0x45F8CA:
        //     mLaunchCounter--;
        //     if (mLaunchCounter <= 0) mLaunchCounter = mLaunchRate - Rand(15);
        // The counter resets whether or not a target exists and consumes Rand(15) on
        // every expiry; mLaunchRate=150 -> every reset is 136..150 ticks.
        actor.AttackCooldown--;
        if (actor.AttackCooldown <= 0)
        {
            actor.AttackCooldown = _launchRate - context.Rng.NextBelow(_launchResetJitter);
            actor.BurstRemaining = 0;
            // 0x45F90F..0x45F917: default FindTargetAndFire(this, board, 0). @0x45EF10
            // returns false without starting anything when the row has no target. It does
            // not require an idle shooting counter: on the same tick a previous animation
            // reaches mShootingCounter==1 (UpdateShooting fires first), FindTargetAndFire
            // restarts it here for the next launch. Gating on ShotActive/ShotReleasePending
            // silently swallowed the primary launch for visual-bound actors because their
            // release happens after Step in Actor.SyncVisualFrame.
            if (HasTargetInAttackRect(actor, context))
                StartShot(actor, context);
        }

        // 0x45F935..0x45F975: when the decremented mLaunchCounter==25 a Repeater starts
        // its second shot animation (seedType 7/0x34), SplitPea its secondary pea (0x1c).
        // Original code falls through here after the expiry block and has no
        // ShotActive/BurstRemaining guard: the trigger runs every time the counter passes
        // 25, including the initial Rand(151) countdown when it starts at >=26. Its
        // animation then fires on its own mShootingCounter==1, 25 ticks later.
        if (_burstCount > 1 && _secondaryLaunchCounter > 0 &&
            actor.AttackCooldown == _secondaryLaunchCounter &&
            HasTargetInAttackRect(actor, context))
        {
            if (actor.BurstRemaining > 0)
                actor.BurstRemaining--;
            StartShot(actor, context, secondary: true);
        }
    }

    /// <summary>Legacy interval fallback for data-only shooters without a Shoot contract.</summary>
    private void TickLegacy(ActorInstance actor, ActorContext context)
    {
        if (actor.AttackCooldown > 0)
            actor.AttackCooldown--;
        if (actor.AttackCooldown > 0)
            return;
        if (!HasTargetInAttackRect(actor, context))
            return;
        FireImmediate(actor, context);
        actor.AttackCooldown = Math.Max(1, actor.Definition.AttackInterval);
    }

    private void StartShot(ActorInstance actor, ActorContext context, bool secondary = false)
    {
        if (_shoot is null)
        {
            // Legacy/data-only shooters with no animation contract keep the old fallback.
            FireImmediate(actor, context);
            actor.AttackCooldown = actor.Definition.AttackInterval;
            return;
        }

        // Every FindTargetAndFire starts a fresh animation/counter. Keep any release that
        // is already owed from the animation which just reached FireTick in this same
        // 100 Hz tick; Actor.SyncVisualFrame releases it at its own frame before seeking
        // this new generation. Clearing ShotReleasePending here lost the Repeater's
        // second pea (or, when gated on ShotActive, lost the following primary launch).
        actor.ShotGeneration++;
        actor.ShotActive = true;
        actor.ShotTick = 0;
        actor.ShotFrame = 0f;
        // FindTargetAndFire only starts the shooting animation/counter; it does not
        // touch mLaunchCounter. The cadence counter is owned by the UpdateShooter block.
        if (!secondary && _burstCount > 1)
            actor.BurstRemaining = _burstCount - 1;
        context.Report(ActorEventType.ShotStarted, 0, _shoot.Counter, 0, 0, actor.X, actor.Y);
    }

    private void AdvanceShot(ActorInstance actor, ActorContext context)
    {
        if (_shoot is null)
            return;

        actor.ShotTick++;
        actor.ShotFrame = actor.ShotTick * _shoot.Rate / 100f;
        if (actor.ShotFrame >= _shoot.FireFrame &&
            _releasedShotGeneration != actor.ShotGeneration &&
            !(actor.ShotReleasePending && actor.PendingShotGeneration == actor.ShotGeneration))
        {
            _releasedShotGeneration = actor.ShotGeneration;
            actor.ShotReleasePending = true;
            actor.PendingShotTick = actor.ShotTick;
            actor.PendingShotFrame = actor.ShotFrame;
            actor.PendingShotGeneration = actor.ShotGeneration;
            context.Report(ActorEventType.ShotFrameReached, 0, actor.PendingShotTick, (int)(actor.PendingShotFrame * 100f), 0,
                actor.X + actor.MuzzleLocalX, actor.Y + actor.MuzzleLocalY);
        }

        if (actor.ShotReleasePending && !actor.VisualBound)
        {
            ActorSimulation.ReleaseShot(actor, context.Host, actor.MuzzleLocalX, actor.MuzzleLocalY);
        }
        // Plant::UpdateShooting: after the fire tick mShootingCounter reaches 0, but the
        // animation still has to finish (loopCount>0) before the plant is idle again. On
        // that final update the clip has consumed _shotClipTicks advances; the state is
        // cleared on the next tick (ShotTick > _shotClipTicks), matching the original
        // decrement-then-check order.
        if (_holdShotAfterRelease && actor.ShotTick > _shotClipTicks)
        {
            actor.ShotActive = false;
            actor.ShotReleasePending = false;
            // UpdateShooting 3411-3414: the shooting clip finishing restores idle at the
            // reanim definition FPS (PlayIdleAnim(mDefinition->mFPS)) with NO fresh roll.
            PlantAnimationRates.OnShootingClipCompleted(actor);
        }
    }

    private void FireImmediate(ActorInstance actor, ActorContext context)
    {
        var x = actor.X + actor.MuzzleLocalX;
        var y = actor.Y + actor.MuzzleLocalY;
        context.Host.SpawnProjectileRequest(actor, _projectile, x, y, actor.Row, 1);
        context.Report(ActorEventType.Shot, 0, 0, 0, 0, x, y);
        foreach (var cue in CuesFor(_projectile))
            context.Cue(cue);
    }

    // Fire audio is data: every projectile's FireCues are the actual AudioDirector cues.
    // An omitted list has no projectile-id switch; it defaults to the ordinary throw cue.
    internal static IReadOnlyList<string> CuesFor(ProjectileDefinition projectile) =>
        projectile.FireCues.Count > 0 ? projectile.FireCues : new[] { "shoot" };
}
