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
using PVZGodotZP.Presentation.Combat;
using PVZGodotZP.Presentation.Reanim;

namespace PVZGodotZP.Dev;

/// <summary>
/// r122 real-window audit probe for the four world-3 zombie families (Z_12..Z_15) and the
/// Z_01..Z_04 pool ducky/whitewater regressions. Every check runs against a real LevelScene
/// (real LevelRuntime, real ReanimPlayer, real viewport screenshots).
/// </summary>
public partial class R122ZombieAnimAuditProbe : Node2D
{
    private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;
    private string _outDir = "work/r122-probe";
    private string _tag = "run";
    private string _level = "3-1";
    private int _passed;
    private int _failed;
    private Image? _lastShot;
    private ReanimAssetLibrary _lib = null!;
    private LevelScene? _scene;
    private LevelRuntime? _rt;
    private ActorSceneBridge? _bridge;
    private string _screen = string.Empty;

    private static string F(float v) => v.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);
    private static string V(Vector2 v) => $"({F(v.X)},{F(v.Y)})";
    private void Check(string name, bool ok, string detail = "")
    {
        if (ok) _passed++; else _failed++;
        GD.Print((ok ? "R122 PASS " : "R122 FAIL ") + name + (detail.Length > 0 ? " detail=" + detail : ""));
    }
    private static void Log(string text) => GD.Print("R122 META " + text);
    private static void Info(string text) => GD.Print("R122 NOTE " + text);
    private async Task Frames(int n) { for (var i = 0; i < n; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); }
    private static T Fld<T>(object o, string name) => (T)o.GetType().GetField(name, Flags)!.GetValue(o)!;
    private static void SetFld(object o, string name, object? value) => o.GetType().GetField(name, Flags)!.SetValue(o, value);
    private static LevelRuntime Runtime(LevelScene s) => Fld<LevelRuntime>(s, "_runtime");
    private static ActorSceneBridge Bridge(LevelRuntime rt) => (ActorSceneBridge)rt.Bridge;
    private static GroundShadowLayer ShadowLayer(LevelRuntime rt) => Fld<GroundShadowLayer>(rt.Bridge, "_groundShadows");
    private static Actor? NodeFor(LevelRuntime rt, long handle)
    {
        var dict = (System.Collections.IDictionary)typeof(ActorSceneBridge).GetField("_actors", Flags)!.GetValue(rt.Bridge)!;
        foreach (var value in dict.Values) if (value is Actor a && a.State.Handle == handle) return a;
        return null;
    }
    private static IReadOnlyList<ActorSnapshot> Snap(LevelRuntime rt) => ((IActorCombatBridge)rt.Bridge).SnapshotActors();
    private static ZombieActor? ZActor(LevelRuntime rt, long handle) => NodeFor(rt, handle) as ZombieActor;
    private static void SetMind(ActorInstance st, bool v) => typeof(ActorInstance).GetProperty("MindControlled", Flags)!.GetSetMethod(true)!.Invoke(st, new object[] { v });
    private static int Slot(LevelRuntime rt, string seed)
    {
        for (var i = 0; i < rt.BattleCards.Count; i++)
            if (string.Equals(rt.BattleCards[i].SeedId, seed, StringComparison.Ordinal)) return i;
        return -1;
    }

    private static int KillAllZombies(LevelRuntime rt)
    {
        if (rt.Bridge is not IActorCombatBridge combat) return 0;
        var n = 0;
        foreach (var s in combat.SnapshotActors().ToList())
            if (s.IsZombie && (s.IsAlive || !s.MowerSquashStarted) && combat.KillActorWithLoot(s.Handle)) n++;
        return n;
    }
    private async Task ClearZombies(LevelRuntime rt)
    {
        for (var i = 0; i < 8; i++)
        {
            KillAllZombies(rt);
            rt.Step();
            await Frames(1);
            if (Bridge(rt).OnBoardZombieCount == 0) break;
        }
        rt.Step(); await Frames(1);
    }

    private string WriteProfile(string name, LevelDef level, IReadOnlyList<string>? unlocks = null)
    {
        var u = unlocks?.ToList() ?? level.Definition.SeedBank?.Chooser?.Pool?.ToList() ?? new List<string>();
        if (!u.Contains("SHOVEL")) u.Add("SHOVEL");
        var payload = new Dictionary<string, object?>
        {
            ["Name"] = name, ["Language"] = "zh-Hans", ["Level"] = Math.Min(50, level.Definition.Index + 1),
            ["Unlocks"] = u, ["AdventureFinished"] = false, ["Purchases"] = 0,
            ["StorePurchases"] = new Dictionary<string, int> { ["POOL_CLEANER"] = 1 },
        };
        var dir = Path.Combine(_outDir, "profiles");
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, name + ".json");
        File.WriteAllText(path, JsonSerializer.Serialize(payload));
        return path;
    }

    private async Task<Image?> Capture(string name)
    {
        await Frames(2);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        var image = GetViewport().GetTexture()?.GetImage();
        if (image == null) { Check("capture " + name, false, "no viewport image"); return null; }
        _lastShot = image;
        var path = Path.Combine(_outDir, _tag + "_" + name + ".png");
        var err = image.SavePng(path);
        Check("capture " + name, err == Error.Ok && File.Exists(path), $"path={path} size={image.GetWidth()}x{image.GetHeight()}");
        return image;
    }

    private static (int Count, int MinX, int MinY, int MaxX, int MaxY) PixelDiff(Image a, Image b, int threshold = 12)
    {
        if (a.GetWidth() != b.GetWidth() || a.GetHeight() != b.GetHeight()) return (0, 0, 0, 0, 0);
        var count = 0; int minX = int.MaxValue, minY = int.MaxValue, maxX = -1, maxY = -1;
        for (var y = 0; y < a.GetHeight(); y++)
        for (var x = 0; x < a.GetWidth(); x++)
        {
            var ca = a.GetPixel(x, y); var cb = b.GetPixel(x, y);
            var d = MathF.Abs(ca.R - cb.R) + MathF.Abs(ca.G - cb.G) + MathF.Abs(ca.B - cb.B) + MathF.Abs(ca.A - cb.A);
            if (d * 255f > threshold) { count++; if (x < minX) minX = x; if (y < minY) minY = y; if (x > maxX) maxX = x; if (y > maxY) maxY = y; }
        }
        return (count, minX == int.MaxValue ? 0 : minX, minY == int.MaxValue ? 0 : minY, maxX, maxY);
    }

    private async Task<(int Count, int MinX, int MinY, int MaxX, int MaxY)> MeasureHidden(Image? with, Action hide, Action restore, string what)
    {
        hide();
        var without = await Capture(what + "_without");
        restore();
        await Frames(1);
        if (with is null || without is null) return (0, 0, 0, 0, 0);
        return PixelDiff(with, without);
    }

    private static void ConfirmThroughScene(LevelScene scene, IReadOnlyList<string> picks)
    {
        var confirm = typeof(LevelScene).GetMethod("ConfirmChooser", Flags, null, new[] { typeof(IReadOnlyList<string>) }, null)!;
        confirm.Invoke(scene, new object[] { picks });
        typeof(LevelScene).GetMethod("AdvanceChooserForTest", Flags)!.Invoke(scene, new object[] { 200 });
    }

    private async Task<(LevelScene? Scene, LevelRuntime? Runtime)> OpenBattle(LevelDef level, IReadOnlyList<string>? picks = null)
    {
        OS.SetEnvironment("PVZ_PROFILE_PATH", WriteProfile("r122_" + _tag, level));
        var packed = GD.Load<PackedScene>("res://src/Scenes/LevelScene.tscn") ?? throw new Exception("LevelScene missing");
        var scene = packed.Instantiate<LevelScene>();
        typeof(LevelScene).GetField("_levelId", Flags)!.SetValue(scene, _level);
        AddChild(scene);
        await Frames(3);
        var runtimeField = typeof(LevelScene).GetField("_runtime", Flags)!.GetValue(scene);
        if (runtimeField is not LevelRuntime rt) return (scene, null);
        var guard = 0;
        while (rt.Phase != LevelPhase.Chooser && rt.Phase != LevelPhase.Battle && guard++ < 100000)
        {
            if (rt.DaveTimelineFrozen) rt.DevSkipDaveToIdle();
            rt.Step();
        }
        if (rt.Phase == LevelPhase.Chooser)
        {
            var pool = level.Definition.SeedBank?.Chooser?.Pool ?? new List<string>();
            var required = Math.Max(1, Math.Min(pool.Count, level.Definition.SeedBank?.Chooser?.Required ?? 6));
            ConfirmThroughScene(scene, picks ?? pool.Take(required).ToArray());
        }
        guard = 0;
        while (rt.Phase != LevelPhase.Battle && guard++ < 100000)
        {
            if (rt.DaveTimelineFrozen) rt.DevSkipDaveToIdle();
            rt.Step();
        }
        return (scene, rt);
    }

    private static (int Handle, ZombieActor? Actor) SpawnZ(LevelRuntime rt, string id, float x, int row, bool preview = false, bool ai = true)
    {
        var bridge = Bridge(rt);
        var y = BoardGeometry.GetZombiePosYBasedOnRow(x, row, rt.Plan.Terrain);
        var h = bridge.Spawn(new ActorSpawnRequest(id, x, y, row, ai, preview, string.Empty, Array.Empty<string>()));
        return ((int)h.Id, NodeFor(rt, h.Id) as ZombieActor);
    }
    private static void FinishMower(LevelRuntime rt, int row)
    {
        var mowers = Fld<Dictionary<int, MowerRuntime>>(rt, "_mowers");
        if (mowers.TryGetValue(row, out var m)) m.Phase = MowerPhase.Finished;
    }

    public override void _Ready()
    {
        foreach (var arg in OS.GetCmdlineUserArgs())
        {
            if (arg.StartsWith("--out=", StringComparison.Ordinal)) _outDir = arg[6..];
            else if (arg.StartsWith("--tag=", StringComparison.Ordinal)) _tag = arg[6..];
            else if (arg.StartsWith("--level=", StringComparison.Ordinal)) _level = arg[8..];
        }
        _outDir = Path.GetFullPath(_outDir);
        _ = RunAsync();
    }

    private async Task RunAsync()
    {
        try
        {
            Directory.CreateDirectory(_outDir);
            Engine.TimeScale = 0.0; GetTree().Paused = false;
            _lib = new ReanimAssetLibrary("res://assets_local/generated/startup_slice/reanim");
            var data = GameDataLoader.LoadEmbedded();
            var level = data.Levels.FirstOrDefault(l => l.Definition.Id == _level) ?? throw new Exception("missing level " + _level);
            _screen = $"display={DisplayServer.WindowGetSize().X}x{DisplayServer.WindowGetSize().Y} viewport={GetViewport().GetVisibleRect().Size.X}x{GetViewport().GetVisibleRect().Size.Y}";
            Log($"start level={_level} tag={_tag} {_screen} timeScale={Engine.TimeScale}");
            CheckDefinitions();
            var picks = new[] { "LILY_PAD", "PEASHOOTER", "SUNFLOWER", "CHERRY_BOMB", "WALL_NUT", "SNOW_PEA" };
            (_scene, _rt) = await OpenBattle(level, picks);
            if (_rt is null) { Check("battle opened " + _level, false, "runtime null"); return; }
            _bridge = Bridge(_rt);
            // Stop new waves while the audit steps hundreds of ticks through phase timelines.
            SetFld(_rt, "_waveCountdown", 100000000); SetFld(_rt, "_waveCountdownStart", 100000000); SetFld(_rt, "_zombieHealthToNextWave", -1);
            Check($"battle reached {_level} terrain={_rt.Plan.Terrain}", _rt.Phase == LevelPhase.Battle && _rt.Plan.Terrain == TerrainKind.Pool);
            var guard = 0; while (_rt.MowerPhaseFor(1) != MowerPhase.Idle && guard++ < 3000) _rt.Step();
            await ClearZombies(_rt);

            await RunShadowChecks();
            await RunSnorkelChecks();
            await RunDolphinChecks();
            await RunZamboniChecks();
            await RunBobsledChecks();
            await RunDuckyRegressionCheck();
        }
        catch (Exception ex)
        {
            Check("probe completed without unhandled exception", false, ex.GetType().Name + ": " + ex.Message + "\n" + ex.StackTrace);
        }
        finally
        {
            Log($"SUMMARY tag={_tag} level={_level} {_screen} pass={_passed} fail={_failed}");
            await Frames(2);
            GetTree().Quit(_failed == 0 ? 0 : 1);
        }
    }

    private void CheckDefinitions()
    {
        var specs = new (string Name, float Fps, int Frames, int Tracks, (string Name, int Start, int End)[] Anims)[]
        {
            ("Zombie_snorkle", 12f, 249, 31, new[] { ("anim_idle",0,21), ("anim_walk",22,58), ("anim_jumpinpool",59,77), ("anim_swim",78,84), ("anim_uptoeat",85,96), ("anim_eat",97,121), ("anim_death",122,156) }),
            ("Zombie_zamboni", 30f, 62, 24, new[] { ("anim_drive",0,12), ("anim_wheelie1",13,28), ("anim_wheelie2",29,61) }),
            ("Zombie_bobsled", 12f, 176, 26, new[] { ("anim_idle",0,14), ("anim_walk",15,53), ("anim_push",54,77), ("anim_jump",78,101), ("anim_death",102,133), ("anim_eat",134,175) }),
            ("Zombie_dolphinrider", 12f, 289, 40, new[] { ("anim_idle",0,14), ("anim_walkdolphin",15,53), ("anim_walk",54,92), ("anim_jumpinpool",93,137), ("anim_ride",138,142), ("anim_dolphinjump",143,165), ("anim_eat",166,207), ("anim_swim",208,249), ("anim_death",250,288) }),
            ("Zombie_charred_zamboni", 15f, 54, 12, new[] { ("anim_blink",0,21), ("anim_crumble",22,53) }),
        };
        foreach (var sp in specs)
        {
            try
            {
                var d = _lib.LoadDefinition(sp.Name);
                var bad = new List<string>();
                if (d.Fps != sp.Fps) bad.Add("fps");
                if (d.TimelineFrames != sp.Frames) bad.Add("frames");
                if (d.Tracks.Count != sp.Tracks) bad.Add("tracks");
                foreach (var a in sp.Anims)
                {
                    var an = d.FindAnimation(a.Name);
                    if (an is null || an.StartFrame != a.Start || an.EndFrame != a.End) bad.Add(a.Name);
                }
                Check($"definition {sp.Name} matches original reanim fps/frames/tracks/animation spans", bad.Count == 0, "bad=" + string.Join(",", bad));
                Check($"definition {sp.Name} every track/image symbol resolved (no missing texture)", d.MissingImageSymbols.Count == 0, "missing=" + string.Join(",", d.MissingImageSymbols));
                // original track order = JSON index ascending (draw order)
                var ordered = d.Tracks.Select((t, i) => t.Index == i).All(x => x);
                Check($"definition {sp.Name} tracks sorted by original index (draw order)", ordered);
            }
            catch (Exception ex) { Check("load definition " + sp.Name, false, ex.Message); }
        }
        foreach (var (name, track, symbol) in new[] {
            ("Zombie_snorkle", "Zombie_snorkle_outerarm_upper", "IMAGE_REANIM_ZOMBIE_SNORKLE_OUTERARM_UPPER2"),
            ("Zombie_dolphinrider", "Zombie_dolphinrider_outerarm_upper", "IMAGE_REANIM_ZOMBIE_DOLPHINRIDER_OUTERARM_UPPER2") })
        {
            var d = _lib.LoadDefinition(name);
            Check($"{name} arm-drop override symbol exists on upper-arm track", d.FindTrack(track) is not null && d.GetTexture(symbol) is not null);
        }
        {
            var bd = _lib.LoadDefinition("Zombie_bobsled");
            var track = bd.FindTrack("Zombie_dolphinrider_outerarm_upper");
            var ok = track is not null && _lib.RegisterImageAlias(bd, "IMAGE_REANIM_ZOMBIE_BOBSLED_OUTERARM_UPPER2", "reanim/Zombie_bobsled_outerarm_upper2.png") && bd.GetTexture("IMAGE_REANIM_ZOMBIE_BOBSLED_OUTERARM_UPPER2") is not null;
            Check("Zombie_bobsled arm-drop upper-arm track and original UPPER2 overlay image resolve", ok, "track=" + (track is not null));
            Check("Zombie_bobsled damage track set contains all four source arm-hide prefixes", bd.FindTrack("Zombie_outerarm_lower") != null && bd.FindTrack("Zombie_outerarm_hand") != null && bd.FindTrack("Zombie_outerarm_lowereating") != null && bd.FindTrack("Zombie_outerarm_handeating") != null);
        }
        foreach (var img in new[] { "particles/ZombieBobsledHead.png", "particles/ZombieDolphinRiderHead.png" })
            Check($"original drop-head particle image installed: {img}", LimbParticleTextures.Load(img, _lib) is not null);
        Check("Snorkel/Dolphin arm particle source image reanim/Zombie_outerarm_hand.png resolves", LimbParticleTextures.Load("reanim/Zombie_outerarm_hand.png", _lib) is not null);
        Check("Snorkel drop-head particle source image reanim/Zombie_snorkle_head.png resolves", LimbParticleTextures.Load("reanim/Zombie_snorkle_head.png", _lib) is not null);
        Check("Bobsled dropped-arm particle reanim/Zombie_bobsled_outerarm_hand.png resolves", LimbParticleTextures.Load("reanim/Zombie_bobsled_outerarm_hand.png", _lib) is not null);
    }

    private async Task RunShadowChecks()
    {
        var rt = _rt!;
        // ---------- Snorkel deck walking: HAS ground shadow, SNORKEL offsets +35/+5, backward -2
        {
            var s = SpawnZ(rt, "Z_12", 600f, 0); var a = s.Actor!; var st = a.State;
            a.SyncVisualFrame();
            var items = ShadowLayer(rt).Source!().Where(i => i.Kind == GroundShadowKind.Zombie).ToList();
            var it = items.FirstOrDefault(i => i.Row == 0);
            Check("Z_12 deck: state.ShowsGroundShadow true (source HasShadow outside pool)", st.ShowsGroundShadow && st.Definition.Shadow is not null);
            Check("Z_12 deck: ground shadow world X=mPos+35, Y=mPos+97 (DrawShadow SNORKEL +35/+5)", items.Count == 1 && MathF.Abs(it.X - (st.X + 35f)) < 0.05f && MathF.Abs(it.Y - (st.Y + 97f)) < 0.05f, $"item=({F(it.X)},{F(it.Y)}) exp=({F(st.X + 35f)},{F(st.Y + 97f)}) count={items.Count}");
            Check("Z_12 deck: hand-computed world X = state.X + visualRoot(15) + shadow.offset(20)", MathF.Abs(st.Definition.GroundShadowWorldX(st.X) - (st.X + 15f + 20f)) < 0.01f);
            var with = await Capture("shadow_Z12_deck_on");
            var sl = ShadowLayer(rt);
            var diff = await MeasureHidden(with, () => { foreach (var row in sl.RowLayers) row.Visible = false; sl.QueueRedraw(); },
                () => { foreach (var row in sl.RowLayers) row.Visible = true; sl.QueueRedraw(); }, "shadow_Z12_deck_off");
            Check("Z_12 deck: real viewport pixels change when the ground-shadow row layer is hidden (shadow is painted)", diff.Count > 100, $"pixels={diff.Count} bbox=({diff.MinX},{diff.MinY})-({diff.MaxX},{diff.MaxY})");
            SetMind(st, true); a.SyncVisualFrame();
            var back = ShadowLayer(rt).Source!().FirstOrDefault(i => i.Kind == GroundShadowKind.Zombie && i.Row == 0);
            Check("Z_12 mind-controlled: backwards shadow X=mPos-2 (source -2 branch), Y unchanged", MathF.Abs(back.X - (st.X - 2f)) < 0.05f && MathF.Abs(back.Y - (st.Y + 97f)) < 0.05f, $"back=({F(back.X)},{F(back.Y)})");
            SetMind(st, false);
            await ClearZombies(rt);
        }
        // ---------- Dolphin Rider deck walking: +19/+11, backwards +15
        {
            var s = SpawnZ(rt, "Z_15", 600f, 0); var a = s.Actor!; var st = a.State;
            a.SyncVisualFrame();
            var items = ShadowLayer(rt).Source!().Where(i => i.Kind == GroundShadowKind.Zombie).ToList();
            var it = items.FirstOrDefault(i => i.Row == 0);
            Check("Z_15 deck: state.ShowsGroundShadow true and shadow declared", st.ShowsGroundShadow && st.Definition.Shadow is not null);
            Check("Z_15 deck: ground shadow world X=mPos+19, Y=mPos+103 (DrawShadow DOLPHIN_RIDER +19/+11)", items.Count == 1 && MathF.Abs(it.X - (st.X + 19f)) < 0.05f && MathF.Abs(it.Y - (st.Y + 103f)) < 0.05f, $"item=({F(it.X)},{F(it.Y)}) exp=({F(st.X + 19f)},{F(st.Y + 103f)}) count={items.Count}");
            var with = await Capture("shadow_Z15_deck_on");
            var sl = ShadowLayer(rt);
            var diff = await MeasureHidden(with, () => { foreach (var row in sl.RowLayers) row.Visible = false; sl.QueueRedraw(); },
                () => { foreach (var row in sl.RowLayers) row.Visible = true; sl.QueueRedraw(); }, "shadow_Z15_deck_off");
            Check("Z_15 deck: real viewport pixels change when the ground-shadow row layer is hidden", diff.Count > 100, $"pixels={diff.Count} bbox=({diff.MinX},{diff.MinY})-({diff.MaxX},{diff.MaxY})");
            SetMind(st, true); a.SyncVisualFrame();
            var back = ShadowLayer(rt).Source!().FirstOrDefault(i => i.Kind == GroundShadowKind.Zombie && i.Row == 0);
            Check("Z_15 mind-controlled: backwards shadow X=mPos+15 (source +15 branch), Y unchanged", MathF.Abs(back.X - (st.X + 15f)) < 0.05f && MathF.Abs(back.Y - (st.Y + 103f)) < 0.05f, $"back=({F(back.X)},{F(back.Y)})");
            SetMind(st, false);
            await ClearZombies(rt);
        }
        // ---------- Zamboni: no ground shadow ever (HasShadow false for ZOMBIE_ZAMBONI)
        {
            var s = SpawnZ(rt, "Z_13", 520f, 1); var a = s.Actor!; var st = a.State;
            a.SyncVisualFrame();
            var items = ShadowLayer(rt).Source!().Where(i => i.Kind == GroundShadowKind.Zombie).ToList();
            Check("Z_13 Zamboni: no shadow definition / ShowsGroundShadow false / zero ground shadow items", st.Definition.Shadow is null && !st.ShowsGroundShadow && items.Count == 0, $"defShadow={(st.Definition.Shadow is null ? "null" : "set")} shows={st.ShowsGroundShadow} items={items.Count}");
            var with = await Capture("shadow_Z13_on");
            var sl = ShadowLayer(rt);
            foreach (var row in sl.RowLayers) row.Visible = false; sl.QueueRedraw();
            var without = await Capture("shadow_Z13_layerhidden");
            foreach (var row in sl.RowLayers) row.Visible = true; sl.QueueRedraw();
            var diff = (with is null || without is null) ? (0, 0, 0, 0, 0) : PixelDiff(with, without);
            Check("Z_13 Zamboni: hiding the whole ground-shadow layer changes zero pixels (no spurious shadow drawn)", diff.Item1 == 0, $"pixels={diff.Item1}");
            await ClearZombies(rt);
        }
        // ---------- Bobsled team shadows incl. -altitude, mind-control backwards, Boarding suppression
        {
            var iceMin = Fld<float[]>(rt, "_iceMinX"); iceMin[1] = -200f; rt.SetIceTimer(1, 100000);
            var s = SpawnZ(rt, "Z_14", 620f, 1); var lead = s.Actor!;
            rt.Step(); await Frames(1);
            var team = TeamActors(rt).OrderBy(t => t.State.BobsledSlot).ToList();
            Check("Z_14 team formed (4 members, slots 0..3)", team.Count == 4 && team[0].State.BobsledSlot == 0 && team[3].State.BobsledSlot == 3, $"n={team.Count}");
            if (team.Count == 4)
            {
                foreach (var m in team) m.SyncVisualFrame();
                var items = ShadowLayer(rt).Source!().Where(i => i.Kind == GroundShadowKind.Zombie).ToList();
                var ok = items.Count == 4;
                var detail = new List<string>();
                foreach (var m in team)
                {
                    var st = m.State; var it = items.FirstOrDefault(i => i.Row == st.Row && MathF.Abs(i.X - (st.X + 20f)) < 0.05f);
                    var expY = st.Y + st.Definition.VisualRootOffsetY + st.Definition.Shadow!.OffsetY - st.Altitude;
                    ok &= MathF.Abs(it.Y - expY) < 0.05f && MathF.Abs(expY - (st.Y + 93f - st.Altitude)) < 0.01f;
                    detail.Add($"slot{st.BobsledSlot} alt={F(st.Altitude)} itemY={F(it.Y)} expY={F(expY)}");
                }
                Check("Z_14 sliding: 4 shadows at world X=mPos+20, Y=mPos+93-altitude (leader 103, f0/f2 84, f1 100)", ok, string.Join("; ", detail));
                var leader = team[0]; SetMind(leader.State, true); leader.SyncVisualFrame();
                var back = ShadowLayer(rt).Source!().First(i => i.Kind == GroundShadowKind.Zombie && i.Row == leader.State.Row && Math.Abs(i.X - (leader.State.X + 13f)) < 0.05f);
                Check("Z_14 mind-controlled leader: backwards shadow X=mPos+13 (source +13 branch)", back.X > 0f);
                SetMind(leader.State, false); leader.SyncVisualFrame();
                await Capture("bobsled_sliding_shadow_and_sled");
                // Walk to the boarding phase (500-tick slide); no shadows for all four.
                var g = 0; while (team.Any(t => t.State.BobsledState == (int)BobsledPhase.Sliding) && g++ < 700) rt.Step();
                foreach (var m in team) m.SyncVisualFrame();
                var items2 = ShadowLayer(rt).Source!().Where(i => i.Kind == GroundShadowKind.Zombie).ToList();
                Check("Z_14 BOARDING: source HasShadow false -> no ground shadow item for any of the 4 members", team.All(t => !t.State.ShowsGroundShadow) && items2.Count(i => i.Row == team[0].State.Row) == 0, $"shows={string.Join(",", team.Select(t => t.State.ShowsGroundShadow))} items={items2.Count}");
                await Capture("bobsled_boarding_no_shadow");
            }
            await ClearZombies(rt);
        }
    }
}