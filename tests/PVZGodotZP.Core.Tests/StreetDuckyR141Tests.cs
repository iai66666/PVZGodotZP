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
/// r144 StageHasPool extra DUCKY_TUBE street preview. Source anchors: PvZ-Portable d8be0dc
/// CutScene.cpp 496-591 (555-558 forced counter, 571-591 two passes), 130-197 PlaceAZombie,
/// 266-328 FindAndPlaceZombie; Zombie.cpp 94 / 257-259 / 932-971 / 1014-1037 / 10690-10697;
/// ConstEnums.h 1341-1357 (ZOMBIE_DUCKY_TUBE = 10); Board.cpp 8734-8737 StageHasPool = Pool|Fog.
/// No level-id branch: the gate is BoardGeometry.HasPool(plan.Terrain) ==&gt; poolStage.
/// </summary>
public class StreetDuckyR141Tests
{
    private const uint Seed = 20261213u;
    private static GameData Data => GameDataLoader.LoadEmbedded();
    private static ActorCatalog Catalog => ActorCatalog.LoadEmbedded();

    public static IEnumerable<object[]> PoolAndFogLevelIndexes()
    {
        for (var index = 21; index <= 30; index++)
            yield return new object[] { index };
        yield return new object[] { 31 }; // 4-1, TerrainKind.Fog
    }

    [Theory]
    [MemberData(nameof(PoolAndFogLevelIndexes))]
    public void HasPoolStreetLevels_GetExactlyOneForcedDuckyEntry_WithoutCandidateCount(int levelIndex)
    {
        var data = Data;
        var level = data.GetLevel(levelIndex).Definition;
        var plan = LevelInterpreter.Interpret(level, data);
        Assert.True(BoardGeometry.HasPool(plan.Terrain), level.Id);
        var street = level.Intro!.StreetZombies!;
        var preview = StreetPreviewInterpreter.Interpret(street, plan.Waves, data, Seed, poolStage: true);

        var ducky = Assert.Single(preview.Entries, entry => entry.ActorId == "Z_11");
        Assert.Equal(StreetPreviewRules.LegacyZombieDuckyTube, ducky.TypeIndex);
        Assert.True(StreetPreviewRules.IsStageHasPoolForcedPreview(ducky.TypeIndex));
        Assert.Equal(1, ducky.Count);
        Assert.Equal(1, ducky.DerivedCount);
        Assert.Equal(0, ducky.CandidateCount);
        Assert.Equal(0, preview.CandidateCounts.GetValueOrDefault(ducky.TypeIndex));
        Assert.DoesNotContain(ducky.TypeIndex, preview.CandidateTypeIndices);
        Assert.Equal(1, preview.ActorIds.Count(id => id == "Z_11"));

        // CutScene.cpp 555-558 happens AFTER aTotalZombieCount (506-542): total stays the
        // sum of real wave candidates and the forced entry contributes no candidate count.
        Assert.Equal(preview.CandidateTypeIndices.Count, preview.TotalCandidateCount);
        Assert.Equal(preview.CandidateCounts.Values.Sum(), preview.TotalCandidateCount);
        Assert.Equal(preview.Entries.Sum(entry => entry.CandidateCount), preview.CandidateCount);
        Assert.Equal(preview.Entries.Sum(entry => entry.Count), preview.Count);
        Assert.Equal(preview.Count, preview.DerivedCount);
        Assert.Equal(preview.ActorIds.Count, preview.Count);
        Assert.Equal(preview.Entries.SelectMany(entry => Enumerable.Repeat(entry.ActorId, entry.Count)), preview.ActorIds);

        // 571-578 large pass first; 579-591 small pass ascending ZombieType. DUCKY (10)
        // therefore sits at its original TypeIndex position, never appended at the end.
        var largeCount = preview.Entries.TakeWhile(entry => StreetPreviewRules.IsLargeStreetPreviewZombie(entry.TypeIndex)).Count();
        var smallTypes = preview.Entries.Skip(largeCount).Select(entry => entry.TypeIndex).ToArray();
        Assert.Equal(smallTypes.OrderBy(typeIndex => typeIndex), smallTypes);
        Assert.Equal(ducky.TypeIndex, smallTypes[Array.IndexOf(smallTypes, ducky.TypeIndex)]);
        var duckyEntryIndex = preview.Entries.ToList().FindIndex(entry => entry.ActorId == "Z_11");
        Assert.True(duckyEntryIndex >= largeCount);
        foreach (var (entry, index) in preview.Entries.Select((entry, index) => (entry, index)))
        {
            if (StreetPreviewRules.IsLargeStreetPreviewZombie(entry.TypeIndex))
                Assert.True(index < largeCount);
            else if (entry.TypeIndex < ducky.TypeIndex)
                Assert.True(index < duckyEntryIndex, $"{level.Id} type {entry.TypeIndex} must precede DUCKY");
            else if (entry.TypeIndex > ducky.TypeIndex)
                Assert.True(index > duckyEntryIndex, $"{level.Id} type {entry.TypeIndex} must follow DUCKY");
        }
    }

    [Fact]
    public void Level41_FogStreetPreview_AddsDuckyAtTypeIndexOrder_WithUnchangedCandidateTotals()
    {
        var data = Data;
        var def = data.GetLevel(31).Definition;
        var plan = LevelInterpreter.Interpret(def, data);
        Assert.Equal(TerrainKind.Fog, plan.Terrain);
        Assert.True(BoardGeometry.HasPool(plan.Terrain));
        var street = def.Intro!.StreetZombies!;
        var raw = StreetPreviewInterpreter.Interpret(street, plan.Waves, data, Seed, poolStage: false);
        var fog = StreetPreviewInterpreter.Interpret(street, plan.Waves, data, Seed, poolStage: true);

        // Regression: without the StageHasPool flag the old 4-1 plan is untouched (no DUCKY).
        Assert.Equal(9, raw.Count);
        Assert.DoesNotContain("Z_11", raw.ActorIds);
        Assert.DoesNotContain(raw.Entries, entry => entry.ActorId == "Z_11");
        Assert.Equal(new[] { "Z_01", "Z_02", "Z_16" }, raw.Entries.Select(entry => entry.ActorId));

        // 4-1 (fog) now matches the original: one forced Z_11 after Z_02 and before Z_16
        // (TypeIndex 10 between 2 and 15), with the same count for every candidate type.
        Assert.Equal(10, fog.Count);
        Assert.Equal(10, fog.DerivedCount);
        Assert.Equal(10, fog.ActorIds.Count);
        Assert.Equal("Z_01x6,Z_02x2,Z_11x1,Z_16x1",
            string.Join(",", fog.Entries.Where(entry => entry.Count > 0).Select(entry => $"{entry.ActorId}x{entry.Count}")));
        Assert.Equal(new[] { "Z_01", "Z_02", "Z_11", "Z_16" }, fog.Entries.Select(entry => entry.ActorId));
        Assert.Equal(new[] { 0, 2, 10, 15 }, fog.Entries.Select(entry => entry.TypeIndex));
        Assert.Equal(new[]
        {
            "Z_01", "Z_01", "Z_01", "Z_01", "Z_01", "Z_01",
            "Z_02", "Z_02", "Z_11", "Z_16",
        }, fog.ActorIds);

        Assert.Equal(19, raw.TotalCandidateCount);
        Assert.Equal(19, fog.TotalCandidateCount);
        Assert.Equal(raw.CandidateTypeIndices, fog.CandidateTypeIndices);
        Assert.Equal(raw.CandidateCounts.OrderBy(pair => pair.Key), fog.CandidateCounts.OrderBy(pair => pair.Key));
        Assert.Equal(raw.CandidateCount, fog.CandidateCount);
        Assert.Equal(19, fog.CandidateCount);
        Assert.Equal(0, fog.CandidateCounts.GetValueOrDefault(StreetPreviewRules.LegacyZombieDuckyTube));
        Assert.Equal(raw.Entries.Where(entry => entry.ActorId != "Z_11").Select(entry => (entry.ActorId, entry.CandidateCount)),
            fog.Entries.Where(entry => entry.ActorId != "Z_11").Select(entry => (entry.ActorId, entry.CandidateCount)));
        var ducky = Assert.Single(fog.Entries, entry => entry.ActorId == "Z_11");
        Assert.Equal(1, ducky.Count);
        Assert.Equal(1, ducky.DerivedCount);
        Assert.Equal(0, ducky.CandidateCount);
        Assert.False(fog.IsDataOverride);
        Assert.Equal(10, fog.Capacity);
    }

    [Fact]
    public void AllInGameStreetPreviews_OnlyHasPoolTerrainGetsTheDuckyEntry()
    {
        var data = Data;
        var checkedLevels = 0;
        var checkedIds = new List<string>();
        foreach (var levelDef in data.Levels.Select(level => level.Definition))
        {
            if (levelDef.Intro?.StreetZombies is not { } street)
                continue;
            checkedLevels++;
            checkedIds.Add(levelDef.Id);
            var plan = LevelInterpreter.Interpret(levelDef, data);
            var poolStage = BoardGeometry.HasPool(plan.Terrain);
            var preview = StreetPreviewInterpreter.Interpret(street, plan.Waves, data, Seed, poolStage: poolStage);
            Assert.Equal(poolStage, preview.ActorIds.Contains("Z_11"));
            Assert.Equal(poolStage, preview.Entries.Any(entry => entry.ActorId == "Z_11"));
            if (!poolStage)
                Assert.DoesNotContain("Z_11", preview.ActorIds);
        }
        Assert.True(checkedLevels >= 30, $"only {checkedLevels} embedded street previews were checked");
        Assert.Contains("4-1", checkedIds);
        Assert.Contains("3-1", checkedIds);
    }

    [Fact]
    public void DuckyPreview_UsesGenericSmallTypeCellAndJitterRules()
    {
        const int ducky = StreetPreviewRules.LegacyZombieDuckyTube;
        Assert.Equal(10, ducky);
        Assert.False(StreetPreviewRules.IsLargeStreetPreviewZombie(ducky));
        for (var column = 0; column < 5; column++)
        for (var row = 0; row < 5; row++)
            Assert.Equal(column != 0 && !(column == 4 && row == 0),
                StreetPreviewRules.CanUseGridCell(ducky, 5, 5, column, row, poolStage: true));
        // CutScene.cpp 219-237: every pool-stage type loses column 0 too, so DUCKY_TUBE has
        // the same 19-cell generic pool grid (1..4 x 0..4 minus (4,0)).
        var legalPoolCells = LevelSceneMath.CreateStreetZombieCells(5, 5).Where(cell => cell.X != 0).ToList();
        Assert.Equal(19, legalPoolCells.Count);

        for (uint seed = 0; seed < 64; seed++)
        {
            var availableTyped = LevelSceneMath.CreateStreetZombieCells(5, 5);
            var typedRng = new Mt19937(seed);
            var oracleRng = new Mt19937(seed);
            var typed = LevelSceneMath.PickStreetZombieCell(availableTyped, typedRng, ducky, 5, 5, poolStage: true);
            var chosen = legalPoolCells[oracleRng.NextBelow(legalPoolCells.Count)];
            Assert.Equal(new LevelSceneMath.StreetZombieCell(chosen.X, chosen.Y), typed);
            Assert.Equal(oracleRng.NextUInt32(), typedRng.NextUInt32());
            Assert.NotEqual(0, typed.Column);
            Assert.False(typed.Column == 4 && typed.Row == 0);
            Assert.DoesNotContain((typed.Column, typed.Row), availableTyped);
            Assert.Equal(23, availableTyped.Count);

            var cell = new LevelSceneMath.StreetZombieCell(2, 3);
            var typedJitterRng = new Mt19937(seed);
            var genericJitterRng = new Mt19937(seed);
            var typedSlot = LevelSceneMath.ApplyStreetZombieJitter(cell, 830, 70, 56, 90, 30, 15, 15,
                typedJitterRng, ducky, poolStage: true);
            var genericSlot = LevelSceneMath.ApplyStreetZombieJitter(cell, 830, 70, 56, 90, 30, 15, 15,
                genericJitterRng);
            Assert.Equal(genericSlot, typedSlot);
            Assert.Equal(genericJitterRng.NextUInt32(), typedJitterRng.NextUInt32());
        }
    }

    [Fact]
    public void SingleTypeStreetPreview_PoolStageAlsoGetsForcedDucky_AndDuckyItselfIsOne()
    {
        var data = Data;
        var level = data.GetLevel(31).Definition;
        var waves = LevelInterpreter.Interpret(level, data).Waves;
        var single = new LevelStreetZombiesDefinition { Type = "Z_01", Capacity = 10 };
        var raw = StreetPreviewInterpreter.Interpret(single, waves, data, Seed, poolStage: false);
        var pooled = StreetPreviewInterpreter.Interpret(single, waves, data, Seed, poolStage: true);
        Assert.DoesNotContain("Z_11", raw.ActorIds);
        Assert.Equal(raw.TotalCandidateCount, pooled.TotalCandidateCount);
        Assert.Equal(raw.Count + 1, pooled.Count);
        Assert.Equal(raw.Count + 1, pooled.DerivedCount);
        var ducky = Assert.Single(pooled.Entries, entry => entry.ActorId == "Z_11");
        Assert.Equal(1, ducky.Count);
        Assert.Equal(1, ducky.DerivedCount);
        Assert.Equal(0, ducky.CandidateCount);
        Assert.Equal(new[] { "Z_01", "Z_11" }, pooled.Entries.Select(entry => entry.ActorId));
        Assert.Equal("Z_01", pooled.ActorId);
        Assert.Equal(pooled.Entries.SelectMany(entry => Enumerable.Repeat(entry.ActorId, entry.Count)), pooled.ActorIds);

        // A single-type data row naming DUCKY itself: StageHasPool forces its count to 1 even
        // though no wave candidate exists; without the pool gate it stays 0.
        var onlyDucky = new LevelStreetZombiesDefinition { Type = "Z_11", Capacity = 10 };
        var noPool = StreetPreviewInterpreter.Interpret(onlyDucky, waves, data, Seed, poolStage: false);
        var pool = StreetPreviewInterpreter.Interpret(onlyDucky, waves, data, Seed, poolStage: true);
        Assert.Equal(0, noPool.Count);
        Assert.Equal(1, pool.Count);
        Assert.Equal(new[] { "Z_11" }, pool.ActorIds);
        Assert.Equal(0, pool.CandidateCount);
        Assert.Equal(pool.TotalCandidateCount, pool.CandidateTypeIndices.Count);
    }

    [Fact]
    public void Z11_PreviewVisualContract_IsComplete_WhileCapabilityStaysDataOnly()
    {
        var catalog = Catalog;
        var z11 = catalog.Get("Z_11");
        Assert.Equal(10, z11.LegacyIndex);
        Assert.Equal("DUCKY_TUBE_ZOMBIE", z11.LegacyId);
        Assert.Equal(ActorImplementationStatus.DataOnly, z11.Status);
        Assert.Equal("Zombie", z11.Reanim!.Body);
        Assert.Equal("anim_idle", z11.Reanim.BodyIdle);
        Assert.NotNull(z11.Idle);
        Assert.Equal("anim_idle", z11.Idle!.Animation);
        Assert.Equal("anim_idle2", z11.Idle.VariantAnimation);
        Assert.Equal(0.2f, z11.Appearance!.VariantChance, 3);
        var appearance = z11.Reanim.PoolWaterAppearance;
        Assert.NotNull(appearance);
        Assert.True(appearance!.AlwaysActive);
        Assert.Contains("Zombie_duckytube", appearance.ShowTrackPrefixes);
        Assert.Contains("Zombie_whitewater", appearance.ShowTrackPrefixes);
        Assert.Contains("Zombie_duckytube", appearance.IgnoreClipRectTracks);
        Assert.Contains("Zombie_whitewater", appearance.IgnoreColorOverrideTracks);
        Assert.Contains("Zombie_whitewater2", appearance.IgnoreExtraAdditiveTracks);
        Assert.Null(appearance.LandDeathKeep);
        Assert.Null(z11.Reanim.PoolRiseAppearance);
        Assert.NotNull(z11.Shadow);
        Assert.Equal(8f, z11.Shadow!.OffsetX);
        Assert.Equal(100f, z11.Shadow.OffsetY);
        Assert.Equal(3, z11.Components.Count);
        Assert.False(z11.CanGoInPool);

        // The source type arm applies to DUCKY_TUBE only. Ordinary pool zombies keep the
        // r120 row/preview gate (their alwaysActive stays false).
        var alwaysActive = catalog.Zombies
            .Where(zombie => zombie.Reanim?.PoolWaterAppearance?.AlwaysActive == true)
            .ToArray();
        Assert.Equal("Z_11", Assert.Single(alwaysActive).Id);
        foreach (var id in new[] { "Z_01", "Z_02", "Z_03", "Z_04" })
        {
            var zombie = catalog.Get(id);
            Assert.NotNull(zombie.Reanim?.PoolWaterAppearance);
            Assert.False(zombie.Reanim!.PoolWaterAppearance!.AlwaysActive);
        }
    }
}
