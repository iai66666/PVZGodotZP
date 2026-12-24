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

    private string WriteProfile(string name, int level, bool finished)
    {
        var data = GameDataLoader.LoadEmbedded();
        var list = data.Plants.Where(p => finished || p.SeedIndex <= 33).Select(p => p.Id).Distinct().ToList();
        if (!list.Contains("SHOVEL")) list.Add("SHOVEL");
        Directory.CreateDirectory(Path.Combine(_outDir, "profiles"));
        var path = Path.Combine(_outDir, "profiles", name + "_" + _tag + ".json");
        var payload = new Dictionary<string, object?> { ["Name"] = name, ["Language"] = "en", ["Level"] = level, ["Unlocks"] = list, ["AdventureFinished"] = finished, ["Purchases"] = 0 };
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
        await Frames(1);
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
            Check("5-2 allowed5, 20 waves flags9/19 no intro/no forced intro, reward KERNEL_PULT next5-3", d52.AllowedZombies.SequenceEqual(new[] { "ZOMBIE", "CONEHEAD_ZOMBIE", "POLE_VAULTING_ZOMBIE", "BUCKETHEAD_ZOMBIE", "BUNGEE_ZOMBIE" }) && d52.Waves.Count == 20 && d52.Waves.Points.FlagWaves.SequenceEqual(new[] { 9, 19 }) && d52.Waves.Points.Budgets.Count == 20 && d52.Waves.Points.Budgets.All(b => string.IsNullOrEmpty(b.IntroZombie)) && d52.Reward.Seeds.SequenceEqual(new[] { "KERNEL_PULT" }) && d52.NextLevel == "5-3",
                $"allowed=[{string.Join(",", d52.AllowedZombies)}] waves={d52.Waves.Count} flags=[{string.Join(",", d52.Waves.Points.FlagWaves)}] budgets={d52.Waves.Points.Budgets.Count} intros={d52.Waves.Points.Budgets.Count(b => !string.IsNullOrEmpty(b.IntroZombie))} reward=[{string.Join(",", d52.Reward.Seeds)}] next={d52.NextLevel}");
            Check("5-2 no intro/Dave, roof music grazettheroof bg5 -220 slots6; reward music loop; 4-column pots=20", d52.Intro is null && (d52.Dave is null || d52.Dave.Variants.Count == 0) && d52.Music.Track == "grazetheroof" && Math.Abs((double)d52.Music.LoopOffsetSeconds - 3.999637188208617) < 0.00001 && d52.Background.Texture == "background5.jpg" && d52.Presentation.Background == "background5.jpg" && d52.Presentation.SeedBankSlots == 6 && d52.Presentation.BackgroundOffsetX == -220 && d52.Lawn?.MowerEntryTicks == 550 && d52.ReadySetPlant is { Enabled: true, DurationTicks: 1830 } && d52.FirstCountdownReplay == 1800 && FlowerPotRules.PreplacedRoofCells(42).Length == 20,
                $"intro={d52.Intro is not null} dave={d52.Dave?.Variants.Count} music={d52.Music.Track}/{d52.Music.LoopOffsetSeconds} bg={d52.Background.Texture}/{d52.Background.OffsetX} slots={d52.Presentation.SeedBankSlots} wavesPots={FlowerPotRules.PreplacedRoofCells(42).Length}");
            var impl5 = data.Levels.Where(l => l.Definition.Area == 5 && LevelSceneRoute.IsImplemented(l.Definition, data)).Select(l => l.Id).ToList();
            Check("only 5-1+5-2 routed among5x; 5-3..5-9 pending v2; 5-10 cap false; 5-1 pool33 no pot/next5-2 unchanged", impl5.SequenceEqual(new[] { "5-1", "5-2" }) && !LevelSceneRoute.IsImplemented("5-3", data) && !LevelSceneRoute.IsImplemented("5-10", data) && d51.SchemaVersion == 3 && d51.SeedBank.Chooser!.Pool.Count == 33 && !d51.SeedBank.Chooser.Pool.Contains("FLOWER_POT") && d51.NextLevel == "5-2" && d51.Intro is not null && d51.Music.Track == "grazetheroof" && LevelSceneRoute.IsImplemented("4-10", data), $"impl5=[{string.Join(",", impl5)}] impl53={LevelSceneRoute.IsImplemented("5-3", data)} impl510={LevelSceneRoute.IsImplemented("5-10", data)}");
            Check("advisor roof flags source: no pot except FLOWER_POT; Torchwood recommended but roof auto-weight0", SeedChooserAdvisor.NotRecommendedForLevel(d52, "FLOWER_POT") == SeedRecommendationFlags.None && SeedChooserAdvisor.NotRecommendedForLevel(d52, "PUFF_SHROOM") == SeedRecommendationFlags.Nocturnal && SeedChooserAdvisor.NotRecommendedForLevel(d52, "PLANTERN") == SeedRecommendationFlags.NeedsFog && SeedChooserAdvisor.NotRecommendedForLevel(d52, "SPIKEWEED") == SeedRecommendationFlags.OnRoof && SeedChooserAdvisor.NotRecommendedForLevel(d52, "LILY_PAD") == SeedRecommendationFlags.NeedsPool && SeedChooserAdvisor.CrazyDaveSeedWeights(d52, data)["TORCHWOOD"] == 0);
            Check("P_34 FLOWER_POT implemented; P_35 KERNEL_PULT remains dataOnly (M3)", catalog.Get("P_34").Status == ActorImplementationStatus.Implemented && catalog.Get("P_35").Status == ActorImplementationStatus.DataOnly);

            // ---------- fresh 5-2: no intro => directly chooser; real warning/repick/FLOWER_POT buy/plant ----------
            var freshProfile = WriteProfile("W5M2Fresh", 42, false); OS.SetEnvironment("PVZ_PROFILE_PATH", freshProfile); var before = UserProfileStore.LoadOrCreate();
            Check("fresh pre-5-2 profile Level42 unlocks34 incl FLOWER_POT not finished", before.Level == 42 && !before.AdventureFinished && before.Unlocks.Contains("FLOWER_POT", StringComparer.OrdinalIgnoreCase));
            var packed = GD.Load<PackedScene>("res://src/Scenes/LevelScene.tscn") ?? throw new Exception("LevelScene missing");
            var scene = packed.Instantiate<LevelScene>(); SetFldReal(scene, "_levelId", "5-2"); SetFldReal(scene, "_seed", Seed); AddChild(scene); await Frames(4);
            var rt = Fld<LevelRuntime>(scene, "_runtime");
            Call(scene, "EnsureChooserState"); Call(scene, "SettleChooserForTest"); await Frames(2);
            Check("fresh 5-2 NO intro: boot phase Chooser directly (not Intro), Timeline0, no street preview, chooser enabled pool34 req6", rt.Phase == LevelPhase.Chooser && rt.IntroEndTick == 0 && rt.Definition.Intro is null && rt.StreetSlots.Count == 0 && rt.ChooserEnabled && rt.ChooserPoolSeedIds.Count == 34 && rt.ChooserRequiredCount == 6 && rt.BattleTick == 0 && rt.RoofFlowerPotsPlaced == 0, $"phase={rt.Phase} introEnd={rt.IntroEndTick} street={rt.StreetSlots.Count} pool={rt.ChooserPoolSeedIds.Count} req={rt.ChooserRequiredCount} battleTick={rt.BattleTick} pots={rt.RoofFlowerPotsPlaced}");
            Check("real chooser UI Interactive with34 cards incl FLOWER_POT (index33), state InChooser", ChooserPhase(scene) == "Interactive" && ChooserSeeds(scene).Count == 34 && SeedState(SeedById(scene, "FLOWER_POT")) == "InChooser" && Fld<int>(SeedById(scene, "FLOWER_POT"), "SeedIndex") == 33, $"phase={ChooserPhase(scene)} seeds={ChooserSeeds(scene).Count} potState={SeedState(SeedById(scene, "FLOWER_POT"))}");
            await Shot("01_chooser34_flowerpot");
            await HoverSeed(scene, "PUFF_SHROOM"); var puffWarn = Fld<string>(scene, "_chooserLastTooltipWarningKey"); var puffRect = Fld<Rect2>(scene, "_chooserLastTooltipRect");
            Check("real hover PUFF_SHROOM on roof => NOCTURNAL_WARNING red-warning tooltip (warning-aware rect >0)", puffWarn == "NOCTURNAL_WARNING" && puffRect.Size.X > 0 && puffRect.Size.Y > 0, $"warning={puffWarn} rect={puffRect.Size}");
            await Shot("02_tooltip_puff_nocturnal_warning");
            await HoverSeed(scene, "SPIKEWEED"); var spWarn = Fld<string>(scene, "_chooserLastTooltipWarningKey");
            Check("real hover SPIKEWEED on roof => NOT_RECOMMENDED_FOR_LEVEL (generic warning)", spWarn == "NOT_RECOMMENDED_FOR_LEVEL", $"warning={spWarn}");
            await HoverSeed(scene, "FLOWER_POT"); var potWarn = Fld<string>(scene, "_chooserLastTooltipWarningKey"); var potRect = Fld<Rect2>(scene, "_chooserLastTooltipRect");
            Check("real hover FLOWER_POT on roof => recommended (empty warning), tooltip visible", potWarn.Length == 0 && potRect.Size.X > 0 && potRect.Size.Y > 0, $"warning={potWarn} rect={potRect.Size}");
            await Shot("03_tooltip_flowerpot_recommended");

            // Pick6 real cards using the actual chooser handler, deliberately no FLOWER_POT.
            foreach (var id in new[] { "SUNFLOWER", "PEASHOOTER", "WALL_NUT", "CABBAGE_PULT", "SNOW_PEA", "CHERRY_BOMB" }) await PickSeedUi(scene, id);
            var noPotSel = Selection(scene).ToList();
            Check("real pointer picks6 non-pot cards -> bank6/6 ready, selection has sun/no FlowerPot", BankCount(scene) == 6 && noPotSel.Count == 6 && noPotSel.Contains("SUNFLOWER") && !noPotSel.Contains("FLOWER_POT"), $"bank={BankCount(scene)} selected=[{string.Join(",", noPotSel)}]");
            await ClickStart(scene); var roofWarn = Fld<string>(scene, "_chooserWarningKey");
            Check("real Start without FLOWER_POT => source modal SEED_CHOOSER_ROOF_WARNING; phase stays Chooser", roofWarn == "SEED_CHOOSER_ROOF_WARNING" && rt.Phase == LevelPhase.Chooser && ChooserPhase(scene) == "Interactive", $"warningKey={roofWarn} phase={rt.Phase} ui={ChooserPhase(scene)}");
            await Shot("04_start_roof_warning_modal");
            var noCenter = ((Rect2)Call(scene, "ChooserWarningNoRect")!).GetCenter();
            Call(scene, "HandleChooserPointerDown", noCenter); await Frames(1);
            Check("warning modal Repick button => dismiss, return Interactive chooser, same6 picks, not confirmed", Fld<string>(scene, "_chooserWarningKey").Length == 0 && rt.Phase == LevelPhase.Chooser && ChooserPhase(scene) == "Interactive" && Selection(scene).Count == 6 && rt.ChooserSelected.Count == 0, $"key='{Fld<string>(scene, "_chooserWarningKey")}' phase={rt.Phase} ui={ChooserPhase(scene)} selected={Selection(scene).Count}");
            // Cancel SNOW_PEA by clicking its real bank packet, then pick FLOWER_POT through its real chooser cell.
            var snowSeed = SeedById(scene, "SNOW_PEA"); var sx = Fld<int>(snowSeed, "X"); var sy = Fld<int>(snowSeed, "Y");
            Call(scene, "HandleChooserPointerDown", new Vector2(sx + 25f, sy + 35f)); await AdvanceChooser(scene);
            Check("real bank click cancels SNOW_PEA -> bank5/6, FLOWER_POT still InChooser", BankCount(scene) == 5 && SeedState(SeedById(scene, "SNOW_PEA")) == "InChooser" && SeedState(SeedById(scene, "FLOWER_POT")) == "InChooser", $"bank={BankCount(scene)} snow={SeedState(SeedById(scene, "SNOW_PEA"))}");
            await PickSeedUi(scene, "FLOWER_POT"); var potSel = Selection(scene).ToList();
            Check("real pointer pick FLOWER_POT card (grid index33) => bank6/6 InBank, selection includes FLOWER_POT", BankCount(scene) == 6 && SeedState(SeedById(scene, "FLOWER_POT")) == "InBank" && potSel.Contains("FLOWER_POT") && potSel.Count == 6, $"bank={BankCount(scene)} state={SeedState(SeedById(scene, "FLOWER_POT"))} selected=[{string.Join(",", potSel)}]");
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

            // ---------- finished-adventure replay: Dave auto-picks3 from real level RNG, locked ----------
            var replayProfile = WriteProfile("W5M2Replay", 42, true); OS.SetEnvironment("PVZ_PROFILE_PATH", replayProfile);
            var scene2 = packed.Instantiate<LevelScene>(); SetFldReal(scene2, "_levelId", "5-2"); SetFldReal(scene2, "_seed", Seed); AddChild(scene2); await Frames(5);
            var rt2 = Fld<LevelRuntime>(scene2, "_runtime"); Call(scene2, "EnsureChooserState"); Call(scene2, "SettleChooserForTest"); await Frames(2);
            var picked = ChooserSeeds(scene2).Cast<object>().Where(x => Fld<bool>(x, "CrazyDavePicked")).ToList(); var pickedIds = picked.Select(x => Fld<string>(x, "SeedId")).ToList();
            var pickedBySlot = picked.OrderBy(x => Fld<int>(x, "SeedIndexInBank")).Select(x => Fld<string>(x, "SeedId")).ToList();
            var expectedPicks = SeedChooserAdvisor.CrazyDavePickSeeds(d52, data, rt2.Seed, availableSeedIds: rt2.ChooserPoolSeedIds);
            Check("finished-adventure replay => source CrazyDave auto-picks3 cards in bank (locked), equal weighted level-RNG model; no player input", rt2.ChooserAdventureReplay && picked.Count == 3 && BankCount(scene2) == 3 && picked.All(x => SeedState(x) == "InBank") && pickedBySlot.SequenceEqual(expectedPicks) && Selection(scene2).SequenceEqual(expectedPicks), $"bank=[{string.Join(",", pickedBySlot)}] model=[{string.Join(",", expectedPicks)}] pool={rt2.ChooserPoolSeedIds.Count} bankCount={BankCount(scene2)} selected=[{string.Join(",", Selection(scene2))}]");
            var replayWeights = SeedChooserAdvisor.CrazyDaveSeedWeights(d52, data, rt2.ChooserPoolSeedIds);
            Check("Roof replay auto-pick TORCHWOOD weight0 and never selected; picks exclude not-recommended/upgrades", !pickedIds.Contains("TORCHWOOD") && replayWeights["TORCHWOOD"] == 0 && pickedIds.All(id => SeedChooserAdvisor.NotRecommendedToPick(d52, id, Array.Empty<string>()) == SeedRecommendationFlags.None && !SeedChooserAdvisor.IsUpgradeSeed(id)), $"picked=[{string.Join(",", pickedIds)}] pool={rt2.ChooserPoolSeedIds.Count} torchwoodWeight={replayWeights["TORCHWOOD"]}");
            await Shot("08_replay_dave_autopicks");
            var daveSeed = picked[0]; var dsx = Fld<int>(daveSeed, "X"); var dsy = Fld<int>(daveSeed, "Y");
            Call(scene2, "HandleChooserPointerDown", new Vector2(dsx + 25f, dsy + 35f)); await AdvanceChooser(scene2);
            Check("Dave-picked card locked: real click on its bank packet keeps it InBank at same slot, bank/selection stay3", BankCount(scene2) == 3 && SeedState(daveSeed) == "InBank" && Selection(scene2).SequenceEqual(expectedPicks), $"bank={BankCount(scene2)} state={SeedState(daveSeed)} selected=[{string.Join(",", Selection(scene2))}]");
            SetFldReal(scene2, "_chooserPointer", new Vector2(dsx + 25f, dsy + 35f)); ((CanvasItem)Priv(scene2, "_hudLayer")!).QueueRedraw(); await Frames(2); var daveHover = Fld<string>(scene2, "_chooserLastTooltipWarningKey");
            Check("hover Dave-picked bank card => exact CRAZY_DAVE_WANTS warning (priority over rec flags)", daveHover == "CRAZY_DAVE_WANTS", $"warning={daveHover}");
            await Shot("09_replay_dave_locked_tooltip");
            scene2.QueueFree(); await Frames(2);
        }
        catch (Exception e) { Check("probe run completed without exception", false, e.ToString()); }
        finally { GD.Print($"R93M2 SUMMARY tag={_tag} wide={(_wide ? 1 : 0)} pass={_passed} fail={_failed} out={_outDir}"); Engine.TimeScale = 1.0; _tree.Quit(); }
    }
}
