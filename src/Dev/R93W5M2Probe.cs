using System;
using System.Collections;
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
using PVZGodotZP.Presentation.Actors;
using PVZGodotZP.UI;
using PVZGodotZP.UI.Menus;

namespace PVZGodotZP.Dev;

/// <summary>Round93 W5 M2 5-2 real-window probe (800x600 / 1280x720). Source advisor flags,
/// roof warning modal/repick, FLOWER_POT card purchase + planting, 4-column preplaced pots,
/// no-intro chooser boot, finished-adventure Dave auto-pick and 5-1 boundary. Uses the REAL
/// LevelScene and its actual chooser pointer handlers (reflection only to call private input
/// helpers and read UI state in-process); no Core-only substitutes for the real window.</summary>
public partial class R93W5M2Probe : Node2D
{
    private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;
    private const uint Seed = 20261225u;
    private static int _passed, _failed;
    private static SceneTree _tree = null!;
    private string _outDir = "work/w5-m2/r93-probe";
    private string _tag = "r93m2";
    private bool _wide;
    private Vector2 _r100Mouse;

    private static string F(float v) => v.ToString("0.###", CultureInfo.InvariantCulture);
    private static T Fld<T>(object? o, string name)
    {
        for (var t = o?.GetType(); t is not null; t = t.BaseType)
        {
            var f = t.GetField(name, Flags);
            if (f is not null) return (T)f.GetValue(o)!;
        }
        throw new Exception("missing field " + name + " on " + o?.GetType().FullName);
    }
    private static object? Priv(object? o, string name)
    {
        for (var t = o?.GetType(); t is not null; t = t.BaseType)
        {
            var f = t.GetField(name, Flags);
            if (f is not null) return f.GetValue(o);
        }
        return null;
    }
    private static object? Call(object o, string name, params object?[] args)
    {
        foreach (var m in o.GetType().GetMethods(Flags).Where(m => m.Name == name && m.GetParameters().Length == args.Length))
        {
            try { return m.Invoke(o, args); }
            catch (TargetInvocationException tie) { throw tie.InnerException ?? tie; }
        }
        throw new Exception("missing method " + name + "/" + args.Length + " on " + o.GetType().FullName);
    }
    private void Check(string name, bool ok, string detail = "")
    {
        if (ok) _passed++; else _failed++;
        var line = (ok ? "R93M2 PASS " : "R93M2 FAIL ") + name + (detail.Length > 0 ? " | " + detail : string.Empty);
        GD.Print(line);
        if (!ok) GD.PrintErr(line);
    }
    private async Task Frames(int n) { for (var i = 0; i < n; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); }
    private async Task<Image?> Shot(string name)
    {
        await Frames(2);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        var img = GetViewport().GetTexture()?.GetImage();
        if (img == null) { Check("capture " + name, false, "no viewport image"); return null; }
        var path = Path.Combine(_outDir, _tag + "_" + name + ".png");
        var e = img.SavePng(path); Check("capture " + name, e == Error.Ok && File.Exists(path), path);
        return img;
    }

    private string WriteProfile(string name, int level, bool finished, string language = "en", int maxSeedIndex = 33)
    {
        var data = GameDataLoader.LoadEmbedded();
        var list = data.Plants.Where(p => finished || p.SeedIndex <= maxSeedIndex).Select(p => p.Id).Distinct().ToList();
        if (!list.Contains("SHOVEL")) list.Add("SHOVEL");
        Directory.CreateDirectory(Path.Combine(_outDir, "profiles"));
        var path = Path.Combine(_outDir, "profiles", name + "_" + _tag + ".json");
        var payload = new Dictionary<string, object?> { ["Name"] = name, ["Language"] = language, ["Level"] = level, ["Unlocks"] = list, ["AdventureFinished"] = finished, ["Purchases"] = 0 };
        File.WriteAllText(path, JsonSerializer.Serialize(payload));
        return path;
    }
    private static IList ChooserSeeds(LevelScene s) => (IList)Priv(s, "_chooserSeeds")!;
    private static object SeedById(LevelScene s, string id) => ChooserSeeds(s).Cast<object>().Single(x => string.Equals((string)Priv(x, "SeedId")!, id, StringComparison.OrdinalIgnoreCase));
    private static string SeedState(object seed) => Priv(seed, "State")!.ToString()!;
    private static int BankCount(LevelScene s) => Fld<int>(s, "_chooserSeedsInBank");
    private static List<string> Selection(LevelScene s) => Fld<List<string>>(s, "_chooserSelection");
    private static string ChooserPhase(LevelScene s) => Priv(s, "_chooserUiPhase")!.ToString()!;
    private async Task AdvanceChooser(LevelScene s, int ticks = 32)
    {
        Call(s, "AdvanceChooserForTest", ticks);
        ((CanvasItem)Priv(s, "_hudLayer")!).QueueRedraw();
        await Frames(1);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
    }
    private async Task AdvanceIntroToChooser(LevelScene s, LevelRuntime rt)
    {
        var guard = 0; while (rt.Phase == LevelPhase.Intro && guard++ < 100000) rt.SeekTo(rt.TimelineTick + 1);
        Call(s, "EnsureChooserState"); Call(s, "SettleChooserForTest"); await Frames(2);
    }
    private async Task PickSeedUi(LevelScene s, string seedId)
    {
        var seed = SeedById(s, seedId); var index = Fld<int>(seed, "SeedIndex");
        var center = (Vector2)Call(s, "ChooserSlotCenterForTest", index)!;
        Call(s, "HandleChooserPointerDown", center);
        await AdvanceChooser(s);
    }
    private async Task HoverSeed(LevelScene s, string seedId)
    {
        var seed = SeedById(s, seedId); var index = Fld<int>(seed, "SeedIndex");
        var center = (Vector2)Call(s, "ChooserSlotCenterForTest", index)!;
        SetFldReal(s, "_chooserPointer", center);
        ((CanvasItem)Priv(s, "_hudLayer")!).QueueRedraw();
        await Frames(2);
    }
    private static void SetFldReal(object o, string name, object? value)
    {
        for (var t = o.GetType(); t is not null; t = t.BaseType)
        {
            var f = t.GetField(name, Flags); if (f is not null) { f.SetValue(o, value); return; }
        }
        throw new Exception("missing writable field " + name);
    }
    private async Task ClickStart(LevelScene s)
    {
        var center = (Vector2)Call(s, "ChooserStartCenterForTest")!;
        Call(s, "HandleChooserPointerDown", center);
        Call(s, "HandleChooserPointerUp", center);
        await Frames(1);
    }
    /// <summary>R97: real chooser SHOP button → wait store interactive via its deterministic 100Hz
    /// ticks → real Back pointer (no purchase) → verify W5 first-run fallback invariants survive.
    /// Shared live-refresh path is LevelRuntime.BuildEffectiveChooserProfile.</summary>
    private async Task ExerciseChooserStoreBack(LevelScene scene, LevelRuntime rt, int expectedPool, string label)
    {
        var poolBefore = rt.ChooserPoolSeedIds.ToArray();
        var storeCenter = ((Rect2)Call(scene, "ChooserStoreRectForTest")!).GetCenter();
        Call(scene, "HandleChooserPointerDown", storeCenter);
        Call(scene, "HandleChooserPointerUp", storeCenter);
        await Frames(2);
        var overlay = Priv(scene, "_chooserStoreOverlay") as StoreScreenOverlay;
        Check(label + " SHOP real click opens store overlay", overlay is not null && scene.IsChooserStoreOpen, $"open={scene.IsChooserStoreOpen} overlay={(overlay is not null)}");
        if (overlay is null) return;
        var guard = 0; while (!overlay.IsInteractive && guard++ < 300) overlay.DevAdvanceTicks(10);
        Check(label + " store reached interactive state for real Back click", overlay.IsInteractive, $"storeTicks={overlay.StoreTimeTicks} hatch={overlay.HatchTicks} interactive={overlay.IsInteractive} guard={guard}");
        var back = StoreScreenOverlay.BackButtonRect.GetCenter();
        Call(overlay, "HandleStorePointer", new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = true, Position = back }, back);
        Call(overlay, "HandleStorePointer", new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = false, Position = back }, back);
        await Frames(3);
        var pickedAfter = ChooserSeeds(scene).Cast<object>().Count(x => Fld<bool>(x, "CrazyDavePicked"));
        var maxIndexAfter = ChooserSeeds(scene).Cast<object>().Max(x => Fld<int>(x, "SeedIndex"));
        var poolAfter = rt.ChooserPoolSeedIds.ToArray();
        Check(label + " real SHOP→Back (no purchase) preserves W5 first-time fallback invariant: same pool/poolFirstRun, ChooserAdventureReplay=false, firstTime=true, autoPicked0/bank0/cards same, Interactive/Chooser",
            !scene.IsChooserStoreOpen && ChooserPhase(scene) == "Interactive" && rt.Phase == LevelPhase.Chooser && rt.ChooserPoolSeedIds.Count == expectedPool && poolAfter.SequenceEqual(poolBefore) && !rt.ChooserAdventureReplay && rt.ChooserIsFirstTimeAdventure && pickedAfter == 0 && BankCount(scene) == 0 && Selection(scene).Count == 0 && ChooserSeeds(scene).Count == expectedPool && maxIndexAfter <= expectedPool - 1,
            $"open={scene.IsChooserStoreOpen} ui={ChooserPhase(scene)} phase={rt.Phase} pool={poolBefore.Length}→{poolAfter.Length} same={poolAfter.SequenceEqual(poolBefore)} replay={rt.ChooserAdventureReplay} firstTime={rt.ChooserIsFirstTimeAdventure} autoPicked={pickedAfter} bank={BankCount(scene)} cards={ChooserSeeds(scene).Count} maxSeedIndex={maxIndexAfter}");
    }

    /// <summary>R100: real viewport pointer at logical level coordinates (adds wide content offset).</summary>
    private async Task R100Hover(Vector2 localPoint)
    {
        var offset = WidescreenLayout.ContentOffset(GetViewport().GetVisibleRect().Size);
        var point = localPoint + offset; var delta = point - _r100Mouse; _r100Mouse = point;
        GetViewport().PushInput(new InputEventMouseMotion { Position = point, GlobalPosition = point, Relative = delta }, true);
        await Frames(4);
    }
    private async Task R100Click(Vector2 localPoint)
    {
        var offset = WidescreenLayout.ContentOffset(GetViewport().GetVisibleRect().Size);
        var point = localPoint + offset; var delta = point - _r100Mouse; _r100Mouse = point;
        GetViewport().PushInput(new InputEventMouseMotion { Position = point, GlobalPosition = point, Relative = delta }, true); await Frames(1);
        GetViewport().PushInput(new InputEventMouseButton { Position = point, GlobalPosition = point, ButtonIndex = MouseButton.Left, Pressed = true }, true); await Frames(1);
        GetViewport().PushInput(new InputEventMouseButton { Position = point, GlobalPosition = point, ButtonIndex = MouseButton.Left, Pressed = false }, true); await Frames(3);
    }
    private async Task R100CloseAlmanac(LevelScene scene)
    {
        var overlay = scene.ActiveInLevelAlmanac; if (overlay != null) overlay.Close();
        for (var i = 0; i < 60 && scene.IsInLevelAlmanacOpen; i++) await Frames(1);
        await Frames(3);
    }

    /// <summary>R96: real engine key dispatch (not direct _UnhandledKeyInput invocation).</summary>
    private async Task SendEngineKey(Key code)
    {
        Input.ParseInputEvent(new InputEventKey { Keycode = code, PhysicalKeycode = code, Pressed = true });
        await Frames(2);
        Input.ParseInputEvent(new InputEventKey { Keycode = code, PhysicalKeycode = code, Pressed = false });
        await Frames(1);
    }

    public override void _Ready()
    {
        _tree = GetTree();
        foreach (var raw in OS.GetCmdlineUserArgs())
        {
            if (raw.StartsWith("--out=", StringComparison.Ordinal)) _outDir = raw[6..];
            else if (raw.StartsWith("--tag=", StringComparison.Ordinal)) _tag = raw[6..];
            else if (raw == "--wide=1") _wide = true;
        }
        _outDir = Path.GetFullPath(_outDir); Directory.CreateDirectory(_outDir); Directory.CreateDirectory(Path.Combine(_outDir, "profiles"));
        _ = RunAsync();
    }

    private async Task RunAsync()
    {
        try
        {
            Engine.TimeScale = 0.0; GetTree().Paused = false; MenuSettings.EnsureLoaded(); MenuSettings.Widescreen16x9 = _wide; MenuSettings.Acceleration3D = true;
            DisplayServer.WindowSetSize(new Vector2I(_wide ? 1280 : 800, _wide ? 720 : 600)); WidescreenLayout.ApplyDisplayMode(_wide, false); await Frames(4);
            var visible = GetViewport().GetVisibleRect().Size;
            Check("real window (not headless)", DisplayServer.GetName() != "headless", "display=" + DisplayServer.GetName());
            Check("window visible size", _wide ? MathF.Abs(visible.X - 1066.667f) < 2f && MathF.Abs(visible.Y - 600f) < 1f : MathF.Abs(visible.X - 800f) < 1f && MathF.Abs(visible.Y - 600f) < 1f, $"visible={visible.X}x{visible.Y} window={DisplayServer.WindowGetSize()}");
            var data = GameDataLoader.LoadEmbedded(); var catalog = ActorCatalog.LoadEmbedded();
            var d51 = data.GetLevel(41).Definition; var d52 = data.GetLevel(42).Definition;
            Check("5-2 data v3 roof5 playable0..4 chooser10 required6 pool34 ends FLOWER_POT cap levelScene",
                d52.SchemaVersion == 3 && d52.Capabilities?.LevelScene == true && d52.Index == 42 && d52.Terrain.Kind == "roof" && d52.Terrain.Rows == 5 && d52.Terrain.PlayableRows.SequenceEqual(new[] { 0, 1, 2, 3, 4 }) && d52.SeedBank.Mode == "chooser" && d52.SeedBank.Capacity == 10 && d52.SeedBank.Chooser is { Required: 6 } ch && ch.Pool.Count == 34 && ch.Pool.Take(33).SequenceEqual(d51.SeedBank.Chooser!.Pool) && ch.Pool[^1] == "FLOWER_POT",
                $"schema={d52.SchemaVersion} cap={d52.Capabilities?.LevelScene} index={d52.Index} terrain={d52.Terrain.Kind}/{d52.Terrain.Rows} playable=[{string.Join(",", d52.Terrain.PlayableRows)}] pool={d52.SeedBank.Chooser?.Pool.Count}");
            Check("5-2 allowed5, 20 waves flags9/19 no forced intro zombie, reward KERNEL_PULT next5-3", d52.AllowedZombies.SequenceEqual(new[] { "ZOMBIE", "CONEHEAD_ZOMBIE", "POLE_VAULTING_ZOMBIE", "BUCKETHEAD_ZOMBIE", "BUNGEE_ZOMBIE" }) && d52.Waves.Count == 20 && d52.Waves.Points.FlagWaves.SequenceEqual(new[] { 9, 19 }) && d52.Waves.Points.Budgets.Count == 20 && d52.Waves.Points.Budgets.All(b => string.IsNullOrEmpty(b.IntroZombie)) && d52.Reward.Seeds.SequenceEqual(new[] { "KERNEL_PULT" }) && d52.NextLevel == "5-3",
                $"allowed=[{string.Join(",", d52.AllowedZombies)}] waves={d52.Waves.Count} flags=[{string.Join(",", d52.Waves.Points.FlagWaves)}] budgets={d52.Waves.Points.Budgets.Count} intros={d52.Waves.Points.Budgets.Count(b => !string.IsNullOrEmpty(b.IntroZombie))} reward=[{string.Join(",", d52.Reward.Seeds)}] next={d52.NextLevel}");
            var intro52 = d52.Intro; var street52 = intro52?.StreetZombies;
            Check("R94 DATA-F1 5-2 full roof intro:8380/5kf/house PLAYERS_ROOF/street5types/capacity10/chooseyourseeds/no Dave; roof music bg5 slots6", intro52 is { DurationTicks: 8380 } && intro52.Camera.Keyframes.Count == 5 && intro52.Camera.Keyframes[^1].Tick == 6000 && intro52.HouseLabel?.TextKey == "PLAYERS_ROOF" && street52 is not null && street52.Types.SequenceEqual(new[] { "Z_01", "Z_02", "Z_05", "Z_03", "Z_21" }) && street52.Capacity == 10 && intro52.Music?.Track == "chooseyourseeds" && d52.Dave is null && d52.Music.Track == "grazetheroof" && Math.Abs((double)d52.Music.LoopOffsetSeconds - 3.999637188208617) < 0.00001 && d52.Background.Texture == "background5.jpg" && d52.Presentation.Background == "background5.jpg" && d52.Presentation.SeedBankSlots == 6 && d52.Presentation.BackgroundOffsetX == -220 && d52.Lawn?.MowerEntryTicks == 550 && d52.ReadySetPlant is { Enabled: true, DurationTicks: 1830 } && d52.FirstCountdownReplay == 1800 && FlowerPotRules.PreplacedRoofCells(42).Length == 20,
                $"intro={(intro52 is not null)} dur={intro52?.DurationTicks} keys={intro52?.Camera.Keyframes.Count} house={intro52?.HouseLabel?.TextKey} types=[{string.Join(",", street52?.Types ?? new List<string>())}] capacity={street52?.Capacity} previewMusic={intro52?.Music?.Track} dave={d52.Dave?.Variants.Count} music={d52.Music.Track}/{d52.Music.LoopOffsetSeconds} bg={d52.Background.Texture}/{d52.Background.OffsetX} slots={d52.Presentation.SeedBankSlots} wavesPots={FlowerPotRules.PreplacedRoofCells(42).Length}");
            var impl5 = data.Levels.Where(l => l.Definition.Area == 5 && LevelSceneRoute.IsImplemented(l.Definition, data)).Select(l => l.Id).ToList();
            Check("M3 regression: 5-1+5-2+5-3 routed among5x; 5-4..5-9 pending v2; 5-10 cap false; 5-1 pool33 no pot/next5-2 unchanged", impl5.SequenceEqual(new[] { "5-1", "5-2", "5-3" }) && LevelSceneRoute.IsImplemented("5-3", data) && !LevelSceneRoute.IsImplemented("5-10", data) && d51.SchemaVersion == 3 && d51.SeedBank.Chooser!.Pool.Count == 33 && !d51.SeedBank.Chooser.Pool.Contains("FLOWER_POT") && d51.NextLevel == "5-2" && d51.Intro is not null && d51.Music.Track == "grazetheroof" && LevelSceneRoute.IsImplemented("4-10", data), $"impl5=[{string.Join(",", impl5)}] impl53={LevelSceneRoute.IsImplemented("5-3", data)} impl510={LevelSceneRoute.IsImplemented("5-10", data)}");
            Check("advisor roof flags source: no pot except FLOWER_POT; Torchwood recommended but roof auto-weight0", SeedChooserAdvisor.NotRecommendedForLevel(d52, "FLOWER_POT") == SeedRecommendationFlags.None && SeedChooserAdvisor.NotRecommendedForLevel(d52, "PUFF_SHROOM") == SeedRecommendationFlags.Nocturnal && SeedChooserAdvisor.NotRecommendedForLevel(d52, "PLANTERN") == SeedRecommendationFlags.NeedsFog && SeedChooserAdvisor.NotRecommendedForLevel(d52, "SPIKEWEED") == SeedRecommendationFlags.OnRoof && SeedChooserAdvisor.NotRecommendedForLevel(d52, "LILY_PAD") == SeedRecommendationFlags.NeedsPool && SeedChooserAdvisor.CrazyDaveSeedWeights(d52, data)["TORCHWOOD"] == 0);
            Check("P_34 FLOWER_POT implemented; P_35 KERNEL_PULT implemented in W5 M3", catalog.Get("P_34").Status == ActorImplementationStatus.Implemented && catalog.Get("P_35").Status == ActorImplementationStatus.Implemented);

            // ---------- fresh 5-2: full roof intro → chooser; real warning/repick/FLOWER_POT buy/plant ----------
            var freshProfile = WriteProfile("W5M2Fresh", 42, false); OS.SetEnvironment("PVZ_PROFILE_PATH", freshProfile); var before = UserProfileStore.LoadOrCreate();
            Check("fresh pre-5-2 profile Level42 unlocks34 incl FLOWER_POT not finished", before.Level == 42 && !before.AdventureFinished && before.Unlocks.Contains("FLOWER_POT", StringComparer.OrdinalIgnoreCase));
            var packed = GD.Load<PackedScene>("res://src/Scenes/LevelScene.tscn") ?? throw new Exception("LevelScene missing");
            var scene = packed.Instantiate<LevelScene>(); SetFldReal(scene, "_levelId", "5-2"); SetFldReal(scene, "_seed", Seed); AddChild(scene); await Frames(4);
            var rt = Fld<LevelRuntime>(scene, "_runtime");
            Check("R94 DATA-F1 fresh5-2 real boot: Phase Intro (not Chooser), IntroEnd6000 no Dave, roof streetSlots+preview actors+houseLabel, pool34/req6, battle0/pots0",
                rt.Phase == LevelPhase.Intro && rt.IntroEndTick == 6000 && rt.DaveShiftTicks == 0 && rt.Definition.Intro is not null && rt.StreetSlots.Count > 0 && rt.PreviewHandles.Count > 0 && !string.IsNullOrWhiteSpace(rt.HouseLabel) && rt.ChooserEnabled && rt.ChooserPoolSeedIds.Count == 34 && rt.ChooserRequiredCount == 6 && rt.BattleTick == 0 && rt.RoofFlowerPotsPlaced == 0,
                $"phase={rt.Phase} introEnd={rt.IntroEndTick} daveShift={rt.DaveShiftTicks} streetSlots={rt.StreetSlots.Count} previewHandles={rt.PreviewHandles.Count} house='{rt.HouseLabel}' pool={rt.ChooserPoolSeedIds.Count} req={rt.ChooserRequiredCount} battleTick={rt.BattleTick} pots={rt.RoofFlowerPotsPlaced}");
            await Shot("00_intro_roof_street_preview");
            await AdvanceIntroToChooser(scene, rt);
            Check("R94 full 5-2 intro naturally reaches Interactive Chooser pool34 (house label/preview were live before chooser)", rt.Phase == LevelPhase.Chooser && ChooserPhase(scene) == "Interactive" && ChooserSeeds(scene).Count == 34 && SeedState(SeedById(scene, "FLOWER_POT")) == "InChooser" && Fld<int>(SeedById(scene, "FLOWER_POT"), "SeedIndex") == 33, $"phase={rt.Phase} introEnd={rt.IntroEndTick} ui={ChooserPhase(scene)} seeds={ChooserSeeds(scene).Count} potState={SeedState(SeedById(scene, "FLOWER_POT"))}");
            await Shot("01_chooser34_flowerpot");
            await HoverSeed(scene, "PUFF_SHROOM"); var puffWarn = Fld<string>(scene, "_chooserLastTooltipWarningKey"); var puffRect = Fld<Rect2>(scene, "_chooserLastTooltipRect"); var puffText = Fld<string>(scene, "_chooserLastTooltipWarningText");
            Check("R94 VIS-01/MECH-01 EN hover PUFF => real 'Nocturnal - sleeps during day', no raw key; warning tooltip height50 (TINYBOLD warning ascent9+2)", puffWarn == "NOCTURNAL_WARNING" && puffText == "Nocturnal - sleeps during day" && MathF.Abs(puffRect.Size.Y - 50f) < 0.01f, $"warning={puffWarn} text='{puffText}' rect={puffRect.Size}");
            await Shot("02_tooltip_puff_nocturnal_warning");
            await HoverSeed(scene, "SPIKEWEED"); var spWarn = Fld<string>(scene, "_chooserLastTooltipWarningKey"); var spText = Fld<string>(scene, "_chooserLastTooltipWarningText");
            Check("R94 VIS-01 EN hover SPIKEWEED => 'Not recommended for level' (not raw key)", spWarn == "NOT_RECOMMENDED_FOR_LEVEL" && spText == "Not recommended for level", $"warning={spWarn} text='{spText}'");
            await HoverSeed(scene, "FLOWER_POT"); var potWarn = Fld<string>(scene, "_chooserLastTooltipWarningKey"); var potRect = Fld<Rect2>(scene, "_chooserLastTooltipRect");
            Check("real hover FLOWER_POT on roof => recommended (empty warning), tooltip remains39px", potWarn.Length == 0 && potRect.Size.X > 0 && MathF.Abs(potRect.Size.Y - 39f) < 0.01f, $"warning={potWarn} rect={potRect.Size}");
            await Shot("03_tooltip_flowerpot_recommended");

            // R95: pick six with NO sun producer and NO FLOWER_POT to exercise TWO source warnings in sequence.
            foreach (var id in new[] { "PEASHOOTER", "WALL_NUT", "CABBAGE_PULT", "SNOW_PEA", "CHERRY_BOMB", "SQUASH" }) await PickSeedUi(scene, id);
            var noSunNoPotSel = Selection(scene).ToList();
            Check("R95 fresh real pointer picks6 no-sun/no-pot -> bank6/6 ready", BankCount(scene) == 6 && noSunNoPotSel.Count == 6 && !noSunNoPotSel.Contains("SUNFLOWER") && !noSunNoPotSel.Contains("FLOWER_POT") && !noSunNoPotSel.Contains("SUN_SHROOM") && !noSunNoPotSel.Contains("TWIN_SUNFLOWER"), $"bank={BankCount(scene)} selected=[{string.Join(",", noSunNoPotSel)}]");
            var startCue0 = rt.Audio.CueLog.Count; var startCenter = (Vector2)Call(scene, "ChooserStartCenterForTest")!;
            Call(scene, "HandleChooserPointerDown", startCenter); await Frames(1); var startCueDown = rt.Audio.CueLog.Count;
            Check("R98 AUDIO-01 Start pointer-down plays exactly original source SOUND_TAP once (sfx:tap.ogg), no warning yet", startCueDown == startCue0 + 1 && rt.Audio.CueLog[startCue0] == "sfx:tap.ogg" && Fld<string>(scene, "_chooserWarningKey").Length == 0, $"cues {startCue0}→{startCueDown} new=[{string.Join(",", rt.Audio.CueLog.Skip(startCue0))}] key='{Fld<string>(scene, "_chooserWarningKey")}'");
            Call(scene, "HandleChooserPointerUp", startCenter); await Frames(1); var startCueUp = rt.Audio.CueLog.Count; var locEn = Fld<LevelLocalization>(scene, "_loc"); var sunWarn = Fld<string>(scene, "_chooserWarningKey"); var sunMsg = Fld<string>(scene, "_chooserWarningMessageText"); var freshQueueCount = ((ICollection)Priv(scene, "_chooserWarningQueue")!).Count;
            Check("R98 W5M2R5-AUDIO-01 Start up→SUN warning appears with NO new cue/no buzzer: CueLog down→up unchanged after single tap; SUN/queue2/key official EN/Interactive/unconfirmed", startCueUp == startCueDown && !rt.Audio.CueLog.Skip(startCueDown).Contains("sfx:buzzer.ogg") && sunWarn == "SEED_CHOOSER_SUN_WARNING" && sunMsg == "You haven't chosen any sun producing plants, are you sure you want to continue?" && freshQueueCount == 2 && rt.Phase == LevelPhase.Chooser && ChooserPhase(scene) == "Interactive" && rt.ChooserSelected.Count == 0, $"cues {startCue0}→{startCueDown}→{startCueUp} downNew=[{string.Join(",", rt.Audio.CueLog.Skip(startCue0).Take(startCueDown - startCue0))}] upNew=[{string.Join(",", rt.Audio.CueLog.Skip(startCueDown))}] key={sunWarn} queue={freshQueueCount} phase={rt.Phase} ui={ChooserPhase(scene)}");
            Check("R95 R2-DATA-F1 fresh Start no-sun/no-pot => first SUN warning official EN, queue has2 ordered warnings; phase Chooser/Interactive/unconfirmed", sunWarn == "SEED_CHOOSER_SUN_WARNING" && sunMsg == "You haven't chosen any sun producing plants, are you sure you want to continue?" && freshQueueCount == 2 && rt.Phase == LevelPhase.Chooser && ChooserPhase(scene) == "Interactive" && rt.ChooserSelected.Count == 0, $"key={sunWarn} text='{sunMsg}' queue={freshQueueCount} phase={rt.Phase} ui={ChooserPhase(scene)}");
            await Shot("04a_start_sun_warning_modal");
            var sunLineCount = Fld<int>(scene, "_chooserLastWarningLineCount"); var sunMaxLineWidth = Fld<float>(scene, "_chooserLastWarningMaxLineWidth");
            Check("R95 modal long official SUN sentence wraps inside420px body (not clipped; >=2 lines)", sunLineCount >= 2 && sunMaxLineWidth <= 420.01f, $"lines={sunLineCount} maxLineWidth={sunMaxLineWidth}");
            var r121Dialog = Fld<Rect2>(scene, "_chooserWarningDialogRect"); var r121Yes = (Rect2)Call(scene, "ChooserWarningYesRect")!; var r121No = (Rect2)Call(scene, "ChooserWarningNoRect")!;
            var r121CenterOk = (int)r121Dialog.Position.X == (800 - (int)r121Dialog.Size.X) / 2 && (int)r121Dialog.Position.Y == (600 - (int)r121Dialog.Size.Y) / 2;
            var r121TilesOk = r121Dialog.Size.X >= 413f && ((int)r121Dialog.Size.X - 320) % 93 == 0 && r121Dialog.Size.Y >= 254f && ((int)r121Dialog.Size.Y - 254) % 54 == 0;
            var r121ButtonsOk = r121Yes.Size.Y == 46f && r121No.Size.Y == 46f && r121Yes.Position.X < r121No.Position.X && r121No.Position.X + r121No.Size.X <= r121Dialog.Position.X + r121Dialog.Size.X && r121Yes.Position.Y >= r121Dialog.Position.Y + 45f && r121No.Position.X >= r121Dialog.Position.X;
            var r121EnFonts = Fld<string>(scene, "_chooserWarningTitleFontName") == "DwarvenTodcraft24" && Fld<string>(scene, "_chooserWarningBodyFontName") == "DwarvenTodcraft15";
            var r121Frame = Fld<string>(scene, "_chooserWarningFrameArt");
            var r121WrapOk = sunLineCount == Fld<int>(scene, "_chooserLastWarningLineCount") && sunMaxLineWidth <= r121Dialog.Size.X - 86f + 0.01f;
            var r122SunBlock = Fld<float>(scene, "_chooserLastWarningBodyBlockHeight"); var r122SunBodyCx = Fld<float>(scene, "_chooserLastWarningBodyCenterX"); var r122SunCxOk = MathF.Abs(r122SunBodyCx - (r121Dialog.Position.X + r121Dialog.Size.X * 0.5f - 5f)) < 0.01f;
            Check("R121 EN chooser warning native LawnDialog: auto-sized centered rect from insets/header/body/tiles (93x54, min320/254), 46-high stone YES left/Re-pick right inside frame; DwarvenTodcraft24 gold header + DwarvenTodcraft15 body; frame uses 13 dialog_* tiles + dialog_header (no brown/dim hand-draw)", r121CenterOk && r121TilesOk && r121ButtonsOk && r121EnFonts && r121WrapOk && MathF.Abs(r122SunBlock - 72f) < 0.01f && r122SunCxOk && r121Dialog.Position == new Vector2(193f, 146f) && r121Dialog.Size == new Vector2(413f, 308f) && r121Frame.Contains("dialog_topleft") && r121Frame.Contains("dialog_bottomright") && r121Frame.Contains("dialog_header"), $"dialog=({r121Dialog.Position.X},{r121Dialog.Position.Y},{r121Dialog.Size.X}x{r121Dialog.Size.Y}) yes=({r121Yes.Position.X},{r121Yes.Position.Y},{r121Yes.Size.X}x{r121Yes.Size.Y}) no=({r121No.Position.X},{r121No.Position.Y},{r121No.Size.X}x{r121No.Size.Y}) center={r121CenterOk} tiles={r121TilesOk} buttons={r121ButtonsOk} fonts={Fld<string>(scene, "_chooserWarningTitleFontName")}/{Fld<string>(scene, "_chooserWarningBodyFontName")} wrap={r121WrapOk} maxLine={sunMaxLineWidth} block={r122SunBlock} bodyCx={r122SunBodyCx} cxOk={r122SunCxOk} frame={r121Frame}");
            var yesCenterFresh = ((Rect2)Call(scene, "ChooserWarningYesRect")!).GetCenter();
            // R97 AUDIO-01: press on YES then release OUTSIDE cancels (LawnDialog MouseUp still-over rule), one gravebutton on down only.
            var cueLeave0 = rt.Audio.CueLog.Count;
            Call(scene, "HandleChooserPointerDown", yesCenterFresh); await Frames(1);
            var pressedAfterDown = Fld<object>(scene, "_chooserPressedButton").ToString(); var cueLeave1 = rt.Audio.CueLog.Count;
            Check("R97 AUDIO-01 pointer-down YES on SUN warning: plays exactly one gravebutton.ogg (not tap), holds WarningYes; warning still SUN/index0 not yet accepted", pressedAfterDown == "WarningYes" && cueLeave1 == cueLeave0 + 1 && rt.Audio.CueLog[cueLeave0] == "sfx:gravebutton.ogg" && Fld<string>(scene, "_chooserWarningKey") == "SEED_CHOOSER_SUN_WARNING" && Fld<int>(scene, "_chooserWarningIndex") == 0 && rt.ChooserSelected.Count == 0, $"pressed={pressedAfterDown} cues={cueLeave0}→{cueLeave1} new={(cueLeave1 > cueLeave0 ? rt.Audio.CueLog[cueLeave0] : "none")} key={Fld<string>(scene, "_chooserWarningKey")}");
            Call(scene, "HandleChooserPointerUp", new Vector2(yesCenterFresh.X, yesCenterFresh.Y + 100f)); await Frames(1);
            Check("R97 AUDIO-01 pointer-down YES then release outside: cancels pressed state, NO accept/repick, SUN warning remains index0, no extra cue", Fld<object>(scene, "_chooserPressedButton").ToString() == "None" && rt.Audio.CueLog.Count == cueLeave1 && Fld<string>(scene, "_chooserWarningKey") == "SEED_CHOOSER_SUN_WARNING" && Fld<int>(scene, "_chooserWarningIndex") == 0 && rt.ChooserSelected.Count == 0, $"pressed={Fld<object>(scene, "_chooserPressedButton")} cues={cueLeave1}→{rt.Audio.CueLog.Count} key={Fld<string>(scene, "_chooserWarningKey")}");
            var cueYes0 = rt.Audio.CueLog.Count;
            Call(scene, "HandleChooserPointerDown", yesCenterFresh); await Frames(1); var cueYesDown = rt.Audio.CueLog.Count; var keyStillSun = Fld<string>(scene, "_chooserWarningKey"); var idxStillSun = Fld<int>(scene, "_chooserWarningIndex");
            Check("R97 AUDIO-01 real click YES SUN: only MouseDown plays gravebutton.ogg once; while held warning still SUN index0", cueYesDown == cueYes0 + 1 && rt.Audio.CueLog[cueYes0] == "sfx:gravebutton.ogg" && keyStillSun == "SEED_CHOOSER_SUN_WARNING" && idxStillSun == 0, $"cues={cueYes0}→{cueYesDown} new={(cueYesDown > cueYes0 ? rt.Audio.CueLog[cueYes0] : "none")} key={keyStillSun} index={idxStillSun}");
            Call(scene, "HandleChooserPointerUp", yesCenterFresh); await Frames(1); var cueYesUp = rt.Audio.CueLog.Count; var roofWarn = Fld<string>(scene, "_chooserWarningKey"); var roofMsg = Fld<string>(scene, "_chooserWarningMessageText"); var warningIndexAfterSunYes = Fld<int>(scene, "_chooserWarningIndex");
            Check("R95 R2-DATA-F1 fresh SUN YES→ROOF second warning; R97 AUDIO-01 MouseUp adds no extra cue (still exactly one gravebutton since down) and does not play tap; phase stays Chooser/Interactive/unconfirmed same6", roofWarn == "SEED_CHOOSER_ROOF_WARNING" && roofMsg == "Are you sure want to play this level without flower pots?" && warningIndexAfterSunYes == 1 && locEn.Text("DIALOG_WARNING", string.Empty) == "Warning" && locEn.Text("DIALOG_BUTTON_YES", string.Empty) == "YES" && locEn.Text("REPICK_BUTTON", string.Empty) == "Re-pick" && rt.Phase == LevelPhase.Chooser && ChooserPhase(scene) == "Interactive" && Selection(scene).SequenceEqual(noSunNoPotSel) && rt.ChooserSelected.Count == 0 && cueYesUp == cueYesDown && rt.Audio.CueLog.Count(c => c == "sfx:gravebutton.ogg") >= 2 && !rt.Audio.CueLog.Skip(cueYes0).Take(cueYesUp - cueYes0).Contains("sfx:tap.ogg"), $"warningKey={roofWarn} text='{roofMsg}' index={warningIndexAfterSunYes} phase={rt.Phase} ui={ChooserPhase(scene)} confirmed={rt.ChooserSelected.Count} cues={cueYes0}→{cueYesDown}→{cueYesUp} new=[{string.Join(",", rt.Audio.CueLog.Skip(cueYes0))}]");
            await Shot("04b_roof_after_sun_yes");
            var r122RoofDialog = Fld<Rect2>(scene, "_chooserWarningDialogRect"); var r122RoofYes = (Rect2)Call(scene, "ChooserWarningYesRect")!; var r122RoofNo = (Rect2)Call(scene, "ChooserWarningNoRect")!;
            var r122RoofLines = Fld<int>(scene, "_chooserLastWarningLineCount"); var r122RoofBlock = Fld<float>(scene, "_chooserLastWarningBodyBlockHeight"); var r122RoofBodyCx = Fld<float>(scene, "_chooserLastWarningBodyCenterX");
            var r122RoofCxOk = MathF.Abs(r122RoofBodyCx - (r122RoofDialog.Position.X + r122RoofDialog.Size.X * 0.5f - 5f)) < 0.01f;
            Check("R122 EN ROOF 2-line source GetWordWrappedHeight: block=(n-1)*24+height24-ascentPadding0=48 (not30); dialog auto-size now413x308@(193,146), YES/Re-pick @ y374 163x46 (were254@y347); SUN3行block72 and body rect center dialog-5; CN ROOF stays254", r122RoofLines == 2 && MathF.Abs(r122RoofBlock - 48f) < 0.01f && r122RoofCxOk && r122RoofDialog.Position == new Vector2(193f, 146f) && r122RoofDialog.Size == new Vector2(413f, 308f) && r122RoofYes.Position == new Vector2(224f, 374f) && r122RoofYes.Size == new Vector2(163f, 46f) && r122RoofNo.Position == new Vector2(400f, 374f) && r122RoofNo.Size == new Vector2(163f, 46f), $"lines={r122RoofLines} block={r122RoofBlock} bodyCx={r122RoofBodyCx}/dialogCx-5={r122RoofDialog.Position.X + r122RoofDialog.Size.X * 0.5f - 5f} dialog={r122RoofDialog} yes={r122RoofYes} no={r122RoofNo} sunBlock={r122SunBlock} sunBodyCx={r122SunBodyCx}");
            var noCenter = ((Rect2)Call(scene, "ChooserWarningNoRect")!).GetCenter();
            var cueNo0 = rt.Audio.CueLog.Count;
            Call(scene, "HandleChooserPointerDown", noCenter); await Frames(1); var cueNoDown = rt.Audio.CueLog.Count; var keyHeldNo = Fld<string>(scene, "_chooserWarningKey");
            Check("R97 AUDIO-01 pointer-down Re-pick: plays exactly one gravebutton.ogg, not tap; warning remains ROOF until MouseUp", cueNoDown == cueNo0 + 1 && rt.Audio.CueLog[cueNo0] == "sfx:gravebutton.ogg" && keyHeldNo == "SEED_CHOOSER_ROOF_WARNING" && Fld<string>(scene, "_chooserWarningMessageText").Length > 0, $"cues={cueNo0}→{cueNoDown} new={(cueNoDown > cueNo0 ? rt.Audio.CueLog[cueNo0] : "none")} key={keyHeldNo}");
            Call(scene, "HandleChooserPointerUp", noCenter); await Frames(1); var cueNoUp = rt.Audio.CueLog.Count;
            Check("R95 ROOF Repick MouseUp still over button: dismisses queue, return Interactive chooser same6/unconfirmed; R97 MouseUp adds no cue/no tap", Fld<string>(scene, "_chooserWarningKey").Length == 0 && Fld<string>(scene, "_chooserWarningMessageText").Length == 0 && rt.Phase == LevelPhase.Chooser && ChooserPhase(scene) == "Interactive" && Selection(scene).Count == 6 && rt.ChooserSelected.Count == 0 && cueNoUp == cueNoDown, $"key='{Fld<string>(scene, "_chooserWarningKey")}' phase={rt.Phase} ui={ChooserPhase(scene)} selected={Selection(scene).Count} cues={cueNo0}→{cueNoDown}→{cueNoUp} new=[{string.Join(",", rt.Audio.CueLog.Skip(cueNo0))}]");
            // Cancel SNOW_PEA and SQUASH, then pick FLOWER_POT and SUNFLOWER so the final Start has no warning.
            var snowSeed = SeedById(scene, "SNOW_PEA"); var sx = Fld<int>(snowSeed, "X"); var sy = Fld<int>(snowSeed, "Y");
            Call(scene, "HandleChooserPointerDown", new Vector2(sx + 25f, sy + 35f)); await AdvanceChooser(scene);
            Check("real bank click cancels SNOW_PEA -> bank5/6, FLOWER_POT still InChooser", BankCount(scene) == 5 && SeedState(SeedById(scene, "SNOW_PEA")) == "InChooser" && SeedState(SeedById(scene, "FLOWER_POT")) == "InChooser", $"bank={BankCount(scene)} snow={SeedState(SeedById(scene, "SNOW_PEA"))}");
            var squashSeed = SeedById(scene, "SQUASH"); var qx = Fld<int>(squashSeed, "X"); var qy = Fld<int>(squashSeed, "Y");
            Call(scene, "HandleChooserPointerDown", new Vector2(qx + 25f, qy + 35f)); await AdvanceChooser(scene);
            Check("real bank click cancels SQUASH -> bank4/6, SUNFLOWER/FLOWER_POT still InChooser", BankCount(scene) == 4 && SeedState(SeedById(scene, "SQUASH")) == "InChooser" && SeedState(SeedById(scene, "SUNFLOWER")) == "InChooser" && SeedState(SeedById(scene, "FLOWER_POT")) == "InChooser", $"bank={BankCount(scene)} squash={SeedState(SeedById(scene, "SQUASH"))}");
            await PickSeedUi(scene, "FLOWER_POT"); await PickSeedUi(scene, "SUNFLOWER"); var potSel = Selection(scene).ToList();
            Check("real pointer pick FLOWER_POT + SUNFLOWER => bank6/6 InBank, selection includes FLOWER_POT & a sun producer (no warnings remain)", BankCount(scene) == 6 && SeedState(SeedById(scene, "FLOWER_POT")) == "InBank" && SeedState(SeedById(scene, "SUNFLOWER")) == "InBank" && potSel.Contains("FLOWER_POT") && potSel.Contains("SUNFLOWER") && potSel.Count == 6, $"bank={BankCount(scene)} state={SeedState(SeedById(scene, "FLOWER_POT"))} selected=[{string.Join(",", potSel)}]");
            await Shot("05_chooser_selected_flowerpot");
            await ClickStart(scene);
            Check("real Start with FLOWER_POT => no warning, confirms chooser, leaves Chooser toward LawnLay/Ready, selected stored", Fld<string>(scene, "_chooserWarningKey").Length == 0 && rt.Phase is LevelPhase.LawnLay or LevelPhase.ReadySetPlant && rt.ChooserSelected.SequenceEqual(potSel), $"warning='{Fld<string>(scene, "_chooserWarningKey")}' phase={rt.Phase} confirmed=[{string.Join(",", rt.ChooserSelected)}]");
            await AdvanceChooser(scene, 120); // let the real chooser slide-out finish before advancing the hidden no-intro timeline
            var guard = 0; while (rt.Phase != LevelPhase.Battle && guard++ < 100000) rt.SeekTo(rt.TimelineTick + 1);
            await Frames(3);
            Check("no-intro5-2 natural ready → Battle; battle music grazettheroof; exact20 preplaced pots on4 columns", rt.Phase == LevelPhase.Battle && rt.BattleTick >= 1 && rt.Audio.LastMusicTrack == "grazetheroof" && rt.RoofFlowerPotsPlaced == 20, $"phase={rt.Phase} battleTick={rt.BattleTick} pots={rt.RoofFlowerPotsPlaced} music={rt.Audio.LastMusicTrack} guard={guard}");
            var combat = (IActorCombatBridge)rt.Bridge; var snap = combat.SnapshotActors();
            var pots = snap.Where(s => s.IsPlant && s.IsAlive && s.ActorId == "P_34").ToList();
            var cellsOk = pots.Count == 20 && Enumerable.Range(0, 4).All(col => Enumerable.Range(0, 5).All(row => pots.Any(p => p.Row == row && MathF.Abs(p.X - (40f + col * 80f)) < 0.6f && MathF.Abs(p.Y - BoardGeometry.GridToPixelY(col, row, TerrainKind.Roof)) < 0.6f && p.IsBasePlant)));
            Check("20 real FLOWER_POTs only at roof cols0..3 rows0..4 with slope Y/base layer; none in cols4..8 before buy", cellsOk && pots.All(p => p.X < 360f), $"pots={pots.Count} base={pots.Count(p => p.IsBasePlant)} maxX={(pots.Count > 0 ? pots.Max(p => p.X) : -1)} cellsOk={cellsOk} first={(pots.Count > 0 ? pots[0].X + "," + pots[0].Y : "none")}");
            await Frames(2); await Shot("06_battle_20_pots");
            var potSlot = rt.BattleCards.Select((c, i) => (c, i)).FirstOrDefault(t => t.c.SeedId == "FLOWER_POT");
            var potSlotIndex = potSlot.c is null ? -1 : potSlot.i; var cabbageSlot = rt.BattleCards.Select((c, i) => (c, i)).FirstOrDefault(t => t.c.SeedId == "CABBAGE_PULT"); var cabbageSlotIndex = cabbageSlot.c is null ? -1 : cabbageSlot.i;
            Check("selected cards include FLOWER_POT/Cabbage; FLOWER_POT card cost25; starting sun50 enough to buy it", potSlotIndex >= 0 && cabbageSlotIndex >= 0 && rt.BattleCards.Any(c => c.SeedId == "FLOWER_POT" && c.Cost == 25) && rt.Sun == 50 && rt.SpendableSun == 50, $"cards=[{string.Join(",", rt.BattleCards.Select(c => c.SeedId + ":" + c.Cost))}] sun={rt.Sun} spend={rt.SpendableSun} potSlot={potSlotIndex} cabbageSlot={cabbageSlotIndex}");
            SetFldReal(rt, "_battleSun", 500); rt.BattleCards[cabbageSlotIndex].CooldownTicks = 0;
            var bareSelected = rt.SelectBattleCard(cabbageSlotIndex); var bareCan = rt.CanPlantSelectedAt(4, 2); var bareReject = bareSelected && !bareCan && !rt.TryPlantSelected(4, 2);
            SetFldReal(rt, "_battleSun", 50); // restore the real5-2 starting sun before testing the actual Flower Pot purchase
            Check("roof empty col4 has no preplaced pot: Cabbage cannot plant bare there (rejected)", bareReject && rt.Sun == 50, $"select={Fld<int>(rt, "_selectedCard")} can={bareCan} sun={rt.Sun}");
            var potSelected = rt.SelectBattleCard(potSlotIndex); var potCan = rt.CanPlantSelectedAt(4, 2); var potPlanted = potSelected && rt.TryPlantSelected(4, 2); var afterPot = combat.SnapshotActors();
            var boughtPot = afterPot.FirstOrDefault(s => s.IsPlant && s.IsAlive && s.ActorId == "P_34" && s.Row == 2 && MathF.Abs(s.X - 360f) < 0.6f);
            Check("buy+plant real FLOWER_POT card on empty roof (4,2): succeeds, creates base P_34 at x360 with slope Y, spends25 from starting sun50→25", potSelected && potCan && potPlanted && boughtPot.ActorId == "P_34" && boughtPot.IsBasePlant && MathF.Abs(boughtPot.Y - BoardGeometry.GridToPixelY(4, 2, TerrainKind.Roof)) < 0.6f && rt.Sun == 25, $"selected={potSelected} can={potCan} planted={potPlanted} id={boughtPot.ActorId} x={boughtPot.X} y={boughtPot.Y} base={boughtPot.IsBasePlant} sun={rt.Sun}");
            SetFldReal(rt, "_battleSun", 500); rt.BattleCards[cabbageSlotIndex].CooldownTicks = 0; var topSelected = rt.SelectBattleCard(cabbageSlotIndex); var topCan = rt.CanPlantSelectedAt(4, 2); var topPlanted = topSelected && rt.TryPlantSelected(4, 2); var afterTop = combat.SnapshotActors();
            var topCabbage = afterTop.FirstOrDefault(s => s.IsPlant && s.IsAlive && s.ActorId == "P_33" && s.Row == 2 && MathF.Abs(s.X - 360f) < 0.6f); var potStill = afterTop.Any(s => s.IsPlant && s.IsAlive && s.ActorId == "P_34" && s.Row == 2 && MathF.Abs(s.X - 360f) < 0.6f);
            Check("FLOWER_POT just bought is usable as host: Cabbage plants atop at same (4,2), pot stays alive/base; now top layer", topSelected && topCan && topPlanted && topCabbage.ActorId == "P_33" && !topCabbage.IsBasePlant && potStill, $"selected={topSelected} can={topCan} planted={topPlanted} cabbage={topCabbage.ActorId}/{topCabbage.X},{topCabbage.Y} base={topCabbage.IsBasePlant} potAlive={potStill} sunLeft={rt.Sun}");
            await Frames(2); await Shot("07_bought_pot_with_cabbage");
            scene.QueueFree(); await Frames(3);

            // ---------- R96 W5M2R3-MECH-01: real Input.ParseInputEvent keyboard lawn dialog keys ----------
            var keyProfile = WriteProfile("W5M2Keys", 42, false); OS.SetEnvironment("PVZ_PROFILE_PATH", keyProfile);
            var sceneK = packed.Instantiate<LevelScene>(); SetFldReal(sceneK, "_levelId", "5-2"); SetFldReal(sceneK, "_seed", Seed + 1u); AddChild(sceneK); await Frames(4);
            var rtK = Fld<LevelRuntime>(sceneK, "_runtime"); await AdvanceIntroToChooser(sceneK, rtK);
            foreach (var id in new[] { "PEASHOOTER", "WALL_NUT", "CABBAGE_PULT", "SNOW_PEA", "CHERRY_BOMB", "SQUASH" }) await PickSeedUi(sceneK, id);
            await ClickStart(sceneK);
            Check("R96 keyboard setup: fresh no-sun/no-pot queue2 first SUN, Chooser/Interactive/unpaused", Fld<string>(sceneK, "_chooserWarningKey") == "SEED_CHOOSER_SUN_WARNING" && ((ICollection)Priv(sceneK, "_chooserWarningQueue")!).Count == 2 && rtK.Phase == LevelPhase.Chooser && ChooserPhase(sceneK) == "Interactive" && !Fld<bool>(sceneK, "_paused") && rtK.ChooserSelected.Count == 0, $"key={Fld<string>(sceneK, "_chooserWarningKey")} phase={rtK.Phase} ui={ChooserPhase(sceneK)} paused={Fld<bool>(sceneK, "_paused")}");
            var cueY0 = rtK.Audio.CueLog.Count; await SendEngineKey(Key.Y); var cueY1 = rtK.Audio.CueLog.Count;
            Check("R97 AUDIO-01 keyboard Y is silent (LawnDialog KeyDown→ButtonDepress no SFX): CueLog unchanged", cueY1 == cueY0, $"cues {cueY0}→{cueY1}");
            Check("R96 MECH-01 real Input Y on SUN warning = LawnDialog YES → ROOF index2/2; still Chooser/Interactive/unpaused/unconfirmed", Fld<string>(sceneK, "_chooserWarningKey") == "SEED_CHOOSER_ROOF_WARNING" && Fld<int>(sceneK, "_chooserWarningIndex") == 1 && rtK.Phase == LevelPhase.Chooser && ChooserPhase(sceneK) == "Interactive" && !Fld<bool>(sceneK, "_paused") && rtK.ChooserSelected.Count == 0 && Selection(sceneK).Count == 6, $"key={Fld<string>(sceneK, "_chooserWarningKey")} index={Fld<int>(sceneK, "_chooserWarningIndex")} phase={rtK.Phase} ui={ChooserPhase(sceneK)} paused={Fld<bool>(sceneK, "_paused")}");
            var cueN0 = rtK.Audio.CueLog.Count; await SendEngineKey(Key.N); var cueN1 = rtK.Audio.CueLog.Count;
            Check("R97 AUDIO-01 keyboard N is silent (LawnDialog KeyDown→ButtonDepress no SFX): CueLog unchanged", cueN1 == cueN0, $"cues {cueN0}→{cueN1}");
            Check("R96 MECH-01 real Input N = LawnDialog NO/Re-pick → clears warning/queue, same6, Interactive/Chooser/unpaused/unconfirmed", Fld<string>(sceneK, "_chooserWarningKey").Length == 0 && ((ICollection)Priv(sceneK, "_chooserWarningQueue")!).Count == 0 && rtK.Phase == LevelPhase.Chooser && ChooserPhase(sceneK) == "Interactive" && !Fld<bool>(sceneK, "_paused") && rtK.ChooserSelected.Count == 0 && Selection(sceneK).Count == 6, $"key='{Fld<string>(sceneK, "_chooserWarningKey")}' phase={rtK.Phase} ui={ChooserPhase(sceneK)} paused={Fld<bool>(sceneK, "_paused")}");
            await ClickStart(sceneK); var cueSpace0 = rtK.Audio.CueLog.Count; await SendEngineKey(Key.Space); var cueSpace1 = rtK.Audio.CueLog.Count;
            Check("R97 AUDIO-01 keyboard Space is silent (LawnDialog KeyDown→ButtonDepress no SFX): CueLog unchanged", cueSpace1 == cueSpace0, $"cues {cueSpace0}→{cueSpace1}");
            Check("R96 MECH-01 real Input Space = YES → SUN advances to ROOF index2/2, Chooser/Interactive/unconfirmed", Fld<string>(sceneK, "_chooserWarningKey") == "SEED_CHOOSER_ROOF_WARNING" && Fld<int>(sceneK, "_chooserWarningIndex") == 1 && rtK.Phase == LevelPhase.Chooser && ChooserPhase(sceneK) == "Interactive" && rtK.ChooserSelected.Count == 0, $"key={Fld<string>(sceneK, "_chooserWarningKey")} index={Fld<int>(sceneK, "_chooserWarningIndex")} phase={rtK.Phase} ui={ChooserPhase(sceneK)}");
            var cueEsc0 = rtK.Audio.CueLog.Count; await SendEngineKey(Key.Escape); var cueEsc1 = rtK.Audio.CueLog.Count;
            Check("R97 AUDIO-01 keyboard Esc is silent (LawnDialog KeyDown→ButtonDepress no SFX): CueLog unchanged", cueEsc1 == cueEsc0, $"cues {cueEsc0}→{cueEsc1}");
            Check("R96 MECH-01 real Input Esc = NO/Re-pick → clears warning/queue, returns Interactive/Chooser, does NOT open pause menu (paused=false), selection kept/unconfirmed", Fld<string>(sceneK, "_chooserWarningKey").Length == 0 && ((ICollection)Priv(sceneK, "_chooserWarningQueue")!).Count == 0 && rtK.Phase == LevelPhase.Chooser && ChooserPhase(sceneK) == "Interactive" && !Fld<bool>(sceneK, "_paused") && rtK.ChooserSelected.Count == 0 && Selection(sceneK).Count == 6, $"key='{Fld<string>(sceneK, "_chooserWarningKey")}' phase={rtK.Phase} ui={ChooserPhase(sceneK)} paused={Fld<bool>(sceneK, "_paused")} selected={Selection(sceneK).Count}");
            await ClickStart(sceneK); var cueEnter0 = rtK.Audio.CueLog.Count; await SendEngineKey(Key.Enter); var cueEnter1 = rtK.Audio.CueLog.Count;
            Check("R97 AUDIO-01 keyboard Enter(first) is silent (LawnDialog KeyDown→ButtonDepress no SFX): CueLog unchanged", cueEnter1 == cueEnter0, $"cues {cueEnter0}→{cueEnter1}");
            Check("R96 MECH-01 real Input Enter = YES → SUN advances to ROOF index2/2, still Interactive/Chooser/unconfirmed/paused=false", Fld<string>(sceneK, "_chooserWarningKey") == "SEED_CHOOSER_ROOF_WARNING" && Fld<int>(sceneK, "_chooserWarningIndex") == 1 && rtK.Phase == LevelPhase.Chooser && ChooserPhase(sceneK) == "Interactive" && !Fld<bool>(sceneK, "_paused") && rtK.ChooserSelected.Count == 0, $"key={Fld<string>(sceneK, "_chooserWarningKey")} index={Fld<int>(sceneK, "_chooserWarningIndex")} phase={rtK.Phase} ui={ChooserPhase(sceneK)}");
            var cueEnter2 = rtK.Audio.CueLog.Count; await SendEngineKey(Key.Enter); var cueEnter3 = rtK.Audio.CueLog.Count;
            Check("R97 AUDIO-01 keyboard Enter(final confirm) is silent: CueLog unchanged", cueEnter3 == cueEnter2, $"cues {cueEnter2}→{cueEnter3}");
            Check("R96 MECH-01 second real Enter on final ROOF warning → queue exhausted, confirms selected6, leaves Chooser to LawnLay/Ready", rtK.Phase is LevelPhase.LawnLay or LevelPhase.ReadySetPlant && rtK.ChooserSelected.Count == 6 && Fld<string>(sceneK, "_chooserWarningKey").Length == 0 && ((ICollection)Priv(sceneK, "_chooserWarningQueue")!).Count == 0, $"phase={rtK.Phase} selected=[{string.Join(",", rtK.ChooserSelected)}] key='{Fld<string>(sceneK, "_chooserWarningKey")}'");
            sceneK.QueueFree(); await Frames(2);

            // ---------- R96 scope rollback: W5 finished-adventure replay DISABLED; finished profile falls back to first-run ----------
            var replayProfile = WriteProfile("W5M2Replay", 42, true); OS.SetEnvironment("PVZ_PROFILE_PATH", replayProfile);
            var scene2 = packed.Instantiate<LevelScene>(); SetFldReal(scene2, "_levelId", "5-2"); SetFldReal(scene2, "_seed", Seed); AddChild(scene2); await Frames(4);
            var rt2 = Fld<LevelRuntime>(scene2, "_runtime");
            Check("R96 finished5-2 still boots full Intro (no Dave, street10/house live)", rt2.Phase == LevelPhase.Intro && rt2.IntroEndTick == 6000 && rt2.DaveShiftTicks == 0 && rt2.StreetSlots.Count > 0 && !string.IsNullOrWhiteSpace(rt2.HouseLabel), $"phase={rt2.Phase} introEnd={rt2.IntroEndTick} street={rt2.StreetSlots.Count} house='{rt2.HouseLabel}'");
            await AdvanceIntroToChooser(scene2, rt2);
            var picked = ChooserSeeds(scene2).Cast<object>().Where(x => Fld<bool>(x, "CrazyDavePicked")).ToList();
            var maxSeedIndex52 = ChooserSeeds(scene2).Cast<object>().Max(x => Fld<int>(x, "SeedIndex"));
            Check("R96 scope gate finished5-2: W5 replay NOT enabled: ChooserAdventureReplay=false, IsFirstTimeAdventure=true, fallback first-run pool34 (max seedIndex33, no pool49), zero Dave auto-picks/bank0", !rt2.ChooserAdventureReplay && rt2.ChooserIsFirstTimeAdventure && rt2.ChooserPoolSeedIds.Count == 34 && rt2.ChooserPoolSeedIds.Contains("FLOWER_POT") && maxSeedIndex52 <= 33 && ChooserSeeds(scene2).Count == 34 && picked.Count == 0 && BankCount(scene2) == 0 && Selection(scene2).Count == 0, $"replay={rt2.ChooserAdventureReplay} firstTime={rt2.ChooserIsFirstTimeAdventure} pool={rt2.ChooserPoolSeedIds.Count} maxSeedIndex={maxSeedIndex52} cards={ChooserSeeds(scene2).Count} autoPicked={picked.Count} bank={BankCount(scene2)}");
            await Shot("08_replay_disabled_finished52_fallback_chooser34");
            await ExerciseChooserStoreBack(scene2, rt2, 34, "R97 finished5-2 fallback");
            await Shot("08b_replay_disabled_finished52_after_shop_back_pool34");
            foreach (var id in new[] { "SUNFLOWER", "FLOWER_POT", "CABBAGE_PULT", "PEASHOOTER", "WALL_NUT", "SNOW_PEA" }) await PickSeedUi(scene2, id);
            await ClickStart(scene2);
            Check("R96 finished5-2 fallback is normal first-run chooser: manual6 incl sun+pot -> no warning, confirms to LawnLay/Ready", Fld<string>(scene2, "_chooserWarningKey").Length == 0 && rt2.Phase is LevelPhase.LawnLay or LevelPhase.ReadySetPlant && rt2.ChooserSelected.Count == 6 && rt2.ChooserSelected.Contains("FLOWER_POT") && rt2.ChooserSelected.Contains("SUNFLOWER"), $"key='{Fld<string>(scene2, "_chooserWarningKey")}' phase={rt2.Phase} selected=[{string.Join(",", rt2.ChooserSelected)}]");
            await AdvanceChooser(scene2, 120);
            var replayGuard = 0; while (rt2.Phase != LevelPhase.Battle && replayGuard++ < 100000) rt2.SeekTo(rt2.TimelineTick + 1); await Frames(3);
            var replaySchedule = rt2.WaveSchedule; var replayPoints = replaySchedule.Points!; var replayFlags = replaySchedule.Flags.Select((flag, i) => (flag, i)).Where(t => t.flag).Select(t => t.i).ToArray();
            Check("R96 scope gate finished5-2 Battle restores first-run route: WaveCount20/plan20/budgets20/flags[9,19]/base9=4; NOT30 waves/flags29/base10=5", rt2.Phase == LevelPhase.Battle && rt2.WaveCount == 20 && rt2.WaveZombiePlan.Count == 20 && replaySchedule.WaveCount == 20 && replayPoints.Budgets.Count == 20 && replayPoints.Budgets.All(b => b.BasePoints == b.Index / 3 + 1 && b.IntroZombieTypeIndex < 0) && replayFlags.SequenceEqual(new[] { 9, 19 }) && replayPoints.Budgets[9].BasePoints == 4 && d52.Waves.Count == 20, $"phase={rt2.Phase} actualWaves={rt2.WaveCount} planWaves={rt2.WaveZombiePlan.Count} budgets={replayPoints.Budgets.Count} flags=[{string.Join(",", replayFlags)}] base9={replayPoints.Budgets[9].BasePoints} guard={replayGuard}");
            await Shot("11_replay_disabled_finished52_first_run20waves");
            scene2.QueueFree(); await Frames(3);

            // ---------- R94 VIS-01 Chinese path: real CN strings from full LawnStrings table ----------
            var cnProfile = WriteProfile("W5M2CN", 42, false, "zh-Hans"); OS.SetEnvironment("PVZ_PROFILE_PATH", cnProfile);
            var scene3 = packed.Instantiate<LevelScene>(); SetFldReal(scene3, "_levelId", "5-2"); SetFldReal(scene3, "_seed", Seed); AddChild(scene3); await Frames(4);
            var rt3 = Fld<LevelRuntime>(scene3, "_runtime"); var locCn = Fld<LevelLocalization>(scene3, "_loc");
            Check("R94 VIS-01 CN profile boots Intro and real LevelLocalization.IsChinese=true", rt3.Phase == LevelPhase.Intro && locCn.IsChinese, $"phase={rt3.Phase} chinese={locCn.IsChinese}");
            await AdvanceIntroToChooser(scene3, rt3);
            await HoverSeed(scene3, "PUFF_SHROOM"); var cnPuff = Fld<string>(scene3, "_chooserLastTooltipWarningText"); var cnExpectedPuff = locCn.Text("NOCTURNAL_WARNING", string.Empty); var cnPuffRect = Fld<Rect2>(scene3, "_chooserLastTooltipRect");
            Check("R94 VIS-01 CN hover PUFF => real localized CN warning (not key; contains 白天); warning-aware tooltip drawn", cnPuff.Length > 0 && cnPuff != "NOCTURNAL_WARNING" && string.Equals(cnPuff, cnExpectedPuff, StringComparison.Ordinal) && cnPuff.Contains("白天") && cnPuffRect.Size.Y > 0, $"text='{cnPuff}' expected='{cnExpectedPuff}' rect={cnPuffRect.Size}");
            foreach (var id in new[] { "SUNFLOWER", "PEASHOOTER", "WALL_NUT", "CABBAGE_PULT", "SNOW_PEA", "CHERRY_BOMB" }) await PickSeedUi(scene3, id);
            await ClickStart(scene3); var cnRoofMsg = Fld<string>(scene3, "_chooserWarningMessageText"); var cnRoofExpected = locCn.Text("SEED_CHOOSER_ROOF_WARNING", string.Empty);
            Check("R94 VIS-01 CN roof modal uses official CN message/DIALOG_WARNING/YES/Re-pick from real table (no raw key/fallback), stays Chooser", Fld<string>(scene3, "_chooserWarningKey") == "SEED_CHOOSER_ROOF_WARNING" && cnRoofMsg.Length > 0 && cnRoofMsg == cnRoofExpected && !cnRoofMsg.Contains("SEED_CHOOSER_") && locCn.Text("DIALOG_WARNING", string.Empty).Length > 0 && locCn.Text("DIALOG_BUTTON_YES", string.Empty).Length > 0 && locCn.Text("REPICK_BUTTON", string.Empty) == "重选" && rt3.Phase == LevelPhase.Chooser, $"text='{cnRoofMsg}' expected='{cnRoofExpected}' title='{locCn.Text("DIALOG_WARNING", string.Empty)}' yes='{locCn.Text("DIALOG_BUTTON_YES", string.Empty)}' repick='{locCn.Text("REPICK_BUTTON", string.Empty)}' phase={rt3.Phase}");
            await Shot("12_cn_roof_warning_modal");
            var cnDialog = Fld<Rect2>(scene3, "_chooserWarningDialogRect"); var cnYes = (Rect2)Call(scene3, "ChooserWarningYesRect")!; var cnNo = (Rect2)Call(scene3, "ChooserWarningNoRect")!;
            var cnFontsOk = Fld<string>(scene3, "_chooserWarningTitleFontName") == "cn36" && Fld<string>(scene3, "_chooserWarningBodyFontName") == "cn15";
            var cnCenterOk = (int)cnDialog.Position.X == (800 - (int)cnDialog.Size.X) / 2 && (int)cnDialog.Position.Y == (600 - (int)cnDialog.Size.Y) / 2;
            var cnTilesOk = cnDialog.Size.X >= 413f && ((int)cnDialog.Size.X - 320) % 93 == 0 && cnDialog.Size.Y >= 254f && ((int)cnDialog.Size.Y - 254) % 54 == 0 && cnYes.Size.Y == 46f && cnNo.Size.Y == 46f && cnYes.Position.X < cnNo.Position.X;
            var cnBlock = Fld<float>(scene3, "_chooserLastWarningBodyBlockHeight"); var cnBodyCx = Fld<float>(scene3, "_chooserLastWarningBodyCenterX"); var cnCxOk = MathF.Abs(cnBodyCx - (cnDialog.Position.X + cnDialog.Size.X * 0.5f - 5f)) < 0.01f;
            Check("R121/R122 CN chooser warning native LawnDialog cn36 title + cn15 body black-outline path, auto-sized centered dialog, native 13-tile frame + stone YES/重选 buttons; CN ROOF1行仍413x254@193,173 block>0/center dialog-5; real pointer Re-pick center from updated native rect", cnFontsOk && cnCenterOk && cnTilesOk && cnDialog.Position == new Vector2(193f, 173f) && cnDialog.Size == new Vector2(413f, 254f) && cnBlock > 0f && cnCxOk && cnNo.HasPoint(cnNo.GetCenter()) && Fld<string>(scene3, "_chooserWarningFrameArt").Contains("dialog_header"), $"dialog=({cnDialog.Position.X},{cnDialog.Position.Y},{cnDialog.Size.X}x{cnDialog.Size.Y}) yes=({cnYes.Position.X},{cnYes.Position.Y},{cnYes.Size.X}x{cnYes.Size.Y}) no=({cnNo.Position.X},{cnNo.Position.Y},{cnNo.Size.X}x{cnNo.Size.Y}) titleFont={Fld<string>(scene3, "_chooserWarningTitleFontName")} bodyFont={Fld<string>(scene3, "_chooserWarningBodyFontName")} block={cnBlock} bodyCx={cnBodyCx} cxOk={cnCxOk} center={cnCenterOk} tiles={cnTilesOk}");
            var cnNoCenter = ((Rect2)Call(scene3, "ChooserWarningNoRect")!).GetCenter(); Call(scene3, "HandleChooserPointerDown", cnNoCenter); await Frames(1); Call(scene3, "HandleChooserPointerUp", cnNoCenter); await Frames(1);
            Check("R94 CN Re-pick dismisses warning, returns Interactive Chooser with same6, not confirmed", Fld<string>(scene3, "_chooserWarningKey").Length == 0 && ChooserPhase(scene3) == "Interactive" && rt3.Phase == LevelPhase.Chooser && Selection(scene3).Count == 6 && rt3.ChooserSelected.Count == 0, $"key='{Fld<string>(scene3, "_chooserWarningKey")}' ui={ChooserPhase(scene3)} selected={Selection(scene3).Count}");
            scene3.QueueFree(); await Frames(2);

            // ---------- R96 scope rollback: finished5-1 replay DISABLED too; fallback first-run pool33/10 waves; no pool49 ROOF ----------
            var replay51Profile = WriteProfile("W5M2Replay51", 41, true); OS.SetEnvironment("PVZ_PROFILE_PATH", replay51Profile);
            var scene51 = packed.Instantiate<LevelScene>(); SetFldReal(scene51, "_levelId", "5-1"); SetFldReal(scene51, "_seed", Seed); AddChild(scene51); await Frames(4);
            var rt51 = Fld<LevelRuntime>(scene51, "_runtime");
            await AdvanceIntroToChooser(scene51, rt51);
            var picked51 = ChooserSeeds(scene51).Cast<object>().Where(x => Fld<bool>(x, "CrazyDavePicked")).ToList();
            var maxSeedIndex51 = ChooserSeeds(scene51).Cast<object>().Max(x => Fld<int>(x, "SeedIndex"));
            Check("R96 scope gate finished5-1: replay=false, firstTime=true, fallback first-run pool33 (no FLOWER_POT, max seedIndex32, no pool49), zero Dave auto-picks/bank0", !rt51.ChooserAdventureReplay && rt51.ChooserIsFirstTimeAdventure && rt51.ChooserPoolSeedIds.Count == 33 && !rt51.ChooserPoolSeedIds.Contains("FLOWER_POT") && maxSeedIndex51 <= 32 && ChooserSeeds(scene51).Count == 33 && picked51.Count == 0 && BankCount(scene51) == 0 && Selection(scene51).Count == 0, $"replay={rt51.ChooserAdventureReplay} firstTime={rt51.ChooserIsFirstTimeAdventure} pool={rt51.ChooserPoolSeedIds.Count} maxSeedIndex={maxSeedIndex51} cards={ChooserSeeds(scene51).Count} autoPicked={picked51.Count} bank={BankCount(scene51)}");
            await Shot("13_replay_disabled_finished51_fallback_chooser33");
            await ExerciseChooserStoreBack(scene51, rt51, 33, "R97 finished5-1 fallback");
            await Shot("13b_replay_disabled_finished51_after_shop_back_pool33");
            foreach (var id in new[] { "SUNFLOWER", "PEASHOOTER", "WALL_NUT", "CABBAGE_PULT", "SNOW_PEA", "CHERRY_BOMB" }) await PickSeedUi(scene51, id);
            await ClickStart(scene51); var w51 = Fld<string>(scene51, "_chooserWarningKey");
            Check("R96 finished5-1 fallback: picks6 sun/no pot -> no ROOF warning because enabled first-run pool33 has no FLOWER_POT seed; confirms to LawnLay/Ready", w51.Length == 0 && rt51.Phase is LevelPhase.LawnLay or LevelPhase.ReadySetPlant && rt51.ChooserSelected.Count == 6 && !rt51.ChooserSelected.Contains("FLOWER_POT"), $"warning='{w51}' phase={rt51.Phase} selected=[{string.Join(",", rt51.ChooserSelected)}] pool={rt51.ChooserPoolSeedIds.Count}");
            await AdvanceChooser(scene51, 120);
            var guard51 = 0; while (rt51.Phase != LevelPhase.Battle && guard51++ < 100000) rt51.SeekTo(rt51.TimelineTick + 1); await Frames(3);
            var flags51 = rt51.WaveSchedule.Flags.Select((flag, i) => (flag, i)).Where(t => t.flag).Select(t => t.i).ToArray();
            Check("R96 scope gate finished5-1 Battle restores first-run route: WaveCount10/plan10/budgets10/flags[9]; NOT20 waves/flags[9,19]/base10=5", rt51.Phase == LevelPhase.Battle && rt51.WaveCount == 10 && rt51.WaveZombiePlan.Count == 10 && rt51.WaveSchedule.Points!.Budgets.Count == 10 && flags51.SequenceEqual(new[] { 9 }) && d51.Waves.Count == 10, $"phase={rt51.Phase} actualWaves={rt51.WaveCount} planWaves={rt51.WaveZombiePlan.Count} budgets={rt51.WaveSchedule.Points!.Budgets.Count} flags=[{string.Join(",", flags51)}] guard={guard51}");
            await Shot("14_replay_disabled_finished51_first_run10waves");
            scene51.QueueFree(); await Frames(2);

            // ---------- R99 R7-DATA-01: real 5-2 first-time completion -> KERNEL_PULT 2x AwardScreen art/packet/name/desc -> Won/save/next5-3 ----------
            var p35 = catalog.Get("P_35");
            Check("R99/M3 P_35 KERNEL_PULT presentation art+shooter wired: Cornpult reanim/anim_idle, butter hidden, bodyRate/blink/shadow(0,47); implemented health+shooter; 5-2 pool34 excludes it; 5-3 now v3 routed", p35.Status == ActorImplementationStatus.Implemented && p35.Reanim?.Body == "Cornpult" && p35.Reanim.BodyIdle == "anim_idle" && p35.Reanim.HiddenTracks.Contains("Cornpult_butter") && p35.BodyRate != null && p35.Blink?.Clips.Count == 1 && p35.Shadow != null && p35.Shadow.OffsetX == 0f && p35.Shadow.OffsetY == 47f && p35.Components.Count == 2 && p35.HasComponent("shooter") && d52.SeedBank.Chooser!.Pool.Count == 34 && !d52.SeedBank.Chooser.Pool.Contains("KERNEL_PULT") && LevelSceneRoute.IsImplemented("5-3", data), $"status={p35.Status} reanim={p35.Reanim?.Body} comps=[{string.Join(",", p35.Components.Select(c => c.Type))}] shadow={p35.Shadow?.OffsetX},{p35.Shadow?.OffsetY} pool={d52.SeedBank.Chooser.Pool.Count}");
            var awardProfile = WriteProfile("W5M2Award", 42, false); OS.SetEnvironment("PVZ_PROFILE_PATH", awardProfile); var beforeAward = UserProfileStore.LoadOrCreate();
            Check("R99 post-5-1-shaped profile before real5-2 completion: Level42, adventureFinished=false, unlocks35 incl SHOVEL/pot/cabbage, no KERNEL_PULT", beforeAward.Level == 42 && !beforeAward.AdventureFinished && beforeAward.Unlocks.Count == 35 && beforeAward.Unlocks.Contains("SHOVEL") && beforeAward.Unlocks.Contains("FLOWER_POT") && beforeAward.Unlocks.Contains("CABBAGE_PULT") && !beforeAward.Unlocks.Contains("KERNEL_PULT"), $"level={beforeAward.Level} finished={beforeAward.AdventureFinished} unlocks={beforeAward.Unlocks.Count} hasKernel={beforeAward.Unlocks.Contains("KERNEL_PULT")}");
            var sceneA = packed.Instantiate<LevelScene>(); SetFldReal(sceneA, "_levelId", "5-2"); SetFldReal(sceneA, "_seed", Seed + 3u); AddChild(sceneA); await Frames(4);
            var rtA = Fld<LevelRuntime>(sceneA, "_runtime"); await AdvanceIntroToChooser(sceneA, rtA);
            Check("R99 real5-2 chooser before completion: pool34/cards34, no KERNEL_PULT, first-time/replay false, no auto picks", rtA.Phase == LevelPhase.Chooser && rtA.ChooserPoolSeedIds.Count == 34 && !rtA.ChooserPoolSeedIds.Contains("KERNEL_PULT") && ChooserSeeds(sceneA).Count == 34 && !rtA.ChooserAdventureReplay && rtA.ChooserIsFirstTimeAdventure && BankCount(sceneA) == 0, $"phase={rtA.Phase} pool={rtA.ChooserPoolSeedIds.Count} cards={ChooserSeeds(sceneA).Count} replay={rtA.ChooserAdventureReplay} firstTime={rtA.ChooserIsFirstTimeAdventure}");
            foreach (var id in new[] { "SUNFLOWER", "FLOWER_POT", "CABBAGE_PULT", "PEASHOOTER", "WALL_NUT", "SNOW_PEA" }) await PickSeedUi(sceneA, id);
            await ClickStart(sceneA);
            Check("R99 5-2 real manual6 incl SUNFLOWER+FLOWER_POT: no start warning, confirms normally", Fld<string>(sceneA, "_chooserWarningKey").Length == 0 && rtA.Phase is LevelPhase.LawnLay or LevelPhase.ReadySetPlant && rtA.ChooserSelected.Count == 6, $"warning='{Fld<string>(sceneA, "_chooserWarningKey")}' phase={rtA.Phase} selected=[{string.Join(",", rtA.ChooserSelected)}]");
            await AdvanceChooser(sceneA, 120);
            var guardA = 0; while (rtA.Phase != LevelPhase.Battle && guardA++ < 100000) rtA.SeekTo(rtA.TimelineTick + 1); await Frames(3);
            Check("R99 real5-2 Battle: first-run20 waves/20 pots/sun50/cards6; battle does not contain KERNEL_PULT", rtA.Phase == LevelPhase.Battle && rtA.WaveCount == 20 && rtA.WaveZombiePlan.Count == 20 && rtA.RoofFlowerPotsPlaced == 20 && rtA.Sun == 50 && rtA.BattleCards.Count == 6 && rtA.BattleCards.All(c => c.SeedId != "KERNEL_PULT"), $"phase={rtA.Phase} waves={rtA.WaveCount} pots={rtA.RoofFlowerPotsPlaced} sun={rtA.Sun} cards=[{string.Join(",", rtA.BattleCards.Select(c => c.SeedId))}]");
            // Real progression through every wave: kill live zombies with source-equivalent loot each runtime tick until the final wave award starts.
            var combatA = (IActorCombatBridge)rtA.Bridge; var clearGuardA = 0;
            while (rtA.Phase == LevelPhase.Battle && !rtA.LevelAwardActive && clearGuardA++ < 60000)
            {
                foreach (var z in combatA.SnapshotActors().Where(s => s.IsZombie && s.IsAlive).Select(s => s.Handle).ToList()) combatA.KillActorWithLoot(z);
                rtA.Step();
            }
            await Frames(2);
            Check("R99 5-2 real completion reaches WinLevel seed award KERNEL_PULT active on Battle phase", rtA.Phase == LevelPhase.Battle && rtA.LevelAwardActive && rtA.LevelAwardKind == "seed" && rtA.LevelAwardSeedId == "KERNEL_PULT" && ReferenceEquals(rtA.LevelAwardReward, rtA.Definition.Reward), $"phase={rtA.Phase} active={rtA.LevelAwardActive} kind={rtA.LevelAwardKind} seed={rtA.LevelAwardSeedId} ticks={rtA.BattleTick} guard={clearGuardA}");
            await Shot("15_award_kernel_pult_packet_started");
            var landA = 0; while (!rtA.LevelAwardLanded && rtA.LevelAwardActive && landA++ < 3000) rtA.Step(); await Frames(2);
            Check("R99 KERNEL_PULT reward packet lands on the lawn", rtA.LevelAwardLanded && rtA.LevelAwardActive && rtA.LevelAwardSeedId == "KERNEL_PULT", $"landed={rtA.LevelAwardLanded} guard={landA}");
            var collectedA = rtA.CollectLevelAward(); var wonAtA = -1;
            for (var t = 1; t <= 700; t++) { rtA.Step(); if (rtA.Phase == LevelPhase.Won) { wonAtA = t; break; } }
            Check("R99 CollectLevelAward -> 600 tick fade -> Phase.Won; award inactive", rtA.LevelAwardLanded && collectedA && wonAtA == 600 && rtA.Phase == LevelPhase.Won && !rtA.LevelAwardActive, $"landed={rtA.LevelAwardLanded} collected={collectedA} wonAt={wonAtA} phase={rtA.Phase} active={rtA.LevelAwardActive}");
            await Frames(8);
            var savedA = UserProfileStore.LoadOrCreate(); var persistedA = Fld<bool>(sceneA, "_awardCompletionPersisted"); var nextReasonA = LevelSceneRoute.GetUnsupportedReason(data.GetLevel(43).Definition, data) ?? string.Empty;
            Check("R99/M3 Won persists Level42->43, unlocks35->36 with KERNEL_PULT exactly once; AdventureFinished stays false; finishesAdventure=false; award next=5-3 and 5-3 now routed v3", persistedA && savedA.Level == 43 && savedA.Unlocks.Count == 36 && savedA.Unlocks.Count(u => string.Equals(u, "KERNEL_PULT", StringComparison.OrdinalIgnoreCase)) == 1 && !savedA.AdventureFinished && (d52.Completion?.FinishesAdventure ?? false) == false && Fld<string>(sceneA, "_awardNextLevelId") == "5-3" && LevelSceneRoute.IsImplemented("5-3", data) && nextReasonA.Length == 0, $"persisted={persistedA} level={savedA.Level} unlocks={savedA.Unlocks.Count} kernel={savedA.Unlocks.Count(u => string.Equals(u, "KERNEL_PULT", StringComparison.OrdinalIgnoreCase))} finished={savedA.AdventureFinished} next={Fld<string>(sceneA, "_awardNextLevelId")} nextUnsupported='{nextReasonA}'");
            for (var i = 0; i < 220; i++) rtA.Step(); await Frames(3);
            var screenLayerA = (CanvasItem?)Priv(sceneA, "_awardScreenLayer"); var poseA = (LevelPlantPoseView?)Priv(sceneA, "_awardPlantPose");
            // KERNEL_PULT has a cards.json actorCardArt override (cache geometry), so LevelScene intentionally
            // leaves _awardPlantPose null and DrawAwardPacketFallback→RuntimeSeedPacket renders the real actor
            // cache. After P_35 reanim is wired this path resolves Cornpult instead of base+price only.
            var rendererA = (RuntimeSeedPacketRenderer?)Priv(sceneA, "_packetRenderer");
            var cardOverrideA = rendererA is not null && rendererA.CardCatalog.TryGet("KERNEL_PULT", out var kernelCardA) && kernelCardA.HasActorArtOverride;
            SeedPacketPlantArt? kernelArtA = null; var artResolvedA = rendererA is not null && rendererA.TryGetPlantArt("KERNEL_PULT", out kernelArtA);
            var seedA = (string?)typeof(LevelScene).GetProperty("AwardSeedId", Flags)?.GetValue(sceneA) ?? string.Empty; var locA = Fld<LevelLocalization>(sceneA, "_loc");
            var titleA = (string)(typeof(LevelScene).GetMethod("AwardTitleFor", Flags)!.Invoke(null, new object?[] { locA, d52.Reward }) ?? string.Empty);
            var nameA = (string)(typeof(LevelScene).GetMethod("AwardPlantNameFor", Flags)!.Invoke(null, new object?[] { locA, "KERNEL_PULT" }) ?? string.Empty);
            var descA = (string)(typeof(LevelScene).GetMethod("AwardDescriptionFor", Flags)!.Invoke(null, new object?[] { locA, "KERNEL_PULT" }) ?? string.Empty);
            var artSymbolsA = kernelArtA?.ImageSymbols ?? Array.Empty<string>();
            var assetsA = (LevelAssets?)Priv(sceneA, "_assets"); var cornDefA = assetsA?.ReanimLibrary?.LoadDefinition("Cornpult");
            Check("R99 AwardScreen at220t: layer visible; KERNEL_PULT title/name/desc real EN; intentional actorCardArt override leaves live pose=null; RuntimeSeedPacket resolves real Actor cached art: Cornpult/anim_idle/HasPlant/Native+Half+HighRes/part>0/kernal symbol visible/no butter/opaque bounds; Cornpult definition21 textures/0 missing", rtA.Phase == LevelPhase.Won && rtA.AwardScreenTicks >= 180 && screenLayerA?.Visible == true && seedA == "KERNEL_PULT" && titleA == "YOU GOT A NEW PLANT!" && nameA == "Kernel-pult" && descA.Length == 41 && descA != "KERNEL_PULT_TOOLTIP" && poseA == null && cardOverrideA && artResolvedA && kernelArtA != null && kernelArtA.HasPlant && kernelArtA.BodyDefinition == "Cornpult" && kernelArtA.BodyAnimation == "anim_idle" && kernelArtA.PartCount > 0 && kernelArtA.NativeFrame != null && kernelArtA.HalfFrame != null && kernelArtA.HighResolutionFrame != null && kernelArtA.HasContentBounds && artSymbolsA.Contains("IMAGE_REANIM_CORNPULT_KERNAL") && !artSymbolsA.Contains("IMAGE_REANIM_CORNPULT_BUTTER") && cornDefA?.Name == "Cornpult" && cornDefA.MissingImageSymbols.Count == 0 && cornDefA.Textures.Count == 21, $"phase={rtA.Phase} ticks={rtA.AwardScreenTicks} layer={screenLayerA?.Visible} seed={seedA} title='{titleA}' name='{nameA}' descLen={descA.Length} pose={(poseA is null ? "null" : "configured")} override={cardOverrideA} resolved={artResolvedA} body={kernelArtA?.BodyDefinition} anim={kernelArtA?.BodyAnimation} hasPlant={kernelArtA?.HasPlant} parts={kernelArtA?.PartCount} frames={(kernelArtA?.NativeFrame != null)}/{(kernelArtA?.HalfFrame != null)}/{(kernelArtA?.HighResolutionFrame != null)} bounds={(kernelArtA is null ? "-" : $"{kernelArtA.ContentLeft},{kernelArtA.ContentTop},{kernelArtA.ContentRight},{kernelArtA.ContentBottom}")} symbols=[{string.Join(",", artSymbolsA)}] cornDef={cornDefA?.Name} textures={cornDefA?.Textures.Count} missing={cornDefA?.MissingImageSymbols.Count}");
            await Shot("16_award_screen_kernel_pult_real_art");
            sceneA.QueueFree(); await Frames(3);

            // ---------- R100 R10-DATA-01/02: seed20261277 Bungee per-type rect+altitude, max-mY overlap, source tooltip anchor ----------
            var previewProfile = WriteProfile("W5M2PreviewHits", 42, false); OS.SetEnvironment("PVZ_PROFILE_PATH", previewProfile);
            var sceneP = packed.Instantiate<LevelScene>(); SetFldReal(sceneP, "_levelId", "5-2"); SetFldReal(sceneP, "_seed", 20261277u); AddChild(sceneP); await Frames(4);
            var rtP = Fld<LevelRuntime>(sceneP, "_runtime"); await AdvanceIntroToChooser(sceneP, rtP);
            var camP = (float)typeof(LevelScene).GetProperty("StageCameraX", Flags)!.GetValue(sceneP)!;
            var previewListP = ((IEnumerable<Actor>)Call(sceneP, "ActivePreviewActors")!).ToList();
            var bungeeP = previewListP.Single(a => a.State.Definition.LegacyId == "BUNGEE_ZOMBIE");
            var bucketP = previewListP.Single(a => a.State.Definition.LegacyId == "BUCKETHEAD_ZOMBIE");
            Check("R100 seed20261277 preview layout: real window reaches Interactive chooser at4250 with 11 previews incl Buckethead@(940,62) & Bungee@(950,50), Bungee altitude0..80, camera380(800)/247(1280)", rtP.Phase == LevelPhase.Chooser && ChooserPhase(sceneP) == "Interactive" && rtP.TimelineTick == 4250 && previewListP.Count == 11 && bucketP.State.X == 940f && bucketP.State.Y == 62f && bungeeP.State.X == 950f && bungeeP.State.Y == 50f && bungeeP.State.Altitude >= 0f && bungeeP.State.Altitude <= 80f && MathF.Abs(camP - (_wide ? 247f : 380f)) < 0.01f, $"tick={rtP.TimelineTick} ui={ChooserPhase(sceneP)} count={previewListP.Count} bucket={bucketP.State.X},{bucketP.State.Y} bungee={bungeeP.State.X},{bungeeP.State.Y} alt={bungeeP.State.Altitude} cam={camP} types=[{string.Join(",", previewListP.Select(a => a.State.Definition.LegacyId + "@" + a.State.X + "," + a.State.Y))}]");
            var ordinaryP = previewListP.Where(a => !a.State.IsBungeeZombie).ToList(); var minOrdZP = ordinaryP.Min(a => a.ZIndex);
            var bungeeArmsP = bungeeP.FindChild("BungeeArmsOverlay", true, false) as CanvasItem; var bungeeArmsZP = bungeeArmsP?.ZIndex ?? -99; var bungeeArmsVisibleP = bungeeArmsP?.Visible ?? false;
            var ordinaryFormulaOkP = ordinaryP.All(a => a.ZIndex == 5 + (int)Math.Clamp(a.State.Y / 20f, 0f, 40f));
            Check("R121/R122 preview Bungee GROUND layer strictly below every ordinary preview: Bungee root z=5, preview-ONLY arms overlay relative+1 => effective6 < minimum ordinary preview z8 (seed20261277); ordinary previews keep final-Y bucket formula/relative order; hit mY/tooltip unchanged", bungeeP.State.IsBungeeZombie && bungeeP.State.Row == 0 && bungeeP.State.Y == 50f && bungeeP.ZIndex == 5 && bungeeArmsP is not null && bungeeArmsVisibleP && bungeeArmsZP == 1 && bungeeP.ZIndex + bungeeArmsZP < minOrdZP && ordinaryP.Count == 10 && ordinaryFormulaOkP && minOrdZP == 8, $"bungeeStateRow={bungeeP.State.Row} y={bungeeP.State.Y} rootZ={bungeeP.ZIndex} armsZrel={bungeeArmsZP} armsVisible={bungeeArmsVisibleP} armsEff={bungeeP.ZIndex + bungeeArmsZP} minOrdZ={minOrdZP} ordinary={ordinaryP.Count} formula={ordinaryFormulaOkP} zs=[{string.Join(",", ordinaryP.OrderBy(a => a.ZIndex).Select(a => a.State.Definition.LegacyId + ":" + a.ZIndex))}]");
            var bAltP = bungeeP.State.Altitude; var bRectP = (X: bungeeP.State.X - 20f - camP, Y: bungeeP.State.Y - bAltP + 22f, W: 110f, H: 94f);
            Check("R100 R10-DATA-01 real Bungee live rect matches Zombie.cpp:338 (-20,22,110x94) minus altitude: x=actorX-20, y=actorY-altitude+22 (not generic42x115)", MathF.Abs(bRectP.X - (930f - camP)) < 0.01f && MathF.Abs(bRectP.Y - (bungeeP.State.Y - bAltP + 22f)) < 0.01f && bRectP.W == 110f && bRectP.H == 94f, $"alt={bAltP} localRect=({bRectP.X:F2},{bRectP.Y:F2},{bRectP.W},{bRectP.H})");
            var overlapWorldP = new Vector2(997f, 99f); var overlapLocalP = overlapWorldP - new Vector2(camP, 0f);
            var overlapHitP = Call(sceneP, "ChooserPreviewZombieAt", overlapLocalP) as Actor;
            Check("R100 R10-DATA-01 direct hit at overlap world(997,99): source ZombieHitTest max mY picks BUCKETHEAD(type4,mY62) over BUNGEE(type20,mY50), not last child/draw order", overlapHitP == bucketP && bucketP.State.Definition.LegacyIndex == 4 && bungeeP.State.Definition.LegacyIndex == 20 && bucketP.State.Y > bungeeP.State.Y, $"hit={overlapHitP?.State.Definition.LegacyId} bucketType={bucketP.State.Definition.LegacyIndex} bungeeType={bungeeP.State.Definition.LegacyIndex}");
            await R100Hover(overlapLocalP);
            var overlapTipP = Fld<Rect2>(sceneP, "_chooserLastTooltipRect"); var bucketTipExpectedP = new Rect2(1002f - camP - 64f, 167f, 128f, 27f);
            Check("R100 ordinary zombie tooltip regression at overlap (now Buckethead): source generic anchor rect middle.x+5 / bottom-10, measured Buckethead title makes128x27 => left558(800)/691(1280), top167, not Bungee top50", MathF.Abs(overlapTipP.Position.X - bucketTipExpectedP.Position.X) < 0.01f && MathF.Abs(overlapTipP.Position.Y - bucketTipExpectedP.Position.Y) < 0.01f && MathF.Abs(overlapTipP.Size.X - 128f) < 0.01f && MathF.Abs(overlapTipP.Size.Y - 27f) < 0.01f, $"rect={overlapTipP} expected={bucketTipExpectedP}");
            await Shot("17_r100_overlap_bucket_tooltip");
            await R100Click(overlapLocalP);
            var almanacOverlapP = sceneP.ActiveInLevelAlmanac;
            Check("R100 R10-DATA-01 real pointer click at overlap opens BUCKETHEAD Almanac type4 (NOT Bungee type20); in-level almanac open/tree paused", sceneP.IsInLevelAlmanacOpen && almanacOverlapP != null && almanacOverlapP.SelectedZombieType == 4 && almanacOverlapP.SelectedZombieType == bucketP.State.Definition.LegacyIndex && GetTree().Paused, $"open={sceneP.IsInLevelAlmanacOpen} selected={almanacOverlapP?.SelectedZombieType} paused={GetTree().Paused}");
            await Shot("18_r100_overlap_click_buckethead");
            await R100CloseAlmanac(sceneP);
            // Source Bungee rect covers world(940,95), which the old generic rect missed entirely.
            var leftLocalP = new Vector2(940f - camP, 95f); var leftHitP = Call(sceneP, "ChooserPreviewZombieAt", leftLocalP) as Actor;
            Check("R100 R10-DATA-01 source Bungee-only left region world(940,95) is now hit (old generic rect missed it)", leftHitP == bungeeP, $"hit={leftHitP?.State.Definition.LegacyId} local={leftLocalP}");
            await R100Hover(leftLocalP);
            var leftTipP = Fld<Rect2>(sceneP, "_chooserLastTooltipRect"); var bungeeTipExpectedP = new Rect2((_wide ? 693f : 560f), 50f, 100f, 27f);
            Check("R100 R10-DATA-02 Bungee hover in left source area: real tooltip nonempty at source special anchor top=zombie.mY50, x from Bungee rect center990-width/2 => 560@800 /693@1280, 100x27", leftTipP.Position.X >= 0f && MathF.Abs(leftTipP.Position.X - bungeeTipExpectedP.Position.X) < 0.01f && MathF.Abs(leftTipP.Position.Y - bungeeTipExpectedP.Position.Y) < 0.01f && MathF.Abs(leftTipP.Size.X - 100f) < 0.01f && MathF.Abs(leftTipP.Size.Y - 27f) < 0.01f, $"rect={leftTipP} expected={bungeeTipExpectedP}");
            await Shot("19_r100_source_bungee_left_tooltip");
            await R100Click(leftLocalP);
            var almanacLeftP = sceneP.ActiveInLevelAlmanac;
            Check("R100 R10-DATA-01 real pointer click in former missing-left region opens BUNGEE Almanac type20", sceneP.IsInLevelAlmanacOpen && almanacLeftP != null && almanacLeftP.SelectedZombieType == 20 && almanacLeftP.SelectedZombieType == bungeeP.State.Definition.LegacyIndex, $"open={sceneP.IsInLevelAlmanacOpen} selected={almanacLeftP?.SelectedZombieType} expected={bungeeP.State.Definition.LegacyIndex}");
            await Shot("20_r100_left_click_bungee_almanac");
            await R100CloseAlmanac(sceneP);
            // Bungee-only control point world(1025,100): verify special anchor once more + click smoke.
            var uniqueLocalP = new Vector2(1025f - camP, 100f); var uniqueHitP = Call(sceneP, "ChooserPreviewZombieAt", uniqueLocalP) as Actor;
            Check("R100 Bungee-only control world(1025,100) hit is BUNGEE only (not Buckethead rect)", uniqueHitP == bungeeP, $"hit={uniqueHitP?.State.Definition.LegacyId}");
            await R100Hover(uniqueLocalP);
            var uniqueTipP = Fld<Rect2>(sceneP, "_chooserLastTooltipRect");
            Check("R100 R10-DATA-02 Bungee control tooltip exact source anchor (560/693,50,100,27), not old y155/x582(715)", MathF.Abs(uniqueTipP.Position.X - bungeeTipExpectedP.Position.X) < 0.01f && MathF.Abs(uniqueTipP.Position.Y - bungeeTipExpectedP.Position.Y) < 0.01f && MathF.Abs(uniqueTipP.Size.X - 100f) < 0.01f && MathF.Abs(uniqueTipP.Size.Y - 27f) < 0.01f, $"rect={uniqueTipP} expected={bungeeTipExpectedP}");
            await Shot("21_r100_bungee_tooltip_source_anchor");
            await R100Click(uniqueLocalP);
            Check("R100 Bungee-only control click still opens BUNGEE Almanac type20", sceneP.IsInLevelAlmanacOpen && sceneP.ActiveInLevelAlmanac?.SelectedZombieType == 20, $"open={sceneP.IsInLevelAlmanacOpen} selected={sceneP.ActiveInLevelAlmanac?.SelectedZombieType}");
            await R100CloseAlmanac(sceneP);
            // Ordinary preview zombie tooltip regression away from Bungee: Buckethead lower body (997,170).
            var normalWorldP = new Vector2(bucketP.State.X + 57f, bucketP.State.Y + 108f); var normalLocalP = normalWorldP - new Vector2(camP, 0f);
            var normalHitP = Call(sceneP, "ChooserPreviewZombieAt", normalLocalP) as Actor;
            await R100Hover(normalLocalP);
            var normalTipP = Fld<Rect2>(sceneP, "_chooserLastTooltipRect");
            Check("R100 ordinary Buckethead tooltip regression outside Bungee at world(997,170): hit Buckethead, 128x27 rect anchored center+5/bottom-10 => left558(800)/691(1280),top167", normalHitP == bucketP && MathF.Abs(normalTipP.Position.X - bucketTipExpectedP.Position.X) < 0.01f && MathF.Abs(normalTipP.Position.Y - bucketTipExpectedP.Position.Y) < 0.01f && MathF.Abs(normalTipP.Size.X - 128f) < 0.01f && MathF.Abs(normalTipP.Size.Y - 27f) < 0.01f, $"hit={normalHitP?.State.Definition.LegacyId} rect={normalTipP} expected={bucketTipExpectedP}");
            await Shot("22_r100_ordinary_bucket_tooltip");
            sceneP.QueueFree(); await Frames(3);

            // ---------- R122 R17-VIS-02: seed2026121700 has a top-row ordinary preview y54 => z7; preview Bungee root5+arms1=6 <7 ----------
            var sceneR122 = packed.Instantiate<LevelScene>(); SetFldReal(sceneR122, "_levelId", "5-2"); SetFldReal(sceneR122, "_seed", 2026121700u); AddChild(sceneR122); await Frames(4);
            var rtR122 = Fld<LevelRuntime>(sceneR122, "_runtime"); await AdvanceIntroToChooser(sceneR122, rtR122);
            var previewQ = ((IEnumerable<Actor>)Call(sceneR122, "ActivePreviewActors")!).ToList(); var ordinaryQ = previewQ.Where(a => !a.State.IsBungeeZombie).ToList(); var bungeeR122 = previewQ.Single(a => a.State.IsBungeeZombie);
            var topRowQ = ordinaryQ.Where(a => a.State.Y == 54f).ToList(); var minOrdQ = ordinaryQ.Min(a => a.ZIndex); var qFormula = ordinaryQ.All(a => a.ZIndex == 5 + (int)Math.Clamp(a.State.Y / 20f, 0f, 40f));
            var armsQ = bungeeR122.FindChild("BungeeArmsOverlay", true, false) as CanvasItem; var cordQ = bungeeR122.FindChild("BungeeCord", true, false) as CanvasItem; var shadowQ = bungeeR122.GetParent().GetNodeOrNull<CanvasItem>("GroundShadowPreviewLayer");
            var armsEffQ = bungeeR122.ZIndex + (armsQ?.ZIndex ?? -99); var cordEffQ = bungeeR122.ZIndex + (cordQ?.ZIndex ?? -99);
            var shadowTreeQ = shadowQ is not null && shadowQ.GetParent() == bungeeR122.GetParent() && shadowQ.GetIndex() < bungeeR122.GetIndex() && shadowQ.ZIndex == 4;
            Check("R122 seed2026121700 top-row ordinary previews y54 z7: preview Bungee root5 + preview-only arms(+1) = 6 STRICTLY < min ordinary7 (old arms+2=7 tied and drew later); cord relative-1 effective4 equals PreviewLayer z4 but shadow layer is earlier sibling -> Bungee/cord after shadow; root5/body above shadow4; ordinary Y-bucket order intact", rtR122.Phase == LevelPhase.Chooser && topRowQ.Count > 0 && topRowQ.All(a => a.ZIndex == 7) && minOrdQ == 7 && qFormula && bungeeR122.State.Row == 0 && bungeeR122.State.Y == 50f && bungeeR122.ZIndex == 5 && armsQ is not null && armsQ.Visible && armsQ.ZIndex == 1 && armsEffQ == 6 && armsEffQ < minOrdQ && cordQ is not null && cordQ.Visible && cordQ.ZIndex == -1 && cordEffQ == 4 && shadowTreeQ && cordEffQ >= (shadowQ?.ZIndex ?? 99) && bungeeR122.ZIndex > (shadowQ?.ZIndex ?? 99), $"previews={previewQ.Count} ordinary={ordinaryQ.Count} topRowY54={topRowQ.Count} topZ=[{string.Join(",", topRowQ.Select(a => a.ZIndex))}] minOrd={minOrdQ} formula={qFormula} bungeeRow={bungeeR122.State.Row} y={bungeeR122.State.Y} rootZ={bungeeR122.ZIndex} armsRel={armsQ?.ZIndex} armsVisible={armsQ?.Visible} armsEff={armsEffQ} cordRel={cordQ?.ZIndex} cordVisible={cordQ?.Visible} cordEff={cordEffQ} shadowZ={shadowQ?.ZIndex} shadowIndex={shadowQ?.GetIndex()} bungeeIndex={bungeeR122.GetIndex()} shadowTree={shadowTreeQ}");
            await Shot("22b_r122_seed2026121700_preview_toprow_bungee_layers");
            sceneR122.QueueFree(); await Frames(2);

            // ---------- R101 W5M2-R11-MECH-01/DATA-01: chooser 100Hz preview CutScene clock stays alive (no gameplay tick) ----------
            var clockProfile = WriteProfile("W5M2PreviewClock", 42, false); OS.SetEnvironment("PVZ_PROFILE_PATH", clockProfile);
            var sceneQ = packed.Instantiate<LevelScene>(); SetFldReal(sceneQ, "_levelId", "5-2"); SetFldReal(sceneQ, "_seed", 20261277u); AddChild(sceneQ); await Frames(4);
            var rtQ = Fld<LevelRuntime>(sceneQ, "_runtime"); await AdvanceIntroToChooser(sceneQ, rtQ);
            var camQ = (float)typeof(LevelScene).GetProperty("StageCameraX", Flags)!.GetValue(sceneQ)!;
            var previewListQ = ((IEnumerable<Actor>)Call(sceneQ, "ActivePreviewActors")!).ToList();
            var bungeeQ = previewListQ.Single(a => a.State.Definition.LegacyId == "BUNGEE_ZOMBIE");
            var entryAgeQ = Fld<int>(sceneQ, "_chooserAgeTicks"); var entryTimelineQ = rtQ.TimelineTick; var entryTickQ = rtQ.Tick; var entryBattleTickQ = rtQ.BattleTick;
            var entryTimerQ = bungeeQ.State.StateTimer; var entryAltQ = bungeeQ.State.Altitude; var entryProgressQ = bungeeQ.State.BungeeAnimProgress; var entryElapsedQ = bungeeQ.State.BungeeAnimElapsed;
            var simClockQ = (SimClock?)Priv(rtQ, "_clock"); var entryClockQ = simClockQ?.Tick ?? -1;
            Check("R101 chooser entry baseline: Phase Chooser@4250/Interactive age25, Bungee StateTimer157 Altitude1 progress.333328813, camera380/247, no runtime Tick advance", rtQ.Phase == LevelPhase.Chooser && ChooserPhase(sceneQ) == "Interactive" && rtQ.TimelineTick == 4250 && entryAgeQ == 25 && entryTimerQ == 157 && entryAltQ == 1f && MathF.Abs(entryProgressQ - 0.333328813f) < 0.00001f && MathF.Abs(camQ - (_wide ? 247f : 380f)) < 0.01f && entryTickQ == 425 && entryBattleTickQ == 0, $"phase={rtQ.Phase} tick={rtQ.TimelineTick} ui={ChooserPhase(sceneQ)} age={entryAgeQ} timer={entryTimerQ} alt={entryAltQ} prog={entryProgressQ:R} cam={camQ} rtTick={entryTickQ} battleTick={entryBattleTickQ}");
            await Frames(2);
            Call(sceneQ, "AdvanceChooserForTest", 30); await Frames(2);
            var afterAgeQ = Fld<int>(sceneQ, "_chooserAgeTicks"); var afterTimerQ = bungeeQ.State.StateTimer; var afterAltQ = bungeeQ.State.Altitude; var afterProgressQ = bungeeQ.State.BungeeAnimProgress; var afterElapsedQ = bungeeQ.State.BungeeAnimElapsed;
            Check("R101 chooser 100Hz tick30: Bungee StateTimer157→127, Altitude1→10, progress advanced + elapsed+30, chooserAge25→55; runtime Tick unchanged (425)/BattleTick0/Timeline4250 (no wave/gameplay)", afterAgeQ == 55 && afterTimerQ == 127 && afterAltQ == 10f && afterElapsedQ == entryElapsedQ + 30 && afterProgressQ != entryProgressQ && MathF.Abs(afterProgressQ - entryProgressQ) > 0.0001f && rtQ.Phase == LevelPhase.Chooser && rtQ.TimelineTick == 4250 && rtQ.Tick == entryTickQ && rtQ.BattleTick == 0 && simClockQ != null && simClockQ.Tick == entryClockQ, $"age={afterAgeQ} timer={afterTimerQ} alt={afterAltQ} prog={afterProgressQ:R} elapsed={afterElapsedQ} timeline={rtQ.TimelineTick} rtTick={rtQ.Tick} battleTick={rtQ.BattleTick}");
            var rectTop10Q = bungeeQ.State.Y - afterAltQ + 22f; var rectBottom10Q = rectTop10Q + 94f;
            Check("R101 after30 rect/top uses new alt: Bungee world y62..155, local x=550/683, 110x94 (not frozen y71..164)", MathF.Abs(rectTop10Q - 62f) < 0.01f && MathF.Abs(rectBottom10Q - 156f) < 0.01f && MathF.Abs(bungeeQ.State.X - 20f - camQ - (_wide ? 683f : 550f)) < 0.01f, $"rectTop={rectTop10Q} bottomExclusive={rectBottom10Q} localX={bungeeQ.State.X - 20f - camQ} alt={afterAltQ}");
            var highNowLocalQ = new Vector2(940f - camQ, 65f); var lowNowLocalQ = new Vector2(1025f - camQ, 160f);
            var hitHighNowQ = Call(sceneQ, "ChooserPreviewZombieAt", highNowLocalQ) as Actor; var hitLowNowQ = Call(sceneQ, "ChooserPreviewZombieAt", lowNowLocalQ) as Actor;
            Check("R101 after30 alt10 dynamic hit: world(940,65) now hits BUNGEE (was miss at frozen alt1); world(1025,160) now misses (was hit at frozen alt1)", hitHighNowQ == bungeeQ && hitLowNowQ == null, $"hit940,65={hitHighNowQ?.State.Definition.LegacyId ?? "null"} hit1025,160={hitLowNowQ?.State.Definition.LegacyId ?? "null"}");
            await R100Hover(highNowLocalQ); var nowTipHighQ = Fld<Rect2>(sceneQ, "_chooserLastTooltipRect");
            var bungeeTipExpectedQ = new Rect2(_wide ? 693f : 560f, 50f, 100f, 27f);
            Check("R101 after30 real hover world(940,65): Bungee tooltip appears at source special anchor (560/693,50,100x27) with new dynamic hit rect", MathF.Abs(nowTipHighQ.Position.X - bungeeTipExpectedQ.Position.X) < 0.01f && MathF.Abs(nowTipHighQ.Position.Y - 50f) < 0.01f && MathF.Abs(nowTipHighQ.Size.X - 100f) < 0.01f && MathF.Abs(nowTipHighQ.Size.Y - 27f) < 0.01f, $"rect={nowTipHighQ} expected={bungeeTipExpectedQ}");
            await R100Hover(lowNowLocalQ); var nowTipLowQ = Fld<Rect2>(sceneQ, "_chooserLastTooltipRect");
            Check("R101 after30 real hover world(1025,160): false-positive Bungee tooltip gone (empty rect)", nowTipLowQ == default, $"rect={nowTipLowQ}");
            // Real wall-clock Engine._Process path, no manual tick: wait until the sine reaches >70 (full 0..80 range).
            Engine.TimeScale = 1.0; GetTree().Paused = false;
            var wallStartQ = Time.GetTicksMsec();
            while (bungeeQ.State.Altitude < 70f && Time.GetTicksMsec() - wallStartQ < 3500UL) await Frames(1);
            var wallMsQ = Time.GetTicksMsec() - wallStartQ;
            Engine.TimeScale = 0.0; await Frames(2);
            var wallAgeQ = Fld<int>(sceneQ, "_chooserAgeTicks"); var wallTimerQ = bungeeQ.State.StateTimer; var wallAltQ = bungeeQ.State.Altitude; var wallProgressQ = bungeeQ.State.BungeeAnimProgress; var wallElapsedQ = bungeeQ.State.BungeeAnimElapsed;
            var wallClockQ = simClockQ?.Tick ?? -1;
            Check("R101 real Engine.TimeScale=1 _Process wall-clock: single SimClock grows, Bungee timer/alt/progress advance continuously without manual ticks; reaches >70 (full sin0..80 not0..40) within<=3.5s", wallMsQ > 0UL && wallMsQ < 3500UL && wallAgeQ > afterAgeQ && wallTimerQ < 100 && wallAltQ >= 70f && wallAltQ <= 80f && wallProgressQ != afterProgressQ && wallElapsedQ > afterElapsedQ && wallClockQ > entryClockQ && (wallElapsedQ - entryElapsedQ) == 30 + (wallClockQ - entryClockQ), $"wallMs={wallMsQ} age={afterAgeQ}→{wallAgeQ} timer={wallTimerQ} alt={wallAltQ} prog={wallProgressQ:R} elapsed={wallElapsedQ} entryElapsed={entryElapsedQ} simClock={entryClockQ}→{wallClockQ}");
            Check("R101 real-time chooser ticks advance ONLY preview CutScene: Phase stillChooser/TimelineTick4250/runtime gameplay Tick unchanged/BattleTick0/UI Interactive", rtQ.Phase == LevelPhase.Chooser && rtQ.TimelineTick == 4250 && rtQ.BattleTick == 0 && rtQ.Tick == entryTickQ && ChooserPhase(sceneQ) == "Interactive" && rtQ.ChooserSelected.Count == 0, $"phase={rtQ.Phase} timeline={rtQ.TimelineTick} rtTick={rtQ.Tick} battleTick={rtQ.BattleTick} simClock={simClockQ?.Tick} ui={ChooserPhase(sceneQ)} selected={rtQ.ChooserSelected.Count}");
            var highTopQ = bungeeQ.State.Y - wallAltQ + 22f; var highBottomQ = highTopQ + 94f;
            var highDynLocalQ = new Vector2(940f - camQ, 50f); var lowDynLocalQ = new Vector2(1025f - camQ, 160f);
            var highDynHitQ = Call(sceneQ, "ChooserPreviewZombieAt", highDynLocalQ) as Actor; var lowDynHitQ = Call(sceneQ, "ChooserPreviewZombieAt", lowDynLocalQ) as Actor;
            Check("R101 high-altitude>70 dynamic rect moves up (top=72-alt, bottom=166-alt): world(940,50) hits BUNGEE; world(1025,160) misses; rect still110x94 per-type", wallAltQ > 40f && highTopQ < 32f && highBottomQ < 96f && highTopQ <= 50f && highBottomQ > 50f && highDynHitQ == bungeeQ && lowDynHitQ == null && MathF.Abs(bungeeQ.State.X - 20f - camQ - (_wide ? 683f : 550f)) < 0.01f, $"alt={wallAltQ} y={highTopQ:F2}..{highBottomQ:F2} hit940,50={highDynHitQ?.State.Definition.LegacyId ?? "null"} hit1025,160={lowDynHitQ?.State.Definition.LegacyId ?? "null"}");
            await R100Hover(highDynLocalQ); var highDynTipQ = Fld<Rect2>(sceneQ, "_chooserLastTooltipRect");
            Check("R101 high-altitude real hover world(940,50): Bungee tooltip appears at source special top50 x560/693 100x27 (dynamic rect now reaches it)", MathF.Abs(highDynTipQ.Position.X - bungeeTipExpectedQ.Position.X) < 0.01f && MathF.Abs(highDynTipQ.Position.Y - 50f) < 0.01f && MathF.Abs(highDynTipQ.Size.X - 100f) < 0.01f && MathF.Abs(highDynTipQ.Size.Y - 27f) < 0.01f, $"rect={highDynTipQ} expected={bungeeTipExpectedQ}");
            await R100Hover(lowDynLocalQ); var lowDynTipQ = Fld<Rect2>(sceneQ, "_chooserLastTooltipRect");
            Check("R101 high-altitude real hover world(1025,160): no stale Bungee tooltip (empty rect)", lowDynTipQ == default, $"rect={lowDynTipQ}");
            sceneQ.QueueFree(); await Frames(3);

            // ---------- R102 W5M2-R12-MECH-01/DATA-01: natural _Process Intro3970→4250 handoff + chooser30, single preview clock ----------
            var handoffProfile = WriteProfile("W5M2Handoff", 42, false); OS.SetEnvironment("PVZ_PROFILE_PATH", handoffProfile);
            Engine.TimeScale = 0.0; GetTree().Paused = false;
            var sceneH = packed.Instantiate<LevelScene>(); SetFldReal(sceneH, "_levelId", "5-2"); SetFldReal(sceneH, "_seed", 20261277u); AddChild(sceneH); await Frames(4);
            var rtH = Fld<LevelRuntime>(sceneH, "_runtime"); var simH = (SimClock?)Priv(rtH, "_clock") ?? throw new Exception("SimClock missing");
            var bungeeH = ((IEnumerable<Actor>)Call(sceneH, "ActivePreviewActors")!).Cast<Actor>().Single(a => a.State.Definition.LegacyId == "BUNGEE_ZOMBIE");
            rtH.SeekTo(3970); await Frames(2);
            var startElapsedH = bungeeH.State.BungeeAnimElapsed; var startClockH = simH.Tick; var startTickH = rtH.Tick; var startTimelineH = rtH.TimelineTick;
            var invariantH = startElapsedH == 397 && startClockH == 0 && startTickH == 397 && startTimelineH == 3970 && rtH.Phase == LevelPhase.Intro;
            Check("R102 handoff setup SeekTo3970: Intro, runtime Tick397/Timeline3970, SimClock.Tick0, BungeeAnimElapsed397; then real _Process only", invariantH, $"phase={rtH.Phase} tick={startTickH} timeline={startTimelineH} clockTick={startClockH} elapsed={startElapsedH}");
            Engine.TimeScale = 1.0; GetTree().Paused = false;
            var preClockH = startClockH; var preElapsedH = startElapsedH; var preTickH = startTickH; var preTimelineH = startTimelineH; var preAgeH = 0; var transitionFramesH = 0;
            while (rtH.Phase == LevelPhase.Intro && transitionFramesH++ < 600)
            {
                preClockH = simH.Tick; preElapsedH = bungeeH.State.BungeeAnimElapsed; preTickH = rtH.Tick; preTimelineH = rtH.TimelineTick; preAgeH = Fld<int>(sceneH, "_chooserAgeTicks");
                if (preElapsedH != startElapsedH + (preClockH - startClockH)) invariantH = false;
                await Frames(1);
                if (bungeeH.State.BungeeAnimElapsed != startElapsedH + (simH.Tick - startClockH)) invariantH = false;
            }
            var postClockH = simH.Tick; var postElapsedH = bungeeH.State.BungeeAnimElapsed; var postTickH = rtH.Tick; var postTimelineH = rtH.TimelineTick; var postAgeH = Fld<int>(sceneH, "_chooserAgeTicks");
            var postPhaseH = rtH.Phase; var postBattleTickH = rtH.BattleTick; var postTimerH = bungeeH.State.StateTimer; var postAltH = bungeeH.State.Altitude;
            Check("R102 REAL _Process handoff Intro→Chooser has NO double tick: previous frame Intro→post frame PhaseChooser/tick425/timeline4250; preview delta == SimClock tick delta, elapsed==397+SimClock.Tick before/after; no chooser-age preview drive", postPhaseH == LevelPhase.Chooser && postTickH == 425 && postTimelineH == 4250 && preTimelineH < 4250 && preTickH < 425 && invariantH && postClockH > preClockH && (postElapsedH - preElapsedH) == (postClockH - preClockH) && postElapsedH == startElapsedH + (postClockH - startClockH) && preElapsedH == startElapsedH + (preClockH - startClockH), $"frames={transitionFramesH} pre(phase=Intro tick={preTickH} tl={preTimelineH} clock={preClockH} age={preAgeH} elapsed={preElapsedH}) post(phase={postPhaseH} tick={postTickH} tl={postTimelineH} clock={postClockH} age={postAgeH} elapsed={postElapsedH} timer={postTimerH} alt={postAltH}) dClock={postClockH - preClockH} dElapsed={postElapsedH - preElapsedH} invariant={invariantH}");
            var transClockH = postClockH; var transElapsedH = postElapsedH; var transAgeH = postAgeH; var transRuntimeTickH = postTickH; var postFramesH = 0;
            while (Fld<int>(sceneH, "_chooserAgeTicks") < transAgeH + 30 && postFramesH++ < 600)
            {
                await Frames(1);
                if (bungeeH.State.BungeeAnimElapsed != startElapsedH + (simH.Tick - startClockH)) invariantH = false;
            }
            Engine.TimeScale = 0.0; await Frames(2);
            var finalClockH = simH.Tick; var finalElapsedH = bungeeH.State.BungeeAnimElapsed; var finalAgeH = Fld<int>(sceneH, "_chooserAgeTicks"); var finalTickH = rtH.Tick; var finalTimelineH = rtH.TimelineTick; var finalBattleTickH = rtH.BattleTick; var finalPhaseH = rtH.Phase; var finalTimerH = bungeeH.State.StateTimer; var finalAltH = bungeeH.State.Altitude;
            var realAgeDeltaH = finalAgeH - transAgeH; var realClockDeltaH = finalClockH - transClockH;
            Check("R102 real _Process chooser+30 ticks after handoff: every frame elapsed==397+SimClock.Tick; final elapsed==transElapsed+SimClockDelta (single clock, no +1/+2 lead); runtime Tick/Timeline/Battle frozen", realAgeDeltaH >= 30 && realClockDeltaH > 0 && invariantH && finalElapsedH == startElapsedH + (finalClockH - startClockH) && finalElapsedH == transElapsedH + realClockDeltaH && finalTickH == transRuntimeTickH && finalTickH == 425 && finalTimelineH == 4250 && finalBattleTickH == 0 && finalPhaseH == LevelPhase.Chooser && rtH.ChooserSelected.Count == 0, $"framesAfter={postFramesH} trans(clock={transClockH} age={transAgeH} elapsed={transElapsedH}) final(clock={finalClockH} age={finalAgeH} elapsed={finalElapsedH} timer={finalTimerH} alt={finalAltH}) chooserAgeDelta={realAgeDeltaH} simClockDelta={realClockDeltaH} expectedElapsed={startElapsedH + (finalClockH - startClockH)} rtTick={finalTickH} tl={finalTimelineH} battle={finalBattleTickH} phase={finalPhaseH} invariant={invariantH}");
            var beforeManualAgeH = finalAgeH; var beforeManualElapsedH = finalElapsedH; var beforeManualClockH = finalClockH;
            Call(sceneH, "AdvanceChooserForTest", 30); await Frames(2);
            var afterManualAgeH = Fld<int>(sceneH, "_chooserAgeTicks"); var afterManualElapsedH = bungeeH.State.BungeeAnimElapsed; var afterManualClockH = simH.Tick;
            Check("R102 manual chooser30 after real handoff remains exact: age+30, elapsed+30, timer/alt advance, SimClock.Tick frozen, runtime Tick425/Timeline4250/Battle0, UI Interactive", ChooserPhase(sceneH) == "Interactive" && afterManualAgeH == beforeManualAgeH + 30 && afterManualElapsedH == beforeManualElapsedH + 30 && afterManualElapsedH == startElapsedH + (beforeManualClockH - startClockH) + 30 && afterManualClockH == beforeManualClockH && rtH.Tick == 425 && rtH.TimelineTick == 4250 && rtH.BattleTick == 0 && rtH.Phase == LevelPhase.Chooser, $"age={beforeManualAgeH}→{afterManualAgeH} elapsed={beforeManualElapsedH}→{afterManualElapsedH} clockTick={beforeManualClockH}→{afterManualClockH} timer={bungeeH.State.StateTimer} alt={bungeeH.State.Altitude} ui={ChooserPhase(sceneH)} rtTick={rtH.Tick} tl={rtH.TimelineTick}");
            sceneH.QueueFree(); await Frames(3);

            // ---------- R103 W5M2-R13-MECH-01: hitch across4000 (+5 tick frame) then only to4240; UI logical age/no false SlidingOut ----------
            var hitchProfile = WriteProfile("W5M2Hitch", 42, false); OS.SetEnvironment("PVZ_PROFILE_PATH", hitchProfile);
            Engine.TimeScale = 0.0; GetTree().Paused = false;
            var sceneD = packed.Instantiate<LevelScene>(); SetFldReal(sceneD, "_levelId", "5-2"); SetFldReal(sceneD, "_seed", 20261277u); AddChild(sceneD); await Frames(4);
            var rtD = Fld<LevelRuntime>(sceneD, "_runtime"); var simD = (SimClock?)Priv(rtD, "_clock") ?? throw new Exception("SimClock missing");
            var bungeeD = ((IEnumerable<Actor>)Call(sceneD, "ActivePreviewActors")!).Cast<Actor>().Single(a => a.State.Definition.LegacyId == "BUNGEE_ZOMBIE");
            rtD.SeekTo(3970); await Frames(2);
            var startElapsedD = bungeeD.State.BungeeAnimElapsed; var startClockD = simD.Tick; var invariantD = startElapsedD == 397 && startClockD == 0 && rtD.Phase == LevelPhase.Intro;
            var seenUiD = false; var badUiD = false; var monoD = true; var interactiveEntriesD = 0; var lastUiD = "None"; var lastAgeD = 0;
            void SampleD()
            {
                var ui = ChooserPhase(sceneD); var age = Fld<int>(sceneD, "_chooserAgeTicks");
                if (seenUiD && (ui == "SlidingOut" || ui == "None")) badUiD = true;
                if (!seenUiD && ui != "None") seenUiD = true;
                if (seenUiD && ui != "None" && age < lastAgeD) monoD = false;
                if (ui == "Interactive" && lastUiD != "Interactive") interactiveEntriesD++;
                if (ui != "None") lastAgeD = age;
                if (bungeeD.State.BungeeAnimElapsed != startElapsedD + (simD.Tick - startClockD)) invariantD = false;
                lastUiD = ui;
            }
            SampleD();
            Call(sceneD, "_Process", 0.05); SampleD();
            var hitchAgeD = Fld<int>(sceneD, "_chooserAgeTicks"); var hitchUiD = ChooserPhase(sceneD); var hitchTlD = rtD.TimelineTick; var hitchClockD = simD.Tick; var hitchPreviewD = bungeeD.State.BungeeAnimElapsed;
            Check("R103 hitch crossing4000 +5 ticks frame: runtime Intro4020/Tick402/SimClock5/preview402, chooser UI age seeded only logical ticks since4000 =2 (not whole50ms=5), SlidingIn", hitchTlD == 4020 && rtD.Tick == 402 && hitchClockD == 5 && hitchPreviewD == 402 && hitchAgeD == 2 && hitchUiD == "SlidingIn" && !badUiD && invariantD, $"timeline={hitchTlD} rtTick={rtD.Tick} clock={hitchClockD} elapsed={hitchPreviewD} ui={hitchUiD} age={hitchAgeD} bad={badUiD}");
            for (var i = 0; i < 17; i++) { Call(sceneD, "_Process", 0.01); SampleD(); }
            Call(sceneD, "_Process", 0.04); SampleD();
            Call(sceneD, "_Process", 0.01); SampleD();
            var at4240AgeD = Fld<int>(sceneD, "_chooserAgeTicks"); var at4240UiD = ChooserPhase(sceneD);
            Check("R103 hitch sequence 0.05→17x0.01→0.04→0.01 stops at4240: PhaseIntro UI SlidingIn age24, NEVER SlidingOut/None/reopen; preview single clock elapsed424==397+27 invariant", rtD.Phase == LevelPhase.Intro && rtD.TimelineTick == 4240 && simD.Tick == 27 && at4240UiD == "SlidingIn" && at4240AgeD == 24 && !badUiD && monoD && seenUiD && interactiveEntriesD == 0 && invariantD && bungeeD.State.BungeeAnimElapsed == 424, $"phase={rtD.Phase} tl={rtD.TimelineTick} clock={simD.Tick} ui={at4240UiD} age={at4240AgeD} bad={badUiD} mono={monoD} entries={interactiveEntriesD} elapsed={bungeeD.State.BungeeAnimElapsed} invariant={invariantD}");
            Call(sceneD, "_Process", 0.01); SampleD();
            Check("R103 next +0.01 frame at4250: PhaseChooser and UI Interactive age25 same logical tick (one entry, no SlidingOut/None/second Begin); preview elapsed425, runtime Tick425/TL4250/Battle0", rtD.Phase == LevelPhase.Chooser && rtD.TimelineTick == 4250 && rtD.Tick == 425 && rtD.BattleTick == 0 && simD.Tick == 28 && ChooserPhase(sceneD) == "Interactive" && Fld<int>(sceneD, "_chooserAgeTicks") == 25 && !badUiD && monoD && interactiveEntriesD == 1 && invariantD && bungeeD.State.BungeeAnimElapsed == 425, $"phase={rtD.Phase} tl={rtD.TimelineTick} rtTick={rtD.Tick} clock={simD.Tick} ui={ChooserPhase(sceneD)} age={Fld<int>(sceneD, "_chooserAgeTicks")} bad={badUiD} entries={interactiveEntriesD} elapsed={bungeeD.State.BungeeAnimElapsed}");
            sceneD.QueueFree(); await Frames(3);

            // ---------- R103 natural _Process with variable frame rate / jitter (real ProcessFrame, TimeScale varied per frame) ----------
            var jitterProfile = WriteProfile("W5M2Jitter", 42, false); OS.SetEnvironment("PVZ_PROFILE_PATH", jitterProfile);
            Engine.TimeScale = 0.0; GetTree().Paused = false;
            var sceneV = packed.Instantiate<LevelScene>(); SetFldReal(sceneV, "_levelId", "5-2"); SetFldReal(sceneV, "_seed", 20261277u); AddChild(sceneV); await Frames(4);
            var rtV = Fld<LevelRuntime>(sceneV, "_runtime"); var simV = (SimClock?)Priv(rtV, "_clock") ?? throw new Exception("SimClock missing");
            var bungeeV = ((IEnumerable<Actor>)Call(sceneV, "ActivePreviewActors")!).Cast<Actor>().Single(a => a.State.Definition.LegacyId == "BUNGEE_ZOMBIE");
            rtV.SeekTo(3970); await Frames(2);
            var startElapsedV = bungeeV.State.BungeeAnimElapsed; var startClockV = simV.Tick; var invariantV = startElapsedV == 397 && startClockV == 0 && rtV.Phase == LevelPhase.Intro;
            var seenUiV = false; var badUiV = false; var monoV = true; var interactiveEntriesV = 0; var lastUiV = "None"; var lastAgeV = 0;
            void SampleV()
            {
                var ui = ChooserPhase(sceneV); var age = Fld<int>(sceneV, "_chooserAgeTicks");
                if (seenUiV && (ui == "SlidingOut" || ui == "None")) badUiV = true;
                if (!seenUiV && ui != "None") seenUiV = true;
                if (seenUiV && ui != "None" && age < lastAgeV) monoV = false;
                if (ui == "Interactive" && lastUiV != "Interactive") interactiveEntriesV++;
                if (ui != "None") lastAgeV = age;
                if (bungeeV.State.BungeeAnimElapsed != startElapsedV + (simV.Tick - startClockV)) invariantV = false;
                lastUiV = ui;
            }
            SampleV();
            Engine.TimeScale = 1.0; GetTree().Paused = false;
            var scalesV = new[] { 1.0, 2.5, 0.5, 4.0, 1.0, 3.0, 0.75, 1.5 };
            var framesV = 0;
            while (rtV.Phase == LevelPhase.Intro && framesV++ < 600)
            {
                Engine.TimeScale = scalesV[framesV % scalesV.Length];
                await Frames(1); SampleV();
            }
            var transAgeV = Fld<int>(sceneV, "_chooserAgeTicks"); var transClockV = simV.Tick; var transElapsedV = bungeeV.State.BungeeAnimElapsed; var transUiV = ChooserPhase(sceneV);
            Check("R103 natural variable-TimeScale/jitter Process Intro3970→Chooser: PhaseChooser first frame UI Interactive age==logical ticks since4000 (clock-3; may include same-frame extra chooser ticks) and never leads; no SlidingOut/None/reopen; preview single clock invariant", rtV.Phase == LevelPhase.Chooser && transUiV == "Interactive" && transAgeV >= 25 && transAgeV == transClockV - 3 && transClockV > 0 && transElapsedV == startElapsedV + (transClockV - startClockV) && !badUiV && monoV && seenUiV && interactiveEntriesV == 1 && invariantV && rtV.TimelineTick == 4250, $"frames={framesV} phase={rtV.Phase} tl={rtV.TimelineTick} clock={transClockV} elapsed={transElapsedV} ui={transUiV} age={transAgeV} expectedAgeFrom4000={transClockV - 3} bad={badUiV} mono={monoV} entries={interactiveEntriesV} invariant={invariantV}");
            var afterFramesV = 0;
            while (Fld<int>(sceneV, "_chooserAgeTicks") < transAgeV + 30 && afterFramesV++ < 600)
            {
                Engine.TimeScale = scalesV[(framesV + afterFramesV) % scalesV.Length];
                await Frames(1); SampleV();
            }
            Engine.TimeScale = 0.0; await Frames(2); SampleV();
            var finalClockV = simV.Tick; var finalAgeV = Fld<int>(sceneV, "_chooserAgeTicks"); var finalElapsedV = bungeeV.State.BungeeAnimElapsed; var finalUiV = ChooserPhase(sceneV);
            Check("R103 variable-framerate chooser+30: UI age delta == SimClock tick delta, UI Interactive throughout (one entry), no SlidingOut/None/reopen; preview elapsed==397+SimClock.Tick; runtime Tick425/TL4250/Battle0", finalAgeV - transAgeV >= 30 && finalAgeV - transAgeV == finalClockV - transClockV && finalClockV > transClockV && finalUiV == "Interactive" && !badUiV && monoV && interactiveEntriesV == 1 && invariantV && finalElapsedV == startElapsedV + (finalClockV - startClockV) && rtV.Phase == LevelPhase.Chooser && rtV.Tick == 425 && rtV.TimelineTick == 4250 && rtV.BattleTick == 0 && rtV.ChooserSelected.Count == 0, $"framesAfter={afterFramesV} trans(clock={transClockV} age={transAgeV} elapsed={transElapsedV}) final(clock={finalClockV} age={finalAgeV} elapsed={finalElapsedV} ui={finalUiV}) ageDelta={finalAgeV - transAgeV} clockDelta={finalClockV - transClockV} bad={badUiV} entries={interactiveEntriesV} invariant={invariantV} rtTick={rtV.Tick} tl={rtV.TimelineTick} battle={rtV.BattleTick}");
            sceneV.QueueFree(); await Frames(3);

            // ---------- R104 W5M2-R14-MECH-01/DATA-01: 5-1 first-time DaveShift2500 natural _Process (Effective 4000..4250 => Timeline6500..6750) ----------
            var daveShiftProfile = WriteProfile("W5M2DaveShift", 41, false, maxSeedIndex: 32); OS.SetEnvironment("PVZ_PROFILE_PATH", daveShiftProfile);
            Engine.TimeScale = 1.0; GetTree().Paused = false;
            var sceneN = packed.Instantiate<LevelScene>(); SetFldReal(sceneN, "_levelId", "5-1"); SetFldReal(sceneN, "_seed", 20261277u); AddChild(sceneN);
            var rtN = Fld<LevelRuntime>(sceneN, "_runtime");
            var clearedN = 0; var guardN = 0; var firstUiSeenN = false; var badN = false; var badAgeN = false; var monoN = true; var interactiveEntriesN = 0; var lastUiN = "None"; var lastAgeN = 0;
            var firstUiTlN = -1; var firstUiAgeN = -1; var firstUiClockN = -1; var firstUiEffN = -1; var firstUiUiN = "None"; var firstUiOffYN = -1f;
            var saw6500Age0N = false; var seenUiBefore6500N = false; var testedSlidingClickN = false; var clickRejectedSlidingN = false; var clickAcceptedAtChooserN = false;
            var firstChooserAgeN = -1; var firstChooserClockN = -1; var firstChooserEntryClockN = -1; var firstChooserUiN = "None"; var firstChooserTlN = -1; var badIntroInteractiveN = false;
            while (rtN.Phase != LevelPhase.Chooser && guardN++ < 2000)
            {
                if (rtN.DaveDialogueActive)
                {
                    if (rtN.AdvanceDaveDialogue()) clearedN++;
                    await Frames(1); continue;
                }
                await Frames(1);
                if (rtN.DaveDialogueActive) continue;
                var uiN = ChooserPhase(sceneN); var ageN = Fld<int>(sceneN, "_chooserAgeTicks"); var tlN = rtN.TimelineTick; var effN = rtN.EffectiveCutsceneTick;
                if (!firstUiSeenN && uiN != "None") { firstUiSeenN = true; firstUiTlN = tlN; firstUiAgeN = ageN; firstUiClockN = rtN.SimulationClockTick; firstUiEffN = effN; firstUiUiN = uiN; firstUiOffYN = (float)Call(sceneN, "ChooserPanelOffsetY")!; }
                if (firstUiSeenN && (uiN == "SlidingOut" || uiN == "None")) badN = true;
                if (firstUiSeenN && uiN != "None" && ageN < lastAgeN) monoN = false;
                if (uiN == "Interactive" && lastUiN != "Interactive") { interactiveEntriesN++; if (rtN.Phase == LevelPhase.Intro) badIntroInteractiveN = true; }
                if (uiN != "None") lastAgeN = ageN; lastUiN = uiN;
                if (uiN != "None" && tlN < 6500) seenUiBefore6500N = true;
                if (tlN == 6500 && uiN == "SlidingIn" && ageN == 0) saw6500Age0N = true;
                if (uiN != "None" && rtN.Phase == LevelPhase.Intro)
                {
                    var expIntroAgeN = Math.Clamp((effN - 4000) / 10, 0, 25);
                    if (ageN != expIntroAgeN || uiN != "SlidingIn") badAgeN = true;
                }
                if (uiN == "SlidingIn" && !testedSlidingClickN)
                {
                    testedSlidingClickN = true;
                    var sunIdxN = Fld<int>(SeedById(sceneN, "SUNFLOWER"), "SeedIndex"); var centerN0 = (Vector2)Call(sceneN, "ChooserSlotCenterForTest", sunIdxN)!; var beforeBankN = BankCount(sceneN); var downN0 = (bool)Call(sceneN, "HandleChooserPointerDown", centerN0)!;
                    clickRejectedSlidingN = !downN0 && beforeBankN == 0 && BankCount(sceneN) == 0 && Selection(sceneN).Count == 0 && rtN.Phase == LevelPhase.Intro;
                }
                if (rtN.Phase == LevelPhase.Chooser)
                {
                    firstChooserTlN = tlN; firstChooserUiN = uiN; firstChooserAgeN = ageN; firstChooserClockN = rtN.SimulationClockTick; firstChooserEntryClockN = rtN.ChooserEntrySimClockTick;
                    var expChooserAgeN = 25 + Math.Max(0, firstChooserClockN - firstChooserEntryClockN); if (ageN != expChooserAgeN || uiN != "Interactive") badAgeN = true;
                    break;
                }
            }
            Engine.TimeScale = 0.0; await Frames(1);
            var sunIdxNAccept = Fld<int>(SeedById(sceneN, "SUNFLOWER"), "SeedIndex"); var centerN1 = (Vector2)Call(sceneN, "ChooserSlotCenterForTest", sunIdxNAccept)!; var downN1 = (bool)Call(sceneN, "HandleChooserPointerDown", centerN1)!;
            clickAcceptedAtChooserN = downN1 && rtN.Phase == LevelPhase.Chooser && BankCount(sceneN) == 1 && Selection(sceneN).Contains("SUNFLOWER");
            Check("R104/M3 5-1 first-time natural (TimeScale1 before AddChild, Dave variant first-1201 shift2500, dialogue cleared4, pool33): first chooser UI in slide window timeline>=6500 is SlidingIn age=(Effective-4000)/10<25/offsetY>0, no UI before6500, never Intro/Interactive; click during slide rejected", clearedN == 4 && rtN.DaveShiftTicks == 2500 && rtN.DaveVariantId.Contains("1201", StringComparison.Ordinal) && rtN.ChooserPoolSeedIds.Count == 33 && firstUiSeenN && firstUiTlN >= 6500 && firstUiEffN >= 4000 && (firstUiTlN - 6500) == (firstUiEffN - 4000) && (firstUiEffN - 4000) % 10 == 0 && firstUiAgeN == (firstUiEffN - 4000) / 10 && firstUiAgeN == (firstUiTlN - 6500) / 10 && firstUiAgeN >= 0 && firstUiAgeN < 25 && firstUiUiN == "SlidingIn" && firstUiOffYN > 0f && !seenUiBefore6500N && testedSlidingClickN && clickRejectedSlidingN && !badIntroInteractiveN && !badN && monoN && !badAgeN, $"daveVariant={rtN.DaveVariantId} shift={rtN.DaveShiftTicks} cleared={clearedN} pool={rtN.ChooserPoolSeedIds.Count} firstUi(tl={firstUiTlN} eff={firstUiEffN} clock={firstUiClockN} ui={firstUiUiN} age={firstUiAgeN} offY={firstUiOffYN:F2}) saw6500Age0={saw6500Age0N} before6500={seenUiBefore6500N} badIntroInteractive={badIntroInteractiveN} bad={badN} badAge={badAgeN} mono={monoN} clickRejected={clickRejectedSlidingN} guard={guardN}");
            Check("R104 5-1 natural first PhaseChooser at Timeline6750/Effective4250: UI Interactive age =25+(same-frame post-entry ticks) (normally25), aligns logical clock; no SlidingOut/None/reopen; real seed click now accepted SUNFLOWER bank1", rtN.Phase == LevelPhase.Chooser && firstChooserTlN == 6750 && firstChooserUiN == "Interactive" && firstChooserEntryClockN > 0 && firstChooserAgeN == 25 + Math.Max(0, firstChooserClockN - firstChooserEntryClockN) && firstChooserAgeN >= 25 && clickAcceptedAtChooserN && BankCount(sceneN) == 1 && Selection(sceneN).SequenceEqual(new[] { "SUNFLOWER" }) && !badN && monoN && interactiveEntriesN == 1 && rtN.TimelineTick == 6750 && rtN.EffectiveCutsceneTick == 4250 && rtN.BattleTick == 0, $"phase={rtN.Phase} tl={rtN.TimelineTick} eff={rtN.EffectiveCutsceneTick} clock={firstChooserClockN} entryClock={firstChooserEntryClockN} ui={firstChooserUiN} age={firstChooserAgeN} expected={25 + Math.Max(0, firstChooserClockN - firstChooserEntryClockN)} ring={!badN}/mono{monoN}/entries{interactiveEntriesN} clickAccepted={clickAcceptedAtChooserN} bank={BankCount(sceneN)} sel=[{string.Join(",", Selection(sceneN))}]");
            sceneN.QueueFree(); await Frames(3);

            // ---------- R104 single huge frame crosses entire 4000..4250 slide window: overshoot ticks included in UI age ----------
            var overshootProfile = WriteProfile("W5M2Overshoot", 42, false); OS.SetEnvironment("PVZ_PROFILE_PATH", overshootProfile);
            Engine.TimeScale = 0.0; GetTree().Paused = false;
            var sceneO = packed.Instantiate<LevelScene>(); SetFldReal(sceneO, "_levelId", "5-2"); SetFldReal(sceneO, "_seed", 20261277u); AddChild(sceneO); await Frames(4);
            var rtO = Fld<LevelRuntime>(sceneO, "_runtime"); var simO = (SimClock?)Priv(rtO, "_clock") ?? throw new Exception("SimClock missing"); var bungeeO = ((IEnumerable<Actor>)Call(sceneO, "ActivePreviewActors")!).Cast<Actor>().Single(a => a.State.Definition.LegacyId == "BUNGEE_ZOMBIE");
            rtO.SeekTo(3970); await Frames(2); var startElapsedO = bungeeO.State.BungeeAnimElapsed; var startClockO = simO.Tick;
            Call(sceneO, "_Process", 0.30);
            var clockO = simO.Tick; var entryClockO = rtO.ChooserEntrySimClockTick; var ageO = Fld<int>(sceneO, "_chooserAgeTicks"); var uiO = ChooserPhase(sceneO); var elapsedO = bungeeO.State.BungeeAnimElapsed;
            Check("R104 OBS-01 single frame +30 ticks crosses whole slide+entry: SimClock30, entryClock28, Timeline4250, PhaseChooser UI Interactive age27 == clock-slideStart(3) not old25; extra post-entry ticks counted; preview elapsed427; runtime Tick425/Battle0", rtO.Phase == LevelPhase.Chooser && rtO.TimelineTick == 4250 && rtO.Tick == 425 && rtO.BattleTick == 0 && clockO == 30 && entryClockO == 28 && ageO == 27 && uiO == "Interactive" && elapsedO == startElapsedO + (clockO - startClockO) && elapsedO == 427, $"clock={clockO} entryClock={entryClockO} timeline={rtO.TimelineTick} rtTick={rtO.Tick} age={ageO} ui={uiO} elapsed={elapsedO} startElapsed={startElapsedO} startClock={startClockO}");
            Call(sceneO, "_Process", 0.01); var ageO2 = Fld<int>(sceneO, "_chooserAgeTicks"); var clockO2 = simO.Tick; var elapsedO2 = bungeeO.State.BungeeAnimElapsed;
            Check("R104 OBS-01 next +0.01 tick keeps age aligned (age28==clock31-slideStart3), preview elapsed428, runtime Tick425/Timeline4250/Battle0", clockO2 == 31 && ageO2 == 28 && ChooserPhase(sceneO) == "Interactive" && elapsedO2 == 428 && rtO.Tick == 425 && rtO.TimelineTick == 4250 && rtO.BattleTick == 0 && rtO.Phase == LevelPhase.Chooser, $"clock={clockO2} age={ageO2} ui={ChooserPhase(sceneO)} elapsed={elapsedO2} rtTick={rtO.Tick} tl={rtO.TimelineTick}");
            sceneO.QueueFree(); await Frames(3);

            // ---------- R104 TimeScale20 natural from tick0 (huge-frame chooser overshoot; 5-2 baseline) ----------
            var scale20Profile = WriteProfile("W5M2Scale20", 42, false); OS.SetEnvironment("PVZ_PROFILE_PATH", scale20Profile);
            Engine.TimeScale = 0.0; GetTree().Paused = false;
            var sceneT = packed.Instantiate<LevelScene>(); SetFldReal(sceneT, "_levelId", "5-2"); SetFldReal(sceneT, "_seed", 20261277u);
            Engine.TimeScale = 20.0; GetTree().Paused = false; AddChild(sceneT);
            var rtT = Fld<LevelRuntime>(sceneT, "_runtime"); var simT = (SimClock?)Priv(rtT, "_clock") ?? throw new Exception("SimClock missing"); var bungeeT = ((IEnumerable<Actor>)Call(sceneT, "ActivePreviewActors")!).Cast<Actor>().Single(a => a.State.Definition.LegacyId == "BUNGEE_ZOMBIE");
            var startElapsedT = bungeeT.State.BungeeAnimElapsed; var startClockT = simT.Tick; var startTimelineT = rtT.TimelineTick; var slideStartClockT = startClockT + (4000 - startTimelineT) / 10;
            var firstUiSeenT = false; var firstUiClockT = -1; var firstUiAgeT = -1; var firstUiUiT = "None"; var badT = false; var monoT = true; var lastAgeT = 0; var entriesT = 0; var lastUiT = "None";
            var firstChooserClockT = -1; var firstChooserAgeT = -1; var firstChooserUiT = "None"; var guardT = 0;
            while (rtT.Phase != LevelPhase.Chooser && guardT++ < 300)
            {
                await Frames(1);
                var uiT = ChooserPhase(sceneT); var ageT = Fld<int>(sceneT, "_chooserAgeTicks");
                if (!firstUiSeenT && uiT != "None") { firstUiSeenT = true; firstUiClockT = rtT.SimulationClockTick; firstUiAgeT = ageT; firstUiUiT = uiT; }
                if (firstUiSeenT && (uiT == "SlidingOut" || uiT == "None")) badT = true;
                if (firstUiSeenT && uiT != "None" && ageT < lastAgeT) monoT = false;
                if (uiT == "Interactive" && lastUiT != "Interactive") entriesT++;
                if (uiT != "None") lastAgeT = ageT; lastUiT = uiT;
                if (uiT != "None" && ageT != rtT.SimulationClockTick - slideStartClockT) badT = true;
                if (rtT.Phase == LevelPhase.Chooser)
                {
                    firstChooserClockT = rtT.SimulationClockTick; firstChooserAgeT = ageT; firstChooserUiT = uiT;
                    if (ageT != rtT.SimulationClockTick - slideStartClockT) badT = true;
                    break;
                }
            }
            Engine.TimeScale = 0.0; await Frames(2);
            var finalElapsedT = bungeeT.State.BungeeAnimElapsed;
            Check("R104 TimeScale20 natural from tick0 5-2: first visible/chooser frame overshoots slide+entry; UI age == clock-slideStartClock (no -5 undercount), Interactive; preview elapsed==SimClock; no SlidingOut/None/reopen; runtime Tick425/Timeline4250", firstUiSeenT && firstUiClockT >= slideStartClockT && firstUiAgeT == firstUiClockT - slideStartClockT && firstChooserUiT == "Interactive" && firstChooserClockT > slideStartClockT + 25 && firstChooserAgeT == firstChooserClockT - slideStartClockT && firstChooserAgeT > 25 && !badT && monoT && entriesT == 1 && finalElapsedT == startElapsedT + (simT.Tick - startClockT) && rtT.Phase == LevelPhase.Chooser && rtT.Tick == 425 && rtT.TimelineTick == 4250 && rtT.BattleTick == 0 && rtT.ChooserSelected.Count == 0, $"start(clock={startClockT} tl={startTimelineT} elapsed={startElapsedT}) slideStartClock={slideStartClockT} firstUi(clock={firstUiClockT} age={firstUiAgeT} ui={firstUiUiT}) chooser(clock={firstChooserClockT} age={firstChooserAgeT} ui={firstChooserUiT}) expectedAge={firstChooserClockT - slideStartClockT} bad={badT} mono={monoT} entries={entriesT} elapsed={finalElapsedT} simClock={simT.Tick} tl={rtT.TimelineTick} rtTick={rtT.Tick} frames={guardT}");
            sceneT.QueueFree(); await Frames(3);
        }
        catch (Exception e) { Check("probe run completed without exception", false, e.ToString()); }
        finally { GD.Print($"R93M2 SUMMARY tag={_tag} wide={(_wide ? 1 : 0)} pass={_passed} fail={_failed} out={_outDir}"); Engine.TimeScale = 1.0; _tree.Quit(); }
    }
}
