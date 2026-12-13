using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using PVZGodotZP.Core;
using PVZGodotZP.Simulation;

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
/// directories (the last one wins per entry). The priority stack is the seed of the future Mod pipeline.
/// </summary>
public static class GameDataLoader
{
    private const string PlantsResource = "PVZGodotZP.Data.plants.json";
    private const string ZombiesResource = "PVZGodotZP.Data.zombies.json";
    private const string WavesResource = "PVZGodotZP.Data.waves.json";
    private const string LevelsResource = "PVZGodotZP.Data.levels.json";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    public static GameData LoadEmbedded()
    {
        var assembly = typeof(GameDataLoader).Assembly;
        var plants = ReadEmbedded<PlantsFile>(assembly, PlantsResource);
        var zombies = ReadEmbedded<ZombiesFile>(assembly, ZombiesResource);
        var waves = ReadEmbedded<WavesFile>(assembly, WavesResource);
        var levels = ReadEmbedded<LevelsFile>(assembly, LevelsResource);

        var data = Build(
            plants.VersionProfile,
            plants.Plants,
            zombies.Zombies,
            levels.Levels,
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
        var levels = ReadFile<LevelsFile>(Path.Combine(directory, "levels.json"));

        var data = Build(
            plants.VersionProfile,
            plants.Plants,
            zombies.Zombies,
            levels.Levels,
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

        var waves = overlay.Waves.Count == 50 ? overlay.Waves : baseData.Waves;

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

        if (data.Plants.Count != 49)
        {
            errors.Add($"Expected 49 plants, got {data.Plants.Count}.");
        }

        ValidatePlants(data, errors);

        if (data.Zombies.Count != 33)
        {
            errors.Add($"Expected 33 zombies, got {data.Zombies.Count}.");
        }

        ValidateZombies(data, errors);

        if (data.Waves.Count != 50)
        {
            errors.Add($"Expected 50 wave counts, got {data.Waves.Count}.");
        }

        for (var i = 0; i < data.Waves.Count; i++)
        {
            if (data.Waves[i] is < 1 or > 100)
            {
                errors.Add($"Level {i + 1} wave count {data.Waves[i]} is outside 1..100.");
            }
        }

        if (data.Levels.Count != 50)
        {
            errors.Add($"Expected 50 levels, got {data.Levels.Count}.");
        }

        for (var i = 0; i < data.Levels.Count; i++)
        {
            var level = data.Levels[i];
            if (level.Index != i + 1)
            {
                errors.Add($"Level at position {i} has index {level.Index}; expected {i + 1}.");
            }

            if (level.WaveCount != data.Waves[i])
            {
                errors.Add($"Level {level.Id} waveCount {level.WaveCount} != wave table {data.Waves[i]}.");
            }

            if (level.Rows != BoardGeometry.RowsFor(level.Background))
            {
                errors.Add($"Level {level.Id} rows {level.Rows} does not match terrain {level.Background}.");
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

            if (level.AvailableSeedCount is < 1 or > 40)
            {
                errors.Add($"Level {level.Id} availableSeedCount {level.AvailableSeedCount} is outside 1..40.");
            }

            foreach (var zombieId in level.AllowedZombies)
            {
                var zombie = data.Zombies.FirstOrDefault(z => z.Id == zombieId);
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
        }


        if (errors.Count > 0)
        {
            throw new GameDataValidationException(errors);
        }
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

            if (!indices.Add(plant.SeedIndex) || plant.SeedIndex is < 0 or > 48)
            {
                errors.Add($"Plant '{plant.Id}' has invalid/duplicate seedIndex {plant.SeedIndex}.");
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

            if (!indices.Add(zombie.TypeIndex) || zombie.TypeIndex is < 0 or > 32)
            {
                errors.Add($"Zombie '{zombie.Id}' has invalid/duplicate typeIndex {zombie.TypeIndex}.");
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
