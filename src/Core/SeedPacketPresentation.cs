using System;
using System.Collections.Generic;
using PVZGodotZP.Data;

namespace PVZGodotZP.Core;

/// <summary>How an Imitater target illustration is filtered by SeedPacket::DrawSeedPacket
/// (1051 SeedPacket.cpp 221-225 / ReanimationLawn.cpp 60-65).</summary>
public enum SeedPacketFilterKind
{
    None = 0,
    WashedOut = 1,
    LessWashedOut = 2,
}

/// <summary>v1.1.3: which art source SeedPacketDrawSeed selects for this packet at the
/// effective graphics scale. 1051 SeedPacket.cpp:216-286 draws the pre-baked
/// IMAGE_PACKET_PLANTS cel while g->mScaleX &lt;= 1 for the 13 sheet-backed seeds (and for an
/// Imitater copying one of them); otherwise Plant::DrawSeedType uses the reanim cache.</summary>
public enum SeedPacketArtSource
{
    ReanimCache = 0,
    PacketPlantsCel = 1,
}

/// <summary>v1.1.2: the single pure result of resolving one displayed seed packet.
/// Identity, Imitater target, filter, base cel, displayed cost and ShowPrice are decided only
/// here; callers may only vary position/scale/clip/alpha/style (grayness/cooldown/selected/DrawCost).</summary>
public readonly record struct SeedPacketFace(
    CardIdentity BaseIdentity,
    CardIdentity ArtIdentity,
    CardIdentity? ImitationTarget,
    SeedPacketFilterKind Filter,
    int PacketBackgroundCel,
    int? DisplayCost,
    bool ShowPrice,
    bool CostPlusSuffix = false)
{
    public bool IsImitaterCopy => ImitationTarget != null;
}

/// <summary>v1.1.2 card-packet presentation resolver. One implementation of the canonical
/// CardCatalog identity lookup, Imitater→target art identity, washed/less-washed filter, base
/// packet cel, displayed cost (Imitater = target cost) and ShowPrice. RuntimeSeedPacketRenderer
/// is the only renderer and consumes this result; Almanac/Store/chooser/HUD/Beghouled/IZombie/
/// conveyor/Award/Zombiquarium all go through it (no UI-side CardIdentity construction).</summary>
public static class SeedPacketPresentation
{
    public const string ImitaterId = "IMITATER";

    /// <summary>Special non-catalog packets (Beghouled Shuffle/Crater, Zombiquarium Snorkel/
    /// Trophy purchase cards). These are pure data definitions shared by every renderer caller.
    /// Known card ids always resolve from CardCatalog first; these are the only non-catalog
    /// CardIdentity sources in the presentation layer.</summary>
    private static readonly Dictionary<string, CardIdentity> SpecialCards =
        new(StringComparer.OrdinalIgnoreCase)
        {
            ["BEGHOULED_SHUFFLE"] = new CardIdentity
            {
                Id = "BEGHOULED_SHUFFLE", FallbackName = "Shuffle", IsPlant = false, Cost = null, ShowPrice = true,
                PacketBackgroundCel = 4, ArtKind = CardArtKind.None, Source = "beghouled",
            },
            ["BEGHOULED_CRATER"] = new CardIdentity
            {
                Id = "BEGHOULED_CRATER", FallbackName = "Crater", IsPlant = false, Cost = null, ShowPrice = true,
                PacketBackgroundCel = 3, ArtKind = CardArtKind.None, Source = "beghouled",
            },
            ["ZOMBIQUARIUM_SNORKEL"] = new CardIdentity
            {
                Id = "ZOMBIQUARIUM_SNORKEL", FallbackName = "Snorkel", IsPlant = false, Cost = 100, ShowPrice = true,
                PacketBackgroundCel = 7, ArtKind = CardArtKind.None, Source = "zombiquarium",
            },
            ["ZOMBIQUARIUM_TROPHY"] = new CardIdentity
            {
                Id = "ZOMBIQUARIUM_TROPHY", FallbackName = "Trophy", IsPlant = false, Cost = 1000, ShowPrice = true,
                PacketBackgroundCel = 8, ArtKind = CardArtKind.None, Source = "zombiquarium",
            },
        };

    public static bool TryGetSpecialCard(string? cardId, out CardIdentity identity)
    {
        if (string.IsNullOrWhiteSpace(cardId))
        {
            identity = null!;
            return false;
        }
        return SpecialCards.TryGetValue(cardId.Trim(), out identity!);
    }

    /// <summary>1051 SeedPacket.cpp:222-224 / ReanimatorCache::UpdateReanimationForVariation:
    /// these five targets use FILTER_EFFECT_LESS_WASHED_OUT instead of WASHED_OUT.</summary>
    public static bool IsLessWashedImitaterTarget(string? targetId)
    {
        var id = (targetId ?? string.Empty).ToUpperInvariant();
        return id is "HYPNOSHROOM" or "HYPNO_SHROOM" or "SQUASH" or "POTATOMINE" or "POTATO_MINE" or "GARLIC" or "LILYPAD" or "LILY_PAD";
    }

    public static SeedPacketFilterKind FilterFor(string? targetId) =>
        IsLessWashedImitaterTarget(targetId) ? SeedPacketFilterKind.LessWashedOut : SeedPacketFilterKind.WashedOut;

    /// <summary>v1.1.3 SeedPacketDrawSeed (1051 SeedPacket.cpp:214-286): the 13
    /// cards.json actorCardArt packet_plants cels are drawn directly when the graphics scale
    /// is &lt;= 1 (800x600); at &gt;1 (1280/1920 window in this port) the caller keeps the port
    /// HD reanim-cache path. The test is on the Imitater target identity (aSeedType is
    /// replaced before the source switch), so an Imitater copying e.g. MELON_PULT/POTATO_MINE
    /// uses the target cel at 800 and its resolved wash filter still applies to that cel.
    /// (The 1051 ImitaterDialog only offers target seeds 0..&lt;SEED_GATLINGPEA, so store
    /// seeds such as WINTER_MELON are resolvable here but not selectable in that dialog.)</summary>
    public static SeedPacketArtSource ResolveArtSource(SeedPacketFace face, float graphicsScale)
    {
        var art = face.ArtIdentity;
        if (art != null && art.HasSheetArt && float.IsFinite(graphicsScale) && graphicsScale > 0f &&
            graphicsScale <= art.SheetMaxScale + 1e-6f)
            return SeedPacketArtSource.PacketPlantsCel;
        return SeedPacketArtSource.ReanimCache;
    }

    /// <summary>Resolve a card id against the canonical CardCatalog, then the special-card
    /// table. Returns null for unknown ids (the renderer keeps its historical graceful fallback).</summary>
    public static SeedPacketFace? Resolve(CardCatalog? catalog, string cardId, string? imitaterTargetId = null,
        int? displayCostOverride = null, bool? showPriceOverride = null, Func<CardIdentity, int?>? liveCost = null,
        bool acceleratedPricePlus = false)
    {
        if (string.IsNullOrWhiteSpace(cardId))
            return null;
        if (catalog != null && catalog.TryGet(cardId, out var identity))
            return ResolveIdentity(identity, imitaterTargetId, catalog, displayCostOverride, showPriceOverride, liveCost, acceleratedPricePlus);
        if (TryGetSpecialCard(cardId, out var special))
            return ResolveIdentity(special, string.Empty, catalog, displayCostOverride, showPriceOverride, liveCost, acceleratedPricePlus);
        return null;
    }

    /// <summary>Resolve an already-canonical base identity (the renderer identity overload and
    /// the pure selftests). Only an IMITATER base with a real non-Imitater target is copied;
    /// its base cel stays the Imitater gray cel 0, the illustration becomes the target and the
    /// displayed cost becomes the target cost.</summary>
    public static SeedPacketFace ResolveIdentity(CardIdentity baseIdentity, string? imitaterTargetId = null,
        CardCatalog? catalog = null, int? displayCostOverride = null, bool? showPriceOverride = null,
        Func<CardIdentity, int?>? liveCost = null, bool acceleratedPricePlus = false)
    {
        ArgumentNullException.ThrowIfNull(baseIdentity);
        CardIdentity? target = null;
        if (string.Equals(baseIdentity.Id, ImitaterId, StringComparison.OrdinalIgnoreCase) &&
            !string.IsNullOrWhiteSpace(imitaterTargetId) && catalog != null &&
            catalog.TryGet(imitaterTargetId, out var targetIdentity) &&
            !string.Equals(targetIdentity.Id, ImitaterId, StringComparison.OrdinalIgnoreCase))
            target = targetIdentity;
        var artIdentity = target ?? baseIdentity;
        var filter = target == null ? SeedPacketFilterKind.None : FilterFor(target.Id);
        var cel = Math.Clamp(baseIdentity.PacketBackgroundCel, 0, SeedPacketLayout.SeedsCelCount - 1);
        var cost = displayCostOverride ?? liveCost?.Invoke(artIdentity) ?? artIdentity.Cost;
        var show = showPriceOverride ?? artIdentity.ShowPrice;
        // v1.3.0: the caller supplies the 1051 Board::PlantUsesAcceleratedPricing(aSeedType)
        // result (aSeedType = the copied target for an Imitater packet); only the suffix flag is
        // decided here, the numeric value is always the supplied/current display cost.
        var plusSuffix = acceleratedPricePlus && show && cost != null;
        return new SeedPacketFace(baseIdentity, artIdentity, target, filter, cel, cost, show, plusSuffix);
    }

    /// <summary>Historical unknown-id fallback identity (kept in one place instead of the renderer).</summary>
    public static CardIdentity FallbackIdentity(string cardId, int? cost = null) =>
        new()
        {
            Id = CardCatalog.CanonicalizeId(cardId),
            Cost = cost,
            ShowPrice = true,
            ArtKind = CardArtKind.None,
            Source = "fallback",
        };

    /// <summary>Common battle/affordability/cooldown style. Callers may still override the
    /// resulting Grayness/PercentDark for position-specific flashes/ghost/disabled states.
    /// Cost comes from the resolved face (Imitater = target cost).</summary>
    public static SeedPacketStyle BattleStyle(bool inBattle, int sun, int? displayCost, bool selected,
        int remainingCooldownTicks, int rechargeTicks, bool drawCost = true) =>
        SeedPacketLayout.ResolveStyle(inBattle, sun, displayCost ?? 0, selected, remainingCooldownTicks,
            rechargeTicks, drawCost);

    /// <summary>Cutscene (gameScene != PLAYING) packet style: single grayness, no cooldown/affordability.</summary>
    public static SeedPacketStyle CutsceneStyle(int cutsceneDarken, bool drawCost = true) =>
        new(0f, cutsceneDarken, drawCost);
}
