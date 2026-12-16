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
/// r48 / R47A-01 end-to-end LevelRuntime probe (positive form of CriticR47RuntimeProbe).
/// Real audible run with real tree pause -> TryCaptureMidlevelSnapshot -> fresh runtime
/// ReplayMidlevelSnapshot. The r48 journal records the pause-ended 0x514f70 releases keyed
/// by Foley type/request ordinal; the silent replay consumes them before its guards, so
/// normal and replay finish with the same RNG StateHash, next tokens and pool schedule.
/// Covers: (A) CriticR47RuntimeProbe's plant@1 -> pause2s -> plant@2; (B) snapshot captured
/// after unpause but before the next same-type request (pending mask restored); (C) snapshot
/// captured while the tree is still paused (real Leave Game save path); (D) snapshot captured
/// again from the resumed runtime and replayed again.
/// r49 / R48A-01: the snapshot also carries the surviving tick-live audible voices
/// (FoleyLiveVoices). FinishFoleyReplay restores them as Sounded + really Playing bodies,
/// so a completed replay no longer leaves silent zombies behind for the next pause.
/// </summary>
public partial class FoleyResumeParityR48Probe : Node2D
{
    private int _checks, _failures;
    private void Check(string name, bool ok, string detail = "")
    {
        _checks++; if (!ok) _failures++;
        var line = "FOLEYRESUME48 " + (ok ? "PASS " : "FAIL ") + name + (detail.Length > 0 ? " | " + detail : "");
        GD.Print(line); if (!ok) GD.PrintErr(line);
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
        Index = 1, Id = "r48-resume-pause-probe", Area = 1, Sub = 1, Type = "adventure",
        Terrain = new LevelTerrainDefinition { Kind = "day", Rows = 1, PlayableRows = new List<int> { 0 } },
        StartingSun = 5000,
        ReadySetPlant = new LevelReadySetPlantDefinition { Enabled = true, DurationTicks = 10 },
        SeedBank = new LevelSeedBankDefinition { Mode = "locked", Capacity = 2, Seeds = new List<string> { "PEASHOOTER", "SUNFLOWER" } },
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
        var runtime = new LevelRuntime(data, def, plan, assets, audio, bridge, layer, seed: seed, playerName: "R48Parity", deferStartupAudio: defer,
            chooserProfile: new SeedChooserProfile { Level = 8, Unlocks = new[] { "PEASHOOTER", "SUNFLOWER" } }, chooserPolicy: SeedChooserPolicyKind.UnlockCount);
        if (confirm && runtime.Phase == LevelPhase.Chooser) runtime.ConfirmChooser(new[] { "PEASHOOTER", "SUNFLOWER" });
        return new Rig { R = runtime, B = bridge, A = audio, Layer = layer };
    }
    private static bool ToBattle(Rig x)
    {
        var guard = 0; while (x.R.Phase != LevelPhase.Battle && guard++ < 3000) x.R.Step();
        return x.R.Phase == LevelPhase.Battle;
    }
    private static string PlantPool(Rig x, int tick)
    {
        if (x.A.FoleyBank is null || !x.A.FoleyBank.TryGetPool(7, out var p)) return "type7=absent";
        return $"type7 voices={p.Voices.Count} starts=[{string.Join(",", p.Starts)}] expires=[{string.Join(",", p.ExpiresAt)}] lives=[{string.Join(",", p.Lifetimes)}] sounded=[{string.Join(",", p.Sounded)}] playing=[{string.Join(",", p.Voices.Select(v => v.Playing ? 1 : 0))}] pending=[{string.Join(",", p.PendingRelease.Select(v => v ? 1 : 0))}] activeAtTick={p.ActiveCount(tick)}";
    }
    private static bool SamePlantShape(Rig a, Rig b) =>
        a.A.FoleyBank!.TryGetPool(7, out var pa) && b.A.FoleyBank!.TryGetPool(7, out var pb) &&
        pa.Starts.SequenceEqual(pb.Starts) && pa.ExpiresAt.SequenceEqual(pb.ExpiresAt) && pa.Lifetimes.SequenceEqual(pb.Lifetimes);
    private static string Journal(IEnumerable<FoleyReleaseEvent> j) =>
        "[" + string.Join(";", j.Select(e => $"type{e.FoleyType}:idx{e.TypeRequestIndex}:mask0x{e.SlotMask:X2}")) + "]";
    private static string Pending(IEnumerable<FoleyPendingRelease> j) =>
        "[" + string.Join(";", j.Select(e => $"type{e.FoleyType}:mask0x{e.SlotMask:X2}")) + "]";
    private static string Live(IEnumerable<FoleyLiveVoice> j) =>
        "[" + string.Join(";", j.Select(e => $"type{e.FoleyType}:slot{e.SlotIndex}:rem{e.RemainingUpdates}:loop={(e.Looping ? 1 : 0)}:playing={(e.PlayingAtCapture ? 1 : 0)}")) + "]";

    public override async void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        try
        {
            GD.Print($"FOLEYRESUME48 ENV os={OS.GetName()} display={DisplayServer.GetName()} audioDriver={AudioServer.GetDriverName()} mixRate={AudioServer.GetMixRate()} dummy={AudioServer.GetDriverName().Contains("Dummy")}");
            var assets = new LevelAssets(); var data = GameDataLoader.LoadEmbedded(); var def = Definition(); const uint seed = 20261216u;
            // r57: planting now consumes the generic PlantInitialize body-rate + blink countdown
            // draws (generated P_01 seed20261216), shifting the shared board RNG stream; this is
            // the new pinned normal/replay hash for the same seed and plant sequence.
            const ulong expectedNormal = 12316878063788441248UL;

            // ---------------- A. CriticR47RuntimeProbe: plant@T -> pause2s -> plant@T+1 -> capture -> fresh replay ----------------
            var normal = Make(assets, data, def, seed, false, true, "R48NormalPause");
            bool normalBattle = ToBattle(normal);
            if (!normalBattle || normal.R.BattleCards.Count < 2) throw new InvalidOperationException("normal did not reach Battle with two cards");
            int T = normal.R.Tick;
            bool plant0 = normal.R.TryPlant(0, 0, 0);
            normal.A.FoleyBank!.TryGetPool(7, out var np);
            bool started0 = plant0 && np != null && np.Voices.Count == 1 && np.Starts[0] == T && np.Voices[0].Playing && np.IsSounded(0);
            GetTree().Paused = true; long t0 = (long)Time.GetTicksMsec(); await WaitUntil(t0, 2000); GetTree().Paused = false;
            bool endedDuringPause = np!.Voices.Count == 1 && !np.Voices[0].Playing && np.IsActive(0, T);
            normal.R.Step(); int T1 = normal.R.Tick;
            bool plant1 = normal.R.TryPlant(1, 1, 0);
            int releasedN = AudioDirector.Instance!.LastFoleyReleasedFinished;
            ulong hashNormal = normal.R.Rng.StateHash(); string nextNormal = Next3(normal.R.Rng);
            GD.Print($"FOLEYRESUME48 A NORMAL T={T} T1={T1} plant0={plant0} plant1={plant1} started0={started0} endedDuringPause={endedDuringPause} released={releasedN} hash={hashNormal} {PlantPool(normal, T1)} journal={Journal(normal.A.ExportFoleyReleases())}");
            Check("A normal audible plant@T -> real pause2s -> plant@T+1: finished plant_placed released, accepted into slot0 with expected RNG hash (R47 direct-pause semantics preserved)",
                started0 && endedDuringPause && plant1 && T1 == T + 1 && releasedN == 1 && np.Starts.SequenceEqual(new[] { T1 }) && np.Voices.Count == 1 &&
                np.Voices[0].Playing && np.IsSounded(0) && hashNormal == expectedNormal,
                $"plant0={plant0} plant1={plant1} released={releasedN} hash={hashNormal}/{expectedNormal} {PlantPool(normal, T1)}");
            if (!normal.R.TryCaptureMidlevelSnapshot(out var snap, out var capErr)) throw new InvalidOperationException("capture A: " + capErr);
            string payload = LevelRuntime.SerializeMidlevelSnapshot(snap);
            bool parsed = LevelRuntime.TryParseMidlevelSnapshot(payload, out var parsedSnap, out var parseErr);
            GD.Print($"FOLEYRESUME48 A SNAPSHOT target={snap.TargetTick} actions={string.Join(";", snap.Actions.Select(a => a.Kind + "@" + a.AtTick))} bytes={payload.Length} parsed={parsed} err={parseErr} releases={Journal(parsedSnap?.FoleyReleases ?? new())} pending={Pending(parsedSnap?.FoleyPending ?? new())} live={Live(parsedSnap?.FoleyLiveVoices ?? new())} hasFoleyField={payload.Contains("FoleyReleases")}");
            Check("A snapshot JSON round-trips r48 Foley journal: one type7 release at ordinal1, slot0 mask0x01; no pending entries after consumption",
                parsed && parsedSnap != null && parsedSnap.FoleyReleases.Count == 1 && parsedSnap.FoleyReleases[0].FoleyType == 7 &&
                parsedSnap.FoleyReleases[0].SlotMask == 0x01 && parsedSnap.FoleyPending.Count == 0,
                $"releases={Journal(parsedSnap?.FoleyReleases ?? new())} pending={Pending(parsedSnap?.FoleyPending ?? new())}");
            Check("r49 A snapshot JSON round-trips the surviving audible type7 slot0 (remaining 75 updates, non-loop, PlayingAtCapture=true)",
                parsed && parsedSnap != null && parsedSnap.FoleyLiveVoices.Count == 1 &&
                parsedSnap.FoleyLiveVoices[0].FoleyType == 7 && parsedSnap.FoleyLiveVoices[0].SlotIndex == 0 &&
                parsedSnap.FoleyLiveVoices[0].RemainingUpdates == 75 && !parsedSnap.FoleyLiveVoices[0].Looping &&
                parsedSnap.FoleyLiveVoices[0].PlayingAtCapture,
                $"live={Live(parsedSnap?.FoleyLiveVoices ?? new())}");
            var resumed = Make(assets, data, def, seed, true, false, "R48ResumedA");
            bool okA = resumed.R.ReplayMidlevelSnapshot(parsedSnap!, out var errA);
            ulong hashReplayA = resumed.R.Rng.StateHash(); string nextReplayA = Next3(resumed.R.Rng);
            GD.Print($"FOLEYRESUME48 A RESUMED replayOk={okA} err={errA} tick={resumed.R.Tick}/{normal.R.Tick} sun={resumed.R.Sun}/{normal.R.Sun} plants={resumed.R.PlantsPlaced}/{normal.R.PlantsPlaced} hash={hashReplayA}/{hashNormal} next={nextReplayA}/{nextNormal} shapeEqual={SamePlantShape(normal, resumed)} {PlantPool(resumed, T1)}");
            Check("A normal == fresh ReplayMidlevelSnapshot: ok, tick/sun/plants equal, same RNG StateHash + next3 tokens, same starts/expires/lifetimes (slot0 reused at T+1), surviving audible voice restored as Sounded+Playing",
                okA && resumed.R.Tick == normal.R.Tick && resumed.R.Sun == normal.R.Sun && resumed.R.PlantsPlaced == normal.R.PlantsPlaced &&
                hashReplayA == hashNormal && hashReplayA == expectedNormal && nextReplayA == nextNormal && SamePlantShape(normal, resumed) &&
                resumed.A.FoleyBank!.TryGetPool(7, out var rpa) && rpa.Starts.SequenceEqual(new[] { T1 }) && rpa.IsSounded(0) && rpa.Voices[0].Playing,
                $"ok={okA} err={errA} hash={hashReplayA}/{hashNormal} nextEqual={nextReplayA == nextNormal} shapeEqual={SamePlantShape(normal, resumed)} replay={PlantPool(resumed, T1)}");

            // ---------------- D. snapshot captured again from the resumed runtime, replayed again ----------------
            bool capAgain = resumed.R.TryCaptureMidlevelSnapshot(out var snapAgain, out var errAgain);
            var third = Make(assets, data, def, seed, true, false, "R48ResumedAgain");
            bool okAgain = capAgain && third.R.ReplayMidlevelSnapshot(snapAgain, out errAgain);
            ulong hashThird = third.R.Rng.StateHash();
            GD.Print($"FOLEYRESUME48 D REOBSERVED cap={capAgain} err={errAgain} ok={okAgain} hash={hashThird}/{hashNormal} journal={Journal(snapAgain?.FoleyReleases ?? new())} live={Live(snapAgain?.FoleyLiveVoices ?? new())} shapeEqual={SamePlantShape(normal, third)}");
            Check("D chained snapshot from the resumed runtime replays again to the same RNG hash + pool shape (bank returns to live journal recording after replay)",
                capAgain && okAgain && hashThird == hashNormal && SamePlantShape(normal, third),
                $"cap={capAgain} ok={okAgain} err={errAgain} hash={hashThird}/{hashNormal} journal={Journal(snapAgain?.FoleyReleases ?? new())}");
            var liveAgain = snapAgain != null && snapAgain.FoleyLiveVoices.Count == 1 ? snapAgain.FoleyLiveVoices[0] : null;
            bool thirdSounded = third.A.FoleyBank != null && third.A.FoleyBank.TryGetPool(7, out var rpThird) && rpThird.IsSounded(0);
            bool thirdPlaying = third.A.FoleyBank != null && third.A.FoleyBank.TryGetPool(7, out var rpThirdP) && rpThirdP.Voices.Count > 0 && rpThirdP.Voices[0].Playing;
            GD.Print($"FOLEYRESUME48 D PROGRESS recorded={FoleyPausePolicy.HasRecordedProgress(liveAgain)} pos={liveAgain?.PlaybackPositionSeconds:F3} len={liveAgain?.StreamLengthSeconds:F3} pitch={liveAgain?.PitchScale:F3} playedWall={liveAgain?.PlayedWallSeconds:F3} elapsedMs={DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() - (snapAgain?.FoleyCapturedUnixMsec ?? 0)} thirdSounded={thirdSounded} thirdPlaying={thirdPlaying} third={PlantPool(third, third.R.Tick)}");
            Check("r50 D the re-captured snapshot records the restored audible type7 slot0 with measured progress (pos>0, length/pitch/played wall) and the third replay restores its Sounded audible origin (Playing follows the real elapsed tail)",
                capAgain && snapAgain != null && snapAgain.FoleyLiveVoices.Count == 1 &&
                liveAgain != null && liveAgain.FoleyType == 7 && liveAgain.SlotIndex == 0 &&
                liveAgain.RemainingUpdates == 75 && liveAgain.PlayingAtCapture &&
                FoleyPausePolicy.HasRecordedProgress(liveAgain) && liveAgain.PlaybackPositionSeconds > 0.05f &&
                liveAgain.StreamLengthSeconds > 0.7f && liveAgain.PitchScale > 0.5f && liveAgain.PlayedWallSeconds >= 0f &&
                snapAgain.FoleyCapturedUnixMsec > 0 && thirdSounded,
                $"live={Live(snapAgain?.FoleyLiveVoices ?? new())} thirdSounded={thirdSounded} thirdPlaying={thirdPlaying} third={PlantPool(third, third.R.Tick)}");

            // ---------------- B. snapshot after unpause but BEFORE the next same-type request (pending restore) ----------------
            var normalB = Make(assets, data, def, seed, false, true, "R48NormalPending");
            ToBattle(normalB); int Tb = normalB.R.Tick; normalB.R.TryPlant(0, 0, 0);
            normalB.A.FoleyBank!.TryGetPool(7, out var npb);
            GetTree().Paused = true; long tb0 = (long)Time.GetTicksMsec(); await WaitUntil(tb0, 2000); GetTree().Paused = false;
            // Capture immediately on the same frame the tree unpauses: AudioDirector syncs the boundary at snapshot time.
            bool capB = normalB.R.TryCaptureMidlevelSnapshot(out var snapPending, out var errCapB);
            bool pendingSnapshotOk = capB && snapPending.FoleyReleases.Count == 0 && snapPending.FoleyPending.Count == 1 &&
                snapPending.FoleyPending[0].FoleyType == 7 && snapPending.FoleyPending[0].SlotMask == 0x01;
            GD.Print($"FOLEYRESUME48 B SNAPSHOT-PENDING cap={capB} err={errCapB} releases={Journal(snapPending?.FoleyReleases ?? new())} pending={Pending(snapPending?.FoleyPending ?? new())} live={Live(snapPending?.FoleyLiveVoices ?? new())} normalPoolPending=[{string.Join(",", npb!.PendingRelease.Select(v => v ? 1 : 0))}] {PlantPool(normalB, Tb)}");
            Check("B snapshot just after unpause before next request records one pending type7 slot0 release and no consumed journal entry yet",
                pendingSnapshotOk && npb!.IsActive(0, Tb) && npb.IsPendingRelease(0), $"pending={Pending(snapPending?.FoleyPending ?? new())} pool={PlantPool(normalB, Tb)}");
            Check("r49 B the pending pause-ended type7 slot0 stays in FoleyLiveVoices as Sounded with PlayingAtCapture=false (not resurrected as playing)",
                snapPending != null && snapPending.FoleyLiveVoices.Count == 1 &&
                snapPending.FoleyLiveVoices[0].FoleyType == 7 && snapPending.FoleyLiveVoices[0].SlotIndex == 0 &&
                snapPending.FoleyLiveVoices[0].RemainingUpdates == 76 && !snapPending.FoleyLiveVoices[0].PlayingAtCapture,
                $"live={Live(snapPending?.FoleyLiveVoices ?? new())}");
            normalB.R.Step(); int Tb1 = normalB.R.Tick; bool plant1B = normalB.R.TryPlant(1, 1, 0);
            int releasedNB = AudioDirector.Instance!.LastFoleyReleasedFinished;
            ulong hashNormalB = normalB.R.Rng.StateHash();
            var resumedB = Make(assets, data, def, seed, true, false, "R48ResumedPending");
            bool okB = resumedB.R.ReplayMidlevelSnapshot(snapPending!, out var errB);
            resumedB.A.FoleyBank!.TryGetPool(7, out var rpb);
            bool restoredPending = okB && rpb != null && rpb.IsActive(0, Tb) && rpb.IsPendingRelease(0) && rpb.Starts[0] == Tb && rpb.IsSounded(0) && !rpb.Voices[0].Playing;
            resumedB.R.Step(); int Tb1r = resumedB.R.Tick; bool plant1BR = resumedB.R.TryPlant(1, 1, 0);
            int releasedRB = AudioDirector.Instance!.LastFoleyReleasedFinished;
            ulong hashReplayB = resumedB.R.Rng.StateHash();
            GD.Print($"FOLEYRESUME48 B NORMAL-CONT hash={hashNormalB} plant1={plant1B} released={releasedNB} {PlantPool(normalB, Tb1)} || REPLAY ok={okB} err={errB} restoredPending={restoredPending} plant1={plant1BR} released={releasedRB} hash={hashReplayB} {PlantPool(resumedB, Tb1r)}");
            Check("B normal continues after snapshot: pending release consumed at tick T+1, accepted, hash expected",
                plant1B && releasedNB == 1 && hashNormalB == expectedNormal, $"plant1={plant1B} released={releasedNB} hash={hashNormalB}/{expectedNormal}");
            Check("B snapshot replay restores the pending pause-ended release after replaying to the saved tick; resumed runtime consumes it on next request and matches normal hash/shape",
                okB && restoredPending && plant1BR && releasedRB == 1 && hashReplayB == hashNormalB && SamePlantShape(normalB, resumedB) && rpb!.Starts.SequenceEqual(new[] { Tb1 }),
                $"ok={okB} restoredPending={restoredPending} plant1={plant1BR} released={releasedRB} hash={hashReplayB}/{hashNormalB} replay={PlantPool(resumedB, Tb1r)}");

            // ---------------- C. snapshot captured while the tree is STILL paused (real Leave Game save path) ----------------
            var normalC = Make(assets, data, def, seed, false, true, "R48NormalPausedCapture");
            ToBattle(normalC); int Tc = normalC.R.Tick; normalC.R.TryPlant(0, 0, 0);
            normalC.A.FoleyBank!.TryGetPool(7, out var npc);
            GetTree().Paused = true; long tc0 = (long)Time.GetTicksMsec(); await WaitUntil(tc0, 2000);
            bool endedWhilePaused = npc!.Voices.Count == 1 && !npc.Voices[0].Playing;
            bool capC = normalC.R.TryCaptureMidlevelSnapshot(out var snapPaused, out var errCapC);
            bool pausedPendingOk = capC && snapPaused.FoleyReleases.Count == 0 && snapPaused.FoleyPending.Count == 1 &&
                snapPaused.FoleyPending[0].FoleyType == 7 && snapPaused.FoleyPending[0].SlotMask == 0x01;
            GD.Print($"FOLEYRESUME48 C PAUSED-CAPTURE ended={endedWhilePaused} treePaused={GetTree().Paused} cap={capC} err={errCapC} releases={Journal(snapPaused?.FoleyReleases ?? new())} pending={Pending(snapPaused?.FoleyPending ?? new())} live={Live(snapPaused?.FoleyLiveVoices ?? new())} candidate=[{string.Join(",", npc.PauseCandidate.Select(v => v ? 1 : 0))}] {PlantPool(normalC, Tc)}");
            Check("C snapshot captured while tree is still paused includes already-ended pause candidate as pending type7 slot0 (even though unpause resolution has not run)",
                endedWhilePaused && GetTree().Paused && pausedPendingOk && npc.IsPauseCandidate(0) && !npc.IsPendingRelease(0),
                $"ended={endedWhilePaused} releases={Journal(snapPaused?.FoleyReleases ?? new())} pending={Pending(snapPaused?.FoleyPending ?? new())} pool={PlantPool(normalC, Tc)}");
            GetTree().Paused = false;
            normalC.R.Step(); int Tc1 = normalC.R.Tick; bool plant1C = normalC.R.TryPlant(1, 1, 0);
            int releasedNC = AudioDirector.Instance!.LastFoleyReleasedFinished;
            ulong hashNormalC = normalC.R.Rng.StateHash();
            var resumedC = Make(assets, data, def, seed, true, false, "R48ResumedPausedCapture");
            bool okC = resumedC.R.ReplayMidlevelSnapshot(snapPaused!, out var errC);
            resumedC.A.FoleyBank!.TryGetPool(7, out var rpc);
            bool restoredC = okC && rpc != null && rpc.IsActive(0, Tc) && rpc.IsPendingRelease(0) && rpc.Starts[0] == Tc && rpc.IsSounded(0) && !rpc.Voices[0].Playing;
            resumedC.R.Step(); int Tc1r = resumedC.R.Tick; bool plant1CR = resumedC.R.TryPlant(1, 1, 0);
            int releasedRC = AudioDirector.Instance!.LastFoleyReleasedFinished;
            ulong hashReplayC = resumedC.R.Rng.StateHash();
            GD.Print($"FOLEYRESUME48 C NORMAL-CONT hash={hashNormalC} plant1={plant1C} released={releasedNC} {PlantPool(normalC, Tc1)} || REPLAY ok={okC} err={errC} restoredPending={restoredC} plant1={plant1CR} released={releasedRC} hash={hashReplayC} {PlantPool(resumedC, Tc1r)}");
            Check("C paused-capture normal after unpause consumes pending release at T+1, accepts, hash expected",
                plant1C && releasedNC == 1 && hashNormalC == expectedNormal, $"plant1={plant1C} released={releasedNC} hash={hashNormalC}/{expectedNormal}");
            Check("C snapshot captured mid-pause replays to restored pending; resumed runtime consumes it and matches normal hash, accepted slot/hash/shape",
                okC && restoredC && plant1CR && releasedRC == 1 && hashReplayC == hashNormalC && SamePlantShape(normalC, resumedC) && rpc!.Starts.SequenceEqual(new[] { Tc1 }),
                $"ok={okC} err={errC} restoredPending={restoredC} plant1={plant1CR} released={releasedRC} hash={hashReplayC}/{hashNormalC} replay={PlantPool(resumedC, Tc1r)}");

            normal.Layer.QueueFree(); resumed.Layer.QueueFree(); third.Layer.QueueFree();
            normalB.Layer.QueueFree(); resumedB.Layer.QueueFree(); normalC.Layer.QueueFree(); resumedC.Layer.QueueFree();
        }
        catch (Exception ex) { _failures++; GD.PrintErr("FOLEYRESUME48 EXCEPTION " + ex); }
        GetTree().Paused = false;
        GD.Print($"FOLEYRESUME48 SUMMARY checks={_checks} failures={_failures}");
        GetTree().Quit(_failures == 0 && _checks > 0 ? 0 : 1);
    }
}
