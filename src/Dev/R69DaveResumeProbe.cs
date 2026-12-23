using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading.Tasks;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.Level;
using PVZGodotZP.UI;
using PVZGodotZP.UI.Menus;

namespace PVZGodotZP.Dev;

/// <summary>
/// r69-dave-resume: real LevelScene production-resume probe for the immutable Dave binding
/// stored in LevelMidlevelSnapshot. Each scenario drives the real scene/input through Dave's
/// dialogue / upsell modal / shovel tutorial into Battle, captures a midlevel snapshot,
/// mutates the persisted profile so a fresh re-selection would choose no/different Dave
/// script, stores the snapshot in the profile's real resume slot, and boots a NEW LevelScene
/// through _Ready -> PrepareResumeAtStartup -> TryRestorePendingResume. It checks the replay
/// ends in the same Dave script/tutorial/decision state as the live run, did not repeat the
/// YES charge / NO decline (profile bytes unchanged), and supports recapture + failure paths.
/// Run: Godot_console.exe --headless --path project res://src/Dev/R69DaveResumeProbe.tscn
///      -- --r69-out=D:/.../final/R69DaveResumeProbe
/// </summary>
public partial class R69DaveResumeProbe : Node
{
    private const BindingFlags F = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;
    private const uint Seed = 20261213;
    private string _out = "work/r69-dave-resume/final/R69DaveResumeProbe";
    private int _checks;
    private int _passed;
    private int _failed;
    private int _profileSeq;
    private bool _finished;
    private GameData _data = null!;
    private readonly Dictionary<string, ScenarioResult> _results = new();

    private enum Choice { None, Yes, No }

    private sealed class Scenario
    {
        public string Name = string.Empty;
        public string LevelId = string.Empty;
        public bool AdventureFinished = false;
        public int Purchases;
        public int Coins;
        public int Declines;
        public string ExpectedInitialVariant = string.Empty;
        public string ExpectedCapturedVariant = string.Empty;
        public string ExpectedEvent = string.Empty;
        public int ExpectedTutorialState;
        public Choice Choice;
        public int ExpectedModalMessage = -1;
        public int ExpectedYesKey = -1;
        public int ExpectedNoKey = -1;
        public int DialogueWait;
        public int ModalWait;
        public int TutorialWait;
        public int TutorialStateWait;
        public int PostTutorialWait;
        public bool FlipAdventureFinishedOnDisk = true;
        public bool Chain;
    }

    private sealed class Rig
    {
        public LevelScene Level = null!;
        public LevelRuntime Rt = null!;
        public IActorCombatBridge Combat = null!;
        public string ProfilePath = string.Empty;
    }

    private sealed class DriveTrace
    {
        public bool SawModal;
        public bool Answered;
        public bool OfferCleared;
        public int MessageBeforeAnswer = -1;
        public int MessageAfterAnswer = -1;
        public int Cost = -1;
        public int Slots = -1;
        public int ModalWaitDone;
        public int DialogueClicks;
        public int DialogueWaitDone;
        public int PostTutorialWaitDone;
        public int ShovelPicks;
        public int Digs;
        public int TutorialWaitDone;
        public int TutorialStateWaitDone;
        public int LastTutorialState = -1;
        public int ChooserConfirms;
        public bool SawTutorial;
        public readonly List<int> TutorialStates = new();
        public int Guard;
    }

    private sealed class State
    {
        public uint Seed;
        public int Tick;
        public int TimelineTick;
        public int BattleTick;
        public int BattleStartTick;
        public int IntroEndTick;
        public int Shift;
        public int TutorialState;
        public int Coins;
        public int Purchases;
        public int Declines;
        public int StartingCoins;
        public int StartingPurchases;
        public int PlantsShoveled;
        public int WalletCoins;
        public int PacketUpgrades;
        public int BankSlots;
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
        public bool MusicOverride;
        public bool OfferPending;
        public bool ReplayFlag;
        public bool ResumePrompt;
        public bool TreePaused;
        public ulong RngHash;

        public string Summary() =>
            $"seed={Seed} tick={Tick} timeline={TimelineTick} battleTick={BattleTick} battleStart={BattleStartTick} introEnd={IntroEndTick} " +
            $"phase={Phase} davePhase={DavePhase} variant={VariantId} event={Event} tutorial={TutorialState} " +
            $"daveCoins={Coins}/{StartingCoins} davePurchases={Purchases}/{StartingPurchases} declines={Declines} " +
            $"advice={AdviceKey} msg={MessageIndex} offerPending={OfferPending} offerCost={OfferCost} offerSlots={OfferSlots} " +
            $"available={DaveAvailable} scriptActive={ScriptActive} musicOverride={MusicOverride} shift={Shift} " +
            $"plantsShoveled={PlantsShoveled} wallet={WalletCoins} packetUpgrades={PacketUpgrades} bankSlots={BankSlots} " +
            $"actions={ActionCount} rng={RngHash:X16} replayFlag={ReplayFlag} resumePrompt={ResumePrompt} treePaused={TreePaused}";
        // wallet/packetUpgrades are logged for diagnostics only (not in StateDiff): r67's live YES
        // does not refresh the runtime wallet / packet tier, while a fresh runtime reads the
        // already-persisted profile. That unrelated live-vs-fresh difference is outside r69's
        // Dave script/tutorial binding scope.
    }

    private sealed class ScenarioResult
    {
        public Scenario Scenario = null!;
        public LevelMidlevelSnapshot Snapshot = null!;
        public string Json = string.Empty;
        public string Artifact = string.Empty;
        public State Live = null!;
        public string ProfilePath = string.Empty;
    }

    private void Check(string name, bool ok, string detail = "")
    {
        _checks++;
        if (ok) _passed++; else _failed++;
        var line = "R69 " + (ok ? "PASS " : "FAIL ") + name + (detail.Length > 0 ? " | " + detail : "");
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
        GD.Print("R69 ARTIFACT " + name + " bytes=" + content.Length);
    }

    public override void _Ready()
    {
        foreach (var raw in OS.GetCmdlineUserArgs())
        {
            if (raw.StartsWith("--r69-out=", StringComparison.Ordinal))
                _out = raw["--r69-out=".Length..];
        }
        _out = AbsolutePath(_out.Replace('\\', '/'));
        Directory.CreateDirectory(_out);
        Directory.CreateDirectory(Path.Combine(_out, "profiles"));
        Directory.CreateDirectory(Path.Combine(_out, "snapshots"));
        _data = GameDataLoader.LoadEmbedded();
        GD.Print($"R69 PROBE start out={_out} display={DisplayServer.GetName()}");
        _ = RunAsync();
    }

    private void Finish()
    {
        if (_finished) return;
        _finished = true;
        var summary = $"R69 SUMMARY checks={_checks} pass={_passed} fail={_failed}";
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

    private string WriteProfile(Scenario sc)
    {
        var unlocks = _data.Plants.Select(p => p.Id).Distinct().ToList();
        unlocks.Add("SHOVEL");
        var payload = new Dictionary<string, object?>
        {
            ["Name"] = "R69Probe", ["Language"] = "en", ["Level"] = LevelNumber(sc.LevelId),
            ["Unlocks"] = unlocks.Distinct().ToList(), ["AdventureFinished"] = sc.AdventureFinished,
            ["Purchases"] = sc.Purchases, ["Coins"] = sc.Coins, ["CoinsEarnedTotal"] = Math.Max(sc.Coins, 0),
            ["DidntPurchasePacketUpgrade"] = sc.Declines, ["UseSeq"] = 1,
        };
        var dir = Path.Combine(_out, "profiles");
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, sc.Name + "_" + (++_profileSeq).ToString("D2", CultureInfo.InvariantCulture) + ".json");
        File.WriteAllText(path, JsonSerializer.Serialize(payload, new JsonSerializerOptions { WriteIndented = true }), new UTF8Encoding(false));
        return path;
    }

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
        return new Rig { Level = level, Rt = rt, Combat = (IActorCombatBridge)rt.Bridge, ProfilePath = profilePath };
    }

    private async Task Dispose(Rig rig)
    {
        GetTree().Paused = false;
        rig.Level.QueueFree();
        await Frames(3);
    }

    private bool Click(Rig rig, Vector2 point) =>
        (bool)(Invoke(rig.Level, "HandleDaveIntroClick", point, MouseButton.Left) ?? false);

    private static List<ActorSnapshot> Plants(Rig rig) =>
        rig.Combat.SnapshotActors().Where(s => s.IsPlant && s.IsAlive).ToList();

    private static Vector2 PlantClick(ActorSnapshot s) =>
        new(s.X + 40f, BoardGeometry.GridToPixelY(0, s.Row, TerrainKind.Day) + 50f);

    private DriveTrace DriveToBattle(Rig rig, Scenario sc)
    {
        var rt = rig.Rt;
        var trace = new DriveTrace();
        var guard = 0;
        while (rt.Phase != LevelPhase.Battle && guard++ < 400000)
        {
            if (rt.Phase == LevelPhase.Chooser)
            {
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
                if (!trace.SawModal)
                {
                    trace.SawModal = true;
                    trace.MessageBeforeAnswer = rt.DaveMessageIndex;
                    trace.Cost = rt.DaveOfferCost;
                    trace.Slots = rt.DaveOfferSlots;
                }
                if (trace.ModalWaitDone < sc.ModalWait)
                {
                    rt.Step();
                    trace.ModalWaitDone++;
                    continue;
                }
                if (!trace.Answered && sc.Choice != Choice.None)
                {
                    trace.Answered = true;
                    Click(rig, sc.Choice == Choice.Yes ? new Vector2(425, 527) : new Vector2(522, 527));
                    trace.MessageAfterAnswer = rt.DaveMessageIndex;
                    trace.OfferCleared = !rt.DaveOfferPending;
                }
                else
                {
                    rt.Step();
                }
                continue;
            }
            if (rt.DaveDialogueActive)
            {
                if (trace.DialogueClicks == 0 && trace.DialogueWaitDone < sc.DialogueWait)
                {
                    rt.Step();
                    trace.DialogueWaitDone++;
                    continue;
                }
                if (rt.DaveVariantId == "shovel-resume" && trace.PostTutorialWaitDone < sc.PostTutorialWait)
                {
                    rt.Step();
                    trace.PostTutorialWaitDone++;
                    continue;
                }
                Click(rig, new Vector2(10, 10));
                trace.DialogueClicks++;
                continue;
            }
            if (rt.DaveShovelTutorialActive)
            {
                trace.SawTutorial = true;
                if (trace.TutorialStates.Count == 0 || trace.TutorialStates[^1] != rt.DaveTutorialState)
                    trace.TutorialStates.Add(rt.DaveTutorialState);
                if (trace.LastTutorialState != rt.DaveTutorialState)
                {
                    trace.LastTutorialState = rt.DaveTutorialState;
                    trace.TutorialStateWaitDone = 0;
                }
                if (trace.TutorialWaitDone < sc.TutorialWait)
                {
                    rt.Step();
                    trace.TutorialWaitDone++;
                    continue;
                }
                if (trace.TutorialStateWaitDone < sc.TutorialStateWait)
                {
                    rt.Step();
                    trace.TutorialStateWaitDone++;
                    continue;
                }
                if (rt.ShovelSelected)
                {
                    var plant = Plants(rig).OrderBy(p => p.Row).FirstOrDefault();
                    if (plant.Handle == 0) { rt.Step(); continue; }
                    Click(rig, PlantClick(plant));
                    trace.Digs++;
                }
                else
                {
                    var rect = (Rect2)(Invoke(rig.Level, "ShovelButtonRect") ?? default(Rect2));
                    // r141-resume-regression: 16:9 draws the left-anchored HUD at (rect - O) in
                    // content-root-local space and HandleDaveIntroClick maps a local pointer back
                    // with WsLeftHud(+O). Feed the drawn button center the way a real viewport click
                    // arrives (4:3 O=0 is the old plain rect center). TryUseShovelAt below still gets
                    // plant/world coordinates, which are content-local in both modes.
                    var offsetX = WidescreenLayout.ContentOffset(rig.Level.GetViewport().GetVisibleRect().Size).X;
                    Click(rig, rect.GetCenter() - new Vector2(offsetX, 0f));
                    trace.ShovelPicks++;
                }
                continue;
            }
            rt.Step();
        }
        trace.Guard = guard;
        return trace;
    }

    private State CaptureState(Rig rig)
    {
        var rt = rig.Rt;
        var s = new State
        {
            Seed = rt.Seed, Tick = rt.Tick, TimelineTick = rt.TimelineTick, BattleTick = rt.BattleTick,
            BattleStartTick = rt.BattleStartTick, IntroEndTick = rt.IntroEndTick, Shift = rt.DaveShiftTicks,
            TutorialState = rt.DaveTutorialState, Coins = rt.DaveCoins, Purchases = rt.DavePurchases,
            Declines = rt.DaveDeclines, StartingCoins = rt.DaveStartingCoins, StartingPurchases = rt.DaveStartingPurchases,
            ActionCount = rt.ResumeActionCount, MessageIndex = rt.DaveMessageIndex,
            OfferCost = rt.DaveOfferCost, OfferSlots = rt.DaveOfferSlots,
            PlantsShoveled = rt.PlantsShoveled,
            WalletCoins = rt.WalletCoins, PacketUpgrades = rt.PacketUpgrades,
            Phase = rt.Phase.ToString(), DavePhase = rt.DavePhase.ToString(), VariantId = rt.DaveVariantId,
            Event = rt.DaveEvent, AdviceKey = rt.DaveAdviceKey, DaveAvailable = rt.DaveAvailable,
            ScriptActive = rt.DaveScriptActive, MusicOverride = rt.DaveMusicOverrideActive,
            OfferPending = rt.DaveOfferPending, ReplayFlag = rt.IsReplayingResume,
            ResumePrompt = (bool)(GetFieldValue(rig.Level, "_resumePrompt") ?? false),
            TreePaused = GetTree().Paused, RngHash = rt.Rng.StateHash(),
            BankSlots = (int)(Invoke(rig.Level, "BankSlotCount") ?? -1),
        };
        return s;
    }

    private static string StateDiff(State a, State b)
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
        Cmp("tutorial", a.TutorialState, b.TutorialState);
        Cmp("daveCoins", a.Coins, b.Coins);
        Cmp("davePurchases", a.Purchases, b.Purchases);
        Cmp("daveDeclines", a.Declines, b.Declines);
        Cmp("startingCoins", a.StartingCoins, b.StartingCoins);
        Cmp("startingPurchases", a.StartingPurchases, b.StartingPurchases);
        Cmp("plantsShoveled", a.PlantsShoveled, b.PlantsShoveled);
        Cmp("bankSlots", a.BankSlots, b.BankSlots);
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
        Cmp("musicOverride", a.MusicOverride, b.MusicOverride);
        Cmp("offerPending", a.OfferPending, b.OfferPending);
        Cmp("rng", a.RngHash, b.RngHash);
        Cmp("replayFlag", a.ReplayFlag, b.ReplayFlag);
        return string.Join(", ", diffs);
    }

    private static bool SameCapturedBinding(LevelDaveResumeBinding a, LevelDaveResumeBinding b) =>
        a.ProfileAvailable == b.ProfileAvailable && a.AdventureFinished == b.AdventureFinished &&
        a.InitialCoins == b.InitialCoins && a.InitialPurchases == b.InitialPurchases &&
        a.InitialDeclines == b.InitialDeclines && a.InitialVariantId == b.InitialVariantId &&
        a.InitialShiftTicks == b.InitialShiftTicks && a.CapturedVariantId == b.CapturedVariantId &&
        a.CapturedEvent == b.CapturedEvent && a.CapturedTutorialState == b.CapturedTutorialState &&
        a.CapturedCoins == b.CapturedCoins && a.CapturedPurchases == b.CapturedPurchases &&
        a.CapturedDeclines == b.CapturedDeclines;

    private static string BindingText(LevelDaveResumeBinding? b) => b == null
        ? "<null>"
        : $"initial[variant={b.InitialVariantId} shift={b.InitialShiftTicks} first={(b.AdventureFinished ? 0 : 1)} " +
          $"coins={b.InitialCoins} purchases={b.InitialPurchases} declines={b.InitialDeclines}] " +
          $"captured[variant={b.CapturedVariantId} event='{b.CapturedEvent}' tutorial={b.CapturedTutorialState} " +
          $"coins={b.CapturedCoins} purchases={b.CapturedPurchases} declines={b.CapturedDeclines}]";

    private string ProfileKey(UserProfile p) =>
        $"name={p.Name} level={p.Level} finished={p.AdventureFinished} purchases={p.Purchases} coins={p.Coins} " +
        $"earned={p.CoinsEarnedTotal} declines={p.DidntPurchasePacketUpgrade} unlocks={p.Unlocks.Count} " +
        $"resume={(p.MidlevelResume == null ? "<none>" : p.MidlevelResume.LevelId + ":" + p.MidlevelResume.Payload.Length + ":" + p.MidlevelResume.SavedAtUtc)}";

    private static string FileSha(string path) =>
        Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path)));

    private List<Scenario> BuildScenarios() => new()
    {
        new Scenario { Name = "15_first_tutorial", LevelId = "1-5", ExpectedInitialVariant = "shovel-first",
            ExpectedCapturedVariant = "shovel-resume", ExpectedEvent = "tutorialCompleted:shovel_clear", ExpectedTutorialState = 18,
            DialogueWait = 5, TutorialWait = 9, TutorialStateWait = 4, PostTutorialWait = 5,
            FlipAdventureFinishedOnDisk = true, Chain = true },
        new Scenario { Name = "21_first", LevelId = "2-1", ExpectedInitialVariant = "first-201",
            ExpectedCapturedVariant = "first-201", DialogueWait = 3, FlipAdventureFinishedOnDisk = true },
        new Scenario { Name = "22_first", LevelId = "2-2", ExpectedInitialVariant = "first-1401",
            ExpectedCapturedVariant = "first-1401", FlipAdventureFinishedOnDisk = true },
        new Scenario { Name = "25_whack", LevelId = "2-5", ExpectedInitialVariant = "whack-any-round",
            ExpectedCapturedVariant = "whack-any-round", DialogueWait = 7, FlipAdventureFinishedOnDisk = true, Chain = true },

        new Scenario { Name = "23_tier7_yes_first", LevelId = "2-3", Purchases = 0, Coins = 75, Declines = 0,
            ExpectedInitialVariant = "upsell-tier7", ExpectedCapturedVariant = "upsell-tier7", Choice = Choice.Yes,
            ExpectedModalMessage = 1503, ExpectedYesKey = 1510, ExpectedNoKey = 1520, ModalWait = 5 },
        new Scenario { Name = "23_tier7_no_first", LevelId = "2-3", Purchases = 0, Coins = 80, Declines = 0,
            ExpectedInitialVariant = "upsell-tier7", ExpectedCapturedVariant = "upsell-tier7", Choice = Choice.No,
            ExpectedModalMessage = 1503, ExpectedYesKey = 1510, ExpectedNoKey = 1520 },
        new Scenario { Name = "24_tier7_yes_first", LevelId = "2-4", Purchases = 0, Coins = 75, Declines = 0,
            ExpectedInitialVariant = "upsell-tier7", ExpectedCapturedVariant = "upsell-tier7", Choice = Choice.Yes,
            ExpectedModalMessage = 1503, ExpectedYesKey = 1510, ExpectedNoKey = 1520 },

        // coins 600 -> YES costs 75 -> profile becomes P1/coins525, which would select tier8
        // ("upsell-tier8") on a fresh runtime. Keep AdventureFinished=false so the probe
        // demonstrates a *different wrong script* being avoided, not merely no script.
        new Scenario { Name = "26_tier7_yes_would_reselect_tier8", LevelId = "2-6", Purchases = 0, Coins = 600, Declines = 0,
            ExpectedInitialVariant = "upsell-tier7", ExpectedCapturedVariant = "upsell-tier7", Choice = Choice.Yes,
            ExpectedModalMessage = 1503, ExpectedYesKey = 1510, ExpectedNoKey = 1520,
            DialogueWait = 4, ModalWait = 3, FlipAdventureFinishedOnDisk = false, Chain = true },
        new Scenario { Name = "26_tier7_no_second", LevelId = "2-6", Purchases = 0, Coins = 600, Declines = 1,
            ExpectedInitialVariant = "upsell-tier7", ExpectedCapturedVariant = "upsell-tier7", Choice = Choice.No,
            ExpectedModalMessage = 1503, ExpectedYesKey = 1510, ExpectedNoKey = 1520, FlipAdventureFinishedOnDisk = false },
        new Scenario { Name = "26_tier8_yes", LevelId = "2-6", Purchases = 1, Coins = 500, Declines = 0,
            ExpectedInitialVariant = "upsell-tier8", ExpectedCapturedVariant = "upsell-tier8", Choice = Choice.Yes,
            ExpectedModalMessage = 1553, ExpectedYesKey = 1560, ExpectedNoKey = 1570 },

        new Scenario { Name = "27_tier7_no", LevelId = "2-7", Purchases = 0, Coins = 600, Declines = 0,
            ExpectedInitialVariant = "upsell-tier7", ExpectedCapturedVariant = "upsell-tier7", Choice = Choice.No,
            ExpectedModalMessage = 1503, ExpectedYesKey = 1510, ExpectedNoKey = 1520 },
        new Scenario { Name = "27_tier8_no_second", LevelId = "2-7", Purchases = 1, Coins = 600, Declines = 1,
            ExpectedInitialVariant = "upsell-tier8", ExpectedCapturedVariant = "upsell-tier8", Choice = Choice.No,
            ExpectedModalMessage = 1553, ExpectedYesKey = 1560, ExpectedNoKey = 1570, FlipAdventureFinishedOnDisk = false },

        new Scenario { Name = "28_tier7_yes", LevelId = "2-8", Purchases = 0, Coins = 500, Declines = 0,
            ExpectedInitialVariant = "upsell-tier7", ExpectedCapturedVariant = "upsell-tier7", Choice = Choice.Yes,
            ExpectedModalMessage = 1503, ExpectedYesKey = 1510, ExpectedNoKey = 1520 },
        new Scenario { Name = "28_tier8_no", LevelId = "2-8", Purchases = 1, Coins = 600, Declines = 0,
            ExpectedInitialVariant = "upsell-tier8", ExpectedCapturedVariant = "upsell-tier8", Choice = Choice.No,
            ExpectedModalMessage = 1553, ExpectedYesKey = 1560, ExpectedNoKey = 1570 },

        new Scenario { Name = "29_tier7_no", LevelId = "2-9", Purchases = 0, Coins = 500, Declines = 0,
            ExpectedInitialVariant = "upsell-tier7", ExpectedCapturedVariant = "upsell-tier7", Choice = Choice.No,
            ExpectedModalMessage = 1503, ExpectedYesKey = 1510, ExpectedNoKey = 1520 },
        new Scenario { Name = "29_tier8_yes", LevelId = "2-9", Purchases = 1, Coins = 500, Declines = 0,
            ExpectedInitialVariant = "upsell-tier8", ExpectedCapturedVariant = "upsell-tier8", Choice = Choice.Yes,
            ExpectedModalMessage = 1553, ExpectedYesKey = 1560, ExpectedNoKey = 1570 },
    };

    private async Task RunAsync()
    {
        try
        {
            foreach (var sc in BuildScenarios())
            {
                try { await RunScenarioAsync(sc); }
                catch (Exception exception)
                {
                    _failed++;
                    GD.PrintErr("R69 SCENARIO EXCEPTION " + sc.Name + " :: " + exception);
                }
            }
            try { await RunFailureAndCompatAsync(); }
            catch (Exception exception)
            {
                _failed++;
                GD.PrintErr("R69 NEGATIVE EXCEPTION :: " + exception);
            }
        }
        catch (Exception exception)
        {
            _failed++;
            GD.PrintErr("R69 FATAL " + exception);
        }
        Finish();
    }

    private int ExpectedCoins(Scenario sc) => sc.Choice == Choice.Yes
        ? sc.Coins - CoinRules.GetPacketUpgradeCost(sc.Purchases) : sc.Coins;
    private int ExpectedPurchases(Scenario sc) => sc.Purchases + (sc.Choice == Choice.Yes ? 1 : 0);
    private int ExpectedDeclines(Scenario sc) => sc.Declines + (sc.Choice == Choice.No ? 1 : 0);

    private async Task RunScenarioAsync(Scenario sc)
    {
        var path = WriteProfile(sc);
        var rig = await Boot(sc.LevelId, path);
        State live;
        string json;
        string artifactName = "snapshots/" + sc.Name + ".json";
        ScenarioResult result;
        try
        {
            var rt = rig.Rt;
            Check(sc.Name + ": live fresh boot selects expected initial Dave script and shift",
                rt.DaveVariantId == sc.ExpectedInitialVariant && rt.DaveShiftTicks == 2500 && rt.DaveScriptActive &&
                rt.IntroEndTick == 8500,
                $"variant={rt.DaveVariantId} expected={sc.ExpectedInitialVariant} shift={rt.DaveShiftTicks} introEnd={rt.IntroEndTick}");
            var trace = DriveToBattle(rig, sc);
            var expectedBattleStart = sc.LevelId is "1-5" or "2-5" ? 9050 : 11880;
            if (sc.Choice == Choice.None)
            {
                Check(sc.Name + ": no upsell modal appears for this profile/script", !trace.SawModal && !trace.Answered,
                    $"modal={trace.SawModal} answered={trace.Answered}");
            }
            else
            {
                Check(sc.Name + ": real click reaches modal and answers YES/NO through LevelScene",
                    trace.SawModal && trace.Answered && trace.OfferCleared && trace.MessageBeforeAnswer == sc.ExpectedModalMessage &&
                    trace.MessageAfterAnswer == (sc.Choice == Choice.Yes ? sc.ExpectedYesKey : sc.ExpectedNoKey) &&
                    trace.Cost == CoinRules.GetPacketUpgradeCost(sc.Purchases) && trace.Slots == sc.Purchases + 7,
                    $"modal={trace.SawModal} before={trace.MessageBeforeAnswer}/{sc.ExpectedModalMessage} after={trace.MessageAfterAnswer} " +
                    $"cleared={trace.OfferCleared} cost={trace.Cost} slots={trace.Slots} wait={trace.ModalWaitDone}");
            }
            if (sc.LevelId == "1-5")
            {
                Check(sc.Name + ": live shovel tutorial went through real pick/dig states 15,16,17 -> 18",
                    trace.SawTutorial && new[] { 15, 16, 17 }.All(trace.TutorialStates.Contains) && trace.Digs == 3 &&
                    trace.ShovelPicks == 3 && rt.DaveTutorialState == 18,
                    $"states=[{string.Join(",", trace.TutorialStates)}] picks={trace.ShovelPicks} digs={trace.Digs} final={rt.DaveTutorialState} wait={trace.TutorialWaitDone}");
            }
            else
            {
                Check(sc.Name + ": no shovel tutorial for this level", !trace.SawTutorial && rt.DaveTutorialState == 0,
                    $"saw={trace.SawTutorial} state={rt.DaveTutorialState}");
            }
            for (var i = 0; i < 2; i++) rt.Step(); // r141 F-08: transition tick is BattleTick1; 2 more steps => snapshot at BattleTick3
            live = CaptureState(rig);
            Check(sc.Name + ": live real LevelScene reached Battle with expected shifted timeline and Dave tutorial state",
                live.Phase == "Battle" && live.Tick > 0 && live.BattleTick == 3 && live.TimelineTick == expectedBattleStart &&
                live.BattleStartTick == expectedBattleStart && live.IntroEndTick == 8500 && live.Shift == 2500 &&
                live.VariantId == sc.ExpectedCapturedVariant && live.Event == sc.ExpectedEvent &&
                live.TutorialState == sc.ExpectedTutorialState && live.DaveAvailable && live.ScriptActive && live.MusicOverride &&
                live.Coins == ExpectedCoins(sc) && live.Purchases == ExpectedPurchases(sc) && live.Declines == ExpectedDeclines(sc),
                live.Summary() + $" guard={trace.Guard} dialogueClicks={trace.DialogueClicks} chooser={trace.ChooserConfirms}");

            // The real live YES/NO was already persisted by LevelScene.HandleDaveUpgradeAnswered.
            var disk = UserProfileStore.LoadOrCreate();
            Check(sc.Name + ": live answer persisted to the real profile (YES charge+purchase / NO decline)",
                disk.Coins == ExpectedCoins(sc) && disk.Purchases == ExpectedPurchases(sc) &&
                disk.DidntPurchasePacketUpgrade == ExpectedDeclines(sc),
                $"disk coins={disk.Coins}/{ExpectedCoins(sc)} purchases={disk.Purchases}/{ExpectedPurchases(sc)} declines={disk.DidntPurchasePacketUpgrade}/{ExpectedDeclines(sc)}");

            var captured = rt.TryCaptureMidlevelSnapshot(out var snap, out var captureError);
            Check(sc.Name + ": TryCaptureMidlevelSnapshot succeeds in Battle and carries the immutable Dave binding",
                captured && snap != null && snap.Version == 1 && snap.Dave != null && snap.Dave.InitialVariantId == sc.ExpectedInitialVariant &&
                snap.Dave.AdventureFinished == sc.AdventureFinished && snap.Dave.InitialCoins == sc.Coins &&
                snap.Dave.InitialPurchases == sc.Purchases && snap.Dave.InitialDeclines == sc.Declines &&
                snap.Dave.InitialShiftTicks == 2500 && snap.Dave.CapturedVariantId == live.VariantId &&
                snap.Dave.CapturedEvent == live.Event && snap.Dave.CapturedTutorialState == live.TutorialState &&
                snap.Dave.CapturedCoins == live.Coins && snap.Dave.CapturedPurchases == live.Purchases &&
                snap.Dave.CapturedDeclines == live.Declines && snap.Dave.ProfileAvailable,
                $"captured={captured} err={captureError} binding={BindingText(snap?.Dave)}");
            json = LevelRuntime.SerializeMidlevelSnapshot(snap!);
            WriteArtifact(artifactName, json);
            var parsed = LevelRuntime.TryParseMidlevelSnapshot(json, out var reparsed, out var parseError);
            Check(sc.Name + ": snapshot JSON round-trips with the Dave binding intact",
                parsed && parseError.Length == 0 && reparsed.Dave != null && SameCapturedBinding(reparsed.Dave, snap!.Dave!) &&
                json.Contains("\"Dave\":{", StringComparison.Ordinal) && json.Contains("\"Version\":1", StringComparison.Ordinal),
                $"parsed={parsed} err={parseError} bytes={json.Length}");
            result = new ScenarioResult { Scenario = sc, Snapshot = snap!, Json = json, Artifact = artifactName, Live = live, ProfilePath = path };
            _results[sc.Name] = result;
        }
        finally
        {
            await Dispose(rig);
        }

        // ---- deliberately change the persisted profile before the fresh replay ----
        // In addition to what live YES/NO already persisted, all scenarios except the explicit
        // "would reselect tier8" case flip AdventureFinished: every first-adventure Dave variant
        // then fails its predicate on the current profile. A naive fresh runtime would either
        // select no script (shift 0, IntroEnd 6000) or, for the tier8 scenario, the wrong tier2.
        var profile = UserProfileStore.LoadOrCreate();
        if (sc.FlipAdventureFinishedOnDisk) profile.AdventureFinished = true;
        UserProfileStore.Save(profile);
        UserProfileStore.SaveMidlevelResume(profile, sc.LevelId, json);
        var afterSave = UserProfileStore.LoadOrCreate();
        Check(sc.Name + ": profile changed after capture so live-profile re-selection would differ",
            afterSave.Coins == ExpectedCoins(sc) && afterSave.Purchases == ExpectedPurchases(sc) &&
            afterSave.DidntPurchasePacketUpgrade == ExpectedDeclines(sc) &&
            afterSave.AdventureFinished == (sc.FlipAdventureFinishedOnDisk || sc.AdventureFinished),
            $"finished={afterSave.AdventureFinished} coins={afterSave.Coins} purchases={afterSave.Purchases} declines={afterSave.DidntPurchasePacketUpgrade}");
        if (sc.Name == "26_tier7_yes_would_reselect_tier8")
        {
            var nowSelected = SeedChooserPolicy.Evaluate(_data, rigDefinition(sc.LevelId), new SeedChooserProfile
            {
                Unlocks = afterSave.Unlocks.ToArray(), AdventureFinished = afterSave.AdventureFinished,
                Purchases = afterSave.Purchases, Level = afterSave.Level, Coins = afterSave.Coins,
                DidntPurchasePacketUpgrade = afterSave.DidntPurchasePacketUpgrade,
            });
            // Predicate probe through the public data (the runtime's selection is private):
            var tier8 = rigDefinition(sc.LevelId).Dave!.Variants.First(v => v.Id == "upsell-tier8").When!;
            var wouldMatchTier8 = afterSave.Purchases == tier8.PurchasesEquals && afterSave.Coins >= tier8.MinCoins &&
                                  afterSave.DidntPurchasePacketUpgrade <= tier8.MaxDeclines && !afterSave.AdventureFinished;
            Check(sc.Name + ": persisted profile now satisfies upsell-tier8 but not the captured upsell-tier7",
                wouldMatchTier8 && afterSave.Purchases != sc.Purchases,
                $"profile P{afterSave.Purchases} coins{afterSave.Coins} D{afterSave.DidntPurchasePacketUpgrade} finished={afterSave.AdventureFinished} " +
                $"chooserEval(policy display only) purchases={nowSelected.Purchases}");
        }

        var keyBefore = ProfileKey(UserProfileStore.LoadOrCreate());
        var hashBefore = FileSha(path);
        var rig2 = await Boot(sc.LevelId, path);
        var shouldHaveResumed = true;
        try
        {
            var rt2 = rig2.Rt;
            var state2 = CaptureState(rig2);
            var diff = StateDiff(live, state2);
            shouldHaveResumed = state2.ResumePrompt && !state2.ReplayFlag;
            Check(sc.Name + ": fresh LevelScene production TryRestorePendingResume succeeds from the changed profile",
                shouldHaveResumed && state2.TreePaused && (GetFieldValue(rig2.Level, "_pendingResume") == null),
                $"resumePrompt={state2.ResumePrompt} replayFlag={state2.ReplayFlag} treePaused={state2.TreePaused} pending={GetFieldValue(rig2.Level, "_pendingResume") != null}");
            Check(sc.Name + ": fresh replay state equals captured live (Dave script/timing/tutorial/counters/bank/RNG)",
                diff.Length == 0,
                diff.Length == 0 ? "equal: " + state2.Summary() : "DIFF=" + diff + " LIVE={" + live.Summary() + "} REPLAY={" + state2.Summary() + "}");
            var profileAfter = UserProfileStore.LoadOrCreate();
            var keyAfter = ProfileKey(profileAfter);
            var hashAfter = FileSha(path);
            Check(sc.Name + ": replay does not repeat YES charge/NO decline or rewrite the profile (bytes+slot identical)",
                keyBefore == keyAfter && hashBefore == hashAfter &&
                string.Equals(UserProfileStore.LoadMidlevelResume(profileAfter)?.Payload, json, StringComparison.Ordinal),
                $"keyEqual={keyBefore == keyAfter} hashEqual={hashBefore == hashAfter} before={keyBefore} after={keyAfter}");

            var recaptured = rt2.TryCaptureMidlevelSnapshot(out var recSnap, out var recErr);
            var recJson = recaptured ? LevelRuntime.SerializeMidlevelSnapshot(recSnap!) : string.Empty;
            var recParsed = recaptured && LevelRuntime.TryParseMidlevelSnapshot(recJson, out var recBack, out var recParseErr);
            Check(sc.Name + ": recapture from the resumed runtime keeps the same immutable Dave binding",
                recaptured && recSnap!.TargetTick == live.Tick && recSnap.Dave != null && SameCapturedBinding(recSnap.Dave!, _results[sc.Name].Snapshot.Dave!) &&
                recParsed,
                $"recaptured={recaptured} err={recErr} tick={recSnap?.TargetTick}/{live.Tick} binding={BindingText(recSnap?.Dave)}");
            if (recaptured) WriteArtifact("snapshots/" + sc.Name + "_recaptured.json", recJson);

            if (sc.Chain && recaptured)
            {
                var p2 = UserProfileStore.LoadOrCreate();
                UserProfileStore.SaveMidlevelResume(p2, sc.LevelId, recJson);
                await Dispose(rig2);
                rig2 = await Boot(sc.LevelId, path);
                var chainState = CaptureState(rig2);
                var chainDiff = StateDiff(live, chainState);
                Check(sc.Name + ": recaptured snapshot chains into a second fresh resume with identical live state",
                    chainState.ResumePrompt && !chainState.ReplayFlag && chainDiff.Length == 0,
                    chainDiff.Length == 0 ? "equal: " + chainState.Summary() : "DIFF=" + chainDiff);
            }
        }
        finally
        {
            await Dispose(rig2);
        }
    }

    private LevelDefinition rigDefinition(string levelId) =>
        _data.Levels.First(l => l.Id == levelId).Definition;

    private async Task RunFailureAndCompatAsync()
    {
        if (!_results.TryGetValue("26_tier7_yes_would_reselect_tier8", out var key))
            throw new Exception("key scenario result missing");
        var keyJson = key.Json;
        var keyPath = key.ProfilePath;
        OS.SetEnvironment("PVZ_PROFILE_PATH", keyPath);

        // 1) Static validation: a corrupt binding is rejected before any replay.
        var node = JsonNode.Parse(keyJson)!.AsObject();
        node["Dave"]!["InitialShiftTicks"] = 0;
        var badShiftAccepted = LevelRuntime.TryParseMidlevelSnapshot(node.ToJsonString(), out _, out var badShiftErr);
        Check("failure: snapshot parser rejects a Dave binding with a non-canonical shift",
            !badShiftAccepted && badShiftErr.Contains("Dave binding", StringComparison.Ordinal), $"accepted={badShiftAccepted} err={badShiftErr}");
        node = JsonNode.Parse(keyJson)!.AsObject();
        node["Dave"]!["CapturedTutorialState"] = -1;
        var badTutorialAccepted = LevelRuntime.TryParseMidlevelSnapshot(node.ToJsonString(), out _, out var badTutorialErr);
        Check("failure: snapshot parser rejects a Dave binding with negative tutorial state",
            !badTutorialAccepted && badTutorialErr.Contains("Dave binding", StringComparison.Ordinal), $"accepted={badTutorialAccepted} err={badTutorialErr}");
        node = JsonNode.Parse(keyJson)!.AsObject();
        node["Dave"]!["InitialVariantId"] = "does-not-exist";
        var unknownVariantParsed = LevelRuntime.TryParseMidlevelSnapshot(node.ToJsonString(), out var unknownVariantSnap, out var unknownVariantErr);
        Check("failure: unknown Dave variant id is rejected at replay bootstrap",
            unknownVariantParsed && unknownVariantSnap.Dave != null && unknownVariantErr.Length == 0,
            $"parse={unknownVariantParsed} err={unknownVariantErr}");
        if (unknownVariantParsed)
        {
            var unknownJson = node.ToJsonString();
            var pUnknown = UserProfileStore.LoadOrCreate();
            UserProfileStore.SaveMidlevelResume(pUnknown, key.Scenario.LevelId, unknownJson);
            var rigUnknown = await Boot(key.Scenario.LevelId, keyPath);
            try
            {
                var stateUnknown = CaptureState(rigUnknown);
                var slotUnknown = UserProfileStore.LoadMidlevelResume(UserProfileStore.LoadOrCreate());
                Check("failure: production resume with unknown Dave variant fails safely, clears the slot and starts fresh",
                    !stateUnknown.ResumePrompt && !stateUnknown.ReplayFlag && stateUnknown.Tick == 0 &&
                    stateUnknown.Phase == "Intro" && slotUnknown == null,
                    $"resumePrompt={stateUnknown.ResumePrompt} tick={stateUnknown.Tick} phase={stateUnknown.Phase} slotCleared={slotUnknown == null} freshVariant={stateUnknown.VariantId}");
            }
            finally { await Dispose(rigUnknown); }
        }

        // 2) Direct call on a fresh runtime built from the changed profile without the binding.
        var p = UserProfileStore.LoadOrCreate();
        UserProfileStore.ClearMidlevelResume(p);
        var rig = await Boot(key.Scenario.LevelId, keyPath);
        try
        {
            var rt = rig.Rt;
            Check("failure: without the snapshot binding a fresh runtime really reselects the wrong Dave script from the changed profile",
                rt.DaveVariantId == "upsell-tier8" && rt.DaveShiftTicks == 2500,
                $"variant={rt.DaveVariantId} shift={rt.DaveShiftTicks} (captured initial was upsell-tier7)");
            var rngBefore = rt.Rng.StateHash();
            var rejected = rt.ReplayMidlevelSnapshot(key.Snapshot, out var mismatchErr);
            Check("failure: ReplayMidlevelSnapshot fails closed when runtime initial Dave decision != snapshot binding",
                !rejected && mismatchErr.Contains("Dave binding mismatch", StringComparison.Ordinal) &&
                rt.Tick == 0 && rt.ResumeActionCount == 0 && rt.Phase == LevelPhase.Intro && rt.Rng.StateHash() == rngBefore &&
                rt.DaveVariantId == "upsell-tier8",
                $"replayed={rejected} err={mismatchErr} tick={rt.Tick} actions={rt.ResumeActionCount} phase={rt.Phase}");
        }
        finally { await Dispose(rig); }

        // 3) Corrupted captured script (valid variant id, wrong for the actual replay): after the
        //    whole replay the end-state check must fail; production clears the slot and starts fresh.
        node = JsonNode.Parse(keyJson)!.AsObject();
        node["Dave"]!["CapturedVariantId"] = "upsell-tier8";
        var tampered = node.ToJsonString();
        var pTamper = UserProfileStore.LoadOrCreate();
        UserProfileStore.SaveMidlevelResume(pTamper, key.Scenario.LevelId, tampered);
        var rigTamper = await Boot(key.Scenario.LevelId, keyPath);
        try
        {
            var state = CaptureState(rigTamper);
            var slot = UserProfileStore.LoadMidlevelResume(UserProfileStore.LoadOrCreate());
            Check("failure: replay ending in a different Dave script is rejected; production clears the bad slot and starts fresh",
                !state.ResumePrompt && !state.ReplayFlag && state.Tick == 0 && state.Phase == "Intro" &&
                GetFieldValue(rigTamper.Level, "_pendingResume") == null && slot == null,
                $"resumePrompt={state.ResumePrompt} replayFlag={state.ReplayFlag} tick={state.Tick} phase={state.Phase} slotCleared={slot == null} freshVariant={state.VariantId}");
        }
        finally { await Dispose(rigTamper); }

        // 4) Old payload (no Dave property at all) keeps the legacy replay path on a profile that
        //    still selects the original script. Use the 2-5 snapshot (unconditional variant).
        if (_results.TryGetValue("25_whack", out var oldBase))
        {
            var oldNode = JsonNode.Parse(oldBase.Json)!.AsObject();
            var hadDave = oldNode.Remove("Dave");
            var oldJson = oldNode.ToJsonString();
            var oldParsed = LevelRuntime.TryParseMidlevelSnapshot(oldJson, out var oldSnap, out var oldErr);
            Check("compat: legacy JSON without Dave still parses (Version 1, Dave=null)",
                hadDave && oldParsed && oldErr.Length == 0 && oldSnap.Dave == null && oldSnap.Version == 1,
                $"hadDave={hadDave} parsed={oldParsed} err={oldErr} daveNull={oldSnap?.Dave == null}");
            OS.SetEnvironment("PVZ_PROFILE_PATH", oldBase.ProfilePath);
            var pOld = UserProfileStore.LoadOrCreate();
            // profile is still the 2-5 profile (possibly AdventureFinished=true); whack-any-round has no predicate.
            UserProfileStore.SaveMidlevelResume(pOld, oldBase.Scenario.LevelId, oldJson);
            var rigOld = await Boot(oldBase.Scenario.LevelId, oldBase.ProfilePath);
            try
            {
                var s = CaptureState(rigOld);
                var diff = StateDiff(oldBase.Live, s);
                Check("compat: legacy no-Dave snapshot still resumes through production LevelScene and matches the 2-5 live Dave state",
                    s.ResumePrompt && !s.ReplayFlag && s.Tick == oldBase.Live.Tick && s.VariantId == "whack-any-round" &&
                    s.TutorialState == 0 && s.Shift == 2500 && s.BankSlots == oldBase.Live.BankSlots && diff.Length == 0,
                    diff.Length == 0 ? "equal: " + s.Summary() : "DIFF=" + diff);
            }
            finally { await Dispose(rigOld); }
        }

        // 5) Old payload on a conditional Dave level: with the legacy precondition still true
        //    (fresh profile selects the original tier7 script) production resumes as before.
        if (_results.TryGetValue("23_tier7_no_first", out var oldCond))
        {
            var oldCondNode = JsonNode.Parse(oldCond.Json)!.AsObject();
            oldCondNode.Remove("Dave");
            var oldCondJson = oldCondNode.ToJsonString();
            OS.SetEnvironment("PVZ_PROFILE_PATH", oldCond.ProfilePath);
            var pOldCond = UserProfileStore.LoadOrCreate();
            pOldCond.AdventureFinished = oldCond.Scenario.AdventureFinished;
            pOldCond.Coins = oldCond.Scenario.Coins;
            pOldCond.Purchases = oldCond.Scenario.Purchases;
            pOldCond.DidntPurchasePacketUpgrade = oldCond.Scenario.Declines;
            UserProfileStore.Save(pOldCond);
            UserProfileStore.SaveMidlevelResume(pOldCond, oldCond.Scenario.LevelId, oldCondJson);
            var rigOldCond = await Boot(oldCond.Scenario.LevelId, oldCond.ProfilePath);
            try
            {
                var s = CaptureState(rigOldCond);
                Check("compat: legacy no-Dave snapshot on conditional level 2-3 still resumes with tier7 when the fresh profile still selects it",
                    s.ResumePrompt && !s.ReplayFlag && s.Tick == oldCond.Live.Tick && s.VariantId == "upsell-tier7" &&
                    s.Shift == 2500 && s.Phase == "Battle",
                    $"resumePrompt={s.ResumePrompt} tick={s.Tick}/{oldCond.Live.Tick} variant={s.VariantId} shift={s.Shift} " +
                    $"legacyDeclines={s.Declines} liveDeclines={oldCond.Live.Declines} (legacy replay does not recover the old answer)");
            }
            finally { await Dispose(rigOldCond); }
        }

        // 6) Legacy 1-5 snapshot (no Dave property) still carries its recorded shovel/dig actions:
        //    with the original first-adventure profile restored it must resume through the real
        //    tutorial action replay and match the live Dave tutorial state instead of rejecting 'shovel'.
        if (_results.TryGetValue("15_first_tutorial", out var oldShovel))
        {
            var oldShovelNode = JsonNode.Parse(oldShovel.Json)!.AsObject();
            oldShovelNode.Remove("Dave");
            var oldShovelJson = oldShovelNode.ToJsonString();
            OS.SetEnvironment("PVZ_PROFILE_PATH", oldShovel.ProfilePath);
            var pOldShovel = UserProfileStore.LoadOrCreate();
            pOldShovel.AdventureFinished = oldShovel.Scenario.AdventureFinished;
            pOldShovel.Coins = oldShovel.Scenario.Coins;
            pOldShovel.Purchases = oldShovel.Scenario.Purchases;
            pOldShovel.DidntPurchasePacketUpgrade = oldShovel.Scenario.Declines;
            UserProfileStore.Save(pOldShovel);
            UserProfileStore.SaveMidlevelResume(pOldShovel, oldShovel.Scenario.LevelId, oldShovelJson);
            var rigOldShovel = await Boot(oldShovel.Scenario.LevelId, oldShovel.ProfilePath);
            try
            {
                var s = CaptureState(rigOldShovel);
                var d = StateDiff(oldShovel.Live, s);
                Check("compat: legacy no-Dave 1-5 snapshot still resumes by replaying recorded tutorial actions and matches live tutorial state",
                    s.ResumePrompt && !s.ReplayFlag && s.Tick == oldShovel.Live.Tick && s.VariantId == "shovel-resume" &&
                    s.TutorialState == 18 && s.Event == "tutorialCompleted:shovel_clear" && d.Length == 0,
                    d.Length == 0 ? "equal: " + s.Summary() : "DIFF=" + d);
            }
            finally { await Dispose(rigOldShovel); }
        }
    }
}
