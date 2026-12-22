using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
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
using PVZGodotZP.Presentation.Combat;
using PVZGodotZP.UI;
using PVZGodotZP.UI.Menus;
using PVZGodotZP.UI.Startup;

namespace PVZGodotZP.Dev;

/// <summary>
/// r139 real-window probe (non-headless). Drives the real LevelScene.tscn with Engine.TimeScale=0
/// and explicit runtime steps only. It verifies the optional plant/zombie health readout end to
/// end: defaults/lifecycle, live text + armor order, font/colour parity with FPS/TPS (CN + EN),
/// same-effective-Z child draw order (never host+1), raised Squash, multi same-Z actors and
/// pixel occlusion against real actors / projectile row layer / higher layers / next row / HUD.
/// </summary>
public partial class R139HealthOverlayProbe : Node2D
{
    private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;
    private string _outDir = "work/r139-health";
    private string _tag = "r139";
    private uint _seed = 20261213u;
    private string _language = StartupLanguage.SimplifiedChinese;
    private int _passed, _failed;
    private readonly List<string> _statLines = new();
    private readonly List<string> _labelStatLines = new();
    private static readonly string[] Picks31 = { "PEASHOOTER", "SNOW_PEA", "REPEATER", "WALL_NUT", "PUFF_SHROOM", "SCAREDY_SHROOM" };
    private static readonly string[] Picks32 = { "PEASHOOTER", "SUNFLOWER", "LILY_PAD", "SQUASH", "WALL_NUT", "CHERRY_BOMB" };

    private static string F(float v) => v.ToString("0.###", CultureInfo.InvariantCulture);

    private void Check(string name, bool ok, string detail = "")
    {
        if (ok) _passed++; else _failed++;
        GD.Print((ok ? "R139 PASS " : "R139 FAIL ") + name + (detail.Length > 0 ? " detail=" + detail : ""));
    }

    private void L(string s) => GD.Print("R139 LOG " + s);

    private async Task Frames(int n)
    {
        for (var i = 0; i < n; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    public override void _Ready()
    {
        foreach (var arg in OS.GetCmdlineUserArgs())
        {
            if (arg.StartsWith("--out=", StringComparison.Ordinal)) _outDir = arg[6..];
            else if (arg.StartsWith("--tag=", StringComparison.Ordinal)) _tag = arg[6..];
            else if (arg.StartsWith("--seed=", StringComparison.Ordinal)) _seed = uint.Parse(arg[7..], CultureInfo.InvariantCulture);
            else if (arg.StartsWith("--lang=", StringComparison.Ordinal)) _language = StartupLanguage.Normalize(arg[7..]);
        }
        _outDir = Path.GetFullPath(_outDir);
        _ = RunAsync();
    }

    private async Task RunAsync()
    {
        try
        {
            Directory.CreateDirectory(_outDir);
            Directory.CreateDirectory(Path.Combine(_outDir, "profiles"));
            Engine.TimeScale = 0.0;
            GetTree().Paused = false;
            L($"start tag={_tag} seed={_seed} language={_language} window={DisplayServer.WindowGetSize()} project={ProjectSettings.GlobalizePath("res://")}");
            await LifecycleTextAsync();
            await LayerStructureAsync();
            await PixelOcclusionAsync();
            await SquashAsync();
            await HealthHotkeyAsync();
        }
        catch (Exception ex)
        {
            _failed++;
            GD.Print("R139 EXCEPTION " + ex);
        }
        try
        {
            File.WriteAllText(Path.Combine(_outDir, _tag + "_pixel_stats.tsv"),
                "tag\tname\tkind\toverlap\tlabelVisibleOnCover\thiddenByCover\tcoverPixels\tlabelFootprint\tstrengthRatio\n" + string.Join("\n", _statLines) + "\n");
            File.WriteAllText(Path.Combine(_outDir, _tag + "_label_stats.tsv"),
                "tag\tname\tkind\toverlap\tcloserToUpper\tcloserToLower\tcontributionMin\tcontributionMax\n" + string.Join("\n", _labelStatLines) + "\n");
        }
        catch (Exception ex) { L("stat write failed " + ex.Message); }
        GD.Print($"R139 SUMMARY tag={_tag} pass={_passed} fail={_failed} seed={_seed} language={_language} resolution={DisplayServer.WindowGetSize()}");
        GetTree().Quit(_failed == 0 ? 0 : 1);
    }

    // ------------------------------------------------------------------ helpers copied/adapted from r134 probe
    private string WriteProfile(string name, int levelOrdinal, IReadOnlyList<string> unlocks)
    {
        var list = unlocks.ToList();
        if (!list.Contains("SHOVEL")) list.Add("SHOVEL");
        var payload = new Dictionary<string, object?>
        {
            ["Name"] = name, ["Language"] = _language, ["Level"] = levelOrdinal, ["Unlocks"] = list,
            ["AdventureFinished"] = false, ["Purchases"] = 0,
        };
        var dir = Path.Combine(_outDir, "profiles");
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, name + ".json");
        File.WriteAllText(path, JsonSerializer.Serialize(payload));
        return path;
    }

    private static T Fld<T>(object o, string name)
    {
        for (var t = o.GetType(); t != null; t = t.BaseType)
        {
            var f = t.GetField(name, Flags);
            if (f != null) return (T)f.GetValue(o)!;
        }
        throw new MissingFieldException(o.GetType().Name + "." + name);
    }

    private static void SetFld(object o, string name, object value)
    {
        for (var t = o.GetType(); t != null; t = t.BaseType)
        {
            var f = t.GetField(name, Flags);
            if (f != null) { f.SetValue(o, value); return; }
        }
        throw new MissingFieldException(o.GetType().Name + "." + name);
    }

    private static void SetProp(object o, string name, object value)
    {
        for (var t = o.GetType(); t != null; t = t.BaseType)
        {
            var p = t.GetProperty(name, Flags | BindingFlags.DeclaredOnly);
            if (p != null) { p.SetValue(o, value); return; }
        }
        throw new MissingMemberException(o.GetType().Name + "." + name);
    }

    private static object? Prop(object o, string name)
    {
        for (var t = o.GetType(); t != null; t = t.BaseType)
        {
            var p = t.GetProperty(name, Flags | BindingFlags.DeclaredOnly);
            if (p != null) return p.GetValue(o);
        }
        return null;
    }

    private static LevelRuntime Runtime(LevelScene s) => Fld<LevelRuntime>(s, "_runtime");

    private static string Describe(LevelRuntime rt) => $"phase={rt.Phase} tick={rt.Tick} btick={rt.BattleTick} wave={rt.WaveIndex}/{rt.WaveCount} seed={rt.Seed} sun={rt.Sun}";

    private static void ConfirmThroughScene(LevelScene scene, IReadOnlyList<string> picks)
    {
        var confirm = typeof(LevelScene).GetMethod("ConfirmChooser", Flags, null, new[] { typeof(IReadOnlyList<string>) }, null)!;
        confirm.Invoke(scene, new object[] { picks });
        typeof(LevelScene).GetMethod("AdvanceChooserForTest", Flags)!.Invoke(scene, new object[] { 200 });
    }

    private static int Slot(LevelRuntime rt, string seed)
    {
        for (var i = 0; i < rt.BattleCards.Count; i++)
            if (string.Equals(rt.BattleCards[i].SeedId, seed, StringComparison.Ordinal)) return i;
        return -1;
    }

    private static IReadOnlyList<ActorSnapshot> Snap(LevelRuntime rt) =>
        ((IActorCombatBridge)rt.Bridge).SnapshotActors();

    private static ActorInstance? StateOf(LevelRuntime rt, long handle) =>
        rt.Bridge is ActorSceneBridge b ? b.TryGetActorState((int)handle) : null;

    private static Actor? ActorNode(LevelScene scene, long handle)
    {
        if (Runtime(scene).Bridge is not ActorSceneBridge b) return null;
        var actors = (IDictionary)typeof(ActorSceneBridge).GetField("_actors", Flags)!.GetValue(b)!;
        foreach (DictionaryEntry e in actors)
            if (e.Value is Actor a && a.Handle == handle) return a;
        return null;
    }

    private static IEnumerable<Actor> AllActorNodes(LevelScene scene)
    {
        if (Runtime(scene).Bridge is not ActorSceneBridge b) yield break;
        var actors = (IDictionary)typeof(ActorSceneBridge).GetField("_actors", Flags)!.GetValue(b)!;
        foreach (DictionaryEntry e in actors)
            if (e.Value is Actor a) yield return a;
    }

    private static int EffectiveZ(Node node)
    {
        var sum = 0;
        for (Node? n = node; n is not null; n = n.GetParent())
        {
            if (n is CanvasItem ci)
            {
                sum += ci.ZIndex;
                if (!ci.ZAsRelative) break;
            }
        }
        return sum;
    }

    private static void FreezeWaves(LevelRuntime rt)
    {
        SetFld(rt, "_waveCountdown", 1000000);
        SetFld(rt, "_waveCountdownStart", 1000000);
        SetFld(rt, "_zombieHealthToNextWave", -1);
    }

    private static void FinishMower(LevelRuntime rt, int row)
    {
        var mowers = Fld<Dictionary<int, MowerRuntime>>(rt, "_mowers");
        if (mowers.TryGetValue(row, out var mower)) mower.Phase = MowerPhase.Finished;
    }

    private async Task<(LevelScene Scene, LevelRuntime Rt)> BootBattleAsync(string profileName, string levelId, int ordinal, IReadOnlyList<string> picks)
    {
        var data = GameDataLoader.LoadEmbedded();
        var def = data.GetLevel(ordinal).Definition;
        OS.SetEnvironment("PVZ_PROFILE_PATH", WriteProfile(profileName + "_" + _tag, ordinal, def.SeedBank.Chooser!.Pool));
        var packed = GD.Load<PackedScene>("res://src/Scenes/LevelScene.tscn")!;
        var scene = packed.Instantiate<LevelScene>();
        SetFld(scene, "_levelId", levelId);
        SetFld(scene, "_seed", _seed);
        AddChild(scene);
        await Frames(3);
        var rt = Runtime(scene);
        var guard = 0;
        while (rt.Phase != LevelPhase.Chooser && rt.Phase != LevelPhase.Battle && guard++ < 100000)
        {
            var beforeTick = rt.TimelineTick;
            var beforePhase = rt.Phase;
            rt.Step();
            if (rt.TimelineTick == beforeTick && rt.Phase == beforePhase && rt.Phase != LevelPhase.Chooser && rt.Phase != LevelPhase.Battle)
                rt.DevSkipDaveToIdle();
        }
        if (rt.Phase == LevelPhase.Chooser)
        {
            ConfirmThroughScene(scene, picks);
            guard = 0;
            while (rt.Phase != LevelPhase.Battle && guard++ < 100000)
            {
                var beforeTick = rt.TimelineTick;
                var beforePhase = rt.Phase;
                rt.Step();
                if (rt.TimelineTick == beforeTick && rt.Phase == beforePhase && rt.Phase != LevelPhase.Chooser && rt.Phase != LevelPhase.Battle)
                    rt.DevSkipDaveToIdle();
            }
        }
        FreezeWaves(rt);
        SetFld(rt, "_battleSun", 999999);
        for (var r = 0; r < 6; r++) FinishMower(rt, r);
        var cardList = string.Join(",", rt.BattleCards.Select(c => c.SeedId));
        Check($"{profileName}: real {levelId} reached Battle (rows={rt.Layout.Rows}, terrain={rt.Layout.Terrain})",
            rt.Phase == LevelPhase.Battle && picks.All(p => Slot(rt, p) >= 0),
            Describe(rt) + " cards=[" + cardList + "]");
        return (scene, rt);
    }

    private async Task<Image> CaptureAsync(string name)
    {
        await Frames(2);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        var image = GetViewport().GetTexture()?.GetImage() ?? throw new InvalidOperationException("no viewport image for " + name);
        var path = Path.Combine(_outDir, _tag + "_" + name + ".png");
        var err = image.SavePng(path);
        if (err != Error.Ok) { _failed++; GD.Print("R139 FAIL capture " + name + " err=" + err); }
        return image;
    }

    private static bool Plant(LevelRuntime rt, string seed, int col, int row)
    {
        var slot = Slot(rt, seed);
        if (slot < 0) return false;
        rt.BattleCards[slot].CooldownTicks = 0;
        return rt.TryPlant(slot, col, row);
    }

    private static (long Handle, ActorInstance? State) ActorAtCell(LevelRuntime rt, int col, int row)
    {
        var x = BoardGeometry.GridToPixelX(col);
        foreach (var s in Snap(rt))
            if (s.IsPlant && s.IsAlive && s.Row == row && Math.Abs(s.X - x) < 0.5f)
                return (s.Handle, StateOf(rt, s.Handle));
        return (0, null);
    }

    private static (long Handle, ActorInstance? State) SpawnAt(LevelScene scene, LevelRuntime rt, string id, float x, int row)
    {
        var before = Snap(rt).Where(s => s.IsZombie).Select(s => s.Handle).ToHashSet();
        if (!rt.SpawnZombieAtForTest(id, x, row)) return (0, null);
        var ns = Snap(rt).Where(s => s.IsZombie && !before.Contains(s.Handle)).OrderByDescending(s => s.Handle).FirstOrDefault();
        if (ns.Handle == 0) return (0, null);
        return (ns.Handle, StateOf(rt, ns.Handle));
    }

    private static void Freeze(LevelRuntime rt, long handle)
    {
        var s = StateOf(rt, handle);
        if (s is null) return;
        s.AiEnabled = false;
        s.Speed = 0f;
    }

    private async Task SmokeAsync()
    {
        var (scene, rt) = await BootBattleAsync("r139_smoke", "3-1", 21, Picks31);
        Check("defaults OFF before any toggle", !scene.PlantHealthDisplayEnabled && !scene.ZombieHealthDisplayEnabled, "plant=" + scene.PlantHealthDisplayEnabled + " zombie=" + scene.ZombieHealthDisplayEnabled);
        Check("plant PEASHOOTER (1,0)", Plant(rt, "PEASHOOTER", 1, 0));
        var (ph, ps) = ActorAtCell(rt, 1, 0);
        var combat = (IActorCombatBridge)rt.Bridge;
        combat.ApplyDamageToActor((int)ph, 100, DamageKind.Normal);
        Check("peashooter 300 -> 200 via real damage", ps != null && ps.Health == 200 && ps.MaxHealth == 300, "hp=" + ps?.Health + "/" + ps?.MaxHealth);
        var (zh, zs) = SpawnAt(scene, rt, "Z_01", 480f, 0);
        Freeze(rt, zh);
        var (ch, cs) = SpawnAt(scene, rt, "Z_02", 560f, 0);
        Freeze(rt, ch);
        await Frames(2);
        var pa = ActorNode(scene, ph)!;
        var za = ActorNode(scene, zh)!;
        var ca = ActorNode(scene, ch)!;
        L($"smoke before toggles: pea actor z={pa.ZIndex} labelCreated={pa.HealthOverlay != null} visible={pa.HealthOverlayVisible}");
        scene.TogglePlantHealthDisplay();
        await Frames(2);
        var pt = pa.HealthOverlayText.Replace("\n", " | ");
        L($"smoke plants ON: pea label visible={pa.HealthOverlayVisible} text=[{pt}] pos={pa.HealthOverlay?.Position} ink={pa.HealthOverlay?.LocalInkRect}");
        if (pa.HealthOverlay != null)
        {
            var lbl = pa.HealthOverlay;
            var ink = lbl.LocalInkRect;
            var worldInk = new Rect2(pa.Position + lbl.Position + ink.Position, ink.Size);
            L($"smoke pea label worldInk={worldInk} actorPos={pa.Position} z={pa.ZIndex} eff={EffectiveZ(lbl)} font={lbl.FontName} fill={lbl.FillColor} lines={lbl.LineCount}");
            if (pa.Sprite != null && pa.Sprite.TryGetCurrentInkBounds(out var sb))
                L($"smoke pea sprite bounds local={sb} topWorld={pa.Position.Y + sb.Position.Y}");
        }
        await CaptureAsync("smoke_plant_on");
        scene.ToggleZombieHealthDisplay();
        await Frames(2);
        var zt = za.HealthOverlayText.Replace("\n", " | ");
        var ct = ca.HealthOverlayText.Replace("\n", " | ");
        L($"smoke both ON: zela={za.HealthOverlayVisible} zombie=[{zt}] cone=[{ct}]");
        L($"smoke cone state: body={cs?.BodyHealth}/{cs?.BodyMaxHealth} helm={cs?.HelmetHealth}/{cs?.HelmetMaxHealth} shield={cs?.ShieldHealth}/{cs?.ShieldMaxHealth}");
        if (za.HealthOverlay != null)
            L($"smoke zombie label pos={za.HealthOverlay.Position} ink={za.HealthOverlay.LocalInkRect} world={new Rect2(za.Position + za.HealthOverlay.Position + za.HealthOverlay.LocalInkRect.Position, za.HealthOverlay.LocalInkRect.Size)}");
        if (za.Sprite != null && za.Sprite.TryGetCurrentInkBounds(out var zb)) L($"smoke zombie sprite bounds local={zb} topWorld={za.Position.Y + zb.Position.Y}");
        if (ca.Sprite != null && ca.Sprite.TryGetCurrentInkBounds(out var cb)) L($"smoke cone sprite bounds local={cb} topWorld={ca.Position.Y + cb.Position.Y}");
        await CaptureAsync("smoke_both_on");
        scene.QueueFree();
        await Frames(4);
    }

    private void PushHotkey(Key key)
    {
        GetViewport().PushInput(new InputEventKey { Keycode = key, PhysicalKeycode = key, Pressed = true }, true);
        GetViewport().PushInput(new InputEventKey { Keycode = key, PhysicalKeycode = key, Pressed = false }, true);
    }

    private async Task HealthHotkeyAsync()
    {
        MenuSettings.ResetHotkeysToDefaults();
        var pk = MenuSettings.GetHotkey(MenuSettings.HotkeyPlantHealthIndex);
        var zk = MenuSettings.GetHotkey(MenuSettings.HotkeyZombieHealthIndex);
        Check("r140 default hotkeys: plant=A zombie=S", pk == Key.A && zk == Key.S, "plant=" + pk + " zombie=" + zk);
        var (scene, _) = await BootBattleAsync("r139_hotkey", "3-1", 21, Picks31);
        Check("r140 hotkeys start OFF", !scene.PlantHealthDisplayEnabled && !scene.ZombieHealthDisplayEnabled,
            "plant=" + scene.PlantHealthDisplayEnabled + " zombie=" + scene.ZombieHealthDisplayEnabled);
        PushHotkey(Key.A);
        await Frames(1);
        Check("r140 A opens only plant health", scene.PlantHealthDisplayEnabled && !scene.ZombieHealthDisplayEnabled,
            "plant=" + scene.PlantHealthDisplayEnabled + " zombie=" + scene.ZombieHealthDisplayEnabled);
        PushHotkey(Key.A);
        await Frames(1);
        Check("r140 second A closes plant health", !scene.PlantHealthDisplayEnabled && !scene.ZombieHealthDisplayEnabled,
            "plant=" + scene.PlantHealthDisplayEnabled + " zombie=" + scene.ZombieHealthDisplayEnabled);
        PushHotkey(Key.S);
        await Frames(1);
        Check("r140 S opens only zombie health", !scene.PlantHealthDisplayEnabled && scene.ZombieHealthDisplayEnabled,
            "plant=" + scene.PlantHealthDisplayEnabled + " zombie=" + scene.ZombieHealthDisplayEnabled);
        PushHotkey(Key.S);
        await Frames(1);
        Check("r140 second S closes zombie health", !scene.PlantHealthDisplayEnabled && !scene.ZombieHealthDisplayEnabled,
            "plant=" + scene.PlantHealthDisplayEnabled + " zombie=" + scene.ZombieHealthDisplayEnabled);
        var conflict = MenuSettings.BindHotkey(MenuSettings.HotkeyPlantHealthIndex, Key.P);
        Check("r140 rebind plant health to P", conflict < 0 && MenuSettings.GetHotkey(MenuSettings.HotkeyPlantHealthIndex) == Key.P,
            "conflict=" + conflict + " key=" + MenuSettings.GetHotkey(MenuSettings.HotkeyPlantHealthIndex));
        PushHotkey(Key.A);
        await Frames(1);
        Check("r140 old A is dead after rebind to P", !scene.PlantHealthDisplayEnabled,
            "plant=" + scene.PlantHealthDisplayEnabled);
        PushHotkey(Key.P);
        await Frames(1);
        Check("r140 rebound P opens plant health", scene.PlantHealthDisplayEnabled && !scene.ZombieHealthDisplayEnabled,
            "plant=" + scene.PlantHealthDisplayEnabled);
        PushHotkey(Key.P);
        await Frames(1);
        Check("r140 rebound P closes plant health", !scene.PlantHealthDisplayEnabled,
            "plant=" + scene.PlantHealthDisplayEnabled);
        MenuSettings.ResetHotkeysToDefaults();
        scene.QueueFree();
        await Frames(4);
    }
}
