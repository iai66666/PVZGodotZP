using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using PVZGodotZP.Core;

namespace PVZGodotZP.Data;

/// <summary>Purchase semantics of one store shelf item (PvZ-Portable StoreScreen.cpp PurchaseItem).</summary>
public enum StoreItemKind
{
    /// <summary>Sets mPurchases[id] = 1 (Pool Cleaner, Roof Cleaner, First Aid, watering can, phonograph, ...).</summary>
    Permanent,
    /// <summary>Extra seed slots: ++mPurchases[PACKET_UPGRADE] 0..4, cost from CoinRules.GetPacketUpgradeCost.</summary>
    PacketUpgrade,
    /// <summary>Sets mPurchases[RAKE] = rakeCharges (3); sold out while nonzero; usable across up to three boards.</summary>
    Rake,
    /// <summary>Offset inventory: value&lt;offset ? offset : value; value += unitsPerPurchase; sold out at soldOutAtOrAbove.</summary>
    Inventory,
    /// <summary>Stinky: stores the current Unix seconds (0 becomes 1); any nonzero value means owned.</summary>
    Timestamp,
    /// <summary>Potted Marigold daily slot: stores GetCurrentDaysSince2000(today); same day sold out.</summary>
    DaySlot,
    /// <summary>Permanent plant unlock: mPurchases[id]=1 AND the plant id is added to Unlocks.</summary>
    Plant,
    /// <summary>Tree of Wisdom: mPurchases[id]=1 and the store asks whether to visit the Tree.</summary>
    TreeOfWisdom,
}

/// <summary>Full-version store unlock gate (LawnApp::CanShowStore / AwardScreen level 25).</summary>
public sealed class StoreUnlockRule
{
    public int MinLevel { get; set; }
    public bool OrAdventureFinished { get; set; } = true;
    /// <summary>Award ordinal that forces the first store open (25 = after completing 3-4); 0 disables.</summary>
    public int ForceOpenWhenAwardedLevel { get; set; }
}

/// <summary>
/// AND-combined predicate over a <see cref="StoreState"/>. Used both for permanent shelf availability
/// (IsItemUnavailable hides the slot + price) and for red "Coming Soon" state (IsComingSoon).
/// </summary>
public sealed class StoreCondition
{
    public int MinLevel { get; set; }
    public bool OrAdventureFinished { get; set; }
    public bool RequiresFinished { get; set; }
    public string[] RequiresOwned { get; set; } = Array.Empty<string>();
    public string[] RequiresAnyOwned { get; set; } = Array.Empty<string>();
    public Dictionary<string, int> MinOwned { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    public bool IsEmpty =>
        MinLevel <= 0 && !RequiresFinished &&
        (RequiresOwned == null || RequiresOwned.Length == 0) &&
        (RequiresAnyOwned == null || RequiresAnyOwned.Length == 0) &&
        (MinOwned == null || MinOwned.Count == 0);

    public bool Matches(StoreState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (RequiresFinished && !state.AdventureFinished)
            return false;
        if (MinLevel > 0 && state.Level < MinLevel &&
            !(OrAdventureFinished && state.AdventureFinished))
            return false;
        if (RequiresOwned != null)
        {
            foreach (var id in RequiresOwned)
                if (state.GetOwned(id) <= 0)
                    return false;
        }
        if (RequiresAnyOwned is { Length: > 0 })
        {
            var any = false;
            foreach (var id in RequiresAnyOwned)
            {
                if (state.GetOwned(id) > 0)
                {
                    any = true;
                    break;
                }
            }
            if (!any)
                return false;
        }
        if (MinOwned != null)
        {
            foreach (var pair in MinOwned)
                if (state.GetOwned(pair.Key) < pair.Value)
                    return false;
        }
        return true;
    }
}

public sealed class StorePageDefinition
{
    public string Id { get; set; } = string.Empty;
    public StoreCondition Show { get; set; } = new();
}

public sealed class StoreItemDefinition
{
    public string Id { get; set; } = string.Empty;
    public int Page { get; set; }
    public int Slot { get; set; }
    public StoreItemKind Kind { get; set; }
    /// <summary>Internal coin units (display through CoinRules.GetMoneyString which multiplies by 10).</summary>
    public int Cost { get; set; }
    public int MaxTiers { get; set; } = 4;
    public int RakeCharges { get; set; } = 3;
    public int UnitsPerPurchase { get; set; } = 1;
    public int SoldOutAtOrAbove { get; set; }
    public bool ShowX5 { get; set; }
    public string PlantId { get; set; } = string.Empty;
    /// <summary>Icon token interpreted by the store presentation (data only; no level ids).</summary>
    public string Icon { get; set; } = string.Empty;
    public StoreCondition? Availability { get; set; }
    public StoreCondition? ComingSoon { get; set; }
}

/// <summary>
/// Embedded original store catalog (src/Data/GameData/store.json). All prices, page/item slots,
/// availability thresholds and coming-soon dependencies come from this data file; production code
/// keys everything on the catalog id/kind, never on an adventure level id.
/// </summary>
public sealed class StoreCatalog
{
    private const string EmbeddedResource = "PVZGodotZP.Data.store.json";
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };
    private static StoreCatalog? _embedded;

    public int SchemaVersion { get; set; }
    public string Source { get; set; } = string.Empty;
    public StoreUnlockRule Unlock { get; set; } = new();
    public int PurchaseCountOffset { get; set; } = 1000;
    public List<StorePageDefinition> Pages { get; set; } = new();
    public List<StoreItemDefinition> Items { get; set; } = new();

    public static StoreCatalog LoadEmbedded()
    {
        if (_embedded != null)
            return _embedded;
        var assembly = typeof(StoreCatalog).Assembly;
        using var stream = assembly.GetManifestResourceStream(EmbeddedResource)
            ?? throw new InvalidDataException($"missing embedded resource {EmbeddedResource}");
        using var reader = new StreamReader(stream);
        _embedded = Parse(reader.ReadToEnd());
        return _embedded;
    }

    public static StoreCatalog LoadFromFile(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        return Parse(File.ReadAllText(path));
    }

    public static StoreCatalog Parse(string json)
    {
        var catalog = JsonSerializer.Deserialize<StoreCatalog>(json, Options)
            ?? throw new InvalidDataException("store catalog is empty");
        catalog.Validate();
        return catalog;
    }

    public StoreItemDefinition? Find(string? itemId)
    {
        if (string.IsNullOrWhiteSpace(itemId))
            return null;
        foreach (var item in Items)
            if (string.Equals(item.Id, itemId, StringComparison.OrdinalIgnoreCase))
                return item;
        return null;
    }

    public StoreItemDefinition? ItemAt(int page, int slot)
    {
        foreach (var item in Items)
            if (item.Page == page && item.Slot == slot)
                return item;
        return null;
    }

    public StoreCondition? PageVisibility(int page) =>
        page >= 0 && page < Pages.Count ? Pages[page].Show : null;

    public IEnumerable<StoreItemDefinition> PageItems(int page) => Items.Where(item => item.Page == page);

    public void Validate()
    {
        var errors = new List<string>();
        if (Pages.Count == 0)
            errors.Add("no pages");
        foreach (var page in Pages)
            if (page.Show == null)
                errors.Add($"page {page.Id} has no show condition");
        var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var spots = new HashSet<(int, int)>();
        foreach (var item in Items)
        {
            if (string.IsNullOrWhiteSpace(item.Id))
                errors.Add("store item without id");
            else if (!ids.Add(item.Id))
                errors.Add($"duplicate store item id {item.Id}");
            if (item.Page < 0 || item.Page >= Pages.Count)
                errors.Add($"{item.Id}: page {item.Page} out of range");
            if (item.Slot < 0 || item.Slot >= 8)
                errors.Add($"{item.Id}: slot {item.Slot} out of range");
            if (!spots.Add((item.Page, item.Slot)))
                errors.Add($"{item.Id}: duplicate spot {item.Page}/{item.Slot}");
            if (item.Kind != StoreItemKind.PacketUpgrade && item.Cost <= 0)
                errors.Add($"{item.Id}: non-positive cost");
            if (item.Kind == StoreItemKind.Plant && string.IsNullOrWhiteSpace(item.PlantId))
                errors.Add($"{item.Id}: plant without plantId");
            if (item.Kind == StoreItemKind.Inventory && item.SoldOutAtOrAbove <= 0)
                errors.Add($"{item.Id}: inventory without soldOutAtOrAbove");
            if (item.Kind == StoreItemKind.PacketUpgrade && item.MaxTiers <= 0)
                errors.Add($"{item.Id}: packet upgrade without maxTiers");
        }
        if (!ids.Contains(StoreRules.PacketUpgradeId))
            errors.Add("missing PACKET_UPGRADE item");
        if (errors.Count > 0)
            throw new InvalidDataException("store catalog validation failed: " + string.Join("; ", errors));
    }
}
