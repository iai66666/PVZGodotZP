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
    // R121 user feedback, source CutScene.cpp:181-189: ordinary street previews are
    // RENDER_LAYER_LAWN (300000) with their jittered Y bucket; Bungee preview is explicitly
    // RENDER_LAYER_GROUND (200000), mRow=0, so its whole composite must draw BELOW all normal
    // previews. Normal preview Actor ZIndex is 5 + clamp(Y/20,0,40); every street row has
    // originY>=70 => ordinary previews are >=8 relative to EntityLayer. Bungee preview root is
    // pinned to 5 (above PreviewLayer shadow Z4); preview-only arms overlay relative +1 => max 6,
    // strictly below even a top-row ordinary preview y=54 => z=7 (R122 seed2026121700 pin).
    // R122: root5/cord relative-1=4 ties PreviewLayer z4 but is later in tree order (shadow layer
    // installed first), so the cord still draws above its shadow; root5/body5 above shadow4.
    // This does NOT change State.Row/mY/hit-test/tooltip and does NOT touch non-preview battle Bungee.
    public const int PreviewBungeeRootZIndex = 5;
    public const int PreviewBungeeArmsRelativeZIndex = 1;
    public const int PreviewBungeeMaxRelativeOverlayZIndex = PreviewBungeeArmsRelativeZIndex;
    public static int PreviewZIndexFor(bool isBungeePreview, float stateY) =>
        isBungeePreview ? PreviewBungeeRootZIndex : 5 + (int)Math.Clamp(stateY / 20f, 0f, 40f);

    /// <summary>R14-V01 round30: all compressed row slots now live in Core RowBandZ.Stride=100.
    /// These aliases remain the actor-facing names; runtime code must use RowBandZ.At / helpers.</summary>
    public const int RowStride = RowBandZ.Stride;
    public const int PlantSlot = RowBandZ.PlantSlot;
    public const int ZombieSlot = RowBandZ.ZombieBodySlot;
    public const int DancerBodySlot = RowBandZ.DancerBodySlot;
    public const int HighOffsetZombieSlot = DancerBodySlot; // compatibility alias; source aRenderOffset=8 (slot13)
    public const int ParticleSlot = RowBandZ.ParticleSlot;

    /// <summary>ZombieInitialize aRenderOffset=8 (Zombie.cpp 428/466/653): ZOMBIE_GARGANTUAR,
    /// REDEYE_GARGANTUAR, ZOMBIE_ZAMBONI and the lead ZOMBIE_DANCER put their body at source
    /// mRenderOrder ZOMBIE+8 -&gt; compressed slot13 (above ordinary head11 / body10). Catapult
    /// falls through to the default aRenderOffset=4 (line 473-488 does not touch it).
    /// ZOMBIE_BACKUP_DANCER initializes offset8 but natural SummonBackupDancer calls SetRow,
    /// resetting mRenderOrder to offset4 (303004); its body/head use ordinary slots10/11.
    /// Bobsled uses its own offsets 3/1/2/0 (mapped by BobsledRenderOffset), not this rule.</summary>
    public static bool IsHighOffsetZombie(ActorInstance actor) =>
        actor.IsZombie && (actor.Definition.Dancer is not null ||
            actor.Definition.HasComponent("gargantuar") || actor.IsZamboniZombie);

    /// <summary>Source DropHead: normal +1; only lead Dancer uses mRenderOrder-1. With its
    /// high-offset body at slot13 this yields Dancer head slot12; ordinary/Backup heads 10+1=11.
    /// Arms still use actor+1 (Dancer slot14).</summary>
    public static int DropHeadLimbZOffset(ActorInstance actor) => actor.Definition.Dancer is not null ? -1 : 1;

    /// <summary>R15-M03: source mRenderOrder of the live zombie (ordinary body slot10;
    /// aRenderOffset=8 types Dancer/Gargantuar/Redeye/Zamboni slot13) plus a small effect
    /// offset. PoolSplash/mind-control/tire/explosion/dirt/block +1 = ordinary ZombieLimb11 /
    /// high-offset slot14, never Particle70. AttachedParticle uses +0 (inside Zombie::Draw
    /// after the body).</summary>
    public static int ZombieEffectZ(ActorInstance actor, int offset = 1)
    {
        // R56 source Zombie::Draw 6332-6345: attached particle is drawn AFTER the zombie body
        // (for Bungee after DrawBungeeReanim including ARMS). Grabbing Bungee root is at
        // ProjectileSlot=50 with cargo51/ARMS52, so its attached effects use 53+offset, above
        // the whole Bungee composite and still inside the same row band.
        if (actor.IsBungeeZombie)
        {
            // Each state follows its own composite: Grabbing/projectile-layer root50 + cargo51 +
            // ARMS52 → 53+offset. Initial Grave layer is body -3 / cargo -2 / ARMS -1: the event
            // node is appended after the actor, so z=Grave+2 (-1) draws above ARMS and below plant0.
            var ordinary = actor.BungeeProjectileLayer
                ? RowBandZ.At(actor.Row, RowBandZ.ProjectileSlot + 3 + offset)
                : actor.BungeeAirdropLayer
                    ? RowBandZ.At(actor.Row, RowBandZ.ZombieBodySlot + 2 + offset) // R164 SetRow re-base: attached fx drawn after body+ARMS (above overlay z+2)
                    : RowBandZ.BungeeInitialEffect(actor.Row);
            return actor.BungeeAboveBoss ? BungeeOverBossZ(actor.Row, ordinary) : ordinary;
        }
        return RowBandZ.At(actor.Row, (IsHighOffsetZombie(actor) ? RowBandZ.DancerBodySlot : RowBandZ.ZombieBodySlot) + offset);
    }

    /// <summary>Plant.cpp:1521-1523: true exactly on the tick mState enters STATE_SQUASH_RISING and stays true through FALLING / DONE_FALLING (until Die).</summary>
    public static bool UsesRaisedRenderOrder(ActorInstance actor) =>
        actor.IsPlant && actor.Definition.FindComponent("squash") is not null &&
        SquashComponent.IsNotOnGround(actor.State);

    /// <summary>R54 W5R2-MECH-02 source Zombie.cpp 336-337/898,1247: Bungee initial
    /// mRenderOrder=MakeRenderOrder(GRAVE_STONE,row,7) is BELOW plant(302000). In the compressed
    /// RowBandZ the three Bungee composite layers (body/cargo/arms) occupy grave..(-1), all
    /// below PlantSlot=0. From BungeeStealTarget on (flag BungeeProjectileLayer) the root uses
    /// RowBandZ.Projectile(row)=50, cargo/plant=51, ARMS overlay=52. Target is a separate
    /// source render item at PROJECTILE+1 above the entire composite; in the port it sits at
    /// ProjectileSlot+3 (53) so it is strictly above arms(52).</summary>
    // R58 VIS4-01: source target is a separate PROJECTILE render item above attached particles
    // drawn inside the Bungee body. Projectile composite: root50,cargo51,ARMS52,hit/thaw fx53,
    // therefore paper target is the next slot 54 (strictly above ice release / hit fx).
    public static int BungeeTargetZIndex(int row) => RowBandZ.At(row, RowBandZ.ProjectileSlot + 4);

    /// <summary>R163: Bungee target for a live actor; uses the Boss band while BungeeAboveBoss.
    /// The target node subtracts its carrier root ZIndex, so the relative z stays correct.</summary>
    public static int BungeeTargetZIndex(ActorInstance actor)
    {
        var z = RowBandZ.At(actor.Row, RowBandZ.ProjectileSlot + 4);
        return actor.IsBungeeZombie && actor.BungeeAboveBoss ? BungeeOverBossZ(actor.Row, z) : z;
    }

    /// <summary>R163 user rule (explicit requirement, NOT a GOTY source layer: source draws Boss
    /// parts on RENDER_LAYER_BOSS 304000+row*10000 while a Bungee is GRAVE_STONE 301000+row*10000+7
    /// before BungeeStealTarget and PROJECTILE 305000+row*10000 after it — the source Bungee is
    /// not always above the Boss parts). On a board that has a Zomboss, every Bungee composite
    /// layer is mapped into this free compressed band so it always draws above the whole Boss
    /// actor. Ordinary slots map as sub 0..4 (initial body/cargo/arms/hit/effect, from -7..-3)
    /// and 5..9 (grabbing body/cargo/arms/fx/target, from +50..+54); 500 + row*10 + sub stays
    /// clear of the ordinary row bands (row4 max 485) and below GlobalPlantHealth 583 /
    /// TopParticle 591. Ground shadows (GroundShadowLayer BungeeShadow row layers) are separate
    /// ground render items and are not part of this composite.</summary>
    public const int BungeeOverBossBand = 500;
    public static int BungeeOverBossZ(int row, int ordinaryBandZ)
    {
        var slot = ordinaryBandZ - row * RowBandZ.Stride;
        var sub = slot < 0 ? slot + 7 : slot - 45;
        return BungeeOverBossBand + row * 10 + Math.Clamp(sub, 0, 9);
    }

    /// <summary>Battle actor root ZIndex relative to EntityRoot (add LevelLayerZ.EntityRoot=5 for the absolute CanvasItem ZIndex).</summary>
    public static int BattleZIndex(ActorInstance actor)
    {
        // R164: Zomboss is four original boss-part layers (BossSetupReanim groups) with their
        // own Board::AddBossRenderItem Z. The actor root stays at 0 so the part players below
        // Sprite can carry the absolute row-band slots (back-leg row1, front-leg row3, main/
        // back-arm row4), while the boss fireball switches from mRenderOrder+1 to PARTICLE row.
        if (actor.IsBossZombie) return 0;
        if (UsesRaisedRenderOrder(actor))
            return RowBandZ.Particle(actor.Row);
        if (actor.UmbrellaProjectileLayer)
            return RowBandZ.Projectile(actor.Row);
        if (actor.IsBungeeZombie)
        {
            // R164: BungeeDropZombie 1156 SetRow(theGridY) resets the carrier mRenderOrder to
            // MakeRenderOrder(ZOMBIE,row,4) (8183-8189) — the ordinary zombie body slot, not the
            // init GRAVE_STONE+7 layer. cargo = carrier+1 (1167), ARMS overlay = carrier+2.
            if (actor.BungeeAirdropLayer && !actor.BungeeAboveBoss)
                return RowBandZ.At(actor.Row, RowBandZ.ZombieBodySlot);
            var z = actor.BungeeProjectileLayer ? RowBandZ.Projectile(actor.Row) : RowBandZ.BungeeInitial(actor.Row);
            return actor.BungeeAboveBoss ? BungeeOverBossZ(actor.Row, z) : z;
        }
        if (IsHighOffsetZombie(actor))
            return RowBandZ.DancerBody(actor.Row);
        // R163: source ZombieInitialize ZOMBIE_BOBSLED aRenderOffset (leader 3, follower
        // slot1 1, slot2 2, slot3 0 → mRenderOrder = ZOMBIE row + offset) maps to slots 6..9,
        // all below an ordinary zombie (offset4 → slot10). Persists after BobsledCrash: the
        // source never rewrites mRenderOrder when the team becomes four ordinary walkers.
        if (actor.IsZombie && actor.BobsledRenderOffset >= 0)
            return RowBandZ.BobsledBody(actor.Row, actor.BobsledRenderOffset);
        return RowBandZ.At(actor.Row, actor.IsZombie ? RowBandZ.ZombieBodySlot : RowBandZ.PlantSlot);
    }
}
