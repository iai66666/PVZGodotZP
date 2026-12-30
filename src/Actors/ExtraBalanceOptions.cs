namespace PVZGodotZP.Actors;

/// <summary>
/// r160: live runtime state of the user-facing "Extra Balance Adjustments" option
/// (More Settings, persisted as gameplay/extra_balance_adjustments by MenuSettings).
/// The pure simulation layer has no Godot dependency, so its rules read this single
/// switch; MenuSettings is the persisted facade that loads/saves/toggles it.
/// Default ON keeps the port's previous behaviour (the r127 Threepeater edge-lane
/// compensation was always active before this option existed).
/// </summary>
public static class ExtraBalanceOptions
{
    /// <summary>Master switch for the non-original, balance-only changes added by this port.</summary>
    public static bool Enabled { get; set; } = true;

    /// <summary>
    /// r127 Threepeater edge-lane compensation: an off-board outward head fires a second
    /// straight pea on the shooter's own row instead of being skipped. ON = port compensation;
    /// OFF = original behaviour (the out-of-range head is skipped and the edge volley is two peas).
    /// </summary>
    public static bool ThreepeaterEdgeLaneCompensation => Enabled;

    /// <summary>
    /// v1.0.29: a straight Cactus Spike (never CATTAIL's HomingSpike) may hit up to three
    /// distinct zombies (20 damage each), passing through the first two and producing the
    /// third-hit impact splat before disappearing.
    /// </summary>
    public static bool CactusPiercing => Enabled;

    /// <summary>
    /// v1.0.29: an already-fired Cattail HomingSpike whose locked target became invalid
    /// reuses the fresh-shot Cattail target selector every tick instead of freezing steering.
    /// </summary>
    public static bool CattailHomingRetarget => Enabled;
}
