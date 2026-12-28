using System;

namespace PVZGodotZP.Actors;

/// <summary>r116 3-7 P_22 SPIKEWEED simulation state (SpikeweedComponent is the only owner).</summary>
public sealed partial class ActorInstance
{
    /// <summary>100 Hz animation updates completed since anim_attack started (1 on the entry tick; UpdateReanim runs at that tick's end).</summary>
    public int SpikeweedAttackTicks { get; set; }
    /// <summary>True once the anim_attack frames have completed and the source PlayIdleAnim roll happened.</summary>
    public bool SpikeweedAttackClipDone { get; set; }
    /// <summary>RandRangeFloat(12,15) idle rate rolled by UpdateSpikeweed after the attack clip; 0 = not rolled.</summary>
    public float SpikeweedIdleRateFps { get; set; }
    public int SpikeweedAttackCount { get; set; }
    public int SpikeweedHitCount { get; set; }
    public int SpikeweedVehicleHitCount { get; set; }
    public bool SpikeweedSelfDestructed { get; set; }

    // r116 3-7 Z_13 ZOMBONI Zombie::ZamboniDeath(DAMAGE_SPIKE) 6505-6532 + UpdateDeath 9258-9276.
    // The zombie stays on the board in PHASE_ZOMBIE_DYING for 280 ticks playing anim_wheelie1/2,
    // then AddPvzpParticle(ZAMBONI_EXPLOSION2 when wheelie2, else ZAMBONI_EXPLOSION) + DieWithLoot.
    public bool ZamboniSpikeDeathActive { get; set; }
    /// <summary>mPhaseCounter: 280 at the hit, decremented once per 100 Hz StepDeath; 0 triggers the end.</summary>
    public int ZamboniSpikeDeathTicks { get; set; }
    /// <summary>Ticks since the death hit (0 on the hit tick). Presentation seeks anim_wheelie1/2 with it.</summary>
    public int ZamboniSpikeDeathElapsed { get; set; }

    /// <summary>UpdateReanim 9258-9276 counter==0: DieWithLoot immediate removal (no death clip/fade).</summary>
    public void FinishZamboniSpikeDeath()
    {
        ZamboniSpikeDeathActive = false;
        Health = 0;
        ArmDropPending = false;
        HeadDropPending = false;
        _eatingWhenKilled = false;
        ImmediateBodyRemoval = true;
        Phase = ActorPhase.Dead;
        RemoveRequested = true;
    }
}
