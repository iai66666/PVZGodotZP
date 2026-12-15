using System;

namespace PVZGodotZP.Actors;

/// <summary>
/// Extra damage-routing flags for the shared combat API. The two original armor-routing
/// bits keep the names and bit positions of Zombie::TakeDamage's DamageFlags; HelmetOnly
/// is the Wall-nut Bowling helmet-hit path (Zombie::TakeHelmDamage), which is deliberately
/// not the normal TakeDamage overflow path.
/// </summary>
[Flags]
public enum DamageFlags
{
    None = 0,
    /// <summary>Original DAMAGE_BYPASSES_SHIELD (bit 0): shield is skipped; helmet/body still take damage.</summary>
    BypassShield = 1 << 0,
    /// <summary>Original DAMAGE_HITS_SHIELD_AND_BODY (bit 1): shield absorbs, then the full damage still hits helmet/body.</summary>
    HitsShieldAndBody = 1 << 1,
    /// <summary>
    /// Non-original routing flag for the TakeHelmDamage path: subtract min(HelmetHealth, damage)
    /// from the helmet only. Overflow is discarded; shield, body health, limb thresholds and
    /// death are never touched. On a target without a helmet this is a no-op (0 absorbed).
    /// </summary>
    HelmetOnly = 1 << 6,
}

/// <summary>
/// Generic pixel-geometry area damage (original Board::KillAllZombiesInRadius): an inclusive
/// circle (CenterX, CenterY, RadiusPixels) tested against each living zombie's body rectangle,
/// restricted to rows |zombie.Row - Row| &lt;= RowSpan. Flags are forwarded to every hit; the
/// default kind is Explosion. The caller supplies source handle/flags/reporting as needed.
/// </summary>
public readonly record struct AreaDamageSpec(
    float CenterX,
    float CenterY,
    float RadiusPixels,
    int Row,
    int RowSpan,
    int Damage,
    DamageKind Kind = DamageKind.Explosion,
    DamageFlags Flags = DamageFlags.None);

public static class AreaDamageFilter
{
    /// <summary>Row and body-rectangle test shared by the bridge and pure tests.</summary>
    public static bool Hits(in AreaDamageSpec spec, float zombieX, float zombieY, int zombieRow) =>
        Math.Abs(zombieRow - spec.Row) <= Math.Max(0, spec.RowSpan) &&
        ExplosionGeometry.OverlapsZombieBody(spec.CenterX, spec.CenterY, spec.RadiusPixels, zombieX, zombieY);
}
