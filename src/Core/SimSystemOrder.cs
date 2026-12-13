namespace PVZGodotZP.Core;

/// <summary>
/// Fixed per-tick system order. This mirrors the original board update order:
/// plants, zombies, projectiles, coins, mowers, then seed-packet/card updates.
/// </summary>
public enum SimSystemId
{
    Plants = 0,
    Zombies = 1,
    Projectiles = 2,
    Coins = 3,
    Mowers = 4,
    Cards = 5,
}

public static class SimSystemOrder
{
    public static readonly SimSystemId[] Fixed =
    {
        SimSystemId.Plants,
        SimSystemId.Zombies,
        SimSystemId.Projectiles,
        SimSystemId.Coins,
        SimSystemId.Mowers,
        SimSystemId.Cards,
    };

    public const int Count = 6;
}
