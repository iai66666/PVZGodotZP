using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.UI.Audio;

namespace PVZGodotZP.Dev;

/// <summary>
/// r48 / R47A-01 + R47A-02 + P3 regression probe (positive form of CriticR47Pause/Replay/NoPause).
/// Direct AudioDirector pause scenarios keep the original 0x514f70 release-finished result:
/// a real voice that ended during pause is released before the next same-type guard.
/// The same normal bank records sparse, typed release directives; a fresh silent replay bank
/// configured with that journal must reach identical guard/slot/RNG outcomes. Unpaused short
/// clips stay purely tick-scheduled, so real AudioStreamPlayer.Playing jitter at tick L-1
/// neither releases the voice nor grants Rand(4); both audible and silent controls block.
/// StopAllSfx now silences every Foley bank/pool too.
/// </summary>
public partial class FoleyParityR48Probe : Node2D
{
    private int _checks, _failures;

    private void Check(string name, bool ok, string detail = "")
    {
        _checks++; if (!ok) _failures++;
        var line = "FOLEYPARITY48 " + (ok ? "PASS " : "FAIL ") + name + (detail.Length > 0 ? " | " + detail : "");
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

    private static string Shape(AudioDirector.FoleyPool p) =>
        $"starts=[{string.Join(",", p.Starts)}] expires=[{string.Join(",", p.ExpiresAt)}] lives=[{string.Join(",", p.Lifetimes)}]";

    private static bool SameShape(AudioDirector.FoleyPool a, AudioDirector.FoleyPool b) =>
        a.Starts.SequenceEqual(b.Starts) && a.ExpiresAt.SequenceEqual(b.ExpiresAt) && a.Lifetimes.SequenceEqual(b.Lifetimes);

    private static string Journal(List<FoleyReleaseEvent> j) =>
        j.Count == 0 ? "[]" : "[" + string.Join(";", j.Select(e => $"type{e.FoleyType}:idx{e.TypeRequestIndex}:mask0x{e.SlotMask:X2}")) + "]";

    private static (float pitch, int variant, ulong hash) Reference(uint seed, double pitchRange, int variants)
    {
        var r = new Mt19937(seed);
        var p = (float)r.NextFloatRange(pitchRange);
        var v = variants > 0 ? r.NextBelow(variants) : -1;
        return (p, v, r.StateHash());
    }

    public override async void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        try
        {
            var d = AudioDirector.Instance;
            Check("AudioDirector autoload present", d is not null);
            if (d is not null)
            {
                GD.Print($"FOLEYPARITY48 ENV os={OS.GetName()} display={DisplayServer.GetName()} audioDriver={AudioServer.GetDriverName()} mixRate={AudioServer.GetMixRate()} dummy={AudioServer.GetDriverName().Contains("Dummy")}");
                await HitPauseJournal(d);
                await Groan8PauseJournal(d);
                await ShortPauseThenSecondPauseJournal(d);
                await MixedPauseJournal(d);
                await NoPauseShortClipBoundary(d);
                await StopAllSfxFoleys(d);
            }
        }
        catch (Exception ex) { _failures++; GD.PrintErr("FOLEYPARITY48 EXCEPTION " + ex); }
        GetTree().Paused = false;
        GD.Print($"FOLEYPARITY48 SUMMARY checks={_checks} failures={_failures}");
        GetTree().Quit(_failures == 0 && _checks > 0 ? 0 : 1);
    }

    // A. CriticR47PauseProbe / ReplayProbe HIT: tick1000 hit -> real pause 1.2s -> tick1001.
    private async Task HitPauseJournal(AudioDirector d)
    {
        var nBank = d.NewFoleyBank();
        var nRngA = new Mt19937(0x463AU);
        d.PlayCueWithBoardRandom("hit", nRngA, 1000, audible: true, bank: nBank);
        var nPool = nBank.GetPool(1);
        var nSeedA = nRngA.StateHash();
        bool started = d.LastFoleyStarted && nPool.Voices.Count == 1 && nPool.Voices[0].Playing && nPool.IsSounded(0);
        GetTree().Paused = true; long t0 = (long)Time.GetTicksMsec(); await WaitUntil(t0, 1200); GetTree().Paused = false;
        bool ended = nPool.Voices.Count == 1 && !nPool.Voices[0].Playing && nPool.IsActive(0, 1000);
        var nRngB = new Mt19937(0x463BU);
        d.PlayCueWithBoardRandom("hit", nRngB, 1001, audible: true, bank: nBank);
        int nReleased = d.LastFoleyReleasedFinished; bool nAccepted = d.LastFoleyStarted && d.LastFoleyVariantDrawn;
        int nVariant = d.LastFoleyVariant; ulong nHash = nRngB.StateHash(); string nNext = Next3(nRngB);
        var journal = nBank.ExportReleaseJournal();
        var refN = Reference(0x463BU, 10.0, 3);
        GD.Print($"FOLEYPARITY48 HIT NORMAL started={started} endedDuringPause={ended} released={nReleased} accepted={nAccepted} variant={nVariant} hash={nHash} {Shape(nPool)} journal={Journal(journal)}");
        Check("HIT normal audible: real voice ended during 1.2s pause; tick1001 request releases slot0 and accepts pitch+Rand(3)",
            started && ended && nReleased == 1 && nAccepted && nVariant == 2 &&
            MathF.Abs(d.LastFoleyPitchSemitones - refN.pitch) < 1e-4f && nHash == refN.hash &&
            nPool.Starts.SequenceEqual(new[] { 1001 }), $"released={nReleased} accepted={nAccepted} variant={nVariant}/2 hash={nHash}/{refN.hash} {Shape(nPool)}");
        Check("HIT journal records exactly the pause-ended release (type1, type-request ordinal1, slot0 mask0x01)",
            journal.Count == 1 && journal[0].FoleyType == 1 && journal[0].TypeRequestIndex == 1 && journal[0].SlotMask == 0x01,
            Journal(journal));

        var rBank = d.NewFoleyBank();
        d.ConfigureFoleyReplay(rBank, journal);
        var rRngA = new Mt19937(0x463AU);
        d.PlayCueWithBoardRandom("hit", rRngA, 1000, audible: false, bank: rBank);
        var rPool = rBank.GetPool(1);
        var rRngB = new Mt19937(0x463BU);
        d.PlayCueWithBoardRandom("hit", rRngB, 1001, audible: false, bank: rBank);
        int rReleased = d.LastFoleyReleasedFinished; bool rAccepted = d.LastFoleyStarted && d.LastFoleyVariantDrawn;
        int rVariant = d.LastFoleyVariant; ulong rHash = rRngB.StateHash(); string rNext = Next3(rRngB);
        GD.Print($"FOLEYPARITY48 HIT JOURNAL-REPLAY released={rReleased} accepted={rAccepted} variant={rVariant} hash={rHash} next3={rNext} {Shape(rPool)}");
        Check("HIT normal == silent replay with the recorded journal: same hash, next3, variant, released count and pool shape after identical ticks",
            rReleased == 1 && rAccepted && rVariant == nVariant && rHash == nHash && rNext == nNext &&
            SameShape(nPool, rPool) && rRngA.StateHash() == nSeedA,
            $"normal={nHash}/{nVariant} replay={rHash}/{rVariant} sameShape={SameShape(nPool, rPool)} replay={Shape(rPool)}");
        d.ReleaseFoleyBank(nBank); d.ReleaseFoleyBank(rBank);
    }

    // B. CriticR47PauseProbe / ReplayProbe GROAN8: 8 audible groans at 9000..9070 -> pause 4s -> ninth at 9080.
    private async Task Groan8PauseJournal(AudioDirector d)
    {
        var nBank = d.NewFoleyBank(); var nRng = new Mt19937(0x6A46U);
        for (var i = 0; i < 8; i++) d.PlayCueWithBoardRandom("zombie_groan", nRng, 9000 + 10 * i, audible: true, bank: nBank);
        var nPool = nBank.GetPool(11);
        bool allPlaying = nPool.Voices.Count == 8 && nPool.Voices.All(v => v.Playing) && nPool.ActiveCount(9070) == 8;
        GetTree().Paused = true; long t0 = (long)Time.GetTicksMsec(); await WaitUntil(t0, 4000); GetTree().Paused = false;
        int nEnded = nPool.Voices.Count(v => !v.Playing);
        var refN = nRng.Clone(); var nExpectedVariant = refN.NextBelow(6);
        d.PlayCueWithBoardRandom("zombie_groan", nRng, 9080, audible: true, bank: nBank);
        int nReleased = d.LastFoleyReleasedFinished; bool nAccepted = d.LastFoleyStarted && d.LastFoleyVariantDrawn;
        int nVariant = d.LastFoleyVariant; ulong nHash = nRng.StateHash();
        var journal = nBank.ExportReleaseJournal();
        GD.Print($"FOLEYPARITY48 GROAN8 NORMAL allPlaying={allPlaying} ended={nEnded}/8 released={nReleased} accepted={nAccepted} variant={nVariant}/{nExpectedVariant} hash={nHash}/{refN.StateHash()} {Shape(nPool)} journal={Journal(journal)}");
        Check("GROAN8 normal audible: full 8-voice pool released after 4s pause; ninth accepts into slot0 with exactly Rand(6)",
            allPlaying && nEnded == 8 && nReleased == 8 && nAccepted && nVariant == 5 && nVariant == nExpectedVariant &&
            nHash == refN.StateHash() && nPool.Starts[0] == 9080 && nPool.Starts.Skip(1).All(s => s == int.MinValue),
            $"released={nReleased} variant={nVariant}/5 hash={nHash}/{refN.StateHash()} {Shape(nPool)}");
        Check("GROAN8 journal has only the ordinal8 release record type11 mask0xFF",
            journal.Count == 1 && journal[0].FoleyType == 11 && journal[0].TypeRequestIndex == 8 && journal[0].SlotMask == 0xFF,
            Journal(journal));

        var rBank = d.NewFoleyBank(); d.ConfigureFoleyReplay(rBank, journal);
        var rRng = new Mt19937(0x6A46U);
        for (var i = 0; i < 8; i++) d.PlayCueWithBoardRandom("zombie_groan", rRng, 9000 + 10 * i, audible: false, bank: rBank);
        var rPool = rBank.GetPool(11);
        d.PlayCueWithBoardRandom("zombie_groan", rRng, 9080, audible: false, bank: rBank);
        int rReleased = d.LastFoleyReleasedFinished; bool rAccepted = d.LastFoleyStarted && d.LastFoleyVariantDrawn;
        int rVariant = d.LastFoleyVariant; ulong rHash = rRng.StateHash();
        GD.Print($"FOLEYPARITY48 GROAN8 JOURNAL-REPLAY released={rReleased} accepted={rAccepted} variant={rVariant} hash={rHash} {Shape(rPool)}");
        Check("GROAN8 normal == journal-fed silent replay: released8, accepted Rand(6) variant5, same hash and pool shape",
            rReleased == 8 && rAccepted && rVariant == nVariant && rHash == nHash && SameShape(nPool, rPool),
            $"normal={nHash}/{nVariant} replay={rHash}/{rVariant} released={rReleased} replay={Shape(rPool)}");
        d.ReleaseFoleyBank(nBank); d.ReleaseFoleyBank(rBank);
    }

    // C. CriticR47PauseProbe short pause: 200ms still playing -> block; later 800ms pause ends it -> tick1002 accepts.
    private async Task ShortPauseThenSecondPauseJournal(AudioDirector d)
    {
        var nBank = d.NewFoleyBank(); var nRngA = new Mt19937(0x463AU);
        d.PlayCueWithBoardRandom("hit", nRngA, 1000, audible: true, bank: nBank);
        var nPool = nBank.GetPool(1);
        GetTree().Paused = true; long t0 = (long)Time.GetTicksMsec(); await WaitUntil(t0, 200); GetTree().Paused = false;
        bool stillPlayingAfter200 = nPool.Voices[0].Playing;
        var nRngB = new Mt19937(0x463BU);
        d.PlayCueWithBoardRandom("hit", nRngB, 1001, audible: true, bank: nBank);
        int relB = d.LastFoleyReleasedFinished; bool accB = d.LastFoleyStarted; bool varB = d.LastFoleyVariantDrawn;
        ulong hashB = nRngB.StateHash(); var refB = Reference(0x463BU, 10.0, 0); var journalAfterB = nBank.ExportReleaseJournal();
        GD.Print($"FOLEYPARITY48 SHORT200 stillPlaying={stillPlayingAfter200} tick1001 released={relB} started={accB} pitchDrawn={d.LastFoleyPitchDrawn} variantDrawn={varB} hash={hashB} journal={Journal(journalAfterB)}");
        Check("SHORT200 pause still Playing: tick1001 request blocked (only wrapper pitch), no journal release yet, voice remains tick-live",
            stillPlayingAfter200 && relB == 0 && !accB && !varB && d.LastFoleyPitchDrawn && hashB == refB.hash &&
            journalAfterB.Count == 0 && nPool.Starts[0] == 1000 && nPool.IsActive(0, 1001),
            $"stillPlaying={stillPlayingAfter200} released={relB} started={accB} hash={hashB}/{refB.hash} journal={Journal(journalAfterB)}");

        GetTree().Paused = true; long t1 = (long)Time.GetTicksMsec(); await WaitUntil(t1, 800); GetTree().Paused = false;
        bool endedAfterTotal = !nPool.Voices[0].Playing;
        var nRngC = new Mt19937(0x463CU);
        d.PlayCueWithBoardRandom("hit", nRngC, 1002, audible: true, bank: nBank);
        int relC = d.LastFoleyReleasedFinished; bool accC = d.LastFoleyStarted && d.LastFoleyVariantDrawn;
        int varC = d.LastFoleyVariant; ulong hashC = nRngC.StateHash(); var refC = Reference(0x463CU, 10.0, 3);
        var journal = nBank.ExportReleaseJournal();
        GD.Print($"FOLEYPARITY48 SHORT-THEN-LONG ended={endedAfterTotal} tick1002 released={relC} accepted={accC} variant={varC}/{refC.variant} hash={hashC}/{refC.hash} {Shape(nPool)} journal={Journal(journal)}");
        Check("SHORT total pause then ends voice: tick1002 releases slot0 and accepts pitch+Rand(3), expected variant2/hash",
            endedAfterTotal && relC == 1 && accC && varC == 2 && varC == refC.variant && hashC == refC.hash &&
            nPool.Starts.SequenceEqual(new[] { 1002 }), $"released={relC} variant={varC}/2 hash={hashC}/{refC.hash} {Shape(nPool)}");
        Check("SHORT journal only records ordinal2 release, never ordinal1 (still-playing at first unpause was not released)",
            journal.Count == 1 && journal[0].FoleyType == 1 && journal[0].TypeRequestIndex == 2 && journal[0].SlotMask == 1, Journal(journal));

        var rBank = d.NewFoleyBank(); d.ConfigureFoleyReplay(rBank, journal);
        var rRngA = new Mt19937(0x463AU); d.PlayCueWithBoardRandom("hit", rRngA, 1000, audible: false, bank: rBank);
        var rPool = rBank.GetPool(1);
        var rRngB = new Mt19937(0x463BU); d.PlayCueWithBoardRandom("hit", rRngB, 1001, audible: false, bank: rBank);
        bool rAccB = d.LastFoleyStarted; ulong rHashB = rRngB.StateHash(); int rRelB = d.LastFoleyReleasedFinished;
        var rRngC = new Mt19937(0x463CU); d.PlayCueWithBoardRandom("hit", rRngC, 1002, audible: false, bank: rBank);
        int rRelC = d.LastFoleyReleasedFinished; bool rAccC = d.LastFoleyStarted && d.LastFoleyVariantDrawn;
        int rVarC = d.LastFoleyVariant; ulong rHashC = rRngC.StateHash();
        Check("SHORT journal-fed silent replay: tick1001 blocked like normal, tick1002 releases+accepts, hashes/variants/shape equal",
            rRelB == 0 && !rAccB && rHashB == hashB && rRelC == 1 && rAccC && rHashC == hashC && rVarC == varC && SameShape(nPool, rPool),
            $"1001 replay={rHashB}/{hashB} accepted={rAccB} | 1002 replay={rHashC}/{hashC} variant={rVarC}/{varC} replayShape={Shape(rPool)}");
        d.ReleaseFoleyBank(nBank); d.ReleaseFoleyBank(rBank);
    }

    // D. CriticR47PauseProbe mixed 1.3s pause: only ended slots are released; still-Playing slots stay untouched.
    private async Task MixedPauseJournal(AudioDirector d)
    {
        var nBank = d.NewFoleyBank(); var nRng = new Mt19937(0x77A17U);
        for (var i = 0; i < 8; i++) d.PlayCueWithBoardRandom("zombie_groan", nRng, 9000 + 10 * i, audible: true, bank: nBank);
        var nPool = nBank.GetPool(11);
        GetTree().Paused = true; long t0 = (long)Time.GetTicksMsec(); await WaitUntil(t0, 1300);
        bool[] ended = nPool.Voices.Select(v => !v.Playing).ToArray();
        int endedMask = 0; for (var i = 0; i < ended.Length; i++) if (ended[i]) endedMask |= 1 << i;
        int nEnded = ended.Count(x => x);
        GetTree().Paused = false;
        var refN = nRng.Clone(); var nExpectedVariant = refN.NextBelow(6);
        d.PlayCueWithBoardRandom("zombie_groan", nRng, 9080, audible: true, bank: nBank);
        int nReleased = d.LastFoleyReleasedFinished; bool nAccepted = d.LastFoleyStarted && d.LastFoleyVariantDrawn;
        int nVariant = d.LastFoleyVariant; ulong nHash = nRng.StateHash();
        var journal = nBank.ExportReleaseJournal();
        bool survivorsOk = true;
        for (var i = 0; i < 8; i++)
        {
            if (ended[i]) { if (i == Array.IndexOf(ended, true)) survivorsOk &= nPool.Starts[i] == 9080; else survivorsOk &= nPool.Starts[i] == int.MinValue; }
            else survivorsOk &= nPool.Starts[i] == 9000 + 10 * i && nPool.ExpiresAt[i] == 9000 + 10 * i + nPool.Lifetimes[i] && nPool.IsSounded(i);
        }
        GD.Print($"FOLEYPARITY48 MIXED ended=[{string.Join(",", ended.Select(e => e ? 1 : 0))}] endedCount={nEnded} mask=0x{endedMask:X2} released={nReleased} accepted={nAccepted} variant={nVariant}/{nExpectedVariant} hash={nHash}/{refN.StateHash()} {Shape(nPool)} journal={Journal(journal)}");
        Check("MIXED normal: pause boundary releases exactly the slots observed !Playing, keeps still-Playing originals, accepts into first ended slot with one Rand(6)",
            nEnded > 0 && nEnded < 8 && nReleased == nEnded && nAccepted && nVariant == nExpectedVariant && nHash == refN.StateHash() &&
            survivorsOk && nPool.Starts[Array.IndexOf(ended, true)] == 9080 && nPool.ActiveCount(9080) == 8 - nEnded + 1,
            $"endedCount={nEnded} released={nReleased} variant={nVariant}/{nExpectedVariant} hash={nHash}/{refN.StateHash()} {Shape(nPool)}");
        Check("MIXED journal mask equals the real ended-slot mask (no all-or-nothing release)",
            journal.Count == 1 && journal[0].FoleyType == 11 && journal[0].TypeRequestIndex == 8 && journal[0].SlotMask == endedMask,
            $"journal={Journal(journal)} endedMask=0x{endedMask:X2}");

        var rBank = d.NewFoleyBank(); d.ConfigureFoleyReplay(rBank, journal);
        var rRng = new Mt19937(0x77A17U);
        for (var i = 0; i < 8; i++) d.PlayCueWithBoardRandom("zombie_groan", rRng, 9000 + 10 * i, audible: false, bank: rBank);
        var rPool = rBank.GetPool(11);
        d.PlayCueWithBoardRandom("zombie_groan", rRng, 9080, audible: false, bank: rBank);
        int rReleased = d.LastFoleyReleasedFinished; bool rAccepted = d.LastFoleyStarted && d.LastFoleyVariantDrawn;
        int rVariant = d.LastFoleyVariant; ulong rHash = rRng.StateHash();
        Check("MIXED normal == journal-fed silent replay: same released count, variant/hash, and pool shape (survivors preserved at same slots)",
            rReleased == nEnded && rAccepted && rVariant == nVariant && rHash == nHash && SameShape(nPool, rPool) && rPool.Starts[Array.IndexOf(ended, true)] == 9080,
            $"normal={nHash}/{nVariant} replay={rHash}/{rVariant} released={rReleased}/{nEnded} replay={Shape(rPool)}");
        d.ReleaseFoleyBank(nBank); d.ReleaseFoleyBank(rBank);
    }

    // E. CriticR47NoPauseProbe: shoot seed0x1235 tick0, life10, real Playing=false can precede tick9 boundary (90ms).
    private async Task NoPauseShortClipBoundary(AudioDirector d)
    {
        const uint seedA = 0x1235U;
        for (var attempt = 0; attempt < 4; attempt++)
        {
            var bank = d.NewFoleyBank(); var rngA = new Mt19937(seedA);
            long t0 = (long)Time.GetTicksMsec();
            d.PlayCueWithBoardRandom("shoot", rngA, 0, audible: true, bank: bank);
            var pool = bank.GetPool(3); var v = pool.Voices[0]; int life = d.LastFoleyLifetimeUpdates;
            long endElapsed = -1;
            while ((long)Time.GetTicksMsec() - t0 < 300)
            {
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                if (!v.Playing) { endElapsed = (long)Time.GetTicksMsec() - t0; break; }
            }
            long boundaryMs = (life - 1) * 10L;
            while ((long)Time.GetTicksMsec() - t0 < boundaryMs) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            long requestElapsed = (long)Time.GetTicksMsec() - t0;
            if (endElapsed < 0 || endElapsed > boundaryMs || v.Playing || requestElapsed < boundaryMs)
            {
                GD.Print($"FOLEYPARITY48 NOPAUSE attempt{attempt} skipped: realEndMs={endElapsed} boundaryMs={boundaryMs} requestElapsedMs={requestElapsed} playing={v.Playing}");
                d.ReleaseFoleyBank(bank);
                if (attempt == 3) Check("NOPAUSE short shoot: could observe real Playing=false before tick L-1 boundary", false, $"last endMs={endElapsed} boundaryMs={boundaryMs}");
                continue;
            }
            int tick = life - 1;
            uint seedB = 0x9999U + (uint)attempt;
            var rngB = new Mt19937(seedB); var refB = new Mt19937(seedB);
            var expectedPitch = (float)refB.NextFloatRange(10.0);
            d.PlayCueWithBoardRandom("shoot", rngB, tick, audible: true, bank: bank);
            bool nAccepted = d.LastFoleyStarted; bool nVarDrawn = d.LastFoleyVariantDrawn; bool nPitchDrawn = d.LastFoleyPitchDrawn;
            int nReleased = d.LastFoleyReleasedFinished; ulong nHash = rngB.StateHash();
            var journal = bank.ExportReleaseJournal();
            GD.Print($"FOLEYPARITY48 NOPAUSE attempt{attempt} life={life} realEndMs={endElapsed} boundaryMs={boundaryMs} requestMs={requestElapsed} playingBefore={v.Playing} tick={tick} audible: released={nReleased} started={nAccepted} pitchDrawn={nPitchDrawn} variantDrawn={nVarDrawn} hash={nHash}/{refB.StateHash()} journal={Journal(journal)}");
            Check("NOPAUSE tick L-1 audible short shoot: real Playing=false before tick boundary does NOT release; guard rejects, only wrapper pitch consumed, hash equals pitch-only reference",
                !nAccepted && !nVarDrawn && nPitchDrawn && nReleased == 0 && nHash == refB.StateHash() && journal.Count == 0 &&
                pool.Starts[0] == 0 && pool.IsActive(0, tick), $"released={nReleased} started={nAccepted} hash={nHash}/{refB.StateHash()} journal={Journal(journal)}");

            var rBank = d.NewFoleyBank();
            d.ConfigureFoleyReplay(rBank, journal);
            var rrA = new Mt19937(seedA); d.PlayCueWithBoardRandom("shoot", rrA, 0, audible: false, bank: rBank);
            var rPool = rBank.GetPool(3);
            var rB = new Mt19937(seedB); d.PlayCueWithBoardRandom("shoot", rB, tick, audible: false, bank: rBank);
            bool rAccepted = d.LastFoleyStarted; bool rVarDrawn = d.LastFoleyVariantDrawn;
            ulong rHash = rB.StateHash();
            Check("NOPAUSE tick L-1 silent replay (empty journal) equals normal audible: both blocked, same hash, active at tick9",
                !rAccepted && !rVarDrawn && rHash == nHash && rHash == refB.StateHash() && SameShape(pool, rPool) && rPool.IsActive(0, tick),
                $"normal={nHash} replay={rHash} startedNormal={nAccepted} startedReplay={rAccepted} replay={Shape(rPool)}");

            uint seedC = 0xAAAAU + (uint)attempt;
            var nC = new Mt19937(seedC); var refC = new Mt19937(seedC);
            var pC = (float)refC.NextFloatRange(10.0); var vC = refC.NextBelow(4);
            d.PlayCueWithBoardRandom("shoot", nC, life, audible: true, bank: bank);
            bool nAccC = d.LastFoleyStarted && d.LastFoleyVariantDrawn; int nVariantC = d.LastFoleyVariant;
            ulong nHashC = nC.StateHash(); int relC = d.LastFoleyReleasedFinished;
            var rC = new Mt19937(seedC); d.PlayCueWithBoardRandom("shoot", rC, life, audible: false, bank: rBank);
            bool rAccC = d.LastFoleyStarted && d.LastFoleyVariantDrawn; int rVariantC = d.LastFoleyVariant;
            ulong rHashC = rC.StateHash(); int rRelC = d.LastFoleyReleasedFinished;
            Check("NOPAUSE tick L (model expiry=10) audible and silent replay both accept into slot0, draw pitch+Rand(4), same variant/hash/shape",
                nAccC && nVariantC == vC && nHashC == refC.StateHash() && rAccC && rVariantC == nVariantC && rHashC == nHashC && SameShape(pool, rPool) && pool.Starts[0] == life && rPool.Starts[0] == life,
                $"tick={life} nHash={nHashC}/{refC.StateHash()} rHash={rHashC} variant={nVariantC}/{vC} relNormal={relC} relReplay={rRelC} shape={Shape(pool)}");
            d.ReleaseFoleyBank(bank); d.ReleaseFoleyBank(rBank);
            return;
        }
    }

    // F. P3: StopAllSfx must stop and deactivate Foley players in per-board banks too; replay journal stays consistent.
    private async Task StopAllSfxFoleys(AudioDirector d)
    {
        var aBank = d.NewFoleyBank(); var bBank = d.NewFoleyBank();
        d.PlayCueWithBoardRandom("hit", new Mt19937(0x1234U), 0, audible: true, bank: aBank);
        d.PlayCueWithBoardRandom("hit", new Mt19937(0x463AU), 1000, audible: true, bank: bBank);
        var aPool = aBank.GetPool(1); var bPool = bBank.GetPool(1);
        bool before = aPool.Voices[0].Playing && bPool.Voices[0].Playing && aPool.ActiveCount(0) == 1 && bPool.ActiveCount(1000) == 1;
        d.StopAllSfx();
        bool stopped = aPool.Voices.All(v => !v.Playing) && bPool.Voices.All(v => !v.Playing);
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        bool inactive = aPool.ActiveCount(0) == 0 && aPool.ActiveCount(1041) == 0 && bPool.ActiveCount(1000) == 0 && bPool.ActiveCount(1001) == 0;
        bool flags = aPool.Sounded.All(x => !x) && bPool.Sounded.All(x => !x) && aPool.PendingRelease.All(x => !x) && aPool.PauseCandidate.All(x => !x);
        GD.Print($"FOLEYPARITY48 STOPALL before={before} stopped={stopped} inactive={inactive} flags={flags} a={Shape(aPool)} b={Shape(bPool)}");
        Check("STOPALL StopAllSfx stops every per-board Foley player and clears tick-active/pending/sounded state",
            before && stopped && inactive && flags, $"before={before} stopped={stopped} inactive={inactive} flags={flags}");

        var rng = new Mt19937(0x7777U); var refN = new Mt19937(0x7777U);
        refN.NextFloatRange(10.0); // hit wrapper pitchRange=10 is drawn before Rand(3)
        var expVariant = refN.NextBelow(3);
        d.PlayCueWithBoardRandom("hit", rng, 1, audible: true, bank: aBank);
        bool accepted = d.LastFoleyStarted && d.LastFoleyVariantDrawn; int variant = d.LastFoleyVariant;
        ulong normalHash = rng.StateHash();
        var journal = aBank.ExportReleaseJournal();
        GD.Print($"FOLEYPARITY48 STOPALL-NEXT accepted={accepted} variant={variant}/{expVariant} hash={normalHash}/{refN.StateHash()} {Shape(aPool)} journal={Journal(journal)}");
        Check("STOPALL next request after StopAllSfx is accepted into slot0 (stopped voice no longer blocks guard or occupies slot) with exact Rand(3)",
            accepted && variant == expVariant && normalHash == refN.StateHash() && aPool.Starts[0] == 1,
            $"accepted={accepted} variant={variant}/{expVariant} hash={normalHash}/{refN.StateHash()} {Shape(aPool)}");
        var rBank = d.NewFoleyBank(); d.ConfigureFoleyReplay(rBank, journal);
        d.PlayCueWithBoardRandom("hit", new Mt19937(0x1234U), 0, audible: false, bank: rBank);
        var rr = new Mt19937(0x7777U); d.PlayCueWithBoardRandom("hit", rr, 1, audible: false, bank: rBank);
        bool rAccepted = d.LastFoleyStarted && d.LastFoleyVariantDrawn; int rVariant = d.LastFoleyVariant; ulong rHash = rr.StateHash();
        Check("STOPALL recorded release directive lets silent replay match: same accepted variant/hash/pool shape",
            rAccepted && rVariant == variant && rHash == normalHash && SameShape(aPool, rBank.GetPool(1)),
            $"normal={normalHash}/{variant} replay={rHash}/{rVariant} shape={Shape(rBank.GetPool(1))}");
        d.ReleaseFoleyBank(aBank); d.ReleaseFoleyBank(bBank); d.ReleaseFoleyBank(rBank);
    }
}
