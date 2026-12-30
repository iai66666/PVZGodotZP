using System;
using System.Collections.Generic;

namespace PVZGodotZP.Data;

/// <summary>How the runtime SeedPacket composer obtains a card's illustration.</summary>
public enum CardArtKind
{
    /// <summary>No illustration (the packet base is still drawn).</summary>
    None = 0,
    /// <summary>Plant card backed by plants.json + an ActorCatalog reanim (DrawCachedPlant path).</summary>
    Actor = 1,
    /// <summary>Explicit reanim + animation + tint; used by non-Actor cards such as EXPLODE_O_NUT.</summary>
    Reanim = 2,
    /// <summary>Plain texture drawn inside the packet; used by non-Actor image cards.</summary>
    Image = 3,
}

/// <summary>RGBA multiplier for a card illustration (0..255 per channel; 255 = unchanged).</summary>
public readonly record struct CardTint(byte R, byte G, byte B, byte A)
{
    public static readonly CardTint White = new(255, 255, 255, 255);
    public bool IsWhite => R == 255 && G == 255 && B == 255 && A == 255;
    public bool IsOpaque => A == 255;

    public static CardTint FromRgb(int r, int g, int b, int a = 255) =>
        new((byte)Math.Clamp(r, 0, 255), (byte)Math.Clamp(g, 0, 255), (byte)Math.Clamp(b, 0, 255), (byte)Math.Clamp(a, 0, 255));
}

/// <summary>Axis-aligned opaque-art bounds in card-local 1x pixels (left/top inclusive, right/bottom exclusive).</summary>
public readonly record struct CardArtBounds(float Left, float Top, float Right, float Bottom)
{
    public bool IsEmpty => !(Right > Left && Bottom > Top);
    public float Width => Right > Left ? Right - Left : 0f;
    public float Height => Bottom > Top ? Bottom - Top : 0f;

    public CardArtBounds Transformed(float scale, float translateX, float translateY) =>
        new(Left * scale + translateX, Top * scale + translateY, Right * scale + translateX, Bottom * scale + translateY);
}

/// <summary>Result of the generic card-face contain fit: new = old * Scale + Translate.</summary>
public readonly record struct CardArtFitResult(float Scale, float TranslateX, float TranslateY)
{
    public static readonly CardArtFitResult Identity = new(1f, 0f, 0f);
    public bool IsIdentity => Scale >= 1f - 1e-5f;
}

/// <summary>
/// Last-resort card-face guard for a packet that has NO original per-seed layout data
/// (no cards.json actorCardArt override and no original pre-baked sheet). The original
/// illustration window is the inner field of seeds.png cel 2 (the 50x70 normal day packet);
/// opaque bounds exceeding it are contained (uniform shrink, bottom-centre anchored).
/// r60: SeedPacket::DrawSeedPacket lays out each seed with its own aScale/aOffset (for example
/// Fume/Doom aScale=0.4 offset(8,12)+1 or Grave aScale=0.4 offset(10,15)+1). Those source
/// values are authoritative data on CardIdentity and are NEVER passed through this fit
/// (RuntimeSeedPacketRenderer.ResolveActorArtLayout skips authored layouts), so the guard
/// can no longer shrink or re-anchor a card whose original layout is known.
/// </summary>
public static class CardArtFit
{
    /// <summary>Card-local 1x illustration safe area: x 4..46, y 8..53 (42 x 45 px).</summary>
    public static readonly CardArtBounds SafeIllustrationWindow = new(4f, 8f, 46f, 53f);

    public static CardArtFitResult Fit(CardArtBounds content, CardArtBounds window)
    {
        if (content.IsEmpty || window.IsEmpty)
            return CardArtFitResult.Identity;
        var scale = 1f;
        if (content.Width > window.Width)
            scale = MathF.Min(scale, window.Width / content.Width);
        if (content.Height > window.Height)
            scale = MathF.Min(scale, window.Height / content.Height);
        if (scale >= 1f - 1e-5f)
            return CardArtFitResult.Identity;
        scale = MathF.Max(scale, 1e-4f);
        var targetCenterX = (window.Left + window.Right) * 0.5f;
        var translateX = targetCenterX - (content.Left + content.Right) * 0.5f * scale;
        // Plants stand on the ground: the bottom of the content stays on the window floor.
        var translateY = window.Bottom - content.Bottom * scale;
        return new CardArtFitResult(scale, translateX, translateY);
    }

    public static CardArtFitResult Fit(CardArtBounds content) => Fit(content, SafeIllustrationWindow);
}

/// <summary>
/// Data-only card identity. Every entry in plants.json becomes an Actor-backed identity;
/// special cards that are NOT plants in the seed table (for example EXPLODE_O_NUT, which
/// only exists on Wall-nut Bowling's conveyor belt) are declared in cards.json.
/// CardIdentity is independent from "is this a live board actor": it only carries the card
/// face (art), localized name/tooltip keys, optional price (null = no price), cooldown and
/// placement role. No level-specific rules live here.
/// </summary>
public sealed class CardIdentity
{
    /// <summary>Canonical uppercase id, e.g. "PEASHOOTER", "WALL_NUT", "EXPLODE_O_NUT".</summary>
    public string Id { get; init; } = string.Empty;

    /// <summary>LawnStrings key for the display name (e.g. "EXPLODE_O_NUT").</summary>
    public string DisplayNameKey { get; init; } = string.Empty;

    /// <summary>LawnStrings key for the tooltip/description (e.g. "EXPLODE_O_NUT_TOOLTIP").</summary>
    public string TooltipKey { get; init; } = string.Empty;

    /// <summary>English fallback when no localized string exists.</summary>
    public string FallbackName { get; init; } = string.Empty;
    public string FallbackTooltip { get; init; } = string.Empty;

    /// <summary>Nominal sun price; null means the card has no price at all (never purchasable).</summary>
    public int? Cost { get; init; }

    /// <summary>Whether the runtime packet draws the Pico129 price. False for price-less cards.</summary>
    public bool ShowPrice { get; init; } = true;

    /// <summary>Original IMAGE_SEEDS packet background cel: 0 Imitater, 1 upgrade, 2 normal day.
    /// SeedPacket.cpp:285-293 / Plant::IsUpgrade 5125-5135; supplied per plant by plants.json.</summary>
    public int PacketBackgroundCel { get; init; } = 2;
    /// <summary>v1.1.0 SEED_LEFTPEATER: cached illustration is drawn mirrored in place
    /// (Plant::DrawSeedType LEFTPEATER aOffsetX += scale*80, scaleX *= -1).</summary>
    public bool MirrorX { get; init; }
    /// <summary>v1.1.0 ReanimatorCache::MakeCachedZombieFrame 200x210 native layout (no 120 anchor).</summary>
    public bool ZombieCacheLayout { get; init; }

    /// <summary>Recharge time in 100 Hz ticks; 0 means no cooldown (conveyor / free cards).</summary>
    public int RechargeTicks { get; init; }

    /// <summary>True only for standard plant cards: SeedIndex and ActorId are valid and a
    /// normal planting flow (TryPlant / plant actor) applies. Non-Actor cards are false.</summary>
    public bool IsPlant { get; init; }

    /// <summary>plants.json SeedIndex for plant cards; -1 for non-Actor cards.</summary>
    public int SeedIndex { get; init; } = -1;

    /// <summary>Unified actor id (P_xx) for plant cards; empty for non-Actor cards.</summary>
    public string ActorId { get; init; } = string.Empty;

    public CardArtKind ArtKind { get; init; } = CardArtKind.None;

    /// <summary>Explicit reanim definition name for ArtKind.Reanim (e.g. "Wallnut").</summary>
    public string Reanim { get; init; } = string.Empty;

    /// <summary>Reanim animation sampled for the cached packet frame (default "anim_idle").</summary>
    public string Animation { get; init; } = "anim_idle";

    /// <summary>Normalized animation time (Reanimation::mAnimTime, 0..0.99999) for ArtKind.Reanim.
    /// 0 = first frame; the original ReanimatorCache uses 0.15 for SunFlower (actor data).</summary>
    public float AnimTime { get; init; }

    /// <summary>r67 almanac: extra cached layers drawn after the body clip at its first frame.
    /// ReanimatorCache::MakeCachedPlantFrame draws anim_head_idle for Peashooter/SnowPea/Repeater/
    /// GatlingPea, anim_head_idle + anim_splitpea_idle for SplitPea and anim_head_idle1/3/2 for
    /// ThreePeater. Empty keeps every existing card unchanged.</summary>
    public IReadOnlyList<string> ExtraAnimations { get; init; } = Array.Empty<string>();

    /// <summary>r67 almanac: tracks hidden while caching an explicit Reanim card (original
    /// DrawReanimatorFrame hides anim_waterline; Kernel-pult also hides Cornpult_butter).</summary>
    public IReadOnlyList<string> HiddenAnimTracks { get; init; } = Array.Empty<string>();

    /// <summary>Multiplier applied to the cached illustration (original ColorizeImages tint).
    /// EXPLODE_O_NUT uses (255,64,64,255) over the Wallnut anim_idle frame.</summary>
    public CardTint ArtTint { get; init; } = CardTint.White;

    /// <summary>Scale/offset of the cached frame around the card-local plant origin (5,9).
    /// Defaults reproduce the original cached-plant placement: 60x60 at card-local (-5,-1).</summary>
    public float ArtScaleX { get; init; } = 1f;
    public float ArtScaleY { get; init; } = 1f;
    public float ArtOffsetX { get; init; }
    public float ArtOffsetY { get; init; }

    // ---- Optional Actor-card face layout (cards.json actorCardArt; plants.json stays untouched). ----
    // Actor card identities keep ArtScaleX/Y=1, AnimTime=0 as their pure plant-table defaults.
    // These separate fields let a plant's seeded card override the cached-frame pose/cache
    // transform/draw placement without turning CardIdentity into a board-actor definition.

    /// <summary>Actor cached-card animation override (empty = actor's bodyIdle / Reanim.BodyIdle).
    /// Example: original MakeCachedPlantFrame draws PotatoMine's "anim_armed" instead of idle.
    public string ActorArtAnimation { get; init; } = string.Empty;

    /// <summary>Normalized animation time for the Actor cached-card frame (null = actor cacheAnimTime).</summary>
    public float? ActorArtAnimTime { get; init; }

    /// <summary>MakeCachedPlantFrame graphics scale applied around the cache origin (default 1).</summary>
    public float ActorArtCacheScaleX { get; init; } = 1f;
    public float ActorArtCacheScaleY { get; init; } = 1f;
    /// <summary>R152: source ReanimatorCache::GetPlantImageSize width/height. Normal120x120;
    /// Melon/Winter160x120 (offsetX-40); Cob200x120 (width+80).</summary>
    public int ActorArtCacheWidth { get; init; } = 120;
    public int ActorArtCacheHeight { get; init; } = 120;

    /// <summary>MakeCachedPlantFrame reanim position inside the 120x120 cache (default 20,20 padding).</summary>
    public float ActorArtCacheOriginX { get; init; } = 20f;
    public float ActorArtCacheOriginY { get; init; } = 20f;

    /// <summary>Additional Actor frame draw multiplier relative to the default 0.5x cached-frame scale.
    /// Original Chomper aScale=0.4 / default 0.5 = 0.8. Effective scale = ArtScale * ActorArtScale.</summary>
    public float ActorArtScaleX { get; init; } = 1f;
    public float ActorArtScaleY { get; init; } = 1f;

    /// <summary>Card-local 1x delta added to the default plant anchor (5,9). Original Chomper
    /// aOffset(8,12+1) =&gt; anchor (8,13) =&gt; delta (3,4). Not a frame top-left.</summary>
    public float ActorArtOffsetX { get; init; }
    public float ActorArtOffsetY { get; init; }

    /// <summary>Optional original 1x pre-rendered plant sheet (SeedPacketDrawSeed IMAGE_PACKET_PLANTS
    /// path when g-&gt;mScaleX &lt;= SheetMaxScale). Only used for ArtKind.Actor; empty = reanim path.
    /// Relative to the asset root, e.g. "packet_plants.png" (650x70 = 13 cels of 50x70).</summary>
    public string SheetTexture { get; init; } = string.Empty;
    public int SheetColumn { get; init; }
    public int SheetRow { get; init; }

    /// <summary>Largest packet graphics scale that uses the sheet path (original: scale &lt;= 1.0).</summary>
    public float SheetMaxScale { get; init; } = 1f;

    public string ActorArtEvidence { get; init; } = string.Empty;

    public bool HasSheetArt => ArtKind == CardArtKind.Actor && !string.IsNullOrWhiteSpace(SheetTexture);
    public bool HasActorArtOverride =>
        !string.IsNullOrWhiteSpace(ActorArtAnimation) || ActorArtAnimTime.HasValue ||
        MathF.Abs(ActorArtCacheScaleX - 1f) > 1e-5f || MathF.Abs(ActorArtCacheScaleY - 1f) > 1e-5f ||
        MathF.Abs(ActorArtCacheOriginX - 20f) > 1e-5f || MathF.Abs(ActorArtCacheOriginY - 20f) > 1e-5f ||
        MathF.Abs(ActorArtScaleX - 1f) > 1e-5f || MathF.Abs(ActorArtScaleY - 1f) > 1e-5f ||
        MathF.Abs(ActorArtOffsetX) > 1e-5f || MathF.Abs(ActorArtOffsetY) > 1e-5f;

    /// <summary>Texture path relative to the asset root (e.g. "images/foo.png") for ArtKind.Image.</summary>
    public string ImageFile { get; init; } = string.Empty;

    /// <summary>Optional card-local 1x destination rect for ArtKind.Image. All four null/<=0 →
    /// fit proportionally and centre inside the original illustration window.</summary>
    public float? ImageX { get; init; }
    public float? ImageY { get; init; }
    public float? ImageWidth { get; init; }
    public float? ImageHeight { get; init; }

    /// <summary>Where the identity came from: "plants.json" or "cards.json".</summary>
    public string Source { get; init; } = string.Empty;
    public string Evidence { get; init; } = string.Empty;

    /// <summary>True only when a cost exists and the card is allowed to show it.</summary>
    public bool HasPrice => ShowPrice && Cost.HasValue;

    /// <summary>True for plants.json cards whose art/placement come from their actor reanim.</summary>
    public bool IsActorBacked => ArtKind == CardArtKind.Actor && IsPlant && SeedIndex >= 0 &&
                                 !string.IsNullOrWhiteSpace(ActorId);

    public bool IsNonActor => !IsActorBacked;
    public bool HasImage => ArtKind == CardArtKind.Image && !string.IsNullOrWhiteSpace(ImageFile);
    public bool HasExplicitReanim => ArtKind == CardArtKind.Reanim && !string.IsNullOrWhiteSpace(Reanim);

    public override string ToString() =>
        $"{Id} ({ArtKind}, cost={(Cost?.ToString() ?? "none")}, showPrice={ShowPrice}, recharge={RechargeTicks})";
}
