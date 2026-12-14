using System;
using System.Collections.Generic;
using PVZGodotZP.Core;

namespace PVZGodotZP.Actors;

/// <summary>
/// Generic, data-driven actor components. No per-plant/per-zombie class is allowed:
/// behaviour differences come from JSON parameters and projectile ids.
/// </summary>
public static class ActorComponentFactory
{
    public static IActorComponent? Create(ComponentDefinition definition, ActorDefinition actor, ActorCatalog catalog)
    {
        return definition.Type.ToLowerInvariant() switch
        {
            "health" => new HealthComponent(),
            "armor" => new ArmorComponent(definition),
            "shooter" => new ShooterComponent(definition, actor, catalog),
            "sunproducer" => new SunProducerComponent(definition),
            "fuseexplosion" => new FuseExplosionComponent(definition),
            "proximitymine" => new ProximityMineComponent(definition),
            "meleeconsume" => new MeleeConsumeComponent(definition),
            "walker" => new WalkerComponent(definition),
            "vault" => new VaultComponent(definition),
            _ => null,
        };
    }
}

/// <summary>Body health is owned by <see cref="ActorInstance"/>; this component marks the actor as damageable.</summary>
public sealed class HealthComponent : IActorComponent
{
    public string Type => "health";
    public void OnSpawn(ActorInstance actor, ActorContext context) { }
    public void Tick(ActorInstance actor, ActorContext context) { }
}

public sealed class ArmorComponent : IActorComponent
{
    private readonly int _helmet;
    private readonly int _shield;

    public ArmorComponent(ComponentDefinition definition)
    {
        _helmet = definition.GetInt("helmetHealth", 0);
        _shield = definition.GetInt("shieldHealth", 0);
    }

    public string Type => "armor";

    public void OnSpawn(ActorInstance actor, ActorContext context)
    {
        actor.HelmetMaxHealth = _helmet;
        actor.HelmetHealth = _helmet;
        actor.ShieldMaxHealth = _shield;
        actor.ShieldHealth = _shield;
    }

    public void Tick(ActorInstance actor, ActorContext context) { }
}

public sealed class ShooterComponent : IActorComponent
{
    private readonly ProjectileDefinition _projectile;
    private readonly int _burstCount;
    private readonly int _burstIntervalTicks;
    private readonly bool _nocturnal;

    public ShooterComponent(ComponentDefinition definition, ActorDefinition actor, ActorCatalog catalog)
    {
        _projectile = catalog.GetProjectile(actor.Projectile);
        _burstCount = Math.Max(1, definition.GetInt("burstCount", 1));
        _burstIntervalTicks = Math.Max(1, definition.GetInt("burstIntervalTicks", 1));
        _nocturnal = definition.GetBool("nocturnal", false);
    }

    public string Type => "shooter";

    public void OnSpawn(ActorInstance actor, ActorContext context)
    {
        actor.AttackCooldown = 0;
    }

    public void Tick(ActorInstance actor, ActorContext context)
    {
        if (_nocturnal && !context.IsNight)
        {
            actor.Sleeping = true;
            return;
        }

        actor.Sleeping = false;

        // The original Keeps ActionCounter ticking during the Repeater burst,
        // so the cooldown must advance even while BurstRemaining > 0.
        if (actor.BurstRemaining > 0)
        {
            actor.BurstTimer--;
            if (actor.BurstTimer <= 0)
            {
                actor.BurstRemaining--;
                actor.BurstTimer = _burstIntervalTicks;
                Fire(actor, context);
            }
        }

        if (actor.AttackCooldown > 0)
        {
            actor.AttackCooldown--;
        }

        if (actor.BurstRemaining > 0 || actor.AttackCooldown > 0)
            return;

        if (!context.Host.TryGetZombieTarget(actor, out _))
            return;

        Fire(actor, context);
        actor.AttackCooldown = actor.Definition.AttackInterval;
        if (_burstCount > 1)
        {
            actor.BurstRemaining = _burstCount - 1;
            actor.BurstTimer = _burstIntervalTicks;
        }
    }

    private void Fire(ActorInstance actor, ActorContext context)
    {
        var x = actor.X + actor.MuzzleLocalX;
        var y = actor.Y + actor.MuzzleLocalY;
        context.Host.SpawnProjectileRequest(actor, _projectile, x, y, actor.Row, 1);
        context.Report(ActorEventType.Shot, 0, 0, 0, 0, x, y);
        context.Cue(_projectile.Id switch
        {
            "PUFF" => "puff",
            "SNOW_PEA" => "snow_pea",
            _ => "throw",
        });
    }
}

public sealed class SunProducerComponent : IActorComponent
{
    private readonly int _minTicks;
    private readonly int _maxTicks;
    private readonly int _value;

    public SunProducerComponent(ComponentDefinition definition)
    {
        _minTicks = definition.GetInt("intervalMinTicks", 2350);
        _maxTicks = Math.Max(_minTicks, definition.GetInt("intervalMaxTicks", 2500));
        _value = definition.GetInt("sunValue", 25);
    }

    public string Type => "sunProducer";

    public void OnSpawn(ActorInstance actor, ActorContext context)
    {
        actor.StateTimer = context.Rng.NextRange(_minTicks, _maxTicks + 1);
    }

    public void Tick(ActorInstance actor, ActorContext context)
    {
        actor.StateTimer--;
        if (actor.StateTimer > 0)
            return;

        context.Host.SunRequest(actor, _value, actor.X + 40f, actor.Y + 40f);
        context.Report(ActorEventType.SunProduced, 0, _value, 0, 0, actor.X + 40f, actor.Y + 40f);
        actor.StateTimer = context.Rng.NextRange(_minTicks, _maxTicks + 1);
    }
}

public sealed class FuseExplosionComponent : IActorComponent
{
    private readonly int _fuseTicks;
    private readonly int _damage;
    private readonly int _radiusColumns;
    private readonly int _radiusRows;

    public FuseExplosionComponent(ComponentDefinition definition)
    {
        _fuseTicks = Math.Max(1, definition.GetInt("fuseTicks", 1200));
        _damage = definition.GetInt("damage", 1800);
        _radiusColumns = definition.GetInt("radiusColumns", 1);
        _radiusRows = definition.GetInt("radiusRows", 1);
    }

    public string Type => "fuseExplosion";

    public void OnSpawn(ActorInstance actor, ActorContext context) => actor.StateTimer = _fuseTicks;

    public void Tick(ActorInstance actor, ActorContext context)
    {
        actor.StateTimer--;
        if (actor.StateTimer > 0)
            return;
        context.Host.ExplosionRequest(actor, _damage, _radiusColumns, _radiusRows);
        context.Report(ActorEventType.Explosion, 0, _damage, _radiusColumns, _radiusRows, actor.X, actor.Y);
        context.Cue("cherry_bomb");
        actor.RequestRemove();
    }
}

public sealed class ProximityMineComponent : IActorComponent
{
    private readonly int _armTicks;
    private readonly float _triggerRadiusX;
    private readonly int _damage;
    private readonly int _radiusColumns;
    private readonly int _radiusRows;

    public ProximityMineComponent(ComponentDefinition definition)
    {
        _armTicks = Math.Max(1, definition.GetInt("armTicks", 1500));
        _triggerRadiusX = definition.GetFloat("triggerRadiusX", 80f);
        _damage = definition.GetInt("damage", 1800);
        _radiusColumns = definition.GetInt("radiusColumns", 0);
        _radiusRows = definition.GetInt("radiusRows", 0);
    }

    public string Type => "proximityMine";

    public void OnSpawn(ActorInstance actor, ActorContext context)
    {
        actor.State = 0;
        actor.StateTimer = _armTicks;
    }

    public void Tick(ActorInstance actor, ActorContext context)
    {
        if (actor.State == 0)
        {
            actor.StateTimer--;
            if (actor.StateTimer <= 0)
                actor.State = 1;
            return;
        }

        if (!context.Host.TryGetZombieTarget(actor, out var target))
            return;
        if (Math.Abs(target.X - actor.X) > _triggerRadiusX)
            return;

        context.Host.ExplosionRequest(actor, _damage, _radiusColumns, _radiusRows);
        context.Report(ActorEventType.Explosion, target.Handle, _damage, _radiusColumns, _radiusRows, actor.X, actor.Y);
        actor.RequestRemove();
    }
}

public sealed class MeleeConsumeComponent : IActorComponent
{
    private readonly int _biteTicks;
    private readonly int _digestTicks;
    private readonly float _rangeX;

    public MeleeConsumeComponent(ComponentDefinition definition)
    {
        _biteTicks = Math.Max(1, definition.GetInt("biteTicks", 30));
        _digestTicks = Math.Max(1, definition.GetInt("digestTicks", 4200));
        _rangeX = definition.GetFloat("rangeX", 100f);
    }

    public string Type => "meleeConsume";

    public void OnSpawn(ActorInstance actor, ActorContext context)
    {
        actor.State = 0;
        actor.StateTimer = 0;
        actor.TargetHandle = 0;
    }

    public void Tick(ActorInstance actor, ActorContext context)
    {
        switch (actor.State)
        {
            case 0:
            {
                if (!context.Host.TryGetZombieTarget(actor, out var target))
                    return;
                if (target.X - actor.X > _rangeX || target.X < actor.X)
                    return;
                actor.TargetHandle = target.Handle;
                actor.State = 1;
                actor.StateTimer = _biteTicks;
                return;
            }
            case 1:
            {
                actor.StateTimer--;
                if (actor.StateTimer > 0)
                    return;
                if (context.Host.TryGetZombieTarget(actor, out var target) && target.Handle == actor.TargetHandle)
                {
                    context.Host.ChompRequest(actor, target);
                    context.Report(ActorEventType.Chomp, target.Handle, 0, 0, 0, target.X, target.Y);
                }

                actor.TargetHandle = 0;
                actor.State = 2;
                actor.StateTimer = _digestTicks;
                return;
            }
            case 2:
            {
                actor.StateTimer--;
                if (actor.StateTimer <= 0)
                    actor.State = 0;
                return;
            }
        }
    }
}

public sealed class VaultComponent : IActorComponent
{
    public VaultComponent(ComponentDefinition definition)
    {
        DurationTicks = Math.Max(1, definition.GetInt("durationTicks", 60));
        LandOffsetX = Math.Max(1, definition.GetInt("landOffsetX", 100));
    }

    public int DurationTicks { get; }
    public int LandOffsetX { get; }
    public string Type => "vault";
    public void OnSpawn(ActorInstance actor, ActorContext context) { }
    public void Tick(ActorInstance actor, ActorContext context) { }
}

public sealed class WalkerComponent : IActorComponent
{
    private readonly int _eatIntervalTicks;
    private readonly int _eatDamage;
    private readonly float _speedMin;
    private readonly float _speedMax;
    private VaultComponent? _vault;

    public WalkerComponent(ComponentDefinition definition)
    {
        _speedMin = definition.GetFloat("speedMin", 0.3f);
        _speedMax = definition.GetFloat("speedMax", _speedMin);
        _eatIntervalTicks = Math.Max(1, definition.GetInt("eatIntervalTicks", 4));
        _eatDamage = definition.GetInt("eatDamage", 4);
    }

    public string Type => "walker";

    public void OnSpawn(ActorInstance actor, ActorContext context)
    {
        _vault = actor.GetComponent<VaultComponent>();
        if (_speedMax > _speedMin)
        {
            actor.Speed = _speedMin + (float)context.Rng.NextFloatRange(_speedMax - _speedMin);
        }
        else
        {
            actor.Speed = _speedMin;
        }

        actor.Phase = ActorPhase.Walking;
    }

    public void Tick(ActorInstance actor, ActorContext context)
    {
        if (actor.Phase is ActorPhase.Dying or ActorPhase.Dead)
            return;

        if (actor.Phase == ActorPhase.Vaulting)
        {
            actor.X += actor.VaultSpeed;
            actor.Y = context.Host.GetRowY(actor.Row);
            actor.VaultTicks--;
            if (actor.VaultTicks <= 0)
            {
                actor.Phase = ActorPhase.Walking;
                actor.Vaulted = true;
            }

            return;
        }

        if (actor.Phase == ActorPhase.Attacking)
        {
            if (!context.Host.TryGetPlantTarget(actor, out var food))
            {
                actor.Phase = ActorPhase.Walking;
                return;
            }

            actor.AttackCooldown--;
            if (actor.AttackCooldown > 0)
                return;

            context.Host.DamageRequest(actor, food, _eatDamage, DamageKind.Normal);
            context.Report(ActorEventType.Damaged, food.Handle, _eatDamage, 0, 0, food.X, food.Y);
            actor.AttackCooldown = _eatIntervalTicks;
            return;
        }

        var factor = actor.ChilledTicks > 0 ? actor.ChillSpeedFactor : 1f;
        actor.X -= actor.Speed * factor;
        actor.Y = context.Host.GetRowY(actor.Row);

        if (!context.Host.TryGetPlantTarget(actor, out var plant))
        {
            actor.Phase = ActorPhase.Walking;
            return;
        }

        if (_vault is { } vault && !actor.Vaulted)
        {
            actor.Phase = ActorPhase.Vaulting;
            actor.VaultTicks = vault.DurationTicks;
            var targetX = plant.X - vault.LandOffsetX;
            actor.VaultSpeed = (targetX - actor.X) / vault.DurationTicks;
            return;
        }

        actor.Phase = ActorPhase.Attacking;
        actor.AttackCooldown = _eatIntervalTicks;
    }
}
