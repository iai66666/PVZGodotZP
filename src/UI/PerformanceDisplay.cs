using System;
using System.Collections.Generic;
using Godot;
using PVZGodotZP.Core;
using PVZGodotZP.Level;
using PVZGodotZP.UI.Menus;
using PVZGodotZP.UI.Startup;

namespace PVZGodotZP.UI;

/// <summary>
/// r111 persistent performance owner (autoload, top CanvasLayer).
///   * FPS cap: loads the persisted 30/60/120/240 tier (default 60) from menu_settings.cfg and
///     applies Engine.MaxFps at startup. Headless runs, --fixed-fps runs and explicit
///     --max-fps automation keep their own pacing; every write goes through the same gate.
///   * Stats: toggle MenuSettings.ShowPerformanceStats to show FPS:{n} / TPS:{n} at the real
///     bottom-left of every scene and overlay. FPS is a live one-second frame-count window.
///     TPS uses the actual ticks returned by LevelRuntime.Advance while a LevelScene exists
///     (100 at normal speed, about 10 with Tab slowdown, 0 while the board is frozen); on
///     non-level pages with no simulation to count it samples the engine's physics frames.
///     Nothing is synthesized or multiplied by a constant: both readouts count real events.
/// </summary>
public partial class PerformanceDisplay : CanvasLayer
{
    public static PerformanceDisplay? Instance { get; private set; }
    public const int OverlayLayer = 120;
    public const int UpdateIntervalMs = 250;
    public const int WindowMs = 1000;
    private const long WindowUs = WindowMs * 1000L;
    private const long UpdateIntervalUs = UpdateIntervalMs * 1000L;

    private readonly List<long> _frameTimes = new();
    private readonly List<long> _physicsTimes = new();
    private readonly List<long> _simTimes = new();
    private PerformanceStatsView _view = null!;
    private MenuAssets? _assets;
    private long _lastUpdateUs;
    private long _lastLocalePollUs;
    private bool _visibilityInitialized;
    private bool _statsShown;
    private bool _isSimulationTpsSource;
    private bool _limitOwnedBySettings;
    private int _appliedFpsLimit = -1;
    private string _limitSkipReason = "not-applied";
    private Vector2 _lastLayoutPhysical;
    private Vector2 _lastLayoutVisible;
    private Transform2D _appliedInverseFinal = Transform2D.Identity;

    // ------------------------- probe/read-only state -------------------------
    public bool StatsVisible => _view != null && _view.Visible;
    public int DisplayedFps => _view?.Fps ?? 0;
    public int DisplayedTps => _view?.Tps ?? 0;
    public string DisplayedFpsText => _view?.FpsLine ?? string.Empty;
    public string DisplayedTpsText => _view?.TpsLine ?? string.Empty;
    public string DisplayedTpsSource => _view?.TpsSource ?? "physics";
    public string StatsFontName => _view?.FontName ?? "missing";
    public string StatsLocale => _view?.Locale ?? StartupLanguage.English;
    public bool StatsFontIsChinese => _view?.IsChinese == true;
    public bool StatsFontIsFillOnly => _view?.FillOnlyFont == true;
    public Color StatsFillColor => _view?.FillColor ?? Colors.Transparent;
    public float StatsLayoutScale => _view?.LayoutScale ?? 1f;
    public Vector2 StatsPhysicalWindow => _view?.PhysicalSize ?? Vector2.Zero;
    public Vector2 StatsLogicalVisibleSize => _view?.LogicalSize ?? Vector2.Zero;
    public Rect2 StatsInkRectPhysical => _view?.InkRectPhysical ?? default;
    public float StatsMarginPixels => (_view?.LayoutScale ?? 1f) * PerformanceStatsView.StatsMarginLogical;
    /// <summary>v1.0.2: logical height of the FPS/TPS block for the current locale font.</summary>
    public float StatsBlockHeightLogical => _view?.StatsBlockHeightLogical ?? 0f;
    /// <summary>v1.0.2: physical top edge of the FPS/TPS ink block (incl. outline).</summary>
    public float StatsTopPhysical => _view?.StatsTopPhysical ?? 0f;
    public bool IsSimulationTpsSource => _statsShown && _isSimulationTpsSource;
    public bool FpsLimitAppliedBySettings => _limitOwnedBySettings;
    public int AppliedFpsLimit => _appliedFpsLimit;
    public string FpsLimitSkipReason => _limitSkipReason;

    public override void _Ready()
    {
        Instance = this;
        Layer = OverlayLayer;
        ProcessMode = ProcessModeEnum.Always;
        MenuSettings.EnsureLoaded();
        _assets = new MenuAssets();
        _view = new PerformanceStatsView { Name = "StatsView", Visible = false };
        AddChild(_view);
        _view.Configure(_assets);
        // v1.0.2: load the readout locale/font even when the stats are OFF (the default): the
        // LevelScene HUD mobile buttons anchor above the readout block using its real height.
        PollLocale(NowUs(), force: true);
        LevelRuntime.SimulationTicksAdvanced += OnSimulationTicksAdvanced;
        ApplySettingsFpsLimit("startup");
        SyncStatsVisibility("startup");
        GD.Print($"PERF display ready layer={Layer} updateMs={UpdateIntervalMs} windowMs={WindowMs} " +
                 $"settingsFps={MenuSettings.PerformanceFpsLimit} showStats={MenuSettings.ShowPerformanceStats} " +
                 $"engineMaxFps={Engine.MaxFps} owned={_limitOwnedBySettings} skip={_limitSkipReason} " +
                 $"engineArgs=[{string.Join(' ', OS.GetCmdlineArgs())}] " +
                 $"processFixedFps={PerformancePreferences.HasCommandLineSwitch(System.Environment.GetCommandLineArgs(), "--fixed-fps")} " +
                 $"userArgs=[{string.Join(' ', OS.GetCmdlineUserArgs())}]");
    }

    public override void _ExitTree()
    {
        LevelRuntime.SimulationTicksAdvanced -= OnSimulationTicksAdvanced;
        if (ReferenceEquals(Instance, this))
            Instance = null;
    }

    /// <summary>
    /// Applies the persisted/selected FPS tier to Engine.MaxFps only when the game owns frame
    /// pacing. --fixed-fps and --max-fps stay untouched so existing deterministic capture
    /// probes and the CLI pacing override keep their old behavior.
    /// </summary>
    public bool ApplySettingsFpsLimit(string source)
    {
        MenuSettings.EnsureLoaded();
        var engineArgs = OS.GetCmdlineArgs();
        var userArgs = OS.GetCmdlineUserArgs();
        // Godot 4.8's OS.GetCmdlineArgs() removes recognized engine switches on Windows;
        // .NET still sees the real process command line, which is where --fixed-fps lives.
        var processArgs = System.Environment.GetCommandLineArgs();
        var headless = DisplayServer.GetName() == "headless" ||
                       PerformancePreferences.HasCommandLineSwitch(engineArgs, "--headless") ||
                       PerformancePreferences.HasCommandLineSwitch(userArgs, "--headless");
        var fixedFps = PerformancePreferences.HasCommandLineSwitch(engineArgs, "--fixed-fps") ||
                       PerformancePreferences.HasCommandLineSwitch(userArgs, "--fixed-fps") ||
                       PerformancePreferences.HasCommandLineSwitch(processArgs, "--fixed-fps");
        var explicitMaxFps = PerformancePreferences.HasCommandLineSwitch(userArgs, "--max-fps") ||
                             PerformancePreferences.HasCommandLineSwitch(engineArgs, "--max-fps");
        if (!PerformancePreferences.ShouldApplyFpsLimit(headless, fixedFps, explicitMaxFps))
        {
            _limitOwnedBySettings = false;
            _limitSkipReason = headless ? "headless" : fixedFps ? "fixed-fps" : "explicit-max-fps";
            GD.Print($"PERF fps_limit skipped source={source} reason={_limitSkipReason} engineMaxFps={Engine.MaxFps} " +
                     $"settingsFps={MenuSettings.PerformanceFpsLimit}");
            return false;
        }
        var limit = PerformancePreferences.NormalizeFpsLimit(MenuSettings.PerformanceFpsLimit);
        Engine.MaxFps = limit;
        _limitOwnedBySettings = true;
        _appliedFpsLimit = limit;
        _limitSkipReason = "none";
        GD.Print($"PERF fps_limit applied source={source} maxFps={Engine.MaxFps} tier={limit}");
        return true;
    }

    /// <summary>Called by More Settings after it persisted a toggle so the overlay changes immediately.</summary>
    public void RefreshFromSettings(string source = "settings")
    {
        SyncStatsVisibility(source);
        if (_statsShown)
        {
            var now = NowUs();
            PollLocale(now, force: true);
            UpdateLayout(force: true);
            _view.QueueRedraw();
        }
    }

    private void SyncStatsVisibility(string source)
    {
        var want = MenuSettings.ShowPerformanceStats;
        if (_visibilityInitialized && want == _statsShown)
            return;
        _visibilityInitialized = true;
        _statsShown = want;
        _view.Visible = want;
        var now = NowUs();
        _frameTimes.Clear();
        _physicsTimes.Clear();
        _simTimes.Clear();
        _lastUpdateUs = now;
        _lastLocalePollUs = 0;
        _isSimulationTpsSource = IsSimulationActive();
        if (want)
        {
            UpdateLayout(force: true);
            PollLocale(now, force: true);
            _view.SetStats(0, 0, _isSimulationTpsSource ? "simulation" : "physics");
            _view.QueueRedraw();
        }
        var rootDesc = Engine.GetMainLoop() is SceneTree tree ? tree.Root.Size.ToString() : "?";
        GD.Print($"PERF stats visible={want} source={source} locale={ResolveLocale()} window={rootDesc}");
    }

    public override void _PhysicsProcess(double delta)
    {
        if (!_statsShown || _isSimulationTpsSource)
            return;
        _physicsTimes.Add(NowUs());
    }

    public override void _Process(double delta)
    {
        if (MenuSettings.ShowPerformanceStats != _statsShown)
            SyncStatsVisibility("settings");
        // v1.0.2: keep the readout layout metrics fresh even while the text is hidden (default
        // OFF); the HUD-layer mobile buttons read the same ink top / LayoutScale.
        UpdateLayout(force: false);
        if (!_statsShown)
            return;
        var now = NowUs();
        _frameTimes.Add(now);
        Prune(_frameTimes, now - WindowUs);
        var simulationActive = IsSimulationActive();
        if (simulationActive != _isSimulationTpsSource)
            SwitchTpsSource(simulationActive);
        if (now - _lastLocalePollUs >= UpdateIntervalUs)
            PollLocale(now, force: false);
        if (now - _lastUpdateUs < UpdateIntervalUs)
            return;
        var updateNow = NowUs();
        _lastUpdateUs = updateNow;
        // The window contains both endpoints (oldest frame ... current frame), so the number
        // of frame intervals is Count-1. Dividing that by the observed span removes the +1
        // boundary-frame bias (a 30 Hz cap reads 30, a 60 Hz cap reads 60) while still being
        // a real sliding one-second measurement rather than a constant fabricated from the cap.
        var fps = RateFromWindow(_frameTimes, updateNow);
        var tpsSource = _isSimulationTpsSource ? _simTimes : _physicsTimes;
        Prune(tpsSource, updateNow - WindowUs);
        var tps = RateFromWindow(tpsSource, updateNow);
        _view.SetStats(fps, tps, _isSimulationTpsSource ? "simulation" : "physics");
    }

    private void OnSimulationTicksAdvanced(int count)
    {
        if (!_statsShown || count <= 0)
            return;
        var now = NowUs();
        if (!_isSimulationTpsSource)
            SwitchTpsSource(true);
        for (var i = 0; i < count; i++)
            _simTimes.Add(now);
    }

    private void SwitchTpsSource(bool simulation)
    {
        _isSimulationTpsSource = simulation;
        _simTimes.Clear();
        _physicsTimes.Clear();
        // Whatever source becomes active should compute its first update from ticks after the switch.
    }

    private bool IsSimulationActive() =>
        IsInsideTree() && GetTree().GetNodesInGroup(PerformancePreferences.SimulationGroup).Count > 0;

    private static int RateFromWindow(List<long> timestamps, long nowUs)
    {
        if (timestamps.Count < 2)
            return 0;
        var spanUs = nowUs - timestamps[0];
        if (spanUs <= 0)
            return 0;
        return (int)Math.Round((timestamps.Count - 1) * 1_000_000.0 / spanUs, MidpointRounding.AwayFromZero);
    }

    private static long NowUs() => unchecked((long)Time.GetTicksUsec());

    private static void Prune(List<long> timestamps, long cutoffUs)
    {
        var remove = 0;
        while (remove < timestamps.Count && timestamps[remove] < cutoffUs)
            remove++;
        if (remove > 0)
            timestamps.RemoveRange(0, remove);
    }

    private void PollLocale(long now, bool force)
    {
        if (!force && now - _lastLocalePollUs < UpdateIntervalUs)
            return;
        _lastLocalePollUs = now;
        var language = ResolveLocale();
        if (string.Equals(language, _view.Locale, StringComparison.Ordinal) && _view.FontName != "missing")
            return;
        _view.SetLocale(language);
        GD.Print($"PERF stats locale={_view.Locale} chinese={_view.IsChinese} font={_view.FontName} " +
                 $"fillOnly={_view.FillOnlyFont} fill={_view.FillColor} outline={PerformanceStatsView.OutlinePixelsLogical}px");
    }

    private static string ResolveLocale()
    {
        // Command-line --locale is the same session-only override the menus use; otherwise
        // the current selected profile's language is the language every screen renders.
        var forced = StartupLanguage.GetCommandLineOverride();
        if (!string.IsNullOrWhiteSpace(forced))
            return StartupLanguage.Normalize(forced);
        try
        {
            var profile = UserProfileStore.GetCurrentProfile();
            if (profile != null && !string.IsNullOrWhiteSpace(profile.Language))
                return StartupLanguage.Normalize(profile.Language);
        }
        catch (Exception exception)
        {
            GD.PushWarning($"PERF stats locale poll failed: {exception.Message}");
        }
        return StartupLanguage.Normalize(StartupLanguage.DetectOsLanguage());
    }

    private void UpdateLayout(bool force)
    {
        var window = GetWindow();
        var viewport = GetViewport();
        if (window == null || viewport == null)
            return;
        var physical = new Vector2(window.Size.X, window.Size.Y);
        var visible = viewport.GetVisibleRect().Size;
        if (physical.X <= 0f || physical.Y <= 0f || visible.X <= 0f || visible.Y <= 0f)
            return;
        // Root Window renders every CanvasLayer through GetFinalTransform (the canvas_items
        // stretch factor, plus a centering offset when Keep letterboxes the 800x600 content).
        // Cancel that transform on our own layer so physical-pixel drawing lands at the REAL
        // window edge at 1280x720, 1920x1080 and 4:3, not at a scaled/content-offset position.
        var finalTransform = viewport.GetFinalTransform();
        var sx = Math.Abs(finalTransform.Scale.X) < 0.0001f ? 1f : finalTransform.Scale.X;
        var sy = Math.Abs(finalTransform.Scale.Y) < 0.0001f ? 1f : finalTransform.Scale.Y;
        // Counter only the uniform content-scale stretch, not the Keep-aspect centering offset:
        // the overlay belongs to the game's visible canvas, so with classic 4:3 content in a
        // wider window it stays at that canvas's bottom-left instead of outside the image.
        var inverseFinal = new Transform2D(0f, new Vector2(1f / sx, 1f / sy), 0f, Vector2.Zero);
        if (inverseFinal != _appliedInverseFinal)
        {
            Transform = inverseFinal;
            _appliedInverseFinal = inverseFinal;
        }
        if (!force && physical == _lastLayoutPhysical && visible == _lastLayoutVisible)
            return;
        _lastLayoutPhysical = physical;
        _lastLayoutVisible = visible;
        _view.SetLayout(physical, visible);
        _view.Position = Vector2.Zero;
        _view.Size = physical;
    }
}
