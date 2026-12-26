using System;

namespace PVZGodotZP.Core;

/// <summary>R151 F-01: original Reanimation::ShouldTriggerTimedEvent(theEventTime) compares
/// normalized animation progress mAnimTime (0..1), where each 100 Hz update advances
/// mAnimTime += SECONDS_PER_UPDATE * mAnimRate / mFrameCount. It is NOT seconds or ticks.
/// FirstTick returns the 1-based tick whose [last, current) interval contains the threshold.</summary>
public static class ReanimTimedEvent
{
    public const double SecondsPerUpdate = 0.01;
    public static float Step(int frames, float rateFps) => 0.01f * rateFps / Math.Max(1, frames);
    public static int FirstTick(int frames, float rateFps, float normalizedProgress)
    {
        if (normalizedProgress <= 0f) return 1;
        // Source interval is [last,current): first tick strictly past the normalized threshold.
        // Use the exact rational tick count (epsilon absorbs float .48f representation):
        // .4*31/.12=103.333->104; .5*15/.12=62.5->63; .48*42/.12=168->169; .8*31/.26=95.38->96.
        var ratio = normalizedProgress * (double)frames / (0.01 * rateFps);
        var limit = (int)Math.Ceiling(frames * 100.0 / Math.Max(0.0001, rateFps)) + 2;
        return Math.Clamp((int)Math.Floor(ratio + 1e-5) + 1, 1, limit);
    }
    /// <summary>mAnimTime after <paramref name="elapsed"/> completed 100 Hz updates (float32).</summary>
    public static float AnimationTime(int frames, float rateFps, int elapsed)
    {
        var step = Step(frames, rateFps); var anim = 0f;
        for (var i = 0; i < elapsed; i++) anim += step;
        return anim;
    }
}
