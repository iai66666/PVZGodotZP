using System;
using System.Collections.Generic;
using System.Linq;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>r67 store catalog + purchase rules: all original full-version shelf items/prices,
/// availability, coming-soon, sold-out, packet tiers, inventory offsets, timestamps/day ids.</summary>
public class StoreRulesR67Tests
{
    private static readonly StoreCatalog Catalog = StoreCatalog.LoadEmbedded();

    private static StoreState State(int coins = 99999, int level = 50, bool finished = true, int tiers = 0) => new()
    {
        Coins = coins,
        Level = level,
        AdventureFinished = finished,
        PacketUpgrades = tiers,
        Purchases = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase),
        Unlocks = new HashSet<string>(StringComparer.OrdinalIgnoreCase),
    };

    private static StoreItemDefinition Item(string id) =>
        Catalog.Find(id) ?? throw new InvalidOperationException("missing catalog item " + id);

    private static StoreItemStatus Status(StoreState state, string id, int today = 9000, bool full = false) =>
        StoreRules.GetStatus(Catalog, state, Item(id), today, full);

    [Fact]
    public void Catalog_HasOriginalFullVersion28Items_NoBonusMowerChocolateOrPvz()
    {
        Assert.Equal(4, Catalog.Pages.Count);
        Assert.Equal(28, Catalog.Items.Count);
        Assert.Equal(25, Catalog.Unlock.MinLevel);
        Assert.True(Catalog.Unlock.OrAdventureFinished);
        Assert.Equal(25, Catalog.Unlock.ForceOpenWhenAwardedLevel);
        Assert.Equal(1000, Catalog.PurchaseCountOffset);
        var ids = Catalog.Items.Select(i => i.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);
        Assert.Equal(28, ids.Count);
        foreach (var absent in new[] { "BONUS_LAWN_MOWER", "CHOCOLATE", "PVZ", "STORE_ITEM_BONUS_LAWN_MOWER" })
            Assert.DoesNotContain(absent, ids);
        Assert.Equal(new[]
        {
            "PACKET_UPGRADE", "POOL_CLEANER", "RAKE", "ROOF_CLEANER", "PLANT_GATLINGPEA", "PLANT_TWINSUNFLOWER", "PLANT_GLOOMSHROOM", "PLANT_CATTAIL",
            "PLANT_SPIKEROCK", "PLANT_GOLD_MAGNET", "PLANT_WINTERMELON", "PLANT_COBCANNON", "PLANT_IMITATER", "FIRSTAID",
            "POTTED_MARIGOLD_1", "POTTED_MARIGOLD_2", "POTTED_MARIGOLD_3", "GOLD_WATERINGCAN", "FERTILIZER", "BUG_SPRAY", "PHONOGRAPH", "GARDENING_GLOVE",
            "MUSHROOM_GARDEN", "AQUARIUM_GARDEN", "WHEEL_BARROW", "STINKY_THE_SNAIL", "TREE_OF_WISDOM", "TREE_FOOD",
        }, Catalog.Items.Select(i => i.Id).ToArray());
        for (var page = 0; page < 4; page++)
            Assert.Equal(page == 1 || page == 3 ? 6 : 8, Catalog.PageItems(page).Count());
    }

    [Theory]
    [InlineData("POOL_CLEANER", 100, "$1000")]
    [InlineData("RAKE", 20, "$200")]
    [InlineData("ROOF_CLEANER", 300, "$3000")]
    [InlineData("PLANT_GATLINGPEA", 500, "$5000")]
    [InlineData("PLANT_TWINSUNFLOWER", 500, "$5000")]
    [InlineData("PLANT_GLOOMSHROOM", 750, "$7500")]
    [InlineData("PLANT_CATTAIL", 1000, "$10,000")]
    [InlineData("PLANT_SPIKEROCK", 750, "$7500")]
    [InlineData("PLANT_GOLD_MAGNET", 300, "$3000")]
    [InlineData("PLANT_WINTERMELON", 1000, "$10,000")]
    [InlineData("PLANT_COBCANNON", 2000, "$20,000")]
    [InlineData("PLANT_IMITATER", 3000, "$30,000")]
    [InlineData("FIRSTAID", 200, "$2000")]
    [InlineData("POTTED_MARIGOLD_1", 250, "$2500")]
    [InlineData("POTTED_MARIGOLD_2", 250, "$2500")]
    [InlineData("POTTED_MARIGOLD_3", 250, "$2500")]
    [InlineData("GOLD_WATERINGCAN", 1000, "$10,000")]
    [InlineData("FERTILIZER", 75, "$750")]
    [InlineData("BUG_SPRAY", 100, "$1000")]
    [InlineData("PHONOGRAPH", 1500, "$15,000")]
    [InlineData("GARDENING_GLOVE", 100, "$1000")]
    [InlineData("MUSHROOM_GARDEN", 3000, "$30,000")]
    [InlineData("AQUARIUM_GARDEN", 3000, "$30,000")]
    [InlineData("WHEEL_BARROW", 20, "$200")]
    [InlineData("STINKY_THE_SNAIL", 300, "$3000")]
    [InlineData("TREE_OF_WISDOM", 1000, "$10,000")]
    [InlineData("TREE_FOOD", 250, "$2500")]
    public void Catalog_PricesMatchOriginalInternalUnits_DisplayTimesTen(string id, int internalCost, string display)
    {
        var state = State();
        var cost = StoreRules.GetCost(Catalog, state, Item(id));
        Assert.Equal(internalCost, cost);
        Assert.Equal(display, CoinRules.GetMoneyString(cost));
    }

    [Fact]
    public void PacketUpgradeCosts_DynamicTierPrices_AndDisplay()
    {
        var state = State(tiers: 0);
        for (var tier = 0; tier < 4; tier++)
        {
            state.PacketUpgrades = tier;
            var cost = StoreRules.GetCost(Catalog, state, Item("PACKET_UPGRADE"));
            Assert.Equal(CoinRules.PacketUpgradeCosts[tier], cost);
        }
        Assert.Equal(new[] { "$750", "$5000", "$20,000", "$80,000" },
            CoinRules.PacketUpgradeCosts.Select(CoinRules.GetMoneyString).ToArray());
        state.PacketUpgrades = 4;
        // StoreScreen::GetItemCost's final else returns 8000 even at the 4-tier Sold Out state.
        Assert.Equal(8000, StoreRules.GetCost(Catalog, state, Item("PACKET_UPGRADE")));
        Assert.Equal("$80,000", CoinRules.GetMoneyString(StoreRules.GetCost(Catalog, state, Item("PACKET_UPGRADE"))));
        Assert.Equal(StoreItemStatus.SoldOut, Status(state, "PACKET_UPGRADE"));
    }

    [Fact]
    public void UnlockGate_Level25OrFinished_AndAward25ForceOpen()
    {
        Assert.False(StoreRules.CanShowStoreEntry(Catalog, 1, false));
        Assert.False(StoreRules.CanShowStoreEntry(Catalog, 24, false));
        Assert.True(StoreRules.CanShowStoreEntry(Catalog, 25, false));
        Assert.True(StoreRules.CanShowStoreEntry(Catalog, 50, false));
        Assert.True(StoreRules.CanShowStoreEntry(Catalog, 1, true));
        Assert.False(StoreRules.ShouldForceOpenAfterAward(Catalog, 24));
        Assert.True(StoreRules.ShouldForceOpenAfterAward(Catalog, 25));
        Assert.False(StoreRules.ShouldForceOpenAfterAward(Catalog, 26));
        Assert.False(StoreRules.ShouldForceOpenAfterAward(Catalog, 0));
    }

    [Fact]
    public void Pages_FollowLevel42_45_AndFinishedThresholds()
    {
        var state = State(level: 25, finished: false);
        Assert.Equal(new[] { 0 }, StoreRules.GetVisiblePages(Catalog, state));
        Assert.Equal(0, StoreRules.StepVisiblePage(Catalog, state, 0, true));
        Assert.Equal(0, StoreRules.StepVisiblePage(Catalog, state, 0, false));
        state.Level = 41;
        Assert.Equal(new[] { 0 }, StoreRules.GetVisiblePages(Catalog, state));
        state.Level = 42;
        Assert.Equal(new[] { 0, 1 }, StoreRules.GetVisiblePages(Catalog, state));
        state.Level = 44;
        Assert.Equal(new[] { 0, 1 }, StoreRules.GetVisiblePages(Catalog, state));
        state.Level = 45;
        Assert.Equal(new[] { 0, 1, 2 }, StoreRules.GetVisiblePages(Catalog, state));
        state.Level = 50;
        Assert.Equal(new[] { 0, 1, 2 }, StoreRules.GetVisiblePages(Catalog, state));
        state.AdventureFinished = true;
        state.Level = 1;
        Assert.Equal(new[] { 0, 1, 2, 3 }, StoreRules.GetVisiblePages(Catalog, state));
        // Original ButtonDepress wraps Prev/Next around visible pages only.
        Assert.Equal(1, StoreRules.StepVisiblePage(Catalog, state, 0, true));
        Assert.Equal(2, StoreRules.StepVisiblePage(Catalog, state, 1, true));
        Assert.Equal(3, StoreRules.StepVisiblePage(Catalog, state, 2, true));
        Assert.Equal(0, StoreRules.StepVisiblePage(Catalog, state, 3, true));
        Assert.Equal(3, StoreRules.StepVisiblePage(Catalog, state, 0, false));
        Assert.Equal(0, StoreRules.StepVisiblePage(Catalog, state, 1, false));
        state.AdventureFinished = false;
        state.Level = 42;
        Assert.Equal(1, StoreRules.StepVisiblePage(Catalog, state, 0, true));
        Assert.Equal(0, StoreRules.StepVisiblePage(Catalog, state, 1, true));
        Assert.Equal(1, StoreRules.StepVisiblePage(Catalog, state, 0, false));
    }

    [Fact]
    public void Availability_Level25_Level35_Level41_Finished()
    {
        var state = State(level: 25, finished: false);
        foreach (var id in new[] { "PACKET_UPGRADE", "POOL_CLEANER", "RAKE", "PLANT_GATLINGPEA", "PLANT_TWINSUNFLOWER" })
            Assert.Equal(StoreItemStatus.Available, Status(state, id));
        foreach (var id in new[] { "ROOF_CLEANER", "PLANT_GLOOMSHROOM", "PLANT_CATTAIL" })
            Assert.Equal(StoreItemStatus.Unavailable, Status(state, id));
        foreach (var item in Catalog.PageItems(1))
            Assert.Equal(StoreItemStatus.Unavailable, Status(state, item.Id));

        state.Level = 35;
        Assert.Equal(StoreItemStatus.Available, Status(state, "PLANT_GLOOMSHROOM"));
        Assert.Equal(StoreItemStatus.Available, Status(state, "PLANT_CATTAIL"));
        Assert.Equal(StoreItemStatus.Unavailable, Status(state, "ROOF_CLEANER"));
        Assert.Equal(StoreItemStatus.Unavailable, Status(state, "PLANT_SPIKEROCK"));
        Assert.Equal(StoreItemStatus.Unavailable, Status(state, "PLANT_GOLD_MAGNET"));

        state.Level = 41;
        Assert.Equal(StoreItemStatus.Available, Status(state, "PLANT_SPIKEROCK"));
        Assert.Equal(StoreItemStatus.Available, Status(state, "PLANT_GOLD_MAGNET"));
        Assert.Equal(StoreItemStatus.Unavailable, Status(state, "PLANT_WINTERMELON"));
        Assert.Equal(StoreItemStatus.Unavailable, Status(state, "PLANT_COBCANNON"));
        Assert.Equal(StoreItemStatus.Unavailable, Status(state, "PLANT_IMITATER"));
        Assert.Equal(StoreItemStatus.Unavailable, Status(state, "FIRSTAID"));
        Assert.Equal(StoreItemStatus.Unavailable, Status(state, "ROOF_CLEANER"));

        state.Level = 42;
        Assert.Equal(StoreItemStatus.Available, Status(state, "ROOF_CLEANER"));

        state.AdventureFinished = true;
        state.Level = 1;
        foreach (var item in Catalog.Items)
            Assert.NotEqual(StoreItemStatus.Unavailable, Status(state, item.Id));
        Assert.Equal(StoreItemStatus.ComingSoon, Status(state, "WHEEL_BARROW"));
        Assert.Equal(StoreItemStatus.ComingSoon, Status(state, "TREE_FOOD"));
        Assert.Equal(StoreItemStatus.Available, Status(state, "POTTED_MARIGOLD_1"));
        Assert.Equal(StoreItemStatus.Available, Status(state, "POTTED_MARIGOLD_2"));
        Assert.Equal(StoreItemStatus.Available, Status(state, "POTTED_MARIGOLD_3"));
    }

    [Fact]
    public void PottedMarigolds_AreComingSoon_UntilAdventureFinished_ButVisibleOnPage2()
    {
        var state = State(level: 45, finished: false);
        Assert.Equal(new[] { 0, 1, 2 }, StoreRules.GetVisiblePages(Catalog, state));
        Assert.Equal(StoreItemStatus.ComingSoon, Status(state, "POTTED_MARIGOLD_1"));
        Assert.Equal(StoreItemStatus.ComingSoon, Status(state, "POTTED_MARIGOLD_2"));
        Assert.Equal(StoreItemStatus.ComingSoon, Status(state, "POTTED_MARIGOLD_3"));
        var result = StoreRules.ApplyPurchase(Catalog, state, "POTTED_MARIGOLD_1", 1790000000, 9000);
        Assert.Equal(StorePurchaseOutcome.ComingSoon, result.Outcome);
        Assert.Equal(99999, state.Coins);
        Assert.Equal(StoreItemStatus.Available, Status(state, "GOLD_WATERINGCAN"));
        Assert.Equal(StoreItemStatus.Available, Status(state, "FERTILIZER"));
    }

    [Fact]
    public void PacketUpgrade_FourTiersThenSoldOut_DeductsExactlyEachTime()
    {
        var state = State(coins: 20000, tiers: 0);
        var expectedCosts = new[] { 75, 500, 2000, 8000 };
        for (var i = 0; i < 4; i++)
        {
            var result = StoreRules.ApplyPurchase(Catalog, state, "PACKET_UPGRADE", 0, 9000);
            Assert.Equal(StorePurchaseOutcome.Purchased, result.Outcome);
            Assert.Equal(expectedCosts[i], result.Cost);
            Assert.Equal(i + 1, result.NewPacketUpgradeTier);
            Assert.Equal(i + 1, state.PacketUpgrades);
            Assert.Equal(20000 - expectedCosts.Take(i + 1).Sum(), state.Coins);
            Assert.Equal(i + 8, StoreRules.GetPacketUpgradeSlotLabel(state));
        }
        Assert.Equal(StoreItemStatus.SoldOut, Status(state, "PACKET_UPGRADE"));
        var fifth = StoreRules.ApplyPurchase(Catalog, state, "PACKET_UPGRADE", 0, 9000);
        Assert.Equal(StorePurchaseOutcome.SoldOut, fifth.Outcome);
        Assert.Equal(4, state.PacketUpgrades);
        Assert.Equal(9425, state.Coins);
        // zero balance edge: 75 exactly suffices, 74 never goes negative
        var poor = State(coins: 74, level: 25, finished: false);
        var declined = StoreRules.ApplyPurchase(Catalog, poor, "PACKET_UPGRADE", 0, 9000);
        Assert.Equal(StorePurchaseOutcome.NotEnoughCoins, declined.Outcome);
        Assert.Equal(74, poor.Coins);
        Assert.Equal(0, poor.PacketUpgrades);
        poor.Coins = 75;
        Assert.True(StoreRules.ApplyPurchase(Catalog, poor, "PACKET_UPGRADE", 0, 9000).Success);
        Assert.Equal(0, poor.Coins);
        Assert.Equal(1, poor.PacketUpgrades);
    }

    [Fact]
    public void Rake_SetsThreeCharges_SoldOutWhileAnyRemain_ReBuyWhenZero()
    {
        var state = State(coins: 100, level: 25, finished: false);
        var result = StoreRules.ApplyPurchase(Catalog, state, "RAKE", 0, 9000);
        Assert.Equal(StorePurchaseOutcome.Purchased, result.Outcome);
        Assert.Equal(3, result.StoredValue);
        Assert.Equal(3, state.Purchases["RAKE"]);
        Assert.Equal(80, state.Coins);
        Assert.Equal(StoreItemStatus.SoldOut, Status(state, "RAKE"));
        Assert.Equal(StorePurchaseOutcome.SoldOut, StoreRules.ApplyPurchase(Catalog, state, "RAKE", 0, 9000).Outcome);
        Assert.Equal(80, state.Coins);
        state.Purchases["RAKE"] = 2;
        Assert.Equal(StoreItemStatus.SoldOut, Status(state, "RAKE"));
        state.Purchases["RAKE"] = 1;
        Assert.Equal(StoreItemStatus.SoldOut, Status(state, "RAKE"));
        state.Purchases["RAKE"] = 0;
        Assert.Equal(StoreItemStatus.Available, Status(state, "RAKE"));
        Assert.True(StoreRules.ApplyPurchase(Catalog, state, "RAKE", 0, 9000).Success);
        Assert.Equal(3, state.Purchases["RAKE"]);
        Assert.Equal(60, state.Coins);
    }

    [Theory]
    [InlineData("FERTILIZER", 75)]
    [InlineData("BUG_SPRAY", 100)]
    public void FertilizerAndBugSpray_OffsetInventory_FourPurchasesMaxThenSoldOut(string id, int cost)
    {
        var state = State(coins: 1000, level: 45, finished: false);
        for (var i = 1; i <= 4; i++)
        {
            Assert.Equal(StoreItemStatus.Available, Status(state, id));
            var result = StoreRules.ApplyPurchase(Catalog, state, id, 0, 9000);
            Assert.Equal(StorePurchaseOutcome.Purchased, result.Outcome);
            Assert.Equal(cost, result.Cost);
            Assert.Equal(1000 + 5 * i, result.StoredValue);
            Assert.Equal(1000 + 5 * i, state.Purchases[id]);
        }
        Assert.Equal(StoreItemStatus.SoldOut, Status(state, id));
        var blocked = StoreRules.ApplyPurchase(Catalog, state, id, 0, 9000);
        Assert.Equal(StorePurchaseOutcome.SoldOut, blocked.Outcome);
        Assert.Equal(1000 - 4 * cost, state.Coins);
        Assert.Equal(1020, state.Purchases[id]);
        // The threshold is strictly >1015: 1015 is still purchasable and becomes 1020.
        state.Purchases[id] = 1015;
        Assert.Equal(StoreItemStatus.Available, Status(state, id));
        Assert.True(StoreRules.ApplyPurchase(Catalog, state, id, 0, 9000).Success);
        Assert.Equal(1020, state.Purchases[id]);
        // below the offset resets to exactly 1000 first
        state.Purchases[id] = 999;
        Assert.True(StoreRules.ApplyPurchase(Catalog, state, id, 0, 9000).Success);
        Assert.Equal(1005, state.Purchases[id]);
        state.Purchases[id] = 1003;
        Assert.True(StoreRules.ApplyPurchase(Catalog, state, id, 0, 9000).Success);
        Assert.Equal(1008, state.Purchases[id]);
    }

    [Fact]
    public void TreeOfWisdom_AsksVisitTree_TreeFoodRequiresOwnedTreeAndOffsetStock()
    {
        var state = State(coins: 5000);
        Assert.Equal(StoreItemStatus.ComingSoon, Status(state, "TREE_FOOD"));
        var tree = StoreRules.ApplyPurchase(Catalog, state, "TREE_OF_WISDOM", 0, 9000);
        Assert.Equal(StorePurchaseOutcome.Purchased, tree.Outcome);
        Assert.True(tree.AsksVisitTree);
        Assert.Equal(1, state.Purchases["TREE_OF_WISDOM"]);
        Assert.Equal(4000, state.Coins);
        Assert.Equal(StoreItemStatus.SoldOut, Status(state, "TREE_OF_WISDOM"));
        // Same source quirk: without the post-visit CutScene TreeFood value (1000+5) it stays Coming Soon.
        Assert.Equal(StoreItemStatus.ComingSoon, Status(state, "TREE_FOOD"));
        Assert.Equal(StorePurchaseOutcome.ComingSoon, StoreRules.ApplyPurchase(Catalog, state, "TREE_FOOD", 0, 9000).Outcome);
        state.Purchases["TREE_FOOD"] = 1000; // fixture equivalent of the tree-visit cutscene stock
        Assert.Equal(StoreItemStatus.Available, Status(state, "TREE_FOOD"));
        for (var i = 1; i <= 10; i++)
        {
            var result = StoreRules.ApplyPurchase(Catalog, state, "TREE_FOOD", 0, 9000);
            Assert.True(result.Success);
            Assert.Equal(250, result.Cost);
            Assert.Equal(1000 + i, state.Purchases["TREE_FOOD"]);
        }
        Assert.Equal(StoreItemStatus.SoldOut, Status(state, "TREE_FOOD"));
        Assert.Equal(StorePurchaseOutcome.SoldOut, StoreRules.ApplyPurchase(Catalog, state, "TREE_FOOD", 0, 9000).Outcome);
        Assert.Equal(1000, state.Purchases["TREE_FOOD"] - 10);
        state = State();
        state.Purchases["TREE_FOOD"] = 999;
        Assert.Equal(StoreItemStatus.ComingSoon, Status(state, "TREE_FOOD"));
    }

    [Fact]
    public void Stinky_StoresUnixSeconds_ZeroBecomesOne_AndIsPermanent()
    {
        var state = State(coins: 1000);
        Assert.Equal(StoreItemStatus.Available, Status(state, "STINKY_THE_SNAIL"));
        var result = StoreRules.ApplyPurchase(Catalog, state, "STINKY_THE_SNAIL", 1790000000, 9000);
        Assert.True(result.Success);
        Assert.Equal(300, result.Cost);
        Assert.Equal(1790000000, result.StoredValue);
        Assert.Equal(1790000000, state.Purchases["STINKY_THE_SNAIL"]);
        Assert.Equal(StoreItemStatus.SoldOut, Status(state, "STINKY_THE_SNAIL"));
        Assert.Equal(StorePurchaseOutcome.SoldOut, StoreRules.ApplyPurchase(Catalog, state, "STINKY_THE_SNAIL", 1790000001, 9000).Outcome);
        Assert.Equal(1790000000, state.Purchases["STINKY_THE_SNAIL"]);
        var zero = State(coins: 300);
        var zeroResult = StoreRules.ApplyPurchase(Catalog, zero, "STINKY_THE_SNAIL", 0, 9000);
        Assert.Equal(1, zeroResult.StoredValue);
        Assert.Equal(0, zero.Coins);
    }

    [Fact]
    public void PottedMarigold_ThreeIndependentDailySlots_LocalDayNumber_SoldOutSameDayAndNextDayAvailable()
    {
        var state = State(coins: 2000, level: 50, finished: true);
        Assert.Equal(9000, StoreRules.DaysSince2000(new DateTime(2024, 8, 22)));
        var first = StoreRules.ApplyPurchase(Catalog, state, "POTTED_MARIGOLD_1", 0, 9000);
        Assert.True(first.Success);
        Assert.Equal(250, first.Cost);
        Assert.Equal(9000, first.StoredValue);
        Assert.Equal(9000, state.Purchases["POTTED_MARIGOLD_1"]);
        Assert.Equal(StoreItemStatus.SoldOut, Status(state, "POTTED_MARIGOLD_1", 9000));
        Assert.Equal(StoreItemStatus.Available, Status(state, "POTTED_MARIGOLD_2", 9000));
        Assert.Equal(StoreItemStatus.Available, Status(state, "POTTED_MARIGOLD_3", 9000));
        Assert.Equal(StorePurchaseOutcome.SoldOut, StoreRules.ApplyPurchase(Catalog, state, "POTTED_MARIGOLD_1", 0, 9000).Outcome);
        Assert.Equal(StorePurchaseOutcome.Purchased, StoreRules.ApplyPurchase(Catalog, state, "POTTED_MARIGOLD_2", 0, 9000).Outcome);
        Assert.Equal(StorePurchaseOutcome.Purchased, StoreRules.ApplyPurchase(Catalog, state, "POTTED_MARIGOLD_3", 0, 9000).Outcome);
        Assert.Equal(1250, state.Coins);
        // Next local day: each slot reopens independently and stores the new day ordinal.
        Assert.Equal(StoreItemStatus.Available, Status(state, "POTTED_MARIGOLD_1", 9001));
        Assert.Equal(StoreItemStatus.Available, Status(state, "POTTED_MARIGOLD_2", 9001));
        Assert.Equal(StoreItemStatus.Available, Status(state, "POTTED_MARIGOLD_3", 9001));
        Assert.Equal(StorePurchaseOutcome.Purchased, StoreRules.ApplyPurchase(Catalog, state, "POTTED_MARIGOLD_1", 0, 9001).Outcome);
        Assert.Equal(9001, state.Purchases["POTTED_MARIGOLD_1"]);
        Assert.Equal(9000, state.Purchases["POTTED_MARIGOLD_2"]);
        // A full Zen Garden blocks all three daily slots.
        foreach (var id in new[] { "POTTED_MARIGOLD_1", "POTTED_MARIGOLD_2", "POTTED_MARIGOLD_3" })
            Assert.Equal(StoreItemStatus.SoldOut, Status(state, id, 9002, full: true));
        Assert.Equal(StorePurchaseOutcome.SoldOut,
            StoreRules.ApplyPurchase(Catalog, state, "POTTED_MARIGOLD_3", 0, 9002, zenGardenFull: true).Outcome);
    }

    [Fact]
    public void GardenOwnership_UnlocksWheelBarrow_ComingSoon()
    {
        foreach (var garden in new[] { "MUSHROOM_GARDEN", "AQUARIUM_GARDEN" })
        {
            var state = State(coins: 9000);
            Assert.Equal(StoreItemStatus.ComingSoon, Status(state, "WHEEL_BARROW"));
            Assert.Equal(StorePurchaseOutcome.ComingSoon, StoreRules.ApplyPurchase(Catalog, state, "WHEEL_BARROW", 0, 9000).Outcome);
            Assert.Equal(StoreItemStatus.Available, Status(state, garden));
            var result = StoreRules.ApplyPurchase(Catalog, state, garden, 0, 9000);
            Assert.True(result.Success);
            Assert.Equal(3000, result.Cost);
            Assert.Equal(1, state.Purchases[garden]);
            Assert.Equal(StoreItemStatus.Available, Status(state, "WHEEL_BARROW"));
            Assert.True(StoreRules.ApplyPurchase(Catalog, state, "WHEEL_BARROW", 0, 9000).Success);
            Assert.Equal(1, state.Purchases["WHEEL_BARROW"]);
            Assert.Equal(StoreItemStatus.SoldOut, Status(state, "WHEEL_BARROW"));
            // Still sold out even though the coming-soon condition is now met.
            Assert.Equal(5980, state.Coins);
        }
    }

    [Fact]
    public void PlantPurchases_StoreOneAndAddUnlockToken_NoDoubleChargeWhenSoldOut()
    {
        var state = State(coins: 100000);
        foreach (var item in Catalog.Items.Where(i => i.Kind == StoreItemKind.Plant))
        {
            var before = state.Coins;
            var result = StoreRules.ApplyPurchase(Catalog, state, item.Id, 0, 9000);
            Assert.True(result.Success, item.Id);
            Assert.Equal(item.Cost, result.Cost);
            Assert.Equal(item.PlantId, result.UnlockedPlantId);
            Assert.Equal(1, state.Purchases[item.Id]);
            Assert.Contains(item.PlantId, state.Unlocks);
            Assert.Equal(before - item.Cost, state.Coins);
            Assert.Equal(StoreItemStatus.SoldOut, Status(state, item.Id));
            var again = StoreRules.ApplyPurchase(Catalog, state, item.Id, 0, 9000);
            Assert.Equal(StorePurchaseOutcome.SoldOut, again.Outcome);
            Assert.Equal(before - item.Cost, state.Coins);
        }
        Assert.Equal(9, Catalog.Items.Count(i => i.Kind == StoreItemKind.Plant));
        Assert.Equal(9, state.Unlocks.Count);
    }

    [Fact]
    public void EveryCatalogItem_CanBeBought_FromAPurchasableFixtureState_ThenCostsOnce()
    {
        foreach (var item in Catalog.Items)
        {
            var state = State(coins: 99999);
            if (item.Id == "TREE_FOOD")
            {
                state.Purchases["TREE_OF_WISDOM"] = 1;
                state.Purchases["TREE_FOOD"] = 1000;
            }
            if (item.Id == "WHEEL_BARROW")
                state.Purchases["MUSHROOM_GARDEN"] = 1;
            Assert.Equal(StoreItemStatus.Available, StoreRules.GetStatus(Catalog, state, item, 9000));
            var cost = StoreRules.GetCost(Catalog, state, item);
            var unlocksBefore = state.Unlocks.Count;
            var result = StoreRules.ApplyPurchase(Catalog, state, item.Id, 1790000000, 9000);
            Assert.True(result.Success, item.Id);
            Assert.Equal(cost, result.Cost);
            Assert.Equal(99999 - cost, state.Coins);
            var repeatable = item.Kind is StoreItemKind.PacketUpgrade or StoreItemKind.Inventory;
            if (item.Kind == StoreItemKind.Plant)
                Assert.Equal(unlocksBefore + 1, state.Unlocks.Count);
            if (!repeatable)
            {
                Assert.False(StoreRules.CanClick(Catalog, state, item, 9000), item.Id + " must not be clickable again immediately");
                // failed re-purchase never mutates wallet/purchases/unlocks
                var snapshot = state.Clone();
                var again = StoreRules.ApplyPurchase(Catalog, state, item.Id, 1790000001, 9000);
                Assert.NotEqual(StorePurchaseOutcome.Purchased, again.Outcome);
                Assert.Equal(snapshot.Coins, state.Coins);
                Assert.Equal(snapshot.GetOwned(item.Id), state.GetOwned(item.Id));
                Assert.Equal(snapshot.Unlocks.Count, state.Unlocks.Count);
                Assert.Equal(snapshot.PacketUpgrades, state.PacketUpgrades);
            }
            else
            {
                Assert.True(StoreRules.CanClick(Catalog, state, item, 9000), item.Id + " stays purchasable until its limit");
            }
        }
    }

    [Fact]
    public void AtomicFailures_DoNotChangeWalletOrInventory_AndUnknownIdIsInvalid()
    {
        var state = State(coins: 10, level: 1, finished: false);
        var before = state.Clone();
        foreach (var id in new[] { "NO_SUCH_ITEM", "ROOF_CLEANER", "PLANT_WINTERMELON", "WHEEL_BARROW", "TREE_FOOD" })
        {
            var result = StoreRules.ApplyPurchase(Catalog, state, id, 1790000000, 9000);
            Assert.NotEqual(StorePurchaseOutcome.Purchased, result.Outcome);
            Assert.Equal(before.Coins, state.Coins);
            Assert.Equal(0, state.Purchases.Count);
            Assert.Equal(0, state.Unlocks.Count);
        }
        var poor = StoreRules.ApplyPurchase(Catalog, state, "PLANT_GATLINGPEA", 0, 9000);
        Assert.Equal(StorePurchaseOutcome.NotEnoughCoins, poor.Outcome);
        Assert.Equal(10, state.Coins);
        Assert.Equal(0, state.Purchases.Count);
        Assert.Equal(StoreItemStatus.Invalid, StoreRules.GetStatus(Catalog, state, null, 9000));
        Assert.Equal(StorePurchaseOutcome.InvalidItem, StoreRules.ApplyPurchase(Catalog, state, "NO_SUCH_ITEM", 0, 9000).Outcome);
    }

    [Fact]
    public void Clone_IsDeep_AndPacketUpgradeStateIsTheSameObjectPersistedFields()
    {
        var state = State(coins: 1000, level: 25, finished: false);
        state.Purchases["RAKE"] = 2;
        var copy = state.Clone();
        copy.Purchases["RAKE"] = 1;
        copy.PacketUpgrades = 2;
        copy.Coins = 5;
        Assert.Equal(2, state.Purchases["RAKE"]);
        Assert.Equal(0, state.PacketUpgrades);
        Assert.Equal(1000, state.Coins);
    }
}