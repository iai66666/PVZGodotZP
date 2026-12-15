using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Godot;
using PVZGodotZP.Data;
using PVZGodotZP.Level;
using PVZGodotZP.UI.Menus;
using PVZGodotZP.UI.Startup;

namespace PVZGodotZP.Dev;

/// <summary>
/// r23 restart acceptance harness. Roots itself under /root so it survives the real
/// LevelScene reloads. It enters through StartupTransition.RequestBattle (the menu/Award
/// route), then drives the real viewport event path for the three restart entry points:
///   pause -> RESTART LEVEL -> RESTART;
///   Lost GameOverDialog -> TRY AGAIN;
///   pause -> MAIN MENU -> LEAVE GAME YES (real mid-level save) -> RequestBattle ->
///     Continue Game? -> Restart Level -> RESTART.
/// Every reload must resolve the same stable catalog id from the one-shot pending slot,
/// show a fresh Intro (or the paused resume prompt), and leave progress/unlocks unchanged.
/// Run in a real (non-headless) window at --fixed-fps 30 and 60 for real-time evidence.
/// </summary>
public partial class LevelRestartR23Harness : Node
{
    private const int SceneWaitFrames = 1500;
    private const int TransitionWaitFrames = 1200;
    private static readonly BindingFlags InstanceMembers = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    private static readonly BindingFlags StaticMembers = BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;

    public string LevelId { get; set; } = "1-2";
    public string OutputDirectory { get; set; } = "work/r23-restart/manual";
    public int Fps { get; set; } = 60;

    private string _outDir = string.Empty;
    private int _checks;
    private int _failures;
    private int _levelInstances;
    private int _baselineLevel;
    private bool _baselineAdventureFinished;
    private List<string> _baselineUnlocks = new();

    public override void _Ready()
    {
        Name = "LevelRestartR23Harness";
        ProcessMode = ProcessModeEnum.Always;
        _outDir = AbsolutePath(OutputDirectory);
        Directory.CreateDirectory(_outDir);
        GD.Print($"R23 RESTART harness ready level={LevelId} fps={Fps} engineMaxFps={Engine.MaxFps} out={_outDir}");
        _ = RunAsync();
    }

    private static string AbsolutePath(string path)
    {
        if (Path.IsPathRooted(path))
            return Path.GetFullPath(path);
        return Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), path));
    }

    private void Check(bool condition, string message)
    {
        _checks++;
        if (condition)
        {
            GD.Print($"R23 RESTART CHECK ok {message}");
            return;
        }
        _failures++;
        GD.PrintErr($"R23 RESTART CHECK FAIL {message}");
    }

    private static async Task NextFrames(SceneTree tree, int count = 1)
    {
        for (var i = 0; i < count; i++)
            await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
    }

    private Task Frames(int count = 1) => NextFrames(GetTree(), count);

    private static object? RawField(object target, string name)
    {
        var field = target.GetType().GetField(name, InstanceMembers)
            ?? throw new MissingFieldException(target.GetType().FullName, name);
        return field.GetValue(target);
    }

    private static T FieldValue<T>(object target, string name) where T : class =>
        RawField(target, name) as T ?? throw new InvalidOperationException($"{target.GetType().Name}.{name} is missing or not {typeof(T).Name}");

    private static bool Flag(object target, string name) =>
        RawField(target, name) is bool value && value;

    private static Vector2 RectCenter(string fieldName)
    {
        var field = typeof(LevelScene).GetField(fieldName, StaticMembers)
            ?? throw new MissingFieldException(typeof(LevelScene).FullName, fieldName);
        return ((Rect2)(field.GetValue(null) ?? throw new InvalidOperationException($"{fieldName} is null"))).GetCenter();
    }

    private static LevelRuntime Runtime(LevelScene scene) => FieldValue<LevelRuntime>(scene, "_runtime");

    private void PushKey(Key key)
    {
        var viewport = GetViewport();
        viewport.PushInput(new InputEventKey { Keycode = key, PhysicalKeycode = key, Pressed = true }, true);
        viewport.PushInput(new InputEventKey { Keycode = key, PhysicalKeycode = key, Pressed = false }, true);
    }

    /// <summary>Real viewport mouse press/release, in the 800x600 LevelScene local coordinate space.</summary>
    private async Task PushClick(Vector2 point)
    {
        var viewport = GetViewport();
        viewport.PushInput(new InputEventMouseMotion { Position = point, GlobalPosition = point }, true);
        await Frames();
        viewport.PushInput(new InputEventMouseButton
        {
            Position = point, GlobalPosition = point, ButtonIndex = MouseButton.Left,
            Pressed = true, ButtonMask = MouseButtonMask.Left,
        }, true);
        await Frames();
        viewport.PushInput(new InputEventMouseButton
        {
            Position = point, GlobalPosition = point, ButtonIndex = MouseButton.Left,
            Pressed = false, ButtonMask = 0,
        }, true);
        await Frames(2);
    }

    private async Task<bool> WaitFramesUntil(Func<bool> condition, int maxFrames, string what)
    {
        for (var i = 0; i < maxFrames; i++)
        {
            if (condition())
                return true;
            await Frames();
        }
        return condition();
    }

    private async Task<LevelScene> WaitForLevelScene(LevelScene? exclude, int maxFrames, string stage)
    {
        for (var i = 0; i < maxFrames; i++)
        {
            if (GetTree().CurrentScene is LevelScene current && IsInstanceValid(current) && !ReferenceEquals(current, exclude))
            {
                var runtime = current.GetType().GetField("_runtime", InstanceMembers)?.GetValue(current) as LevelRuntime;
                if (runtime != null)
                {
                    _levelInstances++;
                    return current;
                }
            }
            await Frames();
        }
        throw new TimeoutException($"timed out waiting for fresh LevelScene stage={stage} current={GetTree().CurrentScene?.Name}");
    }

    private async Task WaitForTransitionIdle(string stage)
    {
        var transition = StartupTransition.Instance ?? throw new InvalidOperationException("StartupTransition autoload is absent");
        var idle = await WaitFramesUntil(() => !transition.IsTransitioning, TransitionWaitFrames, stage);
        if (!idle)
            throw new TimeoutException($"StartupTransition never became idle stage={stage}");
        await Frames(2);
        GD.Print($"R23 RESTART transition idle stage={stage} pending={transition.PendingLevelId ?? "<none>"}");
    }

    private async Task Shot(string name)
    {
        await Frames(3);
        var image = GetViewport().GetTexture().GetImage();
        if (image == null || image.IsEmpty())
        {
            Check(false, $"screenshot {name}: viewport image is empty");
            return;
        }
        if (image.GetWidth() != 800 || image.GetHeight() != 600)
            image.Resize(800, 600, Image.Interpolation.Bilinear);
        var path = Path.Combine(_outDir, $"{name}.png");
        var error = image.SavePng(path);
        Check(error == Error.Ok, $"screenshot {name} 800x600 ({error})");
        GD.Print($"R23 RESTART SHOT {path}");
    }

    private async Task VerifyFresh(LevelScene scene, string stage, LevelScene? previous, bool expectResumePrompt)
    {
        await Frames();
        var runtime = Runtime(scene);
        var fieldLevelId = RawField(scene, "_levelId") as string ?? string.Empty;
        var transition = StartupTransition.Instance;
        var resumePrompt = Flag(scene, "_resumePrompt");
        GD.Print($"R23 RESTART ENTRY stage={stage} instance={scene.GetInstanceId()} dataLevel={runtime.Definition.Id} " +
                 $"fieldLevelId={fieldLevelId} phase={runtime.Phase} timeline={runtime.TimelineTick} battle={runtime.BattleTick} " +
                 $"pending={transition?.PendingLevelId ?? "<none>"} resumePrompt={resumePrompt} treePaused={GetTree().Paused}");
        Check(runtime.Definition.Id == LevelId, $"{stage}: resolved Definition.Id is {LevelId} (actual {runtime.Definition.Id})");
        Check(fieldLevelId == LevelId, $"{stage}: _levelId holds the canonical catalog id {LevelId} (actual {fieldLevelId})");
        Check(transition?.PendingLevelId == null, $"{stage}: one-shot pending id was consumed and cleared");
        Check(previous == null || !ReferenceEquals(scene, previous), $"{stage}: reload created a new LevelScene instance");
        Check(!Flag(scene, "_paused"), $"{stage}: fresh scene is not stuck in the pause layer");
        Check(resumePrompt == expectResumePrompt, $"{stage}: resumePrompt={expectResumePrompt} (actual {resumePrompt})");
        if (expectResumePrompt)
        {
            Check(GetTree().Paused, $"{stage}: saved mid-level resume opens with the tree paused");
            Check(runtime.Phase == LevelPhase.Battle, $"{stage}: resume restored Battle (actual {runtime.Phase})");
            Check(runtime.BattleTick > 0, $"{stage}: resume restored a non-zero BattleTick ({runtime.BattleTick})");
            Check(!Flag(scene, "_confirmResumeRestart"), $"{stage}: resume opens Continue Game? without an armed restart confirmation");
        }
        else
        {
            Check(!GetTree().Paused, $"{stage}: reload is not paused");
            Check(runtime.Phase == LevelPhase.Intro, $"{stage}: reload restarted the opening Intro (actual {runtime.Phase})");
            Check(runtime.BattleTick == 0, $"{stage}: reload discarded the previous battle (BattleTick={runtime.BattleTick})");
            Check(runtime.TimelineTick < runtime.IntroEndTick, $"{stage}: timeline restarted from the Intro opening (timeline={runtime.TimelineTick}/{runtime.IntroEndTick})");
            Check(!Flag(scene, "_confirmRestart") && !Flag(scene, "_confirmLeaveGame") && !Flag(scene, "_confirmResumeRestart"),
                $"{stage}: all modal confirmation flags are clear");
            Check(!Flag(scene, "_resumePrompt"), $"{stage}: no stale resume prompt is shown");
        }
    }

    private void CheckProgressUnchanged(string stage)
    {
        var profile = UserProfileStore.LoadOrCreate();
        var unlocks = profile.Unlocks.OrderBy(unlock => unlock, StringComparer.OrdinalIgnoreCase).ToList();
        var sameUnlocks = unlocks.SequenceEqual(_baselineUnlocks, StringComparer.OrdinalIgnoreCase);
        Check(profile.Level == _baselineLevel && profile.AdventureFinished == _baselineAdventureFinished && sameUnlocks,
            $"{stage}: profile progress/unlocks unchanged (level={profile.Level}, adventureFinished={profile.AdventureFinished}, unlocks=[{string.Join(",", unlocks)}])");
    }

    private async Task EnterBattle(LevelScene scene, string stage)
    {
        var runtime = Runtime(scene);
        if (runtime.Phase != LevelPhase.Battle)
        {
            runtime.SkipToBattle();
            await Frames(4);
        }
        Check(runtime.Phase == LevelPhase.Battle, $"{stage}: runtime reaches Battle (phase={runtime.Phase})");
        var startTick = runtime.BattleTick;
        var advanced = await WaitFramesUntil(() => runtime.BattleTick >= startTick + 20, 300, stage);
        if (!advanced)
            throw new TimeoutException($"Battle did not advance at stage={stage} tick={runtime.BattleTick}");
        GD.Print($"R23 RESTART battle ready stage={stage} level={runtime.Definition.Id} battleTick={runtime.BattleTick} sun={runtime.Sun}");
    }

    private async Task PauseRestartByUi(LevelScene scene)
    {
        PushKey(Key.Escape);
        var opened = await WaitFramesUntil(() => Flag(scene, "_paused") && !Flag(scene, "_confirmRestart"), 60, "pause menu");
        Check(opened, "pause: Escape opens the in-level menu");
        if (!opened)
            throw new InvalidOperationException("pause menu did not open");
        await Shot("01-pause-menu");
        await PushClick(RectCenter("PauseRestartRect"));
        Check(Flag(scene, "_paused") && Flag(scene, "_confirmRestart"), "pause: RESTART LEVEL opens the confirmation dialog");
        await Shot("02-pause-restart-confirm");
        await PushClick(RectCenter("ConfirmRestartYesRect"));
    }

    private async Task GameOverTryAgainByUi(LevelScene scene)
    {
        var runtime = Runtime(scene);
        // Use the public full-cutscene hook (the same WalkIntoHouse path as a zombie entering the house).
        var started = runtime.StartHouseEntryForTest(2, -100f);
        var guard = 0;
        while (started && runtime.Phase == LevelPhase.Battle && guard++ < 2000)
            runtime.Step();
        await Frames(4);
        GD.Print($"R23 RESTART defeat stage=house-entry level={runtime.Definition.Id} started={started} phase={runtime.Phase} " +
                 $"cutsceneTicks={runtime.HouseEntryTicks} screenShown={runtime.HouseEntryScreenShown}");
        Check(started, "defeat: the real 11000ms house-entry defeat cutscene starts");
        Check(runtime.Phase == LevelPhase.Lost && runtime.HouseEntryScreenShown, "defeat: cutscene ends in Lost with GameOverDialog screen");
        var gameOverLayer = RawField(scene, "_gameOverLayer") as CanvasItem;
        Check(gameOverLayer?.Visible == true, "defeat: GameOverDialog layer is visible before clicking TRY AGAIN");
        await Shot("04-gameover-try-again");
        await PushClick(RectCenter("GameOverTryAgainRect"));
    }

    private async Task<LevelScene> LeaveGameAndOpenResumePrompt(LevelScene scene)
    {
        PushKey(Key.Escape);
        var paused = await WaitFramesUntil(() => Flag(scene, "_paused") && !Flag(scene, "_confirmRestart"), 60, "pause/options menu");
        Check(paused, "resume setup: Escape opens the pause/options menu");
        if (!paused)
            throw new InvalidOperationException("pause/options menu did not open for resume setup");
        await Shot("06-pause-options");
        await PushClick(RectCenter("PauseMainMenuRect"));
        Check(Flag(scene, "_confirmLeaveGame"), "resume setup: MAIN MENU opens the Leave Game? confirmation");
        await Shot("07-leave-game-confirm");
        await PushClick(RectCenter("LeaveGameYesRect"));
        var mainMenu = await WaitFramesUntil(() => GetTree().CurrentScene is { } current && current.Name.ToString() == "MainMenu", 300, "main menu after leave");
        Check(mainMenu, "resume setup: LEAVE GAME YES returns to MainMenu");
        if (!mainMenu)
            throw new TimeoutException("MainMenu did not open after Leave Game YES");
        var profile = UserProfileStore.LoadOrCreate();
        var slot = UserProfileStore.LoadMidlevelResume(profile);
        Check(slot != null && slot.LevelId == LevelId, $"resume setup: Leave Game saved a mid-level resume for {LevelId} (actual {slot?.LevelId ?? "<none>"})");
        if (slot == null)
            throw new InvalidOperationException("Leave Game did not create a mid-level resume slot");
        GD.Print($"R23 RESTART resume slot saved level={slot.LevelId} bytes={slot.Payload.Length} savedAt={slot.SavedAtUtc}");

        var transition = StartupTransition.Instance ?? throw new InvalidOperationException("StartupTransition autoload is absent");
        Check(!transition.IsTransitioning, "resume setup: StartupTransition is idle before re-entering through RequestBattle");
        transition.RequestBattle(LevelId);
        var resumed = await WaitForLevelScene(scene, SceneWaitFrames, "resume-entry");
        await VerifyFresh(resumed, "resume-entry", scene, expectResumePrompt: true);
        await WaitForTransitionIdle("resume-entry");
        Check(Flag(resumed, "_resumePrompt") && GetTree().Paused, "resume entry: Continue Game? prompt remains open after fade-in");
        await Shot("08-resume-prompt");
        await PushClick(RectCenter("ResumePromptRestartRect"));
        Check(Flag(resumed, "_resumePrompt") && Flag(resumed, "_confirmResumeRestart"), "resume entry: Restart Level opens the RESTART confirmation");
        await Shot("09-resume-restart-confirm");
        await PushClick(RectCenter("ResumeRestartConfirmYesRect"));
        return resumed;
    }

    private async Task RunAsync()
    {
        try
        {
            await Frames(2);
            if (string.IsNullOrWhiteSpace(System.Environment.GetEnvironmentVariable("PVZ_PROFILE_PATH")))
                throw new InvalidOperationException("PVZ_PROFILE_PATH must point to an isolated acceptance profile");
            var transition = StartupTransition.Instance ?? throw new InvalidOperationException("StartupTransition autoload is absent");
            var profile = UserProfileStore.LoadOrCreate();
            _baselineLevel = profile.Level;
            _baselineAdventureFinished = profile.AdventureFinished;
            _baselineUnlocks = profile.Unlocks.OrderBy(unlock => unlock, StringComparer.OrdinalIgnoreCase).ToList();
            Check(_baselineLevel == 2 && _baselineUnlocks.Contains("SUNFLOWER", StringComparer.OrdinalIgnoreCase) && !_baselineAdventureFinished,
                $"prepared isolated profile level={_baselineLevel} unlocks=[{string.Join(",", _baselineUnlocks)}] path={UserProfileStore.ProfilePath}");
            Check(UserProfileStore.LoadMidlevelResume(profile) == null, "prepared isolated profile starts without a mid-level resume");
            Check(transition.PendingLevelId == null && !transition.IsTransitioning, "initial StartupTransition entry is idle with an empty pending slot");

            transition.RequestBattle(LevelId);
            var scene = await WaitForLevelScene(null, SceneWaitFrames, "initial-request-entry");
            await VerifyFresh(scene, "initial-request-entry", null, expectResumePrompt: false);
            await Shot("00-fresh-initial-entry");
            await WaitForTransitionIdle("initial-request-entry");
            CheckProgressUnchanged("initial-request-entry");

            // 1) Pause menu -> RESTART LEVEL -> RESTART.
            await EnterBattle(scene, "pause-restart");
            GD.Print($"R23 RESTART case=pause-restart level={LevelId} fps={Fps} oldInstance={scene.GetInstanceId()}");
            await PauseRestartByUi(scene);
            var reloaded = await WaitForLevelScene(scene, SceneWaitFrames, "pause-restart");
            await VerifyFresh(reloaded, "pause-restart", scene, expectResumePrompt: false);
            await Shot("03-after-pause-restart");
            await WaitForTransitionIdle("pause-restart");
            CheckProgressUnchanged("pause-restart");
            Check(UserProfileStore.LoadMidlevelResume(UserProfileStore.LoadOrCreate()) == null, "pause-restart: no mid-level resume survives the restart");
            scene = reloaded;

            // 2) Lost -> GameOverDialog -> TRY AGAIN.
            await EnterBattle(scene, "lost-try-again");
            GD.Print($"R23 RESTART case=lost-try-again level={LevelId} fps={Fps} oldInstance={scene.GetInstanceId()}");
            await GameOverTryAgainByUi(scene);
            reloaded = await WaitForLevelScene(scene, SceneWaitFrames, "lost-try-again");
            await VerifyFresh(reloaded, "lost-try-again", scene, expectResumePrompt: false);
            await Shot("05-after-try-again");
            await WaitForTransitionIdle("lost-try-again");
            CheckProgressUnchanged("lost-try-again");
            Check(UserProfileStore.LoadMidlevelResume(UserProfileStore.LoadOrCreate()) == null, "lost-try-again: defeat/restart leaves no resume slot");
            scene = reloaded;

            // 3) Real Leave Game save -> RequestBattle -> Continue Game? -> Restart Level -> RESTART.
            await EnterBattle(scene, "resume-restart");
            GD.Print($"R23 RESTART case=resume-restart level={LevelId} fps={Fps} oldInstance={scene.GetInstanceId()}");
            var resumed = await LeaveGameAndOpenResumePrompt(scene);
            reloaded = await WaitForLevelScene(resumed, SceneWaitFrames, "resume-restart");
            await VerifyFresh(reloaded, "resume-restart", resumed, expectResumePrompt: false);
            await Shot("10-after-resume-restart");
            await WaitForTransitionIdle("resume-restart");
            Check(UserProfileStore.LoadMidlevelResume(UserProfileStore.LoadOrCreate()) == null, "resume-restart: confirmed RESTART clears the mid-level resume slot");
            CheckProgressUnchanged("resume-restart");

            Check(_levelInstances == 5, $"all transitions created exactly 5 real LevelScene instances (initial + pause + try-again + resume-entry + resume-restart; actual {_levelInstances})");
            GD.Print($"R23 RESTART RESULT level={LevelId} fps={Fps} PASS checks={_checks} failures={_failures}");
        }
        catch (Exception exception)
        {
            _failures++;
            GD.PrintErr($"R23 RESTART EXCEPTION level={LevelId} fps={Fps}: {exception}");
        }
        finally
        {
            GD.Print($"R23 RESTART DONE level={LevelId} fps={Fps} checks={_checks} failures={_failures} levelScenes={_levelInstances}");
            GetTree().Quit(_failures == 0 ? 0 : 1);
        }
    }
}
