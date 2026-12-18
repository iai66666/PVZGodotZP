using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Threading.Tasks;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.Level;
using PVZGodotZP.Presentation.Reanim;
using PVZGodotZP.UI.Menus;

namespace PVZGodotZP.Dev;

/// <summary>
/// r67-dave real-window probe. Boots the shipped src/Scenes/LevelScene.tscn (real embedded
/// level/cards/reanim/audio, real 100 Hz runtime.Step) with isolated profiles, drives the real
/// click API (HandleDaveIntroClick) and checks the complete Dave / shovel / More-Sun / upsell /
/// persistence state machines. --shots=1 captures 800x600 PNG evidence.
/// Run: Godot_console.exe --path project --resolution 800x600 --fixed-fps 60 --mute
///      res://src/Dev/R67DaveProbe.tscn -- --out=<dir> [--shots=1] [--locale=zh-Hans]
/// </summary>
public partial class R67DaveProbe : Node2D
{
    private const BindingFlags F = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;
    private string _out = "work/r67-dave/out";
    private bool _shots;
    private bool _zh;
    private int _checks;
    private int _failures;
    private GameData _data = null!;
    private int _profileSeq;

    private void Check(string name, bool ok, string detail = "")
    {
        _checks++; if (!ok) _failures++;
        var line = "R67DAVE " + (ok ? "PASS " : "FAIL ") + name + (detail.Length > 0 ? " | " + detail : "");
        GD.Print(line); if (!ok) GD.PrintErr(line);
    }
    private void Log(string s) => GD.Print("R67DAVE INFO " + s);

    public override void _Ready()
    {
        foreach (var a in OS.GetCmdlineUserArgs())
        {
            if (a.StartsWith("--out=")) _out = a[6..];
            if (a == "--shots=1") _shots = true;
        }
        _zh = OS.GetCmdlineUserArgs().Any(a => a.Equals("--locale=zh-Hans", StringComparison.OrdinalIgnoreCase) || a.Equals("--locale=zh", StringComparison.OrdinalIgnoreCase));
        if (!Path.IsPathRooted(_out)) _out = Path.Combine(ProjectSettings.GlobalizePath("res://"), _out);
        _out = Path.Combine(_out, _zh ? "zh" : "en");
        Directory.CreateDirectory(_out);
        _data = GameDataLoader.LoadEmbedded();
        _ = RunAsync();
    }

    private static object? GetField(object? o, string n) => o?.GetType().GetField(n, F)?.GetValue(o);
    private static void SetField(object o, string n, object? v) =>
        (o.GetType().GetField(n, F) ?? throw new Exception("missing field " + n)).SetValue(o, v);
    private static object? Call(object o, string n, params object?[] args) =>
        (o.GetType().GetMethod(n, F) ?? throw new Exception("missing method " + n)).Invoke(o, args);
    private async Task Frames(int n = 1) { for (var i = 0; i < n; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); }

    private string Profile(string name, int level, bool adventureFinished = false, int purchases = 0, int coins = 0,
        int declines = 0, bool shovel = true)
    {
        var unlocks = _data.Plants.Select(p => p.Id).ToList();
        if (shovel) unlocks.Add("SHOVEL");
        var payload = new Dictionary<string, object?>
        {
            ["Name"] = "DaveProbe", ["Language"] = _zh ? "zh-Hans" : "en", ["Level"] = level,
            ["Unlocks"] = unlocks.Distinct().ToList(), ["AdventureFinished"] = adventureFinished,
            ["Purchases"] = purchases, ["Coins"] = coins, ["CoinsEarnedTotal"] = coins,
            ["DidntPurchasePacketUpgrade"] = declines, ["UseSeq"] = 1,
        };
        var dir = Path.Combine(_out, "profiles"); Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, name + "-" + (++_profileSeq) + ".json");
        File.WriteAllText(path, JsonSerializer.Serialize(payload));
        return path;
    }

    private sealed class Rig
    {
        public LevelScene Level = null!;
        public LevelRuntime Rt = null!;
        public IActorCombatBridge Combat = null!;
        public string ProfilePath = "";
    }

    private async Task<Rig> Boot(string levelId, string profilePath)
    {
        OS.SetEnvironment("PVZ_PROFILE_PATH", profilePath);
        Engine.TimeScale = 0; GetTree().Paused = false;
        var packed = GD.Load<PackedScene>("res://src/Scenes/LevelScene.tscn") ?? throw new Exception("missing LevelScene.tscn");
        var level = packed.Instantiate<LevelScene>();
        typeof(LevelScene).GetField("_levelId", F)!.SetValue(level, levelId);
        AddChild(level);
        await Frames(3);
        var rt = (LevelRuntime)(GetField(level, "_runtime") ?? throw new Exception("runtime missing for " + levelId));
        return new Rig { Level = level, Rt = rt, Combat = (IActorCombatBridge)rt.Bridge, ProfilePath = profilePath };
    }

    private async Task Dispose(Rig rig)
    {
        rig.Level.QueueFree();
        GetTree().Paused = false;
        await Frames(3);
    }

    private static void StepTo(Rig rig, int tick, int max = 200000)
    {
        var g = 0;
        while (rig.Rt.TimelineTick < tick && g++ < max && rig.Rt.Phase == LevelPhase.Intro) rig.Rt.Step();
    }

    private static void StepN(Rig rig, int n) { for (var i = 0; i < n; i++) rig.Rt.Step(); }

    private static void StepToBattle(Rig rig, int max = 400000)
    {
        var g = 0;
        while (rig.Rt.Phase != LevelPhase.Battle && g++ < max)
        {
            if (rig.Rt.Phase == LevelPhase.Chooser)
            {
                var required = Math.Max(1, rig.Rt.ChooserRequiredCount);
                rig.Rt.ConfirmChooser(rig.Rt.ChooserPoolSeedIds.Take(required).ToArray());
            }
            rig.Rt.Step();
        }
    }

    private bool Click(Rig rig, Vector2 p, MouseButton button = MouseButton.Left) =>
        (bool)(Call(rig.Level, "HandleDaveIntroClick", p, button) ?? false);

    private void CheckMsg(Rig rig, int expected, string name) =>
        Check(name, rig.Rt.DaveMessageIndex == expected && rig.Rt.DaveDialogueActive,
            $"msg={rig.Rt.DaveMessageIndex} expected={expected} tick={rig.Rt.TimelineTick} phase={rig.Rt.DavePhase}");

    private async Task Capture(string file, string note)
    {
        if (!_shots) return;
        await Frames(2);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        var img = GetViewport().GetTexture()?.GetImage();
        if (img == null) { Check("capture " + file, false, "GetImage null"); return; }
        if (img.GetFormat() != Image.Format.Rgba8) img.Convert(Image.Format.Rgba8);
        var path = Path.Combine(_out, file);
        var err = img.SavePng(path);
        Log($"SHOT {file} err={err} {img.GetWidth()}x{img.GetHeight()} note={note}");
    }

    private List<ActorSnapshot> Plants(Rig rig) => rig.Combat.SnapshotActors().Where(s => s.IsPlant && s.IsAlive).ToList();

    private int[] DaveFlowerCells(Rig rig) =>
        Plants(rig).Select(s => (BoardGeometry.PixelToGridX((int)MathF.Floor(s.X + 1f)), s.Row)).OrderBy(p => p.Item1).ThenBy(p => p.Item2)
            .Select(p => p.Item1 * 10 + p.Item2).ToArray();

    private Vector2 PlantClick(ActorSnapshot s) =>
        new(s.X + 40f, BoardGeometry.GridToPixelY(0, s.Row, TerrainKind.Day) + 50f);

    private async Task RunAsync()
    {
        try
        {
            await ScenarioShovelFirst();
            await ScenarioShovelReplay();
            await ScenarioWhack25();
            await ScenarioNightFirstAndReplay();
            await ScenarioUpsell();
            await ScenarioMoreSun();
            Log($"SUMMARY checks={_checks} failures={_failures}");
            GetTree().Quit(_failures == 0 && _checks > 0 ? 0 : 1);
        }
        catch (Exception ex)
        {
            GD.PrintErr("R67DAVE FATAL " + ex);
            GetTree().Quit(2);
        }
    }

    // ---------------------------------------------------------------- 1-5 first adventure
    private async Task ScenarioShovelFirst()
    {
        var rig = await Boot("1-5", Profile("shovel-first", 5, adventureFinished: false));
        var rt = rig.Rt;
        Check("1-5 first: dave enabled/variant", rt.DaveAvailable && rt.DaveVariantId == "shovel-first",
            $"available={rt.DaveAvailable} variant={rt.DaveVariantId}");
        Check("1-5 first: shifted timeline", rt.IntroEndTick == 8500 && rt.BattleStartTick == 9050 && rt.DaveShiftTicks == 2500,
            $"introEnd={rt.IntroEndTick} battle={rt.BattleStartTick} shift={rt.DaveShiftTicks}");
        Check("1-5 first: no ReadySetPlant", !rt.ReadySetPlantEnabled);
        Check("1-5 first: music override dave tune", rt.DaveMusicOverrideActive && rt.DaveMusicTrack == "crazy_dave");
        var assets = (LevelAssets)GetField(rig.Level, "_assets")!;
        var daveDef = assets.Reanim("CrazyDave");
        Check("assets: CrazyDave reanim 13 anims / 56 tracks / 48 images / 0 missing",
            daveDef != null && daveDef.Animations.Count == 13 && daveDef.Tracks.Count == 56 && daveDef.ImageFiles.Count == 48 && daveDef.MissingImageSymbols.Count == 0,
            $"anims={daveDef?.Animations.Count} tracks={daveDef?.Tracks.Count} images={daveDef?.ImageFiles.Count} missing={daveDef?.MissingImageSymbols.Count}");
        Check("assets: all 13 CrazyDave animation names present",
            daveDef != null && new[] { "anim_enter", "anim_leave", "anim_idle", "anim_idle_handing", "anim_smalltalk", "anim_mediumtalk", "anim_blahblah", "anim_crazy", "anim_talk_handing", "anim_blink", "anim_grab", "anim_enter_handing", "anim_enterup" }.All(n => daveDef.FindAnimation(n) != null));
        Check("assets: 12 crazy dave voices + SpeechBubble2 + Wallnut/Hammer reanims",
            new[] { "short1", "short2", "short3", "long1", "long2", "long3", "extralong1", "extralong2", "extralong3", "crazy", "scream", "scream2" }.All(n => assets.Sound("crazydave" + n + ".ogg", false) != null) &&
            assets.Texture("Store_SpeechBubble2.png") != null && assets.Reanim("Wallnut") != null && assets.Reanim("Hammer") != null);
        var audioBridge = (LevelAudioBridge)GetField(rig.Level, "_audio")!;
        Check("1-5 first: preview music request crazy_dave loop 0 from start", audioBridge.LastMusicTrack == "crazy_dave" && Math.Abs(audioBridge.LastMusicLoopOffset) < 1e-9 && Math.Abs(audioBridge.LastMusicStartAt) < 1e-9,
            $"track={audioBridge.LastMusicTrack} loop={audioBridge.LastMusicLoopOffset} start={audioBridge.LastMusicStartAt}");
        var cells = DaveFlowerCells(rig);
        Check("1-5 first: preseed (5,1),(6,3),(7,2)", cells.SequenceEqual(new[] { 51, 63, 72 }),
            $"cells=[{string.Join(",", cells)}] names=[{string.Join(",", Plants(rig).Select(p => p.ActorId))}]");
        StepTo(rig, 1990);
        Check("1-5 first: dave off before 2000", rt.DavePhase == DavePhase.Off && rt.TimelineTick == 1990,
            $"phase={rt.DavePhase} tick={rt.TimelineTick}");
        StepTo(rig, 2000);
        Check("1-5 first: enter at 2000", rt.DavePhase == DavePhase.Entering && rt.DaveAnimation == "anim_enter",
            $"phase={rt.DavePhase} anim={rt.DaveAnimation} tick={rt.TimelineTick}");
        StepTo(rig, 2740);
        Check("1-5 first: idle after enter anim", rt.DavePhase == DavePhase.Idling && rt.DaveAnimation == "anim_idle",
            $"phase={rt.DavePhase} anim={rt.DaveAnimation} tick={rt.TimelineTick}");
        Call(rig.Level, "SetPaused", true, false);
        var pausedOk = (bool)(GetField(rig.Level, "_paused") ?? false) && GetTree().Paused;
        Call(rig.Level, "AdvanceRuntime", 0.5);
        var pausedTick = rt.TimelineTick;
        Call(rig.Level, "SetPaused", false, false);
        Check("1-5 first: Esc-style pause allowed in Dave intro and freezes clock", pausedOk && pausedTick == 2740 && !GetTree().Paused,
            $"pausedOk={pausedOk} pausedTick={pausedTick} treePaused={GetTree().Paused}");
        Call(rig.Level, "AdvanceRuntime", 0.5);
        Check("1-5 first: resume continues from 2740 to 2750 and starts 2400", rt.TimelineTick == 2750 && rt.DaveMessageIndex == 2400,
            $"tick={rt.TimelineTick} msg={rt.DaveMessageIndex}");
        CheckMsg(rig, 2400, "1-5 first: line 2400 at 2750");
        Check("1-5 first: animated frame cursor advances", rt.DaveAnimation == "anim_smalltalk" && rt.DaveAnimationCursor > 0f,
            $"anim={rt.DaveAnimation} cursor={rt.DaveAnimationCursor}");
        Check("1-5 first: 2400 uses short voice variant", rt.DaveVoiceFamily == DaveVoiceFamily.Short && DaveRules.ShortVoices.Contains(rt.DaveVoiceFile),
            $"family={rt.DaveVoiceFamily} file={rt.DaveVoiceFile}");
        await Capture("01_cd_2400.png", "1-5 first line 2400");
        await Frames(2); // let _Process -> SyncDaveViews run even in --headless (Capture is a no-op without shots)
        Check("1-5 first: dave voice cue logged in bridge", audioBridge.CueLog.Any(c => c == "dave_voice:" + rt.DaveVoiceFile),
            $"cueLogTail={string.Join(",", audioBridge.CueLog.TakeLast(4))}");
        var sawBlink = false; for (var i = 0; i < 900 && !sawBlink; i++) { rt.Step(); if (rt.DaveBlinkActive) sawBlink = true; }
        await Frames(2);
        var host = (ReanimPlayer?)GetField(rig.Level, "_daveHost");
        var blinkAttached = (bool)(GetField(rig.Level, "_daveBlinkAttached") ?? false);
        Check("1-5 first: blink fires in idle/talk window and attaches at Dave_head hiding Dave_eye",
            sawBlink && blinkAttached && host != null && host.HiddenTracks.Contains("Dave_eye"),
            $"sawBlink={sawBlink} attached={blinkAttached} hiddenEye={host?.HiddenTracks.Contains("Dave_eye")}");
        var guardBlink = 0; while (rt.DaveBlinkActive && guardBlink++ < 200) rt.Step();
        await Frames(2);
        Check("1-5 first: blink ends (~40 ticks), eye restored, child detached",
            !rt.DaveBlinkActive && guardBlink <= 45 && host != null && !host.HiddenTracks.Contains("Dave_eye") && !(bool)(GetField(rig.Level, "_daveBlinkAttached") ?? true),
            $"ticks={guardBlink} active={rt.DaveBlinkActive} hiddenEye={host?.HiddenTracks.Contains("Dave_eye")}");
        Check("1-5 first: timeline stayed frozen during blink", rt.TimelineTick == 2750 && rt.DaveMessageIndex == 2400, $"tick={rt.TimelineTick}");
        StepN(rig, 15);
        Check("1-5 first: timeline frozen during dialogue", rt.TimelineTick == 2750, $"tick={rt.TimelineTick}");
        var voiceBefore = rt.DaveVoiceSerial;
        Click(rig, new Vector2(400, 300));
        CheckMsg(rig, 2401, "1-5 first: click advances to 2401");
        Check("1-5 first: new line restarts voice/animation (serial bump, non-empty voice file)", rt.DaveVoiceSerial == voiceBefore + 1 && !string.IsNullOrEmpty(rt.DaveVoiceFile) && rt.DaveVoiceFamily != null,
            $"serial={rt.DaveVoiceSerial}/{voiceBefore} family={rt.DaveVoiceFamily} file={rt.DaveVoiceFile}");
        foreach (var expected in new[] { 2402, 2403, 2404, 2405, 2406 })
        {
            Click(rig, new Vector2(10, 10));
            CheckMsg(rig, expected, "1-5 first: advance to " + expected);
            if (expected == 2404) await Capture("02_cd_2404.png", "long line 2404");
            if (expected == 2406) await Capture("03_cd_2406_scream.png", "scream line 2406");
        }
        Check("1-5 first: 2406 scream/short", rt.DaveAnimation == "anim_smalltalk" && rt.DaveVoiceFamily == DaveVoiceFamily.Scream,
            $"anim={rt.DaveAnimation} voice={rt.DaveVoiceFamily}");
        Click(rig, new Vector2(10, 10));
        Check("1-5 first: 2406 starts tutorial state 15 and leaves", rt.DaveTutorialState == 15 && rt.DaveMessageIndex == -1 && rt.DaveShovelTutorialActive,
            $"state={rt.DaveTutorialState} msg={rt.DaveMessageIndex} phase={rt.DavePhase}");
        Check("1-5 first: advice CLICK_SHOVEL", rt.DaveAdviceKey == "ADVICE_CLICK_SHOVEL" && rt.DaveShovelPickupState,
            $"advice={rt.DaveAdviceKey}");
        var r80AdviceFont = (MenuFont?)GetField(rig.Level, "_fontAdvice");
        Check("r80 advice font/style: EN HouseofTerror28 (CN V2 font3/cn36); HINT_STAY y527 h55, original alpha curve",
            r80AdviceFont != null && r80AdviceFont.Name == (_zh ? "cn36" : "HouseofTerror28") &&
            rt.DaveAdviceBandStyle == DaveAdviceBandStyle.HintStay &&
            LevelScene.DaveAdviceBandYFor(rt.DaveAdviceBandStyle) == 527 && LevelScene.DaveAdviceBandHeightFor(rt.DaveAdviceBandStyle) == 55 &&
            LevelScene.DaveAdviceAlphaAt(0) == 192 && LevelScene.DaveAdviceAlphaAt(37) == 255,
            $"font={r80AdviceFont?.Name} style={rt.DaveAdviceBandStyle} y={LevelScene.DaveAdviceBandYFor(rt.DaveAdviceBandStyle)} h={LevelScene.DaveAdviceBandHeightFor(rt.DaveAdviceBandStyle)}");
        StepN(rig, 20);
        Check("1-5 first: tutorial freezes cutscene clock", rt.TimelineTick == 2750, $"tick={rt.TimelineTick}");
        await Capture("04_shovel_state15_advice.png", "state15 PickUp advice + flashing shovel + arrow");
        StepN(rig, 100);
        Check("1-5 first: dave off after leave during tutorial", rt.DavePhase == DavePhase.Off, $"phase={rt.DavePhase}");
        var shovelRect = (Rect2)(Call(rig.Level, "ShovelButtonRect") ?? default(Rect2));
        Check("1-5 first: intro shovel rect (x=609,y=0)", shovelRect.Position == new Vector2(609, 0) && shovelRect.Size == new Vector2(70, 72),
            $"rect={shovelRect}");
        var shovBtnVisible = (bool)(Call(rig.Level, "IsShovelButtonVisible") ?? false);
        Check("1-5 first: intro shovel visible", shovBtnVisible);
        Click(rig, shovelRect.GetCenter());
        Check("1-5 first: click shovel -> state 16 / ShovelSelected", rt.DaveTutorialState == 16 && rt.ShovelSelected && rt.DaveAdviceKey == "ADVICE_CLICK_PLANT",
            $"state={rt.DaveTutorialState} selected={rt.ShovelSelected} advice={rt.DaveAdviceKey}");
        await Capture("05_shovel_state16_dig.png", "state16 ClickPlant advice + shovel cursor");
        var first = Plants(rig).OrderBy(p => p.Row).First();
        Click(rig, PlantClick(first));
        Check("1-5 first: dig one -> state 17, two plants remain", rt.DaveTutorialState == 17 && Plants(rig).Count == 2 && !rt.ShovelSelected && rt.DaveAdviceKey == "ADVICE_KEEP_DIGGING",
            $"state={rt.DaveTutorialState} plants={Plants(rig).Count} selected={rt.ShovelSelected} advice={rt.DaveAdviceKey}");
        await Capture("06_shovel_state17_keepdig.png", "state17 KeepDigging advice");
        Click(rig, shovelRect.GetCenter());
        Check("1-5 first: pick up in state 17 stays 17", rt.DaveTutorialState == 17 && rt.ShovelSelected);
        Click(rig, new Vector2(310, 90));
        Check("1-5 first: miss in state 17 drops shovel, stays 17", !rt.ShovelSelected && rt.DaveTutorialState == 17,
            $"state={rt.DaveTutorialState} selected={rt.ShovelSelected}");
        foreach (var _ in new[] { 0, 1 })
        {
            Click(rig, shovelRect.GetCenter());
            var snapshot = Plants(rig).OrderBy(p => p.Row).First();
            Click(rig, PlantClick(snapshot));
        }
        Check("1-5 first: all dug -> state 18 completed, clock rewound 1500", rt.DaveTutorialState == 18 && rt.TimelineTick == 1500 && Plants(rig).Count == 0,
            $"state={rt.DaveTutorialState} tick={rt.TimelineTick} plants={Plants(rig).Count}");
        Check("1-5 first: resume variant 2410 scheduled", rt.DaveVariantId == "shovel-resume" && rt.DaveEvent == "tutorialCompleted:shovel_clear",
            $"variant={rt.DaveVariantId} event={rt.DaveEvent}");
        StepTo(rig, 2000);
        Check("1-5 first: re-enter at 2000 after rewind", rt.DavePhase == DavePhase.Entering && rt.TimelineTick == 2000, $"phase={rt.DavePhase} tick={rt.TimelineTick}");
        StepTo(rig, 2750);
        CheckMsg(rig, 2410, "1-5 first: resume at 2410 (not 2411)");
        Check("1-5 first: stripe not yet visible at 2410", !rt.BowlingStripeVisible);
        await Capture("07_resume_2410.png", "resume line 2410");
        Click(rig, new Vector2(10, 10));
        CheckMsg(rig, 2411, "1-5 first: 2411");
        Check("1-5 first: stripe visible at 2411", rt.BowlingStripeVisible);
        await Capture("08_resume_2411_smile.png", "2411 small smile + stripe");
        Click(rig, new Vector2(10, 10));
        CheckMsg(rig, 2412, "1-5 first: 2412");
        Check("1-5 first: wallnut hand prop at 2412", rt.DaveHandProp == "wallnut" && rt.DaveAnimation == "anim_talk_handing",
            $"prop={rt.DaveHandProp} anim={rt.DaveAnimation}");
        await Capture("09_resume_2412_wallnut.png", "2412 SHOW_WALLNUT hand prop");
        Click(rig, new Vector2(10, 10));
        CheckMsg(rig, 2413, "1-5 first: 2413");
        Check("1-5 first: prop removed at 2413", rt.DaveHandProp == "");
        Click(rig, new Vector2(10, 10));
        CheckMsg(rig, 2414, "1-5 first: 2414");
        Check("1-5 first: 2414 shake -> anim_crazy", rt.DaveAnimation == "anim_crazy" && rt.DaveVoiceFamily == DaveVoiceFamily.Crazy,
            $"anim={rt.DaveAnimation} voice={rt.DaveVoiceFamily}");
        await Capture("10_resume_2414_crazy.png", "2414 SHAKE anim_crazy");
        Click(rig, new Vector2(10, 10));
        CheckMsg(rig, 2415, "1-5 first: 2415");
        Check("1-5 first: 2415 scream mouth", rt.DaveAnimation == "anim_smalltalk" && rt.DaveVoiceFamily == DaveVoiceFamily.Scream);
        await Capture("11_resume_2415_scream.png", "2415 scream");
        Click(rig, new Vector2(10, 10));
        Check("1-5 first: last click leaves, clock resumes", rt.DaveMessageIndex == -1 && rt.DavePhase == DavePhase.Leaving, $"phase={rt.DavePhase} tick={rt.TimelineTick}");
        StepTo(rig, 4000);
        Check("1-5 first: t4000 non-scrolling jump -> 8500", rt.TimelineTick == 8500, $"tick={rt.TimelineTick} phase={rt.Phase}");
        StepN(rig, 1);
        Check("1-5 first: dave off after leave anim", rt.DavePhase == DavePhase.Off, $"phase={rt.DavePhase}");
        StepToBattle(rig);
        Check("1-5 first: battle starts at 9050 playwright", rt.Phase == LevelPhase.Battle && rt.TimelineTick == 9050,
            $"phase={rt.Phase} tick={rt.TimelineTick}");
        Check("1-5 first: real wallnut bowling battle", rt.WallnutBowlingActive && rt.BattleCards.Any(c => c.CardId == "WALL_NUT"));
        Log("1-5 first phaseLog: " + string.Join(";", rt.PhaseLog));
        await Dispose(rig);
    }

    // ---------------------------------------------------------------- 1-5 replay (finished adventure)
    private async Task ScenarioShovelReplay()
    {
        var rig = await Boot("1-5", Profile("shovel-replay", 5, adventureFinished: true));
        var rt = rig.Rt;
        Check("1-5 replay: variant replay", rt.DaveVariantId == "replay" && rt.DaveShiftTicks == 2500, $"variant={rt.DaveVariantId} shift={rt.DaveShiftTicks}");
        Check("1-5 replay: no preseed plants", Plants(rig).Count == 0, $"plants={Plants(rig).Count}");
        Check("1-5 replay: stripe visible from intro start", rt.BowlingStripeVisible);
        StepTo(rig, 2750);
        CheckMsg(rig, 2411, "1-5 replay: starts directly at 2411");
        Check("1-5 replay: no tutorial states", rt.DaveTutorialState == 0, $"state={rt.DaveTutorialState}");
        await Capture("12_replay_2411.png", "replay first line 2411");
        foreach (var expected in new[] { 2412, 2413, 2414, 2415 }) { Click(rig, new Vector2(10, 10)); CheckMsg(rig, expected, "1-5 replay: " + expected); }
        Click(rig, new Vector2(10, 10));
        StepTo(rig, 4000);
        Check("1-5 replay: jump to 8500", rt.TimelineTick == 8500, $"tick={rt.TimelineTick}");
        StepToBattle(rig);
        Check("1-5 replay: battle at 9050", rt.Phase == LevelPhase.Battle && rt.TimelineTick == 9050, $"phase={rt.Phase} tick={rt.TimelineTick}");
        await Dispose(rig);
    }

    // ---------------------------------------------------------------- 2-5 Whack-a-Zombie
    private async Task ScenarioWhack25()
    {
        foreach (var finished in new[] { false, true })
        {
            var rig = await Boot("2-5", Profile("whack-" + finished, 15, adventureFinished: finished));
            var rt = rig.Rt;
            var tag = finished ? "2-5 replay" : "2-5 first";
            Check(tag + ": variant whack-any-round 401", rt.DaveVariantId == "whack-any-round" && rt.DaveShiftTicks == 2500,
                $"variant={rt.DaveVariantId} shift={rt.DaveShiftTicks}");
            Check(tag + ": shifted non-scrolling, no Ready", rt.IntroEndTick == 8500 && rt.BattleStartTick == 9050 && !rt.ReadySetPlantEnabled,
                $"end={rt.IntroEndTick} battle={rt.BattleStartTick}");
            Check(tag + ": music crazy_dave", rt.DaveMusicOverrideActive && rt.DaveMusicTrack == "crazy_dave");
            Check(tag + ": graves disabled at intro start", !rt.GravesEnabled && rt.GraveCount > 0, $"enabled={rt.GravesEnabled} graves={rt.GraveCount}");
            Check(tag + ": no preseed plants", Plants(rig).Count == 0);
            StepTo(rig, 2000);
            Check(tag + ": enter at 2000", rt.DavePhase == DavePhase.Entering);
            StepTo(rig, 2750);
            CheckMsg(rig, 401, tag + ": line 401");
            if (finished) await Capture("13_25_401.png", "2-5 401 first line");
            Click(rig, new Vector2(10, 10)); CheckMsg(rig, 402, tag + ": 402");
            Click(rig, new Vector2(10, 10)); CheckMsg(rig, 403, tag + ": 403");
            Click(rig, new Vector2(10, 10)); CheckMsg(rig, 404, tag + ": 404");
            Click(rig, new Vector2(10, 10)); CheckMsg(rig, 405, tag + ": 405");
            if (finished)
            {
                Check("2-5 replay: 405 hammer hand prop cosmetic", rt.DaveHandProp == "hammer" && rt.DaveAnimation == "anim_talk_handing",
                    $"prop={rt.DaveHandProp} anim={rt.DaveAnimation}");
                Check("2-5 replay: graves still disabled at 405", !rt.GravesEnabled, $"enabled={rt.GravesEnabled}");
                await Capture("14_25_405_hammer.png", "2-5 405 hammer prop");
            }
            Click(rig, new Vector2(10, 10)); CheckMsg(rig, 406, tag + ": 406");
            Check(tag + ": 406 enters -> enable graves immediately", rt.GravesEnabled, $"enabled={rt.GravesEnabled}");
            Check(tag + ": 406 scream mouth big smile", rt.DaveAnimation == "anim_smalltalk" && rt.DaveVoiceFamily == DaveVoiceFamily.Scream && rt.DaveHandProp == "",
                $"anim={rt.DaveAnimation} voice={rt.DaveVoiceFamily} prop={rt.DaveHandProp}");
            var before = rt.Graves.Select(g => g.Counter).ToArray();
            StepN(rig, 10);
            var after = rt.Graves.Select(g => g.Counter).ToArray();
            Check(tag + ": grave counters rise during frozen 406", after.Where((v, i) => v == before[i] + 10).Count() == before.Length,
                $"before=[{string.Join(",", before)}] after=[{string.Join(",", after)}]");
            if (finished) await Capture("15_25_406_scream.png", "2-5 406 scream + graves enabled");
            Click(rig, new Vector2(10, 10));
            Check(tag + ": last click leaves", rt.DaveMessageIndex == -1 && rt.DavePhase == DavePhase.Leaving);
            StepTo(rig, 4000);
            Check(tag + ": t4000 jump 8500", rt.TimelineTick == 8500, $"tick={rt.TimelineTick}");
            StepToBattle(rig);
            Check(tag + ": battle at 9050, whack active", rt.Phase == LevelPhase.Battle && rt.TimelineTick == 9050 && rt.WhackAZombieActive,
                $"phase={rt.Phase} tick={rt.TimelineTick} whack={rt.WhackAZombieActive}");
            Check(tag + ": no GOTY Whack seed tutorial states", rt.DaveTutorialState == 0, $"state={rt.DaveTutorialState}");
            await Dispose(rig);
            if (finished) break;
        }
    }

    // ---------------------------------------------------------------- 2-1 / 2-2 / no-Dave cases
    private async Task ScenarioNightFirstAndReplay()
    {
        var rig = await Boot("2-1", Profile("21-first", 11, adventureFinished: false));
        var rt = rig.Rt;
        Check("2-1 first: variant first-201 + shift", rt.DaveVariantId == "first-201" && rt.DaveShiftTicks == 2500, $"variant={rt.DaveVariantId} shift={rt.DaveShiftTicks}");
        Check("2-1 first: introEnd 8500 battle 11880", rt.IntroEndTick == 8500 && rt.BattleStartTick == 11880,
            $"introEnd={rt.IntroEndTick} ready={rt.ReadySetPlantStartTick} battle={rt.BattleStartTick}");
        Check("2-1 first: house label suppressed by Dave", rt.HouseLabelAlpha == 0f);
        StepTo(rig, 2740);
        Check("2-1 first: camera stays left during Dave (t<4000)", MathF.Abs(rt.CameraX + 220f) < 0.01f, $"camera={rt.CameraX}");
        StepTo(rig, 2750);
        CheckMsg(rig, 201, "2-1 first: 201");
        await Capture("16_21_201_night.png", "2-1 201 night Dave");
        foreach (var expected in new[] { 202, 203, 204, 205, 206, 207 })
        {
            Click(rig, new Vector2(10, 10));
            CheckMsg(rig, expected, "2-1 first: " + expected);
            if (expected == 205) await Capture("17_21_205_night_long.png", "2-1 205 mediumtalk");
        }
        Click(rig, new Vector2(10, 10));
        Check("2-1 first: last line leaves", rt.DavePhase == DavePhase.Leaving && rt.DaveMessageIndex == -1);
        StepTo(rig, 4000);
        Check("2-1 first: no non-scrolling jump at 4000", rt.TimelineTick == 4000, $"tick={rt.TimelineTick}");
        StepTo(rig, 6500);
        Check("2-1 first: chooser slide-on due at 6500 (base 4000+2500)", rt.ChooserSlideOnDue || rt.Phase == LevelPhase.Chooser,
            $"tick={rt.TimelineTick} phase={rt.Phase} due={rt.ChooserSlideOnDue}");
        StepToBattle(rig);
        Check("2-1 first: reaches Battle after chooser", rt.Phase == LevelPhase.Battle, $"phase={rt.Phase} tick={rt.TimelineTick}");
        await Dispose(rig);

        rig = await Boot("2-1", Profile("21-replay", 11, adventureFinished: true));
        rt = rig.Rt;
        Check("2-1 replay: no Dave variant / no shift", rt.DaveVariantId == "" && rt.DaveShiftTicks == 0 && rt.IntroEndTick == 6000,
            $"variant={rt.DaveVariantId} shift={rt.DaveShiftTicks} introEnd={rt.IntroEndTick}");
        var g = 0;
        while (rt.TimelineTick < 3000 && rt.Phase == LevelPhase.Intro && g++ < 1000) rt.Step();
        Check("2-1 replay: timeline advances with no dialogue", rt.DaveMessageIndex == -1 && rt.TimelineTick >= 3000, $"tick={rt.TimelineTick} msg={rt.DaveMessageIndex}");
        Check("2-1 replay: music falls back to JSON chooseyourseeds", !rt.DaveMusicOverrideActive);
        await Dispose(rig);

        rig = await Boot("2-2", Profile("22-first", 12, adventureFinished: false));
        rt = rig.Rt;
        Check("2-2 first: variant first-1401", rt.DaveVariantId == "first-1401" && rt.DaveShiftTicks == 2500);
        Check("2-2 first: battle 11880", rt.BattleStartTick == 11880, $"battle={rt.BattleStartTick}");
        StepTo(rig, 2750);
        CheckMsg(rig, 1401, "2-2 first: 1401");
        Check("2-2 first: {MONEY} substituted ($0)", rt.DaveMessageRaw.Contains("$0", StringComparison.Ordinal), $"raw={rt.DaveMessageRaw}");
        Click(rig, new Vector2(10, 10));
        CheckMsg(rig, 1402, "2-2 first: 1402");
        Check("2-2 first: {UPGRADE_COST} substituted ($750)", rt.DaveMessageRaw.Contains("$750", StringComparison.Ordinal), $"raw={rt.DaveMessageRaw}");
        await Capture("18_22_1402_night.png", "2-2 1402 money tokens");
        Click(rig, new Vector2(10, 10));
        Check("2-2 first: after 1402 leaves", rt.DaveMessageIndex == -1 && rt.DavePhase == DavePhase.Leaving);
        await Dispose(rig);
    }

    // ---------------------------------------------------------------- upsell modal + real persistence
    private async Task ScenarioUpsell()
    {
        var rig = await Boot("2-3", Profile("23-yes", 13, false, purchases: 0, coins: 75, declines: 0));
        var rt = rig.Rt;
        Check("2-3 yes: variant upsell-tier7", rt.DaveVariantId == "upsell-tier7" && rt.DaveShiftTicks == 2500, $"variant={rt.DaveVariantId}");
        StepTo(rig, 2750);
        CheckMsg(rig, 1501, "2-3 yes: 1501");
        Click(rig, new Vector2(10, 10)); CheckMsg(rig, 1502, "2-3 yes: 1502");
        Check("2-3 yes: cost token $750", rt.DaveMessageRaw.Contains("$750", StringComparison.Ordinal), $"raw={rt.DaveMessageRaw}");
        Click(rig, new Vector2(10, 10)); CheckMsg(rig, 1503, "2-3 yes: 1503");
        Check("2-3 yes: 1503 NO_CLICK hides click prompt", rt.DaveMessageRaw.Contains("{NO_CLICK}", StringComparison.Ordinal));
        Check("2-3 yes: modal pending cost75 slots7", rt.DaveOfferPending && rt.DaveOfferCost == 75 && rt.DaveOfferSlots == 7,
            $"pending={rt.DaveOfferPending} cost={rt.DaveOfferCost} slots={rt.DaveOfferSlots}");
        await Capture("19_upsell_1503_wait_yesno.png", "1503 upsell modal $750 / 7 slots");
        var frozen = rt.TimelineTick;
        Click(rig, new Vector2(400, 300));
        StepN(rig, 20);
        Check("2-3 yes: modal blocks dialogue/time", rt.DaveMessageIndex == 1503 && rt.DaveOfferPending && rt.TimelineTick == frozen,
            $"msg={rt.DaveMessageIndex} tick={rt.TimelineTick}");
        Click(rig, new Vector2(522, 527));
        Check("2-3 modal: clicking NO button declines", rt.DaveOfferPending == false && rt.DaveMessageIndex == 1520 && rt.DaveDeclines == 1,
            $"msg={rt.DaveMessageIndex} declines={rt.DaveDeclines}");
        await Dispose(rig);

        rig = await Boot("2-3", Profile("23-yes2", 13, false, purchases: 0, coins: 75, declines: 0));
        rt = rig.Rt;
        StepTo(rig, 2750);
        Click(rig, new Vector2(10, 10)); Click(rig, new Vector2(10, 10));
        CheckMsg(rig, 1503, "2-3 YES: at 1503 modal");
        await Capture("20_upsell_1503_modal.png", "modal before YES");
        Click(rig, new Vector2(425, 527));
        Check("2-3 YES: click YES -> 1510, wallet 0, purchases 1", rt.DaveMessageIndex == 1510 && rt.DaveOfferPending == false && rt.DaveCoins == 0 && rt.DavePurchases == 1,
            $"msg={rt.DaveMessageIndex} coins={rt.DaveCoins} purchases={rt.DavePurchases}");
        var disk = UserProfileStore.LoadOrCreate();
        Check("2-3 YES: real profile saved Coins 0 / Purchases 1 / Declines 0", disk.Coins == 0 && disk.Purchases == 1 && disk.DidntPurchasePacketUpgrade == 0,
            $"disk coins={disk.Coins} purchases={disk.Purchases} declines={disk.DidntPurchasePacketUpgrade}");
        Check("2-3 YES: 1510 shows next tier price $5000", rt.DaveMessageRaw.Contains("$5000", StringComparison.Ordinal), $"raw={rt.DaveMessageRaw}");
        var slots = (int)(Call(rig.Level, "BankSlotCount") ?? 0);
        Check("2-3 YES: seed bank width updated in-run (6 -> 7)", slots == 7, $"BankSlotCount={slots}");
        await Capture("21_after_yes_1510.png", "1510 after YES $5000 next tier");
        Click(rig, new Vector2(10, 10)); CheckMsg(rig, 1511, "2-3 YES: 1510 -> 1511");
        Click(rig, new Vector2(10, 10));
        Check("2-3 YES: after 1511 leaves", rt.DaveMessageIndex == -1 && rt.DavePhase == DavePhase.Leaving);
        await Dispose(rig);

        rig = await Boot("2-3", Profile("23-no", 13, false, purchases: 0, coins: 80, declines: 0));
        rt = rig.Rt; StepTo(rig, 2750);
        Click(rig, new Vector2(10, 10)); Click(rig, new Vector2(10, 10));
        CheckMsg(rig, 1503, "2-3 NO: at 1503");
        Check("2-3 NO: modal pending", rt.DaveOfferPending);
        rt.AnswerDaveUpgrade(false);
        Check("2-3 NO: -> 1520 coins 80 declines 1", rt.DaveMessageIndex == 1520 && rt.DaveCoins == 80 && rt.DaveDeclines == 1 && rt.DavePurchases == 0,
            $"msg={rt.DaveMessageIndex} coins={rt.DaveCoins} declines={rt.DaveDeclines}");
        disk = UserProfileStore.LoadOrCreate();
        Check("2-3 NO: real profile saved Declines 1 coins 80 purchases 0", disk.DidntPurchasePacketUpgrade == 1 && disk.Coins == 80 && disk.Purchases == 0,
            $"disk coins={disk.Coins} purchases={disk.Purchases} declines={disk.DidntPurchasePacketUpgrade}");
        await Capture("22_after_no_1520.png", "1520 after NO");
        Click(rig, new Vector2(10, 10));
        Check("2-3 NO: after 1520 leaves", rt.DaveMessageIndex == -1);
        await Dispose(rig);

        foreach (var (name, purchases, coins, declines) in new[] { ("coins74", 0, 74, 0), ("declines2", 0, 200, 2), ("tier2notallowed", 1, 500, 0) })
        {
            rig = await Boot("2-3", Profile("23-ineligible-" + name, 13, false, purchases: purchases, coins: coins, declines: declines));
            rt = rig.Rt;
            Check("2-3 ineligible " + name + ": no Dave variant/shift", rt.DaveVariantId == "" && rt.DaveShiftTicks == 0 && rt.IntroEndTick == 6000,
                $"variant={rt.DaveVariantId} shift={rt.DaveShiftTicks} introEnd={rt.IntroEndTick}");
            var g = 0; while (rt.TimelineTick < 2900 && rt.Phase == LevelPhase.Intro && g++ < 1000) rt.Step();
            Check("2-3 ineligible " + name + ": no dialogue, timeline runs", rt.DaveMessageIndex == -1 && rt.TimelineTick >= 2900 && rt.DavePhase == DavePhase.Off,
                $"tick={rt.TimelineTick} msg={rt.DaveMessageIndex} phase={rt.DavePhase}");
            await Dispose(rig);
        }

        rig = await Boot("2-4", Profile("24-yes", 14, false, purchases: 0, coins: 75, declines: 0));
        rt = rig.Rt; Check("2-4: tier7 variant", rt.DaveVariantId == "upsell-tier7");
        StepTo(rig, 2750); Click(rig, new Vector2(10, 10)); Click(rig, new Vector2(10, 10));
        CheckMsg(rig, 1503, "2-4: 1503 modal"); rt.AnswerDaveUpgrade(true);
        Check("2-4 YES: 1510, disk purchases1", rt.DaveMessageIndex == 1510 && UserProfileStore.LoadOrCreate().Purchases == 1);
        await Dispose(rig);

        rig = await Boot("2-6", Profile("26-t1", 16, false, purchases: 0, coins: 500, declines: 0));
        rt = rig.Rt; Check("2-6 tier1 chooses 1501", rt.DaveVariantId == "upsell-tier7", $"variant={rt.DaveVariantId}");
        StepTo(rig, 2750); CheckMsg(rig, 1501, "2-6 tier1: 1501");
        Click(rig, new Vector2(10, 10)); Click(rig, new Vector2(10, 10));
        CheckMsg(rig, 1503, "2-6 tier1: 1503"); rt.AnswerDaveUpgrade(true);
        Check("2-6 tier1 YES: 1510 coins425 purchases1", rt.DaveMessageIndex == 1510 && rt.DaveCoins == 425 && rt.DavePurchases == 1 && UserProfileStore.LoadOrCreate().Purchases == 1);
        Click(rig, new Vector2(10, 10)); CheckMsg(rig, 1511, "2-6 tier1: 1511");
        Click(rig, new Vector2(10, 10)); Check("2-6 tier1: leaves after 1511 (no second offer)", rt.DaveMessageIndex == -1);
        await Dispose(rig);

        rig = await Boot("2-6", Profile("26-t2", 16, false, purchases: 1, coins: 500, declines: 0));
        rt = rig.Rt; Check("2-6 tier2 chooses 1551", rt.DaveVariantId == "upsell-tier8", $"variant={rt.DaveVariantId}");
        StepTo(rig, 2750); CheckMsg(rig, 1551, "2-6 tier2: 1551");
        Click(rig, new Vector2(10, 10)); CheckMsg(rig, 1552, "2-6 tier2: 1552");
        Check("2-6 tier2: cost $5000", rt.DaveMessageRaw.Contains("$5000", StringComparison.Ordinal), $"raw={rt.DaveMessageRaw}");
        Click(rig, new Vector2(10, 10)); CheckMsg(rig, 1553, "2-6 tier2: 1553");
        Check("2-6 tier2: modal cost500 slots8", rt.DaveOfferPending && rt.DaveOfferCost == 500 && rt.DaveOfferSlots == 8,
            $"cost={rt.DaveOfferCost} slots={rt.DaveOfferSlots}");
        await Capture("23_26_1553_modal_tier8.png", "2-6 1553 tier-2 modal $5000 / 8 slots");
        rt.AnswerDaveUpgrade(true);
        Check("2-6 tier2 YES: 1560 coins0 purchases2", rt.DaveMessageIndex == 1560 && rt.DaveCoins == 0 && rt.DavePurchases == 2,
            $"msg={rt.DaveMessageIndex} coins={rt.DaveCoins} purchases={rt.DavePurchases}");
        disk = UserProfileStore.LoadOrCreate();
        Check("2-6 tier2 YES: real profile saved coins0 purchases2", disk.Coins == 0 && disk.Purchases == 2 && disk.DidntPurchasePacketUpgrade == 0,
            $"disk coins={disk.Coins} purchases={disk.Purchases}");
        await Capture("24_after_yes_1560.png", "1560 after tier-2 YES");
        Click(rig, new Vector2(10, 10)); Check("2-6 tier2: after 1560 (no 1561) leaves", rt.DaveMessageIndex == -1);
        await Dispose(rig);

        rig = await Boot("2-6", Profile("26-t2-no", 16, false, purchases: 1, coins: 600, declines: 0));
        rt = rig.Rt; StepTo(rig, 2750); CheckMsg(rig, 1551, "2-6 tier2-NO: 1551");
        Click(rig, new Vector2(10, 10)); Click(rig, new Vector2(10, 10));
        Check("2-6 tier2-NO: modal pending", rt.DaveOfferPending && rt.DaveOfferCost == 500);
        rt.AnswerDaveUpgrade(false);
        Check("2-6 tier2 NO -> 1570 declines1 coins600", rt.DaveMessageIndex == 1570 && rt.DaveCoins == 600 && rt.DaveDeclines == 1 && rt.DavePurchases == 1);
        disk = UserProfileStore.LoadOrCreate();
        Check("2-6 tier2 NO: real profile declined1 coins600 purchases1", disk.DidntPurchasePacketUpgrade == 1 && disk.Coins == 600 && disk.Purchases == 1,
            $"disk declines={disk.DidntPurchasePacketUpgrade} coins={disk.Coins} purchases={disk.Purchases}");
        await Dispose(rig);

        rig = await Boot("2-6", Profile("26-ineligible", 16, false, purchases: 1, coins: 499, declines: 0));        rt = rig.Rt; Check("2-6 purchases1 coins499: no variant", rt.DaveVariantId == "" && rt.DaveShiftTicks == 0);
        await Dispose(rig);
        foreach (var lid in new[] { "2-7", "2-8", "2-9" })
        {
            rig = await Boot(lid, Profile("upsell-" + lid, 17, false, purchases: 1, coins: 500, declines: 0));
            rt = rig.Rt; Check(lid + " tier2: variant starts 1551", rt.DaveVariantId == "upsell-tier8");
            StepTo(rig, 2750); CheckMsg(rig, 1551, lid + " tier2: 1551");
            await Dispose(rig);
        }
    }

    // ---------------------------------------------------------------- More-Sun Advice (1-3/1-4/1-6/1-7)
    private async Task ScenarioMoreSun()
    {
        LevelRuntime.DevResetMoreSunAdviceOnce();
        Check("moresun: process flag reset", !LevelRuntime.MoreSunAdviceShownThisProcess);
        var rig = await Boot("1-3", Profile("13-moresun", 3, false));
        var rt = rig.Rt;
        Check("1-3: no Dave dialogue variants, shift 0", rt.DaveVariantId == "" && rt.DaveShiftTicks == 0 && rt.DaveAvailable,
            $"variant={rt.DaveVariantId} shift={rt.DaveShiftTicks} available={rt.DaveAvailable}");
        StepToBattle(rig);
        Check("1-3: real battle reached", rt.Phase == LevelPhase.Battle, $"phase={rt.Phase} tick={rt.TimelineTick}");
        Check("1-3: no advice before wave>4", rt.DaveTutorialState == 0 && rt.DaveAdviceKey == "" && !rt.DaveMoreSunArrowVisible,
            $"state={rt.DaveTutorialState} advice={rt.DaveAdviceKey}");
        SetField(rt, "_waveIndex", 5);
        rt.Step();
        Check("1-3: wave>4 triggers state 9 + Advice4 + 500 timer", rt.DaveTutorialState == 9 && rt.DaveAdviceKey == "ADVICE_PLANT_SUNFLOWER4" &&
            rt.DaveTutorialTimer == 500 && rt.DaveMoreSunArrowVisible && rt.DaveMoreSunArrowAvailable,
            $"state={rt.DaveTutorialState} advice={rt.DaveAdviceKey} timer={rt.DaveTutorialTimer} arrow={rt.DaveMoreSunArrowVisible}");
        Check("1-3: process-global shown flag set", LevelRuntime.MoreSunAdviceShownThisProcess);
        Check("r80 MoreSun advice style: TUTORIAL_LATER y476 h100", rt.DaveAdviceBandStyle == DaveAdviceBandStyle.TutorialLater &&
            LevelScene.DaveAdviceBandYFor(rt.DaveAdviceBandStyle) == 476 && LevelScene.DaveAdviceBandHeightFor(rt.DaveAdviceBandStyle) == 100,
            $"style={rt.DaveAdviceBandStyle} y={LevelScene.DaveAdviceBandYFor(rt.DaveAdviceBandStyle)} h={LevelScene.DaveAdviceBandHeightFor(rt.DaveAdviceBandStyle)} battleTick={rt.BattleTick}");
        Check("1-3: advice is STAY duration 10000", rt.DaveAdviceTotalTicks == 10000 && rt.DaveAdviceRemainingTicks == 10000);
        await Capture("25_13_moresun_pickup_arrow.png", "1-3 MoreSun Advice4 + sunflower slot arrow");
        StepN(rig, 10);
        Check("1-3: timer decrements per battle tick", rt.DaveTutorialTimer == 490, $"timer={rt.DaveTutorialTimer}");
        var okSelect = rt.SelectBattleCard(1);
        Check("1-3: pick sunflower card -> state 10", okSelect && rt.DaveTutorialState == 10 && !rt.DaveMoreSunArrowVisible,
            $"select={okSelect} state={rt.DaveTutorialState} card={(rt.BattleCards.Count > 1 ? rt.BattleCards[1].SeedId : "?")}");
        var planted = rt.TryPlantSelected(2, 2);
        Check("1-3: plant sunflower -> state 11 refresh", planted && rt.DaveTutorialState == 11,
            $"planted={planted} state={rt.DaveTutorialState} sun={rt.Sun}");
        await Capture("26_13_moresun_after_first_plant.png", "1-3 after first sunflower");
        SetField(rt, "_battleSun", 500);
        rt.BattleCards[1].CooldownTicks = 0;
        rt.Step();
        Check("1-3: card ready again -> state 9 pickup + arrow", rt.DaveTutorialState == 9 && rt.DaveMoreSunArrowVisible,
            $"state={rt.DaveTutorialState} arrow={rt.DaveMoreSunArrowVisible}");
        for (var n = 0; n < 2; n++)
        {
            rt.SelectBattleCard(1);
            rt.TryPlantSelected(3 + n, 2);
            if (n == 0) { SetField(rt, "_battleSun", 500); rt.BattleCards[1].CooldownTicks = 0; rt.Step(); }
        }
        Check("1-3: third sunflower -> state 12 completed + Advice5", rt.DaveTutorialState == 12 && rt.DaveAdviceKey == "ADVICE_PLANT_SUNFLOWER5" && rt.DaveTutorialTimer == -1,
            $"state={rt.DaveTutorialState} advice={rt.DaveAdviceKey} timer={rt.DaveTutorialTimer}");
        Check("1-3: Advice5 duration 500", rt.DaveAdviceTotalTicks == 500 && rt.DaveAdviceRemainingTicks == 500);
        await Capture("27_13_moresun_completed_advice5.png", "1-3 third sunflower -> Advice5");
        await Dispose(rig);

        LevelRuntime.DevResetMoreSunAdviceOnce();
        rig = await Boot("1-3", Profile("13-moresun-timeout", 3, false));
        rt = rig.Rt; StepToBattle(rig);
        SetField(rt, "_waveIndex", 5); rt.Step();
        Check("1-3 timeout: triggers state9 timer500", rt.DaveTutorialState == 9 && rt.DaveTutorialTimer == 500);
        StepN(rig, 499); Check("1-3 timeout: timer 1 just before expiry", rt.DaveTutorialTimer == 1 && rt.DaveAdviceKey == "ADVICE_PLANT_SUNFLOWER4",
            $"timer={rt.DaveTutorialTimer} advice={rt.DaveAdviceKey}");
        rt.Step();
        Check("1-3 timeout: timer 0 -> Advice5 shown once, timer -1, state remains 9", rt.DaveTutorialTimer == -1 && rt.DaveAdviceKey == "ADVICE_PLANT_SUNFLOWER5" && rt.DaveTutorialState == 9,
            $"timer={rt.DaveTutorialTimer} advice={rt.DaveAdviceKey} state={rt.DaveTutorialState}");
        await Capture("28_13_moresun_timeout_advice5.png", "1-3 500-tick timeout -> Advice5");
        StepN(rig, 5);
        Check("1-3 timeout: Advice5 remains 500-tick message", rt.DaveAdviceKey == "ADVICE_PLANT_SUNFLOWER5" && rt.DaveAdviceRemainingTicks == 495,
            $"remaining={rt.DaveAdviceRemainingTicks}");
        await Dispose(rig);

        rig = await Boot("1-4", Profile("14-moresun-once", 4, false));
        rt = rig.Rt; StepToBattle(rig);
        SetField(rt, "_waveIndex", 5); rt.Step();
        Check("1-4 same process: MoreSun not shown twice", rt.DaveTutorialState == 0 && rt.DaveAdviceKey == "" && LevelRuntime.MoreSunAdviceShownThisProcess,
            $"state={rt.DaveTutorialState} advice={rt.DaveAdviceKey} shown={LevelRuntime.MoreSunAdviceShownThisProcess}");
        await Dispose(rig);

        foreach (var lid in new[] { "1-1", "1-2", "2-10" })
        {
            var levelDef = _data.Levels.First(l => l.Id == lid).Definition;
            Check(lid + ": no Dave/tutorial config", levelDef.Dave == null);
        }
    }
}
