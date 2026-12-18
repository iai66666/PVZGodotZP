using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Threading.Tasks;
using Godot;
using PVZGodotZP.Core;
using PVZGodotZP.Level;
using PVZGodotZP.Presentation.Actors;
using PVZGodotZP.Presentation.Reanim;
using PVZGodotZP.UI;
using PVZGodotZP.UI.Menus;

namespace PVZGodotZP.Dev;

/// <summary>
/// r108 HD-fix probe (real window).
///   --case=roots : candidate-root / manifest validation checks for the launched run shape.
///                  Optional --expect-root=PATH --expect-installed=0|1 --expect-candidate=PATH
///                  --sim-startup=PATH --sim-exe=PATH (candidate-list diagnostics only).
///   --case=live  : real 1-1 LevelScene. Pauses via the pause menu, opens MoreSettings through a
///                  real click, flips HD, verifies same Texture2D objects changed pixels without
///                  ticking the runtime / consuming RNG, resumes the SAME level and captures
///                  before/after screenshots; flips HD back in the same level.
/// </summary>
public partial class R108HdFixProbe : Node2D
{
    private const BindingFlags F = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;
    private string _out = "work/r108-hd-fix/out/probe";
    private string _case = "roots";
    private string _tag = "run";
    private string _expectRoot = "";
    private string _expectCandidate = "";
    private string _simStartup = "";
    private string _simExe = "";
    private bool _hasExpectInstalled;
    private bool _expectInstalled;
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
            else if (raw.StartsWith("--expect-root=", StringComparison.Ordinal)) _expectRoot = raw["--expect-root=".Length..];
            else if (raw.StartsWith("--expect-candidate=", StringComparison.Ordinal)) _expectCandidate = raw["--expect-candidate=".Length..];
            else if (raw.StartsWith("--sim-startup=", StringComparison.Ordinal)) _simStartup = raw["--sim-startup=".Length..];
            else if (raw.StartsWith("--sim-exe=", StringComparison.Ordinal)) _simExe = raw["--sim-exe=".Length..];
            else if (raw.StartsWith("--expect-installed=", StringComparison.Ordinal))
            {
                _expectInstalled = raw["--expect-installed=".Length..] is "1" or "true" or "True";
                _hasExpectInstalled = true;
            }
        }
        if (!Path.IsPathRooted(_out)) _out = Path.Combine(ProjectSettings.GlobalizePath("res://"), _out);
        _out = Path.GetFullPath(_out);
        Directory.CreateDirectory(_out);
        if (DisplayServer.GetName() == "headless")
        {
            GD.PrintErr("R108 ABORT: real window required");
            GetTree().Quit(2);
            return;
        }
        MenuSettings.EnsureLoaded();
        GD.Print($"R108 begin case={_case} tag={_tag} out={_out} window={DisplayServer.WindowGetSize()} " +
                 $"visible={GetViewport().GetVisibleRect().Size} hd={MenuSettings.HdTextures} {HdTexturePack.Describe()} " +
                 $"startupRoot={MenuAssets.ResolveRoot(null)}");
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
    private static Rect2 StaticRect(Type type, string name)
    {
        var field = type.GetField(name, F | BindingFlags.Static);
        if (field != null && field.GetValue(null) is Rect2 rect) return rect;
        var prop = type.GetProperty(name, F | BindingFlags.Static);
        if (prop != null && prop.GetValue(null) is Rect2 propRect) return propRect;
        throw new Exception("missing static rect " + name);
    }
    private static bool Near(Vector2 a, Vector2 b, float eps = 0.01f) => MathF.Abs(a.X - b.X) <= eps && MathF.Abs(a.Y - b.Y) <= eps;
    private static bool PathEquals(string a, string b) =>
        string.Equals(Path.GetFullPath(a).TrimEnd('\\', '/'), Path.GetFullPath(b).TrimEnd('\\', '/'), StringComparison.OrdinalIgnoreCase);

    private async Task NextFrame() => await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    private async Task Frames(int n) { for (var i = 0; i < n; i++) await NextFrame(); }
    private async Task<bool> WaitUntil(Func<bool> condition, int maxFrames = 8000)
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
        GD.Print($"R108 SHOT {name}.png err={error} raw={image.GetWidth()}x{image.GetHeight()}");
        return image;
    }

    private static string ConfigText()
    {
        var path = ProjectSettings.GlobalizePath("user://menu_settings.cfg");
        return File.Exists(path) ? File.ReadAllText(path) : "<missing>";
    }

    private static string ShaBytes(byte[] data) => Convert.ToHexString(SHA256.HashData(data)).ToLowerInvariant();
    private static string ImageDataHash(Image image)
    {
        var copy = Image.CreateFromData(image.GetWidth(), image.GetHeight(), false, image.GetFormat(), image.GetData());
        if (copy.IsCompressed()) copy.Decompress();
        if (copy.GetFormat() != Image.Format.Rgba8) copy.Convert(Image.Format.Rgba8);
        return ShaBytes(copy.GetData());
    }
    private static string TexHash(Texture2D? texture) => texture == null ? "<null>" : ImageDataHash(texture.GetImage());
    private static string FileTexHash(string path)
    {
        var image = Image.LoadFromFile(path);
        return image == null ? "<null>" : ImageDataHash(image);
    }
    private static string? Mirror(string rel) => HdTexturePack.ResolveIfEnabled(true, rel);
    private static string MirrorHash(string rel) => FileTexHash(Mirror(rel) ?? "<missing-mirror>");
    private static string SandedFileHash(string path)
    {
        var image = Image.LoadFromFile(path);
        if (image == null) return "<missing>";
        ReanimAssetLibrary.SandAlphaEdges(image);
        return ImageDataHash(image);
    }

    private static string StateSignature(LevelRuntime runtime)
    {
        var rng = Raw(runtime, "_rng");
        var rngHash = rng == null ? 0ul : (ulong)(rng.GetType().GetMethod("StateHash", F)?.Invoke(rng, null) ?? 0ul);
        var plantHandles = Raw(runtime, "_plantHandles") as System.Collections.ICollection;
        return $"tick={runtime.Tick} timeline={runtime.TimelineTick} battle={runtime.BattleTick} sun={runtime.Sun} " +
               $"phase={runtime.Phase} rng={rngHash:x16} plants={plantHandles?.Count ?? -1}";
    }

    private static (double meanAbs, double changedFraction, string detail) PixelDiff(Image? a, Image? b)
    {
        if (a == null || b == null) return (-1, -1, "missing image");
        var ba = a.GetData();
        var bb = b.GetData();
        if (a.GetFormat() != Image.Format.Rgba8 || b.GetFormat() != Image.Format.Rgba8 || ba.Length != bb.Length)
            return (-1, -1, $"format a={a.GetFormat()} b={b.GetFormat()} lenA={ba.Length} lenB={bb.Length}");
        long sum = 0, changed = 0, pixels = 0, max = 0;
        for (var i = 0; i + 3 < ba.Length; i += 4)
        {
            var dr = Math.Abs(ba[i] - bb[i]);
            var dg = Math.Abs(ba[i + 1] - bb[i + 1]);
            var db = Math.Abs(ba[i + 2] - bb[i + 2]);
            sum += dr + dg + db;
            pixels++;
            var m = Math.Max(dr, Math.Max(dg, db));
            if (m > max) max = m;
            if (m > 8) changed++;
        }
        return (sum / (double)(pixels * 3), changed / (double)Math.Max(1, pixels),
            $"pixels={pixels} changed>8={changed} ({changed * 100.0 / Math.Max(1, pixels):F1}%) max={max}");
    }

    // ------------------------------------------------------------------ roots
    private void RunRoots()
    {
        var hd = MenuSettings.HdTextures;
        var actualStartup = MenuAssets.ResolveRoot(null);
        var candidates = HdTexturePack.CandidateRoots();
        GD.Print($"R108 ROOTS tag={_tag} cwd={Directory.GetCurrentDirectory()} startup={actualStartup} exe={OS.GetExecutablePath()}");
        for (var i = 0; i < candidates.Count; i++) GD.Print($"R108 ROOT candidate[{i}]={candidates[i]}");
        GD.Print($"R108 ROOTS {HdTexturePack.Describe()}");
        Check("roots: effective RootPath carries a valid hd_texture_pack manifest",
            HdTexturePack.IsInstalled && HdTexturePack.IsValidManifestRoot(HdTexturePack.RootPath, out var mapped) && mapped > 0,
            $"root={HdTexturePack.RootPath} installed={HdTexturePack.IsInstalled}");
        HdTexturePack.IsValidManifestRoot(HdTexturePack.RootPath, out var mappedFiles);
        Check("roots: valid manifest exposes the 1492-file HD mapping (kind/files/mirror entries)",
            HdTexturePack.IsInstalled ? mappedFiles == 1492 && Directory.Exists(Path.Combine(HdTexturePack.RootPath, "files")) : true,
            $"mapped={mappedFiles}");
        Check("roots: IsInstalled is false for a non-HD manifest directory (startup_slice has its own manifest.json)",
            !HdTexturePack.IsValidManifestRoot(actualStartup, out _), actualStartup);
        Check("roots: Active == Requested && IsInstalled", HdTexturePack.Active == (HdTexturePack.Requested && HdTexturePack.IsInstalled),
            HdTexturePack.Describe());
        var firstValid = candidates.FirstOrDefault(c => HdTexturePack.IsValidManifestRoot(c, out _));
        Check("roots: RootPath is the FIRST valid candidate in priority order",
            firstValid != null && PathEquals(firstValid, HdTexturePack.RootPath), $"firstValid={firstValid} root={HdTexturePack.RootPath}");
        Check("roots: candidate order starts with PVZ_HD_TEXTURE_ROOT when set",
            string.IsNullOrWhiteSpace(OS.GetEnvironment(HdTexturePack.AssetRootEnvironmentVariable)) ||
            PathEquals(candidates[0], MenuAssets.ToAbsolutePath(OS.GetEnvironment(HdTexturePack.AssetRootEnvironmentVariable))),
            candidates.Count > 0 ? candidates[0] : "<none>");
        if (_hasExpectInstalled)
            Check("roots: installed matches --expect-installed", HdTexturePack.IsInstalled == _expectInstalled,
                $"installed={HdTexturePack.IsInstalled} expected={_expectInstalled}");
        if (!string.IsNullOrEmpty(_expectRoot))
            Check("roots: RootPath equals --expect-root", PathEquals(HdTexturePack.RootPath, _expectRoot),
                $"got={HdTexturePack.RootPath} expected={Path.GetFullPath(_expectRoot)}");
        if (!string.IsNullOrEmpty(_expectCandidate))
            Check("roots: candidate list contains --expect-candidate", candidates.Any(c => PathEquals(c, _expectCandidate)),
                string.Join(" | ", candidates));
        if (!string.IsNullOrEmpty(_simStartup))
        {
            var simulated = HdTexturePack.CandidateRoots(_simStartup, string.IsNullOrEmpty(_simExe) ? null : _simExe);
            GD.Print("R108 SIMCANDIDATES " + string.Join(" | ", simulated));
            Check("roots: CandidateRoots(simulated startup) includes sibling hd_texture_pack of the simulated startup root",
                simulated.Any(c => PathEquals(c, Path.Combine(Path.GetDirectoryName(_simStartup.TrimEnd('\\', '/')) ?? "", HdTexturePack.FolderName))),
                string.Join(" | ", simulated));
            if (!string.IsNullOrEmpty(_expectCandidate))
                Check("roots: simulated candidate list contains --expect-candidate", simulated.Any(c => PathEquals(c, _expectCandidate)));
            if (!string.IsNullOrEmpty(_simExe))
            {
                Check("roots: CandidateRoots(simulated exe) includes <exe>/assets/hd_texture_pack and <exe>/hd_texture_pack",
                    simulated.Any(c => PathEquals(c, Path.Combine(_simExe, "assets", HdTexturePack.FolderName))) &&
                    simulated.Any(c => PathEquals(c, Path.Combine(_simExe, HdTexturePack.FolderName))));
            }
        }
        if (!hd && HdTexturePack.IsInstalled)
        {
            Check("roots: HD OFF resolves no mirror even when installed",
                HdTexturePack.Resolve("images/background1.jpg") == null && !HdTexturePack.Active);
        }
        else if (HdTexturePack.Active)
        {
            Check("roots: HD ON resolves the known background mirror file",
                HdTexturePack.Resolve("images/background1.jpg")?.Replace('\\', '/').EndsWith("files/images/background1.jpg.png", StringComparison.OrdinalIgnoreCase) == true,
                HdTexturePack.Resolve("images/background1.jpg") ?? "<null>");
        }
    }

    // ------------------------------------------------------------------ in-level live toggle
    private async Task RunLiveAsync()
    {
        await Frames(2);
        var initialHd = MenuSettings.HdTextures;
        GD.Print($"R108 LIVE begin tag={_tag} initialHd={initialHd} {HdTexturePack.Describe()}");
        Check("live: HD mirror is installed so a toggle can actually change pixels", HdTexturePack.IsInstalled);
        var level = GD.Load<PackedScene>("res://src/Scenes/LevelScene.tscn")?.Instantiate<LevelScene>()
                    ?? throw new Exception("LevelScene.tscn missing");
        SetRaw(level, "_levelId", "1-1");
        SetRaw(level, "_seed", 12345u);
        AddChild(level);
        var reached = await WaitUntil(() =>
        {
            var rt = Raw(level, "_runtime");
            return rt != null && rt.GetType().GetProperty("Phase")?.GetValue(rt)?.ToString() == "Battle";
        });
        Check("live: 1-1 reaches Battle in the real LevelScene", reached, $"phase={Prop(Raw(level, "_runtime"), "Phase")}");
        if (!reached) return;
        await Frames(10);
        var runtime = (LevelRuntime)Raw(level, "_runtime")!;
        var assets = (LevelAssets)Raw(level, "_assets")!;
        var menu = assets.Menu;
        var lib = assets.ReanimLibrary ?? throw new Exception("ReanimLibrary missing");
        var renderer = (RuntimeSeedPacketRenderer)Raw(level, "_packetRenderer")!;
        Check("live: initial MenuAssets/Reanim mode equals persisted HD flag",
            menu.HdTexturesEnabled == initialHd && lib.HdTexturesEnabled == initialHd,
            $"menu={menu.HdTexturesEnabled} lib={lib.HdTexturesEnabled} hd={initialHd}");
        SetRaw(runtime, "_battleSun", 5000);
        var planted = false;
        var slotUsed = -1;
        for (var attempt = 0; attempt < 4 && !planted; attempt++)
        {
            planted = runtime.TryPlant(attempt, attempt + 1, 2);
            if (planted) slotUsed = attempt;
        }
        Check("live: planted a real actor (runtime.TryPlant) before the HD toggle", planted, $"slot={slotUsed} sun={runtime.Sun}");
        await Frames(8);

        var bgTex = menu.Texture("images/background1.jpg");
        var bgBefore = TexHash(bgTex);
        var bgOrig = FileTexHash(Path.Combine(assets.AssetRoot, "images", "background1.jpg"));
        var bgHd = MirrorHash("images/background1.jpg");
        Check("live: background texture matches the initial HD mode before toggle",
            bgTex != null && bgBefore == (initialHd ? bgHd : bgOrig), $"hash={bgBefore[..12]} orig={bgOrig[..12]} hd={bgHd[..12]}");
        Check("live: the HD mirror background really differs from the original file", bgHd != bgOrig);

        ReanimTextureInfo? reanimInfo = null;
        string reanimSymbol = "", reanimHashBefore = "", reanimOrigHash = "", reanimHdHash = "";
        var peaDef = lib.LoadDefinition("PeaShooterSingle");
        foreach (var pair in peaDef.Textures)
        {
            var info = pair.Value;
            if (info == null) continue;
            if (!peaDef.ImageFiles.TryGetValue(pair.Key, out var relEntry) || string.IsNullOrWhiteSpace(relEntry)) continue;
            var originalFull = lib.ResolveOriginalImagePath(relEntry);
            if (originalFull == null) continue;
            var rel = Path.GetRelativePath(assets.AssetRoot, originalFull).Replace('\\', '/');
            if (rel.StartsWith("..", StringComparison.Ordinal)) continue;
            var hdPath = HdTexturePack.ResolveIfEnabled(true, rel);
            if (hdPath == null) continue;
            // Reanim textures go through ReanimAssetLibrary.SandAlphaEdges on load, so the
            // in-memory pixel hash equals the SANDED file, not the raw PNG bytes.
            var oh = SandedFileHash(originalFull);
            var hh = SandedFileHash(hdPath);
            if (oh == hh) continue;
            reanimInfo = info; reanimSymbol = pair.Key; reanimOrigHash = oh; reanimHdHash = hh;
            reanimHashBefore = TexHash(info.Texture);
            break;
        }
        Check("live: found an already-loaded PeaShooterSingle reanim symbol whose HD mirror differs", reanimInfo != null, reanimSymbol);
        if (reanimInfo != null)
            Check("live: reanim texture matches the initial HD mode before toggle",
                reanimHashBefore == (initialHd ? reanimHdHash : reanimOrigHash),
                $"{reanimSymbol} hash={reanimHashBefore[..12]} orig={reanimOrigHash[..12]} hd={reanimHdHash[..12]}");
        var shadowTex = ActorShadow.LoadTexture(Path.Combine(assets.AssetRoot, "reanim"), "images/plantshadow.png");
        var shadowOrig = FileTexHash(Path.Combine(assets.AssetRoot, "images", "plantshadow.png"));
        var shadowHd = MirrorHash("images/plantshadow.png");
        Check("live: ActorShadow texture matches the initial HD mode before toggle",
            shadowTex != null && TexHash(shadowTex) == (initialHd ? shadowHd : shadowOrig),
            $"shadow={(shadowTex != null ? TexHash(shadowTex)[..12] : "null")}");

        renderer.TryGetCardArt("SUNFLOWER", out var art0);
        var cardBefore = art0?.HighResolutionFrame != null ? TexHash(art0.HighResolutionFrame) : "<none>";
        Check("live: SUNFLOWER seed-packet HighResolutionFrame exists before toggle", cardBefore != "<none>", cardBefore);

        var shotBefore = await Shot($"live_{_tag}_before");
        await Frames(1);

        Call(level, "SetPaused", true, false);
        await Frames(4);
        Check("live: pause Options opens through the normal pause path",
            (bool)(Raw(level, "_paused") ?? false) && !(bool)(Raw(level, "_pauseDialog") ?? false));
        var rootOffset = WidescreenLayout.ContentOffset(GetViewport().GetVisibleRect().Size);
        var moreRect = StaticRect(typeof(LevelScene), "PauseMoreSettingsRect");
        await ClickAsync(rootOffset + moreRect.GetCenter());
        await Frames(6);
        var page = level.ActiveMoreSettingsPage;
        Check("live: a real click on the paused Options 'More Settings' stone opens the normal page",
            page != null && level.IsMoreSettingsPageOpen && (bool)(Raw(level, "_paused") ?? false), $"page={page != null}");
        if (page == null) return;
        var state1 = StateSignature(runtime);
        GD.Print($"R108 LIVE paused baseline {state1}");

        var wantHd = !initialHd;
        await ClickAsync(rootOffset + MoreSettingsPage.HdTexturesCheckboxRect.GetCenter());
        await Frames(5);
        Check("live: real click on the HD checkbox flips the persisted setting and cfg",
            MenuSettings.HdTextures == wantHd && ConfigText().Contains(wantHd ? "hd_textures=true" : "hd_textures=false", StringComparison.OrdinalIgnoreCase),
            $"hd={MenuSettings.HdTextures} cfg={(ConfigText().Contains("hd_textures=true") ? "true" : "false")}");
        Check("live: page stays open/paused and marks HdTexturesToggled after the click",
            page.HdTexturesToggled && level.IsMoreSettingsPageOpen && (bool)(Raw(level, "_paused") ?? false), HdTexturePack.Describe());
        Check("live: HD resolver requested/active/installed follow the new setting immediately",
            HdTexturePack.Requested == wantHd && HdTexturePack.Active == wantHd && HdTexturePack.IsInstalled);
        var state2 = StateSignature(runtime);
        Check("live: flipping HD does not tick the runtime or consume RNG state", state2 == state1, $"s2={state2}");
        Check("live: MenuAssets + ReanimAssetLibrary expose the new live mode without reconstruction",
            menu.HdTexturesEnabled == wantHd && lib.HdTexturesEnabled == wantHd &&
            ReferenceEquals(menu, assets.Menu) && ReferenceEquals(lib, assets.ReanimLibrary));
        Check("live: SAME background Texture2D object now carries the new-mode pixels (re-uploaded in place)",
            bgTex != null && ReferenceEquals(bgTex, menu.Texture("images/background1.jpg")) &&
            TexHash(bgTex) == (wantHd ? bgHd : bgOrig),
            $"hash={TexHash(bgTex)[..12]} expected={(wantHd ? bgHd : bgOrig)[..12]}");
        if (reanimInfo != null)
        {
            var infoAfter = peaDef.GetTexture(reanimSymbol);
            Check("live: SAME reanim definition + Texture2D object now carries HD/original pixels (no definition reload)",
                infoAfter != null && ReferenceEquals(reanimInfo.Texture, infoAfter.Texture) &&
                TexHash(infoAfter.Texture) == (wantHd ? reanimHdHash : reanimOrigHash),
                $"hash={TexHash(infoAfter?.Texture)[..12]} expected={(wantHd ? reanimHdHash : reanimOrigHash)[..12]}");
        }
        Check("live: ActorShadow's cached texture object re-uploaded in place",
            shadowTex != null && TexHash(shadowTex) == (wantHd ? shadowHd : shadowOrig));
        await Shot($"live_{_tag}_page_after_toggle");

        await ClickAsync(rootOffset + MoreSettingsPage.BackButtonRect.GetCenter());
        await Frames(6);
        Check("live: Back closes the page and returns to pause Options on the same still-paused level",
            !level.IsMoreSettingsPageOpen && !GodotObject.IsInstanceValid(page) && (bool)(Raw(level, "_paused") ?? false));
        var state3 = StateSignature(runtime);
        Check("live: closing the page does not tick the runtime or consume RNG state", state3 == state2, $"s3={state3}");
        if (cardBefore != "<none>" && renderer.TryGetCardArt("SUNFLOWER", out var artAfter) && artAfter.HighResolutionFrame != null)
        {
            var cardAfter = TexHash(artAfter.HighResolutionFrame);
            Check("live: derived seed-packet cached frame was invalidated and rebuilt after the live HD toggle",
                cardAfter != cardBefore, $"before={cardBefore[..12]} after={cardAfter[..12]}");
        }
        else Check("live: derived seed-packet frame rebuilt after toggle", false, "no frame");

        await ClickAsync(rootOffset + StaticRect(typeof(LevelScene), "PauseBackToGameRect").GetCenter());
        await Frames(4);
        Check("live: Back to game resumes the SAME level instance (same _runtime/_assets, not paused, no reload)",
            !(bool)(Raw(level, "_paused") ?? false) && ReferenceEquals(Raw(level, "_runtime"), runtime) &&
            ReferenceEquals(Raw(level, "_assets"), assets) && level.IsInsideTree() && ReferenceEquals(level.GetParent(), this));
        await Frames(3);
        var shotAfter = await Shot($"live_{_tag}_after_toggle");
        var diff1 = PixelDiff(shotBefore, shotAfter);
        GD.Print($"R108 LIVE DIFF before-vs-after meanAbs={diff1.meanAbs:F4} changed={diff1.changedFraction:F4} {diff1.detail}");
        Check("live: HD toggle visibly changes the rendered pixels of the running level (before vs after resume)",
            diff1.meanAbs > 0.5 && diff1.changedFraction > 0.02, $"{diff1.detail} meanAbs={diff1.meanAbs:F4}");

        // Toggle back in the SAME level via the real pause menu again.
        Call(level, "SetPaused", true, false);
        await Frames(4);
        await ClickAsync(rootOffset + moreRect.GetCenter());
        await Frames(6);
        var page2 = level.ActiveMoreSettingsPage;
        Check("live: MoreSettings opens again in the same level for the reverse toggle", page2 != null);
        if (page2 == null) return;
        var stateReverseBaseline = StateSignature(runtime);
        await ClickAsync(rootOffset + MoreSettingsPage.HdTexturesCheckboxRect.GetCenter());
        await Frames(5);
        Check("live: second real click restores the persisted HD setting",
            MenuSettings.HdTextures == initialHd && ConfigText().Contains(initialHd ? "hd_textures=true" : "hd_textures=false", StringComparison.OrdinalIgnoreCase),
            $"hd={MenuSettings.HdTextures}");
        Check("live: same background/reanim/shadow Texture2D objects now carry the restored-mode pixels again",
            TexHash(bgTex) == (initialHd ? bgHd : bgOrig) &&
            (reanimInfo == null || TexHash(reanimInfo.Texture) == (initialHd ? reanimHdHash : reanimOrigHash)) &&
            (shadowTex == null || TexHash(shadowTex) == (initialHd ? shadowHd : shadowOrig)),
            $"bg={TexHash(bgTex)[..12]} expected={(initialHd ? bgHd : bgOrig)[..12]}");
        Check("live: runtime/RNG state is still untouched by the reverse toggle",
            StateSignature(runtime) == stateReverseBaseline,
            $"state={StateSignature(runtime)} baseline={stateReverseBaseline}");
        await ClickAsync(rootOffset + MoreSettingsPage.BackButtonRect.GetCenter());
        await Frames(6);
        await ClickAsync(rootOffset + StaticRect(typeof(LevelScene), "PauseBackToGameRect").GetCenter());
        await Frames(4);
        Check("live: resumed after the reverse toggle with the same runtime/assets",
            !(bool)(Raw(level, "_paused") ?? false) && ReferenceEquals(Raw(level, "_runtime"), runtime) &&
            ReferenceEquals(Raw(level, "_assets"), assets));
        await Frames(3);
        var shotBack = await Shot($"live_{_tag}_after_toggle_back");
        var diff2 = PixelDiff(shotAfter, shotBack);
        GD.Print($"R108 LIVE DIFF on-vs-restored meanAbs={diff2.meanAbs:F4} changed={diff2.changedFraction:F4} {diff2.detail}");
        Check("live: reversing HD changes the rendered pixels again in the same level",
            diff2.meanAbs > 0.5 && diff2.changedFraction > 0.02, $"{diff2.detail} meanAbs={diff2.meanAbs:F4}");
    }

    private async Task RunAsync()
    {
        try
        {
            if (_case == "roots") RunRoots();
            else if (_case == "live") await RunLiveAsync();
            else Check("known case", false, _case);
        }
        catch (Exception exception)
        {
            Check("unhandled exception", false, exception.ToString());
        }
        GD.Print($"R108 SUMMARY case={_case} tag={_tag} checks={_checks} failures={_failures}");
        await Frames(2);
        GetTree().Quit(_failures == 0 ? 0 : 1);
    }
}
