using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Godot;

namespace PVZGodotZP.UI.Menus;

/// <summary>
/// Persistent user profile: display name, adventure level and unlocked modes.
/// Stored at user://profile.json so the menu shows the saved player instead of a hard-coded REF!.
/// </summary>
public sealed class UserProfile
{
    public string Name { get; set; } = "Player";
    public int Level { get; set; } = 1;
    public List<string> Unlocks { get; set; } = new();
    public bool AdventureFinished { get; set; }
}

public static class UserProfileStore
{
    public const string ProfilePath = "user://profile.json";
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
    };

    public static UserProfile LoadOrCreate(bool forceNew = false, string? newProfileName = null)
    {
        var path = ProjectSettings.GlobalizePath(ProfilePath);
        var directory = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(directory))
            Directory.CreateDirectory(directory);

        if (!forceNew && File.Exists(path))
        {
            try
            {
                var loaded = JsonSerializer.Deserialize<UserProfile>(File.ReadAllText(path), Options);
                if (loaded != null)
                {
                    Normalize(loaded);
                    GD.Print($"PROFILE loaded name={loaded.Name} level={loaded.Level} unlocks={loaded.Unlocks.Count} path={path}");
                    return loaded;
                }
            }
            catch (Exception exception)
            {
                GD.PushWarning($"PROFILE invalid, creating new: {exception.Message}");
            }
        }

        var profile = new UserProfile
        {
            Name = string.IsNullOrWhiteSpace(newProfileName) ? "Player" : newProfileName.Trim(),
            Level = 1,
            Unlocks = new List<string>(),
            AdventureFinished = false,
        };
        Normalize(profile);
        Save(profile);
        GD.Print($"PROFILE created name={profile.Name} level={profile.Level} path={path}");
        return profile;
    }

    public static void Save(UserProfile profile)
    {
        Normalize(profile);
        var path = ProjectSettings.GlobalizePath(ProfilePath);
        var directory = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(directory))
            Directory.CreateDirectory(directory);
        File.WriteAllText(path, JsonSerializer.Serialize(profile, Options));
        GD.Print($"PROFILE saved name={profile.Name} level={profile.Level} unlocks={profile.Unlocks.Count} path={path}");
    }

    private static void Normalize(UserProfile profile)
    {
        if (string.IsNullOrWhiteSpace(profile.Name))
            profile.Name = "Player";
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