using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using PVZGodotZP.Core;

namespace PVZGodotZP.Data;

/// <summary>One original CHALLENGE_PAGE_SURVIVAL menu cell (1.0.0.1051 ChallengeScreen.cpp gChallengeDefs).</summary>
public sealed class SurvivalMenuEntry
{
    public string LevelId { get; init; } = string.Empty;
    public string NameKey { get; init; } = string.Empty;
    public string DisplayName { get; init; } = string.Empty;
    public string Kind { get; init; } = "normal";
    public bool IsEndless { get; init; }
    public int TerrainStage { get; init; }
    public int GameModeIndex { get; init; }
    public int Row { get; init; }
    public int Col { get; init; }
    public int IconIndex { get; init; }
    public int PageIndex => Row * 5 + Col;
    public int WavesPerStage { get; init; }
    public int FlagsPerStage { get; init; }
    public int StagesToWin { get; init; }
    public int BeatenFlags => FlagsPerStage * StagesToWin;
}

/// <summary>
/// R165 Survival catalog. The original 1.0.0.1051 Survival page has exactly eleven cells:
/// row 0 = five normal terrains (Day/Night/Pool/Fog/Roof), row 1 = five Hard variants,
/// row 2 col 2 = Survival: Endless (the pool GAMEMODE_SURVIVAL_ENDLESS_STAGE_3).
/// The four other original ENDLESS_STAGE_1/2/4/5 entries live on the developer CHALLENGE_PAGE_LIMBO
/// page and are not part of the normal Survival menu.
///
/// Definitions are authored JSON in src/Data/SurvivalLevels and embedded separately from the
/// adventure catalog so the 50-entry adventure list stays untouched. Index range is 101..111.
/// </summary>
public static class SurvivalCatalog
{
    public const string PageId = "survival";
    public const string ResourcePrefix = "PVZGodotZP.Data.SurvivalLevels.";
    public const string EmbeddedSourcePrefix = "res://src/Data/SurvivalLevels/";
    public const int FirstIndex = 101;
    public const int NormalFinalFlags = 5;
    public const int HardFinalFlags = 10;

    public static readonly string[] AllLevelIds =
    {
        "survival-day", "survival-night", "survival-pool", "survival-fog", "survival-roof",
        "survival-day-hard", "survival-night-hard", "survival-pool-hard", "survival-fog-hard",
        "survival-roof-hard", "survival-endless",
    };

    private static readonly string[] Kinds = { "normal", "hard", "endless" };
    private static readonly Lazy<IReadOnlyList<LevelDefinition>> Definitions = new(LoadAll);

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    public static IReadOnlyList<LevelDefinition> All => Definitions.Value;
    public static IReadOnlyList<SurvivalMenuEntry> Entries => All.Select(ToEntry).ToArray();

    public static bool IsSurvivalLevelId(string? levelId)
    {
        var id = levelId?.Trim();
        if (string.IsNullOrEmpty(id)) return false;
        return All.Any(definition => string.Equals(definition.Id, id, StringComparison.OrdinalIgnoreCase));
    }

    public static LevelDefinition? Find(string? levelId)
    {
        var id = levelId?.Trim();
        if (string.IsNullOrEmpty(id)) return null;
        return All.FirstOrDefault(definition => string.Equals(definition.Id, id, StringComparison.OrdinalIgnoreCase));
    }

    public static SurvivalMenuEntry? FindEntry(string? levelId)
    {
        var definition = Find(levelId);
        return definition is null ? null : ToEntry(definition);
    }

    public static SurvivalMenuEntry ToEntry(LevelDefinition definition)
    {
        var s = definition.Survival ?? new LevelSurvivalDefinition();
        return new SurvivalMenuEntry
        {
            LevelId = definition.Id,
            NameKey = s.NameKey,
            DisplayName = definition.DisplayName,
            Kind = s.Kind,
            IsEndless = s.IsEndless,
            TerrainStage = s.TerrainStage,
            GameModeIndex = s.GameModeIndex,
            Row = s.MenuRow,
            Col = s.MenuCol,
            IconIndex = s.IconIndex,
            WavesPerStage = s.WavesPerStage,
            FlagsPerStage = s.FlagsPerStage,
            StagesToWin = s.StagesToWin,
        };
    }

    private static IReadOnlyList<LevelDefinition> LoadAll()
    {
        var assembly = typeof(SurvivalCatalog).Assembly;
        var names = assembly.GetManifestResourceNames()
            .Where(name => name.StartsWith(ResourcePrefix, StringComparison.Ordinal) &&
                           name.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
            .OrderBy(name => name, StringComparer.Ordinal)
            .ToArray();
        if (names.Length == 0)
            throw new LevelLoadException(new[]
            {
                new LevelProblem(ResourcePrefix + "*.json", "$", "no embedded survival level resources found"),
            });

        var problems = new List<LevelProblem>();
        var definitions = new List<LevelDefinition>();
        foreach (var name in names)
        {
            using var stream = assembly.GetManifestResourceStream(name);
            if (stream is null)
            {
                problems.Add(new LevelProblem(name, "$", "embedded survival resource stream is null"));
                continue;
            }
            using var reader = new StreamReader(stream);
            var source = EmbeddedSourcePrefix + name[ResourcePrefix.Length..];
            LevelDefinition? definition;
            try
            {
                definition = JsonSerializer.Deserialize<LevelDefinition>(reader.ReadToEnd(), JsonOptions);
            }
            catch (JsonException exception)
            {
                problems.Add(new LevelProblem(source, exception.Path ?? "$", exception.Message));
                continue;
            }
            if (definition is null)
            {
                problems.Add(new LevelProblem(source, "$", "deserialized survival level is null"));
                continue;
            }
            Validate(definition, source, problems);
            definitions.Add(definition);
        }

        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var definition in definitions)
        {
            if (!ids.Add(definition.Id))
                problems.Add(new LevelProblem(EmbeddedSourcePrefix + definition.Id, "$.id", "duplicate survival level id"));
        }
        // The eleven original menu IDs must all exist.
        foreach (var id in AllLevelIds)
        {
            if (!definitions.Any(definition => string.Equals(definition.Id, id, StringComparison.Ordinal)))
                problems.Add(new LevelProblem(EmbeddedSourcePrefix + "*.json", "$.id", $"missing survival level '{id}'"));
        }
        if (problems.Count > 0)
            throw new LevelLoadException(problems);
        return definitions.OrderBy(definition => definition.Index).ToArray();
    }

    private static void Validate(LevelDefinition definition, string source, List<LevelProblem> problems)
    {
        if (definition.Type != "survival" || definition.HandlerId != "survival")
            problems.Add(new LevelProblem(source, "$.handler", "survival level must use handler=survival"));
        if (definition.Survival is not { Enabled: true } s)
        {
            problems.Add(new LevelProblem(source, "$.survival", "survival block is required with enabled=true"));
            return;
        }
        if (!Kinds.Contains(s.Kind, StringComparer.OrdinalIgnoreCase))
            problems.Add(new LevelProblem(source, "$.survival.kind", $"unknown survival kind '{s.Kind}'"));
        if (s.TerrainStage is < 1 or > 5)
            problems.Add(new LevelProblem(source, "$.survival.terrainStage", "terrainStage outside 1..5"));
        if (s.GameModeIndex is < 1 or > 15)
            problems.Add(new LevelProblem(source, "$.survival.gameModeIndex", "gameModeIndex outside 1..15 (original GameMode)"));
        var expectedWaves = s.IsNormal ? 10 : 20;
        if (s.WavesPerStage != expectedWaves)
            problems.Add(new LevelProblem(source, "$.survival.wavesPerStage", $"expected {expectedWaves} for kind {s.Kind}"));
        if (definition.Waves is null || definition.Waves.Count != s.WavesPerStage)
            problems.Add(new LevelProblem(source, "$.waves.count", "waves.count must equal survival.wavesPerStage"));
        if (s.FlagsPerStage != s.WavesPerStage / 10)
            problems.Add(new LevelProblem(source, "$.survival.flagsPerStage", "flagsPerStage must equal wavesPerStage/10"));
        if (s.IsEndless ? s.StagesToWin != 0 : s.StagesToWin != 5)
            problems.Add(new LevelProblem(source, "$.survival.stagesToWin", "stagesToWin must be 5 (normal/hard) or 0 (endless)"));
        if (definition.StartingSun != 50)
            problems.Add(new LevelProblem(source, "$.startingSun", "survival starts at 50 sun (Board::InitLevel else branch)"));
        if (string.IsNullOrWhiteSpace(s.NameKey))
            problems.Add(new LevelProblem(source, "$.survival.nameKey", "survival.nameKey is required"));
        var structure = new List<LevelProblem>();
        LevelValidator.ValidateStructure(definition, source, structure);
        problems.AddRange(structure);
    }

    // ------------------------------------------------------------------
    // Original ChallengeScreen unlock rules (kept for parity/tests; the R165 UI deliberately
    // makes all eleven cells directly selectable because the Adventure unlock chain is not
    // fully playable in one sitting. Runtime records still use these thresholds.)
    // ------------------------------------------------------------------

    /// <summary>ChallengeScreen::MoreTrophiesNeeded (1051) for a Survival-page cell.</summary>
    public static int MoreTrophiesNeededOriginal(SurvivalMenuEntry entry, bool adventureFinished, int pageTrophies)
    {
        var idx = entry.PageIndex;
        if (!adventureFinished)
            return idx < 3 ? 0 : idx == 3 ? 1 : 2;
        if (entry.IsEndless)
            return Math.Max(0, 10 - Math.Max(0, pageTrophies));
        var effective = Math.Max(0, pageTrophies) + 3;
        return idx >= effective ? idx - effective + 1 : 0;
    }

    /// <summary>ChallengeScreen::AccomplishmentsNeeded (1051) for the Survival page.</summary>
    public static int AccomplishmentsNeededOriginal(SurvivalMenuEntry entry, bool adventureFinished, int pageTrophies)
    {
        var needed = MoreTrophiesNeededOriginal(entry, adventureFinished, pageTrophies);
        if (entry.IsEndless && needed <= 3 && pageTrophies < 10 && adventureFinished)
            needed = 1;
        return needed;
    }

    public static bool IsUnlockedOriginal(SurvivalMenuEntry entry, bool adventureFinished, int pageTrophies) =>
        AccomplishmentsNeededOriginal(entry, adventureFinished, pageTrophies) <= 0;

    /// <summary>LawnApp::HasBeatenChallenge for a survival entry: normal ≥5 flags, hard ≥10; endless never.</summary>
    public static bool HasBeatenOriginal(SurvivalMenuEntry entry, int record) =>
        !entry.IsEndless && record >= entry.BeatenFlags;

    /// <summary>LawnApp::GetNumTrophies(SURVIVAL) over the 11 page records (max 10; endless never a trophy).</summary>
    public static int PageTrophies(IReadOnlyDictionary<string, int>? records)
    {
        if (records is null) return 0;
        var total = 0;
        foreach (var entry in Entries)
        {
            if (entry.IsEndless) continue;
            if (records.TryGetValue(entry.LevelId, out var record) && HasBeatenOriginal(entry, record))
                total++;
        }
        return total;
    }
}
