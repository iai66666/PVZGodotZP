using System;

namespace PVZGodotZP.Actors;

/// <summary>
/// r116 3-8 P_23 TORCHWOOD. The plant body is an ordinary health plant; the conversion itself is
/// Plant::UpdateTorchwood (Plant.cpp 1378-1403) which runs in the plant's own 100 Hz update:
/// for every live same-row PEA/SNOW_PEA projectile whose GetProjectileRect overlaps the
/// Torchwood attack rect (GetPlantAttackRect WEAPON_PRIMARY 5180: mX+50, mY, 30, mHeight=80)
/// by >= 10, PEA -> ConvertToFireball(mPlantCol) and SNOW_PEA -> ConvertToPea(mPlantCol).
/// The component asks the host to run that scan at its source position in the actor tick; the
/// runtime (LevelRuntime.ApplyTorchwoodConversion) owns the projectile pool. No actor/legacy/
/// level id is inspected: every number comes from the torchwood component parameters.
/// </summary>
public sealed class TorchwoodComponent : IActorComponent
{
    public TorchwoodComponent(ComponentDefinition definition)
    {
        AttackOffsetX = definition.GetFloat("attackOffsetX", 50f);
        AttackWidth = definition.GetFloat("attackWidth", 30f);
        AttackHeight = definition.GetFloat("attackHeight", 80f);
        PeaProjectileId = definition.GetString("peaProjectile", "PEA");
        SnowPeaProjectileId = definition.GetString("snowPeaProjectile", "SNOW_PEA");
        FireProjectileId = definition.GetString("fireProjectile", "FIRE_PEA");
        ConvertCue = definition.GetString("convertCue", "firepea");
        SnowConvertCue = definition.GetString("snowConvertCue", "throw");
    }

    public string Type => "torchwood";
    public float AttackOffsetX { get; }
    public float AttackWidth { get; }
    public float AttackHeight { get; }
    public string PeaProjectileId { get; }
    public string SnowPeaProjectileId { get; }
    public string FireProjectileId { get; }
    public string ConvertCue { get; }
    public string SnowConvertCue { get; }

    public void OnSpawn(ActorInstance actor, ActorContext context) { }

    public void Tick(ActorInstance actor, ActorContext context)
    {
        if (!actor.IsAlive || actor.Phase is ActorPhase.Dying or ActorPhase.Dead)
            return;
        context.Host.TorchwoodConvertRequest(actor);
    }
}
