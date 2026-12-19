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

    /// <summary>r118: the same two original tests against a host-supplied real-view window
    /// (LevelRuntime.ProjectileWindow): X &gt; Right || X + 40 &lt; Left.</summary>
    public static bool IsOutsideBoard(float projectileX, in ProjectileDespawnWindow window) =>
        projectileX > window.Right || projectileX + BodySize < window.Left;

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
/// r118: real-view horizontal despawn window for the BattleProjectile pool. The original
/// CheckForCollision bound (Projectile.cpp:274, EN 0x46ce9d) is the hard-coded 4:3 board:
///     mPosX &gt; WIDE_BOARD_WIDTH(800) || mPosX + mWidth(40) &lt; 0
/// In 16:9 the real visible world is [-133, 933]: a projectile at the old X=800..933 is still
/// completely on screen, so the old hard 800 cull popped it inside the view. LevelScene's
/// SyncWidescreenStageBounds() feeds this window from the real viewport + StageCamera + stage
/// shift, exactly like r113's BowlingVisibleWorldRight. On a wider view the right edge is
/// pushed out by <see cref="VisibleRightMargin"/> (same 50 as the r113 nut radius) so the
/// first post-move X &gt; Right already has the whole projectile visual off screen. 4:3 (or no
/// host sync at all) stays the exact original window Left=0, Right=800.
/// </summary>
public readonly record struct ProjectileDespawnWindow(float Left, float Right)
{
    /// <summary>The original 4:3 contract: mPosX &gt; 800 || mPosX + 40 &lt; 0.</summary>
    public static readonly ProjectileDespawnWindow Legacy = new(0f, ProjectileCollision.WideBoardWidth);

    /// <summary>
    /// r118: margin added to the real visible world right edge on widescreen. Derived from the
    /// shipped projectile visuals (opaque-pixel reach relative to mPosX, measured with
    /// scripts/firepea_envelope.py and Pillow):
    ///   PEA image 28x28 at (X,Y): alpha bbox x=2..26  -> [X, X+26];
    ///   SNOW_PEA image 28x28 at (X,Y): alpha bbox 0..26 -> [X, X+26];
    ///   PUFF / SCAREDY_PUFF puff1 32x27 centred at (X+16,Y+13.5) -> [X, X+32] at age>=30;
    ///   FIRE_PEA: LevelProjectileLayer draws NO cel; the attached REANIM_FIRE_PEA (FirePea.json
    ///     anim_all, 25 frames @12fps, attached at X-25,Y-25) over all tracks/frames reaches
    ///     x in [-32.278, +73.878] relative to the reanim origin -> [X-57.278, X+48.878] and
    ///     y in [+11.838, +65.958]; the left reach -57.3 is the widest projectile visual.
    /// 50 = BowlingRules.NutRadius clears that left reach by 7.7px (and the original 40-wide
    /// mWidth collision box / 28..32px sprites are far narrower). With Right = visibleRight + 50
    /// the first post-move X &gt; Right puts every projectile pixel (and the whole 40px box)
    /// beyond the real screen right edge: 16:9 = 933 + 50 = 983, identical to r113's 983.
    /// </summary>
    public const float VisibleRightMargin = 50f;

    /// <summary>
    /// Keep the original 4:3 window verbatim unless the host reports an actually wider visible
    /// world right edge. Then the same two original tests are kept against the real screen
    /// edges: a leftward projectile is culled once its whole 40px body is left of the real view
    /// (X + 40 &lt; Left; 16:9 Left=-133 -> X &lt; -173 instead of the old X &lt; -40, which sat 93px
    /// inside the extra visible left band), and the right edge gets the margin above
    /// (16:9: 933 + 50 = 983).
    /// </summary>
    public static ProjectileDespawnWindow ForVisibleStage(float visibleLeft, float visibleRight)
    {
        if (!(visibleRight > ProjectileCollision.WideBoardWidth))
            return Legacy;
        return new ProjectileDespawnWindow(MathF.Min(0f, visibleLeft), visibleRight + VisibleRightMargin);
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
