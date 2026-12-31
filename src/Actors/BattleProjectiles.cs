using System;
using System.Collections.Generic;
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
    /// <summary>W4 P_29: MOTION_BACKWARDS (Projectile.cpp 644-647 mPosX -= 3.33, GetDamageFlags 411-414 bypass shield).</summary>
    Backwards = 3,
    /// <summary>W4 P_30: MOTION_STAR (Projectile.cpp 673-683 own velX/velY, shadowY+=velY, row update when velY !=0).</summary>
    Star = 4,
    /// <summary>W5 P_33: MOTION_LOBBED (Projectile.cpp 511-640; Plant::Fire 4682-4723): mVelZ += accZ;
    /// mPosX += velX; mPosY += velY; mPosZ += velZ; collisions ignore rising/net-zero Z early.</summary>
    Lobbed = 5,
    /// <summary>R147 P44 CATTAIL PROJECTILE_HOMING_SPIKE: only the locked target handle is
    /// collided; steering adds unit-to-target * 0.001*age then normalizes total velocity to 2.</summary>
    Homing = 6,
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
    /// <summary>W4 P_30 PROJECTILE_STAR: IMAGE_PROJECTILE_STAR, rotated about the cel centre, STAR splat.</summary>
    Star = 4,
    /// <summary>W5 P_33 PROJECTILE_CABBAGE: IMAGE_REANIM_CABBAGEPULT_CABBAGE cel, rotated about its centre;
    /// 40x40 collision rect, bypass-shield lobbed damage (Projectile.cpp 42, 411-414, 1013-1015).</summary>
    Cabbage = 5,
    /// <summary>W5 M3 P_35 PROJECTILE_KERNEL: Cornpult_kernal.png, lobbed 20 damage, no splat.</summary>
    Kernel = 6,
    /// <summary>W5 M3 P_35 PROJECTILE_BUTTER: Cornpult_butter.png, lobbed 40 damage, ApplyButter400 + ButterSplat.</summary>
    Butter = 7,
    /// <summary>W5 M6 Z_23 PROJECTILE_BASKETBALL: Zombie_catapult_basketball.png, lobbed 75 damage, no special splat.</summary>
    Basketball = 8,
    /// <summary>W5 M9 P_40 MELON: IMAGE_REANIM_MELONPULT_MELON projectile, lobbed80 direct/splash26±1 rows, HITS_SHIELD_AND_BODY.</summary>
    Melon = 9,
    /// <summary>R148 P48 COBBIG: CobCannon_cob.png 162x78; lobbed-freefall teleport at Z&lt;-700,
    /// groundZ -40, burn explosion radius115 row±1 flags127.</summary>
    CobBig = 10,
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
        // R150: owning actor handle for source impact particles routed as actor events.
        // Host.SpawnProjectile fills from ActorProjectileRequest.OwnerActorId after Create.
        // Manual/test projectiles leave 0 (no event owner).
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
    public long OwnerHandle { get; set; }
    public ProjectileDefinition Definition { get; }
    public string ProjectileId { get; }
    public float X { get; set; }
    public float Y { get; protected set; }
    public int Row { get; protected set; }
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
    /// <summary>v1.1.0 G06: 1051 Projectile::Update 930-936 increments mProjectileAge in every
    /// scene and only then returns for non-SCENE_PLAYING (Award included). Port's normal
    /// AdvanceMotion/Tick also moves X and resolves collisions; this age-only step preserves
    /// the source's pre-gate increment while projectiles are frozen in Intro/Chooser/LawnLay/
    /// Ready/Award/SCENE_ZOMBIES_WON. No motion, render-order or collision work is added.</summary>
    public void AdvanceAgeOnly()
    {
        if (!Dead)
            AgeTicks++;
    }
    /// <summary>Original Projectile::mHitTorchwoodGridX (initialized -1): the torchwood plant column
    /// that already converted this projectile; ConvertToFireball/ConvertToPea refuse a second
    /// conversion at the same column (Projectile.cpp 1201-1202, 1225-1226).</summary>
    public int HitTorchwoodGridX { get; set; } = -1;
    /// <summary>v1.0.21 original Projectile::mLastPortalX (initialized -1).</summary>
    public int LastPortalX { get; set; } = -1;
    /// <summary>Challenge::UpdatePortal projectile branch: moves the straight projectile
    /// to the paired portal cell, row and Y delta (source mPosX/mPosY/mShadowY/mRow writes).</summary>
    public void PortalTeleport(float newX, float newY, float newShadowY, int newRow)
    {
        X = newX;
        Y = newY;
        ShadowY = newShadowY;
        Row = newRow;
    }
    /// <summary>r116 3-8: true for PROJECTILE_FIREBALL (FIRE_PEA).</summary>
    public virtual bool IsFireball => false;
    /// <summary>W4 P_30 PROJECTILE_STAR cel rotation around (X+width/2,Y+height/2); 0 for all other types.</summary>
    public virtual float DrawRotationRadians => 0f;
    /// <summary>R106 Projectile::Draw aScale (KERNEL .95 / BUTTER .8), applied about native cel centre.</summary>
    public virtual float DrawScale => 1f;
    /// <summary>Projectile::GetDamageFlags(theZombie) 403-426. Pea/snow 0; backwards or LEFT-moving
    /// star DAMAGE_BYPASSES_SHIELD; fireball splash DAMAGE_HITS_SHIELD_AND_BODY.</summary>
    public virtual DamageFlags DamageFlagsOnHit(bool fireResistant) => DamageFlags.None;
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

    /// <summary>Plant::UpdateTorchwood 1386-1400 selects the PROJECTILE_PEA body by projectile
    /// TYPE, never by mMotionType or the data id. BACK_PEA is a PeaProjectile with
    /// Motion=Backwards and is therefore included; SNOW_PEA has its own branch, FIREBALL/SPIKE
    /// are other types. Used by LevelRuntime.ApplyTorchwoodConversion and its unit regressions.</summary>
    public virtual bool IsTorchwoodPeaType => false;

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
    /// Projectile.cpp 339-351 CantHitHighGround: only PEA / SNOWPEA / STAR / PUFF / FIREBALL
    /// shots launched from a non-high-ground cell are refused against a high-ground zombie.
    /// MOTION_BACKWARDS and MOTION_HOMING are explicitly exempt from the type test. The launch
    /// cell is mOnHighGround, stored at ProjectileInitialize in ShadowOnHighGround; the source
    /// boards never build a GRIDSQUARE_HIGH_GROUND cell, so this is a defensive exact port.
    /// </summary>
    public bool CantHitHighGround()
    {
        if (Motion == ProjectileMotionKind.Backwards || Motion == ProjectileMotionKind.Homing)
            return false;
        return IsCantHitHighGroundType && !ShadowOnHighGround;
    }

    /// <summary>PROJECTILE_PEA / PROJECTILE_SNOWPEA / PROJECTILE_STAR / PROJECTILE_PUFF /
    /// PROJECTILE_FIREBALL are the five CantHitHighGround types (Spike is not one of them).</summary>
    public virtual bool IsCantHitHighGroundType => false;

    /// <summary>
    /// Projectile.cpp 353-390 CheckForHighGround shadow-delta arm. `mShadowY - mPosY &lt; T`
    /// calls DoImpact(nullptr) for PEA/SNOWPEA/FIREBALL/SPIKE/COBBIG (T=28), PUFF (T=0) and
    /// STAR (T=23). This is the original roof-slope block for normal-motion shots: mPosY keeps
    /// its launch height while UpdateMotion feeds the roof slope rise into mShadowY, so the
    /// delta shrinks as the shot travels uphill. float.NegativeInfinity = no such arm.
    /// </summary>
    public virtual float ShadowDeltaGroundImpactBelow => float.NegativeInfinity;

    public bool CheckForHighGroundShadowDelta() => ShadowY - Y < ShadowDeltaGroundImpactBelow;

    /// <summary>Projectile.cpp 382-389: CantHitHighGround() and the (mPosX+30, mRow) grid cell
    /// is GRIDSQUARE_HIGH_GROUND. (PixelToGridXKeepOnBoard truncates mPosX+30; the port's
    /// PixelToGridX has no y component just like the source.)</summary>
    public bool CheckForHighGroundCell(TerrainKind terrain)
    {
        if (!CantHitHighGround()) return false;
        var gridX = BoardGeometry.PixelToGridXKeepOnBoard((int)MathF.Truncate(X + 30f));
        return BoardGeometry.IsHighGround(terrain, gridX, Row);
    }

    /// <summary>Projectile::CheckForHighGround (Projectile.cpp 353-390), both arms in source order.</summary>
    public bool CheckForHighGround(TerrainKind terrain) =>
        CheckForHighGroundShadowDelta() || CheckForHighGroundCell(terrain);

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
        // Projectile::UpdateMotion 760-774: mShadowY += aSlopeHeightChange for every normal
        // motion, including types that draw no shadow (PUFF), because CheckForHighGround reads it.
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
    /// concrete class; chill fields follow the new definition. R89: ConvertToPea's AttachmentDie
    /// kills the old SnowPea trail immediately in World3R118 before this ConvertTo call (same Id),
    /// so no trail follows the converted PEA. No RNG is drawn here.</summary>
    public BattleProjectile ConvertTo(ProjectileDefinition definition, int hitTorchwoodGridX, float fireAnimRate = 0f)
    {
        ArgumentNullException.ThrowIfNull(definition);
        // r143: ConvertToFireball/ConvertToPea change only mProjectileType. An off-row
        // Threepeater pea keeps its own motion state (velY, decay, shadowY) after converting.
        var three = this as ThreepeaterPeaProjectile;
        BattleProjectile next;
        if (Motion == ProjectileMotionKind.Backwards && definition.Family == ProjectileFamily.Fireball)
            next = new BackwardsFirePeaProjectile(Id, definition, X, Y, Row, VelocityX, definition.Damage, ShadowY, ShadowOnHighGround, RangeFlags);
        else
            next = Create(Id, definition, X, Y, Row, VelocityX, definition.Damage, ShadowY, ShadowOnHighGround, RangeFlags,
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
        float velocityY = 0f, bool threepeaterMotion = false, float velocityYDecay = 0.97f,
        float rotationSpeed = 0f, TerrainKind terrain = TerrainKind.Day, int rows = 5,
        float lobbedVelocityZ = 0f, float lobbedAccelerationZ = 0f, float lobbedRotationStart = 0f,
        long targetHandle = 0, float cobTargetX = 0f, int cobTargetRow = 0)
    {
        ArgumentNullException.ThrowIfNull(definition);
        if (definition.Family == ProjectileFamily.CobBig)
            return new CobBigProjectile(id, definition, x, y, row, velocityX, damage, shadowY, shadowOnHighGround,
                rangeFlags, lobbedVelocityZ, lobbedRotationStart, cobTargetX, cobTargetRow, terrain, rows);
        if (definition.Motion == ProjectileMotionKind.Homing)
            return new HomingSpikeProjectile(id, definition, x, y, row, velocityX, damage, shadowY,
                shadowOnHighGround, rangeFlags, targetHandle, terrain, rows);
        if (definition.Motion == ProjectileMotionKind.Lobbed)
            return new LobbedProjectile(id, definition, x, y, row, velocityX, damage, shadowY, shadowOnHighGround,
                rangeFlags, velocityY, lobbedVelocityZ, lobbedAccelerationZ, rotationSpeed, lobbedRotationStart,
                terrain, rows);
        if (definition.Motion == ProjectileMotionKind.Backwards)
            return new BackwardsPeaProjectile(id, definition, x, y, row, velocityX, damage, shadowY, shadowOnHighGround, rangeFlags);
        if (definition.Motion == ProjectileMotionKind.Star)
            return new StarProjectile(id, definition, x, y, row, velocityX, velocityY, damage, shadowY, shadowOnHighGround, rangeFlags, rotationSpeed, terrain, rows);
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
    /// <summary>PROJECTILE_PEA (all motions: Straight, Backwards, Threepeater).</summary>
    public override bool IsTorchwoodPeaType => true;
    public override ProjectileSplatKind SplatKind => ProjectileSplatKind.Pea;
    public override DamageFlags DamageFlagsOnHit(bool fireResistant) =>
        Motion == ProjectileMotionKind.Backwards ? DamageFlags.BypassShield : DamageFlags.None;

    public override bool ExpiredAfterMotion(in ProjectileDespawnWindow window) => ProjectileCollision.IsOutsideBoard(X, window);

    public override bool SuppressHitTest => ShadowY - Y > 90f;
    public override bool IsCantHitHighGroundType => true;
    public override float ShadowDeltaGroundImpactBelow => 28f;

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
    public override bool IsTorchwoodPeaType => false; // PROJECTILE_SNOWPEA: ConvertToPea branch instead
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
public class SpikeProjectile : PeaProjectile
{
    private static readonly ProjectileShadow.Style SpikeShadowStyle = new(0f, 1f, 1f);

    public SpikeProjectile(int id, ProjectileDefinition definition, float x, float y, int row, float velocityX,
        int damage, float shadowY, bool shadowOnHighGround, DamageRangeFlags rangeFlags)
        : base(id, definition, x, y, row, velocityX, damage, shadowY, shadowOnHighGround, rangeFlags)
    {
    }

    public override int CollisionLeftExtend => 25;
    public override bool CanConvertAtTorchwood => false;
    public override bool IsTorchwoodPeaType => false; // PROJECTILE_SPIKE, not PEA
    public override ProjectileSplatKind SplatKind => ProjectileSplatKind.None;
    /// <summary>Projectile.cpp 301 lists only PEA and STAR for the shadow-delta hit-test skip.</summary>
    public override bool SuppressHitTest => false;
    /// <summary>PROJECTILE_SPIKE is not in CantHitHighGround's five-type list.</summary>
    public override bool IsCantHitHighGroundType => false;

    public override bool TryGroundShadowAnchor(TerrainKind terrain, out ProjectileShadowAnchor anchor) =>
        ProjectileShadow.TryAnchor(SpikeShadowStyle, X, ShadowY, Row, terrain, ShadowOnHighGround, out anchor);

    // v1.0.29 Extra Balance Adjustments (Cactus piercing): each straight Cactus spike
    // remembers the distinct zombie handles it already damaged. The runtime never calls
    // these methods when CactusPiercing is OFF; HomingSpikeProjectile inherits the storage
    // but is excluded by CactusPiercingRules.IsActive, so Cattail always keeps its own path.
    private readonly HashSet<long> _piercingHitHandles = new();
    public int PiercingHitCount => _piercingHitHandles.Count;
    public bool HasPiercingHit(long handle) => _piercingHitHandles.Contains(handle);
    public bool RecordPiercingHit(long handle) => _piercingHitHandles.Add(handle);
}

/// <summary>
/// R147 P44 CATTAIL PROJECTILE_HOMING_SPIKE (Projectile.cpp 648-672,280-292; Plant.cpp
/// 4752-4757,5186): same 65x40 SPIKE collision rect/image/damage20, range flags 11. Initial
/// velX=2,velY=0. Each tick when the locked target is still present and EffectedByDamage(11):
/// toTarget=normalize(targetCenter - pos); velocity += toTarget*(0.001*age); normalize to2;
/// rotation=-atan2(velY,velX). pos += velocity; shadowY += velY; row recomputed from pos.
/// Collision only with the locked handle (not any other zombie), with strict vertical
///   zombieRect.top &lt; Y &lt; zombieRect.top+115 and the usual inclusive horizontal overlap.
/// Target death/ineligibility freezes steering (keeps current velocity), never retargets in
/// the original/OFF path; with v1.0.29 ExtraBalanceOptions.CattailHomingRetarget ON the
/// runtime reuses CattailTargetingRules.Select and calls Retarget(handle,cx,cy), otherwise
/// the shot leaves the board bounds and Dies normally. No ground torchwood conversion.
/// </summary>
public sealed class HomingSpikeProjectile : SpikeProjectile
{
    private readonly TerrainKind _terrain;
    private readonly int _rows;

    public HomingSpikeProjectile(int id, ProjectileDefinition definition, float x, float y, int row,
        float velocityX, int damage, float shadowY, bool shadowOnHighGround, DamageRangeFlags rangeFlags,
        long targetHandle, TerrainKind terrain, int rows)
        : base(id, definition, x, y, row, velocityX, damage, shadowY, shadowOnHighGround, rangeFlags)
    {
        TargetHandle = targetHandle;
        _terrain = terrain;
        _rows = Math.Max(1, rows);
    }

    public long TargetHandle { get; private set; }
    public float VelocityY { get; private set; }
    public float RotationRadians { get; private set; }
    public bool HasTarget { get; private set; }
    public float TargetCenterX { get; private set; }
    public float TargetCenterY { get; private set; }
    public override ProjectileMotionKind Motion => ProjectileMotionKind.Homing;
    // R156: ProjectileCactus.png points RIGHT and Godot's DrawSetTransform positive angle is
    // clockwise in y-down screen space. The source stored value -atan2(vy,vx) therefore has the
    // opposite sign to the screen rotation: horizontal right=0, up=-PI/2, down=+PI/2. Negating
    // only at draw keeps RotationRadians source-exact and makes the spike point along its flight.
    public override float DrawRotationRadians => -RotationRadians;

    public void SetTargetCenter(float x, float y)
    {
        TargetCenterX = x;
        TargetCenterY = y;
        HasTarget = true;
    }

    public void ClearTarget() => HasTarget = false;

    /// <summary>
    /// v1.0.29 Cattail Homing retarget: replace the locked handle and centre while keeping
    /// the current velocity/age trajectory. Invalid-target path still uses ClearTarget()
    /// and preserves velocity; OFF never calls this method, so original freeze semantics stay.
    /// </summary>
    public void Retarget(long targetHandle, float targetCenterX, float targetCenterY)
    {
        TargetHandle = targetHandle;
        TargetCenterX = targetCenterX;
        TargetCenterY = targetCenterY;
        HasTarget = true;
    }

    public override void AdvanceMotion()
    {
        if (Dead)
            return;
        AgeTicks++;
        if (HasTarget)
        {
            var dx = TargetCenterX - X;
            var dy = TargetCenterY - Y;
            var distance = MathF.Sqrt(dx * dx + dy * dy);
            if (distance > 0f)
            {
                var pull = 0.001f * AgeTicks;
                VelocityX += dx / distance * pull;
                VelocityY += dy / distance * pull;
            }
            var speed = MathF.Sqrt(VelocityX * VelocityX + VelocityY * VelocityY);
            if (speed > 0f)
            {
                VelocityX = VelocityX / speed * 2f;
                VelocityY = VelocityY / speed * 2f;
            }
            RotationRadians = -MathF.Atan2(VelocityY, VelocityX);
        }
        X += VelocityX;
        Y += VelocityY;
        ShadowY += VelocityY;
        Row = BoardGeometry.PixelToGridYKeepOnBoard((int)MathF.Truncate(X), (int)MathF.Truncate(Y), _terrain, _rows);
    }

    /// <summary>R152 F-09: Projectile.cpp 280-292 target-only strict vertical containment plus
    /// inclusive horizontal rect overlap using live GetZombieRect top and BodyHeight (not115).</summary>
    public bool OverlapsLockedTarget(float zombieX, float zombieY, float altitude, float topOffset, ZombieBodySpan body,
        float bodyHeight = 115f)
    {
        var top = zombieY - altitude + topOffset;
        return Y > top && Y < top + bodyHeight && OverlapsZombieBody(zombieX, body);
    }
}

/// <summary>
/// R148 P48 COBBIG (Projectile.cpp 513-522,533-535,562-565,588-593,625-635,857-864,
/// Plant.cpp 4648-4652,4758-4768). A dedicated trajectory: initial Z=0, velX=.001, velZ=-8,
/// accZ=0, rotation=+PI/2. While Z&lt;-700 it performs the source teleport once: velZ=8,
/// mRow=targetRow, X=targetX, Y=GridToPixelY(X,targetRow), ShadowY=Y+67, rotation=-PI/2.
/// When Z&gt;groundZ(-40) it impacts at (X+80,Y+40) via the runtime's burn-radius explosion.
/// Not a normal lob: it does not use zombie direct collision ticks or hitGround80.
/// </summary>
public sealed class CobBigProjectile : BattleProjectile
{
    private readonly TerrainKind _terrain;
    private readonly int _rows;
    public CobBigProjectile(int id, ProjectileDefinition definition, float x, float y, int row,
        float velocityX, int damage, float shadowY, bool shadowOnHighGround, DamageRangeFlags rangeFlags,
        float velocityZ, float rotationStart, float targetX, int targetRow,
        TerrainKind terrain, int rows)
        : base(id, definition, x, y, row, velocityX, damage, shadowY, shadowOnHighGround, rangeFlags)
    {
        VelocityZ = velocityZ;
        Rotation = rotationStart;
        TargetX = targetX;
        TargetRow = targetRow;
        _terrain = terrain;
        _rows = Math.Max(1, rows);
    }
    public float Z { get; private set; }
    public float VelocityZ { get; private set; }
    public float Rotation { get; private set; }
    public float TargetX { get; }
    public int TargetRow { get; }
    public bool Teleported { get; private set; }
    public override ProjectileMotionKind Motion => ProjectileMotionKind.Lobbed;
    public override bool HasGroundShadow => true;
    public override int CollisionLeftExtend => 0;
    public override bool CanConvertAtTorchwood => false;
    public override bool IsTorchwoodPeaType => false;
    public override ProjectileSplatKind SplatKind => ProjectileSplatKind.None;
    /// <summary>v1.1.3 V113-04: 1051 draws COBBIG with TodScaleRotateTransformMatrix
    /// (Projectile.cpp 1058-1062; m10=-sin, m01=+sin in TodCommon.cpp 661-672), whose positive
    /// angle is counter-clockwise in the y-down board; Godot DrawSetTransform positive rotation
    /// is clockwise. Passing Rotation directly therefore showed the projectile 180 degrees
    /// opposite at both ends (launch source +PI/2, teleport source -PI/2, Projectile.cpp
    /// 103-108 / 499-507). Negating maps launch to Godot -PI/2 (tip up) and the landing to
    /// Godot +PI/2 (tip down), exactly the source pose.</summary>
    public override float DrawRotationRadians => CobCannonRules.DrawRotationFromSource(Rotation);
    public override float DrawScale => Definition.DrawScale;
    /// <summary>PROJECTILE_COBBIG is in CheckForHighGround's T=28 type list (Projectile.cpp
    /// 357-361). CobBig uses the dedicated UpdateLobMotion route which never calls
    /// CheckForHighGround, so the runtime does not consult this value.</summary>
    public override float ShadowDeltaGroundImpactBelow => 28f;
    public override void AdvanceMotion() { } // Cob uses AdvanceCobMotion only
    public void AdvanceCobMotion()
    {
        if (Dead) return;
        AgeTicks++;
        if (AgeTicks == 1) Rotation = Definition.LobbedRotationStart;
        // R151 M5/minor: source next update checks the PREVIOUS Z<-700 first, teleports X to
        // TargetX (then VelocityX adds +0.001), sets VelocityZ=8 and only then adds Z+=8.
        // Tick88 ends at Z=-704 unteleported; Teleported on tick89 at Z=-696, X=TargetX+.001.
        if (Z < -700f)
        {
            VelocityZ = 8f;
            Row = TargetRow;
            X = TargetX;
            Y = BoardGeometry.GridToPixelY((int)MathF.Truncate(X), TargetRow, _terrain);
            ShadowY = Y + 67f;
            Rotation = -MathF.PI / 2f;
            Teleported = true;
        }
        X += VelocityX;
        Z += VelocityZ;
    }
    public override bool ExpiredAfterMotion(in ProjectileDespawnWindow window) => false;
    public override bool TryGroundShadowAnchor(TerrainKind terrain, out ProjectileShadowAnchor anchor)
    {
        var height = Math.Clamp(-Z, 0f, 200f);
        var scale = Definition.LobbedShadowScale * (200f / (height + 200f));
        // R151 D1: DrawShadow COBBIG branch aScale=1, aStretch=3, aOffsetX+=57, aOffsetY+=0.
        return ProjectileShadow.TryAnchor(new ProjectileShadow.Style(Definition.LobbedShadowOffsetX,
            scale * Definition.LobbedShadowStretch, scale), X, ShadowY + Definition.LobbedShadowOffsetY, Row, terrain,
            ShadowOnHighGround, out anchor);
    }
    public override ProjectileDrawFrame ResolveDraw(float textureWidth, float textureHeight) =>
        new(X, Y + Z, textureWidth, textureHeight);
}

/// <summary>W4 P_29: PROJECTILE_PEA with MOTION_BACKWARDS (Plant.cpp 4744-4747;
/// Projectile.cpp 644-647 mPosX -= 3.33; GetDamageFlags 411-414 DAMAGE_BYPASSES_SHIELD).
/// PeaAboutToHitTorchwood (198-204) requires MOTION_STRAIGHT so the skip is not applied,
/// but Plant::UpdateTorchwood (1378-1403) converts by mProjectileType+row only (this
/// subclass keeps Motion Backwards through ConvertTo).</summary>
public sealed class BackwardsPeaProjectile : PeaProjectile
{
    public BackwardsPeaProjectile(int id, ProjectileDefinition definition, float x, float y, int row,
        float velocityX, int damage, float shadowY, bool shadowOnHighGround, DamageRangeFlags rangeFlags)
        : base(id, definition, x, y, row, velocityX, damage, shadowY, shadowOnHighGround, rangeFlags)
    {
    }

    public override ProjectileMotionKind Motion => ProjectileMotionKind.Backwards;
    public override DamageFlags DamageFlagsOnHit(bool fireResistant) => DamageFlags.BypassShield;
}

/// <summary>r150: BACK_PEA converted by a Torchwood. Source ConvertToFireball only changes
/// mProjectileType; mMotionType stays MOTION_BACKWARDS (mPosX -= 3.33). GetDamageFlags:
/// splash -> HITS_SHIELD_AND_BODY; fire-resistant target falls through to BACKWARDS ->
/// DAMAGE_BYPASSES_SHIELD.</summary>
public sealed class BackwardsFirePeaProjectile : FirePeaProjectile
{
    public BackwardsFirePeaProjectile(int id, ProjectileDefinition definition, float x, float y, int row,
        float velocityX, int damage, float shadowY, bool shadowOnHighGround, DamageRangeFlags rangeFlags)
        : base(id, definition, x, y, row, velocityX, damage, shadowY, shadowOnHighGround, rangeFlags)
    {
    }

    public override ProjectileMotionKind Motion => ProjectileMotionKind.Backwards;
    public override DamageFlags DamageFlagsOnHit(bool fireResistant) =>
        fireResistant ? DamageFlags.BypassShield : DamageFlags.HitsShieldAndBody;
}

/// <summary>
/// W4 P_30 PROJECTILE_STAR. Projectile.cpp:
///  - 47: damage 20; ProjectileInitialize 142-149 star: mShadowY += 15,
///    mRotationSpeed = RandRangeFloat(.05,.1) signed by Rand(2)==0 (the component supplies
///    the already-rolled rotationSpeed); mWidth/mHeight 40;
///  - Update 971: mRotation += mRotationSpeed every tick; Draw 1002-1004/1057-1063 rotates
///    the full IMAGE_PROJECTILE_STAR cel about (mPosX + w/2, mPosY + h/2);
///  - UpdateNormalMotion 673-683: mPosY += mVelY; mPosX += mVelX; mShadowY += mVelY; when
///    mVelY != 0 mRow = PixelToGridYKeepOnBoard(mPosX, mPosY);
///  - GetDamageFlags 415-418: mMotionType == STAR && mVelX < 0 -> DAMAGE_BYPASSES_SHIELD;
///  - CheckForCollision 295-304: Y > 600 or Y < 40 -> Die; shadowY - Y > 90 skips hit;
///  - GetProjectileRect 1193-1196: default (mX, mY, 40, 40), no left extend;
///  - DrawShadow 1115-1117: aOffsetX += 7, scale 1, IMAGE_PEA_SHADOWS;
///  - torchwood: only PEA/SNOW_PEA convert (198-204 / 1378-1403).
/// </summary>
public sealed class StarProjectile : BattleProjectile
{
    private static readonly ProjectileShadow.Style StarShadowStyle = new(7f, 1f, 1f);
    private readonly TerrainKind _terrain;
    private readonly int _rows;

    public StarProjectile(int id, ProjectileDefinition definition, float x, float y, int row,
        float velocityX, float velocityY, int damage, float shadowY, bool shadowOnHighGround,
        DamageRangeFlags rangeFlags, float rotationSpeed, TerrainKind terrain, int rows)
        : base(id, definition, x, y, row, velocityX, damage, shadowY, shadowOnHighGround, rangeFlags)
    {
        VelocityY = velocityY;
        RotationSpeed = rotationSpeed;
        _terrain = terrain;
        _rows = Math.Max(1, rows);
    }

    public float VelocityY { get; private set; }
    public float RotationSpeed { get; }
    public float RotationRadians { get; private set; }
    public override ProjectileMotionKind Motion => ProjectileMotionKind.Star;
    public override bool HasGroundShadow => true;
    public override int CollisionLeftExtend => 0;
    public override bool CanConvertAtTorchwood => false;
    public override ProjectileSplatKind SplatKind => ProjectileSplatKind.Star;
    public override bool SuppressHitTest => ShadowY - Y > 90f;
    public override bool IsCantHitHighGroundType => true;
    public override float ShadowDeltaGroundImpactBelow => 23f;
    public override float DrawRotationRadians => RotationRadians;
    public override DamageFlags DamageFlagsOnHit(bool fireResistant) =>
        VelocityX < 0f ? DamageFlags.BypassShield : DamageFlags.None;

    public override void AdvanceMotion()
    {
        if (Dead) return;
        AgeTicks++;
        RotationRadians += RotationSpeed;
        X += VelocityX;
        Y += VelocityY;
        ShadowY += VelocityY;
        if (VelocityY != 0f)
            Row = BoardGeometry.PixelToGridYKeepOnBoard((int)MathF.Truncate(X), (int)MathF.Truncate(Y), _terrain, _rows);
    }

    public override bool ExpiredAfterMotion(in ProjectileDespawnWindow window)
    {
        if (ProjectileCollision.IsOutsideBoard(X, window))
            return true;
        // EN 1.0.0.1051 Projectile.cpp:273-278 (binary-corrected at 0x46cf88 loading 40.0f):
        // PROJECTILE_STAR dies when mPosY > 600 or mPosY < 40. CheckForCollision runs this
        // before FindCollisionTarget, so an upward star at Y < 40 never reaches later hit tests.
        return Y > 600f || Y < 40f;
    }

    public override bool TryGroundShadowAnchor(TerrainKind terrain, out ProjectileShadowAnchor anchor) =>
        ProjectileShadow.TryAnchor(StarShadowStyle, X, ShadowY, Row, terrain, ShadowOnHighGround, out anchor);

    public override ProjectileDrawFrame ResolveDraw(float textureWidth, float textureHeight) =>
        new(X, Y, textureWidth, textureHeight);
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
    public override bool IsCantHitHighGroundType => true;
    public override float ShadowDeltaGroundImpactBelow => 0f;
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
/// W5 P_33 CABBAGE-PULT / MOTION_LOBBED. Source: Projectile.cpp 511-640 UpdateLobMotion,
/// 741-777 UpdateMotion, 1075-1152 DrawShadow, 1172-1197 GetProjectileRect, 403-426 GetDamageFlags.
/// mPosY is the flight origin; mPosZ is the height above it. The collision rect uses the
/// integer truncated (mX, mY + mPosZ). The ground-hit height, minimum collision Z, gravity,
/// rotation range and shadow scale are ProjectileDefinition data (CABBAGE entry).
/// </summary>
public sealed class LobbedProjectile : BattleProjectile
{
    public LobbedProjectile(int id, ProjectileDefinition definition, float x, float y, int row,
        float velocityX, int damage, float shadowY, bool shadowOnHighGround, DamageRangeFlags rangeFlags,
        float velocityY, float velocityZ, float accelerationZ, float rotationSpeed, float rotationStart,
        TerrainKind terrain, int rows)
        : base(id, definition, x, y, row, velocityX, damage, shadowY, shadowOnHighGround, rangeFlags)
    {
        VelocityY = velocityY;
        VelocityZ = velocityZ;
        AccelerationZ = accelerationZ;
        RotationSpeed = rotationSpeed;
        Rotation = rotationStart;
        Terrain = terrain;
        Rows = rows;
    }

    public float Z { get; private set; }
    /// <summary>R83 REVIEW19-MECH-02 / Projectile.cpp 533-575, 588-593: mPosZ at the instant
    /// UpdateLobMotion checks the age&gt;20 gate and hitGround, BEFORE UpdateMotion's roof slope
    /// hand-off (mPosY += slope; mPosZ -= slope). CollisionAllowedThisTick and HitGround read
    /// this value; Z remains the final post-slope render/flight height.</summary>
    public float PreSlopeZ { get; private set; }
    public float VelocityY { get; private set; }
    public float VelocityZ { get; private set; }
    public float AccelerationZ { get; }
    public float Rotation { get; private set; }
    public float RotationSpeed { get; }
    public TerrainKind Terrain { get; }
    public int Rows { get; }
    public override ProjectileMotionKind Motion => ProjectileMotionKind.Lobbed;
    public override bool HasGroundShadow => true;
    public override int CollisionLeftExtend => 0;
    public override ProjectileSplatKind SplatKind => Definition.Family switch
    {
        ProjectileFamily.Kernel => ProjectileSplatKind.None,
        ProjectileFamily.Butter => ProjectileSplatKind.Butter,
        ProjectileFamily.Melon => ProjectileSplatKind.None,
        _ => ProjectileSplatKind.Cabbage,
    };
    public override float DrawRotationRadians => Rotation;
    public override float DrawScale => Definition.DrawScale;
    /// <summary>Projectile::DoImpact 844-845: splat origin uses the previous (last) position.</summary>
    public float LastX { get; private set; }
    public float LastWorldY { get; private set; }
    public override bool ExpiredAfterMotion(in ProjectileDespawnWindow window) => false;
    public override DamageFlags DamageFlagsOnHit(bool fireResistant) =>
        Definition.Family == ProjectileFamily.Melon ? DamageFlags.HitsShieldAndBody : DamageFlags.BypassShield;
    public int CollisionX => (int)X;
    public int CollisionY => (int)(Y + Z);

    /// <summary>Projectile::UpdateLobMotion 524-531 + UpdateMotion 749-774 slope hand-off.</summary>
    public void AdvanceLobMotion()
    {
        if (Dead)
            return;
        AgeTicks++;
        LastX = X;
        LastWorldY = Y + Z;
        var oldRow = Row;
        var oldY = BoardGeometry.GetPosYBasedOnRow(X, oldRow, Terrain);
        VelocityZ += AccelerationZ;
        X += VelocityX;
        Y += VelocityY;
        Z += VelocityZ;
        Rotation += RotationSpeed;
        // R83 REVIEW19-MECH-02: source UpdateLobMotion evaluates the age/rising/min-Z gate
        // (Projectile.cpp 533-575) and hitGround (588-593) using this pre-slope mPosZ. Only
        // after it returns does UpdateMotion apply the roof slope hand-off (749-776).
        PreSlopeZ = Z;
        var slope = BoardGeometry.GetPosYBasedOnRow(X, oldRow, Terrain) - oldY;
        Y += slope;
        Z -= slope;
        ShadowY += slope;
    }

    /// <summary>UpdateLobMotion 533-575: BASKETBALL never collides while rising (533-537);
    /// after age 20 a rising shot is still ignored, and the descending shot must have
    /// mPosZ &gt; its type minimum (BASKETBALL 60, KBASKETBALL pool +40, others data).</summary>
    public bool CollisionAllowedThisTick
    {
        get
        {
            var rising = VelocityZ < 0f;
            if (rising && Definition.Family is ProjectileFamily.Basketball or ProjectileFamily.CobBig)
                return false;
            if (AgeTicks > 20 && (rising || PreSlopeZ <= Definition.LobbedMinCollisionZ))
                return false;
            return true;
        }
    }

    /// <summary>UpdateLobMotion 588-593: hitGround once mPosZ is strictly above 80.</summary>
    public bool HitGround => PreSlopeZ > Definition.LobbedGroundZ;

    /// <summary>GetProjectileRect (mX,mY,40,40) against Zombie::GetZombieRect (body span, mY-mAltitude, 115).</summary>
    public bool OverlapsZombieLob(int zombieRow, float zombieX, float zombieY, float zombieAltitude,
        float bodyLeft, float bodyWidth, float bodyTopOffset = 0f)
    {
        // R162 B09: Projectile::FindCollisionTarget (Projectile.cpp 251-252) calls GetRectOverlap,
        // which is HORIZONTAL ONLY (Board.cpp 9019-9023: min(right)-max(left)); there is no Y band
        // in the source. The row gate is owned by the caller (LevelRuntime) because
        // Projectile.cpp:239 also accepts ZOMBIE_BOSS from any projectile row. This method must
        // not re-apply `zombieRow != Row`: that defeated the BOSS exemption for lobbed shots.
        // The old Y-band also rejected a cross-row boss whose port Y follows its spawn row while
        // the source rect is absolute Rect(700,80,90,430).
        _ = zombieRow; _ = zombieY; _ = zombieAltitude; _ = bodyTopOffset;
        var left = (float)CollisionX;
        var zLeft = zombieX + bodyLeft;
        var zRight = zLeft + bodyWidth;
        return left + 40f >= zLeft && left <= zRight;
    }

    public override void AfterSurvivingTick(TerrainKind terrain)
    {
        // Slope hand-off already ran inside AdvanceLobMotion (one pass per tick).
    }

    public override bool TryGroundShadowAnchor(TerrainKind terrain, out ProjectileShadowAnchor anchor)
    {
        var height = Math.Clamp(-Z, 0f, 200f);
        var scale = Definition.LobbedShadowScale * (200f / (height + 200f));
        return ProjectileShadow.TryAnchor(new ProjectileShadow.Style(Definition.LobbedShadowOffsetX,
            scale, scale), X, ShadowY + Definition.LobbedShadowOffsetY, Row, terrain,
            ShadowOnHighGround, out anchor);
    }

    public override ProjectileDrawFrame ResolveDraw(float textureWidth, float textureHeight) =>
        new(X, Y + Z, textureWidth, textureHeight);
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
