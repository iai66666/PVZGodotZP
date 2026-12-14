using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace PVZGodotZP.Actors;

public enum ActorKind
{
    Plant,
    Zombie,
}

public enum ActorImplementationStatus
{
    /// <summary>Stats + components + visual are backed by original evidence and implemented.</summary>
    Implemented,

    /// <summary>Stats are data-only; visual/behavior evidence is still TODO. The runtime must not invent one.</summary>
    DataOnly,
}

public enum ActorPhase
{
    Idle,
    Walking,
    Attacking,
    Vaulting,
    Dying,
    Dead,
}

public enum DamageKind
{
    Normal,
    Chill,
    Explosion,
    Chomp,
}

public sealed class ActorsFile
{
    public int SchemaVersion { get; set; }
    public string VersionProfile { get; set; } = string.Empty;
    public string Source { get; set; } = string.Empty;
    public List<ProjectileDefinition> Projectiles { get; set; } = new();
    public List<ActorDefinition> Plants { get; set; } = new();
    public List<ActorDefinition> Zombies { get; set; } = new();
}

/// <summary>
/// One data-driven actor. The JSON file is the single source of truth for stats and
/// visual wiring; Godot classes only interpret it. See docs/ACTOR_RUNTIME.md.
/// </summary>
public sealed class ActorDefinition
{
    /// <summary>Unified id: P_01..P_49 for plants, Z_01..Z_33 for zombies.</summary>
    [JsonPropertyName("actorId")]
    public string Id { get; set; } = string.Empty;

    public ActorKind Kind { get; set; }

    /// <summary>Legacy SEED/ZOMBIE id from plants.json/zombies.json (migration alias).</summary>
    public string LegacyId { get; set; } = string.Empty;

    /// <summary>Legacy SeedType index (plants) or ZombieType index (zombies).</summary>
    public int LegacyIndex { get; set; }

    public string DisplayNameKey { get; set; } = string.Empty;

    public int Health { get; set; }
    public int Damage { get; set; }

    /// <summary>Nominal movement speed in board pixels per 100 Hz tick.</summary>
    public float Speed { get; set; }

    /// <summary>Optional PickRandomSpeed range (original Board::PickRandomSpeed).</summary>
    public float SpeedMin { get; set; }
    public float SpeedMax { get; set; }

    /// <summary>Shoot/eat/produce interval in 100 Hz ticks.</summary>
    public int AttackInterval { get; set; }

    /// <summary>Projectile id or NONE. Plants with NONE do not get a ShooterComponent.</summary>
    public string Projectile { get; set; } = "NONE";

    public MuzzleDefinition? Muzzle { get; set; }
    public ReanimVisualDefinition? Reanim { get; set; }
    public AttachmentDefinition? Attachment { get; set; }
    public AppearanceDefinition? Appearance { get; set; }

    public List<ComponentDefinition> Components { get; set; } = new();

    public ActorImplementationStatus Status { get; set; } = ActorImplementationStatus.DataOnly;

    /// <summary>Evidence pointer, e.g. ">0x524A70 PickRandomSpeed; plants.json".</summary>
    public string Evidence { get; set; } = string.Empty;

    [JsonIgnore]
    public ActorId Key => ActorId.Parse(Id);

    public ComponentDefinition? FindComponent(string type) =>
        Components.Find(c => string.Equals(c.Type, type, StringComparison.OrdinalIgnoreCase));

    public bool HasComponent(string type) => FindComponent(type) is not null;
}

public sealed class MuzzleDefinition
{
    /// <summary>"head" or "body". Head uses the head layer's overlay transform (the real animated track).</summary>
    public string Follow { get; set; } = "head";

    /// <summary>Reanim track name, e.g. idle_mouth / SnowPea_mouth / PuffShroom_head.</summary>
    public string Track { get; set; } = string.Empty;

    /// <summary>Offset in the track's source-image pixels (applied through the track matrix).</summary>
    public float OffsetX { get; set; }
    public float OffsetY { get; set; }

    /// <summary>Fallback local point when no visual layer is bound (headless simulation).</summary>
    public float FallbackX { get; set; } = 40f;
    public float FallbackY { get; set; } = -5f;

    public string Evidence { get; set; } = string.Empty;
}

public sealed class ReanimVisualDefinition
{
    public string Body { get; set; } = string.Empty;

    /// <summary>Empty means the head layer uses the same definition as the body.</summary>
    public string Head { get; set; } = string.Empty;

    public string BodyIdle { get; set; } = "anim_idle";
    public string HeadIdle { get; set; } = "anim_head_idle";
    public string Shoot { get; set; } = "anim_shooting";
    public string Walk { get; set; } = "anim_walk";
    public string Eat { get; set; } = "anim_eat";
    public string Death { get; set; } = "anim_death";

    public float ScaleX { get; set; } = 1f;
    public float ScaleY { get; set; } = 1f;
    public float OffsetX { get; set; }
    public float OffsetY { get; set; }

    public List<string> HiddenTracks { get; set; } = new();
    public List<string> VisibleTracks { get; set; } = new();

    /// <summary>Newspaper-only: hide/show Zombie_paper_paper and switch to the no-paper set.</summary>
    public string? PaperTrack { get; set; }
    public string? PaperGasp { get; set; }
    public string? PaperWalkNoPaper { get; set; }
    public string? PaperEatNoPaper { get; set; }

    public CompanionVisualDefinition? Companion { get; set; }
}

public sealed class CompanionVisualDefinition
{
    public string Reanim { get; set; } = string.Empty;
    public string Animation { get; set; } = string.Empty;
    public string AttachTrack { get; set; } = string.Empty;
    public bool Behind { get; set; } = true;
}

public sealed class AttachmentDefinition
{
    /// <summary>"head" for two-layer plants.</summary>
    public string Target { get; set; } = "head";

    /// <summary>Body track that carries the head, e.g. anim_stem (original GetPeaHeadOffset).</summary>
    public string Track { get; set; } = "anim_stem";

    public string Evidence { get; set; } = string.Empty;
}

public sealed class AppearanceDefinition
{
    /// <summary>Only 0 or 0.2 are accepted: original Board::AddZombieInRow uses !Rand(5).</summary>
    public float VariantChance { get; set; }

    /// <summary>Tracks revealed by the variant roll. The only original variant is anim_tongue.</summary>
    public List<string> VariantTracks { get; set; } = new();

    /// <summary>Tracks that can never be shown (mustache cheat is out of scope).</summary>
    public List<string> ForcedHiddenTracks { get; set; } = new();

    public string Evidence { get; set; } = string.Empty;
}

public sealed class ComponentDefinition
{
    public string Type { get; set; } = string.Empty;

    [JsonPropertyName("params")]
    public Dictionary<string, JsonElement> Parameters { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    public bool TryGet(string name, out JsonElement value) =>
        Parameters.TryGetValue(name, out value);

    public int GetInt(string name, int fallback) =>
        TryGet(name, out var value) && value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out var n) ? n : fallback;

    public float GetFloat(string name, float fallback) =>
        TryGet(name, out var value) && value.ValueKind == JsonValueKind.Number && value.TryGetSingle(out var n) ? n : fallback;

    public bool GetBool(string name, bool fallback) =>
        TryGet(name, out var value) && value.ValueKind is JsonValueKind.True or JsonValueKind.False ? value.GetBoolean() : fallback;

    public string GetString(string name, string fallback) =>
        TryGet(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() ?? fallback : fallback;
}

public sealed class ProjectileDefinition
{
    public string Id { get; set; } = string.Empty;
    public int Damage { get; set; }
    public float Speed { get; set; } = 3.33f;
    public float HitRadius { get; set; } = 30f;
    public float MaxX { get; set; } = 900f;

    /// <summary>Snow pea: original ChilledTicks=1000, speed x0.4.</summary>
    public int ChillTicks { get; set; }
    public float ChillSpeedFactor { get; set; } = 1f;
    public int SplashDamage { get; set; }
    public float SplashRadiusX { get; set; }
    public float SplashRadiusY { get; set; }

    public string Image { get; set; } = string.Empty;
    public string Tint { get; set; } = "#FFFFFFFF";
    public string Reanim { get; set; } = string.Empty;
    public string Animation { get; set; } = string.Empty;
    public string Evidence { get; set; } = string.Empty;
}