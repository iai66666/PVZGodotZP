using System;
using System.Collections.Generic;
using PVZGodotZP.Core;

namespace PVZGodotZP.Actors;

/// <summary>
/// v1.0.21 ZomBotany plant-head zombies (1051 EN; work/coffee_ref_repo/src/Lawn/Zombie.cpp):
///   ZOMBIE_PEA_HEAD       UpdateZombiePeaHead 2322-2361
///   ZOMBIE_GATLING_HEAD   UpdateZombieGatlingHead 2444-2488
///   ZOMBIE_JALAPENO_HEAD  UpdateZombieJalapenoHead 2396-2442 + ZombieInitialize 783-804
///   ZOMBIE_SQUASH_HEAD    UpdateZombieSquashHead 2490-2614 + ZombieInitialize 832-856
/// All numbers live in the actor JSON component params, never in actor/level id branches.
/// </summary>
public sealed class ZomBotanyShooterComponent : IActorComponent
{
    private readonly ProjectileDefinition? _projectile;
    private readonly int _initialCounter;
    private readonly int _shootAnimCounter;
    private readonly int _resetCounter;
    private readonly HashSet<int> _shotCounters;
    private readonly string _bodyTrack;
    private readonly string _shootCue;
    private readonly float _originOffsetX;
    private readonly float _originOffsetY;
    private readonly float _fallbackOriginX;
    private readonly float _fallbackOriginY;
    private readonly bool _subtractAltitude;

    public ZomBotanyShooterComponent(ComponentDefinition definition, ActorDefinition actor, ActorCatalog catalog)
    {
        _ = actor;
        _initialCounter = Math.Max(1, definition.GetInt("initialCounter", 150));
        _shootAnimCounter = definition.GetInt("shootAnimCounter", 35);
        _resetCounter = Math.Max(1, definition.GetInt("resetCounter", 150));
        _shotCounters = new HashSet<int>(definition.GetIntList("shotCounters"));
        var projectileId = definition.GetString("projectileId", "ZOMBIE_PEA");
        _projectile = catalog.TryGetProjectile(projectileId, out var projectile) ? projectile : null;
        _bodyTrack = definition.GetString("bodyTrack", "anim_head1");
        _originOffsetX = definition.GetFloat("originOffsetX", -9f);
        _originOffsetY = definition.GetFloat("originOffsetY", 6f);
        _subtractAltitude = definition.GetBool("subtractAltitude", false);
        _shootCue = definition.GetString("shootCue", "throw");
        _fallbackOriginX = definition.GetFloat("fallbackOriginX", 50f);
        _fallbackOriginY = definition.GetFloat("fallbackOriginY", 40f);
    }

    public string Type => "zomBotanyShooter";
    /// <summary>Original Zombie::mPhaseCounter (decremented at Update top while awake).</summary>
    public int Counter { get; private set; }
    /// <summary>True between the shoot-animation tick and the return to idle.</summary>
    public bool Shooting { get; private set; }
    public int ShotSerial { get; private set; }
    public int ShootAnimSerial { get; private set; }

    public void OnSpawn(ActorInstance actor, ActorContext context)
    {
        _ = actor; _ = context;
        Counter = _initialCounter;
        Shooting = false;
        ShotSerial = 0;
        ShootAnimSerial = 0;
    }

    public void Tick(ActorInstance actor, ActorContext context)
    {
        // UpdateActions runs only for a living, non-immobilized zombie; the head routines early-return !mHasHead.
        if (!actor.IsAlive || actor.HeadDropped || actor.Immobilized ||
            actor.Phase is ActorPhase.Dying or ActorPhase.Dead)
            return;
        if (Counter > 0)
            Counter--;
        if (Counter == _shootAnimCounter)
        {
            Shooting = true;
            ShootAnimSerial++;
        }
        if (_shotCounters.Contains(Counter))
        {
            // Pea head: FOLEY_THROW at 0; gatling: 18/35/51/68 (18,35,51,68 all audibly one throw cue).
            context.Cue(_shootCue);
            Fire(actor, context);
            ShotSerial++;
        }
        if (Counter == 0)
        {
            Shooting = false;
            Counter = _resetCounter;
        }
    }

    private void Fire(ActorInstance actor, ActorContext context)
    {
        if (_projectile is null)
            return;
        // Source: body reanim GetCurrentTransform(FindTrackIndex("anim_head1")).mTransX/Y added to
        // mPosX/mPosY (raw reanim track translation, NO visual-root overlay, NO half-cel pivot),
        // minus 9 X, plus 6 Y and (pea head only) minus mAltitude. Host returns State.X/Y + raw
        // track translation; bare hosts fall back to a documented actor-origin offset.
        float x, y;
        if (context.Host.TryGetActorTrackOrigin(actor, _bodyTrack, out var origin))
        {
            x = origin.X + _originOffsetX;
            y = origin.Y + _originOffsetY - (_subtractAltitude ? actor.Altitude : 0f);
        }
        else
        {
            x = actor.X + _fallbackOriginX;
            y = actor.Y + _fallbackOriginY - (_subtractAltitude ? actor.Altitude : 0f);
        }
        // PROJECTILE_ZOMBIE_PEA + mMotionType=MOTION_BACKWARDS: 3.33 px/tick left, 20 damage.
        context.Host.SpawnProjectileRequest(actor, _projectile, x, y, actor.Row, -1);
    }
}

/// <summary>
/// ZOMBIE_JALAPENO_HEAD. ZombieInitialize 783-804: mBodyHealth=500, mPhaseCounter =
/// (int)((275 + Rand(175)) / mVelX) * 2. UpdateZombieJalapenoHead 2396-2442: at zero,
/// FOLEY_JALAPENO_IGNITE + FOLEY_JUICY, DoFwoosh(row), ShakeBoard(3,-4), Die() every
/// on-ground plant in the row (mPlantsEaten++), then DieNoLoot() (no corpse, no loot).
/// </summary>
public sealed class ZomBotanyJalapenoComponent : IActorComponent
{
    private readonly int _distanceBase;
    private readonly int _distanceRandom;
    private readonly int _limbSpeedFactor;
    private readonly List<string> _detonationCues;
    private readonly int _shakeTicks, _shakeX, _shakeY;
    private readonly string _fwooshReanim, _fwooshAnimation, _fwooshDoneAnimation;
    private readonly int _fwooshCount, _fwooshCountdownTicks, _fwooshFadeTicks, _fwooshZOffset;
    private readonly float _fwooshSpanX, _fwooshStartX, _fwooshYOffset;
    private readonly float _fwooshRateMin, _fwooshRateMax, _fwooshScaleMin, _fwooshScaleMax, _fwooshDoneRateFps;

    public ZomBotanyJalapenoComponent(ComponentDefinition definition, ActorDefinition actor, ActorCatalog catalog)
    {
        _ = actor; _ = catalog;
        _distanceBase = definition.GetInt("distanceBase", 275);
        _distanceRandom = Math.Max(1, definition.GetInt("distanceRandom", 175));
        _limbSpeedFactor = definition.GetInt("limbSpeedFactor", 2);
        _detonationCues = definition.GetStringList("detonationCues");
        _shakeTicks = Math.Max(0, definition.GetInt("shakeTicks", 12));
        _shakeX = definition.GetInt("shakeX", 3);
        _shakeY = definition.GetInt("shakeY", -4);
        _fwooshReanim = definition.GetString("fwooshReanim", string.Empty);
        _fwooshAnimation = definition.GetString("fwooshAnimation", "anim_flame");
        _fwooshDoneAnimation = definition.GetString("fwooshDoneAnimation", "anim_done");
        _fwooshCount = Math.Max(0, definition.GetInt("fwooshCount", 12));
        _fwooshSpanX = definition.GetFloat("fwooshSpanX", 750f);
        _fwooshStartX = definition.GetFloat("fwooshStartX", 10f);
        _fwooshYOffset = definition.GetFloat("fwooshYOffset", -10f);
        _fwooshRateMin = definition.GetFloat("fwooshRateMin", 0.7f);
        _fwooshRateMax = definition.GetFloat("fwooshRateMax", 1.3f);
        _fwooshScaleMin = definition.GetFloat("fwooshScaleMin", 0.9f);
        _fwooshScaleMax = definition.GetFloat("fwooshScaleMax", 1.1f);
        _fwooshDoneRateFps = definition.GetFloat("fwooshDoneRateFps", 15f);
        _fwooshCountdownTicks = Math.Max(0, definition.GetInt("fwooshCountdownTicks", 100));
        _fwooshFadeTicks = Math.Max(1, definition.GetInt("fwooshFadeTicks", 50));
        _fwooshZOffset = definition.GetInt("fwooshZOffset", 8);
    }

    public string Type => "zomBotanyJalapeno";
    public int Counter { get; private set; }
    public bool Triggered { get; private set; }

    public void OnSpawn(ActorInstance actor, ActorContext context)
    {
        Triggered = false;
        // Switch branch runs after LoadReanim's speed rolls, so mVelX is the surviving roll.
        var distance = _distanceBase + context.Rng.NextBelow(_distanceRandom);
        var speed = MathF.Max(0.0001f, actor.Speed);
        Counter = (int)(distance / speed) * _limbSpeedFactor;
    }

    public void Tick(ActorInstance actor, ActorContext context)
    {
        if (Triggered || !actor.IsAlive || actor.HeadDropped || actor.Immobilized ||
            actor.Phase is ActorPhase.Dying or ActorPhase.Dead)
            return;
        if (Counter > 0)
            Counter--;
        if (Counter != 0)
            return;
        Triggered = true;
        foreach (var cue in _detonationCues)
            if (cue.Length > 0)
                context.Cue(cue);
        // Board::DoFwoosh: 3 shared RNG draws per flame, identical to the Jalapeno plant branch.
        if (_fwooshCount > 0 && _fwooshReanim.Length > 0)
        {
            var flames = new List<FwooshFlame>(_fwooshCount);
            var span = Math.Max(1, _fwooshCount - 1);
            for (var i = 0; i < _fwooshCount; i++)
            {
                var rateMultiplier = _fwooshRateMin + (float)context.Rng.NextFloatRange(_fwooshRateMax - _fwooshRateMin);
                var scale = _fwooshScaleMin + (float)context.Rng.NextFloatRange(_fwooshScaleMax - _fwooshScaleMin);
                var flip = context.Rng.NextBelow(2) == 0 ? -1f : 1f;
                var flameX = _fwooshSpanX * i / span + _fwooshStartX;
                var flameY = context.Host.GetBoardPosYBasedOnRow(flameX + 10f, actor.Row) + _fwooshYOffset;
                flames.Add(new FwooshFlame(flameX, flameY, rateMultiplier, scale * flip, 1f));
            }
            var fwoosh = new FwooshSpec(actor.Row, _fwooshReanim, _fwooshAnimation,
                _fwooshDoneAnimation, _fwooshDoneRateFps, _fwooshCountdownTicks, _fwooshFadeTicks,
                RowBandZ.HighestEffect(actor.Row), flames);
            context.Host.FwooshRequest(actor, in fwoosh);
        }
        if (_shakeTicks > 0)
            context.ScreenShake(_shakeX, _shakeY, _shakeTicks);
        // Die() every plant on this row that is on the ground (not flying / not mid-Squash).
        var plants = context.Host.PlantInstances;
        for (var i = 0; i < plants.Count; i++)
        {
            var plant = plants[i];
            if (plant is null || !plant.IsPlant || !plant.IsAlive || plant.RemoveRequested)
                continue;
            if (plant.Row != actor.Row || PlantStackRules.IsNotOnGround(plant))
                continue;
            var target = new ActorTarget(plant.Handle, plant.ActorId, plant.X, plant.Y, plant.Row, plant.Health,
                plant.Definition, plant.CanBeEaten, plant.Sleeping);
            context.Host.DamageRequest(actor, target, 1_000_000, DamageKind.Explosion);
        }
        // DieNoLoot: no anim_death / corpse fade / coins; the zombie disappears this tick.
        ActorSimulation.DieNoLoot(actor, context.Host);
    }
}

/// <summary>
/// ZOMBIE_SQUASH_HEAD. ZombieInitialize 832-856 sets phase SQUASH_PRE_LAUNCH.
/// UpdateZombieSquashHead 2490-2614: once mIsEating becomes true, StopEating + body anim_idle@12,
/// mHasHead=false, head detaches with anim_jumpup@24, rises 95 ticks (ease-in-out to the cell
/// centre), anim_jumpdown@60 for 10 ticks, SquishAllInSquare at counter 2, ShakeBoard(1,4) +
/// FOLEY_THUMP at 0, then head removed and TakeDamage(1800, 9U).
/// Component must be evaluated BEFORE the walker in the components array: like the source
/// UpdateActions (before UpdateZombiePosition/CheckIfPreyCaught) it launches on the tick after
/// eating began, preventing any second bite.
/// </summary>
public sealed class ZomBotanySquashComponent : IActorComponent
{
    public const int PhasePreLaunch = 0;
    public const int PhaseRising = 1;
    public const int PhaseFalling = 2;
    public const int PhaseDoneFalling = 3;

    private readonly int _risingTicks;
    private readonly int _fallingTicks;
    private readonly int _doneTicks;
    private readonly int _finalDamage;
    private readonly int _launchShakeTicks;
    private readonly int _phumpShakeTicks;
    private readonly List<string> _phumpCues;

    public ZomBotanySquashComponent(ComponentDefinition definition, ActorDefinition actor, ActorCatalog catalog)
    {
        _ = actor; _ = catalog;
        _risingTicks = Math.Max(1, definition.GetInt("risingTicks", 95));
        _fallingTicks = Math.Max(1, definition.GetInt("fallingTicks", 10));
        _doneTicks = Math.Max(1, definition.GetInt("doneTicks", 100));
        _finalDamage = definition.GetInt("finalDamage", 1800);
        _launchShakeTicks = Math.Max(0, definition.GetInt("launchShakeTicks", 0));
        _phumpShakeTicks = Math.Max(0, definition.GetInt("phumpShakeTicks", 12));
        _phumpCues = definition.GetStringList("phumpCues");
    }

    public string Type => "zomBotanySquash";
    public int Phase { get; private set; }
    public int Counter { get; private set; }
    public bool Launched { get; private set; }
    public bool HeadRemoved { get; private set; }
    /// <summary>Detached head origin in stage world X (source mPosX + aPosX + 6).</summary>
    public float HeadWorldX { get; private set; }
    /// <summary>Detached head origin in stage world Y (source mPosY + aPosY - 21).</summary>
    public float HeadWorldY { get; private set; }
    public int HeadClip { get; private set; } // 0 = jumpup, 1 = jumpdown
    public int LaunchSerial { get; private set; }
    public int JumpDownSerial { get; private set; }
    public int ThumpSerial { get; private set; }

    public void OnSpawn(ActorInstance actor, ActorContext context)
    {
        _ = actor; _ = context;
        Phase = PhasePreLaunch;
        Counter = 0;
        Launched = false;
        HeadRemoved = false;
    }

    public void Tick(ActorInstance actor, ActorContext context)
    {
        if (!actor.IsAlive || actor.Phase is ActorPhase.Dying or ActorPhase.Dead || actor.Immobilized)
            return;
        switch (Phase)
        {
            case PhasePreLaunch:
                // mHasHead && mIsEating && phase==PRE_LAUNCH. Walker ran previously: EatingActive
                // is the source mIsEating from the previous tick's CheckIfPreyCaught.
                if (actor.HeadDropped || !actor.EatingActive)
                    return;
                Launch(actor, context);
                break;
            case PhaseRising:
                if (Counter > 0) Counter--;
                UpdateRising(actor, context);
                if (Counter == 0)
                {
                    Phase = PhaseFalling;
                    Counter = _fallingTicks;
                    HeadClip = 1;
                    JumpDownSerial++;
                }
                break;
            case PhaseFalling:
                if (Counter > 0) Counter--;
                UpdateFalling(actor, context);
                if (Counter == 0)
                {
                    Phase = PhaseDoneFalling;
                    Counter = _doneTicks;
                    if (_phumpShakeTicks > 0) context.ScreenShake(1, 4, _phumpShakeTicks);
                    foreach (var cue in _phumpCues) if (cue.Length > 0) context.Cue(cue);
                    ThumpSerial++;
                }
                break;
            case PhaseDoneFalling:
                if (Counter > 0) Counter--;
                if (Counter == 0)
                {
                    HeadRemoved = true;
                    // TakeDamage(1800, 9U) = BypassShield | DoesntCauseFlash; lethal -> normal death clip.
                    ActorSimulation.ApplyDamage(actor, _finalDamage, DamageKind.Normal, context.Host,
                        DamageFlags.BypassShield | DamageFlags.DoesntCauseFlash);
                }
                break;
        }
    }

    private void Launch(ActorInstance actor, ActorContext context)
    {
        Launched = true;
        LaunchSerial++;
        // StopEating() -> StartWalkAnim(20): PickRandomSpeed + Rand(2), then body anim_idle@12 loop.
        var walker = actor.GetComponent<WalkerComponent>();
        walker?.RollStopEatingForDeath(actor, context.Host);
        actor.EatingActive = false;
        actor.EatRestartPending = false;
        actor.EatAnimTime = 0f;
        actor.EatAnimLastTime = -1f;
        actor.Phase = ActorPhase.Walking;
        // mHasHead=false: no further chewing (CheckIfPreyCaught early return), headless bleed
        // (UpdatePlaying isDying branch) runs while DONE_FALLING counts down.
        actor.DropHeadSilentlyForZomBotany();
        actor.WalkBlocked = true;
        actor.WalkDeltaX = 0f;
        Phase = PhaseRising;
        Counter = _risingTicks;
        HeadClip = 0;
        UpdateRising(actor, context);
        if (_launchShakeTicks > 0) context.ScreenShake(1, 4, _launchShakeTicks);
    }

    private static int DestinationX(ActorInstance actor, ActorContext context)
    {
        var col = BoardGeometry.PixelToGridXKeepOnBoard((int)MathF.Floor(actor.X));
        return context.Host.GetGridPixelX(col);
    }

    private void UpdateRising(ActorInstance actor, ActorContext context)
    {
        var destX = DestinationX(actor, context);
        var posX = AnimateCurve(50f, 20f, Counter, 0f, destX - actor.X, easeInOut: true);
        var posY = AnimateCurve(50f, 20f, Counter, 0f, -20f, easeInOut: true);
        HeadWorldX = actor.X + posX + 6f;
        HeadWorldY = actor.Y + posY - 21f;
    }

    private void UpdateFalling(ActorInstance actor, ActorContext context)
    {
        var destX = DestinationX(actor, context);
        var posY = AnimateCurve(10f, 0f, Counter, -20f, 74f, easeInOut: false);
        HeadWorldX = destX + 6f;
        HeadWorldY = actor.Y - 21f + posY;
        if (Counter == 2)
        {
            // SquishAllInSquare(PixelToGridXKeepOnBoard(mX, mY), mRow, ATTACKTYPE_CHEW).
            var col = BoardGeometry.PixelToGridXKeepOnBoard((int)MathF.Floor(actor.X));
            context.Host.SquishPlantsInCellRequest(actor, col, actor.Row);
        }
    }

    /// <summary>PvzpAnimateCurveFloat: warped age = (age-start)/(end-start) (float), clamped
    /// 0..1; CURVE_EASE_IN_OUT warps with S(S(t)), S(t)=3t^2-2t^3; result rounded away from zero
    /// for the original integer AnimateCurve callers.</summary>
    public static float AnimateCurve(float start, float end, float age, float from, float to, bool easeInOut)
    {
        var t = (age - start) / (end - start);
        if (t <= 0f) return from;
        if (t >= 1f) return to;
        if (easeInOut)
        {
            var s = 3f * t * t - 2f * t * t * t;
            t = 3f * s * s - 2f * s * s * s;
        }
        return from + (to - from) * t;
    }
}
