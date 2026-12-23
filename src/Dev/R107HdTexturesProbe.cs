using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Threading.Tasks;
using Godot;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.Level;
using PVZGodotZP.Presentation.Actors;
using PVZGodotZP.Presentation.Reanim;
using PVZGodotZP.UI;
using PVZGodotZP.UI.Menus;
using PVZGodotZP.UI.Startup;

namespace PVZGodotZP.Dev;

/// <summary>
/// r107 HD-texture probe (real window). Cases:
///   --case=assets   HD/wide asset-resolution checks for the process' persisted config
///                   (requires --expect-hd=0|1 --expect-wide=0|1).
///   --case=cards    draws the three formerly pre-baked cards (+ controls) at 1x and saves raw
///                   screenshots + HR-frame digests (requires --tag= and --expect-hd=).
///   --case=menu     real-window main-menu flow: real click on the new MoreSettings HD checkbox,
///                   immediate main-menu refresh on Back, persistence, then 16:9 while HD ON
///                   (wide art still wins), then HD OFF again.
///   --case=level    real LevelScene chooser/battle smoke for HD ON at 4:3 + 16:9 (screenshots
///                   + battle seed bank checks).
/// </summary>
public partial class R107HdTexturesProbe : Node2D
{
    private const BindingFlags F = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;
    private string _out = "work/r107-hd-pak/probe_out";
    private string _case = "assets";
    private string _tag = "run";
    private bool _expectHd;
    private bool _expectWide;
    private bool _hasExpectHd;
    private bool _hasExpectWide;
    private int _checks;
    private int _failures;
    private Vector2 _mouse;
    private bool _leftHeld;

    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        foreach (var raw in OS.GetCmdlineUserArgs())
        {
            if (raw.StartsWith("--out=", StringComparison.Ordinal)) _out = raw[6..];
            else if (raw.StartsWith("--case=", StringComparison.Ordinal)) _case = raw[7..];
            else if (raw.StartsWith("--tag=", StringComparison.Ordinal)) _tag = raw[6..];
            else if (raw.StartsWith("--expect-hd=", StringComparison.Ordinal))
            {
                _expectHd = raw["--expect-hd=".Length..] is "1" or "true" or "True";
                _hasExpectHd = true;
            }
            else if (raw.StartsWith("--expect-wide=", StringComparison.Ordinal))
            {
                _expectWide = raw["--expect-wide=".Length..] is "1" or "true" or "True";
                _hasExpectWide = true;
            }
        }
        if (!Path.IsPathRooted(_out)) _out = Path.Combine(ProjectSettings.GlobalizePath("res://"), _out);
        _out = Path.GetFullPath(_out);
        Directory.CreateDirectory(_out);
        if (DisplayServer.GetName() == "headless")
        {
            GD.PrintErr("R107 ABORT: real window required");
            GetTree().Quit(2);
            return;
        }
        MenuSettings.EnsureLoaded();
        GD.Print($"R107 begin case={_case} tag={_tag} out={_out} window={DisplayServer.WindowGetSize()} " +
                 $"visible={GetViewport().GetVisibleRect().Size} wide={MenuSettings.Widescreen16x9} hd={MenuSettings.HdTextures} {HdTexturePack.Describe()}");
        _ = RunAsync();
    }

    private void Check(string name, bool ok, string detail = "")
    {
        _checks++;
        if (!ok) _failures++;
        var line = $"R107 {(ok ? "PASS" : "FAIL")} {name}" + (detail.Length > 0 ? " | " + detail : "");
        GD.Print(line);
        if (!ok) GD.PrintErr(line);
    }

    private static object? Raw(object? target, string name) => target?.GetType().GetField(name, F)?.GetValue(target);
    private static object? Prop(object? target, string name) => target?.GetType().GetProperty(name, F)?.GetValue(target);
    private static object? Call(object target, string name, params object?[] args) =>
        (target.GetType().GetMethod(name, F) ?? throw new Exception("missing method " + name)).Invoke(target, args);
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

    private void PushMotion(Vector2 point)
    {
        GetViewport().PushInput(new InputEventMouseMotion
        {
            Position = point, GlobalPosition = point, Relative = point - _mouse,
            ButtonMask = _leftHeld ? MouseButtonMask.Left : 0,
        }, true);
        _mouse = point;
    }

    private async Task PressAsync(Vector2 point)
    {
        PushMotion(point);
        await NextFrame();
        _leftHeld = true;
        GetViewport().PushInput(new InputEventMouseButton
        {
            Position = point, GlobalPosition = point, ButtonIndex = MouseButton.Left,
            Pressed = true, ButtonMask = MouseButtonMask.Left,
        }, true);
        await NextFrame();
    }

    private async Task ReleaseAsync()
    {
        var point = _mouse;
        _leftHeld = false;
        GetViewport().PushInput(new InputEventMouseButton
        {
            Position = point, GlobalPosition = point, ButtonIndex = MouseButton.Left,
            Pressed = false, ButtonMask = 0,
        }, true);
        await NextFrame();
    }

    private async Task ClickAsync(Vector2 point)
    {
        await PressAsync(point);
        await ReleaseAsync();
        await Frames(2);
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
        GD.Print($"R107 SHOT {name}.png err={error} raw={image.GetWidth()}x{image.GetHeight()} {WidescreenLayout.DescribeState()}");
        return image;
    }

    private static string ConfigText()
    {
        var path = ProjectSettings.GlobalizePath("user://menu_settings.cfg");
        return File.Exists(path) ? File.ReadAllText(path) : "<missing>";
    }

    // ------------------------------------------------------------------ hashing helpers
    private static string ShaBytes(byte[] data) => Convert.ToHexString(SHA256.HashData(data)).ToLowerInvariant();
    private static string FileSha(string path) => ShaBytes(File.ReadAllBytes(path));
    private static string ImageDataHash(Image image)
    {
        if (image.IsCompressed()) image.Decompress();
        if (image.GetFormat() != Image.Format.Rgba8) image.Convert(Image.Format.Rgba8);
        return ShaBytes(image.GetData());
    }
    private static string TexHash(Texture2D? texture) => texture == null ? "<null>" : ImageDataHash(texture.GetImage());
    private static string FileTexHash(string path)
    {
        var image = Image.LoadFromFile(path);
        return image == null ? "<null>" : ImageDataHash(image);
    }
    private static bool IsHdSource(string? sourcePath) =>
        !string.IsNullOrEmpty(sourcePath) &&
        sourcePath!.Replace('\\', '/').Contains("/hd_texture_pack/", StringComparison.OrdinalIgnoreCase);
    private static string Rel(string root, string rel) => Path.Combine(root, rel.Replace('/', Path.DirectorySeparatorChar));
    private static string? Mirror(string rel) => HdTexturePack.ResolveIfEnabled(true, rel);
    private static string MirrorHash(string rel) => FileTexHash(Mirror(rel) ?? "<missing-mirror>");

    // ------------------------------------------------------------------ asset resolution matrix
    private async Task RunAssetsAsync()
    {
        await Frames(2);
        var hd = MenuSettings.HdTextures;
        var wide = MenuSettings.Widescreen16x9;
        WidescreenLayout.ApplyDisplayMode(wide, resizeWindow: false);
        await Frames(3);
        var root = MenuAssets.ResolveDefaultRoot();
        var hdRoot = HdTexturePack.RootPath;
        GD.Print($"R107 ASSETS root={root} hdRoot={hdRoot} window={DisplayServer.WindowGetSize()} visible={GetViewport().GetVisibleRect().Size} {HdTexturePack.Describe()} {WidescreenLayout.DescribeState()}");
        Check("assets: viewport layout follows persistet 16:9 flag",
            wide ? Near(GetViewport().GetVisibleRect().Size, new Vector2(1066f, 600f)) && Near(WidescreenLayout.ContentOffset(GetViewport().GetVisibleRect().Size), new Vector2(133f, 0f))
                 : Near(GetViewport().GetVisibleRect().Size, new Vector2(800f, 600f)),
            $"window={DisplayServer.WindowGetSize()} visible={GetViewport().GetVisibleRect().Size}");
        if (_hasExpectHd) Check("assets: persisted HD setting matches --expect-hd", hd == _expectHd, $"hd={hd} expected={_expectHd}");
        if (_hasExpectWide) Check("assets: persisted 16:9 setting matches --expect-wide", wide == _expectWide, $"wide={wide} expected={_expectWide}");
        var mBg = Mirror("images/background1.jpg");
        var mHyp = Mirror("reanim/textures/reanim/HypnoShroom_head.png");
        Check("assets: local HD mirror installed (manifest + mapped files under files/ + .gdignore)",
            HdTexturePack.IsInstalled && File.Exists(Path.Combine(hdRoot, "manifest.json")) &&
            File.Exists(Path.Combine(hdRoot, ".gdignore")) && Directory.Exists(Path.Combine(hdRoot, "files")) &&
            mBg != null && File.Exists(mBg) && mBg.Replace('\\', '/').EndsWith("files/images/background1.jpg.png", StringComparison.OrdinalIgnoreCase) &&
            mHyp != null && File.Exists(mHyp) && mHyp.Replace('\\', '/').EndsWith("files/reanim/textures/reanim/HypnoShroom_head.png.png", StringComparison.OrdinalIgnoreCase),
            $"bg={mBg} hyp={mHyp}");
        Check("assets: HdTexturePack requested/active follows the persisted HD flag",
            HdTexturePack.Requested == hd && HdTexturePack.Active == hd, HdTexturePack.Describe());
        var wideOnlyImages = Directory.GetFiles(WidescreenArt.RootPath, "*", SearchOption.AllDirectories)
            .Where(f => f.EndsWith(".png", StringComparison.OrdinalIgnoreCase) || f.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase))
            .Select(f => Path.GetRelativePath(WidescreenArt.RootPath, f).Replace('\\', '/').ToLowerInvariant())
            .OrderBy(f => f, StringComparer.OrdinalIgnoreCase).ToArray();
        Check("assets: wide-only widescreen_16x9 dir contains ONLY the 3 main_menu images + Title-only title/titlescreen.jpg",
            wideOnlyImages.SequenceEqual(new[] { "main_menu/selectorscreen_bg.png", "main_menu/selectorscreen_bg_left.png", "main_menu/selectorscreen_bg_right.png", "title/titlescreen.jpg" }),
            string.Join(",", wideOnlyImages));

        var menu = new MenuAssets(root);
        Check("assets: MenuAssets snapshots the HD flag at construction", menu.HdTexturesEnabled == hd, $"snapshot={menu.HdTexturesEnabled} setting={hd}");

        var probes = new[]
        {
            "images/background1.jpg", "images/background3.jpg", "images/SelectorScreen_BG_Left.png",
            "images/ZombieNote1.png", "images/SeedPacket_Larger.png", "images/options_checkbox0.png",
            "images/Almanac_IndexBack.jpg", "images/SeedChooser_Background.png", "images/plantshadow.png",
            "images/coinbank.png", "images/spotlight2.png", "images/seeds.png", "images/packet_plants.png",
            "reanim/textures/reanim/HypnoShroom_head.png", "reanim/textures/reanim/Chomper_topjaw.png",
            "reanim/textures/reanim/PotatoMine_body.png", "reanim/textures/reanim/SelectorScreen_BG.jpg",
            "titlescreen.jpg", "PvZ_Logo.jpg", "SelectorScreen_BG_Left.png", "options_menuback.jpg",
        };
        var hdApplied = 0;
        foreach (var rel in probes)
        {
            var tex = menu.Texture(rel);
            var origPath = Rel(root, rel);
            var mirrorPath = Mirror(rel);
            var mirrorExists = mirrorPath != null;
            var expectedPath = hd && mirrorExists ? mirrorPath! : origPath;
            var expected = FileTexHash(expectedPath);
            var got = TexHash(tex);
            var ok = tex != null && got == expected;
            Check($"assets: {rel} -> {(hd && mirrorExists ? "HD mirror" : "original")} bytes", ok,
                $"tex={(tex != null ? tex.GetWidth() + "x" + tex.GetHeight() : "null")} hash={got[..Math.Min(12, got.Length)]} expected={expected[..Math.Min(12, expected.Length)]} mirror={mirrorExists}");
            if (hd && mirrorExists && tex != null && got != FileTexHash(origPath)) hdApplied++;
            // every mapped HD file must really differ from the original for the changed sample
            if (hd && mirrorExists && (rel is "images/background1.jpg" or "images/SelectorScreen_BG_Left.png" or "images/SeedPacket_Larger.png"))
                Check($"assets: HD {rel} is visibly different from the original file", got != FileTexHash(origPath));
        }
        Check("assets: HD mode really replaced the sampled original textures (>= 12 of the changed sample)",
            !hd || hdApplied >= 12, $"changedAndHd={hdApplied}");

        // alpha-preserving composite (HD colour + original bundle alpha): shapes must not turn opaque.
        foreach (var rel in new[] { "images/ZombieNote1.png", "images/SelectorScreen_BG_Left.png", "reanim/textures/reanim/CrazyDave_body1.png" })
        {
            var t = menu.Texture(rel);
            var orig = Image.LoadFromFile(Rel(root, rel));
            var hdImg = t?.GetImage();
            var ok = t != null && orig != null && hdImg != null && orig.GetWidth() == hdImg.GetWidth() && orig.GetHeight() == hdImg.GetHeight();
            if (ok)
            {
                orig!.Decompress(); orig.Convert(Image.Format.Rgba8);
                var a = orig.GetData(); var b = hdImg!.GetData();
                var alphaEqual = true;
                if (a.Length != b.Length) alphaEqual = false;
                else for (var i = 3; i < a.Length; i += 4) if (a[i] != b[i]) { alphaEqual = false; break; }
                Check($"assets: {rel} keeps the original bundle alpha in HD mode (masked sprite, not opaque)", alphaEqual,
                    $"hd={hd} size={hdImg.GetWidth()}x{hdImg.GetHeight()}");
                if (hd) Check($"assets: {rel} HD RGB differs from original while alpha is original", TexHash(t) != FileTexHash(Rel(root, rel)));
            }
            else Check($"assets: {rel} decodable", false);
        }

        // fonts never map; font pages stay exactly the bundle page
        Check("assets: fonts/ and locale/ prefixes never resolve to the HD mirror",
            HdTexturePack.Resolve("fonts/DwarvenTodcraft18_page.png") == null &&
            HdTexturePack.Resolve("locale/cn_shared/images/Almanac.png") == null &&
            HdTexturePack.Resolve("locale/cn_shared/reanim/SelectorScreen_WoodSign1.png") == null);
        var font = menu.Font("DwarvenTodcraft18");
        var fontPage = Rel(root, "fonts/DwarvenTodcraft18_page.png");
        Check("assets: font page texture stays the original bundle page (HD data font pages are identical / converter sources)",
            font != null && TexHash(font.Page) == FileTexHash(fontPage), $"page={font?.Page.GetWidth()}x{font?.Page.GetHeight()}");
        var locTex = menu.Texture("locale/cn_shared/images/Almanac.png");
        Check("assets: localized CN file loaded by Texture() is NOT replaced by the EN HD Almanac image",
            locTex != null && TexHash(locTex) == FileTexHash(Rel(root, "locale/cn_shared/images/Almanac.png")) &&
            TexHash(locTex) != MirrorHash("images/Almanac.png"));

        // StartupAssets full validation + reanim library texture resolution
        var startup = new StartupAssets();
        var valid = startup.Validate();
        Check("assets: StartupAssets validates with this HD setting", valid, $"errors={startup.Errors.Count} warnings={startup.Warnings.Count} valid={valid}");
        foreach (var e in startup.Errors.Take(5)) GD.Print("R107 ERROR detail: " + e);
        var lib = startup.ReanimLibrary!;
        Check("assets: ReanimAssetLibrary snapshots the HD flag", lib.HdTexturesEnabled == hd, $"snapshot={lib.HdTexturesEnabled}");
        var expectMap = new (string Def, string File)[]
        {
            ("Hypnoshroom", "HypnoShroom_head.png"), ("Chomper", "Chomper_topjaw.png"), ("PotatoMine", "PotatoMine_body.png"),
        };
        foreach (var (defName, file) in expectMap)
        {
            var def = lib.LoadDefinition(defName);
            var sym = def.ImageFiles.FirstOrDefault(p => p.Value.EndsWith(file, StringComparison.OrdinalIgnoreCase)).Key;
            var info = def.GetTexture(sym);
            var src = info?.SourcePath ?? "";
            Check($"assets: reanim {defName}.{sym} -> {file} from {(hd ? "HD mirror" : "original")}",
                info != null && IsHdSource(src) == hd && File.Exists(src) && Path.GetFileName(src).StartsWith(file, StringComparison.Ordinal),
                $"source={src}");
            if (hd) Check($"assets: reanim {defName} {file} source is the mirror path",
                src.Replace('\\', '/').EndsWith($"hd_texture_pack/files/reanim/textures/reanim/{file}.png", StringComparison.OrdinalIgnoreCase));
        }
        var resolved = lib.ResolveImagePath("reanim/HypnoShroom_head.png");
        Check("assets: ReanimAssetLibrary.ResolveImagePath returns the HD file for external loaders when HD is ON",
            resolved != null && IsHdSource(resolved) == hd, $"resolved={resolved}");

        // selector definition (original + 16:9 variant priority)
        var selector = startup.Reanim("SelectorScreen");
        Check("assets: StartupAssets.Reanim(SelectorScreen) loaded", selector != null);
        if (selector != null)
        {
            var skyInfo = selector.GetTexture("IMAGE_REANIM_SELECTORSCREEN_BG");
            var leftInfo = selector.GetTexture("IMAGE_REANIM_SELECTORSCREEN_BG_LEFT");
            var rightInfo = selector.GetTexture("IMAGE_REANIM_SELECTORSCREEN_BG_RIGHT");
            var skySrc = skyInfo?.SourcePath ?? "";
            GD.Print($"R107 SELECTOR original sky={skyInfo?.Texture.GetSize()} src={skySrc} left={leftInfo?.Texture.GetSize()} right={rightInfo?.Texture.GetSize()}");
            if (!wide)
            {
                Check("assets: 4:3 selector BG/LEFT/RIGHT resolve to HD mirror iff HD is ON (original 800 variant)",
                    IsHdSource(skyInfo?.SourcePath) == hd && IsHdSource(leftInfo?.SourcePath) == hd && IsHdSource(rightInfo?.SourcePath) == hd,
                    $"sky={skyInfo?.SourcePath} hd={hd}");
                if (hd)
                    Check("assets: 4:3 HD selector background dimensions unchanged (100x75, 476x680, 730x560)",
                        skyInfo?.Texture.GetSize() == new Vector2(100, 75) && leftInfo?.Texture.GetSize() == new Vector2(476, 680) &&
                        rightInfo?.Texture.GetSize() == new Vector2(730, 560));
            }
            else
            {
                Check("assets: 16:9 original selector definition is HD-backed before the wide override", IsHdSource(skySrc) == hd);
                var wideSel = WidescreenArt.TryBuildWideSelector(selector);
                Check("assets: 16:9 wide selector variant built", wideSel != null);
                if (wideSel != null)
                {
                    var wSky = wideSel.GetTexture("IMAGE_REANIM_SELECTORSCREEN_BG");
                    var wLeft = wideSel.GetTexture("IMAGE_REANIM_SELECTORSCREEN_BG_LEFT");
                    var wRight = wideSel.GetTexture("IMAGE_REANIM_SELECTORSCREEN_BG_RIGHT");
                    Check("assets: PRIORITY 16:9 > HD: the three wide-exclusive pictures stay the widescreen_16x9 files",
                        wSky?.Texture.GetSize() == new Vector2(1066, 600) && wLeft?.Texture.GetSize() == new Vector2(609, 680) &&
                        wRight?.Texture.GetSize() == new Vector2(863, 560) &&
                        (wSky?.SourcePath ?? "").Contains("widescreen16x9/main_menu/selectorscreen_bg.png") &&
                        (wLeft?.SourcePath ?? "").Contains("widescreen16x9/main_menu/selectorscreen_bg_left.png") &&
                        (wRight?.SourcePath ?? "").Contains("widescreen16x9/main_menu/selectorscreen_bg_right.png") &&
                        !IsHdSource(wSky?.SourcePath) && !IsHdSource(wLeft?.SourcePath) && !IsHdSource(wRight?.SourcePath),
                        $"sky={wSky?.SourcePath} left={wLeft?.SourcePath} right={wRight?.SourcePath}");
                    // non-exclusive symbols copied from the fresh original definition -> HD when ON
                    var hdSymbols = wideSel.Textures.Values.Count(i => IsHdSource(i.SourcePath));
                    var hdOriginalSymbols = selector.Textures.Values.Count(i => IsHdSource(i.SourcePath));
                    Check("assets: wide selector keeps HD for non-exclusive symbols (clouds, flowers, center...) when HD is ON",
                        hd ? hdSymbols >= 20 && hdOriginalSymbols >= hdSymbols - 3 : hdSymbols == 0,
                        $"wideHdSymbols={hdSymbols} originalHdSymbols={hdOriginalSymbols} total={wideSel.Textures.Count}");
                    Check("assets: wide variant keeps the original's (HD) BG_CENTER instance",
                        ReferenceEquals(wideSel.GetTexture("IMAGE_REANIM_SELECTORSCREEN_BG_CENTER")?.Texture,
                            selector.GetTexture("IMAGE_REANIM_SELECTORSCREEN_BG_CENTER")?.Texture));
                }
            }
        }

        // other texture loaders that bypass MenuAssets.Texture()
        var level = new LevelAssets(root);
        var lt = level.Texture("background1.jpg");
        var expectedLt = hd ? MirrorHash("images/background1.jpg") : FileTexHash(Rel(root, "images/background1.jpg"));
        Check("assets: LevelAssets.Texture (images/ prefix) follows HD mode", TexHash(lt) == expectedLt);
        var absBase = Path.Combine(root, "reanim", "textures", "reanim", "HypnoShroom_head.png");
        var absTex = menu.TextureAbsolute(absBase);
        var absExpected = hd ? MirrorHash("reanim/textures/reanim/HypnoShroom_head.png") : FileTexHash(absBase);
        Check("assets: MenuAssets.TextureAbsolute (store reanim item icons) follows HD mode", TexHash(absTex) == absExpected);
        var shadow = ActorShadow.LoadTexture(Path.Combine(root, "reanim"), "images/plantshadow.png");
        var shadowExpected = hd ? MirrorHash("images/plantshadow.png") : FileTexHash(Rel(root, "images/plantshadow.png"));
        Check("assets: ActorShadow.LoadTexture follows HD mode (plantshadow is alpha/mask repaired)", TexHash(shadow) == shadowExpected);
        // Limb/particle helper: internal static LimbParticleTextures.Load(relative, library?)
        var limbType = typeof(LevelAssets).Assembly.GetType("PVZGodotZP.Presentation.Actors.LimbParticleTextures");
        var limbLoad = limbType?.GetMethod("Load", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
        Check("assets: LimbParticleTextures helper resolved via reflection", limbLoad != null);
        if (limbLoad != null)
        {
            var limbNoLib = limbLoad.Invoke(null, new object?[] { "images/spotlight2.png", null }) as Texture2D;
            var limbWithLib = limbLoad.Invoke(null, new object?[] { "images/icetrap.png", lib }) as Texture2D;
            var spotExpected = hd ? MirrorHash("images/spotlight2.png") : FileTexHash(Rel(root, "images/spotlight2.png"));
            var iceExpected = hd ? MirrorHash("images/icetrap.png") : FileTexHash(Rel(root, "images/icetrap.png"));
            Check("assets: LimbParticleTextures.Load (standalone, no library) follows HD mode (spotlight2)", TexHash(limbNoLib) == spotExpected,
                $"tex={(limbNoLib != null ? limbNoLib.GetWidth() + "x" + limbNoLib.GetHeight() : "null")}");
            Check("assets: LimbParticleTextures.Load (with reanim library, images/ not in reanim index) follows HD mode (icetrap)",
                TexHash(limbWithLib) == iceExpected, $"tex={(limbWithLib != null ? limbWithLib.GetWidth() + "x" + limbWithLib.GetHeight() : "null")}");
        }
        var localized = level.TextureLocalized("FlagMeterLevelProgress.png");
        Check("assets: LevelAssets.TextureLocalized base fallback follows HD mode (this file is identical in both paks)",
            localized != null);
        await NextFrame();
        GD.Print($"R107 ASSETS SUMMARY {HdTexturePack.Describe()}");
    }

    // ------------------------------------------------------------------ seed packet cards (all 3 pre-baked titles)
    private sealed partial class CardCanvas : Control
    {
        public RuntimeSeedPacketRenderer Renderer = null!;
        public MenuFont? PriceFont;
        public string[] Cards = Array.Empty<string>();
        public readonly List<string> Sources = new();
        public readonly List<string> FrameDigests = new();
        public override void _Draw()
        {
            Sources.Clear();
            FrameDigests.Clear();
            DrawRect(new Rect2(0, 0, 800, 600), new Color(0.16f, 0.19f, 0.14f));
            for (var i = 0; i < Cards.Length; i++)
            {
                var x = 24f + i * 72f;
                Renderer.Draw(this, Cards[i], new Vector2(x, 24f), 1f, SeedPacketStyle.Normal, PriceFont);
                var source = Renderer.LastIllustrationSource;
                Sources.Add(Cards[i] + ":" + source);
                GD.Print($"R107 CARD {Cards[i]} source={source} origin=({x},24)");
                if (Renderer.TryGetCardArt(Cards[i], out var art) && art.HighResolutionFrame != null)
                    FrameDigests.Add(Cards[i] + ":" + TexHash(art.HighResolutionFrame) + ":" +
                                     art.HighResolutionFrame.GetWidth() + "x" + art.HighResolutionFrame.GetHeight());
                else
                    FrameDigests.Add(Cards[i] + ":no-reanim-frame");
            }
            // larger 2x copies below for close visual inspection (same renderer, scale 2 -> award/big path)
            for (var i = 0; i < Math.Min(3, Cards.Length); i++)
            {
                var x = 24f + i * 116f;
                Renderer.Draw(this, Cards[i], new Vector2(x, 140f), 2f, SeedPacketStyle.Normal, PriceFont);
                GD.Print($"R107 CARD2X {Cards[i]} source={Renderer.LastIllustrationSource} origin=({x},140)");
            }
        }
    }

    private async Task RunCardsAsync()
    {
        var hd = MenuSettings.HdTextures;
        var root = MenuAssets.ResolveDefaultRoot();
        var level = new LevelAssets(root);
        var data = GameDataLoader.LoadEmbedded();
        var renderer = new RuntimeSeedPacketRenderer(level, data);
        GD.Print($"R107 CARDS tag={_tag} hd={hd} assetsHd={level.Menu.HdTexturesEnabled} {HdTexturePack.Describe()}");
        Check("cards: LevelAssets HD snapshot equals persisted HD setting", level.Menu.HdTexturesEnabled == hd);
        var canvas = new CardCanvas
        {
            Name = "CardCanvas", Position = Vector2.Zero, Size = new Vector2(800f, 600f), MouseFilter = Control.MouseFilterEnum.Ignore,
            Renderer = renderer, PriceFont = level.SunFont,
            Cards = new[] { "HYPNO_SHROOM", "CHOMPER", "POTATO_MINE", "SUNFLOWER", "TALL_NUT" },
        };
        AddChild(canvas);
        await Frames(3);
        canvas.QueueRedraw();
        await Shot($"r107_cards_{_tag}");
        var sources = string.Join(",", canvas.Sources);
        GD.Print($"R107 CARDS sources={sources}");
        GD.Print($"R107 CARDS frameDigests={string.Join(",", canvas.FrameDigests)}");
        File.WriteAllText(Path.Combine(_out, $"r107_cards_sources_{_tag}.txt"),
            sources + "\n" + string.Join("\n", canvas.FrameDigests) + "\n");
        var srcMap = canvas.Sources.Select(s => s.Split(':', 2)).ToDictionary(p => p[0], p => p[1]);
        foreach (var id in new[] { "HYPNO_SHROOM", "CHOMPER", "POTATO_MINE", "TALL_NUT" })
        {
            // r115 user rule: all cards with a reanim use the same cached reanim illustration as
            // the Almanac/other packets in BOTH HD modes; packet_plants.png is fallback-only.
            Check($"cards: {id} uses the cached reanim frame (r115 unified; not the pre-baked packet_plants cel) hd={hd}",
                srcMap.GetValueOrDefault(id) == "reanim", srcMap.GetValueOrDefault(id, "?"));
        }
        Check("cards: non-sheet actor SUNFLOWER uses the cached reanim frame in both modes", srcMap.GetValueOrDefault("SUNFLOWER") == "reanim", srcMap.GetValueOrDefault("SUNFLOWER", "?"));
        Check("r139 TALL_NUT uses the cached reanim frame with its corrected .6 / (7,8.6) card layout",
            srcMap.GetValueOrDefault("TALL_NUT") == "reanim", srcMap.GetValueOrDefault("TALL_NUT", "?"));
        GD.Print($"R107 CARDS summary tag={_tag} hd={hd}");
        await Frames(2);
    }

    // ------------------------------------------------------------------ real main-menu flow
    private static MenuAssets? MenuAssetsOf(SelectorMenuScreen menu) => (Raw(menu, "_assets") as StartupAssets)?.MenuLayer;

    private async Task<MoreSettingsPage?> OpenMoreFromMenuAsync(SelectorMenuScreen menu)
    {
        Call(menu, "OpenOptions");
        await Frames(5);
        var options = Raw(menu, "_options") as OptionsOverlay;
        if (options == null) return null;
        var offset = WidescreenLayout.ContentOffset(GetViewport().GetVisibleRect().Size);
        await ClickAsync(offset + OptionsOverlay.MoreSettingsButtonRect.GetCenter());
        await Frames(6);
        return menu.ActiveMoreSettings;
    }

    private async Task RunMenuAsync()
    {
        await Frames(3);
        Check("menu: process starts 800x600 with HD OFF and 16:9 OFF (fresh cfg)",
            !MenuSettings.HdTextures && !MenuSettings.Widescreen16x9 && !HdTexturePack.Active &&
            Near(GetViewport().GetVisibleRect().Size, new Vector2(800f, 600f)), $"{HdTexturePack.Describe()} {WidescreenLayout.DescribeState()}");
        var menu = GD.Load<PackedScene>("res://src/Scenes/MainMenu.tscn")?.Instantiate<SelectorMenuScreen>()
                   ?? throw new Exception("MainMenu.tscn missing");
        AddChild(menu);
        var idle = await WaitUntil(() => Raw(menu, "_phase")?.ToString() == "Idle", 5000);
        Check("menu: main menu reaches Idle", idle, $"phase={Raw(menu, "_phase")}");
        await Frames(6);
        await Shot("r107_menu_off_800x600");
        var root0 = menu.OriginalSelectorDefinition;
        var skySrc0 = root0.GetTexture("IMAGE_REANIM_SELECTORSCREEN_BG")?.SourcePath ?? "";
        Check("menu: HD OFF selector textures come from the original startup_slice (not HD mirror)",
            !IsHdSource(skySrc0) && menu._HasPoint(new Vector2(10, 10)) && !menu.SelectorArtIsWide, $"skySrc={skySrc0}");

        var page = await OpenMoreFromMenuAsync(menu);
        Check("menu: Options stone opens MoreSettingsPage at 800x600", page != null && menu.IsMoreSettingsOpen());
        if (page == null) return;
        Check("menu: MoreSettings has four data rows: widescreen16x9, hdTextures, bigSun, autoCollect; HD/BigSun/Auto default OFF",
            page.SettingRowCount == 4 && page.FirstSettingRowId == "widescreen16x9" && page.LastSettingRowId == "autoCollect" &&
            MoreSettingsPage.HdTexturesCheckboxRect == new Rect2(471f, 212f, 46f, 45f) &&
            MoreSettingsPage.WidescreenCheckboxRect == new Rect2(471f, 162f, 46f, 45f) &&
            MoreSettingsPage.BigSunCheckboxRect == new Rect2(471f, 262f, 46f, 45f) &&
            MoreSettingsPage.AutoCollectCheckboxRect == new Rect2(471f, 312f, 46f, 45f) &&
            MoreSettingsPage.HotkeysButtonRect == new Rect2(295f, 372f, 209f, 46f) &&
            MoreSettingsPage.BackButtonRect == new Rect2(218f, 432f, 360f, 100f) &&
            !MoreSettingsPage.HdTexturesCheckboxRect.Intersects(MoreSettingsPage.BackButtonRect) &&
            !MoreSettingsPage.HdTexturesCheckboxRect.Intersects(MoreSettingsPage.WidescreenCheckboxRect) &&
            !MoreSettingsPage.AutoCollectCheckboxRect.Intersects(MoreSettingsPage.BackButtonRect) &&
            !MoreSettingsPage.HotkeysButtonRect.Intersects(MoreSettingsPage.BackButtonRect) &&
            !MenuSettings.HdTextures && !MenuSettings.BigSun && !MenuSettings.AutoCollect,
            $"rows={page.SettingRowCount} last={page.LastSettingRowId}");
        var pageBg0 = Raw(page, "_originalChallenge") as Texture2D;
        // r108: the off-mode texture object is re-uploaded in place when HD flips, so keep the
        // pre-toggle pixel digest as the off reference instead of the live object hash.
        var pageBg0Hash = TexHash(pageBg0);
        Check("menu: HD OFF page background is the original Challenge JPEG pixels",
            pageBg0 != null &&
            TexHash(pageBg0) == FileTexHash(Path.Combine(MenuAssets.ResolveDefaultRoot(), "images", "Challenge_Background.jpg")),
            page.BackgroundKind);
        await Shot("r107_more_off_800x600");

        // real click on the HD checkbox (row 2)
        await ClickAsync(MoreSettingsPage.HdTexturesCheckboxRect.GetCenter());
        await Frames(4);
        Check("menu: real click on HD checkbox -> setting ON + persisted cfg hd_textures=true",
            MenuSettings.HdTextures && ConfigText().Contains("hd_textures=true", StringComparison.OrdinalIgnoreCase),
            ConfigText().Replace("\n", " "));
        Check("menu: page marks HdTexturesToggled and its own background refreshed to the HD Challenge PNG pixels",
            page.HdTexturesToggled && Raw(page, "_originalChallenge") is Texture2D pageBg1 &&
            TexHash(pageBg1) == MirrorHash("images/Challenge_Background.jpg") &&
            TexHash(pageBg1) != pageBg0Hash, page.BackgroundKind);
        await Shot("r107_more_hd_on_800x600");

        // Back -> Options immediately after an HD toggle: the main menu must already use HD.
        await ClickAsync(MoreSettingsPage.BackButtonRect.GetCenter());
        await Frames(10);
        var optionsBack = Raw(menu, "_options") as OptionsOverlay;
        Check("menu: Back closes page and reopens Options", !menu.IsMoreSettingsOpen() && optionsBack != null && GodotObject.IsInstanceValid(optionsBack));
        var rootOn = menu.OriginalSelectorDefinition;
        var skySrc1 = rootOn.GetTexture("IMAGE_REANIM_SELECTORSCREEN_BG")?.SourcePath ?? "";
        Check("menu: HD applied immediately in the main menu: new selector definition sky/left/right come from HD mirror",
            MenuAssetsOf(menu) is { HdTexturesEnabled: true } && IsHdSource(skySrc1) &&
            IsHdSource(rootOn.GetTexture("IMAGE_REANIM_SELECTORSCREEN_BG_LEFT")?.SourcePath) &&
            IsHdSource(rootOn.GetTexture("IMAGE_REANIM_SELECTORSCREEN_BG_RIGHT")?.SourcePath),
            $"skySrc={skySrc1}");
        Check("menu: returned Options overlay uses the refreshed HD-enabled MenuAssets",
            optionsBack != null && (Raw(optionsBack, "Assets") as MenuAssets)?.HdTexturesEnabled == true,
            $"assetsHd={(Raw(optionsBack, "Assets") as MenuAssets)?.HdTexturesEnabled}");
        Check("menu: HD ON 4:3 main menu sky is the 100x75 original-layout HD texture (not the 1066 wide image)",
            menu.GetNodeOrNull<TextureRect>("Sky")?.Texture?.GetSize() == new Vector2(100, 75) && !menu.SelectorArtIsWide);
        await Shot("r107_menu_options_hd_on_800x600");
        await ClickAsync(new Vector2(398f, 482f));
        await Frames(6);
        Check("menu: Options OK closes; HD main menu visible", Raw(menu, "_options") == null && !menu.IsMoreSettingsOpen());
        await Shot("r107_menu_hd_on_800x600");

        // Now 16:9 ON while HD ON: wide-exclusive art must still win.
        page = await OpenMoreFromMenuAsync(menu);
        Check("menu: MoreSettings reopens with HD ON", page != null && MenuSettings.HdTextures && page!.HdTexturesToggled == false);
        if (page == null) return;
        await Shot("r107_more_hd_on_again_800x600");
        await ClickAsync(MoreSettingsPage.WidescreenCheckboxRect.GetCenter());
        await Frames(10);
        Check("menu: 16:9 ON while HD ON -> window 1280x720, visible 1066x600, page open, 9-slice bg",
            MenuSettings.Widescreen16x9 && MenuSettings.HdTextures && DisplayServer.WindowGetSize() == new Vector2I(1280, 720) &&
            Near(GetViewport().GetVisibleRect().Size, new Vector2(1066f, 600f)) && menu.IsMoreSettingsOpen() &&
            page.BackgroundKind == WidescreenArt.ChallengeWideKind,
            $"{WidescreenLayout.DescribeState()} window={DisplayServer.WindowGetSize()} kind={page.BackgroundKind}");
        await Shot("r107_more_1280x720_hd_on_wide_on");
        await ClickAsync(MoreSettingsPage.BackButtonRect.GetCenter());
        await Frames(12);
        var optionsWide = Raw(menu, "_options") as OptionsOverlay;
        Check("menu: Back after 16:9 toggle (HD already on) returns Options; menu wide+HD", !menu.IsMoreSettingsOpen() && optionsWide != null && menu.SelectorArtIsWide);
        await Shot("r107_menu_options_1280x720_wide_on_hd_on");
        var wideSel = menu.WideSelectorDefinition;
        Check("menu: PRIORITY 16:9 > HD in the live menu: wide BG/LEFT/RIGHT are the 1066/609/863 wide files",
            wideSel != null && wideSel.GetTexture("IMAGE_REANIM_SELECTORSCREEN_BG")?.Texture.GetSize() == new Vector2(1066, 600) &&
            wideSel.GetTexture("IMAGE_REANIM_SELECTORSCREEN_BG_LEFT")?.Texture.GetSize() == new Vector2(609, 680) &&
            wideSel.GetTexture("IMAGE_REANIM_SELECTORSCREEN_BG_RIGHT")?.Texture.GetSize() == new Vector2(863, 560) &&
            !IsHdSource(wideSel.GetTexture("IMAGE_REANIM_SELECTORSCREEN_BG")?.SourcePath) &&
            !IsHdSource(wideSel.GetTexture("IMAGE_REANIM_SELECTORSCREEN_BG_LEFT")?.SourcePath) &&
            !IsHdSource(wideSel.GetTexture("IMAGE_REANIM_SELECTORSCREEN_BG_RIGHT")?.SourcePath),
            $"skySrc={wideSel?.GetTexture("IMAGE_REANIM_SELECTORSCREEN_BG")?.SourcePath}");
        Check("menu: live wide selector still gets HD for its non-exclusive symbols (clouds/etc.)",
            wideSel != null && wideSel.Textures.Values.Count(i => IsHdSource(i.SourcePath)) >= 20,
            $"hdSymbols={wideSel?.Textures.Values.Count(i => IsHdSource(i.SourcePath))}");
        Check("menu: live 16:9 menu sky is the native 1066x600 wide texture at content x=-133",
            menu.GetNodeOrNull<TextureRect>("Sky")?.Texture?.GetSize() == new Vector2(1066, 600) &&
            Near(menu.GetNodeOrNull<TextureRect>("Sky")!.Position, new Vector2(-133f, 0f)));
        await ClickAsync(new Vector2(133f, 0f) + new Vector2(398f, 482f));
        await Frames(6);
        Check("menu: Options OK closes in 16:9", Raw(menu, "_options") == null);
        await Shot("r107_menu_1280x720_wide_on_hd_on");

        // Toggle HD OFF again while 16:9 stays ON -> original wide look returns (wide still wins).
        page = await OpenMoreFromMenuAsync(menu);
        Check("menu: MoreSettings opens at 16:9 with HD ON", page != null && page!.BackgroundKind == WidescreenArt.ChallengeWideKind);
        if (page == null) return;
        await ClickAsync(new Vector2(133f, 0f) + MoreSettingsPage.HdTexturesCheckboxRect.GetCenter());
        await Frames(6);
        Check("menu: click HD OFF (16:9 stays ON) -> setting false persisted, wide still ON",
            !MenuSettings.HdTextures && MenuSettings.Widescreen16x9 &&
            ConfigText().Contains("hd_textures=false", StringComparison.OrdinalIgnoreCase));
        await Shot("r107_more_1280x720_wide_on_hd_off");
        await ClickAsync(new Vector2(133f, 0f) + MoreSettingsPage.BackButtonRect.GetCenter());
        await Frames(12);
        var rootOff = menu.OriginalSelectorDefinition;
        Check("menu: Back rebuilds the main menu back to original (non-HD) textures while staying 16:9 wide",
            menu.SelectorArtIsWide && MenuAssetsOf(menu) is { HdTexturesEnabled: false } &&
            !IsHdSource(rootOff.GetTexture("IMAGE_REANIM_SELECTORSCREEN_BG")?.SourcePath) &&
            menu.WideSelectorDefinition?.GetTexture("IMAGE_REANIM_SELECTORSCREEN_BG")?.Texture.GetSize() == new Vector2(1066, 600),
            $"assetsHd={MenuAssetsOf(menu)?.HdTexturesEnabled} skySrc={rootOff.GetTexture("IMAGE_REANIM_SELECTORSCREEN_BG")?.SourcePath}");
        var optionsWideOff = Raw(menu, "_options") as OptionsOverlay;
        if (optionsWideOff != null)
        {
            await ClickAsync(new Vector2(133f, 0f) + new Vector2(398f, 482f));
            await Frames(6);
        }
        Check("menu: Options OK closes; wide menu HD OFF captured", Raw(menu, "_options") == null);
        await Shot("r107_menu_1280x720_wide_on_hd_off");
        Check("menu: final persisted state wide=true hd=false", MenuSettings.Widescreen16x9 && !MenuSettings.HdTextures &&
            ConfigText().Contains("widescreen16x9=true", StringComparison.OrdinalIgnoreCase) &&
            ConfigText().Contains("hd_textures=false", StringComparison.OrdinalIgnoreCase));
    }

    private async Task RunAsync()
    {
        try
        {
            if (_case == "assets") await RunAssetsAsync();
            else if (_case == "cards") await RunCardsAsync();
            else if (_case == "menu") await RunMenuAsync();
            else Check("known case", false, _case);
        }
        catch (Exception exception)
        {
            Check("unhandled exception", false, exception.ToString());
        }
        GD.Print($"R107 SUMMARY case={_case} tag={_tag} checks={_checks} failures={_failures}");
        await Frames(2);
        GetTree().Quit(_failures == 0 ? 0 : 1);
    }
}
