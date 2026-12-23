using System.Text.Json.Nodes;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>
/// r141: 4-4 magic taco reward infrastructure. Reference: PvZ-Portable LawnApp.cpp:1302-1327,
/// Zombie.cpp:7144-7282 (COIN_TACO), AwardScreen.cpp:379-383 / 547-552, GameSelector.cpp:775-782,
/// StoreScreen.cpp:1104-1119. All checks go through Reward.Kind == "taco" / explicit data; none
/// of them use a level id or ordinal.
/// </summary>
public class TacoRewardR141Tests
{
    private static GameData Data => GameDataLoader.LoadEmbedded();

    [Fact]
    public void TacoKind_DefaultsReproduceOriginalCoinAndAwardGeometryWithoutLevelId()
    {
        var reward = new LevelRewardDefinition { Kind = "taco" };
        Assert.Equal("taco", reward.EffectiveKind);
        Assert.True(reward.HasDrop);
        // Coin::CoinInitialize COIN_TACO: mWidth=mHeight=IMAGE_TACO(80x80), ABOVE_UI.
        Assert.Equal("Taco.png", reward.EffectiveDropTexture);
        Assert.Equal(1f, reward.EffectiveDropScale);
        // Coin::Draw 961-964 draws IMAGE_TACO at mPos with aOffsetX/Y=0; visible rect=coin+(0..80),
        // so the data model (visual centre relative to coin origin) is coin+(40,40).
        Assert.Equal(40f, reward.EffectiveDropOffsetX);
        Assert.Equal(40f, reward.EffectiveDropOffsetY);
        Assert.Equal("award_pickup_arrow", reward.EffectiveDropPickupEffect);
        // mWidth/2, mHeight/2-60 = (40,-20); Collect centre (40,40) → flight top-left (360,160).
        Assert.Equal(40f, reward.EffectiveDropPickupOffsetX);
        Assert.Equal(-20f, reward.EffectiveDropPickupOffsetY);
        Assert.Equal(40f, reward.EffectiveDropCollectCenterX);
        Assert.Equal(40f, reward.EffectiveDropCollectCenterY);
        // AwardScreen.cpp 379-383: FOUND_TACO / TACO / TACO_DESCRIPTION + IMAGE_TACO at y=160.
        Assert.Equal("FOUND_TACO", reward.EffectiveAwardTitleKey);
        Assert.Equal("TACO", reward.EffectiveAwardNameKey);
        Assert.Equal("TACO_DESCRIPTION", reward.EffectiveAwardDescriptionKey);
        Assert.Equal("Taco.png", reward.EffectiveAwardArt);
        Assert.Equal(160f, reward.EffectiveAwardArtY);
        Assert.Null(reward.AwardArtX); // centred: (800-80)/2 = 360 = 400-40
        Assert.Equal(1f, reward.EffectiveAwardArtScale);
        Assert.Equal(360f, 400f - reward.EffectiveDropCollectCenterX);
        Assert.Equal(reward.EffectiveAwardArtY, 200f - reward.EffectiveDropCollectCenterY);
        // AwardScreen.cpp 218-219: aLevel 25/35/45 primary label = CONTINUE_BUTTON.
        Assert.Equal("CONTINUE_BUTTON", reward.EffectiveAwardButtonLabelKey);
        // AwardScreen.cpp 547-552 + StoreScreen SetupForIntro: aLevel 35 -> open store intro 601.
        Assert.Equal("openStore", reward.EffectiveAwardAction);
        Assert.Equal(601, reward.EffectiveAwardStoreIntro);
        Assert.Equal("zen_garden", reward.EffectiveAwardMusic);
        Assert.Equal("white", reward.EffectiveFade);
        Assert.False(reward.IsPaperAward);
        Assert.False(reward.IsBlackFade);
        // The taco is not a seed and adds no profile unlock: it only sets the magic taco flag.
        Assert.Empty(reward.Seeds);
        Assert.Empty(reward.GetUnlockSeedIds());
        Assert.Empty(reward.GetUnlockIds());
    }

    [Fact]
    public void OtherRewardKinds_KeepTheirStoreIntroAndAwardDefaults()
    {
        Assert.Equal(301, new LevelRewardDefinition { Kind = "carkeys" }.EffectiveAwardStoreIntro);
        Assert.Equal("openStore", new LevelRewardDefinition { Kind = "carkeys" }.EffectiveAwardAction);
        Assert.Equal(301, new LevelRewardDefinition { Kind = "shovel" }.EffectiveAwardStoreIntro);
        Assert.Equal(string.Empty, new LevelRewardDefinition { Kind = "shovel" }.EffectiveAwardAction);
        Assert.Equal(777, new LevelRewardDefinition { Kind = "taco", AwardStoreIntro = 777 }.EffectiveAwardStoreIntro);
        Assert.Equal("Custom.png", new LevelRewardDefinition { Kind = "taco", DropTexture = "Custom.png" }.EffectiveDropTexture);
        var data = Data;
        Assert.Equal(301, data.GetLevel(24).Definition.Reward!.EffectiveAwardStoreIntro);
        Assert.Equal("CarKeys.png", data.GetLevel(24).Definition.Reward!.EffectiveAwardArt);
    }

    [Fact]
    public void Loader_AcceptsMinimalTacoRewardAndExposesAllDefaults()
    {
        using var temp = new TempDirectory();
        var level = LevelJsonTestHelper.DefaultV3Level();
        level["reward"] = new JsonObject { ["kind"] = "taco" };
        var path = LevelJsonTestHelper.WriteFile(level, temp.Path);
        var reward = GameDataLoader.LoadEmbedded(new LevelLoadOptions { FilePath = path })
            .GetLevel(51).Definition.Reward;
        Assert.NotNull(reward);
        Assert.Equal("taco", reward!.EffectiveKind);
        Assert.Equal("Taco.png", reward.EffectiveDropTexture);
        Assert.Equal("Taco.png", reward.EffectiveAwardArt);
        Assert.Equal("FOUND_TACO", reward.EffectiveAwardTitleKey);
        Assert.Equal("TACO", reward.EffectiveAwardNameKey);
        Assert.Equal("TACO_DESCRIPTION", reward.EffectiveAwardDescriptionKey);
        Assert.Equal("openStore", reward.EffectiveAwardAction);
        Assert.Equal("CONTINUE_BUTTON", reward.EffectiveAwardButtonLabelKey);
        Assert.Equal(601, reward.EffectiveAwardStoreIntro);
        Assert.Contains("taco", LevelVocab.RewardKinds);
    }

    [Fact]
    public void Loader_AcceptsExplicitTacoStoreIntroAndExplicitAwardFields()
    {
        using var temp = new TempDirectory();
        var level = LevelJsonTestHelper.DefaultV3Level();
        level["reward"] = new JsonObject
        {
            ["kind"] = "taco",
            ["awardTitleKey"] = "FOUND_TACO",
            ["awardNameKey"] = "TACO",
            ["awardDescriptionKey"] = "TACO_DESCRIPTION",
            ["awardStoreIntro"] = 601,
            ["awardAction"] = "openStore",
            ["awardButtonLabelKey"] = "CONTINUE_BUTTON",
            ["awardArt"] = "Taco.png",
            ["awardArtY"] = 160,
        };
        var path = LevelJsonTestHelper.WriteFile(level, temp.Path);
        var reward = GameDataLoader.LoadEmbedded(new LevelLoadOptions { FilePath = path })
            .GetLevel(51).Definition.Reward!;
        Assert.Equal(601, reward.EffectiveAwardStoreIntro);
        Assert.Equal(160f, reward.EffectiveAwardArtY);
        Assert.Equal("openStore", reward.EffectiveAwardAction);
        Assert.Equal("CONTINUE_BUTTON", reward.EffectiveAwardButtonLabelKey);
        Assert.Empty(reward.GetUnlockIds());
    }

    [Fact]
    public void Loader_RejectsTacoWithSeedsBecauseItIsNotASeedPacket()
    {
        using var temp = new TempDirectory();
        var level = LevelJsonTestHelper.DefaultV3Level();
        level["reward"] = new JsonObject { ["kind"] = "taco", ["seeds"] = new JsonArray("SPLIT_PEA") };
        var path = LevelJsonTestHelper.WriteFile(level, temp.Path);
        var exception = Assert.Throws<LevelLoadException>(() =>
            GameDataLoader.LoadEmbedded(new LevelLoadOptions { FilePath = path }));
        Assert.Contains(exception.Problems, problem => problem.Path == "$.reward.seeds");
    }

    [Fact]
    public void Loader_RejectsTacoWithNonStoreActionOrWrongStoreIntro()
    {
        using var temp = new TempDirectory();
        var level = LevelJsonTestHelper.DefaultV3Level();
        level["reward"] = new JsonObject { ["kind"] = "taco", ["awardAction"] = "openAlmanac" };
        var path = LevelJsonTestHelper.WriteFile(level, temp.Path, "action.json");
        var exception = Assert.Throws<LevelLoadException>(() =>
            GameDataLoader.LoadEmbedded(new LevelLoadOptions { FilePath = path }));
        Assert.Contains(exception.Problems, problem => problem.Path == "$.reward.awardAction");

        level["reward"] = new JsonObject { ["kind"] = "taco", ["awardStoreIntro"] = 301 };
        path = LevelJsonTestHelper.WriteFile(level, temp.Path, "intro.json");
        exception = Assert.Throws<LevelLoadException>(() =>
            GameDataLoader.LoadEmbedded(new LevelLoadOptions { FilePath = path }));
        Assert.Contains(exception.Problems, problem => problem.Path == "$.reward.awardStoreIntro");
    }

    [Fact]
    public void Loader_RejectsAwardStoreIntroWithoutOpenStoreAndOutOfRange()
    {
        using var temp = new TempDirectory();
        var level = LevelJsonTestHelper.DefaultV3Level();
        level["reward"] = new JsonObject { ["kind"] = "shovel", ["awardStoreIntro"] = 301 };
        var path = LevelJsonTestHelper.WriteFile(level, temp.Path, "without.json");
        var exception = Assert.Throws<LevelLoadException>(() =>
            GameDataLoader.LoadEmbedded(new LevelLoadOptions { FilePath = path }));
        Assert.Contains(exception.Problems, problem => problem.Path == "$.reward.awardStoreIntro");

        level["reward"] = new JsonObject
            { ["kind"] = "taco", ["awardAction"] = "openStore", ["awardStoreIntro"] = 10001 };
        path = LevelJsonTestHelper.WriteFile(level, temp.Path, "range.json");
        exception = Assert.Throws<LevelLoadException>(() =>
            GameDataLoader.LoadEmbedded(new LevelLoadOptions { FilePath = path }));
        Assert.Contains(exception.Problems, problem => problem.Path == "$.reward.awardStoreIntro");
    }

    [Theory]
    [InlineData("taco", false, true)]
    [InlineData("TACO", false, true)]
    [InlineData(" taco ", false, true)]
    [InlineData("taco", true, false)]
    [InlineData("seed", false, false)]
    [InlineData("carkeys", false, false)]
    [InlineData("", false, false)]
    [InlineData(null, false, false)]
    public void GrantFlag_OnlyForTacoKindInAnUnfinishedAdventure(string? kind, bool finished, bool expected)
    {
        // LawnApp.cpp 1323-1326: !HasFinishedAdventure() && taco-level completion sets the flag.
        Assert.Equal(expected, TacoRewardRules.GrantsMagicTacoReward(kind, finished));
    }

    [Fact]
    public void StoreIntroGate_UsesRecordedTargetOrdinalAndLegacyZeroMeansCurrentLevel()
    {
        // GameSelector.cpp 775-782: mNeedsMagicTacoReward && mLevel == 35. The target is recorded
        // by the taco completion (next ordinal), never hardcoded in rules.
        Assert.True(TacoRewardRules.ShouldOpenStoreIntro(true, 35, 35));
        Assert.False(TacoRewardRules.ShouldOpenStoreIntro(false, 35, 35));
        Assert.False(TacoRewardRules.ShouldOpenStoreIntro(true, 36, 35));
        Assert.False(TacoRewardRules.ShouldOpenStoreIntro(true, 34, 35));
        Assert.True(TacoRewardRules.ShouldOpenStoreIntro(true, 35, 0));   // legacy / hand-written flag
        Assert.False(TacoRewardRules.ShouldOpenStoreIntro(true, 0, 0));
        Assert.Equal(601, TacoRewardRules.StoreIntroDialog);
        Assert.Equal(603, TacoRewardRules.RedeemDialog);
        Assert.Equal(606, TacoRewardRules.LastDialog);
    }

    [Fact]
    public void DialogHooks_RedeemOnlyAt603AndOpenHatchAt303_606_2601()
    {
        for (var i = 600; i <= 607; i++)
            Assert.Equal(i == 603, TacoRewardRules.IsRedeemDialog(i));
        Assert.True(TacoRewardRules.OpensHatchOnDialog(303));
        Assert.True(TacoRewardRules.OpensHatchOnDialog(606));
        Assert.True(TacoRewardRules.OpensHatchOnDialog(2601));
        Assert.False(TacoRewardRules.OpensHatchOnDialog(601));
        Assert.False(TacoRewardRules.OpensHatchOnDialog(602));
        Assert.False(TacoRewardRules.OpensHatchOnDialog(603));
        Assert.False(TacoRewardRules.OpensHatchOnDialog(604));
        Assert.False(TacoRewardRules.OpensHatchOnDialog(605));
    }

    [Fact]
    public void DiamondCoin_IsWorthOneHundredInternalCoinsWhichPrintsAsOneThousandDollars()
    {
        // Coin::GetCoinValue(COIN_DIAMOND)=100; StoreScreen.cpp 1116 AddCoin(COIN_DIAMOND);
        // CRAZY_DAVE_602 promises "$1000" while GetMoneyString(100) = "$1000".
        Assert.Equal(100, TacoRewardRules.DiamondCoinValue);
        Assert.Equal(100, CoinRules.GetCoinValue(CoinKind.Diamond));
        Assert.Equal("$1000", CoinRules.GetMoneyString(TacoRewardRules.DiamondCoinValue));
        Assert.Equal(100, CoinRules.AddClamped(0, TacoRewardRules.DiamondCoinValue));
        Assert.Equal(99999, CoinRules.AddClamped(99950, TacoRewardRules.DiamondCoinValue));
    }

    [Fact]
    public void TacoDiamond_FromPresentMotion_MatchesCoinUpdateFallAndAutoCollectsAtAge80()
    {
        float x = TacoRewardRules.CoinStartX - 15f; // CoinInitialize diamond: mPosX -= 15
        float y = TacoRewardRules.CoinStartY - 15f; // mPosY -= 15
        float vx = TacoRewardRules.CoinVelocityX;   // StoreScreen.cpp 1117 sets 0
        float vy = TacoRewardRules.CoinVelocityY;   // StoreScreen.cpp 1118 sets -5
        Assert.Equal(0f, vx);
        Assert.Equal(-5f, vy);
        var collectedAt = -1;
        for (var age = 1; age <= 100; age++)
        {
            var collects = TacoRewardRules.AdvancePresentCoin(ref x, ref y, ref vx, ref vy, age);
            if (collects && collectedAt < 0)
                collectedAt = age;
            if (collectedAt > 0)
                break; // Coin::Collect on this tick freezes this position (next tick = UpdateCollected)
        }
        Assert.Equal(80, collectedAt);
        // Position is the original geometric series: y = 505 - 5*(1-0.95^80)/0.05.
        Assert.Equal(65f, x, 4);
        Assert.Equal(505f - 100f * (1f - MathF.Pow(0.95f, 80f)), y, 2);
        Assert.True(y < 505f - 95f && y > 505f - 100f);
    }

    [Fact]
    public void TacoDiamond_CollectedFlight_ScalesAlphasAndReachesStoreBankAtDistanceBelow12()
    {
        // UpdateCollected: destination for DIALOG_STORE is (662,546); each axis closes 1/21 of
        // the pre-move distance per tick, mScale=clamp(d*0.05,0.5,1), alpha=clamp(d*0.035,0.35,1).
        float x = 65f, y = 425f;
        var scored = false;
        var ticks = 0;
        var sawScaleDrop = false;
        while (ticks++ < 2000)
        {
            var preMove = TacoRewardRules.AdvanceCollectedCoin(ref x, ref y);
            var scale = TacoRewardRules.CollectedScale(preMove);
            var alpha = TacoRewardRules.CollectedAlpha(preMove);
            if (preMove < 12f) { scored = true; break; }
            if (scale < 0.999f) sawScaleDrop = true;
            Assert.InRange(alpha, 0.35f, 1f);
            Assert.InRange(scale, 0.5f, 1f);
        }
        Assert.True(scored);
        Assert.True(sawScaleDrop);
        Assert.True(ticks > 50 && ticks < 400);
        Assert.Equal(0.35f, TacoRewardRules.CollectedAlpha(0f));
        Assert.Equal(0.5f, TacoRewardRules.CollectedScale(0f));
        Assert.Equal(1f, TacoRewardRules.CollectedScale(100f));
        Assert.Equal(1f, TacoRewardRules.CollectedAlpha(100f));
    }
}
