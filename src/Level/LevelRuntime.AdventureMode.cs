namespace PVZGodotZP.Level;

public sealed partial class LevelRuntime
{
    /// <summary>EN 1051 LawnApp.cpp 2022-2025: IsAdventureMode() is mGameMode == GAMEMODE_ADVENTURE.
    /// MiniGame / Survival / ScaryPotter clones inherit type="adventure" from their base JSON but
    /// are not Adventure Mode. Adventure 1-5 / 2-5 / 3-5 keep a board minigameMode with an empty
    /// ChallengeModeId and are still Adventure Mode. Use this instead of Definition.Type for
    /// every LawnApp::IsAdventureMode()/IsFirstTimeAdventureMode() decision: Zen drop windows,
    /// roof pot advice, first-time rake dirt rows, mode-unlock presents, Zombologist.</summary>
    public bool IsAdventureMode =>
        Definition.Type == "adventure" && !IsMiniGameMode && !IsSurvivalMode && !IsVasebreakerPuzzleMode;

    /// <summary>EN 1051 LawnApp.cpp 2539-2542: IsFirstTimeAdventureMode() =
    /// IsAdventureMode() &amp;&amp; !HasFinishedAdventure().</summary>
    public bool IsFirstTimeAdventureMode => IsAdventureMode && !_daveAdventureFinished;
}
