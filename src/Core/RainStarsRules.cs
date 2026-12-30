using System;
using System.Collections.Generic;

namespace PVZGodotZP.Core;

/// <summary>
/// 1051 Seeing Stars (GAMEMODE_CHALLENGE_SEEING_STARS) pure rules.
/// Source: Challenge.cpp 259-262 StartLevel advice, 1990-2002 GetArtChallengeSeed,
/// Challenge.h 509-516 gArtChallengeStarFruit, Challenge.cpp 2039-2060
/// CheckForCompleteArtChallenge, 2062-2085 DrawArtChallenge, 2184-2196 PlantAdded,
/// 2227-2241 CanPlantAt, LawnApp.cpp 2044-2053 IsArtChallenge,
/// LawnApp.cpp 2032-2042 IsContinuousChallenge, Board.cpp 914/9119/etc.
/// </summary>
public static class SeeingStarsRules
{
    public const int Columns = 9;
    public const int Rows = 5;
    public const string TargetSeedId = "STARFRUIT";
    public const string LilyPadSeedId = "LILY_PAD";
    public const string PumpkinSeedId = "PUMPKIN";

    // v1.0.28 M05: authoritative EN 1.0.0.1051 global gArtChallengeStarFruit (Challenge.cpp
    // 279-286, address 0x6A3410) is row-major, zero-based: row0 col3; row1 col3,4; row2
    // col2..6; row3 col3,4,5; row4 col3,6 = 13 Starfruits. The old port copied the Portable
    // copy's Challenge.h inline constexpr, which has an extra (col1,row2) and therefore drew
    // and required 14 Starfruits (an extra ghost cell + extra required plant vs 1051).
    private static readonly (int Column, int Row)[] TargetCells =
    {
        (3, 0),
        (3, 1), (4, 1),
        (2, 2), (3, 2), (4, 2), (5, 2), (6, 2),
        (3, 3), (4, 3), (5, 3),
        (3, 4), (6, 4),
    };

    public static IReadOnlyList<(int Column, int Row)> Cells => TargetCells;
    public const int TargetCount = 13;

    public static bool IsTargetCell(int column, int row)
    {
        for (var i = 0; i < TargetCells.Length; i++)
        {
            if (TargetCells[i].Column == column && TargetCells[i].Row == row)
                return true;
        }
        return false;
    }

    /// <summary>Challenge::GetArtChallengeSeed: STARFRUIT on every outlined cell, null elsewhere.</summary>
    public static string? TargetSeedAt(int column, int row) =>
        column >= 0 && column < Columns && row >= 0 && row < Rows && IsTargetCell(column, row)
            ? TargetSeedId : null;

    /// <summary>Challenge::CanPlantAt 2227-2234: on an art cell only the target seed, LilyPad or
    /// Pumpkin are allowed; every other seed returns PLANTING_NOT_ON_ART.</summary>
    public static bool CanPlantOnTarget(string? seedId) =>
        string.Equals(seedId, TargetSeedId, StringComparison.OrdinalIgnoreCase) ||
        string.Equals(seedId, LilyPadSeedId, StringComparison.OrdinalIgnoreCase) ||
        string.Equals(seedId, PumpkinSeedId, StringComparison.OrdinalIgnoreCase);
}

/// <summary>
/// 1051 It's Raining Seeds (GAMEMODE_CHALLENGE_RAINING_SEEDS) pure rules.
/// Source: Challenge.cpp 119-123 InitLevel (counter 100 + FOLEY_RAIN), 1683-1710
/// UpdateRainingSeeds, 2363-2373 InitZombieWaves (8-type pool), 2786-2834 DrawRain;
/// Coin.cpp 324-328 COIN_MOTION_FROM_SKY_SLOW; LawnApp.cpp 2164-2175
/// IsChallengeWithoutSeedBank; Board.cpp 5203-5220 UpdateSunSpawning, 6357-6360 storm
/// render item, 8625-8638 HasConveyorBeltSeedBank, 8640-8653 GetNumSeedsInBank.
/// </summary>
public static class RainingSeedsRules
{
    public const int FirstCounter = 100;
    public const int CounterMin = 500;
    public const int CounterMaxInclusive = 999;
    public const int SpawnXMin = 100;
    public const int SpawnXMaxInclusive = 649;
    public const int SpawnY = 60;
    public const float SkyVelocityY = 0.33f;
    public const int GroundMin = 300;
    public const int GroundRange = 250;
    public const int DisappearTicks = 750;
    public const int FadeTicks = 15;

    // UpdateRainingSeeds 1696-1705: rejected seeds include Plant::IsUpgrade(5123-5134)
    // and these explicit exclusions. Legacy seed ids match the port's plants.json.
    private static readonly HashSet<string> ExcludedSeedIds = new(StringComparer.OrdinalIgnoreCase)
    {
        "GATLING_PEA", "WINTER_MELON", "TWIN_SUNFLOWER", "SPIKEROCK",
        "COB_CANNON", "GOLD_MAGNET", "GLOOM_SHROOM", "CATTAIL", // Plant::IsUpgrade
        "SUNFLOWER", "COFFEE_BEAN", "UMBRELLA_LEAF", "SUN_SHROOM", "IMITATER",
    };

    // LawnApp::HasSeedType 2274-2307 store plants: owned via mPurchases, not the level count.
    private static readonly HashSet<string> StoreSeedIds = new(StringComparer.OrdinalIgnoreCase)
    {
        "GATLING_PEA", "TWIN_SUNFLOWER", "GLOOM_SHROOM", "CATTAIL", "WINTER_MELON",
        "GOLD_MAGNET", "SPIKEROCK", "COB_CANNON", "IMITATER",
    };

    public static bool IsExcludedSeedId(string seedId) => ExcludedSeedIds.Contains(seedId);
    public static bool IsStorePlant(string seedId) => StoreSeedIds.Contains(seedId);

    /// <summary>LawnApp::GetSeedsAvailable 2262-2272: finished adventure 49; otherwise
    /// GetAwardSeedForLevel (capped at 40, matching SeedChooserPolicy.RetailSeedsAvailable).</summary>
    public static int RetailSeedsAvailable(bool adventureFinished, int level)
    {
        if (adventureFinished || level > 50)
            return 49;
        var clamped = Math.Clamp(level, 1, 50);
        var n = clamped - 1;
        var sub = n % 10 + 1;
        var award = sub + (n / 10) * 8;
        if (sub < 10)
        {
            if (sub > 4) award -= 1;
        }
        else
        {
            award -= 2;
        }
        return Math.Min(award, 40);
    }

    /// <summary>EN 1.0.0.1051 Challenge.cpp:1948 calls TodAnimateCurve(0, 18,
    /// CountPlantByType(SEED_LILYPAD), 30, 1, CURVE_LINEAR). TodCommon.cpp:413-415 returns
    /// FloatRoundToInt (round half away from zero), not a C++ int truncation. For positive
    /// values this is floor(value + 0.5): count 2 gives round(26.777...) = 27.</summary>
    public static int LilyPadChance(int lilyPadCount)
    {
        var input = Math.Clamp(lilyPadCount, 0, 18);
        var value = 30 + (1 - 30) * (input / 18.0);
        return (int)Math.Floor(value + 0.5);
    }

    public static bool LilyPadOverrideRoll(int lilyPadCount, int rand100) =>
        rand100 < LilyPadChance(lilyPadCount);

    /// <summary>Coin.cpp 324-328: FROM_SKY_SLOW velY 0.33, velX 0, ground Rand(250)+300;
    /// draw uses COIN_MOTION_FROM_SKY_SLOW with no gravity/wall bounce/scale growth.</summary>
    public static float SkyGroundY(int rand250) => GroundMin + Math.Clamp(rand250, 0, GroundRange - 1);
}
