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
/// r92 mushrooms — real LevelScene 2-7 (real LevelRuntime/ActorSceneBridge/PlantActor/
/// ReanimPlayer, real window pixels).
///  A. Mushroom blink layer order. Original Reanimation::DrawRenderGroup
///     (PvZ-Portable Reanimator.cpp:931-955) draws a track and then, inline, the reanim
///     attached to that track, before continuing with later tracks. Plant::AttachBlinkAnim
///     attaches the blink overlay to the host anim_face track. So a mushroom cap / head
///     track that sits AFTER anim_face must cover the eyelid; the overlay is not a top
///     sibling. This probe measures (a) inline attachment + child-order, (b) cap occlusion
///     in real pixels with a top-drawn negative control.
///  B. Scaredy-shroom hide/shoot animation. Source UpdateScaredyShroom (Plant.cpp 1314-1376):
///     anim_scared @10 -> anim_scaredidle REANIM_LOOP (rate stays 10 because PlayBodyReanim
///     only sets a rate when theAnimRate > 0) -> anim_grow (7..12) -> PlayIdleAnim(10..15).
///     PlayBodyReanim always StartBlend()s (10/10/10; PlayIdleAnim 20); FindTargetAndFire
///     starts body anim_shooting @35fps; the body must not be overwritten by state-0 idle
///     while the shot clip owns it. Probe checks: shot frame pixels change while ShotActive,
///     Scared idle loops in real pixels, blend counters at each transition.
/// Run (windowed): Godot --path <project-or-snapshot> res://src/Dev/MushroomR92Probe.tscn -- --out=...
/// </summary>
public partial class MushroomR92Probe : Node
{
    private const BindingFlags F = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;
    private static readonly FieldInfo ActorsField = typeof(ActorSceneBridge).GetField("_actors", F)!;
    private string _out = "work/r92-mushrooms/out";
    private int _checks;
    private int _fail;
    private int _vpW = 800, _vpH = 600;

    public override void _Ready()
    {
        foreach (var a in OS.GetCmdlineUserArgs())
            if (a.StartsWith("--out=")) _out = a[6..];
        if (!Path.IsPathRooted(_out)) _out = Path.Combine(ProjectSettings.GlobalizePath("res://"), _out);
        Directory.CreateDirectory(_out);
        _ = Run();
    }

    private static string Num(float v) => v.ToString("0.####", CultureInfo.InvariantCulture);
    private void Log(string s) => GD.Print("R92MUSH " + s);
    private void Check(string name, bool ok, string detail = "")
    {
        _checks++;
        if (!ok) _fail++;
        Log((ok ? "PASS " : "FAIL ") + name + (detail.Length > 0 ? " | " + detail : ""));
    }

    private static T? GetField<T>(object o, string n) where T : class => o.GetType().GetField(n, F)?.GetValue(o) as T;
    private static void SetField(object o, string n, object? v)
    {
        var f = o.GetType().GetField(n, F) ?? throw new Exception("missing field " + n);
        f.SetValue(o, v);
    }
    private static List<Actor> ActorList(ActorSceneBridge b) =>
        ((IDictionary)ActorsField.GetValue(b)!).Values.Cast<Actor?>().Where(a => a != null).Select(a => a!).ToList();
    private static PlantActor? PlantOf(ActorSceneBridge b, string actorId) =>
        ActorList(b).OfType<PlantActor>().FirstOrDefault(a => a.State.IsPlant && a.State.IsAlive && a.State.ActorId.Value == actorId);

    private async Task Frames(int n = 1)
    {
        for (var i = 0; i < n; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    private async Task<Image> Shot(string file)
    {
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        var im = GetViewport().GetTexture().GetImage() ?? throw new Exception("no viewport image");
        if (im.GetFormat() != Image.Format.Rgba8) im.Convert(Image.Format.Rgba8);
        if (file.Length > 0) im.SavePng(Path.Combine(_out, file));
        return im;
    }

    private static bool Changed(byte[] a, byte[] b, int i) =>
        Math.Abs(a[i] - b[i]) + Math.Abs(a[i + 1] - b[i + 1]) + Math.Abs(a[i + 2] - b[i + 2]) > 6;
    private static int ColorDistance(byte[] a, byte[] b, int i) =>
        Math.Abs(a[i] - b[i]) + Math.Abs(a[i + 1] - b[i + 1]) + Math.Abs(a[i + 2] - b[i + 2]);
    private static int DiffCount(byte[] a, byte[] b)
    {
        var count = 0;
        for (var i = 0; i + 3 < a.Length; i += 4)
            if (Changed(a, b, i)) count++;
        return count;
    }

    private static Rect2I ActorCrop(ActorInstance state, int w, int h)
    {
        var x = Math.Clamp((int)state.X - 45, 0, Math.Max(0, w - 1));
        var y = Math.Clamp((int)state.Y - 65, 0, Math.Max(0, h - 1));
        return new Rect2I(x, y, Math.Min(205, w - x), Math.Min(205, h - y));
    }

    private static byte[] CropBytes(Image im, Rect2I r)
    {
        using var region = im.GetRegion(r);
        if (region.GetFormat() != Image.Format.Rgba8) region.Convert(Image.Format.Rgba8);
        return region.GetData();
    }

    private void SaveZoom(Image im, Rect2I r, string file, int scale = 3)
    {
        using var region = im.GetRegion(r);
        region.Resize(r.Size.X * scale, r.Size.Y * scale, Image.Interpolation.Nearest);
        region.SavePng(Path.Combine(_out, file));
    }

    private string Profile(string name, int level)
    {
        var data = GameDataLoader.LoadEmbedded();
        var unlocks = data.Plants.Select(p => p.Id).Append("SHOVEL").Distinct().ToList();
        var payload = new Dictionary<string, object?>
        {
            ["Name"] = "MushroomR92Probe", ["Language"] = "en", ["Level"] = level,
            ["Unlocks"] = unlocks, ["AdventureFinished"] = false, ["Purchases"] = 0,
        };
        var dir = Path.Combine(_out, "profiles");
        Directory.CreateDirectory(dir);
        var p = Path.Combine(dir, name + ".json");
        File.WriteAllText(p, JsonSerializer.Serialize(payload));
        return p;
    }

    private async Task<(LevelScene lv, LevelRuntime rt, ActorSceneBridge bridge)> RealLevel(string name, string levelId, string[] picks, int profileLevel)
    {
        OS.SetEnvironment("PVZ_PROFILE_PATH", Profile(name, profileLevel));
        Engine.TimeScale = 0;
        GetTree().Paused = false;
        var ps = GD.Load<PackedScene>("res://src/Scenes/LevelScene.tscn") ?? throw new Exception("LevelScene missing");
        var lv = ps.Instantiate<LevelScene>();
        typeof(LevelScene).GetField("_levelId", F)!.SetValue(lv, levelId);
        AddChild(lv);
        await Frames(3);
        var rt = GetField<LevelRuntime>(lv, "_runtime") ?? throw new Exception("runtime missing");
        var bridge = (ActorSceneBridge)rt.Bridge;
        var confirmed = false;
        var guard = 0;
        while (rt.Phase != LevelPhase.Battle && guard++ < 60000)
        {
            if (rt.Phase == LevelPhase.Chooser && !confirmed)
            {
                Log($"CHOOSER pool=[{string.Join(",", rt.ChooserPoolSeedIds)}] picks=[{string.Join(",", picks)}]");
                rt.ConfirmChooser(picks);
                confirmed = true;
            }
            rt.Step();
        }
        if (rt.Phase != LevelPhase.Battle) throw new Exception("no battle: " + rt.Phase);
        SetField(rt, "_waveCountdown", 10_000_000);
        SetField(rt, "_zombieHealthToNextWave", -1);
        SetField(rt, "_hugeWaveCountdown", 0);
        SetField(rt, "_battleSun", 5000);
        return (lv, rt, bridge);
    }

    private static int Slot(LevelRuntime rt, string seed)
    {
        for (var i = 0; i < rt.BattleCards.Count; i++)
            if (string.Equals(rt.BattleCards[i].SeedId, seed, StringComparison.OrdinalIgnoreCase)) return i;
        return -1;
    }

    private async Task Run()
    {
        try
        {
            var picks = new[] { "PUFF_SHROOM", "SUN_SHROOM", "FUME_SHROOM", "SCAREDY_SHROOM", "POTATO_MINE", "WALL_NUT" };
            var (lv, rt, bridge) = await RealLevel("mushroom_2_7", "2-7", picks, 17);
            try
            {
                rt.Step();
                await Frames(2);
                var placements = new[] { ("PUFF_SHROOM", 1, 0), ("SUN_SHROOM", 2, 0), ("FUME_SHROOM", 1, 1), ("SCAREDY_SHROOM", 0, 3), ("POTATO_MINE", 3, 2), ("WALL_NUT", 4, 1) };
                foreach (var (card, col, row) in placements)
                {
                    var ok = rt.TryPlant(Slot(rt, card), col, row);
                    Check($"2-7 real TryPlant {card} col{col} row{row}", ok);
                }
                for (var i = 0; i < 4; i++) rt.Step();
                await Frames(2);
                var puff = PlantOf(bridge, "P_09");
                var sun = PlantOf(bridge, "P_10");
                var fume = PlantOf(bridge, "P_11");
                var scaredy = PlantOf(bridge, "P_14");
                var mine = PlantOf(bridge, "P_05");
                var wall = PlantOf(bridge, "P_04");
                Check("2-7 actors bound: Puff, Sun, Fume, Scaredy, PotatoMine, Wall-nut",
                    puff != null && sun != null && fume != null && scaredy != null && mine != null && wall != null,
                    $"puff={puff != null} sun={sun != null} fume={fume != null} scaredy={scaredy != null} mine={mine != null} wall={wall != null}");
                if (puff == null || sun == null || fume == null || scaredy == null) return;
                var image = await Shot("r92-2-7-initial.png");
                _vpW = image.GetWidth(); _vpH = image.GetHeight();
                Log($"view {_vpW}x{_vpH}");

                foreach (var p in new[] { puff, sun, fume, scaredy, mine!, wall! })
                    if (p?.State.PlantBlink != null) p.State.PlantBlink.Countdown = 9_000_000;

                // ---------------------------------------------------------------- A) blink order
                await RunBlinkCase(rt, puff, "puff", "P_09");
                await SweepBlink(rt, puff, "puff");
                await RunBlinkCase(rt, sun, "sun-small", "P_10");
                await SweepBlink(rt, sun, "sun-small");
                await RunBlinkCase(rt, fume, "fume", "P_11");
                await SweepBlink(rt, fume, "fume");
                await RunBlinkCase(rt, scaredy, "scaredy", "P_14");
                await SweepBlink(rt, scaredy, "scaredy");

                // ------------------------------------------- A2) Sun-shroom BIG idle blink
                var sunComp = sun.State.GetComponent<SunProducerComponent>();
                if (sunComp != null)
                {
                    SetField(sunComp, "_growthRemaining", 1);
                    var g = 0;
                    while (sun.State.State != SunProducerComponent.StateGrowing && g++ < 5) rt.Step();
                    Check("Sun-shroom SMALL -> GROWING (real transition after probe timer seed)", sun.State.State == SunProducerComponent.StateGrowing, $"state={sun.State.State} steps={g}");
                    var g2 = 0;
                    while (sun.State.State != SunProducerComponent.StateBig && g2++ < 300) rt.Step();
                    await Frames(2);
                    Check("Sun-shroom reached BIG (anim_bigidle, real transition)", sun.State.State == SunProducerComponent.StateBig && sun.Sprite!.Body!.CurrentAnimation?.Name == "anim_bigidle",
                        $"state={sun.State.State} steps={g2} anim={sun.Sprite!.Body!.CurrentAnimation?.Name} start={sun.Sprite!.Body!.CurrentAnimation?.StartFrame} fps={Num(sun.Sprite!.Body!.Speed * sun.Sprite!.BodyDefinition!.Fps)}");
                    await RunBlinkCase(rt, sun, "sun-big", "P_10");
                    await SweepBlink(rt, sun, "sun-big");
                }
                else Check("SunProducerComponent present", false);

                // ------------------------------------------------------------ B) Scaredy shot/hide
                await RunScaredy(rt, bridge, scaredy);
            }
            finally
            {
                Engine.TimeScale = 1.0;
                lv.QueueFree();
                await Frames(2);
            }
            Log($"SUMMARY checks={_checks} failed={_fail}");
            GetTree().Quit(_fail == 0 ? 0 : 1);
        }
        catch (Exception e)
        {
            Log("EXCEPTION " + e);
            GetTree().Quit(2);
        }
    }

    private async Task RunBlinkCase(LevelRuntime rt, PlantActor actor, string tag, string actorId)
    {
        var state = actor.State;
        var blinkState = state.PlantBlink;
        var sprite = actor.Sprite!;
        var body = sprite.Body!;
        if (blinkState == null) { Check($"{tag}: PlinkBlink state exists", false); return; }
        var preBlinkHidden = body.HiddenTracks.ToArray();
        Log($"--- BLINK {tag} actor={actorId} body={body.CurrentAnimation?.Name}@{body.CurrentAnimation?.StartFrame} cursor={Num(body.Cursor)}");
        blinkState.Countdown = 1;
        rt.Step();
        actor.SyncVisualFrame();
        // Pick a capture tick >= 7 whose local frame has a visible cel. Puff-shroom's 3-frame
        // anim_blink is visible at global frames 1 and 3 only (frame 2 is blank): elapsed 7
        // maps to global 2.05 there, so keep stepping until the overlay shows a cel.
        for (var i = 0; i < 40 && blinkState.Active; i++)
        {
            var probeLayer = actor.BlinkLayer;
            if (blinkState.ActiveElapsedTicks >= 7 && probeLayer != null && probeLayer.GetVisibleTrackNames().Count > 0)
                break;
            rt.Step();
            actor.SyncVisualFrame();
        }
        await Frames(2);
        var blink = actor.BlinkLayer;
        Check($"{tag}: blink active with a real Blink ReanimPlayer at elapsed>=7 with a visible cel", blinkState.Active && blinkState.ActiveElapsedTicks >= 7 && blink != null && blink.GetVisibleTrackNames().Count > 0,
            $"active={blinkState.Active} elapsed={blinkState.ActiveElapsedTicks} localFrame={Num(blinkState.ActiveLocalFrame)} anim={blinkState.ActiveAnimation} frames={blinkState.ActiveFrames} layer={(blink == null ? "null" : "present")} visible={(blink == null ? -1 : blink.GetVisibleTrackNames().Count)} body={body.CurrentAnimation?.Name}@{body.CurrentAnimation?.StartFrame}");
        if (blink == null) return;

        var def = state.Definition.Blink!;
        var trackName = string.IsNullOrWhiteSpace(def.AttachTrack) ? "anim_face" : def.AttachTrack;
        var attachIndex = -1;
        for (var i = 0; i < body.Definition!.Tracks.Count; i++)
            if (string.Equals(body.Definition.Tracks[i].Name, trackName, StringComparison.OrdinalIgnoreCase)) { attachIndex = i; break; }
        var bodyParts = body.Definition!.Tracks.Select(t => t.Name).ToArray();
        var upperNames = attachIndex >= 0 ? bodyParts.Skip(attachIndex + 1).ToArray() : Array.Empty<string>();
        Log($"BLINK {tag} layer: inline={blink.InlineAttached} parent={blink.GetParent()?.Name} attachTrack={trackName} idx={attachIndex}/{bodyParts.Length} z={blink.ZIndex} bodyLayers={body.InlineAdditiveLayerCount} visible=[{string.Join(",", blink.GetVisibleTrackNames())}]");
        Log($"BLINK {tag} afterAttachTracks=[{string.Join(",", upperNames)}]");

        Check($"{tag}: blink player is inline-attached to the host (not a top-level sibling)",
            blink.InlineAttached && blink.GetParent() == sprite && attachIndex >= 0,
            $"inline={blink.InlineAttached} parent={blink.GetParent()?.Name} attachIdx={attachIndex}");

        // Ordered leaf layers: every layer appended for the attachment (AttachNN_) must precede
        // the host's next track layer (Track_(NN+1)_) and every later host track layer.
        var childNames = new List<string>();
        foreach (var c in body.GetChildren()) childNames.Add(c.Name.ToString());
        var attachPos = childNames.FindIndex(n => n.StartsWith($"Attach{attachIndex:00}_"));
        var laterHostPos = -1;
        for (var i = 0; i < childNames.Count; i++)
        {
            var n = childNames[i];
            if (!n.StartsWith("Track_")) continue;
            var rest = n.Substring(6);
            var us = rest.IndexOf('_');
            if (us <= 0 || !int.TryParse(rest[..us], out var ti)) continue;
            if (ti > attachIndex) { laterHostPos = i; break; }
        }
        var layered = body.InlineAdditiveLayerCount > 0 && attachPos >= 0;
        Check($"{tag}: ordered layers draw the blink at host track {attachIndex} BEFORE the later cap/head tracks",
            layered && (upperNames.Length == 0 || (laterHostPos > attachPos && laterHostPos >= 0)),
            $"layers={body.InlineAdditiveLayerCount} attachPos={attachPos} firstLaterHostPos={laterHostPos} names=[{string.Join(",", childNames.Take(Math.Min(childNames.Count, 12)))}]");
        // Specifically print the ordered layer window around the attach point.
        Log($"BLINK {tag} layerOrder: {string.Join(" | ", childNames.Skip(Math.Max(0, attachPos - 2)).Take(10))}");

        var crop = ActorCrop(state, _vpW, _vpH);
        var full = await Shot($"blink-{tag}-full.png");
        SaveZoom(full, crop, $"blink-{tag}-full-zoom.png");

        blink.Visible = false;
        await Frames(2);
        var noBlink = await Shot($"blink-{tag}-noblink.png");
        blink.Visible = true;
        await Frames(2);
        var fullB = CropBytes(full, crop);
        var noBlinkB = CropBytes(noBlink, crop);
        var blinkVisible = DiffCount(fullB, noBlinkB);

        var savedHidden = body.HiddenTracks.ToArray();
        foreach (var t in upperNames) body.HiddenTracks.Add(t);
        body.QueueRedraw();
        await Frames(2);
        var blinkNoUpper = await Shot($"blink-{tag}-noup.png");
        SaveZoom(blinkNoUpper, crop, $"blink-{tag}-noup-zoom.png");
        blink.Visible = false;
        await Frames(2);
        var noneUpper = await Shot($"blink-{tag}-noneup.png");
        blink.Visible = true;
        body.HiddenTracks.Clear();
        foreach (var s in savedHidden) body.HiddenTracks.Add(s);
        body.QueueRedraw();
        await Frames(2);

        var upB = CropBytes(blinkNoUpper, crop);
        var noneB = CropBytes(noneUpper, crop);
        var footprint = DiffCount(upB, noneB);
        var strongUpper = 0;
        var violations = 0;
        var hiddenByUpper = 0;
        for (var i = 0; i + 3 < fullB.Length; i += 4)
        {
            var upperStrong = ColorDistance(noBlinkB, noneB, i) > 60;
            if (upperStrong)
            {
                strongUpper++;
                if (Changed(fullB, noBlinkB, i)) violations++;
            }
            if (Changed(upB, noneB, i) && !Changed(fullB, noBlinkB, i)) hiddenByUpper++;
        }
        Log($"BLINK {tag} pixels: blinkVisible={blinkVisible} footprint(noUpper)={footprint} strongUpper={strongUpper} violations(blink above opaque upper)={violations} hiddenByUpper={hiddenByUpper} crop={crop}");
        Check($"{tag}: eyelid overlay changes real pixels at capture", blinkVisible > 8 && footprint > 8,
            $"blinkVisible={blinkVisible} footprint={footprint}");
        var tol = Math.Max(3, strongUpper / 100);
        Check($"{tag}: real pixels — inline eyelid leaves no significant pixels over opaque upper tracks (violations<=tol)",
            strongUpper > 0 && violations <= tol,
            $"strongUpper={strongUpper} violations={violations} tol={tol} hiddenByUpper={hiddenByUpper}");
        Log($"BLINK {tag} pixel note: hiddenByUpper={hiddenByUpper} (positive occlusion pixels at this tick); whole-blink sweep below covers all frames");

        // Negative control: detach the inline child so the SAME blink reanim draws as the old
        // top sibling (exact old rendering path); the same mask must then report violations.
        if (blink.InlineAttached)
        {
            var detached = body.DetachInline(blink);
            blink.Visible = true;
            blink.Position = body.Position;
            blink.QueueRedraw();
            await Frames(2);
            var negFull = await Shot($"blink-{tag}-neg-top.png");
            SaveZoom(negFull, crop, $"blink-{tag}-neg-top-zoom.png");
            var negB = CropBytes(negFull, crop);
            var negViolations = 0;
            for (var i = 0; i + 3 < negB.Length; i += 4)
                if (ColorDistance(noBlinkB, noneB, i) > 60 && Changed(negB, noBlinkB, i)) negViolations++;
            var negVisible = DiffCount(negB, noBlinkB);
            Log($"BLINK {tag} NEGATIVE detached={detached} negVisible={negVisible} negViolations={negViolations}");
            Check($"{tag}: NEGATIVE CONTROL — old top-sibling draw (detached) paints the eyelid over the opaque cap again",
                detached && negVisible >= blinkVisible && negViolations >= violations,
                $"negVisible={negVisible} (inline={blinkVisible}) negViolations={negViolations} (inline={violations}) strongUpper={strongUpper}");
            var reattached = body.AttachInline(blink, trackName);
            await Frames(2);
            Check($"{tag}: negative-control blink re-attached inline", reattached && blink.InlineAttached);
        }

        // Cleanup: let the blink finish and ensure the layer/hidden-track state is restored.
        blinkState.Countdown = 9_000_000;
        for (var i = 0; i < 30 && blinkState.Active; i++) rt.Step();
        actor.SyncVisualFrame();
        await Frames(2);
        Check($"{tag}: blink ended cleanly — layer freed, inline detached, hidden tracks restored, body clip intact",
            !blinkState.Active && actor.BlinkLayer == null && !blink.InlineAttached && body.HiddenTracks.SetEquals(preBlinkHidden) &&
            body.CurrentAnimation?.Name == (tag.StartsWith("sun-big", StringComparison.Ordinal) ? "anim_bigidle" : body.CurrentAnimation?.Name),
            $"active={blinkState.Active} layer={(actor.BlinkLayer == null ? "null" : "present")} inline={blink.InlineAttached} hidden=[{string.Join(",", body.HiddenTracks)}] pre=[{string.Join(",", preBlinkHidden)}] body={body.CurrentAnimation?.Name}");
        // Ensure the body did not get switched to a different clip by our probe toggles.
        Log($"BLINK {tag} cleanup body={body.CurrentAnimation?.Name}@{body.CurrentAnimation?.StartFrame} hidden=[{string.Join(",", body.HiddenTracks)}]");
        await Frames(2);
    }

    /// <summary>Whole-blink sweep: for every tick with a visible blink cel measure the same pixel
    /// masks as RunBlinkCase and record the worst violation / largest hidden-by-upper count.</summary>
    private async Task SweepBlink(LevelRuntime rt, PlantActor actor, string tag)
    {
        var state = actor.State;
        var bstate = state.PlantBlink!;
        var sprite = actor.Sprite!;
        var body = sprite.Body!;
        var def = state.Definition.Blink!;
        var trackName = string.IsNullOrWhiteSpace(def.AttachTrack) ? "anim_face" : def.AttachTrack;
        var attachIndex = -1;
        for (var i = 0; i < body.Definition!.Tracks.Count; i++)
            if (string.Equals(body.Definition.Tracks[i].Name, trackName, StringComparison.OrdinalIgnoreCase)) { attachIndex = i; break; }
        var upperNames = attachIndex >= 0 ? body.Definition!.Tracks.Skip(attachIndex + 1).Select(t => t.Name).ToArray() : Array.Empty<string>();
        var crop = ActorCrop(state, _vpW, _vpH);
        bstate.Countdown = 1;
        rt.Step();
        actor.SyncVisualFrame();
        var ticks = 0;
        var visibleTicks = 0;
        var maxViol = 0;
        var maxHidden = 0;
        var maxVisible = 0;
        var maxStrong = 0;
        var worstViolElapsed = -1;
        var worstHiddenElapsed = -1;
        while (bstate.Active && ticks++ < 40)
        {
            var player = actor.BlinkLayer;
            if (player != null && player.GetVisibleTrackNames().Count > 0)
            {
                visibleTicks++;
                var full = CropBytes(await Shot(""), crop);
                player.Visible = false;
                await Frames(2);
                var noBlink = CropBytes(await Shot(""), crop);
                player.Visible = true;
                await Frames(2);
                var saved = body.HiddenTracks.ToArray();
                foreach (var t in upperNames) body.HiddenTracks.Add(t);
                body.QueueRedraw();
                await Frames(2);
                var up = CropBytes(await Shot(""), crop);
                player.Visible = false;
                await Frames(2);
                var none = CropBytes(await Shot(""), crop);
                player.Visible = true;
                body.HiddenTracks.Clear();
                foreach (var s in saved) body.HiddenTracks.Add(s);
                body.QueueRedraw();
                await Frames(2);
                int vis = 0, foot = 0, viol = 0, hid = 0, strong = 0;
                for (var i = 0; i + 3 < full.Length; i += 4)
                {
                    var cb = Changed(full, noBlink, i);
                    var cu = Changed(up, none, i);
                    if (cb) vis++;
                    if (cu) foot++;
                    if (ColorDistance(noBlink, none, i) > 60)
                    {
                        strong++;
                        if (cb) viol++;
                    }
                    if (cu && !cb) hid++;
                }
                Log($"SWEEP {tag} elapsed={bstate.ActiveElapsedTicks} local={Num(bstate.ActiveLocalFrame)} visible={vis} footprint={foot} strong={strong} violations={viol} hidden={hid}");
                if (viol > maxViol) { maxViol = viol; worstViolElapsed = bstate.ActiveElapsedTicks; }
                if (hid > maxHidden) { maxHidden = hid; worstHiddenElapsed = bstate.ActiveElapsedTicks; }
                maxVisible = Math.Max(maxVisible, vis);
                maxStrong = Math.Max(maxStrong, strong);
            }
            rt.Step();
            actor.SyncVisualFrame();
        }
        bstate.Countdown = 9_000_000;
        actor.SyncVisualFrame();
        await Frames(2);
        Log($"SWEEP {tag} totalTicks={ticks} visibleTicks={visibleTicks} maxVisible={maxVisible} maxStrong={maxStrong} maxViolations={maxViol}@elapsed{worstViolElapsed} maxHiddenByUpper={maxHidden}@elapsed{worstHiddenElapsed}");
        var tol = Math.Max(2, maxStrong / 100);
        Check($"{tag}: SWEEP whole blink — worst eyelid pixels over opaque upper tracks <= tolerance", maxViol <= tol,
            $"maxViolations={maxViol} tol={tol} maxStrong={maxStrong} worstElapsed={worstViolElapsed}");
        Check($"{tag}: SWEEP whole blink — blink is still visible somewhere (maxVisible>0)", maxVisible > 0, $"maxVisible={maxVisible}");
    }

    private async Task RunScaredy(LevelRuntime rt, ActorSceneBridge bridge, PlantActor scaredy)
    {
        var state = scaredy.State;
        var sprite = scaredy.Sprite!;
        var body = sprite.Body!;
        Log($"--- SCAREDY start state={state.State} body={body.CurrentAnimation?.Name}@{body.CurrentAnimation?.StartFrame} speed={Num(body.Speed)} attackCooldown={state.AttackCooldown} tick={rt.BattleTick}");
        Check("Scaredy starts READY on anim_idle", state.State == ThreatHideComponent.StateReady && body.CurrentAnimation?.Name == "anim_idle",
            $"state={state.State} anim={body.CurrentAnimation?.Name}");
        var crop = ActorCrop(state, _vpW, _vpH);
        await Frames(2);

        // Spawn a stationary zombie 300px down-row: inside the 800px shooter attack span, outside
        // the 120px threat circle. AiEnabled=false keeps it still for the whole probe.
        var spawnX = state.X + 300f;
        var spawned = rt.SpawnZombieAtForTest("Z_01", spawnX, state.Row);
        var z = ActorList(bridge).OfType<ZombieActor>()
            .Where(a => a.State.IsZombie && a.State.Row == state.Row && a.State.IsAlive)
            .OrderByDescending(a => a.State.Handle).FirstOrDefault();
        if (z != null) { z.SetAiEnabled(false); z.State.X = spawnX; z.State.Speed = 0f; z.SyncVisualFrame(); }
        await Frames(2);
        Check("Scaredy shot rig: real Z_01 spawned 300px away, stationary", spawned && z != null, $"spawned={spawned} z={(z == null ? "null" : Num(z.State.X))} row={state.Row}");

        state.AttackCooldown = 1;
        rt.Step();
        scaredy.SyncVisualFrame();
        await Frames(1);
        var shotStart = state.ShotActive && state.ShotTick == 0 && body.CurrentAnimation?.Name == "anim_shooting";
        Log($"SCAREDY shot tick0: active={state.ShotActive} tick={state.ShotTick} anim={body.CurrentAnimation?.Name}@{body.CurrentAnimation?.StartFrame} cursor={Num(body.Cursor)} blend={body.MaxBlendCounter} cooldown={state.AttackCooldown}");
        Check("Scaredy: stationary target starts the real body anim_shooting clip (ShotTick 0)", shotStart, $"active={state.ShotActive} tick={state.ShotTick} anim={body.CurrentAnimation?.Name}");

        var shots = new Dictionary<int, Image>();
        var cursors = new Dictionary<int, float>();
        var blends = new Dictionary<int, int>();
        var anims = new Dictionary<int, string>();
        // capture tick 0
        shots[state.ShotTick] = await Shot("scaredy-shot-tick00.png");
        SaveZoom(shots[state.ShotTick], crop, "scaredy-shot-tick00-zoom.png");
        cursors[state.ShotTick] = body.Cursor;
        blends[state.ShotTick] = body.MaxBlendCounter;
        anims[state.ShotTick] = body.CurrentAnimation?.Name ?? "";
        var wanted = new HashSet<int> { 6, 12, 18, 24, 30, 36, 42, 43 };
        var guard = 0;
        var maxShotActiveBefore = state.ShotsFired;
        while (state.ShotActive && guard++ < 120)
        {
            rt.Step();
            scaredy.SyncVisualFrame();
            if (!state.ShotActive) break;
            if (wanted.Contains(state.ShotTick) && !shots.ContainsKey(state.ShotTick))
            {
                shots[state.ShotTick] = await Shot($"scaredy-shot-tick{state.ShotTick:00}.png");
                SaveZoom(shots[state.ShotTick], crop, $"scaredy-shot-tick{state.ShotTick:00}-zoom.png");
                cursors[state.ShotTick] = body.Cursor;
                blends[state.ShotTick] = body.MaxBlendCounter;
                anims[state.ShotTick] = body.CurrentAnimation?.Name ?? "";
            }
        }
        var shotEndTick = guard;
        // First frame after the shot clip ends: capture before any further Step.
        var postShotImg = await Shot("scaredy-postshot-tick0.png");
        SaveZoom(postShotImg, crop, "scaredy-postshot-tick0-zoom.png");
        var postShotB = CropBytes(postShotImg, crop);
        await Frames(1);
        Log($"SCAREDY shot capture: endAfterSteps={shotEndTick} shotsFired={state.ShotsFired} captured=[{string.Join(",", shots.Keys.OrderBy(k => k))}]");
        foreach (var k in shots.Keys.OrderBy(k => k))
            Log($"SCAREDY shot tick={k}: anim={anims[k]} cursor={Num(cursors[k])} blend={blends[k]} shotsFired={state.ShotsFired}");

        var tick0 = CropBytes(shots[0], crop);
        var tick6 = shots.TryGetValue(6, out var im6) ? CropBytes(im6, crop) : tick0;
        var tick12 = shots.TryGetValue(12, out var im12) ? CropBytes(im12, crop) : tick0;
        var tick18 = shots.TryGetValue(18, out var im18) ? CropBytes(im18, crop) : tick0;
        var tick30 = shots.TryGetValue(30, out var im30) ? CropBytes(im30, crop) : tick0;
        var tick42 = shots.TryGetValue(42, out var im42) ? CropBytes(im42, crop) : tick0;
        // Body-pose comparisons use only pre-fire ticks (fire is ShotTick 24): from then on the
        // crop also contains the released spore / muzzle particles and is not body-only.
        var shotDelta6 = DiffCount(tick0, tick6);
        var shotDelta12 = DiffCount(tick0, tick12);
        var shotDelta18 = DiffCount(tick0, tick18);
        var shotDelta30 = DiffCount(tick0, tick30);
        var shotDelta42 = DiffCount(tick0, tick42);
        Log($"SCAREDY shot pixels (pre-fire pose): tick0→6={shotDelta6} tick0→12={shotDelta12} tick0→18={shotDelta18} | post-fire(incl. spore) tick0→30={shotDelta30} tick0→42={shotDelta42}");
        var postShotVsLast = shots.TryGetValue(42, out var lastShotImg) ? DiffCount(CropBytes(lastShotImg, crop), postShotB) : -1;
        var postShotVsIdle = DiffCount(tick0, postShotB);
        Log($"SCAREDY shot→idle frame: postShotVsTick42={postShotVsLast} postShotVsTick0={postShotVsIdle} shot42VsTick0={shotDelta42} blendNow={body.MaxBlendCounter} anim={body.CurrentAnimation?.Name}");
        Check("Scaredy: shot→idle transition snapshots the FINAL shooting pose (StartBlend(20) before PlayBodyReanim anim_idle), not idle frame 0",
            postShotVsLast >= 0 && postShotVsLast < postShotVsIdle && postShotVsLast < Math.Max(20, shotDelta42 / 2) && body.MaxBlendCounter > 0,
            $"postVsTick42={postShotVsLast} postVsTick0={postShotVsIdle} shot42VsTick0={shotDelta42} blend={body.MaxBlendCounter}");
        Check("Scaredy: shot→idle transition starts a fresh 20-tick StartBlend (PlayIdleAnim blend 20; count 19 after the same-tick Advance)",
            body.MaxBlendCounter >= 15 && body.MaxBlendCounter <= 20, $"blend={body.MaxBlendCounter}");
        Check("Scaredy: pre-fire real shot frames visibly change across ShotTick (anim_shooting is actually drawn, not the frozen idle snapshot)",
            shotDelta6 > 8 && shotDelta12 > 8 && shotDelta18 > 8 && anims.TryGetValue(12, out var a12) && a12 == "anim_shooting",
            $"d6={shotDelta6} d12={shotDelta12} d18={shotDelta18} anim12={anims.GetValueOrDefault(12)} cursor12={Num(cursors.GetValueOrDefault(12))} cursor42={Num(cursors.GetValueOrDefault(42))}");
        Check("Scaredy: shot cursor advances at 35fps source rate (ShotFrame = ShotTick*35/100) and the shot clip released its spore",
            Math.Abs(cursors.GetValueOrDefault(42) - 14.7f) < 0.03f && state.ShotsFired == maxShotActiveBefore + 1 && shotEndTick >= 40,
            $"cursor42={Num(cursors.GetValueOrDefault(42))} expected≈14.7 shots={state.ShotsFired} endSteps={shotEndTick}");
        Check("Scaredy: after holdShotAfterRelease the body returns to anim_idle and starts a 20-tick blend (PlayIdleAnim)",
            !state.ShotActive && body.CurrentAnimation?.Name == "anim_idle" && body.MaxBlendCounter > 0 && body.MaxBlendCounter <= 20,
            $"active={state.ShotActive} anim={body.CurrentAnimation?.Name} blend={body.MaxBlendCounter} speed={Num(body.Speed)}");
        var blendAfterShot = body.MaxBlendCounter;
        for (var i = 0; i < 25; i++) { rt.Step(); scaredy.SyncVisualFrame(); }
        Check("Scaredy: the post-shot 20-tick blend reaches 0 (and state stays READY)", state.State == ThreatHideComponent.StateReady && body.MaxBlendCounter == 0 && body.CurrentAnimation?.Name == "anim_idle",
            $"state={state.State} blend={body.MaxBlendCounter} afterShotBlendWas={blendAfterShot} anim={body.CurrentAnimation?.Name}");

        // Move the stationary zombie to the inclusive 120px circle boundary: body left = z.X+36 = x+120.
        z!.State.X = state.X + 84f;
        z.SyncVisualFrame();
        rt.Step();
        scaredy.SyncVisualFrame();
        await Frames(1);
        Log($"SCAREDY lowering tick0: state={state.State} timer={state.StateTimer} anim={body.CurrentAnimation?.Name}@{body.CurrentAnimation?.StartFrame} cursor={Num(body.Cursor)} blend={body.MaxBlendCounter} speed={Num(body.Speed)} cooldown={state.AttackCooldown}");
        Check("Scaredy: threat at 120px boundary → real LOWERING state with anim_scared clip",
            state.State == ThreatHideComponent.StateLowering && body.CurrentAnimation?.Name == "anim_scared" && state.StateTimer == 130,
            $"state={state.State} timer={state.StateTimer} anim={body.CurrentAnimation?.Name}");
        Check("Scaredy: READY→anim_scared starts the original 10-tick StartBlend (source PlayBodyReanim blend=10)",
            body.MaxBlendCounter > 0 && body.MaxBlendCounter <= 10 && Math.Abs(body.Speed - 10f / 12f) < 0.001f,
            $"blend={body.MaxBlendCounter} speed={Num(body.Speed)} (10/12={Num(10f / 12f)}) cursor={Num(body.Cursor)}");
        var lowerBlend0 = body.MaxBlendCounter;
        rt.Step(); scaredy.SyncVisualFrame();
        Check("Scaredy: lowering blend counter advances once per 100Hz tick", body.MaxBlendCounter == lowerBlend0 - 1,
            $"before={lowerBlend0} after={body.MaxBlendCounter}");
        var lowerGuard = 0;
        while (state.State == ThreatHideComponent.StateLowering && lowerGuard++ < 200) { rt.Step(); scaredy.SyncVisualFrame(); }
        await Frames(1);
        Log($"SCAREDY scared tick0: steps={lowerGuard} state={state.State} anim={body.CurrentAnimation?.Name}@{body.CurrentAnimation?.StartFrame} cursor={Num(body.Cursor)} blend={body.MaxBlendCounter} speed={Num(body.Speed)} fps={Num(body.Speed * body.Definition!.Fps)}");
        Check("Scaredy: after 130 lowering ticks → SCARED with anim_scaredidle LOOP (original PlayBodyReanim REANIM_LOOP at retained 10fps)",
            state.State == ThreatHideComponent.StateScared && body.CurrentAnimation?.Name == "anim_scaredidle" &&
            Math.Abs(body.Speed - 10f / 12f) < 0.001f,
            $"state={state.State} anim={body.CurrentAnimation?.Name}@{(body.CurrentAnimation?.StartFrame ?? -1)} fps={Num(body.Speed * body.Definition!.Fps)} speed={Num(body.Speed)} blend={body.MaxBlendCounter} cursor={Num(body.Cursor)}");
        Check("Scaredy: SCARED entry begins a 10-tick blend (LOWERING→anim_scaredidle, source PlayBodyReanim blend=10)",
            body.MaxBlendCounter > 0 && body.MaxBlendCounter <= 10,
            $"blend={body.MaxBlendCounter} cursor={Num(body.Cursor)}");
        // Let the blend finish so the next pixel comparison measures looping alone.
        for (var i = 0; i < 15; i++) { rt.Step(); scaredy.SyncVisualFrame(); }
        var scaredCursorA = body.Cursor;
        var scaredA = await Shot("scaredy-scaredidle-a.png");
        SaveZoom(scaredA, crop, "scaredy-scaredidle-a-zoom.png");
        await Frames(2);
        for (var i = 0; i < 20; i++) { rt.Step(); scaredy.SyncVisualFrame(); }
        var scaredCursorB = body.Cursor;
        var scaredB = await Shot("scaredy-scaredidle-b.png");
        SaveZoom(scaredB, crop, "scaredy-scaredidle-b-zoom.png");
        await Frames(2);
        var scaredDelta = DiffCount(CropBytes(scaredA, crop), CropBytes(scaredB, crop));
        Log($"SCAREDY scaredidle: cursorA={Num(scaredCursorA)} cursorB={Num(scaredCursorB)} delta={Num(scaredCursorB - scaredCursorA)} pixelsChanged={scaredDelta} blend={body.MaxBlendCounter} state={state.State}");
        Check("Scaredy: SCARED does not freeze at frame 0 — anim_scaredidle keeps looping (cursor advances >1 frame, real pixels change while hidden)",
            state.State == ThreatHideComponent.StateScared && body.CurrentAnimation?.Name == "anim_scaredidle" &&
            scaredCursorB - scaredCursorA > 1f && scaredDelta > 8,
            $"state={state.State} anim={body.CurrentAnimation?.Name} cursorA={Num(scaredCursorA)} cursorB={Num(scaredCursorB)} delta={Num(scaredCursorB - scaredCursorA)} pixels={scaredDelta}");

        // Calm again: SCARED→RAISING (anim_grow, rolled 7..12, blend 10), then READY (anim_idle, rolled 10..15, blend 20).
        z.State.X = state.X + 300f;
        z.SyncVisualFrame();
        rt.Step();
        scaredy.SyncVisualFrame();
        await Frames(1);
        Log($"SCAREDY raising tick0: state={state.State} timer={state.StateTimer} rate={Num(state.StateAnimationRateFps)} anim={body.CurrentAnimation?.Name}@{body.CurrentAnimation?.StartFrame} cursor={Num(body.Cursor)} blend={body.MaxBlendCounter} speed={Num(body.Speed)}");
        Check("Scaredy: calm → RAISING anim_grow at rolled 7..12 fps and starts the 10-tick blend",
            state.State == ThreatHideComponent.StateRaising && body.CurrentAnimation?.Name == "anim_grow" &&
            state.StateAnimationRateFps >= 7f && state.StateAnimationRateFps <= 12f &&
            Math.Abs(body.Speed - state.StateAnimationRateFps / 12f) < 0.002f && body.MaxBlendCounter > 0 && body.MaxBlendCounter <= 10,
            $"state={state.State} anim={body.CurrentAnimation?.Name} timer={state.StateTimer} fps={Num(body.Speed * 12f)} blend={body.MaxBlendCounter}");
        var raiseGuard = 0;
        while (state.State == ThreatHideComponent.StateRaising && raiseGuard++ < 250) { rt.Step(); scaredy.SyncVisualFrame(); }
        await Frames(1);
        Log($"SCAREDY ready tick0: steps={raiseGuard} state={state.State} rate={Num(state.StateAnimationRateFps)} anim={body.CurrentAnimation?.Name}@{body.CurrentAnimation?.StartFrame} cursor={Num(body.Cursor)} blend={body.MaxBlendCounter} speed={Num(body.Speed)}");
        Check("Scaredy: RAISING→READY anim_idle at rolled 10..15 fps with a fresh 20-tick StartBlend (PlayIdleAnim blend=20)",
            state.State == ThreatHideComponent.StateReady && body.CurrentAnimation?.Name == "anim_idle" &&
            state.StateAnimationRateFps >= 10f && state.StateAnimationRateFps <= 15f &&
            Math.Abs(body.Speed - state.StateAnimationRateFps / 12f) < 0.002f && body.MaxBlendCounter > 10 && body.MaxBlendCounter <= 20,
            $"state={state.State} anim={body.CurrentAnimation?.Name} fps={Num(body.Speed * 12f)} blend={body.MaxBlendCounter}");
        var readyBlend0 = body.MaxBlendCounter;
        for (var i = 0; i < 25; i++) { rt.Step(); scaredy.SyncVisualFrame(); }
        Check("Scaredy: READY blend runs down to 0 and stays READY/anim_idle", state.State == ThreatHideComponent.StateReady && body.MaxBlendCounter == 0 && body.CurrentAnimation?.Name == "anim_idle",
            $"state={state.State} blur={body.MaxBlendCounter} start={readyBlend0} anim={body.CurrentAnimation?.Name}");

        // Park the test zombie far off-screen so any later frames are clean.
        z.State.X = 3000f;
        z.SetAiEnabled(false);
        z.SyncVisualFrame();
        await Frames(2);
    }
}
