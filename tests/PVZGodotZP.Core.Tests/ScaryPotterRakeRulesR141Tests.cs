using System;
using PVZGodotZP.Core;
using PVZGodotZP.Simulation;
using PVZGodotZP.Data;
using System.Linq;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>
/// r141 round6: exact RAKE grid item (GridItem::UpdateRake 613-644 / RakeFindZombie 592-611 /
/// Reanimation::ShouldTriggerTimedEvent 1324-1334 / Board::CreateRakeReanim 1555-1562).
/// The old port triggered damage at counter==40 (160 ticks) — the source REANIM_RAKE 0.8s
/// event is at the 33rd animation update and death at the 200th tick after trigger.
/// </summary>
public class ScaryPotterRakeRulesR141Tests
{
    private static ScaryPotterRakeState NewRake() => new()
    {
        Column = 5, Row = 2, Phase = ScaryPotterRakePhase.Attracting, IsAlive = true,
    };

    [Fact]
    public void RakeConstants_MatchConstEnumsAndRakeReanim()
    {
        Assert.Equal(26, (int)ScaryPotterRakePhase.Attracting);
        Assert.Equal(27, (int)ScaryPotterRakePhase.Waiting);
        Assert.Equal(28, (int)ScaryPotterRakePhase.Triggered);
        Assert.Equal(8, ScaryPotterRakeRules.ReanimationFrames);
        Assert.Equal(20f, ScaryPotterRakeRules.ReanimationFps);
        Assert.Equal(20f, ScaryPotterRakeRules.TriggerAnimRate);
        Assert.Equal(200, ScaryPotterRakeRules.TriggerCounter);
        Assert.Equal(0.8f, ScaryPotterRakeRules.HitEventTime);
        Assert.Equal(1800, ScaryPotterRakeRules.HitDamage);
        Assert.Equal(63, ScaryPotterRakeRules.RakeRectWidth);
        Assert.Equal(80, ScaryPotterRakeRules.RakeRectHeight);
        Assert.Equal(20, ScaryPotterRakeRules.RakeReanimXOffset);
    }

    [Fact]
    public void NoZombie_KeepsAttractingAtRateZeroForever()
    {
        var r = NewRake();
        for (var k = 0; k < 300; k++)
        {
            var step = ScaryPotterRakeRules.Tick(r, zombieInRakeRect: false);
            Assert.False(step.Triggered);
            Assert.False(step.HitLanded);
            Assert.False(step.Died);
            Assert.Equal(ScaryPotterRakePhase.Attracting, r.Phase);
            Assert.Equal(0, r.Counter);
            Assert.Equal(0f, r.AnimTime);
            Assert.Equal(0f, r.AnimRate);
        }
        Assert.True(r.IsAlive);
    }

    [Fact]
    public void TriggerTick_SetsRate20Counter200Triggered_WithoutDecrement()
    {
        var r = NewRake();
        var step = ScaryPotterRakeRules.Tick(r, zombieInRakeRect: true);
        Assert.True(step.Triggered);
        Assert.False(step.HitLanded);
        Assert.Equal(ScaryPotterRakePhase.Triggered, r.Phase);
        Assert.Equal(200, r.Counter);
        Assert.Equal(20f, r.AnimRate);
        Assert.Equal(0f, r.AnimTime);      // reanimation already updated with rate 0 this tick
        Assert.Equal(0f, r.LastAnimTime);
        Assert.False(ScaryPotterRakeRules.ShouldTriggerTimedEvent(r, 0.8f)); // mLastFrameTime<=0 gate
        Assert.True(r.IsAlive);
    }

    [Fact]
    public void TriggeredTimeline_HitsOn33rdUpdateAtCounter167_DiesOn200thTick()
    {
        var r = NewRake();
        _ = ScaryPotterRakeRules.Tick(r, true); // trigger tick T, counter=200, anim=0
        Assert.Equal(200, r.Counter);
        var hits = 0;
        var firstHit = -1;
        var death = -1;
        float animAt32 = 0f, lastAt32 = 0f, animAt33 = 0f, lastAt33 = 0f;
        for (var k = 1; k <= 400; k++)
        {
            var step = ScaryPotterRakeRules.Tick(r, zombieInRakeRect: true);
            if (k == 32) { animAt32 = r.AnimTime; lastAt32 = r.LastAnimTime; Assert.False(step.HitLanded); Assert.Equal(168, r.Counter); }
            if (k == 33) { animAt33 = r.AnimTime; lastAt33 = r.LastAnimTime; Assert.True(step.HitLanded); Assert.Equal(167, r.Counter); }
            if (step.HitLanded) { hits++; if (firstHit < 0) firstHit = k; }
            if (step.Died) { death = k; break; }
        }
        Assert.Equal(33, firstHit);
        Assert.Equal(1, hits);
        Assert.Equal(200, death);
        Assert.False(r.IsAlive);
        Assert.Equal(0, r.Counter);
        Assert.Equal(1f, r.AnimTime); // PLAY_ONCE_AND_HOLD clamp
        // exact source float window [last,anim): 0.8 is inside the 33rd interval only
        Assert.True(lastAt32 < 0.8f && animAt32 < 0.8f);
        Assert.True(lastAt33 <= 0.8f && animAt33 > 0.8f);
        Assert.Equal(0.7749998f, lastAt32);
        Assert.Equal(0.7999998f, animAt32);
        Assert.Equal(0.7999998f, lastAt33);
        Assert.Equal(0.82499975f, animAt33);
    }

    [Fact]
    public void HitRequiresAZombieInTheRectAtTheTimedEventTick_NotAtOtherTicks()
    {
        // A target at trigger and until tick 32, absent at tick 33: the source calls
        // RakeFindZombie only inside ShouldTriggerTimedEvent(0.8f), so the hit is lost.
        var r = NewRake();
        _ = ScaryPotterRakeRules.Tick(r, true);
        var hits = 0;
        for (var k = 1; k <= 60; k++)
        {
            var step = ScaryPotterRakeRules.Tick(r, zombieInRakeRect: k != 33);
            if (step.HitLanded) hits++;
            if (k == 33) { Assert.False(step.HitLanded); Assert.Equal(167, r.Counter); }
        }
        Assert.Equal(0, hits);
        Assert.True(r.IsAlive);
        // Same timeline but target is present on the timed event tick only (after trigger): hit.
        var r2 = NewRake();
        _ = ScaryPotterRakeRules.Tick(r2, true);
        var hitTicks = 0;
        for (var k = 1; k <= 60; k++)
            if (ScaryPotterRakeRules.Tick(r2, zombieInRakeRect: k == 33).HitLanded) hitTicks++;
        Assert.Equal(1, hitTicks);
    }

    [Fact]
    public void WaitingPhase_TriggersLikeAttracting()
    {
        var r = NewRake();
        r.Phase = ScaryPotterRakePhase.Waiting;
        _ = ScaryPotterRakeRules.Tick(r, false);
        Assert.Equal(ScaryPotterRakePhase.Waiting, r.Phase);
        var step = ScaryPotterRakeRules.Tick(r, true);
        Assert.True(step.Triggered);
        Assert.Equal(ScaryPotterRakePhase.Triggered, r.Phase);
        Assert.Equal(200, r.Counter);
    }

    [Fact]
    public void RakeRectOverlap_IsSourceIntegerHorizontalGetRectOverlap()
    {
        const int rakeLeft = 440; // GridToPixelX(5) = 40 + 80*5; rake rect right=503
        Assert.True(ScaryPotterRakeRules.RakeRectOverlapsZombie(rakeLeft, 402f, 36f, 42f)); // left 438 right 480
        Assert.True(ScaryPotterRakeRules.RakeRectOverlapsZombie(rakeLeft, 362f, 36f, 42f)); // right == rakeLeft => overlap0 inclusive
        Assert.True(ScaryPotterRakeRules.RakeRectOverlapsZombie(rakeLeft, 467f, 36f, 42f)); // left == rakeRight =>0 inclusive
        Assert.False(ScaryPotterRakeRules.RakeRectOverlapsZombie(rakeLeft, 468f, 36f, 42f)); // left 504 => -1
        Assert.False(ScaryPotterRakeRules.RakeRectOverlapsZombie(rakeLeft, 360f, 36f, 42f)); // right 438 => -2
        // GetZombieRect's int Offset truncates mX: 362.9 behaves as 362.
        Assert.True(ScaryPotterRakeRules.RakeRectOverlapsZombie(rakeLeft, 362.9f, 36f, 42f));
        Assert.True(ScaryPotterRakeRules.RakeRectOverlapsZombie(rakeLeft, 467.9f, 36f, 42f)); // truncated left==503 => overlap0
        // Body span is data-driven (Football 50/57 in 4-5): x=411 -> left 461, right 518 overlaps.
        Assert.True(ScaryPotterRakeRules.RakeRectOverlapsZombie(rakeLeft, 411f, 50f, 57f));
        Assert.False(ScaryPotterRakeRules.RakeRectOverlapsZombie(rakeLeft, 300f, 50f, 57f)); // left 350 right 407 => -33
    }

    [Fact]
    public void DeadRake_IgnoresFurtherTicks()
    {
        var r = NewRake();
        r.IsAlive = false;
        var step = ScaryPotterRakeRules.Tick(r, true);
        Assert.False(step.Triggered); Assert.False(step.HitLanded); Assert.False(step.Died);
        Assert.NotEqual(ScaryPotterRakePhase.Triggered, r.Phase);
        Assert.Equal(0, r.Counter);
    }

    [Fact]
    public void WaveRowPicker_RakeForcedPick_UpdatesSameSmoothArrayWithoutConsumingRng()
    {
        var picker = new WaveRowPicker(5, new[] { 0, 1, 2, 3, 4 });
        var rng = new Mt19937(9876u);
        var first = picker.Pick(rng, 0, 20);
        Assert.InRange(first, 0, 4);
        var beforeLast = Enumerable.Range(0, 5).Select(picker.LastPicked).ToArray();
        var beforeSecond = Enumerable.Range(0, 5).Select(picker.SecondLastPicked).ToArray();
        var beforeRaw = Enumerable.Range(0, 5).Select(picker.LastRawWeight).ToArray();
        var hashBefore = rng.StateHash();

        var forced = picker.PickByRakeAttraction(2);

        Assert.Equal(2, forced);
        Assert.Equal(hashBefore, rng.StateHash()); // source forced branch has no row draw
        for (var row = 0; row < 5; row++)
        {
            var expectedLast = beforeRaw[row] > 0f ? beforeLast[row] + 1f : beforeLast[row];
            var expectedSecond = beforeRaw[row] > 0f ? beforeSecond[row] + 1f : beforeSecond[row];
            if (row == 2) { expectedSecond = expectedLast; expectedLast = 0f; }
            Assert.Equal(expectedLast, picker.LastPicked(row));
            Assert.Equal(expectedSecond, picker.SecondLastPicked(row));
        }
    }

    [Fact]
    public void WaveRowPicker_RakeForcedPick_OnlyValidBoardRows()
    {
        var picker = new WaveRowPicker(3, new[] { 0, 1, 2 });
        Assert.Throws<ArgumentOutOfRangeException>(() => picker.PickByRakeAttraction(3));
        Assert.False(picker.IsEligible(3));
        Assert.True(picker.IsEligible(2));
    }

    [Fact]
    public void WeightedPick_TotalOne_StillConsumesOneRakeRowDraw()
    {
        var rng = new Mt19937(99u);
        var before = rng.StateHash();
        Assert.Equal(0, VasebreakerRules.PickWeightedIndex(new[] { 1 }, rng));
        Assert.NotEqual(before, rng.StateHash());
        // Two total-one picks consume distinct tokens; oracle is the same first token as Rand(1).
        var oracle = new Mt19937(99u);
        _ = oracle.NextBelow(1);
        Assert.Equal(oracle.StateHash(), rng.StateHash());
    }


    [Fact]
    public void RakeFindZombieEligibility_BobsledTeamWithSledExcluded_EvenWhenLeaderWalkingAndGroundEffectable()
    {
        // Round9 R4-D1: Bobsled leader is Phase=Walking, EffectedByDamage(Ground)=true, body -50..275.
        // GridItem::RakeFindZombie 600 also requires !IsBobsledTeamWithSled -> whole team skipped.
        Assert.False(ScaryPotterRakeRules.IsRakeFindZombieCandidate(
            isZombie: true, isAlive: true, isBobsledTeamWithSled: true,
            zombieRow: 2, rakeRow: 2, effectedByGround: true)); // leader with sled
        Assert.False(ScaryPotterRakeRules.IsRakeFindZombieCandidate(
            isZombie: true, isAlive: true, isBobsledTeamWithSled: true,
            zombieRow: 2, rakeRow: 2, effectedByGround: false)); // follower (SledRiding)
        // After the sled is gone (Burned/Board released slots) IsBobsledTeamWithSled=false and a
        // normal walking zombie with body overlap becomes eligible again.
        Assert.True(ScaryPotterRakeRules.IsRakeFindZombieCandidate(
            isZombie: true, isAlive: true, isBobsledTeamWithSled: false,
            zombieRow: 2, rakeRow: 2, effectedByGround: true));
        Assert.False(ScaryPotterRakeRules.IsRakeFindZombieCandidate(true, false, false, 2, 2, true)); // dead
        Assert.False(ScaryPotterRakeRules.IsRakeFindZombieCandidate(true, true, false, 3, 2, true)); // row
        Assert.False(ScaryPotterRakeRules.IsRakeFindZombieCandidate(false, true, false, 2, 2, true)); // plant
        Assert.False(ScaryPotterRakeRules.IsRakeFindZombieCandidate(true, true, false, 2, 2, false)); // damage gate
    }

}
