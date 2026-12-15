using System;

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

    /// <summary>Multiplier applied to the cached illustration (original ColorizeImages tint).
    /// EXPLODE_O_NUT uses (255,64,64,255) over the Wallnut anim_idle frame.</summary>
    public CardTint ArtTint { get; init; } = CardTint.White;

    /// <summary>Scale/offset of the cached frame around the card-local plant origin (5,9).
    /// Defaults reproduce the original cached-plant placement: 60x60 at card-local (-5,-1).</summary>
    public float ArtScaleX { get; init; } = 1f;
    public float ArtScaleY { get; init; } = 1f;
    public float ArtOffsetX { get; init; }
    public float ArtOffsetY { get; init; }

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
