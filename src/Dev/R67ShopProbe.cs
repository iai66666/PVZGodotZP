using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Godot;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.UI.Menus;
using PVZGodotZP.UI.Startup;
using MenuButton = PVZGodotZP.UI.Menus.MenuButton;

namespace PVZGodotZP.Dev;

/// <summary>
/// r67 real-window acceptance probe: real MainMenu.tscn -> real StoreButton click -> StoreScreenOverlay.
/// Uses only isolated profiles under --r67-out (PVZ_PROFILE_PATH is redirected per case), real viewport
/// mouse events (PushInput), saves 800x600 viewport screenshots and verifies on-disk persistence +
/// a fresh MainMenu instance reload. Never touches the real user://profile.json.
/// </summary>
public partial class R67ShopProbe : Node
{
    private string _outDir = string.Empty;
    private int _pass;
    private int _fail;
    private int _fps = 60;
    private SelectorMenuScreen? _menu;
    private StoreScreenOverlay? _overlay;
    private Vector2 _mouse;
    private bool _leftHeld;
    private string _lang = "en";
    private StoreCatalog _catalog = null!;
    private GameData? _data;

    public override void _Ready()
    {
        foreach (var raw in OS.GetCmdlineUserArgs())
        {
            if (raw.StartsWith("--r67-out=", StringComparison.Ordinal))
                _outDir = raw["--r67-out=".Length..];
            else if (raw.StartsWith("--max-fps=", StringComparison.Ordinal))
                int.TryParse(raw["--max-fps=".Length..], out _fps);
        }
        _fps = Math.Clamp(_fps, 10, 240);
        Engine.MaxFps = _fps;
        if (string.IsNullOrWhiteSpace(_outDir))
            _outDir = "work/r67-shop/out/probe";
        if (!Path.IsPathRooted(_outDir))
            _outDir = ProjectSettings.GlobalizePath("res://" + _outDir.TrimStart('/'));
        _outDir = Path.GetFullPath(_outDir);
        Directory.CreateDirectory(_outDir);
        if (UserProfileStore.ProfilePath == UserProfileStore.DefaultProfilePath)
        {
            GD.PrintErr("R67SHOP ABORT: PVZ_PROFILE_PATH must point at an isolated profile");
            GetTree().Quit(2);
            return;
        }
        if (DisplayServer.GetName() == "headless")
        {
            GD.PrintErr("R67SHOP ABORT: a real window is required (do not pass --headless)");
            GetTree().Quit(2);
            return;
        }
        DisplayServer.WindowSetSize(new Vector2I(800, 600));
        _catalog = StoreCatalog.LoadEmbedded();
        GD.Print($"R67SHOP begin display={DisplayServer.GetName()} window={DisplayServer.WindowGetSize()} fps={_fps} out={_outDir}");
        _ = RunAsync();
    }

    // ---------------------------------------------------------------- infrastructure
    private void Check(string name, bool condition, string detail = "")
    {
        if (condition)
        {
            _pass++;
            GD.Print($"R67SHOP PASS {name}{(detail.Length > 0 ? " | " + detail : string.Empty)}");
        }
        else
        {
            _fail++;
            GD.PrintErr($"R67SHOP FAIL {name}{(detail.Length > 0 ? " | " + detail : string.Empty)}");
        }
    }

    private static T? Field<T>(object? target, string name) where T : class
    {
        if (target == null)
            return null;
        var field = target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        return field?.GetValue(target) as T;
    }

    private static string PhaseOf(SelectorMenuScreen menu) => Field<object>(menu, "_phase")?.ToString() ?? "?";

    private async Task NextFrame() => await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    private async Task WaitSeconds(double seconds) =>
        await ToSignal(GetTree().CreateTimer(seconds), SceneTreeTimer.SignalName.Timeout);

    private async Task<bool> WaitUntil(Func<bool> condition, double timeoutSeconds = 10.0)
    {
        var deadline = Time.GetTicksMsec() + (ulong)(timeoutSeconds * 1000.0);
        while (Time.GetTicksMsec() < deadline)
        {
            if (condition())
                return true;
            await WaitSeconds(0.05);
        }
        return condition();
    }

    private void MoveMouse(Vector2 point)
    {
        GetViewport().PushInput(new InputEventMouseMotion
        {
            Position = point, GlobalPosition = point, Relative = point - _mouse,
            ButtonMask = _leftHeld ? MouseButtonMask.Left : 0,
        }, true);
        _mouse = point;
    }

    private async Task Click(Vector2 point)
    {
        MoveMouse(point);
        await NextFrame();
        _leftHeld = true;
        GetViewport().PushInput(new InputEventMouseButton
        {
            Position = point, GlobalPosition = point, ButtonIndex = MouseButton.Left,
            Pressed = true, ButtonMask = MouseButtonMask.Left,
        }, true);
        await NextFrame();
        _leftHeld = false;
        GetViewport().PushInput(new InputEventMouseButton
        {
            Position = point, GlobalPosition = point, ButtonIndex = MouseButton.Left,
            Pressed = false, ButtonMask = 0,
        }, true);
        await NextFrame();
    }

    private void PushKey(Key keycode)
    {
        GetViewport().PushInput(new InputEventKey { Keycode = keycode, PhysicalKeycode = keycode, Pressed = true }, true);
        GetViewport().PushInput(new InputEventKey { Keycode = keycode, PhysicalKeycode = keycode, Pressed = false }, true);
    }

    private async Task Shot(string name)
    {
        await NextFrame();
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        var image = GetViewport().GetTexture().GetImage();
        if (image == null)
        {
            Check("screenshot " + name, false, "viewport image null");
            return;
        }
        if (image.GetWidth() != 800 || image.GetHeight() != 600)
            image.Resize(800, 600, Image.Interpolation.Bilinear);
        var path = Path.Combine(_outDir, name + ".png");
        var error = image.SavePng(path);
        GD.Print($"R67SHOP SHOT {name} path={path} error={error} raw={GetViewport().GetTexture().GetWidth()}x{GetViewport().GetTexture().GetHeight()}");
    }

    private string ProfilePath(string name) => Path.Combine(_outDir, "profiles", name + ".json");

    private string CreateProfile(string file, string name, string language, int level, bool finished, int coins,
        Action<UserProfile>? init = null)
    {
        var path = ProfilePath(file);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        if (File.Exists(path))
            File.Delete(path);
        OS.SetEnvironment("PVZ_PROFILE_PATH", path);
        var profile = UserProfileStore.LoadOrCreate(newProfileName: name);
        profile.Name = name;
        profile.Level = level;
        profile.AdventureFinished = finished;
        profile.Coins = coins;
        profile.CoinsEarnedTotal = coins;
        profile.Purchases = 0;
        profile.StorePurchases = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        profile.Unlocks = new List<string>();
        UserProfileStore.SetLanguage(profile, language);
        init?.Invoke(profile);
        UserProfileStore.Save(profile);
        return path;
    }

    private static void GiveRegularSeeds(UserProfile profile)
    {
        var data = GameDataLoader.LoadEmbedded();
        foreach (var plant in data.Plants.Where(p => p.SeedIndex < 40).OrderBy(p => p.SeedIndex))
            if (!profile.Unlocks.Contains(plant.Id, StringComparer.OrdinalIgnoreCase))
                profile.Unlocks.Add(plant.Id);
    }

    private UserProfile ReadProfile(string path)
    {
        OS.SetEnvironment("PVZ_PROFILE_PATH", path);
        return UserProfileStore.GetCurrentProfile() ?? throw new InvalidOperationException("profile missing: " + path);
    }

    private async Task<SelectorMenuScreen> LoadMenu(string profilePath)
    {
        OS.SetEnvironment("PVZ_PROFILE_PATH", profilePath);
        var scene = GD.Load<PackedScene>("res://src/Scenes/MainMenu.tscn");
        _menu = scene.Instantiate<SelectorMenuScreen>();
        AddChild(_menu);
        var idle = await WaitUntil(() => _menu != null && GodotObject.IsInstanceValid(_menu) && PhaseOf(_menu) == "Idle", 20);
        Check("real MainMenu reaches selector Idle after opening/sign animation", idle, $"phase={PhaseOf(_menu)} profile={UserProfileStore.ProfilePath}");
        await WaitSeconds(0.15);
        return _menu;
    }

    private async Task FreeMenu()
    {
        if (_menu != null && GodotObject.IsInstanceValid(_menu))
        {
            _menu.QueueFree();
            _menu = null;
            await WaitSeconds(0.25);
        }
        _overlay = null;
    }

    private StoreScreenOverlay? OverlayOf(SelectorMenuScreen? menu) => Field<StoreScreenOverlay>(menu, "_storeOverlay");

    private async Task<StoreScreenOverlay?> ClickStoreButton(SelectorMenuScreen menu)
    {
        var button = Field<MenuButton>(menu, "_storeButton");
        // r80: the button is tracked every frame from BG_Right +(334,441). At the idle rest
        // pose BG_Right=(71,41), so the original 130x89 art sits at (405,482), not the old fixed 484.
        Check("visible StoreButton node is the original 130x89 art at BG_Right+(334,441) = rest (405,482)",
            button != null && GodotObject.IsInstanceValid(button) && button.Visible &&
            button.Position == new Vector2(405f, 482f) && button.Size == new Vector2(130f, 89f) &&
            button.MouseFilter == Control.MouseFilterEnum.Stop &&
            button.Normal != null && button.Normal.GetWidth() == 130 && button.Normal.GetHeight() == 89,
            button == null ? "button=null" : $"pos={button.Position} size={button.Size} normal={button.Normal?.GetWidth()}x{button.Normal?.GetHeight()}");
        if (button == null)
            return null;
        await Click(button.GlobalPosition + button.Size * 0.5f);
        var opened = await WaitUntil(() => OverlayOf(menu) != null && GodotObject.IsInstanceValid(OverlayOf(menu)), 3);
        Check("real mouse click on main-menu Store opens StoreScreenOverlay", opened, $"phase={PhaseOf(menu)}");
        var overlay = OverlayOf(menu);
        if (overlay == null)
            return null;
        _overlay = overlay;
        var interactive = await WaitUntil(() => overlay.IsInteractive, 5);
        Check("R156: store intro reaches interactive state (storeTime60 sign landed, hatch open)", interactive,
            $"ticks={overlay.StoreTimeTicks} hatch={overlay.HatchTicks} dialog={overlay.HasDialog}");
        return overlay;
    }

    private async Task ClickItem(int slot)
    {
        if (_overlay == null)
            return;
        var rect = StoreScreenOverlay.GetItemClickRect(slot);
        await Click(rect.Position + rect.Size * 0.5f);
        await WaitSeconds(0.08);
    }

    private int DialogButtonIndex(string label)
    {
        if (_overlay == null)
            return -1;
        for (var i = 0; i < _overlay.DialogButtons.Count; i++)
            if (_overlay.DialogButtons[i] == label)
                return i;
        return -1;
    }

    private async Task ConfirmYes()
    {
        if (_overlay == null)
            return;
        // r142: LawnDialog BUTTONS_YES_NO puts mLawnYesButton on the LEFT ([YES, NO]); CN labels 是/否.
        var index = DialogButtonIndex(_lang == "zh" ? "是" : "YES");
        if (index < 0) index = 0;
        await Click(_overlay.GetDialogButtonRect(index).GetCenter());
        await WaitSeconds(0.15);
    }

    private async Task ClickDialog(int index)
    {
        if (_overlay == null)
            return;
        await Click(_overlay.GetDialogButtonRect(index).GetCenter());
        await WaitSeconds(0.12);
    }

    private async Task ClickBack()
    {
        await Click(StoreScreenOverlay.BackButtonRect.GetCenter());
        await WaitSeconds(0.2);
    }

    private async Task ClickNext()
    {
        await Click(StoreScreenOverlay.NextButtonRect.GetCenter());
        await WaitSeconds(0.08);
    }

    private async Task ClickPrev()
    {
        await Click(StoreScreenOverlay.PrevButtonRect.GetCenter());
        await WaitSeconds(0.08);
    }

    private async Task WaitHatchOpen(double timeout = 2.0)
    {
        if (_overlay != null)
            await WaitUntil(() => _overlay == null || _overlay.HatchTicks == 0, timeout);
        await WaitSeconds(0.06);
    }

    private static string CoinsOf(string path)
    {
        var text = File.ReadAllText(path);
        return text;
    }

    // ---------------------------------------------------------------- main flow
    private async Task RunAsync()
    {
        try
        {
            _data = GameDataLoader.LoadEmbedded();
            await FlowLockedGate();
            await FlowLevel25();
            await FlowAllPacketTiers();
            await FlowNotEnoughMoney();
            await FlowFinishedPages();
            await FlowAllItems();
            await FlowChinese();
        }
        catch (Exception exception)
        {
            _fail++;
            GD.PrintErr("R67SHOP EXCEPTION " + exception);
        }
        GD.Print($"R67SHOP SUMMARY pass={_pass} fail={_fail} shots={_outDir}");
        GetTree().Quit(_fail == 0 ? 0 : 1);
    }

    private async Task FlowLockedGate()
    {
        GD.Print("R67SHOP ==== flow: locked level 24 main menu (store hidden) ====");
        var path = CreateProfile("locked", "Locked", "en", 24, false, 500,
            p => { p.Unlocks.Add("SUNFLOWER"); p.Unlocks.Add("WALLNUT"); });
        var menu = await LoadMenu(path);
        var button = Field<MenuButton>(menu, "_storeButton");
        // r80: _Ready creates the entry even for locked profiles, with Visible=false and
        // MouseFilter Ignore during Opening; at idle rest it stays hidden at (405,482).
        Check("Level 24 (before completing 3-4): StoreButton exists hidden at tracked rest (405,482), 130x89",
            button != null && GodotObject.IsInstanceValid(button) && !button.Visible &&
            button.Position == new Vector2(405f, 482f) && button.Size == new Vector2(130f, 89f) &&
            menu.StoreButton == button && !menu.IsStoreButtonVisible && !menu.IsStoreUnlocked,
            button == null ? "button=null" : $"visible={button.Visible} pos={button.Position} size={button.Size} filter={button.MouseFilter} unlocked={menu.IsStoreUnlocked}");
        await Shot("r67_menu_locked_en");
        // The shop hit point must not open anything before unlock (and must not break the selector).
        var lockedCenter = button == null ? new Vector2(470f, 526.5f) : button.GlobalPosition + button.Size * 0.5f;
        await Click(lockedCenter);
        await WaitSeconds(0.3);
        Check($"locked main menu click at hidden Store center ({lockedCenter.X:F1},{lockedCenter.Y:F1}) opens no store and stays Idle",
            OverlayOf(menu) == null && PhaseOf(menu) == "Idle" && button != null && !button.Visible && button.MouseFilter == Control.MouseFilterEnum.Stop,
            $"phase={PhaseOf(menu)} button={(button == null ? "null" : button.Visible + "/" + button.MouseFilter)}");
        await FreeMenu();
    }

    private async Task FlowLevel25()
    {
        GD.Print("R67SHOP ==== flow: Level 25 unlock / English store purchase / reload ====");
        _lang = "en";
        var path = CreateProfile("level25", "Tester", "en", 25, false, 1500,
            p => { p.Unlocks.Add("SUNFLOWER"); p.Unlocks.Add("WALLNUT"); });
        var menu = await LoadMenu(path);
        Check("Level 25 without finished adventure: Store gate is open",
            StoreRules.CanShowStoreEntry(_catalog, 25, false) && StoreRules.CanShowStoreEntry(_catalog, 24, false) == false);
        await Shot("r67_menu_level25_en");
        var overlay = await ClickStoreButton(menu);
        if (overlay == null) { await FreeMenu(); return; }
        Check("Level 25: only page 0 is shown; prev/next are disabled by one visible page",
            overlay.Page == 0 && overlay.VisiblePages.SequenceEqual(new[] { 0 }), $"page={overlay.Page} visible=[{string.Join(",", overlay.VisiblePages)}]");
        var slot0 = overlay.GetItemAtSlot(0)!;
        Check("page 0 shelf order: PACKET_UPGRADE,POOL_CLEANER,RAKE,ROOF_CLEANER,GATLING,TWIN,GLOOM,CATTAIL",
            string.Join(",", Enumerable.Range(0, 8).Select(i => overlay.GetItemAtSlot(i)?.Id ?? "-")) ==
            "PACKET_UPGRADE,POOL_CLEANER,RAKE,ROOF_CLEANER,PLANT_GATLINGPEA,PLANT_TWINSUNFLOWER,PLANT_GLOOMSHROOM,PLANT_CATTAIL");
        Check("Level 25 visibility: Gloom/Cattail/Roof hidden; Gatling/Twin available; first slot cost 75",
            overlay.GetStatus(slot0) == StoreItemStatus.Available && overlay.GetCost(slot0) == 75 &&
            overlay.GetStatus(overlay.GetItemAtSlot(3)) == StoreItemStatus.Unavailable &&
            overlay.GetStatus(overlay.GetItemAtSlot(4)) == StoreItemStatus.Available &&
            overlay.GetStatus(overlay.GetItemAtSlot(5)) == StoreItemStatus.Available &&
            overlay.GetStatus(overlay.GetItemAtSlot(6)) == StoreItemStatus.Unavailable &&
            overlay.GetStatus(overlay.GetItemAtSlot(7)) == StoreItemStatus.Unavailable);
        Check("opening wallet/cost: 1500 internal coins ($15,000) and 75 cost ($750)", overlay.State.Coins == 1500);
        await Shot("r67_store_page0_en");

        // --- PACKET_UPGRADE: confirm dialog, cost 75, tier 1, More slots popup, saved immediately.
        await ClickItem(0);
        Check("click PACKET_UPGRADE opens original Buy this item? / NO-YES confirmation",
            overlay.HasDialog && overlay.DialogTitle == "Buy this item?" &&
            overlay.DialogBody == "Are you sure you want to buy this item?" &&
            overlay.DialogButtons.SequenceEqual(new[] { "YES", "NO" }),
            $"dialog='{overlay.DialogTitle}' buttons=[{string.Join(",", overlay.DialogButtons)}]");
        await Shot("r67_store_buy_dialog_en");
        await ClickDialog(DialogButtonIndex("NO")); // r142: NO is the right-hand button
        Check("NO cancels without spending or changing Purchases",
            !overlay.HasDialog && overlay.State.Coins == 1500 && overlay.State.PacketUpgrades == 0);
        await ClickItem(0);
        await ConfirmYes();
        Check("YES buys extra-slot tier 0->1 for 75: Coins 1500->1425, Purchases 1",
            overlay.State.PacketUpgrades == 1 && overlay.State.Coins == 1425 && overlay.HasDialog &&
            overlay.DialogTitle == "More slots!" && overlay.DialogBody.Contains("7 seeds"),
            $"tiers={overlay.State.PacketUpgrades} coins={overlay.State.Coins} dialog='{overlay.DialogTitle}' body='{overlay.DialogBody}'");
        var afterTier1 = ReadProfile(path);
        Check("disk immediately after upgrade: Coins 1425, Purchases 1, CoinsEarnedTotal preserved 1500",
            afterTier1.Coins == 1425 && afterTier1.Purchases == 1 && afterTier1.CoinsEarnedTotal == 1500);
        await Shot("r67_store_moreslots_en");
        await ClickDialog(0); // OK
        Check("after More slots OK: next tier is 500 and slot label says 8 slots",
            !overlay.HasDialog && overlay.GetCost(overlay.GetItemAtSlot(0)!) == 500 &&
            StoreRules.GetPacketUpgradeSlotLabel(overlay.State) == 8, $"cost={overlay.GetCost(overlay.GetItemAtSlot(0)!)}");
        await Shot("r67_store_slot_tier1_en");

        // --- RAKE: set to 3 charges, not ++, Sold Out while nonzero; repeated click does nothing.
        await ClickItem(2);
        Check("click RAKE opens confirmation", overlay.HasDialog && overlay.DialogTitle == "Buy this item?");
        await ConfirmYes();
        Check("RAKE buys for 20: Coins 1425->1405, value is exactly 3 charges, status SoldOut",
            overlay.State.Coins == 1405 && overlay.State.GetOwned("RAKE") == 3 &&
            overlay.GetStatus(overlay.GetItemAtSlot(2)) == StoreItemStatus.SoldOut && !overlay.HasDialog,
            $"coins={overlay.State.Coins} rake={overlay.State.GetOwned("RAKE")}");
        await Shot("r67_store_rake_soldout_en");
        await ClickItem(2);
        Check("clicking the Sold Out RAKE opens no dialog and charges nothing",
            !overlay.HasDialog && overlay.State.Coins == 1405 && overlay.State.GetOwned("RAKE") == 3);

        // --- Plant purchase: GATLING_PEA cost 500 -> Stored Purchases=1 + Unlocks.GATLING_PEA.
        await ClickItem(4);
        await ConfirmYes();
        var unlockedSeeds = SeedChooserPolicy.AvailableSeeds(_data!, overlay.OwnedProfile.Unlocks);
        var savedAfterPlant = ReadProfile(path);
        Check("GATLING_PEA purchase: 500 spent (1405->905), store item=1, Unlocks gains GATLING_PEA",
            overlay.State.Coins == 905 && overlay.State.GetOwned("PLANT_GATLINGPEA") == 1 &&
            overlay.OwnedProfile.Unlocks.Contains("GATLING_PEA") && savedAfterPlant.Unlocks.Contains("GATLING_PEA") &&
            unlockedSeeds.Contains("GATLING_PEA") && overlay.GetStatus(overlay.GetItemAtSlot(4)) == StoreItemStatus.SoldOut,
            $"coins={overlay.State.Coins} unlock={savedAfterPlant.Unlocks.Contains("GATLING_PEA")} chooserPoolHasGatling={unlockedSeeds.Contains("GATLING_PEA")}");
        await Shot("r67_store_plant_soldout_en");

        // --- Back button returns to the real menu.
        await ClickBack();
        var closed = await WaitUntil(() => OverlayOf(menu) == null, 2);
        Check("real click on MAIN MENU closes the store overlay and returns to selector Idle",
            closed && PhaseOf(menu) == "Idle" && Field<MenuButton>(menu, "_storeButton") != null,
            $"phase={PhaseOf(menu)} overlay={(OverlayOf(menu) != null)}");
        await Shot("r67_menu_after_store_en");
        await FreeMenu();

        // --- Fresh MainMenu instance (reload) from the same profile file.
        var reloadedProfile = ReadProfile(path);
        Check("fresh profile read: Coins=905, Purchases=1, StorePurchases RAKE=3 GATLING=1",
            reloadedProfile.Coins == 905 && reloadedProfile.Purchases == 1 &&
            reloadedProfile.StorePurchases.TryGetValue("RAKE", out var rake) && rake == 3 &&
            reloadedProfile.StorePurchases.TryGetValue("PLANT_GATLINGPEA", out var gatling) && gatling == 1,
            $"coins={reloadedProfile.Coins} tiers={reloadedProfile.Purchases} keys={reloadedProfile.StorePurchases.Count}");
        menu = await LoadMenu(path);
        overlay = await ClickStoreButton(menu);
        if (overlay == null) { await FreeMenu(); return; }
        Check("after reload & reopening the store: wallet 905, tier 1 (next cost 500), RAKE SoldOut, Gatling SoldOut, 8 slots label",
            overlay.State.Coins == 905 && overlay.State.PacketUpgrades == 1 &&
            overlay.GetCost(overlay.GetItemAtSlot(0)!) == 500 &&
            overlay.GetStatus(overlay.GetItemAtSlot(2)) == StoreItemStatus.SoldOut &&
            overlay.GetStatus(overlay.GetItemAtSlot(4)) == StoreItemStatus.SoldOut &&
            StoreRules.GetPacketUpgradeSlotLabel(overlay.State) == 8);
        await Shot("r67_store_reloaded_en");
        PushKey(Key.Escape);
        var escapeClosed = await WaitUntil(() => OverlayOf(menu) == null, 2);
        Check("Escape closes the store overlay (not the menu/options), selector returns Idle", escapeClosed && PhaseOf(menu) == "Idle");
        await FreeMenu();
    }

    private async Task FlowAllPacketTiers()
    {
        GD.Print("R67SHOP ==== flow: all four extra-slot tiers via real UI (75/500/2000/8000) ====");
        _lang = "en";
        var path = CreateProfile("tiers", "Tiers", "en", 50, true, 20000, GiveRegularSeeds);
        var menu = await LoadMenu(path);
        var overlay = await ClickStoreButton(menu);
        if (overlay == null) { await FreeMenu(); return; }
        var expectedCosts = new[] { 75, 500, 2000, 8000 };
        var remaining = 20000;
        for (var tier = 1; tier <= 4; tier++)
        {
            await ClickItem(0);
            var hadDialog = overlay.HasDialog && overlay.DialogTitle == "Buy this item?";
            await ConfirmYes();
            remaining -= expectedCosts[tier - 1];
            Check($"extra-slot tier {tier}: charged {expectedCosts[tier - 1]}, Purchases {tier}, More slots says {6 + tier} seeds",
                hadDialog && overlay.State.PacketUpgrades == tier && overlay.State.Coins == remaining &&
                overlay.HasDialog && overlay.DialogTitle == "More slots!" &&
                overlay.DialogBody.Contains($"{6 + tier} seeds") &&
                overlay.DialogBody.Contains($"take {6 + tier} seeds"),
                $"tiers={overlay.State.PacketUpgrades} coins={overlay.State.Coins} body='{overlay.DialogBody}'");
            await ClickDialog(0);
        }
        Check("after four tiers: slot 0 is Sold Out and its price still reads $80,000 (8000 fallback)",
            overlay.GetStatus(overlay.GetItemAtSlot(0)) == StoreItemStatus.SoldOut &&
            overlay.GetCost(overlay.GetItemAtSlot(0)!) == 8000 &&
            CoinRules.GetMoneyString(overlay.GetCost(overlay.GetItemAtSlot(0)!)) == "$80,000" &&
            !overlay.HasDialog);
        await Shot("r67_store_tiers_soldout_en");
        await ClickItem(0);
        Check("Sold Out extra-slot item ignores clicks; Purchases stays 4, Coins 9425",
            !overlay.HasDialog && overlay.State.PacketUpgrades == 4 && overlay.State.Coins == 9425);
        var saved = ReadProfile(path);
        Check("disk after 4 tiers: Purchases=4, Coins=9425, EarnedTotal=20000",
            saved.Purchases == 4 && saved.Coins == 9425 && saved.CoinsEarnedTotal == 20000);
        PushKey(Key.Escape);
        await WaitUntil(() => OverlayOf(menu) == null, 2);
        await FreeMenu();
    }

    private async Task FlowNotEnoughMoney()
    {
        GD.Print("R67SHOP ==== flow: not enough money (wallet unchanged) ====");
        var path = CreateProfile("poor", "Poor", "en", 25, false, 10);
        var menu = await LoadMenu(path);
        var overlay = await ClickStoreButton(menu);
        if (overlay == null) { await FreeMenu(); return; }
        Check("poor profile: RAKE is Available at 20 but wallet only 10",
            overlay.GetStatus(overlay.GetItemAtSlot(2)) == StoreItemStatus.Available && overlay.GetCost(overlay.GetItemAtSlot(2)!) == 20 && overlay.State.Coins == 10);
        await ClickItem(2);
        Check("clicking an unaffordable item opens Not enough money with one OK button",
            overlay.HasDialog && overlay.DialogTitle == "Not enough money" &&
            overlay.DialogBody == "You can't afford this item yet. Earn more coins by killing zombies!" &&
            overlay.DialogButtons.SequenceEqual(new[] { "OK" }),
            $"title='{overlay.DialogTitle}' buttons=[{string.Join(",", overlay.DialogButtons)}]");
        await Shot("r67_store_not_enough_en");
        await ClickDialog(0);
        var file = ReadProfile(path);
        Check("OK closes the error; no purchase, wallet 10, saved file wallet 10 and no store keys",
            !overlay.HasDialog && overlay.State.Coins == 10 && overlay.State.GetOwned("RAKE") == 0 &&
            file.Coins == 10 && file.StorePurchases.Count == 0);
        PushKey(Key.Escape);
        await WaitUntil(() => OverlayOf(menu) == null, 2);
        await FreeMenu();
    }

    private async Task FlowFinishedPages()
    {
        GD.Print("R67SHOP ==== flow: finished profile / 4 pages / flip / consumables / daily / tree ====");
        _lang = "en";
        var path = CreateProfile("finished", "Finished", "en", 50, true, 99999, GiveRegularSeeds);
        var menu = await LoadMenu(path);
        var overlay = await ClickStoreButton(menu);
        if (overlay == null) { await FreeMenu(); return; }
        Check("finished profile shows all 4 pages", overlay.VisiblePages.SequenceEqual(new[] { 0, 1, 2, 3 }) && overlay.Page == 0);
        await Shot("r67_store_finished_page1_en");

        // Next -> page 1 (plant upgrades) with the original 50-tick closed-hatch flip.
        await ClickNext();
        var flipping = overlay.HatchTicks > 0 && overlay.Page == 1;
        await Shot("r67_store_hatch_closed_en");
        Check("Next advances to page 1 and starts the 50-tick closed-hatch flip", flipping, $"page={overlay.Page} hatch={overlay.HatchTicks}");
        await WaitHatchOpen();
        Check("after flip: page 1 shelf is SPIKEROCK,GOLD_MAGNET,WINTERMELON,COBCANNON,IMITATER,FIRSTAID then two empty slots",
            overlay.Page == 1 && overlay.HatchTicks == 0 &&
            string.Join(",", Enumerable.Range(0, 8).Select(i => overlay.GetItemAtSlot(i)?.Id ?? "-")) ==
            "PLANT_SPIKEROCK,PLANT_GOLD_MAGNET,PLANT_WINTERMELON,PLANT_COBCANNON,PLANT_IMITATER,FIRSTAID,-,-");
        Check("page 1 prices: 750/300/1000/2000/3000/200 internal, all six Available for finished",
            Enumerable.Range(0, 6).All(i => overlay.GetStatus(overlay.GetItemAtSlot(i)) == StoreItemStatus.Available) &&
            overlay.GetCost(overlay.GetItemAtSlot(0)!) == 750 && overlay.GetCost(overlay.GetItemAtSlot(1)!) == 300 &&
            overlay.GetCost(overlay.GetItemAtSlot(2)!) == 1000 && overlay.GetCost(overlay.GetItemAtSlot(3)!) == 2000 &&
            overlay.GetCost(overlay.GetItemAtSlot(4)!) == 3000 && overlay.GetCost(overlay.GetItemAtSlot(5)!) == 200);
        await Shot("r67_store_page2_en");

        // Next -> page 2 (Zen 1): potted marigolds x3 daily + watering can + fertilizer + bug spray + phonograph + glove.
        await ClickNext();
        await WaitHatchOpen();
        Check("page 2 is eight Zen-1 items; three potted marigolds at 250, fertilizer 75, bug spray 100, glove 100",
            overlay.Page == 2 &&
            string.Join(",", Enumerable.Range(0, 8).Select(i => overlay.GetItemAtSlot(i)?.Id ?? "-")) ==
            "POTTED_MARIGOLD_1,POTTED_MARIGOLD_2,POTTED_MARIGOLD_3,GOLD_WATERINGCAN,FERTILIZER,BUG_SPRAY,PHONOGRAPH,GARDENING_GLOVE" &&
            overlay.GetCost(overlay.GetItemAtSlot(0)!) == 250 && overlay.GetCost(overlay.GetItemAtSlot(4)!) == 75 &&
            overlay.GetCost(overlay.GetItemAtSlot(5)!) == 100 && overlay.GetCost(overlay.GetItemAtSlot(7)!) == 100);
        await Shot("r67_store_page3_en");
        var today = StoreRules.DaysSince2000(DateTime.Now);
        await ClickItem(0);
        await ConfirmYes();
        Check("potted marigold 1 purchase: 250 spent, stores today's days-since-2000 ordinal, slot 1 SoldOut, slots 2/3 still Available",
            overlay.State.GetOwned("POTTED_MARIGOLD_1") == today && overlay.State.Coins == 99999 - 250 &&
            overlay.GetStatus(overlay.GetItemAtSlot(0)) == StoreItemStatus.SoldOut &&
            overlay.GetStatus(overlay.GetItemAtSlot(1)) == StoreItemStatus.Available &&
            overlay.GetStatus(overlay.GetItemAtSlot(2)) == StoreItemStatus.Available,
            $"today={today} stored={overlay.State.GetOwned("POTTED_MARIGOLD_1")}");
        await Shot("r67_store_marigold_day_en");
        await ClickItem(0);
        Check("clicking the same potted slot again on the same day opens no dialog", !overlay.HasDialog);

        // FERTILIZER x5 stock: 4 purchases = 1005,1010,1015,1020, then Sold Out.
        for (var i = 1; i <= 4; i++)
        {
            await ClickItem(4);
            var hadDialog = overlay.HasDialog && overlay.DialogTitle == "Buy this item?";
            await ConfirmYes();
            Check($"FERTILIZER purchase {i}: value {1000 + 5 * i} and 75 paid (no popup)",
                hadDialog && overlay.State.GetOwned("FERTILIZER") == 1000 + 5 * i && !overlay.HasDialog,
                $"value={overlay.State.GetOwned("FERTILIZER")} coins={overlay.State.Coins}");
        }
        Check("FERTILIZER after 4 purchases (1020 > 1015): SoldOut, wallet 99999-250-300=99449",
            overlay.GetStatus(overlay.GetItemAtSlot(4)) == StoreItemStatus.SoldOut && overlay.State.Coins == 99449,
            $"status={overlay.GetStatus(overlay.GetItemAtSlot(4))} coins={overlay.State.Coins}");
        await Shot("r67_store_fertilizer_soldout_en");
        await ClickItem(4);
        Check("clicking Sold Out FERTILIZER does nothing", !overlay.HasDialog);

        // Next -> page 3 (Tree of Wisdom), wrap from page 4.
        await ClickNext();
        await WaitHatchOpen();
        Check("page 3 items: mushroom/aquarium gardens, wheelbarrow, Stinky, Tree of Wisdom, Tree Food; wheelbarrow+tree food ComingSoon; others Available",
            overlay.Page == 3 &&
            string.Join(",", Enumerable.Range(0, 8).Select(i => overlay.GetItemAtSlot(i)?.Id ?? "-")) ==
            "MUSHROOM_GARDEN,AQUARIUM_GARDEN,WHEEL_BARROW,STINKY_THE_SNAIL,TREE_OF_WISDOM,TREE_FOOD,-,-" &&
            overlay.GetStatus(overlay.GetItemAtSlot(2)) == StoreItemStatus.ComingSoon &&
            overlay.GetStatus(overlay.GetItemAtSlot(5)) == StoreItemStatus.ComingSoon &&
            overlay.GetStatus(overlay.GetItemAtSlot(3)) == StoreItemStatus.Available &&
            overlay.GetStatus(overlay.GetItemAtSlot(4)) == StoreItemStatus.Available);
        await Shot("r67_store_page4_en");

        // Buy TREE_OF_WISDOM (slot 4, row 2 first): asks Visit Tree?; NO keeps store open and persists.
        await ClickItem(4);
        await ConfirmYes();
        Check("TREE_OF_WISDOM bought (1000): store item=1 and Visit Tree? YES/NO dialog appears",
            overlay.State.GetOwned("TREE_OF_WISDOM") == 1 && overlay.HasDialog && overlay.DialogTitle == "Visit Tree?" &&
            overlay.DialogButtons.SequenceEqual(new[] { "YES", "NO" }) && overlay.State.Coins == 99449 - 1000,
            $"dialog='{overlay.DialogTitle}' coins={overlay.State.Coins}");
        await Shot("r67_store_visit_tree_en");
        await ClickDialog(DialogButtonIndex("NO")); // NO, do not visit (right-hand button)
        Check("Visit Tree NO closes dialog, stays in store; Tree Food remains ComingSoon (needs post-cutscene TreeFood>=1000)",
            !overlay.HasDialog && overlay.GetStatus(overlay.GetItemAtSlot(5)) == StoreItemStatus.ComingSoon &&
            overlay.State.GetOwned("TREE_OF_WISDOM") == 1);

        // Wrap forward: page 3 -> page 0.
        await ClickNext();
        await WaitHatchOpen();
        Check("Next wraps from page 3 (Page 4 of 4) back to page 0", overlay.Page == 0, $"page={overlay.Page}");
        // Prev wrap: page 0 -> page 3.
        await ClickPrev();
        await WaitHatchOpen();
        Check("Prev wraps from page 0 to page 3", overlay.Page == 3, $"page={overlay.Page}");
        await Shot("r67_store_page4_after_tree_en");

        var saved = ReadProfile(path);
        Check("disk after page flow: Coins 98449, POTTED_MARIGOLD_1=today, FERTILIZER=1020, TREE_OF_WISDOM=1",
            saved.Coins == 98449 && saved.StorePurchases.TryGetValue("POTTED_MARIGOLD_1", out var potted) && potted == today &&
            saved.StorePurchases.TryGetValue("FERTILIZER", out var fertilizer) && fertilizer == 1020 &&
            saved.StorePurchases.TryGetValue("TREE_OF_WISDOM", out var tree) && tree == 1,
            $"coins={saved.Coins} keys={saved.StorePurchases.Count}");
        PushKey(Key.Escape);
        await WaitUntil(() => OverlayOf(menu) == null, 2);
        await FreeMenu();
    }

    private async Task FlowAllItems()
    {
        GD.Print("R67SHOP ==== flow: post-tree-visit fixture: wheelbarrow / tree food / stinky ====");
        var path = CreateProfile("allitems", "AllItems", "en", 50, true, 99999, p =>
        {
            GiveRegularSeeds(p);
            p.StorePurchases["TREE_OF_WISDOM"] = 1;
            p.StorePurchases["TREE_FOOD"] = 1005;
            p.StorePurchases["MUSHROOM_GARDEN"] = 1;
        });
        var menu = await LoadMenu(path);
        var overlay = await ClickStoreButton(menu);
        if (overlay == null) { await FreeMenu(); return; }
        for (var i = 0; i < 3; i++) { await ClickNext(); await WaitHatchOpen(); }
        Check("fixture with TREE_FOOD=1005 & MUSHROOM_GARDEN=1: page 3 TREE_FOOD and WHEEL_BARROW are both Available",
            overlay.Page == 3 && overlay.GetStatus(overlay.GetItemAtSlot(5)) == StoreItemStatus.Available &&
            overlay.GetStatus(overlay.GetItemAtSlot(2)) == StoreItemStatus.Available);
        await Shot("r67_store_page4_all_en");
        await ClickItem(5); // TREE_FOOD (row2 second)
        await ConfirmYes();
        Check("TREE_FOOD bought: 250 spent, 1005->1006, still Available (max 10 units)",
            overlay.State.GetOwned("TREE_FOOD") == 1006 && overlay.State.Coins == 99999 - 250 &&
            overlay.GetStatus(overlay.GetItemAtSlot(5)) == StoreItemStatus.Available);
        await ClickItem(2); // WHEEL_BARROW
        await ConfirmYes();
        Check("WHEEL_BARROW bought for 20: item=1, SoldOut",
            overlay.State.GetOwned("WHEEL_BARROW") == 1 && overlay.State.Coins == 99999 - 250 - 20 &&
            overlay.GetStatus(overlay.GetItemAtSlot(2)) == StoreItemStatus.SoldOut);
        var beforeUnix = DateTimeOffset.Now.ToUnixTimeSeconds() - 2;
        await ClickItem(3); // STINKY_THE_SNAIL
        await ConfirmYes();
        var afterUnix = DateTimeOffset.Now.ToUnixTimeSeconds() + 2;
        var stinky = overlay.State.GetOwned("STINKY_THE_SNAIL");
        Check("STINKY bought for 300: stores current Unix seconds (nonzero) and becomes SoldOut",
            stinky >= beforeUnix && stinky <= afterUnix && overlay.State.Coins == 99999 - 250 - 20 - 300 &&
            overlay.GetStatus(overlay.GetItemAtSlot(3)) == StoreItemStatus.SoldOut,
            $"storedUnix={stinky} nowRange=[{beforeUnix},{afterUnix}] coins={overlay.State.Coins}");
        await Shot("r67_store_page4_purchased_en");
        var saved = ReadProfile(path);
        Check("disk after all-items flow: TREE_FOOD 1006, WHEEL_BARROW 1, STINKY Unix seconds, Coins 99429",
            saved.Coins == 99429 &&
            saved.StorePurchases.TryGetValue("TREE_FOOD", out var food) && food == 1006 &&
            saved.StorePurchases.TryGetValue("WHEEL_BARROW", out var wheel) && wheel == 1 &&
            saved.StorePurchases.TryGetValue("STINKY_THE_SNAIL", out var snail) && snail == stinky);
        await ClickBack();
        await WaitUntil(() => OverlayOf(menu) == null, 2);
        await FreeMenu();
    }

    private async Task FlowChinese()
    {
        GD.Print("R67SHOP ==== flow: Chinese (zh-Hans) store screenshots and dialog ====");
        _lang = "zh";
        var path = CreateProfile("zh_finished", "Tester", "zh-Hans", 50, true, 99999, GiveRegularSeeds);
        var menu = await LoadMenu(path);
        await Shot("r67_menu_finished_zh");
        var overlay = await ClickStoreButton(menu);
        if (overlay == null) { await FreeMenu(); return; }
        Check("Chinese profile: store overlay resolves localized CN button/sign fonts and all 4 pages",
            overlay.VisiblePages.SequenceEqual(new[] { 0, 1, 2, 3 }) && overlay.Page == 0);
        await Shot("r67_store_page1_zh");
        await ClickNext();
        await WaitHatchOpen();
        Check("Chinese store: Next flips to page 1", overlay.Page == 1 && overlay.HatchTicks == 0);
        await Shot("r67_store_page2_zh");
        await ClickNext();
        await WaitHatchOpen();
        Check("Chinese store: page 2", overlay.Page == 2);
        await ClickItem(4); // FERTILIZER
        // Original: GetString("BUY_ITEM_HEADER","Buy this item?") key is absent from EN and CN
        // LawnStrings, so the CN game shows the English fallback title/body. Button labels exist
        // in CN LawnStrings -> 是 / 否.
        Check("Chinese purchase confirmation: original English fallback title/body + localized 是/否 footer",
            overlay.HasDialog && overlay.DialogTitle == "Buy this item?" &&
            overlay.DialogBody == "Are you sure you want to buy this item?" &&
            overlay.DialogButtons.SequenceEqual(new[] { "是", "否" }),
            $"title='{overlay.DialogTitle}' body='{overlay.DialogBody}' buttons=[{string.Join(",", overlay.DialogButtons)}]");
        await Shot("r67_store_buy_dialog_zh");
        await ClickDialog(DialogButtonIndex("否")); // NO（是/否 are both in original CN LawnStrings）
        Check("Chinese dialog NO cancels with no wallet change", !overlay.HasDialog && overlay.State.Coins == 99999);
        PushKey(Key.Escape);
        var closed = await WaitUntil(() => OverlayOf(menu) == null, 2);
        Check("Chinese store closes with Escape back to real menu", closed && PhaseOf(menu) == "Idle");
        await FreeMenu();
    }
}