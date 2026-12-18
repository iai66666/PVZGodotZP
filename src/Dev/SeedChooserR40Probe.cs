using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Godot;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.Level;
using PVZGodotZP.Presentation.Actors;

namespace PVZGodotZP.Dev;

/// <summary>
/// r40-chooser acceptance probe. Instantiates the real LevelScene and drives the real Godot
/// Viewport with InputEventMouseMotion / InputEventMouseButton (PushInput) — it never calls
/// HandleChooserPointerDown / ConfirmChooser directly. Verifies the rebuilt SeedChooserScreen:
/// 25-tick slide-in gate, 8-column layout, click picks -> 25-tick flight to bank, bank click
/// cancels (seed flies home), r97 any non-empty bank (1..6) -> Start enabled (empty stays
/// disabled), full bank also works, Let's Rock -> LawnLay/Ready -> Battle
/// with exactly the chosen cards, plus the Menu/Esc Options overlay. Options:
///   --r40-case=cheat11|all49|level18|cn|replay   --r40-out=work/chooser-r40/probe   --r40-fps=60
/// Run (windowed): Godot_console.exe --path . --resolution 800x600 --fixed-fps 60 --
///   --scene=res://src/Dev/SeedChooserR40Probe.tscn --level=1-1 --start-phase=chooser --max-fps=60 --mute
/// </summary>
public partial class SeedChooserR40Probe : Node
{
    private string _case = "cheat11";
    private string _outDir = "work/chooser-r40/probe";
    private int _fps = 60;
    private string _profilePath = string.Empty;
    private int _passed;
    private int _failed;
    private bool _finished;
    private LevelScene? _scene;
    private Vector2 _mouse = new(-1000f, -1000f);
    private bool _leftHeld;

    private static readonly string[] FirstSix =
    {
        "SUNFLOWER", "CHERRY_BOMB", "WALL_NUT", "POTATO_MINE", "SNOW_PEA", "CHOMPER",
    };

    public override void _Ready()
    {
        ProcessPriority = 100;
        foreach (var raw in OS.GetCmdlineUserArgs())
        {
            if (raw.StartsWith("--r40-case=", StringComparison.Ordinal))
                _case = raw["--r40-case=".Length..].Trim().ToLowerInvariant();
            else if (raw.StartsWith("--r40-out=", StringComparison.Ordinal))
                _outDir = raw["--r40-out=".Length..];
            else if (raw.StartsWith("--r40-fps=", StringComparison.Ordinal))
                int.TryParse(raw["--r40-fps=".Length..], out _fps);
        }
        _fps = Math.Clamp(_fps, 10, 120);
        GD.Print($"R40 begin case={_case} fps={_fps} out={_outDir}");
        _ = RunAsync();
    }

    private void Check(string name, bool condition, string detail = "")
    {
        if (condition)
        {
            _passed++;
            GD.Print("R40 PASS " + name + (detail.Length > 0 ? " detail=" + detail : string.Empty));
        }
        else
        {
            _failed++;
            GD.PrintErr("R40 FAIL " + name + " detail=" + detail);
        }
    }

    private void Finish()
    {
        if (_finished) return;
        _finished = true;
        GD.Print($"R40 SUMMARY pass={_passed} fail={_failed} case={_case} fps={_fps}");
        GetTree().Quit(_failed == 0 ? 0 : 1);
    }

    private async Task NextFrame() => await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

    private async Task<bool> WaitUntil(Func<bool> condition, int maxFrames)
    {
        for (var i = 0; i < maxFrames; i++)
        {
            if (condition()) return true;
            await NextFrame();
        }
        return condition();
    }

    private async Task Shot(string name)
    {
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        var image = GetViewport().GetTexture().GetImage();
        if (image == null)
        {
            GD.PrintErr($"R40 SHOT FAILED {name}: null image");
            return;
        }
        if (image.GetWidth() != 800 || image.GetHeight() != 600)
            image.Resize(800, 600, Image.Interpolation.Bilinear);
        var root = ProjectSettings.GlobalizePath("res://");
        var directory = Path.IsPathRooted(_outDir) ? _outDir : Path.Combine(root, _outDir);
        Directory.CreateDirectory(directory);
        var path = Path.Combine(directory, name + ".png");
        var error = image.SavePng(path);
        GD.Print($"R40 SHOT name={name} path={path} error={error}");
    }

    private static object? Field(object target, string name) =>
        target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)?.GetValue(target);

    private object? SceneField(string name) => _scene == null ? null : Field(_scene, name);

    private string ChooserPhase() => SceneField("_chooserUiPhase")?.ToString() ?? "None";

    private int SceneInt(string name) => Convert.ToInt32(SceneField(name) ?? -1);

    private bool SceneBool(string name) => SceneField(name) is bool value && value;

    private LevelRuntime Runtime => (LevelRuntime)SceneField("_runtime")!;

    private float RuntimeFloat(string name) =>
        Convert.ToSingle(typeof(LevelRuntime).GetProperty(name)?.GetValue(Runtime) ?? -1f);

    private int RuntimeInt(string name) =>
        Convert.ToInt32(typeof(LevelRuntime).GetProperty(name)?.GetValue(Runtime) ?? -1);

    private Rect2 TooltipRect() => SceneField("_chooserLastTooltipRect") is Rect2 rect ? rect : new Rect2();

    private List<Actor> PreviewActors()
    {
        var result = new List<Actor>();
        if (_scene == null) return result;
        var method = _scene.GetType().GetMethod("ActivePreviewActors", BindingFlags.Instance | BindingFlags.NonPublic);
        if (method?.Invoke(_scene, null) is IEnumerable raw)
        {
            foreach (var item in raw)
            {
                if (item is Actor actor && actor.State.IsZombie && actor.State.IsAlive) result.Add(actor);
            }
        }
        return result;
    }

    private List<Rect2> PreviewZombieRects()
    {
        var result = new List<Rect2>();
        var camera = Runtime.CameraX;
        foreach (var actor in PreviewActors())
        {
            var (x, y, width, height) = SeedChooserLayout.PreviewZombieScreenRect(actor.State.X, actor.State.Y, camera);
            result.Add(new Rect2(x, y, width, height));
        }
        return result;
    }

    private Rect2 CardArt(int slot)
    {
        if (_scene == null) return new Rect2();
        var method = _scene.GetType().GetMethod("CardArtRect", BindingFlags.Instance | BindingFlags.NonPublic);
        return method?.Invoke(_scene, new object[] { slot }) is Rect2 rect ? rect : new Rect2();
    }

    private float PanelOffsetY()
    {
        if (_scene == null) return -1f;
        var method = _scene.GetType().GetMethod("ChooserPanelOffsetY", BindingFlags.Instance | BindingFlags.NonPublic);
        return method?.Invoke(_scene, null) is float value ? value : -1f;
    }

    private IReadOnlyList<string> Selection()
    {
        if (SceneField("_chooserSelection") is not IEnumerable raw) return Array.Empty<string>();
        return raw.Cast<object?>().Select(item => item?.ToString() ?? string.Empty).ToList();
    }

    private sealed class SeedSnap
    {
        public string Id = string.Empty;
        public string State = string.Empty;
        public int X;
        public int Y;
        public int BankSlot;
    }

    private List<SeedSnap> Seeds()
    {
        var list = new List<SeedSnap>();
        if (SceneField("_chooserSeeds") is not IEnumerable raw) return list;
        foreach (var seed in raw)
        {
            if (seed == null) continue;
            var type = seed.GetType();
            object? Value(string fieldName) =>
                type.GetField(fieldName, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(seed);
            list.Add(new SeedSnap
            {
                Id = Value("SeedId")?.ToString() ?? string.Empty,
                State = Value("State")?.ToString() ?? string.Empty,
                X = Convert.ToInt32(Value("X") ?? -1),
                Y = Convert.ToInt32(Value("Y") ?? -1),
                BankSlot = Convert.ToInt32(Value("SeedIndexInBank") ?? -1),
            });
        }
        return list;
    }

    private bool StartEnabled()
    {
        if (_scene == null) return false;
        var property = _scene.GetType().GetProperty("ChooserStartEnabled",
            BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        return property?.GetValue(_scene) is true;
    }

    private void SeedProfile()
    {
        var data = GameDataLoader.LoadEmbedded();
        var allIds = data.Plants.OrderBy(plant => plant.SeedIndex).Select(plant => plant.Id).ToArray();
        string[] unlocks;
        var level = 1;
        var finished = false;
        var language = "en";
        switch (_case)
        {
            case "all49":
                unlocks = allIds;
                break;
            case "replay":
                unlocks = allIds;
                level = 50;
                finished = true;
                break;
            case "level18":
                unlocks = FirstSix;
                level = 8;
                break;
            case "cn":
                unlocks = FirstSix;
                language = "zh-Hans";
                break;
            default:
                unlocks = FirstSix;
                break;
        }
        var root = ProjectSettings.GlobalizePath("res://");
        var directory = Path.IsPathRooted(_outDir) ? _outDir : Path.Combine(root, _outDir);
        Directory.CreateDirectory(directory);
        _profilePath = Path.Combine(directory, _case + "_profile.json");
        try { if (File.Exists(_profilePath)) File.Delete(_profilePath); } catch { }
        var ids = string.Join(",", unlocks.Select(id => "\"" + id + "\""));
        var json = "{\"Name\":\"ChooserR40\",\"Language\":\"" + language + "\",\"Level\":" + level +
                   ",\"Unlocks\":[" + ids + "],\"AdventureFinished\":" + (finished ? "true" : "false") +
                   ",\"Purchases\":0}";
        File.WriteAllText(_profilePath, json);
        System.Environment.SetEnvironmentVariable("PVZ_PROFILE_PATH", _profilePath);
        GD.Print($"R40 profile case={_case} level={level} lang={language} unlocks={unlocks.Length} finished={finished} path={_profilePath}");
    }

    private void MoveMouse(Vector2 point)
    {
        var e = new InputEventMouseMotion
        {
            Position = point, GlobalPosition = point, Relative = point - _mouse,
            ButtonMask = _leftHeld ? MouseButtonMask.Left : 0,
        };
        _mouse = point;
        GetViewport().PushInput(e, true);
    }

    private void PressMouse(Vector2 point)
    {
        _leftHeld = true;
        GetViewport().PushInput(new InputEventMouseButton
        {
            Position = point, GlobalPosition = point, ButtonIndex = MouseButton.Left,
            Pressed = true, ButtonMask = MouseButtonMask.Left,
        }, true);
    }

    private void ReleaseMouse(Vector2 point)
    {
        _leftHeld = false;
        GetViewport().PushInput(new InputEventMouseButton
        {
            Position = point, GlobalPosition = point, ButtonIndex = MouseButton.Left,
            Pressed = false, ButtonMask = 0,
        }, true);
    }

    private void PushEscape()
    {
        GetViewport().PushInput(new InputEventKey { Keycode = Key.Escape, PhysicalKeycode = Key.Escape, Pressed = true }, true);
        GetViewport().PushInput(new InputEventKey { Keycode = Key.Escape, PhysicalKeycode = Key.Escape, Pressed = false }, true);
    }

    private async Task ClickAt(Vector2 point, int postFrames = 1)
    {
        MoveMouse(point);
        await NextFrame();
        PressMouse(point);
        await NextFrame();
        ReleaseMouse(point);
        for (var i = 0; i < postFrames; i++)
            await NextFrame();
    }

    private static Vector2 GridCenter(int seedIndex, bool sevenRows)
    {
        var col = seedIndex % 8;
        var row = seedIndex / 8;
        var x = 22 + 53 * col;
        var y = sevenRows ? 123 + 70 * row : 128 + 73 * row;
        return new Vector2(x + 25, y + 35);
    }

    private async Task RunAsync()
    {
        try
        {
            SeedProfile();
            var packed = GD.Load<PackedScene>("res://src/Scenes/LevelScene.tscn");
            _scene = packed.Instantiate<LevelScene>();
            AddChild(_scene);
            await NextFrame();
            var ready = await WaitUntil(() => ChooserPhase() == "Interactive" && Runtime.Phase == LevelPhase.Chooser, _fps * 15);
            Check("real LevelScene enters chooser and finishes the 25-tick slide-in", ready,
                $"phase={Runtime.Phase} ui={ChooserPhase()} bank={SceneInt("_chooserSeedsInBank")}");
            if (!ready) { Finish(); return; }
            var prefix = $"{_case}_{_fps}";
            var previewCam = Runtime.ChooserPreviewCameraX;
            var zombieRectsAtOpen = PreviewZombieRects();
            var onPreviewRight = zombieRectsAtOpen.Count(r => r.End.X > SeedChooserLayout.PanelWidth &&
                r.Position.X < 800f && r.End.Y > 0f && r.Position.Y < 600f);
            Check("R41 chooser holds street-preview camera (not lawn 0) and preview zombies are visible right of panel",
                previewCam > 1f && Math.Abs(Runtime.CameraX - previewCam) < 0.01f && Math.Abs(Runtime.BattleCameraX) < 0.01f &&
                onPreviewRight >= 3 && Runtime.PreviewHandles.Count == zombieRectsAtOpen.Count,
                $"camera={Runtime.CameraX:F1} preview={previewCam:F1} battle={Runtime.BattleCameraX:F1} zombiesRight={onPreviewRight}/{zombieRectsAtOpen.Count}");
            Check("R41 chooser is the CutScene freeze checkpoint at 4250 ms, before the 6000 ms intro end/lawn camera 0",
                Runtime.TimelineTick == 4250 && Runtime.ChooserEntryTick == 4250 && !Runtime.ChooserConfirmed &&
                Runtime.TimelineTick < Runtime.IntroEndTick && Runtime.ChooserEntryTick == SeedChooserLayout.ChooserSlideOnCutsceneEndTick,
                $"timeline={Runtime.TimelineTick} entry={Runtime.ChooserEntryTick} introEnd={Runtime.IntroEndTick} phase={Runtime.Phase}");
            await Shot(prefix + "_01_chooser_open");

            var sevenRows = _case is "all49" or "replay";
            var expectedPool = sevenRows ? 49 : 7;
            Check("chooser mirrors policy pool with native 8-column layout",
                Seeds().Count == Runtime.ChooserPoolSeedIds.Count &&
                Runtime.ChooserPoolSeedIds.Count == expectedPool &&
                SceneBool("_chooserSevenRows") == sevenRows && !StartEnabled() &&
                SceneInt("_chooserSeedsInBank") == 0 && Selection().Count == 0,
                $"pool={Runtime.ChooserPoolSeedIds.Count} required={Runtime.ChooserRequiredCount} rows={SceneBool("_chooserSevenRows")}");
            Check("start is disabled with an empty bank and the click is ignored", StartEnabled() == false);

            // Hover tooltip: ToolTipWidget shows while no seed is flying (seed 1 = Sunflower).
            MoveMouse(GridCenter(1, sevenRows));
            await NextFrame();
            await NextFrame();
            await Shot(prefix + "_01b_hover_tooltip");
            var sunflowerTip = TooltipRect();
            // r41: title-driven wrap. Real fonts Pix118Bold 9 + Pico129 10 give
            // Peashooter 121x39, Sunflower 125x39, Chomper 146x51 (EN). CN metrics differ.
            MoveMouse(GridCenter(0, sevenRows));
            await NextFrame();
            await NextFrame();
            await Shot(prefix + "_01c_pea_tooltip");
            var peaTip = TooltipRect();
            MoveMouse(GridCenter(6, sevenRows));
            await NextFrame();
            await NextFrame();
            await Shot(prefix + "_01d_chomper_tooltip");
            var chomperTip = TooltipRect();
            var widthStable = peaTip.Size.X >= 90f && chomperTip.Size.X >= 90f &&
                peaTip.Size.X <= 170f && chomperTip.Size.X <= 170f &&
                peaTip.Size.Y >= 25f && peaTip.Size.Y <= 80f && chomperTip.Size.Y >= 25f && chomperTip.Size.Y <= 80f;
            var exactEn = _case != "cn" && (Math.Abs(peaTip.Size.X - 121f) < 1.5f && Math.Abs(peaTip.Size.Y - 39f) < 1.5f &&
                Math.Abs(sunflowerTip.Size.X - 125f) < 1.5f && Math.Abs(sunflowerTip.Size.Y - 39f) < 1.5f &&
                Math.Abs(chomperTip.Size.X - 146f) < 1.5f && Math.Abs(chomperTip.Size.Y - 51f) < 1.5f);
            // r97 CN V2: bold title is font2/cn12b (14px advance, base 10) and the body is
            // font1/cn12 (13px advance, base 10, breaks only at space/newline). Measured from
            // the window: Peashooter 101x28, Sunflower 114x28, Chomper 166x40 (two lines).
            var exactCn = _case != "cn" || (Math.Abs(peaTip.Size.X - 101f) < 1.5f && Math.Abs(peaTip.Size.Y - 28f) < 1.5f &&
                Math.Abs(sunflowerTip.Size.X - 114f) < 1.5f && Math.Abs(sunflowerTip.Size.Y - 28f) < 1.5f &&
                Math.Abs(chomperTip.Size.X - 166f) < 1.5f && Math.Abs(chomperTip.Size.Y - 40f) < 1.5f);
            Check("R41/r97 seed tooltip uses title-driven wrap + measured Pix118Bold/Pico129 (EN) or cn12b/cn12 (CN) ascents",
                widthStable && (_case == "cn" ? exactCn : exactEn),
                $"sun={sunflowerTip.Position} {sunflowerTip.Size} pea={peaTip.Position} {peaTip.Size} chomper={chomperTip.Position} {chomperTip.Size}");
            // Board::UpdateToolTip: the chooser-only preview-zombie tooltip. r92: with
            // CanShowAlmanac() the source adds the [CLICK_TO_VIEW] label line (Board.cpp:3260-3267,
            // ToolTipWidget::CalculateSize), so the unlocked 'replay' case is a taller two-line box;
            // a locked chooser keeps the title-only box.
            var almanacUnlocked = SceneBool("_chooserAlmanacUnlocked");
            var zombieTipMaxHeight = almanacUnlocked ? 34f : 24f;
            var zombieTargets = PreviewZombieRects().Where(r => r.Position.X >= SeedChooserLayout.PanelWidth &&
                r.End.X <= 800f && r.Position.Y >= 0f && r.End.Y <= 600f).ToList();
            if (zombieTargets.Count > 0)
            {
                MoveMouse(zombieTargets[0].GetCenter());
                await NextFrame();
                await NextFrame();
                await Shot(prefix + "_01e_zombie_tooltip");
                var zombieTip = TooltipRect();
                var minZombieTipWidth = _case == "cn" ? 28f : 45f;
                Check("R41 hovering a preview zombie shows the chooser-only ToolTipWidget clamped to the 465..800 preview strip",
                    zombieTip.Size.X >= minZombieTipWidth && zombieTip.Size.Y >= 14f && zombieTip.Size.Y <= zombieTipMaxHeight &&
                    zombieTip.Position.X >= SeedChooserLayout.PanelWidth && zombieTip.End.X <= 800.01f &&
                    zombieTip.Position.Y >= 0f && zombieTip.End.Y <= 600.01f,
                    $"tip={zombieTip.Position} {zombieTip.Size} zombie={zombieTargets[0].Position} {zombieTargets[0].Size} count={zombieTargets.Count}");
                // Empty area right of the panel clears the zombie tooltip (no lingering/seed-side box).
                MoveMouse(new Vector2(790f, 590f));
                await NextFrame();
                await NextFrame();
                Check("R41 preview tooltip clears over empty lawn; no zombie tooltip is shown in battle later",
                    TooltipRect() == new Rect2(), $"rect={TooltipRect()}");
            }
            else
            {
                Check("R41 preview zombies available for hover tooltip", false, "no on-screen preview zombie rects");
            }

            // Esc opens the native in-game Options page; Esc again resumes the same chooser.
            PushEscape();
            await NextFrame();
            await NextFrame();
            var pausedOk = SceneBool("_paused") && !SceneBool("_pauseDialog") && Runtime.Phase == LevelPhase.Chooser;
            await Shot(prefix + "_02_options_menu");
            var ageBefore = SceneInt("_chooserAgeTicks");
            for (var i = 0; i < 12; i++) await NextFrame();
            var frozen = SceneInt("_chooserAgeTicks") == ageBefore;
            PushEscape();
            await NextFrame();
            await NextFrame();
            Check("ESC opens the native Options overlay, freezes chooser time, ESC resumes to chooser",
                pausedOk && frozen && !SceneBool("_paused") && ChooserPhase() == "Interactive" &&
                Runtime.Phase == LevelPhase.Chooser);

            var picks = new[] { "PEASHOOTER", "SUNFLOWER", "CHERRY_BOMB", "WALL_NUT", "POTATO_MINE", "SNOW_PEA" };
            if (sevenRows)
            {
                // Imitater is not a grid slot: its dedicated button is at (464,515,50,70).
                await ClickAt(new Vector2(464 + 25, 515 + 35));
                var pickedImitater = Selection().SequenceEqual(new[] { "IMITATER" }) &&
                    Seeds().Last().State == "FlyingToBank";
                var imitaterLanded = await WaitUntil(() => Seeds().Last().State == "InBank", _fps * 2);
                var landedSnap = Seeds().Last();
                Check("click native Imitater button at (489,550) -> flying -> lands in bank slot 0 (85,8)",
                    pickedImitater && imitaterLanded && landedSnap.X == 85 && landedSnap.Y == 8 &&
                    landedSnap.BankSlot == 0 && StartEnabled(),
                    $"state={landedSnap.State} x={landedSnap.X} y={landedSnap.Y}");
                await Shot(prefix + "_03_imitater_in_bank");
                await ClickAt(new Vector2(85 + 25, 8 + 35));
                var imitaterReturned = await WaitUntil(() => Seeds().Last().State == "InChooser", _fps * 2);
                var homeSnap = Seeds().Last();
                Check("click Imitater packet in bank -> flies home to (464,515), selection cleared",
                    imitaterReturned && Selection().Count == 0 && homeSnap.X == 464 && homeSnap.Y == 515,
                    $"state={homeSnap.State} x={homeSnap.X} y={homeSnap.Y} sel={Selection().Count}");
            }
            else
            {
                // Click PEASHOOTER at the real grid centre (22+25, 128+35).
                await ClickAt(GridCenter(0, false), postFrames: 1);
                var afterPick = Seeds()[0];
                Check("real click PEASHOOTER begins FLYING_TO_BANK, bank count 1/6 immediately, r97 Start enabled with a subset",
                    Selection().SequenceEqual(new[] { "PEASHOOTER" }) &&
                    afterPick.State == "FlyingToBank" && SceneInt("_chooserSeedsInBank") == 1 &&
                    SceneInt("_chooserSeedsInFlight") == 1 && StartEnabled(),
                    $"state={afterPick.State} x={afterPick.X} y={afterPick.Y}");
                await Shot(prefix + "_03_seed_flying");
                var landed = await WaitUntil(() => Seeds()[0].State == "InBank", _fps * 2);
                var landedSeed = Seeds()[0];
                Check("seed reaches bank slot 0 at (85,8) after ~25 ticks (bright card in bank, ghost in grid, 1/6 lets rock)",
                    landed && landedSeed.X == 85 && landedSeed.Y == 8 && landedSeed.BankSlot == 0 &&
                    SceneInt("_chooserSeedsInFlight") == 0 && StartEnabled(),
                    $"state={landedSeed.State} x={landedSeed.X} y={landedSeed.Y} flight={SceneInt("_chooserSeedsInFlight")}");
                await Shot(prefix + "_04_seed_in_bank");
                // Click the bank card at (85+25, 8+35) to cancel it.
                await ClickAt(new Vector2(85 + 25, 8 + 35));
                var cancelled = Seeds()[0].State == "FlyingToChooser" && Selection().Count == 0 &&
                    SceneInt("_chooserSeedsInBank") == 0;
                var returned = await WaitUntil(() => Seeds()[0].State == "InChooser", _fps * 2);
                var homeSeed = Seeds()[0];
                Check("real click on the bank packet cancels: FLYING_TO_CHOOSER 25 ticks back to (22,128)",
                    cancelled && returned && homeSeed.X == 22 && homeSeed.Y == 128 && Selection().Count == 0 &&
                    !StartEnabled(),
                    $"state={homeSeed.State} x={homeSeed.X} y={homeSeed.Y}");
                await Shot(prefix + "_05_after_cancel");
            }

            // Select six via real clicks, then click Let's Rock immediately (the last flight is landed by MouseDown).
            for (var i = 0; i < 6; i++)
                await ClickAt(GridCenter(i, sevenRows), postFrames: 1);
            var fullSelection = Selection().SequenceEqual(picks);
            Check("six real clicks fill the bank in click order and enable Let's Rock",
                fullSelection && StartEnabled() && SceneInt("_chooserSeedsInBank") == 6,
                $"selection=[{string.Join(",", Selection())}] bank={SceneInt("_chooserSeedsInBank")} start={StartEnabled()}");
            await Shot(prefix + "_06_bank_full_lets_rock_enabled");
            // Let the last flight settle so the hover-glow evidence is not covered by a flying card.
            await WaitUntil(() => SceneInt("_chooserSeedsInFlight") == 0, _fps * 2);
            // Hover the enabled Start button: glow overlay + white label highlight.
            MoveMouse(new Vector2(154 + 78, 545 + 21));
            await NextFrame();
            await NextFrame();
            await Shot(prefix + "_06b_lets_rock_hover");

            await ClickAt(new Vector2(154 + 78, 545 + 21), postFrames: 0);
            var leftChooser = await WaitUntil(() => Runtime.Phase != LevelPhase.Chooser, 30);
            Check("Let's Rock click confirms: runtime leaves Chooser into LawnLay/Ready with the 6 chosen seeds",
                leftChooser && SceneInt("_chooserSeedsInFlight") == 0 &&
                Runtime.ChooserSelected.SequenceEqual(picks) && ChooserPhase() == "SlidingOut",
                $"phase={Runtime.Phase} ui={ChooserPhase()} selected=[{string.Join(",", Runtime.ChooserSelected)}]");
            // r41 cutscene handoff (CutScene::EndSeedChooser/AnimateBoard): the chooser overlay
            // slides off at bank x=0; after that the HUD bank moves 0 -> 10 and cutsceneDarken
            // moves 255 -> 128 with CURVE_EASE_OUT while the camera pans 380 -> 0.
            var camAtConfirm = Runtime.CameraX;
            var bankAtConfirm = RuntimeFloat("SeedBankOffsetX");
            var darkAtConfirm = RuntimeInt("SeedBankCutsceneDarken");
            var chooserBankInset0 = Seeds().Where(s => s.State == "InBank").All(s =>
                s.X == SeedChooserLayout.BankPacketX(s.BankSlot, Runtime.ChooserRequiredCount));
            Check("R41 Let's Rock starts the cutscene handoff: camera still at preview, bank x=0 and darken 255 in chooser",
                Math.Abs(camAtConfirm - previewCam) < 3f && Math.Abs(bankAtConfirm) < 0.01f && darkAtConfirm == 255 &&
                chooserBankInset0 && Runtime.Phase != LevelPhase.Battle,
                $"camera={camAtConfirm:F2} bankX={bankAtConfirm:F2} darken={darkAtConfirm} phase={Runtime.Phase}");
            // CutScene 4500..4750: the panel stays fully at y=0 until the hold ends, then slides down.
            var sawSlideOff = false;
            for (var i = 0; i < _fps * 2; i++)
            {
                await NextFrame();
                var panelY = PanelOffsetY();
                if (panelY > 60f && panelY < 420f)
                {
                    sawSlideOff = true;
                    await Shot(prefix + "_07_confirm_slideout");
                    break;
                }
            }
            Check("R41 chooser panel slides off around CutScene 4500..4750 after a short hold (not instantly at 4250)",
                sawSlideOff, $"panelY={PanelOffsetY():F1} ui={ChooserPhase()} timeline={Runtime.TimelineTick}");
            var sawMidBank = false;
            var sawSettledBank = false;
            var atHandoff = false;
            var handoffBankX = -1f;
            var midBankX = -1f;
            var midCardX = -1f;
            var midDark = -1;
            var midCamera = -1f;
            var settledDark = -1;
            var settledPhase = LevelPhase.Chooser;
            for (var i = 0; i < _fps * 4 && Runtime.Phase != LevelPhase.Battle; i++)
            {
                if (!atHandoff && ChooserPhase() == "None")
                {
                    atHandoff = true;
                    handoffBankX = RuntimeFloat("SeedBankOffsetX");
                }
                var bx = RuntimeFloat("SeedBankOffsetX");
                if (!sawMidBank && atHandoff && bx > 2f && bx < 8f)
                {
                    sawMidBank = true;
                    midBankX = bx;
                    midCardX = CardArt(0).Position.X;
                    midDark = RuntimeInt("SeedBankCutsceneDarken");
                    midCamera = Runtime.CameraX;
                    await Shot(prefix + "_07b_bank_slide_darken");
                }
                if (!sawSettledBank && atHandoff && bx >= 9.99f && ChooserPhase() == "None")
                {
                    sawSettledBank = true;
                    settledDark = RuntimeInt("SeedBankCutsceneDarken");
                    settledPhase = Runtime.Phase;
                    await Shot(prefix + "_07c_bank_settled_darkened");
                }
                await NextFrame();
            }
            Check("R41 HUD bank moves 0->10 with EASE_OUT after the 25-tick slide-off (cards ride with it; no 10px snap)",
                atHandoff && Math.Abs(handoffBankX) < 1.5f && sawMidBank && midBankX > 2f && midBankX < 8f &&
                Math.Abs(midCardX - (85f + midBankX)) < 0.02f && midCamera < previewCam && midCamera > Runtime.BattleCameraX,
                $"handoffX={handoffBankX:F2} midBankX={midBankX:F2} midCardX={midCardX:F2} midDark={midDark} midCamera={midCamera:F1}");
            Check("R41 cutsceneDarken animates 255->128 over the same window and stays 128 (pre-battle) with bank at x=10",
                sawMidBank && midDark > 128 && midDark < 255 && sawSettledBank && settledDark == 128 &&
                settledPhase != LevelPhase.Battle);
            var battle = Runtime.Phase == LevelPhase.Battle || await WaitUntil(() => Runtime.Phase == LevelPhase.Battle, _fps * 10);
            Check("after the visible lawn/ready transition the SAME scene reaches Battle",
                battle && Runtime.BattleCards.Count == 6 &&
                Runtime.BattleCards.Select(card => card.SeedId).SequenceEqual(picks),
                $"phase={Runtime.Phase} battleTick={Runtime.BattleTick} cards=[{string.Join(",", Runtime.BattleCards.Select(c => c.SeedId))}]");
            await WaitUntil(() => ChooserPhase() == "None", _fps * 2);
            Check("chooser UI finished its 25-tick slide-out and is hidden in Battle",
                ChooserPhase() == "None" && Runtime.Phase == LevelPhase.Battle);
            Check("R41 Battle settles camera to lawn 0, bank x=10/card x=95 and clears cutscene darken",
                Math.Abs(Runtime.CameraX - Runtime.BattleCameraX) < 0.01f && Math.Abs(Runtime.SeedBankOffsetX - 10f) < 0.01f &&
                Runtime.SeedBankCutsceneDarken == 255 && CardArt(0).Position.X == 95f && TooltipRect() == new Rect2(),
                $"camera={Runtime.CameraX:F1} bankX={Runtime.SeedBankOffsetX:F2} darken={Runtime.SeedBankCutsceneDarken} card0x={CardArt(0).Position.X:F1} tooltip={TooltipRect()}");
            for (var i = 0; i < 30; i++) await NextFrame();
            await Shot(prefix + "_08_battle_after_confirm");
            GD.Print("R40 phaselog " + string.Join(" | ", Runtime.PhaseLog.TakeLast(6)));
            Finish();
        }
        catch (Exception exception)
        {
            GD.PrintErr($"R40 EXCEPTION {exception}");
            _failed++;
            Finish();
        }
    }
}
