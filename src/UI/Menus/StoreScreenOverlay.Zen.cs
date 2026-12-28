using System;
using System.Collections.Generic;
using Godot;
using PVZGodotZP.Core;
using PVZGodotZP.Core.ZenGarden;
using PVZGodotZP.Data;

namespace PVZGodotZP.UI.Menus;

/// <summary>
/// v1.0.8 Zen Garden / Tree of Wisdom store entry points and purchase side effects.
/// The original StoreScreen is shared by the main menu, chooser, AwardScreen, ZenGarden and
/// TreeOfWisdom; its mGoToTreeNow result, mPage=STORE_PAGE_ZEN1 and back label
/// [STORE_BACK_TO_GAME] are part of the same class, so they live in this partial.
/// </summary>
public partial class StoreScreenOverlay
{
    /// <summary>Opened from ZenGarden / TreeOfWisdom: back label STORE_BACK_TO_GAME and the
    /// caller consumes GoToTreeNow after Closed.</summary>
    public bool OpenedFromZen { get; set; }

    /// <summary>Zen tutorial store: SetupForIntro(2600), ZEN1 page, FERTILIZER=1005 (Z:2376-2387).</summary>
    public bool ZenTutorialIntro { get; set; }

    /// <summary>Initial page id ("ZEN1"=page 2, "ZEN2"=page 3) applied in _Ready when visible.</summary>
    public string? InitialPageId { get; set; }

    /// <summary>Initial zero-based page index; -1 = default first visible page.</summary>
    public int InitialPageIndex { get; set; } = -1;

    /// <summary>Localization key actually drawn on the Back button. Zen/TOW/chooser use
    /// STORE_BACK_TO_GAME (Z:2385 / SeedChooserScreen:747); Award intros keep NEXT LEVEL.
    /// Exposed read-only for probes.</summary>
    public string BackButtonLabelKey => OpenedFromZen || OpenedFromChooser
        ? "STORE_BACK_TO_GAME"
        : _introMode ? "STORE_NEXT_LEVEL_BUTTON" : "STORE_MAIN_MENU_BUTTON";

    /// <summary>Original StoreScreen::mGoToTreeNow: true when the player chose YES in the Visit
    /// Tree dialog. Read after Closed; the caller then routes to GAMEMODE_TREE_OF_WISDOM.</summary>
    public bool GoToTreeNow { get; private set; }

    /// <summary>Optional live count of dropped COIN_AWARD_PRESENT / COIN_PRESENT_PLANT on the
    /// owning board. IsZenGardenFull(true) for the potted-Marigold sold-out gate adds it.
    /// Defaults to 0 when no board (main menu, chooser, Zen).</summary>
    public Func<int>? DroppedPresentCountProvider { get; set; }

    /// <summary>Deterministic seed override for the Marigold purchase RNG (probes only);
    /// production leaves null and seeds from the local clock.</summary>
    public uint? ZenRandomSeed { get; set; }

    private Mt19937? _zenPurchaseRng;

    private Mt19937 ZenPurchaseRng => _zenPurchaseRng ??= new Mt19937(ZenRandomSeed ??
        unchecked((uint)NowUnixSeconds() * 2654435761u ^ (uint)TodayDayNumber() ^ 0x5EED2E4u));

    /// <summary>IsItemSoldOut for POTTED_MARIGOLD_1..3: IsZenGardenFull(true).</summary>
    private bool IsZenGardenFullForShop()
    {
        var dropped = 0;
        try { dropped = Math.Max(0, DroppedPresentCountProvider?.Invoke() ?? 0); }
        catch (Exception exception) { GD.PushWarning("SHOP dropped-present count failed: " + exception.Message); }
        return ZenGardenProfiles.IsZenGardenFull(_profile, includeDroppedPresents: true, droppedPresentCount: dropped);
    }

    private static int PageIndexById(StoreCatalog catalog, string pageId)
    {
        for (var i = 0; i < catalog.Pages.Count; i++)
            if (string.Equals(catalog.Pages[i].Id, pageId, StringComparison.OrdinalIgnoreCase))
                return i;
        return -1;
    }

    /// <summary>_Ready: choose the configured page (only when that page is currently visible).</summary>
    private void ApplyConfiguredInitialPage(List<int> visiblePages)
    {
        var pageId = InitialPageId;
        if (string.IsNullOrWhiteSpace(pageId) && ZenTutorialIntro)
            pageId = "ZEN1";
        var requested = -1;
        if (!string.IsNullOrWhiteSpace(pageId))
            requested = PageIndexById(_catalog, pageId!);
        else if (InitialPageIndex >= 0)
            requested = InitialPageIndex;
        if (requested < 0)
        {
            if (!string.IsNullOrWhiteSpace(pageId))
                GD.PushWarning($"SHOP initial page '{pageId}' not found");
            return;
        }
        if (!visiblePages.Contains(requested))
        {
            GD.PushWarning($"SHOP initial page {requested} ('{_catalog.Pages[requested].Id}') is not visible; keeping page {_page}");
            return;
        }
        _page = requested;
    }

    /// <summary>
    /// ZenGarden::OpenStore tutorial prelude (Z:2380-2384): SetupForIntro(2600) and
    /// mPurchases[STORE_ITEM_FERTILIZER] = PURCHASE_COUNT_OFFSET + 5, i.e. exactly 1005.
    /// Runs once in _Ready and is persisted immediately so a crash cannot lose the grant.
    /// </summary>
    private void ApplyZenTutorialStoreGrant()
    {
        if (!ZenTutorialIntro) return;
        _profile.StorePurchases ??= new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        ZenStoreIds.SetRaw(_profile.StorePurchases, ZenStoreIds.Fertilizer, ZenStoreIds.PurchaseCountOffset + 5);
        try
        {
            UserProfileStore.Save(_profile);
        }
        catch (Exception exception)
        {
            GD.PushWarning("SHOP zen tutorial fertilizer save failed: " + exception.Message);
        }
        // Save() re-normalizes and reflects a fresh StorePurchases dictionary into _profile.
        _state = BuildState(_profile);
        GD.Print($"SHOP zen tutorial fertilizer={ZenStoreIds.PurchaseCountOffset + 5} saved=true pageZEN1=true intro=2600");
    }

    /// <summary>
    /// StoreScreen::PurchaseItem potted Marigold branch (SS:1007-1013): immediately add one
    /// main-garden MARIGOLD sprout (random marigold colour 2..12, facing/feedings from
    /// InitializePottedPlant = Rand(2) then Rand(3)+3) and only then persist purchases.
    /// </summary>
    private void ApplyZenPurchaseSideEffects(StorePurchaseResult result)
    {
        // TREE_OF_WISDOM (SS:981-984): mPurchases[TREE]=1 + mChallengeRecords[TOW]=1 before the Yes/No dialog.
        if (string.Equals(result.ItemId, ZenStoreIds.TreeOfWisdom, StringComparison.OrdinalIgnoreCase))
        {
            _profile.ChallengeRecords ??= new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            var previous = ZenStoreIds.GetRaw(_profile.ChallengeRecords, ZenStoreIds.TreeOfWisdomRecordKey);
            ZenStoreIds.SetRaw(_profile.ChallengeRecords, ZenStoreIds.TreeOfWisdomRecordKey, Math.Max(1, previous));
            GD.Print($"SHOP zen tree record key={ZenStoreIds.TreeOfWisdomRecordKey} previous={previous} now={Math.Max(1, previous)}");
        }
        if (!IsZenMarigoldItem(result.ItemId)) return;
        var spec = ZenGardenRules.CreatePotted("MARIGOLD", ZenPurchaseRng);
        // RandRangeInt(VARIATION_MARIGOLD_WHITE=2, VARIATION_MARIGOLD_LIGHT_GREEN=12) inclusive.
        spec.DrawVariation = (DrawVariation)(2 + ZenPurchaseRng.NextBelow(11));
        var index = ZenGardenProfiles.AddPottedPlantToMain(_profile, spec, ZenPurchaseRng);
        if (index < 0)
            GD.PushWarning($"SHOP zen marigold add rejected item={result.ItemId} (ZenGarden full)");
        else
            GD.Print($"SHOP zen marigold added item={result.ItemId} index={index} seed={spec.Seed} variation={spec.DrawVariation} feedings={spec.FeedingsPerGrow} facingLeft={spec.FacingLeft} plants={_profile.ZenGarden?.Plants.Count ?? 0}");
    }

    private static bool IsZenMarigoldItem(string itemId) =>
        string.Equals(itemId, ZenStoreIds.PottedMarigold1, StringComparison.OrdinalIgnoreCase) ||
        string.Equals(itemId, ZenStoreIds.PottedMarigold2, StringComparison.OrdinalIgnoreCase) ||
        string.Equals(itemId, ZenStoreIds.PottedMarigold3, StringComparison.OrdinalIgnoreCase);
}
