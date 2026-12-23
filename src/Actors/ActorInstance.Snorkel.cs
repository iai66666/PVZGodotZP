using System;

namespace PVZGodotZP.Actors;

/// <summary>r116 3-3: source ZombiePhase::PHASE_SNORKEL_* (Zombie.cpp:1938-2034).</summary>
public enum SnorkelPhase
{
    /// <summary>PHASE_SNORKEL_WALKING: on land (or rising OUT_OF_POOL), ordinary walker owns it.</summary>
    Walking = 0,
    /// <summary>PHASE_SNORKEL_INTO_POOL: anim_jumpinpool once, X -= 0.2, altitude 0..10.</summary>
    IntoPool = 1,
    /// <summary>PHASE_SNORKEL_WALKING_IN_POOL: submerged swim at mVelX=0.3, anim_swim loop.</summary>
    WalkingInPool = 2,
    /// <summary>PHASE_SNORKEL_UP_TO_EAT: anim_uptoeat once @24fps; still eats during the rise.</summary>
    UpToEat = 3,
    /// <summary>PHASE_SNORKEL_EATING_IN_POOL: anim_eat loop @20fps (snorkel eating rate).</summary>
    EatingInPool = 4,
    /// <summary>PHASE_SNORKEL_DOWN_FROM_EAT: anim_uptoeat played backwards at -24fps.</summary>
    DownFromEat = 5,
}

public sealed partial class ActorInstance
{
    // r116 3-3 Z_12 SNORKEL_ZOMBIE live state (SnorkelComponent owns all transitions).
    public SnorkelPhase SnorkelPhase { get; set; } = SnorkelPhase.Walking;
    /// <summary>source mInPool: true from the end of INTO_POOL until OUT_OF_POOL finishes.</summary>
    public bool InPool { get; set; }
    /// <summary>While true WalkerComponent skips the zombie: SnorkelComponent owns movement,
    /// eating and animation for the pool phases. Cleared when WALKING resumes.</summary>
    public bool ComponentOwnsWalk { get; set; }
    /// <summary>W4: a phase component released walking after the walker's turn in this tick
    /// (Z_17 BALLOON PHASE_BALLOON_POPPING -> WALKING: source UpdateZombiePosition runs after
    /// UpdateActions in the same tick). ActorSimulation.Step runs one walker pass at the end.
    /// Same contract as BobsledReleaseWalkPending but generic across components.</summary>
    public bool ReleaseWalkPending { get; set; }
    /// <summary>source mAnimTime of the snorkel body clip (normalized 0..1; reverse clips run 1→0).</summary>
    public float SnorkelAnimTime { get; set; }
    /// <summary>previous update mAnimTime (mLastFrameTime, -1 right after a clip starts).</summary>
    public float SnorkelAnimLastTime { get; set; } = -1f;
    public float SnorkelAnimRateFps { get; set; }
    /// <summary>Original mOriginalAnimRate before ApplyAnimRate's chilled ×0.5.</summary>
    public float SnorkelBaseAnimRateFps { get; set; }
    public int SnorkelAnimFrameCount { get; set; }
    public bool SnorkelAnimLoop { get; set; }
    /// <summary>mLoopCount &gt; 0 for the current clip (one-shot finished / loop wrapped).</summary>
    public bool SnorkelAnimFinished { get; set; }
    /// <summary>Loop click counter used to detect a swim loop wrap for timed events.</summary>
    public int SnorkelLoopCount { get; set; }
    /// <summary>True once the 0.83 INTO_POOL splash timed event fired for the current dive.</summary>
    public bool SnorkelSplashTriggered { get; set; }
    /// <summary>source mIsEating: Phase.Attacking for ordinary zombies, or the pool eat phases.</summary>
    public bool IsEating => Phase == ActorPhase.Attacking ||
        (SnorkelPhase is SnorkelPhase.UpToEat or SnorkelPhase.EatingInPool);
    /// <summary>Zombie.cpp 8163: submerged = ZOMBIE_SNORKEL &amp;&amp; mInPool &amp;&amp; !mIsEating.</summary>
    public bool IsSubmergedForDamage => Definition.HasComponent("snorkel") && InPool && !IsEating;
}
