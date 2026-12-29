using System;

namespace PVZGodotZP.Actors;

/// <summary>v1.0.21 ZomBotany: the Squash-head launch sets mHasHead=false directly
/// (UpdateZombieSquashHead 2496-2497) without DropHead's butter clear or limb particles, and
/// the body keeps its existing animation state while the wandering head runs its jump clips.</summary>
public sealed partial class ActorInstance
{
    /// <summary>v1.0.21 ZomBotany 2: this preview slot is the forced pool-stage ducky preview
    /// mapped to a plant-head actor (CutScene::PlaceAZombie 131-139) and must activate its
    /// pool water appearance (ducky tube) even though IsPreview is true.</summary>
    public bool PreviewPoolWaterAppearance { get; set; }

    public void DropHeadSilentlyForZomBotany()
    {
        HeadDropped = true;
        HeadDropPending = false;
        HeadDropParticleRequested = false;
    }
}
