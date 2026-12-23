using System;

namespace PVZGodotZP.Core;

/// <summary>Original GridItemState values for the optional RAKE grid item (ConstEnums.h 544-546).
/// GRIDITEM_STATE_RAKE_ATTRACTING=26, WAITING=27, TRIGGERED=28.</summary>
public enum ScaryPotterRakePhase
{
    Attracting = 26,
    Waiting = 27,
    Triggered = 28,
}

/// <summary>Runtime state of Board::PlaceRake's GRIDITEM_RAKE + its attached REANIM_RAKE.
/// AnimTime/LastAnimTime/AnimRate are the original Reanimation::mAnimTime/mLastFrameTime/
/// mAnimRate fields that GridItem::UpdateRake reads (Reanimator.cpp 427-469, 1324-1334).</summary>
public sealed class ScaryPotterRakeState
{
    public int Column;
    public int Row;
    public ScaryPotterRakePhase Phase = ScaryPotterRakePhase.Attracting;
    public int Counter;
    public float AnimTime;
    public float LastAnimTime;
    public float AnimRate;
    public bool IsAlive = true;
}

/// <summary>Result of one GridItem::Update (reanimation update + UpdateRake) tick.</summary>
public readonly record struct ScaryPotterRakeStep(bool Triggered, bool HitLanded, bool Died);

/// <summary>
/// Exact RAKE state machine from PvZ-Portable:
///   Board::CreateRakeReanim 1555-1562 (REANIM_RAKE at rakePosX+20, rakePosY; rate 0; PLAY_ONCE_AND_HOLD)
///   Board::PlaceRake 1564-1614 (initial state ATTRACTING; no RNG draw without a charge)
///   GridItem::UpdateRake 613-644 (RakeFindZombie on ATTRACTING/WAITING; rate=20, counter=200,
///     TRIGGERED, FOLEY_SWING; on TRIGGERED: ShouldTriggerTimedEvent(0.8f) -> RakeFindZombie ->
///     TakeDamage(1800) + FOLEY_BONK; counter--; counter==0 -> GridItemDie)
///   GridItem::RakeFindZombie 592-611 (row exact; !IsDeadOrDying; !IsBobsledTeamWithSled;
///     EffectedByDamage(1U); GetRectOverlap(rakeRect(63x80), zombieRect) >= 0)
///   Board.cpp 9019-9023: GetRectOverlap is min(right)-max(left) ONLY. The 80px height is never
///     part of the overlap test even though GetZombieRect returns a full 4-field rect.
///
/// Reanimation::Update 433-434 advances mAnimTime by SECONDS_PER_UPDATE*mAnimRate/mFrameCount
/// (SECONDS_PER_UPDATE = 0.01f evaluated as a double) and clamps at 1.0 for PLAY_ONCE_AND_HOLD.
/// For Rake.reanim FrameCount=8 (EN 1.0.0.1051 asset, fps 20). ShouldTriggerTimedEvent fires
/// on the single tick whose [mLastFrameTime, mAnimTime) range contains 0.8: with the source
/// float arithmetic that is the 33rd Update after the trigger tick (AnimTime 0.79999977 ->
/// 0.82499975). At that point Counter has been decremented 32 times (200 -> 168) and the hit
/// tick decrements it once more to 167. Death is on the 200th tick after the trigger tick
/// (Counter 0). No hard-coded counter threshold is used here.
/// </summary>
public static class ScaryPotterRakeRules
{
    // EN 1.0.0.1051 Rake.reanim: format.fps=20, timelineFrames=8, tracks "Layer 1"/"Layer 2".
    public const int ReanimationFrames = 8;
    public const float ReanimationFps = 20f;
    public const float TriggerAnimRate = 20f;
    public const int TriggerCounter = 200;
    public const float HitEventTime = 0.8f;
    public const int HitDamage = 1800;
    public const int RakeRectWidth = 63;
    public const int RakeRectHeight = 80;
    public const int RakeReanimXOffset = 20;
    /// <summary>Original SECONDS_PER_UPDATE = 0.01f (Reanimator.h 55); kept as double because the
    /// source constant is double, so the multiply happens in double before += narrows to float.</summary>
    public const double SecondsPerUpdate = 0.01f;

    /// <summary>Reanimation::Update after Board::CreateRakeReanim set mAnimRate=0. This must run
    /// once per grid-item update BEFORE UpdateRake's state checks; mLastFrameTime copies the
    /// pre-add mAnimTime even at rate 0.</summary>
    public static void AdvanceAnimation(ScaryPotterRakeState rake)
    {
        if (!rake.IsAlive) return;
        rake.LastAnimTime = rake.AnimTime;
        if (rake.AnimRate <= 0f) return;
        rake.AnimTime = (float)(rake.AnimTime + SecondsPerUpdate * rake.AnimRate / ReanimationFrames);
        if (rake.AnimTime >= 1f) rake.AnimTime = 1f; // PLAY_ONCE_AND_HOLD clamp
    }

    /// <summary>Reanimation::ShouldTriggerTimedEvent 1324-1334 verbatim (forward playback only:
    /// mAnimRate is 0 or +20; mFrameCount=8; mLastFrameTime starts 0).</summary>
    public static bool ShouldTriggerTimedEvent(ScaryPotterRakeState rake, float eventTime)
    {
        if (ReanimationFrames == 0 || rake.LastAnimTime <= 0f || rake.AnimRate <= 0f) return false;
        if (rake.AnimTime >= rake.LastAnimTime)
            return eventTime >= rake.LastAnimTime && eventTime < rake.AnimTime;
        return eventTime >= rake.LastAnimTime || eventTime < rake.AnimTime;
    }

    /// <summary>Board::GetRectOverlap 9019-9023 verbatim for RakeFindZombie's
    /// Rect(mPosX,mPosY,63,80) vs Zombie::GetZombieRect (int mX + int bodyLeft, int bodyWidth).</summary>
    public static bool RakeRectOverlapsZombie(int rakeLeft, float zombieX, float bodyLeft, float bodyWidth)
    {
        var zombieLeft = (int)zombieX + (int)bodyLeft;
        var zombieRight = zombieLeft + (int)bodyWidth;
        return Math.Min(rakeLeft + RakeRectWidth, zombieRight) - Math.Max(rakeLeft, zombieLeft) >= 0;
    }

    /// <summary>GridItem::RakeFindZombie 600 guard (all clauses except the horizontal overlap):
    /// skip mDead (caller snapshot IsAlive=false), IsDeadOrDying/phases, IsBobsledTeamWithSled(),
    /// mRow-mGridY==0, and EffectedByDamage(1U). IsBobsledTeamWithSled must be supplied from
    /// ActorInstance.IsBobsledTeamWithSled: the sled LEADER is Phase=Walking and passes the
    /// Ground damage gate with BodyLeft -50 / Width 275, so EffectedByDamage alone is not enough
    /// (only followers are Phase=SledRiding).</summary>
    public static bool IsRakeFindZombieCandidate(bool isZombie, bool isAlive, bool isBobsledTeamWithSled,
        int zombieRow, int rakeRow, bool effectedByGround) =>
        isZombie && isAlive && !isBobsledTeamWithSled && zombieRow == rakeRow && effectedByGround;

    /// <summary>One GridItem::Update tick (reanimation advance first, then UpdateRake).
    /// zombieInRakeRect is the result of RakeFindZombie for the snapshot at the start of this
    /// grid-item update. The caller applies 1800 Normal damage when HitLanded is true.
    /// The trigger tick sets Counter=200 and does NOT decrement it; the following 200 triggered
    /// ticks each decrement it, with the hit at the 33rd.</summary>
    public static ScaryPotterRakeStep Tick(ScaryPotterRakeState rake, bool zombieInRakeRect)
    {
        if (!rake.IsAlive) return default;
        AdvanceAnimation(rake);
        if (rake.Phase is ScaryPotterRakePhase.Attracting or ScaryPotterRakePhase.Waiting)
        {
            if (!zombieInRakeRect) return default;
            rake.AnimRate = TriggerAnimRate;
            rake.Counter = TriggerCounter;
            rake.Phase = ScaryPotterRakePhase.Triggered;
            return new ScaryPotterRakeStep(true, false, false);
        }
        if (rake.Phase != ScaryPotterRakePhase.Triggered) return default;
        var hit = false;
        if (ShouldTriggerTimedEvent(rake, HitEventTime) && zombieInRakeRect)
            hit = true;
        rake.Counter--;
        if (rake.Counter == 0)
        {
            rake.IsAlive = false;
            return new ScaryPotterRakeStep(false, hit, true);
        }
        return new ScaryPotterRakeStep(false, hit, false);
    }
}
