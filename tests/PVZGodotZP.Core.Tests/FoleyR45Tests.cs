using System;
using System.Collections.Generic;
using System.Linq;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>
/// r45 - pure oracle for the broadened shared-RNG Foley table (local 1.0.0.1051 0x69fad0):
///  * every project cue that the original plays via PvzpFoley::PlayFoley/PlayFoleyPitch is
///    listed in FoleyCueTable with its local pitchRange, candidate array and flags;
///  * wrapper pitch RandFloat(range) is drawn before core for positive and negative ranges;
///  * cue aliases of one FoleyType share one voice table/guard (hit/splat/mower_splat = 1);
///  * loop + one-at-a-time row FOLEY_DIGGER (0x21 flags 0x07) draws Rand(1) only when no
///    live instance exists and otherwise refreshes start time without any draw.
/// </summary>
public class FoleyR45Tests
{
    [Fact]
    public void Catalog_ImpactRows_MatchLocalFoleyTable()
    {
        var hit = FoleyCueTable.Get("hit");
        Assert.Equal(1, hit.FoleyType);
        Assert.Equal(10f, hit.PitchRange);
        Assert.True(hit.PitchBeforeCore);
        Assert.Equal(new[] { "splat.ogg", "splat2.ogg", "splat3.ogg" }, hit.Candidates);
        Assert.Same(hit, FoleyCueTable.Get("splat"));
        Assert.Same(hit, FoleyCueTable.Get("mower_splat"));

        var plastic = FoleyCueTable.Get("plastichit");
        Assert.Equal(0x3A, plastic.FoleyType);
        Assert.Equal(5f, plastic.PitchRange);
        Assert.Equal(new[] { "plastichit.ogg", "plastichit2.ogg" }, plastic.Candidates);

        var shield = FoleyCueTable.Get("shield_hit");
        Assert.Equal(0x2E, shield.FoleyType);
        Assert.Equal(10f, shield.PitchRange);
        Assert.Equal(new[] { "shieldhit.ogg", "shieldhit2.ogg" }, shield.Candidates);

        var bowl = FoleyCueTable.Get("bowlingimpact");
        Assert.Equal(0x14, bowl.FoleyType);
        Assert.Equal(-3f, bowl.PitchRange);
        Assert.Equal(new[] { "bowlingimpact.ogg" }, bowl.Candidates);
    }

    [Fact]
    public void Catalog_ThrowWeightingAndOtherRows_MatchLocalTable()
    {
        // Local FOLEY_THROW mSfxID = { throw, throw, throw, throw2 }: four candidates, not two.
        var shoot = FoleyCueTable.Get("shoot");
        Assert.Equal(3, shoot.FoleyType);
        Assert.Equal(10f, shoot.PitchRange);
        Assert.Equal(new[] { "throw.ogg", "throw.ogg", "throw.ogg", "throw2.ogg" }, shoot.Candidates);
        Assert.Equal(4, shoot.VariantCount);

        Assert.Equal((7, 0f, 2), (FoleyCueTable.Get("plant_placed").FoleyType, FoleyCueTable.Get("plant_placed").PitchRange, FoleyCueTable.Get("plant_placed").VariantCount));
        Assert.Equal((4, 10f, 1), (FoleyCueTable.Get("spawn_sun").FoleyType, FoleyCueTable.Get("spawn_sun").PitchRange, FoleyCueTable.Get("spawn_sun").VariantCount));
        Assert.Equal((9, 0f, 1), (FoleyCueTable.Get("drop").FoleyType, FoleyCueTable.Get("drop").PitchRange, FoleyCueTable.Get("drop").VariantCount));
        Assert.Equal((75, 5f, 1), (FoleyCueTable.Get("shovel").FoleyType, FoleyCueTable.Get("shovel").PitchRange, FoleyCueTable.Get("shovel").VariantCount));
        Assert.Equal((8, 0f, 1), (FoleyCueTable.Get("use_shovel").FoleyType, FoleyCueTable.Get("use_shovel").PitchRange, FoleyCueTable.Get("use_shovel").VariantCount));
        Assert.Equal((61, -2f, 1), (FoleyCueTable.Get("bigchomp").FoleyType, FoleyCueTable.Get("bigchomp").PitchRange, FoleyCueTable.Get("bigchomp").VariantCount));
        Assert.Equal((67, -2f, 1), (FoleyCueTable.Get("newspaper_rip").FoleyType, FoleyCueTable.Get("newspaper_rip").PitchRange, FoleyCueTable.Get("newspaper_rip").VariantCount));
        Assert.Equal((59, 0f, 1), (FoleyCueTable.Get("win").FoleyType, FoleyCueTable.Get("win").PitchRange, FoleyCueTable.Get("win").VariantCount));
        Assert.Equal((101, 0f, 1), (FoleyCueTable.Get("finalfanfare").FoleyType, FoleyCueTable.Get("finalfanfare").PitchRange, FoleyCueTable.Get("finalfanfare").VariantCount));
        Assert.Equal((80, 5f, 1), (FoleyCueTable.Get("dirt_rise").FoleyType, FoleyCueTable.Get("dirt_rise").PitchRange, FoleyCueTable.Get("dirt_rise").VariantCount));
        Assert.Equal((58, 5f, 2), (FoleyCueTable.Get("plastichit").FoleyType, FoleyCueTable.Get("plastichit").PitchRange, FoleyCueTable.Get("plastichit").VariantCount));
        Assert.Equal((46, 10f, 2), (FoleyCueTable.Get("shield_hit").FoleyType, FoleyCueTable.Get("shield_hit").PitchRange, FoleyCueTable.Get("shield_hit").VariantCount));
    }

    [Fact]
    public void Catalog_VaultJumpRows_MatchLocalFoleyTable_AndDrawPitchThenRand1()
    {
        // r46 / R45A-02: local Foley table rows 0x4A/0x4E (r10_cn.exe 0x69fad0) have
        // pitchRange 2.0/5.0, flags 0, and one candidate each; UpdateZombiePolevaulter
        // 0x526075/0x5260e2 draws RandFloat(range) before PlayFoleyPitch 0x515020.
        var grass = FoleyCueTable.Get("grassstep");
        Assert.Equal(0x4A, grass.FoleyType);
        Assert.Equal(2f, grass.PitchRange);
        Assert.Equal(new[] { "grassstep.ogg" }, grass.Candidates);
        Assert.True(grass.PitchBeforeCore);
        Assert.False(grass.Loop);
        Assert.False(grass.OneAtATime);

        var pole = FoleyCueTable.Get("polevault");
        Assert.Equal(0x4E, pole.FoleyType);
        Assert.Equal(5f, pole.PitchRange);
        Assert.Equal(new[] { "polevault.ogg" }, pole.Candidates);
        Assert.True(pole.PitchBeforeCore);
        Assert.False(pole.Loop);
        Assert.False(pole.OneAtATime);

        foreach (var (cue, range) in new[] { ("grassstep", 2f), ("polevault", 5f) })
        {
            var spec = FoleyCueTable.Get(cue);
            var rng = new Mt19937(0x46A000u + (uint)spec.FoleyType);
            var reference = new Mt19937(0x46A000u + (uint)spec.FoleyType);
            var pitch = (float)(reference.NextUInt31() / 2147483647.0 * range);
            var variant = reference.NextBelow(1); // accepted core still consumes Rand(1)
            var attempt = FoleyRules.Plan(rng, 7000, Array.Empty<FoleyVoiceState>(), spec.VariantCount, spec.PitchRange, true);
            Assert.True(attempt.Accepted);
            Assert.True(attempt.PitchDrawn);
            Assert.Equal(pitch, attempt.PitchSemitones);
            Assert.True(attempt.VariantDrawn);
            Assert.Equal(variant, attempt.VariantIndex);
            Assert.Equal(0, attempt.SlotIndex);
            Assert.Equal(reference.NextUInt32(), rng.NextUInt32());
            Assert.True(FoleyRules.PitchScale(pitch) >= 1f);
        }

        // Guard blocks only the candidate: the second same-type request inside 9 updates
        // still paid its wrapper pitch; delta 10 admits Rand(1) into the next free slot.
        var voices = new List<FoleyVoiceState> { new(true, 7100) };
        var blockedRng = new Mt19937(0x46A101u);
        var blockedRef = new Mt19937(0x46A101u);
        var expectedBlockedPitch = (float)(blockedRef.NextUInt31() / 2147483647.0 * 5.0);
        var blocked = FoleyRules.Plan(blockedRng, 7109, voices, 1, 5f, true);
        Assert.False(blocked.Accepted);
        Assert.True(blocked.PitchDrawn);
        Assert.Equal(expectedBlockedPitch, blocked.PitchSemitones);
        Assert.False(blocked.VariantDrawn);
        Assert.Equal(blockedRef.NextUInt32(), blockedRng.NextUInt32());
        var admittedRng = new Mt19937(0x46A102u);
        var admittedRef = new Mt19937(0x46A102u);
        var p2 = (float)(admittedRef.NextUInt31() / 2147483647.0 * 5.0);
        _ = admittedRef.NextBelow(1);
        var admitted = FoleyRules.Plan(admittedRng, 7110, voices, 1, 5f, true);
        Assert.True(admitted.Accepted);
        Assert.Equal(p2, admitted.PitchSemitones);
        Assert.Equal(1, admitted.SlotIndex);
        Assert.Equal(admittedRef.NextUInt32(), admittedRng.NextUInt32());
    }

    [Fact]
    public void Catalog_DiggerRow_IsLoopAndOneAtATime_NonFoleySamplesAbsent()
    {
        var digger = FoleyCueTable.Get("foley_digger");
        Assert.Equal(0x21, digger.FoleyType);
        Assert.Equal(0f, digger.PitchRange);
        Assert.True(digger.Loop);
        Assert.True(digger.OneAtATime);
        Assert.Equal(new[] { "digger_zombie.ogg" }, digger.Candidates);

        // PlaySample / UI / music rows keep the private path and never enter the Foley table.
        foreach (var cue in new[] { "ready", "gulp", "potato_mine", "bowling", "bowlingimpact2", "wave_started", "huge_wave", "lose", "card", "pause", "button" })
            Assert.False(FoleyCueTable.TryGet(cue, out _), cue);
    }

    [Fact]
    public void Hit_Accepted_DrawsRandFloat10ThenRand3_Only()
    {
        var rng = new Mt19937(0xA4501u);
        var reference = new Mt19937(0xA4501u);
        var pitch = (float)reference.NextFloatRange(10.0);
        var variant = reference.NextBelow(3);
        var attempt = FoleyRules.Plan(rng, 1000, Array.Empty<FoleyVoiceState>(), 3, 10f, true);
        Assert.True(attempt.Accepted);
        Assert.False(attempt.Reused);
        Assert.True(attempt.PitchDrawn);
        Assert.Equal(pitch, attempt.PitchSemitones);
        Assert.True(attempt.VariantDrawn);
        Assert.Equal(variant, attempt.VariantIndex);
        Assert.Equal(0, attempt.SlotIndex);
        Assert.Equal(reference.NextUInt32(), rng.NextUInt32());
    }

    [Fact]
    public void NegativePitchRange_DrawsDownwardSemitones_ConsumesOneTokenBeforeCore()
    {
        var rng = new Mt19937(0x4B01u);
        var reference = new Mt19937(0x4B01u);
        var expectedPitch = (float)(reference.NextUInt31() / 2147483647.0 * -3.0);
        var expectedVariant = reference.NextBelow(1);
        var attempt = FoleyRules.Plan(rng, 100, Array.Empty<FoleyVoiceState>(), 1, -3f, true);
        Assert.True(attempt.Accepted);
        Assert.True(attempt.PitchDrawn);
        Assert.True(attempt.PitchSemitones < 0f);
        Assert.Equal(expectedPitch, attempt.PitchSemitones);
        Assert.Equal(expectedVariant, attempt.VariantIndex);
        Assert.True(FoleyRules.PitchScale(attempt.PitchSemitones) < 1f);
        Assert.Equal(reference.NextUInt32(), rng.NextUInt32());
    }

    [Fact]
    public void SameTypeAlias_GuardBlocksVariantButWrapperPitchStillConsumed()
    {
        // Simulate the shared type-1 pool after hit at update 1000: one live slot.
        var voices = new List<FoleyVoiceState> { new(true, 1000) };
        var rng = new Mt19937(0x5A1u);
        var reference = new Mt19937(0x5A1u);
        var blockedPitch = (float)reference.NextFloatRange(10.0);
        // mower_splat is the same FOLEY_SPLAT type: delta 5 < 10 -> core rejects, no Rand(3).
        var blocked = FoleyRules.Plan(rng, 1005, voices, 3, 10f, true);
        Assert.False(blocked.Accepted);
        Assert.True(blocked.PitchDrawn);
        Assert.Equal(blockedPitch, blocked.PitchSemitones);
        Assert.False(blocked.VariantDrawn);
        Assert.Equal(-1, blocked.VariantIndex);
        Assert.Equal(reference.NextUInt32(), rng.NextUInt32());

        // delta 10 is the first accepted update: pitch then variant on a second slot.
        var rng2 = new Mt19937(0x5A2u);
        var ref2 = new Mt19937(0x5A2u);
        var pitch2 = (float)ref2.NextFloatRange(10.0);
        var variant2 = ref2.NextBelow(3);
        var accepted = FoleyRules.Plan(rng2, 1010, voices, 3, 10f, true);
        Assert.True(accepted.Accepted);
        Assert.True(accepted.PitchDrawn);
        Assert.Equal(pitch2, accepted.PitchSemitones);
        Assert.True(accepted.VariantDrawn);
        Assert.Equal(variant2, accepted.VariantIndex);
        Assert.Equal(1, accepted.SlotIndex);
        Assert.Equal(ref2.NextUInt32(), rng2.NextUInt32());
    }

    [Fact]
    public void LoopOneAtATime_FirstStartDrawsRand1_LiveInstanceReuseDrawsNothing()
    {
        var rng = new Mt19937(0xD166E4u);
        var reference = new Mt19937(0xD166E4u);
        var first = FoleyRules.Plan(rng, 2000, Array.Empty<FoleyVoiceState>(), 1, 0f, true, loop: true, oneAtATime: true);
        Assert.True(first.Accepted);
        Assert.False(first.Reused);
        Assert.True(first.VariantDrawn);
        Assert.Equal(0, first.VariantIndex);
        Assert.Equal(0, reference.NextBelow(1));
        Assert.Equal(reference.NextUInt32(), rng.NextUInt32());

        // Live slot (start 2000) + one-at-a-time: refresh only, even at delta 0; no Rand(1).
        var live = new List<FoleyVoiceState> { new(true, 2000) };
        var rng2 = new Mt19937(0xD166E5u);
        var reference2 = new Mt19937(0xD166E5u);
        var reused = FoleyRules.Plan(rng2, 2003, live, 1, 0f, true, loop: true, oneAtATime: true);
        Assert.True(reused.Accepted);
        Assert.True(reused.Reused);
        Assert.False(reused.VariantDrawn);
        Assert.False(reused.PitchDrawn);
        Assert.Equal(0, reused.SlotIndex);
        Assert.Equal(reference2.NextUInt32(), rng2.NextUInt32()); // untouched

        // Finished (inactive) instance: next request is a fresh start and draws Rand(1) again.
        var stale = new List<FoleyVoiceState> { new(false, 2000) };
        var rng3 = new Mt19937(0xD166E6u);
        var ref3 = new Mt19937(0xD166E6u);
        var again = FoleyRules.Plan(rng3, 2004, stale, 1, 0f, true, loop: true, oneAtATime: true);
        Assert.True(again.Accepted);
        Assert.False(again.Reused);
        Assert.True(again.VariantDrawn);
        Assert.Equal(0, again.SlotIndex);
        Assert.Equal(0, ref3.NextBelow(1));
        Assert.Equal(ref3.NextUInt32(), rng3.NextUInt32());
    }

    [Fact]
    public void LoopRow_NeverBlockedByGuard_ButNonLoopRowIs()
    {
        var live = new List<FoleyVoiceState> { new(true, 3000) };
        var rng = new Mt19937(0x100Bu);
        var reference = new Mt19937(0x100Bu);
        var loop = FoleyRules.Plan(rng, 3001, live, 1, 0f, true, loop: true, oneAtATime: false);
        Assert.True(loop.Accepted);
        Assert.True(loop.VariantDrawn);
        Assert.Equal(0, reference.NextBelow(1));
        var same = FoleyRules.Plan(rng, 3002, live, 3, 10f, true);
        Assert.False(same.Accepted);
        Assert.True(same.PitchDrawn); // wrapper pitch still drawn before the blocked core
        Assert.False(same.VariantDrawn);
        Assert.Equal((float)reference.NextFloatRange(10.0), same.PitchSemitones);
        Assert.Equal(reference.NextUInt32(), rng.NextUInt32());
    }

    [Fact]
    public void PitchScale_NegativeSemitones_IsBelowOne_AndMirrorsPositive()
    {
        Assert.True(FoleyRules.PitchScale(-2f) < 1f);
        Assert.True(FoleyRules.PitchScale(-3f) < 1f);
        Assert.Equal(1f, FoleyRules.PitchScale(-2f) * FoleyRules.PitchScale(2f), 5);
    }
}
