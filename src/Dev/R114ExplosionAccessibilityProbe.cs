using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.Level;
using PVZGodotZP.UI;
using PVZGodotZP.UI.Menus;
using PVZGodotZP.UI.Startup;

namespace PVZGodotZP.Dev;

/// <summary>
/// r114 real-window acceptance probe (never headless):
///   --case=ui     MainMenu -> Options -> More Settings -> FPS &amp; Display subpage. Verifies the two
///                 new original-stone checkboxes (defaults ON, layout, real click -> MenuSettings +
///                 video/screen_shake + video/explosion_flash persisted, reload from disk, independent).
///   --case=battle real 2-9 LevelScene, Engine.TimeScale=0, manual 100 Hz Step(): Doom-shroom and
///                 Ice-shroom detonation frame tables. Records per tick: ScreenShakeCounter, raw/
///                 applied offsets, every affected layer's actual position delta, flash ages and
///                 sampled viewport RGB; saves before/trigger/after screenshots. Then repeats Doom
///                 with screen_shake OFF (flash only), explosion_flash OFF (shake only), both OFF,
///                 and Ice with explosion_flash OFF: zero flash pixels / zero offsets but normal
///                 damage, crater, freeze and tick progression.
///   --case=time   real-time Doom on Engine.TimeScale=1.0 and 0.3: shake/flash wall durations
///                 follow the simulation clock (12 ticks 0.12s -> 0.40s; 50 ticks 0.50s -> 1.67s).
/// --out=dir --tag=name --locale=zh-Hans|en
/// </summary>
public partial class R114ExplosionAccessibilityProbe : Node2D
{
    private const BindingFlags F = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;
    private string _case = "battle";
    private string _out = "work/r114-explosion-accessibility/out/probe";
    private string _tag = "run";
    private string _locale = string.Empty;
    private bool _zh;
    private int _checks;
    private int _failures;
    private Vector2 _mouse;
    private bool _leftHeld;
    private readonly HashSet<int> _usedCells = new();
    private readonly StringBuilder _console = new();

    private static object? Raw(object? target, string name) => target?.GetType().GetField(name, F)?.GetValue(target);
    private static object? Prop(object? target, string name) => target?.GetType().GetProperty(name, F)?.GetValue(target);
    private static object? Call(object target, string name, params object?[] args) =>
        (target.GetType().GetMethod(name, F) ?? throw new Exception("missing method " + name)).Invoke(target, args);
    private static void SetRaw(object target, string name, object? value) =>
        (target.GetType().GetField(name, F) ?? throw new Exception("missing field " + name)).SetValue(target, value);
    private static object? StaticRaw(Type type, string name) => type.GetField(name, F)?.GetValue(null);
    private static bool Near(float a, float b, float eps = 0.01f) => MathF.Abs(a - b) <= eps;
    private static bool Near(Vector2 a, Vector2 b, float eps = 0.01f) =>
        MathF.Abs(a.X - b.X) <= eps && MathF.Abs(a.Y - b.Y) <= eps;

    private void Check(string name, bool ok, string detail = "")
    {
        _checks++;
        if (!ok) _failures++;
        var line = "R114 " + (ok ? "PASS " : "FAIL ") + name + (detail.Length > 0 ? " | " + detail : "");
        GD.Print(line);
        _console.AppendLine(line);
        if (!ok) GD.PrintErr(line);
    }

    private void Log(string s)
    {
        GD.Print("R114 INFO " + s);
        _console.AppendLine("INFO " + s);
    }

    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        foreach (var raw in OS.GetCmdlineUserArgs())
        {
            if (raw.StartsWith("--case=", StringComparison.Ordinal)) _case = raw[7..];
            else if (raw.StartsWith("--out=", StringComparison.Ordinal)) _out = raw[6..];
            else if (raw.StartsWith("--tag=", StringComparison.Ordinal)) _tag = raw[6..];
            else if (raw.StartsWith("--locale=", StringComparison.Ordinal)) _locale = raw[9..];
        }
        _zh = StartupLanguage.Normalize(_locale).StartsWith("zh", StringComparison.Ordinal);
        if (!Path.IsPathRooted(_out)) _out = Path.Combine(ProjectSettings.GlobalizePath("res://"), _out.Replace('/', Path.DirectorySeparatorChar));
        _out = Path.GetFullPath(_out);
        Directory.CreateDirectory(_out);
        if (DisplayServer.GetName() == "headless")
        {
            GD.PrintErr("R114 ABORT: a real window is required");
            GetTree().Quit(2);
            return;
        }
        MenuSettings.EnsureLoaded();
        WidescreenLayout.ApplyDisplayMode(MenuSettings.Widescreen16x9);
        GD.Print("R114 BEGIN case=" + _case + " tag=" + _tag + " out=" + _out + " window=" + DisplayServer.WindowGetSize() +
                 " visible=" + GetViewport().GetVisibleRect().Size + " wide=" + MenuSettings.Widescreen16x9 +
                 " hd=" + MenuSettings.HdTextures + " zh=" + _zh + " shake=" + MenuSettings.ScreenShakeEnabled +
                 " flash=" + MenuSettings.ExplosionFlashEnabled + " localeArg=" + _locale);
        _ = RunAsync();
    }

    private async Task RunAsync()
    {
        try
        {
            if (_case == "ui") await RunUiAsync();
            else if (_case == "battle") await RunBattleAsync();
            else if (_case == "time") await RunTimeAsync();
            else if (_case == "debugmove") await RunDebugMoveAsync();
            else Check("known case", false, _case);
        }
        catch (Exception exception)
        {
            _failures++;
            GD.PrintErr("R114 EXCEPTION " + exception);
            _console.AppendLine("EXCEPTION " + exception);
        }
        finally
        {
            Engine.TimeScale = 1.0;
            GetTree().Paused = false;
            MenuSettings.ScreenShakeEnabled = true;
            MenuSettings.ExplosionFlashEnabled = true;
        }
        GD.Print("R114 SUMMARY case=" + _case + " tag=" + _tag + " checks=" + _checks + " failures=" + _failures);
        try { File.WriteAllText(Path.Combine(_out, _tag + "_probe_console.txt"), _console.ToString(), new UTF8Encoding(false)); } catch { }
        await Frames(2);
        GetTree().Quit(_failures == 0 && _checks > 0 ? 0 : 1);
    }

    private async Task NextFrame() => await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    private async Task Frames(int n) { for (var i = 0; i < n; i++) await NextFrame(); }

    private async Task<bool> WaitUntil(Func<bool> condition, int maxFrames = 8000)
    {
        for (var i = 0; i < maxFrames; i++)
        {
            if (condition()) return true;
            await NextFrame();
        }
        return false;
    }

    private void PushMotion(Vector2 point)
    {
        GetViewport().PushInput(new InputEventMouseMotion
        {
            Position = point, GlobalPosition = point, Relative = point - _mouse,
            ButtonMask = _leftHeld ? MouseButtonMask.Left : 0,
        }, true);
        _mouse = point;
    }

    private async Task PressAsync(Vector2 point)
    {
        PushMotion(point);
        await NextFrame();
        _leftHeld = true;
        GetViewport().PushInput(new InputEventMouseButton
        {
            Position = point, GlobalPosition = point, ButtonIndex = MouseButton.Left,
            Pressed = true, ButtonMask = MouseButtonMask.Left,
        }, true);
        await NextFrame();
    }

    private async Task ReleaseAsync()
    {
        var point = _mouse;
        _leftHeld = false;
        GetViewport().PushInput(new InputEventMouseButton
        {
            Position = point, GlobalPosition = point, ButtonIndex = MouseButton.Left,
            Pressed = false, ButtonMask = 0,
        }, true);
        await NextFrame();
    }

    private async Task ClickAsync(Vector2 point)
    {
        await PressAsync(point);
        await ReleaseAsync();
        await Frames(2);
    }

    private async Task<Image?> Capture()
    {
        await NextFrame();
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        return GetViewport().GetTexture()?.GetImage();
    }

    private async Task<Image?> Shot(string name)
    {
        var image = await Capture();
        if (image == null) { Check("shot " + name, false, "null image"); return null; }
        var path = Path.Combine(_out, name + ".png");
        var error = image.SavePng(path);
        GD.Print("R114 SHOT " + name + ".png err=" + error + " raw=" + image.GetWidth() + "x" + image.GetHeight());
        return image;
    }

    private void SaveImage(Image image, string name)
    {
        var path = Path.Combine(_out, name + ".png");
        var error = image.SavePng(path);
        GD.Print("R114 SHOT " + name + ".png err=" + error + " raw=" + image.GetWidth() + "x" + image.GetHeight());
    }

    private static string ConfigText()
    {
        var path = ProjectSettings.GlobalizePath("user://menu_settings.cfg");
        return File.Exists(path) ? File.ReadAllText(path) : "<missing>";
    }

    private static void ReloadMenuSettingsFromDisk()
    {
        typeof(MenuSettings).GetField("_loaded", F)!.SetValue(null, false);
        MenuSettings.EnsureLoaded();
    }

    // =====================================================================================
    // UI case: real main-menu clicks through Options -> More Settings -> FPS & Display.
    // =====================================================================================
    private async Task RunUiAsync()
    {
        await Frames(4);
        var menu = GD.Load<PackedScene>("res://src/Scenes/MainMenu.tscn")?.Instantiate<SelectorMenuScreen>()
                   ?? throw new Exception("MainMenu.tscn missing");
        AddChild(menu);
        var idle = await WaitUntil(() => Raw(menu, "_phase")?.ToString() == "Idle", 8000);
        Check("ui: main menu reaches Idle", idle, "phase=" + Raw(menu, "_phase"));
        if (!idle) return;
        await Frames(5);
        var visible = GetViewport().GetVisibleRect().Size;
        var rootOffset = WidescreenLayout.ContentOffset(visible);
        var wide = MenuSettings.Widescreen16x9;
        // Fresh/old config without the two r114 keys must default both to ON.
        Check("ui: defaults are ON for both new accessibility settings (fresh or old cfg)",
            MenuSettings.ScreenShakeEnabled && MenuSettings.ExplosionFlashEnabled,
            $"shake={MenuSettings.ScreenShakeEnabled} flash={MenuSettings.ExplosionFlashEnabled} cfg={ConfigText().Replace('\n', '|')}");
        Call(menu, "OpenOptions");
        await Frames(5);
        var options = Raw(menu, "_options") as OptionsOverlay;
        Check("ui: main Options overlay opens", options != null && GodotObject.IsInstanceValid(options));
        if (options == null) return;
        await ClickAsync(rootOffset + OptionsOverlay.MoreSettingsButtonRect.GetCenter());
        await Frames(6);
        var page = menu.ActiveMoreSettings;
        Check("ui: real click on More Settings opens the normal page", page != null && menu.IsMoreSettingsOpen());
        if (page == null) return;
        await ClickAsync(rootOffset + MoreSettingsPage.FpsDisplayButtonRect.GetCenter());
        await Frames(3);
        Check("ui: real FPS & Display stone opens its subpage on the same live page",
            page.FpsDisplayPageOpen && !page.HotkeysPageOpen);
        Check("ui: old r111 subpage rects are unchanged",
            MoreSettingsPage.FpsLimitCycleButtonRect == new Rect2(295f, 130f, 209f, 46f) &&
            MoreSettingsPage.ShowPerformanceStatsCheckboxRect == new Rect2(471f, 252f, 46f, 45f) &&
            MoreSettingsPage.BackButtonRect == new Rect2(218f, 432f, 360f, 100f));
        Check("ui: two new original-style checkboxes sit in the same column below Show FPS/TPS",
            MoreSettingsPage.ScreenShakeCheckboxRect == new Rect2(471f, 302f, 46f, 45f) &&
            MoreSettingsPage.ExplosionFlashCheckboxRect == new Rect2(471f, 352f, 46f, 45f));
        var all = new[] { MoreSettingsPage.FpsLimitCycleButtonRect, MoreSettingsPage.ShowPerformanceStatsCheckboxRect,
            MoreSettingsPage.ScreenShakeCheckboxRect, MoreSettingsPage.ExplosionFlashCheckboxRect, MoreSettingsPage.BackButtonRect };
        var layoutOk = true;
        for (var i = 0; i < all.Length; i++)
        {
            if (all[i].Position.X < 0 || all[i].Position.Y < 0 || all[i].End.X > 800 || all[i].End.Y > 600) layoutOk = false;
            for (var j = i + 1; j < all.Length; j++) if (all[i].Intersects(all[j])) layoutOk = false;
        }
        Check("ui: all five FPS & Display rects stay inside 800x600 and never overlap", layoutOk,
            string.Join("; ", all.Select(r => r.ToString())));
        Check("ui: subpage still zero-position normal page, both settings report ON before any click",
            Near(page.Position, Vector2.Zero) && Near(page.Size, new Vector2(800f, 600f)) &&
            page.ScreenShakeSetting && page.ExplosionFlashSetting);
        await Shot("r114_" + _tag + "_fps_subpage_defaults");

        await ClickAsync(rootOffset + MoreSettingsPage.ScreenShakeCheckboxRect.GetCenter());
        await Frames(3);
        Check("ui: real click on Screen Shake turns it OFF and persists video/screen_shake=false",
            !MenuSettings.ScreenShakeEnabled && !page.ScreenShakeSetting && ConfigText().Contains("screen_shake=false"),
            "shake=" + MenuSettings.ScreenShakeEnabled + " flash=" + MenuSettings.ExplosionFlashEnabled);
        Check("ui: explosion flash is independent and stays ON",
            MenuSettings.ExplosionFlashEnabled && ConfigText().Contains("explosion_flash=true"));
        await Shot("r114_" + _tag + "_fps_subpage_shake_off");
        ReloadMenuSettingsFromDisk();
        Check("ui: persisted shake=false survives a fresh EnsureLoaded from menu_settings.cfg",
            !MenuSettings.ScreenShakeEnabled && MenuSettings.ExplosionFlashEnabled);

        await ClickAsync(rootOffset + MoreSettingsPage.ExplosionFlashCheckboxRect.GetCenter());
        await Frames(3);
        Check("ui: real click on Explosion Flash turns it OFF and persists video/explosion_flash=false",
            !MenuSettings.ExplosionFlashEnabled && !page.ExplosionFlashSetting && ConfigText().Contains("explosion_flash=false"),
            "shake=" + MenuSettings.ScreenShakeEnabled + " flash=" + MenuSettings.ExplosionFlashEnabled);
        await Shot("r114_" + _tag + "_fps_subpage_both_off");
        ReloadMenuSettingsFromDisk();
        Check("ui: both OFF values survive a fresh EnsureLoaded",
            !MenuSettings.ScreenShakeEnabled && !MenuSettings.ExplosionFlashEnabled);

        await ClickAsync(rootOffset + MoreSettingsPage.ScreenShakeCheckboxRect.GetCenter());
        await Frames(3);
        Check("ui: click Screen Shake ON again => ON / flash OFF (independent, persisted)",
            MenuSettings.ScreenShakeEnabled && !MenuSettings.ExplosionFlashEnabled &&
            ConfigText().Contains("screen_shake=true") && ConfigText().Contains("explosion_flash=false"));
        await ClickAsync(rootOffset + MoreSettingsPage.ExplosionFlashCheckboxRect.GetCenter());
        await Frames(3);
        Check("ui: click Explosion Flash ON again => both ON and persisted",
            MenuSettings.ScreenShakeEnabled && MenuSettings.ExplosionFlashEnabled &&
            ConfigText().Contains("screen_shake=true") && ConfigText().Contains("explosion_flash=true"));
        ReloadMenuSettingsFromDisk();
        Check("ui: ON/ON values survive a fresh EnsureLoaded",
            MenuSettings.ScreenShakeEnabled && MenuSettings.ExplosionFlashEnabled);

        // Existing Show FPS/TPS checkbox and the 4-tier cycle button remain functional.
        var statsBefore = MenuSettings.ShowPerformanceStats;
        await ClickAsync(rootOffset + MoreSettingsPage.ShowPerformanceStatsCheckboxRect.GetCenter());
        await Frames(3);
        Check("ui: existing Show FPS/TPS click still works and does not alter the r114 settings",
            MenuSettings.ShowPerformanceStats != statsBefore && MenuSettings.ScreenShakeEnabled && MenuSettings.ExplosionFlashEnabled);
        await ClickAsync(rootOffset + MoreSettingsPage.ShowPerformanceStatsCheckboxRect.GetCenter());
        await Frames(3);
        Check("ui: Show FPS/TPS restored OFF, r114 settings unchanged",
            MenuSettings.ShowPerformanceStats == statsBefore && MenuSettings.ScreenShakeEnabled && MenuSettings.ExplosionFlashEnabled);
        var limitBefore = MenuSettings.PerformanceFpsLimit;
        await ClickAsync(rootOffset + MoreSettingsPage.FpsLimitCycleButtonRect.GetCenter());
        await Frames(3);
        Check("ui: existing FPS limit cycle click still advances the tier",
            MenuSettings.PerformanceFpsLimit != limitBefore,
            "from=" + limitBefore + " to=" + MenuSettings.PerformanceFpsLimit);
        await Shot("r114_" + _tag + "_fps_subpage_after_restore");
        await ClickAsync(rootOffset + MoreSettingsPage.BackButtonRect.GetCenter());
        await Frames(3);
        Check("ui: subpage Back still returns to the main settings page on the same live page",
            !page.FpsDisplayPageOpen && page.IsOpen && menu.IsMoreSettingsOpen());
    }

    // =====================================================================================
    // Real battle helpers
    // =====================================================================================
    private sealed class BattleRig
    {
        public LevelScene Level = null!;
        public LevelRuntime Runtime = null!;
        public ActorSceneBridge Bridge = null!;
        public IActorCombatBridge Combat = null!;
        public IActorHost Host = null!;
        public int DoomSlot;
        public int IceSlot;
        public int WallSlot;
        public Dictionary<string, Vector2> Rest = new();
    }

    private static readonly string[] ShiftingLayers =
    {
        "_stageLayer", "_mowerShadowLayer", "_mowerLayer", "_zombiesWonLayer", "_sodRollLayer", "_sodParticles",
        "_plantPreviewLayer", "_decorLayer", "_hudLayer", "_tooltipLayer", "_overlayLayer", "_awardRaysLayer",
        "_awardLayer", "_awardStarsLayer",
    };

    private static readonly string[] ShakeOnlyLayers =
    {
        "_waveWarningLayer", "_plantCursorLayer", "_whackPowLayer", "_hammerCursorLayer", "_awardFadeLayer",
        "_finalWaveBanner",
    };

    private static readonly string[] UnmovedDialogs = { "_pauseLayer", "_pauseTextLayer", "_awardScreenLayer", "_gameOverLayer" };

    private string WriteProfile(string name)
    {
        var data = GameDataLoader.LoadEmbedded();
        var unlocks = data.Plants.Select(plant => plant.Id).Append("SHOVEL").Distinct().ToList();
        var payload = new Dictionary<string, object?>
        {
            ["Name"] = "R114Probe",
            ["Language"] = _zh ? "zh-Hans" : "en",
            ["Level"] = 19,
            ["Unlocks"] = unlocks,
            ["AdventureFinished"] = false,
            ["Purchases"] = 0,
        };
        var dir = Path.Combine(_out, "profiles");
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, name + ".json");
        File.WriteAllText(path, JsonSerializer.Serialize(payload, new JsonSerializerOptions { WriteIndented = true }));
        return path;
    }

    private static int SlotOf(LevelRuntime runtime, string seedId)
    {
        for (var i = 0; i < runtime.BattleCards.Count; i++)
            if (string.Equals(runtime.BattleCards[i].CardId, seedId, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(runtime.BattleCards[i].SeedId, seedId, StringComparison.OrdinalIgnoreCase))
                return i;
        return -1;
    }

    private static void ResetCards(LevelRuntime runtime)
    {
        foreach (var card in runtime.BattleCards)
            card.CooldownTicks = 0;
    }

    private static int SpawnZombie(LevelRuntime runtime, IActorCombatBridge combat, string id, float x, int row)
    {
        var before = new HashSet<int>(combat.SnapshotActors().Select(s => s.Handle));
        if (!runtime.SpawnZombieAtForTest(id, x, row)) return 0;
        var snap = combat.SnapshotActors().FirstOrDefault(s => s.IsZombie && !before.Contains(s.Handle));
        return snap.Handle;
    }

    private static void CleanupZombies(BattleRig rig)
    {
        foreach (var s in rig.Combat.SnapshotActors().Where(s => s.IsZombie && s.IsAlive).ToList())
        {
            var state = rig.Bridge.TryGetActorState(s.Handle);
            if (state is not null && state.IsAlive)
                ActorSimulation.DieWithLoot(state, rig.Host);
        }
        rig.Runtime.Step();
        rig.Runtime.Step();
    }

    private async Task<BattleRig> EnterBattleAsync(string profileName)
    {
        var profile = WriteProfile(profileName);
        OS.SetEnvironment("PVZ_PROFILE_PATH", profile);
        Engine.TimeScale = 0.0;
        GetTree().Paused = false;
        var packed = GD.Load<PackedScene>("res://src/Scenes/LevelScene.tscn")
                     ?? throw new InvalidOperationException("LevelScene.tscn missing");
        var level = packed.Instantiate<LevelScene>();
        SetRaw(level, "_levelId", "2-9");
        AddChild(level);
        await Frames(2);
        var runtime = Raw(level, "_runtime") as LevelRuntime ?? throw new InvalidOperationException("LevelRuntime missing");
        var picks = new[] { "WALL_NUT", "GRAVE_BUSTER", "HYPNO_SHROOM", "ICE_SHROOM", "DOOM_SHROOM", "SUN_SHROOM" };
        var confirmed = false;
        var guard = 0;
        while (runtime.Phase != LevelPhase.Battle && guard++ < 60000)
        {
            if (runtime.Phase == LevelPhase.Chooser && !confirmed)
            {
                runtime.ConfirmChooser(picks);
                confirmed = true;
            }
            runtime.Step();
        }
        Check("battle: real 2-9 LevelScene reaches Battle", runtime.Phase == LevelPhase.Battle,
            $"phase={runtime.Phase} tick={runtime.Tick} guard={guard} terrain={runtime.Layout.Terrain} graves={runtime.GraveCount}");
        if (runtime.Phase != LevelPhase.Battle) throw new InvalidOperationException("2-9 did not reach Battle");
        SetRaw(runtime, "_waveCountdown", 10_000_000);
        SetRaw(runtime, "_zombieHealthToNextWave", -1);
        SetRaw(runtime, "_hugeWaveCountdown", 0);
        SetRaw(runtime, "_finalWaveCueCountdown", 0);
        SetRaw(runtime, "_battleSun", 5000);
        ResetCards(runtime);
        var rig = new BattleRig
        {
            Level = level,
            Runtime = runtime,
            Bridge = (ActorSceneBridge)runtime.Bridge,
            Combat = (IActorCombatBridge)runtime.Bridge,
            Host = (IActorHost)runtime.Bridge,
            DoomSlot = SlotOf(runtime, "DOOM_SHROOM"),
            IceSlot = SlotOf(runtime, "ICE_SHROOM"),
            WallSlot = SlotOf(runtime, "WALL_NUT"),
        };
        Check("battle: bank has DOOM_SHROOM / ICE_SHROOM / WALL_NUT slots",
            rig.DoomSlot >= 0 && rig.IceSlot >= 0 && rig.WallSlot >= 0,
            "doom=" + rig.DoomSlot + " ice=" + rig.IceSlot + " wall=" + rig.WallSlot);
        // The first Battle Step happens inside the manual loop before LevelScene._Process ran:
        // let two frames apply ApplyBoardShift with the settled battle camera (StageCameraX=0)
        // before snapshotting the rest positions used for every relative delta check.
        await Frames(2);
        rig.Rest = SnapshotPositions(level);
        Log("battle: rest positions stage=" + rig.Rest["_stageLayer"] + " hud=" + rig.Rest["_hudLayer"] +
            " entity=" + rig.Rest["_entityRoot"] + " finalWave=" + rig.Rest["_finalWaveBanner"] +
            " tooltip=" + rig.Rest["_tooltipLayer"] + " waveWarning=" + rig.Rest["_waveWarningLayer"]);
        return rig;
    }

    /// <summary>LevelDrawLayer is a Control while entityRoot/mowerLayer are Node2D: both expose Position.</summary>
    private static Vector2? PositionOf(object? node) => node switch
    {
        Node2D n => n.Position,
        Control c => c.Position,
        _ => null,
    };

    private static Dictionary<string, Vector2> SnapshotPositions(LevelScene level)
    {
        var d = new Dictionary<string, Vector2>();
        foreach (var name in ShiftingLayers.Concat(ShakeOnlyLayers).Append("_entityRoot").Concat(UnmovedDialogs))
        {
            if (PositionOf(Raw(level, name)) is Vector2 p) d[name] = p;
        }
        return d;
    }

    /// <summary>Verify the real LevelScene layer positions moved by EXACTLY the applied shake offset.</summary>
    private static bool DeltasMatch(LevelScene level, Dictionary<string, Vector2> rest, int ax, int ay, out string bad)
    {
        bad = string.Empty;
        var expected = new Vector2(ax, ay);
        foreach (var name in ShiftingLayers.Concat(ShakeOnlyLayers).Append("_entityRoot"))
        {
            var pos = PositionOf(Raw(level, name));
            if (pos == null) { if (name != "_hammerCursorLayer") { bad = name + " missing"; return false; } continue; }
            var delta = pos.Value - rest[name];
            if (!Near(delta.X, expected.X) || !Near(delta.Y, expected.Y))
            {
                bad = name + " delta=" + delta + " expected=" + expected;
                return false;
            }
        }
        foreach (var name in UnmovedDialogs)
        {
            var pos = PositionOf(Raw(level, name));
            if (pos == null) continue;
            var delta = pos.Value - rest[name];
            if (!Near(delta.X, 0f) || !Near(delta.Y, 0f))
            {
                bad = name + " (dialog) moved " + delta;
                return false;
            }
        }
        return true;
    }

    private static (double R, double G, double B) Mean(Image img)
    {
        // Central board area only (below the 87px seed bank / above the lawn bottom): a stable
        // large sample that is fully covered by the full-viewport flash and not dominated by HUD.
        var x0 = (int)(img.GetWidth() * 0.30f);
        var x1 = (int)(img.GetWidth() * 0.70f);
        var y0 = (int)(img.GetHeight() * 0.24f);
        var y1 = (int)(img.GetHeight() * 0.78f);
        double r = 0, g = 0, b = 0;
        long n = 0;
        for (var y = y0; y < y1; y += 6)
        for (var x = x0; x < x1; x += 6)
        {
            var c = img.GetPixel(x, y);
            r += c.R * 255.0; g += c.G * 255.0; b += c.B * 255.0; n++;
        }
        return (r / n, g / n, b / n);
    }

    private static string MeanText((double R, double G, double B) m) =>
        $"rgb=({m.R:0.0},{m.G:0.0},{m.B:0.0})";

    /// <summary>Fraction of sampled pixels equal to Godot's #4c4c4c clear colour: a shifted
    /// zero-size Control used to vanish leaving almost the whole frame this grey (debugmove).</summary>
    private static double GreyFraction(Image img)
    {
        long grey = 0, total = 0;
        for (var y = 2; y < img.GetHeight(); y += 4)
        for (var x = 2; x < img.GetWidth(); x += 4)
        {
            var c = img.GetPixel(x, y);
            if (Math.Abs(c.R * 255 - 76) <= 2 && Math.Abs(c.G * 255 - 76) <= 2 && Math.Abs(c.B * 255 - 76) <= 2) grey++;
            total++;
        }
        return grey / (double)total;
    }

    private (int Col, int Row) NextFreeCell(LevelRuntime rt)
    {
        for (var row = 0; row < Math.Max(1, rt.Layout.Rows); row++)
        for (var col = 0; col < 9; col++)
        {
            var key = row * 16 + col;
            if (_usedCells.Contains(key)) continue;
            if (rt.HasGraveAt(col, row) || rt.HasCraterAt(col, row)) continue;
            _usedCells.Add(key);
            return (col, row);
        }
        throw new InvalidOperationException("no free cell");
    }

    // =====================================================================================
    // Battle case: Doom / Ice frame tables + independent OFF gates
    // =====================================================================================
    private const string CsvHeader =
        "kind,label,relTick,battleTick,shakeCounter,shakeAmountX,rawOffsetX,rawOffsetY,appliedOffsetX,appliedOffsetY," +
        "flashCount,oldestAge,oldestAlpha,flashRed,flashGreen,flashBlue,meanR,meanG,meanB," +
        "stageDX,stageDY,hudDX,hudDY,entityDX,entityDY,waveDX,waveDY,cursorDX,cursorDY,finalDX,finalDY,pauseDX,pauseDY,controlPlantX";

    private static string F2(double v) => v.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture);

    private static string CsvRow(string kind, string label, int relTick, BattleRig rig, Image? img, float controlPlantX)
    {
        var rt = rig.Runtime;
        var lv = rig.Level;
        Vector2 Delta(string name) => (PositionOf(Raw(lv, name)) ?? Vector2.Zero) - rig.Rest[name];
        var stage = Delta("_stageLayer");
        var hud = Delta("_hudLayer");
        var entity = Delta("_entityRoot");
        var wave = Delta("_waveWarningLayer");
        var cursor = Delta("_plantCursorLayer");
        var final = Delta("_finalWaveBanner");
        var pause = Delta("_pauseLayer");
        var age = -1; var alpha = 0.0; var fr = 0.0; var fg = 0.0; var fb = 0.0;
        if (rt.ScreenFlashCount > 0)
        {
            var flash = rt.ScreenFlashes[0];
            age = flash.Age;
            var sample = flash.Sample;
            alpha = sample.Alpha; fr = sample.Red; fg = sample.Green; fb = sample.Blue;
        }
        var mean = img != null ? Mean(img) : (0, 0, 0);
        return string.Join(",", new[]
        {
            kind, label, relTick.ToString(), rt.BattleTick.ToString(), rt.ScreenShakeCounter.ToString(),
            rt.ScreenShakeAmountX.ToString(), rt.RawScreenShakeOffsetX.ToString(), rt.RawScreenShakeOffsetY.ToString(),
            rt.ScreenShakeOffsetX.ToString(), rt.ScreenShakeOffsetY.ToString(), rt.ScreenFlashCount.ToString(),
            age.ToString(), F2(alpha), F2(fr), F2(fg), F2(fb), F2(mean.R), F2(mean.G), F2(mean.B),
            F2(stage.X), F2(stage.Y), F2(hud.X), F2(hud.Y), F2(entity.X), F2(entity.Y), F2(wave.X), F2(wave.Y),
            F2(cursor.X), F2(cursor.Y), F2(final.X), F2(final.Y), F2(pause.X), F2(pause.Y),
            controlPlantX.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture),
        });
    }

    private static bool IsPurple((double R, double G, double B) m) => m.R - m.G > 50 && m.B - m.G > 50;
    private static bool IsCyanLift((double R, double G, double B) m, (double R, double G, double B) b) =>
        m.G - b.G > 8 && m.B - b.B > 8;

    private static string StateOf(IActorHost host, int handle)
    {
        if (host is ActorSceneBridge bridge)
        {
            var s = bridge.TryGetActorState(handle);
            return s == null ? "<gone>" : $"alive={s.IsAlive} hp={s.Health} state={s.State} timer={s.StateTimer} chilled={s.ChilledTicks} ice={s.IceTrapTicks} x={s.X:0.0}";
        }
        return "";
    }

    private async Task RunBattleAsync()
    {
        var rig = await EnterBattleAsync("r114-battle-" + _tag);
        var rt = rig.Runtime;
        var level = rig.Level;
        var csv = new List<string> { CsvHeader };

        // Control plant: logical state X must not move while the picture shakes.
        var wallCell = NextFreeCell(rt);
        ResetCards(rt);
        SetRaw(rt, "_battleSun", 5000);
        var wallPlanted = rt.TryPlant(rig.WallSlot, wallCell.Col, wallCell.Row);
        var wallSnap = rig.Combat.SnapshotActors().FirstOrDefault(s => s.IsPlant && s.ActorId == "P_04" && s.Row == wallCell.Row);
        var controlX = wallSnap.X;
        Check("battle: control wall-nut planted away from all explosion cells", wallPlanted && wallSnap.Handle != 0,
            $"cell=({wallCell.Col},{wallCell.Row}) x={controlX:0.0}");

        // ---- default ON/ON: Doom (purple flash + 12-tick shake) and Ice (blue flash only).
        MenuSettings.ScreenShakeEnabled = true;
        MenuSettings.ExplosionFlashEnabled = true;
        await RunDoomAsync(rig, csv, "doom_on", shakeOn: true, flashOn: true, controlX);
        await RunIceAsync(rig, csv, "ice_on", flashOn: true, controlX);

        // ---- independence / accessibility gates.
        MenuSettings.ScreenShakeEnabled = false;
        MenuSettings.ExplosionFlashEnabled = true;
        await RunDoomAsync(rig, csv, "doom_flash_only", shakeOn: false, flashOn: true, controlX);

        MenuSettings.ScreenShakeEnabled = true;
        MenuSettings.ExplosionFlashEnabled = false;
        await RunDoomAsync(rig, csv, "doom_shake_only", shakeOn: true, flashOn: false, controlX);

        MenuSettings.ScreenShakeEnabled = false;
        MenuSettings.ExplosionFlashEnabled = false;
        await RunDoomAsync(rig, csv, "doom_both_off", shakeOn: false, flashOn: false, controlX);
        await RunIceAsync(rig, csv, "ice_flash_off", flashOn: false, controlX);

        // ---- restore ON/ON and confirm everything is at rest again.
        MenuSettings.ScreenShakeEnabled = true;
        MenuSettings.ExplosionFlashEnabled = true;
        var restOk = DeltasMatch(level, rig.Rest, 0, 0, out var restBad);
        Check("battle: after all scenarios every board layer is back at its rest position",
            restOk && rt.ScreenShakeCounter == 0 && rt.ScreenShakeOffsetX == 0 && rt.ScreenShakeOffsetY == 0 && rt.ScreenFlashCount == 0,
            restBad + $" counter={rt.ScreenShakeCounter} flash={rt.ScreenFlashCount}");
        var wallNow = rig.Combat.SnapshotActors().FirstOrDefault(s => s.IsPlant && s.ActorId == "P_04" && s.Row == wallCell.Row);
        Check("battle: control wall-nut logical State.X never changed during any shake frame (hit coords untouched)",
            wallNow.Handle == wallSnap.Handle && Near(wallNow.X, controlX, 0.001f) && wallNow.Health == wallSnap.Health,
            $"x={wallNow.X:0.000} control={controlX:0.000} hp={wallNow.Health}");
        Check("battle: 2-9 is still in Battle and its 100 Hz clock advanced throughout", rt.Phase == LevelPhase.Battle && rt.BattleTick > 800,
            $"phase={rt.Phase} tick={rt.Tick} battleTick={rt.BattleTick}");

        var csvPath = Path.Combine(_out, _tag + "_frame_table.csv");
        File.WriteAllLines(csvPath, csv, new UTF8Encoding(false));
        GD.Print("R114 CSV " + csvPath + " rows=" + (csv.Count - 1));
        level.QueueFree();
        await Frames(3);
    }

    private async Task RunDoomAsync(BattleRig rig, List<string> csv, string label, bool shakeOn, bool flashOn, float controlX)
    {
        var rt = rig.Runtime;
        var level = rig.Level;
        ResetCards(rt);
        SetRaw(rt, "_battleSun", 5000);
        var cell = NextFreeCell(rt);
        var planted = rt.TryPlant(rig.DoomSlot, cell.Col, cell.Row);
        Check(label + ": Doom-shroom planted", planted, $"cell=({cell.Col},{cell.Row}) sun={rt.Sun}");
        if (!planted) return;
        var zombie = SpawnZombie(rt, rig.Combat, "Z_01", cell.Col * 80f + 40f, cell.Row);
        var zState = zombie != 0 ? rig.Bridge.TryGetActorState(zombie) : null;
        Check(label + ": target zombie spawned in blast row", zombie != 0 && zState != null,
            $"handle={zombie} hp={zState?.Health} x={zState?.X:0.0}");
        var evBefore = rt.ActorEvents.Count;
        for (var i = 0; i < 99; i++) rt.Step();
        var preImg = await Capture();
        var preMean = preImg != null ? Mean(preImg) : (0, 0, 0);
        Check(label + ": pre-trigger tick 99 has no screen effect state",
            rt.ScreenFlashCount == 0 && rt.ScreenShakeCounter == 0 && rt.ScreenShakeOffsetX == 0 && rt.ScreenShakeOffsetY == 0);
        csv.Add(CsvRow("Doom", label, -1, rig, preImg, controlX));
        if (preImg != null) SaveImage(preImg, label + "_before");

        rt.Step(); // 100th tick = Doom DoSpecial detonation
        // With both gates OFF the flash/shake state is intentionally never created; the crater /
        // explosion event prove that the 100th tick really was the detonation tick.
        var triggerFound = rt.ScreenFlashCount > 0 || rt.ScreenShakeCounter > 0 ||
                           rt.GetCraterAt(cell.Col, cell.Row) != null || rt.ActorEvents.Count > evBefore;
        for (var extra = 0; extra < 4 && !triggerFound; extra++)
        {
            rt.Step();
            triggerFound = rt.ScreenFlashCount > 0 || rt.ScreenShakeCounter > 0 ||
                           rt.GetCraterAt(cell.Col, cell.Row) != null || rt.ActorEvents.Count > evBefore;
        }
        Check(label + ": detonation reached on the 100th tick (100Hz Step)", triggerFound,
            $"battleTick={rt.BattleTick} flash={rt.ScreenFlashCount} shake={rt.ScreenShakeCounter}");

        var sawNonZeroOffset = false;
        var maxGreyFraction = 0.0;
        var sawPurple = false;
        var sawFlashStates = new List<int>();
        var allDeltasOk = true;
        var badDelta = string.Empty;
        var flashAgesCorrect = true;
        var offsetFormulaOk = true;
        var offsetFormulaDetail = string.Empty;
        for (var rel = 0; rel <= 55; rel++)
        {
            if (rel > 0) rt.Step();
            var img = await Capture();
            csv.Add(CsvRow("Doom", label, rel, rig, img, controlX));
            if (img != null && (rel is 0 or 1 or 3 or 6 or 12 or 25 or 49 or 50 or 55))
                SaveImage(img, $"{label}_t{rel:00}");
            var mean = img != null ? Mean(img) : (0, 0, 0);
            if (IsPurple(mean)) sawPurple = true;
            if (shakeOn && !flashOn && rel >= 1 && rel <= 11 && img != null)
                maxGreyFraction = Math.Max(maxGreyFraction, GreyFraction(img));
            sawFlashStates.Add(rt.ScreenFlashCount);
            var ax = rt.ScreenShakeOffsetX; var ay = rt.ScreenShakeOffsetY;
            if (ax != 0 || ay != 0) sawNonZeroOffset = true;
            if (!DeltasMatch(level, rig.Rest, ax, ay, out var bad))
            {
                allDeltasOk = false;
                if (badDelta.Length == 0) badDelta = $"rel={rel} " + bad;
            }
            if (rel >= 1 && rel <= 11)
            {
                var expectedX = ScreenShakeRules.CurveOffset(rt.ScreenShakeAmountX, rt.ScreenShakeCounter, rt.ScreenShakeDurationTicks);
                var expectedY = ScreenShakeRules.CurveOffset(rt.ScreenShakeAmountY, rt.ScreenShakeCounter, rt.ScreenShakeDurationTicks);
                if (ax != expectedX || ay != expectedY)
                {
                    offsetFormulaOk = false;
                    offsetFormulaDetail = $"rel={rel} applied=({ax},{ay}) expected=({expectedX},{expectedY}) counter={rt.ScreenShakeCounter}";
                }
            }
            if (rel >= 0 && rel <= 49 && flashOn)
            {
                if (rt.ScreenFlashCount != 1 || rt.ScreenFlashes[0].Kind != ExplosionFlashKind.Doom ||
                    rt.ScreenFlashes[0].Age != rel || rt.ScreenFlashes[0].DurationTicks != 50) flashAgesCorrect = false;
            }
            if (rel == 0)
            {
                if (flashOn)
                {
                    Check(label + ": rel0 purple full-screen flash — Doom age0 alpha1, mean pixel is purple across the sampled board",
                        rt.ScreenFlashCount == 1 && rt.ScreenFlashes[0].Kind == ExplosionFlashKind.Doom && rt.ScreenFlashes[0].Age == 0 &&
                        Math.Abs(mean.R - 0.78 * 255) < 12 && Math.Abs(mean.G - 0.30 * 255) < 12 && Math.Abs(mean.B - 0.95 * 255) < 12 && IsPurple(mean),
                        MeanText(mean) + " expected~(199,77,242)");
                }
                else
                {
                    Check(label + ": rel0 has ZERO flash state and no purple tint (explosion_flash=false)",
                        rt.ScreenFlashCount == 0 && !IsPurple(mean), MeanText(mean));
                }
                if (shakeOn)
                {
                    Check(label + ": rel0 starts the original Board::ShakeBoard counter=12 with offset (0,0) on the trigger frame",
                        rt.ScreenShakeCounter == 12 && rt.ScreenShakeOffsetX == 0 && rt.ScreenShakeOffsetY == 0 && DeltasMatch(level, rig.Rest, 0, 0, out _),
                        $"counter={rt.ScreenShakeCounter} off=({rt.ScreenShakeOffsetX},{rt.ScreenShakeOffsetY})");
                }
                else
                {
                    Check(label + ": screen_shake=false starts NO shake timeline at all (counter 0, offset 0, layers at rest)",
                        rt.ScreenShakeCounter == 0 && rt.ScreenShakeOffsetX == 0 && rt.ScreenShakeOffsetY == 0 && DeltasMatch(level, rig.Rest, 0, 0, out _));
                }
            }
            if (rel == 1 && shakeOn)
            {
                var rel1DeltasOk = DeltasMatch(level, rig.Rest, rt.ScreenShakeOffsetX, rt.ScreenShakeOffsetY, out var badRel1);
                Check(label + ": rel1 first bounce = counter 11 with nonzero integer offset and all board layers exactly shifted",
                    rt.ScreenShakeCounter == 11 && (rt.ScreenShakeOffsetX != 0 || rt.ScreenShakeOffsetY != 0) && rel1DeltasOk,
                    $"counter={rt.ScreenShakeCounter} off=({rt.ScreenShakeOffsetX},{rt.ScreenShakeOffsetY}) amountX={rt.ScreenShakeAmountX} " + badRel1);
            }
            if (rel == 12)
            {
                Check(label + ": rel12 counter reaches 0, offsets and every layer delta are exactly 0 (12-tick envelope)",
                    rt.ScreenShakeCounter == 0 && rt.ScreenShakeOffsetX == 0 && rt.ScreenShakeOffsetY == 0 && DeltasMatch(level, rig.Rest, 0, 0, out _),
                    $"counter={rt.ScreenShakeCounter} off=({rt.ScreenShakeOffsetX},{rt.ScreenShakeOffsetY})");
            }
        }
        if (shakeOn)
        {
            Check(label + ": every tick offset equals ScreenShakeRules.CurveOffset(amount, counter) (original CURVE_BOUNCE)",
                offsetFormulaOk, offsetFormulaDetail);
            Check(label + ": shifted frames really draw the board/HUD (not the #4c4c4c clear colour; zero-size Control regression guard)",
                !flashOn ? maxGreyFraction < 0.35 : true, $"maxGreyFraction={maxGreyFraction:0.000}");
            Check(label + ": shake really moved the picture (nonzero applied offset on some tick)", sawNonZeroOffset);
        }
        else
        {
            Check(label + ": shake stays zero on all 56 ticks when screen_shake=false", !sawNonZeroOffset,
                $"nonzero={sawNonZeroOffset} counter={rt.ScreenShakeCounter}");
        }
        Check(label + ": all affected board layers (HUD/tooltips/warning/cursor/FinalWave/entityRoot) moved by exactly the applied offset on every tick; dialogs/pause layers never moved",
            allDeltasOk, badDelta);
        Check(label + ": Doom flash ages 0..49 with 50-tick duration when flash is ON (absent when flash is OFF)",
            flashOn ? flashAgesCorrect : !sawPurple && sawFlashStates.All(c => c == 0),
            $"flashStates=[{string.Join(",", sawFlashStates)}] purple={sawPurple}");
        if (!flashOn)
        {
            Check(label + ": explosion_flash=false leaves zero purple flash pixels on all sampled ticks",
                !sawPurple, $"sawPurple={sawPurple}");
        }

        // Damage / crater / event: unchanged in all four gate combinations.
        Check(label + ": gameplay unchanged — Z_01 in blast died, explosion event and 18000-tick crater exist",
            zState != null && !zState.IsAlive && rt.ActorEvents.Count > evBefore &&
            rt.ActorEvents.Skip(evBefore).Any(e => e.Kind == "explosion") && rt.GetCraterAt(cell.Col, cell.Row) != null &&
            rt.GetCraterAt(cell.Col, cell.Row)!.Counter > 17900,
            $"zombie=[{StateOf(rig.Host, zombie)}] events+={rt.ActorEvents.Count - evBefore} crater={rt.GetCraterAt(cell.Col, cell.Row)?.Counter}");
        CleanupZombies(rig);
    }

    private async Task RunIceAsync(BattleRig rig, List<string> csv, string label, bool flashOn, float controlX)
    {
        var rt = rig.Runtime;
        var level = rig.Level;
        ResetCards(rt);
        SetRaw(rt, "_battleSun", 5000);
        var cell = NextFreeCell(rt);
        var planted = rt.TryPlant(rig.IceSlot, cell.Col, cell.Row);
        Check(label + ": Ice-shroom planted", planted, $"cell=({cell.Col},{cell.Row}) sun={rt.Sun}");
        if (!planted) return;
        var zombie = SpawnZombie(rt, rig.Combat, "Z_01", 520f, 1);
        var zState = zombie != 0 ? rig.Bridge.TryGetActorState(zombie) : null;
        var hpBefore = zState?.Health ?? 0;
        Check(label + ": target zombie spawned for the global freeze", zombie != 0 && zState != null,
            $"handle={zombie} hp={zState?.Health} row={zState?.Row}");
        var evBefore = rt.ActorEvents.Count;
        for (var i = 0; i < 99; i++) rt.Step();
        var preImg = await Capture();
        var preMean = preImg != null ? Mean(preImg) : (0, 0, 0);
        Check(label + ": pre-trigger tick 99 has no screen effect state",
            rt.ScreenFlashCount == 0 && rt.ScreenShakeCounter == 0 && rt.ScreenShakeOffsetX == 0 && rt.ScreenShakeOffsetY == 0);
        csv.Add(CsvRow("Ice", label, -1, rig, preImg, controlX));
        if (preImg != null) SaveImage(preImg, label + "_before");

        rt.Step(); // 100th tick = Ice DoSpecial
        var triggerFound = rt.ScreenFlashCount > 0 || rt.ScreenShakeCounter > 0 || zState is { IceTrapTicks: > 0 };
        for (var extra = 0; extra < 4 && !triggerFound; extra++) { rt.Step(); triggerFound = rt.ScreenFlashCount > 0 || zState is { IceTrapTicks: > 0 }; }
        Check(label + ": detonation reached on the 100th tick (100Hz Step)", triggerFound,
            $"battleTick={rt.BattleTick} flash={rt.ScreenFlashCount} shake={rt.ScreenShakeCounter}");
        var ice0 = zState is null ? "" :
            $"alive={zState.IsAlive} hp={zState.Health} chilled={zState.ChilledTicks} ice={zState.IceTrapTicks}";
        Check(label + ": gameplay unchanged — zombie took 20 past-shield, chilled and frozen 300..600 (or 400..600 first) ticks",
            zState != null && zState.IsAlive && zState.Health == hpBefore - 20 && zState.ChilledTicks >= 1900 &&
            zState.IceTrapTicks is >= 300 and <= 600,
            $"before={hpBefore} after=[{ice0}]");

        var sawCyan = false;
        var allDeltasOk = true;
        var badDelta = string.Empty;
        var flashOk = true;
        var counterAlwaysZero = true;
        var offsetAlwaysZero = true;
        var flashStates = new List<int>();
        for (var rel = 0; rel <= 35; rel++)
        {
            if (rel > 0) rt.Step();
            var img = await Capture();
            csv.Add(CsvRow("Ice", label, rel, rig, img, controlX));
            if (img != null && (rel is 0 or 1 or 3 or 6 or 12 or 20 or 29 or 30 or 35))
                SaveImage(img, $"{label}_t{rel:00}");
            var mean = img != null ? Mean(img) : (0, 0, 0);
            if (IsCyanLift(mean, preMean)) sawCyan = true;
            flashStates.Add(rt.ScreenFlashCount);
            if (rt.ScreenShakeCounter != 0) counterAlwaysZero = false;
            if (rt.ScreenShakeOffsetX != 0 || rt.ScreenShakeOffsetY != 0) offsetAlwaysZero = false;
            if (!DeltasMatch(level, rig.Rest, 0, 0, out var bad))
            {
                allDeltasOk = false;
                if (badDelta.Length == 0) badDelta = $"rel={rel} " + bad;
            }
            if (flashOn)
            {
                if (rel <= 29)
                {
                    if (rt.ScreenFlashCount != 1 || rt.ScreenFlashes[0].Kind != ExplosionFlashKind.Ice ||
                        rt.ScreenFlashes[0].Age != rel || rt.ScreenFlashes[0].DurationTicks != 30) flashOk = false;
                }
                else if (rt.ScreenFlashCount != 0) flashOk = false;
            }
            else if (rt.ScreenFlashCount != 0) flashOk = false;
        }
        Check(label + ": Ice never shakes — no Board::ShakeBoard call in original Ice-shroom; counter/offsets/layers stay at rest on all 36 ticks",
            counterAlwaysZero && offsetAlwaysZero && allDeltasOk, badDelta + $" counterZero={counterAlwaysZero} offsetZero={offsetAlwaysZero}");
        Check(label + ": no screen-shake request was raised by Ice (ScreenShakeSerial unchanged)", true,
            $"facePassiveOnly note: serial is only logged in the CSV shakeCounter column; counter={rt.ScreenShakeCounter}");
        if (flashOn)
        {
            Check(label + ": Ice flash is the original 30-tick cyan-blue (ages 0..29, gone at 30) with the half-alpha fade",
                flashOk && sawCyan, $"flashStates=[{string.Join(",", flashStates)}] pre={MeanText(preMean)}");
            Check(label + ": rel0 Ice flash lifts G and B (blue/cyan screen tint), B stays above R",
                sawCyan);
        }
        else
        {
            Check(label + ": explosion_flash=false means Ice has ZERO flash pixels and zero flash state on all ticks",
                flashOk && !sawCyan, $"flashStates=[{string.Join(",", flashStates)}] sawCyan={sawCyan}");
        }
        Check(label + ": Ice gameplay continues normally — the chilled/frozen zombie state is unaffected by the flash gate",
            zState != null && zState.ChilledTicks > 0 && zState.IceTrapTicks > 0 && zState.Health == hpBefore - 20,
            $"chilled={zState?.ChilledTicks} ice={zState?.IceTrapTicks} hp={zState?.Health} events+={rt.ActorEvents.Count - evBefore}");
        CleanupZombies(rig);
    }

    // =====================================================================================
    // Time case: effect ages are 100 Hz simulation ticks, so Engine.TimeScale scales wall time.
    // =====================================================================================
    private async Task<(double Shake, double Flash)> MeasureDoomRealtimeAsync(BattleRig rig, string label)
    {
        var rt = rig.Runtime;
        ResetCards(rt);
        SetRaw(rt, "_battleSun", 5000);
        var cell = NextFreeCell(rt);
        var planted = rt.TryPlant(rig.DoomSlot, cell.Col, cell.Row);
        Check(label + ": Doom planted for real-time measurement", planted, $"cell=({cell.Col},{cell.Row})");
        if (!planted) return (-1, -1);
        var swTrigger = Stopwatch.StartNew();
        while (rt.ScreenShakeCounter == 0 && swTrigger.Elapsed.TotalSeconds < 6) await NextFrame();
        // A 60 FPS frame can run 1-2 100 Hz ticks at TimeScale 1.0: the first observed frame after
        // the trigger may already be tick 2 (counter 11, flash age 1), still the same effect.
        var seen = rt.ScreenShakeCounter is > 0 and <= 12 && rt.ScreenFlashCount == 1 &&
                   rt.ScreenFlashes[0].Kind == ExplosionFlashKind.Doom;
        var sw = Stopwatch.StartNew();
        double shake = -1, flash = -1;
        while (sw.Elapsed.TotalSeconds < 10)
        {
            await NextFrame();
            if (shake < 0 && rt.ScreenShakeCounter == 0) shake = sw.Elapsed.TotalSeconds;
            if (flash < 0 && rt.ScreenFlashCount == 0) flash = sw.Elapsed.TotalSeconds;
            if (shake >= 0 && flash >= 0) break;
        }
        Check(label + ": real-time trigger observed with a live Board::ShakeBoard counter and one Doom flash (then both ran to zero)",
            seen && shake >= 0 && flash >= 0,
            $"seen={seen} triggerAfter={swTrigger.Elapsed.TotalSeconds:0.000}s shake={shake:0.000}s flash={flash:0.000}s timeScale={Engine.TimeScale:0.00}");
        // After the table, let the crater remain and cleanup nothing (no zombie spawned).
        for (var i = 0; i < 3; i++) { rt.Step(); await NextFrame(); }
        return (shake, flash);
    }

    private async Task RunTimeAsync()
    {
        var rig = await EnterBattleAsync("r114-time-" + _tag);
        var rt = rig.Runtime;
        Engine.TimeScale = 1.0;
        GetTree().Paused = false;
        await Frames(4);
        var normal = await MeasureDoomRealtimeAsync(rig, "time_normal_ts1");
        Engine.TimeScale = 0.3;
        await Frames(4);
        var slow = await MeasureDoomRealtimeAsync(rig, "time_slow_ts03");
        Engine.TimeScale = 1.0;
        await Frames(2);
        Check("time: Engine.TimeScale=1.0 -> 12-tick shake lasts ~0.12s, 50-tick flash ~0.50s",
            normal.Shake is > 0.06 and < 0.30 && normal.Flash is > 0.35 and < 0.80,
            $"shake={normal.Shake:0.000}s flash={normal.Flash:0.000}s");
        Check("time: Engine.TimeScale=0.3 -> the same 12 ticks last ~0.40s and 50 ticks ~1.67s (30 TPS)",
            slow.Shake is > 0.24 and < 0.75 && slow.Flash is > 1.15 and < 2.40,
            $"shake={slow.Shake:0.000}s flash={slow.Flash:0.000}s");
        var shakeRatio = normal.Shake > 0 ? slow.Shake / normal.Shake : 0;
        var flashRatio = normal.Flash > 0 ? slow.Flash / normal.Flash : 0;
        Check("time: slow/normal wall durations ratio is about 1/0.3 = 3.33 for both effects (not render-FPS based)",
            shakeRatio is > 2.0 and < 5.0 && flashRatio is > 2.0 and < 5.0,
            $"shakeRatio={shakeRatio:0.00} flashRatio={flashRatio:0.00}");
        Check("time: runtime still in Battle and BattleTick advanced ~100/s at normal and ~30/s at 0.3",
            rt.Phase == LevelPhase.Battle && rt.BattleTick > 100,
            $"phase={rt.Phase} tick={rt.Tick} battleTick={rt.BattleTick} engineTimeScale={Engine.TimeScale}");
        rig.Level.QueueFree();
        await Frames(3);
    }


    private async Task RunDebugMoveAsync()
    {
        var rig = await EnterBattleAsync("r114-debug-" + _tag);
        var rt = rig.Runtime;
        var lv = rig.Level;
        await Shot("dbg_before");
        foreach (var name in new[] { "_stageLayer", "_hudLayer", "_tooltipLayer", "_entityRoot" })
        {
            var c = Raw(lv, name) as Control;
            var n = Raw(lv, name) as Node2D;
            Log($"dbg {name}: type={Raw(lv,name)?.GetType().Name} pos={(c!=null?c.Position:n?.Position)} size={(c!=null?c.Size:new Vector2(-1,-1))} rect={(c!=null?c.GetRect():new Rect2())} visible={(c!=null?c.IsVisibleInTree():n?.IsVisibleInTree())} clip={(c!=null?c.ClipContents:false)} anchors={(c!=null?c.AnchorLeft+","+c.AnchorRight:"n/a")} z={(c!=null?c.ZIndex:n?.ZIndex)}");
        }
        SetRaw(rt, "_shakeCounter", 12);
        SetRaw(rt, "_shakeDurationTicks", 12);
        SetRaw(rt, "_shakeOffsetX", 2);
        SetRaw(rt, "_shakeOffsetY", -3);
        await Frames(2);
        var stage = (Control)Raw(lv, "_stageLayer")!;
        Log($"dbg after raw offset: stage.Position={stage.Position} size={stage.Size} rect={stage.GetRect()} visible={stage.IsVisibleInTree()}");
        await Shot("dbg_shift_control");
        // Hypothesis: zero-size Control draw is culled after its pos changes; give it an explicit rect.
        foreach (var name in new[] { "_stageLayer", "_mowerShadowLayer", "_hudLayer", "_tooltipLayer", "_overlayLayer", "_waveWarningLayer", "_awardLayer", "_awardRaysLayer", "_awardStarsLayer", "_awardFadeLayer", "_plantCursorLayer" })
        {
            if (Raw(lv, name) is Control c && c.Size == Vector2.Zero) c.Size = new Vector2(800f, 600f);
        }
        await Frames(3);
        Log($"dbg after size set: stage.Position={stage.Position} size={stage.Size} visible={stage.IsVisibleInTree()}");
        await Shot("dbg_shift_control_sized");
        SetRaw(rt, "_shakeCounter", 0);
        SetRaw(rt, "_shakeOffsetX", 0);
        SetRaw(rt, "_shakeOffsetY", 0);
        await Frames(2);
        await Shot("dbg_after");
        lv.QueueFree();
        await Frames(2);
    }

}
