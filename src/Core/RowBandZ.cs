namespace PVZGodotZP.Core;

/// <summary>
/// R14-V01 round30 unified compressed row-band authority. Source Board::MakeRenderOrder is
/// row*10000 + layer + offset; Godot ZIndex is far smaller, so the port keeps one row band
/// of 100 indices under EntityRoot(z=5). Expanding the old 10-index band gives the source
/// zombie sublayers (ordinary / Dancer head / Dancer body / Dancer arm) their own strict
/// slots while keeping every higher source layer (projectile, mower, hit, particle, dust,
/// health, fwoosh/fire) above them. All row-based presentation/rules should use these helpers
/// (or the compatibility constants delegating here); no bare row*10 should remain in runtime code.
///
/// Strict same-row source order represented here:
///   ice(-10) < crater(-6) < grave(-3) < plant(0) < ordinary zombie body(10)
///   < ordinary/Backup head &amp; limb(11) < Dancer head(12) < Dancer body(13)
///   < Dancer arm(14) < hit particle(45) < projectile(50) < mower(60)
///   < particle/rising Squash/grave-rise(70) < dust/stage particle(75)
///   < plant health(80) < zombie health(82) < fwoosh/fire impact(85) < next-row ice(90).
/// BackupDancer is intentionally ordinary (source SummonBackupDancer -> SetRow resets offset4);
/// only the lead Dancer uses the source offset8 body / -1 DropHead slots.
/// </summary>
public static class RowBandZ
{
    public const int Stride = 100;

    // Pre-plant ground items of this row (source GROUND / crater / gravestone layers).
    public const int IceOffset = -14;
    public const int CraterOffset = -12;
    public const int GraveOffset = -10;
    // R58: room between gravestone and plant for source shadow < Bungee initial body/cargo/ARMS <
    // initial hit/thaw effect < plant. Ordinary shadows stay above Grave and below all actors.
    public const int GroundShadowOffset = -9;
    public const int BungeeShadowOffset = -8;
    public const int BungeeInitialOffset = -7;
    public const int BungeeInitialHitOffset = -4;
    public const int BungeeInitialEffectOffset = -3;

    public const int PlantSlot = 0;
    /// <summary>R15-V02: source WalkIntoHouse sets mRenderOrder=MakeRenderOrder(ZOMBIE,2,0):
    /// above the forced row2 plant, below every ordinary row2 zombie (offset4 body slot10).</summary>
    public const int HouseEntryZombieSlot = 5;
    /// <summary>R163: placed ladder layer. Source GridItem_LADDER = PLANT+800 (302800) sits above
    /// the plant and below every zombie layer (303000+). It used to share slot 9 with the
    /// Bobsled band; moved to the free slot 4 so source Bobsled aRenderOffset sublayers fit
    /// in 6..9 (all strictly below the ordinary zombie body slot 10 = source offset 4).</summary>
    public const int LadderSlot = 4;
    /// <summary>R163: ZombieInitialize 524-554 ZOMBIE_BOBSLED aRenderOffset: leader 3,
    /// follower slot1 1, slot2 2, slot3 0. Source mRenderOrder = ZOMBIE row + aRenderOffset,
    /// so the 4 team members draw in the order slot3(6) &lt; slot1(7) &lt; slot2(8) &lt; leader(9)
    /// and every one of them stays below an ordinary zombie (offset4 → slot10).</summary>
    public const int BobsledBodySlot = 6;
    public const int ZombieBodySlot = 10;
    public const int ZombieLimbSlot = 11;
    public const int DancerHeadSlot = 12;
    public const int DancerBodySlot = 13;
    public const int DancerArmSlot = 14;
    public const int HighestActorSlot = DancerArmSlot;
    /// <summary>R56/R58 row layers: ordinary ground shadows above grave and below the Bungee initial block; Bungee's own shadow one slot lower.</summary>
    public static int GroundShadow(int row) => At(row, GroundShadowOffset);
    public static int BungeeShadow(int row) => At(row, BungeeShadowOffset);
    public static int BungeeInitial(int row) => At(row, BungeeInitialOffset);
    public static int BungeeInitialHit(int row) => At(row, BungeeInitialHitOffset);
    public static int BungeeInitialEffect(int row) => At(row, BungeeInitialEffectOffset);

    public const int ProjectileSlot = 50;
    public const int MowerSlot = 60;
    // Hit splats are zombie-attached in source and drawn inside the zombie band after its body
    // (Projectile.cpp:931); the single port hit layer therefore stays above all Dancer layers
    // but below projectile (and mower), preserving the old r131 hit<projectile<mower pixel order.
    public const int HitParticleSlot = 45;
    public const int ParticleSlot = 70;
    public const int DustSlot = 75;
    public const int PlantHealthLayerOffset = 80;
    public const int ZombieHealthLayerOffset = 82;
    public const int HighestRowOffset = 85;
    // R145 follow-up: health overlays are no longer row-local slots. All plant-projectile
    // bodies share global rel579/eff584, so every row's plant health must sit above that.
    // Use the two free top-row slots 83/84 (rel583/584, eff588/589): strictly above every
    // projectile (eff584), below top-row fwoosh/fire-impact rel585/eff590, below preview591,
    // Fog593, AboveFog594 and Hud/TopUi595. Plant rows share the plant-kind z and zombie kind z
    // is exactly one above; both remain strictly below HUD. No existing row-core slot changes.
    public const int GlobalPlantHealthOffset = 83;
    public const int GlobalZombieHealthOffset = 84;
    public static int GlobalPlantHealth(int row) => At(BoardGeometry.MaxRows - 1, GlobalPlantHealthOffset);
    public static int GlobalZombieHealth(int row) => At(BoardGeometry.MaxRows - 1, GlobalZombieHealthOffset);

    public static int At(int row, int slot) => row * Stride + slot;
    /// <summary>R151 V5: source RENDER_LAYER_GROUND=200000 + row*10000 + offset. This port's
    /// existing ground decal band maps source offset+3 to GroundShadowOffset(-9); retain that
    /// convention for other ground offsets (BlastMark source offset+2 -> slot -10).</summary>
    public static int Ground(int row, int offset) => At(row, GroundShadowOffset + (offset - 3));
    public static int Ice(int row) => At(row, IceOffset);
    public static int Crater(int row) => At(row, CraterOffset);
    public static int Grave(int row) => At(row, GraveOffset);
    public static int Plant(int row) => At(row, PlantSlot);
    public static int Ladder(int row) => At(row, LadderSlot);
    public static int BobsledBody(int row, int sourceRenderOffset) =>
        At(row, BobsledBodySlot + (sourceRenderOffset < 0 ? 0 : sourceRenderOffset > 3 ? 3 : sourceRenderOffset));
    public static int ZombieBody(int row) => At(row, ZombieBodySlot);
    public static int ZombieLimb(int row) => At(row, ZombieLimbSlot);
    public static int DancerHead(int row) => At(row, DancerHeadSlot);
    public static int DancerBody(int row) => At(row, DancerBodySlot);
    public static int DancerArm(int row) => At(row, DancerArmSlot);
    public static int Projectile(int row) => At(row, ProjectileSlot);
    public static int Mower(int row) => At(row, MowerSlot);
    public static int HitParticle(int row) => At(row, HitParticleSlot);
    public static int Particle(int row) => At(row, ParticleSlot);
    public static int Dust(int row) => At(row, DustSlot);
    // R145 follow-up: canonical live health-layer z is global (above every plant projectile).
    public static int PlantHealth(int row) => GlobalPlantHealth(row);
    public static int ZombieHealth(int row) => GlobalZombieHealth(row);
    public static int HighestEffect(int row) => At(row, HighestRowOffset);
    public static int NextRowFirstBoardSlot(int row) => Ice(row + 1);

    /// <summary>Translate the old data-driven compressed particle offsets (0/1/2/3/4/8) to the
    /// expanded particle/dust/highest bands. Keeps data-only particle definitions above all
    /// same-row actors (including Dancer arm) and below the next row's ice band.</summary>
    public static int EffectSlotFromLegacyOffset(int legacyOffset) => legacyOffset switch
    {
        <= 0 => PlantSlot,
        1 or 2 or 3 => ParticleSlot,
        4 => DustSlot,
        _ => HighestRowOffset,
    };
}
