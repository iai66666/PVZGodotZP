using System;
using System.Collections.Generic;
using PVZGodotZP.Core;

namespace PVZGodotZP.Actors;

/// <summary>
/// Generic row-area shooter (Fume-shroom; EN 1.0.0.1051 Plant::Fire seed 10 → DoRowAreaDamage(20, 2U),
/// FOLEY_FUME). It shares the ordinary shooter cadence and anim_shooting contract, but at
/// mShootingCounter==1 it applies a horizontal row-area hit (attack rect mX+60, width 340)
/// instead of spawning a projectile. Every living zombie in the same row whose body rect
/// [X+36, X+78] strictly overlaps the rect is hit with DamageFlags.HitsShieldAndBody (0b10):
/// shield and body/helmet both lose 20. All timings, rect, flags and cues come from component
/// params; no actor or level id is inspected.
/// </summary>
public sealed class RowAreaAttackComponent : IActorComponent
{
    private readonly ShootDefinition? _shoot;
    private readonly int _burstCount;
    private readonly int _launchRate;
    private readonly int _launchResetJitter;
    private readonly int _secondaryLaunchCounter;
    private readonly int _shotClipTicks;
    private readonly float _attackOffsetX;
    private readonly float _attackWidth;
    private readonly int _damage;
    private readonly DamageFlags _flags;
    private readonly DamageKind _kind;
    private readonly string _hitCue;
    private readonly string _attackCue;
    private readonly DamageRangeFlags _rangeFlags;
    // r60 Fume-cloud contract: UpdateShooting checks mShootingCounter==15 (elapsed ShotTick 35)
    // and calls AddAttachedParticle(mX+85, mY+31, RENDER_LAYER_PARTICLE row0, FUME_CLOUD).
    private readonly string _cloudParticle;
    private readonly int _cloudTick;
    private readonly float _cloudOffsetX;
    private readonly float _cloudOffsetY;
    private readonly int _cloudZIndex;
    // R146 P43 GLOOM_SHROOM extensions (empty/zero defaults preserve Fume exactly):
    // fireTicks/cloudTicks are elapsed ShotTick values; attackOffsetY/Height make the hit
    // test a rectangle instead of a same-row horizontal span.
    private readonly int[] _fireTicks;
    private readonly int[] _cloudTicks;
    private readonly float _attackOffsetY;
    private readonly float _attackHeight;
    private int _firedShotGeneration;

    public RowAreaAttackComponent(ComponentDefinition definition, ActorDefinition actor)
    {
        _shoot = actor.Shoot;
        _burstCount = Math.Max(1, definition.GetInt("burstCount", 1));
        _launchRate = Math.Max(1, definition.GetInt("launchRate", actor.AttackInterval));
        _launchResetJitter = Math.Max(1, definition.GetInt("launchResetJitter", 15));
        _secondaryLaunchCounter = _shoot is { SecondaryStartDelayTicks: > 0 }
            ? Math.Max(1, _launchRate - _shoot.SecondaryStartDelayTicks)
            : 0;
        _shotClipTicks = _shoot is null
            ? 0
            : (int)MathF.Ceiling(_shoot.FrameCount * 100f / MathF.Max(0.01f, _shoot.Rate));
        _attackOffsetX = definition.GetFloat("attackOffsetX", 60f);
        _attackWidth = Math.Max(1f, definition.GetFloat("attackWidth", 340f));
        _damage = Math.Max(0, definition.GetInt("damage", actor.Damage));
        // Original Fire passes 2U = DAMAGE_HITS_SHIELD_AND_BODY (bit 1).
        _flags = (DamageFlags)definition.GetInt("damageFlagsRaw", (int)DamageFlags.HitsShieldAndBody);
        _kind = definition.GetBool("explosiveDamage", false) ? DamageKind.Explosion : DamageKind.Normal;
        _hitCue = definition.GetString("hitCue", "splat");
        _attackCue = definition.GetString("attackCue", "fume");
        // Original Plant::GetDamageRangeFlags(FUME_SHROOM) = 9 (damage_grounds | damage_dogs).
        _rangeFlags = (DamageRangeFlags)definition.GetInt("damageRangeFlags",
            (int)(DamageRangeFlags.Ground | DamageRangeFlags.Dog));
        _cloudParticle = definition.GetString("cloudParticle", string.Empty);
        _cloudTick = definition.GetInt("cloudTick", 0);
        _cloudOffsetX = definition.GetFloat("cloudOffsetX", 85f);
        _cloudOffsetY = definition.GetFloat("cloudOffsetY", 31f);
        _cloudZIndex = definition.GetInt("cloudParticleZIndex", 45);
        _fireTicks = definition.GetIntList("fireTicks").ToArray();
        _cloudTicks = definition.GetIntList("cloudTicks").ToArray();
        _attackOffsetY = definition.GetFloat("attackOffsetY", 0f);
        _attackHeight = definition.GetFloat("attackHeight", 0f);
    }

    public string Type => "rowAreaAttack";
    public float AttackOffsetX => _attackOffsetX;
    public float AttackWidth => _attackWidth;
    public DamageFlags Flags => _flags;
    public DamageRangeFlags RangeFlags => _rangeFlags;
    public string CloudParticle => _cloudParticle;
    public int CloudTick => _cloudTick;
    public float CloudOffsetX => _cloudOffsetX;
    public float CloudOffsetY => _cloudOffsetY;
    public int CloudParticleZIndex => _cloudZIndex;

    /// <summary>Original FindTargetZombie against the same row-area attack rect that Fire() damages.</summary>
    internal bool HasTargetInAttackRect(ActorInstance actor, ActorContext context)
    {
        if (_attackHeight > 0f)
            return context.Host.GloomAreaHasTarget(actor, GloomSpec(actor, 0));
        return context.Host.TryGetZombieTargetInAttackSpan(actor, actor.X + _attackOffsetX,
            actor.X + _attackOffsetX + _attackWidth, _rangeFlags, out _);
    }

    private GloomAreaDamageSpec GloomSpec(ActorInstance actor, int damage)
    {
        var left = actor.X + _attackOffsetX;
        var top = actor.Y + _attackOffsetY;
        return new GloomAreaDamageSpec(actor.Handle, actor.Row, left, top, left + _attackWidth,
            top + _attackHeight, damage <= 0 ? _damage : damage, _flags, _kind, _rangeFlags);
    }

    public void OnSpawn(ActorInstance actor, ActorContext context)
    {
        // Same non-MakesSun PlantInitialize roll as ShooterComponent: Rand(launchRate+1).
        actor.AttackCooldown = context.Rng.NextBelow(_launchRate + 1);
        actor.ProjectileDefinition = null;
        actor.ShotActive = false;
        actor.ShotTick = 0;
        actor.ShotFrame = 0f;
        actor.ShotReleasePending = false;
        actor.ShotGeneration = 0;
        actor.PendingShotTick = 0;
        actor.PendingShotFrame = 0f;
        actor.PendingShotGeneration = 0;
        _firedShotGeneration = 0;
    }

    public void Tick(ActorInstance actor, ActorContext context)
    {
        if (actor.Sleeping)
            return;
        if (_shoot is null)
            return;

        // UpdateShooting runs before UpdateShooter in the original 100 Hz update.
        if (actor.ShotActive)
            AdvanceShot(actor, context);

        actor.AttackCooldown--;
        if (actor.AttackCooldown <= 0)
        {
            actor.AttackCooldown = _launchRate - context.Rng.NextBelow(_launchResetJitter);
            actor.BurstRemaining = 0;
            if (HasTargetInAttackRect(actor, context))
                StartShot(actor, context);
        }
        if (_burstCount > 1 && _secondaryLaunchCounter > 0 &&
            actor.AttackCooldown == _secondaryLaunchCounter &&
            HasTargetInAttackRect(actor, context))
        {
            if (actor.BurstRemaining > 0)
                actor.BurstRemaining--;
            StartShot(actor, context, secondary: true);
        }
    }

    private void StartShot(ActorInstance actor, ActorContext context, bool secondary = false)
    {
        // Plant::FindTargetAndFire 721 calls EndBlink when the attack clip begins (Gloom).
        actor.PlantBlink?.EndBlink();
        actor.ShotGeneration++;
        actor.ShotActive = true;
        actor.ShotTick = 0;
        actor.ShotFrame = 0f;
        if (!secondary && _burstCount > 1)
            actor.BurstRemaining = _burstCount - 1;
        context.Report(ActorEventType.ShotStarted, 0, _shoot!.Counter, 0, 0, actor.X, actor.Y);
    }

    private void AdvanceShot(ActorInstance actor, ActorContext context)
    {
        var shoot = _shoot!;
        actor.ShotTick++;
        actor.ShotFrame = actor.ShotTick * shoot.Rate / 100f;
        // Plant::UpdateShooting: mShootingCounter-- then (FUME) when it equals 15 add the
        // attached FumeCloud at (mX+85, mY+31) on the PARTICLE row0 render order. The
        // counter starts at 50 (shoot.Counter), so it hits 15 on the 35th update.
        var emitCloud = _cloudTicks.Length > 0 ? Array.IndexOf(_cloudTicks, actor.ShotTick) >= 0
                                                : _cloudTick > 0 && actor.ShotTick == _cloudTick;
        if (_cloudParticle.Length > 0 && emitCloud)
            context.ReportParticle(_cloudParticle, actor.X + _cloudOffsetX, actor.Y + _cloudOffsetY, RowBandZ.Particle(actor.Row));
        // R146 GLOOM: four fire ticks inside one anim_shooting generation; legacy Fume keeps
        // the single FireTick (elapsed Counter-1) path unchanged.
        if (_fireTicks.Length > 0)
        {
            if (Array.IndexOf(_fireTicks, actor.ShotTick) >= 0) Fire(actor, context);
        }
        else if (_firedShotGeneration != actor.ShotGeneration && actor.ShotTick >= shoot.FireTick)
        {
            _firedShotGeneration = actor.ShotGeneration;
            Fire(actor, context);
        }
        // mShootingCounter drifts on 1 until the one-shot clip's mLoopCount>0; the original
        // returns to idle on the following update. ShotTick>clipTicks drops the seek here.
        if (actor.ShotTick > _shotClipTicks)
        {
            actor.ShotActive = false;
            // r57: body-layer shooters (Fume-shroom) restore the reanim definition FPS at clip
            // completion (GOTY UpdateShooting 3411-3414) without an RNG draw.
            PlantAnimationRates.OnBodyShootingClipCompleted(actor);
        }
    }

    private void Fire(ActorInstance actor, ActorContext context)
    {
        var left = actor.X + _attackOffsetX;
        var right = left + _attackWidth;
        if (_attackHeight > 0f)
        {
            var rectSpec = GloomSpec(actor, _damage);
            var rectHits = context.Host.GloomAreaDamageRequest(actor, in rectSpec, () =>
            {
                if (_hitCue.Length > 0) context.Cue(_hitCue);
            });
            if (_attackCue.Length > 0) context.Cue(_attackCue);
            actor.ShotsFired++;
            context.Report(ActorEventType.Shot, 0, rectHits, _damage, (int)_flags, left, right);
            return;
        }
        var spec = new RowAreaDamageSpec(actor.Handle, actor.Row, left, right, _damage, _flags, _kind, _rangeFlags);
        // Plant::DoRowAreaDamage: for each same-row eligible zombie in board order it calls
        // TakeDamage(20, flags 2) and IMMEDIATELY PlayFoley(FOLEY_SPLAT) inside the loop. The
        // callback lets the real bridge interleave each hit's damage and its splat cue; mocked
        // hosts inherit the legacy (apply all, then N callbacks) fallback. Plant::Fire then
        // plays FOLEY_FUME after the loop whether or not anything was hit.
        var hits = context.Host.RowAreaDamageRequest(actor, in spec, () =>
        {
            if (_hitCue.Length > 0)
                context.Cue(_hitCue);
        });
        if (_attackCue.Length > 0)
            context.Cue(_attackCue);
        actor.ShotsFired++;
        context.Report(ActorEventType.Shot, 0, hits, _damage, (int)_flags, left, right);
    }
}
