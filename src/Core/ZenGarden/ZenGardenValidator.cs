using System;
using System.Collections.Generic;

namespace PVZGodotZP.Core.ZenGarden;

public sealed class ZenGardenValidationReport
{
    public bool Changed { get; internal set; }
    public int DroppedPlants { get; internal set; }
    public int RepairedFields { get; internal set; }
    public List<string> Diagnostics { get; } = new();
    public string Summary => $"changed={Changed} dropped={DroppedPlants} repaired={RepairedFields}";
}

/// <summary>
/// Persisted-state repair for C07/C17. Unrecoverable records are DROPPED with an explicit
/// diagnostic; safe scalar repairs are logged. Valid state is left reference-identical so
/// NormalizeDatabase does not mark the roster dirty on every load.
///
/// Drop rules: invalid seed, unknown Garden/Age/Need enum, illegal garden coordinate,
/// duplicate occupied slot, a second wheelbarrow plant, and entries beyond global 200.
/// Repair rules: canonical seed case, invalid DrawVariation -> Normal, feedingsPerGrow <=0
/// -> 3 and >5 -> 5, negative TimesFed/timestamps/Stinky position -> 0, schema -> 1.
/// Future timestamps are intentionally preserved for the runtime reset-to-zero rule.
/// </summary>
public static class ZenGardenValidator
{
    public static ZenGardenValidationReport Normalize(ZenGardenState? state)
    {
        var report = new ZenGardenValidationReport();
        if (state == null) return report;
        var changed = false;
        if (state.Schema != ZenGardenState.CurrentSchema)
        {
            state.Schema = ZenGardenState.CurrentSchema;
            changed = true;
            report.Diagnostics.Add("schema reset to 1");
        }

        var originalPlants = state.Plants;
        if (originalPlants == null)
        {
            originalPlants = new List<ZenPottedPlant>();
            state.Plants = originalPlants;
            changed = true;
            report.Diagnostics.Add("plants null -> empty");
        }
        var kept = new List<ZenPottedPlant>(Math.Min(originalPlants.Count, ZenGardenRules.MaxPottedPlants));
        var occupied = new HashSet<(GardenKind, int, int)>();
        var sawWheelbarrow = false;
        for (var i = 0; i < originalPlants.Count; i++)
        {
            var plant = originalPlants[i];
            if (plant == null)
            {
                report.DroppedPlants++;
                report.Diagnostics.Add($"plant[{i}] dropped: null");
                changed = true;
                continue;
            }
            if (kept.Count >= ZenGardenRules.MaxPottedPlants)
            {
                report.DroppedPlants++;
                report.Diagnostics.Add($"plant[{i}] dropped: global capacity 200 exceeded");
                changed = true;
                continue;
            }
            if (!ValidateFields(plant, $"plant[{i}]", report, ref changed))
            {
                report.DroppedPlants++;
                changed = true;
                continue;
            }
            if (!ZenGardenGrid.IsValidGrid(plant.Garden, plant.X, plant.Y))
            {
                report.DroppedPlants++;
                report.Diagnostics.Add($"plant[{i}] dropped: invalid garden/coordinate {plant.Garden}({plant.X},{plant.Y})");
                changed = true;
                continue;
            }
            if (plant.Garden == GardenKind.Wheelbarrow)
            {
                if (sawWheelbarrow)
                {
                    report.DroppedPlants++;
                    report.Diagnostics.Add($"plant[{i}] dropped: second wheelbarrow plant");
                    changed = true;
                    continue;
                }
                sawWheelbarrow = true;
            }
            if (!occupied.Add((plant.Garden, plant.X, plant.Y)))
            {
                report.DroppedPlants++;
                report.Diagnostics.Add($"plant[{i}] dropped: duplicate slot {plant.Garden}({plant.X},{plant.Y})");
                changed = true;
                continue;
            }
            kept.Add(plant);
        }
        if (!SameReferences(originalPlants, kept))
        {
            state.Plants = kept;
            changed = true;
        }

        var pending = state.PendingLegacyPlants;
        if (pending != null)
        {
            if (pending.Count == 0)
            {
                state.PendingLegacyPlants = null;
                changed = true;
            }
            else
            {
                var keptPending = new List<ZenPottedPlant>(pending.Count);
                for (var i = 0; i < pending.Count; i++)
                {
                    var plant = pending[i];
                    if (plant == null)
                    {
                        report.DroppedPlants++;
                        report.Diagnostics.Add($"pending[{i}] dropped: null");
                        changed = true;
                        continue;
                    }
                    if (kept.Count + keptPending.Count >= ZenGardenRules.MaxPottedPlants)
                    {
                        report.DroppedPlants++;
                        report.Diagnostics.Add($"pending[{i}] dropped: global capacity 200 exceeded");
                        changed = true;
                        continue;
                    }
                    if (!ValidateFields(plant, $"pending[{i}]", report, ref changed))
                    {
                        report.DroppedPlants++;
                        changed = true;
                        continue;
                    }
                    if (plant.Garden != GardenKind.Main || plant.X != -1 || plant.Y != -1)
                    {
                        plant.Garden = GardenKind.Main;
                        plant.X = -1;
                        plant.Y = -1;
                        changed = true;
                        report.RepairedFields++;
                        report.Diagnostics.Add($"pending[{i}] normalized to unplaced main overflow");
                    }
                    keptPending.Add(plant);
                }
                if (!SameReferences(pending, keptPending) || keptPending.Count == 0)
                {
                    state.PendingLegacyPlants = keptPending.Count == 0 ? null : keptPending;
                    changed = true;
                }
            }
        }

        if (state.HasWokenStinky && !state.HasSeenStinky)
        {
            state.HasSeenStinky = true;
            changed = true;
            report.RepairedFields++;
            report.Diagnostics.Add("hasWokenStinky implies hasSeenStinky");
        }
        if (state.LastStinkyChocolateTime < 0)
        {
            state.LastStinkyChocolateTime = 0;
            changed = true;
            report.RepairedFields++;
            report.Diagnostics.Add("negative lastStinkyChocolateTime -> 0");
        }
        if (state.StinkyPosX < 0)
        {
            state.StinkyPosX = 0;
            changed = true;
            report.RepairedFields++;
            report.Diagnostics.Add("negative stinkyPosX -> 0");
        }
        if (state.StinkyPosY < 0)
        {
            state.StinkyPosY = 0;
            changed = true;
            report.RepairedFields++;
            report.Diagnostics.Add("negative stinkyPosY -> 0");
        }

        if (state.PendingLegacyPlants is { Count: > 0 })
        {
            var promoted = ZenGardenRules.PromotePendingLegacyPlants(state);
            if (promoted > 0)
            {
                changed = true;
                report.Diagnostics.Add($"promoted {promoted} pending legacy plant(s) into open main slots");
            }
        }
        report.Changed = changed;
        return report;
    }

    private static bool SameReferences(List<ZenPottedPlant> original, List<ZenPottedPlant> kept)
    {
        if (original.Count != kept.Count) return false;
        for (var i = 0; i < kept.Count; i++) if (!ReferenceEquals(original[i], kept[i])) return false;
        return true;
    }

    private static bool ValidateFields(ZenPottedPlant plant, string label, ZenGardenValidationReport report, ref bool changed)
    {
        if (!ZenPlantCatalog.TryCanonicalSeed(plant.Seed, out var canonical))
        {
            report.Diagnostics.Add($"{label} dropped: invalid seed '{plant.Seed ?? "<null>"}'");
            return false;
        }
        if (!string.Equals(plant.Seed, canonical, StringComparison.Ordinal))
        {
            plant.Seed = canonical;
            changed = true;
            report.RepairedFields++;
            report.Diagnostics.Add($"{label} seed canonicalized to {canonical}");
        }
        if (!Enum.IsDefined(plant.Garden))
        {
            report.Diagnostics.Add($"{label} dropped: invalid garden {(int)plant.Garden}");
            return false;
        }
        if (!Enum.IsDefined(plant.Age))
        {
            report.Diagnostics.Add($"{label} dropped: invalid age {(int)plant.Age}");
            return false;
        }
        if (!Enum.IsDefined(plant.Need))
        {
            report.Diagnostics.Add($"{label} dropped: invalid need {(int)plant.Need}");
            return false;
        }
        if (!Enum.IsDefined(plant.DrawVariation))
        {
            plant.DrawVariation = DrawVariation.Normal;
            changed = true;
            report.RepairedFields++;
            report.Diagnostics.Add($"{label} invalid drawVariation -> NORMAL");
        }
        if (plant.FeedingsPerGrow < 1 || plant.FeedingsPerGrow > 5)
        {
            var repaired = plant.FeedingsPerGrow <= 0 ? 3 : 5;
            report.Diagnostics.Add($"{label} feedingsPerGrow {plant.FeedingsPerGrow} -> {repaired}");
            plant.FeedingsPerGrow = repaired;
            changed = true;
            report.RepairedFields++;
        }
        if (plant.TimesFed < 0)
        {
            plant.TimesFed = 0;
            changed = true;
            report.RepairedFields++;
            report.Diagnostics.Add($"{label} negative timesFed -> 0");
        }
        plant.LastWatered = RepairNegative(plant.LastWatered, $"{label} lastWatered", report, ref changed);
        plant.LastNeedFulfilled = RepairNegative(plant.LastNeedFulfilled, $"{label} lastNeedFulfilled", report, ref changed);
        plant.LastFertilized = RepairNegative(plant.LastFertilized, $"{label} lastFertilized", report, ref changed);
        plant.LastChocolate = RepairNegative(plant.LastChocolate, $"{label} lastChocolate", report, ref changed);
        return true;
    }

    private static long RepairNegative(long value, string label, ZenGardenValidationReport report, ref bool changed)
    {
        if (value >= 0) return value;
        changed = true;
        report.RepairedFields++;
        report.Diagnostics.Add($"{label} negative -> 0");
        return 0;
    }
}
