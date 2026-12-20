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
    public const int RowStride = 10;
    public const int PlantSlot = 0;
    public const int ZombieSlot = 1;
    /// <summary>Compressed equivalent of MakeRenderOrder(RENDER_LAYER_PARTICLE,row,0) (EntityRoot-relative, same slot r65/r116 gave the grave-rise particles).</summary>
    public const int ParticleSlot = 3;

    /// <summary>Plant.cpp:1521-1523: true exactly on the tick mState enters STATE_SQUASH_RISING and stays true through FALLING / DONE_FALLING (until Die).</summary>
    public static bool UsesRaisedRenderOrder(ActorInstance actor) =>
        actor.IsPlant && actor.Definition.FindComponent("squash") is not null &&
        SquashComponent.IsNotOnGround(actor.State);

    /// <summary>Battle actor root ZIndex relative to EntityRoot (add LevelLayerZ.EntityRoot=5 for the absolute CanvasItem ZIndex).</summary>
    public static int BattleZIndex(ActorInstance actor) =>
        UsesRaisedRenderOrder(actor)
            ? actor.Row * RowStride + ParticleSlot
            : actor.Row * RowStride + (actor.IsZombie ? ZombieSlot : PlantSlot);
}
