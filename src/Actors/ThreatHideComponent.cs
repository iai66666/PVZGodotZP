using System;
using System.Collections.Generic;
using PVZGodotZP.Core;

namespace PVZGodotZP.Actors;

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
