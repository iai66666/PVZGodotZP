using System.Text.Json.Nodes;
using PVZGodotZP.Data;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>r132: original 3-4 COIN_CARKEYS award and the store unlock gate at profile.Level 25.</summary>
public class KeyRewardR132Tests
{
    private static GameData Data => GameDataLoader.LoadEmbedded();

    [Fact]
    public void Embedded34Reward_IsOriginalCarKeysPresentation()
    {
        var reward = Data.GetLevel(24).Definition.Reward;
        Assert.NotNull(reward);
        Assert.Equal("carkeys", reward!.EffectiveKind);
        Assert.True(reward.HasDrop);
        Assert.Equal("CarKeys.png", reward.EffectiveDropTexture);
        Assert.Equal("CarKeys.png", reward.EffectiveAwardArt);
        Assert.Equal(1f, reward.EffectiveDropScale);
        Assert.Equal(40f, reward.EffectiveDropOffsetX);
        Assert.Equal(40f, reward.EffectiveDropOffsetY);
        Assert.Equal("award_pickup_arrow", reward.EffectiveDropPickupEffect);
        Assert.Equal(40f, reward.EffectiveDropPickupOffsetX);
        Assert.Equal(-20f, reward.EffectiveDropPickupOffsetY);
        Assert.Equal(40f, reward.EffectiveDropCollectCenterX);
        Assert.Equal(40f, reward.EffectiveDropCollectCenterY);
        Assert.Equal("FOUND_KEYS", reward.EffectiveAwardTitleKey);
        Assert.Equal("KEYS", reward.EffectiveAwardNameKey);
        Assert.Equal("KEYS_DESCRIPTION", reward.EffectiveAwardDescriptionKey);
        Assert.Equal(160f, reward.EffectiveAwardArtY);
        Assert.Null(reward.AwardArtX); // x is centred: 800/2 - 80/2 = 360
        Assert.Equal(1f, reward.EffectiveAwardArtScale);
        Assert.Equal("CONTINUE_BUTTON", reward.EffectiveAwardButtonLabelKey);
        Assert.Equal("openStore", reward.EffectiveAwardAction);
        Assert.Equal("zen_garden", reward.EffectiveAwardMusic);
        Assert.Equal("white", reward.EffectiveFade);
        Assert.False(reward.IsPaperAward);
        Assert.False(reward.IsBlackFade);
        Assert.Empty(reward.GetUnlockSeedIds());
        Assert.Empty(reward.GetUnlockIds());
        Assert.DoesNotContain("SHOVEL", reward.GetUnlockIds());
    }

    [Fact]
    public void CarKeysKind_DefaultsReproduceCoinAndAwardGeometryWithoutLevelId()
    {
        const float coinX = 416f;
        const float coinY = 274f;
        var reward = new LevelRewardDefinition { Kind = "carKeys" };
        Assert.Equal("carkeys", reward.EffectiveKind);
        Assert.Equal("CarKeys.png", reward.EffectiveDropTexture);
        Assert.Equal(1f, reward.EffectiveDropScale);
        Assert.Equal(40f, reward.EffectiveDropOffsetX);
        Assert.Equal(40f, reward.EffectiveDropOffsetY);
        Assert.Equal("award_pickup_arrow", reward.EffectiveDropPickupEffect);
        Assert.Equal(40f, reward.EffectiveDropPickupOffsetX);
        Assert.Equal(-20f, reward.EffectiveDropPickupOffsetY);
        Assert.Equal(40f, reward.EffectiveDropCollectCenterX);
        Assert.Equal(40f, reward.EffectiveDropCollectCenterY);
        Assert.Equal("FOUND_KEYS", reward.EffectiveAwardTitleKey);
        Assert.Equal("KEYS", reward.EffectiveAwardNameKey);
        Assert.Equal("KEYS_DESCRIPTION", reward.EffectiveAwardDescriptionKey);
        Assert.Equal("CarKeys.png", reward.EffectiveAwardArt);
        Assert.Equal(160f, reward.EffectiveAwardArtY);
        Assert.Equal("CONTINUE_BUTTON", reward.EffectiveAwardButtonLabelKey);
        Assert.Equal("openStore", reward.EffectiveAwardAction);
        Assert.Equal("zen_garden", reward.EffectiveAwardMusic);
        // Local Coin.cpp:159-163 sets mWidth=mHeight=IMAGE_CARKEYS.GetCelWidth()=80 and
        // ABOVE_UI; Coin.cpp:953-956 draws IMAGE_CARKEYS unscaled at mPos. Coin draw centre
        // is coin+(40,40); pickup anchor is coin+(mWidth/2,mHeight/2-60)=(40,-20); Collect
        // centre is (mWidth/2,mHeight/2)=(40,40).
        Assert.Equal(coinX, coinX + reward.EffectiveDropOffsetX - 80f * reward.EffectiveDropScale / 2f);
        Assert.Equal(coinY, coinY + reward.EffectiveDropOffsetY - 80f * reward.EffectiveDropScale / 2f);
        Assert.Equal(coinX + 40f, coinX + reward.EffectiveDropOffsetX);
        Assert.Equal(coinY + 40f, coinY + reward.EffectiveDropOffsetY);
        Assert.Equal(coinX + 40f, coinX + reward.EffectiveDropPickupOffsetX);
        Assert.Equal(coinY - 20f, coinY + reward.EffectiveDropPickupOffsetY);
        // Collect flight destination: (400-mWidth/2, 200-mHeight/2)=(360,160); AwardScreen
        // draws the 80x80 art at ((800-80)/2, 160) = the same (360,160).
        Assert.Equal(360f, 400f - reward.EffectiveDropCollectCenterX);
        Assert.Equal(160f, 200f - reward.EffectiveDropCollectCenterY);
        Assert.Equal((800f - 80f * reward.EffectiveAwardArtScale) / 2f, 360f);
        Assert.Equal(reward.EffectiveAwardArtY, 200f - reward.EffectiveDropCollectCenterY);
    }

    [Fact]
    public void Loader_AcceptsCarKeysKindAndOpenStoreAction()
    {
        using var temp = new TempDirectory();
        var level = LevelJsonTestHelper.DefaultV3Level();
        level["reward"] = new JsonObject
        {
            ["kind"] = "carKeys",
            ["dropTexture"] = "CarKeys.png",
            ["awardAction"] = "openStore",
        };
        var path = LevelJsonTestHelper.WriteFile(level, temp.Path);
        var reward = GameDataLoader.LoadEmbedded(new LevelLoadOptions { FilePath = path }).GetLevel(51).Definition.Reward;
        Assert.NotNull(reward);
        Assert.Equal("carkeys", reward!.EffectiveKind);
        Assert.Equal("openStore", reward.EffectiveAwardAction);
        Assert.Equal("CONTINUE_BUTTON", reward.EffectiveAwardButtonLabelKey);
    }

    [Fact]
    public void StoreGate_IsLockedAt24AndOpensAt25_AndAward25RequestsForceOpen()
    {
        var catalog = StoreCatalog.LoadEmbedded();
        Assert.False(StoreRules.CanShowStoreEntry(catalog, 24, false));
        Assert.True(StoreRules.CanShowStoreEntry(catalog, 25, false));
        Assert.True(StoreRules.CanShowStoreEntry(catalog, 24, true));
        Assert.True(StoreRules.ShouldForceOpenAfterAward(catalog, 25));
        Assert.False(StoreRules.ShouldForceOpenAfterAward(catalog, 24));
        Assert.Contains("carkeys", LevelVocab.RewardKinds);
        Assert.Contains("openStore", LevelVocab.RewardActions);
    }

    [Fact]
    public void ShovelAndAlmanacRewards_KeepTheirOriginalDefaultsAfterAddingCarKeys()
    {
        var shovel = Data.GetLevel(4).Definition.Reward!;
        Assert.Equal("shovel", shovel.EffectiveKind);
        Assert.Equal(0.5f, shovel.EffectiveDropScale);
        Assert.Equal(38f, shovel.EffectiveDropOffsetX);
        Assert.Equal(42.5f, shovel.EffectiveDropOffsetY);
        Assert.Equal(40f, shovel.EffectiveDropPickupOffsetX);
        Assert.Equal(-20f, shovel.EffectiveDropPickupOffsetY);
        Assert.Equal(40f, shovel.EffectiveDropCollectCenterX);
        Assert.Equal(40f, shovel.EffectiveDropCollectCenterY);
        Assert.Equal("GOT_SHOVEL", shovel.EffectiveAwardTitleKey);
        Assert.Equal("SHOVEL", shovel.EffectiveAwardNameKey);
        Assert.Equal(new[] { "SHOVEL" }, shovel.GetUnlockIds());
        Assert.Equal(string.Empty, shovel.EffectiveAwardButtonLabelKey);
        Assert.Equal(string.Empty, shovel.EffectiveAwardAction);

        var almanac = Data.GetLevel(14).Definition.Reward!;
        Assert.Equal("almanac", almanac.EffectiveKind);
        Assert.Equal(1f, almanac.EffectiveDropScale);
        Assert.Equal(0f, almanac.EffectiveDropOffsetX);
        Assert.Equal(0f, almanac.EffectiveDropOffsetY);
        Assert.Equal("award_pickup_arrow", almanac.EffectiveDropPickupEffect);
        Assert.Equal(40f, almanac.EffectiveDropPickupOffsetX);
        Assert.Equal(-20f, almanac.EffectiveDropPickupOffsetY);
        Assert.Equal(160f, almanac.EffectiveAwardArtY);
        Assert.Equal("VIEW_ALMANAC_BUTTON", almanac.EffectiveAwardButtonLabelKey);
        Assert.Equal("openAlmanac", almanac.EffectiveAwardAction);
    }
}
