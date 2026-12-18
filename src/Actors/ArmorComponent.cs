using System;
using System.Collections.Generic;
using PVZGodotZP.Core;

namespace PVZGodotZP.Actors;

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
