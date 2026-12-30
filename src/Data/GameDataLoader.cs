using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using PVZGodotZP.Core;

namespace PVZGodotZP.Data;

public sealed class GameDataValidationException : Exception
{
    public GameDataValidationException(IReadOnlyList<string> errors)
        : base("Game data validation failed:" + Environment.NewLine + string.Join(Environment.NewLine, errors))
    {
        Errors = errors;
    }

    public IReadOnlyList<string> Errors { get; }
}

/// <summary>
/// Loads the baseline 1.0.0.1051 tables from embedded JSON, a directory, or a priority stack of
/// directories (the last one wins per entry). Level data is loaded from one JSON per level
/// (embedded <c>PVZGodotZP.Data.Levels.*.json</c>, directory <c>&lt;data&gt;/Levels/*.json</c>, or the
/// legacy aggregate <c>levels.json</c> for mod compatibility).
/// </summary>
public static class GameDataLoader
{
    private const string PlantsResource = "PVZGodotZP.Data.plants.json";
    private const string ZombiesResource = "PVZGodotZP.Data.zombies.json";
    private const string WavesResource = "PVZGodotZP.Data.waves.json";
    private const string LegacyLevelsFileName = "levels.json";
    private const string LevelsDirectoryName = "Levels";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    /// <summary>Loads the embedded baseline. External <c>--level-file</c>/<c>--level-dir</c> overrides apply.</summary>
    public static GameData LoadEmbedded() => LoadEmbedded(LevelLoader.CreateDefaultOptions());

    /// <summary>Loads the embedded baseline with explicit level sources (embedded / directory / single file).</summary>
    public static GameData LoadEmbedded(LevelLoadOptions levelOptions)
    {
        ArgumentNullException.ThrowIfNull(levelOptions);
        var assembly = typeof(GameDataLoader).Assembly;
        var plants = ReadEmbedded<PlantsFile>(assembly, PlantsResource);
        var zombies = ReadEmbedded<ZombiesFile>(assembly, ZombiesResource);
        var waves = ReadEmbedded<WavesFile>(assembly, WavesResource);
        var catalog = LevelLoader.Load(levelOptions);

        var data = Build(
            plants.VersionProfile,
            plants.Plants,
            zombies.Zombies,
            ProjectLevels(catalog, zombies.Zombies),
            waves.Waves);

        Validate(data);
        return data;
    }

    public static GameData LoadFromDirectory(string directory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(directory);
        if (!Directory.Exists(directory))
        {
            throw new DirectoryNotFoundException(directory);
        }

        var plants = ReadFile<PlantsFile>(Path.Combine(directory, "plants.json"));
        var zombies = ReadFile<ZombiesFile>(Path.Combine(directory, "zombies.json"));
        var waves = ReadFile<WavesFile>(Path.Combine(directory, "waves.json"));
        var levels = ReadLevelsFromDirectory(directory, zombies.Zombies);

        var data = Build(
            plants.VersionProfile,
            plants.Plants,
            zombies.Zombies,
            levels,
            waves.Waves);

        Validate(data);
        return data;
    }

    /// <summary>Loads and merges directories in ascending priority (later entries override earlier ones).</summary>
    public static GameData LoadMerged(IEnumerable<string> directories)
    {
        ArgumentNullException.ThrowIfNull(directories);

        GameData? merged = null;
        foreach (var directory in directories)
        {
            var overlay = LoadFromDirectory(directory);
            merged = merged is null ? overlay : Merge(merged, overlay);
        }

        if (merged is null)
        {
            throw new ArgumentException("At least one data directory is required.", nameof(directories));
        }

        Validate(merged);
        return merged;
    }

    public static GameData Merge(GameData baseData, GameData overlay)
    {
        ArgumentNullException.ThrowIfNull(baseData);
        ArgumentNullException.ThrowIfNull(overlay);

        var plants = baseData.Plants.ToDictionary(p => p.SeedIndex);
        foreach (var plant in overlay.Plants)
        {
            plants[plant.SeedIndex] = plant;
        }

        var zombies = baseData.Zombies.ToDictionary(z => z.TypeIndex);
        foreach (var zombie in overlay.Zombies)
        {
            zombies[zombie.TypeIndex] = zombie;
        }

        var levels = baseData.Levels.ToDictionary(l => l.Index);
        foreach (var level in overlay.Levels)
        {
            levels[level.Index] = level;
        }

        var waves = overlay.Waves.Count == baseData.Waves.Count ? overlay.Waves : baseData.Waves;

        return Build(
            overlay.VersionProfile,
            plants.Values.OrderBy(p => p.SeedIndex).ToList(),
            zombies.Values.OrderBy(z => z.TypeIndex).ToList(),
            levels.Values.OrderBy(l => l.Index).ToList(),
            waves);
    }

    public static void Validate(GameData data)
    {
        ArgumentNullException.ThrowIfNull(data);
        var errors = new List<string>();

        if (string.IsNullOrWhiteSpace(data.VersionProfile))
        {
            errors.Add("versionProfile must not be empty.");
        }

        // Catalog sizes come from the loaded content (plants.json / zombies.json / wave table).
        // Per-entry uniqueness and dense legacy-index coverage are validated against those counts.
        ValidatePlants(data, errors);

        ValidateZombies(data, errors);

        for (var i = 0; i < data.Waves.Count; i++)
        {
            if (data.Waves[i] is < 1 || data.Waves[i] > SimConstants.MaxZombieWaves)
            {
                errors.Add($"Legacy wave table entry {i} has wave count {data.Waves[i]} outside 1..{SimConstants.MaxZombieWaves}.");
            }
        }

        ValidateLevels(data, errors);

        if (errors.Count > 0)
        {
            throw new GameDataValidationException(errors);
        }
    }

    private static void ValidateLevels(GameData data, List<string> errors)
    {
        if (data.Levels.Count == 0)
        {
            errors.Add("At least one level is required.");
            return;
        }

        var plantsById = data.Plants.ToDictionary(plant => plant.Id, StringComparer.Ordinal);
        var zombiesById = data.Zombies.ToDictionary(zombie => zombie.Id, StringComparer.Ordinal);
        var levelIds = new HashSet<string>(data.Levels.Select(level => level.Id), StringComparer.Ordinal);
        var ids = new HashSet<string>(StringComparer.Ordinal);
        var indices = new HashSet<int>();

        for (var i = 0; i < data.Levels.Count; i++)
        {
            var level = data.Levels[i];
            if (level.Index < 1)
            {
                errors.Add($"Level at position {i} has invalid index {level.Index}; index must be >= 1.");
            }
            else if (!indices.Add(level.Index))
            {
                errors.Add($"Duplicate level index {level.Index} at position {i}.");
            }

            if (string.IsNullOrWhiteSpace(level.Id) || !ids.Add(level.Id))
            {
                errors.Add($"Duplicate or empty level id '{level.Id}'.");
            }

            if (level.WaveCount is < 1 or > SimConstants.MaxZombieWaves)
            {
                errors.Add($"Level {level.Id} waveCount {level.WaveCount} is outside 1..{SimConstants.MaxZombieWaves}.");
            }

            // waves.json is the legacy companion table for flat LevelDef records. JSON level
            // definitions (v2/v3) are authoritative for their own wave count, so adding or
            // overriding a level never requires editing the legacy table.
            if (!level.Definition.IsDefined &&
                level.Index >= 1 && level.Index <= data.Waves.Count &&
                level.WaveCount != data.Waves[level.Index - 1])
            {
                errors.Add($"Legacy level {level.Id} waveCount {level.WaveCount} != wave table {data.Waves[level.Index - 1]}.");
            }

            if (level.Rows is < 1 or > BoardGeometry.MaxRows)
            {
                errors.Add($"Level {level.Id} rows {level.Rows} is outside 1..{BoardGeometry.MaxRows}.");
            }

            if (level.PlayableRows.Count > 0)
            {
                foreach (var row in level.PlayableRows)
                {
                    if (row < 0 || row >= level.Rows)
                    {
                        errors.Add($"Level {level.Id} playable row {row} is outside 0..{level.Rows - 1}.");
                    }
                }

                if (level.PlayableRows.Distinct().Count() != level.PlayableRows.Count)
                {
                    errors.Add($"Level {level.Id} has duplicate playable rows.");
                }
            }

            if (level.StartingSun < 0)
            {
                errors.Add($"Level {level.Id} has negative starting sun.");
            }

            // v1.0.28 I,Zombie: the packet bank is fixed by IZombieRules.BankSeedIds, not by
            // plant seeds in seedBank/cards, so AvailableSeedCount is legitimately 0.
            var izombieLevel = string.Equals((level.Definition?.MinigameMode ?? string.Empty).Trim(),
                "izombie", StringComparison.OrdinalIgnoreCase);
            if (!izombieLevel && level.AvailableSeedCount is < 1 or > 40)
            {
                errors.Add($"Level {level.Id} availableSeedCount {level.AvailableSeedCount} is outside 1..40.");
            }

            foreach (var zombieId in level.AllowedZombies)
            {
                var zombie = data.Zombies.FirstOrDefault(item => item.Id == zombieId);
                if (zombie is null || zombie.PickWeight <= 0)
                {
                    errors.Add($"Level {level.Id} allow list references invalid/zero-weight zombie '{zombieId}'.");
                }
            }

            if (level.Waves.Count > 0)
            {
                if (level.Waves.Count != level.WaveCount)
                {
                    errors.Add($"Level {level.Id} explicit waves {level.Waves.Count} != waveCount {level.WaveCount}.");
                }

                foreach (var wave in level.Waves)
                {
                    if (wave.CountdownTicks < 0)
                    {
                        errors.Add($"Level {level.Id} has a negative explicit wave countdown.");
                    }

                    if (wave.Zombies.Count > SimConstants.MaxZombiesInWave)
                    {
                        errors.Add($"Level {level.Id} explicit wave has {wave.Zombies.Count} zombies (max {SimConstants.MaxZombiesInWave}).");
                    }

                    foreach (var typeIndex in wave.Zombies)
                    {
                        if (typeIndex < 0 || typeIndex >= data.Zombies.Count)
                        {
                            errors.Add($"Level {level.Id} explicit wave references zombie type {typeIndex} outside the table.");
                        }
                    }
                }
            }

            if (!level.Definition.IsDefined)
            {
                continue;
            }

            var source = $"level {level.Id}";
            var levelProblems = new List<LevelProblem>();
            LevelValidator.ValidateStructure(level.Definition, source, levelProblems);
            LevelValidator.ValidateReferences(level.Definition, source, plantsById, zombiesById, levelIds, levelProblems);
            foreach (var problem in levelProblems)
            {
                errors.Add(problem.ToString());
            }

            if (level.Definition.Index != level.Index)
            {
                errors.Add($"{source}: definition index {level.Definition.Index} does not match projected index {level.Index}.");
            }

            if (level.Definition.Waves is not null && level.Definition.Waves.Count != level.WaveCount)
            {
                errors.Add($"{source}: definition wave count {level.Definition.Waves.Count} does not match projected waveCount {level.WaveCount}.");
            }
        }
    }

    private static IReadOnlyList<LevelDef> ReadLevelsFromDirectory(string directory, IReadOnlyList<ZombieDef> zombies)
    {
        var legacyPath = Path.Combine(directory, LegacyLevelsFileName);
        if (File.Exists(legacyPath))
        {
            return ReadFile<LevelsFile>(legacyPath).Levels;
        }

        var levelsDirectory = Path.Combine(directory, LevelsDirectoryName);
        if (Directory.Exists(levelsDirectory))
        {
            var catalog = LevelLoader.LoadDirectory(levelsDirectory);
            return ProjectLevels(catalog, zombies);
        }

        throw new FileNotFoundException(
            $"Required level data not found: {legacyPath} or directory {levelsDirectory}",
            legacyPath);
    }

    private static IReadOnlyList<LevelDef> ProjectLevels(LevelCatalog catalog, IReadOnlyList<ZombieDef> zombies)
    {
        var byId = zombies.ToDictionary(zombie => zombie.Id, StringComparer.Ordinal);
        var levels = new List<LevelDef>(catalog.Levels.Count);
        foreach (var definition in catalog.Levels)
        {
            levels.Add(LevelProjection.ToLevelDef(definition, byId));
        }

        return levels;
    }

    private static void ValidatePlants(GameData data, List<string> errors)
    {
        var ids = new HashSet<string>(StringComparer.Ordinal);
        var indices = new HashSet<int>();
        foreach (var plant in data.Plants)
        {
            if (string.IsNullOrWhiteSpace(plant.Id) || !ids.Add(plant.Id))
            {
                errors.Add($"Duplicate or empty plant id '{plant.Id}'.");
            }

            if (!indices.Add(plant.SeedIndex) || plant.SeedIndex < 0 || plant.SeedIndex >= data.Plants.Count)
            {
                errors.Add($"Plant '{plant.Id}' has invalid/duplicate seedIndex {plant.SeedIndex}; " +
                    $"catalog defines {data.Plants.Count} plants (valid 0..{data.Plants.Count - 1}).");
            }

            if (plant.Cost < 0)
            {
                errors.Add($"Plant '{plant.Id}' has negative cost.");
            }

            if (plant.RechargeTicks <= 0)
            {
                errors.Add($"Plant '{plant.Id}' has non-positive recharge.");
            }

            if (plant.Health <= 0)
            {
                errors.Add($"Plant '{plant.Id}' has non-positive health.");
            }

            if (plant.Subclass is not (0 or 1))
            {
                errors.Add($"Plant '{plant.Id}' has unknown subclass {plant.Subclass}.");
            }
        }
    }

    private static void ValidateZombies(GameData data, List<string> errors)
    {
        var ids = new HashSet<string>(StringComparer.Ordinal);
        var indices = new HashSet<int>();
        foreach (var zombie in data.Zombies)
        {
            if (string.IsNullOrWhiteSpace(zombie.Id) || !ids.Add(zombie.Id))
            {
                errors.Add($"Duplicate or empty zombie id '{zombie.Id}'.");
            }

            if (!indices.Add(zombie.TypeIndex) || zombie.TypeIndex < 0 || zombie.TypeIndex >= data.Zombies.Count)
            {
                errors.Add($"Zombie '{zombie.Id}' has invalid/duplicate typeIndex {zombie.TypeIndex}; " +
                    $"catalog defines {data.Zombies.Count} zombies (valid 0..{data.Zombies.Count - 1}).");
            }

            if (zombie.Value < 1)
            {
                errors.Add($"Zombie '{zombie.Id}' has value < 1.");
            }

            if (zombie.StartingLevel is < 1 or > 99)
            {
                errors.Add($"Zombie '{zombie.Id}' has startingLevel outside 1..99.");
            }

            if (zombie.BodyHealth <= 0)
            {
                errors.Add($"Zombie '{zombie.Id}' has non-positive body health.");
            }

            if (zombie.ShieldBreakSpeedMin.HasValue != zombie.ShieldBreakSpeedMax.HasValue)
            {
                errors.Add($"Zombie '{zombie.Id}' must set both shieldBreakSpeedMin and shieldBreakSpeedMax.");
            }

            if (zombie.ShieldBreakSpeedMin is < 0 or > 10 || zombie.ShieldBreakSpeedMax is < 0 or > 10)
            {
                errors.Add($"Zombie '{zombie.Id}' shield-break speed is outside 0..10.");
            }

            if (zombie.ShieldBreakSpeedMin > zombie.ShieldBreakSpeedMax)
            {
                errors.Add($"Zombie '{zombie.Id}' shieldBreakSpeedMin must be <= shieldBreakSpeedMax.");
            }
        }
    }

    private static GameData Build(
        string versionProfile,
        IReadOnlyList<PlantDef> plants,
        IReadOnlyList<ZombieDef> zombies,
        IReadOnlyList<LevelDef> levels,
        IReadOnlyList<int> waves) => new(versionProfile, plants, zombies, levels, waves);

    private static T ReadEmbedded<T>(Assembly assembly, string resourceName)
    {
        using var stream = assembly.GetManifestResourceStream(resourceName)
            ?? throw new InvalidOperationException($"Embedded resource '{resourceName}' was not found.");
        return JsonSerializer.Deserialize<T>(stream, JsonOptions)
            ?? throw new InvalidOperationException($"Failed to deserialize '{resourceName}'.");
    }

    private static T ReadFile<T>(string path)
    {
        if (!File.Exists(path))
        {
            throw new FileNotFoundException($"Required data file not found: {path}", path);
        }

        return JsonSerializer.Deserialize<T>(File.ReadAllText(path), JsonOptions)
            ?? throw new InvalidOperationException($"Failed to deserialize '{path}'.");
    }
}
