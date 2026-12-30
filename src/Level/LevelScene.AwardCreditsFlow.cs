using Godot;
using PVZGodotZP.UI.Credits;

namespace PVZGodotZP.Level;

/// <summary>
/// v1.0.16 AwardScreen AWARD_CREDITS_ZOMBIENOTE -> LawnApp::ShowCreditScreen() (1051
/// AwardScreen.cpp 363-366, LawnApp.cpp 539-560) route. The award presentation is owned by
/// LevelScene.AwardCredits.cs; the credits screen itself is CreditScreenOverlay.
/// </summary>
public sealed partial class LevelScene
{
    private CreditScreenOverlay? _awardCreditsScreen;
    public CreditScreenOverlay? AwardCreditsScreen => IsAwardCreditsOpen ? _awardCreditsScreen : null;
    public bool IsAwardCreditsOpen => _awardCreditsScreen != null && GodotObject.IsInstanceValid(_awardCreditsScreen);

    private void OpenAwardCreditsScreen(string source)
    {
        if (_runtime.Phase != LevelPhase.Won || IsAwardCreditsOpen)
            return;
        if (!IsAwardCreditsReward(_runtime.AwardScreenReward))
        {
            GD.PushWarning($"LEVEL award credits route called without credits reward source={source}");
            return;
        }
        _awardCreditsButtonHeld = false;
        var overlay = new CreditScreenOverlay
        {
            Name = "CreditScreenOverlay",
            Assets = _assets,
            Loc = _loc,
        };
        overlay.MainMenuRequested = () => OnAwardCreditsMainMenuRequested(overlay);
        AddChild(overlay);
        _awardCreditsScreen = overlay;
        GD.Print($"LEVEL award ROLL_CREDITS open source={source} note={_runtime.AwardScreenReward?.NoteId} " +
                 $"overlay={overlay.GetType().Name} phase={overlay.Phase}");
    }

    /// <summary>
    /// v1.0.18 1051 AwardScreen::StartButtonPressed 388-401 first-clear branch: after the 5-10
    /// silver trophy is persisted (profile Level=1 && AdventureFinished), the primary button kills
    /// the trophy AwardScreen and shows AWARD_CREDITS_ZOMBIENOTE. Only then ROLL_CREDITS opens the
    /// CreditScreen (the Sunflower "Zombies on Your Lawn" MV). A finished-adventure REPLAY already
    /// starts on the credits note page; this branch is exclusively the first-clear ending chain.
    /// </summary>
    private bool TryRedirectFirstClearAwardToCreditsNote(string source)
    {
        if (_runtime == null || _runtime.Phase != LevelPhase.Won) return false;
        if (!_awardCompletionPersisted || !_awardSavedAdventureFinished || _awardSavedLevel != 1) return false;
        if (_definition.Completion?.FinishesAdventure != true) return false;
        if (_definition.Boss is not { Enabled: true } boss || boss.ReplayReward is not { } creditsNote) return false;
        if (!IsAwardCreditsReward(creditsNote)) return false;
        if (IsAwardCreditsReward(_runtime.AwardScreenReward)) return false; // already the credits note page / replay
        if (IsAwardCreditsOpen) return false;
        // AwardScreen ctor(AWARD_CREDITS_ZOMBIENOTE): mFadeInCounter=180 (reset in runtime) and
        // IsPaperNote() -> mMusic->StopAllMusic(); PlayFoley(FOLEY_PAPER). No profile change here:
        // PersistLevelCompletion already did the final-level settlement (SetLevel(1), FinishedAdventure).
        _awardCreditsButtonHeld = false;
        _runtime.ShowCreditsAwardNoteForFirstClear(creditsNote);
        _audio.StopMusic(0f);
        _audio.PlayCue("paper");
        _awardNextLevelRequested = false;
        _awardScreenLayer?.QueueRedraw();
        _awardButtonGlowLayer?.QueueRedraw();
        _awardScreenFadeLayer?.QueueRedraw();
        GD.Print($"LEVEL award FIRST_CLEAR ending -> AWARD_CREDITS_ZOMBIENOTE source={source} level={_awardSavedLevel} " +
                 $"adventureFinished={_awardSavedAdventureFinished} reward={creditsNote.EffectiveKind}:{creditsNote.NoteId} fadeInTicks=0 music=stopped foley=paper");
        return true;
    }

    private void OnAwardCreditsMainMenuRequested(CreditScreenOverlay overlay)
    {
        if (!ReferenceEquals(_awardCreditsScreen, overlay))
            return;
        CloseAwardCreditsScreen();
        // 1051 CreditScreen::ButtonDepress(MainMenu) -> KillCreditScreen + DoBackToMain().
        // The already-persisted finished-adventure profile means no completion work is pending;
        // reuse the AwardScreen's existing main-menu route (releases award audio, scene change).
        ActivateAwardScreenMainMenu("credits-main-menu");
    }

    private void CloseAwardCreditsScreen()
    {
        var overlay = _awardCreditsScreen;
        _awardCreditsScreen = null;
        if (overlay != null && GodotObject.IsInstanceValid(overlay))
            overlay.QueueFree();
    }

}