using System;

namespace PVZGodotZP.Actors;

/// <summary>
/// Generic per-zombie grave-rise state (source Zombie::mAltitude + PHASE_RISING_FROM_GRAVE +
/// mPhaseCounter). Runtime spawning decides when/how many zombies rise; this state owns the
/// shared 50-tick altitude curve, the non-walking gait and the presentation clip.
/// </summary>
public sealed partial class ActorInstance
{
    /// <summary>True while PHASE_RISING_FROM_GRAVE: no walking, but the walk clip still advances.</summary>
    public bool GraveRising { get; private set; }

    /// <summary>Zombie::RiseFromGrave: altitude -200, then the caller's phase counter (150 normal, 50 Whack).</summary>
    public void BeginGraveRise(int phaseCounter)
    {
        GraveRising = true;
        StateTimer = Math.Max(0, phaseCounter);
        Altitude = GraveRiseRules.StartAltitude;
        WalkBlocked = true;
    }

    /// <summary>
    /// One 100 Hz Zombie::Update step while rising. The original decrements mPhaseCounter in
    /// Zombie::Update before UpdateZombieRiseFromGrave interpolates altitude; counters above 50
    /// are clamped to the initial -200 altitude. At zero the zombie returns to normal walking.
    /// </summary>
    public bool AdvanceGraveRise()
    {
        if (!GraveRising)
            return false;
        if (StateTimer > 0)
            StateTimer--;
        Altitude = GraveRiseRules.AltitudeForCounter(StateTimer);
        if (StateTimer <= 0)
        {
            GraveRising = false;
            StateTimer = 0;
            Altitude = 0f;
            WalkBlocked = false;
            return false;
        }
        WalkBlocked = true;
        return true;
    }

    /// <summary>Clip bottom in Body/ReanimPlayer local coordinates while GraveRising is true.</summary>
    public float GraveRiseClipBottomLocal => GraveRiseRules.ClipBottomLocal(Altitude, StateTimer);

    internal void ResetGraveRiseState()
    {
        GraveRising = false;
    }
}
