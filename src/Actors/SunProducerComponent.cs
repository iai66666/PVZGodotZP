using System;
using System.Collections.Generic;
using PVZGodotZP.Core;

namespace PVZGodotZP.Actors;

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
    // R146 P42 TWIN_SUNFLOWER: Plant::UpdateProductionPlant MakesSun branch does AddCoin twice,
    // both at the same mX,mY with value25 after one FOLEY_SPAWN_SUN and one interval reset.
    private readonly int _sunCount;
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
        _sunCount = Math.Max(1, definition.GetInt("sunCount", 1));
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
        // v1.0.28 I,Zombie: Plant::UpdateProductionPlant returns immediately for the mode
        // (IZombieSetupPlant also freezes the reanim); no sun is produced or scheduled.
        if (actor.IZombieFrozenAnimation)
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
        // v1.0.28 Plant::UpdateProductionPlant (1051 Plant.cpp 994-1000): HasLevelAwardDropped()
        // returns before the counter decrement/glow/reset, so every production plant (sunflower,
        // twin sunflower, sun-shroom, marigold) pauses during an award drop and the survival
        // 500-tick stage-clear countdown (Board::HasLevelAwardDropped 5304-5308).
        if (context.Host.HasLevelAwardDropped)
            return;
        // Plant::UpdateProductionPlant 1013 (1051): LAST_STAND preparation returns before the
        // production counter decrement/glow/reset. The sun-shroom growth clock still runs in
        // UpdateSunShroom, which calls this helper only for production.
        if (context.Host.LastStandPreparationActive)
            return;
        actor.StateTimer--;
        // Original 0x45FA60..: only counter <=100 enters the glow branch. TodAnimateCurve(
        // 100,0,counter,0,100,LINEAR) = 100 - counter; max() lets an eaten flash coexist.
        // The same helper is used by MarigoldComponent (Plant::UpdateProductionPlant 1002-1064).
        actor.RefreshProductionFlash(actor.StateTimer, _productionGlowTicks);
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
        // Twin Sunflower: two independent FROM_PLANT coins, same value/origin, one cue and
        // one reset already consumed above. No extra RNG draw between the two requests.
        for (var i = 0; i < _sunCount; i++)
        {
            context.Host.SunRequest(actor, value, sunX, sunY);
            context.Report(ActorEventType.SunProduced, 0, value, 0, 0, sunX, sunY);
        }
    }
}
