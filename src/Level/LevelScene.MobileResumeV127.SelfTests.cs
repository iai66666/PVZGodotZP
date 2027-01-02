using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.UI.Menus;

namespace PVZGodotZP.Level;

/// <summary>v1.2.7 v1127-mobile-save: mobile suspend/back notification saves + endless per-round
/// auto-save. Runs from the clean 1-1 selftest (isolated profile), temporarily clearing the
/// _selfTest guard so the real save handlers execute against the temp profile; every touched
/// resume slot and ChallengeRecords entry is restored at the end. Covers: real
/// Notification(APPLICATION_PAUSED / WM_GO_BACK_REQUEST / FOCUS_OUT / WM_CLOSE_REQUEST) saves;
/// _resumePrompt guard; paused tree; IZ endless two production round transitions -> auto-save
/// stage=2/cleared=2/counter=0/brains=5 -> fresh runtime V2 direct restore digest equal;
/// SP endless two real phase-complete/fade/clear/populate rounds -> auto-save stage=2/cleared=2/
/// pots=35 -> direct restore; survival gets no extra round save; ChallengeRecords max kept.</summary>
public sealed partial class LevelScene
{
    private void V127Check(string name, bool ok, string detail)
    {
        Check(name, ok);
        GD.Print($"V1127 {(ok ? "ok" : "fail")} {name} :: {detail}");
    }

    private void RunMobileResumeV127SelfTests()
    {
        GD.Print("LEVEL MOBILE RESUME V127 SELFTEST begin");
        var prevDefinition = _definition; var prevPlan = _plan; var prevLevelId = _levelId; var prevResume = _pendingResume;
        var prevChooserSelection = _chooserSelection.ToList(); var prevChooserPolicy = _chooserPolicyOverride;
        var prevSelfTest = _selfTest;
        var profile0 = UserProfileStore.LoadOrCreate();
        var prevIzSlot = UserProfileStore.LoadModeResume(profile0, "izombie-endless")?.Payload;
        var prevSpSlot = UserProfileStore.LoadModeResume(profile0, "P-SP-ENDLESS")?.Payload;
        var prevRecords = new Dictionary<string, int>(profile0.ChallengeRecords, StringComparer.OrdinalIgnoreCase);
        try
        {
            // The clean 1-1 selftest runs with _selfTest=true; the notification/round-save handlers
            // intentionally skip selftests. Temporarily clear only that guard and use the isolated
            // selftest profile (PVZ_PROFILE_PATH set by the selftest guard) for the real save path.
            _selfTest = false;
            var profile = UserProfileStore.LoadOrCreate();
            profile.ChallengeRecords["izombie-endless"] = Math.Max(77, profile.ChallengeRecords.TryGetValue("izombie-endless", out var oldRec) ? oldRec : 0);
            UserProfileStore.Save(profile);

            // ---------------- A. IZ endless: notification saves ----------------
            V126LoadLevel("izombie-endless");
            var rt = _runtime!;
            V127Check("v1127 IZ endless fixture reaches real Battle", rt.Phase == LevelPhase.Battle && rt.IZombieActive, $"phase={rt.Phase} tick={rt.Tick}");
            if (rt.Phase != LevelPhase.Battle) return;
            profile = UserProfileStore.LoadOrCreate();
            UserProfileStore.ClearModeResume(profile, "izombie-endless");
            Notification((int)Node.NotificationApplicationPaused);
            var slotPaused = UserProfileStore.LoadModeResume(UserProfileStore.LoadOrCreate(), "izombie-endless");
            var parsePaused = false; LevelMidlevelSnapshot? snapPaused = null; var errPaused = string.Empty;
            if (slotPaused is not null) parsePaused = LevelRuntime.TryParseMidlevelSnapshot(slotPaused.Payload, out snapPaused, out errPaused);
            V127Check("v1127 mobile IZ: Notification(APPLICATION_PAUSED) saves the mode resume slot (parseable V2 snapshot, Phase=Battle, FullState present)",
                slotPaused is not null && parsePaused && snapPaused is { Version: >= 2, FullState: not null, Phase: "Battle" },
                $"slot={(slotPaused != null)} parse={parsePaused} version={(parsePaused ? snapPaused!.Version : -1)} full={(parsePaused && snapPaused!.FullState != null)} err={errPaused}");
            Notification((int)Node.NotificationWMGoBackRequest);
            var slotBack = UserProfileStore.LoadModeResume(UserProfileStore.LoadOrCreate(), "izombie-endless");
            var parseBack = false; LevelMidlevelSnapshot? snapBack = null; var errBack = string.Empty;
            if (slotBack is not null) parseBack = LevelRuntime.TryParseMidlevelSnapshot(slotBack.Payload, out snapBack, out errBack);
            V127Check("v1127 mobile IZ: Notification(WM_GO_BACK_REQUEST) saves the resume slot (V2 parseable)",
                slotBack is not null && parseBack && snapBack is { Version: >= 2, FullState: not null, Phase: "Battle" }, $"version={(parseBack ? snapBack!.Version : -1)} err={errBack}");
            // Desktop paths unchanged.
            profile = UserProfileStore.LoadOrCreate(); UserProfileStore.ClearModeResume(profile, "izombie-endless");
            Notification((int)Node.NotificationApplicationFocusOut);
            var slotFocus = UserProfileStore.LoadModeResume(UserProfileStore.LoadOrCreate(), "izombie-endless");
            V127Check("v1127 desktop: Notification(APPLICATION_FOCUS_OUT) desktop save path unchanged (slot written)", slotFocus is not null, $"slot={(slotFocus != null)}");
            profile = UserProfileStore.LoadOrCreate(); UserProfileStore.ClearModeResume(profile, "izombie-endless");
            Notification((int)Node.NotificationWMCloseRequest);
            var slotClose = UserProfileStore.LoadModeResume(UserProfileStore.LoadOrCreate(), "izombie-endless");
            V127Check("v1127 desktop: Notification(WM_CLOSE_REQUEST) desktop save path unchanged (slot written)", slotClose is not null, $"slot={(slotClose != null)}");
            // _resumePrompt guard: neither pause nor back may overwrite the authoritative slot.
            Notification((int)Node.NotificationApplicationPaused);
            var payloadBefore = UserProfileStore.LoadModeResume(UserProfileStore.LoadOrCreate(), "izombie-endless")?.Payload ?? string.Empty;
            _resumePrompt = true;
            Notification((int)Node.NotificationApplicationPaused);
            Notification((int)Node.NotificationWMGoBackRequest);
            var payloadAfter = UserProfileStore.LoadModeResume(UserProfileStore.LoadOrCreate(), "izombie-endless")?.Payload ?? string.Empty;
            _resumePrompt = false;
            V127Check("v1127 mobile: while _resumePrompt is open neither APPLICATION_PAUSED nor WM_GO_BACK_REQUEST overwrites the resume slot",
                payloadBefore.Length > 0 && payloadAfter == payloadBefore, $"before={payloadBefore.Length} after={payloadAfter.Length} same={payloadAfter == payloadBefore}");
            // Saving while the tree is paused (pause menu open) still works.
            profile = UserProfileStore.LoadOrCreate(); UserProfileStore.ClearModeResume(profile, "izombie-endless");
            GetTree().Paused = true;
            Notification((int)Node.NotificationApplicationPaused);
            var slotPausedTree = UserProfileStore.LoadModeResume(UserProfileStore.LoadOrCreate(), "izombie-endless");
            GetTree().Paused = false;
            V127Check("v1127 mobile: APPLICATION_PAUSED also saves when the SceneTree is paused (pause menu open)", slotPausedTree is not null, $"slot={(slotPausedTree != null)}");

            // ---------------- B. IZ endless: per-round auto-save ----------------
            profile = UserProfileStore.LoadOrCreate(); UserProfileStore.ClearModeResume(profile, "izombie-endless");
            rt = _runtime!; _roundAutoSaveCount = 0;
            V126Set(rt, "_izombieNextStageCounter", 1); rt.Step();
            V126Set(rt, "_izombieNextStageCounter", 1); rt.Step();
            var izSlot = UserProfileStore.LoadModeResume(UserProfileStore.LoadOrCreate(), "izombie-endless");
            var izParse = false; LevelMidlevelSnapshot? izSnap = null; var izErr = string.Empty;
            if (izSlot is not null) izParse = LevelRuntime.TryParseMidlevelSnapshot(izSlot.Payload, out izSnap, out izErr);
            var izToStage = _runtime!.IZombieStage;
            V127Check("v1127 IZ endless: two production round transitions auto-save after each fully built new round (2 saves, slot V2, live stage=2/cleared=2/counter=0)",
                _roundAutoSaveCount == 2 && izSlot is not null && izParse && izSnap is { Version: >= 2, FullState: not null, Phase: "Battle" } && izToStage == 2 && _runtime.IZombieClearedStages == 2 && _runtime.IZombieNextStageCounter == 0,
                $"roundAutoSaves={_roundAutoSaveCount} slot={(izSlot != null)} parsed={izParse} version={(izParse ? izSnap!.Version : -1)} stage={izToStage} cleared={_runtime.IZombieClearedStages} counter={_runtime.IZombieNextStageCounter} err={izErr}");
            if (izParse && izSnap is { FullState: not null })
            {
                RebuildActorsAndRuntime(); rt = _runtime!; rt.AutoDemo = false;
                var restored = TryRestoreFullStateDirect(izSnap, out var directErr);
                var digest = restored && rt.VerifyFullStateDigest(izSnap.FullState.Digest, out directErr);
                V127Check("v1127 IZ endless auto-saved slot: fresh runtime V2 direct restore gives stage=2/cleared=2/counter=0/brains=5/Battle and digest==saved",
                    restored && digest && rt.Phase == LevelPhase.Battle && rt.IZombieStage == 2 && rt.IZombieClearedStages == 2 && rt.IZombieNextStageCounter == 0 && rt.IZombieBrains.Count == 5,
                    $"restored={restored} digest={digest} stage={rt.IZombieStage} cleared={rt.IZombieClearedStages} counter={rt.IZombieNextStageCounter} brains={rt.IZombieBrains.Count} err={directErr}");
            }

            // ---------------- C. SP endless: notification + per-round auto-save ----------------
            V126LoadLevel("P-SP-ENDLESS");
            rt = _runtime!;
            if (rt.Phase != LevelPhase.Battle || !rt.ScaryPotterActive) { V127Check("v1127 SP endless fixture reaches real Battle", false, $"phase={rt.Phase} sp={rt.ScaryPotterActive}"); return; }
            profile = UserProfileStore.LoadOrCreate(); UserProfileStore.ClearModeResume(profile, "P-SP-ENDLESS");
            Notification((int)Node.NotificationApplicationPaused);
            var spPausedSlot = UserProfileStore.LoadModeResume(UserProfileStore.LoadOrCreate(), "P-SP-ENDLESS");
            var spPausedParse = false; LevelMidlevelSnapshot? spPausedSnap = null; var spPausedErr = string.Empty;
            if (spPausedSlot is not null) spPausedParse = LevelRuntime.TryParseMidlevelSnapshot(spPausedSlot.Payload, out spPausedSnap, out spPausedErr);
            V127Check("v1127 mobile SP: Notification(APPLICATION_PAUSED) saves the SP endless mode slot (parseable V2 Battle snapshot)",
                spPausedSlot is not null && spPausedParse && spPausedSnap is { Version: >= 2, FullState: not null, Phase: "Battle" }, $"parsed={spPausedParse} err={spPausedErr}");
            profile = UserProfileStore.LoadOrCreate(); UserProfileStore.ClearModeResume(profile, "P-SP-ENDLESS");
            rt = _runtime!; _roundAutoSaveCount = 0;
            var phaseComplete = typeof(LevelRuntime).GetMethod("ScaryPotterPuzzlePhaseComplete", BindingFlags.Instance | BindingFlags.NonPublic)!;
            for (var round = 0; round < 2; round++)
            {
                var beforeStage = rt.ScaryPotterStage;
                phaseComplete.Invoke(rt, new object[] { 0, 0 });
                if (rt.ScaryPotterEndlessAwardPending)
                {
                    var award = rt.Coins.Where(c => c.Kind is CoinKind.AwardMoneyBag or CoinKind.AwardBagDiamond && !c.Collected).OrderByDescending(c => c.Id).FirstOrDefault();
                    if (award.Id != 0) rt.CollectCoinAt(new Vector2(award.X + 10f, award.Y + 10f));
                }
                for (var step = 0; step < 1400 && rt.ScaryPotterStage == beforeStage; step++) rt.Step();
            }
            var spSlot = UserProfileStore.LoadModeResume(UserProfileStore.LoadOrCreate(), "P-SP-ENDLESS");
            var spParse = false; LevelMidlevelSnapshot? spSnap = null; var spErr = string.Empty;
            if (spSlot is not null) spParse = LevelRuntime.TryParseMidlevelSnapshot(spSlot.Payload, out spSnap, out spErr);
            V127Check("v1127 SP endless: two real phase-complete + 500-tick fade + PuzzleNextStageClear + ScaryPotterPopulate rounds auto-save after each new layout (2 saves; stage=2/cleared=2/pots=35/counter=0; slot V2)",
                _roundAutoSaveCount == 2 && spSlot is not null && spParse && spSnap is { Version: >= 2, FullState: not null, Phase: "Battle" } && rt.ScaryPotterStage == 2 && rt.ScaryPotterClearedStages == 2 && rt.ScaryPotterPotCount == 35 && (int)(V126Get(rt, "_scaryPotterNextStageCounter") ?? -1) == 0,
                $"roundAutoSaves={_roundAutoSaveCount} slot={(spSlot != null)} parsed={spParse} stage={rt.ScaryPotterStage} cleared={rt.ScaryPotterClearedStages} pots={rt.ScaryPotterPotCount} counter={V126Get(rt, "_scaryPotterNextStageCounter")} err={spErr}");
            if (spParse && spSnap is { FullState: not null })
            {
                RebuildActorsAndRuntime(); rt = _runtime!; rt.AutoDemo = false;
                var restoredSp = TryRestoreFullStateDirect(spSnap, out var spDirectErr);
                var spDigest = restoredSp && rt.VerifyFullStateDigest(spSnap.FullState.Digest, out spDirectErr);
                V127Check("v1127 SP endless auto-saved slot: fresh runtime V2 direct restore gives stage=2/cleared=2/pots=35/Battle and digest==saved",
                    restoredSp && spDigest && rt.Phase == LevelPhase.Battle && rt.ScaryPotterStage == 2 && rt.ScaryPotterClearedStages == 2 && rt.ScaryPotterPotCount == 35,
                    $"restored={restoredSp} digest={spDigest} stage={rt.ScaryPotterStage} cleared={rt.ScaryPotterClearedStages} pots={rt.ScaryPotterPotCount} err={spDirectErr}");
            }

            // ---------------- D. Survival unchanged + records max ----------------
            V126LoadLevel("survival-day");
            rt = _runtime!; _roundAutoSaveCount = 0;
            for (var i = 0; i < 60; i++) _runtime.Step();
            V127Check("v1127 survival: no extra per-round auto-save events (IZ/SP puzzle round events not raised; existing survival stage-end checkpoint untouched)",
                _roundAutoSaveCount == 0 && _runtime.IsSurvivalMode, $"roundAutoSaveEvents={_roundAutoSaveCount} survival={_runtime.IsSurvivalMode}");
            var afterProfile = UserProfileStore.LoadOrCreate();
            V127Check("v1127 ChallengeRecords max preserved: setting izombie-endless record 77 before the saves/round transitions is not lowered (records Sync logic untouched)",
                afterProfile.ChallengeRecords.TryGetValue("izombie-endless", out var recAfter) && recAfter >= 77, $"record={(afterProfile.ChallengeRecords.TryGetValue("izombie-endless", out var rv) ? rv : -1)}");
        }
        catch (Exception exception)
        {
            V127Check("v1127 mobile resume selftest did not throw", false, exception.GetType().Name + ": " + exception.Message + " @" + exception.StackTrace?.Split('\n').FirstOrDefault()?.Trim());
        }
        finally
        {
            GetTree().Paused = false;
            _selfTest = prevSelfTest;
            _definition = prevDefinition; _plan = prevPlan; _levelId = prevLevelId; _pendingResume = prevResume;
            _chooserSelection.Clear(); _chooserSelection.AddRange(prevChooserSelection); _chooserPolicyOverride = prevChooserPolicy;
            // Restore the touched resume slots and profile records to their pre-selftest values.
            try
            {
                var cleanupProfile = UserProfileStore.LoadOrCreate();
                UserProfileStore.ClearModeResume(cleanupProfile, "izombie-endless");
                UserProfileStore.ClearModeResume(cleanupProfile, "P-SP-ENDLESS");
                if (!string.IsNullOrEmpty(prevIzSlot)) UserProfileStore.SaveModeResume(cleanupProfile, "izombie-endless", prevIzSlot);
                if (!string.IsNullOrEmpty(prevSpSlot)) UserProfileStore.SaveModeResume(cleanupProfile, "P-SP-ENDLESS", prevSpSlot);
                cleanupProfile = UserProfileStore.LoadOrCreate();
                cleanupProfile.ChallengeRecords.Clear();
                foreach (var pair in prevRecords) cleanupProfile.ChallengeRecords[pair.Key] = pair.Value;
                UserProfileStore.Save(cleanupProfile);
            }
            catch (Exception restoreEx) { GD.PushWarning("v1127 selftest profile restore: " + restoreEx.Message); }
            RebuildActorsAndRuntime();
            if (_runtime is not null) _runtime.AutoDemo = false;
        }
        GD.Print($"LEVEL MOBILE RESUME V127 SELFTEST done passes={_selftestPasses} failures={_selftestFailures}");
    }
}
