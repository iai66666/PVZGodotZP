using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.Level;
using PVZGodotZP.UI.Audio;

namespace PVZGodotZP.Dev;

/// <summary>
/// r49 / R48A-01 positive end-to-end LevelRuntime probe (flips CriticR48ResumePauseProbe's
/// FINDING assertions into parity assertions). r48 replayed only pause-ended release
/// directives, so a fresh ReplayMidlevelSnapshot left every surviving voice Sounded=false /
/// Playing=false; a later real pause then lost PauseCandidate/PendingRelease on the resumed
/// side and the next same-type request diverged in the shared RNG. r49 snapshots the
/// surviving audible voices (FoleyLiveVoices: Sounded origin + remaining 100 Hz life +
/// real Playing observation) and FinishFoleyReplay restores them as audible playback bodies.
/// Scenarios: (A) live voice snapshot -> replay -> same 1.5s pause -> same next plant;
/// (B) pause/consume -> snapshot with journal -> replay -> second 1.5s pause -> plant;
/// (C) replay -> 200ms short pause still Playing -> guard blocked, no pending/Rand draw;
/// (D) snapshot mid-voice (remaining 50 updates) -> 650ms pause ends the tail by original
/// duration (not a full-clip restart) -> release; (D now also records measured r50 progress
/// and advances it by the real elapsed wall time); (E) legacy r48 snapshot (no live field, no
/// r50 timestamp) stays valid and r50 migrates it to a tick-implied audible survivor.
/// </summary>
public partial class FoleyResumeLiveR49Probe : Node2D
{
    private int _checks, _failures;
    private void Check(string name, bool ok, string detail = "")
    {
        _checks++; if (!ok) _failures++;
        var line = "FOLEYRESUMELIVE49 " + (ok ? "PASS " : "FAIL ") + name + (detail.Length > 0 ? " | " + detail : "");
        GD.Print(line); if (!ok) GD.PrintErr(line);
    }
    private async Task WaitUntil(long startMs, int targetMs)
    {
        while ((long)Time.GetTicksMsec() - startMs < targetMs)
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }
    private async Task RealPause(int ms)
    {
        GetTree().Paused = true; long t0 = (long)Time.GetTicksMsec(); await WaitUntil(t0, ms); GetTree().Paused = false;
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }
    private static string Next3(Mt19937 rng)
    {
        var c = rng.Clone();
        return string.Join(",", Enumerable.Range(0, 3).Select(_ => c.NextUInt32().ToString()));
    }
    private static LevelDefinition Definition() => new()
    {
        SchemaVersion = LevelDefinition.CurrentSchemaVersion,
        Index = 1, Id = "r49-resume-live-voice-probe", Area = 1, Sub = 1, Type = "adventure",
        Terrain = new LevelTerrainDefinition { Kind = "day", Rows = 1, PlayableRows = new List<int> { 0 } },
        StartingSun = 5000,
        ReadySetPlant = new LevelReadySetPlantDefinition { Enabled = true, DurationTicks = 10 },
        SeedBank = new LevelSeedBankDefinition { Mode = "locked", Capacity = 3, Seeds = new List<string> { "PEASHOOTER", "SUNFLOWER", "WALL_NUT" } },
        AllowedZombies = new List<string> { "ZOMBIE" },
        Waves = new LevelWavesDefinition
        {
            Mode = "script", Count = 1, FirstCountdown = 100000,
            Script = new List<LevelScriptWaveDefinition> { new() { Countdown = 100000, Flag = false, HugeWave = false, Zombies = new List<string> { "ZOMBIE" } } },
        },
    };
    private sealed class Rig { public required LevelRuntime R; public required ActorSceneBridge B; public required LevelAudioBridge A; public required Node2D Layer; }
    private Rig Make(LevelAssets assets, GameData data, LevelDefinition def, uint seed, bool defer, bool confirm, string tag)
    {
        var plan = LevelInterpreter.Interpret(def, data);
        var layer = new Node2D { Name = tag }; AddChild(layer);
        var bridge = new ActorSceneBridge(assets);
        var audio = new LevelAudioBridge(this);
        var runtime = new LevelRuntime(data, def, plan, assets, audio, bridge, layer, seed: seed, playerName: "R49Live", deferStartupAudio: defer,
            chooserProfile: new SeedChooserProfile { Level = 8, Unlocks = new[] { "PEASHOOTER", "SUNFLOWER", "WALL_NUT" } }, chooserPolicy: SeedChooserPolicyKind.UnlockCount);
        if (confirm && runtime.Phase == LevelPhase.Chooser) runtime.ConfirmChooser(new[] { "PEASHOOTER", "SUNFLOWER", "WALL_NUT" });
        return new Rig { R = runtime, B = bridge, A = audio, Layer = layer };
    }
    private static bool ToBattle(Rig x)
    {
        var guard = 0; while (x.R.Phase != LevelPhase.Battle && guard++ < 5000) x.R.Step();
        return x.R.Phase == LevelPhase.Battle;
    }
    private static string PlantPool(Rig x, int tick)
    {
        if (x.A.FoleyBank is null || !x.A.FoleyBank.TryGetPool(7, out var p)) return "type7=absent";
        return $"type7 voices={p.Voices.Count} starts=[{string.Join(",", p.Starts)}] expires=[{string.Join(",", p.ExpiresAt)}] lives=[{string.Join(",", p.Lifetimes)}] sounded=[{string.Join(",", p.Sounded)}] candidate=[{string.Join(",", p.PauseCandidate.Select(v => v ? 1 : 0))}] pending=[{string.Join(",", p.PendingRelease.Select(v => v ? 1 : 0))}] playing=[{string.Join(",", p.Voices.Select(v => v.Playing ? 1 : 0))}] activeAtTick={p.ActiveCount(tick)}";
    }
    private static bool SameType7Shape(Rig a, Rig b) =>
        a.A.FoleyBank!.TryGetPool(7, out var pa) && b.A.FoleyBank!.TryGetPool(7, out var pb) &&
        pa.Starts.SequenceEqual(pb.Starts) && pa.ExpiresAt.SequenceEqual(pb.ExpiresAt) && pa.Lifetimes.SequenceEqual(pb.Lifetimes);
    private static string Journal(IEnumerable<FoleyReleaseEvent> j) =>
        "[" + string.Join(";", j.Select(e => $"type{e.FoleyType}:idx{e.TypeRequestIndex}:mask0x{e.SlotMask:X2}")) + "]";
    private static string Pending(IEnumerable<FoleyPendingRelease> j) =>
        "[" + string.Join(";", j.Select(e => $"type{e.FoleyType}:mask0x{e.SlotMask:X2}")) + "]";
    private static string Live(IEnumerable<FoleyLiveVoice> j) =>
        "[" + string.Join(";", j.Select(e => $"type{e.FoleyType}:slot{e.SlotIndex}:rem{e.RemainingUpdates}:loop={(e.Looping ? 1 : 0)}:playing={(e.PlayingAtCapture ? 1 : 0)}")) + "]";
    private static FoleyLiveVoice? LiveOf(LevelMidlevelSnapshot? s, int type, int slot) =>
        s?.FoleyLiveVoices.FirstOrDefault(v => v != null && v.FoleyType == type && v.SlotIndex == slot);
    private static bool PoolAlive(Rig x, int tick, int type, int slot, bool sounded, bool playing)
    {
        if (x.A.FoleyBank is null || !x.A.FoleyBank.TryGetPool(type, out var p)) return false;
        if (slot < 0 || slot >= p.SlotCount) return false;
        return p.IsActive(slot, tick) && p.IsSounded(slot) == sounded && (p.Voices[slot].Playing == playing);
    }

    public override async void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        try
        {
            GD.Print($"FOLEYRESUMELIVE49 ENV os={OS.GetName()} display={DisplayServer.GetName()} audioDriver={AudioServer.GetDriverName()} mixRate={AudioServer.GetMixRate()} dummy={AudioServer.GetDriverName().Contains("Dummy")}");
            var assets = new LevelAssets(); var data = GameDataLoader.LoadEmbedded(); var def = Definition(); const uint seed = 20261216u;

            // ---------------- A. CriticR48ResumePauseProbe A: live voice -> snapshot -> replay -> 1.5 s pause -> next plant ----------------
            var normal = Make(assets, data, def, seed, false, true, "R49NormalA");
            bool nb = ToBattle(normal); int T = normal.R.Tick;
            bool p0 = normal.R.TryPlant(0, 0, 0);
            normal.A.FoleyBank!.TryGetPool(7, out var np0);
            bool cap = normal.R.TryCaptureMidlevelSnapshot(out var snap, out var capErr);
            string json = LevelRuntime.SerializeMidlevelSnapshot(snap!);
            bool parsed = LevelRuntime.TryParseMidlevelSnapshot(json, out var readSnap, out var parseErr);
            var liveA = LiveOf(readSnap, 7, 0);
            GD.Print($"FOLEYRESUMELIVE49 A SNAP T={T} battle={nb} plant0={p0} cap={cap} err={capErr} bytes={json.Length} parsed={parsed} err={parseErr} releases={Journal(readSnap?.FoleyReleases ?? new())} pending={Pending(readSnap?.FoleyPending ?? new())} live={Live(readSnap?.FoleyLiveVoices ?? new())} normal={PlantPool(normal, T)}");
            Check("A snapshot: normal plant0 accepted audible Playing at tick T; no pause journal/pending yet; FoleyLiveVoices has type7 slot0 remaining76 non-loop PlayingAtCapture=true (r57 shared-RNG variant/lifetime)",
                nb && p0 && cap && parsed && readSnap != null &&
                np0 != null && np0.Voices.Count == 1 && np0.Starts[0] == T && np0.Voices[0].Playing && np0.IsSounded(0) && np0.ExpiresAt[0] - T == 76 &&
                readSnap.FoleyReleases.Count == 0 && readSnap.FoleyPending.Count == 0 &&
                liveA != null && liveA.RemainingUpdates == 76 && !liveA.Looping && liveA.PlayingAtCapture && readSnap.FoleyLiveVoices.Count == 1,
                $"live={Live(readSnap?.FoleyLiveVoices ?? new())} normal={PlantPool(normal, T)}");

            var resumed = Make(assets, data, def, seed, true, false, "R49ResumedA");
            bool okA = resumed.R.ReplayMidlevelSnapshot(readSnap!, out var errA);
            resumed.A.FoleyBank!.TryGetPool(7, out var rp0);
            ulong hN0 = normal.R.Rng.StateHash(); ulong hR0 = resumed.R.Rng.StateHash();
            string nxN0 = Next3(normal.R.Rng); string nxR0 = Next3(resumed.R.Rng);
            GD.Print($"FOLEYRESUMELIVE49 A REPLAY ok={okA} err={errA} tick={resumed.R.Tick}/{normal.R.Tick} hash={hR0}/{hN0} nextEqual={nxN0 == nxR0} shape={SameType7Shape(normal, resumed)} normal={PlantPool(normal, T)} resumed={PlantPool(resumed, T)}");
            Check("A replay restores the surviving audible voice as Sounded=true + Playing=true with same tick/sun/hash/next3/starts/expires/lifetimes",
                okA && resumed.R.Tick == normal.R.Tick && resumed.R.Sun == normal.R.Sun && hR0 == hN0 && nxN0 == nxR0 && SameType7Shape(normal, resumed) &&
                rp0 != null && rp0.IsSounded(0) && rp0.Voices[0].Playing && np0!.IsSounded(0) && np0.Voices[0].Playing,
                $"err={errA} hash={hR0}/{hN0} replay={PlantPool(resumed, T)}");

            GetTree().Paused = true; long ta0 = (long)Time.GetTicksMsec(); await WaitUntil(ta0, 1500);
            GD.Print($"FOLEYRESUMELIVE49 A DURING-PAUSE waited={(long)Time.GetTicksMsec() - ta0} normal={PlantPool(normal, T)} resumed={PlantPool(resumed, T)}");
            bool bothCandidates = np0!.IsPauseCandidate(0) && rp0!.IsPauseCandidate(0);
            GetTree().Paused = false; await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            GD.Print($"FOLEYRESUMELIVE49 A AFTER-UNPAUSE normal={PlantPool(normal, T)} resumed={PlantPool(resumed, T)}");
            bool bothPending = np0!.IsPendingRelease(0) && rp0!.IsPendingRelease(0) && np0.IsSounded(0) && rp0.IsSounded(0) && !np0.Voices[0].Playing && !rp0.Voices[0].Playing;
            Check("A both sides nominate the restored voice as PauseCandidate and resolve the same 1.5 s real pause to PendingRelease (Sounded=true, !Playing)",
                bothCandidates && bothPending, $"candidates={bothCandidates} normal={PlantPool(normal, T)} resumed={PlantPool(resumed, T)}");

            normal.R.Step(); int T1 = normal.R.Tick; bool p1 = normal.R.TryPlant(1, 1, 0);
            int relN = AudioDirector.Instance!.LastFoleyReleasedFinished; ulong hN1 = normal.R.Rng.StateHash(); string nxN1 = Next3(normal.R.Rng); int varN = AudioDirector.Instance!.LastFoleyVariant; var jN = normal.A.ExportFoleyReleases();
            resumed.R.Step(); int T1r = resumed.R.Tick; bool p1r = resumed.R.TryPlant(1, 1, 0);
            int relR = AudioDirector.Instance!.LastFoleyReleasedFinished; ulong hR1 = resumed.R.Rng.StateHash(); string nxR1 = Next3(resumed.R.Rng); int varR = AudioDirector.Instance!.LastFoleyVariant; var jR = resumed.A.ExportFoleyReleases();
            GD.Print($"FOLEYRESUMELIVE49 A NEXT normal: tick={T1} plant1={p1} released={relN} variant={varN} hash={hN1} next={nxN1} journal={Journal(jN)} {PlantPool(normal, T1)}");
            GD.Print($"FOLEYRESUMELIVE49 A NEXT resumed: tick={T1r} plant1={p1r} released={relR} variant={varR} hash={hR1} next={nxR1} journal={Journal(jR)} {PlantPool(resumed, T1r)}");
            Check("A normal == resumed after identical pause+plant: both released1, accepted slot0 at T+1 with same hash/next3/variant, same starts/expires/lifetimes, journal idx1 mask0x01, Sounded+Playing",
                p1 && p1r && T1 == T + 1 && T1r == T1 && relN == 1 && relR == 1 && varN == varR &&
                hN1 == 12316878063788441248UL && hR1 == hN1 && nxN1 == nxR1 && SameType7Shape(normal, resumed) &&
                PoolAlive(normal, T1, 7, 0, true, true) && PoolAlive(resumed, T1r, 7, 0, true, true) &&
                Journal(jN) == "[type7:idx1:mask0x01]" && Journal(jR) == Journal(jN),
                $"relN={relN} relR={relR} hashN={hN1} hashR={hR1} var={varN}/{varR} jN={Journal(jN)} jR={Journal(jR)}");
            normal.Layer.QueueFree(); resumed.Layer.QueueFree();

            // ---------------- B. CriticR48ResumePauseProbe B: first pause consumed -> snapshot with journal -> replay -> second real pause ----------------
            var normalB = Make(assets, data, def, seed, false, true, "R49NormalB");
            ToBattle(normalB); int Tb = normalB.R.Tick; normalB.R.TryPlant(0, 0, 0);
            GetTree().Paused = true; long tb0 = (long)Time.GetTicksMsec(); await WaitUntil(tb0, 1500); GetTree().Paused = false; await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            normalB.R.Step(); int Tb1 = normalB.R.Tick; bool plant1B = normalB.R.TryPlant(1, 1, 0);
            int releasedFirstN = AudioDirector.Instance!.LastFoleyReleasedFinished; ulong hNb = normalB.R.Rng.StateHash();
            bool capB = normalB.R.TryCaptureMidlevelSnapshot(out var snapB, out var errB);
            string jsonB = LevelRuntime.SerializeMidlevelSnapshot(snapB!);
            bool parsedB = LevelRuntime.TryParseMidlevelSnapshot(jsonB, out var readB, out var parseErrB);
            var liveB = LiveOf(readB, 7, 0);
            GD.Print($"FOLEYRESUMELIVE49 B SNAP releasedFirst={releasedFirstN} tick={Tb1} plant1={plant1B} cap={capB} err={errB} parsed={parsedB} err={parseErrB} hash={hNb} releases={Journal(readB?.FoleyReleases ?? new())} pending={Pending(readB?.FoleyPending ?? new())} live={Live(readB?.FoleyLiveVoices ?? new())} normal={PlantPool(normalB, Tb1)}");
            Check("B snapshot: first pause already consumed (journal type7 idx1 mask0x01), new live voice at T+1 recorded in FoleyLiveVoices remaining75 PlayingAtCapture=true, no pending",
                releasedFirstN == 1 && plant1B && capB && parsedB && readB != null && hNb == 12316878063788441248UL &&
                readB.FoleyReleases.Count == 1 && readB.FoleyReleases[0].FoleyType == 7 && readB.FoleyReleases[0].TypeRequestIndex == 1 && readB.FoleyReleases[0].SlotMask == 0x01 &&
                readB.FoleyPending.Count == 0 && liveB != null && liveB.RemainingUpdates == 75 && !liveB.Looping && liveB.PlayingAtCapture && readB.FoleyLiveVoices.Count == 1,
                $"releases={Journal(readB?.FoleyReleases ?? new())} live={Live(readB?.FoleyLiveVoices ?? new())}");

            var resumedB = Make(assets, data, def, seed, true, false, "R49ResumedB");
            bool okB = resumedB.R.ReplayMidlevelSnapshot(readB!, out var errReplayB);
            resumedB.A.FoleyBank!.TryGetPool(7, out var rpb0);
            ulong hRb0 = resumedB.R.Rng.StateHash(); string nxNb0 = Next3(normalB.R.Rng), nxRb0 = Next3(resumedB.R.Rng);
            GD.Print($"FOLEYRESUMELIVE49 B REPLAY ok={okB} err={errReplayB} hash={hRb0}/{hNb} nextEqual={nxNb0 == nxRb0} shape={SameType7Shape(normalB, resumedB)} normal={PlantPool(normalB, Tb1)} resumed={PlantPool(resumedB, Tb1)}");
            Check("B fresh journal-fed replay restores hash/next3/shape and the live voice as Sounded=true + Playing=true",
                okB && hRb0 == hNb && nxNb0 == nxRb0 && SameType7Shape(normalB, resumedB) &&
                rpb0 != null && rpb0.IsSounded(0) && rpb0.Voices[0].Playing && normalB.A.FoleyBank!.TryGetPool(7, out var npb0) && npb0.IsSounded(0) && npb0.Voices[0].Playing,
                $"err={errReplayB} hash={hRb0}/{hNb} replay={PlantPool(resumedB, Tb1)}");

            GetTree().Paused = true; long tb2 = (long)Time.GetTicksMsec(); await WaitUntil(tb2, 1500);
            bool bothCandidatesB = normalB.A.FoleyBank!.TryGetPool(7, out var npbC) && npbC.IsPauseCandidate(0) && rpb0!.IsPauseCandidate(0);
            GD.Print($"FOLEYRESUMELIVE49 B DURING-SECOND-PAUSE waited={(long)Time.GetTicksMsec() - tb2} normal={PlantPool(normalB, Tb1)} resumed={PlantPool(resumedB, Tb1)}");
            GetTree().Paused = false; await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            bool npBpending = normalB.A.FoleyBank.TryGetPool(7, out var npB) && npB.IsPendingRelease(0);
            bool rpBpending = resumedB.A.FoleyBank.TryGetPool(7, out var rpB) && rpB.IsPendingRelease(0);
            GD.Print($"FOLEYRESUMELIVE49 B AFTER-SECOND-PAUSE normal={PlantPool(normalB, Tb1)} resumed={PlantPool(resumedB, Tb1)}");
            Check("B after the second 1.5 s real pause both normal and resumed hold PendingRelease=true from their restored audible voice",
                bothCandidatesB && npBpending && rpBpending, $"candidates={bothCandidatesB} normalPending={npBpending} resumedPending={rpBpending}");

            normalB.R.Step(); int Tb2 = normalB.R.Tick; bool p2n = normalB.R.TryPlant(2, 2, 0);
            int releasedSecondN = AudioDirector.Instance!.LastFoleyReleasedFinished; ulong hNb2 = normalB.R.Rng.StateHash(); string nxNb2 = Next3(normalB.R.Rng); int varNb2 = AudioDirector.Instance!.LastFoleyVariant; var jNb = normalB.A.ExportFoleyReleases();
            resumedB.R.Step(); int Tb2r = resumedB.R.Tick; bool p2r = resumedB.R.TryPlant(2, 2, 0);
            int releasedSecondR = AudioDirector.Instance!.LastFoleyReleasedFinished; ulong hRb2 = resumedB.R.Rng.StateHash(); string nxRb2 = Next3(resumedB.R.Rng); int varRb2 = AudioDirector.Instance!.LastFoleyVariant; var jRb = resumedB.A.ExportFoleyReleases();
            GD.Print($"FOLEYRESUMELIVE49 B NEXT normal: tick={Tb2} plant2={p2n} released={releasedSecondN} variant={varNb2} hash={hNb2} next={nxNb2} journal={Journal(jNb)} {PlantPool(normalB, Tb2)}");
            GD.Print($"FOLEYRESUMELIVE49 B NEXT resumed: tick={Tb2r} plant2={p2r} released={releasedSecondR} variant={varRb2} hash={hRb2} next={nxRb2} journal={Journal(jRb)} {PlantPool(resumedB, Tb2r)}");
            Check("B normal == resumed after second pause+plant: both released1, accepted slot0 at T+2, same hash/next3/variant/pool, journals match [idx1,idx2]",
                p2n && p2r && Tb2 == Tb + 2 && Tb2r == Tb2 && releasedSecondN == 1 && releasedSecondR == 1 && varNb2 == varRb2 &&
                hNb2 == 12316882461834954092UL && hRb2 == hNb2 && nxNb2 == nxRb2 && SameType7Shape(normalB, resumedB) &&
                PoolAlive(normalB, Tb2, 7, 0, true, true) && PoolAlive(resumedB, Tb2r, 7, 0, true, true) &&
                Journal(jNb) == "[type7:idx1:mask0x01;type7:idx2:mask0x01]" && Journal(jRb) == Journal(jNb),
                $"released={releasedSecondN}/{releasedSecondR} hash={hNb2}/{hRb2} variant={varNb2}/{varRb2} jN={Journal(jNb)} jR={Journal(jRb)}");

            // ---------------- E. legacy r48 snapshot (no FoleyLiveVoices records + no r50 timestamp) migrates to tick-implied audible survivors ----------------
            readB!.FoleyLiveVoices = new List<FoleyLiveVoice>();
            readB.FoleyCapturedUnixMsec = 0; // genuine r48 payload has neither live records nor the r50 capture timestamp
            var oldRig = Make(assets, data, def, seed, true, false, "R49LegacySnap");
            bool okOld = oldRig.R.ReplayMidlevelSnapshot(readB, out var errOld);
            oldRig.A.FoleyBank!.TryGetPool(7, out var oldPool);
            GD.Print($"FOLEYRESUMELIVE49 E LEGACY ok={okOld} err={errOld} hash={oldRig.R.Rng.StateHash()}/{hNb} replay={PlantPool(oldRig, Tb1)}");
            Check("E legacy r48 snapshot without live-voice records still replays to same hash/next3 and slot schedule; r50 migration restores a tick-implied audible survivor (Sounded=true Playing=true) instead of the old silent body",
                okOld && oldRig.R.Rng.StateHash() == hNb && Next3(oldRig.R.Rng) == nxNb0 &&
                oldPool != null && oldPool.Starts.SequenceEqual(new[] { Tb1 }) && oldPool.ExpiresAt[0] == Tb1 + 75L && oldPool.Lifetimes[0] == 75 &&
                oldPool.IsSounded(0) && oldPool.Voices[0].Playing,
                $"err={errOld} replay={PlantPool(oldRig, Tb1)}");
            oldRig.Layer.QueueFree();

            // ---------------- C. short pause after replay stays Playing/no pending -> guard blocks; later long pause releases ----------------
            var normalC = Make(assets, data, def, seed, false, true, "R49NormalC");
            ToBattle(normalC); int Tc = normalC.R.Tick; bool plant0C = normalC.R.TryPlant(0, 0, 0);
            bool capC = normalC.R.TryCaptureMidlevelSnapshot(out var snapC, out _);
            LevelRuntime.SerializeMidlevelSnapshot(snapC!);
            var readC = snapC;
            var resumedC = Make(assets, data, def, seed, true, false, "R49ResumedC");
            bool okC = resumedC.R.ReplayMidlevelSnapshot(readC!, out var errC);
            normalC.A.FoleyBank!.TryGetPool(7, out var npc); resumedC.A.FoleyBank!.TryGetPool(7, out var rpc);
            bool restoredC = okC && npc != null && rpc != null && npc.IsSounded(0) && npc.Voices[0].Playing && rpc.IsSounded(0) && rpc.Voices[0].Playing && SameType7Shape(normalC, resumedC);
            GD.Print($"FOLEYRESUMELIVE49 C REPLAY ok={okC} err={errC} restored={restoredC} normal={PlantPool(normalC, Tc)} resumed={PlantPool(resumedC, Tc)}");
            Check("C replay restores both audible voices as Sounded=true + Playing=true before the short pause", restoredC, $"err={errC} normal={PlantPool(normalC, Tc)} resumed={PlantPool(resumedC, Tc)}");

            await RealPause(200);
            bool shortN = npc!.Voices[0].Playing && !npc.IsPendingRelease(0);
            bool shortR = rpc!.Voices[0].Playing && !rpc.IsPendingRelease(0);
            GD.Print($"FOLEYRESUMELIVE49 C AFTER-SHORT200 normal={PlantPool(normalC, Tc)} resumed={PlantPool(resumedC, Tc)}");
            Check("C after a 200 ms short pause both restored voices are still really Playing and have no PendingRelease", shortN && shortR && npc.IsSounded(0) && rpc.IsSounded(0), $"normal={PlantPool(normalC, Tc)} resumed={PlantPool(resumedC, Tc)}");
            normalC.R.Step(); int Tc1 = normalC.R.Tick; bool p1nC = normalC.R.TryPlant(1, 1, 0);
            int relNC1 = AudioDirector.Instance!.LastFoleyReleasedFinished; bool startNC1 = AudioDirector.Instance!.LastFoleyStarted; bool varDrawNC1 = AudioDirector.Instance!.LastFoleyVariantDrawn; ulong hNC1 = normalC.R.Rng.StateHash(); string nxNC1 = Next3(normalC.R.Rng);
            resumedC.R.Step(); int Tc1r = resumedC.R.Tick; bool p1rC = resumedC.R.TryPlant(1, 1, 0);
            int relRC1 = AudioDirector.Instance!.LastFoleyReleasedFinished; bool startRC1 = AudioDirector.Instance!.LastFoleyStarted; bool varDrawRC1 = AudioDirector.Instance!.LastFoleyVariantDrawn; ulong hRC1 = resumedC.R.Rng.StateHash(); string nxRC1 = Next3(resumedC.R.Rng);
            GD.Print($"FOLEYRESUMELIVE49 C AFTER-SHORT-NEXT normal: tick={Tc1} plant={p1nC} released={relNC1} started={startNC1} variantDrawn={varDrawNC1} hash={hNC1} next={nxNC1} journal={Journal(normalC.A.ExportFoleyReleases())} {PlantPool(normalC, Tc1)}");
            GD.Print($"FOLEYRESUMELIVE49 C AFTER-SHORT-NEXT resumed: tick={Tc1r} plant={p1rC} released={relRC1} started={startRC1} variantDrawn={varDrawRC1} hash={hRC1} next={nxRC1} journal={Journal(resumedC.A.ExportFoleyReleases())} {PlantPool(resumedC, Tc1r)}");
            Check("C short pause still blocks both at T+1: released0, request not started, no variant draw, same RNG hash/next3, old slot0 remains tick-live/Sounded at start T and no journal",
                p1nC && p1rC && Tc1 == Tc + 1 && Tc1r == Tc1 && relNC1 == 0 && relRC1 == 0 && !startNC1 && !startRC1 && !varDrawNC1 && !varDrawRC1 &&
                hRC1 == hNC1 && nxRC1 == nxNC1 && normalC.A.ExportFoleyReleases().Count == 0 && resumedC.A.ExportFoleyReleases().Count == 0 &&
                npc.IsActive(0, Tc1) && rpc.IsActive(0, Tc1r) && npc.IsSounded(0) && rpc.IsSounded(0) && npc.Starts[0] == Tc && rpc.Starts[0] == Tc,
                $"released={relNC1}/{relRC1} started={startNC1}/{startRC1} variantDrawn={varDrawNC1}/{varDrawRC1} hash={hNC1}/{hRC1}");

            normalC.Layer.QueueFree(); resumedC.Layer.QueueFree();

            // ---------------- D. remaining life: snapshot mid-voice (tick T+25 of 75 after ~100 ms real play; r50 records measured progress) -> replay -> 650 ms pause ends tail ----------------
            var normalD = Make(assets, data, def, seed, false, true, "R49NormalD");
            ToBattle(normalD); int Td = normalD.R.Tick; bool plant0D = normalD.R.TryPlant(0, 0, 0);
            normalD.A.FoleyBank!.TryGetPool(7, out var npd);
            long tdWall0 = (long)Time.GetTicksMsec(); await WaitUntil(tdWall0, 100);
            for (var k = 0; k < 25; k++) normalD.R.Step();
            int TdMid = normalD.R.Tick; long tdElapsed = (long)Time.GetTicksMsec() - tdWall0;
            bool capD = normalD.R.TryCaptureMidlevelSnapshot(out var snapD, out var errD);
            string jsonD = LevelRuntime.SerializeMidlevelSnapshot(snapD!);
            bool parsedD = LevelRuntime.TryParseMidlevelSnapshot(jsonD, out var readD, out var parseErrD);
            var liveD = LiveOf(readD, 7, 0);
            GD.Print($"FOLEYRESUMELIVE49 D SNAP T={Td} Tmid={TdMid} wallElapsed={tdElapsed}ms plant0={plant0D} cap={capD} err={errD} parsed={parsedD} err={parseErrD} live={Live(readD?.FoleyLiveVoices ?? new())} normal={PlantPool(normalD, TdMid)}");
            Check("D mid-voice snapshot keeps remaining tick life 51 updates (ExpiresAt - tick, r57 first-voice lifetime 76) and also records measured r50 progress (0<pos<clip, len~0.755, pitch=1, playedWall~pos) with PlayingAtCapture=true",
                plant0D && TdMid == Td + 25 && capD && parsedD && readD != null && tdElapsed >= 50 &&
                liveD != null && liveD.RemainingUpdates == 51 && !liveD.Looping && liveD.PlayingAtCapture && readD.FoleyLiveVoices.Count == 1 &&
                FoleyPausePolicy.HasRecordedProgress(liveD) && liveD.PlaybackPositionSeconds > 0.02f && liveD.PlaybackPositionSeconds < 0.22f &&
                Math.Abs(liveD.StreamLengthSeconds - 0.743f) < 0.02f && Math.Abs(liveD.PitchScale - 1f) < 0.001f &&
                Math.Abs(liveD.PlayedWallSeconds - liveD.PlaybackPositionSeconds) < 0.02f && !liveD.PausedAtCapture && !liveD.PauseCandidateAtCapture &&
                readD.FoleyCapturedUnixMsec > 0 &&
                npd != null && npd.ExpiresAt[0] - TdMid == 51 && npd.Voices[0].Playing,
                $"live={Live(readD?.FoleyLiveVoices ?? new())} pos={liveD?.PlaybackPositionSeconds:F3} len={liveD?.StreamLengthSeconds:F3} pitch={liveD?.PitchScale:F3} elapsed={tdElapsed} normal={PlantPool(normalD, TdMid)}");

            var resumedD = Make(assets, data, def, seed, true, false, "R49ResumedD");
            bool okD = resumedD.R.ReplayMidlevelSnapshot(readD!, out var errReplayD);
            resumedD.A.FoleyBank!.TryGetPool(7, out var rpd);
            ulong hNd0 = normalD.R.Rng.StateHash(); ulong hRd0 = resumedD.R.Rng.StateHash(); string nxNd0 = Next3(normalD.R.Rng), nxRd0 = Next3(resumedD.R.Rng);
            double posD = rpd != null && rpd.Voices.Count > 0 ? rpd.Voices[0].GetPlaybackPosition() : -1d;
            GD.Print($"FOLEYRESUMELIVE49 D REPLAY ok={okD} err={errReplayD} hash={hRd0}/{hNd0} shape={SameType7Shape(normalD, resumedD)} resumedPos={posD:F3}s normal={PlantPool(normalD, TdMid)} resumed={PlantPool(resumedD, TdMid)}");
            Check("D replay restores the surviving audible voice (Sounded=true Playing=true) with same tick/hash/next3/shape",
                okD && hRd0 == hNd0 && nxNd0 == nxRd0 && SameType7Shape(normalD, resumedD) &&
                rpd != null && rpd.IsSounded(0) && rpd.Voices[0].Playing && PoolAlive(normalD, TdMid, 7, 0, true, true),
                $"err={errReplayD} pos={posD:F3}s replay={PlantPool(resumedD, TdMid)}");

            await RealPause(650);
            bool pendND = npd!.IsPendingRelease(0) && npd.IsSounded(0) && !npd.Voices[0].Playing;
            bool pendRD = rpd!.IsPendingRelease(0) && rpd.IsSounded(0) && !rpd.Voices[0].Playing;
            GD.Print($"FOLEYRESUMELIVE49 D AFTER-PAUSE650 normal={PlantPool(normalD, TdMid)} resumed={PlantPool(resumedD, TdMid)}");
            normalD.R.Step(); int TdNext = normalD.R.Tick; bool pD = normalD.R.TryPlant(1, 1, 0);
            int relND = AudioDirector.Instance!.LastFoleyReleasedFinished; ulong hNd1 = normalD.R.Rng.StateHash(); string nxNd1 = Next3(normalD.R.Rng); int varND = AudioDirector.Instance!.LastFoleyVariant;
            resumedD.R.Step(); int TdNextR = resumedD.R.Tick; bool pDR = resumedD.R.TryPlant(1, 1, 0);
            int relRD = AudioDirector.Instance!.LastFoleyReleasedFinished; ulong hRd1 = resumedD.R.Rng.StateHash(); string nxRd1 = Next3(resumedD.R.Rng); int varRD = AudioDirector.Instance!.LastFoleyVariant;
            GD.Print($"FOLEYRESUMELIVE49 D NEXT normal: tick={TdNext} plant={pD} released={relND} variant={varND} hash={hNd1} next={nxNd1} {PlantPool(normalD, TdNext)}");
            GD.Print($"FOLEYRESUMELIVE49 D NEXT resumed: tick={TdNextR} plant={pDR} released={relRD} variant={varRD} hash={hRd1} next={nxRd1} {PlantPool(resumedD, TdNextR)}");
            Check("D a 650 ms pause ends the remaining 500 ms tail on both sides -> both pending; next request releases1 and accepts slot0 at T+26 with same hash/next3/variant/pool",
                pendND && pendRD && pD && pDR && TdNext == TdMid + 1 && TdNextR == TdNext && relND == 1 && relRD == 1 && varND == varRD &&
                hNd1 == hRd1 && nxNd1 == nxRd1 && SameType7Shape(normalD, resumedD) &&
                PoolAlive(normalD, TdNext, 7, 0, true, true) && PoolAlive(resumedD, TdNextR, 7, 0, true, true) && npd.Starts[0] == TdNext && rpd.Starts[0] == TdNext,
                $"pendN={pendND} pendR={pendRD} released={relND}/{relRD} hash={hNd1}/{hRd1} variant={varND}/{varRD}");
            normalD.Layer.QueueFree(); resumedD.Layer.QueueFree(); normalB.Layer.QueueFree(); resumedB.Layer.QueueFree();
        }
        catch (Exception ex) { _failures++; GD.PrintErr("FOLEYRESUMELIVE49 EXCEPTION " + ex); }
        GetTree().Paused = false;
        GD.Print($"FOLEYRESUMELIVE49 SUMMARY checks={_checks} failures={_failures}");
        GetTree().Quit(_failures == 0 && _checks > 0 ? 0 : 1);
    }
}
