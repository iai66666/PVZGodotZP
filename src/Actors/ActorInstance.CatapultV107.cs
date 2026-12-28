using System;

namespace PVZGodotZP.Actors;

/// <summary>v1.0.7 Z_23 CATAPULT damage stages + DAMAGE_SPIKE death state.</summary>
public sealed partial class ActorInstance
{
    /// <summary>Zombie::GetBodyDamageIndex equivalent: 0, 1 (&lt;2/3 body) or 2 (&lt;1/3).</summary>
    public int CatapultDamageStage { get; set; }
    /// <summary>Zombie.cpp 6541-6560: PHASE_ZOMBIE_DYING with anim_bounce@12fps, 280 ticks.</summary>
    public bool CatapultSpikeDeathActive { get; set; }
    public int CatapultSpikeDeathTicks { get; set; }
    public int CatapultSpikeDeathElapsed { get; set; }
    /// <summary>Zombie.cpp 5314-5327 body-overlay shake delta; shared-RNG draws happen in simulation.</summary>
    public float CatapultShakeX { get; set; }
    public float CatapultShakeY { get; set; }
    /// <summary>Zombie::mOriginalAnimRate for CATAPULT. Initial on-board anim_walk=5.5fps;
    /// after the first anim_shoot-&gt;reload the source plays anim_walk at 6.0fps (first finish /
    /// after-reload branch). 24fps shoot and 12fps reload are also recorded; UpdateAnimSpeed
    /// (Zombie.cpp 6685 -&gt; ApplyAnimRate 6640) re-applies this value (halved when chilled),
    /// never the hard-coded 6fps. Preview init anim_idle=8.0fps. Not reset by damage/chill.</summary>
    public float CatapultOriginalAnimRateFps { get; set; }

    /// <summary>UpdateDeath 9277-9286 at mPhaseCounter==0: DieWithLoot immediate removal.</summary>
    public void FinishCatapultSpikeDeath()
    {
        CatapultSpikeDeathActive = false;
        Health = 0;
        ArmDropPending = false;
        HeadDropPending = false;
        _eatingWhenKilled = false;
        ImmediateBodyRemoval = true;
        Phase = ActorPhase.Dead;
        RemoveRequested = true;
    }
}
