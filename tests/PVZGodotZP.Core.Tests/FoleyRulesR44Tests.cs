using System;
using System.Collections.Generic;
using System.Linq;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>
/// r44 / R43A-02b,c — pure oracle for local PvzpFoley request semantics:
///  * 0x514fe0 scans active voices of the same type; signed (updateCount - startTime) < 10
///    blocks, delta 9 blocked, delta 10 first accepted, inactive slots never block;
///  * wrapper/appear pitch RandFloat(pitchRange) is consumed BEFORE core guard/pool and
///    even when core drops the request; pitchRange 0 draws nothing;
///  * core consumes exactly one shared Rand(variantCount) only when guard and 8-slot pool
///    admit the request (blocked/full-pool requests consume no variant token);
///  * pitch scale = powf(1.0594630943592953, semitones).
/// </summary>
public class FoleyRulesR44Tests
{
    [Fact]
    public void Guard_TenUpdateDifference_OnlyActiveVoices_Boundary9Blocked_10Allowed()
    {
        var voices = new List<FoleyVoiceState> { new(true, 500), new(false, 499) };
        Assert.True(FoleyRules.IsBlockedByGuard(500, voices));
        Assert.True(FoleyRules.IsBlockedByGuard(508, voices));
        Assert.True(FoleyRules.IsBlockedByGuard(509, voices)); // delta 9 → < 10 blocks
        Assert.False(FoleyRules.IsBlockedByGuard(510, voices)); // delta 10 → first allowed tick

        var inactive = new List<FoleyVoiceState> { new(false, 500) };
        Assert.False(FoleyRules.IsBlockedByGuard(500, inactive)); // finished voices released

        // Guard scans every one of the 8 slots, not just the newest or the first free slot.
        var mixed = new List<FoleyVoiceState>
        {
            new(true, 0), new(false, 999), new(true, 600), new(false, 0),
        };
        Assert.True(FoleyRules.IsBlockedByGuard(605, mixed));
        Assert.True(FoleyRules.IsBlockedByGuard(609, mixed));
        Assert.False(FoleyRules.IsBlockedByGuard(610, mixed));
    }

    [Fact]
    public void Plan_Boundary_Delta9ConsumesNothing_Delta10ConsumesOneVariantToken()
    {
        var voices = new List<FoleyVoiceState> { new(true, 501), new(false, 0) };
        var rng = new Mt19937(0xBEEFu);
        var reference = new Mt19937(0xBEEFu);

        var blocked = FoleyRules.Plan(rng, 510, voices, 6, 0f, false); // delta 9
        Assert.False(blocked.Accepted);
        Assert.False(blocked.PitchDrawn);
        Assert.False(blocked.VariantDrawn);
        Assert.Equal(-1, blocked.VariantIndex);
        Assert.Equal(-1, blocked.SlotIndex);
        Assert.Equal(reference.NextUInt32(), rng.NextUInt32()); // RNG untouched

        var expected = reference.NextBelow(6);
        var allowed = FoleyRules.Plan(rng, 511, voices, 6, 0f, false); // delta 10
        Assert.True(allowed.Accepted);
        Assert.False(allowed.PitchDrawn); // PlayFoleyPitch(GROAN, 0)
        Assert.True(allowed.VariantDrawn);
        Assert.Equal(expected, allowed.VariantIndex);
        Assert.Equal(1, allowed.SlotIndex); // first free slot
        Assert.Equal(reference.NextUInt32(), rng.NextUInt32());
    }

    [Fact]
    public void Plan_InactiveSlot_IsReusedBeforeAppending_AndDrawsVariantOnly()
    {
        var voices = new List<FoleyVoiceState> { new(true, 0), new(false, 123) };
        var rng = new Mt19937(0x515188u);
        var reference = new Mt19937(0x515188u);
        var expected = reference.NextBelow(9); // BRAINS 9-file pool
        var attempt = FoleyRules.Plan(rng, 10, voices, 9, 0f, false); // first voice start 0 → delta 10
        Assert.True(attempt.Accepted);
        Assert.Equal(1, attempt.SlotIndex);
        Assert.Equal(expected, attempt.VariantIndex);
        Assert.False(attempt.PitchDrawn);
        Assert.Equal(reference.NextUInt32(), rng.NextUInt32());
    }

    [Fact]
    public void PlayFoleyWrapper_ConsumesRandFloatBeforeGuard_EvenWhenBlocked_ThenVariantOnlyIfAccepted()
    {
        // LOW_GROAN: pitchRange 2.0, 2 variants. Blocked at delta 9 still spends the pitch token.
        var blockedVoices = new List<FoleyVoiceState> { new(true, 700) };
        var rngBlocked = new Mt19937(0x515262u);
        var refBlocked = new Mt19937(0x515262u);
        var blockedPitch = (float)refBlocked.NextFloatRange(2.0);
        var blocked = FoleyRules.Plan(rngBlocked, 709, blockedVoices, 2, 2f, true);
        Assert.False(blocked.Accepted);
        Assert.True(blocked.PitchDrawn);
        Assert.Equal(blockedPitch, blocked.PitchSemitones);
        Assert.False(blocked.VariantDrawn);
        Assert.Equal(-1, blocked.VariantIndex);
        Assert.Equal(refBlocked.NextUInt32(), rngBlocked.NextUInt32()); // exactly one token spent

        // Accepted (free slot, delta 10): RandFloat(pitchRange) first, then Rand(2).
        var voices = new List<FoleyVoiceState> { new(true, 700), new(false, 0) };
        var rng = new Mt19937(0x515262u);
        var reference = new Mt19937(0x515262u);
        var pitch = (float)reference.NextFloatRange(2.0);
        var variant = reference.NextBelow(2);
        var accepted = FoleyRules.Plan(rng, 710, voices, 2, 2f, true);
        Assert.True(accepted.Accepted);
        Assert.True(accepted.PitchDrawn);
        Assert.Equal(pitch, accepted.PitchSemitones);
        Assert.True(accepted.VariantDrawn);
        Assert.Equal(variant, accepted.VariantIndex);
        Assert.Equal(1, accepted.SlotIndex);
        Assert.Equal(reference.NextUInt32(), rng.NextUInt32());
    }

    [Fact]
    public void AppearRows_ZamboniPitch5_BalloonPitch10_ThenRand1_DolphinNoPitchDraw()
    {
        // ZAMBONI: pitchRange 5.0, 1 variant → RandFloat(5.0) then Rand(1) (consumes a token).
        var rngZ = new Mt19937(0x530640u);
        var refZ = new Mt19937(0x530640u);
        var pZ = (float)refZ.NextFloatRange(5.0);
        var vZ = refZ.NextBelow(1);
        var z = FoleyRules.Plan(rngZ, 1000, Array.Empty<FoleyVoiceState>(), 1, 5f, true);
        Assert.True(z.Accepted);
        Assert.True(z.PitchDrawn);
        Assert.Equal(pZ, z.PitchSemitones);
        Assert.True(z.VariantDrawn);
        Assert.Equal(vZ, z.VariantIndex);
        Assert.Equal(refZ.NextUInt32(), rngZ.NextUInt32());

        // BALLOON: pitchRange 10.0, 1 variant → RandFloat(10.0) then Rand(1).
        var rngB = new Mt19937(0x530640u);
        var refB = new Mt19937(0x530640u);
        var pB = (float)refB.NextFloatRange(10.0);
        var vB = refB.NextBelow(1);
        var b = FoleyRules.Plan(rngB, 1000, Array.Empty<FoleyVoiceState>(), 1, 10f, true);
        Assert.True(b.Accepted);
        Assert.True(b.PitchDrawn);
        Assert.Equal(pB, b.PitchSemitones);
        Assert.Equal(vB, b.VariantIndex);
        Assert.Equal(refB.NextUInt32(), rngB.NextUInt32());

        // DOLPHIN: pitchRange 0.0 → no pitch draw even on the appear path; only Rand(1).
        var rngD = new Mt19937(0x530640u);
        var refD = new Mt19937(0x530640u);
        var vD = refD.NextBelow(1);
        var d = FoleyRules.Plan(rngD, 1000, Array.Empty<FoleyVoiceState>(), 1, 0f, true);
        Assert.True(d.Accepted);
        Assert.False(d.PitchDrawn);
        Assert.Equal(0f, d.PitchSemitones);
        Assert.Equal(vD, d.VariantIndex);
        Assert.Equal(refD.NextUInt32(), rngD.NextUInt32());
    }

    [Fact]
    public void FullPool_RejectsBeforeVariantRand_NormalNoRng_WrapperStillSpendsPitchOnly()
    {
        var full = Enumerable.Range(0, 8).Select(_ => new FoleyVoiceState(true, 0)).ToList();

        var rng = new Mt19937(0xF011u);
        var reference = new Mt19937(0xF011u);
        var normal = FoleyRules.Plan(rng, 100, full, 6, 0f, false);
        Assert.False(normal.Accepted);
        Assert.False(normal.PitchDrawn);
        Assert.False(normal.VariantDrawn);
        Assert.Equal(-1, normal.SlotIndex);
        Assert.Equal(-1, normal.VariantIndex);
        Assert.Equal(reference.NextUInt32(), rng.NextUInt32()); // all 8 live → no token at all

        var rng2 = new Mt19937(0xF011u);
        var ref2 = new Mt19937(0xF011u);
        var pitch = (float)ref2.NextFloatRange(10.0);
        var wrapper = FoleyRules.Plan(rng2, 100, full, 1, 10f, true);
        Assert.False(wrapper.Accepted);
        Assert.True(wrapper.PitchDrawn); // wrapper drew before core discovered the full pool
        Assert.Equal(pitch, wrapper.PitchSemitones);
        Assert.False(wrapper.VariantDrawn);
        Assert.Equal(ref2.NextUInt32(), rng2.NextUInt32()); // pitch token only, no Rand(1)
    }

    [Fact]
    public void PitchScale_MatchesPow1059463_Semitones()
    {
        Assert.Equal(1f, FoleyRules.PitchScale(0f));
        Assert.InRange(FoleyRules.PitchScale(2f), MathF.Pow(2f, 2f / 12f) - 1e-5f, MathF.Pow(2f, 2f / 12f) + 1e-5f);
        Assert.InRange(FoleyRules.PitchScale(5f), MathF.Pow(2f, 5f / 12f) - 1e-4f, MathF.Pow(2f, 5f / 12f) + 1e-4f);
        Assert.InRange(FoleyRules.PitchScale(10f), MathF.Pow(2f, 10f / 12f) - 1e-4f, MathF.Pow(2f, 10f / 12f) + 1e-4f);
    }

    [Fact]
    public void Mt19937Clone_ContinuesTheSameReferenceStream()
    {
        var live = new Mt19937(42u);
        live.NextBelow(7);
        var snapshot = live.Clone();
        Assert.Equal(live.NextUInt32(), snapshot.NextUInt32());
        Assert.Equal(snapshot.NextBelow(101), live.NextBelow(101));
        Assert.Equal(live.StateHash(), snapshot.StateHash());
    }
}

