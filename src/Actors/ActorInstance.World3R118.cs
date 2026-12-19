using System;

namespace PVZGodotZP.Actors;

/// <summary>r116 3-8 Z_15 DOLPHIN_RIDER_ZOMBIE phases (ZombiePhase::PHASE_DOLPHIN_*, Zombie.cpp 1817-1936).</summary>
public enum DolphinRiderPhase
{
    /// <summary>PHASE_DOLPHIN_WALKING: on land / rising OUT_OF_POOL with the dolphin (anim_walkdolphin).</summary>
    Walking = 0,
    /// <summary>PHASE_DOLPHIN_INTO_POOL: anim_jumpinpool once @16fps, moves, off-ground.</summary>
    IntoPool = 1,
    /// <summary>PHASE_DOLPHIN_RIDING: anim_ride loop full last frame @12fps, attack rect -29/70, InPool.</summary>
    Riding = 2,
    /// <summary>PHASE_DOLPHIN_IN_JUMP: anim_dolphinjump once @10fps, altitude curve, off-ground.</summary>
    InJump = 3,
    /// <summary>PHASE_DOLPHIN_WALKING_IN_POOL: dolphin lost; on-foot walker owns gait/eating (anim_swim).</summary>
    WalkingInPool = 4,
    /// <summary>PHASE_DOLPHIN_WALKING_WITHOUT_DOLPHIN: OUT_OF_POOL exit / land walk (anim_walk), never eats.</summary>
    WalkingWithoutDolphin = 5,
}

public sealed partial class ActorInstance
{
    // r116 3-8 Z_15 DOLPHIN_RIDER_ZOMBIE live state (DolphinRiderComponent owns all transitions).
    public DolphinRiderPhase DolphinPhase { get; set; } = DolphinRiderPhase.Walking;
    /// <summary>Source mPhaseCounter (DOLPHIN_JUMP_TIME=120): decremented once per non-immobilized tick during IN_JUMP.</summary>
    public int DolphinJumpCounter { get; set; }
    /// <summary>Normalized 0..1 source mAnimTime of the component-owned clip (jumpinpool/ride/dolphinjump).</summary>
    public float DolphinAnimTime { get; set; }
    public float DolphinAnimLastTime { get; set; } = -1f;
    public float DolphinAnimRateFps { get; set; }
    public int DolphinAnimFrameCount { get; set; }
    public bool DolphinAnimLoop { get; set; }
    public bool DolphinAnimFinished { get; set; }
    public int DolphinLoopCount { get; set; }
    /// <summary>Source GetZombieRect / GetZombieAttackRect overrides set by the dolphin phases
    /// (landing sets body (20,0,42,115) + attack (30,0,30,115); riding sets attack (-29,0,70,115)).</summary>
    public bool HasAttackRectOverride { get; set; }
    public float AttackLeftOverride { get; set; }
    public float AttackWidthOverride { get; set; }
    /// <summary>r116 3-8: Zombie::CheckIfPreyCaught 6848-6852 returns immediately for every dolphin
    /// phase except WALKING_IN_POOL. When true the generic walker never acquires plant/zombie food.
    public bool ChewBlocked { get; set; }

    public void SetAttackRectOverride(float left, float width)
    {
        HasAttackRectOverride = true;
        AttackLeftOverride = left;
        AttackWidthOverride = width;
    }

    /// <summary>Zombie::RemoveColdEffects 8654-8666: clears the frozen trap and the chill countdown.
    /// Cue replays / anim-rate refresh are presentation concerns; the numeric state is cleared at once.</summary>
    public void RemoveColdEffects()
    {
        IceTrapTicks = 0;
        ChilledTicks = 0;
    }
}
