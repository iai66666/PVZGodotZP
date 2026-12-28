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
