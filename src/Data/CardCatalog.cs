using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using PVZGodotZP.Core;

namespace PVZGodotZP.Data;

/// <summary>cards.json root: non-Actor card identities that are not in plants.json.</summary>
public sealed class CardsFile
{
    public int SchemaVersion { get; set; } = 1;
    public string VersionProfile { get; set; } = string.Empty;
    public string Source { get; set; } = string.Empty;
    /// <summary>Optional per-plant cached-card layout overrides (SeedPacket::DrawSeedPacket / ReanimatorCache).</summary>
    public List<ActorCardArtEntry> ActorCardArt { get; set; } = new();
    public List<CardIdentityEntry> Cards { get; set; } = new();
}

/// <summary>
/// Data-only Actor card-face override. Mirrors ReanimatorCache::MakeCachedPlantFrame (animation /
/// graphics scale / reanim position inside the 120x120 cache) and SeedPacket::DrawSeedPacket
/// (relative scale / card-local offset of that cache), plus the optional original 1x
/// IMAGE_PACKET_PLANTS cel path. Values are source-evidence per seed, never level specific.
/// </summary>
public sealed class ActorCardArtEntry
{
    public string Id { get; set; } = string.Empty;
    public string Animation { get; set; } = string.Empty;
    public float? AnimTime { get; set; }
    public float CacheScaleX { get; set; } = 1f;
    public float CacheScaleY { get; set; } = 1f;
    /// <summary>R152 source wide ReanimatorCache frame dimensions (default120x120).</summary>
    public int CacheWidth { get; set; } = 120;
    public int CacheHeight { get; set; } = 120;
    public float CacheOriginX { get; set; } = 20f;
    public float CacheOriginY { get; set; } = 20f;
    public float ScaleX { get; set; } = 1f;
    public float ScaleY { get; set; } = 1f;
    public float OffsetX { get; set; }
    public float OffsetY { get; set; }
    public string SheetTexture { get; set; } = string.Empty;
    public int SheetColumn { get; set; }
    public int SheetRow { get; set; }
    public float SheetMaxScale { get; set; } = 1f;
    /// <summary>r116 3-2: extra cached body-definition layers drawn after the actor card pose. THREEPEATER</summary>
    /// <summary>needs the three original ReanimatorCache head-idle clips; empty changes no existing card.</summary>
    public List<string> ExtraAnimations { get; set; } = new();
    public string Evidence { get; set; } = string.Empty;
}

/// <summary>Raw cards.json entry for a non-Actor card. Plant cards are generated from plants.json.</summary>
public sealed class CardIdentityEntry
{
    public string Id { get; set; } = string.Empty;
    public string DisplayNameKey { get; set; } = string.Empty;
    public string TooltipKey { get; set; } = string.Empty;
    public string FallbackName { get; set; } = string.Empty;
    public string FallbackTooltip { get; set; } = string.Empty;
    public int? Cost { get; set; }
    public bool? ShowPrice { get; set; }
    public int RechargeTicks { get; set; }
    public bool? IsPlant { get; set; }
    public string Reanim { get; set; } = string.Empty;
    public string Animation { get; set; } = "anim_idle";
    public float AnimTime { get; set; }
    [JsonPropertyName("tint")] public int[]? Tint { get; set; }
    public float ScaleX { get; set; } = 1f;
    public float ScaleY { get; set; } = 1f;
    public float OffsetX { get; set; }
    public float OffsetY { get; set; }
    /// <summary>v1.1.0: non-plant Actor-backed card (e.g. zombie seed Z_xx) resolved from the
    /// actor catalog; when set, the card art comes from the actor reanim + attachments.</summary>
    public string ActorId { get; set; } = string.Empty;
    /// <summary>Card art animation override for Actor-backed entries (source DrawCachedZombie
    /// animation per zombie type); empty = actor bodyIdle.</summary>
    public string ActorAnimation { get; set; } = string.Empty;
    /// <summary>Original IMAGE_SEEDS packet cel for cards.json entries (default 2 normal).</summary>
    public int? PacketBackgroundCel { get; set; }
    /// <summary>v1.1.0 hidden-plant mirror (SEED_LEFTPEATER): cached illustration mirrored in place.</summary>
    public bool MirrorX { get; set; }
    /// <summary>v1.1.0 ReanimatorCache::MakeCachedZombieFrame layout: 200x210 native cache drawn
    /// at card-local (offsetX, offsetY+1) scaled by scaleX/scaleY with no plant 120x120 anchor.</summary>
    public bool ZombieCacheLayout { get; set; }
    public int? CacheWidth { get; set; }
    public int? CacheHeight { get; set; }
    public float? CacheOriginX { get; set; }
    public float? CacheOriginY { get; set; }
    public float? CacheScaleX { get; set; }
    public float? CacheScaleY { get; set; }
    public List<string> ExtraAnimations { get; set; } = new();
    public string Image { get; set; } = string.Empty;
    public float? ImageX { get; set; }
    public float? ImageY { get; set; }
    public float? ImageWidth { get; set; }
    public float? ImageHeight { get; set; }
    public string Evidence { get; set; } = string.Empty;
}

/// <summary>
/// Resolves card ids to <see cref="CardIdentity"/> records. Pure C# / no Godot dependency so
/// LevelInterpreter, LevelValidator, LevelRuntime and tests can all share the same card ids.
///
/// Sources:
///   1. plants.json → one Actor-backed identity per PlantDef (Id = SeedId, Cost = cost,
///      RechargeTicks = rechargeTicks, SeedIndex, ActorId).
///   2. cards.json (embedded "PVZGodotZP.Data.cards.json") → non-Actor cards with explicit
///      reanim or image art, localized name/tooltip keys and optional price.
///
/// Ids are canonical uppercase. Lookup is case-insensitive and accepts the original
/// SEED_ prefixed spelling as an alias (SEED_EXPLODE_O_NUT → EXPLODE_O_NUT).
/// </summary>
public sealed class CardCatalog
{
    public const string EmbeddedCardsResource = "PVZGodotZP.Data.cards.json";
    private const string EmbeddedPlantsResource = "PVZGodotZP.Data.plants.json";
    private const string SeedAliasPrefix = "SEED_";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    private static readonly Lazy<CardCatalog> DefaultLazy = new(LoadEmbedded, isThreadSafe: true);

    private readonly List<CardIdentity> _all;
    private readonly Dictionary<string, CardIdentity> _byId;

    private CardCatalog(List<CardIdentity> identities)
    {
        _all = new List<CardIdentity>(identities.Count);
        _byId = new Dictionary<string, CardIdentity>(StringComparer.Ordinal);
        foreach (var raw in identities)
        {
            if (raw == null)
                throw new InvalidDataException("card identity must not be null");
            var id = CanonicalizeId(raw.Id);
            if (id.Length == 0)
                throw new InvalidDataException("card identity id must not be empty");
            if (_byId.ContainsKey(id))
                throw new InvalidDataException($"duplicate card identity id '{id}'");
            var identity = NormalizeIdentity(raw, id);
            _all.Add(identity);
            _byId[id] = identity;
        }
    }

    /// <summary>Shared embedded catalog: embedded plants.json + embedded cards.json.</summary>
    public static CardCatalog Default => DefaultLazy.Value;

    /// <summary>Plant cards first (plants.json order), then explicit non-Actor cards.</summary>
    public IReadOnlyList<CardIdentity> All => _all;
    public int Count => _all.Count;

    public static string CanonicalizeId(string? cardId) =>
        (cardId ?? string.Empty).Trim().ToUpperInvariant();

    /// <summary>
    /// Look up by canonical id, case-insensitive, or "SEED_&lt;id&gt;" (original SeedType spelling).
    /// </summary>
    public bool TryGet(string? cardId, out CardIdentity identity)
    {
        identity = null!;
        var id = CanonicalizeId(cardId);
        if (id.Length == 0)
            return false;
        if (_byId.TryGetValue(id, out var found))
        {
            identity = found;
            return true;
        }
        if (id.StartsWith(SeedAliasPrefix, StringComparison.Ordinal) && id.Length > SeedAliasPrefix.Length &&
            _byId.TryGetValue(id[SeedAliasPrefix.Length..], out found))
        {
            identity = found;
            return true;
        }
        return false;
    }

    public bool Contains(string? cardId) => TryGet(cardId, out _);

    public CardIdentity Get(string cardId) =>
        TryGet(cardId, out var identity)
            ? identity
            : throw new KeyNotFoundException($"Unknown card id '{cardId}'.");

    /// <summary>Static convenience for code that has no catalog instance (uses <see cref="Default"/>).</summary>
    public static bool TryResolve(string? cardId, out CardIdentity identity) => Default.TryGet(cardId, out identity);

    /// <summary>Embedded plants.json + embedded cards.json.</summary>
    public static CardCatalog LoadEmbedded()
    {
        var assembly = typeof(CardCatalog).Assembly;
        var plants = ReadEmbeddedPlants(assembly);
        var extras = ReadEmbeddedCards(assembly);
        return Build(plants, extras);
    }

    /// <summary>Build from an existing GameData (its PlantDef list becomes the plant cards).</summary>
    public static CardCatalog LoadEmbedded(GameData data)
    {
        ArgumentNullException.ThrowIfNull(data);
        return Build(data.Plants, ReadEmbeddedCards(typeof(CardCatalog).Assembly));
    }

    /// <summary>Build from explicit PlantDefs + embedded non-Actor cards.</summary>
    public static CardCatalog FromPlants(IReadOnlyList<PlantDef> plants)
    {
        ArgumentNullException.ThrowIfNull(plants);
        return Build(plants, ReadEmbeddedCards(typeof(CardCatalog).Assembly));
    }

    /// <summary>Build from an explicit cards.json file path (tests / mods).</summary>
    public static CardCatalog LoadFromDirectory(string directory, IReadOnlyList<PlantDef>? plants = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(directory);
        var plantsList = plants ?? ReadEmbeddedPlants(typeof(CardCatalog).Assembly);
        var cardsPath = Path.Combine(directory, "cards.json");
        if (!File.Exists(cardsPath))
            throw new FileNotFoundException("cards.json not found", cardsPath);
        var extras = ReadCardsJson(File.ReadAllText(cardsPath), cardsPath);
        return Build(plantsList, extras);
    }

    /// <summary>Build a catalog from pre-built identities (e.g. test-only image card).</summary>
    public static CardCatalog Create(IEnumerable<CardIdentity> identities)
    {
        ArgumentNullException.ThrowIfNull(identities);
        return new CardCatalog(identities.ToList());
    }

    private static CardCatalog Build(IReadOnlyList<PlantDef> plants, CardsFile extras)
    {
        var list = new List<CardIdentity>(plants.Count + extras.Cards.Count);
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var actorArt = new Dictionary<string, ActorCardArtEntry>(StringComparer.Ordinal);
        foreach (var entry in extras.ActorCardArt ?? new List<ActorCardArtEntry>())
        {
            if (entry == null)
                throw new InvalidDataException("cards.json actorCardArt contains a null entry");
            var artId = CanonicalizeId(entry.Id);
            if (artId.Length == 0)
                throw new InvalidDataException("cards.json actorCardArt id must not be empty");
            if (!actorArt.TryAdd(artId, entry))
                throw new InvalidDataException($"cards.json actorCardArt duplicate id '{artId}'");
            ValidateActorCardArt(entry, artId);
        }
        foreach (var plant in plants)
        {
            var id = CanonicalizeId(plant.Id);
            if (id.Length == 0)
                continue;
            if (!seen.Add(id))
                throw new InvalidDataException($"duplicate plant card id '{id}' in plants table");
            if (plant.PacketBackgroundCel < 0 || plant.PacketBackgroundCel >= SeedPacketLayout.SeedsCelCount)
                throw new InvalidDataException($"plants.json '{id}': packetBackgroundCel must be a valid seeds.png cel");
            actorArt.TryGetValue(id, out var art);
            list.Add(new CardIdentity
            {
                Id = id,
                DisplayNameKey = plant.Id,
                TooltipKey = plant.Id + "_TOOLTIP",
                FallbackName = TitleCaseId(plant.Id),
                FallbackTooltip = string.Empty,
                Cost = plant.Cost,
                ShowPrice = true,
                PacketBackgroundCel = plant.PacketBackgroundCel,
                RechargeTicks = Math.Max(0, plant.RechargeTicks),
                IsPlant = true,
                SeedIndex = plant.SeedIndex,
                ActorId = plant.ActorId ?? string.Empty,
                ArtKind = CardArtKind.Actor,
                Source = "plants.json",
                ActorArtAnimation = art?.Animation?.Trim() ?? string.Empty,
                ExtraAnimations = art?.ExtraAnimations?.Where(a => !string.IsNullOrWhiteSpace(a)).Select(a => a.Trim()).ToArray() ?? Array.Empty<string>(),
                ActorArtAnimTime = art?.AnimTime,
                ActorArtCacheScaleX = art?.CacheScaleX ?? 1f,
                ActorArtCacheScaleY = art?.CacheScaleY ?? 1f,
                ActorArtCacheWidth = art?.CacheWidth ?? 120,
                ActorArtCacheHeight = art?.CacheHeight ?? 120,
                ActorArtCacheOriginX = art?.CacheOriginX ?? 20f,
                ActorArtCacheOriginY = art?.CacheOriginY ?? 20f,
                ActorArtScaleX = art?.ScaleX ?? 1f,
                ActorArtScaleY = art?.ScaleY ?? 1f,
                ActorArtOffsetX = art?.OffsetX ?? 0f,
                ActorArtOffsetY = art?.OffsetY ?? 0f,
                SheetTexture = string.IsNullOrWhiteSpace(art?.SheetTexture) ? string.Empty : art!.SheetTexture.Trim(),
                SheetColumn = art?.SheetColumn ?? 0,
                SheetRow = art?.SheetRow ?? 0,
                SheetMaxScale = art?.SheetMaxScale ?? 1f,
                ActorArtEvidence = art?.Evidence ?? string.Empty,
            });
        }
        foreach (var key in actorArt.Keys)
            if (!seen.Contains(key))
                throw new InvalidDataException($"cards.json actorCardArt id '{key}' does not match any plants.json card");
        foreach (var entry in extras.Cards)
        {
            if (entry == null)
                throw new InvalidDataException("cards.json contains a null card");
            var id = CanonicalizeId(entry.Id);
            if (id.Length == 0)
                throw new InvalidDataException("cards.json card id must not be empty");
            if (!seen.Add(id))
                throw new InvalidDataException($"cards.json id '{id}' collides with another card id");
            list.Add(FromEntry(entry, id));
        }
        return new CardCatalog(list);
    }

    private static void ValidateActorCardArt(ActorCardArtEntry entry, string id)
    {
        if (!(entry.ScaleX > 0f) || !(entry.ScaleY > 0f) || !float.IsFinite(entry.ScaleX) || !float.IsFinite(entry.ScaleY))
            throw new InvalidDataException($"cards.json actorCardArt '{id}': scaleX/scaleY must be > 0");
        if (!(entry.CacheScaleX > 0f) || !(entry.CacheScaleY > 0f) ||
            !float.IsFinite(entry.CacheScaleX) || !float.IsFinite(entry.CacheScaleY))
            throw new InvalidDataException($"cards.json actorCardArt '{id}': cacheScaleX/cacheScaleY must be > 0");
        if (!float.IsFinite(entry.CacheOriginX) || !float.IsFinite(entry.CacheOriginY))
            throw new InvalidDataException($"cards.json actorCardArt '{id}': cacheOriginX/cacheOriginY must be finite");
        if (entry.AnimTime is { } t && (!float.IsFinite(t) || t < 0f || t >= 1f))
            throw new InvalidDataException($"cards.json actorCardArt '{id}': animTime must be in [0,1)");
        if (entry.SheetColumn < 0 || entry.SheetRow < 0)
            throw new InvalidDataException($"cards.json actorCardArt '{id}': sheetColumn/sheetRow must be >= 0");
        if (!(entry.SheetMaxScale > 0f) || !float.IsFinite(entry.SheetMaxScale))
            throw new InvalidDataException($"cards.json actorCardArt '{id}': sheetMaxScale must be > 0");
        if (string.IsNullOrWhiteSpace(entry.SheetTexture) && (entry.SheetColumn != 0 || entry.SheetRow != 0))
            throw new InvalidDataException($"cards.json actorCardArt '{id}': sheetColumn/sheetRow require sheetTexture");
    }

    private static CardIdentity FromEntry(CardIdentityEntry entry, string canonicalId)
    {
        if (entry.RechargeTicks < 0)
            throw new InvalidDataException($"cards.json '{canonicalId}': rechargeTicks must be >= 0");
        if (float.IsNaN(entry.AnimTime) || entry.AnimTime < 0f || entry.AnimTime >= 1f)
            throw new InvalidDataException($"cards.json '{canonicalId}': animTime must be in [0,1)");
        var tint = ParseTint(entry.Tint, canonicalId);
        var hasReanim = !string.IsNullOrWhiteSpace(entry.Reanim);
        var hasActor = !string.IsNullOrWhiteSpace(entry.ActorId);
        var hasImage = !string.IsNullOrWhiteSpace(entry.Image);
        var artKind = hasActor ? CardArtKind.Actor : hasReanim ? CardArtKind.Reanim : hasImage ? CardArtKind.Image : CardArtKind.None;
        if (hasActor && (hasReanim || hasImage))
            throw new InvalidDataException($"cards.json '{canonicalId}': declare actorId or reanim/image, not both");
        if (entry.PacketBackgroundCel is { } packetCel && (packetCel < 0 || packetCel >= SeedPacketLayout.SeedsCelCount))
            throw new InvalidDataException($"cards.json '{canonicalId}': packetBackgroundCel must be a valid seeds.png cel");
        if (hasReanim && hasImage)
            throw new InvalidDataException($"cards.json '{canonicalId}': declare either reanim or image, not both");
        if (entry.ImageWidth.HasValue != entry.ImageHeight.HasValue)
            throw new InvalidDataException($"cards.json '{canonicalId}': imageWidth and imageHeight must be given together");
        if (entry.ImageWidth is <= 0f || entry.ImageHeight is <= 0f)
            throw new InvalidDataException($"cards.json '{canonicalId}': imageWidth/imageHeight must be > 0");
        if (entry.ScaleX <= 0f || entry.ScaleY <= 0f)
            throw new InvalidDataException($"cards.json '{canonicalId}': scaleX/scaleY must be > 0");
        var displayKey = string.IsNullOrWhiteSpace(entry.DisplayNameKey) ? canonicalId : entry.DisplayNameKey.Trim();
        var tooltipKey = string.IsNullOrWhiteSpace(entry.TooltipKey) ? canonicalId + "_TOOLTIP" : entry.TooltipKey.Trim();
        var fallbackName = string.IsNullOrWhiteSpace(entry.FallbackName) ? TitleCaseId(canonicalId) : entry.FallbackName;
        return new CardIdentity
        {
            Id = canonicalId,
            DisplayNameKey = displayKey,
            TooltipKey = tooltipKey,
            FallbackName = fallbackName,
            FallbackTooltip = entry.FallbackTooltip ?? string.Empty,
            Cost = entry.Cost,
            ShowPrice = entry.ShowPrice ?? entry.Cost.HasValue,
            PacketBackgroundCel = entry.PacketBackgroundCel ?? 2,
            RechargeTicks = entry.RechargeTicks,
            IsPlant = entry.IsPlant ?? false,
            SeedIndex = -1,
            ActorId = hasActor ? entry.ActorId.Trim() : string.Empty,
            ArtKind = artKind,
            Reanim = hasReanim ? entry.Reanim.Trim() : string.Empty,
            Animation = string.IsNullOrWhiteSpace(entry.Animation) ? "anim_idle" : entry.Animation.Trim(),
            AnimTime = entry.AnimTime,
            ArtTint = tint,
            ArtScaleX = entry.ScaleX,
            ArtScaleY = entry.ScaleY,
            ArtOffsetX = entry.OffsetX,
            ArtOffsetY = entry.OffsetY,
            MirrorX = entry.MirrorX,
            ZombieCacheLayout = entry.ZombieCacheLayout,
            ActorArtAnimation = string.IsNullOrWhiteSpace(entry.ActorAnimation) ? string.Empty : entry.ActorAnimation.Trim(),
            ActorArtCacheWidth = entry.CacheWidth ?? 120,
            ActorArtCacheHeight = entry.CacheHeight ?? 120,
            ActorArtCacheOriginX = entry.CacheOriginX ?? 20f,
            ActorArtCacheOriginY = entry.CacheOriginY ?? 20f,
            ActorArtCacheScaleX = entry.CacheScaleX ?? 1f,
            ActorArtCacheScaleY = entry.CacheScaleY ?? 1f,
            ExtraAnimations = entry.ExtraAnimations?.Where(a => !string.IsNullOrWhiteSpace(a)).Select(a => a.Trim()).ToArray() ?? Array.Empty<string>(),
            ImageFile = hasImage ? entry.Image.Trim() : string.Empty,
            ImageX = entry.ImageX,
            ImageY = entry.ImageY,
            ImageWidth = entry.ImageWidth,
            ImageHeight = entry.ImageHeight,
            Source = "cards.json",
            Evidence = entry.Evidence ?? string.Empty,
        };
    }

    private static CardIdentity NormalizeIdentity(CardIdentity raw, string canonicalId)
    {
        if (raw == null)
            throw new InvalidDataException("card identity must not be null");
        if (string.Equals(raw.Id, canonicalId, StringComparison.Ordinal))
            return raw;
        // Create() may be handed lowercase ids; copy with the canonical id.
        return new CardIdentity
        {
            Id = canonicalId,
            DisplayNameKey = string.IsNullOrWhiteSpace(raw.DisplayNameKey) ? canonicalId : raw.DisplayNameKey,
            TooltipKey = string.IsNullOrWhiteSpace(raw.TooltipKey) ? canonicalId + "_TOOLTIP" : raw.TooltipKey,
            FallbackName = string.IsNullOrWhiteSpace(raw.FallbackName) ? TitleCaseId(canonicalId) : raw.FallbackName,
            FallbackTooltip = raw.FallbackTooltip,
            Cost = raw.Cost,
            ShowPrice = raw.ShowPrice,
            PacketBackgroundCel = raw.PacketBackgroundCel,
            RechargeTicks = raw.RechargeTicks,
            IsPlant = raw.IsPlant,
            SeedIndex = raw.SeedIndex,
            ActorId = raw.ActorId,
            ArtKind = raw.ArtKind,
            Reanim = raw.Reanim,
            Animation = raw.Animation,
            AnimTime = raw.AnimTime,
            ArtTint = raw.ArtTint,
            ArtScaleX = raw.ArtScaleX,
            ArtScaleY = raw.ArtScaleY,
            ArtOffsetX = raw.ArtOffsetX,
            ArtOffsetY = raw.ArtOffsetY,
            ActorArtAnimation = raw.ActorArtAnimation,
            ExtraAnimations = raw.ExtraAnimations,
            ActorArtAnimTime = raw.ActorArtAnimTime,
            ActorArtCacheScaleX = raw.ActorArtCacheScaleX,
            ActorArtCacheScaleY = raw.ActorArtCacheScaleY,
            ActorArtCacheWidth = raw.ActorArtCacheWidth,
            ActorArtCacheHeight = raw.ActorArtCacheHeight,
            ActorArtCacheOriginX = raw.ActorArtCacheOriginX,
            ActorArtCacheOriginY = raw.ActorArtCacheOriginY,
            ActorArtScaleX = raw.ActorArtScaleX,
            ActorArtScaleY = raw.ActorArtScaleY,
            ActorArtOffsetX = raw.ActorArtOffsetX,
            ActorArtOffsetY = raw.ActorArtOffsetY,
            SheetTexture = raw.SheetTexture,
            SheetColumn = raw.SheetColumn,
            SheetRow = raw.SheetRow,
            SheetMaxScale = raw.SheetMaxScale,
            ActorArtEvidence = raw.ActorArtEvidence,
            ImageFile = raw.ImageFile,
            ImageX = raw.ImageX,
            ImageY = raw.ImageY,
            ImageWidth = raw.ImageWidth,
            ImageHeight = raw.ImageHeight,
            Source = raw.Source,
            Evidence = raw.Evidence,
        };
    }

    private static CardTint ParseTint(int[]? tint, string cardId)
    {
        if (tint == null || tint.Length == 0)
            return CardTint.White;
        if (tint.Length is not (3 or 4))
            throw new InvalidDataException($"cards.json '{cardId}': tint must be [r,g,b] or [r,g,b,a]");
        foreach (var value in tint)
            if (value is < 0 or > 255)
                throw new InvalidDataException($"cards.json '{cardId}': tint channel {value} outside 0..255");
        return CardTint.FromRgb(tint[0], tint[1], tint[2], tint.Length == 4 ? tint[3] : 255);
    }

    private static string TitleCaseId(string id) =>
        string.Join(' ', id.Split('_', StringSplitOptions.RemoveEmptyEntries)
            .Select(part => part.Length == 0 ? part : char.ToUpperInvariant(part[0]) + part[1..].ToLowerInvariant()));

    private static IReadOnlyList<PlantDef> ReadEmbeddedPlants(Assembly assembly)
    {
        using var stream = assembly.GetManifestResourceStream(EmbeddedPlantsResource)
                           ?? throw new InvalidDataException($"embedded resource '{EmbeddedPlantsResource}' is missing");
        using var reader = new StreamReader(stream);
        var file = JsonSerializer.Deserialize<PlantsFile>(reader.ReadToEnd(), JsonOptions)
                   ?? throw new InvalidDataException("plants.json is empty");
        return file.Plants ?? new List<PlantDef>();
    }

    private static CardsFile ReadEmbeddedCards(Assembly assembly)
    {
        using var stream = assembly.GetManifestResourceStream(EmbeddedCardsResource)
                           ?? throw new InvalidDataException($"embedded resource '{EmbeddedCardsResource}' is missing");
        using var reader = new StreamReader(stream);
        return ReadCardsJson(reader.ReadToEnd(), EmbeddedCardsResource);
    }

    private static CardsFile ReadCardsJson(string json, string source)
    {
        CardsFile? file;
        try
        {
            file = JsonSerializer.Deserialize<CardsFile>(json, JsonOptions);
        }
        catch (JsonException exception)
        {
            throw new InvalidDataException($"cards.json invalid ({source}): {exception.Message}", exception);
        }
        if (file == null)
            throw new InvalidDataException($"cards.json is empty ({source})");
        file.Cards ??= new List<CardIdentityEntry>();
        file.ActorCardArt ??= new List<ActorCardArtEntry>();
        return file;
    }
}
