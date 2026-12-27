using System;
using System.Collections.Generic;
using PVZGodotZP.Core;

namespace PVZGodotZP.Actors;

/// <summary>
/// Original projectile impact particles for PEA / SNOW_PEA / PUFF
/// (compiled/particles/PeaSplat.xml, SnowPeaSplat.xml, PuffSplat.xml, 1.0.0.1051).
/// Pure data + deterministic 100 Hz simulation; the Godot layer only draws RenderItems.
/// </summary>
public enum ProjectileSplatKind
{
    None,
    Pea,
    SnowPea,
    Puff,
    Star,
    /// <summary>W5 CabbageSplat: same Pea textures, source offsets lastX-38/lastY+23.</summary>
    Cabbage,
    /// <summary>W5 M3 ButterSplat: one Star_particles bits emitter (6..10 bits,30t), source
    /// DoImpact offsets lastX-20/lastY+63.</summary>
    Butter,
}

/// <summary>One decoded float-track node. Original dist 0 = constant low, 1 = random low..high.</summary>
public readonly record struct ParticleTrackNode(float Time, float Low, float High, bool Random)
{
    public float Sample(float unit) => Random ? Low + (High - Low) * unit : Low;
}

/// <summary>Linear float track, matching PvzpCommon FloatTrackEvaluate for linear curves.</summary>
public sealed class ParticleTrack
{
    public static readonly ParticleTrack Empty = new(Array.Empty<ParticleTrackNode>());

    private readonly ParticleTrackNode[] _nodes;

    public ParticleTrack(params ParticleTrackNode[] nodes) => _nodes = nodes ?? Array.Empty<ParticleTrackNode>();

    public bool IsSet => _nodes.Length > 0;

    public float Evaluate(float time, float unit)
    {
        if (_nodes.Length == 0)
            return 0f;
        if (time < _nodes[0].Time)
            return _nodes[0].Sample(unit);
        for (var i = 1; i < _nodes.Length; i++)
        {
            var next = _nodes[i];
            if (time <= next.Time)
            {
                var current = _nodes[i - 1];
                var span = next.Time - current.Time;
                var fraction = span <= 0f ? 1f : (time - current.Time) / span;
                var left = current.Sample(unit);
                var right = next.Sample(unit);
                return left + (right - left) * Math.Clamp(fraction, 0f, 1f);
            }
        }

        return _nodes[^1].Sample(unit);
    }
}

/// <summary>Static per-effect definition. All values are decoded from the original compiled particle XML.</summary>
public sealed class ProjectileParticleProfile
{
    public required string Id { get; init; }
    public string SplatTexture { get; init; } = string.Empty;
    public int SplatCelWidth { get; init; }
    public int SplatCelHeight { get; init; }
    public int SplatFrames { get; init; }
    public int SplatDuration { get; init; }
    public ParticleTrack SplatScale { get; init; } = ParticleTrack.Empty;
    public ParticleTrack SplatAlpha { get; init; } = ParticleTrack.Empty;
    public float SplatOffsetX { get; init; }
    public float SplatOffsetY { get; init; } = 12f;

    public string BitsTexture { get; init; } = string.Empty;
    public int BitsCelWidth { get; init; }
    public int BitsCelHeight { get; init; }
    public int BitsFrames { get; init; }
    public int BitsDuration { get; init; }
    public float BitsCountMin { get; init; }
    public float BitsCountMax { get; init; }
    public ParticleTrack BitsLaunchSpeed { get; init; } = ParticleTrack.Empty;
    public ParticleTrack BitsScale { get; init; } = ParticleTrack.Empty;
    public ParticleTrack BitsAlpha { get; init; } = ParticleTrack.Empty;
    public ParticleTrack BitsFrictionX { get; init; } = ParticleTrack.Empty;
    public ParticleTrack BitsFrictionY { get; init; } = ParticleTrack.Empty;
    public ParticleTrack BitsAccelerationX { get; init; } = ParticleTrack.Empty;
    public ParticleTrack BitsAccelerationY { get; init; } = ParticleTrack.Empty;
    public ParticleTrack BitsSpinSpeed { get; init; } = ParticleTrack.Empty;
    public float BitsRadiusMax { get; init; } = 10f;

    public bool HasSplat => SplatFrames > 0 && !string.IsNullOrEmpty(SplatTexture);
    public bool HasBits => BitsFrames > 0 && !string.IsNullOrEmpty(BitsTexture);
}

/// <summary>Original particle table used by Projectile::DoImpact.</summary>
public static class ProjectileParticleCatalog
{
    // PeaSplat.xml.compiled: ImagePeaSplats 24x24x4 / ImagePeaParticles 11x11x3.
    // Emitter0: 1 flash particle, 20 ticks, scale random 0.4-0.6 -> 0.8-1.2, alpha 0.9 -> 0.
    // Emitter1: 6..10 bits, 20 ticks, launch 150 (1.5 px/tick), friction 0.1/tick after 40%,
    //           acceleration y 10 (0.1 px/tick^2), scale random 0.8..1.2, spin +-200*0.01.
    private static readonly ProjectileParticleProfile Pea = new()
    {
        Id = "PEA",
        SplatTexture = "PeaSplats.png",
        SplatCelWidth = 24,
        SplatCelHeight = 24,
        SplatFrames = 4,
        SplatDuration = 20,
        SplatScale = new(new ParticleTrackNode(0f, 0.4f, 0.6f, true), new ParticleTrackNode(1f, 0.8f, 1.2f, true)),
        SplatAlpha = new(new ParticleTrackNode(0f, 0.9f, 0.9f, false),
            new ParticleTrackNode(0.7f, 0.9f, 0.9f, false), new ParticleTrackNode(1f, 0f, 0f, false)),
        SplatOffsetX = -3f,
        SplatOffsetY = 12f,
        BitsTexture = "PeaParticles.png",
        BitsCelWidth = 11,
        BitsCelHeight = 11,
        BitsFrames = 3,
        BitsDuration = 20,
        BitsCountMin = 6f,
        BitsCountMax = 10f,
        BitsLaunchSpeed = new(new ParticleTrackNode(0f, 150f, 150f, false)),
        BitsScale = new(new ParticleTrackNode(0f, 0.8f, 1.2f, true)),
        BitsAlpha = new(new ParticleTrackNode(0f, 1f, 1f, false),
            new ParticleTrackNode(0.8f, 1f, 1f, false), new ParticleTrackNode(1f, 0f, 0f, false)),
        BitsFrictionX = new(new ParticleTrackNode(0.4f, 0f, 0f, false), new ParticleTrackNode(1f, 0.1f, 0.1f, false)),
        BitsFrictionY = new(new ParticleTrackNode(0.4f, 0f, 0f, false), new ParticleTrackNode(1f, 0.1f, 0.1f, false)),
        BitsAccelerationX = ParticleTrack.Empty,
        BitsAccelerationY = new(new ParticleTrackNode(0f, 10f, 10f, false)),
        BitsSpinSpeed = new(new ParticleTrackNode(0f, -200f, 200f, true)),
        BitsRadiusMax = 10f,
    };

    // SnowPeaSplat.xml.compiled: 24x24x4 splat; bits 11x11x2, 30 ticks, scale dips to 0 at end.
    private static readonly ProjectileParticleProfile SnowPea = new()
    {
        Id = "SNOW_PEA",
        SplatTexture = "SnowPeaSplats.png",
        SplatCelWidth = 24,
        SplatCelHeight = 24,
        SplatFrames = 4,
        SplatDuration = 20,
        SplatScale = new(new ParticleTrackNode(0f, 0.4f, 0.6f, true), new ParticleTrackNode(1f, 0.8f, 1.2f, true)),
        SplatAlpha = new(new ParticleTrackNode(0f, 0.9f, 0.9f, false),
            new ParticleTrackNode(0.7f, 0.9f, 0.9f, false), new ParticleTrackNode(1f, 0f, 0f, false)),
        SplatOffsetX = -3f,
        SplatOffsetY = 12f,
        BitsTexture = "SnowPeaParticles.png",
        BitsCelWidth = 11,
        BitsCelHeight = 11,
        BitsFrames = 2,
        BitsDuration = 30,
        BitsCountMin = 6f,
        BitsCountMax = 10f,
        BitsLaunchSpeed = new(new ParticleTrackNode(0f, 150f, 150f, false)),
        BitsScale = new(new ParticleTrackNode(0f, 0.3f, 0.3f, false),
            new ParticleTrackNode(0.1f, 0.8f, 1.2f, true), new ParticleTrackNode(0.7f, 0.8f, 1.2f, true),
            new ParticleTrackNode(1f, 0f, 0f, false)),
        BitsAlpha = new(new ParticleTrackNode(0f, 1f, 1f, false),
            new ParticleTrackNode(0.8f, 1f, 1f, false), new ParticleTrackNode(1f, 0f, 0f, false)),
        BitsFrictionX = new(new ParticleTrackNode(0.4f, 0f, 0f, false), new ParticleTrackNode(1f, 0.1f, 0.1f, false)),
        BitsFrictionY = new(new ParticleTrackNode(0.4f, 0f, 0f, false), new ParticleTrackNode(1f, 0.1f, 0.1f, false)),
        BitsAccelerationX = ParticleTrack.Empty,
        BitsAccelerationY = new(new ParticleTrackNode(0f, 10f, 10f, false)),
        BitsSpinSpeed = new(new ParticleTrackNode(0f, -200f, 200f, true)),
        BitsRadiusMax = 1f,
    };

    // PuffSplat.xml.compiled: one bits emitter only, ImagePuffShroomPuff2 21x21x1, 20 ticks,
    // launch 50..100 (0.5..1.0 px/tick), acceleration y 3, scale random 0.6..0.8.
    private static readonly ProjectileParticleProfile Puff = new()
    {
        Id = "PUFF",
        SplatOffsetX = -8f,
        SplatOffsetY = 12f,
        BitsTexture = "PuffShroomPuff2.png",
        BitsCelWidth = 21,
        BitsCelHeight = 21,
        BitsFrames = 1,
        BitsDuration = 20,
        BitsCountMin = 6f,
        BitsCountMax = 10f,
        BitsLaunchSpeed = new(new ParticleTrackNode(0f, 50f, 100f, true)),
        BitsScale = new(new ParticleTrackNode(0f, 0.6f, 0.8f, true)),
        BitsAlpha = new(new ParticleTrackNode(0f, 1f, 1f, false),
            new ParticleTrackNode(0.8f, 1f, 1f, false), new ParticleTrackNode(1f, 0f, 0f, false)),
        BitsFrictionX = new(new ParticleTrackNode(0.4f, 0f, 0f, false), new ParticleTrackNode(1f, 0.1f, 0.1f, false)),
        BitsFrictionY = new(new ParticleTrackNode(0.4f, 0f, 0f, false), new ParticleTrackNode(1f, 0.1f, 0.1f, false)),
        BitsAccelerationX = ParticleTrack.Empty,
        BitsAccelerationY = new(new ParticleTrackNode(0f, 3f, 3f, false)),
        BitsSpinSpeed = new(new ParticleTrackNode(0f, -200f, 200f, true)),
        BitsRadiusMax = 10f,
    };


    // StarSplat.xml.compiled: ImageStarSplats 96x24 = 4 cels of 24x24; Star_particles 33x11 = 3 cels of
    // 11x11; both emitters 20 ticks; splat scale .4-.6 -> .8-1.2, alpha .9->0; bits 6..10, launch 150,
    // friction 0..0.1 after 40%, acceleration y 10, spin +-200*0.01, scale .8..1.2.
    private static readonly ProjectileParticleProfile Star = new()
    {
        Id = "STAR",
        SplatTexture = "particles/Star_splats.png",
        SplatCelWidth = 24,
        SplatCelHeight = 24,
        SplatFrames = 4,
        SplatDuration = 20,
        SplatScale = new(new ParticleTrackNode(0f, 0.4f, 0.6f, true), new ParticleTrackNode(1f, 0.8f, 1.2f, true)),
        SplatAlpha = new(new ParticleTrackNode(0f, 0.9f, 0.9f, false),
            new ParticleTrackNode(0.7f, 0.9f, 0.9f, false), new ParticleTrackNode(1f, 0f, 0f, false)),
        // R167 Projectile.cpp 833-834 + 871-874: the default splat position is mPosX+12,
        // mPosY+12 and the STAR arm does not subtract like PEA/PUFF; offset X must be +12.
        SplatOffsetX = 12f,
        SplatOffsetY = 12f,
        BitsTexture = "particles/Star_particles.png",
        BitsCelWidth = 11,
        BitsCelHeight = 11,
        BitsFrames = 3,
        BitsDuration = 20,
        BitsCountMin = 6f,
        BitsCountMax = 10f,
        BitsLaunchSpeed = new(new ParticleTrackNode(0f, 150f, 150f, false)),
        BitsScale = new(new ParticleTrackNode(0f, 0.8f, 1.2f, true)),
        BitsAlpha = new(new ParticleTrackNode(0f, 1f, 1f, false),
            new ParticleTrackNode(0.8f, 1f, 1f, false), new ParticleTrackNode(1f, 0f, 0f, false)),
        BitsFrictionX = new(new ParticleTrackNode(0.4f, 0f, 0f, false), new ParticleTrackNode(1f, 0.1f, 0.1f, false)),
        BitsFrictionY = new(new ParticleTrackNode(0.4f, 0f, 0f, false), new ParticleTrackNode(1f, 0.1f, 0.1f, false)),
        BitsAccelerationX = ParticleTrack.Empty,
        BitsAccelerationY = new(new ParticleTrackNode(0f, 10f, 10f, false)),
        BitsSpinSpeed = new(new ParticleTrackNode(0f, -200f, 200f, true)),
        BitsRadiusMax = 10f,
    };

    // W5 CabbageSplat.xml.compiled (EN compiled/particles/CabbageSplat.xml.compiled): same
    // IMAGE_PEA_SPLATS (4 cels)/IMAGE_PEA_PARTICLES (3 cels), 20-tick systems; DoImpact
    // 892-896 places it at (lastX-38, lastY+23). Tracks match Pea.
    private static readonly ProjectileParticleProfile Cabbage = new()
    {
        Id = "CABBAGE",
        SplatTexture = "PeaSplats.png",
        SplatCelWidth = 24,
        SplatCelHeight = 24,
        SplatFrames = 4,
        SplatDuration = 20,
        SplatScale = new(new ParticleTrackNode(0f, 0.4f, 0.6f, true), new ParticleTrackNode(1f, 0.8f, 1.2f, true)),
        SplatAlpha = new(new ParticleTrackNode(0f, 0.9f, 0.9f, false),
            new ParticleTrackNode(0.7f, 0.9f, 0.9f, false), new ParticleTrackNode(1f, 0f, 0f, false)),
        SplatOffsetX = -38f,
        SplatOffsetY = 23f,
        BitsTexture = "PeaParticles.png",
        BitsCelWidth = 11,
        BitsCelHeight = 11,
        BitsFrames = 3,
        BitsDuration = 20,
        BitsCountMin = 6f,
        BitsCountMax = 10f,
        BitsLaunchSpeed = new(new ParticleTrackNode(0f, 150f, 150f, false)),
        BitsScale = new(new ParticleTrackNode(0f, 0.8f, 1.2f, true)),
        BitsAlpha = new(new ParticleTrackNode(0f, 1f, 1f, false),
            new ParticleTrackNode(0.8f, 1f, 1f, false), new ParticleTrackNode(1f, 0f, 0f, false)),
        BitsFrictionX = new(new ParticleTrackNode(0.4f, 0f, 0f, false), new ParticleTrackNode(1f, 0.1f, 0.1f, false)),
        BitsFrictionY = new(new ParticleTrackNode(0.4f, 0f, 0f, false), new ParticleTrackNode(1f, 0.1f, 0.1f, false)),
        BitsAccelerationX = ParticleTrack.Empty,
        BitsAccelerationY = new(new ParticleTrackNode(0f, 10f, 10f, false)),
        BitsSpinSpeed = new(new ParticleTrackNode(0f, -200f, 200f, true)),
        BitsRadiusMax = 10f,
    };

    // W5 M3 ButterSplat.xml.compiled (EN): single StarSplatBits emitter, IMAGE_STAR_PARTICLES
    // (Star_particles.png 33x11, 3 cels), 6..10 bits, 30 ticks, radius0..20, launch speed150,
    // scale .8..1.2, alpha holds1 through.8 then fades to0, friction 0..0.1 after40%,
    // acceleration y10, spin default0. Source DoImpact offsets lastX-20,lastY+63.
    private static readonly ProjectileParticleProfile Butter = new()
    {
        Id = "BUTTER",
        SplatOffsetX = -20f,
        SplatOffsetY = 63f,
        BitsTexture = "particles/Star_particles.png",
        BitsCelWidth = 11,
        BitsCelHeight = 11,
        BitsFrames = 3,
        BitsDuration = 30,
        BitsCountMin = 6f,
        BitsCountMax = 10f,
        BitsLaunchSpeed = new(new ParticleTrackNode(0f, 150f, 150f, false)),
        BitsScale = new(new ParticleTrackNode(0f, 0.8f, 1.2f, true)),
        BitsAlpha = new(new ParticleTrackNode(0f, 1f, 1f, false),
            new ParticleTrackNode(0.8f, 1f, 1f, false), new ParticleTrackNode(1f, 0f, 0f, false)),
        BitsFrictionX = new(new ParticleTrackNode(0.4f, 0f, 0f, false), new ParticleTrackNode(1f, 0.1f, 0.1f, false)),
        BitsFrictionY = new(new ParticleTrackNode(0.4f, 0f, 0f, false), new ParticleTrackNode(1f, 0.1f, 0.1f, false)),
        BitsAccelerationX = ParticleTrack.Empty,
        BitsAccelerationY = new(new ParticleTrackNode(0f, 10f, 10f, false)),
        BitsSpinSpeed = new(new ParticleTrackNode(0f, -200f, 200f, true)),
        BitsRadiusMax = 20f,
    };

    public static ProjectileParticleProfile? Get(ProjectileSplatKind kind) => kind switch
    {
        ProjectileSplatKind.Pea => Pea,
        ProjectileSplatKind.Cabbage => Cabbage,
        ProjectileSplatKind.Butter => Butter,
        ProjectileSplatKind.SnowPea => SnowPea,
        ProjectileSplatKind.Puff => Puff,
        ProjectileSplatKind.Star => Star,
        _ => null,
    };

    private static readonly Lazy<ActorCatalog> KindCatalog = new(ActorCatalog.LoadEmbedded);

    /// <summary>
    /// Legacy id → splat lookup kept for the existing ProjectileParticles tests; the live
    /// runtime uses BattleProjectile.SplatKind. r61: resolved from the embedded
    /// ProjectileDefinition (Family / ChillTicks) instead of hard-coded ids, so the straight
    /// spore SCAREDY_PUFF and any future spore definition map to the same Puff splat.
    /// Unknown ids still return None.
    /// </summary>
    public static ProjectileSplatKind KindFor(string? projectileId)
    {
        if (string.IsNullOrWhiteSpace(projectileId))
            return ProjectileSplatKind.None;
        if (!KindCatalog.Value.TryGetProjectile(projectileId, out var definition))
            return ProjectileSplatKind.None;
        if (definition.Family == ProjectileFamily.Spore || definition.Motion == ProjectileMotionKind.Puff)
            return ProjectileSplatKind.Puff;
        if (definition.Family == ProjectileFamily.Star || definition.Motion == ProjectileMotionKind.Star)
            return ProjectileSplatKind.Star;
        if (definition.Family == ProjectileFamily.Butter)
            return ProjectileSplatKind.Butter;
        if (definition.Family == ProjectileFamily.Kernel)
            return ProjectileSplatKind.None;
        if (definition.ChillTicks > 0)
            return ProjectileSplatKind.SnowPea;
        return ProjectileSplatKind.Pea;
    }
}

/// <summary>One drawable particle: source cel plus current transform.</summary>
public readonly record struct ProjectileParticleSprite(
    string Texture,
    int CelX,
    int CelY,
    int CelWidth,
    int CelHeight,
    float X,
    float Y,
    float Scale,
    float Rotation,
    float Alpha,
    int Row,
    /// <summary>R56: attached zombie handle (0 = world particle). Used to route Bungee-attached hit effects to the Bungee composite's dynamic layer.</summary>
    long AnchorHandle = 0);

/// <summary>Original 100 Hz impact particle simulation (pure C#, deterministic seed).</summary>
public sealed class ProjectileParticleSystem
{
    private sealed class ParticleState
    {
        public int Age;
        public int Duration;
        public float TimeValue;
        public float X;
        public float Y;
        public float VelocityX;
        public float VelocityY;
        public float Spin;
        public int Cel;
        public float ScaleUnit;
        public float AlphaUnit;
        public float SpinUnit;
        public float AuxUnit;
    }

    private sealed class EffectState
    {
        public required ProjectileParticleProfile Profile;
        public int Age;
        public int Row;
        public long AnchorHandle;
        public float AnchorX;
        public float AnchorY;
        public ParticleState? Splat;
        public readonly List<ParticleState> Bits = new();
    }

    private readonly List<EffectState> _effects = new();
    private readonly List<ProjectileParticleSprite> _render = new();
    private readonly Mt19937 _rng;
    private bool _renderDirty = true;

    public ProjectileParticleSystem(uint seed = 0x50454153u) => _rng = new Mt19937(seed);

    public int SpawnedEffects { get; private set; }
    public int ActiveEffects => _effects.Count;
    public int ActiveParticles
    {
        get
        {
            var count = 0;
            foreach (var effect in _effects)
            {
                if (effect.Splat != null)
                    count++;
                count += effect.Bits.Count;
            }
            return count;
        }
    }

    public IReadOnlyList<ProjectileParticleSprite> RenderItems
    {
        get
        {
            if (_renderDirty)
                RebuildRenderItems();
            return _render;
        }
    }

    public void Clear()
    {
        _effects.Clear();
        _render.Clear();
        _renderDirty = true;
        SpawnedEffects = 0;
    }

    /// <summary>Original ParticleSystem constructor also performs one Update for what it spawns.</summary>
    public void Spawn(ProjectileSplatKind kind, float x, float y, int row,
        long anchorHandle = 0, float anchorX = 0f, float anchorY = 0f)
    {
        var profile = ProjectileParticleCatalog.Get(kind);
        if (profile == null)
            return;

        var effect = new EffectState
        {
            Profile = profile,
            Row = row,
            AnchorHandle = anchorHandle,
            AnchorX = anchorHandle != 0 ? anchorX : x,
            AnchorY = anchorHandle != 0 ? anchorY : y,
        };
        if (profile.HasSplat)
        {
            var splat = new ParticleState
            {
                Duration = profile.SplatDuration,
                X = x,
                Y = y,
                Cel = _rng.NextBelow(profile.SplatFrames),
                ScaleUnit = NextUnit(),
                AlphaUnit = NextUnit(),
                Spin = NextUnit() * MathF.Tau,
            };
            UpdateParticle(profile.SplatScale, profile.SplatAlpha, null, null, null, profile, splat, true);
            effect.Splat = splat;
        }

        if (profile.HasBits)
        {
            var count = (int)(profile.BitsCountMin +
                               (profile.BitsCountMax - profile.BitsCountMin) * NextUnit());
            for (var i = 0; i < count; i++)
            {
                var angle = NextUnit() * MathF.Tau;
                var radius = NextUnit() * profile.BitsRadiusMax;
                var speed = profile.BitsLaunchSpeed.Evaluate(0f, NextUnit()) * 0.01f;
                var bit = new ParticleState
                {
                    Duration = profile.BitsDuration,
                    X = x + MathF.Sin(angle) * radius,
                    Y = y + MathF.Cos(angle) * radius,
                    VelocityX = MathF.Sin(angle) * speed,
                    VelocityY = MathF.Cos(angle) * speed,
                    Cel = _rng.NextBelow(profile.BitsFrames),
                    ScaleUnit = NextUnit(),
                    AlphaUnit = NextUnit(),
                    SpinUnit = NextUnit(),
                    AuxUnit = NextUnit(),
                    Spin = NextUnit() * MathF.Tau,
                };
                UpdateParticle(profile.BitsScale, profile.BitsAlpha, profile.BitsFrictionX, profile.BitsFrictionY,
                    profile.BitsAccelerationY, profile, bit, false);
                effect.Bits.Add(bit);
            }
        }

        _effects.Add(effect);
        SpawnedEffects++;
        _renderDirty = true;
    }

    /// <summary>Advance every live effect by one original 100 Hz tick and retire finished ones.</summary>
    public void Advance()
    {
        for (var i = _effects.Count - 1; i >= 0; i--)
        {
            var effect = _effects[i];
            var alive = false;
            if (effect.Splat != null)
            {
                UpdateParticle(effect.Profile.SplatScale, effect.Profile.SplatAlpha, null, null, null,
                    effect.Profile, effect.Splat, true);
                if (effect.Splat.Age >= effect.Splat.Duration)
                    effect.Splat = null;
                else
                    alive = true;
            }

            for (var b = effect.Bits.Count - 1; b >= 0; b--)
            {
                var bit = effect.Bits[b];
                UpdateParticle(effect.Profile.BitsScale, effect.Profile.BitsAlpha, effect.Profile.BitsFrictionX,
                    effect.Profile.BitsFrictionY, effect.Profile.BitsAccelerationY, effect.Profile, bit, false);
                if (bit.Age >= bit.Duration)
                    effect.Bits.RemoveAt(b);
                else
                    alive = true;
            }

            effect.Age++;
            if (!alive)
                _effects.RemoveAt(i);
        }

        _renderDirty = true;
    }

    /// <summary>
    /// Original hits attach the splat to the zombie reanim (Zombie::AddParticle), so it
    /// follows zombie movement. LevelRuntime supplies the current zombie origin here.
    /// </summary>
    public void FollowAnchors(Func<long, (float X, float Y)?> resolve)
    {
        if (_effects.Count == 0)
            return;
        foreach (var effect in _effects)
        {
            if (effect.AnchorHandle == 0)
                continue;
            if (resolve(effect.AnchorHandle) is not { } anchor)
                continue;
            var dx = anchor.X - effect.AnchorX;
            var dy = anchor.Y - effect.AnchorY;
            if (Math.Abs(dx) < 0.0001f && Math.Abs(dy) < 0.0001f)
                continue;
            effect.AnchorX = anchor.X;
            effect.AnchorY = anchor.Y;
            if (effect.Splat is { } splat)
            {
                splat.X += dx;
                splat.Y += dy;
            }
            foreach (var bit in effect.Bits)
            {
                bit.X += dx;
                bit.Y += dy;
            }
            _renderDirty = true;
        }
    }

    private float NextUnit() => (float)_rng.NextFloatRange(1.0);

    private static void UpdateParticle(
        ParticleTrack scaleTrack,
        ParticleTrack alphaTrack,
        ParticleTrack? frictionX,
        ParticleTrack? frictionY,
        ParticleTrack? accelerationY,
        ProjectileParticleProfile profile,
        ParticleState particle,
        bool splat)
    {
        var t = particle.Duration <= 1 ? 0f : particle.Age / (float)(particle.Duration - 1);
        particle.TimeValue = t;
        if (!splat)
        {
            var friction = frictionX?.Evaluate(t, 0f) ?? 0f;
            var frictionYValue = frictionY?.Evaluate(t, 0f) ?? 0f;
            particle.VelocityX *= 1f - friction;
            particle.VelocityY *= 1f - frictionYValue;
            particle.VelocityY += 0.01f * (accelerationY?.Evaluate(t, 0f) ?? 0f);
            particle.X += particle.VelocityX;
            particle.Y += particle.VelocityY;
            var spinSpeed = profile.BitsSpinSpeed.Evaluate(t, particle.SpinUnit) * 0.01f;
            particle.Spin += spinSpeed * (MathF.PI / 180f);
        }

        particle.Age++;
    }

    private void RebuildRenderItems()
    {
        _renderDirty = false;
        _render.Clear();
        foreach (var effect in _effects)
        {
            var profile = effect.Profile;
            if (effect.Splat is { } splat)
            {
                var t = splat.TimeValue;
                var scale = profile.SplatScale.IsSet ? profile.SplatScale.Evaluate(t, splat.ScaleUnit) : 1f;
                var alpha = profile.SplatAlpha.IsSet ? profile.SplatAlpha.Evaluate(t, splat.AlphaUnit) : 1f;
                if (alpha > 0f)
                {
                    _render.Add(new ProjectileParticleSprite(profile.SplatTexture,
                        splat.Cel * profile.SplatCelWidth, 0, profile.SplatCelWidth, profile.SplatCelHeight,
                        splat.X, splat.Y, scale, splat.Spin, alpha, effect.Row, effect.AnchorHandle));
                }
            }

            foreach (var bit in effect.Bits)
            {
                var t = bit.TimeValue;
                var scale = profile.BitsScale.IsSet ? profile.BitsScale.Evaluate(t, bit.ScaleUnit) : 1f;
                var alpha = profile.BitsAlpha.IsSet ? profile.BitsAlpha.Evaluate(t, bit.AlphaUnit) : 1f;
                if (alpha <= 0f)
                    continue;
                _render.Add(new ProjectileParticleSprite(profile.BitsTexture,
                    bit.Cel * profile.BitsCelWidth, 0, profile.BitsCelWidth, profile.BitsCelHeight,
                    bit.X, bit.Y, scale, bit.Spin, alpha, effect.Row, effect.AnchorHandle));
            }
        }
    }
}

/// <summary>Original Projectile::DoImpact splat placement, shared by the runtime and tests.</summary>
public static class ProjectileHitParticles
{
    public static ProjectileSplatKind KindFor(string? projectileId) => ProjectileParticleCatalog.KindFor(projectileId);

    /// <summary>World position when no zombie is hit (Projectile::DoImpact else-branch).</summary>
    public static (float X, float Y) WorldPosition(
        ProjectileSplatKind kind, float projectileX, float projectileY)
    {
        var profile = ProjectileParticleCatalog.Get(kind);
        if (profile == null)
            return (projectileX, projectileY);
        return (projectileX + profile.SplatOffsetX, projectileY + profile.SplatOffsetY);
    }

    /// <summary>
    /// Zombie::AddAttachedParticle local offset from Projectile::DoImpact:
    /// aPosX = aSplatPosX + 52 - zombie.mX (minus 60 when the pea is already 40px past
    /// the zombie), aPosY clamped 20..100. The splat therefore lands on the zombie body,
    /// not at the point where the projectile was culled.
    /// </summary>
    public static (float X, float Y) ZombieAttachedPosition(
        ProjectileSplatKind kind, float projectileX, float projectileY, float zombieX, float zombieY,
        bool lobbed = false, bool backwards = false, bool poolWalking = false)
    {
        var (splatX, splatY) = WorldPosition(kind, projectileX, projectileY);
        var localX = splatX + 52f - zombieX;
        // R167 Projectile.cpp 908-911: MOTION_BACKWARDS subtracts 80 from the attached local X
        // (the else-if suppresses the normal -60 shift when the shot is already 40 px past the
        // zombie). R106: the -60 shift is suppressed for motion==LOBBED (all Cabbage/Kernel/Butter).
        if (backwards)
            localX -= 80f;
        else if (!lobbed && projectileX > zombieX + 40f)
            localX -= 60f;
        // R167 Projectile.cpp 904-907: a zombie in PHASE_SNORKEL_WALKING_IN_POOL or
        // PHASE_DOLPHIN_WALKING_IN_POOL gets +60 local Y before the 20..100 clamp (attached to
        // the raised torso in water).
        var localY = splatY - zombieY;
        if (poolWalking)
            localY += 60f;
        localY = Math.Clamp(localY, 20f, 100f);
        return (zombieX + localX, zombieY + localY);
    }
}
