using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using PVZGodotZP.Data;
using PVZGodotZP.UI.Menus;

namespace PVZGodotZP.Level;

/// <summary>R165 MiniGames: profile snapshot, challenge-only settlement and menu return.</summary>
public sealed partial class LevelScene
{
    private static int MiniGameRecordCount(UserProfile profile, string key)
    {
        if (profile.ChallengeRecords is null || string.IsNullOrWhiteSpace(key)) return 0;
        foreach (var pair in profile.ChallengeRecords)
            if (string.Equals(pair.Key, key, StringComparison.OrdinalIgnoreCase))
                return Math.Max(0, pair.Value);
        return 0;
    }

    /// <summary>LawnApp::TrophiesNeedForGoldSunflower 3273-3277 / Zombie::TrySpawnLevelAward
    /// 7174-7187: the 48th-trophy test uses GetNumTrophies(SURVIVAL)+GetNumTrophies(CHALLENGE)+
    /// GetNumTrophies(PUZZLE), i.e. HasBeatenChallenge trophies only. Older code counted every
    /// ChallengeRecords value &gt; 0, including partial survival flags, endless streaks and
    /// TREE_OF_WISDOM, so the 47-before / gold-sunflower award was wrong.</summary>
    private static int MiniGameTrophyCount(UserProfile profile) =>
        ChallengeMenuCatalog.TrophiesAllPages(profile.ChallengeRecords);

    private bool IsMiniGameDefinition =>
        _plan is not null && !string.IsNullOrWhiteSpace(_plan.ChallengeModeId);

    /// <summary>
    /// LawnApp::UpdatePlayerProfileForFinishingLevel 1365-1382 for the Challenge page:
    /// increment mChallengeRecords[currentIndex] only. Do NOT advance profile.Level, do NOT add
    /// seed unlocks/SeenPlants, do NOT finish Adventure, do NOT queue Almanac/Taco/store state.
    /// </summary>
    private bool PersistMiniGameCompletion(string source)
    {
        _awardSaveFailed = false;
        var key = _runtime?.ChallengeModeId ?? string.Empty;
        if (key.Length == 0)
        {
            _awardSaveFailed = true;
            return false;
        }
        try
        {
            var profile = UserProfileStore.LoadOrCreate();
            // Share mode-ui's canonical record update (Load latest -> Add -> Save).
            var before = UserProfileStore.GetChallengeRecord(profile, key);
            var after = UserProfileStore.ApplyChallengeRecord(profile, key, 1, ChallengeRecordUpdate.Add);
            // 1051 UpdatePlayerProfileForFinishingLevel 1425-1437: a newly beaten MiniGame
            // (!HasBeatenChallenge before -> record 0) plus HasFinishedAdventure sets
            // mHasNewMiniGame while GetNumTrophies(CHALLENGE) <= 17. Persisted in the profile;
            // ChallengeMenuScreen consumes it to play the 1051 lock-shake/open unlock animation.
            if (before <= 0 && profile.AdventureFinished)
            {
                var pageTrophies = ChallengeMenuCatalog.TrophiesGot(ChallengeMenuCatalog.PageMinigames, profile.ChallengeRecords);
                if (pageTrophies <= 17)
                    profile.HasNewMiniGame = true;
            }
            var previousLevel = profile.Level;
            var previousFinished = profile.AdventureFinished;
            UserProfileStore.Save(profile);
            UserProfileStore.ClearMidlevelResume(profile);
            _awardSavedLevel = profile.Level;
            _awardSavedAdventureFinished = profile.AdventureFinished;
            _awardCompletionPersisted = true;
            _awardNextLevelId = string.Empty;
            GD.Print($"LEVEL minigame COMPLETION saved source={source} key={key} record {before}->{after} " +
                     $"adventureLevel {previousLevel}->{profile.Level} adventureFinished {previousFinished}->{profile.AdventureFinished} " +
                     $"noSeedUnlock=true noAdventureAdvance=true path={ProjectSettings.GlobalizePath(UserProfileStore.ProfilePath)}");
            return true;
        }
        catch (Exception exception)
        {
            _awardSaveFailed = true;
            _awardCompletionPersisted = false;
            GD.PrintErr($"LEVEL minigame COMPLETION save failed source={source}: {exception.Message}");
            return false;
        }
    }

    private void ReturnToMiniGameSelectPage(string source)
    {
        GD.Print($"LEVEL minigame RETURN source={source} page={MiniGameCatalog.PageId}");
        ChallengeMenuRoute.ReturnToSelectPage(MiniGameCatalog.PageId);
    }

    /// <summary>1051 GameOverDialog::ButtonDepress 477-505 and ContinueDialog cancel 153-175:
    /// non-adventure modes go to ShowChallengeScreen(page) (direct ChallengeSelect, no GameSelector);
    /// Adventure goes to ShowGameSelector. Used only by GameOver (click/Esc) and the resume prompt's
    /// cancel. Pause "Leave Game" is NOT this path: NewOptionsDialog 309-329 calls DoBackToMain ->
    /// ShowGameSelector, so it uses ReturnToMainMenuFromPause below.</summary>
    private void ReturnToModeSelectorOrMain(string source)
    {
        if (_runtime != null && _runtime.IsSurvivalMode)
        {
            _audio.StopMusic(0.3f);
            ReturnToSurvivalSelectPage(source);
            return;
        }
        if (_runtime != null && _runtime.IsVasebreakerPuzzleMode)
        {
            _audio.StopMusic(0.3f);
            ReturnToVasebreakerSelectPage(source);
            return;
        }
        if (_runtime != null && _runtime.IsIZombiePuzzleMode)
        {
            _audio.StopMusic(0.3f);
            ReturnToIZombieSelectPage(source);
            return;
        }
        if (_runtime != null && _runtime.IsMiniGameMode)
        {
            _audio.StopMusic(0.3f);
            ReturnToMiniGameSelectPage(source);
            return;
        }
        if (_runtime != null && !_runtime.IsAdventureMode)
        {
            // 1051 ContinueDialog::ButtonDepress default branch (non-adventure, non-survival,
            // non-puzzle): ShowChallengeScreen(CHALLENGE_PAGE_CHALLENGE).
            _audio.StopMusic(0.3f);
            ReturnToMiniGameSelectPage(source);
            return;
        }
        GetTree().ChangeSceneToFile("res://src/Scenes/MainMenu.tscn");
    }

    /// <summary>1051 NewOptionsDialog::ButtonDepress MAIN_MENU 309-329 (confirm -> DoBackToMain ->
    /// ShowGameSelector): pause Leave Game returns to the normal tombstone GameSelector main menu,
    /// with NO pending ChallengeScreen page overlay (that overlay belongs to win/fail only).</summary>
    private void ReturnToMainMenuFromPause(string source)
    {
        GD.Print($"LEVEL pause LEAVE_GAME source={source} -> MainMenu/GameSelector (no pending challenge page)");
        ChallengeMenuRoute.ClearPendingPage();
        if (_selfTest || !IsInsideTree())
            return;
        GetTree().ChangeSceneToFile(ChallengeMenuRoute.MainMenuScenePath);
    }

    /// <summary>Called right after the Won transition was persisted. Original CheckForGameEnd 1485-1501:
    /// no classic AwardScreen for a repeat clear or for a clear before AdventureFinished; return to the
    /// MiniGames select page directly. The first-new-trophy + AdventureFinished case stays on AwardScreen.
    /// </summary>
    private void ContinueMiniGameAfterWin(string source)
    {
        if (_runtime == null || !_runtime.IsMiniGameMode)
            return;
        if (_runtime.MiniGameAwardScreenExpected)
        {
            GD.Print($"LEVEL minigame first trophy + AdventureFinished source={source} -> classic AwardScreen");
            return;
        }
        if (_runtime.Phase != LevelPhase.Won || _awardNextLevelRequested)
            return;
        _awardNextLevelRequested = true;
        GD.Print($"LEVEL minigame no-classic-award source={source} firstClear={_runtime.MiniGameFirstClearThisSession} " +
                 $"adventureFinished={_runtime.MiniGameAdventureFinishedAtStart} -> MiniGames page");
        GetNodeOrNull<Node>("/root/AudioDirector")?.Call("StopSfx", "win");
        _audio.StopMusic(0.2f);
        if (_selfTest || !IsInsideTree())
            return;
        CallDeferred(nameof(ReturnAfterMiniGameWinNoAward));
    }

    private void ReturnAfterMiniGameWinNoAward()
    {
        if (!IsInsideTree() || _runtime == null || _runtime.Phase != LevelPhase.Won)
            return;
        ReturnToMiniGameSelectPage("no-classic-award");
    }
}
