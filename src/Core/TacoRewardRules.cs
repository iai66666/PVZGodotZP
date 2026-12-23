namespace PVZGodotZP.Core;

/// <summary>
/// 4-4 Magic Taco reward rules (PvZ-Portable reference implementation; EN 1.0.0.1051 evidence only
/// partially decompiled — see docs/TACO_REWARD_R141.md). The taco is NOT a seed: it is a reward
/// coin (COIN_TACO) + AwardScreen page + a persistent flag consumed by the next-level store intro.
///
/// Original flow (reference line numbers):
///   * LawnApp.cpp:1302-1327 UpdatePlayerProfileForFinishingLevel: after advancing mLevel, if
///     !HasFinishedAdventure() &amp;&amp; mBoard-&gt;mLevel == 34 → mNeedsMagicTacoReward = 1.
///   * Zombie.cpp:7144-7282 TrySpawnLevelAward: adventure level 34 → CoinType::COIN_TACO.
///   * AwardScreen.cpp:379-383: aLevel == 35 page = FOUND_TACO / TACO / TACO_DESCRIPTION + IMAGE_TACO.
///   * AwardScreen.cpp:547-552 StartButtonPressed: aLevel == 35 → ShowStoreScreen();
///     SetupForIntro(601); WaitForResult(true); then PreNewGame(ADVENTURE).
///   * GameSelector.cpp:775-782 Update: mNeedsMagicTacoReward &amp;&amp; mLevel == 35 → same store 601.
///   * StoreScreen.cpp:1110-1118 AdvanceCrazyDaveDialog: when message 603 is reached →
///     mNeedsMagicTacoReward = false; WriteCurrentUserConfig(); PlaySample(SOUND_DIAMOND);
///     AddCoin(80, 520, COIN_DIAMOND, COIN_MOTION_FROM_PRESENT) with velX=0, velY=-5.
///   * StoreScreen.cpp:1104-1109: messages 303 / 606 / 2601 open the hatch car.
/// The port never hardcodes level numbers: the target ordinal is recorded with the flag when the
/// taco reward is granted, and everything else hangs off Reward.Kind == "taco".
/// </summary>
public static class TacoRewardRules
{
    /// <summary>LevelRewardDefinition.Kind token.</summary>
    public const string RewardKind = "taco";

    /// <summary>StoreScreen::SetupForIntro(601) — first magic taco dialogue line (CRAZY_DAVE_601).</summary>
    public const int StoreIntroDialog = 601;

    /// <summary>StoreScreen.cpp:1110-1118 — line 603 redeems the taco: clear flag + drop one diamond coin.</summary>
    public const int RedeemDialog = 603;

    /// <summary>Last CRAZY_DAVE_601..606 line; 606 opens the hatchback (StoreScreen.cpp:1104-1109).</summary>
    public const int LastDialog = 606;

    /// <summary>StoreScreen.cpp:1115-1118 AddCoin(80, 520, COIN_DIAMOND, COIN_MOTION_FROM_PRESENT); mVelX=0; mVelY=-5.</summary>
    public const float CoinStartX = 80f;
    public const float CoinStartY = 520f;
    public const float CoinVelocityX = 0f;
    public const float CoinVelocityY = -5f;

    /// <summary>StoreScreen holds the coin in its own mCoins array: UpdateFall (Coin.cpp:486-495)
    /// moves pos += vel; vel *= 0.95 and Collect() at mCoinAge &gt;= 80 (MOTION_FROM_PRESENT).</summary>
    public const int CoinAutoCollectAge = 80;
    public const float CoinPresentFriction = 0.95f;

    /// <summary>Coin::UpdateCollected StoreScreen destination (Coin.cpp:616-629: DIALOG_STORE
    /// → aDestX=662, aDestY=546) and the money scoring distance ScaleCoin uses (12 px).</summary>
    public const float CoinBankX = 662f;
    public const float CoinBankY = 546f;
    public const float CoinCollectStepDivisor = 21f;
    public const float CoinScoreDistance = 12f;
    public const float CoinCollectScaleFactor = 0.05f;
    public const float CoinCollectScaleMin = 0.5f;
    public const float CoinCollectAlphaFactor = 0.035f;
    public const float CoinCollectAlphaMin = 0.35f;

    /// <summary>One COIN_DIAMOND = Coin::GetCoinValue(COIN_DIAMOND) = 100 internal wallet units
    /// (the coin bank prints GetMoneyString(100) = "$1000"; CRAZY_DAVE_602 promises "$1000").</summary>
    public const int DiamondCoinValue = CoinRules.DiamondValue;

    /// <summary>LawnApp::UpdatePlayerProfileForFinishingLevel (reference 1323-1326): the flag is
    /// only raised when a taco-kind reward was completed in a NOT-yet-finished adventure.
    /// A replay after HasFinishedAdventure() neither raises the flag nor redeems again.</summary>
    public static bool GrantsMagicTacoReward(string? rewardKind, bool hasFinishedAdventure) =>
        !hasFinishedAdventure &&
        string.Equals((rewardKind ?? string.Empty).Trim(), RewardKind, StringComparison.OrdinalIgnoreCase);

    /// <summary>GameSelector::Update 775: mNeedsMagicTacoReward &amp;&amp; mLevel == 35. The port stores
    /// the target ordinal (the next ordinal recorded when the taco was granted); 0/negative is a
    /// legacy / hand-written flag and targets the profile's current next level.</summary>
    public static bool ShouldOpenStoreIntro(bool needsMagicTacoReward, int profileLevel, int rewardTargetLevel) =>
        needsMagicTacoReward && profileLevel > 0 && (rewardTargetLevel <= 0 || profileLevel == rewardTargetLevel);

    /// <summary>True for the CRAZY_DAVE line during which the taco is redeemed. The caller must
    /// ALSO require the persisted NeedsMagicTacoReward flag: a replayed 601 intro (e.g. menu or
    /// debug opened after the adventure is finished) must never pay a second diamond.</summary>
    public static bool IsRedeemDialog(int dialogIndex) => dialogIndex == RedeemDialog;

    /// <summary>StoreScreen::AdvanceCrazyDaveDialog aMessage checks that open the hatchback
    /// (reference 1104-1109: 303, 606, 2601). 2601 belongs to the slot-upsell path and is kept
    /// here so the store hook is a pure table lookup.</summary>
    public static bool OpensHatchOnDialog(int dialogIndex) =>
        dialogIndex == 303 || dialogIndex == LastDialog || dialogIndex == 2601;

    /// <summary>Original StoreScreen uses SetupForIntro(301) for the aLevel-25 car key store;
    /// the taco store uses 601. Data may override Reward.AwardStoreIntro explicitly.</summary>
    public static int DefaultStoreIntroForKind(string? rewardKind) =>
        string.Equals((rewardKind ?? string.Empty).Trim(), RewardKind, StringComparison.OrdinalIgnoreCase)
            ? StoreIntroDialog : 301;

    /// <summary>One 100 Hz tick of Coin::UpdateFall for the FROM_PRESENT taco diamond: position
    /// advances by velocity then velocity is multiplied by 0.95; age reaching 80 calls Collect.
    /// Returns true on the tick the coin becomes collected (position is still that tick's position).</summary>
    public static bool AdvancePresentCoin(ref float x, ref float y, ref float vx, ref float vy, int newAge)
    {
        x += vx;
        y += vy;
        vx *= CoinPresentFriction;
        vy *= CoinPresentFriction;
        return newAge >= CoinAutoCollectAge;
    }

    /// <summary>Coin::UpdateCollected money motion toward the store coin bank (1/21 of the
    /// remaining axis distance per tick). Returns the pre-move distance (mCollectionDistance),
    /// which is what Coin::UpdateCollected stores and evaluates against the scoring threshold.</summary>
    public static float AdvanceCollectedCoin(ref float x, ref float y)
    {
        var dx = MathF.Abs(x - CoinBankX);
        var dy = MathF.Abs(y - CoinBankY);
        if (x > CoinBankX) x -= dx / CoinCollectStepDivisor;
        else if (x < CoinBankX) x += dx / CoinCollectStepDivisor;
        if (y > CoinBankY) y -= dy / CoinCollectStepDivisor;
        else if (y < CoinBankY) y += dy / CoinCollectStepDivisor;
        return MathF.Sqrt(dy * dy + dx * dx);
    }

    /// <summary>Coin::UpdateCollected mScale for money = clamp(distance*0.05, 0.5, 1).</summary>
    public static float CollectedScale(float distance) =>
        Math.Clamp(distance * CoinCollectScaleFactor, CoinCollectScaleMin, 1f);

    /// <summary>Coin::GetColor alpha for money while collected = clamp(distance*0.035, 0.35, 1).</summary>
    public static float CollectedAlpha(float distance) =>
        Math.Clamp(distance * CoinCollectAlphaFactor, CoinCollectAlphaMin, 1f);
}
