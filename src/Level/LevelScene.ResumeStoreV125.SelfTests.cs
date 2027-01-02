using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Godot;
using PVZGodotZP.UI.Menus;
using Environment = System.Environment;

namespace PVZGodotZP.Level;

/// <summary>v1.2.5 v1125-runtime-state: independent level_resume.json store selftests:
/// legacy roster migration (one-time, roster rewritten without resume keys), independent file
/// roundtrip, SL file-copy semantics, per-slot clearing, mode slots independence and corrupt-file
/// fallback. Uses its own temp profile/resume paths (PVZ_PROFILE_PATH/PVZ_LEVEL_RESUME_PATH).</summary>
public sealed partial class LevelScene
{
    private void V125ResumeCheck(string name, bool ok, string detail = "")
    {
        Check(name, ok);
        GD.Print($"V125RESUME {(ok ? "ok" : "fail")} {name} :: {detail}");
    }

    private void RunResumeStoreV125SelfTests()
    {
        var previousProfile = Environment.GetEnvironmentVariable("PVZ_PROFILE_PATH");
        var previousResume = Environment.GetEnvironmentVariable("PVZ_LEVEL_RESUME_PATH");
        var tempRoot = Path.Combine(Path.GetTempPath(),
            $"pvz-v125-resume-{Environment.ProcessId}-{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempRoot);
        try
        {
            var profilePath = Path.Combine(tempRoot, "profile.json");
            var resumePath = Path.Combine(tempRoot, "level_resume.json");
            Environment.SetEnvironmentVariable("PVZ_PROFILE_PATH", profilePath);
            Environment.SetEnvironmentVariable("PVZ_LEVEL_RESUME_PATH", resumePath);
            V125ResumeCheck("v1.2.5 resume store: resume path override honoured (independent file)",
                Path.GetFullPath(LevelResumeStore.ResumePath) == Path.GetFullPath(resumePath),
                LevelResumeStore.ResumePath);

            // ---------- 1) legacy roster migration: MidlevelResume + ModeResumes move once into
            // level_resume.json; the roster is rewritten without the keys; loads keep working.
            var oldAdventure = new MidlevelResume { LevelId = "1-5", Payload = "{\"legacy\":\"adv\"}", SavedAtUtc = "2026-01-01T00:00:00Z" };
            var oldMode = new MidlevelResume { LevelId = "P-IZ-1", Payload = "{\"legacy\":\"mode\"}", SavedAtUtc = "2026-01-01T00:00:00Z" };
            var legacyRoster = JsonSerializer.Serialize(new
            {
                Version = 1, Current = "Legacy", NextProfileId = 2, NextUseSeq = 2,
                Profiles = new[]
                {
                    new
                    {
                        Name = "Legacy", Language = "en", Level = 5, Unlocks = new[] { "PEASHOOTER" },
                        AdventureFinished = false, Id = 1, UseSeq = 1,
                        MidlevelResume = oldAdventure,
                        ModeResumes = new Dictionary<string, MidlevelResume> { ["P-IZ-1"] = oldMode },
                    },
                },
            });
            File.WriteAllText(profilePath, legacyRoster);
            if (File.Exists(resumePath)) File.Delete(resumePath);
            var loaded = UserProfileStore.LoadOrCreate();
            var rosterAfterMigration = File.ReadAllText(profilePath);
            var migratedAdventure = UserProfileStore.LoadMidlevelResume(loaded);
            var migratedMode = UserProfileStore.LoadModeResume(loaded, "P-IZ-1");
            var storeFileExists = File.Exists(resumePath);
            var storeFileText = storeFileExists ? File.ReadAllText(resumePath) : string.Empty;
            V125ResumeCheck("v1.2.5 resume migration: legacy roster MidlevelResume/ModeResumes move to level_resume.json and the APIs return them",
                storeFileExists && migratedAdventure is { LevelId: "1-5", Payload: "{\"legacy\":\"adv\"}" } &&
                migratedMode is { LevelId: "P-IZ-1", Payload: "{\"legacy\":\"mode\"}" } &&
                storeFileText.Contains("1-5", StringComparison.Ordinal) && storeFileText.Contains("P-IZ-1", StringComparison.Ordinal),
                $"storeExists={storeFileExists} adv={migratedAdventure?.LevelId} mode={migratedMode?.LevelId}");
            V125ResumeCheck("v1.2.5 resume migration: the roster is rewritten without MidlevelResume/ModeResumes keys; profile legacy fields are cleared",
                rosterAfterMigration.IndexOf("MidlevelResume", StringComparison.OrdinalIgnoreCase) < 0 &&
                rosterAfterMigration.IndexOf("ModeResumes", StringComparison.OrdinalIgnoreCase) < 0 &&
                rosterAfterMigration.Contains("Legacy", StringComparison.Ordinal) &&
                loaded.MidlevelResume == null && loaded.ModeResumes == null,
                $"rosterBytes={rosterAfterMigration.Length} profileAdvNull={loaded.MidlevelResume == null}");
            // profile.Save must never re-add the keys nor clobber the independent store.
            UserProfileStore.Save(loaded);
            var rosterAfterSave = File.ReadAllText(profilePath);
            var afterSaveAdv = UserProfileStore.LoadMidlevelResume(loaded);
            var afterSaveMode = UserProfileStore.LoadModeResume(loaded, "P-IZ-1");
            V125ResumeCheck("v1.2.5 resume migration: profile Save keeps resume keys out of the roster and preserves the independent slots",
                rosterAfterSave.IndexOf("MidlevelResume", StringComparison.OrdinalIgnoreCase) < 0 &&
                rosterAfterSave.IndexOf("ModeResumes", StringComparison.OrdinalIgnoreCase) < 0 &&
                afterSaveAdv is { LevelId: "1-5" } && afterSaveMode is { LevelId: "P-IZ-1" });
            // A second load re-reads the migrated state (no legacy fields left).
            var reloaded = UserProfileStore.LoadOrCreate();
            V125ResumeCheck("v1.2.5 resume migration: reload after migration still sees the slots (one-time migration is stable)",
                UserProfileStore.LoadMidlevelResume(reloaded) is { Payload: "{\"legacy\":\"adv\"}" } &&
                UserProfileStore.LoadModeResume(reloaded, "P-IZ-1") is { Payload: "{\"legacy\":\"mode\"}" });

            // ---------- 2) independent file roundtrip + per-slot clearing + mode independence
            var current = UserProfileStore.LoadOrCreate();
            var savedAdvance = UserProfileStore.SaveMidlevelResume(current, "2-6", "{\"adv\":\"mine\"}");
            var savedA = UserProfileStore.SaveModeResume(current, "MG-BEGHOULED", "{\"mode\":\"A\"}");
            var savedB = UserProfileStore.SaveModeResume(current, "MG-SLOT_MACHINE", "{\"mode\":\"B\"}");
            var roundtripAdv = UserProfileStore.LoadMidlevelResume(current);
            var roundtripA = UserProfileStore.LoadModeResume(current, "MG-BEGHOULED");
            var roundtripB = UserProfileStore.LoadModeResume(current, "MG-SLOT_MACHINE");
            var roundtripRoster = File.ReadAllText(profilePath);
            V125ResumeCheck("v1.2.5 resume store: Save/Load roundtrip for adventure + two independent mode slots (payloads intact, roster still clean)",
                savedAdvance.Payload == "{\"adv\":\"mine\"}" && savedA.Payload == "{\"mode\":\"A\"}" && savedB.Payload == "{\"mode\":\"B\"}" &&
                roundtripAdv is { LevelId: "2-6", Payload: "{\"adv\":\"mine\"}" } &&
                roundtripA is { Payload: "{\"mode\":\"A\"}" } && roundtripB is { Payload: "{\"mode\":\"B\"}" } &&
                roundtripRoster.IndexOf("MidlevelResume", StringComparison.OrdinalIgnoreCase) < 0 &&
                roundtripRoster.IndexOf("ModeResumes", StringComparison.OrdinalIgnoreCase) < 0 &&
                File.Exists(resumePath) && JsonDocument.Parse(File.ReadAllText(resumePath)).RootElement.ValueKind == JsonValueKind.Object);
            UserProfileStore.ClearModeResume(current, "MG-BEGHOULED");
            V125ResumeCheck("v1.2.5 resume store: ClearModeResume removes only the requested slot; the other mode and the adventure slot stay",
                UserProfileStore.LoadModeResume(current, "MG-BEGHOULED") == null &&
                UserProfileStore.LoadModeResume(current, "MG-SLOT_MACHINE") is { Payload: "{\"mode\":\"B\"}" } &&
                UserProfileStore.LoadMidlevelResume(current) is { Payload: "{\"adv\":\"mine\"}" });
            UserProfileStore.ClearMidlevelResume(current);
            V125ResumeCheck("v1.2.5 resume store: ClearMidlevelResume removes only the adventure slot; mode slots survive",
                UserProfileStore.LoadMidlevelResume(current) == null &&
                UserProfileStore.LoadModeResume(current, "MG-SLOT_MACHINE") is { Payload: "{\"mode\":\"B\"}" });

            // ---------- 3) SL: a plain copy of level_resume.json restores the slots
            UserProfileStore.SaveMidlevelResume(current, "4-1", "{\"sl\":\"before\"}");
            var backupPath = Path.Combine(tempRoot, "level_resume.sl_backup.json");
            File.Copy(resumePath, backupPath, overwrite: true);
            UserProfileStore.SaveMidlevelResume(current, "4-1", "{\"sl\":\"after\"}");
            UserProfileStore.ClearModeResume(current, "MG-SLOT_MACHINE");
            var overwrittenAdv = UserProfileStore.LoadMidlevelResume(current);
            var overwrittenMode = UserProfileStore.LoadModeResume(current, "MG-SLOT_MACHINE");
            File.Copy(backupPath, resumePath, overwrite: true); // the SL file restore
            var restoredAdv = UserProfileStore.LoadMidlevelResume(current);
            var restoredMode = UserProfileStore.LoadModeResume(current, "MG-SLOT_MACHINE");
            V125ResumeCheck("v1.2.5 resume store SL: copying level_resume.json back restores the old adventure + mode slots exactly",
                overwrittenAdv is { Payload: "{\"sl\":\"after\"}" } && overwrittenMode == null &&
                restoredAdv is { LevelId: "4-1", Payload: "{\"sl\":\"before\"}" } &&
                restoredMode is { Payload: "{\"mode\":\"B\"}" });

            // ---------- 4) legacy single-slot view/migration semantics are preserved
            UserProfileStore.SaveMidlevelResume(current, "MG-KEYS", "{\"legacy\":\"view\"}");
            var legacyView = UserProfileStore.LoadModeResume(current, "MG-KEYS");
            var migratedModeSave = UserProfileStore.SaveModeResume(current, "MG-KEYS", "{\"mode\":\"new\"}");
            var legacyCleared = UserProfileStore.LoadMidlevelResume(current) == null;
            var migratedModeRead = UserProfileStore.LoadModeResume(current, "MG-KEYS");
            V125ResumeCheck("v1.2.5 resume store: single-slot-for-same-level view + migration into the mode slot (adventure slot cleared)",
                legacyView is { Payload: "{\"legacy\":\"view\"}" } && migratedModeSave.Payload == "{\"mode\":\"new\"}" &&
                legacyCleared && migratedModeRead is { Payload: "{\"mode\":\"new\"}" });

            // ---------- 5) corrupt file falls back to empty; the next save rewrites it
            File.WriteAllText(resumePath, "{ this is not valid json");
            var corruptAdv = UserProfileStore.LoadMidlevelResume(current);
            var corruptMode = UserProfileStore.LoadModeResume(current, "MG-SLOT_MACHINE");
            var rewrite = UserProfileStore.SaveMidlevelResume(current, "2-6", "{\"afterCorrupt\":true}");
            var rewritten = UserProfileStore.LoadMidlevelResume(current);
            V125ResumeCheck("v1.2.5 resume store: corrupt level_resume.json falls back to empty (null) and a later save rewrites a valid file",
                corruptAdv == null && corruptMode == null && rewrite.Payload == "{\"afterCorrupt\":true}" &&
                rewritten is { Payload: "{\"afterCorrupt\":true}" } &&
                JsonDocument.Parse(File.ReadAllText(resumePath)).RootElement.ValueKind == JsonValueKind.Object);

            // ---------- 6) profile delete removes its resume slots; rename keeps them
            var pathA = Path.Combine(tempRoot, "profiles", "profile.json");
            Environment.SetEnvironmentVariable("PVZ_LEVEL_RESUME_PATH", Path.Combine(tempRoot, "profiles", "level_resume.json"));
            Environment.SetEnvironmentVariable("PVZ_PROFILE_PATH", pathA);
            var created = UserProfileStore.TryCreateProfile("ResumeOne", out var resumeOne);
            if (created == ProfileNameStatus.Ok && resumeOne != null)
            {
                UserProfileStore.SaveMidlevelResume(resumeOne, "1-5", "{\"life\":1}");
                UserProfileStore.SaveModeResume(resumeOne, "P-IZ-1", "{\"life\":2}");
                var renamedOk = UserProfileStore.TryRenameProfile("ResumeOne", "ResumeTwo", out var renameStatus) &&
                                renameStatus == ProfileNameStatus.Ok;
                var renamedProfile = UserProfileStore.GetCurrentProfile();
                var keptAfterRename = renamedOk && renamedProfile != null &&
                    UserProfileStore.LoadMidlevelResume(renamedProfile) is { Payload: "{\"life\":1}" } &&
                    UserProfileStore.LoadModeResume(renamedProfile, "P-IZ-1") is { Payload: "{\"life\":2}" };
                var deleted = UserProfileStore.DeleteProfile("ResumeTwo");
                var goneAfterDelete = deleted && renameStatus == ProfileNameStatus.Ok &&
                    UserProfileStore.LoadMidlevelResume(resumeOne) == null &&
                    UserProfileStore.LoadModeResume(resumeOne, "P-IZ-1") == null;
                V125ResumeCheck("v1.2.5 resume store: TryRenameProfile keeps the slots; DeleteProfile removes all of that profile's slots",
                    created == ProfileNameStatus.Ok && keptAfterRename && goneAfterDelete,
                    $"created={created} renamed={renamedOk} kept={keptAfterRename} deleted={deleted} gone={goneAfterDelete}");
            }
            else
            {
                V125ResumeCheck("v1.2.5 resume store: rename/delete fixture creation", false, $"status={created}");
            }
        }
        catch (Exception exception)
        {
            V125ResumeCheck("v1.2.5 resume store selftest completed without exception", false, exception.ToString());
        }
        finally
        {
            Environment.SetEnvironmentVariable("PVZ_PROFILE_PATH", previousProfile);
            Environment.SetEnvironmentVariable("PVZ_LEVEL_RESUME_PATH", previousResume);
            try
            {
                if (Directory.Exists(tempRoot)) Directory.Delete(tempRoot, recursive: true);
            }
            catch
            {
            }
        }
    }
}
