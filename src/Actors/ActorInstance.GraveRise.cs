using System;

namespace PVZGodotZP.Actors;

/// <summary>
/// Generic per-zombie grave-rise state (source Zombie::mAltitude + PHASE_RISING_FROM_GRAVE +
/// mPhaseCounter). Runtime spawning decides when/how many zombies rise; this state owns the
/// shared 50-tick altitude curve, the non-walking gait and the presentation clip.
/// </summary>
public sealed partial class ActorInstance
{
    /// <summary>
    /// True while PHASE_RISING_FROM_GRAVE: no walking, but the walk clip still advances.
    /// r90: also true for the summoned backup dancer while BackupDancerComponent.StateRising
    /// (original PHASE_DANCER_RISING), which needs the same screen-space rising clip.
    /// </summary>
    public bool GraveRising { get; private set; }

    /// <summary>r118: the rising zombie came out of the pool (Zombie::RiseFromGrave pool branch:
    /// mInPool=true, altitude -150..-40 over 50 ticks). Set by BeginPoolGraveRise.</summary>
    public bool PoolGraveRise { get; private set; }

    /// <summary>r123: this actor entered the world through the pool RiseFromGrave branch, so its
    /// presentation binds the original three PARTICLE_ZOMBIE_SEAWEED track attachments once
    /// (Zombie.cpp:8217-8246). Unlike PoolGraveRise (true only during the 50-tick rise) this
    /// stays armed for the actor lifetime: the source never removes the attachments until the
    /// body reanimation itself dies, and never adds them to any other pool zombie.</summary>
    public bool PoolRiseAppearanceArmed { get; private set; }

    /// <summary>Zombie::RiseFromGrave: altitude -200, then the caller's phase counter (150 normal, 50 Whack).</summary>
    public void BeginGraveRise(int phaseCounter)
    {
        GraveRising = true;
        PoolGraveRise = false;
        PoolRiseAppearanceArmed = false;
        StateTimer = Math.Max(0, phaseCounter);
        Altitude = GraveRiseRules.StartAltitude;
        WalkBlocked = true;
    }

    /// <summary>Zombie::RiseFromGrave pool branch 8204-8249: altitude -150, phaseCounter 50,
    /// mInPool=true, mZombieHeight normal, StartWalkAnim(0) (anim_swim frozen at rate 0 while
    /// the phase is RISING_FROM_GRAVE: ZombieNotWalking -> ApplyAnimRate(mOriginalAnimRate)).
    /// The altitude curve is -150..-40*mScaleZombie and the zombie stays at -40 (mInPool).</summary>
    public void BeginPoolGraveRise(int phaseCounter)
    {
        GraveRising = true;
        PoolGraveRise = true;
        PoolRiseAppearanceArmed = true;
        StateTimer = Math.Max(0, phaseCounter);
        Altitude = GraveRiseRules.PoolRiseStartAltitude;
        WalkBlocked = true;
        InPool = true;
        WalkDeltaX = 0f;
    }

    /// <summary>
    /// r120 Zombie::RiseFromGrave pool branch 8204-8211 calls StartWalkAnim(0) AFTER setting
    /// mInPool=true and HEIGHT_ZOMBIE_NORMAL; StartWalkAnim's mInPool branch then selects the
    /// reanim's anim_swim walk (no Rand(2) variant roll). The r118 runtime already drew the
    /// PickRandomSpeed value by hand; this applies the swim gait cursor from that speed once
    /// Speed has been stored, so 3-10 pool risers walk with anim_swim (and its whitewater
    /// track) instead of the pre-rise land walk variant.
    /// </summary>
    public void ApplyPoolSwimGait()
    {
        if (!InPool || Definition.SwimWalk is not { } swim || string.IsNullOrWhiteSpace(swim.Animation))
            return;
        WalkOverride = swim;
        WalkAnimation = swim.Animation;
        WalkRateFps = swim.AnimRateFps(Speed, swim.Animation) / Math.Max(0.0001f, ZombieScale);
        WalkFrame = 0;
        WalkFrameCursor = 0f;
        WalkDeltaX = 0f;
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
        if (PoolGraveRise)
        {
            // UpdateZombieRiseFromGrave pool branch: -150 -> -40 * scale; phase -> NORMAL at 0
            // with the zombie still mInPool (altitude stays at the pool depth -40).
            Altitude = GraveRiseRules.PoolAltitudeForCounter(StateTimer,
                (Definition.Reanim?.ScaleY ?? 1f) * ZombieScale);
            if (StateTimer <= 0)
            {
                GraveRising = false;
                PoolGraveRise = false;
                StateTimer = 0;
                WalkBlocked = false;
                return false;
            }
            WalkBlocked = true;
            return true;
        }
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

    /// <summary>
    /// Clip bottom in Body/ReanimPlayer local coordinates while GraveRising is true.
    /// Ordinary/Whack grave risers use the PHASE_RISING_FROM_GRAVE formula (with the 40-tick cap).
    /// r90: a backup dancer StateRising uses PHASE_DANCER_RISING clipHeight=-altitude (no cap);
    /// its local bottom is divided by the reanim Scale.Y so the GlobalTransform-mapped world line
    /// matches the original unscaled screen clip. Z_10 uses original source scale .8; r94's
    /// product visual override displays it at .9 and the formula stays scale-generic.
    /// </summary>
    public float GraveRiseClipBottomLocal
    {
        get
        {
            // r132 LittleTrouble: the clip line is a world-space screen line; the scaled
            // ActorSprite maps local clip points through totalScale = static visual.ScaleY * runtime
            // mScaleZombie. At totalScale 1 every expression reduces to the legacy values.
            var totalScale = (Definition.Reanim?.ScaleY ?? 1f) * ZombieScale;
            if (PoolGraveRise)
                return GraveRiseRules.PoolRiseClipBottomLocal(Altitude, totalScale);
            if (Definition.BackupDancer is not null && State == BackupDancerComponent.StateRising)
                return GraveRiseRules.DancerClipBottomLocal(Altitude, totalScale);
            return GraveRiseRules.RisingClipBottomLocal(Altitude, StateTimer, totalScale);
        }
    }

    /// <summary>
    /// r90: leave a clip-carrying rising state owned by another component (backup dancer does not
    /// use the generic grave timer/advance path). Does not touch WalkBlocked; the component owns it.
    /// </summary>
    public void EndGraveRise() => GraveRising = false;

    internal void ResetGraveRiseState()
    {
        GraveRising = false;
        PoolGraveRise = false;
        PoolRiseAppearanceArmed = false;
    }
}
