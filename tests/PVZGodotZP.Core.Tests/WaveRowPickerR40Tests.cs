using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.Simulation;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>
/// r40: local 1.0.0.1051 source-derived proofs for the universal row picker:
/// Board::PickRowForNewZombie FUN_0040dc50 @0x40dc50, smooth weight FUN_005115c0,
/// pick FUN_005116b0, update FUN_005117f0, mower write FUN_00458da0, and the six-row
/// initial state (last=second=0, mowerWave=-100). No level-id branches are exercised:
/// every embedded level runs through the same WaveRowPicker.
/// </summary>
public class WaveRowPickerR40Tests
{
    private const float WeightTolerance = 1e-5f;

    private static float SourceSmoothWeight(float weight, float last, float second)
    {
        // R142 correction: PvzpCommon.cpp:180-195 PvzpCalcSmoothWeight, same float32 order.
        // The old oracle copied the wrong WaveRowPicker formula (last in denominator).
        if (weight < 1e-6f) return 0f;
        var expected1 = 1f / weight;
        var expected2 = expected1 * 2f;
        var advanced1 = last + 1f - expected1;
        var advanced2 = second + 1f - expected2;
        var factor1 = 1f + advanced1 / expected1 * 2f;
        var factor2 = 1f + advanced2 / expected2 * 2f;
        var final = Math.Clamp(factor1 * 0.75f + factor2 * 0.25f, 0.01f, 100f);
        return weight * final;
    }

    private static void AssertClose(float expected, float actual, float tolerance = WeightTolerance)
    {
        Assert.InRange(actual, expected - tolerance, expected + tolerance);
    }

    [Fact]
    public void InitialState_AndConstants_MatchOriginalBoardInit()
    {
        var picker = new WaveRowPicker(5, new[] { 1, 2, 3 });
        Assert.Equal(5, picker.BoardRows);
        Assert.Equal(0.01f, WaveRowPicker.MowerRecentWeight);
        Assert.Equal(0.5f, WaveRowPicker.MowerTwoWaveWeight);
        Assert.Equal(1f, WaveRowPicker.MowerRecoveredWeight);
        Assert.Equal(-100, WaveRowPicker.NeverMoweredWave);
        Assert.Equal(6, WaveRowPicker.MaxRows);
        for (var row = 0; row < WaveRowPicker.MaxRows; row++)
        {
            Assert.Equal(row is >= 1 and <= 3, picker.IsEligible(row));
            Assert.Equal(-100, picker.MowerWave(row));
            Assert.Equal(0f, picker.LastPicked(row));
            Assert.Equal(0f, picker.SecondLastPicked(row));
            Assert.Equal(0f, picker.LastRawWeight(row));
            Assert.Equal(0f, picker.LastSmoothWeight(row));
        }
        // Row 5 exists in the original 6-entry board array but is not a board row on a 5-row lawn.
        Assert.False(picker.IsEligible(5));
        Assert.Throws<ArgumentOutOfRangeException>(() => new WaveRowPicker(0, new[] { 0 }));
        Assert.Throws<ArgumentOutOfRangeException>(() => new WaveRowPicker(7, new[] { 0 }));
    }

    [Fact]
    public void RawMowerWeight_FollowsOriginalDeltaThresholds()
    {
        // d = mCurrentWave - mWaveRowGotLawnMowered[row]: d<=1 -> 0.01, d==2 -> 0.5, d>=3 -> 1.0.
        Assert.Equal(0.01f, WaveRowPicker.RawWeightForWave(10, 10));
        Assert.Equal(0.01f, WaveRowPicker.RawWeightForWave(11, 10));
        Assert.Equal(0.5f, WaveRowPicker.RawWeightForWave(12, 10));
        Assert.Equal(1f, WaveRowPicker.RawWeightForWave(13, 10));
        Assert.Equal(0.01f, WaveRowPicker.RawWeightForWave(9, 10)); // negative d uses the <=1 branch
        Assert.Equal(1f, WaveRowPicker.RawWeightForWave(0, -100)); // fresh Board init
        // FUN_00453740 && mCurrentWave == mNumWaves-1 bypasses the protection with 1.0.
        Assert.Equal(1f, WaveRowPicker.RawWeightForWave(12, 12, continuousChallengeFinalWave: true));
        Assert.Equal(0.01f, WaveRowPicker.RawWeightForWave(11, 12));
    }

    [Fact]
    public void SmoothWeight_Matches1051Formula_AndClamps()
    {
        var cases = new (float Weight, float Last, float Second)[]
        {
            (1f / 6f, 0f, 0f),
            (1f / 6f, 0f, 1f),
            (1f / 6f, 1f, 1f),
            (0.2f, 0f, 0f),
            (0.2f, 1f, 1f),
            (0.2f, 2f, 2f),
            (1f / 6f, 7f, 11f),
        };
        foreach (var (weight, last, second) in cases)
            AssertClose(SourceSmoothWeight(weight, last, second), WaveRowPicker.SmoothWeight(weight, last, second));

        // R142 source-exact: p=1/6,last=second=0 -> factor -0.708333 -> clamp 0.01 -> 0.001667.
        // The previous oracle asserted 0.383333 (the reversed direction bug).
        AssertClose(1f / 600f, WaveRowPicker.SmoothWeight(1f / 6f, 0f, 0f));
        // Recently picked row (last=0,second=1) is also at the 0.01 floor, while an older row
        // (last=1,second=1) starts recovering; source formula raises stale rows.
        AssertClose(1f / 600f, WaveRowPicker.SmoothWeight(1f / 6f, 0f, 1f));
        Assert.True(WaveRowPicker.SmoothWeight(1f / 6f, 10f, 10f) > WaveRowPicker.SmoothWeight(1f / 6f, 1f, 1f));
        // Normalized weights below 1e-6 are zero (strict '<').
        Assert.Equal(0f, WaveRowPicker.SmoothWeight(9e-7f, 0f, 0f));
        Assert.Equal(0f, WaveRowPicker.SmoothWeight(-0.1f, 0f, 0f));
        // High clamp: p=0.2,last=700,second=0 -> factor1=279.6,factor2=-0.8, final209.5 ->100.
        AssertClose(20f, WaveRowPicker.SmoothWeight(0.2f, 700f, 0f));
        // Single-row normalized weight 1,last=second=0: expected1=1, expected2=2,
        // factor1=1, factor2=0, final=.75 -> .75 (not the old bogus 100 clamp).
        var single = WaveRowPicker.SmoothWeight(1f, 0f, 0f);
        Assert.False(float.IsNaN(single));
        AssertClose(0.75f, single);
    }

    [Fact]
    public void SmoothWeight_SourceOracle_Grid_ZeroMismatch()
    {
        // R142 regression: direct same-input comparison with PvzpCommon.cpp:180-195 source order.
        // 3,087 deterministic weight/last/second states, bit-exact float32 result, zero mismatch.
        var mismatches = 0;
        foreach (var weight in new[] { 1f / 6f, 1f / 5f, 1f / 3f, 0.2f, 0.35f, 0.5f, 1f })
            for (var last = 0; last <= 20; last++)
                for (var second = 0; second <= 20; second++)
                    if (BitConverter.SingleToInt32Bits(WaveRowPicker.SmoothWeight(weight, last, second)) !=
                        BitConverter.SingleToInt32Bits(SourceSmoothWeight(weight, last, second))) mismatches++;
        Assert.Equal(0, mismatches);
    }

    [Fact]
    public void Pick_ImmediatelyUpdatesSmoothCounters_ForTheNextZombieOfTheSameWave()
    {
        var picker = new WaveRowPicker(5, new[] { 0, 1, 2, 3, 4 });
        var rng = new Mt19937(0x5EED0101u);
        var first = picker.Pick(rng, currentWave: 0, totalWaves: 20);
        Assert.InRange(first, 0, 4);
        for (var row = 0; row < 5; row++)
        {
            Assert.Equal(1f, picker.LastRawWeight(row));
            AssertClose(0.002f, picker.LastSmoothWeight(row)); // source-exact: p=0.2 initial -> factor clamped to 0.01
        }
        for (var row = 0; row < 5; row++)
        {
            if (row == first)
            {
                Assert.Equal(0f, picker.LastPicked(row));
                Assert.Equal(1f, picker.SecondLastPicked(row));
            }
            else
            {
                Assert.Equal(1f, picker.LastPicked(row));
                Assert.Equal(1f, picker.SecondLastPicked(row));
            }
        }

        // The second zombie is selected in the SAME wave (same currentWave argument): FUN_005117f0
        // already ran after the first pick, so the counters above are the input of this pick.
        var second = picker.Pick(rng, currentWave: 0, totalWaves: 20);
        Assert.InRange(second, 0, 4);
        for (var row = 0; row < 5; row++)
        {
            var incrementedLast = (row == first ? 0f : 1f) + 1f;
            if (row == second)
            {
                Assert.Equal(0f, picker.LastPicked(row));
                // second = last after the +1 increment (the previous last, now advanced).
                Assert.Equal(incrementedLast, picker.SecondLastPicked(row));
            }
            else
            {
                Assert.Equal(incrementedLast, picker.LastPicked(row));
                Assert.Equal(2f, picker.SecondLastPicked(row));
            }
        }
    }

    [Fact]
    public void Pick_ConsumesExactlyOne31BitDraw_PerZombie_SoWaveTimingRollsStayAligned()
    {
        // The old uniform row pick was one NextBelow(...) draw. The replacement RandFloat(total)
        // also consumes exactly one 31-bit output; the update phase consumes none. Therefore the
        // following x/interval RNG calls see the same stream position as before.
        const uint seed = 0x5EED0101u;
        var pickedRng = new Mt19937(seed);
        var oneDrawRng = new Mt19937(seed);
        var picked = new WaveRowPicker(5, new[] { 0, 1, 2, 3, 4 });
        for (var pickIndex = 0; pickIndex < 64; pickIndex++)
        {
            picked.Pick(pickedRng, pickIndex / 3, 20);
            oneDrawRng.NextUInt31();
            Assert.Equal(oneDrawRng.StateHash(), pickedRng.StateHash());
        }
        // Next-wave interval draw: NextBelow(600) on both sides must match.
        for (var i = 0; i < 4; i++)
            Assert.Equal(oneDrawRng.NextBelow(600), pickedRng.NextBelow(600));
    }

    [Fact]
    public void Pick_NeverUsesIneligibleRows_OnThreeLaneFiveLanePoolAndSingleLaneBoards()
    {
        var configurations = new (int BoardRows, int[] Eligible)[]
        {
            (5, new[] { 1, 2, 3 }), // three sodded lanes on a five-row lawn
            (5, new[] { 0, 1, 2, 3, 4 }),
            (6, new[] { 0, 1, 2, 3, 4, 5 }), // pool/fog six-row lawn
            (5, new[] { 2 }), // single-lane tutorial board
        };
        foreach (var (boardRows, eligible) in configurations)
        {
            var picker = new WaveRowPicker(boardRows, eligible);
            var rng = new Mt19937(0xC0FFEEu + (uint)boardRows);
            var allowed = eligible.ToHashSet();
            var seen = new HashSet<int>();
            for (var pickIndex = 0; pickIndex < 600; pickIndex++)
            {
                var row = picker.Pick(rng, pickIndex / 2, 20);
                Assert.Contains(row, allowed);
                Assert.InRange(row, 0, boardRows - 1);
                seen.Add(row);
                for (var r = 0; r < WaveRowPicker.MaxRows; r++)
                {
                    if (!allowed.Contains(r))
                        Assert.Equal(0f, picker.LastRawWeight(r));
                    Assert.False(float.IsNaN(picker.LastSmoothWeight(r)));
                    Assert.False(float.IsInfinity(picker.LastSmoothWeight(r)));
                }
            }
            Assert.Equal(allowed.Count, seen.Count);
        }
    }

    [Fact]
    public void Pick_SmoothArray_SpreadsConsecutivePicks_AndKeepsRowsBalanced()
    {
        // R142 source-exact smooth picker strongly excludes the just-used lane: adjacent repeat
        // is ~0.55% on 5 lanes (source formula), not the old wrong-formula ~14.8% / allowed 8%+.
        var picker = new WaveRowPicker(5, new[] { 0, 1, 2, 3, 4 });
        var rng = new Mt19937(20261213u);
        const int picks = 4000;
        var counts = new int[5];
        var previous = -1;
        var adjacentSame = 0;
        for (var i = 0; i < picks; i++)
        {
            var row = picker.Pick(rng, i / 2, 20);
            counts[row]++;
            if (row == previous)
                adjacentSame++;
            previous = row;
        }
        Assert.All(counts, count => Assert.InRange(count, 650, 950)); // mean 800
        var adjacentSameRate = adjacentSame / (double)(picks - 1);
        Assert.InRange(adjacentSameRate, 0.001, 0.02); // source-exact deterministic seed measured ~0.0055

        // On a 5-row lawn with only rows 1..3 eligible, ineligible rows stay at zero and the
        // three playable rows share the distribution (uniform adjacent-repeat baseline is 1/3).
        var lanes = new WaveRowPicker(5, new[] { 1, 2, 3 });
        var laneRng = new Mt19937(424242u);
        var laneCounts = new int[6];
        previous = -1;
        adjacentSame = 0;
        for (var i = 0; i < picks; i++)
        {
            var row = lanes.Pick(laneRng, i / 2, 20);
            laneCounts[row]++;
            if (row == previous)
                adjacentSame++;
            previous = row;
        }
        Assert.Equal(0, laneCounts[0]);
        Assert.Equal(0, laneCounts[4]);
        Assert.Equal(0, laneCounts[5]);
        foreach (var row in new[] { 1, 2, 3 })
            Assert.InRange(laneCounts[row], 1000, 1700);
        Assert.InRange(adjacentSame / (double)(picks - 1), 0.003, 0.015); // source-exact measured ~0.00675 (old wrong formula allowed 0.2..0.325)
    }

    [Fact]
    public void Pick_MowerTriggeredRow_IsSuppressedForTwoWaves_ThenRecovers()
    {
        // Use many deterministic seeds so this is a distribution check, not a single lucky pick.
        const int trials = 800;
        var countsAtWave = new int[4][]; // wave 5 (d=0), 6 (d=1), 7 (d=2), 8 (d=3)
        for (var i = 0; i < 4; i++)
            countsAtWave[i] = new int[5];
        for (var trial = 0; trial < trials; trial++)
        {
            var picker = new WaveRowPicker(5, new[] { 0, 1, 2, 3, 4 });
            var rng = new Mt19937(unchecked((uint)trial * 2654435761u + 7u));
            // Five waves of normal history before the loss event (two zombies per wave).
            for (var wave = 0; wave < 5; wave++)
            {
                picker.Pick(rng, wave, 20);
                picker.Pick(rng, wave, 20);
            }
            // Mower::StartMower writes mWaveRowGotLawnMowered[1] = mCurrentWave (5 here).
            picker.RecordMowerTriggered(1, 5);
            Assert.Equal(5, picker.MowerWave(1));
            for (var step = 0; step < 4; step++)
            {
                var wave = 5 + step;
                var row = picker.Pick(rng, wave, 20);
                countsAtWave[step][row]++;
                var expectedRaw = step switch { 0 => 0.01f, 1 => 0.01f, 2 => 0.5f, _ => 1f };
                Assert.Equal(expectedRaw, picker.LastRawWeight(1));
            }
        }

        // d=0 and d=1: raw 0.01 makes the mowered row rare (smooth history still gives it
        // ~3.4% empirically, far below the ~24% of each unprotected row).
        for (var step = 0; step < 2; step++)
        {
            var protectedCount = countsAtWave[step][1];
            var minOther = Enumerable.Range(0, 5).Where(r => r != 1).Min(r => countsAtWave[step][r]);
            Assert.True(protectedCount < trials * 0.08, $"step {step}: mowered row picked {protectedCount}/{trials}");
            Assert.True(protectedCount * 4 < minOther, $"step {step}: protected={protectedCount} minOther={minOther}");
            Assert.True(minOther > trials * 0.15, $"step {step}: minOther={minOther}/{trials}");
        }
        // d=2 (raw 0.5): weight has partially recovered.
        Assert.True(countsAtWave[2][1] > countsAtWave[0][1] * 3,
            $"d=2: {countsAtWave[2][1]} vs d=0: {countsAtWave[0][1]}");
        // d=3 (raw 1.0): fully recovered and no longer suppressed.
        Assert.True(countsAtWave[3][1] > trials * 0.15, $"d=3: {countsAtWave[3][1]}/{trials}");
        Assert.True(countsAtWave[3][1] > countsAtWave[0][1] * 3,
            $"d=3: {countsAtWave[3][1]} vs d=0: {countsAtWave[0][1]}");
    }

    [Fact]
    public void Pick_ContinuousChallengeFinalWave_DisablesMowerProtection()
    {
        // Original guard: if FUN_00453740() && mCurrentWave == mNumWaves - 1 -> raw weight 1.0.
        var picker = new WaveRowPicker(5, new[] { 0, 1, 2, 3, 4 });
        picker.RecordMowerTriggered(1, 4);
        var rng = new Mt19937(99u);
        picker.Pick(rng, currentWave: 4, totalWaves: 5, continuousChallenge: true);
        Assert.Equal(1f, picker.LastRawWeight(1));
        // Same wave in ordinary adventure keeps the 0.01 protection.
        var normal = new WaveRowPicker(5, new[] { 0, 1, 2, 3, 4 });
        normal.RecordMowerTriggered(1, 4);
        normal.Pick(new Mt19937(99u), currentWave: 4, totalWaves: 5);
        Assert.Equal(0.01f, normal.LastRawWeight(1));
        // Non-final wave of a continuous challenge still uses the normal thresholds.
        var earlier = new WaveRowPicker(5, new[] { 0, 1, 2, 3, 4 });
        earlier.RecordMowerTriggered(1, 4);
        earlier.Pick(new Mt19937(99u), currentWave: 4, totalWaves: 6, continuousChallenge: true);
        Assert.Equal(0.01f, earlier.LastRawWeight(1));
    }

    [Fact]
    public void AllEmbeddedLevels_UseTheSamePicker_AndAlwaysPickAPlayableRow()
    {
        var data = GameDataLoader.LoadEmbedded();
        Assert.Equal(50, data.Levels.Count);
        foreach (var level in data.Levels)
        {
            var plan = LevelInterpreter.Interpret(level, data);
            Assert.InRange(plan.Rows, 1, WaveRowPicker.MaxRows);
            Assert.NotEmpty(plan.PlayableRows);
            var picker = new WaveRowPicker(plan.Rows, plan.PlayableRows);
            var rng = new Mt19937(unchecked(0x5EED0000u + (uint)level.Index));
            var allowed = plan.PlayableRows.Where(r => r >= 0 && r < plan.Rows).ToHashSet();
            Assert.NotEmpty(allowed);
            var waveCount = Math.Max(1, plan.Waves.WaveCount);
            for (var i = 0; i < waveCount * 2; i++)
            {
                var row = picker.Pick(rng, i % waveCount, waveCount);
                Assert.Contains(row, allowed);
                Assert.False(float.IsNaN(picker.LastSmoothWeight(row)));
            }
            // Every non-eligible board row stayed at raw weight 0 on the last pick.
            for (var row = 0; row < plan.Rows; row++)
            {
                if (!allowed.Contains(row))
                    Assert.Equal(0f, picker.LastRawWeight(row));
            }
        }
    }
}
