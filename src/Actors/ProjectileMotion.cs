using System;
using System.Collections.Generic;

namespace PVZGodotZP.Actors;

/// <summary>Scene-owned projectile state. LevelScene keeps the pool; actors only emit requests.</summary>
public sealed class ProjectileInstance
{
    public long Handle { get; set; }
    public ProjectileDefinition Definition { get; set; } = null!;
    public long OwnerHandle { get; set; }
    public ActorId OwnerActorId { get; set; }
    public float X { get; set; }
    public float Y { get; set; }
    public int Row { get; set; }
    public int Direction { get; set; } = 1;
    public int Damage { get; set; }
    public bool Dead { get; set; }

    public int ChillTicks => Definition.ChillTicks;
    public float ChillSpeedFactor => Definition.ChillSpeedFactor;
}

public readonly record struct ProjectileTarget(long Handle, float X, float Y, int Row, bool Alive);

/// <summary>Generic straight-line projectile component (pea/snow pea/puff share it).</summary>
public static class ProjectileMotion
{
    public const float MinX = -120f;

    public static void Step(ProjectileInstance projectile)
    {
        if (projectile.Dead)
            return;
        projectile.X += projectile.Definition.Speed * projectile.Direction;
        if (projectile.X > projectile.Definition.MaxX || projectile.X < MinX)
            projectile.Dead = true;
    }

    public static bool TryFindHit(
        ProjectileInstance projectile,
        IReadOnlyList<ProjectileTarget> targets,
        out ProjectileTarget hit)
    {
        hit = default;
        var bestDistance = float.MaxValue;
        foreach (var target in targets)
        {
            if (!target.Alive || target.Row != projectile.Row)
                continue;
            var distance = Math.Abs(target.X - projectile.X);
            if (distance > projectile.Definition.HitRadius || distance >= bestDistance)
                continue;
            bestDistance = distance;
            hit = target;
        }

        return bestDistance < float.MaxValue;
    }
}