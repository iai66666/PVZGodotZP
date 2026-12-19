using System;

namespace PVZGodotZP.Actors;

/// <summary>
/// r116 3-7 P_22 SPIKEWEED: Plant::DoRowAreaDamage(theDamage=20, theDamageFlags=33) called from
/// UpdateSpikeweed when mStateCountdown == 75. DamageFlags 33 = DAMAGE_BYPASSES_SHIELD(1) |
/// DAMAGE_SPIKE(32). The host scans every living zombie of the source row in board order and
/// applies the damage to each whose body rect has STRICTLY positive horizontal overlap with
/// the spikeweed attack rect [X+20, X+50] (mWidth 80 - 50) and who passes EffectedByDamage(1).
/// Source special case (Plant.cpp:698-713): a ZombieDefinition.SpikeReaction (ZOMBONI/CATAPULT)
/// takes its override damage 1800 and the Spikeweed Die()s immediately; ordinary zombies and the
/// Bobsled lead simply take 20 (helm first for Bobsled, whose HelmHealth 300 reaches 0 after
/// 15 hits and then the existing DropHelm/BobsledCrash path runs).
/// </summary>
public readonly record struct SpikeweedAttackSpec(
    long SourceHandle,
    int Row,
    float AttackLeft,
    float AttackRight,
    int Damage,
    DamageFlags Flags = DamageFlags.BypassShield | DamageFlags.Spike,
    DamageRangeFlags RangeFlags = DamageRangeFlags.Ground,
    string HitCue = "splat");

/// <summary>Result of one Spikeweed DoRowAreaDamage pass.</summary>
public readonly record struct SpikeweedAttackResult(int Hits, int VehicleHits, bool DestroysPlant)
{
    public static readonly SpikeweedAttackResult None = new(0, 0, false);
}

/// <summary>
/// Data-only Zombie reaction to a DAMAGE_SPIKE hit (Plant.cpp DoRowAreaDamage 698-711).
/// Damage replaces the Spikeweed's 20 for this victim; DestroysPlant reproduces the plain
/// Spikeweed Die() branch (Spikerock uses a separate hit counter and is not modelled).
/// </summary>
public sealed class SpikeReactionDefinition
{
    public int Damage { get; set; } = 1800;
    public bool DestroysPlant { get; set; } = true;
}
