using System;
using System.Collections.Generic;

namespace PVZGodotZP.Actors;

/// <summary>
/// Runtime state for one actor. This object is shared by battle and preview: the
/// Godot Actor node wraps it, the headless simulation steps it, and nothing in it
/// references a scene, a level or an entity pool.
/// </summary>
public sealed class ActorInstance
{
    private readonly List<IActorComponent> _components = new();

    public long Handle { get; set; }
    public ActorDefinition Definition { get; private set; } = null!;
    public ActorId ActorId => Definition.Key;

    public float X { get; set; }
    public float Y { get; set; }
    public int Row { get; set; }
    public int Column { get; set; }

    public int MaxHealth { get; private set; }
    public int Health { get; private set; }
    public int HelmetHealth { get; set; }
    public int ShieldHealth { get; set; }
    public int HelmetMaxHealth { get; set; }
    public int ShieldMaxHealth { get; set; }

    public float Speed { get; set; }
    public float ChillSpeedFactor { get; set; } = 0.4f;
    public int ChilledTicks { get; set; }

    public bool AiEnabled { get; set; } = true;
    public bool IsPreview { get; set; }
    public ActorPhase Phase { get; set; } = ActorPhase.Idle;
    public bool RemoveRequested { get; private set; }

    public int AgeTicks { get; set; }
    public int AttackCooldown { get; set; }
    public int BurstRemaining { get; set; }
    public int BurstTimer { get; set; }
    public int State { get; set; }
    public int StateTimer { get; set; }

    public bool Sleeping { get; set; }
    public bool Variant { get; set; }
    public bool Vaulted { get; set; }
    public int VaultTicks { get; set; }
    public float VaultSpeed { get; set; }
    public long TargetHandle { get; set; }

    public bool HasVisualMuzzle { get; private set; }
    public float MuzzleLocalX { get; private set; }
    public float MuzzleLocalY { get; private set; }

    public IReadOnlyList<IActorComponent> Components => _components;
    public bool IsAlive => !RemoveRequested && Health > 0 && Phase is not (ActorPhase.Dying or ActorPhase.Dead);
    public bool IsZombie => Definition.Kind == ActorKind.Zombie;
    public bool IsPlant => Definition.Kind == ActorKind.Plant;

    public void Initialize(ActorDefinition definition, long handle, float x, float y, int row, int column, bool aiEnabled)
    {
        ArgumentNullException.ThrowIfNull(definition);
        Definition = definition;
        Handle = handle;
        X = x;
        Y = y;
        Row = row;
        Column = column;
        AiEnabled = aiEnabled;
        Phase = ActorPhase.Idle;
        RemoveRequested = false;
        AgeTicks = 0;
        AttackCooldown = 0;
        BurstRemaining = 0;
        BurstTimer = 0;
        State = 0;
        StateTimer = 0;
        Sleeping = false;
        Variant = false;
        Vaulted = false;
        VaultTicks = 0;
        VaultSpeed = 0f;
        TargetHandle = 0;
        ChilledTicks = 0;
        Speed = definition.Speed;
        MaxHealth = definition.Health;
        Health = definition.Health;
        HelmetMaxHealth = 0;
        ShieldMaxHealth = 0;
        HelmetHealth = 0;
        ShieldHealth = 0;
        HasVisualMuzzle = false;
        MuzzleLocalX = definition.Muzzle?.FallbackX ?? 40f;
        MuzzleLocalY = definition.Muzzle?.FallbackY ?? -5f;
        _components.Clear();
    }

    public void AddComponent(IActorComponent component) => _components.Add(component);

    public T? GetComponent<T>() where T : class, IActorComponent
    {
        foreach (var component in _components)
        {
            if (component is T typed)
                return typed;
        }

        return null;
    }

    public bool HasComponent(string type)
    {
        foreach (var component in _components)
        {
            if (string.Equals(component.Type, type, StringComparison.OrdinalIgnoreCase))
                return true;
        }

        return false;
    }

    /// <summary>Called every rendered frame by the Godot Actor; keeps the true reanim muzzle in sync.</summary>
    public void SetVisualMuzzle(float localX, float localY)
    {
        MuzzleLocalX = localX;
        MuzzleLocalY = localY;
        HasVisualMuzzle = true;
    }

    public void ApplyChill(int ticks, float speedFactor)
    {
        if (ticks <= 0)
            return;
        ChilledTicks = Math.Max(ChilledTicks, ticks);
        ChillSpeedFactor = Math.Clamp(speedFactor, 0.05f, 1f);
    }

    /// <summary>Applies shield, then helmet, then body damage. Returns true when the body died.</summary>
    public bool ApplyDamage(int amount, DamageKind kind = DamageKind.Normal)
    {
        if (amount <= 0 || !IsAlive)
            return false;

        var remaining = amount;
        if (ShieldHealth > 0)
        {
            var absorbed = Math.Min(ShieldHealth, remaining);
            ShieldHealth -= absorbed;
            remaining -= absorbed;
        }

        if (remaining > 0 && HelmetHealth > 0)
        {
            var absorbed = Math.Min(HelmetHealth, remaining);
            HelmetHealth -= absorbed;
            remaining -= absorbed;
        }

        if (remaining > 0)
        {
            Health -= remaining;
        }

        if (Health <= 0)
        {
            Health = 0;
            Phase = ActorPhase.Dying;
            return true;
        }

        return false;
    }

    public void RequestRemove()
    {
        RemoveRequested = true;
        Phase = ActorPhase.Dead;
    }

    public void MarkDying() => Phase = ActorPhase.Dying;
}

public interface IActorComponent
{
    string Type { get; }
    void OnSpawn(ActorInstance actor, ActorContext context);
    void Tick(ActorInstance actor, ActorContext context);
}