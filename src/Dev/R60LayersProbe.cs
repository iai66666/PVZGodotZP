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
/// r60-layers independent runtime + real-window pixel probe.
///  - real LevelScene 2-7: Wall-nut blink overlay below the same-row zombie (effective Z + pixels);
///    armed Potato Mine light drawn inline after body track 16 and before front rocks 18..21
///    (layer order + pixel difference against a probe-only "glow on top" oracle); glow never
///    paints over a same-row corpse; FrameCountOverride + blinking duty for mFrameCount 10/7/5/4/3.
///  - synthetic real daytime LevelRuntime rig: sleeping Puff-shroom's Zzz player stays in row0
///    plant layer and a same-row zombie paints over it.
/// Run (windowed): Godot --path snapshot res://src/Dev/R60LayersProbe.tscn -- --out=...
/// </summary>
public partial class R60LayersProbe : Node
{
    private const BindingFlags F = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;
    private static readonly FieldInfo ActorsField = typeof(ActorSceneBridge).GetField("_actors", F)!;
    private string _out = "work/r60-layers-probe";
    private int _checks;
    private int _fail;
    private GameData _data = null!;
    private LevelAssets _assets = null!;
    private ActorCatalog _catalog = null!;

    public override void _Ready()
    {
        foreach (var a in OS.GetCmdlineUserArgs())
            if (a.StartsWith("--out=")) _out = a[6..];
        if (!Path.IsPathRooted(_out)) _out = Path.Combine(ProjectSettings.GlobalizePath("res://"), _out);
        Directory.CreateDirectory(_out);
        _ = Run();
    }

    private static string Num(float v) => v.ToString("0.####", CultureInfo.InvariantCulture);
    private void Log(string s) => GD.Print("R60LAYERS " + s);
    private void Check(string name, bool ok, string detail = "")
    {
        _checks++;
        if (!ok) _fail++;
        Log((ok ? "PASS " : "FAIL ") + name + (detail.Length > 0 ? " | " + detail : ""));
    }

    private static T? GetField<T>(object o, string n) where T : class =>
        o.GetType().GetField(n, F)?.GetValue(o) as T;
    private static void SetField(object o, string n, object? v)
    {
        var f = o.GetType().GetField(n, F) ?? throw new Exception("missing field " + n);
        f.SetValue(o, v);
    }
    private static List<Actor> ActorList(ActorSceneBridge b) =>
        ((IDictionary)ActorsField.GetValue(b)!).Values.Cast<Actor?>().Where(a => a != null).Select(a => a!).ToList();

    private static int EffectiveZ(CanvasItem node)
    {
        var z = 0;
        CanvasItem? cur = node;
        while (cur != null)
        {
            z += cur.ZIndex;
            cur = cur.GetParent() as CanvasItem;
        }
        return z;
    }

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
    private async Task<byte[]> ShotBytes(string file) => (await Shot(file)).GetData();

    private static bool Changed(byte[] a, byte[] b, int i) =>
        Math.Abs(a[i] - b[i]) + Math.Abs(a[i + 1] - b[i + 1]) + Math.Abs(a[i + 2] - b[i + 2]) > 6;

    private sealed class OracleStats
    {
        public int LowerPixels;
        public int UpperPixels;
        public int Overlap;
        public int FollowsUpper;
        public int Violations => Overlap - FollowsUpper;
        // Opaque-upper oracle: an upper layer contribution far from the empty frame cannot be
        // a faint antialias fringe. At those pixels the composited 'both' image must be closer
        // to upperOnly than to lowerOnly if the upper layer is really on top.
        public int OpaqueOverlap;
        public int CloserToUpper;
        public bool OpaqueUpperWins => OpaqueOverlap > 0 && CloserToUpper >= OpaqueOverlap * 0.9;
    }

    private static int ColorDistance(byte[] a, byte[] b, int i) =>
        Math.Abs(a[i] - b[i]) + Math.Abs(a[i + 1] - b[i + 1]) + Math.Abs(a[i + 2] - b[i + 2]);

    /// <summary>none = neither visible; lowerOnly = only the layer that must be underneath;
    /// upperOnly = only the layer that must be on top; both = both visible. In the pixel
    /// overlap, an upper layer that paints over the lower one must make "both" equal "upperOnly".</summary>
    private static OracleStats CompareLayers(byte[] none, byte[] lowerOnly, byte[] upperOnly, byte[] both)
    {
        var s = new OracleStats();
        for (var i = 0; i + 3 < none.Length; i += 4)
        {
            var lower = Changed(none, lowerOnly, i);
            var upper = Changed(none, upperOnly, i);
            if (lower) s.LowerPixels++;
            if (upper) s.UpperPixels++;
            if (!lower || !upper) continue;
            s.Overlap++;
            if (!Changed(both, upperOnly, i)) s.FollowsUpper++;
            var upperDiff = ColorDistance(upperOnly, none, i);
            if (upperDiff > 90)
            {
                s.OpaqueOverlap++;
                if (ColorDistance(both, upperOnly, i) < ColorDistance(both, lowerOnly, i)) s.CloserToUpper++;
            }
        }
        return s;
    }

    private static int DiffCount(byte[] a, byte[] b)
    {
        var count = 0;
        for (var i = 0; i + 3 < a.Length; i += 4)
            if (Changed(a, b, i)) count++;
        return count;
    }

    private static int MaskIntersect(byte[] baseline, byte[] a, byte[] b)
    {
        var count = 0;
        for (var i = 0; i + 3 < baseline.Length; i += 4)
            if (Changed(baseline, a, i) && Changed(baseline, b, i)) count++;
        return count;
    }

    private static int MaskDiff(byte[] none, byte[] onTop, byte[] actual, out int hiddenByRocks)
    {
        // Pixels painted by the glow when drawn on top (oracle) but NOT painted in the actual
        // inline render are pixels occluded by a later body track (front rocks 18..21).
        var top = 0;
        hiddenByRocks = 0;
        for (var i = 0; i + 3 < none.Length; i += 4)
        {
            if (!Changed(none, onTop, i)) continue;
            top++;
            if (!Changed(none, actual, i)) hiddenByRocks++;
        }
        return top;
    }

    /// <summary>True while a transient potato-mine rise dirt system still paints particles.
    /// It is a sibling ParticleEffectNode (effective Z equals the plant sprite slot) drawn after
    /// the mine; a live dirt clod over the bulb is not a body track and must not be counted as
    /// front-rock occlusion. Source: Plant::UpdatePotato spawns PARTICLE_POTATO_MINE_RISE at
    /// STATE_POTATO_RISING; it expires after about 120 ticks of particle system time.</summary>
    private static bool HasLiveRiseDirt(Node root)
    {
        foreach (var child in root.GetChildren())
        {
            if (child is ParticleEffectNode p && p.State is { } st &&
                string.Equals(st.Name, "potato_mine_rise", StringComparison.OrdinalIgnoreCase) &&
                !st.Finished)
                return true;
            if (HasLiveRiseDirt(child)) return true;
        }
        return false;
    }

    private string Profile(string name, int level)
    {
        var data = GameDataLoader.LoadEmbedded();
        var unlocks = data.Plants.Select(p => p.Id).Append("SHOVEL").Distinct().ToList();
        var payload = new Dictionary<string, object?>
        {
            ["Name"] = "R60LayersProbe", ["Language"] = "en", ["Level"] = level,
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
        while (rt.Phase != LevelPhase.Battle && guard++ < 50000)
        {
            if (rt.Phase == LevelPhase.Chooser && !confirmed)
            {
                var pool = rt.ChooserPoolSeedIds.ToList();
                Log($"CHOOSER pool=[{string.Join(",", pool)}] picks=[{string.Join(",", picks)}]");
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

    private async Task Run()
    {
        try
        {
            _data = GameDataLoader.LoadEmbedded();
            _assets = new LevelAssets();
            _catalog = ActorCatalog.LoadEmbedded();
            try { await RunRealLevel(); }
            catch (Exception e) { Check("RunRealLevel section completed", false, e.ToString()); }
            try { await RunDaySleep(); }
            catch (Exception e) { Check("RunDaySleep section completed", false, e.ToString()); }
            Log($"SUMMARY checks={_checks} failed={_fail}");
            GetTree().Quit(_fail == 0 ? 0 : 1);
        }
        catch (Exception e)
        {
            Log("EXCEPTION " + e);
            GetTree().Quit(2);
        }
    }

    private static int Slot(LevelRuntime rt, string seed)
    {
        for (var i = 0; i < rt.BattleCards.Count; i++)
            if (string.Equals(rt.BattleCards[i].SeedId, seed, StringComparison.OrdinalIgnoreCase)) return i;
        return -1;
    }

    // ---------------------------------------------------------------------------------------
    // Real LevelScene 2-7
    // ---------------------------------------------------------------------------------------
    private async Task RunRealLevel()
    {
        var picks = new[] { "PUFF_SHROOM", "SUN_SHROOM", "FUME_SHROOM", "POTATO_MINE", "WALL_NUT", "SCAREDY_SHROOM" };
        var (lv, rt, bridge) = await RealLevel("layers_2_7", "2-7", picks, 17);
        try
        {
            rt.Step();
            await Frames(2);
            var plants = new[] { ("PUFF_SHROOM", 1, 0), ("SUN_SHROOM", 2, 0), ("FUME_SHROOM", 1, 1), ("POTATO_MINE", 3, 2), ("WALL_NUT", 4, 1) };
            foreach (var (card, col, row) in plants)
            {
                var ok = rt.TryPlant(Slot(rt, card), col, row);
                Check($"2-7 real TryPlant {card} col{col} row{row}", ok);
            }
            for (var i = 0; i < 4; i++) rt.Step();
            await Frames(2);
            var puff = ActorList(bridge).OfType<PlantActor>().FirstOrDefault(a => a.State.IsPlant && a.State.IsAlive && a.State.ActorId.Value == "P_09");
            var sun = ActorList(bridge).OfType<PlantActor>().FirstOrDefault(a => a.State.IsPlant && a.State.IsAlive && a.State.ActorId.Value == "P_10");
            var fume = ActorList(bridge).OfType<PlantActor>().FirstOrDefault(a => a.State.IsPlant && a.State.IsAlive && a.State.ActorId.Value == "P_11");
            var mine = ActorList(bridge).OfType<PlantActor>().FirstOrDefault(a => a.State.IsPlant && a.State.IsAlive && a.State.ActorId.Value == "P_05");
            var wall = ActorList(bridge).OfType<PlantActor>().FirstOrDefault(a => a.State.IsPlant && a.State.IsAlive && a.State.ActorId.Value == "P_04");
            Check("2-7 actors bound: Puff, Sun, Fume, PotatoMine, Wall-nut", puff != null && sun != null && fume != null && mine != null && wall != null,
                $"puff={puff != null} sun={sun != null} fume={fume != null} mine={mine != null} wall={wall != null}");
            if (wall == null || mine == null) return;

            // ------------------------------------------------------------ 1) Blink under same-row zombie
            var wallState = wall.State;
            var blinkState = wallState.PlantBlink;
            Check("Wall-nut has a simulation-owned blink clock", blinkState != null);
            if (blinkState != null)
            {
                blinkState.Countdown = 1;
                rt.Step();
                wall.SyncVisualFrame();
                var blink = wall.BlinkLayer;
                Check("Wall-nut blink Active → real BlinkLayer ReanimPlayer created", blink != null && blinkState.Active,
                    $"blink={(blink == null ? "null" : blink.Name)} active={blinkState.Active} anim={blinkState.ActiveAnimation} frames={blinkState.ActiveFrames} elapsed={blinkState.ActiveElapsedTicks}");
                // Spawn a same-row zombie where it covers the Wall-nut eye region.
                var wallX = wallState.X;
                var spawned = rt.SpawnZombieAtForTest("Z_01", wallX + 6f, wallState.Row);
                rt.Step();
                wall.SyncVisualFrame();
                await Frames(2);
                var z = ActorList(bridge).OfType<ZombieActor>()
                    .Where(a => a.State.IsZombie && a.State.Row == wallState.Row && !a.State.RemoveRequested)
                    .OrderByDescending(a => a.State.Handle).FirstOrDefault();
                Check("real 2-7 Z_01 spawned in Wall-nut's row", spawned && z != null,
                    $"spawned={spawned} zombie={(z == null ? "null" : z.State.X.ToString("0.##") + "," + z.State.Row)}");
                if (blink != null && z != null)
                {
                    // If blink ended on the spawn tick, re-arm it once.
                    for (var attempt = 0; attempt < 8 && (!blinkState.Active || wall.BlinkLayer == null || wall.BlinkLayer.GetVisibleTrackNames().Count == 0); attempt++)
                    {
                        if (!blinkState.Active)
                        {
                            blinkState.Countdown = 1;
                        }
                        rt.Step();
                        wall.SyncVisualFrame();
                        blink = wall.BlinkLayer;
                        if (blink == null) break;
                    }
                    blink = wall.BlinkLayer;
                    Check("blink overlay exists and shows a visible track at capture time",
                        blink != null && blinkState.Active && blink.GetVisibleTrackNames().Count > 0,
                        $"active={blinkState.Active} anim={blinkState.ActiveAnimation} elapsed={blinkState.ActiveElapsedTicks} frames={blinkState.ActiveFrames} visible={(blink == null ? -1 : blink.GetVisibleTrackNames().Count)}");
                    if (blink != null)
                    {
                        var body = wall.Sprite!.Body!;
                        Log($"Z BLINK wallRoot={wall.ZIndex} wallEff={EffectiveZ(wall.Sprite)} bodyZ={body.ZIndex} blinkZ={blink.ZIndex} blinkZAsRel={blink.ZAsRelative} blinkEff={EffectiveZ(blink)} zombieRoot={z.ZIndex} zombieEff={EffectiveZ(z)} bodyIndex={body.GetIndex()} blinkIndex={blink.GetIndex()}");
                        Check("Blink ZIndex is 0 relative (plant slot) and effective Z == plant layer",
                            blink.ZIndex == 0 && blink.ZAsRelative && EffectiveZ(blink) == EffectiveZ(wall.Sprite) && blink.GetIndex() > body.GetIndex());
                        Check("Blink effective Z is strictly below same-row zombie actor Z",
                            EffectiveZ(blink) < EffectiveZ(z) && z.ZIndex == RowBandZ.ZombieBody(wallState.Row) && wall.ZIndex == RowBandZ.Plant(wallState.Row),
                            $"blinkEff={EffectiveZ(blink)} zombieEff={EffectiveZ(z)}");
                        blink.Visible = false;
                        Image[]? bestImgs = null;
                        OracleStats? best = null;
                        var saved = false;
                        string[] shotNames = { "01_blink_none.png", "01_blink_only.png", "01_zombie_only.png", "01_blink_and_zombie.png" };
                        // The twitch clip's first visible frame only repaints one eye. Slide the
                        // same zombie horizontally (state.X, no tick) until its opaque body
                        // overlaps those blink pixels, then run the 4-state pixel oracle.
                        foreach (var offset in new[] { -15f, -25f, -35f, -5f, -45f, -60f, 6f, 15f })
                        {
                            z.State.X = wallState.X + offset;
                            z.Visible = true; blink.Visible = true; z.SyncVisualFrame(); await Frames(2);
                            blink.Visible = false; z.Visible = false; await Frames(2);
                            var imNone = await Shot("");
                            blink.Visible = true; await Frames(2);
                            var imLower = await Shot("");
                            blink.Visible = false; z.Visible = true; await Frames(2);
                            var imUpper = await Shot("");
                            blink.Visible = true; await Frames(2);
                            var imBoth = await Shot("");
                            var st = CompareLayers(imNone.GetData(), imLower.GetData(), imUpper.GetData(), imBoth.GetData());
                            if (best == null || (st.OpaqueUpperWins && !best.OpaqueUpperWins) ||
                                (st.OpaqueUpperWins == best.OpaqueUpperWins && st.OpaqueOverlap > best.OpaqueOverlap))
                            {
                                best = st;
                                bestImgs = new[] { imNone, imLower, imUpper, imBoth };
                            }
                            if (st.LowerPixels > 20 && st.OpaqueOverlap > 15 && st.OpaqueUpperWins)
                            {
                                best = st; bestImgs = new[] { imNone, imLower, imUpper, imBoth }; saved = true;
                                Log($"BLINK ORACLE offset={Num(offset)} blinkPixels={st.LowerPixels} zombiePixels={st.UpperPixels} overlap={st.Overlap} opaqueOverlap={st.OpaqueOverlap} closerUpper={st.CloserToUpper}");
                                break;
                            }
                        }
                        if (bestImgs != null)
                            for (var k = 0; k < shotNames.Length; k++) bestImgs[k].SavePng(Path.Combine(_out, shotNames[k]));
                        Check("PIXEL ORACLE: same-row zombie paints over the blink overlay (not vice versa)",
                            saved && best != null && best.LowerPixels > 20 && best.OpaqueOverlap > 15 && best.OpaqueUpperWins,
                            $"blinkPixels={best?.LowerPixels} zombiePixels={best?.UpperPixels} overlap={best?.Overlap} opaqueOverlap={best?.OpaqueOverlap} closerUpper={best?.CloserToUpper} followsUpper={best?.FollowsUpper} violations={best?.Violations}");
                        // Negative control: lift the same Blink node to probe-only ZIndex=2 (above the
                        // zombie layer, like the old positive-Z bug) and confirm the identical oracle
                        // detects the reversed ordering.
                        // r92: blink is drawn inline inside the body's ordered layers, so a sibling
                        // ZIndex no longer decides its paint order. Detach it to recreate the old
                        // top-sibling draw as the negative control, then re-attach inline below.
                        var blinkWasInline = blink.InlineAttached;
                        if (blinkWasInline) body.DetachInline(blink);
                        // RowBandZ stride100: plant0 -> zombie body10 gap is now 10 slots. The old probe-only +2
                        // no longer reaches the zombie layer; use the same relative lift that crosses the
                        // now-wider gap (ZombieBody - Plant + 2 = 12 for row1) to recreate the old over-z draw.
                        blink.ZIndex = RowBandZ.ZombieBody(wallState.Row) - RowBandZ.Plant(wallState.Row) + 2;
                        await Frames(2);
                        blink.Visible = false; z.Visible = false; await Frames(2);
                        var negNone = await ShotBytes("");
                        blink.Visible = true; await Frames(2);
                        var negLower = await ShotBytes("");
                        blink.Visible = false; z.Visible = true; await Frames(2);
                        var negUpper = await ShotBytes("");
                        blink.Visible = true; await Frames(2);
                        var negBoth = await ShotBytes("");
                        var neg = CompareLayers(negNone, negLower, negUpper, negBoth);
                        Check("NEGATIVE CONTROL: raising Blink to probe-only ZIndex=RowBandZ.ZombieBody(row)-RowBandZ.Plant(row)+2 flips the pixel oracle to blink-over-zombie",
                            neg.OpaqueOverlap > 15 && !neg.OpaqueUpperWins,
                            $"opaqueOverlap={neg.OpaqueOverlap} closerUpper={neg.CloserToUpper} (expected << overlap) followsUpper={neg.FollowsUpper} violations={neg.Violations}");
                        blink.ZIndex = 0;
                        if (blinkWasInline) body.AttachInline(blink, "anim_face");
                        z.Visible = true; blink.Visible = true; z.SyncVisualFrame(); await Frames(2);
                    }
                }
            }

            // ------------------------------------------------------------ 2) Armed mine light: inline + dynamic frame count
            var mineState = mine.State;
            var guard = 0;
            while (mineState.State != ProximityMineComponent.StateArmed && guard++ < 1700)
                rt.Step();
            Check("real 2-7 Potato Mine armed after stepping real runtime", mineState.State == ProximityMineComponent.StateArmed,
                $"state={mineState.State} steps={guard} armedRate={Num(mineState.MineArmedRateFps)}");
            if (mineState.State != ProximityMineComponent.StateArmed) return;
            mine.SyncVisualFrame();
            var sprite = mine.Sprite!;
            var mbody = sprite.Body!;
            var glow = sprite.GetNodeOrNull<ReanimPlayer>("MineGlow");
            Check("MineGlow exists after arming", glow != null);
            if (glow == null) return;
            Check("MineGlow is inline-attached (no positive ZIndex sibling); AutoAdvance off; frame count starts at 10",
                glow.InlineAttached && glow.AutoAdvance == false && glow.ZIndex == 0 && glow.ZAsRelative &&
                glow.FrameCountOverride == 10 && mineState.MineGlowFrameCount == 10,
                $"inline={glow.InlineAttached} auto={glow.AutoAdvance} z={glow.ZIndex} override={glow.FrameCountOverride} stateCount={mineState.MineGlowFrameCount} effZ={EffectiveZ(glow)}/{EffectiveZ(sprite)}");
            Check("MineGlow effective Z equals the plant layer (row*10), never the zombie layer",
                EffectiveZ(glow) == EffectiveZ(sprite),
                $"glowEff={EffectiveZ(glow)} spriteEff={EffectiveZ(sprite)} actorZ={mine.ZIndex} row={mineState.Row}");
            Check("Body's own anim_glow track is hidden (original RENDER_GROUP_HIDDEN); the attached light is the only source",
                mbody.HiddenTracks.Contains("anim_glow"));
            Check("MineGlow OverlayTransform equals body anim_light attach delta at armed base frame 20",
                glow.OverlayTransform == mbody.GetAttachOverlayTransform("anim_light", 20),
                $"overlay={glow.OverlayTransform} expected={mbody.GetAttachOverlayTransform("anim_light", 20)}");
            var layers = mbody.GetChildren().OfType<ReanimTrackLayer>().ToList();
            var layerDesc = string.Join("," , layers.Select(l => l.Name + (l.AttachmentPlayer != null ? "[attach]" : "")));
            Log("MINE ordered layer children: " + layerDesc);
            var host16 = layers.FindLastIndex(l => l.AttachmentPlayer == null && l.Name.ToString().StartsWith("Track_16_"));
            var host18 = layers.FindIndex(l => l.AttachmentPlayer == null && l.Name.ToString().StartsWith("Track_18_"));
            var attachFirst = layers.FindIndex(l => ReferenceEquals(l.AttachmentPlayer, glow));
            var attachLast = layers.FindLastIndex(l => ReferenceEquals(l.AttachmentPlayer, glow));
            Check("ORDERED LAYERS: host track16(anim_light) → inline light attachment → host track18..21 (front rocks)",
                host16 >= 0 && attachFirst > host16 && host18 > attachLast && attachFirst >= 0 &&
                layers.Count(l => l.AttachmentPlayer != null) >= 2,
                $"host16={host16} attach=[{attachFirst}..{attachLast}] host18={host18} total={layers.Count}");
            Check("glow player hides every track except anim_glow; at cursor 0 its visible track is exactly anim_glow",
                glow.GetVisibleTrackNames().Count == 1 && glow.GetVisibleTrackNames()[0] == "anim_glow",
                $"cursor={Num(glow.Cursor)} override={glow.FrameCountOverride} visible=[{string.Join(",", glow.GetVisibleTrackNames())}]");

            // Make sure the light is in its visible frame window for the pixel captures, and let
            // the transient potato mine rise dirt (potato_mine_rise) expire first. Those dirt
            // clods are a sibling ParticleEffectNode at the plant's own effective Z drawn after
            // the sprite, so while alive they paint over the bulb (and over the inline light).
            // They are NOT body tracks 18..21 and must not be mistaken for front-rock occlusion.
            var dirtWait = 0;
            for (; dirtWait < 300 &&
                   (!glow.GetVisibleTrackNames().Contains("anim_glow") || HasLiveRiseDirt(lv)); dirtWait++)
            {
                rt.Step();
                mine.SyncVisualFrame();
            }
            var dirtFinished = !HasLiveRiseDirt(lv);
            if (dirtWait > 0) await Frames(2);
            Check("glow is in its visible frame window for the real-window rock occlusion oracle (transient rise dirt expired)",
                glow.GetVisibleTrackNames().Contains("anim_glow") && dirtFinished,
                $"cursor={Num(glow.Cursor)} frame={glow.CurrentGlobalFrame} override={glow.FrameCountOverride} dirtWaitSteps={dirtWait} dirtFinished={dirtFinished} mineState={mineState.State}");

            // Clean-state capture: after the rise dirt has expired nothing from a later body
            // track overlaps the light at its authored pose, so the inline render must equal an
            // independent oracle that draws only anim_glow above the whole sprite. This proves
            // the light really paints above its host track16 (anim_light) and earlier tracks.
            var actualNatural = await ShotBytes("03_mine_natural_inline_actual.png");
            glow.HiddenTracks.Add("anim_glow");
            mbody.QueueRedraw();
            foreach (var l in layers) l.QueueRedraw();
            await Frames(2);
            var withoutNatural = await ShotBytes("03_mine_natural_without_glow.png");
            glow.HiddenTracks.Remove("anim_glow");
            mbody.QueueRedraw();
            foreach (var l in layers) l.QueueRedraw();
            await Frames(2);
            var top = new ReanimPlayer { Name = "OracleGlowOnTop", AutoAdvance = false, ZIndex = 1 };
            sprite.AddChild(top);
            top.Configure(mbody.Definition!, "anim_glow", true, glow.Speed);
            foreach (var t in mbody.Definition!.Tracks)
                if (!string.Equals(t.Name, "anim_glow", StringComparison.OrdinalIgnoreCase))
                    top.HiddenTracks.Add(t.Name);
            var authoredOverlay = glow.OverlayTransform;
            top.OverlayTransform = authoredOverlay;
            top.FrameCountOverride = glow.FrameCountOverride;
            top.SeekFramePosition(glow.Cursor);
            top.Visible = true;
            await Frames(2);
            var onTopNatural = await ShotBytes("03_mine_natural_oracle_on_top.png");
            top.Visible = false;
            await Frames(1);
            var naturalActualPx = DiffCount(withoutNatural, actualNatural);
            var naturalTopPx = DiffCount(withoutNatural, onTopNatural);
            var naturalShared = MaskIntersect(withoutNatural, actualNatural, onTopNatural);
            Log($"CLEAN NATURAL ORACLE actualGlowPixels={naturalActualPx} topOraclePixels={naturalTopPx} shared={naturalShared}");

            // Front-rock order pixel oracle. Source geometry (PotatoMine.json armed frame 20):
            // the attached light quad sits at x21.1..57.9,y5.3..42.1 while the later front-rock
            // tracks 18..21 (rock6/rock1/rock3/rock5) occupy y>=63.7 through the armed loop --
            // the authored pose never overlaps, so original draw order is not observable there
            // (the old 3/14 px came from the transient rise dirt, see HasLiveRiseDirt above).
            // Probe-only: slide the real rock5 leaf layers (host track 21, x38.5..55.8,y70.4..80.0)
            // up 42 reanim units so that real opaque rock paints across the real anim_glow quad.
            // The light stays at its authored overlay; layer order, tracks, definitions,
            // textures and production code are untouched and the layer positions are restored.
            const float probeRockLiftY = -42f;
            var rock5Layers = layers.Where(l => l.Name.ToString().StartsWith("Track_21_", StringComparison.Ordinal)).ToList();
            foreach (var rl in rock5Layers) rl.Position = new Vector2(0f, probeRockLiftY);
            await Frames(3);
            var actual = await ShotBytes("03_mine_inline_actual.png");
            glow.HiddenTracks.Add("anim_glow");
            mbody.QueueRedraw();
            foreach (var l in layers) l.QueueRedraw();
            await Frames(2);
            var without = await ShotBytes("03_mine_without_glow.png");
            top.Visible = true;
            await Frames(2);
            var onTop = await ShotBytes("03_oracle_glow_on_top.png");
            top.Visible = false;
            glow.HiddenTracks.Remove("anim_glow");
            mbody.QueueRedraw();
            foreach (var l in layers) l.QueueRedraw();
            await Frames(2);
            foreach (var rl in rock5Layers) rl.Position = Vector2.Zero;
            await Frames(2);
            var occluded = MaskDiff(without, onTop, actual, out var hiddenByRocks);
            var actualPixels = DiffCount(without, actual);
            Check("PIXEL ORACLE: inline glow (host track16) equals the top oracle when clean and is occluded by the later front-rock layer in a probe-only forced overlap",
                naturalShared >= naturalActualPx * 0.98 && naturalActualPx >= naturalTopPx * 0.85 && naturalActualPx <= naturalTopPx * 1.05 &&
                occluded > 25 && hiddenByRocks > 8 && actualPixels > 10 && actualPixels < occluded,
                $"naturalActualGlowPixels={naturalActualPx} naturalTopOraclePixels={naturalTopPx} naturalShared={naturalShared} oracleTopPixels={occluded} actualInlinePixels={actualPixels} hiddenByFrontRocks={hiddenByRocks} rockLiftY={Num(probeRockLiftY)} rock5Layers={rock5Layers.Count} dirtWaitSteps={dirtWait} dirtFinished={dirtFinished}");
            sprite.RemoveChild(top);
            top.QueueFree();
            await Frames(1);

            // ------------------------------------------------------------ 3) Glow never over a same-row corpse
            var mineX = mineState.X;
            var spawnedCorpse = rt.SpawnZombieAtForTest("Z_01", mineX + 25f, mineState.Row);
            var cz = ActorList(bridge).OfType<ZombieActor>()
                .Where(a => a.State.IsZombie && a.State.Row == mineState.Row && !a.State.RemoveRequested)
                .OrderByDescending(a => a.State.Handle).FirstOrDefault();
            Check("2-7 corpse probe: real Z_01 spawned overlapping the mine row", spawnedCorpse && cz != null);
            if (cz != null)
            {
                // Lethal damage immediately, before the next board tick can run the mine's ARMED check.
                ActorSimulation.ApplyDamage(cz.State, 100000, DamageKind.Normal, bridge);
                rt.Step();
                await Frames(2);
                Check("2-7 corpse probe: Z_01 is dying/dead while the mine stays armed",
                    cz.State.Phase is ActorPhase.Dying or ActorPhase.Dead && mineState.State == ProximityMineComponent.StateArmed && mineState.IsAlive,
                    $"phase={cz.State.Phase} mineState={mineState.State} mineAlive={mineState.IsAlive} corpseVisible={cz.Visible}");
                var corpseOracle = false;
                OracleStats? best = null;
                Image[]? bestImgs = null;
                foreach (var offset in new[] { 25f, 0f, 45f, -15f, 65f, 15f, 80f })
                {
                    if (!GodotObject.IsInstanceValid(cz) || cz.State.RemoveRequested) break;
                    cz.State.X = mineX + offset;
                    cz.Visible = true;
                    cz.SyncVisualFrame();
                    cz.Visible = true;
                    // Step only until the glow is visible but keep the corpse alive (anim_death is long).
                    for (var i = 0; i < 100 && !glow.GetVisibleTrackNames().Contains("anim_glow"); i++)
                    {
                        rt.Step();
                        mine.SyncVisualFrame();
                        if (!GodotObject.IsInstanceValid(cz) || cz.State.RemoveRequested) break;
                    }
                    await Frames(2);
                    if (!GodotObject.IsInstanceValid(cz) || cz.State.RemoveRequested) break;
                    if (!glow.GetVisibleTrackNames().Contains("anim_glow")) continue;
                    glow.HiddenTracks.Add("anim_glow"); cz.Visible = false; await Frames(2);
                    var emptyIm = await Shot("");
                    glow.HiddenTracks.Remove("anim_glow"); await Frames(2);
                    var glowOnlyIm = await Shot("");
                    glow.HiddenTracks.Add("anim_glow"); cz.Visible = true; await Frames(2);
                    var corpseOnlyIm = await Shot("");
                    glow.HiddenTracks.Remove("anim_glow"); await Frames(2);
                    var bothIm = await Shot("");
                    var st = CompareLayers(emptyIm.GetData(), glowOnlyIm.GetData(), corpseOnlyIm.GetData(), bothIm.GetData());
                    if (best == null || (st.OpaqueUpperWins && !best.OpaqueUpperWins) ||
                        (st.OpaqueUpperWins == best.OpaqueUpperWins && st.OpaqueOverlap > best.OpaqueOverlap))
                    {
                        best = st;
                        bestImgs = new[] { emptyIm, glowOnlyIm, corpseOnlyIm, bothIm };
                    }
                    if (st.OpaqueOverlap > 12 && st.OpaqueUpperWins)
                    {
                        best = st;
                        bestImgs = new[] { emptyIm, glowOnlyIm, corpseOnlyIm, bothIm };
                        corpseOracle = true;
                        Log($"CORPSE ORACLE offset={Num(offset)} glowPixels={st.LowerPixels} corpsePixels={st.UpperPixels} overlap={st.Overlap} opaqueOverlap={st.OpaqueOverlap} closerUpper={st.CloserToUpper} followsCorpse={st.FollowsUpper} violations={st.Violations}");
                        break;
                    }
                }
                if (bestImgs != null)
                {
                    string[] cnames = { "04_mine_glow_vs_corpse_none.png", "04_mine_glow_vs_corpse_glow_only.png", "04_mine_glow_vs_corpse_corpse_only.png", "04_mine_glow_vs_corpse_both.png" };
                    for (var k = 0; k < cnames.Length; k++) bestImgs[k].SavePng(Path.Combine(_out, cnames[k]));
                }
                if (best != null) Log($"CORPSE ORACLE best overlap={best.Overlap} opaqueOverlap={best.OpaqueOverlap} closerUpper={best.CloserToUpper} lower={best.LowerPixels} upper={best.UpperPixels} violations={best.Violations}");
                Check("PIXEL ORACLE: armed mine glow never paints over same-row dying zombie (corpse covers glow in overlap)",
                    corpseOracle && best != null && best.OpaqueOverlap > 12 && best.OpaqueUpperWins,
                    best == null ? "no overlap found" : $"opaqueOverlap={best.OpaqueOverlap} closerUpper={best.CloserToUpper} overlap={best.Overlap} violations={best.Violations} glowPx={best.LowerPixels} corpsePx={best.UpperPixels}");
            }

            // ------------------------------------------------------------ 4) Dynamic mFrameCount 10..3 and blink duty
            // Spawn one live row-2 zombie kept at fixed distances (reset X before every tick).
            var liveSpawned = rt.SpawnZombieAtForTest("Z_01", mineX + 19f + 92f, mineState.Row);
            var dz = ActorList(bridge).OfType<ZombieActor>()
                .Where(a => a.State.IsZombie && a.State.Row == mineState.Row && a.State.IsAlive)
                .OrderByDescending(a => a.State.Handle).FirstOrDefault();
            Check("dynamic probe: live row-2 Z_01 spawned outside the mine's target range", liveSpawned && dz != null);
            if (dz != null)
            {
                var cases = new (float Distance, int ExpectedCount)[]
                {
                    (92f, 5), (71f, 4), (48f, 3), (250f, 10), (130f, 7), (100f, 5),
                };
                foreach (var (distance, expectedCount) in cases)
                {
                    var targetX = mineX + 19f + distance;
                    var ticks = 450;
                    var visible = 0;
                    var countOk = 0;
                    var overrideOk = 0;
                    var otherCounts = new SortedDictionary<int, int>();
                    for (var t = 0; t < ticks; t++)
                    {
                        dz.State.X = targetX;
                        rt.Step();
                        mine.SyncVisualFrame();
                        var count = mineState.MineGlowFrameCount;
                        if (count == expectedCount) countOk++;
                        else otherCounts[count] = otherCounts.GetValueOrDefault(count) + 1;
                        if (glow.FrameCountOverride == count) overrideOk++;
                        if (!mineState.IsAlive) break;
                        if (glow.GetVisibleTrackNames().Contains("anim_glow")) visible++;
                    }
                    var duty = visible / (float)ticks;
                    var expectedDuty = 1f / (expectedCount - 1);
                    Check($"mFrameCount distance={Num(distance)} → {expectedCount}; override mirrors state every tick",
                        mineState.IsAlive && countOk >= ticks - 2 && overrideOk >= ticks - 2,
                        $"countOk={countOk}/{ticks} overrideOk={overrideOk} other=[{string.Join(",", otherCounts.Select(kv => kv.Key + "x" + kv.Value))}] mineAlive={mineState.IsAlive} state={mineState.State}");
                    Check($"glow duty at mFrameCount={expectedCount}: visible ticks ≈ 1/{expectedCount - 1} of the loop",
                        MathF.Abs(duty - expectedDuty) <= 0.065f,
                        $"visible={visible}/{ticks} duty={Num(duty)} expected≈{Num(expectedDuty)} cursor={Num(glow.Cursor)} frame={glow.CurrentGlobalFrame}");
                    if (!mineState.IsAlive) break;
                }
            }
            Check("mine stayed armed throughout the light/duty tests", mineState.State == ProximityMineComponent.StateArmed && mineState.IsAlive,
                $"state={mineState.State} alive={mineState.IsAlive} glow={Num(glow.Cursor)} override={glow.FrameCountOverride}");

            // ------------------------------------------------------------ 5) IceTrap front/back stay in the zombie's own slot
            rt.SpawnZombieAtForTest("Z_01", 500f, 3);
            var iceA = ActorList(bridge).OfType<ZombieActor>()
                .Where(x => x.State.IsZombie && x.State.Row == 3 && x.State.IsAlive).OrderByDescending(x => x.State.Handle).FirstOrDefault();
            if (iceA != null)
            {
                // State injection on the real actor (same fields IceShroom::HitIceTrap sets): freeze A.
                iceA.State.IceTrapTicks = 700;
                iceA.State.ChilledTicks = 700;
            }
            rt.SpawnZombieAtForTest("Z_01", 500f, 3);
            var iceB = ActorList(bridge).OfType<ZombieActor>()
                .Where(x => x.State.IsZombie && x.State.Row == 3 && !ReferenceEquals(x, iceA) && x.State.IsAlive)
                .OrderByDescending(x => x.State.Handle).FirstOrDefault();
            rt.Step();
            iceA?.SyncVisualFrame();
            iceB?.SyncVisualFrame();
            await Frames(2);
            var iceFront = iceA?.GetNodeOrNull<Sprite2D>("IceTrapFront");
            var iceBack = iceA?.GetNodeOrNull<Sprite2D>("IceTrapBack");
            Check("2-7 ice trap: frozen zombie A shows both ice overlays; later same-row zombie B exists",
                iceA != null && iceB != null && iceFront != null && iceBack != null && iceFront.Visible && iceBack.Visible,
                $"A={iceA?.State.Handle} B={iceB?.State.Handle} front={iceFront != null} back={iceBack != null} iceTicks={iceA?.State.IceTrapTicks}");
            if (iceA != null && iceB != null && iceFront != null && iceBack != null)
            {
                Log($"Z ICETRAP A.root={iceA.ZIndex} A.eff={EffectiveZ(iceA)} B.root={iceB.ZIndex} B.eff={EffectiveZ(iceB)} back.z={iceBack.ZIndex} back.eff={EffectiveZ(iceBack)} front.z={iceFront.ZIndex} front.eff={EffectiveZ(iceFront)} backIdx={iceBack.GetIndex()} spriteIdx={iceA.Sprite!.GetIndex()} frontIdx={iceFront.GetIndex()}");
                Check("IceTrapBack/Front are relative ZIndex 0 and their effective Z equals the owning zombie's slot (never row*10+2 above other zombies)",
                    iceFront.ZIndex == 0 && iceBack.ZIndex == 0 && iceFront.ZAsRelative && iceBack.ZAsRelative &&
                    EffectiveZ(iceFront) == EffectiveZ(iceA) && EffectiveZ(iceBack) == EffectiveZ(iceA) && EffectiveZ(iceA) == EffectiveZ(iceB) &&
                    iceA.ZIndex == RowBandZ.ZombieBody(iceA.State.Row),
                    $"frontEff={EffectiveZ(iceFront)} backEff={EffectiveZ(iceBack)} Aeff={EffectiveZ(iceA)} Beff={EffectiveZ(iceB)} Aroot={iceA.ZIndex}");
                Check("IceTrap tree order: Back before Sprite (behind body), Front after Sprite (in front of its own body only)",
                    iceBack.GetIndex() < iceA.Sprite.GetIndex() && iceFront.GetIndex() > iceA.Sprite.GetIndex(),
                    $"backIdx={iceBack.GetIndex()} spriteIdx={iceA.Sprite.GetIndex()} frontIdx={iceFront.GetIndex()}");
                // Isolate the two ice overlays from the frozen zombie's own body (Sprite.Visible=false
                // hides Sprite/Body but keeps the sibling IceTrapBack/Front children on screen), so
                // the 4-state pixel oracle measures only ice-vs-later-zombie ordering.
                iceA.Visible = false; iceB.Visible = false; await Frames(2);
                var iNone = await ShotBytes("05_icetrap_none.png");
                iceA.Visible = true; iceA.Sprite!.Visible = false; await Frames(2);
                var iLower = await ShotBytes("05_icetrap_overlays_only.png");
                iceA.Visible = false; iceA.Sprite.Visible = true; iceB.Visible = true; await Frames(2);
                var iUpper = await ShotBytes("05_icetrap_other_zombie_only.png");
                iceA.Visible = true; iceA.Sprite.Visible = false; await Frames(2);
                var iBoth = await ShotBytes("05_icetrap_ice_vs_later_zombie.png");
                iceA.Sprite.Visible = true; iceA.Visible = true; await Frames(2);
                var ist = CompareLayers(iNone, iLower, iUpper, iBoth);
                Check("PIXEL ORACLE: a later same-row zombie covers the frozen zombie's IceTrap overlays (no row*10+2 overlay)",
                    ist.LowerPixels > 50 && ist.OpaqueOverlap > 40 && ist.OpaqueUpperWins,
                    $"icePixels={ist.LowerPixels} otherZombiePixels={ist.UpperPixels} overlap={ist.Overlap} opaqueOverlap={ist.OpaqueOverlap} closerUpper={ist.CloserToUpper} followsUpper={ist.FollowsUpper}");
                // Negative control: old relative ZIndex +1 made IceTrapFront row*10+2, above B.
                iceFront.ZIndex = 1; await Frames(2);
                iceA.Visible = false; iceB.Visible = false; await Frames(2);
                var nNone = await ShotBytes("");
                iceA.Visible = true; iceA.Sprite.Visible = false; await Frames(2);
                var nLower = await ShotBytes("");
                iceA.Visible = false; iceA.Sprite.Visible = true; iceB.Visible = true; await Frames(2);
                var nUpper = await ShotBytes("");
                iceA.Visible = true; iceA.Sprite.Visible = false; await Frames(2);
                var nBoth = await ShotBytes("");
                var nist = CompareLayers(nNone, nLower, nUpper, nBoth);
                Check("NEGATIVE CONTROL: restoring old IceTrapFront ZIndex=+1 lets the ice paint over the later zombie and flips the oracle",
                    nist.OpaqueOverlap > 40 && !nist.OpaqueUpperWins,
                    $"opaqueOverlap={nist.OpaqueOverlap} closerUpper={nist.CloserToUpper} followsUpper={nist.FollowsUpper} violations={nist.Violations}");
                iceFront.ZIndex = 0; iceA.Sprite.Visible = true; iceA.Visible = true; iceB.Visible = true; await Frames(2);
            }

            // ------------------------------------------------------------ 6) Flag zombie companion attachment stays in its zombie slot
            rt.SpawnZombieAtForTest("Z_04", 520f, 4);
            var flagZ = ActorList(bridge).OfType<ZombieActor>()
                .Where(x => x.State.IsZombie && x.State.Row == 4 && x.State.IsAlive).OrderByDescending(x => x.State.Handle).FirstOrDefault();
            rt.Step();
            flagZ?.SyncVisualFrame();
            await Frames(2);
            var companion = flagZ?.Sprite?.Companion;
            var flagBody = flagZ?.Sprite?.Body;
            Check("Flag zombie companion attachment stays relative ZIndex 0 in the zombie's slot (old -1 fell to the plant layer) and draws behind Body",
                flagZ != null && companion != null && flagBody != null && companion.ZIndex == 0 && companion.ZAsRelative &&
                EffectiveZ(companion) == EffectiveZ(flagZ.Sprite!) && EffectiveZ(flagZ.Sprite!) == EffectiveZ(flagZ) && companion.GetIndex() < flagBody.GetIndex(),
                $"flagRoot={flagZ?.ZIndex} flagEff={(flagZ != null ? EffectiveZ(flagZ) : -999)} companionZ={companion?.ZIndex} companionEff={(companion != null ? EffectiveZ(companion) : -999)} companionIdx={companion?.GetIndex()} bodyIdx={flagBody?.GetIndex()}");
        }
        finally
        {
            lv.QueueFree();
            await Frames(3);
        }
    }

    // ---------------------------------------------------------------------------------------
    // Real daytime LevelRuntime: Puff-shroom asleep + Zzz overlay vs same-row zombie
    // ---------------------------------------------------------------------------------------
    private async Task RunDaySleep()
    {
        var bg = new ColorRect
        {
            Name = "ProbeBackdrop",
            Color = new Color(0.16f, 0.22f, 0.12f, 1f),
            Position = Vector2.Zero,
            Size = new Vector2(800, 600),
            ZIndex = -100,
        };
        AddChild(bg);
        var definition = new LevelDefinition
        {
            SchemaVersion = LevelDefinition.CurrentSchemaVersion, Index = 1, Id = "r60-layers-sleep", Area = 1, Sub = 1, Type = "adventure",
            Terrain = new LevelTerrainDefinition { Kind = "day", Rows = 1, PlayableRows = new List<int> { 0 } },
            StartingSun = 5000,
            SeedBank = new LevelSeedBankDefinition { Mode = "locked", Capacity = 1, Seeds = new List<string> { "PUFF_SHROOM" } },
            AllowedZombies = new List<string> { "ZOMBIE" },
            Waves = new LevelWavesDefinition
            {
                Mode = "script", Count = 1, FirstCountdown = 50000,
                Script = new List<LevelScriptWaveDefinition>
                {
                    new() { Countdown = 50000, Flag = false, HugeWave = false, Zombies = new List<string> { "ZOMBIE" } },
                },
            },
            Presentation = new LevelPresentationDefinition { ShowShovel = true, ShovelAccess = "always" },
        };
        var plan = LevelInterpreter.Interpret(definition, _data);
        var layer = new Node2D { Name = "R60LayersDayLayer" };
        AddChild(layer);
        var bridge = new ActorSceneBridge(_assets);
        var runtime = new LevelRuntime(_data, definition, plan, _assets, new LevelAudioBridge(this), bridge, layer,
            seed: 0x60A1u, playerName: "R60LayersProbe", deferStartupAudio: true,
            chooserProfile: new SeedChooserProfile { Level = 8, Unlocks = new[] { "PUFF_SHROOM" } },
            chooserPolicy: SeedChooserPolicyKind.UnlockCount);
        try
        {
            var confirmed = false;
            var guard = 0;
            while (runtime.Phase != LevelPhase.Battle && guard++ < 20000)
            {
                if (runtime.Phase == LevelPhase.Chooser && !confirmed)
                {
                    runtime.ConfirmChooser(new[] { "PUFF_SHROOM" });
                    confirmed = true;
                }
                runtime.Step();
            }
            Check("day rig: reached Battle", runtime.Phase == LevelPhase.Battle, $"phase={runtime.Phase} steps={guard}");
            if (runtime.Phase != LevelPhase.Battle) return;
            var planted = runtime.TryPlant(Slot(runtime, "PUFF_SHROOM"), 1, 0);
            for (var i = 0; i < 2; i++) runtime.Step();
            await Frames(2);
            var plant = layer.GetChildren().OfType<PlantActor>().FirstOrDefault(a => a.State.IsPlant && a.State.IsAlive && a.State.ActorId.Value == "P_09");
            Check("day rig: real TryPlant binds sleeping Puff-shroom", planted && plant != null && plant.State.Sleeping,
                $"planted={planted} plant={plant?.State.ActorId.Value} sleeping={plant?.State.Sleeping}");
            if (plant == null) return;
            plant.SyncVisualFrame();
            var zzz = plant.SleepReanimation;
            Check("day Puff-shroom has the REANIM_SLEEPING Zzz player (real ReanimPlayer)", zzz != null);
            if (zzz == null) return;
            Log($"Z ZZZ puffRoot={plant.ZIndex} puffEff={EffectiveZ(plant.Sprite!)} zzzZ={zzz.ZIndex} zzzZAsRel={zzz.ZAsRelative} zzzEff={EffectiveZ(zzz)} zzzVis={zzz.Visible}");
            Check("Zzz relative ZIndex is 0 (not data reanimZOffset=2); effective Z equals the plant layer",
                zzz.ZIndex == 0 && zzz.ZAsRelative && EffectiveZ(zzz) == EffectiveZ(plant.Sprite!),
                $"zzzZ={zzz.ZIndex} zzzEff={EffectiveZ(zzz)} plantEff={EffectiveZ(plant.Sprite!)} plantRoot={plant.ZIndex}");
            // Same-row zombie over the Zzz region.
            var spawned = runtime.SpawnZombieAtForTest("Z_01", plant.State.X + 12f, 0);
            runtime.Step();
            plant.SyncVisualFrame();
            await Frames(2);
            var z = layer.GetChildren().OfType<ZombieActor>().FirstOrDefault(a => a.State.IsZombie && a.State.IsAlive);
            Check("day rig: same-row Z_01 spawned over the Zzz region", spawned && z != null,
                $"spawned={spawned} zombie={z?.State.X.ToString("0.##")},{z?.State.Row}");
            if (z == null) return;
            for (var i = 0; i < 12 && (!zzz.Visible || zzz.GetVisibleTrackNames().Count == 0); i++)
            {
                runtime.Step();
                plant.SyncVisualFrame();
            }
            Check("Zzz shows at capture time; its effective Z is strictly below the same-row zombie",
                zzz.GetVisibleTrackNames().Count > 0 && EffectiveZ(zzz) < EffectiveZ(z),
                $"zzzVisibleTracks={zzz.GetVisibleTrackNames().Count} zzzEff={EffectiveZ(zzz)} zombieEff={EffectiveZ(z)} zombieZ={z.ZIndex}");
            zzz.Visible = false; z.Visible = false; await Frames(2);
            var none = await ShotBytes("02_sleep_zzz_none.png");
            zzz.Visible = true; await Frames(2);
            var lowerOnly = await ShotBytes("02_sleep_zzz_only.png");
            zzz.Visible = false; z.Visible = true; await Frames(2);
            var upperOnly = await ShotBytes("02_sleep_zombie_only.png");
            zzz.Visible = true; await Frames(2);
            var both = await ShotBytes("02_sleep_zzz_and_zombie.png");
            var stats = CompareLayers(none, lowerOnly, upperOnly, both);
            Check("PIXEL ORACLE: same-row zombie paints over the sleeping plant's Zzz overlay",
                stats.LowerPixels > 10 && stats.OpaqueOverlap > 20 && stats.OpaqueUpperWins,
                $"zzzPixels={stats.LowerPixels} zombiePixels={stats.UpperPixels} overlap={stats.Overlap} opaqueOverlap={stats.OpaqueOverlap} closerUpper={stats.CloserToUpper} followsUpper={stats.FollowsUpper} violations={stats.Violations}");
            zzz.Visible = true; z.Visible = true;
        }
        finally
        {
            layer.QueueFree();
            bg.QueueFree();
            await Frames(2);
        }
    }
}
