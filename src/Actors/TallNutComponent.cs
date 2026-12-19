using System;

namespace PVZGodotZP.Actors;

/// <summary>
/// r116 3-9 P_24 TALL_NUT high-blocker component. PvZ-Portable Plant.cpp 302-303 health 8000;
/// Zombie.cpp UpdateZombiePolevaulter 1755-1768 (0.6 &lt; animTime &lt;= 0.7 FOLEY_BONK /
/// PARTICLE_TALL_NUT_BLOCK at plant+(60,-20) z+1 / mPosX=plant.mX / mPosY-=30 falling),
/// UpdateZombieDolphinRider 1886-1899 (ShouldTriggerTimedEvent(0.30) same bonk + block
/// particle / mPosX=plant.mX+25 / mAltitude=30 walking-in-pool falling). The component has
/// no per-tick work: WalkerComponent and DolphinRiderComponent consult this data only when
/// their timed jump event lands on the target plant; no level/seed/actor id is read.
/// </summary>
public sealed class TallNutComponent : IActorComponent
{
    public const string TypeName = "tallNut";
    private readonly ComponentDefinition _definition;

    public TallNutComponent(ComponentDefinition definition)
    {
        _definition = definition ?? throw new ArgumentNullException(nameof(definition));
    }

    public string Type => TypeName;

    /// <summary>Zombie.cpp 1755: mAnimTime &gt; 0.6 &amp;&amp; mAnimTime &lt;= 0.7 window.</summary>
    public float VaultBlockStartTime => _definition.GetFloat("vaultBlockStartTime", 0.60f);
    public float VaultBlockEndTime => _definition.GetFloat("vaultBlockEndTime", 0.70f);
    /// <summary>Zombie.cpp 1886: ShouldTriggerTimedEvent(0.30f).</summary>
    public float DolphinBlockTime => _definition.GetFloat("dolphinBlockTime", 0.30f);

    public string BonkCue => _definition.GetString("bonkCue", "bonk");
    public string BlockParticle => _definition.GetString("blockParticle", "tall_nut_block");
    public float BlockParticleOffsetX => _definition.GetFloat("blockParticleOffsetX", 60f);
    public float BlockParticleOffsetY => _definition.GetFloat("blockParticleOffsetY", -20f);
    public int BlockParticleZOffset => _definition.GetInt("blockParticleZOffset", 1);

    /// <summary>Zombie.cpp 1766: mPosY -= 30 (the falling settle is modelled as altitude 30 -> 0).</summary>
    public float VaultBlockFallHeight => _definition.GetFloat("vaultBlockFallHeight", 30f);
    /// <summary>Zombie.cpp 1896: mPosX = aPlant.mX + 25.</summary>
    public float DolphinBlockOffsetX => _definition.GetFloat("dolphinBlockOffsetX", 25f);
    /// <summary>Zombie.cpp 1897: mAltitude = 30 then HEIGHT_FALLING.</summary>
    public float DolphinBlockAltitude => _definition.GetFloat("dolphinBlockAltitude", 30f);

    public void OnSpawn(ActorInstance actor, ActorContext context) { }
    public void Tick(ActorInstance actor, ActorContext context) { }

    /// <summary>Blocker data for a target definition, or null when it is not a tall blocker.</summary>
    public static TallNutComponent? From(ActorDefinition? definition) =>
        definition?.FindComponent(TypeName) is { } component ? new TallNutComponent(component) : null;
}
