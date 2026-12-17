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
/// r40 shovel acceptance probe. Boots the real LevelScene and drives the real _GuiInput /
/// _UnhandledKeyInput paths against temporary profiles (never the user's profile):
///   fresh profile     : no SHOVEL unlock → HUD hidden, clicking the shovel rect does nothing;
///   unlocked profile  : every 1-1..1-10 boots with the generic HUD, click picks the shovel and
///                       right-click clears it (level-independent profile gate; data showShovel);
///   1-6 interactions  : hover tooltip, pick up (shovel.ogg), cursor at mouse+(-15,-65),
///                       empty click = FOLEY_DROP + ClearCursor, dig = use_shovel(plant2.ogg)+
///                       mPlantsShoveled++ + instant plant removal + no gulp, right-click /
///                       ESC drop, card↔shovel single-click exclusivity, sun click keeps shovel;
///   reward chain      : PersistLevelCompletion on 1-4 writes SHOVEL to the temp profile and
///                       the very next 1-6/1-1 boot sees ShovelAvailable=true.
///
/// r75 (r67 Dave tutorial migration): first-adventure 1-5 now freezes its Intro at Dave line
/// 2400 until the player advances 2400..2406 through the real _GuiInput path, completes the
/// original interactive shovel tutorial (state 15 pickup -> 16 dig -> 17 keep digging -> 18,
/// digging the three preseeded Peashooter targets), rewinds to 1500, advances the resume lines
/// 2410..2415 and only then starts Battle at 9050. BootAsync drives exactly those real clicks
/// (dialogue / real shovel button / pointed-at preseeded plants) and records the new flow in
/// checks; it never toggles Dave off or calls a skip/completion shortcut. All original shovel
/// checks below still run afterwards on the real Battle HUD.
/// Both real-window and --headless invocations work: headless has no viewport readback, so only
/// screenshot captures and the SHOVEL_TOOLTIP pixel check are explicitly skipped and counted.
/// Run (real window):
///   Godot_v4.8-stable_mono_win64_console.exe --path . --resolution 800x600 --fixed-fps 60 --mute
///       -- --scene=res://src/Dev/ShovelR40Probe.tscn --auto-chooser
///       --r40-out=work/r40-shovel/shots --r40-profiles=work/r40-shovel/profiles
/// Run (headless): same arguments plus --headless before "--".
/// </summary>
public partial class ShovelR40Probe : Node
{
    private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    private const string TargetSeedId = "PEASHOOTER";
    private string _outDir = "work/r40-shovel/shots";
    private string _profileDir = "work/r40-shovel/profiles";
    private int _checks;
    private int _failures;
    private int _skipped;
    private int _captures;
    private int _capturesSkipped;

    private static bool IsHeadlessDisplay =>
        string.Equals(DisplayServer.GetName(), "headless", StringComparison.OrdinalIgnoreCase);

    private static T? Field<T>(object target, string name) where T : class =>
        target.GetType().GetField(name, Flags)?.GetValue(target) as T;

    private static object? RawField(object target, string name) =>
        target.GetType().GetField(name, Flags)?.GetValue(target);

    private static void SetField(object target, string name, object? value)
    {
        var field = target.GetType().GetField(name, Flags) ?? throw new InvalidOperationException($"field {name} missing");
        field.SetValue(target, value);
    }

    private static object? Call(object target, string name, params object?[] args)
    {
        var method = target.GetType().GetMethod(name, Flags)
                     ?? throw new InvalidOperationException($"method {name} missing");
        return method.Invoke(target, args);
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
        GD.Print($"R40 SHOVEL PROBE ready out={_outDir} profiles={_profileDir}");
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
        {
            GD.Print($"R40 SHOVEL CHECK ok {message}");
        }
        else
        {
            _failures++;
            GD.PrintErr($"R40 SHOVEL CHECK FAIL {message}");
        }
    }

    private string WriteProfile(string fileName, string language, int level, params string[] unlocks)
    {
        var path = Path.Combine(AbsolutePath(_profileDir), fileName + ".json");
        var payload = new Dictionary<string, object?>
        {
            ["Name"] = "Player",
            ["Language"] = language,
            ["Level"] = level,
            ["Unlocks"] = unlocks,
            ["AdventureFinished"] = false,
        };
        File.WriteAllText(path, JsonSerializer.Serialize(payload, new JsonSerializerOptions { WriteIndented = true }));
        return path;
    }

    private async Task<(LevelScene Level, LevelRuntime Runtime, LevelAudioBridge Audio)> BootAsync(
        string levelId, string profilePath)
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
        var audio = Field<LevelAudioBridge>(level, "_audio")
                    ?? throw new InvalidOperationException("LevelScene._audio missing");
        var trace = new IntroTrace { ShovelFirst = runtime.DaveVariantId == "shovel-first" };
        var guard = 0;
        // --auto-chooser confirms the chooser in _Process when the generic unlock-count
        // policy needs one (e.g. replaying 1-1 with SUNFLOWER unlocked); fixed-fps skips real time.
        // r75: frames also advance the new Dave intro. While the cutscene clock is frozen on
        // dialogue or the shovel tutorial, the real _GuiInput path is driven once per frame until
        // the runtime itself reaches Battle (1-5 first adventure: 9050).
        while (runtime.Phase != LevelPhase.Battle && guard++ < 30000)
        {
            DriveDaveIntro(level, runtime, audio, trace);
            await NextFrames(1);
        }
        if (runtime.Phase != LevelPhase.Battle)
            throw new InvalidOperationException(
                $"level {levelId} never reached Battle (phase={runtime.Phase} timeline={runtime.TimelineTick} " +
                $"davePhase={runtime.DavePhase} daveMsg={runtime.DaveMessageIndex} tutorial={runtime.DaveTutorialState} " +
                $"frozen={runtime.DaveTimelineFrozen})");
        if (trace.ShovelFirst)
        {
            var expected = new[] { 2400, 2401, 2402, 2403, 2404, 2405, 2406, 2410, 2411, 2412, 2413, 2414, 2415 };
            Check(trace.Messages.SequenceEqual(expected) && trace.SawLeaving,
                $"tutorial {levelId}: real clicks walked every original line 2400..2406 -> 2410..2415 then Dave left " +
                $"(visited=[{string.Join(",", trace.Messages)}] leaving={trace.SawLeaving})");
            Check(runtime.Phase == LevelPhase.Battle && runtime.TimelineTick == 9050 &&
                  runtime.IntroEndTick == 8500 && runtime.BattleStartTick == 9050 &&
                  runtime.DaveShiftTicks == 2500 && runtime.DaveVariantId == "shovel-resume" &&
                  runtime.DaveTutorialState == 18 && runtime.DaveEvent == "tutorialCompleted:shovel_clear" &&
                  !runtime.ReadySetPlantEnabled && runtime.WallnutBowlingActive &&
                  runtime.BattleCards.Any(c => c.CardId == "WALL_NUT"),
                $"tutorial {levelId}: after the real tutorial/resume dialogue Battle starts at 9050 with WALL_NUT bowling " +
                $"(phase={runtime.Phase} timeline={runtime.TimelineTick} battleTick={runtime.BattleTick} " +
                $"variant={runtime.DaveVariantId} state={runtime.DaveTutorialState} event={runtime.DaveEvent} " +
                $"cards=[{string.Join(",", runtime.BattleCards.Select(c => c.CardId))}])");
        }
        Engine.TimeScale = 0.0;
        await NextFrames(2);
        GD.Print($"R40 SHOVEL BOOT level={levelId} phase={runtime.Phase} tick={runtime.BattleTick} " +
                 $"enabled={runtime.ShovelEnabled} unlocked={runtime.ShovelUnlocked} available={runtime.ShovelAvailable} " +
                 $"daveVariant={runtime.DaveVariantId} tutorial={runtime.DaveTutorialState} " +
                 $"timeline={runtime.TimelineTick} " +
                 $"cards=[{string.Join(",", runtime.BattleCards.Select(c => c.SeedId))}]");
        return (level, runtime, audio);
    }

    /// <summary>r75: per-boot evidence that the real 1-5 Dave intro was walked, never skipped.</summary>
    private sealed class IntroTrace
    {
        public bool ShovelFirst;
        public bool InitialChecked;
        public bool State15Checked;
        public bool State16Checked;
        public bool State17Checked;
        public bool State18Checked;
        public bool Resume2410Checked;
        public bool SawLeaving;
        public readonly List<int> Messages = new();
    }

    /// <summary>
    /// r75: drive a live Intro one real player-input step through LevelScene._GuiInput. Only the
    /// original interactive entries are used: a left click on the screen advances the speech
    /// bubble (HandleDaveIntroClick -> AdvanceDaveDialogue), then the visible intro shovel button
    /// and the preseeded plants the advice points at are clicked. No runtime.DevSkipDaveToIdle /
    /// SeekTo / DevCompleteDaveShovelTutorial shortcut or feature toggle is used.
    /// Intended for the first-adventure 1-5 script (shovel-first); a future upsell modal on these
    /// levels would be declined locally with the documented dev helper (never persisted).
    /// </summary>
    private void DriveDaveIntro(LevelScene level, LevelRuntime runtime, LevelAudioBridge audio, IntroTrace trace)
    {
        if (runtime.Phase != LevelPhase.Intro)
            return;
        if (runtime.DaveOfferPending)
        {
            // No 1-1..1-10 boot in this probe has an upsell script; a modal would freeze the
            // intro forever. Use the documented local decline (no profile persistence).
            runtime.DevSkipDaveToIdle();
            return;
        }
        if (runtime.DaveDialogueActive)
        {
            ObserveDialogue(runtime, trace);
            var was = runtime.DaveMessageIndex;
            Click(level, new Vector2(400f, 300f));
            if (was == 2415 && runtime.DavePhase == DavePhase.Leaving && runtime.DaveMessageIndex < 0)
                trace.SawLeaving = true;
            return;
        }
        if (runtime.DaveShovelTutorialActive)
            DriveShovelTutorial(level, runtime, audio, trace);
    }

    private void ObserveDialogue(LevelRuntime runtime, IntroTrace trace)
    {
        var msg = runtime.DaveMessageIndex;
        if (!runtime.DaveDialogueActive || msg < 0)
            return;
        if (trace.Messages.Count == 0 || trace.Messages[^1] != msg)
            trace.Messages.Add(msg);
        if (!trace.ShovelFirst)
            return;
        if (!trace.InitialChecked && msg == 2400)
        {
            trace.InitialChecked = true;
            Check(runtime.DaveScriptActive && runtime.DaveVariantId == "shovel-first" &&
                  runtime.DaveShiftTicks == 2500 && runtime.DaveTutorialState == 0 &&
                  runtime.TimelineTick == 2750 && runtime.DaveTimelineFrozen &&
                  runtime.DaveMusicOverrideActive && runtime.DaveMusicTrack == "crazy_dave" &&
                  runtime.IntroEndTick == 8500 && runtime.BattleStartTick == 9050 &&
                  !runtime.ReadySetPlantEnabled,
                $"tutorial {runtime.Definition.Id}: new first-adventure intro variant=shovel-first shift=2500 " +
                $"IntroEnd=8500 BattleStart=9050 no ReadySetPlant crazy_dave " +
                $"(variant={runtime.DaveVariantId} shift={runtime.DaveShiftTicks} tick={runtime.TimelineTick})");
            var seeded = LivingPlants(runtime);
            Check(msg == 2400 && runtime.DaveMessageRaw.Length > 0 && runtime.TimelineTick == 2750 &&
                  LivingPlants(runtime).Count == 3 &&
                  seeded.All(p => string.Equals(p.ActorId, "P_01", StringComparison.OrdinalIgnoreCase)),
                $"tutorial {runtime.Definition.Id}: line 2400 freezes the clock at 2750 with 3 preseeded P_01 targets " +
                $"(msg={msg} tick={runtime.TimelineTick} frozen={runtime.DaveTimelineFrozen} " +
                $"plants=[{string.Join(",", seeded.Select(p => $"{p.ActorId}@c{p.X:F0},r{p.Row}"))}])");
        }
        if (!trace.Resume2410Checked && msg == 2410)
        {
            trace.Resume2410Checked = true;
            Check(runtime.DaveVariantId == "shovel-resume" && runtime.DaveEvent == "tutorialCompleted:shovel_clear" &&
                  runtime.DaveTutorialState == 18 && runtime.TimelineTick == 2750 &&
                  runtime.PlantsShoveled == 3 && LivingPlants(runtime).Count == 0 &&
                  runtime.DaveShiftTicks == 2500 && runtime.IntroEndTick == 8500,
                $"tutorial {runtime.Definition.Id}: after the 1500 rewind the resume variant starts at 2410/2750 " +
                $"with an empty lawn (variant={runtime.DaveVariantId} state={runtime.DaveTutorialState} " +
                $"tick={runtime.TimelineTick} digs={runtime.PlantsShoveled} plants={LivingPlants(runtime).Count})");
        }
    }

    private static Vector2 PlantClickPoint(LevelRuntime runtime, ActorSnapshot plant) =>
        new(plant.X + 40f, BoardGeometry.GridToPixelY(0, plant.Row, runtime.Plan.Terrain) + 50f);

    private void DriveShovelTutorial(LevelScene level, LevelRuntime runtime, LevelAudioBridge audio, IntroTrace trace)
    {
        var guard = 0;
        while (runtime.Phase == LevelPhase.Intro && runtime.DaveShovelTutorialActive && guard++ < 32)
        {
            if (runtime.DaveShovelPickupState)
            {
                if (!trace.State15Checked)
                {
                    trace.State15Checked = true;
                    var rect = ShovelRect(level);
                    if (trace.ShovelFirst)
                        Check(runtime.DaveTutorialState == 15 && runtime.DaveMessageIndex == -1 && !runtime.ShovelSelected &&
                              runtime.DaveAdviceKey == "ADVICE_CLICK_SHOVEL" && ShovelHudVisible(level) &&
                              rect == new Rect2(609f, 0f, 70f, 72f) && runtime.TimelineTick == 2750 &&
                              LivingPlants(runtime).Count == 3,
                            $"tutorial {runtime.Definition.Id}: 2406 advance -> state15 ADVICE_CLICK_SHOVEL, real intro shovel " +
                            $"visible at (609,0,70,72), clock stays frozen at 2750 " +
                            $"(state={runtime.DaveTutorialState} advice={runtime.DaveAdviceKey} rect={rect} tick={runtime.TimelineTick})");
                }
                var cueBefore = audio.CueLog.Count;
                Click(level, ShovelRect(level).GetCenter());
                if (runtime.DaveTutorialState != 16 || !runtime.ShovelSelected)
                    throw new InvalidOperationException(
                        $"tutorial state15: real click on the shovel rect {ShovelRect(level)} did not pick it up " +
                        $"(state={runtime.DaveTutorialState} selected={runtime.ShovelSelected})");
                if (!trace.State16Checked)
                {
                    trace.State16Checked = true;
                    if (trace.ShovelFirst)
                        Check(runtime.DaveAdviceKey == "ADVICE_CLICK_PLANT" &&
                              CuesSince(audio, cueBefore).SequenceEqual(new[] { "shovel" }),
                            $"tutorial {runtime.Definition.Id}: click real intro shovel button -> state16 + ShovelSelected + " +
                            $"ADVICE_CLICK_PLANT, cue exactly [shovel] (cues=[{string.Join(",", CuesSince(audio, cueBefore))}])");
                }
                continue;
            }
            if (runtime.ShovelSelected && (runtime.DaveShovelDigState || runtime.DaveShovelKeepDigState))
            {
                var plants = LivingPlants(runtime).OrderBy(p => p.Row).ThenBy(p => p.X).ToList();
                if (plants.Count == 0)
                    throw new InvalidOperationException(
                        $"tutorial state {runtime.DaveTutorialState}: shovel selected with no preseeded plant left");
                var target = plants[0];
                var point = PlantClickPoint(runtime, target);
                var beforeCount = plants.Count;
                var beforeShoveled = runtime.PlantsShoveled;
                var beforeState = runtime.DaveTutorialState;
                var cueBefore = audio.CueLog.Count;
                Click(level, point);
                if (runtime.PlantsShoveled != beforeShoveled + 1 || LivingPlants(runtime).Count != beforeCount - 1)
                    throw new InvalidOperationException(
                        $"tutorial state {beforeState}: real click at {point} did not dig preseeded plant " +
                        $"handle={target.Handle} at=({target.X:F1},{target.Row}) shoveled={runtime.PlantsShoveled - beforeShoveled}");
                if (beforeState == 16 && !trace.State17Checked)
                {
                    trace.State17Checked = true;
                    if (trace.ShovelFirst)
                        Check(runtime.DaveTutorialState == 17 && runtime.PlantsShoveled == 1 &&
                              LivingPlants(runtime).Count == 2 && !runtime.ShovelSelected &&
                              runtime.DaveAdviceKey == "ADVICE_KEEP_DIGGING" &&
                              CuesSince(audio, cueBefore).SequenceEqual(new[] { "use_shovel" }) &&
                              !CuesSince(audio, cueBefore).Contains("gulp"),
                            $"tutorial {runtime.Definition.Id}: click first preseeded Peashooter -> state17, 2 plants remain, " +
                            $"ADVICE_KEEP_DIGGING, cue exactly [use_shovel] and no gulp " +
                            $"(state={runtime.DaveTutorialState} plants={LivingPlants(runtime).Count} cues=[{string.Join(",", CuesSince(audio, cueBefore))}])");
                }
                continue;
            }
            if (runtime.DaveShovelKeepDigState && !runtime.ShovelSelected)
            {
                Click(level, ShovelRect(level).GetCenter());
                if (!runtime.ShovelSelected || runtime.DaveTutorialState != 17)
                    throw new InvalidOperationException(
                        $"tutorial state17: real shovel click did not re-pick the shovel " +
                        $"(state={runtime.DaveTutorialState} selected={runtime.ShovelSelected})");
                continue;
            }
            throw new InvalidOperationException(
                $"unexpected tutorial state={runtime.DaveTutorialState} selected={runtime.ShovelSelected} " +
                $"plants={LivingPlants(runtime).Count}");
        }
        if (runtime.DaveShovelTutorialActive)
            throw new InvalidOperationException(
                $"tutorial did not complete within 32 real input steps (state={runtime.DaveTutorialState} " +
                $"selected={runtime.ShovelSelected} plants={LivingPlants(runtime).Count})");
        if (runtime.DaveTutorialState == 18 && !trace.State18Checked)
        {
            trace.State18Checked = true;
            if (trace.ShovelFirst)
                Check(runtime.DaveTutorialState == 18 && runtime.TimelineTick == 1500 && runtime.PlantsShoveled == 3 &&
                      LivingPlants(runtime).Count == 0 && runtime.DaveVariantId == "shovel-resume" &&
                      runtime.DaveEvent == "tutorialCompleted:shovel_clear" && !runtime.DaveTimelineFrozen &&
                      runtime.DaveAdviceKey.Length == 0 && !runtime.ShovelSelected,
                    $"tutorial {runtime.Definition.Id}: last preseeded dig -> state18, clock rewind 1500, empty lawn " +
                    $"(digs={runtime.PlantsShoveled}), variant shovel-resume, event tutorialCompleted:shovel_clear " +
                    $"(state={runtime.DaveTutorialState} tick={runtime.TimelineTick} variant={runtime.DaveVariantId} advice={runtime.DaveAdviceKey})");
        }
    }

    private async Task CloseAsync(LevelScene level)
    {
        Engine.TimeScale = 1.0;
        GetTree().Paused = false;
        level.QueueFree();
        await NextFrames(2);
    }

    private async Task<Image?> CaptureAsync(LevelScene level, string fileName)
    {
        await NextFrames(2);
        if (IsHeadlessDisplay)
        {
            // --headless uses the dummy display/rendering server: GetTexture().GetImage() is null.
            // Screenshot evidence is viewport-only; skip it explicitly (never fail the probe here).
            _capturesSkipped++;
            GD.Print($"R40 SHOVEL SHOT SKIP {fileName} headless=True (no viewport readback)");
            return null;
        }
        var image = GetViewport().GetTexture().GetImage()
                    ?? throw new InvalidOperationException("viewport image null");
        if (image.GetWidth() != 800 || image.GetHeight() != 600)
            image.Resize(800, 600, Image.Interpolation.Bilinear);
        var path = Path.Combine(AbsolutePath(_outDir), fileName);
        var error = image.SavePng(path);
        if (error != Error.Ok)
            throw new InvalidOperationException($"SavePng {error} {path}");
        _captures++;
        GD.Print($"R40 SHOVEL SHOT {fileName} path={path}");
        return image;
    }

    private Rect2 ShovelRect(LevelScene level) =>
        (Rect2)(Call(level, "ShovelButtonRect") ?? default(Rect2));

    private Rect2 CardRect(LevelScene level, int slot) =>
        (Rect2)(Call(level, "CardArtRect", slot) ?? default(Rect2));

    private bool ShovelHudVisible(LevelScene level) => (bool)(Call(level, "IsShovelButtonVisible") ?? false);

    private static void Click(LevelScene level, Vector2 pos, MouseButton button = MouseButton.Left)
    {
        level._GuiInput(new InputEventMouseButton { ButtonIndex = button, Pressed = true, Position = pos });
    }

    private static void SetSun(LevelRuntime runtime, int value) => SetField(runtime, "_battleSun", value);

    private static void SetDemoPointer(LevelScene level, Vector2? pos) => SetField(level, "_demoPointer", pos);

    private static List<ActorSnapshot> LivingPlants(LevelRuntime runtime) =>
        runtime.Bridge is IActorCombatBridge combat
            ? combat.SnapshotActors().Where(s => s.IsPlant && s.IsAlive).ToList()
            : new List<ActorSnapshot>();

    private static List<string> CuesSince(LevelAudioBridge audio, int index) =>
        audio.CueLog.Skip(index).ToList();

    private async Task RunAsync()
    {
        try
        {
            await ScenarioFreshProfileAsync();
            await ScenarioUnlockedAcrossLevelsAsync();
            await ScenarioInteractionAsync();
            await ScenarioMidlevelResumeAsync();
            await ScenarioCompletionPersistsUnlockAsync();
            await ScenarioChineseTooltipAsync();
            GD.Print($"R40 SHOVEL PROBE DONE checks={_checks} pass={_checks - _failures} fail={_failures} " +
                     $"skipped={_skipped} captures={_captures} capturesSkipped={_capturesSkipped} " +
                     $"headless={IsHeadlessDisplay}");
            GetTree().Quit(_failures == 0 && _checks > 0 ? 0 : 1);
        }
        catch (Exception exception)
        {
            GD.PrintErr($"R40 SHOVEL PROBE FAILED: {exception}");
            GetTree().Quit(2);
        }
    }

    // -------------------------------------------------------------------------
    // 1. Fresh profile: no SHOVEL token → hidden HUD, dead shovel rect.
    // -------------------------------------------------------------------------
    private async Task ScenarioFreshProfileAsync()
    {
        GD.Print("R40 SHOVEL PHASE fresh-profile");
        var profile = WriteProfile("fresh-en", "en", 1);
        for (var n = 1; n <= 10; n++)
        {
            var id = $"1-{n}";
            var (level, runtime, audio) = await BootAsync(id, profile);
            // Generic policy evaluation: with an empty profile, only levels whose data opts into
            // shovelAccess="always" (retail StartLevelIntro explicit-show rule) get the shovel.
            var expected = ShovelPolicy.IsAvailable(runtime.ShovelEnabled, runtime.ShovelAccess, Array.Empty<string>());
            Check(!runtime.ShovelUnlocked && runtime.ShovelAvailable == expected,
                $"fresh {id}: ShovelUnlocked=false; ShovelAvailable={runtime.ShovelAvailable} matches policy (access={runtime.ShovelAccess})");
            Check(ShovelHudVisible(level) == expected,
                $"fresh {id}: HUD shovel visible={ShovelHudVisible(level)} expected={expected}");
            var rect = ShovelRect(level);
            Check(rect.Size == new Vector2(70f, 72f) && rect.Position.Y == 0f,
                $"fresh {id}: native shovel rect size {rect}");
            if (expected)
            {
                var cues = audio.CueLog.Count;
                Click(level, rect.GetCenter());
                Check(runtime.ShovelSelected && CuesSince(audio, cues).SequenceEqual(new[] { "shovel" }),
                    $"fresh {id}: tokenless always-access click picks shovel with [shovel] cue (rect {rect})");
                SetDemoPointer(level, new Vector2(380f, 310f));
                await NextFrames(2);
                var sprite = Field<Sprite2D>(level, "_shovelCursorSprite");
                Check(sprite != null && sprite.Visible && sprite.Position == new Vector2(365f, 245f),
                    $"fresh {id}: tokenless shovel cursor visible at mouse+(-15,-65) ({sprite?.Position})");
                await CaptureAsync(level, $"03_fresh_{id}_first_time_shovel.png");
                cues = audio.CueLog.Count;
                Click(level, new Vector2(360f, 330f), MouseButton.Right);
                Check(!runtime.ShovelSelected && CuesSince(audio, cues).SequenceEqual(new[] { "drop" }),
                    $"fresh {id}: right-click cancels shovel with FOLEY_DROP");
            }
            else
            {
                var cues = audio.CueLog.Count;
                Click(level, rect.GetCenter());
                Check(!runtime.ShovelSelected && audio.CueLog.Count == cues,
                    $"fresh {id}: hidden shovel rect is inert (no selection/cue)");
                if (n is 1 or 6)
                {
                    var image = await CaptureAsync(level, $"01_fresh_{id}_no_shovel.png");
                    if (image != null)
                        GD.Print($"R40 SHOVEL PIXEL fresh{id} shovel-bank-corner={image.GetPixel(458, 4)}");
                }
            }
            await CloseAsync(level);
        }
    }

    // -------------------------------------------------------------------------
    // 2. 1-4 reward unlock works on every 1-1..1-10 boot (incl. 1-5/1-10 conveyor).
    // -------------------------------------------------------------------------
    private async Task ScenarioUnlockedAcrossLevelsAsync()
    {
        GD.Print("R40 SHOVEL PHASE unlocked-across-1-1..1-10");
        var profile = WriteProfile("unlocked-en", "en", 5, "SUNFLOWER", "SHOVEL");
        for (var n = 1; n <= 10; n++)
        {
            var id = $"1-{n}";
            var (level, runtime, audio) = await BootAsync(id, profile);
            var rect = ShovelRect(level);
            Check(runtime.ShovelEnabled && runtime.ShovelUnlocked && runtime.ShovelAvailable,
                $"unlocked {id}: ShovelAvailable (level switch + profile SHOVEL)");
            Check(ShovelHudVisible(level), $"unlocked {id}: HUD shovel visible");
            Check(rect.Position.Y == 0f && rect.Size == new Vector2(70f, 72f),
                $"unlocked {id}: shovel rect {rect} (y=0, 70x72)");
            var before = audio.CueLog.Count;
            Click(level, rect.GetCenter());
            Check(runtime.ShovelSelected && CuesSince(audio, before).SequenceEqual(new[] { "shovel" }),
                $"unlocked {id}: click [{rect.GetCenter().X:F0},{rect.GetCenter().Y:F0}] picks shovel (shovel.ogg)");
            SetDemoPointer(level, new Vector2(380f, 310f));
            await NextFrames(2);
            var sprite = Field<Sprite2D>(level, "_shovelCursorSprite");
            Check(sprite != null && sprite.Visible && sprite.Position == new Vector2(365f, 245f),
                $"unlocked {id}: shovel cursor visible at mouse+(-15,-65) ({sprite?.Position})");
            if (n is 1 or 5 or 10)
            {
                await CaptureAsync(level, $"02_unlocked_{id}_shovel_cursor.png");
            }
            before = audio.CueLog.Count;
            Click(level, new Vector2(360f, 330f), MouseButton.Right);
            Check(!runtime.ShovelSelected && CuesSince(audio, before).SequenceEqual(new[] { "drop" }),
                $"unlocked {id}: right-click cancels with FOLEY_DROP");
            if (n is 1 or 5 or 10)
            {
                await NextFrames(2);
                Check(ShovelHudVisible(level), $"unlocked {id}: HUD shovel remains available after cancel");
                await CaptureAsync(level, $"02_unlocked_{id}_shovel_hud.png");
            }
            await CloseAsync(level);
        }
    }

    // -------------------------------------------------------------------------
    // 3. Full interaction on a normal level (1-6) with the unlocked profile.
    // -------------------------------------------------------------------------
    private async Task ScenarioInteractionAsync()
    {
        GD.Print("R40 SHOVEL PHASE interaction-1-6");
        var profile = WriteProfile("unlocked-en", "en", 5, "SUNFLOWER", "SHOVEL");
        var (level, runtime, audio) = await BootAsync("1-6", profile);
        var rect = ShovelRect(level);
        var shovelCenter = rect.GetCenter();
        Check(rect == new Rect2(456f, 0f, 70f, 72f), $"interaction: 1-6 shovel rect {rect}");

        // Real input planting: card 0 (PEASHOOTER) then cell (2,2) center.
        SetSun(runtime, 500);
        var slot = -1;
        for (var i = 0; i < runtime.BattleCards.Count; i++)
            if (string.Equals(runtime.BattleCards[i].SeedId, "PEASHOOTER", StringComparison.OrdinalIgnoreCase))
                slot = i;
        if (slot < 0) throw new InvalidOperationException("PEASHOOTER card missing on 1-6");
        var cardRect = CardRect(level, slot);
        Click(level, cardRect.GetCenter());
        Check(runtime.SelectedCard == slot, $"interaction: click card {slot} lifts PEASHOOTER cursor ({runtime.SelectedCard})");
        var cell = new Vector2(240f, 280f); // grid (2,2): col 2 starts x=200; row 2 y=280..380 (center 330?) see note below
        // BoardY=80, CellHeight=100 → row 2 top=280. Click at (240,330) = center of cell (2,2).
        cell = new Vector2(240f, 330f);
        Click(level, cell);
        await NextFrames(1);
        var plants = LivingPlants(runtime);
        Check(runtime.SelectedCard == -1 && plants.Count == 1,
            $"interaction: click lawn plants from card (plants={plants.Count}, selected={runtime.SelectedCard})");
        if (plants.Count != 1)
            throw new InvalidOperationException("expected exactly one planted actor for shovel interaction");
        var plant = plants[0];
        GD.Print($"R40 SHOVEL PLANT handle={plant.Handle} id={plant.ActorId} x={plant.X:F1} y={plant.Y:F1} row={plant.Row}");
        await CaptureAsync(level, "09_1-6_before_shovel.png");

        // Hover tooltip (normal cursor over the shovel button).
        SetDemoPointer(level, shovelCenter);
        await NextFrames(2);
        var hoverShot = await CaptureAsync(level, "10_1-6_hover_tooltip_en.png");
        if (hoverShot != null)
        {
            var tipPixel = hoverShot.GetPixel((int)shovelCenter.X, (int)(rect.End.Y + 4f));
            GD.Print($"R40 SHOVEL PIXEL tooltip-1-6 center-under={tipPixel} (expect cream box ~255,255,200)");
            Check(tipPixel.R > 0.9f && tipPixel.B < 0.9f, $"interaction: SHOVEL_TOOLTIP box drawn under shovel ({tipPixel})");
        }
        else
        {
            // Only this rendered-pixel assertion needs a viewport; the shovel state/cue/cursor
            // assertions above and below are unchanged and still run under --headless.
            _skipped++;
            GD.Print("R40 SHOVEL CHECK SKIP interaction: SHOVEL_TOOLTIP pixel box (headless has no viewport readback; real-window run covers it)");
        }

        // Click shovel button → CURSOR_TYPE_SHOVEL, FOLEY_SHOVEL (shovel.ogg).
        var before = audio.CueLog.Count;
        Click(level, shovelCenter);
        Check(runtime.ShovelSelected, "interaction: left click shovel button selects shovel");
        Check(CuesSince(audio, before).SequenceEqual(new[] { "shovel" }),
            $"interaction: pick-up cue exactly [shovel] (actual [{string.Join(",", CuesSince(audio, before))}])");

        // Cursor sprite follows mouse.
        SetDemoPointer(level, new Vector2(360f, 300f));
        await NextFrames(2);
        var sprite = Field<Sprite2D>(level, "_shovelCursorSprite");
        Check(sprite != null && sprite.Visible && sprite.Texture != null && sprite.Centered == false,
            "interaction: shovel cursor sprite visible with texture (Centered=false)");
        Check(sprite != null && sprite.Position == new Vector2(345f, 235f),
            $"interaction: cursor top-left = mouse+(-15,-65), got {sprite?.Position}");
        await CaptureAsync(level, "11_1-6_shovel_cursor_en.png");

        // Empty-ground click: FOLEY_DROP + ClearCursor, plant untouched.
        before = audio.CueLog.Count;
        Click(level, new Vector2(600f, 230f)); // grid col 7, row 1 – empty
        Check(!runtime.ShovelSelected && runtime.PlantsShoveled == 0 && LivingPlants(runtime).Count == 1,
            "interaction: empty click cancels shovel and leaves plant alive");
        Check(CuesSince(audio, before).SequenceEqual(new[] { "drop" }),
            $"interaction: empty click cue exactly [drop] (actual [{string.Join(",", CuesSince(audio, before))}])");
        await NextFrames(2);
        Check(sprite != null && !sprite.Visible, "interaction: shovel cursor hides after empty click");

        // Pick again, then click the plant cell → instant dig.
        before = audio.CueLog.Count;
        Click(level, shovelCenter);
        Check(runtime.ShovelSelected, "interaction: second click picks shovel again");
        before = audio.CueLog.Count;
        Click(level, cell);
        Check(!runtime.ShovelSelected && runtime.PlantsShoveled == 1,
            $"interaction: click plant cell digs (plantsShoveled={runtime.PlantsShoveled}, selected={runtime.ShovelSelected})");
        Check(CuesSince(audio, before).SequenceEqual(new[] { "use_shovel" }),
            $"interaction: dig cue exactly [use_shovel] (actual [{string.Join(",", CuesSince(audio, before))}])");
        Check(!CuesSince(audio, before).Contains("gulp"), "interaction: shovel dig never plays Eaten gulp");
        Check(LivingPlants(runtime).Count == 0, "interaction: plant is no longer alive immediately after dig");
        Check(runtime.Bridge is IActorCombatBridge cb &&
              cb.SnapshotActors().All(s => s.Handle != plant.Handle || !s.IsAlive),
            "interaction: snapshot no longer reports the dug plant alive");
        runtime.Step();
        await NextFrames(2);
        Check(LivingPlants(runtime).Count == 0, "interaction: dug plant stays removed after next 100Hz tick");
        await CaptureAsync(level, "12_1-6_after_dig_en.png");

        // Right-click cancel.
        Click(level, shovelCenter);
        Check(runtime.ShovelSelected, "interaction: pick before right-click cancel");
        before = audio.CueLog.Count;
        Click(level, new Vector2(360f, 330f), MouseButton.Right);
        Check(!runtime.ShovelSelected && CuesSince(audio, before).SequenceEqual(new[] { "drop" }),
            $"interaction: right-click clears shovel with FOLEY_DROP [{string.Join(",", CuesSince(audio, before))}]");

        // ESC cancel: silent, does not open pause menu.
        Click(level, shovelCenter);
        Check(runtime.ShovelSelected, "interaction: pick before ESC cancel");
        before = audio.CueLog.Count;
        level._UnhandledKeyInput(new InputEventKey { Keycode = Key.Escape, Pressed = true, Echo = false });
        Check(!runtime.ShovelSelected && !(bool)(RawField(level, "_paused") ?? true),
            "interaction: ESC clears shovel silently and does not pause");
        Check(audio.CueLog.Count == before, "interaction: ESC shovel cancel adds no audio cue");

        // Normalize card cooldown so the same card can be used for cursor-exclusivity checks.
        runtime.BattleCards[slot].CooldownTicks = 0;
        SetSun(runtime, 500);
        SetDemoPointer(level, null);

        // Seed selected → click shovel button: drops the seed with FOLEY_DROP, does NOT pick shovel.
        Click(level, cardRect.GetCenter());
        Check(runtime.SelectedCard == slot, "interaction: card re-selected for exclusivity test");
        before = audio.CueLog.Count;
        Click(level, shovelCenter);
        Check(runtime.SelectedCard == -1 && !runtime.ShovelSelected &&
              CuesSince(audio, before).SequenceEqual(new[] { "drop" }),
            $"interaction: card→shovel click only drops seed [{string.Join(",", CuesSince(audio, before))}]");
        // Next click picks shovel.
        Click(level, shovelCenter);
        Check(runtime.ShovelSelected, "interaction: next click on shovel picks it (no same-click card+shovel)");
        // Shovel held → click seed card: drops shovel with FOLEY_DROP, does NOT select the card.
        before = audio.CueLog.Count;
        Click(level, cardRect.GetCenter());
        Check(!runtime.ShovelSelected && runtime.SelectedCard == -1 &&
              CuesSince(audio, before).SequenceEqual(new[] { "drop" }),
            $"interaction: shovel→card click only drops shovel [{string.Join(",", CuesSince(audio, before))}]");

        // Sun click (Coin) while shovel is held: sun is collected, shovel stays in cursor.
        runtime.SpawnSun(25, 500f, 330f);
        Click(level, shovelCenter);
        Check(runtime.ShovelSelected, "interaction: pick shovel for sun-click check");
        var sunMarkedBefore = runtime.Suns.Count(s => s.Collected);
        before = audio.CueLog.Count;
        Click(level, new Vector2(500f, 330f));
        var sunMarkedAfter = runtime.Suns.Count(s => s.Collected);
        Check(runtime.ShovelSelected && sunMarkedAfter == sunMarkedBefore + 1 &&
              CuesSince(audio, before).Contains("sun_collected"),
            $"interaction: clicking a sun while holding shovel collects it and keeps shovel (selected={runtime.ShovelSelected}, marked={sunMarkedAfter - sunMarkedBefore}, cues=[{string.Join(",", CuesSince(audio, before))}])");
        SetDemoPointer(level, new Vector2(300f, 260f));
        await NextFrames(2);
        await CaptureAsync(level, "13_1-6_sun_click_keeps_shovel.png");
        Click(level, new Vector2(360f, 330f), MouseButton.Right);
        Check(!runtime.ShovelSelected, "interaction: cleanup cancel after sun check");
        await CloseAsync(level);
    }

    // -------------------------------------------------------------------------
    // 4. Mid-level resume replay: new shovel/dig actions round-trip.
    // -------------------------------------------------------------------------
    private async Task ScenarioMidlevelResumeAsync()
    {
        GD.Print("R40 SHOVEL PHASE midlevel-replay");
        var profile = WriteProfile("unlocked-en", "en", 5, "SUNFLOWER", "SHOVEL");
        // Use the natural 1-1 replay starting sun (150 ≥ PEASHOOTER 100): no probe-only sun
        // mutation, so the captured action stream is fully replayable by the real runtime.
        var (level, runtime, audio) = await BootAsync("1-1", profile);
        var slot = -1;
        for (var i = 0; i < runtime.BattleCards.Count; i++)
            if (string.Equals(runtime.BattleCards[i].SeedId, "PEASHOOTER", StringComparison.OrdinalIgnoreCase))
                slot = i;
        if (slot < 0) throw new InvalidOperationException("PEASHOOTER card missing for resume test");
        Click(level, CardRect(level, slot).GetCenter());
        var cell = new Vector2(240f, 330f);
        Click(level, cell);
        Check(LivingPlants(runtime).Count == 1, "resume: plant placed through input before save");
        Click(level, ShovelRect(level).GetCenter());
        Check(runtime.ShovelSelected, "resume: shovel selected before save");
        var cueBefore = audio.CueLog.Count;
        Click(level, cell);
        Check(runtime.PlantsShoveled == 1 && !runtime.ShovelSelected && LivingPlants(runtime).Count == 0,
            "resume: plant dug before save (shovel action recorded)");
        Check(CuesSince(audio, cueBefore).SequenceEqual(new[] { "use_shovel" }), "resume: dig cue before save");
        var savedTick = runtime.Tick;
        var savedOk = (bool)(Call(level, "SaveCurrentLevelResume", "r40-probe") ?? false);
        Check(savedOk, "resume: TryCaptureMidlevelSnapshot accepts shovel/dig resume actions");
        await CloseAsync(level);

        var (restored, restoredRuntime, _) = await BootAsync("1-1", profile);
        Check((bool)(RawField(restored, "_resumePrompt") ?? false),
            "resume: fresh boot restored pending mid-level snapshot and opened CONTINUE GAME? prompt");
        Check(restoredRuntime.Tick == savedTick && restoredRuntime.PlantsShoveled == 1 &&
              !restoredRuntime.ShovelSelected && LivingPlants(restoredRuntime).Count == 0 &&
              restoredRuntime.ShovelAvailable,
            $"resume: replayed shovel/dig state tick={restoredRuntime.Tick}/{savedTick} " +
            $"shoveled={restoredRuntime.PlantsShoveled} plants={LivingPlants(restoredRuntime).Count} " +
            $"selected={restoredRuntime.ShovelSelected}");
        Call(restored, "ClearCurrentLevelResume", "r40-probe-cleanup");
        await CloseAsync(restored);
    }

    // -------------------------------------------------------------------------
    // 4. Real completion persistence: 1-4 → temp profile SHOVEL → next boots.
    // -------------------------------------------------------------------------
    private async Task ScenarioCompletionPersistsUnlockAsync()
    {
        GD.Print("R40 SHOVEL PHASE completion-persistence");
        var profile = WriteProfile("before-14-en", "en", 4, "SUNFLOWER", "CHERRY_BOMB", "WALL_NUT");
        var (level, runtime, _) = await BootAsync("1-4", profile);
        Check(runtime.ShovelEnabled && !runtime.ShovelAvailable && !ShovelHudVisible(level),
            "persistence: 1-4 before clear has no SHOVEL unlock / no shovel HUD");
        var persisted = (bool)(Call(level, "PersistLevelCompletion", "r40-probe") ?? false);
        Check(persisted, "persistence: 1-4 PersistLevelCompletion returned true");
        var stored = UserProfileStore.LoadOrCreate();
        Check(stored.Level == 5 && stored.Unlocks.Contains("SHOVEL", StringComparer.OrdinalIgnoreCase),
            $"persistence: temp profile now level={stored.Level} unlocks=[{string.Join(",", stored.Unlocks)}]");
        await CloseAsync(level);

        var (l16, r16, _) = await BootAsync("1-6", profile);
        Check(r16.ShovelAvailable && ShovelHudVisible(l16),
            "persistence: fresh boot of 1-6 after 1-4 clear shows shovel HUD from saved SHOVEL token");
        Check(r16.ShovelEnabled && r16.ShovelUnlocked, "persistence: 1-6 runtime sees saved SHOVEL unlock");
        await CloseAsync(l16);

        var (l11, r11, _) = await BootAsync("1-1", profile);
        Check(r11.ShovelAvailable && ShovelHudVisible(l11),
            "persistence: replaying 1-1 on the same profile shows shovel HUD too");
        await CloseAsync(l11);
    }

    // -------------------------------------------------------------------------
    // 5. zh-Hans tooltip uses the original 挪走植物 wording.
    // -------------------------------------------------------------------------
    private async Task ScenarioChineseTooltipAsync()
    {
        GD.Print("R40 SHOVEL PHASE zh-tooltip");
        var profile = WriteProfile("unlocked-zh", "zh-Hans", 5, "SUNFLOWER", "SHOVEL");
        var (level, _, _) = await BootAsync("1-6", profile);
        var rect = ShovelRect(level);
        SetDemoPointer(level, rect.GetCenter());
        await NextFrames(2);
        await CaptureAsync(level, "14_1-6_hover_tooltip_zh.png");
        await CloseAsync(level);
    }
}
