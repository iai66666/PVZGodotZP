using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using Godot;

namespace PVZGodotZP.UI.Menus;

/// <summary>
/// v1.2.5 v1125-runtime-state: dedicated mid-level resume store. The per-profile adventure slot and
/// the per-mode slots live in their own JSON file next to the profile roster (default
/// user://level_resume.json; dev/test overrides of PVZ_PROFILE_PATH get a sibling
/// '&lt;profilePath&gt;.level_resume.json' so fixtures stay isolated, and PVZ_LEVEL_RESUME_PATH wins).
///
/// The payload is opaque to the store. SL is a plain file copy: the whole resume file is
/// self-contained (profile id/name + adventure + mode slots); restoring a copied file restores
/// those slots. Saves are atomic (tmp + move) and a corrupt/missing file falls back to an empty
/// store with a warning, exactly like UserProfileStore's roster handling.
///</summary>
public static class LevelResumeStore
{
    public const string DefaultResumePath = "user://level_resume.json";
    public const string ResumePathEnvironmentVariable = "PVZ_LEVEL_RESUME_PATH";
    private const int DatabaseVersion = 1;

    public static string ResumePath
    {
        get
        {
            var overridePath = OS.GetEnvironment(ResumePathEnvironmentVariable);
            if (!string.IsNullOrWhiteSpace(overridePath))
                return overridePath;
            var profilePath = UserProfileStore.ProfilePath;
            if (string.Equals(profilePath, UserProfileStore.DefaultProfilePath, StringComparison.OrdinalIgnoreCase))
                return DefaultResumePath;
            // Tests/dev override PVZ_PROFILE_PATH with isolated temp files: keep the resume file
            // beside that profile file with a derived name so fixtures never share a slot file.
            return ProjectSettings.GlobalizePath(profilePath) + ".level_resume.json";
        }
    }

    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    private sealed class LevelResumeDatabase
    {
        public int Version { get; set; } = DatabaseVersion;
        public List<LevelResumeRecord> Profiles { get; set; } = new();
    }

    private sealed class LevelResumeRecord
    {
        public int ProfileId { get; set; }
        public string Name { get; set; } = string.Empty;
        public MidlevelResume? Adventure { get; set; }
        public Dictionary<string, MidlevelResume>? Modes { get; set; }
    }

    private static string GlobalPath => ProjectSettings.GlobalizePath(ResumePath);

    // ------------------------------------------------------------------ profile slot API

    public static MidlevelResume? LoadAdventure(UserProfile profile)
    {
        if (profile == null) throw new ArgumentNullException(nameof(profile));
        var database = ReadDatabase(GlobalPath, out _);
        var resume = FindRecord(database, profile)?.Adventure;
        return resume is { IsValid: true } ? resume.Clone() : null;
    }

    public static MidlevelResume SaveAdventure(UserProfile profile, string levelId, string payload)
    {
        if (profile == null) throw new ArgumentNullException(nameof(profile));
        if (string.IsNullOrWhiteSpace(levelId))
            throw new ArgumentException("resume levelId must not be empty", nameof(levelId));
        if (string.IsNullOrEmpty(payload))
            throw new ArgumentException("resume payload must not be empty", nameof(payload));
        var path = GlobalPath;
        var database = ReadDatabase(path, out _);
        var record = FindOrCreateRecord(database, profile);
        var resume = new MidlevelResume
        {
            LevelId = levelId.Trim(),
            Payload = payload,
            SavedAtUtc = DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture),
        };
        record.Adventure = resume;
        WriteDatabase(path, database);
        var stored = resume.Clone();
        GD.Print($"PROFILE resume saved name={record.Name} levelId={resume.LevelId} bytes={payload.Length} path={path}");
        return stored;
    }

    public static void ClearAdventure(UserProfile profile)
    {
        if (profile == null) throw new ArgumentNullException(nameof(profile));
        var path = GlobalPath;
        var database = ReadDatabase(path, out _);
        var record = FindRecord(database, profile);
        if (record == null || record.Adventure == null)
            return;
        record.Adventure = null;
        PruneAndWrite(path, database);
        GD.Print($"PROFILE resume cleared name={record.Name} path={path}");
    }

    // ------------------------------------------------------------------ per-mode slots

    public static MidlevelResume? LoadMode(UserProfile profile, string modeKey)
    {
        if (profile == null) throw new ArgumentNullException(nameof(profile));
        var key = (modeKey ?? string.Empty).Trim();
        if (key.Length == 0) return null;
        var database = ReadDatabase(GlobalPath, out _);
        var record = FindRecord(database, profile);
        MidlevelResume? resume = null;
        if (record?.Modes != null && record.Modes.TryGetValue(key, out var slot))
            resume = slot;
        // Legacy fallback (kept from the profile-resident implementation): an adventure slot
        // saved for this exact level id can still be picked up as this mode's slot.
        if (resume == null && record?.Adventure != null &&
            string.Equals(record.Adventure.LevelId, key, StringComparison.OrdinalIgnoreCase))
            resume = record.Adventure;
        return resume is { IsValid: true } ? resume.Clone() : null;
    }

    public static MidlevelResume SaveMode(UserProfile profile, string modeKey, string payload)
    {
        if (profile == null) throw new ArgumentNullException(nameof(profile));
        var key = (modeKey ?? string.Empty).Trim();
        if (key.Length == 0) throw new ArgumentException("resume modeKey must not be empty", nameof(modeKey));
        if (string.IsNullOrEmpty(payload))
            throw new ArgumentException("resume payload must not be empty", nameof(payload));
        var path = GlobalPath;
        var database = ReadDatabase(path, out _);
        var record = FindOrCreateRecord(database, profile);
        record.Modes ??= new Dictionary<string, MidlevelResume>(StringComparer.OrdinalIgnoreCase);
        var resume = new MidlevelResume
        {
            LevelId = key,
            Payload = payload,
            SavedAtUtc = DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture),
        };
        // Match the historical profile-resident semantics: a single adventure slot for this
        // same level id is migrated into this mode slot (removed from the adventure slot).
        var migratedLegacy = record.Adventure != null &&
            string.Equals(record.Adventure.LevelId, key, StringComparison.OrdinalIgnoreCase);
        if (migratedLegacy) record.Adventure = null;
        record.Modes[key] = resume;
        WriteDatabase(path, database);
        var stored = resume.Clone();
        GD.Print($"PROFILE mode resume saved name={record.Name} key={key} bytes={payload.Length} path={path}");
        return stored;
    }

    public static void ClearMode(UserProfile profile, string modeKey)
    {
        if (profile == null) throw new ArgumentNullException(nameof(profile));
        var key = (modeKey ?? string.Empty).Trim();
        if (key.Length == 0) return;
        var path = GlobalPath;
        var database = ReadDatabase(path, out _);
        var record = FindRecord(database, profile);
        if (record == null) return;
        var removed = false;
        if (record.Modes != null && record.Modes.Remove(key))
        {
            removed = true;
            if (record.Modes.Count == 0) record.Modes = null;
        }
        if (record.Adventure != null &&
            string.Equals(record.Adventure.LevelId, key, StringComparison.OrdinalIgnoreCase))
        {
            record.Adventure = null;
            removed = true;
        }
        if (!removed) return;
        PruneAndWrite(path, database);
        GD.Print($"PROFILE mode resume cleared name={record.Name} key={key} path={path}");
    }

    // ------------------------------------------------------------------ migration / profile lifecycle

    /// <summary>One-time migration of resume fields read from an old users.dat roster record.
    /// Copies valid slots into this file without overwriting newer slots already present.
    /// Returns true when the store changed (the caller then clears the legacy fields and
    /// rewrites the roster without the MidlevelResume/ModeResumes keys).</summary>
    public static bool MigrateLegacy(int profileId, string profileName, MidlevelResume? adventure,
        Dictionary<string, MidlevelResume>? modeResumes)
    {
        if (adventure is not { IsValid: true } && (modeResumes == null || modeResumes.Count == 0))
            return false;
        var path = GlobalPath;
        var database = ReadDatabase(path, out _);
        var record = FindRecord(database, profileId, profileName);
        if (record == null)
        {
            record = new LevelResumeRecord { ProfileId = profileId, Name = profileName ?? string.Empty };
            database.Profiles.Add(record);
        }
        var changed = false;
        if (adventure is { IsValid: true } && record.Adventure == null)
        {
            record.Adventure = adventure.Clone();
            changed = true;
        }
        if (modeResumes != null)
        {
            foreach (var pair in modeResumes)
            {
                if (pair.Value is not { IsValid: true }) continue;
                var key = (pair.Key ?? string.Empty).Trim();
                if (key.Length == 0) key = pair.Value.LevelId;
                if (string.IsNullOrWhiteSpace(key)) continue;
                record.Modes ??= new Dictionary<string, MidlevelResume>(StringComparer.OrdinalIgnoreCase);
                if (!record.Modes.ContainsKey(key))
                {
                    var slot = pair.Value.Clone();
                    slot.LevelId = key;
                    record.Modes[key] = slot;
                    changed = true;
                }
            }
        }
        if (!changed) return false;
        WriteDatabase(path, database);
        GD.Print($"PROFILE resume migrated legacy profileId={profileId} name={profileName} " +
                 $"adventure={record.Adventure?.LevelId ?? "-"} modes={record.Modes?.Count ?? 0} path={path}");
        return true;
    }

    /// <summary>DeleteProfile: drop all resume slots that belong to the removed profile.</summary>
    public static void RemoveProfile(int profileId, string profileName)
    {
        var path = GlobalPath;
        if (!File.Exists(path)) return;
        var database = ReadDatabase(path, out _);
        var removed = database.Profiles.RemoveAll(record =>
            (profileId > 0 && record.ProfileId == profileId) ||
            record.Name.Equals(profileName ?? string.Empty, StringComparison.OrdinalIgnoreCase));
        if (removed == 0) return;
        WriteDatabase(path, database);
        GD.Print($"PROFILE resume removed name={profileName} id={profileId} path={path}");
    }

    /// <summary>TryRenameProfile: keep slot ownership by id and refresh the display name.</summary>
    public static void RenameProfile(int profileId, string oldName, string newName)
    {
        var path = GlobalPath;
        if (!File.Exists(path)) return;
        var database = ReadDatabase(path, out _);
        var record = profileId > 0
            ? database.Profiles.FirstOrDefault(r => r.ProfileId == profileId)
            : database.Profiles.FirstOrDefault(r => r.Name.Equals(oldName, StringComparison.OrdinalIgnoreCase));
        if (record == null || string.Equals(record.Name, newName, StringComparison.Ordinal)) return;
        record.Name = newName;
        WriteDatabase(path, database);
    }

    // ------------------------------------------------------------------ persistence helpers

    private static LevelResumeRecord? FindRecord(LevelResumeDatabase database, UserProfile profile)
    {
        if (profile == null) return null;
        return FindRecord(database, profile.Id, profile.Name);
    }

    private static LevelResumeRecord? FindRecord(LevelResumeDatabase database, int profileId, string? profileName)
    {
        if (profileId > 0)
        {
            var byId = database.Profiles.FirstOrDefault(record => record.ProfileId == profileId);
            if (byId != null) return byId;
        }
        if (string.IsNullOrWhiteSpace(profileName)) return null;
        return database.Profiles.FirstOrDefault(record =>
            record.Name.Equals(profileName!, StringComparison.OrdinalIgnoreCase));
    }

    private static LevelResumeRecord FindOrCreateRecord(LevelResumeDatabase database, UserProfile profile)
    {
        var record = FindRecord(database, profile);
        if (record != null)
        {
            if (profile.Id > 0 && record.ProfileId != profile.Id) record.ProfileId = profile.Id;
            if (!string.IsNullOrWhiteSpace(profile.Name)) record.Name = profile.Name;
            return record;
        }
        record = new LevelResumeRecord { ProfileId = profile.Id, Name = profile.Name ?? string.Empty };
        database.Profiles.Add(record);
        return record;
    }

    private static void PruneAndWrite(string path, LevelResumeDatabase database)
    {
        database.Profiles.RemoveAll(record => record.Adventure == null && (record.Modes == null || record.Modes.Count == 0));
        WriteDatabase(path, database);
    }

    private static string Serialize(LevelResumeDatabase database) => JsonSerializer.Serialize(database, Options);

    private static void WriteDatabase(string path, LevelResumeDatabase database)
    {
        var directory = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
        var json = Serialize(database);
        var temporary = path + ".tmp";
        File.WriteAllText(temporary, json);
        File.Move(temporary, path, overwrite: true);
    }

    private static LevelResumeDatabase ReadDatabase(string path, out bool dirty)
    {
        dirty = false;
        if (!File.Exists(path)) return new LevelResumeDatabase();
        try
        {
            var text = File.ReadAllText(path);
            var database = JsonSerializer.Deserialize<LevelResumeDatabase>(text, Options) ?? new LevelResumeDatabase();
            database.Profiles ??= new List<LevelResumeRecord>();
            database.Profiles.RemoveAll(record => record == null);
            foreach (var record in database.Profiles)
            {
                record.Name ??= string.Empty;
                if (record.Modes != null)
                {
                    var normalized = new Dictionary<string, MidlevelResume>(StringComparer.OrdinalIgnoreCase);
                    foreach (var pair in record.Modes)
                    {
                        if (pair.Value is not { IsValid: true }) continue;
                        var key = (pair.Key ?? string.Empty).Trim();
                        if (key.Length == 0) key = pair.Value.LevelId;
                        if (key.Length == 0) continue;
                        normalized[key] = pair.Value;
                    }
                    record.Modes = normalized.Count == 0 ? null : normalized;
                }
                if (record.Adventure is { IsValid: false }) record.Adventure = null;
            }
            return database;
        }
        catch (Exception exception)
        {
            GD.PushWarning($"resume file invalid, treating as empty: {exception.Message} ({path})");
            return new LevelResumeDatabase();
        }
    }
}
