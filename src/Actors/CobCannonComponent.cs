using System;
using PVZGodotZP.Core;

namespace PVZGodotZP.Actors;

/// <summary>R148 P3a COB_CANNON state machine (Plant.cpp 443-451,1669-1706,3401-3415,
/// 4461-4475,4758-4768, UpdateShooting 3205-3418). States are the source Plant enum:
/// ARMING60(countdown500) -> LOADING61(anim_charge15f@12s, 0.5s cue shoop) -> READY62 ->
/// FIRING63(shooting counter206, anim_shooting42f@12s; counter==1 spawn COBBIG) ->
/// wait counter0 and anim complete(350t) -> ARMING countdown3000 -> charge125 -> READY.</summary>
public sealed class CobCannonComponent : IActorComponent
{
    public const int StateArming = 60;
    public const int StateLoading = 61;
    public const int StateReady = 62;
    public const int StateFiring = 63;

    private readonly ProjectileDefinition _projectile;
    private readonly int _armingTicks, _reloadTicks, _fireCounter;
    private readonly int _chargeFrames, _fireFrames;
    private readonly int _fireClipTicks;
    private readonly float _chargeRateFps, _fireRateFps;
    private readonly int _chargeCueTicks, _launchCueTicks;
    private readonly float _originX, _originY;
    private readonly string _chargeCue, _launchCue;
    private int _chargingTicksElapsed, _chargingAnimTicksRemaining, _loadingElapsed;
    private int _firingElapsed, _firingAnimTicksRemaining;
    private bool _chargeCueFired, _launchCueFired, _projectileFired;
    private float _clickTargetX, _clickTargetY;

    public CobCannonComponent(ComponentDefinition definition, ActorDefinition actor, ActorCatalog catalog)
    {
        var projectileId = definition.GetString("projectileId", "COBBIG");
        _projectile = catalog.GetProjectile(projectileId);
        _armingTicks = Math.Max(1, definition.GetInt("armingTicks", 500));
        _reloadTicks = Math.Max(1, definition.GetInt("reloadTicks", 3000));
        _fireCounter = Math.Max(2, definition.GetInt("fireCounter", 206));
        _chargeFrames = Math.Max(1, definition.GetInt("chargeFrames", 15));
        _fireFrames = Math.Max(1, definition.GetInt("fireFrames", 42));
        _chargeRateFps = Math.Max(0.01f, definition.GetFloat("chargeRateFps", 12f));
        _fireRateFps = Math.Max(0.01f, definition.GetFloat("fireRateFps", 12f));
        _fireClipTicks = Math.Max(1, (int)MathF.Ceiling(_fireFrames * 100f / _fireRateFps));
        // R151 F-01: normalized ShouldTriggerTimedEvent(0.5/0.48), NOT seconds. anim_charge
        // 15f@12fps -> 63 ticks; anim_shooting 42f@12fps -> 169 ticks (source double accumulation).
        var chargeProgress = definition.GetFloat("chargeCueProgress", -1f);
        var launchProgress = definition.GetFloat("launchCueProgress", -1f);
        _chargeCueTicks = chargeProgress >= 0f
            ? ReanimTimedEvent.FirstTick(_chargeFrames, _chargeRateFps, chargeProgress)
            : Math.Max(1, definition.GetInt("chargeCueTicks", 63));
        _launchCueTicks = launchProgress >= 0f
            ? ReanimTimedEvent.FirstTick(_fireFrames, _fireRateFps, launchProgress)
            : Math.Max(1, definition.GetInt("launchCueTicks", 169));
        _originX = definition.GetFloat("originX", -44f);
        _originY = definition.GetFloat("originY", -184f);
        _chargeCue = definition.GetString("chargeCue", "shoop");
        _launchCue = definition.GetString("launchCue", "cob_launch");
    }

    public string Type => "cobCannon";
    public int ArmingTicks => _armingTicks;
    public int ReloadTicks => _reloadTicks;
    public int ChargeCueTick => _chargeCueTicks;
    public int LaunchCueTick => _launchCueTicks;
    public float ClickTargetX => _clickTargetX;
    public float ClickTargetY => _clickTargetY;
    public bool HasPendingShot => !_projectileFired && _clickTargetX != 0f || _clickTargetY != 0f;
    public string AnimationForState(int state) => state switch
    {
        StateLoading => "anim_charge",
        StateReady => "anim_idle",
        StateFiring => "anim_shooting",
        _ => "anim_unarmed_idle",
    };
    public static bool IsBlinkBlockedState(int state) => state is StateLoading or StateFiring;

    public void OnSpawn(ActorInstance actor, ActorContext context)
    {
        // PlantInitialize 190-196: mLaunchRate=600>0 still draws RandRangeInt(0,600) even though
        // Cob's NORMAL subclass never calls UpdateShooter. Preserve the shared board RNG stream;
        // the value is otherwise unused by CobCannonComponent.
        actor.AttackCooldown = context.Rng.NextBelow(601);
        actor.State = StateArming;
        actor.StateTimer = _armingTicks;
        _chargingTicksElapsed = _chargingAnimTicksRemaining = _loadingElapsed = 0;
        _firingElapsed = _firingAnimTicksRemaining = 0;
        _chargeCueFired = _launchCueFired = _projectileFired = false;
        _clickTargetX = _clickTargetY = 0f;
    }

    public void Tick(ActorInstance actor, ActorContext context)
    {
        if (actor.IsPreview || !actor.AiEnabled || !actor.IsAlive)
            return;
        if (actor.Sleeping || actor.Squished)
            return;
        switch (actor.State)
        {
            case StateArming:
                // UpdateAbilities 2547-2548 decrements stateCountdown before UpdateCobCannon.
                if (actor.StateTimer > 0) actor.StateTimer--;
                if (actor.StateTimer == 0) EnterLoading(actor);
                break;
            case StateLoading:
                _loadingElapsed++;
                _chargingTicksElapsed++;
                if (!_chargeCueFired && _chargeCueTicks > 0 && _loadingElapsed >= _chargeCueTicks)
                {
                    _chargeCueFired = true;
                    if (_chargeCue.Length > 0) context.Cue(_chargeCue);
                }
                if (_chargingAnimTicksRemaining > 0) _chargingAnimTicksRemaining--;
                if (_chargingAnimTicksRemaining == 0)
                {
                    actor.State = StateReady;
                    actor.StateTimer = 0;
                }
                break;
            case StateReady:
                // Clicking/reaction handled by runtime selection; READY itself only flashes
                // the cob track in presentation.
                break;
            case StateFiring:
                TickFiring(actor, context);
                break;
        }
    }

    private void EnterLoading(ActorInstance actor)
    {
        actor.State = StateLoading;
        actor.StateTimer = 0;
        _loadingElapsed = 0;
        _chargingTicksElapsed = 0;
        _chargeCueFired = false;
        _chargingAnimTicksRemaining = Math.Max(1, (int)MathF.Ceiling(_chargeFrames * 100f / _chargeRateFps));
    }

    /// <summary>Bound from the READY-click path (CobCannonFire 4461-4475). targetX/Y are the
    /// original screen click coordinates; projectile Fire converts targetX-47 then -40.</summary>
    public bool BeginFire(ActorInstance actor, float clickTargetX, float clickTargetY)
    {
        if (actor.State != StateReady || !actor.IsAlive) return false;
        actor.State = StateFiring;
        actor.StateTimer = _fireCounter;
        _clickTargetX = clickTargetX;
        _clickTargetY = clickTargetY;
        _firingElapsed = 0;
        _firingAnimTicksRemaining = _fireClipTicks;
        _launchCueFired = false;
        _projectileFired = false;
        return true;
    }

    private void TickFiring(ActorInstance actor, ActorContext context)
    {
        if (actor.StateTimer > 0) actor.StateTimer--;
        _firingElapsed++;
        if (_firingAnimTicksRemaining > 0) _firingAnimTicksRemaining--;
        if (!_launchCueFired && _launchCueTicks > 0 && _firingElapsed >= _launchCueTicks)
        {
            _launchCueFired = true;
            if (_launchCue.Length > 0) context.Cue(_launchCue);
        }
        // UpdateShooting 3305: mShootingCounter==1 -> else Fire(nullptr,row,PRIMARY).
        // This is after the decrement; start206 reaches1 on the 205th FIRING tick.
        if (!_projectileFired && actor.StateTimer == 1)
        {
            _projectileFired = true;
            context.Host.SpawnCobProjectileRequest(actor, _projectile, actor.X + _originX, actor.Y + _originY,
                _clickTargetX, _clickTargetY);
            context.Cue("throw"); // Plant::Fire 4543 FOLEY_THROW (same throw mapping as other plants)
            context.Report(ActorEventType.Shot, 0, _firingElapsed, _fireCounter, 0,
                actor.X + _originX, actor.Y + _originY);
        }
        // 3401-3415: counter reached0 and the firing clip looped (350 updates at12fps).
        // UpdateShooting runs BEFORE UpdateReanim and observes the previous tick's loopCount,
        // so the state becomes ARMING on the following update (elapsed351), not on the tick
        // that performs the 350th Update. That last tick must still draw the completed
        // anim_shooting; switching at elapsed350 dropped it one tick early.
        if (actor.StateTimer == 0 && _firingAnimTicksRemaining == 0 && _firingElapsed > _fireClipTicks)
        {
            actor.State = StateArming;
            actor.StateTimer = _reloadTicks;
            _clickTargetX = _clickTargetY = 0f;
            _firingElapsed = 0;
        }
    }
}
