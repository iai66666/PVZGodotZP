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
using PVZGodotZP.UI.Menus;

namespace PVZGodotZP.Dev;

/// <summary>
/// r46 R45A-01 regression probe: Foley slot liveness is a 100 Hz tick schedule derived from
/// the selected clip's decoded length / pitch (never Godot's wall-clock Playing), so a
/// synchronous fast-forward accepts/expires exactly like real-time spaced steps. Also covers
/// audible-vs-silent plan identity, long-clip 8-slot behaviour, digger flags 0x07 loop +
/// StopFoley at SodEndTick, win flags 0x08 MusicVolume/SfxVolume gain and bank node cleanup.
/// </summary>
public partial class FoleyTickR46Probe : Node2D
{
    private int _checks;
    private int _failures;

    private void Check(string name, bool ok, string detail = "")
    {
        _checks++; if (!ok) _failures++;
        var line = "FOLEYTICK46 " + (ok ? "PASS " : "FAIL ") + name + (detail.Length > 0 ? " | " + detail : "");
        GD.Print(line); if (!ok) GD.PrintErr(line);
    }

    private static bool SameNext(Mt19937 a, Mt19937 b) => a.Clone().NextUInt32() == b.Clone().NextUInt32();
    private static string Next3(Mt19937 rng) { var c = rng.Clone(); return string.Join(",", Enumerable.Range(0, 3).Select(_ => c.NextUInt32().ToString())); }

    private readonly record struct FoleyDiag(bool Started, bool PitchDrawn, float Pitch, bool VariantDrawn, int Variant,
        string File, bool Reused, long ExpiresAt, int Lifetime, bool Loop, int Update, ulong HashBefore, ulong HashAfter);

    private static FoleyDiag Diag(AudioDirector d) => new(d.LastFoleyStarted, d.LastFoleyPitchDrawn, d.LastFoleyPitchSemitones,
        d.LastFoleyVariantDrawn, d.LastFoleyVariant, d.LastFoleyFile, d.LastFoleyReused, d.LastFoleyExpiresAt,
        d.LastFoleyLifetimeUpdates, d.LastFoleyLoop, d.LastFoleyUpdateCount, d.LastFoleyRngHashBefore, d.LastFoleyRngHashAfter);

    private static bool SamePoolSchedule(AudioDirector.FoleyPool? a, AudioDirector.FoleyPool? b) =>
        a is not null && b is not null && a.Voices.Count == b.Voices.Count && a.Starts.SequenceEqual(b.Starts) &&
        a.ExpiresAt.SequenceEqual(b.ExpiresAt) && a.Lifetimes.SequenceEqual(b.Lifetimes) &&
        a.Looping.SequenceEqual(b.Looping) && a.MusicVolume.SequenceEqual(b.MusicVolume) &&
        a.Files.SequenceEqual(b.Files) && a.Pitches.SequenceEqual(b.Pitches);

    public override async void _Ready()
    {
        try
        {
            var director = AudioDirector.Instance;
            Check("AudioDirector autoload present", director is not null);
            if (director is not null)
            {
                RunTickSchedule(director);
                RunAudibleVsSilent(director);
                RunDiggerDirect(director);
                RunMusicVolume(director);
                await RunBankCleanup(director);
                RunDiggerRuntime(director);
            }
        }
        catch (Exception ex)
        {
            _failures++;
            GD.PrintErr("FOLEYTICK46 EXCEPTION " + ex);
        }
        GD.Print($"FOLEYTICK46 SUMMARY checks={_checks} failures={_failures}");
        GetTree().Quit(_failures == 0 && _checks > 0 ? 0 : 1);
    }

    // ---- 1. R45A-01: 12 same-type hits at 1000..1110 in one synchronous loop ----
    private void RunTickSchedule(AudioDirector director)
    {
        var bank = director.NewFoleyBank();
        var rng = new Mt19937(0xB0B1u);
        var reference = new Mt19937(0xB0B1u);
        var accepted = 0; var variants = 0; var exact = true;
        for (var i = 0; i < 12; i++)
        {
            var tick = 1000 + 10 * i;
            var expectedPitch = (float)reference.NextFloatRange(10.0);
            var expectedVariant = reference.NextBelow(3);
            director.PlayCueWithBoardRandom("hit", rng, tick, audible: true, bank: bank);
            if (director.LastFoleyStarted) accepted++;
            if (director.LastFoleyVariantDrawn) variants++;
            exact &= director.LastFoleyStarted && director.LastFoleyVariantDrawn && director.LastFoleyVariant == expectedVariant &&
                     director.LastFoleyFile == FoleyCueTable.Get("hit").Candidates[expectedVariant] &&
                     MathF.Abs(director.LastFoleyPitchSemitones - expectedPitch) < 1e-4f && director.LastFoleyPitchDrawn &&
                     director.LastFoleyUpdateCount == tick && director.LastFoleyLifetimeUpdates >= 1 &&
                     director.LastFoleyExpiresAt == tick + director.LastFoleyLifetimeUpdates;
        }
        var pool = bank.GetPool(1);
        var lastExpiry = pool.ExpiresAt.Max();
        var activeAtEnd = pool.ActiveCount(1110);
        Check("r46 fast-forward 12 hits at ticks 1000..1110 (no wall wait): all 12 accepted, exact pitch+Rand(3), RNG equals reference",
            exact && accepted == 12 && variants == 12 && SameNext(rng, reference) && pool.Voices.Count <= 6 &&
            activeAtEnd > 0 && activeAtEnd <= 6 && pool.ActiveCount((int)lastExpiry) == 0 &&
            pool.ExpiresAt.All(x => x > 1000 && x <= 1163) && pool.Looping.All(x => !x),
            $"accepted={accepted} variants={variants} voices={pool.Voices.Count} active1110={activeAtEnd} lastExpiry={lastExpiry} next3={Next3(rng)} hash={rng.StateHash()}");
        // A slot at tick expiry-1 is live; at expiry it is free (first update at/after real playback end).
        var slot0Start = pool.Starts[0];
        var slot0Life = pool.Lifetimes[0];
        var slot0Expiry = pool.ExpiresAt[0];
        Check("r46 slot expiry boundary is purely tick arithmetic: live at expiry-1, free at expiry",
            slot0Expiry == slot0Start + slot0Life && pool.IsActive(0, (int)slot0Expiry - 1) && !pool.IsActive(0, (int)slot0Expiry) &&
            !pool.IsActive(0, 99999), $"slot0 start={slot0Start} life={slot0Life} expiry={slot0Expiry}");
    }

    // ---- 2. audible vs muted replay identity; long clips still fill 8 slots on the tick clock ----
    private void RunAudibleVsSilent(AudioDirector director)
    {
        var ab = director.NewFoleyBank(); var sb = director.NewFoleyBank();
        var ar = new Mt19937(0xA11CEu); var sr = new Mt19937(0xA11CEu);
        var cues = new[] { "hit", "shoot", "hit", "splat", "shoot", "mower_splat", "hit", "shoot", "hit", "hit", "shoot", "hit" };
        var same = true; var acceptedA = 0; var acceptedS = 0; var variantsA = 0; var variantsS = 0;
        for (var i = 0; i < cues.Length; i++)
        {
            var tick = 1000 + 10 * i;
            director.PlayCueWithBoardRandom(cues[i], ar, tick, audible: true, bank: ab);
            var da = Diag(director); var audibleFlagA = director.LastFoleyAudible; var volA = director.LastFoleyVolumeDb;
            director.PlayCueWithBoardRandom(cues[i], sr, tick, audible: false, bank: sb);
            var ds = Diag(director); var audibleFlagS = director.LastFoleyAudible; var volS = director.LastFoleyVolumeDb;
            if (da != ds || !audibleFlagA || audibleFlagS || MathF.Abs(volA) > 1e-4f || MathF.Abs(volS + 80f) > 0.01f) same = false;
            if (da.Started) acceptedA++; if (ds.Started) acceptedS++;
            if (da.VariantDrawn) variantsA++; if (ds.VariantDrawn) variantsS++;
            if (sb.GetPool(1).Voices.Any(v => v.Playing) || sb.GetPool(3).Voices.Any(v => v.Playing)) same = false;
        }
        Check("r46 audible vs silent replay: identical per-request plan/expiry/RNG over mixed hit/splat/shoot sequence; silent bank starts no Godot stream",
            same && acceptedA == acceptedS && variantsA == variantsS && acceptedA > 0 && ar.StateHash() == sr.StateHash() &&
            SamePoolSchedule(ab.GetPool(1), sb.GetPool(1)) && SamePoolSchedule(ab.GetPool(3), sb.GetPool(3)) &&
            ab.GetPool(1).Voices.Any(v => v.Playing) && ab.GetPool(3).Voices.Any(v => v.Playing) &&
            sb.GetPool(1).Voices.All(v => !v.Playing) && sb.GetPool(3).Voices.All(v => !v.Playing),
            $"accepted={acceptedA}/{acceptedS} variants={variantsA}/{variantsS} type1voices={ab.GetPool(1).Voices.Count}/{sb.GetPool(1).Voices.Count} type3voices={ab.GetPool(3).Voices.Count}/{sb.GetPool(3).Voices.Count} hash={ar.StateHash()}/{sr.StateHash()} next3={Next3(ar)}");
        var lastExpiry = Math.Max(ab.GetPool(1).ExpiresAt.Max(), ab.GetPool(3).ExpiresAt.Max());
        Check("r46 mixed audible/silent slots all expire by the same tick schedule (no wall-clock dependence)",
            ab.GetPool(1).ActiveCount((int)lastExpiry) == 0 && sb.GetPool(1).ActiveCount((int)lastExpiry) == 0 &&
            ab.GetPool(3).ActiveCount((int)lastExpiry) == 0 && sb.GetPool(3).ActiveCount((int)lastExpiry) == 0 &&
            ab.GetPool(1).ActiveCount(1110) > 0 && ab.GetPool(1).ActiveCount(1110) == sb.GetPool(1).ActiveCount(1110),
            $"lastExpiry={lastExpiry} type1active1110={ab.GetPool(1).ActiveCount(1110)}/{sb.GetPool(1).ActiveCount(1110)}");

        // Long GROAN clips (>1s) legitimately allow all 8 slots to fill; both audible and silent agree.
        var grA = new Mt19937(0x6A41u); var grS = new Mt19937(0x6A41u);
        var groansSame = true; var gAccA = 0; var gAccS = 0;
        for (var i = 0; i < 8; i++)
        {
            var tick = 9000 + 10 * i;
            director.PlayCueWithBoardRandom("zombie_groan", grA, tick, audible: true, bank: ab);
            var ga = Diag(director); if (director.LastFoleyStarted) gAccA++;
            director.PlayCueWithBoardRandom("zombie_groan", grS, tick, audible: false, bank: sb);
            var gs = Diag(director); if (director.LastFoleyStarted) gAccS++;
            if (ga != gs) groansSame = false;
        }
        director.PlayCueWithBoardRandom("zombie_groan", grA, 9080, audible: true, bank: ab);
        var ninthAStarted = director.LastFoleyStarted; var ninthAVariant = director.LastFoleyVariantDrawn;
        director.PlayCueWithBoardRandom("zombie_groan", grS, 9080, audible: false, bank: sb);
        var ninthSStarted = director.LastFoleyStarted; var ninthSVariant = director.LastFoleyVariantDrawn;
        var gpA = ab.GetPool(11); var gpS = sb.GetPool(11);
        Check("r46 long clips fill all 8 tick-active slots; 9th request is rejected before Rand(6) identically when audible or silent",
            groansSame && gAccA == 8 && gAccS == 8 && !ninthAStarted && !ninthSStarted && !ninthAVariant && !ninthSVariant &&
            gpA.Voices.Count == 8 && gpS.Voices.Count == 8 && gpA.ActiveCount(9080) == 8 && gpS.ActiveCount(9080) == 8 &&
            grA.StateHash() == grS.StateHash() && SamePoolSchedule(gpA, gpS),
            $"accepted={gAccA}/{gAccS} ninthStarted={ninthAStarted}/{ninthSStarted} ninthVariant={ninthAVariant}/{ninthSVariant} active9080={gpA.ActiveCount(9080)}/{gpS.ActiveCount(9080)} voices={gpA.Voices.Count}/{gpS.Voices.Count}");
        director.PlayCueWithBoardRandom("zombie_groan", grA, 9300, audible: true, bank: ab);
        var lateA = Diag(director);
        director.PlayCueWithBoardRandom("zombie_groan", grS, 9300, audible: false, bank: sb);
        var lateS = Diag(director);
        Check("r46 after long clips expire on the tick clock (tick 9300) slot0 is reused identically in both banks",
            lateA == lateS && lateA.Started && lateA.VariantDrawn && lateA.Update == 9300 &&
            grA.StateHash() == grS.StateHash() && gpA.Starts[0] == 9300 && gpA.Voices.Count == 8 &&
            gpA.ActiveCount(9300) == 1 && gpS.ActiveCount(9300) == 1 && SamePoolSchedule(gpA, gpS),
            $"started={lateA.Started}/{lateS.Started} slot0Start={gpA.Starts[0]} active9300={gpA.ActiveCount(9300)}/{gpS.ActiveCount(9300)} hash={grA.StateHash()}/{grS.StateHash()}");
    }

    // ---- 3. FOLEY_DIGGER flags 0x07: loop stream + one-at-a-time + StopFoleyCue ----
    private void RunDiggerDirect(AudioDirector director)
    {
        var bank = director.NewFoleyBank();
        var rng = new Mt19937(0xD166E1u); var reference = new Mt19937(0xD166E1u);
        reference.NextBelow(1);
        director.PlayCueWithBoardRandom("foley_digger", rng, 2000, audible: true, bank: bank);
        var pool = bank.GetPool(0x21); var voice = pool.Voices.FirstOrDefault();
        var ogg = voice?.Stream as AudioStreamOggVorbis;
        var life = voice?.Stream is null ? 0 : FoleyRules.VoiceLifeUpdates(voice.Stream.GetLength(), voice.PitchScale);
        Check("r46 foley_digger first request: Rand(1), actual Ogg Loop=true playing, tick slot live until StopFoley (no expiry)",
            director.LastFoleyStarted && !director.LastFoleyReused && director.LastFoleyVariantDrawn && director.LastFoleyVariant == 0 &&
            director.LastFoleyFile == "digger_zombie.ogg" && SameNext(rng, reference) && voice is not null && ogg is not null && ogg.Loop && voice.Playing &&
            pool.Voices.Count == 1 && pool.Starts.SequenceEqual(new[] { 2000 }) && pool.Lifetimes.SequenceEqual(new[] { life }) &&
            pool.Looping.SequenceEqual(new[] { true }) && pool.ExpiresAt.SequenceEqual(new[] { long.MaxValue }) &&
            pool.IsActive(0, 2500) && pool.IsActive(0, 999999) && MathF.Abs(voice.VolumeDb) < 1e-4f,
            $"voices={pool.Voices.Count} life={life} oggLoop={ogg?.Loop} playing={voice?.Playing} starts=[{string.Join(",", pool.Starts)}] expire={pool.ExpiresAt.FirstOrDefault()}");
        var hashAfterFirst = rng.StateHash();
        director.PlayCueWithBoardRandom("foley_digger", rng, 2500, audible: true, bank: bank);
        Check("r46 foley_digger ONE_AT_A_TIME at tick 2500 (past the 2.12s clip): reused, no Rand(1), start refreshed, loop still live/playing",
            director.LastFoleyReused && !director.LastFoleyStarted && !director.LastFoleyVariantDrawn &&
            rng.StateHash() == hashAfterFirst && SameNext(rng, reference) && pool.Voices.Count == 1 &&
            pool.Starts.SequenceEqual(new[] { 2500 }) && pool.Looping.SequenceEqual(new[] { true }) &&
            pool.ExpiresAt.SequenceEqual(new[] { long.MaxValue }) && pool.IsActive(0, 3000) && voice is not null && voice.Playing,
            $"reused={director.LastFoleyReused} started={director.LastFoleyStarted} variantDrawn={director.LastFoleyVariantDrawn} starts=[{string.Join(",", pool.Starts)}] playing={voice?.Playing}");
        director.StopFoleyCue("foley_digger", bank, 3000);
        Check("r46 foley_digger StopFoley at tick 3000: slot inactive from 3000, actual player stopped, RNG untouched",
            pool.Looping.SequenceEqual(new[] { false }) && pool.ExpiresAt.SequenceEqual(new[] { 3000L }) &&
            !pool.IsActive(0, 3000) && pool.ActiveCount(3000) == 0 && voice is not null && !voice.Playing &&
            rng.StateHash() == hashAfterFirst && SameNext(rng, reference) && pool.Voices.Count == 1,
            $"loop={pool.Looping.FirstOrDefault()} expire={pool.ExpiresAt.FirstOrDefault()} playing={voice?.Playing} active={pool.ActiveCount(3000)}");
        reference.NextBelow(1);
        director.PlayCueWithBoardRandom("foley_digger", rng, 3001, audible: true, bank: bank);
        Check("r46 foley_digger after StopFoley is a fresh instance: Rand(1) again, same slot0 loops/plays anew",
            director.LastFoleyStarted && !director.LastFoleyReused && director.LastFoleyVariantDrawn && director.LastFoleyVariant == 0 &&
            SameNext(rng, reference) && pool.Starts.SequenceEqual(new[] { 3001 }) && pool.Looping.SequenceEqual(new[] { true }) &&
            pool.ExpiresAt.SequenceEqual(new[] { long.MaxValue }) && pool.IsActive(0, 3500) && voice is not null && voice.Playing && pool.Voices.Count == 1,
            $"started={director.LastFoleyStarted} reused={director.LastFoleyReused} starts=[{string.Join(",", pool.Starts)}] playing={voice?.Playing} hash={rng.StateHash()}/{reference.StateHash()}");
        director.ReleaseFoleyBank(bank);
    }

    // ---- 4. FOLEY_WINMUSIC flags 0x08 USES_MUSIC_VOLUME / dynamic rehookup ----
    private void RunMusicVolume(AudioDirector director)
    {
        var savedMusic = MenuSettings.MusicVolume; var savedSfx = MenuSettings.SfxVolume;
        try
        {
            MenuAudio.SetMusicVolume(0.3f);
            MenuAudio.SetSfxVolume(0.8f);
            var expected = FoleyRules.UsesMusicVolumeDb(0.3f, 0.8f);
            var bank = director.NewFoleyBank();
            var rng = new Mt19937(0x8A11u); var reference = new Mt19937(0x8A11u); reference.NextBelow(1);
            director.PlayCueWithBoardRandom("win", rng, 7000, audible: true, bank: bank);
            var pool = bank.GetPool(0x3B); var voice = pool.Voices.FirstOrDefault();
            var sfxIdx = AudioServer.GetBusIndex(new StringName("Sfx"));
            var busDb = sfxIdx >= 0 ? AudioServer.GetBusVolumeDb(sfxIdx) : float.NaN;
            var effective = voice is null ? float.NaN : voice.VolumeDb + busDb;
            Check("r46 win flags 0x08: voice gain = 20log10(MusicVolume/SfxVolume); with Sfx bus effective gain = 20log10(MusicVolume)",
                voice is not null && voice.Playing && pool.MusicVolume.SequenceEqual(new[] { true }) &&
                MathF.Abs(voice.VolumeDb - expected) < 1e-3f && MathF.Abs(director.LastFoleyVolumeDb - expected) < 1e-3f &&
                MathF.Abs(effective - 20f * MathF.Log10(0.3f)) < 0.05f && SameNext(rng, reference) &&
                !director.LastFoleyPitchDrawn && director.LastFoleyVariantDrawn && director.LastFoleyVariant == 0,
                $"music=0.30 sfx=0.80 expected={expected:F3}dB voiceDb={voice?.VolumeDb:F3} busDb={busDb:F3} effective={effective:F3} expectedEffective={20f * MathF.Log10(0.3f):F3}dB");
            MenuAudio.SetMusicVolume(0.6f);
            var expected2 = FoleyRules.UsesMusicVolumeDb(0.6f, 0.8f);
            Check("r46 win playing voice follows MusicVolume change (RehookupSoundWithMusicVolume at fixed SfxVolume 0.8)",
                voice is not null && MathF.Abs(voice.VolumeDb - expected2) < 1e-3f && voice.Playing,
                $"expected={expected2:F3}dB actual={voice?.VolumeDb:F3}dB");
            MenuAudio.SetSfxVolume(0.5f);
            var expected3 = FoleyRules.UsesMusicVolumeDb(0.6f, 0.5f);
            var busDb3 = sfxIdx >= 0 ? AudioServer.GetBusVolumeDb(sfxIdx) : float.NaN;
            var effective3 = voice is null ? float.NaN : voice.VolumeDb + busDb3;
            Check("r46 win voice compensates SfxVolume change too: gain=Music/Sfx, effective still Music (0.6)",
                voice is not null && MathF.Abs(voice.VolumeDb - expected3) < 1e-3f &&
                MathF.Abs(effective3 - 20f * MathF.Log10(0.6f)) < 0.05f,
                $"expected={expected3:F3}dB actual={voice?.VolumeDb:F3}dB busDb={busDb3:F3} effective={effective3:F3}");
            director.PlayCueWithBoardRandom("hit", new Mt19937(0x8A12u), 7001, audible: true, bank: bank);
            var hitVoice = bank.GetPool(1).Voices.FirstOrDefault();
            Check("r46 non-flag8 Foley (hit) keeps 0 dB per-voice gain while Music/Sfx sliders are non-default",
                hitVoice is not null && MathF.Abs(hitVoice.VolumeDb) < 1e-4f && hitVoice.Playing,
                $"hitVoiceDb={hitVoice?.VolumeDb:F3} winVoiceDb={voice?.VolumeDb:F3}");
            MenuAudio.SetSfxVolume(0f);
            Check("r46 win voice silences at SfxVolume 0 (flags 0x08 ApplyMusicVolume floor) while slot schedule stays tick-live",
                voice is not null && MathF.Abs(voice.VolumeDb + 80f) < 0.05f && pool.IsActive(0, 7000) &&
                !pool.IsActive(0, (int)pool.ExpiresAt[0]), $"voiceDb={voice?.VolumeDb:F2} active7000={pool.IsActive(0, 7000)} expire={pool.ExpiresAt.FirstOrDefault()}");
            director.ReleaseFoleyBank(bank);
        }
        finally
        {
            MenuAudio.SetMusicVolume(savedMusic);
            MenuAudio.SetSfxVolume(savedSfx);
            director.ApplyBusVolumes(savedMusic, savedSfx);
        }
    }

    // ---- 5. Per-board bank cleanup when the owning scene leaves the tree ----
    private async Task RunBankCleanup(AudioDirector director)
    {
        var before = director.RuntimeFoleyBankCount;
        var owner = new Node2D { Name = "R46BankOwner" }; AddChild(owner);
        var bridge = new LevelAudioBridge(owner);
        bridge.BindBoardRandom(new Mt19937(0x46B01u), () => 1000);
        var bank = bridge.FoleyBank;
        Check("r46 BindBoardRandom registers one owned runtime Foley bank", bank is not null && director.RuntimeFoleyBankCount == before + 1 && bridge.FoleyBank == bank);
        if (bank is null) { owner.QueueFree(); return; }
        director.PlayCueWithBoardRandom("hit", new Mt19937(0x46B02u), 1000, audible: true, bank: bank);
        var pool = bank.GetPool(1); var voice = pool.Voices.FirstOrDefault();
        Check("r46 fresh bank holds a real playing Foley voice under AudioDirector", voice is not null && voice.Playing && pool.Voices.Count == 1 && director.RuntimeFoleyBankCount == before + 1);
        RemoveChild(owner);
        var immediate = director.RuntimeFoleyBankCount == before && bridge.FoleyBank is null && pool.Voices.Count == 0 &&
                        (voice is null || voice.IsQueuedForDeletion() || !GodotObject.IsInstanceValid(voice));
        owner.QueueFree();
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        var freed = voice is null || !GodotObject.IsInstanceValid(voice);
        Check("r46 scene owner TreeExiting releases its Foley bank, removes registration and frees the voice node",
            immediate && freed, $"before={before} after={director.RuntimeFoleyBankCount} bridgeBankNull={bridge.FoleyBank is null} voices={pool.Voices.Count} freed={freed}");
        director.ReleaseFoleyBank(bank);
        Check("r46 ReleaseFoleyBank is idempotent and never changes the live bank count", director.RuntimeFoleyBankCount == before);
        var cycles = true;
        for (var i = 0; i < 5; i++)
        {
            var o = new Node2D { Name = "R46Cycle" + i }; AddChild(o);
            var b = new LevelAudioBridge(o);
            b.BindBoardRandom(new Mt19937(100u + (uint)i), () => 1000);
            director.PlayCueWithBoardRandom("hit", new Mt19937(200u + (uint)i), 1000, audible: true, b.FoleyBank);
            cycles &= director.RuntimeFoleyBankCount == before + 1 && b.FoleyBank is not null && b.FoleyBank.GetPool(1).Voices.Count == 1;
            RemoveChild(o); o.QueueFree();
            cycles &= director.RuntimeFoleyBankCount == before;
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        }
        Check("r46 five bridge open/exit cycles recycle their banks without accumulating nodes or registrations",
            cycles && director.RuntimeFoleyBankCount == before, $"liveBanks={director.RuntimeFoleyBankCount} before={before}");
    }

    // ---- 6. Real LevelRuntime sod roll: FOLEY_DIGGER plays looping at SodStartTick, stops at SodEndTick ----
    private sealed class Rig { public required LevelRuntime R; public required ActorSceneBridge B; public required LevelAudioBridge A; public required Node2D Layer; }

    private Rig Make(LevelAssets assets, GameData data, LevelDefinition def, uint seed, string tag)
    {
        var plan = LevelInterpreter.Interpret(def, data);
        var layer = new Node2D { Name = tag }; AddChild(layer);
        var bridge = new ActorSceneBridge(assets);
        var audio = new LevelAudioBridge(this);
        var runtime = new LevelRuntime(data, def, plan, assets, audio, bridge, layer, seed: seed, playerName: "FoleyTickR46", deferStartupAudio: false,
            chooserProfile: new SeedChooserProfile { Level = 8, Unlocks = new[] { "PEASHOOTER" } }, chooserPolicy: SeedChooserPolicyKind.UnlockCount);
        if (runtime.Phase == LevelPhase.Chooser) runtime.ConfirmChooser(new[] { "PEASHOOTER" });
        return new Rig { R = runtime, B = bridge, A = audio, Layer = layer };
    }

    private static LevelDefinition SodDefinition() => new()
    {
        SchemaVersion = LevelDefinition.CurrentSchemaVersion,
        Index = 1, Id = "r46-digger-sod", Area = 1, Sub = 1, Type = "adventure",
        Terrain = new LevelTerrainDefinition { Kind = "day", Rows = 1, PlayableRows = new List<int> { 0 } },
        StartingSun = 25,
        SeedBank = new LevelSeedBankDefinition { Mode = "locked", Capacity = 1, Seeds = new List<string> { "PEASHOOTER" } },
        AllowedZombies = new List<string> { "ZOMBIE" },
        Lawn = new LevelLawnDefinition
        {
            MowerEntryTicks = 0,
            SodRoll = new LevelSodRollDefinition { StartTick = 20, EndTick = 60, Reanim = "none", Foley = "digger_zombie.ogg" },
        },
        Waves = new LevelWavesDefinition
        {
            Mode = "script", Count = 1, FirstCountdown = 100000,
            Script = new List<LevelScriptWaveDefinition> { new() { Countdown = 100000, Flag = false, HugeWave = false, Zombies = new List<string> { "ZOMBIE" } } },
        },
    };

    private void RunDiggerRuntime(AudioDirector director)
    {
        var assets = new LevelAssets(); var data = GameDataLoader.LoadEmbedded();
        var rig = Make(assets, data, SodDefinition(), 20261216u, "R46DiggerRuntime");
        var pool = rig.A.FoleyBank?.GetPool(0x21);
        var guard = 0;
        while (rig.R.Tick < 2 && guard++ < 20) rig.R.Step();
        var voice = pool?.Voices.FirstOrDefault();
        var ogg = voice?.Stream as AudioStreamOggVorbis;
        var expectedLife = voice?.Stream is null ? 0 : FoleyRules.VoiceLifeUpdates(voice.Stream.GetLength(), voice.PitchScale);
        Check("r46 real LevelRuntime sod start (update 2): FOLEY_DIGGER actual Ogg loop playing, slot live until StopFoley, Rand(1) only",
            rig.R.HasSod && rig.R.SodStartTick == 20 && rig.R.SodEndTick == 60 && rig.R.Tick == 2 && rig.R.TimelineTick == 20 &&
            director.LastFoleyCue == "foley_digger" && director.LastFoleyUpdateCount == 2 && director.LastFoleyStarted &&
            !director.LastFoleyReused && director.LastFoleyVariantDrawn && director.LastFoleyVariant == 0 && !director.LastFoleyPitchDrawn &&
            pool is not null && voice is not null && ogg is not null && ogg.Loop && voice.Playing && pool.Voices.Count == 1 &&
            pool.Starts.SequenceEqual(new[] { 2 }) && pool.Looping.SequenceEqual(new[] { true }) && pool.ExpiresAt.SequenceEqual(new[] { long.MaxValue }) &&
            pool.Lifetimes.SequenceEqual(new[] { expectedLife }) && pool.Files.SequenceEqual(new[] { "digger_zombie.ogg" }) &&
            pool.IsActive(0, 3) && pool.IsActive(0, 999999),
            $"tick={rig.R.Tick} timeline={rig.R.TimelineTick} start={rig.R.SodStartTick} end={rig.R.SodEndTick} life={expectedLife}/{pool?.Lifetimes.FirstOrDefault()} loop={pool?.Looping.FirstOrDefault()} oggLoop={ogg?.Loop} playing={voice?.Playing}");
        guard = 0;
        while (rig.R.Tick < 6 && guard++ < 20) rig.R.Step();
        Check("r46 real LevelRuntime SodEndTick (update 6): FOLEY_DIGGER stop marks slot inactive at 6 and stops the real player",
            rig.R.Tick == 6 && rig.R.TimelineTick == 60 && rig.R.Phase == LevelPhase.Battle && pool is not null && voice is not null &&
            pool.Starts.SequenceEqual(new[] { 2 }) && pool.Looping.SequenceEqual(new[] { false }) && pool.ExpiresAt.SequenceEqual(new[] { 6L }) &&
            !pool.IsActive(0, 6) && pool.ActiveCount(6) == 0 && pool.ActiveCount(100000) == 0 && pool.Voices.Count == 1 && !voice.Playing,
            $"tick={rig.R.Tick} timeline={rig.R.TimelineTick} phase={rig.R.Phase} starts=[{string.Join(",", pool?.Starts ?? new List<int>())}] loop={pool?.Looping.FirstOrDefault()} expire={pool?.ExpiresAt.FirstOrDefault()} playing={voice?.Playing}");
        rig.A.ReleaseFoleyBank();
        rig.B.Clear(); rig.Layer.QueueFree();
    }
}
