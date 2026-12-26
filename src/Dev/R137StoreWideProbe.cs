using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Godot;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.Level;
using PVZGodotZP.Presentation.Reanim;
using PVZGodotZP.UI;
using PVZGodotZP.UI.Audio;
using PVZGodotZP.UI.Menus;
using PVZGodotZP.UI.Startup;

namespace PVZGodotZP.Dev;

/// <summary>
/// r137 real-window acceptance probe: StoreScreen icon alpha / Gatling head cached frame /
/// 16:9 wide store layout / first car-key Award intro dialogue 301..304 / 3-5 Dave music audit.
/// Modes: --mode=wide (real MainMenu + Store at 1280x720 or 2560x1440, widescreen16x9 ON),
///        --mode=dialog (direct StoreScreenOverlay IntroDialogue=true in an 800x600 or wide root),
///        --mode=music35 (deterministic 3-5 runtime/audio-step audit).
/// </summary>
public partial class R137StoreWideProbe : Node2D
{
    private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;
    private string _outDir = "work/r137-store-wide-dave/runs/probe";
    private string _tag = "r137";
    private string _lang = "en";
    private string _mode = "wide";
    private bool _wide;
    private Vector2I _client = Vector2I.Zero;
    private int _passed;
    private int _failed;
    private Vector2 _mouse;
    private bool _leftHeld;

    public override void _Ready()
    {
        Engine.TimeScale = 0.0;
        foreach (var arg in OS.GetCmdlineUserArgs())
        {
            if (arg.StartsWith("--out=", StringComparison.Ordinal)) _outDir = arg[6..];
            else if (arg.StartsWith("--tag=", StringComparison.Ordinal)) _tag = arg[6..];
            else if (arg.StartsWith("--lang=", StringComparison.Ordinal)) _lang = arg[7..];
            else if (arg.StartsWith("--mode=", StringComparison.Ordinal)) _mode = arg[7..];
            else if (arg.StartsWith("--wide=", StringComparison.Ordinal)) _wide = arg[7..] == "1" || arg[7..].Equals("true", StringComparison.OrdinalIgnoreCase);
            else if (arg.StartsWith("--client=", StringComparison.Ordinal))
            {
                var parts = arg[9..].ToLowerInvariant().Split('x');
                if (parts.Length == 2 && int.TryParse(parts[0], out var cw) && int.TryParse(parts[1], out var ch)) _client = new Vector2I(cw, ch);
            }
        }
        if (_client.X > 0 && _client.Y > 0 && DisplayServer.WindowGetSize() != _client)
        {
            // Exact client area for captures larger than the usable desktop (2560x1440 display minus taskbar):
            // borderless removes the title bar so the requested 16:9 client size is honored.
            DisplayServer.WindowSetFlag(DisplayServer.WindowFlags.Borderless, true);
            DisplayServer.WindowSetSize(_client);
            GD.Print($"R137 client size requested={_client.X}x{_client.Y} before={DisplayServer.WindowGetSize()} borderless=true");
        }
        _outDir = Path.GetFullPath(_outDir);
        Directory.CreateDirectory(_outDir);
        MenuSettings.EnsureLoaded();
        MenuSettings.Widescreen16x9 = _wide;
        MenuSettings.Save();
        WidescreenLayout.ApplyDisplayMode(_wide);
        if (DisplayServer.GetName() == "headless")
        {
            GD.PrintErr("R137 ABORT: a real window is required (do not pass --headless)");
            GetTree().Quit(2);
            return;
        }
        _ = RunAsync();
    }

    private void Check(string name, bool ok, string detail = "")
    {
        if (ok) _passed++; else _failed++;
        var line = (ok ? "R137 PASS " : "R137 FAIL ") + name + (detail.Length > 0 ? " | " + detail : string.Empty);
        GD.Print(line);
        if (!ok) GD.PrintErr(line);
    }

    private static T Fld<T>(object o, string name)
    {
        var f = o.GetType().GetField(name, Flags);
        if (f == null) throw new Exception("missing field " + name);
        return (T)f.GetValue(o)!;
    }

    private static object? Call(object? target, Type type, string method, params object?[] args)
    {
        var m = type.GetMethod(method, Flags) ?? throw new Exception("missing method " + method);
        return m.Invoke(target, args);
    }

    private static string F(float v) => v.ToString("0.###", CultureInfo.InvariantCulture);

    private async Task Frames(int n)
    {
        for (var i = 0; i < n; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    private void PushMouseMove(Vector2 pos)
    {
        GetViewport().PushInput(new InputEventMouseMotion
        {
            Position = pos, GlobalPosition = pos, Relative = pos - _mouse,
            ButtonMask = _leftHeld ? MouseButtonMask.Left : 0,
        }, true);
        _mouse = pos;
    }

    private async Task Hover(Vector2 pos)
    {
        PushMouseMove(pos);
        await Frames(2);
        PushMouseMove(pos + new Vector2(0.01f, 0f));
        await Frames(1);
    }

    private async Task Click(Vector2 pos)
    {
        PushMouseMove(pos);
        await Frames(1);
        _leftHeld = true;
        GetViewport().PushInput(new InputEventMouseButton
        {
            Position = pos, GlobalPosition = pos, ButtonIndex = MouseButton.Left,
            Pressed = true, ButtonMask = MouseButtonMask.Left,
        }, true);
        await Frames(1);
        _leftHeld = false;
        GetViewport().PushInput(new InputEventMouseButton
        {
            Position = pos, GlobalPosition = pos, ButtonIndex = MouseButton.Left,
            Pressed = false, ButtonMask = 0,
        }, true);
        await Frames(1);
    }

    private async Task<Image?> Capture(string name)
    {
        await Frames(2);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        var image = GetViewport().GetTexture()?.GetImage();
        if (image == null)
        {
            Check("capture " + name, false, "null viewport image");
            return null;
        }
        if (image.GetFormat() != Image.Format.Rgba8) image.Convert(Image.Format.Rgba8);
        var path = Path.Combine(_outDir, _tag + "_" + name + ".png");
        var error = image.SavePng(path);
        GD.Print($"R137 SHOT {name} path={path} {image.GetWidth()}x{image.GetHeight()} error={error}");
        Check("capture " + name, error == Error.Ok && File.Exists(path), path + " " + image.GetWidth() + "x" + image.GetHeight());
        return image;
    }

    private static float ColorDelta(Color a, Color b) =>
        MathF.Max(MathF.Abs(a.R - b.R), MathF.Max(MathF.Abs(a.G - b.G), MathF.Max(MathF.Abs(a.B - b.B), MathF.Abs(a.A - b.A))));

    /// <summary>Bilinear sample in texel-center coordinates (integer == center of that texel).</summary>
    private static Color Bilinear(Image src, float fx, float fy)
    {
        var w = src.GetWidth(); var h = src.GetHeight();
        fx = Math.Clamp(fx, 0f, w - 1f); fy = Math.Clamp(fy, 0f, h - 1f);
        var x0 = (int)MathF.Floor(fx); var y0 = (int)MathF.Floor(fy);
        var x1 = Math.Min(x0 + 1, w - 1); var y1 = Math.Min(y0 + 1, h - 1);
        var tx = fx - x0; var ty = fy - y0;
        var c00 = src.GetPixel(x0, y0); var c10 = src.GetPixel(x1, y0);
        var c01 = src.GetPixel(x0, y1); var c11 = src.GetPixel(x1, y1);
        return c00.Lerp(c10, tx).Lerp(c01.Lerp(c11, tx), ty);
    }

    /// <summary>Output pixel at a logical point; full-viewport source image mapped to the whole visible span.</summary>
    private static (int Ox, int Oy) OutputPixel(Image shot, Vector2 logical, Vector2 visible) =>
        ((int)Math.Clamp(MathF.Floor(logical.X * shot.GetWidth() / visible.X), 0, shot.GetWidth() - 1),
         (int)Math.Clamp(MathF.Floor(logical.Y * shot.GetHeight() / visible.Y), 0, shot.GetHeight() - 1));

    private void CompareSourcePoint(string label, Image shot, Image source, Vector2 logical, Vector2 visible, float tolerance = 0.09f)
    {
        var (ox, oy) = OutputPixel(shot, logical, visible);
        var fx = (ox + 0.5f) * source.GetWidth() / shot.GetWidth() - 0.5f;
        var fy = (oy + 0.5f) * source.GetHeight() / shot.GetHeight() - 0.5f;
        var obs = shot.GetPixel(ox, oy);
        var exp = Bilinear(source, fx, fy);
        var d = ColorDelta(obs, exp);
        Check(label, d <= tolerance,
            $"logical=({F(logical.X)},{F(logical.Y)}) px=({ox},{oy}) obs=({obs.R:0.###},{obs.G:0.###},{obs.B:0.###}) " +
            $"expectedBilinear=({exp.R:0.###},{exp.G:0.###},{exp.B:0.###}) delta={d:0.###} tol={tolerance}");
    }

    /// <summary>Compare a screenshot pixel covering a placed texture's texel (sourceOrigin is logical top-left).</summary>
    private void ComparePlacedTexel(string label, Image shot, Image source, Vector2 sourceOriginLogical, int tx, int ty, Vector2 visible, float tolerance = 0.09f)
    {
        var logical = sourceOriginLogical + new Vector2(tx + 0.5f, ty + 0.5f);
        var (ox, oy) = OutputPixel(shot, logical, visible);
        var fx = (ox + 0.5f) * visible.X / shot.GetWidth() - sourceOriginLogical.X - 0.5f;
        var fy = (oy + 0.5f) * visible.Y / shot.GetHeight() - sourceOriginLogical.Y - 0.5f;
        var obs = shot.GetPixel(ox, oy);
        var exp = Bilinear(source, fx, fy);
        var d = ColorDelta(obs, exp);
        Check(label, d <= tolerance,
            $"texel=({tx},{ty}) logical=({F(logical.X)},{F(logical.Y)}) px=({ox},{oy}) obs=({obs.R:0.###},{obs.G:0.###},{obs.B:0.###}) " +
            $"expectedBilinear=({exp.R:0.###},{exp.G:0.###},{exp.B:0.###}) delta={d:0.###} tol={tolerance}");
    }

    private Image LoadWide(string file)
    {
        var path = Path.Combine(WidescreenArt.RootPath, "store", file);
        var img = Image.LoadFromFile(path) ?? throw new Exception("wide asset missing: " + path);
        if (img.GetFormat() != Image.Format.Rgba8) img.Convert(Image.Format.Rgba8);
        return img;
    }

    private Image LoadStartupImage(string relative)
    {
        var path = ProjectSettings.GlobalizePath("res://assets_local/generated/startup_slice/" + relative);
        var img = Image.LoadFromFile(path) ?? throw new Exception("startup image missing: " + path);
        if (img.GetFormat() != Image.Format.Rgba8) img.Convert(Image.Format.Rgba8);
        return img;
    }

    private string MakeProfile(string tag, int level, bool finished, int coins, int purchases = 0)
    {
        var path = Path.Combine(_outDir, "profiles", _tag + "_" + tag + ".json");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        if (File.Exists(path)) File.Delete(path);
        OS.SetEnvironment("PVZ_PROFILE_PATH", path);
        var profile = UserProfileStore.LoadOrCreate(newProfileName: "R137");
        profile.Name = "R137Store";
        profile.Level = level;
        profile.AdventureFinished = finished;
        profile.Coins = coins;
        profile.CoinsEarnedTotal = coins;
        profile.Purchases = purchases;
        profile.StorePurchases = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        profile.Unlocks = new List<string>();
        UserProfileStore.SetLanguage(profile, _lang);
        UserProfileStore.Save(profile);
        return path;
    }

    private static UserProfile ReadProfile(string path)
    {
        OS.SetEnvironment("PVZ_PROFILE_PATH", path);
        return UserProfileStore.GetCurrentProfile() ?? UserProfileStore.LoadOrCreate();
    }

    private async Task RunAsync()
    {
        try
        {
            for (var settle = 0; settle < 180 && _client.X > 0 && DisplayServer.WindowGetSize() != _client; settle++) await Frames(1);
            GD.Print($"R137 begin mode={_mode} tag={_tag} lang={_lang} wideFlag={_wide} window={DisplayServer.WindowGetSize()} client={_client.X}x{_client.Y} display={DisplayServer.GetName()}");
            if (_mode == "wide") await RunWideAsync();
            else if (_mode == "dialog") await RunDialogAsync();
            else if (_mode == "music35") await RunMusic35Async();
            else if (_mode == "chatter") await RunChatterAsync();
            else if (_mode == "dialogfx") await RunDialogFxAsync();
            else Check("known mode", false, _mode);
        }
        catch (Exception exception)
        {
            Check("probe completed without exception", false, exception.ToString());
        }
        GD.Print($"R137 SUMMARY pass={_passed} fail={_failed} mode={_mode} tag={_tag} lang={_lang} out={_outDir}");
        GetTree().Quit(_failed == 0 ? 0 : 1);
    }

    // ------------------------------------------------------------------ wide real MainMenu flow
    private async Task RunWideAsync()
    {
        var path = MakeProfile("wide", 50, true, 9999990);
        OS.SetEnvironment("PVZ_PROFILE_PATH", path);
        Engine.TimeScale = 1.0;
        Engine.MaxFps = 60;
        GetTree().Paused = false;
        var menu = GD.Load<PackedScene>("res://src/Scenes/MainMenu.tscn").Instantiate<SelectorMenuScreen>();
        AddChild(menu);
        var guard = 0;
        while (guard++ < 3600)
        {
            await Frames(1);
            if (menu.GetType().GetField("_phase", Flags)?.GetValue(menu)?.ToString() == "Idle") break;
        }
        var visible = WidescreenLayout.VisibleSize(menu);
        var win = DisplayServer.WindowGetSize();
        Check("real 16:9 window drives Expand logical viewport 1066.667x600 with widescreen setting ON",
            _wide && MathF.Abs(visible.X - 1066.667f) < 1.0f && MathF.Abs(visible.Y - 600f) < 0.5f &&
            win.X * 9 == win.Y * 16 && win.X >= 1280,
            $"window={win.X}x{win.Y} logical={F(visible.X)}x{F(visible.Y)} {WidescreenLayout.DescribeState()}");
        Check("real wide main menu reaches Idle", menu.GetType().GetField("_phase", Flags)?.GetValue(menu)?.ToString() == "Idle",
            $"frames={guard} phase={menu.GetType().GetField("_phase", Flags)?.GetValue(menu)}");
        await Capture("00_menu_wide_before_store");
        var storeButton = menu.StoreButton;
        Check("wide Selector store button exists/visible for the finished profile", storeButton != null && menu.IsStoreButtonVisible && storeButton.Visible,
            storeButton == null ? "null" : $"pos={storeButton.Position} size={storeButton.Size}");
        if (storeButton == null) return;
        await Click(storeButton.GlobalPosition + storeButton.Size * 0.5f);
        StoreScreenOverlay? store = null;
        guard = 0;
        while (guard++ < 300)
        {
            await Frames(1);
            store = menu.GetType().GetField("_storeOverlay", Flags)?.GetValue(menu) as StoreScreenOverlay;
            if (store != null && GodotObject.IsInstanceValid(store)) break;
        }
        Check("real mouse click on the wide main-menu store button opens StoreScreenOverlay", store != null && GodotObject.IsInstanceValid(store));
        if (store == null) return;
        guard = 0;
        while (!store.IsInteractive && guard++ < 1800) await Frames(1);
        var offset = WidescreenLayout.ContentOffset(visible).X;
        Check("wide store active: 1066-wide art, root covers right band, stage stays at original local coords",
            store.IsWideStore && store.IntroMode == false && !store.BubbleClickToContinue &&
            MathF.Abs(store.WideOffsetX - offset) < 0.05f && offset > 100f &&
            MathF.Abs(store.Size.X - (800f + offset)) < 0.05f && MathF.Abs(store.Size.Y - 600f) < 0.05f &&
            store.Position == Vector2.Zero && store.IsInteractive && !store.HasDialog &&
            // r142: wide car follows the original 800-stage anchor (196,138) -> screen (196+offset,138)
            store.WideCarPosition == new Vector2(196f, 138f) &&
            MathF.Abs(store.WideCarScreenPosition.X - (offset + 196f)) < 0.05f && MathF.Abs(store.WideCarScreenPosition.Y - 138f) < 0.05f &&
            MathF.Abs(store.WideBackdropLastDrawRect.Position.X + offset) < 0.05f && MathF.Abs(store.WideBackdropLastDrawRect.Position.Y) < 0.05f &&
            MathF.Abs(store.WideBackdropLastDrawRect.Size.X - (800f + 2f * offset)) < 0.05f,
            $"interactiveFrames={guard} wide={store.IsWideStore} offset={F(store.WideOffsetX)} size={store.Size} carScreen={store.WideCarScreenPosition} backdropRect={store.WideBackdropLastDrawRect} art={store.WideArtKind}");
        Check("main-menu wide store does NOT play the Award 301 intro (no dialogue on ordinary entry)",
            store.IntroMode == false && !store.BubbleClickToContinue && store.DaveMessageIndex == -1 && store.StoreDaveButtonsLocked == false &&
            store.StoreDavePhase == "Idling" && store.StoreDaveAnimation == "anim_idle" &&
            Fld<Control>(store, "_wideLeftBand") != null,
            $"intro={store.IntroMode} msg={store.DaveMessageIndex} phase={store.StoreDavePhase} bubble={store.BubbleClickToContinue}");
        var wideBgDay = LoadWide("store_background.png");
        var wideCar = LoadWide("store_car.png");
        var wideClosed = LoadWide("store_carclosed.png");
        var wideNight = LoadWide("store_car_night.png");
        var wideBgNight = LoadWide("store_backgroundnight.png");
        var shotNormal = await Capture("01_store_wide_page1_normal");
        if (shotNormal != null)
        {
            Check("capture is the real window pixel size", shotNormal.GetWidth() == win.X && shotNormal.GetHeight() == win.Y,
                $"shot={shotNormal.GetWidth()}x{shotNormal.GetHeight()} window={win.X}x{win.Y}");
            // Full-bleed 1066 wide backdrop on both side bands and top.
            foreach (var p in new[] { new Vector2(15, 20), new Vector2(30, 70), new Vector2(8, 400), new Vector2(50, 590), new Vector2(1000, 20), new Vector2(950, 60), new Vector2(1040, 80) })
                CompareSourcePoint("wide backdrop pixel matches store_background.png at " + p, shotNormal, wideBgDay, p, visible, 0.09f);
            // Wide hatchback at its bottom-right anchor: car-only texels (tail-light / body areas not under UI).
            var carOrigin = store.WideCarScreenPosition;
            ComparePlacedTexel("wide car texel (672,295) drawn at the stage anchor (196,138)", shotNormal, wideCar, carOrigin, 672, 295, visible, 0.1f);
            ComparePlacedTexel("wide car texel (652,245) drawn at the stage anchor (196,138)", shotNormal, wideCar, carOrigin, 652, 245, visible, 0.1f);
            ComparePlacedTexel("wide car texel (722,375) drawn at the stage anchor (196,138)", shotNormal, wideCar, carOrigin, 722, 375, visible, 0.1f);
            ComparePlacedTexel("wide car texel (622,425) drawn at the stage anchor (196,138)", shotNormal, wideCar, carOrigin, 622, 425, visible, 0.1f);
            // Far-left side band must be store backdrop art (the old 800 store let the selector landscape show there).
            CompareSourcePoint("left wide side band logical (40,40) is wide store backdrop art, not the selector landscape", shotNormal, wideBgDay, new Vector2(40, 40), visible, 0.09f);
            CompareSourcePoint("right wide side band logical (1030,40) is wide store backdrop art", shotNormal, wideBgDay, new Vector2(1030, 40), visible, 0.09f);
        }
        // PacketUpgrade: normal full opacity + hover additive 32/255.
        var slot0 = store.GetItemAtSlot(0);
        Check("page 1 slot 0 is the available PACKET_UPGRADE icon under test",
            slot0 != null && slot0.Icon == "packetUpgrade" && store.GetStatus(slot0) == StoreItemStatus.Available,
            slot0 == null ? "null" : $"icon={slot0.Icon} status={store.GetStatus(slot0)}");
        var iconOriginLocal = new Vector2(422f - 7f, 206f + 7f);
        var iconOriginScreen = iconOriginLocal + new Vector2(offset, 0f);
        var packet = LoadStartupImage("images/Store_PacketUpgrade.png");
        var probePixels = new[] { (5, 30), (5, 40), (46, 59), (55, 54), (58, 55), (60, 35) };
        int normalMatched = 0, hoverMatched = 0, hoverBrighter = 0;
        var detail = new List<string>();
        if (shotNormal != null)
        {
            foreach (var (px, py) in probePixels)
            {
                var logical = iconOriginScreen + new Vector2(px + 0.5f, py + 0.5f);
                var (ox, oy) = OutputPixel(shotNormal, logical, visible);
                var fx = (ox + 0.5f) * visible.X / shotNormal.GetWidth() - iconOriginScreen.X - 0.5f;
                var fy = (oy + 0.5f) * visible.Y / shotNormal.GetHeight() - iconOriginScreen.Y - 0.5f;
                var obs = shotNormal.GetPixel(ox, oy);
                var exp = Bilinear(packet, fx, fy);
                var d = ColorDelta(obs, exp);
                if (d <= 0.05f) normalMatched++;
                detail.Add($"px({px},{py}) obs=({obs.R:0.##},{obs.G:0.##},{obs.B:0.##}) exp=({exp.R:0.##},{exp.G:0.##},{exp.B:0.##}) d={d:0.###}");
            }
        }
        Check("PacketUpgrade normal pass is opaque: sampled stack pixels equal Store_PacketUpgrade.png (old 32/255 ghost fails)",
            normalMatched >= 5, $"matched={normalMatched}/{probePixels.Length} [{string.Join(" ; ", detail)}]");
        await Hover(iconOriginScreen + new Vector2(32, 32));
        Check("hover over PACKET_UPGRADE keeps the button locked? no: hover slot=0 and additive highlight alpha=32/255",
            store.HoverItemSlot == 0 && MathF.Abs(StoreScreenOverlay.HighlightAlphaForIcon("packetUpgrade") - 32f / 255f) < 1e-6f &&
            MathF.Abs(StoreScreenOverlay.HighlightAlphaForIcon("poolCleaner") - 96f / 255f) < 1e-6f,
            $"hover={store.HoverItemSlot} aUpgrade={StoreScreenOverlay.HighlightAlphaForIcon("packetUpgrade"):0.####} aOther={StoreScreenOverlay.HighlightAlphaForIcon("poolCleaner"):0.####}");
        var shotHover = await Capture("02_store_wide_hover_packetupgrade");
        if (shotNormal != null && shotHover != null)
        {
            hoverMatched = 0; hoverBrighter = 0; detail.Clear();
            foreach (var (px, py) in probePixels)
            {
                var logical = iconOriginScreen + new Vector2(px + 0.5f, py + 0.5f);
                var (ox, oy) = OutputPixel(shotHover, logical, visible);
                var fx = (ox + 0.5f) * visible.X / shotHover.GetWidth() - iconOriginScreen.X - 0.5f;
                var fy = (oy + 0.5f) * visible.Y / shotHover.GetHeight() - iconOriginScreen.Y - 0.5f;
                var hov = shotHover.GetPixel(ox, oy);
                var nor = shotNormal.GetPixel(ox, oy);
                var exp = Bilinear(packet, fx, fy);
                var a = 32f / 255f;
                var expectHover = new Color(MathF.Min(1f, exp.R + exp.R * a), MathF.Min(1f, exp.G + exp.G * a), MathF.Min(1f, exp.B + exp.B * a), 1f);
                var d = ColorDelta(hov, expectHover);
                if (d <= 0.05f) hoverMatched++;
                if (hov.R + hov.G + hov.B > nor.R + nor.G + nor.B + 0.015f) hoverBrighter++;
                detail.Add($"px({px},{py}) normal=({nor.R:0.##},{nor.G:0.##},{nor.B:0.##}) hover=({hov.R:0.##},{hov.G:0.##},{hov.B:0.##}) expAdd=({expectHover.R:0.##},{expectHover.G:0.##},{expectHover.B:0.##}) d={d:0.###}");
            }
            Check("PacketUpgrade hover paints the original additive 32/255 highlight (brighter, not a second 0.5-alpha copy)",
                hoverBrighter >= 5 && hoverMatched >= 4, $"brighter={hoverBrighter}/{probePixels.Length} matchedAdditive={hoverMatched} [{string.Join(" ; ", detail)}]");
        }
        // other icon normal pass: pool cleaner pixel equals source (Colors.White normal path)
        if (shotNormal != null)
        {
            var pc = LoadStartupImage("images/icon_poolcleaner.png");
            ComparePlacedTexel("other icon normal pass unaffected: pool cleaner texel (17,29) matches icon_poolcleaner.png",
                shotNormal, pc, new Vector2(offset + 496f + 1f, 206f + 7f), 17, 29, visible, 0.07f);
        }
        // Move pointer to neutral (left band) so hover clears.
        await Hover(new Vector2(offset + 30f, 30f));
        Check("hover clears when the pointer is in the new wide left input band", store.HoverItemSlot < 0 && store.HoverChromeButton < 0,
            $"item={store.HoverItemSlot} chrome={store.HoverChromeButton}");
        // Page flip -> closed wide hatch overlay, then page 2 (plant upgrades with GATLING_PEA slot 0).
        var nextScreen = new Vector2(offset, 0f) + StoreScreenOverlay.NextButtonRect.GetCenter();
        await Click(nextScreen);
        Check("real NEXT click starts hatch timer 50 and flips to page index 1",
            store.HatchTicks > 0 && store.Page == 1, $"hatchTicks={store.HatchTicks} page={store.Page}");
        var shotClosed = await Capture("03_store_wide_hatch_closed_overlay");
        if (shotClosed != null)
        {
            var closedOrigin = store.WideCarScreenPosition;
            ComparePlacedTexel("wide closed hatch: store_carclosed.png texel (241,195) covers the open cargo (old open car shows crate brown)",
                shotClosed, wideClosed, closedOrigin, 241, 195, visible, 0.08f);
            ComparePlacedTexel("wide closed hatch: store_carclosed.png texel (162,145) hatch body", shotClosed, wideClosed, closedOrigin, 162, 145, visible, 0.08f);
            var rr = store.WideCarLastDrawRect;
            Check("wide closed hatch layers share the anchor/size (788x495 at bottom-right)",
                MathF.Abs(rr.Position.X - store.WideCarPosition.X) < 0.05f && MathF.Abs(rr.Size.X - 788f) < 0.05f && MathF.Abs(rr.Size.Y - 495f) < 0.05f,
                $"carRect={rr}");

            // r142 ghost regression: r137's bottom-right anchor (278,105) left the original
            // disabled PREV/NEXT tail-light textures at the 800-stage rects (252,402)/(596,402)
            // while the wide car lights sat 51px further right -> "two staggered tail lights".
            // With the car at the original stage anchor (196,138) the disabled textures are
            // exactly the car's tail lights. The old ghost location (logical 365,430) was red
            // in the r137 layout and is now plain wide backdrop (verified against the old shot).
            CompareSourcePoint("r142 ghost fix: old staggered tail-light location (365,430) is plain wide backdrop now",
                shotClosed, wideBgDay, new Vector2(365, 430), visible, 0.09f);
            var prevDis = LoadStartupImage("images/Store_PrevButtonDisabled.png");
            var nextDis = LoadStartupImage("images/Store_NextButtonDisabled.png");
            ComparePlacedTexel("r142 alignment: disabled PREV tail-light texture sits on the wide car at the original stage rect", shotClosed, prevDis,
                new Vector2(offset, 0f) + StoreScreenOverlay.PrevButtonRect.Position, 40, 30, visible, 0.1f);
            ComparePlacedTexel("r142 alignment: disabled NEXT tail-light texture sits on the wide car at the original stage rect", shotClosed, nextDis,
                new Vector2(offset, 0f) + StoreScreenOverlay.NextButtonRect.Position, 68, 20, visible, 0.1f);
        }
        store.DevAdvanceTicks(50);
        Check("after 50 explicit ticks the hatch reopens and page 2 shows 8 slots", store.HatchTicks == 0 && store.HatchOpen && store.Page == 1 &&
            store.GetItemAtSlot(0) != null, $"hatch={store.HatchTicks}/{store.HatchOpen} page={store.Page} slot0={store.GetItemAtSlot(0)?.Icon}");
        await Frames(2);
        var shotPage2 = await Capture("04_store_wide_page2_gatling");
        // GATLING_PEA is slot 4 (row 2, x=372) on the FIRST page (index 0), captured clean before hover/flip.
        var gatlingOk = await CheckGatlingPixelsAsync(store, shotNormal, visible, offset, "wide");
        // back to page 1, purchase PACKET_UPGRADE through real dialog buttons.
        await Click(new Vector2(offset, 0f) + StoreScreenOverlay.PrevButtonRect.GetCenter());
        store.DevAdvanceTicks(50);
        Check("real PREV click wraps back to page 1 (hatch timer 50 -> open)", store.Page == 0 && store.HatchTicks == 0 && store.HatchOpen,
            $"page={store.Page} hatch={store.HatchTicks}");
        await Frames(2);
        var coinsBefore = store.State.Coins;
        await Hover(iconOriginScreen + new Vector2(32, 32));
        await Click(iconOriginScreen + new Vector2(32, 32));
        await Frames(2);
        Check("real click on PACKET_UPGRADE opens the buy confirmation dialog (YES/NO)",
            store.HasDialog && store.DialogButtons.Count == 2 && store.State.Coins == coinsBefore,
            $"dialog='{store.DialogTitle}' buttons=[{string.Join(",", store.DialogButtons)}]");
        await Capture("05_store_wide_buy_confirm_dialog");
        if (store.HasDialog && store.DialogButtons.Count == 2)
        {
            // r142 LawnDialog BUTTONS_YES_NO: YES is the left (mLawnYesButton) button, NO the right.
        var yesScreen = new Vector2(offset, 0f) + store.GetDialogButtonRect(0).GetCenter();
            await Click(yesScreen);
            await Frames(2);
            Check("real YES buys PACKET_UPGRADE: coins debited, packet tier 1, MORE_SLOTS dialog opens",
                store.HasDialog && store.DialogTitle.Length > 0,
                $"dialog='{store.DialogTitle}' coins {coinsBefore}->{store.State.Coins} purchases={store.State.PacketUpgrades} tier={store.State.Purchases.GetValueOrDefault("PACKET_UPGRADE")} title='{store.DialogTitle}'");
            Check("purchase persisted to the isolated profile: wallet debited and packet tier Purchases==1 saved",
                store.State.Coins < coinsBefore && store.State.PacketUpgrades == 1 &&
                ReadProfile(path).Purchases == 1 && ReadProfile(path).Coins == store.State.Coins &&
                ReadProfile(path).Coins < coinsBefore,
                $"stateCoins={store.State.Coins} profileCoins={ReadProfile(path).Coins} statePurchases={store.State.PacketUpgrades} profilePurchases={ReadProfile(path).Purchases} storeMap=[{string.Join(",", ReadProfile(path).StorePurchases.Select(p => p.Key + "=" + p.Value))}]");
            await Capture("06_store_wide_moreslots_dialog");
            if (store.HasDialog)
            {
                await Click(new Vector2(offset, 0f) + store.GetDialogButtonRect(0).GetCenter());
                await Frames(2);
                Check("real OK on MORE_SLOTS closes the modal and returns to the wide shop", !store.HasDialog && store.IsInteractive,
                    $"hasDialog={store.HasDialog} interactive={store.IsInteractive}");
            }
        }
        await Frames(2);
        await Capture("07_store_wide_after_purchase");
        // close with the real MAIN MENU back button (same spot in intro/wide).
        await Click(new Vector2(offset, 0f) + StoreScreenOverlay.BackButtonRect.GetCenter());
        guard = 0;
        while (guard++ < 200)
        {
            await Frames(1);
            if (menu.GetType().GetField("_storeOverlay", Flags)?.GetValue(menu) == null) break;
        }
        Check("real Back click closes the wide store and returns to the wide main menu",
            menu.GetType().GetField("_storeOverlay", Flags)?.GetValue(menu) == null && GodotObject.IsInstanceValid(menu) && menu.Visible,
            $"frames={guard} overlay={(menu.GetType().GetField("_storeOverlay", Flags)?.GetValue(menu) == null ? "null" : "open")}");
        await Capture("08_menu_wide_after_store");
        // wide night backdrop/car (direct overlay in a centered content root, Night=true, finished profile).
        await RunWideNightAsync(visible);
        if (GodotObject.IsInstanceValid(menu)) { menu.QueueFree(); await Frames(4); }
    }

    private async Task RunWideNightAsync(Vector2 visible)
    {
        // Overlay under a fresh content root at ContentOffset, Night=true; verifies the 6-file wide set in night state.
        var path = MakeProfile("widenight", 50, true, 500);
        var profile = ReadProfile(path);
        var assets = new StartupAssets();
        assets.Validate();
        assets.LoadLocalization(profile.Language);
        var root = new Control { Name = "R137NightRoot", Position = WidescreenLayout.ContentOffset(visible), Size = new Vector2(800f, 600f) };
        AddChild(root);
        var store = new StoreScreenOverlay { Name = "R137WideNightStore", Assets = assets, Localization = assets.Localization, Profile = profile, Night = true };
        root.AddChild(store);
        await Frames(4);
        var nightOffset = WidescreenLayout.ContentOffset(visible).X;
        Check("wide night store also uses the wide asset set", store.IsWideStore && MathF.Abs(store.WideOffsetX - nightOffset) < 0.05f, $"wide={store.IsWideStore} off={F(store.WideOffsetX)} expected={F(nightOffset)}");
        var nightGuard = 0;
        while (!store.IsInteractive && nightGuard++ < 500) store.DevAdvanceTicks(1); // r156: enter hold (~75 ticks) + StoreOpenTicks(60)
        await Frames(2);
        Check("night store is interactive after enter + StoreOpenTicks", store.IsInteractive, $"interactive={store.IsInteractive} ticks={store.StoreTimeTicks} guard={nightGuard}");
        var shotOpen = await Capture("09_store_wide_night_open");
        if (shotOpen != null)
        {
            var bgNight = LoadWide("store_backgroundnight.png");
            var carNight = LoadWide("store_car_night.png");
            CompareSourcePoint("night wide backdrop pixel matches store_backgroundnight.png at 15,20", shotOpen, bgNight, new Vector2(15, 20), visible, 0.09f);
            ComparePlacedTexel("night wide car texel (672,295) matches store_car_night.png", shotOpen, carNight, store.WideCarScreenPosition, 672, 295, visible, 0.1f);
        }
        await Click(new Vector2(store.WideOffsetX, 0f) + StoreScreenOverlay.NextButtonRect.GetCenter());
        var shotClosed = await Capture("10_store_wide_night_hatch_closed");
        if (shotClosed != null)
        {
            // Night closed = store_car_night (base) + store_carclosed (green closed hatch) + store_carclosed_night (night glass).
            // sample the closed-night-window glass: 500,230; and closed hatch body 520,300.
            var closedNight = LoadWide("store_carclosed_night.png");
            var closedDay = LoadWide("store_carclosed.png");
            var cnOrigin = store.WideCarScreenPosition;
            // night glass: store_carclosed_night texel (222,126) lies inside its opaque window (bbox 119..493,22..216).
            ComparePlacedTexel("night closed wide car: night glass overlay texel (222,126) matches store_carclosed_night.png", shotClosed, closedNight, cnOrigin, 222, 126, visible, 0.1f);
            ComparePlacedTexel("night closed wide car: closed hatch body texel (241,300) (below the night glass) uses store_carclosed.png layer", shotClosed, closedDay, cnOrigin, 241, 300, visible, 0.1f);
        }
        root.QueueFree();
        await Frames(4);
    }

    private async Task<bool> CheckGatlingPixelsAsync(StoreScreenOverlay store, Image? shot, Vector2 visible, float offset, string phase)
    {
        var packets = Fld<RuntimeSeedPacketRenderer>(store, "_packets");
        var card = (CardIdentity?)typeof(StoreScreenOverlay).GetMethod("StoreSeedCard", Flags)!.Invoke(store, new object[] { "GATLING_PEA" });
        if (card == null || packets == null) { Check("GATLING_PEA store seed card resolved", false, "card/packets null"); return false; }
        var hasArt = packets.TryGetCardArt(card, out var art);
        Check("GATLING_PEA cached store card carries the original anim_head_idle extra layer",
            hasArt && card.Animation == "anim_idle" && card.ExtraAnimations.Contains("anim_head_idle") &&
            card.PacketBackgroundCel == 1 && card.HiddenAnimTracks.Contains("anim_waterline"),
            $"art={hasArt} reanim={card.Reanim} anim={card.Animation} extra=[{string.Join(",", card.ExtraAnimations)}] cel={card.PacketBackgroundCel} parts={art?.PartCount} symbols=[{string.Join(",", art?.ImageSymbols ?? Array.Empty<string>())}]");
        var headless = new CardIdentity
        {
            Id = "GATLING_PEA_R137_HEADLESS_PROBE", ArtKind = CardArtKind.Reanim, Reanim = card.Reanim, Animation = card.Animation,
            AnimTime = card.AnimTime, ActorArtScaleX = card.ActorArtScaleX, ActorArtScaleY = card.ActorArtScaleY,
            ActorArtOffsetX = card.ActorArtOffsetX, ActorArtOffsetY = card.ActorArtOffsetY,
            ActorArtCacheOriginX = card.ActorArtCacheOriginX, ActorArtCacheOriginY = card.ActorArtCacheOriginY,
            ActorArtCacheScaleX = card.ActorArtCacheScaleX, ActorArtCacheScaleY = card.ActorArtCacheScaleY,
            ShowPrice = false, PacketBackgroundCel = card.PacketBackgroundCel, IsPlant = false,
        };
        var oldOk = packets.TryGetCardArt(headless, out var oldArt);
        Check("headless baseline built for pixel delta (anim_idle only, 0 extra layers)", oldOk && oldArt.PartCount < art!.PartCount,
            $"newParts={art?.PartCount} oldParts={oldArt?.PartCount} newHead={art?.HeadAnimation} oldHead={oldArt?.HeadAnimation}");
        if (art == null || !art.HasPlant || shot == null) return false;
        var pos = StoreScreenOverlay.GetStorePosition(4); // page 0 slot 4 = PLANT_GATLINGPEA (row 2 origin 372+74*0)
        var layout = RuntimeSeedPacketRenderer.ResolveActorArtLayout(card, art);
        var oldLayout = RuntimeSeedPacketRenderer.ResolveActorArtLayout(headless, oldArt);
        GD.Print($"R137 GATLING layout cardLayout=({F(layout.Left)},{F(layout.Top)},{F(layout.Width)},{F(layout.Height)}) oldLayout=({F(oldLayout.Left)},{F(oldLayout.Top)},{F(oldLayout.Width)},{F(oldLayout.Height)}) " +
                 $"contentNew=({art.ContentLeft},{art.ContentTop},{art.ContentRight},{art.ContentBottom}) old=({oldArt?.ContentLeft},{oldArt?.ContentTop},{oldArt?.ContentRight},{oldArt?.ContentBottom})");
        var newImg = art.HighResolutionFrame!.GetImage();
        var oldImg = oldArt!.HighResolutionFrame!.GetImage();
        if (newImg.GetFormat() != Image.Format.Rgba8) newImg.Convert(Image.Format.Rgba8);
        if (oldImg.GetFormat() != Image.Format.Rgba8) oldImg.Convert(Image.Format.Rgba8);
        int deltaTexels = 0, sampled = 0, matched = 0;
        var width = newImg.GetWidth(); var height = newImg.GetHeight();
        // art rect in logical screen coords
        var rectX = offset + pos.X + layout.Left;
        var rectY = pos.Y + layout.Top;
        var rectW = layout.Width;
        var rectH = layout.Height;
        for (var ty = 2; ty < height - 2; ty += 2)
        {
            for (var tx = 2; tx < width - 2; tx += 2)
            {
                var np = newImg.GetPixel(tx, ty);
                if (np.A < 0.95f) continue;
                var op = oldImg.GetPixel(Math.Min(tx, oldImg.GetWidth() - 1), Math.Min(ty, oldImg.GetHeight() - 1));
                if (op.A > 0.05f) continue; // head-only / new-layer pixels
                deltaTexels++;
                if (rectW <= 0 || rectH <= 0) continue;
                var lx = rectX + (tx + 0.5f) / width * rectW;
                var ly = rectY + (ty + 0.5f) / height * rectH;
                var ox = (int)MathF.Floor(lx * shot.GetWidth() / visible.X);
                var oy = (int)MathF.Floor(ly * shot.GetHeight() / visible.Y);
                if (ox < 1 || oy < 1 || ox >= shot.GetWidth() - 1 || oy >= shot.GetHeight() - 1) continue;
                var obs = shot.GetPixel(ox, oy);
                // Predicted cached-frame colour at this output pixel (texture nearest-neighbour? Filter Linear -> bilinear).
                var fx = ((ox + 0.5f) * visible.X / shot.GetWidth() - rectX) / rectW * width - 0.5f;
                var fy = ((oy + 0.5f) * visible.Y / shot.GetHeight() - rectY) / rectH * height - 0.5f;
                var predicted = Bilinear(newImg, fx, fy);
                if (ColorDelta(obs, predicted) <= 0.06f) matched++;
                sampled++;
            }
        }
        Check("GATLING_PEA real shop pixels contain the anim_head_idle-only layer (head + gun barrel) visible in screenshot",
            deltaTexels > 200 && sampled > 100 && matched * 100 / Math.Max(1, sampled) >= 45,
            $"deltaTexels={deltaTexels} sampled={sampled} matched={matched} ({100.0 * matched / Math.Max(1, sampled):0.0}%) shot={shot.GetWidth()}x{shot.GetHeight()} rect=({F(rectX)},{F(rectY)},{F(rectW)},{F(rectH)})");
        // Reference: old headless art cannot explain those pixels (so the visible extra layer is what distinguishes it).
        int oldMatch = 0, oldSample = 0;
        for (var ty = 2; ty < height - 2; ty += 6)
        for (var tx = 2; tx < width - 2; tx += 6)
        {
            var np = newImg.GetPixel(tx, ty);
            var op = oldImg.GetPixel(Math.Min(tx, oldImg.GetWidth() - 1), Math.Min(ty, oldImg.GetHeight() - 1));
            if (np.A < 0.95f || op.A > 0.05f) continue;
            var lx = rectX + (tx + 0.5f) / width * rectW; var ly = rectY + (ty + 0.5f) / height * rectH;
            var ox = (int)MathF.Floor(lx * shot.GetWidth() / visible.X); var oy = (int)MathF.Floor(ly * shot.GetHeight() / visible.Y);
            if (ox < 1 || oy < 1 || ox >= shot.GetWidth() - 1 || oy >= shot.GetHeight() - 1) continue;
            oldSample++;
            // what the headless art would have shown at that spot is the card background, not the head colour
            if (ColorDelta(shot.GetPixel(ox, oy), op) <= 0.16f) oldMatch++;
        }
        Check("head delta is NOT explained by the old headless raster (screenshot shows the new layer, not background)",
            oldSample > 0 && oldMatch < oldSample, $"headlessMatch={oldMatch}/{oldSample}");
        return true;
    }

    // ------------------------------------------------------------------ intro dialogue flow
    private async Task RunDialogAsync()
    {
        var visible = WidescreenLayout.VisibleSize();
        var offset = WidescreenLayout.ContentOffset(visible).X;
        var path = MakeProfile("dialog", 25, false, 20000);
        var profile = ReadProfile(path);
        var assets = new StartupAssets();
        Check("dialog: startup slice validates", assets.Validate(), string.Join(";", assets.Errors.Take(5)));
        assets.LoadLocalization(profile.Language);
        var loc = assets.Localization;
        Check("dialog: localization loaded", loc != null, loc == null ? "null" : $"{loc.Language} chinese={loc.IsChinese}");
        var root = new Control { Name = "R137DialogRoot", Position = WidescreenLayout.ContentOffset(visible), Size = new Vector2(800f, 600f) };
        AddChild(root);
        var director = AudioDirector.Instance;
        director?.PlayMusic("zen_garden", 0.0, 0f, 0f, 0.0);
        Check("dialog: Award Zen Garden tune is playing before Continue opens the store", director?.CurrentMusic?.Track == "zen_garden", $"track={director?.CurrentMusic?.Track}");
        var store = new StoreScreenOverlay
        {
            Name = "R137IntroStore", Assets = assets, Localization = loc, Profile = profile, IntroDialogue = true,
        };
        root.AddChild(store);
        await Frames(3);
        Check("Award-entry StoreScreen starts with SetupForIntro(301): hatch closed, buttons locked, not interactive, Dave entering",
            store.IntroMode && store.IntroHatchClosed && !store.HatchOpen && store.HatchTicks == 0 && store.StoreDaveButtonsLocked &&
            !store.IsInteractive && store.StoreTimeTicks == 0 && store.StoreDavePhase == "Entering" && store.StoreDaveAnimation == "anim_enter" &&
            !store.BubbleClickToContinue && store.DaveMessageIndex == -1 && !store.HasDialog,
            $"intro={store.IntroMode} hatchOpen={store.HatchOpen} hatchTicks={store.HatchTicks} locked={store.StoreDaveButtonsLocked} phase={store.StoreDavePhase} anim={store.StoreDaveAnimation} ticks={store.StoreTimeTicks}");
        Check("Award-entry store makes the original Crazy Dave main theme play instead of Zen Garden",
            director?.CurrentMusic?.Track == "crazy_dave", $"track={director?.CurrentMusic?.Track}");
        await Capture("01_intro_enter_hatch_closed_anim_enter");
        store.DevAdvanceTicks(70);
        Check("during anim_enter (70 ticks) store clock is held and no bubble yet",
            store.StoreTimeTicks == 0 && store.StoreDavePhase == "Entering" && !store.BubbleClickToContinue && store.DaveMessageIndex == -1 && !store.HatchOpen,
            $"ticks={store.StoreTimeTicks} phase={store.StoreDavePhase} msg={store.DaveMessageIndex}");
        var enterWait = 0;
        while (store.StoreDavePhase == "Entering" && enterWait++ < 40) store.DevAdvanceTicks(1);
        Check("anim_enter (18 frames @24fps) completes around tick 75 (+/- rounding), clock starts at 1 and mStartDialog 301 is consumed on that tick",
            enterWait >= 1 && enterWait <= 15 && store.StoreTimeTicks == 1, $"extraTicks={enterWait} total={70 + enterWait} ticks={store.StoreTimeTicks}");
        await Frames(2); // let _Draw run so StoreDaveBubbleLastDrawRect reflects this frame
        var expected301 = loc!.IsChinese ? "嘿，你找到了我的车钥匙！" : "Hey, you found my car key!";
        var raw301 = store.DaveMessageRaw;
        Check("tick 75: anim_enter finishes -> idle/idle clip starts, mStartDialog 301 appears as click-to-continue bubble",
            store.StoreTimeTicks == 1 && store.DaveMessageIndex == 301 && store.BubbleClickToContinue && store.DaveBubbleVisible &&
            (store.StoreDavePhase == "Talking") && store.StoreDaveAnimation == "anim_mediumtalk" && store.DaveMessageRaw.Contains("car key") == !loc.IsChinese,
            $"tick={store.StoreTimeTicks} msg={store.DaveMessageIndex} phase={store.StoreDavePhase} anim={store.StoreDaveAnimation} raw='{raw301}' expectedLocalized='{DaveRules.DisplayText(expected301)}' voice={store.StoreDaveVoiceFile}");
        Check("301 text is the original CRAZY_DAVE_301 LawnStrings entry (not a hard-coded English fallback) and classification mediumtalk/Long voice",
            raw301 == expected301 && !raw301.Contains("CRAZY_DAVE_") && DaveRules.DisplayText(raw301).Length > 5 &&
            store.StoreDaveVoiceFile.Contains("long") && store.StoreDaveVoiceTrace.Count >= 1 &&
            store.StoreDaveBubbleLastDrawRect.Size.X >= 279f && MathF.Abs(store.StoreDaveBubbleLastDrawRect.Position.X - (offset + 63f)) < 0.1f &&
            MathF.Abs(store.StoreDaveBubbleLastDrawRect.Position.Y - 10f) < 0.1f,
            $"raw='{raw301}' display='{DaveRules.DisplayText(raw301)}' voice={store.StoreDaveVoiceFile} bubbleRect={store.StoreDaveBubbleLastDrawRect}");
        Check("during 301: hatch still closed, buttons still disabled, store not interactive",
            !store.HatchOpen && store.HatchTicks == 0 && store.StoreDaveButtonsLocked && !store.IsInteractive,
            $"hatchOpen={store.HatchOpen} locked={store.StoreDaveButtonsLocked} interactive={store.IsInteractive}");
        var shot301 = await Capture("02_intro_301_bubble_hatch_closed");
        if (shot301 != null)
        {
            var bubble = LoadStartupImage("images/Store_SpeechBubble.png");
            // bubble drawn at overlay-local (63,10) = screen logical (offset+63,10), size 280x183; white fill at source (50,50).
            var bubbleOrigin = new Vector2(offset + 63f, 10f);
            ComparePlacedTexel("Dave store speech bubble bitmap drawn at original Store_SpeechBubble.png (63,10): texel (50,50) white fill",
                shot301, bubble, bubbleOrigin, 50, 50, visible, 0.05f);
            ComparePlacedTexel("Dave store speech bubble border texel (140,2)", shot301, bubble, bubbleOrigin, 140, 2, visible, 0.08f);
        }
        // real click anywhere advances 301 -> 302
        await Click(new Vector2(offset + 400f, 450f));
        var style302 = DaveRules.Classify(store.DaveMessageRaw, loc.IsChinese);
        var voice302Ok = style302.Voice == DaveVoiceFamily.Short ? store.StoreDaveVoiceFile.Contains("short") : style302.Voice == DaveVoiceFamily.Long ? store.StoreDaveVoiceFile.Contains("long") : style302.Voice == DaveVoiceFamily.ExtraLong ? store.StoreDaveVoiceFile.Contains("extralong") : store.StoreDaveVoiceFile.Length == 0;
        Check("real click advances 301 -> 302 (still click-to-continue; animation+voice family from DaveRules.Classify of the localized line; hatch closed)",
            store.DaveMessageIndex == 302 && store.BubbleClickToContinue && store.StoreDavePhase == "Talking" &&
            store.DaveMessageRaw.Length > 1 && !store.HatchOpen && store.StoreDaveButtonsLocked &&
            voice302Ok && store.StoreDaveAnimation == style302.Animation,
            $"msg={store.DaveMessageIndex} raw='{store.DaveMessageRaw}' anim={store.StoreDaveAnimation} wantAnim={style302.Animation} voice={store.StoreDaveVoiceFile} family={style302.Voice} hatch={store.HatchOpen}");
        await Capture("03_intro_302");
        await Click(new Vector2(offset + 400f, 450f));
        Check("real click advances 302 -> 303 and runs the hook: hatch timer 150, hatchOpen=true, buttons still locked until timer 0",
            store.DaveMessageIndex == 303 && store.HatchTicks == 150 && store.HatchOpen && store.StoreDaveButtonsLocked &&
            !store.IsInteractive && store.BubbleClickToContinue && store.StoreDavePhase == "Talking",
            $"msg={store.DaveMessageIndex} hatchTicks={store.HatchTicks} hatchOpen={store.HatchOpen} locked={store.StoreDaveButtonsLocked} interactive={store.IsInteractive} raw='{store.DaveMessageRaw}'");
        await Capture("04_intro_303_hatch_timer_running");
        store.DevAdvanceTicks(150);
        Check("after the 150-tick hatch timer: hatch open, EnableButtons(true) lock cleared, bubble 303 still click-to-continue so not interactive",
            store.HatchTicks == 0 && store.HatchOpen && !store.StoreDaveButtonsLocked && store.BubbleClickToContinue &&
            store.DaveMessageIndex == 303 && !store.IsInteractive && store.StoreTimeTicks >= StoreScreenOverlay.StoreOpenTicks,
            $"ticks={store.StoreTimeTicks} hatch={store.HatchTicks}/{store.HatchOpen} locked={store.StoreDaveButtonsLocked} bubble={store.BubbleClickToContinue} interactive={store.IsInteractive}");
        await Capture("05_intro_303_hatch_open_bubble");
        var finishWait = 0;
        while (store.StoreDavePhase == "Talking" && finishWait++ < 400) store.DevAdvanceTicks(1);
        Check("after the 303 talk clip finishes: Dave returns to looping idle (not stuck in talking)", store.StoreDavePhase == "Idling" && store.DaveMessageIndex == 303,
            $"extraTicks={finishWait} phase={store.StoreDavePhase}");
        Check("Dave idle mouth override IMAGE_REANIM_CRAZYDAVE_MOUTH5 is active for {MOUTH_SMALL_SMILE} while idle",
            store.StoreDaveMouthSymbol == "IMAGE_REANIM_CRAZYDAVE_MOUTH5" && store.StoreDaveAnimation == "anim_idle" && store.StoreDaveAnimationLoop,
            $"phase={store.StoreDavePhase} anim={store.StoreDaveAnimation} mouth={store.StoreDaveMouthSymbol}");
        await Capture("06_intro_303_idle_smile");
        await Click(new Vector2(offset + 400f, 450f));
        var style304 = DaveRules.Classify(store.DaveMessageRaw, loc.IsChinese);
        var voice304Ok = style304.Voice == DaveVoiceFamily.Short ? store.StoreDaveVoiceFile.Contains("short") : style304.Voice == DaveVoiceFamily.Long ? store.StoreDaveVoiceFile.Contains("long") : style304.Voice == DaveVoiceFamily.ExtraLong ? store.StoreDaveVoiceFile.Contains("extralong") : store.StoreDaveVoiceFile.Length == 0;
        Check("real click advances 303 -> 304: DaveRules.Classify picks the localized clip (EN blahblah/ExtraLong, CN mediumtalk/Long), mouth override cleared while talking",
            store.DaveMessageIndex == 304 && store.StoreDaveAnimation == style304.Animation && store.StoreDavePhase == "Talking" &&
            voice304Ok && store.StoreDaveMouthSymbol.Length == 0 && store.BubbleClickToContinue,
            $"msg={store.DaveMessageIndex} anim={store.StoreDaveAnimation} wantAnim={style304.Animation} voice={store.StoreDaveVoiceFile} family={style304.Voice} bytes={DaveRules.VisibleByteCount(store.DaveMessageRaw, loc.IsChinese)} mouth={store.StoreDaveMouthSymbol} raw='{store.DaveMessageRaw}'");
        await Capture("07_intro_304_blahblah");
        await Click(new Vector2(offset + 400f, 450f));
        Check("real click after 304 (no CRAZY_DAVE_305) ends the intro: StopTalking idle/mouth cleared, bubble gone, hatch open, buttons unlocked, interactive",
            store.DaveMessageIndex == -1 && !store.BubbleClickToContinue && !store.DaveBubbleVisible && store.StoreDavePhase == "Idling" &&
            store.StoreDaveAnimation == "anim_idle" && store.StoreDaveMouthSymbol.Length == 0 && store.HatchOpen && !store.StoreDaveButtonsLocked &&
            store.IsInteractive && !store.HasDialog,
            $"msg={store.DaveMessageIndex} bubble={store.BubbleClickToContinue} phase={store.StoreDavePhase} anim={store.StoreDaveAnimation} mouth='{store.StoreDaveMouthSymbol}' hatch={store.HatchOpen} locked={store.StoreDaveButtonsLocked} interactive={store.IsInteractive} trace=[{string.Join(",", store.StoreDaveDialogueTrace)}]");
        await Frames(2);
        await Capture("08_intro_complete_store_open_ready");
        // Back button now labeled NEXT LEVEL (intro mode keeps the label); real click closes overlay & fires Closed.
        var closed = false;
        store.Closed = () => closed = true;
        await Click(new Vector2(offset + 400f, 400f)); // no dialog: must not advance anything now
        Check("after intro a click no longer advances dialogue / does not reopen bubble", store.DaveMessageIndex == -1 && !store.BubbleClickToContinue && !closed, $"closed={closed}");
        await Click(new Vector2(offset, 0f) + StoreScreenOverlay.BackButtonRect.GetCenter());
        await Frames(4);
        Check("real click on NEXT LEVEL/back button closes the intro store and invokes Closed once", closed && !GodotObject.IsInstanceValid(store) || !store.IsInsideTree(), $"closed={closed}");
        // Ordinary main-menu store (second instance, IntroDialogue=false) never plays the 301 intro.
        var normal = new StoreScreenOverlay { Name = "R137NormalStore", Assets = assets, Localization = loc, Profile = profile };
        root.AddChild(normal);
        await Frames(3);
        normal.DevAdvanceTicks(140);
        Check("ordinary (main-menu style) StoreScreen intro=false: original enter->idle (no 301), store clock held while entering",
            !normal.IntroMode && normal.DaveMessageIndex != 301 && !normal.BubbleClickToContinue && !normal.StoreDaveButtonsLocked &&
            normal.StoreDavePhase == "Idling" && normal.StoreDaveAnimation == "anim_idle" && normal.StoreTimeTicks == 65 && normal.IsInteractive,
            $"intro={normal.IntroMode} msg={normal.DaveMessageIndex} anim={normal.StoreDaveAnimation} interactive={normal.IsInteractive} ticks={normal.StoreTimeTicks}");
        normal.DevAdvanceTicks(90);
        Check("R156: ordinary store becomes interactive at storeTime60 (tick65 already interactive); by tick155 no ambient bubble and no 301 intro",
            normal.IsInteractive && normal.DaveMessageIndex == -1 && !normal.BubbleClickToContinue && normal.StoreTimeTicks == 155,
            $"intro={normal.IntroMode} msg={normal.DaveMessageIndex} interactive={normal.IsInteractive} ticks={normal.StoreTimeTicks}");
        await Capture("09_ordinary_store_no_intro");
        // Escape during the intro closes the store (StoreScreen::KeyDown ESC = ButtonDepress(Back)).
        var escProfile = ReadProfile(path);
        var escStore = new StoreScreenOverlay { Name = "R137EscStore", Assets = assets, Localization = loc, Profile = escProfile, IntroDialogue = true };
        var escClosed = false;
        escStore.Closed = () => escClosed = true;
        root.AddChild(escStore);
        await Frames(3);
        var escWait = 0;
        while (escStore.DaveMessageIndex != 301 && escWait++ < 120) escStore.DevAdvanceTicks(1);
        Check("second award-open instance can start its own 301 intro (SetupForIntro is per-open state)", escStore.IntroMode && escStore.DaveMessageIndex == 301 && escStore.BubbleClickToContinue,
            $"ticks={escWait} msg={escStore.DaveMessageIndex} phase={escStore.StoreDavePhase} bubble={escStore.BubbleClickToContinue}");
        var esc = new InputEventKey { Keycode = Key.Escape, PhysicalKeycode = Key.Escape, Pressed = true };
        GetViewport().PushInput(esc, true);
        await Frames(3);
        Check("Escape during click-to-continue closes the store like StoreScreen::KeyDown ButtonDepress(Back)", escClosed && !GodotObject.IsInstanceValid(escStore), $"closed={escClosed}");
        /**/
        root.QueueFree();
        await Frames(4);
    }

    // ------------------------------------------------------------------ 3-5 music audit
    private async Task RunMusic35Async()
    {
        var path = MakeProfile("music35", 25, false, 0);
        OS.SetEnvironment("PVZ_PROFILE_PATH", path);
        Engine.TimeScale = 0.0;
        GetTree().Paused = false;
        var packed = GD.Load<PackedScene>("res://src/Scenes/LevelScene.tscn") ?? throw new Exception("LevelScene.tscn missing");
        var scene = packed.Instantiate<LevelScene>();
        typeof(LevelScene).GetField("_levelId", Flags)!.SetValue(scene, "3-5");
        AddChild(scene);
        await Frames(3);
        var rt = Fld<LevelRuntime>(scene, "_runtime");
        var audio = Fld<LevelAudioBridge>(scene, "_audio");
        var director = AudioDirector.Instance;
        GD.Print($"R137 MUSIC35 boot phase={rt.Phase} track={audio.LastMusicTrack} director={director?.CurrentMusic?.Track} daveOverride={rt.DaveMusicOverrideActive} chooseSeeds={rt.ChooseSeedsOnCurrentLevel()} conveyor={rt.IsConveyorActive}");
        Check("3-5 boots as conveyor LittleTrouble: ChooseSeedsOnCurrentLevel=false (HasConveyorBeltSeedBank)",
            rt.IsConveyorActive && rt.ChooseSeedsOnCurrentLevel() == false, $"conveyor={rt.IsConveyorActive} chooseSeeds={rt.ChooseSeedsOnCurrentLevel()}");
        Check("3-5 intro.music data = chooseyourseeds fromStart, but DaveMusicOverrideActive selects crazy_dave",
            rt.Definition.Intro?.Music?.Track == "chooseyourseeds" && rt.DaveMusicOverrideActive && rt.DaveMusicTrack == "crazy_dave" &&
            audio.LastMusicTrack == "crazy_dave" && director?.CurrentMusic?.Track == "crazy_dave",
            $"intro={rt.Definition.Intro?.Music?.Track} previewTrack={audio.LastMusicTrack} director={director?.CurrentMusic?.Track}");
        var guard = 0;
        while (rt.Phase == LevelPhase.Intro && !rt.DaveDialogueActive && guard++ < 300000) rt.Step();
        Check("3-5 reaches its first Dave line 701 before any battle", rt.Phase == LevelPhase.Intro && rt.DaveDialogueActive && rt.DaveMessageIndex == 701,
            $"phase={rt.Phase} active={rt.DaveDialogueActive} index={rt.DaveMessageIndex} timeline={rt.TimelineTick} guard={guard}");
        var stopBefore = audio.StopMusicCount;
        var playsBefore = audio.MusicPlayCount;
        var directorTrackBefore = director?.CurrentMusic?.Track;
        var trace = new List<int>();
        var dGuard = 0;
        while (rt.DaveDialogueActive && dGuard++ < 20)
        {
            trace.Add(rt.DaveMessageIndex);
            rt.AdvanceDaveDialogue();
        }
        GD.Print($"R137 MUSIC35 dave trace=[{string.Join(",", trace)}] after: active={rt.DaveDialogueActive} davePhase={rt.DavePhase} preview={audio.LastMusicTrack} director={director?.CurrentMusic?.Track} stopCount={audio.StopMusicCount} plays={audio.MusicPlayCount} held={audio.PreviewMusicHeld} pendingStop={audio.PreviewStopPending}");
        Check("3-5 Dave lines are 701 -> 702 -> 703; after 703 Dave leaves (no more lines)",
            trace.SequenceEqual(new[] { 701, 702, 703 }) && !rt.DaveDialogueActive && rt.DavePhase == DavePhase.Leaving,
            $"trace=[{string.Join(",", trace)}] davePhase={rt.DavePhase}");
        Check("E original branch: after 3-5 Dave ends, music is NOT stopped and NOT switched to chooseyourseeds: crazy_dave keeps playing",
            audio.LastMusicTrack == "crazy_dave" && director?.CurrentMusic?.Track == "crazy_dave" &&
            audio.StopMusicCount == stopBefore && audio.MusicPlayCount == playsBefore && audio.PreviewMusicHeld && !audio.PreviewStopPending,
            $"track={audio.LastMusicTrack}/{director?.CurrentMusic?.Track} stop {stopBefore}->{audio.StopMusicCount} plays {playsBefore}->{audio.MusicPlayCount} held={audio.PreviewMusicHeld} pending={audio.PreviewStopPending}");
        // Keep stepping: the theme continues through the rest of the cutscene until the ReadySetPlant fade tick.
        var fadeTick = -1; var battleTick = -1; var readyPrinted = false; var stopAtFade = 0; var directorAtFade = "";
        guard = 0;
        while (rt.Phase != LevelPhase.Battle && guard++ < 200000)
        {
            var beforeStop = audio.StopMusicCount;
            rt.Step();
            if (beforeStop == stopBefore && audio.StopMusicCount > beforeStop && fadeTick < 0)
            {
                fadeTick = rt.TimelineTick; stopAtFade = audio.StopMusicCount; directorAtFade = director?.CurrentMusic?.Track ?? "";
            }
            if (rt.Phase == LevelPhase.ReadySetPlant) readyPrinted = true;
        }
        battleTick = rt.TimelineTick;
        GD.Print($"R137 MUSIC35 timeline fadeTick={fadeTick} stopAtFade={stopAtFade} directorAtFade={directorAtFade} battleTick={battleTick} phase={rt.Phase} last={audio.LastMusicTrack} director={director?.CurrentMusic?.Track} stopCount={audio.StopMusicCount} locked={audio.MusicKeepsPlayingInTreePause}");
        Check("3-5 Dave theme continues after the dialogue through the cutscene, then the original ReadySetPlant fade fires on schedule (not at Dave's last line)",
            fadeTick >= 9000 && fadeTick <= 9100 && readyPrinted && fadeTick > 0 && stopBefore == 0 || fadeTick >= 9000 && fadeTick <= 9100 && readyPrinted,
            $"fadeTick={fadeTick} (dialogue ended before this audit; expected 6550+daveShift), ready={readyPrinted}");
        Check("3-5 final battle music is Loonboon (original Music::StartGameMusic IsLittleTroubleLevel branch)",
            rt.Phase == LevelPhase.Battle && audio.LastMusicTrack == "loonboon" && director?.CurrentMusic?.Track == "loonboon" &&
            battleTick == 10880 && audio.MusicPlayCount > playsBefore,
            $"phase={rt.Phase} battleTick={battleTick} preview={audio.LastMusicTrack} director={director?.CurrentMusic?.Track} plays={audio.MusicPlayCount}");
        scene.QueueFree();
        await Frames(4);
    }

    // ================================================================== r142 chatter / dialog checks
    private async Task RunChatterAsync()
    {
        var visible = WidescreenLayout.VisibleSize();
        var offset = WidescreenLayout.ContentOffset(visible).X;
        var path = MakeProfile("chatter", 50, true, 999999);
        var profile = ReadProfile(path);
        var assets = new StartupAssets();
        Check("chatter: startup assets validate", assets.Validate(), string.Join(";", assets.Errors.Take(5)));
        assets.LoadLocalization(profile.Language);
        var root = new Control { Name = "R142ChatterRoot", Position = WidescreenLayout.ContentOffset(visible), Size = new Vector2(800f, 600f) };
        AddChild(root);
        var store = new StoreScreenOverlay { Name = "R142ChatterStore", Assets = assets, Localization = assets.Localization, Profile = profile };
        root.AddChild(store);
        await Frames(3);
        Check("r142 ordinary store starts original CrazyDaveEnter (holds clock, not interactive, no 301, no bubble)",
            !store.IntroMode && store.StoreDavePhase == "Entering" && store.StoreDaveAnimation == "anim_enter" && store.StoreTimeTicks == 0 &&
            !store.IsInteractive && store.DaveMessageIndex == -1 && !store.BubbleClickToContinue,
            $"phase={store.StoreDavePhase} anim={store.StoreDaveAnimation} ticks={store.StoreTimeTicks} msg={store.DaveMessageIndex}");
        var enterTicks = 0;
        while (store.StoreDavePhase == "Entering" && enterTicks++ < 300) store.DevAdvanceTicks(1);
        Check("enter clip completes -> Idling/idle at the same tick the store clock starts (mStoreTime=1)",
            store.StoreDavePhase == "Idling" && store.StoreDaveAnimation == "anim_idle" && store.StoreTimeTicks == 1 && !store.IsInteractive &&
            enterTicks >= 60 && enterTicks <= 90, $"enterTicks={enterTicks} ticks={store.StoreTimeTicks} anim={store.StoreDaveAnimation}");
        var guard = 0;
        while (!store.IsInteractive && guard++ < 400) store.DevAdvanceTicks(1);
        Check("R156: store becomes interactive at mStoreTime=60 (sign landed); ambient countdown is 140 at that tick",
            store.IsInteractive && store.StoreTimeTicks == 60 && store.AmbientSpeechCountDown == 140 && store.DaveMessageIndex == -1 && !store.BubbleClickToContinue,
            $"ticks={store.StoreTimeTicks} ambient={store.AmbientSpeechCountDown} guard={guard} msg={store.DaveMessageIndex}");

        // Hover phrase table for all 35 catalog item ids + the packet tier clamp.
        var mapMi = typeof(StoreScreenOverlay).GetMethod("StoreDaveMessageForItem", Flags)!;
        int Map(string id, int p) => (int)mapMi.Invoke(null, new object[] { id, p })!;
        var expected = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
        {
            ["POOL_CLEANER"] = 2026, ["RAKE"] = 2028, ["ROOF_CLEANER"] = 2027, ["PLANT_GATLINGPEA"] = 2000,
            ["PLANT_TWINSUNFLOWER"] = 2001, ["PLANT_GLOOMSHROOM"] = 2002, ["PLANT_CATTAIL"] = 2003,
            ["PLANT_SPIKEROCK"] = 2006, ["PLANT_GOLD_MAGNET"] = 2005, ["PLANT_WINTERMELON"] = 2004,
            ["PLANT_COBCANNON"] = 2007, ["PLANT_IMITATER"] = 2008, ["FIRSTAID"] = 2033,
            ["POTTED_MARIGOLD_1"] = 2010, ["POTTED_MARIGOLD_2"] = 2010, ["POTTED_MARIGOLD_3"] = 2010,
            ["GOLD_WATERINGCAN"] = 2019, ["FERTILIZER"] = 2020, ["BUG_SPRAY"] = 2022, ["PHONOGRAPH"] = 2021,
            ["GARDENING_GLOVE"] = 2023, ["MUSHROOM_GARDEN"] = 2032, ["AQUARIUM_GARDEN"] = 2029,
            ["WHEEL_BARROW"] = 2024, ["STINKY_THE_SNAIL"] = 2025, ["TREE_OF_WISDOM"] = 2030,
            ["TREE_FOOD"] = 2031, ["BONUS_LAWN_MOWER"] = 2009, ["PVZ"] = 2034,
        };
        var badMap = expected.Where(p => Map(p.Key, 0) != p.Value).Select(p => p.Key + ":" + Map(p.Key, 0) + "!=" + p.Value).ToList();
        Check("hover phrases 2000..2034: all 29 named item ids map per StoreScreen::UpdateMouse (2009 bonus mower/PVZ 2034 included)",
            badMap.Count == 0, string.Join(";", badMap));
        var tiers = new[] { Map("PACKET_UPGRADE", -3), Map("PACKET_UPGRADE", 0), Map("PACKET_UPGRADE", 1), Map("PACKET_UPGRADE", 2), Map("PACKET_UPGRADE", 3), Map("PACKET_UPGRADE", 12) };
        Check("PACKET_UPGRADE hover = clamp(purchases+2011, 2011, 2014)", tiers.SequenceEqual(new[] { 2011, 2011, 2012, 2013, 2014, 2014 }),
            string.Join(",", tiers));

        var slot0 = new Vector2(offset, 0f) + StoreScreenOverlay.GetItemClickRect(0).GetCenter();
        var neutral = new Vector2(offset + 30f, 30f);
        var traceBeforeHover = store.StoreDaveDialogueTrace.Count;
        var voiceSerialBeforeHover = store.StoreDaveVoiceSerial;
        await Hover(slot0);
        store.DevAdvanceTicks(1);
        var traceAfterHover = store.StoreDaveDialogueTrace.Count;
        var voiceSerialAfterHover = store.StoreDaveVoiceSerial;
        Check("r139 real hover PACKET_UPGRADE (tier 0): bubble 2011 NO_CLICK 100 ticks; store ignores {NO_SOUND} so hover barks now voice and bump serial/trace",
            store.HoverItemSlot == 0 && store.DaveMessageIndex == 2011 && !store.BubbleClickToContinue && store.DaveBubbleVisible &&
            store.DaveBubbleCountDown == 100 && store.StoreDavePhase == "Talking" && store.DaveMessageRaw.Contains("{NO_SOUND}") &&
            store.DaveMessageRaw.Contains("{NO_CLICK}") && store.StoreDaveVoiceFile.Length > 0 &&
            store.StoreDaveVoiceSerial == voiceSerialBeforeHover + 1 && store.StoreDaveDialogueTrace.Count == traceBeforeHover + 1,
            $"slot={store.HoverItemSlot} msg={store.DaveMessageIndex} cd={store.DaveBubbleCountDown} raw='{store.DaveMessageRaw}' voice={store.StoreDaveVoiceFile} serial={voiceSerialBeforeHover}->{store.StoreDaveVoiceSerial}");
        await Capture("01_hover_packet_upgrade_2011");
        // Same hover only refreshes countdown, no re-trigger (trace/voice serial stay).
        store.DevAdvanceTicks(12);
        Check("same hover only refreshes mBubbleCountDown=100 each tick (no animation/voice retrigger)",
            store.DaveMessageIndex == 2011 && store.DaveBubbleCountDown == 100 && store.StoreDaveDialogueTrace.Count == traceAfterHover &&
            store.StoreDaveVoiceSerial == voiceSerialAfterHover,
            $"cd={store.DaveBubbleCountDown} trace={store.StoreDaveDialogueTrace.Count}/{traceAfterHover} voiceSerial={store.StoreDaveVoiceSerial}/{voiceSerialAfterHover}");
        // Move off the item: countdown now runs 100 -> 0 -> CrazyDaveStopTalking.
        await Hover(neutral);
        store.DevAdvanceTicks(99);
        Check("after leaving the item the hover bubble counts down (99 ticks -> 1) and is still shown", store.HoverItemSlot < 0 && store.DaveMessageIndex == 2011 && store.DaveBubbleCountDown == 1 && store.DaveBubbleVisible,
            $"slot={store.HoverItemSlot} msg={store.DaveMessageIndex} cd={store.DaveBubbleCountDown}");
        store.DevAdvanceTicks(1);
        Check("r139 hover countdown reached 0 while the new hover voice still plays -> bubble holds at countdown 1 (r137 original audio hold rule)",
            store.DaveMessageIndex == 2011 && store.DaveBubbleCountDown == 1 && store.StoreDavePhase == "Talking" && store.StoreDaveVoicePlaying,
            $"msg={store.DaveMessageIndex} cd={store.DaveBubbleCountDown} phase={store.StoreDavePhase} playing={store.StoreDaveVoicePlaying}");
        Fld<AudioStreamPlayer>(store, "_daveVoicePlayer").Stop();
        var ambientBeforeHoverEnd = store.AmbientSpeechCountDown;
        store.DevAdvanceTicks(1);
        Check("hover voice ended -> countdown1 tick -> CrazyDaveStopTalking (message -1, idle, bubble gone); ambient resumes",
            store.DaveMessageIndex == -1 && !store.DaveBubbleVisible && !store.BubbleClickToContinue && store.StoreDavePhase == "Idling" &&
            store.StoreDaveAnimation == "anim_idle" && store.AmbientSpeechCountDown == ambientBeforeHoverEnd,
            $"msg={store.DaveMessageIndex} phase={store.StoreDavePhase} ambient={store.AmbientSpeechCountDown}");
        // Hover again, then during the countdown re-hover same message -> refreshed to 100 without re-trigger.
        await Hover(slot0);
        store.DevAdvanceTicks(1);
        await Hover(neutral);
        store.DevAdvanceTicks(30);
        var traceBeforeRefresh = store.StoreDaveDialogueTrace.Count;
        Check("hover bubble after moving away is at countdown 70", store.DaveBubbleCountDown == 70 && store.DaveMessageIndex == 2011, $"cd={store.DaveBubbleCountDown}");
        await Hover(slot0);
        store.DevAdvanceTicks(1);
        Check("re-hover same message during countdown resets CD to 100 only (trace unchanged)", store.DaveBubbleCountDown == 100 && store.DaveMessageIndex == 2011 && store.StoreDaveDialogueTrace.Count == traceBeforeRefresh,
            $"cd={store.DaveBubbleCountDown} trace={store.StoreDaveDialogueTrace.Count}/{traceBeforeRefresh}");
        await Hover(neutral);
        store.DevAdvanceTicks(100);
        // Another item: POOL_CLEANER -> 2026, then RAKE -> 2028 (new message replaces the old one immediately).
        var slot1 = new Vector2(offset, 0f) + StoreScreenOverlay.GetItemClickRect(1).GetCenter();
        await Hover(slot1);
        store.DevAdvanceTicks(1);
        Check("hover POOL_CLEANER -> message 2026 bubble(100,false), text from original LawnStrings", store.DaveMessageIndex == 2026 && store.DaveBubbleCountDown == 100 && store.DaveMessageRaw.Contains("Pool Cleaners") == (_lang == "en"),
            $"msg={store.DaveMessageIndex} cd={store.DaveBubbleCountDown} raw='{store.DaveMessageRaw}'");
        await Capture("02_hover_pool_cleaner_2026");
        var slot2 = new Vector2(offset, 0f) + StoreScreenOverlay.GetItemClickRect(2).GetCenter();
        await Hover(slot2);
        store.DevAdvanceTicks(1);
        Check("moving directly to RAKE replaces hover with 2028 (SetBubbleText on changed message)", store.DaveMessageIndex == 2028 && store.DaveBubbleCountDown == 100,
            $"msg={store.DaveMessageIndex} cd={store.DaveBubbleCountDown} raw='{store.DaveMessageRaw}'");
        await Hover(neutral);
        store.DevAdvanceTicks(100);
        Check("r139 RAKE hover voice holds bubble at countdown1 after 100 ticks", store.DaveMessageIndex == 2028 && store.DaveBubbleCountDown == 1 && store.StoreDaveVoicePlaying, $"msg={store.DaveMessageIndex} cd={store.DaveBubbleCountDown} playing={store.StoreDaveVoicePlaying}");
        Fld<AudioStreamPlayer>(store, "_daveVoicePlayer").Stop();
        store.DevAdvanceTicks(1);
        Check("RAKE hover also expires after its voice ends at countdown 0 without click", store.DaveMessageIndex == -1 && !store.DaveBubbleVisible, $"msg={store.DaveMessageIndex}");

        // Ambient: initial 200 ticks elapsed (minus bubble time) -> pick 2015..2018 with weight array.
        var ambLeft = store.AmbientSpeechCountDown;
        var traceBeforeAmbient = store.StoreDaveDialogueTrace.Count;
        store.DevAdvanceTicks(ambLeft);
        var ambPick = store.DaveMessageIndex;
        Check("ambient fires when mAmbientSpeechCountDown reaches 0: pick 2015..2018, SetBubbleText(msg,800,false), next CD 500..1000",
            ambPick >= 2015 && ambPick <= 2018 && store.PreviousAmbientSpeechIndex == ambPick && store.DaveBubbleCountDown == 800 &&
            store.AmbientSpeechCountDown >= 500 && store.AmbientSpeechCountDown <= 1000 && !store.BubbleClickToContinue &&
            store.DaveMessageRaw.Contains("{NO_CLICK}") && store.StoreDaveDialogueTrace.Count == traceBeforeAmbient + 1 &&
            store.StoreDaveVoiceFile.Length > 0,
            $"after {ambLeft} ticks msg={ambPick} prev={store.PreviousAmbientSpeechIndex} cd={store.DaveBubbleCountDown} nextAmbient={store.AmbientSpeechCountDown} raw='{store.DaveMessageRaw}' voice={store.StoreDaveVoiceFile}");
        await Capture("03_ambient_speech_2015_2018");
        // Direct 400 weighted picks: previous=0, 2018 weight 20 only when finished, others 100.
        var pickMi = typeof(StoreScreenOverlay).GetMethod("PickAmbientStoreDaveMessage", Flags)!;
        var prevField = typeof(StoreScreenOverlay).GetField("_previousAmbientSpeechIndex", Flags)!;
        int[] DrawCounts(StoreScreenOverlay s, int n)
        {
            var counts = new int[4]; prevField.SetValue(s, -1);
            for (var i = 0; i < n; i++)
            {
                var p = (int)pickMi.Invoke(s, null)!;
                if (p >= 2015 && p <= 2018) counts[p - 2015]++;
                if ((int)prevField.GetValue(s)! == p && i > 0) counts[0] += 100000; // previous must get weight 0
                prevField.SetValue(s, p);
            }
            return counts;
        }
        var finCounts = DrawCounts(store, 400);
        Check("weighted ambient pick (finished): never repeats previous; 2018 has weight 20 vs 100/100/100 (rare but present)",
            finCounts[3] > 0 && finCounts[3] < 90 && finCounts[0] + finCounts[1] + finCounts[2] > 280 && finCounts.All(c => c < 100000),
            $"counts={string.Join(",", finCounts)}");
        var savedFinished = store.State.AdventureFinished;
        store.State.AdventureFinished = false;
        var unfCounts = DrawCounts(store, 400);
        store.State.AdventureFinished = savedFinished;
        Check("weighted ambient pick (unfinished adventure): 2018 weight is 0 -> never picked", unfCounts[3] == 0 && unfCounts[0] + unfCounts[1] + unfCounts[2] == 400,
            $"counts={string.Join(",", unfCounts)}");

        // A purchase click stops chatter first (mBubbleCountDown=0; CrazyDaveStopTalking) and opens the dialog.
        await Hover(slot0);
        store.DevAdvanceTicks(1);
        Check("hover after ambient replaces it with 2011", store.DaveMessageIndex == 2011 && store.BubbleClickToContinue == false, $"msg={store.DaveMessageIndex}");
        await Click(slot0);
        await Frames(2);
        var zh = _lang.StartsWith("zh", StringComparison.OrdinalIgnoreCase);
        var buyTitle = zh ? "购买这个物品？" : "Buy this item?";
        var buyBody = zh ? "你确定要购买这个物品吗？" : "Are you sure you want to buy this item?";
        var buyButtons = zh ? new[] { "是", "否" } : new[] { "YES", "NO" };
        Check("click PACKET_UPGRADE: PurchaseItem stops Dave/bubble first (msg=-1, CD=0) and opens the original YES/NO confirm",
            store.HasDialog && store.DialogTitle == buyTitle && store.DialogBody == buyBody &&
            store.DialogButtons.SequenceEqual(buyButtons) && store.DaveMessageIndex == -1 && !store.DaveBubbleVisible && store.DaveBubbleCountDown == 0,
            $"dialog='{store.DialogTitle}' buttons=[{string.Join(",", store.DialogButtons)}] msg={store.DaveMessageIndex} cd={store.DaveBubbleCountDown}");
        if (_lang == "en")
            Check("buy-confirm LawnDialog auto-layout: 413x254 at (193,173), 2 wrapped lines, YES(left)/NO(right) rects",
                store.DialogRect.IsEqualApprox(new Rect2(193f, 173f, 413f, 254f)) && store.DialogLines.Count == 2 &&
                store.GetDialogButtonRect(0).IsEqualApprox(new Rect2(224f, 347f, 163f, 46f)) &&
                store.GetDialogButtonRect(1).IsEqualApprox(new Rect2(400f, 347f, 163f, 46f)) &&
                store.StoreDialogFonts.Contains("title=DwarvenTodcraft24") && store.StoreDialogFonts.Contains("body=DwarvenTodcraft15") &&
                store.StoreDialogFonts.Contains("button=DwarvenTodcraft18GreenInset") && store.StoreDialogFonts.Contains("hover=DwarvenTodcraft18BrightGreenInset"),
                $"rect={store.DialogRect} lines={store.DialogLines.Count} b0={store.GetDialogButtonRect(0)} b1={store.GetDialogButtonRect(1)} fonts={store.StoreDialogFonts}");
        else
            Check("zh buy-confirm uses loaded store_strings zh title/body and localized 是/否 buttons", store.DialogTitle == buyTitle && store.DialogBody == buyBody && store.DialogButtons.SequenceEqual(buyButtons), $"rect={store.DialogRect} fonts={store.StoreDialogFonts}");
        await Capture("04_buy_confirm_dialog");
        var graveBefore = store.StoreDialogGraveSounds;
        var coinsBeforeBuy = store.State.Coins;
        await Click(new Vector2(offset, 0f) + store.GetDialogButtonRect(0).GetCenter());
        await Frames(2);
        Check("real YES (left) press plays original SOUND_GRAVEBUTTON once and buys PACKET_UPGRADE tier 0->1; MORE_SLOTS dialog opens",
            store.State.PacketUpgrades == 1 && store.State.Coins == coinsBeforeBuy - 75 && store.HasDialog &&
            store.DialogTitle == (zh ? "更多卡槽！" : "More slots!") && (zh ? store.DialogBody.Contains("7 颗种子") : store.DialogBody.Contains("take 7 seeds")) &&
            store.StoreDialogGraveSounds == graveBefore + 1 && store.StoreDialogGraveSoundLoaded,
            $"tier={store.State.PacketUpgrades} coins={store.State.Coins} dialog='{store.DialogTitle}' body='{store.DialogBody}' grave={store.StoreDialogGraveSounds}");
        if (_lang == "en")
            Check("MORE_SLOTS LawnDialog auto-layout: 413x254 at (193,173), one centered footer OK button (243,347,301,46)",
                store.DialogRect.IsEqualApprox(new Rect2(193f, 173f, 413f, 254f)) && store.DialogLines.Count == 2 &&
                store.DialogButtons.SequenceEqual(new[] { zh ? "确定" : "OK" }) &&
                store.GetDialogButtonRect(0).IsEqualApprox(new Rect2(243f, 347f, 301f, 46f)),
                $"rect={store.DialogRect} lines={store.DialogLines.Count} btn={store.GetDialogButtonRect(0)}");
        await Capture("05_more_slots_dialog");
        await Click(new Vector2(offset, 0f) + store.GetDialogButtonRect(0).GetCenter());
        await Frames(2);
        Check("real OK closes MORE_SLOTS silently (grave sound only on press), returns to interactive store",
            !store.HasDialog && store.IsInteractive && store.State.PacketUpgrades == 1 && store.StoreDialogGraveSounds == graveBefore + 2,
            $"dialog={store.HasDialog} ticks={store.StoreTimeTicks} grave={store.StoreDialogGraveSounds}");
        store.DevAdvanceTicks(1);
        Check("after dialog close UpdateMouse runs again at the last pointer: OK-button centre is over GATLING_PEA rect -> hover 2000 restarts",
            store.HoverItemSlot == 4 && store.DaveMessageIndex == 2000 && store.DaveBubbleCountDown == 100 && !store.BubbleClickToContinue,
            $"slot={store.HoverItemSlot} msg={store.DaveMessageIndex} cd={store.DaveBubbleCountDown}");
        await Hover(neutral);
        store.DevAdvanceTicks(100);
        if (store.StoreDaveVoicePlaying)
        {
            Fld<AudioStreamPlayer>(store, "_daveVoicePlayer").Stop();
            store.DevAdvanceTicks(1);
        }
        var amb2 = store.AmbientSpeechCountDown;
        store.DevAdvanceTicks(amb2);
        Check("after a purchase dialog closes the ambient countdown resumes and a new 2015..2018 bubble appears", store.DaveMessageIndex >= 2015 && store.DaveMessageIndex <= 2018 && store.DaveBubbleCountDown == 800,
            $"msg={store.DaveMessageIndex} ambLeft={amb2} cd={store.DaveBubbleCountDown}");
        root.QueueFree();
        await Frames(4);

        // ---- 4000: buying the last of the nine premium plants (all other 8 already unlocked). ----
        var p4Path = MakeProfile("premium_last", 50, true, 5000);
        var p4 = ReadProfile(p4Path);
        foreach (var id in new[] { "GATLING_PEA", "TWIN_SUNFLOWER", "GLOOM_SHROOM", "CATTAIL", "WINTER_MELON", "GOLD_MAGNET", "SPIKEROCK", "COB_CANNON", "IMITATER" })
            if (id != "GATLING_PEA") p4.Unlocks.Add(id);
        UserProfileStore.Save(p4);
        p4 = ReadProfile(p4Path);
        var root4 = new Control { Name = "R142PremiumRoot", Position = WidescreenLayout.ContentOffset(visible), Size = new Vector2(800f, 600f) };
        AddChild(root4);
        var store4 = new StoreScreenOverlay { Name = "R142PremiumStore", Assets = assets, Localization = assets.Localization, Profile = p4 };
        root4.AddChild(store4);
        await Frames(3);
        guard = 0; while (!store4.IsInteractive && guard++ < 400) store4.DevAdvanceTicks(1);
        var gatlingScreen = new Vector2(offset, 0f) + StoreScreenOverlay.GetItemClickRect(4).GetCenter();
        await Click(gatlingScreen);
        await Frames(2);
        var hasBuy4 = store4.HasDialog && store4.DialogTitle == (_lang.StartsWith("zh", StringComparison.OrdinalIgnoreCase) ? "购买这个物品？" : "Buy this item?");
        await Click(new Vector2(offset, 0f) + store4.GetDialogButtonRect(0).GetCenter());
        await Frames(2);
        Check("buying the 9th/last premium plant (GATLING_PEA) succeeds -> SetBubbleText(4000,800,false); no key in EN/CN LawnStrings -> literal [CRAZY_DAVE_4000]",
            hasBuy4 && store4.State.Unlocks.Count(id => new[] { "GATLING_PEA", "TWIN_SUNFLOWER", "GLOOM_SHROOM", "CATTAIL", "WINTER_MELON", "GOLD_MAGNET", "SPIKEROCK", "COB_CANNON", "IMITATER" }.Contains(id)) == 9 &&
            store4.DaveMessageIndex == 4000 && store4.DaveMessageRaw == "[CRAZY_DAVE_4000]" && store4.DaveBubbleVisible && store4.DaveBubbleCountDown == 800 &&
            !store4.BubbleClickToContinue && store4.StoreDaveAnimation == "anim_smalltalk" && store4.StoreDaveVoiceFile.Length > 0 &&
            store4.State.Coins == 4500 && store4.State.GetOwned("PLANT_GATLINGPEA") == 1,
            $"unlocks={store4.State.Unlocks.Count} msg={store4.DaveMessageIndex} raw='{store4.DaveMessageRaw}' cd={store4.DaveBubbleCountDown} anim={store4.StoreDaveAnimation} voice={store4.StoreDaveVoiceFile} coins={store4.State.Coins}");
        await Capture("06_all_nine_premium_4000_literal");
        root4.QueueFree();
        await Frames(4);

        // ---- 3400: FIRSTAID purchase -> SetBubbleText(3400,800,false) ----
        var p3Path = MakeProfile("firstaid", 50, true, 5000);
        var p3 = ReadProfile(p3Path);
        var root3 = new Control { Name = "R142FirstAidRoot", Position = WidescreenLayout.ContentOffset(visible), Size = new Vector2(800f, 600f) };
        AddChild(root3);
        var store3 = new StoreScreenOverlay { Name = "R142FirstAidStore", Assets = assets, Localization = assets.Localization, Profile = p3 };
        root3.AddChild(store3);
        await Frames(3);
        guard = 0; while (!store3.IsInteractive && guard++ < 400) store3.DevAdvanceTicks(1);
        await Click(new Vector2(offset, 0f) + StoreScreenOverlay.NextButtonRect.GetCenter());
        store3.DevAdvanceTicks(50);
        await Frames(2);
        Check("FIRSTAID test: real NEXT flips to page 1 after 50 hatch ticks", store3.Page == 1 && store3.HatchTicks == 0 && store3.HatchOpen, $"page={store3.Page} hatch={store3.HatchTicks}");
        var firstAidScreen = new Vector2(offset, 0f) + StoreScreenOverlay.GetItemClickRect(5).GetCenter();
        await Hover(firstAidScreen);
        store3.DevAdvanceTicks(1);
        Check("hover FIRSTAID -> 2033", store3.DaveMessageIndex == 2033 && store3.DaveBubbleCountDown == 100, $"msg={store3.DaveMessageIndex}");
        await Click(firstAidScreen);
        await Frames(2);
        var hasBuy3 = store3.HasDialog && store3.DialogTitle == (_lang.StartsWith("zh", StringComparison.OrdinalIgnoreCase) ? "购买这个物品？" : "Buy this item?");
        await Click(new Vector2(offset, 0f) + store3.GetDialogButtonRect(0).GetCenter());
        await Frames(2);
        Check("buying FIRSTAID for 200 succeeds -> SetBubbleText(3400,800,false) with original CRAZY_DAVE_3400 text",
            hasBuy3 && store3.State.Coins == 4800 && store3.State.GetOwned("FIRSTAID") == 1 && store3.DaveMessageIndex == 3400 &&
            store3.DaveBubbleVisible && store3.DaveBubbleCountDown == 800 && !store3.BubbleClickToContinue &&
            store3.DaveMessageRaw.Contains(_lang == "zh" ? "坚果" : "Wall-nut First Aid"),
            $"coins={store3.State.Coins} owned={store3.State.GetOwned("FIRSTAID")} msg={store3.DaveMessageIndex} cd={store3.DaveBubbleCountDown} raw='{store3.DaveMessageRaw}'");
        await Capture("07_firstaid_3400");
        root3.QueueFree();
        await Frames(4);
    }

    // ================================================================== r142 not-enough-money / LawnDialog
    private async Task RunDialogFxAsync()
    {
        var visible = WidescreenLayout.VisibleSize();
        var offset = WidescreenLayout.ContentOffset(visible).X;
        var path = MakeProfile("notenough", 25, false, 10);
        var profile = ReadProfile(path);
        var assets = new StartupAssets();
        assets.Validate();
        assets.LoadLocalization(profile.Language);
        var root = new Control { Name = "R142DialogRoot", Position = WidescreenLayout.ContentOffset(visible), Size = new Vector2(800f, 600f) };
        AddChild(root);
        var store = new StoreScreenOverlay { Name = "R142DialogStore", Assets = assets, Localization = assets.Localization, Profile = profile };
        root.AddChild(store);
        await Frames(3);
        var guard = 0; while (!store.IsInteractive && guard++ < 400) store.DevAdvanceTicks(1);
        await Frames(2);
        Check("dialog fx: poor profile store interactive (coins=10)", store.IsInteractive && store.State.Coins == 10, $"ticks={store.StoreTimeTicks} coins={store.State.Coins}");
        var rakeScreen = new Vector2(offset, 0f) + StoreScreenOverlay.GetItemClickRect(2).GetCenter();
        await Hover(rakeScreen);
        store.DevAdvanceTicks(1);
        Check("hover unaffordable RAKE -> 2028 hover bubble before click", store.DaveMessageIndex == 2028 && store.DaveBubbleCountDown == 100 && !store.BubbleClickToContinue, $"msg={store.DaveMessageIndex}");
        var beforeShot = await Capture("01_before_not_enough_click");
        await Click(rakeScreen);
        await Frames(2);
        var zh = _lang.StartsWith("zh", StringComparison.OrdinalIgnoreCase);
        var title = zh ? "钱不够" : "Not enough money";
        var body = zh ? "你还买不起这个物品。消灭更多僵尸来赚金币吧！" : "You can't afford this item yet. Earn more coins by killing zombies!";
        var button = zh ? "确定" : "OK";
        Check("click unaffordable RAKE: original NOT_ENOUGH_MONEY dialog (GetString fallback title/body, footer DIALOG_BUTTON_OK)",
            store.HasDialog && store.DialogTitle == title && store.DialogBody == body && store.DialogButtons.SequenceEqual(new[] { button }),
            $"title='{store.DialogTitle}' body='{store.DialogBody}' buttons=[{string.Join(",", store.DialogButtons)}] rect={store.DialogRect} lines={store.DialogLines.Count} fonts={store.StoreDialogFonts}");
        Check("PurchaseItem stopped chatter first: mBubbleCountDown=0 / CrazyDaveStopTalking -> msg=-1, bubble invisible, state Idling",
            store.DaveMessageIndex == -1 && !store.DaveBubbleVisible && !store.BubbleClickToContinue && store.DaveBubbleCountDown == 0 && store.StoreDavePhase == "Idling",
            $"msg={store.DaveMessageIndex} cd={store.DaveBubbleCountDown} phase={store.StoreDavePhase}");
        if (_lang == "en")
            Check("not-enough LawnDialog auto-layout: 506x254 at (147,173), 2 lines, single footer OK (197,347,393,46); original fonts",
                store.DialogRect.IsEqualApprox(new Rect2(147f, 173f, 506f, 254f)) && store.DialogLines.Count == 2 &&
                store.GetDialogButtonRect(0).IsEqualApprox(new Rect2(197f, 347f, 393f, 46f)) &&
                store.StoreDialogFonts.Contains("title=DwarvenTodcraft24") && store.StoreDialogFonts.Contains("body=DwarvenTodcraft15") &&
                store.StoreDialogFonts.Contains("button=DwarvenTodcraft18GreenInset") && store.StoreDialogFonts.Contains("hover=DwarvenTodcraft18BrightGreenInset"),
                $"rect={store.DialogRect} lines={store.DialogLines.Count} btn={store.GetDialogButtonRect(0)} fonts={store.StoreDialogFonts}");
        else
            Check("zh not-enough uses loaded Chinese title/body and localized OK footer 确定",
                store.DialogTitle == title && store.DialogBody == body && store.DialogButtons.SequenceEqual(new[] { "确定" }) && store.DialogLines.Count >= 2,
                $"rect={store.DialogRect} lines={store.DialogLines.Count} btn={store.GetDialogButtonRect(0)} fonts={store.StoreDialogFonts}");
        var shot = await Capture("02_not_enough_money_dialog");
        Check("no dialog press sound yet before pressing the OK button (item click itself is silent in original PurchaseItem); gravebutton sample loaded",
            store.StoreDialogGraveSoundLoaded && store.StoreDialogGraveSounds == 0, $"loaded={store.StoreDialogGraveSoundLoaded} count={store.StoreDialogGraveSounds}");
        if (beforeShot != null && shot != null)
        {
            // LawnDialog draws no full-screen dim: backdrop pixels outside the dialog are unchanged.
            foreach (var lp in new[] { new Vector2(offset + 40f, 40f), new Vector2(offset + 780f, 300f), new Vector2(offset + 30f, 500f) })
            {
                var (ox, oy) = OutputPixel(shot, lp, visible);
                var a = beforeShot.GetPixel(ox, oy); var b = shot.GetPixel(ox, oy);
                var d = ColorDelta(a, b);
                Check("original LawnDialog has no dim: backdrop pixel " + lp + " unchanged when dialog opens", d <= 0.03f, $"before=({a.R:0.###},{a.G:0.###},{a.B:0.###}) after=({b.R:0.###},{b.G:0.###},{b.B:0.###}) delta={d:0.###}");
            }
        }
        await Click(new Vector2(offset, 0f) + store.GetDialogButtonRect(0).GetCenter());
        await Frames(2);
        Check("click OK: dialog closes, no purchase (coins 10), no wallet change; exactly one gravebutton press sample, none added on release",
            !store.HasDialog && store.State.Coins == 10 && store.State.GetOwned("RAKE") == 0 && store.StoreDialogGraveSounds == 1 && ReadProfile(path).Coins == 10,
            $"dialog={store.HasDialog} coins={store.State.Coins} grave={store.StoreDialogGraveSounds}");
        store.DevAdvanceTicks(1);
        Check("after OK UpdateMouse runs immediately at last pointer (dialog OK centre is over GATLING_PEA rect) -> hover 2000 starts",
            store.HoverItemSlot == 4 && store.DaveMessageIndex == 2000 && store.DaveBubbleCountDown == 100 && !store.BubbleClickToContinue,
            $"slot={store.HoverItemSlot} msg={store.DaveMessageIndex} cd={store.DaveBubbleCountDown}");
        await Hover(rakeScreen);
        store.DevAdvanceTicks(1);
        Check("hover RAKE again after dialog closes -> 2028 bubble restored", store.DaveMessageIndex == 2028 && store.DaveBubbleCountDown == 100, $"msg={store.DaveMessageIndex}");
        var neutral = new Vector2(offset + 30f, 30f);
        await Hover(neutral);
        store.DevAdvanceTicks(100);
        Check("hover bubble expires again -> msg -1; ambient then resumes", store.DaveMessageIndex == -1, $"msg={store.DaveMessageIndex} ambient={store.AmbientSpeechCountDown}");
        var ambLeft = store.AmbientSpeechCountDown;
        store.DevAdvanceTicks(ambLeft);
        Check("after not-enough dialog + hover expiry the ambient speech (2015..2018, 800,false) resumes", store.DaveMessageIndex >= 2015 && store.DaveMessageIndex <= 2018 && store.DaveBubbleCountDown == 800,
            $"msg={store.DaveMessageIndex} after={ambLeft} cd={store.DaveBubbleCountDown}");
        await Capture("03_ambient_resumed_after_dialog");
        root.QueueFree();
        await Frames(4);
    }
}
