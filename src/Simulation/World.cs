using PVZGodotZP.Core;
using PVZGodotZP.Data;

namespace PVZGodotZP.Simulation;

/// <summary>
/// Minimal deterministic world container for the 1.0.0.1051 baseline.
/// Holds the pools, economy, card slots and event queue; combat systems are added later.
/// </summary>
public sealed class World
{
    private const ulong FnvOffset = 14695981039346656037UL;
    private const ulong FnvPrime = 1099511628211UL;

    public World(GameData data, int levelIndex, uint seed)
    {
        Data = data ?? throw new ArgumentNullException(nameof(data));
        Level = data.GetLevel(levelIndex);
        Layout = new BoardLayout(Level.Background);
        Rng = new Mt19937(seed);
        Seed = seed;
        Sun = Level.StartingSun;

        Plants = new EntityPool<PlantEntity>(EntityKind.Plant);
        Zombies = new EntityPool<ZombieEntity>(EntityKind.Zombie);
        Projectiles = new EntityPool<ProjectileEntity>(EntityKind.Projectile);
        Coins = new EntityPool<CoinEntity>(EntityKind.Coin);
        Mowers = new EntityPool<MowerEntity>(EntityKind.Mower);

        Cards = new CardSlot[SimConstants.SeedBankCapacity];

        Pipeline = new SimulationPipeline();
        Pipeline.Set(SimSystemId.Plants, NoOpSystem.Instance);
        Pipeline.Set(SimSystemId.Zombies, NoOpSystem.Instance);
        Pipeline.Set(SimSystemId.Projectiles, NoOpSystem.Instance);
        Pipeline.Set(SimSystemId.Coins, NoOpSystem.Instance);
        Pipeline.Set(SimSystemId.Mowers, NoOpSystem.Instance);
        Pipeline.Set(SimSystemId.Cards, CardCooldownSystem.Instance);
    }

    public GameData Data { get; }
    public LevelDef Level { get; }
    public BoardLayout Layout { get; }
    public Mt19937 Rng { get; }
    public uint Seed { get; }
    public EventQueue Events { get; } = new();
    public SimulationPipeline Pipeline { get; }

    public int Tick { get; private set; }
    public int Sun { get; set; }

    public EntityPool<PlantEntity> Plants { get; }
    public EntityPool<ZombieEntity> Zombies { get; }
    public EntityPool<ProjectileEntity> Projectiles { get; }
    public EntityPool<CoinEntity> Coins { get; }
    public EntityPool<MowerEntity> Mowers { get; }

    public CardSlot[] Cards { get; }

    public void Step()
    {
        Tick++;
        Pipeline.Run(this);
    }

    public void SetCard(int slot, int seedIndex, bool startCooldown = true)
    {
        if (slot is < 0 or >= SimConstants.SeedBankCapacity)
        {
            throw new ArgumentOutOfRangeException(nameof(slot));
        }

        var plant = Data.GetPlant(seedIndex);
        Cards[slot] = new CardSlot
        {
            Active = true,
            SeedIndex = seedIndex,
            CooldownTicks = startCooldown ? plant.RechargeTicks : 0,
            TotalCooldownTicks = plant.RechargeTicks,
        };
    }

    public EntityId SpawnPlant(int seedIndex, int gridX, int gridY)
    {
        if (!Layout.InBounds(gridX, gridY))
        {
            throw new ArgumentOutOfRangeException(nameof(gridX), $"({gridX},{gridY}) is outside the board.");
        }

        var plant = Data.GetPlant(seedIndex);
        return Plants.Allocate(id => new PlantEntity
        {
            Id = id,
            SeedIndex = seedIndex,
            Column = gridX,
            Row = gridY,
            X = Layout.GridToPixelX(gridX),
            Y = Layout.GridToPixelY(gridX, gridY),
            Health = plant.Health,
            MaxHealth = plant.Health,
        });
    }

    public EntityId SpawnZombie(int typeIndex, int row, int? x = null)
    {
        if (row < 0 || row >= Layout.Rows)
        {
            throw new ArgumentOutOfRangeException(nameof(row));
        }

        var zombie = Data.GetZombie(typeIndex);
        var startX = x ?? 780 + Rng.NextBelow(40);
        return Zombies.Allocate(id => new ZombieEntity
        {
            Id = id,
            TypeIndex = typeIndex,
            Row = row,
            X = startX,
            Y = BoardGeometry.GetPosYBasedOnRow(startX, row, Layout.Terrain),
            Health = zombie.BodyHealth,
            MaxHealth = zombie.BodyHealth,
            HelmetHealth = zombie.HelmetHealth,
            ShieldHealth = zombie.ShieldHealth,
        });
    }

    public EntityId SpawnProjectile(int projectileType, int damage, float x, float y, int row) =>
        Projectiles.Allocate(id => new ProjectileEntity
        {
            Id = id,
            ProjectileType = projectileType,
            Damage = damage,
            X = x,
            Y = y,
            Row = row,
        });

    public EntityId SpawnCoin(int coinType, int value, float x, float y) =>
        Coins.Allocate(id => new CoinEntity
        {
            Id = id,
            CoinType = coinType,
            Value = value,
            X = x,
            Y = y,
        });

    public EntityId SpawnMower(int row)
    {
        if (row < 0 || row >= Layout.Rows)
        {
            throw new ArgumentOutOfRangeException(nameof(row));
        }

        return Mowers.Allocate(id => new MowerEntity
        {
            Id = id,
            Row = row,
            X = 0,
            Y = BoardGeometry.GetPosYBasedOnRow(0, row, Layout.Terrain),
        });
    }

    /// <summary>
    /// Deterministic FNV-1a state hash over tick, economy, RNG and every active entity in fixed
    /// kind/slot order. Used by replay tests; not a save format.
    /// </summary>
    public ulong StateHash()
    {
        var h = FnvOffset;
        h = Mix(h, (ulong)Tick);
        h = Mix(h, (ulong)Sun);
        h = Mix(h, (ulong)Layout.Terrain);
        h = Mix(h, (ulong)Layout.Rows);
        h = Mix(h, Rng.StateHash());

        for (var i = 0; i < Cards.Length; i++)
        {
            ref var card = ref Cards[i];
            h = Mix(h, card.Active ? 1UL : 0UL);
            h = Mix(h, (ulong)card.SeedIndex);
            h = Mix(h, (ulong)card.CooldownTicks);
            h = Mix(h, (ulong)card.TotalCooldownTicks);
        }

        foreach (var (id, plant) in Plants.Active())
        {
            h = MixEntity(h, id, plant.X, plant.Y, plant.Row, plant.Column, plant.Health, plant.State);
            h = Mix(h, (ulong)plant.SeedIndex);
        }

        foreach (var (id, zombie) in Zombies.Active())
        {
            h = MixEntity(h, id, zombie.X, zombie.Y, zombie.Row, zombie.Column, zombie.Health, zombie.State);
            h = Mix(h, (ulong)zombie.TypeIndex);
            h = Mix(h, (ulong)zombie.HelmetHealth);
            h = Mix(h, (ulong)zombie.ShieldHealth);
        }

        foreach (var (id, projectile) in Projectiles.Active())
        {
            h = MixEntity(h, id, projectile.X, projectile.Y, projectile.Row, projectile.Column, projectile.Health, projectile.State);
            h = Mix(h, (ulong)projectile.ProjectileType);
            h = Mix(h, (ulong)projectile.Damage);
        }

        foreach (var (id, coin) in Coins.Active())
        {
            h = MixEntity(h, id, coin.X, coin.Y, coin.Row, coin.Column, coin.Health, coin.State);
            h = Mix(h, (ulong)coin.CoinType);
            h = Mix(h, (ulong)coin.Value);
        }

        foreach (var (id, mower) in Mowers.Active())
        {
            h = MixEntity(h, id, mower.X, mower.Y, mower.Row, mower.Column, mower.Health, mower.State);
            h = Mix(h, mower.Triggered ? 1UL : 0UL);
        }

        return h;
    }

    private static ulong MixEntity(
        ulong h,
        EntityId id,
        float x,
        float y,
        int row,
        int column,
        int health,
        int state)
    {
        h = Mix(h, (ulong)(int)id.Kind);
        h = Mix(h, (ulong)id.Slot);
        h = Mix(h, (ulong)id.Generation);
        h = Mix(h, BitConverter.SingleToUInt32Bits(x));
        h = Mix(h, BitConverter.SingleToUInt32Bits(y));
        h = Mix(h, (ulong)(uint)row);
        h = Mix(h, (ulong)(uint)column);
        h = Mix(h, (ulong)(uint)health);
        h = Mix(h, (ulong)(uint)state);
        return h;
    }

    private static ulong Mix(ulong hash, ulong value) => (hash ^ value) * FnvPrime;
}
