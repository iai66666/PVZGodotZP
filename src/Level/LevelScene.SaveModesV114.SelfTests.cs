using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Godot;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.UI.Menus;
using PVZGodotZP.UI.Startup;

namespace PVZGodotZP.Level;

/// <summary>v1.1.4 V114-save: user-profile persistence checks for per-mode resume slots.
/// Uses the isolated selftest profile store; every slot written here is removed in finally
/// and the pre-existing legacy slot is restored.</summary>
public partial class LevelScene
{
    private void RunSaveModesV114SelfTests()
    {
        const string keyA = "MG-V114-SELFTEST-A";
        const string keyB = "survival-v114-selftest-b";
        var profile = UserProfileStore.LoadOrCreate();
        var legacyBefore = UserProfileStore.LoadMidlevelResume(profile);
        var savedLegacy = false;
        try
        {
            UserProfileStore.SaveModeResume(profile, keyA, "{\"test\":\"A\"}");
            UserProfileStore.SaveModeResume(profile, keyB, "{\"test\":\"B\"}");
            var a = UserProfileStore.LoadModeResume(profile, keyA);
            var b = UserProfileStore.LoadModeResume(profile, keyB);
            // Other profile fields saving (Save) must preserve the per-mode slots.
            UserProfileStore.Save(profile);
            var afterSaveA = UserProfileStore.LoadModeResume(profile, keyA);
            var afterSaveB = UserProfileStore.LoadModeResume(profile, keyB);
            Check("v1.1.4 V114-save per-mode slots: SaveModeResume stores two independent slots keyed by mode/level id; LoadModeResume returns each; UserProfileStore.Save preserves both (no overwrite between modes)",
                a is { LevelId: keyA, Payload: "{\"test\":\"A\"}" } &&
                b is { LevelId: keyB, Payload: "{\"test\":\"B\"}" } &&
                afterSaveA is { LevelId: keyA, Payload: "{\"test\":\"A\"}" } &&
                afterSaveB is { LevelId: keyB, Payload: "{\"test\":\"B\"}" });
            GD.Print($"V114 save store A={a?.Payload} B={b?.Payload} afterSaveA={afterSaveA?.Payload} afterSaveB={afterSaveB?.Payload}");

            // Clearing one mode's slot must not touch the other mode or the legacy slot.
            if (legacyBefore is not null)
                savedLegacy = true;
            UserProfileStore.ClearModeResume(profile, keyA);
            var clearedA = UserProfileStore.LoadModeResume(profile, keyA) is null;
            var keptB = UserProfileStore.LoadModeResume(profile, keyB) is { LevelId: keyB };
            Check("v1.1.4 V114-save ClearModeResume removes only the requested mode key; another mode's slot stays intact",
                clearedA && keptB);

            // Legacy single-slot migration view: an old single save whose LevelId is this mode
            // is readable through LoadModeResume and moves into ModeResumes on the next save.
            if (legacyBefore is null)
            {
                UserProfileStore.SaveMidlevelResume(profile, keyA, "{\"legacy\":true}");
                var legacyView = UserProfileStore.LoadModeResume(profile, keyA);
                var migrated = UserProfileStore.SaveModeResume(profile, keyA, "{\"new\":true}");
                var legacyCleared = UserProfileStore.LoadMidlevelResume(profile) is null;
                var migratedRead = UserProfileStore.LoadModeResume(profile, keyA);
                Check("v1.1.4 V114-save legacy single-slot compatibility: a pre-v1.1.4 MidlevelResume for this mode is visible to LoadModeResume, migrated into the mode slot by SaveModeResume and the legacy slot is cleared",
                    legacyView is { Payload: "{\"legacy\":true}" } && migrated.Payload == "{\"new\":true}" && legacyCleared &&
                    migratedRead is { Payload: "{\"new\":true}" });
                GD.Print($"V114 save migrate legacyView={legacyView?.Payload} migrated={migratedRead?.Payload} legacyCleared={legacyCleared}");
            }
            else
            {
                GD.Print("V114 save migrate skipped: selftest profile already carries a legacy slot (preserved)");
            }
        }
        finally
        {
            var cleanup = UserProfileStore.LoadOrCreate();
            UserProfileStore.ClearModeResume(cleanup, keyA);
            UserProfileStore.ClearModeResume(cleanup, keyB);
            // Remove the selftest-only legacy slot if this test created/migrated one; the
            // pre-existing slot (if any) is restored verbatim.
            if (legacyBefore is not null)
            {
                if (!savedLegacy)
                    UserProfileStore.SaveMidlevelResume(cleanup, legacyBefore.LevelId, legacyBefore.Payload);
            }
            else
            {
                var legacyNow = UserProfileStore.LoadMidlevelResume(cleanup);
                if (legacyNow is not null && legacyNow.LevelId == keyA)
                {
                    var clearLegacy = typeof(UserProfileStore).GetMethod("ClearMidlevelResume", BindingFlags.Public | BindingFlags.Static);
                    clearLegacy?.Invoke(null, new object[] { cleanup });
                }
            }
        }
    }


    /// <summary>v1.1.4 V114-save completion: pure codec whitelist/range checks for the new
    /// Beghouled/Slot actions and the standalone Zombiquarium codec/replay. No profile or
    /// scene mutation; the replay sim is local.</summary>
    private void RunResumeActionsV114SelfTests()
    {
        static LevelResumeAction Act(string kind, int a = 0, int b = 0, int c = 0, float x = 0f, float y = 0f) =>
            new() { AtTick = 5, Kind = kind, A = a, B = b, C = c, X = x, Y = y };
        LevelMidlevelSnapshot Make(params LevelResumeAction[] actions) => new()
        {
            LevelId = "MG-BEGHOULED", TargetTick = 10, Phase = nameof(LevelPhase.Battle),
            Actions = actions.ToList(),
        };
        var valid = Make(Act("beghcard", a: 0), Act("beghswap", a: 0, b: 0, c: 1, x: 0f),
            Act("beghrot", a: 0, b: 0), Act("slotpull"));
        var ok = LevelMidlevelCodec.Validate(valid, out var error);
        Check("v1.1.4 V114-save codec whitelist accepts beghcard / adjacent beghswap / 2x2 beghrot / slotpull in a chronological journal", ok);
        if (!ok) GD.Print("V114 resume action codec error=" + error);
        Check("v1.1.4 V114-save codec rejects malformed Beghouled/Slot actions (negative card slot, diagonal swap, fractional toY, 2x2 outside 8x5, unknown kind)",
            !LevelMidlevelCodec.Validate(Make(Act("beghcard", a: -1)), out _) &&
            !LevelMidlevelCodec.Validate(Make(Act("beghswap", a: 0, b: 0, c: 1, x: 1f)), out _) &&
            !LevelMidlevelCodec.Validate(Make(Act("beghswap", a: 0, b: 0, c: 1, x: 0.5f)), out _) &&
            !LevelMidlevelCodec.Validate(Make(Act("beghrot", a: 7, b: 0)), out _) &&
            !LevelMidlevelCodec.Validate(Make(Act("beghbogus")), out _));
        var v116Kinds = Make(Act("wtut"), Act("slotpacket", a: 2), Act("spdave"), Act("useeddrop"),
            Act("cobpick", x: 100f, y: 200f), Act("cobfire", x: 300f, y: 400f), Act("cobcancel"));
        Check("v1.1.6 V116-saves codec whitelist accepts wtut/slotpacket/spdave/useeddrop/cobpick/cobfire/cobcancel",
            LevelMidlevelCodec.Validate(v116Kinds, out _));
        Check("v1.1.6 V116-saves codec rejects invalid slotpacket index 3 and non-finite Cob Cannon coordinates",
            !LevelMidlevelCodec.Validate(Make(Act("slotpacket", a: 3)), out _) &&
            !LevelMidlevelCodec.Validate(Make(Act("cobpick", x: float.NaN, y: 0f)), out _) &&
            !LevelMidlevelCodec.Validate(Make(Act("cobfire", x: 3000f, y: 0f)), out _));
        LevelMidlevelSnapshot MakeDave(int shift)
        {
            var s = Make();
            s.Dave = new LevelDaveResumeBinding
            {
                ProfileAvailable = true, InitialVariantId = "v", CapturedVariantId = "v",
                InitialShiftTicks = shift,
            };
            return s;
        }
        Check("v1.1.6 V116-saves codec accepts Dave initial shift 2500 and final-Boss 6500, rejecting 2501",
            LevelMidlevelCodec.Validate(MakeDave(2500), out _) &&
            LevelMidlevelCodec.Validate(MakeDave(6500), out _) &&
            !LevelMidlevelCodec.Validate(MakeDave(2501), out _));
        Check("v1.1.6 V116-saves codec accepts stormpause/rngskip journals and rejects out-of-range values",
            LevelMidlevelCodec.Validate(Make(Act("stormpause", a: 1, b: 192, c: 2)), out _) &&
            LevelMidlevelCodec.Validate(Make(Act("rngskip", a: 5)), out _) &&
            !LevelMidlevelCodec.Validate(Make(Act("stormpause", a: 65, b: 0, c: 0)), out _) &&
            !LevelMidlevelCodec.Validate(Make(Act("stormpause", a: 1, b: -1, c: 0)), out _) &&
            !LevelMidlevelCodec.Validate(Make(Act("stormpause", a: 1, b: 0, c: 100001)), out _) &&
            !LevelMidlevelCodec.Validate(Make(Act("rngskip", a: 0)), out _));
        var rngA = new Mt19937(987654321u);
        var rngB = new Mt19937(987654321u);
        for (var i = 0; i < 777; i++) _ = rngA.NextUInt32();
        var rngState = rngA.ExportState();
        var rngIndex = rngA.StateIndex;
        var restoreOk = rngB.TryRestoreState(rngState, rngIndex) &&
                        !rngB.TryRestoreState(new uint[623], 0) &&
                        !rngB.TryRestoreState(rngState, 625);
        var drawsEqual = restoreOk;
        for (var i = 0; i < 80 && drawsEqual; i++)
            drawsEqual = rngA.NextUInt32() == rngB.NextUInt32();
        Check("v1.1.6 V116-saves Mt19937 ExportState/TryRestoreState round-trips and rejects malformed states",
            restoreOk && drawsEqual);

        // Real Zombiquarium sim: 300 steps -> one real feed click at tick 300. Its snapshot
        // must serialize/parse, validate, replay silently to the same full-state digest, and
        // retain the captured action history for future saves.
        var sim = new ZombiquariumSimulation(12345u, false, 0, 25) { AutoCollectSuns = false };
        sim.StepTicks(300);
        var fed = sim.TryFeedAt(400f, 250f);
        var snap = new ZombiquariumResumeSnapshot
        {
            LevelId = MiniGameCatalog.ZombiquariumLevelId, Seed = 12345u, TargetTick = sim.Tick,
            ChallengePreviouslyBeaten = sim.ChallengePreviouslyBeaten,
            TotalTrophiesBefore = sim.TotalTrophiesBefore, SunValue = sim.SunValue,
            BiteAnimTicks = sim.BiteAnimTicks, DeathAnimTicks = sim.DeathAnimTicks,
            AutoCollectSuns = sim.AutoCollectSuns, SunMoney = sim.SunMoney,
            OutOfMoneyCounter = sim.OutOfMoneyCounter, ZombiesSpawned = sim.ZombiesSpawned,
            BrainsDropped = sim.BrainsDropped, SunsSpawned = sim.SunsSpawned,
            SunsAutoCollected = sim.SunsAutoCollected, SunsCollected = sim.SunsCollected,
            CoinsScored = sim.CoinsScored, LiveZombieCount = sim.LiveZombieCount,
            Won = sim.Won, Lost = sim.Lost, FadeCounter = sim.FadeCounter,
            LevelAwardSpawned = sim.LevelAwardSpawned, TutorialState = (int)sim.TutorialState,
            AdviceKey = sim.AdviceKey, AdviceTicksRemaining = sim.AdviceTicksRemaining,
            AwardSerial = sim.AwardSerial, PlantingParticleSerial = sim.PlantingParticleSerial,
            StateDigest = sim.ComputeStateDigest(),
            Actions = sim.ResumeActions.Select(a => a.Clone()).ToList(),
        };
        var zValid = ZombiquariumResumeCodec.Validate(snap, out var zError);
        var parsed = ZombiquariumResumeCodec.TryParse(ZombiquariumResumeCodec.Serialize(snap), out var parsedSnap, out zError);
        var replayed = ZombiquariumResumeCodec.TryReplay(snap, out var replaySim, out zError);
        Check("v1.1.4 V114-save Zombiquarium snapshot: Validate + JSON roundtrip + silent replay reproduce the fed sim's exact tick/sun/brain/full-state digest and restore its journal",
            fed && zValid && parsed && replayed && parsedSnap.TargetTick == 300 &&
            replaySim.Tick == 300 && replaySim.SunMoney == 45 && replaySim.BrainsDropped == 1 &&
            replaySim.ResumeActions.Count == 1 && replaySim.ResumeActions[0].Kind == "zqfeed" &&
            replaySim.ComputeStateDigest() == sim.ComputeStateDigest());
        if (!replayed || !zValid || !parsed) GD.Print("V114 Zombiquarium snapshot self-test error=" + zError);
        ZombiquariumResumeSnapshot ZMake(LevelResumeAction action) => new()
        {
            LevelId = MiniGameCatalog.ZombiquariumLevelId, TargetTick = 10, SunValue = 25,
            BiteAnimTicks = 63, DeathAnimTicks = 265, StateDigest = "0000000000000000",
            Actions = new List<LevelResumeAction> { action },
        };
        var feedOutside = new LevelResumeAction { AtTick = 0, Kind = "zqfeed", X = 10f, Y = 10f };
        var badPacket = new LevelResumeAction { AtTick = 0, Kind = "zqpacket", A = 2 };
        var terminal = new ZombiquariumResumeSnapshot
        {
            LevelId = MiniGameCatalog.ZombiquariumLevelId, TargetTick = 0, SunValue = 25,
            BiteAnimTicks = 63, DeathAnimTicks = 265, StateDigest = "0000000000000000",
            FadeCounter = 0,
        };
        Check("v1.1.4 V114-save Zombiquarium codec rejects unknown click kinds, out-of-tank feed coordinates, packet index > 1, and terminal/fade snapshots",
            !ZombiquariumResumeCodec.Validate(ZMake(new LevelResumeAction { AtTick = 0, Kind = "zqbogus" }), out _) &&
            !ZombiquariumResumeCodec.Validate(ZMake(feedOutside), out _) &&
            !ZombiquariumResumeCodec.Validate(ZMake(badPacket), out _) &&
            !ZombiquariumResumeCodec.Validate(terminal, out _));
        parsedSnap.StateDigest = "0000000000000000";
        var digestRejected = !ZombiquariumResumeCodec.TryReplay(parsedSnap, out _, out var digestError) &&
            digestError.Contains("digest mismatch", StringComparison.Ordinal);
        Check("v1.1.4 V114-save Zombiquarium replay rejects a tampered/wrong state digest instead of resuming a diverged board", digestRejected);
        if (!digestRejected) GD.Print("V114 Zombiquarium digest rejection=" + digestError);
    }

    /// <summary>v1.1.7 first-run: UserProfileStore read-only startup queries never create or write
    /// when no profile exists; naming confirmation (TryCreateProfile) and explicit/test
    /// LoadOrCreate remain the only creation paths. Restores PVZ_PROFILE_PATH in finally.</summary>
    private void RunFirstRunProfileV117SelfTests()
    {
        var previousPath = System.Environment.GetEnvironmentVariable("PVZ_PROFILE_PATH");
        var tempRoot = Path.Combine(Path.GetTempPath(), $"pvz-firstrun-selftest-{System.Environment.ProcessId}-{Guid.NewGuid():N}");
        try
        {
            // A) Absent profile: pure-read queries report missing, create nothing; naming language
            // is the session override or the OS-detected language only.
            var pathA = Path.Combine(tempRoot, "a", "profile.json");
            System.Environment.SetEnvironmentVariable("PVZ_PROFILE_PATH", pathA);
            var missingReported = !UserProfileStore.ProfileExists() &&
                                  !UserProfileStore.TryLoadCurrent(out _) &&
                                  UserProfileStore.CurrentOrNull() is null;
            Check("v1.1.7 first-run ProfileExists/TryLoadCurrent/CurrentOrNull report no profile without creating file or directory",
                missingReported && !File.Exists(pathA) && !Directory.Exists(Path.GetDirectoryName(pathA)));
            var detected = StartupLanguage.Normalize(StartupLanguage.DetectOsLanguage());
            var sessionOverride = detected == "en" ? "zh-Hans" : "en";
            Check("v1.1.7 first-run title language = explicit session override else OS detected (no profile write)",
                UserProfileStore.ResolveStartupLanguage(sessionOverride) == sessionOverride &&
                UserProfileStore.ResolveStartupLanguage() == detected &&
                !File.Exists(pathA));
            var createdDefault = UserProfileStore.LoadOrCreate(newProfileName: "FirstRunProbe", languageOverride: sessionOverride);
            var loadedWithOverride = UserProfileStore.TryLoadCurrent(out var loadedSession, sessionOverride);
            var loadedPlain = UserProfileStore.TryLoadCurrent(out var loadedDetected);
            var persisted = UserProfileStore.GetCurrentProfile();
            Check("v1.1.7 TryLoadCurrent returns the persisted current profile, applies session locale to the copy only, and LoadOrCreate still creates for explicit/test entry",
                createdDefault.Name == "FirstRunProbe" && createdDefault.Language == sessionOverride &&
                UserProfileStore.ProfileExists() && loadedWithOverride && loadedSession.Name == "FirstRunProbe" &&
                loadedSession.Language == sessionOverride && loadedPlain && loadedDetected.Language == detected &&
                persisted is { Name: "FirstRunProbe" } && persisted.Language == detected && detected != sessionOverride);

            // B) Legacy single-profile file: read-only queries see it and never rewrite/migrate the file.
            var pathB = Path.Combine(tempRoot, "b", "profile.json");
            Directory.CreateDirectory(Path.GetDirectoryName(pathB)!);
            var legacyJson = "{\n  \"Name\": \"LegacyOne\",\n  \"Language\": \"zh-Hans\",\n  \"Level\": 7,\n  \"Unlocks\": [\"SUNFLOWER\"],\n  \"AdventureFinished\": false\n}\n";
            File.WriteAllText(pathB, legacyJson);
            System.Environment.SetEnvironmentVariable("PVZ_PROFILE_PATH", pathB);
            var legacySeen = UserProfileStore.ProfileExists() &&
                             UserProfileStore.TryLoadCurrent(out var legacyProfile) &&
                             legacyProfile.Name == "LegacyOne" && legacyProfile.Level == 7 &&
                             legacyProfile.Language == "zh-Hans";
            Check("v1.1.7 legacy single-profile save is recognized by ProfileExists/TryLoadCurrent without writing or migrating the file",
                legacySeen && File.ReadAllText(pathB) == legacyJson && !File.Exists(pathB + ".tmp"));
            var migrated = UserProfileStore.LoadOrCreate();
            Check("v1.1.7 legacy save still migrates to the roster through LoadOrCreate and remains the current profile",
                migrated.Name == "LegacyOne" && File.ReadAllText(pathB).Contains("\"Profiles\"", StringComparison.Ordinal) &&
                UserProfileStore.GetCurrentProfile()?.Name == "LegacyOne");

            // C) Corrupt file: read-only startup queries treat it as no profile and leave the bytes
            // untouched; naming confirmation writes the first profile and selects it.
            var pathC = Path.Combine(tempRoot, "c", "profile.json");
            Directory.CreateDirectory(Path.GetDirectoryName(pathC)!);
            var corruptJson = "{ this is not valid profile json";
            File.WriteAllText(pathC, corruptJson);
            System.Environment.SetEnvironmentVariable("PVZ_PROFILE_PATH", pathC);
            var corruptIgnored = !UserProfileStore.ProfileExists() && !UserProfileStore.TryLoadCurrent(out _) &&
                                 File.ReadAllText(pathC) == corruptJson;
            var status = UserProfileStore.TryCreateProfile("NamedOne", out var named);
            var namedReloaded = UserProfileStore.TryLoadCurrent(out var namedRead);
            Check("v1.1.7 corrupt profile is not auto-replaced by startup queries; TryCreateProfile writes/selects the named profile only on confirmation",
                corruptIgnored && status == ProfileNameStatus.Ok && named is not null && named.Name == "NamedOne" &&
                namedReloaded && namedRead.Name == "NamedOne" && UserProfileStore.ProfileExists() &&
                UserProfileStore.GetCurrentProfile()?.Name == "NamedOne");

            // D) First-run naming confirmation creates the very first profile file and selects it.
            var pathD = Path.Combine(tempRoot, "d", "profile.json");
            System.Environment.SetEnvironmentVariable("PVZ_PROFILE_PATH", pathD);
            var freshBefore = !UserProfileStore.ProfileExists() && !Directory.Exists(Path.GetDirectoryName(pathD));
            var freshStatus = UserProfileStore.TryCreateProfile("FreshName", out var freshNamed);
            Check("v1.1.7 first-run naming confirmation creates the very first profile file and selects it",
                freshBefore && freshStatus == ProfileNameStatus.Ok && freshNamed is not null &&
                freshNamed.Name == "FreshName" && File.Exists(pathD) &&
                UserProfileStore.TryLoadCurrent(out var freshRead) && freshRead.Name == "FreshName");

            // E) Multi-profile management remains intact: switch, rename (keeps current and
            // the resume slot), duplicate rename rejected, delete current (first remaining
            // becomes current), delete all (ProfileExists false, no file rewrite needed).
            var pathE = Path.Combine(tempRoot, "e", "profile.json");
            System.Environment.SetEnvironmentVariable("PVZ_PROFILE_PATH", pathE);
            var createdA = UserProfileStore.TryCreateProfile("Alpha", out var alpha) == ProfileNameStatus.Ok && alpha is not null;
            var createdB = UserProfileStore.TryCreateProfile("Beta", out var beta) == ProfileNameStatus.Ok && beta is not null;
            var switched = UserProfileStore.SwitchProfile("Alpha")?.Name == "Alpha" &&
                           UserProfileStore.GetCurrentProfile()?.Name == "Alpha";
            if (alpha is not null)
                UserProfileStore.SaveMidlevelResume(alpha, "1-5", "{\"resume\":true}");
            var renameStatus = ProfileNameStatus.NotFound;
            var renamed = UserProfileStore.TryRenameProfile("Alpha", "Gamma", out renameStatus) &&
                          renameStatus == ProfileNameStatus.Ok &&
                          UserProfileStore.GetCurrentProfile()?.Name == "Gamma" &&
                          UserProfileStore.LoadMidlevelResume(UserProfileStore.GetCurrentProfile()!)?.Payload == "{\"resume\":true}";
            var dupStatus = ProfileNameStatus.Ok;
            var duplicateRejected = !UserProfileStore.TryRenameProfile("Gamma", "Beta", out dupStatus) &&
                                    dupStatus == ProfileNameStatus.NameConflict &&
                                    UserProfileStore.GetCurrentProfile()?.Name == "Gamma";
            var deletedCurrent = UserProfileStore.DeleteProfile("Gamma") &&
                                 UserProfileStore.GetCurrentProfile()?.Name == "Beta";
            var deletedAll = UserProfileStore.DeleteProfile("Beta") && !UserProfileStore.ProfileExists() &&
                             UserProfileStore.GetCurrentProfile() is null &&
                             UserProfileStore.GetProfiles().Count == 0;
            Check("v1.1.7 multi-profile switch/rename/delete keep current, resume slot and uniqueness; deleting all leaves no profile (ProfileExists false)",
                createdA && createdB && switched && renamed && duplicateRejected && deletedCurrent && deletedAll);
        }
        finally
        {
            System.Environment.SetEnvironmentVariable("PVZ_PROFILE_PATH", previousPath);
            try
            {
                if (Directory.Exists(tempRoot))
                    Directory.Delete(tempRoot, recursive: true);
            }
            catch
            {
            }
        }
    }

}
