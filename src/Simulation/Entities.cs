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
    public bool Dead { get; set; }
}

public sealed class PlantEntity : SimEntity
{
    public int SeedIndex { get; init; }
    public int MaxHealth { get; init; }
    public int ActionCounter { get; set; }
    public int SecondaryCounter { get; set; }
    public EntityId TargetId { get; set; }

    /// <summary>Nocturnal plant currently sleeping (day level). Presentation can draw the sleep pose.</summary>
    public bool Sleeping { get; set; }
}

public sealed class ZombieEntity : SimEntity
{
    public int TypeIndex { get; init; }
    public int MaxHealth { get; init; }
    public int HelmetHealth { get; set; }
    public int ShieldHealth { get; set; }
    public float Speed { get; set; }
    public int AnimTicksPerFrame { get; set; } = 15;
    public int AnimCounter { get; set; }
    public int AnimFrames { get; set; } = 12;
    public int Frame { get; set; }
    public int PrevFrame { get; set; }
    public int ChilledTicks { get; set; }
    public int FromWave { get; set; }
    public int EatCounter { get; set; }
    public EntityId EatingPlantId { get; set; }
    public bool Vaulted { get; set; }
    public int VaultTicks { get; set; }
    public float VaultSpeed { get; set; }
    public ZombiePhase Phase { get; set; }

    /// <summary>Newspaper shield state: Reading while the paper is intact, Mad after it breaks.</summary>
    public ZombieShieldState ShieldState { get; set; }
}

public sealed class ProjectileEntity : SimEntity
{
    public int ProjectileType { get; init; }
    public int Damage { get; set; }
    public float VelocityX { get; set; }
}

public sealed class CoinEntity : SimEntity
{
    public int CoinType { get; init; }
    public int Value { get; init; }
    public float TargetY { get; set; }
    public float VelocityY { get; set; }
    public float VelocityX { get; set; }
    public float Gravity { get; set; }
    public CoinMoveKind Motion { get; set; }
    public int LifeTicks { get; set; }
    public CoinState CoinState { get; set; }
}

public sealed class MowerEntity : SimEntity
{
    public bool Triggered { get; set; }
    public float VelocityX { get; set; }
}

/// <summary>A gravestone occupying one board cell (spawned from Plan.Graves at board init).</summary>
public sealed class GraveCell
{
    public int Column { get; init; }
    public int Row { get; init; }

    /// <summary>Presentation counter, original AddAGraveStone sets it to -Rand(50).</summary>
    public int Counter { get; init; }

    public float X { get; init; }
    public float Y { get; init; }
}

public struct CardSlot
{
    public bool Active;
    public int SeedIndex;
    public int CooldownTicks;
    public int TotalCooldownTicks;

    public readonly bool IsReady => Active && CooldownTicks <= 0;
}
