using System;
using System.Collections.Generic;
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
/// r60 night music acceptance probe (real AudioDirector + real Ogg streams + real LevelRuntime).
/// Phase D1: plays the shipped nightmusic layered tune in real time, drives the actual 100 Hz
/// TickMusicBurst entry once per 10 ms and compares every tick against an INDEPENDENT oracle
/// transcribed from GOTY Music::UpdateMusicBurst scheme2 (not from MusicBurstScheme2):
///   join -> JumpToOrder 76/77 on first main order change; melody 1 -> 0 over 400 ticks;
///   ON melody 0 / drums 1 >= 800 ticks; FINISHING 1100 ticks with drums 1 -> 0 in 800 ticks
///   and melody 0 -> 1 during the last 400 ticks. Checks both real player VolumeDb values.
///   Also proves the drum stream pulls LoopOffset=8.000s from the 64s order76..91 stem,
///   wraps there, and re-triggers with the even-parity JumpToOrder 76 case.
/// Phase R1: boots the shipped LevelScene 2-7, lets its real _Process -> LevelRuntime.Advance ->
///   Step -> Audio.TickMusicBurst path run in wall time with 10 spawned zombies, and checks
///   that the runtime reaches scheme2 ON with melody -6 dB -> 0 and drums 0 -> -6 dB.
/// Run (windowed, so the real Godot audio server advances): 
///   Godot_v4.8-stable_mono_win64.exe --path . --scene=res://src/Dev/NightMusicR60Probe.tscn --out=work/r60-nightmusic/probe
/// </summary>
public partial class NightMusicR60Probe : Node
{
    private const BindingFlags F = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static;
    private string _out = "work/r60-nightmusic/probe";
    private int _checks;
    private int _failures;

    private static T? Private<T>(object target, string name) where T : class =>
        target.GetType().GetField(name, F)?.GetValue(target) as T;

    private static void SetPrivate(object target, string name, object? value)
    {
        var field = target.GetType().GetField(name, F) ?? throw new InvalidOperationException("missing field " + name);
        field.SetValue(target, value);
    }

    private void Log(string message) => GD.Print("R60NIGHT " + message);

    private void Check(string message, bool condition, string detail = "")
    {
        _checks++;
        if (condition) Log("CHECK ok " + message + (detail.Length > 0 ? " | " + detail : ""));
        else
        {
            _failures++;
            var line = "CHECK FAIL " + message + (detail.Length > 0 ? " | " + detail : "");
            GD.PrintErr("R60NIGHT " + line);
            Log(line);
        }
    }

    private static long NowUsec => (long)Time.GetTicksUsec();
    private static long NowMsec => (long)Time.GetTicksMsec();

    private async Task NextFrames(int count = 1)
    {
        for (var i = 0; i < count; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    private async Task WaitMsAsync(long milliseconds)
    {
        var end = NowMsec + milliseconds;
        while (NowMsec < end) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    public override void _Ready()
    {
        foreach (var raw in OS.GetCmdlineUserArgs())
            if (raw.StartsWith("--out=", StringComparison.Ordinal)) _out = raw["--out=".Length..];
        var root = Path.IsPathRooted(_out) ? _out : Path.Combine(ProjectSettings.GlobalizePath("res://"), _out);
        _out = Path.GetFullPath(root);
        Directory.CreateDirectory(_out);
        Log($"PROBE start out={_out} display={DisplayServer.GetName()}");
        _ = RunAsync();
    }

    private sealed class Snap
    {
        public int Scheme, State, Counter, DrumsState, DrumsCounter, JumpOrder, MainOrder, Queued, Huge;
        public float MainGain, DrumsGain, MainDb, DrumsDb;
        public double MainPos, DrumsPos;
        public override string ToString() =>
            $"scheme={Scheme} state={State} counter={Counter} drumsState={DrumsState} drumsCounter={DrumsCounter} " +
            $"jump={JumpOrder} mainOrder={MainOrder} queued={Queued} huge={Huge} " +
            $"mainGain={MainGain:F5} drumsGain={DrumsGain:F5} mainDb={MainDb:F2} drumsDb={DrumsDb:F2} " +
            $"mainPos={MainPos:F3} drumsPos={DrumsPos:F3}";
    }

    private static Snap Capture(AudioDirector a) => new()
    {
        Scheme = a.ActiveMusicScheme, State = a.BurstStateCode, Counter = a.BurstCounter,
        DrumsState = a.DrumsStateCode, DrumsCounter = a.DrumsCounter, JumpOrder = a.DrumsJumpOrder,
        MainOrder = a.BurstMainOrder, Queued = a.BurstQueuedOrder, Huge = a.BurstHugeTicks,
        MainGain = a.BurstMainGain, DrumsGain = a.BurstDrumsGain,
        MainDb = a.MusicPlayerVolumeDb, DrumsDb = a.MusicLayerVolumeDb("drums"),
        MainPos = a.MusicPositionSeconds, DrumsPos = a.MusicLayerPositionSeconds("drums"),
    };

    private static AudioStreamPlayer? LayerPlayer(AudioDirector a, string name)
    {
        var layers = Private<Dictionary<string, AudioStreamPlayer>>(a, "_layers");
        return layers != null && layers.TryGetValue(name, out var player) ? player : null;
    }

    // Independent GOTY scheme2 envelope, parameterised only by the externally observed
    // trigger/join/finish tick indices. It deliberately does NOT call MusicBurstScheme2.
    private static void Scheme2Oracle(int tick, int joinTick, int finishTick, out float main, out float drums)
    {
        main = 1f; drums = 0f;
        if (joinTick < 0 || tick < joinTick) return;
        if (finishTick < 0 || tick < finishTick)
        {
            var sinceJoin = tick - joinTick;
            drums = 1f;
            main = (float)Math.Clamp(1d - sinceJoin / 400d, 0d, 1d);
        }
        else
        {
            var intoFinish = tick - finishTick; // 0 at the FINISHING transition tick
            main = (float)Math.Clamp((intoFinish - 700d) / 400d, 0d, 1d);
            drums = (float)Math.Clamp(1d - intoFinish / 800d, 0d, 1d);
        }
    }

    private static double ToDb(double linear) => linear <= 0.0001d ? -80d : 20d * Math.Log10(linear);

    private async Task RunAsync()
    {
        try
        {
            await RunDirectAsync();
            await RunDayAndSingleRegressionAsync();
            await RunRuntimeAsync();
            Log($"DONE checks={_checks} failures={_failures}");
            GetTree().Quit(_failures == 0 ? 0 : 1);
        }
        catch (Exception ex)
        {
            _failures++;
            GD.PrintErr("R60NIGHT EXCEPTION " + ex);
            Log("EXCEPTION " + ex);
            GetTree().Quit(2);
        }
    }

    private async Task RunDirectAsync()
    {
        var aud = AudioDirector.Instance ?? throw new InvalidOperationException("AudioDirector autoload missing");
        aud.StopMusic(0f);
        await NextFrames(2);
        aud.PlayLevelMusicTrack("nightmusic", 0.0, -6.0f, 0.0f);
        await NextFrames(2);
        var initial = Capture(aud);
        Log("D1 START " + initial);
        Check("D1 catalog selected night scheme2", aud.ActiveMusicScheme == 2 && aud.CurrentMusic?.Track == "nightmusic_layers",
            $"scheme={aud.ActiveMusicScheme} track={aud.CurrentMusic?.Track}");

        var layers = Private<Dictionary<string, AudioStreamPlayer>>(aud, "_layers");
        Check("D1 night has exactly melody + drums (no hihats layer)",
            layers != null && layers.Count == 1 && layers.ContainsKey("drums"),
            layers == null ? "layers null" : string.Join(",", layers.Keys));
        var mainPlayer = Private<AudioStreamPlayer>(aud, "_music") ?? throw new InvalidOperationException("_music missing");
        var drumPlayer = LayerPlayer(aud, "drums") ?? throw new InvalidOperationException("drums layer missing");
        var mainStream = mainPlayer.Stream as AudioStreamOggVorbis;
        var drumStream = drumPlayer.Stream as AudioStreamOggVorbis;
        Log($"D1 STREAMS mainLen={mainStream?.GetLength():F3} mainLoop={mainStream?.Loop} mainLoopOffset={mainStream?.LoopOffset:F3} " +
            $"drumLen={drumStream?.GetLength():F3} drumLoop={drumStream?.Loop} drumLoopOffset={drumStream?.LoopOffset:F3}");
        Check("D1 main stream is the 112s order48..75 loop at offset 0",
            mainStream != null && mainStream.Loop && Math.Abs(mainStream.GetLength() - 112d) < 0.05 && Math.Abs(mainStream.LoopOffset) < 0.01);
        Check("D1 drums stream is the 64s order76..91 stem looping at offset 8s (order78)",
            drumStream != null && drumStream.Loop && Math.Abs(drumStream.GetLength() - 64d) < 0.05 && Math.Abs(drumStream.LoopOffset - 8d) < 0.01);

        const float baseDb = -6f;
        var baseLinear = Math.Pow(10d, baseDb / 20d);
        var zombies = 10;
        var nextTick = NowUsec;
        var tick = 0;
        var prevState = 0;
        var prevDrums = 0;
        var triggerTick = -1;
        var queueTick = -1;
        var joinTick = -1;
        var onTick = -1;
        var finishTick = -1;
        var offTick = -1;
        var jumpOrder = -1;
        var joinMainOrder = -1;
        var queuedOrder = -1;
        var oracleChecks = 0;
        var oracleFailures = 0;
        var sawSteadyOnMain0Drums1 = false;
        var maxGainError = 0d;
        var maxDbError = 0d;
        double joinMainPos = 0d, joinDrumsPos = 0d;
        var stopAt = NowMsec + 50000;
        while (offTick < 0 && NowMsec < stopAt && tick < 5200)
        {
            var now = NowUsec;
            if (now < nextTick)
            {
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                continue;
            }
            if (now - nextTick > 250000) nextTick = now;
            aud.TickMusicBurst(zombies, 1, false, false);
            nextTick += 10000;
            var s = Capture(aud);

            if (prevState == 0 && s.State == 1)
            {
                triggerTick = tick;
                Log($"D1 TRIGGER tick={tick} zombies={zombies} pos={s.MainPos:F3} order={s.MainOrder} {s}");
            }
            if (prevDrums == 0 && s.DrumsState == 1)
            {
                queueTick = tick;
                queuedOrder = s.Queued;
                Log($"D1 QUEUE tick={tick} queuedOrder={queuedOrder} pos={s.MainPos:F3} {s}");
            }
            if (prevDrums == 1 && s.DrumsState == 2)
            {
                joinTick = tick;
                jumpOrder = s.JumpOrder;
                joinMainOrder = s.MainOrder;
                joinMainPos = s.MainPos;
                joinDrumsPos = s.DrumsPos;
                var expectedJump = joinMainOrder % 2 == 0 ? 76 : 77;
                Log($"D1 JUMP tick={tick} mainOrder={joinMainOrder} expectedJump={expectedJump} actualJump={jumpOrder} " +
                    $"mainPos={s.MainPos:F3} drumsPosAfterSeek={s.DrumsPos:F3} {s}");
                Check("D1 drums join on the first main order change after queue",
                    queueTick >= 0 && joinTick > queueTick && joinMainOrder != queuedOrder,
                    $"queueTick={queueTick} joinTick={joinTick} queued={queuedOrder} joinMainOrder={joinMainOrder}");
                Check("D1 JumpToOrder parity (join order odd -> 77)", jumpOrder == expectedJump, $"order={joinMainOrder} jump={jumpOrder}");
                var seekOffset = jumpOrder == 76 ? 0d : 4d;
                Check("D1 drums player really seeks to the jumped order region",
                    Math.Abs(s.DrumsPos - seekOffset) < 0.35d,
                    $"jump={jumpOrder} expectedOffset={seekOffset:F3} drumsPos={s.DrumsPos:F3} mainPos={s.MainPos:F3}");
            }
            if (prevState == 1 && s.State == 2)
            {
                onTick = tick;
                zombies = 0; // <4 from the moment ON begins; the 800-tick minimum still has to elapse
                Log($"D1 ON tick={tick} ticksSinceJoin={tick - joinTick} counter={s.Counter} {s}");
                Check("D1 STARTING reaches ON exactly 400 ticks after the join", tick - joinTick == 400 && s.Counter == 800,
                    $"sinceJoin={tick - joinTick} counter={s.Counter}");
            }
            if (prevState == 2 && s.State == 3)
            {
                finishTick = tick;
                Log($"D1 FINISH tick={tick} onTicks={tick - onTick} counter={s.Counter} drumsCounter={s.DrumsCounter} {s}");
                Check("D1 ON holds at least 800 ticks before FINISHING", tick - onTick == 800 && s.Counter == 1100 && s.DrumsCounter == 800,
                    $"onTicks={tick - onTick} counter={s.Counter} drumsCounter={s.DrumsCounter}");
            }
            if (s.State == 2 && s.MainGain == 0f && s.DrumsGain == 1f) sawSteadyOnMain0Drums1 = true;
            if (prevState == 3 && s.State == 0)
            {
                offTick = tick;
                Log($"D1 OFF tick={tick} finishTicks={tick - finishTick} counter={s.Counter} {s}");
                Check("D1 FINISHING lasts exactly 1100 ticks and ends main1/drums0",
                    tick - finishTick == 1100 && s.MainGain == 1f && s.DrumsGain == 0f && s.Counter == 0,
                    $"finishTicks={tick - finishTick} mainGain={s.MainGain} drumsGain={s.DrumsGain}");
            }

            if (triggerTick >= 0 && tick >= triggerTick && (offTick < 0 || tick <= offTick))
            {
                Scheme2Oracle(tick, joinTick, finishTick, out var expectedMain, out var expectedDrums);
                var mainErr = Math.Abs(s.MainGain - expectedMain);
                var drumsErr = Math.Abs(s.DrumsGain - expectedDrums);
                var expectedMainDb = ToDb(baseLinear * expectedMain);
                var expectedDrumsDb = ToDb(baseLinear * expectedDrums);
                var mainDbErr = Math.Abs(s.MainDb - expectedMainDb);
                var drumsDbErr = Math.Abs(s.DrumsDb - expectedDrumsDb);
                if (mainErr > maxGainError) maxGainError = mainErr;
                if (drumsErr > maxGainError) maxGainError = drumsErr;
                if (mainDbErr > maxDbError) maxDbError = mainDbErr;
                if (drumsDbErr > maxDbError) maxDbError = drumsDbErr;
                oracleChecks++;
                if (mainErr > 1e-5 || drumsErr > 1e-5 || mainDbErr > 0.03 || drumsDbErr > 0.03)
                {
                    oracleFailures++;
                    if (oracleFailures <= 8)
                        Check($"D1 oracle mismatch tick={tick}", false,
                            $"expected main={expectedMain:F5} drums={expectedDrums:F5} db=({expectedMainDb:F2},{expectedDrumsDb:F2}) " +
                            $"actual main={s.MainGain:F5} drums={s.DrumsGain:F5} db=({s.MainDb:F2},{s.DrumsDb:F2}) state={s.State} counter={s.Counter}");
                }
            }

            var milestone = tick == triggerTick || tick == queueTick || tick == joinTick || tick == onTick ||
                           tick == finishTick || tick == offTick;
            var sinceJoin = joinTick >= 0 ? tick - joinTick : -1;
            if (sinceJoin is 1 or 50 or 100 or 200 or 300 or 399 or 400) milestone = true;
            var intoFinish = finishTick >= 0 ? tick - finishTick : -1;
            if (intoFinish is 1 or 100 or 200 or 300 or 400 or 600 or 700 or 701 or 750 or 799 or 800 or 900 or 1000 or 1099 or 1100) milestone = true;
            if (tick == onTick + 400 || tick == onTick + 799) milestone = true;
            if (milestone) Log($"D1 TICK tick={tick} t={(NowMsec - (stopAt - 50000)) / 1000.0:F2}s {s}");

            prevState = s.State;
            prevDrums = s.DrumsState;
            tick++;
        }

        Log($"D1 ORACLE ticks={oracleChecks} failures={oracleFailures} maxGainError={maxGainError:E2} maxDbError={maxDbError:F4}dB " +
            $"trigger={triggerTick} queue={queueTick} join={joinTick} on={onTick} finish={finishTick} off={offTick} jump={jumpOrder}");
        Check("D1 received a complete real-time scheme2 cycle", offTick >= 0 && triggerTick >= 0 && queueTick > triggerTick && joinTick > queueTick && onTick > joinTick && finishTick > onTick && offTick > finishTick);
        Check("D1 every active tick matches the independent GOTY scheme2 envelope", oracleChecks > 2600 && oracleFailures == 0, $"oracleTicks={oracleChecks} failures={oracleFailures} maxGainError={maxGainError:E2} maxDbError={maxDbError:F4}dB");
        Check("D1 drums arrive at a real main order change and seek to order77 (4.000s)", jumpOrder == 77 && joinMainOrder == 49 && Math.Abs(joinDrumsPos - 4d) < 0.35d && Math.Abs(joinMainPos - 4d) < 0.35d,
            $"joinMainOrder={joinMainOrder} jump={jumpOrder} mainPos={joinMainPos:F3} drumsPos={joinDrumsPos:F3}");
        Check("D1 drums-ON steady state is main0/drums1 (not full-volume layering) on real players",
            sawSteadyOnMain0Drums1 && oracleFailures == 0 && onTick >= 0);

        // Idle after OFF: main must stay at its base -6 dB and drums at -80 dB; normal fade/duck control is released.
        var idleOk = true; var idleDetail = "";
        for (var i = 0; i < 20; i++)
        {
            aud.TickMusicBurst(0, 1, false, false);
            var si = Capture(aud);
            if (si.State != 0 || si.MainGain != 1f || si.DrumsGain != 0f || Math.Abs(si.MainDb - baseDb) > 0.02 || Math.Abs(si.DrumsDb + 80f) > 0.02)
            { idleOk = false; idleDetail = "idle tick " + i + " " + si; break; }
        }
        Check("D1 after OFF stays idle main1/drums0 with actual -6dB/-80dB", idleOk, idleDetail);

        // Prove the 64s drums stem loops to order 78 at 8.000s, not to the stream start.
        drumPlayer.Seek(63.4f);
        await WaitMsAsync(1200);
        var wrapPos = drumPlayer.GetPlaybackPosition();
        Log($"D1 DRUM-WRAP seek=63.400s waited=1.200s drumsPos={wrapPos:F3} (loopOffset={drumStream?.LoopOffset:F3}s) mainPos={aud.MusicPositionSeconds:F3}");
        Check("D1 drums Ogg wraps at its 8.000s LoopOffset (order78 after order91)",
            (wrapPos >= 7.8 && wrapPos <= 11.0) || (wrapPos >= 63.8 && wrapPos <= 66.5),
            $"drumsPos={wrapPos:F3} loopOffset={drumStream?.LoopOffset:F3}");

        // Second real cycle: seek the real main player to main order 49 and queue there; the join is order 50 (even) -> JumpToOrder 76 at 0.000s.
        var mainPosBefore2 = mainPlayer.GetPlaybackPosition();
        mainPlayer.Seek(7.40f);
        await WaitMsAsync(40);
        aud.TickMusicBurst(0, 1, false, false);
        var pre2 = Capture(aud);
        Log($"D2 PRE-SEEK mainPosBefore={mainPosBefore2:F3} after={pre2.MainPos:F3} mainOrder={pre2.MainOrder} drumsPos={pre2.DrumsPos:F3} {pre2}");
        Check("D2 seeked main player is in order49 (odd)", pre2.MainOrder == 49 && pre2.State == 0, $"mainOrder={pre2.MainOrder} pos={pre2.MainPos:F3}");
        var nextTick2 = NowUsec;
        var tick2 = 0;
        var prevState2 = 0;
        var prevDrums2 = 0;
        var joinTick2 = -1;
        var onTick2 = -1;
        var jump2 = -1;
        var joinOrder2 = -1;
        var queued2 = -1;
        var oracle2Checks = 0;
        var oracle2Failures = 0;
        double joinDrumsPos2 = 0d;
        var stopAt2 = NowMsec + 8000;
        while (onTick2 < 0 && NowMsec < stopAt2 && tick2 < 800)
        {
            var now = NowUsec;
            if (now < nextTick2) { await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); continue; }
            aud.TickMusicBurst(10, 1, false, false);
            nextTick2 += 10000;
            var s = Capture(aud);
            if (tick2 == 0) Log($"D2 TRIGGER tick={tick2} {s}");
            if (prevDrums2 == 1 && s.DrumsState == 2)
            {
                joinTick2 = tick2; jump2 = s.JumpOrder; joinOrder2 = s.MainOrder; joinDrumsPos2 = s.DrumsPos;
                Log($"D2 JUMP tick={tick2} mainOrder={joinOrder2} jump={jump2} queued={queued2} drumsPosAfterSeek={s.DrumsPos:F3} mainPos={s.MainPos:F3} {s}");
            }
            if (prevDrums2 == 0 && s.DrumsState == 1) queued2 = s.Queued;
            if (prevState2 == 1 && s.State == 2)
            {
                onTick2 = tick2;
                Log($"D2 ON tick={tick2} ticksSinceJoin={tick2 - joinTick2} {s}");
            }
            if (joinTick2 >= 0 && tick2 >= joinTick2 && tick2 <= joinTick2 + 400)
            {
                var d = tick2 - joinTick2;
                var expectedMain = (float)Math.Max(0d, 1d - d / 400d);
                oracle2Checks++;
                if (Math.Abs(s.MainGain - expectedMain) > 1e-5 || s.DrumsGain != 1f ||
                    Math.Abs(s.MainDb - ToDb(baseLinear * expectedMain)) > 0.03 || Math.Abs(s.DrumsDb - baseDb) > 0.03)
                {
                    oracle2Failures++;
                    if (oracle2Failures <= 4)
                        Check($"D2 fade oracle mismatch tick={tick2}", false, $"d={d} expectedMain={expectedMain:F5} expectedMainDb={ToDb(baseLinear * expectedMain):F2} {s}");
                }
            }
            if (tick2 == 0 || (prevDrums2 != 0 && s.DrumsState != prevDrums2) || (prevState2 != s.State))
                Log($"D2 TICK tick={tick2} {s}");
            prevState2 = s.State; prevDrums2 = s.DrumsState; tick2++;
        }
        var end2 = Capture(aud);
        Check("D2 even-parity join (order50) issues JumpToOrder 76 and seeks drums to 0.000s",
            jump2 == 76 && joinOrder2 == 50 && Math.Abs(joinDrumsPos2) < 0.35d,
            $"jump={jump2} joinOrder={joinOrder2} queued={queued2} drumsPos={joinDrumsPos2:F3} mainPos={end2.MainPos:F3}");
        Check("D2 second cycle reaches ON after 400 fade ticks with main0/drums1 at -6dB/-6dB",
            onTick2 >= 0 && onTick2 - joinTick2 == 400 && end2.State == 2 && end2.MainGain == 0f && end2.DrumsGain == 1f &&
            Math.Abs(end2.MainDb + 80f) < 0.02 && Math.Abs(end2.DrumsDb - baseDb) < 0.03 && oracle2Failures == 0,
            $"onTicks={(onTick2 >= 0 ? onTick2 - joinTick2 : -1)} oracleChecks={oracle2Checks} oracleFailures={oracle2Failures} {end2}");
        Log($"D2 ORACLE ticks={oracle2Checks} failures={oracle2Failures}");

        aud.StopMusic(0f);
        await NextFrames(2);
    }

    // Regression guard for 'preserve daytime/other track behavior': mainmusic must still use the
    // original scheme1 hi-hat/drums Burst (melody stays at its base volume) and a single-stream
    // tune (loonboon) must keep no layers and no burst state machine at all.
    private async Task RunDayAndSingleRegressionAsync()
    {
        var aud = AudioDirector.Instance ?? throw new InvalidOperationException("AudioDirector missing");
        aud.StopMusic(0f);
        await NextFrames(2);
        aud.PlayLevelMusicTrack("mainmusic", 50.050635, -6f, 0f);
        await NextFrames(2);
        var d0 = Capture(aud);
        Log("REG DAY START " + d0);
        Check("REG day mainmusic stays scheme1 with melody+drums+hihats (2 layers)",
            aud.ActiveMusicScheme == 1 && aud.CurrentMusic?.Track == "mainmusic_layers",
            $"scheme={aud.ActiveMusicScheme} track={aud.CurrentMusic?.Track}");
        var dayLayers = Private<Dictionary<string, AudioStreamPlayer>>(aud, "_layers");
        Check("REG day layer set is unchanged: drums + hihats",
            dayLayers != null && dayLayers.Count == 2 && dayLayers.ContainsKey("drums") && dayLayers.ContainsKey("hihats"),
            dayLayers == null ? "null" : string.Join(",", dayLayers.Keys));
        var dayMain = Private<AudioStreamPlayer>(aud, "_music")?.Stream as AudioStreamOggVorbis;
        var dayDrums = LayerPlayer(aud, "drums")?.Stream as AudioStreamOggVorbis;
        var dayHihats = LayerPlayer(aud, "hihats")?.Stream as AudioStreamOggVorbis;
        Log($"REG DAY STREAMS mainLen={dayMain?.GetLength():F3} mainLoopOffset={dayMain?.LoopOffset:F3} " +
            $"drumsLoopOffset={dayDrums?.LoopOffset:F3} hihatsLoopOffset={dayHihats?.LoopOffset:F3}");
        Check("REG day streams keep the 189.775s loop and 50.050635s offsets",
            dayMain != null && dayDrums != null && dayHihats != null &&
            Math.Abs(dayMain.GetLength() - 189.775261d) < 0.05 && Math.Abs(dayMain.LoopOffset - 50.050635d) < 0.01 &&
            Math.Abs(dayDrums.LoopOffset - 50.050635d) < 0.01 && Math.Abs(dayHihats.LoopOffset - 50.050635d) < 0.01);
        aud.TickMusicBurst(9, 1, false, false);
        Check("REG day burst does not trigger below 10 zombies", aud.BurstStateCode == 0);
        aud.TickMusicBurst(10, 1, false, false);
        Check("REG day burst enters scheme1 STARTING state", aud.BurstStateCode == 1 && aud.ActiveMusicScheme == 1);
        aud.TickMusicBurst(10, 400, false, false);
        var d1 = Capture(aud);
        Log("REG DAY AFTER 400+1 ticks " + d1 + $" hihatDb={aud.MusicLayerVolumeDb("hihats"):F2} drumsDb={aud.MusicLayerVolumeDb("drums"):F2}");
        // r141: scheme1 channel gain is relative to the song volume (state.VolumeDb = -6 dB);
        // original SetupVolumeForTune channel volumes multiply the song/global music volume.
        Check("REG day scheme1 still reaches ON with hihats=1 and drums=1 at the -6 dB song volume",
            aud.BurstStateCode == 2 && aud.BurstDrumsGain == 1f && Math.Abs(aud.MusicPlayerVolumeDb + 6f) < 0.03 &&
            Math.Abs(aud.MusicLayerVolumeDb("drums") + 6f) < 0.05 && Math.Abs(aud.MusicLayerVolumeDb("hihats") + 6f) < 0.05,
            $"state={aud.BurstStateCode} drumsGain={aud.BurstDrumsGain} melodyDb={aud.MusicPlayerVolumeDb} hihatDb={aud.MusicLayerVolumeDb("hihats"):F2} drumsDb={aud.MusicLayerVolumeDb("drums"):F2}");
        aud.TickMusicBurst(0, 1, false, false);
        Check("REG day fades only after its 800-tick ON minimum", aud.BurstStateCode == 2);
        aud.TickMusicBurst(0, 800, false, false);
        Check("REG day enters its 800-tick FINISHING (not night 1100)", aud.BurstStateCode == 3);

        aud.StopMusic(0f);
        await NextFrames(2);
        aud.PlayMusic("loonboon", 0.0, -6f, 0f);
        await NextFrames(2);
        var l0 = Capture(aud);
        Log("REG SINGLE START " + l0);
        Check("REG single-stream loonboon has no tune scheme and no layers",
            aud.ActiveMusicScheme == 0 && aud.CurrentMusic?.Track == "loonboon" && aud.MusicLayerVolumeDb("drums") == -80f,
            $"scheme={aud.ActiveMusicScheme} track={aud.CurrentMusic?.Track} mainDb={aud.MusicPlayerVolumeDb:F2}");
        aud.TickMusicBurst(50, 50, false, true);
        var l1 = Capture(aud);
        Check("REG single-stream track ignores TickMusicBurst", aud.BurstStateCode == 0 && l1.MainGain == 1f && Math.Abs(l1.MainDb + 6f) < 0.02);
        aud.StopMusic(0f);
        await NextFrames(2);
    }

    private string WriteProfile(string name)
    {
        var data = GameDataLoader.LoadEmbedded();
        var unlocks = data.Plants.Select(p => p.Id).Append("SHOVEL").Distinct().ToList();
        var payload = new Dictionary<string, object?>
        {
            ["Name"] = "R60NightMusicProbe", ["Language"] = "en", ["Level"] = 17,
            ["Unlocks"] = unlocks, ["AdventureFinished"] = false, ["Purchases"] = 0,
        };
        var dir = Path.Combine(_out, "profiles");
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, name + ".json");
        File.WriteAllText(path, JsonSerializer.Serialize(payload));
        return path;
    }

    private async Task RunRuntimeAsync()
    {
        var profile = WriteProfile("nightmusic-runtime");
        OS.SetEnvironment("PVZ_PROFILE_PATH", profile);
        Engine.TimeScale = 0.0;
        GetTree().Paused = false;
        var packed = GD.Load<PackedScene>("res://src/Scenes/LevelScene.tscn") ?? throw new InvalidOperationException("LevelScene.tscn missing");
        var level = packed.Instantiate<LevelScene>();
        typeof(LevelScene).GetField("_levelId", F)!.SetValue(level, "2-7");
        AddChild(level);
        await NextFrames(2);
        var rt = Private<LevelRuntime>(level, "_runtime") ?? throw new InvalidOperationException("_runtime missing");
        var confirmed = false;
        var guard = 0;
        while (rt.Phase != LevelPhase.Battle && guard++ < 200000)
        {
            if (rt.Phase == LevelPhase.Chooser && !confirmed)
            {
                var picks = rt.ChooserPoolSeedIds.Take(6).ToArray();
                Log($"R1 chooser picks=[{string.Join(",", picks)}]");
                rt.ConfirmChooser(picks);
                confirmed = true;
            }
            rt.Step();
        }
        if (rt.Phase != LevelPhase.Battle) throw new InvalidOperationException("2-7 did not reach Battle, phase=" + rt.Phase);
        SetPrivate(rt, "_waveCountdown", 10_000_000);
        SetPrivate(rt, "_zombieHealthToNextWave", -1);
        SetPrivate(rt, "_hugeWaveCountdown", 0);
        SetPrivate(rt, "_battleSun", 5000);
        var aud = AudioDirector.Instance ?? throw new InvalidOperationException("AudioDirector missing");
        var s0 = Capture(aud);
        Log($"R1 BATTLE phase={rt.Phase} tick={rt.Tick} {s0}");
        Check("R1 real LevelScene 2-7 battle music is catalogued as active night scheme2",
            aud.ActiveMusicScheme == 2 && aud.CurrentMusic?.Track == "nightmusic_layers", $"scheme={aud.ActiveMusicScheme} track={aud.CurrentMusic?.Track}");
        var layers = Private<Dictionary<string, AudioStreamPlayer>>(aud, "_layers");
        Check("R1 real runtime night layers contain only drums (no hihats)",
            layers != null && layers.Count == 1 && layers.ContainsKey("drums"), layers == null ? "null" : string.Join(",", layers.Keys));
        var drumStream = LayerPlayer(aud, "drums")?.Stream as AudioStreamOggVorbis;
        Check("R1 real runtime loaded the 64s order76..91 drums stem with LoopOffset 8s",
            drumStream != null && Math.Abs(drumStream.GetLength() - 64d) < 0.05 && Math.Abs(drumStream.LoopOffset - 8d) < 0.01);

        // Let the real LevelScene._Process -> AdvanceRuntime -> LevelRuntime.Advance(delta) -> Step()
        // -> Audio.TickMusicBurst(AliveZombieCount,1,...) drive the tune in real wall time.
        Engine.TimeScale = 1.0;
        var spawned = 0;
        for (var i = 0; i < 10; i++)
        {
            var row = i % 5;
            var x = 610f + (i / 5) * 70f;
            if (rt.SpawnZombieAtForTest("Z_01", x, row)) spawned++;
        }
        Log($"R1 SPAWNED requested=10 ok={spawned} alive={rt.AliveZombieCount} mainPos={aud.MusicPositionSeconds:F3} " +
            $"pausedTree={GetTree().Paused} timeScale={Engine.TimeScale}");
        Check("R1 ten real zombies are alive in the running 2-7 runtime", spawned == 10 && rt.AliveZombieCount >= 10, $"spawned={spawned} alive={rt.AliveZombieCount}");

        var startMs = NowMsec;
        var lastState = -1; var lastDrums = -1; var lastOrder = -1;
        var seenTrigger = false; var seenJoin = false; var seenOn = false;
        var seenQueued = false;
        var joinTickMark = -1; var joinMainOrder = -1; var jump = -1; var maxAlive = rt.AliveZombieCount;
        while (NowMsec - startMs < 22000 && !seenOn)
        {
            await NextFrames();
            var s = Capture(aud);
            maxAlive = Math.Max(maxAlive, rt.AliveZombieCount);
            if (s.State != lastState || s.DrumsState != lastDrums || s.MainOrder != lastOrder || s.JumpOrder >= 0)
            {
                Log($"R1 STATE t={(NowMsec - startMs) / 1000.0:F2}s alive={rt.AliveZombieCount} rtBattleTick={rt.BattleTick} {s}");
                lastState = s.State; lastDrums = s.DrumsState; lastOrder = s.MainOrder;
            }
            if (s.State == 1) seenTrigger = true;
            if (s.DrumsState == 1) seenQueued = true;
            // DrumsJumpOrder is a one-tick pulse; LastDrumsJumpOrder persists until the next PlayMusic.
            if (aud.LastDrumsJumpOrder >= 0 && !seenJoin)
            {
                seenJoin = true; jump = aud.LastDrumsJumpOrder; joinMainOrder = aud.LastDrumsJumpMainOrder; joinTickMark = rt.BattleTick;
                Log($"R1 JOIN rtBattleTick={rt.BattleTick} lastJumpMainOrder={joinMainOrder} lastJumpOrder={jump} drumsState={s.DrumsState} drumsPos={s.DrumsPos:F3} {s}");
            }
            if (s.State == 2) seenOn = true;
        }
        var sr = Capture(aud);
        Log($"R1 RESULT elapsed={(NowMsec - startMs) / 1000.0:F2}s aliveNow={rt.AliveZombieCount} maxAlive={maxAlive} rtPhase={rt.Phase} rtBattleTick={rt.BattleTick} {sr}");
        Check("R1 real runtime TickMusicBurst drove scheme2 through trigger -> queued -> join -> ON",
            seenTrigger && seenQueued && seenJoin && seenOn, $"trigger={seenTrigger} queued={seenQueued} join={seenJoin} on={seenOn}");
        Check("R1 real runtime join used the observed main order parity",
            seenJoin && jump == (joinMainOrder % 2 == 0 ? 76 : 77), $"joinMainOrder={joinMainOrder} jump={jump}");
        Check("R1 real runtime steady ON has actual VolumeDb main=-80dB drums=-6dB (linear 0/1)",
            sr.State == 2 && sr.MainGain == 0f && sr.DrumsGain == 1f && Math.Abs(sr.MainDb + 80f) < 0.02 && Math.Abs(sr.DrumsDb + 6f) < 0.03,
            $"mainGain={sr.MainGain} drumsGain={sr.DrumsGain} mainDb={sr.MainDb:F2} drumsDb={sr.DrumsDb:F2}");

        // Real window evidence while the real 2-7 battle is running with the ON-state mix.
        try
        {
            await NextFrames(3);
            var image = GetViewport().GetTexture().GetImage();
            var shot = Path.Combine(_out, "runtime_2-7_scheme2_on.png");
            var error = image.SavePng(shot);
            Log($"R1 screenshot={shot} err={error} size={image.GetWidth()}x{image.GetHeight()}");
        }
        catch (Exception shotError) { Log("R1 screenshot skipped: " + shotError.Message); }

        Engine.TimeScale = 1.0;
        level.QueueFree();
        await NextFrames(2);
    }
}
