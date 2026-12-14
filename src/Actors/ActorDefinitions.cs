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
    /// <summary>Shooting animation/counter contract (original Plant::FindTargetAndFire / UpdateShooting).</summary>
    public ShootDefinition? Shoot { get; set; }
    /// <summary>Zombie _ground gait contract (original UpdateAnimSpeed / UpdateWalking).</summary>
    public WalkDefinition? Walk { get; set; }
    /// <summary>Off-board/AI-disabled idle variants (original Zombie::LoadReanim).</summary>
    public IdleDefinition? Idle { get; set; }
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

/// <summary>
/// Original shooting contract. P_01: head anim_shooting, mAnimRate=35, mShootingCounter=35,
/// UpdateShooting fires when counter reaches 1 (34 ticks after start). The bullet uses the
/// muzzle sampled at that animation frame, not the launcher tick that started the animation.
/// </summary>
public sealed class ShootDefinition
{
    /// <summary>"head" (Pea/SnowPea/Repeater) or "body" (Puff-shroom).</summary>
    public string Layer { get; set; } = "head";

    public string Animation { get; set; } = "anim_shooting";
    public int StartFrame { get; set; }
    public int EndFrame { get; set; }
    public int FrameCount { get; set; }

    /// <summary>Reanim playback rate in frames/second (Plant::FindTargetAndFire mAnimRate).</summary>
    public float Rate { get; set; } = 35f;

    /// <summary>Original mShootingCounter at FindTargetAndFire.</summary>
    public int Counter { get; set; } = 35;

    /// <summary>Optional second launch delay from the same launch counter (Repeater source: 150-25=125).</summary>
    public int SecondaryStartDelayTicks { get; set; }

    /// <summary>Fire when the 100 Hz counter reaches 1; equals Counter-1 elapsed ticks.</summary>
    [JsonIgnore]
    public int FireTick => Math.Max(0, Counter - 1);

    /// <summary>Animation-local frame at FireTick; equality is the visual acceptance point.</summary>
    [JsonIgnore]
    public float FireFrame => FireTick * Rate / 100f;

    /// <summary>Optional fixed world-origin offset (Puff-shroom mX+40,mY+40). Null = sampled muzzle.</summary>
    public float? OriginX { get; set; }
    public float? OriginY { get; set; }

    public string Evidence { get; set; } = string.Empty;
}

/// <summary>
/// Zombie walk contract from the real _ground track. UpdateAnimSpeed:
/// animRate = mVelX * (frameCount / distance) * 47 / scale (47 is speed scaling, not a
/// unit conversion); UpdateWalking applies (_ground[after] - _ground[before]) * 0.01 *
/// animRate * scale every 100 Hz tick, on the walk clip actually playing.
/// </summary>
public sealed class WalkDefinition
{
    public string Animation { get; set; } = "anim_walk";
    /// <summary>Second walk loop (anim_walk2); original StartWalkAnim picks it on Rand(2)==0.</summary>
    public string AlternativeAnimation { get; set; } = string.Empty;
    public float VariantChance { get; set; } = 0.5f;
    public int StartFrame { get; set; } = 44;
    public int EndFrame { get; set; } = 90;
    public int FrameCount { get; set; } = 47;
    /// <summary>_ground[last].x - _ground[start].x in reanim units.</summary>
    public float Distance { get; set; } = 49.8f;

    /// <summary>Expanded _ground X per local frame (0..FrameCount-1).</summary>
    public List<float> GroundX { get; set; } = new();

    /// <summary>Expanded _ground X per local frame for <see cref="AlternativeAnimation"/> (anim_walk2).</summary>
    public List<float> AlternativeGroundX { get; set; } = new();

    /// <summary>
    /// Global platform/toe-roll windows of the source _ground track (61..66, 84..90). They are
    /// evidence markers, not hard stops: 61..64 roll 0.1 units a frame, only 65..68 are zero.
    /// X is always driven by the per-frame _ground delta.
    /// </summary>
    public List<WalkPlantedRange> PlantedRanges { get; set; } = new();

    /// <summary>Original mScaleZombie divider in UpdateAnimSpeed.</summary>
    public float Scale { get; set; } = 1f;

    /// <summary>
    /// Reanim _ground units to board pixels. The Zombie reanim is drawn 1:1 on the
    /// 800x600 board (a 115 unit body is 115 px tall), so a planted foot stays planted
    /// only when the world moves by the raw _ground delta; the 47 in UpdateAnimSpeed is
    /// the rate scaling, not a pixel conversion. 1 keeps the source displacement.
    /// </summary>
    public float PixelsPerUnit { get; set; } = 1f;

    public string Evidence { get; set; } = string.Empty;

    public bool IsPlantedGlobal(int frame) => PlantedRanges.Exists(r => frame >= r.StartFrame && frame <= r.EndFrame);

    public bool IsPlantedLocal(int localFrame) => IsPlantedGlobal(StartFrame + localFrame);

    /// <summary>_ground X samples of the walk clip actually playing (anim_walk or anim_walk2).</summary>
    public List<float> GroundFor(string animation) =>
        AlternativeGroundX.Count == FrameCount &&
        !string.IsNullOrWhiteSpace(AlternativeAnimation) &&
        string.Equals(animation, AlternativeAnimation, StringComparison.OrdinalIgnoreCase)
            ? AlternativeGroundX
            : GroundX;

    /// <summary>_ground[last].x - _ground[0].x of the walk clip actually playing.</summary>
    public float DistanceFor(string animation)
    {
        var ground = GroundFor(animation);
        return ground.Count >= 2 ? ground[^1] - ground[0] : Distance;
    }

    /// <summary>UpdateAnimSpeed for the walk clip actually playing: mVelX*(frameCount/distance)*47/scale.</summary>
    public float AnimRateFps(float speed, string animation)
    {
        var distance = DistanceFor(animation);
        return distance <= 1e-6f ? 0f : speed * (FrameCount / distance) * 47f / Math.Max(0.0001f, Scale);
    }

    public float AnimRateFps(float speed) => AnimRateFps(speed, Animation);
}

public sealed class WalkPlantedRange
{
    public int StartFrame { get; set; }
    public int EndFrame { get; set; }
}

/// <summary>
/// Original Zombie::LoadReanim off-board idle: if Rand(4)>0 and anim_idle2 exists,
/// play anim_idle2 at 12..24 fps; otherwise anim_idle at 12..18 fps; random start time.
/// The same variants are used by preview and by a battle actor with AI disabled;
/// there is no preview-only animation.
/// </summary>
public sealed class IdleDefinition
{
    public string Animation { get; set; } = "anim_idle";
    public string VariantAnimation { get; set; } = "anim_idle2";
    public float VariantChance { get; set; } = 0.75f;
    public float AnimationRateMin { get; set; } = 12f;
    public float AnimationRateMax { get; set; } = 18f;
    public float VariantRateMin { get; set; } = 12f;
    public float VariantRateMax { get; set; } = 24f;
    public float StartTimeMax { get; set; } = 0.99f;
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
