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

public readonly record struct ProjectileTarget(long Handle, float X, float Y, int Row, bool Alive,
    ZombieBodySpan? Body = null);

/// <summary>
/// Original 1.0.0.1051 projectile/zombie hit boxes (Lawn/Projectile.cpp, Lawn/Zombie.cpp):
/// mPosX/mPosY is the top-left of the 28x28 projectile image; the collision body is 40x40.
/// Pea-family projectiles extend 15 px to the left: Rect(mX-15, mY, 40+15, 40).
/// A normal zombie body is Rect(mX+36, mY+bodyY, 42, 115). Collision uses overlap &gt;= 0,
/// so the first forward-pea contact is mX + 40 == zombieX + 36, i.e. mX == zombieX - 4.
/// </summary>
public static class ProjectileCollision
{
    public const float BodySize = 40f;
    public const float PeaLeftExtend = 15f;
    public const float ZombieBodyLeft = 36f;
    public const float ZombieBodyWidth = 42f;
    public const float ZombieBodyHeight = 115f;
    /// <summary>Original WIDE_BOARD_WIDTH (GameConstants.h:32), hard-compared in Projectile::CheckForCollision Fun_0046ce9d.</summary>
    public const float WideBoardWidth = 800f;

    /// <summary>Original CheckForCollision pre-check: mPosX &gt; 800 || mPosX + mWidth(40) &lt; 0.</summary>
    public static bool IsOutsideBoard(float projectileX) =>
        projectileX > WideBoardWidth || projectileX + BodySize < 0f;

    public static bool IsPeaFamily(string? projectileId) =>
        string.Equals(projectileId, "PEA", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(projectileId, "SNOW_PEA", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(projectileId, "ZOMBIE_PEA", StringComparison.OrdinalIgnoreCase);

    /// <summary>Horizontal overlap of GetProjectileRect() with GetZombieRect().</summary>
    public static bool OverlapsZombieBody(float projectileX, float zombieX, bool peaFamily) =>
        OverlapsZombieBody(projectileX, zombieX, peaFamily, ZombieBodySpan.Default);

    public static bool OverlapsZombieBody(float projectileX, float zombieX, bool peaFamily, ZombieBodySpan body)
    {
        var left = projectileX - (peaFamily ? PeaLeftExtend : 0f);
        var right = projectileX + BodySize;
        return right >= zombieX + body.Left && left <= zombieX + body.Right;
    }
}

/// <summary>
/// Legacy pure straight/pea collision helpers kept for the existing ProjectileParticles tests.
/// r60: the live battle pool no longer uses these id-string branches - LevelRuntime owns
/// BattleProjectile subclasses (PeaProjectile / SnowPeaProjectile / PuffProjectile) with their
/// own motion, collision rect, shadow and draw policy.
/// </summary>
public static class ProjectileMotion
{
    /// <summary>Strict left bound mPosX + mWidth(40) &lt; 0, mirrored for legacy callers.</summary>
    public const float MinX = -ProjectileCollision.BodySize;

    public static void Step(ProjectileInstance projectile)
    {
        if (projectile.Dead)
            return;
        projectile.X += projectile.Definition.Speed * projectile.Direction;
        if (ProjectileCollision.IsOutsideBoard(projectile.X))
            projectile.Dead = true;
    }

    public static bool TryFindHit(
        ProjectileInstance projectile,
        IReadOnlyList<ProjectileTarget> targets,
        out ProjectileTarget hit)
    {
        hit = default;
        // Original CheckForCollision dies on the shared board bounds before FindCollisionTarget.
        if (projectile.Dead || ProjectileCollision.IsOutsideBoard(projectile.X))
            return false;
        var bestX = float.MaxValue;
        var peaFamily = ProjectileCollision.IsPeaFamily(projectile.Definition.Id);
        foreach (var target in targets)
        {
            if (!target.Alive || target.Row != projectile.Row)
                continue;
            if (!ProjectileCollision.OverlapsZombieBody(projectile.X, target.X, peaFamily,
                    target.Body ?? ZombieBodySpan.Default))
                continue;
            if (target.X >= bestX)
                continue;
            bestX = target.X;
            hit = target;
        }

        return bestX < float.MaxValue;
    }
}
