namespace PVZGodotZP.Level;

// r60: BattleProjectile is now the abstract class hierarchy in Actors/BattleProjectiles.cs
// (PeaProjectile / SnowPeaProjectile / PuffProjectile). The old flat record struct is gone.

/// <summary>
/// 原版 LawnMower 的运行时状态（FUN_00458000 / FUN_004586E0）：
/// mPosX/mPosY、mCounter（入场 0..100）、状态、击杀数。
/// </summary>
public sealed class MowerRuntime
{
    public int Row;
    public MowerPhase Phase = MowerPhase.Hidden;
    public float X = -160f;
    /// <summary>r119: source LawnMower::mPosY. Initialized from Board::GetPosYBasedOnRow(-120,row)+23;
    /// during ROLLING_IN it stays at that value, and each triggered move re-samples the live X.</summary>
    public float Y;
    public int IntroTicks;
    /// <summary>v1.0.21 original LawnMower::mLastPortalX (initialized -1).</summary>
    public int LastPortalX = -1;
    public int RunTicks;
    public int ChompTicks;
    public int Kills;
    /// <summary>Reanimation::Update 的 float32 mAnimTime（0..1，REANIM_LOOP 回绕）。</summary>
    public float AnimTime;
    /// <summary>GetFrameTime 光标（REANIM_LOOP span=16；0..16）。</summary>
    public float AnimFrame;
    /// <summary>Last tick's mower speed after the bounce-slow-middle curve (px/tick).</summary>
    public float Speed;
    // r116 PoolCleaner (water-row mower): original LawnMower mMowerType LAWNMOWER_POOL state.
    public bool IsPoolCleaner;
    /// <summary>R50 W5: StageHasRoof LawnMower type LAWNMOWER_ROOF (reanim RoofCleaner).</summary>
    public bool IsRoofCleaner;
    public PoolMowerHeight PoolHeight = PoolMowerHeight.Land;
    public float Altitude;
    /// <summary>Reanimation clip: anim_normal for LawnMower; anim_land/anim_water/anim_suck/anim_landsuck for PoolCleaner.</summary>
    public string Animation = "anim_normal";
    /// <summary>True while the PoolCleaner clip is PLAY_ONCE_AND_HOLD (anim_suck / anim_landsuck).</summary>
    public bool AnimationHolds;
    /// <summary>R163 LawnMower::mSquishedCounter (LawnMower.cpp 182-190,408-417): starts at 500
    /// on SquishMower, ticks down in MOWER_SQUISHED, Die() at 0. Never a protection event.</summary>
    public int SquishedTicks;
    /// <summary>AnimFrame frozen at SquishMower time (the squished mower never advances reanim).</summary>
    public float SquishAnimFrame;
    /// <summary>AnimTime frozen at SquishMower time.</summary>
    public float SquishAnimTime;
}
