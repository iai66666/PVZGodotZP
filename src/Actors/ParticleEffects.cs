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
/// Implements the full 1051 emitter set (PvzpParticle.cpp 329-471, 1051 ConstEnums.h 372-379):
/// EMITTER_CIRCLE(0), EMITTER_BOX(1), EMITTER_BOX_PATH(2), EMITTER_CIRCLE_PATH(3) and
/// EMITTER_CIRCLE_EVEN_SPACING(4); particle fields FRICTION/ACCELERATION/VELOCITY (+ basic
/// others), random or aligned launch spin, fixed/animated cels, all color/alpha/scale/spin
/// tracks. Cross-fades are the reference model: PvzpParticleSystem::CrossFade creates one
/// target emitter per source emitter; particle-level onDuration transitions create the named
/// target emitter and blend the target render params from the cross-fade source; the full
/// render-param set (colour/alpha/scale/stretch/spin/position) is lerped, not alpha only.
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
        // v1.1.0 (PvzpParticle mCrossFadeDuration / mCrossFadeParticleID): a source particle
        // being cross-faded out has CrossFadeDuration>0 (it is held on its last frame and is
        // NOT drawn); a target particle points at the source it fades from. Owner is only used
        // to remove a source immediately from its emitter when the target dies (source
        // DeleteParticle cascade, PvzpParticle.cpp 775-787).
        public EmitterState? Owner;
        public int CrossFadeDuration;
        public ParticleRuntime? CrossFadeSource;
        public bool Deleted;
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
        /// <summary>PvzpParticleEmitter::mCrossFadeEmitterID / mEmitterCrossFadeCountDown:
        /// emitter-level cross-fade target and its remaining ticks (ParticleSystem::CrossFade).</summary>
        public EmitterState? CrossFadeTarget;
        public int CrossFadeCountDown;
    }

    private readonly ParticleSystemDefinition _definition;
    private readonly List<EmitterState> _emitters = new();
    private readonly Mt19937 _rng;
    private int _nextParticleUid;

    public ParticleEffectState(ParticleSystemDefinition definition, float x, float y, uint seed)
    {
        _definition = definition ?? throw new ArgumentNullException(nameof(definition));
        _rng = new Mt19937(seed);
        CenterX = x;
        CenterY = y;
        foreach (var emitterDef in definition.Emitters)
        {
            // PvzpParticleInitializeFromDef 263-277: every emitter whose definition declares a
            // crossFadeDuration is a cross-fade TARGET and is not created at system spawn; it
            // is allocated on demand by CrossFade / CrossFadeParticleToName. (The old port also
            // required SystemDuration to be unset; 1051 checks crossFadeDuration alone.)
            if (emitterDef.CrossFadeDuration.IsSet)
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
            emitter.CrossFadeTarget = null;
            emitter.CrossFadeCountDown = 0;
        }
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
                total += CountAlive(emitter.Particles);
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
        // PvzpParticleSystem::Update 727-742: walk the emitter list; an emitter appended by an
        // onDuration target creation during the walk is reached in the same pass (the source
        // linked list is extended at its tail). The guard only protects against a malformed
        // self-referential OnDuration definition.
        for (int i = 0, guard = 0; i < _emitters.Count && guard < 4096; i++, guard++)
        {
            var emitter = _emitters[i];
            if (!emitter.Dead)
                UpdateEmitter(emitter);
        }
        Updates++;
        var anyAlive = false;
        foreach (var emitter in _emitters)
        {
            if (emitter.Def.CrossFadeDuration.IsSet && CountAlive(emitter.Particles) > 0)
            {
                anyAlive = true;
                break;
            }
            // A source emitter whose cross-fade target already died is finished for lifetime
            // purposes even though its own Update (which clears the cascaded sources and marks
            // Dead) only runs on the next tick. This keeps the trail system's Finished at
            // hit+50 (the previous port's validated FadeOut lifetime; source emitter mDead
            // would be hit+51 upstream).
            if (!emitter.Dead && !(emitter.CrossFadeTarget is { Dead: true } && CountAlive(emitter.Particles) == 0))
            {
                anyAlive = true;
                break;
            }
        }
        if (!anyAlive)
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
        // PvzpParticleEmitter::Update 807-818: emitter-level cross-fade countdown and a dead
        // cross-fade target both force the emitter to die this tick.
        if (e.CrossFadeCountDown > 0)
        {
            e.CrossFadeCountDown--;
            if (e.CrossFadeCountDown == 0)
                die = true;
        }
        if (e.CrossFadeTarget is not null && e.CrossFadeTarget.Dead)
            die = true;
        e.TimeValue = e.Duration > 1 ? e.Age / (float)(e.Duration - 1) : 0f;
        // PvzpParticleEmitter::Update (PvzpParticle.cpp:820-831): system fields are applied
        // BEFORE particle updates/spawning so a particle spawned this tick already uses the
        // moved emitter centre (mSystemCenter).
        UpdateSystemFields(e);
        for (var i = e.Particles.Count - 1; i >= 0; i--)
        {
            var p = e.Particles[i];
            if (p.Deleted) continue;
            if (!UpdateParticle(e, p))
                DeleteParticle(p);
        }
        Compact(e);
        // PvzpParticleEmitter::UpdateSpawning 676-703: when this emitter cross-fades to a
        // target emitter, all spawn data is taken from that primary emitter.
        UpdateSpawning(e);
        Compact(e);
        if (die)
        {
            // DeleteNonCrossFading 705-715: only particles that are not cross-fading sources
            // survive the emitter's death; deleting a target cascades to its source.
            foreach (var p in e.Particles)
            {
                if (!p.Deleted && p.CrossFadeDuration <= 0)
                    DeleteParticle(p);
            }
            Compact(e);
            if (CountAlive(e.Particles) == 0)
            {
                e.Dead = true;
                return;
            }
        }
        e.LastTimeValue = e.TimeValue;
    }

    private bool UpdateParticle(EmitterState e, ParticleRuntime p)
    {
        if (p.Age >= p.Duration)
        {
            // PvzpParticleEmitter::UpdateParticle 636-646: PARTICLE_PARTICLE_LOOPS (bit 4,
            // Zombie_seaweed flags 25) wins; otherwise a cross-fade source holds the last
            // frame; otherwise onDuration transitions into the named target emitter, and only
            // a missing/failed name deletes the particle. Cross-fade sources keep the shared
            // update below: they are NOT frozen before their own lifetime ends (R93).
            if (Bit(e.Def.ParticleFlags, 4))
                p.Age = 0;
            else if (p.CrossFadeDuration > 0)
                p.Age = p.Duration - 1;
            else if (string.IsNullOrEmpty(e.Def.OnDuration) ||
                     !CrossFadeParticleToName(e, p, e.Def.OnDuration))
                return false;
        }
        if (p.CrossFadeSource is not null && p.CrossFadeSource.Deleted)
            return false; // cross-fade source is gone; delete the target too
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
        // PvzpParticleEmitter::UpdateSpawning 676-703: during an emitter-level cross-fade the
        // primary spawning emitter is the target, so spawn rate/min/max/launched and their
        // track evaluation come from the target definition (FadeOut has rate 0 -> no new
        // trail particles after AttachmentCrossFade). Accumulator/count stay on this emitter.
        var primary = e.CrossFadeTarget ?? e;
        var def = primary.Def;
        e.SpawnAccum += SystemTrack(primary, 0) * 0.01f;
        var spawnCount = (int)e.SpawnAccum;
        e.SpawnAccum -= spawnCount;
        var active = CountAlive(e.Particles);
        var spawnMinActive = (int)SystemTrack(primary, 1);
        if (spawnMinActive >= 0 && spawnCount < spawnMinActive - active)
            spawnCount = spawnMinActive - active;
        var spawnMaxActive = (int)SystemTrack(primary, 2);
        if (spawnMaxActive >= 0 && spawnCount > spawnMaxActive - active)
            spawnCount = spawnMaxActive - active;
        if (def.SpawnMaxLaunched.IsSet)
        {
            var maxLaunched = (int)SystemTrack(primary, 3);
            if (spawnCount > maxLaunched - e.ParticlesSpawned)
                spawnCount = maxLaunched - e.ParticlesSpawned;
        }
        for (var i = 0; i < spawnCount; i++)
        {
            var particle = SpawnParticle(e, i, spawnCount);
            if (e.CrossFadeTarget is { } target)
                CrossFadeParticle(e, particle, target);
        }
    }

    private ParticleRuntime SpawnParticle(EmitterState e, int index, int spawnCount)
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
        // 1051 ConstEnums.h 372-379: 2 = EMITTER_BOX_PATH, 3 = EMITTER_CIRCLE_PATH,
        // 4 = EMITTER_CIRCLE_EVEN_SPACING (the old port tested 2 for circle path, which both
        // mis-handled real type-3 emitters and left BOX_PATH without a position branch).
        if (def.EmitterTypeId == 3) // EMITTER_CIRCLE_PATH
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
        if (def.EmitterTypeId == 0 || def.EmitterTypeId == 3 || def.EmitterTypeId == 4)
        { // EMITTER_CIRCLE / CIRCLE_PATH / CIRCLE_EVEN_SPACING (PvzpParticle.cpp 382-392)
            var radius = def.EmitterRadius.Evaluate(e.TimeValue, Unit());
            posX = MathF.Sin(launchAngle) * radius;
            posY = MathF.Cos(launchAngle) * radius;
        }
        else if (def.EmitterTypeId == 1) // EMITTER_BOX (PvzpParticle.cpp 393-400)
        {
            posX = def.EmitterBoxX.Evaluate(e.TimeValue, Unit());
            posY = def.EmitterBoxY.Evaluate(e.TimeValue, Unit());
        }
        else if (def.EmitterTypeId == 2) // EMITTER_BOX_PATH (PvzpParticle.cpp 401-434)
        {
            var pathPosition = def.EmitterPath.Evaluate(e.TimeValue, e.TrackInterp[4]);
            var minX = def.EmitterBoxX.Evaluate(e.TimeValue, 0f);
            var maxX = def.EmitterBoxX.Evaluate(e.TimeValue, 1f);
            var minY = def.EmitterBoxY.Evaluate(e.TimeValue, 0f);
            var maxY = def.EmitterBoxY.Evaluate(e.TimeValue, 1f);
            var distanceX = maxX - minX;
            var distanceY = maxY - minY;
            var pathPos = pathPosition * (distanceY + distanceX + distanceY + distanceX);
            if (pathPos < distanceY)
            {
                posX = minX;
                posY = minY + pathPos;
            }
            else if (pathPos < distanceY + distanceX)
            {
                posX = minX + (pathPos - distanceY);
                posY = maxY;
            }
            else if (pathPos < distanceY + distanceX + distanceY)
            {
                posX = maxX;
                posY = maxY - (pathPos - distanceY - distanceX);
            }
            else
            {
                posX = maxX - (pathPos - distanceY - distanceX - distanceY);
                posY = minY;
            }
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
        p.Owner = e;
        e.Particles.Add(p);
        e.ParticlesSpawned++;
        UpdateParticle(e, p); // PvzpParticleEmitter::SpawnParticle ends with UpdateParticle
        return p;
    }

    /// <summary>
    /// Collect the draw list: PvzpParticleEmitter::GetRenderParams + DrawParticle + RenderParticle
    /// (PvzpParticle.cpp 854-1027). Cross-fade sources (CrossFadeDuration &gt; 0) are not drawn;
    /// their targets draw with every render parameter blended from the source to the target
    /// (colour/alpha/scale/stretch/spin/position). A target emitter without its own image draws
    /// the source particle's image/frame/clips with the blended parameters.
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
            foreach (var p in e.Particles)
            {
                if (p.Deleted || p.CrossFadeDuration > 0)
                    continue; // cross-fade source particles are not drawn (DrawParticle 1031)
                // DrawParticle 1048-1054: a target emitter with no image of its own renders the
                // cross-fade source particle's image/frame/clips with the blended params.
                var drawEmitter = e;
                var drawParticle = p;
                if (string.IsNullOrEmpty(e.Def.Image) &&
                    p.CrossFadeSource is { Deleted: false } source && source.Owner is { } sourceEmitter)
                {
                    drawEmitter = sourceEmitter;
                    drawParticle = source;
                }
                var def = drawEmitter.Def;
                // r114: PARTICLE_FULLSCREEN (bit 9 = 512) emitters are FillRect(0,0,800,600) overlays
                // in the original kernel, never world-space quads. Shipped data has exactly two
                // (doom.DoomFlash, ice_trap.IceFlash). They are painted by LevelScene's gated
                // full-screen flash layer (ExplosionFlashRules); skip them here so the old
                // 1600px white quad is gone and ExplosionFlashEnabled=OFF leaves zero flash pixels.
                // Slot's own particle layer passes true to draw SpawnLevelAward's screen_flash.
                if (!includeFullscreen && (def.ParticleFlags & 512) != 0)
                    continue;
                var rp = ComputeRenderParams(e, p);
                if (rp.Alpha <= 0.001f)
                    continue;
                int frame;
                if (def.AnimationRate.IsSet)
                    frame = Math.Clamp((int)(drawParticle.AnimationTime * def.ImageFrames), 0, Math.Max(0, def.ImageFrames - 1));
                else if (def.Animated != 0)
                    frame = Math.Clamp((int)(drawParticle.TimeValue * def.ImageFrames), 0, Math.Max(0, def.ImageFrames - 1));
                else
                    frame = drawParticle.ImageFrame;
                items.Add(new ParticleRenderItem
                {
                    ImageSymbol = def.Image,
                    X = rp.PosX,
                    Y = rp.PosY,
                    SpinRadians = rp.Spin,
                    ScaleX = rp.Scale,
                    ScaleY = rp.Scale * rp.Stretch,
                    Red = rp.Red,
                    Green = rp.Green,
                    Blue = rp.Blue,
                    Alpha = rp.Alpha,
                    Frame = frame,
                    ImageCol = def.ImageCol,
                    ImageRow = def.ImageRow,
                    Additive = (def.ParticleFlags & 256) != 0,
                    ClipTop = ReadParticleTrack(drawEmitter, drawParticle, ParticleSlot.ClipTop),
                    ClipBottom = ReadParticleTrack(drawEmitter, drawParticle, ParticleSlot.ClipBottom),
                    ClipLeft = ReadParticleTrack(drawEmitter, drawParticle, ParticleSlot.ClipLeft),
                    ClipRight = ReadParticleTrack(drawEmitter, drawParticle, ParticleSlot.ClipRight),
                });
            }
        }
    }

    private struct RenderParams
    {
        public float Red, Green, Blue, Alpha, Scale, Stretch, Spin, PosX, PosY;
        public bool RedSet, GreenSet, BlueSet, AlphaSet, ScaleSet, StretchSet, SpinSet, PosSet;
    }

    /// <summary>PvzpParticleEmitter::GetRenderParams 854-948. A channel counts as "set" when
    /// the system track or the particle track exists (so cross-fade blending can prefer a
    /// defined source value over an undefined target default). Cross-fade targets recurse into
    /// their source and lerp the whole parameter set (not just alpha).</summary>
    private RenderParams ComputeRenderParams(EmitterState e, ParticleRuntime p)
    {
        var def = e.Def;
        var r = new RenderParams
        {
            RedSet = def.SystemRed.IsSet || def.ParticleRed.IsSet,
            GreenSet = def.SystemGreen.IsSet || def.ParticleGreen.IsSet,
            BlueSet = def.SystemBlue.IsSet || def.ParticleBlue.IsSet,
            AlphaSet = def.SystemAlpha.IsSet || def.ParticleAlpha.IsSet,
            ScaleSet = def.ParticleScale.IsSet || ScaleOverride != 1f,
            StretchSet = def.ParticleStretch.IsSet,
            SpinSet = def.ParticleSpinSpeed.IsSet || def.ParticleSpinAngle.IsSet ||
                      Bit(def.ParticleFlags, 0) || Bit(def.ParticleFlags, 1),
            PosSet = def.ParticleFields.Count > 0 || def.EmitterRadius.IsSet || def.EmitterOffsetX.IsSet ||
                     def.EmitterOffsetY.IsSet || def.EmitterBoxX.IsSet || def.EmitterBoxY.IsSet,
        };
        var sysRed = SystemTrack(e, 5);
        var sysGreen = SystemTrack(e, 6);
        var sysBlue = SystemTrack(e, 7);
        var sysAlpha = SystemTrack(e, 8);
        var sysBrightness = SystemTrack(e, 9);
        var brightness = ReadParticleTrack(e, p, ParticleSlot.Brightness) * sysBrightness;
        r.Red = ReadParticleTrack(e, p, ParticleSlot.Red) * sysRed * brightness;
        r.Green = ReadParticleTrack(e, p, ParticleSlot.Green) * sysGreen * brightness;
        r.Blue = ReadParticleTrack(e, p, ParticleSlot.Blue) * sysBlue * brightness;
        r.Alpha = ReadParticleTrack(e, p, ParticleSlot.Alpha) * sysAlpha * brightness;
        r.PosX = p.X;
        r.PosY = p.Y;
        r.Scale = ReadParticleTrack(e, p, ParticleSlot.Scale) * ScaleOverride;
        r.Stretch = ReadParticleTrack(e, p, ParticleSlot.Stretch);
        r.Spin = p.Spin;
        if (p.CrossFadeSource is { Deleted: false } source && source.Owner is { } sourceEmitter)
        {
            var src = ComputeRenderParams(sourceEmitter, source);
            var denom = source.CrossFadeDuration - 1;
            var fraction = denom <= 0 ? 1f : p.Age / (float)denom;
            r.Red = CrossFadeLerp(src.Red, r.Red, src.RedSet, r.RedSet, fraction);
            r.Green = CrossFadeLerp(src.Green, r.Green, src.GreenSet, r.GreenSet, fraction);
            r.Blue = CrossFadeLerp(src.Blue, r.Blue, src.BlueSet, r.BlueSet, fraction);
            r.Alpha = CrossFadeLerp(src.Alpha, r.Alpha, src.AlphaSet, r.AlphaSet, fraction);
            r.Scale = CrossFadeLerp(src.Scale, r.Scale, src.ScaleSet, r.ScaleSet, fraction);
            r.Stretch = CrossFadeLerp(src.Stretch, r.Stretch, src.StretchSet, r.StretchSet, fraction);
            r.Spin = CrossFadeLerp(src.Spin, r.Spin, src.SpinSet, r.SpinSet, fraction);
            r.PosX = CrossFadeLerp(src.PosX, r.PosX, src.PosSet, r.PosSet, fraction);
            r.PosY = CrossFadeLerp(src.PosY, r.PosY, src.PosSet, r.PosSet, fraction);
            r.RedSet |= src.RedSet;
            r.GreenSet |= src.GreenSet;
            r.BlueSet |= src.BlueSet;
            r.AlphaSet |= src.AlphaSet;
            r.ScaleSet |= src.ScaleSet;
            r.StretchSet |= src.StretchSet;
            r.SpinSet |= src.SpinSet;
            r.PosSet |= src.PosSet;
        }
        return r;
    }

    /// <summary>CrossFadeLerp 845-852.</summary>
    private static float CrossFadeLerp(float from, float to, bool fromSet, bool toSet, float fraction)
    {
        if (!fromSet)
            return to;
        if (!toSet)
            return from;
        return from + (to - from) * fraction;
    }

    /// <summary>PvzpParticleEmitter::CrossFadeParticleToName 615-634: onDuration. Find the named
    /// emitter definition, allocate+initialize a target emitter at this emitter's centre (its
    /// constructor draws the same random values as PvzpEmitterInitialize), append it to the
    /// live emitter list, then cross-fade this particle into it.</summary>
    private bool CrossFadeParticleToName(EmitterState fromEmitter, ParticleRuntime particle, string emitterName)
    {
        ParticleEmitterDefinition? targetDef = null;
        foreach (var candidate in _definition.Emitters)
        {
            if (string.Equals(candidate.Name, emitterName, StringComparison.OrdinalIgnoreCase))
            {
                targetDef = candidate;
                break;
            }
        }
        if (targetDef is null)
            return false;
        var targetEmitter = CreateEmitter(targetDef, fromEmitter.CenterX, fromEmitter.CenterY);
        _emitters.Add(targetEmitter);
        return CrossFadeParticle(fromEmitter, particle, targetEmitter);
    }

    /// <summary>PvzpParticleEmitter::CrossFadeParticle 744-773: spawn the target particle first
    /// (same tick SpawnParticle ends with UpdateParticle -> target age1 / timeValue0); the
    /// cross-fade duration is the source emitter's remaining countdown when present, otherwise
    /// a fresh Rand(1) evaluation of the TARGET's crossFadeDuration track at the SOURCE emitter
    /// time. When the target definition's particleDuration track is unset the target's duration
    /// inherits that cross-fade duration. The target links back to its source for rendering and
    /// source cascade deletion.</summary>
    private bool CrossFadeParticle(EmitterState fromEmitter, ParticleRuntime particle, EmitterState toEmitter)
    {
        if (particle.CrossFadeDuration > 0)
            return false;
        if (!toEmitter.Def.CrossFadeDuration.IsSet)
            return false;
        var toParticle = SpawnParticle(toEmitter, 0, 1);
        int duration;
        if (fromEmitter.CrossFadeCountDown > 0)
            duration = fromEmitter.CrossFadeCountDown;
        else
        {
            duration = (int)toEmitter.Def.CrossFadeDuration.Evaluate(fromEmitter.TimeValue, Unit());
            if (duration < 1)
                duration = 1;
        }
        particle.CrossFadeDuration = duration;
        if (!toEmitter.Def.ParticleDuration.IsSet)
            toParticle.Duration = duration;
        toParticle.CrossFadeSource = particle;
        return true;
    }

    /// <summary>PvzpParticleEmitter::DeleteParticle 775-787: deleting a cross-fade target also
    /// deletes its source particle immediately. Deleted particles are skipped by updates and
    /// rendering and compacted out at the end of each emitter update.</summary>
    private void DeleteParticle(ParticleRuntime particle)
    {
        if (particle.Deleted)
            return;
        if (particle.CrossFadeSource is { } source)
        {
            particle.CrossFadeSource = null;
            DeleteParticle(source);
        }
        particle.Deleted = true;
    }

    private static void Compact(EmitterState e)
    {
        if (e.Particles.Count == 0)
            return;
        var write = 0;
        for (var i = 0; i < e.Particles.Count; i++)
        {
            var p = e.Particles[i];
            if (p.Deleted) continue;
            e.Particles[write++] = p;
        }
        if (write < e.Particles.Count)
            e.Particles.RemoveRange(write, e.Particles.Count - write);
    }

    private static int CountAlive(List<ParticleRuntime> particles)
    {
        var alive = 0;
        for (var i = 0; i < particles.Count; i++)
            if (!particles[i].Deleted) alive++;
        return alive;
    }

    /// <summary>
    /// Original AttachmentCrossFade(mAttachmentID, emitterName) → PvzpParticleSystem::CrossFade
    /// (PvzpParticle.cpp 1201-1233). For every live emitter whose definition is not the named
    /// target definition: allocate+initialize a target emitter at the source emitter's centre
    /// (PvzpEmitterInitialize consumes its own 10 track-interp draws and runs its first Update),
    /// append it to the live list, then CrossFadeEmitter: roll Rand(1) for the countdown from
    /// the TARGET's crossFadeDuration track evaluated at the SOURCE emitter's time, set the
    /// target's systemDuration to the countdown when it has no systemDuration track (FadeOut),
    /// and cross-fade every current source particle into the target. Target particles are
    /// created by CrossFadeParticle (SpawnParticle → UpdateParticle) on this same hit tick, so
    /// each target particle is age1/timeValue0 at arm time while its alpha time starts at 0.
    /// The hit tick itself is not Stepped by the trail caller (R90); hit+1..hit+49 advance
    /// target age2..50 and hit+50 deletes the target/emitter (and cascades the sources), which
    /// matches the reference's 50-tick FadeOut lifetime without a separate hold counter.
    /// </summary>
    public bool TriggerCrossFade(string emitterName)
    {
        if (Finished)
            return false;
        ParticleEmitterDefinition? fadeDef = null;
        foreach (var def in _definition.Emitters)
        {
            if (string.Equals(def.Name, emitterName, StringComparison.OrdinalIgnoreCase))
            {
                fadeDef = def;
                break;
            }
        }
        if (fadeDef is null || !fadeDef.CrossFadeDuration.IsSet)
            return false;
        // Snapshot the current emitter count: newly appended target emitters use fadeDef and
        // would be skipped by the source definition check anyway.
        var existing = _emitters.Count;
        for (var i = 0; i < existing; i++)
        {
            var emitter = _emitters[i];
            if (ReferenceEquals(emitter.Def, fadeDef))
                continue;
            if (emitter.CrossFadeCountDown > 0)
                continue;
            var target = CreateEmitter(fadeDef, emitter.CenterX, emitter.CenterY);
            _emitters.Add(target);
            // CrossFadeEmitter 1176-1199.
            var duration = (int)fadeDef.CrossFadeDuration.Evaluate(emitter.TimeValue, Unit());
            if (duration < 1)
                duration = 1;
            emitter.CrossFadeCountDown = duration;
            emitter.CrossFadeTarget = target;
            if (!fadeDef.SystemDuration.IsSet)
                target.Duration = emitter.CrossFadeCountDown;
            for (var j = 0; j < emitter.Particles.Count; j++)
            {
                var particle = emitter.Particles[j];
                if (particle.Deleted || particle.CrossFadeDuration > 0)
                    continue;
                CrossFadeParticle(emitter, particle, target);
            }
        }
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
