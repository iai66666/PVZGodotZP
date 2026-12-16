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
/// r47 / R46A-01 regression probe — positive form of CriticR46PauseProbe.
/// While the tree is paused the LevelRuntime 100 Hz tick clock is frozen, but real
/// non-loop Foley players (ProcessMode=Always) finish in wall time. The next request
/// after unpause must apply the core's pre-guard ReleaseFinishedInstances (0x514f70)
/// before HasFoleyPlayedTooRecently (0x514fe0), so a finished real voice no longer blocks
/// or occupies a slot: hit consumes pitch+Rand(3) again; eight finished groans free all
/// slots and the ninth request consumes Rand(6). Silent replay (audible:false) never
/// started a stream, so it must stay on the r46 tick-only expiry schedule.
/// </summary>
public partial class FoleyPauseR47Probe : Node2D
{
    private int _checks;
    private int _failures;

    private void Check(string name, bool ok, string detail = "")
    {
        _checks++; if (!ok) _failures++;
        var line = "FOLEYPAUSE47 " + (ok ? "PASS " : "FAIL ") + name + (detail.Length > 0 ? " | " + detail : "");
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

    public override async void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        try
        {
            var director = AudioDirector.Instance;
            Check("AudioDirector autoload present", director is not null);
            if (director is not null)
            {
                GD.Print($"FOLEYPAUSE47 ENV os={OS.GetName()} display={DisplayServer.GetName()} audioDriver={AudioServer.GetDriverName()} mixRate={AudioServer.GetMixRate()} dummy={AudioServer.GetDriverName().Contains("Dummy")}");
                await RunHitPause(director);
                await RunGroanFullPoolPause(director);
                await RunSilentReplayPause(director);
            }
        }
        catch (Exception ex)
        {
            _failures++;
            GD.PrintErr("FOLEYPAUSE47 EXCEPTION " + ex);
        }
        GetTree().Paused = false;
        GD.Print($"FOLEYPAUSE47 SUMMARY checks={_checks} failures={_failures}");
        GetTree().Quit(_failures == 0 && _checks > 0 ? 0 : 1);
    }

    // ---- A. CriticR46PauseProbe hit: tick1000 -> pause1.2s -> tick1001 hit ----
    private async Task RunHitPause(AudioDirector d)
    {
        var bank = d.NewFoleyBank();
        var rng = new Mt19937(0x463Au);
        d.PlayCueWithBoardRandom("hit", rng, 1000, audible: true, bank: bank);
        var pool = bank.GetPool(1);
        var v = pool.Voices.FirstOrDefault();
        var life = d.LastFoleyLifetimeUpdates;
        var exp = d.LastFoleyExpiresAt;
        var clipSeconds = v?.Stream?.GetLength() ?? 0d;
        Check("paused-hit setup: audible hit at tick1000 is really Playing and tick-active in slot0",
            d.LastFoleyStarted && d.LastFoleyVariantDrawn && d.LastFoleyPitchDrawn && v is not null && v.Playing &&
            pool.Voices.Count == 1 && pool.Sounded.SequenceEqual(new[] { true }) && pool.IsActive(0, 1000) &&
            life > 0 && exp == 1000 + life,
            $"started={d.LastFoleyStarted} variantDrawn={d.LastFoleyVariantDrawn} playing={v?.Playing} life={life} expire={exp} sounded=[{string.Join(",", pool.Sounded)}]");
        GD.Print($"FOLEYPAUSE47 HIT0 Playing={v?.Playing} len={clipSeconds:F6} pitch={v?.PitchScale:F6} life={life} expire={exp} rng={rng.StateHash()}");

        // Real in-level pause freezes LevelRuntime.Advance (tick stays 1000); the Always
        // ProcessMode SFX player keeps running and finishes the 0.68s clip in wall time.
        GetTree().Paused = true;
        var t0 = (long)Time.GetTicksMsec();
        await WaitUntil(t0, 1200);
        var playingDuringPause = v?.Playing ?? true;
        var metadataDuringPause = pool.IsActive(0, 1000) && pool.IsSounded(0);
        GD.Print($"FOLEYPAUSE47 AFTER1200PAUSED Playing={playingDuringPause} metadataActiveAtTick1000={pool.IsActive(0, 1000)} sounded={pool.IsSounded(0)} expiry={exp}");
        GetTree().Paused = false;
        Check("during 1.2s pause the real hit voice stopped while tick metadata stayed frozen active",
            !playingDuringPause && metadataDuringPause,
            $"playing={playingDuringPause} activeAtTick1000={pool.IsActive(0, 1000)} sounded={pool.IsSounded(0)} expiry={exp}");

        // Resume at the next tick as LevelScene.AdvanceRuntime would: tick1001, delta=1.
        // Critic used a fresh stream seed 0x463B for this request; expected pitch + Rand(3).
        var rng2 = new Mt19937(0x463Bu);
        var reference = new Mt19937(0x463Bu);
        var expectedPitch = (float)reference.NextFloatRange(10.0);
        var expectedVariant = reference.NextBelow(3);
        d.PlayCueWithBoardRandom("hit", rng2, 1001, audible: true, bank: bank);
        GD.Print($"FOLEYPAUSE47 AFTERPAUSE tick1001 Started={d.LastFoleyStarted} AcceptedVariant={d.LastFoleyVariantDrawn} Variant={d.LastFoleyVariant} PitchDrawn={d.LastFoleyPitchDrawn} Released={d.LastFoleyReleasedFinished} voices={pool.Voices.Count} active={pool.ActiveCount(1001)} playingCount={pool.Voices.Count(x => x.Playing)} starts=[{string.Join(",", pool.Starts)}] next3={Next3(rng2)} hash={rng2.StateHash()}");
        Check("r47 hit after pause: pre-guard release frees finished slot, tick1001 hit accepted and consumes pitch+Rand(3)",
            d.LastFoleyReleasedFinished == 1 && d.LastFoleyStarted && d.LastFoleyPitchDrawn &&
            MathF.Abs(d.LastFoleyPitchSemitones - expectedPitch) < 1e-4f && d.LastFoleyVariantDrawn &&
            d.LastFoleyVariant == expectedVariant && d.LastFoleyFile == FoleyCueTable.Get("hit").Candidates[expectedVariant] &&
            d.LastFoleyUpdateCount == 1001 && d.LastFoleyExpiresAt == 1001 + d.LastFoleyLifetimeUpdates &&
            rng2.StateHash() == reference.StateHash() && Next3(rng2) == Next3(reference) &&
            pool.Voices.Count == 1 && v is not null && v.Playing && pool.Sounded.SequenceEqual(new[] { true }) &&
            pool.Starts.SequenceEqual(new[] { 1001 }) && pool.ActiveCount(1001) == 1 &&
            d.LastFoleyExpiresAt == pool.ExpiresAt[0] && d.LastFoleyExpiresAt == 1001 + d.LastFoleyLifetimeUpdates,
            $"released={d.LastFoleyReleasedFinished} started={d.LastFoleyStarted} pitchDrawn={d.LastFoleyPitchDrawn} pitch={d.LastFoleyPitchSemitones:F5}/{expectedPitch:F5} variantDrawn={d.LastFoleyVariantDrawn} variant={d.LastFoleyVariant}/{expectedVariant} voices={pool.Voices.Count} playing={v?.Playing} active={pool.ActiveCount(1001)} starts=[{string.Join(",", pool.Starts)}] hash={rng2.StateHash()}/{reference.StateHash()}");
        d.ReleaseFoleyBank(bank);
    }

    // ---- B. CriticR46PauseProbe groan: 8 slots -> pause4s -> tick9080 request ----
    private async Task RunGroanFullPoolPause(AudioDirector d)
    {
        var bank = d.NewFoleyBank();
        var rng = new Mt19937(0x6A46u);
        for (var i = 0; i < 8; i++)
            d.PlayCueWithBoardRandom("zombie_groan", rng, 9000 + 10 * i, audible: true, bank: bank);
        var gp = bank.GetPool(11);
        var expectedStarts = Enumerable.Range(0, 8).Select(i => 9000 + 10 * i).ToArray();
        GD.Print($"FOLEYPAUSE47 GROAN8 starts=[{string.Join(",", gp.Starts)}] lives=[{string.Join(",", gp.Lifetimes)}] expires=[{string.Join(",", gp.ExpiresAt)}] voices={gp.Voices.Count} activeAt9070={gp.ActiveCount(9070)} playingAt9070={gp.Voices.Count(x => x.Playing)}");
        Check("paused-groan setup: 8 real groans occupy all 8 slots, all Playing and tick-active at tick9070",
            gp.Voices.Count == 8 && gp.Starts.SequenceEqual(expectedStarts) && gp.Sounded.Count == 8 && gp.Sounded.All(x => x) &&
            gp.ActiveCount(9070) == 8 && gp.Voices.All(x => x.Playing),
            $"voices={gp.Voices.Count} playing={gp.Voices.Count(x => x.Playing)} active9070={gp.ActiveCount(9070)} sounded=[{string.Join(",", gp.Sounded)}]");

        GetTree().Paused = true;
        var t0 = (long)Time.GetTicksMsec();
        await WaitUntil(t0, 4000);
        var playingAfterPause = gp.Voices.Count(x => x.Playing);
        var activeAt9070AfterPause = gp.ActiveCount(9070);
        var activeAt9080AfterPause = gp.ActiveCount(9080);
        GD.Print($"FOLEYPAUSE47 GROAN8 AFTER4000PAUSED playing={playingAfterPause} activeAt9070={activeAt9070AfterPause} activeAt9080={activeAt9080AfterPause}");
        GetTree().Paused = false;
        Check("during 4s pause all 8 real groan voices ended while tick metadata still marks 8 slots active",
            playingAfterPause == 0 && activeAt9070AfterPause == 8 && activeAt9080AfterPause == 8,
            $"playing={playingAfterPause} active9070={activeAt9070AfterPause} active9080={activeAt9080AfterPause}");

        // The ninth request at tick9080 has guard deltas >= 10 but the pool is tick-full.
        // Original 0x514f70 releases all 8 finished instances; then Rand(6) is drawn.
        var reference = rng.Clone();
        var expectedVariant = reference.NextBelow(6);
        d.PlayCueWithBoardRandom("zombie_groan", rng, 9080, audible: true, bank: bank);
        GD.Print($"FOLEYPAUSE47 GROAN8 AFTERPAUSE tick9080 Started={d.LastFoleyStarted} VariantDrawn={d.LastFoleyVariantDrawn} Variant={d.LastFoleyVariant} Released={d.LastFoleyReleasedFinished} active={gp.ActiveCount(9080)} playingCount={gp.Voices.Count(x => x.Playing)} starts=[{string.Join(",", gp.Starts)}] hash={rng.StateHash()}");
        Check("r47 groans after pause: 8 finished voices released pre-guard, tick9080 ninth groan accepted and consumes Rand(6)",
            d.LastFoleyReleasedFinished == 8 && d.LastFoleyStarted && d.LastFoleyVariantDrawn && d.LastFoleyVariant == expectedVariant &&
            d.LastFoleyFile == FoleyCueTable.Get("zombie_groan").Candidates[expectedVariant] && d.LastFoleyUpdateCount == 9080 &&
            d.LastFoleyExpiresAt == 9080 + d.LastFoleyLifetimeUpdates && rng.StateHash() == reference.StateHash() &&
            gp.Voices.Count == 8 && gp.Voices[0].Playing && gp.Voices.Count(x => x.Playing) == 1 &&
            gp.ActiveCount(9080) == 1 && gp.Starts[0] == 9080 && gp.Starts.Skip(1).All(s => s == int.MinValue) &&
            gp.Sounded[0] && gp.Sounded.Skip(1).All(s => !s) && gp.ExpiresAt[0] == d.LastFoleyExpiresAt &&
            gp.ExpiresAt.Skip(1).All(e => e == 9080),
            $"released={d.LastFoleyReleasedFinished} started={d.LastFoleyStarted} variantDrawn={d.LastFoleyVariantDrawn} variant={d.LastFoleyVariant}/{expectedVariant} voices={gp.Voices.Count} playing={gp.Voices.Count(x => x.Playing)} active={gp.ActiveCount(9080)} starts=[{string.Join(",", gp.Starts)}] expiries=[{string.Join(",", gp.ExpiresAt)}] hash={rng.StateHash()}/{reference.StateHash()}");

        // The newly accepted groan is genuinely playing; a same-type request one tick later
        // must still hit the 10-update guard (release-finished leaves a playing voice alone).
        var rngNext = new Mt19937(0x6A47u);
        var rngNextHash = rngNext.StateHash();
        d.PlayCueWithBoardRandom("zombie_groan", rngNext, 9081, audible: true, bank: bank);
        Check("r47 playing voice is not released: same-type request at tick9081 is guard-blocked with no Rand(6)",
            !d.LastFoleyStarted && !d.LastFoleyVariantDrawn && d.LastFoleyReleasedFinished == 0 &&
            gp.Voices[0].Playing && gp.ActiveCount(9081) == 1 && rngNext.StateHash() == rngNextHash,
            $"started={d.LastFoleyStarted} variantDrawn={d.LastFoleyVariantDrawn} released={d.LastFoleyReleasedFinished} playing={gp.Voices[0].Playing} active={gp.ActiveCount(9081)} rngChanged={rngNext.StateHash() != rngNextHash}");
        d.ReleaseFoleyBank(bank);
    }

    // ---- C. audible:false silent replay must NOT use wall-clock Playing to release ----
    private async Task RunSilentReplayPause(AudioDirector d)
    {
        var bank = d.NewFoleyBank();
        var rng = new Mt19937(0x463Au);
        d.PlayCueWithBoardRandom("hit", rng, 1000, audible: false, bank: bank);
        var pool = bank.GetPool(1);
        var v = pool.Voices.FirstOrDefault();
        var exp = d.LastFoleyExpiresAt;
        Check("silent replay setup: audible:false hit is tick-active slot0, Sounded=false, starts no stream",
            d.LastFoleyStarted && v is not null && !v.Playing && pool.Sounded.SequenceEqual(new[] { false }) &&
            pool.IsActive(0, 1000) && exp == 1000 + d.LastFoleyLifetimeUpdates && MathF.Abs((v?.VolumeDb ?? 0f) + 80f) < 0.01f,
            $"started={d.LastFoleyStarted} playing={v?.Playing} sounded=[{string.Join(",", pool.Sounded)}] expire={exp} active={pool.IsActive(0, 1000)} volDb={v?.VolumeDb:F2}");

        GetTree().Paused = true;
        var t0 = (long)Time.GetTicksMsec();
        await WaitUntil(t0, 1200);
        GetTree().Paused = false;

        // Same tick1001 request as the audible case, but silent replay never started a
        // stream: its Playing=false is not an end. Guard must still block (pitch only).
        var rng2 = new Mt19937(0x463Bu);
        var reference2 = new Mt19937(0x463Bu);
        var expectedPitch = (float)reference2.NextFloatRange(10.0);
        d.PlayCueWithBoardRandom("hit", rng2, 1001, audible: false, bank: bank);
        GD.Print($"FOLEYPAUSE47 SILENT AFTERPAUSE tick1001 Started={d.LastFoleyStarted} VariantDrawn={d.LastFoleyVariantDrawn} PitchDrawn={d.LastFoleyPitchDrawn} Released={d.LastFoleyReleasedFinished} active={pool.ActiveCount(1001)} sounded=[{string.Join(",", pool.Sounded)}] hash={rng2.StateHash()}");
        Check("r47 silent replay after pause: audible:false slot stays tick-active (released=0), tick1001 is guard-blocked with pitch token only",
            d.LastFoleyReleasedFinished == 0 && d.LastFoleyPitchDrawn && MathF.Abs(d.LastFoleyPitchSemitones - expectedPitch) < 1e-4f &&
            !d.LastFoleyStarted && !d.LastFoleyVariantDrawn && rng2.StateHash() == reference2.StateHash() &&
            pool.ActiveCount(1001) == 1 && pool.Starts.SequenceEqual(new[] { 1000 }) && !pool.IsSounded(0),
            $"released={d.LastFoleyReleasedFinished} pitchDrawn={d.LastFoleyPitchDrawn} pitch={d.LastFoleyPitchSemitones:F5}/{expectedPitch:F5} started={d.LastFoleyStarted} variantDrawn={d.LastFoleyVariantDrawn} active={pool.ActiveCount(1001)} starts=[{string.Join(",", pool.Starts)}] hash={rng2.StateHash()}/{reference2.StateHash()}");

        // After the pause the tick schedule still runs: hit expires at its r46 tick 1068.
        var rng3 = new Mt19937(0x463Cu);
        var reference3 = new Mt19937(0x463Cu);
        var expectedPitch3 = (float)reference3.NextFloatRange(10.0);
        var expectedVariant3 = reference3.NextBelow(3);
        d.PlayCueWithBoardRandom("hit", rng3, (int)exp, audible: false, bank: bank);
        Check("r47 silent replay tick expiry unchanged after pause: request at expiry=1068 accepted into slot0 with pitch+Rand(3)",
            d.LastFoleyReleasedFinished == 0 && d.LastFoleyStarted && d.LastFoleyPitchDrawn &&
            MathF.Abs(d.LastFoleyPitchSemitones - expectedPitch3) < 1e-4f && d.LastFoleyVariantDrawn &&
            d.LastFoleyVariant == expectedVariant3 && rng3.StateHash() == reference3.StateHash() &&
            pool.Starts.SequenceEqual(new[] { (int)exp }) && pool.ActiveCount((int)exp) == 1 &&
            d.LastFoleyExpiresAt == exp + d.LastFoleyLifetimeUpdates && !pool.IsSounded(0),
            $"started={d.LastFoleyStarted} pitchDrawn={d.LastFoleyPitchDrawn} variantDrawn={d.LastFoleyVariantDrawn} variant={d.LastFoleyVariant}/{expectedVariant3} starts=[{string.Join(",", pool.Starts)}] active={pool.ActiveCount((int)exp)} hash={rng3.StateHash()}/{reference3.StateHash()}");
        d.ReleaseFoleyBank(bank);
    }
}
