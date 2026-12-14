using System;
using System.Collections.Generic;

namespace PVZGodotZP.Actors;

/// <summary>
/// Steps one actor instance. The scene bridge can call this from Actor.Tick; the
/// headless tests call it directly. No entity pool or scene object is referenced.
/// </summary>
public static class ActorSimulation
{
    public static ActorInstance Spawn(
        ActorCatalog catalog,
        ActorDefinition definition,
        long handle,
        float x,
        float y,
        int row,
        int column,
        bool aiEnabled,
        IActorHost host)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(definition);
        ArgumentNullException.ThrowIfNull(host);

        var actor = new ActorInstance();
        actor.Initialize(definition, handle, x, y, row, column, aiEnabled);
        var context = new ActorContext(actor, host);

        // Original order: Board::AddZombieInRow rolls !Rand(5) before ZombieInitialize;
        // PickRandomSpeed (walker OnSpawn) happens inside ZombieInitialize afterwards.
        if (definition.Appearance is { VariantChance: > 0f } && actor.IsZombie)
        {
            actor.Variant = host.Rng.NextBelow(5) == 0;
        }

        // Attach all components first so OnSpawn can look up siblings (walker -> vault).
        var created = new List<IActorComponent>(definition.Components.Count);
        foreach (var componentDefinition in definition.Components)
        {
            var component = ActorComponentFactory.Create(componentDefinition, definition, catalog);
            if (component is null)
                continue;
            created.Add(component);
            actor.AddComponent(component);
        }

        foreach (var component in created)
            component.OnSpawn(actor, context);

        host.ReportActorEvent(new ActorEvent(
            ActorEventType.Spawned, actor.Handle, actor.ActorId, 0, definition.LegacyIndex, row, 0, x, y));
        return actor;
    }

    public static void Step(ActorInstance actor, IActorHost host)
    {
        if (actor is null || host is null)
            return;
        if (!actor.AiEnabled || actor.IsPreview)
            return;
        if (!actor.IsAlive)
            return;

        actor.AgeTicks++;
        if (actor.ChilledTicks > 0)
            actor.ChilledTicks--;

        var context = new ActorContext(actor, host);
        foreach (var component in actor.Components)
            component.Tick(actor, context);

        // Headless path: a visual-bound actor releases at the rendered frame; a pure
        // simulation releases on the same FireTick/Frame contract immediately.
        if (actor.ShotReleasePending && !actor.VisualBound)
        {
            ReleaseShot(actor, host, actor.MuzzleLocalX, actor.MuzzleLocalY);
        }

        if (actor.Health <= 0 && actor.Phase != ActorPhase.Dying)
        {
            actor.MarkDying();
            host.ReportActorEvent(new ActorEvent(
                ActorEventType.Died, actor.Handle, actor.ActorId, 0, actor.Definition.LegacyIndex, actor.Row, 0, actor.X, actor.Y));
        }
    }

    /// <summary>Applies damage and reports the scene events consistently (battle and preview).</summary>
    public static bool ApplyDamage(ActorInstance actor, int amount, DamageKind kind, IActorHost host)
    {
        var died = actor.ApplyDamage(amount, kind);
        host.ReportActorEvent(new ActorEvent(
            ActorEventType.Damaged, actor.Handle, actor.ActorId, 0, amount, actor.Health, (int)kind, actor.X, actor.Y));
        if (died)
        {
            host.ReportActorEvent(new ActorEvent(
                ActorEventType.Died, actor.Handle, actor.ActorId, 0, actor.Definition.LegacyIndex, actor.Row, 0, actor.X, actor.Y));
        }

        return died;
    }

    public static void ApplyChill(ActorInstance actor, int ticks, float speedFactor) => actor.ApplyChill(ticks, speedFactor);

    /// <summary>
    /// Releases the pending shot at the animation frame where the original counter hits 1.
    /// The muzzle is sampled by <see cref="Presentation.Actors.Actor"/> at that same frame;
    /// headless callers pass the fallback/local muzzle.
    /// </summary>
    public static void ReleaseShot(ActorInstance actor, IActorHost host, float muzzleX, float muzzleY)
    {
        if (actor is null || host is null || !actor.ShotReleasePending)
            return;
        if (actor.ProjectileDefinition is not { } projectile)
            return;

        var shoot = actor.Definition.Shoot;
        var x = shoot?.OriginX is { } originX ? actor.X + originX : actor.X + muzzleX;
        var y = shoot?.OriginY is { } originY ? actor.Y + originY : actor.Y + muzzleY;
        host.SpawnProjectileRequest(actor, projectile, x, y, actor.Row, 1);
        host.ReportActorEvent(new ActorEvent(
            ActorEventType.Shot, actor.Handle, actor.ActorId, 0, actor.ShotTick, (int)(actor.ShotFrame * 100f),
            0, x, y));
        host.PlayCue(ShooterComponent.CueFor(projectile));
        actor.ShotReleasePending = false;
        actor.ShotActive = false;
        actor.ShotsFired++;
    }

    public static void Remove(ActorInstance actor, IActorHost host)
    {
        if (actor.RemoveRequested)
            return;
        actor.RequestRemove();
        host.ReportActorEvent(new ActorEvent(
            ActorEventType.Removed, actor.Handle, actor.ActorId, 0, 0, actor.Row, 0, actor.X, actor.Y));
    }
}
