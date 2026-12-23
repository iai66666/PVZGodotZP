using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using System.Threading.Tasks;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.Level;
using PVZGodotZP.UI.Audio;

namespace PVZGodotZP.Dev;

/// <summary>
/// r50 / R49A-01 + R49A-02 positive probe on the real LevelRuntime + ActorSceneBridge +
/// LevelAudioBridge + AudioDirector autoload with real GetTree().Paused wall time.
/// M1: save mid-pause while the candidate is still Playing -> replay while still paused ->
///     continue the same pause -> both PendingRelease -> next plant same tokens/pool/journal.
/// M2: short real pause (still Playing), capture unpaused -> fresh replay (advances measured
///     position by real elapsed replay wall time) -> second pause ends both -> next plant parity.
/// M3: capture unpaused -> pause starts after capture -> replay finishes during that pause
///     after the tail ended -> candidate reconstructed from the pause-start position.
/// L48/L47/L49: legacy payloads without r50 progress migrate to tick-implied audible bodies
///     (self-heal on next capture) and reach the same PendingRelease/release/hash/journal.
/// CHAIN: re-capture from a live resumed runtime -> third replay keeps journal once and
///     restores the freshly started voice's measured progress as Sounded+Playing.
/// </summary>
public partial class FoleyLiveProgressR50Probe : Node2D
{
    private int _checks, _failures;
    private void Check(string name, bool ok, string detail = "")
    {
        _checks++;
        if (!ok) _failures++;
        var line = "FOLEYLIVEPROGRESS50 " + (ok ? "PASS " : "FAIL ") + name + (detail.Length > 0 ? " | " + detail : "");
        GD.Print(line);
        if (!ok) GD.PrintErr(line);
    }

    private async Task WaitUntil(long startMs, int targetMs)
    {
        while ((long)Time.GetTicksMsec() - startMs < targetMs)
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
        Index = 1, Id = "r50-foley-live-progress-probe", Area = 1, Sub = 1, Type = "adventure",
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

    private sealed class Rig
    {
        public required LevelRuntime R;
        public required ActorSceneBridge B;
        public required LevelAudioBridge A;
        public required Node2D Layer;
    }

    private Rig Make(LevelAssets assets, GameData data, LevelDefinition def, uint seed, bool defer, bool confirm, string tag)
    {
        var plan = LevelInterpreter.Interpret(def, data);
        var layer = new Node2D { Name = tag }; AddChild(layer);
        var bridge = new ActorSceneBridge(assets);
        var audio = new LevelAudioBridge(this);
        var runtime = new LevelRuntime(data, def, plan, assets, audio, bridge, layer, seed: seed, playerName: "R50Live", deferStartupAudio: defer,
            chooserProfile: new SeedChooserProfile { Level = 8, Unlocks = new[] { "PEASHOOTER", "SUNFLOWER", "WALL_NUT" } }, chooserPolicy: SeedChooserPolicyKind.UnlockCount);
        if (confirm && runtime.Phase == LevelPhase.Chooser) runtime.ConfirmChooser(new[] { "PEASHOOTER", "SUNFLOWER", "WALL_NUT" });
        return new Rig { R = runtime, B = bridge, A = audio, Layer = layer };
    }

    private static bool ToBattle(Rig x)
    {
        var guard = 0; while (x.R.Phase != LevelPhase.Battle && guard++ < 5000) x.R.Step();
        return x.R.Phase == LevelPhase.Battle;
    }

    private static string Pool(Rig x, int type, int tick)
    {
        if (x.A.FoleyBank is null || !x.A.FoleyBank.TryGetPool(type, out var p)) return "type=" + type + ":absent";
        return $"type{type} starts=[{string.Join(",", p.Starts)}] expires=[{string.Join(",", p.ExpiresAt)}] lives=[{string.Join(",", p.Lifetimes)}] loop=[{string.Join(",", p.Looping.Select(v => v ? 1 : 0))}] sounded=[{string.Join(",", p.Sounded)}] candidate=[{string.Join(",", p.PauseCandidate.Select(v => v ? 1 : 0))}] pending=[{string.Join(",", p.PendingRelease.Select(v => v ? 1 : 0))}] playing=[{string.Join(",", p.Voices.Select(v => v.Playing ? 1 : 0))}] activeAtTick={p.ActiveCount(tick)}";
    }

    private static bool SamePool(Rig a, Rig b, int type)
    {
        if (a.A.FoleyBank is null || b.A.FoleyBank is null) return false;
        if (!a.A.FoleyBank.TryGetPool(type, out var pa) || !b.A.FoleyBank.TryGetPool(type, out var pb)) return false;
        return pa.Starts.SequenceEqual(pb.Starts) && pa.ExpiresAt.SequenceEqual(pb.ExpiresAt) &&
               pa.Lifetimes.SequenceEqual(pb.Lifetimes) && pa.Looping.SequenceEqual(pb.Looping) &&
               pa.Sounded.SequenceEqual(pb.Sounded) && pa.PauseCandidate.SequenceEqual(pb.PauseCandidate) &&
               pa.PendingRelease.SequenceEqual(pb.PendingRelease) && pa.Voices.Count == pb.Voices.Count &&
               pa.Voices.Select(v => v.Playing).SequenceEqual(pb.Voices.Select(v => v.Playing));
    }

    private static string Journal(IEnumerable<FoleyReleaseEvent> j) =>
        "[" + string.Join(";", j.Select(e => $"type{e.FoleyType}:idx{e.TypeRequestIndex}:mask0x{e.SlotMask:X2}")) + "]";
    private static string Pending(IEnumerable<FoleyPendingRelease> j) =>
        "[" + string.Join(";", j.Select(e => $"type{e.FoleyType}:mask0x{e.SlotMask:X2}")) + "]";
    private static string Live(IEnumerable<FoleyLiveVoice> j) =>
        "[" + string.Join(";", j.Select(e => $"type{e.FoleyType}:slot{e.SlotIndex}:rem{e.RemainingUpdates}:loop={(e.Looping ? 1 : 0)}:playing={(e.PlayingAtCapture ? 1 : 0)}:pos={e.PlaybackPositionSeconds:F3}:len={e.StreamLengthSeconds:F3}:pitch={e.PitchScale:F3}:played={e.PlayedWallSeconds:F3}:paused={(e.PausedAtCapture ? 1 : 0)}:cand={(e.PauseCandidateAtCapture ? 1 : 0)}")) + "]";
    private static FoleyLiveVoice? LiveOf(LevelMidlevelSnapshot? s, int type, int slot) =>
        s?.FoleyLiveVoices.FirstOrDefault(v => v != null && v.FoleyType == type && v.SlotIndex == slot);

    private static string Pos(Rig x, int type)
    {
        if (x.A.FoleyBank is null || !x.A.FoleyBank.TryGetPool(type, out var p) || p.Voices.Count == 0) return "none";
        var v = p.Voices[0];
        return $"playing={(v.Playing ? 1 : 0)} pos={v.GetPlaybackPosition():F3} len={(v.Stream?.GetLength() ?? -1):F3} pitch={v.PitchScale:F4}";
    }

    private sealed class Outcome
    {
        public bool Planted; public int Released; public bool Started; public bool VariantDrawn; public int Variant;
        public ulong Hash; public string Next = ""; public string Journal = ""; public string Pool = ""; public string Pos = "";
    }

    private static Outcome StepPlant(Rig x, int row, int col, int kind)
    {
        x.R.Step();
        var ok = x.R.TryPlant(row, col, kind);
        var d = AudioDirector.Instance!;
        return new Outcome
        {
            Planted = ok, Released = d.LastFoleyReleasedFinished, Started = d.LastFoleyStarted,
            VariantDrawn = d.LastFoleyVariantDrawn, Variant = d.LastFoleyVariant,
            Hash = x.R.Rng.StateHash(), Next = Next3(x.R.Rng), Journal = Journal(x.A.ExportFoleyReleases()),
            Pool = Pool(x, 7, x.R.Tick), Pos = Pos(x, 7),
        };
    }

    private static bool SameOutcome(Outcome a, Outcome b) =>
        a.Planted == b.Planted && a.Released == b.Released && a.Started == b.Started &&
        a.VariantDrawn == b.VariantDrawn && a.Variant == b.Variant && a.Hash == b.Hash &&
        a.Next == b.Next && a.Journal == b.Journal && a.Pool == b.Pool;

    private static string OutcomeLine(Outcome o) =>
        $"planted={o.Planted} released={o.Released} started={o.Started} varDrawn={o.VariantDrawn} variant={o.Variant} hash={o.Hash} next={o.Next} journal={o.Journal} {o.Pool} {o.Pos}";

    private async Task Drop(params Rig[] rigs)
    {
        foreach (var r in rigs) r.Layer.QueueFree();
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    public override async void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        try
        {
            GD.Print($"FOLEYLIVEPROGRESS50 ENV os={OS.GetName()} display={DisplayServer.GetName()} audioDriver={AudioServer.GetDriverName()} mixRate={AudioServer.GetMixRate()} dummy={AudioServer.GetDriverName().Contains("Dummy")}");
            var assets = new LevelAssets(); var data = GameDataLoader.LoadEmbedded(); var def = Definition();
            const uint seed = 20261216u;
            // r57: PlantInitialize's generic body-rate + blink countdown draws shift the shared
            // board RNG; new pinned hash for the same seed/plant sequence (independent oracle).
            const ulong expectedHash = 12316878063788441248UL;
            const string expectedJournal = "[type7:idx1:mask0x01]";

            // ============================================================ M1: mid-pause capture of still-Playing candidate
            GD.Print("FOLEYLIVEPROGRESS50 ===== M1 mid-pause capture =====");
            var normal = Make(assets, data, def, seed, false, true, "R50M1Normal");
            bool nb = ToBattle(normal); int T = normal.R.Tick; bool p0 = normal.R.TryPlant(0, 0, 0);
            normal.A.FoleyBank!.TryGetPool(7, out var np);
            long pause1 = (long)Time.GetTicksMsec(); GetTree().Paused = true;
            await WaitUntil(pause1, 180);
            double normalPosAtCapture = np!.Voices.Count > 0 ? np.Voices[0].GetPlaybackPosition() : -1d;
            bool candidateAtCapture = np.IsPauseCandidate(0) && np.Voices[0].Playing;
            bool cap1 = normal.R.TryCaptureMidlevelSnapshot(out var snap1, out var capErr1);
            string json1 = LevelRuntime.SerializeMidlevelSnapshot(snap1!);
            bool parsed1 = LevelRuntime.TryParseMidlevelSnapshot(json1, out var read1, out var parseErr1);
            var live1 = LiveOf(read1, 7, 0);
            double tickImplied1 = live1 == null ? -1d : FoleyPausePolicy.ResumePositionSeconds(live1.StreamLengthSeconds, live1.PitchScale, live1.RemainingUpdates, false);
            GD.Print($"FOLEYLIVEPROGRESS50 M1 SNAP cap={cap1} err={capErr1} parsed={parsed1} err={parseErr1} bytes={json1.Length} normalPosAtCapture={normalPosAtCapture:F3} tickImplied={tickImplied1:F3} candAtCapture={candidateAtCapture} parsedPending={Pending(read1?.FoleyPending ?? new())} live={Live(read1?.FoleyLiveVoices ?? new())} snap=[{PlantPool(normal, T)}] {Pos(normal, 7)}");
            Check("M1 snapshot records measured progress (pos~normalPos, len~0.755, pitch~1, playedWall~pos), PausedAtCapture=true, PauseCandidateAtCapture=true, timestamp>0; tick-only implied start is stale",
                nb && p0 && cap1 && parsed1 && read1 != null && candidateAtCapture && normalPosAtCapture > 0.12 &&
                live1 != null && FoleyPausePolicy.HasRecordedProgress(live1) && live1.RemainingUpdates == 76 && live1.PlayingAtCapture &&
                live1.PausedAtCapture && live1.PauseCandidateAtCapture && read1.FoleyCapturedUnixMsec > 0 &&
                Math.Abs(live1.PlaybackPositionSeconds - normalPosAtCapture) < 0.12 &&
                live1.PlaybackPositionSeconds > 0.1f && Math.Abs(live1.StreamLengthSeconds - 0.743f) < 0.03f &&
                Math.Abs(live1.PitchScale - 1f) < 0.002f && Math.Abs(live1.PlayedWallSeconds - live1.PlaybackPositionSeconds) < 0.03f &&
                live1.PlaybackPositionSeconds - tickImplied1 > 0.1 &&
                read1.FoleyPending.Count == 0 && read1.FoleyReleases.Count == 0 && read1.FoleyLiveVoices.Count == 1,
                $"live={Live(read1?.FoleyLiveVoices ?? new())} normalPosAtCapture={normalPosAtCapture:F3} tickImplied={tickImplied1:F3}");

            var resumed = Make(assets, data, def, seed, true, false, "R50M1Resumed");
            bool ok1 = resumed.R.ReplayMidlevelSnapshot(read1!, out var err1);
            resumed.A.FoleyBank!.TryGetPool(7, out var rp);
            bool normalPlayFinish1 = np.Voices[0].Playing;
            bool resumedPlayFinish1 = rp != null && rp.Voices.Count > 0 && rp.Voices[0].Playing;
            double normalFinishPos1 = normalPlayFinish1 ? np.Voices[0].GetPlaybackPosition() : -1d;
            double resumedFinishPos1 = resumedPlayFinish1 ? rp!.Voices[0].GetPlaybackPosition() : -1d;
            double posDelta1 = normalPlayFinish1 && resumedPlayFinish1 ? Math.Abs(normalFinishPos1 - resumedFinishPos1) : 0d;
            GD.Print($"FOLEYLIVEPROGRESS50 M1 REPLAY ok={ok1} err={err1} paused={GetTree().Paused} tick={resumed.R.Tick}/{normal.R.Tick} hash={resumed.R.Rng.StateHash()}/{normal.R.Rng.StateHash()} normalPlay={normalPlayFinish1} normalPos={normalFinishPos1:F3} resumedPlay={resumedPlayFinish1} resumedPos={resumedFinishPos1:F3} posDelta={posDelta1:F3} normalPool=[{PlantPool(normal, T)}] resumedPool=[{PlantPool(resumed, T)}]");
            Check("M1 replay while still paused restores Sounded+Playing state aligned with normal (position within 0.18s when both alive) and PauseCandidate=true from the captured pause state; hash/tick equal",
                ok1 && resumed.R.Tick == normal.R.Tick && resumed.R.Rng.StateHash() == normal.R.Rng.StateHash() &&
                rp != null && rp.Voices.Count == 1 && rp.IsSounded(0) &&
                normalPlayFinish1 == resumedPlayFinish1 && posDelta1 < 0.18 &&
                rp.IsPauseCandidate(0) && np.IsPauseCandidate(0) && !rp.IsPendingRelease(0) && !np.IsPendingRelease(0),
                $"ok={ok1} err={err1} normalPlay={normalPlayFinish1} resumedPlay={resumedPlayFinish1} delta={posDelta1:F3} resumed={PlantPool(resumed, T)}");

            await WaitUntil(pause1, 970);
            bool endN1 = !np.Voices[0].Playing; bool endR1 = rp!.Voices.Count > 0 && !rp.Voices[0].Playing;
            GD.Print($"FOLEYLIVEPROGRESS50 M1 PAUSED+970 normalPlay={np.Voices[0].Playing} resumedPlay={(rp.Voices.Count > 0 && rp.Voices[0].Playing)} normal=[{PlantPool(normal, T)}] resumed=[{PlantPool(resumed, T)}]");
            GetTree().Paused = false;
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            bool pendN1 = np.IsPendingRelease(0); bool pendR1 = rp.IsPendingRelease(0);
            Check("M1 same pause: both voices ended, both resolve PendingRelease=true with Sounded=true, candidates cleared",
                endN1 && endR1 && pendN1 && pendR1 && np.IsSounded(0) && rp.IsSounded(0) && !np.IsPauseCandidate(0) && !rp.IsPauseCandidate(0),
                $"endN={endN1} endR={endR1} pendN={pendN1} pendR={pendR1} normal=[{PlantPool(normal, T)}] resumed=[{PlantPool(resumed, T)}]");

            var outN1 = StepPlant(normal, 1, 1, 0);
            var outR1 = StepPlant(resumed, 1, 1, 0);
            GD.Print("FOLEYLIVEPROGRESS50 M1 NEXT normal: " + OutcomeLine(outN1));
            GD.Print("FOLEYLIVEPROGRESS50 M1 NEXT resumed: " + OutcomeLine(outR1));
            Check("M1 next identical plant: both released1, started, drew same variant, same hash/next3/journal (idx1 mask01) and pool",
                outN1.Planted && outR1.Planted && outN1.Released == 1 && outN1.Started && outN1.VariantDrawn &&
                SameOutcome(outN1, outR1) && outN1.Hash == expectedHash && outN1.Journal == expectedJournal &&
                SamePool(normal, resumed, 7),
                $"normal={OutcomeLine(outN1)} || resumed={OutcomeLine(outR1)}");
            await Drop(normal, resumed);

            // ============================================================ M2: short pause, capture unpaused, fresh replay, second pause
            GD.Print("FOLEYLIVEPROGRESS50 ===== M2 short pause then unpaused capture =====");
            var normal2 = Make(assets, data, def, seed, false, true, "R50M2Normal");
            var resumed2 = Make(assets, data, def, seed, true, false, "R50M2Resumed");
            bool nb2 = ToBattle(normal2); int T2 = normal2.R.Tick; bool p02 = normal2.R.TryPlant(0, 0, 0);
            normal2.A.FoleyBank!.TryGetPool(7, out var np2);
            long s2 = (long)Time.GetTicksMsec();
            await WaitUntil(s2, 100);
            for (int k = 0; k < 3; k++) normal2.R.Step();
            int Tm2 = normal2.R.Tick;
            long ps2 = (long)Time.GetTicksMsec(); GetTree().Paused = true; await WaitUntil(ps2, 180); GetTree().Paused = false;
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            bool stillAfterShort = np2!.Voices[0].Playing && !np2.IsPendingRelease(0) && np2.IsSounded(0);
            double posN2 = np2.Voices[0].GetPlaybackPosition();
            bool cap2 = normal2.R.TryCaptureMidlevelSnapshot(out var snap2, out var err2);
            string json2 = LevelRuntime.SerializeMidlevelSnapshot(snap2!);
            bool parsed2 = LevelRuntime.TryParseMidlevelSnapshot(json2, out var read2, out var perr2);
            var live2 = LiveOf(read2, 7, 0);
            double tickImplied2 = live2 == null ? -1d : FoleyPausePolicy.ResumePositionSeconds(live2.StreamLengthSeconds, live2.PitchScale, live2.RemainingUpdates, false);
            GD.Print($"FOLEYLIVEPROGRESS50 M2 SNAP stillAfterShort={stillAfterShort} tick={Tm2} posN2={posN2:F3} tickImplied={tickImplied2:F3} cap={cap2} parsed={parsed2} err={perr2} live={Live(read2?.FoleyLiveVoices ?? new())} normal=[{PlantPool(normal2, Tm2)}] {Pos(normal2, 7)}");
            Check("M2 snapshot after a real short pause records the measured position (far ahead of tick-implied), rem73, PlayingAtCapture=true, PausedAtCapture=false, PauseCandidateAtCapture=false",
                nb2 && p02 && stillAfterShort && cap2 && parsed2 && read2 != null && live2 != null &&
                live2.RemainingUpdates == 73 && live2.PlayingAtCapture && !live2.PausedAtCapture && !live2.PauseCandidateAtCapture &&
                FoleyPausePolicy.HasRecordedProgress(live2) && Math.Abs(live2.PlaybackPositionSeconds - posN2) < 0.10 &&
                live2.PlaybackPositionSeconds > 0.22f && live2.PlaybackPositionSeconds - tickImplied2 > 0.15 &&
                read2.FoleyCapturedUnixMsec > 0,
                $"posN2={posN2:F3} tickImplied={tickImplied2:F3} live={Live(read2?.FoleyLiveVoices ?? new())}");

            long replayT0 = (long)Time.GetTicksMsec();
            bool ok2 = resumed2.R.ReplayMidlevelSnapshot(read2!, out var errR2);
            long replayMs2 = (long)Time.GetTicksMsec() - replayT0;
            resumed2.A.FoleyBank!.TryGetPool(7, out var rp2);
            bool normalPlayFinish2 = np2.Voices[0].Playing;
            bool resumedPlayFinish2 = rp2 != null && rp2.Voices.Count > 0 && rp2.Voices[0].Playing;
            double normalFinishPos2 = normalPlayFinish2 ? np2.Voices[0].GetPlaybackPosition() : -1d;
            double resumedFinishPos2 = resumedPlayFinish2 ? rp2!.Voices[0].GetPlaybackPosition() : -1d;
            double posDelta2 = normalPlayFinish2 && resumedPlayFinish2 ? Math.Abs(normalFinishPos2 - resumedFinishPos2) : 0d;
            string poolAfterReplayN2 = PlantPool(normal2, Tm2); string poolAfterReplayR2 = PlantPool(resumed2, Tm2);
            // r50: pause immediately after reading the replay alignment; let AudioDirector observe the
            // paused boundary before any logging so the real audio clock is not shifted by probe output.
            long ps2b = (long)Time.GetTicksMsec(); GetTree().Paused = true;
            await WaitUntil(ps2b, 12);
            GD.Print($"FOLEYLIVEPROGRESS50 M2 REPLAY ok={ok2} err={errR2} replayMs={replayMs2} tick={resumed2.R.Tick}/{normal2.R.Tick} hash={resumed2.R.Rng.StateHash()}/{normal2.R.Rng.StateHash()} normalPlay={normalPlayFinish2} normalPos={normalFinishPos2:F3} resumedPlay={resumedPlayFinish2} resumedPos={resumedFinishPos2:F3} posDelta={posDelta2:F3} normal=[{poolAfterReplayN2}] resumed=[{poolAfterReplayR2}]");
            Check("M2 replay restores hash/tick, Sounded=true, Playing state aligned with normal (actual position advanced by replay wall time, delta<0.18 when both alive)",
                ok2 && resumed2.R.Tick == normal2.R.Tick && resumed2.R.Rng.StateHash() == normal2.R.Rng.StateHash() &&
                rp2 != null && rp2.Voices.Count == 1 && rp2.IsSounded(0) &&
                normalPlayFinish2 == resumedPlayFinish2 && posDelta2 < 0.18,
                $"ok={ok2} err={errR2} replayMs={replayMs2} normalPlay={normalPlayFinish2} resumedPlay={resumedPlayFinish2} delta={posDelta2:F3} normalPos={normalFinishPos2:F3} resumedPos={resumedFinishPos2:F3}");
            // r16: ReplayMidlevelSnapshot can now return in ~3 ms (historical passing logs ~270 ms).
            // The 0.755 s plant voice restored at the captured measured position (~0.282 s) needs its
            // remaining real audio time (~0.47 s) to end during this pause; a fixed 300 ms wait only
            // sufficed while replay itself consumed >~170 ms of wall time. Wait for the two real
            // voices to finish, bounded by slightly more than one clip length (a wrongly frozen voice
            // still fails this check / the following pending-release assertions).
            while ((np2.Voices[0].Playing || rp2!.Voices[0].Playing) &&
                   (long)Time.GetTicksMsec() - ps2b < 1200)
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            bool nEnd2 = !np2.Voices[0].Playing; bool rEnd2 = !(rp2!.Voices[0].Playing);
            bool candN2 = np2.IsPauseCandidate(0); bool candR2 = rp2.IsPauseCandidate(0);
            GetTree().Paused = false; await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            bool pendN2 = np2.IsPendingRelease(0); bool pendR2 = rp2.IsPendingRelease(0);
            GD.Print($"FOLEYLIVEPROGRESS50 M2 AFTER-SECOND-PAUSE nEnd={nEnd2} rEnd={rEnd2} candN={candN2} candR={candR2} pendN={pendN2} pendR={pendR2} normal=[{PlantPool(normal2, Tm2)}] resumed=[{PlantPool(resumed2, Tm2)}]");
            Check("M2 second 300ms pause: both voices ended, same candidate at pause start and same PendingRelease at unpause (no normal-ended/resumed-still-playing split)",
                nEnd2 && rEnd2 && candN2 == candR2 && pendN2 == pendR2 && np2.IsSounded(0) && rp2.IsSounded(0),
                $"endN={nEnd2} endR={rEnd2} candN={candN2} candR={candR2} pendN={pendN2} pendR={pendR2}");

            var outN2 = StepPlant(normal2, 1, 1, 0);
            var outR2 = StepPlant(resumed2, 1, 1, 0);
            GD.Print("FOLEYLIVEPROGRESS50 M2 NEXT normal: " + OutcomeLine(outN2));
            GD.Print("FOLEYLIVEPROGRESS50 M2 NEXT resumed: " + OutcomeLine(outR2));
            Check("M2 next identical plant: same hash/next3/released/started/variantDrawn/variant/journal and pool shape; under probe timing both PendingRelease then accepted slot0 at T+1",
                outN2.Planted && outR2.Planted && SameOutcome(outN2, outR2) && SamePool(normal2, resumed2, 7) &&
                pendN2 && pendR2 && outN2.Released == 1 && outN2.Started && outN2.VariantDrawn &&
                outN2.Journal == expectedJournal && outN2.Hash == expectedHash,
                $"pendN={pendN2} pendR={pendR2} normal={OutcomeLine(outN2)} || resumed={OutcomeLine(outR2)}");

            // ---- CHAIN: re-capture from the resumed runtime right after the accepted plant -> third replay
            bool capAgain = resumed2.R.TryCaptureMidlevelSnapshot(out var snapAgain, out var errAgain);
            string jsonAgain = LevelRuntime.SerializeMidlevelSnapshot(snapAgain!);
            bool parsedAgain = LevelRuntime.TryParseMidlevelSnapshot(jsonAgain, out var readAgain, out var perrAgain);
            var liveAgain = LiveOf(readAgain, 7, 0);
            var third = Make(assets, data, def, seed, true, false, "R50ChainThird");
            string errThird = string.Empty;
            bool okAgain = capAgain && parsedAgain && third.R.ReplayMidlevelSnapshot(readAgain!, out errThird);
            third.A.FoleyBank!.TryGetPool(7, out var tp);
            double thirdPos = tp != null && tp.Voices.Count > 0 && tp.Voices[0].Playing ? tp.Voices[0].GetPlaybackPosition() : -1d;
            GD.Print($"FOLEYLIVEPROGRESS50 CHAIN cap={capAgain} err={errAgain} parsed={parsedAgain} err={perrAgain} ok={okAgain} err={errThird} hash={third.R.Rng.StateHash()}/{normal2.R.Rng.StateHash()} live={Live(readAgain?.FoleyLiveVoices ?? new())} third=[{PlantPool(third, third.R.Tick)}] thirdPos={thirdPos:F3}");
            Check("CHAIN re-capture from live resumed runtime records measured r50 progress + journal exactly once; third replay keeps same hash/pool shape and restores a fresh Sounded+Playing voice with the journal not duplicated",
                capAgain && parsedAgain && okAgain && third.R.Rng.StateHash() == normal2.R.Rng.StateHash() && SamePool(normal2, third, 7) &&
                liveAgain != null && FoleyPausePolicy.HasRecordedProgress(liveAgain) && liveAgain.RemainingUpdates == 75 && liveAgain.PlayingAtCapture &&
                readAgain!.FoleyCapturedUnixMsec > 0 && Journal(readAgain.FoleyReleases) == expectedJournal && Journal(third.A.ExportFoleyReleases()) == expectedJournal &&
                tp != null && tp.Voices.Count == 1 && tp.IsSounded(0) && tp.Voices[0].Playing,
                $"ok={okAgain} err={errThird} live={Live(readAgain?.FoleyLiveVoices ?? new())} third={PlantPool(third, third.R.Tick)}");
            await Drop(normal2, resumed2, third);

            // ============================================================ M3: capture unpaused, pause starts after capture, replay finishes during it after tail ended
            GD.Print("FOLEYLIVEPROGRESS50 ===== M3 pause begins after unpaused capture =====");
            var normal3 = Make(assets, data, def, seed, false, true, "R50M3Normal");
            var resumed3 = Make(assets, data, def, seed, true, false, "R50M3Resumed");
            bool nb3 = ToBattle(normal3); int T3 = normal3.R.Tick; bool p03 = normal3.R.TryPlant(0, 0, 0);
            normal3.A.FoleyBank!.TryGetPool(7, out var np3);
            double posN3 = np3!.Voices[0].GetPlaybackPosition();
            bool cap3 = normal3.R.TryCaptureMidlevelSnapshot(out var snap3, out var err3);
            string json3 = LevelRuntime.SerializeMidlevelSnapshot(snap3!);
            bool parsed3 = LevelRuntime.TryParseMidlevelSnapshot(json3, out var read3, out var perr3);
            var live3 = LiveOf(read3, 7, 0);
            long ps3 = (long)Time.GetTicksMsec(); GetTree().Paused = true;
            await WaitUntil(ps3, 900);
            bool normalPlayMid3 = np3.Voices[0].Playing;
            bool normalCandMid3 = np3.IsPauseCandidate(0);
            bool ok3 = resumed3.R.ReplayMidlevelSnapshot(read3!, out var errR3);
            resumed3.A.FoleyBank!.TryGetPool(7, out var rp3);
            GD.Print($"FOLEYLIVEPROGRESS50 M3 REPLAY ok={ok3} err={errR3} waited={(long)Time.GetTicksMsec() - ps3}ms posN3={posN3:F3} normalPlayMid={normalPlayMid3} normalCandMid={normalCandMid3} normal=[{PlantPool(normal3, T3)}] resumed=[{PlantPool(resumed3, T3)}] live={Live(read3?.FoleyLiveVoices ?? new())}");
            Check("M3 snapshot captured unpaused (PausedAtCapture=false, PauseCandidateAtCapture=false, measured pos); replay while paused after the tail already ended restores Sounded=true !Playing and PauseCandidate=true reconstructed from where the voice was when the later pause began",
                nb3 && p03 && cap3 && parsed3 && read3 != null && live3 != null && live3.PlayingAtCapture && !live3.PausedAtCapture && !live3.PauseCandidateAtCapture &&
                FoleyPausePolicy.HasRecordedProgress(live3) && !normalPlayMid3 && normalCandMid3 && ok3 &&
                rp3 != null && rp3.Voices.Count == 1 && rp3.IsSounded(0) && !rp3.Voices[0].Playing && rp3.IsPauseCandidate(0) &&
                rp3.Starts.SequenceEqual(new[] { T3 }) && rp3.ActiveCount(T3) == 1 && resumed3.R.Rng.StateHash() == normal3.R.Rng.StateHash(),
                $"ok={ok3} err={errR3} normalPlayMid={normalPlayMid3} normalCandMid={normalCandMid3} resumed=[{PlantPool(resumed3, T3)}]");
            GetTree().Paused = false; await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            bool pendN3 = np3.IsPendingRelease(0); bool pendR3 = rp3!.IsPendingRelease(0);
            Outcome outN3, outR3;
            outN3 = StepPlant(normal3, 1, 1, 0);
            outR3 = StepPlant(resumed3, 1, 1, 0);
            GD.Print("FOLEYLIVEPROGRESS50 M3 NEXT normal: " + OutcomeLine(outN3));
            GD.Print("FOLEYLIVEPROGRESS50 M3 NEXT resumed: " + OutcomeLine(outR3));
            Check("M3 unpause: both PendingRelease=true; next plant same hash/next3/released1/started/variant/journal/pool",
                pendN3 && pendR3 && outN3.Planted && outR3.Planted && SameOutcome(outN3, outR3) && SamePool(normal3, resumed3, 7) &&
                outN3.Released == 1 && outN3.Started && outN3.VariantDrawn && outN3.Journal == expectedJournal,
                $"pendN={pendN3} pendR={pendR3} normal={OutcomeLine(outN3)} || resumed={OutcomeLine(outR3)}");
            await Drop(normal3, resumed3);

            // ============================================================ Legacy snapshots: old r48 synthetic / genuine r48 / r47
            GD.Print("FOLEYLIVEPROGRESS50 ===== legacy r48/r47 migration + self-heal =====");
            var normal4 = Make(assets, data, def, seed, false, true, "R50LegacyNormal");
            bool nb4 = ToBattle(normal4); int T4 = normal4.R.Tick; bool p04 = normal4.R.TryPlant(0, 0, 0);
            normal4.A.FoleyBank!.TryGetPool(7, out var np4);
            bool cap4 = normal4.R.TryCaptureMidlevelSnapshot(out var snap4, out var err4);
            string json4 = LevelRuntime.SerializeMidlevelSnapshot(snap4!);
            var node4 = JsonNode.Parse(json4)!.AsObject();
            // synthetic old r48 exactly like critic R49A-02: only FoleyLiveVoices removed (timestamp remains)
            var nSyn = node4.DeepClone().AsObject(); nSyn.Remove("FoleyLiveVoices"); string syn48 = nSyn.ToJsonString();
            // genuine r48: no live list and no r50 timestamp
            var nReal = node4.DeepClone().AsObject(); nReal.Remove("FoleyLiveVoices"); nReal.Remove("FoleyCapturedUnixMsec"); string real48 = nReal.ToJsonString();
            // genuine r47: no Foley fields at all
            var n47 = node4.DeepClone().AsObject(); n47.Remove("FoleyLiveVoices"); n47.Remove("FoleyReleases"); n47.Remove("FoleyPending"); n47.Remove("FoleyCapturedUnixMsec"); string real47 = n47.ToJsonString();
            bool synParsed = LevelRuntime.TryParseMidlevelSnapshot(syn48, out var synRead, out var synErr);
            bool realParsed = LevelRuntime.TryParseMidlevelSnapshot(real48, out var realRead, out var realErr);
            bool r47Parsed = LevelRuntime.TryParseMidlevelSnapshot(real47, out var r47Read, out var r47Err);
            GD.Print($"FOLEYLIVEPROGRESS50 LEGACY SNAP cap={cap4} normalBytes={json4.Length} synParsed={synParsed} err={synErr} live={synRead?.FoleyLiveVoices.Count} realParsed={realParsed} err={realErr} live={realRead?.FoleyLiveVoices.Count} r47Parsed={r47Parsed} err={r47Err} live={r47Read?.FoleyLiveVoices.Count} normal=[{PlantPool(normal4, T4)}] {Pos(normal4, 7)}");
            Check("legacy payloads (synthetic r48 with live list removed, genuine r48, r47 without any Foley fields) all parse without error and normal is captured at tick1",
                nb4 && p04 && cap4 && synParsed && realParsed && r47Parsed && synRead != null && realRead != null && r47Read != null &&
                synRead.FoleyLiveVoices.Count == 0 && realRead.FoleyLiveVoices.Count == 0 && r47Read.FoleyLiveVoices.Count == 0 &&
                synRead.FoleyCapturedUnixMsec > 0 && realRead.FoleyCapturedUnixMsec == 0 && r47Read.FoleyCapturedUnixMsec == 0,
                $"syn48={syn48.Length} real48={real48.Length} r47={real47.Length}");

            // Pause normal immediately after capture (it is Playing at pause start -> candidate true), then replay old payloads during the same pause.
            long pause4 = (long)Time.GetTicksMsec(); GetTree().Paused = true;
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            var oldSyn = Make(assets, data, def, seed, true, false, "R50OldSyn48");
            bool okSyn = oldSyn.R.ReplayMidlevelSnapshot(synRead!, out var errSyn);
            oldSyn.A.FoleyBank!.TryGetPool(7, out var sp);
            GD.Print($"FOLEYLIVEPROGRESS50 LEGACY SYN48 ok={okSyn} err={errSyn} pool=[{PlantPool(oldSyn, T4)}] {Pos(oldSyn, 7)}");
            // r16: a fast replay returns with the migrated audible body just started (actual position
            // ~0.008 s). Let the real audio clock run 120 ms during the pause so the next capture's
            // measured-progress self-heal is legitimately >0.05 s; the voice is still alive
            // (~0.12 s of its 0.755 s clip), so this changes only the probe wait, not any expectation.
            long healWait0 = (long)Time.GetTicksMsec();
            await WaitUntil(healWait0, 120);
            bool synAudible = okSyn && sp != null && sp.IsSounded(0) && sp.Voices[0].Playing && sp.IsPauseCandidate(0) &&
                              sp.Starts.SequenceEqual(new[] { T4 }) && sp.ExpiresAt[0] == T4 + 76L && sp.Lifetimes[0] == 76 && oldSyn.R.Rng.StateHash() == normal4.R.Rng.StateHash();
            Check("synthetic r48 (FoleyLiveVoices deleted, timestamp kept) migrates its tick-live replay slot to a tick-implied audible body advanced by elapsed: Sounded=true, Playing=true, PauseCandidate=true, same tick schedule/hash",
                synAudible, $"err={errSyn} pool=[{PlantPool(oldSyn, T4)}] {Pos(oldSyn, 7)}");

            bool healCap = oldSyn.R.TryCaptureMidlevelSnapshot(out var healSnap, out var healErr);
            var healLive = LiveOf(healSnap, 7, 0);
            GD.Print($"FOLEYLIVEPROGRESS50 LEGACY SELFHEAL cap={healCap} err={healErr} live={Live(healSnap?.FoleyLiveVoices ?? new())} timestamp={healSnap?.FoleyCapturedUnixMsec} pending={Pending(healSnap?.FoleyPending ?? new())}");
            Check("legacy migration self-heals on the next capture: live record now carries measured r50 progress, PausedAtCapture=true, PauseCandidateAtCapture=true, timestamp>0",
                healCap && healLive != null && FoleyPausePolicy.HasRecordedProgress(healLive) && healLive.PausedAtCapture && healLive.PauseCandidateAtCapture &&
                healLive.PlayingAtCapture && healLive.PlaybackPositionSeconds > 0.05f && (healSnap?.FoleyCapturedUnixMsec ?? 0) > 0,
                $"live={Live(healSnap?.FoleyLiveVoices ?? new())}");

            var oldReal = Make(assets, data, def, seed, true, false, "R50OldReal48");
            bool okReal = oldReal.R.ReplayMidlevelSnapshot(realRead!, out var errReal);
            oldReal.A.FoleyBank!.TryGetPool(7, out var rpReal);
            var old47 = Make(assets, data, def, seed, true, false, "R50Old47");
            bool ok47 = old47.R.ReplayMidlevelSnapshot(r47Read!, out var err47);
            old47.A.FoleyBank!.TryGetPool(7, out var rp47);
            GD.Print($"FOLEYLIVEPROGRESS50 LEGACY REAL48 ok={okReal} err={errReal} pool=[{PlantPool(oldReal, T4)}] {Pos(oldReal, 7)}");
            GD.Print($"FOLEYLIVEPROGRESS50 LEGACY R47 ok={ok47} err={err47} pool=[{PlantPool(old47, T4)}] {Pos(old47, 7)}");
            Check("genuine r48 and r47 payloads (no timestamp) migrate to audible bodies from the tick-implied position: Sounded=true, Playing=true, PauseCandidate=true, same tick schedule/hash",
                okReal && ok47 && rpReal != null && rp47 != null &&
                rpReal.IsSounded(0) && rpReal.Voices[0].Playing && rpReal.IsPauseCandidate(0) &&
                rp47.IsSounded(0) && rp47.Voices[0].Playing && rp47.IsPauseCandidate(0) &&
                rpReal.Starts.SequenceEqual(new[] { T4 }) && rp47.Starts.SequenceEqual(new[] { T4 }) &&
                oldReal.R.Rng.StateHash() == normal4.R.Rng.StateHash() && old47.R.Rng.StateHash() == normal4.R.Rng.StateHash(),
                $"real48={PlantPool(oldReal, T4)} r47={PlantPool(old47, T4)}");

            await WaitUntil(pause4, 2300);
            bool allDead4 = !np4!.Voices[0].Playing && !sp!.Voices[0].Playing && !rpReal!.Voices[0].Playing && !rp47!.Voices[0].Playing;
            GetTree().Paused = false; await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            bool pN4 = np4.IsPendingRelease(0); bool pSyn4 = sp.IsPendingRelease(0); bool pReal4 = rpReal.IsPendingRelease(0); bool p474 = rp47.IsPendingRelease(0);
            GD.Print($"FOLEYLIVEPROGRESS50 LEGACY AFTER-PAUSE allDead={allDead4} pending normal/syn48/real48/r47={pN4}/{pSyn4}/{pReal4}/{p474}");
            Check("after the long pause (>=1500ms) normal and all three migrated legacy runtimes are PendingRelease (no silent-survivor loss)",
                allDead4 && pN4 && pSyn4 && pReal4 && p474 && np4.IsSounded(0) && sp.IsSounded(0) && rpReal.IsSounded(0) && rp47.IsSounded(0),
                $"pending={pN4}/{pSyn4}/{pReal4}/{p474}");

            var outN4 = StepPlant(normal4, 1, 1, 0);
            var outSyn4 = StepPlant(oldSyn, 1, 1, 0);
            var outReal4 = StepPlant(oldReal, 1, 1, 0);
            var out474 = StepPlant(old47, 1, 1, 0);
            GD.Print("FOLEYLIVEPROGRESS50 LEGACY NEXT normal: " + OutcomeLine(outN4));
            GD.Print("FOLEYLIVEPROGRESS50 LEGACY NEXT syn48: " + OutcomeLine(outSyn4));
            GD.Print("FOLEYLIVEPROGRESS50 LEGACY NEXT real48: " + OutcomeLine(outReal4));
            GD.Print("FOLEYLIVEPROGRESS50 LEGACY NEXT r47: " + OutcomeLine(out474));
            Check("legacy r48/r47 next identical plant matches normal: released1/started/variantDrawn/variant, same hash/next3/journal and pool (no reproducible divergence)",
                outN4.Planted && outSyn4.Planted && outReal4.Planted && out474.Planted &&
                SameOutcome(outN4, outSyn4) && SameOutcome(outN4, outReal4) && SameOutcome(outN4, out474) &&
                outN4.Released == 1 && outN4.Started && outN4.VariantDrawn && outN4.Journal == expectedJournal &&
                SamePool(normal4, oldSyn, 7) && SamePool(normal4, oldReal, 7) && SamePool(normal4, old47, 7),
                $"normal={OutcomeLine(outN4)} || syn={OutcomeLine(outSyn4)} || real={OutcomeLine(outReal4)} || r47={OutcomeLine(out474)}");
            await Drop(normal4, oldSyn, oldReal, old47);

            // ============================================================ legacy r49-shaped rows (live records without r50 progress fields)
            GD.Print("FOLEYLIVEPROGRESS50 ===== legacy r49 live rows without progress =====");
            var normal5 = Make(assets, data, def, seed, false, true, "R50R49Normal");
            bool nb5 = ToBattle(normal5); int T5 = normal5.R.Tick; bool p05 = normal5.R.TryPlant(0, 0, 0);
            normal5.A.FoleyBank!.TryGetPool(7, out var np5);
            bool cap5 = normal5.R.TryCaptureMidlevelSnapshot(out var snap5, out var err5);
            string json5 = LevelRuntime.SerializeMidlevelSnapshot(snap5!);
            var node5 = JsonNode.Parse(json5)!.AsObject();
            node5.Remove("FoleyCapturedUnixMsec");
            if (node5["FoleyLiveVoices"] is JsonArray liveArr5)
            {
                foreach (var item in liveArr5)
                {
                    if (item is JsonObject row)
                    {
                        foreach (var key in new[] { "PlaybackPositionSeconds", "StreamLengthSeconds", "PitchScale", "PlayedWallSeconds", "PausedAtCapture", "PauseCandidateAtCapture" })
                            row.Remove(key);
                    }
                }
            }
            string old49 = node5.ToJsonString();
            bool parsed49 = LevelRuntime.TryParseMidlevelSnapshot(old49, out var read49, out var err49);
            var live49 = LiveOf(read49, 7, 0);
            GD.Print($"FOLEYLIVEPROGRESS50 R49 SNAP parsed={parsed49} err={err49} live={Live(read49?.FoleyLiveVoices ?? new())} timestamp={read49?.FoleyCapturedUnixMsec} normal=[{PlantPool(normal5, T5)}] {Pos(normal5, 7)}");
            Check("r49-shaped legacy JSON (live record without r50 progress fields, timestamp removed) parses with one live row flagged HasRecordedProgress=false and PlayingAtCapture=true",
                nb5 && p05 && cap5 && parsed49 && read49 != null && live49 != null && !FoleyPausePolicy.HasRecordedProgress(live49) &&
                live49.RemainingUpdates == 76 && live49.PlayingAtCapture && !live49.PausedAtCapture && !live49.PauseCandidateAtCapture &&
                read49.FoleyCapturedUnixMsec == 0,
                $"live={Live(read49?.FoleyLiveVoices ?? new())}");
            long pause5 = (long)Time.GetTicksMsec(); GetTree().Paused = true;
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            var r49rig = Make(assets, data, def, seed, true, false, "R50R49Rig");
            bool ok49 = r49rig.R.ReplayMidlevelSnapshot(read49!, out var errR49);
            r49rig.A.FoleyBank!.TryGetPool(7, out var rp49);
            GD.Print($"FOLEYLIVEPROGRESS50 R49 REPLAY ok={ok49} err={errR49} pool=[{PlantPool(r49rig, T5)}] {Pos(r49rig, 7)}");
            Check("r49 legacy rows replay while paused: Sounded=true Playing=true from the tick-implied position and PauseCandidate=true (legacy real-state fallback)",
                ok49 && rp49 != null && rp49.IsSounded(0) && rp49.Voices[0].Playing && rp49.IsPauseCandidate(0) && r49rig.R.Rng.StateHash() == normal5.R.Rng.StateHash(),
                $"err={errR49} pool=[{PlantPool(r49rig, T5)}] {Pos(r49rig, 7)}");
            await WaitUntil(pause5, 1500);
            bool dead59 = !np5!.Voices[0].Playing && !rp49!.Voices[0].Playing;
            GetTree().Paused = false; await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            bool pendN5 = np5.IsPendingRelease(0); bool pendR49 = rp49.IsPendingRelease(0);
            var outN5 = StepPlant(normal5, 1, 1, 0);
            var out495 = StepPlant(r49rig, 1, 1, 0);
            GD.Print("FOLEYLIVEPROGRESS50 R49 NEXT normal: " + OutcomeLine(outN5));
            GD.Print("FOLEYLIVEPROGRESS50 R49 NEXT r49: " + OutcomeLine(out495));
            Check("r49 legacy next plant matches normal after the same pause: both pending, released1/started/variant same hash/next3/journal/pool",
                dead59 && pendN5 && pendR49 && outN5.Planted && out495.Planted && SameOutcome(outN5, out495) && SamePool(normal5, r49rig, 7) &&
                outN5.Released == 1 && outN5.Started && outN5.VariantDrawn && outN5.Journal == expectedJournal,
                $"pending={pendN5}/{pendR49} normal={OutcomeLine(outN5)} || r49={OutcomeLine(out495)}");
            await Drop(normal5, r49rig);
        }
        catch (Exception ex)
        {
            _failures++;
            GD.PrintErr("FOLEYLIVEPROGRESS50 EXCEPTION " + ex);
        }
        GetTree().Paused = false;
        GD.Print($"FOLEYLIVEPROGRESS50 SUMMARY checks={_checks} failures={_failures}");
        GetTree().Quit(_failures == 0 && _checks > 0 ? 0 : 1);
    }

    private static string PlantPool(Rig x, int tick) => Pool(x, 7, tick);
}
