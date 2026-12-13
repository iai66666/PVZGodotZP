using System;
using Godot;

namespace PVZGodotZP.UI.Startup;

/// <summary>Locale normalization and first-run OS detection.</summary>
public static class StartupLanguage
{
    public const string English = "en";
    public const string SimplifiedChinese = "zh-Hans";
    public const string TraditionalChinese = "zh-Hant";

    public static string GetCommandLineOverride()
    {
        foreach (var raw in OS.GetCmdlineUserArgs())
        {
            if (!raw.StartsWith("--", StringComparison.Ordinal))
                continue;
            var text = raw[2..];
            var equals = text.IndexOf('=');
            if (equals < 0)
                continue;
            var key = text[..equals].ToLowerInvariant();
            if (key != "locale" && key != "startup-language" && key != "startup-locale")
                continue;
            var value = Normalize(text[(equals + 1)..]);
            if (!string.IsNullOrEmpty(value))
                return value;
        }
        return string.Empty;
    }

    public static string DetectOsLanguage()
    {
        var locale = OS.GetLocale();
        var normalized = Normalize(locale);
        if (normalized == SimplifiedChinese || normalized == TraditionalChinese)
            return normalized;
        var language = Normalize(OS.GetLocaleLanguage());
        return language;
    }

    public static string Normalize(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return English;
        var text = value.Trim().Replace('_', '-').ToLowerInvariant();
        if (text.StartsWith("zh", StringComparison.Ordinal))
            return SimplifiedChinese;
        return English;
    }

    public static bool IsChinese(string? language) =>
        Normalize(language).StartsWith("zh", StringComparison.Ordinal);

    public static string DefaultPlayerName(string? language) =>
        IsChinese(language) ? "玩家" : "Player";
}