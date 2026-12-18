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
using PVZGodotZP.Presentation.Combat;
using PVZGodotZP.Presentation.Reanim;

namespace PVZGodotZP.Dev;

/// <summary>
/// r60 F11 / shadow-position acceptance probe (new pixel oracle, real runtime).
/// Source laws verified:
///  * PvzpDrawImageCelCenterScaledF / PvzpDrawImageCenterScaledF: 86x36 plant shadow cel centre
///    stays at parameter+(43,18) for every scale; drawn top-left=parameter+(43,18)*(1-scale).
///  * Plant::DrawShadow parameter = (mX+offsetX, rowY+PlantDrawHeightOffset+offsetY) with original
///    mY=rowY. Puff +5, Scaredy -14, Grave Buster -40 are data (plantDrawHeightOffsetY), applied
///    to the drawn body and shadow only; State.Y / collision / shot origins stay raw mY.
///  * Zombie::DrawShadow parameters: generic (23,92), newspaper (29,96), door (23,92),
///    football (41,92), pole vaulter (30,92), dancers (19,92) with aScale .8; ground layer keeps
///    the centre fixed for the scaled dancers.
/// Independent oracle: source formula values + actual texture alpha centroid + captured window
/// pixels (shadow-on minus shadow-off diff, normalised by the off-pixel luminance = alpha for
/// the original pure-black shadow RGBA images). No production shadow helper is used for expected
/// values here.
/// Run windowed: Godot ... --path . --resolution 800x600 --fixed-fps 60 --mute
///   res://src/Dev/GeometryR60Probe.tscn -- --out=D:\...\work\r60-geometry\shots
/// </summary>
public partial class GeometryR60Probe : Node2D
{
    private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;
    private static readonly FieldInfo ActorsField = typeof(ActorSceneBridge).GetField("_actors", Flags)!;
    private static readonly FieldInfo SunsField = typeof(LevelRuntime).GetField("_suns", Flags)!;
    private static readonly Color StageBg = new(0.62f, 0.78f, 0.46f);
    private readonly List<string> _metrics = new();
    private readonly List<double> _sunCentres = new();
    private string _outDir = "work/r60-geometry/shots";
    private int _checks;
    private int _fails;
    private ReanimAssetLibrary _library = null!;
    private LevelAssets _assets = null!;
    private ActorCatalog _catalog = null!;
    private long _nextHandle = 98000;
    private DateTime _started;

    private readonly record struct TexStats(int Width, int Height, double CX, double CY, int MinX, int MinY, int MaxX, int MaxY, double AlphaSum);
    private readonly record struct DiffStat(double Weight, double CX, double CY, int MinX, int MinY, int MaxX, int MaxY, bool Any);

    private static bool Near(float a, float b, float eps = 0.001f) => MathF.Abs(a - b) <= eps;
    private static bool Near(Vector2 a, Vector2 b, float eps = 0.001f) => Near(a.X, b.X, eps) && Near(a.Y, b.Y, eps);
    private static string V(Vector2 v) => $"({v.X:0.###},{v.Y:0.###})";
    private static string AbsolutePath(string path) => Path.IsPathRooted(path)
        ? Path.GetFullPath(path)
        : Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), path));

    private void Check(string name, bool ok, string detail = "")
    {
        _checks++;
        if (!ok) _fails++;
        var line = $"GEOMETRYR60 {(ok ? "PASS" : "FAIL")} {name}" + (detail.Length > 0 ? " | " + detail : "");
        GD.Print(line);
        if (!ok) GD.PrintErr(line);
        _metrics.Add(line);
    }

    private void Metric(string text)
    {
        GD.Print("GEOMETRYR60 METRIC " + text);
        _metrics.Add("METRIC " + text);
    }

    private async Task NextFrames(int count = 1)
    {
        for (var i = 0; i < count; i++)
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    private static T? Field<T>(object target, string name) where T : class =>
        target.GetType().GetField(name, Flags)?.GetValue(target) as T;

    private static void SetField(object target, string name, object? value)
    {
        var field = target.GetType().GetField(name, Flags) ?? throw new InvalidOperationException($"field {name} missing");
        field.SetValue(target, value);
    }

    private static void ClearSuns(LevelRuntime runtime)
    {
        if (SunsField.GetValue(runtime) is IList suns) suns.Clear();
    }

    private List<Actor> LiveActors(ActorSceneBridge bridge) =>
        ActorsField.GetValue(bridge) is IDictionary dict
            ? dict.Values.OfType<Actor>().Where(a => GodotObject.IsInstanceValid(a)).ToList()
            : new List<Actor>();

    private PlantActor? FindPlant(ActorSceneBridge bridge, string actorId) =>
        LiveActors(bridge).OfType<PlantActor>().FirstOrDefault(a => a.State.IsAlive && a.State.Definition.Id == actorId);

    private Vector2 EffectiveTopLeft(ActorSprite sprite, ActorShadow shadow) =>
        sprite.Position + new Vector2(sprite.Scale.X * shadow.Position.X, sprite.Scale.Y * shadow.Position.Y);

    private Vector2 EffectiveScale(ActorSprite sprite, ActorShadow shadow) =>
        new(sprite.Scale.X * shadow.ShadowScale.X, sprite.Scale.Y * shadow.ShadowScale.Y);

    // ---- Independent source tables (GOTY Plant.cpp:3810-3935 / 3538-3671) ----
    private static Vector2 SourceRawDrawShadow(string legacyId) => legacyId switch
    {
        "CHOMPER" => new Vector2(-21f, 57f),
        "SUN_SHROOM" => new Vector2(-3f, 42f),
        "PUFF_SHROOM" => new Vector2(-3f, 42f),
        "FUME_SHROOM" => new Vector2(-3f, 47f),
        "SCAREDY_SHROOM" => new Vector2(-9f, 55f),
        _ => new Vector2(-3f, 51f),
    };

    private static Vector2 SourceShadowParam(ActorDefinition def) =>
        SourceRawDrawShadow(def.LegacyId) + new Vector2(0f, def.PlantDrawHeightOffset);

    private static float SourceBaseShadowScale(string legacyId) => legacyId switch
    {
        "PUFF_SHROOM" => 0.5f,
        "FUME_SHROOM" => 1.3f,
        _ => 1f,
    };

    // PvzpDrawImageCelCenterScaledF with 86x36 cel: drawn top-left for a source parameter.
    private static Vector2 OracleTopLeft(Vector2 param, float scale) =>
        new(param.X + 43f * (1f - scale), param.Y + 18f * (1f - scale));

    public override void _Ready()
    {
        foreach (var raw in OS.GetCmdlineUserArgs())
            if (raw.StartsWith("--out=", StringComparison.Ordinal))
                _outDir = raw["--out=".Length..];
        Directory.CreateDirectory(AbsolutePath(_outDir));
        Directory.CreateDirectory(AbsolutePath(Path.Combine(_outDir, "profiles")));
        _started = DateTime.UtcNow;
        GD.Print($"GEOMETRYR60 READY out={AbsolutePath(_outDir)} display={DisplayServer.GetName()} size={DisplayServer.WindowGetSize()}");
        _ = RunAsync();
    }

    private bool CanCapture => !string.Equals(DisplayServer.GetName(), "headless", StringComparison.OrdinalIgnoreCase);

    private async Task RunAsync()
    {
        try
        {
            Engine.TimeScale = 0.0;
            GetTree().Paused = false;
            _assets = new LevelAssets();
            _library = _assets.ReanimLibrary ?? throw new InvalidOperationException("ReanimLibrary missing");
            _catalog = ActorCatalog.LoadEmbedded();
            VerifyDataContract();
            VerifyNodeGeometry();
            if (CanCapture)
            {
                await ControlledShadowPixelOracleAsync();
                await SunGrowthPixelOracleAsync();
                await GroundShadowZombiePixelOracleAsync();
                await RunReal11Async();
                await RunReal110Async();
                await RunReal27Async();
            }
            else
            {
                Check("windowed run captures pixels (headless run documents data/node geometry only)", true);
            }
        }
        catch (Exception ex)
        {
            _fails++;
            GD.PrintErr("GEOMETRYR60 EXCEPTION " + ex);
        }
        GD.Print($"GEOMETRYR60 SUMMARY checks={_checks} pass={_checks - _fails} fail={_fails} elapsed={(DateTime.UtcNow - _started).TotalSeconds:0.0}s");
        try { File.WriteAllText(Path.Combine(AbsolutePath(_outDir), "metrics.txt"), string.Join("\n", _metrics) + "\n"); } catch { }
        GetTree().Quit(_fails == 0 && _checks > 0 ? 0 : 1);
    }

    // ===================================================================== data contract
    private void VerifyDataContract()
    {
        var puff = _catalog.Get("P_09");
        var fume = _catalog.Get("P_11");
        var sun = _catalog.Get("P_10");
        var scaredy = _catalog.Get("P_14");
        var grave = _catalog.Get("P_12");
        var pea = _catalog.Get("P_01");
        var chomper = _catalog.Get("P_07");
        var mine = _catalog.Get("P_05");
        Check("r60 data: Puff PlantDrawHeightOffsetY=5, shadow parameter (-3,47), base scale .5, z 0",
            puff.PlantDrawHeightOffsetY == 5f && puff.PlantDrawHeightOffset == 5f && puff.Shadow is { OffsetX: -3f, OffsetY: 47f, ScaleX: 0.5f, ScaleY: 0.5f, ZIndex: 0, Layer: "actor" },
            $"height={puff.PlantDrawHeightOffsetY} shadow=({puff.Shadow?.OffsetX},{puff.Shadow?.OffsetY},{puff.Shadow?.ScaleX}) z={puff.Shadow?.ZIndex}");
        Check("r60 data: Fume PlantDrawHeightOffsetY=0, shadow parameter (-3,47), base scale 1.3",
            fume.PlantDrawHeightOffsetY == 0f && fume.Shadow is { OffsetX: -3f, OffsetY: 47f, ScaleX: 1.3f, ScaleY: 1.3f, ZIndex: 0 },
            $"height={fume.PlantDrawHeightOffsetY} shadow=({fume.Shadow?.OffsetX},{fume.Shadow?.OffsetY},{fume.Shadow?.ScaleX})");
        Check("r60 data: Sun-shroom height 0, shadow parameter (-3,42), base 1 with 3 source stage scales (.5 / .5+.5t / 1)",
            sun.PlantDrawHeightOffsetY == 0f && sun.Shadow is { OffsetX: -3f, OffsetY: 42f, ScaleX: 1f, ScaleY: 1f, StageScales.Count: 3 } &&
            sun.Shadow.StageScales[0].Scale == 0.5f && sun.Shadow.StageScales[1].AnimateWithBody && sun.Shadow.StageScales[1].ScaleStart == 0.5f &&
            sun.Shadow.StageScales[1].ScaleEnd == 1f && sun.Shadow.StageScales[2].Scale == 1f,
            $"height={sun.PlantDrawHeightOffsetY} shadow=({sun.Shadow?.OffsetX},{sun.Shadow?.OffsetY}) stages={sun.Shadow?.StageScales.Count}");
        Check("r60 data: Scaredy height -14, shadow parameter (-9,41) = raw (-9,55)+height; base scale 1",
            scaredy.PlantDrawHeightOffsetY == -14f && scaredy.Shadow is { OffsetX: -9f, OffsetY: 41f, ScaleX: 1f, ScaleY: 1f, ZIndex: 0 },
            $"height={scaredy.PlantDrawHeightOffsetY} shadow=({scaredy.Shadow?.OffsetX},{scaredy.Shadow?.OffsetY})");
        Check("r60 data: Grave Buster height -40 and shadow null (DrawShadow returns early for seed 0xB); no height on State",
            grave.PlantDrawHeightOffsetY == -40f && grave.Shadow is null && grave.Reanim is { OffsetX: 0f, OffsetY: 0f });
        Check("r60 data: generic plants Pea (-3,51) / Chomper (-21,57) / PotatoMine (-3,51) with z 0 and height 0",
            pea.PlantDrawHeightOffset == 0f && pea.Shadow is { OffsetX: -3f, OffsetY: 51f, ZIndex: 0 } &&
            chomper.PlantDrawHeightOffset == 0f && chomper.Shadow is { OffsetX: -21f, OffsetY: 57f, ZIndex: 0 } &&
            mine.PlantDrawHeightOffset == 0f && mine.Shadow is { OffsetX: -3f, OffsetY: 51f, ZIndex: 0 });

        var plants = _catalog.Plants.Where(p => p.Shadow is not null).ToList();
        var zombies = _catalog.Zombies.Where(z => z.Shadow is not null).ToList();
        Check("r60 data: 15 plant shadows (actor layer z 0) and 10 zombie shadows (ground layer), no ZIndex changes",
            plants.Count == 15 && zombies.Count == 10 &&
            plants.All(p => p.Shadow!.Layer == "actor" && p.Shadow.ZIndex == 0 && p.VisualRootOffset is null) &&
            zombies.All(z => z.Shadow!.Layer == "ground" && z.Shadow.ScaleX == z.Shadow.ScaleY && z.Shadow.ScaleX is 1f or 0.9f),
            $"plants={plants.Count} zombies={zombies.Count}");
        Check("r60 data: every implemented plant declares plantDrawHeightOffsetY (Puff 5, Scaredy -14, Grave -40, others 0)",
            _catalog.Plants.Where(p => p.Status == ActorImplementationStatus.Implemented).All(p => p.PlantDrawHeightOffsetY.HasValue) &&
            _catalog.Plants.Count(p => p.Status == ActorImplementationStatus.Implemented && p.PlantDrawHeightOffset != 0f) == 3);

        var z05 = _catalog.Get("Z_05"); var z06 = _catalog.Get("Z_06"); var z07 = _catalog.Get("Z_07"); var z08 = _catalog.Get("Z_08");
        var z09 = _catalog.Get("Z_09"); var z10 = _catalog.Get("Z_10");
        Check("r60 data: Z_05 visualRootOffset (9,-19), shadow unchanged (21,111) -> source world parameter mPos+(30,92)",
            z05.VisualRootOffset is { X: 9f, Y: -19f } && z05.Shadow is { OffsetX: 21f, OffsetY: 111f } &&
            z05.GroundShadowWorldX(520f) == 550f && z05.GroundShadowWorldY(40f) == 132f);
        Check("r60 data: Z_06 shadow (14,104) -> mPos+(29,96); Z_07 shadow (8,100) -> mPos+(23,92)",
            z06.Shadow is { OffsetX: 14f, OffsetY: 104f, Layer: "ground", ScaleX: 1f, ScaleY: 1f } &&
            z06.GroundShadowWorldX(520f) == 549f && z06.GroundShadowWorldY(40f) == 136f &&
            z07.Shadow is { OffsetX: 8f, OffsetY: 100f, Layer: "ground", ScaleX: 1f, ScaleY: 1f } &&
            z07.GroundShadowWorldX(520f) == 543f && z07.GroundShadowWorldY(40f) == 132f);
        Check("r60 data: Z_08 visualRootOffset (15,-24), shadow (26,116) -> mPos+(41,92)",
            z08.VisualRootOffset is { X: 15f, Y: -24f } && z08.Shadow is { OffsetX: 26f, OffsetY: 116f, Layer: "ground", ScaleX: 1f, ScaleY: 1f } &&
            z08.GroundShadowWorldX(520f) == 561f && z08.GroundShadowWorldY(40f) == 132f);
        Check("r94 product override: Z_09/Z_10 dancers keep shadow parameter (4,100), displayed scale .9 (original .8) -> world mPos+(19,92), centre fixed",
            z09.Shadow is { OffsetX: 4f, OffsetY: 100f, ScaleX: 0.9f, ScaleY: 0.9f } && z09.GroundShadowWorldX(520f) == 539f && z09.GroundShadowWorldY(40f) == 132f &&
            z10.Shadow is { OffsetX: 4f, OffsetY: 100f, ScaleX: 0.9f, ScaleY: 0.9f } && z10.GroundShadowWorldX(520f) == 539f && z10.GroundShadowWorldY(40f) == 132f);
    }

    // ===================================================================== node geometry (no pixels needed)
    private void VerifyNodeGeometry()
    {
        var layer = new Node2D { Name = "Geo60Hidden", Visible = false };
        AddChild(layer);
        foreach (var def in _catalog.Plants.Where(p => p.Shadow is not null))
        {
            var actor = Actor.Spawn(ActorId.Parse(def.Id), _catalog, _library, 320f, 80f, 1, aiEnabled: false, isPreview: false,
                host: new NullActorHost(0x60u) { IsNight = true }, handle: _nextHandle++, parent: layer);
            actor.SetProcess(false);
            actor.SetAnimationsFrozen(true);
            actor.SyncVisualFrame();
            var sprite = actor.Sprite!;
            var shadow = sprite.GetNodeOrNull<ActorShadow>("Shadow");
            var h = def.PlantDrawHeightOffset;
            var param = SourceShadowParam(def);
            var baseScale = SourceBaseShadowScale(def.LegacyId);
            var factor = def.LegacyId == "SUN_SHROOM" ? 0.5f : 1f;
            var expectedScale = baseScale * factor;
            var expectedTopLeft = OracleTopLeft(param, expectedScale);
            Check($"node {def.Id} {def.LegacyId}: Sprite.Position=({def.Reanim!.OffsetX},{def.Reanim.OffsetY + h}) incl. height {h}; actor-local shadow top-left={V(expectedTopLeft)} scale {expectedScale}",
                shadow is not null && Near(sprite.Position, new Vector2(def.Reanim.OffsetX, def.Reanim.OffsetY + h), 0.01f) &&
                Near(EffectiveTopLeft(sprite, shadow), expectedTopLeft, 0.01f) && Near(EffectiveScale(sprite, shadow), new Vector2(expectedScale, expectedScale), 0.01f),
                $"spritePos={V(sprite.Position)} shadowNodePos={V(shadow?.Position ?? Vector2.Zero)} effectiveTL={V(shadow is null ? Vector2.Zero : EffectiveTopLeft(sprite, shadow))} expected={V(expectedTopLeft)} nodeScale={V(shadow?.ShadowScale ?? Vector2.Zero)}");
            if (def.LegacyId == "SUN_SHROOM" && shadow is not null)
            {
                foreach (var t in new[] { 0f, 0.123f, 0.5f, 0.876f, 1f })
                {
                    var s = 0.5f + 0.5f * t;
                    sprite.ApplyShadowStage(1, t);
                    var tl = EffectiveTopLeft(sprite, shadow);
                    var expected = OracleTopLeft(param, s);
                    var centre = tl + new Vector2(43f * s, 18f * s);
                    Check($"Sun growing node t={t:0.###}: top-left {V(expected)} moves inward, centre stays {V(param + new Vector2(43f, 18f))}",
                        Near(tl, expected, 0.01f) && Near(centre, param + new Vector2(43f, 18f), 0.01f) &&
                        Near(EffectiveScale(sprite, shadow), new Vector2(s, s), 0.01f) && Near(sprite.ShadowStageFactor, s, 0.0002f),
                        $"actualTL={V(tl)} centre={V(centre)} scale={V(EffectiveScale(sprite, shadow))} factor={sprite.ShadowStageFactor}");
                }
                sprite.ApplyShadowStage(2, 0f);
                Check("Sun big node: scale 1 -> top-left returns to source param (-3,42), centre fixed (-3+43,42+18)=(40,60)",
                    Near(EffectiveTopLeft(sprite, shadow), param, 0.01f) && Near(EffectiveScale(sprite, shadow), Vector2.One, 0.01f));
                sprite.ApplyShadowStage(0, 0f);
            }
        }
        var gb = Actor.Spawn(ActorId.Parse("P_12"), _catalog, _library, 320f, 280f, 2, aiEnabled: false, isPreview: false,
            host: new NullActorHost(0x61u) { IsNight = true }, handle: _nextHandle++, parent: layer);
        gb.SetProcess(false); gb.SetAnimationsFrozen(true); gb.SyncVisualFrame();
        Check("node P_12 Grave Buster: drawn body Sprite.Position.Y=-40 while State.Y=280 (original mY=rowY), shadow absent",
            gb.State.Y == 280f && gb.Sprite is not null && Near(gb.Sprite.Position, new Vector2(0f, -40f), 0.01f) &&
            gb.Sprite.GetNodeOrNull<ActorShadow>("Shadow") is null, $"stateY={gb.State.Y} spritePos={gb.Sprite?.Position}");
        layer.QueueFree();
    }

    // ===================================================================== pixel helpers
    private async Task<Image> GrabAsync(string name = null)
    {
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        var image = GetViewport().GetTexture()?.GetImage() ?? throw new InvalidOperationException("viewport image null");
        if (image.GetFormat() != Image.Format.Rgba8) image.Convert(Image.Format.Rgba8);
        if (!string.IsNullOrEmpty(name))
        {
            var err = image.SavePng(Path.Combine(AbsolutePath(_outDir), name));
            Check($"window capture {name} 800x600", err == Error.Ok && image.GetWidth() == 800 && image.GetHeight() == 600,
                $"err={err} size={image.GetWidth()}x{image.GetHeight()}");
        }
        return image;
    }

    private static TexStats AnalyzeTexture(Texture2D texture)
    {
        var img = texture.GetImage();
        if (img.GetFormat() != Image.Format.Rgba8) img.Convert(Image.Format.Rgba8);
        var w = img.GetWidth(); var h = img.GetHeight();
        double sw = 0, sx = 0, sy = 0;
        var minX = w; var minY = h; var maxX = -1; var maxY = -1;
        for (var y = 0; y < h; y++)
        for (var x = 0; x < w; x++)
        {
            var a = (double)img.GetPixel(x, y).A;
            if (a <= 0.0001) continue;
            sw += a; sx += a * (x + 0.5); sy += a * (y + 0.5);
            if (x < minX) minX = x; if (x > maxX) maxX = x;
            if (y < minY) minY = y; if (y > maxY) maxY = y;
        }
        return new TexStats(w, h, sx / Math.Max(sw, 1e-9), sy / Math.Max(sw, 1e-9), minX, minY, maxX, maxY, sw);
    }

    /// <summary>
    /// Shadow-on minus shadow-off pixel difference in [x0..x1]x[y0..y1]. The original shadow cel is
    /// pure black with alpha; normalising the darker sum by the off pixel sum returns alpha, so
    /// the weighted centroid is the drawn alpha centroid independent of the backdrop.
    /// </summary>
    private static DiffStat DiffStats(Image off, Image on, int x0, int y0, int x1, int y1)
    {
        var w = off.GetWidth();
        var a = off.GetData(); var b = on.GetData();
        double sum = 0, sx = 0, sy = 0; var minX = int.MaxValue; var minY = int.MaxValue; var maxX = int.MinValue; var maxY = int.MinValue;
        for (var y = Math.Max(0, y0); y <= Math.Min(off.GetHeight() - 1, y1); y++)
        for (var x = Math.Max(0, x0); x <= Math.Min(w - 1, x1); x++)
        {
            var i = (y * w + x) * 4;
            var offSum = a[i] + a[i + 1] + a[i + 2];
            var onSum = b[i] + b[i + 1] + b[i + 2];
            var d = offSum - onSum;
            if (offSum < 24 || d <= 0) continue; // integer rounding: keep every visible darkening step
            var wt = d / (double)offSum;
            sum += wt; sx += wt * (x + 0.5); sy += wt * (y + 0.5);
            if (x < minX) minX = x; if (x > maxX) maxX = x;
            if (y < minY) minY = y; if (y > maxY) maxY = y;
        }
        return sum > 0
            ? new DiffStat(sum, sx / sum, sy / sum, minX, minY, maxX, maxY, true)
            : new DiffStat(0, double.NaN, double.NaN, 0, 0, 0, 0, false);
    }

    private double CheckShadowPixels(string tag, Image off, Image on, Texture2D texture, Vector2 expectedTopLeft, float scale, bool confineToRegion = true)
    {
        var ts = AnalyzeTexture(texture);
        var w = off.GetWidth(); var h = off.GetHeight();
        var margin = 8;
        var x0 = Math.Max(0, (int)MathF.Floor(expectedTopLeft.X) - margin);
        var y0 = Math.Max(0, (int)MathF.Floor(expectedTopLeft.Y) - margin);
        var x1 = Math.Min(w - 1, (int)MathF.Ceiling(expectedTopLeft.X + ts.Width * scale) + margin);
        var y1 = Math.Min(h - 1, (int)MathF.Ceiling(expectedTopLeft.Y + ts.Height * scale) + margin);
        var local = DiffStats(off, on, x0, y0, x1, y1);
        var whole = DiffStats(off, on, 0, 0, w - 1, h - 1);
        if (!local.Any)
        {
            Check($"{tag}: captured shadow pixels exist at expected top-left {V(expectedTopLeft)} scale {scale}", false,
                $"region=({x0},{y0})..({x1},{y1}) texture={ts.Width}x{ts.Height} alphaSum={ts.AlphaSum:F0}");
            return 0;
        }
        var expectedCx = expectedTopLeft.X + ts.CX * scale;
        var expectedCy = expectedTopLeft.Y + ts.CY * scale;
        var centroidErr = MathF.Sqrt(MathF.Pow((float)(local.CX - expectedCx), 2) + MathF.Pow((float)(local.CY - expectedCy), 2));
        var derivedTopLeft = new Vector2((float)local.CX - (float)ts.CX * scale, (float)local.CY - (float)ts.CY * scale);
        var derivedCentre = derivedTopLeft + new Vector2(43f * scale, 18f * scale);
        var expectedCentre = expectedTopLeft + new Vector2(43f * scale, 18f * scale);
        var centreErr = derivedCentre.DistanceTo(expectedCentre);
        var bw = local.MaxX - local.MinX + 1; var bh = local.MaxY - local.MinY + 1;
        var ew = (ts.MaxX - ts.MinX + 1) * scale; var eh = (ts.MaxY - ts.MinY + 1) * scale;
        var outside = whole.Weight - local.Weight;
        // Godot Color.A is 0..1: night cel alpha sum is ~253, so a .5 scale shadow weighs ~63.
        var ok = local.Weight > 20 && centroidErr <= 1.15f && centreErr <= 1.15f &&
                 MathF.Abs(bw - ew) <= 3.5f && MathF.Abs(bh - eh) <= 3.5f &&
                 (!confineToRegion || outside <= Math.Max(80.0, whole.Weight * 0.02));
        Check($"{tag}: window pixels centre stays at source parameter+(43,18); top-left={V(expectedTopLeft)} scale={scale}",
            ok,
            $"expectedCentre={V(expectedCentre)} measuredCentre={V(derivedCentre)} centreErr={centreErr:F3}px centroidErr={centroidErr:F3}px bounds={bw}x{bh} expectedBounds={ew:F1}x{eh:F1} alphaWeight={local.Weight:F0} outsideWeight={outside:F1}/{whole.Weight:F1}");
        Metric($"SHADOWPIX {tag} scale={scale} expectedTopLeft={V(expectedTopLeft)} expectedCentre={V(expectedCentre)} measuredCentre={V(derivedCentre)} centreErr={centreErr:F3} centroidErr={centroidErr:F3} bounds={bw}x{bh} expBounds={ew:F1}x{eh:F1} alphaWeight={local.Weight:F0} whole={whole.Weight:F0}");
        return local.Weight;
    }

    private Node2D NewStage(string name)
    {
        var stage = new Node2D { Name = name };
        stage.AddChild(new ColorRect { Color = StageBg, Position = Vector2.Zero, Size = new Vector2(800f, 600f), ZIndex = -100 });
        AddChild(stage);
        return stage;
    }

    private async Task FreeStage(Node2D stage)
    {
        if (GodotObject.IsInstanceValid(stage)) stage.QueueFree();
        await NextFrames(2);
    }

    private static void HideBodyForShadow(Actor actor)
    {
        var sprite = actor.Sprite!;
        if (sprite.Body is not null) sprite.Body.Visible = false;
        if (sprite.Head is not null) sprite.Head.Visible = false;
        if (sprite.Companion is not null) sprite.Companion.Visible = false;
    }

    private static void RestoreBody(Actor actor)
    {
        var sprite = actor.Sprite!;
        if (sprite.Body is not null) sprite.Body.Visible = true;
        if (sprite.Head is not null) sprite.Head.Visible = true;
        if (sprite.Companion is not null) sprite.Companion.Visible = true;
    }

    // ===================================================================== controlled pixel oracle: 7 representative plants
    private async Task ControlledShadowPixelOracleAsync()
    {
        // Night (plantshadow2) stage, same cel as the 2-7 regression. Bright flat backdrop.
        var stage = NewStage("Geo60ControlledA");
        try
        {
            var stage1 = new (string Id, float X, float Y, Vector2 Param, float Scale)[]
            {
                ("P_01", 150f, 170f, SourceRawDrawShadow("PEASHOOTER"), 1f),
                ("P_09", 390f, 170f, SourceRawDrawShadow("PUFF_SHROOM") + new Vector2(0f, 5f), 0.5f),
                ("P_11", 620f, 170f, SourceRawDrawShadow("FUME_SHROOM"), 1.3f),
                ("P_10", 170f, 430f, SourceRawDrawShadow("SUN_SHROOM"), 0.5f),
            };
            var actors = new Dictionary<string, Actor>();
            foreach (var c in stage1)
            {
                var actor = Actor.Spawn(ActorId.Parse(c.Id), _catalog, _library, c.X, c.Y, 1, aiEnabled: false, isPreview: false,
                    host: new NullActorHost(0x62u) { IsNight = true }, handle: _nextHandle++, parent: stage);
                actor.SetProcess(false); actor.SetAnimationsFrozen(true); actor.SyncVisualFrame();
                HideBodyForShadow(actor);
                var sh = actor.Sprite!.GetNode<ActorShadow>("Shadow");
                sh.Visible = false;
                actors[c.Id] = actor;
                Check($"controlled pixel case {c.Id} spawned real actor at actor root {V(new Vector2(actor.State.X, actor.State.Y))}; night cel={actor.Sprite.UsesNightShadow}",
                    actor.Sprite.UsesNightShadow && sh.Texture is not null);
            }
            await NextFrames(2);
            var off = await GrabAsync("r60_controlled_night_all_shadows_off.png");
            foreach (var kv in actors) kv.Value.Sprite!.GetNode<ActorShadow>("Shadow").Visible = true;
            await NextFrames(2);
            var on = await GrabAsync("r60_controlled_night_all_shadows_on.png");
            var total = 0.0;
            foreach (var c in stage1)
            {
                var actor = actors[c.Id];
                var sh = actor.Sprite!.GetNode<ActorShadow>("Shadow");
                var expectedTL = new Vector2(actor.State.X, actor.State.Y) + OracleTopLeft(c.Param, c.Scale);
                total += CheckShadowPixels($"controlled {c.Id} ({c.Param.X},{c.Param.Y}) scale {c.Scale}", off, on, sh.Texture!, expectedTL, c.Scale, confineToRegion: false);
            }
            var wholeA = DiffStats(off, on, 0, 0, off.GetWidth() - 1, off.GetHeight() - 1);
            Check("controlled night stage A: all shadow-on/off diff weight is accounted for by the 4 expected shadow regions (no stray shadow)",
                total > 100 && Math.Abs(total - wholeA.Weight) <= Math.Max(1.0, wholeA.Weight * 0.03), $"sumRegions={total:F1} whole={wholeA.Weight:F1}");
        }
        finally { await FreeStage(stage); }

        var stage2 = NewStage("Geo60ControlledB");
        try
        {
            var stage2Cases = new (string Id, float X, float Y, Vector2 Param, float Scale)[]
            {
                ("P_05", 180f, 170f, SourceRawDrawShadow("POTATO_MINE"), 1f),
                ("P_14", 430f, 170f, SourceRawDrawShadow("SCAREDY_SHROOM") + new Vector2(0f, -14f), 1f),
                ("P_07", 650f, 170f, SourceRawDrawShadow("CHOMPER"), 1f),
            };
            var actors = new Dictionary<string, Actor>();
            foreach (var c in stage2Cases)
            {
                var actor = Actor.Spawn(ActorId.Parse(c.Id), _catalog, _library, c.X, c.Y, 1, aiEnabled: false, isPreview: false,
                    host: new NullActorHost(0x63u) { IsNight = true }, handle: _nextHandle++, parent: stage2);
                actor.SetProcess(false); actor.SetAnimationsFrozen(true); actor.SyncVisualFrame();
                HideBodyForShadow(actor);
                actor.Sprite!.GetNode<ActorShadow>("Shadow").Visible = false;
                actors[c.Id] = actor;
            }
            await NextFrames(2);
            var off = await GrabAsync("r60_controlled_night_scaled_mine_etc_off.png");
            foreach (var kv in actors) kv.Value.Sprite!.GetNode<ActorShadow>("Shadow").Visible = true;
            await NextFrames(2);
            var on = await GrabAsync("r60_controlled_night_scaled_mine_etc_on.png");
            var total = 0.0;
            foreach (var c in stage2Cases)
            {
                var actor = actors[c.Id];
                var sh = actor.Sprite!.GetNode<ActorShadow>("Shadow");
                var expectedTL = new Vector2(actor.State.X, actor.State.Y) + OracleTopLeft(c.Param, c.Scale);
                total += CheckShadowPixels($"controlled {c.Id} ({c.Param.X},{c.Param.Y}) scale {c.Scale}", off, on, sh.Texture!, expectedTL, c.Scale, confineToRegion: false);
            }
            var wholeB = DiffStats(off, on, 0, 0, off.GetWidth() - 1, off.GetHeight() - 1);
            Check("controlled night stage B: all shadow-on/off diff weight is accounted for by the 3 expected shadow regions (no stray shadow)",
                total > 100 && Math.Abs(total - wholeB.Weight) <= Math.Max(1.0, wholeB.Weight * 0.03), $"sumRegions={total:F1} whole={wholeB.Weight:F1}");
        }
        finally { await FreeStage(stage2); }
    }

    // ===================================================================== controlled Sun growth pixel oracle
    private async Task SunGrowthPixelOracleAsync()
    {
        var stage = NewStage("Geo60SunGrowth");
        try
        {
            var actor = Actor.Spawn(ActorId.Parse("P_10"), _catalog, _library, 400f, 300f, 1, aiEnabled: false, isPreview: false,
                host: new NullActorHost(0x64u) { IsNight = true }, handle: _nextHandle++, parent: stage);
            actor.SetProcess(false); actor.SetAnimationsFrozen(true); actor.SyncVisualFrame();
            var sprite = actor.Sprite!; var shadow = sprite.GetNode<ActorShadow>("Shadow");
            HideBodyForShadow(actor);
            var param = SourceRawDrawShadow("SUN_SHROOM");
            var world = new Vector2(actor.State.X, actor.State.Y);
            var c = new Vector2(43f, 18f);
            _sunCentres.Clear();
            shadow.Visible = false; await NextFrames(2);
            var off = await GrabAsync("r60_controlled_sun_growth_off.png");
            var sweeps = new (int State, float T, float Scale)[]
            {
                (0, 0f, 0.5f), (1, 0f, 0.5f), (1, 0.25f, 0.625f), (1, 0.5f, 0.75f), (1, 0.75f, 0.875f), (1, 1f, 1f), (2, 0f, 1f),
            };
            foreach (var sw in sweeps)
            {
                sprite.ApplyShadowStage(sw.State, sw.T);
                shadow.Visible = true;
                await NextFrames(1);
                var on = await GrabAsync();
                var expectedTL = world + OracleTopLeft(param, sw.Scale);
                CheckShadowPixels($"controlled Sun state{sw.State} t={sw.T:0.###} factor={sw.Scale}", off, on, shadow.Texture!, expectedTL, sw.Scale);
                var ts = AnalyzeTexture(shadow.Texture!);
                // Recover drawn centre from pixels (already derived in CheckShadowPixels); track it for stability.
                var stat = DiffStats(off, on, (int)MathF.Floor(expectedTL.X) - 8, (int)MathF.Floor(expectedTL.Y) - 8,
                    (int)MathF.Ceiling(expectedTL.X + 86f * sw.Scale) + 8, (int)MathF.Ceiling(expectedTL.Y + 36f * sw.Scale) + 8);
                if (stat.Any)
                {
                    var measuredCenter = new Vector2((float)stat.CX - (float)ts.CX * sw.Scale + 43f * sw.Scale,
                        (float)stat.CY - (float)ts.CY * sw.Scale + 18f * sw.Scale);
                    _sunCentres.Add(measuredCenter.DistanceTo(world + param + c));
                    Metric($"SUNGROW centreExpected={V(world + param + c)} measuredCentre={V(measuredCenter)} scale={sw.Scale}");
                }
            }
            Check("Sun pixel oracle: measured shadow centre wobble across small .5 / growing .625-.875 / big 1.0 stays <= 1.15 px", _sunCentres.Count == sweeps.Length && _sunCentres.All(v => v <= 1.15), $"centreErrPx=[{string.Join(",", _sunCentres.Select(v => v.ToString("0.###")))}]");
            shadow.Visible = false;
        }
        finally { await FreeStage(stage); }
    }

    // ===================================================================== synthetic real LevelRuntime: ground shadow pixel oracle for Z_05..Z_10
    private static LevelDefinition Synthetic()
    {
        return new LevelDefinition
        {
            SchemaVersion = LevelDefinition.CurrentSchemaVersion,
            Index = 1,
            Id = "r60-geometry-synthetic",
            Area = 1,
            Sub = 1,
            Type = "adventure",
            Terrain = new LevelTerrainDefinition { Kind = "day", Rows = 1, PlayableRows = new List<int> { 0 } },
            StartingSun = 500,
            SeedBank = new LevelSeedBankDefinition { Mode = "locked", Capacity = 1, Seeds = new List<string> { "PEASHOOTER" } },
            AllowedZombies = new List<string> { "ZOMBIE", "CONEHEAD_ZOMBIE", "BUCKETHEAD_ZOMBIE" },
            Waves = new LevelWavesDefinition
            {
                Mode = "script", Count = 1, FirstCountdown = 100000,
                Script = new List<LevelScriptWaveDefinition>
                {
                    new() { Countdown = 100000, Flag = false, HugeWave = false, Zombies = new List<string> { "ZOMBIE" } },
                },
            },
        };
    }

    private async Task GroundShadowZombiePixelOracleAsync()
    {
        var data = GameDataLoader.LoadEmbedded();
        var def = Synthetic();
        var plan = LevelInterpreter.Interpret(def, data);
        var container = new Node2D { Name = "Geo60GroundContainer" };
        AddChild(container);
        container.AddChild(new ColorRect { Color = StageBg, Position = Vector2.Zero, Size = new Vector2(800f, 600f), ZIndex = -100 });
        var layer = new Node2D { Name = "Geo60GroundLayer", ZIndex = 10 };
        container.AddChild(layer);
        var bridge = new ActorSceneBridge(_assets);
        var audio = new LevelAudioBridge(this);
        var profile = new SeedChooserProfile { Level = 8, Unlocks = new[] { "PEASHOOTER" } };
        var rt = new LevelRuntime(data, def, plan, _assets, audio, bridge, layer, seed: 0x60A1u,
            playerName: "Geo60", deferStartupAudio: true, chooserProfile: profile,
            chooserPolicy: SeedChooserPolicyKind.UnlockCount);
        try
        {
            if (rt.Phase == LevelPhase.Chooser) rt.ConfirmChooser(new[] { "PEASHOOTER" });
            for (var guard = 0; guard < 500 && rt.Phase != LevelPhase.Battle; guard++) rt.Step();
            Check("synthetic real LevelRuntime reaches Battle (ground shadow pixel stage)", rt.Phase == LevelPhase.Battle, rt.Phase.ToString());
            if (rt.Phase != LevelPhase.Battle) return;
            // Z_05 replaces the duplicate Z_10 dancer so the r60 pole-vaulter vroot (9,-19) is pixel-covered too.
            var spawns = new (string Id, float X)[] { ("Z_09", 100f), ("Z_05", 235f), ("Z_06", 360f), ("Z_07", 500f), ("Z_08", 650f) };
            foreach (var s in spawns) rt.SpawnZombieAtForTest(s.Id, s.X, 0);
            await NextFrames(2);
            foreach (var z in layer.GetChildren().OfType<ZombieActor>()) z.SetAiEnabled(false);
            var gsl = container.GetChildren().OfType<GroundShadowLayer>().FirstOrDefault();
            if (gsl is null) { Check("GroundShadowLayer exists under the real bridge", false); return; }
            var items = gsl.Source?.Invoke() ?? Array.Empty<GroundShadowItem>();
            Check("ground shadows: real LevelRuntime + bridge produce a ground item for all 10 zombie shadow actors/subjects (5 live)",
                items.Count(i => i.Kind == GroundShadowKind.Zombie) == 5, $"zombieItems={items.Count(i => i.Kind == GroundShadowKind.Zombie)}");
            // Visual evidence with bodies visible (shadows draw under the actors):
            await NextFrames(2);
            await GrabAsync("r60_ground_zombies_bodies_and_shadows.png");
            // Isolate the ground shadows completely: hide zombie bodies in BOTH captures (their
            // feet otherwise occlude the measured alpha support); only gsl.Source is toggled.
            foreach (var z in layer.GetChildren().OfType<ZombieActor>()) if (z.Sprite is not null) z.Sprite.Visible = false;
            var savedSource = gsl.Source;
            gsl.Source = null;
            await NextFrames(2);
            var off = await GrabAsync("r60_ground_zombies_shadow_off.png");
            gsl.Source = savedSource;
            await NextFrames(2);
            var on = await GrabAsync("r60_ground_zombies_shadow_on.png");
            var tex = gsl.ActiveZombieShadow ?? throw new InvalidOperationException("no active zombie shadow texture");
            Check("ground stage is day plantshadow.png (86x36)", !gsl.StageIsNight && tex.GetWidth() == 86 && tex.GetHeight() == 36);
            var groundTotal = 0.0;
            foreach (var s in spawns)
            {
                var actor = layer.GetChildren().OfType<ZombieActor>().FirstOrDefault(z => z.State.Definition.Id == s.Id);
                if (actor?.Sprite is null) { Check($"ground pixel {s.Id} actor bound", false); continue; }
                var state = actor.State;
                var shadowDef = state.Definition.Shadow!;
                var worldParam = new Vector2(state.Definition.GroundShadowWorldX(state.X), state.Definition.GroundShadowWorldY(state.Y));
                var scale = shadowDef.ScaleX;
                var expectedTL = worldParam + new Vector2(43f * (1f - scale), 18f * (1f - scale));
                // Independent source expectation of the parameter itself:
                var expectedParam = s.Id switch
                {
                    "Z_06" => new Vector2(s.X + 29f, 40f + 96f),
                    "Z_07" => new Vector2(s.X + 23f, 40f + 92f),
                    "Z_08" => new Vector2(s.X + 41f, 40f + 92f),
                    "Z_09" or "Z_10" => new Vector2(s.X + 19f, 40f + 92f),
                    "Z_05" => new Vector2(s.X + 30f, 40f + 92f),
                    _ => new Vector2(s.X + 23f, 40f + 92f),
                };
                var expectedVroot = s.Id switch { "Z_05" => new Vector2(9f, -19f), "Z_08" => new Vector2(15f, -24f), _ => new Vector2(15f, -8f) };
                Check($"ground {s.Id} source parameter {V(expectedParam)} (scale {scale}) visualRootOffset={V(expectedVroot)}",
                    Near(state.Y, 40f, 0.001f) && Near(worldParam, expectedParam, 0.01f) &&
                    Near(new Vector2(state.Definition.VisualRootOffsetX, state.Definition.VisualRootOffsetY), expectedVroot, 0.001f),
                    $"worldParam={V(worldParam)} expected={V(expectedParam)} vroot=({state.Definition.VisualRootOffsetX},{state.Definition.VisualRootOffsetY})");
                groundTotal += CheckShadowPixels($"ground pixel {s.Id} scale {scale}", off, on, tex, expectedTL, scale, confineToRegion: false);
            }
            var wholeG = DiffStats(off, on, 0, 0, off.GetWidth() - 1, off.GetHeight() - 1);
            Check("ground shadow stage: all shadow-on/off diff weight is accounted for by the 5 expected zombie shadow regions",
                groundTotal > 100 && Math.Abs(groundTotal - wholeG.Weight) <= Math.Max(2.0, wholeG.Weight * 0.03), $"sumRegions={groundTotal:F1} whole={wholeG.Weight:F1}");
        }
        finally
        {
            rt.Bridge.Clear();
            container.QueueFree();
            await NextFrames(2);
        }
    }

    // ===================================================================== real LevelScene boot
    private string WriteProfile(string fileName, int level)
    {
        var data = GameDataLoader.LoadEmbedded();
        var unlocks = data.Plants.Select(p => p.Id).Append("SHOVEL").Distinct().ToList();
        var payload = new Dictionary<string, object?>
        {
            ["Name"] = "GeometryR60Probe", ["Language"] = "en", ["Level"] = level,
            ["Unlocks"] = unlocks, ["AdventureFinished"] = false, ["Purchases"] = 0,
        };
        var path = Path.Combine(AbsolutePath(Path.Combine(_outDir, "profiles")), fileName + ".json");
        File.WriteAllText(path, JsonSerializer.Serialize(payload, new JsonSerializerOptions { WriteIndented = true }));
        return path;
    }

    private async Task<(LevelScene Level, LevelRuntime Runtime)> BootLevelAsync(string levelId, int profileLevel, IReadOnlyList<string>? chooserPicks)
    {
        OS.SetEnvironment("PVZ_PROFILE_PATH", WriteProfile("geo-" + levelId.Replace('-', '_') + ".json", profileLevel));
        Engine.TimeScale = 0.0;
        GetTree().Paused = false;
        var packed = GD.Load<PackedScene>("res://src/Scenes/LevelScene.tscn") ?? throw new InvalidOperationException("LevelScene.tscn missing");
        var level = packed.Instantiate<LevelScene>();
        typeof(LevelScene).GetField("_levelId", Flags)!.SetValue(level, levelId);
        typeof(LevelScene).GetField("_seed", Flags)!.SetValue(level, 20261213u);
        AddChild(level);
        await NextFrames(2);
        var runtime = Field<LevelRuntime>(level, "_runtime") ?? throw new InvalidOperationException("LevelRuntime missing");
        var guard = 0;
        while (runtime.Phase != LevelPhase.Battle && guard++ < 40000)
        {
            if (runtime.Phase == LevelPhase.Chooser)
            {
                var pool = runtime.ChooserPoolSeedIds.ToList();
                var picks = chooserPicks is not null
                    ? chooserPicks.Where(id => pool.Contains(id, StringComparer.OrdinalIgnoreCase)).ToList()
                    : pool.Take(Math.Min(5, pool.Count)).ToList();
                runtime.ConfirmChooser(picks);
            }
            runtime.Step();
        }
        Check($"real LevelScene {levelId} reaches Battle (terrain={runtime.Layout.Terrain}, guard={guard}, phase={runtime.Phase})", runtime.Phase == LevelPhase.Battle);
        if (runtime.Phase == LevelPhase.Battle)
        {
            SetField(runtime, "_waveCountdown", 10_000_000);
            SetField(runtime, "_zombieHealthToNextWave", -1);
            SetField(runtime, "_hugeWaveCountdown", 0);
            SetField(runtime, "_battleSun", 5000);
            ClearSuns(runtime);
        }
        return (level, runtime);
    }

    private static int SlotOf(LevelRuntime runtime, string seedId)
    {
        for (var i = 0; i < runtime.BattleCards.Count; i++)
            if (string.Equals(runtime.BattleCards[i].SeedId, seedId, StringComparison.OrdinalIgnoreCase))
                return i;
        return -1;
    }

    private async Task CloseLevelAsync(LevelScene level)
    {
        if (GodotObject.IsInstanceValid(level)) level.QueueFree();
        await NextFrames(2);
    }

    private void CheckLiveRootGeometry(string tag, PlantActor? actor, int row, LevelRuntime runtime)
    {
        if (actor?.Sprite is null) { Check($"{tag}: live PlantActor + Sprite bound", false); return; }
        var def = actor.State.Definition;
        var sprite = actor.Sprite;
        var rowY = BoardGeometry.GridToPixelY(0, row, runtime.Layout.Terrain);
        var jitter = def.PlantInitializeJitter;
        var dy = actor.State.Y - rowY;
        var rowOk = jitter is null ? Near(dy, 0f, 0.001f)
            : dy >= jitter.YOffset - 0.001f && dy <= jitter.YOffset + jitter.YRandomRange - 1 + 0.001f;
        var expectedSprite = new Vector2(def.Reanim!.OffsetX, def.Reanim.OffsetY + def.PlantDrawHeightOffset);
        // Source shadow stage at this moment: Sun small .5, Puff .5, Fume 1.3 etc. are asserted by the caller's scale.
        Check($"{tag}: State.Y=rowY({rowY})+source jitter only (dy={dy:0.###}); Sprite.Position={V(sprite.Position)} equals reanim offset + PlantDrawHeightOffset {def.PlantDrawHeightOffset}",
            rowOk && Near(sprite.Position, expectedSprite, 0.01f),
            $"state=({actor.State.X},{actor.State.Y}) expectedSprite={V(expectedSprite)} jitter={(jitter is null ? "none" : $"y[{jitter.YOffset}..{jitter.YOffset + jitter.YRandomRange - 1}]")}");
    }

    /// <summary>
    /// Real live scene: freeze all actors (no runtime.Step), hide only the target body, capture
    /// shadow-off / shadow-on frames and require the pixel alpha centroid to match the source
    /// parameter with its cel centre fixed. Background is the actual rendered level.
    /// </summary>
    private async Task MeasureRealShadowAsync(ActorSceneBridge bridge, PlantActor actor, string tag, Vector2 param, float expectedScale, string savePrefix)
    {
        var all = LiveActors(bridge);
        foreach (var a in all) { a.SetProcess(false); a.SetAnimationsFrozen(true); }
        actor.SyncVisualFrame();
        var sprite = actor.Sprite!;
        var shadow = sprite.GetNodeOrNull<ActorShadow>("Shadow");
        if (shadow?.Texture is null) { Check($"{tag}: live ActorShadow + texture present", false); return; }
        // ShadowStageFactor is the stage multiplier on top of ShadowDefinition.ScaleX/Y
        // (Puff .5 / Fume 1.3 are base scales, not stage factors).
        var baseShadowScale = actor.State.Definition.Shadow!.ScaleX;
        var expectedFactor = expectedScale / baseShadowScale;
        Check($"{tag}: live Sprite.ShadowStageFactor {sprite.ShadowStageFactor:0.####} == source stage factor {expectedFactor:0.####} (effective scale {expectedScale} = base {baseShadowScale} x factor)",
            Near(sprite.ShadowStageFactor, expectedFactor, 0.0015f));
        var world = new Vector2(actor.State.X, actor.State.Y);
        var expectedTL = world + OracleTopLeft(param, expectedScale);
        HideBodyForShadow(actor);
        shadow.Visible = false;
        await NextFrames(2);
        var off = await GrabAsync(savePrefix + "_off.png");
        shadow.Visible = true;
        await NextFrames(2);
        var on = await GrabAsync(savePrefix + "_on.png");
        CheckShadowPixels(tag, off, on, shadow.Texture, expectedTL, expectedScale);
        RestoreBody(actor);
        shadow.Visible = true;
        foreach (var a in all) { a.SetProcess(true); a.SetAnimationsFrozen(false); }
        actor.SyncVisualFrame();
    }

    // ===================================================================== real 1-1 window regression
    private async Task RunReal11Async()
    {
        var (level, rt) = await BootLevelAsync("1-1", 1, null);
        try
        {
            Check("real 1-1 is Day terrain", rt.Layout.Terrain == TerrainKind.Day);
            if (rt.Phase != LevelPhase.Battle) return;
            var bridge = (ActorSceneBridge)rt.Bridge;
            var peaSlot = SlotOf(rt, "PEASHOOTER"); var sunSlot = SlotOf(rt, "SUNFLOWER");
            Check("1-1 battle bank contains PEASHOOTER & SUNFLOWER", peaSlot >= 0 && sunSlot >= 0,
                $"bank=[{string.Join(",", rt.BattleCards.Select(c => c.SeedId))}]");
            // 1-1's real tutorial board has only row 2 playable (playable=[2]).
            var peaPlanted = peaSlot >= 0 && rt.TryPlant(peaSlot, 1, 2);
            var sunflowerPlanted = sunSlot >= 0 && rt.TryPlant(sunSlot, 3, 2);
            for (var warm = 0; warm < 100; warm++) { rt.Step(); ClearSuns(rt); } // let the planting dirt particles finish
            await NextFrames(2);
            Check("1-1 real TryPlant Peashooter (col1,row2) + Sunflower (col3,row2) succeed", peaPlanted && sunflowerPlanted);
            var pea = FindPlant(bridge, "P_01"); var sunflower = FindPlant(bridge, "P_02");
            CheckLiveRootGeometry("1-1 P_01", pea, 2, rt);
            CheckLiveRootGeometry("1-1 P_02", sunflower, 2, rt);
            if (pea?.Sprite is not null && sunflower?.Sprite is not null)
            {
                var peaShadow = pea.Sprite.GetNode<ActorShadow>("Shadow");
                Check("1-1 live P_01 shadow node top-left = source parameter (-3,51) (scale 1) relative to actor root at rowY=280",
                    Near(pea.Sprite.Position, Vector2.Zero, 0.01f) && Near(EffectiveTopLeft(pea.Sprite, peaShadow), new Vector2(-3f, 51f), 0.01f) &&
                    Near(EffectiveScale(pea.Sprite, peaShadow), Vector2.One, 0.01f),
                    $"spritePos={V(pea.Sprite.Position)} shadowNode={V(peaShadow.Position)} effTL={V(EffectiveTopLeft(pea.Sprite, peaShadow))} effScale={V(EffectiveScale(pea.Sprite, peaShadow))}");
                await ShotAsync("r60_real_1-1_battle_peashooter_sunflower.png");
                await MeasureRealShadowAsync(bridge, pea, "real 1-1 P_01 shadow pixels", SourceRawDrawShadow("PEASHOOTER"), 1f, "r60_real_1-1_pea_shadow");
                await ShotAsync("r60_real_1-1_battle_after_shadow_probe_restored.png");
            }
        }
        finally { await CloseLevelAsync(level); }
    }

    private async Task ShotAsync(string name)
    {
        await NextFrames(2);
        await GrabAsync(name);
    }

    // ===================================================================== real 1-10 conveyor window regression
    private async Task RunReal110Async()
    {
        var (level, rt) = await BootLevelAsync("1-10", 10, null);
        try
        {
            Check("real 1-10 is Day conveyor terrain", rt.Layout.Terrain == TerrainKind.Day);
            if (rt.Phase != LevelPhase.Battle) return;
            var bridge = (ActorSceneBridge)rt.Bridge;
            var cardsAtStart = string.Join(",", rt.BattleCards.Where(c => c.Active).Select(c => c.CardId));
            var planted = new List<(string ActorId, int Col, int Row)>();
            var cells = new (int C, int R)[] { (1, 1), (3, 1), (5, 1), (2, 2), (4, 2) };
            var ticks = 0;
            // Stop at the first successful planting: the conveyor cards observed here are
            // Cherry Bombs (P_03, fuse 100 ticks); waiting for a second card lets the first one
            // detonate before it can be inspected as a live actor.
            for (; ticks < 900 && planted.Count < 1; ticks++)
            {
                for (var slot = 0; slot < rt.BattleCards.Count && planted.Count < 1; slot++)
                {
                    var card = rt.BattleCards[slot];
                    if (!card.Active || string.IsNullOrEmpty(card.ActorId)) continue;
                    foreach (var cell in cells)
                    {
                        if (planted.Any(p => p.Col == cell.C && p.Row == cell.R)) continue;
                        if (rt.TryPlant(slot, cell.C, cell.R))
                        {
                            planted.Add((card.ActorId, cell.C, cell.R));
                            break;
                        }
                    }
                }
                rt.Step(); ClearSuns(rt);
            }
            await NextFrames(2);
            Check("1-10 real conveyor supplies cards and TryPlant succeeds on the real battle (>=1 actor planted)",
                planted.Count >= 1, $"cardsAtStart=[{cardsAtStart}] planted=[{string.Join(";", planted.Select(p => $"{p.ActorId}@{p.Col},{p.Row}"))}] ticks={ticks}");
            foreach (var p in planted)
            {
                var colX = BoardGeometry.GridToPixelX(p.Col);
                var actor = LiveActors(bridge).OfType<PlantActor>().FirstOrDefault(a => a.State.IsAlive && a.Row == p.Row && MathF.Abs(a.State.X - colX) <= 6f);
                CheckLiveRootGeometry($"1-10 {p.ActorId}@({p.Col},{p.Row})", actor, p.Row, rt);
            }
            await ShotAsync("r60_real_1-10_conveyor_battle_planted.png");
            Check("1-10 window screenshot saved with planted conveyor actors (or intact battle if none active)", true,
                $"planted={planted.Count}");
        }
        finally { await CloseLevelAsync(level); }
    }

    // ===================================================================== real 2-7 window regression + live pixel oracle
    private async Task RunReal27Async()
    {
        var picks = new List<string> { "SUN_SHROOM", "FUME_SHROOM", "SCAREDY_SHROOM", "PUFF_SHROOM", "SUNFLOWER", "WALL_NUT" };
        var (level, rt) = await BootLevelAsync("2-7", 17, picks);
        try
        {
            Check("real 2-7 is Night terrain and chooser offered the six probe cards", rt.Layout.Terrain == TerrainKind.Night &&
                rt.Phase == LevelPhase.Battle, $"terrain={rt.Layout.Terrain} phase={rt.Phase}");
            if (rt.Phase != LevelPhase.Battle) return;
            var bridge = (ActorSceneBridge)rt.Bridge;
            var placements = new (string Seed, string ActorId, int Col, int Row)[]
            {
                ("PUFF_SHROOM", "P_09", 1, 0), ("SUN_SHROOM", "P_10", 2, 0), ("FUME_SHROOM", "P_11", 1, 1),
                ("SUNFLOWER", "P_02", 3, 1), ("WALL_NUT", "P_04", 1, 2), ("SCAREDY_SHROOM", "P_14", 3, 2),
            };
            var handles = new Dictionary<string, int>();
            foreach (var p in placements)
            {
                var slot = SlotOf(rt, p.Seed);
                var ok = slot >= 0 && rt.TryPlant(slot, p.Col, p.Row);
                var snap = ((IActorCombatBridge)rt.Bridge).SnapshotActors().FirstOrDefault(s => s.IsPlant && s.ActorId == p.ActorId);
                Check($"real 2-7 TryPlant {p.Seed} {p.ActorId} at col={p.Col} row={p.Row}", ok && snap.Handle > 0,
                    $"slot={slot} planted={ok} handle={snap.Handle} pos=({snap.X},{snap.Y})");
                if (ok && snap.Handle > 0) handles[p.ActorId] = snap.Handle;
            }
            rt.Step(); ClearSuns(rt); await NextFrames(2);
            // Let the 45-tick planting dirt particles expire before window screenshots and the
            // pixel oracle (they draw above the ground shadows and would occlude them).
            for (var warm = 0; warm < 80; warm++) { rt.Step(); ClearSuns(rt); }
            await NextFrames(2);
            foreach (var p in placements)
            {
                var actor = FindPlant(bridge, p.ActorId);
                CheckLiveRootGeometry($"2-7 {p.ActorId}({p.Seed})", actor, p.Row, rt);
            }
            var puff = FindPlant(bridge, "P_09"); var fume = FindPlant(bridge, "P_11"); var sun = FindPlant(bridge, "P_10");
            var scaredy = FindPlant(bridge, "P_14"); var sunflower = FindPlant(bridge, "P_02"); var walnut = FindPlant(bridge, "P_04");
            Check("2-7 live height offsets: Puff Sprite.Y=+5, Scaredy Sprite.Y=-14, Fume/Sun/Sunflower/Wallnut Sprite.Y=0",
                puff?.Sprite is not null && Near(puff.Sprite.Position.Y, 5f, 0.01f) &&
                scaredy?.Sprite is not null && Near(scaredy.Sprite.Position.Y, -14f, 0.01f) &&
                fume?.Sprite is not null && Near(fume.Sprite.Position.Y, 0f, 0.01f) &&
                sun?.Sprite is not null && Near(sun.Sprite.Position.Y, 0f, 0.01f) &&
                sunflower?.Sprite is not null && Near(sunflower.Sprite.Position.Y, 0f, 0.01f) &&
                walnut?.Sprite is not null && Near(walnut.Sprite.Position.Y, 0f, 0.01f),
                $"puff={puff?.Sprite?.Position.Y} scaredy={scaredy?.Sprite?.Position.Y} fume={fume?.Sprite?.Position.Y} sun={sun?.Sprite?.Position.Y} sunflower={sunflower?.Sprite?.Position.Y} walnut={walnut?.Sprite?.Position.Y}");
            // Node-level actor-local shadow geometry for the live plants (independent source formula):
            foreach (var (actor, param, scale) in new (PlantActor? A, Vector2 P, float S)[]
            {
                (puff, SourceShadowParam(puff!.State.Definition), 0.5f),
                (fume, SourceShadowParam(fume!.State.Definition), 1.3f),
                (sun, SourceShadowParam(sun!.State.Definition), 0.5f),
                (scaredy, SourceShadowParam(scaredy!.State.Definition), 1f),
                (sunflower, SourceShadowParam(sunflower!.State.Definition), 1f),
                (walnut, SourceShadowParam(walnut!.State.Definition), 1f),
            })
            {
                if (actor?.Sprite is null) continue;
                var sh = actor.Sprite.GetNodeOrNull<ActorShadow>("Shadow");
                var expTL = OracleTopLeft(param, scale);
                Check($"2-7 live {actor.State.Definition.Id} shadow node: actor-local top-left {V(expTL)} scale {scale} (param {V(param)})",
                    sh is not null && Near(EffectiveTopLeft(actor.Sprite, sh), expTL, 0.02f) && Near(EffectiveScale(actor.Sprite, sh), new Vector2(scale, scale), 0.01f),
                    $"effTL={V(sh is null ? Vector2.Zero : EffectiveTopLeft(actor.Sprite, sh))} effScale={V(sh is null ? Vector2.Zero : EffectiveScale(actor.Sprite, sh))} spritePos={V(actor.Sprite.Position)}");
            }
            await ShotAsync("r60_real_2-7_small_puff_fume_sun.png");

            if (puff?.Sprite is not null) await MeasureRealShadowAsync(bridge, puff, "real 2-7 live Puff shadow pixels", SourceShadowParam(puff.State.Definition), 0.5f, "r60_real_2-7_puff_shadow");
            if (fume?.Sprite is not null) await MeasureRealShadowAsync(bridge, fume, "real 2-7 live Fume shadow pixels", SourceShadowParam(fume.State.Definition), 1.3f, "r60_real_2-7_fume_shadow");
            if (sun?.Sprite is not null) await MeasureRealShadowAsync(bridge, sun, "real 2-7 live Sun small shadow pixels", SourceShadowParam(sun.State.Definition), 0.5f, "r60_real_2-7_sun_small_shadow");

            var growTick = -1; var bigTick = -1; var mismatch = 0; var midCaptured = false;
            var midFactor = -1f; var midAnimTime = -1f; var minF = 10f; var maxF = -1f;
            for (var i = 0; i < 12200 && sun is not null; i++)
            {
                rt.Step(); ClearSuns(rt);
                var st = bridge.TryGetActorState((int)sun.Handle);
                if (st is null) break;
                var animTime = sun.Sprite!.Body?.SourceAnimTime ?? 0f;
                var expected = st.State == 0 ? 0.5f : st.State == 1 ? 0.5f + 0.5f * Math.Clamp(animTime, 0f, 1f) : 1f;
                if (MathF.Abs(sun.Sprite.ShadowStageFactor - expected) > 0.0004f) mismatch++;
                if (st.State == 1)
                {
                    if (growTick < 0) growTick = rt.BattleTick;
                    minF = MathF.Min(minF, sun.Sprite.ShadowStageFactor); maxF = MathF.Max(maxF, sun.Sprite.ShadowStageFactor);
                    if (!midCaptured && animTime >= 0.45f)
                    {
                        midCaptured = true; midAnimTime = animTime; midFactor = sun.Sprite.ShadowStageFactor;
                        await ShotAsync("r60_real_2-7_sun_growing_mid.png");
                        await MeasureRealShadowAsync(bridge, sun, "real 2-7 Sun GROWING shadow pixels",
                            SourceShadowParam(sun.State.Definition), 0.5f + 0.5f * Math.Clamp(animTime, 0f, 1f), "r60_real_2-7_sun_growing_shadow");
                    }
                }
                else if (st.State == 2) { bigTick = rt.BattleTick; break; }
                if (i % 50 == 0) { /* keep _Process disabled/frozen state unaffected: runtime.Step drives ticks */ }
            }
            Check("real 2-7 Sun reaches GROWING then BIG on tick-driven body", growTick > 0 && bigTick > growTick, $"growTick={growTick} bigTick={bigTick} delta={bigTick - growTick}");
            Check("real 2-7 Sun shadow factor == .5 + .5*clamp(body.SourceAnimTime,0,1) for every stepping tick", mismatch == 0 && midCaptured,
                $"mismatches={mismatch} midCaptured={midCaptured} observedGrowingFactor={minF:0.####}..{maxF:0.####} midpoint={midFactor:0.####}@{midAnimTime:0.####}");
            await ShotAsync("r60_real_2-7_sun_big.png");
            if (sun?.Sprite is not null) await MeasureRealShadowAsync(bridge, sun, "real 2-7 Sun BIG shadow pixels", SourceShadowParam(sun.State.Definition), 1f, "r60_real_2-7_sun_big_shadow");

            var spawned = rt.SpawnZombieAtForTest("Z_01", 720f, 4);
            rt.Step(); ClearSuns(rt); await NextFrames(2);
            Check("real 2-7 live Z_01 spawned at right edge for ground-shadow screenshot", spawned);
            await ShotAsync("r60_real_2-7_big_sun_with_zombie.png");
        }
        finally { await CloseLevelAsync(level); }
    }
}
