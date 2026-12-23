using System;
using PVZGodotZP.Core;

namespace PVZGodotZP.Actors;

/// <summary>
/// r116 3-8 PROJECTILE_FIREBALL (FIRE_PEA). Projectile.cpp: gProjectileDefinition mDamage 40 (line 46).
/// A straight pea-family projectile after ConvertToFireball(plantCol):
///   GetProjectileRect 1185-1188: (mX, mY, mWidth-10=30, mHeight=40) - the 15px left extension
///     disappears and the right edge is X+30 instead of X+40.
///   Draw 996-998: no static image; the looping REANIM_FIRE_PEA attachment at (mPos-25,-25)
///     with mLoopType=LOOP and mAnimRate=RandRangeFloat(50,80) is the whole visual.
///   DrawShadow 1138-1140: PEA_SHADOWS cel at mScale 1.4, no offset change.
///   CheckForCollision 301: the shadow-delta>90 suppress list is PEA|STAR only -> never suppressed.
///   PeaAboutToHitTorchwood 198-204 / UpdateTorchwood 1386-1400: only PEA/SNOW_PEA convert ->
///     a fireball can never convert again.
///   DoImpact 825-940: RemoveColdEffects(direct target), DoSplashDamage (same row, rectangle
///     X..X+100, direct 40, splash 13, max splash 40, HITS_SHIELD_AND_BODY), FOLEY_IGNITE and the
///     small REANIM_JALAPENO_FIRE impact; no pea splat particle.
/// Values come from the FIRE_PEA ProjectileDefinition in actors.json.
/// </summary>
public class FirePeaProjectile : PeaProjectile
{
    public FirePeaProjectile(int id, ProjectileDefinition definition, float x, float y, int row,
        float velocityX, int damage, float shadowY, bool shadowOnHighGround, DamageRangeFlags rangeFlags)
        : base(id, definition, x, y, row, velocityX, damage, shadowY, shadowOnHighGround, rangeFlags)
    {
    }

    public override bool IsFireball => true;
    public override bool CanConvertAtTorchwood => false;
    public override bool IsTorchwoodPeaType => false; // PROJECTILE_FIREBALL
    public override int CollisionLeftExtend => 0;
    /// <summary>GetProjectileRect right edge = mX + mWidth-10 = X+30.</summary>
    public override float CollisionRightExtend => ProjectileCollision.BodySize - 10f;
    public override ProjectileSplatKind SplatKind => ProjectileSplatKind.None;
    public override bool SuppressHitTest => false;
    public override DamageFlags DamageFlagsOnHit(bool fireResistant) => DamageFlagsFor(fireResistant);

    /// <summary>Projectile::GetDamageFlags 403-426: IsSplashDamage(FIREBALL) always sets
    /// DAMAGE_HITS_SHIELD_AND_BODY(2); no FREEZE bit for a fireball.</summary>
    public static DamageFlags FireballDamageFlags => DamageFlags.HitsShieldAndBody;
    /// <summary>Projectile.cpp 392-401/407-410: a fire-resistant target turns fireball
    /// splash off (IsSplashDamage false), so GetDamageFlags returns 0 instead of bit 1.</summary>
    public static bool IsSplashDamageFor(bool fireResistant) => !fireResistant;
    public static DamageFlags DamageFlagsFor(bool fireResistant) =>
        IsSplashDamageFor(fireResistant) ? FireballDamageFlags : DamageFlags.None;

    /// <summary>Projectile::DoSplashDamage 477-490 integer arithmetic: aSplashDamage=13,
    /// aSplashDamageAmount=13*others; if &gt; max (40 for fireball):
    /// aSplashDamage = originalDamage * maxSplash / (amount * 3), at least 1.</summary>
    public static int ComputeSplashDamage(int originalDamage, int baseSplashDamage, int maxSplashDamage, int others)
    {
        var splash = baseSplashDamage > 0 ? baseSplashDamage : originalDamage / 3;
        var max = maxSplashDamage > 0 ? maxSplashDamage : originalDamage;
        if (splash * others > max)
        {
            splash = originalDamage * max / (splash * others * 3);
            if (splash < 1) splash = 1;
        }
        return splash;
    }

    /// <summary>REANIM_FIRE_PEA mAnimRate rolled by ConvertToFireball: RandRangeFloat(50,80).</summary>
    public float FireAnimRate { get; set; }
    /// <summary>Projectile.cpp 1208-1215: normal fireball reanim offset X = definition -25;
    /// MOTION_BACKWARDS adds +80 (to +55) and calls OverrideScale(-1,1).</summary>
    public float ReanimOffsetX => Definition.FireReanimOffsetX +
        (Motion == ProjectileMotionKind.Backwards ? 80f : 0f);
    public bool ReanimMirroredX => Motion == ProjectileMotionKind.Backwards;
    /// <summary>100 Hz ticks elapsed since the conversion tick (0 on the conversion tick).</summary>
    public int FireElapsedTicks { get; set; }

    public override void AdvanceMotion()
    {
        if (Dead)
            return;
        FireElapsedTicks++;
        base.AdvanceMotion();
    }

    public override bool TryGroundShadowAnchor(TerrainKind terrain, out ProjectileShadowAnchor anchor)
    {
        // DrawShadow 1138-1140: FIREBALL aScale=1.4 with the ordinary PEA_SHADOWS cel offsets.
        return ProjectileShadow.TryAnchor(FireShadowStyle, X, ShadowY, Row, terrain, ShadowOnHighGround, out anchor);
    }

    private static readonly ProjectileShadow.Style FireShadowStyle = new(0f, 1.4f, 1.4f);

    /// <summary>Draw replacement for the texture layer: the FirePea reanim itself is the visual.</summary>
    public override ProjectileDrawFrame ResolveDraw(float textureWidth, float textureHeight) =>
        new(X + ReanimOffsetX, Y + Definition.FireReanimOffsetY, textureWidth, textureHeight);
}
