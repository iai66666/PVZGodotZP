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
    public int IntroTicks;
    public int RunTicks;
    public int ChompTicks;
    public int Kills;
    /// <summary>Reanimation::Update 的 float32 mAnimTime（0..1，REANIM_LOOP 回绕）。</summary>
    public float AnimTime;
    /// <summary>GetFrameTime 光标（REANIM_LOOP span=16；0..16）。</summary>
    public float AnimFrame;
    /// <summary>Last tick's mower speed after the bounce-slow-middle curve (px/tick).</summary>
    public float Speed;
}
