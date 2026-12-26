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
}
