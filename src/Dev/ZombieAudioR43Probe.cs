using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.Level;
using PVZGodotZP.Presentation.Actors;
using PVZGodotZP.UI.Audio;

namespace PVZGodotZP.Dev;

/// <summary>
/// r43 + r44 (R43A-02b,c) probe: zombie ambient groan Foley.
/// Headless run: Godot_console.exe --headless --path . res://src/Dev/ZombieAudioR43Probe.tscn
/// Verifies: real AudioDirector cue pools/pitch/Foley flags/0 dB, all OGG files decode;
/// r44: Foley variant/pitch draws consume the SHARED board Mt19937 in the exact local order
/// (wrapper RandFloat(pitchRange) before core; core Rand(6/9/2/1) only when accepted),
/// the 8-voice cap, and the 0x514fe0 guard driven by the 100 Hz update count (delta 9
/// blocked, delta 10 accepted; unaffected by >150 ms real wall time). A real LevelRuntime +
/// ActorSceneBridge synthetic battle verifies the first/naturally timed groans and exact
/// shared-RNG alignment after the first groan. No per-wave zombie_spawned cue.
/// </summary>
public partial class ZombieAudioR43Probe : Node2D
{
    private int _checks;
    private int _failures;

    private void Check(string name, bool ok, string detail = "")
    {
        _checks++;
        if (!ok) _failures++;
        var line = "GROAN43 " + (ok ? "PASS " : "FAIL ") + name + (detail.Length > 0 ? " | " + detail : "");
        GD.Print(line);
        if (!ok) GD.PrintErr(line);
    }

    public override void _Ready()
    {
        try
        {
            var assets = new LevelAssets();
            var data = GameDataLoader.LoadEmbedded();
            var catalog = ActorCatalog.LoadEmbedded();
            RunCueTableChecks(catalog);
            RunAudioResourceChecks();
            RunRuntimeChecks(assets, data);
        }
        catch (Exception ex)
        {
            _failures++;
            GD.PrintErr("GROAN43 EXCEPTION " + ex);
        }
        GD.Print($"GROAN43 SUMMARY checks={_checks} failures={_failures}");
        GetTree().Quit(_failures == 0 && _checks > 0 ? 0 : 1);
    }

    private static IDictionary? CueTable() =>
        typeof(AudioDirector).GetField("Cues", BindingFlags.NonPublic | BindingFlags.Static)?.GetValue(null) as IDictionary;

    private static string[] FilesOf(object def) =>
        def.GetType().GetProperty("Files")!.GetValue(def) as string[] ?? Array.Empty<string>();

    private static List<AudioStreamPlayer> VoicesOf(object def) =>
        (List<AudioStreamPlayer>)def.GetType().GetProperty("FoleyVoices")!.GetValue(def)!;

    private static List<int> StartsOf(object def) =>
        (List<int>)def.GetType().GetProperty("FoleyStartUpdates")!.GetValue(def)!;

    // r45: LevelRuntime owns an isolated FoleyBank per runtime (normal vs resumed replay must
    // not share live voice slots). Runtime checks read that bank through the bridge.
    private static AudioDirector.FoleyPool PoolOf(LevelAudioBridge audio, object def)
    {
        var type = (int)def.GetType().GetProperty("FoleyType")!.GetValue(def)!;
        return audio.FoleyBank!.GetPool(type);
    }

    private static bool SameNext(Mt19937 live, Mt19937 reference) =>
        live.Clone().NextUInt32() == reference.Clone().NextUInt32();

    private static readonly string[] AllFoley =
    {
        "zombie_groan", "zombie_brains", "zombie_low_groan",
        "zombie_appear_zamboni", "zombie_appear_dolphin", "zombie_appear_balloon",
    };

    private static void ResetFoley(AudioDirector director, IDictionary cues, params string[] names)
    {
        foreach (var cue in names)
        {
            if (!cues.Contains(cue)) continue;
            var def = cues[cue]!;
            foreach (var v in VoicesOf(def))
            {
                if (!GodotObject.IsInstanceValid(v)) continue;
                v.Stop();
                v.QueueFree();
            }
            VoicesOf(def).Clear();
            StartsOf(def).Clear();
        }
    }

    private static void ResetRuntimeAudio(AudioDirector? director, IDictionary? cues)
    {
        if (director is not null && cues is not null) ResetFoley(director, cues, AllFoley);
    }

    private void RunCueTableChecks(ActorCatalog catalog)
    {
        var director = AudioDirector.Instance;
        Check("AudioDirector autoload present", director is not null);
        var cues = CueTable();
        Check("AudioDirector.Cues table found", cues is not null);
        if (cues is null) return;
        var expected = new (string Cue, string[] Files, float PitchSemis, bool PitchBeforeCore)[]
        {
            ("zombie_groan", new[] { "groan.ogg", "groan2.ogg", "groan3.ogg", "groan4.ogg", "groan5.ogg", "groan6.ogg" }, 0f, false),
            ("zombie_brains", new[] { "groan.ogg", "groan2.ogg", "groan3.ogg", "groan4.ogg", "groan5.ogg", "groan6.ogg", "sukhbir4.ogg", "sukhbir5.ogg", "sukhbir6.ogg" }, 0f, false),
            ("zombie_low_groan", new[] { "lowgroan.ogg", "lowgroan2.ogg" }, 2f, true),
            ("zombie_appear_zamboni", new[] { "zamboni.ogg" }, 5f, true),
            ("zombie_appear_dolphin", new[] { "dolphin_appears.ogg" }, 0f, true),
            ("zombie_appear_balloon", new[] { "ballooninflate.ogg" }, 10f, true),
        };
        foreach (var (cue, files, semis, pitchBefore) in expected)
        {
            var present = cues.Contains(cue);
            Check($"cue '{cue}' registered", present);
            if (!present) continue;
            var def = cues[cue]!;
            var t = def.GetType();
            var gotFiles = FilesOf(def);
            var jitter = (float)t.GetProperty("PitchJitter")!.GetValue(def)!;
            var gotSemis = (float)t.GetProperty("PitchSemitonesUp")!.GetValue(def)!;
            var foley = (bool)t.GetProperty("Foley")!.GetValue(def)!;
            var volumeDb = (float)t.GetProperty("VolumeDb")!.GetValue(def)!;
            var gotBefore = (bool)t.GetProperty("FoleyPitchBeforeCore")!.GetValue(def)!;
            Check($"cue '{cue}' pool={files.Length} pitchJitter=0 pitchSemisUp={semis:F0} foley=true volDb=0 preCorePitch={pitchBefore}",
                gotFiles.SequenceEqual(files) && MathF.Abs(jitter) < 0.0001f && MathF.Abs(gotSemis - semis) < 0.0001f && foley &&
                MathF.Abs(volumeDb) < 0.0001f && gotBefore == pitchBefore,
                $"files=[{string.Join(",", gotFiles)}] jitter={jitter:F3} semis={gotSemis:F1} foley={foley} volDb={volumeDb:F2} preCorePitch={gotBefore}");
        }
        Check("legacy per-wave cue 'zombie_spawned' removed", !cues.Contains("zombie_spawned"));
        Check("data Z_24 Gargantuar audio.groanCue=zombie_low_groan", catalog.Get("Z_24").Audio?.GroanCue == "zombie_low_groan");
        Check("data Z_26 Boss audio.groanCue='' (silent)", catalog.Get("Z_26").Audio?.GroanCue == "");
        Check("data appear cues Z_13/Z_15/Z_17",
            catalog.Get("Z_13").Audio?.AppearCue == "zombie_appear_zamboni" &&
            catalog.Get("Z_15").Audio?.AppearCue == "zombie_appear_dolphin" &&
            catalog.Get("Z_17").Audio?.AppearCue == "zombie_appear_balloon");
        Check("ordinary Z_01..Z_05 have no appear cue",
            new[] { "Z_01", "Z_02", "Z_03", "Z_04", "Z_05" }.All(id => string.IsNullOrEmpty(catalog.Get(id).Audio?.AppearCue)));
    }

    private void RunAudioResourceChecks()
    {
        var director = AudioDirector.Instance;
        var cues = CueTable();
        if (director is null || cues is null) return;
        var files = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var cue in AllFoley)
        {
            if (!cues.Contains(cue)) continue;
            foreach (var f in FilesOf(cues[cue]!)) files.Add(f);
        }
        var srcDir = @"D:\all\项目\DSH工作区\assets\pak\sounds";
        foreach (var file in files)
        {
            var path = director.ResolveSfxPath(file);
            var exists = !string.IsNullOrEmpty(path) && File.Exists(path);
            if (!exists) { Check($"sfx {file} resolves", false, "<missing>"); continue; }
            var len = 0d; var decodes = false;
            try
            {
                var stream = AudioStreamOggVorbis.LoadFromFile(path!);
                decodes = stream is not null;
                len = stream?.GetLength() ?? 0d;
            }
            catch (Exception ex) { GD.PrintErr("GROAN43 decode " + file + ": " + ex.Message); }
            var src = Path.Combine(srcDir, file);
            var sameAsOriginal = !File.Exists(src) || Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path!))) == Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(src)));
            Check($"sfx {file} exists in startup_slice + decodes OGG + matches local original", decodes && len > 0.1d && sameAsOriginal,
                $"len={len:F3}s path={path} sameAsOriginal={sameAsOriginal}");
        }

        RunFoleyCoreChecks(director, cues);
    }

    /// <summary>r44 real-AudioDirector shared board RNG + 100 Hz guard boundary checks.</summary>
    private void RunFoleyCoreChecks(AudioDirector director, IDictionary cues)
    {
        if (AllFoley.Any(c => !cues.Contains(c))) return;
        ResetFoley(director, cues, AllFoley);

        // ---- GROAN: accepted core consumes Rand(6); guard boundary 9 vs 10; wall clock irrelevant ----
        var gdef = cues["zombie_groan"]!;
        var gfiles = FilesOf(gdef);
        var gvoices = VoicesOf(gdef);
        var gstarts = StartsOf(gdef);
        var rng = new Mt19937(0x44A0u);
        var reference = new Mt19937(0x44A0u);
        var v1 = reference.NextBelow(6);
        director.PlayCueWithBoardRandom("zombie_groan", rng, 1000);
        Check("r44 GROAN accepted: shared Rand(6) variant, no pitch draw, 0 dB, update 1000",
            director.LastFoleyCue == "zombie_groan" && director.LastFoleyStarted && director.LastFoleyVariantDrawn &&
            director.LastFoleyVariant == v1 && director.LastFoleyFile == gfiles[v1] &&
            !director.LastFoleyPitchDrawn && director.LastFoleyPitchSemitones == 0f &&
            director.LastFoleyUpdateCount == 1000 && gvoices.Count == 1 && gstarts.SequenceEqual(new[] { 1000 }) &&
            gvoices[0].Stream is not null && gvoices[0].Stream.GetLength() > 0.1d && gvoices[0].Playing &&
            MathF.Abs(gvoices[0].VolumeDb) < 0.0001f && MathF.Abs(gvoices[0].PitchScale - 1f) < 0.0001f &&
            SameNext(rng, reference),
            $"variant={director.LastFoleyVariant}/{v1} file={director.LastFoleyFile} volDb={gvoices[0].VolumeDb:F2} pitch={gvoices[0].PitchScale:F3} playing={gvoices[0].Playing} starts=[{string.Join(",", gstarts)}]");

        director.PlayCueWithBoardRandom("zombie_groan", rng, 1008);
        var blocked8 = !director.LastFoleyStarted && !director.LastFoleyVariantDrawn && director.LastFoleyVariant == -1;
        director.PlayCueWithBoardRandom("zombie_groan", rng, 1009);
        var blocked9 = !director.LastFoleyStarted && !director.LastFoleyVariantDrawn && director.LastFoleyVariant == -1;
        Check("guard 0x514fe0: update-count delta 8 and 9 suppressed; no voice/start change, no shared token",
            blocked8 && blocked9 && gvoices.Count == 1 && gstarts.SequenceEqual(new[] { 1000 }) && SameNext(rng, reference),
            $"lastUpdate={director.LastFoleyUpdateCount} lastStarted={director.LastFoleyStarted} voices={gvoices.Count} starts=[{string.Join(",", gstarts)}]");

        var v2 = reference.NextBelow(6);
        director.PlayCueWithBoardRandom("zombie_groan", rng, 1010);
        Check("guard boundary: delta 10 accepted immediately (wall elapsed <<100ms): Rand(6), slot 1 start 1010",
            director.LastFoleyStarted && director.LastFoleyVariant == v2 && gvoices.Count == 2 &&
            gstarts.SequenceEqual(new[] { 1000, 1010 }) && SameNext(rng, reference),
            $"variant={director.LastFoleyVariant}/{v2} voices={gvoices.Count} starts=[{string.Join(",", gstarts)}]");

        OS.DelayMsec(150);
        director.PlayCueWithBoardRandom("zombie_groan", rng, 1019);
        Check("guard uses 100 Hz update count, not wall clock: after >150ms real delay delta 9 still suppressed",
            director.LastFoleyUpdateCount == 1019 && !director.LastFoleyStarted && !director.LastFoleyVariantDrawn &&
            gvoices.Count == 2 && gstarts.SequenceEqual(new[] { 1000, 1010 }) && SameNext(rng, reference),
            $"elapsed>150ms update=1019 starts=[{string.Join(",", gstarts)}] voices={gvoices.Count}");

        var v3 = reference.NextBelow(6);
        director.PlayCueWithBoardRandom("zombie_groan", rng, 1020);
        Check("guard boundary: delta 10 from voice at 1010 accepted; guard scans every active slot",
            director.LastFoleyStarted && director.LastFoleyVariant == v3 && gvoices.Count == 3 &&
            gstarts.SequenceEqual(new[] { 1000, 1010, 1020 }) && SameNext(rng, reference),
            $"variant={director.LastFoleyVariant}/{v3} voices={gvoices.Count} starts=[{string.Join(",", gstarts)}]");

        // ---- 8 live voices: accepted calls consume 8 variant tokens, 9th consumes none ----
        ResetFoley(director, cues, "zombie_groan");
        var prng = new Mt19937(0x600Du);
        var pref = new Mt19937(0x600Du);
        var poolOk = true;
        var poolLog = new List<string>();
        for (var i = 0; i < 8; i++)
        {
            var expected = pref.NextBelow(6);
            var update = 2000 + i * 10;
            director.PlayCueWithBoardRandom("zombie_groan", prng, update);
            var ok = director.LastFoleyStarted && director.LastFoleyVariant == expected && gvoices.Count == i + 1 &&
                     gstarts.Count == i + 1 && gstarts[i] == update;
            poolOk &= ok;
            if (!ok) poolLog.Add($"i={i}:started={director.LastFoleyStarted} variant={director.LastFoleyVariant}/{expected} voices={gvoices.Count}");
        }
        Check("8 accepted GROAN calls spaced 10 updates fill 8 live voices, each with exact shared Rand(6)",
            poolOk && gstarts.SequenceEqual(new[] { 2000, 2010, 2020, 2030, 2040, 2050, 2060, 2070 }) && SameNext(prng, pref),
            poolLog.Count == 0 ? $"voices={gvoices.Count}" : string.Join(";", poolLog));
        director.PlayCueWithBoardRandom("zombie_groan", prng, 2080);
        Check("9th GROAN while all 8 voices active: dropped before Rand(6) (no shared token, no new voice)",
            director.LastFoleyUpdateCount == 2080 && !director.LastFoleyStarted && !director.LastFoleyVariantDrawn &&
            director.LastFoleyVariant == -1 && gvoices.Count == 8 && gstarts.Count == 8 && SameNext(prng, pref),
            $"voices={gvoices.Count} lastVariant={director.LastFoleyVariant} lastStarted={director.LastFoleyStarted}");
        ResetFoley(director, cues, "zombie_groan");

        // ---- LOW_GROAN: wrapper RandFloat(2.0) BEFORE core guard; Rand(2) only if accepted ----
        ResetFoley(director, cues, "zombie_low_groan");
        var ldef = cues["zombie_low_groan"]!;
        var lfiles = FilesOf(ldef);
        var lvoices = VoicesOf(ldef);
        var lstarts = StartsOf(ldef);
        var lrng = new Mt19937(0x70A6u);
        var lref = new Mt19937(0x70A6u);
        var lp1 = (float)lref.NextFloatRange(2.0);
        var lv1 = lref.NextBelow(2);
        director.PlayCueWithBoardRandom("zombie_low_groan", lrng, 3000);
        Check("LOW_GROAN accepted: wrapper RandFloat(2.0) first then Rand(2) variant; pitch scale=pow, 0 dB",
            director.LastFoleyStarted && director.LastFoleyPitchDrawn && MathF.Abs(director.LastFoleyPitchSemitones - lp1) < 1e-4f &&
            director.LastFoleyVariant == lv1 && director.LastFoleyFile == lfiles[lv1] && lvoices.Count == 1 &&
            lstarts.SequenceEqual(new[] { 3000 }) &&
            MathF.Abs(lvoices[0].PitchScale - MathF.Pow(1.0594630943592953f, lp1)) < 1e-4f &&
            MathF.Abs(lvoices[0].VolumeDb) < 1e-4f && lvoices[0].Playing && SameNext(lrng, lref),
            $"pitch={director.LastFoleyPitchSemitones:F5}/{lp1:F5} scale={lvoices[0].PitchScale:F5} variant={director.LastFoleyVariant}/{lv1} volDb={lvoices[0].VolumeDb:F2}");
        var lp2 = (float)lref.NextFloatRange(2.0);
        director.PlayCueWithBoardRandom("zombie_low_groan", lrng, 3009);
        Check("LOW_GROAN guard-blocked at delta 9: pitch RandFloat(2.0) STILL consumed before core; no Rand(2), no new voice",
            !director.LastFoleyStarted && director.LastFoleyPitchDrawn && MathF.Abs(director.LastFoleyPitchSemitones - lp2) < 1e-4f &&
            !director.LastFoleyVariantDrawn && director.LastFoleyVariant == -1 && lvoices.Count == 1 &&
            lstarts.SequenceEqual(new[] { 3000 }) && SameNext(lrng, lref),
            $"pitch={director.LastFoleyPitchSemitones:F5}/{lp2:F5} variantDrawn={director.LastFoleyVariantDrawn} voices={lvoices.Count}");
        var lp3 = (float)lref.NextFloatRange(2.0);
        var lv3 = lref.NextBelow(2);
        director.PlayCueWithBoardRandom("zombie_low_groan", lrng, 3010);
        Check("LOW_GROAN at delta 10 accepted: pitch then variant on the shared stream, slot 1 start 3010",
            director.LastFoleyStarted && director.LastFoleyPitchDrawn && MathF.Abs(director.LastFoleyPitchSemitones - lp3) < 1e-4f &&
            director.LastFoleyVariant == lv3 && lvoices.Count == 2 && lstarts.SequenceEqual(new[] { 3000, 3010 }) &&
            SameNext(lrng, lref), $"voices={lvoices.Count} starts=[{string.Join(",", lstarts)}]");
        ResetFoley(director, cues, "zombie_low_groan");

        // ---- Appear rows (PlayZombieAppearSound 0x530640): pitch before core then Rand(1) ----
        ResetFoley(director, cues, "zombie_appear_zamboni", "zombie_appear_dolphin", "zombie_appear_balloon");
        var zd = cues["zombie_appear_zamboni"]!;
        var zfiles = FilesOf(zd); var zvoices = VoicesOf(zd); var zstarts = StartsOf(zd);
        var zrng = new Mt19937(0x7A0Bu); var zref = new Mt19937(0x7A0Bu);
        var zp = (float)zref.NextFloatRange(5.0); var zv = zref.NextBelow(1);
        director.PlayCueWithBoardRandom("zombie_appear_zamboni", zrng, 4000);
        Check("ZAMBONI appear accepted: RandFloat(5.0) pitch then Rand(1) variant, 0 dB",
            director.LastFoleyStarted && director.LastFoleyPitchDrawn && MathF.Abs(director.LastFoleyPitchSemitones - zp) < 1e-4f &&
            director.LastFoleyVariant == zv && director.LastFoleyFile == zfiles[zv] && zvoices.Count == 1 &&
            zstarts.SequenceEqual(new[] { 4000 }) && MathF.Abs(zvoices[0].VolumeDb) < 1e-4f &&
            MathF.Abs(zvoices[0].PitchScale - MathF.Pow(1.0594630943592953f, zp)) < 1e-4f && SameNext(zrng, zref),
            $"pitch={director.LastFoleyPitchSemitones:F5} variant={director.LastFoleyVariant}/{zv} scale={zvoices[0].PitchScale:F5}");
        var zp2 = (float)zref.NextFloatRange(5.0);
        director.PlayCueWithBoardRandom("zombie_appear_zamboni", zrng, 4009);
        Check("ZAMBONI guard-blocked at delta 9: pitch token still consumed before core; Rand(1) not drawn",
            !director.LastFoleyStarted && director.LastFoleyPitchDrawn && MathF.Abs(director.LastFoleyPitchSemitones - zp2) < 1e-4f &&
            !director.LastFoleyVariantDrawn && director.LastFoleyVariant == -1 && zvoices.Count == 1 &&
            zstarts.SequenceEqual(new[] { 4000 }) && SameNext(zrng, zref),
            $"pitch={director.LastFoleyPitchSemitones:F5}/{zp2:F5} variantDrawn={director.LastFoleyVariantDrawn} voices={zvoices.Count}");

        var dd = cues["zombie_appear_dolphin"]!; var dvoices = VoicesOf(dd); var dstarts = StartsOf(dd);
        var drng = new Mt19937(0x7D01u); var dref = new Mt19937(0x7D01u);
        var dv = dref.NextBelow(1);
        director.PlayCueWithBoardRandom("zombie_appear_dolphin", drng, 5000);
        Check("DOLPHIN appear accepted: pitchRange 0 draws no pitch token; only Rand(1) variant",
            director.LastFoleyStarted && !director.LastFoleyPitchDrawn && director.LastFoleyVariant == dv &&
            dvoices.Count == 1 && dstarts.SequenceEqual(new[] { 5000 }) && SameNext(drng, dref),
            $"pitchDrawn={director.LastFoleyPitchDrawn} variant={director.LastFoleyVariant}/{dv} starts=[{string.Join(",", dstarts)}]");

        var bd = cues["zombie_appear_balloon"]!; var bvoices = VoicesOf(bd); var bstarts = StartsOf(bd);
        var brng = new Mt19937(0x7BA1u); var bref = new Mt19937(0x7BA1u);
        var bp = (float)bref.NextFloatRange(10.0); var bv = bref.NextBelow(1);
        director.PlayCueWithBoardRandom("zombie_appear_balloon", brng, 6000);
        Check("BALLOON appear accepted: RandFloat(10.0) pitch then Rand(1) variant; pitch scale=pow",
            director.LastFoleyStarted && director.LastFoleyPitchDrawn && MathF.Abs(director.LastFoleyPitchSemitones - bp) < 1e-4f &&
            director.LastFoleyVariant == bv && bvoices.Count == 1 && bstarts.SequenceEqual(new[] { 6000 }) &&
            MathF.Abs(bvoices[0].PitchScale - MathF.Pow(1.0594630943592953f, bp)) < 1e-4f && SameNext(brng, bref),
            $"pitch={director.LastFoleyPitchSemitones:F5} variant={director.LastFoleyVariant}/{bv} scale={bvoices[0].PitchScale:F5}");

        ResetFoley(director, cues, AllFoley);
    }

    private static Actor? GetBridgeActor(ActorSceneBridge bridge, long handle)
    {
        var field = typeof(ActorSceneBridge).GetField("_actors", BindingFlags.Instance | BindingFlags.NonPublic);
        if (field?.GetValue(bridge) is IDictionary actors && actors.Contains(handle))
            return actors[handle] as Actor;
        return null;
    }

    private void RunRuntimeChecks(LevelAssets assets, GameData data)
    {
        var director = AudioDirector.Instance;
        var cues = CueTable();
        ResetRuntimeAudio(director, cues);

        var runtimeDef = SyntheticDefinition(100000, "ZOMBIE");
        var rig = NewRig(assets, data, runtimeDef, 20261216u);
        if (rig is null) return;
        var (runtime, bridge, audio, layer) = rig.Value;
        var rowY = BoardGeometry.GridToPixelY(0, 0, TerrainKind.Day) - 40f;
        var cueBase = audio.CueLog.Count;
        var handle = bridge.Spawn(new ActorSpawnRequest("Z_01", 700f, rowY, 0, true, false, string.Empty, Array.Empty<string>()));
        Check("synthetic battle: normal Z_01 spawned via real bridge", handle.Id != 0 && runtime.AliveZombieCount == 1,
            $"handle={handle.Id} alive={runtime.AliveZombieCount} phase={runtime.Phase}");
        Check("spawn itself emits no groan and no zombie_spawned cue",
            !audio.CueLog.Skip(cueBase).Any(c => c is "zombie_groan" or "zombie_brains" or "zombie_spawned"),
            "cues=[" + string.Join(",", audio.CueLog.Skip(cueBase)) + "]");
        var groanCues = new[] { "zombie_groan", "zombie_brains" };
        var firstTick = -1; var firstCue = "";
        Mt19937? firstPre = null;
        var skyCountdownAtBattle = runtime.SkySunCountdown;
        for (var i = 1; i <= 520 && firstTick < 0; i++)
        {
            var pre = runtime.Rng.Clone();
            runtime.Step();
            var count = audio.CueLog.Skip(cueBase).Count(c => groanCues.Contains(c));
            if (count > 0)
            {
                firstTick = i;
                firstCue = audio.CueLog.Skip(cueBase).Last(c => groanCues.Contains(c));
                firstPre = pre;
            }
        }
        Check("real runtime first per-zombie groan at tick 400..500 after spawn (shared RNG mGroanCounter)",
            firstTick >= 400 && firstTick <= 500 && (firstCue == "zombie_groan" || firstCue == "zombie_brains"),
            $"firstTick={firstTick} cue={firstCue} skyCountdownAtBattle={skyCountdownAtBattle}");
        Check("no per-wave zombie_spawned cue was ever logged", !audio.CueLog.Contains("zombie_spawned"),
            "zombieGroanLog=[" + string.Join(",", audio.CueLog.Skip(cueBase).Where(c => c.StartsWith("zombie_"))) + "]");

        // r44: prove the first REAL runtime groan spends the shared board RNG in original order
        // chance Rand(1) → Foley variant Rand(6/9) → reset Rand(1000)+500. firstPre is the exact
        // board stream before that tick; the only possible same-tick later draw is a sky sun.
        var expectedVariant = -2; var expectedReset = -1; var firstRngOk = false; var firstRngDetail = "no pre-tick snapshot";
        if (firstPre is not null && firstCue.Length > 0 && director is not null)
        {
            var oracle = firstPre.Clone();
            var chance = oracle.NextBelow(1);
            var pool = firstCue == "zombie_brains" ? 9 : 6;
            expectedVariant = oracle.NextBelow(pool);
            expectedReset = 500 + oracle.NextBelow(1000);
            if (firstTick == skyCountdownAtBattle)
            {
                // UpdateSuns runs after Bridge.Tick in the same 100Hz step: three sky-sun draws.
                oracle.NextBelow(550); oracle.NextBelow(275); oracle.NextBelow(250);
            }
            var actor = GetBridgeActor(bridge, handle.Id);
            var files = cues is not null && cues.Contains(firstCue) ? FilesOf(cues[firstCue]!) : Array.Empty<string>();
            var rngAligned = SameNext(runtime.Rng, oracle);
            firstRngOk = chance == 0 && director.LastFoleyCue == firstCue && director.LastFoleyStarted &&
                director.LastFoleyVariantDrawn && director.LastFoleyVariant == expectedVariant &&
                expectedVariant >= 0 && expectedVariant < files.Length && director.LastFoleyFile == files[expectedVariant] &&
                director.LastFoleyUpdateCount == runtime.Tick && actor is not null && actor.State.GroanCounter == expectedReset &&
                rngAligned;
            firstRngDetail = $"cue={firstCue} foleyVariant={director.LastFoleyVariant}/{expectedVariant} file={director.LastFoleyFile} " +
                $"reset={actor?.State.GroanCounter}/{expectedReset} foleyUpdate={director.LastFoleyUpdateCount} runtimeTick={runtime.Tick} " +
                $"sharedRngAlignedAfterTick={rngAligned} skySameTick={firstTick == skyCountdownAtBattle}";
        }
        Check("r44 first runtime groan spends shared board RNG: chance Rand(1) → Foley variant Rand(6/9) → reset Rand(1000)+500", firstRngOk, firstRngDetail);

        // With OnBoardZombieCount==1 the check always succeeds; the next groan is the reset
        // countdown Rand(1000)+500 later (computed above AFTER the Foley variant token).
        var secondTick = -1; var secondCue = "";
        for (var i = 1; i <= 1510 && secondTick < 0; i++)
        {
            runtime.Step();
            var count = audio.CueLog.Skip(cueBase).Count(c => groanCues.Contains(c));
            if (count >= 2)
            {
                secondTick = i;
                secondCue = audio.CueLog.Skip(cueBase).Last(c => groanCues.Contains(c));
            }
        }
        var gap = secondTick;
        Check("second groan arrives after a 500..1499 tick reset (shared Rand(1000)+500)",
            gap >= 500 && gap <= 1499 && (secondCue == "zombie_groan" || secondCue == "zombie_brains"),
            $"gap={gap} cue={secondCue} totalGroans={audio.CueLog.Skip(cueBase).Count(c => groanCues.Contains(c))}");
        Check("r44 second-groan gap equals reset value drawn from shared stream AFTER the Foley variant token",
            expectedReset >= 500 && expectedReset <= 1499 && gap == expectedReset,
            $"gap={gap} expectedReset={expectedReset}");
        Check("groan cue log entries are per-zombie Foley names only",
            audio.CueLog.Skip(cueBase).Where(c => groanCues.Contains(c)).All(c => c == firstCue || c == secondCue));
        bridge.Clear(); layer.QueueFree();

        // Wave test: a script wave of 3 zombies must not play any per-wave zombie cue.
        ResetRuntimeAudio(director, cues);
        var waveDef = SyntheticDefinition(1, "ZOMBIE", 3);
        var waveRig = NewRig(assets, data, waveDef, 20261217u);
        if (waveRig is null) return;
        var (wruntime, wbridge, waudio, wlayer) = waveRig.Value;
        var wBase = waudio.CueLog.Count;
        var guard = 0;
        while (wruntime.AliveZombieCount < 3 && guard++ < 30) wruntime.Step();
        Check("script wave of 3 Z_01 spawned on-board in the real runtime", wruntime.AliveZombieCount == 3,
            $"alive={wruntime.AliveZombieCount} steps={guard}");
        Check("wave spawn emits no zombie_spawned and no immediate groan",
            !waudio.CueLog.Skip(wBase).Contains("zombie_spawned") &&
            !waudio.CueLog.Skip(wBase).Any(c => c is "zombie_groan" or "zombie_brains"),
            "waveCues=[" + string.Join(",", waudio.CueLog.Skip(wBase)) + "]");
        for (var i = 0; i < 300; i++) wruntime.Step();
        Check("no zombie_spawned cue during 300 further wave ticks", !waudio.CueLog.Skip(wBase).Contains("zombie_spawned"));
        wbridge.Clear(); wlayer.QueueFree();

        // Forced first runtime ACTUAL groan at counter=1: exact 3-token shared stream + reset.
        ResetRuntimeAudio(director, cues);
        var tokenRig = NewRig(assets, data, SyntheticDefinition(100000, "ZOMBIE"), 0x44A0u);
        if (tokenRig is not null && director is not null && cues is not null)
        {
            var (tr, tb, ta, tl) = tokenRig.Value;
            var th = tb.Spawn(new ActorSpawnRequest("Z_01", 700f, rowY, 0, true, false, string.Empty, Array.Empty<string>()));
            var actor = GetBridgeActor(tb, th.Id);
            if (actor is null) { Check("forced-token rig actor accessible", false); }
            else
            {
                actor.State.Variant = false;
                actor.State.GroanCounter = 1;
                var pre = tr.Rng.Clone();
                var oracle = pre.Clone();
                var chance = oracle.NextBelow(1);
                var variant = oracle.NextBelow(6);
                var reset = 500 + oracle.NextBelow(1000);
                var beforeTick = tr.Tick;
                tr.Step();
                var groany = cues["zombie_groan"]!;
                var gf = FilesOf(groany);
                var pool = PoolOf(ta, groany);
                var starts = pool.Starts;
                var voices = pool.Voices;
                Check("r44 forced runtime GROAN counter=1: board RNG chance→Foley Rand(6)→reset Rand(1000)+500, exact state after tick",
                    chance == 0 && director.LastFoleyCue == "zombie_groan" && director.LastFoleyStarted &&
                    director.LastFoleyVariant == variant && variant < gf.Length && director.LastFoleyFile == gf[variant] &&
                    director.LastFoleyUpdateCount == tr.Tick && tr.Tick == beforeTick + 1 &&
                    actor.State.GroanCounter == reset && voices.Count == 1 && starts.SequenceEqual(new[] { tr.Tick }) &&
                    MathF.Abs(voices[0].VolumeDb) < 1e-4f && MathF.Abs(voices[0].PitchScale - 1f) < 1e-4f &&
                    SameNext(tr.Rng, oracle),
                    $"tick={tr.Tick}/{beforeTick + 1} foleyVariant={director.LastFoleyVariant}/{variant} file={director.LastFoleyFile} reset={actor.State.GroanCounter}/{reset} voices={voices.Count} starts=[{string.Join(",", starts)}] rngAligned={SameNext(tr.Rng, oracle)}");
            }
            tb.Clear(); tl.QueueFree();
        }

        // Two same-cue runtime groans in the SAME 100Hz tick: first accepted (chance/Rand6/reset),
        // second blocked by guard delta 0 (chance/reset only, NO Rand6), board state stays exact.
        // OnBoardZombieCount=2 makes each chance Rand(2)==0; try REAL rigs (spawn draws move
        // the stream) until both same-tick chances hit 0 on the actual post-spawn board RNG.
        ResetRuntimeAudio(director, cues);
        LevelRuntime? gr = null; ActorSceneBridge? gb = null; Node2D? glLayer = null; LevelAudioBridge? gAudio = null;
        Actor? a1 = null; Actor? a2 = null;
        var gseed = 0x44A1u;
        for (var attempt = 0; attempt < 64 && gr is null; attempt++)
        {
            ResetRuntimeAudio(director, cues);
            var candidateRig = NewRig(assets, data, SyntheticDefinition(100000, "ZOMBIE"), gseed + (uint)attempt);
            if (candidateRig is null) continue;
            var (cr, cb, ca, cl) = candidateRig.Value;
            var ch1 = cb.Spawn(new ActorSpawnRequest("Z_01", 650f, rowY, 0, true, false, string.Empty, Array.Empty<string>()));
            var ch2 = cb.Spawn(new ActorSpawnRequest("Z_01", 760f, rowY, 0, true, false, string.Empty, Array.Empty<string>()));
            var ca1 = GetBridgeActor(cb, ch1.Id);
            var ca2 = GetBridgeActor(cb, ch2.Id);
            if (ca1 is null || ca2 is null) { cb.Clear(); cl.QueueFree(); continue; }
            var probeStream = cr.Rng.Clone();
            var good = probeStream.NextBelow(2) == 0;
            if (good)
            {
                probeStream.NextBelow(6);
                probeStream.NextBelow(1000);
                good = probeStream.NextBelow(2) == 0;
            }
            if (!good) { cb.Clear(); cl.QueueFree(); continue; }
            gr = cr; gb = cb; glLayer = cl; gAudio = ca; a1 = ca1; a2 = ca2;
        }
        if (gr is null || gb is null || glLayer is null || gAudio is null || a1 is null || a2 is null || director is null || cues is null)
        {
            Check("r44 two same-cue groans in one 100Hz tick: qualifying 2-zombie seed found", false, "no rig where both Rand(2) chances succeed");
        }
        else
        {
            a1.State.Variant = false; a2.State.Variant = false;
            a1.State.GroanCounter = 1; a2.State.GroanCounter = 1;
            var pre = gr.Rng.Clone();
            var oracle = pre.Clone();
            var c1 = oracle.NextBelow(2); // both ==0 by the real post-spawn selection above
            var gv = oracle.NextBelow(6);
            var r1 = 500 + oracle.NextBelow(1000);
            var c2 = oracle.NextBelow(2);
            // second identical GROAN in the same update: guard delta 0 drops it before Rand(6)
            var r2 = 500 + oracle.NextBelow(1000);
            gr.Step();
            var groany = cues["zombie_groan"]!;
            var pool = PoolOf(gAudio, groany);
            var starts = pool.Starts;
            var voices = pool.Voices;
            Check("r44 two same-cue groans in one 100Hz tick: 1st accepted (Rand6), 2nd guard delta0 blocked (no Rand6) but resets; shared RNG exact",
                c1 == 0 && c2 == 0 && director.LastFoleyCue == "zombie_groan" &&
                !director.LastFoleyStarted && !director.LastFoleyVariantDrawn && director.LastFoleyUpdateCount == gr.Tick &&
                a1.State.GroanCounter == r1 && a2.State.GroanCounter == r2 &&
                voices.Count == 1 && starts.SequenceEqual(new[] { gr.Tick }) &&
                SameNext(gr.Rng, oracle),
                $"tick={gr.Tick} expectedFirstVariant={gv} c1Reset={a1.State.GroanCounter}/{r1} c2Reset={a2.State.GroanCounter}/{r2} voices={voices.Count} starts=[{string.Join(",", starts)}] " +
                $"lastStarted={director.LastFoleyStarted} lastVariantDrawn={director.LastFoleyVariantDrawn} rngAligned={SameNext(gr.Rng, oracle)}");
            gb.Clear(); glLayer.QueueFree();
        }
    }

    private static LevelDefinition SyntheticDefinition(int firstCountdown, string zombie, int count = 1) => new()
    {
        SchemaVersion = LevelDefinition.CurrentSchemaVersion,
        Index = 1,
        Id = "r43-groan-synthetic",
        Area = 1,
        Sub = 1,
        Type = "adventure",
        Terrain = new LevelTerrainDefinition { Kind = "day", Rows = 1, PlayableRows = new List<int> { 0 } },
        StartingSun = 25,
        SeedBank = new LevelSeedBankDefinition { Mode = "locked", Capacity = 1, Seeds = new List<string> { "PEASHOOTER" } },
        AllowedZombies = new List<string> { "ZOMBIE" },
        Waves = new LevelWavesDefinition
        {
            Mode = "script",
            Count = 1,
            FirstCountdown = firstCountdown,
            Script = new List<LevelScriptWaveDefinition>
            {
                new() { Countdown = firstCountdown, Flag = false, HugeWave = false, Zombies = Enumerable.Repeat(zombie, count).ToList() },
            },
        },
    };

    private (LevelRuntime Runtime, ActorSceneBridge Bridge, LevelAudioBridge Audio, Node2D Layer)? NewRig(
        LevelAssets assets, GameData data, LevelDefinition definition, uint seed)
    {
        try
        {
            var plan = LevelInterpreter.Interpret(definition, data);
            var layer = new Node2D { Name = "GroanR43Layer_" + seed };
            AddChild(layer);
            var bridge = new ActorSceneBridge(assets);
            var audio = new LevelAudioBridge(this);
            var runtime = new LevelRuntime(data, definition, plan, assets, audio, bridge, layer,
                seed: seed, playerName: "GroanR43", deferStartupAudio: false,
                chooserProfile: new SeedChooserProfile { Level = 8, Unlocks = new[] { "PEASHOOTER" } },
                chooserPolicy: SeedChooserPolicyKind.UnlockCount);
            if (runtime.Phase == LevelPhase.Chooser)
                runtime.ConfirmChooser(new[] { "PEASHOOTER" });
            var guard = 0;
            while (runtime.Phase != LevelPhase.Battle && guard++ < 3000)
                runtime.Step();
            Check($"synthetic seed={seed} reached Battle", runtime.Phase == LevelPhase.Battle, $"phase={runtime.Phase} guard={guard}");
            if (runtime.Phase != LevelPhase.Battle) return null;
            return (runtime, bridge, audio, layer);
        }
        catch (Exception ex)
        {
            Check("synthetic rig seed=" + seed + " built", false, ex.Message);
            return null;
        }
    }
}
