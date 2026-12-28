using System;
using System.Collections.Generic;
using Godot;
using PVZGodotZP.Core;
using PVZGodotZP.Core.ZenGarden;

namespace PVZGodotZP.UI.Menus;

/// <summary>UserProfile-side one-time adapter for the pure C08-C10 migration rules.</summary>
public static class ZenGardenMigration
{
    /// <summary>
    /// Idempotent: a non-null profile.ZenGarden is the sentinel and causes no changes.
    /// Legacy fields are cleared only after a migration actually ran, so a pre-existing
    /// state is never inferred from or overwritten by old counters.
    /// </summary>
    public static ZenGardenMigrationResult Apply(UserProfile profile, IZenClock? clock = null)
    {
        ArgumentNullException.ThrowIfNull(profile);
        profile.StorePurchases ??= new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var result = ZenGardenMigrationRules.Apply(profile.Id, profile.ZenGarden, profile.StorePurchases,
            profile.VasebreakerPottedPlants, profile.VasebreakerChocolateCount);
        if (result.StateCreated) profile.ZenGarden = result.State;
        if (result.ClearLegacyCounters)
        {
            profile.VasebreakerPottedPlants = null;
            profile.VasebreakerChocolateCount = null;
        }
        if (result.Migrated || result.ClearLegacyCounters)
        {
            GD.Print($"ZENMIGRATE profileId={profile.Id} migrated={result.Migrated} stateCreated={result.StateCreated} " +
                     $"legacyPlants={result.LegacyPlantsRequested} inGarden={result.State?.Plants.Count ?? 0} " +
                     $"overflow={result.State?.PendingLegacyPlants?.Count ?? 0} slotsCompensated={result.LegacySlotsCompensated} " +
                     $"chocolateRaw={result.ChocolateRawAfter} detail=[{string.Join("; ", result.Diagnostics)}]");
        }
        return result;
    }
}

/// <summary>
/// Thin convenience wrappers for scene/store call sites. They mutate the supplied profile
/// and never save; call UserProfileStore.Save(profile) after the complete transaction.
/// </summary>
public static class ZenGardenProfiles
{
    public static ZenGardenState EnsureState(UserProfile profile)
    {
        ArgumentNullException.ThrowIfNull(profile);
        return profile.ZenGarden ??= new ZenGardenState();
    }

    public static ZenGardenValidationReport Normalize(UserProfile profile)
    {
        ArgumentNullException.ThrowIfNull(profile);
        return ZenGardenValidator.Normalize(profile.ZenGarden);
    }

    public static ZenInventoryView GetInventory(UserProfile? profile) =>
        ZenInventoryView.Read(profile?.StorePurchases);

    /// <summary>Lazily creates the nullable ZenGarden tree, then uses the pure 200/32 capacity-checked add.</summary>
    public static int AddPottedPlantToMain(UserProfile profile, ZenPottedPlant spec, Mt19937 rng, bool daveSpeaking = false)
    {
        ArgumentNullException.ThrowIfNull(profile);
        return ZenGardenRules.AddPottedPlantToMain(EnsureState(profile), spec, rng, daveSpeaking);
    }

    public static bool IsZenGardenFull(UserProfile? profile, bool includeDroppedPresents, int droppedPresentCount = 0) =>
        ZenGardenLootRules.IsZenGardenFull(profile?.ZenGarden, includeDroppedPresents, droppedPresentCount);

    public static bool CanDropPottedPlantLoot(UserProfile profile, int droppedPresentCount = 0)
    {
        ArgumentNullException.ThrowIfNull(profile);
        return ZenGardenLootRules.CanDropPottedPlantLoot(profile.AdventureFinished, profile.ZenGarden, droppedPresentCount);
    }

    public static bool CanDropChocolate(UserProfile? profile) =>
        ZenGardenLootRules.CanDropChocolate(profile?.StorePurchases);

    /// <summary>Coin::Collect chocolate inventory mutation only; does not touch wallet or save.</summary>
    public static ZenChocolateAddResult AddChocolate(UserProfile profile)
    {
        ArgumentNullException.ThrowIfNull(profile);
        profile.StorePurchases ??= new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        return ZenInventoryRules.AddChocolate(profile.StorePurchases);
    }

    /// <summary>K08: a purchased Tree of Wisdom (nonzero store value) implies at least record 1.</summary>
    internal static bool EnsureTreeOfWisdomRecordForPurchasedTree(UserProfile profile)
    {
        if (ZenStoreIds.GetRaw(profile.StorePurchases, ZenStoreIds.TreeOfWisdom) <= 0) return false;
        profile.ChallengeRecords ??= new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        const string canonical = ZenStoreIds.TreeOfWisdomRecordKey;
        var best = 0;
        var hasCanonical = false;
        var stale = new List<string>();
        foreach (var pair in profile.ChallengeRecords)
        {
            if (!string.Equals(pair.Key, canonical, StringComparison.OrdinalIgnoreCase)) continue;
            best = Math.Max(best, pair.Value);
            if (string.Equals(pair.Key, canonical, StringComparison.Ordinal)) hasCanonical = true;
            else stale.Add(pair.Key);
        }
        var next = Math.Max(1, best);
        var changed = false;
        foreach (var key in stale) { profile.ChallengeRecords.Remove(key); changed = true; }
        if (!hasCanonical || !profile.ChallengeRecords.TryGetValue(canonical, out var current) || current != next)
        {
            profile.ChallengeRecords[canonical] = next;
            changed = true;
        }
        return changed;
    }
}
