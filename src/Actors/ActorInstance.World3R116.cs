using System;

namespace PVZGodotZP.Actors;

/// <summary>r116 3-6 Z_14 ZOMBIE_BOBSLED_TEAM state (Zombie.cpp 2617-2698, 7333-7382, 8137-8152).</summary>
public enum BobsledPhase
{
    None = 0,
    /// <summary>PHASE_BOBSLED_SLIDING: mPhaseCounter 500, anim_push loop 30 fps, ride at mVelX .6.</summary>
    Sliding = 1,
    /// <summary>PHASE_BOBSLED_BOARDING: anim_jump one-shot 20 fps; altitude curve by animTime*50.</summary>
    Boarding = 2,
    /// <summary>PHASE_BOBSLED_CRASHING: 150 ticks off-ground, sled vis fades; then 4 normal zombies.</summary>
    Crashing = 3,
    /// <summary>After the crash countdown: independent ordinary walkers (component releases ownership).</summary>
    Walkers = 4,
    /// <summary>PHASE_ZOMBIE_BURNED for a sled team: 300 ticks at anim rate 0, then DieWithLoot.</summary>
    Burned = 5,
}

public sealed partial class ActorInstance
{
    // r116 3-6 Z_13 ZAMBONI live state (ZamboniComponent owns all transitions).
    public bool ZamboniFlatTires { get; set; }
    /// <summary>0 = none, 1 = anim_wheelie1, 2 = anim_wheelie2 (DAMAGE_SPIKE death only).</summary>
    public int ZamboniWheelieKind { get; set; }
    /// <summary>GetBodyDamageIndex for the ZAMBONI body image overrides: 0, 1 (&lt;2/3) or 2 (&lt;1/3).</summary>
    public int ZamboniDamageStage { get; set; }
    // r122 Zombie::UpdateReanim 5310-5327 shake delta (body overlay offset only).
    public float ZamboniShakeX { get; set; }
    public float ZamboniShakeY { get; set; }

    // r116 3-6 Z_14 ZOMBIE_BOBSLED_TEAM live state.
    public int BobsledState { get; set; }
    /// <summary>r163: ZombieInitialize 524-554 source aRenderOffset (leader 3, follower slot
    /// 1 → 1, slot 2 → 2, slot 3 → 0) that sets mRenderOrder = ZOMBIE row + offset. Kept for
    /// the member's whole life: BobsledCrash does not reset mRenderOrder after the sled ends.</summary>
    public int BobsledRenderOffset { get; set; } = -1;
    /// <summary>r163: host tick on which CrashTeam already performed this member's crash-tick
    /// movement/cursor pass (all four members share the crash tick in the source).</summary>
    public int BobsledCrashStartTick { get; set; } = -1;
    /// <summary>0 = leader, 1..3 = followers (GetBobsledPosition = slot), -1 = not a team member.</summary>
    public int BobsledSlot { get; set; } = -1;
    public long BobsledLeaderHandle { get; set; }
    public long BobsledFollower0 { get; set; }
    public long BobsledFollower1 { get; set; }
    public long BobsledFollower2 { get; set; }
    /// <summary>PHASE_BOBSLED_SLIDING: 500 -&gt; 0; PHASE_BOBSLED_CRASHING: 150 -&gt; 0.</summary>
    public int BobsledPhaseCounter { get; set; }
    /// <summary>100 Hz ticks since the anim_jump clip started (boarding altitude curve clock).</summary>
    public int BobsledAnimTicks { get; set; }
    /// <summary>mAnimTime from BobsledCrash's RandRangeFloat(0,1) for each follower.</summary>
    public float BobsledCrashAnimTime { get; set; }
    /// <summary>r118 A-10: release tick runs one Walker pass after BobsledCrash clears ownership.</summary>
    public bool BobsledReleaseWalkPending { get; set; }
    /// <summary>GetBobsledPosition() != -1: the sled exists for this member (sliding/boarding/crashing).</summary>
    public bool IsBobsledTeamWithSled => BobsledSlot >= 0 &&
    (BobsledState == (int)BobsledPhase.Sliding || BobsledState == (int)BobsledPhase.Boarding ||
         BobsledState == (int)BobsledPhase.Crashing || BobsledState == (int)BobsledPhase.Burned);
    /// <summary>Live PHASE_ZOMBIE_BURNED sled-team member (body still present until 300 ticks).</summary>
    public bool IsBobsledBurned => Definition.HasComponent("bobsled") &&
        BobsledState == (int)BobsledPhase.Burned && !RemoveRequested;
    public void BeginBobsledBurned(int ticks = 300)
    {
        BobsledState = (int)BobsledPhase.Burned;
        BobsledPhaseCounter = ticks;
        ComponentOwnsWalk = true;
        WalkDeltaX = 0f;
    }
    /// <summary>True while the member rides the intact sled (fill phase).</summary>
    public bool BobsledOnSled => BobsledSlot >= 0 &&
        (BobsledState == (int)BobsledPhase.Sliding || BobsledState == (int)BobsledPhase.Boarding);

    // r116 3-6 per-instance Zombie::GetZombieRect horizontal span (BOBSLED leader sled rect
    // (-50, 275) while sledding, 36/42 after the crash). Snapshot + targeting read this.
    public bool HasBodySpanOverride { get; set; }
    public float BodySpanLeftOverride { get; set; }
    public float BodySpanWidthOverride { get; set; }

    public void SetBodySpanOverride(float left, float width)
    {
        HasBodySpanOverride = true;
        BodySpanLeftOverride = left;
        BodySpanWidthOverride = width;
    }

    public void ClearBodySpanOverride()
    {
        HasBodySpanOverride = false;
        BodySpanLeftOverride = 0f;
        BodySpanWidthOverride = 0f;
    }
}
