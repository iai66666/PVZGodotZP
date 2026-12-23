using System;
using System.Collections.Generic;
using System.Globalization;

namespace PVZGodotZP.Core;

/// <summary>
/// r139/r141: pure rules for the optional plant/zombie health readout. No Godot types live here so
/// the exact text contract, gating, font scale and row-layer z-order can be unit-tested headlessly.
///
/// Text contract (user example, CN):
///   plant      -> "200/300"
///   zombie     -> shield (class 2) first, helmet (class 1) second, body last:
///                 "二类：xxx/xxx" + newline + "一类：xxx/xxx" + newline + "270/270"
/// A zero/max-zero armor pool is omitted, so a plain zombie is just "270/270" and a conehead
/// is "一类：xxx/xxx\n270/270". EN uses the same order with "Class 2: " / "Class 1: ".
///
/// r141 row-layer contract (replaces r139's per-actor child label):
///   Every battle row owns TWO dedicated CanvasItems that are direct children of EntityRoot(z=5):
///     HealthOverlayPlantLayer_{row}  ZIndex = row*10 + 5  -> effective 10 + row*10
///     HealthOverlayZombieLayer_{row} ZIndex = row*10 + 6  -> effective 11 + row*10
///   Labels are children of those layer nodes (local ZIndex=0), so ALL health texts of a row share
///   one band independent of Actor tree order. Above the row's whole core and effects up to dust:
///     plant actor row*10+0, zombie +1, mower/hit/projectile +2, raised Squash/grave-rise +3, dust +4
///   Plant HP layer (+5) is above every one of them; zombie HP layer (+6) is one slot above plant HP.
///   +7 is the next row's first ground/ice/crater slot ((row+1)*10-3) and +8 is fwoosh/fire impact,
///   so +5/+6 also keeps those existing higher effects above the readout. Next row's real plant
///   (+10 rel), zombie (+11) and projectile (+12) are all above both health layers.
///   Row 5 (last board row) tops out at effective 60 (plant) / 61 (zombie), still below
///   HighestBoardZ 63, CursorPreview 64, HUD 65 and pause. Nothing is clamped to a HUD safe line:
///   labels are drawn centred on the actor body and may legitimately overlap each other or HUD area
///   (the HUD remains above by z, as before); overlapping labels are never moved or skipped.
///
/// Text size is one step smaller than the FPS/TPS readout: the same face/colour pages are drawn at
/// 0.8 logical glyph scale with a 1 logical-pixel outline (outline offsets are NOT scaled down).
/// </summary>
public static class HealthOverlayRules
{
    public const int RowStride = RowBandZ.Stride;
    /// <summary>LevelLayerZ.EntityRoot = 5 (Core cannot reference the Level assembly).</summary>
    public const int EntityRootEffectiveZ = 5;
    public const int PlantHealthLayerOffset = RowBandZ.PlantHealthLayerOffset;
    public const int ZombieHealthLayerOffset = RowBandZ.ZombieHealthLayerOffset;
    public const int SameRowCoreTopOffset = RowBandZ.DustSlot; // all core actors/proj/mower/hit/particle/dust below health
    public const int RaisedSquashOffset = RowBandZ.ParticleSlot; // r124 rising/falling Squash + grave-rise particles
    public const int DustOffset = RowBandZ.DustSlot;           // stage/dust particles
    public const int HighestOwnRowEffectOffset = RowBandZ.HighestRowOffset; // fwoosh / fire impact
    public const string PlantHealthLayerPrefix = "HealthOverlayPlantLayer_";
    public const string ZombieHealthLayerPrefix = "HealthOverlayZombieLayer_";
    public const int MaxRows = BoardGeometry.MaxRows;

    public const string NodeName = "HealthOverlayLabel";
    public const string ChineseHelmetPrefix = "一类："; // full-width colon U+FF1A, exactly as requested
    public const string ChineseShieldPrefix = "二类：";
    public const string EnglishHelmetPrefix = "Class 1: ";
    public const string EnglishShieldPrefix = "Class 2: ";

    /// <summary>r141: health glyph scale relative to the r139/FPS-TPS face size (one size smaller).</summary>
    public const float HealthTextScale = 0.8f;
    /// <summary>Outline is 1 logical pixel regardless of glyph scale (drawn as explicit offsets).</summary>
    public const int OutlinePixelsLogical = 1;
    public const float LineGapLogical = 2f;
    public const float ContentWidth = 800f;
    public const float ContentHeight = 600f;
    /// <summary>Only anti-offscreen edge clamp; there is NO HUD SafeTop clamp in r141.</summary>
    public const float ScreenEdgeMarginLogical = 2f;
    public const float DefaultLeftLimit = ScreenEdgeMarginLogical;
    public const float DefaultRightLimit = ContentWidth - ScreenEdgeMarginLogical;
    public const float DefaultTopLimit = ScreenEdgeMarginLogical;
    public const float DefaultBottomLimit = ContentHeight - ScreenEdgeMarginLogical;

    public static string PlantHealthLayerName(int row) => PlantHealthLayerPrefix + row;
    public static string ZombieHealthLayerName(int row) => ZombieHealthLayerPrefix + row;

    /// <summary>ZIndex of the plant health row layer RELATIVE to EntityRoot (add EntityRootEffectiveZ=5 for CanvasItem effective z).</summary>
    public static int PlantHealthLayerZ(int row) => RowBandZ.PlantHealth(row);
    /// <summary>ZIndex of the zombie health row layer RELATIVE to EntityRoot.</summary>
    public static int ZombieHealthLayerZ(int row) => RowBandZ.ZombieHealth(row);
    public static int PlantHealthEffectiveZ(int row) => EntityRootEffectiveZ + PlantHealthLayerZ(row);
    public static int ZombieHealthEffectiveZ(int row) => EntityRootEffectiveZ + ZombieHealthLayerZ(row);
    public static int SameRowCoreTopZ(int row) => RowBandZ.At(row, SameRowCoreTopOffset);
    /// <summary>Next row's first board-band slot: (row+1)*100-10 = row*100+90 (ice/crater for that next row).</summary>
    public static int NextRowFirstBoardSlotZ(int row) => RowBandZ.Ice(row + 1);
    public static int NextRowPlantZ(int row) => RowBandZ.Plant(row + 1);
    public static int NextRowZombieZ(int row) => RowBandZ.ZombieBody(row + 1);
    public static int NextRowProjectileZ(int row) => RowBandZ.Projectile(row + 1);
    public static bool HasNextRow(int row) => row >= 0 && row < MaxRows - 1;

    /// <summary>Both health layers are above every same-row plant/zombie/mower/hit/projectile, raised Squash and dust.</summary>
    public static bool AboveSameRowCoreAndDust(int row) =>
        row >= 0 && row < MaxRows &&
        PlantHealthLayerZ(row) > RowBandZ.Dust(row) &&
        ZombieHealthLayerZ(row) > RowBandZ.Dust(row);

    /// <summary>Both health layers stay below the next row's lowest ground slot and therefore below all next-row core actors.</summary>
    public static bool BelowNextRowGroundAndCore(int row) =>
        row >= 0 && row < MaxRows &&
        ZombieHealthLayerZ(row) < NextRowFirstBoardSlotZ(row) &&
        ZombieHealthLayerZ(row) < NextRowPlantZ(row);

    /// <summary>Zombie-layer text is always one slot above the plant-layer text in the same row.</summary>
    public static bool ZombieAbovePlant(int row) => ZombieHealthLayerZ(row) > PlantHealthLayerZ(row);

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
