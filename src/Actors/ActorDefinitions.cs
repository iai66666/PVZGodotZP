using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace PVZGodotZP.Actors;

public enum ActorKind
{
    Plant,
    Zombie,
}

public enum ActorImplementationStatus
{
    /// <summary>Stats + components + visual are backed by original evidence and implemented.</summary>
    Implemented,

    /// <summary>Stats are data-only; visual/behavior evidence is still TODO. The runtime must not invent one.</summary>
    DataOnly,
}

public enum ActorPhase
{
    Idle,
    Walking,
    Attacking,
    Vaulting,
    Dying,
    Dead,
    /// <summary>r116 3-3 SNORKEL_ZOMBIE submerged: only DamageRangeFlags.Submerged reaches it
    /// (Zombie::EffectedByDamage 8163-8180: submerged = snokel &amp;&amp; mInPool &amp;&amp; !mIsEating).</summary>
    Submerged,
    /// <summary>r116 3-3 SNORKEL INTO_POOL dive: off-ground class like Vaulting (only
    /// DamageRangeFlags.OffGround reaches it; Zombie::EffectedByDamage 8142-8156).</summary>
    EnteringPool,
    /// <summary>r116 3-6 ZOMBIE_BOBSLED_TEAM follower still on the sled (GetBobsledPosition &gt; 0):
    /// Zombie::EffectedByDamage 8137-8140 returns false - only the lead zombie can be hit
    /// while the sled exists.</summary>
    SledRiding,
    /// <summary>r116 3-6 BOBSLED_CRASHING (150 ticks): EffectedByDamage 8152 treats it like the
    /// other off-ground phases, so only range flags carrying OffGround can reach it.</summary>
    SledCrashing,
    /// <summary>r116 3-8 Z_15 PHASE_DOLPHIN_INTO_POOL: off-ground class (EffectedByDamage 8147-8148).</summary>
    DolphinIntoPool,
    /// <summary>r116 3-8 Z_15 PHASE_DOLPHIN_RIDING: on the water surface, ordinary damage eligibility.</summary>
    DolphinRiding,
    /// <summary>r116 3-8 Z_15 PHASE_DOLPHIN_IN_JUMP: off-ground class (EffectedByDamage 8148).</summary>
    DolphinInJump,
    /// <summary>W4 Z_17 PHASE_BALLOON_POPPING: off-ground class (Zombie.cpp 8142-8155: only
    /// DamageRangeFlags.OffGround reaches it); IsFlying() stays true until the pop clip completes.</summary>
    BalloonPopping,
}

public enum DamageKind
{
    Normal,
    Chill,
    Explosion,
    Chomp,
    /// <summary>Lawn mower run-over (Zombie::MowDown → PHASE_ZOMBIE_MOWERED), not a normal death.</summary>
    Mower,
    /// <summary>Zombie chew (Zombie::EatPlant DAMAGE_PER_EAT): plants flash and die immediately.</summary>
    Eaten,
    /// <summary>Shovel dig (Board::MouseDownWithTool → Plant::Die): instant plant removal, no gulp/flash.</summary>
    Shovel,
}

public sealed class ActorsFile
{
    public int SchemaVersion { get; set; }
    public string VersionProfile { get; set; } = string.Empty;
    public string Source { get; set; } = string.Empty;
    public List<ProjectileDefinition> Projectiles { get; set; } = new();
    public List<ActorDefinition> Plants { get; set; } = new();
    public List<ActorDefinition> Zombies { get; set; } = new();
}

/// <summary>
/// One data-driven actor. The JSON file is the single source of truth for stats and
/// visual wiring; Godot classes only interpret it. See docs/ACTOR_RUNTIME.md.
/// </summary>
public sealed class ActorDefinition
{
    /// <summary>Unified id: P_01..P_49 for plants, Z_01..Z_33 for zombies.</summary>
    [JsonPropertyName("actorId")]
    public string Id { get; set; } = string.Empty;

    public ActorKind Kind { get; set; }

    /// <summary>Legacy SEED/ZOMBIE id from plants.json/zombies.json (migration alias).</summary>
    public string LegacyId { get; set; } = string.Empty;

    /// <summary>Legacy SeedType index (plants) or ZombieType index (zombies).</summary>
    public int LegacyIndex { get; set; }

    public string DisplayNameKey { get; set; } = string.Empty;

    public int Health { get; set; }
    public int Damage { get; set; }

    /// <summary>
    /// Original Zombie::EatPlant (GOTY 7033-7071, local EN 0x52FB40): awake Jalapeno/Cherry/
    /// Doom/Ice/Hypno (and the other active/invulnerable states) are selected and chewed in
    /// pose, but take no bite damage; asleep mushrooms are ordinary edible plants. This is
    /// NOT CanBeEaten: the plant stays a valid Zombie::FindPlantTarget target, keeps its
    /// Anim_eat timed events/foley/flash, and the Potato Mine state gate is separate.
    /// </summary>
    public bool AwakeChewImmune { get; set; }

    /// <summary>
    /// Board::TotalZombiesHealthInWave 0x412E30 skips ZOMBIE_BUNGEE (type 0x14). The actor
    /// data declares that exclusion (only Z_21 Bungee); the wave-health sum reads this flag
    /// generically instead of branching on a zombie/actor id or level id.
    /// </summary>
    public bool ExcludeFromWaveHealth { get; set; }

    /// <summary>
    /// r116 3-3: source Board::IsZombieTypePoolOnly (Board.cpp:2514-2517: SNORKEL and DOLPHIN
    /// RIDER). Board::RowCanHaveZombieType (2519-2554) allows these types ONLY on
    /// PLANTROW_POOL rows and forbids every other type on a pool row early in a level. In this
    /// port the same rule is data declared per zombie: the wave row picker filters the
    /// eligible row set for a poolOnly zombie to water rows (never a row/actor-id switch).
    /// </summary>
    public bool PoolOnly { get; set; }

    /// <summary>r118: Zombie::ZombieTypeCanGoInPool 8284-8298 - only NORMAL, CONE, PAIL and FLAG
    /// (plus SNORKEL / DOLPHIN_RIDER, which own their pool state machine) ever enter mInPool
    /// through CheckForPool. Other zombies walk over pool rows without immersion: no 300-tick
    /// in-pool IceTrap countdown, no CheckForPool frozen-water gate, no in-pool draw clip.
    /// Data: actors.json Z_01..Z_04 declare canGoInPool=true (no actor/type-id branch in code).</summary>
    public bool CanGoInPool { get; set; }

    /// <summary>r118: Zombie::ZombieTypeCanGoInPool (Zombie.cpp:8284-8298): this type may ever
    /// stand on a PLANTROW_POOL row (normal/cone/pail/flag/snorkel/dolphin and the hypnotised
    /// pea-heads). Board::RowCanHaveZombieType forbids every other type on water rows.
    /// Data declared in actors.json; the row picker never switches on an actor id.</summary>
    public bool PoolCapable { get; set; }

    // ---------------------------------------------------------------------------------
    // r44 / R43A-01: local 1.0.0.1051 Zombie::Initialize spawn placement and the
    // pole-vaulter Initialize branch (0x522cb4..0x522d0f). All numbers are data; the
    // runtime never keys on an actor id, a legacy type index or a level id.
    //
    // Original wave order for one zombie (after Board::PickRowForNewZombie):
    //   Board::AddZombieInRow variant = !Rand(5)                      (0x40ddf2)
    //   Zombie::Initialize x = 780 + Rand(40) (+40 on a flag wave)    (0x522597..0x522798)
    //   Zombie::Initialize mGroanCounter = 400 + Rand(101)             (0x522651)
    //   PickRandomSpeed #1 .23...37 (discarded)                        (0x52279d)
    //   LoadReanim -> StartWalkAnim: PickRandomSpeed #2 + Rand(2)      (0x52f3..)
    //   [type-3 branch, only when SpawnX is declared]
    //       mVariant = 0; mPosX = 870 + Rand(10)                       (0x522cd8..0x522cef)
    //       on-board: anim_run + PickRandomSpeed #3 .66...68 kept      (0x522d03..0x522d0f)
    //   off-board LoadReanim idle rolls happen before that branch.
    // ---------------------------------------------------------------------------------

    /// <summary>
    /// Generic Zombie::Initialize 0x522597 placement base for every zombie: the first
    /// mPosX roll is InitializeSpawnX + Rand(InitializeSpawnXRandomRange). 780 in source.
    /// </summary>
    public float InitializeSpawnX { get; set; } = 780f;

    /// <summary>Range of the generic Zombie::Initialize Rand(N) placement roll (40).</summary>
    public int InitializeSpawnXRandomRange { get; set; } = 40;

    /// <summary>Zombie::Initialize 0x52278f..0x522798 IsFlagWave(mFromWave) adds +40 to mPosX.</summary>
    public float FlagWaveSpawnXBonus { get; set; } = 40f;

    /// <summary>v1.0.21 ZOMBIE_TALLNUT_HEAD (Zombie.cpp 780): the Initialize switch adds +30
    /// to mPosX after LoadReanim. Off-board previews keep their street-slot X (mPosX is
    /// overwritten by PlaceAZombie), so only real on-board placement uses this shift.</summary>
    public float InitializeSpawnXShift { get; set; }

    /// <summary>
    /// R43A-01 data override: when declared, this zombie's Initialize branch runs after
    /// the generic walk-clip roll and overwrites mPosX with SpawnX + Rand(SpawnXRandomRange)
    /// (local 0x522cdb..0x522cef), discarding the earlier generic placement roll and any
    /// flag-wave +40. Only Z_05 (pole vaulter) declares it: 870 / 10. Null = ordinary
    /// zombie, generic placement above is kept. The branch also consumes its Rand(N) for
    /// off-board previews (which then pin X to the street slot).
    /// </summary>
    public float? SpawnX { get; set; }

    /// <summary>Rand(N) range of the Initialize branch placement override (10 for Z_05).</summary>
    public int SpawnXRandomRange { get; set; }

    /// <summary>r116 3-6: ZombieInitialize switch overwrite of mPosX after the generic 780+Rand(40)
    /// roll + flag bonus (ZAMBONI: WIDE_BOARD_WIDTH+Rand(10)=800..809; BOBSLED leader: 880).
    /// Read after the component OnSpawn speed rolls; consumes Rand(range) when range &gt; 0.</summary>
    public float? PostInitializeSpawnX { get; set; }
    public int PostInitializeSpawnXRandomRange { get; set; }

    /// <summary>r116 3-6: Board::RowCanHaveZombieType - this type may not spawn on a pool water
    /// row (Zamboni / Bobsled are not in Zombie::ZombieTypeCanGoInPool 8284-8298).</summary>
    public bool LandOnly { get; set; }
    /// <summary>r116 3-6: ZOMBIE_BOBSLED row gate - the row must have live ice (mIceTimer[row]!=0,
    /// Board.cpp 2555) and a composed bobsled needs Board::CanAddBobSled (2625-2635).</summary>
    public bool RequiresIceRow { get; set; }
    /// <summary>Board::SpawnZombieWave 4955-4961: when RequiresIceRow and no usable ice, spawn
    /// SpawnFallbackCount of this actor id instead (4 x ZOMBIE_NORMAL in the source).</summary>
    public string SpawnFallbackActorId { get; set; } = string.Empty;
    public int SpawnFallbackCount { get; set; }

    /// <summary>
    /// Initialize branch 0x522cd8: mVariant = 0. The original still consumes the earlier
    /// AddZombieInRow Rand(5); this flag only forces the final variant to false for the
    /// data-declared branch (Z_05 = true; every other zombie keeps its normal 20% roll).
    /// </summary>
    public bool ForceNoVariant { get; set; }

    /// <summary>Nominal movement speed in board pixels per 100 Hz tick.</summary>
    public float Speed { get; set; }

    /// <summary>Optional PickRandomSpeed range (original Board::PickRandomSpeed).</summary>
    public float SpeedMin { get; set; }
    public float SpeedMax { get; set; }

    /// <summary>Shoot/eat/produce interval in 100 Hz ticks.</summary>
    public int AttackInterval { get; set; }

    /// <summary>Projectile id or NONE. Plants with NONE do not get a ShooterComponent.</summary>
    public string Projectile { get; set; } = "NONE";

    public MuzzleDefinition? Muzzle { get; set; }
    /// <summary>Optional source shadow (IMAGE_PLANTSHADOW). Null = no shadow for this actor.</summary>
    public ShadowDefinition? Shadow { get; set; }
    /// <summary>Shooting animation/counter contract (original Plant::FindTargetAndFire / UpdateShooting).</summary>
    public ShootDefinition? Shoot { get; set; }
    /// <summary>Zombie _ground gait contract (original UpdateAnimSpeed / UpdateWalking).</summary>
    public WalkDefinition? Walk { get; set; }
    /// <summary>r118 A-10: Bobsled's post-crash normal-walker gait from Zombie_bobsled's anim_walk
    /// _ground track. Kept separate from Walk so initialization does not run StartWalkAnim's
    /// extra speed/Rand(2) rolls; installed as WalkOverride when PHASE_BOBSLED_CRASHING ends.</summary>
    public WalkDefinition? CrashWalk { get; set; }
    /// <summary>r118 A-02: Zombie.json anim_swim 250..291 _ground samples (ordinary pool-capable
    /// zombies). StartWalkAnim(0) after HEIGHT_IN_TO_POOL selects this without Rand(2); leaving
    /// the pool restores the land Walk.</summary>
    public WalkDefinition? SwimWalk { get; set; }
    /// <summary>Pole-vault contract (Zombie::UpdateZombiePolevaulter); null = no vaulting.</summary>
    public VaultDefinition? Vault { get; set; }
    /// <summary>r116 3-8 Dolphin rider contract (Zombie::UpdateZombieDolphinRider 1817-1936); null = not a dolphin rider.</summary>
    public DolphinRiderDefinition? DolphinRider { get; set; }
    /// <summary>Generic planting placement contract (original Board::CanPlantAt seed rules). Null = normal.</summary>
    public ActorPlacementDefinition? Placement { get; set; }
    /// <summary>Original Plant::IsFlying(seed) (Plant.cpp 5120-5123: only INSTANT_COFFEE): the
    /// fourth GetPlantsOnLawn slot. Inert until that data-only actor is implemented.</summary>
    public bool PlantFlying { get; set; }
    /// <summary>Original Plant::GetPlantRect horizontal span (Plant.cpp 5138-5158): TALLNUT
    /// (left 10, width 80), PUMPKIN (left 0, width 100 = mWidth 120 - 20), default (left 10,
    /// width 60). Null = default.</summary>
    public PlantRectDefinition? PlantRect { get; set; }
    /// <summary>Optional Zombie collision/attack rect override (GOTY ZombieInitialize per type).
    /// Null = ordinary mWidth 120, mZombieRect (36,42), mZombieAttackRect (50,20).</summary>
    public ZombieMeleeRectDefinition? Melee { get; set; }
    /// <summary>Newspaper shield-break → gasp → mad contract (generic; no actor id branch).</summary>
    public NewspaperDefinition? Newspaper { get; set; }
    /// <summary>Dancing zombie moonwalk / finger-snap / backup-summon contract.</summary>
    public DancerDefinition? Dancer { get; set; }
    /// <summary>Backup dancer rising-from-ground / leader-synced dance contract.</summary>
    public BackupDancerDefinition? BackupDancer { get; set; }
    /// <summary>W4 4-1 Z_16 JACK_IN_THE_BOX_ZOMBIE contract (Zombie.cpp 499-522 / 2036-2083).
    /// Null for every other actor; the component never branches on actor/legacy/level ids.</summary>
    public JackInTheBoxDefinition? JackInTheBox { get; set; }
    /// <summary>W4 P_27 CACTUS contract (Plant.cpp 434-436/605-610/733-819/946-998/
    /// 1708-1750/2545-2582/3205-3418/3901-3905/4515-4538/4635-4647). Null for every other
    /// actor; CactusComponent reads only this block and never branches on actor/legacy/level ids.</summary>
    public CactusDefinition? Cactus { get; set; }
    /// <summary>W4 P_28 BLOVER contract (Plant.cpp 202-218 / 1613-1621 / 2547-2590 /
    /// 4259-4277 / 4300-4307). Null for every other actor; BloverComponent reads only this
    /// block and never branches on actor/legacy/level ids.</summary>
    public BloverDefinition? Blover { get; set; }
    /// <summary>W5 M4 P_36 COFFEE_BEAN contract (Plant.cpp 437-439/1635-1645/2529-2540/4388-4400).</summary>
    public CoffeeBeanDefinition? CoffeeBean { get; set; }
    /// <summary>W4 Z_17 BALLOON_ZOMBIE contract (Zombie.cpp 622-649 / 1647-1664 / 1677-1685 /
    /// 4259-4275 / 7810-7826 / 7977-8004 / 9582-9585). Null for every other actor; the
    /// BalloonComponent reads only this block and never branches on actor/legacy/level ids.</summary>
    public BalloonDefinition? Balloon { get; set; }
    /// <summary>W4 P_29 SPLIT_PEA contract (Plant.cpp 240-260 / 743-764 / 946-998 / 3205-3418).</summary>
    public SplitPeaDefinition? SplitPea { get; set; }
    /// <summary>W4 P_30 STARFRUIT contract (Plant.cpp 859-944; Projectile.cpp star rules).</summary>
    public StarfruitDefinition? Starfruit { get; set; }
    /// <summary>W4 Z_18 DIGGER_ZOMBIE contract (Zombie.cpp 353-378 / 2700-2813).</summary>
    public DiggerDefinition? Digger { get; set; }
    /// <summary>W4 P_31 PUMPKIN contract (Plant.cpp 401-409 / 517-520 / 5145-5148). Null for
    /// every other actor; PumpkinComponent / PlantStackRules read only this block and the
    /// component list, never an actor/legacy/level id.</summary>
    public PumpkinDefinition? Pumpkin { get; set; }
    /// <summary>W4 Z_19 POGO_ZOMBIE contract (Zombie.cpp 602-611/1402-1428/1430-1525).</summary>
    public LadderDefinition? Ladder { get; set; }
    /// <summary>W5 M3 Zombie::CanTargetPlant 6392-6396 ladder-only foods: WALL_NUT/TALL_NUT/
    /// PUMPKINSHELL. Data marker keeps the rule actor-id free.</summary>
    public bool LadderTarget { get; set; }
    public PogoDefinition? Pogo { get; set; }
    /// <summary>W4 Z_20 ZOMBIE_YETI contract (Zombie.cpp 284-289/4061-4072/1191-1198/5108). Null for every other actor.</summary>
    public YetiDefinition? Yeti { get; set; }
    /// <summary>W4 P_32 MAGNET_SHROOM contract (Plant.cpp 1858-1970/2008-2159).</summary>
    public MagnetShroomDefinition? MagnetShroom { get; set; }
    /// <summary>Off-board/AI-disabled idle variants (original Zombie::LoadReanim).</summary>
    public IdleDefinition? Idle { get; set; }
    public ReanimVisualDefinition? Reanim { get; set; }
    public AttachmentDefinition? Attachment { get; set; }
    public AppearanceDefinition? Appearance { get; set; }
    /// <summary>v1.0.21 ZomBotany plant-head attachment visuals (Z_27..Z_32 only). Null elsewhere.</summary>
    public ZomBotanyVisualDefinition? ZomBotany { get; set; }

    /// <summary>
    /// Optional zombie Foley contract (r43 / R42A2-02; local Zombie::UpdatePlaying 0x52b340
    /// and Zombie::Initialize 0x524020 PlayZombieAppearSound). Null = ordinary zombie: the
    /// ambient groan uses the tongue-variant BRAINS pool when mVariant, otherwise the 6-pool
    /// GROAN, and no appear sound. Data overrides encode Gargantuar low groan, Boss silence
    /// and the three special appear sounds without an actor-id / legacy-index / level branch.
    /// </summary>
    public ZombieAudioDefinition? Audio { get; set; }

    /// <summary>
    /// Zombie body reanim visual-root offset from the logical mPos state. Source
    /// Zombie::UpdateReanim (FUN_0052C310 / GetDrawPos FUN_0052D9E0): the base body overlay
    /// world origin is (mPosX+15, mPosY-8) at scale 1, altitude 0. r60 local GetDrawPos type
    /// branches make Z_05 pole vaulter (9,-19) and Z_08 football (15,-24); other zombie
    /// actors stay (15,-8). Data declares it for all 33 zombies; plants keep it null.
    /// State.X/Y, collision and hit rectangles always remain the logical raw mPos - only
    /// presentation adds it.
    /// </summary>
    public VisualRootOffsetDefinition? VisualRootOffset { get; set; }

    /// <summary>R163 Zombie::CheckForBoardEdge 4552-4556: per-type aEdgeX (BOARD_EDGE=-100,
    /// GARGANTUAR/REDEYE and POLEVAULTER -150, CATAPULT/FOOTBALL/ZAMBONI -175, ...).</summary>
    public float BoardEdgeX { get; set; } = -100f;

    /// <summary>
    /// Original PlantDrawHeightOffset(board=null, plant, seed, -1, -1) static vertical draw
    /// offset in board pixels (GOTY Plant.cpp:3538-3671; local FUN_00465040). It shifts the
    /// drawn plant body and its DrawShadow parameter only: original mX/mY stay
    /// (GridToPixelX, GridToPixelY=rowY), so State.Y, hit rectangles, Plant::Fire origins
    /// and plant-centred particles remain on raw mY. Null on zombies and non-reanim data-only
    /// definitions. r60: -40 GRAVE_BUSTER, -14 SCAREDY_SHROOM, +5 PUFF_SHROOM, etc.
    /// </summary>
    public float? PlantDrawHeightOffsetY { get; set; }

    [JsonIgnore]
    public float PlantDrawHeightOffset => PlantDrawHeightOffsetY ?? 0f;
    /// <summary>W5 M1 PlantFlowerPotHeightOffset(seed, 1.0f) from Plant.cpp 3486-3536. At scale 1
    /// the aScaleOffsetFix cancels, leaving -5 default, -10 Chomper/Plantern, 0 Scaredy-shroom.</summary>
    public float FlowerPotHeightOffsetY { get; set; } = -5f;

    /// <summary>
    /// r116 3-7: optional per-cell PlantDrawHeightOffset overrides (first matching rule wins;
    /// no match = plantDrawHeightOffsetY). Spikeweed has a 6-row pool branch: bottom row
    /// col &lt; 7 = 12, bottom row col &gt;= 7 = 1, all other rows = 15 (Plant.cpp:3631-3668).
    /// Used for the live actor only; the cursor/almanac use the board=null static value.
    /// </summary>
    public List<PlantRowDrawOffsetRule>? PlantRowDrawOffsets { get; set; }

    public float PlantDrawHeightOffsetAt(int row, int column)
    {
        if (PlantRowDrawOffsets is { Count: > 0 } rules)
        {
            foreach (var rule in rules)
            {
                if ((rule.Row < 0 || rule.Row == row) && column >= rule.FromColumn && column <= rule.ToColumn)
                    return rule.OffsetY;
            }
        }
        return PlantDrawHeightOffset;
    }

    /// <summary>
    /// Original zombie armor damage-stage appearance (helmet then shield). Null keeps the
    /// legacy static armor art. Thresholds, track image overrides and the depleted drop
    /// contract are data; presentation only reads HelmetHealth/ShieldHealth from the state.
    /// </summary>
    public ArmorAppearanceDefinition? ArmorAppearance { get; set; }

    /// <summary>
    /// Original body damage thresholds. Zombie::UpdateDamageStates @0x52A470:
    /// mBodyHealth &lt; 2/3 mBodyMaxHealth drops the arm (and mBodyHealth must be &gt; 0);
    /// mBodyHealth &lt; 1/3 mBodyMaxHealth drops the head. Only actors with this block
    /// opt into the behaviour; every other zombie keeps the legacy path.
    /// </summary>
    public DamageStateDefinition? DamageStates { get; set; }

    /// <summary>Original death contract (PlayDeathAnim/UpdateDeath). Null keeps the legacy path.</summary>
    public DeathDefinition? Death { get; set; }

    /// <summary>
    /// Optional Zombie::ApplyBurn contract overrides (local 1.0.0.1051 0x532b70). Null uses
    /// BurnDefinition.Default: body health &lt; 1800 charred death, otherwise TakeDamage(1800, 0x12).
    /// The threshold never looks at shield/helmet health.
    /// </summary>
    public BurnDefinition? Burn { get; set; }

    /// <summary>R163 Gargantuar/Redeye presentation contract (Zombie.cpp 431-455, 7897-7922, 8765-8786).
    /// Held-object random variant, initial Redeye head override, body damage stage image
    /// overrides and the tracks hidden once the Imp has been thrown. Data only; no actor id
    /// branching in presentation code.</summary>
    public GargantuarAppearanceDefinition? GargantuarAppearance { get; set; }

    /// <summary>
    /// r116 3-7: data-only DAMAGE_SPIKE reaction (Plant.cpp DoRowAreaDamage 698-711). ZOMBONI /
    /// CATAPULT carry { damage: 1800, destroysPlant: true }: a Spikeweed hit uses 1800 instead of
    /// 20 and the Spikeweed Die()s. Other zombies (including the Bobsled lead) omit it and take
    /// the ordinary 20 through the shared damage pipeline.
    /// </summary>
    public SpikeReactionDefinition? SpikeReaction { get; set; }

    /// <summary>
    /// Original mower kill contract (Zombie::MowDown: REANIM_LAWN_MOWERED_ZOMBIE, mAnimRate 8,
    /// PLAY_ONCE_AND_HOLD, mIsAttachment=false; 101 Reanimation::Update calls at 2 per tick
    /// then UpdateMowered at T+51 drops the MOWERED head/arm particles and removes the
    /// zombie). Null keeps the normal-death fallback.
    /// </summary>
    public MowerSquashDefinition? MowerSquash { get; set; }

    /// <summary>
    /// Generic health-stage appearance (r24). Thresholds, track image overrides, stage-change
    /// particle and the eaten slowdown all come from data (Wall-nut CRACKED1/2, Plant::AnimateNuts).
    /// </summary>
    public HealthStagesDefinition? HealthStages { get; set; }

    /// <summary>
    /// Feedback when a zombie chews this actor (r24): alternate chew cue + mouth particle
    /// selected by the TARGET plant (Wall-nut: FOLEY_CHOMP_SOFT + WALLNUT_EAT_SMALL). Null = "chomp".
    /// </summary>
    public ChewFeedbackDefinition? ChewFeedback { get; set; }

    /// <summary>
    /// Blink countdown + clip contract (r24-blink, migrated to the shared board RNG in r57).
    /// Every plant with a body reanim declares this block: PlantInitialize consumes the generic
    /// 400 + Rand(400) countdown for all of them (r57 / R56-A02). Data-declared clips (currently
    /// the Wall-nut family) additionally render the original attached blink reanim: DoBlink
    /// draws 400 + Rand(400), the nut override 1000 + Rand(1000), then the weighted Rand(10)
    /// clip selection. Null only on non-reanim plants and zombies.
    /// </summary>
    public BlinkDefinition? Blink { get; set; }

    /// <summary>
    /// Plant::PlantInitialize body-reanim animation-rate contract (r57 / R56-A01). Required for
    /// every plant definition that declares a body reanim; null on non-reanim plants and on
    /// zombies. InitialMin/Max is the generic RandRangeFloat(10,15) every body reanim draws
    /// first (EN 1.0.0.1051 PlantInitialize 0x45db60 ghidra_r21_plantall.txt:837-844; GOTY
    /// Plant.cpp:162-168). OverrideMin/Max is the later PlantInitialize switch re-roll for the
    /// pea family (15..20 for PEASHOOTER/SNOW_PEA/REPEATER/THREEPEATER). FixedFps is the
    /// constant switch assignment that does not consume a draw (POTATO_MINE mAnimRate = 12.0f).
    /// The generic draw always happens before any override.
    /// </summary>
    public PlantBodyRateDefinition? BodyRate { get; set; }

    /// <summary>
    /// r59 / R57-A04: original Plant::IsNocturnal (GOTY Plant.cpp:5081-5094). On a day board
    /// (StageIsNight false) an in-play nocturnal plant calls SetSleeping(true) inside
    /// PlantInitialize, after its body rate/blink draws and before component OnSpawn counters.
    /// On a night board it never sleeps. Per-plant behaviour data, never an actor/legacy/level id.
    /// </summary>
    public bool Nocturnal { get; set; }

    /// <summary>
    /// r59: Plant::SetSleeping animation/RNG contract for a nocturnal plant (GOTY Plant.cpp:533-603;
    /// local EN FUN_0045e860). Null on day plants and on non-playable definitions without the contract.
    /// </summary>
    public PlantSleepDefinition? PlantSleep { get; set; }

    /// <summary>
    /// r58: PlantInitialize switch-tail position jitter (EN 0x45db60 lines 1032-1062 / GOTY
    /// Plant.cpp:372-400). In-play only: X then Y integer draws offset = offset + Rand(range),
    /// applied to the logical spawn position. Null = no jitter (previews never reach this switch).
    /// </summary>
    public PlantInitializeJitterDefinition? PlantInitializeJitter { get; set; }

    /// <summary>
    /// r58: Plant::Animate top-of-tick body shake (EN 0x464db0 lines 5347-5352 / GOTY
    /// Plant.cpp:3420-3426): two RandRangeFloat draws on the shared board RNG every tick the
    /// simulation reaches Plant::Animate. Null = no shake draws. Presentation-only draw offset;
    /// logical X/Y, collision and targeting stay raw mPos.
    /// </summary>
    public PlantAnimateShakeDefinition? PlantAnimateShake { get; set; }

    /// <summary>
    /// Generic state-driven body animation table (r39): when an actor's component State is N,
    /// presentation plays StateAnimations[N].Animation with its loop flag and RateFps (0 = use
    /// the reanim definition fps). Acted on by PlantActor; e.g. Chomper bite(1)/chew(2)/
    /// swallow(4)/missed(5). Replaces per-plant LegacyId switches.
    /// </summary>
    public List<StateAnimationDefinition>? StateAnimations { get; set; }

    public List<ComponentDefinition> Components { get; set; } = new();

    public ActorImplementationStatus Status { get; set; } = ActorImplementationStatus.DataOnly;

    /// <summary>Evidence pointer, e.g. ">0x524A70 PickRandomSpeed; plants.json".</summary>
    public string Evidence { get; set; } = string.Empty;

    [JsonIgnore]
    public ActorId Key => ActorId.Parse(Id);

    /// <summary>Zombie::UpdateAnimSpeed @0x52F050 (local 1.0.0.1051): eating non-special
    /// zombies use reanim rate 36.0 fps ([0x679558]); the seven special types listed at
    /// 0x52F105..0x52F158 use 20.0 fps ([0x679508]), the warm rates. While chilled,
    /// 0x52EFF0 multiplies the playing eat track by the walker's
    /// chilledEatAnimationRateFactor=0.5, so 18 or 10 fps.</summary>
    [JsonIgnore]
    public float EatAnimationRateFps =>
        LegacyIndex is 3 or 0x10 or 0x18 or 0x11 or 0xf or 0xb or 0x13 ? 20f : 36f;

    public ComponentDefinition? FindComponent(string type) =>
        FindComponentByIndex(type);

    // r128: List<T>.Find with a capturing predicate allocated a closure + delegate on every
    // call (88 B/call measured). These lookups run several times per actor per rendered
    // frame in the visual sync, so scan by index instead (identical first-match result).
    private ComponentDefinition? FindComponentByIndex(string type)
    {
        for (var i = 0; i < Components.Count; i++)
            if (string.Equals(Components[i].Type, type, StringComparison.OrdinalIgnoreCase))
                return Components[i];
        return null;
    }

    public bool HasComponent(string type) => FindComponent(type) is not null;

    [JsonIgnore]
    public float VisualRootOffsetX => VisualRootOffset?.X ?? 0f;

    [JsonIgnore]
    public float VisualRootOffsetY => VisualRootOffset?.Y ?? 0f;

    /// <summary>
    /// World x of the source DrawShadow parameter (PvzpDrawImageCenterScaledF position) for an
    /// actor whose logical state is at actorX: state + visual root + actor-local spec offset.
    /// The drawn top-left is GroundShadowWorldX + (textureWidth/2)*(1-scale) (GroundShadowLayer).
    /// r87: Zombie::DrawShadow keys its X branch on IsWalkingBackwards() (Zombie.cpp 5081-5109:
    /// mMindControlled, DIGGER RISING/STUNNED/WALKING, YETI running). Only that shadow anchor
    /// moves; sprite mirror/+90 and Y stay outside this helper. Callers pass the shared
    /// ZombieAttackRules.IsWalkingBackwards(state) result as walkingBackwards.
    /// </summary>
    public float GroundShadowWorldX(float actorX, bool walkingBackwards = false, float zombieScale = 1f)
    {
        // Original Zombie::DrawShadow 9383-9403: the static parameter above is the scale-1
        // layout; mScaleZombie adds (s*20-20) for every branch plus the type's own X slope
        // (Football forward 21*s; backwards -11*s; all other allowed types 0).
        var x = actorX + VisualRootOffsetX +
                (walkingBackwards && Shadow?.BackwardsOffsetX is { } backwards ? backwards : Shadow?.OffsetX ?? 0f);
        if (Shadow is null || !float.IsFinite(zombieScale) || MathF.Abs(zombieScale - 1f) < 1e-6f)
            return x;
        var slope = walkingBackwards && Shadow.BackwardsOffsetX.HasValue
            ? Shadow.BackwardsScaleZombieSlopeX
            : Shadow.ScaleZombieSlopeX;
        return x + (zombieScale - 1f) * (20f + slope);
    }

    /// <summary>
    /// World y of the source DrawShadow parameter for an actor whose logical state is at actorY.
    /// Zombie::DrawShadow (PvZ-Portable Zombie.cpp:9383-9384) starts from
    /// aDrawPos.mImageOffsetY + aDrawPos.mBodyY; GetDrawPos sets mBodyY=-mAltitude for the
    /// ordinary/vehicle phases (only falling/flying/pogo/bungee add mAltitude back). A Bobsled
    /// rider's sliding altitude is part of the shadow anchor, so the live altitude is subtracted
    /// here. Callers without an altitude (pure data assertions, altitude 0 actors) keep the old
    /// value.
    /// </summary>
    public float GroundShadowWorldY(float actorY, float altitude = 0f) =>
        actorY + VisualRootOffsetY + (Shadow?.OffsetY ?? 0f) - altitude;
}

/// <summary>r116 3-7: one PlantDrawHeightOffset cell override: row (-1 = any) and inclusive column range.</summary>
public sealed class PlantRowDrawOffsetRule
{
    public int Row { get; set; } = -1;
    public int FromColumn { get; set; } = 0;
    public int ToColumn { get; set; } = 99;
    public float OffsetY { get; set; }
}

public sealed class MuzzleDefinition
{
    /// <summary>"head" or "body". Head uses the head layer's overlay transform (the real animated track).</summary>
    public string Follow { get; set; } = "head";

    /// <summary>Reanim track name, e.g. idle_mouth / SnowPea_mouth / PuffShroom_head.</summary>
    public string Track { get; set; } = string.Empty;

    /// <summary>
    /// Offset applied through the track matrix (track units) by default. With
    /// <see cref="OffsetInPixels"/> it is added after the track translation in board pixels,
    /// exactly like Plant::Fire's mX + GetPeaHeadOffset().x + 24 / mY + offsetY - 33.
    /// </summary>
    public float OffsetX { get; set; }
    public float OffsetY { get; set; }

    /// <summary>
    /// Original Plant::GetPeaHeadOffset returns only mTransX/mTransY; Plant::Fire then adds
    /// raw pixel offsets (24,-33). That must not be scaled by the anim_stem track's 0.555
    /// scale, so this mode resolves the track origin and adds OffsetX/Y directly.
    /// </summary>
    public bool OffsetInPixels { get; set; }

    /// <summary>Fallback local point when no visual layer is bound (headless simulation).</summary>
    public float FallbackX { get; set; } = 40f;
    public float FallbackY { get; set; } = -5f;

    public string Evidence { get; set; } = string.Empty;
}

/// <summary>One entry of ActorDefinition.StateAnimations (generic state → body clip mapping).</summary>
public sealed class StateAnimationDefinition
{
    public int State { get; set; }
    public string Animation { get; set; } = string.Empty;
    public bool Loop { get; set; } = true;
    /// <summary>Playback rate in fps; 0 = use the reanim definition fps (speed 1.0).</summary>
    public float RateFps { get; set; }
    /// <summary>Optional randomized entry rate (RandRangeFloat(rateMinFps, rateMaxFps)), rolled once per entry.</summary>
    public float RateMinFps { get; set; }
    public float RateMaxFps { get; set; }
    /// <summary>Legacy rate-0 hold flag (no longer set for Scaredy's anim_scaredidle since r92:
    /// the original PlayBodyReanim(..., 0.0f) keeps the previous 10fps rate because it only
    /// assigns mAnimRate when theAnimRate &gt; 0; the clip loops REANIM_LOOP over 11 frames).</summary>
    public bool Freeze { get; set; }
    /// <summary>r92: Reanimation::StartBlend ticks for entering this state clip. Original
    /// Plant::PlayBodyReanim(..., theBlendTime, ...) always calls StartBlend(theBlendTime)
    /// before SetFramesForLayer (Scaredy 10 for anim_scared/anim_scaredidle/anim_grow;
    /// PlayIdleAnim uses 20 for anim_idle). Applied only on a real state-clip switch
    /// when wasActive; 0 = historical no-blend for other plants.</summary>
    public int BlendTicks { get; set; }
    /// <summary>r92: original PlayBodyReanim(..., theBlendTime, ...) StartBlend before switching to this
    /// state's clip (Grave Buster LANDING→EATING: PlayBodyReanim("anim_idle", LOOP, 10, 12.0f)).
    /// Kept separately because Grave Buster's first transition into state 1 applies it
    /// unconditionally, whereas mushroom blendTicks only applies after a previous state.
    /// 0 = no blend (other state entries keep their existing hard switch).</summary>
    public int EnterBlendTicks { get; set; }
    /// <summary>v1.0.10: original Reanimation::SetShakeOverride(track, amount) calls made when this
    /// state clip starts (GOTY Plant.cpp 1598-1600: DoomShroom_head1 1.0, head2 2.0, head3 2.0).
    /// The source sets the override on the live body Reanimation; Reanimation::Update then draws
    /// two RandRangeFloat(-amount, amount) values per overridden track per 100 Hz tick (track order)
    /// and DrawTrack translates that track by the rolled (x,y). Empty = no shake override.</summary>
    public List<ReanimShakeOverrideDefinition>? ShakeOverrides { get; set; }
}

/// <summary>One original Reanimation::SetShakeOverride entry: track name + amplitude in pixels.</summary>
public sealed class ReanimShakeOverrideDefinition
{
    public string Track { get; set; } = string.Empty;
    public float Amount { get; set; }
}

/// <summary>
/// Data-driven visual root offset. Rendered visuals (body/head/companion Sprite, ground-layer
/// shadow, charred corpse, limb particles) resolve from State.X/Y + this offset; the logical
/// State.X/Y stays raw mPos and every hit rectangle stays relative to raw mPos. Source:
/// Zombie::UpdateReanim (FUN_0052C310 / GetDrawPos FUN_0052D9E0) body reanim overlay world
/// origin = (mPosX+15, mPosY-8) at scale 1, altitude 0.
/// </summary>
public sealed class VisualRootOffsetDefinition
{
    public float X { get; set; }
    public float Y { get; set; }
    public string Evidence { get; set; } = string.Empty;
}

/// <summary>
/// Source shadow contract. OffsetX/Y is the parameter passed to the source DrawShadow
/// draw helper relative to the actor root (plants: original mY=rowY; zombies: logical mPos).
/// Plant::DrawShadow passes (mX+offsetX, mY+PlantDrawHeightOffset+offsetY) before the body
/// (generic -3,+51; Chomper -21,+57; Puff -3,+47 incl. +5 height offset; Fume -3,+47;
/// Sun-shroom -3,+42; Scaredy -9,+41 incl. -14; Grave Buster has no shadow). At scale 1
/// the source helper draws with the parameter as TOP-LEFT. For any other scale it is
/// PvzpDrawImageCelCenterScaledF/PvzpDrawImageCenterScaledF: centre stays at parameter+cel/2
/// (43,18 for the 86x36 plant shadow), top-left = parameter + cel/2*(1-scale). Actor shadow
/// (ActorSprite/ActorShadow) and zombie ground shadows (GroundShadowLayer) both implement it.
/// Zombie actor-local offsets are relative to the reanim overlay origin (visualRootOffset).
/// </summary>
public sealed class ShadowDefinition
{
    /// <summary>
    /// "actor" draws inside the actor sprite (plants, before the body); "ground" is
    /// collected by the scene's ground-shadow layer (zombies/projectiles) so it stays
    /// below every actor, matching RENDER_LAYER_GROUND+3.
    /// </summary>
    public string Layer { get; set; } = "actor";

    /// <summary>Image relative to the asset root (images/ prefix added when missing).</summary>
    public string Texture { get; set; } = "plantshadow.png";

    /// <summary>
    /// IMAGE_PLANTSHADOW2 selected when the board's StageIsNight is true. Original
    /// Plant::DrawShadow sets aShadowType=1 on mBoard->StageIsNight() and draws
    /// this sibling of plantshadow.png at the same anchor/scale; Zombie::DrawShadow
    /// and LawnMower::DrawShadow use the same day/night pair. Empty falls back to Texture.
    /// </summary>
    public string NightTexture { get; set; } = "plantshadow2.png";

    /// <summary>
    /// Source DrawShadow draw-helper parameter in actor-root pixels: plants (mX+offsetX,
    /// rowY+PlantDrawHeightOffset+offsetY) (e.g. Puff (-3,47) = source (-3,42)+height +5;
    /// generic (-3,51); Chomper (-21,57)); zombies (aShadowOffsetX,aShadowOffsetY+92)
    /// relative to the body overlay origin. At scale 1 this is also the drawn top-left;
    /// for other scales the cel centre is fixed at this point + (43,18).
    /// </summary>
    public float OffsetX { get; set; }
    public float OffsetY { get; set; }
    /// <summary>r87 optional actor-local X offset from Zombie::DrawShadow's backwards branch
    /// (Zombie.cpp IsWalkingBackwards/DrawShadow): world X = actor.X + VisualRootOffsetX +
    /// BackwardsOffsetX when MindControlled. Null keeps the normal OffsetX for every actor.</summary>
    public float? BackwardsOffsetX { get; set; }

    public float ScaleX { get; set; } = 1f;
    public float ScaleY { get; set; } = 1f;

    /// <summary>Zombie::DrawShadow 的 mScaleZombie 在 X 偏移里的斜率（原版 Football 前进分支
    /// aShadowOffsetX += 20 + 21*mScaleZombie → 21；其余默认 0）。运行期 scale s 时世界 X =
    /// 静态 X + (s - 1) * (20 + slope)。</summary>
    public float ScaleZombieSlopeX { get; set; }

    /// <summary>同上，IsWalkingBackwards()/mMindControlled 分支（Football: -11*mScaleZombie）。</summary>
    public float BackwardsScaleZombieSlopeX { get; set; }

    /// <summary>
    /// Optional state -> uniform shadow scale. The original Sun-shroom branch changes
    /// only DrawShadow's aScale with the plant state (small .5, growing .5+.5*mAnimTime,
    /// big 1) while keeping its anchor and texture. A state without an entry keeps 1.
    /// </summary>
    public List<ShadowStageScaleDefinition> StageScales { get; set; } = new();

    /// <summary>Relative z. Plants draw the shadow before the body (0); zombies sit below the plant layer (-2).</summary>
    public int ZIndex { get; set; }

    public string Evidence { get; set; } = string.Empty;

    /// <summary>Select the IMAGE_PLANTSHADOW / IMAGE_PLANTSHADOW2 source by board state.</summary>
    public string TextureNameFor(bool stageIsNight) =>
        stageIsNight && !string.IsNullOrWhiteSpace(NightTexture) ? NightTexture : Texture;

    /// <summary>Uniform stage multiplier applied on top of ScaleX/ScaleY.</summary>
    public float ScaleFactorFor(int state, float sourceAnimationTime = 0f)
    {
        if (StageScales is { Count: > 0 })
        {
            foreach (var stage in StageScales)
            {
                if (stage.State == state)
                    return stage.FactorAt(sourceAnimationTime);
            }
        }
        return 1f;
    }
}

/// <summary>
/// One DrawShadow stage-scale row. Static stages use Scale; animated stages
/// interpolate ScaleStart -> ScaleEnd with the body reanim's normalized mAnimTime
/// (GOTY Plant::DrawShadow SEED_SUNSHROOM). Values are multipliers, not pixels.
/// </summary>
public sealed class ShadowStageScaleDefinition
{
    public int State { get; set; }
    public float Scale { get; set; } = 1f;
    public float ScaleStart { get; set; } = 1f;
    public float ScaleEnd { get; set; } = 1f;
    public bool AnimateWithBody { get; set; }

    public float FactorAt(float sourceAnimationTime)
    {
        if (!AnimateWithBody)
            return Scale;
        var t = Math.Clamp(sourceAnimationTime, 0f, 1f);
        return ScaleStart + (ScaleEnd - ScaleStart) * t;
    }
}

public sealed class ReanimVisualDefinition
{
    public string Body { get; set; } = string.Empty;
    /// <summary>R152: preserve nested cards/reanim evidence text for audit/tests (non-functional).</summary>
    public string Evidence { get; set; } = string.Empty;

    /// <summary>Empty means the head layer uses the same definition as the body.</summary>
    public string Head { get; set; } = string.Empty;

    public string BodyIdle { get; set; } = "anim_idle";
    public string HeadIdle { get; set; } = "anim_head_idle";
    public string Shoot { get; set; } = "anim_shooting";
    public string Walk { get; set; } = "anim_walk";
    public string Eat { get; set; } = "anim_eat";
    public string Death { get; set; } = "anim_death";
    /// <summary>Frame count of the default eat clip (source anim_eat). Needed by the
    /// fixed-100Hz chew clock: mAnimTime += mAnimRate * 0.01 / frameCount, timed events
    /// at normalized 0.14 and 0.68. 0 = unknown bundle clip; caller falls back to old seek.</summary>
    public int EatFrameCount { get; set; }

    /// <summary>ReanimatorCache::MakeCachedPlantFrame sampling time (original Reanimation::mAnimTime).
    /// 0 = first frame of the idle clip. REANIM_SUNFLOWER uses 0.15 (ReanimationLawn.cpp L98-101)
    /// so its cached card/cursor frame is the idle pose at 15% instead of frame 0.</summary>
    public float CacheAnimTime { get; set; }

    public float ScaleX { get; set; } = 1f;
    public float ScaleY { get; set; } = 1f;
    public float OffsetX { get; set; }
    public float OffsetY { get; set; }

    /// <summary>Zombie::UpdateReanim 5328-5331: ZOMBIE_FOOTBALL 且 mScaleZombie&lt;1 时
    /// anOffsetY += 20 - 20*mScaleZombie；运行期 scale s 时视觉根 Y 多 +(1-s)*该值（Football 20）。</summary>
    public float ZombieScaleOffsetY { get; set; }

    public List<string> HiddenTracks { get; set; } = new();
    public List<string> VisibleTracks { get; set; } = new();

    /// <summary>
    /// r120 original pool ducky-tube appearance. Zombie.cpp SetupReanimLayers hides
    /// Zombie_duckytube at load; LoadPlainZombieReanim shows that prefix (and sets up the
    /// whitewater track instances through SetupWaterTrack) when the zombie was initialized on
    /// a pool row and the call is not the cutscene/preview wave, or for the DUCKY_TUBE almanac
    /// type. This is a track-prefix show on the SAME zombie: type, health, armor, speed and
    /// the RNG stream never change. Source: PvZ-Portable Zombie.cpp:932-971, 1014-1037,
    /// 10690-10697 (local d8be0dc / upstream main).
    /// </summary>
    public PoolWaterAppearanceDefinition? PoolWaterAppearance { get; set; }

    /// <summary>
    /// r123 Original pool-rise seaweed decoration (Zombie::RiseFromGrave pool branch
    /// 8204-8249, PvZ-Portable). Only the pool-rise entry point consumes it; the decoration
    /// is not a new zombie type and does not alter stats, speed or RNG. Track names and
    /// pixel offsets are the source literals, stored per zombie definition like every other
    /// appearance table (the source picks them by ZombieType: cone -> anim_cone, pail ->
    /// anim_bucket, otherwise anim_head1; plus outer arm upper and ducky tube for all).
    /// </summary>
    public PoolRiseAppearanceDefinition? PoolRiseAppearance { get; set; }

    /// <summary>
    /// r122 Zombie::SetupWaterTrack calls made unconditionally in ZombieInitialize:
    /// DOLPHIN_RIDER lines 412-413 (zombie_dolphinrider_whitewater, zombie_dolphinrider_dolphininwater)
    /// and SNORKEL lines 493-494 (Zombie_snorkle_whitewater, Zombie_snorkle_whitewater2). Each
    /// track gets mIgnoreExtraAdditiveColor / mIgnoreColorOverride / mIgnoreClipRect = true
    /// (SetupWaterTrack 10690-10697). Without the clip exemption the waterline shader erases the
    /// wake while swimming/riding; without the colour/additive ignores chill tints the white water.
    /// ReanimReenableClipping clears only the clip flag (TangleKelp drag); the other two persist.
    /// </summary>
    public List<string> WaterTracks { get; set; } = new();

    /// <summary>Newspaper-only: hide/show Zombie_paper_paper and switch to the no-paper set.</summary>
    public string? PaperTrack { get; set; }
    public string? PaperGasp { get; set; }
    public string? PaperWalkNoPaper { get; set; }
    public string? PaperEatNoPaper { get; set; }
    /// <summary>Newspaper MAD: head track swapped to the madhead image once the gasp clip completes.</summary>
    public string? PaperMadHeadTrack { get; set; }
    public string? PaperMadHeadImageSymbol { get; set; }
    public string? PaperMadHeadImageFile { get; set; }

    public CompanionVisualDefinition? Companion { get; set; }

    /// <summary>
    /// r116 3-3: extra reanimation layers attached to body tracks (Threepeater: three independent
    /// copies of the same ThreePeater reanim, each playing anim_head_idleN / anim_shootingN,
    /// attached to the body anim_headN track — Plant.cpp:261-288, LaunchThreepeater 821-857).
    /// Idle and shoot clips live inside the same reanim definition, so the layer needs no second
    /// reanim file. RowOffset is the source row displacement this head serves: head1 fires
    /// rowBelow (+1), head2 mRow (0), head3 rowAbove (-1) (LaunchThreepeater/Fire 4725-4738).
    /// </summary>
    public List<ReanimHeadLayerDefinition> AttachmentLayers { get; set; } = new();
}

/// <summary>
/// r120 data contract for the original pool ducky-tube overlay (plain Zombie reanim only).
/// Source Zombie::LoadPlainZombieReanim 1028-1036: the row check is on the zombie's
/// initialization row (mPlantRow[mRow] == PLANTROW_POOL), not on mInPool or X; the source
/// never hides the track again when a zombie leaves the pool. Preview/cutscene spawns are
/// excluded by mFromWave != ZOMBIE_WAVE_CUTSCENE (PvZ-Portable PR #19).
/// SetupWaterTrack 10690-10697 makes whitewater tracks ignore color override, extra additive
/// and clip rect. The clip ignores are observable: at the -40 in-pool depth the waterline is
/// local 88 and cuts whitewater (y 80..95), the ducky ring bottom and outerarm_hand unless
/// exempt; the tint/additive ignores are visible on chilled zombies.
/// </summary>
public sealed class PoolWaterAppearanceDefinition
{
    /// <summary>
    /// Zombie::LoadPlainZombieReanim 1028-1036 (PvZ-Portable d8be0dc) test:
    /// (mBoard &amp;&amp; mPlantRow[mRow] == PLANTROW_POOL &amp;&amp; mFromWave != ZOMBIE_WAVE_CUTSCENE)
    /// || mZombieType == ZOMBIE_DUCKY_TUBE. The second arm is the DUCKY_TUBE type itself:
    /// it shows the same Zombie reanim's ducky/whitewater prefixes unconditionally, including
    /// the cutscene/street preview (mFromWave -2) and independent of the row. Default false
    /// keeps the r120 row/preview gate for every ordinary zombie. This changes only which
    /// tracks of the same reanimation draw; type/health/armor/speed/behaviour are untouched
    /// (Z_11 stays dataOnly: no gameplay capability is claimed here).
    /// </summary>
    public bool AlwaysActive { get; set; }
    /// <summary>ReanimShowPrefix(x, RENDER_GROUP_NORMAL): Zombie_duckytube + Zombie_whitewater (covers 1 and 2).</summary>
    public List<string> ShowTrackPrefixes { get; set; } = new();
    /// <summary>SetupWaterTrack: mIgnoreColorOverride = true (whitewater stays white under chill/charm).</summary>
    public List<string> IgnoreColorOverrideTracks { get; set; } = new();
    /// <summary>SetupWaterTrack: mIgnoreExtraAdditiveColor = true (no blue/grey additive copy).</summary>
    public List<string> IgnoreExtraAdditiveTracks { get; set; } = new();
    /// <summary>ReanimIgnoreClipRect(name, true): the waterline clip shader must not cut these tracks</summary>
    public List<string> IgnoreClipRectTracks { get; set; } = new();
    /// <summary>Zombie::RiseFromGrave clears the clip ignore for these tracks while rising; UpdateZombieRiseFromGrave sets it back.</summary>
    public List<string> RiseClippedTracks { get; set; } = new();
    /// <summary>Zombie::PlayDeathAnim 9019-9023 clears the clip ignore for these before anim_waterdeath</summary>
    public List<string> WaterDeathClippedTracks { get; set; } = new();
    /// <summary>
    /// r128 USER-REQUESTED DEVIATION from the original reanim data. Original Zombie.json has
    /// Zombie_duckytube f=-1 on every frame of anim_death (178..216) and anim_death2
    /// (217..249), and PvZ-Portable has no code re-showing it in PlayDeathAnim: the original
    /// game drops the ring during land death. Per the user's explicit complaint ("陆地死亡动画
    /// 里的游泳圈不见了") a pool-activated plain zombie keeps the ring through those two death
    /// clips. Only this block opts in; land-spawned/未激活/preview zombies never set it.
    /// </summary>
    public LandDeathKeepDefinition? LandDeathKeep { get; set; }
    public string Evidence { get; set; } = string.Empty;
}

/// <summary>
/// r128 data contract for keeping the already-shown ducky tube on the land death clips.
/// This is intentionally NOT claimed to be original behaviour: the original ducky track has
/// no visible cels in anim_death/anim_death2. The track keeps its reference pose (the last
/// visible rest frame before death) and is rigidly carried by the live death trajectory of
/// the anchor body track:  ring = Body(frame) * inverse(Body(referenceFrame)) * Ducky(referenceFrame).
/// The same ReanimPlayer/Sprite draws it, so death start-blend, whole-sprite corpse alpha, chill
/// tint/additive and the layer order remain exactly those of the body.
/// </summary>
public sealed class LandDeathKeepDefinition
{
    public bool Enabled { get; set; }
    /// <summary>Track re-shown when its own death frames have f&lt;0 / no image (Zombie_duckytube).</summary>
    public string Track { get; set; } = "Zombie_duckytube";
    /// <summary>Track whose live death transform carries the ring (Zombie_body).</summary>
    public string AnchorTrack { get; set; } = "Zombie_body";
    /// <summary>Rest frame whose track+anchor transforms define the rigid attach offset (177 = anim_eat last frame).</summary>
    public int ReferenceFrame { get; set; } = 177;
    /// <summary>Only these land-death clips get the kept ring; anim_waterdeath never does.</summary>
    public List<string> Clips { get; set; } = new();
    public string Evidence { get; set; } = string.Empty;
}

/// <summary>
/// r123 data contract for the original pool-rise seaweed particles (Zombie::RiseFromGrave pool
/// branch, PvZ-Portable Zombie.cpp:8204-8249). PARTICLE_ZOMBIE_SEAWEED is the original particle
/// system particles/Zombie_seaweed.xml (decoded in particles.json as zombie_seaweed); it is NOT
/// a reanimation file and does not add a zombie type. Three systems per riser:
///  1) anim_cone(37,20) for cone / anim_bucket(37,20) for pail / anim_head1(30,20) otherwise,
///  2) Zombie_outerarm_upper(5,5),
///  3) Zombie_duckytube(77,20).
/// Each AddPvzpParticle(0,0,0) is followed by OverrideParticleScale(mScaleZombie). The systems
/// are attached in that order and follow their host tracks for the rest of the reanim life;
/// there is no per-phase show/hide. HideTracks (render group hidden, e.g. DropHead for
/// anim_head*, DropHelm for anim_cone/anim_bucket) is the only thing that stops the inline draw.
/// </summary>
public sealed class PoolRiseAppearanceDefinition
{
    /// <summary>ParticleCatalog system name (source PARTICLE_ZOMBIE_SEAWEED).</summary>
    public string Particle { get; set; } = string.Empty;
    /// <summary>Zombie::OverrideParticleScale -> PvzpParticleSystem::OverrideScale(nullptr, mScaleZombie).</summary>
    public float ParticleScale { get; set; } = 1f;
    public List<PoolRiseAttachmentDefinition> Attachments { get; set; } = new();
    public string Evidence { get; set; } = string.Empty;
}

/// <summary>r123 one source AttachParticleToTrack(trackName, particle, posX, posY) call.</summary>
public sealed class PoolRiseAttachmentDefinition
{
    public string Track { get; set; } = string.Empty;
    /// <summary>Track-space X passed to AttachParticleToTrack (before the track matrix).</summary>
    public float X { get; set; }
    /// <summary>Track-space Y passed to AttachParticleToTrack.</summary>
    public float Y { get; set; }
}

/// <summary>r116 3-3: one attached plant layer (Threepeater head). All names come from data.</summary>
public sealed class ReanimHeadLayerDefinition
{
    /// <summary>Body track the layer attaches to: anim_head1 / anim_head2 / anim_head3.</summary>
    public string AttachTrack { get; set; } = string.Empty;
    public string IdleAnimation { get; set; } = string.Empty;
    public string ShootAnimation { get; set; } = string.Empty;
    public string BlinkAnimation { get; set; } = string.Empty;
    public string FaceTrack { get; set; } = string.Empty;
    /// <summary>r135: reanim track whose cel centre is this attached head's mouth (ThreePeater_mouth1/2/3).
    /// The port-only edge-lane compensation pea spawns from the corresponding head's live mouth point
    /// (track centre in the head player's current shoot pose + body attach overlay). Optional: empty
    /// keeps the generic rowSpan fallback / non-presentation hosts on the original mX+45,mY+10 origin.</summary>
    public string MouthTrack { get; set; } = string.Empty;
    /// <summary>Row this head fires at relative to the plant row: +1 below, 0 same, -1 above.</summary>
    public int RowOffset { get; set; }
}

/// <summary>
/// Extra reanimation attached to a body track (Zombie_flaghand + Zombie_FlagPole for
/// FLAG_ZOMBIE). Evidence: Zombie::ZombieInitialize GOTY Zombie.cpp:584-600,
/// Zombie::SetupReanimLayers:961-966, Zombie::DropFlag:3372-3388,
/// Zombie::SetupReanimForLostArm:3793-3804, Zombie::MowDown:8627-8630.
/// </summary>
public sealed class CompanionVisualDefinition
{
    public string Reanim { get; set; } = string.Empty;
    public string Animation { get; set; } = string.Empty;

    /// <summary>Original PlayReanim rate (Zombie_flag 15 fps). 0 = definition fps.</summary>
    public float RateFps { get; set; }

    public string AttachTrack { get; set; } = string.Empty;

    /// <summary>
    /// Original body reanim mFrameBasePose. FLAG_ZOMBIE sets 0 explicitly, so the
    /// attachment delta is current track matrix * inverse(track matrix at global frame 0),
    /// independent of the playing clip (anim_walk2 starts at frame 91). -1 keeps the
    /// legacy behavior (current animation's start frame).
    /// </summary>
    public int AttachBaseFrame { get; set; } = -1;

    public bool Behind { get; set; } = true;

    /// <summary>
    /// DropArm artwork swap: FLAG_ZOMBIE keeps the attached flag waving after arm loss,
    /// but SetupReanimForLostArm→SetImageOverride("Zombie_flag", IMAGE_REANIM_ZOMBIE_FLAG3)
    /// changes the brain flag to its torn/dropped-art cel.
    /// </summary>
    public CompanionImageSwapDefinition? ArmDropImage { get; set; }

    /// <summary>DropFlag contract: also triggered by DropHead and at the start of MowDown.</summary>
    public CompanionDropDefinition? Drop { get; set; }
}

public sealed class CompanionImageSwapDefinition
{
    public string Track { get; set; } = string.Empty;
    public string ImageSymbol { get; set; } = string.Empty;
    /// <summary>Image path relative to the asset root (reanim/Zombie_flag3.png).</summary>
    public string ImageFile { get; set; } = string.Empty;
}

public sealed class CompanionDropDefinition
{
    /// <summary>ReanimShowTrack(..., HIDDEN): Zombie_flaghand, Zombie_innerarm_screendoor.</summary>
    public List<string> HideTracks { get; set; } = new();

    /// <summary>ReanimShowPrefix(..., NORMAL): anim_innerarm (anim_innerarm1..3).</summary>
    public List<string> ShowTrackPrefixes { get; set; } = new();

    /// <summary>AddPvzpParticle(aFlagPosX + OffsetX, aFlagPosY + OffsetY): +6,-45 from flaghand centre.</summary>
    public float OffsetX { get; set; }
    public float OffsetY { get; set; }

    public LimbParticleDefinition? Particle { get; set; }
}

public sealed class AttachmentDefinition
{
    /// <summary>"head" for two-layer plants.</summary>
    public string Target { get; set; } = "head";

    /// <summary>Body track that carries the head, e.g. anim_stem (original GetPeaHeadOffset).</summary>
    public string Track { get; set; } = "anim_stem";

    public string Evidence { get; set; } = string.Empty;
}

public sealed class AppearanceDefinition
{
    /// <summary>Only 0 or 0.2 are accepted: original Board::AddZombieInRow uses !Rand(5).</summary>
    public float VariantChance { get; set; }

    /// <summary>Tracks revealed by the variant roll. The only original variant is anim_tongue.</summary>
    public List<string> VariantTracks { get; set; } = new();

    /// <summary>Tracks that can never be shown (mustache cheat is out of scope).</summary>
    public List<string> ForcedHiddenTracks { get; set; } = new();

    public string Evidence { get; set; } = string.Empty;
}

/// <summary>
/// Original generic armor-stage appearance (Zombie::GetHelmDamageIndex / GetShieldDamageIndex,
/// TakeHelmDamage / TakeShieldDamage, DropHelm / DropShield). Each layer is optional so an
/// actor only opts into the behavior it declares in actors.json; no actor or level id is used.
/// Evidence: work/pvz_research/rebuild/r24-assets-evidence/ref/Zombie.cpp:5804-5864,7624-7807.
/// </summary>
public sealed class ArmorAppearanceDefinition
{
    /// <summary>mHelmHealth / mHelmMaxHealth layer (GetHelmDamageIndex, TakeHelmDamage, DropHelm).</summary>
    public ArmorLayerAppearanceDefinition? Helmet { get; set; }

    /// <summary>mShieldHealth / mShieldMaxHealth layer (GetShieldDamageIndex, TakeShieldDamage).</summary>
    public ArmorLayerAppearanceDefinition? Shield { get; set; }

    public string Evidence { get; set; } = string.Empty;
}

public sealed class ArmorLayerAppearanceDefinition
{
    /// <summary>Reanim body track whose image is swapped by the damage stages (e.g. anim_cone).</summary>
    public string Track { get; set; } = string.Empty;

    /// <summary>
    /// Damage-index stages in original GetHelmDamageIndex units: 1 at &lt; 2/3 max, 2 at
    /// &lt; 1/3 max, 0 at full armor. The thresholds are stored on each stage as rational
    /// "health below numerator/denominator of max" using the original integer division.
    /// </summary>
    public List<ArmorStageAppearanceDefinition> Stages { get; set; } = new();

    /// <summary>Applied once when the layer reaches zero health (original DropHelm/DropShield).</summary>
    public ArmorDepletedDefinition? Depleted { get; set; }

    /// <summary>
    /// Original RENDER_GROUP_SHIELD track names (Zombie::AttachShield: anim_screendoor for DOOR,
    /// Zombie_paper_paper for NEWSPAPER, Zombie_ladder_1 for LADDER). These tracks are drawn
    /// after the base group; a shield hit temporarily overrides their tint/additive and offsets
    /// them by the 12-tick recoil. Empty = ordinary base-group drawing.
    /// </summary>
    public List<string> ShieldGroupTracks { get; set; } = new();

    /// <summary>
    /// Original RENDER_GROUP_OVER_SHIELD tracks (Zombie_outerarm_screendoor, Zombie_paper_hands).
    /// Drawn after the shield group using the BODY tint/additive so a shield flash never greys
    /// them and the recoil never moves them.
    /// </summary>
    public List<string> OverShieldGroupTracks { get; set; } = new();

    /// <summary>
    /// Door-arm pose switching (Zombie::ShowDoorArms / SetupDoorArms): while the shield is
    /// attached and the zombie is not eating, the door arm tracks are shown and the normal
    /// arms hidden; StartEating calls ShowDoorArms(false) for DOOR shields, which restores
    /// anim_innerarm*/Zombie_outerarm_* and hides the screendoor arm tracks. The shield board
    /// track itself stays in ShieldGroupTracks.
    /// </summary>
    public ShieldArmPoseDefinition? ArmPose { get; set; }

    public string Evidence { get; set; } = string.Empty;

    /// <summary>
    /// 0 = pristine, 1 = damaged, 2 = heavily damaged. Matches the original comparisons
    /// mHelmHealth &lt; mHelmMaxHealth * 2 / 3 and &lt; mHelmMaxHealth / 3; zero is the
    /// depleted transition, not a visual stage.
    /// </summary>
    public int DamageIndexFor(int health, int maxHealth)
    {
        if (health <= 0 || maxHealth <= 0)
            return 0;
        var index = 0;
        foreach (var stage in Stages)
        {
            if (stage.DamageIndex > index && stage.Matches(health, maxHealth))
                index = stage.DamageIndex;
        }
        return index;
    }

    public ArmorStageAppearanceDefinition? FindStage(int damageIndex)
    {
        foreach (var stage in Stages)
        {
            if (stage.DamageIndex == damageIndex)
                return stage;
        }
        return null;
    }
}

public sealed class ArmorStageAppearanceDefinition
{
    /// <summary>Original getter result: 1 (below 2/3) or 2 (below 1/3).</summary>
    public int DamageIndex { get; set; }

    /// <summary>health &lt; (maxHealth * numerator) / denominator, with integer division.</summary>
    public int HealthBelowNumerator { get; set; }
    public int HealthBelowDenominator { get; set; } = 1;

    /// <summary>Reanim image symbol passed to SetImageOverride on the layer track.</summary>
    public string ImageSymbol { get; set; } = string.Empty;

    /// <summary>
    /// Optional image file relative to the reanim asset root. Required when the symbol is
    /// absent from the stock reanim images map (e.g. cone2/cone3); registered with
    /// ReanimAssetLibrary.RegisterImageAlias before the override is applied.
    /// </summary>
    public string ImageFile { get; set; } = string.Empty;

    public bool Matches(int health, int maxHealth) =>
        maxHealth > 0 && health > 0 && HealthBelowDenominator > 0 &&
        health < ((long)maxHealth * HealthBelowNumerator) / HealthBelowDenominator;
}

/// <summary>
/// Generic door-arm track sets for ArmorLayerAppearanceDefinition.ArmPose. Hold/eat are the
/// two ShowDoorArms(bool) states; MissingArmHidePrefixes mirrors the !mHasArm tail that
/// hides Zombie_outerarm_lower/hand after either pose is applied.
/// </summary>
public sealed class ShieldArmPoseDefinition
{
    public List<string> NormalArmPrefixes { get; set; } = new();
    public List<string> DoorArmPrefixes { get; set; } = new();
    public List<string> MissingArmHidePrefixes { get; set; } = new();
    public string Evidence { get; set; } = string.Empty;
}

/// <summary>
/// Original DropHelm/DropShield visual side effects: hide the armor prefix for good,
/// restore the hair tracks under it, then spawn the armor particle at the armor track's
/// GetTrackPosition centre (mRenderOrder + 1).
/// </summary>
public sealed class ArmorDepletedDefinition
{
    public List<string> HideTracks { get; set; } = new();
    public List<string> HideTrackPrefixes { get; set; } = new();
    public List<string> ShowTrackPrefixes { get; set; } = new();

    /// <summary>Track whose centre is the particle origin; empty falls back to the layer track.</summary>
    public string ParticleTrack { get; set; } = string.Empty;
    /// <summary>R107: optional fixed actor-root-relative particle origin (source mPos + offset).
    /// LADDER DropShield uses (31,80) rather than a moving track centre; when set these win.</summary>
    public float? ParticleActorOffsetX { get; set; }
    public float? ParticleActorOffsetY { get; set; }

    /// <summary>Particle contract (same fields as limb drops; e.g. ZombieTrafficCone).</summary>
    public LimbParticleDefinition? Particle { get; set; }

    public string Evidence { get; set; } = string.Empty;
}

/// <summary>
/// Original critical body-damage state. Evidence: Zombie::UpdateDamageStates @0x52A470,
/// Zombie::DropArm @0x529EF0, Zombie::DropHead @0x529A30 (EN 1.0.0.1051).
/// </summary>
public sealed class DamageStateDefinition
{
    /// <summary>mBodyHealth &lt; ArmNumerator/ArmDenominator * max, and health &gt; 0.</summary>
    public int ArmNumerator { get; set; } = 2;
    public int ArmDenominator { get; set; } = 3;

    /// <summary>mBodyHealth &lt; HeadNumerator/HeadDenominator * max (0 included).</summary>
    public int HeadNumerator { get; set; } = 1;
    public int HeadDenominator { get; set; } = 3;

    /// <summary>Track used for the arm particle origin (original "Zombie_outerarm_lower").</summary>
    public string ArmTrack { get; set; } = "Zombie_outerarm_lower";
    public List<string> ArmHideTracks { get; set; } = new();

    /// <summary>Original SetImageOverride("Zombie_outerarm_upper", IMAGE_..._UPPER2).</summary>
    public string ArmUpperTrack { get; set; } = string.Empty;
    public string ArmUpperImage { get; set; } = string.Empty;
    /// <summary>Optional image file for ArmUpperImage when that symbol is absent from the
    /// stock reanim images map (football leftarm_upper2). Registered before SetImageOverride.</summary>
    public string ArmUpperImageFile { get; set; } = string.Empty;

    /// <summary>Track used for the head particle origin (original "anim_head1").</summary>
    public string HeadTrack { get; set; } = "anim_head1";
    public List<string> HeadHidePrefixes { get; set; } = new();

    /// <summary>Original FOLEY_LIMBS_POP; the project cue maps to limbs_pop.ogg.</summary>
    public string SoundCue { get; set; } = "zombie_died";

    public LimbParticleDefinition? HeadParticle { get; set; }
    public LimbParticleDefinition? ArmParticle { get; set; }

    /// <summary>
    /// Additional emitters of the original head drop particle system. PARTICLE_ZOMBIE_HEAD
    /// and PARTICLE_ZOMBIE_NEWSPAPER_HEAD both start with the ZombieHead emitter; the
    /// newspaper effect (particles/ZombieNewspaperHead.xml.compiled) starts a second
    /// glasses emitter at the same anim_head1 origin. Absent/empty keeps the single emitter.
    /// </summary>
    public List<LimbParticleDefinition> HeadParticleExtras { get; set; } = new();
    /// <summary>Zombie::SetupReanimForLostArm type branches may set several image overrides
    /// (POGO: outerarm_upper, pogo_stickhands, pogo_stick, pogo_stick2). Applied in list order
    /// right after the optional single ArmUpperTrack override. ImageFile is registered as a
    /// body-definition alias first when the stock images map lacks the symbol.</summary>
    public List<ArmImageOverrideDefinition> ArmExtraImageOverrides { get; set; } = new();

    public string Evidence { get; set; } = string.Empty;
}

/// <summary>One SetImageOverride(track, image) entry of a zombie arm-drop presentation.</summary>
public sealed class ArmImageOverrideDefinition
{
    public string Track { get; set; } = string.Empty;
    public string ImageSymbol { get; set; } = string.Empty;
    public string ImageFile { get; set; } = string.Empty;
}

/// <summary>
/// Exact particle contract for PARTICLE_ZOMBIE_HEAD / PARTICLE_ZOMBIE_ARM
/// (particles/ZombieHead.xml.compiled and ZombieArm.xml.compiled). The original
/// particle update runs at the board's 100 Hz tick: fields, then position += velocity,
/// then spin; see PvzpParticle.cpp UpdateParticle (GOTY cross-check).
/// </summary>
public sealed class LimbParticleDefinition
{
    public string Image { get; set; } = string.Empty;
    /// <summary>Emitter lifetime in 100 Hz ticks (systemDuration).</summary>
    public int DurationTicks { get; set; } = 180;

    /// <summary>
    /// Original ParticleDuration track used to normalize particle-time tracks
    /// (t = age / (particleDuration - 1)). 0 = same as DurationTicks. ZombieFlag has
    /// ParticleDuration=100 while its single-particle emitter dies at systemDuration=50.
    /// </summary>
    public int ParticleDurationTicks { get; set; }

    /// <summary>FIELD_ACCELERATION y * 0.01 per tick (17 -&gt; 0.17 px/tick^2).</summary>
    public float GravityPerTick { get; set; } = 0.17f;

    /// <summary>FIELD_GROUND_CONSTRAINT y: ground = spawnY + this.</summary>
    public float GroundOffsetY { get; set; } = 90f;
    /// <summary>False when the source emitter has no FIELD_GROUND_CONSTRAINT (e.g. ZombieNewspaper).</summary>
    public bool GroundConstraint { get; set; } = true;

    /// <summary>
    /// FIELD_VELOCITY (particleFields fieldType 5): per-tick direct position drift 0.01*x/y.
    /// Unlike FIELD_ACCELERATION this is added to position, not velocity, and is not affected
    /// by ground reflection. EN 1.0.0.1051 ZombieFlag has fieldType 5 x=100 -> +1.0 px/tick;
    /// all other current limb particles default 0.
    /// </summary>
    public float DriftPerTickX { get; set; }
    public float DriftPerTickY { get; set; }

    /// <summary>launchSpeed * 0.01 (330 -&gt; 3.3 px/tick).</summary>
    public float LaunchSpeed { get; set; } = 3.3f;
    public float LaunchAngleMin { get; set; } = 150f;
    public float LaunchAngleMax { get; set; } = 185f;

    /// <summary>mParticleSpinSpeed * 0.01 degrees per tick, linearly to zero at the stop time.</summary>
    public float SpinSpeedMin { get; set; } = -720f;
    public float SpinSpeedMax { get; set; } = 720f;
    public float SpinSpeedStopAt { get; set; } = 0.4f;

    /// <summary>
    /// Final fraction of the spawn spin speed at SpinSpeedStopAt. Normal limbs decay to
    /// 0; ZombieFlag's track is -200..-600 at t=0 to -100..-300 at t=1, i.e. exactly
    /// half the sampled spawn speed at t=1 (StopAt=1, EndFactor=0.5).
    /// </summary>
    public float SpinSpeedEndFactor { get; set; }

    /// <summary>
    /// Original particleSpinAngle track (constant degrees). PvzpParticle::SpawnParticle starts
    /// mSpinPosition at 0; the first UpdateParticle adds (spinSpeed + spinAngle - lastAngle),
    /// where lastAngle for mParticleLastTimeValue=-1 evaluates to 0. MoweredZombieArm has
    /// constant -90 (the upright sleeve/hand texture is laid sideways when launched); every
    /// other limb particle defaults to 0. This is in addition to, not a replacement for, SpinSpeed.
    /// </summary>
    public float SpinAngleDegrees { get; set; }

    public float Scale { get; set; } = 0.8f;

    /// <summary>systemAlpha is 1 until this normalized time, then linearly to 0 at 1.</summary>
    public float AlphaHoldUntil { get; set; } = 0.95f;

    /// <summary>collisionReflect: value until FadeStart, linearly to 0 at StopAt.</summary>
    public float CollisionReflect { get; set; } = 0.3f;
    public float CollisionReflectFadeStart { get; set; } = 0.4f;
    public float CollisionReflectStopAt { get; set; } = 0.5f;

    /// <summary>collisionSpin / 1000: random value in [min,max], linearly toward EndFactor at StopAt.</summary>
    public float CollisionSpinMin { get; set; } = -3f;
    public float CollisionSpinMax { get; set; } = -6f;
    public float CollisionSpinStopAt { get; set; } = 0.4f;

    /// <summary>
    /// Fraction of the spawned collisionSpin reached at CollisionSpinStopAt. Normal
    /// limbs decay to 0; ZombieFlag's particle has a constant collisionSpin track
    /// (StopAt=1, EndFactor=1).
    /// </summary>
    public float CollisionSpinEndFactor { get; set; }

    /// <summary>emitterOffsetX/Y: added to the spawned particle position only; the ground
    /// constraint stays relative to the emitter origin (MoweredZombieArm: +30, ground 0).</summary>
    public float EmitterOffsetX { get; set; }
    public float EmitterOffsetY { get; set; }

    public string Evidence { get; set; } = string.Empty;

    /// <summary>R10-M01: source OverrideImage on a dropped limb keeps all particle emitter fields
    /// but replaces the texture/image symbol. Return a shallow copy so State.Definition.Image
    /// and the loaded texture both reflect the override (e.g. Newspaper MOWERED arm).</summary>
    public LimbParticleDefinition WithImage(string image)
    {
        var copy = (LimbParticleDefinition)MemberwiseClone();
        copy.Image = image;
        return copy;
    }
}

/// <summary>
/// Original death contract. PlayDeathAnim @0x533240: default rate RandRangeFloat(24,30),
/// Rand(100) &gt; 50 chooses anim_death2 when the track exists, PlayReanim(...,
/// PLAY_ONCE_AND_HOLD). UpdateDeath sets mZombieFade=100 (pool 10); Update decrements it
/// every 100 Hz tick and DieNoLoot()s at 0; draw alpha = clamp(255*fade/10, 0, 255).
/// </summary>
public sealed class DeathDefinition
{
    public string Animation { get; set; } = "anim_death";
    public int AnimationFrames { get; set; } = 39;

    public string AlternativeAnimation { get; set; } = "anim_death2";
    public int AlternativeAnimationFrames { get; set; } = 33;

    /// <summary>
    /// r120 Zombie::PlayDeathAnim 9019-9023: an mInPool zombie whose body reanim has the
    /// anim_waterdeath track plays it instead of anim_death/anim_death2 (after the ordinary
    /// death rate and Rand(100) draws were already consumed). Empty = no water death clip.
    /// Plain Zombie.reanim anim_waterdeath = frames 429..453, 25 frames at 12 fps.
    /// </summary>
    public string WaterAnimation { get; set; } = string.Empty;
    public int WaterAnimationFrames { get; set; }

    /// <summary>
    /// Rand(100) &gt; this chooses the alternative clip (original 50). The roll is consumed
    /// even when AlternativeAnimation is empty/absent because TrackExists is checked only
    /// after Rand(100) (PlayDeathAnim 9017/9029). Zombie_paper has no anim_death2.
    /// </summary>
    public int AlternativeThreshold { get; set; } = 50;

    public float RateMin { get; set; } = 24f;
    public float RateMax { get; set; } = 30f;
    /// <summary>v1.0.12 1051 PlayDeathAnim: Gargantuar/Redeye play FOLEY_GARGANTUDEATH once at
    /// death start (Zombie.cpp 8959); empty for all other types.</summary>
    public string DeathCue { get; set; } = string.Empty;
    /// <summary>v1.0.12 1051 UpdateDeath 9169-9175: after the ordinary falling Foley at the
    /// Gargantuar landing time (.86), Garg also plays FOLEY_THUMP. Empty for other types.</summary>
    public string FallingExtraCue { get; set; } = string.Empty;

    /// <summary>
    /// mZombieFade initial value on land (original 100 ticks = 1 s); 0 removes the actor
    /// on the tick the death clip finishes (optional hold-only mode).
    /// </summary>
    public int HoldTicks { get; set; } = 100;
    public int PoolHoldTicks { get; set; } = 10;

    /// <summary>
    /// Original draw uses 255*fade/10, so only the last 10 ticks visually fade.
    /// 0 disables alpha fading entirely.
    /// </summary>
    public int FadeAlphaTicks { get; set; } = 10;

    /// <summary>
    /// Zombie::UpdateDeath (EN 1.0.0.1051 0x5336b0; falling branch call at 0x533983)
    /// timed event: when the body reanimation's normalized mAnimTime enters the
    /// threshold interval, PlayFoley(0x1c) -> SOUND_ZOMBIE_FALLING (pitchRange 10).
    /// Local constants: 0x67a198 = 0.77 for anim_death, 0x67a19c = 0.71 for anim_death2.
    /// The original branch checks anim_superlongdeath first (0x67a1a0 = 0.788).
    /// Only non-pool normal deaths run this path; Mower kills never start this timeline.
    /// </summary>
    public string FallingSoundCue { get; set; } = "zombie_falling";
    public float FallingSoundTime { get; set; } = 0.77f;
    public float AlternativeFallingSoundTime { get; set; } = 0.71f;
    public float SuperLongFallingSoundTime { get; set; } = 0.788f;

    public string Evidence { get; set; } = string.Empty;

    public int FramesFor(string animation) =>
        string.Equals(animation, AlternativeAnimation, StringComparison.OrdinalIgnoreCase)
            ? AlternativeAnimationFrames
            : !string.IsNullOrEmpty(WaterAnimation) &&
              string.Equals(animation, WaterAnimation, StringComparison.OrdinalIgnoreCase)
                ? WaterAnimationFrames
                : AnimationFrames;

    public float FallingSoundTimeFor(string animation) =>
        string.Equals(animation, "anim_superlongdeath", StringComparison.OrdinalIgnoreCase)
            ? SuperLongFallingSoundTime
            : string.Equals(animation, AlternativeAnimation, StringComparison.OrdinalIgnoreCase)
                ? AlternativeFallingSoundTime
                : FallingSoundTime;
}

/// <summary>
/// Original Zombie::ApplyBurn (local 1.0.0.1051 FUN_00532b70; called from
/// Board::KillAllZombiesInRadius(..., burn=true) at 0x41d8a0; CherryBomb DoSpecial 0x4666a0
/// seed 2 passes burn=1, Jalapeno passes burn=1, Explode-o-nut passes burn=true).
/// The threshold is compared against BODY health only: mBodyHealth &gt;= 1800 (0x708) OR
/// boss type 0x19 -&gt; TakeDamage(1800, flags 0x12) and return (no charred death); otherwise
/// the regular charred branch runs: a separate REANIM_ZOMBIE_CHARRED is added at
/// (mPosX+22, mPosY-10) with the zombie's render order and mAnimRate *= RandRangeFloat(0.9,1.1),
/// then DieWithLoot removes the zombie at once. Armor (shield/helmet) health is never read.
/// The trigger is the generic DamageFlags.Burn flag / AreaDamageSpec(Flags: Burn) — no level ids.
/// actors.json may override any field with an optional per-actor "burn" object; omitted = defaults.
/// Evidence: work/pvz_research/rebuild/source-r40-combat-evidence/ghidra_r40_ash1.txt:149-167
/// (CMP [ESI+0xc8],0x708 / JGE TakeDamage), DEC 10-145; constants 0x679668=0.9, 0x679FCC=1.1,
/// 0x67a278=22.0, 0x679358=10.0; own dump work/ash-r40/evidence/ghidra_ash_first.txt.
/// </summary>
public sealed class BurnDefinition
{
    public const int SourceThreshold = 1800;
    public const int SourceDamage = 1800;
    public const DamageFlags SourceFlags = DamageFlags.HitsShieldAndBody | DamageFlags.DoesntLeaveBody;
    public static readonly BurnDefinition Default = new();

    /// <summary>mBodyHealth &gt;= Threshold takes the plain TakeDamage branch; below is charred.</summary>
    public int Threshold { get; set; } = SourceThreshold;
    /// <summary>TakeDamage(theDamage) amount for the non-charred branch (original 0x708).</summary>
    public int Damage { get; set; } = SourceDamage;
    /// <summary>TakeDamage flags for the non-charred branch (original 0x12 = 2 | 16).</summary>
    public DamageFlags Flags { get; set; } = SourceFlags;
    /// <summary>Original charred reanim (REANIM_ZOMBIE_CHARRED = reanim/Zombie_charred.reanim).</summary>
    public string Reanim { get; set; } = "Zombie_charred";
    /// <summary>Full-timeline clip played once: compiled charred runs all 43 frames (15 fps).</summary>
    public string Animation { get; set; } = "anim_crumble";
    /// <summary>
    /// Offset from the actor/reanim-overlay origin. Zombie::UpdateReanim sets the overlay origin
    /// to (mPosX+15, mPosY-8) at scale 1, so charred (mPosX+22, mPosY-10) = actor origin + (7,-2).
    /// </summary>
    public float OffsetX { get; set; } = 7f;
    public float OffsetY { get; set; } = -2f;
    /// <summary>AddReanimation then mAnimRate *= RandRangeFloat(RateMin, RateMax) (0.9..1.1).</summary>
    public float RateMin { get; set; } = 0.9f;
    public float RateMax { get; set; } = 1.1f;
    public string Evidence { get; set; } = "local 1.0.0.1051 Zombie::ApplyBurn 0x532b70; 0x679668=0.9, 0x679fcc=1.1, 0x67a278=22.0, 0x679358=10.0";
    /// <summary>R163 source ApplyBurn 8782-8785: GARGANTUAR/REDEYE charred reanim hides the
    /// carried-Imp layers (image override IMAGE_BLANK) once mHasObject is false. Track names
    /// for the charred reanim; empty on every other zombie.</summary>
    public List<string> HideTracksWhenNoObject { get; set; } = new();
}

/// <summary>
/// Original Zombie::MowDown → PHASE_ZOMBIE_MOWERED contract (source-r8). The game adds
/// REANIM_LAWN_MOWERED_ZOMBIE with mAnimRate=8.0f, PLAY_ONCE_AND_HOLD. That reanim has no
/// images of its own: its single locator track (8 frames, source fps 12, timeline 0..7)
/// is an overlay matrix multiplied into the still-animating zombie body, tipping it back
/// and flattening it. GetFrameTime uses mFrameCount-1=7 intervals, so the source cursor is
/// mAnimTime*7. mAnimTime += 0.01f per 100 Hz update: 100 updates = 0.99999934 (&lt;1),
/// the 101st = 1.009999 &gt;1 sets mLoopCount=1 and clamps mAnimTime=1.0. UpdateMowered
/// runs when mLoopCount&gt;0: DropHead(0), DropArm(0) (MOWERED particles), DieWithLoot.
/// MowDown leaves mIsAttachment=false, so EffectSystem::Update (0x445890, Board::Update)
/// auto-updates the overlay once per tick in addition to Zombie::UpdateReanim (0x52C310):
/// T+1..T+50 give 100 updates, the 101st at the start of T+51 sets mLoopCount=1 and the
/// same tick's UpdateMowered removes the actor. Effective clear tick T+51 (source-r13).
/// Frames below are raw locator transforms with missing fields inherited.
/// </summary>
/// <summary>R163 Gargantuar family presentation (source Zombie.cpp): held prop variant rolled
/// at Initialize (Rand 100: &lt;10 Zombie sign, &lt;35 Duck sign, else telephone pole; 0 on
/// level index 48 or off-board previews), REDEYE anim_head1 override, body damage stages
/// (GetBodyDamageIndex &lt; 2/3 then &lt; 1/3) applying persistent image overrides, and the
/// Imp/whiterope hide after the throw timed event. All symbols/files are data.</summary>
public sealed class GargantuarAppearanceDefinition
{
    public string HeldObjectTrack { get; set; } = "Zombie_gargantuar_telephonepole";
    public List<GargantuarHeldVariantDefinition> HeldVariants { get; set; } = new();
    public List<GargantuarImageOverrideDefinition> InitialImageOverrides { get; set; } = new();
    public List<GargantuarDamageStageDefinition> DamageStages { get; set; } = new();
    public List<string> ThrowHideTrackPrefixes { get; set; } = new();
    public List<string> ThrowHideTracks { get; set; } = new();
    public string Evidence { get; set; } = string.Empty;
}

/// <summary>Held-object variant: selected when the Initialize Rand(100) is &lt; RollBelow (first match).</summary>
public sealed class GargantuarHeldVariantDefinition
{
    public int RollBelow { get; set; }
    public string ImageSymbol { get; set; } = string.Empty;
    public string ImageFile { get; set; } = string.Empty;
}

public sealed class GargantuarImageOverrideDefinition
{
    public string Track { get; set; } = string.Empty;
    public string ImageSymbol { get; set; } = string.Empty;
    public string ImageFile { get; set; } = string.Empty;
}

public sealed class GargantuarDamageStageDefinition
{
    public int DamageIndex { get; set; }
    public List<GargantuarImageOverrideDefinition> Overrides { get; set; } = new();
}

public sealed class MowerSquashDefinition
{
    /// <summary>Playback rate of the overlay (Zombie::MowDown sets mAnimRate = 8.0f).</summary>
    public float RateFps { get; set; } = 8f;

    /// <summary>
    /// Reanim updates required for mLoopCount to become 1. Each tick mAnimTime += 0.01f * 8 / 8
    /// (0.01f) and GetFrameTime uses mFrameCount-1=7 intervals. float32 accumulation after
    /// 100 updates is 0.99999934 (&lt; 1.0); the 101st update reaches 1.009999 &gt; 1.0, so the
    /// original Reanimation::Update (strict &gt;) sets mLoopCount=1 and clamps mAnimTime=1.0.
    /// </summary>
    public int UpdateTicks { get; set; } = 101;

    /// <summary>
    /// Ticks from the hit tick T (MowDown creates the overlay after that tick's zombie update)
    /// until UpdateMowered sees mLoopCount &gt; 0 and runs DropHead, DropArm, DieWithLoot.
    /// The overlay is non-attachment and updated twice per tick (EffectSystem::Update +
    /// Zombie::UpdateReanim): T+1..T+50 = 100 update calls, #101 at the start of T+51.
    /// </summary>
    public int DurationTicks { get; set; } = 51;

    public List<MowerSquashFrame> Frames { get; set; } = new();

    /// <summary>UpdateMowered at the end of the squash: DropHead(0) spawns
    /// PARTICLE_MOWERED_ZOMBIE_HEAD (particles/MoweredZombieHead.xml) at anim_head1.</summary>
    public LimbParticleDefinition? HeadParticle { get; set; }

    /// <summary>UpdateMowered DropArm(0) spawns PARTICLE_MOWERED_ZOMBIE_ARM
    /// (particles/MoweredZombieArm.xml) at Zombie_outerarm_lower.</summary>
    public LimbParticleDefinition? ArmParticle { get; set; }

    public string Evidence { get; set; } = string.Empty;

    /// <summary>Linearly interpolate the overlay locator transform at a source frame (0..frameCount-1).</summary>
    public MowerSquashFrame FrameAt(float sourceFrame)
    {
        if (Frames.Count == 0)
            return new MowerSquashFrame();
        if (Frames.Count == 1)
            return Frames[0];
        var t = Math.Clamp(sourceFrame, 0f, Frames.Count - 1);
        var i = Math.Min(Frames.Count - 2, (int)MathF.Floor(t));
        var f = t - i;
        var a = Frames[i];
        var b = Frames[i + 1];
        return new MowerSquashFrame
        {
            X = a.X + (b.X - a.X) * f,
            Y = a.Y + (b.Y - a.Y) * f,
            Kx = a.Kx + (b.Kx - a.Kx) * f,
            Ky = a.Ky + (b.Ky - a.Ky) * f,
            Sx = a.Sx + (b.Sx - a.Sx) * f,
            Sy = a.Sy + (b.Sy - a.Sy) * f,
        };
    }
}

public sealed class MowerSquashFrame
{
    public float X { get; set; }
    public float Y { get; set; }
    public float Kx { get; set; }
    public float Ky { get; set; }
    public float Sx { get; set; } = 1f;
    public float Sy { get; set; } = 1f;
}

/// <summary>
/// Original shooting contract. P_01: head anim_shooting, mAnimRate=35, mShootingCounter=35,
/// UpdateShooting fires when counter reaches 1 (34 ticks after start). The bullet uses the
/// muzzle sampled at that animation frame, not the launcher tick that started the animation.
/// </summary>
public sealed class ShootDefinition
{
    /// <summary>"head" (Pea/SnowPea/Repeater) or "body" (Puff-shroom).</summary>
    public string Layer { get; set; } = "head";

    public string Animation { get; set; } = "anim_shooting";
    public int StartFrame { get; set; }
    public int EndFrame { get; set; }
    public int FrameCount { get; set; }

    /// <summary>Reanim playback rate in frames/second (Plant::FindTargetAndFire mAnimRate).</summary>
    public float Rate { get; set; } = 35f;

    /// <summary>Original mShootingCounter at FindTargetAndFire.</summary>
    public int Counter { get; set; } = 35;

    /// <summary>
    /// Optional Repeater second-launch delay from the reset value: the secondary shot starts when
    /// mLaunchCounter reaches mLaunchRate - SecondaryStartDelayTicks (local 0x45F8A0 checks
    /// counter==25; with mLaunchRate=150 that is 150-25=125).
    /// </summary>
    public int SecondaryStartDelayTicks { get; set; }

    /// <summary>Fire when the 100 Hz counter reaches 1; equals Counter-1 elapsed ticks.</summary>
    [JsonIgnore]
    public int FireTick => Math.Max(0, Counter - 1);

    /// <summary>Animation-local frame at FireTick; equality is the visual acceptance point.</summary>
    [JsonIgnore]
    public float FireFrame => FireTick * Rate / 100f;

    /// <summary>Optional fixed world-origin offset (Puff-shroom mX+40,mY+40). Null = sampled muzzle.</summary>
    public float? OriginX { get; set; }
    public float? OriginY { get; set; }

    /// <summary>r60 Plant::Fire muzzle particle (e.g. PARTICLE_PUFFSHROOM_MUZZLE at origin+(18,13) for
    /// Puff-shroom; Scaredy uses origin+(27,13)). Empty = no fire particle. Key in particles.json.</summary>
    public string FireParticle { get; set; } = string.Empty;
    /// <summary>W5 M3 KERNEL_PULT: WEAPON_SECONDARY (butter) uses its own fixed origin
    /// (Plant.cpp 4600-4605 mX+12,mY-56), distinct from the primary kernel (mX+19,mY-37).</summary>
    public float? SecondaryOriginX { get; set; }
    public float? SecondaryOriginY { get; set; }
    public float FireParticleOffsetX { get; set; }
    public float FireParticleOffsetY { get; set; }
    /// <summary>Absolute event ZIndex for the fire particle (original RENDER_LAYER_LAWN_MOWER row1, above projectiles).</summary>
    public int FireParticleZIndex { get; set; } = 45;
    /// <summary>R88: when >=0, fire muzzle particle event ZIndex is row-relative RowBandZ.At(actor.Row, this slot)
    /// instead of the legacy absolute FireParticleZIndex. Source Plant.cpp:4666 uses
    /// MakeRenderOrder(RENDER_LAYER_LAWN_MOWER, mRow, 1); port slot is MowerSlot+1=61.</summary>
    public int FireParticleRowZSlot { get; set; } = -1;

    public string Evidence { get; set; } = string.Empty;
}

/// <summary>
/// W4 P_27 CACTUS two-posture contract. Every number is original evidence from
/// PvZ-Portable Plant.cpp: definition 76 (cost125/recharge750, SUBCLASS_SHOOTER, launch150);
/// GetDamageRangeFlags 609-610 (PRIMARY=2 flying, SECONDARY=1 ground); FindTargetAndFire
/// 743-775 (high state uses anim_shootinghigh, blend 20, 35 fps, mShootingCounter=23; low
/// state uses the generic body anim_shooting with Cactus' 35-tick counter, line 811);
/// UpdateShooter 946-998 (Cactus expiry calls PRIMARY only in HIGH / SECONDARY only in LOW);
/// UpdateCactus 1708-1750 (LOW=30, RISING=31, HIGH=32, LOWERING=33; rise/lower rate is the
/// reanimation definition FPS; idlehigh blend 20 with rate 0.0f keeps the previous rate;
/// rise complete sets mLaunchCounter=1; rise cue FOLEY_PLANTGROW); UpdateShooting 3205-3418
/// (low fires SECONDARY at counter==1, high fires PRIMARY; state-appropriate idle at clip
/// end); Cactus reanim Cactus.json fps 12: anim_shooting 18f 20..37, anim_rise 15f 38..52,
/// anim_idlehigh 15f 53..67, anim_shootinghigh 14f 68..81, anim_lower 13f 82..94.
/// </summary>
public sealed class CactusDefinition
{
    /// <summary>High-posture shot: Plant.cpp 771-775 HIGH branch anim_shootinghigh, PLAY_ONCE_AND_HOLD,
    /// blend 20, 35 fps, mShootingCounter=23; origin mX+93, mY-50 (4635-4641); flags=2 (flying).</summary>
    public ShootDefinition HighShoot { get; set; } = new();
    /// <summary>Plant.cpp 609-610: WEAPON_SECONDARY (LOW) = 1 ground-only.</summary>
    public int LowDamageRangeFlags { get; set; } = 1;
    /// <summary>Plant.cpp 609-610: WEAPON_PRIMARY (HIGH) = 2 flying-only.</summary>
    public int HighDamageRangeFlags { get; set; } = 2;
    /// <summary>Plant.cpp GetPlantAttackRect 5187 default: Rect(mX+60, mY, BOARD_WIDTH=800, mHeight).</summary>
    public float AttackOffsetX { get; set; } = 60f;
    public float AttackWidth { get; set; } = 800f;
    public string RiseAnimation { get; set; } = "anim_rise";
    /// <summary>Cactus.json anim_rise frames 38..52 = 15.</summary>
    public int RiseFrames { get; set; } = 15;
    public string HighIdleAnimation { get; set; } = "anim_idlehigh";
    /// <summary>Cactus.json anim_idlehigh frames 53..67 = 15; rate 0.0f in PlayBodyReanim keeps
    /// the previous rate (the definition FPS set by anim_rise or by shot completion).</summary>
    public int HighIdleFrames { get; set; } = 15;
    public string LowerAnimation { get; set; } = "anim_lower";
    /// <summary>Cactus.json anim_lower frames 82..94 = 13.</summary>
    public int LowerFrames { get; set; } = 13;
    /// <summary>Reanimation definition FPS (Cactus.json fps=12): PlayBodyReanim(..., aBodyReanim->mDefinition->mFPS)
    /// at 1733/1747 and PlayIdleAnim(mDefinition->mFPS) at 3413/3380.</summary>
    public float TransitionRateFps { get; set; } = 12f;
    /// <summary>PlayBodyReanim(..., blend 20) at 1719/1733/1747 and PlayIdleAnim's PlayBodyReanim(...,20)
    /// at 5225; also PlayBodyReanim high shot blend 20 (773).</summary>
    public int BlendTicks { get; set; } = 20;
    /// <summary>Plant.cpp 1748 FOLEY_PLANTGROW on entering RISING (AudioDirector cue "plantgrow").</summary>
    public string RiseCue { get; set; } = "plantgrow";
    public string LowIdleAnimation { get; set; } = "anim_idle";
    /// <summary>UpdateShooter 951: mLaunchRate - Sexy::Rand(15).</summary>
    public int LaunchResetJitter { get; set; } = 15;
    /// <summary>ceil(RiseFrames * 100 / TransitionRateFps) = 125 for Cactus.json.</summary>
    [JsonIgnore]
    public int RiseTicks => Math.Max(1, (int)MathF.Ceiling(RiseFrames * 100f / MathF.Max(0.001f, TransitionRateFps)));
    /// <summary>ceil(LowerFrames * 100 / TransitionRateFps) = 109 for Cactus.json.</summary>
    [JsonIgnore]
    public int LowerTicks => Math.Max(1, (int)MathF.Ceiling(LowerFrames * 100f / MathF.Max(0.001f, TransitionRateFps)));
    public string Evidence { get; set; } = string.Empty;
}

/// <summary>
/// W4 P_28 BLOVER contract. Every value cites PvZ-Portable Plant.cpp:
///  - definition 77: SEED_BLOVER REANIM_BLOVER packet18 cost100 recharge750 SUBCLASS_NORMAL launchRate0;
///  - PlantInitialize 202-218: mDoSpecialCountdown=50; in-play body anim_blow
///    PLAY_ONCE_AND_HOLD rate 20; !IsInPlay() body anim_idle rate 10;
///  - UpdateAbilities 2519-2527/2576-2590: DOINGSPECIAL / mSquished block decrements
///    mDisappearCountdown (200) until &lt;0 then Die; the tail decrements mDoSpecialCountdown and
///    calls DoSpecial at 0;
///  - UpdateBlover 1613-1621: once the anim_blow loopCount&gt;0 switch SetFramesForLayer(anim_loop)
///    with the same 20 fps loop;
///  - DoSpecial 4300-4307: only when state != DOINGSPECIAL set state and BlowAwayFliers();
///  - BlowAwayFliers 4259-4277: for every live zombie PHASE_BALLOON_FLYING mBlowingAway=true;
///    PlaySample(SOUND_BLOVER); Board::mFogBlownCountDown=4000 unconditionally;
///  - Zombie::EatPlant 7065-7089: when a zombie eats a Blover, DoSpecial runs (state-gated)
///    every attempt and the plant takes no bite damage (triggered=true return);
///  - DrawShadow default (Plant.cpp 3810-3835): (-3,51), scale 1; PlantDrawHeightOffset 0;
///  - Blover.json (EN 1.0.0.1051): fps 12, anim_idle 0..32 (33f), anim_blow 33..52 (20f),
///    anim_loop 52..61 (10f); no anim_blink/anim_face trace so AttachBlinkAnim returns
///    nullptr after its 400+Rand(400) pre-roll;
///  - Zombie::UpdateZombiePosition 4267-4275: mBlowingAway adds +10 px per tick after walking,
///    and DieWithLoot when mX (previous tick's int mPosX) &gt; 850.
/// </summary>
public sealed class CoffeeBeanDefinition
{
    /// <summary>PlantInitialize 437-439: mDoSpecialCountdown=100.</summary>
    public int CountdownTicks { get; set; } = 100;
    /// <summary>PlayBodyReanim("anim_crumble", PLAY_ONCE_AND_HOLD, 20, 22.0f); Coffeebean.json 15f at12fps -> ceil(15/22*100)=69 ticks before loopCount>0 -> Die.</summary>
    public int CrumbleTicks { get; set; } = 69;
    public string IdleAnimation { get; set; } = "anim_idle";
    public string CrumbleAnimation { get; set; } = "anim_crumble";
    public float CrumbleRateFps { get; set; } = 22f;
    public int CrumbleBlendTicks { get; set; } = 20;
    /// <summary>Plant::DoSpecial 4390-4393: top normal-position plant at cell, if asleep -> mWakeUpCounter=100.</summary>
    public int WakeUpCounter { get; set; } = 100;
    /// <summary>FOLEY_COFFEE (4398).</summary>
    public string SoundCue { get; set; } = "coffee";
    /// <summary>Generic UpdateAbilities 2532-2534: FOLEY_WAKEUP at counter60.</summary>
    public string WakeSoundCue { get; set; } = "wakeup";
    public int WakeSoundAtCounter { get; set; } = 60;
    public string Evidence { get; set; } = string.Empty;
}

public sealed class BloverDefinition
{
    /// <summary>PlantInitialize 204: mDoSpecialCountdown = 50.</summary>
    public int CountdownTicks { get; set; } = 50;
    /// <summary>PlantInitialize 149: mDisappearCountdown = 200; UpdateAbilities 2520-2525 decrements while DOINGSPECIAL.</summary>
    public int DisappearTicks { get; set; } = 200;
    public string BlowAnimation { get; set; } = "anim_blow";
    public string LoopAnimation { get; set; } = "anim_loop";
    public string IdleAnimation { get; set; } = "anim_idle";
    /// <summary>PlantInitialize 212: in-play anim_blow rate 20.0f.</summary>
    public float BlowRateFps { get; set; } = 20f;
    /// <summary>PlantInitialize 218: !IsInPlay() anim_idle rate 10.0f.</summary>
    public float OffBoardIdleRateFps { get; set; } = 10f;
    /// <summary>Plant::BlowAwayFliers 4275 PlaySample(SOUND_BLOVER) -> AudioDirector cue "blover".</summary>
    public string SoundCue { get; set; } = "blover";
    /// <summary>Plant::BlowAwayFliers 4276 mBoard->mFogBlownCountDown = 4000 (FogRules.BloverCountdown).</summary>
    public int FogCountdownTicks { get; set; } = 4000;
    /// <summary>Zombie::UpdateZombiePosition 4269: mPosX += 10.0f while mBlowingAway.</summary>
    public float BlowStepX { get; set; } = 10f;
    /// <summary>Zombie::UpdateZombiePosition 4271: mX &gt; 850 -> DieWithLoot.</summary>
    public float BlowExitX { get; set; } = 850f;
    public string Evidence { get; set; } = string.Empty;
}

/// <summary>
/// W4 Z_17 BALLOON_ZOMBIE contract. Every number is PvZ-Portable Zombie.cpp:
///  - 622-649: mAltitude=25, PHASE_BALLOON_FLYING, anim_idle loop at the current mAnimRate;
///    on-board after LoadReanim-&gt;StartWalkAnim(0); off-board RandRangeFloat(8,10); propeller
///    attachment; mFlyingHealth=20; rect (36,30,42,115)/(20,30,50,115); mVariant=false;
///  - 1647-1664 LandFlyer(flags): unless DAMAGE_DOESNT_LEAVE_BODY and phase==FLYING,
///    PlaySample(SOUND_BALLOON_POP), phase=POPPING, PlayZombieReanim(anim_pop, PLAY_ONCE_AND_HOLD,
///    20, 24.0f); then pool row -&gt; DieWithLoot() else HEIGHT_FALLING;
///  - 1677-1685 UpdateZombieFlyer: when the anim_pop loopCount&gt;0 phase=PHASE_BALLOON_WALKING;
///    StartWalkAnim(0);
///  - 7810-7826 TakeFlyingDamage: flash flag sets mJustGotShotCounter=25; min(health,damage);
///    at 0 -&gt; LandFlyer; remainder -&gt; shield/helm/body;
///  - 7977-8004 TakeDamage: flying health is spent before any armor/body;
///  - 9582-9585 IsFlying = FLYING|POPPING; 8175-8180 reach flags; 8142-8155 POPPING needs OffGround;
///  - 8392-8429 Ice: ApplyChill(true) succeeds; CanBeFrozen returns false for IsFlying -&gt; no freeze,
///    no 20 damage; 8668-8730 ApplyBurn for IsFlying enters PHASE_ZOMBIE_BURNED 300 ticks, DropLoot
///    at the transition, then UpdateBurn 4302-4309 DieWithLoot;
///  - 4259-4277 Blover only marks PHASE_BALLOON_FLYING with mBlowingAway;
///  - Zombie_balloon.json fps12: anim_idle 0..12 (13f), anim_swing 13..30, anim_pop 31..58
///    (28f), anim_eat 59..83 (25f), anim_walk 84..124 (41f), anim_death 125..152 (28f),
///    _ground 84..124; propeller track frames 153..154 (12 fps, LOOP_FULL_LAST_FRAME).
/// </summary>
public sealed class BalloonDefinition
{
    /// <summary>1051 Zombie.cpp 7965-7969 Zombie::GetPosYBasedOnRow: ZOMBIE_BALLOON subtracts
    /// another 30 px from the ordinary Board row - 30 anchor. Stored as data like PogoDefinition.RowYOffset;</
    /// on-board OnSpawn applies it after the generic Initialize mPosY, and UpdateZombiePosition
    /// adds the same persistent offset on every 1 px/tick step.</summary>
    public float RowYOffset { get; set; } = -30f;
    /// <summary>ZombieInitialize 629: mAltitude = 25.0f.</summary>
    public float Altitude { get; set; } = 25f;
    /// <summary>ZombieInitialize 646: mFlyingHealth = 20.</summary>
    public int FlyingHealth { get; set; } = 20;
    public string IdleAnimation { get; set; } = "anim_idle";
    public string PopAnimation { get; set; } = "anim_pop";
    /// <summary>Zombie_balloon.json anim_pop 31..58 = 28 frames.</summary>
    public int PopFrames { get; set; } = 28;
    /// <summary>LandFlyer 1655: PlayZombieReanim("anim_pop", PLAY_ONCE_AND_HOLD, 20, 24.0f).</summary>
    public float PopRateFps { get; set; } = 24f;
    public int PopBlendTicks { get; set; } = 20;
    /// <summary>ceil(PopFrames * 100 / PopRateFps) = 117 ticks.</summary>
    [JsonIgnore]
    public int PopTicks => Math.Max(1, (int)MathF.Ceiling(PopFrames * 100f / MathF.Max(0.001f, PopRateFps)));
    /// <summary>ApplyBurn 8724: mPhaseCounter = 300 for an IsFlying charred cycle.</summary>
    public int BurnTicks { get; set; } = 300;
    /// <summary>LandFlyer 1651: PlaySample(SOUND_BALLOON_POP) -> AudioDirector cue "balloon_pop".</summary>
    public string PopCue { get; set; } = "balloon_pop";
    /// <summary>ZombieInitialize 639-642: AddReanimation(...).SetFramesForLayer("Propeller") attached to body "hat".</summary>
    public string PropellerTrack { get; set; } = "propeller";
    public string PropellerAttachTrack { get; set; } = "hat";
    /// <summary>Reanimation ctor 319: mAnimRate = 12.0f default for the attached propeller.</summary>
    public float PropellerRateFps { get; set; } = 12f;
    /// <summary>ZombieInitialize 636: off-board aAnimRate = RandRangeFloat(8.0f, 10.0f).</summary>
    public float OffBoardRateMin { get; set; } = 8f;
    public float OffBoardRateMax { get; set; } = 10f;
    public float BlowStepX { get; set; } = 10f;
    public float BlowExitX { get; set; } = 850f;
    public string Evidence { get; set; } = string.Empty;
}

/// <summary>
/// Zombie walk contract from the real _ground track. UpdateAnimSpeed:
/// animRate = mVelX * (frameCount / distance) * 47 / scale (47 is speed scaling, not a
/// unit conversion); UpdateWalking applies (_ground[after] - _ground[before]) * 0.01 *
/// animRate * scale every 100 Hz tick, on the walk clip actually playing.
/// </summary>
public sealed class WalkDefinition
{
    public string Animation { get; set; } = "anim_walk";
    /// <summary>Second walk loop (anim_walk2); original StartWalkAnim picks it on Rand(2)==0.</summary>
    public string AlternativeAnimation { get; set; } = string.Empty;
    public float VariantChance { get; set; } = 0.5f;
    /// <summary>
    /// Zombie::StartWalkAnim still burns Rand(2) for FLAG_ZOMBIE and then forces
    /// aWalkAnimVariant=0 (anim_walk2). Other zombies keep the 50/50 result.
    /// </summary>
    public bool ForceAlternative { get; set; }
    public int StartFrame { get; set; } = 44;
    public int EndFrame { get; set; } = 90;
    public int FrameCount { get; set; } = 47;
    /// <summary>_ground[last].x - _ground[start].x in reanim units.</summary>
    public float Distance { get; set; } = 49.8f;

    /// <summary>Expanded _ground X per local frame (0..FrameCount-1).</summary>
    public List<float> GroundX { get; set; } = new();

    /// <summary>Expanded _ground X per local frame for <see cref="AlternativeAnimation"/> (anim_walk2).</summary>
    public List<float> AlternativeGroundX { get; set; } = new();

    /// <summary>
    /// Global platform/toe-roll windows of the source _ground track (61..66, 84..90). They are
    /// evidence markers, not hard stops: 61..64 roll 0.1 units a frame, only 65..68 are zero.
    /// X is always driven by the per-frame _ground delta.
    /// </summary>
    public List<WalkPlantedRange> PlantedRanges { get; set; } = new();

    /// <summary>Original mScaleZombie divider in UpdateAnimSpeed.</summary>
    public float Scale { get; set; } = 1f;

    /// <summary>
    /// Reanim _ground units to board pixels. The Zombie reanim is drawn 1:1 on the
    /// 800x600 board (a 115 unit body is 115 px tall), so a planted foot stays planted
    /// only when the world moves by the raw _ground delta; the 47 in UpdateAnimSpeed is
    /// the rate scaling, not a pixel conversion. 1 keeps the source displacement.
    /// </summary>
    public float PixelsPerUnit { get; set; } = 1f;

    /// <summary>
    /// Optional fixed playback rate in source fps. Source anim_moonwalk has decreasing _ground x
    /// (negative distance) so UpdateAnimSpeed leaves the PlayReanim rate 24 fps untouched instead
    /// of deriving it from mVelX. Generic callers still multiply by the chilled factor.
    /// 0 = derive from Speed as usual.
    /// </summary>
    public float FixedRateFps { get; set; }

    public string Evidence { get; set; } = string.Empty;

    public bool IsPlantedGlobal(int frame) => PlantedRanges.Exists(r => frame >= r.StartFrame && frame <= r.EndFrame);

    public bool IsPlantedLocal(int localFrame) => IsPlantedGlobal(StartFrame + localFrame);

    /// <summary>_ground X samples of the walk clip actually playing (anim_walk or anim_walk2).</summary>
    public List<float> GroundFor(string animation) =>
        AlternativeGroundX.Count == FrameCount &&
        !string.IsNullOrWhiteSpace(AlternativeAnimation) &&
        string.Equals(animation, AlternativeAnimation, StringComparison.OrdinalIgnoreCase)
            ? AlternativeGroundX
            : GroundX;

    /// <summary>_ground[last].x - _ground[0].x of the walk clip actually playing.</summary>
    public float DistanceFor(string animation)
    {
        var ground = GroundFor(animation);
        return ground.Count >= 2 ? ground[^1] - ground[0] : Distance;
    }

    /// <summary>UpdateAnimSpeed for the walk clip actually playing: mVelX*(frameCount/distance)*47/scale.</summary>
    public float AnimRateFps(float speed, string animation)
    {
        if (FixedRateFps > 0f)
            return FixedRateFps;
        var distance = DistanceFor(animation);
        return distance <= 1e-6f ? 0f : speed * (FrameCount / distance) * 47f / Math.Max(0.0001f, Scale);
    }

    public float AnimRateFps(float speed) => AnimRateFps(speed, Animation);
}

/// <summary>W5 M3 LADDER_ZOMBIE / GridItem_LADDER movement contract. Defaults are the source
/// Zombie.cpp 291-302/4074-4109/4404-4433 values (anim_ladderwalk/anim_laddereat,
/// anim_placeladder 12 frames @24fps, climb altitude +0.8/tick to90, slow-speed x-0.5).</summary>
public sealed class LadderDefinition
{
    public string CarryWalkAnimation { get; set; } = "anim_ladderwalk";
    public string CarryEatAnimation { get; set; } = "anim_laddereat";
    public string PlaceAnimation { get; set; } = "anim_placeladder";
    public int PlaceFrameCount { get; set; } = 12;
    public float PlaceRateFps { get; set; } = 24f;
    public int PlaceTicks => Math.Max(1, (int)MathF.Ceiling(PlaceFrameCount * 100f / MathF.Max(1f, PlaceRateFps)));
    public float ClimbStep { get; set; } = 0.8f;
    public float ClimbExitAltitude { get; set; } = 90f;
    public float ClimbSlowSpeedThreshold { get; set; } = 0.5f;
    public float ClimbSlowStepX { get; set; } = 0.5f;
    /// <summary>v1.0.14 1051 Zombie::Animate 4876-4880: ZOMBIE_NEWSPAPER / ZOMBIE_LADDER set
    /// aLeftHandTime = aRightHandTime = 0.42 instead of the generic .14/.68. The two equal
    /// values OR into ONE chew event per clip loop (anim_laddereat while carrying, anim_eat
    /// after placement; the source keys on mZombieType, not on the phase). Consumed by
    /// WalkerComponent.CheckEatTimedEvents along with the other per-type timed-event lists.</summary>
    public List<float> EatTimedEvents { get; set; } = new() { 0.42f };
    public string Evidence { get; set; } = string.Empty;
}

public sealed class WalkPlantedRange
{
    public int StartFrame { get; set; }
    public int EndFrame { get; set; }
}

/// <summary>
/// Generic pole-vault contract (original Zombie::UpdateZombiePolevaulter, Zombie.cpp:1712-1800).
/// PRE_VAULT runs with the primary WalkDefinition (anim_run, speed .66...68). When a plant
/// target is found on a gait frame event: phase=Vaulting, PLAY_ONCE_AND_HOLD anim_jump at
/// 24fps blend20, jumpDistance = mX - plant.mX - JumpDistanceOffsetX(80), per-tick mVelX =
/// jumpDistance / (frameCount/24*100). The animation finishes on ceil(frameCount/24*100)
/// ticks; loop end does mPosX -= LandShiftX(150) and StartWalkAnim(0) rerolls speed from
/// PostVaultSpeedMin..Max and plays PostVaultWalk. No actor/legacy/level id is consulted.
/// </summary>
public sealed class VaultDefinition
{
    public string JumpAnimation { get; set; } = "anim_jump";
    /// <summary>Frame count of JumpAnimation at the reanim's native clip (pole-vaulter anim_jump=43).</summary>
    public int JumpFrameCount { get; set; } = 43;
    public float JumpRateFps { get; set; } = 24f;
    public int JumpBlendTicks { get; set; } = 20;

    /// <summary>aJumpDistance = actor.X - plant.X - this (original 80).</summary>
    public float JumpDistanceOffsetX { get; set; } = 80f;

    /// <summary>
    /// PRE_VAULT mZombieAttackRect (local EN Zombie::Initialize 0x522d30..0x522d4c: x=-29,
    /// y=0, w=70, h=115; GOTY Zombie.cpp:398). Used by Zombie::FindPlantTarget(ATTACKTYPE_VAULT)
    /// while the actor is still carrying its pole (!Vaulted): (-29..41) vs plant [pX+10,pX+70]
    /// with overlap>=20 gives zX in [pX-11, pX+79]. After landing Zombie sets (50,0,20,115)
    /// (Normal Zombie::Melee) and Vaulted selects that ordinary rect.
    /// </summary>
    public float PreVaultAttackLeft { get; set; } = -29f;
    public float PreVaultAttackWidth { get; set; } = 70f;
    public float PreVaultAttackHeight { get; set; } = 115f;

    /// <summary>
    /// Original Plant::FindTargetZombie POLEVAULTER quirk (local Plant::FindTargetZombie /
    /// GOTY Plant.cpp:4858-4862): for a post-vault pole vaulter the mine's attack rect gets
    /// mX += 40 and mWidth -= 40 (i.e. only [attackLeft+40, attackRight]). Landing at pX-70
    /// then overlaps by only -32 (less than eating aExtraRange 30) and does not trigger.
    /// </summary>
    public float PointBlankAttackInsetLeft { get; set; } = 40f;

    /// <summary>Original loop-end mPosX -= this (150). With the jump velocity above, landing
    /// is approximately plant.X - (LandShiftX - JumpDistanceOffsetX) = plant.X - 70.</summary>
    public float LandShiftX { get; set; } = 150f;

    /// <summary>
    /// r46 / R45A-02: Reanimation::ShouldTriggerTimedEvent cues of the anim_jump clip
    /// (local UpdateZombiePolevaulter 0x526038/0x5260a5 check 0.2/0.4; 0x526090
    /// FOLEY_GRASSSTEP 0x4A and 0x5260fd FOLEY_POLEVAULT 0x4E). Sorted normalized clip
    /// times in (0,1); the walker fires each once per jump, before landing rolls.
    /// Data-driven: no actor/legacy/level id selects these cues or their timings.
    /// </summary>
    public List<VaultTimedCueDefinition> TimedCues { get; set; } = new();

    /// <summary>PickRandomSpeed after landing (POST_VAULT falls into the ordinary 0.23..0.37 branch).</summary>
    public float PostVaultSpeedMin { get; set; } = 0.23f;
    public float PostVaultSpeedMax { get; set; } = 0.37f;

    /// <summary>
    /// Local 1.0.0.1051 Zombie::PickRandomSpeed 0x524a70 selects the default 0.23..0.37 range
    /// while mZombiePhase is still 0. These values are that pre-PRE_VAULT range used by the
    /// generic Initialize / LoadReanim -> StartWalkAnim rolls and by off-board previews.
    /// They are distinct from the walker's primary (PRE_VAULT) .66..68 range.
    /// </summary>
    public float SpawnSpeedMin { get; set; } = 0.23f;
    public float SpawnSpeedMax { get; set; } = 0.37f;

    /// <summary>
    /// Opt a vault actor into the original on-board pole-vaulter spawn branch
    /// (ghidra_s1314_more.txt:740-750): after the generic Initialize PickRandomSpeed ->
    /// LoadReanim -> StartWalkAnim PickRandomSpeed + Rand(2), the branch sets phase=0xB,
    /// plays the primary run clip and calls PickRandomSpeed a third time. Only that
    /// third roll is kept. Previews and data-only vault actors with this false do not
    /// enter the branch or consume the extra roll; no actor id / legacy type is read.
    /// </summary>
    public bool EnterPreVaultOnSpawn { get; set; }

    /// <summary>Walk clip/_ground/speed helper data used after landing (pole-vaulter anim_walk).</summary>
    public WalkDefinition? PostVaultWalk { get; set; }

    /// <summary>
    /// Original DropPole prefixes hidden permanently on head loss and at the START of
    /// Zombie::MowDown (not at jump start: anim_jump frames 50..85 still draw the pole,
    /// source frames 86..92 and anim_walk have its tracks at f=-1).
    /// </summary>
    public List<string> DropPoleHidePrefixes { get; set; } = new();

    public string Evidence { get; set; } = string.Empty;

    /// <summary>ceil(frameCount / rate * 100): original aAnimDuration=179.1667, finishes on tick 180.</summary>
    [JsonIgnore]
    public int JumpDurationTicks => Math.Max(1, (int)MathF.Ceiling(JumpFrameCount * 100f / MathF.Max(1f, JumpRateFps)));
}

/// <summary>One normalized-time cue of the vault jump reanimation (data: vault.timedCues).</summary>
public sealed class VaultTimedCueDefinition
{
    /// <summary>Normalized mAnimTime threshold in (0,1), tested as [last, current) by ShouldTriggerTimedEvent.</summary>
    public float Time { get; set; }
    /// <summary>Cue routed through ActorContext.Cue -> runtime host -> shared-RNG Foley/audio path.</summary>
    public string Cue { get; set; } = string.Empty;
}

/// <summary>
/// Original Zombie::LoadReanim off-board idle: if Rand(4)>0 and anim_idle2 exists,
/// play anim_idle2 at 12..24 fps; otherwise anim_idle at 12..18 fps; random start time.
/// The same variants are used by preview and by a battle actor with AI disabled;
/// there is no preview-only animation.
/// </summary>
public sealed class IdleDefinition
{
    public string Animation { get; set; } = "anim_idle";
    public string VariantAnimation { get; set; } = "anim_idle2";
    public float VariantChance { get; set; } = 0.75f;
    public float AnimationRateMin { get; set; } = 12f;
    public float AnimationRateMax { get; set; } = 18f;
    public float VariantRateMin { get; set; } = 12f;
    public float VariantRateMax { get; set; } = 24f;
    public float StartTimeMax { get; set; } = 0.99f;
    public string Evidence { get; set; } = string.Empty;
}

/// <summary>
/// Newspaper zombie phase data: ordinary .23.. .37 reading walk comes from the walker; when the
/// shield reaches zero DropShield sets phase NEWSPAPER_MADDENING, plays anim_gasp
/// PLAY_ONCE_AND_HOLD at 8 fps and hides the paper. Once the gasp clip completes the zombie
/// enters NEWSPAPER_MAD, re-rolls PickRandomSpeed from .89.. .91 and walks/eats paperless.
/// </summary>
public sealed class NewspaperDefinition
{
    public float MadSpeedMin { get; set; } = 0.89f;
    public float MadSpeedMax { get; set; } = 0.91f;
    public string GaspAnimation { get; set; } = "anim_gasp";
    public int GaspFrameCount { get; set; } = 13;
    public float GaspRateFps { get; set; } = 8f;
    public int GaspBlendTicks { get; set; } = 10;
    /// <summary>Played when the gasp completes while CountZombiesOnScreen &lt;= RarrghMaxOnScreen.</summary>
    public string RarrghCue { get; set; } = "newspaper_rarrgh";
    public int RarrghMaxOnScreen { get; set; } = 10;
    public string MadHeadTrack { get; set; } = "anim_head1";
    public string MadHeadImageSymbol { get; set; } = string.Empty;
    public string MadHeadImageFile { get; set; } = string.Empty;
    /// <summary>v1.0.14 1051 Zombie::Animate 4876-4880: ZOMBIE_NEWSPAPER (like ZOMBIE_LADDER)
    /// uses aLeftHandTime=aRightHandTime=0.42; the equal values OR into ONE chew event per
    /// loop. Both reading anim_eat and MAD anim_eat_nopaper (24f @36fps) use the same list.
    /// Consumed by WalkerComponent.CheckEatTimedEvents.</summary>
    public List<float> EatTimedEvents { get; set; } = new() { 0.42f };
    public string Evidence { get; set; } = string.Empty;

    /// <summary>ceil(frames / fps * 100): 13 frames at 8 fps reach loopCount&gt;0 after 163 updates.</summary>
    [JsonIgnore]
    public int GaspTicks => Math.Max(1, (int)MathF.Ceiling(GaspFrameCount * 100f / MathF.Max(1f, GaspRateFps)));
}

public sealed class DancerFollowerSlotDefinition
{
    public int Slot { get; set; }
    public int RowOffset { get; set; }
    public float XOffset { get; set; }
}

/// <summary>
/// Lead dancer data: enters playing anim_moonwalk at its own fixed 24 fps ground velocity
/// with phase counter 300 + Rand(12), snaps with anim_point, summons up to four backups
/// (row -1 / +1 at the dancer's X, same row at X-100 / X+100), holds 200 ticks and then
/// alternates walking and the global 460-tick arm-raise dance cycle. All numbers are data.
/// </summary>
public sealed class DancerDefinition
{
    public int DelayMinTicks { get; set; } = 300;
    public int DelayJitterTicks { get; set; } = 12;
    /// <summary>Source mVelX during DANCING_IN; the intro gait itself is driven by IntroWalk.</summary>
    public float IntroVelocity { get; set; } = 0.5f;
    public WalkDefinition? IntroWalk { get; set; }
    public string SummonActorId { get; set; } = string.Empty;
    public List<DancerFollowerSlotDefinition> FollowerSlots { get; set; } = new();
    public string SnapAnimation { get; set; } = "anim_point";
    public int SnapFrameCount { get; set; } = 10;
    public float SnapRateFps { get; set; } = 24f;
    public int SnapBlendTicks { get; set; } = 20;
    public int HoldTicks { get; set; } = 200;
    public float MoveSpeed { get; set; } = 0.45f;
    public int RetryTicks { get; set; } = 100;
    public float RetryMaxX { get; set; } = 700f;
    public int RetryFrame { get; set; } = 12;
    public int DancerCueMaxOnScreen { get; set; } = 15;
    public string SummonCue { get; set; } = "dancer";
    public int DanceFrameTicks { get; set; } = 20;
    public int DanceFrameCount { get; set; } = 23;
    /// <summary>Global GetDancerFrame 0..11 keeps walking; 12..22 plays the arm-raise dance and stops walking.</summary>
    public int DanceWalkLastFrame { get; set; } = 11;
    public string RaiseAnimation { get; set; } = "anim_armraise";
    public float RaiseRateFps { get; set; } = 18f;
    public string Evidence { get; set; } = string.Empty;

    [JsonIgnore]
    public int SnapTicks => Math.Max(1, (int)MathF.Ceiling(SnapFrameCount * 100f / MathF.Max(1f, SnapRateFps)));
}

/// <summary>Backup dancer data: spawned only by the dancer summon (wave weight 0), rises 150 ticks from -200, then follows the global dance rhythm at .45.</summary>
public sealed class BackupDancerDefinition
{
    public int RiseTicks { get; set; } = 150;
    public float RiseStartAltitude { get; set; } = -200f;
    public float MoveSpeed { get; set; } = 0.45f;
    public int DanceFrameTicks { get; set; } = 20;
    public int DanceFrameCount { get; set; } = 23;
    public int DanceWalkLastFrame { get; set; } = 11;
    public string RaiseAnimation { get; set; } = "anim_armraise";
    public float RaiseRateFps { get; set; } = 18f;
    public string Evidence { get; set; } = string.Empty;
}

/// <summary>Data-driven Board::CanPlantAt placement flags. Never inferred from an actor/seed id.</summary>
public sealed class ActorPlacementDefinition
{
    /// <summary>true = plant only on a cell with a live gravestone (and no ordinary plant there).</summary>
    public bool RequiresGrave { get; set; }
    /// <summary>r116: true = only a water cell (BoardGeometry.IsWaterRow). Original Board::CanPlantAt
    /// SEED_LILYPAD/TANGLEKELP/SEASHROOM only-in-pool rule.</summary>
    public bool RequiresWater { get; set; }
    /// <summary>r116: true = this plant occupies the base layer of a water cell and hosts one
    /// ordinary top-layer plant (original PLANT_ORDER_LILYPAD / aUnderPlant = LilyPad).</summary>
    public bool IsAquaticBase { get; set; }
    /// <summary>r116: original CanPlantAt PLANTING_ONLY_ON_GROUND (SEED_POTATOMINE) — never on a water cell even on a LilyPad.</summary>
    public bool OnlyOnGround { get; set; }
    /// <summary>r118: original DisplayAdvice key when this aquatic plant is placed on a
    /// non-pool cell (PLANTING_ONLY_IN_POOL): e.g. ADVICE_LILYPAD_ON_WATER. Data only.</summary>
    public string NotInWaterAdviceKey { get; set; } = string.Empty;
    /// <summary>r118: original DisplayAdvice key when an OnlyOnGround plant is placed on a
    /// water cell (PLANTING_ONLY_ON_GROUND / PLANTING_NEEDS_GROUND): potato mine on lily pad
    /// (ADVICE_POTATO_MINE_ON_LILY) / spikeweed in pool (ADVICE_PLANTING_NEEDS_GROUND).</summary>
    public string OnlyOnGroundAdviceKey { get; set; } = string.Empty;
    /// <summary>r153 Board::CanPlantAt 2841-2844: a normal plant of this kind rejects a
    /// pumpkin shell in its cell (Cob Cannon).</summary>
    public bool BlocksPumpkin { get; set; }
    /// <summary>r153 Board::CanPlantAt 2823-2829: a normal plant of this kind lets a pumpkin
    /// shell be planted on water without a Lily Pad (Cattail).</summary>
    public bool HostsPumpkinWithoutLilypad { get; set; }
    /// <summary>W5 P_36 INSTANT_COFFEE: Plant::IsFlying true (Roof pot gate exemption; needs asleep target).</summary>
    public bool IsFlying { get; set; }
    /// <summary>R146 P0 generic upgrade relation (Plant::IsUpgradableTo): legacy seed id of the
    /// normal plant this seed replaces, e.g. REPEATER -> GATLING_PEA, MELON_PULT -> WINTER_MELON.
    /// Empty = not an upgrade. Cattail/Cob special placement rules remain outside this field.</summary>
    public string UpgradeFrom { get; set; } = string.Empty;
    /// <summary>R147 P44 CATTAIL: upgrade target is the water under-plant (LilyPad) rather
    /// than the normal plant slot. upgradeFrom must still equal that under definition's id.</summary>
    public bool UpgradesUnderPlant { get; set; }
    /// <summary>R147 correction: only source Gloom-shroom inherits the Fume base's asleep /
    /// wake counter on upgrade. Other upgrade plants start awake (GoldMagnet is not nocturnal).</summary>
    public bool InheritSleepOnUpgrade { get; set; }
    /// <summary>R148 P48 COB_CANNON: upgrade consumes an adjacent normal base at this grid
    /// offset (columns +1) in addition to the clicked left column's base. 0 = ordinary single base.</summary>
    public int UpgradePartnerOffsetX { get; set; }
}

/// <summary>Original Plant::GetPlantRect horizontal span relative to the plant mX
/// (Plant.cpp 5138-5158). Width is the source mWidth-derived value: TALLNUT 80, PUMPKIN
/// 120-20=100, default 80-20=60.</summary>
public sealed class PlantRectDefinition
{
    public float Left { get; set; } = 10f;
    public float Width { get; set; } = 60f;
    public float Height { get; set; } = 80f;
    public string Evidence { get; set; } = string.Empty;
}

/// <summary>r54 generic zombie melee geometry: original Zombie mWidth + mZombieRect (body target) +
/// mZombieAttackRect (own bite reach), x coordinates in the unmirrored sprite frame. Football
/// overrides only its body rect (50,57); every other 2-x zombie keeps the defaults.</summary>
/// <summary>
/// r116 3-8 Z_15 DOLPHIN_RIDER_ZOMBIE contract (PvZ-Portable Zombie.cpp UpdateZombieDolphinRider
/// 1817-1936, Initialize 402-412, UpdateZombiePool 3267-3283, UpdateZombieWalking 4120-4154,
/// PickRandomSpeed 1213-1217, GetDrawPos 6028-6093, PlayDeathAnim 8918-8922). All numbers live in
/// actors.json; the component never reads an actor/legacy/level id.
/// </summary>
public sealed class DolphinRiderDefinition
{
    /// <summary>anim_walkdolphin _ground definition (on land with the dolphin / rising OUT_OF_POOL).</summary>
    public WalkDefinition WalkDolphin { get; set; } = new();
    /// <summary>anim_walk _ground definition (WALKING_WITHOUT_DOLPHIN after the OUT_OF_POOL exit).</summary>
    public WalkDefinition WalkWithout { get; set; } = new();
    public float EnterPoolMinX { get; set; } = 700f;
    public float EnterPoolMaxX { get; set; } = 720f;
    public string JumpInPoolAnimation { get; set; } = "anim_jumpinpool";
    public int JumpInPoolFrames { get; set; } = 45;
    public float JumpInPoolRateFps { get; set; } = 16f;
    public float JumpInPoolSplashTime { get; set; } = 0.56f;
    public float JumpInPoolSplashOffsetX { get; set; } = -83f;
    public float JumpInPoolSplashOffsetY { get; set; } = 73f;
    /// <summary>r118 residual-b B-01: REANIM_SPLASH OverrideScale(1.2, 0.8) at timed event 0.56.</summary>
    public float JumpInPoolSplashScaleX { get; set; } = 1.2f;
    public float JumpInPoolSplashScaleY { get; set; } = 0.8f;
    public float JumpInPoolParticleOffsetX { get; set; } = -46f;
    public float JumpInPoolParticleOffsetY { get; set; } = 115f;
    public string JumpInPoolSplashParticle { get; set; } = "planting_pool";
    public string JumpInPoolSplashCue { get; set; } = "zombie_entering_water";
    public float MountShiftX { get; set; } = -70f;
    public string RideAnimation { get; set; } = "anim_ride";
    public int RideFrames { get; set; } = 5;
    public float RideRateFps { get; set; } = 12f;
    public float RideAttackLeft { get; set; } = -29f;
    public float RideAttackWidth { get; set; } = 70f;
    public float RideExitMaxX { get; set; } = 10f;
    public float ExitAltitude { get; set; } = -40f;
    public float OutOfPoolAltitudeStep { get; set; } = 1f;
    public float WalkExitMaxX { get; set; } = 10f;
    public float WalkExitBackwardsMinX { get; set; } = 680f;
    public float WalkSpeedMin { get; set; } = 0.89f;
    public float WalkSpeedMax { get; set; } = 0.91f;
    public float PoolWalkSpeedMin { get; set; } = 0.23f;
    public float PoolWalkSpeedMax { get; set; } = 0.37f;
    public string ExitSplashParticle { get; set; } = "planting_pool";
    public float ExitSplashOffsetX { get; set; } = 23f;
    public float ExitSplashOffsetY { get; set; } = 78f;
    /// <summary>r118 residual-b B-01: PoolSplash(false) REANIM_SPLASH OverrideScale(0.8, 0.8).</summary>
    public float ExitSplashScaleX { get; set; } = 0.8f;
    public float ExitSplashScaleY { get; set; } = 0.8f;
    public float ExitSplashParticleOffsetX { get; set; } = 60f;
    public float ExitSplashParticleOffsetY { get; set; } = 120f;
    public string ExitCue { get; set; } = "plant_water";
    public string JumpAnimation { get; set; } = "anim_dolphinjump";
    public int JumpFrames { get; set; } = 23;
    public float JumpRateFps { get; set; } = 10f;
    public int JumpTicks { get; set; } = 120;
    public float JumpSpeed { get; set; } = 0.5f;
    public float JumpAltitudeMax { get; set; } = 10f;
    public float JumpSplashTime { get; set; } = 0.49f;
    public float JumpSplashOffsetX { get; set; } = -63f;
    public float JumpSplashOffsetY { get; set; } = 73f;
    /// <summary>r118 residual-b B-01: timed event 0.49 REANIM_SPLASH OverrideScale(1.2, 0.8).</summary>
    public float JumpSplashScaleX { get; set; } = 1.2f;
    public float JumpSplashScaleY { get; set; } = 0.8f;
    public float JumpParticleOffsetX { get; set; } = -26f;
    public float JumpParticleOffsetY { get; set; } = 115f;
    public string JumpSplashParticle { get; set; } = "planting_pool";
    public string JumpCue { get; set; } = "dolphin_before_jumping";
    public string JumpSplashCue { get; set; } = "zombie_entering_water";
    public float LandShiftX { get; set; } = 94f;
    public float LandAttackLeft { get; set; } = 30f;
    public float LandAttackWidth { get; set; } = 30f;
    public float LandBodyLeft { get; set; } = 20f;
    public float LandBodyWidth { get; set; } = 42f;
    public string LandWalkAnimation { get; set; } = "anim_swim";
    public string Evidence { get; set; } = string.Empty;
}

public sealed class ZombieMeleeRectDefinition
{
    public float Width { get; set; } = 120f;
    public float BodyLeft { get; set; } = 36f;
    public float BodyWidth { get; set; } = 42f;
    /// <summary>R151 F-09: real GetZombieRect height (ordinary115, Gargantuar154, Zamboni/Catapult140).
    /// Previously AoE always used115 despite data-specific widths/top.</summary>
    public float BodyHeight { get; set; } = 115f;
    /// <summary>Source mZombieRect.mY top (0 for ordinary; Balloon 30). Used by Starfruit targeting.</summary>
    public float BodyTop { get; set; }
    public float AttackLeft { get; set; } = 50f;
    public float AttackWidth { get; set; } = 20f;
    /// <summary>r116 3-2 Squash damage threshold vs this zombie's body rect: source Plant::DoSquashDamage
    /// uses -20 for ZOMBIE_FOOTBALL and 0 for every other type. Declared as data, never by id.</summary>
    public float SquashOverlapThreshold { get; set; }
    /// <summary>r116 3-2 Squash target-facing inset from Plant::FindSquashTarget. Source uses 60 px for
    /// FOOTBALL (also for the vault/dolphin cases handled by SquashComponent.vaultTargetShift).</summary>
    public float SquashTargetShift { get; set; }
}

public sealed class ComponentDefinition
{
    public string Type { get; set; } = string.Empty;

    [JsonPropertyName("params")]
    public Dictionary<string, JsonElement> Parameters { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    public bool TryGet(string name, out JsonElement value) =>
        Parameters.TryGetValue(name, out value);

    public int GetInt(string name, int fallback) =>
        TryGet(name, out var value) && value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out var n) ? n : fallback;

    public float GetFloat(string name, float fallback) =>
        TryGet(name, out var value) && value.ValueKind == JsonValueKind.Number && value.TryGetSingle(out var n) ? n : fallback;

    public bool GetBool(string name, bool fallback) =>
        TryGet(name, out var value) && value.ValueKind is JsonValueKind.True or JsonValueKind.False ? value.GetBoolean() : fallback;

    public string GetString(string name, string fallback) =>
        TryGet(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() ?? fallback : fallback;

    /// <summary>Reads an optional JSON array of strings (e.g. fuseExplosion.detonationCues).</summary>
    public List<string> GetStringList(string name)
    {
        var list = new List<string>();
        if (!TryGet(name, out var value) || value.ValueKind != JsonValueKind.Array)
            return list;
        foreach (var item in value.EnumerateArray())
        {
            if (item.ValueKind == JsonValueKind.String && item.GetString() is { Length: > 0 } text)
                list.Add(text);
        }
        return list;
    }

    /// <summary>Reads an optional JSON array of integers (e.g. meleeConsume.biteResistantLegacyIndices).</summary>
    public List<int> GetIntList(string name)
    {
        var list = new List<int>();
        if (!TryGet(name, out var value) || value.ValueKind != JsonValueKind.Array)
            return list;
        foreach (var item in value.EnumerateArray())
        {
            if (item.ValueKind == JsonValueKind.Number && item.TryGetInt32(out var n))
                list.Add(n);
        }
        return list;
    }
}

public sealed class ProjectileDefinition
{
    public string Id { get; set; } = string.Empty;
    public int Damage { get; set; }
    public float Speed { get; set; } = 3.33f;
    public float HitRadius { get; set; } = 30f;
    /// <summary>Data mirror of the original right-hand CheckForCollision bound (Projectile.cpp:274 /
    /// 0x46ce9d: mPosX &gt; WIDE_BOARD_WIDTH=800). r118: the live gate is the host's real-view
    /// ProjectileDespawnWindow (LevelRuntime.ProjectileWindow; 4:3 stays exactly 800, 16:9 is
    /// visible world right + 50 = 983); this catalog value stays the original 800 mirror for
    /// data/debug consumers and is not read by the runtime.</summary>
    public float MaxX { get; set; } = 800f;

    /// <summary>r60 original ProjectileMotion family selector. Straight (default) = MOTION_STRAIGHT;
    /// Puff = MOTION_PUFF (age-75 death before collision). r61: physical motion only — the sprite /
    /// collision body / splat / shadow family is the independent Family property below.</summary>
    public ProjectileMotionKind Motion { get; set; } = ProjectileMotionKind.Straight;
    /// <summary>r61 original ProjectileType sprite/body family, independent of Motion (default Pea).
    /// Spore = PROJECTILE_PUFF: plain 40x40 rect, no ground shadow, PuffSplat, static scaled
    /// puff1 draw + PuffShroomTrail. Puff-shroom/Sea-shroom pair it with MOTION_PUFF, while
    /// Scaredy-shroom pairs the same body with MOTION_STRAIGHT (Plant.cpp:4510-4513,4740-4743).</summary>
    public ProjectileFamily Family { get; set; } = ProjectileFamily.Pea;
    /// <summary>v1.0.21 ZOMBIE_PEA: collides with living plants on its row
    /// (Projectile::FindCollisionTargetPlant) instead of zombie bodies. Skips the low plants
    /// listed in LevelRuntime.UpdateProjectiles; deals 20 damage, plays FOLEY_SPLAT and spawns
    /// PARTICLE_PEA_SPLAT at (mPosX-3, mPosY+17). Never set on plant projectiles.</summary>
    public bool AttacksPlants { get; set; }

    /// <summary>r60 particles.json system attached as the flying trail (Puff: puff_shroom_trail).
    /// The runtime creates one system at (spawnX+13, spawnY+13), follows the projectile and
    /// triggers its FadeOut cross-fade in Projectile::Die. Empty = no trail.</summary>
    public string TrailParticle { get; set; } = string.Empty;
    /// <summary>Trail attachment offset from the projectile mPos (original AttachParticle(13,13)).</summary>
    public float TrailOffsetX { get; set; } = 13f;
    public float TrailOffsetY { get; set; } = 13f;

    /// <summary>Original Plant::GetDamageRangeFlags carried on Projectile::mDamageRangeFlags.
    /// PEA/SNOW_PEA = 1 (ground), PUFF = 9 (ground|dog; r61: Puff/Sea only), SCAREDY_PUFF = 1
    /// (Plant::GetDamageRangeFlags 605-640 has no Scaredy case → default 1); only bit4 OffGround
    /// hits a Vaulting zombie. JSON key: damageRangeFlags.</summary>
    [JsonPropertyName("damageRangeFlags")]
    public DamageRangeFlags RangeFlags { get; set; } = DamageRangeFlags.Ground;

    /// <summary>Snow pea: original ChilledTicks=1000, speed x0.4.</summary>
    public int ChillTicks { get; set; }
    public float ChillSpeedFactor { get; set; } = 1f;
    /// <summary>
    /// r39: maximum age in 100 Hz ticks before the projectile expires (original
    /// Projectile::CheckForCollision: MOTION_PUFF &amp;&amp; mProjectileAge &gt;= 75 → Die()).
    /// 0 = no age limit (straight family); PUFF declares 75 → 75*3.33 ≈ 250 px (about 4 tiles)
    /// short range. r61: SCAREDY_PUFF (Motion=Straight) declares 0 and expires only at board bounds.
    /// </summary>
    public int MaxAgeTicks { get; set; }
    public int SplashDamage { get; set; }
    public float SplashRadiusX { get; set; }
    public float SplashRadiusY { get; set; }
    // r116 3-8 FIRE_PEA (PROJECTILE_FIREBALL): DoSplashDamage 477-490 / IsZombieHitBySplash 428-460 /
    // DoImpact 825-940. Values are read from the FIRE_PEA definition; PEA/SNOW_PEA keep zeros/empty.
    public int MaxSplashDamage { get; set; }
    public float FireReanimOffsetX { get; set; } = -25f;
    public float FireReanimOffsetY { get; set; } = -25f;
    public float FireReanimRateMin { get; set; } = 50f;
    public float FireReanimRateMax { get; set; } = 80f;
    public string ImpactCue { get; set; } = string.Empty;
    public string ImpactReanim { get; set; } = string.Empty;
    public float ImpactReanimTime { get; set; }
    public float ImpactReanimRateFps { get; set; } = 24f;
    /// <summary>r118 residual-b B-06: Reanimation::mFrameCount of the impact reanim = its definition
    /// timelineFrames (JalapenoFire.json format.timelineFrames=13). Drives mAnimTime advance and
    /// the REANIM_PLAY_ONCE GetFrameTime position mAnimTime*(mFrameCount-1).</summary>
    public int ImpactReanimFrames { get; set; } = 13;
    public float ImpactReanimOffsetX { get; set; } = 38f;
    public float ImpactReanimOffsetY { get; set; } = -20f;
    public float ImpactReanimScaleX { get; set; } = 1f;
    public float ImpactReanimScaleY { get; set; } = 1f;
    public bool ClearColdOnHit { get; set; }

    public string Image { get; set; } = string.Empty;
    /// <summary>R106 Projectile::Draw 1013-1024: KERNEL aScale .95, BUTTER .8, default1.
    /// Presentation scales around the native cel centre; collision rect is unchanged.</summary>
    public float DrawScale { get; set; } = 1f;
    /// <summary>Hex sRGB with alpha last: #RRGGBBAA. Empty/white = untinted.</summary>
    public string Tint { get; set; } = "#FFFFFFFF";
    /// <summary>
    /// AudioDirector cues emitted when the shooter releases this projectile. Original
    /// Plant::Fire (EN 1.0.0.1051 0x466e00): FOLEY_THROW then FOLEY_SNOW_PEA_SPARKLES
    /// for seed 5 (Snow Pea); ordinary pea only throws. Empty = generic shoot fallback.
    /// </summary>
    public List<string> FireCues { get; set; } = new();
    /// <summary>First-application chill foley cue (Zombie::ApplyChill 0x530950 → FOLEY_FROZEN only when old count == 0).</summary>
    public string ChillCue { get; set; } = string.Empty;
    public string Reanim { get; set; } = string.Empty;
    public string Animation { get; set; } = string.Empty;
    public string Evidence { get; set; } = string.Empty;

    // W5 P_33 CABBAGE-PULT MOTION_LOBBED (Projectile.cpp 511-640, 1075-1152, Plant.cpp 4682-4723).
    /// <summary>UpdateLobMotion 545-565: Cabbage/Kernel minimum Z after age 20 = -30.</summary>
    public float LobbedMinCollisionZ { get; set; } = -30f;
    /// <summary>UpdateLobMotion 588-593: aGroundZ = 80.</summary>
    public float LobbedGroundZ { get; set; } = 80f;
    /// <summary>ProjectileInitialize 104-107: mRotation = -7*PI/25, RandRangeFloat(-.08,-.02).</summary>
    public float LobbedRotationStart { get; set; } = -7f * MathF.PI / 25f;
    public float LobbedRotationSpeedMin { get; set; } = -0.08f;
    public float LobbedRotationSpeedMax { get; set; } = -0.02f;
    /// <summary>DrawShadow 1119-1127: +3 x, +10 y, scale 1.6; 1145-1149 lob depth shrink.</summary>
    public float LobbedShadowOffsetX { get; set; } = 3f;
    public float LobbedShadowOffsetY { get; set; } = 10f;
    public float LobbedShadowScale { get; set; } = 1.6f;
    /// <summary>R151 D1: extra horizontal shadow stretch (COBBIG source aStretch=3);
    /// multiplies ScaleX only. Other lobbed projectiles default1.</summary>
    public float LobbedShadowStretch { get; set; } = 1f;
    /// <summary>Plant::Fire 4720-4723: mVelX = rangeX/120, mVelZ = rangeY/120 - 7, mAccZ = 0.115.</summary>
    public float LobbedAccelerationZ { get; set; } = 0.115f;
    public float LobbedRangeDivisorTicks { get; set; } = 120f;
    public float LobbedMinRangeX { get; set; } = 40f;
    public float LobbedVelocityZBase { get; set; } = -7f;
}

/// <summary>
/// Generic health-threshold appearance contract (r24). Original evidence: Plant::AnimateNuts
/// (EN 1.0.0.1051 0x464480, work/pvz_research/rebuild/source-13-14-evidence/ghidra_s1314_plant2.txt:329-404):
/// while health &lt; max*2/3 the body track "anim_face" is overridden with CRACKED1, at
/// health &lt; max/3 with CRACKED2; each override CHANGE emits one WALLNUT_EAT_LARGE particle
/// at (mX+40, mY+10, renderOrder+4). While mRecentlyEatenCountdown &gt; 0 the body reanim runs
/// at 0.1 fps; when it resumes (rate &lt; 1.0) RandRangeFloat(10,15) is rolled.
/// Presentation only reads Definition.HealthStages and the live State.Health; no actor,
/// legacy-id or level-id branch exists.
/// </summary>
public sealed class HealthStagesDefinition
{
    /// <summary>Most-damaged stage first (the original checks &lt; max/3 before &lt; max*2/3).</summary>
    public List<HealthStageDefinition> Stages { get; set; } = new();

    /// <summary>AnimateNuts body rate while RecentlyEatenCountdown &gt; 0 (original 0.1 fps). 0 = disabled.</summary>
    public float EatenAnimationRateFps { get; set; }

    /// <summary>Rate range rolled when the eaten slowdown ends (original RandRangeFloat(10,15) for Wall-nut).</summary>
    public float ResumeAnimationRateMin { get; set; }
    public float ResumeAnimationRateMax { get; set; }

    /// <summary>
    /// r116 3-9 (PvZ-Portable Plant.cpp DoBlink 3034-3036): while the body currently shows the
    /// most-damaged (first, lowest-threshold) stage override, DoBlink returns right after its
    /// unconditional 400 + Rand(400) pre-roll: no nut-family 1000 + Rand(1000) repeat re-roll
    /// and no blink clip/roll. TALL_NUT declares this for anim_idle == CRACKED2. False = off.
    /// </summary>
    public bool BlockBlinkInLastStage { get; set; }

    public string Evidence { get; set; } = string.Empty;

    public HealthStageDefinition? StageFor(int health, int maxHealth)
    {
        if (maxHealth <= 0)
            return null;
        foreach (var stage in Stages)
        {
            if (stage.Matches(health, maxHealth))
                return stage;
        }
        return null;
    }
}

public sealed class HealthStageDefinition
{
    public string Id { get; set; } = string.Empty;

    /// <summary>health &lt; (maxHealth * numerator) / denominator, integer division as in the original.</summary>
    public int HealthBelowNumerator { get; set; }
    public int HealthBelowDenominator { get; set; } = 1;

    /// <summary>Body reanim track whose image is overridden while this stage is active ("anim_face").</summary>
    public string Track { get; set; } = string.Empty;

    /// <summary>Reanim image symbol passed to SetImageOverride (IMAGE_REANIM_WALLNUT_CRACKED1/2).</summary>
    public string ImageSymbol { get; set; } = string.Empty;

    /// <summary>Image file relative to the reanim asset root, registered via RegisterImageAlias when not in the stock images map.</summary>
    public string ImageFile { get; set; } = string.Empty;

    /// <summary>Particle system name in particles.json emitted once on entering this stage (wallnut_eat_large).</summary>
    public string Particle { get; set; } = string.Empty;
    public float ParticleOffsetX { get; set; }
    public float ParticleOffsetY { get; set; }
    /// <summary>ZIndex added to State.Row*10 for the stage particle (original renderOrder + 4).</summary>
    public int ParticleZOffset { get; set; }

    /// <summary>Optional cue on entering this stage (AudioDirector cue name).</summary>
    public string SoundCue { get; set; } = string.Empty;

    /// <summary>
    /// r167 v1.0.7: Plant::AnimateGarlic 3163-3169 does AssignRenderGroupToPrefix("Garlic_stem",
    /// RENDER_GROUP_HIDDEN) when the most-damaged anim_face override is BODY3. The hidden
    /// flag is never reset by AnimateGarlic, so hiding is persistent once this stage fires.
    /// Each entry is a track-name prefix passed to ActorSprite.HideTracksWithPrefix.
    /// </summary>
    public List<string> HideTrackPrefixes { get; set; } = new();

    public string Evidence { get; set; } = string.Empty;

    public bool Matches(int health, int maxHealth) =>
        maxHealth > 0 && HealthBelowDenominator > 0 &&
        health < ((long)maxHealth * HealthBelowNumerator) / HealthBelowDenominator;
}

/// <summary>
/// Feedback of the chewed actor (r24). Zombie::AnimateChewSound / AnimateChewEffect
/// (PvZ-Portable Zombie.cpp:4830-4936; source-13-14): when the chew target is a Wall-nut the
/// eat timed events (eat reanim normalized .14/.68) play FOLEY_CHOMP_SOFT and spawn
/// PARTICLE_WALLNUT_EAT_SMALL at the eater's mouth (mPosX+37, mPosY+40+bodyY). The target's
/// data selects both; null keeps the default "chomp" cue and no particle.
/// </summary>
public sealed class ChewFeedbackDefinition
{
    /// <summary>AudioDirector cue name played at each chew timed event (FOLEY_CHOMP_SOFT → "chomp_soft").</summary>
    public string SoundCue { get; set; } = "chomp";

    /// <summary>Particle system name in particles.json (wallnut_eat_small). Empty = no particle.</summary>
    public string Particle { get; set; } = string.Empty;

    /// <summary>Emitter position relative to the EATING zombie's actor origin.</summary>
    public float EmitterOffsetX { get; set; }
    public float EmitterOffsetY { get; set; }

    /// <summary>ZIndex of the particle relative to the eating zombie's parent (RENDER_LAYER_PROJECTILE mapping = 44).</summary>
    public int ParticleZIndex { get; set; }

    public string Evidence { get; set; } = string.Empty;
}

/// <summary>
/// Idle blink contract (r24-blink). Evidence: Plant::PlantInitialize (GOTY Plant.cpp:289-305:
/// Wall-nut/Tall-nut mBlinkCountdown = 1000 + Rand(1000)), Plant::UpdateBlink
/// (GOTY Plant.cpp:3067-3089: decrement countdown; at 0 DoBlink; end when the blink reanim's
/// loop count is reached; asleep freezes the countdown), Plant::DoBlink (GOTY :3015-3050;
/// EN 1.0.0.1051 0x464230 / ghidra_s1314_plant2.txt:228-269) and Plant::AttachBlinkAnim
/// (EN FUN_00463f30 / ghidra_s1314_plants.txt:4045-4158). DoBlink first assigns
/// 400 + Rand(400), then for the nut family 1000 + Rand(1000); hit = Rand(10):
/// hit &lt; 1 &amp;&amp; anim_blink_twitch exists → twitch, else hit &lt; 7 → twice, else thrice. The
/// attached reanim plays the clip once at 15 fps (PLAY_ONCE_FULL_LAST_FRAME_AND_HOLD) on the
/// body track "anim_face", and the body's "anim_eye" prefix is hidden while it runs.
/// </summary>
public sealed class BlinkDefinition
{
    /// <summary>Blink clip playback rate in fps (original 15.0; the body keeps its own rate).</summary>
    public float RateFps { get; set; } = 15f;

    /// <summary>
    /// r57 / R56-A02: declared by every plant with a body reanim. PlantInitialize (EN 1.0.0.1051
    /// 0x45db60, ghidra_r21_plantall.txt:865-866; GOTY Plant.cpp:184) always assigns
    /// mBlinkCountdown = 400 + Rand(400) inside the body-reanim branch, before the launch-counter
    /// roll and the switch. Clips may be empty: the countdown still drives the shared board RNG
    /// (DoBlink 0x464230's 400 + Rand(400)) even when this rev renders no blink overlay for that
    /// species. All counts live on the simulation clock (ActorInstance) and are rolled from the
    /// shared board RNG; presentation only reads them. Generic initial countdown = 400 + Rand(400).
    /// </summary>
    public int InitialDelayMinTicks { get; set; } = 400;
    public int InitialDelayJitterTicks { get; set; } = 400;

    /// <summary>
    /// PlantInitialize switch override for the nut family (WALLNUT/TALLNUT/EXPLODE_O_NUT/
    /// GIANT_WALLNUT: 1000 + Rand(1000), local lines 1164-1165 / GOTY :289-305). It runs after
    /// the generic 400 + Rand(400) draw, so both tokens are consumed. 0 = no override.
    /// </summary>
    public int InitialOverrideMinTicks { get; set; }
    public int InitialOverrideJitterTicks { get; set; }

    /// <summary>DoBlink always draws 400 + Rand(400) first, even when the nut-family override follows.</summary>
    public int PreRollMinTicks { get; set; } = 400;
    public int PreRollJitterTicks { get; set; } = 400;

    /// <summary>
    /// Second DoBlink countdown assigned for the nut family: 1000 + Rand(1000). Runs only when
    /// the plant is awake, not shooting, on the ground and (for the mine) armed. 0 = no override
    /// (plain plants keep the 400 + Rand(400) pre-roll).
    /// </summary>
    public int RepeatDelayMinTicks { get; set; }
    public int RepeatDelayJitterTicks { get; set; }

    /// <summary>
    /// UpdatePotato rise-complete (EN 0x45fc70 ghidra_r21_plantall.txt:2251-2253; GOTY
    /// Plant.cpp:1178): after entering STATE_POTATO_ARMED, mBlinkCountdown = 400 + Rand(4000).
    /// 0 = not a mine.
    /// </summary>
    public int ArmedDelayMinTicks { get; set; }
    public int ArmedDelayJitterTicks { get; set; }

    /// <summary>Body reanim track the blink overlay attaches to (original "anim_face").</summary>
    public string AttachTrack { get; set; } = "anim_face";

    /// <summary>
    /// r58: host reanim the blink overlay attaches to. "body" = default AttachBlinkAnim branch
    /// (aAnimToAttach = body; anim_face then anim_idle fallback). "head" = pea-family branch
    /// (the head reanim attached at body anim_stem/anim_idle; its anim_face carries the blink).
    /// Data-driven only: no actor/legacy id is consulted.
    /// </summary>
    public string AttachTo { get; set; } = "body";

    /// <summary>
    /// r59: host reanim mFrameBasePose for the attached blink overlay's base-pose inverse
    /// (Reanimation::GetTrackBasePoseMatrix, Reanimator.cpp:1000-1012: explicit frame when >= 0,
    /// else the host's current animation start mFrameStart). Original Plant::PlantInitialize
    /// sets aBodyReanim->mFrameBasePose = 6 only for Sun-shroom (EN 0x45db60 switch tail,
    /// GOTY Plant.cpp:372-376), so its body-attached blink is based on global frame 6 for both
    /// SMALL anim_idle[5..16] and BIG anim_bigidle[39..50]/anim_bigsleep[51..62]. Every other
    /// plant leaves the original default -1 (Potato Mine anim_armed start 20, pea-family head
    /// reanim anim_head_idle start, etc.). Data-driven: presentation never consults actor ids.
    /// </summary>
    public int BasePoseFrame { get; set; } = -1;

    /// <summary>Track-name prefix hidden on the body while blinking (original "anim_eye"; Wallnut.json has none).</summary>
    public string HideTrackPrefix { get; set; } = "anim_eye";

    /// <summary>
    /// r58: original AttachBlinkAnim clip-selection roll range. 0 = no RNG draw: the single
    /// declared clip plays deterministically (plain anim_blink plants). &gt; 0 = one shared
    /// Rand(ClipRoll) draw selects a clip by Weight buckets: nut family Rand(10) weights
    /// 1/6/3; Three-peater Rand(3) heads. The draw happens after the DoBlink countdown draws
    /// and only when the same guards as the original passed. The sum of weights must equal
    /// ClipRoll when ClipRoll &gt; 0.
    /// </summary>
    public int ClipRoll { get; set; }

    /// <summary>Blink clips; with ClipRoll &gt; 0 weights are the original Rand buckets (twitch 1, twice 6, thrice 3).</summary>
    public List<BlinkClipDefinition> Clips { get; set; } = new();

    public string Evidence { get; set; } = string.Empty;
}

public sealed class BlinkClipDefinition
{
    /// <summary>Reanim animation name, e.g. anim_blink_twice (Wallnut frames 23..29).</summary>
    public string Animation { get; set; } = string.Empty;

    /// <summary>Weight out of the original Rand(10) roll: twitch 1, twice 6, thrice 3.</summary>
    public int Weight { get; set; } = 1;

    /// <summary>
    /// Frame count of the clip in the body reanim (Wallnut: twitch 5, twice 7, thrice 11).
    /// The simulation-owned blink clock (PlantBlinkState) derives the original
    /// PLAY_ONCE_FULL_LAST_FRAME_AND_HOLD duration ceil(frames / RateFps * 100) from it.
    /// </summary>
    public int Frames { get; set; }

    /// <summary>R146 P42 TWIN_SUNFLOWER: optional per-clip host track override (anim_blink on
    /// anim_face, anim_blink2 on anim_face2). Empty = use BlinkDefinition.AttachTrack.</summary>
    public string AttachTrack { get; set; } = string.Empty;
}

/// <summary>
/// Plant::PlantInitialize body-reanim animation-rate contract (r57 / R56-A01). See
/// ActorDefinition.BodyRate. InitialMin/Max = RandRangeFloat(10,15) for every plant that has a
/// body reanim (the generic first token; seed-packet/preview plants are not Plant objects and
/// draw nothing). OverrideMin/Max = the later pea-family switch draw RandRangeFloat(15,20).
/// FixedFps &gt; 0 = constant switch assignment after the generic draw (Potato Mine 12 fps).
/// </summary>
public sealed class PlantBodyRateDefinition
{
    public float InitialMinFps { get; set; } = 10f;
    public float InitialMaxFps { get; set; } = 15f;
    public float? OverrideMinFps { get; set; }
    public float? OverrideMaxFps { get; set; }
    public float FixedFps { get; set; }
    public string Evidence { get; set; } = string.Empty;
}

/// <summary>
/// r59 / R57-A04 Plant::SetSleeping data. The sleep reanim (original REANIM_SLEEPING,
/// reanim/Z.reanim) is spawned at logical (X+ReanimOffsetX, Y+ReanimOffsetY) with
/// ZIndex+ReanimZOffset, loop animation SleepReanimAnimation, animRate =
/// RandRangeFloat(ReanimRateMinFps,ReanimRateMaxFps) and mAnimTime =
/// RandRangeFloat(ReanimStartTimeMin,ReanimStartTimeMax). The body switches to
/// SleepAnimation while keeping its rolled PlantInitialize rate when HasSleepTrack; otherwise
/// NoSleepTrackRateFps (1.0) is assigned and the wake roll uses WakeRateMin/Max if the rate
/// is below WakeRateThresholdFps. Values are per-plant data; code contains no id special cases.
/// </summary>
public sealed class PlantSleepDefinition
{
    public string SleepAnimation { get; set; } = "anim_sleep";
    public string IdleAnimation { get; set; } = "anim_idle";
    /// <summary>Reanim asset stem loaded for the Zzz overlay (original REANIM_SLEEPING = reanim/Z.reanim).</summary>
    public string SleepReanim { get; set; } = "Z";
    /// <summary>Animation inside SleepReanim. Z.reanim has no anim_* tracks; loader adds anim_all.</summary>
    public string SleepReanimAnimation { get; set; } = "anim_all";
    public float ReanimOffsetX { get; set; } = 50f;
    public float ReanimOffsetY { get; set; } = 40f;
    /// <summary>Original AddReanimation(..., mRenderOrder + 2, REANIM_SLEEPING).</summary>
    public int ReanimZOffset { get; set; } = 2;
    public float ReanimRateMinFps { get; set; } = 6f;
    public float ReanimRateMaxFps { get; set; } = 8f;
    public float ReanimStartTimeMin { get; set; }
    public float ReanimStartTimeMax { get; set; } = 0.9f;
    /// <summary>False only for a body without anim_sleep: SetSleeping pins mAnimRate to this.</summary>
    public bool HasSleepTrack { get; set; } = true;
    public float NoSleepTrackRateFps { get; set; } = 1f;
    public float WakeRateThresholdFps { get; set; } = 2f;
    public float WakeRateMinFps { get; set; } = 10f;
    public float WakeRateMaxFps { get; set; } = 15f;
    public string Evidence { get; set; } = string.Empty;
}

/// <summary>
/// r58 / PlantInitialize switch-tail jitter. Local EN 0x45db60 ghidra_r21_plantall.txt:1032-1062;
/// GOTY Plant.cpp:372-400:
///   SEED_SUNSHROOM:  mX += Rand(10) - 5; mY += Rand(10) - 5;
///   SEED_PUFFSHROOM / SEED_SEASHROOM: mX += Rand(10) - 5; mY += Rand(6) - 3;
/// Both draws happen only when IsInPlay() (not a seed-packet preview) and after the body-rate,
/// blink and component launch/timer draws. Data stores the Rand argument + offset per axis.
/// </summary>
public sealed class PlantInitializeJitterDefinition
{
    /// <summary>Sexy::Rand argument for X (Puff/Sun-shroom 10). 0 skips the X draw.</summary>
    public int XRandomRange { get; set; }
    /// <summary>Added after Rand(xRandomRange): Puff/Sun-shroom -5.</summary>
    public float XOffset { get; set; }
    /// <summary>Sexy::Rand argument for Y (Puff 6, Sun-shroom 10). 0 skips the Y draw.</summary>
    public int YRandomRange { get; set; }
    /// <summary>Added after Rand(yRandomRange): Puff -3, Sun-shroom -5.</summary>
    public float YOffset { get; set; }
    public string Evidence { get; set; } = string.Empty;
}

/// <summary>
/// r58 / Plant::Animate top-of-tick body shake (EN 0x464db0 ghidra_r21_plantall.txt:5347-5352;
/// GOTY Plant.cpp:3420-3426): for CHERRYBOMB / JALAPENO each tick draws
///   mShakeOffsetX = RandRangeFloat(minX,maxX); mShakeOffsetY = RandRangeFloat(minY,maxY);
/// before countdowns / AnimateNuts / UpdateBlink / UpdateReanim. Values are -1..1 in vanilla.
/// </summary>
public sealed class PlantAnimateShakeDefinition
{
    public float MinX { get; set; } = -1f;
    public float MaxX { get; set; } = 1f;
    public float MinY { get; set; } = -1f;
    public float MaxY { get; set; } = 1f;
    public string Evidence { get; set; } = string.Empty;
}

/// <summary>
/// Per-zombie Foley overrides (actors.json "audio"). Absent block or null fields keep the
/// ordinary Z_01..Z_05 behaviour; see <see cref="ZombieAudioRules"/>.
/// </summary>
public sealed class ZombieAudioDefinition
{
    /// <summary>
    /// null = default GROAN (6 variants) or BRAINS (9 variants) when mVariant tongue.
    /// Empty = the zombie never emits an ambient groan (Boss type 0x19 is excluded by
    /// source before the Foley call). Non-empty = always play this cue (0x17 Gargantuar =
    /// "zombie_low_groan", Foley 0x46, lowgroan/lowgroan2 with 0..2 semitones pitch range).
    /// </summary>
    public string? GroanCue { get; set; }

    /// <summary>
    /// One-shot Foley played by PlayZombieAppearSound 0x530640 for an on-board spawn:
    /// Zamboni (type 0xC -> Foley 0x10 zamboni.ogg), Dolphin Rider (0xE -> 0x33
    /// dolphin_appears.ogg), Balloon (0x10 -> 0x3C ballooninflate.ogg). Empty = silent;
    /// ordinary zombies have no spawn sound in the original.
    /// </summary>
    public string AppearCue { get; set; } = string.Empty;
}

/// <summary>
/// v1.0.21 ZomBotany plant-head attachment + cracked-helmet visual data (Z_27..Z_32).
/// Source: Zombie::ZombieInitialize 712-856 attaches a second reanimation to the body track
/// anim_head1 (Pea/Gatling/Squash) or Zombie_body (Wallnut/Tallnut/Jalapeno) with an offset
/// matrix ScaleRotateTransformMatrix(offsetX, offsetY, rotation, scaleX, scaleY); the head
/// plays headIdleAnimation at idleRateFps (or shootAnimation at shootRateFps for pea/gatling),
/// and TakeHelmDamage 7786-7805 swaps the face/idle image to the cracked1/cracked2 stages.
/// </summary>
public sealed class ZomBotanyVisualDefinition
{
    public string HeadReanim { get; set; } = string.Empty;
    /// <summary>Body reanim track the head reanim attaches to (anim_head1 or Zombie_body).</summary>
    public string AttachTrack { get; set; } = "anim_head1";
    /// <summary>Original body mFrameBasePose=0: attachment delta = current * inverse(track at this global frame).</summary>
    public int AttachBaseFrame { get; set; }
    public float OffsetX { get; set; }
    public float OffsetY { get; set; }
    /// <summary>Radians (source ScaleRotateTransformMatrix rotation argument, e.g. 0.2).</summary>
    public float Rotation { get; set; }
    public float ScaleX { get; set; } = 1f;
    public float ScaleY { get; set; } = 1f;
    public string IdleAnimation { get; set; } = "anim_head_idle";
    public float IdleRateFps { get; set; } = 15f;
    /// <summary>Pea/Gatling head shoot clip (empty for the other plant heads).</summary>
    public string ShootAnimation { get; set; } = string.Empty;
    public float ShootRateFps { get; set; } = 15f;
    /// <summary>Squash detached head clips (empty for non-squash heads).</summary>
    public string JumpUpAnimation { get; set; } = string.Empty;
    public float JumpUpRateFps { get; set; } = 24f;
    public string JumpDownAnimation { get; set; } = string.Empty;
    public float JumpDownRateFps { get; set; } = 60f;
    /// <summary>v1.0.22 1051 Zombie.cpp 722-725/816-819/842-845: Pea/Gatling/Squash head Initialize
    /// sets the host body track anim_head1's image override to IMAGE_BLANK (the attached plant
    /// head sits on that track). The port models the invisible IMAGE_BLANK cel as a runtime hide
    /// of the host track (inline attachments still draw); data hiddenTracks keeps the source
    /// ReanimShowPrefix set only (anim_hair + anim_head2, never anim_head1).</summary>
    public List<string> BlankBodyTracks { get; set; } = new();
    /// <summary>Wallnut/Tallnut cracked helmet stages (TakeHelmDamage image overrides).</summary>
    public List<ZomBotanyCrackedStageDefinition> CrackedStages { get; set; } = new();
    public string Evidence { get; set; } = string.Empty;
}

public sealed class ZomBotanyCrackedStageDefinition
{
    public int DamageIndex { get; set; }
    public int HealthBelowNumerator { get; set; } = 1;
    public int HealthBelowDenominator { get; set; } = 3;
    /// <summary>Head reanim track to override (anim_face for Wallnut, anim_idle for Tallnut).</summary>
    public string Track { get; set; } = string.Empty;
    public string ImageSymbol { get; set; } = string.Empty;
    /// <summary>Image path relative to the asset root (reanim/Wallnut_cracked1.png).</summary>
    public string ImageFile { get; set; } = string.Empty;
}
