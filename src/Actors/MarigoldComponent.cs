using System;

namespace PVZGodotZP.Actors;

/// <summary>W5 M8 P_39 MARIGOLD production (Plant.cpp 1005-1075): initial mLaunchCounter
/// RandRangeInt(0,2500); decrement each awake tick; <=0 -> reset RandRangeInt(2350,2500),
/// FOLEY_SPAWN_SUN, Rand(100)<10 GOLD else SILVER coin via host.AddCoin motion COIN. After
/// final wave: STATE_MARIGOLD_ENDING46 ending countdown6000 then production stops.
/// Components own a private counter so ending countdown does not collide with production.</summary>
public sealed class MarigoldComponent : IActorComponent
{
    public const int StateNormal = 0;
    public const int StateEnding = 46;
    private readonly int _initialMin, _initialMax, _intervalMin, _intervalMax, _endingTicks, _goldChance;
    private int _counter;
    public MarigoldComponent(ComponentDefinition definition, ActorDefinition actor, int launchRateTicks = 2500)
    {
        _ = actor;
        var rate = launchRateTicks > 0 ? launchRateTicks : 2500;
        _initialMin = Math.Max(0, definition.GetInt("initialMinTicks", 0));
        _initialMax = Math.Max(_initialMin, definition.GetInt("initialMaxTicks", rate));
        _intervalMin = Math.Max(0, definition.GetInt("intervalMinTicks", rate - 150));
        _intervalMax = Math.Max(_intervalMin, definition.GetInt("intervalMaxTicks", rate));
        _endingTicks = Math.Max(0, definition.GetInt("endingTicks", 6000));
        _goldChance = definition.GetInt("goldChancePercent", 10);
    }
    public string Type => "marigold";
    public int Counter => _counter;
    public void OnSpawn(ActorInstance actor, ActorContext context)
    {
        _counter = context.Rng.NextRange(_initialMin, _initialMax + 1); // RandRangeInt(0, mLaunchRate)
        actor.State = StateNormal; actor.StateTimer = _counter; actor.MarigoldEndingTicks = 0;
    }
    public void Tick(ActorInstance actor, ActorContext context)
    {
        if (actor.IsPreview || !actor.AiEnabled || !actor.IsAlive || actor.Sleeping) return;
        if (context.Host.HasLevelAwardDropped) return;
        if (context.Host.IsFinalWaveStarted)
        {
            if (actor.State != StateEnding) { actor.State = StateEnding; actor.MarigoldEndingTicks = _endingTicks; }
            else
            {
                if (actor.MarigoldEndingTicks > 0) actor.MarigoldEndingTicks--;
                if (actor.MarigoldEndingTicks <= 0) return;
            }
        }
        // Plant::UpdateProductionPlant 1013 (1051): LAST_STAND preparation returns after the
        // Marigold final-wave ending check and before the launch counter decrement/coin roll.
        if (context.Host.LastStandPreparationActive) return;
        _counter--; actor.StateTimer = Math.Max(0, _counter);
        // 1051 Plant::UpdateProductionPlant is shared by MakesSun() plants and Marigold: while
        // mLaunchCounter<=100 set mEatenFlashCountdown=max(old, round(TodAnimateCurve(
        // 100,0,counter,0,100,LINEAR)))=max(old,100-counter). Plant::Animate then decrements
        // the countdown at the end of this same 100 Hz tick (ActorSimulation plant tail).
        actor.RefreshProductionFlash(_counter);
        if (_counter > 0) return;
        _counter = context.Rng.NextRange(_intervalMin, _intervalMax + 1);
        actor.StateTimer = _counter;
        context.Cue("spawn_sun"); // FOLEY_SPAWN_SUN same as source UpdateProductionPlant.
        var gold = context.Rng.NextBelow(100) < _goldChance;
        context.Host.MarigoldCoinRequest(actor, gold);
        context.Report(ActorEventType.SunProduced, 0, gold ? 1 : 0, 0, 0, actor.X, actor.Y);
    }
}
