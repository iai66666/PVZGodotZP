using System;
using System.Collections.Generic;

namespace PVZGodotZP.Data;

/// <summary>
/// R165 MiniGames reward semantics (Zombie::TrySpawnLevelAward 7248-7261 and
/// LawnApp::CheckForGameEnd 1485-1501 / AwardScreen start-button routing 497-501).
/// A standalone Challenge clear never advances Adventure or unlocks a seed. First clear
/// drops a trophy (or the gold sunflower when it is the 48th trophy); a repeat clear drops
/// a money bag. The classic AwardScreen appears only when the win unlocks a new trophy AND
/// Adventure is already finished; otherwise the game returns straight to the MiniGames page.
/// </summary>
public static class MiniGameChallengeRules
{
    public const string Trophy = "trophy";
    public const string MoneyBag = "money_bag";
    public const string GoldSunflower = "gold_sunflower";

    /// <summary>Zombie.cpp 7248-7261 ordering: HasBeatenChallenge first, then 48th trophy, else trophy.</summary>
    public static string SelectAwardKind(bool alreadyBeaten, int totalTrophiesBefore)
    {
        if (alreadyBeaten)
            return MoneyBag;
        if (Math.Max(0, totalTrophiesBefore) == 47)
            return GoldSunflower;
        return Trophy;
    }

    /// <summary>EN 1.0.0.1051 Challenge::SpawnLevelAward 2252-2267 (Beghouled/Twist, Slot Machine,
    /// Seeing Stars and every other Challenge-spawned award): a replay drops
    /// COIN_AWARD_MONEY_BAG; otherwise when TrophiesNeedForGoldSunflower()==1 (exactly 47
    /// trophies before, so this clear is the 48th) the physical coin is
    /// COIN_AWARD_GOLD_SUNFLOWER, else COIN_TROPHY. CN_V2 1.0.0.1051 0x424B13..0x424B42 compares
    /// the three-page total against 48 and uses coin type 22 (gold sunflower) / 8 (trophy);
    /// any other non-beaten total falls back to the trophy branch.</summary>
    public static string SelectChallengeSpawnAwardKind(bool alreadyBeaten, int totalTrophiesBefore = 0)
    {
        if (alreadyBeaten) return MoneyBag;
        if (Math.Max(0, totalTrophiesBefore) == 47) return GoldSunflower;
        return Trophy;
    }

    /// <summary>LawnApp.cpp 1489: a classic AwardScreen is shown only for a newly unlocked trophy after AdventureFinished.</summary>
    public static bool ShouldShowClassicAwardScreen(bool firstClear, bool adventureFinished) =>
        firstClear && adventureFinished;

    /// <summary>LawnApp::CanSpawnYetis 2422-2426: HasFinishedAdventure &amp;&amp; (mFinishedAdventure &gt;= 2 || mLevel &gt;= 40).
    /// AdventureClears is the persistent mFinishedAdventure count; old saves normalized by UserProfileStore have 1
    /// when AdventureFinished is true. The second-playthrough term therefore means clears&gt;=2.</summary>
    public static bool CanSpawnYetis(bool adventureFinished, int adventureClears, int profileLevel)
    {
        if (!adventureFinished) return false;
        var clears = Math.Max(1, adventureClears);
        return clears >= 2 || profileLevel >= 40;
    }

    /// <summary>UpdatePlayerProfileForFinishingLevel 1310-1317 for FINAL_LEVEL: mFinishedAdventure++.
    /// Legacy save normalized to AdventureClears=1 means the already-finished run counts once.</summary>
    public static int AdventureClearsAfterFinalClear(bool previouslyFinished, int previousClears) =>
        Math.Max(Math.Max(previousClears, previouslyFinished ? 1 : 0) + 1, 1);

    /// <summary>Reward record used by the generic runtime drop/AwardScreen presentation.</summary>
    /// <param name="challengePageTrophiesAfter">v1.0.28 V128-39: GetNumTrophies(CHALLENGE_PAGE_CHALLENGE)
    /// after this win (1051 AwardScreen.cpp:253); &gt;17 selects GET_MORE_TROPHIES instead of
    /// CHALLENGE_UNLOCKED for the GOT_TROPHY trophy page. -1 keeps the default unlock key.</param>
    public static LevelRewardDefinition BuildAwardReward(string kind, int challengePageTrophiesAfter = -1)
    {
        if (string.Equals(kind, MoneyBag, StringComparison.OrdinalIgnoreCase))
        {
            return new LevelRewardDefinition
            {
                Kind = MoneyBag,
                DropTexture = "moneybag_hi_res.png",
                DropScale = 0.5f,
                DropPickupEffect = "award_pickup_arrow",
                // Coin.cpp:272-277,903-909: IMAGE_MONEYBAG logical 91x78, hi_res182x171@.5
                // with aOffset(-mWidth/2,-mHeight/2)=(-45.5,-39) => visible centre coin+(45.5,46.5).
                // Pickup origin (Coin.cpp:510-519): mWidth/2+2=47.5, mHeight/2-60-2=-23.
                // Collect centre (Coin.cpp:1216 etc): mWidth/2,mHeight/2 = (45.5,39).
                DropOffsetX = 45.5f,
                DropOffsetY = 46.5f,
                DropPickupOffsetX = 47.5f,
                DropPickupOffsetY = -23f,
                DropCollectCenterX = 45.5f,
                DropCollectCenterY = 39f,
                AwardButtonLabelKey = "MAIN_MENU_BUTTON",
                AwardTitleKey = "GOT_TROPHY",
                Text = "",
            };
        }
        if (string.Equals(kind, GoldSunflower, StringComparison.OrdinalIgnoreCase))
        {
            // The original 48-trophy grand prize. Not reachable while only the 3 modes are
            // playable, but the record stays data-complete so a future full roster can use it.
            return new LevelRewardDefinition
            {
                Kind = GoldSunflower, // keep the kind distinct so FanOut selects 5 diamonds
                // Coin.cpp:122-126,927-933: COIN_AWARD_GOLD_SUNFLOWER uses the 2-cel strip's cel1
                // (157x269) at 0.6, aOffsetX=-5 → visible centre coin+(73.5,134.5).
                DropTexture = "Sunflower_trophy.png",
                DropTextureCelCount = 2,
                DropTextureCel = 1,
                DropScale = 0.6f,
                DropPickupEffect = "award_pickup_arrow",
                DropOffsetX = 73.5f,
                DropOffsetY = 134.5f,
                DropPickupOffsetX = 72.5f,
                DropPickupOffsetY = 34.5f,
                DropCollectCenterX = 78.5f,
                DropCollectCenterY = 134.5f,
                AwardTitleKey = "BEAT_GAME_MESSAGE1",
                AwardNameKey = "GOLD_SUNFLOWER_TROPHY",
                AwardDescriptionKey = "BEAT_GAME_MESSAGE2",
                AwardArt = "Sunflower_trophy_gold.png",
                // v1.0.28 V128-42 / 1051 AwardScreen.cpp:233-235:
                // TodDrawImageCelCenterScaledF(Sunflower_trophy cel1 157x269, 325, 65, 0.6).
                // DrawAwardBannerArt uses top-left coordinates: (325-94.2/2, 65-161.4/2) = (277.9,-15.7).
                AwardArtX = 277.9f,
                AwardArtY = -15.7f,
                AwardArtScale = 0.6f,
                AwardButtonLabelKey = "MAIN_MENU_BUTTON",
            };
        }
        return new LevelRewardDefinition
        {
            Kind = Trophy,
            DropTexture = "trophy_hi_res.png",
            DropScale = 0.5f,
            DropPickupEffect = "award_pickup_arrow",
            // Coin.cpp:116-120,914-920,508-529: COIN_TROPHY uses IMAGE_TROPHY's 83x63
            // logical size. trophy_hi_res 166x136 is drawn at .5 from (mPos-mWidth/2,
            // mPos-mHeight/2), centre coin+(41.5,36.5). Pickup system origin coin+(43.5,-28.5)
            // (X +2 trophy exception); glow emitter then adds Y+62. Collect centre mWidth/2,mHeight/2.
            DropOffsetX = 41.5f,
            DropOffsetY = 36.5f,
            DropPickupOffsetX = 43.5f,
            DropPickupOffsetY = -28.5f,
            DropCollectCenterX = 41.5f,
            DropCollectCenterY = 31.5f,
            AwardTitleKey = "GOT_TROPHY",
            // v1.0.28 V128-37: AwardScreen.cpp:255 DrawBottom(GOT_TROPHY, TROPHY, msg) needs the
            // second-line name key (survival/SP already supplied their own; minigame trophy was empty).
            AwardNameKey = "TROPHY",
            // v1.0.28 V128-39: AwardScreen.cpp:253 <=17 -> CHALLENGE_UNLOCKED else GET_MORE_TROPHIES.
            AwardDescriptionKey = challengePageTrophiesAfter > 17 ? "GET_MORE_TROPHIES" : "CHALLENGE_UNLOCKED",
            AwardButtonLabelKey = "MAIN_MENU_BUTTON",
        };
    }
}
