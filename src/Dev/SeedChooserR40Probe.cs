using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Godot;
using PVZGodotZP.Data;
using PVZGodotZP.Level;

namespace PVZGodotZP.Dev;

/// <summary>
/// r40-chooser acceptance probe. Instantiates the real LevelScene and drives the real Godot
/// Viewport with InputEventMouseMotion / InputEventMouseButton (PushInput) — it never calls
/// HandleChooserPointerDown / ConfirmChooser directly. Verifies the rebuilt SeedChooserScreen:
/// 25-tick slide-in gate, 8-column layout, click picks -> 25-tick flight to bank, bank click
/// cancels (seed flies home), bank full -> Start enabled, Let's Rock -> LawnLay/Ready -> Battle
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
            var ready = await WaitUntil(() => ChooserPhase() == "Interactive" && Runtime.Phase == LevelPhase.Chooser, _fps * 4);
            Check("real LevelScene enters chooser and finishes the 25-tick slide-in", ready,
                $"phase={Runtime.Phase} ui={ChooserPhase()} bank={SceneInt("_chooserSeedsInBank")}");
            if (!ready) { Finish(); return; }
            var prefix = $"{_case}_{_fps}";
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
            MoveMouse(new Vector2(700, 300));
            await NextFrame();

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
                    landedSnap.BankSlot == 0 && StartEnabled() == false,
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
                Check("real click PEASHOOTER begins FLYING_TO_BANK, bank count 1/6 immediately",
                    Selection().SequenceEqual(new[] { "PEASHOOTER" }) &&
                    afterPick.State == "FlyingToBank" && SceneInt("_chooserSeedsInBank") == 1 &&
                    SceneInt("_chooserSeedsInFlight") == 1 && StartEnabled() == false,
                    $"state={afterPick.State} x={afterPick.X} y={afterPick.Y}");
                await Shot(prefix + "_03_seed_flying");
                var landed = await WaitUntil(() => Seeds()[0].State == "InBank", _fps * 2);
                var landedSeed = Seeds()[0];
                Check("seed reaches bank slot 0 at (85,8) after ~25 ticks (bright card in bank, ghost in grid)",
                    landed && landedSeed.X == 85 && landedSeed.Y == 8 && landedSeed.BankSlot == 0 &&
                    SceneInt("_chooserSeedsInFlight") == 0 && !StartEnabled(),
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
            for (var i = 0; i < 4; i++) await NextFrame();
            await Shot(prefix + "_07_confirm_slideout");
            var battle = await WaitUntil(() => Runtime.Phase == LevelPhase.Battle, _fps * 10);
            Check("after the visible lawn/ready transition the SAME scene reaches Battle",
                battle && Runtime.BattleCards.Count == 6 &&
                Runtime.BattleCards.Select(card => card.SeedId).SequenceEqual(picks),
                $"phase={Runtime.Phase} battleTick={Runtime.BattleTick} cards=[{string.Join(",", Runtime.BattleCards.Select(c => c.SeedId))}]");
            await WaitUntil(() => ChooserPhase() == "None", _fps * 2);
            Check("chooser UI finished its 25-tick slide-out and is hidden in Battle",
                ChooserPhase() == "None" && Runtime.Phase == LevelPhase.Battle);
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
