using System;
using Godot;

namespace PVZGodotZP.UI;

/// <summary>
/// v1.0.0: OS-level mobile detection for the mobile-only battle speed button.
/// True only on the Android / iOS engines (OS.GetName() or the engine's platform feature
/// tags). Desktop Windows/Linux/macOS and the web build are not mobile and never show it.
/// For real-window evidence runs only, the explicit user argument
/// `-- --mobile-os-test=android|ios` mirrors a mobile OS. It is never persisted and does
/// nothing unless passed. All members are read-only probes; there is no writable state.
/// </summary>
public static class MobilePlatform
{
    public const string TestOsArgument = "--mobile-os-test=";

    private static bool _parsed;
    private static string _osName = string.Empty;
    private static string _testOs = string.Empty;

    /// <summary>Real OS.GetName() of this process (read-only).</summary>
    public static string OsName { get { EnsureParsed(); return _osName; } }

    /// <summary>Normalized explicit test override ("android"/"ios"), or "" when the real OS is used.</summary>
    public static string TestOsOverride { get { EnsureParsed(); return _testOs; } }

    /// <summary>Single gate for the mobile speed button: Android/iOS only.</summary>
    public static bool IsMobileOs
    {
        get
        {
            EnsureParsed();
            return _testOs.Length > 0 || IsMobileOsName(_osName) ||
                   OS.HasFeature("android") || OS.HasFeature("ios");
        }
    }

    public static bool IsMobileOsName(string? name) =>
        string.Equals(name, "Android", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(name, "iOS", StringComparison.OrdinalIgnoreCase);

    private static void EnsureParsed()
    {
        if (_parsed)
            return;
        _parsed = true;
        _osName = OS.GetName() ?? string.Empty;
        foreach (var raw in OS.GetCmdlineUserArgs())
        {
            if (!raw.StartsWith(TestOsArgument, StringComparison.OrdinalIgnoreCase))
                continue;
            var value = raw[TestOsArgument.Length..].Trim();
            if (string.Equals(value, "android", StringComparison.OrdinalIgnoreCase))
                _testOs = "android";
            else if (string.Equals(value, "ios", StringComparison.OrdinalIgnoreCase))
                _testOs = "ios";
            else
                GD.PushWarning($"MOBILE_UI ignoring invalid {TestOsArgument} value '{value}' (expected android|ios)");
        }
        if (_testOs.Length > 0)
            GD.Print($"MOBILE_UI explicit test OS override={_testOs} realOs={_osName}");
    }
}
