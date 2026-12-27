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
    private MobileSpeedToggleButton _mobileToggle = null!;
    private bool _mobileToggleWanted;
    private int _mobileToggleVisibilityChanges;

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
    public bool IsSimulationTpsSource => _statsShown && _isSimulationTpsSource;
    public bool FpsLimitAppliedBySettings => _limitOwnedBySettings;
    public int AppliedFpsLimit => _appliedFpsLimit;
    public string FpsLimitSkipReason => _limitSkipReason;

    // ------------------- v1.0.0 mobile speed toggle probes -------------------
    public bool MobileSpeedOsDetected => MobilePlatform.IsMobileOs;
    public string MobileSpeedOsName => MobilePlatform.OsName;
    public string MobileSpeedOsTestOverride => MobilePlatform.TestOsOverride;
    public bool MobileSpeedToggleVisible => _mobileToggleWanted && _mobileToggle != null && _mobileToggle.Visible;
    public string MobileSpeedToggleLabel => MobileSpeedToggleButton.Caption;
    public int MobileSpeedToggleActivatedCount => _mobileToggle?.ActivatedCount ?? 0;
    public bool MobileSpeedToggleHovered => _mobileToggle?.Hovered ?? false;
    public bool MobileSpeedToggleDown => _mobileToggle?.Down ?? false;
    public float MobileSpeedToggleUiScale => _mobileToggle?.UiScale ?? 0f;
    public string MobileSpeedToggleFontName => _mobileToggle?.CaptionFontName ?? "missing";
    public int MobileSpeedToggleVisibilityChanges => _mobileToggleVisibilityChanges;
    /// <summary>v1.0.0 read-only: last physical window-pixel rect of the mobile speed button.</summary>
    public Rect2 MobileSpeedToggleRectPhysical => _mobileToggle == null ? default :
        new Rect2(_mobileToggle.Position, _mobileToggle.Size);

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
        _mobileToggle = new MobileSpeedToggleButton { Name = "MobileSpeedToggleButton", Visible = false };
        AddChild(_mobileToggle);
        _mobileToggle.Configure(_assets);
        _mobileToggle.Activated += OnMobileSpeedToggleActivated;
        LevelRuntime.SimulationTicksAdvanced += OnSimulationTicksAdvanced;
        ApplySettingsFpsLimit("startup");
        SyncStatsVisibility("startup");
        GD.Print($"PERF display ready layer={Layer} updateMs={UpdateIntervalMs} windowMs={WindowMs} " +
                 $"settingsFps={MenuSettings.PerformanceFpsLimit} showStats={MenuSettings.ShowPerformanceStats} " +
                 $"engineMaxFps={Engine.MaxFps} owned={_limitOwnedBySettings} skip={_limitSkipReason} " +
                 $"engineArgs=[{string.Join(' ', OS.GetCmdlineArgs())}] " +
                 $"processFixedFps={PerformancePreferences.HasCommandLineSwitch(System.Environment.GetCommandLineArgs(), "--fixed-fps")} " +
                 $"userArgs=[{string.Join(' ', OS.GetCmdlineUserArgs())}] " +
                 $"mobileOs={MobilePlatform.IsMobileOs} os={MobilePlatform.OsName} testOs=\"{MobilePlatform.TestOsOverride}\"");
    }

    public override void _ExitTree()
    {
        LevelRuntime.SimulationTicksAdvanced -= OnSimulationTicksAdvanced;
        if (_mobileToggle != null)
            _mobileToggle.Activated -= OnMobileSpeedToggleActivated;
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
        var now = NowUs();
        if (_statsShown)
        {
            _frameTimes.Add(now);
            Prune(_frameTimes, now - WindowUs);
        }
        var toggleChanged = SyncMobileSpeedToggle();
        if (_statsShown || MobileSpeedToggleVisible)
            UpdateLayout(force: toggleChanged);
        if (MobileSpeedToggleVisible)
            LayoutMobileSpeedToggle();
        if (!_statsShown)
            return;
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

    /// <summary>
    /// v1.0.0: the only visibility rule of the mobile speed button: an OS-level mobile
    /// platform (Android/iOS) AND a live LevelScene whose TAB speed-cycle gate is open
    /// (Battle, not paused, no resume prompt, no in-level Almanac, cycle not suspended).
    /// On desktop MobilePlatform.IsMobileOs is false, so it is never shown.
    /// </summary>
    private bool SyncMobileSpeedToggle()
    {
        var want = false;
        LevelScene? level = null;
        if (MobilePlatform.IsMobileOs)
        {
            level = FindActiveLevel();
            want = level != null && level.SpeedCycleToggleAvailable;
        }
        var changed = want != _mobileToggleWanted;
        if (changed)
        {
            _mobileToggleWanted = want;
            _mobileToggle.Visible = want;
            _mobileToggleVisibilityChanges++;
            if (!want)
                _mobileToggle.ResetPointerState();
            GD.Print($"PERF mobile_toggle visible={want} os={MobilePlatform.OsName} " +
                     $"testOs=\"{MobilePlatform.TestOsOverride}\" mobileOs={MobilePlatform.IsMobileOs} " +
                     $"level={(level != null ? level.Name : "none")} " +
                     $"gate={(level != null ? level.SpeedCycleToggleGate : "no-level")}");
        }
        return changed;
    }

    private LevelScene? FindActiveLevel()
    {
        if (!IsInsideTree())
            return null;
        foreach (var node in GetTree().GetNodesInGroup(PerformancePreferences.SimulationGroup))
        {
            if (node is LevelScene level && GodotObject.IsInstanceValid(level))
                return level;
        }
        return null;
    }

    /// <summary>Place the 117x46 button directly above the FPS/TPS ink block, same left margin.</summary>
    private void LayoutMobileSpeedToggle()
    {
        var s = _view.LayoutScale;
        if (s <= 0f || !float.IsFinite(s))
            s = 1f;
        var margin = PerformanceStatsView.StatsMarginLogical * s;
        var width = MobileSpeedToggleButton.LogicalWidth * s;
        var height = MobileSpeedToggleButton.LogicalHeight * s;
        var top = _view.StatsTopPhysical;
        var y = MathF.Max(0f, top - margin - height);
        _mobileToggle.ApplyLayout(new Rect2(margin, y, width, height), s);
    }

    private void OnMobileSpeedToggleActivated()
    {
        var level = FindActiveLevel();
        GD.Print($"PERF mobile_toggle click count={_mobileToggle.ActivatedCount} os={MobilePlatform.OsName} " +
                 $"testOs=\"{MobilePlatform.TestOsOverride}\" stageBefore={(level != null ? level.BattleSpeedStage.ToString() : "none")} " +
                 $"timeScale={Engine.TimeScale:F1}");
        if (level == null)
            return;
        level.PressSpeedCycleFromMobileButton();
        GD.Print($"PERF mobile_toggle click result stage={level.BattleSpeedStage} " +
                 $"targetTps={level.SpeedCycleTargetTps} timeScale={Engine.TimeScale:F1} " +
                 $"gate={level.SpeedCycleToggleGate}");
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
