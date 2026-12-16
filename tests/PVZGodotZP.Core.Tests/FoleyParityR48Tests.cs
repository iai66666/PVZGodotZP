using System;
using System.Collections.Generic;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>
/// r48 / R47A-01 + R47A-02: pause-boundary release is a recorded, replayable fact;
/// unpaused liveness is the deterministic tick schedule (r46). These tests exercise
/// the pure policy/journal contracts that AudioDirector + LevelMidlevelSnapshot use.
/// </summary>
public class FoleyParityR48Tests
{
    [Theory]
    [InlineData(true, true, true, false)]  // started while really playing, still playing at unpause -> no release
    [InlineData(true, false, true, true)]  // really played at pause start, ended during pause -> pending release
    [InlineData(true, false, false, false)] // not a current audible slot (silent/reused/stopped) -> never schedule
    [InlineData(false, true, true, false)]
    [InlineData(false, false, true, false)]
    public void ShouldScheduleRelease_OnlyForAudibleCandidatesThatStoppedDuringPause(
        bool playingAtPauseStart, bool playingAtUnpause, bool currentAudibleSlot, bool expected)
    {
        Assert.Equal(expected, FoleyPausePolicy.ShouldScheduleRelease(playingAtPauseStart, playingAtUnpause, currentAudibleSlot));
    }

    [Fact]
    public void Journal_IsKeyedByFoleyTypeAndTypeRequestOrdinal_OrsDuplicateRecords()
    {
        var journal = new List<FoleyReleaseEvent>
        {
            new() { FoleyType = 1, TypeRequestIndex = 2, SlotMask = 0b00000101 },
            new() { FoleyType = 1, TypeRequestIndex = 2, SlotMask = 0b00000010 },
            new() { FoleyType = 1, TypeRequestIndex = 3, SlotMask = 0b10000000 },
            new() { FoleyType = 11, TypeRequestIndex = 2, SlotMask = 0b11111111 },
            null!,
        };
        Assert.Equal(0b00000111, FoleyPausePolicy.SlotsToReleaseAtRequest(1, 2, journal));
        Assert.Equal(0b10000000, FoleyPausePolicy.SlotsToReleaseAtRequest(1, 3, journal));
        Assert.Equal(0b11111111, FoleyPausePolicy.SlotsToReleaseAtRequest(11, 2, journal));
        Assert.Equal(0, FoleyPausePolicy.SlotsToReleaseAtRequest(1, 0, journal));
        Assert.Equal(0, FoleyPausePolicy.SlotsToReleaseAtRequest(7, 2, journal));
        Assert.Equal(0, FoleyPausePolicy.SlotsToReleaseAtRequest(1, 2, null));
    }

    [Fact]
    public void SlotMasks_AreStrictEightBitVoiceMasks_AndPendingMaskRoundTrips()
    {
        Assert.True(FoleyPausePolicy.IsValidSlotMask(0));
        Assert.True(FoleyPausePolicy.IsValidSlotMask(0xFF));
        Assert.False(FoleyPausePolicy.IsValidSlotMask(-1));
        Assert.False(FoleyPausePolicy.IsValidSlotMask(0x100));
        Assert.False(FoleyPausePolicy.IsValidSlotMask(1 << 9));
        var pending = new List<bool> { false, true, false, false, false, false, true, true, true };
        Assert.Equal(0b11000010, FoleyPausePolicy.PendingSlotMask(pending)); // index8 is outside the 8 slots
        Assert.Equal(0b00000010, FoleyPausePolicy.PendingSlotMask(pending, 4));
        Assert.Equal(0, FoleyPausePolicy.PendingSlotMask(null!));
    }

    [Fact]
    public void PausedHit_JournalReplay_MatchesNormalPlanHashPitchRand3AndSlot()
    {
        // Normal audible tick1000 hit (FOLEY_SPLAT type1, 3 candidates, pitchRange10).
        var normalRngA = new Mt19937(0x463AU);
        var normalInitial = new List<FoleyVoiceState>();
        var first = FoleyRules.Plan(normalRngA, 1000, normalInitial, 3, 10f, pitchBeforeCore: true);
        Assert.True(first.Accepted);
        Assert.Equal(0, first.SlotIndex);
        var afterStartHash = normalRngA.StateHash();
        // At pause start the voice was playing; at unpause it ended -> one pending release.
        Assert.True(FoleyPausePolicy.ShouldScheduleRelease(true, false, true));
        var journal = new List<FoleyReleaseEvent>
        {
            new() { FoleyType = 1, TypeRequestIndex = 1, SlotMask = 1 << first.SlotIndex },
        };
        // Normal unpaused tick1001 request: consume the pending release before Plan.
        var normalVoices = new List<FoleyVoiceState> { new(true, 1000) };
        var releaseMask = FoleyPausePolicy.SlotsToReleaseAtRequest(1, 1, journal);
        Assert.Equal(0b1, releaseMask);
        var survivors = new List<FoleyVoiceState>();
        for (var i = 0; i < normalVoices.Count; i++)
            if ((releaseMask & (1 << i)) == 0) survivors.Add(normalVoices[i]);
        normalVoices = survivors;
        var normalRngB = new Mt19937(0x463BU);
        var reference = new Mt19937(0x463BU);
        var expectedPitch = (float)reference.NextFloatRange(10.0);
        var expectedVariant = reference.NextBelow(3);
        var normalSecond = FoleyRules.Plan(normalRngB, 1001, normalVoices, 3, 10f, pitchBeforeCore: true);
        Assert.True(normalSecond.Accepted);
        Assert.True(normalSecond.PitchDrawn);
        Assert.Equal(expectedPitch, normalSecond.PitchSemitones);
        Assert.Equal(expectedVariant, normalSecond.VariantIndex);
        Assert.Equal(0, normalSecond.SlotIndex);
        Assert.Equal(reference.StateHash(), normalRngB.StateHash());
        var normalHash = normalRngB.StateHash();
        Assert.Equal(reference.NextUInt32(), normalRngB.NextUInt32());
        var expectedAfterExtra = reference.StateHash();
        // Silent replay: same seed/ticks, tick-only states plus the recorded release journal.
        var replayRngA = new Mt19937(0x463AU);
        var replayStates = new List<FoleyVoiceState>();
        var replayFirst = FoleyRules.Plan(replayRngA, 1000, replayStates, 3, 10f, pitchBeforeCore: true);
        Assert.Equal(first.VariantIndex, replayFirst.VariantIndex);
        Assert.Equal(afterStartHash, replayRngA.StateHash());
        replayStates.Add(new(true, 1000)); // replay never starts audio: purely tick-scheduled
        var replayMask = FoleyPausePolicy.SlotsToReleaseAtRequest(1, 1, journal);
        replayStates.Clear();
        if ((replayMask & 0b1) == 0) replayStates.Add(new(true, 1000));
        var replayRngB = new Mt19937(0x463BU);
        var replaySecond = FoleyRules.Plan(replayRngB, 1001, replayStates, 3, 10f, pitchBeforeCore: true);
        Assert.True(replaySecond.Accepted);
        Assert.Equal(normalSecond.VariantIndex, replaySecond.VariantIndex);
        Assert.Equal(normalSecond.SlotIndex, replaySecond.SlotIndex);
        Assert.Equal(normalHash, replayRngB.StateHash());
        _ = replayRngB.NextUInt32();
        Assert.Equal(expectedAfterExtra, replayRngB.StateHash()); // consumed tokens match exactly, not just prefix
    }

    [Fact]
    public void PausedEightGroans_FullPoolReleaseMask_ReplayConsumesExactlyRand6()
    {
        static (ulong hash, int variant, int slot, int pitchDrawn, List<bool> ended) Run(bool replay, List<FoleyReleaseEvent> journal)
        {
            var rng = new Mt19937(0x6A46U);
            var states = new List<FoleyVoiceState>();
            for (var i = 0; i < 8; i++)
            {
                var attempt = FoleyRules.Plan(rng, 9000 + 10 * i, states, 6, 0f, pitchBeforeCore: false);
                Assert.True(attempt.Accepted);
                Assert.Equal(i, attempt.SlotIndex);
                states.Add(new FoleyVoiceState(true, 9000 + 10 * i));
            }
            var mask = replay ? FoleyPausePolicy.SlotsToReleaseAtRequest(11, 8, journal) : 0xFF;
            var ended = new List<bool>();
            for (var i = 0; i < states.Count; i++)
            {
                if ((mask & (1 << i)) == 0) continue;
                ended.Add(true);
            }
            states.Clear();
            var reference = new Mt19937(0x6A46U);
            for (var i = 0; i < 8; i++) { reference.NextBelow(6); }
            var expectedVariant = reference.NextBelow(6);
            var ninth = FoleyRules.Plan(rng, 9080, states, 6, 0f, pitchBeforeCore: false);
            Assert.True(ninth.Accepted);
            Assert.Equal(expectedVariant, ninth.VariantIndex);
            Assert.Equal(5, ninth.VariantIndex);
            Assert.Equal(0, ninth.SlotIndex);
            Assert.Equal(reference.StateHash(), rng.StateHash());
            Assert.Equal(reference.NextUInt32(), rng.NextUInt32());
            return (rng.StateHash(), ninth.VariantIndex, ninth.SlotIndex, ninth.PitchDrawn ? 1 : 0, ended);
        }
        var journal = new List<FoleyReleaseEvent>
        {
            new() { FoleyType = 11, TypeRequestIndex = 8, SlotMask = 0xFF },
        };
        var normal = Run(false, journal);
        var replay = Run(true, journal);
        Assert.Equal(0xFF, FoleyPausePolicy.SlotsToReleaseAtRequest(11, 8, journal));
        Assert.True(normal.hash == replay.hash);
        Assert.Equal(normal.variant, replay.variant);
        Assert.Equal(normal.slot, replay.slot);
        Assert.Equal(normal.pitchDrawn, replay.pitchDrawn);
        Assert.Equal(8, replay.ended.Count);
        Assert.Equal(0, replay.pitchDrawn); // PlayFoleyPitch(GROAN, 0) has no wrapper pitch draw
    }

    [Fact]
    public void ShortPauseStillPlaying_NoJournalEntry_BlocksAt1001_ThenSecondPauseEntryReleasesAt1002()
    {
        var journal = new List<FoleyReleaseEvent>
        {
            new() { FoleyType = 1, TypeRequestIndex = 2, SlotMask = 1 },
        };
        // At tick1001 only the first 200 ms pause happened: the voice was still playing at unpause.
        Assert.False(FoleyPausePolicy.ShouldScheduleRelease(true, true, true));
        Assert.Equal(0, FoleyPausePolicy.SlotsToReleaseAtRequest(1, 1, journal));
        var stillTickLive = new List<FoleyVoiceState> { new(true, 1000) };
        var rng1001 = new Mt19937(0x463BU);
        var ref1001 = new Mt19937(0x463BU);
        var expectedPitch = (float)ref1001.NextFloatRange(10.0);
        var blocked = FoleyRules.Plan(rng1001, 1001, stillTickLive, 3, 10f, pitchBeforeCore: true);
        Assert.False(blocked.Accepted);
        Assert.True(blocked.PitchDrawn);
        Assert.False(blocked.VariantDrawn);
        Assert.Equal(expectedPitch, blocked.PitchSemitones);
        Assert.Equal(ref1001.StateHash(), rng1001.StateHash());
        // Second 800 ms pause ends it; tick1002 request consumes the recorded release first.
        Assert.True(FoleyPausePolicy.ShouldScheduleRelease(true, false, true));
        var mask = FoleyPausePolicy.SlotsToReleaseAtRequest(1, 2, journal);
        Assert.Equal(1, mask);
        stillTickLive.Clear();
        var rng1002 = new Mt19937(0x463CU);
        var ref1002 = new Mt19937(0x463CU);
        var p2 = (float)ref1002.NextFloatRange(10.0);
        var v2 = ref1002.NextBelow(3);
        var accepted = FoleyRules.Plan(rng1002, 1002, stillTickLive, 3, 10f, pitchBeforeCore: true);
        Assert.True(accepted.Accepted);
        Assert.Equal(0, accepted.SlotIndex);
        Assert.Equal(p2, accepted.PitchSemitones);
        Assert.Equal(v2, accepted.VariantIndex);
        Assert.Equal(ref1002.StateHash(), rng1002.StateHash());
    }

    [Fact]
    public void NoPauseShortClip_RealPlayingFalseBeforeTickExpiry_DoesNotReleaseOrGrantRand4()
    {
        // CriticR47NoPauseProbe: shoot seed0x1235 start tick0 has tick lifetime10 (model expiry100ms)
        // but the real player can already be !Playing at about 81-105 ms / tick9. With no pause
        // there is no release directive: Plan sees only the tick-active slot (delta9<10) and rejects.
        var journal = new List<FoleyReleaseEvent>();
        Assert.Equal(0, FoleyPausePolicy.SlotsToReleaseAtRequest(3, 1, journal));
        // tick9 is still live (9 < 10); tick10 is the model expiry boundary.
        var activeAtTick9 = new List<FoleyVoiceState> { new(FoleyRules.IsSlotLive(9, 10, false), 0) };
        Assert.True(activeAtTick9[0].Active);
        var rng9 = new Mt19937(0x9999U);
        var ref9 = new Mt19937(0x9999U);
        var p9 = (float)ref9.NextFloatRange(10.0);
        var blocked = FoleyRules.Plan(rng9, 9, activeAtTick9, 4, 10f, pitchBeforeCore: true);
        Assert.False(blocked.Accepted);
        Assert.True(blocked.PitchDrawn);
        Assert.False(blocked.VariantDrawn);
        Assert.Equal(p9, blocked.PitchSemitones);
        Assert.Equal(ref9.StateHash(), rng9.StateHash());
        // Tick10 is the model expiry boundary: both normal and silent replay accept and draw pitch+Rand4.
        var activeAtTick10 = new List<FoleyVoiceState> { new(FoleyRules.IsSlotLive(10, 10, false), 0) };
        Assert.False(activeAtTick10[0].Active);
        var rng10 = new Mt19937(0xAAAAU);
        var ref10 = new Mt19937(0xAAAAU);
        var p10 = (float)ref10.NextFloatRange(10.0);
        var v10 = ref10.NextBelow(4);
        var accepted = FoleyRules.Plan(rng10, 10, activeAtTick10, 4, 10f, pitchBeforeCore: true);
        Assert.True(accepted.Accepted);
        Assert.Equal(0, accepted.SlotIndex);
        Assert.Equal(p10, accepted.PitchSemitones);
        Assert.Equal(v10, accepted.VariantIndex);
        Assert.Equal(ref10.StateHash(), rng10.StateHash());
    }

    [Fact]
    public void MixedPool_PauseJournalReleasesOnlyRecordedEndedSlots_StillPlayingSlotsKeepBlocking()
    {
        // CriticR47PauseProbe mixed 1.3 s pause: lives [121,121,207,151,151,151,103,103], starts 9000..9070.
        // Slots 0,1,6,7 actually ended during pause -> mask 0b11000011; slots 2..5 still playing at unpause.
        const int endedMask = (1 << 0) | (1 << 1) | (1 << 6) | (1 << 7);
        var journal = new List<FoleyReleaseEvent>
        {
            new() { FoleyType = 11, TypeRequestIndex = 8, SlotMask = endedMask },
        };
        Assert.Equal(endedMask, FoleyPausePolicy.SlotsToReleaseAtRequest(11, 8, journal));
        var states = new List<FoleyVoiceState>();
        var lives = new[] { 121, 121, 207, 151, 151, 151, 103, 103 };
        for (var i = 0; i < 8; i++)
        {
            // After applying the pre-guard release to the real pool only slots 2..5 remain tick-live.
            if ((endedMask & (1 << i)) != 0)
            {
                states.Add(new FoleyVoiceState(false, int.MinValue)); // released slot stays as an inactive table entry
                continue;
            }
            Assert.True(FoleyRules.IsSlotLive(9080, 9000 + 10 * i + lives[i], false));
            states.Add(new FoleyVoiceState(true, 9000 + 10 * i));
        }
        Assert.Equal(8, states.Count);
        Assert.Equal(4, states.FindAll(v => v.Active).Count);
        Assert.False(FoleyRules.IsBlockedByGuard(9080, states)); // their deltas are 50..80 >= 10
        var rng = new Mt19937(0x77A17U);
        var reference = new Mt19937(0x77A17U);
        var expected = reference.NextBelow(6);
        var ninth = FoleyRules.Plan(rng, 9080, states, 6, 0f, pitchBeforeCore: false);
        Assert.True(ninth.Accepted);
        Assert.Equal(0, ninth.SlotIndex); // first released slot wins
        Assert.Equal(expected, ninth.VariantIndex);
        Assert.Equal(5, ninth.VariantIndex);
        Assert.Equal(reference.StateHash(), rng.StateHash());
    }

    [Fact]
    public void JournalEntryFromAnotherType_DoesNotReleaseCurrentPool()
    {
        var journal = new List<FoleyReleaseEvent> { new() { FoleyType = 3, TypeRequestIndex = 1, SlotMask = 0xFF } };
        Assert.Equal(0, FoleyPausePolicy.SlotsToReleaseAtRequest(1, 1, journal));
        // Even if the real stream ended (Playing=false) in the pure r47 voice state, AudioDirector
        // only hands Plan tick-active post-release states; no pause record -> guard still blocks.
        var tickOnly = new List<FoleyVoiceState> { new(true, 1000) };
        var rng = new Mt19937(0x463BU);
        var reference = new Mt19937(0x463BU);
        reference.NextFloatRange(10.0);
        var blocked = FoleyRules.Plan(rng, 1001, tickOnly, 3, 10f, pitchBeforeCore: true);
        Assert.False(blocked.Accepted);
        Assert.Equal(reference.StateHash(), rng.StateHash());
    }
}
