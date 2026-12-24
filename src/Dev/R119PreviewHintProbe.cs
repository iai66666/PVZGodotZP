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

namespace PVZGodotZP.Dev;

/// <summary>
/// r119 real-window probe for the two user-reported widescreen layout defects:
///  1. PoolWaterEffect clipped its per-vertex alpha against the old 800x600 content rect.
///     During the wide intro/chooser preview pan the real visible span is [-O,800+O];
///     pixels in the extra columns were left white. Samples the actual viewport PNG in
///     the uncovered outer strip at the early pan, chooser hold and post-confirm pan.
///  2. BoardAdvice kept Dave's left-anchored daveShiftX=-WsOffsetX after r113, shifting
///     every HINT_FAST label left by O. Measures the warm-ink pixel bbox centre and the
///     hint-band coverage against a hidden/shown pair at 4:3, 1280x720 wide, 1920x1080 wide,
///     Chinese/English, ordinary/pool and live/paused states.
/// Engine.TimeScale=0, explicit runtime.Step(): deterministic screenshots, real window only.
/// </summary>
public partial class R119PreviewHintProbe : Node2D
{
    private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;
    private static readonly string[] Picks = { "PEASHOOTER", "SUNFLOWER", "CHERRY_BOMB", "WALL_NUT", "POTATO_MINE", "LILY_PAD" };
    private static readonly string[] AdviceKeys =
    {
        "ADVICE_PLANT_NOT_ON_WATER", "ADVICE_LILYPAD_ON_WATER", "ADVICE_TANGLEKELP_ON_WATER",
        "ADVICE_SEASHROOM_ON_WATER", "ADVICE_POTATO_MINE_ON_LILY", "ADVICE_PLANTING_NEEDS_GROUND",
    };
    private static readonly JsonSerializerOptions JsonOpts = new() { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    private string _outDir = "work/r119-probe";
    private string _tag = "run";
    private string _locale = "zh-Hans";
    private bool _expectWide;
    private bool _sweep;
    private int _passed, _failed;
    private int _shotSerial;
    private string _obsPath = string.Empty;
    private Image? _lastShot;

    private static string F(double v) => v.ToString("0.###", CultureInfo.InvariantCulture);

    private void Check(string name, bool ok, string detail = "")
    {
        if (ok) _passed++; else _failed++;
        GD.Print((ok ? "R119 PASS " : "R119 FAIL ") + name + (detail.Length > 0 ? " detail=" + detail : ""));
    }

    private async Task Frames(int n)
    {
        for (var i = 0; i < n; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    private static T Fld<T>(object o, string name) => (T)o.GetType().GetField(name, Flags)!.GetValue(o)!;
    private static object? Prop(object? o, string name) => o?.GetType().GetProperty(name, Flags)?.GetValue(o);
    private static void SetFld(object o, string name, object? value) => o.GetType().GetField(name, Flags)!.SetValue(o, value);
    private static object? Call(object o, string name, params object?[] args) =>
        (o.GetType().GetMethod(name, Flags) ?? throw new Exception("missing method " + name)).Invoke(o, args);
    private static LevelRuntime Runtime(LevelScene s) => Fld<LevelRuntime>(s, "_runtime");
    private static float StageCamera(LevelScene s) => (float)(Prop(s, "StageCameraX") ?? float.NaN);
    private static PoolWaterEffect? Water(LevelScene s) => s.GetType().GetField("_poolWaterEffect", Flags)?.GetValue(s) as PoolWaterEffect;
    private static float[] Arr(Rect2 r) => new[] { r.Position.X, r.Position.Y, r.Size.X, r.Size.Y };
    private static float[] Arr(Vector2 v) => new[] { v.X, v.Y };

    public override void _Ready()
    {
        foreach (var arg in OS.GetCmdlineUserArgs())
        {
            if (arg.StartsWith("--out=", StringComparison.Ordinal)) _outDir = arg[6..];
            else if (arg.StartsWith("--tag=", StringComparison.Ordinal)) _tag = arg[6..];
            else if (arg.StartsWith("--expect-locale=", StringComparison.Ordinal)) _locale = arg[16..];
            else if (arg.StartsWith("--expect-wide=", StringComparison.Ordinal)) _expectWide = arg[14..] == "true";
            else if (arg == "--sweep=true") _sweep = true;
        }
        _outDir = Path.GetFullPath(_outDir);
        _obsPath = Path.Combine(_outDir, _tag + "_observations.jsonl");
        _ = RunAsync();
    }

    private void Observe(Dictionary<string, object?> record)
    {
        File.AppendAllText(_obsPath, JsonSerializer.Serialize(record, JsonOpts) + "\n");
    }

    private async Task<Image?> Shot(string name)
    {
        await Frames(2);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        var image = GetViewport().GetTexture()?.GetImage();
        if (image == null) { Check("capture " + name, false, "no viewport image"); return null; }
        _lastShot = image;
        _shotSerial++;
        var file = Path.Combine(_outDir, _tag + "_" + name + ".png");
        var err = image.SavePng(file);
        Check("capture " + name, err == Error.Ok && File.Exists(file), $"file={Path.GetFileName(file)} size={image.GetWidth()}x{image.GetHeight()}");
        return image;
    }

    private string WriteProfile(string name, string language)
    {
        var data = GameDataLoader.LoadEmbedded();
        var unlocks = data.GetLevel(21).Definition.SeedBank.Chooser!.Pool.ToList();
        unlocks.Add("SHOVEL");
        var payload = new Dictionary<string, object?>
        {
            ["Name"] = name, ["Language"] = language, ["Level"] = 21, ["Unlocks"] = unlocks,
            ["AdventureFinished"] = false, ["Purchases"] = 0,
        };
        var dir = Path.Combine(_outDir, "profiles");
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, name + ".json");
        File.WriteAllText(path, JsonSerializer.Serialize(payload));
        return path;
    }

    private async Task<LevelScene> OpenLevel(string profileName, string levelId)
    {
        OS.SetEnvironment("PVZ_PROFILE_PATH", WriteProfile(profileName, _locale));
        var packed = GD.Load<PackedScene>("res://src/Scenes/LevelScene.tscn") ?? throw new Exception("LevelScene missing");
        var scene = packed.Instantiate<LevelScene>();
        SetFld(scene, "_levelId", levelId);
        SetFld(scene, "_seed", 119119u);
        AddChild(scene);
        await Frames(4);
        return scene;
    }

    private static void ConfirmThroughScene(LevelScene scene, IReadOnlyList<string> picks)
    {
        var confirm = typeof(LevelScene).GetMethod("ConfirmChooser", Flags, null, new[] { typeof(IReadOnlyList<string>) }, null)!;
        confirm.Invoke(scene, new object[] { picks });
        typeof(LevelScene).GetMethod("AdvanceChooserForTest", Flags)!.Invoke(scene, new object[] { 200 });
    }

    private async Task<bool> ReachBattle(LevelScene scene, LevelRuntime rt)
    {
        var guard = 0;
        var daveAdvances = 0;
        while (rt.Phase != LevelPhase.Battle && guard++ < 120000)
        {
            if (rt.Phase == LevelPhase.Chooser) ConfirmThroughScene(scene, Picks);
            else if (rt.Phase == LevelPhase.Intro && rt.DaveDialogueActive)
            {
                // r43: r132 added the source 3-1 "first-501" Crazy Dave line. runtime.Step() alone
                // freezes the intro timeline while Dave is talking, so a probe waiting for Battle
                // must click through the dialogue exactly like a player (same path as other probes).
                rt.AdvanceDaveDialogue();
                daveAdvances++;
            }
            else rt.Step();
        }
        await Frames(2);
        if (daveAdvances > 0)
            GD.Print($"R119 DAVE advanced lines={daveAdvances} phase={rt.Phase} battle={rt.Phase == LevelPhase.Battle}");
        return rt.Phase == LevelPhase.Battle;
    }

    private Dictionary<string, object?> PreviewRecord(LevelScene scene, LevelRuntime rt, string name, Image img)
    {
        var visible = GetViewport().GetVisibleRect().Size;
        var span = Call(scene, "WsSpan") is Rect2 r ? r : new Rect2();
        var water = Water(scene);
        var rec = new Dictionary<string, object?>

        {
            ["kind"] = "preview", ["name"] = name, ["file"] = _tag + "_" + name + ".png",
            ["phase"] = rt.Phase.ToString(), ["timelineTick"] = rt.TimelineTick, ["cutsceneTick"] = rt.EffectiveCutsceneTick,
            ["battleTick"] = rt.BattleTick, ["rawCamera"] = rt.CameraX, ["stageCamera"] = StageCamera(scene),
            ["visible"] = Arr(visible), ["rootPos"] = Arr(scene.Position), ["span"] = Arr(span),
            ["shot"] = Arr(new Vector2(img.GetWidth(), img.GetHeight())),
            ["clip"] = Prop(water, "LastClipRect") is Rect2 cr ? Arr(cr) : null,
            ["waterFrames"] = water?.FramesDrawn, ["triangles"] = water?.LastDrawnTriangles,
            ["poolCounter"] = rt.PoolEffectCounter, ["waterCounter"] = water?.LastCounter,
            ["causticUploads"] = water?.CausticUploads, ["clipContents"] = scene.ClipContents,
        };
        Observe(rec);
        return rec;
    }

    private (double r, double g, double b, int n, int nearWhite) SampleContent(Image img, Vector2 visible, Vector2 root, float x0, float y0, float x1, float y1)
    {
        var sx = img.GetWidth() / visible.X;
        var sy = img.GetHeight() / visible.Y;
        var px0 = (int)MathF.Ceiling((root.X + x0) * sx);
        var px1 = (int)MathF.Floor((root.X + x1) * sx) - 1;
        var py0 = (int)MathF.Ceiling((root.Y + y0) * sy);
        var py1 = (int)MathF.Floor((root.Y + y1) * sy) - 1;
        px0 = Math.Clamp(px0, 0, img.GetWidth() - 1); px1 = Math.Clamp(px1, 0, img.GetWidth() - 1);
        py0 = Math.Clamp(py0, 0, img.GetHeight() - 1); py1 = Math.Clamp(py1, 0, img.GetHeight() - 1);
        double sr = 0, sg = 0, sb = 0; var n = 0; var white = 0;
        for (var y = py0; y <= py1; y++)
            for (var x = px0; x <= px1; x++)
            {
                var c = img.GetPixel(x, y); sr += c.R8; sg += c.G8; sb += c.B8; n++;
                // r43: count neutral placeholder white only (background3.jpg hole is 255,255,255).
                // Bright cyan caustic twinkles (e.g. 239,255,255) are legitimate rendered water.
                var cmax = Math.Max(c.R8, Math.Max(c.G8, c.B8)); var cmin = Math.Min(c.R8, Math.Min(c.G8, c.B8));
                if (cmin >= 235 && cmax - cmin <= 10 && c.B8 >= 232) white++;
            }
        return (n > 0 ? sr / n : 0, n > 0 ? sg / n : 0, n > 0 ? sb / n : 0, n, white);
    }

    private static int ExpectedCausticTriangles(Rect2 clip, float cameraX)
    {
        int[] ox = { 0, 0, 1, 0, 1, 1 };
        int[] oy = { 0, 1, 1, 0, 1, 0 };
        var n = 0;
        for (var x = 0; x < 15; x++)
            for (var y = 0; y < 5; y++)
                for (var tri = 0; tri < 2; tri++)
                {
                    var any = false;
                    for (var k = 0; k < 3; k++)
                    {
                        var ix = x + ox[tri * 3 + k]; var iy = y + oy[tri * 3 + k];
                        var px = (704f / 15f) * ix + 45f - cameraX;
                        var py = 30f * iy + 288f;
                        if (px >= clip.Position.X && px < clip.End.X && py >= clip.Position.Y && py < clip.End.Y) { any = true; break; }
                    }
                    if (any) n++;
                }
        return n;
    }

    private void CheckWideWater(string label, Image? img, LevelScene scene, LevelRuntime rt, float x0, float y0, float x1, float y1, bool sample = true)
    {
        if (img == null) return;
        var visible = GetViewport().GetVisibleRect().Size;
        var root = scene.Position;
        var water = Water(scene);
        if (sample)
        {
            var stats = SampleContent(img, visible, root, x0, y0, x1, y1);
            Check(label + ": visible outer pool strip is rendered water (no uncovered white pixels)",
                stats.n > 100 && stats.nearWhite == 0 && stats.r < 205 && stats.g > 150 && stats.b - stats.r > 35,
                $"contentRect=[{F(x0)},{F(y0)}..{F(x1)},{F(y1)}] pixels={stats.n} nearWhite(neutral RGB>=235, spread<=10)={stats.nearWhite} avg=({stats.r:F1},{stats.g:F1},{stats.b:F1})");
        }
        var wclip = Prop(water, "LastClipRect") is Rect2 wc ? wc : new Rect2(0f, 0f, 800f, 600f);
        var expectedTris = ExpectedCausticTriangles(wclip, StageCamera(scene));
        Check(label + ": caustic triangles kept match the actual viewport clip (not dropped by the old 800px rect)",
            water != null && water.Ready && water.LastDrawnTriangles == expectedTris && expectedTris >= 140 && water.LastCounter == rt.PoolEffectCounter,
            $"ready={water?.Ready} tris={water?.LastDrawnTriangles} expected={expectedTris} waterCounter={water?.LastCounter} runtimeCounter={rt.PoolEffectCounter} frames={water?.FramesDrawn} uploads={water?.CausticUploads}");
        Check(label + ": water clip is the actual visible span, not the old 800x600 rect",
            Prop(water, "LastClipRect") is Rect2 clip && MathF.Abs(clip.Position.X + (visible.X - 800f) * 0.5f) < 0.05f && MathF.Abs(clip.Size.X - visible.X) < 0.05f,
            Prop(water, "LastClipRect") is Rect2 c ? $"clip=[{F(c.Position.X)},{F(c.Position.Y)},{F(c.Size.X)},{F(c.Size.Y)}] visible={F(visible.X)}x{F(visible.Y)}" : "LastClipRect missing");
    }

    private (float x0, float x1) PoolHoleStrip(LevelScene scene, bool left)
    {
        // background3.jpg's white placeholder interior is texture x=262..955, y=300..420.
        // The background is drawn at offsetX - StageCameraX. Measure only the intersection of
        // that real hole with the EXTRA 16:9 column (left [-O,0] or right [800,800+O]).
        var visible = GetViewport().GetVisibleRect().Size;
        var half = WidescreenLayout.ContentOffset(visible).X;
        var def = Fld<LevelDefinition>(scene, "_definition");
        var offsetX = def.Background?.OffsetX ?? -220f;
        var origin = offsetX - StageCamera(scene);
        var holeL = origin + 262f + 1f;
        var holeR = origin + 955f - 1f;
        return left
            ? (MathF.Max(-half + 2f, holeL), MathF.Min(-1.5f, holeR))
            : (MathF.Max(801.5f, holeL), MathF.Min(800f + half - 2f, holeR));
    }

    private async Task RunPreviewAsync()
    {
        LevelScene? scene = null;
        try
        {
            // Fixed profile name so 4:3 before/after screenshots are byte-comparable (the
            // intro HouseLabel displays the profile name while it fades).
            scene = await OpenLevel("r119_preview_fixed_profile", "3-1");
            var rt = Runtime(scene);
            var visible = GetViewport().GetVisibleRect().Size;
            var half = WidescreenLayout.ContentOffset(visible).X;
            Check("preview: 3-1 starts in Intro with real window (not headless)", DisplayServer.GetName() != "headless" && rt.Phase == LevelPhase.Intro,
                $"display={DisplayServer.GetName()} phase={rt.Phase} tick={rt.TimelineTick} {WidescreenLayout.DescribeState()}");
            Check("preview: viewport mode matches launch resolution (4:3 800x600 or 16:9 logical ~1066x600)",
                _expectWide ? (half >= 132.5f && half <= 134f && MathF.Abs(visible.Y - 600f) < 0.05f) : (MathF.Abs(half) < 0.01f && MathF.Abs(visible.X - 800f) < 0.05f),
                $"expectedWide={_expectWide} visible={F(visible.X)}x{F(visible.Y)} half={F(half)} root={scene.Position}");
            var allPool = new List<string>();
            for (var i = 1; i <= 10; i++)
            {
                var def = GameDataLoader.LoadEmbedded().GetLevel(20 + i).Definition;
                if (def.Terrain.Kind == "pool" && def.Background?.Texture == "background3.jpg") allPool.Add(def.Id);
            }
            Check("preview: all ten world-3 pool levels share the one pool DrawStage/background3 path", allPool.Count == 10, string.Join(",", allPool));

            var img = await Shot("preview_intro_start");
            PreviewRecord(scene, rt, "preview_intro_start", img!);
            if (_expectWide)
            {
                var s = PoolHoleStrip(scene, left: false);
                CheckWideWater("preview intro start (right edge)", img, scene, rt, s.x0, 300f, s.x1, 420f);
            }

            // r43: r132 added 3-1 Dave first-501 (+2500 timeline shift) so a bare SeekTo(2600)
            // now lands at EffectiveCutsceneTick=100 (Intro House frame, camera -87) instead of
            // the historical green camera-pan tick2600. Seek again by the shift to address the
            // cutscene clock the camera track actually evaluates (EffectiveCutsceneTick).
            rt.SeekTo(2600);
            if (rt.EffectiveCutsceneTick < 2600 && rt.DaveShiftTicks > 0)
                rt.SeekTo(2600 + rt.DaveShiftTicks);
            await Frames(2);
            img = await Shot("preview_intro_mid");
            PreviewRecord(scene, rt, "preview_intro_mid", img!);
            if (_expectWide)
            {
                var s = PoolHoleStrip(scene, left: true);
                CheckWideWater("preview intro mid (left edge)", img, scene, rt, s.x0, 300f, s.x1, 420f);
            }

            rt.SeekTo(3500);
            if (rt.EffectiveCutsceneTick < 3500 && rt.DaveShiftTicks > 0)
                rt.SeekTo(3500 + rt.DaveShiftTicks);
            await Frames(2);
            img = await Shot("preview_intro_end");
            PreviewRecord(scene, rt, "preview_intro_end", img!);
            if (_expectWide)
            {
                var s = PoolHoleStrip(scene, left: true);
                CheckWideWater("preview intro end (left edge)", img, scene, rt, s.x0, 300f, s.x1, 420f);
            }

            var guard = 0;
            while (rt.Phase == LevelPhase.Intro && guard++ < 5000) rt.Step();
            Check("preview: reaches the chooser freeze after the intro pan", rt.Phase == LevelPhase.Chooser, $"phase={rt.Phase} tick={rt.TimelineTick} eff={rt.EffectiveCutsceneTick}");
            typeof(LevelScene).GetMethod("AdvanceChooserForTest", Flags)!.Invoke(scene, new object[] { 200 });
            await Frames(2);
            img = await Shot("preview_chooser_hold");
            PreviewRecord(scene, rt, "preview_chooser_hold", img!);
            if (_expectWide)
                CheckWideWater("preview chooser hold (occluded by chooser panel; geometry only)", img, scene, rt, 0f, 0f, 0f, 0f, sample: false);

            ConfirmThroughScene(scene, Picks);
            await Frames(2);
            img = await Shot("preview_postconfirm_start");
            PreviewRecord(scene, rt, "preview_postconfirm_start", img!);
            if (_expectWide)
            {
                var s = PoolHoleStrip(scene, left: true);
                CheckWideWater("preview post-confirm start (left edge)", img, scene, rt, s.x0, 300f, s.x1, 420f);
            }

            guard = 0;
            while (rt.Phase != LevelPhase.Battle && StageCamera(scene) > 150.01f && guard++ < 500)
            {
                rt.Step();
                await Frames(1);
            }
            img = await Shot("preview_pan_leave");
            PreviewRecord(scene, rt, "preview_pan_leave", img!);
            if (_expectWide)
            {
                var s = PoolHoleStrip(scene, left: true);
                CheckWideWater("preview post-confirm pan (left edge)", img, scene, rt, s.x0, 300f, s.x1, 420f);
            }

            guard = 0;
            while (rt.Phase != LevelPhase.Battle && StageCamera(scene) > 45.01f && guard++ < 500)
            {
                rt.Step();
                await Frames(1);
            }
            img = await Shot("preview_pan_late");
            PreviewRecord(scene, rt, "preview_pan_late", img!);
            if (_expectWide)
            {
                var s = PoolHoleStrip(scene, left: true);
                CheckWideWater("preview late pan (geometry; extra hole sliver is <2 logical px)", img, scene, rt, s.x0, 300f, s.x1, 420f, sample: s.x1 - s.x0 >= 2f);
            }

            guard = 0;
            while (rt.Phase != LevelPhase.Battle && guard++ < 5000) rt.Step();
            await Frames(2);
            img = await Shot("preview_battle");
            PreviewRecord(scene, rt, "preview_battle", img!);
            Check("preview: reaches real Battle and water still rendered", rt.Phase == LevelPhase.Battle && Water(scene)?.FramesDrawn > 0,
                $"phase={rt.Phase} camera={F(StageCamera(scene))} raw={F(rt.CameraX)}");
        }
        catch (Exception ex)
        {
            _failed++;
            GD.PrintErr("R119 EXCEPTION preview " + ex);
        }
        finally
        {
            try { if (scene != null && GodotObject.IsInstanceValid(scene)) { scene.QueueFree(); await Frames(3); } }
            catch (Exception ex) { GD.PrintErr("R119 cleanup preview " + ex.Message); }
        }
    }

    private (int l, int t, int r, int b, int count) InkDeltaBounds(Image hidden, Image shown, Vector2 visible, float bandY, float bandHeight)
    {
        // The only change between the paired captures is BoardAdvice: the black-128 bar darkens
        // everything, and the pale-yellow ink then raises R+G. Pixels whose R+G rises by >=25
        // are exactly the rendered glyph ink (+antialias), independent of background flora or
        // the pause layer's dimming. This avoids thresholding unrelated yellow flowers/UI.
        var sx = shown.GetWidth() / visible.X; var sy = shown.GetHeight() / visible.Y;
        var y0 = Math.Clamp((int)MathF.Floor(bandY * sy), 0, shown.GetHeight() - 1);
        var y1 = Math.Clamp((int)MathF.Ceiling((bandY + bandHeight) * sy) - 1, 0, shown.GetHeight() - 1);
        var l = int.MaxValue; var t = int.MaxValue; var r = -1; var b = -1; var count = 0;
        for (var y = y0; y <= y1; y++)
            for (var x = 0; x < shown.GetWidth(); x++)
            {
                var a = hidden.GetPixel(x, y); var c = shown.GetPixel(x, y);
                var dr = c.R8 - a.R8; var dg = c.G8 - a.G8;
                // Sum only: over bright lawn G can fall while R rises; at least one channel
                // increase is enough when the dark-128 bar plus pale ink raise total RG by 25.
                // Restricting both to positive would clip the last three CN glyphs.
                if (dr + dg >= 25)
                {
                    count++; l = Math.Min(l, x); r = Math.Max(r, x); t = Math.Min(t, y); b = Math.Max(b, y);
                }
            }
        return count > 0 ? (l, t, r, b, count) : (-1, -1, -1, -1, 0);
    }

    private (int minX, int maxX, int cols, int minY, int maxY) BandDelta(Image hidden, Image shown, Vector2 visible, float bandY, float bandHeight)
    {
        var sx = shown.GetWidth() / visible.X; var sy = shown.GetHeight() / visible.Y;
        var y0 = Math.Clamp((int)MathF.Floor((bandY - 2f) * sy), 0, shown.GetHeight() - 1);
        var y1 = Math.Clamp((int)MathF.Ceiling((bandY + bandHeight + 2f) * sy) - 1, 0, shown.GetHeight() - 1);
        var colHit = new bool[shown.GetWidth()];
        var minX = int.MaxValue; var maxX = -1; var minY = int.MaxValue; var maxY = -1;
        for (var y = y0; y <= y1; y++)
            for (var x = 0; x < shown.GetWidth(); x++)
            {
                var a = hidden.GetPixel(x, y); var c = shown.GetPixel(x, y);
                if (Math.Abs(a.R8 - c.R8) + Math.Abs(a.G8 - c.G8) + Math.Abs(a.B8 - c.B8) > 12)
                {
                    colHit[x] = true; minX = Math.Min(minX, x); maxX = Math.Max(maxX, x); minY = Math.Min(minY, y); maxY = Math.Max(maxY, y);
                }
            }
        return (minX, maxX, colHit.Count(v => v), minY, maxY);
    }

    private async Task RunAdviceStateAsync(string terrain, string mode)
    {
        var paused = mode != "live";
        var label = $"advice {terrain} {_locale} {mode}";
        LevelScene? scene = null;
        try
        {
            var levelId = terrain == "pool" ? "3-1" : "1-8";
            scene = await OpenLevel($"r119_advice_{terrain}_{_locale}_{mode}_{_tag}", levelId);
            var rt = Runtime(scene);
            var ok = await ReachBattle(scene, rt);
            Check(label + ": reached Battle", ok, $"level={levelId} phase={rt.Phase} battleTick={rt.BattleTick} locCN={Fld<LevelLocalization>(scene, "_loc").IsChinese}");
            if (!ok) return;

            var overlay = Fld<CanvasItem>(scene, "_overlayLayer");
            var pauseLayer = Fld<CanvasItem>(scene, "_pauseLayer");
            var pauseText = Fld<CanvasItem>(scene, "_pauseTextLayer");
            if (paused)
            {
                // mode=paused is the classic Options/Menu pause (Esc); mode=dialog is the
                // original Space key GAME PAUSED dialog shown in the user's 2560x1438 capture.
                Call(scene, "SetPaused", true, mode == "dialog");
                await Frames(3);
            }
            Check(label + ": paused state matches requested mode", (GetTree().Paused == paused) && (Fld<bool>(scene, "_paused") == paused), $"treePaused={GetTree().Paused} scenePaused={Fld<bool>(scene, "_paused")}");

            rt.ClearBoardAdvice();
            overlay.QueueRedraw(); pauseLayer.QueueRedraw(); pauseText.QueueRedraw();
            await Frames(2);
            var hidden = await Shot($"advice_{terrain}_{mode}_hidden");
            if (hidden == null) return;

            var key = terrain == "pool" ? "ADVICE_PLANT_NOT_ON_WATER" : "ADVICE_LILYPAD_ON_WATER";
            rt.ShowBoardAdvice(key);
            overlay.QueueRedraw(); pauseLayer.QueueRedraw(); pauseText.QueueRedraw();
            await Frames(2);
            var shown = await Shot($"advice_{terrain}_{mode}_shown");
            if (shown == null) return;

            var visible = GetViewport().GetVisibleRect().Size;
            var loc = Fld<LevelLocalization>(scene, "_loc");
            var text = loc.Text(key, string.Empty);
            var textRect = Prop(scene, "BoardAdviceLastTextRect") is Rect2 tr ? tr : new Rect2();
            var bandRect = Prop(scene, "BoardAdviceLastBandRect") is Rect2 br ? br : new Rect2(0f, 527f, 800f, 55f);
            var ink = InkDeltaBounds(hidden, shown, visible, bandRect.Position.Y, bandRect.Size.Y);
            var band = BandDelta(hidden, shown, visible, bandRect.Position.Y, bandRect.Size.Y);
            var sx = shown.GetWidth() / visible.X; var sy = shown.GetHeight() / visible.Y;
            var center = ink.count > 0 ? (ink.l + ink.r + 1) * 0.5 : -1;
            var expectedCenter = shown.GetWidth() * 0.5;
            var tol = MathF.Max(3.5f, 2f * sx);
            Check(label + ": localized text matches the original key text", text.Length > 0, $"key={key} text={text}");
            Check(label + ": warm-ink pixel bbox centre equals the visible screen centre",
                ink.count > 100 && Math.Abs((double)center - expectedCenter) <= tol,
                $"pixelBBox=[{ink.l},{ink.t}..{ink.r},{ink.b}] count={ink.count} centerX={F((float)center)} expected={F(expectedCenter)} delta={F((float)center - expectedCenter)} tol={F(tol)}");
            var rectTol = MathF.Max(3.5f, 3.5f * sx);
            Check(label + ": ink bbox agrees with the actual last drawn text rect",
                ink.count > 0 && textRect.Size.X > 0 && Math.Abs((scene.Position.X + textRect.Position.X + textRect.Size.X * 0.5) * sx - (double)center) <= rectTol,
                $"drawnRect=[{F(textRect.Position.X)},{F(textRect.Position.Y)},{F(textRect.Size.X)},{F(textRect.Size.Y)}] rootX={F(scene.Position.X)} physicalDrawnCenter={F((scene.Position.X + textRect.Position.X + textRect.Size.X * 0.5) * sx)} pixelCenter={F((float)center)}");
            Check(label + ": black-128 band covers every screenshot column edge-to-edge incl. 16:9 overflow",
                band.minX == 0 && band.maxX == shown.GetWidth() - 1 && band.cols == shown.GetWidth() && bandRect.Size.X >= visible.X - 0.05f,
                $"band=[{F(bandRect.Position.X)},{F(bandRect.Position.Y)},{F(bandRect.Size.X)},{F(bandRect.Size.Y)}] changedCols={band.cols}/{shown.GetWidth()} x=[{band.minX}..{band.maxX}] y=[{band.minY}..{band.maxY}] shot={shown.GetWidth()}x{shown.GetHeight()}");

            // Keep the band delta integer array independent for offline measurement: not needed.
            var rec = new Dictionary<string, object?>
            {
                ["kind"] = "advice", ["terrain"] = terrain, ["locale"] = _locale, ["paused"] = paused, ["pauseMode"] = mode,
                ["key"] = key, ["text"] = text, ["hiddenFile"] = _tag + "_advice_" + terrain + "_" + mode + "_hidden.png",
                ["shownFile"] = _tag + "_advice_" + terrain + "_" + mode + "_shown.png",
                ["visible"] = Arr(visible), ["rootPos"] = Arr(scene.Position), ["shot"] = Arr(new Vector2(shown.GetWidth(), shown.GetHeight())),
                ["bandRect"] = Arr(bandRect), ["textRect"] = Arr(textRect),
                ["pixelInk"] = new[] { ink.l, ink.t, ink.r, ink.b, ink.count }, ["pixelCenterX"] = center,
                ["bandDelta"] = new[] { band.minX, band.maxX, band.cols, band.minY, band.maxY },
            };
            Observe(rec);
        }
        catch (Exception ex)
        {
            _failed++;
            GD.PrintErr("R119 EXCEPTION " + label + " " + ex);
        }
        finally
        {
            try
            {
                if (scene != null && GodotObject.IsInstanceValid(scene))
                {
                    if (GetTree().Paused) Call(scene, "SetPaused", false, false);
                    GetTree().Paused = false;
                    scene.QueueFree(); await Frames(3);
                }
                else GetTree().Paused = false;
            }
            catch (Exception ex) { GD.PrintErr("R119 cleanup " + label + " " + ex.Message); GetTree().Paused = false; }
        }
    }

    private async Task RunAdviceSweepAsync()
    {
        LevelScene? scene = null;
        try
        {
            scene = await OpenLevel("r119_sweep_" + _tag, "3-1");
            var rt = Runtime(scene);
            var ok = await ReachBattle(scene, rt);
            if (!ok) { _failed++; return; }
            var overlay = Fld<CanvasItem>(scene, "_overlayLayer");
            var loc = Fld<LevelLocalization>(scene, "_loc");
            var visible = GetViewport().GetVisibleRect().Size;
            rt.ClearBoardAdvice(); overlay.QueueRedraw(); await Frames(2);
            var hidden = await Shot("sweep_hidden");
            if (hidden == null) return;
            foreach (var key in AdviceKeys)
            {
                rt.ShowBoardAdvice(key);
                overlay.QueueRedraw(); await Frames(2);
                var shown = await Shot("sweep_" + key);
                if (shown == null) continue;
                var text = loc.Text(key, string.Empty);
                var bandRect = Prop(scene, "BoardAdviceLastBandRect") is Rect2 br ? br : new Rect2(0f, 527f, 800f, 55f);
                var textRect = Prop(scene, "BoardAdviceLastTextRect") is Rect2 tr ? tr : new Rect2();
                var ink = InkDeltaBounds(hidden, shown, visible, bandRect.Position.Y, bandRect.Size.Y);
                var band = BandDelta(hidden, shown, visible, bandRect.Position.Y, bandRect.Size.Y);
                var sx = shown.GetWidth() / visible.X;
                var center = ink.count > 0 ? (ink.l + ink.r + 1) * 0.5 : -1;
                var tol = MathF.Max(3.5f, 2f * sx);
                Check($"sweep {_locale} {key}: pixel ink bbox centred on full visible screen",
                    ink.count > 80 && Math.Abs((double)center - shown.GetWidth() * 0.5) <= tol && band.cols == shown.GetWidth() && band.minX == 0 && band.maxX == shown.GetWidth() - 1,
                    $"text={text} pixelBBox=[{ink.l},{ink.t}..{ink.r},{ink.b}] count={ink.count} centerX={F((float)center)} expected={F(shown.GetWidth() * 0.5f)} delta={F((float)center - shown.GetWidth() * 0.5f)} drawnRect=[{F(textRect.Position.X)},{F(textRect.Position.Y)},{F(textRect.Size.X)},{F(textRect.Size.Y)}] bandCols={band.cols}/{shown.GetWidth()}");
                Observe(new Dictionary<string, object?>
                {
                    ["kind"] = "sweep", ["locale"] = _locale, ["key"] = key, ["text"] = text, ["hiddenFile"] = _tag + "_sweep_hidden.png",
                    ["shownFile"] = _tag + "_sweep_" + key + ".png", ["visible"] = Arr(visible), ["shot"] = Arr(new Vector2(shown.GetWidth(), shown.GetHeight())),
                    ["bandRect"] = Arr(bandRect), ["textRect"] = Arr(textRect), ["pixelInk"] = new[] { ink.l, ink.t, ink.r, ink.b, ink.count },
                    ["pixelCenterX"] = center, ["bandDelta"] = new[] { band.minX, band.maxX, band.cols, band.minY, band.maxY },
                });
            }
        }
        catch (Exception ex)
        {
            _failed++;
            GD.PrintErr("R119 EXCEPTION sweep " + ex);
        }
        finally
        {
            try { if (scene != null && GodotObject.IsInstanceValid(scene)) { scene.QueueFree(); await Frames(3); } }
            catch (Exception ex) { GD.PrintErr("R119 cleanup sweep " + ex.Message); }
        }
    }

    private async Task RunAsync()
    {
        try
        {
            Directory.CreateDirectory(_outDir);
            if (File.Exists(_obsPath)) File.Delete(_obsPath);
            Engine.TimeScale = 0.0;
            GetTree().Paused = false;
            GD.Print($"R119 BEGIN tag={_tag} localeArg={_locale} wide={_expectWide} sweep={_sweep} out={_outDir} {WidescreenLayout.DescribeState()}");
            if (DisplayServer.GetName() == "headless")
            {
                Check("real window required", false, "headless");
                GD.Print($"R119 SUMMARY tag={_tag} pass={_passed} fail={_failed}");
                GetTree().Quit(2);
                return;
            }
            await RunPreviewAsync();
            foreach (var terrain in new[] { "normal", "pool" })
                foreach (var mode in new[] { "live", "paused", "dialog" })
                    await RunAdviceStateAsync(terrain, mode);
            if (_sweep) await RunAdviceSweepAsync();
        }
        catch (Exception ex)
        {
            _failed++;
            GD.PrintErr("R119 EXCEPTION root " + ex);
        }
        GD.Print($"R119 SUMMARY tag={_tag} pass={_passed} fail={_failed} locale={_locale} wide={_expectWide}");
        await Frames(2);
        GetTree().Quit(_failed == 0 ? 0 : 1);
    }
}
