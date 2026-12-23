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
    /// <summary>MOTION_THREEPEATER (Projectile.cpp:711-717): horizontal speed plus a vertical
    /// velocity that decays *0.97 per tick while the shadow tracks the same motion.</summary>
    Threepeater = 2,
}

/// <summary>
/// r61 original ProjectileType sprite/body family, independent of the physical motion.
/// PEA / SNOW_PEA → Pea (pea rect + ground shadow + pea/snow splat). PROJECTILE_PUFF → Spore
/// (plain 40x40 rect, no ground shadow, PuffSplat, static scaled puff1 cel + trail): the same
/// spore body is used by Puff-shroom/Sea-shroom with MOTION_PUFF and by Scaredy-shroom with
/// MOTION_STRAIGHT (Projectile.cpp:1005-1008,1129-1130; Plant.cpp:4510-4513,4740-4743).
/// </summary>
public enum ProjectileFamily
{
    Pea = 0,
    Spore = 1,
    /// <summary>r116 3-8 PROJECTILE_FIREBALL (FIRE_PEA): 30px wide collision rect, no static image, FirePea reanim.</summary>
    Fireball = 2,
    /// <summary>r144 PROJECTILE_SPIKE (Cactus): straight 40x40 rect extended 25px left (65 wide),
    /// IMAGE_PROJECTILECACTUS, default pea-shadows-style ground shadow, never torchwood-convertible,
    /// DoImpact has no SPIKE splat particle (Projectile.cpp 48, 849-909, 999-1001, 1189-1192).</summary>
    Spike = 3,
}

/// <summary>World-space top-left draw rectangle of one projectile cel.</summary>
public readonly record struct ProjectileDrawFrame(float X, float Y, float Width, float Height);

/// <summary>
/// One live battle projectile. r60 refactor: the pool no longer reuses one record + id string
/// switches for every bullet. Each original motion family is its own class sharing this base:
///   PeaProjectile      — MOTION_STRAIGHT, GetProjectileRect extends 15px left, ground shadow,
///                        Torchwood-convertible PEA family; ThreepeaterPeaProjectile is the
///                        MOTION_THREEPEATER pea subclass and is also convertible by mRow.
///   SnowPeaProjectile  — PeaProjectile with the chill payload (ChillTicks 1000 / x0.4 / cue).
///   SporeProjectile    — abstract PROJECTILE_PUFF body/draw policy: 40x40 rect (no left extend),
///                        no ground shadow, PuffSplat, age curve .3→1 over ticks 0..30, static
///                        puff1 centered at (X+16,Y+13.5), never converts at Torchwood.
///   PuffProjectile     — Spore + MOTION_PUFF (Puff-shroom/Sea-shroom): dies at age>=75 BEFORE
///                        collision, otherwise at board bounds.
///   StraightSporeProjectile — Spore + MOTION_STRAIGHT (Scaredy-shroom): no age-75 death; only
///                        expires at the original board bounds (WIDE_BOARD_WIDTH=800, X+40<0).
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
    public float Y { get; protected set; }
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
    /// <summary>Original Projectile::mHitTorchwoodGridX (initialized -1): the torchwood plant column
    /// that already converted this projectile; ConvertToFireball/ConvertToPea refuse a second
    /// conversion at the same column (Projectile.cpp 1201-1202, 1225-1226).</summary>
    public int HitTorchwoodGridX { get; set; } = -1;
    /// <summary>r116 3-8: true for PROJECTILE_FIREBALL (FIRE_PEA).</summary>
    public virtual bool IsFireball => false;
    /// <summary>GetProjectileRect right edge relative to X: 40 for every projectile body, 30 for FIREBALL.</summary>
    public virtual float CollisionRightExtend => ProjectileCollision.BodySize;

    public abstract ProjectileMotionKind Motion { get; }
    public abstract bool HasGroundShadow { get; }
    /// <summary>GetProjectileRect() left extension: 15 for PEA/SNOW_PEA/ZOMBIE_PEA, 0 for PUFF.</summary>
    public abstract int CollisionLeftExtend { get; }
    /// <summary>r143: source Plant::UpdateTorchwood converts any PEA/SNOW_PEA overlapping a
    /// same-row Torchwood attack rect, regardless of motion. MOTION_THREEPEATER must therefore
    /// return true here. PeaAboutToHitTorchwood (the separate zombie-collision skip) still
    /// requires Motion == Straight, checked by the LevelRuntime helper.</summary>
    public virtual bool CanConvertAtTorchwood => false;

    /// <summary>Projectile::DoImpact splat/particle profile selected by this projectile's class.</summary>
    public abstract ProjectileSplatKind SplatKind { get; }

    /// <summary>Projectile::Update: mProjectileAge++ then UpdateMotion adds mVelX.</summary>
    public virtual void AdvanceMotion()
    {
        if (Dead)
            return;
        AgeTicks++;
        X += VelocityX;
    }

    /// <summary>
    /// r116 3-3 CheckForCollision pre-check Projectile.cpp:301: a PEA/STAR whose shadow is more
    /// than 90 px below its flight position is not tested for a hit this tick. Straight peas
    /// stay at their muzzle height (shadow delta ~57), while a Threepeater off-row pea starts
    /// on another row and only becomes collidable once the delta is within 90 px.
    /// </summary>
    public virtual bool SuppressHitTest => false;

    /// <summary>
    /// Projectile::CheckForCollision pre-checks executed after the motion update and BEFORE
    /// FindCollisionTarget: PUFF dies at age>=75; every projectile dies out of board bounds.
    /// r118: the parameterless overload is the original 4:3 window (X&gt;800 || X+40&lt;0);
    /// LevelRuntime passes the real-view window it got from LevelScene's widescreen sync.
    /// </summary>
    public bool ExpiredAfterMotion() => ExpiredAfterMotion(ProjectileDespawnWindow.Legacy);

    public abstract bool ExpiredAfterMotion(in ProjectileDespawnWindow window);

    /// <summary>GetRectOverlap(GetProjectileRect(), GetZombieRect()) >= 0 against the ordinary body [zX+36,zX+78].</summary>
    public bool OverlapsZombieBody(float zombieX) => OverlapsZombieBody(zombieX, ZombieBodySpan.Default);

    /// <summary>Same collision test against the zombie's data body span (Football [zX+50,zX+107]).</summary>
    public bool OverlapsZombieBody(float zombieX, ZombieBodySpan body)
    {
        var left = X - CollisionLeftExtend;
        var right = X + CollisionRightExtend;
        return right >= zombieX + body.Left && left <= zombieX + body.Right;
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

    /// <summary>Converts this live instance in place (same Id / Age / position / shadow) to the
    /// projectile kind described by <paramref name="definition"/> at torchwood column
    /// <paramref name="hitTorchwoodGridX"/>: PEA -> FIRE_PEA (ConvertToFireball 1199-1221) or
    /// SNOW_PEA -> PEA (ConvertToPea 1223-1232).  The board order entry is replaced by the factory's
    /// concrete class; trail/chill fields follow the new definition.  No RNG is drawn here.</summary>
    public BattleProjectile ConvertTo(ProjectileDefinition definition, int hitTorchwoodGridX, float fireAnimRate = 0f)
    {
        ArgumentNullException.ThrowIfNull(definition);
        // r143: ConvertToFireball/ConvertToPea change only mProjectileType. An off-row
        // Threepeater pea keeps its own motion state (velY, decay, shadowY) after converting.
        var three = this as ThreepeaterPeaProjectile;
        var next = Create(Id, definition, X, Y, Row, VelocityX, definition.Damage, ShadowY, ShadowOnHighGround, RangeFlags,
            velocityY: three?.VelocityY ?? 0f, threepeaterMotion: three is not null,
            velocityYDecay: three?.VelocityYDecay ?? ThreepeaterPeaProjectile.SourceDecay);
        next.AgeTicks = AgeTicks;
        next.HitTorchwoodGridX = hitTorchwoodGridX;
        if (next is FirePeaProjectile fire)
            fire.FireAnimRate = fireAnimRate;
        return next;
    }

    /// <summary>
    /// Class factory: the projectile definition's Motion selects the motion family; a straight
    /// projectile with the Spore body becomes StraightSporeProjectile; a straight projectile
    /// carrying the chill payload becomes SnowPeaProjectile. All choices come from definition
    /// data (Motion / Family / ChillTicks); no caller switches on an id string.
    /// </summary>
    public static BattleProjectile Create(int id, ProjectileDefinition definition, float x, float y, int row,
        float velocityX, int damage, float shadowY, bool shadowOnHighGround, DamageRangeFlags rangeFlags,
        float velocityY = 0f, bool threepeaterMotion = false, float velocityYDecay = 0.97f)
    {
        ArgumentNullException.ThrowIfNull(definition);
        if (threepeaterMotion && velocityY != 0f)
        {
            // ConvertToFireball only changes mProjectileType; mMotionType/mVelY stay THREEPEATER.
            // A converted off-row pea is therefore the Fireball body carrying the same arc.
            if (definition.Family == ProjectileFamily.Fireball)
                return new ThreepeaterFirePeaProjectile(id, definition, x, y, row, velocityX, damage, shadowY,
                    shadowOnHighGround, rangeFlags, velocityY, velocityYDecay);
            return new ThreepeaterPeaProjectile(id, definition, x, y, row, velocityX, damage, shadowY,
                shadowOnHighGround, rangeFlags, velocityY, velocityYDecay);
        }
        if (definition.Family == ProjectileFamily.Fireball)
            return new FirePeaProjectile(id, definition, x, y, row, velocityX, damage, shadowY, shadowOnHighGround, rangeFlags);
        if (definition.Family == ProjectileFamily.Spike)
            return new SpikeProjectile(id, definition, x, y, row, velocityX, damage, shadowY, shadowOnHighGround, rangeFlags);
        if (definition.Motion == ProjectileMotionKind.Puff)
            return new PuffProjectile(id, definition, x, y, row, velocityX, damage, shadowY, shadowOnHighGround, rangeFlags);
        if (definition.Family == ProjectileFamily.Spore)
            return new StraightSporeProjectile(id, definition, x, y, row, velocityX, damage, shadowY, shadowOnHighGround, rangeFlags);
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

    public override bool ExpiredAfterMotion(in ProjectileDespawnWindow window) => ProjectileCollision.IsOutsideBoard(X, window);

    public override bool SuppressHitTest => ShadowY - Y > 90f;

    public override bool TryGroundShadowAnchor(TerrainKind terrain, out ProjectileShadowAnchor anchor) =>
        ProjectileShadow.TryAnchor(PeaShadowStyle, X, ShadowY, Row, terrain, ShadowOnHighGround, out anchor);

    public override ProjectileDrawFrame ResolveDraw(float textureWidth, float textureHeight) =>
        new(X, Y, textureWidth, textureHeight);
}

/// <summary>
/// r116 3-3 MOTION_THREEPEATER pea (Threepeater head1 rowBelow / head3 rowAbove).
/// Original source: Plant::Fire (Plant.cpp:4725-4738) sets mMotionType=MOTION_THREEPEATER with
/// mVelY=-3.0 for the row above, +3.0 for the row below, and moves the initial mShadowY by +80
/// (above) / -80 (below). Projectile::UpdateNormalMotion (Projectile.cpp:711-717):
///   mPosX += 3.33; mPosY += mVelY; mVelY *= 0.97; mShadowY += mVelY;
/// The projectile's mRow is the target row (Fire is called with theRow=rowAbove/rowBelow), so
/// collision uses that row; the shadow-delta gate (line 301) suppresses hits until the pea has
    /// descended/ascended within 90 px of its lane. Plant::UpdateTorchwood 1378-1403 matches only
    /// mRow + PEA/SNOW_PEA (no motion gate), so an off-row pea converts when a Torchwood is on its
    /// target row. PeaAboutToHitTorchwood (198-204) still requires MOTION_STRAIGHT and applies
    /// only to the straight middle pea. No z / mPosZ exists in this port: the original
/// FindCollisionTarget "PHASE_SNORKEL_WALKING_IN_POOL && mPosZ <= 45" skip is expressed by
/// the submerged reach gate on the zombie instead (see CombatEligibility).
/// </summary>
public sealed class ThreepeaterPeaProjectile : PeaProjectile
{
    public const float SourceDecay = 0.97f;
    private float _velocityY;
    private readonly float _velocityYDecay;

    public ThreepeaterPeaProjectile(int id, ProjectileDefinition definition, float x, float y, int row,
        float velocityX, int damage, float shadowY, bool shadowOnHighGround, DamageRangeFlags rangeFlags,
        float velocityY, float velocityYDecay = SourceDecay)
        : base(id, definition, x, y, row, velocityX, damage, shadowY, shadowOnHighGround, rangeFlags)
    {
        _velocityY = velocityY;
        _velocityYDecay = velocityYDecay;
    }

    public override ProjectileMotionKind Motion => ProjectileMotionKind.Threepeater;
    public float VelocityY => _velocityY;
    /// <summary>r143: UpdateTorchwood converts PEA/SNOW_PEA by mRow, no motion gate. The separate
    /// PeaAboutToHitTorchwood collision-skip still excludes this motion in LevelRuntime.</summary>
    public override bool CanConvertAtTorchwood => true;
    public float VelocityYDecay => _velocityYDecay;

    public override void AdvanceMotion()
    {
        if (Dead)
            return;
        AgeTicks++;
        // Projectile.cpp:713-716 order: posX, posY, decay velY, then shadowY by the new velY.
        X += VelocityX;
        Y += _velocityY;
        _velocityY *= _velocityYDecay;
        ShadowY += _velocityY;
    }
}

/// <summary>r143: PROJECTILE_FIREBALL converted from a MOTION_THREEPEATER off-row pea.
/// Source ConvertToFireball (Projectile.cpp 1199-1221) only changes mProjectileType; mMotionType
/// remains THREEPEATER, so mVelY decay and mShadowY continue exactly as the unconverted arc.
/// FirePeaProjectile owns the fireball collision rect, splash payload, visuals and RenderOrder;
/// this subclass restores the original Threepeater motion getter and AdvanceMotion.</summary>
public sealed class ThreepeaterFirePeaProjectile : FirePeaProjectile
{
    private float _velocityY;
    private readonly float _velocityYDecay;

    public ThreepeaterFirePeaProjectile(int id, ProjectileDefinition definition, float x, float y, int row,
        float velocityX, int damage, float shadowY, bool shadowOnHighGround, DamageRangeFlags rangeFlags,
        float velocityY, float velocityYDecay = ThreepeaterPeaProjectile.SourceDecay)
        : base(id, definition, x, y, row, velocityX, damage, shadowY, shadowOnHighGround, rangeFlags)
    {
        _velocityY = velocityY;
        _velocityYDecay = velocityYDecay;
    }

    public override ProjectileMotionKind Motion => ProjectileMotionKind.Threepeater;
    public float VelocityY => _velocityY;
    public float VelocityYDecay => _velocityYDecay;

    public override void AdvanceMotion()
    {
        if (Dead)
            return;
        // FirePeaProjectile: FireElapsedTicks++; BattleProjectile: AgeTicks++, X += VelocityX.
        base.AdvanceMotion();
        Y += _velocityY;
        _velocityY *= _velocityYDecay;
        ShadowY += _velocityY;
    }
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
/// r144 PROJECTILE_SPIKE (Cactus). Original evidence (PvZ-Portable Projectile.cpp):
///  - 48: damage 20; 718-721: MOTION_STRAIGHT adds 3.33 per tick; 274 board bounds X>800 / X+40<0;
///  - 999-1001: Draw image IMAGE_PROJECTILECACTUS (ProjectileCactus.png) at (mPosX,mPosY),
///    no rotation, scale 1;
///  - 1189-1192: GetProjectileRect Rect(mX-25, mY, 65, 40): left extend 25, right extend 40;
///  - 1075-1152: DrawShadow default offsets (0,0), scale (1,1), IMAGE_PEA_SHADOWS col (night=1);
///  - 301: the shadow-delta hit suppression applies only to PEA/STAR, not SPIKE;
///  - 198-204: only PEA/SNOW_PEA may hit Torchwood; 1199+ conversion is not available to SPIKE;
///  - 849-909: DoImpact has no case for SPIKE -> no splat particle; PlayImpactSound default still
///    plays FOLEY_SPLAT and the normal helmet-class sounds (819-822, 806-817);
///  - Plant.cpp 4680: mDamageRangeFlags = GetDamageRangeFlags(thePlantWeapon) per shot (1 or 2).
/// The runtime owns the generic hit/damage/audio path; this class only supplies the geometry,
/// splat kind, shadow style and Torchwood opt-out.
/// </summary>
public sealed class SpikeProjectile : PeaProjectile
{
    private static readonly ProjectileShadow.Style SpikeShadowStyle = new(0f, 1f, 1f);

    public SpikeProjectile(int id, ProjectileDefinition definition, float x, float y, int row, float velocityX,
        int damage, float shadowY, bool shadowOnHighGround, DamageRangeFlags rangeFlags)
        : base(id, definition, x, y, row, velocityX, damage, shadowY, shadowOnHighGround, rangeFlags)
    {
    }

    public override int CollisionLeftExtend => 25;
    public override bool CanConvertAtTorchwood => false;
    public override ProjectileSplatKind SplatKind => ProjectileSplatKind.None;
    /// <summary>Projectile.cpp 301 lists only PEA and STAR for the shadow-delta hit-test skip.</summary>
    public override bool SuppressHitTest => false;

    public override bool TryGroundShadowAnchor(TerrainKind terrain, out ProjectileShadowAnchor anchor) =>
        ProjectileShadow.TryAnchor(SpikeShadowStyle, X, ShadowY, Row, terrain, ShadowOnHighGround, out anchor);
}

/// <summary>
/// PROJECTILE_PUFF body/draw policy shared by every spore projectile (EN 1.0.0.1051
/// Projectile.cpp:132-136,888-891,1005-1008,1129-1130,1169-1196): plain 40x40 collision rect
/// (no pea left extension), no ground shadow, PuffSplat, static 32x27 PuffShroom_puff1 centered
/// on (X+16,Y+13.5), scale = linear(age 0..30, .3→1), held at 1.0 afterwards. Torchwood
/// conversion is PEA/SNOW_PEA only (PeaAboutToHitTorchwood, Projectile.cpp:198-204). The
/// concrete subclass owns the motion/lifetime: MOTION_PUFF vs MOTION_STRAIGHT.
/// </summary>
public abstract class SporeProjectile : BattleProjectile
{
    public const float SpriteCenterX = 16f;
    public const float SpriteCenterY = 13.5f;
    public const int ScaleEndAge = 30;
    public const float ScaleStart = 0.3f;
    public const float ScaleEnd = 1.0f;

    protected SporeProjectile(int id, ProjectileDefinition definition, float x, float y, int row, float velocityX,
        int damage, float shadowY, bool shadowOnHighGround, DamageRangeFlags rangeFlags)
        : base(id, definition, x, y, row, velocityX, damage, shadowY, shadowOnHighGround, rangeFlags)
    {
    }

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
/// PROJECTILE_PUFF + MOTION_PUFF (Projectile.cpp:266-272; Plant.cpp:4740-4743 only Puff-shroom /
/// Sea-shroom): dies at age>=75 in CheckForCollision BEFORE collision, otherwise at board
/// bounds. The short-range spore fired by Puff-shroom.
/// </summary>
public sealed class PuffProjectile : SporeProjectile
{
    public const int DeathAge = 75;

    public PuffProjectile(int id, ProjectileDefinition definition, float x, float y, int row, float velocityX,
        int damage, float shadowY, bool shadowOnHighGround, DamageRangeFlags rangeFlags)
        : base(id, definition, x, y, row, velocityX, damage, shadowY, shadowOnHighGround, rangeFlags)
    {
    }

    public override ProjectileMotionKind Motion => ProjectileMotionKind.Puff;

    public override bool ExpiredAfterMotion(in ProjectileDespawnWindow window)
    {
        if (AgeTicks >= MaxAgeTicks)
            return true;
        return ProjectileCollision.IsOutsideBoard(X, window);
    }
}

/// <summary>
/// PROJECTILE_PUFF + MOTION_STRAIGHT: Scaredy-shroom's shot. Plant::Fire creates the same
/// PROJECTILE_PUFF type for Puff/Scaredy/Sea (Plant.cpp:4510-4513) but only Puff/Sea assign
/// mMotionType=MOTION_PUFF (4740-4743); Scaredy keeps Projectile's default MOTION_STRAIGHT
/// (Projectile.cpp:78). It shares every spore body/visual rule above, has NO age-75 death
/// (266-272 is gated on MOTION_PUFF) and only expires at the board bounds in CheckForCollision
/// (Projectile.cpp:274: mPosX > WIDE_BOARD_WIDTH=800 || mPosX + 40 < 0): full-row travel.
/// </summary>
public sealed class StraightSporeProjectile : SporeProjectile
{
    public StraightSporeProjectile(int id, ProjectileDefinition definition, float x, float y, int row,
        float velocityX, int damage, float shadowY, bool shadowOnHighGround, DamageRangeFlags rangeFlags)
        : base(id, definition, x, y, row, velocityX, damage, shadowY, shadowOnHighGround, rangeFlags)
    {
    }

    public override ProjectileMotionKind Motion => ProjectileMotionKind.Straight;

    public override bool ExpiredAfterMotion(in ProjectileDespawnWindow window) => ProjectileCollision.IsOutsideBoard(X, window);
}

/// <summary>
/// r60 pure geometry of original Plant::FindTargetZombie for ranged weapons:
/// GetPlantAttackRect spans actor.X + offset .. + width (Puff 60/230, Fume 60/340, default 60/800,
/// height 80); zombie GetZombieRect is the data body (ZombieBodySpan: ordinary 42-wide
/// [zX+36,zX+78], Football 57-wide [zX+50,zX+107]). The horizontal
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

    public static float Overlap(float attackLeft, float attackRight, float zombieX) =>
        Overlap(attackLeft, attackRight, zombieX, ZombieBodySpan.Default);

    public static float Overlap(float attackLeft, float attackRight, float zombieX, ZombieBodySpan body)
    {
        var zombieLeft = zombieX + body.Left;
        var zombieRight = zombieLeft + body.Width;
        return MathF.Min(attackRight, zombieRight) - MathF.Max(attackLeft, zombieLeft);
    }

    public static bool Qualifies(float attackLeft, float attackRight, float zombieX) =>
        Qualifies(attackLeft, attackRight, zombieX, ZombieBodySpan.Default);

    public static bool Qualifies(float attackLeft, float attackRight, float zombieX, ZombieBodySpan body) =>
        Overlap(attackLeft, attackRight, zombieX, body) >= 0f;
}
