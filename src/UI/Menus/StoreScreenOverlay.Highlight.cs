using System;
using Godot;
using PVZGodotZP.Core;
using PVZGodotZP.Data;

namespace PVZGodotZP.UI.Menus;

/// <summary>
/// r137: GOTY-faithful StoreScreen item icon highlight. Two findings from the original:
///   * LawnApp::Graphics::DrawImage passes (mColorizeImages ? mColor : Color::White) to Blt, so
///     the normal pass always draws in full colour; StoreScreen::DrawItemIcon's
///     SetColor(255,255,255,32) for STORE_ITEM_PACKET_UPGRADE only takes effect in the
///     highlight pass where ColorizeImages was switched on. Our old port applied alpha 32 in the
///     normal pass too (12.5% visible), and used 0.5 for hover - both wrong.
///   * the highlight pass is additive: DRAW_MODE_ADDITIVE, color white with alpha 96, except the
///     packet-upgrade icon overrides its own colour to alpha 32 before DrawImage.
/// A real GOTY 1.0.0.1051 reference screenshot (reference-capture/final/en_22_shop.png) confirms
/// the packet-upgrade stack is fully opaque there: sampled opaque icon pixels equal the source
/// texture (estimated alpha median 1.0). Other icons always draw Colors.White in the normal pass
/// and are therefore unaffected by the old alpha bug; their hover now also uses the additive
/// pass instead of the old 1.35x brightening approximation.
/// </summary>
public partial class StoreScreenOverlay
{
    public const float PacketUpgradeNormalAlpha = 1f;
    public const float PacketUpgradeHighlightAlpha = 32f / 255f;
    public const float OtherIconHighlightAlpha = 96f / 255f;

    private StoreAdditiveLayer? _additiveLayer;

    private void CreateAdditiveHighlightLayer()
    {
        _additiveLayer = new StoreAdditiveLayer
        {
            Name = "AdditiveHighlight", Position = Vector2.Zero, Size = new Vector2(StoreScreenWidth, StoreScreenHeight),
            ZIndex = 2, Material = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.Add },
            DrawAction = DrawAdditiveHighlight,
        };
        AddChild(_additiveLayer);
    }

    /// <summary>Alpha used by the additive highlight pass for one icon token.</summary>
    public static float HighlightAlphaForIcon(string icon) =>
        string.Equals(icon, "packetUpgrade", StringComparison.Ordinal) ? PacketUpgradeHighlightAlpha : OtherIconHighlightAlpha;

    /// <summary>v1.0.29 K03 (lead correction, 1051 ConstEnums.h): StoreItem enum 0..8 are the nine
    /// seed packets GATLING..IMITATER; DrawItem draws IMAGE_SEEDPACKETFLASH for those and the
    /// additive DrawItemIcon highlight for every non-seed item (enum >8). The port already
    /// flashed all icon="seed:*" entries; Imitater (enum 8, icon="imitaterSeed") was missing.</summary>
    public static bool UsesSeedPacketFlash(StoreItemDefinition item) =>
        item.Icon.StartsWith("seed:", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(item.Icon, "imitaterSeed", StringComparison.OrdinalIgnoreCase);

    /// <summary>True while the additive hover pass must paint the item in this slot.</summary>
    private bool AdditiveHighlightActive(out int slot, out StoreItemDefinition item)
    {
        slot = _hoverItemSlot;
        item = null!;
        if (_dialog != null || _buttonsLocked || _bubbleClickToContinue || !_hatchOpen || _hatchTicks > 0 || _storeTimeTicks < StoreInteractTicks)
            return false;
        if (slot < 0 || slot > 7)
            return false;
        var candidate = _catalog.ItemAt(_page, slot);
        if (candidate == null || UsesSeedPacketFlash(candidate))
            return false;
        if (GetStatus(candidate) != StoreItemStatus.Available)
            return false;
        item = candidate;
        return true;
    }

    private void DrawAdditiveHighlight(CanvasItem canvas)
    {
        if (_catalog == null || !AdditiveHighlightActive(out var slot, out var item))
            return;
        var pos = GetStorePosition(slot);
        var alpha = HighlightAlphaForIcon(item.Icon);
        var tint = new Color(1f, 1f, 1f, alpha);
        var x = pos.X;
        var y = pos.Y;
        switch (item.Icon)
        {
            case "packetUpgrade":
                AdditiveTexture(canvas, ItemTexture("Store_PacketUpgrade.png"), new Vector2(x - 7f, y + 7f), tint);
                break;
            case "poolCleaner": AdditiveTexture(canvas, ItemTexture("icon_poolcleaner.png"), new Vector2(x + 1f, y + 7f), tint); break;
            case "rake": AdditiveTexture(canvas, ItemTexture("icon_rake.png"), new Vector2(x - 5f, y + 10f), tint); break;
            case "roofCleaner": AdditiveTexture(canvas, ItemTexture("icon_roofcleaner.png"), new Vector2(x, y + 28f), tint); break;
            case "firstAid": AdditiveTexture(canvas, ItemTexture("Store_FirstAidWallnutIcon.png"), new Vector2(x - 1f, y + 13f), tint); break;
            case "mushroomGarden": AdditiveTexture(canvas, ItemTexture("Store_MushroomGardenIcon.png"), new Vector2(x - 8f, y + 2f), tint); break;
            case "aquariumGarden": AdditiveTexture(canvas, ItemTexture("Store_AquariumGardenIcon.png"), new Vector2(x - 8f, y + 2f), tint); break;
            case "treeOfWisdom": AdditiveTexture(canvas, ItemTexture("Store_TreeOfWisdomIcon.png"), new Vector2(x - 8f, y + 2f), tint); break;
            case "treeFood": AdditiveTexture(canvas, ItemTexture("TreeFood.png"), new Vector2(x - 8f, y - 2f), tint); break;
            case "stinky": AdditiveTexture(canvas, ItemTexture("reanim:Stinky_turn3.png"), new Vector2(x - 24f, y + 14f), tint); break;
            case "goldWateringCan": AdditiveTexture(canvas, ItemTexture("WateringCanGold.png"), new Vector2(x - 14f, y - 4f), tint); break;
            case "fertilizer": AdditiveTexture(canvas, ItemTexture("Fertilizer.png"), new Vector2(x - 11f, y - 2f), tint); break;
            case "phonograph": AdditiveTexture(canvas, ItemTexture("Phonograph.png"), new Vector2(x - 12f, y + 3f), tint); break;
            case "bugSpray": AdditiveTexture(canvas, ItemTexture("bug_spray.png"), new Vector2(x - 12f, y + 3f), tint); break;
            case "gardenGlove": AdditiveTexture(canvas, ItemTexture("Zen_GardenGlove.png"), new Vector2(x - 12f, y + 3f), tint); break;
            case "wheelBarrow": AdditiveTexture(canvas, ItemTexture("Zen_WheelBarrow.png"), new Vector2(x - 12f, y + 3f), tint); break;
        }
    }

    private static void AdditiveTexture(CanvasItem canvas, Texture2D? texture, Vector2 position, Color tint)
    {
        if (texture != null)
            canvas.DrawTexture(texture, position, tint);
    }
}