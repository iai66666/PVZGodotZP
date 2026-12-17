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
using PVZGodotZP.Presentation.Actors;
using PVZGodotZP.UI.Menus;

namespace PVZGodotZP.Dev;

/// <summary>
/// r66 real-window probe. Uses real LevelScene(1-1 / 2-7 / 2-1 / 2-5) + ActorSceneBridge +
/// LevelRuntime + shared Mt19937 + real ProfileStore files + rendered 800x600 window frames.
/// Verifies wallet persistence/isolation, profile defaults and bool→int compat, actual zombie
/// kill -> DropLootPiece -> visible coin -> click -> flight -> credit -> saved wallet/reload on
/// 2-7 (real drop + reload) and the statistical original rates for 2-7 (v=1,2,4,7). r77 adds the
/// data gate checks: 1-1..1-10 coinDropEnabled=false (real 1-1 zombie kills roll/drop nothing
/// and leave the shared RNG untouched), 2-1..2-10 true and 3-1..5-10 untouched. Also covers
/// generic whack sun window, data-driven 2-1 first-coin guarantee and snapshot coin fields.
/// Run windowed (Godot 4.8 mono console):
///   --path project --resolution 800x600 --fixed-fps 60 --mute res://src/Dev/R66CoinsProbe.tscn -- --out=.../out
/// </summary>
public partial class R66CoinsProbe : Node
{
    private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    private string _out = "work/r66-coins/out";
    private int _checks, _fails;

    public override void _Ready()
    {
        foreach (var a in OS.GetCmdlineUserArgs())
            if (a.StartsWith("--out=", StringComparison.Ordinal)) _out = a[6..];
        if (!Path.IsPathRooted(_out)) _out = Path.Combine(ProjectSettings.GlobalizePath("res://"), _out);
        Directory.CreateDirectory(_out);
        _ = RunAsync();
    }

    private void Check(string name, bool ok, string detail = "")
    {
        _checks++;
        if (!ok) _fails++;
        var line = $"R66COINS {(ok ? "PASS" : "FAIL")} {name}" + (detail.Length > 0 ? " | " + detail : "");
        GD.Print(line);
        if (!ok) GD.PrintErr(line);
    }

    private static T? Field<T>(object o, string name) where T : class =>
        o.GetType().GetField(name, Flags)?.GetValue(o) as T;
    private static object? RawField(object o, string name) => o.GetType().GetField(name, Flags)?.GetValue(o);
    private static void SetField(object o, string name, object? v) =>
        (o.GetType().GetField(name, Flags) ?? throw new Exception("missing field " + name)).SetValue(o, v);
    private async Task Frames(int n = 1)
    {
        for (var i = 0; i < n; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }
    private static bool Near(float a, float b, float eps = 0.001f) => MathF.Abs(a - b) <= eps;

    private string ProfilesDir => Path.Combine(_out, "profiles");

    private string WriteProfile(string name, int level, int coins = 0)
    {
        Directory.CreateDirectory(ProfilesDir);
        var data = GameDataLoader.LoadEmbedded();
        var unlocks = data.Plants.Select(p => p.Id).Append("SHOVEL").Distinct().ToList();
        var o = new Dictionary<string, object?>
        {
            ["Name"] = "R66CoinProbe", ["Language"] = "en", ["Level"] = level, ["Unlocks"] = unlocks,
            ["AdventureFinished"] = false, ["Purchases"] = 0, ["Coins"] = coins,
            ["CoinsEarnedTotal"] = coins, ["DidntPurchasePacketUpgrade"] = 0,
        };
        var path = Path.Combine(ProfilesDir, name + ".json");
        File.WriteAllText(path, JsonSerializer.Serialize(o));
        return path;
    }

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
            // r67: 2-5 (whack tutorial 401..406) and first-run 2-1 (201..207) freeze the
            // cutscene on Dave dialogue. Consume the pending tutorial through the documented
            // dev fast-forward, then keep driving the real runtime/chooser to Battle.
            if (rt.Phase == LevelPhase.Intro && rt.DaveTimelineFrozen)
            {
                rt.DevSkipDaveToIdle();
                continue;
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

    private async Task FreeScene(LevelScene lv)
    {
        if (GodotObject.IsInstanceValid(lv))
        {
            lv.QueueFree();
            await Frames(3);
        }
    }

    private static ActorInstance SyntheticZombie(ActorCatalog catalog, int typeIndex, long handle = 900001)
    {
        var actor = new ActorInstance();
        actor.Initialize(catalog.GetZombie(typeIndex), handle, 560f, 280f, 0, 0, true);
        return actor;
    }

    private static void ClearCoins(LevelRuntime rt)
    {
        if (RawField(rt, "_coins") is IList list) list.Clear();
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
            $"err={err} {im.GetWidth()}x{im.GetHeight()} {note}");
        return im;
    }

    private async Task RunAsync()
    {
        try
        {
            RunStoreTests();
            await RunStoreBoolCompatTest();
            await RunOneOneGate();
            await RunTwoSevenActualAndStats();
            await RunWhackAndGuarantee();
        }
        catch (Exception e)
        {
            _fails++;
            GD.PrintErr("R66COINS EXCEPTION " + e);
        }
        GD.Print($"R66COINS SUMMARY checks={_checks} pass={_checks - _fails} fail={_fails}");
        Engine.TimeScale = 1;
        GetTree().Quit(_fails == 0 && _checks > 0 ? 0 : 1);
    }

    // ------------------------------------------------------------------ UserProfileStore
    private void RunStoreTests()
    {
        Directory.CreateDirectory(ProfilesDir);
        var path = Path.Combine(ProfilesDir, "store_sync.json");
        // Legacy single-profile JSON without any r66 fields: Coins/earned/declines default to 0,
        // Purchases keeps its original integer meaning 0..4 (2 here), other fields untouched.
        File.WriteAllText(path,
            "{\n  \"Name\": \"CoinTester\",\n  \"Language\": \"en\",\n  \"Level\": 5,\n  \"Unlocks\": [\"PEASHOOTER\",\"SUNFLOWER\"],\n  \"AdventureFinished\": false,\n  \"Purchases\": 2\n}\n");
        OS.SetEnvironment("PVZ_PROFILE_PATH", path);
        var p = UserProfileStore.LoadOrCreate();
        Check("store: legacy profile loads Coins=0, earned=0, declines=0, Purchases=2",
            p.Coins == 0 && p.CoinsEarnedTotal == 0 && p.DidntPurchasePacketUpgrade == 0 && p.Purchases == 2 &&
            p.Name == "CoinTester" && p.Unlocks.SequenceEqual(new[] { "PEASHOOTER", "SUNFLOWER" }),
            $"coins={p.Coins} earned={p.CoinsEarnedTotal} declined={p.DidntPurchasePacketUpgrade} purchases={p.Purchases}");

        Check("store: AddCoins(+49) → 49 and lifetime earned 49",
            UserProfileStore.AddCoins(p, 49) == 49 && p.Coins == 49 && p.CoinsEarnedTotal == 49);
        Check("store: TrySpendCoins(50) declines with no deduction", !UserProfileStore.TrySpendCoins(p, 50) && p.Coins == 49);
        Check("store: TrySpendCoins(20) → wallet 29, earned stays 49, Purchases stays 2",
            UserProfileStore.TrySpendCoins(p, 20) && p.Coins == 29 && p.CoinsEarnedTotal == 49 && p.Purchases == 2);
        p.DidntPurchasePacketUpgrade++;
        p.DidntPurchasePacketUpgrade++;
        UserProfileStore.Save(p);
        var reloaded = UserProfileStore.LoadOrCreate();
        Check("store: Save→Load round-trips Coins 29 / earned 49 / declines 2 / Purchases 2",
            reloaded.Coins == 29 && reloaded.CoinsEarnedTotal == 49 && reloaded.DidntPurchasePacketUpgrade == 2 &&
            reloaded.Purchases == 2, $"coins={reloaded.Coins} earned={reloaded.CoinsEarnedTotal} declined={reloaded.DidntPurchasePacketUpgrade}");

        // Isolation: creating and crediting another profile must never touch CoinTester.
        var other = UserProfileStore.CreateProfile("OtherUser");
        Check("store: second profile created and selected", other is not null && other!.Coins == 0 && other.Purchases == 0);
        UserProfileStore.AddCoins(other!, 100);
        UserProfileStore.Save(other!);
        var back = UserProfileStore.SwitchProfile("CoinTester");
        Check("store: profile isolation — CoinTester still 29 while OtherUser has 100",
            back is not null && back!.Coins == 29 && UserProfileStore.FindProfile("OtherUser")!.Coins == 100,
            $"tester={back?.Coins} other={UserProfileStore.FindProfile("OtherUser")?.Coins}");

        // Original AddCoins clamp: a huge credit clamps at 99999; spending to below zero clamps at 0.
        var clamped = UserProfileStore.LoadOrCreate();
        UserProfileStore.AddCoins(clamped, 200000);
        Check("store: AddCoins clamps wallet at 99999", clamped.Coins == CoinRules.MaxWallet, $"coins={clamped.Coins}");
        UserProfileStore.Save(clamped);
        var afterClamp = UserProfileStore.LoadOrCreate();
        Check("store: clamped 99999 persisted through Save/Load", afterClamp.Coins == 99999 && afterClamp.Purchases == 2);

        // Default preset profile remains semantically unchanged (clone/save fields).
        var freshPath = Path.Combine(ProfilesDir, "store_fresh.json");
        OS.SetEnvironment("PVZ_PROFILE_PATH", freshPath);
        var fresh = UserProfileStore.LoadOrCreate();
        Check("store: fresh profile defaults Coins=0/Purchases=0/declines=0/earned=0",
            fresh.Coins == 0 && fresh.CoinsEarnedTotal == 0 && fresh.DidntPurchasePacketUpgrade == 0 && fresh.Purchases == 0 &&
            UserProfileStore.GetProfiles().Count == 1);
        Check("store: price helper tiers 75/500/2000/8000 and display $10/$50/$1000/$10,000",
            CoinRules.GetPacketUpgradeCost(0) == 75 && CoinRules.GetPacketUpgradeCost(1) == 500 &&
            CoinRules.GetPacketUpgradeCost(2) == 2000 && CoinRules.GetPacketUpgradeCost(3) == 8000 &&
            CoinRules.GetPacketUpgradeCost(4) == 0 &&
            CoinRules.GetMoneyString(1) == "$10" && CoinRules.GetMoneyString(5) == "$50" &&
            CoinRules.GetMoneyString(100) == "$1000" && CoinRules.GetMoneyString(1000) == "$10,000");
    }

    private async Task RunStoreBoolCompatTest()
    {
        var path = Path.Combine(ProfilesDir, "store_bool_compat.json");
        File.WriteAllText(path,
            "{\"Name\":\"BoolOld\",\"Language\":\"en\",\"Level\":3,\"Unlocks\":[],\"AdventureFinished\":false,\"Purchases\":1,\"Coins\":7,\"DidntPurchasePacketUpgrade\":true}\n");
        OS.SetEnvironment("PVZ_PROFILE_PATH", path);
        var p = UserProfileStore.LoadOrCreate();
        Check("store: early bool DidntPurchasePacketUpgrade=true reads as int 1; Coins 7 preserved",
            p.DidntPurchasePacketUpgrade == 1 && p.Coins == 7 && p.CoinsEarnedTotal == 7 && p.Purchases == 1,
            $"declined={p.DidntPurchasePacketUpgrade} coins={p.Coins} earned={p.CoinsEarnedTotal}");
        UserProfileStore.Save(p);
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        var current = doc.RootElement.GetProperty("Profiles").EnumerateArray()
            .First(e => e.GetProperty("Name").GetString() == "BoolOld");
        var declined = current.GetProperty("DidntPurchasePacketUpgrade");
        Check("store: normalized save writes DidntPurchasePacketUpgrade as JSON number 1",
            declined.ValueKind == JsonValueKind.Number && declined.GetInt32() == 1,
            $"kind={declined.ValueKind} value={declined}");
        await Frames(1);
    }

    // ------------------------------------------------------------------ 1-1 original first-run coin gate
    private async Task RunOneOneGate()
    {
        var first = Enumerable.Range(1, 10).Select(i => "1-" + i).ToArray();
        var second = Enumerable.Range(1, 10).Select(i => "2-" + i).ToArray();
        var later = Enumerable.Range(3, 3).SelectMany(area => Enumerable.Range(1, 10).Select(sub => area + "-" + sub)).ToArray();
        var embedded = GameDataLoader.LoadEmbedded();
        var firstStates = first.Select(id => embedded.Levels.Single(l => l.Definition.Id == id).Definition.CoinDropEnabled).ToArray();
        var secondStates = second.Select(id => embedded.Levels.Single(l => l.Definition.Id == id).Definition.CoinDropEnabled).ToArray();
        var laterStates = later.Select(id => embedded.Levels.Single(l => l.Definition.Id == id).Definition.CoinDropEnabled).ToArray();
        Check("data: 1-1..1-10 coinDropEnabled=false; 2-1..2-10 true; 3-1..5-10 untouched true",
            embedded.Levels.Count == 50 && firstStates.Length == 10 && firstStates.All(v => !v) &&
            secondStates.Length == 10 && secondStates.All(v => v) && laterStates.Length == 30 && laterStates.All(v => v),
            $"1-x disabled={firstStates.Count(v => !v)}/10; 2-x enabled={secondStates.Count(v => v)}/10; 3-1..5-10 enabled={laterStates.Count(v => v)}/30");

        var profilePath = WriteProfile("one_one", 1);
        var (lv, rt, bridge) = await NewBattle(profilePath, "1-1");
        try
        {
            var definition = (LevelDefinition)lv.GetType().GetField("_definition", Flags)!.GetValue(lv)!;
            Check("1-1 level data disables coin drops (coinDropEnabled=false on the live LevelScene definition)",
                rt.Definition.Id == "1-1" && definition.Id == "1-1" && !rt.Definition.CoinDropEnabled && !definition.CoinDropEnabled,
                $"runtimeId={rt.Definition.Id} runtimeEnabled={rt.Definition.CoinDropEnabled} sceneEnabled={definition.CoinDropEnabled}");
            var catalog = ActorCatalog.LoadEmbedded();
            var spawns = 0;
            var guard = 0;
            while (spawns < 40 && guard++ < 2000)
            {
                var y = bridge.GetRowY(2);
                var spawn = bridge.Spawn(new ActorSpawnRequest("Z_01", 520f, y, 2, true, false, string.Empty, Array.Empty<string>()));
                spawns++;
                bridge.ApplyDamageToActor(spawn.Id, 1000, DamageKind.Normal);
                rt.Step();
            }
            await Frames(2);
            var disk = UserProfileStore.LoadOrCreate();
            var views = (IDictionary)RawField(lv, "_coinViews")!;
            Check("1-1 40 real zombie kills through actor/bridge/runtime never roll or drop a coin; wallet and disk stay 0",
                spawns == 40 && rt.Phase == LevelPhase.Battle &&
                rt.CoinDropRollCount == 0 && rt.CoinDropMoneyCount == 0 && rt.CoinDropSunBurstCount == 0 &&
                rt.LastCoinDropOutcome == CoinDropOutcome.None && rt.LastCoinDropHit == -1 &&
                rt.Coins.Count == 0 && views.Count == 0 && rt.WalletCoins == 0 && rt.CoinsCollected == 0 && disk.Coins == 0,
                $"spawns={spawns} phase={rt.Phase} rolls={rt.CoinDropRollCount} moneyDrops={rt.CoinDropMoneyCount} outcome={rt.LastCoinDropOutcome} hit={rt.LastCoinDropHit} coins={rt.Coins.Count} views={views.Count} wallet={rt.WalletCoins} disk={disk.Coins}");
            await Capture("r66_1-1_coin_gate_no_drop.png", "1-1 coinDropEnabled=false: 40 real zombie kills leave no coin or roll");

            // The gate is before the shared board RNG draw: repeated direct requests cannot
            // alter the RNG, counters, coins, outcome or wallet.
            var normal = SyntheticZombie(catalog, SimCombat.ZombieNormal);
            var rngBefore = rt.Rng.StateHash();
            for (var i = 0; i < 1000; i++)
                rt.RequestZombieLoot(normal, ZombieLootReason.NormalDeath);
            var rngAfter = rt.Rng.StateHash();
            await Frames(1);
            Check("1-1 disabled gate returns before Rand(30000): 1000 direct requests leave roll/money/outcome, coins, wallet and RNG unchanged",
                rt.CoinDropRollCount == 0 && rt.CoinDropMoneyCount == 0 && rt.LastCoinDropOutcome == CoinDropOutcome.None &&
                rt.LastCoinDropHit == -1 && rt.Coins.Count == 0 && rt.WalletCoins == 0 && rngAfter == rngBefore,
                $"requests=1000 rolls={rt.CoinDropRollCount} moneyDrops={rt.CoinDropMoneyCount} outcome={rt.LastCoinDropOutcome} hit={rt.LastCoinDropHit} coins={rt.Coins.Count} wallet={rt.WalletCoins} rng={rngBefore:X16}->{rngAfter:X16}");
        }
        finally { await FreeScene(lv); }
    }

    private readonly Dictionary<CoinDropOutcome, int> _coins = new();
    private void Bump(CoinDropOutcome outcome) => _coins[outcome] = (_coins.TryGetValue(outcome, out var n) ? n : 0) + 1;
    private void ResetCounts()
    {
        _coins.Clear();
        foreach (CoinDropOutcome outcome in Enum.GetValues(typeof(CoinDropOutcome))) _coins[outcome] = 0;
    }

    // ------------------------------------------------------------------ 2-7 actual + stats
    private async Task RunTwoSevenActualAndStats()
    {
        var profilePath = WriteProfile("two_seven", 17);
        var (lv, rt, bridge) = await NewBattle(profilePath, "2-7");
        try
        {
            Check("2-7 level data enables coin drops (coinDropEnabled=true)",
                rt.Definition.Id == "2-7" && rt.Definition.CoinDropEnabled && rt.Definition.CoinDropRule == null,
                $"id={rt.Definition.Id} coinDropEnabled={rt.Definition.CoinDropEnabled}");
            var catalog = ActorCatalog.LoadEmbedded();
            var dropsBefore = rt.CoinDropMoneyCount;
            var spawns = 0;
            var guard = 0;
            while (rt.CoinDropMoneyCount == dropsBefore && guard++ < 300)
            {
                var y = bridge.GetRowY(0);
                var spawn = bridge.Spawn(new ActorSpawnRequest("Z_01", 520f, y, 0, true, false, string.Empty, Array.Empty<string>()));
                spawns++;
                bridge.ApplyDamageToActor(spawn.Id, 1000, DamageKind.Normal);
                if (rt.CoinDropMoneyCount == dropsBefore)
                    rt.Step();
            }
            Check("2-7 actual zombie kill drops money through the real actor/bridge/runtime path",
                rt.CoinDropMoneyCount == dropsBefore + 1 && rt.Coins.Count > 0 && rt.LastCoinDropOutcome is CoinDropOutcome.Silver or CoinDropOutcome.Gold,
                $"spawns={spawns} drops={rt.CoinDropMoneyCount - dropsBefore} outcome={rt.LastCoinDropOutcome} hit={rt.LastCoinDropHit} coins={rt.Coins.Count}");
            if (rt.Coins.Count == 0) return;
            var coin0 = rt.Coins[^1];
            var walletBefore = rt.WalletCoins;
            Check("2-7 drop is silver/gold only before any slot upgrade (diamond window off)",
                coin0.Kind is CoinKind.Silver or CoinKind.Gold && coin0.Value == CoinRules.GetCoinValue(coin0.Kind) &&
                rt.PacketUpgrades == 0, $"kind={coin0.Kind} value={coin0.Value} pos=({coin0.X:F1},{coin0.Y:F1}) groundY={coin0.GroundY:F1}");
            await Frames(2);
            var views = (IDictionary)RawField(lv, "_coinViews")!;
            var view = views.Contains(coin0.Id) ? views[coin0.Id] as CoinSprite : null;
            Check("2-7 coin view exists and uses CoinGlow + static dollar face while airborne",
                view is not null && view!.ReanimVisible == false && view.UsesDollarFace && view.Kind == coin0.Kind,
                $"view={(view != null)} reanimVisible={view?.ReanimVisible} dollar={view?.UsesDollarFace}");
            await Capture("r66_2-7_coin_air.png", "airborne coin: CoinGlow + dollar face");

            var steps = 0;
            while (rt.Coins.Count > 0 && rt.Coins.Any(c => c.Id == coin0.Id && !c.HitGround) && steps++ < 300)
            {
                rt.Step();
                await Frames(1);
            }
            var landed = rt.Coins.FirstOrDefault(c => c.Id == coin0.Id);
            Check("2-7 coin lands naturally and stays clickable on the lawn (no auto-collect)",
                landed.Id == coin0.Id && landed.HitGround && !landed.Collected && landed.FadeTicks == 0 &&
                MathF.Abs(landed.X - MathF.Round(landed.X)) < 0.01f && MathF.Abs(landed.Y - landed.GroundY) < 0.01f &&
                landed.GroundY >= 80f && landed.GroundY <= 521f,
                $"flightTicks={steps} pos=({landed.X:F1},{landed.Y:F1}) groundY={landed.GroundY:F1}");
            await Frames(2);
            var landedView = views.Contains(coin0.Id) ? views[coin0.Id] as CoinSprite : null;
            Check("2-7 landed silver/gold shows its spin reanim (dollar face hidden)",
                landedView is not null && landedView!.ReanimVisible && !landedView.UsesDollarFace && landedView.Player is not null,
                $"reanimVisible={landedView?.ReanimVisible} dollar={landedView?.UsesDollarFace} player={(landedView?.Player != null)}");
            await Capture("r66_2-7_coin_landed.png", "landed coin: standing reanim");

            // Real LevelScene click dispatch -> Coin::MouseDown equivalent: Collected starts,
            // wallet is still untouched until the flight reaches <12 px of (39,558).
            lv.GetType().GetMethod("HandleBattleClick", Flags)!.Invoke(lv, new object[] { new Vector2(landed.X + 30f, landed.Y + 30f) });
            await Frames(1);
            var collecting = rt.Coins.FirstOrDefault(c => c.Id == coin0.Id);
            Check("2-7 click sets coin collecting and shows coin bank; wallet not yet credited",
                collecting.Collected && rt.WalletCoins == walletBefore && rt.CoinBankFadeTicks > 0 &&
                CoinRules.GetMoneyString(walletBefore) == "$0",
                $"collected={collecting.Collected} wallet={rt.WalletCoins} bankFade={rt.CoinBankFadeTicks}");
            var flightTicks = 0;
            var capturedFlight = false;
            while (rt.WalletCoins == walletBefore && flightTicks++ < 300)
            {
                rt.Step();
                if (!capturedFlight && flightTicks >= 4)
                {
                    await Frames(1);
                    await Capture("r66_2-7_coin_collecting.png", "collected flight toward bank");
                    capturedFlight = true;
                }
            }
            await Frames(2);
            Check("2-7 coin flight credits exactly its value to wallet after arrival",
                rt.WalletCoins == walletBefore + coin0.Value && rt.CoinsCollected == coin0.Value &&
                rt.CoinBankFadeTicks > 0,
                $"wallet {walletBefore}->{rt.WalletCoins} value={coin0.Value} flightTicks={flightTicks} bankFade={rt.CoinBankFadeTicks} " +
                $"display={CoinRules.GetMoneyString(rt.WalletCoins)}");
            var img = await Capture("r66_2-7_coinbank_after.png", "2-7 coinbank HUD visible after pickup");

            // Persistence: fresh store read from disk (new object) and raw JSON.
            var persisted = UserProfileStore.LoadOrCreate();
            using (var doc = JsonDocument.Parse(File.ReadAllText(profilePath)))
            {
                var current = doc.RootElement.GetProperty("Profiles").EnumerateArray()
                    .First(e => e.GetProperty("Name").GetString() == "R66CoinProbe");
                var diskCoins = current.GetProperty("Coins").GetInt32();
                Check("2-7 pickup persisted to profile JSON and reload returns same wallet",
                    persisted.Coins == rt.WalletCoins && diskCoins == rt.WalletCoins &&
                    persisted.CoinsEarnedTotal >= coin0.Value && persisted.Purchases == 0,
                    $"memory={rt.WalletCoins} reload={persisted.Coins} disk={diskCoins} earned={persisted.CoinsEarnedTotal}");
            }
            if (img is not null)
            {
                // Coin bank is drawn at (57,568). Measure green-ish text pixels in its text band;
                // this proves the HUD frame actually rendered the balance.
                var green = 0;
                for (var y = 572; y < 595; y++)
                for (var x = 90; x < 175; x++)
                {
                    var px = img.GetPixel(x, y);
                    if (px.G > 0.65f && px.R < 0.85f && px.B < 0.55f && px.A > 0.5f) green++;
                }
                Check("2-7 HUD coinbank frame contains rendered green balance pixels", green > 30, $"greenPixels={green}");
            }

            ClearCoins(rt);
            // Allowed 2-7 pool values: ZOMBIE=1, CONEHEAD=2, SCREEN_DOOR=4, FOOTBALL=7.
            foreach (var (typeIndex, v) in new[] { (SimCombat.ZombieNormal, 1), (SimCombat.ZombieCone, 2), (6, 4), (7, 7) })
            {
                var actor = SyntheticZombie(catalog, typeIndex, 910000 + typeIndex);
                var rolls = 12000;
                ResetCounts();
                for (var i = 0; i < rolls; i++)
                {
                    rt.RequestZombieLoot(actor, ZombieLootReason.NormalDeath);
                    Bump(rt.LastCoinDropOutcome);
                }
                ClearCoins(rt);
                var total = rolls - _coins[CoinDropOutcome.None];
                var p = Math.Min(1.0, 2500.0 * v / 30000.0);
                var sigma = Math.Sqrt(rolls * p * (1 - p));
                var expectedSilver = rolls * 2250.0 * v / 30000.0;
                var expectedGold = rolls * 250.0 * v / 30000.0;
                Check($"2-7 stats v={v}: total ≈{100 * p:F2}% (2500v/30000), silver ≈{100 * expectedSilver / rolls:F2}%, gold ≈{100 * expectedGold / rolls:F2}%",
                    Math.Abs(total - rolls * p) <= 5 * Math.Max(1, sigma) &&
                    _coins[CoinDropOutcome.Diamond] == 0 &&
                    Math.Abs(_coins[CoinDropOutcome.Silver] - expectedSilver) <= 5 * Math.Sqrt(rolls * Math.Min(1, 2250.0 * v / 30000.0) * Math.Max(0.01, 1 - 2250.0 * v / 30000.0)) + 1 &&
                    Math.Abs(_coins[CoinDropOutcome.Gold] - expectedGold) <= 5 * Math.Sqrt(rolls * Math.Min(1, 250.0 * v / 30000.0) * Math.Max(0.05, 1 - 250.0 * v / 30000.0)) + 1 &&
                    _coins[CoinDropOutcome.Silver] + _coins[CoinDropOutcome.Gold] == total,
                    $"rolls={rolls} none={_coins[CoinDropOutcome.None]} silver={_coins[CoinDropOutcome.Silver]} gold={_coins[CoinDropOutcome.Gold]} " +
                    $"diamond={_coins[CoinDropOutcome.Diamond]} total={total} ({100.0 * total / rolls:F3}%) expected={rolls * p:F1}±{5 * sigma:F1}");
            }
        }
        finally { await FreeScene(lv); }

        // Re-enter 2-7 with the same profile on a new LevelScene: the wallet credited by the
        // real pickup above must be loaded, not reset to 0 (r77: 1-1 no longer drops coins).
        var savedCoins = UserProfileStore.LoadOrCreate().Coins;
        OS.SetEnvironment("PVZ_PROFILE_PATH", profilePath);
        Engine.TimeScale = 0;
        var ps = GD.Load<PackedScene>("res://src/Scenes/LevelScene.tscn")!;
        var lv2 = ps.Instantiate<LevelScene>();
        typeof(LevelScene).GetField("_levelId", Flags)!.SetValue(lv2, "2-7");
        AddChild(lv2);
        await Frames(3);
        var rt2 = Field<LevelRuntime>(lv2, "_runtime")!;
        Check("2-7 re-enter loads saved wallet into the new runtime (not reset to 0)",
            savedCoins > 0 && rt2.WalletCoins == savedCoins && rt2.CoinsCollected == 0 && rt2.Coins.Count == 0 &&
            rt2.Definition.Id == "2-7",
            $"saved={savedCoins} loaded={rt2.WalletCoins} levelCollected={rt2.CoinsCollected} coins={rt2.Coins.Count}");
        await FreeScene(lv2);
    }

    // ------------------------------------------------------------------ whack + 2-1 guarantee
    private async Task RunWhackAndGuarantee()
    {
        // Whack-a-zombie: the generic DropLootPiece's sun window replaces the old approximation.
        var whackProfile = WriteProfile("whack", 15);
        var (wlv, wrt, _) = await NewBattle(whackProfile, "2-5");
        try
        {
            Check("2-5 Dave whack tutorial finished through documented probe skip; battle is on the shifted 9050 timeline",
                wrt.WhackAZombieActive && wrt.DaveShiftTicks == 2500 && wrt.DaveVariantId == "whack-any-round" &&
                wrt.DaveTutorialState == 0 && !wrt.ReadySetPlantEnabled && wrt.BattleStartTick == 9050 && wrt.TimelineTick == 9050,
                $"active={wrt.WhackAZombieActive} variant={wrt.DaveVariantId} shift={wrt.DaveShiftTicks} tutorial={wrt.DaveTutorialState} battleStart={wrt.BattleStartTick} timeline={wrt.TimelineTick}");
            var catalog = ActorCatalog.LoadEmbedded();
            var actor = SyntheticZombie(catalog, SimCombat.ZombieNormal, 920001);
            var sunsBefore = wrt.Suns.Count;
            var walletBefore = wrt.WalletCoins;
            var dropsBefore = wrt.CoinDropSunBurstCount;
            var rolls = 0;
            while (wrt.CoinDropSunBurstCount == dropsBefore && rolls++ < 400)
                wrt.RequestZombieLoot(actor, ZombieLootReason.DieWithLoot);
            var newSuns = wrt.Suns.Skip(sunsBefore).ToList();
            Check("2-5 whack: generic DropLootPiece produces the 3x COIN_SUN sun window via shared RNG",
                wrt.CoinDropSunBurstCount == dropsBefore + 1 && wrt.WhackLootDropCount >= 1 && wrt.WhackLootDropCount == wrt.CoinDropSunBurstCount &&
                newSuns.Count == 3 && newSuns.All(s => s.Value == 25 && !s.FromPlant && s.FromCoinMotion && !s.Collected && s.Scale == 1f),
                $"rolls={rolls} bursts={wrt.CoinDropSunBurstCount} whackLoot={wrt.WhackLootDropCount} suns+={newSuns.Count} " +
                $"all=" + string.Join(";", newSuns.Select(s => $"{s.Value}:plant={s.FromPlant}:coin={s.FromCoinMotion}:x={s.X:F1},y={s.Y:F1}")));
            // Whack window drops are suns, never wallet money: a burst adds no money coin for itself.
            Check("2-5 whack: sun burst is not money (wallet unchanged, no wallet credit on spawn)",
                wrt.WalletCoins == walletBefore && wrt.CoinsCollected == 0);
            // Existing whack collect pipeline still collects these COIN_MOTION_COIN suns.
            var sun0 = wrt.Suns.First(s => s.FromCoinMotion);
            var sunBefore = wrt.Sun;
            var clicked = wrt.CollectSunAt(new Vector2(sun0.X, sun0.Y));
            for (var i = 0; i < 400 && wrt.Sun == sunBefore; i++) wrt.Step();
            Check("2-5 whack: whack sun is collectable through the existing sun pickup (bank sun +25)",
                clicked && wrt.Sun == sunBefore + 25, $"sun {sunBefore}->{wrt.Sun} clicked={clicked}");
            Check("2-5 whack: normal money drops also occur via the generic DropLootPiece coin tiers (not only the old sun window)",
                wrt.CoinDropMoneyCount > 0 && wrt.CoinDropRollCount == rolls,
                $"moneyDrops={wrt.CoinDropMoneyCount} rolls={wrt.CoinDropRollCount} moneyCoins={wrt.Coins.Count}");
        }
        finally { await FreeScene(wlv); }

        // 2-1 data-driven first coin guarantee (forced hit 1000 after wave 5) with real runtime.
        var p21 = WriteProfile("two_one", 11);
        var (lv21, rt21, _) = await NewBattle(p21, "2-1");
        try
        {
            Check("2-1 Dave first-201 tutorial finished through documented probe skip; battle is at shifted 11880",
                rt21.DaveShiftTicks == 2500 && rt21.DaveVariantId == "first-201" && rt21.BattleStartTick == 11880 &&
                rt21.Phase == LevelPhase.Battle && rt21.TimelineTick == 11880 && rt21.GraveCount == 4,
                $"variant={rt21.DaveVariantId} shift={rt21.DaveShiftTicks} battleStart={rt21.BattleStartTick} timeline={rt21.TimelineTick} phase={rt21.Phase} graves={rt21.GraveCount}");
            Check("2-1 level data enables coin drops (coinDropEnabled=true) with its first-coin guarantee data",
                rt21.Definition.CoinDropEnabled && rt21.Definition.CoinDropRule is { } rule21 &&
                rule21.FirstCoinGuaranteeAfterWave == 5 && rule21.FirstCoinForcedHit == 1000,
                $"coinDropEnabled={rt21.Definition.CoinDropEnabled} rule={rt21.Definition.CoinDropRule?.FirstCoinGuaranteeAfterWave}/{rt21.Definition.CoinDropRule?.FirstCoinForcedHit}");
            var catalog = ActorCatalog.LoadEmbedded();
            var normal = SyntheticZombie(catalog, SimCombat.ZombieNormal, 930001);
            SetField(rt21, "_waveIndex", 6); // original mCurrentWave > 5 without any level-id branch
            var preHash = rt21.Rng.StateHash();
            var rawClone = rt21.Rng.Clone();
            var rawRoll = rawClone.NextBelow(30000);
            rt21.RequestZombieLoot(normal, ZombieLootReason.NormalDeath);
            Check("2-1 data coinDropRule: first successful coin after wave 5 is forced hit 1000 silver (Rand(30000) still consumed)",
                rt21.LastCoinDropHit == 1000 && rt21.LastCoinDropOutcome == CoinDropOutcome.Silver && rt21.DroppedFirstCoin &&
                rt21.CoinDropMoneyCount == 1 && rt21.Coins.Count > 0 && rt21.Coins[^1].Kind == CoinKind.Silver &&
                rt21.Rng.StateHash() != preHash,
                $"rawRoll={rawRoll} forcedHit={rt21.LastCoinDropHit} outcome={rt21.LastCoinDropOutcome} first={rt21.DroppedFirstCoin} coins={rt21.Coins.Count}");
            ClearCoins(rt21);
        }
        finally { await FreeScene(lv21); }

        // Deterministic mid-level resume snapshot: coin counters and wallet survive replay check.
        // r77: 1-1 no longer drops, so the snapshot is captured from a real 2-7 battle after a
        // natural coin drop; here we assert snapshot fields serialize/parse and carry the coin summary.
        var pResume = WriteProfile("resume", 17);
        var (rlv, rrt, rbridge) = await NewBattle(pResume, "2-7");
        try
        {
            var catalog = ActorCatalog.LoadEmbedded();
            var normal = SyntheticZombie(catalog, SimCombat.ZombieNormal, 940001);
            var dropsBefore = rrt.CoinDropMoneyCount;
            for (var i = 0; i < 400 && rrt.CoinDropMoneyCount == dropsBefore; i++)
                rrt.RequestZombieLoot(normal, ZombieLootReason.NormalDeath);
            Check("resume capture: real coin drop recorded in runtime counters before snapshot",
                rrt.CoinDropMoneyCount > 0 && rrt.Coins.Count > 0 && rrt.LastCoinDropOutcome is CoinDropOutcome.Silver or CoinDropOutcome.Gold,
                $"level={rrt.Definition.Id} drops={rrt.CoinDropMoneyCount} coins={rrt.Coins.Count}");
            var captured = rrt.TryCaptureMidlevelSnapshot(out var snap, out var capErr);
            Check("resume capture: TryCaptureMidlevelSnapshot succeeds and carries coin counters",
                captured && capErr.Length == 0 && snap.CoinDropMoneyCount == rrt.CoinDropMoneyCount &&
                snap.CoinsCollected == rrt.CoinsCollected && snap.WalletCoinsAtCapture == rrt.WalletCoins &&
                snap.DroppedFirstCoin == rrt.DroppedFirstCoin,
                $"captured={captured} err={capErr} drops={snap?.CoinDropMoneyCount}/{rrt.CoinDropMoneyCount} " +
                $"coins={snap?.CoinsCollected}/{rrt.CoinsCollected} wallet={snap?.WalletCoinsAtCapture}/{rrt.WalletCoins}");
            var payload = LevelRuntime.SerializeMidlevelSnapshot(snap!);
            var parsed = LevelRuntime.TryParseMidlevelSnapshot(payload, out var back, out var parseErr);
            Check("resume capture: serialized snapshot round-trips coin fields and remains valid",
                parsed && parseErr.Length == 0 && back.CoinDropMoneyCount == snap!.CoinDropMoneyCount &&
                back.LevelCoinsCollected == snap.LevelCoinsCollected && back.DiamondsCollected == snap.DiamondsCollected &&
                back.DroppedFirstCoin == snap.DroppedFirstCoin && back.WalletCoinsAtCapture == snap.WalletCoinsAtCapture,
                $"parsed={parsed} err={parseErr} payloadBytes={payload.Length}");
            ClearCoins(rrt);
        }
        finally { await FreeScene(rlv); }
    }
}
