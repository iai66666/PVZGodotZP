using System;
using System.Collections.Generic;

namespace PVZGodotZP.Core;

/// <summary>
/// r123 “重选上次卡牌” (reselect last cards).
/// Retail 1.0.0.1051 / PvZ-Portable have no such button (SeedChooserScreen ctor and
/// ButtonDepress were checked); the feature and its name follow the user's screenshot
/// and the Hybrid edition's public “重选上次卡牌 / 选卡记忆” notes. The rules here are pure
/// data and never look at a level id: the persisted list is the exact bank order that was
/// confirmed with Let's Rock. A reselect replays only the saved ids that are still in the
/// CURRENT chooser pool, in saved order, never duplicates a card already banked/in flight,
/// never invents a card that was not chosen last time, and never exceeds the current
/// required count. Fewer legal saved cards than slots simply leaves the rest for the
/// player (the r97 rule already lets a non-empty bank start).
/// </summary>
public static class SeedChooserMemory
{
    /// <summary>Seed bank hard cap (SimConstants.SeedBankCapacity): one profile keeps at most 10.</summary>
    public const int MaxSavedChoices = 10;

    /// <summary>Trim, drop empty tokens, de-dupe case-insensitively, preserve order, cap at <paramref name="cap"/>.</summary>
    public static List<string> Normalize(IReadOnlyList<string>? saved, int cap = MaxSavedChoices)
    {
        var result = new List<string>();
        if (saved == null || cap <= 0)
            return result;
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var raw in saved)
        {
            if (string.IsNullOrWhiteSpace(raw))
                continue;
            var id = raw.Trim();
            if (id.Length == 0 || !seen.Add(id))
                continue;
            result.Add(id);
            if (result.Count >= cap)
                break;
        }
        return result;
    }

    /// <summary>
    /// Ordered ids that a Reselect click would launch right now.
    ///   saved: last confirmed bank order (may be null/empty = no history);
    ///   pool:  the current chooser's candidate seed ids (already filtered by unlocks/policy);
    ///   alreadyChosen: bank order already selected (in flight counts as chosen — the
    ///                  original increments mSeedsInBank when the flight starts);
    ///   required: current chooser capacity (6..10).
    /// Returns a new list; empty when there is nothing legal/needed to pick.
    /// </summary>
    public static List<string> PlanReselect(IReadOnlyList<string>? saved, IReadOnlyList<string>? pool,
        IReadOnlyList<string>? alreadyChosen, int required)
    {
        var result = new List<string>();
        if (saved == null || pool == null || required <= 0)
            return result;
        var poolSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var raw in pool)
        {
            if (!string.IsNullOrWhiteSpace(raw))
                poolSet.Add(raw.Trim());
        }
        var chosen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (alreadyChosen != null)
        {
            foreach (var raw in alreadyChosen)
            {
                if (string.IsNullOrWhiteSpace(raw))
                    continue;
                var id = raw.Trim();
                if (poolSet.Contains(id))
                    chosen.Add(id);
            }
        }
        var slots = required - chosen.Count;
        if (slots <= 0)
            return result;
        foreach (var id in Normalize(saved))
        {
            if (!poolSet.Contains(id) || chosen.Contains(id))
                continue;
            result.Add(id);
            chosen.Add(id);
            if (result.Count >= slots)
                break;
        }
        return result;
    }
}
