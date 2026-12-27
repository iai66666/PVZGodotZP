using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using PVZGodotZP.Presentation;
using PVZGodotZP.Presentation.Reanim;
using PVZGodotZP.UI.Menus;

namespace PVZGodotZP.UI.Startup;

/// <summary>
/// R167 cooperative title-screen preloader. Builds one deterministic plan from the real bundle
/// (wide art, BMFonts, every images/* art file, localized overlay art, every Ogg sound and every
/// reanim definition) and executes it in short main-thread slices. Progress is exclusively
/// completed plan items / total plan items; the caller polls it and owns the loading bar.
/// </summary>
public sealed class StartupPreloader
{
    private sealed class WorkItem
    {
        public string Kind { get; init; } = "";
        public string Label { get; init; } = "";
        public Func<bool> Run { get; init; } = null!;
    }

    private const double SlowItemLogMs = 24.0;
    private readonly List<WorkItem> _items = new();
    private readonly List<string> _failures = new();
    private readonly Dictionary<string, int> _kindTotal = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, int> _kindDone = new(StringComparer.OrdinalIgnoreCase);
    private readonly Action<string> _log;
    private readonly string _root;
    private readonly ReanimAssetLibrary? _reanim;
    private int _cursor;
    private int _failed;
    private long _pumpCount;
    private double _totalCpuMs;
    private double _totalPumpMs;
    private double _maxItemMs;
    private double _maxPumpMs;
    private string _slowestKind = "-";
    private string _slowestLabel = "-";

    public StartupPreloader(StartupAssets assets, Action<string> log)
    {
        _log = log;
        _root = assets.RootPath;
        _reanim = assets.ReanimLibrary;
        var menu = assets.MenuLayer ?? throw new InvalidOperationException("StartupAssets.MenuLayer missing");
        var planStart = Stopwatch.GetTimestamp();

        foreach (var item in WideItems())
            Add(item);

        var fonts = new List<WorkItem>();
        var fontsRoot = Path.Combine(_root, "fonts");
        if (Directory.Exists(fontsRoot))
        {
            foreach (var file in Directory.EnumerateFiles(fontsRoot, "*.fnt", SearchOption.TopDirectoryOnly)
                         .OrderBy(path => path, StringComparer.OrdinalIgnoreCase))
            {
                var path = file;
                fonts.Add(new WorkItem
                {
                    Kind = "font",
                    Label = Path.GetFileName(path),
                    Run = () => MenuFont.Load(path, menu) != null,
                });
            }
        }

        var images = new List<WorkItem>();
        var imagesRoot = Path.Combine(_root, "images");
        if (Directory.Exists(imagesRoot))
        {
            foreach (var file in EnumerateArt(imagesRoot))
            {
                var path = file;
                var label = Path.GetRelativePath(_root, path).Replace('\\', '/');
                images.Add(new WorkItem
                {
                    Kind = "image",
                    Label = label,
                    Run = () => menu.TextureAbsolute(path) != null,
                });
            }
        }

        var localeArt = new List<WorkItem>();
        var localeRoot = Path.Combine(_root, "locale");
        if (Directory.Exists(localeRoot))
        {
            foreach (var file in EnumerateArt(localeRoot))
            {
                var rel = Path.GetRelativePath(localeRoot, file).Replace('\\', '/');
                var parts = rel.Split('/');
                if (!parts.Any(part => part.Equals("images", StringComparison.OrdinalIgnoreCase) ||
                                       part.Equals("reanim", StringComparison.OrdinalIgnoreCase) ||
                                       part.Equals("menu", StringComparison.OrdinalIgnoreCase)))
                    continue;
                var path = file;
                localeArt.Add(new WorkItem
                {
                    Kind = "locale_art",
                    Label = "locale/" + rel,
                    Run = () => menu.TextureAbsolute(path) != null,
                });
            }
        }

        var audio = new List<WorkItem>();
        var soundsRoot = Path.Combine(_root, "sounds");
        if (Directory.Exists(soundsRoot))
        {
            foreach (var file in Directory.EnumerateFiles(soundsRoot, "*.ogg", SearchOption.AllDirectories)
                         .OrderBy(path => path, StringComparer.OrdinalIgnoreCase))
            {
                var rel = Path.GetRelativePath(soundsRoot, file).Replace('\\', '/');
                // R167: every short/common sound effect is in the plan. Large streaming music
                // cues and layer stems stay with AudioDirector's lazy music loader: one 4 MB
                // Ogg parse alone cost 40-55 ms and is not a \"sound effect\".
                if (rel.StartsWith("bgm/", StringComparison.OrdinalIgnoreCase) ||
                    rel.StartsWith("bgm_layers", StringComparison.OrdinalIgnoreCase) ||
                    new FileInfo(file).Length > 300 * 1024)
                    continue;
                var path = file;
                audio.Add(new WorkItem
                {
                    Kind = "audio",
                    Label = "sounds/" + rel,
                    Run = () => AssetCache.LoadAudioCached(path) != null,
                });
            }
        }

        // Every sanded reanim image is its own small task. This is the key to keeping the UI
        // responsive: previously attaching one large definition decoded/processed all of its
        // textures in a single 40-90 ms main-thread call.
        var reanimTextures = new List<WorkItem>();
        var reanimTexturesRoot = Path.Combine(_root, "reanim", "textures");
        if (_reanim != null && Directory.Exists(reanimTexturesRoot))
        {
            foreach (var file in EnumerateArt(reanimTexturesRoot))
            {
                var path = file;
                reanimTextures.Add(new WorkItem
                {
                    Kind = "reanim_tex",
                    Label = Path.GetRelativePath(_root, path).Replace('\\', '/'),
                    Run = () => _reanim.PreloadTextureFile(path),
                });
            }
        }

        var reanims = new List<WorkItem>();
        foreach (var name in ReanimNames())
        {
            var definitionName = name;
            reanims.Add(new WorkItem
            {
                Kind = "reanim",
                Label = definitionName,
                Run = () => { var definition = _reanim?.LoadDefinition(definitionName); return definition != null; },
            });
        }

        // Interleave the large categories: progress then reflects the real bundle throughout
        // instead of sitting at "all art done, all animations still pending". Reanim JSON
        // expansion runs after the texture pass, so AttachImages is then a cache-only lookup.
        var pools = new[] { fonts, images, localeArt, audio, reanimTextures };
        var cursors = new int[pools.Length];
        var remaining = true;
        while (remaining)
        {
            remaining = false;
            for (var pool = 0; pool < pools.Length; pool++)
            {
                if (cursors[pool] >= pools[pool].Count)
                    continue;
                Add(pools[pool][cursors[pool]++]);
                remaining = true;
            }
        }
        foreach (var item in reanims)
            Add(item);

        var planMs = MsSince(planStart);
        _log($"preload_plan total={_items.Count} " + string.Join(" ", _kindTotal.OrderBy(pair => pair.Key)
            .Select(pair => $"{pair.Key}={pair.Value}")) + $" plan_ms={F(planMs)}");
    }

    public int Total => _items.Count;
    public int Completed => _cursor;
    public int Loaded => _cursor - _failed;
    public int Failed => _failed;
    public bool IsComplete => _cursor >= _items.Count;
    public bool IsStarted => _cursor > 0;
    public float Progress => _items.Count == 0 ? 1f : _cursor / (float)_items.Count;
    public double TotalCpuMs => _totalCpuMs;
    public double TotalPumpMs => _totalPumpMs;
    public double MaxItemMs => _maxItemMs;
    public double MaxPumpMs => _maxPumpMs;
    public string SlowestKind => _slowestKind;
    public string SlowestLabel => _slowestLabel;
    public long PumpCount => _pumpCount;
    public IReadOnlyList<string> Failures => _failures;

    public string KindSummary => string.Join(" ", _kindTotal.OrderBy(pair => pair.Key)
        .Select(pair => $"{pair.Key}={_kindDone[pair.Key]}/{pair.Value}"));

    /// <summary>Runs plan items until the wall-clock budget is reached (always at least one if work remains).</summary>
    public int Pump(double budgetMs)
    {
        if (IsComplete)
            return 0;
        var pumpStart = Stopwatch.GetTimestamp();
        var ran = 0;
        while (!IsComplete)
        {
            if (ran > 0 && MsSince(pumpStart) >= budgetMs)
                break;
            RunNext();
            ran++;
            if (MsSince(pumpStart) >= budgetMs)
                break;
        }
        var pumpMs = MsSince(pumpStart);
        _totalPumpMs += pumpMs;
        if (pumpMs > _maxPumpMs) _maxPumpMs = pumpMs;
        _pumpCount++;
        return ran;
    }

    private void RunNext()
    {
        var item = _items[_cursor++];
        _kindDone.TryGetValue(item.Kind, out var done);
        _kindDone[item.Kind] = done + 1;
        var itemStart = Stopwatch.GetTimestamp();
        var ok = false;
        string? error = null;
        try
        {
            ok = item.Run();
            if (!ok) error = "loader returned false";
        }
        catch (Exception exception)
        {
            error = exception.GetType().Name + ": " + exception.Message;
        }
        var itemMs = MsSince(itemStart);
        _totalCpuMs += itemMs;
        if (itemMs > _maxItemMs)
        {
            _maxItemMs = itemMs;
            _slowestKind = item.Kind;
            _slowestLabel = item.Label;
        }
        if (!ok)
        {
            _failed++;
            var failure = $"{item.Kind}:{item.Label}: {error}";
            _failures.Add(failure);
            _log($"preload_item_failed kind={item.Kind} label={item.Label} ms={F(itemMs)} error={error}");
        }
        if (itemMs >= SlowItemLogMs)
            _log($"preload_slow kind={item.Kind} label={item.Label} ms={F(itemMs)}");
        if (_cursor == _items.Count)
        {
            _log($"preload_items_done total={Total} loaded={Loaded} failed={Failed} cpu_ms={F(_totalCpuMs)} " +
                 $"pump_wall_ms={F(_totalPumpMs)} max_item_ms={F(_maxItemMs)} slowest={_slowestKind}:{_slowestLabel} " +
                 $"templates={ReanimAssetLibrary.CachedTemplateCount} template_hits={ReanimAssetLibrary.TemplateCacheHits} " +
                 $"templates_parsed={ReanimAssetLibrary.TemplateCacheMisses} raw_tex={AssetCache.RawTextureCount} " +
                 $"reanim_tex={AssetCache.ReanimTextureCount} fonts={AssetCache.FontCount} audio={AssetCache.AudioCount}");
        }
    }

    private void Add(WorkItem item)
    {
        _items.Add(item);
        _kindTotal.TryGetValue(item.Kind, out var count);
        _kindTotal[item.Kind] = count + 1;
    }

    private static IEnumerable<string> EnumerateArt(string root) =>
        Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories)
            .Where(IsArtFile)
            .OrderBy(path => path, StringComparer.OrdinalIgnoreCase);

    private static bool IsArtFile(string path)
    {
        var extension = Path.GetExtension(path);
        return extension.Equals(".png", StringComparison.OrdinalIgnoreCase) ||
               extension.Equals(".jpg", StringComparison.OrdinalIgnoreCase) ||
               extension.Equals(".jpeg", StringComparison.OrdinalIgnoreCase);
    }

    private IEnumerable<WorkItem> WideItems()
    {
        yield return Wide("title/titlescreen.jpg", () => WidescreenArt.TitleBackground() != null);
        yield return Wide("main_menu/selectorscreen_bg.png", () => WidescreenArt.MainMenuSky() != null);
        yield return Wide("main_menu/selectorscreen_bg_left.png", () => WidescreenArt.MainMenuLeft() != null);
        yield return Wide("main_menu/selectorscreen_bg_right.png", () => WidescreenArt.MainMenuRight() != null);
        yield return Wide("store/store_background.png", () => WidescreenArt.StoreBackground(false) != null);
        yield return Wide("store/store_backgroundnight.png", () => WidescreenArt.StoreBackground(true) != null);
        yield return Wide("store/store_car.png", () => WidescreenArt.StoreCarDay() != null);
        yield return Wide("store/store_car_night.png", () => WidescreenArt.StoreCarNight() != null);
        yield return Wide("store/store_carclosed.png", () => WidescreenArt.StoreCarClosedDay() != null);
        yield return Wide("store/store_carclosed_night.png", () => WidescreenArt.StoreCarClosedNight() != null);
    }

    private static WorkItem Wide(string label, Func<bool> run) => new()
    {
        Kind = "wide",
        Label = label,
        Run = run,
    };

    /// <summary>Manifest aliases plus every remaining JSON stem: every definition file is covered.</summary>
    private IEnumerable<string> ReanimNames()
    {
        var names = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var manifest = Path.Combine(_root, "reanim", "manifest.json");
        if (File.Exists(manifest))
        {
            try
            {
                using var doc = JsonDocument.Parse(File.ReadAllText(manifest));
                if (doc.RootElement.TryGetProperty("characters", out var characters) &&
                    characters.ValueKind == JsonValueKind.Array)
                {
                    foreach (var character in characters.EnumerateArray())
                    {
                        if (character.TryGetProperty("name", out var nameElement) &&
                            nameElement.ValueKind == JsonValueKind.String)
                        {
                            var name = nameElement.GetString();
                            if (!string.IsNullOrWhiteSpace(name) && seen.Add(name))
                                names.Add(name);
                        }
                    }
                }
            }
            catch (Exception exception)
            {
                _log($"preload_manifest_warning path={manifest} error={exception.Message}");
            }
        }
        var jsonRoot = Path.Combine(_root, "reanim", "json");
        if (Directory.Exists(jsonRoot))
        {
            foreach (var file in Directory.EnumerateFiles(jsonRoot, "*.json", SearchOption.TopDirectoryOnly)
                         .OrderBy(path => path, StringComparer.OrdinalIgnoreCase))
            {
                var stem = Path.GetFileNameWithoutExtension(file);
                if (seen.Add(stem))
                    names.Add(stem);
            }
        }
        return names;
    }

    private static double MsSince(long startTimestamp) =>
        (Stopwatch.GetTimestamp() - startTimestamp) * 1000.0 / Stopwatch.Frequency;

    private static string F(double value) => value.ToString("0.0", CultureInfo.InvariantCulture);
}

