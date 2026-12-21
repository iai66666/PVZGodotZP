using System;
using System.Collections.Generic;
using System.Globalization;

namespace PVZGodotZP.Core;

/// <summary>
/// r139: pure rules for the optional plant/zombie health readout. No Godot types live here so
/// the exact text contract and the display gating can be unit-tested headlessly.
///
/// Text contract (user example, CN):
///   plant      -> "200/300"
///   zombie     -> shield (class 2) first, helmet (class 1) second, body last:
///                 "二类：xxx/xxx" + newline + "一类：xxx/xxx" + newline + "270/270"
/// A zero/max-zero armor pool is omitted, so a plain zombie is just "270/270" and a conehead
/// is "一类：xxx/xxx\n270/270". EN uses the same order with "Class 2: " / "Class 1: ".
///
/// Layer contract: in Godot a CanvasItem child with ZIndex=0 and ZAsRelative=true has the
/// SAME effective ZIndex as its Actor parent. Equal-Z CanvasItems are ordered by scene-tree
/// preorder, so appending the label as the LAST child of its own Actor makes it draw in the
/// slot immediately above that actor's whole visual subtree:
///   ... actor (same-Z visuals, label) ... then any later same-Z actor, then the next Z band.
/// There is no integer ZIndex between plant row*10+0 and zombie row*10+1, nor between
/// zombie +1 and the mower/hit/projectile +2 band, so a label must never add +1 to its
/// parent's ZIndex. Following the host actor (ActorRenderOrderRules.BattleZIndex) also makes
/// a raised Squash label rise with it to row*10+3 while remaining below the +4 dust layer.
/// </summary>
public static class HealthOverlayRules
{
    /// <summary>Label CanvasItem.ZIndex relative to its Actor parent (same effective Z, later in tree).</summary>
    public const int HostRelativeZIndex = 0;
    public const string NodeName = "HealthOverlayLabel";

    public const string ChineseHelmetPrefix = "一类："; // full-width colon U+FF1A, exactly as requested
    public const string ChineseShieldPrefix = "二类：";
    public const string EnglishHelmetPrefix = "Class 1: ";
    public const string EnglishShieldPrefix = "Class 2: ";

    /// <summary>Logical pixels between the actor's visual ink top and the bottom of the health block.</summary>
    public const float HeadGapLogical = 3f;
    /// <summary>Logical pixels from the top of the 800x600 content to the first fully free line below the seed-bank / menu HUD (SeedBank.png is 87 px tall at y=0).</summary>
    public const float SafeTopLogical = 90f;
    /// <summary>Logical pixels from the top of the 800x600 content to the last content scanline allowed for a label.</summary>
    public const float SafeBottomLogical = 596f;
    public const float SafeLeftLogical = 2f;
    public const float SafeRightLogical = 798f;

    /// <summary>Effective CanvasItem ZIndex of a health label whose host Actor has <paramref name="hostEffectiveZ"/>.</summary>
    public static int OverlayEffectiveZForHost(int hostEffectiveZ) => hostEffectiveZ + HostRelativeZIndex;

    /// <summary>Invariant-culture non-negative whole number (no decimals, no locale digits).</summary>
    public static string FormatWhole(int value) =>
        (value < 0 ? 0 : value).ToString(CultureInfo.InvariantCulture);

    public static string FormatPair(int current, int max) =>
        FormatWhole(current) + "/" + FormatWhole(max);

    /// <summary>Armor is shown only while it is really present: both current health and max must be positive.</summary>
    public static bool ShowsArmor(int current, int max) => current > 0 && max > 0;

    public static string[] BuildPlantLines(int current, int max) =>
        new[] { FormatPair(current, max) };

    /// <summary>Lines are ordered TOP to BOTTOM: class-2 shield, class-1 helmet, body.</summary>
    public static string[] BuildZombieLines(
        int bodyHealth, int bodyMaxHealth,
        int helmetHealth, int helmetMaxHealth,
        int shieldHealth, int shieldMaxHealth,
        bool chinese)
    {
        var lines = new List<string>(3);
        if (ShowsArmor(shieldHealth, shieldMaxHealth))
            lines.Add((chinese ? ChineseShieldPrefix : EnglishShieldPrefix) + FormatPair(shieldHealth, shieldMaxHealth));
        if (ShowsArmor(helmetHealth, helmetMaxHealth))
            lines.Add((chinese ? ChineseHelmetPrefix : EnglishHelmetPrefix) + FormatPair(helmetHealth, helmetMaxHealth));
        lines.Add(FormatPair(bodyHealth, bodyMaxHealth));
        return lines.ToArray();
    }

    /// <summary>
    /// A label exists only for a live, non-preview battle plant/zombie, and only while its own kind
    /// is switched on. Zero body health (or RemoveRequested/Dying, folded into isAlive) hides it.
    /// </summary>
    public static bool ShouldShow(
        bool isPlant, bool isZombie, bool isAlive, bool isPreview, bool hostVisible,
        bool plantDisplayEnabled, bool zombieDisplayEnabled, int bodyHealth)
    {
        if (!isAlive || isPreview || !hostVisible || bodyHealth <= 0) return false;
        if (isPlant == isZombie) return false; // kinds are exclusive; corrupt both/neither never shows
        return isPlant ? plantDisplayEnabled : zombieDisplayEnabled;
    }
}
