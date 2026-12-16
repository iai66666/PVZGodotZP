using System;
using System.Collections.Generic;
using System.IO;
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
/// r51 / R50A-01 + R50A-02 end-to-end probe. Run it as TWO independent Godot processes:
///   PVZ_R51_PHASE=save : tick1 plant, pause, wait 180 ms, capture + serialize a mid-pause
///                        live-candidate snapshot (FoleyPending empty, PausedAtCapture=true).
///   PVZ_R51_PHASE=load : reload that JSON in a new process; (A) production TryRestorePendingResume
///                        order (Replay while unpaused, then pause the resume prompt), (B) replay
///                        directly while paused, (C) same-seed normal control with a real 1100 ms
///                        pause, then the next same-type plant parity and the legacy r48
///                        FoleyPending ghost-play boundary (R50A-02).
/// Both phases drive the real LevelRuntime + ActorSceneBridge + LevelAudioBridge + AudioDirector
/// autoload with real GetTree().Paused wall time. PVZ_R51_SNAPSHOT optionally overrides the
/// handoff path (default: TEMP/pvz_foley_reload_r51_snapshot.json).
/// </summary>
public partial class FoleyReloadR51Probe : Node2D
{
    private const string Tag = "FOLEYRELOAD51";
    // r57: PlantInitialize's generic body-rate + blink countdown draws shift the shared board
    // RNG stream for this seed/plant sequence; pins updated from the independent oracle order.
    private const ulong ExpectedHash = 12316878063788441248UL;
    private const string ExpectedNext = "359710020,3919789217,2637941728";

    private int _checks, _failures;

    private void Check(string name, bool ok, string detail = "")
    {
        _checks++;
        if (!ok) _failures++;
        var line = Tag + " " + (ok ? "PASS " : "FAIL ") + name + (detail.Length > 0 ? " | " + detail : "");
        GD.Print(line);
        if (!ok) GD.PrintErr(line);
    }

    private async Task WaitUntil(long startMs, int targetMs)
    {
        while ((long)Time.GetTicksMsec() - startMs < targetMs)
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    private async Task Frame() => await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);

    private static LevelDefinition Definition() => new()
    {
        SchemaVersion = LevelDefinition.CurrentSchemaVersion,
        Index = 1, Id = "r51-foley-reload-probe", Area = 1, Sub = 1, Type = "adventure",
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
        public required LevelAudioBridge A;
        public required Node2D Layer;
    }

    private Rig Make(LevelAssets assets, GameData data, LevelDefinition def, uint seed, bool defer, bool confirm, string tag)
    {
        var plan = LevelInterpreter.Interpret(def, data);
        var layer = new Node2D { Name = tag };
        AddChild(layer);
        var bridge = new ActorSceneBridge(assets);
        var audio = new LevelAudioBridge(this);
        var runtime = new LevelRuntime(data, def, plan, assets, audio, bridge, layer, seed: seed, playerName: "Reload51", deferStartupAudio: defer,
            chooserProfile: new SeedChooserProfile { Level = 8, Unlocks = new[] { "PEASHOOTER", "SUNFLOWER", "WALL_NUT" } },
            chooserPolicy: SeedChooserPolicyKind.UnlockCount);
        if (confirm && runtime.Phase == LevelPhase.Chooser)
            runtime.ConfirmChooser(new[] { "PEASHOOTER", "SUNFLOWER", "WALL_NUT" });
        return new Rig { R = runtime, A = audio, Layer = layer };
    }

    private static bool ToBattle(Rig x)
    {
        var guard = 0;
        while (x.R.Phase != LevelPhase.Battle && guard++ < 5000) x.R.Step();
        return x.R.Phase == LevelPhase.Battle;
    }

    private static string PoolShape(Rig x)
    {
        if (x.A.FoleyBank == null || !x.A.FoleyBank.TryGetPool(7, out var p)) return "absent";
        var v = p.Voices.Count > 0 ? p.Voices[0] : null;
        return $"starts=[{string.Join(",", p.Starts)}] exps=[{string.Join(",", p.ExpiresAt)}] sounded=[{string.Join(",", p.Sounded)}] candidate=[{string.Join(",", p.PauseCandidate.Select(b => b ? 1 : 0))}] pending=[{string.Join(",", p.PendingRelease.Select(b => b ? 1 : 0))}] playing={(v != null && v.Playing ? 1 : 0)}";
    }

    private static string Pool(Rig x)
    {
        if (x.A.FoleyBank == null || !x.A.FoleyBank.TryGetPool(7, out var p)) return "absent";
        var v = p.Voices.Count > 0 ? p.Voices[0] : null;
        var pos = v != null ? v.GetPlaybackPosition() : -1d;
        return PoolShape(x) + $" pos={pos:F3}";
    }

    private static string Next3(Mt19937 rng)
    {
        var c = rng.Clone();
        return string.Join(",", Enumerable.Range(0, 3).Select(_ => c.NextUInt32().ToString()));
    }

    private static string Journal(IEnumerable<FoleyReleaseEvent> j) =>
        "[" + string.Join(";", j.Select(e => $"type{e.FoleyType}:idx{e.TypeRequestIndex}:mask0x{e.SlotMask:X2}")) + "]";

    private sealed class Outcome
    {
        public bool Planted;
        public int Tick;
        public int Released;
        public bool Started;
        public bool VariantDrawn;
        public int Variant;
        public ulong Hash;
        public string Next = "";
        public string Journal = "";
        public string Shape = "";
        public string Pool = "";
    }

    private static Outcome StepPlant(Rig x, int kind, int row, int col)
    {
        x.R.Step();
        var ok = x.R.TryPlant(row, col, kind);
        var d = AudioDirector.Instance!;
        return new Outcome
        {
            Planted = ok, Tick = x.R.Tick, Released = d.LastFoleyReleasedFinished, Started = d.LastFoleyStarted,
            VariantDrawn = d.LastFoleyVariantDrawn, Variant = d.LastFoleyVariant,
            Hash = x.R.Rng.StateHash(), Next = Next3(x.R.Rng), Journal = Journal(x.A.ExportFoleyReleases()),
            Shape = PoolShape(x), Pool = Pool(x),
        };
    }

    private static string OutcomeLine(Outcome o) =>
        $"planted={o.Planted} tick={o.Tick} released={o.Released} started={o.Started} variantDrawn={o.VariantDrawn} variant={o.Variant} hash={o.Hash} next={o.Next} journal={o.Journal} [{o.Pool}]";

    private static bool SameOutcome(Outcome a, Outcome b) =>
        a.Planted == b.Planted && a.Tick == b.Tick && a.Released == b.Released && a.Started == b.Started &&
        a.VariantDrawn == b.VariantDrawn && a.Variant == b.Variant && a.Hash == b.Hash && a.Next == b.Next &&
        a.Journal == b.Journal && a.Shape == b.Shape;

    private static bool IsExpectedPlantParity(Outcome o) =>
        o.Planted && o.Released == 1 && o.Started && o.VariantDrawn && o.Variant == 1 && o.Hash == ExpectedHash &&
        o.Next == ExpectedNext && o.Journal == "[type7:idx1:mask0x01]" &&
        o.Shape == "starts=[2] exps=[77] sounded=[True] candidate=[0] pending=[0] playing=1";

    private async Task Drop(params Rig[] rigs)
    {
        foreach (var r in rigs) r.Layer.QueueFree();
        await Frame();
    }

    private static string SnapshotPath()
    {
        var overridden = System.Environment.GetEnvironmentVariable("PVZ_R51_SNAPSHOT");
        if (!string.IsNullOrWhiteSpace(overridden)) return overridden;
        return Path.Combine(Path.GetTempPath(), "pvz_foley_reload_r51_snapshot.json");
    }

    private static LevelAssets Assets() => new();
    private static GameData Data() => GameDataLoader.LoadEmbedded();
    private const uint Seed = 20261216u;

    public override async void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        var phase = (System.Environment.GetEnvironmentVariable("PVZ_R51_PHASE") ?? "save").Trim().ToLowerInvariant();
        try
        {
            GD.Print($"{Tag} ENV phase={phase} display={DisplayServer.GetName()} audioDriver={AudioServer.GetDriverName()} dummy={AudioServer.GetDriverName().Contains("Dummy")} processId={OS.GetProcessId()} snapshot={SnapshotPath()}");
            if (phase == "load") await RunLoad();
            else await RunSave();
        }
        catch (Exception ex)
        {
            _failures++;
            GD.PrintErr(Tag + " EXCEPTION " + ex);
        }
        GetTree().Paused = false;
        GD.Print($"{Tag} {phase.ToUpperInvariant()}-SUMMARY checks={_checks} failures={_failures}");
        GetTree().Quit(_failures == 0 && _checks > 0 ? 0 : 1);
    }

    // ------------------------------------------------------------------ save process
    private async Task RunSave()
    {
        var assets = Assets(); var data = Data(); var def = Definition();
        var rig = Make(assets, data, def, Seed, false, true, "Reload51Save");
        bool battle = ToBattle(rig);
        int tick = rig.R.Tick;
        bool planted = rig.R.TryPlant(0, 0, 0);
        rig.A.FoleyBank!.TryGetPool(7, out var pool);
        var voice = pool != null && pool.Voices.Count > 0 ? pool.Voices[0] : null;
        long pauseStart = (long)Time.GetTicksMsec();
        GetTree().Paused = true;
        await WaitUntil(pauseStart, 180);
        bool candidate = pool != null && pool.IsPauseCandidate(0);
        bool playing = voice != null && voice.Playing;
        double pos = voice != null ? voice.GetPlaybackPosition() : -1d;
        double len = voice?.Stream?.GetLength() ?? -1d;
        bool captured = rig.R.TryCaptureMidlevelSnapshot(out var snap, out var capErr);
        string json = LevelRuntime.SerializeMidlevelSnapshot(snap!);
        File.WriteAllText(SnapshotPath(), json);
        bool parsed = LevelRuntime.TryParseMidlevelSnapshot(json, out var read, out var perr);
        var live = read?.FoleyLiveVoices.FirstOrDefault(v => v != null && v.FoleyType == 7 && v.SlotIndex == 0);
        GD.Print($"{Tag} SAVE tick={tick} planted={planted} candidate={candidate} playing={playing} pos={pos:F4} len={len:F4} bytes={json.Length} pending={snap?.FoleyPending.Count} live={Describe(live)}");
        Check("save: mid-pause snapshot has saved candidate=true, playing=true, measured pos>0.10, len~0.755, remaining76, PausedAtCapture=true, PauseCandidateAtCapture=true, timestamp>0, FoleyPending=0",
            battle && planted && captured && candidate && playing && pos > 0.10 && Math.Abs(len - 0.755) < 0.03 && parsed && read != null && live != null &&
            live.RemainingUpdates == 76 && live.Looping == false && live.PlayingAtCapture && live.PausedAtCapture && live.PauseCandidateAtCapture &&
            FoleyPausePolicy.HasRecordedProgress(live) && Math.Abs(live.PlaybackPositionSeconds - pos) < 0.12 &&
            Math.Abs(live.PitchScale - 1f) < 0.002f && read.FoleyCapturedUnixMsec > 0 && read.FoleyPending.Count == 0,
            $"cap={captured}/{capErr} parse={parsed}/{perr} live={Describe(live)} pos={pos:F3} pending={snap?.FoleyPending.Count}");
        Check("save: serialized JSON round-trips the live row and timestamp",
            parsed && read != null && read.FoleyLiveVoices.Count == 1 && read.FoleyPending.Count == 0 && read.FoleyReleases.Count == 0 && read.FoleyCapturedUnixMsec == snap!.FoleyCapturedUnixMsec,
            $"json={json.Length} bytes");
        GetTree().Paused = false;
    }

    private static string Describe(FoleyLiveVoice? v) => v == null ? "(none)" :
        $"type{v.FoleyType}:slot{v.SlotIndex}:rem{v.RemainingUpdates}:loop={(v.Looping ? 1 : 0)}:playing={(v.PlayingAtCapture ? 1 : 0)}:pos{v.PlaybackPositionSeconds:F3}:len{v.StreamLengthSeconds:F3}:pitch{v.PitchScale:F3}:wall{v.PlayedWallSeconds:F3}:paused={(v.PausedAtCapture ? 1 : 0)}:cand={(v.PauseCandidateAtCapture ? 1 : 0)}";

    // ------------------------------------------------------------------ load process (new process)
    private async Task RunLoad()
    {
        string path = SnapshotPath();
        bool exists = File.Exists(path);
        string raw = exists ? File.ReadAllText(path) : string.Empty;
        string perr = string.Empty;
        LevelMidlevelSnapshot? parsedSnap = null;
        bool parsed = exists && LevelRuntime.TryParseMidlevelSnapshot(raw, out parsedSnap, out perr);
        if (!parsed || parsedSnap == null)
        {
            Check("load: snapshot file exists and parses", false, $"exists={exists} path={path} err={perr}");
            return;
        }
        var snap = parsedSnap;
        var saved = snap.FoleyLiveVoices.FirstOrDefault(v => v != null && v.FoleyType == 7 && v.SlotIndex == 0);
        long ageMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() - snap.FoleyCapturedUnixMsec;
        // A real reload happens after the app was closed; make sure the saved tail is long gone.
        while (ageMs < 1200)
        {
            await Frame();
            ageMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() - snap.FoleyCapturedUnixMsec;
        }
        GD.Print($"{Tag} LOAD SNAP exists={exists} parsed={parsed} err={perr} ageMs={ageMs} targetTick={snap.TargetTick} savedCandidate={saved?.PauseCandidateAtCapture} savedPlaying={saved?.PlayingAtCapture} savedPaused={saved?.PausedAtCapture} savedPos={saved?.PlaybackPositionSeconds:F3} savedLen={saved?.StreamLengthSeconds:F3} pending={snap.FoleyPending.Count} live={Describe(saved)}");
        Check("load: snapshot carries the saved mid-pause live candidate and empty FoleyPending",
            saved != null && saved.PausedAtCapture && saved.PauseCandidateAtCapture && saved.PlayingAtCapture && saved.PlaybackPositionSeconds > 0.10f &&
            Math.Abs(saved.StreamLengthSeconds - 0.743f) < 0.03f && snap.FoleyPending.Count == 0 && snap.FoleyCapturedUnixMsec > 0 && ageMs > 1000,
            $"ageMs={ageMs} live={Describe(saved)}");

        var assets = Assets(); var data = Data(); var def = Definition();

        // ---------- A. production TryRestorePendingResume order: Replay while unpaused, then pause the resume prompt immediately
        var a = Make(assets, data, def, Seed, true, false, "Reload51A");
        bool okA = a.R.ReplayMidlevelSnapshot(snap, out var errA);
        string afterReplayA = Pool(a);
        GetTree().Paused = true; // LevelScene.TryRestorePendingResume does this synchronously after Replay returns
        await Frame();            // AudioDirector observes the resume-prompt pause boundary
        string promptA = Pool(a);
        GetTree().Paused = false;
        await Frame();            // AudioDirector observes the unpause boundary
        string unpausedA = Pool(a);
        GD.Print($"{Tag} A PRODUCTION-ORDER ok={okA} err={errA} afterReplay=[{afterReplayA}] pausedPrompt=[{promptA}] unpaused=[{unpausedA}]");
        var outA = StepPlant(a, 0, 1, 1);
        GD.Print($"{Tag} A NEXT {OutcomeLine(outA)}");
        Check("A fresh-process production-order load: resume-prompt pause keeps saved candidate (Sounded=true, candidate=[1], playing=0) and the ended candidate is already queued PendingRelease=[1]",
            okA && promptA.Contains("sounded=[True]") && promptA.Contains("candidate=[1]") && promptA.Contains("pending=[1]") && promptA.Contains("playing=0"),
            $"prompt=[{promptA}]");
        Check("A unpause (no same-type request yet) leaves PendingRelease=[1], Sounded=true, playing=0 for the next pre-guard release",
            unpausedA.Contains("sounded=[True]") && unpausedA.Contains("pending=[1]") && unpausedA.Contains("playing=0") && !unpausedA.Contains("pending=[0]"),
            $"unpaused=[{unpausedA}]");
        Check("A next identical plant releases1/draws variant and matches normal control hash/tokens/journal/pool",
            IsExpectedPlantParity(outA), OutcomeLine(outA));
        await Drop(a);

        // ---------- B. direct replay while already paused (new process AudioDirector already observed the prompt pause)
        GetTree().Paused = true;
        await Frame();
        var b = Make(assets, data, def, Seed, true, false, "Reload51B");
        bool okB = b.R.ReplayMidlevelSnapshot(snap, out var errB);
        string pausedB = Pool(b);
        GD.Print($"{Tag} B DIRECT-PAUSED ok={okB} err={errB} pausedAtReplay=[{pausedB}]");
        GetTree().Paused = false;
        await Frame();
        string unpausedB = Pool(b);
        var outB = StepPlant(b, 0, 1, 1);
        GD.Print($"{Tag} B NEXT {OutcomeLine(outB)}");
        Check("B direct paused fresh-process replay restores the saved pause candidate (Sounded=true, candidate=[1], pending=[1] queued, playing=0)",
            okB && pausedB.Contains("sounded=[True]") && pausedB.Contains("candidate=[1]") && pausedB.Contains("pending=[1]") && pausedB.Contains("playing=0"),
            $"paused=[{pausedB}]");
        Check("B unpause leaves PendingRelease=[1] for the next pre-guard release",
            unpausedB.Contains("pending=[1]") && unpausedB.Contains("playing=0"),
            $"unpaused=[{unpausedB}]");
        Check("B next identical plant releases1/draws variant and matches normal control hash/tokens/journal/pool",
            IsExpectedPlantParity(outB), OutcomeLine(outB));
        await Drop(b);

        // ---------- C. normal in-process control: same seed tick1 plant, real pause 1100ms, unpause, tick2 same-position plant
        var c = Make(assets, data, def, Seed, false, true, "Reload51Control");
        bool cb = ToBattle(c);
        bool cp = c.R.TryPlant(0, 0, 0);
        long ps = (long)Time.GetTicksMsec();
        GetTree().Paused = true;
        await WaitUntil(ps, 1100);
        GetTree().Paused = false;
        await Frame();
        string controlUnpause = Pool(c);
        var outC = StepPlant(c, 0, 1, 1);
        GD.Print($"{Tag} C CONTROL battle={cb} plant0={cp} unpaused=[{controlUnpause}] NEXT {OutcomeLine(outC)}");
        Check("C normal long-pause control: candidate ended during pause -> PendingRelease at unpause; next plant released1/variant/hash/tokens/journal",
            cb && cp && controlUnpause.Contains("pending=[1]") && controlUnpause.Contains("playing=0") && IsExpectedPlantParity(outC),
            $"unpaused=[{controlUnpause}] next={OutcomeLine(outC)}");
        Check("parity: A and B next-plant outcomes equal the normal control on released/started/variant/hash/next3/journal/pool",
            SameOutcome(outA, outC) && SameOutcome(outB, outC), $"A={OutcomeLine(outA)} || B={OutcomeLine(outB)} || C={OutcomeLine(outC)}");
        await Drop(c);

        // ---------- E. short reload gap: the saved paused candidate still has a real tail -> resume real playback
        // (direct bank FinishFoleyReplay keeps the elapsed gap tiny/deterministic; real AudioDirector + AudioStreamPlayer)
        var ad = AudioDirector.Instance!;
        var recentBank = ad.NewFoleyBank();
        var recentRng = new Mt19937(0x51A5101u);
        ad.PlayCueWithBoardRandom("plant_placed", recentRng, 1, audible: false, bank: recentBank);
        var recent = saved!.Clone();
        recent.PausedAtCapture = true;
        recent.PauseCandidateAtCapture = true;
        long recentCapture = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() - 30;
        ad.FinishFoleyReplay(recentBank, Array.Empty<FoleyPendingRelease>(), new[] { recent }, 1, recentCapture);
        recentBank.TryGetPool(7, out var recentPool);
        bool recentPlaying = recentPool != null && recentPool.Voices.Count > 0 && recentPool.Voices[0].Playing;
        double recentPos = recentPool != null && recentPool.Voices.Count > 0 ? recentPool.Voices[0].GetPlaybackPosition() : -1d;
        string recentPoolText = PoolOfPool(recentPool);
        GD.Print($"{Tag} E SHORT-GAP elapsedMs~30 [{recentPoolText}] pos={recentPos:F3}");
        Check("E short-gap paused reload: still-Playing restored voice actually resumes from saved position+elapsed (Playing=true, candidate=[1], PendingRelease=[0])",
            recentPool != null && recentPool.IsActive(0, 1) && recentPool.IsSounded(0) && recentPlaying && recentPool.IsPauseCandidate(0) &&
            !recentPool.IsPendingRelease(0) && recentPos > 0.14 && recentPos < recent.StreamLengthSeconds && recentPos >= recent.PlaybackPositionSeconds - 0.02,
            $"pool=[{recentPoolText}] pos={recentPos:F3} savedPos={recent.PlaybackPositionSeconds:F3}");
        ad.ReleaseFoleyBank(recentBank);

        // ---------- D. legacy r48 boundary (R50A-02): ended pause candidate already in FoleyPending, no live rows/timestamp
        await RunLegacyPending(assets, data, def);
    }

    private static string PoolOfPool(AudioDirector.FoleyPool? p)
    {
        if (p == null) return "absent";
        var v = p.Voices.Count > 0 ? p.Voices[0] : null;
        return $"starts=[{string.Join(",", p.Starts)}] exps=[{string.Join(",", p.ExpiresAt)}] sounded=[{string.Join(",", p.Sounded)}] candidate=[{string.Join(",", p.PauseCandidate.Select(b => b ? 1 : 0))}] pending=[{string.Join(",", p.PendingRelease.Select(b => b ? 1 : 0))}] playing={(v != null && v.Playing ? 1 : 0)} pos={(v != null ? v.GetPlaybackPosition() : -1d):F3}";
    }

    private async Task RunLegacyPending(LevelAssets assets, GameData data, LevelDefinition def)
    {
        GD.Print(Tag + " ===== legacy r48 FoleyPending ghost-play boundary =====");
        var n = Make(assets, data, def, Seed, false, true, "Reload51LegacyNormal");
        bool nb = ToBattle(n);
        bool np = n.R.TryPlant(0, 0, 0);
        var npool = n.A.FoleyBank!.GetPool(7);
        long ps = (long)Time.GetTicksMsec();
        GetTree().Paused = true;
        await WaitUntil(ps, 950);
        GetTree().Paused = false;
        await Frame();
        bool pendingAtCap = npool.IsPendingRelease(0);
        bool normalPlaying = npool.Voices.Count > 0 && npool.Voices[0].Playing;
        bool cap = n.R.TryCaptureMidlevelSnapshot(out var snap, out var cerr);
        string cur = LevelRuntime.SerializeMidlevelSnapshot(snap!);
        var obj = JsonNode.Parse(cur)!.AsObject();
        var old48 = obj.DeepClone().AsObject();
        old48.Remove("FoleyLiveVoices");
        old48.Remove("FoleyCapturedUnixMsec");
        string oldStr = old48.ToJsonString();
        bool parsedOld = LevelRuntime.TryParseMidlevelSnapshot(oldStr, out var oldSnap, out var perr);
        string np0 = Pool(n);
        GD.Print($"{Tag} LEGACY-PENDING SNAP nb={nb} planted={np} cap={cap} err={cerr} pendingAtCap={pendingAtCap} normalPlaying={normalPlaying} oldBytes={oldStr.Length} oldLive={oldSnap?.FoleyLiveVoices.Count} oldPending={oldSnap?.FoleyPending.Count} normal=[{np0}]");
        Check("D legacy r48 payload (no FoleyLiveVoices/FoleyCapturedUnixMsec, FoleyPending keeps the ended candidate) parses as legacy pending",
            nb && np && cap && pendingAtCap && !normalPlaying && parsedOld && oldSnap != null && oldSnap.FoleyLiveVoices.Count == 0 && oldSnap.FoleyPending.Count == 1 &&
            oldSnap.FoleyPending[0].FoleyType == 7 && oldSnap.FoleyPending[0].SlotMask == 0x01 && oldSnap.FoleyCapturedUnixMsec == 0,
            $"parse={parsedOld}/{perr} oldPending={oldSnap?.FoleyPending.Count} err={cerr}");
        if (!parsedOld || oldSnap == null) return;

        var r = Make(assets, data, def, Seed, true, false, "Reload51LegacyResumed");
        bool rok = r.R.ReplayMidlevelSnapshot(oldSnap, out var rerr);
        var rpool = r.A.FoleyBank!.GetPool(7);
        bool rPlaying = rpool.Voices.Count > 0 && rpool.Voices[0].Playing;
        string rp0 = Pool(r);
        GD.Print($"{Tag} LEGACY-PENDING REPLAY ok={rok} err={rerr} normal=[{np0}] resumed=[{rp0}]");
        Check("D legacy r48 pending slot stays silent on replay (Sounded=true, candidate=[0], pending=[1], playing=0; no ghost Play(0))",
            rok && rpool.IsPendingRelease(0) && rpool.IsSounded(0) && !rpool.IsPauseCandidate(0) && !rPlaying && rp0 == np0,
            $"normal=[{np0}] resumed=[{rp0}]");
        var on = StepPlant(n, 0, 1, 1);
        var or = StepPlant(r, 0, 1, 1);
        GD.Print($"{Tag} LEGACY-PENDING NEXT normal: {OutcomeLine(on)}");
        GD.Print($"{Tag} LEGACY-PENDING NEXT resumed: {OutcomeLine(or)}");
        Check("D legacy pending next same-type plant matches normal (released1/variant/hash/next3/journal/pool)",
            SameOutcome(on, or) && IsExpectedPlantParity(on), $"normal={OutcomeLine(on)} || resumed={OutcomeLine(or)}");
        await Drop(n, r);
    }
}
