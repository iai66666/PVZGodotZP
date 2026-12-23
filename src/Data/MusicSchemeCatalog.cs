using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace PVZGodotZP.Data;

/// <summary>r60: scheme2 burst timings and jump rules (GOTY Music::UpdateMusicBurst night branch).</summary>
public sealed class MusicBurstSpec
{
    public int StartZombies { get; init; }
    public int StopZombies { get; init; }
    public int HugeTicks { get; init; }
    public int OnMinTicks { get; init; }
    public int MainFadeOutTicks { get; init; }
    public int FinishTicks { get; init; }
    public int DrumsFadeTicks { get; init; }
    public int MainFadeInTicks { get; init; }
    public int JumpEvenOrder { get; init; }
    public int JumpOddOrder { get; init; }
}

/// <summary>A rendered tracker-order region (file starts at Orders[0], each order lasts OrderSeconds).</summary>
public sealed class MusicOrderMap
{
    public int[] Orders { get; init; } = Array.Empty<int>();
    public double OrderSeconds { get; init; }
    public int LoopOrder { get; init; }

    [JsonIgnore] public double TotalSeconds => Orders.Length * OrderSeconds;
    [JsonIgnore] public double LoopOffsetSeconds => OffsetOfOrderSeconds(LoopOrder);

    public bool Contains(int order) => Array.IndexOf(Orders, order) >= 0;

    public double OffsetOfOrderSeconds(int order)
    {
        var index = Array.IndexOf(Orders, order);
        return index < 0 ? -1d : index * OrderSeconds;
    }

    /// <summary>Maps a playback position (including positions that kept counting past the loop) to its module order.</summary>
    public int ResolveOrder(double positionSeconds)
    {
        if (Orders.Length == 0 || OrderSeconds <= 0d) return -1;
        var total = TotalSeconds;
        var seconds = double.IsFinite(positionSeconds) ? positionSeconds : 0d;
        if (seconds < 0d) seconds = 0d;
        if (seconds >= total) seconds %= total;
        var index = (int)Math.Floor(seconds / OrderSeconds);
        if (index < 0) index = 0;
        if (index >= Orders.Length) index = Orders.Length - 1;
        return Orders[index];
    }
}

public sealed class MusicStemScheme
{
    public string Name { get; init; } = string.Empty;
    public string File { get; init; } = string.Empty;
    public MusicOrderMap? OrderJump { get; init; }
}

public sealed class MusicTuneScheme
{
    public string Track { get; init; } = string.Empty;
    public string Tune { get; init; } = string.Empty;
    public int Scheme { get; init; }
    public string LayerDirectory { get; init; } = string.Empty;
    public string MainFile { get; init; } = "melody.ogg";
    public string MainLayer { get; init; } = "melody";
    /// <summary>r118 scheme1 optional measured 32-row marks (seconds from tune start, last = loop length).</summary>
    public double[]? BurstMarksSeconds { get; init; }
    public MusicOrderMap? MainOrder { get; init; }
    /// <summary>Catalogued main-stem loop start in seconds (r141 FOG: 2.184126984, the order125→126 boundary).</summary>
    public double? LoopOffsetSeconds { get; init; }
    public List<MusicStemScheme> Stems { get; init; } = new();
    public MusicBurstSpec? Burst { get; init; }

    public MusicStemScheme? FindStem(string name) =>
        Stems.FirstOrDefault(s => string.Equals(s.Name, name, StringComparison.OrdinalIgnoreCase));
}

/// <summary>
/// r60: per-tune playback/burst scheme table loaded from embedded music_schemes.json.
/// AudioDirector selects its burst algorithm from the tune entry's Scheme; production code
/// never chooses a scheme from a level id or a plant id.
/// </summary>
public sealed class MusicSchemeCatalog
{
    public const int SupportedSchemaVersion = 1;
    private const string ResourceName = "PVZGodotZP.Data.music_schemes.json";
    private static readonly Lazy<MusicSchemeCatalog> Shared = new(LoadEmbedded, LazyThreadSafetyMode.ExecutionAndPublication);

    public IReadOnlyList<MusicTuneScheme> Tunes { get; }

    private MusicSchemeCatalog(IReadOnlyList<MusicTuneScheme> tunes) => Tunes = tunes;

    public static MusicSchemeCatalog Default => Shared.Value;

    /// <summary>Finds a tune by its track name, also accepting AudioDirector's '&lt;track&gt;_layers' state id.</summary>
    public static MusicTuneScheme? FindByTrack(string? track)
    {
        if (string.IsNullOrWhiteSpace(track)) return null;
        var key = track.Trim();
        if (key.EndsWith("_layers", StringComparison.OrdinalIgnoreCase))
            key = key[..^"_layers".Length];
        return Default.Tunes.FirstOrDefault(t => string.Equals(t.Track, key, StringComparison.OrdinalIgnoreCase));
    }

    private static MusicSchemeCatalog LoadEmbedded()
    {
        var assembly = typeof(MusicSchemeCatalog).Assembly;
        using var stream = assembly.GetManifestResourceStream(ResourceName)
            ?? throw new InvalidDataException($"music scheme data resource missing: {ResourceName}");
        using var reader = new StreamReader(stream);
        var file = JsonSerializer.Deserialize<MusicSchemeFile>(reader.ReadToEnd(), new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true,
            ReadCommentHandling = JsonCommentHandling.Skip,
            AllowTrailingCommas = true,
        }) ?? throw new InvalidDataException("music scheme data is empty");
        var errors = Validate(file);
        if (errors.Count > 0)
            throw new InvalidDataException("music scheme data invalid: " + string.Join("; ", errors));
        return new MusicSchemeCatalog(file.Tunes!);
    }

    private static List<string> Validate(MusicSchemeFile file)
    {
        var errors = new List<string>();
        if (file.SchemaVersion != SupportedSchemaVersion)
            errors.Add($"schemaVersion {file.SchemaVersion} != {SupportedSchemaVersion}");
        if (file.Tunes is not { Count: > 0 })
        {
            errors.Add("tunes is empty");
            return errors;
        }
        var tracks = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var tune in file.Tunes)
        {
            var p = string.IsNullOrWhiteSpace(tune.Track) ? "<empty>" : tune.Track;
            if (string.IsNullOrWhiteSpace(tune.Track)) errors.Add("track is empty");
            else if (!tracks.Add(tune.Track)) errors.Add($"duplicate track {tune.Track}");
            if (string.IsNullOrWhiteSpace(tune.Tune)) errors.Add($"{p}: tune is empty");
            if (tune.Scheme is not (1 or 2)) errors.Add($"{p}: unsupported scheme {tune.Scheme}");
            if (string.IsNullOrWhiteSpace(tune.LayerDirectory)) errors.Add($"{p}: layerDirectory is empty");
            if (string.IsNullOrWhiteSpace(tune.MainFile)) errors.Add($"{p}: mainFile is empty");
            if (string.IsNullOrWhiteSpace(tune.MainLayer)) errors.Add($"{p}: mainLayer is empty");
            if (tune.Stems is not { Count: > 0 }) errors.Add($"{p}: stems is empty");
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var stem in tune.Stems ?? new List<MusicStemScheme>())
            {
                if (string.IsNullOrWhiteSpace(stem.Name)) errors.Add($"{p}: stem name is empty");
                else if (!names.Add(stem.Name)) errors.Add($"{p}: duplicate stem {stem.Name}");
                if (string.IsNullOrWhiteSpace(stem.File)) errors.Add($"{p}/{stem.Name}: file is empty");
                if (stem.OrderJump != null) ValidateOrderMap(errors, $"{p}/{stem.Name}.orderJump", stem.OrderJump);
            }
            if (tune.MainOrder != null) ValidateOrderMap(errors, $"{p}.mainOrder", tune.MainOrder);
            if (tune.BurstMarksSeconds != null)
                ValidateBurstMarks(errors, $"{p}.burstMarksSeconds", tune.BurstMarksSeconds);
            if (tune.LoopOffsetSeconds is double catalogLoop && (!double.IsFinite(catalogLoop) || catalogLoop < 0d))
                errors.Add($"{p}.loopOffsetSeconds must be finite and >= 0");
            if (tune.Scheme == 2)
            {
                if (tune.MainOrder == null) errors.Add($"{p}: scheme2 requires mainOrder");
                var b = tune.Burst;
                if (b == null) { errors.Add($"{p}: scheme2 requires burst timings"); continue; }
                if (b.StartZombies <= 0) errors.Add($"{p}: burst.startZombies must be > 0");
                if (b.StopZombies < 0 || b.StopZombies >= b.StartZombies) errors.Add($"{p}: burst.stopZombies must be in [0,startZombies)");
                if (b.HugeTicks < 0) errors.Add($"{p}: burst.hugeTicks must be >= 0");
                if (b.OnMinTicks <= 0) errors.Add($"{p}: burst.onMinTicks must be > 0");
                if (b.MainFadeOutTicks <= 0) errors.Add($"{p}: burst.mainFadeOutTicks must be > 0");
                if (b.FinishTicks <= 0) errors.Add($"{p}: burst.finishTicks must be > 0");
                if (b.DrumsFadeTicks <= 0) errors.Add($"{p}: burst.drumsFadeTicks must be > 0");
                if (b.MainFadeInTicks <= 0) errors.Add($"{p}: burst.mainFadeInTicks must be > 0");
                if (b.DrumsFadeTicks > b.FinishTicks) errors.Add($"{p}: burst.drumsFadeTicks must not exceed finishTicks");
                if (b.MainFadeInTicks > b.FinishTicks) errors.Add($"{p}: burst.mainFadeInTicks must not exceed finishTicks");
                var maps = (tune.Stems ?? new List<MusicStemScheme>()).Where(s => s.OrderJump != null).Select(s => s.OrderJump!).ToList();
                if (maps.Count == 0) errors.Add($"{p}: scheme2 requires a stem with orderJump");
                if (!maps.Any(m => m.Contains(b.JumpEvenOrder))) errors.Add($"{p}: jumpEvenOrder {b.JumpEvenOrder} is not in any stem orderJump map");
                if (!maps.Any(m => m.Contains(b.JumpOddOrder))) errors.Add($"{p}: jumpOddOrder {b.JumpOddOrder} is not in any stem orderJump map");
            }
        }
        return errors;
    }

    private static void ValidateBurstMarks(List<string> errors, string path, double[] marks)
    {
        if (marks.Length < 2) { errors.Add($"{path} needs at least two entries"); return; }
        if (marks[0] != 0d) errors.Add($"{path}[0] must be 0");
        for (var i = 1; i < marks.Length; i++)
        {
            if (!double.IsFinite(marks[i]) || marks[i] <= marks[i - 1])
            {
                errors.Add($"{path} must be strictly increasing and finite at [{i}]");
                return;
            }
        }
    }

    private static void ValidateOrderMap(List<string> errors, string path, MusicOrderMap map)
    {
        if (map.Orders is not { Length: > 0 }) { errors.Add($"{path}.orders is empty"); return; }
        if (map.OrderSeconds <= 0d || !double.IsFinite(map.OrderSeconds)) errors.Add($"{path}.orderSeconds must be > 0");
        if (!map.Contains(map.LoopOrder)) errors.Add($"{path}.loopOrder {map.LoopOrder} is not in orders");
        if (map.Orders.Distinct().Count() != map.Orders.Length) errors.Add($"{path}.orders contains duplicates");
        var loopOffset = map.OffsetOfOrderSeconds(map.LoopOrder);
        if (loopOffset < 0d || loopOffset >= map.TotalSeconds) errors.Add($"{path}.loopOrder offset is outside the stem");
    }

    private sealed class MusicSchemeFile
    {
        public int SchemaVersion { get; init; }
        public List<MusicTuneScheme>? Tunes { get; init; }
    }
}

