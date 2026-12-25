using System;
using PVZGodotZP.Core;

namespace PVZGodotZP.Actors;

/// <summary>W5 M8 Z_24 GARGANTUAR (Zombie.cpp 416-459/2085-2291). Normal movement is owned
/// here (Walker early-returns): throws Imp at phase69 timed0.74 when half health & hasObject &
/// X-360>40 (roof distance -180/min-140/rand100); otherwise if a plant target is in reach ->
/// phase70 anim_smash timed0.64 SquishAllInSquare(CHEW), loop->StartWalkAnim20->normal.
/// phase ordinals ConstEnums zombie phase 69 THROWING /70 SMASHING.</summary>
public sealed class GargantuarComponent : IActorComponent, IPreTickActorComponent
{
    public const int StateNormal = 0;
    public const int StateThrowing = 69;
    public const int StateSmashing = 70;
    private readonly float _smashAt; private readonly float _throwAt;
    private readonly float _smashStep; private readonly float _throwStep;
    private readonly string _impActorId; private readonly float _impGravity;
    private bool _fired;
    public GargantuarComponent(ComponentDefinition definition, ActorDefinition actor, ActorCatalog catalog)
    {
        _ = actor;
        _smashAt = definition.GetFloat("smashTime", 0.64f);
        _throwAt = definition.GetFloat("throwTime", 0.74f);
        _smashStep = definition.GetFloat("smashRateFps", 16f) / (definition.GetFloat("smashFrames", 33f) * 100f);
        _throwStep = definition.GetFloat("throwRateFps", 24f) / (definition.GetFloat("throwFrames", 34f) * 100f);
        _impActorId = definition.GetString("impActorId", "Z_25");
        _impGravity = definition.GetFloat("impGravity", 0.05f);
    }
    public string Type => "gargantuar";
    public void OnSpawn(ActorInstance actor, ActorContext context)
    { _ = context; actor.State = StateNormal; actor.HasObject = true; actor.GargantuarAnimationTime = 0f; actor.ComponentOwnsWalk = false; _fired = false; }
    public void PreTick(ActorInstance actor, ActorContext context)
    { _ = context; actor.ComponentOwnsWalk = actor.State is StateSmashing or StateThrowing; }
    public void Tick(ActorInstance actor, ActorContext context)
    {
        if (actor.IsPreview || !actor.AiEnabled || !actor.IsAlive) return;
        if (actor.Phase is ActorPhase.Dying or ActorPhase.Dead || actor.Immobilized) return;
        if (actor.State == StateNormal)
        {
            var step = actor.Speed * (actor.ChilledTicks > 0 ? 0.4f : 1f);
            if (step > 0f) actor.X -= step;
            if (actor.HasObject && actor.Health < actor.MaxHealth / 2 && actor.X - 360f > 40f)
            { actor.State = StateThrowing; actor.GargantuarAnimationTime = 0f; actor.ComponentOwnsWalk = true; _fired = false; return; }
            if (context.Host.TryGetPlantTarget(actor, out _))
            { actor.State = StateSmashing; actor.GargantuarAnimationTime = 0f; actor.ComponentOwnsWalk = true; _fired = false; }
            return;
        }
        if (actor.State == StateSmashing)
        {
            actor.WalkDeltaX = 0f;
            actor.GargantuarAnimationTime = Math.Min(1f, actor.GargantuarAnimationTime + _smashStep * (actor.ChilledTicks > 0 ? 0.5f : 1f));
            if (!_fired && actor.GargantuarAnimationTime >= _smashAt)
            {
                _fired = true;
                if (context.Host.TryGetPlantTarget(actor, out var food))
                {
                    ActorInstance? foodActor = null;
                    foreach (var p in context.Host.PlantInstances) if (p.Handle == food.Handle) { foodActor = p; break; }
                    var col = foodActor is not null ? PlantStackRules.CellColumn(foodActor) : BoardGeometry.PixelToGridX((int)food.X);
                    // Host's SquishAllInSquare(CHEW): squishes the whole target cell (except spikeweed).
                    context.Host.SquishPlantsInCellRequest(actor, col, actor.Row);
                }
                context.ScreenShake(0, 3, 12);
            }
            if (actor.GargantuarAnimationTime >= 1f)
            {
                actor.State = StateNormal; actor.GargantuarAnimationTime = 0f; actor.ComponentOwnsWalk = false;
                actor.GetComponent<WalkerComponent>()?.StartWalkAnim(actor, context.Host, 20);
            }
            return;
        }
        if (actor.State == StateThrowing)
        {
            actor.WalkDeltaX = 0f;
            actor.GargantuarAnimationTime = Math.Min(1f, actor.GargantuarAnimationTime + _throwStep * (actor.ChilledTicks > 0 ? 0.5f : 1f));
            if (!_fired && actor.GargantuarAnimationTime >= _throwAt)
            {
                _fired = true; actor.HasObject = false;
                var distance = actor.X - 360f;
                if (context.Host.Terrain == Core.TerrainKind.Roof)
                { distance -= 180f; if (distance < -140f) distance = -140f; }
                else if (distance < 40f) distance = 40f;
                if (distance > 140f) distance -= (float)context.Rng.NextFloatRange(100f);
                var handle = context.Host.SpawnSummonedZombie(actor, _impActorId, actor.Row, actor.X - 133f, 0);
                var imp = context.Host.FindActor(handle);
                if (imp is { IsZombie: true, IsAlive: true })
                {
                    imp.X = actor.X - 133f; imp.Y = actor.Y; imp.Row = actor.Row; imp.Altitude = 88f;
                    imp.State = ImpComponent.StateThrown; imp.HasObject = false; imp.ComponentOwnsWalk = true;
                    imp.ImpVelocityX = 3f; imp.ImpVelocityZ = 0.5f * (distance / 3f) * _impGravity;
                    imp.ImpLandingAnimationTime = 0f; imp.Phase = ActorPhase.Walking;
                }
            }
            if (actor.GargantuarAnimationTime >= 1f)
            {
                actor.State = StateNormal; actor.GargantuarAnimationTime = 0f; actor.ComponentOwnsWalk = false;
                actor.GetComponent<WalkerComponent>()?.StartWalkAnim(actor, context.Host, 20);
            }
        }
    }
}
