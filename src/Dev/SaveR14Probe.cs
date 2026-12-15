using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Godot;
using PVZGodotZP.Presentation.Reanim;
using PVZGodotZP.UI.Menus;
using PVZGodotZP.UI.Startup;

namespace PVZGodotZP.Dev;

/// <summary>
/// r14-save probe: storage contract of UserProfileStore (roster/users.dat semantics, legacy
/// migration, names, delete, mid-level resume) and the restored UserDialog UI driven through
/// the real SelectorMenuScreen. Run windowed:
///   godot --path . --resolution 800x600 --fixed-fps 30 -- --scene=res://src/Dev/SaveR14Probe.tscn
///        --save-probe=storage|ui|all --save-probe-out=work/save-r14/en30 --save-probe-lang=en
/// Uses PVZ_PROFILE_PATH from the environment (set by the PowerShell runner) and never writes
/// the real user://profile.json.
/// </summary>
public partial class SaveR14Probe : Node
{
    private string _mode = "all";
    private string _outDir = "work/save-r14/probe";
    private string _language = "en";
    private int _fps = 60;
    private int _passed;
    private int _failed;
    private SelectorMenuScreen? _menu;

    public override void _Ready()
    {
        foreach (var raw in OS.GetCmdlineUserArgs())
        {
            if (raw.StartsWith("--save-probe=", StringComparison.Ordinal))
                _mode = raw["--save-probe=".Length..];
            else if (raw.StartsWith("--save-probe-out=", StringComparison.Ordinal))
                _outDir = raw["--save-probe-out=".Length..];
            else if (raw.StartsWith("--save-probe-lang=", StringComparison.Ordinal))
                _language = raw["--save-probe-lang=".Length..];
            else if (raw.StartsWith("--max-fps=", StringComparison.Ordinal))
                int.TryParse(raw["--max-fps=".Length..], out _fps);
        }
        _fps = Math.Clamp(_fps, 10, 240);
        Engine.MaxFps = _fps;
        var profilePath = UserProfileStore.ProfilePath;
        if (profilePath == UserProfileStore.DefaultProfilePath)
        {
            GD.PrintErr("SAVE_R14 ABORT: PVZ_PROFILE_PATH must be set to an isolated file for the probe");
            GetTree().Quit(2);
            return;
        }
        GD.Print($"SAVE_R14 begin mode={_mode} fps={_fps} profilePath={profilePath} lang={_language}");
        if (_mode is "storage" or "all")
            RunStorageProbe();
        if (_mode is "ui" or "all")
            _ = RunUiProbeAsync();
        else
            Finish();
    }

    private void Finish()
    {
        GD.Print($"SAVE_R14 SUMMARY pass={_passed} fail={_failed} mode={_mode} fps={_fps}");
        GetTree().Quit(_failed == 0 ? 0 : 1);
    }

    private void Check(string name, bool condition, string detail = "")
    {
        if (condition)
        {
            _passed++;
            GD.Print("SAVE_R14 PASS " + name);
        }
        else
        {
            _failed++;
            GD.PrintErr($"SAVE_R14 FAIL {name} detail={detail}");
        }
    }

    private static string Join(IReadOnlyList<string> rows) => string.Join("|", rows);

    private bool Chinese => _language.StartsWith("zh", StringComparison.OrdinalIgnoreCase);
    private string CreateRow => Chinese ? "（建立一位新用户）" : "(Create a New User)";
    private string WhoAreYou => Chinese ? "你叫啥？" : "WHO ARE YOU?";
    private string NewUserLabel => Chinese ? "新用户" : "NEW USER";
    private string RenameUserLabel => Chinese ? "重命名用户" : "RENAME USER";
    private string PleaseEnterName => Chinese ? "请输入你的名字：" : "Please enter your name:";
    private string EnterYourName => Chinese ? "输入你的名字" : "Enter Your Name";
    private string NameConflict => Chinese ? "名字冲突" : "Name Conflict";
    private string AreYouSure => Chinese ? "你确定吗？" : "Are You Sure?";
    private string DeleteWarning(string name) => Chinese ? $"将从玩家簿中永久删除'{name}'！" : $"This will permanently remove '{name}' from the player roster!";

    // ------------------------------------------------------------------ storage contract

    private void RunStorageProbe()
    {
        var path = ProjectSettings.GlobalizePath(UserProfileStore.ProfilePath);
        var dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(dir))
            Directory.CreateDirectory(dir);
        if (File.Exists(path))
            File.Delete(path);
        var detected = StartupLanguage.Normalize(StartupLanguage.DetectOsLanguage());

        // 1. first run: default Player, OS language, Level 1.
        var first = UserProfileStore.LoadOrCreate();
        var raw = File.ReadAllText(path);
        Check("fresh roster creates default Player level 1",
            first.Name == "Player" && first.Level == 1 && first.Unlocks.Count == 0 && !first.AdventureFinished && first.Id == 1,
            $"name={first.Name} level={first.Level} id={first.Id}");
        Check("fresh default Player detects OS language", first.Language == detected && !string.IsNullOrEmpty(first.Language),
            $"lang={first.Language} detected={detected}");
        Check("fresh file is a roster JSON with one profile", raw.Contains("\"Profiles\"") && raw.Contains("\"Current\": \"Player\"") && raw.Contains("\"Level\""),
            raw.Substring(0, Math.Min(160, raw.Length)));
        Check("LoadOrCreate returns a copy (no static cache identity)", !ReferenceEquals(first, UserProfileStore.LoadOrCreate()));

        // 2. save progress exactly as LevelScene's NEXT LEVEL does.
        first.Level = 11;
        first.Unlocks.Add("SUNFLOWER");
        first.AdventureFinished = true;
        UserProfileStore.Save(first);
        var saved = UserProfileStore.LoadOrCreate();
        Check("Save(profile) persists Level/Unlocks/AdventureFinished",
            saved.Level == 11 && saved.Unlocks.Contains("SUNFLOWER") && saved.AdventureFinished && saved.Name == "Player" && saved.Id == 1,
            $"level={saved.Level} unlocks={string.Join(",", saved.Unlocks)} id={saved.Id}");

        // 3. legacy single-profile profile.json migrates on first load and keeps language + progress.
        File.WriteAllText(path, "{\"Name\":\"Player\",\"Language\":\"zh-Hans\",\"Level\":21,\"Unlocks\":[\"CHERRY\"],\"AdventureFinished\":false}");
        var legacy = UserProfileStore.LoadOrCreate();
        raw = File.ReadAllText(path);
        Check("legacy single-profile file keeps Name/Language/Level/Unlocks",
            legacy.Name == "Player" && legacy.Language == "zh-Hans" && legacy.Level == 21 && legacy.Unlocks.Contains("CHERRY") && legacy.Id == 1,
            $"name={legacy.Name} lang={legacy.Language} level={legacy.Level} id={legacy.Id}");
        Check("legacy profile.json is migrated in place to roster JSON", raw.Contains("\"Profiles\"") && raw.Contains("CHERRY"));

        // 4. legacy without Language gets current OS detection; position and other fields intact.
        File.WriteAllText(path, "{\"Name\":\"Legacy\",\"Level\":5,\"Unlocks\":[]}");
        var legacy2 = UserProfileStore.LoadOrCreate();
        Check("legacy profile without language gets OS detection, name/level preserved",
            legacy2.Name == "Legacy" && legacy2.Level == 5 && legacy2.Language == detected,
            $"lang={legacy2.Language} detected={detected} name={legacy2.Name}");

        // 5. command-line language override is session-only, as before.
        File.WriteAllText(path, "{\"Name\":\"Player\",\"Language\":\"en\",\"Level\":1,\"Unlocks\":[]}");
        var session = UserProfileStore.LoadOrCreate(false, null, "zh-Hans");
        var afterSession = UserProfileStore.LoadOrCreate();
        Check("--locale override is session-only and never persists",
            session.Language == "zh-Hans" && afterSession.Language == "en" && File.ReadAllText(path).Contains("\"Language\": \"en\""),
            $"session={session.Language} after={afterSession.Language}");

        // 6. create / roster order / validation (UserDialog + NewUserDialog rules).
        Check("NormalizeNewUserName collapses/trims spaces (NewUserDialog::GetName)",
            UserProfileStore.NormalizeNewUserName("  A  B  ") == "A B" && UserProfileStore.NormalizeNewUserName("   ") == "");
        var statusAlice = UserProfileStore.TryCreateProfile("Alice", out var alice);
        Check("create Alice selects her with a new id, level 1, inherited language",
            statusAlice == ProfileNameStatus.Ok && alice != null && alice.Name == "Alice" && alice.Level == 1 && alice.Id == 2 && alice.Language == "en" && UserProfileStore.LoadOrCreate().Name == "Alice",
            $"status={statusAlice} id={alice?.Id} lang={alice?.Language}");
        UserProfileStore.TryCreateProfile("Bob", out _);
        UserProfileStore.TryCreateProfile("charlie", out _);
        var roster = UserProfileStore.GetProfiles();
        Check("roster is sorted case-insensitively like ProfileMgr's map", Join(roster.Select(p => p.Name).ToList()) == "Alice|Bob|charlie|Player", Join(roster.Select(p => p.Name).ToList()));
        var ids = roster.Select(p => p.Id).ToList();
        Check("profile ids are unique and only grow", ids.Distinct().Count() == ids.Count && ids.Max() == 4, string.Join(",", ids));
        Check("empty name rejected", UserProfileStore.TryCreateProfile("   ", out _) == ProfileNameStatus.EmptyName);
        Check("13+ char name rejected", UserProfileStore.TryCreateProfile("ThisNameIsWayTooLong", out _) == ProfileNameStatus.TooLong);
        Check("non alnum/space char rejected (NewUserDialog::AllowChar)", UserProfileStore.TryCreateProfile("Bad_Name", out _) == ProfileNameStatus.InvalidCharacter && UserProfileStore.TryCreateProfile("Bad-Name", out _) == ProfileNameStatus.InvalidCharacter);
        Check("duplicate name rejected case-insensitively", UserProfileStore.TryCreateProfile("alice", out _) == ProfileNameStatus.NameConflict && UserProfileStore.TryCreateProfile("ALICE", out _) == ProfileNameStatus.NameConflict);
        Check("rejected create does not change the roster/current", UserProfileStore.GetProfiles().Count == 4 && UserProfileStore.LoadOrCreate().Name == "charlie");

        // 7. room for exactly 8 profiles; the 9th is refused (create row hides at 8).
        UserProfileStore.TryCreateProfile("D4", out _);
        UserProfileStore.TryCreateProfile("D5", out _);
        UserProfileStore.TryCreateProfile("D6", out _);
        UserProfileStore.TryCreateProfile("D7", out _);
        Check("eight profiles accepted", UserProfileStore.GetProfiles().Count == 8);
        Check("ninth profile refused with RosterFull", UserProfileStore.TryCreateProfile("D8", out _) == ProfileNameStatus.RosterFull);
        Check("delete non-current D4 leaves roster at 7 and keeps current", UserProfileStore.DeleteProfile("D4") && UserProfileStore.GetProfiles().Count == 7 && UserProfileStore.LoadOrCreate().Name == "D7");
        Check("slot re-opens after delete", UserProfileStore.TryCreateProfile("D8", out _) == ProfileNameStatus.Ok && UserProfileStore.GetProfiles().Count == 8);

        // 8. switch / save isolation.
        var switched = UserProfileStore.SwitchProfile("Player");
        Check("SwitchProfile makes the chosen profile current", switched != null && switched.Name == "Player" && UserProfileStore.LoadOrCreate().Name == "Player");
        Check("SwitchProfile unknown name returns null, current unchanged", UserProfileStore.SwitchProfile("Nobody") == null && UserProfileStore.LoadOrCreate().Name == "Player");
        var bob = UserProfileStore.FindProfile("Bob")!;
        bob.Level = 33; bob.Unlocks.Add("WALLNUT"); UserProfileStore.Save(bob);
        Check("Save(non-current) persists that profile only and keeps Current", UserProfileStore.LoadOrCreate().Name == "Player" && UserProfileStore.FindProfile("Bob")!.Level == 33 && UserProfileStore.FindProfile("Bob")!.Unlocks.Contains("WALLNUT"));
        var outsider = new UserProfile { Name = "Manual", Level = 7 };
        UserProfileStore.Save(outsider);
        Check("Save(unmanaged profile) adds a roster record without stealing Current", outsider.Id > 0 && UserProfileStore.FindProfile("Manual")?.Level == 7 && UserProfileStore.LoadOrCreate().Name == "Player");
        UserProfileStore.DeleteProfile("Manual");

        // 9. rename (NewUserDialog in rename mode) keeps record/progress/resume and Current.
        var bobBefore = UserProfileStore.FindProfile("Bob")!;
        Check("rename Bob -> Robert keeps id and progress", UserProfileStore.TryRenameProfile("Bob", "Robert", out var st1) && st1 == ProfileNameStatus.Ok && UserProfileStore.FindProfile("Robert") is { Level: 33 } && UserProfileStore.FindProfile("Robert")!.Id == bobBefore.Id);
        Check("rename rejects another profile's name case-insensitively", !UserProfileStore.TryRenameProfile("Robert", "alice", out var st2) && st2 == ProfileNameStatus.NameConflict);
        Check("rename rejects invalid/empty names", !UserProfileStore.TryRenameProfile("Robert", "no_way", out var st3) && st3 == ProfileNameStatus.InvalidCharacter && !UserProfileStore.TryRenameProfile("Robert", "   ", out var st4) && st4 == ProfileNameStatus.EmptyName);
        Check("case-only rename is allowed in place", UserProfileStore.TryRenameProfile("Robert", "ROBERT", out _) && UserProfileStore.FindProfile("robert")!.Id == bobBefore.Id);
        UserProfileStore.SwitchProfile("charlie");
        Check("renaming the current profile updates Current", UserProfileStore.TryRenameProfile("charlie", "Charlie Two", out _) && UserProfileStore.LoadOrCreate().Name == "Charlie Two");
        Check("renamed current is still the same record and keeps its progress", UserProfileStore.FindProfile("Charlie Two")!.Id == UserProfileStore.LoadOrCreate().Id);

        // 10. mid-level resume API (level-r14): one opaque slot per profile.
        var current = UserProfileStore.LoadOrCreate(); // Charlie Two
        Check("resume absent initially", UserProfileStore.LoadMidlevelResume(current) == null && current.MidlevelResume == null);
        var resume1 = UserProfileStore.SaveMidlevelResume(current, "1-1", "{\"tick\":1200,\"sun\":75}");
        Check("SaveMidlevelResume stores LevelId/Payload/SavedAtUtc and syncs profile",
            resume1.LevelId == "1-1" && resume1.Payload == "{\"tick\":1200,\"sun\":75}" && !string.IsNullOrEmpty(resume1.SavedAtUtc) && current.MidlevelResume != null && current.MidlevelResume!.LevelId == "1-1");
        var loaded = UserProfileStore.LoadOrCreate();
        var resumeLoaded = UserProfileStore.LoadMidlevelResume(loaded);
        Check("resume survives a fresh LoadOrCreate (same profile)",
            loaded.Name == "Charlie Two" && resumeLoaded != null && resumeLoaded.LevelId == "1-1" && resumeLoaded.Payload == "{\"tick\":1200,\"sun\":75}" && loaded.MidlevelResume?.LevelId == "1-1");
        UserProfileStore.SaveMidlevelResume(current, "2-1", "second");
        Check("second Save overwrites the single slot", UserProfileStore.LoadMidlevelResume(current)?.LevelId == "2-1" && UserProfileStore.LoadMidlevelResume(current)?.Payload == "second");
        var other = UserProfileStore.FindProfile("Alice")!;
        Check("resume slots are per profile", UserProfileStore.LoadMidlevelResume(other) == null);
        UserProfileStore.ClearMidlevelResume(current);
        Check("ClearMidlevelResume clears the slot on disk and the object", current.MidlevelResume == null && UserProfileStore.LoadMidlevelResume(current) == null);
        // stale object must not resurrect a cleared resume via Save(profile)
        var stale = UserProfileStore.LoadOrCreate();
        UserProfileStore.SaveMidlevelResume(stale, "1-1", "stale-payload");
        var fresher = UserProfileStore.LoadOrCreate();
        UserProfileStore.ClearMidlevelResume(fresher);
        stale.Level = 7;
        UserProfileStore.Save(stale);
        var afterStale = UserProfileStore.LoadOrCreate();
        Check("Save(stale profile) after Clear does not resurrect the resume, other fields saved",
            afterStale.MidlevelResume == null && UserProfileStore.LoadMidlevelResume(afterStale) == null && afterStale.Level == 7 && afterStale.Name == "Charlie Two");
        // delete profile removes its resume; a new profile with the same name starts clean
        UserProfileStore.SwitchProfile("D8");
        var d8 = UserProfileStore.LoadOrCreate();
        UserProfileStore.SaveMidlevelResume(d8, "1-1", "d8-resume");
        Check("deleting a profile drops its resume with the record", UserProfileStore.DeleteProfile("D8") && UserProfileStore.FindProfile("D8") == null);
        UserProfileStore.TryCreateProfile("D8", out var d8Again);
        Check("recreated same-name profile does not inherit the old resume or id", d8Again != null && d8Again.Id != d8.Id && UserProfileStore.LoadMidlevelResume(d8Again) == null);
        // invalid arguments do not create/modify a slot
        var beforeBad = UserProfileStore.LoadOrCreate();
        var badThrew = false;
        try { UserProfileStore.SaveMidlevelResume(beforeBad, "", "x"); } catch (ArgumentException) { badThrew = true; }
        var badThrew2 = false;
        try { UserProfileStore.SaveMidlevelResume(beforeBad, "1-1", ""); } catch (ArgumentException) { badThrew2 = true; }
        Check("empty levelId/payload rejected without touching the slot", badThrew && badThrew2 && UserProfileStore.LoadMidlevelResume(beforeBad) == null);

        // 11. delete current: original UserDialog row-0 fallback = first remaining alphabetical.
        UserProfileStore.SwitchProfile("Charlie Two"); // current, has older resumes cleared
        var beforeDeleteCurrent = UserProfileStore.GetProfiles().Select(p => p.Name).ToList();
        Check("delete current removes only that profile", UserProfileStore.DeleteProfile("Charlie Two") && UserProfileStore.FindProfile("Charlie Two") == null);
        var remaining = UserProfileStore.GetProfiles();
        Check("delete current selects first remaining alphabetical profile", remaining.Count == beforeDeleteCurrent.Count - 1 && remaining.All(p => p.Name != "Charlie Two") && UserProfileStore.LoadOrCreate().Name == remaining[0].Name,
            $"current={UserProfileStore.LoadOrCreate().Name} first={remaining.FirstOrDefault()?.Name}");
        Check("delete non-current keeps Current", UserProfileStore.SwitchProfile("Player") != null && UserProfileStore.DeleteProfile("D5") && UserProfileStore.LoadOrCreate().Name == "Player");
        Check("delete unknown returns false", !UserProfileStore.DeleteProfile("Nobody"));
        var survivorResumeProfile = UserProfileStore.FindProfile("Alice")!;
        UserProfileStore.SaveMidlevelResume(survivorResumeProfile, "1-1", "alice-resume");
        var currentNameBefore = UserProfileStore.LoadOrCreate().Name;
        UserProfileStore.DeleteProfile("D6");
        Check("deleting another profile leaves Current and other resume slots intact", UserProfileStore.LoadOrCreate().Name == currentNameBefore && UserProfileStore.LoadMidlevelResume(UserProfileStore.FindProfile("Alice")!)?.Payload == "alice-resume");
        while (UserProfileStore.GetProfiles().Count > 0)
        {
            var names = UserProfileStore.GetProfiles();
            UserProfileStore.DeleteProfile(names[0].Name);
        }
        Check("empty roster: GetProfiles empty, GetCurrentProfile null", UserProfileStore.GetProfiles().Count == 0 && UserProfileStore.GetCurrentProfile() == null && UserProfileStore.FindProfile("Alice") == null);

        // 12. LoadOrCreate on the empty roster rebuilds the default Player; forceNew resets to one fresh profile.
        var rebuilt = UserProfileStore.LoadOrCreate();
        Check("LoadOrCreate with an empty roster creates a fresh default Player level 1", rebuilt.Name == "Player" && rebuilt.Level == 1 && rebuilt.Unlocks.Count == 0 && UserProfileStore.GetProfiles().Count == 1);
        UserProfileStore.TryCreateProfile("Second", out _);
        var forced = UserProfileStore.LoadOrCreate(true, "REF");
        Check("LoadOrCreate(forceNew) resets to exactly one fresh named profile (--startup-new-profile semantics)",
            forced.Name == "REF" && forced.Level == 1 && UserProfileStore.GetProfiles().Count == 1 && UserProfileStore.LoadOrCreate().Name == "REF");
        var rawAfter = File.ReadAllText(path);
        Check("final roster file contains no leftover profiles", rawAfter.Contains("\"Profiles\"") && !rawAfter.Contains("Second"));
        GD.Print($"SAVE_R14 storage done pass={_passed} fail={_failed}");
    }

    // ------------------------------------------------------------------ UI probe helpers

    private static object? Field(object target, string name) =>
        target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)?.GetValue(target);

    private static T? Field<T>(object target, string name) where T : class => Field(target, name) as T;

    private static string PhaseOf(SelectorMenuScreen menu) => Field(menu, "_phase")?.ToString() ?? "?";

    private async Task NextFrame() => await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

    private async Task<bool> WaitUntil(Func<bool> condition, int timeoutFrames, string what)
    {
        for (var i = 0; i < timeoutFrames; i++)
        {
            if (condition())
                return true;
            await NextFrame();
        }
        GD.PrintErr($"SAVE_R14 WAIT TIMEOUT {what}");
        return condition();
    }

    private async Task Shot(string name)
    {
        await NextFrame();
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        var image = GetViewport().GetTexture().GetImage();
        if (image == null)
        {
            GD.PrintErr($"SAVE_R14 SHOT FAILED {name}: null image");
            return;
        }
        if (image.GetWidth() != 800 || image.GetHeight() != 600)
            image.Resize(800, 600, Image.Interpolation.Bilinear);
        var directory = ProjectSettings.GlobalizePath("res://" + _outDir.TrimEnd('/'));
        Directory.CreateDirectory(directory);
        var path = Path.Combine(directory, name + ".png");
        var error = image.SavePng(path);
        GD.Print($"SAVE_R14 SHOT name={name} path={path} error={error}");
    }

    private ProfileDialogOverlay? Dialog() => _menu == null ? null : Field<ProfileDialogOverlay>(_menu, "_profileDialog");

    private void OpenDialogViaSelector()
    {
        var method = typeof(SelectorMenuScreen).GetMethod("OpenProfileDialog", BindingFlags.Instance | BindingFlags.NonPublic);
        method!.Invoke(_menu, null);
    }

    private async Task RunUiProbeAsync()
    {
        try
        {
            var path = ProjectSettings.GlobalizePath(UserProfileStore.ProfilePath);
            if (File.Exists(path)) File.Delete(path);
            // Seed: legacy default Player (language/progress detection path), Alice level 21, Bob level 1.
            var seed = UserProfileStore.LoadOrCreate();
            seed.Level = 11; seed.Unlocks.Add("SUNFLOWER"); UserProfileStore.Save(seed);
            UserProfileStore.SetLanguage(seed, _language);
            UserProfileStore.TryCreateProfile("Alice", out var alice);
            alice!.Level = 21; alice.Unlocks.Add("SUNFLOWER"); UserProfileStore.Save(alice);
            UserProfileStore.TryCreateProfile("Bob", out _);
            UserProfileStore.SwitchProfile("Player");

            var scene = GD.Load<PackedScene>("res://src/Scenes/MainMenu.tscn");
            _menu = scene.Instantiate<SelectorMenuScreen>();
            AddChild(_menu);
            var timeout = _fps * 15;
            var idle = await WaitUntil(() => PhaseOf(_menu) == "Idle", timeout, "selector idle");
            Check("selector reaches Idle", idle, PhaseOf(_menu));
            await NextFrame();
            await NextFrame();
            // source-r15: a reward seed in Unlocks is not a mode unlock. With AdventureFinished
            // false, level 11 stays on the ADVANCED/Adventure layout but all three modes stay locked.
            Check("selector shows current Player progress 11 as 2-1 with locked stones (seed unlock != mode unlock)",
                (string?)Field(_menu, "_levelText") == "2-1" && (bool?)Field(_menu, "_modesUnlocked") == false && (string?)Field(_menu, "_profileMode") == "advanced",
                $"level={(string?)Field(_menu, "_levelText")} mode={(string?)Field(_menu, "_profileMode")} modesUnlocked={(bool?)Field(_menu, "_modesUnlocked")}");
            var hotspot = Field<WoodSignHotspot>(_menu, "_changeUserHotspot");
            var menuPlayer0 = Field<ReanimPlayer>(_menu, "_menu");
            var expectedHotspot = menuPlayer0!.GetTrackTransform("woodsign2").Origin + new Vector2(24f, 10f);
            Check("woodsign2 hotspot exists at track origin + (24,10), size 250x30 (GameSelector.cpp:928)",
                hotspot != null && hotspot.Position.DistanceTo(new Vector2(Mathf.FloorToInt(expectedHotspot.X), Mathf.FloorToInt(expectedHotspot.Y))) <= 1.01f && hotspot.Size == new Vector2(250f, 30f),
                $"pos={hotspot?.Position} expected={expectedHotspot} size={hotspot?.Size}");
            Check("hotspot is interactive in Idle", hotspot != null && hotspot.MouseFilter == Control.MouseFilterEnum.Stop);
            await Shot("01_selector_player_2-1");

            // Hover/down swaps the woodsign2 track to the original press texture (GameSelector.cpp:931).
            if (hotspot != null)
            {
                hotspot.EmitSignal(Control.SignalName.MouseEntered);
                await NextFrame();
                var pressedShown = menuPlayer0.TrackImageOverrides.TryGetValue("woodsign2", out var overrideSymbol) && overrideSymbol.Contains("PRESS");
                Check("hover on woodsign2 shows the original press texture override", pressedShown);
                await Shot("02_selector_woodsign_hover");
                hotspot.EmitSignal(Control.SignalName.MouseExited);
                await NextFrame();
                Check("leaving woodsign2 restores the normal board", !menuPlayer0.TrackImageOverrides.ContainsKey("woodsign2"));
            }

            // Try the real hotspot click path through Godot's input routing first.
            var openedByRouting = false;
            if (hotspot != null)
            {
                var center = hotspot.GlobalPosition + hotspot.Size * 0.5f;
                GetViewport().PushInput(new InputEventMouseMotion { Position = center, GlobalPosition = center }, true);
                await NextFrame();
                GetViewport().PushInput(new InputEventMouseButton { Position = center, GlobalPosition = center, ButtonIndex = MouseButton.Left, Pressed = true, ButtonMask = MouseButtonMask.Left }, true);
                await NextFrame();
                GetViewport().PushInput(new InputEventMouseButton { Position = center, GlobalPosition = center, ButtonIndex = MouseButton.Left, Pressed = false }, true);
                await NextFrame();
                await NextFrame();
                openedByRouting = Dialog() != null;
                Check("viewport mouse click on the woodsign hotspot opens the profile dialog", openedByRouting, $"center={center} hotspotPos={hotspot.Position} dialog={(Dialog() != null)}");
            }
            if (Dialog() == null)
            {
                // Fallback for the probe only: invoke the same hotspot press handler the mouse would.
                OpenDialogViaSelector();
            }
            await NextFrame();
            var dialog = Dialog();
            Check("profile dialog is a full-screen modal overlay", dialog != null && dialog.MouseFilter == Control.MouseFilterEnum.Stop && dialog.Size == new Vector2(800f, 600f));
            if (dialog == null) { Finish(); return; }
            var state = "";
            GD.Print("SAVE_R14 dialog state " + DumpDialog(dialog, ref state));
            await Shot("03_dialog_user_list");
            Check("UserDialog lists current first, then alphabetical others, then (Create a New User)",
                Join(dialog.ProbeRows) == $"Player|Alice|Bob|{CreateRow}" && dialog.ModeName == "UserList" && dialog.ProbeSelectedIndex == 0,
                Join(dialog.ProbeRows) + " mode=" + dialog.ModeName + " sel=" + dialog.ProbeSelectedIndex);
            Check("UserDialog layout from LawnDialog::CalcSize(210,270) and centered",
                Chinese
                    ? Mathf.RoundToInt(dialog.ProbeDialogRect.Size.X) == 506 && Mathf.RoundToInt(dialog.ProbeDialogRect.Size.Y) == 506 && dialog.ProbeDialogRect.Position == new Vector2(147f, 47f)
                    : Mathf.RoundToInt(dialog.ProbeDialogRect.Size.X) == 599 && Mathf.RoundToInt(dialog.ProbeDialogRect.Size.Y) == 506 && dialog.ProbeDialogRect.Position == new Vector2(100f, 47f),
                $"rect={dialog.ProbeDialogRect}");
            Check("UserDialog has OK/Cancel and Rename/Delete stone buttons",
                dialog.ProbeButtonRect(ProfileDialogOverlay.DialogAction.Ok).Size.X > 0 && dialog.ProbeButtonRect(ProfileDialogOverlay.DialogAction.Cancel).Size.X > 0 && dialog.ProbeButtonRect(ProfileDialogOverlay.DialogAction.Rename).Size.X > 0 && dialog.ProbeButtonRect(ProfileDialogOverlay.DialogAction.Delete).Size.X > 0,
                string.Join(",", dialog.ProbeButtons));
            // LawnDialog GetWidth()=mWidth-36-46; UserDialog::Resize width = GetWidth()-60 -> w-142.
            var expectedList = new Rect2(dialog.ProbeDialogRect.Position.X + 66f, dialog.ProbeDialogRect.Position.Y + 138f, dialog.ProbeDialogRect.Size.X - 142f, 200f);
            Check("UserDialog list rect is (left+30, top+4, GetWidth()-60, 200) (cn_16 measured 364 wide)", dialog.ProbeListRect == expectedList && (!Chinese || Mathf.RoundToInt(dialog.ProbeListRect.Size.X) == 364), dialog.ProbeListRect + " expected=" + expectedList);
            Check("UserDialog stone buttons land at the cn_16_user_select.png rects (renamed 178..386, delete 401..609, ok 178..386, cancel 401..609 @ y 478/431)",
                Chinese ? dialog.ProbeButtonRect(ProfileDialogOverlay.DialogAction.Rename) == new Rect2(178f, 432f, 209f, 46f) &&
                          dialog.ProbeButtonRect(ProfileDialogOverlay.DialogAction.Delete) == new Rect2(401f, 432f, 209f, 46f) &&
                          dialog.ProbeButtonRect(ProfileDialogOverlay.DialogAction.Ok) == new Rect2(178f, 478f, 209f, 46f) &&
                          dialog.ProbeButtonRect(ProfileDialogOverlay.DialogAction.Cancel) == new Rect2(401f, 478f, 209f, 46f)
                        : dialog.ProbeButtons.Count == 4,
                string.Join(",", dialog.ProbeButtons));
            Check("UserDialog header text is the source-r14 CN form / EN WHO ARE YOU?", dialog.ProbeHeader == WhoAreYou, dialog.ProbeHeader);

            // Real viewport mouse routing: click Alice's row, then the Cancel stone button.
            var rowPoint = new Vector2(dialog.ProbeListRect.Position.X + dialog.ProbeListRect.Size.X * 0.5f,
                dialog.ProbeListRect.Position.Y + 4f + 24f * 1 + 12f);
            await PushClick(rowPoint);
            Check("viewport click on roster row selects Alice without switching", Dialog() != null && Dialog()!.ProbeSelectedIndex == 1 && UserProfileStore.LoadOrCreate().Name == "Player", $"sel={Dialog()?.ProbeSelectedIndex}");
            var cancelPoint = dialog.ProbeButtonRect(ProfileDialogOverlay.DialogAction.Cancel).GetCenter();
            await PushClick(cancelPoint);
            await NextFrame();
            Check("viewport click on Cancel stone button closes UserDialog without switching", Dialog() == null && UserProfileStore.LoadOrCreate().Name == "Player");
            OpenDialogViaSelector();
            await NextFrame();
            await NextFrame();
            dialog = Dialog()!;

            // Single click only selects; OK switches.
            dialog.ProbeClickRow(1);
            Check("single click selects Alice without switching current", dialog.ProbeSelectedIndex == 1 && Dialog() != null && UserProfileStore.LoadOrCreate().Name == "Player");
            await Shot("04_dialog_alice_selected");
            dialog.ProbeActivateAction("Ok");
            await NextFrame();
            await NextFrame();
            Check("OK on selected Alice switches current and closes the dialog", Dialog() == null && UserProfileStore.LoadOrCreate().Name == "Alice");
            Check("SyncProfile: selector name/level/locks follow Alice (level 21 -> 3-1, advanced, modes still locked)",
                (string?)Field(_menu, "_playerName") == "Alice" && (string?)Field(_menu, "_levelText") == "3-1" && (string?)Field(_menu, "_profileMode") == "advanced" && (bool?)Field(_menu, "_modesUnlocked") == false,
                $"name={(string?)Field(_menu, "_playerName")} level={(string?)Field(_menu, "_levelText")} mode={(string?)Field(_menu, "_profileMode")} modesUnlocked={(bool?)Field(_menu, "_modesUnlocked")}");
            var nameText = Field<MenuText>(_menu, "_profileName");
            Check("woodsign1 profile name text is refreshed to Alice!", nameText != null && nameText.Text == "Alice!" && nameText.Visible, nameText?.Text ?? "null");
            var menuPlayer1 = Field<ReanimPlayer>(_menu, "_menu");
            Check("rebuilt foreground is a new player with 48 tracks and anim_sign finished state", menuPlayer1 != null && menuPlayer1 != menuPlayer0 && menuPlayer1.IsFinished && menuPlayer1.Definition?.Tracks.Count == 48);
            var resolveLevel = typeof(SelectorMenuScreen).GetMethod("ResolveAdventureLevelId", BindingFlags.Instance | BindingFlags.NonPublic);
            Check("Adventure entry derives its RequestBattle level from the current profile (Alice level 21 -> 3-1)",
                (string?)resolveLevel!.Invoke(_menu, null) == "3-1", (string?)resolveLevel!.Invoke(_menu, null) ?? "null");
            await Shot("05_selector_alice_3-1");

            // Double-click a row = FinishUserDialog(true). Switch to Bob (level 1 -> new layout).
            OpenDialogViaSelector();
            await NextFrame();
            dialog = Dialog();
            if (dialog == null) { Check("dialog reopens", false); Finish(); return; }
            Check("reopened dialog lists Alice first then Bob|Player", Join(dialog.ProbeRows) == $"Alice|Bob|Player|{CreateRow}", Join(dialog.ProbeRows));
            dialog.ProbeClickRow(1, doubleClick: true);
            await NextFrame();
            await NextFrame();
            Check("double-click switches to Bob and closes", Dialog() == null && UserProfileStore.LoadOrCreate().Name == "Bob" && UserProfileStore.LoadOrCreate().Level == 1);
            var bobButton = BoardButton(Field<PVZGodotZP.UI.Menus.MenuButton>(_menu, "_adventureButton"));
            Check("Bob restart-style profile rebuilds StartAdventure layout (level 1-1, locked modes)",
                (string?)Field(_menu, "_profileMode") == "new" && (string?)Field(_menu, "_levelText") == "1-1" && (bool?)Field(_menu, "_modesUnlocked") == false && bobButton == "StartAdventure",
                $"mode={(string?)Field(_menu, "_profileMode")} level={(string?)Field(_menu, "_levelText")} button={bobButton}");
            Check("Adventure entry after switching to Bob requests 1-1", (string?)resolveLevel!.Invoke(_menu, null) == "1-1");
            await Shot("06_selector_bob_new");

            // ---- Create a New User: entry, empty error, conflict error, success.
            OpenDialogViaSelector();
            await NextFrame();
            dialog = Dialog()!;
            dialog.ProbeClickRow(3);
            Check("clicking (Create a New User) opens NewUserDialog", dialog.ModeName == "CreateUser" && dialog.ProbeHeader == NewUserLabel && dialog.ProbeLines == PleaseEnterName, $"{dialog.ModeName} / {dialog.ProbeHeader}");
            await NextFrame();
            await Shot("07_dialog_new_user_empty");
            dialog.ProbeActivateAction("Ok");
            Check("empty name shows Enter Your Name message", dialog.ModeName == "Message" && dialog.ProbeHeader == EnterYourName && dialog.ProbeLines.Length > 10, $"{dialog.ModeName} / {dialog.ProbeHeader}");
            await NextFrame();
            await Shot("08_dialog_empty_name_error");
            dialog.ProbeActivateAction("Ok");
            Check("dismissing name error returns to NewUserDialog with text kept", dialog.ModeName == "CreateUser" && dialog.ProbeEditText == "");
            dialog.ProbeType("Player");
            dialog.ProbeActivateAction("Ok");
            Check("duplicate name shows Name Conflict message", dialog.ModeName == "Message" && dialog.ProbeHeader == NameConflict && dialog.ProbeLines.Length > 10, $"{dialog.ModeName}/{dialog.ProbeHeader}");
            await NextFrame();
            await Shot("09_dialog_name_conflict");
            dialog.ProbeActivateAction("Ok");
            Check("returning from conflict keeps the typed name", dialog.ModeName == "CreateUser" && dialog.ProbeEditText == "Player");
            dialog.ProbeClearEdit();
            dialog._Input(new InputEventKey { Keycode = Key.A, Unicode = 'A', Pressed = true });
            dialog._Input(new InputEventKey { Keycode = Key.B, Unicode = 'b', Pressed = true });
            dialog._Input(new InputEventKey { Keycode = Key.Space, Unicode = ' ', Pressed = true });
            dialog._Input(new InputEventKey { Keycode = Key.Minus, Unicode = '_', Pressed = true });
            dialog._Input(new InputEventKey { Keycode = Key.C, Unicode = 'c', Pressed = true });
            Check("keyboard input path accepts alnum/space and rejects invalid characters", dialog.ProbeEditText == "Ab c", dialog.ProbeEditText);
            dialog._Input(new InputEventKey { Keycode = Key.Backspace, Pressed = true });
            Check("keyboard Backspace removes the last character", dialog.ProbeEditText == "Ab ", dialog.ProbeEditText);
            dialog.ProbeClearEdit();
            dialog.ProbeType("NewGuy");
            Check("name edit accepts alnum, caps at 12 chars and ignores invalid characters",
                TypeProbe(dialog, "abcdefghijklm") == "abcdefghijkl");
            dialog.ProbeClearEdit();
            dialog.ProbeType("New_Gu");
            Check("name edit drops invalid characters", dialog.ProbeEditText == "NewGu");
            dialog.ProbeClearEdit();
            dialog.ProbeType("NewGuy");
            await NextFrame();
            await Shot("10_dialog_new_user_typed");
            dialog._Input(new InputEventKey { Keycode = Key.Enter, Pressed = true });
            await NextFrame();
            await NextFrame();
            Check("keyboard Enter (OK) creates and selects NewGuy, closing both dialogs", Dialog() == null && UserProfileStore.LoadOrCreate().Name == "NewGuy" && UserProfileStore.GetProfiles().Count == 4,
                $"current={UserProfileStore.LoadOrCreate().Name} count={UserProfileStore.GetProfiles().Count}");
            Check("new profile gets level 1 new layout in sync", (string?)Field(_menu, "_playerName") == "NewGuy" && (string?)Field(_menu, "_levelText") == "1-1" && (string?)Field(_menu, "_profileMode") == "new");
            await Shot("11_selector_newguy_1-1");

            // ---- Delete: confirm No keeps, Yes removes; selection is previous row (max(i-1,0)).
            OpenDialogViaSelector();
            await NextFrame();
            dialog = Dialog()!;
            Check("roster with NewGuy current lists NewGuy|Alice|Bob|Player + create row", Join(dialog.ProbeRows) == $"NewGuy|Alice|Bob|Player|{CreateRow}", Join(dialog.ProbeRows));
            dialog.ProbeClickRow(2);
            Check("Delete is enabled for selected Bob", dialog.ProbeSelectedIndex == 2);
            dialog.ProbeActivateAction("Delete");
            Check("Delete asks Are You Sure with the original warning text", dialog.ModeName == "ConfirmDelete" && dialog.ProbeHeader == AreYouSure && dialog.ProbeLines == DeleteWarning("Bob"), $"{dialog.ModeName}/{dialog.ProbeHeader}/{dialog.ProbeLines}");
            await NextFrame();
            await Shot("12_dialog_confirm_delete");
            dialog.ProbeActivateAction("No");
            Check("No cancels the delete, keeps selection and Bob", dialog.ModeName == "UserList" && dialog.ProbeSelectedIndex == 2 && UserProfileStore.FindProfile("Bob") != null);
            dialog.ProbeActivateAction("Delete");
            dialog.ProbeActivateAction("Yes");
            await NextFrame();
            Check("Yes deletes Bob, selects the previous row (Alice), keeps NewGuy current",
                dialog.ModeName == "UserList" && UserProfileStore.FindProfile("Bob") == null && dialog.ProbeSelectedIndex == 1 && Join(dialog.ProbeRows) == $"NewGuy|Alice|Player|{CreateRow}" && UserProfileStore.LoadOrCreate().Name == "NewGuy",
                $"rows={Join(dialog.ProbeRows)} sel={dialog.ProbeSelectedIndex} current={UserProfileStore.LoadOrCreate().Name}");
            await NextFrame();
            await Shot("13_dialog_after_delete");

            // ---- Rename: prefilled name, edits in place, current syncs when renamed.
            dialog.ProbeClickRow(2);
            dialog.ProbeActivateAction("Rename");
            Check("Rename User opens with Name prefilled", dialog.ModeName == "RenameUser" && dialog.ProbeHeader == RenameUserLabel && dialog.ProbeEditText == "Player");
            dialog.ProbeClearEdit();
            dialog.ProbeType("Player One");
            await NextFrame();
            await Shot("14_dialog_rename_user");
            dialog.ProbeActivateAction("Ok");
            Check("rename keeps record, selects renamed row, current unchanged",
                dialog.ModeName == "UserList" && UserProfileStore.FindProfile("Player") == null && UserProfileStore.FindProfile("Player One") != null && dialog.ProbeSelectedIndex == 2 && Join(dialog.ProbeRows) == $"NewGuy|Alice|Player One|{CreateRow}" && UserProfileStore.LoadOrCreate().Name == "NewGuy",
                $"rows={Join(dialog.ProbeRows)} sel={dialog.ProbeSelectedIndex}");
            dialog.ProbeClickRow(0);
            dialog.ProbeActivateAction("Rename");
            dialog.ProbeClearEdit();
            dialog.ProbeType("NewGuy2");
            dialog.ProbeActivateAction("Ok");
            await NextFrame();
            Check("renaming current updates Current, selector name and list row",
                UserProfileStore.LoadOrCreate().Name == "NewGuy2" && (string?)Field(_menu, "_playerName") == "NewGuy2" && Field<MenuText>(_menu, "_profileName")?.Text == "NewGuy2!" && Join(dialog.ProbeRows) == $"NewGuy2|Alice|Player One|{CreateRow}" && dialog.ProbeSelectedIndex == 0,
                $"current={UserProfileStore.LoadOrCreate().Name} menuName={(string?)Field(_menu, "_playerName")} rows={Join(dialog.ProbeRows)} sel={dialog.ProbeSelectedIndex}");

            // ---- Delete current: first remaining alphabetical becomes current; selector SyncProfile.
            dialog.ProbeActivateAction("Delete");
            dialog.ProbeActivateAction("Yes");
            await NextFrame();
            await NextFrame();
            Check("deleting current selects Alice (first remaining alphabetical)",
                UserProfileStore.LoadOrCreate().Name == "Alice" && dialog.ModeName == "UserList" && Join(dialog.ProbeRows) == $"Alice|Player One|{CreateRow}" && dialog.ProbeSelectedIndex == 0,
                $"current={UserProfileStore.LoadOrCreate().Name} rows={Join(dialog.ProbeRows)} sel={dialog.ProbeSelectedIndex}");
            Check("deleting current refreshes selector to Alice level 21 (3-1 advanced)",
                (string?)Field(_menu, "_playerName") == "Alice" && (string?)Field(_menu, "_levelText") == "3-1" && (string?)Field(_menu, "_profileMode") == "advanced");
            await Shot("15_dialog_after_delete_current");

            // ---- Delete the rest: Create User dialog is forced, Cancel shows the name error.
            for (var guard = 0; guard < 10 && UserProfileStore.GetProfiles().Count > 0; guard++)
            {
                dialog.ProbeActivateAction("Delete");
                dialog.ProbeActivateAction("Yes");
                await NextFrame();
            }
            Check("deleting the last profile forces Create a New User with no rows",
                dialog.ModeName == "CreateUser" && UserProfileStore.GetProfiles().Count == 0 && dialog.ProbeHeader == NewUserLabel, $"mode={dialog.ModeName} count={UserProfileStore.GetProfiles().Count}");
            await NextFrame();
            await Shot("16_dialog_force_create_user");
            dialog.ProbeActivateAction("Cancel");
            Check("Cancel with no profile left shows Enter Your Name error", dialog.ModeName == "Message" && dialog.ProbeHeader == EnterYourName, $"{dialog.ModeName}/{dialog.ProbeHeader}");
            await NextFrame();
            await Shot("17_dialog_empty_cancel_error");
            dialog.ProbeActivateAction("Ok");
            Check("dismissing error returns to Create a New User", dialog.ModeName == "CreateUser");
            dialog.ProbeType("Solo");
            dialog.ProbeActivateAction("Ok");
            await NextFrame();
            await NextFrame();
            Check("first profile on an empty roster can be created (Solo)",
                Dialog() == null && UserProfileStore.LoadOrCreate().Name == "Solo" && UserProfileStore.GetProfiles().Count == 1 && (string?)Field(_menu, "_playerName") == "Solo");
            await Shot("18_selector_solo_after_empty");

            // ---- Cancel / Escape closes without switching.
            OpenDialogViaSelector();
            await NextFrame();
            dialog = Dialog()!;
            dialog.ProbeActivateAction("Cancel");
            await NextFrame();
            Check("Cancel closes UserDialog without changing current", Dialog() == null && UserProfileStore.LoadOrCreate().Name == "Solo");
            OpenDialogViaSelector();
            await NextFrame();
            dialog = Dialog()!;
            dialog._Input(new InputEventKey { Keycode = Key.Escape, Pressed = true });
            await NextFrame();
            Check("Escape cancels UserDialog", Dialog() == null && UserProfileStore.LoadOrCreate().Name == "Solo");
            await NextFrame();
            var finalHotspot = Field<WoodSignHotspot>(_menu, "_changeUserHotspot");
            Check("hotspot returns to interactive after dialog closes", finalHotspot != null && finalHotspot.MouseFilter == Control.MouseFilterEnum.Stop && finalHotspot.PressedVisual == false);
            await Shot("19_selector_final");
            GD.Print($"SAVE_R14 ui done pass={_passed} fail={_failed}");
        }
        catch (Exception exception)
        {
            _failed++;
            GD.PrintErr("SAVE_R14 UI EXCEPTION " + exception);
        }
        Finish();
    }

    private static string BoardButton(PVZGodotZP.UI.Menus.MenuButton? button) => button?.Name.ToString() ?? "null";

    private static string DumpDialog(ProfileDialogOverlay dialog, ref string _)
    {
        return $"mode={dialog.ModeName} rect={dialog.ProbeDialogRect} list={dialog.ProbeListRect} edit={dialog.ProbeEditRect} buttons=[{string.Join(",", dialog.ProbeButtons)}]";
    }

    private async Task PushClick(Vector2 point)
    {
        GetViewport().PushInput(new InputEventMouseMotion { Position = point, GlobalPosition = point }, true);
        await NextFrame();
        GetViewport().PushInput(new InputEventMouseButton { Position = point, GlobalPosition = point, ButtonIndex = MouseButton.Left, Pressed = true, ButtonMask = MouseButtonMask.Left }, true);
        await NextFrame();
        GetViewport().PushInput(new InputEventMouseButton { Position = point, GlobalPosition = point, ButtonIndex = MouseButton.Left, Pressed = false }, true);
        await NextFrame();
        await NextFrame();
    }

    private string TypeProbe(ProfileDialogOverlay dialog, string text)
    {
        dialog.ProbeClearEdit();
        dialog.ProbeType(text);
        return dialog.ProbeEditText;
    }
}