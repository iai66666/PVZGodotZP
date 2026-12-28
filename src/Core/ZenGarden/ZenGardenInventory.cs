using System;
using System.Collections.Generic;
using PVZGodotZP.Core;

namespace PVZGodotZP.Core.ZenGarden;

/// <summary>Canonical ids from store.json / original StoreItem enum used by Zen rules.</summary>
public static class ZenStoreIds
{
    public const string Chocolate = "CHOCOLATE";
    public const string Fertilizer = "FERTILIZER";
    public const string BugSpray = "BUG_SPRAY";
    public const string Phonograph = "PHONOGRAPH";
    public const string GoldWateringCan = "GOLD_WATERINGCAN";
    public const string GardeningGlove = "GARDENING_GLOVE";
    public const string WheelBarrow = "WHEEL_BARROW";
    public const string StinkyTheSnail = "STINKY_THE_SNAIL";
    public const string MushroomGarden = "MUSHROOM_GARDEN";
    public const string AquariumGarden = "AQUARIUM_GARDEN";
    public const string TreeOfWisdom = "TREE_OF_WISDOM";
    public const string TreeFood = "TREE_FOOD";
    public const string PottedMarigold1 = "POTTED_MARIGOLD_1";
    public const string PottedMarigold2 = "POTTED_MARIGOLD_2";
    public const string PottedMarigold3 = "POTTED_MARIGOLD_3";
    public const int PurchaseCountOffset = 1000;

    /// <summary>Stable ChallengeRecords key for Tree of Wisdom (same spelling as the store id).</summary>
    public const string TreeOfWisdomRecordKey = TreeOfWisdom;

    public static int GetRaw(IReadOnlyDictionary<string, int>? purchases, string id)
    {
        if (purchases == null || string.IsNullOrEmpty(id)) return 0;
        if (purchases.TryGetValue(id, out var direct)) return direct;
        foreach (var pair in purchases)
            if (string.Equals(pair.Key, id, StringComparison.OrdinalIgnoreCase)) return pair.Value;
        return 0;
    }

    public static void SetRaw(IDictionary<string, int> purchases, string id, int value)
    {
        string? existing = null;
        foreach (var key in purchases.Keys)
            if (string.Equals(key, id, StringComparison.OrdinalIgnoreCase)) { existing = key; break; }
        purchases[existing ?? id] = value;
    }
}

/// <summary>
/// Read-only interpretation of StorePurchases. No second inventory model exists: raw values
/// remain 1000+N for consumables, local days-since-2000 for day slots, unix seconds for Stinky,
/// and nonzero ownership for permanents.
/// </summary>
public sealed class ZenInventoryView
{
    public int ChocolateRaw { get; init; }
    public int FertilizerRaw { get; init; }
    public int BugSprayRaw { get; init; }
    public int TreeFoodRaw { get; init; }
    public int PhonographRaw { get; init; }
    public int GoldWateringCanRaw { get; init; }
    public int GardeningGloveRaw { get; init; }
    public int WheelBarrowRaw { get; init; }
    public int StinkyRaw { get; init; }
    public int MushroomGardenRaw { get; init; }
    public int AquariumGardenRaw { get; init; }
    public int TreeOfWisdomRaw { get; init; }

    /// <summary>Clamp v-1000 to 0..10 for the chocolate drop/display rule; never write this back.</summary>
    public int ChocolateCount => (int)Math.Clamp((long)ChocolateRaw - ZenStoreIds.PurchaseCountOffset, 0, 10);
    public int ChocolateCharges => Math.Max(0, ChocolateRaw - ZenStoreIds.PurchaseCountOffset);
    public int FertilizerCharges => Math.Max(0, (int)Math.Clamp((long)FertilizerRaw - ZenStoreIds.PurchaseCountOffset, 0, int.MaxValue));
    public int BugSprayCharges => Math.Max(0, (int)Math.Clamp((long)BugSprayRaw - ZenStoreIds.PurchaseCountOffset, 0, int.MaxValue));
    public int TreeFoodCharges => Math.Max(0, (int)Math.Clamp((long)TreeFoodRaw - ZenStoreIds.PurchaseCountOffset, 0, int.MaxValue));

    public bool HasChocolate => ChocolateRaw > 0;
    public bool CanPickChocolate => ChocolateRaw > ZenStoreIds.PurchaseCountOffset;
    public bool HasFertilizer => FertilizerRaw > 0;
    public bool CanPickFertilizer => FertilizerRaw > ZenStoreIds.PurchaseCountOffset;
    public bool HasBugSpray => BugSprayRaw > 0;
    public bool CanPickBugSpray => BugSprayRaw > ZenStoreIds.PurchaseCountOffset;
    public bool HasPhonograph => PhonographRaw > 0;
    public bool HasTreeFood => TreeFoodRaw > 0;
    public bool HasGoldWateringCan => GoldWateringCanRaw != 0;
    public bool HasGardeningGlove => GardeningGloveRaw > 0;
    public bool HasWheelBarrow => WheelBarrowRaw > 0;
    public bool HasStinky => StinkyRaw != 0;
    public bool OwnsMushroomGarden => MushroomGardenRaw != 0;
    public bool OwnsAquariumGarden => AquariumGardenRaw != 0;
    public bool OwnsTreeOfWisdom => TreeOfWisdomRaw != 0;
    public bool OwnsAnyNextGarden => OwnsMushroomGarden || OwnsAquariumGarden || OwnsTreeOfWisdom;

    public static ZenInventoryView Read(IReadOnlyDictionary<string, int>? purchases) => new()
    {
        ChocolateRaw = ZenStoreIds.GetRaw(purchases, ZenStoreIds.Chocolate),
        FertilizerRaw = ZenStoreIds.GetRaw(purchases, ZenStoreIds.Fertilizer),
        BugSprayRaw = ZenStoreIds.GetRaw(purchases, ZenStoreIds.BugSpray),
        TreeFoodRaw = ZenStoreIds.GetRaw(purchases, ZenStoreIds.TreeFood),
        PhonographRaw = ZenStoreIds.GetRaw(purchases, ZenStoreIds.Phonograph),
        GoldWateringCanRaw = ZenStoreIds.GetRaw(purchases, ZenStoreIds.GoldWateringCan),
        GardeningGloveRaw = ZenStoreIds.GetRaw(purchases, ZenStoreIds.GardeningGlove),
        WheelBarrowRaw = ZenStoreIds.GetRaw(purchases, ZenStoreIds.WheelBarrow),
        StinkyRaw = ZenStoreIds.GetRaw(purchases, ZenStoreIds.StinkyTheSnail),
        MushroomGardenRaw = ZenStoreIds.GetRaw(purchases, ZenStoreIds.MushroomGarden),
        AquariumGardenRaw = ZenStoreIds.GetRaw(purchases, ZenStoreIds.AquariumGarden),
        TreeOfWisdomRaw = ZenStoreIds.GetRaw(purchases, ZenStoreIds.TreeOfWisdom),
    };
}

/// <summary>Coin::Collect chocolate branch (Coin.cpp:1123-1150), without wallet or audio.</summary>
public static class ZenInventoryRules
{
    public const string FoundChocolateAdviceKey = "ADVICE_FOUND_CHOCOLATE";

    public static ZenChocolateAddResult AddChocolate(IDictionary<string, int> purchases)
    {
        ArgumentNullException.ThrowIfNull(purchases);
        var before = 0;
        foreach (var pair in purchases)
            if (string.Equals(pair.Key, ZenStoreIds.Chocolate, StringComparison.OrdinalIgnoreCase)) { before = pair.Value; break; }
        if (before < ZenStoreIds.PurchaseCountOffset)
        {
            ZenStoreIds.SetRaw(purchases, ZenStoreIds.Chocolate, ZenStoreIds.PurchaseCountOffset + 1);
            return new ZenChocolateAddResult(before, ZenStoreIds.PurchaseCountOffset + 1, true);
        }
        var after = before >= int.MaxValue ? int.MaxValue : before + 1;
        ZenStoreIds.SetRaw(purchases, ZenStoreIds.Chocolate, after);
        return new ZenChocolateAddResult(before, after, false);
    }
}

public sealed record ZenChocolateAddResult(int RawBefore, int RawAfter, bool ShowsAdvice)
{
    public string? AdviceKey => ShowsAdvice ? ZenInventoryRules.FoundChocolateAdviceKey : null;
}

public enum ZenTool
{
    WateringCan,
    Fertilizer,
    BugSpray,
    Phonograph,
    Chocolate,
    GardeningGlove,
    MoneySign,
    WheelBarrow,
    NextGarden,
    TreeFood,
}

public enum ZenToolPickUpOutcome
{
    NotAvailable,
    Allowed,
    Buzzer,
}

/// <summary>
/// Pure availability/pick-up gates from Board::CanUseGameObject and PickUpTool. Two different
/// thresholds are intentional: CanUse checks raw &gt; 0 (so a depleted 1000 bag still draws dim),
/// while actually picking fertilizer/bug spray/chocolate requires raw &gt; 1000 (the 1000 offset).
/// </summary>
public static class ZenGardenTools
{
    public static bool CanUse(ZenTool tool, IReadOnlyDictionary<string, int>? purchases, bool adventureFinished, bool treeOfWisdom = false)
    {
        if (treeOfWisdom) return tool is ZenTool.TreeFood or ZenTool.NextGarden;
        var inv = ZenInventoryView.Read(purchases);
        return tool switch
        {
            ZenTool.WateringCan => true,
            ZenTool.NextGarden => inv.OwnsAnyNextGarden,
            ZenTool.Fertilizer => inv.HasFertilizer,
            ZenTool.BugSpray => inv.HasBugSpray,
            ZenTool.Phonograph => inv.HasPhonograph,
            ZenTool.Chocolate => inv.HasChocolate,
            ZenTool.WheelBarrow => inv.HasWheelBarrow,
            ZenTool.GardeningGlove => inv.HasGardeningGlove,
            ZenTool.MoneySign => adventureFinished,
            ZenTool.TreeFood => false,
            _ => false,
        };
    }

    public static ZenToolPickUpOutcome GetPickUpOutcome(ZenTool tool, IReadOnlyDictionary<string, int>? purchases, bool adventureFinished, bool treeOfWisdom = false)
    {
        var inv = ZenInventoryView.Read(purchases);
        if (treeOfWisdom)
        {
            if (tool != ZenTool.TreeFood) return ZenToolPickUpOutcome.NotAvailable;
            return inv.TreeFoodRaw > ZenStoreIds.PurchaseCountOffset ? ZenToolPickUpOutcome.Allowed : ZenToolPickUpOutcome.Buzzer;
        }
        switch (tool)
        {
            case ZenTool.WateringCan: return ZenToolPickUpOutcome.Allowed;
            case ZenTool.Fertilizer: return inv.CanPickFertilizer ? ZenToolPickUpOutcome.Allowed : ZenToolPickUpOutcome.Buzzer;
            case ZenTool.BugSpray: return inv.CanPickBugSpray ? ZenToolPickUpOutcome.Allowed : ZenToolPickUpOutcome.Buzzer;
            case ZenTool.Chocolate: return inv.CanPickChocolate ? ZenToolPickUpOutcome.Allowed : ZenToolPickUpOutcome.Buzzer;
            case ZenTool.Phonograph: return inv.HasPhonograph ? ZenToolPickUpOutcome.Allowed : ZenToolPickUpOutcome.NotAvailable;
            case ZenTool.GardeningGlove: return inv.HasGardeningGlove ? ZenToolPickUpOutcome.Allowed : ZenToolPickUpOutcome.NotAvailable;
            case ZenTool.MoneySign: return adventureFinished ? ZenToolPickUpOutcome.Allowed : ZenToolPickUpOutcome.NotAvailable;
            case ZenTool.WheelBarrow: return inv.HasWheelBarrow ? ZenToolPickUpOutcome.Allowed : ZenToolPickUpOutcome.NotAvailable;
            case ZenTool.NextGarden: return inv.OwnsAnyNextGarden ? ZenToolPickUpOutcome.Allowed : ZenToolPickUpOutcome.NotAvailable;
            default: return ZenToolPickUpOutcome.NotAvailable;
        }
    }

    public static bool CanPickUp(ZenTool tool, IReadOnlyDictionary<string, int>? purchases, bool adventureFinished, bool treeOfWisdom = false) =>
        GetPickUpOutcome(tool, purchases, adventureFinished, treeOfWisdom) == ZenToolPickUpOutcome.Allowed;
}

public readonly record struct ZenGardenRouteDecision(GardenKind NextGarden, bool GoToTree);

/// <summary>ZenGarden::GotoNextGarden target cycle from Z:1815-1875; it never mutates purchases.</summary>
public static class ZenGardenRoute
{
    public static ZenGardenRouteDecision Next(GardenKind current, IReadOnlyDictionary<string, int>? purchases)
    {
        var inv = ZenInventoryView.Read(purchases);
        if (current == GardenKind.Main)
        {
            if (inv.OwnsMushroomGarden) return new(GardenKind.Mushroom, false);
            if (inv.OwnsAquariumGarden) return new(GardenKind.Aquarium, false);
            if (inv.OwnsTreeOfWisdom) return new(GardenKind.Main, true);
            return new(GardenKind.Main, false);
        }
        if (current == GardenKind.Mushroom)
        {
            if (inv.OwnsAquariumGarden) return new(GardenKind.Aquarium, false);
            if (inv.OwnsTreeOfWisdom) return new(GardenKind.Mushroom, true);
            return new(GardenKind.Main, false);
        }
        if (current == GardenKind.Aquarium)
        {
            if (inv.OwnsTreeOfWisdom) return new(GardenKind.Aquarium, true);
            return new(GardenKind.Main, false);
        }
        return new(GardenKind.Main, false);
    }
}
