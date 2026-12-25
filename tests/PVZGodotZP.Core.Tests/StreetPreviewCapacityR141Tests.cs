using System;
using System.Linq;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.Level;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>
/// R4-D2 (round9 data): street preview capacity must follow [S] CutScene.cpp 560-569:
///   int aPreviewCapacity = 10;
///   if (IsLittleTroubleLevel()) 15;
///   else if ((IsStormyNightLevel() &amp;&amp; IsAdventureMode()) || IsMiniBossLevel()) 18;
/// LawnApp.cpp 2112-2115 (adventure level 25 little trouble), 2125-2134 (adventure level 40
/// stormy night), 2147-2153 (IsMiniBossLevel = adventure &amp;&amp; level 10|20|30).
/// Port data LevelStreetZombiesDefinition.Capacity defaults to 10, so 1-10 and 3-10 must
/// spell out capacity 18 (as 2-10 / 4-10 already did, and 3-5 = 15).
/// </summary>
public class StreetPreviewCapacityR141Tests
{
    private const uint Seed = 20261213u;
    private static GameData Data => GameDataLoader.LoadEmbedded();

    private static int SourcePreviewCapacity(LevelDefinition definition)
    {
        // CutScene.cpp 561 default 10.
        // 562-565 IsLittleTroubleLevel(): adventure level 25 (LawnApp.cpp 2112-2115).
        if (definition.Index == 25) return 15;
        // 566-569: (IsStormyNightLevel() && IsAdventureMode()) || IsMiniBossLevel().
        // Adventure stormy night = level 40 (LawnApp.cpp 2125-2134);
        // IsMiniBossLevel = adventure && level 10/20/30 (LawnApp.cpp 2147-2153).
        if (definition.Index is 10 or 20 or 30 or 40) return 18;
        return 10;
    }

    [Fact]
    public void AllRoutedLevels_PreviewCapacityMatchesCutSceneSourceRule()
    {
        var data = Data;
        var routed = data.Levels.Select(level => level.Definition)
            .Where(definition => LevelSceneRoute.IsImplemented(definition, data))
            .OrderBy(definition => definition.Index).ToArray();
        Assert.Equal(50, routed.Length); // W5 M10: 5-1..5-10 routed
        Assert.Equal(Enumerable.Range(1, 50), routed.Select(definition => definition.Index));

        var streetLevels = 0;
        foreach (var definition in routed)
        {
            if (definition.Intro?.StreetZombies is not { } street)
            {
                // 2-5 (Whack-a-Zombie, non-scrolling cutscene) is again the ONLY routed level without street preview.
                Assert.Equal("2-5", definition.Id);
                continue;
            }
            streetLevels++;
            if (definition.Id == "5-10" && street.Types.Count == 0) continue; // final boss: no street preview zombies
            var expected = SourcePreviewCapacity(definition);
            Assert.True(street.Capacity == expected,
                $"{definition.Id} streetZombies.capacity={street.Capacity} but source rule expects {expected}");
        }
        Assert.Equal(49, streetLevels); // W5 M10: 50 routed minus only2-5 = 49 street previews

        // R4-D2: 1-10 and 3-10 were the only missing MiniBoss capacity rows. Positive controls:
        // 2-10/4-10 keep 18, 3-5 keeps LittleTrouble 15, ordinary 3-1/4-1 keep the default 10.
        var byId = data.Levels.Select(level => level.Definition).ToDictionary(d => d.Id);
        foreach (var id in new[] { "1-10", "2-10", "3-10", "4-10" })
            Assert.Equal(18, byId[id].Intro!.StreetZombies!.Capacity);
        Assert.Equal(15, byId["3-5"].Intro!.StreetZombies!.Capacity);
        Assert.Equal(10, byId["3-1"].Intro!.StreetZombies!.Capacity);
        Assert.Equal(10, byId["4-1"].Intro!.StreetZombies!.Capacity);
    }

    [Fact]
    public void MiniBossAndStormyAndLittleTrouble_UseSourceCapacity_ForTheirPreviewSnapshots()
    {
        var data = Data;
        // [S] CutScene.cpp 583-585: count = min(count, max(1, count*capacity/total)).
        // 1-10 has no pool → no Ducky; 3-10 is pool → its one forced Ducky is included.
        var expected = new (string Id, int Capacity, int Count, int Total, string Mix)[]
        {
            ("1-10", 18, 15, 129, "Z_01x6,Z_02x5,Z_05x2,Z_03x2"),
            ("3-10", 18, 16, 199, "Z_13x1,Z_01x7,Z_02x3,Z_03x2,Z_11x1,Z_12x1,Z_15x1"),
            ("4-10", 18, 18, 122, "Z_01x7,Z_02x4,Z_03x2,Z_11x1,Z_16x1,Z_17x1,Z_18x1,Z_19x1"),
            ("3-5", 15, 14, 160, "Z_01x6,Z_02x4,Z_08x1,Z_11x1,Z_12x2"),
        };
        foreach (var e in expected)
        {
            var definition = data.Levels.Select(level => level.Definition).Single(d => d.Id == e.Id);
            var plan = LevelInterpreter.Interpret(definition, data);
            var preview = StreetPreviewInterpreter.Interpret(definition.Intro!.StreetZombies!, plan.Waves, data,
                Seed, poolStage: BoardGeometry.HasPool(plan.Terrain));
            Assert.Equal(e.Capacity, preview.Capacity);
            Assert.Equal(e.Count, preview.Count);
            Assert.Equal(e.Count, preview.ActorIds.Count);
            Assert.Equal(e.Total, preview.TotalCandidateCount);
            Assert.Equal(e.Mix, string.Join(",", preview.Entries.Where(entry => entry.Count > 0)
                .Select(entry => $"{entry.ActorId}x{entry.Count}")));
            if (e.Id == "3-10")
            {
                var ducky = Assert.Single(preview.Entries, entry => entry.ActorId == "Z_11");
                Assert.Equal(1, ducky.Count);
                Assert.Equal(0, ducky.CandidateCount);
            }
        }
    }

    [Fact]
    public void NightMiniBoss210_Capacity18_StillCounts17_OnTheCorePrivateSchedule()
    {
        var data = Data;
        var definition = data.Levels.Select(level => level.Definition).Single(d => d.Id == "2-10");
        var plan = LevelInterpreter.Interpret(definition, data);
        var preview = StreetPreviewInterpreter.Interpret(definition.Intro!.StreetZombies!, plan.Waves, data,
            Seed, poolStage: BoardGeometry.HasPool(plan.Terrain));
        Assert.Equal(18, preview.Capacity);
        Assert.Equal(17, preview.Count);
        // The runtime passes the post-grave PickZombieWaves candidate table (the fresh runtime
        // log shows total 115 / count 17); the Core private-stream fallback composes 104, so only
        // capacity + count are pinned for this night positive control.
    }
}
