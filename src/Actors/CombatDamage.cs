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
    /// Original DAMAGE_DOESNT_CAUSE_FLASH (bit 3, value 8). TakeShieldDamage / TakeHelmDamage /
    /// TakeBodyDamage skip the just-got-shot flash, and TakeShieldDamage also skips its shield
    /// recoil and FOLEY_SHIELD_HIT (local 0x530bc0 checks (flags &amp; 8) == 0 before both).
    /// </summary>
    DoesntCauseFlash = 1 << 3,
    /// <summary>
    /// Original DAMAGE_DOESNT_LEAVE_BODY (bit 4, value 16): used by the 0x12 burn/explosion
    /// TakeDamage call. A lethal hit removes the zombie without the normal death clip and
    /// DropHead/DropArm skip their limb particles. (Boss/Gargantuar keep their death clip.)
    /// </summary>
    DoesntLeaveBody = 1 << 4,
    /// <summary>
    /// Non-original routing flag for the TakeHelmDamage path: subtract min(HelmetHealth, damage)
    /// from the helmet only. Overflow is discarded; shield, body health, limb thresholds and
    /// death are never touched. On a target without a helmet this is a no-op (0 absorbed).
    /// </summary>
    HelmetOnly = 1 << 6,
    /// <summary>
    /// Non-original routing flag for the shared combat API: route the hit through
    /// Zombie::ApplyBurn (local 1.0.0.1051 FUN_00532b70) instead of plain damage subtraction.
    /// Board::KillAllZombiesInRadius(..., burn=true) at 0x41d8a0 (CherryBomb 0x4666a0 seed2,
    /// Jalapeno, Explode-o-nut) takes this path. ApplyBurn looks only at BODY health:
    /// body &lt; BurnDefinition.Threshold (default 1800) -&gt; charred death (armor ignored),
    /// otherwise it runs the original TakeDamage(1800, 0x12) without charred death.
    /// </summary>
    Burn = 1 << 7,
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

/// <summary>
/// Generic horizontal row-area attack (original Plant::DoRowAreaDamage + Fume-shroom's
/// attack rectangle mX+60..mX+400). Hits every living zombie in the same row whose body
/// rectangle [X+36, X+78] has STRICTLY positive overlap with [AttackLeft, AttackRight].
/// DamageFlags are forwarded unchanged, so 0b10 (HitsShieldAndBody) damages the shield
/// and the body/helmet with the same hit (Fume-shroom).
/// </summary>
public readonly record struct RowAreaDamageSpec(
    long SourceHandle,
    int Row,
    float AttackLeft,
    float AttackRight,
    int Damage,
    DamageFlags Flags = DamageFlags.HitsShieldAndBody,
    DamageKind Kind = DamageKind.Normal);

public static class RowAreaDamageFilter
{
    /// <summary>Same-row strict horizontal overlap against the ordinary zombie body rect.</summary>
    public static bool Hits(in RowAreaDamageSpec spec, float zombieX, int zombieRow)
    {
        if (zombieRow != spec.Row || spec.Damage <= 0 || spec.AttackRight <= spec.AttackLeft)
            return false;
        var bodyLeft = zombieX + ExplosionGeometry.ZombieBodyLeft;
        var bodyRight = bodyLeft + ExplosionGeometry.ZombieBodyWidth;
        var overlap = MathF.Min(spec.AttackRight, bodyRight) - MathF.Max(spec.AttackLeft, bodyLeft);
        return overlap > 0f;
    }
}
