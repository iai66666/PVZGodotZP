using System;

namespace PVZGodotZP.Actors;

/// <summary>W5 M4 P_36 INSTANT_COFFEE. Plant.cpp 437-439 mDoSpecialCountdown=100;
/// UpdateAbilities decrements it then DoSpecial: top normal-position plant in the cell, if
/// asleep, gets mWakeUpCounter=100; Coffee sets STATE_DOINGSPECIAL(2), anim_crumble
/// PLAY_ONCE_AND_HOLD blend20 @22fps, FOLEY_COFFEE. UpdateCoffeeBean waits loopCount&gt;0 then Die.
/// Its own countdown uses actor.StateTimer (mDoSpecialCountdown). CrumbleTicks is the
/// deterministic 15f@22fps loop completion (ceil(15/22*100)=69) and is the headless death clock.</summary>
public sealed class CoffeeBeanComponent : IActorComponent
{
    public const int StateNotReady = 0;
    public const int StateDoingSpecial = 2;
    private readonly CoffeeBeanDefinition _spec;
    private int _crumbleTicksRemaining;

    public CoffeeBeanComponent(ComponentDefinition definition, ActorDefinition actor)
    {
        _ = definition;
        _spec = actor.CoffeeBean ?? throw new InvalidOperationException($"{actor.Id} coffeeBean component has no coffeeBean data block");
    }

    public string Type => "coffeeBean";
    public CoffeeBeanDefinition Spec => _spec;
    public int CrumbleTicksRemaining => _crumbleTicksRemaining;

    public void OnSpawn(ActorInstance actor, ActorContext context)
    {
        _ = context;
        actor.State = StateNotReady;
        actor.StateTimer = Math.Max(0, _spec.CountdownTicks);
        _crumbleTicksRemaining = 0;
    }

    public void Tick(ActorInstance actor, ActorContext context)
    {
        if (actor.IsPreview || !actor.AiEnabled || !actor.IsAlive) return;
        if (actor.Sleeping || actor.Squished) return;
        if (actor.State == StateDoingSpecial)
        {
            if (_crumbleTicksRemaining > 0) _crumbleTicksRemaining--;
            if (_crumbleTicksRemaining == 0 && !actor.RemoveRequested)
            {
                // UpdateCoffeeBean 1637-1643: body anim_crumble mLoopCount>0 -> Die().
                actor.RequestRemove();
            }
            return;
        }
        if (actor.StateTimer > 0) actor.StateTimer--;
        if (actor.StateTimer == 0) DoSpecial(actor, context);
    }

    private void DoSpecial(ActorInstance actor, ActorContext context)
    {
        // Plant.cpp 4388-4399: GetTopPlantAt(mPlantCol,mRow,TOPPLANT_ONLY_NORMAL_POSITION).
        var target = PlantStackRules.GetTopPlantAt(context.Host.PlantInstances,
            PlantStackRules.CellColumn(actor), actor.Row, PlantPriority.OnlyNormalPosition);
        if (target is not null && target.IsPlant && target.IsAlive && target.Sleeping)
            target.WakeUpCounter = _spec.WakeUpCounter;
        actor.State = StateDoingSpecial;
        _crumbleTicksRemaining = Math.Max(0, _spec.CrumbleTicks);
        context.Cue(_spec.SoundCue);
    }
}
