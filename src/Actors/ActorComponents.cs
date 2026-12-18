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
            "vault" => new VaultComponent(definition, actor),
            "newspaper" => new NewspaperComponent(definition, actor),
            "dancer" => new DancerComponent(definition, actor),
            "backupdancer" => new BackupDancerComponent(definition, actor),
            "rowareaattack" => new RowAreaAttackComponent(definition, actor),
            "threathide" => new ThreatHideComponent(definition, actor),
            "graveconsume" => new GraveConsumeComponent(definition),
            "charmonbite" => new CharmOnBiteComponent(definition),
            "iceblast" => new IceBlastComponent(definition),
            "doomblast" => new DoomBlastComponent(definition),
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
    private readonly int _helmetType;
    private readonly int _shieldType;

    public ArmorComponent(ComponentDefinition definition)
    {
        _helmet = definition.GetInt("helmetHealth", 0);
        _shield = definition.GetInt("shieldHealth", 0);
        // Original Zombie::mHelmType (+0xC4) / mShieldType (+0xD8). Two independent armor
        // slots: helmet kinds 1=cone,2=pail,3=football,4=digger,7=bobsled,8=wallnut,9=tallnut;
        // shield kinds 1=screen door,2=newspaper,3=ladder (Zombie::Initialize 0x522580).
        _helmetType = definition.GetInt("helmetType", 0);
        _shieldType = definition.GetInt("shieldType", 0);
    }

    public string Type => "armor";

    public void OnSpawn(ActorInstance actor, ActorContext context)
    {
        actor.HelmetMaxHealth = _helmet;
        actor.HelmetHealth = _helmet;
        actor.ShieldMaxHealth = _shield;
        actor.ShieldHealth = _shield;
        actor.HelmetType = _helmet > 0 ? _helmetType : 0;
        actor.ShieldType = _shield > 0 ? _shieldType : 0;
    }

    public void Tick(ActorInstance actor, ActorContext context) { }
}

public sealed class ShooterComponent : IActorComponent
{
    private readonly ProjectileDefinition _projectile;
    private readonly ShootDefinition? _shoot;
    private readonly int _burstCount;
    // Local 1.0.0.1051: Plant::PlantInitialize 0x45DCB9..0x45DCE7 copies mLaunchRate from
    // the plant definition table at 0x69F2B0 (entry size 36, field +0x1C); entry 0
    // (PEASHOOTER) holds 0x96 = 150. Its +0x18 flag is 1, so Plant::Update calls
    // UpdateShooter 0x45F8A0 (0x4633F6), NOT the sun-producer routine 0x45F9A0.
    private readonly int _launchRate;
    private readonly int _launchResetJitter;
    // Local 1.0.0.1051 UpdateShooter 0x45F935..0x45F975: after the expiry block, when
    // mLaunchCounter==25 (0x19) Repeater (seed 7/0x34) calls FindTargetAndFire again.
    // That call is data-driven here by burstCount>1 + shoot.secondaryStartDelayTicks
    // (150-125=25). It restarts the 26-counter/45fps shooting animation; the shot itself
    // fires 25 ticks later when UpdateShooting decrements counter 26 to 1. There is no
    // ShotActive/prior-primary gate in the original. burstIntervalTicks is dead data.
    private readonly int _secondaryLaunchCounter;
    // Scaredy-shroom: FoundTargetAndFire sets mShootingCounter=25 but UpdateShooting keeps
    // the counter at 1 until anim_shooting completes (loopCount>0), so the plant cannot
    // start hiding during the tail of its shot clip. The generic flag keeps ShotActive
    // (the presentation/POSTFIRE counter) alive until the clip has run its frame count.
    private readonly bool _holdShotAfterRelease;
    private readonly int _shotClipTicks;
    private int _releasedShotGeneration;
    // r60 Plant::GetPlantAttackRect: default Rect(mX+60, mY, BOARD_WIDTH, mHeight); Puff-shroom
    // is data-driven 230 wide (attackWidth=230 in its shooter params). Targeting uses the SAME
    // attack rectangle as the original FindTargetZombie; firing is impossible outside it.
    private readonly float _attackOffsetX;
    private readonly float _attackWidth;
    private readonly DamageRangeFlags _rangeFlags;

    public ShooterComponent(ComponentDefinition definition, ActorDefinition actor, ActorCatalog catalog)
    {
        _projectile = catalog.GetProjectile(actor.Projectile);
        _shoot = actor.Shoot;
        _burstCount = Math.Max(1, definition.GetInt("burstCount", 1));
        _launchRate = Math.Max(1, definition.GetInt("launchRate", actor.AttackInterval));
        _launchResetJitter = Math.Max(1, definition.GetInt("launchResetJitter", 15));
        _secondaryLaunchCounter = _shoot is { SecondaryStartDelayTicks: > 0 }
            ? Math.Max(1, _launchRate - _shoot.SecondaryStartDelayTicks)
            : 0;
        _holdShotAfterRelease = definition.GetBool("holdShotAfterRelease", false) && _shoot is not null;
        _shotClipTicks = _shoot is null
            ? 0
            : (int)MathF.Ceiling(_shoot.FrameCount * 100f / MathF.Max(0.01f, _shoot.Rate));
        _attackOffsetX = definition.GetFloat("attackOffsetX", 60f);
        _attackWidth = Math.Max(1f, definition.GetFloat("attackWidth", 800f));
        _rangeFlags = (DamageRangeFlags)definition.GetInt("damageRangeFlags", (int)DamageRangeFlags.Ground);
    }

    public string Type => "shooter";
    /// <summary>True when this shooter's shot clip continues past ReleaseShot (Scaredy).</summary>
    internal bool HoldsShotUntilClipEnd => _holdShotAfterRelease;
    public float AttackOffsetX => _attackOffsetX;
    public float AttackWidth => _attackWidth;
    public DamageRangeFlags RangeFlags => _rangeFlags;

    /// <summary>Original FindTargetZombie against GetPlantAttackRect [actor.X+offset, +width], range flags gate included.</summary>
    internal bool HasTargetInAttackRect(ActorInstance actor, ActorContext context) =>
        context.Host.TryGetZombieTargetInAttackSpan(actor, actor.X + _attackOffsetX,
            actor.X + _attackOffsetX + _attackWidth, _rangeFlags, out _);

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
        actor.ShotGeneration = 0;
        actor.PendingShotTick = 0;
        actor.PendingShotFrame = 0f;
        actor.PendingShotGeneration = 0;
        _releasedShotGeneration = 0;
    }

    public void Tick(ActorInstance actor, ActorContext context)
    {
        // r59: Plant::UpdateAbilities returns early while mIsAsleep. The sleeping flag is
        // owned by PlantSleepRules (SetSleeping at PlantInitialize / wake), not re-derived
        // from the stage each tick; nothing wakes on its own on a fixed-stage board.
        if (actor.Sleeping)
            return;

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
            // returns false without starting anything when the row has no target. It does
            // not require an idle shooting counter: on the same tick a previous animation
            // reaches mShootingCounter==1 (UpdateShooting fires first), FindTargetAndFire
            // restarts it here for the next launch. Gating on ShotActive/ShotReleasePending
            // silently swallowed the primary launch for visual-bound actors because their
            // release happens after Step in Actor.SyncVisualFrame.
            if (HasTargetInAttackRect(actor, context))
                StartShot(actor, context);
        }

        // 0x45F935..0x45F975: when the decremented mLaunchCounter==25 a Repeater starts
        // its second shot animation (seedType 7/0x34), SplitPea its secondary pea (0x1c).
        // Original code falls through here after the expiry block and has no
        // ShotActive/BurstRemaining guard: the trigger runs every time the counter passes
        // 25, including the initial Rand(151) countdown when it starts at >=26. Its
        // animation then fires on its own mShootingCounter==1, 25 ticks later.
        if (_burstCount > 1 && _secondaryLaunchCounter > 0 &&
            actor.AttackCooldown == _secondaryLaunchCounter &&
            HasTargetInAttackRect(actor, context))
        {
            if (actor.BurstRemaining > 0)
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
        if (!HasTargetInAttackRect(actor, context))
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

        // Every FindTargetAndFire starts a fresh animation/counter. Keep any release that
        // is already owed from the animation which just reached FireTick in this same
        // 100 Hz tick; Actor.SyncVisualFrame releases it at its own frame before seeking
        // this new generation. Clearing ShotReleasePending here lost the Repeater's
        // second pea (or, when gated on ShotActive, lost the following primary launch).
        actor.ShotGeneration++;
        actor.ShotActive = true;
        actor.ShotTick = 0;
        actor.ShotFrame = 0f;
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
        if (actor.ShotFrame >= _shoot.FireFrame &&
            _releasedShotGeneration != actor.ShotGeneration &&
            !(actor.ShotReleasePending && actor.PendingShotGeneration == actor.ShotGeneration))
        {
            _releasedShotGeneration = actor.ShotGeneration;
            actor.ShotReleasePending = true;
            actor.PendingShotTick = actor.ShotTick;
            actor.PendingShotFrame = actor.ShotFrame;
            actor.PendingShotGeneration = actor.ShotGeneration;
            context.Report(ActorEventType.ShotFrameReached, 0, actor.PendingShotTick, (int)(actor.PendingShotFrame * 100f), 0,
                actor.X + actor.MuzzleLocalX, actor.Y + actor.MuzzleLocalY);
        }

        if (actor.ShotReleasePending && !actor.VisualBound)
        {
            ActorSimulation.ReleaseShot(actor, context.Host, actor.MuzzleLocalX, actor.MuzzleLocalY);
        }
        // Plant::UpdateShooting: after the fire tick mShootingCounter reaches 0, but the
        // animation still has to finish (loopCount>0) before the plant is idle again. On
        // that final update the clip has consumed _shotClipTicks advances; the state is
        // cleared on the next tick (ShotTick > _shotClipTicks), matching the original
        // decrement-then-check order.
        if (_holdShotAfterRelease && actor.ShotTick > _shotClipTicks)
        {
            actor.ShotActive = false;
            actor.ShotReleasePending = false;
            // UpdateShooting 3411-3414: the shooting clip finishing restores idle at the
            // reanim definition FPS (PlayIdleAnim(mDefinition->mFPS)) with NO fresh roll.
            PlantAnimationRates.OnShootingClipCompleted(actor);
        }
    }

    private void FireImmediate(ActorInstance actor, ActorContext context)
    {
        var x = actor.X + actor.MuzzleLocalX;
        var y = actor.Y + actor.MuzzleLocalY;
        context.Host.SpawnProjectileRequest(actor, _projectile, x, y, actor.Row, 1);
        context.Report(ActorEventType.Shot, 0, 0, 0, 0, x, y);
        foreach (var cue in CuesFor(_projectile))
            context.Cue(cue);
    }

    // Fire audio is data: every projectile's FireCues are the actual AudioDirector cues.
    // An omitted list has no projectile-id switch; it defaults to the ordinary throw cue.
    internal static IReadOnlyList<string> CuesFor(ProjectileDefinition projectile) =>
        projectile.FireCues.Count > 0 ? projectile.FireCues : new[] { "shoot" };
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
    public const int StateSmall = 0;
    public const int StateGrowing = 1;
    public const int StateBig = 2;

    private readonly int _minTicks;
    private readonly int _maxTicks;
    private readonly int _firstMinTicks;
    private readonly int _firstMaxTicks;
    private readonly int _productionGlowTicks;
    private readonly int _value;
    private readonly int _grownValue;
    private readonly int _growthTicks;
    private readonly int _growAnimationTicks;
    private readonly string _growCue;
    private readonly float _sunOffsetX;
    private readonly float _sunOffsetY;
    private int _growthRemaining;
    private int _growAnimationRemaining;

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
        // Sun-shroom (Plant::UpdateSunShroom, GOTY Plant.cpp:1077-1103): SMALL for 12000
        // ticks -> anim_grow (12 frames @12fps = 100 ticks) -> BIG. Small AddCoin is
        // COIN_SMALLSUN=15, grown coins are COIN_SUN=25. Generic optional growth contract:
        // growthTicks=0 keeps the historical fixed-value producer (Sunflower/TwinSunflower).
        _grownValue = definition.GetInt("grownSunValue", _value);
        _growthTicks = Math.Max(0, definition.GetInt("growthTicks", 0));
        _growAnimationTicks = Math.Max(1, definition.GetInt("growAnimationTicks", 100));
        _growCue = definition.GetString("growCue", string.Empty);
        _sunOffsetX = definition.GetFloat("sunOffsetX", SunCoinRules.SunCenterOffset);
        _sunOffsetY = definition.GetFloat("sunOffsetY", SunCoinRules.SunCenterOffset);
    }

    public string Type => "sunProducer";
    public int GrowthTicks => _growthTicks;
    public int GrowAnimationTicks => _growAnimationTicks;

    public void OnSpawn(ActorInstance actor, ActorContext context)
    {
        if (_growthTicks > 0)
        {
            actor.State = StateSmall;
            _growthRemaining = _growthTicks;
        }
        _growAnimationRemaining = 0;
        actor.StateTimer = context.Rng.NextRange(_firstMinTicks, _firstMaxTicks + 1);
    }

    public void Tick(ActorInstance actor, ActorContext context)
    {
        // r59: mIsAsleep early return before UpdateSunShroom / UpdateProductionPlant.
        if (actor.Sleeping)
            return;

        if (_growthTicks > 0)
        {
            if (actor.State == StateSmall)
            {
                if (_growthRemaining > 0)
                    _growthRemaining--;
                if (_growthRemaining <= 0)
                {
                    // UpdateSunShroom SMALL: mStateCountdown==0 -> anim_grow, state GROWING,
                    // FOLEY_PLANTGROW, then UpdateProductionPlant on this same tick. Because
                    // the state is already GROWING, a sun that matures on this tick pays 25.

                    actor.State = StateGrowing;
                    _growAnimationRemaining = _growAnimationTicks;
                    if (_growCue.Length > 0)
                        context.Cue(_growCue);
                    context.Report(ActorEventType.StateChanged, 0, StateGrowing, 0, 0, actor.X, actor.Y);
                    TickProduction(actor, context);
                    return;
                }
                TickProduction(actor, context);
                return;
            }
            if (actor.State == StateGrowing)
            {
                // GROWING does not call UpdateProductionPlant: the production counter is
                // retained (not reset) and pauses while anim_grow plays. The original
                // checks mLoopCount>0 before UpdateReanim, i.e. 100 ticks after entering.

                if (_growAnimationRemaining > 0)
                    _growAnimationRemaining--;
                if (_growAnimationRemaining <= 0)
                {
                    actor.State = StateBig;
                    // UpdateSunShroom (GOTY Plant.cpp 1095 / local 0x45fb70): the grow clip
                    // finishing draws RandRangeFloat(12,15) from the shared board RNG for
                    // anim_bigidle. The range is the state-2 StateAnimations entry.
                    PlantAnimationRates.RollStateRangeOnEnter(actor, StateBig, context.Rng);
                    context.Report(ActorEventType.StateChanged, 0, StateBig, 0, 0, actor.X, actor.Y);
                }
                return;
            }
        }
        TickProduction(actor, context);
    }

    private void TickProduction(ActorInstance actor, ActorContext context)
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

        // Original order: reset counter (Rand(151)) BEFORE the foley and AddCoin's three random draws.
        actor.StateTimer = context.Rng.NextRange(_minTicks, _maxTicks + 1);
        // r45: local 0x453630 PlayFoley(FOLEY_SPAWN_SUN 0x04: SOUND_THROW, pitchRange 10). The
        // PlayFoley wrapper consumes RandFloat(10) here and, when the core guard/slot accept,
        // one shared Rand(1) candidate-0 draw - from the SAME board RNG as AddCoin below.
        // Requested unconditionally so silent resume replay still executes those draws muted.
        context.Cue("spawn_sun");
        var value = _growthTicks > 0 && actor.State == StateSmall ? _value : _grownValue;
        var sunX = actor.X + _sunOffsetX;
        var sunY = actor.Y + _sunOffsetY;
        context.Host.SunRequest(actor, value, sunX, sunY);
        context.Report(ActorEventType.SunProduced, 0, value, 0, 0, sunX, sunY);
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
    private readonly bool _burn;
    private readonly DamageRangeFlags _rangeFlags;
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
        // r40: original DoSpecial seed2 calls KillAllZombiesInRadius(..., burn=true). The
        // generic component parameter decides whether this explosion routes to ApplyBurn;
        // omitted/false keeps plain damage (e.g. a non-burning fuse explosion).
        _burn = definition.GetBool("burn", false);
        // Only used by legacy IActorHost implementations that do not override the pixel overload.
        _legacyRadiusColumns = Math.Max(0, (int)MathF.Round(_radiusPixels / 80f) - 1);
        // Original Plant::GetDamageRangeFlags for the fuse plant (Cherry/Jalapeno = 127).
        _rangeFlags = (DamageRangeFlags)definition.GetInt("damageRangeFlags", (int)DamageRangeFlags.All);
    }

    public string Type => "fuseExplosion";
    public int FuseTicks => _fuseTicks;
    public float RadiusPixels => _radiusPixels;
    public int RowSpan => _rowSpan;
    public bool Burn => _burn;
    public bool Detonated => _detonated;

    public void OnSpawn(ActorInstance actor, ActorContext context)
    {
        actor.StateTimer = _fuseTicks;
        _detonated = false;
        // r57: the fuse body mAnimRate is the generic PlantInitialize draw (RandRangeFloat(10,15),
        // stored in State.FuseAnimationRateFps by PlantAnimationRates.CompletePlantInitialize)
        // and is NOT re-rolled here. r56 had this component roll the same token, which now
        // would duplicate the new all-plant PlantInitialize rate. The cue draw stays below.
        // The fuse clip reads State.FuseAnimationRateFps (presentation only).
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
            actor.Row, _legacyRadiusColumns, _rowSpan, _burn ? DamageFlags.Burn : DamageFlags.None,
            _rangeFlags);
        context.Host.ExplosionRequest(actor, in spec);
        // Report drives the presentation Powie particle (State.Definition's detonationParticle)
        // before RequestRemove; the particle node is parented beside the actor and outlives it.
        context.Report(ActorEventType.Explosion, 0, _damage, (int)MathF.Round(_radiusPixels), _rowSpan, centerX, centerY);
        actor.RequestRemove();
    }
}

/// <summary>
/// Generic buried proximity mine (r39; original Plant::UpdatePotato EN FUN_0045FE20 /
/// PlantInitialize seed4 0x45db60 + DoSpecial 0x4666a0 seed4 branch; source-13-14.md §6.3):
///   State 0 BURIED: StateTimer = armTicks (1500) ticks down; presentation keeps the buried
///     idle clip. At 0 → State 1 RISING (StateTimer = riseTicks = ceil(rise frames / 18fps *
///     100) = 106 for the 19-frame anim_rise) and plays riseCue.
///   State 1 RISING: counts down; presentation plays anim_rise once at 18fps and emits the
///     rise particle at actor+(riseParticleOffsetX, riseParticleOffsetY). At 0 → State 2 ARMED.
///   State 2 ARMED: each tick takes the nearest same-row zombie from the host. The mine's
///     attack rect (mX..mX+55, mHeight 80) overlaps the zombie body rect (target.X+36..78),
///     using FindTargetZombie's horizontal GetRectOverlap. Non-eating zombies qualify in
///     [-78,+19]; a zombie already in its eat phase gets aExtraRange=30 ([-108,+49]) —
///     this is what lets a zombie that stopped at +20 while chewing trigger the mine.
///     Headless zombies are skipped and the leftmost overlapping target wins. Then DoSpecial:
///     detonationCues → pixel-circle explosion (center actor+(20,40), radius 60, rowSpan 0,
///     damage 1800; ExplosionSpec → IActorHost.ExplosionRequest → ActorSceneBridge's
///     ApplyAreaDamage; original damageFlags 0x12 is recorded in data as damageFlagsRaw) →
///     Report Explosion (presentation emits detonationParticle at center + its offset) →
///     RequestRemove in the same tick. Original visuals (rise/armed/glow animation names,
///     rates, particles and cues) are read from the same component params by PlantActor.
/// No actor, legacy or level id is consulted.
/// </summary>
public sealed class ProximityMineComponent : IActorComponent
{
    public const int StateBuried = 0;
    public const int StateRising = 1;
    public const int StateArmed = 2;

    private readonly int _armTicks;
    private readonly int _riseTicks;
    private readonly float _attackOffsetX;
    private readonly float _attackOffsetY;
    private readonly float _attackWidth;
    private readonly float _attackHeight;
    private readonly float _eatingExtraRange;
    private readonly int _damage;
    // DoSpecial seed4 -> KillAllZombiesInRadius(burn=false) -> TakeDamage(1800, flags 0x12):
    // bit1 DAMAGE_HITS_SHIELD_AND_BODY + bit4 DAMAGE_DOESNT_LEAVE_BODY.
    private readonly DamageFlags _damageFlags;
    private readonly DamageRangeFlags _rangeFlags;
    private readonly float _radiusPixels;
    private readonly int _rowSpan;
    private readonly float _centerOffsetX;
    private readonly float _centerOffsetY;
    private readonly string _riseCue;
    private readonly float _armedRateMinFps;
    private readonly float _armedRateMaxFps;
    private readonly List<string> _detonationCues;
    private readonly int _legacyRadiusColumns;
    private bool _exploded;

    public ProximityMineComponent(ComponentDefinition definition)
    {
        _armTicks = Math.Max(1, definition.GetInt("armTicks", 1500));
        _riseTicks = Math.Max(1, definition.GetInt("riseTicks", 106));
        _attackOffsetX = definition.GetFloat("attackOffsetX", 0f);
        _attackOffsetY = definition.GetFloat("attackOffsetY", 0f);
        _attackWidth = Math.Max(1f, definition.GetFloat("attackWidth", 55f));
        _attackHeight = Math.Max(1f, definition.GetFloat("attackHeight", 80f));
        _eatingExtraRange = Math.Max(0f, definition.GetFloat("eatingExtraRange", 30f));
        _damage = definition.GetInt("damage", 1800);
        _damageFlags = (DamageFlags)definition.GetInt("damageFlagsRaw", 0);
        // Original Plant::GetDamageRangeFlags(POTATOMINE) = 77 (no OffGround bit).
        _rangeFlags = (DamageRangeFlags)definition.GetInt("damageRangeFlags", 77);
        _radiusPixels = Math.Max(1f, definition.GetFloat("radiusPixels", 60f));
        _rowSpan = Math.Max(0, definition.GetInt("rowSpan", 0));
        _centerOffsetX = definition.GetFloat("centerOffsetX", 20f);
        _centerOffsetY = definition.GetFloat("centerOffsetY", 40f);
        _riseCue = definition.GetString("riseCue", string.Empty);
        _armedRateMinFps = Math.Max(0f, definition.GetFloat("armedRateMinFps", 12f));
        _armedRateMaxFps = Math.Max(_armedRateMinFps, definition.GetFloat("armedRateMaxFps", 15f));
        _detonationCues = definition.GetStringList("detonationCues");
        _legacyRadiusColumns = Math.Max(0, (int)MathF.Round(_radiusPixels / 80f) - 1);
    }

    public string Type => "proximityMine";
    public int ArmTicks => _armTicks;
    public int RiseTicks => _riseTicks;
    public float AttackOffsetX => _attackOffsetX;
    public float AttackOffsetY => _attackOffsetY;
    public float AttackWidth => _attackWidth;
    public float AttackHeight => _attackHeight;
    public float EatingExtraRange => _eatingExtraRange;
    public float RadiusPixels => _radiusPixels;
    public int RowSpan => _rowSpan;
    public float CenterOffsetX => _centerOffsetX;
    public float CenterOffsetY => _centerOffsetY;
    public DamageFlags DamageFlags => _damageFlags;
    public bool Exploded => _exploded;

    public void OnSpawn(ActorInstance actor, ActorContext context)
    {
        actor.State = StateBuried;
        actor.StateTimer = _armTicks;
        actor.TargetHandle = 0;
        actor.CanBeEaten = true;
        actor.MineGlowFrameCount = PotatoMineLightRules.InitialFrameCount;
        _exploded = false;
    }

    public void Tick(ActorInstance actor, ActorContext context)
    {
        // Plant::Update state != STATE_NOTREADY makes the mine inedible from the first
        // rising tick onward. State selection still sees it so zombies enter eat, and
        // the +30 aExtraRange path can fire the mine before any chew feedback is emitted.
        actor.CanBeEaten = actor.State == StateBuried;
        switch (actor.State)
        {
            case StateBuried:
                if (actor.StateTimer > 0)
                    actor.StateTimer--;
                if (actor.StateTimer > 0)
                    return;
                // UpdatePotato state 0: countdown reached 0 → rise clip + rise particle + FOLEY_DIRT_RISE.
                actor.State = StateRising;
                actor.StateTimer = _riseTicks;
                actor.CanBeEaten = false;
                if (_riseCue.Length > 0)
                    context.Cue(_riseCue);
                return;

            case StateRising:
                actor.StateTimer--;
                if (actor.StateTimer <= 0)
                {
                    // UpdatePotato state 15 (GOTY Plant.cpp 1164 / local 0x45fc70): the rise
                    // clip finishing draws RandRangeFloat(12,15) from the shared board RNG for
                    // anim_armed; the light reanim uses that same rate - 2 (StartMineGlow).
                    if (_armedRateMinFps > 0f)
                        actor.MineArmedRateFps = _armedRateMinFps +
                            (float)context.Rng.NextFloatRange(_armedRateMaxFps - _armedRateMinFps);
                    actor.State = StateArmed;
                    actor.StateTimer = 0;
                    // Original UpdatePotato creates the light reanim with mFrameCount=10; the
                    // distance curve below only starts on the following ARMED ticks.
                    actor.MineGlowFrameCount = PotatoMineLightRules.InitialFrameCount;
                    // UpdatePotato 0x45fc70 lines 2251-2253 / GOTY Plant.cpp:1178: after the
                    // rate draw and entering STATE_POTATO_ARMED, mBlinkCountdown = 400 + Rand(4000).
                    // Data: blink.armedDelayMinTicks/armedDelayJitterTicks. r57 / R56-A02.
                    PlantBlinkRules.OnMineArmed(actor, context.Rng);
                }
                return;

            case StateArmed:
                if (_exploded)
                    return;
                var attackLeft = actor.X + _attackOffsetX;
                if (context.Host.TryGetZombieTargetInRange(actor, attackLeft, attackLeft + _attackWidth,
                        _eatingExtraRange, out var target))
                {
                    if (target.Row != actor.Row)
                        return;
                    Explode(actor, context);
                    return;
                }
                // Plant::UpdatePotato STATE_POTATO_ARMED, FindTargetZombie false branch
                // (GOTY Plant.cpp:1187-1193): aLightReanim->mFrameCount =
                // PvzpAnimateCurve(200,50,DistanceToClosestZombie(),10,3,CURVE_LINEAR).
                // The same-row body overlap distance is recomputed every ARMED tick and
                // stored on the state; PlantActor only mirrors it onto the attached light.
                var distance = PotatoMineLightRules.DistanceToClosestZombie(actor, _attackOffsetX, _attackWidth,
                    context.Host.ZombieInstances);
                actor.MineGlowFrameCount = PotatoMineLightRules.FrameCountForDistance(distance);
                return;
        }
    }

    private void Explode(ActorInstance actor, ActorContext context)
    {
        _exploded = true;
        var centerX = actor.X + _centerOffsetX;
        var centerY = actor.Y + _centerOffsetY;
        // DoSpecial seed4 order: PlaySample(SOUND_POTATO_MINE) → KillAllZombiesInRadius(row,
        // mX+20, mY+40, 60, 0, burn=false, flags) → AddPvzpParticle(centerX+20, centerY, TOP, 30)
        // → ShakeBoard(12,3,-4) → Die.
        foreach (var cue in _detonationCues)
        {
            if (cue.Length > 0)
                context.Cue(cue);
        }
        var spec = new ExplosionSpec(actor.Handle, _damage, centerX, centerY, _radiusPixels, _rowSpan,
            actor.Row, _legacyRadiusColumns, _rowSpan, _damageFlags, _rangeFlags);
        context.Host.ExplosionRequest(actor, in spec);
        // ActorHandle = mine's handle; presentation OnActorEvent(Explosion) spawns the
        // detonationParticle at (center + detonationParticleOffset) from this component's params.
        context.Report(ActorEventType.Explosion, 0, _damage, (int)MathF.Round(_radiusPixels), _rowSpan, centerX, centerY);
        actor.RequestRemove();
    }
}

/// <summary>
/// Generic bite → chew → swallow plant. Local 1.0.0.1051 Plant::UpdateChomper 0x461320
/// (dispatched by UpdateAbilities 0x4632c0 for seed 6):
///   State 1 READY: FindTargetZombie → anim_bite PLAY_ONCE_AND_HOLD @24fps (25 frames),
///     machine state 0xA, mStateCountdown = 70. UpdateAbilities decrements mStateCountdown
///     BEFORE dispatch, and Plant::UpdateReanim advances anim_bite once at the end of the tick.
///   State 0xA BITING, countdown 0: PlayFoley(0x3D = FOLEY_BIGCHOMP), FindTargetZombie again.
///     Normal target → DieWithLoot (ChompRequest) and machine state 0xB; anim_bite KEEPS
///     RUNNING until its 105th update (mLoopCount>0), 35 ticks after the commit, and only then
///     switches to anim_chew. No target → machine state 0xC (MISSED): same anim_bite clip
///     simply finishes, no restart, no damage, and the plant is READY after those 35 ticks.
///     Gargantuar / Redeye Gargantuar / Boss (data: biteResistantLegacyIndices) take
///     FOLEY_SPLAT + TakeDamage(40) instead of DieWithLoot and enter state 0xC.
///   State 0xB GOT_ONE when anim_bite completes → anim_chew REANIM_LOOP @15fps (16 frames),
///     state 0xD DIGESTING, mStateCountdown = 4000.
///   State 0xD countdown 0 → anim_swallow PLAY_ONCE_AND_HOLD @12fps (28 frames), state 0xE.
///   State 0xE / 0xC when the one-shot clip completes → PlayIdleAnim(definition fps), READY.
///     (234 ticks for swallow from its start tick; local source plays NO swallow/gulp foley.)
/// Animation names/loops/rates come from the actor's stateAnimations data (PlantActor); clip
/// cursors are driven once per 100Hz simulation tick there. Public state values stay
/// 0/1/2/4/5; State 1 spans the wind-up and the post-chomp hold, as in the original
/// STATE_CHOMPER_BITING → STATE_CHOMPER_BITING_GOT_ONE pair. No actor/level id is branched
/// on here: the anti-swallow types and all timings/cues are component params in actors.json.
/// </summary>
public sealed class MeleeConsumeComponent : IActorComponent
{
    public const int StateReady = 0;
    public const int StateBiting = 1;
    public const int StateDigesting = 2;
    public const int StateSwallowing = 4;
    public const int StateMissed = 5;

    private readonly int _biteTicks;
    private readonly int _digestTicks;
    private readonly int _swallowTicks;
    // Original 0xB/0xC wait for anim_bite mLoopCount>0: ceil(25 frames / 24 fps * 100) = 105
    // body updates counted from the acquisition tick, i.e. 105 - 70 = 35 ticks after commit.
    private readonly int _biteRemainderTicks;
    private readonly float _attackOffsetX;
    private readonly float _attackWidth;
    private readonly float _bitingExtraRange;
    private readonly float _eatingExtraRange;
    private readonly string _biteCue;
    private readonly HashSet<int> _biteResistantLegacyIndices;
    private readonly int _biteResistantDamage;
    private readonly string _biteResistantCue;
    // Internal 0xB equivalent: chomp already landed, State still StateBiting while anim_bite
    // completes. OnSpawn resets it.
    private bool _gotOne;

    public MeleeConsumeComponent(ComponentDefinition definition)
    {
        _biteTicks = Math.Max(1, definition.GetInt("biteTicks", 70));
        _digestTicks = Math.Max(1, definition.GetInt("digestTicks", 4000));
        _swallowTicks = Math.Max(1, definition.GetInt("swallowTicks", 234));
        var biteAnimationTicks = Math.Max(_biteTicks, definition.GetInt("biteAnimationTicks", 105));
        _biteRemainderTicks = Math.Max(0, biteAnimationTicks - _biteTicks);
        // Local 1.0.0.1051 Plant::GetPlantAttackRect 0x467f90 seed 6 branch:
        // Rect(mX + 80, mY, 40, mHeight). Plant::FindTargetZombie 0x4675c0 compares its
        // horizontal GetRectOverlap (0x41c820) with the zombie body x+36..x+78 and allows
        // negative overlap down to -60 when the zombie IsEating or this plant's state is
        // STATE_CHOMPER_BITING (0xA); otherwise the allowance is 0. No plant or actor id
        // is branched on: every field comes from meleeConsume data.
        _attackOffsetX = definition.GetFloat("attackOffsetX", 80f);
        _attackWidth = Math.Max(1f, definition.GetFloat("attackWidth", 40f));
        _bitingExtraRange = Math.Max(0f, definition.GetFloat("bitingExtraRange", 60f));
        _eatingExtraRange = Math.Max(0f, definition.GetFloat("eatingExtraRange", 60f));
        _biteCue = definition.GetString("biteCue", string.Empty);
        _biteResistantLegacyIndices = new HashSet<int>(definition.GetIntList("biteResistantLegacyIndices"));
        _biteResistantDamage = Math.Max(0, definition.GetInt("biteResistantDamage", 40));
        _biteResistantCue = definition.GetString("biteResistantCue", "splat");
    }

    public string Type => "meleeConsume";

    public void OnSpawn(ActorInstance actor, ActorContext context)
    {
        actor.State = StateReady;
        actor.StateTimer = 0;
        actor.TargetHandle = 0;
        _gotOne = false;
    }

    /// <summary>
    /// Original FindTargetZombie candidate query (not a plain forward-X window). In READY
    /// only a zombie in its eating pose gets the 60 px extra allowance; while this plant
    /// is in state 0xA (our StateBiting wind-up / got-one hold) every candidate gets it.
    /// </summary>
    private bool TryFindTarget(ActorInstance actor, ActorContext context, out ActorTarget target)
    {
        var attackLeft = actor.X + _attackOffsetX;
        var attackRight = attackLeft + _attackWidth;
        var generalExtraRange = actor.State == StateBiting ? _bitingExtraRange : 0f;
        return context.Host.TryGetZombieTargetInAttackRect(actor, attackLeft, attackRight,
            generalExtraRange, _eatingExtraRange, out target);
    }

    private bool IsBiteResistant(ActorTarget target) =>
        target.Definition is { } definition && _biteResistantLegacyIndices.Contains(definition.LegacyIndex);

    private void EnterMissed(ActorInstance actor)
    {
        actor.TargetHandle = 0;
        if (_biteRemainderTicks <= 0)
        {
            actor.State = StateReady;
            actor.StateTimer = 0;
            return;
        }
        actor.State = StateMissed;
        actor.StateTimer = _biteRemainderTicks;
    }

    public void Tick(ActorInstance actor, ActorContext context)
    {
        switch (actor.State)
        {
            case StateReady:
            {
                if (!TryFindTarget(actor, context, out var target))
                    return;
                actor.TargetHandle = target.Handle;
                actor.State = StateBiting;
                actor.StateTimer = _biteTicks;
                _gotOne = false;
                return;
            }
            case StateBiting:
            {
                if (_gotOne)
                {
                    // State 0xB: chomp landed at countdown 0; hold anim_bite until its last
                    // update has been applied, then start anim_chew + 4000 digest countdown.
                    if (actor.StateTimer > 0)
                        actor.StateTimer--;
                    if (actor.StateTimer > 0)
                        return;
                    _gotOne = false;
                    actor.State = StateDigesting;
                    actor.StateTimer = _digestTicks;
                    return;
                }
                actor.StateTimer--;
                if (actor.StateTimer > 0)
                    return;
                if (_biteCue.Length > 0)
                    context.Cue(_biteCue);
                // Local source calls FindTargetZombie again; it stores no target handle.
                if (!TryFindTarget(actor, context, out var biteTarget))
                {
                    EnterMissed(actor);
                    return;
                }
                if (IsBiteResistant(biteTarget))
                {
                    // Local 0x46148e..0x4614e5: FOLEY_SPLAT then TakeDamage(40); state 0xC.
                    if (_biteResistantCue.Length > 0)
                        context.Cue(_biteResistantCue);
                    if (_biteResistantDamage > 0)
                        context.Host.DamageRequest(actor, biteTarget, _biteResistantDamage, DamageKind.Normal);
                    EnterMissed(actor);
                    return;
                }
                context.Host.ChompRequest(actor, biteTarget);
                context.Report(ActorEventType.Chomp, biteTarget.Handle, 0, 0, 0, biteTarget.X, biteTarget.Y);
                actor.TargetHandle = 0;
                if (_biteRemainderTicks <= 0)
                {
                    actor.State = StateDigesting;
                    actor.StateTimer = _digestTicks;
                }
                else
                {
                    _gotOne = true;
                    actor.StateTimer = _biteRemainderTicks;
                }
                return;
            }
            case StateDigesting:
            {
                actor.StateTimer--;
                if (actor.StateTimer > 0)
                    return;
                actor.State = StateSwallowing;
                actor.StateTimer = _swallowTicks;
                return;
            }
            case StateSwallowing:
            case StateMissed:
            {
                actor.StateTimer--;
                if (actor.StateTimer <= 0)
                {
                    actor.State = StateReady;
                    actor.StateTimer = 0;
                }
                return;
            }
        }
    }
}

public sealed class VaultComponent : IActorComponent
{
    public VaultComponent(ComponentDefinition definition, ActorDefinition actorDefinition)
    {
        Spec = actorDefinition.Vault;
        DurationTicks = Spec?.JumpDurationTicks ?? Math.Max(1, definition.GetInt("durationTicks", 60));
        LandOffsetX = Math.Max(1, definition.GetInt("landOffsetX", 100));
    }

    /// <summary>Typed top-level actorDefinition.Vault; null keeps the legacy params fallback.</summary>
    public VaultDefinition? Spec { get; }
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
    private readonly float _chilledEatIntervalFactor;
    private readonly float _chilledEatAnimationRateFactor;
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
        // Zombie::UpdateEating 0x52F4C0 chooses the bite period from mChilledCounter:
        // 4 ticks warm, 8 ticks chilled. The 4 -> 8 ratio is data (walker
        // chilledEatIntervalFactor, 2.0 for every original zombie); 2 is only the
        // compatibility fallback for catalogs authored before the field existed.
        _chilledEatIntervalFactor = definition.GetFloat("chilledEatIntervalFactor", 2f);
        if (!float.IsFinite(_chilledEatIntervalFactor) || _chilledEatIntervalFactor <= 0f)
            _chilledEatIntervalFactor = 2f;
        // Zombie::UpdateAnimSpeed 0x52F050 -> FUN_0052eff0 (0x52EFF0): after selecting the
        // eating mAnimRate (36 fps, or 20 fps for the special types), the helper multiplies
        // the current track's rate by [0x679300]=0.5 while the zombie is chilled. This is
        // the eating animation-rate factor, separate from ChillSpeedFactor (walk ×0.4)
        // and chilledEatIntervalFactor (bite period ×2).
        _chilledEatAnimationRateFactor = definition.GetFloat("chilledEatAnimationRateFactor", 0.5f);
        if (!float.IsFinite(_chilledEatAnimationRateFactor) || _chilledEatAnimationRateFactor <= 0f)
            _chilledEatAnimationRateFactor = 0.5f;
        _walk = actorDefinition.Walk;
    }

    public string Type => "walker";

    public void OnSpawn(ActorInstance actor, ActorContext context)
    {
        _vault = actor.GetComponent<VaultComponent>();
        // Zombie::Initialize calls PickRandomSpeed first (0x52279d). On-board zombies then
        // go through LoadReanim -> StartWalkAnim(0) (0x52f2e0), which calls PickRandomSpeed
        // a second time and only afterwards burns Rand(2) to choose anim_walk2/anim_walk.
        // The first roll is overwritten, but it still advances the shared RNG stream. While
        // mZombiePhase is still the default 0 both rolls take the ordinary .23...37 range;
        // a vault actor with EnterPreVaultOnSpawn only enters PRE_VAULT (0xB) below, after
        // this generic part. Off-board previews keep the single generic roll and never
        // enter the branch (LoadReanim takes the idle path for them).
        PickRandomSpeed(actor, context.Host);
        if (!actor.IsPreview)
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

        // Local 1.0.0.1051 Zombie::Initialize pole-vaulter branch (source-13-14-evidence/
        // ghidra_s1314_more.txt:740-750): on-board only, phase=0xB, play anim_run, then
        // PickRandomSpeed again. The third roll is now in the walker's PRE_VAULT range and
        // is the value that survives; the generic rolls and the walk-clip Rand(2) are
        // discarded. VaultDefinition data opts in (never an actor id / legacy type), so
        // ordinary walkers and previews keep their previous roll counts and ranges.
        if (!actor.IsPreview && _vault?.Spec is { EnterPreVaultOnSpawn: true } vaultSpec)
        {
            // r44 / R43A-01: local Zombie::Initialize 0x522cb4..0x522d0f. After the generic
            // StartWalkAnim PickRandomSpeed + Rand(2) above, the pole-vaulter branch clears
            // mVariant and overwrites mPosX = SpawnX + Rand(SpawnXRandomRange) (0x522cdb..
            // 0x522cef) BEFORE the kept third PickRandomSpeed. Data (ActorDefinition.SpawnX /
            // SpawnXRandomRange / ForceNoVariant) selects and sizes the branch; no actor id,
            // legacy type index or level id is read. The real wave path is unpinned so the
            // rolled X survives (Z_05: 870..879, dropping the generic roll and flag bonus);
            // scripted pinned spawns still consume the draw but keep their explicit X.
            if (ZombieSpawnRules.HasInitializeBranch(actor.Definition, vaultSpec))
            {
                var branchX = ZombieSpawnRules.RollInitializeBranch(actor, context.Host.Rng);
                if (!actor.SpawnXIsPinned)
                    actor.X = branchX;
            }
            actor.InPreVaultPhase = true;
            PickRandomSpeed(actor, context.Host);
            if (_walk is not null)
            {
                actor.WalkAnimation = _walk.Animation;
                actor.WalkRateFps = _walk.AnimRateFps(actor.Speed, actor.WalkAnimation);
                actor.WalkFrame = 0;
                actor.WalkFrameCursor = 0f;
                actor.WalkDeltaX = 0f;
            }
        }
        actor.Phase = ActorPhase.Walking;
    }

    public void Tick(ActorInstance actor, ActorContext context)
    {
        if (actor.Phase is ActorPhase.Dying or ActorPhase.Dead)
            return;
        // r54 Ice-shroom: Zombie::IsImmobilizied() (mIceTrapCounter>0) skips UpdateActions, so a
        // frozen zombie does not move, vault, roll timers or chew. ActorSimulation.Step already
        // decremented IceTrapTicks before components run (thaw tick acts again like the source).
        if (actor.IceTrapTicks > 0)
            return;

        if (actor.Phase == ActorPhase.Vaulting)
        {
            if (_vault?.Spec is { } vaultSpec)
            {
                // r46 / R45A-02: local UpdateZombiePolevaulter 0x526038..0x5260fd. The anim_jump
                // body reanim was advanced by the end of the previous 100 Hz tick; this tick
                // tests its [mLastFrameTime, mAnimTime) interval for the data-declared timed cues
                // (Z_05: 0.2 -> grassstep, 0.4 -> polevault) before movement/landing. Both cues
                // reach the host synchronously, so their wrapper pitch + accepted variant draws
                // precede the loop-end StartWalkAnim rolls in the shared board RNG stream.
                AdvanceJumpReanim(actor, vaultSpec);
                EmitJumpTimedCues(actor, vaultSpec, context);
                // Zombie::UpdateZombieWalking uses aSpeed=mVelX and mPosX -= aSpeed during IN_VAULT.
                actor.X -= actor.VaultSpeed;
                actor.Y = context.Host.GetRowY(actor.Row);
                actor.VaultElapsedTicks++;
                actor.VaultTicks = Math.Max(0, actor.VaultDurationTicks - actor.VaultElapsedTicks);
                if (actor.VaultElapsedTicks >= actor.VaultDurationTicks)
                    CompleteVault(actor, vaultSpec, context.Host);
            }
            else
            {
                // Legacy component-params fallback when no typed VaultDefinition is present.
                actor.X += actor.VaultSpeed;
                actor.Y = context.Host.GetRowY(actor.Row);
                actor.VaultTicks--;
                if (actor.VaultTicks <= 0)
                {
                    actor.Phase = ActorPhase.Walking;
                    actor.Vaulted = true;
                }
            }

            return;
        }

        if (actor.Phase == ActorPhase.Attacking)
        {
            actor.WalkDeltaX = 0f;
            // r54: Zombie::UpdateEating calls FindZombieTarget first for both normal and
            // mind-controlled zombies (opposite mind-controlled state, same row, attack rect
            // overlap >=20 or >=0 while the target is eating). Charmed zombies eat other zombies.
            if (context.Host.TryGetZombieFoodTarget(actor, out var rival))
            {
                ChewZombieTarget(actor, rival, context);
                return;
            }
            // A mind-controlled zombie never eats plants (UpdateEating: if (!mMindControlled) FindPlantTarget).
            if (actor.MindControlled || !context.Host.TryGetPlantTarget(actor, out var food))
            {
                // Zombie::StopEating -> StartWalkAnim(20): PickRandomSpeed() again and
                // Rand(2)==0 → anim_walk2 / else anim_walk. The walk clip and speed are
                // re-rolled every time a zombie resumes walking after a meal, so one
                // zombie visibly alternates between the two source gaits.
                var resumeWalk = ActiveWalk(actor);
                if (resumeWalk is not null)
                {
                    PickRandomSpeed(actor, context.Host);
                    RollWalkAnimation(actor, context.Host, resumeWalk);
                    actor.WalkRateFps = resumeWalk.AnimRateFps(actor.Speed, actor.WalkAnimation);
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

            // Zombie::EatPlant calls StartEating before the Potato Mine state guard, so
            // the walker stays in the eat pose but deals no damage and runs no chew beat
            // while its food is not chewable (mine rising/armed). The mine's own tick
            // sees this Attacking phase and applies FindTargetZombie's +30 eating range.
            if (!food.CanBeEaten)
            {
                AdvanceEatReanim(actor);
                return;
            }

            // B10 / Zombie::UpdateEating 0x52F4C0: the period is 4 ticks warm and 8
            // ticks while chilled (mChilledCounter > 0), but this is NOT a countdown
            // reset by each bite. The original only eats when the zombie's global
            // mZombieAge is a multiple of the active period. ActorSimulation.Step has
            // already incremented AgeTicks and decremented ChilledTicks for this tick,
            // in the same order as Zombie::Update -> UpdatePlaying. A chill/thaw flip
            // therefore selects the next globally aligned age without rescaling any
            // pending wait. AttackCooldown only mirrors the remaining wait for probes.
            var eatPeriod = EatIntervalTicks(actor);
            var eatAge = actor.AgeTicks;
            // r54 Hypno-shroom: awake charm plants take no bite damage (Plant::Update/GOTY
            // Zombie::EatPlant 7057-7072 early-returns for HYPNOSHROOM). The plant dies and the
            // zombie is charmed at the chew timed event below instead.
            var charmFood = !food.Sleeping && food.Definition?.FindComponent("charmOnBite") is not null;
            // r60: original Zombie::EatPlant 7057-7072 also early-returns for awake Cherry,
            // Jalapeno, Doom, Ice, Hypno and the other active-protected plants. The plant
            // stays selectable in CanBeEaten/FindPlantTarget and still reaches CheckEatTimedEvents
            // below (chomp, chew flash, Hypno charm); only the bite HP damage/report is skipped.
            var awakeChewImmune = food.Definition?.AwakeChewImmune == true && !food.Sleeping;
            if (eatAge > 0 && eatAge % eatPeriod == 0 && !charmFood && !awakeChewImmune)
            {
                // Zombie::EatPlant (DAMAGE_PER_EAT=4 on a 4-tick chew cadence): Eaten marks
                // the plant-side feedback (mRecentlyEatenCountdown=50; gulp on death).
                context.Host.DamageRequest(actor, food, _eatDamage, DamageKind.Eaten);
                context.Report(ActorEventType.Damaged, food.Handle, _eatDamage, 0, 0, food.X, food.Y);
            }
            actor.AttackCooldown = eatAge > 0 ? eatPeriod - eatAge % eatPeriod : eatPeriod;
            // Source order inside Zombie::Update: UpdatePlaying/UpdateEating -> Animate
            // (0x52BCA0, checks the already-completed reanim interval) -> UpdateReanim
            // (0x52C310 -> 0x471BC0, advances normalized mAnimTime by rate*0.01/N).
            CheckEatTimedEvents(actor, context);
            AdvanceEatReanim(actor);
            return;
        }

        var chilled = actor.ChilledTicks > 0;
        // Phase components (newspaper gasp, dancer finger-snap/hold/arm-raise, backup rising)
        // run before the walker and hold it in place without disabling the component itself.
        if (actor.WalkBlocked)
        {
            actor.WalkDeltaX = 0f;
            actor.Y = context.Host.GetRowY(actor.Row);
            // r90: a summoned Z_10 backup dancer also carries GraveRising while
            // BackupDancerComponent.StateRising so the presentation can clip it, but original
            // SummonBackupDancer sets SetAnimRate(0): its anim_walk stays frozen and must NOT run
            // the generic grave-riser gait advance below.
            if (actor.GraveRising && actor.Definition.BackupDancer is null)
            {
                // Zombie::Update decrements mPhaseCounter and calls UpdateZombieRiseFromGrave,
                // whose early return skips UpdateActions/UpdateWalking, but the same Update
                // still calls UpdateReanim at tick end. The walk clip is therefore advanced
                // at the existing _ground rate while the actor stays at grave X-25.
                var risingWalk = ActiveWalk(actor);
                if (risingWalk is not null)
                {
                    var risingRate = risingWalk.AnimRateFps(actor.Speed, actor.WalkAnimation) *
                                     (actor.ChilledTicks > 0 ? 0.5f : 1f);
                    actor.WalkRateFps = risingRate;
                    var graveX = actor.X;
                    AdvanceGait(actor, risingWalk, risingRate);
                    actor.X = graveX;
                    actor.WalkDeltaX = 0f;
                }
            }
            return;
        }
        var factor = chilled ? actor.ChillSpeedFactor : 1f;
        var frameBefore = actor.WalkFrame;
        var walk = ActiveWalk(actor);
        if (walk is not null)
        {
            // Source UpdateAnimSpeed: mVelX * (frameCount/distance) * 47 / scale;
            // ApplyAnimRate halves the rate when chilled. UpdateWalking samples the same
            // _ground frame pair the body reanim is on, so world X and the rendered
            // (count-1-interval) loop stay together without an extra held last frame.
            var rate = walk.AnimRateFps(actor.Speed, actor.WalkAnimation) * (chilled ? 0.5f : 1f);
            actor.WalkRateFps = rate;
            AdvanceGait(actor, walk, rate);
        }
        else
        {
            var direction = (actor.WalkReverse ^ actor.MindControlled) ? -1f : 1f;
            actor.X -= actor.Speed * factor * direction;
            actor.WalkDeltaX = -actor.Speed * factor * direction;
        }

        actor.Y = context.Host.GetRowY(actor.Row);

        // r54: stop for an opposite-state zombie in reach first; a mind-controlled walker
        // never acquires plants (it walks right, back towards the zombie spawn).
        var hasRivalTarget = context.Host.TryGetZombieFoodTarget(actor, out _);
        ActorTarget plant = default;
        var hasPlantTarget = !hasRivalTarget && !actor.MindControlled &&
                            context.Host.TryGetPlantTarget(actor, out plant);
        if (!hasRivalTarget && !hasPlantTarget)
        {
            actor.Phase = ActorPhase.Walking;
            return;
        }

        // Attack/idle animation switches on the next _ground frame event, not on an
        // arbitrary tick: the walker keeps the current step until the cursor advances.
        var frameEvent = walk is null || actor.WalkFrame != frameBefore;

        if (hasPlantTarget && _vault is { } vault && !actor.Vaulted && !actor.HeadDropped)
        {
            // Original UpdateZombiePolevaulter requires mHasHead && HEIGHT_ZOMBIE_NORMAL.
            // r60: local EN UpdateZombiePolevaulter 0x525dc0 is reached from UpdateActions
            // every 100 Hz tick (not only on a walk frame event): 0x525dd1 phase==0xb,
            // 0x525df5 FindPlantTarget(ATTACKTYPE_VAULT) -> 0x52e780 -> GetZombieAttackRect
            // 0x532140 with the PRE_VAULT rect (-29,0,70,115) at 0x522d30..0x522d4c.
            // TryGetPlantTarget supplies that rect for !Vaulted vault actors.
            if (vault.Spec is { } vaultSpec)
            {
                // Zombie::UpdateZombiePolevaulter 0x52E...: enter IN_VAULT, anim_jump at 24fps
                // PLAY_ONCE_AND_HOLD blend20, jumpDistance = mX - plant.mX - 80, mVelX =
                // jumpDistance / (frameCount/24*100), mHasObject=false on this trigger tick.
                actor.Phase = ActorPhase.Vaulting;
                actor.VaultDurationTicks = vaultSpec.JumpDurationTicks;
                actor.VaultElapsedTicks = 0;
                // r46 / R45A-02: PlayZombieReanim(anim_jump, PLAY_ONCE_AND_HOLD, 20, 24fps)
                // resets mAnimTime=0 / mLastFrameTime=-1; end-of-tick UpdateReanim supplies
                // the first step before the next Vaulting tick checks timed cues.
                actor.VaultAnimTime = 0f;
                actor.VaultAnimLastTime = -1f;
                actor.VaultTicks = vaultSpec.JumpDurationTicks;
                var jumpDistance = MathF.Truncate(actor.X) - plant.X - vaultSpec.JumpDistanceOffsetX;
                var duration = vaultSpec.JumpFrameCount * 100f / MathF.Max(1f, vaultSpec.JumpRateFps);
                actor.VaultSpeed = jumpDistance / MathF.Max(0.001f, duration);
                actor.VaultPoleDropped = true;
                return;
            }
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
        var entryEatPeriod = EatIntervalTicks(actor);
        var entryEatPhase = actor.AgeTicks % entryEatPeriod;
        actor.AttackCooldown = entryEatPhase == 0 ? entryEatPeriod : entryEatPeriod - entryEatPhase;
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
    /// r52: while chilled, 0x52EFF0 multiplies that mAnimRate by 0.5 (36→18, 20→10), so
    /// the normalized cursor and these timed events both progress at half speed.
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
        // r54 Hypno-shroom: Zombie::AnimateChewSound 4838-4849 — a chewing zombie whose
        // FindPlantTarget is an awake charm plant triggers floop + plant Die + StartMindControlled
        // instead of the normal chew cue/effect. Awake-only: sleeping Hypno is eaten normally.
        var charmProbe = context.Host.TryGetPlantTarget(actor, out var charmFood) ? charmFood : (ActorTarget?)null;
        if (charmProbe is { } probe && !probe.Sleeping &&
            probe.Definition?.FindComponent("charmOnBite") is not null)
        {
            var plantState = context.Host.FindActor(probe.Handle);
            if (plantState is not null && ActorSimulation.Charm(plantState, actor, context.Host))
                return;
        }
        // AnimateChewSound: FOLEY_CHOMP normally; a Wall-nut/Tall-nut/Pumpkin target selects
        // FOLEY_CHOMP_SOFT. The target's own ChewFeedback data names the cue (no actor id check).
        // FindPlantTarget is evaluated for the cue; on a lethal-chew tick there is no target and
        // the default chomp still plays. AnimateChewEffect refreshes the plant flash to max(old,25).
        var hasFood = context.Host.TryGetPlantTarget(actor, out var food);
        var feedback = hasFood ? food.Definition?.ChewFeedback : null;
        // r54: a mind-controlled zombie chewing another zombie with no plant target uses
        // FOLEY_CHOMP_SOFT (GOTY AnimateChewSound 4873-4882); normals keep FOLEY_CHOMP.
        var cue = feedback?.SoundCue is { Length: > 0 } chewCue ? chewCue : (actor.MindControlled ? "chomp_soft" : "chomp");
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
    /// r54 Zombie::UpdateEating 6876-6880 + EatZombie 7134-7142: chew an opposing zombie on the
    /// same global 4/8-tick eat cadence; 4 body damage (bypass shield + no hit flash, flags 9)
    /// through the normal damage pipeline; chew animation timed cues advance identically to plants.
    /// </summary>
    private void ChewZombieTarget(ActorInstance actor, ActorTarget rival, ActorContext context)
    {
        if (actor.HeadDropped)
        {
            AdvanceEatReanim(actor);
            return;
        }
        var eatPeriod = EatIntervalTicks(actor);
        var eatAge = actor.AgeTicks;
        if (eatAge > 0 && eatAge % eatPeriod == 0)
        {
            var rivalState = context.Host.FindActor(rival.Handle);
            if (rivalState is not null)
                ActorSimulation.ApplyDamage(rivalState, _eatDamage, DamageKind.Normal, context.Host,
                    DamageFlags.BypassShield | DamageFlags.DoesntCauseFlash);
        }
        actor.AttackCooldown = eatAge > 0 ? eatPeriod - eatAge % eatPeriod : eatPeriod;
        CheckEatTimedEvents(actor, context);
        AdvanceEatReanim(actor);
    }

    /// <summary>
    /// Reanimation::Update 0x471BC0: mLastFrameTime = current mAnimTime, then
    /// mAnimTime += mAnimRate * 0.01 / mFrameCount (float32); loop type 0 wraps when
    /// the new time exceeds 1.0. The old time is what next tick's Animate tests.
    /// </summary>
    private static void AdvanceJumpReanim(ActorInstance actor, VaultDefinition vault)
    {
        if (!float.IsFinite(vault.JumpRateFps) || vault.JumpRateFps <= 0f)
            return;
        var frames = Math.Max(1, vault.JumpFrameCount);
        // PLAY_ONCE_AND_HOLD: float32 accumulation clamps at 1.0 (mLoopCount becomes 1);
        // it never wraps. 0.2 fires on the 36th Vaulting tick, 0.4 on the 72nd for Z_05.
        var step = vault.JumpRateFps * 0.01f / frames;
        actor.VaultAnimLastTime = actor.VaultAnimTime;
        var next = actor.VaultAnimTime + step;
        actor.VaultAnimTime = next > 1f ? 1f : next;
    }

    /// <summary>
    /// r46 / R45A-02: local UpdateZombiePolevaulter checks Reanimation::ShouldTriggerTimedEvent
    /// (0x473b70) at 0x526038 for 0.2 (FOLEY_GRASSSTEP 0x4A) and at 0x5260a5 for 0.4
    /// (FOLEY_POLEVAULT 0x4E). The helper requires mLastFrameTime > 0 / positive rate and
    /// uses the normal half-open interval [mLastFrameTime, mAnimTime). Timings and cue names
    /// come only from VaultDefinition.TimedCues; the walker keys nothing off actor/legacy/level ids.
    /// </summary>
    private static void EmitJumpTimedCues(ActorInstance actor, VaultDefinition vault, ActorContext context)
    {
        if (vault.TimedCues is not { Count: > 0 } cues)
            return;
        if (actor.VaultAnimLastTime <= 0f || !(vault.JumpRateFps > 0f))
            return;
        var last = actor.VaultAnimLastTime;
        var current = actor.VaultAnimTime;
        foreach (var timed in cues)
        {
            if (timed is null || string.IsNullOrWhiteSpace(timed.Cue))
                continue;
            var fired = current >= last
                ? timed.Time >= last && timed.Time < current
                : timed.Time >= last || timed.Time < current;
            if (fired)
                context.Cue(timed.Cue);
        }
    }

    /// <summary>
    /// Reanimation::Update 0x471BC0: mLastFrameTime = current mAnimTime, then
    /// mAnimTime += mAnimRate * 0.01 / mFrameCount (float32); loop type 0 wraps when
    /// the new time exceeds 1.0. The old time is what next tick's Animate tests.
    /// </summary>
    private void AdvanceEatReanim(ActorInstance actor)
    {
        if (actor.Definition.Reanim is not { EatFrameCount: > 0 } visual)
            return;
        var frames = visual.EatFrameCount;
        // UpdateAnimSpeed sets mAnimRate=36/20 fps, then 0x52EFF0 halves the playing
        // track's rate when chilled. Reanimation::Update advances mAnimTime by rate*0.01/N.
        var rate = actor.Definition.EatAnimationRateFps * EatAnimationRateScale(actor.ChilledTicks > 0);
        var step = rate * 0.01f / frames;
        if (frames <= 0 || step <= 0f)
            return;
        var current = actor.EatAnimTime;
        actor.EatAnimLastTime = current;
        var next = current + step;
        while (next >= 1f)
            next -= 1f;
        actor.EatAnimTime = next;
    }

    /// <summary>Chilled eat period: ceil(eatIntervalTicks * chilledEatIntervalFactor), at least 1.
    /// Data 4 x 2.0 = 8 matches Zombie::UpdateEating 0x52F4C0 (mChilledCounter>0 ? 8 : 4).</summary>
    private int ChilledEatIntervalTicks
    {
        get
        {
            var scaled = _eatIntervalTicks * (double)_chilledEatIntervalFactor;
            if (!double.IsFinite(scaled) || scaled <= 0d)
                return _eatIntervalTicks;
            return scaled >= int.MaxValue ? int.MaxValue : Math.Max(1, (int)Math.Ceiling(scaled));
        }
    }

    /// <summary>Active EatPlant period from the actor's live chill state: base warm, scaled chilled.</summary>
    private int EatIntervalTicks(ActorInstance actor) =>
        actor.ChilledTicks > 0 ? ChilledEatIntervalTicks : _eatIntervalTicks;

    /// <summary>Zombie::UpdateAnimSpeed 0x52F050 -> 0x52EFF0: the eating reanim rate is
    /// multiplied by walker.chilledEatAnimationRateFactor (0.5) while chilled; warm is 1.
    /// Shared with ZombieActor so seek-driven and auto-advanced anim_eat use one rate.</summary>
    public float EatAnimationRateScale(bool chilled) =>
        chilled ? _chilledEatAnimationRateFactor : 1f;

    /// <summary>
    /// Zombie::StopEating (0x52f440) -> StartWalkAnim(20): when a zombie is killed while
    /// eating, the original clears mIsEating and rerolls PickRandomSpeed plus Rand(2)
    /// walk clip before PlayDeathAnim draws the death rate/clip. The dying phase prevents
    /// walking afterwards, but the walk values and RNG draw order stay observable.
    /// </summary>
    public void RollStopEatingForDeath(ActorInstance actor, IActorHost host)
    {
        var walk = ActiveWalk(actor);
        if (walk is null)
            return;
        PickRandomSpeed(actor, host);
        RollWalkAnimation(actor, host, walk);
        actor.WalkRateFps = walk.AnimRateFps(actor.Speed, actor.WalkAnimation);
        actor.WalkFrame = 0;
        actor.WalkFrameCursor = 0f;
        actor.WalkDeltaX = 0f;
    }

    /// <summary>Zombie::PickRandomSpeed: RandRangeFloat(speedMin, speedMax), also called by StartWalkAnim.</summary>
    private void PickRandomSpeed(ActorInstance actor, IActorHost host)
    {
        float min;
        float max;
        if (actor.Vaulted && _vault?.Spec is { } vault)
        {
            // After the vault the original phase is POST_VAULT, so PickRandomSpeed falls
            // through to the ordinary RandRangeFloat(0.23, 0.37) branch (not PRE_VAULT's .66...68).
            min = vault.PostVaultSpeedMin;
            max = vault.PostVaultSpeedMax;
        }
        else if (!actor.InPreVaultPhase && _vault?.Spec is { EnterPreVaultOnSpawn: true } spawn)
        {
            // Generic Initialize / StartWalkAnim calls (including the single preview roll)
            // run before phase=0xB. PickRandomSpeed's phase-0 branch is the ordinary range,
            // not the walker's primary PRE_VAULT range.
            min = spawn.SpawnSpeedMin;
            max = spawn.SpawnSpeedMax;
        }
        else
        {
            min = actor.WalkSpeedMinOverride ?? _speedMin;
            max = actor.WalkSpeedMaxOverride ?? _speedMax;
        }
        actor.Speed = max > min ? min + (float)host.Rng.NextFloatRange(max - min) : min;
    }

    /// <summary>Public re-roll for phase components (newspaper MAD, dancer snap) using the active PickRandomSpeed range.</summary>
    public void RerollSpeed(ActorInstance actor, IActorHost host) => PickRandomSpeed(actor, host);

    /// <summary>
    /// StartWalkAnim's default branch: Rand(2)==0 and anim_walk2 exists → anim_walk2,
    /// else anim_walk. FLAG_ZOMBIE still burns the Rand(2) call (keeps the wave RNG
    /// sequence intact) and forces the anim_walk2 branch.
    /// </summary>
    private void RollWalkAnimation(ActorInstance actor, IActorHost host, WalkDefinition? walk = null)
    {
        walk ??= _walk;
        if (walk is null)
            return;
        actor.WalkAnimation = walk.Animation;
        if (actor.WalkVariantRollDisabled)
            return;
        // StartWalkAnim always consumes Rand(2) before checking TrackExists(anim_walk2).
        var roll = host.Rng.NextBelow(2);
        if ((roll == 0 || walk.ForceAlternative) && !string.IsNullOrWhiteSpace(walk.AlternativeAnimation))
            actor.WalkAnimation = walk.AlternativeAnimation;
    }

    /// <summary>Primary run/walk before landing; the vault's post-walk (anim_walk) afterwards.</summary>
    private WalkDefinition? ActiveWalk(ActorInstance actor) => actor.ActiveWalk;

    /// <summary>
    /// Original UpdateZombiePolevaulter loop-end: mPosX -=150, phase=POST_VAULT, then
    /// StartWalkAnim(0): PickRandomSpeed falls to the ordinary range (actor.Vaulted is set
    /// before rolling), Rand(2) is burned and anim_walk becomes the active gait/_ground.
    /// </summary>
    private void CompleteVault(ActorInstance actor, VaultDefinition vault, IActorHost host)
    {
        actor.X -= vault.LandShiftX;
        actor.VaultTicks = 0;
        actor.Vaulted = true;
        actor.Phase = ActorPhase.Walking;
        var walk = vault.PostVaultWalk ?? _walk;
        if (walk is null)
            return;
        PickRandomSpeed(actor, host);
        RollWalkAnimation(actor, host, walk);
        actor.WalkRateFps = walk.AnimRateFps(actor.Speed, actor.WalkAnimation);
        actor.WalkFrame = 0;
        actor.WalkFrameCursor = 0f;
        actor.WalkDeltaX = 0f;
        actor.EatAnimTime = 0f;
        actor.EatAnimLastTime = -1f;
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

        // r54: a mind-controlled zombie walks backwards (Zombie::IsWalkingBackwards -> mPosX +=
        // speed); like WalkReverse this flips the shared gait displacement sign.
        var direction = (actor.WalkReverse ^ actor.MindControlled) ? -1f : 1f;
        actor.X += deltaX * direction;
        actor.WalkDeltaX = deltaX * direction;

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

/// <summary>
/// Generic row-area shooter (Fume-shroom; EN 1.0.0.1051 Plant::Fire seed 10 → DoRowAreaDamage(20, 2U),
/// FOLEY_FUME). It shares the ordinary shooter cadence and anim_shooting contract, but at
/// mShootingCounter==1 it applies a horizontal row-area hit (attack rect mX+60, width 340)
/// instead of spawning a projectile. Every living zombie in the same row whose body rect
/// [X+36, X+78] strictly overlaps the rect is hit with DamageFlags.HitsShieldAndBody (0b10):
/// shield and body/helmet both lose 20. All timings, rect, flags and cues come from component
/// params; no actor or level id is inspected.
/// </summary>
public sealed class RowAreaAttackComponent : IActorComponent
{
    private readonly ShootDefinition? _shoot;
    private readonly int _burstCount;
    private readonly int _launchRate;
    private readonly int _launchResetJitter;
    private readonly int _secondaryLaunchCounter;
    private readonly int _shotClipTicks;
    private readonly float _attackOffsetX;
    private readonly float _attackWidth;
    private readonly int _damage;
    private readonly DamageFlags _flags;
    private readonly DamageKind _kind;
    private readonly string _hitCue;
    private readonly string _attackCue;
    private readonly DamageRangeFlags _rangeFlags;
    // r60 Fume-cloud contract: UpdateShooting checks mShootingCounter==15 (elapsed ShotTick 35)
    // and calls AddAttachedParticle(mX+85, mY+31, RENDER_LAYER_PARTICLE row0, FUME_CLOUD).
    private readonly string _cloudParticle;
    private readonly int _cloudTick;
    private readonly float _cloudOffsetX;
    private readonly float _cloudOffsetY;
    private readonly int _cloudZIndex;
    private int _firedShotGeneration;

    public RowAreaAttackComponent(ComponentDefinition definition, ActorDefinition actor)
    {
        _shoot = actor.Shoot;
        _burstCount = Math.Max(1, definition.GetInt("burstCount", 1));
        _launchRate = Math.Max(1, definition.GetInt("launchRate", actor.AttackInterval));
        _launchResetJitter = Math.Max(1, definition.GetInt("launchResetJitter", 15));
        _secondaryLaunchCounter = _shoot is { SecondaryStartDelayTicks: > 0 }
            ? Math.Max(1, _launchRate - _shoot.SecondaryStartDelayTicks)
            : 0;
        _shotClipTicks = _shoot is null
            ? 0
            : (int)MathF.Ceiling(_shoot.FrameCount * 100f / MathF.Max(0.01f, _shoot.Rate));
        _attackOffsetX = definition.GetFloat("attackOffsetX", 60f);
        _attackWidth = Math.Max(1f, definition.GetFloat("attackWidth", 340f));
        _damage = Math.Max(0, definition.GetInt("damage", actor.Damage));
        // Original Fire passes 2U = DAMAGE_HITS_SHIELD_AND_BODY (bit 1).
        _flags = (DamageFlags)definition.GetInt("damageFlagsRaw", (int)DamageFlags.HitsShieldAndBody);
        _kind = definition.GetBool("explosiveDamage", false) ? DamageKind.Explosion : DamageKind.Normal;
        _hitCue = definition.GetString("hitCue", "splat");
        _attackCue = definition.GetString("attackCue", "fume");
        // Original Plant::GetDamageRangeFlags(FUME_SHROOM) = 9 (damage_grounds | damage_dogs).
        _rangeFlags = (DamageRangeFlags)definition.GetInt("damageRangeFlags",
            (int)(DamageRangeFlags.Ground | DamageRangeFlags.Dog));
        _cloudParticle = definition.GetString("cloudParticle", string.Empty);
        _cloudTick = definition.GetInt("cloudTick", 0);
        _cloudOffsetX = definition.GetFloat("cloudOffsetX", 85f);
        _cloudOffsetY = definition.GetFloat("cloudOffsetY", 31f);
        _cloudZIndex = definition.GetInt("cloudParticleZIndex", 45);
    }

    public string Type => "rowAreaAttack";
    public float AttackOffsetX => _attackOffsetX;
    public float AttackWidth => _attackWidth;
    public DamageFlags Flags => _flags;
    public DamageRangeFlags RangeFlags => _rangeFlags;
    public string CloudParticle => _cloudParticle;
    public int CloudTick => _cloudTick;
    public float CloudOffsetX => _cloudOffsetX;
    public float CloudOffsetY => _cloudOffsetY;
    public int CloudParticleZIndex => _cloudZIndex;

    /// <summary>Original FindTargetZombie against the same row-area attack rect that Fire() damages.</summary>
    internal bool HasTargetInAttackRect(ActorInstance actor, ActorContext context) =>
        context.Host.TryGetZombieTargetInAttackSpan(actor, actor.X + _attackOffsetX,
            actor.X + _attackOffsetX + _attackWidth, _rangeFlags, out _);

    public void OnSpawn(ActorInstance actor, ActorContext context)
    {
        // Same non-MakesSun PlantInitialize roll as ShooterComponent: Rand(launchRate+1).
        actor.AttackCooldown = context.Rng.NextBelow(_launchRate + 1);
        actor.ProjectileDefinition = null;
        actor.ShotActive = false;
        actor.ShotTick = 0;
        actor.ShotFrame = 0f;
        actor.ShotReleasePending = false;
        actor.ShotGeneration = 0;
        actor.PendingShotTick = 0;
        actor.PendingShotFrame = 0f;
        actor.PendingShotGeneration = 0;
        _firedShotGeneration = 0;
    }

    public void Tick(ActorInstance actor, ActorContext context)
    {
        if (actor.Sleeping)
            return;
        if (_shoot is null)
            return;

        // UpdateShooting runs before UpdateShooter in the original 100 Hz update.
        if (actor.ShotActive)
            AdvanceShot(actor, context);

        actor.AttackCooldown--;
        if (actor.AttackCooldown <= 0)
        {
            actor.AttackCooldown = _launchRate - context.Rng.NextBelow(_launchResetJitter);
            actor.BurstRemaining = 0;
            if (HasTargetInAttackRect(actor, context))
                StartShot(actor, context);
        }
        if (_burstCount > 1 && _secondaryLaunchCounter > 0 &&
            actor.AttackCooldown == _secondaryLaunchCounter &&
            HasTargetInAttackRect(actor, context))
        {
            if (actor.BurstRemaining > 0)
                actor.BurstRemaining--;
            StartShot(actor, context, secondary: true);
        }
    }

    private void StartShot(ActorInstance actor, ActorContext context, bool secondary = false)
    {
        actor.ShotGeneration++;
        actor.ShotActive = true;
        actor.ShotTick = 0;
        actor.ShotFrame = 0f;
        if (!secondary && _burstCount > 1)
            actor.BurstRemaining = _burstCount - 1;
        context.Report(ActorEventType.ShotStarted, 0, _shoot!.Counter, 0, 0, actor.X, actor.Y);
    }

    private void AdvanceShot(ActorInstance actor, ActorContext context)
    {
        var shoot = _shoot!;
        actor.ShotTick++;
        actor.ShotFrame = actor.ShotTick * shoot.Rate / 100f;
        // Plant::UpdateShooting: mShootingCounter-- then (FUME) when it equals 15 add the
        // attached FumeCloud at (mX+85, mY+31) on the PARTICLE row0 render order. The
        // counter starts at 50 (shoot.Counter), so it hits 15 on the 35th update.
        if (_cloudParticle.Length > 0 && _cloudTick > 0 && actor.ShotTick == _cloudTick)
            context.ReportParticle(_cloudParticle, actor.X + _cloudOffsetX, actor.Y + _cloudOffsetY, _cloudZIndex);
        // mShootingCounter decrements to 1 on elapsed tick Counter-1 -> Fire().
        if (_firedShotGeneration != actor.ShotGeneration && actor.ShotTick >= shoot.FireTick)
        {
            _firedShotGeneration = actor.ShotGeneration;
            Fire(actor, context);
        }
        // mShootingCounter drifts on 1 until the one-shot clip's mLoopCount>0; the original
        // returns to idle on the following update. ShotTick>clipTicks drops the seek here.
        if (actor.ShotTick > _shotClipTicks)
        {
            actor.ShotActive = false;
            // r57: body-layer shooters (Fume-shroom) restore the reanim definition FPS at clip
            // completion (GOTY UpdateShooting 3411-3414) without an RNG draw.
            PlantAnimationRates.OnBodyShootingClipCompleted(actor);
        }
    }

    private void Fire(ActorInstance actor, ActorContext context)
    {
        var left = actor.X + _attackOffsetX;
        var right = left + _attackWidth;
        var spec = new RowAreaDamageSpec(actor.Handle, actor.Row, left, right, _damage, _flags, _kind, _rangeFlags);
        // Plant::DoRowAreaDamage: for each same-row eligible zombie in board order it calls
        // TakeDamage(20, flags 2) and IMMEDIATELY PlayFoley(FOLEY_SPLAT) inside the loop. The
        // callback lets the real bridge interleave each hit's damage and its splat cue; mocked
        // hosts inherit the legacy (apply all, then N callbacks) fallback. Plant::Fire then
        // plays FOLEY_FUME after the loop whether or not anything was hit.
        var hits = context.Host.RowAreaDamageRequest(actor, in spec, () =>
        {
            if (_hitCue.Length > 0)
                context.Cue(_hitCue);
        });
        if (_attackCue.Length > 0)
            context.Cue(_attackCue);
        actor.ShotsFired++;
        context.Report(ActorEventType.Shot, 0, hits, _damage, (int)_flags, left, right);
    }
}

/// <summary>
/// Generic proximity-hide behaviour (Scaredy-shroom; GOTY Plant.cpp UpdateScaredyShroom 1314-1376).
/// READY → LOWERING (anim_scared PLAY_ONCE_AND_HOLD @10fps, 13 frames = 130 ticks) → SCARED
/// (anim_scaredidle REANIM_LOOP: 11 frames @ the retained 10fps; PlayBodyReanim(..., 0.0f)
/// does not assign mAnimRate when theAnimRate &lt;= 0) → RAISING (anim_grow @ RandRangeFloat(7,12)
/// fps, 10 frames) → READY. r92.
/// Every tick with mShootingCounter&gt;0 skips the state machine. While any non-READY state the
/// shooter's mLaunchCounter is restored to mLaunchRate BEFORE UpdateShooter decrements it.
/// Threat test: non-dead zombie in rows actor.Row±rowSpan with original
/// GetCircleRectOverlap(center=(actor.X+offsetX, actor.Y+offsetY), radius=120, GetZombieRect()).
/// All geometry, frame counts, rates and the launch rate come from component params.
/// </summary>
public sealed class ThreatHideComponent : IActorComponent
{
    public const int StateReady = 0;
    public const int StateLowering = 1;
    public const int StateScared = 2;
    public const int StateRaising = 3;

    private readonly float _centerOffsetX;
    private readonly float _centerOffsetY;
    private readonly float _radiusPixels;
    private readonly int _rowSpan;
    private readonly int _hideTicks;
    private readonly int _raiseFrames;
    private readonly float _raiseRateMinFps;
    private readonly float _raiseRateMaxFps;
    private readonly int _launchRate;

    public ThreatHideComponent(ComponentDefinition definition, ActorDefinition actor)
    {
        _ = actor;
        _centerOffsetX = definition.GetFloat("centerOffsetX", 0f);
        _centerOffsetY = definition.GetFloat("centerOffsetY", 20f);
        _radiusPixels = Math.Max(0.01f, definition.GetFloat("radiusPixels", 120f));
        _rowSpan = Math.Max(0, definition.GetInt("rowSpan", 1));
        var hideFrames = Math.Max(1, definition.GetInt("hideAnimationFrames", 13));
        var hideRate = Math.Max(0.01f, definition.GetFloat("hideAnimationFps", 10f));
        _hideTicks = (int)MathF.Ceiling(hideFrames * 100f / hideRate);
        _raiseFrames = Math.Max(1, definition.GetInt("raiseAnimationFrames", 10));
        _raiseRateMinFps = Math.Max(0.01f, definition.GetFloat("raiseRateMinFps", 7f));
        _raiseRateMaxFps = Math.Max(_raiseRateMinFps, definition.GetFloat("raiseRateMaxFps", 12f));
        _launchRate = Math.Max(1, definition.GetInt("launchRate", 150));
    }

    public string Type => "threatHide";
    public float RadiusPixels => _radiusPixels;
    public int HideTicks => _hideTicks;
    public float RaiseRateMinFps => _raiseRateMinFps;
    public float RaiseRateMaxFps => _raiseRateMaxFps;

    public void OnSpawn(ActorInstance actor, ActorContext context)
    {
        actor.State = StateReady;
        actor.StateTimer = 0;
    }

    public void Tick(ActorInstance actor, ActorContext context)
    {
        // r59: sleeping Scaredy-shroom never sees threats or runs UpdateScaredyShroom;
        // plant.Sleeping is set/cleared only by PlantSleepRules.SetSleeping.
        if (actor.Sleeping)
            return;
        // UpdateScaredyShroom: if (mShootingCounter > 0) return; — including the post-fire
        // tail during which the shooter keeps ShotActive true (holdShotAfterRelease).
        if (actor.ShotActive)
            return;

        var threat = context.Host.TryGetZombieNearPoint(actor,
            actor.X + _centerOffsetX, actor.Y + _centerOffsetY, _radiusPixels, _rowSpan, out _);
        switch (actor.State)
        {
            case StateReady:
                if (threat)
                {
                    actor.State = StateLowering;
                    actor.StateTimer = _hideTicks;
                    context.Report(ActorEventType.StateChanged, 0, StateLowering, 0, 0, actor.X, actor.Y);
                }
                break;
            case StateLowering:
                if (actor.StateTimer > 0)
                    actor.StateTimer--;
                if (actor.StateTimer <= 0)
                {
                    actor.State = StateScared;
                    actor.StateTimer = 0;
                    context.Report(ActorEventType.StateChanged, 0, StateScared, 0, 0, actor.X, actor.Y);
                }
                break;
            case StateScared:
                if (!threat)
                {
                    // Original RandRangeFloat(7.0f, 12.0f) consumes the shared board RNG and
                    // feeds BOTH the raising StateTimer and the anim_grow body rate (1357).
                    var roll = (float)context.Rng.NextFloatRange(_raiseRateMaxFps - _raiseRateMinFps);
                    var rate = _raiseRateMinFps + roll;
                    PlantAnimationRates.StoreStateRate(actor, StateRaising, rate);
                    actor.State = StateRaising;
                    actor.StateTimer = Math.Max(1, (int)MathF.Ceiling(_raiseFrames * 100f / rate));
                    context.Report(ActorEventType.StateChanged, 0, StateRaising, 0, 0, actor.X, actor.Y);
                }
                break;
            case StateRaising:
                if (actor.StateTimer > 0)
                    actor.StateTimer--;
                if (actor.StateTimer <= 0)
                {
                    actor.State = StateReady;
                    actor.StateTimer = 0;
                    // GOTY 1367 / local 0x460060: raising completes -> shared RandRangeFloat(10,15)
                    // for the idle body rate. The range is the state-0 StateAnimations entry.
                    PlantAnimationRates.RollStateRangeOnEnter(actor, StateReady, context.Rng);
                    context.Report(ActorEventType.StateChanged, 0, StateReady, 0, 0, actor.X, actor.Y);
                }
                break;
        }
        // UpdateScaredyShroom tail: mLaunchCounter = mLaunchRate while not READY. This runs
        // before the shooter component Tick (component order), so UpdateShooter decrements
        // it to 149 on the same tick; coming back READY resumes from that value (≈150).
        if (actor.State != StateReady)
            actor.AttackCooldown = _launchRate;
    }
}
