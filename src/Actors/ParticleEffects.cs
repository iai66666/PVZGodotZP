using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using PVZGodotZP.Core;

namespace PVZGodotZP.Actors;

/// <summary>
/// Texture sheet for one original particle image symbol (src/Data/GameData/particles.json).
/// File is relative to the startup_slice/images root, e.g. "particles/ExplosionCloud.png".
/// Columns x Rows is the source image grid (resource.xml NumCols / NumRows); the cel size is
/// derived from the texture size at draw time.
/// </summary>
public sealed class ParticleImageDefinition
{
    public string File { get; set; } = string.Empty;
    public int Columns { get; set; } = 1;
    public int Rows { get; set; } = 1;
}

/// <summary>
/// One FloatParameterTrack node of an original particle definition: value = Interp(lo..hi)
/// evaluated at normalized time T; from this node to the next the curve warps the fraction.
/// Mirrors PvZ-Portable PvzpLib/Definition.h FloatTrackEvaluate (source + evidence:
/// work/pvz_research/rebuild/r24-assets-evidence/extracted_en/particles/*.json).
/// </summary>
public sealed class EmitterTrackNode
{
    public float T { get; set; }
    public float Lo { get; set; }
    public float Hi { get; set; }
    public string Curve { get; set; } = "CURVE_LINEAR";
    public int Dist { get; set; } = 1;
}

/// <summary>
/// Decoded FloatParameterTrack. JSON shape {"nodes":[{"t","lo","hi","curve"}],"default":0}.
/// "default" is the value FloatTrackSetDefault installs for an empty track (e.g. PowieWord
/// particleDuration=100); empty tracks with no default evaluate to 0.
/// </summary>
public sealed class ParticleTrackDefinition
{
    public List<EmitterTrackNode> Nodes { get; set; } = new();
    public float Default { get; set; }

    /// <summary>FloatTrackIsSet: an authored (non-default) node list exists.</summary>
    [JsonIgnore]
    public bool IsSet => Nodes is { Count: > 0 };

    public float Evaluate(float time, float interp)
    {
        var nodes = Nodes;
        if (nodes is null || nodes.Count == 0)
            return Default;
        if (time < nodes[0].T)
            return Sample(nodes[0], interp);
        for (var i = 1; i < nodes.Count; i++)
        {
            var next = nodes[i];
            if (time <= next.T)
            {
                var cur = nodes[i - 1];
                var span = next.T - cur.T;
                var fraction = span > 0f ? (time - cur.T) / span : 1f;
                return Warp(cur.Curve, fraction, Sample(cur, interp), Sample(next, interp));
            }
        }
        return Sample(nodes[^1], interp);
    }

    /// <summary>FloatTrackEvaluateFromLastTime: a last time of -1 (just spawned) yields 0.</summary>
    public float EvaluateFromLast(float lastTime, float interp) =>
        lastTime < 0f ? 0f : Evaluate(lastTime, interp);

    /// <summary>FloatTrackIsConstantZero: empty track or single zero node (launchAngle random path).</summary>
    public bool IsConstantZero()
    {
        if (Nodes is null || Nodes.Count == 0)
            return MathF.Abs(Default) < 1e-7f;
        return Nodes.Count == 1 && Nodes[0].Lo == 0f && Nodes[0].Hi == 0f;
    }

    private static float Sample(EmitterTrackNode node, float interp) =>
        node.Lo + (node.Hi - node.Lo) * Math.Clamp(interp, 0f, 1f);

    /// <summary>PvzpCurveEvaluate (PvzpCommon.h). All nodes of the three r24 systems are LINEAR.</summary>
    private static float Warp(string? curve, float t, float start, float end)
    {
        var x = t;
        switch (curve)
        {
            case "CURVE_CONSTANT": x = 0f; break;
            case "CURVE_EASE_IN": x = t * t; break;
            case "CURVE_EASE_OUT": x = 1f - (1f - t) * (1f - t); break;
            case "CURVE_EASE_IN_OUT_WEAK": x = t * t * (3f - 2f * t); break;
            case "CURVE_EASE_IN_OUT":
            {
                var s = t * t * (3f - 2f * t);
                x = s * s * (3f - 2f * s);
                break;
            }
            default: x = t; break;
        }
        return start + (end - start) * x;
    }
}

public sealed class ParticleFieldDefinition
{
    /// <summary>FIELD_* id: 1 friction, 2 acceleration, 3 attractor, 4 max velocity, 5 velocity,
    /// 6 position, 7 system position, 8 ground constraint, 9 shake, 10 circle, 11 away.</summary>
    public int FieldType { get; set; }
    public ParticleTrackDefinition X { get; set; } = new();
    public ParticleTrackDefinition Y { get; set; } = new();
}

/// <summary>
/// One decoded original particle emitter (compiled/particles/*.xml.compiled). Property names
/// match the assetforge JSON so the data is copied verbatim into particles.json.
/// </summary>
public sealed class ParticleEmitterDefinition
{
    public int Index { get; set; }
    public int ImageCol { get; set; }
    public int ImageRow { get; set; }
    public int ImageFrames { get; set; } = 1;
    /// <summary>mAnimated: 1 = frame from particle normalized time; 0 = one random fixed cel.</summary>
    public int Animated { get; set; }
    /// <summary>bit0 random launch spin, bit1 align launch spin, ... (ParticleFlags).</summary>
    public int ParticleFlags { get; set; }
    /// <summary>0 = EMITTER_CIRCLE, 1 = EMITTER_BOX (the two types used by Powie/WallnutEat).</summary>
    public int EmitterTypeId { get; set; }
    public string Image { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string OnDuration { get; set; } = string.Empty;

    public ParticleTrackDefinition SystemDuration { get; set; } = new();
    public ParticleTrackDefinition CrossFadeDuration { get; set; } = new();
    public ParticleTrackDefinition SpawnRate { get; set; } = new();
    public ParticleTrackDefinition SpawnMinActive { get; set; } = new() { Default = -1f };
    public ParticleTrackDefinition SpawnMaxActive { get; set; } = new() { Default = -1f };
    public ParticleTrackDefinition SpawnMaxLaunched { get; set; } = new();
    public ParticleTrackDefinition EmitterRadius { get; set; } = new();
    public ParticleTrackDefinition EmitterOffsetX { get; set; } = new();
    public ParticleTrackDefinition EmitterOffsetY { get; set; } = new();
    public ParticleTrackDefinition EmitterBoxX { get; set; } = new();
    public ParticleTrackDefinition EmitterBoxY { get; set; } = new();
    public ParticleTrackDefinition EmitterPath { get; set; } = new();
    public ParticleTrackDefinition EmitterSkewX { get; set; } = new();
    public ParticleTrackDefinition EmitterSkewY { get; set; } = new();
    public ParticleTrackDefinition ParticleDuration { get; set; } = new() { Default = 100f };
    public ParticleTrackDefinition SystemRed { get; set; } = new() { Default = 1f };
    public ParticleTrackDefinition SystemGreen { get; set; } = new() { Default = 1f };
    public ParticleTrackDefinition SystemBlue { get; set; } = new() { Default = 1f };
    public ParticleTrackDefinition SystemAlpha { get; set; } = new() { Default = 1f };
    public ParticleTrackDefinition SystemBrightness { get; set; } = new() { Default = 1f };
    public ParticleTrackDefinition LaunchSpeed { get; set; } = new();
    public ParticleTrackDefinition LaunchAngle { get; set; } = new();
    public ParticleTrackDefinition ParticleRed { get; set; } = new() { Default = 1f };
    public ParticleTrackDefinition ParticleGreen { get; set; } = new() { Default = 1f };
    public ParticleTrackDefinition ParticleBlue { get; set; } = new() { Default = 1f };
    public ParticleTrackDefinition ParticleAlpha { get; set; } = new() { Default = 1f };
    public ParticleTrackDefinition ParticleBrightness { get; set; } = new() { Default = 1f };
    public ParticleTrackDefinition ParticleSpinAngle { get; set; } = new();
    public ParticleTrackDefinition ParticleSpinSpeed { get; set; } = new();
    public ParticleTrackDefinition ParticleScale { get; set; } = new() { Default = 1f };
    public ParticleTrackDefinition ParticleStretch { get; set; } = new() { Default = 1f };
    public ParticleTrackDefinition CollisionReflect { get; set; } = new();
    public ParticleTrackDefinition CollisionSpin { get; set; } = new();
    public ParticleTrackDefinition ClipTop { get; set; } = new();
    public ParticleTrackDefinition ClipBottom { get; set; } = new();
    public ParticleTrackDefinition ClipLeft { get; set; } = new();
    public ParticleTrackDefinition ClipRight { get; set; } = new();
    public ParticleTrackDefinition AnimationRate { get; set; } = new();

    public List<ParticleFieldDefinition> ParticleFields { get; set; } = new();
    public List<ParticleFieldDefinition> SystemFields { get; set; } = new();
}

public sealed class ParticleSystemDefinition
{
    public string Name { get; set; } = string.Empty;
    /// <summary>Original compiled/particles/{SourceName}.xml.compiled stem.</summary>
    public string SourceName { get; set; } = string.Empty;
    /// <summary>ParticleEffect enum id (4 POWIE, 36 WALLNUT_EAT_LARGE, 37 WALLNUT_EAT_SMALL).</summary>
    public int EffectId { get; set; } = -1;
    public string SourceEntry { get; set; } = string.Empty;
    public string SourceEntrySha256 { get; set; } = string.Empty;
    public int EmitterCount { get; set; }
    public List<ParticleEmitterDefinition> Emitters { get; set; } = new();
}

/// <summary>
/// Embedded particle catalog (src/Data/GameData/particles.json): the decoded EN 1.0.0.1051
/// Powie / WallnutEatLarge / WallnutEatSmall systems plus their texture sheets.
/// </summary>
public sealed class ParticleCatalog
{
    public const string EmbeddedResource = "PVZGodotZP.Data.particles.json";
    private static readonly Lazy<ParticleCatalog> Lazy = new(LoadEmbedded);

    public static ParticleCatalog Default => Lazy.Value;

    [JsonPropertyName("schemaVersion")]
    public int SchemaVersion { get; set; }
    public string Source { get; set; } = string.Empty;
    public Dictionary<string, ParticleImageDefinition> Images { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public Dictionary<string, ParticleSystemDefinition> Systems { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    public static bool TryGet(string name, out ParticleSystemDefinition definition)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            definition = null!;
            return false;
        }
        return Default.Systems.TryGetValue(name, out definition!);
    }

    public static ParticleCatalog LoadEmbedded()
    {
        var assembly = typeof(ParticleCatalog).Assembly;
        using var stream = assembly.GetManifestResourceStream(EmbeddedResource)
            ?? throw new InvalidOperationException($"embedded particle resource '{EmbeddedResource}' is missing");
        using var reader = new StreamReader(stream);
        return FromJson(reader.ReadToEnd());
    }

    public static ParticleCatalog FromJson(string json)
    {
        var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true, ReadCommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };
        var catalog = JsonSerializer.Deserialize<ParticleCatalog>(json, options)
            ?? throw new InvalidDataException("empty particle catalog JSON");
        catalog.Images = new Dictionary<string, ParticleImageDefinition>(catalog.Images, StringComparer.OrdinalIgnoreCase);
        catalog.Systems = new Dictionary<string, ParticleSystemDefinition>(catalog.Systems, StringComparer.OrdinalIgnoreCase);
        return catalog;
    }
}

/// <summary>Render-space snapshot of one live particle (presentation only draws it).</summary>
public struct ParticleRenderItem
{
    public string ImageSymbol;
    public float X;
    public float Y;
    public float SpinRadians;
    public float ScaleX;
    public float ScaleY;
    public float Red;
    public float Green;
    public float Blue;
    public float Alpha;
    public int Frame;
    /// <summary>Emitter imageCol/imageRow added to the cel index (source RenderParticle).</summary>
    public int ImageCol;
    public int ImageRow;
    /// <summary>v1.0.17 A: original PARTICLE_ADDITIVE bit (1&lt;&lt;8 = 256) — draw with additive blend.</summary>
    public bool Additive;
    /// <summary>r65 original RenderParticle clip ratios (0..1 of the cel) for each side.</summary>
    public float ClipTop;
    public float ClipBottom;
    public float ClipLeft;
    public float ClipRight;
}

/// <summary>
/// Pure 100 Hz state of one original particle system (PvzpParticleSystem + emitters). No Godot
/// dependency: the presentation draws <see cref="FillRenderItems"/> and tests step the state.
/// The constructor mirrors PvzpParticleInitializeFromDef: every emitter is initialised and
/// performs its first Update immediately (systemAge -1 -&gt; 0, first particles spawn).
/// Each <see cref="Step"/> is one further 100 Hz Update of every emitter.
/// Supports the feature subset used by Powie / WallnutEatLarge / WallnutEatSmall: EMITTER_CIRCLE
/// and EMITTER_BOX, particle fields FRICTION/ACCELERATION/VELOCITY (+ basic others), random or
/// aligned launch spin, fixed/animated cels, all color/alpha/scale/spin tracks. Cross-fade
/// emitters and onDuration transitions are not implemented (unused by these systems).
/// </summary>
public sealed class ParticleEffectState
{
    private const int ParticleTrackCount = 16;
    private const int SystemTrackCount = 10;

    private enum ParticleSlot
    {
        Red = 0, Green, Blue, Alpha, Brightness, SpinSpeed, SpinAngle, Scale, Stretch,
        CollisionReflect, CollisionSpin, ClipTop, ClipBottom, ClipLeft, ClipRight, AnimationRate,
    }

    private sealed class ParticleRuntime
    {
        public float X, Y, VX, VY, Spin, SpinVelocity;
        public int Duration;
        public int Age;
        public float TimeValue;
        public float LastTimeValue = -1f;
        public float AnimationTime;
        public int ImageFrame;
        // r60: deterministic stand-in for the original pointer-derived shake seed.
        public uint ShakeId;
        // r60 minimal FadeOut cross-fade: the source particle is held at its current age and
        // blended toward the named target emitter's alpha over CrossFadeTotal ticks.
        public int CrossFadeAge;
        public int CrossFadeTotal;
        public float CrossFadeAlphaInterp;
        public readonly float[] Interp = new float[ParticleTrackCount];
        public readonly float[] FieldInterpX = new float[8];
        public readonly float[] FieldInterpY = new float[8];
    }

    private sealed class EmitterState
    {
        public ParticleEmitterDefinition Def = null!;
        public readonly List<ParticleRuntime> Particles = new();
        public readonly float[] TrackInterp = new float[SystemTrackCount];
        /// <summary>r92 PvzpParticleEmitter::mSystemFieldInterp[MAX_PARTICLE_FIELDS][2]</summary>
        public readonly float[] SystemFieldInterpX = new float[8];
        public readonly float[] SystemFieldInterpY = new float[8];
        public float CenterX, CenterY;
        public int Age = -1;
        public int Duration;
        public float TimeValue;
        public float LastTimeValue = -1f;
        public float SpawnAccum;
        public int ParticlesSpawned;
        public bool Dead;
        /// <summary>r60: set by TriggerCrossFade - no new particles, remaining ones fade/die.</summary>
        public bool StopSpawning;
    }

    private readonly ParticleSystemDefinition _definition;
    private readonly List<EmitterState> _emitters = new();
    private readonly Mt19937 _rng;
    private ParticleEmitterDefinition? _fadeEmitter;
    // R38: source CrossFade() allocates a FadeOut target emitter per source emitter even when the
    // source emitter currently has no live particles; its systemDuration is the crossfade
    // duration (50 for PuffShroomTrail), so the particle system/attachment stays active for
    // those ticks before dying. Port single-fade-emitter state keeps the same lifetime even
    // when there are zero particles to blend.
    private int _crossFadeHoldTicks;
    private int _nextParticleUid;

    public ParticleEffectState(ParticleSystemDefinition definition, float x, float y, uint seed)
    {
        _definition = definition ?? throw new ArgumentNullException(nameof(definition));
        _rng = new Mt19937(seed);
        CenterX = x;
        CenterY = y;
        foreach (var emitterDef in definition.Emitters)
        {
            // Emitters whose only authored track is crossFadeDuration are cross-fade targets
            // (PuffShroomTrail "FadeOut"); the original does not create/update them until a
            // particle cross-fades into them. TriggerCrossFade consumes their alpha curve.
            if (emitterDef.CrossFadeDuration.IsSet && !emitterDef.SystemDuration.IsSet)
                continue;
            _emitters.Add(CreateEmitter(emitterDef, x, y));
        }
        Finished = false;
    }

    public string Name => _definition.Name;
    public ParticleSystemDefinition Definition => _definition;
    public float CenterX { get; private set; }
    public float CenterY { get; private set; }
    /// <summary>r123 source PvzpParticleEmitter::mScaleOverride (default 1). GetRenderParams
    /// multiplies the particleScale track by it: Zombie::OverrideParticleScale sets mScaleZombie.
    /// Does not change the emitter radius / random orbit offset, which is in track-local pixels.</summary>
    public float ScaleOverride { get; set; } = 1f;
    public void OverrideScale(float scale) => ScaleOverride = float.IsFinite(scale) ? scale : 1f;
    public int LiveParticlesInEmitter(int index) =>
        index >= 0 && index < _emitters.Count ? _emitters[index].Particles.Count : 0;
    public int ParticleAgeInEmitter(int index) =>
        index >= 0 && index < _emitters.Count && _emitters[index].Particles.Count > 0 ? _emitters[index].Particles[0].Age : -1;
    public int EmitterAge(int index) => index >= 0 && index < _emitters.Count ? _emitters[index].Age : -1;

    /// <summary>R89 REVIEW26-VIS-01 / PvzpParticle.cpp SystemMove 1083-1101: move the system
    /// and emitter centres by (dx,dy), but move existing particles ONLY when the emitter's
    /// particleFlags does NOT have bit5 (PARTICLE_PARTICLES_DONT_FOLLOW=32). SnowPeaTrail /
    /// PuffShroomTrail flags41 have bit5 set: emitter follows the projectile, old flakes stay
    /// at their world positions and only their own field velocity moves them.</summary>
    public void Translate(float dx, float dy)
    {
        if (dx == 0f && dy == 0f)
            return;
        CenterX += dx;
        CenterY += dy;
        foreach (var emitter in _emitters)
        {
            emitter.CenterX += dx;
            emitter.CenterY += dy;
            if (Bit(emitter.Def.ParticleFlags, 5)) // PARTICLE_PARTICLES_DONT_FOLLOW
                continue;
            foreach (var particle in emitter.Particles)
            {
                particle.X += dx;
                particle.Y += dy;
            }
        }
    }

    /// <summary>Bytes-free deterministic hash of a particle serial for FIELD_SHAKE.
    /// The original uses the particle pointer address; any stable per-particle seed gives
    /// the same visual shake envelope of +-value pixels per axis per tick.</summary>
    private static float ParticleShakeRand(ref uint seed)
    {
        seed = unchecked(seed * 214013u + 2531011u);
        return ((seed >> 16) & 0x7FFFu) / 32767f * 2f - 1f;
    }

    /// <summary>Number of 100 Hz system updates applied after construction.</summary>
    public int Updates { get; private set; }
    public bool Finished { get; private set; }
    /// <summary>R89 REVIEW26-MECH-01 / Attachment::AttachmentDie → ParticleSystemDie:
    /// immediate no-crossfade kill (used by Projectile::ConvertToPea). Removes all live particles,
    /// marks every emitter dead and finishes the state now; no FadeOut ticks/particles survive.</summary>
    public void KillImmediately()
    {
        if (Finished)
            return;
        foreach (var emitter in _emitters)
        {
            emitter.Particles.Clear();
            emitter.Dead = true;
        }
        _crossFadeHoldTicks = 0;
        Finished = true;
    }
    /// <summary>r115: true once the presentation layer has actually painted at least one live
    /// particle from this system. Whack-a-zombie holds its new PARTICLE_POW at the constructor's
    /// age-0 state until then, so a cold-cache/frame hitch cannot spend its 50-tick lifetime
    /// before the first picture is shown. State/presentation only; never touches RNG or damage.</summary>
    public bool HasPresentedFirstFrame { get; private set; }
    public void MarkFirstFramePresented() => HasPresentedFirstFrame = true;
    public int LiveParticleCount
    {
        get
        {
            var total = 0;
            foreach (var emitter in _emitters)
                total += emitter.Particles.Count;
            return total;
        }
    }

    public int TotalSpawned
    {
        get
        {
            var total = 0;
            foreach (var emitter in _emitters)
                total += emitter.ParticlesSpawned;
            return total;
        }
    }

    public int LiveEmitterCount
    {
        get
        {
            var alive = 0;
            foreach (var emitter in _emitters)
                if (!emitter.Dead) alive++;
            return alive;
        }
    }

    /// <summary>Emitter lifetime in ticks as rolled at spawn (debug/tests).</summary>
    public int EmitterDuration(int index) => _emitters[index].Duration;
    /// <summary>r92: current emitter centre (moves with FIELD_SYSTEM_POSITION); diagnostics/tests.</summary>
    public float EmitterCenterX(int index) => _emitters[index].CenterX;
    public float EmitterCenterY(int index) => _emitters[index].CenterY;

    private float Unit() => (float)_rng.NextFloatRange(1.0);

    private EmitterState CreateEmitter(ParticleEmitterDefinition def, float x, float y)
    {
        var e = new EmitterState { Def = def, CenterX = x, CenterY = y };
        // PvzpEmitterInitialize: systemDuration (or particleDuration when unset), clamped >= 1.
        var duration = def.SystemDuration.IsSet
            ? def.SystemDuration.Evaluate(0f, Unit())
            : def.ParticleDuration.Evaluate(0f, 1f);
        e.Duration = Math.Max(1, (int)duration);
        // PvzpEmitterInitialize order (PvzpParticle.cpp:305-311): system-field interp draws
        // come BEFORE the 10 system track interp draws. They were missing for systems with
        // SystemField (grave_buster, doom), shifting every following random value.
        for (var i = 0; i < def.SystemFields.Count && i < 8; i++)
        {
            e.SystemFieldInterpX[i] = Unit();
            e.SystemFieldInterpY[i] = Unit();
        }
        for (var i = 0; i < SystemTrackCount; i++)
            e.TrackInterp[i] = Unit();
        UpdateEmitter(e); // PvzpEmitterInitialize ends with Update()
        return e;
    }

    /// <summary>One 100 Hz Update of every emitter (PvzpParticleSystem::Update).</summary>
    public void Step()
    {
        if (Finished)
            return;
        var anyAlive = false;
        foreach (var emitter in _emitters)
        {
            if (!emitter.Dead)
                UpdateEmitter(emitter);
            if (!emitter.Dead)
                anyAlive = true;
        }
        Updates++;
        if (_crossFadeHoldTicks > 0)
            _crossFadeHoldTicks--;
        if (!anyAlive && _crossFadeHoldTicks <= 0)
            Finished = true;
    }

    private static bool Bit(int flags, int bit) => (flags & (1 << bit)) != 0;

    private float SystemTrack(EmitterState e, int track) => EvaluateSystem(e, track);

    private float EvaluateSystem(EmitterState e, int track)
    {
        var t = track switch
        {
            0 => e.Def.SpawnRate,
            1 => e.Def.SpawnMinActive,
            2 => e.Def.SpawnMaxActive,
            3 => e.Def.SpawnMaxLaunched,
            4 => e.Def.EmitterPath,
            5 => e.Def.SystemRed,
            6 => e.Def.SystemGreen,
            7 => e.Def.SystemBlue,
            8 => e.Def.SystemAlpha,
            _ => e.Def.SystemBrightness,
        };
        return t.Evaluate(e.TimeValue, e.TrackInterp[track]);
    }

    private static ParticleTrackDefinition ParticleTrackDef(ParticleEmitterDefinition def, ParticleSlot track) => track switch
    {
        ParticleSlot.Red => def.ParticleRed,
        ParticleSlot.Green => def.ParticleGreen,
        ParticleSlot.Blue => def.ParticleBlue,
        ParticleSlot.Alpha => def.ParticleAlpha,
        ParticleSlot.Brightness => def.ParticleBrightness,
        ParticleSlot.SpinSpeed => def.ParticleSpinSpeed,
        ParticleSlot.SpinAngle => def.ParticleSpinAngle,
        ParticleSlot.Scale => def.ParticleScale,
        ParticleSlot.Stretch => def.ParticleStretch,
        ParticleSlot.CollisionReflect => def.CollisionReflect,
        ParticleSlot.CollisionSpin => def.CollisionSpin,
        ParticleSlot.ClipTop => def.ClipTop,
        ParticleSlot.ClipBottom => def.ClipBottom,
        ParticleSlot.ClipLeft => def.ClipLeft,
        ParticleSlot.ClipRight => def.ClipRight,
        _ => def.AnimationRate,
    };

    private static float ReadParticleTrack(EmitterState e, ParticleRuntime p, ParticleSlot track) =>
        ParticleTrackDef(e.Def, track).Evaluate(p.TimeValue, p.Interp[(int)track]);

    private void UpdateEmitter(EmitterState e)
    {
        if (e.Dead)
            return;
        e.Age++;
        var die = false;
        if (e.Age >= e.Duration)
        {
            if (Bit(e.Def.ParticleFlags, 3))
                e.Age = 0;
            else
            {
                e.Age = e.Duration - 1;
                die = true;
            }
        }
        e.TimeValue = e.Duration > 1 ? e.Age / (float)(e.Duration - 1) : 0f;
        // PvzpParticleEmitter::Update (PvzpParticle.cpp:819-821): system fields are applied
        // BEFORE particle updates/spawning so a particle spawned this tick already uses the
        // moved emitter centre (mSystemCenter).
        UpdateSystemFields(e);
        for (var i = e.Particles.Count - 1; i >= 0; i--)
        {
            if (!UpdateParticle(e, e.Particles[i]))
            {
                // DeleteParticle swaps with the tail in the original DataArray; order is not
                // observable for rendering and swapping keeps the list dense and cheap.
                e.Particles[i] = e.Particles[^1];
                e.Particles.RemoveAt(e.Particles.Count - 1);
            }
        }
        if (!e.StopSpawning)
            UpdateSpawning(e);
        if (die)
        {
            // Keep only cross-fading particles (original DeleteNonCrossFading). Systems with
            // no active cross-fade lose every particle here, exactly as before.
            for (var i = e.Particles.Count - 1; i >= 0; i--)
            {
                if (e.Particles[i].CrossFadeTotal <= 0)
                    e.Particles.RemoveAt(i);
            }
            if (e.Particles.Count == 0)
            {
                e.Dead = true;
                return;
            }
        }
        else if (e.StopSpawning && e.Particles.Count == 0)
        {
            e.Dead = true;
            return;
        }
        e.LastTimeValue = e.TimeValue;
    }

    private bool UpdateParticle(EmitterState e, ParticleRuntime p)
    {
        if (p.CrossFadeTotal > 0)
        {
            // R92 target age/phase: CrossFadeAge starts1 at arm; Step hit+1..49 →2..50.
            // R93 REVIEW29-MECH-01: source particles are NOT frozen during FadeOut. Source
            // PvzpParticle.cpp 637-670 only holds age at duration-1 when age>=duration;
            // before that they keep TimeValue=age/(duration-1), fields/predicate,
            // position+=velocity, spin/animation and age++. GetRenderParams still blends
            // this evolving source alpha/scale/position into the target. Fall through to the
            // shared UpdateParticle body below (only CrossFadeAge gates target removal).
            if (p.CrossFadeAge >= p.CrossFadeTotal)
                return false;
            p.CrossFadeAge++;
        }
        if (p.Age >= p.Duration)
        {
            // r123 PvzpParticleEmitter::UpdateParticle 637-645: PARTICLE_PARTICLE_LOOPS (bit 4)
            // restarts the particle at age 0 instead of deleting it. Zombie_seaweed (flags 25 =
            // RANDOM_LAUNCH_SPIN | SYSTEM_LOOPS | PARTICLE_LOOPS) has one such forever particle.
            if (Bit(e.Def.ParticleFlags, 4))
                p.Age = 0;
            else if (p.CrossFadeTotal > 0)
                p.Age = p.Duration - 1; // source lines 641-642: hold only on last frame
            else
                return false; // no crossfade / onDuration in these systems
        }
        p.TimeValue = p.Duration > 1 ? p.Age / (float)(p.Duration - 1) : 0f;
        var def = e.Def;
        for (var i = 0; i < def.ParticleFields.Count && i < 8; i++)
            UpdateParticleField(e, p, def.ParticleFields[i], i);
        p.X += p.VX;
        p.Y += p.VY;
        var spinSpeed = ReadParticleTrack(e, p, ParticleSlot.SpinSpeed) * 0.01f;
        var spinAngle = ReadParticleTrack(e, p, ParticleSlot.SpinAngle);
        var lastSpinAngle = def.ParticleSpinAngle.EvaluateFromLast(p.LastTimeValue, p.Interp[(int)ParticleSlot.SpinAngle]);
        p.Spin += DegToRad(spinSpeed + spinAngle - lastSpinAngle) + p.SpinVelocity;
        if (def.AnimationRate.IsSet)
        {
            var animTime = ReadParticleTrack(e, p, ParticleSlot.AnimationRate) * 0.01f;
            p.AnimationTime += animTime;
            while (p.AnimationTime >= 1f) p.AnimationTime -= 1f;
            while (p.AnimationTime < 0f) p.AnimationTime += 1f;
        }
        p.Age++;
        p.LastTimeValue = p.TimeValue;
        return true;
    }

    /// <summary>
    /// r92 PvzpParticleEmitter::UpdateSystemField (PvzpParticle.cpp:590-612). Only
    /// FIELD_SYSTEM_POSITION (7) appears in shipped data: grave_buster y 0→30 over its 400-tick
    /// life (rocks follow the sinking plant), doom constant offsets for its 7 outer emitters.
    /// Move the emitter centre by value(now)-value(lastTime) (lastTime -1 evaluates to 0).
    /// Already-live particles keep their absolute positions, exactly like the source.
    /// </summary>
    private void UpdateSystemFields(EmitterState e)
    {
        var fields = e.Def.SystemFields;
        for (var i = 0; i < fields.Count && i < 8; i++)
        {
            var field = fields[i];
            if (field.FieldType != 7)
                continue;
            var ix = e.SystemFieldInterpX[i];
            var iy = e.SystemFieldInterpY[i];
            var x = field.X.Evaluate(e.TimeValue, ix);
            var y = field.Y.Evaluate(e.TimeValue, iy);
            var lastX = field.X.EvaluateFromLast(e.LastTimeValue, ix);
            var lastY = field.Y.EvaluateFromLast(e.LastTimeValue, iy);
            e.CenterX += x - lastX;
            e.CenterY += y - lastY;
        }
    }

    private static float DegToRad(float degrees) => degrees * (MathF.PI / 180f);

    private void UpdateParticleField(EmitterState e, ParticleRuntime p, ParticleFieldDefinition field, int fieldIndex)
    {
        var ix = p.FieldInterpX[fieldIndex];
        var iy = p.FieldInterpY[fieldIndex];
        var x = field.X.Evaluate(p.TimeValue, ix);
        var y = field.Y.Evaluate(p.TimeValue, iy);
        var def = e.Def;
        switch (field.FieldType)
        {
            case 1: // FIELD_FRICTION
                p.VX *= 1f - x;
                p.VY *= 1f - y;
                break;
            case 2: // FIELD_ACCELERATION
                p.VX += 0.01f * x;
                p.VY += 0.01f * y;
                break;
            case 3: // FIELD_ATTRACTOR
                p.VX += 0.01f * (x - (p.X - e.CenterX));
                p.VY += 0.01f * (y - (p.Y - e.CenterY));
                break;
            case 4: // FIELD_MAX_VELOCITY
                p.VX = Math.Clamp(p.VX, -x, x);
                p.VY = Math.Clamp(p.VY, -y, y);
                break;
            case 5: // FIELD_VELOCITY
                p.X += 0.01f * x;
                p.Y += 0.01f * y;
                break;
            case 6: // FIELD_POSITION
                p.X += x - field.X.EvaluateFromLast(p.LastTimeValue, ix);
                p.Y += y - field.Y.EvaluateFromLast(p.LastTimeValue, iy);
                break;
            case 8: // FIELD_GROUND_CONSTRAINT
                if (p.Y > e.CenterY + y)
                {
                    p.Y = e.CenterY + y;
                    var reflect = def.CollisionReflect.Evaluate(p.TimeValue, p.Interp[(int)ParticleSlot.CollisionReflect]);
                    var collisionSpin = def.CollisionSpin.Evaluate(p.TimeValue, p.Interp[(int)ParticleSlot.CollisionSpin]) / 1000f;
                    p.SpinVelocity = p.VY * collisionSpin;
                    p.VX *= reflect;
                    p.VY *= -reflect;
                }
                break;
            case 9: // FIELD_SHAKE (r60): undo last tick's jitter, apply this tick's +-x/+-y jitter
            {
                var lastX = field.X.EvaluateFromLast(p.LastTimeValue, ix);
                var lastY = field.Y.EvaluateFromLast(p.LastTimeValue, iy);
                var lastRandSeed = p.Age - 1;
                if (lastRandSeed == -1)
                    lastRandSeed = p.Duration - 1;
                var lastSeed = unchecked((uint)lastRandSeed * p.ShakeId);
                p.X -= lastX * ParticleShakeRand(ref lastSeed);
                p.Y -= lastY * ParticleShakeRand(ref lastSeed);
                var currentSeed = unchecked((uint)p.Age * p.ShakeId);
                p.X += x * ParticleShakeRand(ref currentSeed);
                p.Y += y * ParticleShakeRand(ref currentSeed);
                break;
            }
            case 10: // FIELD_CIRCLE
            case 11: // FIELD_AWAY
            {
                var dx = p.X - e.CenterX;
                var dy = p.Y - e.CenterY;
                var magnitude = MathF.Sqrt(dx * dx + dy * dy);
                if (magnitude > 1e-6f)
                {
                    var mx = field.FieldType == 10 ? -dy / magnitude : dx / magnitude;
                    var my = field.FieldType == 10 ? dx / magnitude : dy / magnitude;
                    var amount = 0.01f * (x + magnitude * y);
                    p.X += mx * amount;
                    p.Y += my * amount;
                }
                break;
            }
        }
    }

    private void UpdateSpawning(EmitterState e)
    {
        var def = e.Def;
        e.SpawnAccum += SystemTrack(e, 0) * 0.01f;
        var spawnCount = (int)e.SpawnAccum;
        e.SpawnAccum -= spawnCount;
        var spawnMinActive = (int)SystemTrack(e, 1);
        if (spawnMinActive >= 0 && spawnCount < spawnMinActive - e.Particles.Count)
            spawnCount = spawnMinActive - e.Particles.Count;
        var spawnMaxActive = (int)SystemTrack(e, 2);
        if (spawnMaxActive >= 0 && spawnCount > spawnMaxActive - e.Particles.Count)
            spawnCount = spawnMaxActive - e.Particles.Count;
        if (def.SpawnMaxLaunched.IsSet)
        {
            var maxLaunched = (int)SystemTrack(e, 3);
            if (spawnCount > maxLaunched - e.ParticlesSpawned)
                spawnCount = maxLaunched - e.ParticlesSpawned;
        }
        for (var i = 0; i < spawnCount; i++)
            SpawnParticle(e, i, spawnCount);
    }

    private void SpawnParticle(EmitterState e, int index, int spawnCount)
    {
        var def = e.Def;
        var p = new ParticleRuntime();
        for (var i = 0; i < def.ParticleFields.Count && i < 8; i++)
        {
            p.FieldInterpX[i] = Unit();
            p.FieldInterpY[i] = Unit();
        }
        for (var i = 0; i < ParticleTrackCount; i++)
            p.Interp[i] = Unit();
        var durationInterp = Unit();
        var launchSpeedInterp = Unit();
        var emitterOffsetXInterp = Unit();
        var emitterOffsetYInterp = Unit();
        p.Duration = Math.Max(1, (int)def.ParticleDuration.Evaluate(e.TimeValue, durationInterp));
        p.ShakeId = unchecked((uint)(++_nextParticleUid) * 0x9E3779B1u + 1u);
        p.Age = 0;
        p.TimeValue = -1f;
        p.LastTimeValue = -1f;
        // R89 REVIEW26-VIS-02 / PvzpParticle.cpp 357-358: RANDOM_START_TIME is enum bit6
        // (64), NOT bit5 (32 = PARTICLES_DONT_FOLLOW). flags41 trails must start at age0;
        // SpawnParticle ends with UpdateParticle so their first visible age is 1.
        if (Bit(def.ParticleFlags, 6)) // PARTICLE_RANDOM_START_TIME
            p.Age = _rng.NextBelow(p.Duration);
        var launchSpeed = def.LaunchSpeed.Evaluate(e.TimeValue, launchSpeedInterp) * 0.01f;
        var launchAngleInterp = Unit();
        float launchAngle;
        if (def.EmitterTypeId == 2) // EMITTER_CIRCLE_PATH
            launchAngle = def.EmitterPath.Evaluate(e.TimeValue, e.TrackInterp[4]) * 2f * MathF.PI
                          + DegToRad(def.LaunchAngle.Evaluate(e.TimeValue, launchAngleInterp));
        else if (def.EmitterTypeId == 4) // EMITTER_CIRCLE_EVEN_SPACING
            launchAngle = 2f * MathF.PI * index / Math.Max(1, spawnCount)
                          + DegToRad(def.LaunchAngle.Evaluate(e.TimeValue, launchAngleInterp));
        else if (def.LaunchAngle.IsConstantZero())
            launchAngle = Unit() * 2f * MathF.PI;
        else
            launchAngle = DegToRad(def.LaunchAngle.Evaluate(e.TimeValue, launchAngleInterp));

        float posX = 0f, posY = 0f;
        if (def.EmitterTypeId == 0 || def.EmitterTypeId == 2 || def.EmitterTypeId == 4)
        {
            var radius = def.EmitterRadius.Evaluate(e.TimeValue, Unit());
            posX = MathF.Sin(launchAngle) * radius;
            posY = MathF.Cos(launchAngle) * radius;
        }
        else if (def.EmitterTypeId == 1) // EMITTER_BOX
        {
            posX = def.EmitterBoxX.Evaluate(e.TimeValue, Unit());
            posY = def.EmitterBoxY.Evaluate(e.TimeValue, Unit());
        }
        var skewX = def.EmitterSkewX.Evaluate(e.TimeValue, Unit());
        var skewY = def.EmitterSkewY.Evaluate(e.TimeValue, Unit());
        p.X = e.CenterX + posX + posY * skewX;
        p.Y = e.CenterY + posY + posX * skewY;
        p.VX = MathF.Sin(launchAngle) * launchSpeed;
        p.VY = MathF.Cos(launchAngle) * launchSpeed;
        p.X += def.EmitterOffsetX.Evaluate(e.TimeValue, emitterOffsetXInterp);
        p.Y += def.EmitterOffsetY.Evaluate(e.TimeValue, emitterOffsetYInterp);
        p.AnimationTime = 0f;
        if (def.Animated != 0 || def.AnimationRate.IsSet)
            p.ImageFrame = 0;
        else
            p.ImageFrame = _rng.NextBelow(Math.Max(1, def.ImageFrames));
        if (Bit(def.ParticleFlags, 0)) // PARTICLE_RANDOM_LAUNCH_SPIN
            p.Spin = Unit() * 2f * MathF.PI;
        else if (Bit(def.ParticleFlags, 1)) // PARTICLE_ALIGN_LAUNCH_SPIN
            p.Spin = launchAngle;
        else
            p.Spin = 0f;
        p.SpinVelocity = 0f;
        e.Particles.Add(p);
        e.ParticlesSpawned++;
        UpdateParticle(e, p); // PvzpParticleEmitter::SpawnParticle ends with UpdateParticle
    }

    /// <summary>
    /// Collect the draw list: PvzpParticleEmitter::GetRenderParams + RenderParticle frame/color.
    /// Alpha = particleAlpha * systemAlpha * brightness; RGB = particleRGB * systemRGB * brightness.
    /// </summary>
    public void FillRenderItems(List<ParticleRenderItem> items) => FillRenderItems(items, includeFullscreen: false);

    /// <summary>Same draw list, optionally including PARTICLE_FULLSCREEN (bit 9 = 512) emitters.
    /// Those are normally drawn by LevelScene's gated Doom/Ice layer and skipped here. SLOT's
    /// SpawnLevelAward PARTICLE_SCREEN_FLASH has no dedicated full-screen layer, so its Slot
    /// particle layer opts in and paints the authored white full-screen quad through the normal
    /// particle pipeline (alpha 0.5 -> 0 over 50 ticks, particleRGB 1/1/0.8).</summary>
    public void FillRenderItems(List<ParticleRenderItem> items, bool includeFullscreen)
    {
        items.Clear();
        foreach (var e in _emitters)
        {
            if (e.Dead)
                continue;
            var def = e.Def;
            // r114: PARTICLE_FULLSCREEN (bit 9 = 512) emitters are FillRect(0,0,800,600) overlays
            // in the original kernel, never world-space quads. Shipped data has exactly two
            // (doom.DoomFlash, ice_trap.IceFlash). They are painted by LevelScene's gated
            // full-screen flash layer (ExplosionFlashRules); skip them here so the old
            // 1600px white quad is gone and ExplosionFlashEnabled=OFF leaves zero flash pixels.
            // Slot's own particle layer passes true to draw SpawnLevelAward's screen_flash.
            if (!includeFullscreen && (def.ParticleFlags & 512) != 0)
                continue;
            var sysRed = SystemTrack(e, 5);
            var sysGreen = SystemTrack(e, 6);
            var sysBlue = SystemTrack(e, 7);
            var sysAlpha = SystemTrack(e, 8);
            var sysBrightness = SystemTrack(e, 9);
            foreach (var p in e.Particles)
            {
                var brightness = ReadParticleTrack(e, p, ParticleSlot.Brightness) * sysBrightness;
                var alpha = ReadParticleTrack(e, p, ParticleSlot.Alpha) * sysAlpha * brightness;
                if (p.CrossFadeTotal > 0 && _fadeEmitter is { } fadeEmitter)
                {
                    // R92 REVIEW28-MECH-01 source FadeOut timetable (hit+n): targetAge=n+1
                    // (CrossFadeAge), fraction=targetAge/(total-1); own target timeValue=
                    // n/(total-1). Do NOT reuse the fraction as target alpha timeValue.
                    var denom = (float)Math.Max(1, p.CrossFadeTotal - 1);
                    var fraction = Math.Clamp(p.CrossFadeAge / denom, 0f, 1f);
                    var targetTimeValue = Math.Clamp((p.CrossFadeAge - 1) / denom, 0f, 1f);
                    var targetAlpha = fadeEmitter.ParticleAlpha.Evaluate(targetTimeValue, p.CrossFadeAlphaInterp);
                    alpha += (targetAlpha - alpha) * fraction;
                }
                if (alpha <= 0.001f)
                    continue;
                int frame;
                if (def.AnimationRate.IsSet)
                    frame = Math.Clamp((int)(p.AnimationTime * def.ImageFrames), 0, Math.Max(0, def.ImageFrames - 1));
                else if (def.Animated != 0)
                    frame = Math.Clamp((int)(p.TimeValue * def.ImageFrames), 0, Math.Max(0, def.ImageFrames - 1));
                else
                    frame = p.ImageFrame;
                var scale = ReadParticleTrack(e, p, ParticleSlot.Scale) * ScaleOverride;
                items.Add(new ParticleRenderItem
                {
                    ImageSymbol = def.Image,
                    X = p.X,
                    Y = p.Y,
                    SpinRadians = p.Spin,
                    ScaleX = scale,
                    ScaleY = scale * ReadParticleTrack(e, p, ParticleSlot.Stretch),
                    Red = ReadParticleTrack(e, p, ParticleSlot.Red) * sysRed * brightness,
                    Green = ReadParticleTrack(e, p, ParticleSlot.Green) * sysGreen * brightness,
                    Blue = ReadParticleTrack(e, p, ParticleSlot.Blue) * sysBlue * brightness,
                    Alpha = alpha,
                    Frame = frame,
                    ImageCol = def.ImageCol,
                    ImageRow = def.ImageRow,
                    Additive = (def.ParticleFlags & 256) != 0,
                    ClipTop = ReadParticleTrack(e, p, ParticleSlot.ClipTop),
                    ClipBottom = ReadParticleTrack(e, p, ParticleSlot.ClipBottom),
                    ClipLeft = ReadParticleTrack(e, p, ParticleSlot.ClipLeft),
                    ClipRight = ReadParticleTrack(e, p, ParticleSlot.ClipRight),
                });
            }
        }
    }

    /// <summary>
    /// r60 original AttachmentCrossFade(mAttachmentID, emitterName) support for the
    /// PuffShroom/SnowPea trail FadeOut emitter. R92 REVIEW28-MECH-01: source
    /// PvzpParticleSystem::CrossFade → PvzpEmitterInitialize(Update) then CrossFadeParticle →
    /// SpawnParticle → UpdateParticle on the SAME hit tick, so each newly created FadeOut
    /// target particle is already mParticleAge=1 at arm time while its own timeValue is0.
    /// CrossFadeAge therefore starts at1 (target age): fraction=CrossFadeAge/(total-1),
    /// targetAlphaTimeValue=(CrossFadeAge-1)/(total-1). Do not Step the source emitter on
    /// the hit tick (R90 runtime skip); next ticks hit+1..hit+49 advance target age2..50,
    /// and hit+50 Update deletes the target/emitter (system mDead would be hit+51 upstream;
    /// this port's Finished is emitter/target death at hit+50).
    /// </summary>
    public bool TriggerCrossFade(string emitterName)
    {
        if (Finished)
            return false;
        ParticleEmitterDefinition? fadeDef = null;
        foreach (var def in _definition.Emitters)
        {
            if (string.Equals(def.Name, emitterName, StringComparison.OrdinalIgnoreCase) &&
                def.CrossFadeDuration.IsSet)
            {
                fadeDef = def;
                break;
            }
        }
        if (fadeDef is null)
            return false;
        var any = false;
        var holdTicks = 0;
        foreach (var emitter in _emitters)
        {
            if (emitter.Dead)
                continue;
            emitter.StopSpawning = true;
            var duration = Math.Max(1, (int)fadeDef.CrossFadeDuration.Evaluate(emitter.TimeValue, Unit()));
            holdTicks = Math.Max(holdTicks, duration);
            foreach (var particle in emitter.Particles)
            {
                if (particle.CrossFadeTotal > 0)
                    continue;
                particle.CrossFadeTotal = duration;
                particle.CrossFadeAge = 1; // target initialized+updated at arm (SpawnParticle ends UpdateParticle→age1)
                particle.CrossFadeAlphaInterp = Unit();
                any = true;
            }
            if (emitter.Particles.Count == 0)
                emitter.Dead = true;
        }
        if (any)
            _fadeEmitter = fadeDef;
        _crossFadeHoldTicks = Math.Max(_crossFadeHoldTicks, holdTicks);
        return true;
    }
}

/// <summary>
/// Original circle-vs-zombie-rect test used by Board::KillAllZombiesInRadius
/// (GetCircleRectOverlap): nearest point of the rectangle to the circle centre, inclusive.
/// Zombie::GetZombieRect offsets its data rect by (mX, mY + mBodyY): mY is the logical
/// mPosY = ActorInstance.Y and mBodyY = -mAltitude for the ordinary/Dolphin/Snorkel draw
/// branches. r119 removed the old Y+40 surrogate; callers pass the live altitude.
/// The horizontal span is data-driven (ordinary 36/42, Football 50/57).
/// </summary>
public static class ExplosionGeometry
{
    public const float ZombieBodyLeft = ZombieBodySpan.DefaultLeft;
    /// <summary>GetZombieRect adds mBodyY, not a constant: the ground top is State.Y - Altitude.</summary>
    public const float ZombieBodyTop = 0f;
    public const float ZombieBodyWidth = ZombieBodySpan.DefaultWidth;
    public const float ZombieBodyHeight = 115f;

    public static bool OverlapsZombieBody(float centerX, float centerY, float radius, float zombieX, float zombieY) =>
        OverlapsZombieBody(centerX, centerY, radius, zombieX, zombieY, ZombieBodySpan.Default);

    /// <summary>Same inclusive circle/body test with the zombie's data body span (altitude 0).</summary>
    public static bool OverlapsZombieBody(float centerX, float centerY, float radius, float zombieX, float zombieY,
        ZombieBodySpan body) => OverlapsZombieBody(centerX, centerY, radius, zombieX, zombieY, body, 0f);

    /// <summary>GetZombieRect: top = mPosY + mBodyY = zombieY - altitude (draw bodyY=-mAltitude).</summary>
    public static bool OverlapsZombieBody(float centerX, float centerY, float radius, float zombieX, float zombieY,
        ZombieBodySpan body, float altitude, float bodyTopOffset = 0f, float bodyHeight = ZombieBodyHeight)
    {
        var left = zombieX + body.Left;
        // R151 F-09: use each zombie's live GetZombieRect top offset and data height instead of
        // a fixed (Y-altitude, 115) surrogate. Defaults preserve existing ordinary callers.
        var top = zombieY + ZombieBodyTop - altitude + bodyTopOffset;
        var nearestX = Math.Clamp(centerX, left, left + body.Width);
        var nearestY = Math.Clamp(centerY, top, top + bodyHeight);
        var dx = centerX - nearestX;
        var dy = centerY - nearestY;
        return dx * dx + dy * dy <= radius * radius;
    }
}
