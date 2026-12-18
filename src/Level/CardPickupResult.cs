namespace PVZGodotZP.Level;

/// <summary>
/// SeedPacket::CanPickUp outcome (r80). MouseDown checks !mActive before CanTakeSunMoney;
/// this project keeps the refresh counter as CooldownTicks, so both are reported separately.
/// Unavailable = no such battle card slot. Conveyor packets are always Ok here.
/// </summary>
public enum CardPickupResult
{
    Ok,
    Inactive,
    Cooldown,
    NotEnoughSun,
    Unavailable,
}
