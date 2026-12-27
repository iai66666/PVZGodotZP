using System;
using System.Collections.Generic;
using PVZGodotZP.Core;

namespace PVZGodotZP.UI.Menus;

/// <summary>R166: the three original GameSelector mode unlock flags and their sources.</summary>
public enum ModeUnlockKind { None, Minigames, Puzzle, Survival }

/// <summary>
/// R166 pure rules copied from 1.0.0.1051:
///  - GameSelector::SyncProfile: HasFinishedAdventure() opens all three, otherwise the three
///    PlayerInfo flags mHasUnlockedMinigames / mHasUnlockedPuzzleMode / mHasUnlockedSurvivalMode.
///  - Board::DropLootPiece: first-time Adventure, mLevel 22 (3-2) or 36 (4-6), mCurrentWave > 5,
///    flag not set, no same present coin on the board -> drop COIN_PRESENT_MINIGAMES /
///    COIN_PRESENT_PUZZLE_MODE instead of the normal roll (returns before Rand(30000)).
///    Coin::Collect then sets the flag. There is no Survival present: finishing Adventure opens
///    all three (and the third coin type is unused in retail).
/// Legacy R165 profile Unlocks tokens (MINIGAMES / PUZZLE / SURVIVAL ...) are promoted to the
/// bool flags by NormalizeProfile so old saves keep their unlock.
/// </summary>
public static class ModeUnlockRules
{
    public const int MinigamesAdventureIndex = 22; // 3-2
    public const int PuzzleAdventureIndex = 36;    // 4-6
    public const int MidwaveThreshold = 5;         // mCurrentWave > 5

    public static readonly string[] MinigameTokens =
        { "MINIGAMES", "MINIGAME", "MODE_MINIGAMES", "HAS_UNLOCKED_MINIGAMES" };
    public static readonly string[] PuzzleTokens =
        { "PUZZLE", "PUZZLE_MODE", "MODE_PUZZLE", "HAS_UNLOCKED_PUZZLE_MODE" };
    public static readonly string[] SurvivalTokens =
        { "SURVIVAL", "SURVIVAL_MODE", "MODE_SURVIVAL", "HAS_UNLOCKED_SURVIVAL_MODE" };

    public static string[] TokensFor(ModeUnlockKind mode) => mode switch
    {
        ModeUnlockKind.Minigames => MinigameTokens,
        ModeUnlockKind.Puzzle => PuzzleTokens,
        ModeUnlockKind.Survival => SurvivalTokens,
        _ => Array.Empty<string>(),
    };

    public static bool HasLegacyToken(IReadOnlyList<string>? unlocks, ModeUnlockKind mode)
    {
        if (unlocks == null) return false;
        var tokens = TokensFor(mode);
        for (var i = 0; i < unlocks.Count; i++)
        {
            var value = unlocks[i];
            if (string.IsNullOrWhiteSpace(value)) continue;
            for (var t = 0; t < tokens.Length; t++)
                if (string.Equals(value.Trim(), tokens[t], StringComparison.OrdinalIgnoreCase))
                    return true;
        }
        return false;
    }

    /// <summary>Promote legacy Unlocks token(s) into the dedicated bool flags. Returns changed.</summary>
    public static bool PromoteLegacyUnlockTokens(UserProfile profile)
    {
        var changed = false;
        if (!profile.HasUnlockedMinigames && HasLegacyToken(profile.Unlocks, ModeUnlockKind.Minigames))
        { profile.HasUnlockedMinigames = true; changed = true; }
        if (!profile.HasUnlockedPuzzleMode && HasLegacyToken(profile.Unlocks, ModeUnlockKind.Puzzle))
        { profile.HasUnlockedPuzzleMode = true; changed = true; }
        if (!profile.HasUnlockedSurvivalMode && HasLegacyToken(profile.Unlocks, ModeUnlockKind.Survival))
        { profile.HasUnlockedSurvivalMode = true; changed = true; }
        return changed;
    }

    public static bool IsModeUnlocked(UserProfile? profile, ModeUnlockKind mode)
    {
        if (profile == null || mode == ModeUnlockKind.None) return false;
        if (profile.AdventureFinished) return true;
        var flag = mode switch
        {
            ModeUnlockKind.Minigames => profile.HasUnlockedMinigames,
            ModeUnlockKind.Puzzle => profile.HasUnlockedPuzzleMode,
            ModeUnlockKind.Survival => profile.HasUnlockedSurvivalMode,
            _ => false,
        };
        return flag || HasLegacyToken(profile.Unlocks, mode);
    }

    public static void SetUnlocked(UserProfile profile, ModeUnlockKind mode)
    {
        switch (mode)
        {
            case ModeUnlockKind.Minigames: profile.HasUnlockedMinigames = true; break;
            case ModeUnlockKind.Puzzle: profile.HasUnlockedPuzzleMode = true; break;
            case ModeUnlockKind.Survival: profile.HasUnlockedSurvivalMode = true; break;
        }
    }

    public static void UnlockAll(UserProfile profile)
    {
        profile.HasUnlockedMinigames = true;
        profile.HasUnlockedPuzzleMode = true;
        profile.HasUnlockedSurvivalMode = true;
    }

    /// <summary>Original Board::DropLootPiece unlock present for a first-time Adventure level index.</summary>
    public static CoinKind? MidwavePresentKind(int adventureIndex) => adventureIndex switch
    {
        MinigamesAdventureIndex => CoinKind.PresentMinigames,
        PuzzleAdventureIndex => CoinKind.PresentPuzzleMode,
        _ => null,
    };

    public static ModeUnlockKind KindForPresent(CoinKind kind) => kind switch
    {
        CoinKind.PresentMinigames => ModeUnlockKind.Minigames,
        CoinKind.PresentPuzzleMode => ModeUnlockKind.Puzzle,
        _ => ModeUnlockKind.None,
    };
}
