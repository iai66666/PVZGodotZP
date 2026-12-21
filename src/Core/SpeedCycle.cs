namespace PVZGodotZP.Core;

/// <summary>r138: stage of the rebindable battle speed cycle (Normal → Slow → Fast → Normal).</summary>
public enum SpeedStage
{
    Normal = 0,
    Slow = 1,
    Fast = 2,
}

/// <summary>
/// r138 pure three-state state machine behind the battle speed hotkey (default Tab).
///   Normal (100 TPS, Engine.TimeScale 1.0)
///   → Slow   (30 TPS, 0.3)   after the 1st press
///   → Fast   (200 TPS, 2.0)  after the 2nd press
///   → Normal (100 TPS, 1.0)  after the 3rd press.
/// The stage is remembered while the pause menu/dialog suspends the scale: Suspend() makes
/// AppliedTimeScale 1.0 without losing the selected stage, Resume() brings the same stage back,
/// Reset() returns to Normal and clears the suspension (leaving Battle / restart / scene exit).
/// No Godot types are used so the transition rules are covered by the plain Core xUnit suite.
/// </summary>
public sealed class SpeedCycle
{
    public const float NormalTimeScale = 1.0f;
    public const float SlowTimeScale = 0.3f;
    public const float FastTimeScale = 2.0f;
    public const int NormalTargetTps = 100;
    public const int SlowTargetTps = 30;
    public const int FastTargetTps = 200;

    /// <summary>Selected stage (never changes while Suspended).</summary>
    public SpeedStage Stage { get; private set; } = SpeedStage.Normal;
    /// <summary>True while a non-Normal stage is selected but its scale is suspended (pause).</summary>
    public bool Suspended { get; private set; }

    public bool IsNormal => Stage == SpeedStage.Normal;
    public bool IsSlow => Stage == SpeedStage.Slow;
    public bool IsFast => Stage == SpeedStage.Fast;

    /// <summary>Scale that belongs to the selected stage (0.3 / 2.0 even while suspended).</summary>
    public float TargetTimeScale => TimeScaleFor(Stage);
    /// <summary>Scale that should currently be written to Engine.TimeScale (1.0 while suspended).</summary>
    public float AppliedTimeScale => Suspended ? NormalTimeScale : TargetTimeScale;
    /// <summary>True when a non-Normal scale is in effect right now (not suspended).</summary>
    public bool TimeScaleApplied => !Suspended && Stage != SpeedStage.Normal;
    public int TargetTps => TargetTpsFor(Stage);

    /// <summary>
    /// Advance Normal → Slow → Fast → Normal. A press while suspended is ignored (the paused
    /// menus own their own keys; the stage stays exactly as it was). Returns true when pressed.
    /// </summary>
    public bool Press()
    {
        if (Suspended)
            return false;
        Stage = NextStage(Stage);
        return true;
    }

    /// <summary>
    /// Pause menu/dialog: keep the selected stage but give normal time back to the pause UI.
    /// Returns true when this call actually suspended an active non-Normal stage.
    /// </summary>
    public bool Suspend()
    {
        if (Suspended || Stage == SpeedStage.Normal)
            return false;
        Suspended = true;
        return true;
    }

    /// <summary>Restore the suspended stage after the pause closes. Returns true when resumed.</summary>
    public bool Resume()
    {
        if (!Suspended)
            return false;
        Suspended = false;
        return true;
    }

    /// <summary>
    /// Leaving Battle / restart / exit: clear the stage and any suspension back to Normal 1.0.
    /// Returns true when something was changed (a scale or suspension had to be given back).
    /// </summary>
    public bool Reset()
    {
        var changed = Stage != SpeedStage.Normal || Suspended;
        Stage = SpeedStage.Normal;
        Suspended = false;
        return changed;
    }

    public static SpeedStage NextStage(SpeedStage stage) => stage switch
    {
        SpeedStage.Normal => SpeedStage.Slow,
        SpeedStage.Slow => SpeedStage.Fast,
        _ => SpeedStage.Normal,
    };

    public static float TimeScaleFor(SpeedStage stage) => stage switch
    {
        SpeedStage.Slow => SlowTimeScale,
        SpeedStage.Fast => FastTimeScale,
        _ => NormalTimeScale,
    };

    public static int TargetTpsFor(SpeedStage stage) => stage switch
    {
        SpeedStage.Slow => SlowTargetTps,
        SpeedStage.Fast => FastTargetTps,
        _ => NormalTargetTps,
    };
}
