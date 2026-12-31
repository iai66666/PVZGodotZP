using System;
using System.Collections.Generic;

namespace PVZGodotZP.Core;

/// <summary>v1.1.3 task v113-firstaid pure rules. 1051 Board.cpp:2882 reads
/// mPurchases[STORE_ITEM_FIRSTAID] > 0; 2896-2900 (PUMPKINSHELL) and 2952-2959
/// (WALLNUT/TALLNUT) accept a replacement only when the existing plant is the same
/// mSeedType, mPlantHealth &lt; mPlantMaxHealth * 2 / 3 and not GETTING_GRABBED_BY_BUNGEE.
/// After ImitaterMorph (Plant.cpp 4452) an imitated plant is AddPlant(...targetSeed...,
/// SEED_IMITATER) so its mSeedType is the TARGET type; both normal and imitated copies
/// therefore compare by target type.</summary>
public static class FirstAidRules
{
    public const string StoreItemId = "FIRSTAID";
    public const string WallNut = "WALL_NUT";
    public const string TallNut = "TALL_NUT";
    public const string Pumpkin = "PUMPKIN";

    public static bool IsPurchased(IReadOnlyDictionary<string, int>? purchases)
    {
        if (purchases is null) return false;
        if (purchases.TryGetValue(StoreItemId, out var value)) return value > 0;
        foreach (var pair in purchases)
            if (string.Equals(pair.Key, StoreItemId, StringComparison.OrdinalIgnoreCase))
                return pair.Value > 0;
        return false;
    }

    public static bool IsWallNut(string? seedId) =>
        string.Equals(seedId, WallNut, StringComparison.OrdinalIgnoreCase);

    public static bool IsTallNut(string? seedId) =>
        string.Equals(seedId, TallNut, StringComparison.OrdinalIgnoreCase);

    public static bool IsPumpkin(string? seedId) =>
        string.Equals(seedId, Pumpkin, StringComparison.OrdinalIgnoreCase);

    public static bool IsAidReplacementTarget(string? seedId) =>
        IsWallNut(seedId) || IsTallNut(seedId) || IsPumpkin(seedId);

    /// <summary>1051 Board.cpp 2882/2896-2900/2952-2959. Integer math matches the source:
    /// existingHealth &lt; existingMaxHealth * 2 / 3.</summary>
    public static bool CanReplace(bool aidPurchased, string? plantingSeedId, string? existingSeedId,
        int existingHealth, int existingMaxHealth, bool existingGrabbedByBungee)
    {
        if (!aidPurchased || existingMaxHealth <= 0 || existingGrabbedByBungee) return false;
        if (!IsAidReplacementTarget(plantingSeedId)) return false;
        if (!string.Equals(plantingSeedId, existingSeedId, StringComparison.OrdinalIgnoreCase)) return false;
        return existingHealth < existingMaxHealth * 2 / 3;
    }
}
