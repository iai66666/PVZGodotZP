using System;

namespace PVZGodotZP.Actors;

/// <summary>
/// Generic aux-walk state shared by data-driven night zombies (newspaper, dancer, backup):
/// related leader / follower slot handles, vertical altitude during rise, and walker gates
/// that let phase components pause, redirect or re-rate the common WalkerComponent without
/// any actor-id or level-id branch.
/// </summary>
public sealed partial class ActorInstance
{
    /// <summary>Non-zero for a summoned follower (source Zombie::mRelatedZombieID).</summary>
    public long RelatedLeaderHandle { get; set; }

    /// <summary>Follower slot (0..3 for dancer backups); -1 when not a follower.</summary>
    public int SummonSlot { get; set; } = -1;

    /// <summary>Dancer's four follower handles (source mFollowerZombieID[4]); 0 = empty slot.</summary>
    public long[] FollowerHandles { get; set; } = Array.Empty<long>();

    /// <summary>Logical vertical offset from the row baseline (source mAltitude); presentation uses -Altitude as bodyY.</summary>
    public float Altitude { get; set; }

    /// <summary>When true the common walker does not walk or acquire food targets this tick.</summary>
    public bool WalkBlocked { get; set; }

    /// <summary>Reverses the shared ground-gait displacement (generic direction override; currently 0 users).</summary>
    public bool WalkReverse { get; set; }

    /// <summary>StartWalkAnim special branches (newspaper mad) do not consume the generic Rand(2) walk-variant roll.</summary>
    public bool WalkVariantRollDisabled { get; set; }

    /// <summary>Overrides Definition.Walk while a phase component needs a different clip (moonwalk intro).</summary>
    public WalkDefinition? WalkOverride { get; set; }

    /// <summary>Phase-driven PickRandomSpeed range overrides used by the shared walker.</summary>
    public float? WalkSpeedMinOverride { get; set; }
    public float? WalkSpeedMaxOverride { get; set; }

    internal void ResetNightZombieState()
    {
        RelatedLeaderHandle = 0;
        SummonSlot = -1;
        FollowerHandles = Array.Empty<long>();
        Altitude = 0f;
        WalkBlocked = false;
        WalkReverse = false;
        WalkVariantRollDisabled = false;
        WalkOverride = null;
        WalkSpeedMinOverride = null;
        WalkSpeedMaxOverride = null;
    }
}
