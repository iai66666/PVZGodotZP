using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.Level;
using PVZGodotZP.Presentation.Actors;
using PVZGodotZP.Presentation.Reanim;

namespace PVZGodotZP.Dev;

/// <summary>
/// r59 blink overlay base-pose / pixel probe (critic R58-A01 P3).
///   * Data: only P_10 Sun-shroom declares BlinkDefinition.BasePoseFrame=6 (original
///     PlantInitialize aBodyReanim->mFrameBasePose=6, GOTY Plant.cpp:372-376; EN 0x45db60);
///     every other blink leaves the original default -1 (host current-animation start).
///   * Real LevelRuntime P_10: natural SMALL anim_idle[5..16] -> blink, grow for 12000 ticks to
///     BIG anim_bigidle[39..50] -> blink. The overlay is checked against BlinkPoseOracle, an
///     independent double-precision re-derivation from raw asset frames using the original
///     constant 6, never production UpdateBlinkLayerPose or ReanimPlayer.GetAttachOverlayTransform.
///   * Windowed pixel probe: captures the real rendered blink layer alone on a flat backdrop
///     at the closed-eye cel (anim_blink frame 2) for SMALL and BIG; compares the measured
///     non-background bounding box / intensity-weighted centroid with the independently
///     projected 26x21 texture rectangle. Also saves full composite shots for inspection.
///   * Regressions in the same real runtime: Scaredy two host eye tracks (anim_eye1/anim_eye2)
///     hidden during blink and restored after, Potato Mine armed overlay base=anim_armed start20,
///     Peashooter head-attached overlay following the animated head layer and its own base start.
/// Run headless: Godot --headless --path . res://src/Dev/BlinkPoseR59Probe.tscn
/// Window: Godot --path . --resolution 800x600 --fixed-fps 60 --mute res://src/Dev/BlinkPoseR59Probe.tscn -- --out=D:/.../out
/// </summary>
public partial class BlinkPoseR59Probe : Node2D
{
    private int _checks;
    private int _failures;
    private int _skipped;
    private GameData _data = null!;
    private LevelAssets _assets = null!;
    private ActorCatalog _catalog = null!;
    private string _outDir = string.Empty;
    private bool _canCapture;
    private const int CaptureWidth = 800;
    private const int CaptureHeight = 600;
    private ColorRect _background = null!;
    private readonly List<Node2D> _layers = new();

    private void Check(string name, bool ok, string detail = "")
    {
        _checks++;
        if (!ok) _failures++;
        var line = "BLINKPOSE59 " + (ok ? "PASS " : "FAIL ") + name + (detail.Length > 0 ? " | " + detail : "");
        GD.Print(line);
        if (!ok) GD.PrintErr(line);
    }

    private void Skip(string name, string why)
    {
        _skipped++;
        GD.Print("BLINKPOSE59 SKIP " + name + " | " + why);
    }

    private static string F(double v) => v.ToString("0.#####", CultureInfo.InvariantCulture);
    private static string V(Vector2 v) => "(" + F(v.X) + "," + F(v.Y) + ")";
    private static string M(BlinkOracleAffine m) => "X=(" + F(m.Xx) + "," + F(m.Xy) + ") Y=(" + F(m.Yx) + "," + F(m.Yy) + ") O=(" + F(m.Tx) + "," + F(m.Ty) + ") scale=" + F(m.LinearScaleApprox);

    private sealed class Rig
    {
        public required LevelRuntime Runtime { get; init; }
        public required Node2D Layer { get; init; }
    }

    private static LevelDefinition SyntheticLevel(string id, params string[] seeds) => new()
    {
        SchemaVersion = LevelDefinition.CurrentSchemaVersion,
        Index = 1,
        Id = id,
        Area = 1,
        Sub = 1,
        Type = "adventure",
        Terrain = new LevelTerrainDefinition { Kind = "night", Rows = 1, PlayableRows = new List<int> { 0 } },
        StartingSun = 2000,
        SeedBank = new LevelSeedBankDefinition { Mode = "locked", Capacity = seeds.Length, Seeds = seeds.ToList() },
        AllowedZombies = new List<string> { "ZOMBIE" },
        Waves = new LevelWavesDefinition
        {
            Mode = "script", Count = 1, FirstCountdown = 50000,
            Script = new List<LevelScriptWaveDefinition>
            {
                new() { Countdown = 50000, Flag = false, HugeWave = false, Zombies = new List<string> { "ZOMBIE" } },
            },
        },
    };

    private Rig NewRig(string tag, uint seed, params string[] cards)
    {
        var definition = SyntheticLevel("r59-blink-pose-" + tag, cards);
        var plan = LevelInterpreter.Interpret(definition, _data);
        var layer = new Node2D { Name = "R59PoseLayer_" + tag };
        AddChild(layer);
        _layers.Add(layer);
        var bridge = new ActorSceneBridge(_assets);
        var runtime = new LevelRuntime(_data, definition, plan, _assets, new LevelAudioBridge(this), bridge, layer,
            seed: seed, playerName: "BlinkPoseR59Probe", deferStartupAudio: true,
            chooserProfile: new SeedChooserProfile { Level = 8, Unlocks = cards },
            chooserPolicy: SeedChooserPolicyKind.UnlockCount);
        runtime.ConfirmChooser(cards);
        return new Rig { Runtime = runtime, Layer = layer };
    }

    private static int Slot(LevelRuntime runtime, string seed) =>
        runtime.BattleCards.ToList().FindIndex(c => string.Equals(c.SeedId, seed, StringComparison.OrdinalIgnoreCase));

    private static PlantActor? FindPlant(Rig rig, string actorId) =>
        rig.Layer.GetChildren().OfType<PlantActor>().FirstOrDefault(a =>
            a.State.IsPlant && a.State.IsAlive && string.Equals(a.State.ActorId.Value, actorId, StringComparison.Ordinal));

    private static float BodyFps(Actor actor)
    {
        var body = actor.Sprite?.Body;
        return body?.Definition is null ? -1f : body.Speed * body.Definition.Fps;
    }

    // ------------------------------------------------------------------ viewport / pixels

    private async Task<Image> GrabAsync()
    {
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        var image = GetViewport().GetTexture().GetImage();
        if (image.GetFormat() != Image.Format.Rgba8) image.Convert(Image.Format.Rgba8);
        return image;
    }

    private void SaveShot(Image image, string name)
    {
        if (string.IsNullOrEmpty(_outDir)) return;
        System.IO.Directory.CreateDirectory(_outDir);
        var path = System.IO.Path.Combine(_outDir, name);
        var error = image.SavePng(path);
        if (error != Error.Ok) Check("save shot " + name, false, "err=" + error + " path=" + path);
        GD.Print($"BLINKPOSE59 SHOT {name} err={error} size={image.GetWidth()}x{image.GetHeight()} path={path}");
    }

    private sealed class PixelFit
    {
        public string Tag = string.Empty;
        public bool ScanOk;
        public int MinX, MinY, MaxX, MaxY;
        public double MeasuredCenterX, MeasuredCenterY, MeasuredWidth, MeasuredHeight;
        public double PredMinX, PredMinY, PredMaxX, PredMaxY, PredCenterX, PredCenterY, PredWidth, PredHeight;
        public double AltCenterX, AltCenterY;
        public double AltWidth, AltHeight;
        public double ExpectedCenterError => Math.Sqrt((MeasuredCenterX - PredCenterX) * (MeasuredCenterX - PredCenterX) + (MeasuredCenterY - PredCenterY) * (MeasuredCenterY - PredCenterY));
        public double AltCenterError => Math.Sqrt((MeasuredCenterX - AltCenterX) * (MeasuredCenterX - AltCenterX) + (MeasuredCenterY - AltCenterY) * (MeasuredCenterY - AltCenterY));
        public double ExtentErrorX => Math.Abs(MeasuredWidth - PredWidth);
        public double ExtentErrorY => Math.Abs(MeasuredHeight - PredHeight);
        public double AltExtentErrorX => Math.Abs(MeasuredWidth - AltWidth);
        public double AltExtentErrorY => Math.Abs(MeasuredHeight - AltHeight);
        public string Describe =>
            $"measured bbox=[{MinX}..{MaxX},{MinY}..{MaxY}] size={F(MeasuredWidth)}x{F(MeasuredHeight)} centroid=({F(MeasuredCenterX)},{F(MeasuredCenterY)}) | " +
            $"fixed6 projected bbox=[{F(PredMinX)}..{F(PredMaxX)},{F(PredMinY)}..{F(PredMaxY)}] size={F(PredWidth)}x{F(PredHeight)} center=({F(PredCenterX)},{F(PredCenterY)}) err={F(ExpectedCenterError)}px extErr={F(ExtentErrorX)}x{F(ExtentErrorY)} | " +
            $"old current-start base projected bboxSize={F(AltWidth)}x{F(AltHeight)} center=({F(AltCenterX)},{F(AltCenterY)}) centerErr={F(AltCenterError)}px extErr={F(AltExtentErrorX)}x{F(AltExtentErrorY)}";
    }

    private async Task<PixelFit> CaptureAndMeasureAsync(string tag, PlantActor actor, ReanimPlayer layer, BlinkOracleAffine expectedOverlay, BlinkOracleAffine altOverlay)
    {
        var sprite = actor.Sprite!;
        var body = sprite.Body!;
        var head = sprite.Head;
        var composite = await GrabAsync();
        SaveShot(composite, tag + ".png");
        // r92: the blink overlay is now an inline attachment of the body (original
        // Reanimation::DrawRenderGroup order), so hiding Body hides the overlay with it.
        // For this overlay-only pixel measurement detach it from the host temporarily so it
        // draws standalone at the same overlay/position, then re-attach inline.
        var wasInline = layer.InlineAttached;
        if (wasInline && !body.DetachInline(layer))
            Check(tag + ": detach inline blink for overlay-only pixel measurement", false);
        var bodyWas = body.Visible;
        var headWas = head?.Visible ?? false;
        body.Visible = false;
        if (head is not null) head.Visible = false;
        sprite.SetShadowVisible(false);
        layer.Visible = false;
        var background = await GrabAsync();
        layer.Visible = true;
        var only = await GrabAsync();
        SaveShot(only, tag + "-overlay-only.png");
        layer.Visible = true;
        if (wasInline && !body.AttachInline(layer, "anim_face"))
            Check(tag + ": re-attach inline blink after overlay-only pixel measurement", false);
        body.Visible = bodyWas;
        if (head is not null) head.Visible = headWas;
        sprite.SetShadowVisible(true);

        var fit = new PixelFit { Tag = tag };
        if (only.GetWidth() != CaptureWidth || only.GetHeight() != CaptureHeight || background.GetWidth() != CaptureWidth || background.GetHeight() != CaptureHeight)
        {
            Check(tag + ": viewport capture is 800x600", false, $"only={only.GetWidth()}x{only.GetHeight()} bg={background.GetWidth()}x{background.GetHeight()}");
            return fit;
        }

        var def = layer.Definition!;
        var anim = layer.CurrentAnimation!;
        var trackName = anim.Name;
        var track = def.FindTrack(trackName)!;
        var localCursor = Mathf.Clamp(layer.Cursor, 0f, Math.Max(0f, anim.FrameCount - 0.0001f));
        var localIndex = Math.Min((int)Mathf.Floor(localCursor), Math.Max(0, anim.FrameCount - 1));
        var frame = track.Frames[anim.StartFrame + localIndex];
        var info = def.GetTexture(frame.Image);
        if (info is null)
        {
            Check(tag + ": blink cel texture available", false, $"image={frame.Image}");
            return fit;
        }
        var w = (double)info.CelWidth;
        var h = (double)info.CelHeight;
        var quad = BlinkPoseOracle.At(def, trackName, anim, layer.Cursor);
        var node = BlinkOracleAffine.FromGodot(layer.GetGlobalTransform());

        static (double MinX, double MinY, double MaxX, double MaxY, double Cx, double Cy) Project(BlinkOracleAffine overlay, BlinkOracleAffine node, BlinkOracleAffine quad, double w, double h)
        {
            double minX = double.MaxValue, minY = double.MaxValue, maxX = double.MinValue, maxY = double.MinValue;
            foreach (var (u, v) in new[] { (0.0, 0.0), (w, 0.0), (w, h), (0.0, h) })
            {
                var q = quad.Apply(u, v);
                var p = overlay.Apply(q.X, q.Y);
                var s = node.Apply(p.X, p.Y);
                minX = Math.Min(minX, s.X); minY = Math.Min(minY, s.Y); maxX = Math.Max(maxX, s.X); maxY = Math.Max(maxY, s.Y);
            }
            var cq = quad.Apply(w * 0.5, h * 0.5);
            var cp = overlay.Apply(cq.X, cq.Y);
            var cs = node.Apply(cp.X, cp.Y);
            return (minX, minY, maxX, maxY, cs.X, cs.Y);
        }

        var pred = Project(expectedOverlay, node, quad, w, h);
        var alt = Project(altOverlay, node, quad, w, h);
        fit.PredMinX = pred.MinX; fit.PredMinY = pred.MinY; fit.PredMaxX = pred.MaxX; fit.PredMaxY = pred.MaxY;
        fit.PredCenterX = pred.Cx; fit.PredCenterY = pred.Cy; fit.PredWidth = pred.MaxX - pred.MinX; fit.PredHeight = pred.MaxY - pred.MinY;
        fit.AltCenterX = alt.Cx; fit.AltCenterY = alt.Cy;
        fit.AltWidth = alt.MaxX - alt.MinX; fit.AltHeight = alt.MaxY - alt.MinY;

        var scanMinX = Math.Clamp((int)Math.Floor(pred.MinX) - 20, 0, CaptureWidth - 1);
        var scanMaxX = Math.Clamp((int)Math.Ceiling(pred.MaxX) + 20, 0, CaptureWidth - 1);
        var scanMinY = Math.Clamp((int)Math.Floor(pred.MinY) - 20, 0, CaptureHeight - 1);
        var scanMaxY = Math.Clamp((int)Math.Ceiling(pred.MaxY) + 20, 0, CaptureHeight - 1);
        double sw = 0, swx = 0, swy = 0;
        var minX = CaptureWidth; var minY = CaptureHeight; var maxX = -1; var maxY = -1;
        for (var y = scanMinY; y <= scanMaxY; y++)
        {
            for (var x = scanMinX; x <= scanMaxX; x++)
            {
                var a = only.GetPixel(x, y);
                var b = background.GetPixel(x, y);
                var d = Math.Abs(a.R - b.R) + Math.Abs(a.G - b.G) + Math.Abs(a.B - b.B);
                if (d <= 0.02) continue;
                minX = Math.Min(minX, x); maxX = Math.Max(maxX, x);
                minY = Math.Min(minY, y); maxY = Math.Max(maxY, y);
                sw += d; swx += d * x; swy += d * y;
            }
        }
        fit.ScanOk = maxX >= minX && maxY >= minY && sw > 0;
        if (!fit.ScanOk) return fit;
        fit.MinX = minX; fit.MaxX = maxX; fit.MinY = minY; fit.MaxY = maxY;
        fit.MeasuredWidth = maxX - minX + 1; fit.MeasuredHeight = maxY - minY + 1;
        fit.MeasuredCenterX = swx / sw + 0.5; fit.MeasuredCenterY = swy / sw + 0.5;
        return fit;
    }

    private void CheckPixelGeometry(string tag, PixelFit fit, double centerTolerance, double extentTolerance)
    {
        Check(tag + $": rendered eyelid-only pixels match independently projected {fit.PredWidth:0.##}x{fit.PredHeight:0.##} cel at fixed original base frame 6",
            fit.ScanOk && fit.ExpectedCenterError <= centerTolerance && fit.ExtentErrorX <= extentTolerance && fit.ExtentErrorY <= extentTolerance,
            fit.Describe);
    }

    // ------------------------------------------------------------------ entry

    public override async void _Ready()
    {
        foreach (var arg in OS.GetCmdlineUserArgs())
            if (arg.StartsWith("--out=", StringComparison.Ordinal)) _outDir = arg["--out=".Length..];
        _canCapture = !DisplayServer.GetName().Equals("headless", StringComparison.OrdinalIgnoreCase);
        try
        {
            Engine.TimeScale = 0.0;
            _data = GameDataLoader.LoadEmbedded();
            _assets = new LevelAssets();
            _catalog = ActorCatalog.LoadEmbedded();
            _background = new ColorRect { Name = "R59FlatBackdrop", Color = new Color(0.08f, 0.17f, 0.12f, 1f), Size = new Vector2(800, 600), ZIndex = -1000 };
            AddChild(_background);
            Check("game data + startup_slice assets + actor catalog loaded", _catalog.Plants.Count == 49, $"plants={_catalog.Plants.Count}");
            RunDataAndAssetOracle();
            await RunSunShroomAsync();
            RunScaredyTwoEyes();
            RunPotatoMine();
            RunPeashooterHead();
        }
        catch (Exception exception)
        {
            _failures++;
            GD.PrintErr("BLINKPOSE59 EXCEPTION " + exception);
        }
        GD.Print($"BLINKPOSE59 SUMMARY checks={_checks} pass={_checks - _failures} fail={_failures} skipped={_skipped} capture={_canCapture}");
        GetTree().Quit(_failures == 0 && _checks > 0 ? 0 : 1);
    }

    // ------------------------------------------------------------------ data + raw asset oracle

    private void RunDataAndAssetOracle()
    {
        var p10 = _catalog.Get("P_10").Blink!;
        var others = _catalog.Plants.Where(p => p.Blink is not null && p.Id != "P_10").ToList();
        Check("data r59: only P_10 Sun-shroom declares blink.basePoseFrame=6 (original aBodyReanim->mFrameBasePose=6, GOTY Plant.cpp:372-376 / EN 0x45db60)",
            p10.BasePoseFrame == 6 && others.Count > 0 && others.All(p => p.Blink!.BasePoseFrame == -1),
            $"P_10={p10.BasePoseFrame} othersFixed=[{string.Join(",", others.Where(p => p.Blink!.BasePoseFrame != -1).Select(p => p.Id))}] others={others.Count}");
        Check("data r59: P_10 blink still plain single clip clipRoll=0 (fixed base pose adds no RNG draw)",
            p10.ClipRoll == 0 && p10.Clips.Count == 1 && p10.Clips[0].Animation == "anim_blink" && p10.AttachTo == "body" && p10.AttachTrack == "anim_face",
            $"attach={p10.AttachTo}/{p10.AttachTrack} clipRoll={p10.ClipRoll} clips={p10.Clips.Count}");

        var def = _assets.Reanim("SunShroom");
        Check("asset original SunShroom.json loads for the independent oracle", def is not null);
        if (def is null) return;
        var idle = def.FindAnimation("anim_idle")!;
        var grow = def.FindAnimation("anim_grow")!;
        var big = def.FindAnimation("anim_bigidle")!;
        var bigSleep = def.FindAnimation("anim_bigsleep")!;
        var blink = def.FindAnimation("anim_blink")!;
        Check("asset spans: anim_idle[5..16] starts 5, anim_bigidle[39..50] starts 39, both differ from original fixed mFrameBasePose=6",
            idle.StartFrame == 5 && idle.EndFrame == 16 && big.StartFrame == 39 && big.EndFrame == 50 && grow.StartFrame == 27 && bigSleep.StartFrame == 51,
            $"idle={idle} grow={grow} big={big} bigsleep={bigSleep}");
        var face6 = def.FindTrack("anim_face")!.Frames[6];
        Check("asset anim_face@6 raw pose is the small-form anchor (x=31,y=47.8,sx=0.366,sy=0.354) while @39 is the grown pose",
            MathF.Abs(face6.X - 31f) < 0.001f && MathF.Abs(face6.Y - 47.8f) < 0.001f && MathF.Abs(face6.Sx - 0.366f) < 0.0001f && MathF.Abs(face6.Sy - 0.354f) < 0.0001f &&
            def.FindTrack("anim_face")!.Frames[39].Sx > 0.5f,
            $"face@6=({face6.X},{face6.Y},{face6.Sx},{face6.Sy}) face@39 sx={def.FindTrack("anim_face")!.Frames[39].Sx}");
        Check("asset blink clip anim_blink[1..3] 3 frames, closed-eyes cel is global frame 2 (IMAGE_REANIM_SUNSHROOM_BLINK2)",
            blink.StartFrame == 1 && blink.EndFrame == 3 && blink.FrameCount == 3 && def.FindTrack("anim_blink")!.Frames[2].Image == "IMAGE_REANIM_SUNSHROOM_BLINK2",
            $"blink={blink} frame2={def.FindTrack("anim_blink")!.Frames[2].Image}");
        var b2 = def.GetTexture("IMAGE_REANIM_SUNSHROOM_BLINK2");
        Check("asset blink cel texture is 26x21 (independent pixel rectangle for projection)",
            b2 is not null && b2.CelWidth == 26 && b2.CelHeight == 21 && b2.Texture.GetWidth() == 26 && b2.Texture.GetHeight() == 21,
            b2 is null ? "missing" : $"cel={b2.CelWidth}x{b2.CelHeight} tex={b2.Texture.GetWidth()}x{b2.Texture.GetHeight()}");
    }

    // ------------------------------------------------------------------ P_10 real runtime + pixel

    private async Task RunSunShroomAsync()
    {
        var rig = NewRig("p10", 0x59A110u, "SUN_SHROOM");
        var runtime = rig.Runtime;
        var planted = runtime.TryPlant(Slot(runtime, "SUN_SHROOM"), 1, 0);
        var sun = FindPlant(rig, "P_10");
        Check("P_10: real LevelRuntime TryPlant creates a visual-bound PlantActor", planted && sun is not null && sun.State.VisualBound);
        if (sun is null) return;
        sun.SetProcess(false);
        sun.SyncVisualFrame();
        var state = sun.State.PlantBlink!;
        var blink = sun.State.Definition.Blink!;
        var sprite = sun.Sprite!;
        var body = sprite.Body!;
        var bodyDef = sprite.BodyDefinition!;
        Check("P_10 at spawn: original SMALL state, body anim_idle start 5 (not 6), no blink layer yet",
            sun.State.State == SunProducerComponent.StateSmall && body.CurrentAnimation?.Name == "anim_idle" && body.CurrentAnimation?.StartFrame == 5 && sun.BlinkLayer is null,
            $"state={sun.State.State} anim={body.CurrentAnimation?.Name} start={body.CurrentAnimation?.StartFrame} cursor={F(body.Cursor)} layer={(sun.BlinkLayer is null ? "null" : "present")}");
        if (_canCapture) SaveShot(await GrabAsync(), "p10-small-idle.png"); else Skip("p10-small-idle composite shot", "headless display");

        var smallIdleFps = BodyFps(sun);
        var savedAttack = sun.State.AttackCooldown;
        var savedStateTimer = sun.State.StateTimer;
        sun.State.AttackCooldown = 1_000_000;
        sun.State.StateTimer = 1_000_000;
        state.Countdown = 1;
        var rngBefore = runtime.Rng.Clone();
        var expectedPreRoll = 400 + rngBefore.NextBelow(400);
        runtime.Step();
        sun.SyncVisualFrame();
        var layer = sun.BlinkLayer;
        Check("P_10 SMALL DoBlink: shared RNG consumes only preRoll 400+Rand(400) (unchanged by r59), starts anim_blink[1..3] at 15fps",
            state.Active && state.StartedBlinks == 1 && state.ActiveAnimation == "anim_blink" && state.ActiveFrames == 3 && state.ActiveDurationTicks == 20 &&
            state.Countdown == expectedPreRoll && runtime.Rng.StateHash() == rngBefore.StateHash() && layer is not null && MathF.Abs(BodyFps(sun) - smallIdleFps) < 0.001f,
            $"active={state.Active} anim={state.ActiveAnimation} frames={state.ActiveFrames} duration={state.ActiveDurationTicks} countdown={state.Countdown}/{expectedPreRoll} rngEqual={runtime.Rng.StateHash() == rngBefore.StateHash()}");
        if (layer is null || body.CurrentAnimation is null) return;
        var expected0 = BlinkPoseOracle.ExpectedOverlay(sun, blink);
        var actual0 = BlinkOracleAffine.FromGodot(layer.OverlayTransform);
        var alt0 = BlinkPoseOracle.OverlayForBaseFrame(sun, blink, body.CurrentAnimation.StartFrame);
        var quad0 = BlinkPoseOracle.At(bodyDef, layer.CurrentAnimation!.Name, layer.CurrentAnimation, layer.Cursor);
        var pt0 = expected0 * quad0; var q = pt0.Apply(13, 10.5);
        var altPt = alt0 * quad0; var aq = altPt.Apply(13, 10.5);
        var sep0 = Math.Sqrt((q.X - aq.X) * (q.X - aq.X) + (q.Y - aq.Y) * (q.Y - aq.Y));
        Check("P_10 SMALL overlay == independent original oracle with fixed body mFrameBasePose=6 (host anim_idle start is 5)",
            actual0.MaxAbsDiff(expected0) < 1e-3 && actual0.MaxAbsDiff(alt0) > 1e-3,
            $"actual[{M(actual0)}] oracle6[{M(expected0)}] diff={F(actual0.MaxAbsDiff(expected0))} | stale-base5 origin=({F(alt0.Tx)},{F(alt0.Ty)}) centerShift={F(sep0)}px") ;
        Check("P_10 SMALL blink layer is the real child player of Sprite, manual 15fps, closed host eye prefix hidden, node offset follows host",
            layer.Name == "Blink" && layer.GetParent() == sprite && !layer.AutoAdvance && layer.CurrentAnimation?.Name == "anim_blink" &&
            layer.GetVisibleTrackNames().Contains("anim_blink") && layer.Position == body.Position,
            $"visible=[{string.Join(",", layer.GetVisibleTrackNames())}] layerPos={V(layer.Position)} bodyPos={V(body.Position)}");

        for (var k = 0; k < 7; k++) runtime.Step();
        sun.SyncVisualFrame();
        layer = sun.BlinkLayer;
        body = sprite.Body!;
        Check("P_10 SMALL anim_blink cursor reached 1.05 -> closed-eyes cel global frame 2 (BLINK2) still active",
            layer is not null && state.Active && state.ActiveElapsedTicks == 7 && MathF.Abs(layer.Cursor - 1.05f) < 0.001f && layer.CurrentGlobalFrame == 2,
            $"active={state.Active} elapsed={state.ActiveElapsedTicks} cursor={layer?.Cursor:F3} global={layer?.CurrentGlobalFrame}");
        var expectedSmall = BlinkPoseOracle.ExpectedOverlay(sun, blink);
        var actualSmall = BlinkOracleAffine.FromGodot(layer!.OverlayTransform);
        var altSmall = BlinkPoseOracle.OverlayForBaseFrame(sun, blink, body.CurrentAnimation!.StartFrame);
        Check("P_10 SMALL @closed cel: overlay still equals independent fixed-6 oracle while body anim_idle animates",
            actualSmall.MaxAbsDiff(expectedSmall) < 1e-3 && actualSmall.MaxAbsDiff(altSmall) > 1e-3,
            $"bodyCursor={F(body.Cursor)} actual[{M(actualSmall)}] oracle6[{M(expectedSmall)}] diff={F(actualSmall.MaxAbsDiff(expectedSmall))} staleDiff={F(actualSmall.MaxAbsDiff(altSmall))}");
        if (_canCapture)
        {
            var fitSmall = await CaptureAndMeasureAsync("p10-small-blink", sun, layer, expectedSmall, altSmall);
            CheckPixelGeometry("P_10 SMALL", fitSmall, 0.8, 2.0);
        }
        else Skip("P_10 SMALL pixel geometry", "headless display");

        var guard = 0;
        while (state.Active && guard++ < 40) runtime.Step();
        sun.SyncVisualFrame();
        Check("P_10 SMALL blink ends after 20 ticks, layer removed, body/anim state unchanged",
            !state.Active && state.CompletedBlinks == 1 && sun.BlinkLayer is null && sprite.Body!.CurrentAnimation?.Name == "anim_idle" && sun.State.State == SunProducerComponent.StateSmall,
            $"active={state.Active} completed={state.CompletedBlinks} layer={(sun.BlinkLayer is null ? "null" : "present")} anim={sprite.Body!.CurrentAnimation?.Name} state={sun.State.State}");

        sun.State.AttackCooldown = savedAttack;
        sun.State.StateTimer = savedStateTimer;
        var grown = 0;
        while (sun.State.State != SunProducerComponent.StateBig && grown++ < 13000) runtime.Step();
        sun.SyncVisualFrame();
        body = sprite.Body!;
        Check("P_10 grows naturally in real runtime SMALL -> GROWING -> BIG; body becomes anim_bigidle start 39",
            sun.State.State == SunProducerComponent.StateBig && body.CurrentAnimation?.Name == "anim_bigidle" && body.CurrentAnimation?.StartFrame == 39,
            $"state={sun.State.State} steps={grown} anim={body.CurrentAnimation?.Name} start={body.CurrentAnimation?.StartFrame} cursor={F(body.Cursor)} fps={F(BodyFps(sun))} layer={(sun.BlinkLayer is null ? "null" : "natural-active")}");
        // Natural runtime blinks may have started/completed while growing for 12000 ticks. Let a
        // naturally active clip finish so the BIG idle capture/comparison starts from a clean layer.
        guard = 0;
        while (state.Active && guard++ < 40) runtime.Step();
        sun.SyncVisualFrame();
        body = sprite.Body!;
        var startedBeforeBigBlink = state.StartedBlinks;
        var completedBeforeBigBlink = state.CompletedBlinks;
        GD.Print($"BLINKPOSE59 INFO P_10 natural growth ticks={grown} naturalBlinksStarted={startedBeforeBigBlink} completed={completedBeforeBigBlink} state={sun.State.State} body={body.CurrentAnimation?.Name} cursor={F(body.Cursor)}");
        var bigIdleFps = BodyFps(sun);
        if (_canCapture) SaveShot(await GrabAsync(), "p10-big-idle.png"); else Skip("p10-big-idle composite shot", "headless display");

        state.Countdown = 1;
        runtime.Step();
        sun.SyncVisualFrame();
        layer = sun.BlinkLayer;
        body = sprite.Body!;
        Check("P_10 BIG DoBlink starts a second anim_blink layer without disturbing anim_bigidle",
            state.Active && state.StartedBlinks == startedBeforeBigBlink + 1 && state.ActiveAnimation == "anim_blink" && state.ActiveFrames == 3 && layer is not null && layer.CurrentAnimation?.Name == "anim_blink" && body.CurrentAnimation?.Name == "anim_bigidle",
            $"active={state.Active} started={state.StartedBlinks} elapsed={state.ActiveElapsedTicks} layer={(layer is null ? "null" : layer.CurrentAnimation?.Name)} body={body.CurrentAnimation?.Name} fps={F(BodyFps(sun))}");
        if (layer is null) return;
        var expectedBig0 = BlinkPoseOracle.ExpectedOverlay(sun, blink);
        var actualBig0 = BlinkOracleAffine.FromGodot(layer.OverlayTransform);
        var altBig0 = BlinkPoseOracle.OverlayForBaseFrame(sun, blink, body.CurrentAnimation!.StartFrame);
        Check("P_10 BIG overlay == independent original oracle with fixed mFrameBasePose=6, NOT anim_bigidle start 39 (scale ~1.5x, not ~1.0x)",
            actualBig0.MaxAbsDiff(expectedBig0) < 1e-3 && actualBig0.MaxAbsDiff(altBig0) > 0.1 && actualBig0.LinearScaleApprox > 1.35 && altBig0.LinearScaleApprox < 1.05,
            $"actual[{M(actualBig0)}] oracle6[{M(expectedBig0)}] diff={F(actualBig0.MaxAbsDiff(expectedBig0))} | stale39[{M(altBig0)}] originShift={F(actualBig0.OriginDistance(altBig0))}px");

        for (var k = 0; k < 7; k++) runtime.Step();
        sun.SyncVisualFrame();
        layer = sun.BlinkLayer;
        body = sprite.Body!;
        Check("P_10 BIG anim_blink cursor reached 1.05 -> closed-eyes cel global frame 2 (BLINK2) still active over anim_bigidle",
            layer is not null && state.Active && state.ActiveElapsedTicks == 7 && MathF.Abs(layer.Cursor - 1.05f) < 0.001f && layer.CurrentGlobalFrame == 2 && body.CurrentAnimation?.Name == "anim_bigidle",
            $"active={state.Active} elapsed={state.ActiveElapsedTicks} cursor={layer?.Cursor:F3} global={layer?.CurrentGlobalFrame} body={body.CurrentAnimation?.Name}");
        var expectedBig = BlinkPoseOracle.ExpectedOverlay(sun, blink);
        var actualBig = BlinkOracleAffine.FromGodot(layer!.OverlayTransform);
        var altBig = BlinkPoseOracle.OverlayForBaseFrame(sun, blink, body.CurrentAnimation!.StartFrame);
        Check("P_10 BIG @closed cel: overlay still equals independent fixed-6 oracle while anim_bigidle animates",
            actualBig.MaxAbsDiff(expectedBig) < 1e-3 && actualBig.MaxAbsDiff(altBig) > 0.1,
            $"bodyCursor={F(body.Cursor)} actual[{M(actualBig)}] oracle6[{M(expectedBig)}] diff={F(actualBig.MaxAbsDiff(expectedBig))} staleDiff={F(actualBig.MaxAbsDiff(altBig))} staleOriginShift={F(actualBig.OriginDistance(altBig))}px");
        if (_canCapture)
        {
            var fitBig = await CaptureAndMeasureAsync("p10-big-blink", sun, layer, expectedBig, altBig);
            CheckPixelGeometry("P_10 BIG", fitBig, 0.8, 2.0);
            Check("P_10 BIG rendered eyelid pixels match the fixed-6 scale/position, not the stale current-animation-start base (old bug shrank the closed eyes ~1.0x and dropped them lower)",
                fitBig.ScanOk && fitBig.ExpectedCenterError < 0.8 && fitBig.ExtentErrorX < 1.0 && fitBig.ExtentErrorY < 1.0 &&
                fitBig.AltCenterError > 2.0 && fitBig.AltExtentErrorX > 3.0 && fitBig.AltExtentErrorY > 2.0 && fitBig.AltCenterError > fitBig.ExpectedCenterError * 4.0,
                $"fixedCenterErr={F(fitBig.ExpectedCenterError)}px fixedExtErr={F(fitBig.ExtentErrorX)}x{F(fitBig.ExtentErrorY)} staleCenterErr={F(fitBig.AltCenterError)}px staleExtErr={F(fitBig.AltExtentErrorX)}x{F(fitBig.AltExtentErrorY)}");
        }
        else Skip("P_10 BIG pixel geometry", "headless display");

        guard = 0;
        while (state.Active && guard++ < 40) runtime.Step();
        sun.SyncVisualFrame();
        Check("P_10 BIG blink ends after 20 ticks: layer removed, anim_bigidle and its rolled fps unchanged",
            !state.Active && state.CompletedBlinks == completedBeforeBigBlink + 1 && sun.BlinkLayer is null && sun.State.State == SunProducerComponent.StateBig && sprite.Body!.CurrentAnimation?.Name == "anim_bigidle" && MathF.Abs(BodyFps(sun) - bigIdleFps) < 0.001f && !sprite.Body.HiddenTracks.Any(),
            $"active={state.Active} completed={state.CompletedBlinks} layer={(sun.BlinkLayer is null ? "null" : "present")} body={sprite.Body!.CurrentAnimation?.Name} fps={F(BodyFps(sun))}/{F(bigIdleFps)}");
        rig.Layer.Visible = false;
    }

    // ------------------------------------------------------------------ regressions: Scaredy / Mine / Pea

    private void RunScaredyTwoEyes()
    {
        var rig = NewRig("scaredy", 0x59A114u, "SCAREDY_SHROOM");
        var runtime = rig.Runtime;
        var planted = runtime.TryPlant(Slot(runtime, "SCAREDY_SHROOM"), 1, 0);
        var actor = FindPlant(rig, "P_14");
        Check("P_14 Scaredy: real LevelRuntime TryPlant creates a visual-bound PlantActor", planted && actor is not null && actor.State.VisualBound);
        if (actor is null) return;
        actor.SetProcess(false);
        actor.State.AttackCooldown = 1_000_000;
        actor.State.StateTimer = 1_000_000;
        actor.SyncVisualFrame();
        var sprite = actor.Sprite!;
        var body = sprite.Body!;
        var state = actor.State.PlantBlink!;
        var blink = actor.State.Definition.Blink!;
        var eye1Before = body.IsTrackVisibleNow("anim_eye1");
        var eye2Before = body.IsTrackVisibleNow("anim_eye2");
        Check("P_14 idle before blink: both host eye tracks anim_eye1 and anim_eye2 are drawable, body anim_idle start 5",
            eye1Before && eye2Before && body.CurrentAnimation?.Name == "anim_idle" && body.CurrentAnimation?.StartFrame == 5,
            $"eye1={eye1Before} eye2={eye2Before} anim={body.CurrentAnimation?.Name} start={body.CurrentAnimation?.StartFrame} cursor={F(body.Cursor)}");
        state.Countdown = 1;
        runtime.Step();
        actor.SyncVisualFrame();
        var layer = actor.BlinkLayer;
        var expected = BlinkPoseOracle.ExpectedOverlay(actor, blink);
        var actual = layer is null ? BlinkOracleAffine.Identity : BlinkOracleAffine.FromGodot(layer.OverlayTransform);
        var wrongFixed6 = BlinkPoseOracle.OverlayForBaseFrame(actor, blink, BlinkPoseOracle.SunShroomFrameBasePose);
        var overlayTracks = new HashSet<string>(layer?.GetVisibleTrackNames() ?? new List<string>(), StringComparer.OrdinalIgnoreCase);
        Check("P_14 Scaredy blink: anim_blink active on body anim_face; BOTH host anim_eye1/anim_eye2 hidden while overlay draws its own squint tracks anim_eye1+anim_eye2",
            state.Active && layer is not null && layer.CurrentAnimation?.Name == "anim_blink" && overlayTracks.Contains("anim_eye1") && overlayTracks.Contains("anim_eye2") &&
            body.HiddenTracks.Contains("anim_eye1") && body.HiddenTracks.Contains("anim_eye2") && !body.IsTrackVisibleNow("anim_eye1") && !body.IsTrackVisibleNow("anim_eye2"),
            $"active={state.Active} hidden=[{string.Join(",", body.HiddenTracks)}] hostEyeVisible={body.IsTrackVisibleNow("anim_eye1")}/{body.IsTrackVisibleNow("anim_eye2")} layerVisible=[{string.Join(",", layer?.GetVisibleTrackNames() ?? new List<string>())}]");
        Check("P_14 Scaredy overlay stays on the original default mFrameBasePose=-1 -> host anim_idle start 5 (not Sun-shroom's fixed 6)",
            actual.MaxAbsDiff(expected) < 1e-3 && actual.MaxAbsDiff(wrongFixed6) > 1e-3 && BlinkPoseOracle.OriginalBaseFrame("SCAREDY_SHROOM", false, body.CurrentAnimation!) == 5,
            $"actual[{M(actual)}] oracleStart5[{M(expected)}] diff={F(actual.MaxAbsDiff(expected))} wrongFixed6Diff={F(actual.MaxAbsDiff(wrongFixed6))}");
        var guard = 0;
        while (state.Active && guard++ < 40) runtime.Step();
        actor.SyncVisualFrame();
        var eye1After = body.IsTrackVisibleNow("anim_eye1");
        var eye2After = body.IsTrackVisibleNow("anim_eye2");
        Check("P_14 Scaredy EndBlink: layer removed, anim_eye1 and anim_eye2 restored drawable, completed=1",
            !state.Active && state.CompletedBlinks == 1 && actor.BlinkLayer is null && eye1After && eye2After && !body.HiddenTracks.Contains("anim_eye1") && !body.HiddenTracks.Contains("anim_eye2") && body.CurrentAnimation?.Name == "anim_idle",
            $"active={state.Active} completed={state.CompletedBlinks} layer={(actor.BlinkLayer is null ? "null" : "present")} eyes={eye1After}/{eye2After} hidden=[{string.Join(",", body.HiddenTracks)}] anim={body.CurrentAnimation?.Name}");
        rig.Layer.Visible = false;
    }

    private void RunPotatoMine()
    {
        var rig = NewRig("mine", 0x59A105u, "POTATO_MINE");
        var runtime = rig.Runtime;
        var planted = runtime.TryPlant(Slot(runtime, "POTATO_MINE"), 1, 0);
        var mine = FindPlant(rig, "P_05");
        Check("P_05 Potato Mine: real LevelRuntime TryPlant creates a visual-bound PlantActor", planted && mine is not null && mine.State.VisualBound);
        if (mine is null) return;
        mine.SetProcess(false);
        var state = mine.State.PlantBlink!;
        var blink = mine.State.Definition.Blink!;
        var guard = 0;
        while (mine.State.State != ProximityMineComponent.StateArmed && guard++ < 6000) runtime.Step();
        mine.SyncVisualFrame();
        var sprite = mine.Sprite!;
        var body = sprite.Body!;
        Check("P_05 reaches original ARMED state naturally; body is anim_armed start 20 with no blink layer while countdown runs",
            mine.State.State == ProximityMineComponent.StateArmed && body.CurrentAnimation?.Name == "anim_armed" && body.CurrentAnimation?.StartFrame == 20 && !state.Active && mine.BlinkLayer is null,
            $"state={mine.State.State} steps={guard} anim={body.CurrentAnimation?.Name} start={body.CurrentAnimation?.StartFrame} cursor={F(body.Cursor)} active={state.Active}");
        state.Countdown = 1;
        runtime.Step();
        mine.SyncVisualFrame();
        var layer = mine.BlinkLayer;
        var expected = BlinkPoseOracle.ExpectedOverlay(mine, blink);
        var actual = layer is null ? BlinkOracleAffine.Identity : BlinkOracleAffine.FromGodot(layer.OverlayTransform);
        var wrongFixed6 = BlinkPoseOracle.OverlayForBaseFrame(mine, blink, BlinkPoseOracle.SunShroomFrameBasePose);
        Check("P_05 ARMED blink: anim_blink[32..34] active, host anim_eye hidden, overlay == independent default -1 oracle at anim_armed start 20 (not fixed 6)",
            state.Active && layer is not null && layer.CurrentAnimation?.Name == "anim_blink" && layer.GetVisibleTrackNames().Contains("PotatoMine_blink") &&
            body.HiddenTracks.Contains("anim_eye") && !body.IsTrackVisibleNow("anim_eye") && actual.MaxAbsDiff(expected) < 1e-3 && actual.MaxAbsDiff(wrongFixed6) > 1e-3 &&
            BlinkPoseOracle.OriginalBaseFrame("POTATO_MINE", false, body.CurrentAnimation!) == 20,
            $"actual[{M(actual)}] oracleStart20[{M(expected)}] diff={F(actual.MaxAbsDiff(expected))} wrongFixed6Diff={F(actual.MaxAbsDiff(wrongFixed6))} visible=[{string.Join(",", layer?.GetVisibleTrackNames() ?? new List<string>())}]");
        guard = 0;
        while (state.Active && guard++ < 40) { runtime.Step(); mine.SyncVisualFrame(); }
        Check("P_05 EndBlink: layer removed, anim_eye restored, body stays anim_armed at its rolled armed fps",
            !state.Active && state.CompletedBlinks == 1 && mine.BlinkLayer is null && body.CurrentAnimation?.Name == "anim_armed" && body.IsTrackVisibleNow("anim_eye") && !body.HiddenTracks.Contains("anim_eye") && MathF.Abs(BodyFps(mine) - mine.State.MineArmedRateFps) < 0.001f,
            $"active={state.Active} completed={state.CompletedBlinks} layer={(mine.BlinkLayer is null ? "null" : "present")} anim={body.CurrentAnimation?.Name} fps={F(BodyFps(mine))}/{F(mine.State.MineArmedRateFps)} eyeVisible={body.IsTrackVisibleNow("anim_eye")}");
        rig.Layer.Visible = false;
    }

    private void RunPeashooterHead()
    {
        var rig = NewRig("pea", 0x59A101u, "PEASHOOTER");
        var runtime = rig.Runtime;
        var planted = runtime.TryPlant(Slot(runtime, "PEASHOOTER"), 1, 0);
        var pea = FindPlant(rig, "P_01");
        Check("P_01 Peashooter: real LevelRuntime TryPlant creates a visual-bound PlantActor", planted && pea is not null && pea.State.VisualBound);
        if (pea is null) return;
        pea.SetProcess(false);
        pea.State.AttackCooldown = 1_000_000;
        pea.State.StateTimer = 1_000_000;
        pea.SyncVisualFrame();
        var sprite = pea.Sprite!;
        var head = sprite.Head;
        var state = pea.State.PlantBlink!;
        var blink = pea.State.Definition.Blink!;
        Check("P_01 has the real attached Head ReanimPlayer playing anim_head_idle start 29",
            head is not null && head.CurrentAnimation?.Name == "anim_head_idle" && head.CurrentAnimation?.StartFrame == 29,
            $"head={(head is null ? "null" : head.CurrentAnimation?.Name)} start={head?.CurrentAnimation?.StartFrame} cursor={F(head?.Cursor ?? -1f)}");
        if (head is null) return;
        state.Countdown = 1;
        runtime.Step();
        pea.SyncVisualFrame();
        var layer = pea.BlinkLayer;
        var expected = BlinkPoseOracle.ExpectedOverlay(pea, blink);
        var actual = layer is null ? BlinkOracleAffine.Identity : BlinkOracleAffine.FromGodot(layer.OverlayTransform);
        Check("P_01 head-attached blink: overlay == Head.OverlayTransform * independent head anim_face delta at head current animation start 29",
            state.Active && layer is not null && layer.CurrentAnimation?.Name == "anim_blink" && layer.GetVisibleTrackNames().Contains("anim_blink") && actual.MaxAbsDiff(expected) < 1e-3 && layer.Position == head.Position,
            $"actual[{M(actual)}] oracleHead[{M(expected)}] diff={F(actual.MaxAbsDiff(expected))} headOverlay[{M(BlinkOracleAffine.FromGodot(head.OverlayTransform))}] layerPos={V(layer?.Position ?? new Vector2(-999,-999))} headPos={V(head.Position)}");
        var beforeHeadMove = actual;
        head.SeekFramePosition(5f);
        sprite._Process(0.0);
        pea.SyncVisualFrame();
        layer = pea.BlinkLayer;
        var expectedMoved = BlinkPoseOracle.ExpectedOverlay(pea, blink);
        var actualMoved = layer is null ? BlinkOracleAffine.Identity : BlinkOracleAffine.FromGodot(layer.OverlayTransform);
        Check("P_01 animated head layer: head cursor 5 changes Head.OverlayTransform and blink overlay follows the independent composed oracle",
            MathF.Abs(head.Cursor - 5f) < 0.001f && actualMoved.MaxAbsDiff(expectedMoved) < 1e-3 && actualMoved.MaxAbsDiff(beforeHeadMove) > 1e-3 && expectedMoved.MaxAbsDiff(BlinkOracleAffine.Identity) > 1e-3,
            $"headCursor={F(head.Cursor)} actual[{M(actualMoved)}] expected[{M(expectedMoved)}] diff={F(actualMoved.MaxAbsDiff(expectedMoved))} movedFromRest={F(actualMoved.MaxAbsDiff(beforeHeadMove))}");
        head.SeekFramePosition(0f);
        sprite._Process(0.0);
        pea.SyncVisualFrame();
        var guard = 0;
        while (state.Active && guard++ < 40) runtime.Step();
        pea.SyncVisualFrame();
        Check("P_01 blink ends: layer removed, completed=1, Head/body idle animations intact",
            !state.Active && state.CompletedBlinks == 1 && pea.BlinkLayer is null && head.CurrentAnimation?.Name == "anim_head_idle" && sprite.Body?.CurrentAnimation?.Name == "anim_idle",
            $"active={state.Active} completed={state.CompletedBlinks} layer={(pea.BlinkLayer is null ? "null" : "present")} head={head.CurrentAnimation?.Name} body={sprite.Body?.CurrentAnimation?.Name}");
        rig.Layer.Visible = false;
    }
}
