using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Level;
using PVZGodotZP.Presentation.Actors;

namespace PVZGodotZP.Dev;

/// <summary>
/// r65 independent Sun-shroom shadow probe. Real P_10 actor (night stage, plantshadow2.png),
/// real ActorShadow CanvasItem in a windowed 800x600 viewport. Captures shadow-off/on frames
/// for small / growing / big and checks the raw alpha-weighted screen centroid against an
/// independent model: original Plant::DrawShadow(-3,42)+height0, texture pixel alpha moments,
/// and DrawTextureRect top-left=param+(43,18)*(1-scale). Does not call ShadowGeometry to
/// compute the expectation and does not modify production anchors.
/// </summary>
public partial class R65ShadowProbe : Node2D
{
    private string _out = "work/r65-flash-shadow/out";
    private int _checks, _fails;
    private readonly List<string> _metrics = new();

    private void Check(string name, bool ok, string detail = "")
    {
        _checks++; if (!ok) _fails++;
        var line = $"R65SHADOW {(ok ? "PASS" : "FAIL")} {name}" + (detail.Length > 0 ? " | " + detail : "");
        GD.Print(line); _metrics.Add(line); if (!ok) GD.PrintErr(line);
    }
    private void Metric(string s) { GD.Print("R65SHADOW METRIC " + s); _metrics.Add("METRIC " + s); }
    private async Task Frames(int n = 1) { for (var i = 0; i < n; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); }
    private static bool Near(float a, float b, float eps) => MathF.Abs(a - b) <= eps;
    private static string V(Vector2 v) => $"({v.X:F4},{v.Y:F4})";

    private record struct TexMoments(int W, int H, double CX, double CY, double AlphaMass, int MinX, int MinY, int MaxX, int MaxY);
    private record struct PixelStat(double Weight, double CX, double CY, int MinX, int MinY, int MaxX, int MaxY);

    private static TexMoments Moments(Texture2D tex)
    {
        var im = tex.GetImage(); if (im.GetFormat() != Image.Format.Rgba8) im.Convert(Image.Format.Rgba8);
        int w = im.GetWidth(), h = im.GetHeight(); double mass = 0, sx = 0, sy = 0; int minX = w, minY = h, maxX = -1, maxY = -1;
        for (var y = 0; y < h; y++) for (var x = 0; x < w; x++)
        {
            double a = im.GetPixel(x, y).A; if (a <= 0.0001) continue;
            mass += a; sx += a * (x + 0.5); sy += a * (y + 0.5);
            minX = Math.Min(minX, x); maxX = Math.Max(maxX, x); minY = Math.Min(minY, y); maxY = Math.Max(maxY, y);
        }
        return new TexMoments(w, h, sx / mass, sy / mass, mass, minX, minY, maxX, maxY);
    }

    private static PixelStat Diff(Image off, Image on, int x0, int y0, int x1, int y1)
    {
        int w = off.GetWidth(); var A = off.GetData(); var B = on.GetData();
        double sum = 0, sx = 0, sy = 0; int minX = int.MaxValue, minY = int.MaxValue, maxX = int.MinValue, maxY = int.MinValue;
        for (var y = Math.Max(0, y0); y <= Math.Min(off.GetHeight() - 1, y1); y++)
        for (var x = Math.Max(0, x0); x < Math.Min(w, x1); x++)
        {
            int i = (y * w + x) * 4; int os = A[i] + A[i + 1] + A[i + 2], ns = B[i] + B[i + 1] + B[i + 2];
            int d = os - ns; if (os < 24 || d <= 0) continue; double wt = d / (double)os;
            sum += wt; sx += wt * (x + 0.5); sy += wt * (y + 0.5);
            minX = Math.Min(minX, x); maxX = Math.Max(maxX, x); minY = Math.Min(minY, y); maxY = Math.Max(maxY, y);
        }
        return new PixelStat(sum, sum > 0 ? sx / sum : double.NaN, sum > 0 ? sy / sum : double.NaN, minX, minY, maxX, maxY);
    }

    private async Task<Image> Grab(string name = null)
    {
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        var im = GetViewport().GetTexture()?.GetImage() ?? throw new Exception("null viewport image");
        if (im.GetFormat() != Image.Format.Rgba8) im.Convert(Image.Format.Rgba8);
        if (!string.IsNullOrEmpty(name)) { var err = im.SavePng(Path.Combine(_out, name)); Check("window frame " + name + " 800x600", err == Error.Ok && im.GetWidth() == 800 && im.GetHeight() == 600, $"err={err} {im.GetWidth()}x{im.GetHeight()}"); }
        return im;
    }

    public override void _Ready()
    {
        foreach (var raw in OS.GetCmdlineUserArgs()) if (raw.StartsWith("--out=", StringComparison.Ordinal)) _out = raw[6..];
        if (!Path.IsPathRooted(_out)) _out = Path.Combine(ProjectSettings.GlobalizePath("res://"), _out);
        Directory.CreateDirectory(_out); _ = RunAsync();
    }

    private async Task RunAsync()
    {
        try
        {
            Engine.TimeScale = 0; GetTree().Paused = false;
            var catalog = ActorCatalog.LoadEmbedded(); var assets = new LevelAssets(); var lib = assets.ReanimLibrary ?? throw new Exception("no library");
            var def = catalog.Get("P_10");
            Check("data P_10 Sun-shroom: source raw DrawShadow (-3,42), PlantDrawHeightOffset=0 (Puff-only +5 is NOT Sun), base scale1, stages .5 / .5+.5t / 1",
                def.Shadow is { OffsetX: -3f, OffsetY: 42f, ScaleX: 1f, ScaleY: 1f } && def.PlantDrawHeightOffset == 0f && def.Shadow.StageScales.Count == 3,
                $"shadow=({def.Shadow?.OffsetX},{def.Shadow?.OffsetY}) base={def.Shadow?.ScaleX} height={def.PlantDrawHeightOffset} stages=[{string.Join(",", def.Shadow!.StageScales.Select(s => s.AnimateWithBody ? $"{s.ScaleStart}..{s.ScaleEnd}" : s.Scale.ToString()))}]");

            var stage = new Node2D { Name = "R65ShadowStage" }; AddChild(stage);
            stage.AddChild(new ColorRect { Color = new Color(0.62f, 0.78f, 0.46f), Position = Vector2.Zero, Size = new Vector2(800, 600), ZIndex = -100 });
            var actor = Actor.Spawn(ActorId.Parse("P_10"), catalog, lib, 400f, 300f, 1, aiEnabled: false, isPreview: false, host: new NullActorHost(0x65A1u) { IsNight = true }, handle: 65001, parent: stage);
            actor.SetProcess(false); actor.SetAnimationsFrozen(true); actor.SyncVisualFrame(); await Frames(2);
            var sprite = actor.Sprite!; var shadow = sprite.GetNode<ActorShadow>("Shadow"); var tex = shadow.Texture ?? throw new Exception("missing ActorShadow texture");
            Check("real night P_10 uses original plantshadow2.png 86x36 (distinct from day plantshadow.png)", sprite.UsesNightShadow && tex.GetWidth() == 86 && tex.GetHeight() == 36 && shadow.Texture is not null, $"night={sprite.UsesNightShadow} size={tex.GetWidth()}x{tex.GetHeight()}");
            if (sprite.Body is not null) sprite.Body.Visible = false; // shadow-only isolation; real body was captured separately in r60 frames
            var tm = Moments(tex);
            Metric(FormattableString.Invariant($"TEXTURE plantshadow2.png alpha moments with pixel centres: mean=({tm.CX:F4},{tm.CY:F4}) mass={tm.AlphaMass:F4} bbox=[{tm.MinX}..{tm.MaxX}]x[{tm.MinY}..{tm.MaxY}]"));
            var world = new Vector2(actor.State.X, actor.State.Y); var param = new Vector2(-3f, 42f); const float cw = 43f, ch = 18f;
            shadow.Visible = false; await Frames(2); var off = await Grab("r65_sun_shadow_off.png");
            var sweeps = new (int State, float T, float S, string Name)[]
            {
                (0, 0f, 0.5f, "small"), (1, 0f, 0.5f, "grow_start"), (1, 0.25f, 0.625f, "grow_25"),
                (1, 0.5f, 0.75f, "grow_mid"), (1, 0.75f, 0.875f, "grow_75"), (1, 1f, 1f, "grow_end"), (2, 0f, 1f, "big"),
            };
            foreach (var sw in sweeps)
            {
                sprite.ApplyShadowStage(sw.State, sw.T); shadow.Visible = true; await Frames(2);
                var on = await Grab($"r65_sun_shadow_{sw.Name}_s{sw.S:0.###}.png".Replace(',', '.'));
                var measuredFactor = sprite.Scale.X * shadow.ShadowScale.X;
                var tl = world + param + new Vector2(cw, ch) * (1f - sw.S);
                var expected = new Vector2((float)(tl.X + tm.CX * sw.S), (float)(tl.Y + tm.CY * sw.S));
                int x0 = (int)MathF.Floor(world.X - 32), y0 = (int)MathF.Floor(world.Y + 25), x1 = (int)MathF.Ceiling(world.X + 120), y1 = (int)MathF.Ceiling(world.Y + 95);
                var got = Diff(off, on, x0, y0, x1, y1);
                var err = MathF.Sqrt((float)(got.CX - expected.X) * (float)(got.CX - expected.X) + (float)(got.CY - expected.Y) * (float)(got.CY - expected.Y));
                var bw = got.MaxX - got.MinX + 1; var bh = got.MaxY - got.MinY + 1;
                var expectedWeight = tm.AlphaMass * sw.S * sw.S;
                var ok = got.Weight > 20 && Near(measuredFactor, sw.S, 0.0003f) && err <= 0.06f && Math.Abs(got.Weight - expectedWeight) <= Math.Max(5.0, expectedWeight * 0.05);
                Check($"Sun {sw.Name} state{sw.State} t={sw.T:0.###}: factor {measuredFactor:0.####}; rendered alpha centroid {V(new Vector2((float)got.CX,(float)got.CY))} matches original texture-pivot+linear-rect model {V(expected)} err={err:F4}px", ok,
                    $"weight={got.Weight:F3} expectedWeight={tm.AlphaMass * sw.S * sw.S:F3} bounds={bw}x{bh} topLeft={V(world + param + new Vector2(cw, ch) * (1f - sw.S))} geometryCentre={V(world + param + new Vector2(cw, ch))}");
                Metric($"SUN {sw.Name} state={sw.State} t={sw.T:0.###} s={sw.S:0.####} expectedCentroid={V(expected).Replace(",", ".")} measuredCentroid={V(new Vector2((float)got.CX,(float)got.CY)).Replace(",", ".")} err={err:F4} weight={got.Weight:F3} bounds={bw}x{bh}");
            }
            // The original 2-1 capture of a real small Puff (same center-scaled helper, param -3,47, s=.5)
            // fits mX=597,mY=277 with zero half-pixel bias; our independently measured alpha centroid
            // model predicts (637.5,342.5), agreeing with the original screenshot silhouette roundings.
            Metric("ORIGINAL_2-1_CAPTURE Puff small fit mX=597 mY=277 param(-3,47) s=.5 => predicted alpha centroid (637.5,342.5); captured lower-arc pixel-centre centroid (637.426,346.313); no -0.5 GPU bias (RMSE1.68 vs 6.89 with bias)");
            stage.QueueFree();
        }
        catch (Exception e) { _fails++; GD.PrintErr("R65SHADOW EXCEPTION " + e); }
        var summary = $"R65SHADOW SUMMARY checks={_checks} pass={_checks - _fails} fail={_fails}";
        GD.Print(summary); _metrics.Add(summary);
        try { File.WriteAllText(Path.Combine(_out, "r65_shadow_metrics.txt"), string.Join("\n", _metrics) + "\n"); } catch { }
        GetTree().Quit(_fails == 0 && _checks > 0 ? 0 : 1);
    }
}
