using System;
using System.Collections.Generic;
using System.Linq;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.Simulation;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>
/// r129: daytime-pool SeedChooser previews. intro.streetZombies.types follows each level's
/// allowedZombies again; the interpreter applies the original PlaceStreetZombies pool rules:
/// BOBSLED is not a street prop in adventure, Zamboni is the one large zombie placed first,
/// and its grid cell is the rightmost original column. No test uses a level-id branch in
/// production code: data selects the types, type capabilities select placement.
/// </summary>
public class PoolStreetPreviewR129Tests
{
    private const uint Seed = 20261213u;
    private static GameData Data => GameDataLoader.LoadEmbedded();
    private static ActorCatalog Catalog => ActorCatalog.LoadEmbedded();

    private static readonly Dictionary<string, string[]> ExpectedAllowed = new()
    {
        ["3-1"] = new[] { "ZOMBIE", "CONEHEAD_ZOMBIE" },
        ["3-2"] = new[] { "ZOMBIE", "CONEHEAD_ZOMBIE", "BUCKETHEAD_ZOMBIE", "NEWSPAPER_ZOMBIE", "FOOTBALL_ZOMBIE" },
        ["3-3"] = new[] { "ZOMBIE", "CONEHEAD_ZOMBIE", "SNORKEL_ZOMBIE" },
        ["3-4"] = new[] { "ZOMBIE", "CONEHEAD_ZOMBIE", "POLE_VAULTING_ZOMBIE", "BUCKETHEAD_ZOMBIE", "NEWSPAPER_ZOMBIE", "SNORKEL_ZOMBIE" },
        ["3-5"] = new[] { "ZOMBIE", "CONEHEAD_ZOMBIE", "FOOTBALL_ZOMBIE", "SNORKEL_ZOMBIE" },
        ["3-6"] = new[] { "ZOMBIE", "CONEHEAD_ZOMBIE", "ZOMBONI", "ZOMBIE_BOBSLED_TEAM" },
        ["3-7"] = new[] { "ZOMBIE", "CONEHEAD_ZOMBIE", "BUCKETHEAD_ZOMBIE", "SNORKEL_ZOMBIE", "ZOMBONI", "ZOMBIE_BOBSLED_TEAM" },
        ["3-8"] = new[] { "ZOMBIE", "CONEHEAD_ZOMBIE", "DOLPHIN_RIDER_ZOMBIE" },
        ["3-9"] = new[] { "ZOMBIE", "CONEHEAD_ZOMBIE", "POLE_VAULTING_ZOMBIE", "BUCKETHEAD_ZOMBIE", "ZOMBONI", "ZOMBIE_BOBSLED_TEAM", "DOLPHIN_RIDER_ZOMBIE" },
        ["3-10"] = new[] { "ZOMBIE", "CONEHEAD_ZOMBIE", "BUCKETHEAD_ZOMBIE", "SNORKEL_ZOMBIE", "ZOMBONI", "ZOMBIE_BOBSLED_TEAM", "DOLPHIN_RIDER_ZOMBIE" },
    };

    private static string ActorIdOf(ZombieDef zombie) =>
        string.IsNullOrWhiteSpace(zombie.ActorId) ? zombie.Id : zombie.ActorId;

    [Fact]
    public void PoolStreetTypes_FollowAllowedZombies_ForEvery31To310()
    {
        var data = Data;
        for (var index = 21; index <= 30; index++)
        {
            var level = data.GetLevel(index).Definition;
            Assert.True(ExpectedAllowed.TryGetValue(level.Id, out var allowed), level.Id);
            Assert.Equal(allowed!, level.AllowedZombies);
            var street = level.Intro!.StreetZombies!;
            var allowedActorIds = level.AllowedZombies.Select(id => ActorIdOf(data.GetZombie(id))).ToArray();
            Assert.Equal(allowedActorIds, street.Types.ToArray());
            Assert.Equal("Z_01", street.Type);
            Assert.Null(street.Count);
            // r132: LittleTrouble 3-5 previews with original capacity 15 (CutScene.cpp:562-565).
            Assert.Equal(level.Id == "3-5" ? 15 : 10, street.Capacity);
            Assert.Equal(5, street.GridColumns);
            Assert.Equal(5, street.GridRows);
            Assert.All(street.Types, id => Assert.Equal(ActorImplementationStatus.Implemented, Catalog.Get(id).Status));
        }
    }

    [Theory]
    [InlineData(20261213u)]
    [InlineData(20261216u)]
    [InlineData(1u)]
    [InlineData(42u)]
    public void PoolPlan_ShowsEveryAllowedType_ExceptOriginalBobsledSkip_WithPoolAwareCounts(uint seed)
    {
        var data = Data;
        var bobsled = data.GetZombie("ZOMBIE_BOBSLED_TEAM").TypeIndex;
        var zamboni = data.GetZombie("ZOMBONI").TypeIndex;
        for (var index = 21; index <= 30; index++)
        {
            var level = data.GetLevel(index).Definition;
            var street = level.Intro!.StreetZombies!;
            var waves = LevelInterpreter.Interpret(level, data).Waves;
            var plan = StreetPreviewInterpreter.Interpret(street, waves, data, seed, poolStage: true);
            var raw = StreetPreviewInterpreter.Interpret(street, waves, data, seed, poolStage: false);
            // The waves really contain Bobsled (forced into the final wave); this is a preview-only skip.
            if (level.AllowedZombies.Contains("ZOMBIE_BOBSLED_TEAM"))
                Assert.True(raw.CandidateCounts.GetValueOrDefault(bobsled) > 0, $"{level.Id} raw waves need Bobsled");
            Assert.DoesNotContain(bobsled, plan.CandidateTypeIndices);
            Assert.DoesNotContain(bobsled, plan.CandidateCounts.Keys);
            Assert.DoesNotContain("Z_14", plan.ActorIds);
            if (level.AllowedZombies.Contains("ZOMBIE_BOBSLED_TEAM"))
            {
                var skipped = Assert.Single(plan.Entries, entry => entry.ActorId == "Z_14");
                Assert.Equal(0, skipped.Count);
            }
            else
                Assert.DoesNotContain(plan.Entries, entry => entry.ActorId == "Z_14");
            Assert.Equal(plan.TotalCandidateCount, plan.CandidateTypeIndices.Count);
            Assert.Equal(plan.TotalCandidateCount, plan.CandidateCounts.Values.Sum());
            Assert.Equal(plan.TotalCandidateCount, plan.CandidateCount);
            Assert.Equal(plan.Entries.Sum(entry => entry.Count), plan.Count);
            Assert.Equal(plan.Count, plan.ActorIds.Count);
            Assert.Equal(plan.Entries.Sum(entry => entry.CandidateCount), plan.CandidateCount);
            Assert.Equal(plan.Count, plan.DerivedCount);
            Assert.False(plan.IsDataOverride);
            Assert.Equal(level.Id == "3-5" ? 15 : 10, plan.Capacity);

            var allowed = level.AllowedZombies.Select(id => data.GetZombie(id)).ToArray();
            var activeEntries = plan.Entries.Where(entry => entry.Count > 0).ToArray();
            var expectedOrder = allowed.Where(type => type.TypeIndex != bobsled)
                .OrderBy(type => type.TypeIndex == zamboni ? 0 : 1)
                .ThenBy(type => type.TypeIndex).Select(ActorIdOf).ToArray();
            Assert.Equal(expectedOrder, activeEntries.Select(entry => entry.ActorId).ToArray());
            foreach (var allowedZombie in allowed.Where(type => type.TypeIndex != bobsled))
                Assert.Contains(ActorIdOf(allowedZombie), plan.ActorIds);

            var large = plan.Entries.Where(entry => StreetPreviewRules.IsLargeStreetPreviewZombie(entry.TypeIndex)).ToArray();
            if (allowed.Any(type => type.TypeIndex == zamboni))
            {
                var z = Assert.Single(large);
                Assert.Equal("Z_13", z.ActorId);
                Assert.Equal(1, z.Count);
                Assert.Equal(1, z.DerivedCount);
                Assert.True(z.CandidateCount > 0);
                Assert.Equal("Z_13", plan.ActorIds[0]);
            }
            else
            {
                Assert.Empty(large);
            }
            foreach (var entry in activeEntries.Where(entry => !StreetPreviewRules.IsLargeStreetPreviewZombie(entry.TypeIndex)))
            {
                var expected = Math.Min(entry.CandidateCount, Math.Max(1, entry.CandidateCount * plan.Capacity / plan.TotalCandidateCount));
                Assert.Equal(expected, entry.Count);
                Assert.Equal(expected, entry.DerivedCount);
                Assert.InRange(entry.Count, 1, entry.CandidateCount);
            }
        }
    }

    [Fact]
    public void Seed20261213_PoolPreviewCountsAndMix_AreThePinnedSourceRuleSnapshot()
    {
        var data = Data;
        var expected = new Dictionary<string, (int Count, string Mix, int Candidates, int BobsledRaw)>
        {
            ["3-1"] = (9, "Z_01x5,Z_02x4", 19, 0),
            ["3-2"] = (11, "Z_01x6,Z_02x2,Z_03x1,Z_06x1,Z_08x1", 63, 0),
            ["3-3"] = (8, "Z_01x5,Z_02x2,Z_12x1", 58, 0),
            ["3-4"] = (11, "Z_01x5,Z_02x2,Z_05x1,Z_03x1,Z_06x1,Z_12x1", 114, 0),
            ["3-5"] = (13, "Z_01x6,Z_02x4,Z_08x1,Z_12x2", 160, 0), // r132: 20-wave first-play LittleTrouble budgets, capacity 15
            ["3-6"] = (10, "Z_13x1,Z_01x6,Z_02x3", 51, 6),
            ["3-7"] = (10, "Z_13x1,Z_01x6,Z_02x1,Z_03x1,Z_12x1", 93, 8),
            ["3-8"] = (8, "Z_01x5,Z_02x2,Z_15x1", 59, 0),
            ["3-9"] = (10, "Z_13x1,Z_01x5,Z_02x1,Z_05x1,Z_03x1,Z_15x1", 100, 6),
            ["3-10"] = (9, "Z_13x1,Z_01x4,Z_02x1,Z_03x1,Z_12x1,Z_15x1", 199, 17),
        };
        for (var index = 21; index <= 30; index++)
        {
            var level = data.GetLevel(index).Definition;
            var waves = LevelInterpreter.Interpret(level, data).Waves;
            var plan = StreetPreviewInterpreter.Interpret(level.Intro!.StreetZombies!, waves, data, Seed, poolStage: true);
            var raw = StreetPreviewInterpreter.Interpret(level.Intro!.StreetZombies!, waves, data, Seed, poolStage: false);
            var e = expected[level.Id];
            Assert.Equal(e.Count, plan.Count);
            Assert.Equal(e.Mix, string.Join(",", plan.Entries.Where(entry => entry.Count > 0).Select(entry => $"{entry.ActorId}x{entry.Count}")));
            Assert.Equal(e.Candidates, plan.TotalCandidateCount);
            Assert.Equal(e.BobsledRaw, raw.CandidateCounts.GetValueOrDefault(data.GetZombie("ZOMBIE_BOBSLED_TEAM").TypeIndex));
        }
    }

    [Fact]
    public void PoolCellRules_OnlyRightmostZamboni_AndNoFrontPoolPoleVault()
    {
        for (var column = 0; column < 5; column++)
        for (var row = 0; row < 5; row++)
        {
            var forbidden = column == 4 && row == 0;
            Assert.Equal(!forbidden, StreetPreviewRules.CanUseGridCell(0, 5, 5, column, row, poolStage: true));
            Assert.Equal(!forbidden, StreetPreviewRules.CanUseGridCell(0, 5, 5, column, row, poolStage: false));
            Assert.Equal(column == 4 && row != 0, StreetPreviewRules.CanUseGridCell(StreetPreviewRules.LegacyZombieZamboni, 5, 5, column, row, poolStage: true));
            Assert.Equal(!forbidden, StreetPreviewRules.CanUseGridCell(StreetPreviewRules.LegacyZombieZamboni, 5, 5, column, row, poolStage: false));
            Assert.Equal(!forbidden && column >= 2, StreetPreviewRules.CanUseGridCell(StreetPreviewRules.LegacyZombiePoleVaulter, 5, 5, column, row, poolStage: true));
            Assert.Equal(!forbidden && column >= 2, StreetPreviewRules.CanUseGridCell(StreetPreviewRules.LegacyZombieBobsled, 5, 5, column, row, poolStage: true));
        }
        Assert.False(StreetPreviewRules.CanUseGridCell(0, 5, 5, -1, 0, poolStage: true));
        Assert.False(StreetPreviewRules.CanUseGridCell(0, 5, 5, 0, 5, poolStage: true));
    }

    [Theory]
    [InlineData(0u)]
    [InlineData(1u)]
    [InlineData(42u)]
    [InlineData(20261213u)]
    public void TypedCellPick_ZamboniIsAlwaysRightmostColumn_AndConsumesExactlyOneDraw(uint seed)
    {
        var cells = LevelSceneMath.CreateStreetZombieCells(5, 5);
        var rng = new Mt19937(seed);
        var oracle = new Mt19937(seed);
        var pick = LevelSceneMath.PickStreetZombieCell(cells, rng, StreetPreviewRules.LegacyZombieZamboni, 5, 5, poolStage: true);
        Assert.Equal(LevelSceneMath.StreetForbiddenColumn, pick.Column);
        Assert.InRange(pick.Row, 1, 4);
        Assert.DoesNotContain((pick.Column, pick.Row), cells);
        Assert.Equal(23, cells.Count);
        Assert.Equal(oracle.NextBelow(4), pick.Row - 1);
        Assert.Equal(oracle.NextUInt32(), rng.NextUInt32());
    }

    [Fact]
    public void TypedCellPick_PoolPoleVault_NeverUsesColumnsZeroOrOne_AcrossSeeds()
    {
        for (uint seed = 0; seed < 200; seed++)
        {
            var cells = LevelSceneMath.CreateStreetZombieCells(5, 5);
            var pick = LevelSceneMath.PickStreetZombieCell(cells, new Mt19937(seed), StreetPreviewRules.LegacyZombiePoleVaulter, 5, 5, poolStage: true);
            Assert.True(pick.Column >= 2, $"seed={seed} picked col={pick.Column}");
            Assert.False(pick.Column == 4 && pick.Row == 0);
        }
    }

    [Fact]
    public void ZamboniSlot_IsShiftedAndSkipsJitterDraws_LegacyGenericStillDrawsYThenX()
    {
        var cell = new LevelSceneMath.StreetZombieCell(4, 2);
        var rng = new Mt19937(Seed);
        var clone = rng.Clone();
        var slot = LevelSceneMath.ApplyStreetZombieJitter(cell, 830, 70, 56, 90, 30, 15, 15, rng,
            StreetPreviewRules.LegacyZombieZamboni, poolStage: true);
        Assert.Equal((4, 2, 1054 - 52, 70 + 180 - 10), (slot.Column, slot.Row, (int)slot.X, (int)slot.Y));
        var afterZamboni = rng.Clone();
        Assert.Equal(clone.NextUInt32(), afterZamboni.NextUInt32()); // neither Y nor X jitter was drawn
        var generic = LevelSceneMath.ApplyStreetZombieJitter(cell, 830, 70, 56, 90, 30, 15, 15, rng);
        var plain = new Mt19937(Seed);
        var jitterY = plain.NextBelow(15);
        var jitterX = plain.NextBelow(15);
        Assert.Equal((1054 + jitterX, 250 + jitterY), ((int)generic.X, (int)generic.Y));
        Assert.Equal(plain.NextUInt32(), rng.NextUInt32());
    }

    [Fact]
    public void AllFourteenImplementedZombieActors_HaveCompleteIdleReanimData_AndPoolUsesOnlyImplementedOnes()
    {
        var catalog = Catalog;
        var implemented = catalog.Zombies.Where(zombie => zombie.Status == ActorImplementationStatus.Implemented).ToArray();
        Assert.Equal(14, implemented.Length);
        foreach (var zombie in implemented)
        {
            Assert.NotNull(zombie.Reanim);
            Assert.False(string.IsNullOrWhiteSpace(zombie.Reanim!.Body));
            Assert.False(string.IsNullOrWhiteSpace(zombie.Reanim.BodyIdle));
        }
        var data = Data;
        Assert.Equal(ActorImplementationStatus.DataOnly, catalog.Get("Z_11").Status);
        Assert.Null(catalog.Get("Z_11").Reanim);
        for (var index = 21; index <= 30; index++)
        {
            var level = data.GetLevel(index).Definition;
            foreach (var id in level.AllowedZombies)
            {
                Assert.True(catalog.TryGetByLegacyId(id, out var actor), id);
                Assert.Equal(ActorImplementationStatus.Implemented, actor.Status);
                Assert.NotNull(actor.Reanim);
            }
            var plan = StreetPreviewInterpreter.Interpret(level.Intro!.StreetZombies!,
                LevelInterpreter.Interpret(level, data).Waves, data, Seed, poolStage: true);
            Assert.All(plan.ActorIds, actorId => Assert.Equal(ActorImplementationStatus.Implemented, catalog.Get(actorId).Status));
        }
    }

    [Fact]
    public void LegacyNonPoolPreviews_StillUsePreviousPlanAndLayout()
    {
        var data = Data;
        var level = data.GetLevel(10).Definition;
        var waves = LevelInterpreter.Interpret(level, data).Waves;
        var plan = StreetPreviewInterpreter.Interpret(level.Intro!.StreetZombies!, waves, data, 20261216u);
        Assert.Equal(8, plan.Count);
        Assert.Equal(new[] { "Z_01", "Z_01", "Z_01", "Z_01", "Z_02", "Z_02", "Z_05", "Z_03" }, plan.ActorIds);
        Assert.All(plan.Entries, entry => Assert.NotEqual("Z_13", entry.ActorId));
        // 1-10 still uses the legacy generic cell rule and never picks up the pool-only rules.
        Assert.True(StreetPreviewRules.CanUseGridCell(StreetPreviewRules.LegacyZombieZamboni, 5, 5, 1, 2, poolStage: false));
        Assert.True(StreetPreviewRules.CanUseGridCell(StreetPreviewRules.LegacyZombiePoleVaulter, 5, 5, 0, 2, poolStage: false));
    }
}
