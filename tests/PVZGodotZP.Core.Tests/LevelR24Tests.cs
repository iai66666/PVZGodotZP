using PVZGodotZP.Core;
using PVZGodotZP.Data;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>
/// r24: 1-3/1-4 v3 migration data + generic lawn timeline/reveal + multi-type street preview.
/// These are data/interpretation contracts only; final play acceptance is the user's.
/// </summary>
public class LevelR24Tests
{
    private const uint DefaultSeed = 20261213u;
    private static GameData Data => GameDataLoader.LoadEmbedded();

    [Fact]
    public void Embedded13And14_AreV3WithSourceDerivedWavesCardsAndNextLevel()
    {
        var data = Data;
        var normal = data.GetZombie("ZOMBIE");
        var cone = data.GetZombie("CONEHEAD_ZOMBIE");
        var flag = data.GetZombie("FLAG_ZOMBIE");
        // Source gZombieDefs: ZOMBIE value1/weight4000/FAW1, CONEHEAD value2/weight4000/FAW1.
        Assert.Equal((1, 4000, 1), (normal.Value, normal.PickWeight, normal.FirstAllowedWave));
        Assert.Equal((2, 4000, 1), (cone.Value, cone.PickWeight, cone.FirstAllowedWave));

        var level3 = data.GetLevel(3).Definition;
        var plan3 = LevelInterpreter.Interpret(data.GetLevel(3), data);
        Assert.Equal((3, "1-3", 3), (level3.Index, level3.Id, level3.SchemaVersion));
        Assert.Equal(new[] { 1, 2, 3 }, plan3.PlayableRows);
        Assert.Equal(50, level3.StartingSun);
        Assert.Equal(new[] { "PEASHOOTER", "SUNFLOWER", "CHERRY_BOMB" },
            level3.SeedBank.Seeds);
        Assert.Equal(new[] { "PEASHOOTER", "SUNFLOWER", "CHERRY_BOMB" },
            plan3.Cards.Select(card => card.SeedId));
        Assert.Equal(new[] { "ZOMBIE", "CONEHEAD_ZOMBIE" }, level3.AllowedZombies);
        Assert.Equal(new[] { normal.TypeIndex, cone.TypeIndex },
            plan3.Waves.Points!.AllowedZombieTypeIndices);
        Assert.Equal(8, plan3.Waves.WaveCount);
        Assert.Equal(1800, plan3.Waves.FirstCountdownTicks);
        Assert.Equal(1800, plan3.Waves.FirstCountdownReplayTicks);
        var budgets3 = plan3.Waves.Points!.Budgets;
        Assert.Equal(new[] { 1, 1, 1, 2, 2, 2, 3, 3 }, budgets3.Select(budget => budget.BasePoints));
        Assert.Equal(new[] { 1, 1, 1, 2, 0, 2, 3, 1 }, budgets3.Select(budget => budget.SpendBudget));
        Assert.Equal(new[] { false, false, false, false, false, false, false, true },
            budgets3.Select(budget => budget.IsFlag));
        Assert.Equal(new[] { cone.TypeIndex }, budgets3[4].ForcedZombieTypeIndices);
        Assert.Equal(new[] { normal.TypeIndex, normal.TypeIndex, normal.TypeIndex, flag.TypeIndex, cone.TypeIndex },
            budgets3[7].ForcedZombieTypeIndices);
        Assert.Equal(3, budgets3[7].PlainNormals);
        Assert.All(budgets3, budget => Assert.Empty(budget.MissingZombieTypeIndices));
        for (var i = 0; i < budgets3.Count; i++)
        {
            if (i != 4 && i != 7)
                Assert.Empty(budgets3[i].ForcedZombieTypeIndices);
        }
        Assert.Equal("seed", level3.Reward!.EffectiveKind);
        Assert.Equal("WALL_NUT", level3.Reward.EffectiveSeedId);
        Assert.Equal(new[] { "WALL_NUT" }, level3.Reward.GetUnlockIds());
        Assert.Equal("1-4", level3.NextLevel);
        Assert.Equal(3, level3.Presentation.SeedBankSlots);

        var level4 = data.GetLevel(4).Definition;
        var plan4 = LevelInterpreter.Interpret(data.GetLevel(4), data);
        Assert.Equal((4, "1-4", 3), (level4.Index, level4.Id, level4.SchemaVersion));
        Assert.Equal(new[] { 0, 1, 2, 3, 4 }, plan4.PlayableRows);
        Assert.Equal(50, level4.StartingSun);
        Assert.Equal(new[] { "PEASHOOTER", "SUNFLOWER", "CHERRY_BOMB", "WALL_NUT" },
            level4.SeedBank.Seeds);
        Assert.Equal(new[] { "PEASHOOTER", "SUNFLOWER", "CHERRY_BOMB", "WALL_NUT" },
            plan4.Cards.Select(card => card.SeedId));
        Assert.Equal(new[] { "ZOMBIE", "CONEHEAD_ZOMBIE" }, level4.AllowedZombies);
        Assert.Equal(new[] { normal.TypeIndex, cone.TypeIndex },
            plan4.Waves.Points!.AllowedZombieTypeIndices);
        Assert.Equal(10, plan4.Waves.WaveCount);
        Assert.Equal(1800, plan4.Waves.FirstCountdownTicks);
        Assert.Equal(1800, plan4.Waves.FirstCountdownReplayTicks);
        var budgets4 = plan4.Waves.Points!.Budgets;
        Assert.Equal(new[] { 1, 1, 1, 2, 2, 2, 3, 3, 3, 4 }, budgets4.Select(budget => budget.BasePoints));
        Assert.Equal(new[] { 1, 1, 1, 2, 2, 2, 3, 3, 3, 3 }, budgets4.Select(budget => budget.SpendBudget));
        Assert.Equal(Enumerable.Range(0, 10).Select(index => index == 9),
            budgets4.Select(budget => budget.IsFlag));
        Assert.Equal(new[] { normal.TypeIndex, normal.TypeIndex, normal.TypeIndex, normal.TypeIndex, flag.TypeIndex },
            budgets4[9].ForcedZombieTypeIndices);
        Assert.Equal(new[] { cone.TypeIndex }, budgets4[9].MissingZombieTypeIndices);
        Assert.Equal(4, budgets4[9].PlainNormals);
        for (var i = 0; i < budgets4.Count; i++)
        {
            if (i != 9)
            {
                Assert.Empty(budgets4[i].ForcedZombieTypeIndices);
                Assert.Empty(budgets4[i].MissingZombieTypeIndices);
            }
        }
        Assert.Equal("shovel", level4.Reward!.EffectiveKind);
        Assert.Empty(level4.Reward.Seeds);
        Assert.Equal(new[] { "SHOVEL" }, level4.Reward.GetUnlockIds());
        Assert.Equal("award_pickup_arrow", level4.Reward.EffectiveDropPickupEffect);
        Assert.Equal(38f, level4.Reward.EffectiveDropOffsetX);
        Assert.Equal(42.5f, level4.Reward.EffectiveDropOffsetY);
        Assert.Equal(40f, level4.Reward.EffectiveDropPickupOffsetX);
        Assert.Equal(-20f, level4.Reward.EffectiveDropPickupOffsetY);
        Assert.Equal("1-5", level4.NextLevel);
        Assert.Equal(4, level4.Presentation.SeedBankSlots);
    }

    [Fact]
    public void Embedded13And14_FirstTimeIntroReadyLawnAndBackgroundFollowSourceTimeline()
    {
        var data = Data;
        var level3 = data.GetLevel(3).Definition;
        var level4 = data.GetLevel(4).Definition;
        foreach (var definition in new[] { level3, level4 })
        {
            Assert.Equal("background1unsodded.jpg", definition.Background!.Texture);
            Assert.Equal(-220, definition.Background.OffsetX);
            Assert.Equal(0, definition.Background.OffsetY);
            Assert.Equal(0, definition.Background.CameraX);
            Assert.Equal("background1unsodded.jpg", definition.Presentation.Background);
            Assert.Equal(-220, definition.Presentation.BackgroundOffsetX);
            Assert.Equal(string.Empty, definition.Presentation.VictoryArt);
            Assert.Equal(string.Empty, definition.Presentation.GameOverArt);
            Assert.Equal(new[] { 0, 1500, 3500, 4500, 6000 },
                definition.Intro!.Camera.Keyframes.Select(frame => frame.Tick));
            Assert.Equal(new[] { -220f, -220f, 380f, 380f, 0f },
                definition.Intro.Camera.Keyframes.Select(frame => frame.X));
            Assert.NotNull(definition.Intro.HouseLabel);
            Assert.Equal("chooseyourseeds", definition.Intro.Music!.Track);
            Assert.True(definition.ReadySetPlant is { Enabled: true, DurationTicks: 1830, Cue: "readysetplant.ogg" });
            Assert.Equal(new[] { "Z_01", "Z_02" }, definition.Intro.StreetZombies!.Types);
            Assert.DoesNotContain("anim_cone", definition.Intro.StreetZombies.HideTracks);
            Assert.Contains("anim_tongue", definition.Intro.StreetZombies.HideTracks);
            Assert.Equal(550, definition.Lawn!.MowerEntryTicks);
            Assert.Equal(new[] { 0, 4 }, definition.Lawn.UnsoddedRows);
            Assert.Equal(new[] { 1, 2, 3 }, definition.Lawn.SodRows.Select(row => row.Row));
            // 1-3 uses static sod1row + sod3row; 1-4 alone uses static sod3row for all three rows.
            Assert.Equal(
                definition.Id == "1-3"
                    ? new[] { "sod3row_masked.png", "sod1row_masked.png", "sod3row_masked.png" }
                    : new[] { "sod3row_masked.png", "sod3row_masked.png", "sod3row_masked.png" },
                definition.Lawn.SodRows.Select(row => row.Texture));
        }

        // 1-3: mSodTime=0 -> no SodRoll reanimation, no sod particles, no digger Foley;
        // sodPosition is already 1000 (static full sod1row+sod3row), ReadyStart 6550, Battle 8380.
        Assert.Equal(8380, level3.Intro!.DurationTicks);
        Assert.Equal(6550, level3.Intro.Music!.FadeOutStartTick);
        Assert.Equal(150, level3.Intro.Music.FadeOutTicks);
        Assert.Null(level3.Lawn!.SodRoll);
        Assert.Empty(level3.Lawn.ExtraSodRolls);
        Assert.Empty(level3.Lawn.Particles);
        Assert.Empty(level3.Lawn.Reveals);
        Assert.All(level3.Lawn.SodRows, row => Assert.False(row.Static));
        Assert.All(level3.Lawn.SodRows, row =>
            Assert.Equal((row.Row == 2 ? 19 : 15, row.Row == 2 ? 265 : 149, row.Row == 2 ? 127 : 355),
                (row.X, row.Y, row.Height)));
        Assert.All(level3.Lawn.SodRows, row => Assert.Equal(771, row.Width));
        Assert.All(level3.Lawn.SodRows, row => Assert.Equal(row.Row == 2 ? "sod1row_masked.png" : "sod3row_masked.png", row.Texture));

        // 1-4: local 1.0.0.1051 constants: 2 rolls (-3,-198)/(-3,203), 2 particles (32,150)/(32,551),
        // digger foley 6000..8000, static sod3row + background1 reveal source (232,0,773,600) at dest (12,0).
        Assert.Equal(10380, level4.Intro!.DurationTicks);
        Assert.Equal(8550, level4.Intro.Music!.FadeOutStartTick);
        Assert.Equal(150, level4.Intro.Music.FadeOutTicks);
        var lawn4 = level4.Lawn!;
        Assert.Equal(new[] { true, true, true }, lawn4.SodRows.Select(row => row.Static));
        Assert.Equal(new[] { 1, 2, 3 }, lawn4.SodRows.Select(row => row.Row));
        Assert.All(lawn4.SodRows, row =>
            Assert.Equal(("sod3row_masked.png", 15, 149, 771, 355), (row.Texture, row.X, row.Y, row.Width, row.Height)));
        Assert.Equal((6000, 8000, "SodRoll", -3, -198, "top", 0, "digger_zombie.ogg"),
            (lawn4.SodRoll!.StartTick, lawn4.SodRoll.EndTick, lawn4.SodRoll.Reanim, lawn4.SodRoll.X,
                lawn4.SodRoll.Y, lawn4.SodRoll.Layer, lawn4.SodRoll.Order, lawn4.SodRoll.Foley));
        var extra4 = Assert.Single(lawn4.ExtraSodRolls);
        Assert.Equal((6000, 8000, "SodRoll", -3, 203, "top", 0),
            (extra4.StartTick, extra4.EndTick, extra4.Reanim, extra4.X, extra4.Y, extra4.Layer, extra4.Order));
        Assert.Equal(new[] { (32, 150), (32, 551) },
            lawn4.Particles.Select(particle => (particle.X, particle.Y)));
        Assert.All(lawn4.Particles, particle =>
            Assert.Equal(("sod_roll", "top", 1), (particle.Effect, particle.Layer, particle.Order)));
        var reveal4 = Assert.Single(lawn4.Reveals);
        Assert.Equal("background1.jpg", reveal4.Texture);
        Assert.Equal((12, 0, 232, 0, 773, 600),
            (reveal4.X, reveal4.Y, reveal4.SourceX, reveal4.SourceY, reveal4.SourceWidth, reveal4.SourceHeight));
    }

    [Fact]
    public void StreetPreview13And14_IsMixedNormalAndConeheadByPerTypeFloorRatio()
    {
        var data = Data;
        foreach (var (levelIndex, normalCandidates, coneCandidates, normalPreview, conePreview) in new[]
        {
            (3, 8, 5, 6, 3),
            (4, 11, 8, 5, 4),
        })
        {
            var level = data.GetLevel(levelIndex).Definition;
            var street = level.Intro!.StreetZombies!;
            var plan = LevelInterpreter.Interpret(data.GetLevel(levelIndex), data);
            // Several seeds: candidate counts depend on the shared wave-budget composition, but
            // every preview entry must follow the original floor(c*10/total) clamp(1..c) rule.
            foreach (var seed in new uint[] { 0, 1, 42, DefaultSeed })
            {
                var preview = StreetPreviewInterpreter.Interpret(street, plan.Waves, data, seed);
                Assert.False(preview.IsDataOverride);
                Assert.Equal(new[] { "Z_01", "Z_02" }, preview.Entries.Select(entry => entry.ActorId));
                Assert.Equal(preview.Entries.Sum(entry => entry.Count), preview.Count);
                Assert.Equal(preview.Count, preview.ActorIds.Count);
                Assert.Equal(preview.TotalCandidateCount, preview.CandidateCounts.Values.Sum());
                Assert.Equal(preview.Entries.Sum(entry => entry.CandidateCount), preview.CandidateCount);
                Assert.Equal(2, preview.Entries.Count);
                Assert.All(preview.Entries, entry =>
                {
                    var expected = entry.CandidateCount == 0 ? 0 :
                        Math.Min(entry.CandidateCount, Math.Max(1, entry.CandidateCount * 10 / preview.TotalCandidateCount));
                    Assert.Equal(expected, entry.Count);
                    Assert.InRange(entry.Count, 1, entry.CandidateCount);
                });
                Assert.Contains(SimCombat.ZombieNormal, preview.CandidateTypeIndices);
                Assert.Contains(data.GetZombie("CONEHEAD_ZOMBIE").TypeIndex, preview.CandidateTypeIndices);
                Assert.DoesNotContain(SimCombat.ZombieFlag, preview.CandidateTypeIndices);
                Assert.Equal(preview.Count, preview.ActorIds.Count);
            }

            var baseline = StreetPreviewInterpreter.Interpret(street, plan.Waves, data, DefaultSeed);
            Assert.Equal((normalCandidates, coneCandidates, normalPreview, conePreview),
                (baseline.Entries[0].CandidateCount, baseline.Entries[1].CandidateCount,
                    baseline.Entries[0].Count, baseline.Entries[1].Count));
            Assert.Equal(normalPreview + conePreview, baseline.Count);
            Assert.Equal(Enumerable.Repeat("Z_01", normalPreview).Concat(Enumerable.Repeat("Z_02", conePreview)),
                baseline.ActorIds);
        }
    }

    [Fact]
    public void MultiTypeStreetPreview_ScriptScheduleUsesTheSameRuleAndSingleTypePathIsCompatible()
    {
        var data = Data;
        var normal = data.GetZombie("ZOMBIE").TypeIndex;
        var cone = data.GetZombie("CONEHEAD_ZOMBIE").TypeIndex;
        var flag = data.GetZombie("FLAG_ZOMBIE").TypeIndex;
        // 4 normals + 4 cones + 1 flag -> total=8 non-flag candidates; 4*10/8=5 clamped to c=4.
        var waves = new LevelWaveSchedule
        {
            Mode = WaveMode.Script,
            WaveCount = 1,
            FirstCountdownTicks = 10,
            ScriptWaves = new[]
            {
                new PlannedWave
                {
                    Index = 0,
                    CountdownTicks = 10,
                    ZombieTypeIndices = new[] { normal, normal, normal, normal, cone, cone, cone, cone, flag },
                },
            },
        };
        // JSON lists cones first; the interpreter keeps the original ascending ZombieType order.
        var street = new LevelStreetZombiesDefinition { Types = { "Z_02", "Z_01" } };
        var preview = StreetPreviewInterpreter.Interpret(street, waves, data, DefaultSeed);
        Assert.Equal(new[] { "Z_01", "Z_02" }, preview.Entries.Select(entry => entry.ActorId));
        Assert.Equal(new[] { 4, 4 }, preview.Entries.Select(entry => entry.CandidateCount));
        Assert.Equal(new[] { 4, 4 }, preview.Entries.Select(entry => entry.Count));
        Assert.Equal(8, preview.TotalCandidateCount);
        Assert.Equal(8, preview.Count);
        Assert.Equal(Enumerable.Repeat("Z_01", 4).Concat(Enumerable.Repeat("Z_02", 4)), preview.ActorIds);
        Assert.DoesNotContain(flag, preview.CandidateTypeIndices);

        // A per-type explicit-count override is not silently reinterpreted.
        street.Count = 2;
        Assert.Throws<InvalidOperationException>(() =>
            StreetPreviewInterpreter.Interpret(street, waves, data, DefaultSeed));

        // The original single-type path still derives the exact legacy counts (1-1: 5, 1-2: 10).
        var level11 = data.GetLevel(1).Definition;
        var preview11 = StreetPreviewInterpreter.Interpret(level11.Intro!.StreetZombies!,
            LevelInterpreter.Interpret(data.GetLevel(1), data).Waves, data, DefaultSeed);
        Assert.Equal(5, preview11.Count);
        Assert.Single(preview11.Entries);
        Assert.Equal(5, preview11.ActorIds.Count);
        Assert.All(preview11.ActorIds, actorId => Assert.Equal("Z_01", actorId));
        var level12 = data.GetLevel(2).Definition;
        var preview12 = StreetPreviewInterpreter.Interpret(level12.Intro!.StreetZombies!,
            LevelInterpreter.Interpret(data.GetLevel(2), data).Waves, data, DefaultSeed);
        Assert.Equal(10, preview12.Count);
        Assert.Equal(11, preview12.CandidateCount);
    }

    [Fact]
    public void Embedded13And14_UseTextLabelsAndNoLegacyArtPlaceholders()
    {
        var data = Data;
        Assert.Equal(string.Empty, data.GetLevel(3).Definition.Presentation.VictoryArt);
        Assert.Equal(string.Empty, data.GetLevel(4).Definition.Presentation.VictoryArt);
        Assert.Equal("Level 1-3", data.GetLevel(3).Definition.Ui.Label);
        Assert.Equal("Level 1-4", data.GetLevel(4).Definition.Ui.Label);
        Assert.Equal(string.Empty, data.GetLevel(3).Definition.Ui.LabelArt);
        Assert.Equal(string.Empty, data.GetLevel(4).Definition.Ui.LabelArt);
    }
}
