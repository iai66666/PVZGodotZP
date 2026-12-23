using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using System.Threading.Tasks;
using Godot;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.Level;
using PVZGodotZP.UI.Audio;

namespace PVZGodotZP.Dev;

/// <summary>
/// r141 W4 audio probe (headless OK). Drives the real AudioDirector autoload:
///  * Fog Rigor Mormist: routed by the catalog to bgm_layers_fog (scheme 1, 3 streams),
///    real Ogg lengths/loop offsets, initial drums/hihats silent, streams advancing in sync;
///  * real scheme1 burst: trigger at 10 zombies, hihat 400-tick linear fade-in, drums hard on
///    at the next 32-row mark (2.184126984 s), ON 800 ticks, FINISHING 800 ticks, drums 50-tick
///    fade after the next mark, then OFF (all measured with the real AudioDirector tick);
///  * BurstMarkIndex boundary/fold values for the 52-entry fog mark table;
///  * Cerebrawl single-stream full mix: 98.355374 s loop at offset 0, no burst scheme;
///  * Stormy Night RAIN/THUNDER through the production LevelAudioBridge (shared board RNG,
///    CueLog, LastFoley* diagnostics), plus real Godot Ogg loop wrap at high PitchScale.
/// </summary>
public partial class R141AudioProbe : Node
{
    private const BindingFlags F = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    private int _checks;
    private int _fails;
    private readonly List<string> _lines = new();
    private string _out = "work/w4-research/audio-r141/probe";

    private void Log(string s) { _lines.Add(s); GD.Print("R141AUDIO " + s); }

    private void Check(string name, bool ok, string detail = "")
    {
        _checks++;
        if (!ok) _fails++;
        Log((ok ? "PASS " : "FAIL ") + name + (detail.Length > 0 ? " | " + detail : ""));
    }

    private static long NowUsec => (long)Time.GetTicksUsec();
    private static long NowMsec => (long)Time.GetTicksMsec();

    private async Task NextFrames(int n = 1)
    {
        for (var i = 0; i < n; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    private async Task WaitMs(long ms)
    {
        var until = NowMsec + ms;
        while (NowMsec < until) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    private static string S(double v) => v.ToString("0.######", Inv);
    private static string S(float v) => v.ToString("0.######", Inv);

    private static T? Priv<T>(object target, string name) where T : class =>
        target.GetType().GetField(name, F)?.GetValue(target) as T;

    private static string Sha256(string path) =>
        Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path)));

    private static float ExpectedDb(double linear) =>
        linear <= 0.0001d ? -80f : (float)(-6d + 20d * Math.Log10(linear));

    public override void _Ready()
    {
        foreach (var raw in OS.GetCmdlineUserArgs())
            if (raw.StartsWith("--out=", StringComparison.Ordinal)) _out = raw["--out=".Length..];
        if (!Path.IsPathRooted(_out)) _out = Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), _out));
        Directory.CreateDirectory(_out);
        Log($"PROBE start display={DisplayServer.GetName()} driver={AudioServer.GetDriverName()} out={_out}");
        _ = RunAsync();
    }

    private async Task RunAsync()
    {
        try
        {
            await RunCoreAsync();
            Log($"DONE checks={_checks} fails={_fails}");
            File.WriteAllLines(Path.Combine(_out, "probe.log"), _lines);
            File.WriteAllText(Path.Combine(_out, "probe-result.json"),
                "{\n  \"checks\": " + _checks + ",\n  \"fails\": " + _fails + ",\n  \"driver\": \"" + AudioServer.GetDriverName() + "\"\n}\n");
            GetTree().Quit(_fails == 0 ? 0 : 1);
        }
        catch (Exception ex)
        {
            _fails++;
            Log("EXCEPTION " + ex);
            try { File.WriteAllLines(Path.Combine(_out, "probe.log"), _lines); } catch { }
            GetTree().Quit(2);
        }
    }

    private async Task RunCoreAsync()
    {
        var aud = AudioDirector.Instance ?? throw new InvalidOperationException("AudioDirector autoload missing");
        var root = ProjectSettings.GlobalizePath("res://");
        var sounds = Path.Combine(root, "assets_local", "generated", "startup_slice", "sounds");
        foreach (var rel in new[] { "bgm_layers_fog/melody.ogg", "bgm_layers_fog/drums.ogg", "bgm_layers_fog/hihats.ogg", "bgm/cerebrawl.ogg", "rain.ogg", "thunder.ogg" })
        {
            var full = Path.Combine(sounds, rel.Replace('/', Path.DirectorySeparatorChar));
            Check("asset exists " + rel, File.Exists(full), File.Exists(full) ? "bytes=" + new FileInfo(full).Length + " sha256=" + Sha256(full) : full);
        }

        // ---------------------------------------------------------- Fog Rigor Mormist load
        aud.StopMusic(0f);
        await NextFrames(2);
        aud.PlayMusic("fog_rigormormist", 2.184127d, -6f, 0f, 0.0d);
        await NextFrames(2);
        Check("FOG catalog route: layered track + scheme 1",
            aud.CurrentMusic?.Track == "fog_rigormormist_layers" && aud.ActiveMusicScheme == 1,
            $"track={aud.CurrentMusic?.Track} scheme={aud.ActiveMusicScheme}");
        var layers = Priv<Dictionary<string, AudioStreamPlayer>>(aud, "_layers");
        Check("FOG layers are exactly drums + hihats",
            layers != null && layers.Count == 2 && layers.ContainsKey("drums") && layers.ContainsKey("hihats"),
            layers == null ? "null" : string.Join(",", layers.Keys));
        var mainPlayer = Priv<AudioStreamPlayer>(aud, "_music") ?? throw new InvalidOperationException("_music missing");
        var mainOgg = mainPlayer.Stream as AudioStreamOggVorbis;
        var drumsPlayer = layers?["drums"];
        var hihatsPlayer = layers?["hihats"];
        var drumsOgg = drumsPlayer?.Stream as AudioStreamOggVorbis;
        var hihatsOgg = hihatsPlayer?.Stream as AudioStreamOggVorbis;
        Log($"FOG main len={mainOgg?.GetLength():F6} loop={mainOgg?.Loop} loopOffset={mainOgg?.LoopOffset:F6} " +
            $"drums len={drumsOgg?.GetLength():F6} loop={drumsOgg?.Loop} off={drumsOgg?.LoopOffset:F6} " +
            $"hihats len={hihatsOgg?.GetLength():F6} loop={hihatsOgg?.Loop} off={hihatsOgg?.LoopOffset:F6}");
        Check("FOG main OGG: 111.390476 s, loop, 2.184127 s loop offset",
            mainOgg != null && mainOgg.Loop && Math.Abs(mainOgg.GetLength() - 111.390476d) < 0.003d && Math.Abs(mainOgg.LoopOffset - 2.184127d) < 0.00001d,
            $"len={mainOgg?.GetLength():F6} loop={mainOgg?.Loop} off={mainOgg?.LoopOffset:F6}");
        Check("FOG drums OGG: same length/loop offset",
            drumsOgg != null && drumsOgg.Loop && Math.Abs(drumsOgg.GetLength() - 111.390476d) < 0.003d && Math.Abs(drumsOgg.LoopOffset - 2.184127d) < 0.00001d);
        Check("FOG hihats OGG: same length/loop offset",
            hihatsOgg != null && hihatsOgg.Loop && Math.Abs(hihatsOgg.GetLength() - 111.390476d) < 0.003d && Math.Abs(hihatsOgg.LoopOffset - 2.184127d) < 0.00001d);
        Check("FOG starts melody only: drums/hihats silent, melody at -6 dB",
            Math.Abs(aud.MusicLayerVolumeDb("drums") + 80f) < 0.01f && Math.Abs(aud.MusicLayerVolumeDb("hihats") + 80f) < 0.01f && Math.Abs(aud.MusicPlayerVolumeDb + 6f) < 0.01f,
            $"main={aud.MusicPlayerVolumeDb:F2} drums={aud.MusicLayerVolumeDb("drums"):F2} hihats={aud.MusicLayerVolumeDb("hihats"):F2}");
        Check("FOG streams are Playing", mainPlayer.Playing && (drumsPlayer?.Playing ?? false) && (hihatsPlayer?.Playing ?? false),
            $"main={mainPlayer.Playing} drums={drumsPlayer?.Playing} hihats={hihatsPlayer?.Playing}");

        await WaitMs(700);
        var fm = aud.MusicPositionSeconds; var fd = aud.MusicLayerPositionSeconds("drums"); var fh = aud.MusicLayerPositionSeconds("hihats");
        Check("FOG playback clock advances in headless", fm > 0.3d && fd > 0.3d && fh > 0.3d, $"main={fm:F3} drums={fd:F3} hihats={fh:F3}");
        // AudioServer mixes on its own thread in 4096-frame blocks (4096/44100 = 92.9 ms).
        // Three sequential GetPlaybackPosition calls can straddle a block boundary: main/drums
        // have the new block, the next player still the old one. That is a probe race, not an
        // audible 93 ms offset; poll briefly for one same-block snapshot (a persistent desync
        // still fails after 500 ms). Observed both main-only and hihats-last variants.
        var syncTries = 1;
        while (syncTries < 100 && (Math.Abs(fm - fd) >= 0.05d || Math.Abs(fm - fh) >= 0.05d))
        {
            await WaitMs(5);
            fm = aud.MusicPositionSeconds; fd = aud.MusicLayerPositionSeconds("drums"); fh = aud.MusicLayerPositionSeconds("hihats");
            syncTries++;
        }
        Check("FOG layers stay in sync (<50 ms; one AudioServer-block snapshot after bounded poll)", Math.Abs(fm - fd) < 0.05d && Math.Abs(fm - fh) < 0.05d, $"main={fm:F3} drums={fd:F3} hihats={fh:F3} syncTries={syncTries}");

        // BurstMarkIndex: 52 marks x 2.184126984 s starting at file 0.
        var bmi = typeof(AudioDirector).GetMethod("BurstMarkIndex", F) ?? throw new InvalidOperationException("BurstMarkIndex missing");
        int MarkAt(double seconds) => (int)bmi.Invoke(null, new object?[] { "fog_rigormormist_layers", seconds })!;
        Check("BurstMarkIndex: 0 -> mark 0", MarkAt(0d) == 0, "idx=" + MarkAt(0d));
        Check("BurstMarkIndex: 2.1839 -> mark 0; 2.18413 -> mark 1", MarkAt(2.1839d) == 0 && MarkAt(2.18413d) == 1,
            $"before={MarkAt(2.1839d)} at={MarkAt(2.18413d)}");
        Check("BurstMarkIndex: 4.3683 -> mark 2; 109.2064 -> mark 50", MarkAt(4.3683d) == 2 && MarkAt(109.2064d) == 50,
            $"a={MarkAt(4.3683d)} b={MarkAt(109.2064d)}");
        Check("BurstMarkIndex: folds position past file end by total loop length (changes at same boundary)",
            MarkAt(111.390476d + 2.18413d) == 1 && MarkAt(111.390476d + 2.1839d) == 0,
            $"afterEndAtBoundary={MarkAt(111.390476d + 2.18413d)} before={MarkAt(111.390476d + 2.1839d)}");

        // ---------------------------------------------------------- real scheme1 burst sequence
        int zombies = 10;
        var nextTick = NowUsec;
        var tick = 0;
        var prevState = 0;
        var prevDrumsOn = false;
        var triggerTick = -1; var joinTick = -1; var onTick = -1; var finishTick = -1; var offTick = -1;
        var fadeStartTick = -1; var fadeEndTick = -1;
        double joinPos = -1d, fadeStartPos = -1d, onPos = -1d, finishPos = -1d;
        var finishMark = -1;
        const double MarkSeconds = 96320d / 44100d;
        var checked50 = false; var checked200 = false; var checkedFin100 = false; var checkedFin400 = false;
        var startMs = NowMsec;
        var maxLoopMs = 45000L;
        while (offTick < 0 && NowMsec - startMs < maxLoopMs && tick < 5200)
        {
            var now = NowUsec;
            if (now < nextTick) { await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); continue; }
            if (now - nextTick > 250000) nextTick = now;
            aud.TickMusicBurst(zombies, 1, false, false);
            nextTick += 10000;
            tick++;
            var st = aud.BurstStateCode; var ctr = aud.BurstCounter;
            var drumsDb = aud.MusicLayerVolumeDb("drums"); var hiDb = aud.MusicLayerVolumeDb("hihats"); var mainDb = aud.MusicPlayerVolumeDb;
            var drumsOn = drumsDb > -70f;
            var pos = aud.MusicPositionSeconds;
            if (prevState == 0 && st == 1) { triggerTick = tick; Check("burst trigger at 10 zombies (state OFF->STARTING), counter 0", ctr == 0 && Math.Abs(mainDb + 6f) < 0.01f, $"tick={tick} ctr={ctr} pos={pos:F3}"); }
            if (st == 1 && !checked50 && ctr >= 50) { checked50 = true; Check("STARTING hihats linear fade ~50/400", Math.Abs(hiDb - ExpectedDb(ctr / 400d)) < 0.15f && drumsDb <= -79f, $"ctr={ctr} hiDb={hiDb:F2} exp={ExpectedDb(ctr / 400d):F2} drumsDb={drumsDb:F2}"); }
            if (st == 1 && !checked200 && ctr >= 200) { checked200 = true; Check("STARTING hihats linear fade ~200/400", Math.Abs(hiDb - ExpectedDb(ctr / 400d)) < 0.15f, $"ctr={ctr} hiDb={hiDb:F2} exp={ExpectedDb(ctr / 400d):F2}"); }
            if (!prevDrumsOn && drumsOn)
            {
                joinTick = tick; joinPos = pos;
                Check("drums join at first 32-row mark after queue: position ~2.184127 s",
                    pos >= 2.16d && pos <= 2.30d, $"tick={tick} pos={pos:F6} drumsDb={drumsDb:F2} state={st} ctr={ctr}");
                Check("drums join hard at gain 1 (-6 dB) while hihats still fading", Math.Abs(drumsDb + 6f) < 0.01f && st == 1, $"drumsDb={drumsDb:F2} hiDb={hiDb:F2} st={st}");
            }
            if (prevState == 1 && st == 2) { onTick = tick; onPos = pos; zombies = 0; Check("ON starts at counter 0: hihats 1, drums 1, melody 1", Math.Abs(hiDb + 6f) < 0.01f && Math.Abs(drumsDb + 6f) < 0.01f && Math.Abs(mainDb + 6f) < 0.01f, $"hiDb={hiDb:F2} drumsDb={drumsDb:F2} mainDb={mainDb:F2} pos={pos:F3}"); }
            if (prevState == 2 && st == 3) { finishTick = tick; finishPos = pos; finishMark = (int)Math.Floor(pos / MarkSeconds); Check("FINISH begins exactly 800 ticks after ON (counter reset to 0; original sets counter=800 then decrements)", tick - onTick == 800 && ctr == 0, $"dt={tick - onTick} ctr={ctr} pos={pos:F3}"); }
            if (st == 3)
            {
                if (!checkedFin100 && ctr >= 100) { checkedFin100 = true; Check("FINISH hihats linear fade at ~100/800", Math.Abs(hiDb - ExpectedDb(1d - ctr / 800d)) < 0.15f, $"ctr={ctr} hiDb={hiDb:F2} exp={ExpectedDb(1d - ctr / 800d):F2}"); }
                if (!checkedFin400 && ctr >= 400) { checkedFin400 = true; Check("FINISH hihats linear fade at ~400/800", Math.Abs(hiDb - ExpectedDb(1d - ctr / 800d)) < 0.15f, $"ctr={ctr} hiDb={hiDb:F2} exp={ExpectedDb(1d - ctr / 800d):F2}"); }
                var curMark = (int)Math.Floor(pos / MarkSeconds);
                if (fadeStartTick < 0 && finishMark >= 0 && curMark != finishMark)
                {
                    fadeStartTick = tick; fadeStartPos = pos;
                    Check("drums fade queued until first 32-row mark after FINISH begins", pos >= finishPos + 0.01d, $"pos={pos:F3} finishPos={finishPos:F3} mark={curMark} finishMark={finishMark}");
                    Check("order-change tick keeps drums gain 1.0 (-6 dB) like original OFF_QUEUED tick", Math.Abs(drumsDb + 6f) < 0.01f, $"drumsDb={drumsDb:F2}");
                }
                if (fadeStartTick >= 0 && fadeEndTick < 0 && tick == fadeStartTick + 1)
                    Check("drums fade first step: 49/50 (-6 dB + 20log10(0.98))", Math.Abs(drumsDb - ExpectedDb(49d / 50d)) < 0.05f, $"drumsDb={drumsDb:F2} exp={ExpectedDb(49d / 50d):F2}");
                if (fadeStartTick >= 0 && fadeEndTick < 0 && drumsDb <= -79f) { fadeEndTick = tick; Check("drums fade reaches zero 50 ticks after the order-change tick", tick - fadeStartTick == 50, $"dt={tick - fadeStartTick}"); }
            }
            if (prevState == 3 && st == 0)
            {
                offTick = tick;
                Check("OFF at FINISH + 800 ticks; melody 1, drums 0, hihats 0", tick - finishTick == 800 && Math.Abs(mainDb + 6f) < 0.01f && drumsDb <= -79f && hiDb <= -79f, $"dt={tick - finishTick} mainDb={mainDb:F2} drumsDb={drumsDb:F2} hiDb={hiDb:F2}");
            }
            prevState = st; prevDrumsOn = drumsOn;
        }
        Log($"BURST triggerTick={triggerTick} joinTick={joinTick} joinPos={S(joinPos)} onTick={onTick} onPos={S(onPos)} finishTick={finishTick} finishPos={S(finishPos)} fadeStart={fadeStartTick}/{S(fadeStartPos)} fadeEnd={fadeEndTick} offTick={offTick} ticks={tick}");
        Check("scheme1 full burst completed in real AudioDirector time", offTick > 0 && joinTick > 0 && onTick > 0 && finishTick > 0 && fadeStartTick > 0 && fadeEndTick > 0,
            $"offTick={offTick} elapsedMs={NowMsec - startMs}");
        Check("join waits for the first mark boundary (not at queue <100 ticks)", joinTick > 0 && triggerTick >= 0 && joinTick >= 100 && joinPos >= 2.16d, $"joinTick={joinTick} pos={S(joinPos)}");

        aud.StopMusic(0f);
        await NextFrames(2);

        // ---------------------------------------------------------- Cerebrawl single-stream
        aud.PlayMusic("cerebrawl", 0.0d, -6f, 0f, 0.0d);
        await NextFrames(2);
        Check("CEREBRAWL is single-stream (no scheme, no layers)", aud.CurrentMusic?.Track == "cerebrawl" && aud.ActiveMusicScheme == 0 && (Priv<Dictionary<string, AudioStreamPlayer>>(aud, "_layers")?.Count ?? -1) == 0,
            $"track={aud.CurrentMusic?.Track} scheme={aud.ActiveMusicScheme}");
        var cmain = Priv<AudioStreamPlayer>(aud, "_music")?.Stream as AudioStreamOggVorbis;
        Log($"CEREBRAWL len={cmain?.GetLength():F6} loop={cmain?.Loop} off={cmain?.LoopOffset:F6}");
        Check("CEREBRAWL OGG: 98.355374 s, loop at 0", cmain != null && cmain.Loop && Math.Abs(cmain.GetLength() - 98.355374d) < 0.003d && Math.Abs(cmain.LoopOffset) < 0.00001d,
            $"len={cmain?.GetLength():F6} loop={cmain?.Loop} off={cmain?.LoopOffset:F6}");
        aud.TickMusicBurst(10, 10, false, false);
        Check("CEREBRAWL ignores TickMusicBurst (no scheme1 burst)", aud.BurstStateCode == 0 && Math.Abs(aud.MusicPlayerVolumeDb + 6f) < 0.01f, $"state={aud.BurstStateCode} db={aud.MusicPlayerVolumeDb:F2}");
        await WaitMs(500);
        Check("CEREBRAWL playback clock advances", aud.MusicPositionSeconds > 0.2d, $"pos={aud.MusicPositionSeconds:F3}");
        aud.StopMusic(0f);
        await NextFrames(2);

        // ---------------------------------------------------------- Stormy Night Foley via production bridge
        var owner = new Node { Name = "R141AudioProbeBridgeOwner" };
        AddChild(owner);
        var bridge = new LevelAudioBridge(owner);
        var rng = new Mt19937(0x141A0D10u);
        var update = 1000;
        bridge.BindBoardRandom(rng, () => update);
        var h0 = rng.StateHash();
        bridge.PlayCue("rain");
        Check("bridge.CueLog records rain", bridge.CueLog.Count == 1 && bridge.CueLog[0] == "rain", string.Join(",", bridge.CueLog));
        Check("rain: original Foley type 49, rain.ogg, looping, no pitch draw, started",
            aud.LastFoleyCue == "rain" && aud.LastFoleyFile == "rain.ogg" && aud.LastFoleyLoop && !aud.LastFoleyPitchDrawn && Math.Abs(aud.LastFoleyPitchSemitones) < 0.00001f && aud.LastFoleyStarted && aud.LastFoleyAudible && aud.LastFoleyVariant == 0,
            $"cue={aud.LastFoleyCue} file={aud.LastFoleyFile} loop={aud.LastFoleyLoop} pitchDrawn={aud.LastFoleyPitchDrawn} pitch={aud.LastFoleyPitchSemitones} started={aud.LastFoleyStarted} audible={aud.LastFoleyAudible}");
        Check("rain consumes shared board RNG", rng.StateHash() != h0, $"hash {h0:X} -> {rng.StateHash():X}");
        var h1 = rng.StateHash();
        update = 1001;
        bridge.PlayCue("thunder");
        Check("bridge.CueLog records thunder", bridge.CueLog.Count == 2 && bridge.CueLog[1] == "thunder", string.Join(",", bridge.CueLog));
        Check("thunder: original Foley type 17, thunder.ogg, non-loop, pitch 0..10 drawn, started",
            aud.LastFoleyCue == "thunder" && aud.LastFoleyFile == "thunder.ogg" && !aud.LastFoleyLoop && aud.LastFoleyPitchDrawn && aud.LastFoleyPitchSemitones >= 0f && aud.LastFoleyPitchSemitones <= 10f && aud.LastFoleyStarted && aud.LastFoleyAudible,
            $"cue={aud.LastFoleyCue} file={aud.LastFoleyFile} loop={aud.LastFoleyLoop} pitchDrawn={aud.LastFoleyPitchDrawn} pitch={aud.LastFoleyPitchSemitones:F4} started={aud.LastFoleyStarted}");
        Check("thunder consumes shared board RNG (pitch + variant)", rng.StateHash() != h1, $"hash {h1:X} -> {rng.StateHash():X}");
        Check("rain/thunder cue paths resolve from startup_slice", aud.ResolveSfxPath("rain")?.EndsWith("rain.ogg") == true && aud.ResolveSfxPath("thunder")?.EndsWith("thunder.ogg") == true);
        bridge.ReleaseFoleyBank();
        owner.QueueFree();
        await NextFrames(2);

        // ---------------------------------------------------------- real Godot Ogg loop wrap (20x speed)
        var melodyPath = Path.Combine(sounds, "bgm_layers_fog", "melody.ogg");
        var loopStream = AudioStreamOggVorbis.LoadFromFile(melodyPath) ?? throw new InvalidOperationException("fog melody load failed");
        loopStream.Loop = true;
        loopStream.LoopOffset = 2.184127f;
        var lp = new AudioStreamPlayer { Name = "R141LoopProbe", Stream = loopStream, PitchScale = 20f, VolumeDb = -20f };
        AddChild(lp);
        lp.Play();
        var prevPos = lp.GetPlaybackPosition();
        var wrapBefore = -1d; var wrapAfter = -1d;
        var lstart = NowMsec;
        while (NowMsec - lstart < 14000 && wrapAfter < 0)
        {
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            var p = lp.GetPlaybackPosition();
            if (prevPos > 80d && p < prevPos - 10d && p < 15d) { wrapBefore = prevPos; wrapAfter = p; break; }
            prevPos = p;
        }
        var elapsed = (NowMsec - lstart) / 1000d;
        var afterWrap = lp.GetPlaybackPosition();
        Log($"LOOPWRAP elapsed={elapsed:F2}s pitchScale=20 before={wrapBefore:F3} after={wrapAfter:F3} now={afterWrap:F3} length={loopStream.GetLength():F3} loopOffset={loopStream.LoopOffset:F3}");
        Check("Godot Ogg loop wraps in real audio server (playback clock jumps backwards after >1 pass at 20x)",
            wrapAfter >= 0d, $"before={wrapBefore:F3} after={wrapAfter:F3} elapsed={elapsed:F2}s");
        Check("wrapped playback resumes at LoopOffset (2.184127 s), not file start",
            wrapAfter >= loopStream.LoopOffset - 0.02d && wrapAfter < loopStream.LoopOffset + 2.5d,
            $"after={wrapAfter:F3} loopOffset={loopStream.LoopOffset:F3}");
        Check("after wrap the position remains inside the file loop range",
            lp.Playing && afterWrap >= loopStream.LoopOffset - 0.02d && afterWrap < loopStream.GetLength(), $"now={afterWrap:F3}");
        lp.Stop();
        loopStream.Loop = false;
        await NextFrames(2);

        await RunScheme1RegressionAsync();
        await RunLevel41IntroMusicProbeAsync();
    }

    /// <summary>r141: scheme1 channel gains are relative to state.VolumeDb (song volume); check the
    /// other two scheme1 tunes directly after the shared fix without depending on 3-1 LevelScene flow.</summary>
    private async Task RunScheme1RegressionAsync()
    {
        var aud = AudioDirector.Instance ?? throw new InvalidOperationException("AudioDirector missing");
        aud.StopMusic(0f);
        await NextFrames(2);

        // ---- pool Watery Graves (4 stems: drums + hihats + shared(overlap) + melody) ----
        aud.PlayMusic("waterygraves_pool", 0.0d, -6f, 0f, 0.0d);
        await NextFrames(2);
        var pl = Priv<Dictionary<string, AudioStreamPlayer>>(aud, "_layers");
        Check("POOL direct: scheme1 + melody/drums/hihats/shared",
            aud.ActiveMusicScheme == 1 && aud.CurrentMusic?.Track == "waterygraves_pool_layers" && pl != null && pl.Count == 3 &&
            pl.ContainsKey("drums") && pl.ContainsKey("hihats") && pl.ContainsKey("shared"),
            pl == null ? "null" : string.Join(",", pl.Keys));
        var poolMain = Priv<AudioStreamPlayer>(aud, "_music")?.Stream as AudioStreamOggVorbis;
        Check("POOL direct: 101.355102 s streams, Loop=true, offset 0",
            poolMain != null && poolMain.Loop && Math.Abs(poolMain.GetLength() - 101.355102d) < 0.01d && Math.Abs(poolMain.LoopOffset) < 0.001d,
            $"len={poolMain?.GetLength():F6} off={poolMain?.LoopOffset:F6}");
        Check("POOL direct: starts melody only at -6 dB",
            Math.Abs(aud.MusicPlayerVolumeDb + 6f) < 0.01f && aud.MusicLayerVolumeDb("drums") <= -79f && aud.MusicLayerVolumeDb("hihats") <= -79f && aud.MusicLayerVolumeDb("shared") <= -79f,
            $"main={aud.MusicPlayerVolumeDb:F2} drums={aud.MusicLayerVolumeDb("drums"):F2} hihats={aud.MusicLayerVolumeDb("hihats"):F2} shared={aud.MusicLayerVolumeDb("shared"):F2}");

        var nextTick = NowUsec;
        var tick = 0;
        var checked50 = false; var joined = false; var onTick = -1;
        var startMs = NowMsec;
        while (onTick < 0 && NowMsec - startMs < 10000 && tick < 1200)
        {
            var now = NowUsec;
            if (now < nextTick) { await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); continue; }
            if (now - nextTick > 250000) nextTick = now;
            aud.TickMusicBurst(10, 1, false, false);
            nextTick += 10000;
            tick++;
            var st = aud.BurstStateCode; var ctr = aud.BurstCounter;
            var hdb = aud.MusicLayerVolumeDb("hihats"); var ddb = aud.MusicLayerVolumeDb("drums"); var sdb = aud.MusicLayerVolumeDb("shared");
            if (!checked50 && st == 1 && ctr >= 50)
            {
                checked50 = true;
                Check("POOL scheme1 +50t: hihats/shared relative gain 50/400 at base -6 dB, drums silent",
                    Math.Abs(hdb - ExpectedDb(0.125d)) < 0.15f && Math.Abs(sdb - ExpectedDb(0.125d)) < 0.15f && ddb <= -79f,
                    $"ctr={ctr} hiDb={hdb:F2} sharedDb={sdb:F2} drumsDb={ddb:F2}");
            }
            if (!joined && ddb > -70f)
            {
                joined = true;
                Check("POOL drums join at mark boundary: relative gain 1 at base -6 dB", Math.Abs(ddb + 6f) < 0.01f, $"drumsDb={ddb:F2} pos={aud.MusicPositionSeconds:F3} st={st}");
            }
            if (st == 2)
            {
                onTick = tick;
                Check("POOL scheme1 ON: hihats/drums/shared all -6 dB (base x gain1), melody -6",
                    Math.Abs(hdb + 6f) < 0.01f && Math.Abs(ddb + 6f) < 0.01f && Math.Abs(sdb + 6f) < 0.01f && Math.Abs(aud.MusicPlayerVolumeDb + 6f) < 0.01f,
                    $"hiDb={hdb:F2} drumsDb={ddb:F2} sharedDb={sdb:F2} mainDb={aud.MusicPlayerVolumeDb:F2} tick={tick}");
            }
        }
        Check("POOL direct scheme1 reaches ON in real time", onTick > 0, $"onTick={onTick} elapsedMs={NowMsec - startMs}");
        if (onTick > 0)
        {
            aud.TickMusicBurst(0, 800, false, false);
            Check("POOL FINISH begins after the 800-tick ON minimum (counter reset to 0)", aud.BurstStateCode == 3 && aud.BurstCounter == 0, $"state={aud.BurstStateCode} ctr={aud.BurstCounter}");
            for (var i = 0; i < 100; i++) aud.TickMusicBurst(0, 1, false, false);
            var hdb = aud.MusicLayerVolumeDb("hihats"); var ddb = aud.MusicLayerVolumeDb("drums"); var sdb = aud.MusicLayerVolumeDb("shared");
            Check("POOL FINISH +100: hihats .875 at base -6 dB; drums 1; shared=max=1 (not .875)",
                Math.Abs(hdb - ExpectedDb(0.875d)) < 0.15f && Math.Abs(ddb + 6f) < 0.01f && Math.Abs(sdb + 6f) < 0.01f && aud.BurstStateCode == 3,
                $"hiDb={hdb:F2} drumsDb={ddb:F2} sharedDb={sdb:F2} st={aud.BurstStateCode} ctr={aud.BurstCounter}");
        }
        aud.StopMusic(0f);
        await NextFrames(2);

        // ---- day Grasswalk (2 stems: drums + hihats) ----
        aud.PlayMusic("mainmusic", 50.050635d, -6f, 0f, 0.0d);
        await NextFrames(2);
        var dl = Priv<Dictionary<string, AudioStreamPlayer>>(aud, "_layers") ?? new Dictionary<string, AudioStreamPlayer>();
        Check("DAY direct: still scheme1 melody/drums/hihats, starts silent stems at -6 dB melody",
            aud.ActiveMusicScheme == 1 && aud.CurrentMusic?.Track == "mainmusic_layers" && dl.Count == 2 && dl.ContainsKey("drums") && dl.ContainsKey("hihats") &&
            Math.Abs(aud.MusicPlayerVolumeDb + 6f) < 0.01f && aud.MusicLayerVolumeDb("drums") <= -79f && aud.MusicLayerVolumeDb("hihats") <= -79f,
            $"track={aud.CurrentMusic?.Track} layers={dl.Count} main={aud.MusicPlayerVolumeDb:F2} drums={aud.MusicLayerVolumeDb("drums"):F2} hihats={aud.MusicLayerVolumeDb("hihats"):F2}");
        var dayMain = Priv<AudioStreamPlayer>(aud, "_music")?.Stream as AudioStreamOggVorbis;
        Check("DAY direct: 189.775 loop, LoopOffset 50.050635", dayMain != null && dayMain.Loop && Math.Abs(dayMain.GetLength() - 189.775261d) < 0.01d && Math.Abs(dayMain.LoopOffset - 50.050635d) < 0.001d,
            $"len={dayMain?.GetLength():F3} off={dayMain?.LoopOffset:F6}");
        aud.TickMusicBurst(10, 1, false, false);
        Check("DAY direct: 10 zombies -> scheme1 STARTING", aud.BurstStateCode == 1 && aud.ActiveMusicScheme == 1);
        aud.TickMusicBurst(10, 400, false, false);
        Check("DAY direct: scheme1 ON volumes at song base -6 dB (both layer gains 1)",
            aud.BurstStateCode == 2 && aud.BurstCounter == 0 && Math.Abs(aud.MusicLayerVolumeDb("drums") + 6f) < 0.01f &&
            Math.Abs(aud.MusicLayerVolumeDb("hihats") + 6f) < 0.01f && Math.Abs(aud.MusicPlayerVolumeDb + 6f) < 0.01f,
            $"state={aud.BurstStateCode} drumsDb={aud.MusicLayerVolumeDb("drums"):F2} hiDb={aud.MusicLayerVolumeDb("hihats"):F2} mainDb={aud.MusicPlayerVolumeDb:F2}");
        aud.StopMusic(0f);
        await NextFrames(2);
    }

    /// <summary>4-1 intro: CutScene.cpp:921-931 picks MUSIC_TUNE_TITLE_CRAZY_DAVE_MAIN_THEME while
    /// mCrazyDaveTime > 0 (the first-adventure Dave 801 variant), else CHOOSE_YOUR_SEEDS.
    /// The existing generic Dave override in LevelRuntime.StartPreviewMusic is checked with the real
    /// LevelRuntime built from the shipped 4-1 JSON for both a first-adventure and a replay profile.</summary>
    private async Task RunLevel41IntroMusicProbeAsync()
    {
        var data = GameDataLoader.LoadEmbedded();
        var unlocks = data.Plants.Select(p => p.Id).Distinct().ToList();
        unlocks.Add("SHOVEL");
        Directory.CreateDirectory(Path.Combine(_out, "profiles"));

        async Task<(bool ok, bool active, string track, string audioTrack, double loop, double start, string variant, string phase)> BootCase(string name, bool finished)
        {
            var payload = new Dictionary<string, object?>
            {
                ["Name"] = "R141AudioProbe", ["Language"] = "en", ["Level"] = 31, ["Unlocks"] = unlocks,
                ["AdventureFinished"] = finished, ["Purchases"] = 0, ["Coins"] = 0, ["UseSeq"] = 1,
            };
            var path = Path.Combine(_out, "profiles", name + ".json");
            File.WriteAllText(path, JsonSerializer.Serialize(payload));
            OS.SetEnvironment("PVZ_PROFILE_PATH", path);
            Engine.TimeScale = 0;
            GetTree().Paused = false;
            var packed = GD.Load<PackedScene>("res://src/Scenes/LevelScene.tscn") ?? throw new InvalidOperationException("LevelScene.tscn missing");
            var scene = packed.Instantiate<LevelScene>();
            typeof(LevelScene).GetField("_levelId", F)!.SetValue(scene, "4-1");
            AddChild(scene);
            await NextFrames(4);
            var rt = typeof(LevelScene).GetField("_runtime", F)?.GetValue(scene) as LevelRuntime;
            var ok = rt != null;
            var active = rt?.DaveMusicOverrideActive ?? false;
            var track = rt?.DaveMusicTrack ?? "";
            var audioTrack = rt?.Audio.LastMusicTrack ?? "";
            var loop = rt?.Audio.LastMusicLoopOffset ?? -1d;
            var start = rt?.Audio.LastMusicStartAt ?? -1d;
            var daveKey = rt?.DaveVariantId ?? "";
            var phase = rt?.Phase.ToString() ?? "null";
            Log($"L41INTRO {name}: phase={phase} daveActive={active} daveTrack={track} audioTrack={audioTrack} loop={loop:F6} start={start:F6} variant={daveKey}");
            scene.QueueFree();
            await NextFrames(3);
            return (ok, active, track, audioTrack, loop, start, daveKey, phase);
        }

        try
        {
            var first = await BootCase("l41-first", false);
            Check("4-1 first-adventure: real LevelRuntime boots", first.ok, $"phase={first.phase}");
            Check("4-1 first-adventure: Dave 801 variant selects mCrazyDaveTime>0 music override", first.active && first.variant == "first-801", $"active={first.active} variant={first.variant}");
            Check("4-1 first-adventure: intro requests crazy_dave loop 0 from start (TITLE_CRAZY_DAVE_MAIN_THEME)", first.audioTrack == "crazy_dave" && Math.Abs(first.loop) < 1e-9 && Math.Abs(first.start) < 1e-9, $"track={first.audioTrack} loop={first.loop:F6} start={first.start:F6}");
            var replay = await BootCase("l41-replay", true);
            Check("4-1 replay: no first-adventure Dave variant -> no music override", replay.ok && !replay.active, $"active={replay.active} variant={replay.variant}");
            Check("4-1 replay: intro requests JSON chooseyourseeds 3.598844 from its loop start", replay.audioTrack == "chooseyourseeds" && Math.Abs(replay.loop - 3.598844) < 1e-5, $"track={replay.audioTrack} loop={replay.loop:F6} start={replay.start:F6}");
        }
        finally
        {
            Engine.TimeScale = 1;
            GetTree().Paused = false;
            OS.SetEnvironment("PVZ_PROFILE_PATH", "");
        }
    }
}
