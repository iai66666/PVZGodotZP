using PVZGodotZP.Data;

namespace PVZGodotZP.Core;

/// <summary>Mutable store view of one player profile. Pure C# so every rule is Core-testable.</summary>
public sealed class StoreState
{
    /// <summary>Internal wallet units (display = GetMoneyString => x10).</summary>
    public int Coins { get; set; }
    public int Level { get; set; } = 1;
    public bool AdventureFinished { get; set; }
    /// <summary>UserProfile.Purchases: owned extra-seed-slot tiers 0..4.</summary>
    public int PacketUpgrades { get; set; }
    /// <summary>UserProfile.StorePurchases: original mPurchases[] values keyed by catalog item id.</summary>
    public Dictionary<string, int> Purchases { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    /// <summary>UserProfile.Unlocks: plant ids / capability tokens.</summary>
    public HashSet<string> Unlocks { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    public int GetOwned(string? itemId)
    {
        if (string.IsNullOrWhiteSpace(itemId))
            return 0;
        if (string.Equals(itemId, StoreRules.PacketUpgradeId, StringComparison.OrdinalIgnoreCase))
            return PacketUpgrades;
        return Purchases.TryGetValue(itemId, out var value) ? value : 0;
    }

    public StoreState Clone() => new()
    {
        Coins = Coins,
        Level = Level,
        AdventureFinished = AdventureFinished,
        PacketUpgrades = PacketUpgrades,
        Purchases = new Dictionary<string, int>(Purchases, StringComparer.OrdinalIgnoreCase),
        Unlocks = new HashSet<string>(Unlocks, StringComparer.OrdinalIgnoreCase),
    };
}

public enum StoreItemStatus
{
    Invalid,
    /// <summary>IsItemUnavailable: hidden entirely (no icon, no price tag).</summary>
    Unavailable,
    /// <summary>IsComingSoon: icon + price tag + red COMING SOON overlay; not purchasable.</summary>
    ComingSoon,
    /// <summary>IsItemSoldOut: icon + price tag + red SOLD OUT overlay; not purchasable.</summary>
    SoldOut,
    Available,
}

public enum StorePurchaseOutcome
{
    Purchased,
    InvalidItem,
    Unavailable,
    ComingSoon,
    SoldOut,
    NotEnoughCoins,
}

public sealed class StorePurchaseResult
{
    public StorePurchaseOutcome Outcome { get; init; }
    public string ItemId { get; init; } = string.Empty;
    public int Cost { get; init; }
    public int NewPacketUpgradeTier { get; init; } = -1;
    public string? UnlockedPlantId { get; init; }
    public int StoredValue { get; init; }
    public bool AsksVisitTree { get; init; }
    public bool Success => Outcome == StorePurchaseOutcome.Purchased;
}

/// <summary>
/// Crazy Dave's Twiddydinkies store rules. Faithful to StoreScreen.cpp / LawnApp::GetMoneyString:
///   * unlock gate: AdventureFinished || Level &gt;= 25 (finishing 3-4); award level 25 forces the first open.
///   * pages: 0 always; 1 at Level&gt;=42 or finished; 2 at Level&gt;=45 or finished; 3 only finished.
///   * prices are internal mCoins; display = CoinRules.GetMoneyString(cost) (x10, $750 etc.).
///   * IsItemUnavailable hides the slot; IsComingSoon shows red text; otherwise sold-out is checked.
///   * Buy: coins &gt;= cost then deduct exactly once and apply the item's persisted mutation.
/// All thresholds live in store.json; the code keys only on catalog ids/kinds, never on level ids.
/// </summary>
public static class StoreRules
{
    public const string PacketUpgradeId = "PACKET_UPGRADE";

    public static int GetOwned(StoreState state, string? itemId) => state.GetOwned(itemId);

    /// <summary>GetItemCost. Internal coin units. Extra slots use the shared r66 cost table.</summary>
    public static int GetCost(StoreCatalog catalog, StoreState state, StoreItemDefinition item)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(item);
        if (item.Kind == StoreItemKind.PacketUpgrade)
        {
            var next = CoinRules.GetPacketUpgradeCost(state.PacketUpgrades);
            if (next > 0)
                return next;
            // StoreScreen::GetItemCost falls through its aPurchase==0/1/2 ternary to the final
            // else 8000 once all four tiers are bought: the Sold Out shelf still displays $80,000.
            return CoinRules.PacketUpgradeCosts[^1];
        }
        return item.Cost;
    }

    public static StoreItemStatus GetStatus(StoreCatalog catalog, StoreState state, StoreItemDefinition? item,
        int todayDayNumber, bool zenGardenFull = false)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(state);
        if (item == null)
            return StoreItemStatus.Invalid;
        if (item.Availability != null && !item.Availability.Matches(state))
            return StoreItemStatus.Unavailable;
        if (item.ComingSoon != null && !item.ComingSoon.Matches(state))
            return StoreItemStatus.ComingSoon;
        if (IsSoldOut(state, item, todayDayNumber, zenGardenFull))
            return StoreItemStatus.SoldOut;
        return StoreItemStatus.Available;
    }

    private static bool IsSoldOut(StoreState state, StoreItemDefinition item, int todayDayNumber, bool zenGardenFull)
    {
        var owned = state.GetOwned(item.Id);
        switch (item.Kind)
        {
            case StoreItemKind.PacketUpgrade:
                return state.PacketUpgrades >= item.MaxTiers;
            case StoreItemKind.Rake:
                return owned != 0;
            case StoreItemKind.Inventory:
                return owned >= item.SoldOutAtOrAbove;
            case StoreItemKind.DaySlot:
                return (owned != 0 && owned == todayDayNumber) || zenGardenFull;
            default:
                return owned != 0;
        }
    }

    /// <summary>Full-version GameSelector::CanShowStore (no trial upsell flag in this build).</summary>
    public static bool CanShowStoreEntry(StoreCatalog catalog, int level, bool adventureFinished)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        var unlock = catalog.Unlock;
        if (unlock.OrAdventureFinished && adventureFinished)
            return true;
        return unlock.MinLevel > 0 && level >= unlock.MinLevel;
    }

    /// <summary>
    /// AwardScreen after-win hook: completing 3-4 awards ordinal 25 and opens the store intro
    /// (SetupForIntro(301)). Exact award ordinal match; 0 disables.
    /// </summary>
    public static bool ShouldForceOpenAfterAward(StoreCatalog catalog, int awardedLevelOrdinal)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        var target = catalog.Unlock.ForceOpenWhenAwardedLevel;
        return target > 0 && awardedLevelOrdinal == target;
    }

    private static bool IsPageShown(StoreCatalog catalog, StoreState state, int page)
    {
        var show = catalog.PageVisibility(page);
        return show != null && show.Matches(state);
    }

    public static List<int> GetVisiblePages(StoreCatalog catalog, StoreState state)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(state);
        var result = new List<int>();
        for (var page = 0; page < catalog.Pages.Count; page++)
            if (IsPageShown(catalog, state, page))
                result.Add(page);
        return result;
    }

    /// <summary>StoreScreen ButtonDepress(Prev/Next): cycles over visible pages only.</summary>
    public static int StepVisiblePage(StoreCatalog catalog, StoreState state, int currentPage, bool forward)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(state);
        var count = catalog.Pages.Count;
        if (count <= 0)
            return 0;
        var step = forward ? 1 : -1;
        for (var attempt = 1; attempt <= count; attempt++)
        {
            var candidate = ((currentPage + step * attempt) % count + count) % count;
            if (IsPageShown(catalog, state, candidate))
                return candidate;
        }
        return currentPage;
    }

    /// <summary>CanInteract item click gate: only an Available item can even open the purchase dialog.</summary>
    public static bool CanClick(StoreCatalog catalog, StoreState state, StoreItemDefinition? item,
        int todayDayNumber, bool zenGardenFull = false) =>
        GetStatus(catalog, state, item, todayDayNumber, zenGardenFull) == StoreItemStatus.Available;

    /// <summary>
    /// Apply the confirmed purchase (StoreScreen::PurchaseItem after Yes). Atomic: nothing changes
    /// on failure. Writes wallet, packet-upgrade tiers, per-item mPurchases value and plant Unlocks
    /// into the supplied state, so the caller only has to persist it afterwards.
    /// </summary>
    public static StorePurchaseResult ApplyPurchase(StoreCatalog catalog, StoreState state, string itemId,
        int nowUnixSeconds, int todayDayNumber, bool zenGardenFull = false)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(state);
        var item = catalog.Find(itemId);
        if (item == null)
            return new StorePurchaseResult { Outcome = StorePurchaseOutcome.InvalidItem, ItemId = itemId ?? string.Empty };
        var status = GetStatus(catalog, state, item, todayDayNumber, zenGardenFull);
        var outcome = status switch
        {
            StoreItemStatus.Unavailable => StorePurchaseOutcome.Unavailable,
            StoreItemStatus.ComingSoon => StorePurchaseOutcome.ComingSoon,
            StoreItemStatus.SoldOut => StorePurchaseOutcome.SoldOut,
            StoreItemStatus.Invalid => StorePurchaseOutcome.InvalidItem,
            _ => (StorePurchaseOutcome?)null,
        };
        if (outcome.HasValue)
            return new StorePurchaseResult { Outcome = outcome.Value, ItemId = item.Id };
        var cost = GetCost(catalog, state, item);
        if (state.Coins < cost)
            return new StorePurchaseResult { Outcome = StorePurchaseOutcome.NotEnoughCoins, ItemId = item.Id, Cost = cost };

        // Deduct first (PlayerInfo.AddCoins(-cost)); nothing below can fail afterwards.
        state.Coins -= cost;
        var stored = 0;
        int newTier = -1;
        string? unlockedPlant = null;
        var asksTree = false;
        switch (item.Kind)
        {
            case StoreItemKind.PacketUpgrade:
                state.PacketUpgrades = Math.Min(state.PacketUpgrades + 1, item.MaxTiers);
                newTier = state.PacketUpgrades;
                stored = newTier;
                break;
            case StoreItemKind.Rake:
                stored = item.RakeCharges;
                state.Purchases[item.Id] = stored;
                break;
            case StoreItemKind.Inventory:
            {
                var value = state.GetOwned(item.Id);
                if (value < catalog.PurchaseCountOffset)
                    value = catalog.PurchaseCountOffset;
                stored = value + item.UnitsPerPurchase;
                state.Purchases[item.Id] = stored;
                break;
            }
            case StoreItemKind.Timestamp:
                stored = Math.Max(1, nowUnixSeconds);
                state.Purchases[item.Id] = stored;
                break;
            case StoreItemKind.DaySlot:
                stored = todayDayNumber;
                state.Purchases[item.Id] = stored;
                break;
            case StoreItemKind.Plant:
                stored = 1;
                state.Purchases[item.Id] = stored;
                unlockedPlant = item.PlantId;
                state.Unlocks.Add(item.PlantId);
                break;
            case StoreItemKind.TreeOfWisdom:
                stored = 1;
                state.Purchases[item.Id] = stored;
                asksTree = true;
                break;
            default:
                stored = 1;
                state.Purchases[item.Id] = stored;
                break;
        }
        return new StorePurchaseResult
        {
            Outcome = StorePurchaseOutcome.Purchased,
            ItemId = item.Id,
            Cost = cost,
            NewPacketUpgradeTier = newTier,
            UnlockedPlantId = unlockedPlant,
            StoredValue = stored,
            AsksVisitTree = asksTree,
        };
    }

    /// <summary>Displayed "N slots" text for the packet upgrade icon: current tier + 7.</summary>
    public static int GetPacketUpgradeSlotLabel(StoreState state) => state.PacketUpgrades + 7;

    /// <summary>GetCurrentDaysSince2000: local calendar day ordinal (2000-01-01 = 0).</summary>
    public static int DaysSince2000(DateTime localDate) =>
        (int)(localDate.Date - new DateTime(2000, 1, 1)).TotalDays;
}