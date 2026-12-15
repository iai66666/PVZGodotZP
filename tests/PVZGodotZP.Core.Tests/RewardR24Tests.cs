using System.Buffers.Binary;
using System.Text.Json;
using System.Text.Json.Nodes;
using PVZGodotZP.Data;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>r24: generic shovel reward (data-driven drop/Award/profile unlock, no level-id branches).</summary>
public class RewardR24Tests
{
    [Fact]
    public void ShovelReward_DefaultsToOriginalShovelPresentationAndProfileUnlock()
    {
        var reward = new LevelRewardDefinition { Kind = "shovel" };

        Assert.Equal("shovel", reward.EffectiveKind);
        Assert.Equal("Shovel_hi_res.png", reward.EffectiveDropTexture);
        Assert.Equal(0.5f, reward.EffectiveDropScale);
        Assert.Equal(38f, reward.EffectiveDropOffsetX);
        Assert.Equal(42.5f, reward.EffectiveDropOffsetY);
        Assert.Equal("award_pickup_arrow", reward.EffectiveDropPickupEffect);
        Assert.Equal(40f, reward.EffectiveDropPickupOffsetX);
        Assert.Equal(-20f, reward.EffectiveDropPickupOffsetY);
        Assert.Equal("GOT_SHOVEL", reward.EffectiveAwardTitleKey);
        Assert.Equal("SHOVEL", reward.EffectiveAwardNameKey);
        Assert.Equal("SHOVEL_DESCRIPTION", reward.EffectiveAwardDescriptionKey);
        Assert.Equal("Shovel_hi_res.png", reward.EffectiveAwardArt);
        Assert.Null(reward.AwardArtX);
        Assert.Equal(137f, reward.EffectiveAwardArtY);
        Assert.Equal(1f, reward.EffectiveAwardArtScale);
        Assert.Equal("zen_garden", reward.EffectiveAwardMusic);
        Assert.Equal("white", reward.EffectiveFade);
        Assert.False(reward.IsPaperAward);
        Assert.True(reward.HasDrop);
        Assert.Empty(reward.GetUnlockSeedIds());
        Assert.Equal(new[] { "SHOVEL" }, reward.GetUnlockIds());
        Assert.DoesNotContain("POTATO_MINE", reward.GetUnlockIds());
    }

    [Fact]
    public void ShovelReward_LoaderAcceptsExplicitPresentationData()
    {
        using var temp = new TempDirectory();
        var level = LevelJsonTestHelper.DefaultV3Level();
        level["reward"] = new JsonObject
        {
            ["kind"] = "shovel",
            ["seeds"] = new JsonArray(),
            ["money"] = 0,
            ["dropTexture"] = "Shovel_hi_res.png",
            ["dropScale"] = 0.5,
            ["dropOffsetX"] = 38,
            ["dropOffsetY"] = 42.5,
            ["dropPickupEffect"] = "award_pickup_arrow",
            ["dropPickupOffsetX"] = 40,
            ["dropPickupOffsetY"] = -20,
            ["fade"] = "white",
            ["awardMusic"] = "zen_garden",
            ["awardTitleKey"] = "GOT_SHOVEL",
            ["awardNameKey"] = "SHOVEL",
            ["awardDescriptionKey"] = "SHOVEL_DESCRIPTION",
            ["awardArt"] = "Shovel_hi_res.png",
            ["awardArtX"] = 342,
            ["awardArtY"] = 137,
            ["awardArtScale"] = 1.0,
            ["unlockIds"] = new JsonArray("SHOVEL"),
        };
        var path = LevelJsonTestHelper.WriteFile(level, temp.Path);

        var data = GameDataLoader.LoadEmbedded(new LevelLoadOptions { FilePath = path });
        var reward = data.GetLevel(51).Definition.Reward!;

        Assert.Equal("shovel", reward.EffectiveKind);
        Assert.True(reward.HasDrop);
        Assert.Equal("Shovel_hi_res.png", reward.EffectiveDropTexture);
        Assert.Equal(0.5f, reward.EffectiveDropScale);
        Assert.Equal(38f, reward.EffectiveDropOffsetX);
        Assert.Equal(42.5f, reward.EffectiveDropOffsetY);
        Assert.Equal("award_pickup_arrow", reward.EffectiveDropPickupEffect);
        Assert.Equal(40f, reward.EffectiveDropPickupOffsetX);
        Assert.Equal(-20f, reward.EffectiveDropPickupOffsetY);
        Assert.Equal("GOT_SHOVEL", reward.EffectiveAwardTitleKey);
        Assert.Equal("SHOVEL", reward.EffectiveAwardNameKey);
        Assert.Equal("SHOVEL_DESCRIPTION", reward.EffectiveAwardDescriptionKey);
        Assert.Equal("Shovel_hi_res.png", reward.EffectiveAwardArt);
        Assert.Equal(342f, reward.AwardArtX);
        Assert.Equal(137f, reward.EffectiveAwardArtY);
        Assert.Equal(1f, reward.EffectiveAwardArtScale);
        Assert.Equal("zen_garden", reward.EffectiveAwardMusic);
        Assert.Equal("white", reward.EffectiveFade);
        Assert.Empty(reward.GetUnlockSeedIds());
        Assert.Equal(new[] { "SHOVEL" }, reward.GetUnlockIds());
    }

    [Fact]
    public void UnlockIds_IncludeExplicitProfileAbilitiesAndShovelDefaultOnce()
    {
        var reward = new LevelRewardDefinition
        {
            Kind = "shovel",
            UnlockIds = { " shovel ", "almanac", "ALMANAC" },
        };
        Assert.Equal(new[] { "SHOVEL", "ALMANAC" }, reward.GetUnlockIds());

        var explicitExtra = new LevelRewardDefinition { Kind = "trophy", UnlockIds = { "future_ability" } };
        Assert.Equal(new[] { "FUTURE_ABILITY" }, explicitExtra.GetUnlockIds());
        Assert.DoesNotContain("SHOVEL", explicitExtra.GetUnlockIds());

        var seed = new LevelRewardDefinition { Kind = "seed", SeedId = "WALL_NUT", Seeds = { "WALL_NUT" } };
        Assert.Equal(new[] { "WALL_NUT" }, seed.GetUnlockIds());
    }

    [Fact]
    public void Loader_RejectsInvalidShovelAwardArtScale()
    {
        using var temp = new TempDirectory();
        var level = LevelJsonTestHelper.DefaultV3Level();
        level["reward"] = new JsonObject { ["kind"] = "shovel", ["awardArtScale"] = 0 };
        var path = LevelJsonTestHelper.WriteFile(level, temp.Path);

        var exception = Assert.Throws<LevelLoadException>(() =>
            GameDataLoader.LoadEmbedded(new LevelLoadOptions { FilePath = path }));
        Assert.Contains(exception.Problems, problem => problem.Path == "$.reward.awardArtScale");
    }

    [Fact]
    public void Loader_RejectsDuplicateShovelUnlockIds()
    {
        using var temp = new TempDirectory();
        var level = LevelJsonTestHelper.DefaultV3Level();
        level["reward"] = new JsonObject
        {
            ["kind"] = "shovel",
            ["unlockIds"] = new JsonArray("SHOVEL", "SHOVEL"),
        };
        var path = LevelJsonTestHelper.WriteFile(level, temp.Path);

        var exception = Assert.Throws<LevelLoadException>(() =>
            GameDataLoader.LoadEmbedded(new LevelLoadOptions { FilePath = path }));
        Assert.Contains(exception.Problems, problem => problem.Path == "$.reward.unlockIds[1]");
    }

    [Fact]
    public void Embedded13And14_RewardsAreWallNutAndShovelWithoutANewPlantAt14()
    {
        var data = GameDataLoader.LoadEmbedded();
        var reward3 = data.GetLevel(3).Definition.Reward!;
        Assert.Equal("seed", reward3.EffectiveKind);
        Assert.Equal("WALL_NUT", reward3.EffectiveSeedId);
        Assert.Equal(25f, reward3.EffectiveDropOffsetX);
        Assert.Equal(35f, reward3.EffectiveDropOffsetY);
        Assert.Equal(new[] { "WALL_NUT" }, reward3.GetUnlockSeedIds());
        Assert.Equal(new[] { "WALL_NUT" }, reward3.GetUnlockIds());
        Assert.Equal("seed_packet", reward3.EffectiveDropPickupEffect);
        Assert.Equal(25f, reward3.EffectiveDropPickupOffsetX);
        Assert.Equal(-25f, reward3.EffectiveDropPickupOffsetY);

        var reward4 = data.GetLevel(4).Definition.Reward!;
        Assert.Equal("shovel", reward4.EffectiveKind);
        Assert.True(reward4.HasDrop);
        Assert.Empty(reward4.Seeds);
        Assert.Empty(reward4.GetUnlockSeedIds());
        Assert.Equal(new[] { "SHOVEL" }, reward4.GetUnlockIds());
        Assert.DoesNotContain("POTATO_MINE", reward4.GetUnlockIds());
        Assert.Equal("Shovel_hi_res.png", reward4.EffectiveDropTexture);
        Assert.Equal(0.5f, reward4.EffectiveDropScale);
        Assert.Equal(38f, reward4.EffectiveDropOffsetX);
        Assert.Equal(42.5f, reward4.EffectiveDropOffsetY);
        Assert.Equal("award_pickup_arrow", reward4.EffectiveDropPickupEffect);
        Assert.Equal(40f, reward4.EffectiveDropPickupOffsetX);
        Assert.Equal(-20f, reward4.EffectiveDropPickupOffsetY);
        Assert.Equal("GOT_SHOVEL", reward4.EffectiveAwardTitleKey);
        Assert.Equal("SHOVEL", reward4.EffectiveAwardNameKey);
        Assert.Equal("SHOVEL_DESCRIPTION", reward4.EffectiveAwardDescriptionKey);
        Assert.Equal("Shovel_hi_res.png", reward4.EffectiveAwardArt);
        Assert.Equal(342f, reward4.AwardArtX);
        Assert.Equal(137f, reward4.EffectiveAwardArtY);
        Assert.Equal(1f, reward4.EffectiveAwardArtScale);
        Assert.Equal("zen_garden", reward4.EffectiveAwardMusic);
        Assert.Equal("white", reward4.EffectiveFade);
    }

    [Fact]
    public void ShovelDropVisualGeometry_AlignsWithPickupGlow_AndSeedDefaultsAreUnchanged()
    {
        const float coinX = 416f;
        const float coinY = 274f;
        var shovel = new LevelRewardDefinition { Kind = "shovel" };
        Assert.Equal("Shovel_hi_res.png", shovel.EffectiveDropTexture);
        Assert.Equal(0.5f, shovel.EffectiveDropScale);
        var visibleWidth = 116f * shovel.EffectiveDropScale;
        var visibleHeight = 125f * shovel.EffectiveDropScale;
        Assert.Equal(58f, visibleWidth);
        Assert.Equal(62.5f, visibleHeight);
        // Local Coin::Draw type 9: hi_res at unscaled anchor coin+(-20,-20), scale .5.
        Assert.Equal(coinX + 9f, coinX - 20f + 116f * 0.25f);
        Assert.Equal(coinY + 11.25f, coinY - 20f + 125f * 0.25f);
        // The Reward offset is the final visible centre, so DrawAward reconstructs that rect.
        var drawnLeft = coinX + shovel.EffectiveDropOffsetX - visibleWidth * 0.5f;
        var drawnTop = coinY + shovel.EffectiveDropOffsetY - visibleHeight * 0.5f;
        Assert.Equal(coinX + 9f, drawnLeft);
        Assert.Equal(coinY + 11.25f, drawnTop);
        Assert.Equal(coinX + 38f, coinX + shovel.EffectiveDropOffsetX);
        Assert.Equal(coinY + 42.5f, coinY + shovel.EffectiveDropOffsetY);
        // Local AwardPickupArrow emitter 0: system origin coin+(40,-20), glow emitterOffsetY +62.
        var glowCenter = new[] { coinX + shovel.EffectiveDropPickupOffsetX, coinY + shovel.EffectiveDropPickupOffsetY + 62f };
        Assert.Equal(new[] { coinX + 40f, coinY + 42f }, glowCenter);
        Assert.Equal(2f, glowCenter[0] - (coinX + shovel.EffectiveDropOffsetX));
        Assert.Equal(-0.5f, glowCenter[1] - (coinY + shovel.EffectiveDropOffsetY));

        var seed = new LevelRewardDefinition { Kind = "seed", SeedId = "WALL_NUT", Seeds = { "WALL_NUT" } };
        Assert.Equal(string.Empty, seed.EffectiveDropTexture);
        Assert.Equal(1f, seed.EffectiveDropScale);
        Assert.Equal(25f, seed.EffectiveDropOffsetX);
        Assert.Equal(35f, seed.EffectiveDropOffsetY);
        Assert.Equal(25f, seed.EffectiveDropPickupOffsetX);
        Assert.Equal(-25f, seed.EffectiveDropPickupOffsetY);
        Assert.Equal("seed_packet", seed.EffectiveDropPickupEffect);
        // SeedPacketGlow stays at coin+(25,37); the 50x70 packet stays at coin+(0,0).
        Assert.Equal(coinX + 25f, coinX + seed.EffectiveDropPickupOffsetX);
        Assert.Equal(coinY + 37f, coinY + seed.EffectiveDropPickupOffsetY + 62f);
    }

    [Fact]
    public void Embedded11To13SeedPackets_KeepOriginalDropAndPickupOrigins()
    {
        var data = GameDataLoader.LoadEmbedded();
        for (var index = 1; index <= 3; index++)
        {
            var reward = data.GetLevel(index).Definition.Reward!;
            Assert.Equal("seed", reward.EffectiveKind);
            Assert.Equal(string.Empty, reward.EffectiveDropTexture);
            Assert.Equal(1f, reward.EffectiveDropScale);
            Assert.Equal(25f, reward.EffectiveDropOffsetX);
            Assert.Equal(35f, reward.EffectiveDropOffsetY);
            Assert.Equal("seed_packet", reward.EffectiveDropPickupEffect);
            Assert.Equal(25f, reward.EffectiveDropPickupOffsetX);
            Assert.Equal(-25f, reward.EffectiveDropPickupOffsetY);
        }
    }

    [Fact]
    public void DropPickupEffect_DefaultsAndOverridesAreGenericRewardData()
    {
        var seed = new LevelRewardDefinition { Kind = "seed", SeedId = "WALL_NUT", Seeds = { "WALL_NUT" } };
        Assert.Equal("seed_packet", seed.EffectiveDropPickupEffect);
        Assert.Equal(25f, seed.EffectiveDropPickupOffsetX);
        Assert.Equal(-25f, seed.EffectiveDropPickupOffsetY);

        var shovel = new LevelRewardDefinition { Kind = "shovel" };
        Assert.Equal("award_pickup_arrow", shovel.EffectiveDropPickupEffect);
        Assert.Equal(40f, shovel.EffectiveDropPickupOffsetX);
        Assert.Equal(-20f, shovel.EffectiveDropPickupOffsetY);

        var disabled = new LevelRewardDefinition { Kind = "shovel", DropPickupEffect = "none" };
        Assert.Equal(string.Empty, disabled.EffectiveDropPickupEffect);

        var explicitEffect = new LevelRewardDefinition
        {
            Kind = "trophy",
            DropPickupEffect = " AWARD_PICKUP_ARROW ",
            DropPickupOffsetX = 12f,
            DropPickupOffsetY = -34f,
        };
        Assert.Equal("award_pickup_arrow", explicitEffect.EffectiveDropPickupEffect);
        Assert.Equal(12f, explicitEffect.EffectiveDropPickupOffsetX);
        Assert.Equal(-34f, explicitEffect.EffectiveDropPickupOffsetY);

        var legacyTrophy = new LevelRewardDefinition { Kind = "trophy" };
        Assert.Equal(string.Empty, legacyTrophy.EffectiveDropPickupEffect);
    }

    [Fact]
    public void Loader_RejectsUnknownRewardPickupEffect()
    {
        using var temp = new TempDirectory();
        var level = LevelJsonTestHelper.DefaultV3Level();
        level["reward"] = new JsonObject { ["kind"] = "shovel", ["dropPickupEffect"] = "mystery" };
        var path = LevelJsonTestHelper.WriteFile(level, temp.Path);

        var exception = Assert.Throws<LevelLoadException>(() =>
            GameDataLoader.LoadEmbedded(new LevelLoadOptions { FilePath = path }));
        Assert.Contains(exception.Problems, problem => problem.Path == "$.reward.dropPickupEffect");
    }

    [Fact]
    public void Loader_RejectsOutOfRangeDropPickupOffset()
    {
        using var temp = new TempDirectory();
        var level = LevelJsonTestHelper.DefaultV3Level();
        level["reward"] = new JsonObject { ["kind"] = "shovel", ["dropPickupOffsetY"] = -10001 };
        var path = LevelJsonTestHelper.WriteFile(level, temp.Path);

        var exception = Assert.Throws<LevelLoadException>(() =>
            GameDataLoader.LoadEmbedded(new LevelLoadOptions { FilePath = path }));
        Assert.Contains(exception.Problems, problem => problem.Path == "$.reward.dropPickupOffsetY");
    }

    [Fact]
    public void RuntimeLawnStrings_ExposeShovelTitleNameAndDescriptionInEnglishAndChinese()
    {
        var en = LoadStrings(Path.Combine("assets_local", "generated", "startup_slice", "text", "LawnStrings_en.json"));
        Assert.Equal("You got the shovel!", en.GetProperty("GOT_SHOVEL").GetString());
        Assert.Equal("Shovel", en.GetProperty("SHOVEL").GetString());
        Assert.Equal("Lets you dig up a plant\nto make room for\nanother plant",
            en.GetProperty("SHOVEL_DESCRIPTION").GetString());

        var cn = LoadStrings(Path.Combine("assets_local", "generated", "startup_slice", "locale", "cn_shared", "strings", "LawnStrings.json"));
        Assert.Equal("你得到一把铁铲！", cn.GetProperty("GOT_SHOVEL").GetString());
        Assert.Equal("铁铲", cn.GetProperty("SHOVEL").GetString());
        Assert.Equal("让你挖出一株植物，腾出空间给其他植物", cn.GetProperty("SHOVEL_DESCRIPTION").GetString());
    }

    [Fact]
    public void ShovelHiRes_AssetIsTheOriginal116By125Artwork()
    {
        var path = FindUpward(Path.Combine("assets_local", "generated", "startup_slice", "images", "Shovel_hi_res.png"));
        var header = new byte[24];
        using (var stream = File.OpenRead(path))
        {
            Assert.Equal(24, stream.Read(header, 0, header.Length));
        }
        Assert.Equal("Shovel_hi_res.png", Path.GetFileName(path));
        Assert.Equal(116, BinaryPrimitives.ReadInt32BigEndian(header.AsSpan(16, 4)));
        Assert.Equal(125, BinaryPrimitives.ReadInt32BigEndian(header.AsSpan(20, 4)));

        var glowPath = FindUpward(Path.Combine("assets_local", "generated", "startup_slice", "images", "AwardPickupGlow.png"));
        using (var stream = File.OpenRead(glowPath))
        {
            Assert.Equal(24, stream.Read(header, 0, header.Length));
        }
        Assert.Equal("AwardPickupGlow.png", Path.GetFileName(glowPath));
        Assert.Equal(176, BinaryPrimitives.ReadInt32BigEndian(header.AsSpan(16, 4)));
        Assert.Equal(176, BinaryPrimitives.ReadInt32BigEndian(header.AsSpan(20, 4)));
    }

    private static JsonElement LoadStrings(string relativePath)
    {
        var path = FindUpward(relativePath);
        using var document = JsonDocument.Parse(File.ReadAllText(path));
        return document.RootElement.Clone();
    }

    private static string FindUpward(string relativePath)
    {
        foreach (var start in new[] { AppContext.BaseDirectory, Directory.GetCurrentDirectory() })
        {
            for (var directory = new DirectoryInfo(start); directory != null; directory = directory.Parent)
            {
                var candidate = Path.Combine(directory.FullName, relativePath);
                if (File.Exists(candidate))
                    return candidate;
            }
        }
        throw new FileNotFoundException($"Could not locate {relativePath} above the test output directory");
    }
}
