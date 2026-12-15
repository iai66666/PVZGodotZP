using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Godot;
using PVZGodotZP.Presentation.Reanim;
using PVZGodotZP.UI.Menus;
using PVZGodotZP.UI.Startup;
using MenuButton = PVZGodotZP.UI.Menus.MenuButton;

namespace PVZGodotZP.Dev;

/// <summary>
/// selector-r15 acceptance probe: lock truth from GameSelector::SyncProfile/SyncButtons and
/// the level plate timeline from DrawOverlay. Windowed only; uses PVZ_PROFILE_PATH from the
/// environment and never writes the real user://profile.json.
/// </summary>
public partial class SelectorR15Probe : Node
{
    private sealed class TraceRow
    {
        public string Tag = string.Empty;
        public string Phase = "?";
        public int Frame;
        public float BgX;
        public float BgY;
        public bool HasDigits;
        public bool DigitsVisible;
        public float DigitsX;
        public float DigitsY;
        public bool HasPreview;
        public bool PreviewVisible;
        public Color DigitsTint = Colors.White;
    }

    private string _case = "level2";
    private string _outDir = "work/selector-r15/probe";
    private string _language = "en";
    private int _fps = 60;
    private int _passed;
    private int _failed;
    private bool _tracing;
    private string _lastTraceKey = string.Empty;
    private bool _finished;
    private SelectorMenuScreen? _menu;
    private HashSet<string> _initialHiddenTracks = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<TraceRow> _rows = new();

    private bool PressesAdventure => _case.StartsWith("laugh", StringComparison.Ordinal);
    private bool IsFinishedProfile => _case is "finished";
    private bool IsPartialProfile => _case is "partial";
    private bool IsAdvanced => _case is not "level1" and not "laugh-new";
    private string ExpectedLevel => _case switch
    {
        "level1" or "laugh-new" => "1-1",
        "level2" or "laugh-advanced" or "press" => "1-2",
        "level11" => "2-1",
        "finished" => "5-10",
        _ => "2-1",
    };
    private string ShotPrefix => PressesAdventure ? (_case == "laugh-new" ? "laugh_new" : "laugh_adv") : _case;

    public override void _Ready()
    {
        ProcessPriority = 100;
        foreach (var raw in OS.GetCmdlineUserArgs())
        {
            if (raw.StartsWith("--r15-case=", StringComparison.Ordinal))
                _case = raw["--r15-case=".Length..];
            else if (raw.StartsWith("--r15-out=", StringComparison.Ordinal))
                _outDir = raw["--r15-out=".Length..];
            else if (raw.StartsWith("--r15-lang=", StringComparison.Ordinal))
                _language = raw["--r15-lang=".Length..];
            else if (raw.StartsWith("--max-fps=", StringComparison.Ordinal))
                int.TryParse(raw["--max-fps=".Length..], out _fps);
        }
        _fps = Math.Clamp(_fps, 10, 240);
        Engine.MaxFps = _fps;
        if (UserProfileStore.ProfilePath == UserProfileStore.DefaultProfilePath)
        {
            GD.PrintErr("R15 ABORT: PVZ_PROFILE_PATH must point to an isolated profile for the probe");
            GetTree().Quit(2);
            return;
        }
        GD.Print($"R15 begin case={_case} fps={_fps} lang={_language} path={UserProfileStore.ProfilePath}");
        _ = RunAsync();
    }

    private void Check(string name, bool condition, string detail = "")
    {
        if (condition)
        {
            _passed++;
            GD.Print("R15 PASS " + name);
        }
        else
        {
            _failed++;
            GD.PrintErr($"R15 FAIL {name} detail={detail}");
        }
    }

    private void Finish()
    {
        if (_finished)
            return;
        _finished = true;
        GD.Print($"R15 SUMMARY pass={_passed} fail={_failed} case={_case} fps={_fps}");
        GetTree().Quit(_failed == 0 ? 0 : 1);
    }

    private static object? Field(object target, string name) =>
        target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)?.GetValue(target);

    private static T? Field<T>(object target, string name) where T : class => Field(target, name) as T;

    private static string PhaseOf(SelectorMenuScreen menu) => Field(menu, "_phase")?.ToString() ?? "?";

    private static bool Same(float a, float b, float eps = 0.02f) => Math.Abs(a - b) <= eps;

    private static bool Near(Color a, Color b, float eps = 0.001f) =>
        Math.Abs(a.R - b.R) <= eps && Math.Abs(a.G - b.G) <= eps && Math.Abs(a.B - b.B) <= eps;

    private async Task NextFrame() => await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

    private async Task<bool> WaitUntil(Func<bool> condition, int timeoutFrames, string what)
    {
        for (var i = 0; i < timeoutFrames; i++)
        {
            if (condition())
                return true;
            await NextFrame();
        }
        GD.PrintErr($"R15 WAIT TIMEOUT {what}");
        return condition();
    }

    private void RecordTrace(string tag)
    {
        if (_menu == null || !GodotObject.IsInstanceValid(_menu))
            return;
        var menu = Field<ReanimPlayer>(_menu, "_menu");
        if (menu == null || !GodotObject.IsInstanceValid(menu))
            return;
        var digits = Field<MenuLevelNumbers>(_menu, "_levelDigits");
        var preview = Field<ReanimPlayer>(_menu, "_lockedPreview");
        var bg = menu.GetTrackTransform("SelectorScreen_BG_Right").Origin;
        var row = new TraceRow
        {
            Tag = tag,
            Phase = PhaseOf(_menu),
            Frame = menu.CurrentGlobalFrame,
            BgX = bg.X,
            BgY = bg.Y,
            HasDigits = digits != null,
            DigitsVisible = digits?.Visible == true,
            DigitsX = digits?.Position.X ?? float.NaN,
            DigitsY = digits?.Position.Y ?? float.NaN,
            HasPreview = preview != null && GodotObject.IsInstanceValid(preview),
            PreviewVisible = preview?.Visible == true,
            DigitsTint = digits?.Tint ?? Colors.White,
        };
        var key = string.Join("|", row.Phase, row.Frame, row.BgY.ToString("F2"), row.HasDigits, row.DigitsVisible,
            row.DigitsX.ToString("F2"), row.DigitsY.ToString("F2"), row.HasPreview, row.PreviewVisible,
            row.DigitsTint.R.ToString("F2"));
        if (tag != "ready" && key == _lastTraceKey)
            return;
        _lastTraceKey = key;
        _rows.Add(row);
        if (tag == "ready" || row.Phase != "Starting")
            GD.Print($"R15 TRACE tag={tag} phase={row.Phase} frame={row.Frame} bg=({row.BgX:F2},{row.BgY:F2}) " +
                     $"digits={row.HasDigits} digitsVisible={row.DigitsVisible} digitsPos=({row.DigitsX:F2},{row.DigitsY:F2}) " +
                     $"preview={row.HasPreview} previewVisible={row.PreviewVisible} tint={row.DigitsTint.R:F3}");
    }

    public override void _Process(double delta)
    {
        if (_tracing)
            RecordTrace("process");
    }

    private async Task ShotNow(string name)
    {
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        var image = GetViewport().GetTexture().GetImage();
        if (image == null)
        {
            GD.PrintErr($"R15 SHOT FAILED {name}: null image");
            return;
        }
        if (image.GetWidth() != 800 || image.GetHeight() != 600)
            image.Resize(800, 600, Image.Interpolation.Bilinear);
        var directory = ProjectSettings.GlobalizePath("res://" + _outDir.TrimEnd('/'));
        Directory.CreateDirectory(directory);
        var path = Path.Combine(directory, name + ".png");
        var error = image.SavePng(path);
        GD.Print($"R15 SHOT name={name} path={path} error={error} phase={(_menu == null ? "?" : PhaseOf(_menu))}");
    }

    private void SeedProfile()
    {
        var path = ProjectSettings.GlobalizePath(UserProfileStore.ProfilePath);
        if (File.Exists(path))
            File.Delete(path);
        var profile = UserProfileStore.LoadOrCreate();
        profile.Name = "Player";
        switch (_case)
        {
            case "level1":
            case "laugh-new":
                profile.Level = 1;
                profile.Unlocks = new List<string> { "SUNFLOWER" };
                profile.AdventureFinished = false;
                break;
            case "level2":
            case "laugh-advanced":
            case "press":
                profile.Level = 2;
                profile.Unlocks = new List<string> { "SUNFLOWER" };
                profile.AdventureFinished = false;
                break;
            case "partial":
                profile.Level = 11;
                profile.Unlocks = new List<string> { "SUNFLOWER", "MINIGAMES" };
                profile.AdventureFinished = false;
                break;
            case "finished":
                profile.Level = 50;
                profile.Unlocks = new List<string> { "SUNFLOWER", "WALLNUT" };
                profile.AdventureFinished = true;
                break;
            case "level11":
            default:
                profile.Level = 11;
                profile.Unlocks = new List<string> { "SUNFLOWER", "WALLNUT" };
                profile.AdventureFinished = false;
                break;
        }
        UserProfileStore.SetLanguage(profile, _language);
        if (_case == "switch")
        {
            UserProfileStore.TryCreateProfile("Done", out var done);
            done!.Level = 50;
            done.Unlocks = new List<string> { "SUNFLOWER", "WALLNUT" };
            done.AdventureFinished = true;
            UserProfileStore.Save(done);
            UserProfileStore.SwitchProfile("Player");
        }
        var saved = UserProfileStore.LoadOrCreate();
        GD.Print($"R15 seeded case={_case} name={saved.Name} level={saved.Level} unlocks=[{string.Join(",", saved.Unlocks)}] " +
                 $"adventureFinished={saved.AdventureFinished} lang={saved.Language}");
    }

    private static Dictionary<string, MenuButton> Buttons(SelectorMenuScreen menu)
    {
        var result = new Dictionary<string, MenuButton>(StringComparer.OrdinalIgnoreCase);
        if (Field(menu, "_buttons") is IEnumerable buttons)
            foreach (var item in buttons)
                if (item is MenuButton button)
                    result[button.Name.ToString()] = button;
        return result;
    }

    private int ActiveEvilLaughVoices()
    {
        if (_menu == null)
            return -1;
        var director = GetNodeOrNull("/root/AudioDirector");
        if (director == null)
            return -1;
        var voices = director.GetType().GetField("_sfx", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(director) as IEnumerable;
        if (voices == null)
            return -1;
        var evil = Field(_menu, "_evilLaugh");
        var count = 0;
        foreach (var item in voices)
            if (item is AudioStreamPlayer player && player.Playing && ReferenceEquals(player.Stream, evil))
                count++;
        return count;
    }

    private static string ButtonState(Dictionary<string, MenuButton> buttons) =>
        string.Join(" ", buttons.OrderBy(pair => pair.Key).Select(pair =>
            $"{pair.Key}:locked={pair.Value.Locked},tint={pair.Value.LockedTint.R:F3}"));

    private void CheckModeLayout(Dictionary<string, MenuButton> buttons, bool minigameLocked, bool puzzleLocked, bool survivalLocked, string context)
    {
        Check($"{context}: MiniGames button lock={minigameLocked}",
            buttons.TryGetValue("MiniGames", out var mini) && mini.Locked == minigameLocked &&
            Near(mini.LockedTint, minigameLocked ? new Color(128f / 255f, 128f / 255f, 128f / 255f, 1f) : Colors.White),
            ButtonState(buttons));
        Check($"{context}: Puzzle button lock={puzzleLocked}",
            buttons.TryGetValue("Puzzle", out var puzzle) && puzzle.Locked == puzzleLocked &&
            Near(puzzle.LockedTint, puzzleLocked ? new Color(128f / 255f, 128f / 255f, 128f / 255f, 1f) : Colors.White),
            ButtonState(buttons));
        Check($"{context}: Survival button lock={survivalLocked}",
            buttons.TryGetValue("Survival", out var survival) && survival.Locked == survivalLocked &&
            Near(survival.LockedTint, survivalLocked ? new Color(128f / 255f, 128f / 255f, 128f / 255f, 1f) : Colors.White),
            ButtonState(buttons));
    }

    private async Task RunVisualChecks()
    {
        var menu = Field<ReanimPlayer>(_menu!, "_menu")!;
        var digits = Field<MenuLevelNumbers>(_menu!, "_levelDigits");
        var preview = Field<ReanimPlayer>(_menu!, "_lockedPreview");
        var bg = menu.GetTrackTransform("SelectorScreen_BG_Right").Origin;
        var phase = PhaseOf(_menu!);
        var buttons = Buttons(_menu!);

        Check("reaches Idle", phase == "Idle", phase);
        Check("layout mode / level text", (string?)Field(_menu!, "_profileMode") == (IsAdvanced ? "advanced" : "new") &&
            (string?)Field(_menu!, "_levelText") == ExpectedLevel,
            $"mode={(string?)Field(_menu!, "_profileMode")} level={(string?)Field(_menu!, "_levelText")} expected={ExpectedLevel}");
        var adventure = Field<MenuButton>(_menu!, "_adventureButton");
        var expectedButton = IsAdvanced ? "Adventure" : "StartAdventure";
        Check($"Adventure button is {expectedButton} and enabled",
            adventure != null && adventure.Name.ToString() == expectedButton && !adventure.Locked && Near(adventure.Modulate, Colors.White),
            $"button={adventure?.Name} locked={adventure?.Locked} modulate={adventure?.Modulate}");
        Check("requested level id", ResolveAdventureLevelId() == ExpectedLevel, ResolveAdventureLevelId());

        var expectedAll = IsFinishedProfile;
        var expectedMini = expectedAll || IsPartialProfile;
        CheckModeLayout(buttons, !expectedMini, !expectedAll, !expectedAll, "Idle buttons");
        Check("aggregate _modesUnlocked is true only when all three modes are unlocked",
            (bool?)Field(_menu!, "_modesUnlocked") == expectedAll,
            $"actual={(bool?)Field(_menu!, "_modesUnlocked")} expected={expectedAll}");
        Check("per-mode flags",
            (bool?)Field(_menu!, "_minigamesLocked") == !expectedMini &&
            (bool?)Field(_menu!, "_puzzleLocked") == !expectedAll &&
            (bool?)Field(_menu!, "_survivalLocked") == !expectedAll,
            $"locked=({(bool?)Field(_menu!, "_minigamesLocked")},{(bool?)Field(_menu!, "_puzzleLocked")},{(bool?)Field(_menu!, "_survivalLocked")})");

        var opening = _rows.Where(row => row.Phase == "Opening").ToList();
        var signing = _rows.Where(row => row.Phase == "Sign").ToList();
        var idle = _rows.Where(row => row.Phase == "Idle").ToList();
        Check("trace saw Opening, Sign and Idle", opening.Count > 0 && signing.Count > 0 && idle.Count > 0,
            $"counts={opening.Count}/{signing.Count}/{idle.Count}");

        if (IsAdvanced)
        {
            Check("advanced Idle exposes LevelNumbers visible at rest BG_Right",
                digits != null && digits.Visible && digits.Position == bg && Same(bg.X, 71f) && Same(bg.Y, 41f) && digits.ZIndex == 50,
                $"digits={digits?.Visible} pos={digits?.Position} bg={bg} z={digits?.ZIndex}");
            Check("Opening trace contains the rising motion from bottom (>=590) to landed y=41",
                opening.Max(row => row.BgY) >= 590f && opening.Min(row => row.BgY) <= 42f &&
                opening.Zip(opening.Skip(1), (a, b) => b.BgY <= a.BgY + 0.02f).All(ok => ok),
                $"min={opening.Min(row => row.BgY):F2} max={opening.Max(row => row.BgY):F2} count={opening.Count}");
            Check("Opening trace has multiple intermediate numeral positions (not popped in at Idle)",
                opening.Select(row => Mathf.RoundToInt(row.BgY)).Distinct().Count(rowY => rowY > 45 && rowY < 595) >= 5,
                string.Join(",", opening.Select(row => row.BgY.ToString("F1"))));
            Check("every Opening frame draws LevelNumbers visible and anchored to live BG_Right",
                opening.All(row => row.HasDigits && row.DigitsVisible && Same(row.DigitsX, row.BgX) && Same(row.DigitsY, row.BgY)),
                string.Join(" | ", opening.Where(row => !(row.HasDigits && row.DigitsVisible && Same(row.DigitsY, row.BgY)))
                    .Select(row => $"{row.Tag}/{row.Frame}:bgY={row.BgY:F2},dVis={row.DigitsVisible},dY={row.DigitsY:F2}")));
            Check("every Sign frame keeps LevelNumbers visible and anchored",
                signing.All(row => row.HasDigits && row.DigitsVisible && Same(row.DigitsX, row.BgX) && Same(row.DigitsY, row.BgY)),
                string.Join(" | ", signing.Where(row => !(row.HasDigits && row.DigitsVisible && Same(row.DigitsY, row.BgY)))
                    .Select(row => $"{row.Tag}/{row.Frame}:bgY={row.BgY:F2},dVis={row.DigitsVisible},dY={row.DigitsY:F2}")));
            Check("every Idle trace frame keeps LevelNumbers visible at landed y=41",
                idle.All(row => row.HasDigits && row.DigitsVisible && Same(row.DigitsX, 71f) && Same(row.DigitsY, 41f)),
                string.Join(" | ", idle.Take(5).Select(row => $"{row.Frame}:pos=({row.DigitsX},{row.DigitsY}),vis={row.DigitsVisible}")));
            Check("Idle has no fallback label when digit atlas is present", Field<MenuText>(_menu!, "_levelLabel") == null);
            Check("digits live above menu/preview layers", digits != null && digits.ZIndex > menu.ZIndex && digits.ZIndex >= 50);
        }
        else
        {
            Check("StartAdventure layout has no LevelNumbers or fallback label",
                digits == null && Field<MenuText>(_menu!, "_levelLabel") == null);
            Check("StartAdventure trace never shows a numeric plate",
                _rows.All(row => !row.HasDigits));
        }

        if (expectedAll)
        {
            Check("AdventureFinished removes the locked preview and nothing is hidden in main menu during Opening",
                preview == null && !_initialHiddenTracks.Contains("SelectorScreen_Survival_button") &&
                !_initialHiddenTracks.Contains("SelectorScreen_Challenges_button") &&
                !_initialHiddenTracks.Contains("SelectorScreen_ZenGarden_button"),
                $"preview={preview != null} hidden=[{string.Join(",", _initialHiddenTracks)}]");
        }
        else
        {
            Check("locked preview exists, grey 128 and is hidden once real buttons take over",
                preview != null && Near(preview.Tint, new Color(128f / 255f, 128f / 255f, 128f / 255f, 1f)) && !preview.Visible,
                $"preview={preview != null} tint={preview?.Tint} visible={preview?.Visible}");
            Check("Opening trace shows the locked preview while the tombstone is still rising",
                opening.Any(row => row.HasPreview && row.PreviewVisible) && signing.All(row => !row.PreviewVisible),
                $"openingWithPreview={opening.Count(row => row.PreviewVisible)} signVisible={signing.Count(row => row.PreviewVisible)}");
        }

        if (IsPartialProfile)
        {
            Check("partial unlock: MiniGames track stays normal in main menu and hidden from locked preview",
                !_initialHiddenTracks.Contains("SelectorScreen_Survival_button") &&
                preview != null && preview.Visible == false && preview.HiddenTracks.Contains("SelectorScreen_Survival_button"),
                $"initialHidden=[{string.Join(",", _initialHiddenTracks)}] previewHidden=[{string.Join(",", preview?.HiddenTracks ?? new HashSet<string>())}]");
            Check("partial unlock: Puzzle/Survival tracks are moved into the grey preview",
                _initialHiddenTracks.Contains("SelectorScreen_Challenges_button") &&
                _initialHiddenTracks.Contains("SelectorScreen_ZenGarden_button") &&
                preview != null && !preview.HiddenTracks.Contains("SelectorScreen_Challenges_button") &&
                !preview.HiddenTracks.Contains("SelectorScreen_ZenGarden_button"));
        }
        else if (!expectedAll)
        {
            Check("all three mode tracks are hidden in main menu during Opening and shown by the grey preview",
                _initialHiddenTracks.Contains("SelectorScreen_Survival_button") &&
                _initialHiddenTracks.Contains("SelectorScreen_Challenges_button") &&
                _initialHiddenTracks.Contains("SelectorScreen_ZenGarden_button") &&
                preview != null &&
                !preview.HiddenTracks.Contains("SelectorScreen_Survival_button") &&
                !preview.HiddenTracks.Contains("SelectorScreen_Challenges_button") &&
                !preview.HiddenTracks.Contains("SelectorScreen_ZenGarden_button"),
                $"initialHidden=[{string.Join(",", _initialHiddenTracks)}] previewHidden=[{string.Join(",", preview?.HiddenTracks ?? new HashSet<string>())}]");
        }

        await NextFrame();
        await ShotNow(ShotPrefix + "_idle");
        GD.Print($"R15 STATE idle fps={_fps} case={_case} mode={(string?)Field(_menu!, "_profileMode")} level={(string?)Field(_menu!, "_levelText")} " +
                 $"modesUnlocked={(bool?)Field(_menu!, "_modesUnlocked")} minigamesLocked={(bool?)Field(_menu!, "_minigamesLocked")} " +
                 $"puzzleLocked={(bool?)Field(_menu!, "_puzzleLocked")} survivalLocked={(bool?)Field(_menu!, "_survivalLocked")} " +
                 $"buttons=[{ButtonState(buttons)}]");
        if (digits != null)
            GD.Print($"R15 DIGITS stage={digits.Stage} sub={digits.Sub} visible={digits.Visible} position={digits.Position} tint={digits.Tint} z={digits.ZIndex}");
    }

    private string ResolveAdventureLevelId()
    {
        var method = typeof(SelectorMenuScreen).GetMethod("ResolveAdventureLevelId", BindingFlags.Instance | BindingFlags.NonPublic);
        return (string?)method!.Invoke(_menu, null) ?? "null";
    }

    private async Task PushClick(Vector2 point)
    {
        GetViewport().PushInput(new InputEventMouseMotion { Position = point, GlobalPosition = point }, true);
        await NextFrame();
        GetViewport().PushInput(new InputEventMouseButton { Position = point, GlobalPosition = point, ButtonIndex = MouseButton.Left, Pressed = true, ButtonMask = MouseButtonMask.Left }, true);
        await NextFrame();
        GetViewport().PushInput(new InputEventMouseButton { Position = point, GlobalPosition = point, ButtonIndex = MouseButton.Left, Pressed = false }, true);
        await NextFrame();
    }

    private async Task RunSwitchChecks()
    {
        _tracing = false;
        var apply = typeof(SelectorMenuScreen).GetMethod("ApplyProfile", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var done = UserProfileStore.FindProfile("Done");
        Check("switch fixture has an AdventureFinished profile", done != null && done.AdventureFinished && done.Level == 50);
        apply.Invoke(_menu, new object?[] { done });
        await NextFrame();
        await NextFrame();
        var menu = Field<ReanimPlayer>(_menu!, "_menu")!;
        var digits = Field<MenuLevelNumbers>(_menu!, "_levelDigits");
        var preview = Field<ReanimPlayer>(_menu!, "_lockedPreview");
        var buttons = Buttons(_menu!);
        Check("switching to AdventureFinished via SyncProfile rebuilds unlocked ADVANCED layout",
            (string?)Field(_menu!, "_playerName") == "Done" && (string?)Field(_menu!, "_profileMode") == "advanced" &&
            (string?)Field(_menu!, "_levelText") == "5-10" && (bool?)Field(_menu!, "_modesUnlocked") == true &&
            (bool?)Field(_menu!, "_minigamesLocked") == false && (bool?)Field(_menu!, "_puzzleLocked") == false &&
            (bool?)Field(_menu!, "_survivalLocked") == false,
            $"name={(string?)Field(_menu!, "_playerName")} mode={(string?)Field(_menu!, "_profileMode")} level={(string?)Field(_menu!, "_levelText")} modes={(bool?)Field(_menu!, "_modesUnlocked")}");
        Check("switched unlocked buttons are all bright and unlocked",
            buttons.TryGetValue("Adventure", out var adv) && !adv.Locked && Near(adv.Modulate, Colors.White) &&
            buttons.TryGetValue("MiniGames", out var mini) && !mini.Locked && Near(mini.LockedTint, Colors.White) &&
            buttons.TryGetValue("Puzzle", out var puzzle) && !puzzle.Locked && Near(puzzle.LockedTint, Colors.White) &&
            buttons.TryGetValue("Survival", out var survival) && !survival.Locked && Near(survival.LockedTint, Colors.White),
            ButtonState(buttons));
        Check("switched unlocked menu has no grey preview and hides reanim button tracks under real buttons",
            preview == null &&
            menu.HiddenTracks.Contains("SelectorScreen_Survival_button") &&
            menu.HiddenTracks.Contains("SelectorScreen_Challenges_button") &&
            menu.HiddenTracks.Contains("SelectorScreen_ZenGarden_button") &&
            menu.HiddenTracks.Contains("SelectorScreen_Adventure_button") &&
            menu.HiddenTracks.Contains("SelectorScreen_StartAdventure_button") &&
            menu.HiddenTracks.Contains("SelectorScreen_Vasebreaker_button"),
            $"preview={preview != null} hidden=[{string.Join(",", menu.HiddenTracks)}]");
        Check("switched AdventureFinished owner gets rebuilt LevelNumbers 5-10 visible at rest",
            digits != null && digits.Visible && digits.Stage == 5 && digits.Sub == 10 &&
            digits.Position == new Vector2(71f, 41f) && digits.ZIndex == 50,
            $"digits={digits != null} vis={digits?.Visible} stage={digits?.Stage} sub={digits?.Sub} pos={digits?.Position}");
        Check("rebuilt menu is the finished sign pose and profile name is Done!",
            menu != null && menu.IsFinished && Field<MenuText>(_menu!, "_profileName")?.Text == "Done!");
        await ShotNow("switch_unlocked_idle");

        var player = UserProfileStore.FindProfile("Player");
        apply.Invoke(_menu, new object?[] { player });
        await NextFrame();
        await NextFrame();
        menu = Field<ReanimPlayer>(_menu!, "_menu")!;
        digits = Field<MenuLevelNumbers>(_menu!, "_levelDigits");
        preview = Field<ReanimPlayer>(_menu!, "_lockedPreview");
        buttons = Buttons(_menu!);
        Check("switching back to seed-unlocked Player restores locked ADVANCED layout at 2-1",
            (string?)Field(_menu!, "_playerName") == "Player" && (string?)Field(_menu!, "_profileMode") == "advanced" &&
            (string?)Field(_menu!, "_levelText") == "2-1" && (bool?)Field(_menu!, "_modesUnlocked") == false &&
            (bool?)Field(_menu!, "_minigamesLocked") == true && (bool?)Field(_menu!, "_puzzleLocked") == true &&
            (bool?)Field(_menu!, "_survivalLocked") == true,
            $"name={(string?)Field(_menu!, "_playerName")} mode={(string?)Field(_menu!, "_profileMode")} level={(string?)Field(_menu!, "_levelText")} modes={(bool?)Field(_menu!, "_modesUnlocked")}");
        CheckModeLayout(buttons, true, true, true, "switch back");
        Check("switched back grey preview is hidden in Idle and owns exactly the three mode tracks",
            preview != null && !preview.Visible && Near(preview.Tint, new Color(128f / 255f, 128f / 255f, 128f / 255f)) &&
            !preview.HiddenTracks.Contains("SelectorScreen_Survival_button") &&
            !preview.HiddenTracks.Contains("SelectorScreen_Challenges_button") &&
            !preview.HiddenTracks.Contains("SelectorScreen_ZenGarden_button") && preview.HiddenTracks.Count == 48 - 3,
            $"preview={preview != null} visible={preview?.Visible} hiddenCount={preview?.HiddenTracks.Count}");
        Check("switching back replaces digits with 2-1 visible at rest",
            digits != null && digits.Visible && digits.Stage == 2 && digits.Sub == 1 && digits.Position == new Vector2(71f, 41f),
            $"digits={digits != null} vis={digits?.Visible} stage={digits?.Stage} sub={digits?.Sub} pos={digits?.Position}");
        await ShotNow("switch_locked_again_idle");
        GD.Print("R15 SWITCH transition Done(AdventureFinished,50) -> Player(seed-unlocked,11) verified");
    }

    private async Task RunPressOffsetCheck()
    {
        _tracing = false;
        var menu = Field<ReanimPlayer>(_menu!, "_menu")!;
        var digits = Field<MenuLevelNumbers>(_menu!, "_levelDigits");
        var adventure = Field<MenuButton>(_menu!, "_adventureButton")!;
        var bg = menu.GetTrackTransform("SelectorScreen_BG_Right").Origin;
        Check("press nudge fixture: digits at rest before press", digits != null && digits.Position == bg);
        var point = adventure.GlobalPosition + adventure.Size * 0.5f;
        GetViewport().PushInput(new InputEventMouseMotion { Position = point, GlobalPosition = point }, true);
        await NextFrame();
        adventure.EmitSignal(Control.SignalName.MouseEntered);
        await NextFrame();
        GetViewport().PushInput(new InputEventMouseButton { Position = point, GlobalPosition = point, ButtonIndex = MouseButton.Left, Pressed = true, ButtonMask = MouseButtonMask.Left }, true);
        await NextFrame();
        Check("holding Adventure button sets MenuButton pressed+hovered visual",
            adventure.IsPressedAndHovered, $"pressedHovered={adventure.IsPressedAndHovered}");
        Check("held Adventure button nudges LevelNumbers by original (+1,+1)",
            digits != null && digits.Position == bg + Vector2.One,
            $"digitsPos={digits?.Position} bg={bg} expected={bg + Vector2.One}");
        await ShotNow("press_offset_1px");
        GetViewport().PushInput(new InputEventMouseButton { Position = point, GlobalPosition = point, ButtonIndex = MouseButton.Left, Pressed = false }, true);
        await NextFrame();
        await NextFrame();
        Check("releasing Adventure starts the same entry and clears the +1 nudge",
            PhaseOf(_menu!) == "Starting" && !adventure.IsPressedAndHovered && digits != null && digits.Position == bg,
            $"phase={PhaseOf(_menu!)} pressedHovered={adventure.IsPressedAndHovered} digitsPos={digits?.Position} bg={bg}");
        GD.Print($"R15 PRESS offset=+1 held, rest={bg}, afterRelease={digits?.Position}, phase={PhaseOf(_menu!)}");
    }

    private async Task RunLaughChecks(Dictionary<string, MenuButton> buttons)
    {
        _tracing = false;
        var adventure = Field<MenuButton>(_menu!, "_adventureButton")!;
        var digits = Field<MenuLevelNumbers>(_menu!, "_levelDigits");
        var expectedButton = IsAdvanced ? "Adventure" : "StartAdventure";
        Check("laugh case uses the visible real Adventure entry",
            adventure.Name.ToString() == expectedButton && buttons.ContainsKey(expectedButton) && ResolveAdventureLevelId() == ExpectedLevel,
            $"{adventure.Name} -> {ResolveAdventureLevelId()}");
        var point = adventure.GlobalPosition + adventure.Size * 0.5f;
        await PushClick(point);
        Check("real viewport click on Adventure enters Starting", PhaseOf(_menu!) == "Starting", PhaseOf(_menu!));
        var crossed = await WaitUntil(() => (bool?)Field(_menu!, "_evilLaughPlayed") == true, _fps * 4, "evillaugh threshold");
        var tick = (int)(Field(_menu!, "_lastStartTick") ?? -1);
        Check("evillaugh fires after crossing tick 125", crossed && tick >= 125 && tick <= 132, $"crossed={crossed} tick={tick}");
        Check("evillaugh fires before completion/transition and before RequestBattle (>450)",
            (bool?)Field(_menu!, "_transitioning") == false && tick <= 450 &&
            (StartupTransition.Instance == null || !StartupTransition.Instance.IsTransitioning),
            $"tick={tick} transitioning={Field(_menu!, "_transitioning")} autoload={(StartupTransition.Instance != null)}");
        Check("non-new/non-1-0 profile still plays before transition (requested level is not 1-0)",
            ExpectedLevel == "1-1" || (ExpectedLevel != "1-0" && ResolveAdventureLevelId() != "1-0"), $"requested={ResolveAdventureLevelId()}");
        var voices = await WaitUntil(() => ActiveEvilLaughVoices() >= 1, 3, "active evillaugh voice") ? ActiveEvilLaughVoices() : 0;
        Check("evillaugh.ogg is the actual playing Sfx voice in AudioDirector", voices == 1, $"activeVoices={voices}");
        if (digits != null)
        {
            var wanted = new Color(80f / 255f, 80f / 255f, 80f / 255f);
            Check("Starting flash tints LevelNumbers with Adventure button's dark background",
                Near(digits.Tint, wanted) && Near(adventure.Modulate, wanted) && Near(digits.Tint, adventure.Modulate),
                $"tick={tick} digitsTint={digits.Tint} buttonModulate={adventure.Modulate}");
        }
        await ShotNow(ShotPrefix + "_starting_evillaugh");
        await NextFrame();
        await NextFrame();
        await NextFrame();
        var voicesLater = ActiveEvilLaughVoices();
        Check("evillaugh remains a single play (play-once latch, no duplicate voices)",
            (bool?)Field(_menu!, "_evilLaughPlayed") == true && voicesLater == 1, $"voicesLater={voicesLater}");
        GD.Print($"R15 LAUGH case={_case} fps={_fps} button={adventure.Name} requested={ResolveAdventureLevelId()} " +
                 $"crossTick={tick} evilLaughPlayed={(bool?)Field(_menu!, "_evilLaughPlayed")} activeVoices={voices} voicesAfter4Frames={voicesLater} " +
                 $"profileMode={(string?)Field(_menu!, "_profileMode")} level={(string?)Field(_menu!, "_levelText")}");
    }

    private async Task RunAsync()
    {
        try
        {
            SeedProfile();
            var scene = GD.Load<PackedScene>("res://src/Scenes/MainMenu.tscn");
            _menu = scene.Instantiate<SelectorMenuScreen>();
            AddChild(_menu);
            GD.Print($"R15 READY phase={PhaseOf(_menu)} mode={(string?)Field(_menu, "_profileMode")} level={(string?)Field(_menu, "_levelText")} " +
                     $"modesUnlocked={(bool?)Field(_menu, "_modesUnlocked")}");
            RecordTrace("ready");
            _tracing = true;

            var initialDigits = Field<MenuLevelNumbers>(_menu, "_levelDigits");
            var initialPreview = Field<ReanimPlayer>(_menu, "_lockedPreview");
            var initialMenu = Field<ReanimPlayer>(_menu, "_menu")!;
            _initialHiddenTracks = new HashSet<string>(initialMenu.HiddenTracks, StringComparer.OrdinalIgnoreCase);
            var initialBg = initialMenu.GetTrackTransform("SelectorScreen_BG_Right").Origin;
            if (IsAdvanced)
            {
                Check("first Opening frame already owns visible LevelNumbers at the off-screen tombstone (y=600)",
                    PhaseOf(_menu) == "Opening" && initialDigits != null && initialDigits.Visible &&
                    Same(initialDigits.Position.X, initialBg.X) && Same(initialDigits.Position.Y, initialBg.Y) && Same(initialBg.Y, 600f),
                    $"phase={PhaseOf(_menu)} digits={initialDigits?.Visible} pos={initialDigits?.Position} bg={initialBg}");
                var expectedParts = ExpectedLevel.Split('-');
                var expectedStage = int.Parse(expectedParts[0]);
                var expectedSub = int.Parse(expectedParts[1]);
                Check("LevelNumbers parse saved progress into correct stage/sub cels",
                    initialDigits != null && initialDigits.Stage == expectedStage && initialDigits.Sub == expectedSub,
                    $"stage={initialDigits?.Stage} sub={initialDigits?.Sub} expected={expectedStage}-{expectedSub}");
            }
            else
            {
                Check("first Opening frame has no LevelNumbers for StartAdventure layout", initialDigits == null);
            }
            if (IsFinishedProfile)
                Check("first Opening frame has no locked preview when AdventureFinished", initialPreview == null);
            else
                Check("first Opening frame draws locked mode tracks grey in the preview",
                    initialPreview != null && initialPreview.Visible && Near(initialPreview.Tint, new Color(128f / 255f, 128f / 255f, 128f / 255f)),
                    $"preview={initialPreview != null} tint={initialPreview?.Tint}");

            var earlyShot = false;
            var midShot = false;
            var timeout = _fps * 20;
            var idle = false;
            for (var i = 0; i < timeout; i++)
            {
                await NextFrame();
                var menu = Field<ReanimPlayer>(_menu, "_menu");
                if (menu == null || !GodotObject.IsInstanceValid(menu))
                    continue;
                var phase = PhaseOf(_menu);
                var y = menu.GetTrackTransform("SelectorScreen_BG_Right").Origin.Y;
                if (phase == "Opening" && !earlyShot && y < 520f && y > 340f)
                {
                    earlyShot = true;
                    await ShotNow(ShotPrefix + "_open_early");
                }
                else if (phase == "Opening" && !midShot && y < 300f && y > 80f)
                {
                    midShot = true;
                    await ShotNow(ShotPrefix + "_open_mid");
                }
                if (phase == "Idle")
                {
                    idle = true;
                    break;
                }
            }
            Check("reached Idle before timeout", idle, PhaseOf(_menu));
            await NextFrame();
            await NextFrame();
            await RunVisualChecks();
            if (_case == "switch")
                await RunSwitchChecks();
            if (_case == "press")
                await RunPressOffsetCheck();
            if (PressesAdventure)
                await RunLaughChecks(Buttons(_menu!));
            GD.Print($"R15 TRACE-SUMMARY case={_case} fps={_fps} rows={_rows.Count} opening={_rows.Count(r => r.Phase == "Opening")} " +
                     $"sign={_rows.Count(r => r.Phase == "Sign")} idle={_rows.Count(r => r.Phase == "Idle")}");
        }
        catch (Exception exception)
        {
            _failed++;
            GD.PrintErr("R15 EXCEPTION " + exception);
        }
        Finish();
    }
}
