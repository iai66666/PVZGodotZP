using System;
using System.Collections.Generic;
using System.Globalization;
using PVZGodotZP.Actors;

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
/// r141 row-layer nodes, revised R145 follow-up for global plant projectiles:
///   Every battle row still owns TWO dedicated CanvasItems that are direct children of EntityRoot
///   (z=5), but health is now a GLOBAL TOP band because all plant bullets (r145) share global z579
///   relative / eff584 and must be below every plant health label, not only the top row's:
///     HealthOverlayPlantLayer_{row}  ZIndex = 583 rel / eff588 (all rows share plant-kind band)
///     HealthOverlayZombieLayer_{row} ZIndex = 584 rel / eff589 (one above all plant health)
///   Labels remain children of their row/kind nodes (local z=0). This is strictly above every
///   plant/zombie core, mower/hit effect, all plant-projectile bodies (FIRE_PEA/lobbed at rel579/
///   eff584), and dust/raised Squash. It stays below top-row fwoosh/fire impact rel585/eff590,
///   HighestBoardZ590, CursorPreview/TopParticle591, Fog593, AboveFog594 and Hud/TopUi595 (pause
///   higher). Same-kind rows share a z; row tree order resolves rare cross-row overlaps. Nothing
///   is clamped to a HUD safe line: labels remain centred on actor bodies and may overlap each
///   other or HUD area (HUD remains above by z, as before).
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

    /// <summary>R145 follow-up: global plant-health band relative to EntityRoot (583); every
    /// row shares it so all rows clear the global plant-projectile tier rel579.</summary>
    public static int PlantHealthLayerZ(int row) => RowBandZ.GlobalPlantHealth(row);
    /// <summary>R145 follow-up: coordinated global zombie-health band (584), exactly one above
    /// plant health for every row, still below fwoosh/preview/Fog/HUD.</summary>
    public static int ZombieHealthLayerZ(int row) => RowBandZ.GlobalZombieHealth(row);
    public static int PlantHealthEffectiveZ(int row) => EntityRootEffectiveZ + PlantHealthLayerZ(row);
    public static int ZombieHealthEffectiveZ(int row) => EntityRootEffectiveZ + ZombieHealthLayerZ(row);
    public static int SameRowCoreTopZ(int row) => RowBandZ.At(row, SameRowCoreTopOffset);
    /// <summary>Next row's first board-band slot: (row+1)*100-10 = row*100+90 (ice/crater for that next row).</summary>
    public static int NextRowFirstBoardSlotZ(int row) => RowBandZ.Ice(row + 1);
    public static int NextRowPlantZ(int row) => RowBandZ.Plant(row + 1);
    public static int NextRowZombieZ(int row) => RowBandZ.ZombieBody(row + 1);
    public static int NextRowProjectileZ(int row) => RowBandZ.Projectile(row + 1);
    public static bool HasNextRow(int row) => row >= 0 && row < MaxRows - 1;

    /// <summary>R145 follow-up: both global health bands (plant eff588, zombie eff589) sit
    /// strictly above every plant-projectile body rel579 (eff584) and below HUD/TopUi eff595.</summary>
    public static bool AboveAllPlantProjectiles(int row) =>
        row >= 0 && row < MaxRows &&
        PlantHealthLayerZ(row) > ProjectileRowLayerRules.GlobalPlantProjectileZ &&
        ZombieHealthLayerZ(row) > ProjectileRowLayerRules.GlobalPlantProjectileZ;

    /// <summary>Both health bands remain below top-row fwoosh/fire impact rel585 and preview/HUD.</summary>
    public static bool BelowTopEffectsAndHud(int row) =>
        row >= 0 && row < MaxRows &&
        ZombieHealthLayerZ(row) < RowBandZ.HighestEffect(MaxRows - 1) &&
        ZombieHealthLayerZ(row) + EntityRootEffectiveZ < 595;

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

    // v1.0.0 health-anchor: whole-body throw-arm plants (投手). Their live silhouette AABB is swept by
    // the animated arm/basket, so a centroid of that ink makes the number chase the arm. Pin the
    // readout to the 80x80 cell's body core instead (expressed in the neutral actor/sprite space).
    public const float PlantBodyCoreCenterX = 40f;
    public const float PlantBodyCoreCenterY = 40f;

    /// <summary>v1.0.0: only the four lobbed-thrower plants are moved to the fixed body-core anchor.
    /// Cattail keeps its own R156 root anchor in Actor (not touched by this rule).</summary>
    public static bool UsesStablePultBodyCoreAnchor(string? legacyId) =>
        legacyId?.ToUpperInvariant() switch
        {
            "CABBAGE_PULT" or "KERNEL_PULT" or "MELON_PULT" or "WINTER_MELON" => true,
            _ => false,
        };

    /// <summary>v1.0.6: GARLIC's own idle animation contains the Garlic_stink track (keyframes 10..15:
    /// a 19x60 wisp rising -9.8..-34.8px above the bulb). The current-frame ink AABB includes that
    /// track, so its centre floats up/down through the whole grossout. Anchor only GARLIC's readout
    /// to the same fixed 80x80 body core; no other plant is added by this rule.</summary>
    public static bool UsesStableGarlicBodyCoreAnchor(string? legacyId) =>
        string.Equals(legacyId, "GARLIC", StringComparison.OrdinalIgnoreCase);

    /// <summary>v1.0.7: ALL plants use a stable body anchor instead of the live-ink AABB centre.
    /// Only zombies keep the live-ink path (including their existing edge clamp).</summary>
    public static bool UsesStablePlantBodyCoreAnchor(ActorKind kind) => kind == ActorKind.Plant;

    /// <summary>v1.0.7: the legacy fixed 80x80 cell-core subset keeps its already-shipped anchor:
    /// the four pults + GARLIC use (40,40); CATTAIL keeps its R156 (40,40) root anchor. Every
    /// other plant caches the centre of its initial idle ink AABB as its own body core. This is
    /// what lets different plant heights/shapes keep their own centre instead of a uniform 40,40.</summary>
    public static bool UsesFixedCellCoreAnchor(string? legacyId) =>
        UsesStablePultBodyCoreAnchor(legacyId) || UsesStableGarlicBodyCoreAnchor(legacyId) ||
        string.Equals(legacyId, "CATTAIL", StringComparison.OrdinalIgnoreCase);

    /// <summary>v1.0.0: the Bungee carrier (Diving / DivingScreaming / Rising while its mAltitude is
    /// positive) and its still-carried sky-drop cargo (BungeeDropImmune) are drawn at mPosY - mAltitude.
    /// They can therefore start thousands of pixels above the visible viewport. Grounded phases
    /// (AtBottom / Grabbing at altitude 0, and the tick a falling Bungee reaches the ground) keep the
    /// normal live-ink anchor and edge clamp.</summary>
    public static bool IsBungeeAirborneForHealthOverlay(bool isBungeeZombie, float altitude, bool bungeeDropImmune) =>
        bungeeDropImmune || (isBungeeZombie && altitude > 0f);

    /// <summary>The block rectangle (centre +/- half extents, matching label ink including outline) overlaps
    /// the visible content area. leftLimit/rightLimit are the host's live span limits and already include
    /// ScreenEdgeMarginLogical; top/bottom use the same 2..598 limits as the r141 clamp.</summary>
    public static bool LabelOverlapsVisibleArea(float centerX, float centerY, float halfWidth, float halfHeight,
        float leftLimit, float rightLimit) =>
        centerX + halfWidth >= leftLimit && centerX - halfWidth <= rightLimit &&
        centerY + halfHeight >= DefaultTopLimit && centerY - halfHeight <= DefaultBottomLimit;

    /// <summary>v1.0.0 health block placement. Normal actors keep the r141 anti-offscreen clamp.
    /// actualScreenPosition is the Bungee-in-air path: never clamp its real position (that produced
    /// the top-right ghost before it entered the screen); the block is visible only while its own
    /// rectangle overlaps the live visible area. Returns the raw position even when hidden so the
    /// next sync can reveal it without a jump.</summary>
    public static HealthLabelPlacement PlaceHealthLabel(
        float anchorX, float anchorY, float halfWidth, float halfHeight,
        float leftLimit, float rightLimit, bool actualScreenPosition)
    {
        if (!(rightLimit - leftLimit > 1f))
        {
            leftLimit = DefaultLeftLimit;
            rightLimit = DefaultRightLimit;
        }
        if (actualScreenPosition)
            return new HealthLabelPlacement(anchorX, anchorY,
                LabelOverlapsVisibleArea(anchorX, anchorY, halfWidth, halfHeight, leftLimit, rightLimit));
        var minCenterX = leftLimit + halfWidth;
        var maxCenterX = MathF.Max(minCenterX, rightLimit - halfWidth);
        var minCenterY = DefaultTopLimit + halfHeight;
        var maxCenterY = MathF.Max(minCenterY, DefaultBottomLimit - halfHeight);
        return new HealthLabelPlacement(
            Math.Clamp(anchorX, minCenterX, maxCenterX),
            Math.Clamp(anchorY, minCenterY, maxCenterY),
            true);
    }
}

/// <summary>v1.0.0: resolved health block centre and whether the block should be visible at all.</summary>
public readonly record struct HealthLabelPlacement(float CenterX, float CenterY, bool Visible);
