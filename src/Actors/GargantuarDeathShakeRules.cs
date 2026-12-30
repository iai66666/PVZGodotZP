using System;

namespace PVZGodotZP.Actors;

/// <summary>v1.0.27 A04/A05: pure timed-event mapping for 1051 Zombie::UpdateDeath 9061-9071
/// (GARGANTUAR / REDEYE GARGANTUAR): if ShouldTriggerTimedEvent(0.89) -> ShakeBoard(0,3),
/// else if ShouldTriggerTimedEvent(0.98) -> ShakeBoard(0,1). ShouldTriggerTimedEvent uses the
/// half-open normalized interval [mLastFrameTime, mAnimTime), and requires mLastFrameTime &gt; 0.
/// The caller passes the death reanimation cursor BEFORE this tick's AdvanceDeathReanim,
/// mirroring UpdateDeath -> UpdateReanim ordering. Returns null when no event fires.</summary>
public static class GargantuarDeathShakeRules
{
    public static (int X, int Y)? Triggered(float lastFrameTime, float animTime)
    {
        if (lastFrameTime <= 0f || animTime < 0f)
            return null;
        bool Hit(float eventTime) => animTime >= lastFrameTime
            ? eventTime >= lastFrameTime && eventTime < animTime
            : eventTime >= lastFrameTime || eventTime < animTime;
        if (Hit(0.89f)) return (0, 3);
        if (Hit(0.98f)) return (0, 1);
        return null;
    }
}
