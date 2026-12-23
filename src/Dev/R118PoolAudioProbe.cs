using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Threading.Tasks;
using Godot;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.Level;
using PVZGodotZP.UI.Audio;

namespace PVZGodotZP.Dev;

/// <summary>
/// r118 pool audio probe (real window, non-headless). Drives the real 3-1 LevelScene through
/// chooser -> LawnLay -> Ready -> Battle, then checks:
///   * preview chooseyourseeds fade is held until READY and uses 150 ticks = 1.50 s;
///   * battle music is waterygraves_pool (Watery Graves, scheme 1) with 4 synced 101.355102 s
///     streams from startup_slice/sounds/bgm_layers_pool (drums 25-28, hihats 29, shared 18-24);
///   * the three layer streams are really Playing; the burst state drives hihats/shared
///     (max(drums,hihats)) and drums gains on the real AudioDirector;
///   * pool planting (LilyPad + a top plant) requests FOLEY_PLANT_WATER, land keeps FOLEY_PLANT;
///   * a real row-2 PoolCleaner trigger requests pool_cleaner, shoop, foley_zombiesplash and
///     plant_water; a land mower still requests mower;
///   * real Foley plan observations (file/pitch/volume).
/// </summary>
public partial class R118PoolAudioProbe : Node2D
{
    private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;
    private string _outDir = "work/r118-audio-probe";
    private string _tag = "r118";
    private int _passed, _failed;
    private static string F(double v) => v.ToString("0.######", CultureInfo.InvariantCulture);
    private static string F(float v) => v.ToString("0.######", CultureInfo.InvariantCulture);

    private void Check(string name, bool ok, string detail = "")
    {
        if (ok) _passed++; else _failed++;
        GD.Print((ok ? "R118 AUDIO PASS " : "R118 AUDIO FAIL ") + name + (detail.Length > 0 ? " detail=" + detail : ""));
    }

    private async Task Frames(int n)
    {
        for (var i = 0; i < n; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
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
        Check("capture " + name, err == Error.Ok && File.Exists(path), $"path={path} size={image.GetWidth()}x{image.GetHeight()}");
    }

    private static T Fld<T>(object o, string name) => (T)o.GetType().GetField(name, Flags)!.GetValue(o)!;
    private static void SetFld(object o, string name, object value) => o.GetType().GetField(name, Flags)!.SetValue(o, value);
    private static LevelRuntime Runtime(LevelScene s) => Fld<LevelRuntime>(s, "_runtime");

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

    private string _profilePath = string.Empty;
    private string WriteProfile(string name)
    {
        var data = GameDataLoader.LoadEmbedded();
        var unlocks = data.GetLevel(21).Definition.SeedBank.Chooser!.Pool.ToList();
        unlocks.Add("SHOVEL");
        var payload = new Dictionary<string, object?>
        {
            ["Name"] = name, ["Language"] = "zh-Hans", ["Level"] = 21, ["Unlocks"] = unlocks,
            // r141: 3-1 now has the first-adventure Dave variant first-501 (CutScene starts Dave 501).
            // AdventureFinished=false selects it, and the resulting Dave message freezes the Intro
            // cutscene until a click (the probe's bare rt.Step() loop never clicked, stuck tick 2750;
            // that is real Dave flow, not a level bug). Use the replay/post-adventure profile here so
            // 3-1 goes chooseyourseeds -> chooser -> pool battle; first-time Dave is covered by R67Dave.
            ["AdventureFinished"] = true, ["Purchases"] = 0,
            // r118: water rows only get a PoolCleaner after STORE_ITEM_POOL_CLEANER is owned
            // (LevelScene 1174-1177 reads StorePurchases["POOL_CLEANER"]); without it row 2 is
            // an ordinary land mower that splashes and dies. This probe checks the PoolCleaner
            // audio path, so its profile needs the purchased flag.
            ["StorePurchases"] = new Dictionary<string, int> { ["POOL_CLEANER"] = 1 },
        };
        var dir = Path.Combine(_outDir, "profiles");
        Directory.CreateDirectory(dir);
        _profilePath = Path.Combine(dir, name + ".json");
        File.WriteAllText(_profilePath, JsonSerializer.Serialize(payload));
        return _profilePath;
    }

    public override void _Ready()
    {
        foreach (var arg in OS.GetCmdlineUserArgs())
        {
            if (arg.StartsWith("--out=", StringComparison.Ordinal)) _outDir = arg[6..];
            else if (arg.StartsWith("--tag=", StringComparison.Ordinal)) _tag = arg[6..];
        }
        _outDir = Path.GetFullPath(_outDir);
        _ = RunAsync();
    }

    // r141: scheme1 layer volume is the channel gain relative to the song volume
    // (Music::SetupVolumeForTune channel volume x global music volume), exactly like scheme2.
    // Normalise the player's absolute dB by the current song volume before comparing gains.
    private static float LayerLinear(AudioDirector director, string layer)
    {
        var db = director.MusicLayerVolumeDb(layer);
        if (db <= -79f) return 0f;
        var baseDb = director.CurrentMusic?.VolumeDb ?? -6f;
        return Mathf.DbToLinear(db) / Mathf.DbToLinear(baseDb);
    }

    private async Task RunAsync()
    {
        LevelScene? scene = null;
        try
        {
            Directory.CreateDirectory(_outDir);
            Engine.TimeScale = 0.0;
            GetTree().Paused = false;
            var picks = new[] { "PEASHOOTER", "SUNFLOWER", "CHERRY_BOMB", "WALL_NUT", "POTATO_MINE", "LILY_PAD" };
            OS.SetEnvironment("PVZ_PROFILE_PATH", WriteProfile("r118_audio_" + _tag));
            var packed = GD.Load<PackedScene>("res://src/Scenes/LevelScene.tscn") ?? throw new Exception("LevelScene missing");
            scene = packed.Instantiate<LevelScene>();
            typeof(LevelScene).GetField("_levelId", Flags)!.SetValue(scene, "3-1");
            AddChild(scene);
            await Frames(3);
            var rt = Runtime(scene);
            var director = AudioDirector.Instance ?? throw new Exception("AudioDirector missing");
            Check("real window, AudioDirector autoload present", DisplayServer.GetName() != "headless" && director.GetType().Name == "AudioDirector",
                $"display={DisplayServer.GetName()} viewport={GetViewport().GetVisibleRect().Size} audioDriver={AudioServer.GetDriverName()}");

            var guard = 0;
            while (rt.Phase != LevelPhase.Chooser && guard++ < 100000) rt.Step();
            Check("3-1 reaches chooser", rt.Phase == LevelPhase.Chooser, $"phase={rt.Phase}");
            Check("preview chooseyourseeds loop=3.598844 from start", rt.Audio.LastMusicTrack == "chooseyourseeds" && Math.Abs(rt.Audio.LastMusicStartAt) < 1e-9 && Math.Abs(rt.Audio.LastMusicLoopOffset - 3.598844) < 1e-5,
                $"track={rt.Audio.LastMusicTrack} start={rt.Audio.LastMusicStartAt} loop={rt.Audio.LastMusicLoopOffset}");
            typeof(LevelScene).GetMethod("SettleChooserForTest", Flags)?.Invoke(scene, null);
            await Frames(4);
            ConfirmThroughScene(scene, picks);
            guard = 0;
            while (rt.Phase != LevelPhase.Battle && guard++ < 100000) rt.Step();
            Check("reaches Battle via real ReadySetPlant sequence", rt.Phase == LevelPhase.Battle, $"phase={rt.Phase} timeline={rt.TimelineTick}");
            var previewFade = Fld<float>(rt.Audio, "_previewStopFade");
            Check("chooseyourseeds StopAllMusic fade is original 150 ticks = 1.50 s", Math.Abs(previewFade - 1.50f) < 1e-5f,
                $"fade={F(previewFade)}s stopCount={rt.Audio.StopMusicCount}");

            var state = director.CurrentMusic;
            Check("battle LastMusicTrack=waterygraves_pool loopOffset=0 (not mainmusic land BGM)",
                rt.Audio.LastMusicTrack == "waterygraves_pool" && Math.Abs(rt.Audio.LastMusicLoopOffset) < 1e-9 &&
                state != null && state.Track == "waterygraves_pool_layers" && director.ActiveMusicScheme == 1,
                $"last={rt.Audio.LastMusicTrack} loop={rt.Audio.LastMusicLoopOffset} state={(state?.Track ?? "null")} scheme={director.ActiveMusicScheme}");
            Check("pool battle has melody + 3 layered stems (drums,hihats,shared)",
                state != null && state.Stream != null && Math.Abs(state.Stream.GetLength() - 101.355102d) < 0.01 &&
                state.LoopOffsetSeconds == 0d && state.Layers.Count == 3 &&
                state.Layers.Select(l => l.Track).SequenceEqual(new[] { "drums", "hihats", "shared" }),
                state == null ? "state=null" : $"len={state.Stream?.GetLength():F6} layers=[{string.Join(",", state.Layers.Select(l => l.Track))}]");
            var allPoolFiles = state != null && state.Layers.Count == 3 && state.Layers.All(l =>
                l.Path != null && File.Exists(l.Path) && l.Path.Contains("bgm_layers_pool", StringComparison.OrdinalIgnoreCase) &&
                Math.Abs(l.LoopOffsetSeconds) < 1e-9 && Math.Abs(l.VolumeDb + 80f) < 0.01);
            Check("all stem paths are startup_slice/sounds/bgm_layers_pool with loopOffset 0", allPoolFiles,
                state == null ? "state=null" : string.Join(" ; ", state.Layers.Select(l => l.Path)));
            var layers = Fld<Dictionary<string, AudioStreamPlayer>>(director, "_layers");
            var mainPlayer = Fld<AudioStreamPlayer>(director, "_music");
            var lenOk = layers.Count == 3 && layers.Values.All(p => p.Stream != null && Math.Abs(p.Stream.GetLength() - 101.355102d) < 0.01 && Math.Abs(p.Stream is AudioStreamOggVorbis ogg ? ogg.LoopOffset : -1f) < 0.001f);
            Check("all four streams loaded at 101.355102 s, Loop=true, LoopOffset=0",
                lenOk && mainPlayer.Stream != null && Math.Abs(mainPlayer.Stream.GetLength() - 101.355102d) < 0.01 &&
                director.IsMusicPlaying && layers.Values.All(p => p.Playing) && layers.Values.All(p => p.Stream is AudioStreamOggVorbis o && o.Loop),
                $"mainPlaying={director.IsMusicPlaying} layerCount={layers.Count} playing=[{string.Join(",", layers.Select(kv => kv.Key + ":" + kv.Value.Playing))}]");
            var p0 = director.MusicPositionSeconds;
            var d0 = director.MusicLayerPositionSeconds("drums");
            await Frames(24);
            var p1 = director.MusicPositionSeconds;
            var d1 = director.MusicLayerPositionSeconds("drums");
            Check("real music streams advance in sync while window renders", p1 > p0 + 0.02 && d1 > d0 + 0.02 && Math.Abs((p1 - p0) - (d1 - d0)) < 0.08,
                $"main {F(p0)}->{F(p1)} drums {F(d0)}->{F(d1)} s");
            Check("layered music starts melody-only (drums/hihats/shared silent at -80 dB)",
                Math.Abs(director.MusicLayerVolumeDb("drums") + 80f) < 0.01 && Math.Abs(director.MusicLayerVolumeDb("hihats") + 80f) < 0.01 && Math.Abs(director.MusicLayerVolumeDb("shared") + 80f) < 0.01,
                $"drums={F(director.MusicLayerVolumeDb("drums"))} hihats={F(director.MusicLayerVolumeDb("hihats"))} shared={F(director.MusicLayerVolumeDb("shared"))}");
            await Shot("battle_music_start");

            // ---------------- pool planting sounds (terrain/data generic) ----------------
            SetFld(rt, "_battleSun", 5000);
            var lily = Slot(rt, "LILY_PAD"); var pea = Slot(rt, "PEASHOOTER"); var mine = Slot(rt, "POTATO_MINE");
            rt.Audio.CueLog.Clear();
            var lilyOk = rt.TryPlant(lily, 2, 2);
            Check("LilyPad on pool plays plant_water (FOLEY_PLANT_WATER 52), not plant_placed",
                lilyOk && rt.Audio.CueLog.SequenceEqual(new[] { "plant_water" }) && director.LastFoleyCue == "plant_water" &&
                director.LastFoleyFile == "plant_water.ogg" && director.LastFoleyStarted && director.LastFoleyVolumeDb == 0f,
                $"ok={lilyOk} cues=[{string.Join(",", rt.Audio.CueLog)}] last={director.LastFoleyCue}/{director.LastFoleyFile}/{F(director.LastFoleyVolumeDb)}dB");
            var topOk = rt.TryPlant(pea, 2, 2);
            Check("top plant on a pool-row LilyPad also plays plant_water",
                topOk && rt.Audio.CueLog.Count(c => c == "plant_water") == 2 && !rt.Audio.CueLog.Contains("plant_placed") && director.LastFoleyCue == "plant_water",
                $"ok={topOk} cues=[{string.Join(",", rt.Audio.CueLog)}]");
            var landOk = rt.TryPlant(mine, 0, 0);
            Check("land planting still plays plant_placed (FOLEY_PLANT 7)",
                landOk && rt.Audio.CueLog.Last() == "plant_placed" && director.LastFoleyCue == "plant_placed" && (director.LastFoleyFile == "plant.ogg" || director.LastFoleyFile == "plant2.ogg"),
                $"ok={landOk} cues=[{string.Join(",", rt.Audio.CueLog)}] last={director.LastFoleyCue}/{director.LastFoleyFile}");

            // ---------------- real row-2 PoolCleaner trigger ----------------
            guard = 0; while (rt.MowerPhaseFor(2) != MowerPhase.Idle && guard++ < 3000) rt.Step();
            rt.Audio.CueLog.Clear();
            var mowerX = rt.MowerX(2);
            var spawned = rt.SpawnZombieAtForTest("Z_01", mowerX - 10f, 2);
            guard = 0; while (rt.MowerPhaseFor(2) != MowerPhase.Running && guard++ < 200) rt.Step();
            var startCues = rt.Audio.CueLog.ToList();
            Check("row-2 PoolCleaner StartMower plays pool_cleaner then shoop (not mower)",
                spawned && rt.MowerPhaseFor(2) == MowerPhase.Running && startCues.Contains("pool_cleaner") && startCues.Contains("shoop") &&
                !startCues.Contains("mower") && startCues.IndexOf("pool_cleaner") < startCues.IndexOf("shoop") &&
                director.LastFoleyCue == "shoop" && director.LastFoleyFile == "shoop.ogg" && director.LastFoleyStarted &&
                director.LastFoleyVolumeDb == 0f && director.LastFoleyPitchDrawn && director.LastFoleyPitchSemitones <= 0f && director.LastFoleyPitchSemitones >= -5f,
                $"spawned={spawned} cues=[{string.Join(",", startCues)}] last={director.LastFoleyCue}/{director.LastFoleyFile} pitch={F(director.LastFoleyPitchSemitones)}");
            guard = 0; while (rt.MowerPoolHeight(2) != PoolMowerHeight.InPool && guard++ < 600) rt.Step();
            Check("PoolCleaner entering water plays foley_zombiesplash (FOLEY_ZOMBIESPLASH 19, 2 candidates, pitch 0..10)",
                rt.Audio.CueLog.Count(c => c == "foley_zombiesplash") == 1 && director.LastFoleyCue == "foley_zombiesplash" &&
                (director.LastFoleyFile == "plant_water.ogg" || director.LastFoleyFile == "zombie_entering_water.ogg") &&
                director.LastFoleyStarted && director.LastFoleyPitchDrawn && director.LastFoleyPitchSemitones >= 0f && director.LastFoleyPitchSemitones <= 10f,
                $"cues=[{string.Join(",", rt.Audio.CueLog)}] last={director.LastFoleyCue}/{director.LastFoleyFile} pitch={F(director.LastFoleyPitchSemitones)}");
            guard = 0; while (rt.MowerPhaseFor(2) != MowerPhase.Finished && guard++ < 2400) rt.Step();
            Check("PoolCleaner exiting the pool plays plant_water and finishes",
                rt.MowerPhaseFor(2) == MowerPhase.Finished && rt.Audio.CueLog.Contains("plant_water") && director.LastFoleyCue == "plant_water" && director.LastFoleyFile == "plant_water.ogg",
                $"phase={rt.MowerPhaseFor(2)} cues=[{string.Join(",", rt.Audio.CueLog)}] last={director.LastFoleyCue}/{director.LastFoleyFile}");

            guard = 0; while (rt.MowerPhaseFor(0) != MowerPhase.Idle && guard++ < 3000) rt.Step();
            rt.Audio.CueLog.Clear();
            var landMowerX = rt.MowerX(0);
            rt.SpawnZombieAtForTest("Z_01", landMowerX - 10f, 0);
            guard = 0; while (rt.MowerPhaseFor(0) != MowerPhase.Running && guard++ < 200) rt.Step();
            // r141: replay profiles also allow the killed zombie's coin/sun drop cues to arrive
            // after mower/mower_splat inside the same 200-step window, so LastFoleyFile is no
            // longer necessarily the splat. Assert the land cues are present (and pool cues are
            // absent) instead of demanding that no reward cue followed.
            Check("land-row mower still plays mower + mower_splat (not pool_cleaner/shoop)",
                rt.MowerPhaseFor(0) == MowerPhase.Running && rt.Audio.CueLog.Contains("mower") && rt.Audio.CueLog.Contains("mower_splat") &&
                !rt.Audio.CueLog.Contains("pool_cleaner") && !rt.Audio.CueLog.Contains("shoop"),
                $"cues=[{string.Join(",", rt.Audio.CueLog)}] last={director.LastFoleyCue}/{director.LastFoleyFile}");

            // ---------------- shared stem: max(drums,hihats) over the real scheme1 burst ----------------
            rt.Audio.CueLog.Clear();
            director.TickMusicBurst(0, 1, false, true);
            for (var i = 0; i < 50; i++) director.TickMusicBurst(0, 1, false, false);
            Check("burst STARTING +50t: hihats/shared 50/400=0.125, drums silent",
                director.ActiveMusicScheme == 1 && director.BurstStateCode == 1 && director.BurstCounter == 50 &&
                Math.Abs(LayerLinear(director, "hihats") - 0.125f) < 0.001f && Math.Abs(LayerLinear(director, "shared") - 0.125f) < 0.001f &&
                LayerLinear(director, "drums") < 0.0002f && LayerLinear(director, "shared") > LayerLinear(director, "drums") + 0.1f,
                $"state={director.BurstStateCode} counter={director.BurstCounter} drums={F(LayerLinear(director, "drums"))} hihats={F(LayerLinear(director, "hihats"))} shared={F(LayerLinear(director, "shared"))}");
            for (var i = 0; i < 350; i++) director.TickMusicBurst(0, 1, false, false);
            var baseDb = director.CurrentMusic?.VolumeDb ?? -6f;
            Check("burst ON at counter 0: drums=hihats=shared=1 relative channel gain at the song volume, melody unchanged",
                director.BurstStateCode == 2 && director.BurstCounter == 0 && Math.Abs(LayerLinear(director, "drums") - 1f) < 0.0001f &&
                Math.Abs(LayerLinear(director, "hihats") - 1f) < 0.0001f && Math.Abs(LayerLinear(director, "shared") - 1f) < 0.0001f &&
                Math.Abs(director.MusicLayerVolumeDb("drums") - baseDb) < 0.03f && Math.Abs(director.MusicLayerVolumeDb("hihats") - baseDb) < 0.03f,
                // Melody's player VolumeDb can still be mid startup fade here (synchronous Tick
                // loop: no _Process frames), so only the two burst layers' absolute dB is compared.
                $"state={director.BurstStateCode} counter={director.BurstCounter} drums={F(LayerLinear(director, "drums"))} hihats={F(LayerLinear(director, "hihats"))} shared={F(LayerLinear(director, "shared"))} drumsDb={F(director.MusicLayerVolumeDb("drums"))} hiDb={F(director.MusicLayerVolumeDb("hihats"))} mainDb={F(director.MusicPlayerVolumeDb)} baseDb={F(baseDb)}");
            for (var i = 0; i < 800; i++) director.TickMusicBurst(0, 1, false, false);
            Check("burst FINISHING starts", director.BurstStateCode == 3 && director.BurstCounter == 0,
                $"state={director.BurstStateCode} counter={director.BurstCounter}");
            for (var i = 0; i < 100; i++) director.TickMusicBurst(0, 1, false, false);
            Check("burst FINISHING +100t: hihats=0.875, drums stays 1, shared=max=1 (not double-mixed .875)",
                Math.Abs(LayerLinear(director, "hihats") - 0.875f) < 0.001f && Math.Abs(LayerLinear(director, "drums") - 1f) < 0.0001f &&
                Math.Abs(LayerLinear(director, "shared") - 1f) < 0.0001f,
                $"hihats={F(LayerLinear(director, "hihats"))} drums={F(LayerLinear(director, "drums"))} shared={F(LayerLinear(director, "shared"))}");
            for (var i = 0; i < 700; i++) director.TickMusicBurst(0, 1, false, false);
            for (var i = 0; i < 55; i++) director.TickMusicBurst(0, 1, false, false);
            Check("burst returns OFF: drums/hihats/shared all silent again",
                director.BurstStateCode == 0 && LayerLinear(director, "drums") < 0.0002f && LayerLinear(director, "hihats") < 0.0002f && LayerLinear(director, "shared") < 0.0002f,
                $"state={director.BurstStateCode} drums={F(LayerLinear(director, "drums"))} hihats={F(LayerLinear(director, "hihats"))} shared={F(LayerLinear(director, "shared"))}");
        }
        catch (Exception ex)
        {
            _failed++;
            GD.PrintErr("R118 AUDIO EXCEPTION " + ex);
        }
        GD.Print($"R118 AUDIO SUMMARY tag={_tag} pass={_passed} fail={_failed}");
        await Frames(2);
        GetTree().Quit(_failed == 0 && _passed > 0 ? 0 : 1);
    }
}
