using System;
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
using PVZGodotZP.UI;
using PVZGodotZP.UI.Menus;

namespace PVZGodotZP.Dev;

/// <summary>
/// r123 pool edge seam real-window probe. It opens 3-1, reaches Battle with fixed seed/steps,
/// takes 2560-style viewport PNGs at two PoolEffectCounter phases (Engine.TimeScale=0), and
/// measures the vertical continuity of the physical row just inside the pool base/shading
/// mesh top edge (logical y=279). With the old global stage TextureRepeat=Enabled this row
/// wrapped the bottom texel of pool_base/pool_shading into the top edge (a 1px dark seam);
/// the original Repeat flag belongs to mCausticImage only (PvZ-Portable PoolEffect.cpp:50).
/// Checks also assert the stage layer is Disabled, the dedicated caustic layer is Enabled
/// at ZIndex 0 between StageLayer and MowerShadowLayer, and water counters/triangles match.
/// </summary>
public partial class R123PoolSeamProbe : Node2D
{
    private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;
    private static readonly string[] Picks = { "PEASHOOTER", "SUNFLOWER", "CHERRY_BOMB", "WALL_NUT", "POTATO_MINE", "LILY_PAD" };
    private string _outDir = "work/r123-probe";
    private string _tag = "run";
    private bool _fullscreen;
    private bool _exclusiveFullscreen;
    private int _passed, _failed;
    private readonly List<Dictionary<string, object?>> _shots = new();
    private Dictionary<string, object?> _stateRecord = new();
    private static string F(double v) => v.ToString("0.###", CultureInfo.InvariantCulture);
    private void Check(string name, bool ok, string detail = "") { if (ok) _passed++; else _failed++; GD.Print((ok ? "R123 POOL PASS " : "R123 POOL FAIL ") + name + (detail.Length > 0 ? " detail=" + detail : "")); }
    private async Task Frames(int n) { for (var i = 0; i < n; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); }
    private static T Fld<T>(object o, string name) => (T)o.GetType().GetField(name, Flags)!.GetValue(o)!;
    private static object? Prop(object? o, string name) => o?.GetType().GetProperty(name, Flags)?.GetValue(o);
    private static void SetFld(object o, string name, object? value) => o.GetType().GetField(name, Flags)!.SetValue(o, value);
    private static LevelRuntime Runtime(LevelScene s) => Fld<LevelRuntime>(s, "_runtime");
    private static PoolWaterEffect? Water(LevelScene s) => s.GetType().GetField("_poolWaterEffect", Flags)?.GetValue(s) as PoolWaterEffect;
    private static float StageCamera(LevelScene s) => (float)(Prop(s, "StageCameraX") ?? float.NaN);

    public override void _Ready()
    {
        foreach (var arg in OS.GetCmdlineUserArgs())
        {
            if (arg.StartsWith("--out=", StringComparison.Ordinal)) _outDir = arg[6..];
            else if (arg.StartsWith("--tag=", StringComparison.Ordinal)) _tag = arg[6..];
            else if (arg == "--fullscreen=true") _fullscreen = true;
            else if (arg == "--fullscreen=exclusive") _exclusiveFullscreen = true;
        }
        _outDir = Path.GetFullPath(_outDir);
        _ = RunAsync();
    }

    private string WriteProfile(string name)
    {
        var data = GameDataLoader.LoadEmbedded();
        var unlocks = data.GetLevel(21).Definition.SeedBank.Chooser!.Pool.ToList();
        unlocks.Add("SHOVEL");
        var payload = new Dictionary<string, object?>
        {
            ["Name"] = name, ["Language"] = "zh-Hans", ["Level"] = 21, ["Unlocks"] = unlocks,
            ["AdventureFinished"] = false, ["Purchases"] = 0,
        };
        var dir = Path.Combine(_outDir, "profiles");
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, name + ".json");
        File.WriteAllText(path, JsonSerializer.Serialize(payload));
        return path;
    }

    private static void ConfirmThroughScene(LevelScene scene, IReadOnlyList<string> picks)
    {
        var confirm = typeof(LevelScene).GetMethod("ConfirmChooser", Flags, null, new[] { typeof(IReadOnlyList<string>) }, null)!;
        confirm.Invoke(scene, new object[] { picks });
        typeof(LevelScene).GetMethod("AdvanceChooserForTest", Flags)!.Invoke(scene, new object[] { 200 });
    }

    private async Task<(LevelScene Scene, LevelRuntime Rt)> OpenBattle()
    {
        OS.SetEnvironment("PVZ_PROFILE_PATH", WriteProfile("r123_" + _tag));
        var packed = GD.Load<PackedScene>("res://src/Scenes/LevelScene.tscn") ?? throw new Exception("LevelScene missing");
        var scene = packed.Instantiate<LevelScene>();
        SetFld(scene, "_levelId", "3-1");
        SetFld(scene, "_seed", 123123u);
        AddChild(scene);
        await Frames(4);
        var rt = Runtime(scene);
        var guard = 0;
        while (rt.Phase != LevelPhase.Battle && guard++ < 120000)
        {
            if (rt.Phase == LevelPhase.Chooser) ConfirmThroughScene(scene, Picks);
            else rt.Step();
        }
        await Frames(2);
        return (scene, rt);
    }

    private async Task<Image?> Shot(string name)
    {
        await Frames(2);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        var image = GetViewport().GetTexture()?.GetImage();
        if (image == null) { Check("capture " + name, false, "no viewport image"); return null; }
        var path = Path.Combine(_outDir, _tag + "_" + name + ".png");
        var err = image.SavePng(path);
        Check("capture " + name, err == Error.Ok && File.Exists(path), $"file={Path.GetFileName(path)} size={image.GetWidth()}x{image.GetHeight()}");
        return image;
    }

    private static string Arr(Rect2 r) => $"[{F(r.Position.X)},{F(r.Position.Y)},{F(r.Size.X)},{F(r.Size.Y)}]";
    private static string Arr(Vector2 v) => $"[{F(v.X)},{F(v.Y)}]";

    /// <summary>Physical-row continuity just inside the pool top edge. The source background
    /// waterline art itself gives a non-zero local gradient (largest at native 800x600); the
    /// repeat-wrap defect adds a broad spike at high/fractional scales. Thresholds below are
    /// deliberately loose enough for real background line art: 2560 fixed mean~1.0/max6,
    /// 800 fixed mean~3.2/max26..32; baseline 2560/1920 wrap-on is far above mean 4.</summary>
    private Dictionary<string, object?> MeasureTopSeam(string shot, Image img, Control root)
    {
        var vis = GetViewport().GetVisibleRect().Size;
        // Use the real canvas stretch scale. With aspect=keep at 2560x1440 and 16:9 OFF the
        // logical viewport is 800x600, the 4:3 content is scaled 2.4 and pillarboxed by 320px.
        var canvasScale = GetViewport().GetScreenTransform().Scale;
        var sx = (double)canvasScale.X;
        var sy = (double)canvasScale.Y;
        var padX = (img.GetWidth() - vis.X * sx) * 0.5;
        var padY = (img.GetHeight() - vis.Y * sy) * 0.5;
        // Logical pool top is y=279 in content-root coordinates (grid origin 279). The first
        // physical row whose pixel centre (j+0.5) is inside that edge is ceil(279*sy-0.5).
        var topRow = (int)Math.Ceiling(padY + (root.Position.Y + 279.0) * sy - 0.5);
        var bottomLastRow = (int)Math.Ceiling(padY + (root.Position.Y + 438.0) * sy - 0.5) - 1;
        var x0 = Math.Clamp((int)Math.Ceiling(padX + (root.Position.X + 65.0) * sx), 1, img.GetWidth() - 2);
        var x1 = Math.Clamp((int)Math.Floor(padX + (root.Position.X + 735.0) * sx), 1, img.GetWidth() - 2);
        double sum = 0, max = 0; var n = 0; var over4 = 0;
        if (topRow >= 1 && topRow < img.GetHeight() - 1)
        {
            for (var x = x0; x <= x1; x++)
            {
                var a = img.GetPixel(x, topRow - 1); var b = img.GetPixel(x, topRow); var c = img.GetPixel(x, topRow + 1);
                var dr = Math.Abs(b.R8 - (a.R8 + c.R8) * 0.5);
                var dg = Math.Abs(b.G8 - (a.G8 + c.G8) * 0.5);
                var db = Math.Abs(b.B8 - (a.B8 + c.B8) * 0.5);
                var dev = Math.Max(dr, Math.Max(dg, db));
                sum += dev; n++; if (dev > max) max = dev; if (dev > 4.0) over4++;
            }
        }
        var mean = n > 0 ? sum / n : 999.0;
        // Point samples on both sides of the seam for the report/evidence JSON (logical x).
        var points = new List<Dictionary<string, object?>>();
        foreach (var lx in new double[] { 100, 200, 300, 400, 500, 600, 700 })
        {
            var px = (int)Math.Round(padX + (root.Position.X + lx) * sx);
            var rows = new List<int>();
            var rgb = new List<int[]>();
            for (var y = topRow - 2; y <= topRow + 2; y++)
            {
                if (y < 0 || y >= img.GetHeight() || px < 0 || px >= img.GetWidth()) continue;
                var c = img.GetPixel(px, y); rows.Add(y); rgb.Add(new[] { c.R8, c.G8, c.B8 });
            }
            points.Add(new Dictionary<string, object?> { ["logicalX"] = lx, ["physicalX"] = px, ["rows"] = rows, ["rgb"] = rgb });
        }
        var rec = new Dictionary<string, object?>
        {
            ["shot"] = shot, ["width"] = img.GetWidth(), ["height"] = img.GetHeight(),
            ["visible"] = new[] { vis.X, vis.Y }, ["scaleX"] = sx, ["scaleY"] = sy, ["padX"] = padX, ["padY"] = padY,
            ["topRow"] = topRow, ["bottomLastRow"] = bottomLastRow, ["x0"] = x0, ["x1"] = x1, ["n"] = n,
            ["topMeanAbsFromNeighborAvg"] = mean, ["topMaxDev"] = max, ["topOver4"] = over4, ["samples"] = points,
        };
        Check($"top seam continuity {shot} row={topRow} mean<=4 max<=35", n > 0 && mean <= 4.0 && max <= 35.0,
            $"mean={mean:F3} max={max:F2} over4={over4} n={n} range=x{x0}..{x1}");
        return rec;
    }

    private async Task RunAsync()
    {
        LevelScene? scene = null;
        try
        {
            Directory.CreateDirectory(_outDir);
            Engine.TimeScale = 0.0;
            GetTree().Paused = false;
            if (_fullscreen)
            {
                WidescreenLayout.SetFullscreen(true, "r123-probe");
                for (var f = 0; f < 180 && DisplayServer.WindowGetMode() != DisplayServer.WindowMode.Fullscreen; f++) await Frames(1);
                await Frames(8);
            }
            else if (_exclusiveFullscreen)
            {
                DisplayServer.WindowSetMode(DisplayServer.WindowMode.ExclusiveFullscreen);
                for (var f = 0; f < 180 && DisplayServer.WindowGetMode() != DisplayServer.WindowMode.ExclusiveFullscreen; f++) await Frames(1);
                await Frames(8);
            }
            (scene, var rt) = await OpenBattle();
            Check("3-1 battle reached", rt.Phase == LevelPhase.Battle, $"phase={rt.Phase} counter={rt.PoolEffectCounter}");
            await Frames(2);
            var vis = GetViewport().GetVisibleRect().Size;
            var win = DisplayServer.WindowGetSize();
            var mode = DisplayServer.WindowGetMode();
            var root = (Control)scene;
            var stage = Fld<LevelDrawLayer>(scene, "_stageLayer");
            var caustic = scene.GetType().GetField("_poolCausticLayer", Flags)?.GetValue(scene) as LevelDrawLayer;
            var mowerShadow = Fld<LevelDrawLayer>(scene, "_mowerShadowLayer");
            var water = Water(scene);
            var span = (Rect2)typeof(LevelScene).GetMethod("WsSpan", Flags)!.Invoke(scene, null)!;
            var line = $"window={win.X}x{win.Y} mode={mode} visible={F(vis.X)}x{F(vis.Y)} rootPos={Arr(root.Position)} rootSize={Arr(root.Size)} scale={F(GetViewport().GetScreenTransform().Scale.X)},{F(GetViewport().GetScreenTransform().Scale.Y)} wide={MenuSettings.Widescreen16x9} hd={MenuSettings.HdTextures} hdActive={HdTexturePack.Active} span={Arr(span)} camera={F(StageCamera(scene))} counter={rt.PoolEffectCounter} stageRepeat={stage.TextureRepeat} causticLayer={(caustic != null)} causticRepeat={(caustic?.TextureRepeat.ToString() ?? "<none>")} waterReady={water?.Ready} tris={water?.LastDrawnTriangles}";
            GD.Print("R123 POOL STATE " + _tag + " " + line);
            File.WriteAllText(Path.Combine(_outDir, _tag + "_state.txt"), line);
            _stateRecord = new Dictionary<string, object?>
            {
                ["tag"] = _tag, ["window"] = new[] { win.X, win.Y }, ["mode"] = mode.ToString(),
                ["visible"] = new[] { vis.X, vis.Y }, ["rootPos"] = new[] { root.Position.X, root.Position.Y },
                ["rootSize"] = new[] { root.Size.X, root.Size.Y }, ["span"] = Arr(span),
                ["wide"] = MenuSettings.Widescreen16x9, ["hd"] = MenuSettings.HdTextures, ["hdActive"] = HdTexturePack.Active,
                ["stageRepeat"] = stage.TextureRepeat.ToString(), ["causticLayer"] = caustic != null,
                ["causticRepeat"] = caustic?.TextureRepeat.ToString(), ["stageZ"] = stage.ZIndex,
                ["causticZ"] = caustic?.ZIndex, ["stageIndex"] = stage.GetIndex(), ["causticIndex"] = caustic?.GetIndex(),
                ["mowerShadowIndex"] = mowerShadow.GetIndex(), ["counter"] = rt.PoolEffectCounter, ["camera"] = StageCamera(scene),
                ["waterReady"] = water?.Ready, ["tris"] = water?.LastDrawnTriangles, ["clip"] = Arr(water?.LastClipRect ?? default),
            };
            Check("StageLayer TextureRepeat is Disabled (original GL_CLAMP_TO_EDGE for base/shading)",
                stage.TextureRepeat == CanvasItem.TextureRepeatEnum.Disabled, $"stageRepeat={stage.TextureRepeat}");
            Check("Dedicated PoolCausticLayer exists with TextureRepeat Enabled (original mCausticImage Repeat only)",
                caustic != null && caustic.TextureRepeat == CanvasItem.TextureRepeatEnum.Enabled, $"causticRepeat={caustic?.TextureRepeat}");
            Check("R60 PoolCausticLayer sits above StageLayer below all board layers (Stage=-20, Caustic=-19 < LowestBoardZ=-9) and before MowerShadowLayer",
                caustic != null && stage.ZIndex == LevelLayerZ.Stage && caustic.ZIndex == LevelLayerZ.PoolCaustic &&
                LevelLayerZ.Stage < LevelLayerZ.PoolCaustic && LevelLayerZ.PoolCaustic < LevelLayerZ.LowestBoardZ &&
                LevelLayerZ.LowestBoardZ == 5 + RowBandZ.IceOffset &&
                stage.GetIndex() < caustic.GetIndex() && caustic.GetIndex() < mowerShadow.GetIndex(),
                $"z={stage.ZIndex}/{caustic?.ZIndex} lowestBoard={LevelLayerZ.LowestBoardZ} sibling={stage.GetIndex()}/{caustic?.GetIndex()}/{mowerShadow.GetIndex()}");
            Check("PoolCausticLayer stays Always-processing like StageLayer", caustic != null && caustic.ProcessMode == ProcessModeEnum.Always, $"process={caustic?.ProcessMode}");
            Check("Pool water ready, drawn and synced to runtime counter (150 caustic triangles)",
                water != null && water.Ready && water.LastDrawnTriangles == 150 && water.LastCounter == rt.PoolEffectCounter && water.FramesDrawn > 0,
                $"ready={water?.Ready} tris={water?.LastDrawnTriangles} lastCounter={water?.LastCounter} rt={rt.PoolEffectCounter} frames={water?.FramesDrawn}");
            Check("Pool water layers still visible at StageLayer negative slot (no repeat setting on stage)", stage.TextureRepeat == CanvasItem.TextureRepeatEnum.Disabled && stage.Visible && stage.ZIndex == LevelLayerZ.Stage);
            var c1 = rt.PoolEffectCounter;
            var shot1 = await Shot("battle_c" + c1);
            if (shot1 != null) _shots.Add(MeasureTopSeam("battle_c" + c1, shot1, root));
            var frames1 = water?.FramesDrawn ?? 0; var uploads1 = water?.CausticUploads ?? 0;
            for (var i = 0; i < 75; i++) { rt.Step(); await Frames(1); }
            var c2 = rt.PoolEffectCounter;
            var shot2 = await Shot("battle_c" + c2);
            if (shot2 != null) _shots.Add(MeasureTopSeam("battle_c" + c2, shot2, root));
            GD.Print("R123 POOL STATE2 " + _tag + " counter=" + c2 + " camera=" + F(StageCamera(scene)));
            Check("PoolEffectCounter advances with explicit runtime ticks", c2 - c1 == 75, $"c1={c1} c2={c2}");
            Check("Caustic layer keeps drawing/uploading as water animates", (water?.FramesDrawn ?? 0) > frames1 && (water?.CausticUploads ?? 0) > uploads1 && water?.LastCounter == c2,
                $"frames {frames1}->{water?.FramesDrawn} uploads {uploads1}->{water?.CausticUploads} last={water?.LastCounter}");
            if (_shots.Count == 2)
            {
                var m1 = Convert.ToDouble(_shots[0]["topMeanAbsFromNeighborAvg"]); var m2 = Convert.ToDouble(_shots[1]["topMeanAbsFromNeighborAvg"]);
                Check("Seam continuity holds at both frozen water phases (not water animation itself)", Math.Abs(m1 - m2) <= 0.25 && m1 <= 4.0 && m2 <= 4.0, $"mean c{c1}={m1:F3} c{c2}={m2:F3}");
            }
            var doc = new Dictionary<string, object?> { ["state"] = _stateRecord, ["shots"] = _shots, ["pass"] = _passed, ["fail"] = _failed };
            File.WriteAllText(Path.Combine(_outDir, _tag + "_metrics.json"), JsonSerializer.Serialize(doc, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch (Exception ex) { _failed++; GD.PrintErr("R123 POOL EXCEPTION " + ex); }
        finally
        {
            try { if (scene != null && GodotObject.IsInstanceValid(scene)) { scene.QueueFree(); await Frames(2); } } catch (Exception ex) { GD.PrintErr("R123 POOL cleanup " + ex.Message); }
        }
        GD.Print($"R123 POOL SUMMARY tag={_tag} pass={_passed} fail={_failed}");
        await Frames(2);
        GetTree().Quit(_failed == 0 ? 0 : 1);
    }

}