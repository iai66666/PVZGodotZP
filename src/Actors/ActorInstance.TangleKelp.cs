namespace PVZGodotZP.Actors;

public sealed partial class ActorInstance
{
    // r116 3-4 P_20 TANGLE_KELP live state. The plant owns State/StateTimer/TargetHandle
    // (state 0 idle, 1 STATE_TANGLEKELP_GRABBING, StateTimer = mStateCountdown starting 100).
    // These fields belong to the target zombie so every scanner/phase can test
    // Zombie::IsTangleKelpTarget() without a plant-list lookup.
    /// <summary>Handle of the live TangleKelp that has locked this zombie (0 = none).</summary>
    public long TangleKelpGrabberHandle { get; set; }
    /// <summary>Zombie::HEIGHT_DRAGGED_UNDER: set at mStateCountdown==50; mAltitude-=1 per tick.</summary>
    public bool TangleKelpDraggedUnder { get; set; }
    /// <summary>100Hz tick cursor of the attached grab reanim (anim_grab @24fps, PLAY_ONCE_AND_HOLD).</summary>
    public int TangleKelpGrabTicks { get; set; }
    // Presentation contract copied from the grabbing plant's tangleKelp component at lock time.
    public string TangleKelpGrabReanim { get; set; } = string.Empty;
    public string TangleKelpGrabAnimation { get; set; } = string.Empty;
    public float TangleKelpGrabRateFps { get; set; }
    public int TangleKelpGrabFrames { get; set; }
    public float TangleKelpGrabOffsetX { get; set; }
    public float TangleKelpGrabOffsetY { get; set; }

    /// <summary>Zombie::IsTangleKelpTarget: dragged under or locked by a TangleKelp.</summary>
    public bool IsTangleKelpTarget => TangleKelpGrabberHandle != 0 || TangleKelpDraggedUnder;
}
