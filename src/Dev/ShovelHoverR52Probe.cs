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
using PVZGodotZP.Presentation.Actors;
using PVZGodotZP.Presentation.Reanim;
using PVZGodotZP.UI.Menus;

namespace PVZGodotZP.Dev;

/// <summary>
/// r52 shovel-hover acceptance probe. Boots the real LevelScene, plants through real cards,
/// moves the real OS pointer with Input.WarpMouse (no _demoPointer / no forcedMouse), clicks
/// through Godot's input pipeline, and verifies PlantActor mHighlighted state plus captured
/// framebuffer pixels. Covers planted plant types, Wall-nut cracked stages, eaten-flash
/// precedence, leaving/cancel, normal seed-preview isolation, and a second level.
/// Run:
///   Godot_v4.8-stable_mono_win64_console.exe --path . --resolution 800x600 --fixed-fps 60 --
///     --scene=res://src/Dev/ShovelHoverR52Probe.tscn --auto-chooser
///     --r52-out=work/shovelhover-r52/shots --r52-profiles=work/shovelhover-r52/profiles
/// </summary>
public partial class ShovelHoverR52Probe : Node
{
    private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    private static readonly Color OriginalHighlight = new(1f, 1f, 1f, 196f / 255f);
    private string _outDir = "work/shovelhover-r52/shots";
    private string _profileDir = "work/shovelhover-r52/profiles";
    private int _checks;
    private int _failures;
    private int _captures;

    private readonly record struct RegionDiff(int Pixels, int Changed, int Negative, int MinDelta, int MaxDelta, long SumDelta);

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
            if (raw.StartsWith("--r52-out=", StringComparison.Ordinal)) _outDir = raw["--r52-out=".Length..];
            else if (raw.StartsWith("--r52-profiles=", StringComparison.Ordinal)) _profileDir = raw["--r52-profiles=".Length..];
        }
        _outDir = _outDir.Replace('\\', '/');
        _profileDir = _profileDir.Replace('\\', '/');
        Directory.CreateDirectory(AbsolutePath(_outDir));
        Directory.CreateDirectory(AbsolutePath(_profileDir));
        GD.Print($"R52 HOVER PROBE ready out={_outDir} profiles={_profileDir}");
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
        if (condition) GD.Print($"R52 CHECK ok {message}");
        else { _failures++; GD.PrintErr($"R52 CHECK FAIL {message}"); }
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
        var guard = 0;
        while (runtime.Phase != LevelPhase.Battle && guard++ < 3600)
            await NextFrames(1);
        if (runtime.Phase != LevelPhase.Battle)
            throw new InvalidOperationException($"level {levelId} never reached Battle (phase={runtime.Phase})");
        Engine.TimeScale = 0.0;
        await NextFrames(2);
        GD.Print($"R52 BOOT level={levelId} phase={runtime.Phase} tick={runtime.BattleTick} " +
                 $"shovelEnabled={runtime.ShovelEnabled} unlocked={runtime.ShovelUnlocked} available={runtime.ShovelAvailable} " +
                 $"cards=[{string.Join(",", runtime.BattleCards.Select(c => c.SeedId))}]");
        return (level, runtime, audio);
    }

    private async Task CloseAsync(LevelScene level)
    {
        Engine.TimeScale = 1.0;
        GetTree().Paused = false;
        level.QueueFree();
        await NextFrames(2);
    }

    private async Task<Image> CaptureAsync(LevelScene level, string fileName)
    {
        await NextFrames(2);
        var image = GetViewport().GetTexture().GetImage()
                    ?? throw new InvalidOperationException("viewport image null");
        if (image.GetWidth() != 800 || image.GetHeight() != 600)
            image.Resize(800, 600, Image.Interpolation.Bilinear);
        var path = Path.Combine(AbsolutePath(_outDir), fileName);
        var error = image.SavePng(path);
        if (error != Error.Ok)
            throw new InvalidOperationException($"SavePng {error} {path}");
        _captures++;
        GD.Print($"R52 SHOT {fileName} path={path}");
        return image;
    }

    private Rect2 ShovelRect(LevelScene level) =>
        (Rect2)(Call(level, "ShovelButtonRect") ?? default(Rect2));

    private Rect2 CardRect(LevelScene level, int slot) =>
        (Rect2)(Call(level, "CardArtRect", slot) ?? default(Rect2));

    private bool ShovelHudVisible(LevelScene level) =>
        (bool)(Call(level, "IsShovelButtonVisible") ?? false);

    private static void SetSun(LevelRuntime runtime, int value) =>
        SetField(runtime, "_battleSun", value);

    private static void LegacyClick(LevelScene level, Vector2 pos, MouseButton button = MouseButton.Left)
    {
        level._GuiInput(new InputEventMouseButton { ButtonIndex = button, Pressed = true, Position = pos, GlobalPosition = pos });
    }

    private static List<PlantActor> GetPlants(LevelRuntime runtime)
    {
        if (runtime.Bridge is not ActorSceneBridge bridge)
            return new List<PlantActor>();
        var actors = typeof(ActorSceneBridge).GetField("_actors", Flags)?.GetValue(bridge) as Dictionary<long, Actor>;
        if (actors is null)
            return new List<PlantActor>();
        return actors.Values.OfType<PlantActor>().Where(a => GodotObject.IsInstanceValid(a)).ToList();
    }

    private static bool Near(float a, float b, float eps = 0.002f) => MathF.Abs(a - b) <= eps;

    private static bool IsWhiteHighlight(ReanimPlayer? player)
    {
        if (player is null)
            return false;
        var c = player.ExtraAdditiveColor;
        return player.HasExtraAdditivePass && Near(c.R, 1f) && Near(c.G, 1f) && Near(c.B, 1f) &&
               Near(c.A, OriginalHighlight.A);
    }

    private static bool AdditiveOff(ReanimPlayer? player)
    {
        if (player is null)
            return true;
        var c = player.ExtraAdditiveColor;
        return !player.HasExtraAdditivePass && c.R <= 0.0001f && c.G <= 0.0001f && c.B <= 0.0001f;
    }

    private bool AllLayersOff(PlantActor actor)
    {
        var sprite = actor.Sprite;
        if (sprite is null)
            return false;
        var blink = actor.BlinkLayer;
        return AdditiveOff(sprite.Body) && AdditiveOff(sprite.Head) && AdditiveOff(sprite.Companion) &&
               (blink is null || !GodotObject.IsInstanceValid(blink) || AdditiveOff(blink));
    }

    private string DescribeAdditive(PlantActor actor)
    {
        var sprite = actor.Sprite;
        var body = sprite?.Body;
        var head = sprite?.Head;
        var blink = actor.BlinkLayer;
        return $"actor={actor.State.ActorId.Value} handle={actor.Handle} flagged={actor.IsHighlighted} " +
               $"bodyPass={body?.HasExtraAdditivePass} bodyColor={body?.ExtraAdditiveColor} bodyLayers={body?.InlineAdditiveLayerCount} " +
               $"headPass={head?.HasExtraAdditivePass} headColor={head?.ExtraAdditiveColor} " +
               $"blinkPass={blink?.HasExtraAdditivePass} blinkColor={blink?.ExtraAdditiveColor}";
    }

    private void CheckHighlighted(string label, PlantActor actor)
    {
        var sprite = actor.Sprite;
        var body = sprite?.Body;
        var head = sprite?.Head;
        var companion = sprite?.Companion;
        var blink = actor.BlinkLayer;
        var ok = actor.IsHighlighted && IsWhiteHighlight(body);
        if (head is not null) ok &= IsWhiteHighlight(head);
        if (companion is not null) ok &= IsWhiteHighlight(companion);
        if (blink is not null && GodotObject.IsInstanceValid(blink)) ok &= IsWhiteHighlight(blink);
        ok &= body is not null && body.InlineAdditiveLayerCount > 0;
        Check(ok, $"{label}: Plant::mHighlighted + white additive Color(1,1,1,196/255) on every attached layer [{DescribeAdditive(actor)}]");
    }

    private void CheckNotHighlighted(string label, params PlantActor[] actors)
    {
        var ok = actors.All(a => !a.IsHighlighted && AllLayersOff(a));
        Check(ok, $"{label}: mHighlighted cleared and additive pass off [{string.Join(" | ", actors.Select(DescribeAdditive))}]");
    }

    private async Task<PlantActor> PlantFromCardAsync(LevelScene level, LevelRuntime runtime, string seedId, Vector2 point)
    {
        SetSun(runtime, 500);
        var slot = -1;
        for (var i = 0; i < runtime.BattleCards.Count; i++)
        {
            if (string.Equals(runtime.BattleCards[i].SeedId, seedId, StringComparison.OrdinalIgnoreCase))
            {
                slot = i;
                break;
            }
        }
        if (slot < 0) throw new InvalidOperationException($"seed {seedId} missing from battle cards");
        runtime.BattleCards[slot].CooldownTicks = 0;
        var before = GetPlants(runtime).Select(a => a.Handle).ToHashSet();
        var cardCenter = CardRect(level, slot).GetCenter();
        LegacyClick(level, cardCenter);
        if (runtime.SelectedCard != slot)
            throw new InvalidOperationException($"card click did not select {seedId} (slot={slot}, selected={runtime.SelectedCard}, rect={CardRect(level, slot)})");
        LegacyClick(level, point);
        await NextFrames(1);
        var planted = GetPlants(runtime).FirstOrDefault(a => !before.Contains(a.Handle));
        if (planted is null)
            throw new InvalidOperationException($"planting {seedId} at {point} did not create a PlantActor");
        planted.SyncVisualFrame();
        GD.Print($"R52 PLANT {seedId} handle={planted.Handle} actorId={planted.State.ActorId.Value} " +
                 $"x={planted.State.X:F1} y={planted.State.Y:F1} row={planted.State.Row} hp={planted.State.Health}");
        return planted;
    }

    private async Task<bool> PointAtAsync(LevelScene level, Vector2 point, string label)
    {
        Input.WarpMouse(point);
        var actual = Vector2.Zero;
        var ok = false;
        for (var i = 0; i < 24; i++)
        {
            await NextFrames(1);
            actual = level.GetLocalMousePosition();
            if (actual.DistanceTo(point) <= 1.5f)
            {
                ok = true;
                break;
            }
        }
        var viewport = level.GetViewport().GetMousePosition();
        GD.Print($"R52 REAL MOUSE {label} warped=({point.X:F1},{point.Y:F1}) local=({actual.X:F1},{actual.Y:F1}) " +
                 $"viewport=({viewport.X:F1},{viewport.Y:F1}) demoPointer={RawField(level, "_demoPointer") ?? "null"} ok={ok}");
        return ok;
    }

    private static MouseButtonMask MaskFor(MouseButton button) => button switch
    {
        MouseButton.Left => MouseButtonMask.Left,
        MouseButton.Right => MouseButtonMask.Right,
        MouseButton.Middle => MouseButtonMask.Middle,
        _ => (MouseButtonMask)0,
    };

    private static void SendMouseButton(Vector2 point, MouseButton button, bool pressed)
    {
        Input.ParseInputEvent(new InputEventMouseButton
        {
            Position = point,
            GlobalPosition = point,
            ButtonIndex = button,
            Pressed = pressed,
            ButtonMask = pressed ? MaskFor(button) : (MouseButtonMask)0,
        });
    }

    private static void SendKey(Key key)
    {
        Input.ParseInputEvent(new InputEventKey { Keycode = key, PhysicalKeycode = key, Pressed = true });
        Input.ParseInputEvent(new InputEventKey { Keycode = key, PhysicalKeycode = key, Pressed = false });
    }

    private async Task ClickRealAsync(LevelScene level, Vector2 point, MouseButton button, string label)
    {
        var reached = await PointAtAsync(level, point, label);
        Check(reached, $"{label}: real OS pointer reached target before click");
        SendMouseButton(point, button, true);
        await NextFrames(1);
        SendMouseButton(point, button, false);
        await NextFrames(2);
    }

    private static (int R, int G, int B) To8(Color c) =>
        ((int)MathF.Round(c.R * 255f), (int)MathF.Round(c.G * 255f), (int)MathF.Round(c.B * 255f));

    private static RegionDiff CompareRegion(Image before, Image after, Rect2I region)
    {
        var x0 = Math.Clamp(region.Position.X, 0, Math.Min(before.GetWidth(), after.GetWidth()));
        var y0 = Math.Clamp(region.Position.Y, 0, Math.Min(before.GetHeight(), after.GetHeight()));
        var x1 = Math.Clamp(region.Position.X + region.Size.X, 0, Math.Min(before.GetWidth(), after.GetWidth()));
        var y1 = Math.Clamp(region.Position.Y + region.Size.Y, 0, Math.Min(before.GetHeight(), after.GetHeight()));
        var pixels = 0; var changed = 0; var negative = 0;
        var minDelta = int.MaxValue; var maxDelta = int.MinValue; long sumDelta = 0;
        for (var y = y0; y < y1; y++)
        {
            for (var x = x0; x < x1; x++)
            {
                var (br, bg, bb) = To8(before.GetPixel(x, y));
                var (ar, ag, ab) = To8(after.GetPixel(x, y));
                var delta = (ar - br) + (ag - bg) + (ab - bb);
                pixels++;
                if (ar != br || ag != bg || ab != bb) changed++;
                if (delta < 0) negative++;
                minDelta = Math.Min(minDelta, delta);
                maxDelta = Math.Max(maxDelta, delta);
                sumDelta += delta;
            }
        }
        if (pixels == 0) minDelta = maxDelta = 0;
        return new RegionDiff(pixels, changed, negative, minDelta, maxDelta, sumDelta);
    }

    private void CheckBrightened(string label, Image baseline, Image highlighted, Rect2I region,
        int minChanged, int minMaxDelta, long minSumDelta)
    {
        var d = CompareRegion(baseline, highlighted, region);
        GD.Print($"R52 PIXEL {label} region={region} pixels={d.Pixels} changed={d.Changed} negative={d.Negative} " +
                 $"minDelta={d.MinDelta} maxDelta={d.MaxDelta} sumDelta={d.SumDelta}");
        Check(d.Pixels > 0 && d.Changed >= minChanged && d.Negative == 0 && d.MinDelta >= 0 &&
              d.MaxDelta >= minMaxDelta && d.SumDelta >= minSumDelta,
            $"{label}: white additive brightens plant pixels only in expeced region (changed={d.Changed}, maxDelta={d.MaxDelta}, sumDelta={d.SumDelta})");
    }

    private void CheckIdentical(string label, Image baseline, Image after, Rect2I region)
    {
        var d = CompareRegion(baseline, after, region);
        GD.Print($"R52 PIXEL {label} region={region} pixels={d.Pixels} changed={d.Changed} minDelta={d.MinDelta} maxDelta={d.MaxDelta} sumDelta={d.SumDelta}");
        Check(d.Pixels > 0 && d.Changed == 0, $"{label}: pixels identical to unhighlighted baseline in {region} (changed={d.Changed})");
    }

    private static string? FaceOverride(PlantActor actor) =>
        actor.Sprite?.Body?.TrackImageOverrides.TryGetValue("anim_face", out var symbol) == true ? symbol : null;

    private async Task RunAsync()
    {
        try
        {
            GetWindow().GrabFocus();
            await NextFrames(2);
            GD.Print($"R52 WINDOW title={GetWindow().Title} size={GetWindow().Size} pos={GetWindow().Position} focus={GetWindow().HasFocus()}");
            await ScenarioMainLevelAsync();
            await ScenarioSecondLevelAsync();
            GD.Print($"R52 HOVER PROBE DONE checks={_checks} pass={_checks - _failures} fail={_failures} captures={_captures}");
            GetTree().Quit(_failures == 0 ? 0 : 1);
        }
        catch (Exception exception)
        {
            GD.PrintErr($"R52 HOVER PROBE FAILED: {exception}");
            GetTree().Quit(2);
        }
    }

    private async Task ScenarioMainLevelAsync()
    {
        GD.Print("R52 PHASE main-level-1-6");
        var profile = WriteProfile("r52-main-en", "en", 5, "SUNFLOWER", "WALL_NUT", "SHOVEL");
        var (level, runtime, audio) = await BootAsync("1-6", profile);
        Check(runtime.Phase == LevelPhase.Battle && runtime.ShovelAvailable && ShovelHudVisible(level),
            "main: 1-6 Battle with generic HUD shovel available from data switch + profile token");
        Check(ReferenceEquals(RawField(level, "_demoPointer"), null),
            "main: _demoPointer is null (all hover evidence below uses the real OS pointer)");

        var peashooter = await PlantFromCardAsync(level, runtime, "PEASHOOTER", new Vector2(240f, 330f));
        var wallnut = await PlantFromCardAsync(level, runtime, "WALL_NUT", new Vector2(400f, 230f));
        var sunflower = await PlantFromCardAsync(level, runtime, "SUNFLOWER", new Vector2(480f, 430f));
        Check(GetPlants(runtime).Count == 3 && GetPlants(runtime).All(AllLayersOff),
            "main: three planted plant actors spawn with no additive highlight");

        var empty = new Vector2(600f, 330f);
        var baselinePoint = new Vector2(700f, 500f);
        await PointAtAsync(level, baselinePoint, "baseline");
        var baseline = await CaptureAsync(level, "01_1-6_planted_baseline.png");

        var shovelRect = ShovelRect(level);
        var shovelCenter = shovelRect.GetCenter();
        GD.Print($"R52 HUD shovelRect={shovelRect} center={shovelCenter}");
        await ClickRealAsync(level, shovelCenter, MouseButton.Left, "pickup-shovel");
        Check(runtime.ShovelSelected, $"main: real left click at real pointer on HUD shovel rect {shovelRect} selects shovel (FOLEY_SHOVEL state)");
        var cueAfterPickup = audio.CueLog.Count(c => c == "shovel");
        Check(cueAfterPickup == 1, $"main: pickup played exactly one shovel cue (count={cueAfterPickup})");

        var peaPoint = new Vector2(275f, 375f);
        var peaRegion = new Rect2I(190, 280, 65, 100);
        var wallRegion = new Rect2I(325, 165, 90, 120);
        var sunRegion = new Rect2I(415, 360, 80, 110);
        var wallFullRegion = new Rect2I(330, 160, 120, 130);

        // --- hover planted Peashooter with the real pointer ---
        var reached = await PointAtAsync(level, peaPoint, "hover-peashooter");
        Check(reached, "hover-pea: real OS pointer moved into the Peashooter cell and GetLocalMousePosition matches");
        await NextFrames(1);
        Check(runtime.ShovelSelected && level.GetLocalMousePosition().DistanceTo(peaPoint) <= 1.5f,
            $"hover-pea: shovel held while real pointer at ({peaPoint.X:F0},{peaPoint.Y:F0})");
        Check((int)(RawField(level, "_shovelHoverHandle") ?? 0) == (int)peashooter.Handle,
            $"hover-pea: scene tracks Peashooter handle {peashooter.Handle}");
        CheckHighlighted("hover-pea", peashooter);
        Check(!wallnut.IsHighlighted && !sunflower.IsHighlighted && AllLayersOff(wallnut) && AllLayersOff(sunflower),
            "hover-pea: neighboring planted plants stay unhighlighted");
        var peaHover = await CaptureAsync(level, "02_1-6_hover_peashooter_highlight.png");
        CheckBrightened("hover-pea", baseline, peaHover, peaRegion, 200, 20, 10000);
        CheckIdentical("hover-pea neighbor wallnut", baseline, peaHover, wallFullRegion);
        CheckIdentical("hover-pea neighbor sunflower", baseline, peaHover, sunRegion);

        // --- leave the plant with the real pointer: clear ---
        await PointAtAsync(level, empty, "leave-to-empty");
        await NextFrames(1);
        Check((int)(RawField(level, "_shovelHoverHandle") ?? -1) == 0,
            "leave: hover handle reset to 0 after moving off plant");
        CheckNotHighlighted("leave", peashooter, wallnut, sunflower);
        var afterLeave = await CaptureAsync(level, "03_1-6_left_plant_no_highlight.png");
        CheckIdentical("leave", baseline, afterLeave, peaRegion);

        // --- right-click cancel while highlighted (real pointer back over the plant) ---
        await PointAtAsync(level, peaPoint, "rehover-before-right-cancel");
        await NextFrames(1);
        CheckHighlighted("rehover", peashooter);
        await ClickRealAsync(level, peaPoint, MouseButton.Right, "right-cancel");
        Check(!runtime.ShovelSelected, "right-cancel: real right click cancels selected shovel");
        CheckNotHighlighted("right-cancel", peashooter, wallnut, sunflower);
        var afterRight = await CaptureAsync(level, "04_1-6_right_cancel_no_highlight.png");
        CheckIdentical("right-cancel", baseline, afterRight, peaRegion);
        var cursorSprite = Field<Sprite2D>(level, "_shovelCursorSprite");
        Check(cursorSprite is not null && !cursorSprite.Visible, "right-cancel: shovel cursor sprite hidden");

        // --- ESC cancel while highlighted ---
        await ClickRealAsync(level, shovelCenter, MouseButton.Left, "repick-before-esc");
        Check(runtime.ShovelSelected, "esc-prep: shovel selected again");
        await PointAtAsync(level, peaPoint, "hover-before-esc");
        await NextFrames(1);
        CheckHighlighted("esc-before", peashooter);
        SendKey(Key.Escape);
        await NextFrames(2);
        Check(!runtime.ShovelSelected && !(bool)(RawField(level, "_paused") ?? true),
            "esc-cancel: real Escape key clears shovel without pausing/opening menu");
        CheckNotHighlighted("esc-cancel", peashooter, wallnut, sunflower);

        // --- original precedence: mHighlighted wins over eaten-flash gray; clearing falls back to gray ---
        await ClickRealAsync(level, shovelCenter, MouseButton.Left, "repick-before-flash");
        Check(runtime.ShovelSelected, "flash-prep: shovel selected");
        await PointAtAsync(level, peaPoint, "hover-before-flash");
        await NextFrames(1);
        CheckHighlighted("flash-before", peashooter);
        peashooter.State.EatenFlashCountdown = 25;
        peashooter.SyncVisualFrame();
        CheckHighlighted("flash+highlight precedence", peashooter);
        Check(peaHover.GetWidth() == 800, "flash-prep: captured image width is 800");
        await PointAtAsync(level, empty, "leave-while-eaten-flash");
        await NextFrames(1);
        var flashBody = peashooter.Sprite?.Body;
        var fc = flashBody?.ExtraAdditiveColor ?? Colors.Black;
        var expectedGray = 75f / 255f;
        GD.Print($"R52 FLASH fallback color={fc} strength={flashBody?.ExtraAdditiveStrength:F5} pass={flashBody?.HasExtraAdditivePass}");
        Check(!peashooter.IsHighlighted && flashBody is not null && flashBody.HasExtraAdditivePass &&
              Near(fc.R, expectedGray, 0.003f) && Near(fc.G, expectedGray, 0.003f) && Near(fc.B, expectedGray, 0.003f),
            "flash fallback: after leaving highlighted plant with EatenFlashCountdown=25, additive is gray 75/255 like original eaten flash");
        peashooter.State.EatenFlashCountdown = 0;
        peashooter.SyncVisualFrame();
        Check(AllLayersOff(peashooter), "flash cleanup: countdown 0 leaves additive fully off");

        // --- second planted type with health-stage image overrides (Wall-nut full -> cracked1 -> cracked2) ---
        var wallPoint = new Vector2(436f, 276f);
        await PointAtAsync(level, wallPoint, "hover-wallnut-full");
        await NextFrames(1);
        Check((int)(RawField(level, "_shovelHoverHandle") ?? 0) == (int)wallnut.Handle,
            "wallnut-full: scene retargeted hover handle from Peashooter to Wallnut");
        CheckHighlighted("wallnut-full", wallnut);
        Check(!peashooter.IsHighlighted && !sunflower.IsHighlighted && AllLayersOff(peashooter) && AllLayersOff(sunflower),
            "wallnut-full: previous Peashooter and neighbor Sunflower are clear (exclusive target)");
        Check(FaceOverride(wallnut) is null, "wallnut-full: no health-stage image override yet");
        var wallFullShot = await CaptureAsync(level, "06_1-6_hover_wallnut_full.png");

        wallnut.ApplyDamage(1500);
        wallnut.SyncVisualFrame();
        var cracked1 = FaceOverride(wallnut);
        GD.Print($"R52 STAGE wallnut hp={wallnut.State.Health} override={cracked1} highlighted={wallnut.IsHighlighted} " +
                 $"bodyColor={wallnut.Sprite?.Body?.ExtraAdditiveColor} pass={wallnut.Sprite?.Body?.HasExtraAdditivePass}");
        Check(wallnut.State.IsAlive && wallnut.State.Health == 2500 && cracked1 is not null &&
              cracked1.Contains("CRACKED1", StringComparison.OrdinalIgnoreCase),
            $"wallnut-cracked1: health 2500 selects CRACKED1 anim_face override (actual {cracked1 ?? "none"})");
        CheckHighlighted("wallnut-cracked1", wallnut);
        var wallCracked1Shot = await CaptureAsync(level, "07_1-6_hover_wallnut_cracked1.png");

        wallnut.ApplyDamage(1400);
        wallnut.SyncVisualFrame();
        var cracked2 = FaceOverride(wallnut);
        GD.Print($"R52 STAGE wallnut hp={wallnut.State.Health} override={cracked2} highlighted={wallnut.IsHighlighted} " +
                 $"bodyColor={wallnut.Sprite?.Body?.ExtraAdditiveColor} pass={wallnut.Sprite?.Body?.HasExtraAdditivePass}");
        Check(wallnut.State.IsAlive && wallnut.State.Health == 1100 && cracked2 is not null &&
              cracked2.Contains("CRACKED2", StringComparison.OrdinalIgnoreCase),
            $"wallnut-cracked2: health 1100 selects CRACKED2 anim_face override (actual {cracked2 ?? "none"})");
        CheckHighlighted("wallnut-cracked2", wallnut);
        var wallCracked2Shot = await CaptureAsync(level, "08_1-6_hover_wallnut_cracked2.png");
        Check(CompareRegion(wallFullShot, wallCracked2Shot, wallRegion).Changed > 100,
            "wallnut stages: CRACKED2 framebuffer differs from full-health art while highlighted");

        await ClickRealAsync(level, wallPoint, MouseButton.Right, "right-cancel-cracked2");
        Check(!runtime.ShovelSelected, "wallnut-cracked2 cancel: right click clears shovel");
        CheckNotHighlighted("wallnut-cracked2 cancel", peashooter, wallnut, sunflower);
        Check(FaceOverride(wallnut) is not null && FaceOverride(wallnut)!.Contains("CRACKED2", StringComparison.OrdinalIgnoreCase),
            "wallnut-cracked2 cancel: clearing highlight leaves the health-stage image override intact");
        var wallCracked2NoHighlight = await CaptureAsync(level, "09_1-6_wallnut_cracked2_no_highlight.png");
        CheckBrightened("wallnut-cracked2 additive", wallCracked2NoHighlight, wallCracked2Shot, wallRegion, 150, 15, 5000);

        // --- third planted type: Sunflower (single body with many tracks) ---
        await ClickRealAsync(level, shovelCenter, MouseButton.Left, "repick-before-sunflower");
        Check(runtime.ShovelSelected, "sunflower-prep: shovel selected");
        var sunPoint = new Vector2(516f, 476f);
        await PointAtAsync(level, sunPoint, "hover-sunflower");
        await NextFrames(1);
        CheckHighlighted("hover-sunflower", sunflower);
        Check(!peashooter.IsHighlighted && !wallnut.IsHighlighted && AllLayersOff(peashooter) && AllLayersOff(wallnut),
            "hover-sunflower: other planted plants stay off");
        var sunHoverShot = await CaptureAsync(level, "10_1-6_hover_sunflower_highlight.png");
        CheckBrightened("hover-sunflower", baseline, sunHoverShot, sunRegion, 150, 15, 5000);

        // --- pause gate: pausing with a held shovel clears hover highlight, resuming at same plant reapplies ---
        Call(level, "SetPaused", true, true);
        await NextFrames(2);
        Check((bool)(RawField(level, "_paused") ?? false) && !sunflower.IsHighlighted && AllLayersOff(sunflower),
            "pause: opening pause dialog clears the hover highlight and additive pass while PlantActor processes are paused");
        Call(level, "SetPaused", false, false);
        await NextFrames(3);
        Check(!(bool)(RawField(level, "_paused") ?? true) && sunflower.IsHighlighted,
            "resume: still-held shovel + unchanged pointer re-applies hover highlight");
        await ClickRealAsync(level, sunPoint, MouseButton.Right, "cancel-before-preview");
        Check(!runtime.ShovelSelected, "preview-prep: shovel canceled");
        CheckNotHighlighted("preview-prep", peashooter, wallnut, sunflower);
        await PointAtAsync(level, baselinePoint, "preview-baseline-pointer");

        // --- normal seed card preview path must not set Plant::mHighlighted or additive flash ---
        SetSun(runtime, 500);
        var peaSlot = -1;
        for (var i = 0; i < runtime.BattleCards.Count; i++)
            if (string.Equals(runtime.BattleCards[i].SeedId, "PEASHOOTER", StringComparison.OrdinalIgnoreCase)) { peaSlot = i; break; }
        runtime.BattleCards[peaSlot].CooldownTicks = 0;
        var cardCenter2 = CardRect(level, peaSlot).GetCenter();
        await ClickRealAsync(level, cardCenter2, MouseButton.Left, "select-seed-card");
        Check(runtime.SelectedCard == peaSlot && !runtime.ShovelSelected,
            $"seed-preview: real pointer click on Peashooter card selects seed slot {peaSlot} (no shovel)");
        var validPlantPoint = new Vector2(320f, 430f); // cell col3,row3, no plant there
        await PointAtAsync(level, validPlantPoint, "seed-preview-valid-cell");
        await NextFrames(1);
        var ghost = Field<LevelPlantPoseView>(level, "_plantCursorGhost");
        var gridPreview = Field<LevelPlantPoseView>(level, "_plantGridPreview");
        Check(ghost is not null && ghost.Visible && gridPreview is not null && gridPreview.Visible,
            "seed-preview: normal cursor ghost + valid-grid translucent plant preview remain visible");
        Check((int)(RawField(level, "_shovelHoverHandle") ?? -1) == 0 &&
              GetPlants(runtime).All(a => !a.IsHighlighted && AllLayersOff(a)),
            "seed-preview: normal seed preview performs no shovel mHighlighted/additive on any planted plant");
        var seedPreviewShot = await CaptureAsync(level, "11_1-6_normal_seed_preview.png");
        await PointAtAsync(level, peaPoint, "seed-preview-over-planted-cell");
        await NextFrames(1);
        Check(runtime.SelectedCard == peaSlot && ghost is not null && ghost.Visible && gridPreview is not null && !gridPreview.Visible,
            "seed-preview-over-plant: cursor ghost stays visible; occupied-cell grid preview hidden (planting rule untouched)");
        Check(GetPlants(runtime).All(a => !a.IsHighlighted && AllLayersOff(a)),
            "seed-preview-over-plant: hovering an already planted cell with a seed card highlights nothing");
        var seedOverPlantShot = await CaptureAsync(level, "12_1-6_seed_cursor_over_plant_no_highlight.png");
        SendKey(Key.Escape);
        await NextFrames(2);
        Check(runtime.SelectedCard == -1 && !runtime.ShovelSelected && !(bool)(RawField(level, "_paused") ?? true),
            "seed-preview: real Escape cancels seed cursor without pausing");
        await CloseAsync(level);
    }

    private async Task ScenarioSecondLevelAsync()
    {
        GD.Print("R52 PHASE second-level-1-2");
        var profile = WriteProfile("r52-second-en", "en", 2, "SUNFLOWER", "SHOVEL");
        var (level, runtime, _) = await BootAsync("1-2", profile);
        Check(runtime.Phase == LevelPhase.Battle && runtime.ShovelAvailable && ShovelHudVisible(level),
            "second-level: 1-2 Battle with shovel available (no level-id branch in highlight code)");
        var peashooter = await PlantFromCardAsync(level, runtime, "PEASHOOTER", new Vector2(240f, 330f));
        Check(GetPlants(runtime).Count == 1, "second-level: planted one Peashooter through card input");
        var empty = new Vector2(700f, 500f);
        await PointAtAsync(level, empty, "1-2-baseline");
        var baseline = await CaptureAsync(level, "13_1-2_planted_baseline.png");
        var shovelCenter = ShovelRect(level).GetCenter();
        await ClickRealAsync(level, shovelCenter, MouseButton.Left, "1-2-pick-shovel");
        Check(runtime.ShovelSelected, "second-level: real click selects shovel HUD button");
        var hoverPoint = new Vector2(275f, 375f);
        await PointAtAsync(level, hoverPoint, "1-2-hover-peashooter");
        await NextFrames(1);
        CheckHighlighted("1-2-hover", peashooter);
        var hoverShot = await CaptureAsync(level, "14_1-2_hover_peashooter_highlight.png");
        var region = new Rect2I(190, 280, 65, 100);
        CheckBrightened("1-2-hover", baseline, hoverShot, region, 200, 20, 10000);
        await ClickRealAsync(level, hoverPoint, MouseButton.Right, "1-2-right-cancel");
        Check(!runtime.ShovelSelected, "second-level: right click cancels shovel");
        CheckNotHighlighted("1-2-cancel", peashooter);
        var cancelShot = await CaptureAsync(level, "15_1-2_right_cancel_no_highlight.png");
        CheckIdentical("1-2-cancel", baseline, cancelShot, region);
        await CloseAsync(level);
    }
}
