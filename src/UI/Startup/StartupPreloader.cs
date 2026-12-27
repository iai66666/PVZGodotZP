using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using Godot;
using PVZGodotZP.Presentation;
using PVZGodotZP.Presentation.Reanim;
using PVZGodotZP.UI.Menus;

namespace PVZGodotZP.UI.Startup;

/// <summary>
/// v1.0.3 cooperative title-screen preloader.
///
/// Scope is directory based (no per-file manifest): every runtime art file below the
/// startup bundle, all BMFonts, all non-BGM Ogg effects, every reanim texture and every
/// reanim JSON definition, plus every art file in the optional widescreen layer. New
/// files dropped into those folders are picked up automatically on the next launch.
///
/// Pure CPU work (PNG/JPG decode, reanim alpha repair/sanding, Ogg parsing and JSON
/// expansion) runs on bounded, below-normal-priority worker threads. The game thread
/// only uploads prepared textures, publishes finished resources into AssetCache and
/// attaches preloaded reanim views in short slices. Progress is exclusively committed
/// plan items / total plan items; the caller still owns the loading bar and its
/// grass/threshold-driven sprouts.
/// </summary>
public sealed class StartupPreloader
{
    private sealed class ImagePayload
    {
        public Image Image = null!;
        public string LoadPath = "";
    }

    private sealed class AudioPayload
    {
        public AudioStream Stream = null!;
        public string FullPath = "";
    }

    private sealed class FontPayload
    {
        public Image Image = null!;
        public string PagePath = "";
        public string PageLoadPath = "";
    }

    private sealed class DefinitionPayload
    {
        public ReanimDefinition Template = null!;
        public ReanimDefinition? Attached;
        public List<string> Warnings = new();
    }

    private sealed class WorkItem
    {
        public string Kind = "";
        public string Label = "";
        public Func<object?>? Prepare;
        public Func<object?, bool>? Commit;
        public object? Payload;
        public string? Error;
        public bool WorkerSucceeded;
        public bool HoldsResultSlot;
        public bool RequiresAttach;
        public ManualResetEventSlim? ParsedGate;
        public double WorkerMs;
        public double MainMs;
        public int State; // 0 = parsing/loading, 1 = asset ready, 2 = attached definition ready, 3 = committed
    }

    private const double SlowItemLogMs = 24.0;
    private const int MaxSlowItemsLogged = 8;

    private readonly List<WorkItem> _items = new();
    private readonly List<string> _failures = new();
    private readonly List<string> _preloadWarnings = new();
    private readonly List<(string Kind, string Label, double WorkerMs, double MainMs, double TotalMs)> _slowItems = new();
    private readonly Dictionary<string, int> _kindTotal = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, int> _kindDone = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, double> _kindMs = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, double> _kindWorkerMs = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, double> _kindMainMs = new(StringComparer.OrdinalIgnoreCase);
    private readonly BlockingCollection<WorkItem> _assetQueue = new(new ConcurrentQueue<WorkItem>());
    private readonly BlockingCollection<WorkItem> _definitionQueue = new(new ConcurrentQueue<WorkItem>());
    private readonly List<WorkItem> _definitionItems = new();
    private readonly ManualResetEventSlim _reanimTexturesReady = new(false);
    private readonly Action<string> _log;
    private readonly string _root;
    private readonly ReanimAssetLibrary? _reanim;
    private SemaphoreSlim? _resultSlots;
    private int _workersAlive;
    private int _assetWorkerCount;
    private int _definitionWorkerCount;
    private int _attachWorkerCount;
    private int _reanimTextureTotal;
    private int _reanimTextureCommitted;
    private int _resultSlotCount;
    private int _completed;
    private int _failed;
    private bool _doneLogged;
    private long _pumpCount;
    private double _totalCpuMs;
    private double _totalWorkerMs;
    private double _totalMainMs;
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

        // Widescreen: the entire optional layer is the plan. WidescreenArt still validates
        // its documented dimensions on first use, after reusing the shared raw texture.
        var wide = new List<WorkItem>();
        var wideRoot = WidescreenArt.RootPath;
        if (Directory.Exists(wideRoot))
        {
            foreach (var file in EnumerateArt(wideRoot))
            {
                var original = Path.GetFullPath(file);
                var label = Path.GetRelativePath(wideRoot, original).Replace('\\', '/');
                if (AssetCache.TryGetTexture(original, out _))
                {
                    wide.Add(ReadyItem("wide", label));
                    continue;
                }
                var captured = original;
                wide.Add(new WorkItem
                {
                    Kind = "wide",
                    Label = label,
                    Prepare = () => DecodeImage(captured),
                    Commit = payload => CommitWideImage((ImagePayload)payload!, captured),
                });
            }
        }

        // BMFont: every .fnt in the bundle, including localized faces. Decode each page PNG on
        // a worker, publish it to the raw cache, then let MenuFont.Load parse the cheap metrics.
        var fonts = new List<WorkItem>();
        foreach (var file in Directory.EnumerateFiles(_root, "*.fnt", SearchOption.AllDirectories)
                     .OrderBy(path => path, StringComparer.OrdinalIgnoreCase))
        {
            var path = file;
            var label = Path.GetRelativePath(_root, path).Replace('\\', '/');
            if (AssetCache.TryGetFont(path, out _))
            {
                fonts.Add(ReadyItem("font", label));
                continue;
            }
            var pagePath = MenuFont.FindPagePath(path);
            if (string.IsNullOrEmpty(pagePath))
            {
                fonts.Add(new WorkItem { Kind = "font", Label = label, State = 1, WorkerSucceeded = true,
                    Commit = _ => MenuFont.Load(path, menu) != null });
                continue;
            }
            var pageLoadPath = HdTexturePack.ResolveUnderIfEnabled(menu.HdTexturesEnabled, _root, pagePath) ?? pagePath;
            if (AssetCache.TryGetTexture(pageLoadPath, out _))
            {
                fonts.Add(new WorkItem { Kind = "font", Label = label, State = 1, WorkerSucceeded = true,
                    Commit = _ => MenuFont.Load(path, menu) != null });
                continue;
            }
            var capturedFont = path;
            var capturedPage = pagePath;
            var capturedPageLoad = pageLoadPath;
            fonts.Add(new WorkItem
            {
                Kind = "font",
                Label = label,
                Prepare = () => PrepareFont(capturedPage, capturedPageLoad),
                Commit = payload => CommitFont(menu, capturedFont, capturedPage, (FontPayload?)payload),
            });
        }

        // Main UI art: root-level title/menu assets + images/** including images/particles.
        // Only the folders owned by another loader (fonts/reanim/sounds/locale) and clearly
        // non-runtime preview/reference material are reserved; unknown new runtime folders
        // below startup_slice are therefore included automatically.
        var images = RawImageItems(menu, "image", EnumerateUiArt(_root), registerHotSwap: true);

        // Localized runtime art: images/reanim/menu below any locale, but not localized font
        // pages/previews or background-reference source material. Any new locale folder with
        // runtime art is included by the same rule.
        var localeArt = new List<WorkItem>();
        var localeRoot = Path.Combine(_root, "locale");
        if (Directory.Exists(localeRoot))
            localeArt = RawImageItems(menu, "locale_art", EnumerateLocaleArt(localeRoot), registerHotSwap: true, localeRoot);

        // Audio: all Ogg effects under sounds/** except the dedicated streaming BGM/stem
        // directories (bgm*, whose long music cues are owned by AudioDirector). Root/menu
        // effects are all included, without the old per-file 300 KiB cutoff.
        var audio = new List<WorkItem>();
        var soundsRoot = Path.Combine(_root, "sounds");
        if (Directory.Exists(soundsRoot))
        {
            foreach (var file in Directory.EnumerateFiles(soundsRoot, "*.ogg", SearchOption.AllDirectories)
                         .OrderBy(path => path, StringComparer.OrdinalIgnoreCase))
            {
                var rel = Path.GetRelativePath(soundsRoot, file).Replace('\\', '/');
                if (IsStreamingMusicDirectory(rel))
                    continue;
                var full = Path.GetFullPath(file);
                var label = "sounds/" + rel;
                if (AssetCache.TryGetAudio(full, out _))
                {
                    audio.Add(ReadyItem("audio", label));
                    continue;
                }
                var captured = full;
                audio.Add(new WorkItem
                {
                    Kind = "audio",
                    Label = label,
                    Prepare = () => LoadAudioPayload(captured),
                    Commit = payload => CommitAudio((AudioPayload)payload!),
                });
            }
        }

        // All reanim texture art, fully sanded/alpha repaired by a worker. With HD active
        // the plan resolves to the active mirror path exactly as TryAttachImage does.
        var reanimTextures = new List<WorkItem>();
        var reanimTexturesRoot = Path.Combine(_root, "reanim");
        var library = _reanim;
        if (library != null && Directory.Exists(reanimTexturesRoot))
        {
            foreach (var file in EnumerateArt(reanimTexturesRoot))
            {
                var original = Path.GetFullPath(file);
                var loadPath = library.ResolveTextureLoadPath(original);
                var label = Path.GetRelativePath(_root, original).Replace('\\', '/');
                if (AssetCache.TryGetReanimTexture(loadPath, out _))
                {
                    reanimTextures.Add(ReadyItem("reanim_tex", label));
                    continue;
                }
                var capturedOriginal = original;
                var capturedLoad = loadPath;
                reanimTextures.Add(new WorkItem
                {
                    Kind = "reanim_tex",
                    Label = label,
                    Prepare = () => library.PrepareTexturePayload(capturedOriginal, capturedLoad),
                    Commit = payload => library.CommitTexturePayload((ReanimAssetLibrary.PreparedReanimTexture)payload!),
                });
            }
        }

        // One plan item per definition. JSON expansion runs on definition workers; after all
        // reanim textures are committed, a background attach phase binds them to each view.
        var reanims = new List<WorkItem>();
        foreach (var name in ReanimNames())
        {
            var definitionName = name;
            var capturedLibrary = _reanim;
            if (capturedLibrary == null)
            {
                reanims.Add(new WorkItem
                {
                    Kind = "reanim",
                    Label = definitionName,
                    State = 1,
                    Error = "reanim library unavailable",
                });
                continue;
            }
            reanims.Add(new WorkItem
            {
                Kind = "reanim",
                Label = definitionName,
                RequiresAttach = true,
                ParsedGate = new ManualResetEventSlim(false),
                Prepare = () => PrepareDefinition(capturedLibrary, definitionName),
                Commit = payload => CommitDefinition(definitionName, (DefinitionPayload)payload!),
            });
        }

        // Keep the original interleaving: the bar advances through real assets across every
        // category rather than sitting at "all UI done, animations still pending".
        foreach (var item in wide)
            Add(item);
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
        foreach (var item in _items)
            if (item.Kind == "reanim_tex")
                _reanimTextureTotal++;

        var planMs = MsSince(planStart);
        _log($"preload_plan total={_items.Count} " + string.Join(" ", _kindTotal.OrderBy(pair => pair.Key)
            .Select(pair => $"{pair.Key}={pair.Value}")) + $" plan_ms={F(planMs)}");
        StartWorkers();
    }

    public int Total => _items.Count;
    public int Completed => _completed;
    public int Loaded => _completed - _failed;
    public int Failed => _failed;
    public bool IsComplete => _completed >= _items.Count;
    public bool IsStarted => _completed > 0;
    public float Progress => _items.Count == 0 ? 1f : _completed / (float)_items.Count;
    /// <summary>Worker + main-thread commit time summed over committed items (baseline cpu_ms equivalent).</summary>
    public double TotalCpuMs => _totalCpuMs;
    public double TotalWorkerMs => _totalWorkerMs;
    public double TotalMainCommitMs => _totalMainMs;
    public double TotalPumpMs => _totalPumpMs;
    public double MaxItemMs => _maxItemMs;
    public double MaxPumpMs => _maxPumpMs;
    public string SlowestKind => _slowestKind;
    public string SlowestLabel => _slowestLabel;
    public long PumpCount => _pumpCount;
    public int AssetWorkerCount => _assetWorkerCount;
    public int DefinitionWorkerCount => _definitionWorkerCount;
    public int ResultSlotCount => _resultSlotCount;
    public IReadOnlyList<string> Failures => _failures;

    public string KindSummary => string.Join(" ", _kindTotal.OrderBy(pair => pair.Key)
        .Select(pair => $"{pair.Key}={_kindDone[pair.Key]}/{pair.Value}"));

    /// <summary>Runs ready plan commits until the wall-clock budget is reached (always at least one if a result is ready).</summary>
    public int Pump(double budgetMs)
    {
        if (IsComplete)
            return 0;
        var pumpStart = Stopwatch.GetTimestamp();
        var ran = 0;
        while (true)
        {
            var pass = 0;
            for (var i = 0; i < _items.Count; i++)
            {
                if (IsComplete)
                    break;
                var item = _items[i];
                var readyState = item.RequiresAttach ? 2 : 1;
                if (Volatile.Read(ref item.State) != readyState)
                    continue;
                if (ran > 0 && MsSince(pumpStart) >= budgetMs)
                    goto Finish;
                CommitReady(item);
                ran++;
                pass++;
                if (MsSince(pumpStart) >= budgetMs)
                    goto Finish;
            }
            if (pass == 0)
                break;
        }
    Finish:
        var pumpMs = MsSince(pumpStart);
        _totalPumpMs += pumpMs;
        if (pumpMs > _maxPumpMs) _maxPumpMs = pumpMs;
        _pumpCount++;
        if (IsComplete && !_doneLogged)
            LogCompletion();
        return ran;
    }

    private void CommitReady(WorkItem item)
    {
        var mainStart = Stopwatch.GetTimestamp();
        var ok = false;
        var error = item.Error;
        try
        {
            if (item.WorkerSucceeded)
            {
                if (item.Commit != null)
                {
                    ok = item.Commit(item.Payload);
                    if (!ok) error ??= "loader returned false";
                }
                else
                {
                    ok = true;
                }
            }
        }
        catch (Exception exception)
        {
            ok = false;
            error = exception.GetType().Name + ": " + exception.Message;
        }
        var mainMs = MsSince(mainStart);
        item.MainMs = mainMs;
        item.Payload = null;
        Volatile.Write(ref item.State, 3);
        if (item.HoldsResultSlot)
            _resultSlots?.Release();
        _completed++;
        if (item.Kind == "reanim_tex")
        {
            _reanimTextureCommitted++;
            if (_reanimTextureCommitted >= _reanimTextureTotal)
                _reanimTexturesReady.Set();
        }
        _kindDone.TryGetValue(item.Kind, out var done);
        _kindDone[item.Kind] = done + 1;

        var totalMs = item.WorkerMs + mainMs;
        _totalWorkerMs += item.WorkerMs;
        _totalMainMs += mainMs;
        _totalCpuMs += totalMs;
        _kindMs.TryGetValue(item.Kind, out var kindMs);
        _kindMs[item.Kind] = kindMs + totalMs;
        _kindWorkerMs.TryGetValue(item.Kind, out var kindWorkerMs);
        _kindWorkerMs[item.Kind] = kindWorkerMs + item.WorkerMs;
        _kindMainMs.TryGetValue(item.Kind, out var kindMainMs);
        _kindMainMs[item.Kind] = kindMainMs + mainMs;

        if (totalMs > _maxItemMs)
        {
            _maxItemMs = totalMs;
            _slowestKind = item.Kind;
            _slowestLabel = item.Label;
        }
        if (totalMs >= SlowItemLogMs)
            _slowItems.Add((item.Kind, item.Label, item.WorkerMs, mainMs, totalMs));
        if (!ok)
        {
            _failed++;
            var failure = $"{item.Kind}:{item.Label}: {error ?? "loader returned false"}";
            _failures.Add(failure);
            _log($"preload_item_failed kind={item.Kind} label={item.Label} worker_ms={F(item.WorkerMs)} main_ms={F(mainMs)} error={error}");
        }
    }

    private void LogCompletion()
    {
        _doneLogged = true;
        _log("preload_kind_cpu " + string.Join(" ", _kindTotal.OrderBy(pair => pair.Key)
            .Select(pair => $"{pair.Key}={F(_kindMs.GetValueOrDefault(pair.Key))}")));
        _log("preload_kind_worker " + string.Join(" ", _kindTotal.OrderBy(pair => pair.Key)
            .Select(pair => $"{pair.Key}={F(_kindWorkerMs.GetValueOrDefault(pair.Key))}")));
        _log("preload_kind_main " + string.Join(" ", _kindTotal.OrderBy(pair => pair.Key)
            .Select(pair => $"{pair.Key}={F(_kindMainMs.GetValueOrDefault(pair.Key))}")));
        _log($"preload_items_done total={Total} loaded={Loaded} failed={Failed} cpu_ms={F(_totalCpuMs)} " +
             $"worker_ms={F(_totalWorkerMs)} main_commit_ms={F(_totalMainMs)} pump_wall_ms={F(_totalPumpMs)} " +
             $"max_item_ms={F(_maxItemMs)} slowest={_slowestKind}:{_slowestLabel} " +
             $"templates={ReanimAssetLibrary.CachedTemplateCount} template_hits={ReanimAssetLibrary.TemplateCacheHits} " +
             $"templates_parsed={ReanimAssetLibrary.TemplateCacheMisses} raw_tex={AssetCache.RawTextureCount} " +
             $"reanim_tex={AssetCache.ReanimTextureCount} fonts={AssetCache.FontCount} audio={AssetCache.AudioCount} " +
             $"asset_workers={_assetWorkerCount} definition_workers={_definitionWorkerCount} result_slots={_resultSlotCount}");
        if (_slowItems.Count > 0)
        {
            var top = _slowItems.OrderByDescending(entry => entry.TotalMs).Take(MaxSlowItemsLogged)
                .Select(entry => $"{entry.Kind}:{entry.Label}[total={F(entry.TotalMs)} worker={F(entry.WorkerMs)} main={F(entry.MainMs)}]");
            _log($"preload_slow_top count={_slowItems.Count} " + string.Join(" ", top));
        }
        if (_preloadWarnings.Count > 0)
        {
            var preview = string.Join(" | ", _preloadWarnings.Take(6).Select(message =>
                message.Replace('\r', ' ').Replace('\n', ' ')));
            _log($"preload_warnings count={_preloadWarnings.Count} first=\"{preview}\"");
        }
    }

    private List<WorkItem> RawImageItems(MenuAssets menu, string kind, IEnumerable<string> files,
        bool registerHotSwap, string? labelRoot = null)
    {
        var items = new List<WorkItem>();
        foreach (var file in files)
        {
            var original = Path.GetFullPath(file);
            var loadPath = HdTexturePack.ResolveUnderIfEnabled(menu.HdTexturesEnabled, _root, original) ?? original;
            var label = Path.GetRelativePath(labelRoot ?? _root, original).Replace('\\', '/');
            if (AssetCache.TryGetTexture(loadPath, out _))
            {
                items.Add(ReadyItem(kind, label));
                continue;
            }
            var capturedOriginal = original;
            var capturedLoad = loadPath;
            items.Add(new WorkItem
            {
                Kind = kind,
                Label = label,
                Prepare = () => DecodeImage(capturedLoad),
                Commit = payload => CommitRawImage((ImagePayload)payload!, capturedOriginal, registerHotSwap),
            });
        }
        return items;
    }

    private bool CommitRawImage(ImagePayload payload, string originalPath, bool registerHotSwap)
    {
        if (AssetCache.TryGetTexture(payload.LoadPath, out _))
            return true;
        var texture = ImageTexture.CreateFromImage(payload.Image);
        AssetCache.StoreTexture(payload.LoadPath, texture);
        if (registerHotSwap)
            HdTexturePack.RegisterHotSwap(texture, payload.Image, originalPath, _root);
        return true;
    }

    private bool CommitWideImage(ImagePayload payload, string fullPath)
    {
        if (AssetCache.TryGetTexture(fullPath, out _))
            return true;
        var texture = ImageTexture.CreateFromImage(payload.Image);
        AssetCache.StoreTexture(fullPath, texture);
        return true;
    }

    private static ImagePayload? DecodeImage(string path)
    {
        if (!File.Exists(path))
            return null;
        var image = Image.LoadFromFile(path);
        if (image == null || image.IsEmpty())
            return null;
        return new ImagePayload { Image = image, LoadPath = path };
    }

    private static AudioPayload? LoadAudioPayload(string path)
    {
        var stream = AudioStreamOggVorbis.LoadFromFile(path);
        return stream == null ? null : new AudioPayload { Stream = stream, FullPath = path };
    }

    private static bool CommitAudio(AudioPayload payload)
    {
        if (AssetCache.TryGetAudio(payload.FullPath, out _))
            return true;
        AssetCache.StoreAudio(payload.FullPath, payload.Stream);
        return true;
    }

    private static FontPayload? PrepareFont(string pagePath, string pageLoadPath)
    {
        if (!File.Exists(pageLoadPath))
            return null;
        var image = Image.LoadFromFile(pageLoadPath);
        if (image == null || image.IsEmpty())
            return null;
        return new FontPayload { Image = image, PagePath = pagePath, PageLoadPath = pageLoadPath };
    }

    private bool CommitFont(MenuAssets menu, string fntPath, string pagePath, FontPayload? payload)
    {
        if (payload != null && !AssetCache.TryGetTexture(payload.PageLoadPath, out _))
        {
            var texture = ImageTexture.CreateFromImage(payload.Image);
            AssetCache.StoreTexture(payload.PageLoadPath, texture);
            HdTexturePack.RegisterHotSwap(texture, payload.Image, pagePath, _root);
        }
        return MenuFont.Load(fntPath, menu) != null;
    }

    private static DefinitionPayload PrepareDefinition(ReanimAssetLibrary library, string name)
    {
        var warnings = new List<string>();
        var template = library.PrepareDefinitionTemplate(name, warnings);
        return new DefinitionPayload { Template = template, Warnings = warnings };
    }

    private bool CommitDefinition(string name, DefinitionPayload payload)
    {
        if (payload.Warnings.Count > 0)
            _preloadWarnings.AddRange(payload.Warnings.Select(message => name + ": " + message));
        return payload.Attached != null;
    }

    private static WorkItem ReadyItem(string kind, string label) => new()
    {
        Kind = kind,
        Label = label,
        State = 1,
        WorkerSucceeded = true,
    };

    private void Add(WorkItem item)
    {
        _items.Add(item);
        _kindTotal.TryGetValue(item.Kind, out var count);
        _kindTotal[item.Kind] = count + 1;
    }

    private void StartWorkers()
    {
        var logical = Math.Max(1, System.Environment.ProcessorCount);
        int assetWorkers;
        int definitionWorkers;
        if (logical >= 4)
        {
            var totalWorkers = Math.Clamp(logical - 1, 2, 5);
            // Measured on 12 logical cores: 4 asset + 1 JSON worker beat both 3+2
            // (wall 2.11 s -> 1.39 s) and 4+2 (less CPU/thread contention) while keeping
            // main commit slices under 14 ms. Scale up JSON workers only on very wide CPUs.
            definitionWorkers = Math.Clamp(logical / 12, 1, 2);
            assetWorkers = Math.Max(1, totalWorkers - definitionWorkers);
        }
        else
        {
            assetWorkers = 1;
            definitionWorkers = 1;
        }
        if (int.TryParse(System.Environment.GetEnvironmentVariable("PVZ_PRELOAD_ASSET_WORKERS"), out var configuredAsset) &&
            configuredAsset > 0)
            assetWorkers = Math.Min(configuredAsset, 8);
        if (int.TryParse(System.Environment.GetEnvironmentVariable("PVZ_PRELOAD_DEF_WORKERS"), out var configuredDef) &&
            configuredDef > 0)
            definitionWorkers = Math.Min(configuredDef, 8);
        _assetWorkerCount = assetWorkers;
        _definitionWorkerCount = definitionWorkers;
        _resultSlotCount = Math.Max(8, assetWorkers * 4);
        _resultSlots = new SemaphoreSlim(_resultSlotCount, _resultSlotCount);

        var queued = 0;
        foreach (var item in _items)
        {
            if (item.Prepare == null)
                continue;
            if (item.Kind == "reanim")
            {
                _definitionQueue.Add(item);
            }
            else
            {
                item.HoldsResultSlot = true;
                _assetQueue.Add(item);
            }
            queued++;
        }
        _assetQueue.CompleteAdding();
        _definitionQueue.CompleteAdding();
        if (queued == 0)
            return;
        foreach (var item in _items)
            if (item.RequiresAttach && item.ParsedGate != null)
                _definitionItems.Add(item);
        if (_reanimTextureTotal == 0)
            _reanimTexturesReady.Set();
        _attachWorkerCount = _definitionItems.Count > 0 ? 1 : 0;
        _workersAlive = assetWorkers + definitionWorkers + _attachWorkerCount;
        for (var i = 0; i < assetWorkers; i++)
            StartWorker(() => WorkerLoop(_assetQueue, true), $"preload-assets-{i}");
        for (var i = 0; i < definitionWorkers; i++)
            StartWorker(() => WorkerLoop(_definitionQueue, false), $"preload-reanim-json-{i}");
        if (_attachWorkerCount > 0)
            StartWorker(AttachWorkerLoop, "preload-reanim-attach");
    }

    private static void StartWorker(ThreadStart body, string name)
    {
        var thread = new Thread(body) { IsBackground = true, Name = name };
        try { thread.Priority = ThreadPriority.BelowNormal; } catch { }
        thread.Start();
    }

    private void WorkerLoop(BlockingCollection<WorkItem> queue, bool needsResultSlot)
    {
        try
        {
            foreach (var item in queue.GetConsumingEnumerable())
            {
                if (needsResultSlot)
                    _resultSlots!.Wait();
                var start = Stopwatch.GetTimestamp();
                try
                {
                    var payload = item.Prepare!();
                    item.Payload = payload;
                    item.WorkerSucceeded = payload != null;
                    if (payload == null)
                        item.Error = "loader returned null";
                }
                catch (Exception exception)
                {
                    item.WorkerSucceeded = false;
                    item.Error = exception.GetType().Name + ": " + exception.Message;
                }
                item.WorkerMs = MsSince(start);
                Volatile.Write(ref item.State, 1);
                item.ParsedGate?.Set();
            }
        }
        catch
        {
            // A worker must never take down the process. Any item it was holding stays
            // non-ready, so Pump cannot claim a false completion; failures surface on close.
        }
        finally
        {
            Interlocked.Decrement(ref _workersAlive);
        }
    }

    /// <summary>
    /// v1.0.3 second background phase for reanim definitions. Parsing starts immediately on
    /// definition workers; this single attach worker waits until every reanim texture is in
    /// AssetCache, then binds textures to each lightweight definition view off the UI thread.
    /// Main-thread commits therefore only publish an already-built definition object.
    /// </summary>
    private void AttachWorkerLoop()
    {
        try
        {
            _reanimTexturesReady.Wait();
            var library = _reanim;
            foreach (var item in _definitionItems)
            {
                var gate = item.ParsedGate!;
                gate.Wait();
                if (item.WorkerSucceeded && library != null)
                {
                    try
                    {
                        var payload = (DefinitionPayload)item.Payload!;
                        payload.Attached = library.AttachPreparedDefinition(item.Label, payload.Template);
                        if (payload.Attached == null)
                            item.Error ??= "definition attach returned null";
                    }
                    catch (Exception exception)
                    {
                        item.Error = exception.GetType().Name + ": " + exception.Message;
                    }
                }
                Volatile.Write(ref item.State, 2);
            }
        }
        catch
        {
            // Leaving a definition non-ready is safer than claiming it loaded.
        }
        finally
        {
            Interlocked.Decrement(ref _workersAlive);
        }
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

    private static readonly HashSet<string> ReservedUiTopDirectories = new(StringComparer.OrdinalIgnoreCase)
    {
        "fonts", "locale", "reanim", "sounds", "previews", "reference", "text",
    };

    private static readonly HashSet<string> NonRuntimeLocaleFolders = new(StringComparer.OrdinalIgnoreCase)
    {
        "fonts", "previews", "background_reference", "reference",
    };

    private static IEnumerable<string> EnumerateUiArt(string root)
    {
        foreach (var file in Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories))
        {
            if (!IsArtFile(file))
                continue;
            var rel = Path.GetRelativePath(root, file).Replace('\\', '/');
            var slash = rel.IndexOf('/');
            if (slash >= 0 && ReservedUiTopDirectories.Contains(rel[..slash]))
                continue;
            yield return file;
        }
    }

    private static IEnumerable<string> EnumerateLocaleArt(string root)
    {
        foreach (var file in Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories))
        {
            if (!IsArtFile(file))
                continue;
            var rel = Path.GetRelativePath(root, file).Replace('\\', '/');
            var parts = rel.Split('/');
            var skip = false;
            for (var i = 0; i < parts.Length - 1; i++)
            {
                if (NonRuntimeLocaleFolders.Contains(parts[i]))
                {
                    skip = true;
                    break;
                }
            }
            if (!skip)
                yield return file;
        }
    }

    /// <summary>Dedicated long streaming BGM/stem folders stay lazy; every other sounds folder is preloaded.</summary>
    private static bool IsStreamingMusicDirectory(string relative)
    {
        var parts = relative.Split('/');
        for (var i = 0; i < parts.Length - 1; i++)
            if (parts[i].StartsWith("bgm", StringComparison.OrdinalIgnoreCase))
                return true;
        return false;
    }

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
            foreach (var file in Directory.EnumerateFiles(jsonRoot, "*.json", SearchOption.AllDirectories)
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
