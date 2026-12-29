using System;

namespace PVZGodotZP.Core;

/// <summary>Internal money kinds (original CoinType silver/gold/diamond). Internal value is
/// 1/5/100; the HUD shows GetMoneyString(value) = internal * 10 (e.g. $10/$50/$1000).</summary>
public enum CoinKind
{
    Silver = 0,
    Gold = 1,
    Diamond = 2,
    // R165 Vasebreaker ENDLESS level-award item coins (original CoinType COIN_AWARD_*).
    // They carry no direct wallet value: collection either fans out currency or grants
    // a potted-plant / chocolate reward (Coin.cpp 1047-1247).
    AwardMoneyBag = 3,
    AwardBagDiamond = 4,
    AwardPresent = 5,
    AwardChocolate = 6,
    // R166 original CoinType COIN_PRESENT_MINIGAMES / COIN_PRESENT_PUZZLE_MODE: first-time
    // Adventure 3-2 (level index 22) / 4-6 (index 36) unlock presents. Same Present.png art as
    // AwardPresent; collecting them sets PlayerInfo.mHasUnlockedMinigames / mHasUnlockedPuzzleMode.
    PresentMinigames = 7,
    PresentPuzzleMode = 8,
    // v1.0.8 Zen Garden loot (original COIN_PRESENT_PLANT / COIN_CHOCOLATE): physical board
    // presents that grant a main-garden potted plant / one chocolate charge on collect.
    PresentPlant = 9,
    Chocolate = 10,
}

/// <summary>Pure outcome of one Board::DropLootPiece classification. None = no physical drop.</summary>
public enum CoinDropOutcome
{
    None = 0,
    Silver = 1,
    Gold = 2,
    Diamond = 3,
    /// <summary>Whack-a-Zombie's exclusive sun window: three COIN_SUN (25 sun each), not wallet money.</summary>
    SunBurst = 4,
    /// <summary>Original Zen Garden potted-plant present (COIN_PRESENT_PLANT, Board::DropLootPiece).</summary>
    PresentPlant = 5,
    /// <summary>Original Zen Garden chocolate (COIN_CHOCOLATE, Board::DropLootPiece).</summary>
    Chocolate = 6,
}

/// <summary>How a coin moves (subset of original CoinMotion used by money coins in r66).</summary>
public enum CoinSpawnMotion
{
    /// <summary>COIN_MOTION_COIN: upward pop, 0.15 gravity, horizontal bounce, rests on ground.</summary>
    Coin = 0,
    /// <summary>COIN_MOTION_FROM_PRESENT: FanOutCoins sub-coin; friction 0.95 and auto Collect at age 80.</summary>
    FromPresent = 1,
    /// <summary>r119 COIN_MOTION_LAWNMOWER_COIN (Board::UpdateLevelEndSequence): no velocity
    /// and no fall; CoinInitialize calls Collect() immediately (mIsBeingCollected, ShowCoinBank).
    /// The 200/40-tick cadence and pitch are in MowerCoinSchedule / MowerCoinRules.</summary>
    LawnmowerCoin = 2,
}

/// <summary>
/// Inputs of the original Board::DropLootPiece classification. The caller owns the one
/// Rand(30000) draw and any earlier draws (Little Trouble Rand(4), column x5, etc.); this
/// struct only classifies the already-rolled DropHit with the original thresholds.
/// </summary>
public readonly record struct CoinDropRequest(
    int DropFactor,
    int DropHit,
    int PacketUpgrades = 0,
    int SunMoney = 0,
    bool WhackAZombie = false,
    int TotalSpawnedWaves = 0,
    int PottedPlantChance = 0,
    int ChocolateChance = 0,
    bool WallnutBowling = false,
    bool ApplyUpgradeCostCap = false,
    int WalletCoins = 0,
    int CoinsBeingCollected = 0,
    int UnusedMowers = 0,
    int NextUpgradeCost = 75);

/// <summary>
/// r66 coin rules mirrored from the reference implementation (PvZ-Portable Lawn/Coin.cpp,
/// Board.cpp:9116-9236, LawnApp.cpp:3128-3143, PlayerInfo.cpp AddCoins) and the r65 report.
/// No level id / actor id is consulted here: zombieValue arrives from the actor/zombie table
/// and all mode/environment inputs are explicit parameters.
/// </summary>
public static class CoinRules
{
    public const int SilverValue = 1;
    public const int GoldValue = 5;
    public const int DiamondValue = 100;
    public const int MaxWallet = 99999;
    public const int DropRollRange = 30000;
    public const int DropDiamondWidth = 14;
    public const int DropGoldWidth = 250;
    public const int DropSilverWidth = 2500;
    public const int DropWaveLimit = 70;
    public const int FirstCoinForcedHitDefault = 1000;
    /// <summary>1051 Board::DropLootPiece 9470-9478: GAMEMODE_CHALLENGE_COLUMN multiplies the
    /// Rand(30000) hit by 5 after the first-coin guarantee and before every threshold.</summary>
    public const int ColumnDropMultiplier = 5;
    public const int WhackSunChanceMin = 2500;
    public const int WhackSunChanceMaxHighSun = 2800;
    public const int WhackSunChanceMaxMidSun = 3100;
    public const int WhackSunChanceMaxLowSun = 3700;
    public const int WhackSunChanceMaxDefault = 5000;
    public const int SunBurstCount = 3;
    public const int SunBurstValue = 25;

    public const float CoinGravity = 0.15f;
    public const float PresentFriction = 0.95f;
    public const int PresentAutoCollectAge = 80;
    public const int CoinSize = 60;
    public const int BoardWidth = 800;
    public const float CoinBounceMin = 0.4f;
    public const float CoinBounceRange = 0.4f;
    public const int GroundClampMin = 80;
    public const int GroundClampMax = 521;
    public const int GroundOffset = 45;
    public const int GroundRandomRange = 20;
    public const int DefaultDisappearTicks = 750;
    public const int ExtendedDisappearTicks = 1500;
    public const int FadeTicks = 15;
    public const float CollectStepDivisor = 21f;
    public const float MoneyCollectArriveDistance = 12f;
    public const float CollectScaleFactor = 0.05f;
    public const float CollectScaleMin = 0.5f;
    public const float CollectAlphaFactor = 0.035f;
    public const float CollectAlphaMin = 0.35f;
    public const int CoinBankTargetX = 39;
    public const int CoinBankTargetY = 558;
    public const int CoinBankFadeTicks = 1000;
    public const int CoinBankBaseX = 57;
    public const int CoinBankTopY = 568;
    public const int CoinBankTextRightX = 173;
    public const int WhackExtraClickX = 15;
    public const int WhackExtraClickHeight = 30;

    /// <summary>Original StoreScreen::GetItemCost for STORE_ITEM_PACKET_UPGRADE, tiers 0..3
    /// (internal coins; 75 = $750 ... 8000 = $80,000). Exposed for the slot-cost loot cap and
    /// for the shop agent; buying the first tier is what switches the 14v diamond window on.</summary>
    public static readonly int[] PacketUpgradeCosts = { 75, 500, 2000, 8000 };

    public static int GetCoinValue(CoinKind kind) => kind switch
    {
        CoinKind.Silver => SilverValue,
        CoinKind.Gold => GoldValue,
        CoinKind.Diamond => DiamondValue,
        _ => 0,
    };

    public static bool IsMoney(CoinKind kind) => kind is CoinKind.Silver or CoinKind.Gold or CoinKind.Diamond;

    /// <summary>R165 original COIN_AWARD_MONEY_BAG / COIN_AWARD_BAG_DIAMOND / COIN_AWARD_PRESENT /
    /// COIN_AWARD_CHOCOLATE: zero-value level-award items with their own collection result.</summary>
    public static bool IsAwardItem(CoinKind kind) => kind is CoinKind.AwardMoneyBag or CoinKind.AwardBagDiamond
        or CoinKind.AwardPresent or CoinKind.AwardChocolate or CoinKind.PresentMinigames or CoinKind.PresentPuzzleMode;

    /// <summary>R166 COIN_PRESENT_MINIGAMES / COIN_PRESENT_PUZZLE_MODE: mode unlock presents.</summary>
    public static bool IsModeUnlockPresent(CoinKind kind) =>
        kind is CoinKind.PresentMinigames or CoinKind.PresentPuzzleMode;

    /// <summary>v1.0.8 normal (non-award) Zen Garden loot coins: COIN_PRESENT_PLANT / COIN_CHOCOLATE.</summary>
    public static bool IsZenGift(CoinKind kind) => kind is CoinKind.PresentPlant or CoinKind.Chocolate;

    /// <summary>Both present kinds that grant a potted plant and draw Present.png / PottedPlantIcon.</summary>
    public static bool IsZenPresent(CoinKind kind) => kind is CoinKind.PresentPlant or CoinKind.AwardPresent;

    /// <summary>Both chocolate kinds (normal drop and Vasebreaker award).</summary>
    public static bool IsZenChocolate(CoinKind kind) => kind is CoinKind.Chocolate or CoinKind.AwardChocolate;

    /// <summary>Coins whose Collect() grant a Zen item and then hold/fade without money flight.</summary>
    public static bool IsZenGiftCoin(CoinKind kind) => IsZenGift(kind) || kind is CoinKind.AwardPresent or CoinKind.AwardChocolate;

    public static bool IsMoneyOutcome(CoinDropOutcome outcome) =>
        outcome is CoinDropOutcome.Silver or CoinDropOutcome.Gold or CoinDropOutcome.Diamond;

    public static CoinKind? KindForOutcome(CoinDropOutcome outcome) => outcome switch
    {
        CoinDropOutcome.Silver => CoinKind.Silver,
        CoinDropOutcome.Gold => CoinKind.Gold,
        CoinDropOutcome.Diamond => CoinKind.Diamond,
        CoinDropOutcome.PresentPlant => CoinKind.PresentPlant,
        CoinDropOutcome.Chocolate => CoinKind.Chocolate,
        _ => null,
    };

    public static int ClampWallet(int coins) => Math.Clamp(coins, 0, MaxWallet);

    /// <summary>Original PlayerInfo::AddCoins clamp: both credits and purchases keep the wallet
    /// inside 0..99999 (callers check affordability before spending).</summary>
    public static int AddClamped(int coins, int delta)
    {
        var sum = (long)coins + delta;
        return (int)Math.Clamp(sum, 0L, MaxWallet);
    }

    /// <summary>Original StoreScreen::GetItemCost for extra seed slots; 0 when all four tiers are owned.</summary>
    public static int GetPacketUpgradeCost(int ownedTiers)
    {
        var tier = Math.Clamp(ownedTiers, 0, PacketUpgradeCosts.Length);
        return tier >= PacketUpgradeCosts.Length ? 0 : PacketUpgradeCosts[tier];
    }

    /// <summary>
    /// Original LawnApp::GetMoneyString: multiply the internal amount by 10 and insert commas
    /// only above 9999 (and a second separator above 999999). So internal 100 displays $1000,
    /// internal 300 displays $3000, internal 1000 displays $10,000, internal 99999 $999,990.
    /// </summary>
    public static string GetMoneyString(int internalCoins)
    {
        var value = (long)internalCoins * 10L;
        if (value > 999999L)
        {
            var millions = value / 1000000L;
            var thousands = (value - millions * 1000000L) / 1000L;
            var rest = value - (value / 1000L) * 1000L;
            return "$" + millions.ToString() + "," + thousands.ToString("D3") + "," + rest.ToString("D3");
        }
        if (value > 9999L)
        {
            var thousands = value / 1000L;
            var rest = value - thousands * 1000L;
            return "$" + thousands.ToString() + "," + rest.ToString("D3");
        }
        return "$" + value.ToString();
    }

    /// <summary>Original whack-a-zombie sun-window upper bound (inclusive) chosen by board sun.</summary>
    public static int WhackSunChanceMax(int sunMoney) =>
        sunMoney > 500 ? WhackSunChanceMaxHighSun
        : sunMoney > 350 ? WhackSunChanceMaxMidSun
        : sunMoney > 200 ? WhackSunChanceMaxLowSun
        : WhackSunChanceMaxDefault;

    /// <summary>
    /// Board::DropLootPiece classification after the shared Rand(30000) roll and optional
    /// first-coin / column adjustments. Returns the single original branch outcome.
    ///
    /// * Whack-a-Zombie checks its inclusive [2500v, chanceMax*v] sun window first.
    /// * totalSpawnedWaves &gt; 70 ends normal loot after the whack window.
    /// * Zen Garden potted/chocolate windows consume the low hit band when supplied (0 by default).
    /// * [c, c+14)*v is gold without any slot upgrade and diamond after >=1 slot upgrade.
    /// * [(c+250)*v, (c+2500)*v) is silver. Higher hits drop nothing.
    /// * Wall-nut Bowling discards money outcomes.
    /// * Optional first-time 2-1 style cap discards the outcome when its internal value plus
    ///   5 * unusedMowers + wallet + coins already flying to the bank reaches the next slot price.
    /// </summary>
    public static CoinDropOutcome ResolveDropLootPiece(in CoinDropRequest request)
    {
        var v = Math.Max(0, request.DropFactor);
        if (v == 0)
            return CoinDropOutcome.None;
        var hit = request.DropHit;

        if (request.WhackAZombie)
        {
            var sunMax = WhackSunChanceMax(request.SunMoney);
            if (hit >= WhackSunChanceMin * v && hit <= sunMax * v)
                return CoinDropOutcome.SunBurst;
        }

        if (request.TotalSpawnedWaves > DropWaveLimit)
            return CoinDropOutcome.None;

        var potted = Math.Max(0, request.PottedPlantChance);
        var chocolate = Math.Max(potted, request.ChocolateChance);
        CoinDropOutcome outcome;
        if (hit < potted * v)
            outcome = CoinDropOutcome.PresentPlant;
        else if (hit < chocolate * v)
            outcome = CoinDropOutcome.Chocolate;
        else if (hit < (chocolate + DropDiamondWidth) * v)
            outcome = request.PacketUpgrades >= 1 ? CoinDropOutcome.Diamond : CoinDropOutcome.Gold;
        else if (hit < (chocolate + DropGoldWidth) * v)
            outcome = CoinDropOutcome.Gold;
        else if (hit < (chocolate + DropSilverWidth) * v)
            outcome = CoinDropOutcome.Silver;
        else
            outcome = CoinDropOutcome.None;

        if (outcome == CoinDropOutcome.None)
            return CoinDropOutcome.None;
        if (request.WallnutBowling && IsMoneyOutcome(outcome))
            return CoinDropOutcome.None;

        if (request.ApplyUpgradeCostCap && request.NextUpgradeCost > 0)
        {
            var candidateValue = outcome switch
            {
                CoinDropOutcome.Silver => SilverValue,
                CoinDropOutcome.Gold => GoldValue,
                CoinDropOutcome.Diamond => DiamondValue,
                _ => 0,
            };
            var heldValue = (long)GoldValue * Math.Max(0, request.UnusedMowers) + request.WalletCoins +
                            request.CoinsBeingCollected;
            if (candidateValue + heldValue >= request.NextUpgradeCost)
                return CoinDropOutcome.None;
        }
        return outcome;
    }
}
