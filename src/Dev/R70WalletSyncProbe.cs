using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.Level;
using PVZGodotZP.UI.Menus;

namespace PVZGodotZP.Dev;

/// <summary>
/// r70-wallet-sync: real LevelScene probe for the live Dave upsell answer. It drives the
/// shipped LevelScene through real dialogue/modal clicks (YES 425,527 / NO 522,527), then
/// asserts the SAME runtime immediately mirrors the saved profile: WalletCoins / coin-HUD
/// money string, PacketUpgrades, SeedChooserDecision (Purchases / EffectiveCapacity /
/// Required), BankSlotCount and Dave's local counters. It also covers NO, a NO->YES reopen
/// chain, the 7-available-seeds case where the refreshed decision switches to auto cards,
/// and production capture -> fresh resume -> recapture -> second resume parity (including
/// shared board RNG and no second charge/save).
/// Run headless: Godot_console.exe --headless --path project --fixed-fps 60 --mute --
///      --scene=res://src/Dev/R70WalletSyncProbe.tscn --r70-out=<outDir>
/// Run windowed with screenshots: same without --headless, add --r70-shots=1.
/// </summary>
public partial class R70WalletSyncProbe : Node
{
    private const BindingFlags F = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;
    private const uint Seed = 20261213;
    private string _out = "work/r70-wallet-sync/final/R70WalletSyncProbe";
    private bool _shots;
    private int _checks;
    private int _passed;
    private int _failed;
    private int _profileSeq;
    private bool _finished;
    private GameData _data = null!;

    private sealed class Rig
    {
        public LevelScene Level = null!;
        public LevelRuntime Rt = null!;
        public string ProfilePath = string.Empty;
    }

    private sealed class DriveTrace
    {
        public int Guard;
        public int DialogueClicks;
        public int ModalWaitDone;
        public int ModalMessage = -1;
        public int Cost = -1;
        public int Slots = -1;
        public int ChooserConfirms;
        public int ChooserRequiredAtConfirm = -1;
        public string Picks = string.Empty;
        public bool SawChooser;
        public bool SecondOffer;
        public bool SawShovel;
    }

    private sealed class SyncState
    {
        public uint Seed;
        public int Tick;
        public int TimelineTick;
        public int BattleTick;
        public int BattleStartTick;
        public int IntroEndTick;
        public int Shift;
        public int DaveCoins;
        public int DavePurchases;
        public int DaveDeclines;
        public int DaveStartingCoins;
        public int DaveStartingPurchases;
        public int WalletCoins;
        public int PacketUpgrades;
        public long CoinsEarnedTotal;
        public int BankSlots;
        public int ChooserRequired;
        public int ChooserRequiredCount;
        public int ChooserEffectiveCapacity;
        public int ChooserBaseCapacity;
        public int ChooserPurchases;
        public int ChooserAvailableCount;
        public bool ChooserShow;
        public string ChooserPolicy = string.Empty;
        public string ChooserReason = string.Empty;
        public string AutoSeeds = string.Empty;
        public string ChooserSelected = string.Empty;
        public string BattleCards = string.Empty;
        public int ActionCount;
        public int MessageIndex;
        public int OfferCost;
        public int OfferSlots;
        public string Phase = string.Empty;
        public string DavePhase = string.Empty;
        public string VariantId = string.Empty;
        public string Event = string.Empty;
        public string AdviceKey = string.Empty;
        public bool DaveAvailable;
        public bool ScriptActive;
        public bool OfferPending;
        public bool ReplayFlag;
        public bool ResumePrompt;
        public bool TreePaused;
        public ulong RngHash;

        public string Summary() =>
            "seed=" + Seed + " tick=" + Tick + " timeline=" + TimelineTick + " battleTick=" + BattleTick +
            " battleStart=" + BattleStartTick + " introEnd=" + IntroEndTick + " shift=" + Shift +
            " phase=" + Phase + " davePhase=" + DavePhase + " variant=" + VariantId + " event=" + Event +
            " daveCoins=" + DaveCoins + "/" + DaveStartingCoins + " davePurchases=" + DavePurchases + "/" + DaveStartingPurchases +
            " declines=" + DaveDeclines + " advice=" + AdviceKey + " msg=" + MessageIndex + " offerPending=" + OfferPending +
            " offerCost=" + OfferCost + " offerSlots=" + OfferSlots + " available=" + DaveAvailable +
            " scriptActive=" + ScriptActive + " wallet=" + WalletCoins + " packetUpgrades=" + PacketUpgrades +
            " earned=" + CoinsEarnedTotal + " bankSlots=" + BankSlots + " chooser[show=" + ChooserShow +
            " policy=" + ChooserPolicy + " purchases=" + ChooserPurchases + " cap=" + ChooserEffectiveCapacity +
            "/" + ChooserBaseCapacity + " required=" + ChooserRequired + "/" + ChooserRequiredCount +
            " availableCount=" + ChooserAvailableCount + " auto=" + AutoSeeds + " selected=" + ChooserSelected +
            " battleCards=[" + BattleCards + "] reason=" + ChooserReason + "]" +
            " actions=" + ActionCount + " rng=" + RngHash.ToString("X16") +
            " replayFlag=" + ReplayFlag + " resumePrompt=" + ResumePrompt + " treePaused=" + TreePaused;
    }

    private void Check(string name, bool ok, string detail = "")
    {
        _checks++;
        if (ok) _passed++; else _failed++;
        var line = "R70 " + (ok ? "PASS " : "FAIL ") + name + (detail.Length > 0 ? " | " + detail : "");
        GD.Print(line);
        if (!ok) GD.PrintErr(line);
    }

    private static object? GetFieldValue(object? target, string name) =>
        target?.GetType().GetField(name, F)?.GetValue(target);

    private static void SetFieldValue(object target, string name, object? value) =>
        (target.GetType().GetField(name, F) ?? throw new Exception("missing field " + name)).SetValue(target, value);

    private static object? Invoke(object? target, string name, params object?[] args) =>
        (target?.GetType().GetMethod(name, F) ?? throw new Exception("missing method " + name)).Invoke(target, args);

    private async Task Frames(int count = 1)
    {
        for (var i = 0; i < count; i++)
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    private string AbsolutePath(string path) => Path.IsPathRooted(path)
        ? Path.GetFullPath(path)
        : Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), path));

    private void WriteArtifact(string name, string content)
    {
        var path = Path.Combine(_out, name);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content, new UTF8Encoding(false));
        GD.Print("R70 ARTIFACT " + name + " bytes=" + content.Length);
    }

    public override void _Ready()
    {
        foreach (var raw in OS.GetCmdlineUserArgs())
        {
            if (raw.StartsWith("--r70-out=", StringComparison.Ordinal))
                _out = raw["--r70-out=".Length..];
            if (raw == "--r70-shots=1") _shots = true;
        }
        _out = AbsolutePath(_out.Replace('\\', '/'));
        Directory.CreateDirectory(_out);
        Directory.CreateDirectory(Path.Combine(_out, "profiles"));
        Directory.CreateDirectory(Path.Combine(_out, "snapshots"));
        _data = GameDataLoader.LoadEmbedded();
        GD.Print("R70 PROBE start out=" + _out + " display=" + DisplayServer.GetName() + " shots=" + _shots);
        _ = RunAsync();
    }

    private void Finish()
    {
        if (_finished) return;
        _finished = true;
        var summary = "R70 SUMMARY checks=" + _checks + " pass=" + _passed + " fail=" + _failed;
        GD.Print(summary);
        try { WriteArtifact("summary.txt", summary + "\n"); } catch { }
        GetTree().Paused = false;
        GetTree().Quit(_failed == 0 && _passed > 0 ? 0 : 1);
    }

    private int LevelNumber(string levelId)
    {
        var parts = levelId.Split('-');
        return (int.Parse(parts[0], CultureInfo.InvariantCulture) - 1) * 10 +
               int.Parse(parts[1], CultureInfo.InvariantCulture);
    }

    private string WriteProfile(string tag, string levelId, IReadOnlyList<string> unlocks, int purchases, int coins,
        int declines, bool finished)
    {
        var list = unlocks.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if (!list.Contains("SHOVEL", StringComparer.OrdinalIgnoreCase)) list.Add("SHOVEL");
        var payload = new Dictionary<string, object?>
        {
            ["Name"] = "R70Probe", ["Language"] = "en", ["Level"] = LevelNumber(levelId),
            ["Unlocks"] = list, ["AdventureFinished"] = finished,
            ["Purchases"] = purchases, ["Coins"] = coins, ["CoinsEarnedTotal"] = Math.Max(coins, 0),
            ["DidntPurchasePacketUpgrade"] = declines, ["UseSeq"] = 1,
        };
        var dir = Path.Combine(_out, "profiles");
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, tag + "_" + (++_profileSeq).ToString("D2", CultureInfo.InvariantCulture) + ".json");
        File.WriteAllText(path, JsonSerializer.Serialize(payload, new JsonSerializerOptions { WriteIndented = true }), new UTF8Encoding(false));
        return path;
    }

    private List<string> AllPlantIds() => _data.Plants.Select(p => p.Id).Distinct().ToList();

    private async Task<Rig> Boot(string levelId, string profilePath)
    {
        OS.SetEnvironment("PVZ_PROFILE_PATH", profilePath);
        Engine.TimeScale = 0.0;
        GetTree().Paused = false;
        var packed = GD.Load<PackedScene>("res://src/Scenes/LevelScene.tscn") ?? throw new Exception("missing LevelScene.tscn");
        var level = packed.Instantiate<LevelScene>();
        typeof(LevelScene).GetField("_levelId", F)!.SetValue(level, levelId);
        typeof(LevelScene).GetField("_seed", F)!.SetValue(level, Seed);
        AddChild(level);
        await Frames(3);
        var rt = (LevelRuntime)(GetFieldValue(level, "_runtime") ?? throw new Exception("runtime missing for " + levelId));
        return new Rig { Level = level, Rt = rt, ProfilePath = profilePath };
    }

    private async Task Dispose(Rig rig)
    {
        GetTree().Paused = false;
        rig.Level.QueueFree();
        await Frames(3);
    }

    private bool Click(Rig rig, Vector2 point) =>
        (bool)(Invoke(rig.Level, "HandleDaveIntroClick", point, MouseButton.Left) ?? false);

    private static string FileSha(string path) =>
        Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path)));

    private string ProfileKey(UserProfile p) =>
        "name=" + p.Name + " level=" + p.Level + " finished=" + p.AdventureFinished + " purchases=" + p.Purchases +
        " coins=" + p.Coins + " earned=" + p.CoinsEarnedTotal + " declines=" + p.DidntPurchasePacketUpgrade +
        " unlocks=" + p.Unlocks.Count +
        " resume=" + (p.MidlevelResume == null ? "<none>" : p.MidlevelResume.LevelId + ":" + p.MidlevelResume.Payload.Length + ":" + p.MidlevelResume.SavedAtUtc);

    private static string ProfileSummary(UserProfile p) =>
        "coins=" + p.Coins + " earned=" + p.CoinsEarnedTotal + " purchases=" + p.Purchases +
        " declines=" + p.DidntPurchasePacketUpgrade + " finished=" + p.AdventureFinished;

    private SyncState CaptureState(Rig rig)
    {
        var rt = rig.Rt;
        var d = rt.ChooserDecision;
        return new SyncState
        {
            Seed = rt.Seed, Tick = rt.Tick, TimelineTick = rt.TimelineTick, BattleTick = rt.BattleTick,
            BattleStartTick = rt.BattleStartTick, IntroEndTick = rt.IntroEndTick, Shift = rt.DaveShiftTicks,
            DaveCoins = rt.DaveCoins, DavePurchases = rt.DavePurchases, DaveDeclines = rt.DaveDeclines,
            DaveStartingCoins = rt.DaveStartingCoins, DaveStartingPurchases = rt.DaveStartingPurchases,
            WalletCoins = rt.WalletCoins, PacketUpgrades = rt.PacketUpgrades, CoinsEarnedTotal = rt.CoinsEarnedTotal,
            BankSlots = (int)(Invoke(rig.Level, "BankSlotCount") ?? -1),
            ChooserShow = d?.ShowChooser ?? false, ChooserPolicy = d?.PolicyName ?? string.Empty,
            ChooserPurchases = d?.Purchases ?? -1, ChooserEffectiveCapacity = d?.EffectiveCapacity ?? -1,
            ChooserBaseCapacity = d?.BaseCapacity ?? -1, ChooserRequired = d?.Required ?? -1,
            ChooserRequiredCount = rt.ChooserRequiredCount, ChooserAvailableCount = d?.AvailableCount ?? -1,
            ChooserReason = d?.Reason ?? string.Empty,
            AutoSeeds = string.Join(",", rt.AutoCardSeedIds),
            ChooserSelected = string.Join(",", rt.ChooserSelected),
            BattleCards = string.Join(",", rt.BattleCards.Select(c => c.SeedId)),
            ActionCount = rt.ResumeActionCount, MessageIndex = rt.DaveMessageIndex,
            OfferCost = rt.DaveOfferCost, OfferSlots = rt.DaveOfferSlots,
            Phase = rt.Phase.ToString(), DavePhase = rt.DavePhase.ToString(), VariantId = rt.DaveVariantId,
            Event = rt.DaveEvent, AdviceKey = rt.DaveAdviceKey, DaveAvailable = rt.DaveAvailable,
            ScriptActive = rt.DaveScriptActive, OfferPending = rt.DaveOfferPending, ReplayFlag = rt.IsReplayingResume,
            ResumePrompt = (bool)(GetFieldValue(rig.Level, "_resumePrompt") ?? false),
            TreePaused = GetTree().Paused, RngHash = rt.Rng.StateHash(),
        };
    }

    private static string StateDiff(SyncState a, SyncState b)
    {
        var diffs = new List<string>();
        void Cmp<T>(string name, T expected, T actual)
        {
            if (!EqualityComparer<T>.Default.Equals(expected, actual))
                diffs.Add(name + ":" + expected + "!=" + actual);
        }
        Cmp("seed", a.Seed, b.Seed);
        Cmp("tick", a.Tick, b.Tick);
        Cmp("timeline", a.TimelineTick, b.TimelineTick);
        Cmp("battleTick", a.BattleTick, b.BattleTick);
        Cmp("battleStart", a.BattleStartTick, b.BattleStartTick);
        Cmp("introEnd", a.IntroEndTick, b.IntroEndTick);
        Cmp("shift", a.Shift, b.Shift);
        Cmp("daveCoins", a.DaveCoins, b.DaveCoins);
        Cmp("davePurchases", a.DavePurchases, b.DavePurchases);
        Cmp("daveDeclines", a.DaveDeclines, b.DaveDeclines);
        Cmp("startingCoins", a.DaveStartingCoins, b.DaveStartingCoins);
        Cmp("startingPurchases", a.DaveStartingPurchases, b.DaveStartingPurchases);
        Cmp("walletCoins", a.WalletCoins, b.WalletCoins);
        Cmp("packetUpgrades", a.PacketUpgrades, b.PacketUpgrades);
        Cmp("coinsEarnedTotal", a.CoinsEarnedTotal, b.CoinsEarnedTotal);
        Cmp("bankSlots", a.BankSlots, b.BankSlots);
        Cmp("chooserShow", a.ChooserShow, b.ChooserShow);
        Cmp("chooserPolicy", a.ChooserPolicy, b.ChooserPolicy);
        Cmp("chooserPurchases", a.ChooserPurchases, b.ChooserPurchases);
        Cmp("chooserEffectiveCapacity", a.ChooserEffectiveCapacity, b.ChooserEffectiveCapacity);
        Cmp("chooserBaseCapacity", a.ChooserBaseCapacity, b.ChooserBaseCapacity);
        Cmp("chooserRequired", a.ChooserRequired, b.ChooserRequired);
        Cmp("chooserRequiredCount", a.ChooserRequiredCount, b.ChooserRequiredCount);
        Cmp("chooserAvailableCount", a.ChooserAvailableCount, b.ChooserAvailableCount);
        Cmp("chooserReason", a.ChooserReason, b.ChooserReason);
        Cmp("autoSeeds", a.AutoSeeds, b.AutoSeeds);
        Cmp("chooserSelected", a.ChooserSelected, b.ChooserSelected);
        Cmp("battleCards", a.BattleCards, b.BattleCards);
        Cmp("actions", a.ActionCount, b.ActionCount);
        Cmp("message", a.MessageIndex, b.MessageIndex);
        Cmp("offerCost", a.OfferCost, b.OfferCost);
        Cmp("offerSlots", a.OfferSlots, b.OfferSlots);
        Cmp("phase", a.Phase, b.Phase);
        Cmp("davePhase", a.DavePhase, b.DavePhase);
        Cmp("variant", a.VariantId, b.VariantId);
        Cmp("event", a.Event, b.Event);
        Cmp("advice", a.AdviceKey, b.AdviceKey);
        Cmp("available", a.DaveAvailable, b.DaveAvailable);
        Cmp("scriptActive", a.ScriptActive, b.ScriptActive);
        Cmp("offerPending", a.OfferPending, b.OfferPending);
        Cmp("rng", a.RngHash, b.RngHash);
        return string.Join(", ", diffs);
    }

    private DriveTrace DriveToOffer(Rig rig, int modalWait, string shotBefore = "")
    {
        var rt = rig.Rt;
        var trace = new DriveTrace();
        while (!rt.DaveOfferPending && trace.Guard++ < 300000)
        {
            if (rt.Phase != LevelPhase.Intro) break;
            if (rt.DaveDialogueActive)
            {
                Click(rig, new Vector2(10, 10));
                trace.DialogueClicks++;
            }
            else
            {
                rt.Step();
            }
        }
        trace.ModalMessage = rt.DaveMessageIndex;
        trace.Cost = rt.DaveOfferCost;
        trace.Slots = rt.DaveOfferSlots;
        for (var i = 0; i < modalWait; i++)
        {
            rt.Step();
            trace.ModalWaitDone++;
        }
        return trace;
    }

    private DriveTrace DriveToBattle(Rig rig, DriveTrace trace)
    {
        var rt = rig.Rt;
        while (rt.Phase != LevelPhase.Battle && trace.Guard++ < 500000)
        {
            if (rt.Phase == LevelPhase.Chooser)
            {
                trace.SawChooser = true;
                if (trace.ChooserConfirms == 0)
                {
                    trace.ChooserRequiredAtConfirm = rt.ChooserRequiredCount;
                    trace.Picks = string.Join(",", rt.ChooserPoolSeedIds.Take(Math.Max(1, rt.ChooserRequiredCount)));
                }
                var required = Math.Max(1, rt.ChooserRequiredCount);
                rt.ConfirmChooser(rt.ChooserPoolSeedIds.Take(required).ToArray());
                trace.ChooserConfirms++;
                continue;
            }
            if (rt.Phase != LevelPhase.Intro)
            {
                rt.Step();
                continue;
            }
            if (rt.DaveOfferPending)
            {
                trace.SecondOffer = true;
                break;
            }
            if (rt.DaveDialogueActive)
            {
                Click(rig, new Vector2(10, 10));
                trace.DialogueClicks++;
                continue;
            }
            if (rt.DaveShovelTutorialActive)
            {
                trace.SawShovel = true;
                break;
            }
            rt.Step();
        }
        return trace;
    }

    private async Task<Image?> Capture(string file, string note)
    {
        if (!_shots) return null;
        await Frames(2);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        var im = GetViewport().GetTexture()?.GetImage();
        if (im == null)
        {
            Check("capture " + file, false, "null viewport image");
            return null;
        }
        if (im.GetFormat() != Image.Format.Rgba8) im.Convert(Image.Format.Rgba8);
        var path = Path.Combine(_out, file);
        var err = im.SavePng(path);
        Check("window frame " + file + " 800x600", err == Error.Ok && im.GetWidth() == 800 && im.GetHeight() == 600,
            "err=" + err + " " + im.GetWidth() + "x" + im.GetHeight() + " " + note);
        return im;
    }

    private static int GreenTextPixels(Image img)
    {
        var green = 0;
        for (var y = 572; y < 595; y++)
        for (var x = 90; x < 175; x++)
        {
            var px = img.GetPixel(x, y);
            if (px.G > 0.65f && px.R < 0.85f && px.B < 0.55f && px.A > 0.5f) green++;
        }
        return green;
    }

    private async Task RunAsync()
    {
        try { await RunMainYesLifecycleAsync(); }
        catch (Exception e) { _failed++; GD.PrintErr("R70 SCENARIO EXCEPTION main_yes_lifecycle :: " + e); }
        try { await RunNoThenYesFirstAsync(); }
        catch (Exception e) { _failed++; GD.PrintErr("R70 SCENARIO EXCEPTION no_then_yes_first :: " + e); }
        try { await RunFlipToAutoAsync(); }
        catch (Exception e) { _failed++; GD.PrintErr("R70 SCENARIO EXCEPTION flip_to_auto :: " + e); }
        Finish();
    }

    // =====================================================================================
    // 1) 2-6 tier7 YES (P0/600 -> P1/525) -> production resume/recapture/chain -> normal reopen
    //    NO (D0 -> D1, nothing spent) -> normal reopen YES tier8 (P1/525 -> P2/25, 7 -> 8 slots)
    // =====================================================================================
    private async Task RunMainYesLifecycleAsync()
    {
        var all = AllPlantIds();
        var path = WriteProfile("main_yes", "2-6", all, 0, 600, 0, false);
        var rig = await Boot("2-6", path);
        var rt = rig.Rt;
        var initial = CaptureState(rig);
        Check("main: initial boot P0/600 wallet600 packet0 chooser0 cap6 required6 bank6 Dave tier7",
            initial.VariantId == "upsell-tier7" && initial.WalletCoins == 600 && initial.PacketUpgrades == 0 &&
            initial.BankSlots == 6 && initial.ChooserShow && initial.ChooserPurchases == 0 &&
            initial.ChooserEffectiveCapacity == 6 && initial.ChooserRequired == 6 && initial.ChooserRequiredCount == 6 &&
            initial.DaveCoins == 600 && initial.DavePurchases == 0 && initial.DaveStartingPurchases == 0 &&
            CoinRules.GetMoneyString(rt.WalletCoins) == "$6000",
            initial.Summary());
        Check("main: initial chooser decision is unlock-count 13 candidates/49 unlocks",
            initial.ChooserPolicy == "unlock-count" && initial.AutoSeeds.Length == 0 && initial.ChooserAvailableCount > 6,
            "policy=" + initial.ChooserPolicy + " available=" + initial.ChooserAvailableCount + " reason=" + initial.ChooserReason);

        var answers = new List<DaveUpgradeResult>();
        rt.DaveUpgradeAnswered += r => answers.Add(r);
        var hashInitial = FileSha(path);
        var trace = DriveToOffer(rig, 3);
        Check("main: real dialogue clicks reach Dave modal 1503 cost75 slots7 and wait3 frozen",
            trace.ModalMessage == 1503 && rt.DaveOfferPending && trace.Cost == 75 && trace.Slots == 7 &&
            trace.ModalWaitDone == 3 && rt.DaveMessageIndex == 1503,
            "msg=" + trace.ModalMessage + " pending=" + rt.DaveOfferPending + " cost=" + trace.Cost + " slots=" + trace.Slots +
            " wait=" + trace.ModalWaitDone + " clicks=" + trace.DialogueClicks + " timeline=" + rt.TimelineTick);
        await Capture("01_dave_modal_before_yes.png", "1503 modal before YES, wallet should be $6,000");
        var beforeYes = CaptureState(rig);
        Check("main: before YES runtime is still P0/600 and profile untouched through boot/dialogue",
            beforeYes.WalletCoins == 600 && beforeYes.PacketUpgrades == 0 && beforeYes.ChooserPurchases == 0 &&
            beforeYes.ChooserRequiredCount == 6 && beforeYes.BankSlots == 6 &&
            FileSha(path) == hashInitial && ProfileSummary(UserProfileStore.LoadOrCreate()) == "coins=600 earned=600 purchases=0 declines=0 finished=False",
            ProfileSummary(UserProfileStore.LoadOrCreate()) + " initialHashEqual=" + (FileSha(path) == hashInitial));

        var clicked = Click(rig, new Vector2(425, 527));
        var afterYes = CaptureState(rig);
        Check("main: real YES click (425,527) accepted, advances to1510 and fires exactly one DaveUpgradeAnswered",
            clicked && answers.Count == 1 && answers[0].Accepted && answers[0].OfferId == "tier7" && answers[0].Cost == 75 &&
            answers[0].CoinsAfter == 525 && answers[0].PurchasesAfter == 1 && answers[0].DeclinesAfter == 0 &&
            rt.DaveMessageIndex == 1510 && !rt.DaveOfferPending,
            "clicked=" + clicked + " answers=" + answers.Count + " msg=" + rt.DaveMessageIndex + " pending=" + rt.DaveOfferPending);
        Check("main: IMMEDIATELY after YES runtime WalletCoins=525 and coin-HUD money string=$5,250",
            rt.WalletCoins == 525 && afterYes.WalletCoins == 525 && CoinRules.GetMoneyString(rt.WalletCoins) == "$5250" &&
            rt.CoinsEarnedTotal == 600,
            "wallet=" + rt.WalletCoins + " display=" + CoinRules.GetMoneyString(rt.WalletCoins) + " earned=" + rt.CoinsEarnedTotal);
        Check("main: IMMEDIATELY after YES runtime PacketUpgrades=1 (persisted tier mirrored)",
            rt.PacketUpgrades == 1 && afterYes.PacketUpgrades == 1, "packetUpgrades=" + rt.PacketUpgrades);
        var dYes = rt.ChooserDecision;
        Check("main: IMMEDIATELY after YES same-run SeedChooserDecision Purchases=1 EffectiveCapacity=7 Required=7",
            dYes != null && dYes.ShowChooser && dYes.Purchases == 1 && dYes.EffectiveCapacity == 7 && dYes.Required == 7 &&
            rt.ChooserRequiredCount == 7 && afterYes.ChooserPurchases == 1 && afterYes.ChooserEffectiveCapacity == 7 &&
            afterYes.ChooserRequired == 7 && afterYes.ChooserRequiredCount == 7,
            dYes == null ? "decision null" : "show=" + dYes.ShowChooser + " purchases=" + dYes.Purchases + " cap=" + dYes.EffectiveCapacity +
            " base=" + dYes.BaseCapacity + " required=" + dYes.Required + " runtimeRequired=" + rt.ChooserRequiredCount + " reason=" + dYes.Reason);
        var sceneRequired = (int)(Invoke(rig.Level, "RequiredChooserCount") ?? -1);
        Check("main: IMMEDIATELY after YES scene BankSlotCount=7 and RequiredChooserCount()=7",
            afterYes.BankSlots == 7 && sceneRequired == 7,
            "BankSlotCount=" + afterYes.BankSlots + " RequiredChooserCount()=" + sceneRequired);
        Check("main: IMMEDIATELY after YES Dave local counters=525/1/0, starting=600/0, offer cost/slots=500/8",
            rt.DaveCoins == 525 && rt.DavePurchases == 1 && rt.DaveDeclines == 0 && rt.DaveStartingCoins == 600 &&
            rt.DaveStartingPurchases == 0 && rt.DaveOfferCost == 500 && rt.DaveOfferSlots == 8,
            "daveCoins=" + rt.DaveCoins + "/" + rt.DaveStartingCoins + " davePurchases=" + rt.DavePurchases + "/" + rt.DaveStartingPurchases +
            " declines=" + rt.DaveDeclines + " offer=" + rt.DaveOfferCost + "/" + rt.DaveOfferSlots);

        // The r70 sync must not consume timeline ticks or unfreeze the upsell dialogue.
        var frozenTimeline = rt.TimelineTick;
        var frozenTick = rt.Tick;
        for (var i = 0; i < 3; i++) rt.Step();
        Check("main: YES leaves dialogue frozen (three Step calls advance Tick but not TimelineTick/1510)",
            rt.TimelineTick == frozenTimeline && rt.Tick == frozenTick + 3 && rt.DaveMessageIndex == 1510 &&
            rt.DaveDialogueActive && !rt.DaveOfferPending,
            "timeline=" + frozenTimeline + "->" + rt.TimelineTick + " tick=" + frozenTick + "->" + rt.Tick + " msg=" + rt.DaveMessageIndex);
        await Capture("02_after_yes_1510.png", "1510 after real YES: wallet should now be $5,250 in runtime");

        var diskYes = UserProfileStore.LoadOrCreate();
        var hashAfterYes = FileSha(path);
        var mtimeAfterYes = File.GetLastWriteTimeUtc(path);
        Check("main: YES persisted once to real profile: coins525 earned600 purchases1 declines0; file changed",
            ProfileSummary(diskYes) == "coins=525 earned=600 purchases=1 declines=0 finished=False" && hashAfterYes != hashInitial,
            ProfileSummary(diskYes) + " hashChanged=" + (hashAfterYes != hashInitial));
        var secondAnswer = rt.AnswerDaveUpgrade(true);
        Check("main: repeated AnswerDaveUpgrade(true) without pending offer returns false: no second event/charge/save",
            !secondAnswer && answers.Count == 1 && FileSha(path) == hashAfterYes &&
            File.GetLastWriteTimeUtc(path) == mtimeAfterYes && ProfileSummary(UserProfileStore.LoadOrCreate()) == "coins=525 earned=600 purchases=1 declines=0 finished=False",
            "second=" + secondAnswer + " answers=" + answers.Count + " hashEqual=" + (FileSha(path) == hashAfterYes) +
            " mtimeEqual=" + (File.GetLastWriteTimeUtc(path) == mtimeAfterYes));

        var battleTrace = DriveToBattle(rig, trace);
        Check("main: after YES dialogue reaches Battle through chooser with required7, seven picks and 7 battle cards",
            !battleTrace.SecondOffer && battleTrace.ChooserConfirms == 1 && battleTrace.ChooserRequiredAtConfirm == 7 &&
            battleTrace.Picks.Split(',').Length == 7 && rt.BattleCards.Count == 7 &&
            string.Join(",", rt.BattleCards.Select(c => c.SeedId)) == battleTrace.Picks,
            "chooser=" + battleTrace.SawChooser + " confirms=" + battleTrace.ChooserConfirms + " req=" + battleTrace.ChooserRequiredAtConfirm +
            " picks=" + battleTrace.Picks + " cards=[" + string.Join(",", rt.BattleCards.Select(c => c.SeedId)) + "]");
        Check("main: simply reaching Battle/chooser after YES did not answer again or save again",
            answers.Count == 1 && FileSha(path) == hashAfterYes && File.GetLastWriteTimeUtc(path) == mtimeAfterYes,
            "answers=" + answers.Count + " hashEqual=" + (FileSha(path) == hashAfterYes) + " mtimeEqual=" + (File.GetLastWriteTimeUtc(path) == mtimeAfterYes));
        for (var i = 0; i < 2; i++) rt.Step(); // r141 F-08: transition tick is BattleTick1; 2 more steps => BattleTick3
        var live = CaptureState(rig);
        Check("main: live battle state @BattleTick3 has wallet525 earned600 packet1 chooser(1,7,7) bank7 Dave(525/1/0)",
            live.Phase == "Battle" && live.BattleTick == 3 && live.TimelineTick == 11880 && live.BattleStartTick == 11880 &&
            live.WalletCoins == 525 && live.CoinsEarnedTotal == 600 && live.PacketUpgrades == 1 &&
            live.BankSlots == 7 && live.ChooserShow && live.ChooserPurchases == 1 && live.ChooserEffectiveCapacity == 7 &&
            live.ChooserRequired == 7 && live.ChooserRequiredCount == 7 && live.BattleCards.Split(',').Length == 7 &&
            live.DaveCoins == 525 && live.DavePurchases == 1 && live.DaveDeclines == 0 && live.VariantId == "upsell-tier7",
            live.Summary());

        // Window frame: the real coin bank HUD reads runtime.WalletCoins. Make it visible using
        // the game's own fade-counter input, capture, then restore the exact field (no state leak).
        if (_shots && DisplayServer.GetName() != "headless")
        {
            var fadeBefore = (int)(GetFieldValue(rt, "_coinBankFadeTicks") ?? 0);
            var rngBeforeShot = rt.Rng.StateHash();
            SetFieldValue(rt, "_coinBankFadeTicks", CoinRules.CoinBankFadeTicks);
            rig.Level.QueueRedraw();
            var img = await Capture("03_coin_hud_after_yes_525.png", "live Battle HUD after YES: coin bank must render $5,250");
            SetFieldValue(rt, "_coinBankFadeTicks", fadeBefore);
            if (img != null)
            {
                var green = GreenTextPixels(img);
                Check("main: real window coin-bank HUD frame rendered green balance digits after YES", green > 30,
                    "greenPixels=" + green + " wallet=" + rt.WalletCoins + " display=" + CoinRules.GetMoneyString(rt.WalletCoins) +
                    " fadeRestored=" + fadeBefore + " rngUnchanged=" + (rt.Rng.StateHash() == rngBeforeShot));
            }
            Check("main: HUD screenshot probe restored fade field and did not touch shared RNG", rt.Rng.StateHash() == rngBeforeShot,
                "rng=" + rt.Rng.StateHash().ToString("X16"));
            live = CaptureState(rig);
        }

        await VerifyResumeAsync(rig, "2-6", live, path, "main_yes", 600, 0);

        // ---- normal restart (no snapshot) from the profile saved by YES: tier1 owned ----
        ClearResumeAndSave(path);
        var rigReopen = await Boot("2-6", path);
        var rtReopen = rigReopen.Rt;
        var reopened = CaptureState(rigReopen);
        Check("reopen-after-YES: normal boot selects upsell-tier8 and loads wallet525 earned600 packet1",
            reopened.VariantId == "upsell-tier8" && reopened.WalletCoins == 525 && reopened.CoinsEarnedTotal == 600 &&
            reopened.PacketUpgrades == 1 && reopened.DaveCoins == 525 && reopened.DavePurchases == 1 &&
            reopened.DaveStartingCoins == 525 && reopened.DaveStartingPurchases == 1 && reopened.Shift == 2500,
            reopened.Summary());
        Check("reopen-after-YES: chooser decision purchases1 cap7 required7 requiredCount7 (fresh profile read)",
            reopened.ChooserShow && reopened.ChooserPurchases == 1 && reopened.ChooserEffectiveCapacity == 7 &&
            reopened.ChooserRequired == 7 && reopened.ChooserRequiredCount == 7, reopened.Summary());
        Check("reopen-after-YES: BankSlotCount immediately 7 from owned tier (no in-run purchase yet), money string $5,250",
            reopened.BankSlots == 7 && CoinRules.GetMoneyString(rtReopen.WalletCoins) == "$5250",
            "BankSlotCount=" + reopened.BankSlots + " display=" + CoinRules.GetMoneyString(rtReopen.WalletCoins));

        // ---- subsequent NO on tier8: nothing spent, local counters/decline saved once ----
        var noAnswers = new List<DaveUpgradeResult>();
        rtReopen.DaveUpgradeAnswered += r => noAnswers.Add(r);
        var hashBeforeNo = FileSha(path);
        var noTrace = DriveToOffer(rigReopen, 2);
        Check("reopen-after-YES: tier8 modal is 1553 cost500 slots8 (offer inputs use owned tier)",
            noTrace.ModalMessage == 1553 && rtReopen.DaveOfferPending && noTrace.Cost == 500 && noTrace.Slots == 8,
            "msg=" + noTrace.ModalMessage + " cost=" + noTrace.Cost + " slots=" + noTrace.Slots);
        var noClicked = Click(rigReopen, new Vector2(522, 527));
        var afterNo = CaptureState(rigReopen);
        Check("later-NO: real NO click advances 1570, exactly one answer event, declines1, no wallet/purchase change",
            noClicked && noAnswers.Count == 1 && !noAnswers[0].Accepted && noAnswers[0].DeclinesAfter == 1 &&
            rtReopen.DaveMessageIndex == 1570 && rtReopen.DaveCoins == 525 && rtReopen.DavePurchases == 1 &&
            rtReopen.DaveDeclines == 1 && rtReopen.WalletCoins == 525 && rtReopen.PacketUpgrades == 1 &&
            afterNo.WalletCoins == 525 && afterNo.PacketUpgrades == 1,
            "msg=" + rtReopen.DaveMessageIndex + " dave=" + rtReopen.DaveCoins + "/" + rtReopen.DavePurchases + "/" + rtReopen.DaveDeclines +
            " wallet=" + rtReopen.WalletCoins + " packet=" + rtReopen.PacketUpgrades);
        Check("later-NO: chooser stays purchases1 cap7 required7, bank stays7",
            afterNo.ChooserShow && afterNo.ChooserPurchases == 1 && afterNo.ChooserEffectiveCapacity == 7 &&
            afterNo.ChooserRequired == 7 && afterNo.ChooserRequiredCount == 7 && afterNo.BankSlots == 7,
            "chooser=" + afterNo.ChooserPurchases + "/" + afterNo.ChooserEffectiveCapacity + "/" + afterNo.ChooserRequired +
            " bank=" + afterNo.BankSlots);
        var diskNo = UserProfileStore.LoadOrCreate();
        var hashAfterNo = FileSha(path);
        var mtimeAfterNo = File.GetLastWriteTimeUtc(path);
        Check("later-NO: persisted once coins525 earned600 purchases1 declines1; no repeated save on second answer",
            ProfileSummary(diskNo) == "coins=525 earned=600 purchases=1 declines=1 finished=False" && hashAfterNo != hashBeforeNo &&
            !rtReopen.AnswerDaveUpgrade(false) && noAnswers.Count == 1 && FileSha(path) == hashAfterNo &&
            File.GetLastWriteTimeUtc(path) == mtimeAfterNo, ProfileSummary(diskNo));
        var noBattle = DriveToBattle(rigReopen, noTrace);
        Check("later-NO: still 7 chooser picks/cards, single event, profile bytes+mtime unchanged after reaching Battle",
            !noBattle.SecondOffer && noBattle.ChooserConfirms == 1 && noBattle.ChooserRequiredAtConfirm == 7 &&
            rtReopen.BattleCards.Count == 7 && noAnswers.Count == 1 && FileSha(path) == hashAfterNo &&
            File.GetLastWriteTimeUtc(path) == mtimeAfterNo,
            "confirms=" + noBattle.ChooserConfirms + " req=" + noBattle.ChooserRequiredAtConfirm + " cards=" + rtReopen.BattleCards.Count);
        for (var i = 0; i < 2; i++) rtReopen.Step(); // r141 F-08: transition tick is BattleTick1; 2 more steps => BattleTick3
        var liveNo = CaptureState(rigReopen);
        Check("later-NO live battle: wallet525 earned600 packet1 chooser(1,7,7) bank7 Dave(525/1/1)",
            liveNo.Phase == "Battle" && liveNo.BattleTick == 3 && liveNo.WalletCoins == 525 && liveNo.PacketUpgrades == 1 &&
            liveNo.CoinsEarnedTotal == 600 && liveNo.BankSlots == 7 && liveNo.ChooserPurchases == 1 &&
            liveNo.ChooserEffectiveCapacity == 7 && liveNo.ChooserRequiredCount == 7 &&
            liveNo.DaveCoins == 525 && liveNo.DavePurchases == 1 && liveNo.DaveDeclines == 1 && liveNo.BattleCards.Split(',').Length == 7,
            liveNo.Summary());
        await VerifyResumeAsync(rigReopen, "2-6", liveNo, path, "main_yes_then_no", 525, 1);

        // ---- reopen again (P1, D1, still eligible for tier8) and answer YES: tier2/8 slots ----
        ClearResumeAndSave(path);
        var rigTier2 = await Boot("2-6", path);
        var rtTier2 = rigTier2.Rt;
        var reopened2 = CaptureState(rigTier2);
        Check("reopen-after-NO: tier8 still offered; load wallet525 packet1 chooser(1,7,7) bank7 Dave525/1/1",
            reopened2.VariantId == "upsell-tier8" && reopened2.WalletCoins == 525 && reopened2.PacketUpgrades == 1 &&
            reopened2.ChooserPurchases == 1 && reopened2.ChooserEffectiveCapacity == 7 && reopened2.ChooserRequired == 7 &&
            reopened2.ChooserRequiredCount == 7 && reopened2.BankSlots == 7 &&
            reopened2.DaveCoins == 525 && reopened2.DavePurchases == 1 && reopened2.DaveDeclines == 1,
            reopened2.Summary());
        var yes2Answers = new List<DaveUpgradeResult>();
        rtTier2.DaveUpgradeAnswered += r => yes2Answers.Add(r);
        var yes2Trace = DriveToOffer(rigTier2, 0);
        var hashBeforeYes2 = FileSha(path);
        var yes2Clicked = Click(rigTier2, new Vector2(425, 527));
        var afterYes2 = CaptureState(rigTier2);
        Check("later-YES tier8: real YES spends500 -> IMMEDIATELY wallet25/display $250 earned600 packet2, Dave25/2/1",
            yes2Clicked && yes2Answers.Count == 1 && yes2Answers[0].Accepted && yes2Answers[0].Cost == 500 &&
            rtTier2.DaveMessageIndex == 1560 && rtTier2.WalletCoins == 25 && CoinRules.GetMoneyString(rtTier2.WalletCoins) == "$250" &&
            rtTier2.CoinsEarnedTotal == 600 && rtTier2.PacketUpgrades == 2 &&
            rtTier2.DaveCoins == 25 && rtTier2.DavePurchases == 2 && rtTier2.DaveDeclines == 1,
            "msg=" + rtTier2.DaveMessageIndex + " wallet=" + rtTier2.WalletCoins + " display=" + CoinRules.GetMoneyString(rtTier2.WalletCoins) +
            " packet=" + rtTier2.PacketUpgrades + " dave=" + rtTier2.DaveCoins + "/" + rtTier2.DavePurchases + "/" + rtTier2.DaveDeclines);
        var d2 = rtTier2.ChooserDecision;
        Check("later-YES tier8: IMMEDIATELY chooser Purchases2 EffectiveCapacity8 Required8, scene RequiredChooserCount()=8, BankSlotCount=8",
            d2 != null && d2.ShowChooser && d2.Purchases == 2 && d2.EffectiveCapacity == 8 && d2.Required == 8 &&
            rtTier2.ChooserRequiredCount == 8 && afterYes2.BankSlots == 8 &&
            (int)(Invoke(rigTier2.Level, "RequiredChooserCount") ?? -1) == 8,
            d2 == null ? "decision null" : "show=" + d2.ShowChooser + " purchases=" + d2.Purchases + " cap=" + d2.EffectiveCapacity +
            " required=" + d2.Required + " runtimeRequired=" + rtTier2.ChooserRequiredCount + " bank=" + afterYes2.BankSlots +
            " sceneRequired=" + Invoke(rigTier2.Level, "RequiredChooserCount"));
        var diskYes2 = UserProfileStore.LoadOrCreate();
        var hashAfterYes2 = FileSha(path);
        var mtimeAfterYes2 = File.GetLastWriteTimeUtc(path);
        Check("later-YES tier8: persisted exactly once coins25 earned600 purchases2 declines1; file changed from pre-YES",
            ProfileSummary(diskYes2) == "coins=25 earned=600 purchases=2 declines=1 finished=False" && hashAfterYes2 != hashBeforeYes2,
            ProfileSummary(diskYes2));
        var battle2 = DriveToBattle(rigTier2, yes2Trace);
        Check("later-YES tier8: chooser requires/confirms8 picks -> 8 carried cards; one event and no extra save",
            !battle2.SecondOffer && battle2.ChooserConfirms == 1 && battle2.ChooserRequiredAtConfirm == 8 &&
            battle2.Picks.Split(',').Length == 8 && rtTier2.BattleCards.Count == 8 && yes2Answers.Count == 1 &&
            FileSha(path) == hashAfterYes2 && File.GetLastWriteTimeUtc(path) == mtimeAfterYes2,
            "confirms=" + battle2.ChooserConfirms + " req=" + battle2.ChooserRequiredAtConfirm + " cards=" + rtTier2.BattleCards.Count);
        for (var i = 0; i < 2; i++) rtTier2.Step(); // r141 F-08: transition tick is BattleTick1; 2 more steps => BattleTick3
        var liveYes2 = CaptureState(rigTier2);
        Check("later-YES tier8 live battle: wallet25 earned600 packet2 chooser(2,8,8) bank8 Dave(25/2/1)",
            liveYes2.Phase == "Battle" && liveYes2.BattleTick == 3 && liveYes2.WalletCoins == 25 && liveYes2.PacketUpgrades == 2 &&
            liveYes2.CoinsEarnedTotal == 600 && liveYes2.BankSlots == 8 && liveYes2.ChooserShow &&
            liveYes2.ChooserPurchases == 2 && liveYes2.ChooserEffectiveCapacity == 8 && liveYes2.ChooserRequired == 8 &&
            liveYes2.ChooserRequiredCount == 8 && liveYes2.BattleCards.Split(',').Length == 8 &&
            liveYes2.DaveCoins == 25 && liveYes2.DavePurchases == 2 && liveYes2.DaveDeclines == 1,
            liveYes2.Summary());
        await VerifyResumeAsync(rigTier2, "2-6", liveYes2, path, "main_yes_no_yes_tier2", 525, 1);

        // ---- reopen after tier2 YES with coins25: no longer eligible for any script; owned tier must persist ----
        ClearResumeAndSave(path);
        var rigFinal = await Boot("2-6", path);
        var rtFinal = rigFinal.Rt;
        try
        {
            var fin = CaptureState(rigFinal);
            Check("reopen-final P2/25: no Dave script selected (P2 not eligible) but wallet25 packet2 chooser(2,8,8) bank8 own tier retained",
                fin.VariantId.Length == 0 && fin.Shift == 0 && fin.IntroEndTick == 6000 &&
                fin.WalletCoins == 25 && fin.PacketUpgrades == 2 && fin.CoinsEarnedTotal == 600 &&
                fin.DaveCoins == 25 && fin.DavePurchases == 2 && fin.DaveDeclines == 1 &&
                fin.DaveStartingPurchases == 2 && fin.ChooserShow && fin.ChooserPurchases == 2 &&
                fin.ChooserEffectiveCapacity == 8 && fin.ChooserRequired == 8 && fin.ChooserRequiredCount == 8 &&
                fin.BankSlots == 8 && CoinRules.GetMoneyString(rtFinal.WalletCoins) == "$250",
                fin.Summary());
        }
        finally { await Dispose(rigFinal); }
    }

    // =====================================================================================
    // 2) First answer is NO on a P0/600 profile: nothing bought, then reopen s YES does buy tier1.
    // =====================================================================================
    private async Task RunNoThenYesFirstAsync()
    {
        var all = AllPlantIds();
        var path = WriteProfile("no_then_yes", "2-6", all, 0, 600, 0, false);
        var rig = await Boot("2-6", path);
        var rt = rig.Rt;
        var answers = new List<DaveUpgradeResult>();
        rt.DaveUpgradeAnswered += r => answers.Add(r);
        var hashInitial = FileSha(path);
        var traceNo = DriveToOffer(rig, 0);
        var hashBeforeNo = FileSha(path);
        Check("first-NO: P0/600 tier7 modal1503 cost75 slots7, profile unchanged before answer",
            traceNo.ModalMessage == 1503 && rt.DaveOfferPending && traceNo.Cost == 75 && traceNo.Slots == 7 && hashBeforeNo == hashInitial,
            "msg=" + traceNo.ModalMessage + " cost=" + traceNo.Cost + " pending=" + rt.DaveOfferPending);
        var clickedNo = Click(rig, new Vector2(522, 527));
        var afterNo = CaptureState(rig);
        Check("first-NO: real NO click ->1520 declines1, wallet stays600 packet0, chooser(0,6,6) bank6 unchanged",
            clickedNo && answers.Count == 1 && !answers[0].Accepted && rt.DaveMessageIndex == 1520 &&
            rt.DaveCoins == 600 && rt.DavePurchases == 0 && rt.DaveDeclines == 1 &&
            afterNo.WalletCoins == 600 && afterNo.PacketUpgrades == 0 && CoinRules.GetMoneyString(rt.WalletCoins) == "$6000" &&
            afterNo.ChooserShow && afterNo.ChooserPurchases == 0 && afterNo.ChooserEffectiveCapacity == 6 &&
            afterNo.ChooserRequired == 6 && afterNo.ChooserRequiredCount == 6 && afterNo.BankSlots == 6,
            "msg=" + rt.DaveMessageIndex + " wallet=" + afterNo.WalletCoins + " packet=" + afterNo.PacketUpgrades +
            " chooser=" + afterNo.ChooserPurchases + "/" + afterNo.ChooserEffectiveCapacity + "/" + afterNo.ChooserRequired +
            " bank=" + afterNo.BankSlots + " dave=" + rt.DaveCoins + "/" + rt.DavePurchases + "/" + rt.DaveDeclines);
        var hashAfterNo = FileSha(path);
        var mtimeAfterNo = File.GetLastWriteTimeUtc(path);
        Check("first-NO: persisted once coins600 earned600 purchases0 declines1; repeats do not save again",
            ProfileSummary(UserProfileStore.LoadOrCreate()) == "coins=600 earned=600 purchases=0 declines=1 finished=False" &&
            hashAfterNo != hashBeforeNo && !rt.AnswerDaveUpgrade(false) && answers.Count == 1 &&
            FileSha(path) == hashAfterNo && File.GetLastWriteTimeUtc(path) == mtimeAfterNo,
            ProfileSummary(UserProfileStore.LoadOrCreate()));
        var battleNo = DriveToBattle(rig, traceNo);
        Check("first-NO: remainder of dialogue reaches chooser required6 -> six cards; one event and no extra save",
            !battleNo.SecondOffer && battleNo.ChooserConfirms == 1 && battleNo.ChooserRequiredAtConfirm == 6 &&
            rt.BattleCards.Count == 6 && answers.Count == 1 && FileSha(path) == hashAfterNo &&
            File.GetLastWriteTimeUtc(path) == mtimeAfterNo,
            "confirms=" + battleNo.ChooserConfirms + " req=" + battleNo.ChooserRequiredAtConfirm + " cards=" + rt.BattleCards.Count);
        await Dispose(rig);

        // Reopen with the single saved decline (P0, D1, 600): tier7 still offered; YES buys 7th slot in-run.
        var rig2 = await Boot("2-6", path);
        var rt2 = rig2.Rt;
        try
        {
            var reopened = CaptureState(rig2);
            Check("first-NO reopen: wallet600 packet0 chooser(0,6,6) bank6; tier7 still eligible after one decline",
                reopened.VariantId == "upsell-tier7" && reopened.WalletCoins == 600 && reopened.PacketUpgrades == 0 &&
                reopened.ChooserPurchases == 0 && reopened.ChooserEffectiveCapacity == 6 && reopened.ChooserRequired == 6 &&
                reopened.BankSlots == 6 && reopened.DaveCoins == 600 && reopened.DavePurchases == 0 &&
                reopened.DaveDeclines == 1 && reopened.DaveStartingPurchases == 0,
                reopened.Summary());
            var answers2 = new List<DaveUpgradeResult>();
            rt2.DaveUpgradeAnswered += r => answers2.Add(r);
            var traceYes = DriveToOffer(rig2, 0);
            var hashBeforeYes = FileSha(path);
            var clickedYes = Click(rig2, new Vector2(425, 527));
            var afterYes = CaptureState(rig2);
            Check("first-NO then reopen YES: real YES spends75 -> wallet525 display $5,250 packet1 chooser(1,7,7) bank7 Dave525/1/1",
                traceYes.ModalMessage == 1503 && clickedYes && answers2.Count == 1 && answers2[0].Accepted &&
                rt2.DaveMessageIndex == 1510 && rt2.WalletCoins == 525 && CoinRules.GetMoneyString(rt2.WalletCoins) == "$5250" &&
                rt2.CoinsEarnedTotal == 600 && rt2.PacketUpgrades == 1 && rt2.DaveCoins == 525 &&
                rt2.DavePurchases == 1 && rt2.DaveDeclines == 1 &&
                afterYes.ChooserShow && afterYes.ChooserPurchases == 1 && afterYes.ChooserEffectiveCapacity == 7 &&
                afterYes.ChooserRequired == 7 && afterYes.ChooserRequiredCount == 7 && afterYes.BankSlots == 7,
                afterYes.Summary() + " answers=" + answers2.Count);
            var hashAfterYes = FileSha(path);
            var mtimeAfterYes = File.GetLastWriteTimeUtc(path);
            Check("first-NO then reopen YES: persisted once coins525 earned600 purchases1 declines1",
                ProfileSummary(UserProfileStore.LoadOrCreate()) == "coins=525 earned=600 purchases=1 declines=1 finished=False" &&
                hashAfterYes != hashBeforeYes && !rt2.AnswerDaveUpgrade(true) && answers2.Count == 1 &&
                FileSha(path) == hashAfterYes && File.GetLastWriteTimeUtc(path) == mtimeAfterYes,
                ProfileSummary(UserProfileStore.LoadOrCreate()));
            var battleYes = DriveToBattle(rig2, traceYes);
            Check("first-NO then reopen YES: chooser requires/confirms7 -> seven cards; one event and no extra save",
                !battleYes.SecondOffer && battleYes.ChooserConfirms == 1 && battleYes.ChooserRequiredAtConfirm == 7 &&
                battleYes.Picks.Split(',').Length == 7 && rt2.BattleCards.Count == 7 && answers2.Count == 1 &&
                FileSha(path) == hashAfterYes && File.GetLastWriteTimeUtc(path) == mtimeAfterYes,
                "confirms=" + battleYes.ChooserConfirms + " req=" + battleYes.ChooserRequiredAtConfirm + " cards=" + rt2.BattleCards.Count);
        }
        finally { await Dispose(rig2); }
    }

    // =====================================================================================
    // 3) Exactly seven candidate seeds: P0 cap6 => chooser required6. YES buys tier1 => cap7
    //    => the refreshed same-run decision must switch to ShowChooser=false with all 7 auto
    //    cards (original gate available<=capacity), skip the chooser and still reach Battle.
    // =====================================================================================
    private async Task RunFlipToAutoAsync()
    {
        var seven = new[] { "PEASHOOTER", "SUNFLOWER", "CHERRY_BOMB", "WALL_NUT", "POTATO_MINE", "SNOW_PEA", "CHOMPER" };
        var path = WriteProfile("flip7_yes", "2-6", seven, 0, 600, 0, false);
        var rig = await Boot("2-6", path);
        var rt = rig.Rt;
        var initial = CaptureState(rig);
        Check("flip7: initial P0/600 available7>cap6 -> chooser show=true purchases0 cap6 required6 bank6",
            initial.ChooserShow && initial.ChooserAvailableCount == 7 && initial.ChooserPurchases == 0 &&
            initial.ChooserEffectiveCapacity == 6 && initial.ChooserRequired == 6 && initial.ChooserRequiredCount == 6 &&
            initial.BankSlots == 6 && initial.AutoSeeds.Length == 0 &&
            initial.WalletCoins == 600 && initial.PacketUpgrades == 0,
            initial.Summary());
        var answers = new List<DaveUpgradeResult>();
        rt.DaveUpgradeAnswered += r => answers.Add(r);
        var trace = DriveToOffer(rig, 0);
        Check("flip7: real dialogue reaches tier7 modal1503 cost75 slots7",
            trace.ModalMessage == 1503 && rt.DaveOfferPending && trace.Cost == 75 && trace.Slots == 7,
            "msg=" + trace.ModalMessage + " cost=" + trace.Cost + " slots=" + trace.Slots);
        var hashInitial = FileSha(path);
        var clicked = Click(rig, new Vector2(425, 527));
        var afterYes = CaptureState(rig);
        var d = rt.ChooserDecision;
        var autoSeeds = rt.AutoCardSeedIds.ToArray();
        Check("flip7: YES buys tier1 -> IMMEDIATELY wallet525 packet1 Dave525/1; decision show=false purchases1 cap7 required0 auto7",
            clicked && answers.Count == 1 && answers[0].Accepted && rt.WalletCoins == 525 && rt.PacketUpgrades == 1 &&
            rt.DaveCoins == 525 && rt.DavePurchases == 1 && rt.DaveMessageIndex == 1510 &&
            d != null && !d.ShowChooser && d.Purchases == 1 && d.EffectiveCapacity == 7 && d.BaseCapacity == 10 &&
            d.Required == 0 && rt.ChooserRequiredCount == 0 && autoSeeds.Length == 7 && autoSeeds.OrderBy(x => x).SequenceEqual(seven.OrderBy(x => x)) &&
            afterYes.BankSlots == 7,
            d == null ? "decision null" : "show=" + d.ShowChooser + " purchases=" + d.Purchases + " cap=" + d.EffectiveCapacity +
            " required=" + d.Required + " runtimeRequired=" + rt.ChooserRequiredCount + " auto=[" + string.Join(",", autoSeeds) +
            "] bank=" + afterYes.BankSlots + " reason=" + d.Reason);
        Check("flip7: YES persisted once coins525 earned600 purchases1 declines0; no duplicate on repeat",
            ProfileSummary(UserProfileStore.LoadOrCreate()) == "coins=525 earned=600 purchases=1 declines=0 finished=False" &&
            FileSha(path) != hashInitial && !rt.AnswerDaveUpgrade(true) && answers.Count == 1 && rt.WalletCoins == 525,
            ProfileSummary(UserProfileStore.LoadOrCreate()));
        var hashAfterYes = FileSha(path);
        var mtimeAfterYes = File.GetLastWriteTimeUtc(path);
        var frozenTimeline = rt.TimelineTick;
        for (var i = 0; i < 2; i++) rt.Step();
        Check("flip7: flip to auto decision keeps the post-YES dialogue frozen at1510",
            rt.TimelineTick == frozenTimeline && rt.DaveMessageIndex == 1510 && rt.DaveDialogueActive,
            "timeline=" + frozenTimeline + "->" + rt.TimelineTick + " msg=" + rt.DaveMessageIndex);
        var battle = DriveToBattle(rig, trace);
        Check("flip7: refreshed gate skips chooser entirely and auto-carries all7 seeds into 7 battle cards",
            !battle.SecondOffer && !battle.SawChooser && battle.ChooserConfirms == 0 &&
            rt.BattleCards.Count == 7 && rt.BattleCards.Select(c => c.SeedId).OrderBy(x => x).SequenceEqual(seven.OrderBy(x => x)) &&
            answers.Count == 1 && FileSha(path) == hashAfterYes && File.GetLastWriteTimeUtc(path) == mtimeAfterYes,
            "sawChooser=" + battle.SawChooser + " confirms=" + battle.ChooserConfirms + " cards=[" +
            string.Join(",", rt.BattleCards.Select(c => c.SeedId)) + "]");
        for (var i = 0; i < 2; i++) rt.Step(); // r141 F-08: transition tick is BattleTick1; 2 more steps => BattleTick3
        var live = CaptureState(rig);
        Check("flip7 live battle: wallet525 earned600 packet1 chooser show=false purchases1 cap7 required0 bank7 cards7",
            live.Phase == "Battle" && live.BattleTick == 3 && live.WalletCoins == 525 && live.PacketUpgrades == 1 &&
            live.CoinsEarnedTotal == 600 && live.BankSlots == 7 && live.ChooserShow == false &&
            live.ChooserPurchases == 1 && live.ChooserEffectiveCapacity == 7 && live.ChooserRequired == 0 &&
            live.ChooserRequiredCount == 0 && live.ActionCount == 0 &&
            live.DaveCoins == 525 && live.DavePurchases == 1 && live.DaveDeclines == 0 &&
            live.BattleCards.Split(',').Length == 7 && live.AutoSeeds.Split(',').Length == 7,
            live.Summary());
        await VerifyResumeAsync(rig, "2-6", live, path, "flip7_yes_auto", 600, 0);
    }

    private void ClearResumeAndSave(string path)
    {
        var p = UserProfileStore.LoadOrCreate();
        UserProfileStore.ClearMidlevelResume(p);
        UserProfileStore.Save(p);
        var back = UserProfileStore.LoadOrCreate();
        if (UserProfileStore.LoadMidlevelResume(back) != null)
            throw new Exception("resume slot was not cleared for " + path);
    }

    private async Task VerifyResumeAsync(Rig liveRig, string levelId, SyncState live, string path, string artifact,
        int expectedInitialCoins, int expectedInitialPurchases)
    {
        var rt = liveRig.Rt;
        var captured = rt.TryCaptureMidlevelSnapshot(out var snap, out var capErr);
        Check(artifact + ": TryCaptureMidlevelSnapshot succeeds in Battle and carries wallet/packet/chooser-consistent Dave binding",
            captured && snap != null && snap.Version == 1 && snap.WalletCoinsAtCapture == live.WalletCoins &&
            snap.WalletCoinsAtCapture == rt.WalletCoins && snap.Dave != null &&
            snap.Dave.InitialCoins == expectedInitialCoins && snap.Dave.InitialPurchases == expectedInitialPurchases &&
            snap.Dave.CapturedCoins == live.DaveCoins &&
            snap.Dave.CapturedPurchases == live.DavePurchases && snap.Dave.CapturedDeclines == live.DaveDeclines,
            "captured=" + captured + " err=" + capErr + " snapWallet=" + snap?.WalletCoinsAtCapture + " liveWallet=" + live.WalletCoins +
            " initial=" + snap?.Dave?.InitialCoins + "/" + snap?.Dave?.InitialPurchases + " expectedInitial=" + expectedInitialCoins + "/" + expectedInitialPurchases +
            " dave=" + snap?.Dave?.CapturedCoins + "/" + snap?.Dave?.CapturedPurchases + "/" + snap?.Dave?.CapturedDeclines);
        if (!captured || snap == null)
        {
            await Dispose(liveRig);
            return;
        }
        var json = LevelRuntime.SerializeMidlevelSnapshot(snap);
        WriteArtifact("snapshots/" + artifact + ".json", json);
        var parsed = LevelRuntime.TryParseMidlevelSnapshot(json, out var reparsed, out var parseErr);
        Check(artifact + ": snapshot JSON round-trips", parsed && parseErr.Length == 0 && reparsed != null &&
            reparsed.WalletCoinsAtCapture == live.WalletCoins && reparsed.Dave != null, "parsed=" + parsed + " err=" + parseErr);

        var p = UserProfileStore.LoadOrCreate();
        UserProfileStore.SaveMidlevelResume(p, levelId, json);
        var keyBefore = ProfileKey(UserProfileStore.LoadOrCreate());
        var hashBefore = FileSha(path);
        var mtimeBefore = File.GetLastWriteTimeUtc(path);
        await Dispose(liveRig);

        var rig2 = await Boot(levelId, path);
        var rt2 = rig2.Rt;
        try
        {
            var state2 = CaptureState(rig2);
            var diff = StateDiff(live, state2);
            Check(artifact + ": fresh LevelScene production resume succeeds from real resume slot",
                state2.ResumePrompt && !state2.ReplayFlag && state2.TreePaused && GetFieldValue(rig2.Level, "_pendingResume") == null,
                "resumePrompt=" + state2.ResumePrompt + " replayFlag=" + state2.ReplayFlag + " treePaused=" + state2.TreePaused +
                " pending=" + (GetFieldValue(rig2.Level, "_pendingResume") != null));
            Check(artifact + ": fresh replay equals live on wallet/packet/chooser/bank/cards/Dave/timing/RNG",
                diff.Length == 0, diff.Length == 0 ? "equal: " + state2.Summary() : "DIFF=" + diff + " LIVE={" + live.Summary() + "} REPLAY={" + state2.Summary() + "}");
            Check(artifact + ": replay does not repeat YES charge/NO decline or save (bytes+mtime+payload identical)",
                keyBefore == ProfileKey(UserProfileStore.LoadOrCreate()) && hashBefore == FileSha(path) &&
                mtimeBefore == File.GetLastWriteTimeUtc(path) &&
                string.Equals(UserProfileStore.LoadMidlevelResume(UserProfileStore.LoadOrCreate())?.Payload, json, StringComparison.Ordinal),
                "keyEqual=" + (keyBefore == ProfileKey(UserProfileStore.LoadOrCreate())) + " hashEqual=" + (hashBefore == FileSha(path)) +
                " mtimeEqual=" + (mtimeBefore == File.GetLastWriteTimeUtc(path)) +
                " before=" + keyBefore + " after=" + ProfileKey(UserProfileStore.LoadOrCreate()));
            Check(artifact + ": snapshot WalletCoinsAtCapture == live wallet == replay wallet and replay CoinsEarnedTotal matches",
                snap.WalletCoinsAtCapture == live.WalletCoins && state2.WalletCoins == live.WalletCoins &&
                state2.PacketUpgrades == live.PacketUpgrades && rt2.CoinsEarnedTotal == live.CoinsEarnedTotal,
                "snap=" + snap.WalletCoinsAtCapture + " live=" + live.WalletCoins + " replay=" + state2.WalletCoins +
                " packet=" + live.PacketUpgrades + "/" + state2.PacketUpgrades + " earned=" + live.CoinsEarnedTotal + "/" + rt2.CoinsEarnedTotal);

            var recaptured = rt2.TryCaptureMidlevelSnapshot(out var recSnap, out var recErr);
            var recJson = recaptured ? LevelRuntime.SerializeMidlevelSnapshot(recSnap!) : string.Empty;
            Check(artifact + ": recapture from resumed runtime keeps wallet/packet/chooser/RNG/Dave captured state",
                recaptured && recSnap != null && recSnap.TargetTick == live.Tick && recSnap.WalletCoinsAtCapture == live.WalletCoins &&
                recSnap.Dave != null && recSnap.Dave.CapturedCoins == live.DaveCoins &&
                recSnap.Dave.CapturedPurchases == live.DavePurchases && recSnap.Dave.CapturedDeclines == live.DaveDeclines &&
                rt2.Rng.StateHash() == live.RngHash,
                "recaptured=" + recaptured + " err=" + recErr + " tick=" + recSnap?.TargetTick + "/" + live.Tick +
                " wallet=" + recSnap?.WalletCoinsAtCapture + "/" + live.WalletCoins + " rng=" + rt2.Rng.StateHash().ToString("X16") + "/" + live.RngHash.ToString("X16"));
            if (recaptured) WriteArtifact("snapshots/" + artifact + "_recaptured.json", recJson);

            if (recaptured)
            {
                var p2 = UserProfileStore.LoadOrCreate();
                UserProfileStore.SaveMidlevelResume(p2, levelId, recJson);
                var hashChain = FileSha(path);
                var mtimeChain = File.GetLastWriteTimeUtc(path);
                await Dispose(rig2);
                rig2 = await Boot(levelId, path);
                var state3 = CaptureState(rig2);
                var diff3 = StateDiff(live, state3);
                Check(artifact + ": recaptured snapshot chains into second fresh resume with identical live state",
                    state3.ResumePrompt && !state3.ReplayFlag && diff3.Length == 0,
                    diff3.Length == 0 ? "equal: " + state3.Summary() : "DIFF=" + diff3);
                Check(artifact + ": second replay leaves profile bytes+mtime unchanged (no repeated answer side effects)",
                    hashChain == FileSha(path) && mtimeChain == File.GetLastWriteTimeUtc(path),
                    "hashEqual=" + (hashChain == FileSha(path)) + " mtimeEqual=" + (mtimeChain == File.GetLastWriteTimeUtc(path)));
            }
        }
        finally
        {
            await Dispose(rig2);
        }
    }
}
