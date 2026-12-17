using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Godot;
using PVZGodotZP.Data;

namespace PVZGodotZP.UI.Menus;

/// <summary>
/// r67 dev/test fixture for the store. Normal launches never touch this: only the explicit
/// --startup-shop-preview[=variant] command-line switch redirects PVZ_PROFILE_PATH to a dedicated
/// user://shop_preview_profile.json (never the real profile.json) so the lead can open the real
/// main menu and the real Shop before 3-4 is playable. Purchases persist in the preview file across
/// launches (reload acceptance). --startup-shop-preview-reset recreates the variant from scratch.
///
/// Variants:
///   finished (default) : Level 50, AdventureFinished, 99999 coins, regular plants unlocked, nothing bought
///   level25            : Level 25, not finished, 1500 coins           -> just-unlocked store, page 1 only
///   level42            : Level 42, not finished, 99999 coins          -> pages 1-2
///   level45            : Level 45, not finished, 99999 coins          -> pages 1-3
///   all                : finished + TREE_OF_WISDOM=1, TREE_FOOD=1005, MUSHROOM_GARDEN=1
///                        (the post-tree-visit fixture state; every shelf item is then purchasable)
/// </summary>
public static class StorePreviewFixture
{
    public const string FixtureRelativePath = "user://shop_preview_profile.json";
    public const string DefaultVariant = "finished";

    public static string FixturePath => ProjectSettings.GlobalizePath(FixtureRelativePath);

    public static string NormalizeVariant(string? raw)
    {
        var value = (raw ?? string.Empty).Trim().ToLowerInvariant();
        return value switch
        {
            "level25" or "25" or "unlocked" => "level25",
            "level42" or "42" => "level42",
            "level45" or "45" => "level45",
            "all" or "shelves" or "full" => "all",
            _ => DefaultVariant,
        };
    }

    private static string FixtureName(string variant) => variant switch
    {
        "level25" => "ShopLevel25",
        "level42" => "ShopLevel42",
        "level45" => "ShopLevel45",
        "all" => "ShopAll",
        _ => "ShopFinished",
    };

    /// <summary>Create/reuse the fixture and redirect this process at it. Never called without the flag.</summary>
    public static void Prepare(string? rawVariant, bool reset)
    {
        var variant = NormalizeVariant(rawVariant);
        var name = FixtureName(variant);
        var path = FixturePath;
        var directory = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(directory))
            Directory.CreateDirectory(directory);
        OS.SetEnvironment("PVZ_PROFILE_PATH", path);
        var existing = UserProfileStore.GetCurrentProfile();
        if (!reset && existing != null && string.Equals(existing.Name, name, StringComparison.OrdinalIgnoreCase))
        {
            GD.Print($"SHOP preview fixture reused path={path} variant={variant} name={existing.Name} coins={existing.Coins} " +
                     $"purchases={existing.Purchases} storeKeys={existing.StorePurchases.Count}");
            return;
        }
        if (File.Exists(path))
            File.Delete(path);
        var profile = UserProfileStore.LoadOrCreate(newProfileName: name);
        profile.Name = name;
        profile.Purchases = 0;
        profile.StorePurchases = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        profile.Unlocks = new List<string>();
        switch (variant)
        {
            case "level25":
                profile.Level = 25; profile.AdventureFinished = false; profile.Coins = 1500;
                break;
            case "level42":
                profile.Level = 42; profile.AdventureFinished = false; profile.Coins = 99999;
                break;
            case "level45":
                profile.Level = 45; profile.AdventureFinished = false; profile.Coins = 99999;
                break;
            case "all":
                profile.Level = 50; profile.AdventureFinished = true; profile.Coins = 99999;
                FillFinishedUnlocks(profile);
                profile.StorePurchases["TREE_OF_WISDOM"] = 1;
                profile.StorePurchases["TREE_FOOD"] = 1005;
                profile.StorePurchases["MUSHROOM_GARDEN"] = 1;
                break;
            default:
                profile.Level = 50; profile.AdventureFinished = true; profile.Coins = 99999;
                FillFinishedUnlocks(profile);
                break;
        }
        profile.CoinsEarnedTotal = Math.Max(profile.CoinsEarnedTotal, profile.Coins);
        UserProfileStore.Save(profile);
        GD.Print($"SHOP preview fixture created path={path} variant={variant} name={profile.Name} level={profile.Level} " +
                 $"finished={profile.AdventureFinished} coins={profile.Coins} unlocks={profile.Unlocks.Count}");
    }

    private static void FillFinishedUnlocks(UserProfile profile)
    {
        try
        {
            // The original finished-adventure profile has all 40 regular seeds; the 9 store plants are bought.
            var data = GameDataLoader.LoadEmbedded();
            foreach (var plant in data.Plants.Where(plant => plant.SeedIndex < 40).OrderBy(plant => plant.SeedIndex))
                if (!profile.Unlocks.Contains(plant.Id, StringComparer.OrdinalIgnoreCase))
                    profile.Unlocks.Add(plant.Id);
        }
        catch (Exception exception)
        {
            GD.PushWarning("SHOP preview fixture could not fill regular seed unlocks: " + exception.Message);
        }
    }
}
