using System;
using System.Collections.Generic;
using Godot;
using PVZGodotZP.Data;

namespace PVZGodotZP.UI.Menus;

/// <summary>
/// v1.0.28: the Zen Garden shop content (ZEN1/ZEN2 pages, all 15 Zen items, tutorial
/// FERTILIZER grant, Tree-of-Wisdom purchase side effects and the potted-Marigold sold-out
/// gate) is removed by user request. This partial keeps only the compile-compatible entry
/// surface that still-installed runtime scenes (TreeOfWisdomScene / ZenGardenScene.Tutorial /
/// LevelScene) reference; none of it touches deleted store pages or items any more.
/// </summary>
public partial class StoreScreenOverlay
{
    /// <summary>Legacy runtime entry flag (TreeOfWisdom/ZenGarden callers). Only affects the
    /// Back button label; it no longer grants items, selects ZEN pages or opens Zen content.</summary>
    public bool OpenedFromZen { get; set; }

    /// <summary>Compat shim for the removed Zen tutorial store (runtime callers still set it).
    /// The tutorial grant and dialog-2600 selection are gone; the store opens its first visible
    /// page normally.</summary>
    public bool ZenTutorialIntro { get; set; }

    /// <summary>Initial page id applied only when that page is still visible in the catalog.</summary>
    public string? InitialPageId { get; set; }

    /// <summary>Initial zero-based page index; -1 = default first visible page.</summary>
    public int InitialPageIndex { get; set; } = -1;

    /// <summary>Localization key actually drawn on the Back button.</summary>
    public string BackButtonLabelKey => OpenedFromZen || OpenedFromChooser
        ? "STORE_BACK_TO_GAME"
        : _introMode ? "STORE_NEXT_LEVEL_BUTTON" : "STORE_MAIN_MENU_BUTTON";

    /// <summary>Original StoreScreen::mGoToTreeNow. TREE_OF_WISDOM is no longer sold, so this
    /// stays false; kept for the existing runtime callers that still read it.</summary>
    public bool GoToTreeNow => false;

    /// <summary>Compat shim: LevelScene/SeedChooser still assign the dropped-present counter.
    /// The potted-Marigold sold-out gate that consumed it is removed.</summary>
    public Func<int>? DroppedPresentCountProvider { get; set; }

    private static int PageIndexById(StoreCatalog catalog, string pageId)
    {
        for (var i = 0; i < catalog.Pages.Count; i++)
            if (string.Equals(catalog.Pages[i].Id, pageId, StringComparison.OrdinalIgnoreCase))
                return i;
        return -1;
    }

    /// <summary>_Ready: choose the configured page only when that page is currently visible.</summary>
    private void ApplyConfiguredInitialPage(List<int> visiblePages)
    {
        var pageId = InitialPageId;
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
}