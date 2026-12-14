using System;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;

namespace PVZGodotZP.Level;

/// <summary>
/// Projectile impact particles: original 100 Hz PeaSplat/SnowPeaSplat/PuffSplat simulation,
/// attached to the hit zombie at the local offset used by Zombie::AddParticle.
/// LevelRuntime.cs only calls AdvanceProjectileParticles() and SpawnProjectileHitParticles().
/// </summary>
public sealed partial class LevelRuntime
{
    private readonly ProjectileParticleSystem _projectileParticles = new();

    /// <summary>Original 100 Hz impact particle pool (pure simulation; LevelScene draws RenderItems).</summary>
    public ProjectileParticleSystem ProjectileParticles => _projectileParticles;

    public int ProjectileHitCount { get; private set; }
    public ProjectileHitRecord? LastProjectileHit { get; private set; }

    private void AdvanceProjectileParticles()
    {
        if (_projectileParticles.ActiveEffects > 0 && Bridge is IActorCombatBridge combat)
        {
            _projectileParticles.FollowAnchors(handle => ResolveParticleAnchor(combat, handle));
        }

        _projectileParticles.Advance();
    }

    private static (float X, float Y)? ResolveParticleAnchor(IActorCombatBridge combat, long handle)
    {
        foreach (var snapshot in combat.SnapshotActors())
        {
            if (snapshot.IsZombie && snapshot.IsAlive && snapshot.Handle == (int)handle)
                return (snapshot.X, snapshot.Y);
        }

        return null;
    }

    /// <summary>
    /// Projectile::DoImpact branch for a zombie hit. The original does not spawn the splat at
    /// the culled projectile point: it calls theZombie-&gt;AddAttachedParticle with local
    /// (+~45, clamp 20..100), which is why the pea looks like it hits the zombie body.
    /// </summary>
    private void SpawnProjectileHitParticles(BattleProjectile projectile, float projectileX, ActorSnapshot zombie)
    {
        var kind = ProjectileHitParticles.KindFor(projectile.ProjectileId);
        if (kind == ProjectileSplatKind.None)
            return;

        // Actor.Y is the reanim render origin (battle zombies spawn 40 px above the original
        // mY). Zombie::AddParticle uses the original mY, so map the row back to its board Y.
        var zombieOriginY = BoardGeometry.GetPosYBasedOnRow(zombie.X, projectile.Row, Plan.Terrain);
        var (splatX, splatY) = ProjectileHitParticles.ZombieAttachedPosition(
            kind, projectileX, projectile.Y, zombie.X, zombieOriginY);
        _projectileParticles.Spawn(kind, splatX, splatY, projectile.Row,
            zombie.Handle, zombie.X, zombie.Y);
        ProjectileHitCount++;
        LastProjectileHit = new ProjectileHitRecord(projectile.Id, projectile.ProjectileId, projectileX,
            zombie.X, splatX, splatY, projectile.Row);
        GD.Print($"LEVEL projectile hit id={projectile.Id} type={projectile.ProjectileId} " +
                 $"pX={projectileX:F1} zX={zombie.X:F1} splat=({splatX:F1},{splatY:F1}) row={projectile.Row}");
    }

    /// <summary>Projectile::DoImpact else-branch (no zombie): world-space splat at mPos+12.</summary>
    private void SpawnProjectileHitParticles(BattleProjectile projectile, float projectileX)
    {
        var kind = ProjectileHitParticles.KindFor(projectile.ProjectileId);
        if (kind == ProjectileSplatKind.None)
            return;
        var (splatX, splatY) = ProjectileHitParticles.WorldPosition(kind, projectileX, projectile.Y);
        _projectileParticles.Spawn(kind, splatX, splatY, projectile.Row);
    }
}

/// <summary>Observable hit evidence for self-tests and the dev 30/60/144 harness.</summary>
public readonly record struct ProjectileHitRecord(
    int Id,
    string ProjectileId,
    float ProjectileX,
    float ZombieX,
    float SplatX,
    float SplatY,
    int Row);
