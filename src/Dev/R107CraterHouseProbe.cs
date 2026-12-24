using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Threading.Tasks;
using Godot;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.Level;
using PVZGodotZP.Presentation.Actors;
using PVZGodotZP.UI;

namespace PVZGodotZP.Dev;

/// <summary>
/// r107 real-window probe: Doom crater geometry/fringe + planting preview layering +
/// 16:9 house-entry visibility handoff. Runs a real LevelScene and steps the real runtime
/// deterministically with Engine.TimeScale=0 (no clock-dependent capture races).
/// </summary>
public partial class R107CraterHouseProbe : Node
{
    private const BindingFlags F = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;
    private string _out = "out";
    private string _case = "crater";
    private int _checks;
    private int _fails;
    private readonly List<string> _summary = new();

    private static T? Field<T>(object o, string n) where T : class => o.GetType().GetField(n, F)?.GetValue(o) as T;
    private static object? Raw(object o, string n) => o.GetType().GetField(n, F)?.GetValue(o);
    private static void SetField(object o, string n, object? v) => (o.GetType().GetField(n, F) ?? throw new Exception("missing field " + n)).SetValue(o, v);
    private static object? Prop(object o, string n) => o.GetType().GetProperty(n, F)?.GetValue(o);
    private static object? Call(object o, string n, params object?[] args) =>
        (o.GetType().GetMethod(n, F) ?? throw new Exception("missing method " + n)).Invoke(o, args);

    private static int EffectiveZ(CanvasItem node)
    {
        var z = 0;
        CanvasItem? cur = node;
        while (cur != null) { z += cur.ZIndex; cur = cur.GetParent() as CanvasItem; }
        return z;
    }

    private void Log(string s) { GD.Print("R107 " + s); _summary.Add(s); }
    private void Check(string name, bool ok, string detail = "")
    {
        _checks++;
        if (!ok) _fails++;
        Log($"{(ok ? "PASS" : "FAIL")} {name}" + (detail.Length > 0 ? " | " + detail : string.Empty));
    }

    private static string Num(float v) => v.ToString("0.####", CultureInfo.InvariantCulture);
    private static string Abs(string p) => Path.IsPathRooted(p) ? Path.GetFullPath(p) : Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), p));

    public override void _Ready()
    {
        foreach (var a in OS.GetCmdlineUserArgs())
        {
            if (a.StartsWith("--out=", StringComparison.Ordinal)) _out = a[6..];
            if (a.StartsWith("--case=", StringComparison.Ordinal)) _case = a[7..];
        }
        _out = Abs(_out);
        Directory.CreateDirectory(_out);
        Directory.CreateDirectory(Path.Combine(_out, "profiles"));
        GD.Print($"R107 PROBE start case={_case} out={_out} display={DisplayServer.GetName()} window={DisplayServer.WindowGetSize()} screen={DisplayServer.ScreenGetSize()} {WidescreenLayout.DescribeState()}");
        _ = RunAsync();
    }

    private async Task Frames(int n = 1)
    {
        for (var i = 0; i < n; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    private async Task<Image?> Capture(string file)
    {
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        var im = GetViewport().GetTexture()?.GetImage();
        if (im is null) { Log("CAPTURE NULL " + file); return null; }
        if (im.GetFormat() != Image.Format.Rgba8) im.Convert(Image.Format.Rgba8);
        var p = Path.Combine(_out, file);
        var err = im.SavePng(p);
        Log($"SHOT {file} err={err} raw={im.GetWidth()}x{im.GetHeight()} visible={GetViewport().GetVisibleRect().Size} root={GetViewport().GetChildCount()}");
        return im;
    }

    private string WriteProfile(string name, int level)
    {
        var data = GameDataLoader.LoadEmbedded();
        var unlocks = data.Plants.Select(plant => plant.Id).Append("SHOVEL").Distinct().ToList();
        var payload = new Dictionary<string, object?>
        {
            ["Name"] = "R107CraterHouse", ["Language"] = "zh-Hans", ["Level"] = level, ["Unlocks"] = unlocks,
            ["AdventureFinished"] = false, ["Purchases"] = 0, ["Coins"] = 500, ["CoinsEarnedTotal"] = 0,
            ["DidntPurchasePacketUpgrade"] = 0, ["UseSeq"] = 1,
        };
        var path = Path.Combine(_out, "profiles", name + ".json");
        File.WriteAllText(path, JsonSerializer.Serialize(payload, new JsonSerializerOptions { WriteIndented = true }));
        return path;
    }

    private sealed class Booted
    {
        public LevelScene Lv = null!;
        public LevelRuntime Rt = null!;
        public ActorSceneBridge Bridge = null!;
        public LevelAssets Assets = null!;
    }

    private async Task<Booted> BootBattle(string levelId, string profileName, string[] picks)
    {
        var profile = WriteProfile(profileName, 19);
        OS.SetEnvironment("PVZ_PROFILE_PATH", profile);
        Engine.TimeScale = 0;
        GetTree().Paused = false;
        var packed = GD.Load<PackedScene>("res://src/Scenes/LevelScene.tscn") ?? throw new Exception("missing LevelScene");
        var lv = packed.Instantiate<LevelScene>();
        typeof(LevelScene).GetField("_levelId", F)!.SetValue(lv, levelId);
        AddChild(lv);
        await Frames(3);
        var rt = Field<LevelRuntime>(lv, "_runtime") ?? throw new Exception("missing runtime " + levelId);
        var confirmed = false;
        var guard = 0;
        while (rt.Phase != LevelPhase.Battle && guard++ < 120000)
        {
            if (rt.Phase == LevelPhase.Chooser && !confirmed)
            {
                var pool = rt.ChooserPoolSeedIds.ToList();
                Log($"CHOOSER level={levelId} pool=[{string.Join(",", pool)}] picks=[{string.Join(",", picks)}]");
                rt.ConfirmChooser(picks);
                confirmed = true;
                continue;
            }
            if (rt.Phase == LevelPhase.Intro && rt.DaveTimelineFrozen) { rt.DevSkipDaveToIdle(); continue; }
            rt.Step();
        }
        if (rt.Phase != LevelPhase.Battle) throw new Exception($"never reached Battle {levelId} phase={rt.Phase} tick={rt.TimelineTick}");
        await Frames(2);
        SetField(rt, "_waveCountdown", 10_000_000);
        SetField(rt, "_zombieHealthToNextWave", -1);
        SetField(rt, "_hugeWaveCountdown", 0);
        SetField(rt, "_finalWaveCueCountdown", 0);
        SetField(rt, "_battleSun", 5000);
        SetField(rt, "_skySunCountdown", 10_000_000);
        rt.Step();
        await Frames(2);
        var assets = Field<LevelAssets>(lv, "_assets") ?? throw new Exception("missing assets");
        Log($"BOOT level={levelId} phase={rt.Phase} terrain={rt.Plan.Terrain} rows={rt.Plan.Rows} graves=[{string.Join(",", rt.Graves.Where(g => g.IsAlive).Select(g => g.Column + "," + g.Row))}] cards=[{string.Join(",", rt.BattleCards.Select(c => c.CardId))}] state={WidescreenLayout.DescribeState()}");
        return new Booted { Lv = lv, Rt = rt, Bridge = (ActorSceneBridge)rt.Bridge, Assets = assets };
    }

    private static int SlotOf(LevelRuntime rt, string seed)
    {
        for (var i = 0; i < rt.BattleCards.Count; i++)
            if (string.Equals(rt.BattleCards[i].CardId, seed, StringComparison.OrdinalIgnoreCase)) return i;
        return -1;
    }

    private async Task RunAsync()
    {
        try
        {
            if (_case is "crater" or "all") await CraterAsync();
            if (_case is "preview" or "all") await PreviewAsync();
            if (_case is "house" or "all") await HouseAsync();
            if (_case is not ("crater" or "preview" or "house" or "all")) Check("known case", false, _case);
        }
        catch (Exception e) { _fails++; GD.PrintErr("R107 EXCEPTION " + e); _summary.Add("EXCEPTION " + e); }
        Log($"SUMMARY case={_case} checks={_checks} pass={_checks - _fails} fail={_fails}");
        File.WriteAllLines(Path.Combine(_out, $"summary-{_case}.txt"), _summary);
        Engine.TimeScale = 1;
        GetTree().Quit(_fails == 0 ? 0 : 1);
    }

    private async Task CraterAsync()
    {
        var picks = new[] { "WALL_NUT", "GRAVE_BUSTER", "HYPNO_SHROOM", "ICE_SHROOM", "DOOM_SHROOM", "SUN_SHROOM" };
        var b = await BootBattle("2-9", "crater", picks);
        var rt = b.Rt;
        var doomSlot = SlotOf(rt, "DOOM_SHROOM");
        Check("2-9 battle offers DOOM_SHROOM", doomSlot >= 0, $"slot={doomSlot}");
        SetField(rt, "_selectedCard", -1);
        await Frames(2);
        await Capture("crater_before.png");
        var planted = rt.TryPlant(doomSlot, 2, 3);
        Check("real Doom-shroom planted at cell (2,3)", planted, $"sun={rt.Sun} doomSlot={doomSlot}");
        await Frames(3);
        await Capture("crater_doom.png");
        for (var i = 0; i < 120 && rt.CraterCount == 0; i++) rt.Step();
        var crater = rt.GetCraterAt(2, 3);
        Check("Doom explosion adds a crater at (2,3) with 18000 ticks", crater is not null && rt.CraterCount == 1 && crater.Counter == 18000, $"counter={crater?.Counter} count={rt.CraterCount} tick={rt.Tick}");
        for (var i = 0; i < 650; i++) rt.Step();
        await Frames(3);
        await Capture("crater_current.png");
        Check("slot stays blocked by crater; adjacent free neighbour still plantable", !rt.TryPlant(doomSlot, 2, 3) && rt.TryPlant(SlotOf(rt, "WALL_NUT"), 2, 4), $"craterAt={(int)(Prop(rt, "CraterCount") ?? -1)} sun={rt.Sun}");
        Log("CRATER layer=" + DescribeCraterLayers(b.Lv));
        var layers = ((IEnumerable)(Raw(b.Lv, "_craterLayers") ?? throw new Exception("crater layers missing"))).Cast<LevelDrawLayer>().ToList();
        var nearest = layers.All(l => l.TextureFilter == CanvasItem.TextureFilterEnum.Nearest && l.GetParent() == Field<Node2D>(b.Lv, "_entityLayer"));
        var rowOrder = layers.Select((l, i) => l.ZIndex == RowBandZ.Crater(i)).All(x => x);
        Check("all 6 crater row layers stay on EntityLayer in original order with Nearest (no pale filtering)", layers.Count == 6 && nearest && rowOrder,
            string.Join(";", layers.Select(l => $"{l.Name}@{l.ZIndex}/{l.TextureFilter}")));
        var scale = (float)(typeof(LevelScene).GetField("CraterVisualScale", F)?.GetRawConstantValue() ?? -1f);
        var lift = (float)(typeof(LevelScene).GetField("CraterVisualLiftY", F)?.GetRawConstantValue() ?? -1f);
        var baseX = BoardGeometry.GridToPixelX(2) - 8f;
        var baseY = BoardGeometry.GridToPixelY(2, 3, rt.Plan.Terrain) + 40f;
        var drawW = 90f * scale; var drawH = 61f * scale;
        var drawX = baseX + (90f - drawW) * 0.5f; var drawY = baseY + (61f - drawH) * 0.5f - lift;
        // r118 residual-b B-04: strict source geometry restored (r107 0.94/+4 was an aesthetic
        // user override, not source). Raw 90x61 cel, top-left = (GridX-8, GridY+40).
        Check("crater visual = raw source cel 90x61 at (GridX-8, GridY+40), no inset/lift",
            MathF.Abs(scale - 1f) < 1e-5f && MathF.Abs(lift) < 1e-5f &&
            MathF.Abs(drawW - 90f) < 0.01f && MathF.Abs(drawH - 61f) < 0.01f &&
            MathF.Abs(drawX - baseX) < 0.01f && MathF.Abs(drawY - baseY) < 0.01f,
            $"scale={scale} lift={lift} cell(2,3) base=({baseX},{baseY}) -> dest=({drawX:F2},{drawY:F2},{drawW:F2},{drawH:F2}) centre=({drawX + drawW / 2:F2},{drawY + drawH / 2:F2}) rawCentre=({baseX + 45},{baseY + 30.5})");
    }

    private static string DescribeCraterLayers(LevelScene lv)
    {
        var layers = Raw(lv, "_craterLayers") as System.Collections.IEnumerable;
        var parts = new List<string>();
        if (layers != null)
            foreach (LevelDrawLayer l in layers) parts.Add($"{l.Name}@{l.ZIndex}:{l.Visible}:{l.GetParent()?.Name}");
        return string.Join(";", parts);
    }

    // ------------------------------------------------------------------ r107 preview layering
    private async Task PreviewAsync()
    {
        var picks = new[] { "WALL_NUT", "GRAVE_BUSTER", "HYPNO_SHROOM", "ICE_SHROOM", "DOOM_SHROOM", "SUN_SHROOM" };
        var b = await BootBattle("2-9", "preview", picks);
        var rt = b.Rt; var lv = b.Lv;
        var graveSlot = SlotOf(rt, "GRAVE_BUSTER");
        var grave = rt.Graves.Where(g => g.IsAlive).FirstOrDefault(g => g.Column == 4 && g.Row == 2)
                    ?? rt.Graves.FirstOrDefault(g => g.IsAlive) ?? throw new Exception("no grave");
        var layer = Field<Node2D>(lv, "_plantPreviewLayer") ?? throw new Exception("preview layer missing");
        var grid = Field<LevelPlantPoseView>(lv, "_plantGridPreview") ?? throw new Exception("grid preview missing");
        var chase = Field<LevelPlantPoseView>(lv, "_plantCursorGhost") ?? throw new Exception("cursor ghost missing");
        var graveLayers = (IEnumerable)(Raw(lv, "_graveLayers") ?? throw new Exception("grave layers missing"));
        var graveLayer = graveLayers.Cast<LevelDrawLayer>().First(l => l.Name.ToString() == $"GraveLayer_{grave.Row}");
        var entityRoot = Field<Node2D>(lv, "_entityRoot")!;
        var plantEff = entityRoot.ZIndex + RowBandZ.Plant(grave.Row);
        var graveEff = EffectiveZ(graveLayer);
        var mouse = new Vector2(BoardGeometry.GridToPixelX(grave.Column) + 40f,
            BoardGeometry.GridToPixelY(grave.Column, grave.Row, rt.Plan.Terrain) + 50f);
        SetField(lv, "_demoPointer", (Vector2?)mouse);
        SetField(rt, "_selectedCard", -1);
        await Frames(3);
        await Capture("preview_off.png");
        Check("before selecting, both planting preview nodes are hidden", !grid.Visible && !chase.Visible);
        SetField(rt, "_selectedCard", graveSlot);
        Call(lv, "UpdatePlantCursorPreview", (Vector2?)mouse);
        await Frames(2);
        Check("GraveBuster selected over a live grave shows cursor ghost + grid preview", rt.SelectedCard == graveSlot && grid.Visible && chase.Visible,
            $"slot={graveSlot} grave=({grave.Column},{grave.Row}) mouse={mouse} gridVisible={grid.Visible} ghostVisible={chase.Visible} canPlant={rt.CanPlantSelectedAt(grave.Column, grave.Row)}");
        Check("grid preview is in the top board band above its same-row grave and plant layer",
            EffectiveZ(layer) > graveEff && EffectiveZ(layer) >= plantEff,
            $"previewEff={EffectiveZ(layer)} (rootZ={layer.ZIndex}) graveEff={graveEff} plantRowEff={plantEff} entityRootZ={entityRoot.ZIndex}");
        Check("cursor chase ghost remains on cursor layer above everything", EffectiveZ(chase) == EffectiveZ(Field<Node2D>(lv, "_plantCursorLayer")!) && EffectiveZ(chase) > EffectiveZ(layer),
            $"chaseEff={EffectiveZ(chase)} previewEff={EffectiveZ(layer)}");
        Check("ghost alpha unchanged: grid 100/255, chase 1.0", MathF.Abs(grid.Tint.A - 100f / 255f) < 1e-5f && MathF.Abs(chase.Tint.A - 1f) < 1e-5f,
            $"gridAlpha={grid.Tint.A:F5} chaseAlpha={chase.Tint.A:F5}");
        await Capture("preview_on.png");
        // Every other plant uses the same LevelPlantPoseView + layer; also check a non-grave tile
        // and the 6th (pool/fog) row z band. This is not another card-specific code path.
        var firstSlot = SlotOf(rt, "WALL_NUT");
        var ordinary = new Vector2(BoardGeometry.GridToPixelX(0) + 40f, BoardGeometry.GridToPixelY(0, 2, rt.Plan.Terrain) + 50f);
        SetField(rt, "_selectedCard", firstSlot);
        SetField(lv, "_demoPointer", (Vector2?)ordinary);
        Call(lv, "UpdatePlantCursorPreview", (Vector2?)ordinary);
        await Frames(2);
        Check("ordinary plant preview visible above board too (shared preview layer, not GraveBuster-specific)", grid.Visible && EffectiveZ(layer) > plantEff,
            $"slot={firstSlot} card={rt.BattleCards[firstSlot].CardId} visible={grid.Visible} previewEff={EffectiveZ(layer)}");
        var zRows = new List<string>(); var allRowsAbove = true;
        for (var r = 0; r < BoardGeometry.MaxRows; r++)
        {
            var z = (int)(lv.GetType().GetMethod("PlantPreviewZForRow", F)?.Invoke(null, new object?[] { r }) ?? -1);
            zRows.Add($"{r}:{z}>{entityRoot.ZIndex + RowBandZ.Plant(r)}");
            if (z <= entityRoot.ZIndex + RowBandZ.Plant(r)) allRowsAbove = false;
        }
        Check("all six board rows: preview z is at least the row plant effective z", allRowsAbove,
            string.Join(" ", zRows) + $" hudZ={(Raw(lv, "_hudLayer") as CanvasItem)?.ZIndex} tooltipZ={(Raw(lv, "_tooltipLayer") as CanvasItem)?.ZIndex}");
    }

    // ------------------------------------------------------------------ r107 wide house entry
    private async Task HouseAsync()
    {
        var b = await BootBattle("1-1", "house", new[] { "PEASHOOTER" });
        var rt = b.Rt; var lv = b.Lv;
        Check("fresh real 1-1 battle", rt.Phase == LevelPhase.Battle && rt.Plan.Terrain == TerrainKind.Day);
        var wide = WsOffsetXOf(lv) > 0.01f;
        var spawned = rt.SpawnHouseEntryZombieForTest(-99f, 2);
        await Frames(3);
        Check("real test zombie spawned just outside board edge (mower spent)", spawned && !rt.HouseEntryActive,
            $"wide={wide} offset={WsOffsetXOf(lv):F2}");
        await Capture("house_00_normal.png");
        var guard = 0;
        while (!rt.HouseEntryActive && guard++ < 30) rt.Step();
        await Frames(2);
        var actor = Field<Actor>(lv, "_houseEntryActor");
        var clip = Field<Control>(lv, "_houseEntryClip");
        Check("real actor crosses x<=-100, enters WalkIntoHouse at t=0 and is reparented to the clip",
            rt.HouseEntryActive && rt.HouseEntryTicks == 0 && actor != null && actor.GetParent() == clip,
            $"handle={rt.HouseEntryHandle} startX={rt.HouseEntryStartX:F2} tick={rt.HouseEntryTicks} actorZ={actor?.ZIndex} actorY={actor?.State.Y} parent={actor?.GetParent()?.Name}");
        if (actor == null) return;
        Check("16:9 t=0 actor is visible at its pre-cutscene y/row (no handoff jump); 4:3 original hidden window preserved",
            wide ? actor.Visible && Math.Abs(actor.State.Y - 250f) < 0.01f && actor.State.Row == 2
                 : !actor.Visible && actor.State.Y == 250f && actor.State.Row == 2 && actor.ZIndex == RowBandZ.At(2, RowBandZ.HouseEntryZombieSlot),
            $"wide={wide} visible={actor.Visible} state=({actor.State.Row},{actor.State.Y:F1}) actorZ={actor.ZIndex} position={actor.Position}");
        await Capture("house_01_t0000.png");
        var targets = new[] { 100, 500, 1000, 1490, 1500, 1510, 2000, 2500, 3000, 3500, 5100, 5600, 6000, 8000, 10990 };
        var hiddenPreWindow = 0; var hiddenWide = 0; var visibleWide = 0; var postWindowHidden = 0; var earlyMoved = false;
        var initialX = actor.State.X; var targetIndex = 0; var reachedFinal = false;
        while (rt.HouseEntryActive && rt.HouseEntryTicks < 12000)
        {
            rt.Step();
            Call(lv, "UpdateHouseEntryZombie");
            if (!rt.HouseEntryActive) break;
            if (rt.HouseEntryTicks <= 1500 && actor.State.X < initialX - 0.0001f) earlyMoved = true;
            if (wide) { if (actor.Visible) visibleWide++; else hiddenWide++; }
            else if (rt.HouseEntryTicks <= 1500 && !actor.Visible) hiddenPreWindow++;
            else if (!actor.Visible) postWindowHidden++;
            while (targetIndex < targets.Length && rt.HouseEntryTicks == targets[targetIndex])
            {
                await Frames(2);
                await Capture($"house_{targetIndex + 2:D2}_t{rt.HouseEntryTicks:D4}.png");
                var checkedActor = Field<Actor>(lv, "_houseEntryActor");
                var expectedShow = wide || rt.HouseEntryTicks > 1500;
                Check($"house frame t={rt.HouseEntryTicks}: visible={expectedShow} matches original/wide rule",
                    checkedActor != null && checkedActor.Visible == expectedShow && (expectedShow ? checkedActor.GetParent() == clip : true),
                    $"wide={wide} visible={checkedActor?.Visible} x={checkedActor?.State.X:F2} y={checkedActor?.State.Y:F1} boardShift={rt.BoardShiftX:F1} actorZ={checkedActor?.ZIndex}");
                targetIndex++;
            }
            if (rt.HouseEntryTicks == 10990) reachedFinal = true;
        }
        var post = rt.HouseEntryTicks;
        Check("cutscene simulated continuously through 11000ms", reachedFinal && !rt.HouseEntryActive && rt.Phase == LevelPhase.Lost && post >= 11000,
            $"reached10990={reachedFinal} ticks={post} phase={rt.Phase}");
        Check("16:9: zero hidden cutscene ticks, t<=1500 X does not move; 4:3 original hidden <=1500 count preserved",
            wide ? hiddenWide == 0 && visibleWide > 0 && !earlyMoved : hiddenPreWindow == 150 && postWindowHidden == 0,
            $"wide={wide} hiddenWide={hiddenWide} visibleWide={visibleWide} hidden43Pre={hiddenPreWindow} hiddenPost={postWindowHidden} earlyMoved={earlyMoved}");
        await Frames(3);
        await Capture("house_18_t11000_gameover.png");
    }

    private float WsOffsetXOf(LevelScene lv) =>
        WidescreenLayout.ContentOffset(lv.GetViewport().GetVisibleRect().Size).X;
}
