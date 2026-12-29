using PVZGodotZP.Core;
using PVZGodotZP.Data;

namespace PVZGodotZP.Simulation;

/// <summary>Raised when a wave has no usable budget/composition instead of spawning a fallback zombie.</summary>
public sealed class WaveCompositionException : InvalidOperationException
{
    public WaveCompositionException(string message) : base(message) { }
}

/// <summary>
/// Ghidra-verified point-budget composer for the original wave table.
/// It consumes the per-wave <c>budgets[]</c> produced by the level interpreter:
/// per pick with the first cumulative weight above the roll winning.
/// This is the single production wave-composition path shared with LevelRuntime and tests.
/// </summary>
public static class WaveBudgetComposer
{
    /// <summary>
    /// Composes every budget in ascending wave-index order. Kept for callers that need the whole
    /// schedule up front from resolved point rules; each wave is produced by the same per-wave
    /// entry as <see cref="ComposeSchedule"/>, which is the production init-time entry.
    /// </summary>
    public static IReadOnlyList<IReadOnlyList<int>> Compose(
        ResolvedPointRules rules,
        IReadOnlyDictionary<int, ZombieDef> zombiesByTypeIndex,
        Mt19937 rng,
        bool ignoreValueAndFirstAllowedGate = false)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(zombiesByTypeIndex);
        ArgumentNullException.ThrowIfNull(rng);

        if (rules.Budgets.Count == 0)
        {
            throw new WaveCompositionException(
                "Point wave rules contain no per-wave budgets; refusing to compose an empty schedule.");
        }

        var budgets = new List<PlannedWaveBudget>(rules.Budgets.Count);
        var seenIndices = new HashSet<int>();
        foreach (var budget in rules.Budgets)
        {
            if (budget is null)
                throw new WaveCompositionException("Point wave rules contain a null budget entry.");
            if (budget.Index < 0)
                throw new WaveCompositionException($"Wave budget index {budget.Index} is negative.");
            if (!seenIndices.Add(budget.Index))
                throw new WaveCompositionException($"Duplicate wave budget index {budget.Index}.");
            budgets.Add(budget);
        }

        budgets.Sort((left, right) => left.Index.CompareTo(right.Index));
        var waves = new List<IReadOnlyList<int>>(budgets.Count);
        foreach (var budget in budgets)
            waves.Add(ComposeWave(rules, zombiesByTypeIndex, rng, budget, ignoreValueAndFirstAllowedGate));
        return waves;
    }

    /// <summary>
    /// Original Board::InitLevel → PickZombieWaves (0x4092e0): compose the entire wave table once
    /// when the level opens, in ascending wave-index order, on the shared board RNG. LevelRuntime
    /// calls this at construction (before street-preview / sky-sun / battle draws); SpawnWave
    /// later only reads the stored lists. Per-wave rules are exactly ComposeWave's, so budgets,
    /// weights and forced/missing zombies keep their existing results and failures.
    ///
    /// Script mode copies the authored lists unchanged (including an intentionally empty one) and
    /// consumes no RNG. Points mode performs every weighted pick of wave 0, then wave 1, ... with
    /// no other RNG draws interleaved (one NextBelow per pick). Missing or duplicate waves /
    /// budgets still throw WaveCompositionException instead of fabricating zombie type 0.
    /// </summary>
    public static IReadOnlyList<IReadOnlyList<int>> ComposeSchedule(
        LevelWaveSchedule schedule,
        GameData data,
        Mt19937 rng,
        bool ignoreValueAndFirstAllowedGate = false)
    {
        ArgumentNullException.ThrowIfNull(schedule);
        ArgumentNullException.ThrowIfNull(data);
        ArgumentNullException.ThrowIfNull(rng);
        if (schedule.Mode != WaveMode.Script && schedule.Mode != WaveMode.Points)
            throw new WaveCompositionException($"Unknown wave mode '{schedule.Mode}'.");

        var zombiesByTypeIndex = new Dictionary<int, ZombieDef>(data.Zombies.Count);
        foreach (var zombie in data.Zombies)
            zombiesByTypeIndex[zombie.TypeIndex] = zombie;

        var waves = new List<IReadOnlyList<int>>(Math.Max(0, schedule.WaveCount));
        for (var waveIndex = 0; waveIndex < schedule.WaveCount; waveIndex++)
            waves.Add(ComposeWave(schedule, zombiesByTypeIndex, rng, waveIndex, ignoreValueAndFirstAllowedGate));
        return waves;
    }

    /// <summary>
    /// Composes one wave addressed by its declared index (not list position). LevelRuntime no
    /// longer calls this at spawn time: the whole table is precomposed by ComposeSchedule at init
    /// (original PickZombieWaves). Kept as the shared per-wave rule entry for ComposeSchedule,
    /// tools/tests and single-wave callers: points mode consumes that wave's budget RNG, while
    /// script mode returns the authored zombie list unchanged. Missing or empty waves throw.
    /// </summary>
    public static IReadOnlyList<int> ComposeWave(
        LevelWaveSchedule schedule,
        IReadOnlyDictionary<int, ZombieDef> zombiesByTypeIndex,
        Mt19937 rng,
        int waveIndex,
        bool ignoreValueAndFirstAllowedGate = false)
    {
        ArgumentNullException.ThrowIfNull(schedule);
        ArgumentNullException.ThrowIfNull(zombiesByTypeIndex);
        ArgumentNullException.ThrowIfNull(rng);

        if (waveIndex < 0 || waveIndex >= schedule.WaveCount)
        {
            throw new WaveCompositionException(
                $"Wave {waveIndex} is outside the schedule range 0..{schedule.WaveCount - 1}.");
        }

        if (schedule.Mode == WaveMode.Script)
        {
            PlannedWave? scriptWave = null;
            foreach (var candidate in schedule.ScriptWaves)
            {
                if (candidate.Index != waveIndex)
                    continue;
                if (scriptWave is not null)
                    throw new WaveCompositionException($"Duplicate script wave index {waveIndex}.");
                scriptWave = candidate;
            }

            if (scriptWave is null)
                throw new WaveCompositionException($"Wave {waveIndex} is missing from waves.script.");
            ValidateZombieIndices(scriptWave.ZombieTypeIndices, zombiesByTypeIndex,
                $"Script wave {waveIndex}");
            return scriptWave.ZombieTypeIndices.ToArray();
        }

        if (schedule.Mode == WaveMode.Points)
        {
            var rules = schedule.Points
                ?? throw new WaveCompositionException(
                    $"Wave {waveIndex} uses points mode but has no resolved point rules.");
            PlannedWaveBudget? budget = null;
            foreach (var candidate in rules.Budgets)
            {
                if (candidate.Index != waveIndex)
                    continue;
                if (budget is not null)
                    throw new WaveCompositionException($"Duplicate wave budget index {waveIndex}.");
                budget = candidate;
            }

            if (budget is null)
            {
                throw new WaveCompositionException(
                    $"Wave {waveIndex} has no budget in waves.points.budgets; refusing to fall back to zombie type 0.");
            }

            return ComposeWave(rules, zombiesByTypeIndex, rng, budget, ignoreValueAndFirstAllowedGate);
        }

        throw new WaveCompositionException($"Unknown wave mode '{schedule.Mode}'.");
    }

    /// <summary>Convenience overload for the runtime, which owns validated GameData tables.</summary>
    public static IReadOnlyList<int> ComposeWave(
        LevelWaveSchedule schedule,
        GameData data,
        Mt19937 rng,
        int waveIndex,
        bool ignoreValueAndFirstAllowedGate = false)
    {
        ArgumentNullException.ThrowIfNull(data);
        var zombiesByTypeIndex = new Dictionary<int, ZombieDef>(data.Zombies.Count);
        foreach (var zombie in data.Zombies)
            zombiesByTypeIndex[zombie.TypeIndex] = zombie;
        return ComposeWave(schedule, zombiesByTypeIndex, rng, waveIndex, ignoreValueAndFirstAllowedGate);
    }

    /// <summary>
    /// Composes one wave from its own budget. Forced and missing zombies are emitted first in
    /// their authored order and do not consume spend points. Each subsequent pick re-sums the
    /// weights of allowed zombies whose FirstAllowedWave has arrived and whose Value fits in the
    /// remaining points, draws one <c>NextBelow(totalWeight)</c>, and charges Value to the same
    /// points balance. The wave may end with unspent points (or at MaxZombiesPerWave), but it
    /// never overspends and never fabricates zombie type 0 to hide an empty result.
    /// </summary>
    public static IReadOnlyList<int> ComposeWave(
        ResolvedPointRules rules,
        IReadOnlyDictionary<int, ZombieDef> zombiesByTypeIndex,
        Mt19937 rng,
        PlannedWaveBudget budget,
        bool ignoreValueAndFirstAllowedGate = false)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(zombiesByTypeIndex);
        ArgumentNullException.ThrowIfNull(rng);
        ArgumentNullException.ThrowIfNull(budget);

        if (budget.Index < 0)
            throw new WaveCompositionException($"Wave budget index {budget.Index} is negative.");
        if (budget.SpendBudget < 0)
            throw new WaveCompositionException($"Wave {budget.Index} has negative spendBudget {budget.SpendBudget}.");
        if (rules.MaxZombiesPerWave <= 0)
        {
            throw new WaveCompositionException(
                $"Wave {budget.Index} cannot be composed with maxZombiesPerWave={rules.MaxZombiesPerWave}.");
        }

        var allowed = rules.AllowedZombieTypeIndices.OrderBy(typeIndex => typeIndex).ToArray();
        // Validate all referenced definitions before consuming any RNG: malformed data must fail
        // cleanly without partially advancing the deterministic stream.
        foreach (var typeIndex in allowed)
        {
            if (!zombiesByTypeIndex.TryGetValue(typeIndex, out var def))
            {
                throw new WaveCompositionException(
                    $"Wave {budget.Index} allowed pool references unknown zombie type index {typeIndex}.");
            }
            if (def.PickWeight < 0)
                throw new WaveCompositionException($"Zombie type {typeIndex} has negative PickWeight {def.PickWeight}.");
            if (def.PickWeight > 0 && def.Value <= 0)
                throw new WaveCompositionException($"Zombie type {typeIndex} has non-positive Value {def.Value}.");
        }
        ValidateZombieIndices(budget.ForcedZombieTypeIndices, zombiesByTypeIndex,
            $"Wave {budget.Index} forcedZombies");
        ValidateZombieIndices(budget.MissingZombieTypeIndices, zombiesByTypeIndex,
            $"Wave {budget.Index} missingZombies");

        var wave = new List<int>(
            budget.ForcedZombieTypeIndices.Count + budget.MissingZombieTypeIndices.Count + 8);
        wave.AddRange(budget.ForcedZombieTypeIndices);
        wave.AddRange(budget.MissingZombieTypeIndices);

        var points = budget.SpendBudget;
        while (points > 0 && wave.Count < rules.MaxZombiesPerWave)
        {
            var totalWeight = 0;
            foreach (var typeIndex in allowed)
            {
                var def = zombiesByTypeIndex[typeIndex];
                // 1051 Board.cpp:2446: POGO_PARTY / BOBSLED_BONANZA / AIR_RAID skip the
                // FirstAllowedWave and points >= mZombieValue gate in PickZombieType. A Pogo
                // Party wave 0 (1 point) therefore still picks its only allowed POGO (value 4).
                var gatePassed = ignoreValueAndFirstAllowedGate ||
                    (def.FirstAllowedWave <= budget.Index + 1 && def.Value <= points);
                if (def.PickWeight > 0 && gatePassed)
                {
                    totalWeight += def.PickWeight;
                }
            }

            if (totalWeight <= 0)
                break;

            var roll = rng.NextBelow(totalWeight);
            var picked = -1;
            foreach (var typeIndex in allowed)
            {
                var def = zombiesByTypeIndex[typeIndex];
                if (def.PickWeight <= 0)
                    continue;
                if (!ignoreValueAndFirstAllowedGate &&
                    (def.FirstAllowedWave > budget.Index + 1 || def.Value > points))
                    continue;

                roll -= def.PickWeight;
                if (roll < 0)
                {
                    picked = typeIndex;
                    break;
                }
            }

            if (picked < 0)
            {
                throw new WaveCompositionException(
                    $"Wave {budget.Index} weighted roll {roll} could not be resolved (totalWeight={totalWeight}).");
            }

            wave.Add(picked);
            points -= zombiesByTypeIndex[picked].Value;
        }

        if (wave.Count == 0)
        {
            throw new WaveCompositionException(
                $"Wave {budget.Index} produced no zombies (spendBudget={budget.SpendBudget}, maxZombiesPerWave={rules.MaxZombiesPerWave}); refusing to fall back to zombie type 0.");
        }

        return wave;
    }

    private static void ValidateZombieIndices(
        IReadOnlyList<int> typeIndices,
        IReadOnlyDictionary<int, ZombieDef> zombiesByTypeIndex,
        string context)
    {
        foreach (var typeIndex in typeIndices)
        {
            if (!zombiesByTypeIndex.ContainsKey(typeIndex))
                throw new WaveCompositionException($"{context} references unknown zombie type index {typeIndex}.");
        }
    }
}
