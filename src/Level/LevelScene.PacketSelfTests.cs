using System;
using System.Linq;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.UI.Menus;

namespace PVZGodotZP.Level;

/// <summary>v1.0.29 seed packet regression assertions (K01/K03 data-driven; K02/K04 are
/// covered by the real-1x V129PacketProbe captures in docs/evidence/v1.0.29/seedpackets).</summary>
public partial class LevelScene
{
    private void RunPacketSelfTests()
    {
        var catalog = CardCatalog.Default;
        Check("v129 K01 Winter Melon canonical wide cache 160x120 origin(40,20) scale .7 delta(6,10)",
            catalog.TryGet("WINTER_MELON", out var winter) &&
            winter.ActorArtCacheWidth == 160 && winter.ActorArtCacheHeight == 120 &&
            MathF.Abs(winter.ActorArtCacheOriginX - 40f) < 1e-4f && MathF.Abs(winter.ActorArtCacheOriginY - 20f) < 1e-4f &&
            MathF.Abs(winter.ActorArtScaleX - 0.7f) < 1e-4f && MathF.Abs(winter.ActorArtScaleY - 0.7f) < 1e-4f &&
            MathF.Abs(winter.ActorArtOffsetX - 6f) < 1e-4f && MathF.Abs(winter.ActorArtOffsetY - 10f) < 1e-4f &&
            winter.PacketBackgroundCel == SeedPacketLayout.UpgradePacketCel);
        Check("v129 K01 Melon-pult canonical wide cache 160x120 origin(40,20) scale .7 delta(6,10)",
            catalog.TryGet("MELON_PULT", out var melon) &&
            melon.ActorArtCacheWidth == 160 && melon.ActorArtCacheHeight == 120 &&
            MathF.Abs(melon.ActorArtCacheOriginX - 40f) < 1e-4f && MathF.Abs(melon.ActorArtCacheOriginY - 20f) < 1e-4f &&
            MathF.Abs(melon.ActorArtScaleX - 0.7f) < 1e-4f && MathF.Abs(melon.ActorArtOffsetX - 6f) < 1e-4f &&
            MathF.Abs(melon.ActorArtOffsetY - 10f) < 1e-4f && melon.PacketBackgroundCel == SeedPacketLayout.NormalDayPacketCel);
        Check("v129 K01 Cob Cannon canonical wide cache 200x120 origin(20,20) scale .52 delta(1,13)",
            catalog.TryGet("COB_CANNON", out var cob) &&
            cob.ActorArtCacheWidth == 200 && cob.ActorArtCacheHeight == 120 &&
            MathF.Abs(cob.ActorArtCacheOriginX - 20f) < 1e-4f && MathF.Abs(cob.ActorArtCacheOriginY - 20f) < 1e-4f &&
            MathF.Abs(cob.ActorArtScaleX - 0.52f) < 1e-4f && MathF.Abs(cob.ActorArtScaleY - 0.52f) < 1e-4f &&
            MathF.Abs(cob.ActorArtOffsetX - 1f) < 1e-4f && MathF.Abs(cob.ActorArtOffsetY - 13f) < 1e-4f &&
            cob.PacketBackgroundCel == SeedPacketLayout.UpgradePacketCel);
        var celOk = catalog.TryGet("PEASHOOTER", out var pea) && pea.PacketBackgroundCel == 2 &&
                    catalog.TryGet("GATLING_PEA", out var gatling) && gatling.PacketBackgroundCel == 1 &&
                    catalog.TryGet("IMITATER", out var imitaterCard) && imitaterCard.PacketBackgroundCel == 0;
        Check("v129 packet background cels normal=2 upgrade=1 Imitater=0", celOk);
        var store = StoreCatalog.LoadEmbedded();
        var seedIcons = store.Items.Where(i => i.Icon.StartsWith("seed:", StringComparison.OrdinalIgnoreCase)).ToList();
        var imitaterItem = store.Items.FirstOrDefault(i => string.Equals(i.Icon, "imitaterSeed", StringComparison.OrdinalIgnoreCase));
        Check("v129 K03 all 9 store seed packets (8 seed:* + Imitater enum8) use SeedPacketFlash",
            seedIcons.Count == 8 && imitaterItem != null && seedIcons.All(StoreScreenOverlay.UsesSeedPacketFlash) &&
            StoreScreenOverlay.UsesSeedPacketFlash(imitaterItem!));
        var nonSeeds = store.Items.Where(i => !i.Icon.StartsWith("seed:", StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(i.Icon, "imitaterSeed", StringComparison.OrdinalIgnoreCase)).ToList();
        Check("v129 K03 non-seed store items keep additive highlight (no SeedPacketFlash)",
            nonSeeds.Count == 5 && nonSeeds.All(i => !StoreScreenOverlay.UsesSeedPacketFlash(i)));
        Check("v129 K03 highlight alpha packetUpgrade=32/255 others=96/255",
            MathF.Abs(StoreScreenOverlay.HighlightAlphaForIcon("packetUpgrade") - 32f / 255f) < 1e-6f &&
            MathF.Abs(StoreScreenOverlay.HighlightAlphaForIcon("imitaterSeed") - 96f / 255f) < 1e-6f);
    }
}
