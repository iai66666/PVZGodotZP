using PVZGodotZP.Core;

namespace PVZGodotZP.Actors;

/// <summary>
/// r124: battle actor CanvasItem ZIndex. Godot limits CanvasItem.ZIndex to [-4096,4096], so
/// LevelLayerZ (src/Level/LevelLayerZ.cs) compresses the source render list order
/// MakeRenderOrder(layer,row,offset) = row*10000 + layer + offset (Board.cpp:477-483) into
/// ten row slots under EntityRoot(z=5): row*10+0 plant, row*10+1 zombie, row*10+2 mower /
/// armor-drop & limb particle, row*10+3 source RENDER_LAYER_PARTICLE at row+0 (the r65/r116
/// GraveRiseParticles layer, LevelScene.cs:687-698), ... row*10+8 highest (fwoosh, fire
/// impact = source PARTICLE+1), next row starts at (row+1)*10-3 ice.
///
/// Plant::UpdateSquash (Plant.cpp:1511-1524) sets mRenderOrder =
/// Board::MakeRenderOrder(RENDER_LAYER_PARTICLE, mRow, 0) ON THE TICK mState becomes
/// STATE_SQUASH_RISING (after the PRE_LAUNCH countdown reaches 0) and never restores it:
/// Die() removes the plant. Plant::DrawShadow is called inside Plant::Draw (Plant.cpp:4005)
/// with the same Graphics and the plant has ONE RENDER_ITEM_PLANT whose mZPos is
/// plant-&gt;mRenderOrder (Board.cpp:6155, 6037-6044): the shadow rises together with the body
/// and stays painted before it. Zombie::DrawShadow is a separate GROUND item; zombie
/// sublayers (armor/limb particles) are row*10+1/+2, all below the particle slot.
///
/// Therefore a Squash in RISING/FALLING/DONE_FALLING (= SquashComponent.IsNotOnGround)
/// draws at row*10+3: above every same-row plant/zombie/sub-layer, still below its own
/// dust particle (row*10+4, source renderOrder+4) and below every item of the next row
/// (first slot (row+1)*10-3 = row*10+7). The rule is derived from live state on every
/// visual sync, so the change happens on the same 100 Hz tick as the state transition,
/// a fresh Squash (OnSpawn -&gt; STATE_NOTREADY) returns to row*10 with no extra reset path,
/// and no other actor/row/z outside this state can be affected.
///
/// The raised offset is NOT the HUD/cursor-preview band: LevelLayerZ.TopUi=65 (root),
/// preview = 64; the highest raised row-5 squash is EntityRoot(5)+5*10+3=58.
/// </summary>
public static class ActorRenderOrderRules
{
    /// <summary>R14-V01 round30: all compressed row slots now live in Core RowBandZ.Stride=100.
    /// These aliases remain the actor-facing names; runtime code must use RowBandZ.At / helpers.</summary>
    public const int RowStride = RowBandZ.Stride;
    public const int PlantSlot = RowBandZ.PlantSlot;
    public const int ZombieSlot = RowBandZ.ZombieBodySlot;
    public const int DancerBodySlot = RowBandZ.DancerBodySlot;
    public const int HighOffsetZombieSlot = DancerBodySlot; // compatibility alias; only lead Dancer
    public const int ParticleSlot = RowBandZ.ParticleSlot;

    /// <summary>R14-M02: only the lead Dancing Zombie has source aRenderOffset=8 (303008).
    /// ZOMBIE_BACKUP_DANCER initializes offset8 but natural SummonBackupDancer calls SetRow,
    /// resetting mRenderOrder to offset4 (303004); its body/head use ordinary slots10/11.
    /// Directly spawned Backup Dancer follows the same natural post-SetRow representation.</summary>
    public static bool IsHighOffsetZombie(ActorInstance actor) =>
        actor.IsZombie && actor.Definition.Dancer is not null;

    /// <summary>Source DropHead: normal +1; only lead Dancer uses mRenderOrder-1. With its
    /// high-offset body at slot13 this yields Dancer head slot12; ordinary/Backup heads 10+1=11.
    /// Arms still use actor+1 (Dancer slot14).</summary>
    public static int DropHeadLimbZOffset(ActorInstance actor) => actor.Definition.Dancer is not null ? -1 : 1;

    /// <summary>R15-M03: source mRenderOrder of the live zombie (ordinary body slot10, Lead Dancer
    /// body slot13) plus a small effect offset. PoolSplash/mind-control/tire/explosion/dirt/block
    /// +1 = ordinary ZombieLimb11 / DancerArm14, never Particle70. AttachedParticle uses +0
    /// (inside Zombie::Draw after the body).</summary>
    public static int ZombieEffectZ(ActorInstance actor, int offset = 1) =>
        RowBandZ.At(actor.Row, (actor.Definition.Dancer is not null ? RowBandZ.DancerBodySlot : RowBandZ.ZombieBodySlot) + offset);

    /// <summary>Plant.cpp:1521-1523: true exactly on the tick mState enters STATE_SQUASH_RISING and stays true through FALLING / DONE_FALLING (until Die).</summary>
    public static bool UsesRaisedRenderOrder(ActorInstance actor) =>
        actor.IsPlant && actor.Definition.FindComponent("squash") is not null &&
        SquashComponent.IsNotOnGround(actor.State);

    /// <summary>Battle actor root ZIndex relative to EntityRoot (add LevelLayerZ.EntityRoot=5 for the absolute CanvasItem ZIndex).</summary>
    public static int BattleZIndex(ActorInstance actor) =>
        UsesRaisedRenderOrder(actor)
            ? RowBandZ.Particle(actor.Row)
            : IsHighOffsetZombie(actor)
                ? RowBandZ.DancerBody(actor.Row)
                : RowBandZ.At(actor.Row, actor.IsZombie ? RowBandZ.ZombieBodySlot : RowBandZ.PlantSlot);
}
