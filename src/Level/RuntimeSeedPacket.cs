using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.Presentation.Reanim;
using PVZGodotZP.UI.Menus;

namespace PVZGodotZP.Level;

/// <summary>
/// Immutable result of rasterizing one plant's first idle frame into the original
/// ReanimatorCache geometry: a 120x120 RGBA buffer with the reanim origin at (20,20),
/// its 60x60 half-size legacy copy, and the r65 240x240 supersampled frame that DrawCore
/// uses for every packet scale.
/// </summary>
public sealed class SeedPacketPlantArt
{
    public string SeedId { get; init; } = string.Empty;
    public string SourceKey { get; init; } = string.Empty;
    public string SourceDigest { get; init; } = string.Empty;
    public string BodyDefinition { get; init; } = string.Empty;
    public string BodyAnimation { get; init; } = string.Empty;
    public int BodyStartFrame { get; init; }
    public float BodyAnimTime { get; init; }
    public float BodyFramePosition { get; init; }
    public string HeadDefinition { get; init; } = string.Empty;
    public string HeadAnimation { get; init; } = string.Empty;
    public int HeadStartFrame { get; init; } = -1;
    public int PartCount { get; init; }
    public IReadOnlyList<string> ImageSymbols { get; init; } = Array.Empty<string>();
    public Texture2D? NativeFrame { get; init; }
    public Texture2D? HalfFrame { get; init; }
    /// <summary>r65: 2x supersampled reanim cache (240x240 for the normal 120x120 cache).
    /// Same cache geometry/content as NativeFrame at twice the density, drawn into the
    /// same original card rectangle so 1600x1200 windows and award growth sample real detail.</summary>
    public Texture2D? HighResolutionFrame { get; init; }
    /// <summary>Raster cache size (canonical 120x120 etc. plus any v1.1.3 overflow guard pads);
    /// opaque bounds below are in these (expanded) texels.</summary>
    public int NativeWidth { get; init; }
    public int NativeHeight { get; init; }
    /// <summary>v1.1.3: transparent guard margins added around the canonical ReanimatorCache
    /// rectangle so reanimated parts that extend past it (e.g. WINTER_MELON idle top -6.9px,
    /// KERNEL_PULT idle left -2px) are not clipped. The Rasterize placement origin is shifted
    /// by (left, top); ResolveActorArtLayout subtracts the same cache pixels from the frame
    /// position so every previously visible pixel stays at its old card-local coordinate and
    /// only the formerly clipped content is added. Cards that fit get zero pads.</summary>
    public int CachePadLeft { get; init; }
    public int CachePadTop { get; init; }
    public int CachePadRight { get; init; }
    public int CachePadBottom { get; init; }
    /// <summary>Opaque content bounds of the cached frame (alpha &gt;= 8/255), right/bottom exclusive.</summary>
    public int ContentLeft { get; init; }
    public int ContentTop { get; init; }
    public int ContentRight { get; init; }
    public int ContentBottom { get; init; }
    public bool HasContentBounds => ContentRight > ContentLeft && ContentBottom > ContentTop;
    public bool HasPlant => NativeFrame != null && HalfFrame != null;
}

/// <summary>
/// r21/r65 runtime SeedPacket compositor. Every packet is assembled like the original <c>DrawSeedPacket</c>
/// (SeedPacket.cpp L214-607, 1.0.0.1051):
///   1. original packet cel (seeds.png cel 2, 50x70 — it already carries the sun badge)
///   2. the plant's own reanim idle first frame from ReanimatorCache-equivalent cache:
///      body anim_idle first frame + head anim_head_idle first frame attached through
///      anim_stem; 120x120 buffer, origin (20,20), drawn at scale 0.5 at card (5,9)
///      → screen rect (cardX-5, cardY-1, 60, 60)
///   3. darkening pass: round(68 * percentDark) + 2 px of background + plant redrawn
///      with RGB(64,64,64), clipped to the packet; the price is never darkened.
///      Before that clip the original colorizes the whole base packet + plant to
///      RGB(128,128,128) whenever percentDark > 0 and grayness is 255 (affordable
///      cooldown/selected); an unaffordable grayness of 128 is already that base gray.
///   4. Pico129 cost, black, drawn last: x = cardX + 32 - StringWidth(cost),
///      baseline = cardY + (native ascent 10 + 54) × scale (64 px card-local)
/// Grayness 128 (unaffordable) multiplies background and plant by 128/255; the original
/// GOTY 1.0.0.1051 screenshot keeps the price pure black, so the price is drawn untinted.
/// The cost is read from GameData.PlantDef.Cost on every Draw call.
/// </summary>
public sealed class RuntimeSeedPacketRenderer
{
    public const string SeedsTextureName = "seeds.png";
    public const string LargerTextureName = "SeedPacket_Larger.png";
    public const int NativeFrameSize = SeedPacketLayout.CachedFrameSize;
    public const int HalfFrameSize = SeedPacketLayout.CachedFrameSize / 2;
    public const int HighResolutionFrameScale = 2;
    public const int HighResolutionFrameSize = NativeFrameSize * HighResolutionFrameScale;
    /// <summary>v1.2.9: ReanimatorCache::MakeCachedZombieFrame fixed 200x210 cache (1051 ReanimationLawn.cpp 248).</summary>
    public const int ZombieCacheFrameWidth = 200;
    public const int ZombieCacheFrameHeight = 210;

    private readonly LevelAssets _assets;
    private readonly GameData _data;
    // r26: every drawable card (plants.json plants + cards.json non-Actor cards) resolves
    // through this catalog; no level-id branches anywhere in the renderer.
    private readonly CardCatalog _cards;
    private readonly Dictionary<string, SeedPacketPlantArt> _art = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, string> _failKeys = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<ulong, Image> _sourceImages = new();
    // R151 V3: washed-out Imitater target card textures, keyed by target identity (baked exact
    // FilterEffectDoLumSat from the target's normal card art; normal cards remain untouched).
    private readonly Dictionary<string, (string SourceKey, Texture2D Texture)> _washedTargetArt = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _warned = new(StringComparer.Ordinal);
    private ActorCatalog? _catalog;
    // R142 HD packet look: SeedPacket_Larger (100x140, the award/picked-up packet art) is
    // now the background source for every rendered packet at every scale. We build a small
    // alpha-weighted box-filter mip chain from that 2x source and pick the smallest level
    // that still covers the destination width; 1x therefore draws a native 50x70 mip (no
    // bilinear aliasing of 100x140 edges), while fractional/minified dynamic scales stay smooth.
    private Texture2D[]? _largerPacketMips;
    // R144: original packet background cels are semantic: cel2 green normal, cel1 purple
    // upgrade/premium, cel0 grayscale Imitater. Derive HD 100x140 variants from the 2x
    // SeedPacket_Larger artwork (not a low-res fallback) and cache their own alpha-safe mips.
    private readonly Dictionary<int, Texture2D[]> _backgroundVariantMips = new();

    public RuntimeSeedPacketRenderer(LevelAssets assets, GameData data, CardCatalog? cards = null)
    {
        _assets = assets ?? throw new ArgumentNullException(nameof(assets));
        _data = data ?? throw new ArgumentNullException(nameof(data));
        _cards = cards ?? CardCatalog.LoadEmbedded(data);
    }

    /// <summary>Card identity catalog used by this renderer (plants.json + cards.json).</summary>
    public CardCatalog CardCatalog => _cards;

    public bool TryGetIdentity(string? cardId, out CardIdentity identity) =>
        _cards.TryGet(cardId, out identity);

    /// <summary>Number of times a plant first-frame cache was (re)rasterized.</summary>
    public int RasterizedCount { get; private set; }
    /// <summary>Last plant art requests resolved via TryGetPlantArt (cache hit/miss diagnostics).</summary>
    public int ArtRequests { get; private set; }
    public int ArtCacheHits { get; private set; }
    public int ArtCacheMisses { get; private set; }
    public string LastRebuildReason { get; private set; } = string.Empty;
    public IReadOnlyDictionary<string, SeedPacketPlantArt> CachedArt => _art;
    /// <summary>Illustration source chosen by the last DrawCore call: "reanim" (cached
    /// HighResolutionFrame), "image", "sheet" (packet_plants.png cel: the 1051 primary art
    /// source for the 13 sheet seeds at graphics scale &lt;= 1, and the fallback when no cached
    /// reanim exists), or "none".</summary>
    public string LastIllustrationSource { get; private set; } = string.Empty;
    /// <summary>R142 diagnostic: background source used by the last DrawCore: "larger-mip",
    /// "larger", "seeds" fallback, or "solid".</summary>
    public string LastBackgroundSource { get; private set; } = string.Empty;
    public int LastBackgroundTextureWidth { get; private set; }
    public int LastBackgroundVariantCel { get; private set; }
    /// <summary>R150 P49: target identity used by the last Draw for an Imitater card.</summary>
    public string LastImitaterTargetId { get; private set; } = string.Empty;
    /// <summary>v1.1.2 diagnostic: filter chosen by the shared resolver for the last face.</summary>
    public SeedPacketFilterKind LastImitaterFilter { get; private set; }
    /// <summary>v1.1.2 diagnostic: base/cel/art identities and cost resolved for the last face.</summary>
    public string LastFaceBaseId { get; private set; } = string.Empty;
    /// <summary>v1.3.0 v130-price-display diagnostic: exact price text of the last DrawCore
    /// (e.g. "300" for the battle seed bank current cost, "250+" for the chooser/award/almanac
    /// accelerated form), or empty when no price was drawn. Tests assert this against the
    /// runtime GetCurrentPlantCost source.</summary>
    public string LastCostText { get; private set; } = string.Empty;
    /// <summary>v1.1.3 diagnostic: effective graphics scale (root viewport canvas_items stretch)
    /// and the art source SeedPacketDrawSeed resolves for the last Actor/Reanim card.</summary>
    public float LastGraphicsScale { get; private set; } = 1f;
    public SeedPacketArtSource LastArtSource { get; private set; } = SeedPacketArtSource.ReanimCache;

    /// <summary>
    /// Nominal sun price of a card: plants.json plants use the live GameData.PlantDef.Cost
    /// (so editing the plant definition updates the card on the next draw); non-Actor cards
    /// use CardIdentity.Cost (null for cards without a price).
    /// </summary>
    public int? FindCost(string seedId)
    {
        if (string.IsNullOrWhiteSpace(seedId))
            return null;
        _cards.TryGet(seedId, out var identity);
        return ResolveCost(identity, seedId);
    }

    /// <summary>Live display price for an identity (null = no price).</summary>
    public int? FindCost(CardIdentity identity) =>
        identity == null ? null : ResolveCost(identity, identity.Id);

    public int? ResolveDisplayCost(CardIdentity identity) => FindCost(identity);

    private int? ResolveCost(CardIdentity? identity, string? fallbackCardId)
    {
        var id = identity?.Id ?? fallbackCardId;
        if (!string.IsNullOrWhiteSpace(id))
        {
            var plant = _data.Plants.FirstOrDefault(p => string.Equals(p.Id, id, StringComparison.OrdinalIgnoreCase));
            if (plant != null)
                return plant.Cost;
        }
        if (identity != null && identity.SeedIndex >= 0)
        {
            var byIndex = _data.Plants.FirstOrDefault(p => p.SeedIndex == identity.SeedIndex);
            if (byIndex != null)
                return byIndex.Cost;
        }
        return identity?.Cost;
    }

    public bool IsReady(string seedId) => TryGetPlantArt(seedId, out var art) && art.HasPlant;

    /// <summary>Drop cached frames (tests can also rely on the automatic source-key check).</summary>
    public void InvalidateCache()
    {
        _art.Clear();
        _failKeys.Clear();
        // r108: cached GetImage() copies are keyed by the Texture2D instance id. In-place HD
        // refresh keeps that id, so the raw images must be dropped together with the frames.
        _sourceImages.Clear();
    }

    /// <summary>
    /// Resolve (and, if its source key changed, rebuild) a card's cached illustration.
    /// Actor cards (plants.json) use their actor reanim; non-Actor Reanim cards use the
    /// explicit CardIdentity reanim/animation/animTime/tint. Image cards return false here
    /// (Draw renders their texture directly). The cache key covers definition identity,
    /// animation start/time, tint and every drawn part's texture object id, cel, alpha and
    /// transform, so retargeting a reanim texture or changing tint rebuilds on next Draw.
    /// </summary>
    public bool TryGetPlantArt(string seedId, out SeedPacketPlantArt art) => TryGetPlantArt(seedId, false, out art);

    /// <summary>v1.1.3: overflowGuard=true builds/uses the &gt;1 variant whose ReanimatorCache
    /// buffer is enlarged by transparent guard margins around every part quad that overflows
    /// the canonical 1051 cache rectangle (WINTER_MELON/TALL_NUT/COFFEE_BEAN). The canonical
    /// (false) variant is unchanged and is what the &lt;=1 path and all old callers use.
    /// v1.1.10: zombie seed cards (ZombieCacheLayout) never get the guard: 1051
    /// ReanimatorCache::MakeCachedZombieFrame is a fixed 200x210 clipped image and
    /// DrawCachedZombie draws exactly that rectangle (overflow clipped by Graphics).</summary>
    public bool TryGetPlantArt(string seedId, bool overflowGuard, out SeedPacketPlantArt art)
    {
        ArtRequests++;
        if (overflowGuard && _cards.TryGet(seedId, out var guardIdentity) && guardIdentity.ZombieCacheLayout)
            overflowGuard = false;
        if (!TryResolveParts(seedId, out var resolved))
        {
            art = new SeedPacketPlantArt { SeedId = seedId };
            return false;
        }
        return BuildOrReuseArt(seedId, resolved, overflowGuard, out art);
    }

    /// <summary>CardIdentity overload: drawable art for Actor / explicit Reanim cards.</summary>
    public bool TryGetCardArt(CardIdentity identity, out SeedPacketPlantArt art) => TryGetCardArt(identity, false, out art);

    public bool TryGetCardArt(CardIdentity identity, bool overflowGuard, out SeedPacketPlantArt art)
    {
        ArtRequests++;
        // v1.1.10: 1051 MakeCachedZombieFrame always clips to the fixed 200x210 cache rect; the
        // v1.1.3 overflow guard is for plant caches only and must never reach a zombie card.
        if (identity != null && identity.ZombieCacheLayout)
            overflowGuard = false;
        if (identity == null || string.IsNullOrWhiteSpace(identity.Id) || !TryResolveParts(identity, out var resolved))
        {
            art = new SeedPacketPlantArt { SeedId = identity?.Id ?? string.Empty };
            return false;
        }
        return BuildOrReuseArt(identity.Id, resolved, overflowGuard, out art);
    }

    public bool TryGetCardArt(string cardId, out SeedPacketPlantArt art) => TryGetPlantArt(cardId, false, out art);

    // =====================================================================
    // v1.2.9 v1129-zombie-frame-api: public cached-zombie-frame API.
    // 1051 ReanimatorCache::MakeCachedZombieFrame (ReanimationLawn.cpp 246-318) rasterises a
    // FIXED 200x210 image: reanim origin (40,40) (GARGANTUAR aPosY=60), track "anim_idle"
    // (POGO -> "anim_pogo", POLE_VAULTER -> "anim_walk"; a missing track leaves the timeline
    // at frame 0), and ReanimatorCache::DrawCachedZombie (407-414) draws that whole image at
    // (thePosX, thePosY) scaled by the graphics scale - no packet frame, price, tint or clip.
    // Plantern reveals a ScaryPot zombie exactly this way (GridItem::DrawScaryPot 298-380).
    //
    // Key convention (case-insensitive, trimmed): IZ zombie card id ("ZOMBIE", "FOOTBALL_ZOMBIE",
    // "GARGANTUAR", ...), zombies.json content id ("JACK_IN_THE_BOX_ZOMBIE", ...), actor id
    // ("Z_01".."Z_33", e.g. JACK = Z_16) or the actor legacy id. The 15 IZ zombie seed cards
    // resolve through the exact same _art[cardId] entry/texture objects their card thumbnail
    // draws with TryGetCardArt, so the frame is pixel-identical. Zombie types without a card
    // identity (JACK_IN_THE_BOX_ZOMBIE / Z_16) are rasterised on demand from the actor idle
    // reanim into the same fixed 200x210 layout and cached under "zombie-cache:<actorId>".
    // Plant cards/actors, empty and unknown keys return false and never throw.
    // =====================================================================

    /// <summary>(A) Cached zombie frame art for a pot zombie. art.NativeWidth/Height are always
    /// the fixed 200x210 MakeCachedZombieFrame cache (never the v1.1.3 plant overflow guard);
    /// art.NativeFrame is 200x210 and art.HighResolutionFrame (if present) is the 400x420 2x
    /// raster of the same logical 200x210 frame. error is empty on success, a reason otherwise.</summary>
    public bool TryGetZombieCacheFrame(string key, out SeedPacketPlantArt art, out string error) =>
        ResolveZombieCacheArt(key, out art, out error);

    /// <summary>(A2) Convenience: 1x native frame texture (200x210) plus the logical frame size.</summary>
    public bool TryGetZombieCacheFrame(string key, out Texture2D? frame, out int nativeWidth, out int nativeHeight) =>
        TryGetZombieCacheFrame(key, false, out frame, out nativeWidth, out nativeHeight);

    /// <summary>v1.2.9: highResolution=true returns the 400x420 2x raster for the same logical
    /// 200x210 frame (nativeWidth/Height stay 200/210); false returns the native 200x210 texture.</summary>
    public bool TryGetZombieCacheFrame(string key, bool highResolution, out Texture2D? frame,
        out int nativeWidth, out int nativeHeight)
    {
        frame = null;
        nativeWidth = 0;
        nativeHeight = 0;
        if (!ResolveZombieCacheArt(key, out var art, out _))
            return false;
        nativeWidth = art.NativeWidth;
        nativeHeight = art.NativeHeight;
        frame = highResolution ? art.HighResolutionFrame ?? art.NativeFrame : art.NativeFrame;
        return frame != null;
    }

    /// <summary>(B) 1051 ReanimatorCache::DrawCachedZombie equivalent: draw the 200x210 cached
    /// zombie frame with its top-left at <paramref name="topLeft"/> and graphics scale
    /// <paramref name="scale"/> (destination = 200*scale x 210*scale). Only the frame is drawn:
    /// no packet background/card frame, no price, no grayness/dark pass, no tint, no clipping and
    /// no SubViewport/ReanimPlayer. Uses the 400x420 2x raster mapped onto the same logical box
    /// when available (same HD convention as the packet renderer), else the native 200x210.
    /// Returns false with error (never throws) for null canvas, non-positive/non-finite scale,
    /// unknown/plant keys or a failed rasterisation.</summary>
    public bool TryDrawZombieCacheFrame(CanvasItem canvas, string key, Vector2 topLeft, float scale, out string error)
    {
        if (canvas == null)
        {
            error = "zombie cache frame canvas is null";
            return false;
        }
        if (!(scale > 0f) || !float.IsFinite(scale))
        {
            error = "invalid zombie cache frame scale " + scale.ToString("0.####", CultureInfo.InvariantCulture);
            return false;
        }
        if (!ResolveZombieCacheArt(key, out var art, out error))
            return false;
        var texture = art.HighResolutionFrame ?? art.NativeFrame;
        if (texture == null)
        {
            error = "zombie cache frame has no texture for key '" + key + "'";
            return false;
        }
        canvas.DrawTextureRectRegion(texture,
            new Rect2(topLeft, new Vector2(ZombieCacheFrameWidth * scale, ZombieCacheFrameHeight * scale)),
            new Rect2(0f, 0f, texture.GetWidth(), texture.GetHeight()), Colors.White);
        error = string.Empty;
        return true;
    }

    /// <summary>v1.2.9 alias of TryDrawZombieCacheFrame (lead-facing name).</summary>
    public bool DrawZombieCacheFrame(CanvasItem canvas, string key, Vector2 topLeft, float scale, out string error) =>
        TryDrawZombieCacheFrame(canvas, key, topLeft, scale, out error);

    private bool ResolveZombieCacheArt(string? key, out SeedPacketPlantArt art, out string error)
    {
        art = new SeedPacketPlantArt();
        error = string.Empty;
        try
        {
            if (string.IsNullOrWhiteSpace(key))
            {
                error = "zombie cache frame key is empty";
                return false;
            }
            var raw = key.Trim();
            // 1) IZ zombie seed-card identity (the 15 cards.json rows with zombieCacheLayout=true).
            //    Same _art[identity.Id] entry and texture objects as the IZ card thumbnails.
            if (_cards.TryGet(raw, out var cardIdentity) && cardIdentity.ZombieCacheLayout)
            {
                if (TryGetCardArt(cardIdentity, false, out art) && art.HasPlant &&
                    art.NativeWidth == ZombieCacheFrameWidth && art.NativeHeight == ZombieCacheFrameHeight)
                {
                    error = string.Empty;
                    return true;
                }
                error = "zombie card '" + cardIdentity.Id + "' has no canonical 200x210 cached frame";
                return false;
            }
            // 2) zombies.json content id / actor id ("Z_xx").
            ZombieDef? zombie = null;
            for (var i = 0; i < _data.Zombies.Count; i++)
            {
                var candidate = _data.Zombies[i];
                if (string.Equals(candidate.Id, raw, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(candidate.ActorId, raw, StringComparison.OrdinalIgnoreCase))
                {
                    zombie = candidate;
                    break;
                }
            }
            if (zombie == null)
            {
                error = "unknown zombie cache frame key '" + raw + "'";
                return false;
            }
            // 3) The same zombie registered as an IZ zombie card (all 15 are keyed by the
            //    content id: ZOMBIE, CONEHEAD_ZOMBIE, ..., GARGANTUAR, IMP). Reuse it so the
            //    frame texture is the exact object the card thumbnail uses.
            if (!string.IsNullOrWhiteSpace(zombie.Id) && _cards.TryGet(zombie.Id, out var zombieCard) &&
                zombieCard.ZombieCacheLayout)
            {
                if (TryGetCardArt(zombieCard, false, out art) && art.HasPlant &&
                    art.NativeWidth == ZombieCacheFrameWidth && art.NativeHeight == ZombieCacheFrameHeight)
                {
                    error = string.Empty;
                    return true;
                }
                error = "zombie card '" + zombieCard.Id + "' has no canonical 200x210 cached frame";
                return false;
            }
            // 4) No card identity (JACK_IN_THE_BOX_ZOMBIE -> Z_16, ...): rasterise the actor's
            //    cached zombie frame with 1051 MakeCachedZombieFrame semantics. Fixed 200x210,
            //    origin (40,40) (GARGANTUAR y=60), clip rule anim_idle / POGO anim_pogo /
            //    POLE_VAULTER anim_walk at animTime 0; a missing clip means timeline frame 0,
            //    which the port's zombie card data models with the clip whose StartFrame is 0.
            if (!TryLoadActorCatalog(out var catalog) || string.IsNullOrWhiteSpace(zombie.ActorId) ||
                !ActorId.TryParse(zombie.ActorId, out var actorKey) || !catalog.TryGet(actorKey, out var actor) ||
                actor.Kind != ActorKind.Zombie || actor.Reanim == null || string.IsNullOrWhiteSpace(actor.Reanim.Body))
            {
                error = "zombie '" + raw + "' has no zombie reanim actor '" + zombie.ActorId + "'";
                return false;
            }
            if (_assets.ReanimLibrary == null)
            {
                error = "reanim library unavailable";
                return false;
            }
            ReanimDefinition bodyDef;
            try
            {
                bodyDef = _assets.ReanimLibrary.LoadDefinition(actor.Reanim.Body);
            }
            catch (Exception exception)
            {
                error = "zombie reanim '" + actor.Reanim.Body + "' failed: " + exception.Message;
                return false;
            }
            var contentId = string.IsNullOrWhiteSpace(zombie.Id) ? actor.LegacyId : zombie.Id;
            var ruleTrack = contentId == "POGO_ZOMBIE" ? "anim_pogo" :
                contentId == "POLE_VAULTING_ZOMBIE" ? "anim_walk" : "anim_idle";
            var bodyAnim = bodyDef.FindAnimation(ruleTrack);
            if (bodyAnim == null)
            {
                foreach (var candidate in bodyDef.Animations)
                {
                    if (candidate.StartFrame == 0)
                    {
                        bodyAnim = candidate;
                        break;
                    }
                }
                bodyAnim ??= bodyDef.FirstAnimation;
            }
            if (bodyAnim == null)
            {
                error = "zombie reanim '" + actor.Reanim.Body + "' has no animation for '" + raw + "'";
                return false;
            }
            var pseudo = new CardIdentity
            {
                Id = "zombie-cache:" + actor.Id,
                ArtKind = CardArtKind.Actor,
                IsPlant = false,
                ActorId = actor.Id,
                ZombieCacheLayout = true,
                ActorArtAnimation = bodyAnim.Name,
                ActorArtAnimTime = 0f,
                ActorArtCacheWidth = ZombieCacheFrameWidth,
                ActorArtCacheHeight = ZombieCacheFrameHeight,
                ActorArtCacheOriginX = 40f,
                ActorArtCacheOriginY = contentId == "GARGANTUAR" ? 60f : 40f,
                ActorArtCacheScaleX = 1f,
                ActorArtCacheScaleY = 1f,
            };
            if (!TryResolveParts(pseudo, out var resolved))
            {
                error = "zombie cache frame parts unavailable for '" + raw + "'";
                return false;
            }
            if (BuildOrReuseArt(pseudo.Id, resolved, false, out art) && art.HasPlant &&
                art.NativeWidth == ZombieCacheFrameWidth && art.NativeHeight == ZombieCacheFrameHeight)
            {
                error = string.Empty;
                return true;
            }
            error = "zombie cache frame rasterisation failed for '" + raw + "'";
            return false;
        }
        catch (Exception exception)
        {
            art = new SeedPacketPlantArt();
            error = "zombie cache frame build failed for '" + key + "': " + exception.Message;
            return false;
        }
    }

    private bool BuildOrReuseArt(string cardId, ResolvedParts resolved, bool overflowGuard, out SeedPacketPlantArt art)
    {
        // v1.1.3: canonical and overflow-guard variants are cached separately. The &lt;=1
        // path/DrawCore and old callers use the canonical variant; only the &gt;1 HD cache
        // branch asks for the guard variant, so every 800 rendering stays byte-identical
        // to the pre-v1.1.3 canonical cache (and the 13 packet_plants cards use cels there).
        var cacheKey = overflowGuard ? cardId + "|overflow-guard" : cardId;
        if (_art.TryGetValue(cacheKey, out var cached) &&
            string.Equals(cached.SourceKey, resolved.Key, StringComparison.Ordinal))
        {
            ArtCacheHits++;
            art = cached;
            return cached.HasPlant;
        }

        var hadPrevious = _art.TryGetValue(cacheKey, out var previous);
        if (_failKeys.TryGetValue(cacheKey, out var failedKey) && failedKey == resolved.Key)
        {
            art = previous ?? new SeedPacketPlantArt { SeedId = cardId };
            return false;
        }

        ArtCacheMisses++;
        try
        {
            var cacheW = resolved.CacheWidth > 0 ? resolved.CacheWidth : NativeFrameSize;
            var cacheH = resolved.CacheHeight > 0 ? resolved.CacheHeight : NativeFrameSize;
            // v1.1.3: only the >1 overflow-guard variant includes transformed part quads that
            // reach past the canonical ReanimatorCache rectangle (transparent margin), keeping
            // the old cache pixel -> card mapping unchanged in ResolveActorArtLayout. The
            // canonical/<=1 variant has no pads and is byte-identical to pre-v1.1.3.
            var padLeft = 0; var padTop = 0; var padRight = 0; var padBottom = 0;
            if (overflowGuard)
            {
                MeasureCacheOverflow(resolved.Parts, resolved.CacheOriginX, resolved.CacheOriginY,
                    resolved.CacheScaleX, resolved.CacheScaleY, cacheW, cacheH,
                    out padLeft, out padTop, out padRight, out padBottom);
            }
            var rasterW = cacheW + padLeft + padRight;
            var rasterH = cacheH + padTop + padBottom;
            var originX = resolved.CacheOriginX + padLeft;
            var originY = resolved.CacheOriginY + padTop;
            var pixels = Rasterize(resolved.Parts, rasterW, rasterH, resolved.Tint,
                originX, originY, resolved.CacheScaleX, resolved.CacheScaleY,
                out var width, out var height);
            FindOpaqueBounds(pixels, width, height, out var contentLeft, out var contentTop,
                out var contentRight, out var contentBottom);
            var native = CreateTexture(pixels, width, height);
            var halfPixels = DownsampleHalf(pixels, width, height);
            var half = CreateTexture(halfPixels, width / 2, height / 2);
            // r65: never ship the <=1x pre-baked sheet or software-downsampled half frame to
            // the screen when the original reanim cache exists. Rasterize the exact same
            // parts/placement/tint at 2x cache density; DrawCore maps it to the unchanged
            // layout rectangle, so positions/offsets/fits keep their original 1x data.
            var hdPixels = Rasterize(resolved.Parts, rasterW * HighResolutionFrameScale, rasterH * HighResolutionFrameScale, resolved.Tint,
                originX * HighResolutionFrameScale, originY * HighResolutionFrameScale,
                resolved.CacheScaleX * HighResolutionFrameScale, resolved.CacheScaleY * HighResolutionFrameScale,
                out var hdWidth, out var hdHeight);
            var highResolution = CreateTexture(hdPixels, hdWidth, hdHeight);
            var built = new SeedPacketPlantArt
            {
                SeedId = cardId,
                SourceKey = resolved.Key,
                SourceDigest = Digest(resolved.Key),
                BodyDefinition = resolved.BodyDef?.Name ?? string.Empty,
                BodyAnimation = resolved.BodyAnim?.Name ?? string.Empty,
                BodyStartFrame = resolved.BodyAnim?.StartFrame ?? 0,
                BodyAnimTime = resolved.BodyAnimTime,
                BodyFramePosition = resolved.BodyFramePosition,
                HeadDefinition = resolved.HeadDef?.Name ?? string.Empty,
                HeadAnimation = resolved.HeadAnim?.Name ?? string.Empty,
                HeadStartFrame = resolved.HeadAnim?.StartFrame ?? -1,
                PartCount = resolved.Parts.Count,
                ImageSymbols = resolved.Parts.Select(p => p.Symbol).Distinct(StringComparer.OrdinalIgnoreCase).ToList(),
                NativeFrame = native,
                HalfFrame = half,
                HighResolutionFrame = highResolution,
                NativeWidth = width,
                NativeHeight = height,
                CachePadLeft = padLeft,
                CachePadTop = padTop,
                CachePadRight = padRight,
                CachePadBottom = padBottom,
                ContentLeft = contentLeft,
                ContentTop = contentTop,
                ContentRight = contentRight,
                ContentBottom = contentBottom,
            };
            _art[cacheKey] = built;
            _failKeys.Remove(cacheKey);
            RasterizedCount++;
            LastRebuildReason = hadPrevious ? "source-key-changed" : "first-build";
            GD.Print($"SEEDPACKET r26 frame card={cardId} kind={resolved.Kind} actor={resolved.Actor?.Id ?? "-"} " +
                     $"body={built.BodyDefinition}/{built.BodyAnimation}@{built.BodyStartFrame}+{F(built.BodyFramePosition)} " +
                     $"(animTime={F(built.BodyAnimTime)}) " +
                     $"head={built.HeadDefinition}/{built.HeadAnimation}@{built.HeadStartFrame} " +
                     $"tint={resolved.Tint.R},{resolved.Tint.G},{resolved.Tint.B},{resolved.Tint.A} " +
                     $"parts={built.PartCount} symbols={built.ImageSymbols.Count} hd={hdWidth}x{hdHeight} " +
                     $"pads=({padLeft},{padTop},{padRight},{padBottom}) guard={overflowGuard} key={built.SourceDigest} " +
                     $"rebuild={(hadPrevious ? "changed" : "first")} rasterized={RasterizedCount}");
            art = built;
            return true;
        }
        catch (Exception exception)
        {
            WarnOnce($"build:{cardId}:{exception.Message}",
                $"SEEDPACKET r26 frame build failed card={cardId}: {exception.Message}");
            _failKeys[cacheKey] = resolved.Key;
            art = previous ?? new SeedPacketPlantArt { SeedId = cardId };
            return false;
        }
    }
    /// <summary>
    /// v1.0.21 SLOT_MACHINE special reel faces: SeedPacket.cpp DrawSeedPacket 308-316 selects
    /// seeds.png cel 5 (SLOT_MACHINE_SUN) / cel 6 (DIAMOND) and sets aDrawSeedInMiddle=false.
    /// There is no plant illustration and no price; the caller's style supplies grayness 128
    /// while rolling or 255 at rest, exactly like SeedPacket::Draw.
    /// </summary>
    public void DrawSlotSymbol(CanvasItem canvas, string symbol, Vector2 origin, SeedPacketStyle style,
        Rect2? clipRect = null, float alpha = 1f)
    {
        var cel = symbol == "SLOT_SUN" ? 5 : symbol == "SLOT_DIAMOND" ? 6 : -1;
        if (cel < 0 || alpha <= 0f)
            return;
        var seeds = _assets.Texture(SeedsTextureName);
        if (seeds == null)
            return;
        var gray = SeedPacketLayout.BaseGrayness(style.Grayness, style.PercentDark);
        var tint = gray == SeedPacketLayout.FullGrayness
            ? new Color(1f, 1f, 1f, alpha)
            : new Color(gray / 255f, gray / 255f, gray / 255f, alpha);
        LastBackgroundSource = "seeds";
        LastBackgroundVariantCel = cel;
        LastBackgroundTextureWidth = seeds.GetWidth();
        LastIllustrationSource = "none";
        DrawTextureRegionClipped(canvas, seeds, new Rect2(origin.X, origin.Y, SeedPacketLayout.Width, SeedPacketLayout.Height),
            new Rect2(cel * SeedPacketLayout.SeedsCelWidth, 0f, SeedPacketLayout.SeedsCelWidth, SeedPacketLayout.SeedsCelHeight),
            tint, clipRect);
    }

    /// <summary>v1.3.0 v130-price-display: the exact price string Draw would print for these
    /// inputs (empty when the card has no price / ShowPrice=false). Pure resolver text, no
    /// drawing: displayCostOverride is the caller's live current cost (battle seed bank /
    /// I,Zombie), acceleratedPricePlus the 1051 DrawSeedPacket 540 "base+" flag for
    /// theUseCurrentCost=false callers. Self-tests assert this equals the runtime pricing source.</summary>
    public string ResolveDisplayCostText(string cardId, string imitaterTargetId = "",
        int? displayCostOverride = null, bool acceleratedPricePlus = false)
    {
        var resolved = SeedPacketPresentation.Resolve(_cards, cardId, imitaterTargetId,
            displayCostOverride, null, FindCost, acceleratedPricePlus);
        if (resolved is null)
            return string.Empty;
        var face = resolved.Value;
        return face.ShowPrice && face.DisplayCost is { } value
            ? SeedPacketLayout.CostText(value, face.CostPlusSuffix)
            : string.Empty;
    }

    /// <summary>
    /// Draw one packet by card id. Plant seed ids ("PEASHOOTER", "WALL_NUT", ...) and
    /// non-Actor card ids ("EXPLODE_O_NUT") both resolve through CardCatalog.
    /// </summary>
    public void Draw(CanvasItem canvas, string cardId, Vector2 origin, float scale,
        SeedPacketStyle style, MenuFont? priceFont, Rect2? clipRect = null, float alpha = 1f,
        string imitaterTargetId = "", int? displayCostOverride = null, bool? showPriceOverride = null,
        bool drawArt = true, bool acceleratedPricePlus = false)
    {
        if (canvas == null || string.IsNullOrWhiteSpace(cardId) || scale <= 0f || alpha <= 0f)
            return;
        // v1.1.2: every packet (catalog or centralized special card) goes through the single
        // SeedPacketPresentation resolver; this renderer no longer decides identity/target/
        // filter/cel/cost itself. Unknown ids keep the historical graceful fallback below.
        // v1.3.0 v130-price-display: displayCostOverride is the caller's current price from the
        // same runtime function that charges the card (1051 SeedPacket::Draw 618
        // GetCurrentPlantCost); acceleratedPricePlus is the 1051 DrawSeedPacket 540 result for
        // theUseCurrentCost=false callers (append "+" to the base price, e.g. "250+").
        var resolved = SeedPacketPresentation.Resolve(_cards, cardId, imitaterTargetId,
            displayCostOverride, showPriceOverride, FindCost, acceleratedPricePlus);
        if (resolved is null)
        {
            var fallback = SeedPacketPresentation.FallbackIdentity(cardId, ResolveCost(null, cardId));
            resolved = SeedPacketPresentation.ResolveIdentity(fallback, string.Empty, _cards,
                displayCostOverride, showPriceOverride, FindCost, acceleratedPricePlus);
        }
        DrawFace(canvas, resolved.Value, origin, scale, style, priceFont, clipRect, alpha, drawArt);
    }

    /// <summary>
    /// Draw one packet from a CardIdentity. Works for Actor-backed plant cards and for
    /// non-Actor cards with explicit reanim art (EXPLODE_O_NUT) or image art.
    /// Price is drawn only when style.DrawCost &amp;&amp; identity.ShowPrice &amp;&amp; cost != null.
    /// </summary>
    public void Draw(CanvasItem canvas, CardIdentity identity, Vector2 origin, float scale,
        SeedPacketStyle style, MenuFont? priceFont, Rect2? clipRect = null, float alpha = 1f)
    {
        if (canvas == null || identity == null || string.IsNullOrWhiteSpace(identity.Id) || scale <= 0f || alpha <= 0f)
            return;
        // The identity overload is now a thin adapter over the same resolver (no target).
        var face = SeedPacketPresentation.ResolveIdentity(identity, string.Empty, _cards, null, null, FindCost);
        DrawFace(canvas, face, origin, scale, style, priceFont, clipRect, alpha);
    }

    /// <summary>v1.1.2: draw one already-resolved face. This is the only composition entry
    /// used by every card-packet display position (standard Draw overloads resolve first).
    /// drawArt=false keeps the canonical base + price (+ dark pass) and leaves the plant
    /// illustration to a live award-pose child; nothing else changes.</summary>
    public void DrawFace(CanvasItem canvas, SeedPacketFace face, Vector2 origin, float scale,
        SeedPacketStyle style, MenuFont? priceFont, Rect2? clipRect = null, float alpha = 1f,
        bool drawArt = true)
    {
        if (canvas == null || scale <= 0f || alpha <= 0f)
            return;
        LastImitaterTargetId = face.ImitationTarget?.Id ?? string.Empty;
        LastImitaterFilter = face.Filter;
        LastFaceBaseId = face.BaseIdentity.Id;
        DrawCore(canvas, face, origin, scale, style, priceFont, clipRect, alpha, drawArt);
    }

    /// <summary>r60 effective cached-illustration rectangle in card-local 1x pixels.
    /// Fitted is true only when the last-resort synthetic guard had to shrink a card that carries
    /// no original per-seed layout data (no actorCardArt override, no original pre-baked sheet).</summary>
    public readonly record struct SeedPacketArtLayout(
        float Left, float Top, float Width, float Height, bool Fitted, float FitScale, bool UseNativeFrame);

    /// <summary>
    /// Effective card-local frame for an Actor/Reanim cached illustration.
    /// Original SeedPacket::DrawSeedPacket layout: 120x120 cache with 20 px padding drawn at
    /// aScale (default .5 → 60x60 at (-5,-1)); an actorCardArt override carries the original
    /// relative scale and anchor delta (e.g. Fume/Doom .8 delta(3,4) → 48x48 at (0,5); Grave
    /// .8 delta(5,7) → 48x48 at (2,8)). Those source values are authoritative and are never
    /// passed through the synthetic CardArtFit guard (r60: Grave was shrunk again to .8485 at
    /// a wrong anchor when its original layout data was missing). Only a card with no original
    /// layout data at all still gets the last-resort safe-window guard, and DrawCore logs it.
    /// </summary>
    public static SeedPacketArtLayout ResolveActorArtLayout(CardIdentity identity, SeedPacketPlantArt art)
    {
        ArgumentNullException.ThrowIfNull(identity);
        ArgumentNullException.ThrowIfNull(art);
        var baseScaleX = identity.ArtScaleX * identity.ActorArtScaleX;
        var baseScaleY = identity.ArtScaleY * identity.ActorArtScaleY;
        var baseOffsetX = identity.ArtOffsetX + identity.ActorArtOffsetX;
        var baseOffsetY = identity.ArtOffsetY + identity.ActorArtOffsetY;
        if (identity.ZombieCacheLayout)
        {
            // v1.1.0 ReanimatorCache::MakeCachedZombieFrame: a 200x210 native frame drawn by
            // PvzpDrawImageScaledF at (posX, posY) with the graphics scale (SeedPacket aScale).
            // SeedPacket::DrawSeedPacket adds +1 to aOffsetY (line 517) and there is no
            // 120x120 plant anchor/padding. The rasterised cache size is the identity's
            // ActorArtCacheWidth/Height (200/210); the source scale values (e.g. normal .35,
            // Gargantuar .23) are the absolute graphics scale stored in ArtScaleX/Y.
            // v1.1.10: the 1051 cache is a FIXED 200x210 image; MakeCachedZombieFrame parts that
            // fall outside are clipped by the Graphics, and DrawCachedZombie draws the whole
            // rectangle at (posX, posY) scaled by g->mScale. The v1.1.3 overflow guard therefore
            // must never enlarge or shift a zombie card frame (it did at graphicsScale > 1:
            // ZOMBONI pads (44,0,0,0) -> left 1.9 / width 56.1 instead of 12 / 46; GARGANTUAR
            // (6,2,0,12) -> (2.6,3.5,47.4,51.5) instead of (4,4,46,48.3), and a padded texture
            // squeezed into a 200-wide frame). Always use the canonical rect and ignore pads;
            // HD still uses the 2x rasterised frame mapped onto this same logical box.
            var zNativeW = identity.ActorArtCacheWidth > 0 ? identity.ActorArtCacheWidth : 200;
            var zNativeH = identity.ActorArtCacheHeight > 0 ? identity.ActorArtCacheHeight : 210;
            return new SeedPacketArtLayout(identity.ArtOffsetX, identity.ArtOffsetY + 1f,
                zNativeW * baseScaleX, zNativeH * baseScaleY, false, 1f, UseNativeFrame: true);
        }
        // v1.1.3 overflow guard: art.NativeWidth/Height include CachePad* on overflowing
        // sides, and the raster origin was shifted by the same pads. Each cache texel maps at
        // PlantScale*baseScale; subtract pad*that from the frame position so a canonical cache
        // pixel lands at exactly its old card-local coordinate (old visible pixels do not move;
        // the widened frame only adds the formerly clipped content above/left). Cards without
        // overflow have zero pads and keep the exact pre-v1.1.3 rectangle.
        var frameLeft = SeedPacketLayout.PlantOffsetX + baseOffsetX -
                        SeedPacketLayout.CachedFramePadding * SeedPacketLayout.PlantScale * baseScaleX -
                        art.CachePadLeft * SeedPacketLayout.PlantScale * baseScaleX;
        var frameTop = SeedPacketLayout.PlantOffsetY + baseOffsetY -
                       SeedPacketLayout.CachedFramePadding * SeedPacketLayout.PlantScale * baseScaleY -
                       art.CachePadTop * SeedPacketLayout.PlantScale * baseScaleY;
        // R152: baseScale is relative to120 (@.5 =>60px). Wide native buffers scale the
        // actual frame:160@.35=56, 200@.26=52; frameWidth=60*relative*(native/120).
        var nativeRatioX = Math.Max(1, art.NativeWidth) / (float)SeedPacketLayout.CachedFrameSize;
        var nativeRatioY = Math.Max(1, art.NativeHeight) / (float)SeedPacketLayout.CachedFrameSize;
        var frameWidth = SeedPacketLayout.PlantFrameScreenWidth * baseScaleX * nativeRatioX;
        var frameHeight = SeedPacketLayout.PlantFrameScreenHeight * baseScaleY * nativeRatioY;
        var fitted = false;
        var fitScale = 1f;
        var hasAuthoredLayout = identity.HasActorArtOverride || identity.HasSheetArt;
        var nativeW = Math.Max(1, art.NativeWidth);
        var nativeH = Math.Max(1, art.NativeHeight);
        if (!hasAuthoredLayout && art.HasContentBounds && baseScaleX > 0f && baseScaleY > 0f)
        {
            // Last-resort only, for a card with no original art layout data: opaque bounds at
            // 1x are contained in the illustration window (uniform, bottom-centre anchored).
            // Cards with authored original layout data never enter this branch.
            var content = new CardArtBounds(
                frameLeft + art.ContentLeft * frameWidth / nativeW,
                frameTop + art.ContentTop * frameHeight / nativeH,
                frameLeft + art.ContentRight * frameWidth / nativeW,
                frameTop + art.ContentBottom * frameHeight / nativeH);
            var fit = CardArtFit.Fit(content, CardArtFit.SafeIllustrationWindow);
            if (!fit.IsIdentity)
            {
                frameLeft = frameLeft * fit.Scale + fit.TranslateX;
                frameTop = frameTop * fit.Scale + fit.TranslateY;
                frameWidth *= fit.Scale;
                frameHeight *= fit.Scale;
                fitted = true;
                fitScale = fit.Scale;
            }
        }
        var unitScale = MathF.Abs(baseScaleX - 1f) < 1e-4f && MathF.Abs(baseScaleY - 1f) < 1e-4f;
        // Legacy r21/r60 diagnostic: true when this original layout would have bypassed the
        // 60x60 half mip. r115 DrawCore samples HighResolutionFrame (or NativeFrame for
        // hand-built probe art) for every card with cached reanim art; the sheet fallback
        // below is used only when that cache is unavailable.
        return new SeedPacketArtLayout(frameLeft, frameTop, frameWidth, frameHeight, fitted, fitScale,
            UseNativeFrame: fitted || !unitScale);
    }

    private void DrawCore(CanvasItem canvas, SeedPacketFace face, Vector2 origin, float scale,
        SeedPacketStyle style, MenuFont? priceFont, Rect2? clipRect, float alpha = 1f,
        bool drawArt = true)
    {
        LastCostText = string.Empty;
        var identity = face.BaseIdentity;
        var artIdentity = face.ArtIdentity;
        var imitationTarget = face.ImitationTarget;
        var x = origin.X;
        var y = origin.Y;
        var w = SeedPacketLayout.Width * scale;
        var h = SeedPacketLayout.Height * scale;
        // Optional hardware-independent packet clip (g->SetClipRect): every packet layer is
        // cropped to the same destination rectangle so an entering conveyor packet shows only
        // its visible slice. clipRect == null keeps the pre-existing draw calls untouched.
        // DrawSeedPacket L274-283: the base colorize of the whole packet (background +
        // cached plant). Grayness != 255 wins (unaffordable 128 / cutscene gray); else a
        // positive percentDark colorizes the base to RGB 128. This is a generic cooldown
        // layer, independent of plant art, frame, size, cost or affordability.
        var baseGrayness = SeedPacketLayout.BaseGrayness(style.Grayness, style.PercentDark);
        var tint = baseGrayness == SeedPacketLayout.FullGrayness
            ? Colors.White
            : new Color(baseGrayness / 255f, baseGrayness / 255f, baseGrayness / 255f, 1f);
        // r141 Coin::GetColor: a fading COIN_USABLE_SEED_PACKET draws with a linear alpha
        // (PvzpAnimateCurve(15,0,mFadeCount,255,0,LINEAR)); callers pass fadeCount/15 here.
        if (alpha < 1f)
            tint = new Color(tint.R, tint.G, tint.B, tint.A * Mathf.Clamp(alpha, 0f, 1f));

        // 1. R142: use the award/picked-up SeedPacket_Larger art as the background for EVERY
        // rendered plant packet at ALL scales (store, chooser, seed bank, conveyor). Its mip
        // chain gives the 1x draw a crisp 50x70 box-filtered copy; seeds.png stays as the
        // graceful fallback only when the larger asset is absent. Plant art, tint/grayness,
        // cooldown darkening, price, clipping and card identity are unchanged below.
        var seeds = _assets.Texture(SeedsTextureName);
        var backgroundCel = Math.Clamp(face.PacketBackgroundCel, 0, SeedPacketLayout.SeedsCelCount - 1);
        Texture2D? larger = PacketBackgroundForScale(scale, backgroundCel);
        LastBackgroundSource = larger != null ? "larger-mip" : seeds != null ? "seeds" : "solid";
        LastBackgroundTextureWidth = larger?.GetWidth() ?? 0;
        LastBackgroundVariantCel = larger != null ? backgroundCel : -1;
        if (larger != null)
        {
            DrawTextureFullClipped(canvas, larger, new Rect2(x, y, w, h), tint, clipRect);
        }
        else if (seeds != null)
        {
            var src = new Rect2(backgroundCel * SeedPacketLayout.SeedsCelWidth, 0f,
                SeedPacketLayout.SeedsCelWidth, SeedPacketLayout.SeedsCelHeight);
            DrawTextureRegionClipped(canvas, seeds, new Rect2(x, y, w, h), src, tint, clipRect);
        }
        else
        {
            DrawSolidRectClipped(canvas, new Rect2(x, y, w, h), new Color(0.18f, 0.2f, 0.12f) * tint, clipRect);
        }

        // 2. illustration. Actor / explicit Reanim cards use the ReanimatorCache-equivalent
        // 120x120 frame (default 60x60 at card-local (-5,-1), reanim origin (5,9)); image
        // cards draw their texture inside the same packet base, with price still optional.
        LastIllustrationSource = "none";
        Texture2D? artTexture = null;
        Rect2 artRect = default;
        var artIsSheet = false;
        var sheetSource = default(Rect2);
        if (drawArt && artIdentity.ArtKind == CardArtKind.Image)
        {
            var imageTexture = ResolveCardImage(artIdentity.ImageFile);
            if (imageTexture != null)
            {
                artTexture = imageTexture;
                artRect = ResolveImageRect(artIdentity, imageTexture, x, y, scale);
                LastIllustrationSource = "image";
                DrawTextureFullClipped(canvas, artTexture, artRect, tint, clipRect);
            }
            else
            {
                WarnOnce($"image:{identity.Id}:{identity.ImageFile}",
                    $"SEEDPACKET r26 image missing card={identity.Id} file={identity.ImageFile}");
            }
        }
        else if (drawArt && artIdentity.ArtKind is CardArtKind.Actor or CardArtKind.Reanim)
        {
            // v1.1.3 (1051 SeedPacketDrawSeed 0x487380, SeedPacket.cpp:214-286): when the
            // effective graphics scale is <= 1 the 13 sheet-backed seeds draw their pre-baked
            // IMAGE_PACKET_PLANTS cel (WINTER_MELON=11, MELON_PULT=10, COB_CANNON=7, ...);
            // above 1 they use the port HD reanim cache. The port's packet draw scale is the
            // 800x600 logical card scale, so the source g->mScaleX equivalent is the root
            // viewport canvas_items stretch (800x600=1, 1280x720=1.2, 1920x1080=1.8).
            // artIdentity is already the Imitater target, so the same split and the resolved
            // wash filter apply to a copied seed (e.g. Imitater->MELON_PULT uses washed cel 10,
            // Imitater->POTATO_MINE less-washed cel 0; non-Imitater cards have filter None).
            var graphicsScale = EffectiveGraphicsScale(canvas);
            var artSource = SeedPacketPresentation.ResolveArtSource(face, graphicsScale);
            LastGraphicsScale = graphicsScale;
            LastArtSource = artSource;
            var usePacketPlantsCel = artSource == SeedPacketArtSource.PacketPlantsCel;
            // v1.1.10: zombie seed cards use the fixed 200x210 1051 ReanimatorCache rect at every
            // scale; the v1.1.3 >1 overflow guard is for plant caches only.
            var overflowGuard = graphicsScale > 1f + 1e-6f && !artIdentity.ZombieCacheLayout;
            var usedSheet = false;
            if (usePacketPlantsCel && TryResolveSheetArt(artIdentity, out var sheetCel, out var sheetCelRect))
            {
                // SeedPacketDrawSeed:218-226 applies the Imitater wash to the packet_plants
                // image itself; filter the whole 650x70 sheet once and draw the target cel.
                var filtered = sheetCel;
                if (face.Filter != SeedPacketFilterKind.None)
                {
                    var lessWashed = face.Filter == SeedPacketFilterKind.LessWashedOut;
                    var washKey = $"sheet|{artIdentity.Id}|{artIdentity.SheetTexture}|{artIdentity.SheetColumn},{artIdentity.SheetRow}|" +
                                  (lessWashed ? "less" : "washed");
                    if (!_washedTargetArt.TryGetValue(washKey, out var washedSheet) ||
                        !string.Equals(washedSheet.SourceKey, washKey, StringComparison.Ordinal))
                    {
                        washedSheet = (washKey, BakeWashedOutArt(sheetCel, lessWashed));
                        _washedTargetArt[washKey] = washedSheet;
                    }
                    filtered = washedSheet.Texture;
                }
                artTexture = filtered;
                sheetSource = sheetCelRect;
                artIsSheet = true;
                artRect = new Rect2(x, y, w, h);
                LastIllustrationSource = "sheet";
                usedSheet = true;
                DrawTextureRegionClipped(canvas, artTexture, artRect, sheetSource, tint, clipRect);
            }
            if (!usedSheet && TryGetCardArt(artIdentity, overflowGuard, out var art) && art.HasPlant)
            {
                // DrawCachedPlant: the 120x120 original cache has -20,-20 padding → at 1x
                // default 60x60 at card-local (-5,-1), reanim origin (5,9). Actor card data
                // (cards.json actorCardArt, original SeedPacket::DrawSeedPacket) supplies the
                // scale/anchor for Chomper/Fume/Doom/Grave etc. ResolveActorArtLayout keeps
                // every original layout and the last-resort CardArtFit rules unchanged.
                var layout = ResolveActorArtLayout(artIdentity, art);
                if (layout.Fitted)
                    WarnOnce($"fit:{identity.Id}:{layout.FitScale:0.####}",
                        $"SEEDPACKET r60 last-resort card fit card={identity.Id} scale={layout.FitScale:0.####} " +
                        $"frame=({layout.Left:0.##},{layout.Top:0.##},{layout.Width:0.##},{layout.Height:0.##})");
                // HD frame has identical normalized cache coordinates to NativeFrame (2x texels),
                // so the unchanged layout rectangle is the only destination. NativeFrame is the
                // safe fallback for synthetic/hand-built SeedPacketPlantArt instances in probes.
                artTexture = art.HighResolutionFrame ?? art.NativeFrame!;
                if (face.Filter != SeedPacketFilterKind.None)
                {
                    // 1051 SeedPacket.cpp:221-225 and ReanimationLawn.cpp:60-65: Imitater targets
                    // normally use FILTER_EFFECT_WASHED_OUT (HSL sat*.2, lum*1.8), except
                    // HYPNOSHROOM/SQUASH/POTATOMINE/GARLIC/LILYPAD which use LESS_WASHED_OUT
                    // (sat*.3, lum*1.2). The filter choice comes from the shared resolver; this
                    // renderer only bakes/caches the texture.
                    var lessWashed = face.Filter == SeedPacketFilterKind.LessWashedOut;
                    var washedKey = art.SourceKey +
                                     $"|pads={art.CachePadLeft},{art.CachePadTop},{art.CachePadRight},{art.CachePadBottom}" +
                                     (lessWashed ? "|im-imitater-less" : "|im-imitater-washed");
                    if (!_washedTargetArt.TryGetValue(artIdentity.Id, out var washed) ||
                        !string.Equals(washed.SourceKey, washedKey, StringComparison.Ordinal))
                    {
                        washed = (washedKey, BakeWashedOutArt(artTexture, lessWashed));
                        _washedTargetArt[artIdentity.Id] = washed;
                    }
                    artTexture = washed.Texture;
                }
                artRect = new Rect2(x + layout.Left * scale, y + layout.Top * scale, layout.Width * scale, layout.Height * scale);
                LastIllustrationSource = "reanim";
                if (artIdentity.MirrorX)
                    DrawTextureRegionFlippedClipped(canvas, artTexture, artRect,
                        new Rect2(0f, 0f, artTexture.GetWidth(), artTexture.GetHeight()), tint, clipRect);
                else
                    DrawTextureFullClipped(canvas, artTexture, artRect, tint, clipRect);
            }
            else if (!usedSheet && !usePacketPlantsCel && artIdentity.ArtKind == CardArtKind.Actor && artIdentity.HasSheetArt &&
                     scale <= artIdentity.SheetMaxScale + 1e-6f &&
                     TryResolveSheetArt(artIdentity, out var sheetFallback, out var sheetFallbackRect))
            {
                // Last-resort only: this Actor has no reanim cache at all (sheet-only cards, or
                // the cache could not be built). Keep the original pre-baked cel visible rather
                // than showing a blank illustration; packet_plants.png is identical in both paks.
                artTexture = sheetFallback;
                sheetSource = sheetFallbackRect;
                artIsSheet = true;
                artRect = new Rect2(x, y, w, h);
                LastIllustrationSource = "sheet";
                DrawTextureRegionClipped(canvas, artTexture, artRect, sheetFallbackRect, tint, clipRect);
            }
        }

        // 3. darkening pass for cooldown/selected: only background + illustration, clipped to
        // the top round(68p)+2 rows (scaled), RGB(64,64,64) — the price is drawn afterwards.
        var darkHeight1x = SeedPacketLayout.DarkHeight(style.PercentDark);
        if (darkHeight1x > 0f)
        {
            var darkTint = new Color(SeedPacketLayout.DarkRGB / 255f, SeedPacketLayout.DarkRGB / 255f,
                SeedPacketLayout.DarkRGB / 255f, Mathf.Clamp(alpha, 0f, 1f));
            var clipH = darkHeight1x * scale;
            if (larger != null)
            {
                var lw = larger.GetWidth();
                var lh = larger.GetHeight();
                var srcH = lh * (clipH / h);
                DrawTextureRegionClipped(canvas, larger, new Rect2(x, y, w, clipH),
                    new Rect2(0f, 0f, lw, srcH), darkTint, clipRect);
            }
            else if (seeds != null)
            {
                var src = new Rect2(backgroundCel * SeedPacketLayout.SeedsCelWidth, 0f,
                    SeedPacketLayout.SeedsCelWidth, darkHeight1x);
                DrawTextureRegionClipped(canvas, seeds, new Rect2(x, y, w, clipH), src, darkTint, clipRect);
            }
            if (artTexture != null && artIsSheet)
            {
                // Original dark pass redraws the same SeedPacketDrawSeed image clipped to
                // the top aDarknessHeight rows. Only the vertical clip differs from normal.
                var visibleH = MathF.Min(clipH, artRect.Size.Y);
                if (visibleH > 0f && artRect.Size.Y > 0f)
                {
                    var srcH = sheetSource.Size.Y * (visibleH / artRect.Size.Y);
                    DrawTextureRegionClipped(canvas, artTexture, new Rect2(x, y, w, visibleH),
                        new Rect2(sheetSource.Position.X, sheetSource.Position.Y, sheetSource.Size.X, srcH), darkTint, clipRect);
                }
            }
            else if (artTexture != null)
            {
                var ix0 = MathF.Max(x, artRect.Position.X);
                var iy0 = MathF.Max(y, artRect.Position.Y);
                var ix1 = MathF.Min(x + w, artRect.End.X);
                var iy1 = MathF.Min(y + clipH, artRect.End.Y);
                if (ix1 > ix0 && iy1 > iy0 && artRect.Size.X > 0f && artRect.Size.Y > 0f)
                {
                    var sx = artTexture.GetWidth() / artRect.Size.X;
                    var sy = artTexture.GetHeight() / artRect.Size.Y;
                    var srcTop = (iy0 - artRect.Position.Y) * sy;
                    var srcW = (ix1 - ix0) * sx;
                    var srcH = (iy1 - iy0) * sy;
                    if (artIdentity.MirrorX)
                    {
                        // v1.2.6: the illustration pass mirrors the frame inside artRect
                        // (1051 Plant::DrawSeedType 4181-4185), so canvas [ix0, ix1] shows the
                        // source range starting at texW - (ix1 - artRect.X) * sx. The v1.1.0 code
                        // passed the un-mirrored range here; together with the broken flipped
                        // helper the dark pass either drew nothing (Godot 4.8 drops negative-width
                        // rects) or darkened the opposite-facing silhouette.
                        var mirroredSrcX = artTexture.GetWidth() - (ix1 - artRect.Position.X) * sx;
                        DrawTextureRegionFlippedClipped(canvas, artTexture, new Rect2(ix0, iy0, ix1 - ix0, iy1 - iy0),
                            new Rect2(mirroredSrcX, srcTop, srcW, srcH), darkTint, clipRect);
                    }
                    else
                    {
                        DrawTextureRegionClipped(canvas, artTexture, new Rect2(ix0, iy0, ix1 - ix0, iy1 - iy0),
                            new Rect2((ix0 - artRect.Position.X) * sx, srcTop, srcW, srcH), darkTint, clipRect);
                    }
                }
            }
        }

        // 4. Pico129 cost: baseline = y + (native ascent 10 + 54)*scale, right edge
        // 32*scale, pure black in every state (native 1.0.0.1051 gray packet screenshot).
        // Price-less cards (CardIdentity.ShowPrice=false or Cost=null) draw no price at all;
        // callers also pass SeedPacketStyle.DrawCost=false for conveyor packets.
        if (!style.DrawCost || priceFont == null || !face.ShowPrice)
            return;
        // R150/v1.1.2: the displayed price is the resolver's DisplayCost (Imitater = target
        // cost, callers may pass a position-specific override such as Beghouled).
        if (face.DisplayCost is not { } value)
            return;
        // v1.3.0 v130-price-display: 1051 SeedPacket.cpp 537-554 DrawSeedPacket. The numeric
        // value is the resolved display cost (battle bank: the runtime GetCurrentPlantCost
        // override; non-battle: the live base PlantDef.Cost / Imitater target cost). The "+" is
        // appended only for theUseCurrentCost=false callers whose resolved seed
        // (Imitater -> copied target) passes Board::PlantUsesAcceleratedPricing.
        var text = SeedPacketLayout.CostText(value, face.CostPlusSuffix);
        LastCostText = text;
        // v1.1.8 v118-fonts: CN_V2 draws the packet price with the cn12 face (gdi42 font1)
        // using cell_w (= xadvance - 1) advances and the CN_V2 PICO129 ascent 12. Local
        // CN_V2 references: Almanac "100" ink x=41..56, y=150..157 for card (26,92) and
        // Last Stand bank "200" ink x=103..119, y=66..73 for card (88,8). EN 1051 keeps
        // PICO129 (ascent 10) unchanged.
        var cnV2Cost = string.Equals(priceFont.Name, CnV2FontText.PriceFontName, StringComparison.Ordinal);
        if (cnV2Cost && face.CostPlusSuffix && !priceFont.Covers("+"))
        {
            // v1.3.0: the CN_V2 cn12 price face has no U+002B glyph (1543 chars, id 43 absent;
            // cn12b/cn13/... are the same). 1051 PICO129 does have it (5x12 cell, xadvance 7 ->
            // gdi42 cell_w 6, the same advance as a CN price digit). Draw the numeric part with
            // the CN face and append the 1051 PICO129 "+" bitmap on the same baseline at the
            // pen after the digits; total advance = digits cell_w sum + 6, still right-anchored
            // at x + 32*scale. EN draws the whole "250+" string from PICO129 natively.
            var plusFont = _assets.Font("Pico129");
            if (plusFont != null && plusFont.TryGetGlyph('+', out var plusGlyph))
            {
                var digits = SeedPacketLayout.CostText(value);
                var digitsAdvance = CnV2FontText.Measure(priceFont, digits, 1f);
                var plusAdvance = Math.Max(1, plusGlyph.XAdvance - 1);
                var mixedOriginX = SeedPacketLayout.CostOriginX(x, digitsAdvance + plusAdvance, scale);
                var mixedBaselineY = SeedPacketLayout.CostBaselineY(y, SeedPacketLayout.CnCostAscent, scale);
                var digitsBounds = priceFont.InkBounds(digits, scale);
                CnV2FontText.Draw(canvas, priceFont, digits,
                    new Vector2(mixedOriginX + digitsBounds.Left, mixedBaselineY + digitsBounds.Top), scale, Colors.Black);
                var plusPenX = mixedOriginX + digitsAdvance * scale;
                canvas.DrawTextureRectRegion(plusFont.Page,
                    new Rect2(plusPenX + plusGlyph.XOffset * scale, mixedBaselineY + plusGlyph.YOffset * scale,
                        plusGlyph.Width * scale, plusGlyph.Height * scale),
                    new Rect2(plusGlyph.X, plusGlyph.Y, plusGlyph.Width, plusGlyph.Height), Colors.Black);
                return;
            }
        }
        var advanceWidth = cnV2Cost ? CnV2FontText.Measure(priceFont, text, 1f) : priceFont.Measure(text, 1f);
        var originX = SeedPacketLayout.CostOriginX(x, advanceWidth, scale);
        var baselineY = SeedPacketLayout.CostBaselineY(y,
            cnV2Cost ? SeedPacketLayout.CnCostAscent : SeedPacketLayout.CostAscent, scale);
        var bounds = priceFont.InkBounds(text, scale);
        var costTopLeft = new Vector2(originX + bounds.Left, baselineY + bounds.Top);
        if (cnV2Cost)
            CnV2FontText.Draw(canvas, priceFont, text, costTopLeft, scale, Colors.Black);
        else
            priceFont.Draw(canvas, text, costTopLeft, scale, Colors.Black);
    }

    /// <summary>R142/R144: choose a pre-downsampled HD level of the packet background.
    /// Cel2 uses SeedPacket_Larger directly; cel1 (upgrade purple) and cel0 (Imitater gray)
    /// use HD variants derived from that 2x source using the original low-res cel1/cel0 as
    /// colour reference. Unknown special cels return null => original seeds.png cel fallback.</summary>
    private Texture2D? PacketBackgroundForScale(float scale, int backgroundCel)
    {
        var source = _assets.Texture(LargerTextureName);
        if (source == null) return null;
        Texture2D[]? mips;
        if (backgroundCel == SeedPacketLayout.NormalDayPacketCel)
        {
            EnsureLargerPacketMips(source);
            mips = _largerPacketMips;
        }
        else if (backgroundCel is 0 or 1)
        {
            if (!_backgroundVariantMips.TryGetValue(backgroundCel, out mips))
            {
                mips = BuildColoredPacketBackgroundMips(source, backgroundCel);
                if (mips != null) _backgroundVariantMips[backgroundCel] = mips;
            }
        }
        else
        {
            return null;
        }
        if (mips == null || mips.Length == 0) return source;
        var targetWidth = SeedPacketLayout.Width * Math.Max(0.001f, scale);
        foreach (var mip in mips)
            if (mip.GetWidth() + 0.001f >= targetWidth)
                return mip;
        return mips[^1];
    }

    /// <summary>R144 HD semantic packet colours. The original seeds.png cels 0/1/2 are the
    /// pale-gray Imitater, purple Plant-IsUpgrade card, and normal green card. Reuse the 2x
    /// SeedPacket_Larger art as the detail source and the original cel1/cel0 coarse colours as
    /// palette reference: per-channel ratio for purple preserves the yellow sun and shading;
    /// luminance-ratio grayscale for Imitater preserves high-res edges. Alpha remains from HD.
    /// A 100x140 variant + alpha-weighted mip chain is cached; failure falls back to seeds.png.</summary>
    private Texture2D[]? BuildColoredPacketBackgroundMips(Texture2D source, int cel)
    {
        try
        {
            var hd = source.GetImage();
            var seeds = _assets.Texture(SeedsTextureName)?.GetImage();
            if (hd == null || hd.IsEmpty() || seeds == null || seeds.IsEmpty()) return null;
            if (hd.IsCompressed()) hd.Decompress();
            if (hd.GetFormat() != Image.Format.Rgba8) hd.Convert(Image.Format.Rgba8);
            if (seeds.IsCompressed()) seeds.Decompress();
            if (seeds.GetFormat() != Image.Format.Rgba8) seeds.Convert(Image.Format.Rgba8);
            var sw = seeds.GetWidth(); var hw = hd.GetWidth(); var hh = hd.GetHeight();
            if (sw < 150 || hw != 100 || hh != 140) return null;
            var hb = hd.GetData(); var sb = seeds.GetData(); var dst = new byte[hb.Length];
            for (var y = 0; y < hh; y++)
            for (var x = 0; x < hw; x++)
            {
                var i = (y * hw + x) * 4;
                var a = hb[i + 3];
                if (a == 0) continue;
                var lx = Math.Min(49, x * 50 / hw); var ly = Math.Min(69, y * 70 / hh); var row = ly * sw;
                var bi = (row + 100 + lx) * 4; // original green normal cel2 colour reference
                var ti = (row + cel * 50 + lx) * 4; // target semantic cel
                var br = (double)sb[bi]; var bg = (double)sb[bi + 1]; var bb = (double)sb[bi + 2];
                var tr = (double)sb[ti]; var tg = (double)sb[ti + 1]; var tb = (double)sb[ti + 2];
                var ta = sb[ti + 3];
                if (ta == 0) { dst[i] = hb[i]; dst[i + 1] = hb[i + 1]; dst[i + 2] = hb[i + 2]; dst[i + 3] = a; continue; }
                if (cel == 0)
                {
                    var baseLuma = 0.299 * br + 0.587 * bg + 0.114 * bb;
                    var targetGray = 0.299 * tr + 0.587 * tg + 0.114 * tb;
                    var ratio = targetGray / Math.Max(1.0, baseLuma);
                    var luma = (0.299 * hb[i] + 0.587 * hb[i + 1] + 0.114 * hb[i + 2]) * ratio;
                    var v = (byte)Math.Clamp((int)Math.Floor(luma + 0.5), 0, 255);
                    dst[i] = v; dst[i + 1] = v; dst[i + 2] = v;
                }
                else
                {
                    dst[i] = (byte)Math.Clamp((int)Math.Floor(hb[i] * ((tr + 1.0) / (br + 1.0)) + 0.5), 0, 255);
                    dst[i + 1] = (byte)Math.Clamp((int)Math.Floor(hb[i + 1] * ((tg + 1.0) / (bg + 1.0)) + 0.5), 0, 255);
                    dst[i + 2] = (byte)Math.Clamp((int)Math.Floor(hb[i + 2] * ((tb + 1.0) / (bb + 1.0)) + 0.5), 0, 255);
                }
                dst[i + 3] = a;
            }
            var variant = Image.CreateFromData(hw, hh, false, Image.Format.Rgba8, dst);
            var levels = new List<Texture2D> { ImageTexture.CreateFromImage(variant) };
            var current = variant;
            while (current.GetWidth() > 4 && current.GetHeight() > 4)
            {
                var next = DownsamplePacketBackgroundHalf(current);
                levels.Add(ImageTexture.CreateFromImage(next));
                current = next;
            }
            levels.Sort((a, b) => a.GetWidth().CompareTo(b.GetWidth()));
            return levels.ToArray();
        }
        catch (Exception exception)
        {
            WarnOnce("colored-bg:" + cel + ":" + exception.Message,
                $"SEEDPACKET R144 colored background cel={cel} failed: {exception.Message}; using seeds.png cel");
            return null;
        }
    }

    private void EnsureLargerPacketMips(Texture2D source)
    {
        if (_largerPacketMips != null) return;
        try
        {
            var image = source.GetImage();
            if (image == null || image.IsEmpty()) { _largerPacketMips = new[] { source }; return; }
            if (image.IsCompressed()) image.Decompress();
            if (image.GetFormat() != Image.Format.Rgba8) image.Convert(Image.Format.Rgba8);
            var levels = new List<Texture2D> { source };
            var current = image;
            while (current.GetWidth() > 4 && current.GetHeight() > 4)
            {
                var next = DownsamplePacketBackgroundHalf(current);
                levels.Add(ImageTexture.CreateFromImage(next));
                current = next;
            }
            levels.Sort((a, b) => a.GetWidth().CompareTo(b.GetWidth()));
            _largerPacketMips = levels.ToArray();
        }
        catch (Exception exception)
        {
            _largerPacketMips = new[] { source };
            WarnOnce("larger-mips:" + exception.Message, "SEEDPACKET R142 larger mip chain failed: " + exception.Message);
        }
    }

    /// <summary>R142 alpha-weighted 2x2 box filter (straight-alpha safe; naive RGB averaging
    /// darkens transparent rounded corners and would make the packet edge look jagged).</summary>
    private static Image DownsamplePacketBackgroundHalf(Image source)
    {
        var width = source.GetWidth();
        var height = source.GetHeight();
        var halfW = width / 2;
        var halfH = height / 2;
        var src = source.GetData();
        var dst = new byte[halfW * halfH * 4];
        for (var y = 0; y < halfH; y++)
        for (var x = 0; x < halfW; x++)
        {
            var sumA = 0L; var sumR = 0L; var sumG = 0L; var sumB = 0L;
            for (var dy = 0; dy < 2; dy++)
            for (var dx = 0; dx < 2; dx++)
            {
                var i = ((y * 2 + dy) * width + x * 2 + dx) * 4;
                var a = src[i + 3];
                sumA += a; sumR += src[i] * a; sumG += src[i + 1] * a; sumB += src[i + 2] * a;
            }
            var o = (y * halfW + x) * 4;
            dst[o + 3] = (byte)Math.Clamp((sumA + 2) / 4, 0, 255);
            if (sumA > 0)
            {
                dst[o] = (byte)Math.Clamp((sumR + sumA / 2) / sumA, 0, 255);
                dst[o + 1] = (byte)Math.Clamp((sumG + sumA / 2) / sumA, 0, 255);
                dst[o + 2] = (byte)Math.Clamp((sumB + sumA / 2) / sumA, 0, 255);
            }
        }
        return Image.CreateFromData(halfW, halfH, false, Image.Format.Rgba8, dst);
    }

    /// <summary>
    /// Draw a whole texture into <paramref name="dest"/>; with a clip rect the visible
    /// destination slice is sampled from the matching source slice (SetClipRect semantics).
    /// clipRect == null executes the original DrawTextureRect call unchanged.
    /// </summary>
    private static void DrawTextureFullClipped(CanvasItem canvas, Texture2D texture, Rect2 dest,
        Color tint, Rect2? clipRect)
    {
        if (clipRect is not { } clip)
        {
            canvas.DrawTextureRect(texture, dest, false, tint);
            return;
        }
        if (!TryClipRegion(dest, new Rect2(0f, 0f, texture.GetWidth(), texture.GetHeight()), clip,
                out var visibleDest, out var visibleSrc))
            return;
        canvas.DrawTextureRectRegion(texture, visibleDest, visibleSrc, tint);
    }

    /// <summary>DrawTextureRectRegion with the same optional SetClipRect crop; null = original call.</summary>
    private static void DrawTextureRegionClipped(CanvasItem canvas, Texture2D texture, Rect2 dest,
        Rect2 src, Color tint, Rect2? clipRect)
    {
        if (clipRect is not { } clip)
        {
            canvas.DrawTextureRectRegion(texture, dest, src, tint);
            return;
        }
        if (!TryClipRegion(dest, src, clip, out var visibleDest, out var visibleSrc))
            return;
        canvas.DrawTextureRectRegion(texture, visibleDest, visibleSrc, tint);
    }

    /// <summary>v1.1.0/v1.2.6 hidden-plant mirror (SEED_LEFTPEATER, 1051 Plant::DrawSeedType
    /// 4181-4185 + ReanimatorCache::DrawCachedPlant/TodDrawImageScaledF): draw <paramref name="src"/>
    /// horizontally mirrored inside <paramref name="dest"/> (source left edge lands on the dest right
    /// edge), honouring the same optional clip rectangle (g-&gt;SetClipRect) as the normal path.
    /// v1.2.6: Godot 4.8 drops DrawTextureRect/DrawTextureRectRegion calls whose destination width is
    /// negative (pixel probe: both halves stay background), which made every LEFTPEATER illustration
    /// (usable vase packet, Plantern reveal) invisible. The mirror is now submitted through the
    /// CanvasItem-local transform matrix: world x = dest.Right - local x, then reset to identity. The
    /// clipped slice is mapped through TryClipFlippedRegion so the surviving source range is the one
    /// the full mirror shows in that destination slice (v1.1.0 mixed visibleDest/visibleSrc).</summary>
    private static void DrawTextureRegionFlippedClipped(CanvasItem canvas, Texture2D texture, Rect2 dest,
        Rect2 src, Color tint, Rect2? clipRect)
    {
        if (!TryClipFlippedRegion(dest, src, clipRect, out var drawDest, out var drawSrc))
            return;
        // local (0,0) maps to (drawDest.Right, drawDest.Top); local +x maps to world -x.
        canvas.DrawSetTransformMatrix(new Transform2D(new Vector2(-1f, 0f), new Vector2(0f, 1f),
            new Vector2(drawDest.Position.X + drawDest.Size.X, drawDest.Position.Y)));
        canvas.DrawTextureRectRegion(texture, new Rect2(0f, 0f, drawDest.Size.X, drawDest.Size.Y), drawSrc, tint);
        canvas.DrawSetTransformMatrix(Transform2D.Identity);
    }

    /// <summary>v1.2.6 pure geometry for the mirrored path: intersect dest with the optional clip,
    /// then express the surviving destination slice as the source slice that the mirrored image
    /// shows there (source x = src.Right - (visible.Right - dest.X) * src.W / dest.W). The darkening
    /// pass and the self-tests use the same function, so the numeric mapping is tested directly.</summary>
    internal static bool TryClipFlippedRegion(Rect2 dest, Rect2 src, Rect2? clipRect,
        out Rect2 drawDest, out Rect2 drawSrc)
    {
        drawDest = default;
        drawSrc = default;
        if (dest.Size.X <= 0f || dest.Size.Y <= 0f || src.Size.X <= 0f || src.Size.Y <= 0f)
            return false;
        var visible = dest;
        if (clipRect is { } clip && !TryClipRegion(dest, src, clip, out visible, out _))
            return false;
        var sx = src.Size.X / dest.Size.X;
        var sy = src.Size.Y / dest.Size.Y;
        drawDest = visible;
        drawSrc = new Rect2(
            src.Position.X + src.Size.X - (visible.End.X - dest.Position.X) * sx,
            src.Position.Y + (visible.Position.Y - dest.Position.Y) * sy,
            visible.Size.X * sx, visible.Size.Y * sy);
        return true;
    }

    private static void DrawSolidRectClipped(CanvasItem canvas, Rect2 rect, Color color, Rect2? clipRect)
    {
        if (clipRect is not { } clip)
        {
            canvas.DrawRect(rect, color);
            return;
        }
        if (!TryClipRegion(rect, rect, clip, out var visibleDest, out _))
            return;
        canvas.DrawRect(visibleDest, color);
    }

    /// <summary>
    /// Intersect one destination rectangle with the clip rect and return the proportional
    /// source rectangle for the surviving slice. An empty intersection draws nothing.
    /// </summary>
    private static bool TryClipRegion(Rect2 dest, Rect2 src, Rect2 clip,
        out Rect2 visibleDest, out Rect2 visibleSrc)
    {
        visibleDest = default;
        visibleSrc = default;
        if (dest.Size.X <= 0f || dest.Size.Y <= 0f || src.Size.X <= 0f || src.Size.Y <= 0f)
            return false;
        var left = MathF.Max(dest.Position.X, clip.Position.X);
        var top = MathF.Max(dest.Position.Y, clip.Position.Y);
        var right = MathF.Min(dest.End.X, clip.End.X);
        var bottom = MathF.Min(dest.End.Y, clip.End.Y);
        if (right <= left || bottom <= top)
            return false;
        var sx = src.Size.X / dest.Size.X;
        var sy = src.Size.Y / dest.Size.Y;
        visibleDest = new Rect2(left, top, right - left, bottom - top);
        visibleSrc = new Rect2(src.Position.X + (left - dest.Position.X) * sx,
            src.Position.Y + (top - dest.Position.Y) * sy,
            (right - left) * sx, (bottom - top) * sy);
        return true;
    }

    /// <summary>Card image art path is relative to the asset root (e.g. "images/foo.png").</summary>
    private Texture2D? ResolveCardImage(string imageFile)
    {
        if (string.IsNullOrWhiteSpace(imageFile))
            return null;
        var normalized = imageFile.Replace('\\', '/').TrimStart('/');
        return _assets.Menu.Texture(normalized);
    }

    /// <summary>v1.1.3: the port draws packets at the fixed 800x600 logical scale, while the
    /// original SeedPacketDrawSeed compares g->mScaleX with 1 to choose between the
    /// packet_plants cel and the reanim cache. The equivalent here is the root viewport
    /// final-transform scale (canvas_items stretch): 800x600=1, 1280x720=1.2, 1920x1080=1.8.
    /// Falls back to physical/logical height for headless/edge cases.</summary>
    private static float EffectiveGraphicsScale(CanvasItem canvas)
    {
        var viewport = canvas.GetViewport();
        if (viewport == null)
            return 1f;
        var sy = MathF.Abs(viewport.GetFinalTransform().Scale.Y);
        if (float.IsFinite(sy) && sy > 0.0001f)
            return sy;
        var visible = viewport.GetVisibleRect().Size.Y;
        var window = viewport.GetWindow();
        if (window != null && visible > 0.0001f && window.Size.Y > 0)
            return window.Size.Y / visible;
        return 1f;
    }

    /// <summary>
    /// Resolve the optional Actor 1x pre-rendered plant cel (original SeedPacketDrawSeed
    /// IMAGE_PACKET_PLANTS path). Sheet cels are always 50x70 = the whole packet rect;
    /// declared only by cards.json actorCardArt (e.g. PotatoMine cel 0). A missing or
    /// out-of-range cel falls back to the fitted reanim path with a one-time warning.
    /// </summary>
    private bool TryResolveSheetArt(CardIdentity identity, out Texture2D texture, out Rect2 source)
    {
        texture = null!;
        source = default;
        var sheet = _assets.Texture(identity.SheetTexture);
        if (sheet == null)
        {
            WarnOnce($"sheet:{identity.Id}:{identity.SheetTexture}",
                $"SEEDPACKET r40 actorCardArt sheet missing card={identity.Id} file={identity.SheetTexture}; using reanim");
            return false;
        }
        var srcX = identity.SheetColumn * SeedPacketLayout.Width;
        var srcY = identity.SheetRow * SeedPacketLayout.Height;
        if (identity.SheetColumn < 0 || identity.SheetRow < 0 || srcX + SeedPacketLayout.Width > sheet.GetWidth() ||
            srcY + SeedPacketLayout.Height > sheet.GetHeight())
        {
            WarnOnce($"sheet-range:{identity.Id}:{identity.SheetColumn}:{identity.SheetRow}",
                $"SEEDPACKET r40 actorCardArt sheet cel out of range card={identity.Id} col={identity.SheetColumn} row={identity.SheetRow} size={sheet.GetWidth()}x{sheet.GetHeight()}; using reanim");
            return false;
        }
        texture = sheet;
        source = new Rect2(srcX, srcY, SeedPacketLayout.Width, SeedPacketLayout.Height);
        return true;
    }

    /// <summary>
    /// Destination rect for ArtKind.Image in screen space. Explicit ImageWidth/ImageHeight
    /// (card-local 1x pixels, origin ImageX/Y default 0) win; otherwise fit proportionally
    /// and centre inside the original plant illustration window (3,12,44,42).
    /// </summary>
    private static Rect2 ResolveImageRect(CardIdentity identity, Texture2D texture, float x, float y, float scale)
    {
        float ix, iy, iw, ih;
        var tw = Math.Max(1, texture.GetWidth());
        var th = Math.Max(1, texture.GetHeight());
        if (identity.ImageWidth is > 0f && identity.ImageHeight is > 0f)
        {
            iw = identity.ImageWidth.Value;
            ih = identity.ImageHeight.Value;
            ix = identity.ImageX ?? 0f;
            iy = identity.ImageY ?? 0f;
        }
        else
        {
            var win = new Rect2(3f, 12f, 44f, 42f);
            var fit = MathF.Min(win.Size.X / tw, win.Size.Y / th);
            iw = tw * fit;
            ih = th * fit;
            ix = identity.ImageX ?? (win.Position.X + (win.Size.X - iw) * 0.5f);
            iy = identity.ImageY ?? (win.Position.Y + (win.Size.Y - ih) * 0.5f);
        }
        return new Rect2(x + ix * scale, y + iy * scale, iw * scale, ih * scale);
    }

    // ---------------------------------------------------------------------
    // First-frame resolution
    // ---------------------------------------------------------------------
    private sealed class Part
    {
        public ReanimTextureInfo Info = null!;
        public int Cel;
        public float Alpha;
        public Transform2D Transform;
        public string Symbol = string.Empty;
    }

    private sealed class ResolvedParts
    {
        public List<Part> Parts = new();
        public string Key = string.Empty;
        public string Kind = "actor";
        public ActorDefinition? Actor;
        public ReanimDefinition? BodyDef;
        public ReanimAnimation? BodyAnim;
        public float BodyAnimTime;
        public float BodyFramePosition;
        public ReanimDefinition? HeadDef;
        public ReanimAnimation? HeadAnim;
        public CardTint Tint = CardTint.White;
        // ReanimatorCache::MakeCachedPlantFrame graphics transform (defaults = 20,20 padding, 1x).
        public float CacheOriginX = SeedPacketLayout.CachedFramePadding;
        public float CacheOriginY = SeedPacketLayout.CachedFramePadding;
        public float CacheScaleX = 1f;
        public float CacheScaleY = 1f;
        public int CacheWidth = SeedPacketLayout.CachedFrameSize;
        public int CacheHeight = SeedPacketLayout.CachedFrameSize;
    }

    private bool TryResolveParts(string cardId, out ResolvedParts resolved)
    {
        resolved = new ResolvedParts();
        if (string.IsNullOrWhiteSpace(cardId))
            return false;
        if (_cards.TryGet(cardId, out var identity))
            return TryResolveParts(identity, out resolved);
        // Unknown card id: keep the legacy seedId → ActorCatalog legacyId path for old/custom data.
        if (!TryLoadActorCatalog(out var catalog) || !catalog.TryGetByLegacyId(cardId, out var legacyActor))
            return false;
        var pseudo = new CardIdentity
        {
            Id = CardCatalog.CanonicalizeId(cardId),
            ArtKind = CardArtKind.Actor,
            IsPlant = true,
        };
        return TryResolveActorParts(pseudo, legacyActor, out resolved);
    }

    private bool TryLoadActorCatalog(out ActorCatalog catalog)
    {
        try
        {
            _catalog ??= ActorCatalog.LoadEmbedded();
            catalog = _catalog;
            return true;
        }
        catch (Exception exception)
        {
            catalog = null!;
            WarnOnce("no-catalog", $"SEEDPACKET r26: actor catalog unavailable: {exception.Message}");
            return false;
        }
    }

    /// <summary>
    /// CardIdentity art resolver:
    ///   Actor  → actor reanim idle frame (+ head layer via attachment overlay), as r21;
    ///   Reanim → explicit definition/animation/animTime from the card identity, then tinted
    ///            (non-Actor cards such as EXPLODE_O_NUT → Wallnut anim_idle × (255,64,64));
    ///   Image / None → no cached reanim (DrawCore renders the image texture / base only).
    /// </summary>
    private bool TryResolveParts(CardIdentity identity, out ResolvedParts resolved)
    {
        resolved = new ResolvedParts();
        if (identity == null || string.IsNullOrWhiteSpace(identity.Id))
            return false;
        if (_assets.ReanimLibrary == null)
        {
            WarnOnce("no-reanim-library", "SEEDPACKET r26: reanim library unavailable; cards draw base+price only");
            return false;
        }
        switch (identity.ArtKind)
        {
            case CardArtKind.Actor:
            {
                if (!TryLoadActorCatalog(out var catalog))
                    return false;
                ActorDefinition? actor = null;
                if (!string.IsNullOrWhiteSpace(identity.ActorId) && ActorId.TryParse(identity.ActorId, out var actorKey) &&
                    catalog.TryGet(actorKey, out var byActorId))
                    actor = byActorId;
                if (actor == null && catalog.TryGetByLegacyId(identity.Id, out var byLegacy))
                    actor = byLegacy;
                if (actor == null)
                {
                    var plant = _data.Plants.FirstOrDefault(p => string.Equals(p.Id, identity.Id, StringComparison.OrdinalIgnoreCase));
                    if (plant != null && ActorId.TryParse(plant.ActorId, out var plantActorKey) &&
                        catalog.TryGet(plantActorKey, out var byPlantActor))
                        actor = byPlantActor;
                }
                if (actor == null || actor.Reanim == null || string.IsNullOrWhiteSpace(actor.Reanim.Body))
                {
                    WarnOnce($"no-reanim:{identity.Id}", $"SEEDPACKET r26: no plant reanim for card={identity.Id}; base+price only");
                    return false;
                }
                return TryResolveActorParts(identity, actor, out resolved);
            }
            case CardArtKind.Reanim:
                return TryResolveExplicitReanimParts(identity, out resolved);
            default:
                return false;
        }
    }

    private bool TryResolveActorParts(CardIdentity identity, ActorDefinition actor, out ResolvedParts resolved)
    {
        resolved = new ResolvedParts();
        var library = _assets.ReanimLibrary!;
        var cardId = identity.Id;
        var visual = actor.Reanim!;
        ReanimDefinition bodyDef;
        try
        {
            bodyDef = library.LoadDefinition(visual.Body);
        }
        catch (Exception exception)
        {
            WarnOnce($"body:{cardId}:{exception.Message}",
                $"SEEDPACKET r26: body reanim '{visual.Body}' failed for card={cardId}: {exception.Message}");
            return false;
        }
        // Actor card-face data override: MakeCachedPlantFrame samples e.g. "anim_armed" for
        // PotatoMine instead of the board idle. Empty override keeps the r21 actor idle clip.
        var hasAnimOverride = !string.IsNullOrWhiteSpace(identity.ActorArtAnimation);
        var wantedAnim = hasAnimOverride ? identity.ActorArtAnimation : visual.BodyIdle;
        var bodyAnim = bodyDef.FindAnimation(wantedAnim);
        if (bodyAnim == null && hasAnimOverride)
        {
            WarnOnce($"actorartanim:{cardId}:{wantedAnim}",
                $"SEEDPACKET r40: actorCardArt animation '{wantedAnim}' missing for card={cardId}; falling back to actor idle");
            bodyAnim = bodyDef.FindAnimation(visual.BodyIdle);
        }
        bodyAnim ??= bodyDef.FirstAnimation;
        if (bodyAnim == null)
        {
            WarnOnce($"bodyanim:{cardId}", $"SEEDPACKET r26: no idle animation in '{visual.Body}' for card={cardId}");
            return false;
        }

        var hidden = new HashSet<string>(visual.HiddenTracks ?? new List<string>(), StringComparer.OrdinalIgnoreCase);
        var parts = new List<Part>();
        // ReanimatorCache::MakeCachedPlantFrame draws "anim_idle" with a fresh Reanimation
        // (mAnimTime 0 = first frame); DrawReanimatorFrame sets mAnimTime=0.15 for
        // REANIM_SUNFLOWER (ReanimationLawn.cpp L98-101), declared in actor data as
        // reanim.cacheAnimTime. Frame position = mAnimTime * (FrameCount - 1).
        var bodyTime = Math.Clamp(identity.ActorArtAnimTime ?? visual.CacheAnimTime, 0f, 0.99999f);
        var bodyFramePosition = bodyTime * Math.Max(0, bodyAnim.FrameCount - 1);
        AppendParts(parts, bodyDef, bodyAnim, bodyFramePosition, Transform2D.Identity, hidden);

        ReanimDefinition? headDef = null;
        ReanimAnimation? headAnim = null;
        if (actor.Attachment is { Track.Length: > 0 } attachment)
        {
            try
            {
                headDef = string.IsNullOrWhiteSpace(visual.Head) ? bodyDef : library.LoadDefinition(visual.Head);
            }
            catch (Exception exception)
            {
                WarnOnce($"head:{cardId}:{exception.Message}",
                    $"SEEDPACKET r26: head reanim '{visual.Head}' failed for card={cardId}: {exception.Message}");
                headDef = null;
            }
            headAnim = headDef?.FindAnimation(visual.HeadIdle);
            if (headDef != null && headAnim != null)
            {
                var overlay = Transform2D.Identity;
                if (bodyDef.FindTrack(attachment.Track) is { } attachTrack)
                {
                    // ReanimPlayer.GetAttachOverlayTransform(attachTrack, headAnimation.StartFrame):
                    // current body pose at the body cursor × inverse(base pose at the head clip's start frame).
                    var current = SampleTrackMatrix(attachTrack, bodyAnim, bodyFramePosition);
                    var basePose = FrameMatrix(attachTrack, headAnim.StartFrame);
                    overlay = current * basePose.AffineInverse();
                }
                // ReanimatorCache draws the second (head) layer at its clip's first frame.
                AppendParts(parts, headDef, headAnim, 0f, overlay, hidden);
            }
        }
        // r116 3-2 Award card: ActorCardArt.extraAnimations mirrors ReanimatorCache's
        // extra head-idle layers. ThreePeater's body anim_idle contains only stems/leaves;
        // the three original head layers are separate same-definition clips (almanac.json
        // extraAnims anim_head_idle1/3/2). Append each at its first frame after the body.
        if (identity.ExtraAnimations is { Count: > 0 })
        {
            foreach (var extraName in identity.ExtraAnimations)
            {
                if (string.IsNullOrWhiteSpace(extraName)) continue;
                var extraAnim = bodyDef.FindAnimation(extraName);
                if (extraAnim == null)
                {
                    WarnOnce($"extraanim:{cardId}:{extraName}", $"SEEDPACKET r116: actor cached layer '{extraName}' missing for card={cardId} reanim={visual.Body}");
                    continue;
                }
                AppendParts(parts, bodyDef, extraAnim, 0f, Transform2D.Identity, hidden);
            }
        }

        // MakeCachedPlantFrame graphics transform: scale about the reanim position inside the
        // 120x120 cache (PotatoMine source data: scale 0.8 at origin 32,32).
        var cacheScaleX = MathF.Max(1e-4f, identity.ActorArtCacheScaleX);
        var cacheScaleY = MathF.Max(1e-4f, identity.ActorArtCacheScaleY);
        var cacheOriginX = float.IsFinite(identity.ActorArtCacheOriginX) ? identity.ActorArtCacheOriginX : SeedPacketLayout.CachedFramePadding;
        var cacheOriginY = float.IsFinite(identity.ActorArtCacheOriginY) ? identity.ActorArtCacheOriginY : SeedPacketLayout.CachedFramePadding;
        return CompleteResolved("actor", identity.Id + "|" + actor.Id, cardId, actor, bodyDef, bodyAnim,
            bodyTime, bodyFramePosition, headDef, headAnim, parts, identity.ArtTint,
            cacheOriginX, cacheOriginY, cacheScaleX, cacheScaleY, out resolved,
            identity.ActorArtCacheWidth, identity.ActorArtCacheHeight);
    }

    /// <summary>
    /// Non-Actor explicit reanim art (cards.json): sample the named animation at AnimTime
    /// using the same cached-frame placement as Actor cards, then apply CardIdentity.ArtTint.
    /// </summary>
    private bool TryResolveExplicitReanimParts(CardIdentity identity, out ResolvedParts resolved)
    {
        resolved = new ResolvedParts();
        var library = _assets.ReanimLibrary!;
        ReanimDefinition bodyDef;
        try
        {
            bodyDef = library.LoadDefinition(identity.Reanim);
        }
        catch (Exception exception)
        {
            WarnOnce($"reanim:{identity.Id}:{exception.Message}",
                $"SEEDPACKET r26: reanim '{identity.Reanim}' failed for card={identity.Id}: {exception.Message}");
            return false;
        }
        var bodyAnim = bodyDef.FindAnimation(identity.Animation) ?? bodyDef.FirstAnimation;
        if (bodyAnim == null)
        {
            WarnOnce($"reanimanim:{identity.Id}", $"SEEDPACKET r26: no animation '{identity.Animation}' in '{identity.Reanim}' for card={identity.Id}");
            return false;
        }
        var bodyTime = Math.Clamp(identity.AnimTime, 0f, 0.99999f);
        var bodyFramePosition = bodyTime * Math.Max(0, bodyAnim.FrameCount - 1);
        var parts = new List<Part>();
        var hidden = new HashSet<string>(identity.HiddenAnimTracks ?? Array.Empty<string>(), StringComparer.OrdinalIgnoreCase);
        AppendParts(parts, bodyDef, bodyAnim, bodyFramePosition, Transform2D.Identity, hidden);
        // r67 almanac: ReanimatorCache::MakeCachedPlantFrame composites extra head/idle layers
        // (anim_head_idle*, anim_splitpea_idle) at their first frame after the body clip.
        if (identity.ExtraAnimations is { Count: > 0 })
        {
            foreach (var extraName in identity.ExtraAnimations)
            {
                if (string.IsNullOrWhiteSpace(extraName))
                    continue;
                var extraAnim = bodyDef.FindAnimation(extraName);
                if (extraAnim == null)
                {
                    WarnOnce($"extraanim:{identity.Id}:{extraName}",
                        $"SEEDPACKET r67: extra cached layer '{extraName}' missing for card={identity.Id} reanim={identity.Reanim}");
                    continue;
                }
                AppendParts(parts, bodyDef, extraAnim, 0f, Transform2D.Identity, hidden);
            }
        }
        return CompleteResolved("reanim", identity.Id, identity.Id, null, bodyDef, bodyAnim,
            bodyTime, bodyFramePosition, null, null, parts, identity.ArtTint,
            identity.ActorArtCacheOriginX, identity.ActorArtCacheOriginY,
            MathF.Max(1e-4f, identity.ActorArtCacheScaleX), MathF.Max(1e-4f, identity.ActorArtCacheScaleY), out resolved,
            identity.ActorArtCacheWidth, identity.ActorArtCacheHeight);
    }

    /// <summary>
    /// Build the source key and ResolvedParts. The key contains actor/reanim identity,
    /// animation/time, tint and every drawn part's texture object id, cel, alpha, transform.
    /// </summary>
    private bool CompleteResolved(string kind, string keyPrefix, string cardId, ActorDefinition? actor,
        ReanimDefinition bodyDef, ReanimAnimation bodyAnim, float bodyTime, float bodyFramePosition,
        ReanimDefinition? headDef, ReanimAnimation? headAnim, List<Part> parts, CardTint tint,
        float cacheOriginX, float cacheOriginY, float cacheScaleX, float cacheScaleY,
        out ResolvedParts resolved, int cacheWidth = SeedPacketLayout.CachedFrameSize,
        int cacheHeight = SeedPacketLayout.CachedFrameSize)
    {
        resolved = new ResolvedParts();
        if (parts.Count == 0)
        {
            WarnOnce($"empty:{cardId}:{bodyDef.Name}",
                $"SEEDPACKET r26: cached frame of card={cardId} reanim={bodyDef.Name} has no visible parts");
            return false;
        }

        var key = new StringBuilder(256);
        key.Append(kind).Append('|').Append(keyPrefix).Append('|').Append(bodyDef.Name).Append('|').Append(bodyAnim.Name)
            .Append('@').Append(bodyAnim.StartFrame).Append('+').Append(F(bodyFramePosition))
            .Append('t').Append(F(bodyTime))
            .Append("|tint=").Append(tint.R).Append(',').Append(tint.G).Append(',').Append(tint.B).Append(',').Append(tint.A);
        if (headDef != null && headAnim != null)
            key.Append('|').Append(headDef.Name).Append('|').Append(headAnim.Name).Append('@').Append(headAnim.StartFrame);
        key.Append("|cache=").Append(F(cacheOriginX)).Append(',').Append(F(cacheOriginY))
            .Append(',').Append(F(cacheScaleX)).Append(',').Append(F(cacheScaleY))
            .Append("|frame=").Append(cacheWidth).Append('x').Append(cacheHeight);
        foreach (var part in parts)
        {
            key.Append('|').Append(part.Symbol).Append(':').Append(part.Info.Texture.GetInstanceId())
                .Append(':').Append(part.Info.Columns).Append(':').Append(part.Cel)
                .Append(':').Append(part.Alpha.ToString("R", CultureInfo.InvariantCulture));
            var t = part.Transform;
            key.Append(':').Append(F(t.X.X)).Append(',').Append(F(t.X.Y))
                .Append(',').Append(F(t.Y.X)).Append(',').Append(F(t.Y.Y))
                .Append(',').Append(F(t.Origin.X)).Append(',').Append(F(t.Origin.Y));
        }

        resolved = new ResolvedParts
        {
            Parts = parts,
            Key = key.ToString(),
            Kind = kind,
            Actor = actor,
            BodyDef = bodyDef,
            BodyAnim = bodyAnim,
            BodyAnimTime = bodyTime,
            BodyFramePosition = bodyFramePosition,
            HeadDef = headDef,
            HeadAnim = headAnim,
            Tint = tint,
            CacheOriginX = cacheOriginX,
            CacheOriginY = cacheOriginY,
            CacheScaleX = cacheScaleX,
            CacheScaleY = cacheScaleY,
            CacheWidth = cacheWidth,
            CacheHeight = cacheHeight,
        };
        return true;
    }

    private static string F(float value) => value.ToString("R", CultureInfo.InvariantCulture);

    /// <summary>ReanimPlayer.CurrentPair at an animation-local frame position.</summary>
    private static (int Before, int After, float Fraction) FramePair(ReanimAnimation animation, float framePosition)
    {
        var count = Math.Max(1, animation.FrameCount);
        var local = Math.Clamp(framePosition, 0f, count - 0.0001f);
        var offset = Math.Min((int)MathF.Floor(local), count - 1);
        var fraction = Math.Clamp(local - offset, 0f, 1f);
        var before = animation.StartFrame + offset;
        var after = Math.Min(before + 1, animation.EndFrame);
        return (before, after, fraction);
    }

    private static Transform2D FrameMatrix(ReanimTrack track, int frameIndex)
    {
        if (track.Frames.Length == 0)
            return Transform2D.Identity;
        var frame = track.Frames[Math.Clamp(frameIndex, 0, track.Frames.Length - 1)];
        return ReanimPlayer.BuildMatrix(frame.X, frame.Y, frame.Kx, frame.Ky, frame.Sx, frame.Sy);
    }

    private static Transform2D SampleTrackMatrix(ReanimTrack track, ReanimAnimation animation, float framePosition)
    {
        if (track.Frames.Length == 0)
            return Transform2D.Identity;
        var (before, after, fraction) = FramePair(animation, framePosition);
        var fb = track.Frames[Math.Clamp(before, 0, track.Frames.Length - 1)];
        var fa = track.Frames[Math.Clamp(after, 0, track.Frames.Length - 1)];
        return ReanimPlayer.BuildMatrix(
            Mathf.Lerp(fb.X, fa.X, fraction), Mathf.Lerp(fb.Y, fa.Y, fraction),
            Mathf.Lerp(fb.Kx, fa.Kx, fraction), Mathf.Lerp(fb.Ky, fa.Ky, fraction),
            Mathf.Lerp(fb.Sx, fa.Sx, fraction), Mathf.Lerp(fb.Sy, fa.Sy, fraction));
    }

    /// <summary>
    /// Collect the visible quads at an animation-local frame position. Cels use the frame
    /// before the fractional cursor (Reanimation uses the current frame's F/image), while
    /// x/y/skew/scale/alpha interpolate to the next timeline frame exactly like
    /// ReanimPlayer.CurrentPair. animTime 0 is the first frame; ReanimatorCache
    /// samples REANIM_SUNFLOWER at mAnimTime 0.15 (data: reanim.cacheAnimTime).
    /// </summary>
    private static void AppendParts(List<Part> parts, ReanimDefinition definition, ReanimAnimation animation,
        float framePosition, Transform2D parent, HashSet<string> hidden)
    {
        if (definition.Tracks.Count == 0 || definition.TimelineFrames <= 0)
            return;
        var (before, after, fraction) = FramePair(animation, framePosition);
        // Draw order = track list order (the loader already sorted by original index), the
        // same iteration ReanimPlayer._Draw and the original ReanimatorCache use.
        foreach (var track in definition.Tracks)
        {
            if (hidden.Contains(track.Name))
                continue;
            var frame = track.Frames[Math.Clamp(before, 0, track.Frames.Length - 1)];
            var next = track.Frames[Math.Clamp(after, 0, track.Frames.Length - 1)];
            // Reanimation frame rounding: FloatRoundToInt.
            var celRaw = (int)MathF.Floor(frame.F + 0.5f);
            if (celRaw < 0 || string.IsNullOrEmpty(frame.Image))
                continue;
            var info = definition.GetTexture(frame.Image);
            if (info == null)
                continue;
            var alpha = Math.Clamp(Mathf.Lerp(frame.A, next.A, fraction), 0f, 1f);
            if (alpha <= 0.001f)
                continue;
            var cel = celRaw % info.Columns;
            if (cel < 0)
                cel += info.Columns;
            var quad = ReanimPlayer.BuildMatrix(
                Mathf.Lerp(frame.X, next.X, fraction), Mathf.Lerp(frame.Y, next.Y, fraction),
                Mathf.Lerp(frame.Kx, next.Kx, fraction), Mathf.Lerp(frame.Ky, next.Ky, fraction),
                Mathf.Lerp(frame.Sx, next.Sx, fraction), Mathf.Lerp(frame.Sy, next.Sy, fraction));
            parts.Add(new Part
            {
                Info = info,
                Cel = cel,
                Alpha = alpha,
                Transform = parent * quad,
                Symbol = frame.Image,
            });
        }
    }

    // ---------------------------------------------------------------------
    // v1.1.3 cache overflow guard (reanim parts may extend past the 1051 cache rect)
    // ---------------------------------------------------------------------
    private const int MaxCacheOverflowPad = 64;

    /// <summary>ceil(overflow)+1 rounded up to even (keeps canonical even cache sizes even),
    /// capped at 64px per side. Zero/negative/non-finite overflow means no pad.</summary>
    private static int CachePadFor(float overflow)
    {
        if (!(overflow > 0.001f) || !float.IsFinite(overflow))
            return 0;
        var guard = (int)MathF.Ceiling(overflow) + 1;
        if ((guard & 1) != 0) guard++;
        return Math.Min(guard, MaxCacheOverflowPad);
    }

    /// <summary>Measure every visible part quad (same placement and cel bounds Rasterize uses)
    /// against the canonical cache rectangle. Any side that overflows gets a transparent guard
    /// margin (ceil(overflow)+1, even) so the rasterizer never clips a transformed part. The
    /// 1051 ReanimatorCache rectangle/scale/placement stay the authoritative geometry; the guard
    /// only stops our port's cache-everywhere rendering (r115, kept for &gt;1 HD) from losing the
    /// pixels the original 1051 &lt;=1x packet_plants cel carries complete.</summary>
    private static void MeasureCacheOverflow(List<Part> parts, float originX, float originY,
        float scaleX, float scaleY, int width, int height,
        out int padLeft, out int padTop, out int padRight, out int padBottom)
    {
        var placement = new Transform2D(new Vector2(scaleX, 0f), new Vector2(0f, scaleY),
            new Vector2(originX, originY));
        var minX = float.PositiveInfinity;
        var minY = float.PositiveInfinity;
        var maxX = float.NegativeInfinity;
        var maxY = float.NegativeInfinity;
        foreach (var part in parts)
        {
            var info = part.Info;
            var celX = part.Cel * info.CelWidth;
            var celW = Math.Min(info.CelWidth, info.Texture.GetWidth() - celX);
            var celH = Math.Min(info.CelHeight, info.Texture.GetHeight());
            if (celW <= 0 || celH <= 0)
                continue;
            var transform = placement * part.Transform;
            for (var i = 0; i < 4; i++)
            {
                var point = transform * new Vector2((i == 1 || i == 3) ? celW : 0f, i >= 2 ? celH : 0f);
                minX = MathF.Min(minX, point.X);
                maxX = MathF.Max(maxX, point.X);
                minY = MathF.Min(minY, point.Y);
                maxY = MathF.Max(maxY, point.Y);
            }
        }
        if (float.IsInfinity(minX))
        {
            padLeft = padTop = padRight = padBottom = 0;
            return;
        }
        padLeft = CachePadFor(-minX);
        padTop = CachePadFor(-minY);
        padRight = CachePadFor(maxX - width);
        padBottom = CachePadFor(maxY - height);
    }

    // ---------------------------------------------------------------------
    // Software rasterizer (ReanimatorCache::MakeCachedPlantFrame equivalent)
    // ---------------------------------------------------------------------
    private float[] Rasterize(List<Part> parts, int width, int height, CardTint tint,
        float cacheOriginX, float cacheOriginY, float cacheScaleX, float cacheScaleY,
        out int outWidth, out int outHeight)
    {
        outWidth = width;
        outHeight = height;
        // R152: native cache is not always120x120. Source GetPlantImageSize gives Melon/
        // Winter160x120 offsetX-40 and Cob200x120; rasterize into that actual wide buffer.
        var buffer = new float[width * height * 4];
        // Reanimation::OverrideScale × ReanimationInitializeType position: cache pixel =
        // origin + scale * trackPoint. Defaults (20,20,1,1) are the old r21/r26 placement.
        var placement = new Transform2D(new Vector2(cacheScaleX, 0f), new Vector2(0f, cacheScaleY),
            new Vector2(cacheOriginX, cacheOriginY));

        foreach (var part in parts)
        {
            var info = part.Info;
            var source = GetSourceImage(info.Texture);
            var srcW = source.GetWidth();
            var srcH = source.GetHeight();
            var celX = part.Cel * info.CelWidth;
            var celW = Math.Min(info.CelWidth, srcW - celX);
            var celH = Math.Min(info.CelHeight, srcH);
            if (celW <= 0 || celH <= 0)
                continue;
            var bytes = source.GetData();
            var stride = srcW * 4;

            var transform = placement * part.Transform;
            var inverse = transform.AffineInverse();
            var c0 = transform * new Vector2(0f, 0f);
            var c1 = transform * new Vector2(celW, 0f);
            var c2 = transform * new Vector2(0f, celH);
            var c3 = transform * new Vector2(celW, celH);
            var minX = MathF.Min(MathF.Min(c0.X, c1.X), MathF.Min(c2.X, c3.X));
            var maxX = MathF.Max(MathF.Max(c0.X, c1.X), MathF.Max(c2.X, c3.X));
            var minY = MathF.Min(MathF.Min(c0.Y, c1.Y), MathF.Min(c2.Y, c3.Y));
            var maxY = MathF.Max(MathF.Max(c0.Y, c1.Y), MathF.Max(c2.Y, c3.Y));
            var x0 = Math.Max(0, (int)MathF.Floor(minX));
            var x1 = Math.Min(width - 1, (int)MathF.Ceiling(maxX));
            var y0 = Math.Max(0, (int)MathF.Floor(minY));
            var y1 = Math.Min(height - 1, (int)MathF.Ceiling(maxY));

            for (var py = y0; py <= y1; py++)
            for (var px = x0; px <= x1; px++)
            {
                var local = inverse * new Vector2(px + 0.5f, py + 0.5f);
                if (local.X < 0f || local.X >= celW || local.Y < 0f || local.Y >= celH)
                    continue;
                // Bilinear sample inside the cel (texel centres at i+0.5).
                var fx = celX + local.X - 0.5f;
                var fy = local.Y - 0.5f;
                var ix = (int)MathF.Floor(fx);
                var iy = (int)MathF.Floor(fy);
                var tx = fx - ix;
                var ty = fy - iy;
                var ax0 = Math.Clamp(ix, celX, celX + celW - 1);
                var ax1 = Math.Clamp(ix + 1, celX, celX + celW - 1);
                var ay0 = Math.Clamp(iy, 0, celH - 1);
                var ay1 = Math.Clamp(iy + 1, 0, celH - 1);
                var i00 = ay0 * stride + ax0 * 4;
                var i10 = ay0 * stride + ax1 * 4;
                var i01 = ay1 * stride + ax0 * 4;
                var i11 = ay1 * stride + ax1 * 4;
                var w00 = (1f - tx) * (1f - ty);
                var w10 = tx * (1f - ty);
                var w01 = (1f - tx) * ty;
                var w11 = tx * ty;
                var sr = (bytes[i00] * w00 + bytes[i10] * w10 + bytes[i01] * w01 + bytes[i11] * w11) / 255f;
                var sg = (bytes[i00 + 1] * w00 + bytes[i10 + 1] * w10 + bytes[i01 + 1] * w01 + bytes[i11 + 1] * w11) / 255f;
                var sb = (bytes[i00 + 2] * w00 + bytes[i10 + 2] * w10 + bytes[i01 + 2] * w01 + bytes[i11 + 2] * w11) / 255f;
                var sa = (bytes[i00 + 3] * w00 + bytes[i10 + 3] * w10 + bytes[i01 + 3] * w01 + bytes[i11 + 3] * w11) / 255f;
                sa *= part.Alpha;
                if (sa <= 0f)
                    continue;
                var di = (py * width + px) * 4;
                var da = buffer[di + 3];
                var outA = sa + da * (1f - sa);
                if (outA <= 0f)
                    continue;
                var ws = sa / outA;
                var wd = da * (1f - sa) / outA;
                buffer[di] = sr * ws + buffer[di] * wd;
                buffer[di + 1] = sg * ws + buffer[di + 1] * wd;
                buffer[di + 2] = sb * ws + buffer[di + 2] * wd;
                buffer[di + 3] = outA;
            }
        }
        // CardIdentity.ArtTint: original ColorizeImages tint multiplies every part's colour
        // (EXPLODE_O_NUT: Wallnut frame × Color(255,64,64)). Uniform over all parts, so it is
        // equivalent to multiplying the final straight RGBA buffer.
        if (!tint.IsWhite)
        {
            var tr = tint.R / 255f;
            var tg = tint.G / 255f;
            var tb = tint.B / 255f;
            var ta = tint.A / 255f;
            for (var i = 0; i < buffer.Length; i += 4)
            {
                buffer[i] *= tr;
                buffer[i + 1] *= tg;
                buffer[i + 2] *= tb;
                buffer[i + 3] *= ta;
            }
        }
        return buffer;
    }

    /// <summary>Opaque bounds of the rasterized cache frame (alpha &gt;= 8/255), right/bottom exclusive.</summary>
    private static void FindOpaqueBounds(float[] pixels, int width, int height,
        out int left, out int top, out int right, out int bottom)
    {
        const float threshold = 8f / 255f;
        var minX = width;
        var minY = height;
        var maxX = -1;
        var maxY = -1;
        for (var y = 0; y < height; y++)
        for (var x = 0; x < width; x++)
        {
            if (pixels[(y * width + x) * 4 + 3] < threshold)
                continue;
            if (x < minX) minX = x;
            if (x > maxX) maxX = x;
            if (y < minY) minY = y;
            if (y > maxY) maxY = y;
        }
        if (maxX < minX || maxY < minY)
        {
            left = top = right = bottom = 0;
            return;
        }
        left = minX;
        top = minY;
        right = maxX + 1;
        bottom = maxY + 1;
    }

    /// <summary>60x60 half-size copy: exact 2x2 straight-channel box filter of the 120x120 cache
    /// (the 0.5 linear sample original DrawCachedPlant performs on the cached image).</summary>
    private static float[] DownsampleHalf(float[] source, int width, int height)
    {
        var halfW = width / 2;
        var halfH = height / 2;
        var result = new float[halfW * halfH * 4];
        for (var y = 0; y < halfH; y++)
        for (var x = 0; x < halfW; x++)
        {
            var sa = 0f;
            var sr = 0f;
            var sg = 0f;
            var sb = 0f;
            for (var dy = 0; dy < 2; dy++)
            for (var dx = 0; dx < 2; dx++)
            {
                var i = ((y * 2 + dy) * width + x * 2 + dx) * 4;
                sa += source[i + 3];
                sr += source[i];
                sg += source[i + 1];
                sb += source[i + 2];
            }
            var o = (y * halfW + x) * 4;
            result[o] = sr * 0.25f;
            result[o + 1] = sg * 0.25f;
            result[o + 2] = sb * 0.25f;
            result[o + 3] = sa * 0.25f;
        }
        return result;
    }

    /// <summary>1051 SeedPacket.cpp:222-224 / ReanimatorCache::UpdateReanimationForVariation:
    /// these five targets use FILTER_EFFECT_LESS_WASHED_OUT instead of WASHED_OUT.</summary>
    public static bool IsLessWashedImitaterTarget(string? targetId) =>
        SeedPacketPresentation.IsLessWashedImitaterTarget(targetId);

    /// <summary>Bake original FilterEffectDoLumSat onto the target's cached high-resolution RGBA
    /// art (washed: lum1.8 sat.2; less-washed: lum1.2 sat.3). Alpha untouched; channels quantized
    /// exactly like FilterEffectLumSat does for the 1051 washed-out image filter.</summary>
    private static Texture2D BakeWashedOutArt(Texture2D source, bool lessWashed = false)
    {
        var image = source.GetImage();
        if (image.IsCompressed()) image.Decompress();
        if (image.GetFormat() != Image.Format.Rgba8) image.Convert(Image.Format.Rgba8);
        var bytes = image.GetData();
        if (lessWashed) FilterEffectLumSat.ApplyLessWashedOut(bytes);
        else FilterEffectLumSat.ApplyWashedOut(bytes);
        return ImageTexture.CreateFromImage(Image.CreateFromData(image.GetWidth(), image.GetHeight(), false, Image.Format.Rgba8, bytes));
    }

    private static ImageTexture CreateTexture(float[] pixels, int width, int height)
    {
        var bytes = new byte[width * height * 4];
        for (var i = 0; i < bytes.Length; i++)
            bytes[i] = (byte)Math.Clamp((int)MathF.Round(pixels[i] * 255f), 0, 255);
        var image = Image.CreateFromData(width, height, false, Image.Format.Rgba8, bytes);
        return ImageTexture.CreateFromImage(image);
    }

    private Image GetSourceImage(Texture2D texture)
    {
        var id = texture.GetInstanceId();
        if (_sourceImages.TryGetValue(id, out var cached))
            return cached;
        var image = texture.GetImage();
        if (image == null || image.IsEmpty())
            throw new InvalidOperationException("texture returned an empty image");
        if (image.IsCompressed())
            image.Decompress();
        if (image.GetFormat() != Image.Format.Rgba8)
            image.Convert(Image.Format.Rgba8);
        _sourceImages[id] = image;
        return image;
    }

    private static string Digest(string key)
    {
        // FNV-1a 64-bit: stable short id for logs/evidence, not cryptographic.
        unchecked
        {
            var hash = 1469598103934665603UL;
            foreach (var ch in key)
            {
                hash ^= ch;
                hash *= 1099511628211UL;
            }
            return hash.ToString("x16", CultureInfo.InvariantCulture);
        }
    }

    private void WarnOnce(string key, string message)
    {
        if (_warned.Add(key))
            GD.PushWarning(message);
    }
}
