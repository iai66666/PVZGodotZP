using PVZGodotZP.Data;

namespace PVZGodotZP.Level;

public sealed partial class LevelRuntime
{
    private LevelRewardDefinition? _awardScreenRewardOverride;

    /// <summary>R165 finished-adventure replay (W5 5-1..5-8):
    /// Zombie::TrySpawnLevelAward 7203-7206 drops COIN_AWARD_MONEY_BAG instead of the first-clear
    /// seed packet / watering can; LawnApp::CheckForGameEnd 1453-1466 shows no AwardScreen and
    /// calls PreNewGame -> next level directly. 5-9 (note) and 5-10 (boss) keep their screens.
    /// </summary>
    public bool AdventureReplaySkipsAwardScreen =>
        _daveAdventureFinished && Definition.Type == "adventure" && Definition.Area == 5 && !IsMiniGameMode &&
        !IsSurvivalMode && !IsVasebreakerPuzzleMode && !IsBossLevelActive &&
        Definition.Reward is not { EffectiveKind: "note" };

    /// <summary>R165: the reward record that drives the AwardScreen presentation. Normally the
    /// dropped reward; for the 5-10 replay it is the credits note (AWARD_CREDITS_ZOMBIENOTE) while
    /// the physical drop is COIN_AWARD_MONEY_BAG (Zombie.cpp 7199-7202), so both are kept apart.
    /// </summary>
    public LevelRewardDefinition? AwardScreenReward => _awardScreenRewardOverride ?? _levelAwardReward ?? Definition.Reward;

    /// <summary>v1.0.18 1051 AwardScreen::StartButtonPressed 394-397: after the FIRST-CLEAR 5-10
    /// trophy page the persisted profile is Level==1 && HasFinishedAdventure, so the primary button
    /// kills that AwardScreen and shows a fresh AWARD_CREDITS_ZOMBIENOTE page (fade-in restarts
    /// at 180, credits-note reward record is Boss.ReplayReward; ROLL_CREDITS -> CreditScreen MV).</summary>
    public void ShowCreditsAwardNoteForFirstClear(LevelRewardDefinition creditsNoteReward)
    {
        _awardScreenRewardOverride = creditsNoteReward;
        AwardScreenTicks = 0; // AwardScreen ctor: mFadeInCounter = 180
    }

    public static LevelRewardDefinition BuildReplayMoneyBagReward() =>
        MiniGameChallengeRules.BuildAwardReward(MiniGameChallengeRules.MoneyBag);
}
