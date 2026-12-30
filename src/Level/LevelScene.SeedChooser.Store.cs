using System;
using System.Collections.Generic;
using Godot;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.UI.Menus;

namespace PVZGodotZP.Level;

/// <summary>
/// r142 SeedChooserScreen_Store. The chooser has its own bottom-right SHOP button:
///   * original SeedChooserScreen.cpp:130-140,155-159: Button2 / Button2_Glow (111x26),
///     FONT_BRIANNETOD12, label [SHOP_BUTTON], label colour (42,42,90), textOffsetY=1,
///     rect (680,572,111,26); mBtnNoDraw + mDisabled when !LawnApp::CanShowStore().
///   * StoreRules.CanShowStoreEntry is the port equivalent of CanShowStore: Level >= 25
///     (the 3-4 car-key completion) or AdventureFinished; the build has no trial upsell.
///   * SeedChooserScreen::ButtonDepress(Store) -> ShowStoreScreen(); back returns to the
///     same chooser; StoreScreen::PurchaseItem calls SeedChooserScreen::UpdateAfterPurchase.
/// The overlay is the existing StoreScreenOverlay (IntroDialogue=false), as a modal child of
/// the level content root. While it is open the chooser clock and level input are frozen.
/// </summary>
public partial class LevelScene
{
    private StoreScreenOverlay? _chooserStoreOverlay;
    private bool _chooserStoreUnlocked;

    /// <summary>True while the chooser-owned real store covers the chooser and owns input.</summary>
    public bool IsChooserStoreOpen => _chooserStoreOverlay != null && GodotObject.IsInstanceValid(_chooserStoreOverlay);
    public StoreScreenOverlay? ChooserStoreOverlay => IsChooserStoreOpen ? _chooserStoreOverlay : null;
    public bool IsChooserStoreUnlocked => _chooserStoreUnlocked;
    public Rect2 ChooserStoreRectForTest() => ChooserStoreRect();

    private static bool ChooserStoreGate(UserProfile? profile) =>
        profile != null && StoreRules.CanShowStoreEntry(StoreCatalog.LoadEmbedded(), profile.Level, profile.AdventureFinished);

    private static bool IsChooserStoreUnlockedNow()
    {
        try
        {
            return ChooserStoreGate(UserProfileStore.LoadOrCreate());
        }
        catch (Exception exception)
        {
            GD.PushWarning($"LEVEL chooser store unlock read failed: {exception.Message}");
            return false;
        }
    }

    private void RefreshChooserStoreUnlock() => _chooserStoreUnlocked = IsChooserStoreUnlockedNow();

    /// <summary>r142b: the original 4:3 SHOP sits 9px from the screen's right edge at (680,572).
    /// In 16:9 it is right-screen-anchored like the Menu stone (+O), not dragged to the centered
    /// 800 stage's right edge: screen x = visible width - 111 - 9 = 946.67@1066.67; content
    /// local x = 680 + O (the old -O shift left it at screen x=680). 4:3 O=0 => 680.</summary>
    private Rect2 ChooserStoreRect() => new(
        ChooserAnchorX(SeedChooserLayout.StoreButton.X) + 2f * WsOffsetX,
        SeedChooserLayout.StoreButton.Y + ChooserPanelOffsetY(),
        SeedChooserLayout.StoreButton.Width, SeedChooserLayout.StoreButton.Height);

    private bool ChooserStoreInteractive =>
        _runtime != null && _runtime.Phase == LevelPhase.Chooser && _chooserUiPhase == ChooserUiPhase.Interactive &&
        !_paused && !_inLevelAlmanacOpen && !IsChooserStoreOpen && !_chooserReselectActive;

    /// <summary>SeedChooserScreen::Draw order: Start, Almanac, Store (Button2 + label).
    /// Locked profiles draw nothing; unlocked profiles always draw the bright original button,
    /// with glow hover/pressed label offset only while the chooser is interactive.</summary>
    private void DrawChooserStoreButton(CanvasItem canvas, float offsetY)
    {
        if (!_chooserStoreUnlocked)
            return;
        var rect = ChooserStoreRect();
        var enabled = _chooserUiPhase == ChooserUiPhase.Interactive && !_paused && !_inLevelAlmanacOpen &&
                      !IsChooserStoreOpen && !_chooserReselectActive;
        var pointerInside = rect.HasPoint(_chooserPointer);
        var hover = enabled && pointerInside;
        var down = hover && _chooserPressedButton == ChooserButton.Store;
        var label = _loc.Text("SHOP_BUTTON", _loc.IsChinese ? "商店" : "SHOP") ?? string.Empty;
        if (!_loc.IsChinese)
            label = label.ToUpperInvariant();
        DrawChooserSmallButton(canvas, rect, label.Trim(), true, hover, down);
    }

    /// <summary>Chooser MouseDown for the Store button. The caller has already landed any
    /// flying packets (original SeedChooserScreen::MouseDown does that before buttons).</summary>
    private bool HandleChooserStorePointerDown(Vector2 position)
    {
        if (!_chooserStoreUnlocked || !ChooserStoreInteractive || !ChooserStoreRect().HasPoint(position))
            return false;
        _chooserPressedButton = ChooserButton.Store;
        _audio.PlaySfx("tap.ogg", -8f);
        return true;
    }

    private bool HandleChooserStorePointerUp(Vector2 position)
    {
        if (_chooserPressedButton != ChooserButton.Store)
            return false;
        _chooserPressedButton = ChooserButton.None;
        if (!ChooserStoreInteractive || !_chooserStoreUnlocked || !ChooserStoreRect().HasPoint(position))
            return true;
        OpenChooserStore();
        return true;
    }

    /// <summary>SeedChooserScreen_Store ButtonDepress: open the real store over the chooser.
    /// IntroDialogue is explicitly false (plain store from the chooser, not the Award intro).
    /// Closed (Back/Esc/ForceCloseStore) runs ApplyChooserStoreClosed before QueueFree finishes.</summary>
    private bool OpenChooserStore()
    {
        if (!ChooserStoreInteractive || !_chooserStoreUnlocked || _chooserSeedsInFlight > 0)
            return false;
        var bundle = _assets.Localization.StartupBundle;
        var startupLoc = _assets.Localization.Startup;
        if (bundle == null || startupLoc == null)
        {
            GD.PushWarning("LEVEL chooser store unavailable: startup bundle not loaded");
            return false;
        }
        UserProfile profile;
        try { profile = UserProfileStore.LoadOrCreate(); }
        catch (Exception exception)
        {
            GD.PushWarning($"LEVEL chooser store profile read failed: {exception.Message}");
            return false;
        }
        if (!ChooserStoreGate(profile))
        {
            _chooserStoreUnlocked = false;
            GD.Print($"LEVEL chooser STORE refused (locked) level={profile.Level} finished={profile.AdventureFinished}");
            return false;
        }
        _chooserPressedButton = ChooserButton.None;
        var overlay = new StoreScreenOverlay
        {
            Name = "ChooserStoreOverlay",
            Assets = bundle,
            Localization = startupLoc,
            Profile = profile,
            IntroDialogue = false,
            Night = _plan.IsStageNight,
            OpenedFromChooser = true,
            // IsZenGardenFull(true) for the potted-Marigold sold-out gate counts dropped presents.
            DroppedPresentCountProvider = () => _runtime?.CountDroppedPresentsForZenStore() ?? 0,
        };
        overlay.Closed = () =>
        {
            var wasCurrent = ReferenceEquals(_chooserStoreOverlay, overlay);
            if (wasCurrent) _chooserStoreOverlay = null;
            if (!wasCurrent || !GodotObject.IsInstanceValid(this) || !IsInsideTree() || IsQueuedForDeletion())
                return;
            // v1.0.28: SeedChooserScreen.cpp 744-754's mGoToTreeNow route is disabled with the
            // Zen/Tree of Wisdom runtime removal. There is no TreeOfWisdom navigation anymore;
            // a stale GoToTreeNow result simply closes the store back to the chooser.
            if (overlay.GoToTreeNow)
            {
                GD.Print($"LEVEL chooser STORE -> Tree of Wisdom DISABLED (v1.0.28) profile={profile.Name}; closing store back to chooser");
            }
            ApplyChooserStoreClosed(overlay);
        };
        // R145 first-note sync: pay the large synchronous texture/font/packet/sound load while
        // the chooser is still on screen, then register music before AddChild. _Ready reuses
        // the warmed fields, so the new store frame and tune start in the same main-thread turn
        // instead of the old AddChild(load block) -> PlayStoreMusic-after-it ordering.
        var prewarmWatch = System.Diagnostics.Stopwatch.StartNew();
        overlay.PrewarmVisuals();
        var prewarmMs = prewarmWatch.ElapsedMilliseconds;
        prewarmWatch.Restart();
        _audio.PlayStoreMusic();
        var musicCallMs = prewarmWatch.ElapsedMilliseconds;
        AddChild(overlay);
        _chooserStoreOverlay = overlay;
        var addChildMs = prewarmWatch.ElapsedMilliseconds - musicCallMs;
        GD.Print($"LEVEL chooser STORE audio_sync prewarmMs={prewarmMs} musicBeforeAddChild=true musicCallMs={musicCallMs} addChildMs={addChildMs}");
        // StoreScreen ctor MakeSureMusicIsPlaying(MUSIC_TUNE_TITLE_CRAZY_DAVE_MAIN_THEME).
        // The existing overlay only does this for its Award IntroDialogue mode, so the
        // chooser entry supplies the same tune; closing restores chooseyourseeds below.
        GD.Print($"LEVEL chooser STORE opened age={_chooserAgeTicks} bank={_chooserSeedsInBank} " +
                 $"level={profile.Level} coins={profile.Coins} intro=false wide={overlay.IsWideStore} night={overlay.Night}");
        return true;
    }

    /// <summary>StoreScreen::WaitForResult returned to SeedChooserScreen_Store: same chooser,
    /// same picks, then UpdateAfterPurchase (bank/chooser positions, new effective capacity,
    /// new plant unlocks) and MakeSureMusicIsPlaying(CHOOSE_YOUR_SEEDS).</summary>
    private void ApplyChooserStoreClosed(StoreScreenOverlay overlay)
    {
        if (_runtime == null || _runtime.Phase != LevelPhase.Chooser || !IsChooserInteractive)
            return;
        _chooserPressedButton = ChooserButton.None;
        _chooserPointer = new Vector2(-1f, -1f);
        UserProfile profile;
        try { profile = UserProfileStore.LoadOrCreate(); }
        catch (Exception exception)
        {
            GD.PushWarning($"LEVEL chooser store closed: profile reload failed: {exception.Message}");
            EnsureChooserMusicAfterAlmanac();
            return;
        }
        var beforeRequired = RequiredChooserCount();
        var beforeBank = _chooserSeedsInBank;
        var beforeSelection = string.Join(",", _chooserSelection);
        _runtime.SyncPersistedProfileAfterChooserStore(profile);
        RefreshChooserStoreUnlock();
        RefreshChooserAlmanacUnlock();
        ApplyChooserUpdateAfterPurchase();
        EnsureChooserMusicAfterAlmanac();
        GD.Print($"LEVEL chooser STORE closed phase={_runtime.Phase} required={beforeRequired}->{RequiredChooserCount()} " +
                 $"bank={beforeBank}->{_chooserSeedsInBank} selection=[{beforeSelection}]->[{string.Join(",", _chooserSelection)}] " +
                 $"wallet={_runtime.WalletCoins} purchases={_runtime.PacketUpgrades} coins={profile.Coins} " +
                 $"music={_audio.LastMusicTrack}");
    }

    /// <summary>SeedChooserScreen::UpdateAfterPurchase (source 1128-1145): re-place every
    /// InBank/InChooser seed at its original rest position for the new required count/layout,
    /// add newly available unlocked plants, and refresh the seven-row/imitater geometry.
    /// The existing r97 Let's Rock rule (any non-empty selection) is preserved.</summary>
    private void ApplyChooserUpdateAfterPurchase()
    {
        if (_runtime == null)
            return;
        var pool = _runtime.ChooserPoolSeedIds;
        var poolSet = new HashSet<string>(pool, StringComparer.OrdinalIgnoreCase);
        // A store plant purchase unlocks a new plant; the original loop draws it because
        // HasSeedType() is live. Add any missing live pool seed at its native chooser position.
        foreach (var id in pool)
        {
            if (ChooserFindSeedById(id) != null)
                continue;
            var seedIndex = ChooserSeedIndexFor(id);
            if (seedIndex < 0)
                continue;
            _chooserSeeds.Add(new ChooserSeed
            {
                SeedId = id, SeedIndex = seedIndex, State = ChooserSeedState.InChooser,
                NotAllowed = ChooserSeedNotAllowedNow(id),
            });
            if (seedIndex == SeedChooserLayout.ImitaterSeedIndex)
                _chooserHasImitater = true;
        }
        // Pool entries are monotonic on purchase; drop only if a future policy callback narrows it.
        _chooserSeeds.RemoveAll(seed => !poolSet.Contains(seed.SeedId) && seed.State == ChooserSeedState.InChooser);
        // v1.1.0 M35: Has7Rows is the live profile condition (finished adventure / premium
        // plant purchases), NOT the pool; a store purchase can flip 5 rows -> 6 rows at once.
        _chooserSevenRows = _runtime.ChooserSevenRows;
        var required = RequiredChooserCount();
        foreach (var seed in _chooserSeeds)
        {
            if (seed.State == ChooserSeedState.InBank)
            {
                var (bankX, bankY) = SeedChooserLayout.BankPosition(seed.SeedIndexInBank, required);
                seed.X = seed.StartX = seed.EndX = ChooserAnchorXi(bankX);
                seed.Y = seed.StartY = seed.EndY = bankY;
                seed.TimeStartMotion = 0;
                seed.TimeEndMotion = 0;
            }
            else if (seed.State == ChooserSeedState.InChooser)
            {
                var (chooserX, chooserY) = SeedChooserLayout.ChooserPosition(seed.SeedIndex, _chooserSevenRows);
                seed.X = seed.StartX = seed.EndX = ChooserAnchorXi(chooserX);
                seed.Y = seed.StartY = seed.EndY = chooserY;
                seed.TimeStartMotion = 0;
                seed.TimeEndMotion = 0;
            }
        }
        GD.Print($"LEVEL chooser UPDATE AFTER PURCHASE required={required} sevenRows={_chooserSevenRows} " +
                 $"pool={_chooserSeeds.Count}/{pool.Count} bank={_chooserSeedsInBank} selection=[{string.Join(",", _chooserSelection)}]");
    }
}
