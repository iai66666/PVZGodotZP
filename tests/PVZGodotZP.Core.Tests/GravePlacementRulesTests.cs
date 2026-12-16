using PVZGodotZP.Core;
using PVZGodotZP.Data;
using Xunit;

namespace PVZGodotZP.Core.Tests;

public class GravePlacementRulesTests
{
    private static List<GraveSitePlan> Sites(params (int Column, int Count)[] sites) =>
        sites.Select(site => new GraveSitePlan { Column = site.Column, Count = site.Count, CounterRandomRange = 50 }).ToList();

    [Fact]
    public void Place_HonorsPerColumnCountsAndBoardBounds()
    {
        var sites = Sites((6, 1), (7, 1), (8, 2));
        var placed = GravePlacementRules.Place(sites, 5, new Mt19937(77), new Mt19937(99));

        Assert.Equal(4, placed.Count);
        Assert.Equal(1, placed.Count(g => g.Column == 6));
        Assert.Equal(1, placed.Count(g => g.Column == 7));
        Assert.Equal(2, placed.Count(g => g.Column == 8));
        Assert.All(placed, g => Assert.InRange(g.Row, 0, 4));
        Assert.Equal(placed.Count, placed.Select(g => (g.Column, g.Row)).Distinct().Count());
        Assert.Single(placed, g => g.IsSpecial);
        Assert.All(placed, g => Assert.InRange(g.Counter, -49, 0));
    }

    [Theory]
    [InlineData(4, 1, 1, 2)]
    [InlineData(7, 1, 1, 2, 3)]
    [InlineData(11, 1, 2, 2, 3, 3)]
    [InlineData(13, 1, 2, 2, 2, 3, 3)]
    public void Place_FullNightColumnGroupsYieldExactTotals(int total, params int[] counts)
    {
        var columns = new[] { 9 - counts.Length, 10 - counts.Length, 11 - counts.Length, 12 - counts.Length, 13 - counts.Length, 14 - counts.Length };
        var sites = new List<GraveSitePlan>();
        for (var i = 0; i < counts.Length; i++)
            sites.Add(new GraveSitePlan { Column = columns[i], Count = counts[i], CounterRandomRange = 50 });

        for (uint seed = 1; seed <= 8; seed++)
        {
            var placed = GravePlacementRules.Place(sites, 5, new Mt19937(seed * 7919u), new Mt19937(seed));
            Assert.Equal(total, placed.Count);
            for (var i = 0; i < counts.Length; i++)
                Assert.Equal(counts[i], placed.Count(g => g.Column == columns[i]));
            Assert.All(placed, g => Assert.InRange(g.Row, 0, 4));
            Assert.Equal(total, placed.Select(g => (g.Column, g.Row)).Distinct().Count());
            Assert.Single(placed, g => g.IsSpecial);
        }
    }

    [Fact]
    public void Place_UsesSeparateLevelRngForRowsAndBoardRngOnlyForCounterAndSpecial()
    {
        var sites = Sites((3, 1), (4, 2), (5, 2), (6, 2), (7, 3), (8, 3)); // 13-grave group
        var board = new Mt19937(0xC0FFEEu);
        var expectedBoard = board.Clone();
        var levelSeed = GravePlacementRules.LevelRandSeed(0xC0FFEEu, 20, 0, 0);
        Assert.Equal(unchecked(0xC0FFEEu + 20u), levelSeed);
        var level = new Mt19937(levelSeed);
        var levelBefore = level.StateHash();
        var boardBefore = board.StateHash();

        var placed = GravePlacementRules.Place(sites, 5, level, board);
        Assert.Equal(13, placed.Count);
        // Shared board stream: 13 counter draws + 1 special pick, nothing else.
        for (var i = 0; i < placed.Count; i++)
            expectedBoard.NextBelow(50);
        expectedBoard.NextBelow(placed.Count);
        Assert.Equal(expectedBoard.StateHash(), board.StateHash());
        Assert.NotEqual(boardBefore, board.StateHash());
        Assert.NotEqual(levelBefore, level.StateHash());
    }

    [Fact]
    public void Place_NoSitesConsumesNoRandomness()
    {
        var board = new Mt19937(123u);
        var level = new Mt19937(456u);
        var beforeBoard = board.StateHash();
        var beforeLevel = level.StateHash();

        var placed = GravePlacementRules.Place(Array.Empty<GraveSitePlan>(), 5, level, board);

        Assert.Empty(placed);
        Assert.Equal(beforeBoard, board.StateHash());
        Assert.Equal(beforeLevel, level.StateHash());
    }

    [Fact]
    public void Place_ClampsCountToAvailableRowsAndNeverDuplicates()
    {
        var sites = new List<GraveSitePlan>
        {
            new() { Column = 8, Count = 3, CounterRandomRange = 50 },
            new() { Column = 8, Count = 9, CounterRandomRange = 50 },
        };
        var placed = GravePlacementRules.Place(sites, 5, new Mt19937(17u), new Mt19937(18u));

        Assert.Equal(5, placed.Count);
        Assert.Equal(new[] { 0, 1, 2, 3, 4 }, placed.Select(g => g.Row).OrderBy(r => r).ToArray());
        Assert.Equal(new[] { 8, 8, 8, 8, 8 }, placed.Select(g => g.Column).ToArray());
    }

    [Fact]
    public void LevelRandSeed_IncludesFinishedAdventureAndLevelIndex()
    {
        Assert.Equal(11u, GravePlacementRules.LevelRandSeed(0u, 11));
        Assert.Equal(112u, GravePlacementRules.LevelRandSeed(0u, 11, 0, 1));
        Assert.Equal(117u, GravePlacementRules.LevelRandSeed(5u, 11, 0, 1));
    }
}
