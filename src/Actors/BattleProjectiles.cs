using System;
using PVZGodotZP.Core;

namespace PVZGodotZP.Actors;

/// <summary>Original ProjectileMotion family (r60). One concrete BattleProjectile subclass per family.</summary>
public enum ProjectileMotionKind
{
    /// <summary>MOTION_STRAIGHT: constant horizontal velocity; pea-family collision rect; torchwood eligible.</summary>
    Straight = 0,
    /// <summary>MOTION_PUFF: constant horizontal velocity with an age-75 pre-collision death (Projectile.cpp:266-272).</summary>
    Puff = 1,
}

/// <summary>World-space top-left draw rectangle of one projectile cel.</summary>
public readonly record struct ProjectileDrawFrame(float X, float Y, float Width, float Height);

/// <summary>
/// One live battle projectile. r60 refactor: the pool no longer reuses one record + id string
/// switches for every bullet. Each original motion family is its own class sharing this base:
///   PeaProjectile      — MOTION_STRAIGHT, GetProjectileRect extends 15px left, ground shadow,
///                        the only family eligible for Torchwood conversion (with SnowPea).
///   SnowPeaProjectile  — PeaProjectile with the chill payload (ChillTicks 1000 / x0.4 / cue).
///   PuffProjectile     — MOTION_PUFF: 40x40 rect (no left extend), no ground shadow, age
///                        curve .3→1 over ticks 0..30, static puff1 centered at (X+16,Y+13.5),
///                        dies at age>=75 BEFORE collision, never converts at Torchwood.
/// The runtime (LevelRuntime.UpdateProjectiles) still owns the damage pipeline, audio and
/// particle hand-off; this hierarchy owns the projectile-specific geometry, lifetime, shadow
/// and draw placement.
/// </summary>
public abstract class BattleProjectile
{
    protected BattleProjectile(int id, ProjectileDefinition definition, float x, float y, int row,
        float velocityX, int damage, float shadowY, bool shadowOnHighGround, DamageRangeFlags rangeFlags)
    {
        Definition = definition ?? throw new ArgumentNullException(nameof(definition));
        Id = id;
        ProjectileId = definition.Id;
        X = x;
        Y = y;
        Row = row;
        VelocityX = velocityX;
        Damage = damage;
        ShadowY = shadowY;
        ShadowOnHighGround = shadowOnHighGround;
        RangeFlags = rangeFlags;
        ChillTicks = definition.ChillTicks;
        ChillSpeedFactor = definition.ChillSpeedFactor;
        MaxAgeTicks = definition.MaxAgeTicks;
        ChillCue = definition.ChillCue;
    }

    public int Id { get; }
    public ProjectileDefinition Definition { get; }
    public string ProjectileId { get; }
    public float X { get; set; }
    public float Y { get; }
    public int Row { get; }
    public float VelocityX { get; set; }
    public int Damage { get; }
    public float ShadowY { get; set; }
    public bool ShadowOnHighGround { get; set; }
    public int ChillTicks { get; }
    public float ChillSpeedFactor { get; }
    public int MaxAgeTicks { get; }
    public string ChillCue { get; }
    public DamageRangeFlags RangeFlags { get; }
    public int AgeTicks { get; protected set; }
    public bool Dead { get; protected set; }

    public abstract ProjectileMotionKind Motion { get; }
    public abstract bool HasGroundShadow { get; }
    /// <summary>GetProjectileRect() left extension: 15 for PEA/SNOW_PEA/ZOMBIE_PEA, 0 for PUFF.</summary>
    public abstract int CollisionLeftExtend { get; }
    /// <summary>Projectile::PeaAboutToHitTorchwood: only MOTION_STRAIGHT PEA / SNOW_PEA convert.</summary>
    public virtual bool CanConvertAtTorchwood => false;

    /// <summary>Projectile::DoImpact splat/particle profile selected by this projectile's class.</summary>
    public abstract ProjectileSplatKind SplatKind { get; }

    /// <summary>Projectile::Update: mProjectileAge++ then UpdateMotion adds mVelX.</summary>
    public void AdvanceMotion()
    {
        if (Dead)
            return;
        AgeTicks++;
        X += VelocityX;
    }

    /// <summary>
    /// Projectile::CheckForCollision pre-checks executed after the motion update and BEFORE
    /// FindCollisionTarget: PUFF dies at age>=75; every projectile dies out of board bounds.
    /// </summary>
    public abstract bool ExpiredAfterMotion();

    /// <summary>GetRectOverlap(GetProjectileRect(), GetZombieRect()) >= 0 against the ordinary body [zX+36,zX+78].</summary>
    public bool OverlapsZombieBody(float zombieX)
    {
        var left = X - CollisionLeftExtend;
        var right = X + ProjectileCollision.BodySize;
        return right >= zombieX + ProjectileCollision.ZombieBodyLeft &&
               left <= zombieX + ProjectileCollision.ZombieBodyLeft + ProjectileCollision.ZombieBodyWidth;
    }

    /// <summary>Per-tick shadow row-slope hand-off for projectiles that draw IMAGE_PEA_SHADOWS.</summary>
    public virtual void AfterSurvivingTick(TerrainKind terrain)
    {
        if (!HasGroundShadow)
            return;
        ShadowY = ProjectileShadow.StepShadowY(ShadowY, X - VelocityX, X, Row, terrain);
    }

    /// <summary>Projectile::DrawShadow: false for Puff, pea/snow style for the straight family.</summary>
    public virtual bool TryGroundShadowAnchor(TerrainKind terrain, out ProjectileShadowAnchor anchor)
    {
        anchor = default;
        return false;
    }

    /// <summary>Projectile::Draw placement for this frame (centered scaled cel for Puff, top-left for peas).</summary>
    public abstract ProjectileDrawFrame ResolveDraw(float textureWidth, float textureHeight);

    public void Die() => Dead = true;

    /// <summary>
    /// Class factory: the projectile definition's Motion selects the motion family; a straight
    /// projectile carrying the chill payload becomes SnowPeaProjectile. No callers switch on
    /// an id string.
    /// </summary>
    public static BattleProjectile Create(int id, ProjectileDefinition definition, float x, float y, int row,
        float velocityX, int damage, float shadowY, bool shadowOnHighGround, DamageRangeFlags rangeFlags)
    {
        ArgumentNullException.ThrowIfNull(definition);
        if (definition.Motion == ProjectileMotionKind.Puff)
            return new PuffProjectile(id, definition, x, y, row, velocityX, damage, shadowY, shadowOnHighGround, rangeFlags);
        if (definition.ChillTicks > 0)
            return new SnowPeaProjectile(id, definition, x, y, row, velocityX, damage, shadowY, shadowOnHighGround, rangeFlags);
        return new PeaProjectile(id, definition, x, y, row, velocityX, damage, shadowY, shadowOnHighGround, rangeFlags);
    }
}

/// <summary>MOTION_STRAIGHT pea: pea-family 40x40 projectile rect extended 15px left; torchwood-eligible.</summary>
public class PeaProjectile : BattleProjectile
{
    protected static readonly ProjectileShadow.Style PeaShadowStyle = new(3f, 1f, 1f);

    public PeaProjectile(int id, ProjectileDefinition definition, float x, float y, int row, float velocityX,
        int damage, float shadowY, bool shadowOnHighGround, DamageRangeFlags rangeFlags)
        : base(id, definition, x, y, row, velocityX, damage, shadowY, shadowOnHighGround, rangeFlags)
    {
    }

    public override ProjectileMotionKind Motion => ProjectileMotionKind.Straight;
    public override bool HasGroundShadow => true;
    public override int CollisionLeftExtend => (int)ProjectileCollision.PeaLeftExtend;
    public override bool CanConvertAtTorchwood => true;
    public override ProjectileSplatKind SplatKind => ProjectileSplatKind.Pea;

    public override bool ExpiredAfterMotion() => X > Definition.MaxX || X < -80f;

    public override bool TryGroundShadowAnchor(TerrainKind terrain, out ProjectileShadowAnchor anchor) =>
        ProjectileShadow.TryAnchor(PeaShadowStyle, X, ShadowY, Row, terrain, ShadowOnHighGround, out anchor);

    public override ProjectileDrawFrame ResolveDraw(float textureWidth, float textureHeight) =>
        new(X, Y, textureWidth, textureHeight);
}

/// <summary>MOTION_STRAIGHT snow pea: pea geometry + Zombie::ApplyChill payload (1000 ticks, speed x0.4).</summary>
public sealed class SnowPeaProjectile : PeaProjectile
{
    private static readonly ProjectileShadow.Style SnowShadowStyle = new(-1f, 1.3f, 1.3f);

    public SnowPeaProjectile(int id, ProjectileDefinition definition, float x, float y, int row, float velocityX,
        int damage, float shadowY, bool shadowOnHighGround, DamageRangeFlags rangeFlags)
        : base(id, definition, x, y, row, velocityX, damage, shadowY, shadowOnHighGround, rangeFlags)
    {
    }

    public override bool TryGroundShadowAnchor(TerrainKind terrain, out ProjectileShadowAnchor anchor) =>
        ProjectileShadow.TryAnchor(SnowShadowStyle, X, ShadowY, Row, terrain, ShadowOnHighGround, out anchor);

    public override ProjectileSplatKind SplatKind => ProjectileSplatKind.SnowPea;
}

/// <summary>
/// PROJECTILE_PUFF / MOTION_PUFF (EN 1.0.0.1051 Projectile.cpp:132-136,266-272,1005-1008,1129-1130).
/// 40x40 collision rect, no left extension; dies at age>=75 before collision; no ground shadow;
/// draws the static 32x27 PuffShroom_puff1 centered on (X+16,Y+13.5), scale = linear(age 0..30, .3→1),
/// held at 1.0 for ages 30..74. Torchwood conversion is Pea/Snow-only (MOTION_STRAIGHT).
/// </summary>
public sealed class PuffProjectile : BattleProjectile
{
    public const float SpriteCenterX = 16f;
    public const float SpriteCenterY = 13.5f;
    public const int ScaleEndAge = 30;
    public const float ScaleStart = 0.3f;
    public const float ScaleEnd = 1.0f;
    public const int DeathAge = 75;

    public PuffProjectile(int id, ProjectileDefinition definition, float x, float y, int row, float velocityX,
        int damage, float shadowY, bool shadowOnHighGround, DamageRangeFlags rangeFlags)
        : base(id, definition, x, y, row, velocityX, damage, shadowY, shadowOnHighGround, rangeFlags)
    {
    }

    public override ProjectileMotionKind Motion => ProjectileMotionKind.Puff;
    public override bool HasGroundShadow => false;
    public override int CollisionLeftExtend => 0;
    public override bool CanConvertAtTorchwood => false;
    public override ProjectileSplatKind SplatKind => ProjectileSplatKind.Puff;

    /// <summary>PvzpAnimateCurveFloat(0,30,mProjectileAge,.3,1,CURVE_LINEAR) clamped outside [0,30].</summary>
    public static float ScaleForAge(int age)
    {
        var t = Math.Clamp(age, 0, ScaleEndAge) / (float)ScaleEndAge;
        return ScaleStart + (ScaleEnd - ScaleStart) * t;
    }

    public override bool ExpiredAfterMotion()
    {
        if (AgeTicks >= MaxAgeTicks)
            return true;
        return X > Definition.MaxX || X < -80f;
    }

    public override ProjectileDrawFrame ResolveDraw(float textureWidth, float textureHeight)
    {
        var scale = ScaleForAge(AgeTicks);
        var width = textureWidth * scale;
        var height = textureHeight * scale;
        return new ProjectileDrawFrame(X + SpriteCenterX - width * 0.5f, Y + SpriteCenterY - height * 0.5f,
            width, height);
    }
}

/// <summary>
/// r60 pure geometry of original Plant::FindTargetZombie for ranged weapons:
/// GetPlantAttackRect spans actor.X + offset .. + width (Puff 60/230, Fume 60/340, default 60/800,
/// height 80); zombie GetZombieRect is the ordinary 42-wide body [zX+36,zX+78]. The horizontal
/// GetRectOverlap must be &gt;= 0 (touch qualifies) for targeting, while DoRowAreaDamage uses
/// STRICT &gt; 0 (RowAreaDamageFilter). Highest weight -zombieRect.x = leftmost zombie wins.
/// </summary>
public static class RangedAttackTargetRules
{
    public const float DefaultAttackOffsetX = 60f;
    public const float DefaultAttackWidth = 800f;
    public const float DefaultAttackHeight = 80f;

    public static (float Left, float Right) AttackSpan(float actorX, float offsetX, float width) =>
        (actorX + offsetX, actorX + offsetX + width);

    public static float Overlap(float attackLeft, float attackRight, float zombieX)
    {
        var zombieLeft = zombieX + ExplosionGeometry.ZombieBodyLeft;
        var zombieRight = zombieLeft + ExplosionGeometry.ZombieBodyWidth;
        return MathF.Min(attackRight, zombieRight) - MathF.Max(attackLeft, zombieLeft);
    }

    public static bool Qualifies(float attackLeft, float attackRight, float zombieX) =>
        Overlap(attackLeft, attackRight, zombieX) >= 0f;
}
