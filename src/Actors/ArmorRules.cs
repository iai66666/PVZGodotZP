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
/// Projectiles used by the current catalog (PEA 0, SNOW_PEA 1, PUFF 4) take the original
/// generic branch. R108 adds source Projectile.cpp:779-823 KERNEL/BUTTER impact overrides:
/// KERNEL plays only FOLEY_KERNEL_SPLAT (helmet+splat suppressed); BUTTER plays FOLEY_BUTTER,
/// keeps the helmet cue when present, and always suppresses generic FOLEY_SPLAT. Targetless
/// ground DoImpact(nullptr) uses the same projectile-type rows. Melon overrides remain unmodelled.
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
    /// <summary>R108 FOLEY_KERNEL_SPLAT (row32): ONLY cue for a KERNEL impact, including ground.</summary>
    public const string KernelSplatCue = "kernel_splat";
    /// <summary>R108 FOLEY_BUTTER (row43): BUTTER impact/ground base cue (helmet may follow).</summary>
    public const string ButterCue = "butter";
    /// <summary>R167 FOLEY_MELONIMPACT (row62): MELON/WINTERMELON base cue; helmet may follow, never generic splat.</summary>
    public const string MelonImpactCue = "melonimpact";
    /// <summary>v1.3.0 FOLEY_IGNITE (0x26): PROJECTILE_FIREBALL impact on a splash (non fire-resistant) target.</summary>
    public const string IgniteCue = "ignite";

    /// <summary>True for the two data names of 1051 PROJECTILE_FIREBALL: FIRE_PEA (actors.json id)
    /// and FIREBALL (the original enum name used in docs/tests).</summary>
    public static bool IsFireballProjectile(string? projectileId) =>
        string.Equals(projectileId, "FIRE_PEA", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(projectileId, "FIREBALL", StringComparison.OrdinalIgnoreCase);

    /// <summary>1051 Projectile::IsSplashDamage 374-384: MELON/WINTERMELON always; FIREBALL
    /// everywhere except on a fire-resistant target; KERNEL/BUTTER/CABBAGE and every other
    /// projectile type are never splash (their lobbed motion only sets BYPASSES_SHIELD).</summary>
    public static bool IsSplashDamageProjectile(string? projectileId, bool fireResistant)
    {
        if (string.Equals(projectileId, "MELON", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(projectileId, "WINTER_MELON", StringComparison.OrdinalIgnoreCase)) return true;
        return IsFireballProjectile(projectileId) && !fireResistant;
    }

    /// <summary>v1.3.0 1051 Plant::UpdateBowling 2454-2466 helmet branch. This is NOT
    /// Projectile::PlayImpactSound: only PAIL plays FOLEY_SHIELD_HIT and only TRAFFIC_CONE plays
    /// FOLEY_PLASTIC_HIT. Football, Digger and every other helmet play no armor cue here (the
    /// preceding FOLEY_BOWLINGIMPACT is the only hit sound); TakeHelmDamage is silent. The same
    /// subset is used by Challenge::MouseDownWhackAZombie 1206-1218.</summary>
    public static string? BowlingHelmetImpactCue(int helmetType) => helmetType switch
    {
        HelmetPail => ShieldHitCue,
        HelmetTrafficCone => PlasticHitCue,
        _ => null,
    };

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

    /// <summary>R108 Projectile::PlayImpactSound 779-823 projectile-type override. The target
    /// is null for a targetless ground impact (activeHelmetType=0). KERNEL emits only its splat
    /// row; BUTTER emits its row first, then the ordinary helmet cue, never generic splat.
    /// All other projectile ids keep the generic armor behavior.</summary>
    public static void AppendProjectileImpactCues(List<string> cues, int activeHelmetType, string? projectileId) =>
        AppendProjectileImpactCues(cues, activeHelmetType, projectileId, fireResistant: false);

    /// <summary>v1.3.0 complete Projectile::PlayImpactSound 764-808 truth table. fireResistant
    /// is the target's IsFireResistant() (Zamboni/Catapult/Door/Ladder); it only changes the
    /// FIREBALL override: a splash fireball emits FOLEY_IGNITE alone, a fire-resistant target
    /// falls through to the ordinary helmet + splat rows. KERNEL/BUTTER/MELON/WINTER_MELON/
    /// generic rows are independent of fire resistance.</summary>
    public static void AppendProjectileImpactCues(List<string> cues, int activeHelmetType, string? projectileId, bool fireResistant)
    {
        ArgumentNullException.ThrowIfNull(cues);
        if (string.Equals(projectileId, "KERNEL", StringComparison.OrdinalIgnoreCase))
        {
            cues.Add(KernelSplatCue);
            return;
        }
        if (string.Equals(projectileId, "BUTTER", StringComparison.OrdinalIgnoreCase))
        {
            cues.Add(ButterCue);
            var helmetCue = HelmetImpactCue(activeHelmetType);
            if (helmetCue is not null) cues.Add(helmetCue);
            return;
        }
        // v1.3.0 1051 Projectile::PlayImpactSound 779-784: FIREBALL + IsSplashDamage(theZombie)
        // (IsFireballNonResistant) emits FOLEY_IGNITE only (aPlayHelmSound=aPlaySplatSound=false).
        if (IsFireballProjectile(projectileId) && !fireResistant)
        {
            cues.Add(IgniteCue);
            return;
        }
        // R167 Projectile::PlayImpactSound 785-789 / 791-807: MELON and WINTERMELON play
        // FOLEY_MELONIMPACT (not FOLEY_SPLAT), then the ordinary helmet cue when the zombie
        // wears a helmet (aPlaySplatSound=false; helmet cue still uses aPlayHelmSound).
        if (string.Equals(projectileId, "MELON", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(projectileId, "WINTER_MELON", StringComparison.OrdinalIgnoreCase))
        {
            cues.Add(MelonImpactCue);
            var helmetCue = HelmetImpactCue(activeHelmetType);
            if (helmetCue is not null) cues.Add(helmetCue);
            return;
        }
        AppendProjectileImpactCues(cues, activeHelmetType);
    }

    /// <summary>Convenience array form of <see cref="AppendProjectileImpactCues"/>.</summary>
    public static string[] ProjectileImpactCues(int activeHelmetType)
    {
        var cues = new List<string>(2);
        AppendProjectileImpactCues(cues, activeHelmetType);
        return cues.ToArray();
    }

    /// <summary>R108 projectile-specific array form (use null helmet for targetless ground).</summary>
    public static string[] ProjectileImpactCuesFor(string projectileId, int activeHelmetType = 0, bool fireResistant = false)
    {
        var cues = new List<string>(3);
        AppendProjectileImpactCues(cues, activeHelmetType, projectileId, fireResistant);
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
