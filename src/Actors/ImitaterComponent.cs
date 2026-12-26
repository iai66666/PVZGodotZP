using System;
using PVZGodotZP.Core;

namespace PVZGodotZP.Actors;

/// <summary>R149 P49 IMITATER (Plant.cpp 316-320, 4407-4459). Imitater template starts with
/// bodyRate overridden RandRangeFloat(25,30), stateCountdown200. Each Plant::Update decrements
/// mStateCountdown; at0 -> STATE_IMITATER_MORPHING(42) and PlayBodyReanim(anim_explode,
/// ONCE_AND_HOLD, blend0, rate26.0). In MORPHING ShouldTriggerTimedEvent(0.8) requests the
/// ImitaterMorph particle at (mX+40,mY+40); when anim_explode (31 frames @26fps, ceil=120
/// ticks) loopCount>0 -> ImitaterMorph(): remove this Imitater and AddPlant(mImitaterType at
/// same cell, mImitaterType=SEED_IMITATER), mark the new target actor as washed copy.</summary>
public sealed class ImitaterComponent : IActorComponent
{
    public const int StateMorphing = 42;
    private readonly int _countdownTicks;
    private readonly int _particleTicks;
    private readonly string _explodeAnimation;
    private readonly int _explodeFrames;
    private readonly float _explodeRateFps;
    private int _morphAnimTicksRemaining;
    private int _morphingElapsed;
    private bool _particleReported;
    private bool _morphRequested;

    public ImitaterComponent(ComponentDefinition definition)
    {
        _countdownTicks = Math.Max(0, definition.GetInt("morphCountdownTicks", 200));
        _explodeAnimation = definition.GetString("explodeAnimation", "anim_explode");
        _explodeFrames = Math.Max(1, definition.GetInt("explodeFrames", 31));
        _explodeRateFps = Math.Max(0.01f, definition.GetFloat("explodeRateFps", 26f));
        // R151 F-01: normalized ShouldTriggerTimedEvent(0.8) on anim_explode31f@26 -> tick96.
        var particleProgress = definition.GetFloat("timedEventProgress", -1f);
        _particleTicks = particleProgress >= 0f
            ? ReanimTimedEvent.FirstTick(_explodeFrames, _explodeRateFps, particleProgress)
            : Math.Max(1, definition.GetInt("timedEventTicks", 96));
    }
    public string Type => "imitater";
    public string ExplodeAnimation => _explodeAnimation;
    public float ExplodeRateFps => _explodeRateFps;
    public int ExplodeAnimTicks => Math.Max(1, (int)MathF.Ceiling(_explodeFrames * 100f / _explodeRateFps));
    public int ParticleTick => _particleTicks;
    public int MorphAnimTicksRemaining => _morphAnimTicksRemaining;
    public bool ParticleReported => _particleReported;

    public void OnSpawn(ActorInstance actor, ActorContext context)
    {
        _ = context;
        actor.State = 0; // PlantState STATE_NOTREADY (default generic plant initialize state)
        actor.StateTimer = _countdownTicks;
        _morphAnimTicksRemaining = 0;
        _morphingElapsed = 0;
        _particleReported = false;
        _morphRequested = false;
    }

    public void Tick(ActorInstance actor, ActorContext context)
    {
        if (actor.IsPreview || !actor.AiEnabled || !actor.IsAlive)
            return;
        if (actor.Sleeping || actor.Squished)
            return;
        if (actor.State != StateMorphing)
        {
            // UpdateAbilities decrements mStateCountdown before UpdateImitater.
            if (actor.StateTimer > 0) actor.StateTimer--;
            if (actor.StateTimer == 0)
            {
                actor.State = StateMorphing;
                _morphAnimTicksRemaining = ExplodeAnimTicks;
                _morphingElapsed = 0;
                _particleReported = false;
            }
            return;
        }
        _morphingElapsed++;
        if (_morphAnimTicksRemaining > 0) _morphAnimTicksRemaining--;
        // R151: ShouldTriggerTimedEvent(0.8f) is mAnimTime>=0.8 at tick96 (not80 ticks).
        if (!_particleReported && _morphingElapsed >= _particleTicks)
        {
            _particleReported = true;
            context.ReportParticle("imitater_morph", actor.X + 40f, actor.Y + 40f, ZOrder.Top); // R151 V5 RENDER_LAYER_TOP
        }
        // mLoopCount>0 after the 31-frame ONCE_AND_HOLD clip completes: ceil(31*100/26)=120.
        if (_morphAnimTicksRemaining == 0 && !_morphRequested)
        {
            _morphRequested = true;
            context.Host.ReplaceImitaterRequest(actor);
        }
    }
}
