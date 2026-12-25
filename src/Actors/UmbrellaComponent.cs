using System;
using System.Collections.Generic;
using PVZGodotZP.Core;

namespace PVZGodotZP.Actors;

/// <summary>W5 M7 P_38 UMBRELLA_LEAF. Plant.cpp 4351-4361 DoSpecial ->
/// STATE_UMBRELLA_TRIGGERED(40), mStateCountdown=5, anim_block PLAY_ONCE_AND_HOLD @22fps;
/// UpdateUmbrella1647-1667: TRIGGERED and countdown0 -> REFLECTING(41) + PROJECTILE layer;
/// anim_block loop done -> PlayIdle NOTREADY0 + normal layer. FindUmbrellaPlant
/// Board.cpp9267-9279: first live non-NotOnGround umbrella within |dcol|&lt;=1,|drow|&lt;=1.</summary>
public sealed class UmbrellaComponent : IActorComponent
{
    public const int StateNotReady = 0;
    public const int StateTriggered = 40;
    public const int StateReflecting = 41;
    private readonly int _countdown; private readonly int _rate; private readonly int _frames; private readonly string _block;
    public UmbrellaComponent(ComponentDefinition definition, ActorDefinition actor)
    {
        _ = actor;
        _countdown = Math.Max(1, definition.GetInt("triggeredCountdown", 5));
        _rate = Math.Max(1, definition.GetInt("blockRateFps", 22));
        _frames = Math.Max(1, definition.GetInt("blockFrames", 13));
        _block = definition.GetString("blockAnimation", "anim_block");
        if (string.IsNullOrWhiteSpace(_block)) _block = "anim_block";
    }
    public string Type => "umbrella";
    public string BlockAnimation => _block;
    public int BlockRateFps => _rate;
    public int BlockFrames => _frames;
    public void OnSpawn(ActorInstance actor, ActorContext context)
    {
        _ = context;
        actor.State = StateNotReady; actor.StateTimer = 0; actor.UmbrellaAnimationTime = 0f; actor.UmbrellaProjectileLayer = false;
    }
    /// <summary>Plant::DoSpecial umbrella branch; ignores repeat trigger while already triggered/reflecting.</summary>
    public bool TryTrigger(ActorInstance actor)
    {
        if (actor.State is StateTriggered or StateReflecting) return false;
        actor.State = StateTriggered; actor.StateTimer = _countdown; actor.UmbrellaAnimationTime = 0f; actor.UmbrellaProjectileLayer = false;
        return true;
    }
    public void Tick(ActorInstance actor, ActorContext context)
    {
        _ = context;
        if (actor.IsPreview || !actor.AiEnabled || !actor.IsAlive) return;
        if (actor.State is not (StateTriggered or StateReflecting)) return;
        actor.UmbrellaAnimationTime = Math.Min(1f, actor.UmbrellaAnimationTime + _rate / (_frames * 100f));
        if (actor.State == StateTriggered)
        {
            if (actor.StateTimer > 0) actor.StateTimer--;
            if (actor.StateTimer == 0)
            {
                actor.State = StateReflecting;
                actor.UmbrellaProjectileLayer = true;
            }
        }
        if (actor.UmbrellaAnimationTime >= 1f)
        {
            // UpdateUmbrella reflecting loopCount>0 -> PlayIdleAnim(0), NOTREADY, CalcRenderOrder.
            actor.State = StateNotReady; actor.StateTimer = 0; actor.UmbrellaAnimationTime = 0f; actor.UmbrellaProjectileLayer = false;
        }
    }
    public static ActorInstance? FindUmbrellaPlant(IReadOnlyList<ActorInstance> plants, int gridX, int gridY)
    {
        for (var i = 0; i < plants.Count; i++)
        {
            var p = plants[i];
            if (p is null || !p.IsPlant || !p.IsAlive || !p.HasComponent("umbrella")) continue;
            if (PlantStackRules.IsNotOnGround(p)) continue;
            if (Math.Abs(PlantStackRules.CellColumn(p) - gridX) <= 1 && Math.Abs(p.Row - gridY) <= 1) return p;
        }
        return null;
    }
}
