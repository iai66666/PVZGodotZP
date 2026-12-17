using PVZGodotZP.Core;
using PVZGodotZP.Data;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>
/// r54 夜晚关卡数据门禁（2-1..2-10）。只测试数据/解释器/校验器，不把数据通过当成运行时成品。
/// 不依赖时间或外部文件；期望来自 work/pvz_research/rebuild/source-night.md。
/// </summary>
public class NightLevelR54Tests
{
    private static GameData Data => GameDataLoader.LoadEmbedded();

    private static readonly int[] WaveCounts = { 10, 20, 10, 20, 8, 10, 20, 10, 20, 20 };
    private static readonly int[] FirstCountdowns = { 1800, 1800, 1800, 1800, 200, 1800, 1800, 1800, 1800, 100 };
    private static readonly int[] StartingSuns = { 50, 50, 50, 50, 0, 50, 50, 50, 50, 50 };
    private static readonly int[] SeedSlotCounts = { 6, 6, 6, 6, 3, 6, 6, 6, 6, 10 };
    private static readonly string[] BattleTracks =
    {
        "nightmusic", "nightmusic", "nightmusic", "nightmusic", "loonboon",
        "nightmusic", "nightmusic", "nightmusic", "nightmusic", "conveyer",
    };
    private static readonly int[] PoolCounts = { 9, 10, 11, 12, 0, 13, 14, 15, 16, 0 };
    private static readonly string[] PoolLastSeeds =
    {
        "PUFF_SHROOM", "SUN_SHROOM", "FUME_SHROOM", "GRAVE_BUSTER", "",
        "HYPNO_SHROOM", "SCAREDY_SHROOM", "ICE_SHROOM", "DOOM_SHROOM", "",
    };
    private static readonly string?[] SeedRewards =
    {
        "SUN_SHROOM", "FUME_SHROOM", "GRAVE_BUSTER", null, "HYPNO_SHROOM",
        "SCAREDY_SHROOM", "ICE_SHROOM", "DOOM_SHROOM", null, "LILY_PAD",
    };
    private static readonly string[][] Allowed =
    {
        new[] { "ZOMBIE", "NEWSPAPER_ZOMBIE" },
        new[] { "ZOMBIE", "CONEHEAD_ZOMBIE", "BUCKETHEAD_ZOMBIE", "NEWSPAPER_ZOMBIE" },
        new[] { "ZOMBIE", "CONEHEAD_ZOMBIE", "SCREEN_DOOR_ZOMBIE" },
        new[] { "ZOMBIE", "CONEHEAD_ZOMBIE", "POLE_VAULTING_ZOMBIE", "SCREEN_DOOR_ZOMBIE" },
        new[] { "ZOMBIE", "CONEHEAD_ZOMBIE", "BUCKETHEAD_ZOMBIE" },
        new[] { "ZOMBIE", "CONEHEAD_ZOMBIE", "FOOTBALL_ZOMBIE" },
        new[] { "ZOMBIE", "CONEHEAD_ZOMBIE", "SCREEN_DOOR_ZOMBIE", "FOOTBALL_ZOMBIE" },
        new[] { "ZOMBIE", "CONEHEAD_ZOMBIE", "DANCING_ZOMBIE" },
        new[] { "ZOMBIE", "CONEHEAD_ZOMBIE", "SCREEN_DOOR_ZOMBIE", "DANCING_ZOMBIE" },
        new[] { "ZOMBIE", "CONEHEAD_ZOMBIE", "SCREEN_DOOR_ZOMBIE", "FOOTBALL_ZOMBIE", "DANCING_ZOMBIE" },
    };

    [Fact]
    public void EmbeddedNightLevels_AreV3NightWithUnifiedBackgroundAndDerivedSkySunOff()
    {
        var data = Data;
        for (var index = 11; index <= 20; index++)
        {
            var l = data.GetLevel(index).Definition;
            Assert.Equal(3, l.SchemaVersion);
            Assert.Equal("night", l.Terrain.Kind);
            Assert.Equal(5, l.Terrain.Rows);
            Assert.Equal(new[] { 0, 1, 2, 3, 4 }, l.Terrain.PlayableRows.ToArray());
            Assert.False(l.SkySunEnabled);

            Assert.NotNull(l.Background);
            Assert.Equal("background2.jpg", l.Background!.Texture);
            Assert.Equal(-220, l.Background.OffsetX);
            Assert.Equal(0, l.Background.OffsetY);
            Assert.Equal(0, l.Background.CameraX);
            Assert.Equal("background2.jpg", l.Presentation.Background);
            Assert.Equal(-220, l.Presentation.BackgroundOffsetX);
            Assert.Equal("gameover_1_2.png", l.Presentation.GameOverArt);

            Assert.NotNull(l.Intro);
            Assert.Equal(6000, l.Intro!.Camera.Keyframes[^1].Tick);
            Assert.Equal("easeInOut", l.Intro.Camera.Easing);
            if (index == 15)
            {
                // r67 2-5: IsNonScrollingCutscene() — the camera stays on the lawn for the
                // whole Dave intro (flat 0 keyframes) and there is no PLAYERS_HOUSE label.
                Assert.Equal(new[] { 0f, 0f }, l.Intro.Camera.Keyframes.Select(frame => frame.X).ToArray());
                Assert.Null(l.Intro.HouseLabel);
            }
            else
            {
                Assert.Equal(new[] { -220f, -220f, 380f, 380f, 0f },
                    l.Intro.Camera.Keyframes.Select(frame => frame.X).ToArray());
                Assert.Equal("PLAYERS_HOUSE", l.Intro.HouseLabel!.TextKey);
            }

            Assert.NotNull(l.Lawn);
            Assert.Empty(l.Lawn!.UnsoddedRows);
            Assert.Empty(l.Lawn.SodRows);
            Assert.Null(l.Lawn.SodRoll);
            Assert.Equal(550, l.Lawn.MowerEntryTicks);

            var plan = LevelInterpreter.Interpret(l, data);
            Assert.Equal(TerrainKind.Night, plan.Terrain);
            Assert.False(plan.SkySunEnabled);
            Assert.Equal(5, plan.PlayableRows.Count);
            Assert.Equal(5, plan.Rows);
        }
    }

    [Fact]
    public void NightLevelFlow_UsesSourceCountdownsReadyMusicAndSlots()
    {
        var data = Data;
        for (var i = 0; i < 10; i++)
        {
            var index = i + 11;
            var l = data.GetLevel(index).Definition;
            Assert.Equal(WaveCounts[i], l.Waves.Count);
            Assert.Equal(FirstCountdowns[i], l.Waves.FirstCountdown);
            Assert.Equal(FirstCountdowns[i], l.FirstCountdownReplay);
            Assert.Equal(StartingSuns[i], l.StartingSun);
            Assert.Equal(SeedSlotCounts[i], l.Presentation.SeedBankSlots);
            Assert.Equal(i != 4, l.Presentation.ShowShovel);
            Assert.Equal(BattleTracks[i], l.Music.Track);
            Assert.Equal(i == 9 ? 15.998549 : 0, l.Music.LoopOffsetSeconds, 6);

            var isWhack = i == 4;
            // r67: 2-5 (Whack) always has the Crazy Dave 401..406 intro: no Ready, non-scrolling
            // flat camera, Crazy Dave main theme, 9050 ms effective fight start. Other night
            // levels keep their base (no-Dave) data; an active Dave variant adds +2500 at runtime.
            if (isWhack)
            {
                Assert.Equal(9050, l.Intro!.DurationTicks);
                Assert.Equal("crazy_dave", l.Intro.Music!.Track);
                Assert.Equal(0, l.Intro.Music.LoopOffsetSeconds, 6);
                Assert.Equal(-1, l.Intro.Music.FadeOutStartTick);
                Assert.Equal(0, l.Intro.Music.FadeOutTicks);
            }
            else
            {
                Assert.Equal(9380, l.Intro!.DurationTicks);
                Assert.Equal("chooseyourseeds", l.Intro.Music!.Track);
                Assert.Equal(3.598844, l.Intro.Music.LoopOffsetSeconds, 6);
                Assert.Equal(7550, l.Intro.Music.FadeOutStartTick);
                Assert.Equal(150, l.Intro.Music.FadeOutTicks);
            }

            Assert.NotNull(l.ReadySetPlant);
            Assert.Equal(!isWhack, l.ReadySetPlant!.Enabled);
            if (l.ReadySetPlant.Enabled)
            {
                Assert.Equal(1830, l.ReadySetPlant.DurationTicks);
                Assert.Equal("readysetplant.ogg", l.ReadySetPlant.Cue);
                Assert.Equal(400, l.ReadySetPlant.X);
                Assert.Equal(324, l.ReadySetPlant.Y);
            }

            var plan = LevelInterpreter.Interpret(l, data);
            Assert.Equal(WaveCounts[i], plan.Waves.WaveCount);
            Assert.Equal(FirstCountdowns[i], plan.Waves.FirstCountdownTicks);
            Assert.Equal(FirstCountdowns[i], plan.Waves.FirstCountdownReplayTicks);
            Assert.Equal(isWhack ? 0 : 1000, plan.GraveRevealTicks);
        }
    }

    [Fact]
    public void NightPointBudgets_PreserveBinarySpendFlagsForcedAndMissingAcross140Waves()
    {
        var data = Data;
        var spend = new[]
        {
            new[] { 1, 1, 1, 2, 2, 0, 3, 3, 3, 3 },
            new[] { 1, 1, 1, 2, 2, 2, 3, 3, 3, 5, 4, 4, 5, 5, 5, 6, 6, 6, 7, 1 },
            new[] { 1, 1, 1, 2, 2, 0, 3, 3, 3, 0 },
            new[] { 1, 1, 1, 2, 2, 2, 3, 3, 3, 5, 4, 4, 5, 5, 5, 6, 6, 6, 7, 1 },
            Array.Empty<int>(),
            new[] { 1, 1, 1, 2, 2, 0, 3, 3, 3, 0 },
            new[] { 1, 1, 1, 2, 2, 2, 3, 3, 3, 5, 4, 4, 5, 5, 5, 6, 6, 6, 7, 0 },
            new[] { 1, 1, 1, 2, 2, 0, 3, 3, 3, 0 },
            new[] { 1, 1, 1, 2, 2, 2, 3, 3, 3, 5, 4, 4, 5, 5, 5, 6, 6, 6, 7, 0 },
            new[] { 3, 3, 3, 6, 6, 6, 9, 9, 9, 15, 12, 12, 15, 15, 15, 18, 18, 18, 21, 9 },
        };
        var flagWaves = new[]
        {
            new[] { 9 }, new[] { 9, 19 }, new[] { 9 }, new[] { 9, 19 }, Array.Empty<int>(),
            new[] { 9 }, new[] { 9, 19 }, new[] { 9 }, new[] { 9, 19 }, new[] { 9, 19 },
        };
        var multipliers = new[] { 1.0, 1.0, 1.0, 1.0, 0.0, 1.0, 1.0, 1.0, 1.0, 3.0 };
        var finalMissing = new[]
        {
            Array.Empty<string>(),
            new[] { "CONEHEAD_ZOMBIE", "BUCKETHEAD_ZOMBIE", "NEWSPAPER_ZOMBIE" },
            new[] { "CONEHEAD_ZOMBIE" },
            new[] { "CONEHEAD_ZOMBIE", "POLE_VAULTING_ZOMBIE", "SCREEN_DOOR_ZOMBIE" },
            Array.Empty<string>(),
            new[] { "CONEHEAD_ZOMBIE" },
            new[] { "CONEHEAD_ZOMBIE", "SCREEN_DOOR_ZOMBIE", "FOOTBALL_ZOMBIE" },
            new[] { "CONEHEAD_ZOMBIE" },
            new[] { "CONEHEAD_ZOMBIE", "SCREEN_DOOR_ZOMBIE", "DANCING_ZOMBIE" },
            new[] { "CONEHEAD_ZOMBIE", "SCREEN_DOOR_ZOMBIE", "FOOTBALL_ZOMBIE", "DANCING_ZOMBIE" },
        };
        var introduced = new[] { "NEWSPAPER_ZOMBIE", null, "SCREEN_DOOR_ZOMBIE", null, null, "FOOTBALL_ZOMBIE", null, "DANCING_ZOMBIE", null, null };
        var totalWaves = 0;

        for (var i = 0; i < 10; i++)
        {
            var l = data.GetLevel(i + 11).Definition;
            Assert.Equal(Allowed[i], l.AllowedZombies.ToArray());
            var points = l.Waves.Points!;
            Assert.NotNull(points);
            if (i == 4)
            {
                // Whack-a-Zombie: no normal point template may survive here.
                Assert.Empty(points.Budgets);
                Assert.Empty(points.FlagWaves);
                Assert.Equal(0, points.FlagWaveEvery);
                continue;
            }

            Assert.Equal(multipliers[i], points.PointMultiplier);
            Assert.Equal(flagWaves[i], points.FlagWaves.ToArray());
            Assert.Equal(spend[i].Length, points.Budgets.Count);
            Assert.Equal(WaveCounts[i], points.Budgets.Count);
            Assert.Equal(spend[i], points.Budgets.Select(b => b.SpendBudget).ToArray());
            totalWaves += points.Budgets.Count;
            for (var w = 0; w < points.Budgets.Count; w++)
            {
                Assert.Equal(w, points.Budgets[w].Index);
                Assert.Equal(flagWaves[i].Contains(w), points.Budgets[w].IsFlag);
            }

            var last = points.Budgets[^1];
            var finalForced = WaveCounts[i] == 10
                ? new[] { "ZOMBIE", "ZOMBIE", "ZOMBIE", "ZOMBIE", "FLAG_ZOMBIE" }.Concat(introduced[i] is { } intro10 ? new[] { intro10 } : Array.Empty<string>()).ToArray()
                : new[] { "ZOMBIE", "ZOMBIE", "ZOMBIE", "ZOMBIE", "ZOMBIE", "ZOMBIE", "ZOMBIE", "FLAG_ZOMBIE" };
            Assert.Equal(finalForced, last.ForcedZombies.ToArray());
            Assert.Equal(finalMissing[i], last.MissingZombies.ToArray());
            Assert.Equal(introduced[i], last.IntroZombie);

            // The new zombie is also forced into the mid wave of 10-wave levels only.
            if (WaveCounts[i] == 10)
            {
                var mid = points.Budgets[5];
                Assert.Equal(introduced[i] is { } introMid ? new[] { introMid } : Array.Empty<string>(), mid.ForcedZombies.ToArray());
                Assert.Equal(0, mid.SpendBudget);
            }
        }

        Assert.Equal(140, totalWaves);
        var whackPlan = LevelInterpreter.Interpret(data.GetLevel(15), data);
        Assert.Equal(8, whackPlan.Waves.WaveCount);
        Assert.Equal(200, whackPlan.Waves.FirstCountdownTicks);
        Assert.Empty(whackPlan.Waves.Points!.Budgets);
    }

    [Fact]
    public void NightGraves_MatchBinaryColumnsIncludingTwoEightSevenGraveGroup()
    {
        var data = Data;
        var expected = new Dictionary<int, (int Column, int Count)[]>
        {
            [11] = new[] { (6, 1), (7, 1), (8, 2) },
            [12] = new[] { (6, 1), (7, 1), (8, 2) },
            [13] = new[] { (6, 1), (7, 1), (8, 2) },
            [14] = new[] { (5, 1), (6, 1), (7, 2), (8, 3) },
            [16] = new[] { (5, 1), (6, 1), (7, 2), (8, 3) },
            [17] = new[] { (4, 1), (5, 2), (6, 2), (7, 3), (8, 3) },
            [18] = new[] { (5, 1), (6, 1), (7, 2), (8, 3) },
            [19] = new[] { (4, 1), (5, 2), (6, 2), (7, 3), (8, 3) },
            [20] = new[] { (3, 1), (4, 2), (5, 2), (6, 2), (7, 3), (8, 3) },
        };

        foreach (var (index, columns) in expected)
        {
            var l = data.GetLevel(index).Definition;
            Assert.NotNull(l.Graves);
            Assert.Equal(columns, l.Graves!.Columns.Select(c => (c.Column, c.Count)).ToArray());
            Assert.All(l.Graves.Columns, c => Assert.Equal(50, c.CounterRandomRange));
            Assert.Equal(1000, l.Graves.RevealTicks);
            var plan = LevelInterpreter.Interpret(l, data);
            Assert.Equal(columns, plan.Graves.Select(g => (g.Column, g.Count)).ToArray());
            Assert.Equal(1000, plan.GraveRevealTicks);
        }

        // 1.0.0.1051 local binary: 2-8 is the 7-grave branch, not the GOTY/PvZ-Portable 11-grave group.
        Assert.Equal(7, data.GetLevel(18).Definition.Graves!.Columns.Sum(c => c.Count));
        Assert.Equal(13, data.GetLevel(20).Definition.Graves!.Columns.Sum(c => c.Count));

        // 2-5 uses the Whack mode block (9 initial + refill rule), never the ordinary grave table.
        var whack = data.GetLevel(15).Definition;
        Assert.Null(whack.Graves);
        var whackPlan = LevelInterpreter.Interpret(whack, data);
        Assert.Empty(whackPlan.Graves);
        Assert.Equal(0, whackPlan.GraveRevealTicks);
    }

    [Fact]
    public void NightChooserBanksAndRewards_MatchOriginalUnlockProgressionAndNote2()
    {
        var data = Data;
        for (var i = 0; i < 10; i++)
        {
            var l = data.GetLevel(i + 11).Definition;
            var plan = LevelInterpreter.Interpret(l, data);
            if (i == 4)
            {
                Assert.Equal("locked", l.SeedBank.Mode);
                Assert.Equal(3, l.SeedBank.Capacity);
                Assert.Equal(new[] { "POTATO_MINE", "GRAVE_BUSTER", "CHERRY_BOMB" }, l.SeedBank.Seeds.ToArray());
                Assert.Null(l.SeedBank.Chooser);
                Assert.Equal(CardSelectionMode.Locked, plan.CardSelection);
                Assert.Equal(l.SeedBank.Seeds.ToArray(), plan.Cards.Select(c => c.SeedId).ToArray());
                continue;
            }
            if (i == 9)
            {
                Assert.Equal("conveyor", l.SeedBank.Mode);
                Assert.Equal(10, l.SeedBank.Capacity);
                Assert.Null(l.SeedBank.Chooser);
                Assert.Empty(l.SeedBank.Seeds);
                Assert.Equal(CardSelectionMode.Conveyor, plan.CardSelection);
                Assert.Empty(plan.Cards);
                continue;
            }

            Assert.Equal("chooser", l.SeedBank.Mode);
            Assert.Equal(10, l.SeedBank.Capacity);
            Assert.Equal(6, l.SeedBank.Chooser!.Required);
            Assert.Equal(PoolCounts[i], l.SeedBank.Chooser.Pool.Count);
            Assert.Equal(PoolLastSeeds[i], l.SeedBank.Chooser.Pool[^1]);
            Assert.All(l.SeedBank.Chooser.Pool, seed => Assert.Contains(data.Plants, p => p.Id == seed));
            Assert.Equal(CardSelectionMode.Chooser, plan.CardSelection);
            Assert.Equal(6, plan.ChooserRequired);
            Assert.Equal(PoolCounts[i], plan.ChooserPoolSeedIndices.Count);
            Assert.Empty(plan.Cards);
            Assert.Null(l.Chooser);
        }

        for (var i = 0; i < 10; i++)
        {
            var l = data.GetLevel(i + 11).Definition;
            if (i == 8)
            {
                // 2-9's parallel-made note2 reward must be preserved byte-for-byte in meaning.
                Assert.NotNull(l.Reward);
                Assert.Equal("note", l.Reward!.EffectiveKind);
                Assert.Equal("note2", l.Reward.NoteId);
                Assert.Equal("ZombieNote2.png", l.Reward.NoteTextTexture);
                Assert.Equal("ZombieNoteSmall.png", l.Reward.DropTexture);
                Assert.Empty(l.Reward.Seeds);
                Assert.Equal(string.Empty, l.Reward.EffectiveAwardMusic);
                Assert.Equal("FOUND_NOTE", l.Reward.EffectiveAwardTitleKey);
                Assert.Equal("background2.jpg", l.Reward.NoteBackgroundTexture);
                Assert.Equal(133f, l.Reward.NoteTextX);
                Assert.Equal(127f, l.Reward.NoteTextY);
                continue;
            }
            if (i == 3)
            {
                // r86: 2-4 is the original COIN_ALMANAC level award (Zombie.cpp:7211-7213):
                // AwardScreen FOUND_SUBURBAN_ALMANAC / SUBURBAN_ALMANAC / ..DESCRIPTION with
                // Almanac.png@y160 and VIEW_ALMANAC_BUTTON -> openAlmanac.
                Assert.NotNull(l.Reward);
                Assert.Equal("almanac", l.Reward!.EffectiveKind);
                Assert.Equal("Almanac.png", l.Reward.EffectiveDropTexture);
                Assert.True(l.Reward.HasDrop);
                Assert.Equal(0f, l.Reward.EffectiveDropOffsetX);
                Assert.Equal(0f, l.Reward.EffectiveDropOffsetY);
                Assert.Equal(1f, l.Reward.EffectiveDropScale);
                Assert.Equal(40f, l.Reward.EffectiveDropPickupOffsetX);
                Assert.Equal(-20f, l.Reward.EffectiveDropPickupOffsetY);
                Assert.Equal(40f, l.Reward.EffectiveDropCollectCenterX);
                Assert.Equal(40f, l.Reward.EffectiveDropCollectCenterY);
                Assert.Equal("FOUND_SUBURBAN_ALMANAC", l.Reward.EffectiveAwardTitleKey);
                Assert.Equal("SUBURBAN_ALMANAC", l.Reward.EffectiveAwardNameKey);
                Assert.Equal("SUBURBAN_ALMANAC_DESCRIPTION", l.Reward.EffectiveAwardDescriptionKey);
                Assert.Equal("Almanac.png", l.Reward.EffectiveAwardArt);
                Assert.Equal(160f, l.Reward.EffectiveAwardArtY);
                Assert.Equal("VIEW_ALMANAC_BUTTON", l.Reward.EffectiveAwardButtonLabelKey);
                Assert.Equal("openAlmanac", l.Reward.EffectiveAwardAction);
                Assert.Empty(l.Reward.GetUnlockIds());
                Assert.Empty(l.Reward.Seeds);
                continue;
            }
            if (SeedRewards[i] is not { } seed)
            {
                Assert.Null(l.Reward);
                continue;
            }

            Assert.NotNull(l.Reward);
            Assert.Equal("seed", l.Reward!.EffectiveKind);
            Assert.Equal(seed, l.Reward.EffectiveSeedId);
            Assert.Equal(new[] { seed }, l.Reward.Seeds.ToArray());
            Assert.Equal(new[] { seed }, l.Reward.GetUnlockIds().ToArray());
            Assert.Equal(0, l.Reward.Money);
        }
    }

    [Fact]
    public void WhackAZombieLevel_IsGenericDataSetWithFixedThreeCardsAndAllModeSwitches()
    {
        var data = Data;
        var l = data.GetLevel(15).Definition;
        Assert.True(l.IsMinigame);
        Assert.Equal("whack_a_zombie", l.MinigameMode);
        Assert.Contains("whack_a_zombie", LevelVocab.MinigameModes);
        Assert.Equal(0, l.StartingSun);
        Assert.Equal(new[] { "ZOMBIE", "CONEHEAD_ZOMBIE", "BUCKETHEAD_ZOMBIE" }, l.AllowedZombies.ToArray());
        Assert.Equal(new[] { "ZOMBIE", "CONEHEAD_ZOMBIE", "BUCKETHEAD_ZOMBIE" }, l.WhackAZombie!.AllowedZombies.ToArray());
        Assert.True(l.WhackAZombie.Enabled);

        var plan = LevelInterpreter.Interpret(l, data);
        Assert.Equal("whack_a_zombie", plan.MinigameMode);
        Assert.True(plan.IsMinigame);
        var w = Assert.IsType<WhackAZombiePlan>(plan.WhackAZombie);
        Assert.True(w.Enabled);
        Assert.Equal(9, w.InitialGraves);
        Assert.Equal(5, w.MinimumGraves);
        Assert.Equal(100, w.GraveRefillCountdown);
        Assert.Equal(3, w.GraveColumnMin);
        Assert.Equal(8, w.GraveColumnMax);
        Assert.Equal(0, w.GraveRowMin);
        Assert.Equal(4, w.GraveRowMax);
        Assert.Equal(1, w.OccupiedCellWeight);
        Assert.Equal(100000, w.EmptyCellWeight);
        Assert.Equal(8, w.WaveCount);
        Assert.Equal(200, w.FirstWaveCountdown);
        Assert.Equal(2000, w.WaveIntervalTicks);
        Assert.Equal(new[] { "ZOMBIE", "CONEHEAD_ZOMBIE", "BUCKETHEAD_ZOMBIE" }.Select(id => data.GetZombie(id).TypeIndex).ToArray(), w.AllowedZombieTypeIndices.ToArray());
        Assert.Equal(45f, w.Hammer.Radius);
        Assert.Equal(-20f, w.Hammer.CenterYOffset);
        Assert.Equal(900, w.Hammer.HelmetDamage);
        Assert.Equal(20, w.FinalWaveCount);
        Assert.Equal(2.0, w.FinalWaveMaxSpeed);
        Assert.Equal(new[] { 0, 30, 10, 10, 15, 18 }, w.DoubleChance.ToArray());
        Assert.Equal(new[] { 0, 0, 0, 0, 10, 13 }, w.TripleChance.ToArray());
        Assert.Equal(new[] { 0, 0, 0, 10, 15, 15 }, w.PailChance.ToArray());
        Assert.Equal(new[] { 0, 0, 30, 30, 30, 30 }, w.ConeChance.ToArray());
        Assert.Equal(new[] { 100, 30 }, w.SpawnCounterStart.ToArray());
        Assert.Equal(new[] { 200, 60 }, w.SpawnCounterEnd.ToArray());
        Assert.Equal(new[] { 1.0, 3.0 }, w.MaxSpeedCurve.ToArray());
        Assert.Empty(plan.Graves);
        Assert.Empty(plan.Waves.Points!.Budgets);
        Assert.Equal(8, plan.Waves.WaveCount);
        Assert.Equal(200, plan.Waves.FirstCountdownTicks);
        Assert.Equal(new[] { "POTATO_MINE", "GRAVE_BUSTER", "CHERRY_BOMB" }
            .Select(id => data.GetPlant(id).SeedIndex).ToArray(), plan.Cards.Select(c => c.SeedIndex).ToArray());
    }

    [Fact]
    public void ConveyorTwoTen_UsesWeightedPoolGraveCoverageConditionAndConveyorMusic()
    {
        var data = Data;
        var l = data.GetLevel(20).Definition;
        Assert.Equal("weighted_pool", l.ConveyorMode);
        Assert.Contains("weighted_pool", LevelVocab.ConveyorModes);
        Assert.Equal("conveyor", l.SeedBank.Mode);
        Assert.Equal(10, l.SeedBank.Capacity);
        Assert.Null(l.SeedBank.Chooser);
        var c = Assert.IsType<LevelConveyorDefinition>(l.Conveyor);
        Assert.True(c.Enabled);
        Assert.True(c.Free);
        Assert.Equal(10, c.SlotCapacity);
        Assert.Empty(c.InitialCards);
        Assert.Equal(200, c.StartCountdownTicks);
        Assert.Equal(1.0, c.SpeedMultiplier);
        Assert.Equal(new[] { 4, 6, 8, 10 }, c.SpawnIntervalTicks.ByOnBeltCount.Select(r => r.Max).ToArray());
        Assert.Equal(new[] { 400, 425, 500, 1000 }, c.SpawnIntervalTicks.ByOnBeltCount.Select(r => r.Ticks).ToArray());
        Assert.Equal(new[] { "GRAVE_BUSTER", "ICE_SHROOM", "DOOM_SHROOM", "HYPNO_SHROOM", "SCAREDY_SHROOM", "FUME_SHROOM", "PUFF_SHROOM" },
            c.Pool.Select(e => e.CardId).ToArray());
        Assert.Equal(new[] { 20, 15, 15, 10, 15, 15, 10 }, c.Pool.Select(e => e.Weight).ToArray());
        Assert.Equal(new[] { true, false, false, false, false, false, false }, c.Pool.Select(e => e.RequiresUncoveredGraves).ToArray());
        Assert.Equal(3, c.CrowdWeightRule!.MinCountFor5);
        Assert.Equal(4, c.CrowdWeightRule.MinCountFor1);
        Assert.True(c.LastCardHalfWeight);
        Assert.Equal(515, c.EntryOffsetX);
        Assert.Equal(51, c.SpacingPx);
        Assert.Equal(4, c.SlideTicksPerPixel);

        Assert.Equal(new[] { "ZOMBIE", "CONEHEAD_ZOMBIE", "SCREEN_DOOR_ZOMBIE", "FOOTBALL_ZOMBIE", "DANCING_ZOMBIE" }, l.AllowedZombies.ToArray());
        Assert.False(l.IsMinigame);
        Assert.Equal(string.Empty, l.MinigameMode);
        Assert.Null(l.WhackAZombie);
        Assert.Equal("conveyer", l.Music.Track);
        Assert.Equal(15.998549, l.Music.LoopOffsetSeconds, 6);
        Assert.Equal(100, l.Waves.FirstCountdown);
        Assert.Equal(100, l.FirstCountdownReplay);
        Assert.Equal(20, l.Waves.Count);
        Assert.Equal(3.0, l.Waves.Points!.PointMultiplier);
        Assert.Equal(new[] { 9, 19 }, l.Waves.Points.FlagWaves.ToArray());
        Assert.Equal(3, l.Waves.Points.Budgets[0].SpendBudget);
        Assert.Equal(15, l.Waves.Points.Budgets[9].SpendBudget);
        Assert.Equal(9, l.Waves.Points.Budgets[19].SpendBudget);

        var plan = LevelInterpreter.Interpret(l, data);
        Assert.Equal("weighted_pool", plan.ConveyorMode);
        Assert.Equal(CardSelectionMode.Conveyor, plan.CardSelection);
        Assert.Empty(plan.Cards);
        Assert.Equal(0, plan.ChooserRequired);
        Assert.Empty(plan.ChooserPoolSeedIndices);
        Assert.Equal(100, plan.Waves.FirstCountdownTicks);
        Assert.Equal(100, plan.Waves.FirstCountdownReplayTicks);
    }

    [Fact]
    public void NightLevels_ValidateWithNoStructureProblems()
    {
        var data = Data;
        foreach (var level in data.Levels.Where(level => level.Index is >= 11 and <= 20))
        {
            var problems = new List<LevelProblem>();
            LevelValidator.ValidateStructure(level.Definition, $"embedded:{level.Id}", problems);
            Assert.Empty(problems);
        }
    }

    [Fact]
    public void SkySunEnabled_IsDerivedFromTerrainAndCanBeOverriddenByData()
    {
        var data = Data;
        var night = data.GetLevel(11).Definition;
        night.SkySunEnabled = null;
        Assert.False(LevelInterpreter.Interpret(night, data).SkySunEnabled);
        night.SkySunEnabled = true;
        Assert.True(LevelInterpreter.Interpret(night, data).SkySunEnabled);
        night.SkySunEnabled = false;
        Assert.False(LevelInterpreter.Interpret(night, data).SkySunEnabled);

        var day = data.GetLevel(1).Definition;
        day.SkySunEnabled = null;
        Assert.True(LevelInterpreter.Interpret(day, data).SkySunEnabled);
        day.SkySunEnabled = false;
        Assert.False(LevelInterpreter.Interpret(day, data).SkySunEnabled);
    }

    [Fact]
    public void Validator_RejectsMalformedNightRevealAndWhackFields()
    {
        // revealTicks out of range
        var def = Data.GetLevel(18).Definition;
        def.Graves!.RevealTicks = 2001;
        AssertProblem(def, "$.graves.revealTicks");

        // probability arrays must have 6 phase entries and stay within 0..100
        def = Data.GetLevel(15).Definition;
        def.WhackAZombie!.DoubleChance = new List<int> { 0, 30, 10, 10, 15 };
        AssertProblem(def, "$.whackAZombie.doubleChance");
        def = Data.GetLevel(15).Definition;
        def.WhackAZombie!.ConeChance[0] = 101;
        AssertProblem(def, "$.whackAZombie.coneChance[0]");

        // missing/disabled block for the mode, and block on a non-Whack level
        def = Data.GetLevel(15).Definition;
        def.WhackAZombie = null;
        AssertProblem(def, "$.whackAZombie");
        def = Data.GetLevel(15).Definition;
        def.WhackAZombie!.Enabled = false;
        AssertProblem(def, "$.whackAZombie.enabled");
        def = Data.GetLevel(14).Definition;
        def.WhackAZombie = Data.GetLevel(15).Definition.WhackAZombie;
        AssertProblem(def, "$.whackAZombie");

        // carrier waves can never smuggle normal point budgets / mismatched counts
        def = Data.GetLevel(15).Definition;
        def.Waves.Points!.Budgets.Add(new LevelWaveBudgetDefinition
        {
            Index = 0, BasePoints = 1, PlainNormals = 0, PointsAfterFlag = 1,
            PointMultiplier = 1, PointsAfterMultiplier = 1, PointsAfterMissing = 1, SpendBudget = 1,
        });
        AssertProblem(def, "$.waves.points.budgets");
        def = Data.GetLevel(15).Definition;
        def.Waves.FirstCountdown = 1800;
        AssertProblem(def, "$.whackAZombie.firstWaveCountdown");

        // requiresUncoveredGraves only makes sense when the level actually has an ordinary grave table
        def = Data.GetLevel(20).Definition;
        def.Graves = null;
        AssertProblem(def, "$.conveyor.pool[0].requiresUncoveredGraves");
        def = Data.GetLevel(10).Definition;
        def.Conveyor!.Pool[0].RequiresUncoveredGraves = true;
        AssertProblem(def, "$.conveyor.pool[0].requiresUncoveredGraves");

        // whack allowed zombie ids are checked against the zombie catalog in reference validation
        var data = Data;
        def = data.GetLevel(15).Definition;
        def.WhackAZombie!.AllowedZombies.Add("NO_SUCH_ZOMBIE_R54");
        var refProblems = new List<LevelProblem>();
        LevelValidator.ValidateReferences(def, "test",
            data.Plants.ToDictionary(p => p.Id),
            data.Zombies.ToDictionary(z => z.Id),
            data.Levels.Select(e => e.Id).ToHashSet(), refProblems);
        Assert.Contains(refProblems, p => p.Path == "$.whackAZombie.allowedZombies[3]" && p.Message.Contains("NO_SUCH_ZOMBIE_R54"));
    }

    private static void AssertProblem(LevelDefinition definition, string path)
    {
        var problems = new List<LevelProblem>();
        LevelValidator.ValidateStructure(definition, "test", problems);
        Assert.Contains(problems, p => p.Path == path);
    }
}
