using System.Buffers.Binary;
using System.Text.Json.Nodes;
using PVZGodotZP.Data;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>r52: COIN_NOTE(15) drops ZombieNoteSmall and opens one generic, JSON-configured paper-note AwardScreen.</summary>
public class RewardNoteR52Tests
{
    private static GameData Data => GameDataLoader.LoadEmbedded();

    [Fact]
    public void EmbeddedNoteLevels_UseSmallNoteDropAndOriginalRetailNotePages()
    {
        var data = Data;
        var expected = new (int Index, string Id, string Background, string Text, float X, float Y)[]
        {
            (9, "note1", "background1.jpg", "ZombieNote1.png", 131f, 132f),
            (19, "note2", "background2.jpg", "ZombieNote2.png", 133f, 127f),
            (29, "note3", "background1.jpg", "ZombieNote3.png", 120f, 117f),
            (39, "note4", "background2.jpg", "ZombieNote4.png", 102f, 117f),
            (49, "finalNote", "background1.jpg", "Zombiefinalnote.png", 114f, 138f),
        };
        foreach (var e in expected)
        {
            var reward = data.GetLevel(e.Index).Definition.Reward!;
            Assert.Equal("note", reward.EffectiveKind);
            Assert.Equal("ZombieNoteSmall.png", reward.EffectiveDropTexture);
            Assert.Equal(1f, reward.EffectiveDropScale);
            // COIN_NOTE_SMALL 78x52: top-left at coin origin -> centre coin+(39,26), arrow origin coin+(39,-34).
            Assert.Equal(39f, reward.EffectiveDropOffsetX);
            Assert.Equal(26f, reward.EffectiveDropOffsetY);
            Assert.Equal("award_pickup_arrow", reward.EffectiveDropPickupEffect);
            Assert.Equal(39f, reward.EffectiveDropPickupOffsetX);
            Assert.Equal(-34f, reward.EffectiveDropPickupOffsetY);
            Assert.True(reward.IsPaperAward);
            Assert.True(reward.IsBlackFade);
            Assert.Equal(string.Empty, reward.EffectiveAwardMusic);
            Assert.Equal("FOUND_NOTE", reward.EffectiveAwardTitleKey);
            Assert.Equal(e.Id, reward.NoteId);
            Assert.Equal("ZombieNote.png", reward.EffectiveNotePaperTexture);
            Assert.Equal(80f, reward.EffectiveNotePaperX);
            Assert.Equal(80f, reward.EffectiveNotePaperY);
            Assert.Equal(e.Background, reward.EffectiveNoteBackgroundTexture);
            Assert.Equal(-700f, reward.EffectiveNoteBackgroundX);
            Assert.Equal(-300f, reward.EffectiveNoteBackgroundY);
            Assert.Equal(2800f, reward.EffectiveNoteBackgroundWidth);
            Assert.Equal(1200f, reward.EffectiveNoteBackgroundHeight);
            Assert.Equal(e.Text, reward.EffectiveNoteTextTexture);
            Assert.Equal(e.X, reward.EffectiveNoteTextX);
            Assert.Equal(e.Y, reward.EffectiveNoteTextY);
            Assert.Equal(20f, reward.EffectiveAwardButtonOffsetY);
            Assert.Empty(reward.Seeds);
            Assert.Empty(reward.GetUnlockIds());
        }
        // Only the five retail NOTE levels are paper notes; the rest stay on their original white assets.
        Assert.Equal(5, data.Levels.Count(level => level.Definition.Reward is { EffectiveKind: "note" }));
    }

    [Fact]
    public void NoteReward_DefaultsMatchRetailPaperPresentationWithoutAnyLevelContext()
    {
        var reward = new LevelRewardDefinition { Kind = "note", DropTexture = "custom.png" };
        Assert.Equal("custom.png", reward.EffectiveDropTexture);
        Assert.Equal(39f, reward.EffectiveDropOffsetX);
        Assert.Equal(26f, reward.EffectiveDropOffsetY);
        Assert.Equal("award_pickup_arrow", reward.EffectiveDropPickupEffect);
        Assert.Equal(39f, reward.EffectiveDropPickupOffsetX);
        Assert.Equal(-34f, reward.EffectiveDropPickupOffsetY);
        Assert.Equal("background1.jpg", reward.EffectiveNoteBackgroundTexture);
        Assert.Equal("ZombieNote.png", reward.EffectiveNotePaperTexture);
        Assert.Equal(80f, reward.EffectiveNotePaperX);
        Assert.Equal(80f, reward.EffectiveNotePaperY);
        Assert.Equal(string.Empty, reward.EffectiveNoteTextTexture);
        Assert.Equal(131f, reward.EffectiveNoteTextX);
        Assert.Equal(132f, reward.EffectiveNoteTextY);
        Assert.Equal(20f, reward.EffectiveAwardButtonOffsetY);
        Assert.Equal(0f, new LevelRewardDefinition { Kind = "seed", SeedId = "SUNFLOWER" }.EffectiveAwardButtonOffsetY);
    }

    [Fact]
    public void Loader_AcceptsSyntheticNoteConfigOnAnyLevel_WithCustomLayoutAndTextKey()
    {
        using var temp = new TempDirectory();
        var level = LevelJsonTestHelper.DefaultV3Level();
        level["reward"] = new JsonObject
        {
            ["kind"] = "note",
            ["dropTexture"] = "ZombieNoteSmall.png",
            ["awardMusic"] = string.Empty,
            ["awardTitleKey"] = "FOUND_NOTE",
            ["noteId"] = "synthetic-note",
            ["noteBackgroundTexture"] = "background2.jpg",
            ["noteBackgroundX"] = -680,
            ["noteBackgroundY"] = -310,
            ["noteBackgroundWidth"] = 2760,
            ["noteBackgroundHeight"] = 1180,
            ["notePaperTexture"] = "ZombieNote.png",
            ["notePaperX"] = 90,
            ["notePaperY"] = 70,
            ["noteTextTexture"] = "ZombieNote4.png",
            ["noteTextX"] = 102,
            ["noteTextY"] = 117,
            ["noteTextKey"] = "FOUND_NOTE",
            ["awardButtonOffsetY"] = 24,
        };
        var path = LevelJsonTestHelper.WriteFile(level, temp.Path);

        var data = GameDataLoader.LoadEmbedded(new LevelLoadOptions { FilePath = path });
        var reward = data.GetLevel(51).Definition.Reward!;
        Assert.Equal("note", reward.EffectiveKind);
        Assert.Equal("synthetic-note", reward.NoteId);
        Assert.Equal("background2.jpg", reward.EffectiveNoteBackgroundTexture);
        Assert.Equal(-680f, reward.EffectiveNoteBackgroundX);
        Assert.Equal(-310f, reward.EffectiveNoteBackgroundY);
        Assert.Equal(2760f, reward.EffectiveNoteBackgroundWidth);
        Assert.Equal(1180f, reward.EffectiveNoteBackgroundHeight);
        Assert.Equal(90f, reward.EffectiveNotePaperX);
        Assert.Equal(70f, reward.EffectiveNotePaperY);
        Assert.Equal("ZombieNote4.png", reward.EffectiveNoteTextTexture);
        Assert.Equal(102f, reward.EffectiveNoteTextX);
        Assert.Equal(117f, reward.EffectiveNoteTextY);
        Assert.Equal("FOUND_NOTE", reward.NoteTextKey);
        Assert.Equal(24f, reward.EffectiveAwardButtonOffsetY);
        Assert.True(reward.IsBlackFade);
        Assert.Equal(string.Empty, reward.EffectiveAwardMusic);
    }

    [Fact]
    public void Loader_RejectsInvalidNoteLayoutSizes()
    {
        using var temp = new TempDirectory();
        var level = LevelJsonTestHelper.DefaultV3Level();
        level["reward"] = new JsonObject
        {
            ["kind"] = "note",
            ["dropTexture"] = "ZombieNoteSmall.png",
            ["noteBackgroundWidth"] = 0,
        };
        var path = LevelJsonTestHelper.WriteFile(level, temp.Path);
        var exception = Assert.Throws<LevelLoadException>(() =>
            GameDataLoader.LoadEmbedded(new LevelLoadOptions { FilePath = path }));
        Assert.Contains(exception.Problems, problem => problem.Path == "$.reward.noteBackgroundWidth");
    }

    [Fact]
    public void NoteTextures_AreCompositedRGBAWithExpectedDimensions()
    {
        // Retail resource xml: ZOMBIE_NOTE = ZombieNote.jpg + ZombieNote_.png alpha;
        // ZOMBIE_NOTE1..4/FINAL = ZombieNoteBlack* path + ZombieNote* alphagrid.
        // The project ships the already-composited transparent layers, both EN and CN overlays.
        var root = "assets_local/generated/startup_slice";
        AssertPng(FindUpward($"{root}/images/ZombieNote.png"), 654, 427);
        AssertPng(FindUpward($"{root}/images/ZombieNoteSmall.png"), 78, 52);
        var pages = new (string Name, int Width, int Height)[]
        {
            ("ZombieNote1.png", 537, 344), ("ZombieNote2.png", 550, 343),
            ("ZombieNote3.png", 574, 361), ("ZombieNote4.png", 575, 356),
            ("Zombiefinalnote.png", 546, 321),
        };
        foreach (var page in pages)
        {
            AssertPng(FindUpward($"{root}/images/{page.Name}"), page.Width, page.Height);
            AssertPng(FindUpward($"{root}/locale/cn_shared/images/{page.Name}"), page.Width, page.Height);
        }
        Assert.True(File.Exists(FindUpward($"{root}/sounds/paper.ogg")));
    }

    private static void AssertPng(string path, int width, int height)
    {
        var header = new byte[33];
        using (var stream = File.OpenRead(path))
            Assert.Equal(header.Length, stream.Read(header, 0, header.Length));
        Assert.Equal(new byte[] { 0x89, 0x50, 0x4e, 0x47, 0x0d, 0x0a, 0x1a, 0x0a }, header[..8]);
        Assert.Equal(width, BinaryPrimitives.ReadInt32BigEndian(header.AsSpan(16, 4)));
        Assert.Equal(height, BinaryPrimitives.ReadInt32BigEndian(header.AsSpan(20, 4)));
        Assert.Equal(8, header[24]); // bit depth
        Assert.Equal(6, header[25]); // PNG color type 6 = RGBA (not opaque RGB)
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
