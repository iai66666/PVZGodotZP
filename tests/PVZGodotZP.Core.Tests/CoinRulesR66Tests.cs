using System;
using System.Collections.Generic;
using System.Linq;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>r66 coin-economy pure rules: original internal values, GetMoneyString, the
/// DropLootPiece weighted table for every zombie value tier, whack sun windows, data switches.</summary>
public class CoinRulesR66Tests
{
    private static CoinDropRequest Base(int v, int hit, int upgrades = 0) =>
        new(DropFactor: v, DropHit: hit, PacketUpgrades: upgrades, SunMoney: 0);

    private static CoinDropOutcome ExpectedBase(int v, int hit, bool upgraded)
    {
        if (hit < 14 * v) return upgraded ? CoinDropOutcome.Diamond : CoinDropOutcome.Gold;
        if (hit < 250 * v) return CoinDropOutcome.Gold;
        if (hit < 2500 * v) return CoinDropOutcome.Silver;
        return CoinDropOutcome.None;
    }

    [Fact]
    public void CoinValues_AreInternalSilver1Gold5Diamond100_DisplayTimes10()
    {
        Assert.Equal(1, CoinRules.GetCoinValue(CoinKind.Silver));
        Assert.Equal(5, CoinRules.GetCoinValue(CoinKind.Gold));
        Assert.Equal(100, CoinRules.GetCoinValue(CoinKind.Diamond));
        Assert.True(CoinRules.IsMoney(CoinKind.Silver) && CoinRules.IsMoney(CoinKind.Gold) && CoinRules.IsMoney(CoinKind.Diamond));
        Assert.Equal("$0", CoinRules.GetMoneyString(0));
        Assert.Equal("$10", CoinRules.GetMoneyString(1));
        Assert.Equal("$50", CoinRules.GetMoneyString(5));
        Assert.Equal("$1000", CoinRules.GetMoneyString(100));
        Assert.Equal("$3000", CoinRules.GetMoneyString(300));
        Assert.Equal("$750", CoinRules.GetMoneyString(75));
        Assert.Equal("$9990", CoinRules.GetMoneyString(999));
        // Original LawnApp::GetMoneyString inserts the first comma only when internal*10 > 9999.
        Assert.Equal("$10,000", CoinRules.GetMoneyString(1000));
        Assert.Equal("$30,000", CoinRules.GetMoneyString(3000));
        Assert.Equal("$80,000", CoinRules.GetMoneyString(8000));
        Assert.Equal("$99,990", CoinRules.GetMoneyString(9999));
        Assert.Equal("$100,000", CoinRules.GetMoneyString(10000));
        Assert.Equal("$999,990", CoinRules.GetMoneyString(CoinRules.MaxWallet));
        // >999999 branch is unreachable from a valid wallet but follows the same original rule.
        Assert.Equal("$1,000,000", CoinRules.GetMoneyString(100000));
        Assert.Equal("$1,234,560", CoinRules.GetMoneyString(123456));
    }

    [Fact]
    public void WalletArithmetic_ClampsToOriginalRange_AndStatsOnlyCountCredits()
    {
        Assert.Equal(0, CoinRules.ClampWallet(-50));
        Assert.Equal(CoinRules.MaxWallet, CoinRules.ClampWallet(123456));
        Assert.Equal(CoinRules.MaxWallet, CoinRules.AddClamped(CoinRules.MaxWallet, 100));
        Assert.Equal(0, CoinRules.AddClamped(3, -100));
        Assert.Equal(new[] { 75, 500, 2000, 8000 }, CoinRules.PacketUpgradeCosts);
        Assert.Equal(75, CoinRules.GetPacketUpgradeCost(0));
        Assert.Equal(500, CoinRules.GetPacketUpgradeCost(1));
        Assert.Equal(2000, CoinRules.GetPacketUpgradeCost(2));
        Assert.Equal(8000, CoinRules.GetPacketUpgradeCost(3));
        Assert.Equal(0, CoinRules.GetPacketUpgradeCost(4));
    }

    [Fact]
    public void DropLootTable_Boundaries_AllZombieValueTiers_NoUpgradeAndUpgraded()
    {
        foreach (var v in new[] { 1, 2, 3, 4, 5, 7, 10, 12 })
        {
            var hits = new SortedSet<int> { 0, 14 * v - 1, 14 * v, 250 * v - 1, 250 * v, 2500 * v - 1, 2500 * v, 29999 };
            foreach (var hit in hits.Where(h => h >= 0 && h < 30000))
            {
                Assert.Equal(ExpectedBase(v, hit, false), CoinRules.ResolveDropLootPiece(Base(v, hit, 0)));
                Assert.Equal(ExpectedBase(v, hit, true), CoinRules.ResolveDropLootPiece(Base(v, hit, 1)));
            }
            int silver = 0, gold0 = 0, gold1 = 0, diamond1 = 0, none0 = 0, none1 = 0;
            for (var hit = 0; hit < 30000; hit++)
            {
                var a = CoinRules.ResolveDropLootPiece(Base(v, hit, 0));
                var b = CoinRules.ResolveDropLootPiece(Base(v, hit, 1));
                if (a == CoinDropOutcome.Silver) silver++;
                if (a == CoinDropOutcome.Gold) gold0++;
                if (a == CoinDropOutcome.None) none0++;
                if (b == CoinDropOutcome.Gold) gold1++;
                if (b == CoinDropOutcome.Diamond) diamond1++;
                if (b == CoinDropOutcome.None) none1++;
            }
            var clamp = (Func<int, int, int>)((width, factor) => Math.Min(30000, width * factor));
            Assert.Equal(clamp(2250, v), silver);
            Assert.Equal(clamp(250, v), gold0);
            Assert.Equal(clamp(236, v), gold1);
            Assert.Equal(clamp(14, v), diamond1);
            Assert.Equal(30000 - Math.Min(30000, 2500 * v), none0);
            Assert.Equal(none0, none1);
            Assert.Equal(30000, silver + gold0 + none0);
            Assert.Equal(30000, silver + gold1 + diamond1 + none1);
        }
    }

    [Fact]
    public void ZombieValueTable_MatchesOriginal33Entries()
    {
        var expected = new[] { 1, 1, 2, 2, 4, 2, 4, 7, 5, 1, 1, 3, 7, 3, 3, 3, 2, 4, 4, 4, 3, 4, 5, 10, 10, 10, 1, 4, 3, 3, 3, 4, 10 };
        var data = GameDataLoader.LoadEmbedded();
        Assert.Equal(33, data.Zombies.Count);
        for (var i = 0; i < expected.Length; i++)
            Assert.Equal(expected[i], data.GetZombie(i).Value);
        // v=1 normal zombie: 8.3333% total (2500/30000), v=12 direct DropLootPiece caller: 100%.
        Assert.Equal(8.333333, 2500.0 / 30000.0 * 100.0, 4);
        Assert.Equal(CoinDropOutcome.Silver, CoinRules.ResolveDropLootPiece(Base(12, 29999, 0)));
        Assert.Equal(CoinDropOutcome.None, CoinRules.ResolveDropLootPiece(Base(0, 0, 0)));
    }

    [Fact]
    public void WhackSunWindow_IsInclusiveAndChosenByBoardSun()
    {
        Assert.Equal(5000, CoinRules.WhackSunChanceMax(0));
        Assert.Equal(5000, CoinRules.WhackSunChanceMax(200));
        Assert.Equal(3700, CoinRules.WhackSunChanceMax(201));
        Assert.Equal(3700, CoinRules.WhackSunChanceMax(350));
        Assert.Equal(3100, CoinRules.WhackSunChanceMax(351));
        Assert.Equal(3100, CoinRules.WhackSunChanceMax(500));
        Assert.Equal(2800, CoinRules.WhackSunChanceMax(501));
        foreach (var (sun, max) in new[] { (0, 5000), (200, 5000), (201, 3700), (350, 3700), (351, 3100), (500, 3100), (501, 2800) })
        {
            foreach (var v in new[] { 1, 2, 3, 4 })
            {
                CoinDropRequest R(int hit) => new(DropFactor: v, DropHit: hit, WhackAZombie: true, SunMoney: sun);
                Assert.Equal(CoinDropOutcome.SunBurst, CoinRules.ResolveDropLootPiece(R(2500 * v)));
                Assert.Equal(CoinDropOutcome.SunBurst, CoinRules.ResolveDropLootPiece(R(max * v)));
                if (2500 * v - 1 < 30000)
                    Assert.NotEqual(CoinDropOutcome.SunBurst, CoinRules.ResolveDropLootPiece(R(2500 * v - 1)));
                if (max * v + 1 < 30000)
                    Assert.NotEqual(CoinDropOutcome.SunBurst, CoinRules.ResolveDropLootPiece(R(max * v + 1)));
            }
        }
        // Outside the window whack still classifies normal coin tiers (v=2, sun=0, hit 4000 -> gold).
        Assert.Equal(CoinDropOutcome.Gold, CoinRules.ResolveDropLootPiece(new(DropFactor: 2, DropHit: 400, WhackAZombie: true, SunMoney: 0)));
        // v=10: hit 25000..29999 is the whack window even though normal silver would start at 25000.
        Assert.Equal(CoinDropOutcome.SunBurst, CoinRules.ResolveDropLootPiece(new(DropFactor: 10, DropHit: 25000, WhackAZombie: true, SunMoney: 0)));
        Assert.Equal(CoinDropOutcome.Gold, CoinRules.ResolveDropLootPiece(new(DropFactor: 10, DropHit: 2499, WhackAZombie: true, SunMoney: 0)));
    }

    [Fact]
    public void WhackWindowStaysBeforeWaveLimit_WaveLimitThenBlocksNormalLoot()
    {
        var burst = new CoinDropRequest(DropFactor: 4, DropHit: 12000, WhackAZombie: true, SunMoney: 0, TotalSpawnedWaves: 71);
        Assert.Equal(CoinDropOutcome.SunBurst, CoinRules.ResolveDropLootPiece(burst));
        var normalAfterLimit = new CoinDropRequest(DropFactor: 4, DropHit: 100, TotalSpawnedWaves: 71);
        Assert.Equal(CoinDropOutcome.None, CoinRules.ResolveDropLootPiece(normalAfterLimit));
        Assert.Equal(CoinDropOutcome.Gold, CoinRules.ResolveDropLootPiece(normalAfterLimit with { TotalSpawnedWaves = 70 }));
    }

    [Fact]
    public void GardenWindowsAndWallnutBowling_CancelOnlyWhatOriginalCancels()
    {
        Assert.Equal(CoinDropOutcome.PresentPlant, CoinRules.ResolveDropLootPiece(new(DropFactor: 1, DropHit: 11, PottedPlantChance: 12)));
        Assert.Equal(CoinDropOutcome.Chocolate, CoinRules.ResolveDropLootPiece(new(DropFactor: 1, DropHit: 12, PottedPlantChance: 12, ChocolateChance: 36)));
        Assert.Equal(CoinDropOutcome.Chocolate, CoinRules.ResolveDropLootPiece(new(DropFactor: 1, DropHit: 35, PottedPlantChance: 12, ChocolateChance: 36)));
        Assert.Equal(CoinDropOutcome.Gold, CoinRules.ResolveDropLootPiece(new(DropFactor: 1, DropHit: 36, PottedPlantChance: 12, ChocolateChance: 36)));
        Assert.Equal(CoinDropOutcome.Gold, CoinRules.ResolveDropLootPiece(new(DropFactor: 1, DropHit: 49, PottedPlantChance: 12, ChocolateChance: 36)));
        Assert.Equal(CoinDropOutcome.Diamond, CoinRules.ResolveDropLootPiece(new(DropFactor: 1, DropHit: 49, PacketUpgrades: 1, PottedPlantChance: 12, ChocolateChance: 36)));
        Assert.Equal(CoinDropOutcome.PresentPlant, CoinRules.ResolveDropLootPiece(new(DropFactor: 1, DropHit: 0, WallnutBowling: true, PottedPlantChance: 12)));
        Assert.Equal(CoinDropOutcome.None, CoinRules.ResolveDropLootPiece(new(DropFactor: 1, DropHit: 100, WallnutBowling: true)));
        Assert.Equal(CoinDropOutcome.None, CoinRules.ResolveDropLootPiece(new(DropFactor: 10, DropHit: 24999, WallnutBowling: true)));
    }

    [Fact]
    public void FirstCoinUpgradeCostCap_IsDataOnly_GenericAndOriginalArithmetic()
    {
        // Silver candidate (value 1), five unused mowers = 25, next slot price 75 (tier 0).
        var request = new CoinDropRequest(DropFactor: 1, DropHit: 2400, ApplyUpgradeCostCap: true,
            WalletCoins: 48, UnusedMowers: 5, NextUpgradeCost: 75);
        Assert.Equal(CoinDropOutcome.Silver, CoinRules.ResolveDropLootPiece(request with { WalletCoins = 48 })); // 49+25=74 < 75
        Assert.Equal(CoinDropOutcome.None, CoinRules.ResolveDropLootPiece(request with { WalletCoins = 49 }));     // 50+25=75 >= 75
        Assert.Equal(CoinDropOutcome.None, CoinRules.ResolveDropLootPiece(request with { WalletCoins = 48, CoinsBeingCollected = 1 }));
        Assert.Equal(CoinDropOutcome.Silver, CoinRules.ResolveDropLootPiece(request with { WalletCoins = 48, UnusedMowers = 4 }));
        // Tier 2 price 2000: diamond candidate is 100, 5*5+1800+100 = 1925 < 2000 -> allowed; +75 -> blocked.
        var diamondReq = new CoinDropRequest(DropFactor: 1, DropHit: 0, PacketUpgrades: 2, ApplyUpgradeCostCap: true,
            WalletCoins: 1800, UnusedMowers: 5, NextUpgradeCost: 2000);
        Assert.Equal(CoinDropOutcome.Diamond, CoinRules.ResolveDropLootPiece(diamondReq));
        Assert.Equal(CoinDropOutcome.None, CoinRules.ResolveDropLootPiece(diamondReq with { WalletCoins = 1875 }));
        // Default (the shipped data) is no cap: same near-threshold wallet still drops.
        Assert.Equal(CoinDropOutcome.Silver, CoinRules.ResolveDropLootPiece(request with { ApplyUpgradeCostCap = false, WalletCoins = 99999 }));
    }

    [Fact]
    public void ShippedCoinDropSwitch_DisablesOnlyFirstArea_AndOnly21HasGuaranteeData()
    {
        var data = GameDataLoader.LoadEmbedded();
        Assert.Equal(50, data.Levels.Count);
        var firstArea = Enumerable.Range(1, 10).Select(i => "1-" + i).ToArray();
        var secondArea = Enumerable.Range(1, 10).Select(i => "2-" + i).ToArray();
        var laterAreas = Enumerable.Range(3, 3).SelectMany(a => Enumerable.Range(1, 10).Select(i => a + "-" + i)).ToArray();
        foreach (var level in data.Levels)
        {
            var expected = !firstArea.Contains(level.Definition.Id);
            Assert.True(expected == level.Definition.CoinDropEnabled,
                $"level {level.Id} coinDropEnabled expected {expected} (data-driven switch, no level-id code)");
            if (level.Definition.Id == "2-1")
            {
                Assert.NotNull(level.Definition.CoinDropRule);
                Assert.Equal(5, level.Definition.CoinDropRule!.FirstCoinGuaranteeAfterWave);
                Assert.Equal(1000, level.Definition.CoinDropRule.FirstCoinForcedHit);
                Assert.False(level.Definition.CoinDropRule.FirstCoinUpgradeCostCap);
                Assert.True(level.Definition.CoinDropRule.FirstCoinBouncyArrow);
            }
            else
            {
                Assert.Null(level.Definition.CoinDropRule);
            }
        }
        // r77 original first-run threshold, expressed only in JSON: area 1 is disabled, the
        // second area stays enabled, and the 30 not-yet-implemented levels keep the default true.
        Assert.Equal(new[] { "1-1", "1-2", "1-3", "1-4", "1-5", "1-6", "1-7", "1-8", "1-9", "1-10" }, firstArea);
        Assert.Equal(new[] { "2-1", "2-2", "2-3", "2-4", "2-5", "2-6", "2-7", "2-8", "2-9", "2-10" }, secondArea);
        Assert.Equal(30, laterAreas.Length);
        foreach (var id in firstArea)
            Assert.False(data.Levels.Single(l => l.Definition.Id == id).Definition.CoinDropEnabled, $"level {id} must be disabled");
        foreach (var id in secondArea.Concat(laterAreas))
            Assert.True(data.Levels.Single(l => l.Definition.Id == id).Definition.CoinDropEnabled, $"level {id} must stay enabled");
        // The type default is still true, so a future JSON that omits the field opts in; disabling
        // is never inferred from the level id or ordinal (2-7 has no special rule at all).
        Assert.True(new LevelDefinition().CoinDropEnabled);
        Assert.Null(data.Levels.Single(l => l.Definition.Id == "2-7").Definition.CoinDropRule);
    }
}
