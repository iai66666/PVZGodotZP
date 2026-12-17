using PVZGodotZP.Data;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>r26: data contracts for 1-5..1-10, generic mode ids, conveyor pools and rewards.</summary>
public class LevelR26Tests
{
    private static GameData Data => GameDataLoader.LoadEmbedded();

    [Fact]
    public void Embedded15To110_AreV3_WithSourceWavesAndModes()
    {
        var data = Data;
        var counts = new[] { 8, 10, 20, 10, 20, 20 };
        var firstCountdowns = new[] { 200, 1800, 1800, 1800, 1800, 100 };
        for (var i = 0; i < 6; i++)
        {
            var index = 5 + i;
            var level = data.GetLevel(index).Definition;
            Assert.Equal(3, level.SchemaVersion);
            Assert.Equal(index, level.Index);
            Assert.Equal($"1-{index}", level.Id);
            Assert.Equal(new[] { 0, 1, 2, 3, 4 }, level.Terrain.PlayableRows);
            Assert.Equal(50, level.StartingSun);
            Assert.Equal(counts[i], level.Waves.Count);
            Assert.Equal(firstCountdowns[i], level.Waves.FirstCountdown);
            Assert.Equal(1800, level.FirstCountdownReplay);
            if (index == 5)
            {
                // r67: 1-5 is the shovel-tutorial intro: no READY SET PLANT, Crazy Dave theme,
                // non-scrolling flat camera, effective playable tick 6000+550+2500 = 9050.
                Assert.True(level.ReadySetPlant is { Enabled: false });
                Assert.NotNull(level.Dave?.ShovelTutorial);
                Assert.Equal("crazy_dave", level.Intro!.Music!.Track);
                Assert.Equal(0, level.Intro.Music.FadeOutTicks);
                Assert.Equal(-1, level.Intro.Music.FadeOutStartTick);
                Assert.Equal(new[] { 0f, 0f }, level.Intro.Camera.Keyframes.Select(k => k.X).ToArray());
                Assert.Equal(9050, level.Intro.DurationTicks);
                Assert.True(level.Presentation.ShowShovelInIntro);
            }
            else
            {
                Assert.True(level.ReadySetPlant is { Enabled: true, DurationTicks: 1830 });
                Assert.Equal(150, level.Intro!.Music!.FadeOutTicks);
                Assert.Equal(6550, level.Intro.Music.FadeOutStartTick);
                Assert.Equal(8380, level.Intro.DurationTicks);
            }
            Assert.Equal("background1.jpg", level.Background!.Texture);
            Assert.Equal(-220, level.Background.OffsetX);
            Assert.False(level.Intro is null);
            Assert.Equal(6000, level.Intro!.Camera.Keyframes[^1].Tick);
            Assert.Empty(level.Lawn!.SodRows);
            Assert.Null(level.Lawn.SodRoll);
            Assert.Equal(550, level.Lawn.MowerEntryTicks);
            Assert.Equal((i switch { 0 => 10, 1 => 5, 2 => 6, 3 => 6, 4 => 6, _ => 10 }),
                level.Presentation.SeedBankSlots);
        }

        var level15 = data.GetLevel(5).Definition;
        Assert.True(level15.IsMinigame);
        Assert.Equal("wallnut_bowling", level15.MinigameMode);
        Assert.Equal("weighted_pool", level15.ConveyorMode);
        Assert.Equal("conveyor", level15.SeedBank.Mode);
        Assert.Empty(level15.SeedBank.Seeds);
        // r40: level capability switch only; profile SHOVEL unlock gates the HUD independently.
        Assert.True(level15.Presentation.ShowShovel);
        Assert.Null(level15.Presentation.ShovelTutorial);
        Assert.Null(level15.Presentation.HintBand);
        Assert.Equal(10, level15.Conveyor!.SlotCapacity);
        Assert.Equal(400, level15.Conveyor.StartCountdownTicks);
        Assert.Equal(new[] { "WALL_NUT" }, level15.Conveyor.InitialCards);
        Assert.Equal(new[] { ("WALL_NUT", 85), ("EXPLODE_O_NUT", 15) },
            level15.Conveyor.Pool.Select(entry => (entry.CardId, entry.Weight)));
        Assert.Null(level15.Conveyor.CrowdWeightRule);
        Assert.False(level15.Conveyor.LastCardHalfWeight);
        Assert.Equal(new[] { 0, 1, 2 }, level15.WallnutBowling!.AllowedColumns);
        Assert.Equal((268, 77), (level15.WallnutBowling.StripeX, level15.WallnutBowling.StripeY));
        Assert.Equal("POTATO_MINE", level15.Reward!.EffectiveSeedId);
        Assert.Equal("1-6", level15.NextLevel);

        var level110 = data.GetLevel(10).Definition;
        Assert.False(level110.IsMinigame);
        Assert.Equal(string.Empty, level110.MinigameMode);
        Assert.Equal("weighted_pool", level110.ConveyorMode);
        Assert.Equal("conveyor", level110.SeedBank.Mode);
        Assert.Null(level110.WallnutBowling);
        Assert.Equal(10, level110.Conveyor!.SlotCapacity);
        Assert.Equal(200, level110.Conveyor.StartCountdownTicks);
        Assert.Empty(level110.Conveyor.InitialCards);
        Assert.Equal(new[] { ("PEASHOOTER", 20), ("CHERRY_BOMB", 20), ("WALL_NUT", 15),
            ("REPEATER", 20), ("SNOW_PEA", 10), ("CHOMPER", 5), ("POTATO_MINE", 10) },
            level110.Conveyor.Pool.Select(entry => (entry.CardId, entry.Weight)));
        Assert.Equal((3, 4), (level110.Conveyor.CrowdWeightRule!.MinCountFor5, level110.Conveyor.CrowdWeightRule.MinCountFor1));
        Assert.True(level110.Conveyor.LastCardHalfWeight);
        Assert.Equal("PUFF_SHROOM", level110.Reward!.EffectiveSeedId);
        Assert.Equal("2-1", level110.NextLevel);
        Assert.True(level110.Presentation.ShowShovel);

        for (var index = 6; index <= 9; index++)
        {
            var level = data.GetLevel(index).Definition;
            Assert.False(level.IsMinigame);
            Assert.Equal(string.Empty, level.MinigameMode);
            Assert.Equal(string.Empty, level.ConveyorMode);
            Assert.Null(level.Conveyor);
            Assert.NotEqual("conveyor", level.SeedBank.Mode);
        }
        Assert.Equal("SNOW_PEA", data.GetLevel(6).Definition.Reward!.EffectiveSeedId);
        Assert.Equal("CHOMPER", data.GetLevel(7).Definition.Reward!.EffectiveSeedId);
        Assert.Equal("REPEATER", data.GetLevel(8).Definition.Reward!.EffectiveSeedId);
        Assert.Equal("note", data.GetLevel(9).Definition.Reward!.EffectiveKind);
        Assert.True(data.GetLevel(9).Definition.Reward!.IsBlackFade);
        Assert.Empty(data.GetLevel(9).Definition.Reward!.Seeds);
    }

    [Fact]
    public void Waves15To110_MatchSourceBudgetsForcedAndMissing()
    {
        var data = Data;
        var expected = new Dictionary<int, (int[] BasePoints, int[] Spend)>
        {
            [5] = (new[] { 1, 1, 1, 2, 2, 2, 3, 3 }, new[] { 4, 4, 4, 8, 8, 8, 12, 10 }),
            [6] = (new[] { 1, 1, 1, 2, 2, 2, 3, 3, 3, 4 }, new[] { 1, 1, 1, 2, 2, 0, 3, 3, 3, 1 }),
            [7] = (new[] { 1, 1, 1, 2, 2, 2, 3, 3, 3, 4, 4, 4, 5, 5, 5, 6, 6, 6, 7, 7 },
                new[] { 1, 1, 1, 2, 2, 2, 3, 3, 3, 5, 4, 4, 5, 5, 5, 6, 6, 6, 7, 5 }),
            [8] = (new[] { 1, 1, 1, 2, 2, 2, 3, 3, 3, 4 }, new[] { 1, 1, 1, 2, 2, 0, 3, 3, 3, 0 }),
            [9] = (new[] { 1, 1, 1, 2, 2, 2, 3, 3, 3, 4, 4, 4, 5, 5, 5, 6, 6, 6, 7, 7 },
                new[] { 1, 1, 1, 2, 2, 2, 3, 3, 3, 5, 4, 4, 5, 5, 5, 6, 6, 6, 7, 1 }),
            [10] = (new[] { 1, 1, 1, 2, 2, 2, 3, 3, 3, 4, 4, 4, 5, 5, 5, 6, 6, 6, 7, 7 },
                new[] { 3, 3, 3, 6, 6, 6, 9, 9, 9, 15, 12, 12, 15, 15, 15, 18, 18, 18, 21, 19 }),
        };
        var flagIndices = new Dictionary<int, int[]>
        {
            [5] = new[] { 7 }, [6] = new[] { 9 }, [7] = new[] { 9, 19 }, [8] = new[] { 9 },
            [9] = new[] { 9, 19 }, [10] = new[] { 9, 19 },
        };
        foreach (var pair in expected)
        {
            var plan = LevelInterpreter.Interpret(data.GetLevel(pair.Key), data);
            var budgets = plan.Waves.Points!.Budgets;
            Assert.Equal(pair.Value.BasePoints, budgets.Select(budget => budget.BasePoints));
            Assert.Equal(pair.Value.Spend, budgets.Select(budget => budget.SpendBudget));
            Assert.Equal(flagIndices[pair.Key], plan.Waves.Points.FlagWaveIndices);
            Assert.Equal(pair.Key == 5 ? 200 : pair.Key == 10 ? 100 : 1800, plan.Waves.FirstCountdownTicks);
            Assert.Equal(1800, plan.Waves.FirstCountdownReplayTicks);
        }

        var b6 = LevelInterpreter.Interpret(data.GetLevel(6), data).Waves.Points!.Budgets;
        Assert.Equal(new[] { 3 }, b6[5].ForcedZombieTypeIndices);
        Assert.Equal(new[] { 0, 0, 0, 0, 1, 3 }, b6[9].ForcedZombieTypeIndices);
        Assert.Equal(new[] { 2 }, b6[9].MissingZombieTypeIndices);
        Assert.Equal(1, b6[9].SpendBudget);
        var b8 = LevelInterpreter.Interpret(data.GetLevel(8), data).Waves.Points!.Budgets;
        Assert.Equal(new[] { 4 }, b8[5].ForcedZombieTypeIndices);
        Assert.Equal(new[] { 0, 0, 0, 0, 1, 4 }, b8[9].ForcedZombieTypeIndices);
        Assert.Equal(new[] { 2 }, b8[9].MissingZombieTypeIndices);
        Assert.Equal(0, b8[9].SpendBudget);
        var b10 = LevelInterpreter.Interpret(data.GetLevel(10), data).Waves.Points!.Budgets;
        Assert.Equal(new[] { 0, 0, 0, 0, 0, 0, 0, 1 }, b10[19].ForcedZombieTypeIndices);
        Assert.Equal(new[] { 2, 3, 4 }, b10[19].MissingZombieTypeIndices);
        Assert.Equal(19, b10[19].SpendBudget);
    }

    [Fact]
    public void ConveyorModes_AreInterpretedAsConveyor_WithExpectedCardsAndChooserLists()
    {
        var data = Data;
        var cards = CardCatalog.LoadEmbedded(data);
        foreach (var index in new[] { 5, 10 })
        {
            var plan = LevelInterpreter.Interpret(data.GetLevel(index), data);
            var definition = data.GetLevel(index).Definition;
            Assert.Equal(definition.ConveyorMode, plan.ConveyorMode);
            Assert.Equal(definition.MinigameMode, plan.MinigameMode);
            Assert.Equal(definition.IsMinigame, plan.IsMinigame);
            Assert.Equal(CardSelectionMode.Conveyor, plan.CardSelection);
            Assert.Empty(plan.Cards);
            Assert.Empty(plan.ChooserPoolSeedIndices);
            Assert.True(cards.Contains("WALL_NUT"));
        }
        Assert.True(data.GetLevel(5).Definition.IsMinigame);
        Assert.Equal("wallnut_bowling", LevelInterpreter.Interpret(data.GetLevel(5), data).MinigameMode);
        Assert.False(data.GetLevel(10).Definition.IsMinigame);
        Assert.Equal(string.Empty, LevelInterpreter.Interpret(data.GetLevel(10), data).MinigameMode);

        Assert.Equal(new[] { "PEASHOOTER", "SUNFLOWER", "CHERRY_BOMB", "WALL_NUT", "POTATO_MINE" },
            LevelInterpreter.Interpret(data.GetLevel(6), data).Cards.Select(card => card.SeedId));
        Assert.Equal(new[] { "PEASHOOTER", "SUNFLOWER", "CHERRY_BOMB", "WALL_NUT", "POTATO_MINE", "SNOW_PEA" },
            LevelInterpreter.Interpret(data.GetLevel(7), data).Cards.Select(card => card.SeedId));
        var plan8 = LevelInterpreter.Interpret(data.GetLevel(8), data);
        Assert.Equal(CardSelectionMode.Chooser, plan8.CardSelection);
        Assert.Equal(6, plan8.ChooserRequired);
        Assert.Equal(7, plan8.ChooserPoolSeedIndices.Count);
        var plan9 = LevelInterpreter.Interpret(data.GetLevel(9), data);
        Assert.Equal(CardSelectionMode.Chooser, plan9.CardSelection);
        Assert.Equal(6, plan9.ChooserRequired);
        Assert.Equal(8, plan9.ChooserPoolSeedIndices.Count);
        Assert.Empty(plan8.Cards);
    }

    [Fact]
    public void CardCatalog_ResolvesExplodeONutAsNonPlantCardAndAllowsConveyorCardIds()
    {
        var data = Data;
        var cards = CardCatalog.LoadEmbedded(data);
        Assert.True(cards.TryGet("EXPLODE_O_NUT", out var explode));
        Assert.Equal("EXPLODE_O_NUT", explode.Id);
        Assert.False(explode.IsPlant);
        Assert.Equal(-1, explode.SeedIndex);
        Assert.Equal(string.Empty, explode.ActorId);
        Assert.False(explode.ShowPrice);
        Assert.Null(explode.Cost);
        Assert.Equal(0, explode.RechargeTicks);
        foreach (var (index, entry) in new[] { (5, data.GetLevel(5).Definition.Conveyor!.Pool), (10, data.GetLevel(10).Definition.Conveyor!.Pool) })
        {
            _ = index;
            Assert.All(entry, item => Assert.True(cards.TryGet(item.CardId, out _)));
        }
    }
}
