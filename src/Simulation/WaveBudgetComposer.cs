using PVZGodotZP.Core;
using PVZGodotZP.Data;

namespace PVZGodotZP.Simulation;

/// <summary>
/// Ghidra-verified point-budget composer for the original wave table.
/// It consumes the per-wave <c>budgets[]</c> produced by the level interpreter:
/// per pick with the first cumulative weight above the roll winning.
/// </summary>
public static class WaveBudgetComposer
{
    public static IReadOnlyList<IReadOnlyList<int>> Compose(
        ResolvedPointRules rules,
        IReadOnlyDictionary<int, ZombieDef> zombiesByTypeIndex,
        Mt19937 rng)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(zombiesByTypeIndex);
        ArgumentNullException.ThrowIfNull(rng);

        var allowed = rules.AllowedZombieTypeIndices.OrderBy(typeIndex => typeIndex).ToArray();
        var waves = new List<IReadOnlyList<int>>(rules.Budgets.Count);
        foreach (var budget in rules.Budgets.OrderBy(item => item.Index))
        {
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
                    if (def.FirstAllowedWave <= budget.Index + 1 && def.Value <= points)
                    {
                        totalWeight += def.PickWeight;
                    }
                }

                if (totalWeight <= 0)
                {
                    break;
                }

                var roll = rng.NextBelow(totalWeight);
                var picked = -1;
                foreach (var typeIndex in allowed)
                {
                    var def = zombiesByTypeIndex[typeIndex];
                    if (def.FirstAllowedWave > budget.Index + 1 || def.Value > points)
                    {
                        continue;
                    }

                    roll -= def.PickWeight;
                    if (roll < 0)
                    {
                        picked = typeIndex;
                        break;
                    }
                }

                if (picked < 0)
                {
                    break;
                }

                wave.Add(picked);
                points -= zombiesByTypeIndex[picked].Value;
            }

            waves.Add(wave);
        }

        return waves;
    }
}
