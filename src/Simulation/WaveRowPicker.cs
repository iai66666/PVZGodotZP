using System;
using PVZGodotZP.Core;

namespace PVZGodotZP.Simulation;

/// <summary>
/// 1.0.0.1051 Board::PickRowForNewZombie (FUN_0040dc50 @0x40dc50): per-wave zombie row
/// selection for EVERY level (no level-id branches). Reproduces the original smooth
/// six-entry row array at Board+0x654:
///   * eligible rows come from the level's terrain rows (Plan.PlayableRows) via
///     FUN_0040db20 RowCanHaveZombieType; ineligible rows always have raw weight 0;
///   * raw weight = 0.01 / 0.5 / 1.0 according to mCurrentWave - mWaveRowGotLawnMowered[row]
///     (d &lt;= 1 / d == 2 / d &gt;= 3); a mower trigger records the current wave in the same
///     0-based mCurrentWave units (LawnMower::StartMower FUN_00458da0 writes Board+0x5f0);
///   * the 0.01/0.5 protection is disabled on the final wave of a continuous challenge
///     (FUN_00453740 &amp;&amp; mCurrentWave == mNumWaves - 1), matching the original;
///   * smooth weight FUN_005115c0 is applied to the normalized raw weights, using the
///     running last/second-pick counters; FUN_005116b0 draws exactly one RandFloat(total)
///     and picks the first row whose cumulative smooth weight reaches the roll;
///   * FUN_005117f0 immediately advances ALL positive-weight rows (+1 last/second), then
///     the selected row gets second = last, last = 0. This immediate update is what stops
///     the next zombie of the same wave from re-picking the same row.
/// </summary>
public sealed class WaveRowPicker
{
    /// <summary>Original Board row-array length (Board+0x654 holds six 16-byte entries).</summary>
    public const int MaxRows = 6;

    /// <summary>Raw weight while mCurrentWave - mowerWave &lt;= 1 (original 0x67949c).</summary>
    public const float MowerRecentWeight = 0.01f;

    /// <summary>Raw weight while mCurrentWave - mowerWave == 2 (original 0x6793c0).</summary>
    public const float MowerTwoWaveWeight = 0.5f;

    /// <summary>Raw weight once the row has been mower-free for at least three waves.</summary>
    public const float MowerRecoveredWeight = 1f;

    /// <summary>Initial value of every mWaveRowGotLawnMowered entry (Board init, 0xffffff9c).</summary>
    public const int NeverMoweredWave = -100;

    /// <summary>Smooth factor floor (original _DAT_0067949c).</summary>
    public const float SmoothMinFactor = 0.01f;

    /// <summary>Smooth factor ceiling (original _DAT_006794a0/_DAT_00679498).</summary>
    public const float SmoothMaxFactor = 100f;

    /// <summary>Normalized weights below this are treated as zero (original _DAT_006794b0).</summary>
    public const float SmoothWeightEpsilon = 1e-6f;

    private readonly int _boardRows;
    private readonly bool[] _eligible = new bool[MaxRows];
    private readonly int[] _mowerWave = new int[MaxRows];
    private readonly float[] _lastPicked = new float[MaxRows];
    private readonly float[] _secondLastPicked = new float[MaxRows];
    private readonly float[] _rawWeights = new float[MaxRows];
    private readonly float[] _smoothWeights = new float[MaxRows];

    /// <param name="boardRows">Board row count (Plan.Rows); clamped to 1..6 by the caller contract.</param>
    /// <param name="playableRows">Rows where a zombie is allowed to spawn on this terrain (Plan.PlayableRows).</param>
    public WaveRowPicker(int boardRows, IEnumerable<int> playableRows)
    {
        if (boardRows < 1 || boardRows > MaxRows)
            throw new ArgumentOutOfRangeException(nameof(boardRows), boardRows,
                $"board rows must be 1..{MaxRows}");
        ArgumentNullException.ThrowIfNull(playableRows);
        _boardRows = boardRows;
        foreach (var row in playableRows)
        {
            if (row >= 0 && row < boardRows)
                _eligible[row] = true;
        }
        Reset();
    }

    /// <summary>Number of rows the board uses (1..6). Rows at/above this index are never picked.</summary>
    public int BoardRows => _boardRows;

    /// <summary>Board::Init: last=second=0 for all rows, every mWaveRowGotLawnMowered=-100.</summary>
    public void Reset()
    {
        Array.Clear(_lastPicked);
        Array.Clear(_secondLastPicked);
        Array.Clear(_rawWeights);
        Array.Clear(_smoothWeights);
        for (var row = 0; row < MaxRows; row++)
        {
            _mowerWave[row] = NeverMoweredWave;
            _lastPicked[row] = 0f;
            _secondLastPicked[row] = 0f;
        }
    }

    /// <summary>Original Board::RowCanHaveZombieType subset used by the adventure wave path.</summary>
    public bool IsEligible(int row) => row >= 0 && row < _boardRows && _eligible[row];

    /// <summary>mWaveRowGotLawnMowered[row] (Board+0x5f0+row*4).</summary>
    public int MowerWave(int row) => InRange(row) ? _mowerWave[row] : NeverMoweredWave;

    /// <summary>mRowPickingArray[row].mLastPicked (float counter at entry+8).</summary>
    public float LastPicked(int row) => InRange(row) ? _lastPicked[row] : 0f;

    /// <summary>mRowPickingArray[row].mSecondLastPicked (float counter at entry+0xc).</summary>
    public float SecondLastPicked(int row) => InRange(row) ? _secondLastPicked[row] : 0f;

    /// <summary>Raw (pre-normalization) weight written by the most recent pick for a row.</summary>
    public float LastRawWeight(int row) => InRange(row) ? _rawWeights[row] : 0f;

    /// <summary>Normalized smooth weight computed by the most recent pick for a row.</summary>
    public float LastSmoothWeight(int row) => InRange(row) ? _smoothWeights[row] : 0f;

    /// <summary>
    /// LawnMower::StartMower (FUN_00458da0): board+0x5f0+row*4 = mCurrentWave. Called when a
    /// mower starts rolling for a zombie, BEFORE mCurrentWave is incremented by the next
    /// SpawnWave; pass the runtime's current 0-based wave counter (_waveIndex).
    /// </summary>
    public void RecordMowerTriggered(int row, int currentWave)
    {
        if (!InRange(row))
            throw new ArgumentOutOfRangeException(nameof(row));
        _mowerWave[row] = currentWave;
    }

    /// <summary>v1.0.28 Board::InitSurvivalStage (1051 Board.cpp 1300-1303): a new survival
    /// stage resets every mWaveRowGotLawnMowered[row] to -100 so the mower-loss row protection
    /// from the previous stage no longer suppresses rows. Unlike <see cref="Reset"/> this
    /// keeps the smooth-pick last/second-last counters untouched, exactly like the source loop.</summary>
    public void ResetMowerHistory()
    {
        for (var row = 0; row < MaxRows; row++)
            _mowerWave[row] = NeverMoweredWave;
    }

    /// <summary>
    /// Raw row weight before smooth normalization (FUN_0040dc50 loop). For an mower-triggered
    /// row: d &lt;= 1 → 0.01, d == 2 → 0.5, d &gt;= 3 → 1.0. With
    /// <paramref name="continuousChallengeFinalWave"/> true (continuous challenge AND
    /// mCurrentWave == mNumWaves - 1) the original skips protection and uses 1.0.
    /// </summary>
    public static float RawWeightForWave(int currentWave, int mowerWave, bool continuousChallengeFinalWave = false)
    {
        if (continuousChallengeFinalWave)
            return MowerRecoveredWeight;
        var delta = currentWave - mowerWave;
        if (delta <= 1)
            return MowerRecentWeight;
        if (delta == 2)
            return MowerTwoWaveWeight;
        return MowerRecoveredWeight;
    }

    /// <summary>
    /// PvzpCommon.cpp:180-195 PvzpCalcSmoothWeight, float32 operation order:
    /// expectedLength1=1/p; expectedLength2=expectedLength1*2; advancedLength1=last+1-expectedLength1;
    /// advancedLength2=second+1-expectedLength2; factor1=1+advancedLength1/expectedLength1*2;
    /// factor2=1+advancedLength2/expectedLength2*2; clamp(0.75*factor1+0.25*factor2,0.01,100)*p.
    /// Equivalent simplified forms: factor1=2p(last+1)-1, factor2=p(second+1)-1.
    /// A recently picked row is pushed DOWN to the 0.01 floor; old rows recover monotonically.
    /// </summary>
    public static float SmoothWeight(float weight, float lastPicked, float secondLastPicked)
    {
        if (weight < SmoothWeightEpsilon)
            return 0f;
        var expectedLength1 = 1f / weight;
        var expectedLength2 = expectedLength1 * 2f;
        var advancedLength1 = lastPicked + 1f - expectedLength1;
        var advancedLength2 = secondLastPicked + 1f - expectedLength2;
        var factor1 = 1f + advancedLength1 / expectedLength1 * 2f;
        var factor2 = 1f + advancedLength2 / expectedLength2 * 2f;
        var factorFinal = Math.Clamp(factor1 * 0.75f + factor2 * 0.25f, SmoothMinFactor, SmoothMaxFactor);
        return weight * factorFinal;
    }

    /// <summary>
    /// Board::PickRowForNewZombie (FUN_0040dc50) for one zombie. Consumes exactly one 31-bit
    /// draw (RandFloat(sum of smooth weights)), the same count as the old single row draw, so
    /// every following wave-timing RNG step stays aligned. Updates last/second immediately.
    /// Returns a board row index. If no row is eligible (malformed data), still consumes one
    /// draw and returns the legacy fallback row 0 instead of crashing.
    /// </summary>
    public int Pick(Mt19937 rng, int currentWave, int totalWaves, bool continuousChallenge = false) =>
        PickCore(rng, currentWave, totalWaves, null, continuousChallenge);

    /// <summary>
    /// r116 3-3 Board::PickRowForNewZombie(theZombieType) → RowCanHaveZombieType row filter.
    /// A type-restricted pick (SNORKEL = Board::IsZombieTypePoolOnly) zeroes the raw weight of
    /// every row that fails the filter: it draws the same single RandFloat as Pick and shares
    /// the same last/second smooth counters, so the row selection stays faithful to the
    /// source (PoolOnly zombies only on water rows, every other zombie unchanged).
    /// </summary>
    public int PickWithRowFilter(Mt19937 rng, int currentWave, int totalWaves,
        Func<int, bool> rowAllowed, bool continuousChallenge = false,
        Func<int, float?>? rawWeightOverride = null)
    {
        ArgumentNullException.ThrowIfNull(rowAllowed);
        var allowed = new bool[MaxRows];
        for (var row = 0; row < _boardRows; row++)
            allowed[row] = _eligible[row] && rowAllowed(row);
        return PickCore(rng, currentWave, totalWaves, allowed, continuousChallenge, rawWeightOverride);
    }

    /// <summary>r141 Round8 Board::PickRowForNewZombie 2574-2583: an ATTRACTING rake forces
    /// this zombie's row to the rake row. Source then calls PvzpUpdateSmoothArrayPick on the
    /// SAME mRowPickingArray, which uses the raw weights left by the previous pick: every
    /// positive-weight row last/second += 1, then second[picked] = last[picked], last[picked]=0.
    /// No random draw is made on the forced branch (unlike Pick).</summary>
    public int PickByRakeAttraction(int row)
    {
        if (row < 0 || row >= _boardRows) throw new ArgumentOutOfRangeException(nameof(row));
        for (var i = 0; i < MaxRows; i++)
        {
            if (_rawWeights[i] > 0f)
            {
                _lastPicked[i] += 1f;
                _secondLastPicked[i] += 1f;
            }
        }
        _secondLastPicked[row] = _lastPicked[row];
        _lastPicked[row] = 0f;
        return row;
    }

    private int PickCore(Mt19937 rng, int currentWave, int totalWaves, bool[]? allowed, bool continuousChallenge,
        Func<int, float?>? rawWeightOverride = null)
    {
        ArgumentNullException.ThrowIfNull(rng);
        var bypassMowerProtection = continuousChallenge && currentWave == totalWaves - 1;
        Array.Clear(_rawWeights);
        Array.Clear(_smoothWeights);

        var totalRawWeight = 0f;
        for (var row = 0; row < _boardRows; row++)
        {
            var rowEligible = allowed is null ? _eligible[row] : allowed[row];
            // v1.0.21 Board::PickRowForNewZombie 2625-2633: Portal Combat row weight and
            // Invisi-ghoul row-5 early-wave exclusion override the ordinary mower-protection
            // raw weight per eligible row; every other row keeps the source formula.
            float weight;
            if (!rowEligible)
                weight = 0f;
            else if (rawWeightOverride is not null && rawWeightOverride(row) is { } overridden)
                weight = overridden;
            else
                weight = RawWeightForWave(currentWave, _mowerWave[row], bypassMowerProtection);
            _rawWeights[row] = weight;
            totalRawWeight += weight;
        }

        var picked = -1;
        if (totalRawWeight > 0f)
        {
            // FUN_005116b0: scale = 1.0 / sum(raw weights), then Smooth(weight*scale,last,second).
            var scale = 1f / totalRawWeight;
            var totalSmooth = 0f;
            for (var row = 0; row < _boardRows; row++)
            {
                var smooth = SmoothWeight(_rawWeights[row] * scale, _lastPicked[row], _secondLastPicked[row]);
                _smoothWeights[row] = smooth;
                totalSmooth += smooth;
            }

            // FUN_005af410: RandFloat(totalSmooth) = rand31 / 2147483647.0 * range.
            var roll = (float)rng.NextFloatRange(totalSmooth);
            var accumulated = 0f;
            var lastPositive = -1;
            for (var row = 0; row < _boardRows; row++)
            {
                accumulated += _smoothWeights[row];
                if (_smoothWeights[row] > 0f)
                    lastPositive = row;
                // Original: first row whose cumulative smooth weight is >= the roll.
                // Zero-weight rows are skipped so an ineligible row is never returned.
                if (_smoothWeights[row] > 0f && roll <= accumulated)
                {
                    picked = row;
                    break;
                }
            }
            // Original loop falls through to index 5 when no row breaks; use the last positive
            // row instead so 5-row and 3-lane boards cannot return an ineligible row.
            if (picked < 0)
                picked = lastPositive;
        }
        else
        {
            // Preserve the one-draw-per-zombie contract even for degenerate data (RandFloat(0)).
            _ = rng.NextFloatRange(0);
        }

        if (picked < 0)
            picked = 0;

        // FUN_005117f0: advance positive raw-weight rows, then reset only the picked row.
        for (var row = 0; row < _boardRows; row++)
        {
            if (_rawWeights[row] > 0f)
            {
                _lastPicked[row] += 1f;
                _secondLastPicked[row] += 1f;
            }
        }
        _secondLastPicked[picked] = _lastPicked[picked];
        _lastPicked[picked] = 0f;
        return picked;
    }

    private bool InRange(int row) => row >= 0 && row < MaxRows;
}
