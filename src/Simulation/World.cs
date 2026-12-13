using PVZGodotZP.Core;
using PVZGodotZP.Data;

namespace PVZGodotZP.Simulation;

/// <summary>
/// Deterministic 1.0.0.1051 level world. Owns entity pools, economy, cards, waves and events.
/// The tick pipeline runs in the fixed order plants -> zombies -> projectiles -> coins -> mowers -> cards,
/// then the wave director advances (matching the original board update order).
/// </summary>
public sealed class World
{
    private const ulong FnvOffset = 14695981039346656037UL;
    private const ulong FnvPrime = 1099511628211UL;
    private bool _tutorialSunReleased;
    private readonly List<GraveCell> _graves = new();

    public World(GameData data, int levelIndex, uint seed, bool replay = false)
    {
        Data = data ?? throw new ArgumentNullException(nameof(data));
        IsReplay = replay;
        Level = data.GetLevel(levelIndex);
        Definition = Level.Definition is { } candidate && candidate.IsDefined
            ? candidate
            : LevelInterpreter.FromLegacy(Level, data);
        Plan = LevelInterpreter.Interpret(Definition, data);
        TutorialState = Plan.Tutorial is { Enabled: true } tutorial
            ? tutorial.Steps.FirstOrDefault(step => step.Trigger == "levelStart")?.State ?? 0
            : 0;
        IsNightLevel = Plan.Terrain is TerrainKind.Night or TerrainKind.Fog;
        SkySunEnabled = !IsNightLevel;
        Layout = new BoardLayout(Plan.Terrain, Plan.Rows);
        PlayableRows = Plan.PlayableRows.ToArray();
        Rng = new Mt19937(seed);
        Seed = seed;
        Sun = Plan.StartingSun;

        Plants = new EntityPool<PlantEntity>(EntityKind.Plant);
        Zombies = new EntityPool<ZombieEntity>(EntityKind.Zombie);
        Projectiles = new EntityPool<ProjectileEntity>(EntityKind.Projectile);
        Coins = new EntityPool<CoinEntity>(EntityKind.Coin);
        Mowers = new EntityPool<MowerEntity>(EntityKind.Mower);

        Cards = new CardSlot[SimConstants.SeedBankCapacity];

        Pipeline = new SimulationPipeline();
        Pipeline.Set(SimSystemId.Plants, PlantSystem.Instance);
        Pipeline.Set(SimSystemId.Zombies, ZombieSystem.Instance);
        Pipeline.Set(SimSystemId.Projectiles, ProjectileSystem.Instance);
        Pipeline.Set(SimSystemId.Coins, CoinSystem.Instance);
        Pipeline.Set(SimSystemId.Mowers, MowerSystem.Instance);
        Pipeline.Set(SimSystemId.Cards, CardCooldownSystem.Instance);

        InitializeGraves();
        Waves = new WaveDirector(this);
        InitializeSeedBank();
        InitializeMowers();
        // Original 0x40B184: night/fog backgrounds skip the sky-sun countdown entirely,
        // so they must not consume the RNG draw either.
        SkySunCountdown = SkySunEnabled
            ? Rng.NextRange(SimCombat.SkySunFirstMin, SimCombat.SkySunFirstMax)
            : 0;
    }

    public GameData Data { get; }
    public LevelDef Level { get; }

    /// <summary>Schema-v1 definition of the level (synthesized from legacy fields when needed).</summary>
    public LevelDefinition Definition { get; }

    /// <summary>Interpreter output: rows, seed bank, wave schedule and handler id.</summary>
    public LevelPlan Plan { get; }

    public BoardLayout Layout { get; }
    public IReadOnlyList<int> PlayableRows { get; }

    /// <summary>Night/fog boards have no falling sky sun (original StageIsNight).</summary>
    public bool IsNightLevel { get; }

    /// <summary>False on night/fog: World must not schedule or spawn sky sun.</summary>
    public bool SkySunEnabled { get; }

    /// <summary>Gravestones spawned at board init (empty unless the level JSON declares graves).</summary>
    public IReadOnlyList<GraveCell> Graves => _graves;
    public Mt19937 Rng { get; }
    public uint Seed { get; }
    public bool IsReplay { get; }
    public int TutorialState { get; private set; }
    public int TutorialPlantsPlaced { get; private set; }
    public bool TutorialBlocksSpawning =>
        Plan.Tutorial is { Enabled: true } tutorial && tutorial.BlocksSpawning(TutorialState);
    public bool TutorialBlocksSun => Plan.Tutorial is { Enabled: true } && !_tutorialSunReleased;
    public EventQueue Events { get; } = new();
    public SimulationPipeline Pipeline { get; }
    public WaveDirector Waves { get; }

    public int Tick { get; private set; }
    public int Sun { get; set; }
    public GamePhase Phase { get; private set; } = GamePhase.Playing;

    public int SunsCollected { get; private set; }
    public int SunsFallen { get; internal set; }
    public int SkySunCountdown { get; internal set; }
    public bool AutoCollect { get; set; }

    public int SelectedCardSlot { get; private set; } = -1;
    public bool ShovelSelected { get; private set; }

    public EntityPool<PlantEntity> Plants { get; }
    public EntityPool<ZombieEntity> Zombies { get; }
    public EntityPool<ProjectileEntity> Projectiles { get; }
    public EntityPool<CoinEntity> Coins { get; }
    public EntityPool<MowerEntity> Mowers { get; }

    public CardSlot[] Cards { get; }

    public void Step()
    {
        if (Phase != GamePhase.Playing)
        {
            return;
        }

        Tick++;
        Pipeline.Run(this);
        Waves.Update(this);
        CheckLevelEnd();
        SweepDead();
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

    public bool SelectCard(int slot)
    {
        if (slot is < 0 or >= SimConstants.SeedBankCapacity || !Cards[slot].Active)
        {
            return false;
        }

        SelectedCardSlot = slot;
        ShovelSelected = false;
        TutorialOnPlantSelected();
        return true;
    }

    public void SelectShovel()
    {
        ShovelSelected = true;
        SelectedCardSlot = -1;
    }

    public EntityId? TryPlantSelected(int gridX, int gridY) =>
        SelectedCardSlot >= 0 ? TryPlant(SelectedCardSlot, gridX, gridY) : null;

    /// <summary>Plants the card in <paramref name="slot"/> if ready, affordable and the cell is free.</summary>
    public EntityId? TryPlant(int slot, int gridX, int gridY)
    {
        if (Phase != GamePhase.Playing || slot is < 0 or >= SimConstants.SeedBankCapacity)
        {
            return null;
        }

        var card = Cards[slot];
        if (!card.Active || card.CooldownTicks > 0 || !Layout.InBounds(gridX, gridY) || !IsPlayableRow(gridY) ||
            IsGraveAt(gridX, gridY))
        {
            return null;
        }

        if (SimQueries.FindPlantAt(this, gridX, gridY) is not null)
        {
            return null;
        }

        var def = Data.GetPlant(card.SeedIndex);
        if (Sun < def.Cost)
        {
            return null;
        }

        var id = SpawnPlant(card.SeedIndex, gridX, gridY);
        Sun -= def.Cost;

        ref var slotRef = ref Cards[slot];
        slotRef.CooldownTicks = def.RechargeTicks;
        slotRef.TotalCooldownTicks = def.RechargeTicks;
        SelectedCardSlot = -1;
        return id;
    }

    public bool TryShovel(int gridX, int gridY)
    {
        if (Phase != GamePhase.Playing)
        {
            return false;
        }

        var plant = SimQueries.FindPlantAt(this, gridX, gridY);
        if (plant is null)
        {
            return false;
        }

        RemovePlant(plant);
        Plants.Free(plant.Id);
        return true;
    }

    public bool CollectSun(EntityId id)
    {
        if (!Coins.TryGet(id, out var coin) || coin.Dead || coin.CoinType != 0)
        {
            return false;
        }

        Sun += coin.Value;
        SunsCollected++;
        coin.Dead = true;
        Coins.Free(coin.Id);
        Events.Enqueue(new SimEvent((int)SimEventType.SunCollected, coin.Id, coin.Value));
        return true;
    }

    public EntityId SpawnPlant(int seedIndex, int gridX, int gridY)
    {
        if (!Layout.InBounds(gridX, gridY))
        {
            throw new ArgumentOutOfRangeException(nameof(gridX), $"({gridX},{gridY}) is outside the board.");
        }

        var plant = Data.GetPlant(seedIndex);
        var counter = seedIndex switch
        {
            SimCombat.SeedSunflower => Rng.NextRange(SimCombat.SunflowerMin, SimCombat.SunflowerMax + 1),
            SimCombat.SeedCherryBomb => SimCombat.CherryFuseTicks,
            SimCombat.SeedPotatoMine => SimCombat.PotatoArmTicks,
            _ => 0,
        };

        var id = Plants.Allocate(entityId => new PlantEntity
        {
            Id = entityId,
            SeedIndex = seedIndex,
            Column = gridX,
            Row = gridY,
            X = Layout.GridToPixelX(gridX),
            Y = Layout.GridToPixelY(gridX, gridY),
            Health = plant.Health,
            MaxHealth = plant.Health,
            ActionCounter = counter,
            SecondaryCounter = 0,
        });

        Events.Enqueue(new SimEvent((int)SimEventType.PlantPlaced, id, seedIndex, gridX, gridY));
        TutorialOnPlantPlaced();
        return id;
    }

    private void TutorialOnPlantSelected()
    {
        if (Plan.Tutorial is not { Enabled: true } tutorial)
            return;
        var step = tutorial.Steps
            .Where(candidate => candidate.Trigger == "plantSelected" && candidate.State > TutorialState)
            .OrderBy(candidate => candidate.State)
            .FirstOrDefault();
        if (step == null)
            return;
        TutorialState = step.State;
        ApplyTutorialStep(step);
    }

    private void TutorialOnPlantPlaced()
    {
        if (Plan.Tutorial is not { Enabled: true } tutorial)
            return;
        TutorialPlantsPlaced++;
        var steps = tutorial.Steps
            .Where(candidate => candidate.Trigger == "plantPlaced")
            .OrderBy(candidate => candidate.State)
            .ToList();
        if (steps.Count == 0)
            return;

        TutorialStepPlan? step;
        if (TutorialPlantsPlaced >= tutorial.RequiredPlants)
            step = steps[^1];
        else if (TutorialState < steps[0].State)
            step = steps[0];
        else
            step = null;

        if (step == null || step.State <= TutorialState)
            return;
        TutorialState = step.State;
        ApplyTutorialStep(step);
    }

    private void ApplyTutorialStep(TutorialStepPlan step)
    {
        if (step.SunCountdownTicks is { } sun)
        {
            SkySunCountdown = sun;
            _tutorialSunReleased = true;
        }

        if (step.ZombieCountdownTicks is { } zombieCountdown)
        {
            Waves.SetZombieCountdown(zombieCountdown,
                step.ZombieCountdownStartTicks ?? zombieCountdown);
        }
    }

    public void RemovePlant(PlantEntity plant, bool eaten = false)
    {
        if (plant.Dead)
        {
            return;
        }

        plant.Dead = true;
        Events.Enqueue(new SimEvent((int)SimEventType.PlantRemoved, plant.Id, eaten ? 1 : 0, plant.SeedIndex));
    }

    public EntityId SpawnZombie(int typeIndex, int row, float? x = null, int fromWave = -1, bool flagWave = false)
    {
        if (row < 0 || row >= Layout.Rows)
        {
            throw new ArgumentOutOfRangeException(nameof(row));
        }

        var zombie = Data.GetZombie(typeIndex);
        var startX = x ?? 780 + Rng.NextBelow(40);
        if (flagWave)
        {
            startX += 40f;
        }

        var speed = typeIndex switch
        {
            SimCombat.ZombieFlag => 0.45f,
            SimCombat.ZombiePoleVaulter => 0.66f + (float)Rng.NextDouble() * 0.02f,
            _ => 0.23f + (float)Rng.NextDouble() * 0.14f,
        };
        var animTicksPerFrame = speed < 0.3f ? 12 : 15;

        var id = Zombies.Allocate(entityId => new ZombieEntity
        {
            Id = entityId,
            TypeIndex = typeIndex,
            Row = row,
            X = startX,
            Y = BoardGeometry.GetPosYBasedOnRow(startX, row, Layout.Terrain),
            Health = zombie.BodyHealth,
            MaxHealth = zombie.BodyHealth,
            HelmetHealth = zombie.HelmetHealth,
            ShieldHealth = zombie.ShieldHealth,
            Speed = speed,
            AnimTicksPerFrame = animTicksPerFrame,
            FromWave = fromWave,
            Phase = ZombiePhase.Walking,
            ShieldState = zombie.ShieldHealth > 0 ? ZombieShieldState.Reading : ZombieShieldState.None,
        });

        Events.Enqueue(new SimEvent((int)SimEventType.ZombieSpawned, id, typeIndex, row, fromWave));
        return id;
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
            VelocityX = SimCombat.PeaSpeed,
        });

    public EntityId SpawnCoin(int coinType, int value, float x, float y) =>
        Coins.Allocate(id => new CoinEntity
        {
            Id = id,
            CoinType = coinType,
            Value = value,
            X = x,
            Y = y,
            TargetY = y,
            CoinState = CoinState.Idle,
            LifeTicks = SimCombat.SunLifeTicks,
        });

    /// <summary>Spawns a falling sun (sky or plant motion). Value is 25 in the 1.0.0.1051 baseline.</summary>
    public EntityId SpawnSun(float x, float y, CoinMoveKind motion, float targetY, float velocityY, float velocityX, float gravity, int value) =>
        Coins.Allocate(id => new CoinEntity
        {
            Id = id,
            CoinType = 0,
            Value = value,
            X = x,
            Y = y,
            TargetY = targetY,
            VelocityY = velocityY,
            VelocityX = velocityX,
            Gravity = gravity,
            Motion = motion,
            CoinState = CoinState.Falling,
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
            X = SimCombat.MowerReadyX,
            Y = BoardGeometry.GetPosYBasedOnRow(SimCombat.MowerReadyX, row, Layout.Terrain),
        });
    }

    public int AliveZombieCount()
    {
        var count = 0;
        foreach (var (_, zombie) in Zombies.Active())
        {
            if (!zombie.Dead)
            {
                count++;
            }
        }

        return count;
    }

    public bool IsPlayableRow(int row) => PlayableRows.Contains(row);

    /// <summary>True when a gravestone occupies the cell (planting is blocked).</summary>
    public bool IsGraveAt(int column, int row)
    {
        foreach (var grave in _graves)
        {
            if (grave.Column == column && grave.Row == row)
            {
                return true;
            }
        }

        return false;
    }

    public int GetRandomPlayableRow() =>
        PlayableRows[Rng.NextBelow(PlayableRows.Count)];

    /// <summary>
    /// Spawns the gravestones declared by Plan.Graves. Rows are random within the playable
    /// rows and unique per column; Counter = -Rand(counterRandomRange) as in the original
    /// AddAGraveStone (mGridItemCounter = -Rand(50)).
    /// </summary>
    private void InitializeGraves()
    {
        foreach (var site in Plan.Graves)
        {
            var usedRows = new HashSet<int>();
            for (var i = 0; i < site.Count; i++)
            {
                var row = PickGraveRow(usedRows);
                usedRows.Add(row);
                var counter = site.CounterRandomRange > 0
                    ? -Rng.NextBelow(site.CounterRandomRange)
                    : 0;
                _graves.Add(new GraveCell
                {
                    Column = site.Column,
                    Row = row,
                    Counter = counter,
                    X = Layout.GridToPixelX(site.Column),
                    Y = Layout.GridToPixelY(site.Column, row),
                });
            }
        }
    }

    private int PickGraveRow(HashSet<int> usedRows)
    {
        var candidates = PlayableRows.Where(row => !usedRows.Contains(row)).ToArray();
        if (candidates.Length == 0)
        {
            return PlayableRows[0];
        }

        return candidates[Rng.NextBelow(candidates.Length)];
    }

    private void InitializeSeedBank()
    {
        if (Plan.Cards.Count > 0)
        {
            // Data-driven bank: each slot names an explicit SEED id.
            foreach (var card in Plan.Cards)
            {
                SetCard(card.Slot, card.SeedIndex, startCooldown: false);
            }

            return;
        }

        // Chooser levels start empty; the presentation passes the player's picks via SetCard.
        if (Plan.CardSelection == CardSelectionMode.Chooser)
        {
            return;
        }

        var count = Math.Min(Level.AvailableSeedCount, SimConstants.SeedBankCapacity);
        for (var seedIndex = 0; seedIndex < count; seedIndex++)
        {
            SetCard(seedIndex, seedIndex, startCooldown: false);
        }
    }

    private void InitializeMowers()
    {
        foreach (var row in PlayableRows)
        {
            SpawnMower(row);
        }
    }

    private void CheckLevelEnd()
    {
        if (Phase != GamePhase.Playing)
        {
            return;
        }

        foreach (var (_, zombie) in Zombies.Active())
        {
            if (zombie.Dead || zombie.X >= SimCombat.HouseX)
            {
                continue;
            }

            if (!HasMowerInRow(zombie.Row))
            {
                Phase = GamePhase.Lost;
                Events.Enqueue(new SimEvent((int)SimEventType.LevelLost, default, zombie.TypeIndex, zombie.Row));
                return;
            }
        }

        if (Waves.AllWavesSpawned && AliveZombieCount() == 0)
        {
            Phase = GamePhase.Won;
            Events.Enqueue(new SimEvent((int)SimEventType.LevelWon, default, Level.Index));
        }
    }

    private bool HasMowerInRow(int row)
    {
        foreach (var (_, mower) in Mowers.Active())
        {
            if (!mower.Dead && mower.Row == row)
            {
                return true;
            }
        }

        return false;
    }

    private void SweepDead()
    {
        Sweep(Plants);
        Sweep(Zombies);
        Sweep(Projectiles);
        Sweep(Coins);
        Sweep(Mowers);
    }

    private static void Sweep<T>(EntityPool<T> pool) where T : class
    {
        List<EntityId>? dead = null;
        foreach (var (id, entity) in pool.Active())
        {
            if (entity is SimEntity simEntity && simEntity.Dead)
            {
                (dead ??= new List<EntityId>()).Add(id);
            }
        }

        if (dead is null)
        {
            return;
        }

        foreach (var id in dead)
        {
            pool.Free(id);
        }
    }

    /// <summary>
    /// Deterministic FNV-1a state hash over tick, economy, RNG, wave state and every active entity
    /// in fixed kind/slot order. Used by replay tests; not a save format.
    /// </summary>
    public ulong StateHash()
    {
        var h = FnvOffset;
        h = Mix(h, (ulong)Tick);
        h = Mix(h, (ulong)Sun);
        h = Mix(h, (ulong)Phase);
        h = Mix(h, (ulong)Layout.Terrain);
        h = Mix(h, (ulong)Layout.Rows);
        h = Mix(h, Rng.StateHash());

        h = Mix(h, (ulong)SunsCollected);
        h = Mix(h, (ulong)SunsFallen);
        h = Mix(h, (ulong)SkySunCountdown);
        h = Mix(h, (ulong)(SelectedCardSlot + 1));
        h = Mix(h, ShovelSelected ? 1UL : 0UL);

        h = Mix(h, (ulong)Waves.CurrentWave);
        h = Mix(h, (ulong)Waves.NumWaves);
        h = Mix(h, (ulong)Waves.ZombieCountDown);
        h = Mix(h, (ulong)Waves.ZombieCountDownStart);
        h = Mix(h, (ulong)Waves.HugeWaveCountDown);
        h = Mix(h, (ulong)Waves.ZombieHealthToNextWave);
        h = Mix(h, (ulong)Waves.ZombieHealthWaveStart);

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
            h = Mix(h, (ulong)plant.ActionCounter);
            h = Mix(h, (ulong)plant.SecondaryCounter);
            h = Mix(h, plant.Dead ? 1UL : 0UL);
        }

        foreach (var (id, zombie) in Zombies.Active())
        {
            h = MixEntity(h, id, zombie.X, zombie.Y, zombie.Row, zombie.Column, zombie.Health, zombie.State);
            h = Mix(h, (ulong)zombie.TypeIndex);
            h = Mix(h, (ulong)zombie.HelmetHealth);
            h = Mix(h, (ulong)zombie.ShieldHealth);
            h = Mix(h, BitConverter.SingleToUInt32Bits(zombie.Speed));
            h = Mix(h, (ulong)zombie.ChilledTicks);
            h = Mix(h, (ulong)zombie.FromWave);
            h = Mix(h, (ulong)zombie.EatCounter);
            h = Mix(h, (ulong)zombie.Phase);
            h = Mix(h, (ulong)zombie.ShieldState);
            h = Mix(h, zombie.Vaulted ? 1UL : 0UL);
            h = Mix(h, zombie.Dead ? 1UL : 0UL);
        }

        foreach (var (id, projectile) in Projectiles.Active())
        {
            h = MixEntity(h, id, projectile.X, projectile.Y, projectile.Row, projectile.Column, projectile.Health, projectile.State);
            h = Mix(h, (ulong)projectile.ProjectileType);
            h = Mix(h, (ulong)projectile.Damage);
            h = Mix(h, BitConverter.SingleToUInt32Bits(projectile.VelocityX));
            h = Mix(h, projectile.Dead ? 1UL : 0UL);
        }

        foreach (var (id, coin) in Coins.Active())
        {
            h = MixEntity(h, id, coin.X, coin.Y, coin.Row, coin.Column, coin.Health, coin.State);
            h = Mix(h, (ulong)coin.Value);
            h = Mix(h, BitConverter.SingleToUInt32Bits(coin.TargetY));
            h = Mix(h, BitConverter.SingleToUInt32Bits(coin.VelocityY));
            h = Mix(h, (ulong)coin.Motion);
            h = Mix(h, (ulong)coin.CoinState);
            h = Mix(h, (ulong)coin.LifeTicks);
            h = Mix(h, coin.Dead ? 1UL : 0UL);
        }

        foreach (var (id, mower) in Mowers.Active())
        {
            h = MixEntity(h, id, mower.X, mower.Y, mower.Row, mower.Column, mower.Health, mower.State);
            h = Mix(h, mower.Triggered ? 1UL : 0UL);
            h = Mix(h, mower.Dead ? 1UL : 0UL);
        }

        foreach (var grave in _graves)
        {
            h = Mix(h, (ulong)(uint)grave.Column);
            h = Mix(h, (ulong)(uint)grave.Row);
            h = Mix(h, (ulong)(uint)grave.Counter);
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
