using System.Text.Json.Nodes;
using PVZGodotZP.Data;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>r23: ReadySetPlant and Reward are data definitions shared by every level (no ID/seed branches).</summary>
public class RewardR23Tests
{
    private static GameData Data => GameDataLoader.LoadEmbedded();

    [Fact]
    public void Embedded11And12_ShareTheSameReadySetPlantDataDefinition()
    {
        var data = Data;
        var level1 = data.GetLevel(1).Definition;
        var level2 = data.GetLevel(2).Definition;
        var ready1 = Assert.IsType<LevelReadySetPlantDefinition>(level1.ReadySetPlant);
        var ready2 = Assert.IsType<LevelReadySetPlantDefinition>(level2.ReadySetPlant);
        Assert.True(ready1.Enabled);
        Assert.True(ready2.Enabled);
        Assert.Null(level1.Tutorial);
        Assert.Null(level2.Tutorial);
        Assert.Equal(1830, ready2.DurationTicks);
        Assert.Equal(ready1.DurationTicks, ready2.DurationTicks);
        Assert.Equal(ready1.Cue, ready2.Cue);
        Assert.Equal("readysetplant.ogg", ready2.Cue);
        Assert.Equal(ready1.BannerReady, ready2.BannerReady);
        Assert.Equal(ready1.BannerSet, ready2.BannerSet);
        Assert.Equal(ready1.BannerPlant, ready2.BannerPlant);
        Assert.Equal(ready1.X, ready2.X);
        Assert.Equal(ready1.Y, ready2.Y);
    }

    [Fact]
    public void EmbeddedRewards_ExposeGenericKindSeedIdAndDefaults()
    {
        var data = Data;
        var reward1 = data.GetLevel(1).Definition.Reward!;
        var reward2 = data.GetLevel(2).Definition.Reward!;
        Assert.Equal("seed", reward1.EffectiveKind);
        Assert.Equal("SUNFLOWER", reward1.SeedId);
        Assert.Equal("SUNFLOWER", reward1.EffectiveSeedId);
        Assert.Equal(new[] { "SUNFLOWER" }, reward1.GetUnlockSeedIds());
        Assert.Equal("zen_garden", reward1.EffectiveAwardMusic);
        Assert.Equal("NEW_PLANT", reward1.EffectiveAwardTitleKey);
        Assert.False(reward1.IsBlackFade);
        Assert.Equal("CHERRY_BOMB", reward2.SeedId);
        Assert.Equal("CHERRY_BOMB", reward2.EffectiveSeedId);
        Assert.Equal(new[] { "CHERRY_BOMB" }, reward2.GetUnlockSeedIds());

        // Legacy v2 reward objects without the new fields keep the seed defaults.
        var legacySeedReward = data.GetLevel(3).Definition.Reward!;
        Assert.Equal("seed", legacySeedReward.EffectiveKind);
        Assert.Equal("WALL_NUT", legacySeedReward.EffectiveSeedId);
        Assert.Equal("zen_garden", legacySeedReward.EffectiveAwardMusic);
        Assert.False(legacySeedReward.IsBlackFade);
        // 1-9 is the non-plant COIN_NOTE(15) award: paper fade is black; all other embedded rewards are white.
        var noteReward = data.GetLevel(9).Definition.Reward!;
        Assert.Equal("note", noteReward.EffectiveKind);
        Assert.True(noteReward.IsBlackFade);
        // r52: every COIN_NOTE level (9/19/29/39/49) is a paper note with a black fade; other rewards stay white.
        Assert.All(data.Levels.Where(level => level.Definition.Reward != null),
            level => Assert.Equal(level.Definition.Reward!.EffectiveKind == "note", level.Definition.Reward!.IsBlackFade));
    }

    [Fact]
    public void TrophyReward_DefaultsToHiResTextureHalfScaleAndZenMusic()
    {
        var reward = new LevelRewardDefinition { Kind = "trophy" };
        Assert.Equal("trophy", reward.EffectiveKind);
        Assert.Equal("trophy_hi_res.png", reward.EffectiveDropTexture);
        Assert.Equal(0.5f, reward.EffectiveDropScale);
        Assert.Equal("GOT_TROPHY", reward.EffectiveAwardTitleKey);
        Assert.Equal("zen_garden", reward.EffectiveAwardMusic);
        Assert.False(reward.IsPaperAward);
        Assert.Equal("white", reward.EffectiveFade);
        Assert.True(reward.HasDrop);
        Assert.Empty(reward.GetUnlockSeedIds());
    }

    [Fact]
    public void NoteReward_FadeBlackAndSilentAwardMusicAreDataFields()
    {
        var reward = new LevelRewardDefinition { Kind = "note", DropTexture = "note.png" };
        Assert.True(reward.IsBlackFade);
        Assert.Equal("black", reward.EffectiveFade);
        Assert.True(reward.IsPaperAward);
        Assert.Equal(string.Empty, reward.EffectiveAwardMusic);
        Assert.Equal("FOUND_NOTE", reward.EffectiveAwardTitleKey);
        Assert.True(reward.HasDrop);
        var paperByFade = new LevelRewardDefinition { Seeds = { "SUNFLOWER" }, Fade = "black" };
        Assert.True(paperByFade.IsPaperAward);
        Assert.Equal(string.Empty, paperByFade.EffectiveAwardMusic);
        var specialLike = new LevelRewardDefinition { Kind = "trophy", Seeds = { "WALL_NUT" } };
        Assert.Equal("zen_garden", specialLike.EffectiveAwardMusic);
        Assert.False(specialLike.IsPaperAward);
    }

    [Fact]
    public void UnlockSeedIds_NormalizeAndDeduplicate()
    {
        var reward = new LevelRewardDefinition { Seeds = { " sunflower ", "SUNFLOWER", "", "cherry_bomb" } };
        Assert.Equal(new[] { "SUNFLOWER", "CHERRY_BOMB" }, reward.GetUnlockSeedIds());
    }

    [Fact]
    public void Loader_AcceptsTrophyRewardWithExplicitSilentAwardMusic()
    {
        using var temp = new TempDirectory();
        var level = LevelJsonTestHelper.DefaultV3Level();
        level["reward"] = new JsonObject
        {
            ["kind"] = "trophy",
            ["text"] = "You got a Trophy!",
            ["awardMusic"] = string.Empty,
            ["dropScale"] = 0.5,
        };
        var path = LevelJsonTestHelper.WriteFile(level, temp.Path);

        var data = GameDataLoader.LoadEmbedded(new LevelLoadOptions { FilePath = path });
        var reward = data.GetLevel(51).Definition.Reward!;
        Assert.Equal("trophy", reward.EffectiveKind);
        Assert.Equal("trophy_hi_res.png", reward.EffectiveDropTexture);
        Assert.Equal(0.5f, reward.EffectiveDropScale);
        Assert.Equal(string.Empty, reward.EffectiveAwardMusic);
        Assert.Equal("GOT_TROPHY", reward.EffectiveAwardTitleKey);
    }

    [Fact]
    public void Loader_RejectsUnknownRewardKind()
    {
        using var temp = new TempDirectory();
        var level = LevelJsonTestHelper.DefaultV3Level();
        level["reward"] = new JsonObject { ["kind"] = "mystery", ["seeds"] = new JsonArray("SUNFLOWER") };
        var path = LevelJsonTestHelper.WriteFile(level, temp.Path);

        var exception = Assert.Throws<LevelLoadException>(() =>
            GameDataLoader.LoadEmbedded(new LevelLoadOptions { FilePath = path }));
        Assert.Contains(exception.Problems, problem => problem.Path == "$.reward.kind");
    }

    [Fact]
    public void Loader_RejectsSeedIdNotListedInSeeds()
    {
        using var temp = new TempDirectory();
        var level = LevelJsonTestHelper.DefaultV3Level();
        level["reward"] = new JsonObject
        {
            ["kind"] = "seed",
            ["seedId"] = "WALL_NUT",
            ["seeds"] = new JsonArray("SUNFLOWER"),
        };
        var path = LevelJsonTestHelper.WriteFile(level, temp.Path);

        var exception = Assert.Throws<LevelLoadException>(() =>
            GameDataLoader.LoadEmbedded(new LevelLoadOptions { FilePath = path }));
        Assert.Contains(exception.Problems, problem => problem.Path == "$.reward.seedId");
    }

    [Fact]
    public void Loader_RejectsNoteWithoutDropTexture()
    {
        using var temp = new TempDirectory();
        var level = LevelJsonTestHelper.DefaultV3Level();
        level["reward"] = new JsonObject { ["kind"] = "note", ["fade"] = "black" };
        var path = LevelJsonTestHelper.WriteFile(level, temp.Path);

        var exception = Assert.Throws<LevelLoadException>(() =>
            GameDataLoader.LoadEmbedded(new LevelLoadOptions { FilePath = path }));
        Assert.Contains(exception.Problems, problem => problem.Path == "$.reward.dropTexture");
    }

    [Fact]
    public void Loader_RejectsUnknownFade()
    {
        using var temp = new TempDirectory();
        var level = LevelJsonTestHelper.DefaultV3Level();
        level["reward"] = new JsonObject
        {
            ["seeds"] = new JsonArray("SUNFLOWER"),
            ["fade"] = "rainbow",
        };
        var path = LevelJsonTestHelper.WriteFile(level, temp.Path);

        var exception = Assert.Throws<LevelLoadException>(() =>
            GameDataLoader.LoadEmbedded(new LevelLoadOptions { FilePath = path }));
        Assert.Contains(exception.Problems, problem => problem.Path == "$.reward.fade");
    }
}
