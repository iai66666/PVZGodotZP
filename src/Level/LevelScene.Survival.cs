using System;
using System.Collections.Generic;
using Godot;
using PVZGodotZP.Data;
using PVZGodotZP.UI.Menus;

namespace PVZGodotZP.Level;

/// <summary>
/// R165 Survival settlement + Survival select-page navigation.
/// Survive points: ordinary/hard store the highest flags reached (5 normal / 10 hard = trophy);
/// Endless stores the longest streak (flags). Adventure progress / seeds / Level are never
/// touched. After a final clear the original LawnApp::CheckForGameEnd returns to the Survival
/// page unless a NEW challenge was unlocked after AdventureFinished (classic GOT_TROPHY AwardScreen).
/// </summary>
public sealed partial class LevelScene
{
    private const string SurvivalSelectPage = "survival";
    private int _survivalFlagsPersisted;
    private LevelRuntime? _survivalResumeRuntime;
    private int _survivalResumeStageSeen;
    /// <summary>Last drawn GameOverDialog strings (probe assertions for the survival-specific header/body).</summary>
    internal string GameOverLastTitle { get; private set; } = string.Empty;
    internal string GameOverLastBody { get; private set; } = string.Empty;

    private bool IsSurvivalDefinition => _runtime != null && _runtime.IsSurvivalMode;

    /// <summary>LawnApp::UpdatePlayerProfileForFinishingLevel for Survival (1378-1398): record only.</summary>
    private bool PersistSurvivalCompletion(string source)
    {
        _awardSaveFailed = false;
        if (_runtime == null || !_runtime.IsSurvivalMode)
            return false;
        var key = _definition.Id;
        try
        {
            var profile = UserProfileStore.LoadOrCreate();
            var before = UserProfileStore.GetChallengeRecord(profile, key);
            var flags = _runtime.SurvivalRecordValue;
            var stored = UserProfileStore.ApplyChallengeRecord(profile, key, flags, ChallengeRecordUpdate.Maximum);
            // 1051 UpdatePlayerProfileForFinishingLevel 1386-1401: when the final stage flips
            // HasBeatenChallenge false->true after HasFinishedAdventure, set mHasNewSurvival
            // unless GetNumTrophies(SURVIVAL) is 8 or 9 (those pages unlock the 8th/9th trophy
            // without the shake animation, matching source).
            var survivalEntry = SurvivalCatalog.FindEntry(key);
            var beatenBefore = survivalEntry != null && SurvivalCatalog.HasBeatenOriginal(survivalEntry, before);
            var beatenAfter = survivalEntry != null && SurvivalCatalog.HasBeatenOriginal(survivalEntry, stored);
            if (!beatenBefore && beatenAfter && profile.AdventureFinished)
            {
                var pageTrophies = ChallengeMenuCatalog.TrophiesGot(ChallengeMenuCatalog.PageSurvival, profile.ChallengeRecords);
                if (pageTrophies != 8 && pageTrophies != 9)
                    profile.HasNewSurvival = true;
            }
            UserProfileStore.Save(profile);
            UserProfileStore.ClearMidlevelResume(profile);
            _survivalFlagsPersisted = Math.Max(_survivalFlagsPersisted, stored);
            _awardSavedLevel = profile.Level;
            _awardSavedAdventureFinished = profile.AdventureFinished;
            _awardCompletionPersisted = true;
            _awardNextLevelId = string.Empty;
            GD.Print($"LEVEL SURVIVAL COMPLETION saved source={source} key={key} flags={flags} record {before}->{stored} " +
                     $"stage={_runtime.SurvivalStage} final={_runtime.IsFinalSurvivalStage} " +
                     $"adventureLevel={profile.Level} adventureFinished={profile.AdventureFinished} noAdventureAdvance=true " +
                     $"awardScreen={_runtime.SurvivalAwardScreenExpected} path={ProjectSettings.GlobalizePath(UserProfileStore.ProfilePath)}");
            return true;
        }
        catch (Exception exception)
        {
            _awardSaveFailed = true;
            _awardCompletionPersisted = false;
            GD.PrintErr($"LEVEL SURVIVAL COMPLETION save failed source={source}: {exception.Message}");
            return false;
        }
    }

    /// <summary>Best flags reached so far -> ChallengeRecords[levelId] = max(old, flags). Called each frame;
    /// writes only when the running best increases (Board::SurvivalSaveScore 5149-5164).</summary>
    private void SyncSurvivalProgress()
    {
        if (_runtime == null || !_runtime.IsSurvivalMode || _awardNextLevelRequested)
            return;
        // v1.0.28 Board::StartLevel (1051 Board.cpp 1690-1695): when a survival stage > 0
        // starts, the previous mid-level save is erased with
        // EraseFile(GetSavedGameName(gameMode, playerInfo->mId)) before the battle begins.
        // v1.1.6 V116-save: Board::StartLevel is called by LawnApp::StartPlaying (LawnApp.cpp
        // 431-436) when the next stage switches to SCENE_PLAYING — i.e. AFTER the repick
        // Intro/Chooser/LawnLay/ReadySetPlant cutscene, NOT at InitSurvivalStage. The counter==1
        // TryToSaveGame slot (TickSurvivalStageCounter -> SurvivalCheckpointRequested) therefore
        // stays valid through the whole repick cutscene; it is erased only on the first frame
        // the runtime is actually in Battle for a stage strictly past the one adopted at scene
        // start. Never erase while the Continue prompt is waiting (_resumePrompt) or while a
        // snapshot is pending replay (_pendingResume), and let a freshly replayed runtime adopt
        // its current stage without clearing. Lost/Won/restart/continue clear the slot elsewhere.
        if (!ReferenceEquals(_survivalResumeRuntime, _runtime))
        {
            _survivalResumeRuntime = _runtime;
            _survivalResumeStageSeen = _runtime.SurvivalStage;
        }
        if (SurvivalResumeSlotShouldClear(_survivalResumeStageSeen, _runtime.SurvivalStage, _runtime.Phase,
                _resumePrompt, _pendingResume != null))
        {
            _survivalResumeStageSeen = _runtime.SurvivalStage;
            if (!_selfTest && !_runtime.IsReplayingResume)
            {
                ClearCurrentLevelResume("survival-next-stage-battle-start");
                GD.Print($"LEVEL survival resume slot cleared at next-stage StartLevel (1051 Board::StartLevel 1690-1695) " +
                         $"level={_definition.Id} stage={_runtime.SurvivalStage} tick={_runtime.Tick} battle={_runtime.BattleTick}");
            }
        }
        if (_selfTest)
            return;
        var flags = _runtime.SurvivalFlagsCompleted;
        if (flags <= _survivalFlagsPersisted)
            return;
        try
        {
            var stored = UserProfileStore.RecordChallenge(_definition.Id, flags, ChallengeRecordUpdate.Maximum);
            _survivalFlagsPersisted = Math.Max(flags, stored);
            GD.Print($"LEVEL SURVIVAL record key={_definition.Id} flags={flags} stored={stored} stage={_runtime.SurvivalStage}");
        }
        catch (Exception exception)
        {
            GD.PrintErr($"LEVEL SURVIVAL record save failed: {exception.Message}");
        }
    }

    /// <summary>Called from _Process right after a Won was persisted (LawnApp::CheckForGameEnd 1484-1501).</summary>
    /// <summary>
    /// v1.1.6 V116-save: 1051 Board::StartLevel (Board.cpp 1682-1706, called by
    /// LawnApp::StartPlaying LawnApp.cpp 431-436 when the next stage becomes SCENE_PLAYING)
    /// erases the survival saved game for stage>0. That is AFTER the repick
    /// Intro/Chooser/LawnLay/ReadySetPlant cutscene, not at the InitSurvivalStage stage++
    /// (v1.0.28 S06 previously cleared too early — the counter==1 TryToSaveGame slot must stay
    /// valid while the player is in the repick cutscene). seenStage = the stage adopted when
    /// this runtime started (or last cleared); a clear is due only once currentStage > seenStage
    /// AND the runtime is actually in Battle (port StartBattle/StartSurvivalStageBattleMusic =
    /// Board::StartLevel). Never while the Continue prompt waits or a resume replay is pending.
    /// </summary>
    internal static bool SurvivalResumeSlotShouldClear(int seenStage, int currentStage, LevelPhase phase,
        bool resumePromptOpen, bool pendingResume) =>
        !resumePromptOpen && !pendingResume && currentStage > seenStage && phase == LevelPhase.Battle;

    private void ContinueSurvivalAfterWin(string source)
    {
        if (_runtime == null || !_runtime.IsSurvivalMode)
            return;
        if (_runtime.SurvivalAwardScreenExpected)
        {
            GD.Print($"LEVEL SURVIVAL new-trophy + AdventureFinished source={source} -> classic AwardScreen");
            return;
        }
        if (_runtime.Phase != LevelPhase.Won || _awardNextLevelRequested)
            return;
        _awardNextLevelRequested = true;
        GD.Print($"LEVEL SURVIVAL no-classic-award source={source} key={_definition.Id} " +
                 $"flags={_runtime.SurvivalRecordValue} firstClear={_runtime.SurvivalFirstClearThisSession} " +
                 $"adventureFinished={_runtime.SurvivalAdventureFinishedAtStart} -> Survival page");
        GetNodeOrNull<Node>("/root/AudioDirector")?.Call("StopSfx", "win");
        _audio.StopMusic(0.2f);
        if (_selfTest || !IsInsideTree())
            return;
        CallDeferred(nameof(ReturnAfterSurvivalWinNoAward));
    }

    private void ReturnAfterSurvivalWinNoAward()
    {
        if (!IsInsideTree() || _runtime == null || _runtime.Phase != LevelPhase.Won)
            return;
        ReturnToSurvivalSelectPage("no-classic-award");
    }

    private void ReturnToSurvivalSelectPage(string source)
    {
        GD.Print($"LEVEL SURVIVAL RETURN source={source} page={SurvivalSelectPage}");
        ChallengeMenuRoute.ReturnToSelectPage(SurvivalSelectPage);
    }

    /// <summary>R165: in-scene return from a survival GameOver / pause / Award after clicking Main Menu.</summary>
    private bool TryReturnToSurvivalSelectPage(string source)
    {
        if (_runtime == null || !_runtime.IsSurvivalMode)
            return false;
        ReturnToSurvivalSelectPage(source);
        return true;
    }
}
