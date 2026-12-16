using System;
using System.Collections.Generic;
using PVZGodotZP.Core;

namespace PVZGodotZP.Actors;

/// <summary>
/// Pure rules for the generic whack_a_zombie minigame (source: Challenge::WhackAZombieSpawning /
/// MouseDownWhackAZombie / WhackAZombiePlaceGraves). Everything is parameterised from
/// LevelPlan.WhackAZombie: no level id/ordinal is consulted here or by LevelRuntime.Whack.
/// </summary>
public static class WhackAZombieRules
{
    public const int NormalRole = 0;
    public const int ConeRole = 1;
    public const int PailRole = 2;

    /// <summary>floor((wave-1)*6/12) clamped to 0..5; wave is the 1-based current wave.</summary>
    public static int PhaseForWave(int wave) => Math.Clamp((wave - 1) * 6 / 12, 0, 5);

    /// <summary>PvzpAnimateCurveFloat(1,12,wave,...,CURVE_LINEAR/EASE_IN) with clamped endpoints.</summary>
    public static float AnimateCurveFloat(int timeStart, int timeEnd, int age, float from, float to, bool easeIn)
    {
        var t = (age - timeStart) / (float)(timeEnd - timeStart);
        if (t <= 0f) return from;
        if (t >= 1f) return to;
        var warped = easeIn ? t * t : t;
        return (to - from) * warped + from;
    }

    /// <summary>PvzpAnimateCurve + FloatRoundToInt (round half away from zero).</summary>
    public static int AnimateCurveInt(int timeStart, int timeEnd, int age, int from, int to, bool easeIn)
    {
        var value = AnimateCurveFloat(timeStart, timeEnd, age, from, to, easeIn);
        return (int)(value > 0f ? value + 0.5f : value - 0.5f);
    }

    /// <summary>aStateCounterMin = Curve(1,12,wave, start[0], start[1], LINEAR).</summary>
    public static int SpawnCounterMin(IReadOnlyList<int> start, int wave) =>
        AnimateCurveInt(1, 12, wave, start[0], start[1], false);

    public static int SpawnCounterMax(IReadOnlyList<int> end, int wave) =>
        AnimateCurveInt(1, 12, wave, end[0], end[1], false);

    /// <summary>RandRangeInt(min,max) = Rand(max-min+1)+min.</summary>
    public static int NextSpawnCounter(Mt19937 rng, IReadOnlyList<int> start, IReadOnlyList<int> end, int wave)
    {
        var min = Math.Min(SpawnCounterMin(start, wave), SpawnCounterMax(end, wave));
        var max = Math.Max(SpawnCounterMin(start, wave), SpawnCounterMax(end, wave));
        // Source asserts min<=max; validator allows cross-list inversion only if both endpoints stay ordered.
        if (max < min) (min, max) = (max, min);
        return min + rng.NextBelow(max - min + 1);
    }

    /// <summary>float aMaxSpeed = Curve(1,12,wave, curve[0], curve[1], CURVE_EASE_IN).</summary>
    public static float MaxSpeed(IReadOnlyList<double> curve, int wave) =>
        AnimateCurveFloat(1, 12, wave, (float)curve[0], (float)curve[1], true);

    /// <summary>
    /// Exact source order: aNumHit and aTypeHit are already drawn; final wave forces the
    /// count. Pail is only selected while the rolled count is below 3.
    /// </summary>
    public static (int Count, int Role) DecideGroup(
        IReadOnlyList<int> doubleChance, IReadOnlyList<int> tripleChance,
        IReadOnlyList<int> pailChance, IReadOnlyList<int> coneChance,
        int phase, int numHit, int typeHit, bool finalWave, int finalWaveCount)
    {
        var index = Math.Clamp(phase, 0, Math.Min(
            Math.Min(doubleChance.Count, tripleChance.Count),
            Math.Min(pailChance.Count, coneChance.Count)) - 1);
        var count = 1;
        var role = NormalRole;
        if (finalWave)
        {
            count = finalWaveCount;
        }
        else if (numHit < tripleChance[index])
        {
            count = 3;
        }
        else if (numHit < tripleChance[index] + doubleChance[index])
        {
            count = 2;
        }

        if (typeHit < pailChance[index] && count < 3)
            role = PailRole;
        else if (typeHit < pailChance[index] + coneChance[index])
            role = ConeRole;
        return (count, role);
    }

    /// <summary>
    /// AllowedZombieTypeIndices is projected from the JSON whackAZombie.allowedZombies list in
    /// declared order: normal, cone, pail. Missing tail roles fall back to the closest
    /// declared type so a reduced custom pool stays playable (2-5 declares all three).
    /// </summary>
    public static int TypeIndexForRole(IReadOnlyList<int> allowed, int role)
    {
        if (allowed.Count == 0)
            throw new InvalidOperationException("whack_a_zombie requires at least one allowed zombie type");
        var normal = allowed[0];
        var cone = allowed.Count > 1 ? allowed[1] : normal;
        var pail = allowed.Count > 2 ? allowed[2] : cone;
        return role switch { ConeRole => cone, PailRole => pail, _ => normal };
    }

    /// <summary>
    /// PvzpPickFromWeightedGridArray / PvzpPickArrayItemFromWeightedArray in-place: one
    /// Rand(sumWeights) draw, first index whose cumulative weight exceeds the rolled value.
    /// Returns -1 when no positive weight remains. Does not mutate the weights.
    /// </summary>
    public static int PickWeightedIndex(IReadOnlyList<int> weights, Mt19937 rng)
    {
        var total = 0;
        for (var i = 0; i < weights.Count; i++)
        {
            if (weights[i] > 0) total += weights[i];
        }
        if (total <= 0)
            return -1;
        var roll = rng.NextBelow(total);
        for (var i = 0; i < weights.Count; i++)
        {
            roll -= Math.Max(0, weights[i]);
            if (roll < 0)
                return i;
        }
        return -1;
    }
}
