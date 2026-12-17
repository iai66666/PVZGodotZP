using System;
using System.Collections.Generic;

namespace PVZGodotZP.Actors;

/// <summary>
/// Armor hit foley routing of the local 1.0.0.1051 build. Pure data → cue names; no actor,
/// level or legacy id branches live here. Verified against the local analysis mirror
/// r13_p1.exe (SHA-256 F5D947BB…3388A):
///   Projectile::PlayImpactSound 0x46dd30 (called by Projectile::DoImpact 0x46e000 BEFORE
///   TakeDamage 0x5317c0):
///     mHelmType(+0xC4) == PAIL(2)                         → FOLEY_SHIELD_HIT(0x2E) only; returns
///     mHelmType ∈ {TRAFFIC_CONE(1), FOOTBALL(3), DIGGER(4)} → FOLEY_PLASTIC_HIT(0x3A) + FOLEY_SPLAT(1)
///     any other helm / no helm                           → FOLEY_SPLAT(1)
///   TakeHelmDamage 0x530fe0 has no PlayFoley call: explosions, fume, mines etc. never play
///   a helmet-hit cue. The breaking projectile hit still plays the armor cue because the
///   sound is chosen before the damage; subsequent hits see mHelmType cleared to NONE.
///   TakeShieldDamage 0x530bc0 (independent second armor slot, mShieldType +0xD8):
///     DOOR(1) / LADDER(3), flags without DOESNT_CAUSE_FLASH(0x8) and without
///     HITS_SHIELD_AND_BODY(0x2) → FOLEY_SHIELD_HIT(0x2E) at 0x530c50. NEWSPAPER(2) is silent
///     here; its rip cue belongs to DropShield.
/// Projectiles used by the current catalog (PEA 0, SNOW_PEA 1, PUFF 4) all take the original
/// generic branch; per-projectile foley overrides for kernel/butter/melon are not modelled yet.
/// Evidence: work/pvz_research/rebuild/source-armor-r41-evidence/ghidra_r41_dis1.txt,
/// ghidra_r41_foley1.txt (CALLEES 0x530fe0), ghidra_r41_armor1.txt, and source-armor-r41.md.
/// </summary>
public static class ArmorFoley
{
    public const int HelmetNone = 0;
    public const int HelmetTrafficCone = 1;
    public const int HelmetPail = 2;
    public const int HelmetFootball = 3;
    public const int HelmetDigger = 4;
    public const int HelmetRedEyes = 5;
    public const int HelmetHeadband = 6;
    public const int HelmetBobsled = 7;
    public const int HelmetWallnut = 8;
    public const int HelmetTallnut = 9;

    public const int ShieldNone = 0;
    public const int ShieldDoor = 1;
    public const int ShieldNewspaper = 2;
    public const int ShieldLadder = 3;

    /// <summary>FOLEY_SPLAT (0x01): ordinary body hit / fallback impact.</summary>
    public const string SplatCue = "hit";
    /// <summary>FOLEY_PLASTIC_HIT (0x3A): plastichit.ogg + plastichit2.ogg, pitchRange 5.</summary>
    public const string PlasticHitCue = "plastichit";
    /// <summary>FOLEY_SHIELD_HIT (0x2E): shieldhit.ogg + shieldhit2.ogg, pitchRange 10.</summary>
    public const string ShieldHitCue = "shield_hit";
    /// <summary>FOLEY_NEWSPAPER_RIP: DropShield NEWSPAPER branch only (not a per-hit cue).</summary>
    public const string NewspaperRipCue = "newspaper_rip";

    /// <summary>Helmet-only impact cue chosen before damage (0x46deda..0x46df98).</summary>
    public static string? HelmetImpactCue(int helmetType) => helmetType switch
    {
        HelmetPail => ShieldHitCue,
        HelmetTrafficCone or HelmetFootball or HelmetDigger => PlasticHitCue,
        _ => null,
    };

    /// <summary>PAIL returns immediately at 0x46df30: no FOLEY_SPLAT for a bucket hit.</summary>
    public static bool HelmetImpactSuppressesSplat(int helmetType) => helmetType == HelmetPail;

    /// <summary>
    /// Appends the Projectile::PlayImpactSound cues for a generic orb projectile in exact
    /// playback order. The target's armor state must be sampled BEFORE ApplyDamage.
    /// </summary>
    public static void AppendProjectileImpactCues(List<string> cues, int activeHelmetType)
    {
        ArgumentNullException.ThrowIfNull(cues);
        var helmetCue = HelmetImpactCue(activeHelmetType);
        if (helmetCue is not null)
            cues.Add(helmetCue);
        if (!HelmetImpactSuppressesSplat(activeHelmetType))
            cues.Add(SplatCue);
    }

    /// <summary>Convenience array form of <see cref="AppendProjectileImpactCues"/>.</summary>
    public static string[] ProjectileImpactCues(int activeHelmetType)
    {
        var cues = new List<string>(2);
        AppendProjectileImpactCues(cues, activeHelmetType);
        return cues.ToArray();
    }

    /// <summary>
    /// TakeShieldDamage 0x530bc0 foley gate: DOOR or LADDER only when flags contain neither
    /// DOESNT_CAUSE_FLASH (0x8) nor HITS_SHIELD_AND_BODY (0x2). BypassShield is handled by
    /// the caller (TakeDamage never enters TakeShieldDamage when bit 0 is set).
    /// </summary>
    public static bool PlaysShieldHit(int shieldType, DamageFlags flags) =>
        shieldType is ShieldDoor or ShieldLadder
        && !flags.HasFlag(DamageFlags.DoesntCauseFlash)
        && !flags.HasFlag(DamageFlags.HitsShieldAndBody);

    /// <summary>
    /// Zombie::DropArm (GOTY Zombie.cpp:3891-3900): DOOR/NEWSPAPER shields block the arm
    /// drop while the shield is still attached (mShieldType != NONE). After the shield breaks
    /// TakeShieldDamage -> DropShield clears mShieldType, so the caller evaluates this on the
    /// post-hit ShieldType, not on the pre-hit class.
    /// </summary>
    public static bool BlocksArmDrop(int currentShieldType) =>
        currentShieldType is ShieldDoor or ShieldNewspaper;

    /// <summary>True for the two shield classes that play FOLEY_SHIELD_HIT inside TakeShieldDamage.</summary>
    public static bool ShieldHitOnDamage(int shieldType) =>
        shieldType is ShieldDoor or ShieldLadder;

    /// <summary>Helmet classes that use FOLEY_PLASTIC_HIT on impact (cone / football / digger).</summary>
    public static bool IsPlasticHelmet(int helmetType) =>
        helmetType is HelmetTrafficCone or HelmetFootball or HelmetDigger;
}

/// <summary>
/// Layered zombie HP arithmetic from the local 1.0.0.1051 build. Zombie::Initialize
/// 0x522580 keeps body (+0xC8), helmet (+0xD0) and shield (+0xDC) as three independent
/// pools; armor never adds to mBodyHealth for death/limb/burn thresholds.
/// Board::TotalZombiesHealthInWave 0x412E30 sums (int)(body + helm + acc + shield*0.2f) +
/// flyingHealth (x87 double constant @0x6793E8 = 0.20000000298023224 = (double)0.2f;
/// __ftol2 truncates each zombie). The project used to add body health only.
/// </summary>
public static class ArmorHealth
{
    /// <summary>Original constant @0x6793E8: (double)0.2f, i.e. 0.20000000298023224.</summary>
    public const double ShieldWaveHealthWeight = 0.2f;

    /// <summary>Wave-budget contribution of one living zombie (local 0x412E30).</summary>
    public static int WaveHealth(int bodyHealth, int helmetHealth, int shieldHealth, int flyingHealth = 0) =>
        (int)((double)bodyHealth + helmetHealth + shieldHealth * ShieldWaveHealthWeight) + flyingHealth;
}
