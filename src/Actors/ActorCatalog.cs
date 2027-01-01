using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace PVZGodotZP.Actors;

public sealed class ActorDataException : Exception
{
    public ActorDataException(IReadOnlyList<string> errors, string? source = null)
        : base((source is null ? "Actor data validation failed" : $"Actor data validation failed ({source})") +
               ":" + Environment.NewLine + string.Join(Environment.NewLine, errors))
    {
        Errors = errors;
    }

    public IReadOnlyList<string> Errors { get; }
}

/// <summary>
/// Loads and validates the unified actor catalog (src/Data/GameData/actors.json).
/// The catalog is pure data: it has no Godot, World, BattleScene or LevelScene reference.
/// </summary>
public sealed class ActorCatalog
{
    public const string EmbeddedResource = "PVZGodotZP.Data.actors.json";

    public static readonly IReadOnlySet<string> KnownComponentTypes = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "health",
        "shooter",
        "sunProducer",
        "fuseExplosion",
        "proximityMine",
        "meleeConsume",
        "walker",
        "armor",
        "vault",
        "newspaper",
        "dancer",
        "backupDancer",
        "graveConsume",
        "charmOnBite",
        "iceBlast",
        "doomBlast",
        "rowAreaAttack",
        "threatHide",
        "squash",
        "snorkel",
        "tangleKelp",
        "zamboni",
        "bobsled",
        "spikeweed",
        "torchwood",
        "dolphinrider",
        "tallNut",
        "jackInTheBox",
        "plantern",
        "cactus",
        "blover",
        "coffeeBean",
        "garlic",
        "catapult",
        "umbrella",
        "gargantuar",
        "imp",
        "marigold",
        "boss",
        "balloon",
        "splitpea",
        "starfruit",
        "digger",
        "pumpkin",
        "pogo",
        "yeti",
        "magnetShroom",
        "goldMagnet",
        "cobCannon",
        "imitater",
        "flowerpot",
        "bungee",
        "ladder",
        "zomBotanyShooter",
        "zomBotanyJalapeno",
        "zomBotanySquash",
    };

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    private readonly Dictionary<string, ActorDefinition> _byLegacyId = new(StringComparer.Ordinal);
    private readonly Dictionary<int, ActorDefinition> _plantsBySeedIndex = new();
    private readonly Dictionary<int, ActorDefinition> _zombiesByTypeIndex = new();
    private readonly Dictionary<string, ProjectileDefinition> _projectiles = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, ActorDefinition> _byActorId = new(StringComparer.Ordinal);
    private readonly List<string> _warnings = new();

    private ActorCatalog(ActorsFile file, string sourceName)
    {
        SourceName = sourceName;
        SchemaVersion = file.SchemaVersion;
        VersionProfile = file.VersionProfile;
        Source = file.Source;
        Plants = file.Plants;
        Zombies = file.Zombies;
        ProjectileDefinitions = file.Projectiles;

        foreach (var projectile in file.Projectiles)
        {
            _projectiles[projectile.Id] = projectile;
        }

        foreach (var actor in file.Plants.Concat(file.Zombies))
        {
            _byActorId[actor.Id] = actor;
            if (!string.IsNullOrWhiteSpace(actor.LegacyId))
            {
                _byLegacyId[actor.LegacyId] = actor;
            }
        }

        foreach (var plant in file.Plants)
        {
            _plantsBySeedIndex[plant.LegacyIndex] = plant;
        }

        foreach (var zombie in file.Zombies)
        {
            _zombiesByTypeIndex[zombie.LegacyIndex] = zombie;
        }
    }

    public string SourceName { get; }
    public int SchemaVersion { get; }
    public string VersionProfile { get; }
    public string Source { get; }
    public IReadOnlyList<ActorDefinition> Plants { get; }
    public IReadOnlyList<ActorDefinition> Zombies { get; }
    public IReadOnlyList<ProjectileDefinition> ProjectileDefinitions { get; }
    public IReadOnlyList<string> Warnings => _warnings;
    public IEnumerable<ActorDefinition> All => Plants.Concat(Zombies);

    public static ActorCatalog LoadEmbedded()
    {
        var assembly = typeof(ActorCatalog).Assembly;
        using var stream = assembly.GetManifestResourceStream(EmbeddedResource)
            ?? throw new ActorDataException(new[] { $"embedded resource '{EmbeddedResource}' is missing" });
        using var reader = new StreamReader(stream);
        return FromJson(reader.ReadToEnd(), EmbeddedResource);
    }

    public static ActorCatalog LoadFromFile(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        if (!File.Exists(path))
        {
            throw new FileNotFoundException("actor catalog not found", path);
        }

        return FromJson(File.ReadAllText(path), path);
    }

    public static ActorCatalog FromJson(string json, string sourceName = "<memory>")
    {
        ArgumentNullException.ThrowIfNull(json);
        ActorsFile? file;
        try
        {
            file = JsonSerializer.Deserialize<ActorsFile>(json, JsonOptions);
        }
        catch (JsonException ex)
        {
            throw new ActorDataException(new[] { "invalid JSON: " + ex.Message }, sourceName);
        }

        if (file is null)
        {
            throw new ActorDataException(new[] { "empty JSON document" }, sourceName);
        }

        var catalog = new ActorCatalog(file, sourceName);
        catalog.Validate();
        return catalog;
    }

    public ActorDefinition GetPlant(int seedIndex) =>
        _plantsBySeedIndex.TryGetValue(seedIndex, out var plant)
            ? plant
            : throw new KeyNotFoundException($"Unknown plant seed index {seedIndex}.");

    public ActorDefinition GetZombie(int typeIndex) =>
        _zombiesByTypeIndex.TryGetValue(typeIndex, out var zombie)
            ? zombie
            : throw new KeyNotFoundException($"Unknown zombie type index {typeIndex}.");

    public ActorDefinition Get(string actorId) =>
        _byActorId.TryGetValue(actorId, out var actor)
            ? actor
            : throw new KeyNotFoundException($"Unknown actor id '{actorId}'.");

    public bool TryGet(ActorId id, out ActorDefinition actor) =>
        _byActorId.TryGetValue(id.ToString(), out actor!);

    public bool TryGetByLegacyId(string legacyId, out ActorDefinition actor) =>
        _byLegacyId.TryGetValue(legacyId, out actor!);

    public bool TryGetProjectile(string id, out ProjectileDefinition projectile) =>
        _projectiles.TryGetValue(id, out projectile!);

    public ProjectileDefinition GetProjectile(string id) =>
        _projectiles.TryGetValue(id, out var projectile)
            ? projectile
            : throw new KeyNotFoundException($"Unknown projectile '{id}'.");

    /// <summary>Normalizes and validates an actor id string (used by level/actor references).</summary>
    public ActorId ResolveActorId(string text) => ActorId.Parse(text);

    private void Validate()
    {
        var errors = new List<string>();

        if (SchemaVersion != 1)
            errors.Add($"schemaVersion must be 1, got {SchemaVersion}.");
        if (string.IsNullOrWhiteSpace(VersionProfile))
            errors.Add("versionProfile must not be empty.");
        if (string.IsNullOrWhiteSpace(Source))
            errors.Add("source must not be empty (evidence pointer).");

        ValidateProjectiles(errors);
        // Count is defined by the catalog file itself; ids and legacy indices are validated
        // densely against each list's actual length instead of a fixed 49/33.
        ValidateActors(Plants, ActorKind.Plant, 'P', errors);
        ValidateActors(Zombies, ActorKind.Zombie, 'Z', errors);
        ValidateIndexCoverage(Plants, "plant", errors);
        ValidateIndexCoverage(Zombies, "zombie", errors);

        foreach (var actor in All)
        {
            if (actor.Status == ActorImplementationStatus.DataOnly && actor.Reanim is not null)
            {
                _warnings.Add($"{actor.Id} ({actor.LegacyId}) is data-only but has a visual mapping; visual fidelity is TODO.");
            }
            // r24-shadow guard (user feedback: CherryBomb/Wall-nut shipped without shadows):
            // every implemented plant that draws a body reanim must declare its Plant::DrawShadow
            // data (generic template: plantshadow.png, offsetX -3, offsetY 51, scale 1, local z 0;
            // source-specific offsets or an explicit no-shadow species are data too). Non-blocking
            // warning so the legacy implemented plants can be migrated one at a time.
            if (actor.Kind == ActorKind.Plant && actor.Status == ActorImplementationStatus.Implemented &&
                actor.Reanim is not null && actor.Shadow is null)
            {
                _warnings.Add($"{actor.Id} ({actor.LegacyId}) is an implemented plant with a reanim but declares no shadow; add the generic Plant::DrawShadow template (plantshadow.png, offsetX -3, offsetY 51, scale 1, z 0) or its source-specific variant.");
            }
        }

        if (errors.Count > 0)
            throw new ActorDataException(errors, SourceName);
    }

    private void ValidateProjectiles(List<string> errors)
    {
        var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var projectile in ProjectileDefinitions)
        {
            if (string.IsNullOrWhiteSpace(projectile.Id))
                errors.Add("projectile with empty id");
            else if (!ids.Add(projectile.Id))
                errors.Add($"duplicate projectile id '{projectile.Id}'");
            if (projectile.Speed <= 0f)
                errors.Add($"projectile '{projectile.Id}' speed must be > 0");
            if (projectile.Damage < 0)
                errors.Add($"projectile '{projectile.Id}' damage must be >= 0");
            if (projectile.ChillTicks < 0)
                errors.Add($"projectile '{projectile.Id}' chillTicks must be >= 0");
            if (projectile.ChillSpeedFactor is <= 0f or > 1f)
                errors.Add($"projectile '{projectile.Id}' chillSpeedFactor must be (0,1]");
        }
    }

    private void ValidateActors(
        IReadOnlyList<ActorDefinition> actors,
        ActorKind expectedKind,
        char expectedPrefix,
        List<string> errors)
    {
        var ids = new HashSet<string>(StringComparer.Ordinal);
        var legacyIds = new HashSet<string>(StringComparer.Ordinal);

        for (var i = 0; i < actors.Count; i++)
        {
            var actor = actors[i];
            var expectedId = $"{expectedPrefix}_{i + 1:00}";

            if (!string.Equals(actor.Id, expectedId, StringComparison.Ordinal))
                errors.Add($"actor at position {i} has id '{actor.Id}', expected '{expectedId}' (order is the unified id contract).");
            if (!ActorId.TryParse(actor.Id, out var parsed) || parsed.Series != (expectedPrefix == 'P' ? ActorSeries.Plant : ActorSeries.Zombie))
                errors.Add($"actor id '{actor.Id}' is not a valid {expectedPrefix}_NN id.");
            if (!ids.Add(actor.Id))
                errors.Add($"duplicate actor id '{actor.Id}'.");
            if (actor.Kind != expectedKind)
                errors.Add($"{actor.Id} kind is {actor.Kind}, expected {expectedKind}.");
            if (string.IsNullOrWhiteSpace(actor.LegacyId))
                errors.Add($"{actor.Id} legacyId must not be empty.");
            else if (!legacyIds.Add(actor.LegacyId))
                errors.Add($"duplicate legacyId '{actor.LegacyId}'.");
            if (actor.Health <= 0)
                errors.Add($"{actor.Id} health must be > 0.");
            if (actor.Damage < 0)
                errors.Add($"{actor.Id} damage must be >= 0.");
            if (actor.AttackInterval < 0)
                errors.Add($"{actor.Id} attackInterval must be >= 0.");
            if (actor.Speed < 0)
                errors.Add($"{actor.Id} speed must be >= 0.");
            if (actor.SpeedMax > 0f && actor.SpeedMin > actor.SpeedMax)
                errors.Add($"{actor.Id} speedMin must be <= speedMax.");
            if (actor.SpeedMax > 0f && (actor.Speed < actor.SpeedMin || actor.Speed > actor.SpeedMax))
                errors.Add($"{actor.Id} speed {actor.Speed} is outside [{actor.SpeedMin}, {actor.SpeedMax}].");

            ValidateVisual(actor, errors);
            ValidateAnimation(actor, errors);
            ValidateNightZombie(actor, errors);
            ValidateComponents(actor, errors);
            ValidateAppearance(actor, errors);
            ValidateSpawnBranch(actor, errors);
            ValidatePlantFeedback(actor, errors);
        }

    }

    /// <summary>
    /// r24 data contracts: health-stage appearance (Wall-nut CRACKED1/2) and chew feedback
    /// (chomp_soft + WALLNUT_EAT_SMALL). Particle names must resolve in the embedded
    /// particles.json catalog; thresholds must be ordered most-damaged first.
    /// </summary>
    private static void ValidatePlantFeedback(ActorDefinition actor, List<string> errors)
    {
        if (actor.HealthStages is { } health)
        {
            if (health.EatenAnimationRateFps < 0f)
                errors.Add($"{actor.Id} healthStages.eatenAnimationRateFps must be >= 0.");
            if (health.ResumeAnimationRateMax > 0f && health.ResumeAnimationRateMax < health.ResumeAnimationRateMin)
                errors.Add($"{actor.Id} healthStages.resumeAnimationRateMin must be <= max.");
            var previous = 0d;
            foreach (var stage in health.Stages)
            {
                if (stage.HealthBelowDenominator <= 0 || stage.HealthBelowNumerator <= 0)
                    errors.Add($"{actor.Id} healthStages stage '{stage.Id}' needs positive below numerator/denominator.");
                else
                {
                    var threshold = stage.HealthBelowNumerator / (double)stage.HealthBelowDenominator;
                    if (threshold <= previous)
                        errors.Add($"{actor.Id} healthStages stages must be ordered most-damaged (lowest threshold) first.");
                    previous = threshold;
                }
                if (string.IsNullOrWhiteSpace(stage.Track) || string.IsNullOrWhiteSpace(stage.ImageSymbol))
                    errors.Add($"{actor.Id} healthStages stage '{stage.Id}' needs track and imageSymbol.");
                if (stage.Particle.Length > 0 && !ParticleCatalog.TryGet(stage.Particle, out _))
                    errors.Add($"{actor.Id} healthStages stage '{stage.Id}' references unknown particle '{stage.Particle}'.");
            }
        }
        if (actor.ChewFeedback is { } chew)
        {
            if (string.IsNullOrWhiteSpace(chew.SoundCue))
                errors.Add($"{actor.Id} chewFeedback.soundCue must not be empty.");
            if (chew.Particle.Length > 0 && !ParticleCatalog.TryGet(chew.Particle, out _))
                errors.Add($"{actor.Id} chewFeedback references unknown particle '{chew.Particle}'.");
        }
        // r57 / R56-A01: PlantInitialize body-rate contract (generic 10..15 + switch override/fixed).
        if (actor.BodyRate is { } bodyRate)
        {
            if (actor.Kind != ActorKind.Plant || actor.Reanim is null)
                errors.Add($"{actor.Id} bodyRate is only valid for a plant with a reanim visual.");
            if (!float.IsFinite(bodyRate.InitialMinFps) || !float.IsFinite(bodyRate.InitialMaxFps) ||
                bodyRate.InitialMinFps <= 0f || bodyRate.InitialMaxFps <= bodyRate.InitialMinFps)
                errors.Add($"{actor.Id} bodyRate initial min/max must be finite with 0 < min < max.");
            if (bodyRate.OverrideMinFps is not null || bodyRate.OverrideMaxFps is not null)
            {
                if (bodyRate.OverrideMinFps is not { } omin || bodyRate.OverrideMaxFps is not { } omax ||
                    !float.IsFinite(omin) || !float.IsFinite(omax) || omin <= 0f || omax <= omin)
                    errors.Add($"{actor.Id} bodyRate override needs finite min/max with 0 < min < max.");
                if (bodyRate.FixedFps > 0f)
                    errors.Add($"{actor.Id} bodyRate cannot declare both override range and fixedFps.");
            }
            if (!float.IsFinite(bodyRate.FixedFps) || bodyRate.FixedFps < 0f)
                errors.Add($"{actor.Id} bodyRate fixedFps must be finite and >= 0.");
        }
        // r57 / R56-A02: the blink countdown block is on every body-reanim plant. Clips may be
        // empty (countdown-only shared-RNG parity); declared clips need weights + frame counts.
        if (actor.Blink is { } blink)
        {
            if (blink.RateFps <= 0f)
                errors.Add($"{actor.Id} blink.rateFps must be > 0.");
            if (blink.InitialDelayMinTicks < 0 || blink.InitialDelayJitterTicks < 0 ||
                blink.InitialOverrideMinTicks < 0 || blink.InitialOverrideJitterTicks < 0 ||
                blink.PreRollMinTicks < 0 || blink.PreRollJitterTicks < 0 ||
                blink.RepeatDelayMinTicks < 0 || blink.RepeatDelayJitterTicks < 0 ||
                blink.ArmedDelayMinTicks < 0 || blink.ArmedDelayJitterTicks < 0)
                errors.Add($"{actor.Id} blink delay min/jitter values must be >= 0.");
            if (actor.Reanim is null)
                errors.Add($"{actor.Id} blink requires a reanim visual.");
            if (blink.ClipRoll < 0)
                errors.Add($"{actor.Id} blink clipRoll must be >= 0.");
            if (blink.AttachTo is not ("body" or "head"))
                errors.Add($"{actor.Id} blink attachTo must be 'body' or 'head'.");
            if (blink.BasePoseFrame < -1)
                errors.Add($"{actor.Id} blink basePoseFrame must be >= -1 (original mFrameBasePose default -1 = current animation start).");
            if (string.IsNullOrWhiteSpace(blink.AttachTrack))
                errors.Add($"{actor.Id} blink attachTrack must not be empty.");
            var totalWeight = 0;
            foreach (var clip in blink.Clips)
            {
                if (string.IsNullOrWhiteSpace(clip.Animation))
                    errors.Add($"{actor.Id} blink clip animation must not be empty.");
                if (clip.Weight <= 0)
                    errors.Add($"{actor.Id} blink clip '{clip.Animation}' weight must be > 0.");
                if (clip.Frames <= 0)
                    errors.Add($"{actor.Id} blink clip '{clip.Animation}' frames must be > 0.");
                totalWeight += Math.Max(0, clip.Weight);
            }
            if (blink.Clips.Count > 0 && totalWeight <= 0)
                errors.Add($"{actor.Id} blink clips must sum to a positive weight.");
            if (blink.Clips.Count > 0 && blink.ClipRoll > 0 && totalWeight != blink.ClipRoll)
                errors.Add($"{actor.Id} blink clipRoll must equal the sum of clip weights.");
            if (blink.Clips.Count > 1 && blink.ClipRoll == 0)
                errors.Add($"{actor.Id} blink clipRoll > 0 is required to choose between multiple clips.");
            if (blink.Clips.Count == 0 && blink.ClipRoll > 0)
                errors.Add($"{actor.Id} blink clipRoll requires at least one clip.");
        }
        // r58: PlantInitialize switch-tail position jitter and Plant::Animate top-of-tick shake.
        if (actor.PlantInitializeJitter is { } jitter)
        {
            if (actor.Kind != ActorKind.Plant || actor.Reanim is null)
                errors.Add($"{actor.Id} plantInitializeJitter is only valid for a plant with a reanim visual.");
            if (jitter.XRandomRange < 0 || jitter.YRandomRange < 0)
                errors.Add($"{actor.Id} plantInitializeJitter random ranges must be >= 0.");
            if (jitter.XRandomRange == 0 && jitter.YRandomRange == 0)
                errors.Add($"{actor.Id} plantInitializeJitter must declare at least one axis draw.");
            if (!float.IsFinite(jitter.XOffset) || !float.IsFinite(jitter.YOffset))
                errors.Add($"{actor.Id} plantInitializeJitter offsets must be finite.");
        }
        if (actor.PlantAnimateShake is { } shake)
        {
            if (actor.Kind != ActorKind.Plant || actor.Reanim is null)
                errors.Add($"{actor.Id} plantAnimateShake is only valid for a plant with a reanim visual.");
            if (!float.IsFinite(shake.MinX) || !float.IsFinite(shake.MaxX) ||
                !float.IsFinite(shake.MinY) || !float.IsFinite(shake.MaxY) ||
                shake.MaxX <= shake.MinX || shake.MaxY <= shake.MinY)
                errors.Add($"{actor.Id} plantAnimateShake x/y ranges must be finite with min < max.");
        }
    }

    private void ValidateVisual(ActorDefinition actor, List<string> errors)
    {
        if (actor.Shadow is { } shadow)
        {
            if (string.IsNullOrWhiteSpace(shadow.Texture))
                errors.Add($"{actor.Id} shadow.texture must not be empty.");
            if (string.IsNullOrWhiteSpace(shadow.NightTexture))
                errors.Add($"{actor.Id} shadow.nightTexture must not be empty.");
            if (shadow.ScaleX <= 0f || shadow.ScaleY <= 0f)
                errors.Add($"{actor.Id} shadow scale must be > 0.");
            if (shadow.Layer is not ("actor" or "ground"))
                errors.Add($"{actor.Id} shadow.layer must be 'actor' or 'ground'.");
            var stageStates = new HashSet<int>();
            foreach (var stage in shadow.StageScales)
            {
                if (!stageStates.Add(stage.State))
                    errors.Add($"{actor.Id} shadow.stageScales has duplicate state {stage.State}.");
                if (stage.AnimateWithBody)
                {
                    if (!float.IsFinite(stage.ScaleStart) || !float.IsFinite(stage.ScaleEnd) ||
                        stage.ScaleStart <= 0f || stage.ScaleEnd <= 0f)
                        errors.Add($"{actor.Id} shadow stage {stage.State} animated scale range must be finite and > 0.");
                }
                else if (!float.IsFinite(stage.Scale) || stage.Scale <= 0f)
                {
                    errors.Add($"{actor.Id} shadow stage {stage.State} scale must be finite and > 0.");
                }
            }
        }

        // r42: every zombie declares its visual-root offset from logical mPos (source
        // Zombie::UpdateReanim overlay origin = mPos + (15,-8)). Plants do not carry one.
        if (actor.VisualRootOffset is { } visualRoot)
        {
            if (!float.IsFinite(visualRoot.X) || !float.IsFinite(visualRoot.Y))
                errors.Add($"{actor.Id} visualRootOffset x/y must be finite.");
        }
        else if (actor.Kind == ActorKind.Zombie)
        {
            errors.Add($"{actor.Id} zombie must declare visualRootOffset (Zombie::UpdateReanim overlay origin = mPos+(15,-8), with r60 type branches Z_05/Z_08).");
        }

        // r60: PlantDrawHeightOffset is a plant-only presentation offset. Every implemented
        // body-reanim plant declares it explicitly (including 0) so no visual depends on a
        // hard-coded seed switch: Puff +5, Scaredy -14, Grave Buster -40, others 0.
        if (actor.PlantDrawHeightOffsetY is { } heightOffset)
        {
            if (!float.IsFinite(heightOffset))
                errors.Add($"{actor.Id} plantDrawHeightOffsetY must be finite.");
            if (actor.Kind != ActorKind.Plant)
                errors.Add($"{actor.Id} plantDrawHeightOffsetY is only valid for plants.");
        }
        else if (actor.Kind == ActorKind.Plant && actor.Status == ActorImplementationStatus.Implemented &&
                 actor.Reanim is not null)
        {
            errors.Add($"{actor.Id} implemented plant with a reanim must declare plantDrawHeightOffsetY (PlantDrawHeightOffset).");
        }

        var visual = actor.Reanim;
        if (visual is null)
        {
            if (actor.Status == ActorImplementationStatus.Implemented && actor.HasComponent("shooter"))
                errors.Add($"{actor.Id} is an implemented shooter but has no reanim visual.");
            return;
        }

        if (string.IsNullOrWhiteSpace(visual.Body))
            errors.Add($"{actor.Id} reanim.body must not be empty when reanim is present.");

        // r57 / R56-A01-A02 data completeness: every body-reanim PLANT owns the PlantInitialize
        // body-rate contract and the generic blink countdown block. Previews draw none of them.
        if (actor.Kind == ActorKind.Plant)
        {
            if (actor.BodyRate is null)
                errors.Add($"{actor.Id} plant with a body reanim must declare bodyRate (PlantInitialize RandRangeFloat(10,15)).");
            if (actor.Blink is null)
                errors.Add($"{actor.Id} plant with a body reanim must declare blink (generic PlantInitialize 400 + Rand(400) countdown).");
        }
        if (visual.VisibleTracks.Any(t => string.Equals(t, "Zombie_mustache", StringComparison.OrdinalIgnoreCase)))
            errors.Add($"{actor.Id} must never show Zombie_mustache (cheat-only track).");

        if (actor.Attachment is { } attachment)
        {
            if (string.IsNullOrWhiteSpace(attachment.Track))
                errors.Add($"{actor.Id} attachment.track must not be empty.");
            // Empty reanim.head means "reuse reanim.body" (PeaShooter/SnowPea/Repeater);
            // the Godot sprite resolves it at load time.
        }

        if (actor.HasComponent("shooter"))
        {
            // r116 3-3 Threepeater: Plant::Fire uses a fixed (mX+45,mY+10) origin for every
            // head and never calls GetPeaHeadOffset, so Shoot.originX/originY replace muzzle.
            var hasFixedOrigin = actor.Shoot is { OriginX: not null, OriginY: not null };
            if (actor.Muzzle is null)
            {
                if (!hasFixedOrigin)
                    errors.Add($"{actor.Id} shooter is missing muzzle config.");
            }
            else
            {
                if (string.IsNullOrWhiteSpace(actor.Muzzle.Track))
                    errors.Add($"{actor.Id} muzzle.track must not be empty.");
                if (actor.Muzzle.Follow is not ("head" or "body"))
                    errors.Add($"{actor.Id} muzzle.follow must be 'head' or 'body'.");
            }
        }

        if (visual.Companion is { } companion)
        {
            if (string.IsNullOrWhiteSpace(companion.Reanim))
                errors.Add($"{actor.Id} reanim.companion.reanim must not be empty.");
            if (string.IsNullOrWhiteSpace(companion.AttachTrack))
                errors.Add($"{actor.Id} reanim.companion.attachTrack must not be empty.");
            if (companion.RateFps < 0f)
                errors.Add($"{actor.Id} reanim.companion.rateFps must be >= 0.");
            if (companion.AttachBaseFrame < -1)
                errors.Add($"{actor.Id} reanim.companion.attachBaseFrame must be >= -1.");
            if (companion.ArmDropImage is { } swap &&
                (string.IsNullOrWhiteSpace(swap.Track) || string.IsNullOrWhiteSpace(swap.ImageSymbol) ||
                 string.IsNullOrWhiteSpace(swap.ImageFile)))
                errors.Add($"{actor.Id} reanim.companion.armDropImage needs track/imageSymbol/imageFile.");
            if (companion.Drop is { } drop)
            {
                if (drop.Particle is null)
                    errors.Add($"{actor.Id} reanim.companion.drop.particle is required.");
                else if (string.IsNullOrWhiteSpace(drop.Particle.Image) || drop.Particle.DurationTicks <= 0)
                    errors.Add($"{actor.Id} reanim.companion.drop.particle needs image and durationTicks > 0.");
                if (!float.IsFinite(drop.OffsetX) || !float.IsFinite(drop.OffsetY))
                    errors.Add($"{actor.Id} reanim.companion.drop offsets must be finite.");
            }
        }
    }

    private void ValidateComponents(ActorDefinition actor, List<string> errors)
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var component in actor.Components)
        {
            if (!KnownComponentTypes.Contains(component.Type))
            {
                errors.Add($"{actor.Id} unknown component '{component.Type}'.");
                continue;
            }

            if (!seen.Add(component.Type))
                errors.Add($"{actor.Id} duplicate component '{component.Type}'.");

            // r100: the declarative whitelist is the single owner of allowed parameter keys and
            // their JSON shapes. Unknown keys (including wrong-case spellings) used to fall back
            // silently to ComponentDefinition.GetX defaults; reject them before reading values.
            foreach (var parameterError in ComponentParameterRules.Validate(component))
                errors.Add($"{actor.Id} {parameterError}");

            if (component.Type.Equals("jackInTheBox", StringComparison.OrdinalIgnoreCase) &&
                (actor.Kind != ActorKind.Zombie || actor.JackInTheBox is null))
                errors.Add($"{actor.Id} jackInTheBox component requires a zombie with top-level jackInTheBox block.");
            if (component.Type.Equals("plantern", StringComparison.OrdinalIgnoreCase) && actor.Kind != ActorKind.Plant)
                errors.Add($"{actor.Id} plantern component is plant-only.");
            if (component.Type.Equals("splitpea", StringComparison.OrdinalIgnoreCase))
            {
                if (actor.Kind != ActorKind.Plant || actor.SplitPea is null)
                    errors.Add($"{actor.Id} splitpea component requires a plant with top-level splitPea block.");
                if (actor.Projectile is "" or "NONE" || !_projectiles.ContainsKey(actor.Projectile))
                    errors.Add($"{actor.Id} splitpea requires a known projectile id.");
                if (actor.AttackInterval <= 0) errors.Add($"{actor.Id} splitpea attackInterval must be > 0.");
            }
            if (component.Type.Equals("starfruit", StringComparison.OrdinalIgnoreCase))
            {
                if (actor.Kind != ActorKind.Plant || actor.Starfruit is null)
                    errors.Add($"{actor.Id} starfruit component requires a plant with top-level starfruit block.");
                if (actor.Projectile is "" or "NONE" || !_projectiles.ContainsKey(actor.Projectile))
                    errors.Add($"{actor.Id} starfruit requires a known projectile id.");
                if (actor.Shoot is null) errors.Add($"{actor.Id} starfruit requires ActorDefinition.Shoot.");
                if (actor.AttackInterval <= 0) errors.Add($"{actor.Id} starfruit attackInterval must be > 0.");
            }
            if (component.Type.Equals("digger", StringComparison.OrdinalIgnoreCase))
            {
                if (actor.Kind != ActorKind.Zombie || actor.Digger is null)
                    errors.Add($"{actor.Id} digger component requires a zombie with top-level digger block.");
                if (actor.Walk is null) errors.Add($"{actor.Id} digger requires a WalkDefinition.");
            }
            if (component.Type.Equals("pumpkin", StringComparison.OrdinalIgnoreCase))
            {
                if (actor.Kind != ActorKind.Plant || actor.Pumpkin is null)
                    errors.Add($"{actor.Id} pumpkin component requires a plant with top-level pumpkin block.");
                if (actor.AttackInterval != 0 || actor.Damage != 0 || actor.Projectile is not ("" or "NONE"))
                    errors.Add($"{actor.Id} pumpkin has no ordinary attack (attackInterval 0, damage 0, projectile NONE).");
            }
            if (component.Type.Equals("cactus", StringComparison.OrdinalIgnoreCase))
            {
                if (actor.Kind != ActorKind.Plant || actor.Cactus is null)
                    errors.Add($"{actor.Id} cactus component requires a plant with top-level cactus block.");
                if (actor.Shoot is null)
                    errors.Add($"{actor.Id} cactus requires ActorDefinition.Shoot as the low-posture shot.");
                if (actor.Projectile is "" or "NONE" || !_projectiles.ContainsKey(actor.Projectile))
                    errors.Add($"{actor.Id} cactus requires a known projectile id.");
                if (actor.AttackInterval <= 0)
                    errors.Add($"{actor.Id} cactus attackInterval must be > 0.");
            }

            switch (component.Type.ToLowerInvariant())
            {
                case "shooter":
                    if (actor.Projectile is "" or "NONE")
                        errors.Add($"{actor.Id} shooter requires a projectile id.");
                    else if (!_projectiles.ContainsKey(actor.Projectile))
                        errors.Add($"{actor.Id} references unknown projectile '{actor.Projectile}'.");
                    if (actor.AttackInterval <= 0)
                        errors.Add($"{actor.Id} shooter attackInterval must be > 0.");
                    break;
                case "walker":
                    if (actor.Kind != ActorKind.Zombie)
                        errors.Add($"{actor.Id} walker component is zombie-only.");
                    if (!float.IsFinite(component.GetFloat("chilledEatIntervalFactor", 2f)) ||
                        component.GetFloat("chilledEatIntervalFactor", 2f) <= 0f)
                        errors.Add($"{actor.Id} walker chilledEatIntervalFactor must be > 0.");
                    if (!float.IsFinite(component.GetFloat("chilledEatAnimationRateFactor", 0.5f)) ||
                        component.GetFloat("chilledEatAnimationRateFactor", 0.5f) <= 0f)
                        errors.Add($"{actor.Id} walker chilledEatAnimationRateFactor must be > 0.");
                    break;
                case "sunProducer":
                    if (component.GetInt("intervalMinTicks", 0) <= 0 || component.GetInt("intervalMaxTicks", 0) < component.GetInt("intervalMinTicks", 0))
                        errors.Add($"{actor.Id} sunProducer needs valid intervalMinTicks/intervalMaxTicks.");
                    if (component.GetInt("growthTicks", 0) < 0 || component.GetInt("growAnimationTicks", 100) <= 0)
                        errors.Add($"{actor.Id} sunProducer growthTicks/growAnimationTicks is invalid.");
                    if (component.GetInt("growthTicks", 0) > 0 &&
                        (component.GetInt("sunValue", 25) <= 0 || component.GetInt("grownSunValue", 25) <= 0))
                        errors.Add($"{actor.Id} growing sunProducer needs positive sunValue/grownSunValue.");
                    break;
                case "rowareaattack":
                    if (actor.Kind != ActorKind.Plant)
                        errors.Add($"{actor.Id} rowAreaAttack is plant-only.");
                    if (actor.Shoot is null)
                        errors.Add($"{actor.Id} rowAreaAttack must declare shoot animation/counter.");
                    if (actor.AttackInterval <= 0 || component.GetInt("launchRate", actor.AttackInterval) <= 0)
                        errors.Add($"{actor.Id} rowAreaAttack needs positive attackInterval/launchRate.");
                    if (component.GetFloat("attackWidth", 340f) <= 0f || component.GetInt("damage", actor.Damage) <= 0)
                        errors.Add($"{actor.Id} rowAreaAttack needs positive attackWidth/damage.");
                    if (component.GetInt("damageFlagsRaw", 2) < 0)
                        errors.Add($"{actor.Id} rowAreaAttack damageFlagsRaw must be >= 0.");
                    break;
                case "threathide":
                    if (actor.Kind != ActorKind.Plant)
                        errors.Add($"{actor.Id} threatHide is plant-only.");
                    if (component.GetFloat("radiusPixels", 120f) <= 0f || component.GetInt("rowSpan", 1) < 0)
                        errors.Add($"{actor.Id} threatHide needs radiusPixels > 0 and rowSpan >= 0.");
                    if (component.GetInt("hideAnimationFrames", 13) <= 0 || component.GetFloat("hideAnimationFps", 10f) <= 0f ||
                        component.GetInt("raiseAnimationFrames", 10) <= 0 ||
                        component.GetFloat("raiseRateMinFps", 7f) <= 0f ||
                        component.GetFloat("raiseRateMaxFps", 12f) < component.GetFloat("raiseRateMinFps", 7f) ||
                        component.GetInt("launchRate", 150) <= 0)
                        errors.Add($"{actor.Id} threatHide animation frames/rates/launchRate are invalid.");
                    break;
                case "snorkel":
                    if (actor.Kind != ActorKind.Zombie)
                        errors.Add($"{actor.Id} snorkel is zombie-only.");
                    if (actor.Reanim is null || actor.Walk is null || !seen.Contains("walker"))
                        errors.Add($"{actor.Id} snorkel requires a body reanim, walk data and the walker component.");
                    if (component.GetFloat("splashTime", 0.83f) <= 0f || component.GetFloat("splashTime", 0.83f) >= 1f)
                        errors.Add($"{actor.Id} snorkel.splashTime must be within (0,1).");
                    if (component.GetFloat("swimSpeed", 0.3f) <= 0f || component.GetFloat("enterPoolSpeed", 0.2f) < 0f ||
                        component.GetFloat("intoPoolAltitude", 10f) < 0f || component.GetFloat("exitAltitude", -90f) >= 0f ||
                        component.GetFloat("outOfPoolAltitudeStep", 2f) <= 0f)
                        errors.Add($"{actor.Id} snorkel movement/altitude parameters are invalid.");
                    if (component.GetInt("jumpInPoolFrames", 19) <= 0 || component.GetInt("swimFrames", 7) <= 0 ||
                        component.GetInt("upToEatFrames", 12) <= 0 || component.GetInt("eatFrames", 25) <= 0 ||
                        component.GetFloat("jumpInPoolRateFps", 16f) <= 0f || component.GetFloat("swimRateFps", 12f) <= 0f ||
                        component.GetFloat("upToEatRateFps", 24f) <= 0f || component.GetFloat("eatRateFps", 20f) <= 0f)
                        errors.Add($"{actor.Id} snorkel animation frame/rate parameters are invalid.");
                    foreach (var key in new[] { "jumpInPoolAnimation", "swimAnimation", "upToEatAnimation", "eatAnimation" })
                        if (string.IsNullOrWhiteSpace(component.GetString(key, "")))
                            errors.Add($"{actor.Id} snorkel.{key} must not be empty.");
                    foreach (var key in new[] { "splashParticle", "exitSplashParticle" })
                        if (component.GetString(key, "") is { Length: > 0 } snorkelParticle &&
                            !ParticleCatalog.TryGet(snorkelParticle, out _))
                            errors.Add($"{actor.Id} snorkel references unknown particle '{snorkelParticle}'.");
                    break;
                case "squash":
                    if (actor.Kind != ActorKind.Plant)
                        errors.Add($"{actor.Id} squash is plant-only.");
                    if (actor.Reanim is null)
                        errors.Add($"{actor.Id} squash needs a body reanim.");
                    foreach (var key in new[] { "lookTicks", "preLaunchTicks", "risingTicks", "fallingTicks", "doneFallingTicks" })
                        if (component.GetInt(key, 1) <= 0)
                            errors.Add($"{actor.Id} squash.{key} must be > 0.");
                    if (component.GetInt("impactAtTimer", 5) < 0 || component.GetInt("impactAtTimer", 5) > component.GetInt("fallingTicks", 10))
                        errors.Add($"{actor.Id} squash.impactAtTimer must be within 0..fallingTicks.");
                    if (component.GetInt("risingStartTimer", 50) <= component.GetInt("risingEndTimer", 20) || component.GetInt("risingEndTimer", 20) < 0)
                        errors.Add($"{actor.Id} squash rising curve timers must satisfy start > end >= 0.");
                    if (component.GetInt("plantWidth", 80) <= 0 || component.GetInt("plantHeight", 80) <= 0 ||
                        component.GetInt("attackWidth", 45) <= 0 || component.GetInt("attackHeight", 80) <= 0 ||
                        component.GetInt("damage", 1800) <= 0)
                        errors.Add($"{actor.Id} squash dimensions and damage must be positive.");
                    if (component.GetInt("attackOffsetX", 20) < -component.GetInt("plantWidth", 80) ||
                        component.GetInt("attackOffsetX", 20) + component.GetInt("attackWidth", 45) > component.GetInt("plantWidth", 80) ||
                        component.GetInt("damageFlagsRaw", 18) < 0 || component.GetInt("damageRangeFlags", 13) < 0)
                        errors.Add($"{actor.Id} squash attack rect/flags are invalid.");
                    if (component.GetInt("nonEatingRange", 70) < 0 || component.GetInt("eatingRange", 110) < component.GetInt("nonEatingRange", 70) ||
                        component.GetInt("leadTicks", 30) < 0 || component.GetInt("jumpHeight", 120) < 0 ||
                        component.GetFloat("lookRateFps", 24f) <= 0f || component.GetFloat("jumpUpRateFps", 24f) <= 0f ||
                        component.GetFloat("jumpDownRateFps", 60f) <= 0f || component.GetInt("shakeTicks", 12) < 0)
                        errors.Add($"{actor.Id} squash timing/rate/range parameters are invalid.");
                    foreach (var key in new[] { "lookLeftAnimation", "lookRightAnimation", "jumpUpAnimation", "jumpDownAnimation" })
                        if (string.IsNullOrWhiteSpace(component.GetString(key, "")))
                            errors.Add($"{actor.Id} squash.{key} must not be empty.");
                    foreach (var key in new[] { "landParticle", "waterLandParticle" })
                        if (component.GetString(key, "") is { Length: > 0 } particle && !ParticleCatalog.TryGet(particle, out _))
                            errors.Add($"{actor.Id} squash references unknown particle '{particle}'.");
                    break;
                case "tanglekelp":
                    if (actor.Kind != ActorKind.Plant)
                        errors.Add($"{actor.Id} tangleKelp is plant-only.");
                    if (actor.Reanim is null)
                        errors.Add($"{actor.Id} tangleKelp needs a body reanim.");
                    if (component.GetInt("grabTicks", 100) <= 0 || component.GetInt("dragUnderAtTimer", 50) < 0 ||
                        component.GetInt("dragUnderAtTimer", 50) > component.GetInt("grabTicks", 100) ||
                        component.GetInt("splashAtTimer", 20) < 0 || component.GetInt("splashAtTimer", 20) > component.GetInt("grabTicks", 100))
                        errors.Add($"{actor.Id} tangleKelp grabTicks/dragUnderAtTimer/splashAtTimer are invalid.");
                    if (component.GetInt("plantWidth", 80) <= 0 || component.GetInt("damageRangeFlags", 5) <= 0)
                        errors.Add($"{actor.Id} tangleKelp plantWidth/damageRangeFlags must be positive.");
                    if (component.GetFloat("grabRateFps", 24f) <= 0f || component.GetInt("grabFrames", 5) <= 0)
                        errors.Add($"{actor.Id} tangleKelp grabRateFps/grabFrames must be positive.");
                    foreach (var key in new[] { "grabReanim", "grabAnimation" })
                        if (string.IsNullOrWhiteSpace(component.GetString(key, "")))
                            errors.Add($"{actor.Id} tangleKelp.{key} must not be empty.");
                    foreach (var key in new[] { "splashParticle", "plantingParticle", "deathSplashParticle", "deathParticle" })
                        if (component.GetString(key, "") is { Length: > 0 } tangleParticle && !ParticleCatalog.TryGet(tangleParticle, out _))
                            errors.Add($"{actor.Id} tangleKelp references unknown particle '{tangleParticle}'.");
                    break;
                case "fuseExplosion":
                    if (component.GetInt("fuseTicks", 0) <= 0)
                        errors.Add($"{actor.Id} fuseExplosion needs fuseTicks > 0.");
                    if (component.GetFloat("radiusPixels", 0f) <= 0f)
                        errors.Add($"{actor.Id} fuseExplosion needs radiusPixels > 0.");
                    if (component.GetInt("rowSpan", -1) < 0)
                        errors.Add($"{actor.Id} fuseExplosion needs rowSpan >= 0.");
                    if (component.GetString("detonationParticle", string.Empty) is { Length: > 0 } detonationParticle &&
                        !ParticleCatalog.TryGet(detonationParticle, out _))
                        errors.Add($"{actor.Id} fuseExplosion references unknown particle '{detonationParticle}'.");
                    break;
                case "proximityMine":
                    if (component.GetInt("armTicks", 0) <= 0)
                        errors.Add($"{actor.Id} proximityMine needs armTicks > 0.");
                    break;
                case "meleeConsume":
                    if (component.GetInt("biteTicks", 0) <= 0 || component.GetInt("digestTicks", 0) <= 0)
                        errors.Add($"{actor.Id} meleeConsume needs biteTicks/digestTicks > 0.");
                    break;
                case "newspaper":
                    if (actor.Kind != ActorKind.Zombie || actor.Newspaper is null)
                        errors.Add($"{actor.Id} newspaper component requires a zombie with top-level newspaper block.");
                    break;
                case "dancer":
                    if (actor.Kind != ActorKind.Zombie || actor.Dancer is null)
                        errors.Add($"{actor.Id} dancer component requires a zombie with top-level dancer block.");
                    break;
                case "backupdancer":
                    if (actor.Kind != ActorKind.Zombie || actor.BackupDancer is null)
                        errors.Add($"{actor.Id} backupDancer component requires a zombie with top-level backupDancer block.");
                    break;
                case "graveconsume":
                    if (actor.Kind != ActorKind.Plant)
                        errors.Add($"{actor.Id} graveConsume component is plant-only.");
                    if (component.GetInt("landingTicks", 60) <= 0 || component.GetInt("eatTicks", 400) <= 0)
                        errors.Add($"{actor.Id} graveConsume needs landingTicks/eatTicks > 0.");
                    foreach (var key in new[] { "startParticle", "clearedParticle" })
                        if (component.GetString(key, string.Empty) is { Length: > 0 } particle &&
                            !ParticleCatalog.TryGet(particle, out _))
                            errors.Add($"{actor.Id} graveConsume references unknown particle '{particle}'.");
                    break;
                case "charmonbite":
                    if (actor.Kind != ActorKind.Plant)
                        errors.Add($"{actor.Id} charmOnBite component is plant-only.");
                    if (component.GetString("particle", "mind_control") is { Length: > 0 } charmParticle &&
                        !ParticleCatalog.TryGet(charmParticle, out _))
                        errors.Add($"{actor.Id} charmOnBite references unknown particle '{charmParticle}'.");
                    if (component.GetFloat("charmSpeed", 0.17f) <= 0f)
                        errors.Add($"{actor.Id} charmOnBite.charmSpeed must be > 0.");
                    break;
                case "iceblast":
                    if (actor.Kind != ActorKind.Plant)
                        errors.Add($"{actor.Id} iceBlast component is plant-only.");
                    if (component.GetInt("delayTicks", 100) <= 0)
                        errors.Add($"{actor.Id} iceBlast.delayTicks must be > 0.");
                    if (component.GetInt("chillTicks", 2000) <= 0)
                        errors.Add($"{actor.Id} iceBlast.chillTicks must be > 0.");
                    if (component.GetInt("freezeMinTicks", 400) < 0 ||
                        component.GetInt("freezeMaxTicks", 600) <= component.GetInt("freezeMinTicks", 400) ||
                        component.GetInt("coldFreezeMinTicks", 300) < 0 ||
                        component.GetInt("coldFreezeMaxTicks", 400) <= component.GetInt("coldFreezeMinTicks", 300))
                        errors.Add($"{actor.Id} iceBlast freeze tick ranges must have max > min >= 0.");
                    if (component.GetString("blastParticle", "ice_trap") is { Length: > 0 } iceParticle &&
                        !ParticleCatalog.TryGet(iceParticle, out _))
                        errors.Add($"{actor.Id} iceBlast references unknown particle '{iceParticle}'.");
                    break;
                case "doomblast":
                    if (actor.Kind != ActorKind.Plant)
                        errors.Add($"{actor.Id} doomBlast component is plant-only.");
                    if (component.GetInt("delayTicks", 100) <= 0)
                        errors.Add($"{actor.Id} doomBlast.delayTicks must be > 0.");
                    if (component.GetFloat("radiusPixels", 250f) <= 0f || component.GetInt("rowSpan", 3) < 0)
                        errors.Add($"{actor.Id} doomBlast needs radiusPixels > 0 and rowSpan >= 0.");
                    if (component.GetInt("craterTicks", 18000) <= 0)
                        errors.Add($"{actor.Id} doomBlast.craterTicks must be > 0.");
                    if (component.GetString("detonationParticle", "doom") is { Length: > 0 } doomParticle &&
                        !ParticleCatalog.TryGet(doomParticle, out _))
                        errors.Add($"{actor.Id} doomBlast references unknown particle '{doomParticle}'.");
                    break;
                case "zamboni":
                    if (actor.Kind != ActorKind.Zombie)
                        errors.Add($"{actor.Id} zamboni component is zombie-only.");
                    if (component.GetFloat("speedHigh", 0.25f) <= 0f || component.GetFloat("speedLow", 0.05f) <= 0f)
                        errors.Add($"{actor.Id} zamboni speedHigh/speedLow must be > 0.");
                    break;
                case "bobsled":
                    if (actor.Kind != ActorKind.Zombie)
                        errors.Add($"{actor.Id} bobsled component is zombie-only.");
                    if (component.GetFloat("slideSpeed", 0.6f) <= 0f || component.GetInt("slideTicks", 500) <= 0)
                        errors.Add($"{actor.Id} bobsled slideSpeed/slideTicks must be > 0.");
                    if (component.GetInt("followers", 3) < 0 || component.GetInt("followers", 3) > 3)
                        errors.Add($"{actor.Id} bobsled followers must be 0..3.");
                    break;
            }
        }

        if (actor.HasComponent("shooter") && !seen.Contains("health"))
            errors.Add($"{actor.Id} shooter must also declare health.");
        // r116 3-3: the source mZombieAttackRect may start left of mX (Snorkel -5, 0, 55, 115
        // Zombie.cpp:492); the body rect left stays non-negative.
        // R52: W5 Z_21 BUNGE source mZombieRect=Rect(-20,22,94/width110) (Zombie.cpp 338) and
        // mZombieAttackRect=Rect(0,0,0,0) 339. Its bodyLeft may be negative and attack width zero;
        // all other zombies keep the ordinary positive attack/body-left contract.
        var bungeeMelee = actor.Kind == ActorKind.Zombie && actor.HasComponent("bungee");
        // R152 F-09: source ZOMBIE_BOSS mZombieAttackRect=Rect(0,0,0,0) (Zombie.cpp694-695);
        // bodyLeft700 is intentionally far right in the boss coordinate system. Allow the
        // zero attack width only for this data component, like Bungee's zero attack rect.
        var zeroAttackWidthMelee = bungeeMelee || (actor.Kind == ActorKind.Zombie && actor.HasComponent("boss"));
        if (actor.Kind == ActorKind.Zombie && actor.Melee is { } melee &&
            (melee.Width <= 0f || melee.BodyWidth <= 0f || !float.IsFinite(melee.BodyTop) ||
             !float.IsFinite(melee.BodyLeft) || !float.IsFinite(melee.AttackLeft) || !float.IsFinite(melee.AttackWidth) ||
             (zeroAttackWidthMelee ? melee.AttackWidth < 0f : melee.AttackWidth <= 0f)))
            errors.Add($"{actor.Id} melee rect dimensions must be positive and bodyLeft >= 0 / attackLeft >= -20.");
        if (actor.Kind == ActorKind.Zombie && actor.Melee is { } squashMelee &&
            (!float.IsFinite(squashMelee.SquashOverlapThreshold) || !float.IsFinite(squashMelee.SquashTargetShift)))
            errors.Add($"{actor.Id} melee squashOverlapThreshold/squashTargetShift must be finite.");
        if (actor.HasComponent("rowAreaAttack") && !seen.Contains("health"))
            errors.Add($"{actor.Id} rowAreaAttack must also declare health.");
        if (actor.HasComponent("squash") && !seen.Contains("health"))
            errors.Add($"{actor.Id} squash must also declare health.");
        if (actor.Newspaper is not null && !seen.Contains("newspaper"))
            errors.Add($"{actor.Id} newspaper data requires the newspaper component.");
        if (actor.Dancer is not null && !seen.Contains("dancer"))
            errors.Add($"{actor.Id} dancer data requires the dancer component.");
        if (actor.BackupDancer is not null && !seen.Contains("backupdancer"))
            errors.Add($"{actor.Id} backupDancer data requires the backupDancer component.");
        if (actor.Cactus is not null && !seen.Contains("cactus"))
            errors.Add($"{actor.Id} cactus data requires the cactus component.");
        if (actor.HasComponent("cactus") && !seen.Contains("health"))
            errors.Add($"{actor.Id} cactus must also declare health.");
        if (actor.Blover is not null && !seen.Contains("blover"))
            errors.Add($"{actor.Id} blover data requires the blover component.");
        if (actor.HasComponent("blover") && !seen.Contains("health"))
            errors.Add($"{actor.Id} blover must also declare health.");
        if (actor.Blover is { } blover)
        {
            if (actor.Kind != ActorKind.Plant)
                errors.Add($"{actor.Id} blover data is plant-only.");
            if (blover.CountdownTicks <= 0 || blover.DisappearTicks < 0 ||
                blover.BlowRateFps <= 0f || blover.OffBoardIdleRateFps <= 0f ||
                blover.FogCountdownTicks <= 0 || blover.BlowStepX <= 0f || blover.BlowExitX <= 0f)
                errors.Add($"{actor.Id} blover countdown/rate/fog/blow parameters are invalid.");
            if (string.IsNullOrWhiteSpace(blover.BlowAnimation) || string.IsNullOrWhiteSpace(blover.LoopAnimation) ||
                string.IsNullOrWhiteSpace(blover.IdleAnimation) || string.IsNullOrWhiteSpace(blover.SoundCue))
                errors.Add($"{actor.Id} blover animation names/sound cue must not be empty.");
            if (actor.AttackInterval != 0 || actor.Damage != 0 || actor.Projectile is not ("" or "NONE"))
                errors.Add($"{actor.Id} blover has no ordinary attack (attackInterval 0, damage 0, projectile NONE).");
        }
        if (actor.CoffeeBean is not null && !seen.Contains("coffeebean"))
            errors.Add($"{actor.Id} coffeeBean data requires the coffeeBean component.");
        if (actor.HasComponent("coffeeBean") && !seen.Contains("health"))
            errors.Add($"{actor.Id} coffeeBean must also declare health.");
        if (actor.CoffeeBean is { } coffee)
        {
            if (actor.Kind != ActorKind.Plant)
                errors.Add($"{actor.Id} coffeeBean data is plant-only.");
            if (coffee.CountdownTicks <= 0 || coffee.CrumbleTicks <= 0 || coffee.CrumbleRateFps <= 0f ||
                coffee.WakeUpCounter <= 0 || coffee.CrumbleBlendTicks < 0)
                errors.Add($"{actor.Id} coffeeBean countdown/crumble/wake parameters are invalid.");
            if (string.IsNullOrWhiteSpace(coffee.IdleAnimation) || string.IsNullOrWhiteSpace(coffee.CrumbleAnimation) ||
                string.IsNullOrWhiteSpace(coffee.SoundCue) || string.IsNullOrWhiteSpace(coffee.WakeSoundCue))
                errors.Add($"{actor.Id} coffeeBean animation names/sound cues must not be empty.");
            if (actor.AttackInterval != 0 || actor.Damage != 0 || actor.Projectile is not ("" or "NONE"))
                errors.Add($"{actor.Id} coffeeBean has no ordinary attack (attackInterval 0, damage 0, projectile NONE).");
        }
        if (actor.Balloon is not null && !seen.Contains("balloon"))
            errors.Add($"{actor.Id} balloon data requires the balloon component.");
        if (actor.HasComponent("balloon") && !seen.Contains("health"))
            errors.Add($"{actor.Id} balloon must also declare health.");
        if (actor.HasComponent("balloon") && !seen.Contains("walker"))
            errors.Add($"{actor.Id} balloon must also declare walker.");
        if (actor.Pumpkin is not null && !seen.Contains("pumpkin"))
            errors.Add($"{actor.Id} pumpkin data requires the pumpkin component.");
        if (actor.HasComponent("pumpkin") && !seen.Contains("health"))
            errors.Add($"{actor.Id} pumpkin must also declare health.");
        if (actor.Pumpkin is { } pumpkin)
        {
            if (actor.Kind != ActorKind.Plant)
                errors.Add($"{actor.Id} pumpkin data is plant-only.");
            if (string.IsNullOrWhiteSpace(pumpkin.BackTrack) || string.IsNullOrWhiteSpace(pumpkin.FrontTrack))
                errors.Add($"{actor.Id} pumpkin backTrack/frontTrack must not be empty.");
            if (pumpkin.RenderOrder < 0 || pumpkin.RenderOrder > 4)
                errors.Add($"{actor.Id} pumpkin renderOrder must be a PLANT_ORDER enum value (0..4).");
            if (pumpkin.BackRenderGroup < 0)
                errors.Add($"{actor.Id} pumpkin backRenderGroup must be >= 0.");
        }
        if (actor.PlantRect is { } plantRect)
        {
            if (actor.Kind != ActorKind.Plant)
                errors.Add($"{actor.Id} plantRect is plant-only.");
            if (!float.IsFinite(plantRect.Left) || !float.IsFinite(plantRect.Width) ||
                !float.IsFinite(plantRect.Height) || plantRect.Width <= 0f || plantRect.Height <= 0f)
                errors.Add($"{actor.Id} plantRect left/width/height are invalid.");
        }
        if (actor.Balloon is { } balloon)
        {
            if (actor.Kind != ActorKind.Zombie)
                errors.Add($"{actor.Id} balloon data is zombie-only.");
            if (!float.IsFinite(balloon.RowYOffset) || balloon.FlyingHealth <= 0 || balloon.PopFrames <= 0 || balloon.PopRateFps <= 0f ||
                balloon.PopBlendTicks < 0 || balloon.PopTicks <= 0 || balloon.BurnTicks <= 0 ||
                balloon.Altitude < 0f || balloon.PropellerRateFps <= 0f || balloon.OffBoardRateMin <= 0f ||
                balloon.OffBoardRateMax < balloon.OffBoardRateMin || balloon.BlowStepX <= 0f || balloon.BlowExitX <= 0f)
                errors.Add($"{actor.Id} balloon altitude/flyingHealth/pop/burn/propeller parameters are invalid.");
            if (string.IsNullOrWhiteSpace(balloon.IdleAnimation) || string.IsNullOrWhiteSpace(balloon.PopAnimation) ||
                string.IsNullOrWhiteSpace(balloon.PropellerTrack) || string.IsNullOrWhiteSpace(balloon.PropellerAttachTrack) ||
                string.IsNullOrWhiteSpace(balloon.PopCue))
                errors.Add($"{actor.Id} balloon animation/propeller names/cue must not be empty.");
            if (actor.Reanim is null || actor.Walk is null)
                errors.Add($"{actor.Id} balloon requires reanim + walk definitions.");
        }
    }

    /// <summary>Data contract of the generic night-zombie phase components.</summary>
    private static void ValidateNightZombie(ActorDefinition actor, List<string> errors)
    {
        if (actor.Newspaper is { } newspaper)
        {
            if (actor.Kind != ActorKind.Zombie)
                errors.Add($"{actor.Id} newspaper data is zombie-only.");
            if (!float.IsFinite(newspaper.MadSpeedMin) || !float.IsFinite(newspaper.MadSpeedMax) ||
                newspaper.MadSpeedMin <= 0f || newspaper.MadSpeedMax < newspaper.MadSpeedMin)
                errors.Add($"{actor.Id} newspaper madSpeedMin/Max is invalid.");
            if (newspaper.GaspFrameCount <= 0 || !float.IsFinite(newspaper.GaspRateFps) || newspaper.GaspRateFps <= 0f)
                errors.Add($"{actor.Id} newspaper gasp frameCount/rateFps must be > 0.");
            if (newspaper.GaspBlendTicks < 0 || newspaper.RarrghMaxOnScreen < 0)
                errors.Add($"{actor.Id} newspaper gaspBlendTicks/rarrghMaxOnScreen must be >= 0.");
            if (string.IsNullOrWhiteSpace(newspaper.GaspAnimation))
                errors.Add($"{actor.Id} newspaper gaspAnimation must not be empty.");
            if (newspaper.MadHeadImageSymbol.Length > 0 && newspaper.MadHeadImageFile.Length == 0)
                errors.Add($"{actor.Id} newspaper madHeadImageFile is required with madHeadImageSymbol.");
        }

        if (actor.Dancer is { } dancer)
        {
            if (actor.Kind != ActorKind.Zombie)
                errors.Add($"{actor.Id} dancer data is zombie-only.");
            if (dancer.DelayMinTicks < 0 || dancer.DelayJitterTicks < 0 || dancer.HoldTicks < 0 || dancer.RetryTicks <= 0)
                errors.Add($"{actor.Id} dancer delays/hold/retry values are invalid.");
            if (dancer.IntroWalk is not { } intro || intro.FrameCount < 2 || intro.GroundX.Count != intro.FrameCount ||
                intro.Scale <= 0f || intro.PixelsPerUnit <= 0f || MathF.Abs(intro.PixelsPerUnit - intro.Scale) > 0.0001f ||
                intro.Distance <= 0f || intro.FixedRateFps <= 0f)
                errors.Add($"{actor.Id} dancer.introWalk must declare frameCount ground samples, positive distance/scale/fixedRateFps.");
            if (dancer.SnapFrameCount <= 0 || dancer.SnapRateFps <= 0f || dancer.SnapBlendTicks < 0)
                errors.Add($"{actor.Id} dancer snap frame/rate/blend is invalid.");
            if (dancer.MoveSpeed <= 0f || dancer.DanceFrameTicks <= 0 || dancer.DanceFrameCount <= 1 ||
                dancer.DanceWalkLastFrame < 0 || dancer.DanceWalkLastFrame >= dancer.DanceFrameCount)
                errors.Add($"{actor.Id} dancer moveSpeed/dance rhythm is invalid.");
            if (dancer.RaiseRateFps <= 0f || string.IsNullOrWhiteSpace(dancer.RaiseAnimation))
                errors.Add($"{actor.Id} dancer raise animation/rate is invalid.");
            if (string.IsNullOrWhiteSpace(dancer.SummonActorId))
                errors.Add($"{actor.Id} dancer.summonActorId must not be empty.");
            if (dancer.FollowerSlots.Count == 0)
                errors.Add($"{actor.Id} dancer.followerSlots must declare at least one slot.");
            var slots = new HashSet<int>();
            foreach (var slot in dancer.FollowerSlots)
            {
                if (slot is null || slot.Slot < 0 || !slots.Add(slot.Slot))
                    errors.Add($"{actor.Id} dancer.followerSlots slot ids must be non-negative and unique.");
                else if (!float.IsFinite(slot.XOffset))
                    errors.Add($"{actor.Id} dancer.followerSlots xOffset must be finite.");
            }
        }

        if (actor.BackupDancer is { } backup)
        {
            if (actor.Kind != ActorKind.Zombie)
                errors.Add($"{actor.Id} backupDancer data is zombie-only.");
            if (backup.RiseTicks <= 0 || !float.IsFinite(backup.RiseStartAltitude) || backup.MoveSpeed <= 0f ||
                backup.DanceFrameTicks <= 0 || backup.DanceFrameCount <= 1 || backup.DanceWalkLastFrame < 0 ||
                backup.DanceWalkLastFrame >= backup.DanceFrameCount || backup.RaiseRateFps <= 0f ||
                string.IsNullOrWhiteSpace(backup.RaiseAnimation))
                errors.Add($"{actor.Id} backupDancer rise/dance parameters are invalid.");
        }
    }

    private static void ValidateAnimation(ActorDefinition actor, List<string> errors)
    {
        if (actor.Shoot is { } shoot)
        {
            if (shoot.Layer is not ("head" or "body" or "multiHead"))
                errors.Add($"{actor.Id} shoot.layer must be 'head', 'body' or 'multiHead'.");
            if (shoot.Layer == "multiHead")
            {
                // r116 3-3 Threepeater: all three head clips live in reanim.attachmentLayers
                // (anim_head_idleN / anim_shootingN attached to anim_headN).
                if (actor.Reanim is null || actor.Reanim.AttachmentLayers.Count == 0)
                    errors.Add($"{actor.Id} shoot.layer multiHead requires reanim.attachmentLayers.");
                else
                    foreach (var layer in actor.Reanim.AttachmentLayers)
                    {
                        if (string.IsNullOrWhiteSpace(layer.AttachTrack) || string.IsNullOrWhiteSpace(layer.IdleAnimation) ||
                            string.IsNullOrWhiteSpace(layer.ShootAnimation))
                            errors.Add($"{actor.Id} reanim.attachmentLayers entries need attachTrack/idleAnimation/shootAnimation.");
                    }
            }
            if (shoot.Rate <= 0f)
                errors.Add($"{actor.Id} shoot.rate must be > 0.");
            if (shoot.Counter <= 1)
                errors.Add($"{actor.Id} shoot.counter must be > 1 (Fire happens at counter==1).");
            if (shoot.FrameCount <= 0 || shoot.EndFrame < shoot.StartFrame)
                errors.Add($"{actor.Id} shoot frame range is invalid.");
            if (shoot.FireFrame > shoot.FrameCount + 0.001f)
                errors.Add($"{actor.Id} shoot FireFrame {shoot.FireFrame:F2} exceeds frameCount {shoot.FrameCount}.");
        }
        else if (actor.HasComponent("shooter") || actor.HasComponent("rowAreaAttack"))
        {
            errors.Add($"{actor.Id} shooter/rowAreaAttack must declare shoot animation/counter (no fixed-tick fallback).");
        }

        if (actor.Cactus is { } cactus)
        {
            // r144 Cactus high-posture shot (Plant.cpp 771-775) uses the same ShootDefinition
            // contract as actor.Shoot, with the HIGH branch's own clip/counter/origin.
            var high = cactus.HighShoot;
            if (high is null)
                errors.Add($"{actor.Id} cactus.highShoot is required.");
            else
            {
                if (high.Layer != "body")
                    errors.Add($"{actor.Id} cactus.highShoot.layer must be 'body'.");
                if (high.Rate <= 0f)
                    errors.Add($"{actor.Id} cactus.highShoot.rate must be > 0.");
                if (high.Counter <= 1)
                    errors.Add($"{actor.Id} cactus.highShoot.counter must be > 1 (Fire happens at counter==1).");
                if (high.FrameCount <= 0 || high.EndFrame < high.StartFrame)
                    errors.Add($"{actor.Id} cactus.highShoot frame range is invalid.");
                if (high.FireFrame > high.FrameCount + 0.001f)
                    errors.Add($"{actor.Id} cactus.highShoot FireFrame {high.FireFrame:F2} exceeds frameCount {high.FrameCount}.");
                if (high.OriginX is null || high.OriginY is null)
                    errors.Add($"{actor.Id} cactus.highShoot requires fixed originX/originY (Plant.cpp 4639-4640).");
            }
            if (actor.Shoot is { Layer: not "body" })
                errors.Add($"{actor.Id} cactus.Shoot.layer must be 'body' (low posture body anim_shooting).");
            if (cactus.LowDamageRangeFlags <= 0 || cactus.HighDamageRangeFlags <= 0 ||
                cactus.LowDamageRangeFlags == cactus.HighDamageRangeFlags)
                errors.Add($"{actor.Id} cactus damage range flags must be positive and distinct (1 ground low / 2 flying high).");
            if (string.IsNullOrWhiteSpace(cactus.RiseAnimation) || string.IsNullOrWhiteSpace(cactus.HighIdleAnimation) ||
                string.IsNullOrWhiteSpace(cactus.LowerAnimation) || string.IsNullOrWhiteSpace(cactus.LowIdleAnimation))
                errors.Add($"{actor.Id} cactus rise/high-idle/lower/low-idle animation names must not be empty.");
            if (cactus.RiseFrames <= 0 || cactus.HighIdleFrames <= 0 || cactus.LowerFrames <= 0 ||
                cactus.TransitionRateFps <= 0f || cactus.BlendTicks < 0 || cactus.LaunchResetJitter <= 0 ||
                !float.IsFinite(cactus.AttackOffsetX) || !float.IsFinite(cactus.AttackWidth) || cactus.AttackWidth <= 0f)
                errors.Add($"{actor.Id} cactus transition frames/rate/blend/attack rect values are invalid.");
        }

        if (actor.Idle is { } idle)
        {
            if (string.IsNullOrWhiteSpace(idle.Animation))
                errors.Add($"{actor.Id} idle.animation must not be empty.");
            if (idle.AnimationRateMin <= 0f || idle.AnimationRateMax < idle.AnimationRateMin)
                errors.Add($"{actor.Id} idle animation rate range is invalid.");
            if (!string.IsNullOrWhiteSpace(idle.VariantAnimation) &&
                (idle.VariantRateMin <= 0f || idle.VariantRateMax < idle.VariantRateMin))
                errors.Add($"{actor.Id} idle variant rate range is invalid.");
            if (idle.StartTimeMax is <= 0f or > 1f)
                errors.Add($"{actor.Id} idle.startTimeMax must be in (0,1].");
        }

        if (actor.Walk is { } walk)
        {
            if (walk.FrameCount < 2 || walk.GroundX.Count != walk.FrameCount)
                errors.Add($"{actor.Id} walk.groundX must contain exactly frameCount samples.");
            if (walk.Distance <= 0f || walk.Scale <= 0f)
                errors.Add($"{actor.Id} walk.distance/scale must be > 0.");
            // Original UpdateWalking (0x52AA40 -> GetTrackVelocity 0x4738D0) multiplies the
            // track delta by 0.01*mAnimRate*mScaleZombie. mAnimRate already contains /scale
            // in UpdateAnimSpeed (0x52F050), so the data conversion must equal walk.scale
            // (1.0 for every board-space reanim; the old 100/47 placeholder doubled motion).
            if (float.IsNaN(walk.PixelsPerUnit) || float.IsInfinity(walk.PixelsPerUnit) || walk.PixelsPerUnit <= 0f)
                errors.Add($"{actor.Id} walk.pixelsPerUnit must be a positive finite number.");
            else if (MathF.Abs(walk.PixelsPerUnit - walk.Scale) > 0.0001f)
                errors.Add($"{actor.Id} walk.pixelsPerUnit ({walk.PixelsPerUnit}) must equal walk.scale ({walk.Scale}); reanim units are board pixels and 47 is rate scaling, not a unit conversion.");
            if (walk.AlternativeGroundX.Count > 0 && walk.AlternativeGroundX.Count != walk.FrameCount)
                errors.Add($"{actor.Id} walk.alternativeGroundX must contain exactly frameCount samples when present.");
            // StartWalkAnim chooses anim_walk2 ~50% (and again after a meal). UpdateAnimSpeed
            // and UpdateWalking both read the playing clip's own _ground, so a declared
            // alternativeAnimation without its own samples would silently reuse groundX and
            // desynchronise the planted foot. Fail fast instead of falling back.
            if (!string.IsNullOrWhiteSpace(walk.AlternativeAnimation) &&
                walk.AlternativeGroundX.Count != walk.FrameCount)
                errors.Add($"{actor.Id} walk.alternativeAnimation '{walk.AlternativeAnimation}' requires alternativeGroundX with exactly frameCount samples.");
            if (walk.ForceAlternative &&
                (string.IsNullOrWhiteSpace(walk.AlternativeAnimation) || walk.AlternativeGroundX.Count != walk.FrameCount))
                errors.Add($"{actor.Id} walk.forceAlternative requires alternativeAnimation and alternativeGroundX.");
            if (walk.EndFrame - walk.StartFrame + 1 != walk.FrameCount)
                errors.Add($"{actor.Id} walk start/end/frameCount are inconsistent.");
            if (walk.PlantedRanges.Any(r => r.StartFrame < walk.StartFrame || r.EndFrame > walk.EndFrame || r.EndFrame < r.StartFrame))
                errors.Add($"{actor.Id} walk planted range is outside the animation.");
        }

        if (actor.Vault is { } vault)
        {
            if (actor.Kind != ActorKind.Zombie)
                errors.Add($"{actor.Id} vault is zombie-only.");
            if (string.IsNullOrWhiteSpace(vault.JumpAnimation) || vault.JumpFrameCount < 2)
                errors.Add($"{actor.Id} vault.jumpAnimation requires a clip with at least 2 frames.");
            if (!float.IsFinite(vault.JumpRateFps) || vault.JumpRateFps <= 0f)
                errors.Add($"{actor.Id} vault.jumpRateFps must be > 0.");
            if (!float.IsFinite(vault.JumpDistanceOffsetX) || !float.IsFinite(vault.LandShiftX))
                errors.Add($"{actor.Id} vault jump/land offsets must be finite.");
            if (vault.PostVaultSpeedMin <= 0f || vault.PostVaultSpeedMax < vault.PostVaultSpeedMin)
                errors.Add($"{actor.Id} vault postVaultSpeedMin/Max is invalid.");
            if (!float.IsFinite(vault.SpawnSpeedMin) || !float.IsFinite(vault.SpawnSpeedMax) ||
                vault.SpawnSpeedMin <= 0f || vault.SpawnSpeedMax < vault.SpawnSpeedMin)
                errors.Add($"{actor.Id} vault spawnSpeedMin/Max is invalid.");
            if (vault.EnterPreVaultOnSpawn && !actor.HasComponent("walker"))
                errors.Add($"{actor.Id} vault enterPreVaultOnSpawn requires a walker component.");
            if (vault.PostVaultWalk is not { } post)
                errors.Add($"{actor.Id} vault requires postVaultWalk (the StartWalkAnim(0) gait after landing).");
            else
            {
                if (post.FrameCount < 2 || post.GroundX.Count != post.FrameCount)
                    errors.Add($"{actor.Id} vault.postVaultWalk.groundX must contain exactly frameCount samples.");
                if (post.Distance <= 0f || post.Scale <= 0f)
                    errors.Add($"{actor.Id} vault.postVaultWalk.distance/scale must be > 0.");
                if (float.IsNaN(post.PixelsPerUnit) || float.IsInfinity(post.PixelsPerUnit) || post.PixelsPerUnit <= 0f ||
                    MathF.Abs(post.PixelsPerUnit - post.Scale) > 0.0001f)
                    errors.Add($"{actor.Id} vault.postVaultWalk.pixelsPerUnit must equal its scale (positive finite).");
                if (post.AlternativeGroundX.Count > 0 && post.AlternativeGroundX.Count != post.FrameCount)
                    errors.Add($"{actor.Id} vault.postVaultWalk.alternativeGroundX must contain exactly frameCount samples when present.");
                if (!string.IsNullOrWhiteSpace(post.AlternativeAnimation) && post.AlternativeGroundX.Count != post.FrameCount)
                    errors.Add($"{actor.Id} vault.postVaultWalk.alternativeAnimation requires its own alternativeGroundX samples.");
                if (post.EndFrame - post.StartFrame + 1 != post.FrameCount)
                    errors.Add($"{actor.Id} vault.postVaultWalk start/end/frameCount are inconsistent.");
            }
            if (vault.TimedCues is { Count: > 0 } timedCues)
            {
                var previousTime = 0f;
                foreach (var timedCue in timedCues)
                {
                    if (timedCue is null)
                    {
                        errors.Add($"{actor.Id} vault.timedCues entries must not be null.");
                        continue;
                    }
                    if (!float.IsFinite(timedCue.Time) || timedCue.Time <= 0f || timedCue.Time >= 1f)
                        errors.Add($"{actor.Id} vault.timedCues time must be in (0,1); got {timedCue.Time}.");
                    if (timedCue.Time <= previousTime)
                        errors.Add($"{actor.Id} vault.timedCues must be sorted by strictly increasing time.");
                    if (string.IsNullOrWhiteSpace(timedCue.Cue))
                        errors.Add($"{actor.Id} vault.timedCues requires a non-empty cue name.");
                    previousTime = timedCue.Time;
                }
            }
        }

        if (actor.MowerSquash is { } mower)
        {
            if (actor.Kind != ActorKind.Zombie)
                errors.Add($"{actor.Id} mowerSquash is zombie-only.");
            if (mower.RateFps <= 0f)
                errors.Add($"{actor.Id} mowerSquash.rateFps must be > 0.");
            if (mower.DurationTicks <= 0)
                errors.Add($"{actor.Id} mowerSquash.durationTicks must be > 0.");
            if (mower.Frames.Count < 2)
                errors.Add($"{actor.Id} mowerSquash needs the full LawnMoweredZombie locator track.");
            foreach (var frame in mower.Frames)
            {
                if (!float.IsFinite(frame.X) || !float.IsFinite(frame.Y) ||
                    !float.IsFinite(frame.Kx) || !float.IsFinite(frame.Ky) ||
                    !float.IsFinite(frame.Sx) || !float.IsFinite(frame.Sy) ||
                    frame.Sx <= 0f || frame.Sy <= 0f)
                    errors.Add($"{actor.Id} mowerSquash has a non-finite/negative-scale frame.");
            }
        }
    }

    private static void ValidateAppearance(ActorDefinition actor, List<string> errors)
    {
        var appearance = actor.Appearance;
        if (appearance is null)
            return;

        if (appearance.VariantChance is not (0f or 0.2f))
            errors.Add($"{actor.Id} variantChance must be 0 or 0.2 (original !Rand(5)); got {appearance.VariantChance}.");
        if (appearance.VariantTracks.Any(t => string.Equals(t, "anim_hair", StringComparison.OrdinalIgnoreCase)))
            errors.Add($"{actor.Id} must not randomize anim_hair: no original evidence for random hair.");
        if (appearance.VariantTracks.Any(t => string.Equals(t, "Zombie_mustache", StringComparison.OrdinalIgnoreCase)))
            errors.Add($"{actor.Id} must not randomize Zombie_mustache.");
        if (appearance.VariantChance > 0f && actor.Kind != ActorKind.Zombie)
            errors.Add($"{actor.Id} random appearance is zombie-only.");
    }

    /// <summary>
    /// r44 / R43A-01: data contract of the Zombie::Initialize placement branch
    /// (spawnX / spawnXRandomRange / forceNoVariant, local 0x522cb4..0x522d0f). Only a
    /// zombie whose data also opts into vault.enterPreVaultOnSpawn (and owns a walker) may
    /// declare it; the generic Initialize placement fields apply to every zombie.
    /// </summary>
    private static void ValidateSpawnBranch(ActorDefinition actor, List<string> errors)
    {
        if (!float.IsFinite(actor.InitializeSpawnX) || !float.IsFinite(actor.FlagWaveSpawnXBonus))
            errors.Add($"{actor.Id} initializeSpawnX / flagWaveSpawnXBonus must be finite.");
        if (actor.InitializeSpawnXRandomRange <= 0)
            errors.Add($"{actor.Id} initializeSpawnXRandomRange must be > 0.");

        var declaresBranch = actor.SpawnX is not null || actor.SpawnXRandomRange != 0 || actor.ForceNoVariant;
        if (!declaresBranch)
            return;
        if (actor.Kind != ActorKind.Zombie)
            errors.Add($"{actor.Id} spawnX / spawnXRandomRange / forceNoVariant are zombie-only (Zombie::Initialize branch).");
        if (actor.SpawnX is not { } spawnX || !float.IsFinite(spawnX))
            errors.Add($"{actor.Id} spawnX is required when the Initialize spawn branch is declared.");
        if (actor.SpawnXRandomRange <= 0)
            errors.Add($"{actor.Id} spawnXRandomRange must be > 0 when spawnX is declared.");
        if (actor.Vault is not { EnterPreVaultOnSpawn: true })
            errors.Add($"{actor.Id} spawnX branch requires vault.enterPreVaultOnSpawn (original pole-vaulter Initialize branch).");
        if (!actor.HasComponent("walker"))
            errors.Add($"{actor.Id} spawnX branch requires a walker component.");
    }

    private static void ValidateIndexCoverage(
        IReadOnlyList<ActorDefinition> actors,
        string label,
        List<string> errors)
    {
        var seen = new HashSet<int>();
        var count = actors.Count;
        foreach (var actor in actors)
        {
            if (actor.LegacyIndex < 0 || actor.LegacyIndex >= count)
                errors.Add($"{actor.Id} legacyIndex {actor.LegacyIndex} is outside 0..{count - 1}.");
            else if (!seen.Add(actor.LegacyIndex))
                errors.Add($"{actor.Id} duplicate legacy {label} index {actor.LegacyIndex}.");
        }

        if (seen.Count != count)
            errors.Add($"expected {count} unique legacy {label} indices for {count} {label} definitions, got {seen.Count}.");
    }
}
