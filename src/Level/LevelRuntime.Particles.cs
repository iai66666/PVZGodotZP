using System;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;

namespace PVZGodotZP.Level;

/// <summary>
/// Projectile impact particles: original 100 Hz PeaSplat/SnowPeaSplat/PuffSplat simulation,
/// attached to the hit zombie at the local offset used by Zombie::AddParticle.
/// LevelRuntime.cs only calls AdvanceProjectileParticles() and SpawnProjectileHitParticles().
/// </summary>
public sealed partial class LevelRuntime
{
    private readonly ProjectileParticleSystem _projectileParticles = new();
    private readonly PlantingParticleSystem _plantingParticles = new();
    // r60: runtime-owned projectile trail systems (PuffShroomTrail JSON). The pure state is
    // stepped on the 100 Hz battle clock; LevelScene's ParticleStateLayer only draws RenderItems.
    private readonly List<ProjectileTrailState> _projectileTrails = new();
    private readonly List<ParticleEffectState> _trailStatesView = new();

    /// <summary>Original 100 Hz impact particle pool (pure simulation; LevelScene draws RenderItems).</summary>
    public ProjectileParticleSystem ProjectileParticles => _projectileParticles;
    /// <summary>Original PARTICLE_PLANTING pool (Board::DoPlantingEffects at grid+(41,74)).</summary>
    public PlantingParticleSystem PlantingParticles => _plantingParticles;
    // r116: original PARTICLE_PLANTING_POOL systems (Board::DoPlantingEffects on a pool square).
    // Pure presentation state stepped on the 100 Hz battle clock; no board RNG draw is consumed.
    // r118: original Board::Update (Board.cpp:5804-5809): when Background == BACKGROUND_3_POOL
    // and mPoolSparklyParticleID == NULL, AddPvzpParticle(450, 295, MakeRenderOrder(GROUND, 2, 0),
    // PARTICLE_POOL_SPARKLY). The system's lifetime is short (SystemDuration unset -> the
    // ParticleDuration roll), so the original re-adds it on the next tick after it dies.
    private readonly List<ParticleEffectState> _poolSparklyParticles = new();
    public IReadOnlyList<ParticleEffectState> PoolSparklyParticles => _poolSparklyParticles;
    public int PoolSparklySpawns { get; private set; }

    private readonly List<ParticleEffectState> _poolPlantingParticles = new();
    public IReadOnlyList<ParticleEffectState> PoolPlantingParticles => _poolPlantingParticles;
    public int PoolPlantingSpawned { get; private set; }
    public float PoolPlantingLastX { get; private set; }
    public float PoolPlantingLastY { get; private set; }
    public int PoolPlantingLastRow { get; private set; }
    /// <summary>r116: Board::Update mPoolEffect->mPoolCounter, incremented once per 100 Hz tick
    /// while a pool stage is active. Presentation-only; never part of saves/RNG/hashes.</summary>
    public int PoolEffectCounter { get; private set; }
    /// <summary>Live PuffShroomTrail systems (attached, then FadeOut after the projectile dies).</summary>
    public IReadOnlyList<ParticleEffectState> ProjectileTrails => _trailStatesView;
    public int ProjectileTrailsSpawned { get; private set; }
    public int ProjectileTrailCrossFades { get; private set; }
    public int ActiveProjectileTrailCount => _projectileTrails.Count;

    /// <summary>ProjectileInitialize PUFF branch: AddPvzpParticle(mPosX+13,mPosY+13,..., TRAIL)
    /// then AttachParticle. The JSON system key/offset come from the projectile definition.
    /// </summary>
    private void SpawnProjectileTrail(BattleProjectile projectile)
    {
        if (projectile.Definition.TrailParticle is not { Length: > 0 } name)
            return;
        if (!ParticleCatalog.TryGet(name, out var definition))
        {
            GD.PushWarning($"projectile '{projectile.ProjectileId}' trail particle '{name}' not found");
            return;
        }
        var state = new ParticleEffectState(definition,
            projectile.X + projectile.Definition.TrailOffsetX, projectile.Y + projectile.Definition.TrailOffsetY,
            unchecked((uint)projectile.Id * 2654435761u ^ (uint)(BattleTick + 1) * 2246822519u ^ 0x9417A55u));
        _projectileTrails.Add(new ProjectileTrailState { ProjectileId = projectile.Id, State = state });
        _trailStatesView.Add(state);
        ProjectileTrailsSpawned++;
    }

    /// <summary>R89 REVIEW26-MECH-01 / Projectile::ConvertToPea 1223-1231 calls AttachmentDie on
    /// the old SnowPea trail BEFORE converting to plain PEA. AttachmentDie(PARTICLE) calls
    /// ParticleSystemDie: immediate delete, NOT AttachmentCrossFade/FadeOut. Remove every trail
    /// associated with this numeric projectile Id and kill its live particles at the conversion tick.</summary>
    private void KillProjectileTrail(int projectileId)
    {
        var removed = false;
        for (var i = _projectileTrails.Count - 1; i >= 0; i--)
        {
            var trail = _projectileTrails[i];
            if (trail.ProjectileId != projectileId)
                continue;
            trail.State.KillImmediately();
            _projectileTrails.RemoveAt(i);
            removed = true;
        }
        if (!removed)
            return;
        _trailStatesView.Clear();
        foreach (var trail in _projectileTrails)
            _trailStatesView.Add(trail.State);
    }

    /// <summary>Projectile::Die PUFF branch: AttachmentCrossFade(mAttachmentID, "FadeOut") then
    /// detach. The trail stops spawning and its live particles fade over the JSON crossFadeDuration.
    /// </summary>
    private void DetachProjectileTrail(int projectileId)
    {
        foreach (var trail in _projectileTrails)
        {
            if (trail.ProjectileId != projectileId || trail.Detached)
                continue;
            trail.Detached = true;
            // R90 REVIEW27-VIS-01: source EffectSystem::Update skips attachments during
            // the hit tick; AttachmentCrossFade only arms FadeOut here. Record the detach
            // tick so this tick's trailing AdvanceProjectileTrails does not Step it.
            trail.DetachedAtBattleTick = BattleTick;
            if (trail.State.TriggerCrossFade("FadeOut"))
                ProjectileTrailCrossFades++;
            break;
        }
    }

    private void ClearProjectileTrails()
    {
        _projectileTrails.Clear();
        _trailStatesView.Clear();
    }

    /// <summary>r116: pool-square planting splash from the embedded ParticleCatalog
    /// ('planting_pool', original compiled/particles/PlantingPool.xml decoded by r116).</summary>
    private void SpawnPoolPlantingParticle(float x, float y, int row)
    {
        if (!ParticleCatalog.TryGet("planting_pool", out var definition))
        {
            GD.PushWarning("PARTICLE_PLANTING_POOL missing from ParticleCatalog (planting_pool)");
            return;
        }
        // Deterministic presentation seed (does not touch the shared board Mt19937).
        var seed = unchecked((uint)(BattleTick + 1) * 2654435761u ^
            (uint)(row * 7919 + PoolPlantingSpawned) * 2246822519u ^ 0x504C4F4Fu);
        var state = new ParticleEffectState(definition, x, y, seed);
        _poolPlantingParticles.Add(state);
        PoolPlantingSpawned++;
        PoolPlantingLastX = x;
        PoolPlantingLastY = y;
        PoolPlantingLastRow = row;
        GD.Print($"LEVEL pool planting particle name={state.Name} x={x:F1} y={y:F1} row={row} " +
                 $"updates={state.Updates} spawned={state.TotalSpawned} live={state.LiveParticleCount}");
    }

    /// <summary>r118: the original perpetual pool sparkle system (PARTICLE_POOL_SPARKLY).
    /// Presentation-only deterministic seed; no shared board RNG draw is consumed.
    /// Position/render order are the source values: (450,295), GROUND row 2 offset 0.</summary>
    private void AdvancePoolSparkly()
    {
        if (Plan.Terrain != TerrainKind.Pool)
            return;
        // r118: Board::Update only steps pool mPoolEffect/mPoolSparkly while mIceTrapCounter == 0.
        // The freeze must stop the water animation AND the sparkle particles for the same window.
        if (_boardIceTrapCounter > 0)
            return;
        for (var i = _poolSparklyParticles.Count - 1; i >= 0; i--)
        {
            var state = _poolSparklyParticles[i];
            state.Step();
            if (state.Finished)
                _poolSparklyParticles.RemoveAt(i);
        }
        if (_poolSparklyParticles.Count == 0 &&
            ParticleCatalog.TryGet("pool_sparkly", out var definition))
        {
            var seed = unchecked(0x504F4F4Cu ^ (uint)(PoolSparklySpawns + 1) * 2654435761u);
            _poolSparklyParticles.Add(new ParticleEffectState(definition, 450f, 295f, seed));
            PoolSparklySpawns++;
        }
    }

    private void AdvancePoolPlantingParticles()
    {
        if (_poolPlantingParticles.Count == 0)
            return;
        for (var i = _poolPlantingParticles.Count - 1; i >= 0; i--)
        {
            var state = _poolPlantingParticles[i];
            state.Step();
            if (state.Finished)
                _poolPlantingParticles.RemoveAt(i);
        }
    }

    /// <summary>One 100 Hz update of every trail: attached systems follow the projectile centre
    /// (original AttachmentUpdateAndMove(mPos)); detached ones keep stepping their FadeOut.
    /// </summary>
    private void AdvanceProjectileTrails()
    {
        if (_projectileTrails.Count == 0)
            return;
        var removed = false;
        for (var i = _projectileTrails.Count - 1; i >= 0; i--)
        {
            var trail = _projectileTrails[i];
            if (!trail.Detached)
            {
                BattleProjectile? owner = null;
                foreach (var projectile in _projectiles)
                {
                    if (projectile.Id == trail.ProjectileId)
                    {
                        owner = projectile;
                        break;
                    }
                }
                if (owner is null)
                {
                    trail.Detached = true;
                    trail.DetachedAtBattleTick = BattleTick;
                    if (trail.State.TriggerCrossFade("FadeOut"))
                        ProjectileTrailCrossFades++;
                }
                else
                {
                    // R89: source Projectile::Update → AttachmentUpdateAndMove calls
                    // Attachment::Update (Step with old centre, spawning at old centre) THEN
                    // SetPosition/SystemMove. With DONT_FOLLOW bit5 the old/new particles do not
                    // move with the emitter, so the snow crystals form a trailing wake behind it.
                    trail.State.Step();
                    if (!trail.State.Finished)
                    {
                        var targetX = owner.X + owner.Definition.TrailOffsetX;
                        var targetY = owner.Y + owner.Definition.TrailOffsetY;
                        trail.State.Translate(targetX - trail.State.CenterX, targetY - trail.State.CenterY);
                    }
                    if (trail.State.Finished)
                    {
                        _projectileTrails.RemoveAt(i);
                        removed = true;
                    }
                    continue;
                }
            }
            // R90 REVIEW27-VIS-01 / R92 REVIEW28-MECH-01: a trail detached during this tick's
            // projectile hit/expiry must not have its SOURCE emitter advanced at the tail of
            // the same tick. Source EffectSystem runs at tick head while the attachment is
            // still active; after Projectile::Die's AttachmentCrossFade+AttachmentDetach,
            // Projectile::Update's AttachmentUpdateAndMove returns immediately (ID NULL).
            // TriggerCrossFade itself already modelled the target's arm-tick Update (age1).
            // Subsequent ticks hit+1..hit+49 advance target age2..50; hit+50 Update deletes
            // the target/emitter (source system mDead hit+51 is a separate upstream lifetime;
            // this port's Finished/removal is hit+50).
            // Do not move AdvanceProjectileTrails or disturb attached Step→Translate order.
            if (trail.DetachedAtBattleTick == BattleTick)
                continue;
            trail.State.Step();
            if (trail.State.Finished)
            {
                _projectileTrails.RemoveAt(i);
                removed = true;
            }
        }
        if (removed)
        {
            _trailStatesView.Clear();
            foreach (var trail in _projectileTrails)
                _trailStatesView.Add(trail.State);
        }
    }

    public int ProjectileHitCount { get; private set; }
    public ProjectileHitRecord? LastProjectileHit { get; private set; }

    private void AdvanceProjectileParticles()
    {
        if (_projectileParticles.ActiveEffects > 0)
        {
            // The real bridge owns a handle -> ActorState dictionary. Resolve attached splat
            // anchors through it instead of asking SnapshotActors() once per active effect:
            // SnapshotActors validates every actor field on each call (O(actors * effects * tick)).
            if (Bridge is ActorSceneBridge sceneBridge)
                _projectileParticles.FollowAnchors(handle => ResolveParticleAnchor(sceneBridge, handle));
            else if (Bridge is IActorCombatBridge combat)
                _projectileParticles.FollowAnchors(handle => ResolveParticleAnchor(combat, handle));
        }

        _projectileParticles.Advance();
    }

    private static (float X, float Y)? ResolveParticleAnchor(ActorSceneBridge bridge, long handle)
    {
        if (bridge.TryGetActorState((int)handle) is { IsZombie: true, IsAlive: true } zombie)
            return (zombie.X, zombie.Y);
        return null;
    }

    private static (float X, float Y)? ResolveParticleAnchor(IActorCombatBridge combat, long handle)
    {
        foreach (var snapshot in combat.SnapshotActors())
        {
            if (snapshot.IsZombie && snapshot.IsAlive && snapshot.Handle == (int)handle)
                return (snapshot.X, snapshot.Y);
        }

        return null;
    }

    /// <summary>
    /// Projectile::DoImpact branch for a zombie hit. The original does not spawn the splat at
    /// the culled projectile point: it calls theZombie-&gt;AddAttachedParticle with local
    /// (+~45, clamp 20..100), which is why the pea looks like it hits the zombie body.
    /// </summary>
    private void SpawnProjectileHitParticles(BattleProjectile projectile, float projectileX, ActorSnapshot zombie)
    {
        // R150 P45: DoImpact MELON adds PARTICLE_MELONSPLASH and WINTERMELON adds
        // PARTICLE_WINTERMELON at lastPos+(30,30), renderOrder+1, on both direct and ground
        // impact (independent of splat kind). R167: MELON was missing entirely (only WINTER_MELON
        // was reported); the impact system is chosen by the melon definition's chill payload.
        if (projectile.Definition.Family == ProjectileFamily.Melon)
            ReportOwnerParticle(projectile.OwnerHandle,
                projectile.ChillTicks > 0 ? "wintermelonimpact" : "melonimpact",
                (projectile is LobbedProjectile wl ? wl.LastX : projectileX) + 30f,
                (projectile is LobbedProjectile wl2 ? wl2.LastWorldY : projectile.Y) + 30f,
                RowBandZ.Projectile(projectile.Row) + 1); // R151 V5: projectile mRenderOrder+1
        var kind = projectile.SplatKind;
        if (kind == ProjectileSplatKind.None)
            return;

        // Projectile.cpp 911-931: aPosY = aSplatPosY - theZombie->mY, then clamp(20,100),
        // and Zombie::AddAttachedParticle is relative to the zombie mPosY. ActorSnapshot.Y
        // is that live logical mPosY (R119: Board::GetPosYBasedOnRow(mX+40,row)-30, following
        // the roof slope). Rebuilding a board row origin without the +40/-30 lost 30 px and
        // made low attached splats (e.g. CABBAGE on the roof) clamp to the wrong Y.
        var zombieOriginY = zombie.Y;
        var splatFromX = projectile is LobbedProjectile lob ? lob.LastX : projectileX;
        var splatFromY = projectile is LobbedProjectile lob2 ? lob2.LastWorldY : projectile.Y;
        // R167 Projectile.cpp 904-911: the attached splat local offsets depend on pool-walking
        // phases (+60 Y) and MOTION_BACKWARDS (-80 X).
        var poolWalking = false;
        if (Bridge is ActorSceneBridge sceneBridge && sceneBridge.TryGetActorState(zombie.Handle) is { } zstate)
            poolWalking = zstate.SnorkelPhase == SnorkelPhase.WalkingInPool ||
                          zstate.DolphinPhase == DolphinRiderPhase.WalkingInPool;
        var (splatX, splatY) = ProjectileHitParticles.ZombieAttachedPosition(
            kind, splatFromX, splatFromY, zombie.X, zombieOriginY,
            lobbed: projectile.Motion == ProjectileMotionKind.Lobbed,
            backwards: projectile.Motion == ProjectileMotionKind.Backwards,
            poolWalking: poolWalking);
        _projectileParticles.Spawn(kind, splatX, splatY, projectile.Row,
            zombie.Handle, zombie.X, zombie.Y);
        ProjectileHitCount++;
        LastProjectileHit = new ProjectileHitRecord(projectile.Id, projectile.ProjectileId, projectileX,
            zombie.X, splatX, splatY, projectile.Row);
        if (CombatTrace.Enabled)
            GD.Print($"LEVEL projectile hit id={projectile.Id} type={projectile.ProjectileId} " +
                     $"pX={projectileX:F1} zX={zombie.X:F1} splat=({splatX:F1},{splatY:F1}) row={projectile.Row}");
    }

    /// <summary>Projectile::DoImpact else-branch (no zombie): world-space splat at mPos+12.</summary>
    private void SpawnProjectileHitParticles(BattleProjectile projectile, float projectileX)
    {
        if (projectile.Definition.Family == ProjectileFamily.Melon)
            ReportOwnerParticle(projectile.OwnerHandle,
                projectile.ChillTicks > 0 ? "wintermelonimpact" : "melonimpact",
                (projectile is LobbedProjectile wl ? wl.LastX : projectileX) + 30f,
                (projectile is LobbedProjectile wl2 ? wl2.LastWorldY : projectile.Y) + 30f,
                RowBandZ.Projectile(projectile.Row) + 1); // R151 V5: projectile mRenderOrder+1
        var kind = projectile.SplatKind;
        if (kind == ProjectileSplatKind.None)
            return;
        var worldX = projectile is LobbedProjectile lob ? lob.LastX : projectileX;
        var worldY = projectile is LobbedProjectile lob2 ? lob2.LastWorldY : projectile.Y;
        var (splatX, splatY) = ProjectileHitParticles.WorldPosition(kind, worldX, worldY);
        _projectileParticles.Spawn(kind, splatX, splatY, projectile.Row);
    }
}

/// <summary>
/// Original PARTICLE_PLANTING (compiled/particles/Planting.xml, 1.0.0.1051).
/// Pure deterministic 100 Hz simulation; LevelScene only draws RenderItems.
/// Emitter: BOX at the caller's (GridToPixelX+41, GridToPixelY+74), IMAGE_DIRTSMALL
/// (dirtsmall.png 320x80 -> 8 columns x 2 rows of 40x40; row 0), IMAGE_FRAMES=8,
/// mAnimated=0 / no animationRate track -> each particle keeps one random dirt cel.
/// systemDuration=30, spawnMinActive=8 at t=0 (8 particles, no spawnRate), particle
/// duration=30, launchSpeed=300..500 *0.01 = 3..5 px/tick, launchAngle=110..250 deg
/// (0 deg points down: x=sin*a, y=cos*a), radius/box/offset 0, particle fields
/// FRICTION x=y=0.08 (v*=0.92/tick) then ACCELERATION y=8 (vy+=0.08/tick^2),
/// particleScale=0.7..0.9, spinSpeed=-520..520 deg/s *0.01 = +-5.2 deg/tick with
/// PARTICLE_RANDOM_LAUNCH_SPIN (flags=1), systemAlpha=1 until t=0.85 then linear 0
/// at t=1 (source-r6 §9.1 field semantics; r8-fidelity-gaps G). The system's
/// constructor calls Update() once (systemAge -1 -> 0) and spawns the 8 particles,
/// each of which also performs one immediate UpdateParticle (age 0 -> 1); subsequent
/// 100 Hz Advance calls tick it again, and it is retired on the 30th Advance.
/// </summary>
public sealed class PlantingParticleSystem
{
    public const int SystemDurationTicks = 30;
    public const int ParticleDurationTicks = 30;
    public const int ParticlesPerEffect = 8;
    public const int CelWidth = 40;
    public const int CelHeight = 40;
    public const int CelCount = 8;
    public const string TextureName = "dirtsmall.png";

    private sealed class PlantingParticle
    {
        public float X;
        public float Y;
        public float VelocityX;
        public float VelocityY;
        public float Spin;
        public float SpinSpeedUnit;
        public float ScaleUnit;
        public float TimeValue;
        public int Age;
        public int Cel;
    }

    private sealed class PlantingEffect
    {
        public int Age;
        public int Row;
        public bool Dead;
        public readonly List<PlantingParticle> Particles = new();
    }

    private readonly List<PlantingEffect> _effects = new();
    private readonly List<ProjectileParticleSprite> _render = new();
    private readonly Mt19937 _rng;
    private bool _renderDirty = true;

    public PlantingParticleSystem(uint seed = 0x504C414Eu) => _rng = new Mt19937(seed);

    /// <summary>Number of PARTICLE_PLANTING systems spawned since the last Clear().</summary>
    public int SpawnedEffects { get; private set; }
    /// <summary>Total dirt particles created (8 per spawned effect).</summary>
    public int TotalParticlesSpawned { get; private set; }
    public int ActiveEffects => _effects.Count;
    public float LastSpawnX { get; private set; }
    public float LastSpawnY { get; private set; }
    public int LastSpawnRow { get; private set; }
    public int ActiveParticles
    {
        get
        {
            var count = 0;
            foreach (var effect in _effects)
                count += effect.Particles.Count;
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
        TotalParticlesSpawned = 0;
    }

    /// <summary>PvzpParticleInitializeFromDef: the constructor performs the first Update().</summary>
    public void Spawn(float x, float y, int row = 0)
    {
        var effect = new PlantingEffect { Row = row };
        LastSpawnX = x;
        LastSpawnY = y;
        LastSpawnRow = row;
        _effects.Add(effect);
        SpawnedEffects++;
        for (var i = 0; i < ParticlesPerEffect; i++)
            SpawnParticle(effect, x, y, i, ParticlesPerEffect);
        TotalParticlesSpawned += ParticlesPerEffect;
        _renderDirty = true;
    }

    /// <summary>Advance every live effect by one original 100 Hz update and retire dead systems.</summary>
    public void Advance()
    {
        for (var i = _effects.Count - 1; i >= 0; i--)
        {
            var effect = _effects[i];
            effect.Age++;
            if (effect.Age >= SystemDurationTicks)
            {
                // PvzpParticleEmitter::Update: age >= duration sets aDie, deletes the
                // held particles (age 30 >= 30) and then DeleteNonCrossFading removes
                // anything spawned in that same final UpdateSpawning pass.
                effect.Dead = true;
                effect.Particles.Clear();
                _effects.RemoveAt(i);
                continue;
            }

            foreach (var particle in effect.Particles)
                UpdateParticle(particle);
            // spawnMinActive is 8 for every t and no particle is removed before the
            // system dies, so UpdateSpawning has nothing more to add after t=0.
        }
        _renderDirty = true;
    }

    private void SpawnParticle(PlantingEffect effect, float x, float y, int index, int count)
    {
        _ = index;
        _ = count;
        // PvzpParticleEmitter::SpawnParticle: launchSpeedInterp and launchAngleInterp are
        // independent uniform [0,1] draws; the emitter is a zero-size BOX at (x,y).
        var launchSpeed = (300f + (float)_rng.NextFloatRange(200f)) * 0.01f;
        var launchAngle = (110f + (float)_rng.NextFloatRange(140f)) * (MathF.PI / 180f);
        var cel = _rng.NextBelow(CelCount); // mAnimated=0 -> random fixed cel
        var spin = (float)_rng.NextFloatRange(MathF.Tau); // PARTICLE_RANDOM_LAUNCH_SPIN (1)
        var particle = new PlantingParticle
        {
            X = x,
            Y = y,
            VelocityX = MathF.Sin(launchAngle) * launchSpeed,
            VelocityY = MathF.Cos(launchAngle) * launchSpeed,
            Spin = spin,
            // particleSpinSpeed -520..520 -> *0.01 deg per update; particleScale 0.7..0.9.
            SpinSpeedUnit = (float)_rng.NextFloatRange(1f),
            ScaleUnit = (float)_rng.NextFloatRange(1f),
            Cel = cel,
            Age = 0,
            TimeValue = 0f,
        };
        effect.Particles.Add(particle);
        UpdateParticle(particle); // SpawnParticle ends with UpdateParticle(aParticle)
    }

    private static void UpdateParticle(PlantingParticle particle)
    {
        var t = particle.Age / (float)(ParticleDurationTicks - 1);
        particle.TimeValue = t;
        // particleFields order from Planting.json: FIELD_FRICTION (0.08,0.08) then
        // FIELD_ACCELERATION (x empty=0, y=8 -> +0.08 px/tick), then position += velocity.
        particle.VelocityX *= 1f - 0.08f;
        particle.VelocityY *= 1f - 0.08f;
        particle.VelocityY += 0.01f * 8f;
        particle.X += particle.VelocityX;
        particle.Y += particle.VelocityY;
        var spinSpeed = (-520f + 1040f * particle.SpinSpeedUnit) * 0.01f;
        particle.Spin += spinSpeed * (MathF.PI / 180f);
        particle.Age++;
    }

    private static float SystemAlpha(float t)
    {
        // systemAlpha track: 1.0 at t=0.85 -> 0.0 at t=1.0 (linear); 1 before.
        if (t <= 0.85f)
            return 1f;
        return Math.Clamp(1f - (t - 0.85f) / 0.15f, 0f, 1f);
    }

    private void RebuildRenderItems()
    {
        _renderDirty = false;
        _render.Clear();
        foreach (var effect in _effects)
        {
            if (effect.Dead || effect.Age < 0 || effect.Age >= SystemDurationTicks)
                continue;
            var systemTime = effect.Age / (float)(SystemDurationTicks - 1);
            var systemAlpha = SystemAlpha(systemTime);
            if (systemAlpha <= 0f)
                continue;
            foreach (var particle in effect.Particles)
            {
                if (particle.TimeValue >= 1f)
                    continue;
                var scale = 0.7f + 0.2f * particle.ScaleUnit;
                _render.Add(new ProjectileParticleSprite(TextureName,
                    particle.Cel * CelWidth, 0, CelWidth, CelHeight,
                    particle.X, particle.Y, scale, particle.Spin, systemAlpha, effect.Row));
            }
        }
    }
}


/// <summary>Observable hit evidence for self-tests and the dev 30/60/144 harness.</summary>
public readonly record struct ProjectileHitRecord(
    int Id,
    string ProjectileId,
    float ProjectileX,
    float ZombieX,
    float SplatX,
    float SplatY,
    int Row);

/// <summary>r60 internal bookkeeping for one runtime-owned projectile trail particle system.</summary>
internal sealed class ProjectileTrailState
{
    public int ProjectileId;
    public ParticleEffectState State = null!;
    public bool Detached;
    /// <summary>R90: BattleTick at which Detach/CrossFade was armed; skip the same-tick tail Step.</summary>
    public int DetachedAtBattleTick = -1;
}
