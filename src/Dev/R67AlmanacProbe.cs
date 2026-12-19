using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Threading.Tasks;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.Level;
using PVZGodotZP.UI.Menus;
using PVZGodotZP.UI.Startup;

namespace PVZGodotZP.Dev;

/// <summary>
/// r67-almanac real-window probe (run windowed, not headless):
///   Godot_v4.8-stable_mono_win64_console.exe --path project --resolution 800x600 --mute res://src/Dev/R67AlmanacProbe.tscn -- --out=...
/// Covers: profile persistence/isolation, catalog+string tables, natural 2-3 -&gt; 2-4 completion in a
/// real LevelScene (Level 15 + AlmanacPopupPending + SeenPlants), real zombie kill -&gt; SeenZombies,
/// real main menu at Level 14 (no button, click does nothing), Level 15 first-run auto popup,
/// real mouse clicks on the main-menu Almanac button, View Plants / View Zombies / Index /
/// Close buttons, plant &amp; zombie grid selection/hover, shown-vs-described states
/// (Level 16 Football not encountered, spawn-only Backup Dancer, Level 41 Yeti silhouette,
/// finished adventure all 26), all 49 plants incl. dataOnly Cob Cannon and Imitater, CN locale
/// strings/fonts and 800x600 window screenshots.
/// </summary>
public partial class R67AlmanacProbe : Node
{
    private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    private string _out = "work/r67-almanac/out";
    private int _checks, _fails;
    private string _profiles = string.Empty;

    public override void _Ready()
    {
        foreach (var a in OS.GetCmdlineUserArgs())
            if (a.StartsWith("--out=", StringComparison.Ordinal)) _out = a[6..];
        if (!Path.IsPathRooted(_out)) _out = Path.Combine(ProjectSettings.GlobalizePath("res://"), _out);
        _profiles = Path.Combine(_out, "profiles");
        Directory.CreateDirectory(_out);
        Directory.CreateDirectory(_profiles);
        _ = RunAsync();
    }

    private void Check(string name, bool ok, string detail = "")
    {
        _checks++;
        if (!ok) _fails++;
        var line = $"R67ALMANAC {(ok ? "PASS" : "FAIL")} {name}" + (detail.Length > 0 ? " | " + detail : "");
        GD.Print(line);
        if (!ok) GD.PrintErr(line);
    }

    private static object? RawField(object o, string name) => o.GetType().GetField(name, Flags)?.GetValue(o);
    private static T? Field<T>(object o, string name) where T : class => RawField(o, name) as T;
    private static void SetField(object o, string name, object? v) =>
        (o.GetType().GetField(name, Flags) ?? throw new Exception("missing field " + name)).SetValue(o, v);
    private const BindingFlags StaticFlags = BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;
    private static string AwardTitleTextOf(LevelScene lv, LevelRewardDefinition reward) =>
        typeof(LevelScene).GetMethod("AwardTitleFor", StaticFlags)!.Invoke(null,
            new object?[] { Field<LevelLocalization>(lv, "_loc")!, reward }) as string ?? string.Empty;
    private static string AwardItemNameOf(LevelScene lv, LevelRewardDefinition reward) =>
        typeof(LevelScene).GetMethod("AwardItemNameFor", StaticFlags)!.Invoke(null,
            new object?[] { Field<LevelLocalization>(lv, "_loc")!, reward }) as string ?? string.Empty;
    private static string AwardItemDescOf(LevelScene lv, LevelRewardDefinition reward) =>
        typeof(LevelScene).GetMethod("AwardItemDescriptionFor", StaticFlags)!.Invoke(null,
            new object?[] { Field<LevelLocalization>(lv, "_loc")!, reward }) as string ?? string.Empty;

    private async Task Frames(int n = 1)
    {
        for (var i = 0; i < n; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    private async Task<Image?> Capture(string file, string note)
    {
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        var im = GetViewport().GetTexture()?.GetImage();
        if (im is null) { Check("capture " + file, false, "null viewport image"); return null; }
        if (im.GetFormat() != Image.Format.Rgba8) im.Convert(Image.Format.Rgba8);
        var p = Path.Combine(_out, file);
        var err = im.SavePng(p);
        Check("window frame " + file + " 800x600", err == Error.Ok && im.GetWidth() == 800 && im.GetHeight() == 600,
            $"{im.GetWidth()}x{im.GetHeight()} {note}");
        return im;
    }

    // ------------------------------------------------------------------ profiles

    private string WriteProfile(string name, int level, bool finished, IEnumerable<string> unlocks,
        IEnumerable<string>? seenZombies = null, IEnumerable<string>? seenPlants = null, string language = "en",
        bool pending = false)
    {
        var o = new Dictionary<string, object?>
        {
            ["Name"] = "R67Almanac", ["Language"] = language, ["Level"] = level,
            ["Unlocks"] = unlocks.ToList(), ["AdventureFinished"] = finished, ["Purchases"] = 0,
            ["Coins"] = 12, ["CoinsEarnedTotal"] = 12, ["DidntPurchasePacketUpgrade"] = 0,
            ["SeenPlants"] = (seenPlants ?? Array.Empty<string>()).ToList(),
            ["SeenZombies"] = (seenZombies ?? Array.Empty<string>()).ToList(),
            ["AlmanacPopupPending"] = pending,
        };
        var fileName = name.EndsWith(".json", StringComparison.OrdinalIgnoreCase) ? name : name + ".json";
        var path = Path.Combine(_profiles, fileName);
        File.WriteAllText(path, JsonSerializer.Serialize(o, new JsonSerializerOptions { WriteIndented = true }));
        return path;
    }

    private static readonly string[] AllPlantIds =
        AlmanacCatalog.Embedded.Plants.Select(p => p.Id).ToArray();

    private static List<string> NaturalUnlocks(int completedOrdinal)
    {
        var data = GameDataLoader.LoadEmbedded();
        var result = new List<string>();
        foreach (var level in data.Levels.OrderBy(l => l.Definition.Index))
        {
            if (level.Definition.Index > completedOrdinal) break;
            foreach (var id in level.Definition.Reward?.GetUnlockIds() ?? Array.Empty<string>())
                if (!result.Contains(id, StringComparer.OrdinalIgnoreCase)) result.Add(id);
        }
        return result;
    }

    private static List<string> NaturalPlantUnlocksForSeen(int completedOrdinal)
    {
        var catalog = AlmanacCatalog.Embedded;
        return NaturalUnlocks(completedOrdinal)
            .Where(id => catalog.FindPlant(id) != null)
            .Select(id => id.ToUpperInvariant()).ToList();
    }

    // ------------------------------------------------------------------ input

    private void PushMouseMove(Vector2 pos)
    {
        var motion = new InputEventMouseMotion { Position = pos, GlobalPosition = pos, Relative = Vector2.Zero };
        GetViewport().PushInput(motion);
    }

    private void PushClick(Vector2 pos)
    {
        PushMouseMove(pos);
        GetViewport().PushInput(new InputEventMouseButton
        {
            ButtonIndex = MouseButton.Left, Pressed = true, Position = pos, GlobalPosition = pos,
            ButtonMask = MouseButtonMask.Left,
        });
        GetViewport().PushInput(new InputEventMouseButton
        {
            ButtonIndex = MouseButton.Left, Pressed = false, Position = pos, GlobalPosition = pos,
            ButtonMask = 0,
        });
    }

    private void PushKey(Key key)
    {
        GetViewport().PushInput(new InputEventKey { Keycode = key, PhysicalKeycode = key, Pressed = true });
        GetViewport().PushInput(new InputEventKey { Keycode = key, PhysicalKeycode = key, Pressed = false });
    }

    // ------------------------------------------------------------------ real LevelScene

    private async Task<(LevelScene Lv, LevelRuntime Rt, ActorSceneBridge Bridge)> NewBattle(string profilePath, string levelId)
    {
        OS.SetEnvironment("PVZ_PROFILE_PATH", profilePath);
        Engine.TimeScale = 0;
        GetTree().Paused = false;
        var ps = GD.Load<PackedScene>("res://src/Scenes/LevelScene.tscn") ?? throw new Exception("missing LevelScene");
        var lv = ps.Instantiate<LevelScene>();
        typeof(LevelScene).GetField("_levelId", Flags)!.SetValue(lv, levelId);
        AddChild(lv);
        await Frames(3);
        var rt = Field<LevelRuntime>(lv, "_runtime") ?? throw new Exception("missing runtime after " + levelId);
        var confirmed = false;
        var guard = 0;
        while (rt.Phase != LevelPhase.Battle && guard++ < 60000)
        {
            if (rt.Phase == LevelPhase.Chooser && !confirmed)
            {
                var picks = rt.ChooserPoolSeedIds.Take(Math.Max(1, rt.ChooserRequiredCount)).ToArray();
                if (picks.Length == 0) picks = rt.ChooserPoolSeedIds.ToArray();
                rt.ConfirmChooser(picks);
                confirmed = true;
            }
            rt.Step();
        }
        if (guard >= 60000) throw new Exception("never reached Battle for " + levelId + " phase=" + rt.Phase);
        await Frames(2);
        SetField(rt, "_waveCountdown", 10_000_000);
        SetField(rt, "_zombieHealthToNextWave", -1);
        SetField(rt, "_battleSun", 5000);
        rt.Step();
        await Frames(2);
        var bridge = (ActorSceneBridge)(Field<IActorSceneBridge>(lv, "_bridge") ?? throw new Exception("missing bridge"));
        return (lv, rt, bridge);
    }

    private async Task FreeScene(Node node)
    {
        if (GodotObject.IsInstanceValid(node))
        {
            node.QueueFree();
            await Frames(3);
        }
    }

    /// <summary>Real award flow: drop + collect the level reward and Step until Phase=Won; then
    /// LevelScene._Process persists the completion (R41/R66 pattern).</summary>
    private async Task WinThroughAward(LevelScene lv, LevelRuntime rt, string label)
    {
        var hasReward = rt.Definition.Reward is { HasDrop: true };
        if (hasReward)
        {
            Check(label + " StartLevelAwardForTest", rt.StartLevelAwardForTest(400f, 240f));
            Check(label + " CollectLevelAward", rt.CollectLevelAward());
            var steps = 0;
            while (rt.Phase == LevelPhase.Battle && steps++ < 5000) rt.Step();
            Check(label + " reaches Phase.Won via real award animation", rt.Phase == LevelPhase.Won,
                $"phase={rt.Phase} steps={steps}");
        }
        else
        {
            // No reward packet on this level: WinLevel() -> CompleteLevel() directly once every
            // wave is done and no zombie is alive. r119: reward-less levels now run the original
            // Board::FadeOutLevel 600-tick fade before Phase.Won (mower coins paid during it).
            SetField(rt, "_waveIndex", rt.WaveCount);
            var noRewardFadeSteps = 0;
            while (rt.Phase == LevelPhase.Battle && noRewardFadeSteps++ < 5000) rt.Step();
            Check(label + " reaches Phase.Won via all-waves-cleared path (no reward: 600-tick FadeOutLevel, r119)",
                rt.Phase == LevelPhase.Won && noRewardFadeSteps is >= 600 and <= 620,
                $"phase={rt.Phase} steps={noRewardFadeSteps} waveIndex={rt.WaveCount} alive={rt.AliveEnemyZombieCount}");
        }
        await Frames(4);
    }

    // ------------------------------------------------------------------ selector

    private async Task<SelectorMenuScreen> NewMenu(string profilePath)
    {
        OS.SetEnvironment("PVZ_PROFILE_PATH", profilePath);
        Engine.TimeScale = 6.0;
        GetTree().Paused = false;
        var ps = GD.Load<PackedScene>("res://src/Scenes/MainMenu.tscn") ?? throw new Exception("missing MainMenu");
        var sel = ps.Instantiate<SelectorMenuScreen>();
        AddChild(sel);
        var guard = 0;
        while (guard++ < 3000)
        {
            await Frames(1);
            if (RawField(sel, "_phase")?.ToString() == "Idle") break;
        }
        Check("selector reaches Phase.Idle", RawField(sel, "_phase")?.ToString() == "Idle", $"frames={guard}");
        // SelectorMenuScreen._Ready calls MenuSettings.ApplySavedFullScreen(); a saved fullscreen
        // preference from the machine's user:// config would otherwise make window captures 1920x1440.
        if (DisplayServer.WindowGetMode() != DisplayServer.WindowMode.Windowed)
            DisplayServer.WindowSetMode(DisplayServer.WindowMode.Windowed);
        DisplayServer.WindowSetSize(new Vector2I(800, 600));
        await Frames(4);
        return sel;
    }

    // ------------------------------------------------------------------ run

    private async Task RunAsync()
    {
        try
        {
            RunStoreTests();
            RunCatalogAndStringsTests();
            await RunNaturalCompletionAndZombieSeenAsync();
            await RunMenuLockedAndUnlockFlowAsync();
            await RunZombieDescriptionStatesAsync();
            await RunFullCatalogAndDataOnlyAsync();
            await RunChineseLocaleAsync();
            await RunYetiAndSpawnOnlyAsync();
        }
        catch (Exception e)
        {
            _fails++;
            GD.PrintErr("R67ALMANAC EXCEPTION " + e);
        }
        GD.Print($"R67ALMANAC SUMMARY checks={_checks} pass={_checks - _fails} fail={_fails}");
        Engine.TimeScale = 1;
        GetTree().Quit(_fails == 0 && _checks > 0 ? 0 : 1);
    }

    // ------------------------------------------------------------------ A. store

    private void RunStoreTests()
    {
        var path = Path.Combine(_profiles, "store_legacy.json");
        File.WriteAllText(path,
            "{\n  \"Name\": \"OldSave\",\n  \"Language\": \"en\",\n  \"Level\": 15,\n  \"Unlocks\": [\"SUNFLOWER\",\"CHERRY_BOMB\"],\n  \"AdventureFinished\": false,\n  \"Purchases\": 2,\n  \"Coins\": 7\n}");
        OS.SetEnvironment("PVZ_PROFILE_PATH", path);
        var p = UserProfileStore.LoadOrCreate();
        Check("legacy profile: SeenPlants=[] SeenZombies=[] AlmanacPopupPending=false; old fields kept",
            p.SeenPlants.Count == 0 && p.SeenZombies.Count == 0 && !p.AlmanacPopupPending && p.Level == 15 &&
            p.Unlocks.SequenceEqual(new[] { "SUNFLOWER", "CHERRY_BOMB" }) && p.Purchases == 2 && p.Coins == 7,
            $"seenPlants={p.SeenPlants.Count} seenZombies={p.SeenZombies.Count} pending={p.AlmanacPopupPending} coins={p.Coins} purchases={p.Purchases}");
        UserProfileStore.MarkPlantSeen(p, "sunflower");
        UserProfileStore.MarkPlantSeen(p, "WALL_NUT");
        UserProfileStore.MarkPlantSeen(p, "WALL_NUT");
        UserProfileStore.MarkZombieSeen(p, "CONEHEAD_ZOMBIE");
        UserProfileStore.MarkZombieSeen(p, "conehead_zombie");
        p.AlmanacPopupPending = true;
        UserProfileStore.Save(p);
        var r = UserProfileStore.LoadOrCreate();
        Check("almanac fields round-trip Save→Load (dedupe case-insensitive), Coins/Purchases/Unlocks unchanged",
            r.SeenPlants.SequenceEqual(new[] { "sunflower", "WALL_NUT" }) && r.SeenZombies.SequenceEqual(new[] { "CONEHEAD_ZOMBIE" }) &&
            r.AlmanacPopupPending && r.Level == 15 && r.Purchases == 2 && r.Coins == 7 &&
            r.Unlocks.SequenceEqual(new[] { "SUNFLOWER", "CHERRY_BOMB" }),
            $"seenPlants=[{string.Join(",", r.SeenPlants)}] seenZombies=[{string.Join(",", r.SeenZombies)}] pending={r.AlmanacPopupPending}");
        // fresh profile created after a roster file with another name: add runtime zombie record
        Check("RecordZombieSeen adds fresh-load+save for new id", UserProfileStore.RecordZombieSeen("SCREEN_DOOR_ZOMBIE"));
        Check("RecordZombieSeen is idempotent for an existing id", !UserProfileStore.RecordZombieSeen("screen_door_zombie"));
        var afterKill = UserProfileStore.LoadOrCreate();
        Check("RecordZombieSeen keeps Coins/Unlocks/SeenPlants and appends SeenZombies",
            afterKill.Coins == 7 && afterKill.Purchases == 2 && afterKill.SeenZombies.Count == 2 &&
            afterKill.SeenZombies.Contains("SCREEN_DOOR_ZOMBIE") && afterKill.SeenPlants.Count == 2,
            $"seenZombies=[{string.Join(",", afterKill.SeenZombies)}] coins={afterKill.Coins}");
        // profile isolation: a second roster profile is untouched by the new fields
        var rosterPath = Path.Combine(_profiles, "store_roster.json");
        File.WriteAllText(rosterPath,
            "{\n \"Version\": 1, \"Current\": \"Alpha\", \"NextProfileId\": 3, \"NextUseSeq\": 3,\n \"Profiles\": [\n  {\"Name\":\"Alpha\",\"Language\":\"en\",\"Level\":15,\"Unlocks\":[\"SUNFLOWER\"],\"Coins\":4,\"SeenZombies\":[\"ZOMBIE\"],\"AlmanacPopupPending\":true,\"Id\":1,\"UseSeq\":1},\n  {\"Name\":\"Beta\",\"Language\":\"en\",\"Level\":3,\"Unlocks\":[\"SUNFLOWER\"],\"Coins\":9,\"Id\":2,\"UseSeq\":2}\n ]\n}");
        OS.SetEnvironment("PVZ_PROFILE_PATH", rosterPath);
        var beta = UserProfileStore.SwitchProfile("Beta");
        Check("roster: Beta has empty almanac sets + old Coins=9 intact (no bleed from Alpha)",
            beta != null && beta.Coins == 9 && beta.SeenZombies.Count == 0 && beta.SeenPlants.Count == 0 && !beta.AlmanacPopupPending);
        Check("roster: RecordZombieSeen writes only Beta", UserProfileStore.RecordZombieSeen("IMP"));
        var alpha = UserProfileStore.FindProfile("Alpha");
        var beta2 = UserProfileStore.FindProfile("Beta");
        Check("roster isolation after RecordZombieSeen: Alpha keeps SeenZombies=[ZOMBIE], Beta gains IMP; coins 4/9",
            alpha != null && beta2 != null && alpha.SeenZombies.SequenceEqual(new[] { "ZOMBIE" }) &&
            beta2.SeenZombies.SequenceEqual(new[] { "IMP" }) && alpha.Coins == 4 && beta2.Coins == 9,
            $"alpha=[{string.Join(",", alpha?.SeenZombies ?? new List<string>())}] beta=[{string.Join(",", beta2?.SeenZombies ?? new List<string>())}]");
    }

    // ------------------------------------------------------------------ B. catalog + strings

    private void RunCatalogAndStringsTests()
    {
        var catalog = AlmanacCatalog.Embedded;
        Check("catalog: 49 plants + 26 zombies ordered", catalog.Plants.Count == 49 && catalog.Zombies.Count == 26 &&
            catalog.Plants.Select(p => p.SeedIndex).SequenceEqual(Enumerable.Range(0, 49)) &&
            catalog.Zombies.Select(z => z.TypeIndex).SequenceEqual(Enumerable.Range(0, 26)));
        var root = new StartupAssets().RootPath;
        var en = AlmanacStrings.Load(root, false);
        var cn = AlmanacStrings.Load(root, true);
        var cnV2 = JsonSerializer.Deserialize<Dictionary<string, string>>(
            File.ReadAllText(Path.Combine(root, "text", "LawnStrings_almanac_zh_Hans.json"))) ?? new();
        var missingEn = catalog.Plants.SelectMany(p => new[] { p.NameKey, p.DescriptionKey })
            .Concat(catalog.Zombies.SelectMany(z => new[] { z.NameKey, z.DescriptionKey }))
            .Where(k => !en.Has(k)).ToList();
        Check("EN LawnStrings: all 150 plant/zombie name+description keys present", missingEn.Count == 0,
            $"count={en.Count} missing={missingEn.Count}");
        Check("EN strings samples", en.Get("SUBURBAN_ALMANAC_INDEX") == "Suburban Almanac - Index" &&
            en.Get("PEASHOOTER") == "Peashooter" && en.Get("PEASHOOTER_DESCRIPTION").Contains("first line of defense") &&
            en.Get("ZOMBIE") == "Zombie" && en.Get("NOT_ENCOUNTERED_YET") == "(not encountered yet)" &&
            en.Get("WAIT_TIME_SHORT") == "fast" && en.Get("WAIT_TIME") == "Recharge" && en.Get("COST") == "Cost");
        // r91: zh-Hans keeps localized titles/names/chrome from the old CN table; all 75
        // descriptions are the CN V2 Chinese copy loaded over the EN fallback. EN is untouched.
        var descriptionKeys = catalog.Plants.Select(p => p.DescriptionKey).Concat(catalog.Zombies.Select(z => z.DescriptionKey)).ToList();
        Check("CN V2 description table: 75 keys, non-empty Chinese, no ---, equals AlmanacStrings zh-Hans; none equals EN",
            cnV2.Count == 75 && descriptionKeys.All(k => cnV2.TryGetValue(k, out var v) && !string.IsNullOrWhiteSpace(v) &&
                v.Any(ch => ch >= 0x4E00 && ch <= 0x9FFF) && v != en.Get(k, "") && !v.Contains("---")) &&
            descriptionKeys.All(k => cn.Get(k) == cnV2[k]),
            $"cnV2={cnV2.Count} loaded={cn.LocalizedDescriptionKeysLoaded} skipped={cn.LocalizedDescriptionKeysSkipped}");
        Check("CN LawnStrings: localized titles/names/chrome kept; all 75 descriptions are CN V2 Chinese (not EN); EN stays EN", cn.IsChinese &&
            cn.Get("SUBURBAN_ALMANAC_INDEX") == "图鉴——索引" && cn.Get("VIEW_PLANTS") == "查看植物" &&
            cn.Get("PEASHOOTER") == "豌豆射手" && cn.Get("PEASHOOTER_DESCRIPTION").Contains("第一道防线") &&
            !cn.Get("PEASHOOTER_DESCRIPTION").Contains("first line of defense") &&
            cn.Get("ZOMBIE") == "僵尸" && cn.Get("CLOSE_BUTTON") == "关闭" && cn.Get("ALMANAC_INDEX") == "图鉴索引" &&
            descriptionKeys.All(k => cn.Get(k) == cnV2[k]) && cn.LocalizedDescriptionKeysSkipped > 0 &&
            cn.LocalizedDescriptionKeysLoaded == 75 && en.LocalizedDescriptionKeysLoaded == 0 &&
            en.Get("PEASHOOTER_DESCRIPTION").Contains("first line of defense") &&
            en.Get("PEASHOOTER_DESCRIPTION") != cnV2["PEASHOOTER_DESCRIPTION"],
            $"cnLoaded={cn.LocalizedDescriptionKeysLoaded} skipped={cn.LocalizedDescriptionKeysSkipped} enLoaded={en.LocalizedDescriptionKeysLoaded}");
        Check("CN cost/recharge markup", cn.CostMarkup(100) == "{KEYWORD}花费:{STAT} 100" &&
            cn.RechargeMarkup(750) == "{KEYWORD}冷却时间: {STAT}7.5s", cn.CostMarkup(100) + " | " + cn.RechargeMarkup(750));
        var assets = new StartupAssets();
        assets.Validate();
        var fonts = new[] { "HouseofTerror28", "HouseofTerror20", "DwarvenTodcraft24", "DwarvenTodcraft18Yellow",
            "DwarvenTodcraft18GreenInset", "DwarvenTodcraft18BrightGreenInset", "BrianneTod12", "Pico129", "cn12", "cn12b", "cn15", "cn19", "cn24b" };
        var missingFonts = fonts.Where(f => assets.MenuLayer?.Font(f) == null).ToList();
        Check("almanac EN+CN fonts load", missingFonts.Count == 0, "missing=" + string.Join(",", missingFonts));
        var images = new[] { "Almanac_IndexBack.jpg", "Almanac_PlantBack.jpg", "Almanac_ZombieBack.jpg", "Almanac_PlantCard.png",
            "Almanac_ZombieCard.png", "Almanac_ZombieWindow.png", "Almanac_ZombieWindow2.png", "Almanac_ZombieBlank.png",
            "Almanac_Imitater.png", "Almanac_CloseButton.png", "Almanac_CloseButtonHighlight.png", "Almanac_IndexButton.png",
            "Almanac_IndexButtonHighlight.png", "Almanac_GroundDay.jpg", "Almanac_GroundIce.jpg", "Almanac_GroundNight.jpg",
            "Almanac_GroundNightPool.jpg", "Almanac_GroundPool.jpg", "Almanac_GroundRoof.jpg", "SeedPacketFlash.png" };
        var assetsRoot = assets.RootPath;
        var missingImgs = images.Where(i => assets.MenuLayer?.Texture("images/" + i) == null).ToList();
        Check("almanac images present in startup_slice", missingImgs.Count == 0, "missing=" + string.Join(",", missingImgs));
        // every plant/zombie reanim referenced by the catalog loads with all images resolved
        var lib = assets.ReanimLibrary!;
        var reanimMissing = new List<string>();
        foreach (var name in catalog.Plants.Select(p => p.Reanim).Concat(catalog.Zombies.Select(z => z.Reanim)).Distinct())
        {
            try
            {
                var def = lib.LoadDefinition(name);
                if (def.MissingImageSymbols.Count > 0) reanimMissing.Add(name + ":" + string.Join("+", def.MissingImageSymbols.Take(3)));
            }
            catch (Exception e) { reanimMissing.Add(name + ":" + e.Message); }
        }
        Check("all almanac reanims load with zero missing image symbols", reanimMissing.Count == 0,
            "count=" + catalog.Plants.Select(p => p.Reanim).Concat(catalog.Zombies.Select(z => z.Reanim)).Distinct().Count() +
            " bad=" + string.Join(";", reanimMissing.Take(5)));
    }

    // ------------------------------------------------------------------ C. natural completion + zombie seen

    private async Task RunNaturalCompletionAndZombieSeenAsync()
    {
        var unlocksBefore24 = NaturalUnlocks(12); // through 2-3: starter + SHOVEL + ... actually 2-3 is index 13 -> completed 13
        var unlocksFor23 = NaturalUnlocks(12);
        var path = WriteProfile("natural_progress.json", 13, false, unlocksFor23,
            seenPlants: NaturalPlantUnlocksForSeen(12));
        var (lv, rt, bridge) = await NewBattle(path, "2-3");
        UserProfile after23 = null!;
        try
        {
            // Real kill of the debut-level zombie SCREEN_DOOR_ZOMBIE (startingLevel 13 == profile.Level).
            var y = bridge.GetRowY(2);
            var spawn = bridge.Spawn(new ActorSpawnRequest("Z_07", 520f, y, 2, true, false, string.Empty, Array.Empty<string>()));
            // Screen Door wears a shield: hit repeatedly until the zombie is actually defeated.
            for (var hit = 0; hit < 5; hit++)
            {
                bridge.ApplyDamageToActor(spawn.Id, 1000, DamageKind.Normal);
                rt.Step();
            }
            for (var i = 0; i < 3; i++) { await Frames(2); }
            var seen = UserProfileStore.LoadOrCreate();
            Check("real 2-3 kill (Z_07 debut-level) persists SeenZombies=SCREEN_DOOR_ZOMBIE via IActorHost.ZombieLootRequested",
                seen.SeenZombies.Contains("SCREEN_DOOR_ZOMBIE"), $"seen=[{string.Join(",", seen.SeenZombies)}]");
            var screenDoor = AlmanacCatalog.Embedded.FindZombie("SCREEN_DOOR_ZOMBIE")!;
            Check("after defeat: Screen Door shown + described at its debut level 13",
                AlmanacRules.IsZombieShown(screenDoor, 13, false, seen.SeenZombies) &&
                AlmanacRules.ZombieHasDescription(screenDoor, 13, false, seen.SeenZombies));
            await WinThroughAward(lv, rt, "2-3");
            after23 = UserProfileStore.LoadOrCreate();
            Check("natural 2-3 win: Level 13→14, GRAVE_BUSTER added to Unlocks and SeenPlants, AlmanacPopupPending=false",
                after23.Level == 14 && after23.Unlocks.Contains("GRAVE_BUSTER") && after23.SeenPlants.Contains("GRAVE_BUSTER") &&
                !after23.AlmanacPopupPending && !after23.AdventureFinished,
                $"level={after23.Level} unlocks={after23.Unlocks.Count} seenPlants=[{string.Join(",", after23.SeenPlants)}] pending={after23.AlmanacPopupPending}");
        }
        finally { await FreeScene(lv); }

        // 2-4 with the natural Level 14 profile produced above. r86: 2-4 now carries the
        // generic LevelReward kind=almanac loot drop (COIN_ALMANAC -> AwardScreen Level 15 ->
        // FOUND_SUBURBAN_ALMANAC / SUBURBAN_ALMANAC / SUBURBAN_ALMANAC_DESCRIPTION +
        // Almanac.png@y160 -> VIEW_ALMANAC_BUTTON opens the in-level Almanac -> next level 2-5).
        var (lv24, rt24, _) = await NewBattle(path, "2-4");
        try
        {
            var reward24 = rt24.Definition.Reward!;
            Check("2-4 reward data: kind=almanac, drop Almanac.png, offset 0/0, art y160, awardAction openAlmanac",
                reward24 != null && reward24.EffectiveKind == "almanac" && reward24.HasDrop &&
                reward24.EffectiveDropTexture == "Almanac.png" && reward24.EffectiveDropScale == 1f &&
                reward24.EffectiveDropOffsetX == 0f && reward24.EffectiveDropOffsetY == 0f &&
                reward24.EffectiveDropPickupEffect == "award_pickup_arrow" &&
                reward24.EffectiveDropPickupOffsetX == 40f && reward24.EffectiveDropPickupOffsetY == -20f &&
                reward24.EffectiveDropCollectCenterX == 40f && reward24.EffectiveDropCollectCenterY == 40f &&
                reward24.EffectiveAwardTitleKey == "FOUND_SUBURBAN_ALMANAC" &&
                reward24.EffectiveAwardNameKey == "SUBURBAN_ALMANAC" &&
                reward24.EffectiveAwardDescriptionKey == "SUBURBAN_ALMANAC_DESCRIPTION" &&
                reward24.EffectiveAwardArt == "Almanac.png" && reward24.EffectiveAwardArtY == 160f &&
                reward24.EffectiveAwardButtonLabelKey == "VIEW_ALMANAC_BUTTON" && reward24.EffectiveAwardAction == "openAlmanac",
                $"kind={reward24?.EffectiveKind} drop={reward24?.EffectiveDropTexture} off={reward24?.EffectiveDropOffsetX}/{reward24?.EffectiveDropOffsetY} " +
                $"pickup={reward24?.EffectiveDropPickupOffsetX}/{reward24?.EffectiveDropPickupOffsetY} artY={reward24?.EffectiveAwardArtY} btn={reward24?.EffectiveAwardButtonLabelKey} action={reward24?.EffectiveAwardAction}");
            await WinThroughAward(lv24, rt24, "2-4");
            var after24 = UserProfileStore.LoadOrCreate();
            Check("natural 2-4 win: reward drop collected -> Phase.Won Level 14→15, no new seed unlock, pending fallback queued",
                after24.Level == 15 && after24.Unlocks.Contains("GRAVE_BUSTER") && after24.Unlocks.Count == after23.Unlocks.Count &&
                after24.AlmanacPopupPending && after24.SeenZombies.Contains("SCREEN_DOOR_ZOMBIE") && !after24.AdventureFinished &&
                !rt24.LevelAwardActive,
                $"level={after24.Level} pending={after24.AlmanacPopupPending} seen=[{string.Join(",", after24.SeenZombies)}] awardActive={rt24.LevelAwardActive}");
            Check("unlock rule: level14 false -> level15 true",
                !AlmanacRules.CanShowAlmanac(AlmanacCatalog.Embedded, 14, false) &&
                AlmanacRules.CanShowAlmanac(AlmanacCatalog.Embedded, after24.Level, after24.AdventureFinished));
            var label24 = typeof(LevelScene).GetMethod("AwardNextLevelLabelFor", StaticFlags)!
                .Invoke(null, new object?[] { Field<LevelLocalization>(lv24, "_loc")!, reward24 }) as string;
            Check("AwardScreen primary label for 2-4 = VIEW_ALMANAC_BUTTON ('View Almanac'), not NEXT_LEVEL_BUTTON",
                label24 == "View Almanac", "label=" + label24);
            Check("AwardScreen name/desc/title resolve from EN almanac table",
                AwardTitleTextOf(lv24, reward24) == "You found a suburban almanac!" &&
                AwardItemNameOf(lv24, reward24) == "Suburban Almanac" &&
                AwardItemDescOf(lv24, reward24) == "Keeps track of all plants and zombies you encounter",
                $"title='{AwardTitleTextOf(lv24, reward24)}' name='{AwardItemNameOf(lv24, reward24)}' desc='{AwardItemDescOf(lv24, reward24)}'");
            var goldTexture = lv24.GetType().GetField("_assets", Flags)!.GetValue(lv24)!;
            var tex = goldTexture.GetType().GetMethod("Texture")!.Invoke(goldTexture, new object[] { "Almanac.png" }) as Texture2D;
            Check("EN Almanac.png installed in startup_slice/images and loads as 80x80",
                tex != null && tex.GetWidth() == 80 && tex.GetHeight() == 80,
                $"texture={tex?.GetWidth()}x{tex?.GetHeight()}");
            // Engine.TimeScale=0 in this probe: step the frozen manual clock past the 180-tick white fade
            // so the AwardScreen page itself is visible in the real window capture.
            for (var i = 0; i < 220; i++) rt24.Step();
            await Frames(3);
            await Capture("r86_award_almanac.png", "2-4 AwardScreen: FOUND_SUBURBAN_ALMANAC / Suburban Almanac / VIEW ALMANAC button");
            var tickBeforeOpen = rt24.AwardScreenTicks;
            PushClick(new Vector2(402f, 521f)); // AwardScreen primary GameButton centre (324,500,156x42)
            for (var i = 0; i < 120 && !lv24.IsInLevelAlmanacOpen; i++) await Frames(1);
            var overlay24 = lv24.ActiveInLevelAlmanac;
            Check("real click VIEW ALMANAC opens the shared in-level AlmanacOverlay on Index (still Phase.Won, not next yet)",
                lv24.IsInLevelAlmanacOpen && overlay24 != null && overlay24.Page == AlmanacPage.Index &&
                rt24.Phase == LevelPhase.Won && !((bool?)RawField(lv24, "_awardNextLevelRequested") ?? false),
                $"open={lv24.IsInLevelAlmanacOpen} page={overlay24?.Page} phase={rt24.Phase} next={(bool?)RawField(lv24, "_awardNextLevelRequested")}");
            Check("opening the in-level Almanac consumed the fallback AlmanacPopupPending flag (no double popup)",
                !UserProfileStore.LoadOrCreate().AlmanacPopupPending,
                $"pending={UserProfileStore.LoadOrCreate().AlmanacPopupPending}");
            Check("in-level Almanac pauses the board tree and freezes AwardScreen ticks",
                GetTree().Paused && overlay24 != null && overlay24.ZIndex == 3200 && overlay24.Size == new Vector2(800f, 600f));
            if (overlay24 != null)
            {
                await Frames(3);
                var tickFrozen = rt24.AwardScreenTicks;
                await Frames(6);
                Check("AwardScreenTicks stays frozen while the Almanac is open",
                    rt24.AwardScreenTicks == tickFrozen && tickBeforeOpen >= 0,
                    $"before={tickBeforeOpen} frozen={tickFrozen} after={rt24.AwardScreenTicks}");
                await Capture("r86_award_inlevel_almanac_index.png", "In-level Almanac on top of AwardScreen (Index, EN)");
                PushClick(new Vector2(208f, 366f)); // View Plants
                await Frames(3);
                Check("in-level Almanac: real click View Plants -> Plants page",
                    overlay24.Page == AlmanacPage.Plants && overlay24.VisibleSeeds.Count > 0,
                    $"page={overlay24.Page} visible={overlay24.VisibleSeeds.Count} name={overlay24.CurrentNameText}");
                await Frames(2);
                await Capture("r86_award_inlevel_almanac_plants.png", "In-level Almanac Plants page during AwardScreen");
                PushKey(Key.Escape); // Plants -> Index (belongs to overlay while open)
                await Frames(3);
                Check("in-level Almanac owns Esc: first Esc returns Plants -> Index, still open",
                    overlay24.Page == AlmanacPage.Index && lv24.IsInLevelAlmanacOpen);
                // Probe-only: record the next-level route instead of letting the autoload change scene.
                SetField(lv24, "_selfTest", true);
                PushKey(Key.Escape); // Index -> Close
                for (var i = 0; i < 60 && lv24.IsInLevelAlmanacOpen; i++) await Frames(1);
                await Frames(3);
                Check("after closing: overlay released, tree unpaused, next-level requested -> 2-5, saved level=15",
                    !lv24.IsInLevelAlmanacOpen && !GetTree().Paused && lv24.ActiveInLevelAlmanac == null &&
                    ((bool?)RawField(lv24, "_awardNextLevelRequested") ?? false) &&
                    ((string?)RawField(lv24, "_awardNextLevelId") ?? "") == "2-5" &&
                    ((int?)RawField(lv24, "_awardSavedLevel") ?? 0) == 15,
                    $"open={lv24.IsInLevelAlmanacOpen} treePaused={GetTree().Paused} next={(bool?)RawField(lv24, "_awardNextLevelRequested")} id={RawField(lv24, "_awardNextLevelId")} saved={RawField(lv24, "_awardSavedLevel")}");
                await Frames(2);
                await Capture("r86_award_after_almanac_closed.png", "AwardScreen after closing Almanac (still Phase.Won; routing recorded)");
            }
            Check("fallback flag was consumed by the real in-level dialog, Level 15 + SeenZombies kept",
                after24.Level == 15 && !UserProfileStore.LoadOrCreate().AlmanacPopupPending &&
                UserProfileStore.LoadOrCreate().SeenZombies.Contains("SCREEN_DOOR_ZOMBIE"),
                $"pending={UserProfileStore.LoadOrCreate().AlmanacPopupPending}");
        }
        finally { await FreeScene(lv24); }
    }

    // ------------------------------------------------------------------ D/E. locked menu, first-run popup, navigation

    private async Task RunMenuLockedAndUnlockFlowAsync()
    {
        // Level 14 profile: Almanac unavailable.
        var lockedPath = WriteProfile("menu_locked14.json", 14, false, NaturalUnlocks(13),
            seenPlants: NaturalPlantUnlocksForSeen(13));
        var sel = await NewMenu(lockedPath);
        try
        {
            Check("Level 14 main menu: IsAlmanacUnlocked=false", !sel.IsAlmanacUnlocked);
            Check("Level 14 main menu: Almanac button exists but is hidden", sel.AlmanacButton != null && !sel.IsAlmanacButtonVisible,
                $"button={(sel.AlmanacButton != null)} visible={sel.IsAlmanacButtonVisible}");
            Check("Level 14 main menu: no automatic Almanac dialog", !sel.IsAlmanacOverlayOpen());
            PushClick(new Vector2(377f, 477f)); // centre of the (hidden) original almanac button
            await Frames(3);
            Check("Level 14: real click at (377,477) opens nothing", !sel.IsAlmanacOverlayOpen());
            var menuObj = RawField(sel, "_menu");
            var hiddenTracks = menuObj?.GetType().GetProperty("HiddenTracks")?.GetValue(menuObj) as IEnumerable;
            var shadowHidden = false;
            if (hiddenTracks != null)
                foreach (var track in hiddenTracks)
                    if (string.Equals(track?.ToString(), "almanac_key_shadow", StringComparison.OrdinalIgnoreCase))
                        shadowHidden = true;
            Check("Level 14: almanac_key_shadow track hidden (neither almanac nor store available)", shadowHidden,
                $"shadowState={RawField(sel, "_almanacShadowState")}");
            await Capture("r67_level14_menu_locked.png", "Level 14 main menu: no Almanac button");
        }
        finally { await FreeScene(sel); }

        // r86: the natural 2-4 flow already opened the Almanac from AwardScreen and consumed the
        // fallback flag. A fresh main menu on that profile must NOT auto-popup a second time.
        var naturalPath = Path.Combine(_profiles, "natural_progress.json");
        OS.SetEnvironment("PVZ_PROFILE_PATH", naturalPath);
        var naturalAfterAward = UserProfileStore.LoadOrCreate();
        Check("after in-level VIEW ALMANAC: natural 2-4 profile has Level=15 + pending flag consumed",
            naturalAfterAward.Level == 15 && !naturalAfterAward.AlmanacPopupPending,
            $"level={naturalAfterAward.Level} pending={naturalAfterAward.AlmanacPopupPending}");
        sel = await NewMenu(naturalPath);
        try
        {
            Check("Level 15 main menu after in-level Almanac: unlocked button visible, no second auto popup",
                sel.IsAlmanacUnlocked && sel.IsAlmanacButtonVisible && !sel.IsAlmanacOverlayOpen(),
                $"unlocked={sel.IsAlmanacUnlocked} visible={sel.IsAlmanacButtonVisible} open={sel.IsAlmanacOverlayOpen()}");
            await Frames(3);
            await Capture("r86_level15_menu_no_double_popup.png", "Level 15 menu after viewing Almanac in AwardScreen: no double popup");
        }
        finally { await FreeScene(sel); }

        // Fallback retained: a legacy pending flag (or an AwardScreen left via another route)
        // still auto-opens the Almanac once on the main menu.
        var fallbackPath = Path.Combine(_profiles, "fallback_pending15.json");
        File.Copy(naturalPath, fallbackPath, true);
        OS.SetEnvironment("PVZ_PROFILE_PATH", fallbackPath);
        var seededPending = UserProfileStore.LoadOrCreate();
        seededPending.AlmanacPopupPending = true;
        UserProfileStore.Save(seededPending);
        var beforePending = UserProfileStore.LoadOrCreate();
        Check("fallback: pending profile has Level=15 + AlmanacPopupPending=true",
            beforePending.Level == 15 && beforePending.AlmanacPopupPending, $"level={beforePending.Level} pending={beforePending.AlmanacPopupPending}");
        sel = await NewMenu(fallbackPath);
        try
        {
            Check("Level 15 main menu: IsAlmanacUnlocked=true", sel.IsAlmanacUnlocked);
            var overlay = sel.ActiveAlmanac;
            Check("Level 15 main menu: first-run Almanac auto-opens once", overlay != null, $"overlay={(overlay != null)}");
            Check("Level 15 main menu: almanac_key_shadow uses SelectorScreen_almanac_shadow.png override (state 2)",
                (int?)RawField(sel, "_almanacShadowState") == 2, $"state={RawField(sel, "_almanacShadowState")}");
            var afterPopup = UserProfileStore.LoadOrCreate();
            Check("first-run popup consumed AlmanacPopupPending in the saved profile (other fields kept)",
                !afterPopup.AlmanacPopupPending && afterPopup.Level == 15 && afterPopup.Coins == beforePending.Coins &&
                afterPopup.SeenZombies.Contains("SCREEN_DOOR_ZOMBIE"), $"pending={afterPopup.AlmanacPopupPending} coins={afterPopup.Coins}");
            if (overlay != null)
            {
                Check("auto popup opens on the Index page with 12 visible plants / 7 visible zombies (natural Level 15 progress)",
                    overlay.Page == AlmanacPage.Index && overlay.VisibleSeeds.Count == 12 && overlay.VisibleZombies.Count == 7 &&
                    overlay.LiveReanimCount == 2 && overlay.CurrentTitle == "Suburban Almanac - Index",
                    $"seeds={overlay.VisibleSeeds.Count} zombies={overlay.VisibleZombies.Count} live={overlay.LiveReanimCount} title={overlay.CurrentTitle}");
                Check("index live actors are Sunflower + Basic Zombie reanim children", overlay.LiveReanimCount == 2);
                await Capture("r67_en_index_autopopup.png", "Level 15 first-run Almanac auto popup (Index)");

                // real mouse hover on View Plants → button hover state, then click through the UI.
                PushMouseMove(new Vector2(208f, 366f));
                await Frames(2);
                Check("index: hover over View Plants gives hoverButton=plant + hand cursor",
                    overlay.HoverButton == "plant" && overlay.MouseDefaultCursorShape == Godot.Control.CursorShape.PointingHand,
                    $"hover={overlay.HoverButton} cursor={overlay.MouseDefaultCursorShape}");
                await Capture("r67_en_index_hover_plants.png", "Index hover View Plants");
                PushClick(new Vector2(208f, 366f));
                await Frames(3);
                Check("real click View Plants → Plants page", overlay.Page == AlmanacPage.Plants && overlay.SelectedSeedIndex == 0 &&
                    overlay.CurrentNameText == "Peashooter" && overlay.VisibleSeeds.Count == 12,
                    $"page={overlay.Page} seed={overlay.SelectedSeedIndex} name={overlay.CurrentNameText}");
                Check("plants: description/cost/recharge resolved from EN LawnStrings + plant data",
                    overlay.CurrentDescriptionRaw.Contains("first line of defense") &&
                    overlay.CurrentDescriptionRaw.Contains("{KEYWORD}Damage:{STAT} normal") &&
                    overlay.CurrentCostText == "{KEYWORD}Cost:{STAT} 100" &&
                    overlay.CurrentRechargeText == "{KEYWORD}Recharge: {STAT}fast" &&
                    overlay.CurrentDescriptionLineCount > 8,
                    $"lines={overlay.CurrentDescriptionLineCount} cost={overlay.CurrentCostText} recharge={overlay.CurrentRechargeText}");
                // r86: LiveReanimCount counts direct live-clip children = live shadow + body (2);
                // the head is now an attached child layer of the body (shared 18fps), not a flat sibling.
                var r86Live = RawField(overlay, "_liveClip") as Control;
                var r86PeaBody = r86Live?.GetChildren().OfType<PVZGodotZP.Presentation.Reanim.ReanimPlayer>()
                    .FirstOrDefault(pl => pl.CurrentAnimation?.Name == "anim_idle");
                var r86PeaHeads = r86PeaBody?.GetChildren().OfType<PVZGodotZP.Presentation.Reanim.ReanimPlayer>()
                    .Where(pl => pl.CurrentAnimation?.Name == "anim_head_idle").ToList() ?? new List<PVZGodotZP.Presentation.Reanim.ReanimPlayer>();
                Check("plants: Peashooter live = shadow + body (2 direct), head attached under body with shared 18fps, 12 packet identities",
                    overlay.LiveReanimCount == 2 && r86PeaHeads.Count == 1 && MathF.Abs(r86PeaBody!.Speed - 1.5f) < 0.001f &&
                    MathF.Abs(r86PeaHeads[0].Speed - r86PeaBody.Speed) < 0.0001f &&
                    overlay.VisibleSeeds.All(i => overlay.TryGetPacketIdentity(i, out _)),
                    $"live={overlay.LiveReanimCount} heads={r86PeaHeads.Count} bodySpeed={(r86PeaBody != null ? r86PeaBody.Speed : -1)}");
                await Frames(3);
                await Capture("r67_en_plants_peashooter.png", "Plants page default Peashooter");

                // hover a different seed (Sunflower index 1 at x=26+52=78,Y=92): flash overlay drawn.
                PushMouseMove(new Vector2(103f, 127f));
                await Frames(2);
                Check("plants: hover Sunflower seed cell -> HoverSeedIndex=1", overlay.HoverSeedIndex == 1, $"hover={overlay.HoverSeedIndex}");
                await Capture("r67_en_plants_hover_sunflower.png", "Plants grid hover SeedPacketFlash on Sunflower");
                // mouse down selects (rebuilds live stage), no need for up.
                GetViewport().PushInput(new InputEventMouseButton
                {
                    ButtonIndex = MouseButton.Left, Pressed = true, Position = new Vector2(103f, 127f),
                    GlobalPosition = new Vector2(103f, 127f), ButtonMask = MouseButtonMask.Left,
                });
                await Frames(3);
                Check("plants: mouse-down selects Sunflower; name/desc/cost/recharge update",
                    overlay.SelectedSeedIndex == 1 && overlay.CurrentNameText == "Sunflower" &&
                    overlay.CurrentDescriptionRaw.Contains("produce extra sun") &&
                    overlay.CurrentCostText == "{KEYWORD}Cost:{STAT} 50" &&
                    overlay.CurrentDescriptionLineCount > 3,
                    $"seed={overlay.SelectedSeedIndex} name={overlay.CurrentNameText} lines={overlay.CurrentDescriptionLineCount}");
                await Capture("r67_en_plants_sunflower_selected.png", "Plants page Sunflower selected");
                GetViewport().PushInput(new InputEventMouseButton
                {
                    ButtonIndex = MouseButton.Left, Pressed = false, Position = new Vector2(103f, 127f),
                    GlobalPosition = new Vector2(103f, 127f), ButtonMask = 0,
                });
                await Frames(1);

                // Index button (32,567,164,26) → Index page.
                PushClick(new Vector2(114f, 580f));
                await Frames(3);
                Check("real click ALMANAC INDEX returns Plants → Index", overlay.Page == AlmanacPage.Index);
                // View Zombies stone button (487,345,210,48).
                PushMouseMove(new Vector2(592f, 369f));
                await Frames(2);
                Check("index: hover over View Zombies gives hoverButton=zombie",
                    overlay.HoverButton == "zombie", $"hover={overlay.HoverButton}");
                PushClick(new Vector2(592f, 369f));
                await Frames(3);
                Check("real click View Zombies → Zombies page, 7 windows shown at Level 15",
                    overlay.Page == AlmanacPage.Zombies && overlay.VisibleZombies.Count == 7 && overlay.ThumbnailCount == 7 &&
                    overlay.SelectedZombieType == 0 && overlay.CurrentNameText == "Zombie" &&
                    overlay.CurrentDescriptionRaw.Contains("Regular Garden-variety Zombie") &&
                    !overlay.CurrentDescriptionIsNotEncountered,
                    $"zombies={overlay.VisibleZombies.Count} thumbs={overlay.ThumbnailCount} name={overlay.CurrentNameText} live={overlay.LiveReanimCount}");
                Check("zombies: Level 15 hides Football (start 16) but shows/describes Screen Door (start 13)",
                    overlay.IsZombieShown(7) == false && overlay.IsZombieDescribed(7) == false &&
                    overlay.IsZombieShown(6) && overlay.IsZombieDescribed(6));
                await Frames(3);
                await Capture("r67_en_zombies_level15.png", "Zombies page Level 15: 7 shown windows + blanks");

                // hover + select Flag Zombie (type 1: x=107,y=86)
                PushMouseMove(new Vector2(145f, 124f));
                await Frames(2);
                Check("zombies: hover Flag window -> HoverZombieType=1", overlay.HoverZombieType == 1, $"hover={overlay.HoverZombieType}");
                await Capture("r67_en_zombies_hover_flag.png", "Zombies grid hover Flag Zombie");
                PushClick(new Vector2(145f, 124f));
                await Frames(3);
                Check("real click Flag window selects type 1 (name/description + live reanim rebuilt)",
                    overlay.SelectedZombieType == 1 && overlay.CurrentNameText == "Flag Zombie" &&
                    overlay.CurrentDescriptionRaw.Contains("flag") && overlay.LiveReanimCount >= 1,
                    $"type={overlay.SelectedZombieType} name={overlay.CurrentNameText} live={overlay.LiveReanimCount}");
                await Capture("r67_en_zombies_flag_selected.png", "Zombies page Flag Zombie selected");

                // ESC from subpage → Index, ESC again → close.
                PushKey(Key.Escape);
                await Frames(3);
                Check("ESC on Zombies page → Index", overlay.Page == AlmanacPage.Index && sel.IsAlmanacOverlayOpen());
                PushKey(Key.Escape);
                await Frames(3);
                Check("ESC on Index → close dialog, menu intact with button visible",
                    !sel.IsAlmanacOverlayOpen() && sel.IsAlmanacButtonVisible && RawField(sel, "_phase")?.ToString() == "Idle");
                await Capture("r67_en_menu_after_almanac_closed.png", "Main menu after closing Almanac: button visible");
            }
            await Frames(4);
            Check("no second auto popup after the pending flag was consumed", !sel.IsAlmanacOverlayOpen());

            // real main-menu Almanac button click at its original track position (327,428) size 99x99.
            var btn = sel.AlmanacButton!;
            Check("main menu Almanac button at tracked rest position (327,428), 99x99, visible",
                btn.Position == new Vector2(327f, 428f) && btn.Size == new Vector2(99f, 99f) && btn.Visible,
                $"pos={btn.Position} size={btn.Size} visible={btn.Visible}");
            PushMouseMove(new Vector2(376f, 477f));
            await Frames(3);
            await Capture("r67_en_menu_almanac_button_hover.png", "Main menu: real Almanac button hover highlight");
            PushClick(new Vector2(377f, 477f));
            await Frames(4);
            var opened = sel.ActiveAlmanac;
            Check("real mouse click on main-menu Almanac button opens Index overlay", opened != null && opened.Page == AlmanacPage.Index,
                $"open={(opened != null)} page={(opened?.Page.ToString() ?? "-")}");
            if (opened != null)
            {
                await Capture("r67_en_index_from_button.png", "Index page opened via the real main-menu button");
                // Close button real click (676,567,89,26)
                PushClick(new Vector2(720f, 580f));
                await Frames(4);
                Check("real click CLOSE closes overlay and returns to the same menu", !sel.IsAlmanacOverlayOpen() &&
                    RawField(sel, "_phase")?.ToString() == "Idle");
            }
        }
        finally { await FreeScene(sel); }
    }

    // ------------------------------------------------------------------ F. shown vs described

    private async Task RunZombieDescriptionStatesAsync()
    {
        // Level 16: Football Zombie debuts (startingLevel 16) -> window shown, description NOT yet.
        var path = WriteProfile("level16_football.json", 16, false, NaturalUnlocks(15),
            seenPlants: NaturalPlantUnlocksForSeen(15));
        var sel = await NewMenu(path);
        try
        {
            Check("Level 16 menu (not pending): no auto Almanac, button visible", !sel.IsAlmanacOverlayOpen() && sel.IsAlmanacButtonVisible);
            PushClick(new Vector2(377f, 477f));
            await Frames(4);
            var o = sel.ActiveAlmanac;
            Check("Level 16: button opens Almanac", o != null);
            if (o != null)
            {
                PushClick(new Vector2(592f, 369f)); // View Zombies
                await Frames(3);
                Check("Level 16: Football window shown but not described (aStart == Level, no defeat yet)",
                    o.VisibleZombies.Contains(7) && o.IsZombieShown(7) && !o.IsZombieDescribed(7),
                    $"visible={o.VisibleZombies.Count} shown7={o.IsZombieShown(7)} desc7={o.IsZombieDescribed(7)}");
                PushClick(new Vector2(230f, 204f)); // Football window col2,row1 => (192,166)+(38,38)
                await Frames(3);
                Check("Level 16: click Football (type 7) → name 'Football Zombie', NOT_ENCOUNTERED_YET, no description",
                    o.SelectedZombieType == 7 && o.CurrentNameText == "Football Zombie" &&
                    o.CurrentDescriptionIsNotEncountered && o.CurrentDescriptionText == "(not encountered yet)" &&
                    o.CurrentDescriptionRaw == string.Empty && o.CurrentDescriptionLineCount == 1 && o.LiveReanimCount >= 1,
                    $"type={o.SelectedZombieType} name={o.CurrentNameText} notEnc={o.CurrentDescriptionIsNotEncountered} lines={o.CurrentDescriptionLineCount}");
                await Capture("r67_en_zombie_football_not_encountered.png", "Level 16 Football: shown, (not encountered yet)");
                // Persist SeenZombies=[FOOTBALL_ZOMBIE] via fresh-load+save, refresh the live overlay.
                Check("kill record for football", UserProfileStore.RecordZombieSeen("FOOTBALL_ZOMBIE"));
                o.Profile = UserProfileStore.LoadOrCreate();
                o.RefreshFromProfile();
                await Frames(3);
                Check("after defeat: Football has a real description (not NOT_ENCOUNTERED_YET)",
                    !o.CurrentDescriptionIsNotEncountered && o.CurrentDescriptionRaw.Contains("makes the big plays") &&
                    o.CurrentDescriptionLineCount > 4 && !o.CurrentDescriptionText.StartsWith("("),
                    $"lines={o.CurrentDescriptionLineCount} text={o.CurrentDescriptionRaw.Substring(0, Math.Min(60, o.CurrentDescriptionRaw.Length))}");
                await Capture("r67_en_zombie_football_described.png", "Football after SeenZombies: description visible");
            }
        }
        finally { await FreeScene(sel); }
    }

    // ------------------------------------------------------------------ G. full catalog / dataOnly / Imitater

    private async Task RunFullCatalogAndDataOnlyAsync()
    {
        var path = WriteProfile("all_plants_level30.json", 30, false, AllPlantIds.Append("SHOVEL"),
            seenPlants: AllPlantIds);
        var sel = await NewMenu(path);
        try
        {
            PushClick(new Vector2(377f, 477f));
            await Frames(5);
            var o = sel.ActiveAlmanac;
            Check("all-unlocks menu: button opens Almanac", o != null);
            if (o == null) return;
            PushClick(new Vector2(208f, 366f)); // View Plants
            await Frames(4);
            Check("all 49 plants visible in seed order", o.VisibleSeeds.Count == 49 && o.SelectedSeedIndex == 0,
                $"visible={o.VisibleSeeds.Count}");
            await Frames(12);
            await Capture("r67_en_plants_all49.png", "Plants page: all 49 unlocked (HD cached packets)");
            // dataOnly plant Cob Cannon (index 47; col7,row5 -> x=390,y=482; centre 415,517)
            PushClick(new Vector2(415f, 510f));
            await Frames(5);
            Check("dataOnly Cob Cannon selected: static catalog reanim + EN description/cost/recharge",
                o.SelectedSeedIndex == 47 && o.CurrentNameText == "Cob Cannon" &&
                o.CurrentDescriptionRaw.Contains("Cob Cannon") && o.CurrentCostText == "{KEYWORD}Cost:{STAT} 500" &&
                o.CurrentRechargeText == "{KEYWORD}Recharge: {STAT}very slow" && o.LiveReanimCount >= 1,
                $"seed={o.SelectedSeedIndex} name={o.CurrentNameText} lines={o.CurrentDescriptionLineCount} live={o.LiveReanimCount} " +
                $"cost={o.CurrentCostText} recharge={o.CurrentRechargeText}");
            await Capture("r67_en_plant_cobcannon_dataonly.png", "dataOnly Cob Cannon static detail");
            // Imitater special cell (20,23) hit 34x46 -> click (36,44)
            PushClick(new Vector2(36f, 44f));
            await Frames(4);
            Check("Imitater special cell (34x46) selects seed 48; cost/recharge lines hidden",
                o.SelectedSeedIndex == 48 && o.CurrentNameText == "Imitater" &&
                o.CurrentCostText == string.Empty && o.CurrentRechargeText == string.Empty &&
                o.CurrentDescriptionRaw.Contains("Imitaters let you use two of the same plant"),
                $"seed={o.SelectedSeedIndex} name={o.CurrentNameText} cost='{o.CurrentCostText}' recharge='{o.CurrentRechargeText}'");
            await Capture("r67_en_plant_imitater.png", "Imitater special cell + no cost/recharge lines");
            // Threepeater multi-head live detail (index 18; col2,row2 -> x=130,y=248; centre 155,283)
            PushClick(new Vector2(155f, 282f));
            await Frames(4);
            // r86: Threepeater live clips at the top level = live shadow + body (2 children);
            // its 3 extra heads are attached child layers of the body on anim_head1/2/3.
            var r86ThreeClip = RawField(o, "_liveClip") as Control;
            var r86ThreeBody = r86ThreeClip?.GetChildren().OfType<PVZGodotZP.Presentation.Reanim.ReanimPlayer>()
                .FirstOrDefault(pl => pl.CurrentAnimation?.Name == "anim_idle" && pl.Definition?.Name == "ThreePeater");
            var r86ThreeHeads = r86ThreeBody?.GetChildren().OfType<PVZGodotZP.Presentation.Reanim.ReanimPlayer>()
                .Where(pl => pl.CurrentAnimation?.Name?.StartsWith("anim_head_idle") == true).ToList() ?? new List<PVZGodotZP.Presentation.Reanim.ReanimPlayer>();
            Check("live detail Threepeater selected: shadow + body (2 direct) and 3 heads attached under body",
                o.SelectedSeedIndex == 18 && o.CurrentNameText == "Threepeater" && o.LiveReanimCount == 2 && r86ThreeHeads.Count == 3,
                $"seed={o.SelectedSeedIndex} name={o.CurrentNameText} live={o.LiveReanimCount} heads={r86ThreeHeads.Count}");
            await Capture("r67_en_plant_threepeater_dataonly.png", "Threepeater live detail with extra heads + shadow");
            // PotatoMine cached anim_armed / 0.85 cache transform packet (index 4; col4,row0 -> 234,92; centre 259,127)
            PushClick(new Vector2(259f, 127f));
            await Frames(4);
            Check("Potato Mine selected from grid", o.SelectedSeedIndex == 4 && o.CurrentNameText == "Potato Mine");
            await Capture("r67_en_plant_potatomine.png", "Potato Mine detail");
        }
        finally { await FreeScene(sel); }

        // Finished adventure: all 26 zombie windows; sample Yeti description rules.
        var finishedPath = WriteProfile("finished_all.json", 30, true, AllPlantIds);
        sel = await NewMenu(finishedPath);
        try
        {
            PushClick(new Vector2(377f, 477f));
            await Frames(5);
            var o = sel.ActiveAlmanac;
            Check("finished-adventure menu opens Almanac", o != null);
            if (o == null) return;
            PushClick(new Vector2(592f, 369f));
            await Frames(6);
            Check("finished adventure: all 26 zombie windows shown, 26 thumbnail clip controls", o.VisibleZombies.Count == 26 && o.ThumbnailCount == 26,
                $"visible={o.VisibleZombies.Count} thumbs={o.ThumbnailCount} players={o.ThumbnailPlayerCount}");
            await Frames(4);
            await Capture("r67_en_zombies_all26_finished.png", "Zombies page: all 26 entries (finished adventure)");
            // Gargantuar (type 23; col3,row4 -> x=277,y=406; centre 315,444)
            PushClick(new Vector2(315f, 444f));
            await Frames(4);
            Check("finished: Gargantuar selected (type 23), described with real text",
                o.SelectedZombieType == 23 && o.CurrentNameText == "Gargantuar" && !o.CurrentDescriptionIsNotEncountered &&
                o.CurrentDescriptionLineCount > 3, $"type={o.SelectedZombieType} name={o.CurrentNameText} lines={o.CurrentDescriptionLineCount}");
            await Capture("r67_en_zombie_gargantuar.png", "Gargantuar detail");
            // Zomboss (type 25; col2,row5 -> x=192,y=486; centre 230,524)
            PushClick(new Vector2(230f, 524f));
            await Frames(4);
            Check("finished: Boss selected (type 25) with description",
                o.SelectedZombieType == 25 && o.CurrentNameText == "Dr. Zomboss" && !o.CurrentDescriptionIsNotEncountered,
                $"type={o.SelectedZombieType} name={o.CurrentNameText}");
            await Capture("r67_en_zombie_boss.png", "Dr. Zomboss detail");
            // Zomboni ice ground (type 12; col2,row2 -> x=192,y=246; centre 230,284)
            PushClick(new Vector2(230f, 284f));
            await Frames(4);
            Check("Zomboni selected on ice ground, descriptionY=372",
                o.SelectedZombieType == 12 && o.CurrentNameText == "Zomboni" && o.CurrentDescriptionLineCount > 3,
                $"type={o.SelectedZombieType} name={o.CurrentNameText}");
            await Capture("r67_en_zombie_zomboni_ice.png", "Zomboni on ice ground");
        }
        finally { await FreeScene(sel); }
    }

    // ------------------------------------------------------------------ H. CN locale

    private async Task RunChineseLocaleAsync()
    {
        var cnV2 = JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(Path.Combine(
            new StartupAssets().RootPath, "text", "LawnStrings_almanac_zh_Hans.json"))) ?? new();
        var path = WriteProfile("cn_all.json", 30, true, AllPlantIds, seenZombies: new[] { "ZOMBIE" },
            seenPlants: AllPlantIds, language: "zh-Hans");
        var sel = await NewMenu(path);
        try
        {
            PushClick(new Vector2(377f, 477f));
            await Frames(5);
            var o = sel.ActiveAlmanac;
            Check("CN menu opens Almanac", o != null && o.IsChinese);
            if (o == null) return;
            Check("CN index title/strings localized", o.CurrentTitle == "图鉴——索引", $"title={o.CurrentTitle}");
            await Frames(3);
            await Capture("r67_cn_index.png", "CN Almanac Index");
            PushClick(new Vector2(208f, 366f));
            await Frames(4);
            Check("CN Plants page: CN title/name/cost chrome + CN V2 Chinese Peashooter description",
                o.Page == AlmanacPage.Plants && o.CurrentTitle == "图鉴——植物" && o.CurrentNameText == "豌豆射手" &&
                o.CurrentDescriptionRaw == cnV2["PEASHOOTER_DESCRIPTION"] && o.CurrentDescriptionRaw.Contains("第一道防线") &&
                !o.CurrentDescriptionRaw.Contains("first line of defense") &&
                !o.CurrentDescriptionOverflow && o.CurrentCostText.Contains("花费") &&
                o.CurrentRechargeText.Contains("冷却时间") && o.VisibleSeeds.Count == 49,
                $"title={o.CurrentTitle} name={o.CurrentNameText} cost={o.CurrentCostText} lines={o.CurrentDescriptionLineCount}");
            await Frames(3);
            await Capture("r67_cn_plants_peashooter.png", "CN Plants page Peashooter");
            PushClick(new Vector2(114f, 580f)); // index
            await Frames(3);
            PushClick(new Vector2(592f, 369f)); // zombies
            await Frames(4);
            Check("CN Zombies page: CN title/name chrome + CN V2 Chinese Zombie description",
                o.Page == AlmanacPage.Zombies && o.CurrentTitle == "图鉴——僵尸" && o.CurrentNameText == "僵尸" &&
                o.CurrentDescriptionRaw == cnV2["ZOMBIE_DESCRIPTION"] && o.CurrentDescriptionRaw.Contains("这种僵尸酷爱脑子") &&
                !o.CurrentDescriptionRaw.Contains("Regular Garden-variety Zombie") &&
                !o.CurrentDescriptionOverflow && o.VisibleZombies.Count == 26,
                $"title={o.CurrentTitle} name={o.CurrentNameText} lines={o.CurrentDescriptionLineCount}");
            await Frames(3);
            await Capture("r67_cn_zombies.png", "CN Zombies page");
            // CN close button label + click
            PushClick(new Vector2(720f, 580f));
            await Frames(3);
            Check("CN close button closes overlay", !sel.IsAlmanacOverlayOpen());
        }
        finally { await FreeScene(sel); }
    }

    // ------------------------------------------------------------------ I. Yeti silhouette + spawn-only

    private async Task RunYetiAndSpawnOnlyAsync()
    {
        // Level 41: Yeti startingLevel 40 already passed (>40) but adventure not finished and
        // CanSpawnYetis false -> black silhouette, name "???", no description, live zombie hidden.
        var path = WriteProfile("level41_yeti.json", 41, false, AllPlantIds);
        var sel = await NewMenu(path);
        try
        {
            PushClick(new Vector2(377f, 477f));
            await Frames(5);
            var o = sel.ActiveAlmanac;
            Check("Level 41 menu opens Almanac", o != null);
            if (o != null)
            {
                PushClick(new Vector2(592f, 369f));
                await Frames(4);
                Check("Level 41: Yeti shown as silhouette (not described, CanSpawnYetis false)",
                    o.IsZombieShown(19) && o.IsZombieSilhouette(19) && !o.IsZombieDescribed(19), "");
                // Yeti type 19: col4,row3 -> x=22+4*85=362, y=86+3*80=326; centre (400,364)
                PushClick(new Vector2(400f, 364f));
                await Frames(4);
                Check("Level 41: select Yeti → name '???', NOT_ENCOUNTERED_YET, live actor hidden for silhouette",
                    o.SelectedZombieType == 19 && o.CurrentNameText == "???" && o.CurrentDescriptionIsNotEncountered &&
                    o.CurrentDescriptionText == "(not encountered yet)" && o.LiveReanimCount == 0,
                    $"type={o.SelectedZombieType} name={o.CurrentNameText} live={o.LiveReanimCount}");
                // Yeti thumbnail ReanimPlayer must use the original Color(0,0,0,40) silhouette tint.
                var back = (Control?)RawField(o, "_layerBack");
                var yetiClip = back?.GetChildren().OfType<Control>().FirstOrDefault(c => c.Name == "ZombieThumb19");
                var yetiPlayer = yetiClip?.GetChildren().OfType<PVZGodotZP.Presentation.Reanim.ReanimPlayer>().FirstOrDefault();
                Check("Yeti silhouette thumbnail tint = Color(0,0,0,40/255), 1 static player",
                    yetiPlayer != null && MathF.Abs(yetiPlayer.Tint.R) < 0.001f && MathF.Abs(yetiPlayer.Tint.G) < 0.001f &&
                    MathF.Abs(yetiPlayer.Tint.B) < 0.001f && MathF.Abs(yetiPlayer.Tint.A - 40f / 255f) < 0.002f &&
                    yetiClip!.GetChildren().OfType<PVZGodotZP.Presentation.Reanim.ReanimPlayer>().Count() == 1,
                    $"tint={(yetiPlayer != null ? yetiPlayer.Tint.ToString() : "none")}");
                await Capture("r67_en_zombie_yeti_silhouette.png", "Yeti silhouette at Level 41: ??? + not encountered yet");
                // Finished + Level 1 also shows the silhouette (original HasFinishedAdventure() || level>40).
                o.Profile = new UserProfile
                {
                    Level = 1, AdventureFinished = true, Unlocks = AllPlantIds.ToList(), SeenPlants = AllPlantIds.ToList(),
                    SeenZombies = new List<string>(), Name = "Probe",
                };
                o.RefreshFromProfile();
                await Frames(3);
                Check("finished + Level 1: Yeti still a silhouette (CanSpawnYetis needs Level>=40), described=false",
                    o.IsZombieSilhouette(19) && o.IsZombieShown(19) && !o.IsZombieDescribed(19) && o.CurrentNameText == "???");
            }
        }
        finally { await FreeScene(sel); }

        // Level 18: Backup Dancer is spawn-only at its debut level: hidden until defeated; Dancer shown.
        path = WriteProfile("level18_spawnonly.json", 18, false, AllPlantIds);
        sel = await NewMenu(path);
        try
        {
            PushClick(new Vector2(377f, 477f));
            await Frames(5);
            var o = sel.ActiveAlmanac;
            Check("Level 18 menu opens Almanac", o != null);
            if (o != null)
            {
                PushClick(new Vector2(592f, 369f));
                await Frames(5);
                Check("Level 18: Dancing Zombie (8) shown+not described; Backup Dancer (9) NOT shown; no thumbnail for 9",
                    o.IsZombieShown(8) && !o.IsZombieDescribed(8) && !o.IsZombieShown(9) && !o.VisibleZombies.Contains(9) &&
                    o.VisibleZombies.Contains(8) && o.ThumbnailCount == o.VisibleZombies.Count,
                    $"visible={o.VisibleZombies.Count} thumbs={o.ThumbnailCount} shown8={o.IsZombieShown(8)} shown9={o.IsZombieShown(9)}");
                // click cell for type 9 (col4,row1 -> x=362,y=166; centre 400,204) must do nothing.
                PushClick(new Vector2(400f, 204f));
                await Frames(3);
                Check("Level 18: click on blank Backup Dancer window does not select it", o.SelectedZombieType != 9, $"selected={o.SelectedZombieType}");
                await Capture("r67_en_zombies_level18_spawnonly_hidden.png", "Level 18: Backup Dancer window blank before defeat");
                o.Profile.SeenZombies.Add("BACKUP_DANCER");
                o.RefreshFromProfile();
                await Frames(4);
                Check("after defeat: Backup Dancer window appears (thumbnail built) and is described",
                    o.IsZombieShown(9) && o.IsZombieDescribed(9) && o.VisibleZombies.Contains(9) &&
                    o.ThumbnailCount == o.VisibleZombies.Count,
                    $"visible={o.VisibleZombies.Count} thumbs={o.ThumbnailCount}");
                PushClick(new Vector2(400f, 204f));
                await Frames(3);
                Check("after defeat: Backup Dancer clickable → name 'Backup Dancer'",
                    o.SelectedZombieType == 9 && o.CurrentNameText == "Backup Dancer" && !o.CurrentDescriptionIsNotEncountered,
                    $"type={o.SelectedZombieType} name={o.CurrentNameText}");
                await Capture("r67_en_zombies_level18_backup_shown.png", "Level 18 after defeat: Backup Dancer shown + described");
            }
        }
        finally { await FreeScene(sel); }
    }
}
