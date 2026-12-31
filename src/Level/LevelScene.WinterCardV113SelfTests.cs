using System;
using System.Collections.Generic;
using System.Linq;
using PVZGodotZP.Core;
using PVZGodotZP.Data;

namespace PVZGodotZP.Level;

/// <summary>v1.1.3 WINTER_MELON packet top fix: 1051 SeedPacketDrawSeed (SeedPacket.cpp
/// 214-286) draws the pre-baked packet_plants cel for the 13 sheet-backed seeds while the
/// effective graphics scale is &lt;= 1 (800x600), and keeps the reanim cache above 1
/// (1280/1920). An Imitater copies its target before this switch, so the target cel and
/// target wash filter apply. These assertions pin the 13 cel numbers, the scale gate and
/// the Imitater wash/less-wash tiers used by the renderer branch. WINTER_MELON is covered as
/// a synthetic Imitater target (the 1051 dialog offers only targets 0..&lt;SEED_GATLINGPEA;
/// the real 1x Imitater captures use MELON_PULT cel 10 and POTATO_MINE cel 0).</summary>
public partial class LevelScene
{
    private void RunWinterCardV113SelfTests()
    {
        var catalog = CardCatalog.Default;
        var expected = new (string Id, int Cel)[]
        {
            ("POTATO_MINE", 0), ("CHOMPER", 1), ("HYPNO_SHROOM", 2), ("TALL_NUT", 3),
            ("BLOVER", 4), ("PUMPKIN", 5), ("TWIN_SUNFLOWER", 6), ("COB_CANNON", 7),
            ("CABBAGE_PULT", 8), ("KERNEL_PULT", 9), ("MELON_PULT", 10), ("WINTER_MELON", 11),
            ("SPIKEROCK", 12),
        };
        var mappingOk = true;
        var columns = new System.Collections.Generic.HashSet<int>();
        foreach (var (id, cel) in expected)
        {
            var ok = catalog.TryGet(id, out var card) && card.HasSheetArt && card.ArtKind == CardArtKind.Actor &&
                     string.Equals(card.SheetTexture, "packet_plants.png", StringComparison.Ordinal) &&
                     card.SheetColumn == cel && card.SheetRow == 0 &&
                     MathF.Abs(card.SheetMaxScale - 1f) < 1e-6f;
            mappingOk &= ok;
            if (ok) columns.Add(catalog.Get(id)!.SheetColumn);
        }
        Check("v1.1.3 SeedPacketDrawSeed packet_plants cels: 13 seeds POTATOMINE 0 CHOMPER 1 HYPNO 2 TALLNUT 3 BLOVER 4 PUMPKIN 5 TWIN 6 COB 7 CABBAGE 8 KERNEL 9 MELON 10 WINTERMELON 11 SPIKEROCK 12",
            mappingOk && columns.Count == 13 && columns.Min() == 0 && columns.Max() == 12);
        Check("v1.1.3 packet_plants sheet has 13 full 50x70 cels (650x70) so WINTER_MELON cel 11 covers the whole packet rect",
            SeedPacketLayout.Width == 50 && SeedPacketLayout.Height == 70 &&
            SeedPacketLayout.Width * 13 == 650 && expected.Length == 13 &&
            expected[11].Id == "WINTER_MELON" && expected[11].Cel == 11);
        Check("v1.1.3 ordinary seed / Imitater base are not sheet-backed and stay on the reanim path",
            catalog.TryGet("PEASHOOTER", out var peashooter) && !peashooter.HasSheetArt &&
            catalog.TryGet("IMITATER", out var imitaterBase) && !imitaterBase.HasSheetArt);

        if (catalog.TryGet("WINTER_MELON", out var winter) &&
            catalog.TryGet("POTATO_MINE", out var potato) &&
            catalog.TryGet("SUNFLOWER", out var sunflower) &&
            catalog.TryGet("IMITATER", out var imitater) &&
            catalog.TryGet("PEASHOOTER", out var pea))
        {
            var winterFace = SeedPacketPresentation.ResolveIdentity(winter, "", catalog);
            Check("v1.1.3 WINTER_MELON at 800 (graphics scale 1.0) resolves to PacketPlantsCel cel 11, no wash filter",
                SeedPacketPresentation.ResolveArtSource(winterFace, 1f) == SeedPacketArtSource.PacketPlantsCel &&
                winterFace.ArtIdentity.SheetColumn == 11 && winterFace.Filter == SeedPacketFilterKind.None);
            Check("v1.1.3 WINTER_MELON at 1280/1920 (graphics scale 1.2/1.8) stays on the port HD ReanimCache",
                SeedPacketPresentation.ResolveArtSource(winterFace, 1.2f) == SeedPacketArtSource.ReanimCache &&
                SeedPacketPresentation.ResolveArtSource(winterFace, 1.8f) == SeedPacketArtSource.ReanimCache);
            Check("v1.1.3 all 13 sheet cards -> PacketPlantsCel at scale 1.0 and ReanimCache at 1.2/1.8",
                expected.All(e => catalog.TryGet(e.Id, out var card) &&
                    SeedPacketPresentation.ResolveArtSource(SeedPacketPresentation.ResolveIdentity(card, "", catalog), 1f) == SeedPacketArtSource.PacketPlantsCel &&
                    SeedPacketPresentation.ResolveArtSource(SeedPacketPresentation.ResolveIdentity(card, "", catalog), 1.2f) == SeedPacketArtSource.ReanimCache &&
                    SeedPacketPresentation.ResolveArtSource(SeedPacketPresentation.ResolveIdentity(card, "", catalog), 1.8f) == SeedPacketArtSource.ReanimCache));
            Check("v1.1.3 art-source scale gate follows 1051 <=1.0: 1+1e-6 is cell, 1.0001 is cache",
                SeedPacketPresentation.ResolveArtSource(winterFace, 1f + 1e-6f) == SeedPacketArtSource.PacketPlantsCel &&
                SeedPacketPresentation.ResolveArtSource(winterFace, 1.0001f) == SeedPacketArtSource.ReanimCache);
            var peaFace = SeedPacketPresentation.ResolveIdentity(pea, "", catalog);
            Check("v1.1.3 ordinary PEASHOOTER at 800 stays ReanimCache (the split is limited to the 13 cels)",
                SeedPacketPresentation.ResolveArtSource(peaFace, 1f) == SeedPacketArtSource.ReanimCache);

            var imitaterWinter = SeedPacketPresentation.ResolveIdentity(imitater, "WINTER_MELON", catalog);
            Check("v1.1.3 Imitater->WINTER_MELON at 800: target cel 11 + WashedOut + PacketPlantsCel + target cost 200",
                imitaterWinter.BaseIdentity.Id == "IMITATER" && imitaterWinter.ImitationTarget?.Id == "WINTER_MELON" &&
                imitaterWinter.ArtIdentity.Id == "WINTER_MELON" && imitaterWinter.ArtIdentity.SheetColumn == 11 &&
                imitaterWinter.Filter == SeedPacketFilterKind.WashedOut && imitaterWinter.DisplayCost == 200 &&
                SeedPacketPresentation.ResolveArtSource(imitaterWinter, 1f) == SeedPacketArtSource.PacketPlantsCel);
            Check("v1.1.3 Imitater->WINTER_MELON at 1280/1920: ReanimCache + WashedOut (HD path keeps the target filter)",
                SeedPacketPresentation.ResolveArtSource(imitaterWinter, 1.2f) == SeedPacketArtSource.ReanimCache &&
                SeedPacketPresentation.ResolveArtSource(imitaterWinter, 1.8f) == SeedPacketArtSource.ReanimCache &&
                imitaterWinter.Filter == SeedPacketFilterKind.WashedOut);
            var imitaterPotato = SeedPacketPresentation.ResolveIdentity(imitater, "POTATO_MINE", catalog);
            Check("v1.1.3 Imitater->POTATO_MINE at 800: target cel 0 + LessWashedOut + PacketPlantsCel",
                imitaterPotato.ArtIdentity.Id == "POTATO_MINE" && imitaterPotato.ArtIdentity.SheetColumn == 0 &&
                imitaterPotato.Filter == SeedPacketFilterKind.LessWashedOut && imitaterPotato.DisplayCost == 25 &&
                SeedPacketPresentation.ResolveArtSource(imitaterPotato, 1f) == SeedPacketArtSource.PacketPlantsCel);
            var imitaterSunflower = SeedPacketPresentation.ResolveIdentity(imitater, "SUNFLOWER", catalog);
            Check("v1.1.3 Imitater->SUNFLOWER at 800: not one of the 13 -> ReanimCache + WashedOut",
                imitaterSunflower.Filter == SeedPacketFilterKind.WashedOut &&
                imitaterSunflower.DisplayCost == 50 &&
                SeedPacketPresentation.ResolveArtSource(imitaterSunflower, 1f) == SeedPacketArtSource.ReanimCache);
        }

        // ---- v1.1.3 round 2: >1 overflow-guard cache variants (all 49 plant cards scanned) ----
        // The overflow guard exists only on the >1 cache variant (overflowGuard=true); the
        // canonical variant used by <=1/old callers stays byte-identical. Runtime scan of all
        // 49 cards found exactly three geometric cache overflows: WINTER_MELON top (8 px pad,
        // visible top restored), TALL_NUT bottom (2 px pad) and COFFEE_BEAN bottom (24 px pad).
        var overflowIds = new List<string>();
        var all49Built = true;
        foreach (var plant in _data.Plants.OrderBy(p => p.SeedIndex))
        {
            if (!_packetRenderer.TryGetPlantArt(plant.Id, true, out var scanned) || !scanned.HasPlant)
            {
                all49Built = false;
                continue;
            }
            if (scanned.CachePadLeft + scanned.CachePadTop + scanned.CachePadRight + scanned.CachePadBottom > 0)
                overflowIds.Add(plant.Id);
        }
        Check("v1.1.3 >1 overflow scan: all 49 plant guard caches build; only WINTER_MELON, TALL_NUT, COFFEE_BEAN have pads (46 zero)",
            all49Built && overflowIds.Count == 3 && overflowIds.Contains("WINTER_MELON") &&
            overflowIds.Contains("TALL_NUT") && overflowIds.Contains("COFFEE_BEAN"));

        var winterCanonOk = _packetRenderer.TryGetPlantArt("WINTER_MELON", false, out var winterCanon);
        var winterGuardOk = _packetRenderer.TryGetPlantArt("WINTER_MELON", true, out var winterGuard);
        if (winterCanonOk && winterGuardOk && winterCanon != null && winterGuard != null &&
            _packetRenderer.CardCatalog.TryGet("WINTER_MELON", out var winterIdentity))
        {
            var wc = RuntimeSeedPacketRenderer.ResolveActorArtLayout(winterIdentity, winterCanon);
            var wg = RuntimeSeedPacketRenderer.ResolveActorArtLayout(winterIdentity, winterGuard);
            Check("v1.1.3 >1 WINTER_MELON guard: canonical 160x120 pads 0 layout(4,12,56,42); guard 160x128 pads top 8 layout(4,9.2,56,44.8)",
                winterCanon.NativeWidth == 160 && winterCanon.NativeHeight == 120 &&
                winterCanon.CachePadLeft == 0 && winterCanon.CachePadTop == 0 &&
                winterCanon.CachePadRight == 0 && winterCanon.CachePadBottom == 0 &&
                MathF.Abs(wc.Left - 4f) < 0.03f && MathF.Abs(wc.Top - 12f) < 0.03f &&
                MathF.Abs(wc.Width - 56f) < 0.03f && MathF.Abs(wc.Height - 42f) < 0.03f &&
                winterGuard.NativeWidth == 160 && winterGuard.NativeHeight == 128 &&
                winterGuard.CachePadLeft == 0 && winterGuard.CachePadTop == 8 &&
                winterGuard.CachePadRight == 0 && winterGuard.CachePadBottom == 0 &&
                MathF.Abs(wg.Left - 4f) < 0.03f && MathF.Abs(wg.Top - 9.2f) < 0.03f &&
                MathF.Abs(wg.Width - 56f) < 0.03f && MathF.Abs(wg.Height - 44.8f) < 0.03f);
            Check("v1.1.3 >1 WINTER_MELON top not clipped: canonical content top 0 (clipped); guard content top 6 > 0, inside pad band (<8) and inside buffer edges",
                winterCanon.ContentTop == 0 && winterGuard.ContentTop > 0 && winterGuard.ContentTop < winterGuard.CachePadTop &&
                winterGuard.ContentLeft > 0 && winterGuard.ContentRight < winterGuard.NativeWidth &&
                winterGuard.ContentBottom < winterGuard.NativeHeight);
            var oldTopPreserved = wg.Top + winterGuard.CachePadTop * (wg.Height / winterGuard.NativeHeight);
            var guardContentLeft = wg.Left + winterGuard.ContentLeft * (wg.Width / winterGuard.NativeWidth);
            var guardContentTop = wg.Top + winterGuard.ContentTop * (wg.Height / winterGuard.NativeHeight);
            var guardContentRight = wg.Left + winterGuard.ContentRight * (wg.Width / winterGuard.NativeWidth);
            var guardContentBottom = wg.Top + winterGuard.ContentBottom * (wg.Height / winterGuard.NativeHeight);
            Check("v1.1.3 >1 WINTER_MELON layout preserves old cache origin (y=0 -> card y 12) and full visible content stays inside the 50x70 card",
                MathF.Abs(oldTopPreserved - 12f) < 0.03f && guardContentLeft >= 0f && guardContentRight <= 50f &&
                guardContentTop >= 0f && guardContentBottom <= 70f && guardContentTop < 12f);
            // Re-query after the guard variant built: both variants must coexist.
            var canonAgainOk = _packetRenderer.TryGetPlantArt("WINTER_MELON", false, out var winterCanonAgain);
            Check("v1.1.3 canonical and overflow-guard cache variants coexist (canonical Winter stays 160x120 pads 0 after guard build)",
                canonAgainOk && winterCanonAgain != null && winterCanonAgain.NativeWidth == 160 &&
                winterCanonAgain.NativeHeight == 120 && winterCanonAgain.CachePadTop == 0 && winterCanonAgain.ContentTop == 0);
        }

        var tallCanonOk = _packetRenderer.TryGetPlantArt("TALL_NUT", false, out var tallCanon);
        var tallGuardOk = _packetRenderer.TryGetPlantArt("TALL_NUT", true, out var tallGuard);
        if (tallCanonOk && tallGuardOk && tallCanon != null && tallGuard != null &&
            _packetRenderer.CardCatalog.TryGet("TALL_NUT", out var tallIdentity))
        {
            var tc = RuntimeSeedPacketRenderer.ResolveActorArtLayout(tallIdentity, tallCanon);
            var tg = RuntimeSeedPacketRenderer.ResolveActorArtLayout(tallIdentity, tallGuard);
            Check("v1.1.3 >1 TALL_NUT guard: pads bottom 2, 120x122, layout height 36->36.6; visible content unchanged (guard band rows 120..121 have no opaque pixels)",
                tallCanon.NativeHeight == 120 && tallGuard.NativeHeight == 122 &&
                tallGuard.CachePadBottom == 2 && tallGuard.CachePadTop == 0 &&
                MathF.Abs(tc.Height - 36f) < 0.03f && MathF.Abs(tg.Height - 36.6f) < 0.03f &&
                tallGuard.ContentBottom == tallCanon.ContentBottom &&
                tallGuard.NativeHeight - tallGuard.ContentBottom >= 2);
        }

        var coffeeCanonOk = _packetRenderer.TryGetPlantArt("COFFEE_BEAN", false, out var coffeeCanon);
        var coffeeGuardOk = _packetRenderer.TryGetPlantArt("COFFEE_BEAN", true, out var coffeeGuard);
        if (coffeeCanonOk && coffeeGuardOk && coffeeCanon != null && coffeeGuard != null &&
            _packetRenderer.CardCatalog.TryGet("COFFEE_BEAN", out var coffeeIdentity))
        {
            var cc = RuntimeSeedPacketRenderer.ResolveActorArtLayout(coffeeIdentity, coffeeCanon);
            var cg = RuntimeSeedPacketRenderer.ResolveActorArtLayout(coffeeIdentity, coffeeGuard);
            Check("v1.1.3 >1 COFFEE_BEAN guard: pads bottom 24, 120x144, layout height 66->79.2; visible content unchanged (guard rows beyond old cache are transparent)",
                coffeeCanon.NativeHeight == 120 && coffeeGuard.NativeHeight == 144 &&
                coffeeGuard.CachePadBottom == 24 && coffeeGuard.CachePadTop == 0 &&
                MathF.Abs(cc.Height - 66f) < 0.03f && MathF.Abs(cg.Height - 79.2f) < 0.03f &&
                coffeeGuard.ContentBottom == coffeeCanon.ContentBottom &&
                coffeeGuard.NativeHeight - coffeeGuard.ContentBottom >= 24);
        }

        var nonOverflowOk = true;
        foreach (var id in new[] { "KERNEL_PULT", "MELON_PULT", "COB_CANNON", "PEASHOOTER" })
        {
            if (!_packetRenderer.TryGetPlantArt(id, false, out var canon) || !_packetRenderer.TryGetPlantArt(id, true, out var guard) ||
                canon == null || guard == null)
            {
                nonOverflowOk = false;
                continue;
            }
            nonOverflowOk &= canon.NativeWidth == guard.NativeWidth && canon.NativeHeight == guard.NativeHeight &&
                             guard.CachePadLeft + guard.CachePadTop + guard.CachePadRight + guard.CachePadBottom == 0;
        }
        Check("v1.1.3 >1 non-overflow cards KERNEL_PULT/MELON_PULT/COB_CANNON/PEASHOOTER keep canonical dims and zero guard pads",
            nonOverflowOk);
    }
}
