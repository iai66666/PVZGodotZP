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
using PVZGodotZP.Presentation.Reanim;

namespace PVZGodotZP.Dev;

/// <summary>
/// r133 three user-reported mushroom visual issues, real 3-1 / night window with explicit
/// 100 Hz simulation stepping. It records before/after PNGs and checks source-derived frame
/// spans, lifecycle (sleep -> wake -> resleep), growth and Scaredy threat states.
/// This probe never edits assets; oracle frame ranges are recomputed from the original
/// Reanimation::FindTrackIndex / GetFramesForLayer semantics.
/// </summary>
public partial class R133MushroomProbe : Node2D
{
    private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;
    private string _outDir = "work/r133-probe";
    private string _tag = "r133";
    private uint _seed = 20261213u;
    private int _passed, _failed;
    private static string F(float v) => v.ToString("0.###", CultureInfo.InvariantCulture);

    private void Check(string name, bool ok, string detail = "")
    {
        if (ok) _passed++; else _failed++;
        var line = (ok ? "R133 PASS " : "R133 FAIL ") + name + (detail.Length > 0 ? " detail=" + detail : "");
        GD.Print(line);
        if (!ok) GD.PrintErr(line);
    }

    private void L(string s) => GD.Print("R133 LOG " + s);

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
            else if (arg.StartsWith("--seed=", StringComparison.Ordinal)) _seed = uint.Parse(arg[7..]);
        }
        _outDir = Path.GetFullPath(_outDir);
        _ = RunAsync();
    }

    private async Task Shot(string name)
    {
        await Frames(2);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        var image = GetViewport().GetTexture()?.GetImage();
        if (image == null) { Check("capture " + name, false, "no viewport image"); return; }
        var path = Path.Combine(_outDir, _tag + "_" + name + ".png");
        var err = image.SavePng(path);
        Check("capture " + name, err == Error.Ok && File.Exists(path), "size=" + image.GetWidth() + "x" + image.GetHeight());
        L("shot " + path + " " + image.GetWidth() + "x" + image.GetHeight());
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

    private static LevelRuntime Runtime(LevelScene s) => Fld<LevelRuntime>(s, "_runtime");
    private static string Describe(LevelRuntime rt) => "phase=" + rt.Phase + " tick=" + rt.Tick + " btick=" + rt.BattleTick + " wave=" + rt.WaveIndex + "/" + rt.WaveCount + " seed=" + rt.Seed + " sun=" + rt.Sun;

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

    private static (long Handle, ActorInstance? State) PlantAt(LevelRuntime rt, int col, int row)
    {
        var x = BoardGeometry.GridToPixelX(col);
        foreach (var s in Snap(rt))
            // SunShroom and PuffShroom apply the original +/-jitter to State.X/Y after planting,
            // so identify the cell by its 80px column slot, not exact center equality.
            if (s.IsPlant && s.IsAlive && s.Row == row && Math.Abs(s.X - x) < 30f)
                return (s.Handle, StateOf(rt, s.Handle));
        return (0, null);
    }

    private string WriteProfile(string name, int levelOrdinal, IReadOnlyList<string> unlocks, string language = "zh-Hans")
    {
        var list = unlocks.ToList();
        if (!list.Contains("SHOVEL")) list.Add("SHOVEL");
        var payload = new Dictionary<string, object?>
        {
            ["Name"] = name, ["Language"] = language, ["Level"] = levelOrdinal, ["Unlocks"] = list,
            ["AdventureFinished"] = false, ["Purchases"] = 0,
        };
        var dir = Path.Combine(_outDir, "profiles");
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, name + ".json");
        File.WriteAllText(path, JsonSerializer.Serialize(payload));
        return path;
    }

    private async Task<(LevelScene Scene, LevelRuntime Runtime)> BootAsync(string levelId)
    {
        var packed = GD.Load<PackedScene>("res://src/Scenes/LevelScene.tscn") ?? throw new Exception("LevelScene missing");
        var scene = packed.Instantiate<LevelScene>();
        typeof(LevelScene).GetField("_levelId", Flags)!.SetValue(scene, levelId);
        typeof(LevelScene).GetField("_seed", Flags)!.SetValue(scene, _seed);
        AddChild(scene);
        await Frames(3);
        return (scene, Runtime(scene));
    }

    private async Task ConfirmChooserAndBattle(LevelScene scene, LevelRuntime rt, IReadOnlyList<string> picks)
    {
        if (rt.Phase == LevelPhase.Intro) rt.SkipIntro();
        var guard = 0;
        while (rt.Phase != LevelPhase.Chooser && rt.Phase != LevelPhase.Battle && guard++ < 100000) rt.Step();
        if (rt.Phase == LevelPhase.Chooser) ConfirmThroughScene(scene, picks);
        guard = 0;
        while (rt.Phase != LevelPhase.Battle && guard++ < 100000) rt.Step();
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

    private static readonly string[] AllImplementedPlants =
    {
        "PEASHOOTER", "SUNFLOWER", "CHERRY_BOMB", "WALL_NUT", "POTATO_MINE", "SNOW_PEA", "CHOMPER", "REPEATER",
        "PUFF_SHROOM", "SUN_SHROOM", "FUME_SHROOM", "GRAVE_BUSTER", "HYPNO_SHROOM", "SCAREDY_SHROOM", "ICE_SHROOM",
        "DOOM_SHROOM", "LILY_PAD", "SQUASH", "THREEPEATER", "TANGLE_KELP", "JALAPENO", "SPIKEWEED", "TORCHWOOD", "TALL_NUT",
    };

    private static readonly string[] Picks =
    {
        "SUN_SHROOM", "SCAREDY_SHROOM", "DOOM_SHROOM", "PUFF_SHROOM", "FUME_SHROOM", "HYPNO_SHROOM", "ICE_SHROOM",
        "SUNFLOWER", "PEASHOOTER", "WALL_NUT",
    };

    private async Task<(LevelScene Scene, LevelRuntime Runtime)> BootBattleAsync(string levelId, string tag)
    {
        OS.SetEnvironment("PVZ_PROFILE_PATH", WriteProfile("r133_" + tag + "_" + _tag, 49, AllImplementedPlants));
        var (scene, rt) = await BootAsync(levelId);
        await ConfirmChooserAndBattle(scene, rt, Picks);
        Check(levelId + " real Battle with 10 cards", rt.Phase == LevelPhase.Battle && rt.BattleCards.Count == 10, Describe(rt));
        FreezeWaves(rt);
        SetFld(rt, "_battleSun", 999999);
        for (var r = 0; r < 6; r++) FinishMower(rt, r);
        return (scene, rt);
    }

    private async Task<bool> PlantAsync(LevelScene scene, LevelRuntime rt, string seed, int col, int row)
    {
        var slot = Slot(rt, seed);
        if (slot < 0) { Check("slot " + seed, false, "no such battle card"); return false; }
        rt.BattleCards[slot].CooldownTicks = 0;
        var ok = rt.TryPlant(slot, col, row);
        await Frames(2);
        return ok;
    }

    private async Task IsolatedPairAsync(LevelScene scene, LevelRuntime rt, long targetHandle, string name, bool bodyOnly)
    {
        var all = Snap(rt).Where(s => s.IsPlant && s.IsAlive).Select(s => ActorNode(scene, s.Handle)).Where(a => a != null).Cast<Actor>().ToList();
        var target = ActorNode(scene, targetHandle);
        if (target == null) { Check("isolated " + name, false, "no target actor"); return; }
        foreach (var a in all) if (!ReferenceEquals(a, target)) a.Visible = false;
        var wasProcessing = target.IsProcessing();
        target.SetProcess(false);
        PlantActor? plant = target as PlantActor;
        ActorShadow? shadow = null;
        bool zzzWasVisible = false;
        if (bodyOnly && plant?.Sprite != null)
        {
            shadow = ShadowOf(plant.Sprite);
            if (shadow != null) shadow.Visible = false;
            if (plant.SleepReanimation != null) { zzzWasVisible = plant.SleepReanimation.Visible; plant.SleepReanimation.Visible = false; }
        }
        target.Visible = true;
        await Frames(2);
        await Shot(name + "_on");
        target.Visible = false;
        await Shot(name + "_bg");
        target.Visible = true;
        if (shadow != null) shadow.Visible = true;
        if (plant?.SleepReanimation != null) plant.SleepReanimation.Visible = zzzWasVisible;
        target.SetProcess(wasProcessing);
        foreach (var a in all) a.Visible = true;
        await Frames(1);
    }

    private ActorShadow? ShadowOf(ActorSprite? sprite)
    {
        if (sprite == null) return null;
        foreach (var child in sprite.GetChildren())
            if (child is ActorShadow sh) return sh;
        return null;
    }

    private string ActorLine(LevelScene scene, LevelRuntime rt, string seed, int col, int row)
    {
        var (h, st) = PlantAt(rt, col, row);
        var n = ActorNode(scene, h);
        var sp = n?.Sprite;
        var b = sp?.Body;
        var sh = ShadowOf(sp);
        var an = b?.CurrentAnimation;
        return seed + "@" + col + "," + row + " handle=" + h + " state=" + (st == null ? "null" : st.Definition.LegacyId + "/sleep=" + st.Sleeping + "/state=" + st.State + "/bodyfps=" + F(st.BodyAnimationRateFps))
            + " actor=(" + F(n?.Position.X ?? -1) + "," + F(n?.Position.Y ?? -1) + ") sprite=(" + F(sp?.Position.X ?? 0) + "," + F(sp?.Position.Y ?? 0) + ")"
            + " bodyAnim=" + (an == null ? "null" : an.Name + "[" + an.StartFrame + ".." + an.EndFrame + "]#" + an.FrameCount) + " cursor=" + F(b?.Cursor ?? 0) + " global=" + (b?.CurrentGlobalFrame ?? -1)
            + " speed=" + F(b?.Speed ?? 0) + " visible=[" + string.Join(",", b?.GetVisibleTrackNames() ?? new List<string>()) + "]"
            + " shadow=" + (sh == null ? "MISSING" : "pos=" + F(sh.Position.X) + "," + F(sh.Position.Y) + " off=" + F(st?.Definition.Shadow?.OffsetX ?? float.NaN) + "," + F(st?.Definition.Shadow?.OffsetY ?? float.NaN));
    }

    private static (int Start, int End) FirstVisibleTrackRange(ReanimDefinition def, string trackName)
    {
        foreach (var t in def.Tracks)
        {
            if (!string.Equals(t.Name, trackName, StringComparison.OrdinalIgnoreCase)) continue;
            int first = -1, last = -1;
            for (var i = 0; i < Math.Min(t.Frames.Length, def.TimelineFrames); i++)
            {
                if (t.Frames[i].F < 0f) continue;
                if (first < 0) first = i;
                last = i;
            }
            return (first, last);
        }
        return (-1, -1);
    }

    private void RunAssetRules()
    {
        var dir = ProjectSettings.GlobalizePath("res://assets_local/generated/startup_slice/reanim/json");
        foreach (var n in new[] { "SunShroom", "ScaredyShroom", "DoomShroom", "Puffshroom", "Fumeshroom", "Hypnoshroom", "Iceshroom" })
        {
            var def = ReanimDefinitionLoader.LoadFile(Path.Combine(dir, n + ".json"));
            var firstRange = FirstVisibleTrackRange(def, "anim_sleep");
            var anim = def.FindAnimation("anim_sleep");
            var firstTrack = def.Tracks.FirstOrDefault(t => string.Equals(t.Name, "anim_sleep", StringComparison.OrdinalIgnoreCase));
            var found = def.FindTrack("anim_sleep");
            L("reanim " + n + " timeline=" + def.TimelineFrames + " firstTrack=" + (firstTrack == null ? "null" : "#" + firstTrack.Index) + " FindTrack=" + (found == null ? "null" : "#" + found.Index)
                + " firstRange=" + firstRange.Start + ".." + firstRange.End + " dictAnim=" + (anim == null ? "null" : anim.StartFrame + ".." + anim.EndFrame + "#" + anim.FrameCount)
                + " allSleepTracks=[" + string.Join("; ", def.Tracks.Where(t => string.Equals(t.Name, "anim_sleep", StringComparison.OrdinalIgnoreCase)).Select(t => "#" + t.Index + " " + FirstVisibleTrackRange(def, "anim_sleep"))) + "]");
            if (n == "SunShroom")
            {
                Check("orig FindTrackIndex first match: SunShroom anim_sleep is track #3 (not later #6)", found?.Index == firstTrack!.Index && found!.Index == 3, "found=" + (found?.Index.ToString() ?? "null") + " first=" + firstTrack!.Index);
                Check("orig GetFramesForLayer: SunShroom sleep first track visible span 17..26 (10 frames, no grow/bigidle/bigsleep)",
                    firstRange == (17, 26) && anim != null && anim.StartFrame == 17 && anim.EndFrame == 26 && anim.FrameCount == 10,
                    "range=" + firstRange + " anim=" + anim);
            }
            if (n == "DoomShroom")
            {
                Check("orig sleep span DoomShroom 52..76 (25f at definition fps 12)", anim != null && anim.StartFrame == 52 && anim.EndFrame == 76 && anim.FrameCount == 25, "anim=" + anim);
            }
            if (n == "ScaredyShroom")
            {
                Check("orig sleep span ScaredyShroom first track 70..85 (16f)", anim != null && anim.StartFrame == 70 && anim.EndFrame == 85 && anim.FrameCount == 16, "anim=" + anim);
            }
        }
    }

    private async Task RunDayAsync()
    {
        var (scene, rt) = await BootBattleAsync("3-1", "day");
        // Scaredy is on the second grass row, clear of the seed-bank HUD, beside ordinary
        // plants on the same baseline so its real pixels can be measured without occlusion.
        var placements = new (string Seed, int Col, int Row)[]
        {
            ("SUN_SHROOM", 0, 0), ("PUFF_SHROOM", 5, 0), ("FUME_SHROOM", 6, 0), ("HYPNO_SHROOM", 7, 0), ("ICE_SHROOM", 8, 0),
            ("SUNFLOWER", 0, 1), ("PEASHOOTER", 2, 1), ("WALL_NUT", 4, 1), ("SCAREDY_SHROOM", 6, 1),
            // Row 4 is clear of the seed-bank HUD so the full Doom silhouette is measurable.
            ("DOOM_SHROOM", 4, 4),
        };
        foreach (var p in placements)
        {
            var ok = await PlantAsync(scene, rt, p.Seed, p.Col, p.Row);
            Check("3-1 real plant " + p.Seed + " @" + p.Col + "," + p.Row, ok && PlantAt(rt, p.Col, p.Row).Handle != 0);
        }
        await Frames(2);
        await Shot("day_family_sleepers_initial");
        foreach (var p in placements) L("DAY_INITIAL " + ActorLine(scene, rt, p.Seed, p.Col, p.Row));

        var (sunHandle, sunState) = PlantAt(rt, 0, 0);
        var sunActor = (PlantActor)ActorNode(scene, sunHandle)!;
        var sunBody = sunActor.Sprite!.Body!;
        Check("3-1 P_10 enters day sleep (State.Sleeping=true) with REANIM_SLEEPING Zzz", sunState!.Sleeping && sunActor.SleepReanimation != null && sunActor.SleepReanimation.CurrentAnimation?.Name == "anim_all");
        var (scaredyHandle, _) = PlantAt(rt, 6, 1);
        var scaredyActor = (PlantActor)ActorNode(scene, scaredyHandle)!;
        var scaredyBody = scaredyActor.Sprite!.Body!;
        scaredyBody.AutoAdvance = false;
        Check("P_10 sleeping body uses first anim_sleep range 17..26 only", sunBody.CurrentAnimation?.Name == "anim_sleep" && sunBody.CurrentAnimation.StartFrame == 17 && sunBody.CurrentAnimation.EndFrame == 26 && sunBody.CurrentAnimation.FrameCount == 10,
            "anim=" + sunBody.CurrentAnimation + " visible=" + string.Join(",", sunBody.GetVisibleTrackNames()));
        var zzz0 = sunActor.SleepReanimation!;
        var z0 = zzz0.CurrentGlobalFrame; var zc0 = zzz0.Cursor;
        sunBody.AutoAdvance = false;
        zzz0.AutoAdvance = false;
        var visited = new SortedSet<int>();
        // Source frames 17..26 show exactly these three layers: the sleep cap (anim_sleep),
        // the small face/skin layer and the small head. Their visibility is the small-nap pose;
        // grow/big frames 27..50 omit anim_sleep. (Frame range 17..26 is asserted separately.)
        var smallSleepLayers = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "anim_face", "anim_sleep", "SunShroom_head" };
        var badTicks = 0; var badVisibleTicks = 0; var firstBad = "";
        var seenBadFrames = new HashSet<int>();
        for (var tick = 1; tick <= 2200; tick++)
        {
            rt.Step();
            sunBody.Advance(0.01f);
            if (scaredyBody.HasActiveBlend) scaredyBody.Advance(0.01f); // finish the 20-tick SetSleeping StartBlend
            var cur = sunBody.CurrentAnimation;
            var gf = sunBody.CurrentGlobalFrame;
            visited.Add(gf);
            var vis = sunBody.GetVisibleTrackNames();
            var badVisible = vis.Count != smallSleepLayers.Count || vis.Any(n => !smallSleepLayers.Contains(n));
            if (cur == null || cur.StartFrame != 17 || cur.EndFrame != 26 || gf < 17 || gf > 26) badTicks++;
            if (badVisible) badVisibleTicks++;
            if ((cur == null || cur.StartFrame != 17 || cur.EndFrame != 26 || gf < 17 || gf > 26 || badVisible) && firstBad.Length == 0)
                firstBad = "tick=" + tick + " anim=" + cur + " global=" + gf + " vis=" + string.Join(",", vis) + " cursor=" + F(sunBody.Cursor);
            if ((gf >= 27 || badVisible) && seenBadFrames.Add(gf) && seenBadFrames.Count <= 4)
                await Shot("day_sun_BAD_frame_" + gf);
            if (tick is 10 or 100 or 500 or 1000 or 1500 or 2200)
                L("SUN_TICK tick=" + tick + " anim=" + cur + " cursor=" + F(sunBody.Cursor) + " global=" + gf + " vis=" + string.Join(",", vis) + " zzzCursor=" + F(zzz0.Cursor) + " zzzGlobal=" + zzz0.CurrentGlobalFrame + " zzzSpeed=" + F(zzz0.Speed));
        }
        var visitText = string.Join(",", visited);
        Check("P_10 2200 x 100Hz ticks: body animation stays anim_sleep[17..26] and global frame stays 17..26", badTicks == 0, "badTicks=" + badTicks + " visited=" + visitText + " firstBad=" + firstBad);
        Check("P_10 2200 ticks: visible layers are exactly the small-nap set anim_face+anim_sleep+SunShroom_head (never the grow/big composition missing the sleep cap)", badVisibleTicks == 0, "badVisibleTicks=" + badVisibleTicks + " firstBad=" + firstBad);
        Check("P_10 2200 ticks: small-sleep loop visits every true before-frame 17..25 and interpolates toward frame 26 (never grow frames)", visited.SetEquals(Enumerable.Range(17, 9)), "visited=" + visitText);
        Check("P_10 Zzz keeps its own REANIM_SLEEPING anim_all player and advances during the 2200 ticks", ReferenceEquals(sunActor.SleepReanimation, zzz0) && zzz0.CurrentAnimation?.Name == "anim_all" && zzz0.CurrentGlobalFrame != z0 && zzz0.Cursor != zc0,
            "z0=" + z0 + " z1=" + zzz0.CurrentGlobalFrame + " c0=" + F(zc0) + " c1=" + F(zzz0.Cursor) + " rate=" + F((sunState.SleepAnimationRateFps)));
        await Shot("day_sun_after2200_still_small_sleep");
        L("SUN_AFTER2200 " + ActorLine(scene, rt, "SUN_SHROOM", 0, 0));
        sunBody.SeekFramePosition(0f);
        await Frames(1);
        await IsolatedPairAsync(scene, rt, sunHandle, "day_sun_small_f17_bodyonly", bodyOnly: true);
        L("SUN_DAY_PURE " + ActorLine(scene, rt, "SUN_SHROOM", 0, 0));
        Check("P_14 day sleep StartBlend(20) has fully finished before pure-pose pixel capture", scaredyBody.MaxBlendCounter == 0 && !scaredyBody.HasActiveBlend, "remaining=" + scaredyBody.MaxBlendCounter);
        scaredyBody.SeekFramePosition(0f);
        await Frames(1);
        await IsolatedPairAsync(scene, rt, scaredyHandle, "day_scaredy_sleep_f70_bodyonly", bodyOnly: true);
        L("SCAREDY_DAY_PURE " + ActorLine(scene, rt, "SCAREDY_SHROOM", 6, 1));

        // Wake through the simulation-owned SetSleeping(false) path, then render the real awake plant.
        var woke = PlantSleepRules.WakeUp(sunState, (IActorHost)rt.Bridge);
        rt.Step();
        await Frames(2);
        var wakeAnim = sunBody.CurrentAnimation;
        Check("P_10 wake consumes SetSleeping(false), drops Zzz, restores anim_idle[5..16] at rolled body rate", woke && !sunState.Sleeping && sunActor.SleepReanimation == null && wakeAnim != null && wakeAnim.Name == "anim_idle" && wakeAnim.StartFrame == 5 && wakeAnim.EndFrame == 16,
            "woke=" + woke + " anim=" + wakeAnim + " sleeping=" + sunState.Sleeping + " zzz=" + (sunActor.SleepReanimation == null ? "null" : "present"));
        await Shot("day_sun_woke_idle");
        L("SUN_WOKE " + ActorLine(scene, rt, "SUN_SHROOM", 0, 0));

        // Re-sleep (Coffee Bean expiry / explicit source operation): still the small sleep range.
        var reslept = PlantSleepRules.SetSleeping(sunState, true, (IActorHost)rt.Bridge);
        rt.Step();
        await Frames(2);
        sunBody = sunActor.Sprite!.Body!;
        Check("P_10 re-sleep returns anim_sleep[17..26] (no stale 17..62 replay)", reslept && sunState.Sleeping && sunBody.CurrentAnimation?.Name == "anim_sleep" && sunBody.CurrentAnimation.StartFrame == 17 && sunBody.CurrentAnimation.EndFrame == 26,
            "reslept=" + reslept + " anim=" + sunBody.CurrentAnimation);
        await Shot("day_sun_reslept");
        L("SUN_RESLEPT " + ActorLine(scene, rt, "SUN_SHROOM", 0, 0));

        // Scaredy sleep screenshot/capture data already in family. Doom: let the 20-tick StartBlend complete,
        // then pose the real player at all 25 local frames for an oracle-by-oracle image strip.
        var (doomHandle, doomState) = PlantAt(rt, 4, 4);
        var doomActor = (PlantActor)ActorNode(scene, doomHandle)!;
        var doomBody = doomActor.Sprite!.Body!;
        doomBody.AutoAdvance = false;
        var blendGuard = 0;
        while (doomBody.MaxBlendCounter > 0 && blendGuard++ < 30) { rt.Step(); doomBody.Advance(0.01f); }
        Check("P_16 day sleep StartBlend(20) has fully finished before pure-pose frame capture", doomBody.MaxBlendCounter == 0 && !doomBody.HasActiveBlend, "remaining=" + doomBody.MaxBlendCounter + " guard=" + blendGuard);
        Check("P_16 sleeping body anim_sleep[52..76] 25f at rolled body rate (not definition 12)",
            doomState!.Sleeping && doomBody.CurrentAnimation?.Name == "anim_sleep" && doomBody.CurrentAnimation.StartFrame == 52 && doomBody.CurrentAnimation.EndFrame == 76 && doomBody.CurrentAnimation.FrameCount == 25,
            "anim=" + doomBody.CurrentAnimation + " fps=" + F(doomState.BodyAnimationRateFps) + " speed=" + F(doomBody.Speed));
        Check("P_16 sleeping tracks: body blob + sleepinghead visible only; head1/head2/head3 hidden", doomBody.GetVisibleTrackNames().OrderBy(x => x).SequenceEqual(new[] { "DoomShroom_body", "DoomShroom_sleepinghead" }),
            "visible=" + string.Join(",", doomBody.GetVisibleTrackNames()));
        var doomFrames = new List<string>();
        for (var k = 0; k <= 24; k++)
        {
            doomBody.SeekFramePosition(k);
            await Frames(1);
            doomFrames.Add(k + ":" + doomBody.CurrentGlobalFrame + ":" + string.Join("+", doomBody.GetVisibleTrackNames()) + ":cur=" + F(doomBody.Cursor));
            await Shot("doom_sleep_f" + k.ToString("00"));
        }
        L("DOOM_FRAMES " + string.Join(" | ", doomFrames));
        // Body-only renders: suppress the sibling Zzz and the actor shadow, keep all other
        // scene nodes identical to the actor-hidden background capture below.
        var doomZzz = doomActor.SleepReanimation;
        var doomShadow = ShadowOf(doomActor.Sprite);
        doomActor.SetProcess(false);
        if (doomZzz != null) doomZzz.Visible = false;
        if (doomShadow != null) doomShadow.Visible = false;
        for (var k = 0; k <= 24; k++)
        {
            doomBody.SeekFramePosition(k);
            await Frames(1);
            await Shot("doom_sleep_bodyonly_f" + k.ToString("00"));
        }
        if (doomZzz != null) doomZzz.Visible = true;
        if (doomShadow != null) doomShadow.Visible = true;
        doomActor.SetProcess(true);
        Check("P_16 local cursor 24 is the last before-frame 75 interpolating to target 76 (not a grown frame)", doomBody.CurrentGlobalFrame == 75 && doomBody.Cursor > 23f && doomBody.Cursor < 24f, "lastBefore=" + doomBody.CurrentGlobalFrame + " cursor=" + F(doomBody.Cursor));
        doomActor.Visible = false;
        await Shot("doom_sleep_bg_actor_hidden");
        doomActor.Visible = true;

        // Real shovel path on the sleeping Sun-shroom, then replant in the same cell.
        var shovelSelected = rt.SelectShovel();
        var shovelDug = shovelSelected && rt.TryUseShovelAt(new Vector2(40f, 120f));
        rt.Step();
        await Frames(2);
        Check("real shovel removes sleeping P_10 from cell (0,0) without waking/crashing", shovelSelected && shovelDug && PlantAt(rt, 0, 0).Handle == 0, "selected=" + shovelSelected + " dug=" + shovelDug + " after=" + PlantAt(rt, 0, 0).Handle);
        await Shot("day_after_shovel_sun_removed");
        var replanted = await PlantAsync(scene, rt, "SUN_SHROOM", 0, 0);
        var (reHandle, reState) = PlantAt(rt, 0, 0);
        var reBody = (ActorNode(scene, reHandle) as PlantActor)?.Sprite?.Body;
        Check("replant P_10 in the same 3-1 cell sleeps again with anim_sleep[17..26]", replanted && reHandle != 0 && reState?.Sleeping == true && reBody?.CurrentAnimation?.Name == "anim_sleep" && reBody.CurrentAnimation.StartFrame == 17 && reBody.CurrentAnimation.EndFrame == 26,
            "handle=" + reHandle + " anim=" + reBody?.CurrentAnimation + " sleeping=" + reState?.Sleeping);
        await Shot("day_replanted_sun_sleep");

        scene.QueueFree();
        await Frames(3);
    }

    private async Task RunReopenDayAsync()
    {
        var (scene, rt) = await BootBattleAsync("3-1", "day_reopen");
        var sunOk = await PlantAsync(scene, rt, "SUN_SHROOM", 0, 0);
        var (sunHandle, sunState) = PlantAt(rt, 0, 0);
        var sunActor = ActorNode(scene, sunHandle) as PlantActor;
        var sunBody = sunActor?.Sprite?.Body;
        Check("reopen 3-1: freshly planted P_10 sleeps on small anim_sleep[17..26] (never 17..62)", sunOk && sunState?.Sleeping == true && sunBody?.CurrentAnimation?.Name == "anim_sleep" && sunBody.CurrentAnimation.StartFrame == 17 && sunBody.CurrentAnimation.EndFrame == 26,
            "sleeping=" + sunState?.Sleeping + " anim=" + sunBody?.CurrentAnimation);
        await Shot("day_reopen_sun_sleep");
        scene.QueueFree();
        await Frames(3);
    }

    private async Task RunNightAsync()
    {
        var (scene, rt) = await BootBattleAsync("2-9", "night");
        // 2-9 has a grave at (7,0), and an awake DoomShroom detonates: keep Doom away from the
        // plants under test, and HYPNO on a free (1,0) cell.
        var placements = new (string Seed, int Col, int Row)[]
        {
            ("SUN_SHROOM", 0, 0), ("PUFF_SHROOM", 5, 0), ("FUME_SHROOM", 6, 0),
            ("HYPNO_SHROOM", 1, 0), ("ICE_SHROOM", 8, 0), ("DOOM_SHROOM", 0, 4),
            ("SUNFLOWER", 0, 1), ("PEASHOOTER", 2, 1), ("WALL_NUT", 4, 1), ("SCAREDY_SHROOM", 6, 1),
        };
        foreach (var p in placements)
        {
            var ok = await PlantAsync(scene, rt, p.Seed, p.Col, p.Row);
            Check("2-9 night real plant " + p.Seed + " @" + p.Col + "," + p.Row, ok && PlantAt(rt, p.Col, p.Row).Handle != 0);
        }
        rt.Step();
        await Frames(2);
        await Shot("night_family_awake_initial");
        foreach (var p in placements) L("NIGHT_INITIAL " + ActorLine(scene, rt, p.Seed, p.Col, p.Row));
        foreach (var id in new[] { "SUN_SHROOM", "SCAREDY_SHROOM", "DOOM_SHROOM", "PUFF_SHROOM", "FUME_SHROOM", "HYPNO_SHROOM", "ICE_SHROOM" })
        {
            var p = placements.First(x => x.Seed == id);
            var (h, st) = PlantAt(rt, p.Col, p.Row);
            var pa = ActorNode(scene, h) as PlantActor;
            Check("night awake " + id + ": not sleeping, no Zzz, real idle/body animation", st != null && !st.Sleeping && pa != null && pa.SleepReanimation == null && pa.Sprite?.Body?.CurrentAnimation != null,
                "sleeping=" + st?.Sleeping + " anim=" + pa?.Sprite?.Body?.CurrentAnimation + " zzz=" + (pa?.SleepReanimation == null ? "null" : "present"));
        }

        // ---- Scaredy: source state 0 idle, 1 anim_scared, 2 anim_scaredidle, 3 anim_grow at night.
        var (scaredyHandle, scaredyState) = PlantAt(rt, 6, 1);
        var scaredyActor = (PlantActor)ActorNode(scene, scaredyHandle)!;
        var scaredySprite = scaredyActor.Sprite!;
        var scaredyBody = scaredySprite.Body!;
        Check("P_14 night ready state0 anim_idle[5..20], Sprite local (0,-14), actor root == logical State.X/Y",
            scaredyState!.State == 0 && scaredyBody.CurrentAnimation?.Name == "anim_idle" && scaredyBody.CurrentAnimation.StartFrame == 5 && scaredyBody.CurrentAnimation.EndFrame == 20
            && MathF.Abs(scaredySprite.Position.X) < 0.001f && MathF.Abs(scaredySprite.Position.Y + 14f) < 0.001f
            && MathF.Abs(scaredyActor.Position.X - scaredyState.X) < 0.001f && MathF.Abs(scaredyActor.Position.Y - scaredyState.Y) < 0.001f,
            "state=" + scaredyState.State + " anim=" + scaredyBody.CurrentAnimation + " sprite=" + scaredySprite.Position + " actor=" + scaredyActor.Position + " logical=" + scaredyState.X + "," + scaredyState.Y);
        await IsolatedPairAsync(scene, rt, scaredyHandle, "night_scaredy_state0_idle_bodyonly", bodyOnly: true);
        var spriteYBefore = scaredySprite.Position.Y;
        var rootYBefore = scaredyActor.Position.Y;

        var beforeZ = Snap(rt).Where(s => s.IsZombie).Select(s => s.Handle).ToHashSet();
        var spawned = rt.SpawnZombieAtForTest("Z_01", scaredyState.X + 60f, 1);
        var zh = Snap(rt).Where(s => s.IsZombie && !beforeZ.Contains(s.Handle)).OrderByDescending(s => s.Handle).FirstOrDefault().Handle;
        var zs = StateOf(rt, zh);
        if (zs != null) { zs.AiEnabled = false; zs.Speed = 0f; }
        rt.Step();
        await Frames(2);
        Check("P_14 real nearby Z_01 -> state1 anim_scared[36..48]", spawned && zh != 0 && scaredyState.State == 1 && scaredyBody.CurrentAnimation?.Name == "anim_scared" && scaredyBody.CurrentAnimation.StartFrame == 36 && scaredyBody.CurrentAnimation.EndFrame == 48,
            "spawned=" + spawned + " zh=" + zh + " state=" + scaredyState.State + " anim=" + scaredyBody.CurrentAnimation + " visible=" + string.Join(",", scaredyBody.GetVisibleTrackNames()));
        await Shot("night_scaredy_state1_lowering");
        await IsolatedPairAsync(scene, rt, scaredyHandle, "night_scaredy_state1_lowering_bodyonly", bodyOnly: true);
        var guard = 0;
        while (guard++ < 500 && scaredyState.State == 1) rt.Step();
        await Frames(2);
        Check("P_14 threat held -> state2 anim_scaredidle[49..59] loop", scaredyState.State == 2 && scaredyBody.CurrentAnimation?.Name == "anim_scaredidle" && scaredyBody.CurrentAnimation.StartFrame == 49 && scaredyBody.CurrentAnimation.EndFrame == 59,
            "guard=" + guard + " state=" + scaredyState.State + " anim=" + scaredyBody.CurrentAnimation + " cursor=" + F(scaredyBody.Cursor));
        await Shot("night_scaredy_state2_scaredidle");
        await IsolatedPairAsync(scene, rt, scaredyHandle, "night_scaredy_state2_scaredidle_bodyonly", bodyOnly: true);

        var killed = zh != 0 && ((IActorCombatBridge)rt.Bridge).KillActorWithLoot(zh);
        rt.Step();
        await Frames(2);
        Check("P_14 threat removed -> state3 anim_grow[60..69] loop-once", killed && scaredyState.State == 3 && scaredyBody.CurrentAnimation?.Name == "anim_grow" && scaredyBody.CurrentAnimation.StartFrame == 60 && scaredyBody.CurrentAnimation.EndFrame == 69,
            "killed=" + killed + " state=" + scaredyState.State + " anim=" + scaredyBody.CurrentAnimation + " cursor=" + F(scaredyBody.Cursor));
        await Shot("night_scaredy_state3_raising");
        await IsolatedPairAsync(scene, rt, scaredyHandle, "night_scaredy_state3_raising_bodyonly", bodyOnly: true);
        guard = 0;
        while (guard++ < 500 && scaredyState.State == 3) rt.Step();
        await Frames(2);
        Check("P_14 raising completes -> state0 idle[5..20], Sprite Y remains -14 throughout all states",
            scaredyState.State == 0 && scaredyBody.CurrentAnimation?.Name == "anim_idle" && scaredyBody.CurrentAnimation.StartFrame == 5 && scaredyBody.CurrentAnimation.EndFrame == 20
            && MathF.Abs(scaredySprite.Position.Y - spriteYBefore) < 0.001f && MathF.Abs(scaredyActor.Position.Y - rootYBefore) < 0.001f && MathF.Abs(scaredySprite.Position.Y + 14f) < 0.001f,
            "guard=" + guard + " state=" + scaredyState.State + " anim=" + scaredyBody.CurrentAnimation + " spriteY=" + F(scaredySprite.Position.Y) + " actorY=" + F(scaredyActor.Position.Y));
        await Shot("night_scaredy_returned_ready");
        L("SCAREDY_GEO " + ActorLine(scene, rt, "SCAREDY_SHROOM", 6, 1) + " bodyPos=" + F(scaredyBody.Position.X) + "," + F(scaredyBody.Position.Y));

        // ---- SunShroom at night: starts awake/small, reaches grow then big-idle after 12000 source ticks.
        var (sunHandle, sunState) = PlantAt(rt, 0, 0);
        var sunActor = (PlantActor)ActorNode(scene, sunHandle)!;
        var sunBody = sunActor.Sprite!.Body!;
        Check("P_10 night awake SMALL state0 uses anim_idle[5..16], no Zzz", !sunState!.Sleeping && sunState.State == 0 && sunActor.SleepReanimation == null && sunBody.CurrentAnimation?.Name == "anim_idle" && sunBody.CurrentAnimation.StartFrame == 5 && sunBody.CurrentAnimation.EndFrame == 16,
            "anim=" + sunBody.CurrentAnimation + " state=" + sunState.State + " sleeping=" + sunState.Sleeping);
        await Shot("night_sun_awake_small");
        var growTicks = 0;
        while (growTicks < 13000 && sunState.State == 0) { rt.Step(); growTicks++; }
        await Frames(2);
        sunBody = sunActor.Sprite!.Body!;
        Check("P_10 night after real 12000 small ticks -> GROWING state1 anim_grow[27..38] once at 12fps", sunState.State == 1 && sunBody.CurrentAnimation?.Name == "anim_grow" && sunBody.CurrentAnimation.StartFrame == 27 && sunBody.CurrentAnimation.EndFrame == 38,
            "ticks=" + growTicks + " state=" + sunState.State + " anim=" + sunBody.CurrentAnimation + " speed=" + F(sunBody.Speed) + " cursor=" + F(sunBody.Cursor));
        await Shot("night_sun_growing");
        var bigTicks = 0;
        while (bigTicks < 500 && sunState.State == 1) { rt.Step(); bigTicks++; }
        await Frames(2);
        sunBody = sunActor.Sprite!.Body!;
        Check("P_10 night after grow -> BIG state2 anim_bigidle[39..50] loop", sunState.State == 2 && sunBody.CurrentAnimation?.Name == "anim_bigidle" && sunBody.CurrentAnimation.StartFrame == 39 && sunBody.CurrentAnimation.EndFrame == 50,
            "ticks=" + bigTicks + " state=" + sunState.State + " anim=" + sunBody.CurrentAnimation + " speed=" + F(sunBody.Speed) + " cursor=" + F(sunBody.Cursor));
        var bigSleep = sunActor.Sprite.BodyDefinition!.FindAnimation("anim_bigsleep");
        Check("P_10 night-big presentation does not remove authored anim_bigsleep[51..62] (12f) data", bigSleep != null && bigSleep.StartFrame == 51 && bigSleep.EndFrame == 62 && bigSleep.FrameCount == 12, "anim_bigsleep=" + bigSleep);
        await Shot("night_sun_bigidle");

        scene.QueueFree();
        await Frames(3);
    }

    private async Task RunAsync()
    {
        try
        {
            Directory.CreateDirectory(_outDir);
            Engine.TimeScale = 0.0;
            GetTree().Paused = false;
            RunAssetRules();
            await RunDayAsync();
            await RunReopenDayAsync();
            await RunNightAsync();
        }
        catch (Exception ex)
        {
            Check("probe exception", false, ex.GetType().Name + ": " + ex.Message + " | " + (ex.StackTrace?.Split('\n').FirstOrDefault() ?? ""));
            GD.PrintErr("R133 EXCEPTION " + ex);
        }
        finally
        {
            GD.Print("R133 SUMMARY pass=" + _passed + " fail=" + _failed);
            await Frames(2);
            GetTree().Quit(_failed == 0 ? 0 : 1);
        }
    }
}
