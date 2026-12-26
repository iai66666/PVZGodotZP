using System;
using System.Collections.Generic;
using PVZGodotZP.Core;

namespace PVZGodotZP.Actors;

/// <summary>
/// W4 P_29 SPLIT_PEA contract (Plant.cpp 76 definition cost125/recharge750/SUBSHOOTER launch150;
/// PlantInitialize 240-260: two attached heads anim_head_idle + anim_splitpea_idle, rate 15..20;
/// FindTargetAndFire 743-751 (secondary: anim_splitpea_shooting 35fps blend20 counter26),
/// 752-764 (primary: anim_shooting 45fps blend20 counter26);
/// UpdateShooter 946-998 (expiry: primary + secondary FindTargetAndFire; mLaunchCounter==25:
/// secondary again); UpdateShooting 3205-3418 (counter==1 fires each head whose loopType is
/// PLAY_ONCE_AND_HOLD; ==0 restores anim_head_idle + anim_splitpea_idle with blend20 and the
/// body rate/time); GetPlantAttackRect 5168-5171 secondary = Rect(0, mY, mX+16, mHeight);
/// Plant::Fire 4610-4624 origin = mX + GetPeaHeadOffset().x + 24 / -64, y = mY + offsetY - 33;
/// Fire 4744-4747 MOTION_BACKWARDS; Projectile.cpp 644-647 speed -3.33; GetDamageFlags 411-414
/// backwards -> DAMAGE_BYPASSES_SHIELD (front stays 0).
/// </summary>
public sealed class SplitPeaDefinition
{
    public ShootDefinition FrontShoot { get; set; } = new();
    public ShootDefinition BackShoot { get; set; } = new();
    /// <summary>Projectile id used by the secondary (rear) pea: PROJECTILE_PEA + MOTION_BACKWARDS.</summary>
    public string BackProjectileId { get; set; } = "BACK_PEA";
    public int FrontDamageRangeFlags { get; set; } = 1;
    public int BackDamageRangeFlags { get; set; } = 1;
    public float AttackOffsetX { get; set; } = 60f;
    public float AttackWidth { get; set; } = 800f;
    /// <summary>Rect(0, mY, mX + 16, mHeight): right edge relative to plant mX.</summary>
    public float BackAttackRightOffset { get; set; } = 16f;
    public int LaunchRate { get; set; } = 150;
    public int LaunchResetJitter { get; set; } = 15;
    /// <summary>back origin delta from the front pea origin: (aOffsetX-64)-(aOffsetX+24) = -88.</summary>
    public float BackOriginDeltaX { get; set; } = -88f;
    public int BlendTicks { get; set; } = 20;
    public string FrontIdleAnimation { get; set; } = "anim_head_idle";
    public string BackIdleAnimation { get; set; } = "anim_splitpea_idle";
    public string BodyIdleAnimation { get; set; } = "anim_idle";
    public string IdleSyncTrack { get; set; } = "anim_idle";
    /// <summary>Front fire has mLaunchCounter &gt; 25 gate (PvZ-Portable 3275; GOTY no front double-fire).</summary>
    public bool FrontRequiresLaunchCounterAbove25 { get; set; } = true;
    public string ThrowCue { get; set; } = "shoot";
    public float BodyIdleFps { get; set; } = 12f;
    public string Evidence { get; set; } = string.Empty;
}

/// <summary>
/// W4 P_29 SPLIT_PEA state machine. The original walks one shared mShootingCounter for two
/// independent heads: UpdateShooter expiry starts primary+secondary, then every tick
/// UpdateShooting decrements the shared counter; at ==1 each head with loopType
/// PLAY_ONCE_AND_HOLD fires its own projectile. The head clips use anim_head_idle /
/// anim_splitpea_idle when idle and anim_shooting (45fps) / anim_splitpea_shooting (35fps)
/// during a shot (FindTargetAndFire 743-764). mLaunchCounter==25 starts a further secondary
/// shot (UpdateShooter 993-996).
/// </summary>
public sealed class SplitPeaComponent : IActorComponent
{
    private readonly SplitPeaDefinition _spec;
    private readonly ProjectileDefinition _projectile;
    private readonly ProjectileDefinition _backProjectile;
    private readonly ShootDefinition _frontShoot;
    private readonly ShootDefinition _backShoot;
    private readonly int _launchRate;
    private readonly int _launchResetJitter;
    private readonly DamageRangeFlags _frontFlags;
    private readonly DamageRangeFlags _backFlags;
    private bool _frontShooting;
    private bool _backShooting;
    private int _frontTick = -1;
    private int _backTick = -1;
    private int _shootingCounter;

    public SplitPeaComponent(ComponentDefinition definition, ActorDefinition actor, ActorCatalog catalog)
    {
        _ = definition;
        _spec = actor.SplitPea ?? throw new InvalidOperationException($"{actor.Id} splitPea component has no splitPea data block");
        _frontShoot = _spec.FrontShoot;
        _backShoot = _spec.BackShoot;
        _projectile = catalog.GetProjectile(actor.Projectile);
        _backProjectile = catalog.GetProjectile(_spec.BackProjectileId);
        _launchRate = Math.Max(1, _spec.LaunchRate > 0 ? _spec.LaunchRate : actor.AttackInterval);
        _launchResetJitter = Math.Max(1, _spec.LaunchResetJitter);
        _frontFlags = (DamageRangeFlags)_spec.FrontDamageRangeFlags;
        _backFlags = (DamageRangeFlags)_spec.BackDamageRangeFlags;
    }

    public string Type => "splitpea";
    public SplitPeaDefinition Spec => _spec;

    public void OnSpawn(ActorInstance actor, ActorContext context)
    {
        actor.ProjectileDefinition = _projectile;
        actor.ActiveShoot = null;
        actor.ActiveShotRangeFlags = null;
        actor.PendingShotRangeFlags = null;
        actor.ShotActive = false;
        actor.ShotTick = 0;
        actor.ShotFrame = 0f;
        actor.ShotReleasePending = false;
        _frontShooting = false;
        _backShooting = false;
        _frontTick = -1;
        _backTick = -1;
        _shootingCounter = 0;
        actor.SplitPeaFrontShotTick = -1;
        actor.SplitPeaBackShotTick = -1;
        // PlantInitialize 190-196: every shooter rolls mLaunchCounter=RandRangeInt(0,150).
        // Seed packets are not Plant objects: no shared-RNG draw for previews.
        actor.AttackCooldown = actor.IsPreview ? 0 : context.Rng.NextBelow(_launchRate + 1);
    }

    public void Tick(ActorInstance actor, ActorContext context)
    {
        if (actor.IsPreview || !actor.AiEnabled || actor.Sleeping || !actor.IsAlive)
            return;
        // Plant::UpdateAbilities: UpdateShooting first, then the plant switch (none), then
        // UpdateShooter last.
        UpdateShooting(actor, context);
        UpdateShooter(actor, context);
    }

    private void UpdateShooting(ActorInstance actor, ActorContext context)
    {
        if (_shootingCounter <= 0)
            return;
        if (_frontShooting) _frontTick++;
        if (_backShooting) _backTick++;
        _shootingCounter--;
        PublishHeadTicks(actor);
        if (_shootingCounter == 1)
        {
            // Plant::UpdateShooting 3271-3282: fire each head whose loopType is
            // REANIM_PLAY_ONCE_AND_HOLD. Front additionally has the GOTY mLaunchCounter>25
            // gate that prevents the PC "Split Repeater" double-front glitch.
            if (_frontShooting && (!_spec.FrontRequiresLaunchCounterAbove25 || actor.AttackCooldown > 25))
                FireFront(actor, context);
            if (_backShooting)
                FireBack(actor, context);
            return;
        }
        if (_shootingCounter != 0)
            return;
        // mShootingCounter reached 0: UpdateShooting 3350-3372 restores each head to idle
        // with StartBlend(20), rate=body rate, animTime=body animTime.
        _frontShooting = false;
        _backShooting = false;
        _frontTick = -1;
        _backTick = -1;
        PublishHeadTicks(actor);
    }

    private void PublishHeadTicks(ActorInstance actor)
    {
        actor.SplitPeaFrontShotTick = _frontShooting ? _frontTick : -1;
        actor.SplitPeaBackShotTick = _backShooting ? _backTick : -1;
    }

    private void UpdateShooter(ActorInstance actor, ActorContext context)
    {
        actor.AttackCooldown--;
        if (actor.AttackCooldown <= 0)
        {
            actor.AttackCooldown = _launchRate - context.Rng.NextBelow(_launchResetJitter);
            // UpdateShooter 961-965: Split Pea starts PRIMARY then SECONDARY in that order.
            FindTargetAndFire(actor, context, true);
            FindTargetAndFire(actor, context, false);
        }
        // UpdateShooter 987-997: at mLaunchCounter==25 a second secondary shot starts.
        if (actor.AttackCooldown == 25)
            FindTargetAndFire(actor, context, false);
    }

    private bool FindTargetAndFire(ActorInstance actor, ActorContext context, bool front)
    {
        bool hasTarget;
        var flags = front ? _frontFlags : _backFlags;
        if (front)
        {
            var left = actor.X + _spec.AttackOffsetX;
            hasTarget = context.Host.TryGetZombieTargetInAttackSpan(actor, left, actor.X + _spec.AttackOffsetX + _spec.AttackWidth,
                flags, out _);
        }
        else
        {
            // GetPlantAttackRect 5168-5171: Rect(0, mY, mX + 16, mHeight).
            hasTarget = context.Host.TryGetZombieTargetInAttackSpan(actor, 0f, actor.X + _spec.BackAttackRightOffset,
                flags, out _);
        }
        if (!hasTarget)
            return false;
        if (front)
        {
            _frontShooting = true;
            _frontTick = 0;
            actor.SplitPeaFrontShotTick = 0;
            _shootingCounter = Math.Max(1, _frontShoot.Counter);
            context.Report(ActorEventType.ShotStarted, 0, _frontShoot.Counter, 0, 0, actor.X, actor.Y);
        }
        else
        {
            _backShooting = true;
            _backTick = 0;
            actor.SplitPeaBackShotTick = 0;
            _shootingCounter = Math.Max(1, _backShoot.Counter);
            context.Report(ActorEventType.ShotStarted, 0, _backShoot.Counter, 0, 0, actor.X, actor.Y);
        }
        return true;
    }

    private void FireFront(ActorInstance actor, ActorContext context)
    {
        // Plant::Fire 4610-4623: mX + aOffsetX + 24, mY + aOffsetY - 33. The live muzzle
        // already carries GetPeaHeadOffset's raw track translation + (24,-33).
        var x = actor.X + actor.MuzzleLocalX;
        var y = ActorSimulation.AdjustPlantFireOriginY(actor, context.Host, actor.Y + actor.MuzzleLocalY);
        context.Host.SpawnProjectileRequest(actor, _projectile, x, y, actor.Row, 1, _frontFlags);
        context.Report(ActorEventType.Shot, 0, _frontTick, (int)(_frontTick * _frontShoot.Rate), 0, x, y);
        if (!string.IsNullOrEmpty(_spec.ThrowCue)) context.Cue(_spec.ThrowCue);
        actor.ShotsFired++;
    }

    private void FireBack(ActorInstance actor, ActorContext context)
    {
        // Plant::Fire 4616-4619: mX + aOffsetX - 64; the front origin is aOffsetX + 24, so the
        // back origin is the front origin - 88. Plant::Fire 4744-4747 MOTION_BACKWARDS and
        // Projectile.cpp 644-647 mPosX -= 3.33 (direction -1).
        var x = actor.X + actor.MuzzleLocalX + _spec.BackOriginDeltaX;
        var y = ActorSimulation.AdjustPlantFireOriginY(actor, context.Host, actor.Y + actor.MuzzleLocalY);
        context.Host.SpawnProjectileRequest(actor, _backProjectile, x, y, actor.Row, -1, _backFlags);
        context.Report(ActorEventType.Shot, 0, _backTick, (int)(_backTick * _backShoot.Rate), 0, x, y);
        if (!string.IsNullOrEmpty(_spec.ThrowCue)) context.Cue(_spec.ThrowCue);
        actor.ShotsFired++;
    }
}

/// <summary>Pure source target-shape helpers for Plant::FindStarFruitTarget and
/// Zombie::ZombieTargetLeadX (PvZ-Portable Plant.cpp 859-911 / Zombie.cpp 3939-3958).</summary>
public static class StarTargetRules
{
    public const float ZombieRectHeight = 115f;
    /// <summary>Projectile::FindCollisionTarget 246-249: PROJECTILE_STAR with mProjectileAge &lt; 25
    /// and mVelX &gt;= 0 skips Digger targets (up/down/right stars; left-moving stars never skip).</summary>
    public static bool SkipsEarlyDigger(int projectileAge, float velocityX) =>
        projectileAge < 25 && velocityX >= 0f;

    public static bool IsWalkingBackwards(ActorInstance zombie) => ZombieAttackRules.IsWalkingBackwards(zombie);

    public static bool IsNotWalking(ActorInstance zombie) =>
        zombie.Phase == ActorPhase.Attacking || zombie.IceTrapTicks > 0 ||
        (zombie.Definition.Digger is not null && zombie.State is DiggerComponent.StateRising
            or DiggerComponent.StatePauseWithoutAxe or DiggerComponent.StateRiseWithoutAxe
            or DiggerComponent.StateStunned) ||
        (zombie.Definition.JackInTheBox is not null && zombie.State == JackInTheBoxComponent.StatePopping);

    public static float ZombieTargetLeadX(ActorInstance zombie, float time)
    {
        var speed = zombie.Speed;
        if (zombie.ChilledTicks > 0) speed *= zombie.ChillSpeedFactor;
        if (IsWalkingBackwards(zombie)) speed = -speed;
        if (IsNotWalking(zombie)) speed = 0f;
        var body = ZombieBodySpan.From(zombie);
        // Source GetZombieRect/mWidth/mZombieRect are ints: mWidth/2 is integer division.
        var centerX = (int)zombie.X + (int)body.Left + ((int)body.Width) / 2;
        return centerX - speed * time;
    }

    /// <summary>Plant::FindStarFruitTarget 859-911 (boss exception 875-876: mPlantCol >= 5).</summary>
    public static bool FindStarFruitTarget(ActorInstance plant, StarfruitDefinition spec, IReadOnlyList<ActorInstance> zombies)
    {
        if (plant.RecentlyEatenCountdown > 0)
            return true;
        var flags = (DamageRangeFlags)spec.DamageRangeFlags;
        var mX = (int)plant.X;
        var mY = (int)plant.Y;
        var centerX = mX + (int)spec.TargetCenterOffsetX;
        var centerY = mY + (int)spec.TargetCenterOffsetY;
        for (var i = 0; i < zombies.Count; i++)
        {
            var z = zombies[i];
            if (z is null || !z.IsZombie || !z.IsAlive)
                continue;
            if (!CombatEligibility.EffectedByDamage(z, flags))
                continue;
            // R162 B: Plant.cpp 875-876 — ZOMBIE_BOSS is a starfruit target from column 5 onward,
            // regardless of whether its body rect is inside the normal centre/angle windows.
            if (z.IsBossZombie && PlantStackRules.CellColumn(plant) >= 5)
                return true;
            var body = ZombieBodySpan.From(z); // already mirrored for IsWalkingBackwards
            var width = ((int)body.Width);
            var zX = (int)z.X;
            var rectX = zX + (int)body.Left;
            // Zombie::GetZombieRect 8305-8323: mZombieRect.mY (Melee.BodyTop; PogoBreak 17 in
            // BodyTopOffset) + Offset(..., mY + mBodyY) where GetDrawPos mBodyY=-mAltitude.
            // Rect is int: bodyTop + (int)(mY + bodyTopOffset - altitude).
            var rectY = (int)(z.Definition.Melee?.BodyTop ?? 0f) +
                (int)(z.Y + z.BodyTopOffset - z.Altitude);
            if (z.Row == plant.Row)
            {
                if (rectX + width < centerX)
                    return true;
                continue;
            }
            if (z.Definition.Digger is not null)
                width += (int)spec.DiggerTargetWidthBonus;
            var halfWidth = width / 2;
            var dx = centerX - (rectX + halfWidth);
            var dy = centerY - (rectY + (int)ZombieRectHeight / 2);
            var time = MathF.Sqrt(dx * dx + dy * dy) / Math.Max(0.001f, spec.StarSpeed);
            var hitX = (int)(ZombieTargetLeadX(z, time) - width / 2f);
            if (hitX + width > centerX && hitX < centerX)
                return true;
            var centerZombieX = hitX + halfWidth;
            var centerZombieY = rectY + (int)ZombieRectHeight / 2;
            var angle = MathF.Atan2(centerZombieY - centerY, centerZombieX - centerX) * (180f / MathF.PI);
            if (Math.Abs(z.Row - plant.Row) < 2)
            {
                if ((angle > 20f && angle < 40f) || (angle < -25f && angle > -45f))
                    return true;
            }
            else
            {
                if ((angle > 25f && angle < 35f) || (angle < -28f && angle > -38f))
                    return true;
            }
        }
        return false;
    }
}

/// <summary>
/// W4 P_30 STARFRUIT component. LaunchStarFruit: if FindStarFruitTarget() then
/// PlayBodyReanim("anim_shoot", PLAY_ONCE_AND_HOLD, blend20, 28fps) and mShootingCounter=40.
/// UpdateShooting decrements each tick: at counter==1 (39 elapsed ticks) Plant::Fire ->
/// StarFruitFire: FOLEY_THROW + five PROJECTILE_STAR projectiles (mX+25,mY+25) with the five
/// fixed velocity pairs and two shared-RNG draws per projectile (rotationSpeed 0.05..0.1,
/// then Rand(2) sign). mShootingCounter returns to 0 at the following tick; the body clip
/// continues until mLoopCount>0 (~61 updates) then PlayIdleAnim(defFPS=12).
/// </summary>
public sealed class StarfruitComponent : IActorComponent
{
    private readonly StarfruitDefinition _spec;
    private readonly ShootDefinition _shoot;
    private readonly ProjectileDefinition _projectile;
    private readonly int _launchRate;
    private readonly int _launchResetJitter;
    private readonly DamageRangeFlags _flags;
    private readonly int _clipTicks;
    private bool _fired;

    public StarfruitComponent(ComponentDefinition definition, ActorDefinition actor, ActorCatalog catalog)
    {
        _ = definition;
        _spec = actor.Starfruit ?? throw new InvalidOperationException($"{actor.Id} starfruit component has no starfruit data block");
        _shoot = _spec.Shoot;
        _projectile = catalog.GetProjectile(actor.Projectile);
        _launchRate = Math.Max(1, _spec.LaunchRate > 0 ? _spec.LaunchRate : actor.AttackInterval);
        _launchResetJitter = Math.Max(1, _spec.LaunchResetJitter);
        _flags = (DamageRangeFlags)_spec.DamageRangeFlags;
        _clipTicks = Math.Max(1, (int)MathF.Ceiling(Math.Max(1, _shoot.FrameCount) * 100f / MathF.Max(0.001f, _shoot.Rate)));
    }

    public string Type => "starfruit";
    public StarfruitDefinition Spec => _spec;

    public void OnSpawn(ActorInstance actor, ActorContext context)
    {
        actor.ProjectileDefinition = _projectile;
        actor.ActiveShoot = null;
        actor.ActiveShotRangeFlags = null;
        actor.PendingShotRangeFlags = null;
        actor.ShotActive = false;
        actor.ShotTick = 0;
        actor.ShotFrame = 0f;
        actor.ShotReleasePending = false;
        _fired = false;
        actor.AttackCooldown = actor.IsPreview ? 0 : context.Rng.NextBelow(_launchRate + 1);
    }

    public void Tick(ActorInstance actor, ActorContext context)
    {
        if (actor.IsPreview || !actor.AiEnabled || actor.Sleeping || !actor.IsAlive)
            return;
        if (actor.ShotActive)
            AdvanceShooting(actor, context);
        UpdateShooter(actor, context);
    }

    private void UpdateShooter(ActorInstance actor, ActorContext context)
    {
        actor.AttackCooldown--;
        if (actor.AttackCooldown > 0)
            return;
        actor.AttackCooldown = _launchRate - context.Rng.NextBelow(_launchResetJitter);
        if (!StarTargetRules.FindStarFruitTarget(actor, _spec, context.Host.ZombieInstances))
            return;
        actor.ShotGeneration++;
        actor.ShotActive = true;
        actor.ShotTick = 0;
        actor.ShotFrame = 0f;
        actor.ActiveShoot = _shoot;
        _fired = false;
        context.Report(ActorEventType.ShotStarted, 0, _shoot.Counter, 0, 0, actor.X, actor.Y);
    }

    private void AdvanceShooting(ActorInstance actor, ActorContext context)
    {
        actor.ShotTick++;
        actor.ShotFrame = actor.ShotTick * _shoot.Rate / 100f;
        if (!_fired && actor.ShotTick >= _shoot.FireTick)
        {
            _fired = true;
            FireStars(actor, context);
        }
        if (actor.ShotTick >= _clipTicks)
        {
            actor.ShotActive = false;
            actor.ActiveShoot = null;
            actor.BodyAnimationRateFps = _spec.BodyIdleFps;
        }
    }

    private void FireStars(ActorInstance actor, ActorContext context)
    {
        if (!string.IsNullOrEmpty(_spec.ThrowCue)) context.Cue(_spec.ThrowCue);
        var mX = MathF.Truncate(actor.X);
        var mY = MathF.Truncate(actor.Y);
        var x = mX + _spec.FireOriginX;
        var y = mY + _spec.FireOriginY;
        var speed = _spec.StarSpeed;
        var angle = _spec.StarAngleDegrees * (MathF.PI / 180f);
        var vx = MathF.Cos(angle) * speed;
        var vy = MathF.Sin(angle) * speed;
        var velocities = new (float X, float Y)[]
        {
            (-speed, 0f), (0f, speed), (0f, -speed), (vx, vy), (vx, -vy),
        };
        for (var i = 0; i < velocities.Length; i++)
        {
            // ProjectileInitialize 142-149: mShadowY += 15; mRotationSpeed = RandRangeFloat(.05,.1);
            // if (Rand(2)==0) mRotationSpeed = -mRotationSpeed. Projectile::Update adds rotation each
            // tick. Two shared board RNG draws per star, in AddProjectile order.
            var rotationSpeed = 0.05f + (float)context.Rng.NextFloatRange(0.05f);
            if (context.Rng.NextBelow(2) == 0)
                rotationSpeed = -rotationSpeed;
            context.Host.SpawnStarfruitProjectileRequest(actor, _projectile, x, y, actor.Row,
                velocities[i].X, velocities[i].Y, _flags, rotationSpeed);
            context.Report(ActorEventType.Shot, 0, actor.ShotTick, (int)(actor.ShotFrame * 100f), i, x, y);
            actor.ShotsFired++;
        }
    }
}

/// <summary>
/// W4 P_30 STARFRUIT contract (Plant.cpp 79 definition cost125/recharge750/SUBSHOOTER launch150;
/// LaunchStarFruit 913-920 PlayBodyReanim anim_shoot blend20 28fps counter40;
/// StarFruitFire 922-944 five PROJECTILE_STAR at (mX+25,mY+25): (-3.33,0),(0,+3.33),(0,-3.33),
/// (+2.883865,+1.665),(+2.883865,-1.665), FOLEY_THROW once; FindStarFruitTarget 859-911;
/// Projectile.cpp 142-149 star shadowY += 15 / rotationSpeed RandRangeFloat(.05,.1) then sign;
/// Update/UpdateNormalMotion 673-683: posY+=velY, posX+=velX, shadowY+=velY, row changes when
/// velY != 0; CheckForCollision 295-304: star dies above 600 / below 40 and the PEA|STAR
/// shadow-delta > 90 hit test skip; GetDamageFlags 415-418 star moving left bypasses shields;
/// FindCollisionTarget 246-249 right-moving stars &lt;25 age skip DIGGER; Draw 1002-1004 image
/// IMAGE_PROJECTILE_STAR centre rotation; DrawShadow 1115-1117 offset X +7).
/// </summary>
public sealed class StarfruitDefinition
{
    /// <summary>Body shot: anim_shoot, layer body (so Actor's SeekShootFrame drives the body).</summary>
    public ShootDefinition Shoot { get; set; } = new();
    public int DamageRangeFlags { get; set; } = 1;
    public int LaunchRate { get; set; } = 150;
    public int LaunchResetJitter { get; set; } = 15;
    public float StarSpeed { get; set; } = 3.33f;
    public float StarAngleDegrees { get; set; } = 30f;
    public float FireOriginX { get; set; } = 25f;
    public float FireOriginY { get; set; } = 25f;
    public float TargetCenterOffsetX { get; set; } = 40f;
    public float TargetCenterOffsetY { get; set; } = 40f;
    public float DiggerTargetWidthBonus { get; set; } = 10f;
    public int DiggerEarlyRightSkipAge { get; set; } = 25;
    public float BodyIdleFps { get; set; } = 12f;
    public int BlendTicks { get; set; } = 20;
    public string ThrowCue { get; set; } = "shoot";
    public string Evidence { get; set; } = string.Empty;
}
