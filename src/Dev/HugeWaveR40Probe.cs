using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using Godot;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.Level;
using PVZGodotZP.UI.Menus;

namespace PVZGodotZP.Dev;

/// <summary>
/// r40 HugeWave warning acceptance probe. Boots the real LevelScene, triggers a real flag/huge
/// wave through LevelRuntime.UpdateWaves, then steps the 100 Hz runtime deterministically
/// (Engine.TimeScale=0) and captures the real viewport at every important TextFadeOn age.
/// Each frame is diffed against the same frame with only _waveWarningLayer hidden, giving
/// warning-only changed pixels, bounding box, total colour delta and strict-red pixel count.
/// Covers EN (HouseofTerror28 per-glyph) and zh-Hans (single baked U+0001 whole-line).
/// Run:
///   godot --path . --resolution 800x600 --fixed-fps 60 -- --scene=res://src/Dev/HugeWaveR40Probe.tscn
///       --auto-chooser --r40-out=work/r40-hugewave/shots --r40-profiles=work/r40-hugewave/profiles
/// </summary>
public partial class HugeWaveR40Probe : Node
{
    private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    private const int RoiTop = 210;
    private const int RoiBottom = 380;
    private const int RoiLeft = 0;
    private const int RoiRight = 800;
    private string _outDir = "work/r40-hugewave/shots";
    private string _profileDir = "work/r40-hugewave/profiles";
    private int _checks;
    private int _failures;
    private int _captures;

    private sealed class AgeStats
    {
        public string Tag { get; set; } = "";
        public int Age { get; set; }
        public string FileName { get; set; } = "";
        public int Countdown { get; set; }
        public bool Active { get; set; }
        public int ChangedPixels { get; set; }
        public long Delta { get; set; }
        public int MinX { get; set; } = -1;
        public int MinY { get; set; } = -1;
        public int MaxX { get; set; } = -1;
        public int MaxY { get; set; } = -1;
        public int RedPixels { get; set; }
        public int Width => MinX < 0 ? 0 : MaxX - MinX + 1;
        public int Height => MinY < 0 ? 0 : MaxY - MinY + 1;
        public double CenterX => MinX < 0 ? 0 : (MinX + MaxX + 1) * 0.5;
    }

    private static T? Field<T>(object target, string name) where T : class =>
        target.GetType().GetField(name, Flags)?.GetValue(target) as T;

    private static object? RawField(object target, string name) =>
        target.GetType().GetField(name, Flags)?.GetValue(target);

    private static void SetField(object target, string name, object? value)
    {
        var field = target.GetType().GetField(name, Flags) ?? throw new InvalidOperationException($"field {name} missing");
        field.SetValue(target, value);
    }

    public override void _Ready()
    {
        foreach (var raw in OS.GetCmdlineUserArgs())
        {
            if (raw.StartsWith("--r40-out=", StringComparison.Ordinal)) _outDir = raw["--r40-out=".Length..];
            else if (raw.StartsWith("--r40-profiles=", StringComparison.Ordinal)) _profileDir = raw["--r40-profiles=".Length..];
        }
        _outDir = _outDir.Replace('\\', '/');
        _profileDir = _profileDir.Replace('\\', '/');
        Directory.CreateDirectory(AbsolutePath(_outDir));
        Directory.CreateDirectory(AbsolutePath(_profileDir));
        GD.Print($"R40 HUGEWAVE PROBE ready out={_outDir} profiles={_profileDir}");
        _ = RunAsync();
    }

    private static string AbsolutePath(string path) => Path.IsPathRooted(path)
        ? Path.GetFullPath(path)
        : Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), path));

    private async Task NextFrames(int count = 1)
    {
        for (var i = 0; i < count; i++)
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    private void Check(bool condition, string message)
    {
        _checks++;
        if (condition)
            GD.Print($"R40 HUGEWAVE CHECK ok {message}");
        else
        {
            _failures++;
            GD.PrintErr($"R40 HUGEWAVE CHECK FAIL {message}");
        }
    }

    private string WriteProfile(string fileName, string language, int level)
    {
        var path = Path.Combine(AbsolutePath(_profileDir), fileName + ".json");
        var payload = new Dictionary<string, object?>
        {
            ["Name"] = "Player", ["Language"] = language, ["Level"] = level,
            ["Unlocks"] = Array.Empty<string>(), ["AdventureFinished"] = false,
        };
        File.WriteAllText(path, JsonSerializer.Serialize(payload, new JsonSerializerOptions { WriteIndented = true }));
        return path;
    }

    private async Task<(LevelScene Level, LevelRuntime Runtime)> BootAsync(string levelId, string profilePath)
    {
        OS.SetEnvironment("PVZ_PROFILE_PATH", profilePath);
        Engine.TimeScale = 1.0;
        var packed = GD.Load<PackedScene>("res://src/Scenes/LevelScene.tscn")
                     ?? throw new InvalidOperationException("LevelScene.tscn missing");
        var level = packed.Instantiate<LevelScene>();
        typeof(LevelScene).GetField("_levelId", Flags)!.SetValue(level, levelId);
        AddChild(level);
        var runtime = Field<LevelRuntime>(level, "_runtime")
                      ?? throw new InvalidOperationException("LevelScene._runtime missing");
        var guard = 0;
        while (runtime.Phase != LevelPhase.Battle && guard++ < 2400)
            await NextFrames(1);
        if (runtime.Phase != LevelPhase.Battle)
            throw new InvalidOperationException($"level {levelId} never reached Battle (phase={runtime.Phase})");
        Engine.TimeScale = 0.0;
        await NextFrames(3);
        return (level, runtime);
    }

    private async Task CloseAsync(LevelScene level)
    {
        Engine.TimeScale = 1.0;
        level.QueueFree();
        await NextFrames(2);
    }

    private async Task<Image> GrabAsync()
    {
        await NextFrames(1);
        var image = GetViewport().GetTexture().GetImage()
                    ?? throw new InvalidOperationException("viewport image null");
        if (image.GetWidth() != 800 || image.GetHeight() != 600)
            image.Resize(800, 600, Image.Interpolation.Bilinear);
        image.Convert(Image.Format.Rgba8);
        return image;
    }

    private static AgeStats Compare(Image withImage, Image baseline)
    {
        var a = withImage.GetData();
        var b = baseline.GetData();
        var width = withImage.GetWidth();
        var stats = new AgeStats();
        long delta = 0;
        for (var y = RoiTop; y < RoiBottom; y++)
        {
            for (var x = RoiLeft; x < RoiRight; x++)
            {
                var i = (y * width + x) * 4;
                var dr = Math.Abs(a[i] - b[i]);
                var dg = Math.Abs(a[i + 1] - b[i + 1]);
                var db = Math.Abs(a[i + 2] - b[i + 2]);
                var m = Math.Max(dr, Math.Max(dg, db));
                if (m > 0) delta += dr + dg + db;
                if (m > 2)
                {
                    stats.ChangedPixels++;
                    if (stats.MinX < 0 || x < stats.MinX) stats.MinX = x;
                    if (stats.MaxX < x) stats.MaxX = x;
                    if (stats.MinY < 0 || y < stats.MinY) stats.MinY = y;
                    if (stats.MaxY < y) stats.MaxY = y;
                }
                if (a[i] >= 200 && a[i + 1] <= 64 && a[i + 2] <= 64) stats.RedPixels++;
            }
        }
        stats.Delta = delta;
        return stats;
    }

    private async Task<AgeStats> SampleAsync(LevelScene level, LevelDrawLayer warningLayer, LevelRuntime runtime,
        List<AgeStats> sink, string tag, int age)
    {
        warningLayer.Visible = false;
        await NextFrames(2);
        var baseline = await GrabAsync();
        warningLayer.Visible = true;
        await NextFrames(3);
        var withImage = await GrabAsync();
        var stats = Compare(withImage, baseline);
        stats.Tag = tag;
        stats.Age = age;
        stats.Countdown = runtime.HugeWaveCountdown;
        stats.Active = runtime.HugeWaveWarningActive;
        stats.FileName = $"{tag}_age{age:D3}.png";
        var path = Path.Combine(AbsolutePath(_outDir), stats.FileName);
        var error = withImage.SavePng(path);
        if (error != Error.Ok)
            throw new InvalidOperationException($"SavePng {error} {path}");
        _captures++;
        sink.Add(stats);
        GD.Print($"R40 HUGEWAVE SHOT {tag} age={age} cd={stats.Countdown} active={stats.Active} " +
                 $"changed={stats.ChangedPixels} delta={stats.Delta} bbox=({stats.MinX},{stats.MinY})..({stats.MaxX},{stats.MaxY}) " +
                 $"w={stats.Width} cx={stats.CenterX:F2} red={stats.RedPixels} file={stats.FileName}");
        return stats;
    }

    private static AgeStats ByAge(List<AgeStats> samples, int age) =>
        samples.First(s => s.Age == age);

    private static bool SameFrame(AgeStats a, AgeStats b) =>
        a.ChangedPixels == b.ChangedPixels && a.Delta == b.Delta && a.MinX == b.MinX && a.MaxX == b.MaxX &&
        a.MinY == b.MinY && a.MaxY == b.MaxY;

    private void PrintModelEvidence(string tag, int labelBytes)
    {
        var text = WaveWarningAnimation.Evaluate(0, 12, labelBytes);
        GD.Print($"R40 HUGEWAVE MODEL {tag} slideOff={WaveWarningAnimation.SlideOffTime(labelBytes)} " +
                 $"leaveStart={WaveWarningAnimation.LeaveStartTick(labelBytes)} " +
                 $"age12 frame={text.FramePosition:F3} anim={text.AnimTime:F3} scale={text.ScaleX:F4} alpha={text.Alpha:F4} stretch={text.SlideStretch:F2}");
        foreach (var age in new[] { 1, 12, 18, 25, 34, 611, 612, 657, 664, 665 })
        {
            var s = WaveWarningAnimation.Evaluate(0, age, labelBytes);
            GD.Print($"R40 HUGEWAVE STATE {tag} glyph0 age={age} frame={s.FramePosition:F3} anim={s.AnimTime:F3} " +
                     $"scale={s.ScaleX:F4} alpha={s.Alpha:F4} stretch={s.SlideStretch:F3} entering={s.Entering} leaving={s.Leaving}");
        }
    }

    private void PrintLayoutEvidence(MenuFont? font, string text)
    {
        if (font == null) return;
        float total = 0;
        var glyphs = new List<(Rune Rune, MenuFont.GlyphMetrics Metrics)>();
        foreach (var rune in text.EnumerateRunes())
        {
            if (!font.TryGetGlyph(rune.Value, out var m)) continue;
            glyphs.Add((rune, m));
            total += m.XAdvance;
        }
        GD.Print($"R40 HUGEWAVE FONT {font.Name} glyphCount={glyphs.Count} advanceTotal={total:F1} page={font.Page.GetWidth()}x{font.Page.GetHeight()} outlinePass=0");
        if (glyphs.Count == 0) return;
        // Age 12 (mAnimTime .36, locator frame 6.84): first / middle / last glyph anchors.
        var s = WaveWarningAnimation.Evaluate(0, 12, 38);
        var anchors = new List<string>();
        var pen = -total * 0.5f;
        var indices = new HashSet<int> { 0, glyphs.Count / 2, glyphs.Count - 1 };
        for (var index = 0; index < glyphs.Count; index++)
        {
            var m = glyphs[index].Metrics;
            if (indices.Contains(index))
            {
                var anchor = WaveWarningAnimation.LocatorX + pen + s.SlideStretch * pen;
                anchors.Add($"g{index}:{glyphs[index].Rune} pen={pen:F1} tx={anchor:F1} inkLeft={anchor + m.XOffset * s.ScaleX:F1}");
            }
            pen += m.XAdvance;
        }
        GD.Print("R40 HUGEWAVE LAYOUT age12 " + string.Join(" | ", anchors));
    }

    private async Task RunAsync()
    {
        try
        {
            await ScenarioAsync("en", "en", "en", new[]
            {
                0, 1, 3, 6, 10, 14, 18, 22, 26, 30, 34, 100, 611, 612, 630, 648, 654, 657, 660, 664, 665, 666, 749, 750,
            });
            await ScenarioAsync("cn", "zh-Hans", "cn", new[]
            {
                0, 1, 3, 6, 10, 14, 18, 22, 26, 30, 34, 120, 611, 648, 649, 650, 660, 680, 690, 696, 698, 700, 701, 702, 703, 749, 750,
            });
            GD.Print($"R40 HUGEWAVE PROBE DONE checks={_checks} pass={_checks - _failures} fail={_failures} captures={_captures}");
            GetTree().Quit(_failures == 0 ? 0 : 1);
        }
        catch (Exception exception)
        {
            GD.PrintErr($"R40 HUGEWAVE PROBE FAILED: {exception}");
            GetTree().Quit(2);
        }
    }

    private async Task ScenarioAsync(string tag, string language, string profileName, int[] ages)
    {
        GD.Print($"R40 HUGEWAVE PHASE {tag}");
        var profile = WriteProfile($"hugewave-{profileName}", language, 1);
        var (level, runtime) = await BootAsync("1-2", profile);
        var assets = Field<LevelAssets>(level, "_assets") ?? throw new InvalidOperationException("_assets missing");
        var loc = Field<LevelLocalization>(level, "_loc") ?? throw new InvalidOperationException("_loc missing");
        var warningLayer = Field<LevelDrawLayer>(level, "_waveWarningLayer");
        var hudLayer = Field<LevelDrawLayer>(level, "_hudLayer");
        Check(runtime.Phase == LevelPhase.Battle, $"{tag}: real LevelScene reached Battle");
        Check(warningLayer != null && hudLayer != null,
            $"{tag}: dedicated _waveWarningLayer exists beside _hudLayer");
        if (warningLayer == null || hudLayer == null)
            throw new InvalidOperationException("warning layer missing");
        Check(warningLayer.TextureFilter == CanvasItem.TextureFilterEnum.Linear && warningLayer.ZIndex == hudLayer.ZIndex &&
              warningLayer.ZIndex == LevelLayerZ.WaveWarning &&
              warningLayer.DrawAction != null && hudLayer.DrawAction != warningLayer.DrawAction,
            $"{tag}: warning layer is linear-filtered on the HudLayer TopUi band (r120 LevelLayerZ.WaveWarning) draw callback (hud untouched)");
        Check(hudLayer.TextureFilter == CanvasItem.TextureFilterEnum.Nearest,
            $"{tag}: existing HUD stays pixel-crisp Nearest-filtered");

        var waves = runtime.Plan.Waves;
        var target = -1;
        for (var i = 0; i < waves.WaveCount; i++)
        {
            if (waves.IsFlagWave(i) || waves.IsHugeWave(i)) { target = i; break; }
        }
        Check(target >= 0, $"{tag}: level plan has a flag/huge wave to announce");
        Check(waves.HugeWaveWarningTicks == WaveWarningAnimation.DurationTicks,
            $"{tag}: data warningTicks={waves.HugeWaveWarningTicks} equals original 750");
        SetField(runtime, "_waveIndex", target);
        SetField(runtime, "_waveCountdown", 6);
        SetField(runtime, "_hugeWaveCountdown", 0);
        runtime.Step(); // _waveCountdown 6 -> 5 triggers the real UpdateWaves warning branch
        Check(runtime.HugeWaveWarningActive && runtime.HugeWaveCountdown == 750,
            $"{tag}: real runtime trigger sets HugeWaveWarningActive countdown=750 (wave {target + 1})");
        Check(runtime.HugeWaveWarningTextKey == "ADVICE_HUGE_WAVE", $"{tag}: data key ADVICE_HUGE_WAVE active");

        var display = loc.Text(runtime.HugeWaveWarningTextKey, WaveWarningAnimation.EnglishText);
        if (tag == "en")
        {
            Check(!loc.IsChinese && display == "A HUGE WAVE OF ZOMBIES IS APPROACHING!",
                $"en: English warning resolved with source uppercase text ({display.Length} chars)");
            var font = assets.Font("HouseofTerror28");
            Check(font != null && font.Covers(display), "en: HouseofTerror28 BMFont covers all 38 glyphs");
            Check(font != null && Math.Abs(font.Measure(display, 1f) - 567f) < 0.01f,
                $"en: centered advance total=567px for 38 glyphs (got {font?.Measure(display, 1f):F1})");
            PrintLayoutEvidence(font, display);
            Check(assets.Texture("locale/cn_shared/images/HugeWaveAdvice_cn.png") != null,
                "en: asset lookup sanity only; renderer does not take CN baked branch");
            PrintModelEvidence(tag, 38);
        }
        else
        {
            var baked = assets.Texture("locale/cn_shared/images/HugeWaveAdvice_cn.png");
            var controlOnly = display.Length > 0 && display.All(ch => ch == '\u0001' || ch == '\uE001' || char.IsWhiteSpace(ch));
            Check(loc.IsChinese && controlOnly, $"cn: localized text is the U+0001/U+E001 baked control glyph (len={display.Length})");
            Check(baked != null && baked.GetWidth() == 288 && baked.GetHeight() == 39,
                $"cn: HugeWaveAdvice_cn.png 288x39 available ({baked?.GetWidth()}x{baked?.GetHeight()})");
            PrintModelEvidence(tag, 1);
        }

        var samples = new List<AgeStats>();
        var warningTicks = Math.Max(1, waves.HugeWaveWarningTicks);
        var currentAge = 0;
        foreach (var targetAge in ages)
        {
            while (currentAge < targetAge)
            {
                runtime.Step();
                currentAge = warningTicks - runtime.HugeWaveCountdown;
                if (!runtime.HugeWaveWarningActive && targetAge < warningTicks)
                    throw new InvalidOperationException($"runtime warning ended early at age {currentAge}, wanted {targetAge}");
            }
            if (currentAge != targetAge)
                throw new InvalidOperationException($"age mismatch current={currentAge} target={targetAge}");
            await SampleAsync(level, warningLayer, runtime, samples, tag, targetAge);
        }
        File.WriteAllText(Path.Combine(AbsolutePath(_outDir), $"stats_{tag}.json"),
            JsonSerializer.Serialize(samples, new JsonSerializerOptions { WriteIndented = true }));

        var zero = ByAge(samples, 0);
        Check(zero.ChangedPixels == 0 && zero.Delta == 0 && zero.Active,
            $"{tag}: age0 before first Update is alpha0 / zero warning pixels while runtime active");
        Check(ByAge(samples, 749).Active && ByAge(samples, 749).Countdown == 1 && ByAge(samples, 749).ChangedPixels == 0,
            $"{tag}: age749 still active(cd=1) but locator alpha0 -> zero warning pixels");
        Check(!ByAge(samples, 750).Active && ByAge(samples, 750).Countdown == 0 && ByAge(samples, 750).ChangedPixels == 0,
            $"{tag}: age750 runtime warning ended -> layer draws nothing");

        Check(ByAge(samples, 1).ChangedPixels > 0, $"{tag}: age1 already renders faint first enter pixels");
        var rest = ByAge(samples, tag == "en" ? 100 : 120);
        if (tag == "en")
        {
            // At frame 0 the 38 glyph anchors are spread to 400 + 2*pen, so both outer glyphs
            // sit beyond the 800px viewport until the slide-in brings them into view.
            var wideEarly = new[] { 1, 3, 6, 10, 14, 18 };
            var earlyClamped = true;
            foreach (var earlyAge in wideEarly)
            {
                var early = ByAge(samples, earlyAge);
                if (!(early.ChangedPixels > 0 && early.MinX == 0 && early.MaxX == 799)) earlyClamped = false;
            }
            Check(earlyClamped, "en: enter ages1..18 render visible but viewport-clipped wide bloom (x0..799)");
            var enterWidths = new[] { 22, 26, 30, 34 }.Select(a => ByAge(samples, a)).ToList();
            Check(enterWidths.All(s => s.ChangedPixels > 0), "en: enter ages22..34 all render visible glyphs");
            var monotonicallyShrinking = true;
            for (var i = 1; i < enterWidths.Count; i++)
                if (!(enterWidths[i].Width < enterWidths[i - 1].Width)) monotonicallyShrinking = false;
            Check(monotonicallyShrinking,
                $"en: enter bloom width shrinks monotonically as glyphs slide/scale in {string.Join(" -> ", enterWidths.Select(s => s.Width))}");
            Check(SameFrame(rest, ByAge(samples, 34)), "en: age34 enter frame19 is already the settled rest frame");
            Check(rest.Width >= 550 && rest.Width <= 610,
                $"en: resting per-glyph line spans {rest.Width}px (38 chars, centered at {rest.CenterX:F1})");
            Check(Math.Abs(rest.CenterX - 400.5) <= 8, $"en: resting ink centered around x=400.5");
            Check(rest.ChangedPixels > 3000 && rest.RedPixels > 2000,
                $"en: resting frame has source-red glyph pixels changed={rest.ChangedPixels} strictRed={rest.RedPixels}");
            foreach (var holdAge in new[] { 611, 612, 630, 648, 654 })
                Check(SameFrame(rest, ByAge(samples, holdAge)),
                    $"en: age{holdAge} holds full alpha/scale identical to rest (612 starts leave clip at rate0)");
            var p657 = ByAge(samples, 657);
            var p660 = ByAge(samples, 660);
            var p664 = ByAge(samples, 664);
            Check(p657.Delta < rest.Delta && p660.Delta < p657.Delta && p664.Delta < p660.Delta && p664.Delta > 0,
                $"en: alpha fade energy decreases rest({rest.Delta}) > age657({p657.Delta}) > age660({p660.Delta}) > age664({p664.Delta})");
            Check(ByAge(samples, 665).Delta == 0 && ByAge(samples, 665).ChangedPixels == 0,
                "en: age665 locator frame39 alpha0 -> zero warning pixels");
            Check(ByAge(samples, 666).Delta == 0, "en: age666 stays hidden after leave clip completes");
        }
        else
        {
            var enterWidths = new[] { 1, 3, 6, 10, 14, 18, 22, 26, 30, 34 }.Select(a => ByAge(samples, a)).ToList();
            Check(enterWidths.All(s => s.ChangedPixels > 0), "cn: enter ages1..34 all render visible baked bloom");
            var monotonicallyShrinking = true;
            for (var i = 1; i < enterWidths.Count; i++)
                if (!(enterWidths[i].Width < enterWidths[i - 1].Width)) monotonicallyShrinking = false;
            Check(monotonicallyShrinking,
                $"cn: whole-line baked bloom width shrinks monotonically {string.Join(" -> ", enterWidths.Select(s => s.Width))}");
            Check(SameFrame(rest, ByAge(samples, 34)), "cn: age34 enter frame19 is already the settled rest frame");
            Check(rest.Width >= 275 && rest.Width <= 295,
                $"cn: baked whole-line unit is one ~288px wide glyph at rest (got {rest.Width}px)");
            Check(Math.Abs(rest.CenterX - 400f) <= 4, $"cn: baked line centered about x=400 (got {rest.CenterX:F1})");
            Check(rest.ChangedPixels > 1000 && rest.RedPixels > 500,
                $"cn: resting frame has localised red/black baked glyph pixels changed={rest.ChangedPixels} strictRed={rest.RedPixels}");
            foreach (var holdAge in new[] { 611, 648, 649, 650, 660, 680, 690 })
                Check(SameFrame(rest, ByAge(samples, holdAge)),
                    $"cn: age{holdAge} holds full alpha/scale identical to rest (1-byte label leaves at tick649)");
            var c696 = ByAge(samples, 696);
            var c698 = ByAge(samples, 698);
            var c700 = ByAge(samples, 700);
            var c701 = ByAge(samples, 701);
            Check(c696.Delta < rest.Delta && c698.Delta < c696.Delta && c700.Delta < c698.Delta && c701.Delta < c700.Delta && c701.Delta > 0,
                $"cn: baked whole-line alpha fade rest({rest.Delta}) > 696({c696.Delta}) > 698({c698.Delta}) > 700({c700.Delta}) > 701({c701.Delta})");
            Check(ByAge(samples, 702).Delta == 0 && ByAge(samples, 702).ChangedPixels == 0,
                "cn: age702 locator frame39 alpha0 -> zero warning pixels");
            Check(ByAge(samples, 703).Delta == 0, "cn: age703 stays hidden");
        }
        await CloseAsync(level);
    }
}
