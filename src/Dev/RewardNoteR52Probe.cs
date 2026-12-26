using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Threading.Tasks;
using Godot;
using PVZGodotZP.Data;
using PVZGodotZP.Level;
using PVZGodotZP.UI.Menus;

namespace PVZGodotZP.Dev;

/// <summary>
/// r52 reward-note acceptance probe. Boots the real LevelScene and drives the real award/CollectLevelAward
/// runtime path; all profiles are temporary. It checks the shipped 1-9 reward + a synthetic note reward
/// installed on an unrelated non-note level (1-4), plus screenshots at fade 0/90/180.
/// Run (windowed captures):
///   Godot_v4.8-stable_mono_win64_console.exe --path . --resolution 800x600 --fixed-fps 60 \
///     -- --scene=res://src/Dev/RewardNoteR52Probe.tscn --start-phase=battle --auto-chooser --note-r52-out=work/note-r52
/// </summary>
public partial class RewardNoteR52Probe : Node
{
    private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;
    private string _outDir = "work/note-r52";
    private int _checks;
    private int _failures;
    private int _captures;
    private bool _canCapture;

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
        var method = target.GetType().GetMethod(name, Flags) ?? throw new InvalidOperationException($"method {name} missing");
        return method.Invoke(target, args);
    }

    private static string AbsolutePath(string path) => Path.IsPathRooted(path)
        ? Path.GetFullPath(path)
        : Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), path));

    public override void _Ready()
    {
        foreach (var raw in OS.GetCmdlineUserArgs())
            if (raw.StartsWith("--note-r52-out=", StringComparison.Ordinal)) _outDir = raw["--note-r52-out=".Length..];
        _outDir = _outDir.Replace('\\', '/');
        Directory.CreateDirectory(AbsolutePath(Path.Combine(_outDir, "profiles")));
        _canCapture = !string.Equals(DisplayServer.GetName(), "headless", StringComparison.OrdinalIgnoreCase);
        GD.Print($"R52 NOTE PROBE start out={_outDir} display={DisplayServer.GetName()} capture={_canCapture}");
        _ = RunAsync();
    }

    private async Task NextFrames(int count = 1)
    {
        for (var i = 0; i < count; i++)
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    private void Check(bool condition, string message)
    {
        _checks++;
        if (condition) GD.Print($"R52 NOTE CHECK ok {message}");
        else
        {
            _failures++;
            GD.PrintErr($"R52 NOTE CHECK FAIL {message}");
        }
    }

    private string WriteProfile(string fileName, string language, int level, params string[] unlocks)
    {
        var path = Path.Combine(AbsolutePath(Path.Combine(_outDir, "profiles")), fileName + ".json");
        var payload = new Dictionary<string, object?>
        {
            ["Name"] = "Player", ["Language"] = language, ["Level"] = level,
            ["Unlocks"] = unlocks, ["AdventureFinished"] = false,
        };
        File.WriteAllText(path, JsonSerializer.Serialize(payload, new JsonSerializerOptions { WriteIndented = true }));
        return path;
    }

    private async Task<(LevelScene Level, LevelRuntime Runtime, LevelAudioBridge Audio)> BootAsync(string levelId, string profilePath)
    {
        OS.SetEnvironment("PVZ_PROFILE_PATH", profilePath);
        Engine.TimeScale = 1.0;
        var packed = GD.Load<PackedScene>("res://src/Scenes/LevelScene.tscn")
                     ?? throw new InvalidOperationException("LevelScene.tscn missing");
        var level = packed.Instantiate<LevelScene>();
        typeof(LevelScene).GetField("_levelId", Flags)!.SetValue(level, levelId);
        AddChild(level);
        var runtime = Field<LevelRuntime>(level, "_runtime") ?? throw new InvalidOperationException("LevelRuntime missing");
        var audio = Field<LevelAudioBridge>(level, "_audio") ?? throw new InvalidOperationException("LevelAudioBridge missing");
        var guard = 0;
        while (runtime.Phase != LevelPhase.Battle && guard++ < 2400)
            await NextFrames(1);
        if (runtime.Phase != LevelPhase.Battle)
            throw new InvalidOperationException($"level {levelId} never reached Battle (phase={runtime.Phase})");
        Engine.TimeScale = 0.0;
        await NextFrames(2);
        GD.Print($"R52 NOTE BOOT level={levelId} phase={runtime.Phase} tick={runtime.BattleTick} " +
                 $"reward={runtime.Definition.Reward?.EffectiveKind} id={runtime.Definition.Reward?.NoteId}");
        return (level, runtime, audio);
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
        if (!_canCapture) return null;
        await NextFrames(2);
        var texture = GetViewport().GetTexture();
        var image = texture?.GetImage();
        if (image == null)
        {
            Check(false, $"capture {fileName}: viewport image unavailable");
            return null;
        }
        if (image.GetWidth() != 800 || image.GetHeight() != 600)
            image.Resize(800, 600, Image.Interpolation.Bilinear);
        var path = Path.Combine(AbsolutePath(_outDir), fileName);
        var error = image.SavePng(path);
        if (error != Error.Ok) throw new InvalidOperationException($"SavePng {error} {path}");
        _captures++;
        GD.Print($"R52 NOTE SHOT {fileName} path={path}");
        return image;
    }

    private static void Click(LevelScene level, Vector2 pos) =>
        level._GuiInput(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = true, Position = pos });

    private async Task VerifyAndOpenAsync(string tag, LevelScene level, LevelRuntime runtime, LevelAudioBridge audio,
        string title, bool expectAwardSound = true)
    {
        var reward = runtime.Definition.Reward ?? throw new InvalidOperationException("reward missing");
        var assets = Field<LevelAssets>(level, "_assets")!;
        var drop = assets.TextureLocalized(reward.EffectiveDropTexture);
        Check(drop != null && drop.GetWidth() == 78 && drop.GetHeight() == 52,
            $"{tag}: drop texture {reward.EffectiveDropTexture} is the 78x52 COIN_NOTE_SMALL (not the note page)");
        var paper = assets.TextureLocalized(reward.EffectiveNotePaperTexture);
        Check(paper != null && paper.GetWidth() == 654 && paper.GetHeight() == 427,
            $"{tag}: paper {reward.EffectiveNotePaperTexture} is 654x427");
        var ink = assets.TextureLocalized(reward.EffectiveNoteTextTexture);
        Check(ink != null && ink.GetWidth() > 500 && ink.GetHeight() > 300 && ink.GetHeight() < 400,
            $"{tag}: ink {reward.EffectiveNoteTextTexture} loaded {ink?.GetWidth()}x{ink?.GetHeight()}");
        var background = assets.TextureLocalized(reward.EffectiveNoteBackgroundTexture);
        Check(background != null && background.GetWidth() == 1400 && background.GetHeight() == 600,
            $"{tag}: zoom background {reward.EffectiveNoteBackgroundTexture} is 1400x600");
        Check(File.Exists(Path.Combine(ProjectSettings.GlobalizePath("res://"), "assets_local/generated/startup_slice/sounds/paper.ogg")),
            $"{tag}: paper.ogg exists in the asset root");

        var started = runtime.StartLevelAwardForTest(400f, 240f);
        var dropRect = (Rect2)Call(level, "LevelAwardVisualRect")!;
        Check(started && dropRect == new Rect2(400f, 240f, 78f, 52f),
            $"{tag}: drop visual rect {dropRect} = coin origin + 78x52 at (400,240)");
        Check(reward.EffectiveDropPickupEffect == "award_pickup_arrow" &&
            Math.Abs(reward.EffectiveDropPickupOffsetX - 39f) < 0.001f && Math.Abs(reward.EffectiveDropPickupOffsetY + 34f) < 0.001f,
            $"{tag}: drop arrow anchor 39,-34 and effect award_pickup_arrow");
        await CaptureAsync(level, $"01_{tag}_drop.png");

        var cueStart = audio.CueLog.Count;
        var awardMusicBefore = audio.AwardMusicPlayCount;
        var stopBefore = audio.StopMusicCount;
        Check(runtime.CollectLevelAward(), $"{tag}: CollectLevelAward accepted");
        var guard = 0;
        while (runtime.Phase == LevelPhase.Battle && guard++ < 800) runtime.Step();
        Check(runtime.Phase == LevelPhase.Won && runtime.AwardScreenTicks == 0,
            $"{tag}: Won reached after 600 collect ticks; AwardScreenTicks=0");
        var cues = audio.CueLog.Skip(cueStart).ToList();
        Check(cues.Count(c => c == "win") == 1, $"{tag}: win cue once ({string.Join(",", cues)})");
        Check(expectAwardSound && cues.Count(c => c == "sfx:paper.ogg") == 1,
            $"{tag}: paper.ogg one-shot played once when the AwardScreen opens");
        Check(audio.AwardMusicPlayCount == awardMusicBefore && audio.LastMusicTrack != LevelAudioBridge.AwardMusicTrack,
            $"{tag}: no zen_garden award tune (AwardMusicPlayCount={audio.AwardMusicPlayCount})");
        Check(audio.StopMusicCount == stopBefore + 2,
            $"{tag}: StartWinMusic stop + AwardScreen ctor StopAllMusic ({stopBefore}->{audio.StopMusicCount})");
        Check(PVZGodotZP.UI.Audio.AudioDirector.Instance?.CurrentMusic == null, $"{tag}: AudioDirector has no playing music after the paper-note ctor StopAllMusic");
        var fadeColor = (Color)Call(level, "LevelAwardFadeColor", 1f)!;
        Check(fadeColor == new Color(1f, 1f, 1f, 1f), $"{tag}: R156 AwardScreen/board fade fill is opaque WHITE (brighten) {fadeColor}");
        Check((Color)Call(level, "LevelAwardFadeColor", 0.5f)! == new Color(1f, 1f, 1f, 0.5f),
            $"{tag}: R156 fade alpha scales 255->0 linearly from same white");

        await NextFrames(2);
        var initialFadeLayer = RawField(level, "_awardScreenFadeLayer") as CanvasItem;
        Check(initialFadeLayer != null && initialFadeLayer.Visible,
            $"{tag}: fade layer visible at AwardScreenTicks=0");
        await CaptureAsync(level, $"02_{tag}_fade0.png");
        for (var i = 0; i < 90; i++) runtime.Step();
        Call(level, "UpdateAwardScreenVisuals");
        await NextFrames(2);
        await CaptureAsync(level, $"03_{tag}_fade90.png");
        for (var i = 0; i < 90; i++) runtime.Step();
        Call(level, "UpdateAwardScreenVisuals");
        await NextFrames(2);
        var fadeLayer = (CanvasItem)RawField(level, "_awardScreenFadeLayer")!;
        var screenLayer = (CanvasItem)RawField(level, "_awardScreenLayer")!;
        Check(runtime.AwardScreenTicks == 180 && !fadeLayer.Visible && screenLayer.Visible,
            $"{tag}: fade layer hidden at tick180; screen layer visible");
        await CaptureAsync(level, $"04_{tag}_fade180.png");

        var primary = (Rect2)Call(level, "AwardPrimaryRectFor", reward)!;
        Check(primary == new Rect2(324f, 520f, 156f, 42f),
            $"{tag}: paper-note primary button rect {primary} = native y500 + ctor's +20");
        SetField(level, "_selfTest", true);
        // y=505 is inside the seed/old primary rect (500..542) but above the paper-note rect (520..562).
        Click(level, new Vector2(402f, 505f));
        await NextFrames(1);
        Check(!(bool)RawField(level, "_awardNextLevelRequested")!,
            $"{tag}: old (324,500) button strip y=505 does not activate the shifted note button");
        Click(level, new Vector2(402f, 541f));
        await NextFrames(1);
        Check((bool)RawField(level, "_awardNextLevelRequested")! &&
            (bool)RawField(level, "_awardCompletionPersisted")! &&
            (string?)RawField(level, "_awardNextLevelId") == runtime.Definition.NextLevel,
            $"{tag}: clicking shifted primary button persists and advances to {runtime.Definition.NextLevel}");
    }

    private async Task Real19Async(string language)
    {
        var tag = language == "zh-Hans" ? "real19_zh" : "real19_en";
        var profile = WriteProfile($"real19-{language}", language, 9);
        var (level, runtime, audio) = await BootAsync("1-9", profile);
        try
        {
            var reward = runtime.Definition.Reward ?? throw new InvalidOperationException("1-9 reward missing");
            Check(reward.EffectiveKind == "note" && reward.NoteId == "note1" &&
                reward.EffectiveDropTexture == "ZombieNoteSmall.png" && reward.EffectiveNoteTextTexture == "ZombieNote1.png",
                $"{tag}: real embedded 1-9 JSON is note1, drop=ZombieNoteSmall.png, ink=ZombieNote1.png");
            Check(reward.EffectiveNoteBackgroundTexture == "background1.jpg" &&
                reward.EffectiveNoteTextX == 131f && reward.EffectiveNoteTextY == 132f,
                $"{tag}: real 1-9 uses background1 and ink (131,132)");
            await VerifyAndOpenAsync(tag, level, runtime, audio, "FOUND_NOTE");
        }
        finally { await CloseAsync(level); }
    }

    private async Task SyntheticOtherLevelAsync()
    {
        var profile = WriteProfile("synthetic-14-zh", "zh-Hans", 4);
        var (level, runtime, audio) = await BootAsync("1-4", profile);
        try
        {
            var definition = Field<LevelDefinition>(level, "_definition")!;
            Check(definition.Id == "1-4" && definition.Reward?.EffectiveKind == "shovel",
                "synthetic: 1-4 starts as the non-note shovel reward before replacing it in memory");
            // Same schema fields a JSON reward block loads into; attached to a level that is not 1-9 and has no note asset
            // by its own id, so any rendering driven by level id/number would fail this scenario.
            definition.Reward = new LevelRewardDefinition
            {
                Kind = "note", NoteId = "synthetic-note-on-1-4", DropTexture = "ZombieNoteSmall.png",
                AwardTitleKey = "FOUND_NOTE", Fade = "black", AwardMusic = string.Empty,
                NoteBackgroundTexture = "background2.jpg",
                NoteBackgroundX = -700f, NoteBackgroundY = -300f, NoteBackgroundWidth = 2800f, NoteBackgroundHeight = 1200f,
                NotePaperTexture = "ZombieNote.png", NotePaperX = 80f, NotePaperY = 80f,
                NoteTextTexture = "ZombieNote2.png", NoteTextX = 133f, NoteTextY = 127f,
            };
            Check(ReferenceEquals(runtime.Definition.Reward, definition.Reward),
                "synthetic: runtime reads the same replaced Reward object");
            await VerifyAndOpenAsync("synthetic_14_zh", level, runtime, audio, "FOUND_NOTE");
        }
        finally { await CloseAsync(level); }
    }

    private async Task RunAsync()
    {
        try
        {
            await Real19Async("zh-Hans");
            await Real19Async("en");
            await SyntheticOtherLevelAsync();
            GD.Print($"R52 NOTE PROBE DONE checks={_checks} pass={_checks - _failures} fail={_failures} captures={_captures}");
            GetTree().Quit(_failures == 0 ? 0 : 1);
        }
        catch (Exception exception)
        {
            GD.PrintErr($"R52 NOTE PROBE FAILED: {exception}");
            GetTree().Quit(2);
        }
    }
}
