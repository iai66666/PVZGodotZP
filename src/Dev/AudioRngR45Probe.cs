using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.Level;
using PVZGodotZP.UI.Audio;
using PVZGodotZP.UI.Menus;

namespace PVZGodotZP.Dev;

/// <summary>
/// r45 audiorng probe: (1) FoleyCueTable / AudioDirector.Cues metadata vs local table;
/// (2) real AudioDirector shared-RNG Foley plan for every row: pitch before core, candidate
/// count/order (THROW weight 3:1), negative pitch ranges, per-type alias pool/guard,
/// loop+one-at-a-time FOLEY_DIGGER, and audible:false replay muting still consuming tokens;
/// (3) full CriticA2ResumeProbe scenario: normal vs resumed replay next tokens/StateHash equal
/// after replay, no divergence in 5000 further ticks, then real bridge PlayCue(hit) draws;
/// (4) real projectile impact through LevelRuntime.SpawnProjectile/Step: hit = 2 tokens
/// (RandFloat(10)+Rand(3)), cone = plastichit(2 tokens)+hit(2 tokens), exact stream boundary.
/// </summary>
public partial class AudioRngR45Probe : Node2D
{
    private int _checks;
    private int _failures;

    private void Check(string name, bool ok, string detail = "")
    {
        _checks++;
        if (!ok) _failures++;
        var line = "AUDIORNG45 " + (ok ? "PASS " : "FAIL ") + name + (detail.Length > 0 ? " | " + detail : "");
        GD.Print(line);
        if (!ok) GD.PrintErr(line);
    }

    private static string Next3(Mt19937 rng)
    {
        var c = rng.Clone();
        return string.Join(",", Enumerable.Range(0, 3).Select(_ => c.NextUInt32().ToString()));
    }

    private static bool SameNext(Mt19937 a, Mt19937 b) => a.Clone().NextUInt32() == b.Clone().NextUInt32();

    private static float ExpectedPitch(Mt19937 reference, float range) =>
        (float)(reference.NextUInt31() / 2147483647.0 * range);

    public override void _Ready()
    {
        try
        {
            var assets = new LevelAssets();
            var data = GameDataLoader.LoadEmbedded();
            var director = AudioDirector.Instance;
            Check("AudioDirector autoload present", director is not null);
            if (director is not null)
            {
                RunCueTable(director);
                RunAllCatalogPlans(director);
                RunPlanChecks(director);
            }
            RunResumeScenario(assets, data);
            RunRealHitScenario(assets, data, "Z_01", new[] { "hit" }, 2);
            RunRealHitScenario(assets, data, "Z_02", new[] { "plastichit", "hit" }, 4);
        }
        catch (Exception ex)
        {
            _failures++;
            GD.PrintErr("AUDIORNG45 EXCEPTION " + ex);
        }
        GD.Print($"AUDIORNG45 SUMMARY checks={_checks} failures={_failures}");
        GetTree().Quit(_failures == 0 && _checks > 0 ? 0 : 1);
    }

    private void RunCueTable(AudioDirector director)
    {
        var cues = typeof(AudioDirector).GetField("Cues", BindingFlags.NonPublic | BindingFlags.Static)?.GetValue(null) as IDictionary;
        Check("AudioDirector.Cues table found", cues is not null);
        if (cues is null) return;
        var bad = new List<string>();
        foreach (var pair in FoleyCueTable.All)
        {
            var cue = pair.Key; var spec = pair.Value;
            if (!cues.Contains(cue)) { bad.Add(cue + ":missing"); continue; }
            var def = cues[cue]!; var t = def.GetType();
            var files = t.GetProperty("Files")!.GetValue(def) as string[] ?? Array.Empty<string>();
            var foley = (bool)t.GetProperty("Foley")!.GetValue(def)!;
            var type = (int)t.GetProperty("FoleyType")!.GetValue(def)!;
            var pitch = (float)t.GetProperty("PitchSemitonesUp")!.GetValue(def)!;
            var before = (bool)t.GetProperty("FoleyPitchBeforeCore")!.GetValue(def)!;
            var vol = (float)t.GetProperty("VolumeDb")!.GetValue(def)!;
            var jitter = (float)t.GetProperty("PitchJitter")!.GetValue(def)!;
            if (!files.SequenceEqual(spec.Candidates) || !foley || type != spec.FoleyType ||
                MathF.Abs(pitch - spec.PitchRange) > 1e-6f || before != spec.PitchBeforeCore ||
                MathF.Abs(vol) > 1e-6f || MathF.Abs(jitter) > 1e-6f)
                bad.Add(cue);
        }
        Check($"r45 all {FoleyCueTable.All.Count} catalog cues registered in AudioDirector.Cues with exact type/candidates/pitchRange/preCore/0dB",
            bad.Count == 0, bad.Count == 0 ? "" : "bad=[" + string.Join(",", bad) + "]");
        var nonFoley = new[] { "ready", "gulp", "potato_mine", "bowling", "bowlingimpact2", "wave_started", "huge_wave", "lose", "card", "pause", "button" };
        var wrong = new List<string>();
        foreach (var cue in nonFoley)
        {
            if (!cues.Contains(cue)) { wrong.Add(cue + ":missing"); continue; }
            var def = cues[cue]!;
            if ((bool)def.GetType().GetProperty("Foley")!.GetValue(def)! || FoleyCueTable.TryGet(cue, out _)) wrong.Add(cue);
        }
        Check("non-Foley PlaySample/UI rows stay outside FoleyCueTable (private RNG path)", wrong.Count == 0, string.Join(",", wrong));
        var missing = new SortedSet<string>();
        foreach (var spec in FoleyCueTable.All.Values)
            foreach (var file in spec.Candidates.Distinct())
            {
                var path = director.ResolveSfxPath(file);
                if (string.IsNullOrEmpty(path) || !File.Exists(path)) missing.Add(file);
            }
        Check("every Foley candidate file resolves under registered asset roots", missing.Count == 0, string.Join(",", missing));
        // Files must be unique per original type and alias specs shared, not duplicated.
        Check("hit/splat/mower_splat are one shared FOLEY_SPLAT spec (type 1)",
            ReferenceEquals(FoleyCueTable.Get("hit"), FoleyCueTable.Get("splat")) &&
            ReferenceEquals(FoleyCueTable.Get("hit"), FoleyCueTable.Get("mower_splat")));
    }

    private void RunAllCatalogPlans(AudioDirector director)
    {
        var bad = new List<string>();
        foreach (var pair in FoleyCueTable.All)
        {
            var cue = pair.Key; var spec = pair.Value;
            var bank = director.NewFoleyBank();
            var rng = new Mt19937(0xC47A100u + (uint)spec.FoleyType);
            var reference = new Mt19937(0xC47A100u + (uint)spec.FoleyType);
            var expectPitchDrawn = spec.PitchBeforeCore && spec.PitchRange != 0f;
            var expectedPitch = expectPitchDrawn ? ExpectedPitch(reference, spec.PitchRange) : 0f;
            var expectedVariant = reference.NextBelow(spec.VariantCount);
            director.PlayCueWithBoardRandom(cue, rng, 5000, audible: true, bank: bank);
            var pool = bank.GetPool(spec.FoleyType);
            var voice = pool.Voices.FirstOrDefault();
            // r46: FOLEY_WINMUSIC flags 0x08 uses MusicVolume/SfxVolume (0x515460); other rows 0 dB.
            var expectedDb = spec.UsesMusicVolume
                ? FoleyRules.UsesMusicVolumeDb(MenuSettings.MusicVolume, MenuSettings.SfxVolume)
                : 0f;
            var expectedLife = voice is null || voice.Stream is null ? -1 : FoleyRules.VoiceLifeUpdates(voice.Stream.GetLength(), voice.PitchScale);
            var expectedExpire = FoleyRules.SlotExpiresAt(5000, expectedLife, spec.Loop);
            var ok = director.LastFoleyCue == cue && director.LastFoleyStarted &&
                     director.LastFoleyPitchDrawn == expectPitchDrawn &&
                     MathF.Abs(director.LastFoleyPitchSemitones - expectedPitch) < 1e-4f &&
                     director.LastFoleyVariantDrawn && director.LastFoleyVariant == expectedVariant &&
                     director.LastFoleyFile == spec.Candidates[expectedVariant] &&
                     SameNext(rng, reference) && pool.Voices.Count == 1 && pool.Starts.SequenceEqual(new[] { 5000 }) &&
                     voice is not null && voice.Stream is not null && voice.Playing &&
                     expectedLife >= 1 && pool.Lifetimes.SequenceEqual(new[] { expectedLife }) &&
                     pool.ExpiresAt.SequenceEqual(new[] { expectedExpire }) && pool.Looping.SequenceEqual(new[] { spec.Loop }) &&
                     pool.MusicVolume.SequenceEqual(new[] { spec.UsesMusicVolume }) && pool.IsActive(0, 5000) &&
                     MathF.Abs(voice.VolumeDb - expectedDb) < 1e-3f &&
                     MathF.Abs(director.LastFoleyVolumeDb - expectedDb) < 1e-3f &&
                     director.LastFoleyExpiresAt == expectedExpire && director.LastFoleyLifetimeUpdates == expectedLife &&
                     MathF.Abs(voice.PitchScale - FoleyRules.PitchScale(expectedPitch)) < 1e-4f;
            if (!ok) bad.Add($"{cue}(type={spec.FoleyType},pitch={director.LastFoleyPitchSemitones}/{expectedPitch},variant={director.LastFoleyVariant}/{expectedVariant},file={director.LastFoleyFile},voices={pool.Voices.Count},started={director.LastFoleyStarted},volDb={voice?.VolumeDb:F2}/{expectedDb:F2},life={expectedLife}/{director.LastFoleyLifetimeUpdates},expire={expectedExpire}/{director.LastFoleyExpiresAt},next={SameNext(rng, reference)})");
        }
        Check($"r46 every catalog row: exact pitch+candidate draws on a fresh bank, real stream playing at its Foley gain, tick lifetime scheduled",
            bad.Count == 0, bad.Count == 0 ? $"rows={FoleyCueTable.All.Count}" : string.Join(" ; ", bad.Take(6)));
    }

    private void RunPlanChecks(AudioDirector director)
    {
        // ---- FOLEY_SPLAT hit: RandFloat(10) then Rand(3); aliases share type-1 pool/guard ----
        var hit = FoleyCueTable.Get("hit");
        var bank = director.NewFoleyBank();
        var rng = new Mt19937(0x45A1u); var reference = new Mt19937(0x45A1u);
        var expectedPitch = ExpectedPitch(reference, 10f);
        var expectedVariant = reference.NextBelow(3);
        var beforeHash = rng.StateHash();
        director.PlayCueWithBoardRandom("hit", rng, 1000, audible: true, bank: bank);
        var afterHash = rng.StateHash();
        var pool1 = bank.GetPool(1);
        Check("r45 hit accepted: shared RandFloat(10) then Rand(3), file=splat[variant], type-1 bank slot0 start 1000",
            director.LastFoleyCue == "hit" && director.LastFoleyStarted && director.LastFoleyPitchDrawn &&
            MathF.Abs(director.LastFoleyPitchSemitones - expectedPitch) < 1e-4f &&
            director.LastFoleyVariantDrawn && director.LastFoleyVariant == expectedVariant &&
            director.LastFoleyFile == hit.Candidates[expectedVariant] &&
            director.LastFoleyRngHashBefore == beforeHash && director.LastFoleyRngHashAfter == afterHash &&
            SameNext(rng, reference) && pool1.Voices.Count == 1 && pool1.Starts.SequenceEqual(new[] { 1000 }) &&
            pool1.Voices[0].Playing && MathF.Abs(pool1.Voices[0].VolumeDb) < 1e-4f &&
            MathF.Abs(pool1.Voices[0].PitchScale - FoleyRules.PitchScale(expectedPitch)) < 1e-4f,
            $"pitch={director.LastFoleyPitchSemitones:F5}/{expectedPitch:F5} variant={director.LastFoleyVariant}/{expectedVariant} file={director.LastFoleyFile} voices={pool1.Voices.Count}");

        var rngBlocked = new Mt19937(0x45A2u); var refBlocked = new Mt19937(0x45A2u);
        var pitchBlocked = ExpectedPitch(refBlocked, 10f);
        director.PlayCueWithBoardRandom("mower_splat", rngBlocked, 1005, audible: true, bank: bank);
        var refNextAfterBlocked = refBlocked.NextUInt32();
        Check("r45 alias mower_splat at delta5 on same type-1 pool: guard blocks Rand(3) but wrapper RandFloat(10) still consumed",
            director.LastFoleyCue == "mower_splat" && !director.LastFoleyStarted && director.LastFoleyPitchDrawn &&
            MathF.Abs(director.LastFoleyPitchSemitones - pitchBlocked) < 1e-4f &&
            !director.LastFoleyVariantDrawn && director.LastFoleyVariant == -1 &&
            pool1.Voices.Count == 1 && pool1.Starts.SequenceEqual(new[] { 1000 }) &&
            rngBlocked.NextUInt32() == refNextAfterBlocked,
            $"pitch={director.LastFoleyPitchSemitones:F5}/{pitchBlocked:F5} variantDrawn={director.LastFoleyVariantDrawn} voices={pool1.Voices.Count}");

        var rngAdmit = new Mt19937(0x45A3u); var refAdmit = new Mt19937(0x45A3u);
        var pitchAdmit = ExpectedPitch(refAdmit, 10f); var variantAdmit = refAdmit.NextBelow(3);
        director.PlayCueWithBoardRandom("splat", rngAdmit, 1010, audible: true, bank: bank);
        Check("r45 alias splat at delta10 admitted on second type-1 slot: pitch+Rand(3), starts [1000,1010]",
            director.LastFoleyCue == "splat" && director.LastFoleyStarted && director.LastFoleyVariant == variantAdmit &&
            director.LastFoleyFile == hit.Candidates[variantAdmit] &&
            MathF.Abs(director.LastFoleyPitchSemitones - pitchAdmit) < 1e-4f &&
            SameNext(rngAdmit, refAdmit) && pool1.Voices.Count == 2 && pool1.Starts.SequenceEqual(new[] { 1000, 1010 }),
            $"variant={director.LastFoleyVariant}/{variantAdmit} voices={pool1.Voices.Count} starts=[{string.Join(",", pool1.Starts)}]");

        // ---- plastichit / shield_hit distinct types, pitch 5/10, 2 candidates ----
        foreach (var (cue, range) in new[] { ("plastichit", 5f), ("shield_hit", 10f) })
        {
            var spec = FoleyCueTable.Get(cue);
            var b = director.NewFoleyBank();
            var r = new Mt19937(0x45B000u + (uint)spec.FoleyType); var rf = new Mt19937(0x45B000u + (uint)spec.FoleyType);
            var p = ExpectedPitch(rf, range); var v = rf.NextBelow(2);
            director.PlayCueWithBoardRandom(cue, r, 1200, audible: true, bank: b);
            Check($"r45 {cue}: type {spec.FoleyType} RandFloat({range:F0}) then Rand(2) on own 8-slot bank, 0 dB",
                director.LastFoleyCue == cue && director.LastFoleyStarted && director.LastFoleyVariant == v &&
                director.LastFoleyFile == spec.Candidates[v] && MathF.Abs(director.LastFoleyPitchSemitones - p) < 1e-4f &&
                SameNext(r, rf) && b.GetPool(spec.FoleyType).Voices.Count == 1 &&
                MathF.Abs(b.GetPool(spec.FoleyType).Voices[0].VolumeDb) < 1e-4f,
                $"type={spec.FoleyType} pitch={director.LastFoleyPitchSemitones:F5}/{p:F5} variant={director.LastFoleyVariant}/{v} file={director.LastFoleyFile}");
        }

        // ---- negative pitch ranges: local RandFloat(-3/-2) pitches DOWN and draws one token before core ----
        foreach (var (cue, range) in new[] { ("bowlingimpact", -3f), ("bigchomp", -2f), ("newspaper_rip", -2f) })
        {
            var spec = FoleyCueTable.Get(cue);
            var b = director.NewFoleyBank();
            var r = new Mt19937(0x45C000u + (uint)spec.FoleyType); var rf = new Mt19937(0x45C000u + (uint)spec.FoleyType);
            var p = ExpectedPitch(rf, range); var v = rf.NextBelow(spec.VariantCount);
            director.PlayCueWithBoardRandom(cue, r, 1300, audible: true, bank: b);
            var voice = b.GetPool(spec.FoleyType).Voices.FirstOrDefault();
            Check($"r45 {cue}: negative pitchRange {range:F0} -> RandFloat before core (<0) + Rand({spec.VariantCount}), exact stream",
                p < 0f && director.LastFoleyCue == cue && director.LastFoleyStarted && director.LastFoleyPitchDrawn &&
                MathF.Abs(director.LastFoleyPitchSemitones - p) < 1e-4f && director.LastFoleyVariant == v &&
                director.LastFoleyFile == spec.Candidates[v] && SameNext(r, rf) &&
                voice is not null && voice.PitchScale < 1f &&
                MathF.Abs(voice.PitchScale - FoleyRules.PitchScale(p)) < 1e-4f,
                $"pitch={director.LastFoleyPitchSemitones:F5}/{p:F5} scale={voice?.PitchScale:F5} variant={director.LastFoleyVariant}/{v}");
        }

        // ---- FOLEY_THROW candidate weighting: Rand(4) index 3 -> throw2.ogg, indices 0..2 -> throw.ogg ----
        uint throwSeed = 1;
        for (; throwSeed < 200; throwSeed++)
        {
            var probe = new Mt19937(throwSeed); probe.NextUInt31();
            if (probe.NextBelow(4) == 3) break;
        }
        var tb = director.NewFoleyBank(); var tr = new Mt19937(throwSeed);
        director.PlayCueWithBoardRandom("shoot", tr, 1400, audible: true, bank: tb);
        Check("r45 shoot/FOLEY_THROW: Rand(4) candidate index 3 maps to throw2.ogg (original 3x throw + throw2 array)",
            director.LastFoleyVariant == 3 && director.LastFoleyFile == "throw2.ogg",
            $"seed={throwSeed} variant={director.LastFoleyVariant} file={director.LastFoleyFile}");

        // ---- pitchRange 0 rows: no pitch draw, only Rand(1) ----
        var db = director.NewFoleyBank(); var dr = new Mt19937(0x45D0u); var drf = new Mt19937(0x45D0u);
        drf.NextBelow(1); // expected single Rand(1) variant token
        director.PlayCueWithBoardRandom("drop", dr, 1500, audible: true, bank: db);
        Check("r45 drop/FOLEY_DROP: pitchRange 0 -> no pitch draw, only Rand(1) tap2.ogg",
            director.LastFoleyCue == "drop" && !director.LastFoleyPitchDrawn && director.LastFoleyPitchSemitones == 0f &&
            director.LastFoleyVariantDrawn && director.LastFoleyVariant == 0 && director.LastFoleyFile == "tap2.ogg" &&
            SameNext(dr, drf) && db.GetPool(9).Voices.Count == 1, $"file={director.LastFoleyFile} variant={director.LastFoleyVariant}");

        // ---- audible:false (replay) still consumes identical tokens and keeps guard state, but no stream is started ----
        var mb = director.NewFoleyBank(); var mr = new Mt19937(0x45E0u); var mref = new Mt19937(0x45E0u);
        var mp = ExpectedPitch(mref, 10f); var mv = mref.NextBelow(3);
        director.PlayCueWithBoardRandom("hit", mr, 6000, audible: false, bank: mb);
        var mpool = mb.GetPool(1);
        var mclip = mpool.Voices[0].Stream!.GetLength();
        var mlife = FoleyRules.VoiceLifeUpdates(mclip, mpool.Voices[0].PitchScale);
        var mexpire = FoleyRules.SlotExpiresAt(6000, mlife, false);
        Check("r46 audible:false replay hit: same RandFloat(10)+Rand(3) stream and tick-scheduled type-1 slot at -80 dB, no wall-clock stream started",
            director.LastFoleyCue == "hit" && director.LastFoleyStarted && director.LastFoleyVariant == mv &&
            director.LastFoleyFile == hit.Candidates[mv] && MathF.Abs(director.LastFoleyPitchSemitones - mp) < 1e-4f &&
            SameNext(mr, mref) && mpool.Voices.Count == 1 && mpool.Starts.SequenceEqual(new[] { 6000 }) &&
            mpool.ExpiresAt.SequenceEqual(new[] { mexpire }) && mpool.Lifetimes.SequenceEqual(new[] { mlife }) &&
            mpool.ActiveCount(6000) == 1 && mpool.IsActive(0, (int)mexpire - 1) && !mpool.IsActive(0, (int)mexpire) &&
            !mpool.Voices[0].Playing && MathF.Abs(mpool.Voices[0].VolumeDb + 80f) < 0.01f &&
            !director.LastFoleyAudible && director.LastFoleyExpiresAt == mexpire && director.LastFoleyLifetimeUpdates == mlife,
            $"variant={director.LastFoleyVariant}/{mv} voices={mpool.Voices.Count} volDb={mpool.Voices[0].VolumeDb:F1} playing={mpool.Voices[0].Playing} life={mlife} expire={mexpire}");
        var mr2 = new Mt19937(0x45E1u); var mref2 = new Mt19937(0x45E1u);
        ExpectedPitch(mref2, 10f); mref2.NextBelow(3);
        director.PlayCueWithBoardRandom("hit", mr2, 6010, audible: true, bank: mb);
        Check("r46 replay-muted voice stays tick-active: next audible hit at delta10 uses slot2 at 0 dB and real Playing",
            director.LastFoleyStarted && mpool.Voices.Count == 2 && mpool.Starts.SequenceEqual(new[] { 6000, 6010 }) &&
            MathF.Abs(mpool.Voices[1].VolumeDb) < 1e-4f && SameNext(mr2, mref2) && mpool.Voices[1].Playing &&
            mpool.ActiveCount(6010) == 2 && mpool.IsActive(0, (int)mexpire - 1) && !mpool.IsActive(0, (int)mexpire),
            $"starts=[{string.Join(",", mpool.Starts)}] vol1={mpool.Voices[1].VolumeDb:F1} active6010={mpool.ActiveCount(6010)}");

        // ---- r46 R45A-01 oracle: 12 same-type hits spaced 10 ticks in a synchronous fast-forward loop ----
        // Every one is accepted (tick-scheduled lifetimes <= 53 ticks => at most 6 live in this pattern),
        // identical RNG stream to real-time spacing, and the slots go inactive purely by tick arithmetic.
        var fb = director.NewFoleyBank(); var fr = new Mt19937(0xB0B1u); var frref = new Mt19937(0xB0B1u);
        var fastAccepted = 0; var fastVariants = 0; var fastExact = true;
        for (var i = 0; i < 12; i++)
        {
            var tick = 1000 + 10 * i;
            ExpectedPitch(frref, 10f); frref.NextBelow(3);
            director.PlayCueWithBoardRandom("hit", fr, tick, audible: true, bank: fb);
            if (director.LastFoleyStarted) fastAccepted++;
            if (director.LastFoleyVariantDrawn) fastVariants++;
            fastExact &= director.LastFoleyStarted && director.LastFoleyVariantDrawn && director.LastFoleyPitchDrawn;
        }
        var fpool = fb.GetPool(1);
        var lastExpiry = fpool.ExpiresAt.Max();
        var activeAtEnd = fpool.ActiveCount(1110);
        Check("r46 synchronous fast-forward 12 hits at 1000..1110: all 12 accepted/variants drawn, exact RNG, <=6 live slots, all expire by tick schedule",
            fastExact && fastAccepted == 12 && fastVariants == 12 && SameNext(fr, frref) &&
            fpool.Voices.Count <= 6 && activeAtEnd > 0 && activeAtEnd <= 6 && fpool.ActiveCount((int)lastExpiry) == 0 &&
            fpool.IsActive(0, (int)lastExpiry) == false && fpool.Looping.All(x => !x) &&
            fpool.Lifetimes.All(x => x > 0 && x <= 53) && fpool.ExpiresAt.All(x => x > 1000 && x <= 1163),
            $"accepted={fastAccepted} variants={fastVariants} voices={fpool.Voices.Count} active1110={activeAtEnd} lastExpiry={lastExpiry} next={Next3(fr)}");

        // ---- FOLEY_DIGGER 0x21 flags 0x07: loop (no guard) + one-at-a-time (reuse => no Rand(1)) ----
        var gb = director.NewFoleyBank(); var gr = new Mt19937(0x45F0u); var grf = new Mt19937(0x45F0u);
        grf.NextBelow(1);
        director.PlayCueWithBoardRandom("foley_digger", gr, 2000, audible: true, bank: gb);
        var gpool = gb.GetPool(0x21);
        var diggerFirst = director.LastFoleyStarted && !director.LastFoleyReused && director.LastFoleyVariantDrawn &&
            gpool.Voices.Count == 1 && gpool.Starts.SequenceEqual(new[] { 2000 }) && SameNext(gr, grf);
        var gr2 = new Mt19937(0x45F1u); var grf2 = new Mt19937(0x45F1u);
        director.PlayCueWithBoardRandom("foley_digger", gr2, 2003, audible: true, bank: gb);
        Check("r45 foley_digger: first start draws Rand(1); live one-at-a-time reuse at delta3 draws nothing and refreshes start only",
            diggerFirst && director.LastFoleyReused && !director.LastFoleyStarted && !director.LastFoleyVariantDrawn &&
            !director.LastFoleyPitchDrawn && SameNext(gr2, grf2) && gpool.Voices.Count == 1 && gpool.Starts.SequenceEqual(new[] { 2003 }),
            $"first={diggerFirst} reused={director.LastFoleyReused} variantDrawn={director.LastFoleyVariantDrawn} starts=[{string.Join(",", gpool.Starts)}]");
    }

    private sealed class Rig { public required LevelRuntime R; public required ActorSceneBridge B; public required LevelAudioBridge A; public required Node2D Layer; }

    private Rig Make(LevelAssets assets, GameData data, LevelDefinition def, uint seed, bool defer, string tag)
    {
        var plan = LevelInterpreter.Interpret(def, data);
        var layer = new Node2D { Name = tag }; AddChild(layer);
        var bridge = new ActorSceneBridge(assets);
        var audio = new LevelAudioBridge(this);
        var runtime = new LevelRuntime(data, def, plan, assets, audio, bridge, layer, seed: seed, playerName: "AudioRngR45", deferStartupAudio: defer,
            chooserProfile: new SeedChooserProfile { Level = 8, Unlocks = new[] { "PEASHOOTER" } }, chooserPolicy: SeedChooserPolicyKind.UnlockCount);
        if (runtime.Phase == LevelPhase.Chooser) runtime.ConfirmChooser(new[] { "PEASHOOTER" });
        if (!defer)
        {
            var guard = 0;
            while (runtime.Phase != LevelPhase.Battle && guard++ < 3000) runtime.Step();
            if (runtime.Phase != LevelPhase.Battle) throw new Exception("normal rig did not reach Battle: " + runtime.Phase);
        }
        return new Rig { R = runtime, B = bridge, A = audio, Layer = layer };
    }

    private static LevelDefinition ResumeDefinition() => new()
    {
        SchemaVersion = LevelDefinition.CurrentSchemaVersion,
        Index = 1, Id = "a2-resume-probe", Area = 1, Sub = 1, Type = "adventure",
        Terrain = new LevelTerrainDefinition { Kind = "day", Rows = 1, PlayableRows = new List<int> { 0 } },
        StartingSun = 25,
        ReadySetPlant = new LevelReadySetPlantDefinition { Enabled = true, DurationTicks = 10 },
        SeedBank = new LevelSeedBankDefinition { Mode = "locked", Capacity = 1, Seeds = new List<string> { "PEASHOOTER" } },
        AllowedZombies = new List<string> { "ZOMBIE" },
        Waves = new LevelWavesDefinition
        {
            Mode = "script", Count = 1, FirstCountdown = 1,
            Script = new List<LevelScriptWaveDefinition> { new() { Countdown = 1, Flag = false, HugeWave = false, Zombies = new List<string> { "ZOMBIE" } } },
        },
    };

    private void RunResumeScenario(LevelAssets assets, GameData data)
    {
        var director = AudioDirector.Instance;
        var def = ResumeDefinition(); const uint seed = 20261216u;
        var normal = Make(assets, data, def, seed, false, "R45Normal");
        var groanCues = new[] { "zombie_groan", "zombie_brains" };
        var lim = 0;
        while (lim++ < 3000 && !normal.A.CueLog.Any(c => groanCues.Contains(c))) normal.R.Step();
        var normalTick = normal.R.Tick;
        var normalTokens = Next3(normal.R.Rng); var normalHash = normal.R.Rng.StateHash();
        GD.Print($"AUDIORNG45 RESUME normal tick={normalTick} tokens={normalTokens} hash={normalHash} cues={string.Join(",", normal.A.CueLog)}");
        Check("resume scenario: normal runtime reached first groan", normalTick > 0 && normal.A.CueLog.Any(c => groanCues.Contains(c)));
        var normalBank = normal.A.FoleyBank;
        AudioDirector.FoleyPool? normalPool11 = null;
        normalBank?.TryGetPool(11, out normalPool11);
        Check("resume scenario: normal runtime wrote groan into its own Foley bank at 0 dB with tick-scheduled expiry",
            normalPool11 is not null && normalPool11.Starts.SequenceEqual(new[] { normalTick }) &&
            normalPool11.Voices.Count == 1 && MathF.Abs(normalPool11.Voices[0].VolumeDb) < 1e-4f && normalPool11.Voices[0].Playing &&
            normalPool11.ActiveCount(normalTick) == 1 && normalPool11.Lifetimes.Count == 1 && normalPool11.Lifetimes[0] > 0 &&
            normalPool11.ExpiresAt[0] == FoleyRules.SlotExpiresAt(normalTick, normalPool11.Lifetimes[0], false) &&
            normalPool11.IsActive(0, (int)normalPool11.ExpiresAt[0] - 1) && !normalPool11.IsActive(0, (int)normalPool11.ExpiresAt[0]));
        if (!normal.R.TryCaptureMidlevelSnapshot(out var snap, out var capErr))
        {
            Check("resume scenario: snapshot captured", false, capErr);
            return;
        }
        var resumed = Make(assets, data, def, seed, true, "R45Resumed");
        var ok = resumed.R.ReplayMidlevelSnapshot(snap, out var err);
        var resumeTokens = Next3(resumed.R.Rng); var resumeHash = resumed.R.Rng.StateHash();
        GD.Print($"AUDIORNG45 RESUME replay ok={ok} err={err} tick={resumed.R.Tick}/{normalTick} tokens={resumeTokens} hash={resumeHash} cueLog={resumed.A.CueLog.Count}");
        Check("CriticA2ResumeProbe replay ok + same tick", ok && resumed.R.Tick == normalTick, err);
        Check("r45 replay RNG StateHash + next3 tokens identical to uninterrupted normal run",
            resumeHash == normalHash && resumeTokens == normalTokens, $"normal={normalHash}/{normalTokens} resumed={resumeHash}/{resumeTokens}");
        Check("r45 replay CueLog stays silent/empty while the muted Foley plan consumed the groan token",
            resumed.A.CueLog.Count == 0 && director is not null && director.LastFoleyCue == "zombie_groan" &&
            director.LastFoleyVariantDrawn && director.LastFoleyUpdateCount == normalTick);
        var resumedBank = resumed.A.FoleyBank;
        AudioDirector.FoleyPool? resumedPool11 = null;
        resumedBank?.TryGetPool(11, out resumedPool11);
        // r49 / R48A-01: replay itself is still muted, but FinishFoleyReplay now restores the
        // surviving originally-audible voice (Sounded + real stream at its remaining clip
        // position) so a later pause can resolve it like normal. The old assertion that the
        // completed replay bank must stay silent was the r48 bug; only bank identity/schedule are unchanged.
        Check("r49 replay used its own bank: surviving audible groan restored as Sounded+Playing at 0 dB with same start/lifetime/expiry schedule as normal (muted only during replay itself)",
            normalBank is not null && resumedBank is not null && !ReferenceEquals(normalBank, resumedBank) &&
            normalPool11 is not null && resumedPool11 is not null && resumedPool11.Starts.SequenceEqual(new[] { normalTick }) &&
            resumedPool11.Voices.Count == 1 && resumedPool11.Voices[0].Playing && resumedPool11.IsSounded(0) && MathF.Abs(resumedPool11.Voices[0].VolumeDb) < 1e-4f &&
            resumedPool11.ActiveCount(normalTick) == 1 && resumedPool11.Lifetimes.SequenceEqual(normalPool11.Lifetimes) &&
            resumedPool11.ExpiresAt.SequenceEqual(normalPool11.ExpiresAt) && resumedPool11.Looping.SequenceEqual(normalPool11.Looping) &&
            resumedPool11.MusicVolume.SequenceEqual(normalPool11.MusicVolume),
            resumedPool11 is null ? "no bank" : $"volDb={resumedPool11.Voices.FirstOrDefault()?.VolumeDb:F1} playing={resumedPool11.Voices.FirstOrDefault()?.Playing} starts=[{string.Join(",", resumedPool11.Starts)}] life=[{string.Join(",", resumedPool11.Lifetimes)}] active={resumedPool11.ActiveCount(normalTick)}");

        var first = -1; var detail = ""; var mismatchedHashes = 0;
        for (var i = 1; i <= 5000 && first < 0; i++)
        {
            var sunsBeforeN = normal.R.Suns.Count;
            normal.R.Step(); resumed.R.Step();
            var hSame = normal.R.Rng.StateHash() == resumed.R.Rng.StateHash();
            if (!hSame) mismatchedHashes++;
            if (!hSame || normal.R.Suns.Count != resumed.R.Suns.Count || normal.R.AliveZombieCount != resumed.R.AliveZombieCount ||
                normal.R.Phase != resumed.R.Phase || normal.R.SkySunCountdown != resumed.R.SkySunCountdown)
            {
                first = i;
                detail = $"delta={i} tick={normal.R.Tick}/{resumed.R.Tick} hashSame={hSame} suns={normal.R.Suns.Count}/{resumed.R.Suns.Count} alive={normal.R.AliveZombieCount}/{resumed.R.AliveZombieCount} phase={normal.R.Phase}/{resumed.R.Phase} skyCountdown={normal.R.SkySunCountdown}/{resumed.R.SkySunCountdown}";
                if (normal.R.Suns.Count > sunsBeforeN && resumed.R.Suns.Count > sunsBeforeN)
                    detail += $" newSunNormal=({normal.R.Suns[^1].X:F2},{normal.R.Suns[^1].Y:F2}) newSunResume=({resumed.R.Suns[^1].X:F2},{resumed.R.Suns[^1].Y:F2})";
            }
        }
        Check("r45 normal vs resumed replay: no RNG/Sun/SkySun/Phase divergence in 5000 further ticks",
            first < 0, first < 0 ? $"normalTick={normalTick} hash={normalHash}" : detail);
        if (first >= 0) GD.Print("AUDIORNG45 DIVERGENCE " + detail);

        // Critic's final check on the continued normal runtime: real LevelAudioBridge.PlayCue("hit")
        // must draw from the board RNG. By this tick the un-defended runtime has already won
        // (mower_splat is the FOLEY_SPLAT type-1 voice started at the frozen win Tick), so the
        // type-1 guard may legitimately block the variant: verify the exact 1-or-2 token plan.
        if (director is not null)
        {
            var beforeHash = normal.R.Rng.StateHash(); var beforeCues = normal.A.CueLog.Count;
            var refHit = normal.R.Rng.Clone();
            var expectedPitch = ExpectedPitch(refHit, 10f);
            normal.A.PlayCue("hit");
            var specHit = FoleyCueTable.Get("hit");
            var drawn = director.LastFoleyVariantDrawn;
            var expectedVariant = drawn ? refHit.NextBelow(3) : -1;
            var okTok = drawn
                ? director.LastFoleyVariant == expectedVariant && director.LastFoleyFile == specHit.Candidates[expectedVariant] && normal.R.Rng.StateHash() == refHit.StateHash()
                : director.LastFoleyVariant == -1 && director.LastFoleyFile.Length == 0 && normal.R.Rng.StateHash() == refHit.StateHash();
            Check("r45 real LevelAudioBridge.PlayCue('hit') after resume-continuation: logged, LastFoleyCue=hit, RandFloat(10) (+Rand(3) iff guard admits), exact board StateHash change",
                normal.A.CueLog.Count == beforeCues + 1 && normal.A.CueLog[^1] == "hit" && director.LastFoleyCue == "hit" &&
                director.LastFoleyPitchDrawn && MathF.Abs(director.LastFoleyPitchSemitones - expectedPitch) < 1e-4f &&
                director.LastFoleyRngHashBefore == beforeHash && normal.R.Rng.StateHash() != beforeHash && okTok &&
                SameNext(normal.R.Rng, refHit) && director.LastFoleyUpdateCount == normal.R.Tick,
                $"before={beforeHash} after={normal.R.Rng.StateHash()} expectedAfter={refHit.StateHash()} pitch={director.LastFoleyPitchSemitones:F5}/{expectedPitch:F5} variantDrawn={drawn} variant={director.LastFoleyVariant}/{expectedVariant} file={director.LastFoleyFile}");
        }
        normal.Layer.QueueFree(); resumed.Layer.QueueFree();

        // Fresh live runtime: real LevelAudioBridge.PlayCue("hit") at an empty type-1 bank is
        // accepted and consumes exactly RandFloat(10) then Rand(3); a same-tick second hit is
        // guard-blocked for the variant but still consumes the wrapper pitch token.
        var fresh = Make(assets, data, def, seed, false, "R45BridgeHit");
        if (director is not null)
        {
            var beforeHash = fresh.R.Rng.StateHash(); var beforeCues = fresh.A.CueLog.Count;
            var refHit = fresh.R.Rng.Clone();
            var expectedPitch = ExpectedPitch(refHit, 10f); var expectedVariant = refHit.NextBelow(3);
            fresh.A.PlayCue("hit");
            var specHit = FoleyCueTable.Get("hit");
            Check("r45 fresh runtime LevelAudioBridge.PlayCue('hit'): logged, LastFoleyCue=hit, RandFloat(10)+Rand(3), board StateHash changed exactly",
                fresh.A.CueLog.Count == beforeCues + 1 && fresh.A.CueLog[^1] == "hit" && director.LastFoleyCue == "hit" &&
                director.LastFoleyStarted && director.LastFoleyPitchDrawn && MathF.Abs(director.LastFoleyPitchSemitones - expectedPitch) < 1e-4f &&
                director.LastFoleyVariantDrawn && director.LastFoleyVariant == expectedVariant &&
                director.LastFoleyFile == specHit.Candidates[expectedVariant] &&
                director.LastFoleyRngHashBefore == beforeHash && fresh.R.Rng.StateHash() == refHit.StateHash() &&
                fresh.R.Rng.StateHash() != beforeHash && SameNext(fresh.R.Rng, refHit) &&
                director.LastFoleyUpdateCount == fresh.R.Tick,
                $"before={beforeHash} after={fresh.R.Rng.StateHash()} expectedAfter={refHit.StateHash()} pitch={director.LastFoleyPitchSemitones:F5}/{expectedPitch:F5} variant={director.LastFoleyVariant}/{expectedVariant} file={director.LastFoleyFile}");
            var refAgain = fresh.R.Rng.Clone(); var p2 = ExpectedPitch(refAgain, 10f);
            fresh.A.PlayCue("hit");
            Check("r45 fresh runtime bridge hit again at same tick: guard delta0 blocks Rand(3) but consumes wrapper RandFloat(10)",
                fresh.A.CueLog[^1] == "hit" && director.LastFoleyCue == "hit" && !director.LastFoleyStarted && director.LastFoleyPitchDrawn &&
                MathF.Abs(director.LastFoleyPitchSemitones - p2) < 1e-4f && !director.LastFoleyVariantDrawn &&
                SameNext(fresh.R.Rng, refAgain), $"pitch={director.LastFoleyPitchSemitones:F5}/{p2:F5} variantDrawn={director.LastFoleyVariantDrawn}");
        }
        fresh.Layer.QueueFree();
    }

    private void RunRealHitScenario(LevelAssets assets, GameData data, string zombieId, string[] expectedCueSequence, int expectedTokens)
    {
        var director = AudioDirector.Instance;
        if (director is null) return;
        var def = new LevelDefinition
        {
            SchemaVersion = LevelDefinition.CurrentSchemaVersion,
            Index = 1, Id = "r45-impact-" + zombieId, Area = 1, Sub = 1, Type = "adventure",
            Terrain = new LevelTerrainDefinition { Kind = "day", Rows = 1, PlayableRows = new List<int> { 0 } },
            StartingSun = 25,
            SeedBank = new LevelSeedBankDefinition { Mode = "locked", Capacity = 1, Seeds = new List<string> { "PEASHOOTER" } },
            AllowedZombies = new List<string> { "ZOMBIE" },
            Waves = new LevelWavesDefinition
            {
                Mode = "script", Count = 1, FirstCountdown = 100000,
                Script = new List<LevelScriptWaveDefinition> { new() { Countdown = 100000, Flag = false, HugeWave = false, Zombies = new List<string> { "ZOMBIE" } } },
            },
        };
        var seed = 0x45A000u + (zombieId == "Z_02" ? 2u : 1u);
        var rig = Make(assets, data, def, seed, false, "R45Impact" + zombieId);
        if (rig.R.Phase != LevelPhase.Battle) { Check($"r45 real impact {zombieId}: rig reached Battle", false, rig.R.Phase.ToString()); return; }
        var rowY = BoardGeometry.GridToPixelY(0, 0, TerrainKind.Day) - 40f;
        var handle = rig.B.Spawn(new ActorSpawnRequest(zombieId, 600f, rowY, 0, false, false, string.Empty, Array.Empty<string>()));
        if (handle.Id == 0) { Check($"r45 real impact {zombieId}: zombie spawned", false); return; }
        var preRng = rig.R.Rng.Clone();
        var expectedAfter = rig.R.Rng.Clone();
        for (var i = 0; i < expectedTokens; i++) expectedAfter.NextUInt31();
        var beforeCues = rig.A.CueLog.Count;
        rig.R.SpawnProjectile(new ActorProjectileRequest(0, "PEA", 601f, rowY + 40f, 0, 3.33f, 20));
        rig.R.Step();
        var newCues = rig.A.CueLog.Skip(beforeCues).ToList();
        var hit = FoleyCueTable.Get("hit");
        var idx = newCues.IndexOf("hit");
        var afterStateMatches = rig.R.Rng.StateHash() == expectedAfter.StateHash();
        var nextTokensSame = SameNext(rig.R.Rng, expectedAfter);
        // Locate the exact board-RNG state before the last hit Foley draw inside this tick and
        // verify that its pitch+variant draws are the consecutive tokens expected from state.
        var beforeHitHash = director.LastFoleyRngHashBefore;
        var scan = preRng.Clone(); var foundAt = -1;
        for (var k = 0; k <= expectedTokens; k++)
        {
            if (scan.StateHash() == beforeHitHash) { foundAt = k; break; }
            scan.NextUInt31();
        }
        var okBoundary = false; var boundaryDetail = $"foundAt={foundAt}";
        if (foundAt >= 0)
        {
            var fromHit = scan.Clone();
            var expectedPitch = ExpectedPitch(fromHit, 10f);
            var expectedVariant = fromHit.NextBelow(3);
            okBoundary = MathF.Abs(director.LastFoleyPitchSemitones - expectedPitch) < 1e-4f &&
                director.LastFoleyVariant == expectedVariant && director.LastFoleyFile == hit.Candidates[expectedVariant] &&
                fromHit.StateHash() == director.LastFoleyRngHashAfter;
            boundaryDetail += $" pitch={director.LastFoleyPitchSemitones:F5}/{expectedPitch:F5} variant={director.LastFoleyVariant}/{expectedVariant} file={director.LastFoleyFile}";
        }
        Check($"r45 real projectile hit on {zombieId}: cues prefix [{string.Join(",", expectedCueSequence)}], exactly {expectedTokens} board tokens (RandFloat(10)+Rand(3) per FOLEY_SPLAT) this tick",
            newCues.Take(expectedCueSequence.Length).SequenceEqual(expectedCueSequence) &&
            rig.R.Rng.StateHash() != preRng.StateHash() && afterStateMatches && nextTokensSame && okBoundary &&
            director.LastFoleyCue == "hit" && director.LastFoleyStarted && director.LastFoleyVariantDrawn && director.LastFoleyPitchDrawn,
            $"newCues=[{string.Join(",", newCues)}] afterTokensMatch={afterStateMatches} nextSame={nextTokensSame} {boundaryDetail} rngPre={preRng.StateHash()} rngNow={rig.R.Rng.StateHash()} rngExpected={expectedAfter.StateHash()}");
        GD.Print($"AUDIORNG45 IMPACT {zombieId} cues=[{string.Join(",", newCues)}] tokens={expectedTokens} rngBefore={preRng.StateHash()} rngAfter={rig.R.Rng.StateHash()}");
        rig.B.Clear(); rig.Layer.QueueFree();
    }
}
