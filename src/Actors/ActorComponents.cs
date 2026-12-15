using System;
using System.Collections.Generic;
using PVZGodotZP.Core;

namespace PVZGodotZP.Actors;

/// <summary>
/// Generic, data-driven actor components. No per-plant/per-zombie class is allowed:
/// behaviour differences come from JSON parameters and projectile ids.
/// </summary>
public static class ActorComponentFactory
{
    public static IActorComponent? Create(ComponentDefinition definition, ActorDefinition actor, ActorCatalog catalog)
    {
        return definition.Type.ToLowerInvariant() switch
        {
            "health" => new HealthComponent(),
            "armor" => new ArmorComponent(definition),
            "shooter" => new ShooterComponent(definition, actor, catalog),
            "sunproducer" => new SunProducerComponent(definition, actor.AttackInterval),
            "fuseexplosion" => new FuseExplosionComponent(definition),
            "proximitymine" => new ProximityMineComponent(definition),
            "meleeconsume" => new MeleeConsumeComponent(definition),
            "walker" => new WalkerComponent(definition, actor),
            "vault" => new VaultComponent(definition),
            _ => null,
        };
    }
}

/// <summary>Body health is owned by <see cref="ActorInstance"/>; this component marks the actor as damageable.</summary>
public sealed class HealthComponent : IActorComponent
{
    public string Type => "health";
    public void OnSpawn(ActorInstance actor, ActorContext context) { }
    public void Tick(ActorInstance actor, ActorContext context) { }
}

public sealed class ArmorComponent : IActorComponent
{
    private readonly int _helmet;
    private readonly int _shield;

    public ArmorComponent(ComponentDefinition definition)
    {
        _helmet = definition.GetInt("helmetHealth", 0);
        _shield = definition.GetInt("shieldHealth", 0);
    }

    public string Type => "armor";

    public void OnSpawn(ActorInstance actor, ActorContext context)
    {
        actor.HelmetMaxHealth = _helmet;
        actor.HelmetHealth = _helmet;
        actor.ShieldMaxHealth = _shield;
        actor.ShieldHealth = _shield;
    }

    public void Tick(ActorInstance actor, ActorContext context) { }
}

public sealed class ShooterComponent : IActorComponent
{
    private readonly ProjectileDefinition _projectile;
    private readonly ShootDefinition? _shoot;
    private readonly int _burstCount;
    private readonly bool _nocturnal;
    // Local 1.0.0.1051: Plant::PlantInitialize 0x45DCB9..0x45DCE7 copies mLaunchRate from
    // the plant definition table at 0x69F2B0 (entry size 36, field +0x1C); entry 0
    // (PEASHOOTER) holds 0x96 = 150. Its +0x18 flag is 1, so Plant::Update calls
    // UpdateShooter 0x45F8A0 (0x4633F6), NOT the sun-producer routine 0x45F9A0.
    private readonly int _launchRate;
    private readonly int _launchResetJitter;
    // Repeater's second shot is fired by UpdateShooter when mLaunchCounter reaches 25
    // (0x45F935..0x45F975: cmp [esi+0x58],0x19; seedType 7). The counter resets to
    // 150-Rand(15), so the gap after the first launch is reset-25 = 111..125 ticks,
    // not the old fixed 125-tick burst timer.
    private readonly int _secondaryLaunchCounter;

    public ShooterComponent(ComponentDefinition definition, ActorDefinition actor, ActorCatalog catalog)
    {
        _projectile = catalog.GetProjectile(actor.Projectile);
        _shoot = actor.Shoot;
        _burstCount = Math.Max(1, definition.GetInt("burstCount", 1));
        _nocturnal = definition.GetBool("nocturnal", false);
        _launchRate = Math.Max(1, definition.GetInt("launchRate", actor.AttackInterval));
        _launchResetJitter = Math.Max(1, definition.GetInt("launchResetJitter", 15));
        _secondaryLaunchCounter = _shoot is { SecondaryStartDelayTicks: > 0 }
            ? Math.Max(1, _launchRate - _shoot.SecondaryStartDelayTicks)
            : 0;
    }

    public string Type => "shooter";

    public void OnSpawn(ActorInstance actor, ActorContext context)
    {
        // Plant::PlantInitialize 0x45DEAD..0x45DEEA: every shooter that is not a sun
        // producer rolls mLaunchCounter = Rand(mLaunchRate + 1) -> 0..150 for P_01.
        // (The halved first interval belongs to plant types 1/0x29/9, the sun producers
        // handled by UpdateProductionPlant 0x45F9A0; it is not the shooter path.)
        actor.AttackCooldown = _shoot is null ? 0 : context.Rng.NextBelow(_launchRate + 1);
        actor.ProjectileDefinition = _projectile;
        actor.ShotActive = false;
        actor.ShotTick = 0;
        actor.ShotFrame = 0f;
        actor.ShotReleasePending = false;
    }

    public void Tick(ActorInstance actor, ActorContext context)
    {
        if (_nocturnal && !context.IsNight)
        {
            actor.Sleeping = true;
            return;
        }

        actor.Sleeping = false;

        if (_shoot is null)
        {
            TickLegacy(actor, context);
            return;
        }

        // Plant::Update 0x46323E calls UpdateShooting (mShootingCounter--) BEFORE
        // UpdateShooter (0x45F8A0, mLaunchCounter--). Advance the running shot animation
        // first so its release is ordered exactly like the source.
        if (actor.ShotActive)
            AdvanceShot(actor, context);

        // Plant::UpdateShooter 0x45F8A9..0x45F8CA:
        //     mLaunchCounter--;
        //     if (mLaunchCounter <= 0) mLaunchCounter = mLaunchRate - Rand(15);
        // The counter resets whether or not a target exists and consumes Rand(15) on
        // every expiry; mLaunchRate=150 -> every reset is 136..150 ticks.
        actor.AttackCooldown--;
        if (actor.AttackCooldown <= 0)
        {
            actor.AttackCooldown = _launchRate - context.Rng.NextBelow(_launchResetJitter);
            actor.BurstRemaining = 0;
            // 0x45F90F..0x45F917: default FindTargetAndFire(this, board, 0). @0x45EF10
            // returns false without starting anything when the row has no target.
            if (!actor.ShotActive && context.Host.TryGetZombieTarget(actor, out _))
                StartShot(actor, context);
            return;
        }

        // 0x45F935..0x45F975: when mLaunchCounter reaches 25 a Repeater fires its
        // second shot (seedType 7/0x34), SplitPea its secondary pea (seedType 0x1c).
        if (_secondaryLaunchCounter > 0 && actor.BurstRemaining > 0 &&
            actor.AttackCooldown == _secondaryLaunchCounter &&
            !actor.ShotActive && context.Host.TryGetZombieTarget(actor, out _))
        {
            actor.BurstRemaining--;
            StartShot(actor, context, secondary: true);
        }
    }

    /// <summary>Legacy interval fallback for data-only shooters without a Shoot contract.</summary>
    private void TickLegacy(ActorInstance actor, ActorContext context)
    {
        if (actor.AttackCooldown > 0)
            actor.AttackCooldown--;
        if (actor.AttackCooldown > 0)
            return;
        if (!context.Host.TryGetZombieTarget(actor, out _))
            return;
        FireImmediate(actor, context);
        actor.AttackCooldown = Math.Max(1, actor.Definition.AttackInterval);
    }

    private void StartShot(ActorInstance actor, ActorContext context, bool secondary = false)
    {
        if (_shoot is null)
        {
            // Legacy/data-only shooters with no animation contract keep the old fallback.
            FireImmediate(actor, context);
            actor.AttackCooldown = actor.Definition.AttackInterval;
            return;
        }

        actor.ShotActive = true;
        actor.ShotTick = 0;
        actor.ShotFrame = 0f;
        actor.ShotReleasePending = false;
        // FindTargetAndFire only starts the shooting animation/counter; it does not
        // touch mLaunchCounter. The cadence counter is owned by the UpdateShooter block.
        if (!secondary && _burstCount > 1)
            actor.BurstRemaining = _burstCount - 1;
        context.Report(ActorEventType.ShotStarted, 0, _shoot.Counter, 0, 0, actor.X, actor.Y);
    }

    private void AdvanceShot(ActorInstance actor, ActorContext context)
    {
        if (_shoot is null)
            return;

        actor.ShotTick++;
        actor.ShotFrame = actor.ShotTick * _shoot.Rate / 100f;
        if (!actor.ShotReleasePending && actor.ShotFrame >= _shoot.FireFrame)
        {
            actor.ShotReleasePending = true;
            context.Report(ActorEventType.ShotFrameReached, 0, actor.ShotTick, (int)(actor.ShotFrame * 100f), 0,
                actor.X + actor.MuzzleLocalX, actor.Y + actor.MuzzleLocalY);
        }

        if (actor.ShotReleasePending && !actor.VisualBound)
        {
            ActorSimulation.ReleaseShot(actor, context.Host, actor.MuzzleLocalX, actor.MuzzleLocalY);
        }
    }

    private void FireImmediate(ActorInstance actor, ActorContext context)
    {
        var x = actor.X + actor.MuzzleLocalX;
        var y = actor.Y + actor.MuzzleLocalY;
        context.Host.SpawnProjectileRequest(actor, _projectile, x, y, actor.Row, 1);
        context.Report(ActorEventType.Shot, 0, 0, 0, 0, x, y);
        context.Cue(CueFor(_projectile));
    }

    internal static string CueFor(ProjectileDefinition projectile) =>
        projectile.Id switch
        {
            "PUFF" => "puff",
            "SNOW_PEA" => "snow_pea",
            _ => "throw",
        };
}

/// <summary>
/// Local 1.0.0.1051 Plant::PlantInitialize 0x45DEAD..0x45DEDA: MakesSun (seed 1/0x29/0x9)
/// rolls Rand(launchRate/2 - 299) + 300 for the FIRST production only (P_02: 300..1250).
/// Plant::UpdateProductionPlant 0x45F9A0: decrement mLaunchCounter; while <=100 set
/// mEatenFlashCountdown=max(old, linear(100..0 -> 0..100)) (the additive production glow, last
/// 1.00 s); at <=0 reset to (launchRate-150)+Rand(151), play FOLEY_SPAWN_SUN (throw.ogg),
/// then AddCoin(mX, mY, COIN_SUN, COIN_MOTION_FROM_PLANT): Sun reanim centre is +30,+30.
/// </summary>
public sealed class SunProducerComponent : IActorComponent
{
    private readonly int _minTicks;
    private readonly int _maxTicks;
    private readonly int _firstMinTicks;
    private readonly int _firstMaxTicks;
    private readonly int _productionGlowTicks;
    private readonly int _value;
    private readonly float _sunOffsetX;
    private readonly float _sunOffsetY;

    public SunProducerComponent(ComponentDefinition definition, int launchRateTicks = 0)
    {
        _minTicks = definition.GetInt("intervalMinTicks", 2350);
        _maxTicks = Math.Max(_minTicks, definition.GetInt("intervalMaxTicks", 2500));
        // Original first counter for MakesSun is 300 + Rand(launchRate/2 - 299).
        // Keep overrides explicit so the generic component also serves later sun producers.
        var originalFirstMax = launchRateTicks > 0 ? launchRateTicks / 2 : _maxTicks;
        _firstMinTicks = Math.Max(1, definition.GetInt("initialMinTicks", 300));
        _firstMaxTicks = Math.Max(_firstMinTicks, definition.GetInt("initialMaxTicks", originalFirstMax));
        _productionGlowTicks = Math.Max(0, definition.GetInt("productionGlowTicks", 100));
        _value = definition.GetInt("sunValue", 25);
        _sunOffsetX = definition.GetFloat("sunOffsetX", SunCoinRules.SunCenterOffset);
        _sunOffsetY = definition.GetFloat("sunOffsetY", SunCoinRules.SunCenterOffset);
    }

    public string Type => "sunProducer";

    public void OnSpawn(ActorInstance actor, ActorContext context)
    {
        actor.StateTimer = context.Rng.NextRange(_firstMinTicks, _firstMaxTicks + 1);
    }

    public void Tick(ActorInstance actor, ActorContext context)
    {
        actor.StateTimer--;
        // Original 0x45FA60..: only counter < 101 enters the glow branch. PvzpAnimateCurve(
        // 100,0,counter,0,100,LINEAR) = 100 - counter; max() lets an eaten flash coexist.
        if (_productionGlowTicks > 0 && actor.StateTimer < _productionGlowTicks + 1)
        {
            var glow = Math.Clamp(_productionGlowTicks - actor.StateTimer, 0, _productionGlowTicks);
            if (glow > actor.EatenFlashCountdown)
                actor.EatenFlashCountdown = glow;
        }
        if (actor.StateTimer > 0)
            return;

        // Original order: reset counter (Rand(151)) BEFORE AddCoin's three random draws.
        actor.StateTimer = context.Rng.NextRange(_minTicks, _maxTicks + 1);
        var sunX = actor.X + _sunOffsetX;
        var sunY = actor.Y + _sunOffsetY;
        context.Host.SunRequest(actor, _value, sunX, sunY);
        context.Report(ActorEventType.SunProduced, 0, _value, 0, 0, sunX, sunY);
        // Local routine also calls 0x453630 (FOLEY_SPAWN_SUN = SOUND_THROW, pitch range 10);
        // this task wires the original glow/pop motion and leaves that foley cue for the audio pass.
    }
}

/// <summary>
/// Generic fused-detonation contract (r24). Evidence: PlantInitialize EN 1.0.0.1051 0x45db60
/// (ghidra_s1314_plants.txt:436-442) and DoSpecial 0x4666a0 (ghidra_s1314_plant2.txt:33-52):
/// in-play plant sets countdown=100, plays anim_explode as PLAY_ONCE_AND_HOLD, plays
/// FOLEY_REVERSE_EXPLOSION; every 100 Hz tick decrements the countdown (FUN_00464410), and at
/// zero DoSpecial plays FOLEY_CHERRYBOMB + FOLEY_JUICY, calls
/// KillAllZombiesInRadius(mRow, mX+40, mY+40, 115, 1, burn=true, flags), adds PARTICLE_POWIE
/// at (mX+40, mY+40) on RENDER_LAYER_TOP, shakes the board, then Die() on the same tick.
/// All geometry, cues and the particle name are component params in actors.json; this class
/// never inspects the actor / legacy / level id.
/// </summary>
public sealed class FuseExplosionComponent : IActorComponent
{
    private readonly int _fuseTicks;
    private readonly int _damage;
    private readonly float _centerOffsetX;
    private readonly float _centerOffsetY;
    private readonly float _radiusPixels;
    private readonly int _rowSpan;
    private readonly string _fuseCue;
    private readonly List<string> _detonationCues;
    private readonly int _legacyRadiusColumns;
    private bool _detonated;

    public FuseExplosionComponent(ComponentDefinition definition)
    {
        _fuseTicks = Math.Max(1, definition.GetInt("fuseTicks", 100));
        _damage = definition.GetInt("damage", 1800);
        _centerOffsetX = definition.GetFloat("centerOffsetX", 40f);
        _centerOffsetY = definition.GetFloat("centerOffsetY", 40f);
        _radiusPixels = Math.Max(0f, definition.GetFloat("radiusPixels", 115f));
        _rowSpan = Math.Max(0, definition.GetInt("rowSpan", 1));
        _fuseCue = definition.GetString("fuseCue", string.Empty);
        _detonationCues = definition.GetStringList("detonationCues");
        // Only used by legacy IActorHost implementations that do not override the pixel overload.
        _legacyRadiusColumns = Math.Max(0, (int)MathF.Round(_radiusPixels / 80f) - 1);
    }

    public string Type => "fuseExplosion";
    public int FuseTicks => _fuseTicks;
    public float RadiusPixels => _radiusPixels;
    public int RowSpan => _rowSpan;
    public bool Detonated => _detonated;

    public void OnSpawn(ActorInstance actor, ActorContext context)
    {
        actor.StateTimer = _fuseTicks;
        _detonated = false;
        // PlantInitialize: only in-play plants play the reverse-explosion fuse foley; previews
        // and AI-disabled actors stay silent and never tick this component.
        if (!actor.IsPreview && actor.AiEnabled && _fuseCue.Length > 0)
            context.Cue(_fuseCue);
    }

    public void Tick(ActorInstance actor, ActorContext context)
    {
        if (_detonated)
            return;
        actor.StateTimer--;
        if (actor.StateTimer > 0)
            return;
        _detonated = true;
        var centerX = actor.X + _centerOffsetX;
        var centerY = actor.Y + _centerOffsetY;
        foreach (var cue in _detonationCues)
        {
            if (cue.Length > 0)
                context.Cue(cue);
        }
        var spec = new ExplosionSpec(actor.Handle, _damage, centerX, centerY, _radiusPixels, _rowSpan,
            actor.Row, _legacyRadiusColumns, _rowSpan);
        context.Host.ExplosionRequest(actor, in spec);
        // Report drives the presentation Powie particle (State.Definition's detonationParticle)
        // before RequestRemove; the particle node is parented beside the actor and outlives it.
        context.Report(ActorEventType.Explosion, 0, _damage, (int)MathF.Round(_radiusPixels), _rowSpan, centerX, centerY);
        actor.RequestRemove();
    }
}

public sealed class ProximityMineComponent : IActorComponent
{
    private readonly int _armTicks;
    private readonly float _triggerRadiusX;
    private readonly int _damage;
    private readonly int _radiusColumns;
    private readonly int _radiusRows;

    public ProximityMineComponent(ComponentDefinition definition)
    {
        _armTicks = Math.Max(1, definition.GetInt("armTicks", 1500));
        _triggerRadiusX = definition.GetFloat("triggerRadiusX", 80f);
        _damage = definition.GetInt("damage", 1800);
        _radiusColumns = definition.GetInt("radiusColumns", 0);
        _radiusRows = definition.GetInt("radiusRows", 0);
    }

    public string Type => "proximityMine";

    public void OnSpawn(ActorInstance actor, ActorContext context)
    {
        actor.State = 0;
        actor.StateTimer = _armTicks;
    }

    public void Tick(ActorInstance actor, ActorContext context)
    {
        if (actor.State == 0)
        {
            actor.StateTimer--;
            if (actor.StateTimer <= 0)
                actor.State = 1;
            return;
        }

        if (!context.Host.TryGetZombieTarget(actor, out var target))
            return;
        if (Math.Abs(target.X - actor.X) > _triggerRadiusX)
            return;

        context.Host.ExplosionRequest(actor, _damage, _radiusColumns, _radiusRows);
        context.Report(ActorEventType.Explosion, target.Handle, _damage, _radiusColumns, _radiusRows, actor.X, actor.Y);
        actor.RequestRemove();
    }
}

public sealed class MeleeConsumeComponent : IActorComponent
{
    private readonly int _biteTicks;
    private readonly int _digestTicks;
    private readonly float _rangeX;

    public MeleeConsumeComponent(ComponentDefinition definition)
    {
        _biteTicks = Math.Max(1, definition.GetInt("biteTicks", 30));
        _digestTicks = Math.Max(1, definition.GetInt("digestTicks", 4200));
        _rangeX = definition.GetFloat("rangeX", 100f);
    }

    public string Type => "meleeConsume";

    public void OnSpawn(ActorInstance actor, ActorContext context)
    {
        actor.State = 0;
        actor.StateTimer = 0;
        actor.TargetHandle = 0;
    }

    public void Tick(ActorInstance actor, ActorContext context)
    {
        switch (actor.State)
        {
            case 0:
            {
                if (!context.Host.TryGetZombieTarget(actor, out var target))
                    return;
                if (target.X - actor.X > _rangeX || target.X < actor.X)
                    return;
                actor.TargetHandle = target.Handle;
                actor.State = 1;
                actor.StateTimer = _biteTicks;
                return;
            }
            case 1:
            {
                actor.StateTimer--;
                if (actor.StateTimer > 0)
                    return;
                if (context.Host.TryGetZombieTarget(actor, out var target) && target.Handle == actor.TargetHandle)
                {
                    context.Host.ChompRequest(actor, target);
                    context.Report(ActorEventType.Chomp, target.Handle, 0, 0, 0, target.X, target.Y);
                }

                actor.TargetHandle = 0;
                actor.State = 2;
                actor.StateTimer = _digestTicks;
                return;
            }
            case 2:
            {
                actor.StateTimer--;
                if (actor.StateTimer <= 0)
                    actor.State = 0;
                return;
            }
        }
    }
}

public sealed class VaultComponent : IActorComponent
{
    public VaultComponent(ComponentDefinition definition)
    {
        DurationTicks = Math.Max(1, definition.GetInt("durationTicks", 60));
        LandOffsetX = Math.Max(1, definition.GetInt("landOffsetX", 100));
    }

    public int DurationTicks { get; }
    public int LandOffsetX { get; }
    public string Type => "vault";
    public void OnSpawn(ActorInstance actor, ActorContext context) { }
    public void Tick(ActorInstance actor, ActorContext context) { }
}

public sealed class WalkerComponent : IActorComponent
{
    private static readonly float[] DefaultEatTimedEvents = { 0.14f, 0.68f };
    private static readonly float[] PoleVaultEatTimedEvents = { 0.38f, 0.80f };
    private readonly int _eatIntervalTicks;
    private readonly int _eatDamage;
    private readonly float _speedMin;
    private readonly float _speedMax;
    private readonly WalkDefinition? _walk;
    private VaultComponent? _vault;

    public WalkerComponent(ComponentDefinition definition, ActorDefinition actorDefinition)
    {
        _speedMin = definition.GetFloat("speedMin", 0.3f);
        _speedMax = definition.GetFloat("speedMax", _speedMin);
        _eatIntervalTicks = Math.Max(1, definition.GetInt("eatIntervalTicks", 4));
        _eatDamage = definition.GetInt("eatDamage", 4);
        _walk = actorDefinition.Walk;
    }

    public string Type => "walker";

    public void OnSpawn(ActorInstance actor, ActorContext context)
    {
        _vault = actor.GetComponent<VaultComponent>();
        PickRandomSpeed(actor, context.Host);

        actor.GaitDriven = _walk is not null;
        if (_walk is not null && !actor.IsPreview)
        {
            RollWalkAnimation(actor, context.Host);
        }
        actor.WalkFrameCursor = 0f;
        actor.WalkFrame = 0;
        actor.WalkRateFps = _walk?.AnimRateFps(actor.Speed, actor.WalkAnimation) ?? 0f;
        actor.WalkDeltaX = 0f;
        actor.Phase = ActorPhase.Walking;
    }

    public void Tick(ActorInstance actor, ActorContext context)
    {
        if (actor.Phase is ActorPhase.Dying or ActorPhase.Dead)
            return;

        if (actor.Phase == ActorPhase.Vaulting)
        {
            actor.X += actor.VaultSpeed;
            actor.Y = context.Host.GetRowY(actor.Row);
            actor.VaultTicks--;
            if (actor.VaultTicks <= 0)
            {
                actor.Phase = ActorPhase.Walking;
                actor.Vaulted = true;
            }

            return;
        }

        if (actor.Phase == ActorPhase.Attacking)
        {
            actor.WalkDeltaX = 0f;
            if (!context.Host.TryGetPlantTarget(actor, out var food))
            {
                // Zombie::StopEating -> StartWalkAnim(20): PickRandomSpeed() again and
                // Rand(2)==0 → anim_walk2 / else anim_walk. The walk clip and speed are
                // re-rolled every time a zombie resumes walking after a meal, so one
                // zombie visibly alternates between the two source gaits.
                if (_walk is not null)
                {
                    PickRandomSpeed(actor, context.Host);
                    RollWalkAnimation(actor, context.Host);
                    actor.WalkRateFps = _walk.AnimRateFps(actor.Speed, actor.WalkAnimation);
                }
                actor.Phase = ActorPhase.Walking;
                actor.WalkFrame = 0;
                actor.WalkFrameCursor = 0f;
                actor.EatAnimTime = 0f;
                actor.EatAnimLastTime = -1f;
                return;
            }

            // A headless zombie keeps playing the eating loop until the bleed roll in
            // ActorSimulation.Step finishes it. It cannot chew: no damage, chew sound or
            // plant flash is emitted after the head is gone.
            if (actor.HeadDropped)
            {
                AdvanceEatReanim(actor);
                return;
            }

            actor.AttackCooldown--;
            if (actor.AttackCooldown <= 0)
            {
                // Zombie::EatPlant (DAMAGE_PER_EAT=4 on a 4-tick chew cadence): Eaten marks
                // the plant-side feedback (mRecentlyEatenCountdown=50; gulp on death).
                context.Host.DamageRequest(actor, food, _eatDamage, DamageKind.Eaten);
                context.Report(ActorEventType.Damaged, food.Handle, _eatDamage, 0, 0, food.X, food.Y);
                actor.AttackCooldown = _eatIntervalTicks;
            }
            // Source order inside Zombie::Update: UpdatePlaying/UpdateEating -> Animate
            // (0x52BCA0, checks the already-completed reanim interval) -> UpdateReanim
            // (0x52C310 -> 0x471BC0, advances normalized mAnimTime by rate*0.01/N).
            CheckEatTimedEvents(actor, context);
            AdvanceEatReanim(actor);
            return;
        }

        var chilled = actor.ChilledTicks > 0;
        var factor = chilled ? actor.ChillSpeedFactor : 1f;
        var frameBefore = actor.WalkFrame;
        if (_walk is not null)
        {
            // Source UpdateAnimSpeed: mVelX * (frameCount/distance) * 47 / scale;
            // ApplyAnimRate halves the rate when chilled. UpdateWalking samples the same
            // _ground frame pair the body reanim is on, so world X and the rendered
            // (count-1-interval) loop stay together without an extra held last frame.
            var rate = _walk.AnimRateFps(actor.Speed, actor.WalkAnimation) * (chilled ? 0.5f : 1f);
            actor.WalkRateFps = rate;
            AdvanceGait(actor, _walk, rate);
        }
        else
        {
            actor.X -= actor.Speed * factor;
            actor.WalkDeltaX = -actor.Speed * factor;
        }

        actor.Y = context.Host.GetRowY(actor.Row);

        if (!context.Host.TryGetPlantTarget(actor, out var plant))
        {
            actor.Phase = ActorPhase.Walking;
            return;
        }

        // Attack/idle animation switches on the next _ground frame event, not on an
        // arbitrary tick: the walker keeps the current step until the cursor advances.
        var frameEvent = _walk is null || actor.WalkFrame != frameBefore;

        if (_vault is { } vault && !actor.Vaulted)
        {
            if (!frameEvent)
                return;
            actor.Phase = ActorPhase.Vaulting;
            actor.VaultTicks = vault.DurationTicks;
            var targetX = plant.X - vault.LandOffsetX;
            actor.VaultSpeed = (targetX - actor.X) / vault.DurationTicks;
            return;
        }

        if (!frameEvent)
            return;

        // Attack animation starts at its own frame 0; the walker no longer moves while eating.
        actor.Phase = ActorPhase.Attacking;
        actor.AttackCooldown = _eatIntervalTicks;
        actor.EatAnimTime = 0f;
        actor.EatAnimLastTime = -1f;
        actor.WalkFrame = 0;
        actor.WalkFrameCursor = 0f;
        actor.WalkDeltaX = 0f;
        // StartEating (s) -> Animate (mLastFrameTime=-1, nothing fires) -> UpdateReanim:
        // the entry tick advances the eat clip once to .009 and stores mLastFrameTime=0.
        AdvanceEatReanim(actor);
    }

    /// <summary>
    /// Local 1.0.0.1051 Zombie::UpdateAnimSpeed 0x52F050: eating non-special zombies use
    /// mAnimRate 36.0f (0x679558); UpdateReanim->Reanimation::Update adds animRate*0.01/N
    /// to normalized mAnimTime per 100Hz tick. At tick s+1 Animate 0x52BCA0 checks the
    /// interval [last=0, current=.009) completed by tick s; s+16 checks [.135,.144) and
    /// is the first default timed event (.14). Final UpdateReanim then moves to .153.
    /// </summary>
    private static void CheckEatTimedEvents(ActorInstance actor, ActorContext context)
    {
        if (actor.Definition.Reanim is not { EatFrameCount: > 0 } visual)
            return;
        var frames = visual.EatFrameCount;
        if (frames <= 0 || actor.Definition.EatAnimationRateFps <= 0f)
            return;
        var last = actor.EatAnimLastTime;
        var current = actor.EatAnimTime;
        if (last < 0f)
            return; // first Animate after StartEating: mLastFrameTime = -1
        // Normal timed events are 0x67A10C/0x679644 (.14/.68). The vault primitive uses
        // the pole-vaulter clip's 0x67A108/0x679664 = (.38/.80); data selects it by component
        // instead of the legacy zombie type index.
        var fired = false;
        var events = actor.Definition.HasComponent("vault") ? PoleVaultEatTimedEvents : DefaultEatTimedEvents;
        if (current >= last)
        {
            // Normal interval [last, current), inclusive-left/exclusive-right.
            foreach (var threshold in events)
                if (threshold >= last && threshold < current)
                    fired = true;
        }
        else
        {
            // Loop wrap: [last,1) union [0,current).
            foreach (var threshold in events)
                if (threshold >= last || threshold < current)
                    fired = true;
        }
        if (!fired)
            return;
        // AnimateChewSound: FOLEY_CHOMP normally; a Wall-nut/Tall-nut/Pumpkin target selects
        // FOLEY_CHOMP_SOFT. The target's own ChewFeedback data names the cue (no actor id check).
        // FindPlantTarget is evaluated for the cue; on a lethal-chew tick there is no target and
        // the default chomp still plays. AnimateChewEffect refreshes the plant flash to max(old,25).
        var hasFood = context.Host.TryGetPlantTarget(actor, out var food);
        var feedback = hasFood ? food.Definition?.ChewFeedback : null;
        var cue = feedback?.SoundCue is { Length: > 0 } chewCue ? chewCue : "chomp";
        context.Cue(cue);
        // AnimateChewEffect needs a live chew target (FindPlantTarget); on a lethal-chew
        // tick the plant is already gone, so the sound still plays but no ChewEffect is sent.
        if (!hasFood)
            return;
        context.Host.ReportActorEvent(new ActorEvent(
            ActorEventType.ChewEffect, food.Handle, food.ActorId, actor.Handle, 25, 0, 0, food.X, food.Y));
        // AnimateChewEffect (Zombie.cpp:4901-4934): a Wall-nut target also emits
        // PARTICLE_WALLNUT_EAT_SMALL at the eater's mouth on every chew beat (mPosX+37,
        // mPosY+40+bodyY). Target data supplies the system name and emitter offsets.
        if (feedback is { Particle.Length: > 0 })
        {
            context.Host.ReportActorEvent(new ActorEvent(
                ActorEventType.ChewParticle, food.Handle, food.ActorId, actor.Handle, 0, 0, 0,
                actor.X + feedback.EmitterOffsetX, actor.Y + feedback.EmitterOffsetY));
        }
    }

    /// <summary>
    /// Reanimation::Update 0x471BC0: mLastFrameTime = current mAnimTime, then
    /// mAnimTime += mAnimRate * 0.01 / mFrameCount (float32); loop type 0 wraps when
    /// the new time exceeds 1.0. The old time is what next tick's Animate tests.
    /// </summary>
    private static void AdvanceEatReanim(ActorInstance actor)
    {
        if (actor.Definition.Reanim is not { EatFrameCount: > 0 } visual)
            return;
        var frames = visual.EatFrameCount;
        var step = actor.Definition.EatAnimationRateFps * 0.01f / frames;
        if (frames <= 0 || step <= 0f)
            return;
        var current = actor.EatAnimTime;
        actor.EatAnimLastTime = current;
        var next = current + step;
        while (next >= 1f)
            next -= 1f;
        actor.EatAnimTime = next;
    }

    /// <summary>
    /// Zombie::StopEating (0x52f440) -> StartWalkAnim(20): when a zombie is killed while
    /// eating, the original clears mIsEating and rerolls PickRandomSpeed plus Rand(2)
    /// walk clip before PlayDeathAnim draws the death rate/clip. The dying phase prevents
    /// walking afterwards, but the walk values and RNG draw order stay observable.
    /// </summary>
    public void RollStopEatingForDeath(ActorInstance actor, IActorHost host)
    {
        if (_walk is null)
            return;
        PickRandomSpeed(actor, host);
        RollWalkAnimation(actor, host);
        actor.WalkRateFps = _walk.AnimRateFps(actor.Speed, actor.WalkAnimation);
        actor.WalkFrame = 0;
        actor.WalkFrameCursor = 0f;
        actor.WalkDeltaX = 0f;
    }

    /// <summary>Zombie::PickRandomSpeed: RandRangeFloat(speedMin, speedMax), also called by StartWalkAnim.</summary>
    private void PickRandomSpeed(ActorInstance actor, IActorHost host)
    {
        actor.Speed = _speedMax > _speedMin
            ? _speedMin + (float)host.Rng.NextFloatRange(_speedMax - _speedMin)
            : _speedMin;
    }

    /// <summary>
    /// StartWalkAnim's default branch: Rand(2)==0 and anim_walk2 exists → anim_walk2,
    /// else anim_walk. FLAG_ZOMBIE still burns the Rand(2) call (keeps the wave RNG
    /// sequence intact) and forces the anim_walk2 branch.
    /// </summary>
    private void RollWalkAnimation(ActorInstance actor, IActorHost host)
    {
        if (_walk is null)
            return;
        actor.WalkAnimation = _walk.Animation;
        if (string.IsNullOrWhiteSpace(_walk.AlternativeAnimation))
            return;
        var roll = host.Rng.NextBelow(2);
        if (roll == 0 || _walk.ForceAlternative)
            actor.WalkAnimation = _walk.AlternativeAnimation;
    }

    private static void AdvanceGait(ActorInstance actor, WalkDefinition walk, float rateFps)
    {
        var ground = walk.GroundFor(actor.WalkAnimation);
        var span = walk.FrameCount - 1f; // REANIM_LOOP frame-time intervals (GetFrameTime: mFrameCount - 1)
        if (rateFps <= 0f || span <= 0f || ground.Count < walk.FrameCount)
        {
            actor.WalkDeltaX = 0f;
            return;
        }

        // Zombie::UpdateZombieWalking @0x52AA40 -> Reanimation::GetTrackVelocity @0x4738D0:
        // every 100 Hz tick moves by (_ground[after] - _ground[before]) * 0.01 * mAnimRate,
        // times mScaleZombie; no unit conversion (1 reanim unit = 1 board px at scale 1).
        // The frame pair is the pre-tick frame time, exactly as Reanimation::GetTrackVelocity
        // reads GetFrameTime(). Only this per-tick fraction keeps the planted foot still.
        // The platform windows are a slow toe roll, not a hard stop: only 65..68 have a zero
        // delta in the data.
        var frame = Math.Clamp(actor.WalkFrame, 0, walk.FrameCount - 2);
        var deltaX = -(ground[frame + 1] - ground[frame]) * walk.PixelsPerUnit * (rateFps / 100f);

        actor.X += deltaX;
        actor.WalkDeltaX = deltaX;

        // Reanimation::Update: mAnimTime += 0.01 * mAnimRate / mFrameCount. For
        // REANIM_LOOP, GetFrameTime maps mAnimTime over mFrameCount-1 intervals
        // (aFrameCount = mFrameCount - 1), so the frame position advances
        // rateFps/100 * (FrameCount-1)/FrameCount per tick and wraps at FrameCount-1.
        // The old FrameCount-step cursor held the last frame for a whole interval and
        // re-used the last _ground delta: that was the loop-end / reset hitch.
        var position = actor.WalkLocalFrame + rateFps / 100f * (span / walk.FrameCount);
        while (position >= span)
            position -= span;
        while (position < 0f)
            position += span;
        var before = Math.Clamp((int)MathF.Floor(position), 0, walk.FrameCount - 2);
        actor.WalkFrame = before;
        actor.WalkFrameCursor = position - before;
    }
}
