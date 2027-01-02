using System;
using Godot;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.UI.Startup;

namespace PVZGodotZP.UI.Menus;

/// <summary>
/// r86: shared in-level host for the original Suburban Almanac dialog. Both in-level entry
/// points (AwardScreen VIEW ALMANAC and SeedChooser ALMANAC) use this one launcher, which
/// lazily validates one StartupAssets snapshot and wraps the same AlmanacOverlay /
/// AlmanacCatalog / AlmanacRules data as the main menu. The owning scene decides what to
/// freeze and what to do after <c>closed</c>; this class only owns asset caches + lifetime.
/// </summary>
public sealed class AlmanacLauncher
{
    private readonly Node _host;
    private StartupAssets? _assets;
    private StartupLocalization? _localization;
    private string _loadedLanguage = string.Empty;
    private AlmanacOverlay? _overlay;

    public AlmanacLauncher(Node host) => _host = host ?? throw new ArgumentNullException(nameof(host));

    /// <summary>UI cues forwarded to AlmanacOverlay.PlayCue ("tap" / "grave").</summary>
    public Action<string>? PlayCue { get; set; }

    /// <summary>v1.3.0 v130-price-display: forwarded to AlmanacOverlay.AcceleratedPricePlus.
    /// Set only by in-level hosts (LevelScene.OpenInLevelAlmanac); null for the main menu.</summary>
    public Func<string, bool>? AcceleratedPricePlus { get; set; }

    public AlmanacOverlay? Overlay => IsOpen ? _overlay : null;
    public bool IsOpen => _overlay != null && GodotObject.IsInstanceValid(_overlay);
    public StartupAssets? Assets => _assets;
    public StartupLocalization? Localization => _localization;

    public static bool IsUnlocked(UserProfile? profile) => profile != null &&
        AlmanacRules.CanShowAlmanac(AlmanacCatalog.Embedded, profile.Level, profile.AdventureFinished);

    /// <summary>Validates startup_slice once per language and returns its localization snapshot.</summary>
    public StartupAssets? EnsureAssets(string? language, out StartupLocalization? localization)
    {
        localization = null;
        language = string.IsNullOrWhiteSpace(language) ? "en" : language.Trim();
        if (_assets != null && _localization != null &&
            string.Equals(_loadedLanguage, language, StringComparison.OrdinalIgnoreCase))
        {
            localization = _localization;
            return _assets;
        }
        try
        {
            var assets = new StartupAssets();
            if (!assets.Validate())
            {
                foreach (var error in assets.Errors)
                    GD.PushWarning("ALMANAC host startup validation: " + error);
                return null;
            }
            assets.LoadLocalization(language);
            var loaded = assets.Localization;
            if (loaded == null || assets.MenuLayer == null)
            {
                GD.PushWarning("ALMANAC host missing localization/menu layer");
                return null;
            }
            _assets = assets;
            _localization = loaded;
            _loadedLanguage = language;
            localization = loaded;
            return assets;
        }
        catch (Exception exception)
        {
            GD.PushWarning($"ALMANAC host asset load failed: {exception.Message}");
            return null;
        }
    }

    /// <summary>Adds the overlay to the host. Returns false when locked or assets unavailable.</summary>
    public bool Open(UserProfile? profile, string? language, Action? closed = null)
    {
        if (IsOpen || !IsUnlocked(profile))
            return false;
        var assets = EnsureAssets(language, out var localization);
        if (assets == null || localization == null)
            return false;
        try
        {
            var overlay = new AlmanacOverlay
            {
                Name = "AlmanacOverlay",
                Assets = assets,
                Localization = localization,
                Profile = profile!,
                AcceleratedPricePlus = AcceleratedPricePlus,
            };
            overlay.PlayCue = cue => PlayCue?.Invoke(cue);
            overlay.Closed = () =>
            {
                if (ReferenceEquals(_overlay, overlay))
                    _overlay = null;
                closed?.Invoke();
            };
            _overlay = overlay;
            _host.AddChild(overlay);
            if (!GodotObject.IsInstanceValid(overlay))
                _overlay = null;
            return IsOpen;
        }
        catch (Exception exception)
        {
            _overlay = null;
            GD.PushWarning($"ALMANAC host overlay failed: {exception.Message}");
            return false;
        }
    }

    public void Close()
    {
        if (IsOpen)
            _overlay!.Close();
    }
}
