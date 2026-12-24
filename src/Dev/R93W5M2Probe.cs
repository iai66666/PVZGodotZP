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

    private string WriteProfile(string name, int level, bool finished, string language = "en")
    {
        var data = GameDataLoader.LoadEmbedded();
        var list = data.Plants.Where(p => finished || p.SeedIndex <= 33).Select(p => p.Id).Distinct().ToList();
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
            Check("only 5-1+5-2 routed among5x; 5-3..5-9 pending v2; 5-10 cap false; 5-1 pool33 no pot/next5-2 unchanged", impl5.SequenceEqual(new[] { "5-1", "5-2" }) && !LevelSceneRoute.IsImplemented("5-3", data) && !LevelSceneRoute.IsImplemented("5-10", data) && d51.SchemaVersion == 3 && d51.SeedBank.Chooser!.Pool.Count == 33 && !d51.SeedBank.Chooser.Pool.Contains("FLOWER_POT") && d51.NextLevel == "5-2" && d51.Intro is not null && d51.Music.Track == "grazetheroof" && LevelSceneRoute.IsImplemented("4-10", data), $"impl5=[{string.Join(",", impl5)}] impl53={LevelSceneRoute.IsImplemented("5-3", data)} impl510={LevelSceneRoute.IsImplemented("5-10", data)}");
            Check("advisor roof flags source: no pot except FLOWER_POT; Torchwood recommended but roof auto-weight0", SeedChooserAdvisor.NotRecommendedForLevel(d52, "FLOWER_POT") == SeedRecommendationFlags.None && SeedChooserAdvisor.NotRecommendedForLevel(d52, "PUFF_SHROOM") == SeedRecommendationFlags.Nocturnal && SeedChooserAdvisor.NotRecommendedForLevel(d52, "PLANTERN") == SeedRecommendationFlags.NeedsFog && SeedChooserAdvisor.NotRecommendedForLevel(d52, "SPIKEWEED") == SeedRecommendationFlags.OnRoof && SeedChooserAdvisor.NotRecommendedForLevel(d52, "LILY_PAD") == SeedRecommendationFlags.NeedsPool && SeedChooserAdvisor.CrazyDaveSeedWeights(d52, data)["TORCHWOOD"] == 0);
            Check("P_34 FLOWER_POT implemented; P_35 KERNEL_PULT remains dataOnly (M3)", catalog.Get("P_34").Status == ActorImplementationStatus.Implemented && catalog.Get("P_35").Status == ActorImplementationStatus.DataOnly);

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
            await ClickStart(scene); var locEn = Fld<LevelLocalization>(scene, "_loc"); var sunWarn = Fld<string>(scene, "_chooserWarningKey"); var sunMsg = Fld<string>(scene, "_chooserWarningMessageText"); var freshQueueCount = ((ICollection)Priv(scene, "_chooserWarningQueue")!).Count;
            Check("R95 R2-DATA-F1 fresh Start no-sun/no-pot => first SUN warning official EN, queue has2 ordered warnings; phase Chooser/Interactive/unconfirmed", sunWarn == "SEED_CHOOSER_SUN_WARNING" && sunMsg == "You haven't chosen any sun producing plants, are you sure you want to continue?" && freshQueueCount == 2 && rt.Phase == LevelPhase.Chooser && ChooserPhase(scene) == "Interactive" && rt.ChooserSelected.Count == 0, $"key={sunWarn} text='{sunMsg}' queue={freshQueueCount} phase={rt.Phase} ui={ChooserPhase(scene)}");
            await Shot("04a_start_sun_warning_modal");
            var sunLineCount = Fld<int>(scene, "_chooserLastWarningLineCount"); var sunMaxLineWidth = Fld<float>(scene, "_chooserLastWarningMaxLineWidth");
            Check("R95 modal long official SUN sentence wraps inside420px body (not clipped; >=2 lines)", sunLineCount >= 2 && sunMaxLineWidth <= 420.01f, $"lines={sunLineCount} maxLineWidth={sunMaxLineWidth}");
            var yesCenterFresh = ((Rect2)Call(scene, "ChooserWarningYesRect")!).GetCenter(); Call(scene, "HandleChooserPointerDown", yesCenterFresh); await Frames(1);
            var roofWarn = Fld<string>(scene, "_chooserWarningKey"); var roofMsg = Fld<string>(scene, "_chooserWarningMessageText"); var warningIndexAfterSunYes = Fld<int>(scene, "_chooserWarningIndex");
            Check("R95 R2-DATA-F1 fresh SUN YES → continues to ROOF warning (official EN), index2/2, still Chooser/Interactive/unconfirmed same6; YES did not jump to LawnLay", roofWarn == "SEED_CHOOSER_ROOF_WARNING" && roofMsg == "Are you sure want to play this level without flower pots?" && warningIndexAfterSunYes == 1 && locEn.Text("DIALOG_WARNING", string.Empty) == "Warning" && locEn.Text("DIALOG_BUTTON_YES", string.Empty) == "YES" && locEn.Text("REPICK_BUTTON", string.Empty) == "Re-pick" && rt.Phase == LevelPhase.Chooser && ChooserPhase(scene) == "Interactive" && Selection(scene).SequenceEqual(noSunNoPotSel) && rt.ChooserSelected.Count == 0, $"warningKey={roofWarn} text='{roofMsg}' index={warningIndexAfterSunYes} phase={rt.Phase} ui={ChooserPhase(scene)} confirmed={rt.ChooserSelected.Count}");
            await Shot("04b_roof_after_sun_yes");
            var noCenter = ((Rect2)Call(scene, "ChooserWarningNoRect")!).GetCenter();
            Call(scene, "HandleChooserPointerDown", noCenter); await Frames(1);
            Check("R95 ROOF Repick button after SUN YES => dismiss queue, return Interactive chooser, same6 picks, not confirmed", Fld<string>(scene, "_chooserWarningKey").Length == 0 && Fld<string>(scene, "_chooserWarningMessageText").Length == 0 && rt.Phase == LevelPhase.Chooser && ChooserPhase(scene) == "Interactive" && Selection(scene).Count == 6 && rt.ChooserSelected.Count == 0, $"key='{Fld<string>(scene, "_chooserWarningKey")}' phase={rt.Phase} ui={ChooserPhase(scene)} selected={Selection(scene).Count}");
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

            // ---------- finished-adventure replay: full intro → chooser; Dave auto-picks3 locked; flash; replay30; upgrade warning ----------
            var replayProfile = WriteProfile("W5M2Replay", 42, true); OS.SetEnvironment("PVZ_PROFILE_PATH", replayProfile);
            var scene2 = packed.Instantiate<LevelScene>(); SetFldReal(scene2, "_levelId", "5-2"); SetFldReal(scene2, "_seed", Seed); AddChild(scene2); await Frames(4);
            var rt2 = Fld<LevelRuntime>(scene2, "_runtime");
            Check("R94 replay5-2 boot also Phase Intro (no Dave, street/house live), not direct chooser", rt2.Phase == LevelPhase.Intro && rt2.IntroEndTick == 6000 && rt2.DaveShiftTicks == 0 && rt2.StreetSlots.Count > 0 && !string.IsNullOrWhiteSpace(rt2.HouseLabel), $"phase={rt2.Phase} introEnd={rt2.IntroEndTick} street={rt2.StreetSlots.Count} house='{rt2.HouseLabel}'");
            await AdvanceIntroToChooser(scene2, rt2);
            var picked = ChooserSeeds(scene2).Cast<object>().Where(x => Fld<bool>(x, "CrazyDavePicked")).ToList(); var pickedIds = picked.Select(x => Fld<string>(x, "SeedId")).ToList();
            var pickedBySlot = picked.OrderBy(x => Fld<int>(x, "SeedIndexInBank")).Select(x => Fld<string>(x, "SeedId")).ToList();
            var expectedPicks = SeedChooserAdvisor.CrazyDavePickSeeds(d52, data, rt2.Seed, availableSeedIds: rt2.ChooserPoolSeedIds);
            Check("finished-adventure replay => source CrazyDave auto-picks3 cards in bank (locked), equal weighted level-RNG model; no player input", rt2.ChooserAdventureReplay && picked.Count == 3 && BankCount(scene2) == 3 && picked.All(x => SeedState(x) == "InBank") && pickedBySlot.SequenceEqual(expectedPicks) && Selection(scene2).SequenceEqual(expectedPicks), $"bank=[{string.Join(",", pickedBySlot)}] model=[{string.Join(",", expectedPicks)}] pool={rt2.ChooserPoolSeedIds.Count} bankCount={BankCount(scene2)} selected=[{string.Join(",", Selection(scene2))}]");
            var replayWeights = SeedChooserAdvisor.CrazyDaveSeedWeights(d52, data, rt2.ChooserPoolSeedIds);
            Check("Roof replay auto-pick TORCHWOOD weight0 and never selected; picks exclude not-recommended/upgrades", !pickedIds.Contains("TORCHWOOD") && replayWeights["TORCHWOOD"] == 0 && pickedIds.All(id => SeedChooserAdvisor.NotRecommendedToPick(d52, id, Array.Empty<string>()) == SeedRecommendationFlags.None && !SeedChooserAdvisor.IsUpgradeSeed(id)), $"picked=[{string.Join(",", pickedIds)}] pool={rt2.ChooserPoolSeedIds.Count} torchwoodWeight={replayWeights["TORCHWOOD"]}");
            await Shot("08_replay_dave_autopicks");
            var daveSeed = picked[0]; var dsx = Fld<int>(daveSeed, "X"); var dsy = Fld<int>(daveSeed, "Y"); var daveCenter = new Vector2(dsx + 25f, dsy + 35f);
            SetFldReal(scene2, "_chooserPointer", daveCenter); ((CanvasItem)Priv(scene2, "_hudLayer")!).QueueRedraw(); await Frames(2);
            var daveHoverBefore = Fld<string>(scene2, "_chooserLastTooltipWarningKey"); var daveTextBefore = Fld<string>(scene2, "_chooserLastTooltipWarningText"); var daveColorBefore = Fld<Color>(scene2, "_chooserLastTooltipWarningColor");
            Check("R94 VIS-01 hover Dave-picked bank card => real EN 'Crazy Dave chose this' red warning (priority over rec flags)", daveHoverBefore == "CRAZY_DAVE_WANTS" && daveTextBefore == "Crazy Dave chose this" && daveColorBefore.R > 0.99f && daveColorBefore.G < 0.01f, $"warning={daveHoverBefore} text='{daveTextBefore}' color={daveColorBefore}");
            Call(scene2, "HandleChooserPointerDown", daveCenter); await Frames(1);
            var flash70 = Fld<int>(scene2, "_chooserTooltipWarningFlashCounter"); var flashColor70 = Fld<Color>(scene2, "_chooserLastTooltipWarningColor");
            Check("R94 MECH-02 Dave-locked real click: keeps InBank/bank3, buzzer, FlashWarning counter=70, color red at70%20=10", BankCount(scene2) == 3 && SeedState(daveSeed) == "InBank" && Selection(scene2).SequenceEqual(expectedPicks) && flash70 == 70 && flashColor70.R > 0.99f && flashColor70.G < 0.01f, $"bank={BankCount(scene2)} state={SeedState(daveSeed)} counter={flash70} color={flashColor70}");
            await Shot("09_replay_dave_locked_flash70_red");
            await AdvanceChooser(scene2, 1); var flash69 = Fld<int>(scene2, "_chooserTooltipWarningFlashCounter"); var col69 = Fld<Color>(scene2, "_chooserLastTooltipWarningColor");
            await AdvanceChooser(scene2, 9); var flash60 = Fld<int>(scene2, "_chooserTooltipWarningFlashCounter"); var col60 = Fld<Color>(scene2, "_chooserLastTooltipWarningColor");
            await AdvanceChooser(scene2, 10); var flash50 = Fld<int>(scene2, "_chooserTooltipWarningFlashCounter"); var col50 = Fld<Color>(scene2, "_chooserLastTooltipWarningColor");
            await AdvanceChooser(scene2, 10); var flash40 = Fld<int>(scene2, "_chooserTooltipWarningFlashCounter"); var col40 = Fld<Color>(scene2, "_chooserLastTooltipWarningColor");
            await Shot("09b_replay_dave_flash40_black");
            await AdvanceChooser(scene2, 40); var flash0 = Fld<int>(scene2, "_chooserTooltipWarningFlashCounter"); var col0 = Fld<Color>(scene2, "_chooserLastTooltipWarningColor");
            Check("R94 MECH-02 FlashWarning timeline: 70→69 black(counter%20<10), 69→60 black, 50 red, 40 black, →0 red again", flash69 == 69 && col69.R < 0.01f && col69.G < 0.01f && flash60 == 60 && col60.R < 0.01f && flash50 == 50 && col50.R > 0.99f && col50.G < 0.01f && flash40 == 40 && col40.R < 0.01f && col40.G < 0.01f && flash0 == 0 && col0.R > 0.99f && col0.G < 0.01f, $"69={flash69}/{col69} 60={flash60}/{col60} 50={flash50}/{col50} 40={flash40}/{col40} 0={flash0}/{col0}");
            await Shot("09c_replay_dave_flash0_red");

            // R95 R2-DATA-F1: real replay pool49 adds TWIN_SUNFLOWER(no SUNFLOWER) + WINTER_MELON(no MELON_PULT) + FLOWER_POT.
            foreach (var extra in new[] { "TWIN_SUNFLOWER", "FLOWER_POT", "WINTER_MELON" }) await PickSeedUi(scene2, extra);
            Check("R95 replay pool49 add3 real pointer picks => bank6 incl TWIN_SUNFLOWER/FLOWER_POT/WINTER_MELON without SUNFLOWER/MELON_PULT: TWO upgrade warnings queued", BankCount(scene2) == 6 && Selection(scene2).Contains("WINTER_MELON") && Selection(scene2).Contains("FLOWER_POT") && Selection(scene2).Contains("TWIN_SUNFLOWER") && !Selection(scene2).Contains("SUNFLOWER") && !Selection(scene2).Contains("MELON_PULT"), $"bank={BankCount(scene2)} selected=[{string.Join(",", Selection(scene2))}]");
            await ClickStart(scene2); var upWarn = Fld<string>(scene2, "_chooserWarningKey"); var upMsg = Fld<string>(scene2, "_chooserWarningMessageText"); var replayQueueCount = ((ICollection)Priv(scene2, "_chooserWarningQueue")!).Count;
            Check("R95 replay Start first upgrade warning = WINTER_MELON/MELON_PULT (source pair order; queue2), official template substituted, phase Chooser/Interactive/unconfirmed", upWarn == "SEED_CHOOSER_UPGRADE_WARNING" && upMsg.Contains("Winter Melon", StringComparison.Ordinal) && upMsg.Contains("Melon-pult", StringComparison.Ordinal) && upMsg.StartsWith("Are you sure you want to use the ", StringComparison.Ordinal) && !upMsg.Contains('{') && replayQueueCount == 2 && rt2.Phase == LevelPhase.Chooser && ChooserPhase(scene2) == "Interactive" && rt2.ChooserSelected.Count == 0, $"warningKey={upWarn} text='{upMsg}' queue={replayQueueCount} phase={rt2.Phase} ui={ChooserPhase(scene2)}");
            await Shot("10a_upgrade_warning_winter_melon");
            var yesCenter = ((Rect2)Call(scene2, "ChooserWarningYesRect")!).GetCenter(); Call(scene2, "HandleChooserPointerDown", yesCenter); await Frames(1);
            var secondWarn = Fld<string>(scene2, "_chooserWarningKey"); var secondMsg = Fld<string>(scene2, "_chooserWarningMessageText"); var secondIndex = Fld<int>(scene2, "_chooserWarningIndex");
            Check("R95 R2-DATA-F1 replay first Upgrade YES → continues to SECOND Upgrade warning TWIN_SUNFLOWER/SUNFLOWER, index2/2, stays Chooser/Interactive/unconfirmed", secondWarn == "SEED_CHOOSER_UPGRADE_WARNING" && secondMsg.Length > 40 && secondMsg != upMsg && secondMsg.Contains("Twin Sunflower", StringComparison.Ordinal) && secondMsg.Contains(" without the ", StringComparison.Ordinal) && !secondMsg.Contains('{') && secondIndex == 1 && rt2.Phase == LevelPhase.Chooser && ChooserPhase(scene2) == "Interactive" && rt2.ChooserSelected.Count == 0, $"warningKey={secondWarn} text='{secondMsg}' index={secondIndex} phase={rt2.Phase} ui={ChooserPhase(scene2)} confirmed={rt2.ChooserSelected.Count}");
            await Shot("10b_upgrade_warning_twin_sunflower_after_yes");
            Call(scene2, "HandleChooserPointerDown", yesCenter); await Frames(1);
            Check("R95 replay second Upgrade YES (queue exhausted) → confirms/leaves Chooser; warning/message/queue cleared; selected has TWIN_SUNFLOWER+WINTER_MELON", Fld<string>(scene2, "_chooserWarningKey").Length == 0 && Fld<string>(scene2, "_chooserWarningMessageText").Length == 0 && ((ICollection)Priv(scene2, "_chooserWarningQueue")!).Count == 0 && rt2.Phase is LevelPhase.LawnLay or LevelPhase.ReadySetPlant && rt2.ChooserSelected.Contains("WINTER_MELON") && rt2.ChooserSelected.Contains("TWIN_SUNFLOWER"), $"key='{Fld<string>(scene2, "_chooserWarningKey")}' phase={rt2.Phase} selected=[{string.Join(",", rt2.ChooserSelected)}]");
            await AdvanceChooser(scene2, 120);
            var replayGuard = 0; while (rt2.Phase != LevelPhase.Battle && replayGuard++ < 100000) rt2.SeekTo(rt2.TimelineTick + 1); await Frames(3);
            var replaySchedule = rt2.WaveSchedule; var replayPoints = replaySchedule.Points!; var replayFlags = replaySchedule.Flags.Select((flag, i) => (flag, i)).Where(t => t.flag).Select(t => t.i).ToArray();
            var replayBaseOk = replayPoints.Budgets.Count == 30 && replayPoints.Budgets.All(b => b.BasePoints == b.Index * 2 / 5 + 1 && b.IntroZombieTypeIndex < 0);
            Check("R94 DATA-F2 finished5-2 full replay reaches Battle with30 waves/30 budgets/30 plan; flags[9,19,29]; points=aWave*2/5+1 (wave10=5); no introduced zombie; first-time control20", rt2.Phase == LevelPhase.Battle && rt2.WaveCount == 30 && rt2.WaveZombiePlan.Count == 30 && replaySchedule.WaveCount == 30 && replayBaseOk && replayFlags.SequenceEqual(new[] { 9, 19, 29 }) && replayPoints.Budgets[10].BasePoints == 5 && replayPoints.Budgets[29].IsFlag && d52.Waves.Count == 20 && d52.Waves.Points.Budgets[9].BasePoints == 4, $"phase={rt2.Phase} actualWaves={rt2.WaveCount} planWaves={rt2.WaveZombiePlan.Count} budgets={replayPoints.Budgets.Count} flags=[{string.Join(",", replayFlags)}] base10={replayPoints.Budgets[10].BasePoints} base29={replayPoints.Budgets[29].BasePoints} firstTimeWaves={d52.Waves.Count} guard={replayGuard} music={rt2.Audio.LastMusicTrack}");
            await Shot("11_replay_battle_30waves");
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
            var cnNoCenter = ((Rect2)Call(scene3, "ChooserWarningNoRect")!).GetCenter(); Call(scene3, "HandleChooserPointerDown", cnNoCenter); await Frames(1);
            Check("R94 CN Re-pick dismisses warning, returns Interactive Chooser with same6, not confirmed", Fld<string>(scene3, "_chooserWarningKey").Length == 0 && ChooserPhase(scene3) == "Interactive" && rt3.Phase == LevelPhase.Chooser && Selection(scene3).Count == 6 && rt3.ChooserSelected.Count == 0, $"key='{Fld<string>(scene3, "_chooserWarningKey")}' ui={ChooserPhase(scene3)} selected={Selection(scene3).Count}");
            scene3.QueueFree(); await Frames(2);

            // ---------- R95 mechanism: finished5-1 replay uses actual HasSeedType pool49 incl FLOWER_POT → ROOF warning rescued ----------
            var actualPool51 = data.Plants.Select(plant => plant.Id).ToList();
            var replaySeed51 = Seed; var auto51 = new List<string>(); var found51 = false;
            for (var candidate = Seed; candidate < Seed + 200; candidate++)
            {
                var trial = SeedChooserAdvisor.CrazyDavePickSeeds(d51, data, candidate, availableSeedIds: actualPool51);
                if (!trial.Contains("FLOWER_POT")) { replaySeed51 = candidate; auto51 = trial; found51 = true; break; }
            }
            Check("R95 mechanism setup: found finished5-1 seed whose auto3 excludes FLOWER_POT; static data pool33 lacks POT while actual unlocked pool49 has it", found51 && auto51.Count == 3 && !auto51.Contains("FLOWER_POT") && d51.SeedBank.Chooser!.Pool.Count == 33 && !d51.SeedBank.Chooser.Pool.Contains("FLOWER_POT") && actualPool51.Count == 49 && actualPool51.Contains("FLOWER_POT"), $"seed={replaySeed51} auto=[{string.Join(",", auto51)}] staticPool={d51.SeedBank.Chooser.Pool.Count} actualPool={actualPool51.Count}");
            var replay51Profile = WriteProfile("W5M2Replay51", 41, true); OS.SetEnvironment("PVZ_PROFILE_PATH", replay51Profile);
            var scene51 = packed.Instantiate<LevelScene>(); SetFldReal(scene51, "_levelId", "5-1"); SetFldReal(scene51, "_seed", replaySeed51); AddChild(scene51); await Frames(4);
            var rt51 = Fld<LevelRuntime>(scene51, "_runtime");
            await AdvanceIntroToChooser(scene51, rt51);
            var picked51 = ChooserSeeds(scene51).Cast<object>().Where(x => Fld<bool>(x, "CrazyDavePicked")).OrderBy(x => Fld<int>(x, "SeedIndexInBank")).Select(x => Fld<string>(x, "SeedId")).ToList();
            Check("R95 mechanism finished5-1 replay real Chooser: AdventureFinished actual pool49 (has FLOWER_POT) and auto-picked3 equal model", rt51.ChooserAdventureReplay && rt51.ChooserPoolSeedIds.Count == 49 && rt51.ChooserPoolSeedIds.Contains("FLOWER_POT") && picked51.SequenceEqual(auto51), $"pool={rt51.ChooserPoolSeedIds.Count} auto=[{string.Join(",", picked51)}] model=[{string.Join(",", auto51)}]");
            var extras51 = new List<string>();
            if (!auto51.Contains("SUNFLOWER")) extras51.Add("SUNFLOWER");
            foreach (var safe in new[] { "PEASHOOTER", "WALL_NUT", "CABBAGE_PULT", "CHERRY_BOMB", "SQUASH", "SNOW_PEA" })
            {
                if (extras51.Count >= 3) break;
                if (!auto51.Contains(safe) && !extras51.Contains(safe)) extras51.Add(safe);
            }
            foreach (var extra51 in extras51) await PickSeedUi(scene51, extra51);
            var sel51 = Selection(scene51);
            Check("R95 mechanism finished5-1 replay real picks => bank6 has sun producer, excludes FLOWER_POT although actual pool49 contains it (HasSeedType true)", BankCount(scene51) == 6 && sel51.Count == 6 && !sel51.Contains("FLOWER_POT") && (sel51.Contains("SUNFLOWER") || sel51.Contains("TWIN_SUNFLOWER") || sel51.Contains("SUN_SHROOM")), $"bank={BankCount(scene51)} selected=[{string.Join(",", sel51)}]");
            await ClickStart(scene51); var w51 = Fld<string>(scene51, "_chooserWarningKey"); var m51 = Fld<string>(scene51, "_chooserWarningMessageText");
            Check("R95 mechanism finished5-1 replay: ROOF warning must use actual HasSeedType pool49 (not static pool33); official EN message, stays Chooser/Interactive/unconfirmed", w51 == "SEED_CHOOSER_ROOF_WARNING" && m51 == "Are you sure want to play this level without flower pots?" && rt51.Phase == LevelPhase.Chooser && ChooserPhase(scene51) == "Interactive" && rt51.ChooserSelected.Count == 0, $"key={w51} text='{m51}' pool={rt51.ChooserPoolSeedIds.Count} phase={rt51.Phase} ui={ChooserPhase(scene51)} confirmed={rt51.ChooserSelected.Count}");
            await Shot("13_replay51_roof_warning_actual_pool49");
            var no51 = ((Rect2)Call(scene51, "ChooserWarningNoRect")!).GetCenter(); Call(scene51, "HandleChooserPointerDown", no51); await Frames(1);
            Check("R95 mechanism finished5-1 replay ROOF Re-pick returns to Interactive chooser, same6, unconfirmed", Fld<string>(scene51, "_chooserWarningKey").Length == 0 && ChooserPhase(scene51) == "Interactive" && rt51.Phase == LevelPhase.Chooser && Selection(scene51).Count == 6 && rt51.ChooserSelected.Count == 0, $"key='{Fld<string>(scene51, "_chooserWarningKey")}' ui={ChooserPhase(scene51)} phase={rt51.Phase}");
            scene51.QueueFree(); await Frames(2);
        }
        catch (Exception e) { Check("probe run completed without exception", false, e.ToString()); }
        finally { GD.Print($"R93M2 SUMMARY tag={_tag} wide={(_wide ? 1 : 0)} pass={_passed} fail={_failed} out={_outDir}"); Engine.TimeScale = 1.0; _tree.Quit(); }
    }
}
