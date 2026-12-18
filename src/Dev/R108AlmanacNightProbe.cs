using System;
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
using PVZGodotZP.Presentation.Reanim;
using PVZGodotZP.Presentation.Combat;
using PVZGodotZP.Presentation.Actors;
using PVZGodotZP.UI;
using PVZGodotZP.UI.Menus;

namespace PVZGodotZP.Dev;

public partial class R108AlmanacNightProbe : Node2D
{
    private const BindingFlags F = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;
    private string _out = "work/r108-almanac-night/out/probe";
    private string _mode = "diag";
    private string _level = "1-1";
    private int _checks, _failures;

    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        foreach (var raw in OS.GetCmdlineUserArgs())
        {
            if (raw.StartsWith("--out=", StringComparison.Ordinal)) _out = raw[6..];
            else if (raw.StartsWith("--mode=", StringComparison.Ordinal)) _mode = raw[7..];
            else if (raw.StartsWith("--level=", StringComparison.Ordinal)) _level = raw[8..];
        }
        if (!Path.IsPathRooted(_out)) _out = Path.Combine(ProjectSettings.GlobalizePath("res://"), _out);
        _out = Path.GetFullPath(_out);
        Directory.CreateDirectory(_out);
        if (DisplayServer.GetName() == "headless")
        {
            GD.PrintErr("R108 ABORT: real window required");
            GetTree().Quit(2); return;
        }
        MenuSettings.EnsureLoaded();
        WidescreenLayout.ApplyDisplayMode(MenuSettings.Widescreen16x9);
        GD.Print($"R108 begin mode={_mode} out={_out} {WidescreenLayout.DescribeState()} {HdTexturePack.Describe()}");
        _ = RunAsync();
    }

    private void Check(string name, bool ok, string detail = "")
    {
        _checks++;
        if (!ok) _failures++;
        var line = $"R108 {(ok ? "PASS" : "FAIL")} {name}" + (detail.Length > 0 ? " | " + detail : "");
        GD.Print(line);
        if (!ok) GD.PrintErr(line);
    }

    private static object? Raw(object? target, string name) => target?.GetType().GetField(name, F)?.GetValue(target);
    private static object? Prop(object? target, string name) => target?.GetType().GetProperty(name, F)?.GetValue(target);
    private static object? Call(object target, string name, params object?[] args) =>
        (target.GetType().GetMethod(name, F) ?? throw new Exception("missing method " + name)).Invoke(target, args);
    private static void SetRaw(object target, string name, object? value) =>
        (target.GetType().GetField(name, F) ?? throw new Exception("missing field " + name)).SetValue(target, value);
    private static bool Near(Vector2 a, Vector2 b, float eps = 0.01f) => MathF.Abs(a.X - b.X) <= eps && MathF.Abs(a.Y - b.Y) <= eps;

    private async Task NextFrame() => await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    private async Task Frames(int n) { for (var i = 0; i < n; i++) await NextFrame(); }
    private async Task<bool> WaitUntil(Func<bool> condition, int maxFrames = 4000)
    {
        for (var i = 0; i < maxFrames; i++)
        {
            if (condition()) return true;
            await NextFrame();
        }
        return false;
    }

    private async Task<Image?> Shot(string name)
    {
        await Frames(1);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        var image = GetViewport().GetTexture()?.GetImage();
        if (image == null) { Check("shot " + name, false, "null image"); return null; }
        var path = Path.Combine(_out, name + ".png");
        var error = image.SavePng(path);
        GD.Print($"R108 SHOT {name}.png err={error} raw={image.GetWidth()}x{image.GetHeight()}");
        return image;
    }

    private static readonly string[] AllPlantIds = AlmanacCatalog.Embedded.Plants.Select(p => p.Id).ToArray();
    private static readonly string[] AllZombieIds = AlmanacCatalog.Embedded.Zombies.Select(z => z.Id).ToArray();

    private string WriteProfile(string name)
    {
        var dir = Path.Combine(_out, "profiles");
        Directory.CreateDirectory(dir);
        var o = new Dictionary<string, object?>
        {
            ["Name"] = "R108", ["Language"] = "en", ["Level"] = 30,
            ["Unlocks"] = AllPlantIds.ToList(), ["AdventureFinished"] = true, ["Purchases"] = 0,
            ["Coins"] = 12, ["CoinsEarnedTotal"] = 12, ["DidntPurchasePacketUpgrade"] = 0,
            ["SeenPlants"] = AllPlantIds.ToList(), ["SeenZombies"] = AllZombieIds.ToList(),
            ["AlmanacPopupPending"] = false,
        };
        var path = Path.Combine(dir, name + ".json");
        File.WriteAllText(path, JsonSerializer.Serialize(o, new JsonSerializerOptions { WriteIndented = true }));
        return path;
    }

    private async Task<SelectorMenuScreen> NewMenuAsync()
    {
        OS.SetEnvironment("PVZ_PROFILE_PATH", WriteProfile("all_unlocked"));
        Engine.TimeScale = 1.0;
        GetTree().Paused = false;
        var menu = GD.Load<PackedScene>("res://src/Scenes/MainMenu.tscn")?.Instantiate<SelectorMenuScreen>()
                   ?? throw new Exception("MainMenu.tscn missing");
        AddChild(menu);
        var idle = await WaitUntil(() => Raw(menu, "_phase")?.ToString() == "Idle", 3000);
        Check("menu Idle", idle, $"phase={Raw(menu, "_phase")}");
        await Frames(6);
        Call(menu, "OpenAlmanac", false);
        await Frames(4);
        Check("almanac open", menu.ActiveAlmanac != null);
        return menu;
    }

    private async Task RunAsync()
    {
        try
        {
            if (_mode == "diag" || _mode == "almanac") await RunAlmanacAsync();
            else if (_mode == "chooser") await RunChooserAsync();
            else Check("known mode", false, _mode);
        }
        catch (Exception exception)
        {
            Check("unhandled exception", false, exception.ToString());
        }
        GD.Print($"R108 SUMMARY mode={_mode} checks={_checks} failures={_failures}");
        await Frames(2);
        GetTree().Quit(_failures == 0 ? 0 : 1);
    }

    private static IEnumerable<(Sprite2D Shadow, ReanimPlayer Body)> LiveChildren(Control clip)
    {
        foreach (var child in clip.GetChildren())
        {
            if (child is Sprite2D s) yield return (s, null!);
            else if (child is ReanimPlayer p) yield return (null!, p);
        }
    }

    private static bool NearV(Vector2 a, Vector2 b, float eps = 0.01f) => MathF.Abs(a.X - b.X) <= eps && MathF.Abs(a.Y - b.Y) <= eps;

    private async Task RunAlmanacAsync()
    {
        var menu = await NewMenuAsync();
        var overlay = menu.ActiveAlmanac!;
        var clip = (Control)Raw(overlay, "_liveClip")!;
        var catalog = AlmanacCatalog.Embedded;
        var layout = catalog.Layout;
        var texShadow = Raw(overlay, "_texPlantShadow") as Texture2D;
        Check("almanac live shadow texture is the 86x36 plantshadow cel (HD on/off same dims)",
            texShadow != null && texShadow.GetWidth() == 86 && texShadow.GetHeight() == 36,
            $"shadow={texShadow?.GetWidth()}x{texShadow?.GetHeight()} hd={HdTexturePack.Active}");
        Check("almanac uses the requested HD mode", HdTexturePack.Active == MenuSettings.HdTextures,
            $"active={HdTexturePack.Active} requested={MenuSettings.HdTextures}");

        var plantFailures = new List<string>();
        foreach (var plant in catalog.Plants)
        {
            overlay.ShowPlant(plant.SeedIndex);
            await Frames(2);
            var shadow = clip.GetChildren().OfType<Sprite2D>().FirstOrDefault(s => s.Name == "AlmanacShadow");
            var body = clip.GetChildren().OfType<ReanimPlayer>().FirstOrDefault();
            var originX = layout.PlantPositionX + plant.LiveOffsetX;
            var originY = layout.PlantPositionY + plant.LiveOffsetY + plant.DrawHeightOffsetY;
            var expectedBody = new Vector2(originX + plant.LiveReanimOffsetX, originY + plant.LiveReanimOffsetY);
            var expectedScale = new Vector2(plant.LiveScaleX, plant.LiveScaleY);
            // Aquatic/flying bodies carry the original source ±2px sine bob; allow its amplitude on Y only.
            var yTolerance = (plant.Aquatic || plant.Flying) ? 2.01f : 0.01f;
            var ok = body != null && MathF.Abs(body.Position.X - expectedBody.X) <= 0.01f && MathF.Abs(body.Position.Y - expectedBody.Y) <= yTolerance && NearV(body.Scale, expectedScale);
            if (plant.LiveShadowGeometry is { } g)
            {
                var (tx, ty) = ShadowGeometry.CenterScaledTopLeft(originX + g.OffsetX, originY + g.OffsetY, 86f, 36f, g.ScaleX, g.ScaleY);
                ok &= shadow != null && NearV(shadow.Position, new Vector2(tx, ty)) && NearV(shadow.Scale, new Vector2(g.ScaleX, g.ScaleY));
            }
            else ok &= shadow == null;
            if (!ok) plantFailures.Add($"{plant.Id} body={(body?.Position.ToString() ?? "null")} want={expectedBody} scale={(body?.Scale.ToString() ?? "-")} want={expectedScale} shadow={(shadow?.Position.ToString() ?? "null")}");
            if (plant.SeedIndex is 13 or 4 or 35 or 0)
                GD.Print($"R108 PLANT {plant.SeedIndex} {plant.Id} body={(body?.Position.ToString() ?? "null")} scale={(body?.Scale.ToString() ?? "-")} shadow={(shadow?.Position.ToString() ?? "null")} expectedBody={expectedBody}");
        }
        Check("almanac all 49 plants: body @ PlantLiveOrigin+UpdateReanim offsets & scale; shadow @ source DrawShadow parameter",
            plantFailures.Count == 0, string.Join(" | ", plantFailures.Take(6)));
        overlay.ShowPlant(13);
        await Frames(2);
        {
            var body = clip.GetChildren().OfType<ReanimPlayer>().FirstOrDefault();
            var shadow = clip.GetChildren().OfType<Sprite2D>().FirstOrDefault(s => s.Name == "AlmanacShadow");
            Check("Scaredy-shroom source golden: body=(578,126) scale 1, shadow top-left=(569,181) 86x36",
                body != null && NearV(body.Position, new Vector2(578f, 126f)) && NearV(body.Scale, Vector2.One) &&
                shadow != null && NearV(shadow.Position, new Vector2(569f, 181f)) && texShadow != null && texShadow.GetWidth() == 86 && texShadow.GetHeight() == 36,
                $"body={body?.Position} scale={body?.Scale} shadow={shadow?.Position}");
            await Shot("almanac_scaredy");
        }
        overlay.ShowPlant(4); await Frames(2);
        {
            var body = clip.GetChildren().OfType<ReanimPlayer>().FirstOrDefault();
            var shadow = clip.GetChildren().OfType<Sprite2D>().FirstOrDefault(s => s.Name == "AlmanacShadow");
            Check("Potato Mine body=(590,152) scale .8; shadow stays at (575,191)",
                body != null && NearV(body.Position, new Vector2(590f, 152f)) && NearV(body.Scale, new Vector2(0.8f, 0.8f)) &&
                shadow != null && NearV(shadow.Position, new Vector2(575f, 191f)),
                $"body={body?.Position} scale={body?.Scale} shadow={shadow?.Position}");
            await Shot("almanac_potatomine");
        }
        overlay.ShowPlant(35); await Frames(2);
        {
            var body = clip.GetChildren().OfType<ReanimPlayer>().FirstOrDefault();
            Check("Coffee Bean body=(590,~150.5) (flying sine), scale .8, shadow (575,221)",
                body != null && MathF.Abs(body.Position.X - 590f) < 0.01f && MathF.Abs(body.Position.Y - 150.495f) < 0.5f &&
                NearV(body.Scale, new Vector2(0.8f, 0.8f)), $"body={body?.Position} scale={body?.Scale}");
        }
        overlay.ShowPlant(0); await Frames(2); await Shot("almanac_peashooter");

        var zombieFailures = new List<string>();
        var lines = new List<string>();
        var visibleCount = 0;
        foreach (var z in catalog.Zombies)
        {
            overlay.ShowZombie(z.TypeIndex);
            await Frames(2);
            var body = clip.GetChildren().OfType<ReanimPlayer>().FirstOrDefault();
            var shadow = clip.GetChildren().OfType<Sprite2D>().FirstOrDefault(s => s.Name == "AlmanacShadow");
            if (body == null) { lines.Add($"{z.TypeIndex} {z.Id} no-live"); continue; }
            visibleCount++;
            var s = z.LiveScale > 0f ? z.LiveScale : 1f;
            var expectedBodyAbs = new Vector2(layout.ZombiePositionX + z.LiveDx + 15f + z.LiveImageOffsetX + 30f * (1f - s),
                layout.ZombiePositionY + z.LiveDy + z.LiveImageOffsetY + z.LiveBodyY - 8f + 120f * (1f - s));
            var actualBodyAbs = clip.Position + body.Position;
            var ok = NearV(actualBodyAbs, expectedBodyAbs) && NearV(body.Scale, new Vector2(s, s));
            var shadowDetail = "none";
            if (z.LiveShadowGeometry is { } g)
            {
                var (tx, ty) = ShadowGeometry.CenterScaledTopLeft(layout.ZombiePositionX + z.LiveDx + g.OffsetX,
                    layout.ZombiePositionY + z.LiveDy + g.OffsetY, 86f, 36f, g.ScaleX, g.ScaleY);
                shadowDetail = $"({tx:F1},{ty:F1})";
                ok &= shadow != null && NearV(clip.Position + shadow.Position, new Vector2(tx, ty)) && NearV(shadow.Scale, new Vector2(g.ScaleX, g.ScaleY));
            }
            else ok &= shadow == null;
            lines.Add($"{z.TypeIndex} {z.Id} body=({actualBodyAbs.X:F1},{actualBodyAbs.Y:F1}) want=({expectedBodyAbs.X:F1},{expectedBodyAbs.Y:F1}) scale={body.Scale.X:F2} shadow={shadowDetail}");
            if (!ok) zombieFailures.Add($"{z.Id} body={actualBodyAbs} want={expectedBodyAbs} scale={body.Scale} expectedS={s} shadow={(shadow == null ? "null" : (clip.Position + shadow.Position).ToString() + " want " + shadowDetail)}");
            if (z.TypeIndex is 0 or 7 or 8 or 13 or 23 or 25)
            {
                GD.Print($"R108 ZOMBIE {lines[^1]}");
                await Shot($"almanac_zombie_{z.TypeIndex}_{z.Id.ToLowerInvariant()}");
            }
        }
        Check("almanac all visible zombie details: body @ source UpdateReanim pivot/scale; shadow @ source DrawShadow parameter",
            zombieFailures.Count == 0 && visibleCount >= 25, $"visible={visibleCount} " + string.Join(" | ", zombieFailures.Take(6)));
        foreach (var line in lines) GD.Print("R108 ZTABLE " + line);
        overlay.ShowZombie(0); await Frames(2);
        {
            var body = clip.GetChildren().OfType<ReanimPlayer>().FirstOrDefault();
            var shadow = clip.GetChildren().OfType<Sprite2D>().FirstOrDefault(s => s.Name == "AlmanacShadow");
            Check("Zombie source golden: body at (574,167)=mPos+(15,-8), shadow top-left (582,267)",
                body != null && NearV(clip.Position + body.Position, new Vector2(574f, 167f)) && NearV(body.Scale, Vector2.One) &&
                shadow != null && NearV(clip.Position + shadow.Position, new Vector2(582f, 267f)),
                $"body={clip.Position + body?.Position} shadow={clip.Position + shadow?.Position}");
        }
        overlay.ShowZombie(8); await Frames(2);
        {
            var body = clip.GetChildren().OfType<ReanimPlayer>().FirstOrDefault();
            var shadow = clip.GetChildren().OfType<Sprite2D>().FirstOrDefault(s => s.Name == "AlmanacShadow");
            // r109: the Dancer/Backup Dancer almanac preview is a product override to 1.0 (was the
            // r108 source-mScaleZombie 0.8). Body back at mPos+(15,-8)=(574,167); shadow follows the
            // 1.0 scale: top-left (578,267), centre stays mPos+(62,110)=(621,285).
            Check("r109 Dancer preview golden: scale 1.0, body (574,167) = pivot (15,-8), shadow top-left (578,267) at 1.0",
                body != null && NearV(clip.Position + body.Position, new Vector2(574f, 167f)) && NearV(body.Scale, new Vector2(1f, 1f)) &&
                shadow != null && NearV(clip.Position + shadow.Position, new Vector2(578f, 267f)) && NearV(shadow.Scale, new Vector2(1f, 1f)),
                $"body={clip.Position + body?.Position} scale={body?.Scale} shadow={clip.Position + shadow?.Position}");
        }
        overlay.ShowZombie(13); await Frames(2);
        {
            var body = clip.GetChildren().OfType<ReanimPlayer>().FirstOrDefault();
            var shadow = clip.GetChildren().OfType<Sprite2D>().FirstOrDefault(s => s.Name == "AlmanacShadow");
            Check("Bobsled source golden: BodyY=+10, body (574,165) scale 1, shadow top-left (579,278)",
                body != null && NearV(clip.Position + body.Position, new Vector2(574f, 165f)) && NearV(body.Scale, Vector2.One) &&
                shadow != null && NearV(clip.Position + shadow.Position, new Vector2(579f, 278f)),
                $"body={clip.Position + body?.Position} shadow={clip.Position + shadow?.Position}");
            await Shot("almanac_zombie_bobsled_final");
        }
    }
    private static long CountDiffPixels(Image before, Image after)
    {
        if (before.GetFormat() != Image.Format.Rgba8) before.Convert(Image.Format.Rgba8);
        if (after.GetFormat() != Image.Format.Rgba8) after.Convert(Image.Format.Rgba8);
        var a = before.GetData();
        var b = after.GetData();
        if (a.Length != b.Length) return -1;
        long changed = 0;
        for (var i = 0; i + 3 < a.Length; i += 4)
        {
            var d = Math.Abs(a[i] - b[i]) + Math.Abs(a[i + 1] - b[i + 1]) + Math.Abs(a[i + 2] - b[i + 2]);
            if (d >= 12) changed++;
        }
        return changed;
    }

    private async Task RunChooserAsync()
    {
        var level = GD.Load<PackedScene>("res://src/Scenes/LevelScene.tscn")?.Instantiate<LevelScene>()
                    ?? throw new Exception("LevelScene.tscn missing");
        SetRaw(level, "_levelId", _level);
        SetRaw(level, "_seed", 12345u);
        SetRaw(level, "_startPhase", "chooser");
        AddChild(level);
        var reached = await WaitUntil(() =>
        {
            var r = Raw(level, "_runtime");
            var p = Prop(r, "Phase")?.ToString();
            return p == "Chooser" || p == "Battle";
        }, 6000);
        var rt = Raw(level, "_runtime") ?? throw new Exception("runtime missing");
        var phase = Prop(rt, "Phase")?.ToString();
        Check($"chooser {_level}: reaches Chooser", reached && phase == "Chooser", $"phase={phase}");
        await Frames(8);
        Engine.TimeScale = 0;
        await Frames(3);
        var previews = (System.Collections.IList)Call(level, "ActivePreviewActors")!;
        var previewCount = previews.Count;
        var previewActors = previews.Cast<Actor>().ToList();
        var rows = previewActors.Select(a => $"{a.State.X:F0}:{a.State.Row}:z{a.ZIndex}").ToList();
        GD.Print($"R108 CHOOSER level={_level} phase={phase} previews={previewCount} [{string.Join(",", rows)}] {WidescreenLayout.DescribeState()} {HdTexturePack.Describe()}");
        Check($"chooser {_level}: preview actors exist and are off-board row -2", previewCount > 0 && previewActors.All(a => a.State.Row == -2), $"count={previewCount}");
        var gsl = level.GetNodeOrNull<GroundShadowLayer>("EntityRoot/GroundShadowLayer");
        Check($"chooser {_level}: GroundShadowLayer found", gsl != null);
        if (gsl == null) return;
        var items = gsl.Source?.Invoke() ?? Array.Empty<GroundShadowItem>();
        var previewItems = items.Count(i => i.Kind == GroundShadowKind.Zombie && i.Row == -2);
        Check($"chooser {_level}: source contains one zombie shadow item per preview at Row -2", previewItems == previewCount, $"items={items.Count} previewItems={previewItems} previews={previewCount}");
        var pl = gsl.PreviewLayer;
        Check($"chooser {_level}: PreviewLayer exists under EntityLayer, Row -2, ZIndex 4, drawn below all preview actors (RowLayers still MaxRows)",
            pl != null && pl.GetParent() == Raw(level, "_entityLayer") && pl.Row == GroundShadowLayer.PreviewRow && pl.ZIndex == 4 &&
            previewActors.All(a => a.ZIndex > pl.ZIndex) && gsl.RowLayers.Count == BoardGeometry.MaxRows,
            $"pl={(pl != null ? pl.Name + " z=" + pl.ZIndex + " parent=" + pl.GetParent()?.Name : "null")} rowLayers={gsl.RowLayers.Count}");
        var def = Prop(rt, "Definition");
        var terrain = def?.GetType().GetProperty("Terrain")?.GetValue(def);
        var kind = terrain?.GetType().GetProperty("Kind")?.GetValue(terrain) as string ?? "?";
        var night = string.Equals(kind, "night", StringComparison.OrdinalIgnoreCase) || string.Equals(kind, "fog", StringComparison.OrdinalIgnoreCase);
        GD.Print($"R108 CHOOSER stageNight={gsl.StageIsNight} terrain={kind} activeShadow={(gsl.ActiveZombieShadow?.GetWidth() ?? -1)}x{(gsl.ActiveZombieShadow?.GetHeight() ?? -1)} sameAsNight={ReferenceEquals(gsl.ActiveZombieShadow, gsl.NightPlantShadow)} hd={HdTexturePack.Active}");
        Check($"chooser {_level}: shadow atlas is the stage-appropriate texture ({(night ? "night plantshadow2" : "day plantshadow")}), 86x36",
            gsl.ActiveZombieShadow != null && gsl.ActiveZombieShadow.GetWidth() == 86 && gsl.ActiveZombieShadow.GetHeight() == 36 &&
            ReferenceEquals(gsl.ActiveZombieShadow, gsl.StageIsNight ? gsl.NightPlantShadow : gsl.PlantShadow) &&
            gsl.StageIsNight == night, $"stageNight={gsl.StageIsNight} terrain={kind}");
        var tag = $"{_level}_{(MenuSettings.Widescreen16x9 ? "wide" : "43")}_{(MenuSettings.HdTextures ? "hd" : "nohd")}";
        var imgOn = await Shot($"chooser_{tag}_shadow_on");
        if (pl != null) pl.Visible = false;
        await Frames(3);
        var imgOff = await Shot($"chooser_{tag}_shadow_off");
        if (pl != null) pl.Visible = true;
        await Frames(2);
        if (imgOn != null && imgOff != null)
        {
            var diff = CountDiffPixels(imgOn, imgOff);
            GD.Print($"R108 CHOOSER PIXDIFF {tag} changed={diff} raw={imgOn.GetWidth()}x{imgOn.GetHeight()}");
            Check($"chooser {_level}: preview shadow layer actually paints pixels (toggling PreviewLayer changes the real window)", diff > 500, $"changed={diff}");
        }
        Engine.TimeScale = 1.0;
    }
}
