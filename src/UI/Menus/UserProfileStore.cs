using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Godot;
using PVZGodotZP.UI.Startup;

namespace PVZGodotZP.UI.Menus;

/// <summary>
/// Persistent user profile: display name, adventure level and unlocked modes.
/// Stored at user://profile.json so the menu shows the saved player instead of a hard-coded REF!.
/// </summary>
public sealed class UserProfile
{
    public string Name { get; set; } = "Player";
    public string Language { get; set; } = string.Empty;
    public int Level { get; set; } = 1;
    public List<string> Unlocks { get; set; } = new();
    public bool AdventureFinished { get; set; }
}

public static class UserProfileStore
{
    public const string DefaultProfilePath = "user://profile.json";
    public static string ProfilePath
    {
        get
        {
            var overridePath = OS.GetEnvironment("PVZ_PROFILE_PATH");
            return string.IsNullOrWhiteSpace(overridePath) ? DefaultProfilePath : overridePath;
        }
    }
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
    };

    public static UserProfile LoadOrCreate(bool forceNew = false, string? newProfileName = null,
        string? languageOverride = null)
    {
        var path = ProjectSettings.GlobalizePath(ProfilePath);
        var directory = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(directory))
            Directory.CreateDirectory(directory);
        // --locale / --startup-locale is a session-only presentation override.
        // It must never be written to profile.json: tests used it for one run, and
        // persisting it made the next plain launch think the user had saved that
        // language. Only an OS-detected first-run value or an explicit SetLanguage()
        // call is persisted.
        var sessionLanguage = string.IsNullOrWhiteSpace(languageOverride)
            ? null
            : StartupLanguage.Normalize(languageOverride);
        var detectedLanguage = StartupLanguage.Normalize(StartupLanguage.DetectOsLanguage());

        if (!forceNew && File.Exists(path))
        {
            try
            {
                var loaded = JsonSerializer.Deserialize<UserProfile>(File.ReadAllText(path), Options);
                if (loaded != null)
                {
                    var changed = false;
                    var originalName = loaded.Name;
                    if (string.IsNullOrWhiteSpace(loaded.Language))
                    {
                        loaded.Language = detectedLanguage;
                        changed = true;
                    }
                    Normalize(loaded);
                    if (!string.Equals(originalName, loaded.Name, StringComparison.Ordinal))
                        changed = true;
                    if (changed)
                        Save(loaded);
                    GD.Print($"PROFILE loaded name={loaded.Name} language={loaded.Language} level={loaded.Level} unlocks={loaded.Unlocks.Count} path={path}");
                    return WithSessionLanguage(loaded, sessionLanguage, path);
                }
            }
            catch (Exception exception)
            {
                GD.PushWarning($"PROFILE invalid, creating new: {exception.Message}");
            }
        }

        var profile = new UserProfile
        {
            Name = SanitizeName(string.IsNullOrWhiteSpace(newProfileName) ? "Player" : newProfileName,
                "new profile"),
            Language = detectedLanguage,
            Level = 1,
            Unlocks = new List<string>(),
            AdventureFinished = false,
        };
        Normalize(profile);
        Save(profile);
        GD.Print($"PROFILE created name={profile.Name} language={profile.Language} level={profile.Level} path={path}");
        return WithSessionLanguage(profile, sessionLanguage, path);
    }

    /// <summary>
    /// Applies a command-line language to this run only. When an override is active
    /// the caller gets a copy so a later Save/SetLanguage on the persisted profile
    /// cannot accidentally leak the ephemeral CLI value into profile.json.
    /// </summary>
    private static UserProfile WithSessionLanguage(UserProfile persisted, string? sessionLanguage, string path)
    {
        if (string.IsNullOrEmpty(sessionLanguage) ||
            string.Equals(persisted.Language, sessionLanguage, StringComparison.OrdinalIgnoreCase))
            return persisted;
        GD.Print($"PROFILE session locale={sessionLanguage} (command-line override; not saved) persisted={persisted.Language} path={path}");
        return new UserProfile
        {
            Name = persisted.Name,
            Language = sessionLanguage,
            Level = persisted.Level,
            Unlocks = new List<string>(persisted.Unlocks),
            AdventureFinished = persisted.AdventureFinished,
        };
    }

    /// <summary>Explicit user language choice; the only path that persists a language change.</summary>
    public static void SetLanguage(UserProfile profile, string language)
    {
        profile.Language = StartupLanguage.Normalize(language);
        Save(profile);
    }

    public static void Save(UserProfile profile)
    {
        Normalize(profile);
        var path = ProjectSettings.GlobalizePath(ProfilePath);
        var directory = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(directory))
            Directory.CreateDirectory(directory);
        File.WriteAllText(path, JsonSerializer.Serialize(profile, Options));
        GD.Print($"PROFILE saved name={profile.Name} language={profile.Language} level={profile.Level} unlocks={profile.Unlocks.Count} path={path}");
    }

    /// <summary>Player names are ASCII only; invalid values become the fixed English name.</summary>
    public static string SanitizeName(string? raw, string context)
    {
        var original = raw?.Trim() ?? string.Empty;
        var hasAlphanumeric = false;
        var valid = original.Length > 0;
        foreach (var character in original)
        {
            if (character >= 'A' && character <= 'Z' ||
                character >= 'a' && character <= 'z' ||
                character >= '0' && character <= '9')
            {
                hasAlphanumeric = true;
                continue;
            }
            if (character == ' ' || character == '_' || character == '-')
                continue;
            valid = false;
            break;
        }
        if (valid && hasAlphanumeric)
            return original;
        if (!string.Equals(original, "Player", StringComparison.Ordinal))
            GD.PushWarning($"PROFILE {context} name '{original}' is not ASCII-safe; using Player");
        return "Player";
    }

    private static void Normalize(UserProfile profile)
    {
        profile.Language = StartupLanguage.Normalize(
            string.IsNullOrWhiteSpace(profile.Language) ? StartupLanguage.DetectOsLanguage() : profile.Language);
        profile.Name = SanitizeName(profile.Name, "stored profile");
        profile.Level = Mathf.Clamp(profile.Level, 1, 50);
        profile.Unlocks ??= new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var cleaned = new List<string>();
        foreach (var unlock in profile.Unlocks)
        {
            if (!string.IsNullOrWhiteSpace(unlock) && seen.Add(unlock))
                cleaned.Add(unlock);
        }
        profile.Unlocks = cleaned;
    }
}