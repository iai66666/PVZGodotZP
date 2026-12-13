using PVZGodotZP.Core;

namespace PVZGodotZP.Simulation;

public abstract class SimEntity
{
    public EntityId Id { get; init; }
    public float X { get; set; }
    public float Y { get; set; }
    public int Row { get; set; }
    public int Column { get; set; }
    public int Health { get; set; }
    public int State { get; set; }
}

public sealed class PlantEntity : SimEntity
{
    public int SeedIndex { get; init; }
    public int MaxHealth { get; init; }
}

public sealed class ZombieEntity : SimEntity
{
    public int TypeIndex { get; init; }
    public int MaxHealth { get; init; }
    public int HelmetHealth { get; set; }
    public int ShieldHealth { get; set; }
}

public sealed class ProjectileEntity : SimEntity
{
    public int ProjectileType { get; init; }
    public int Damage { get; set; }
}

public sealed class CoinEntity : SimEntity
{
    public int CoinType { get; init; }
    public int Value { get; init; }
}

public sealed class MowerEntity : SimEntity
{
    public bool Triggered { get; set; }
}

public struct CardSlot
{
    public bool Active;
    public int SeedIndex;
    public int CooldownTicks;
    public int TotalCooldownTicks;

    public readonly bool IsReady => Active && CooldownTicks <= 0;
}
