using System;

namespace PVZGodotZP.Actors;

/// <summary>R7-V1: source Reanimation PLAY_ONCE/LOOP frame-position math used by OneShotReanimEffect.
/// Reanimation::Update advances mAnimTime by 0.01*rate/frameCount per 100Hz tick; GetFrameTime
/// maps mAnimTime to the authored display frame position by multiplying (frameCount-1), except
/// FULL_LAST_FRAME variants (not used by these one-shots). Lifetime is ceil(frameCount*100/rate),
/// unchanged from the prior implementation.</summary>
public static class OneShotReanimRules
{
    public static int TotalUpdates(int frameCount, float rateFps) =>
        Math.Max(1, (int)MathF.Ceiling(Math.Max(1, frameCount) * 100f / Math.Max(0.001f, rateFps)));

    public static float FramePosition(int elapsedTicks, int frameCount, float rateFps, bool loop)
    {
        if (frameCount <= 1 || elapsedTicks <= 0) return 0f;
        var mAnimTime = elapsedTicks * Math.Max(0.001f, rateFps) / (100f * frameCount);
        if (loop)
        {
            mAnimTime -= MathF.Floor(mAnimTime);
        }
        else
        {
            mAnimTime = Math.Clamp(mAnimTime, 0f, 1f);
        }
        // PLAY_ONCE: at elapsed=N*100/rate mAnimTime=1 -> framePos=N-1 (then node dies).
        // elapsed 37/50/60/70 for Puff N9 rate12: 3.9467 / 5.3333 / 6.4 / 7.4667.
        return mAnimTime * (frameCount - 1);
    }
}
