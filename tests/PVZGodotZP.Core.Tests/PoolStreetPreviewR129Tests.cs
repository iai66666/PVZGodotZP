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
            // r149/R4-D2: 3-10 is the adventure MiniBoss (LawnApp.cpp:2147-2153, level 30) → 18;
            // the other 3-x levels keep the CutScene.cpp:561 default 10.
            Assert.Equal(level.Id == "3-5" ? 15 : level.Id == "3-10" ? 18 : 10, street.Capacity);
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
            Assert.Equal(level.Id == "3-5" ? 15 : level.Id == "3-10" ? 18 : 10, plan.Capacity);

            var allowed = level.AllowedZombies.Select(id => data.GetZombie(id)).ToArray();
            var activeEntries = plan.Entries.Where(entry => entry.Count > 0).ToArray();
            // r144 StageHasPool (CutScene.cpp 555-558): the forced DUCKY_TUBE entry is a
            // small-pass type at its original ZombieType index 10, so it sits between the
            // allowed types below/above index 10 (never appended). It is in no allowed list.
            var ducky = data.GetZombie("DUCKY_TUBE_ZOMBIE");
            Assert.Equal(StreetPreviewRules.LegacyZombieDuckyTube, ducky.TypeIndex);
            var expectedOrder = allowed.Where(type => type.TypeIndex != bobsled)
                .Select(type => (type.TypeIndex, ActorId: ActorIdOf(type)))
                .Append((TypeIndex: ducky.TypeIndex, ActorId: ActorIdOf(ducky)))
                .OrderBy(item => item.TypeIndex == zamboni ? 0 : 1)
                .ThenBy(item => item.TypeIndex).Select(item => item.ActorId).ToArray();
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
            foreach (var entry in activeEntries.Where(entry =>
                         !StreetPreviewRules.IsLargeStreetPreviewZombie(entry.TypeIndex) &&
                         !StreetPreviewRules.IsStageHasPoolForcedPreview(entry.TypeIndex)))
            {
                var expected = Math.Min(entry.CandidateCount, Math.Max(1, entry.CandidateCount * plan.Capacity / plan.TotalCandidateCount));
                Assert.Equal(expected, entry.Count);
                Assert.Equal(expected, entry.DerivedCount);
                Assert.InRange(entry.Count, 1, entry.CandidateCount);
            }
            // CutScene.cpp 555-558 then 583-585: the StageHasPool DUCKY_TUBE count is forced
            // to 1 although its wave candidate count stays 0; clamp(1*capacity/total,1,1)=1.
            var duckyEntry = Assert.Single(plan.Entries, entry => entry.ActorId == "Z_11");
            Assert.Equal(StreetPreviewRules.LegacyZombieDuckyTube, duckyEntry.TypeIndex);
            Assert.Equal(1, duckyEntry.Count);
            Assert.Equal(1, duckyEntry.DerivedCount);
            Assert.Equal(0, duckyEntry.CandidateCount);
            Assert.Equal(0, plan.CandidateCounts.GetValueOrDefault(StreetPreviewRules.LegacyZombieDuckyTube));
            Assert.Equal(1, plan.ActorIds.Count(id => id == "Z_11"));
        }
    }

    [Fact]
    public void Seed20261213_PoolPreviewCountsAndMix_AreThePinnedSourceRuleSnapshot()
    {
        var data = Data;
            var expected = new Dictionary<string, (int Count, string Mix, int Candidates, int BobsledRaw)>
            {
                // r144: every pool stage now includes the source StageHasPool DUCKY_TUBE
                // preview (CutScene.cpp 555-558): count +1 and Z_11x1 at ZombieType index 10.
                // Candidate totals are unchanged (the forced entry counts no wave candidates).
                ["3-1"] = (10, "Z_01x5,Z_02x4,Z_11x1", 19, 0),
                ["3-2"] = (12, "Z_01x6,Z_02x2,Z_03x1,Z_06x1,Z_08x1,Z_11x1", 63, 0),
                ["3-3"] = (9, "Z_01x5,Z_02x2,Z_11x1,Z_12x1", 58, 0),
                ["3-4"] = (12, "Z_01x5,Z_02x2,Z_05x1,Z_03x1,Z_06x1,Z_11x1,Z_12x1", 114, 0),
                ["3-5"] = (14, "Z_01x6,Z_02x4,Z_08x1,Z_11x1,Z_12x2", 160, 0), // r132: 20-wave first-play LittleTrouble budgets, capacity 15
                ["3-6"] = (11, "Z_13x1,Z_01x6,Z_02x3,Z_11x1", 51, 6),
                ["3-7"] = (11, "Z_13x1,Z_01x6,Z_02x1,Z_03x1,Z_11x1,Z_12x1", 93, 8),
                ["3-8"] = (9, "Z_01x5,Z_02x2,Z_11x1,Z_15x1", 59, 0),
                ["3-9"] = (11, "Z_13x1,Z_01x5,Z_02x1,Z_05x1,Z_03x1,Z_11x1,Z_15x1", 100, 6),
                // R4-D2 / r149: 3-10 is adventure MiniBoss → capacity 18 (CutScene.cpp 566-569,
                // LawnApp.cpp 2147-2153 level 30). Same candidates 199 + forced Ducky; count 16.
                ["3-10"] = (16, "Z_13x1,Z_01x7,Z_02x3,Z_03x2,Z_11x1,Z_12x1,Z_15x1", 199, 17),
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
            var ducky = Assert.Single(plan.Entries, entry => entry.ActorId == "Z_11");
            Assert.Equal(1, ducky.Count);
            Assert.Equal(0, ducky.CandidateCount);
        }
    }

    [Fact]
    public void PoolCellRules_OnlyRightmostZamboni_AndNoFrontPoolPoleVault()
    {
        for (var column = 0; column < 5; column++)
        for (var row = 0; row < 5; row++)
        {
            var forbidden = column == 4 && row == 0;
            // r144 correction: CutScene.cpp 219-237 rejects gridX==0 for EVERY type on a pool
            // stage (StageHasPool, inside the gridX != 4 branch), not only pole/bobsled.
            Assert.Equal(column != 0 && !forbidden, StreetPreviewRules.CanUseGridCell(0, 5, 5, column, row, poolStage: true));
            Assert.Equal(column != 0 && !forbidden, StreetPreviewRules.CanUseGridCell(StreetPreviewRules.LegacyZombieDuckyTube, 5, 5, column, row, poolStage: true));
            Assert.Equal(column != 0 && !forbidden, StreetPreviewRules.CanUseGridCell(2, 5, 5, column, row, poolStage: true));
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
    public void ImplementedZombieActors_HaveCompleteIdleReanimData_AndPoolPreviewAddsDataOnlyDuckyVisual()
    {
        var catalog = Catalog;
        var implemented = catalog.Zombies.Where(zombie => zombie.Status == ActorImplementationStatus.Implemented).ToArray();
        Assert.Equal(19, implemented.Length); // r160: + Z_20 YETI (r155: + Z_19 POGO; r150: + Z_18 DIGGER; r147: + Z_17 BALLOON)
        foreach (var zombie in implemented)
        {
            Assert.NotNull(zombie.Reanim);
            Assert.False(string.IsNullOrWhiteSpace(zombie.Reanim!.Body));
            Assert.False(string.IsNullOrWhiteSpace(zombie.Reanim.BodyIdle));
        }
        var data = Data;
        // r144: the StageHasPool DUCKY_TUBE preview is a real ZombieType (Z_11) drawn with
        // the same Zombie reanim; only its visual metadata exists. Status stays dataOnly
        // (no battle behaviour is claimed), the one source-driven exception in plan.ActorIds.
        var z11 = catalog.Get("Z_11");
        Assert.Equal(ActorImplementationStatus.DataOnly, z11.Status);
        Assert.NotNull(z11.Reanim);
        Assert.Equal("Zombie", z11.Reanim!.Body);
        Assert.True(z11.Reanim.PoolWaterAppearance?.AlwaysActive == true);
        Assert.NotNull(z11.Idle);
        Assert.NotNull(z11.Shadow);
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
            Assert.All(plan.ActorIds.Where(actorId => actorId != "Z_11"), actorId =>
                Assert.Equal(ActorImplementationStatus.Implemented, catalog.Get(actorId).Status));
            Assert.Contains("Z_11", plan.ActorIds);
        }
    }

    [Fact]
    public void LegacyNonPoolPreview_1_10_UsesMiniBossCapacity18_AndNeverPoolCellRules()
    {
        var data = Data;
        var level = data.GetLevel(10).Definition;
        var waves = LevelInterpreter.Interpret(level, data).Waves;
        var plan = StreetPreviewInterpreter.Interpret(level.Intro!.StreetZombies!, waves, data, 20261216u);
        // R4-D2/r149: 1-10 is the adventure MiniBoss level 10, so capacity is 18
        // (CutScene.cpp 566-569; LawnApp.cpp 2147-2153). At seed 20261216 the source-rule
        // composition gives 17 previews: Z_01x8, Z_02x4, Z_05x2, Z_03x3 (no pool → no Ducky).
        Assert.Equal(18, plan.Capacity);
        Assert.Equal(17, plan.Count);
        Assert.Equal(new[]
        {
            "Z_01", "Z_01", "Z_01", "Z_01", "Z_01", "Z_01", "Z_01", "Z_01",
            "Z_02", "Z_02", "Z_02", "Z_02", "Z_05", "Z_05", "Z_03", "Z_03", "Z_03",
        }, plan.ActorIds);
        Assert.All(plan.Entries, entry => Assert.NotEqual("Z_13", entry.ActorId));
        Assert.DoesNotContain("Z_11", plan.ActorIds);
        // 1-10 still uses the legacy generic cell rule and never picks up the pool-only rules.
        Assert.True(StreetPreviewRules.CanUseGridCell(StreetPreviewRules.LegacyZombieZamboni, 5, 5, 1, 2, poolStage: false));
        Assert.True(StreetPreviewRules.CanUseGridCell(StreetPreviewRules.LegacyZombiePoleVaulter, 5, 5, 0, 2, poolStage: false));
    }
}
