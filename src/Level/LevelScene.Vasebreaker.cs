using System;
using System.Collections.Generic;
using Godot;
using PVZGodotZP.UI.Menus;

namespace PVZGodotZP.Level;

/// <summary>R165 Puzzle-page Vasebreaker settlement + Puzzle select-page navigation.
/// The menu owns the page and profile store; this partial only records completion and asks
/// ChallengeMenuRoute to reopen the Puzzle page (DoBackToMain -> ShowChallengeScreen(PUZZLE)).</summary>
public sealed partial class LevelScene
{
    private const string VasebreakerSelectPage = "puzzle";
    private int _vasebreakerStreakPersisted;
    private bool _vasebreakerWasAlreadyBeaten;

    private bool IsVasebreakerPuzzleDefinition => _runtime != null && _runtime.IsVasebreakerPuzzleMode;

    /// <summary>Original gChallengeDefs.mChallengeName key for Vasebreaker P-SP levels.</summary>
    public static string VasebreakerNameKey(string? levelId)
    {
        if (string.Equals(levelId, "P-SP-ENDLESS", StringComparison.OrdinalIgnoreCase)) return "SCARY_POTTER_ENDLESS";
        if (levelId != null && levelId.StartsWith("P-SP-", StringComparison.OrdinalIgnoreCase) &&
            int.TryParse(levelId.AsSpan(5), out var n) && n >= 1 && n <= 9) return $"SCARY_POTTER_{n}";
        return string.Empty;
    }

    /// <summary>Original UpdatePlayerProfileForFinishingLevel for CHALLENGE_PAGE_PUZZLE:
    /// SP1..9 increment mChallengeRecords[index] (>=1 = trophy); ENDLESS never becomes beaten,
    /// it stores the best streak (completed stages). Nothing else on the adventure profile
    /// (Level, Unlocks, SeenPlants, AdventureFinished, taco/almanac state) is touched.</summary>
    private bool PersistVasebreakerCompletion(string source)
    {
        _awardSaveFailed = false;
        var key = _definition.Id;
        try
        {
            var profile = UserProfileStore.LoadOrCreate();
            var before = UserProfileStore.GetChallengeRecord(profile, key);
            _vasebreakerWasAlreadyBeaten = before > 0;
            if (_runtime.IsVasebreakerEndless)
            {
                var streak = Math.Max(0, _runtime.ScaryPotterClearedStages);
                UserProfileStore.ApplyChallengeRecord(profile, key, streak, ChallengeRecordUpdate.Maximum);
                _vasebreakerWasAlreadyBeaten = false; // ENDLESS never awards a one-time trophy
                _vasebreakerStreakPersisted = Math.Max(_vasebreakerStreakPersisted, streak);
            }
            else
            {
                UserProfileStore.ApplyChallengeRecord(profile, key, 1, ChallengeRecordUpdate.Add);
                // 1051 UpdatePlayerProfileForFinishingLevel 1403-1418: aUnlockedNewChallenge
                // (= !HasBeatenChallenge before) sets mHasNewScaryPotter for the next page open;
                // the source clears it for Scary Potter 3 while Adventure is unfinished.
                if (ChallengeMenuCatalog.MarksNewScaryPotter(key, profile.AdventureFinished, before))
                    profile.HasNewScaryPotter = true;
            }
            UserProfileStore.Save(profile);
            UserProfileStore.ClearMidlevelResume(profile);
            _awardSavedLevel = profile.Level;
            _awardSavedAdventureFinished = profile.AdventureFinished;
            _awardCompletionPersisted = true;
            _awardNextLevelId = string.Empty;
            GD.Print($"LEVEL vasebreaker COMPLETION saved source={source} key={key} recordBefore={before} " +
                     $"clearedStages={_runtime.ScaryPotterClearedStages} alreadyBeaten={_vasebreakerWasAlreadyBeaten} " +
                     $"adventureLevel={profile.Level} adventureFinished={profile.AdventureFinished} " +
                     $"noAdventureAdvance=true path={ProjectSettings.GlobalizePath(UserProfileStore.ProfilePath)}");
            return true;
        }
        catch (Exception exception)
        {
            _awardSaveFailed = true;
            _awardCompletionPersisted = false;
            GD.PrintErr($"LEVEL vasebreaker COMPLETION save failed source={source}: {exception.Message}");
            return false;
        }
    }

    /// <summary>Called right after PersistLevelCompletion for a Won SP1..9 board. First clear
    /// (trophy drop + new record) keeps the native GOT_TROPHY AwardScreen; a replay returns
    /// straight to the Puzzle page like LawnApp::CheckForGameEnd 1468-1484.</summary>
    private void ContinueVasebreakerAfterWin(string source)
    {
        if (!IsVasebreakerPuzzleDefinition || _runtime.IsVasebreakerEndless) return;
        if (!_vasebreakerWasAlreadyBeaten)
        {
            GD.Print($"LEVEL vasebreaker first trophy source={source} key={_definition.Id} -> GOT_TROPHY AwardScreen");
            return;
        }
        if (_runtime.Phase != LevelPhase.Won || _awardNextLevelRequested) return;
        _awardNextLevelRequested = true;
        GD.Print($"LEVEL vasebreaker replay source={source} key={_definition.Id} -> Puzzle page (no AwardScreen)");
        GetNodeOrNull<Node>("/root/AudioDirector")?.Call("StopSfx", "win");
        _audio.StopMusic(0.2f);
        if (_selfTest || !IsInsideTree()) return;
        CallDeferred(nameof(ReturnAfterVasebreakerWinNoAward));
    }

    private void ReturnAfterVasebreakerWinNoAward()
    {
        if (!IsInsideTree() || _runtime == null || _runtime.Phase != LevelPhase.Won) return;
        ReturnToVasebreakerSelectPage("replay-no-award");
    }

    private void ReturnToVasebreakerSelectPage(string source)
    {
        GD.Print($"LEVEL vasebreaker RETURN source={source} page={VasebreakerSelectPage}");
        ChallengeMenuRoute.ReturnToSelectPage(VasebreakerSelectPage);
    }

    /// <summary>R165 ENDLESS streak persistence while the run continues: every stage completed
    /// raises RecordChallenge(P-SP-ENDLESS, completedStages, Maximum) (PuzzleSaveStreak 5061-5073).
    /// SP1..9 only reaches Phase.Won and is settled by PersistVasebreakerCompletion instead.</summary>
    private void SyncVasebreakerProgress()
    {
        if (_runtime == null || !_runtime.IsVasebreakerEndless || _selfTest) return;
        var cleared = _runtime.ScaryPotterClearedStages;
        if (cleared < _vasebreakerStreakPersisted) _vasebreakerStreakPersisted = cleared; // rebuilt runtime/restart
        if (cleared <= _vasebreakerStreakPersisted) return;
        try
        {
            var stored = UserProfileStore.RecordChallenge(_definition.Id, cleared, ChallengeRecordUpdate.Maximum);
            _vasebreakerStreakPersisted = cleared;
            GD.Print($"LEVEL vasebreaker ENDLESS streak persisted key={_definition.Id} cleared={cleared} stored={stored}");
        }
        catch (Exception exception)
        {
            GD.PrintErr($"LEVEL vasebreaker ENDLESS streak save failed: {exception.Message}");
        }
    }

    /// <summary>v1.2.7 v1127-mobile-save: Scary Potter ENDLESS completed a round and the new pots
    /// are fully populated (incl. the award-stage fade path). Save the new-round resume slot.
    /// No-op in selftest and while a resume prompt/pending restore is active.</summary>
    private void OnScaryPotterEndlessRoundStarted()
    {
        _roundAutoSaveCount++;
        if (_selfTest || _resumePrompt || _pendingResume != null) return;
        var saved = SaveCurrentLevelResume("vasebreaker-round-save");
        GD.Print($"LEVEL vasebreaker ENDLESS round auto-save saved={saved} stage={_runtime?.ScaryPotterStage} " +
                 $"cleared={_runtime?.ScaryPotterClearedStages} pots={_runtime?.ScaryPotterPotCount} tick={_runtime?.Tick} battle={_runtime?.BattleTick}");
    }
}
