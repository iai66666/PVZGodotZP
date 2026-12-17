using PVZGodotZP.Core;

namespace PVZGodotZP.Data;

public sealed class PlantsFile
{
    public int SchemaVersion { get; set; }
    public string VersionProfile { get; set; } = string.Empty;
    public List<PlantDef> Plants { get; set; } = new();
}

public sealed class PlantDef
{
    public int SeedIndex { get; set; }
    public string Id { get; set; } = string.Empty;
    /// <summary>Unified actor id P_01..P_49 (mirrors actors.json; empty in legacy mod overlays).</summary>
    public string ActorId { get; set; } = string.Empty;
    public int Cost { get; set; }
    public int RechargeTicks { get; set; }
    public int Subclass { get; set; }
    public int LaunchRateTicks { get; set; }
    public int Health { get; set; }
    public int Damage { get; set; }
    public string Projectile { get; set; } = "NONE";

    /// <summary>SeedPacket::DrawSeedPacket packet background cel (IMAGE_SEEDS): 0 Imitater,
    /// 1 Plant::IsUpgrade, 2 normal day packet. Data from plants.json; presentation only.</summary>
    public int PacketBackgroundCel { get; set; } = 2;

    /// <summary>Nocturnal plants sleep on day levels (Puff-shroom). Presentation reads PlantEntity.Sleeping.</summary>
    public bool Nocturnal { get; set; }

    public bool IsShooter => Subclass == 1;
}

public sealed class ZombiesFile
{
    public int SchemaVersion { get; set; }
    public string VersionProfile { get; set; } = string.Empty;
    public List<ZombieDef> Zombies { get; set; } = new();
}

public sealed class ZombieDef
{
    public int TypeIndex { get; set; }
    public string Id { get; set; } = string.Empty;
    /// <summary>Unified actor id Z_01..Z_33 (mirrors actors.json; empty in legacy mod overlays).</summary>
    public string ActorId { get; set; } = string.Empty;
    public int Value { get; set; }
    public int StartingLevel { get; set; }
    public int FirstAllowedWave { get; set; }
    public int PickWeight { get; set; }
    public int BodyHealth { get; set; }
    public int HelmetHealth { get; set; }
    public int ShieldHealth { get; set; }
    /// <summary>Original Zombie::mHelmType (+0xC4) / mShieldType (+0xD8) armor class ids; 0 = none.</summary>
    public int HelmetType { get; set; }
    public int ShieldType { get; set; }

    /// <summary>Speed range after a breakable shield is destroyed (newspaper MAD: 0.89..0.91).
    /// Null = keep the current speed when the shield breaks.</summary>
    public double? ShieldBreakSpeedMin { get; set; }
    public double? ShieldBreakSpeedMax { get; set; }

    public int TotalHealth => BodyHealth + HelmetHealth;
}

public sealed class WavesFile
{
    public int SchemaVersion { get; set; }
    public string VersionProfile { get; set; } = string.Empty;
    public List<int> Waves { get; set; } = new();
}

public sealed class LevelsFile
{
    public int SchemaVersion { get; set; }
    public string VersionProfile { get; set; } = string.Empty;
    public List<LevelDef> Levels { get; set; } = new();
}

public sealed class LevelDef
{
    public int Index { get; set; }
    public string Id { get; set; } = string.Empty;
    public int Area { get; set; }
    public int Sub { get; set; }
    public TerrainKind Background { get; set; }
    public int Rows { get; set; }
    /// <summary>Rows that are actually sodded/playable. Empty means all rows.</summary>
    public List<int> PlayableRows { get; set; } = new();
    public int WaveCount { get; set; }
    public int StartingSun { get; set; }
    public int FirstWaveCountdownTicks { get; set; }
    public int AvailableSeedCount { get; set; }

    /// <summary>
    /// Optional hand-authored wave schedule (zombie type indices + delay before the
    /// wave). Empty for levels that still use the generated 1.0.0.1051 schedule.
    /// </summary>
    public List<LevelWaveDef> Waves { get; set; } = new();

    /// <summary>Explicit zombie allow list for levels 1..10 (stable ids); empty for levels not yet modelled.</summary>
    public List<string> AllowedZombies { get; set; } = new();

    /// <summary>
    /// Full schema-v1 level definition (source of truth loaded from src/Data/Levels/*.json).
    /// Empty (<see cref="LevelDefinition.IsDefined"/> == false) for legacy levels.json records;
    /// in that case <see cref="LevelInterpreter.FromLegacy"/> synthesizes an equivalent definition.
    /// </summary>
    public LevelDefinition Definition { get; set; } = new();
}

public sealed class LevelWaveDef
{
    /// <summary>Ticks to wait before this wave spawns (after the previous wave).</summary>
    public int CountdownTicks { get; set; }

    public List<int> Zombies { get; set; } = new();
}

/// <summary>Validated, in-memory view of the baseline data tables.</summary>
public sealed class GameData
{
    private readonly Dictionary<int, PlantDef> _plantsBySeedIndex;
    private readonly Dictionary<string, PlantDef> _plantsById;
    private readonly Dictionary<int, ZombieDef> _zombiesByTypeIndex;
    private readonly Dictionary<string, ZombieDef> _zombiesById;
    private readonly Dictionary<int, LevelDef> _levelsByIndex;

    public GameData(
        string versionProfile,
        IReadOnlyList<PlantDef> plants,
        IReadOnlyList<ZombieDef> zombies,
        IReadOnlyList<LevelDef> levels,
        IReadOnlyList<int> waves)
    {
        VersionProfile = versionProfile;
        Plants = plants;
        Zombies = zombies;
        Levels = levels;
        Waves = waves;

        _plantsBySeedIndex = plants.ToDictionary(p => p.SeedIndex);
        _plantsById = plants.ToDictionary(p => p.Id, StringComparer.Ordinal);
        _zombiesByTypeIndex = zombies.ToDictionary(z => z.TypeIndex);
        _zombiesById = zombies.ToDictionary(z => z.Id, StringComparer.Ordinal);
        _levelsByIndex = levels.ToDictionary(l => l.Index);
    }

    public string VersionProfile { get; }
    public IReadOnlyList<PlantDef> Plants { get; }
    public IReadOnlyList<ZombieDef> Zombies { get; }
    public IReadOnlyList<LevelDef> Levels { get; }
    public IReadOnlyList<int> Waves { get; }

    public PlantDef GetPlant(int seedIndex) =>
        _plantsBySeedIndex.TryGetValue(seedIndex, out var plant)
            ? plant
            : throw new KeyNotFoundException($"Unknown seed index {seedIndex}.");

    public PlantDef GetPlant(string id) =>
        _plantsById.TryGetValue(id, out var plant)
            ? plant
            : throw new KeyNotFoundException($"Unknown plant id '{id}'.");

    public ZombieDef GetZombie(int typeIndex) =>
        _zombiesByTypeIndex.TryGetValue(typeIndex, out var zombie)
            ? zombie
            : throw new KeyNotFoundException($"Unknown zombie type index {typeIndex}.");

    public ZombieDef GetZombie(string id) =>
        _zombiesById.TryGetValue(id, out var zombie)
            ? zombie
            : throw new KeyNotFoundException($"Unknown zombie id '{id}'.");

    public LevelDef GetLevel(int index) =>
        _levelsByIndex.TryGetValue(index, out var level)
            ? level
            : throw new KeyNotFoundException($"Unknown level index {index}.");

    /// <summary>Schema-v1 definition of a level (synthesized from legacy fields when needed).</summary>
    public LevelDefinition GetLevelDefinition(int index) => GetLevel(index).Definition;

    public bool TryGetLevel(int index, out LevelDef level) => _levelsByIndex.TryGetValue(index, out level!);

    public IReadOnlyDictionary<int, LevelDef> LevelsByIndex => _levelsByIndex;
}
