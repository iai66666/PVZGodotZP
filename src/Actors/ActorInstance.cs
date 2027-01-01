using System;
using System.Collections.Generic;

namespace PVZGodotZP.Actors;

/// <summary>
/// Runtime state for one actor. This object is shared by battle and preview: the
/// Godot Actor node wraps it, the headless simulation steps it, and nothing in it
/// references a scene, a level or an entity pool.
/// </summary>
public sealed partial class ActorInstance
{
    private readonly List<IActorComponent> _components = new();

    public long Handle { get; set; }
    public ActorDefinition Definition { get; private set; } = null!;
    public ActorId ActorId => Definition.Key;

    public float X { get; set; }
    public float Y { get; set; }
    public int Row { get; set; }
    public int Column { get; set; }
    /// <summary>R84 REVIEW20-MECH-01 / source Plant::mPlantCol: fixed planting cell column stored
    /// once at Spawn from the initial placed X. Never changes when Squash jumps to another
    /// column (mX moves but mPlantCol is invariant); ActorInstance.Column is the legacy bridge
    /// parameter and remains 0 for real cards. -1 for previews/non-plants.</summary>
    public int PlantCellColumn { get; set; } = -1;
    /// <summary>R149 P49: canonical target seed id. On the initial Imitater actor this is the
    /// chosen mimic (mImitaterType); on the morphed target actor it records the copy target
    /// while IsImitaterCopy=true preserves the source SEED_IMITATER origin.</summary>
    public string ImitaterTargetId { get; set; } = string.Empty;
    // R151 M4/F-05: source GetPlantsOnLawn treats a live template's layer as its target seed.
    // Classification flags are captured from target data at spawn; snapshot uses them while
    // the template still has the Imitater component; after morph the real target uses its own.
    public bool ImitaterTargetIsBasePlant { get; set; }
    public bool ImitaterTargetIsPumpkinPlant { get; set; }
    public bool ImitaterTargetIsFlyingPlant { get; set; }
    public bool IsImitaterCopy { get; set; }
    /// <summary>R165 Vasebreaker SEED_LEFTPEATER: draws mirrored and fires to the left. Its
    /// stats/sprite data are REPEATER's; this transient flag supplies the original seed variant.</summary>
    public bool LeftFacingShooter { get; set; }
    /// <summary>v1.0.21 original Zombie::mLastPortalX (initialized -1): last portal column
    /// used by this zombie; blocks re-entry by the same portal and double hops in one tick.</summary>
    public int LastPortalX { get; set; } = -1;
    public bool ImitaterLessWashed => ImitaterTargetId is "HYPNOSHROOM" or "HYPNO_SHROOM" or "SQUASH"
        or "POTATOMINE" or "POTATO_MINE" or "GARLIC" or "LILYPAD" or "LILY_PAD";

    public int MaxHealth { get; private set; }
    public int Health { get; private set; }

    /// <summary>Runtime original Zombie::mScaleZombie for this life (1 = ordinary; LittleTrouble .5).
    /// Set once at Spawn after every component OnSpawn, mirroring Zombie::Initialize 876-883.</summary>
    public float ZombieScale { get; private set; } = 1f;
    public bool HasRuntimeZombieScale => IsZombie && MathF.Abs(ZombieScale - 1f) > 1e-6f;
    /// <summary>Original Zombie::UpdatePlaying 4592-4595 LittleTrouble groan pitch window
    /// (RandRangeFloat(40,50)); both zero = no extra pitch draw/cue pitch.</summary>
    public float GroanPitchMin { get; set; }
    public float GroanPitchMax { get; set; }

    /// <summary>Original Zombie::mBodyMaxHealth / mBodyHealth aliases (shield/helmet excluded).</summary>
    public int BodyMaxHealth => MaxHealth;
    public int BodyHealth => Health;
    public int HelmetHealth { get; set; }
    public int ShieldHealth { get; set; }
    public int HelmetMaxHealth { get; set; }
    public int ShieldMaxHealth { get; set; }

    /// <summary>
    /// Original Zombie::mHelmType (+0xC4) and mShieldType (+0xD8): two independent armor
    /// slots, each with its own class enum. Helmet: 1 cone, 2 pail, 3 football, 4 digger,
    /// 5 redeyes, 6 headband, 7 bobsled, 8 wallnut, 9 tallnut. Shield: 1 screen door,
    /// 2 newspaper, 3 ladder. Filled by ArmorComponent from actors.json and cleared to 0
    /// by DropHelm / DropShield when that layer's health reaches zero (0x530e30 / 0x530a00).
    /// </summary>
    public int HelmetType { get; set; }
    public int ShieldType { get; set; }
    /// <summary>Type that is actually present: zero once the layer was depleted or empty.</summary>
    public int ActiveHelmetType => HelmetHealth > 0 ? HelmetType : 0;
    public int ActiveShieldType => ShieldHealth > 0 ? ShieldType : 0;

    public float Speed { get; set; }
    public float ChillSpeedFactor { get; set; } = 0.4f;
    public int ChilledTicks { get; set; }
    // r54 Hypno-shroom / Ice-shroom generic zombie status (GOTY Zombie::StartMindControlled 6991,
    // HitIceTrap 8392, UpdatePlaying 4617-4633). MindControlled persists until removal;
    // IceTrapTicks is the frozen countdown; both are reset by Initialize.
    public bool MindControlled { get; internal set; }
    /// <summary>Original Zombie::IsFlying() <see cref="CombatEligibility"/> input (r144 generic
    /// flying target flag support for Cactus P_27). True while the zombie currently is a
    /// FLYING-class target (balloon FLYING / POPPING when that actor is implemented); false
    /// for every ordinary zombie. CombatEligibility.EffectedByDamage uses this flag instead of
    /// any actor name: FLYING (2) reaches it, GROUND-only (1) does not. Set by the owning
    /// zombie phase component; reset by Initialize.</summary>
    public bool Flying { get; set; }
    /// <summary>W4 Z_17: original Zombie::mFlyingHealth / mFlyingMaxHealth (Initialize 646 sets 20;
    /// TakeFlyingDamage 7810-7826 spends it before any armor/body). Zero for every non-balloon actor.</summary>
    public int FlyingHealth { get; set; }
    public int FlyingMaxHealth { get; set; }
    /// <summary>Zombie::mBlowingAway (Initialize false; Plant::BlowAwayFliers 4267-4274 sets it for
    /// PHASE_BALLOON_FLYING). Zombie::UpdateZombiePosition adds +10 px/tick and exits past 850.</summary>
    public bool BlowingAway { get; set; }
    /// <summary>W4 Z_17: the body reanim's current instruction rate while FLYING: ZombieInitialize
    /// 631-633 PlayZombieReanim("anim_idle", LOOP, 0, aBodyReanim-&gt;mAnimRate) with the rate
    /// just computed by StartWalkAnim/UpdateAnimSpeed. Presentation only reads it for the loop speed.</summary>
    public float BalloonFlyingRateFps { get; set; }
    // W4 Z_19 POGO_ZOMBIE: source mHasObject (init true; PogoBreak/axe/magnet clear it).
    // Also read by the Magnet-shroom iron predicate for Pogo / Digger phases.
    public bool HasObject { get; set; }
    /// <summary>Zombie::GetPosYBasedOnRow 8025-8028: POGO rows sit 16 px above the ordinary
    /// zombie mPosY. Added to host.GetZombieRowY by StepZombieRowPosition and set by the
    /// phase component's OnSpawn (which also pre-applies it to Y).</summary>
    public float RowYOffset { get; set; }
    /// <summary>Zombie::mZombieRect.mY (source 204 = 0; PogoBreak 1423 sets 17). The generic
    /// target queries are X-only; the Magnet-shroom circle-rect test is the one consumer that
    /// needs the rect top and reads Y + this offset.</summary>
    public float BodyTopOffset { get; set; }
    /// <summary>R151 F-09: source mOnHighGround; default false because no board assigns high-ground cells.</summary>
    public bool OnHighGround { get; set; }
    /// <summary>R152 diagnostic: how many times board-derived OnHighGround was assigned (spawn/ticks).</summary>
    public int OnHighGroundUpdates { get; set; }
    /// <summary>Zombie::UpdateZombiePogo 1456-1461: phaseCounter==7 resets the anim_pogo cursor
    /// to 0 and its loop type to PLAY_ONCE_AND_HOLD. Presentation consumes it once per visual sync.</summary>
    public bool PogoAnimationResetPending { get; set; }
    /// <summary>R145 chooser preview: source Zombie::Animate advances the Pogo bounce clip on
    /// every 100 Hz off-board Zombie::Update after the pc==7 reset. -1 means the Initialize
    /// state mAnimTime=1.0 (held last frame); >=0 is the tick cursor since that reset.</summary>
    public int PogoPreviewAnimationTicks { get; set; } = -1;
    /// <summary>Zombie::DrawShadow 9638-9646 adds mAltitude to the shadow parameter while
    /// HEIGHT_UP_LADDER / HEIGHT_FALLING / PHASE_IMP_GETTING_THROWN / ZOMBIE_BUNGEE / bouncing
    /// Pogo / IsFlying(). The parameter started at mPosY - mAltitude (GetDrawPos mBodyY), so
    /// the add cancels and the shadow stays at the ground mPosY anchor: callers pass 0
    /// altitude to GroundShadowWorldY for this flag (R163 fix; previously they passed
    /// -mAltitude and the shadow bounced with the body).</summary>
    public bool ShadowAddsAltitude { get; set; }
    /// <summary>R163 user rule: this Bungee is on a board with a Zomboss, so its whole
    /// compressed layer is mapped into the free BungeeOverBoss band (above the Boss actor)
    /// by ActorRenderOrderRules. Set by ActorSceneBridge each tick.</summary>
    public bool BungeeAboveBoss { get; set; }
    public int IceTrapTicks { get; set; }
    public bool Frozen => IceTrapTicks > 0;
    /// <summary>Set by phase components for states that cannot be frozen (vaulting, rising backup, etc.).</summary>
    public bool FreezeImmune { get; set; }
    /// <summary>Zombie::TakeDamage 7977-7980 phase gate (Jack POPPING): normal damage and the
    /// snow-pea chill payload are dropped before any armor/body arithmetic or flash. ApplyBurn
    /// intentionally bypasses this flag (ApplyBurn does not check the popping phase).</summary>
    public bool DamageImmune { get; set; }
    /// <summary>Zombie::mAnimTicksPerFrame (Jack Initialize 502 sets 6; generic default 12).</summary>
    public int AnimTicksPerFrame { get; set; } = 12;
    // W5 Z_21 BUNGEE (Zombie.cpp 304-342, 1090-1400): phase enum numbers 4..10 are the source
    // ZombiePhase values; target col/row and plant handle are the mTargetCol/mTargetPlantID pair.
    public int BungeePhase { get; set; }
    public int BungeeTargetCol { get; set; } = -1;
    public long BungeeTargetPlantHandle { get; set; }
    public long BungeeRelatedHandle { get; set; }
    /// <summary>R50 visual relation: for a carried cargo or a Bungee-grabbed plant, the carrier handle.</summary>
    public long BungeeCarrierHandle { get; set; }
    private int _bungeeAnimElapsed;
    public int BungeeAnimElapsed
    {
        get => _bungeeAnimElapsed;
        set
        {
            _bungeeAnimElapsed = value;
            if (value == 0) BungeeAnimProgress = 0.0f;
        }
    }
    /// <summary>R62: source Zombie body reanim mAnimTime (0..1+) accumulated per 100Hz update at
    /// the chilled-adjusted rate: 24fps idle/grab/drop or 36fps raise, halved while ChilledTicks>0.
    /// Entry tick includes the same-tick UpdateReanim advance. Any BungeeAnimElapsed=0 reset also clears this.</summary>
    public float BungeeAnimProgress { get; set; }
    public bool BungeeDropImmune { get; set; }
    public int OnBungeeState { get; set; }
    public bool BungeeCleanupDone { get; set; }
    public bool BungeeHitUmbrella { get; set; }
    /// <summary>R54 W5R2-MECH-02: source BungeeStealTarget sets mRenderOrder to RENDER_LAYER_PROJECTILE
    /// (Zombie.cpp 1247). False = initial GRAVE_STONE layer (below plant); true from AtBottom grab start on.</summary>
    public bool BungeeProjectileLayer { get; set; }
    /// <summary>R164: Zombie::BungeeDropZombie 1156 calls SetRow(theGridY), and Zombie::SetRow
    /// (8183-8189) rewrites mRenderOrder = MakeRenderOrder(ZOMBIE, mRow, 4) — the ordinary
    /// zombie body layer, no longer the init GRAVE_STONE+7 layer. Set when a Bungee airdrop
    /// binds its cargo: BattleZIndex then uses RowBandZ.ZombieBodySlot for the carrier
    /// (cargo = carrier+1, ARMS overlay = carrier+2).</summary>
    public bool BungeeAirdropLayer { get; set; }
    public int MindControlAnimTicksPerFrame { get; internal set; } = 18;

    public bool AiEnabled { get; set; } = true;
    public bool IsPreview { get; set; }
    /// <summary>False when a component's state makes chewing illegal (r40: a Potato Mine
    /// is only chewable in STATE_NOTREADY / buried; rising and armed deal no bite damage).
    /// The plant stays selectable: ActorSceneBridge uses original Zombie::FindPlantTarget
    /// reach for it, Walker enters Attacking/anim_eat but gates bite and chew feedback on
    /// this flag, and ActorInstance/ActorSimulation reject Eaten damage.</summary>
    public bool CanBeEaten { get; set; } = true;
    /// <summary>Original Zombie::EatPlant awake-only guard: selected in the eat pose and
    /// animated, but no bite damage while awake. Sleeping nocturnal mushrooms return false
    /// and are eaten normally. Kept separate from CanBeEaten (mine target/chew gate).</summary>
    public bool IsAwakeChewImmune => Definition.AwakeChewImmune && !Sleeping;
    public ActorPhase Phase { get; set; } = ActorPhase.Idle;
    public bool RemoveRequested { get; private set; }
    /// <summary>R83 REVIEW19-MECH-01: the simulation host assigned at Spawn, used only to
    /// resolve the source Plant::Die FlowerPot reanimation rate re-roll on the shared board RNG
    /// synchronously at RequestRemove (all death paths), never stored in the definition.</summary>
    internal IActorHost? SimulationHost { get; set; }

    public int AgeTicks { get; set; }
    public int AttackCooldown { get; set; }
    public int BurstRemaining { get; set; }
    public int BurstTimer { get; set; }
    public int State { get; set; }
    public int StateTimer { get; set; }

    // r116 3-2 P18 SQUASH live simulation state (SquashComponent owns transitions).
    // Integer source mX/mY trajectory values are mirrored into X/Y; these fields keep
    // the immutable cell ground anchor, target, look side and the one-shot hit marker
    // so presentation and deterministic probes can read the source geometry without
    // consulting a seed or level id.
    public int SquashStartX { get; set; }
    public int SquashStartY { get; set; }
    public int SquashGroundY { get; set; }
    public int SquashTargetX { get; set; }
    public int SquashTargetColumn { get; set; }
    public int SquashLandingY { get; set; }
    public bool SquashLookLeft { get; set; }
    public bool SquashDamageApplied { get; set; }
    public bool SquashRemovedOnWaterLanding { get; set; }
    public int SquashHitCount { get; set; }

    // Zombie::EatPlant (GOTY Zombie.cpp:7105-7120) sets mRecentlyEatenCountdown=50 on every
    // chew and the plant's AnimateChewEffect refreshes mEatenFlashCountdown=max(...,25).
    // Plant::Animate decrements both once per 100 Hz tick; Plant::UpdateReanimColor draws
    // an extra additive pass with grayness clamp(mEatenFlashCountdown*3, 0, 255).
    public int RecentlyEatenCountdown { get; set; }
    public int EatenFlashCountdown { get; set; }
    /// <summary>Host tick of the last refresh. Plant::Animate runs before the zombies in
    /// the original UpdateGameObjects order, so an event authored later in tick N must not
    /// be decremented again later in that same tick by a bridge whose actor order differs.</summary>
    public int RecentlyEatenSetTick { get; set; } = -1;
    public int EatenFlashSetTick { get; set; } = -1;

    // Zombie::mJustGotShotCounter / mShieldJustGotShotCounter / mShieldRecoilCounter
    // (GOTY Zombie.cpp:175-177 reset, :4378-4386 100Hz decrement, :7607-7617 TakeShieldDamage,
    // :7724-7729 TakeHelmDamage, :7828-7833 TakeBodyDamage). Body flash is an additive
    // grey of min(counter*10,250)/255 layered over the existing status additive; the shield
    // uses a grey tint + white additive on its own render group and a linear 12-tick +3px
    // recoil. DoesntCauseFlash (bit3) suppresses both. Negative counters have no visual role.
    public int JustGotShotCounter { get; set; }
    public int ShieldJustGotShotCounter { get; set; }
    public int ShieldRecoilCounter { get; set; }

    /// <summary>Zombie::AnimateChewEffect refresh point (0x52BB40): max(old, 25).
    /// Triggered by the ChewEffect event at the eat reanim timed events, never by the
    /// 4-tick EatPlant damage itself.</summary>
    public void RefreshEatenFlash(int ticks = 25, int hostTick = -1)
    {
        EatenFlashCountdown = Math.Max(EatenFlashCountdown, ticks);
        EatenFlashSetTick = hostTick;
    }

    /// <summary>Normalized eat-reanim mAnimTime in [0,1), advanced one 100Hz source tick
    /// at a time by WalkerComponent (rate 36fps / 40-frame anim_eat for Z_01).</summary>
    public float EatAnimTime { get; set; }

    /// <summary>Previous tick's animTime (source Reanimation::mLastFrameTime).
    /// Zombie::Animate runs before UpdateReanim, so timed events test the already
    /// completed [EatAnimLastTime, EatAnimTime) interval; -1 = clip just started.</summary>
    public float EatAnimLastTime { get; set; } = -1f;
    /// <summary>R120: shieldDepleted during LADDER eating sets this when source DetachShield
    /// immediately PlayZombieReanim("anim_eat", LOOP, 20, 0) restarts the normal eat clip at
    /// frame0/blend20. Consumed by presentation BEFORE the frozen early-return so the same-tick
    /// butter Sync still applies the clip switch; it does not StartWalkAnim/draw RNG.</summary>
    public bool EatRestartPending { get; set; }

    /// <summary>R130 R28-VIS-01: R129's lethal attached-LADDER-shield DropShield→DetachShield→
    /// StartWalkAnim(0) changed the state to ordinary anim_walk. Before the first dying
    /// SeekDeathFrame (which StartBlend20 snapshots), presentation must hard-cut Body to that
    /// anim_walk frame0 with no old carry blend, so the death blend source is the new walk0,
    /// not the old anim_ladderwalk pose. One-shot, only set on that shield-drop-before-death
    /// path (and normal lethal drop where StartWalkAnim(0) ran before BeginDeath).</summary>
    public bool DeathWalkPreludePending { get; set; }

    /// <summary>W5 M4 Plant::mWakeUpCounter (Plant.cpp 2529-2540; Coffee Bean DoSpecial 4393 sets100).
    /// Generic plant update decrements it before the asleep ability gate; at 60 plays FOLEY_WAKEUP,
    /// at 0 calls PlantSleepRules.SetSleeping(false). Reset on Initialize.</summary>
    public int WakeUpCounter { get; set; }

    /// <summary>W5 M6 GARLIC: Zombie::mYuckyFace/mYuckyFaceCounter; first chew pause, counter70
    /// yuck/StopEating, 170 StartWalkAnim20 + row switch, &gt;270 restore.</summary>
    public bool YuckyFace { get; set; }
    public int YuckyFaceCounter { get; set; }

    /// <summary>W5 M6 CATAPULT: normalized anim_shoot clock and remaining basketballs (mSummonCounter).</summary>
    public float CatapultAnimationTime { get; set; }
    public int CatapultSummonCounter { get; set; }

    /// <summary>W5 M7 UMBRELLA_LEAF: anim_block normalized 22fps clock and temporary
    /// RENDER_LAYER_PROJECTILE render order while STATE_UMBRELLA_REFLECTING(41).</summary>
    public float UmbrellaAnimationTime { get; set; }
    public bool UmbrellaProjectileLayer { get; set; }

    /// <summary>W5 M8 Gargantuar anim_smash/throw normalized clock; Imp thrown velocity and landing clock;
    /// Marigold final-wave ending countdown (separate from its production counter).</summary>
    public float GargantuarAnimationTime { get; set; }
    /// <summary>R163: held-object variant selected at Gargantuar Initialize (-1 telephone pole,
    /// 0..n-1 index into GargantuarAppearance.HeldVariants in ascending Rand(100) order).</summary>
    public int GargantuarPoleVariant { get; set; } = -1;
    /// <summary>R163 Imp anim_thrown 100 Hz age while Gargantuar threw it (18 fps once-and-hold).</summary>
    public int ImpThrownAnimationTicks { get; set; }
    public float ImpVelocityX { get; set; }
    public float ImpVelocityZ { get; set; }
    public float ImpLandingAnimationTime { get; set; }
    public int MarigoldEndingTicks { get; set; }

    /// <summary>Original Plant::mIsAsleep. Set only by PlantSleepRules.SetSleeping: day PlantInitialize
    /// sleeps a nocturnal plant; night never; an explicit wake clears it. Damage/eating/shovel do not.</summary>
    public bool Sleeping { get; set; }
    /// <summary>v1.1.10 I,Zombie marker (was v1.0.28 "FrozenAnimation"): Challenge::IZombieSetupPlant
    /// applied to this plant. Source only zeroes mAnimRate ONCE for the body/head reanims;
    /// idle points (PlayIdleAnim, Cactus idlehigh, Chomper chew, Magnet idle/nonactive idle2,
    /// Potato armed) therefore hold at rate 0 and the UpdateReanim auto-resume is skipped in
    /// IZ, while attack/work PlayBodyReanim clips still play at their own positive rates.
    /// It is NOT a per-frame freeze flag. SunProducer also reads it (IZ never makes sun).</summary>
    public bool IZombieFrozenAnimation { get; set; }
    /// <summary>Alias of <see cref="IZombieFrozenAnimation"/> with the honest is-IZ meaning.</summary>
    public bool IZombieLevel { get => IZombieFrozenAnimation; set => IZombieFrozenAnimation = value; }
    /// <summary>Plant::mSquished (Zamboni DRIVE_OVER Squish); plants remain on the board for
    /// mDisappearCountdown 500 ticks and skip UpdateAbilities while this is true.</summary>
    public bool Squished { get; set; }
    public int SquishDisappearCountdown { get; set; }
    public bool Variant { get; set; }
    public bool Vaulted { get; set; }
    /// <summary>
    /// True once an on-board vault spawn ran the original pole-vaulter Initialize branch
    /// (mZombiePhase=PRE_VAULT/0xB, anim_run, third PickRandomSpeed). While false the
    /// first generic PickRandomSpeed rolls use Vault.SpawnSpeedMin/Max; after this flag
    /// is set they use the walker's primary range, and after landing Vaulted selects the
    /// post-vault range. Reset by Initialize.
    /// </summary>
    public bool InPreVaultPhase { get; set; }
    /// <summary>
    /// r44: true when the caller pinned the final X after the original Initialize rolls
    /// (scripted/unit spawns with an explicit x, and off-board previews whose street-slot
    /// coordinates replace the rolled mPosX). False for the real wave path, where
    /// ActorSimulation.Spawn rolls mPosX from the zombie data in the original RNG position
    /// after the AddZombieInRow variant draw. The Initialize branch still consumes its
    /// Rand(N) draw and clears the variant for pinned actors; only the final X is pinned.
    /// Reset by Initialize. Owned by ActorSimulation.Spawn.
    /// </summary>
    public bool SpawnXIsPinned { get; set; }
    /// <summary>
    /// Original Zombie::mGroanCounter (+0x3C): ambient groan countdown in 100 Hz ticks.
    /// Spawn draws Rand(101)+400; a 0 check rolls Rand(board zombie count)==0; success
    /// plays a groan and resets to Rand(1000)+500, failure falls below zero and never
    /// retries. Owned by <see cref="ZombieAudioRules"/>.
    /// </summary>
    public int GroanCounter { get; set; }
    public int VaultTicks { get; set; }
    /// <summary>Total jump ticks (ceil(frameCount/JumpRateFps*100)) and completed jump ticks.</summary>
    public int VaultDurationTicks { get; set; }
    public int VaultElapsedTicks { get; set; }
    /// <summary>r46: normalized mAnimTime of the anim_jump body reanim (PLAY_ONCE_AND_HOLD, rate*0.01/frameCount per 100 Hz update).</summary>
    public float VaultAnimTime { get; set; }
    /// <summary>Previous update's jump mAnimTime (Reanimation::mLastFrameTime); -1 before the clip's first update.</summary>
    public float VaultAnimLastTime { get; set; } = -1f;
    /// <summary>mHasObject=false at the jump-start tick (pole is gone logically; frames drop its pixels).</summary>
    public bool VaultPoleDropped { get; set; }
    public float VaultSpeed { get; set; }
    public long TargetHandle { get; set; }

    public bool HasVisualMuzzle { get; private set; }
    public float MuzzleLocalX { get; private set; }
    public float MuzzleLocalY { get; private set; }

    // r66: original Zombie::mDroppedLoot. Sticky once the single Zombie::DropLoot request for
    // this life has been raised (a head-threshold hit and the later lethal hit in the same
    // damage pipeline must share the same one Rand(30000) roll). Reset only by Initialize.
    public bool DroppedLoot { get; private set; }
    /// <summary>Marks the single DropLoot request for this life. Called by ActorSimulation right
    /// before it hands the request to IActorHost.ZombieLootRequested.</summary>
    public void MarkLootDropped() => DroppedLoot = true;

    // Original critical damage state (Zombie::UpdateDamageStates @0x52A470). These
    // fields are only used when Definition.DamageStates is present (Z_01..Z_06).
    public bool ArmDropped { get; private set; }
    public bool HeadDropped { get; private set; }
    public bool ArmDropPending { get; private set; }
    public bool HeadDropPending { get; private set; }
    /// <summary>DropArm/DropHead may leave a limb particle in the app particle system.
    /// Original DropArm/DropHead return after hiding the tracks when the damage flags
    /// contain DoesntLeaveBody (0x10), so the state change is separate from the particle
    /// request. The presentation consumes these persistent flags to spawn exactly one node.</summary>
    public bool ArmDropParticleRequested { get; private set; }
    public bool HeadDropParticleRequested { get; private set; }
    // DropHelm/DropShield with DoesntLeaveBody detach the armor without an app-layer
    // particle. These records let ApplyArmorDepleted know the depletion came from such a hit.
    public bool HelmetDropParticleSuppressed { get; private set; }
    public bool ShieldDropParticleSuppressed { get; private set; }
    // Original PlayDeathAnim flags&0x10 branch (ordinary zombies): DieNoLoot immediately,
    // before StopEating/m_anim_death or any drop. The presentation must stay fully removed
    // (no anim_death fallback, no limb/flag/armor particles).
    public bool ImmediateBodyRemoval { get; private set; }
    // DropFlag is invoked by DropHead only after its DoesntLeaveBody early return. Do not
    // derive it from HeadDropped alone or a flagged hit would spawn a flag particle that the
    // original never creates.
    private bool _flagDropTriggered;

    /// <summary>
    /// Original FLAG_ZOMBIE DropFlag state: called from DropHead (arm+head data above)
    /// and at the START of Zombie::MowDown, before the mower squash overlay. DropArm alone
    /// does not drop the flag (it only swaps the flag art to IMAGE_REANIM_ZOMBIE_FLAG3).
    /// Only actors whose data declare reanim.companion.drop participate.
    /// </summary>
    public bool FlagDropped =>
        Definition.Reanim?.Companion?.Drop is not null && (_flagDropTriggered || MowerSquashStarted);

    // Original death timeline (Zombie::PlayDeathAnim @0x533240 / UpdateDeath). These
    // fields are only active when Definition.Death is present (Z_01..Z_06).
    public bool DeathStarted { get; private set; }
    public string DeathAnimation { get; private set; } = string.Empty;
    public float DeathRateFps { get; private set; }
    public int DeathAnimationTicks { get; private set; }
    public int DeathTicks { get; private set; }
    /// <summary>Normalized mAnimTime of the death body reanimation (float32 steps, PLAY_ONCE_AND_HOLD).</summary>
    public float DeathAnimTime { get; private set; }
    /// <summary>Previous tick's normalized death time (Reanimation::mLastFrameTime); -1 before the first update.</summary>
    public float DeathAnimLastTime { get; private set; } = -1f;
    /// <summary>True once Zombie::UpdateDeath's FOLEY_ZOMBIE_FALLING timed event has fired.</summary>
    public bool FallingSoundTriggered { get; private set; }
    // Set on the lethal hit while Phase==Attacking; consumed by BeginDeath so StopEating's
    // StartWalkAnim(20) side effects run only when the actor was actually eating.
    private bool _eatingWhenKilled;

    /// <summary>Original mZombieFade: -1 before the death clip completes, then 100 (land).</summary>
    public int CorpseFade { get; private set; } = -1;

    // Original Zombie::ApplyBurn (local 1.0.0.1051 FUN_00532b70). Ash death is the regular
    // charred branch: the zombie is removed at once (DieWithLoot) and a separate
    // Zombie_charred reanim takes its place. Normal DeathStarted stays false for ash death.
    public bool AshDeathStarted { get; private set; }
    /// <summary>mAnimRate multiplier rolled once from host RNG: RandRangeFloat(0.9, 1.1).</summary>
    public float AshRateFactor { get; private set; } = 1f;

    // Original mower kill (Zombie::MowDown → PHASE_ZOMBIE_MOWERED). The normal death
    // clip is not started; the body is driven by the LawnMoweredZombie locator overlay.
    // MowDown adds the overlay with mAnimRate=8, loopType=3 (PLAY_ONCE_AND_HOLD) and
    // mIsAttachment=false, so it receives TWO Reanimation::Update calls per 100 Hz tick:
    // EffectSystem::Update auto-updates non-attachment reanims at tick start and
    // Zombie::UpdateReanim (0x52C310) updates it again at tick end. 101 update calls are
    // reached at the start of T+51, where UpdateMowered drops head/arm and DieWithLoot
    // removes the actor (real clear tick T+51, not T+102 ticks).
    public bool MowerSquashStarted { get; private set; }
    /// <summary>Ticks since the hit tick T (0 at T .. 51 on the removal tick).</summary>
    public int MowerSquashTicks { get; private set; }
    /// <summary>Reanimation::Update calls applied to the overlay (0..101; 2 per tick).</summary>
    public int MowerSquashUpdates { get; private set; }
    public bool IsMowerSquashed => MowerSquashStarted;

    /// <summary>
    /// LawnMoweredZombie's mAnimTime (0..1). Original Reanimation::Update adds
    /// 0.01 * mAnimRate / mFrameCount = 0.01 per 100 Hz update and clamps to 1.0 once it
    /// exceeds 1.0 (float32 accumulation: 100 updates = 0.99999934, 101 = &gt; 1).
    /// </summary>
    public float MowerAnimTime
    {
        get
        {
            if (!MowerSquashStarted || Definition.MowerSquash is not { } mower)
                return 0f;
            var updateTicks = Math.Max(1, mower.UpdateTicks);
            if (MowerSquashUpdates >= updateTicks)
                return 1f;
            var frames = Math.Max(1, mower.Frames.Count);
            var step = mower.RateFps * 0.01f / frames;
            var time = 0f;
            for (var i = 0; i < MowerSquashUpdates; i++)
                time += step;
            return Math.Min(1f, time);
        }
    }

    /// <summary>
    /// Source frame cursor of the LawnMoweredZombie locator. GetFrameTime uses the
    /// non-full-last-frame interval count mFrameCount-1 (7) for PLAY_ONCE_AND_HOLD, so
    /// localFrame = mAnimTime * 7 (not ticks * 8 / 100 which reached frame 7 at 87.5 ticks).
    /// </summary>
    public float MowerSquashFrame
    {
        get
        {
            if (!MowerSquashStarted || Definition.MowerSquash is not { } mower)
                return 0f;
            return MowerAnimTime * Math.Max(0, mower.Frames.Count - 1);
        }
    }

    /// <summary>Reanimation::Update calls needed for mLoopCount=1 (101); 2 calls per tick.</summary>
    public int MowerUpdateTicks => Definition.MowerSquash?.UpdateTicks ?? 101;
    /// <summary>Ticks from T to removal: the 101st update at the start of T+51 clears.</summary>
    public int MowerDurationTicks => Definition.MowerSquash?.DurationTicks ?? 51;

    /// <summary>True only for actors that opted into the source death/damage contract.</summary>
    public bool HasOriginalDeathTimeline => Definition?.Death is not null;
    public bool HasOriginalDamageStates => Definition?.DamageStates is not null;

    /// <summary>True after the Godot Actor/Sprite is bound; visual release owns the shot event.</summary>
    public bool VisualBound { get; set; }
    public ProjectileDefinition? ProjectileDefinition { get; set; }
    /// <summary>W5 M3 KERNEL_PULT: STATE_KERNELPULT_BUTTER is showing butter tracks for the
    /// current shot after the launch-time Rand(4)==0 roll; resets to NOTREADY on Fire.</summary>
    public bool KernelButterPending { get; set; }
    /// <summary>W5 M3 Zombie::mButteredCounter: ApplyButter sets400; decremented at Step start;
    /// while positive IsImmobilizied skips zombie actions/position.</summary>
    public int ButteredCounter { get; set; }
    /// <summary>R110 Zombie::mIsEating true-state. True only after an eat beat passes the
    /// ladder check and StartEating; distinct from the Attacking animation pose (which this
    /// port enters on the walk frame event one or more ticks earlier) and from the legacy
    /// derived IsEating pose predicate used by range/damage helpers. StopEating's RNG reroll
    /// and ladder interruption must test this flag, not the pose.</summary>
    public bool EatingActive { get; set; }
    /// <summary>R113 OBS-R8-02 one-shot: clear an active blend only when returning from the
    /// pre-beat fake anim_eat pose (source never entered that clip/blend). Ordinary blend0
    /// StartWalkAnim/PlayReanim must NOT clear an existing blend.</summary>
    public bool ClearWalkBlendPending { get; set; }
    public bool Immobilized => IceTrapTicks > 0 || ButteredCounter > 0;
    /// <summary>W5 M3 ladder carrying/placing phase and climb ownership (fields mirror source
    /// mZombiePhase PHASE_LADDER_CARRYING/PLACING, mUseLadderCol and HEIGHT_UP_LADDER).</summary>
    public bool LadderCarrying { get; set; }
    public bool LadderPlacing { get; set; }
    public int LadderPlacementTicks { get; set; }
    /// <summary>R116: source Reanimation::Update float32 mAnimTime for anim_placeladder
    /// (0..1, clamped at 1 on loop). Advanced once on the PLACING transition tick by the same-tick
    /// UpdateReanim and on every following tick at rate PlaceRateFps * (ChilledTicks>0 ? 0.5 : 1).
    /// This clock, not a fixed Ceiling(PlaceTicks), owns completion (mLoopCount>0).</summary>
    public float LadderPlacingAnimTime { get; set; }
    /// <summary>R116: source mLoopCount>0 of anim_placeladder. UpdateLadder runs before the same
    /// tick's UpdateReanim, so completion (AddALadder/DetachShield/BeginClimb) is checked on the
    /// tick AFTER this becomes true. HeadDropped/MindControlled still advance the anim clock but
    /// never consume this loop flag for completion.</summary>
    public bool LadderPlacingLoopReached { get; set; }
    /// <summary>Number of actual anim_placeladder UpdateReanim calls since PLACING entry
    /// (transition tick =1; stops at the loop-reaching update, warm 51 / chilled 101). Diagnostic
    /// only; presentation uses LadderPlacingAnimTime. Separate from LadderPlacementTicks so
    /// HeadDropped can freeze completion while the animation clock still reaches final hold.</summary>
    public int LadderPlacingAnimTicks { get; set; }
    public bool LadderClimbActive { get; set; }
    public int LadderUseCol { get; set; } = -1;

    /// <summary>Original mShootingCounter cycle: starts on launch, fires at FireTick.</summary>
    public bool ShotActive { get; set; }
    public int ShotTick { get; set; }
    public float ShotFrame { get; set; }
    public bool ShotReleasePending { get; set; }
    public int ShotsFired { get; set; }
    /// <summary>
    /// Identity of the current shooting animation (FindTargetAndFire / StartShot).
    /// Original 0x45F8A0 can call FindTargetAndFire at mLaunchCounter==25 (starting the
    /// second Repeater shot animation) and again at mLaunchCounter==0 on the SAME tick
    /// that the first animation reaches mShootingCounter==1 and fires. The new animation
    /// gets a new generation while the fired shot's pending release keeps its own metadata.
    /// </summary>
    public int ShotGeneration { get; set; }
    /// <summary>Animation elapsed-tick/frame of the owed shot release. Unlike ShotTick/ShotFrame
    /// this is not reset when a new animation starts on the same tick before visual sync.</summary>
    public int PendingShotTick { get; set; }
    public float PendingShotFrame { get; set; }
    /// <summary>Generation that owns the pending release; ReleaseShot clears ShotActive only
    /// when it still matches the current generation.</summary>
    public int PendingShotGeneration { get; set; }
    /// <summary>r144 Cactus: effective ShootDefinition of the in-flight shot (null = the generic
    /// ActorDefinition.Shoot). Set by CactusComponent at StartShot; read by Actor.SyncVisualFrame
    /// (pending/active shot seek) and ActorSimulation.ReleaseShot (origin/muzzle).</summary>
    public ShootDefinition? ActiveShoot { get; set; }
    /// <summary>r144 Cactus: original Plant::Fire sets the projectile's mDamageRangeFlags from
    /// GetDamageRangeFlags(thePlantWeapon). Null = use ProjectileDefinition.RangeFlags.</summary>
    public DamageRangeFlags? ActiveShotRangeFlags { get; set; }
    /// <summary>r144 Cactus: range flags captured at fire tick for the owed visual-bound release.</summary>
    public DamageRangeFlags? PendingShotRangeFlags { get; set; }
    /// <summary>r144 Cactus: source did a PlayBodyReanim idle restore (StartBlend 20) earlier in
    /// this tick (UpdateShooting clip end / UpdateCactus rise or lower loop end). Presentation
    /// consumes it once to snapshot the idle frame-0 pose even when a state switch or a new shot
    /// starts in the same tick; cleared without any visual effect after consumption.</summary>
    public bool CactusIdleSnapshotPending { get; set; }
    /// <summary>W4 P_29 SPLIT_PEA: front head shot loopType PLAY_ONCE_AND_HOLD / elapsed ticks.
    /// -1 = idle. Presentation seeks the head clips from these fields; simulation fires directly.
    /// </summary>
    public int SplitPeaFrontShotTick { get; set; } = -1;
    public int SplitPeaBackShotTick { get; set; } = -1;
    /// <summary>W4 P_30 STARFRUIT: secondary shot state is actor.ShotActive/ActiveShoot (same as
    /// Cactus); StarfruitComponent holds the body anim_shoot clip until it completes.</summary>
    /// <summary>W4 Z_18 DIGGER: source Digger phase (32..39) and mHasObject (pickaxe) flag.</summary>
    public int DiggerPhase { get; set; }
    public bool HasPickaxe { get; set; }
    /// <summary>Zombie::EffectedByDamage input: PHASE_DIGGER_TUNNELING (only DAMAGES_UNDERGROUND).</summary>
    public bool Underground { get; set; }
    /// <summary>Zombie::EffectedByDamage input: DIGGER_RISING / TUNNELING_PAUSE_WITHOUT_AXE /
    /// RISE_WITHOUT_AXE need DAMAGES_OFF_GROUND (16).</summary>
    public bool OffGroundOnly { get; set; }
    /// <summary>Zombie::HasShadow excludes the digger tunnel/rise phases. Set by DiggerComponent.</summary>
    public bool HideGroundShadow { get; set; }
    /// <summary>Zombie::PHASE_ZOMBIE_BURNED (300-tick Countdown from ApplyBurn for
    /// IsFlying(), ZOMBIE_YETI, !mHasHead, etc). Unlike the charred branch the body stays,
    /// Health is untouched, no RandRangeFloat(.9,1.1) is drawn; UpdateBurn 4302-4309 decrements
    /// BurnedPhaseCounter then DieWithLoot. IsAlive is false while this phase is active
    /// (source IsDeadOrDying includes BURNED), but DieWithLoot accepts it and Step handles it
    /// before the ordinary IsAlive return.</summary>
    public bool IsBurnedPhase { get; set; }
    public int BurnedPhaseCounter { get; set; }
    /// <summary>Digger burn charred corpse extra X / animation (walking backwards +14, noaxe clip).</summary>
    public float AshCorpseExtraOffsetX { get; set; }
    public string AshAnimationOverride { get; set; } = string.Empty;

    /// <summary>_ground gait cursor in source REANIM_LOOP frame-time units:
    /// mAnimTime * (FrameCount - 1), so WalkLocalFrame spans [0, FrameCount - 1) like
    /// Reanimation::GetFrameTime. WalkFrame is the 'before' frame, WalkFrameCursor its fraction.</summary>
    public bool GaitDriven { get; set; }
    public string WalkAnimation { get; set; } = string.Empty;
    public float WalkFrameCursor { get; set; }
    public int WalkFrame { get; set; }
    public float WalkRateFps { get; set; }
    public float WalkDeltaX { get; set; }
    /// <summary>v1.0.16 dust_foot: the walk-clock interval [Last, Current] completed by the
    /// previous walking tick, in frame-local units (mLastFrameTime/mAnimTime * (FrameCount-1)).
    /// WalkerComponent writes these right after advancing the gait; WalkDustAdvanceTick gates the
    /// interval against pauses/freezes so a stale interval is never replayed after a gap.</summary>
    public float WalkDustIntervalLast { get; set; } = -1f;
    public float WalkDustIntervalCurrent { get; set; } = -1f;
    public int WalkDustAdvanceTick { get; set; } = -2;
    /// <summary>r139: one-shot signal for the presentation layer that the next walk-clip switch
    /// is PlayZombieReanim(..., blend 0)/StartWalkAnim(0), not the generic 20-tick Eat blend.
    /// Used by Dolphin Rider's spawn, ride-exit, jump-land and in-pool-exit transitions.</summary>
    public bool WalkHardCutPending { get; set; }
    /// <summary>Absolute animation-local frame position: integer before-frame + fraction (0..FrameCount-1).</summary>
    public float WalkLocalFrame => WalkFrame + WalkFrameCursor;
    /// <summary>Walk data for the clip actually playing: primary run before landing; Vault.PostVaultWalk (anim_walk) after landing.</summary>
    public WalkDefinition? ActiveWalk => WalkOverride ?? (Vaulted && Definition.Vault?.PostVaultWalk is { } post ? post : Definition.Walk);

    /// <summary>Randomized original idle variant (anim_idle / anim_idle2).</summary>
    public string IdleAnimation { get; set; } = string.Empty;
    public float IdleRateFps { get; set; }
    public float IdleStartNormalized { get; set; }
    public bool IdleChosen { get; set; }
    public bool IdleSeeked { get; set; }

    // r56 / O-01: plant body-reanim rates that originally came from shared board RNG
    // (PlantInitialize mAnimRate, UpdateSunShroom/UpdatePotato/UpdateScaredyShroom/AnimateNuts
    // re-rolls). Rolled by PlantAnimationRates inside the simulation; PlantActor only reads.
    // StateAnimationRateFps is the rolled rate for StateAnimationRateState; -1 means the
    // original PlayIdleAnim(definition FPS) sentinel (Scaredy after its shooting clip).
    public float StateAnimationRateFps { get; set; } = -1f;
    public int StateAnimationRateState { get; set; } = -1;
    public float FuseAnimationRateFps { get; set; }
    public float MineArmedRateFps { get; set; }
    /// <summary>r60-layers: armed potato-mine light Reanimation::mFrameCount (10 at creation,
    /// then PvzpAnimateCurve(200,50,DistanceToClosestZombie(),10,3,LIN) every ARMED tick without
    /// a target). Read by PlantActor's inline anim_glow player; presentation-only.</summary>
    public int MineGlowFrameCount { get; set; } = PotatoMineLightRules.InitialFrameCount;
    /// <summary>Wall-nut-family AnimateNuts idle rate: -1 = not rolled yet, 0.1 while eaten, 10..15 after resume.</summary>
    public float PlantIdleRateFps { get; set; } = -1f;
    // r57 / R56-A01-A02: PlantInitialize's generic body-reanim rate draw RandRangeFloat(10,15)
    // (first token; stored even when a switch override/fixed value follows), the final body
    // rate that the PlantInitialize switch leaves on the body (0 = no reanim roll), and the
    // simulation-owned blink clock + countdown (shared board RNG, never a handle-local stream).
    public float PlantInitializeRateFps { get; set; }
    public float BodyAnimationRateFps { get; set; }
    public PlantBlinkState? PlantBlink { get; set; }
    // r58: Plant::Animate 0x464db0 top draws mShakeOffsetX/Y = RandRangeFloat(-1,1) twice per
    // awake 100 Hz tick for data-declared plants (Cherry Bomb / Jalapeno). Rolled by
    // PlantAnimateRng.TickAnimate on the shared board RNG; PlantActor applies the stored values
    // as a body draw offset only. Logical X/Y, collision and targeting are never modified.
    public float PlantShakeOffsetX { get; set; }
    public float PlantShakeOffsetY { get; set; }
    // r59 / R57-A04: SetSleeping(true)'s two shared-RNG rolls and the absolute origin of its
    // REANIM_SLEEPING (Z) reanim, captured before any switch-tail position jitter. Sleeping
    // itself is already the mIsAsleep flag; PlantActor only reads these fields. On wake the
    // sleep reanim is removed and these four values return to 0.
    public float SleepAnimationRateFps { get; set; }
    public float SleepAnimationStartTime { get; set; }
    public float SleepReanimX { get; set; }
    public float SleepReanimY { get; set; }
    // v1.1.0 S19: Board::FreezeEffectsForCutscene (Board.cpp 1266-1273) drives the surviving
    // REANIM_SLEEPING (Zzz) effects: mAnimRate = 0 while frozen (survival repick cutscene,
    // InitSurvivalStage 1281) and RandRangeFloat(6,8) again at StartLevel 1693. Presentation
    // reads this flag (0 speed) while SleepAnimationRateFps keeps the pre-freeze rate.
    public bool SleepReanimFrozen { get; set; }

    public IReadOnlyList<IActorComponent> Components => _components;
    public bool IsAlive => !RemoveRequested && Health > 0 && Phase is not (ActorPhase.Dying or ActorPhase.Dead) && !IsBobsledBurned && !IsBurnedPhase;
    /// <summary>Zombie.cpp 8466-8473 IsFireResistant: CATAPULT/ZAMBONI/Door/Ladder.
    /// Component/shield class only; no actor id or level id. Ladder and door keep the
    /// resistance while that shield layer is actually present.</summary>
    public bool IsFireResistant => IsZombie &&
        (Definition.HasComponent("zamboni") || Definition.HasComponent("catapult") ||
         ActiveShieldType is 1 or 3);
    /// <summary>r92: original Zombie::HasShadow (PvZ-Portable Zombie.cpp:9304-9340) gates the
    /// ground shadow. Ordinary dying/burned/dead zombies have none; PHASE_POLEVAULTER_IN_VAULT
    /// (Phase=Vaulting) and PHASE_RISING_FROM_GRAVE / PHASE_DANCER_RISING (GraveRising) hide it,
    /// while the PHASE_ZOMBIE_MOWERED squash (MowerSquashStarted) keeps it drawn until
    /// DieWithLoot removes the actor at removeRequested. The implemented game has no
    /// digger/dolphin/snorkel/pool states (all absent from the source phase list used here).</summary>
    public bool ShowsGroundShadow =>
        IsZombie && Definition.Shadow is not null && !RemoveRequested && !GraveRising && !InPool && !HideGroundShadow && !BungeeDropImmune &&
        // GOTY 1051 Zombie::HasShadow 9298-9303: a Bungee whose landing was bounced by an
        // Umbrella Leaf (mHitUmbrella) draws no ground shadow while it rises away.
        !(IsBungeeZombie && BungeeHitUmbrella) &&
        Phase is not (ActorPhase.Vaulting or ActorPhase.EnteringPool or ActorPhase.DolphinIntoPool) &&
        // r122 HasShadow 9306-9317: PHASE_BOBSLED_BOARDING never draws a ground shadow for any
        // of the four members (leader Phase stays Walking, followers SledRiding).
        !(Definition.HasComponent("bobsled") && BobsledState == (int)BobsledPhase.Boarding) &&
        // r122 HasShadow does NOT exclude PHASE_ZOMBIE_BURNED: the 300-tick sled-team burn keeps
        // the (black) members and their ground shadows until BobsledDie/DieWithLoot.
        (IsAlive || IsBobsledBurned || IsBurnedPhase || (MowerSquashStarted && Phase == ActorPhase.Dying));
    public bool IsZombie => Definition.Kind == ActorKind.Zombie;
    public bool IsPlant => Definition.Kind == ActorKind.Plant;
    /// <summary>Zombie::MowDown 8586-8617 type branches that take the Puff immediate path:
    /// Gargantuar/RedEye/Bungee/Imp plus the data-typed Digger/Yeti/DolphinRider subtypes.
    /// (Boss is excluded by MowDown 8567 and mower loop 213 before this predicate; Catapult/
    /// Zamboni have their own explosion branch 8570-8584 before the Puff table.)</summary>
    public bool IsMowDownPuffType => Definition.Digger is not null || Definition.Yeti is not null ||
        Definition.DolphinRider is not null ||
        Definition.LegacyId is "GARGANTUAR" or "REDEYE_GARGANTUAR" or "BUNGEE_ZOMBIE" or "IMP";
    /// <summary>Original ZOMBIE_BOSS type (BossDie excluded from MowDown/mower).</summary>
    public bool IsBossZombie => IsZombie && (Definition.LegacyIndex == 0x19 || Definition.LegacyId == "BOSS");
    /// <summary>v1.0.14: 1051 TakeBodyDamage 7868-7871 plays FOLEY_SHIELD_HIT for every boss hit
    /// not DAMAGE_DOESNT_CAUSE_FLASH. ApplyDamage has no ActorContext, so queue the count here
    /// and BossComponent consumes it in the next 100Hz tick.</summary>
    public int PendingBossShieldHitCues { get; set; }
    public bool IsBungeeZombie => Definition.LegacyId == "BUNGEE_ZOMBIE";
    public bool IsBalloonZombie => Definition.Balloon is not null;
    public bool IsCatapultZombie => Definition.LegacyId == "CATAPULT_ZOMBIE" || Definition.HasComponent("catapult");
    public bool IsZamboniZombie => Definition.LegacyId == "ZOMBONI" || Definition.HasComponent("zamboni");

    public void Initialize(ActorDefinition definition, long handle, float x, float y, int row, int column,
        bool aiEnabled, bool isPreview = false)
    {
        ArgumentNullException.ThrowIfNull(definition);
        Definition = definition;
        Handle = handle;
        X = x;
        Y = y;
        Row = row;
        Column = column;
        // R84: source PlantInitialize mPlantCol=theGridX; bridge Column is not propagated, so
        // capture the invariant column from the planting X once here (Squash X changes later).
        PlantCellColumn = definition.Kind == ActorKind.Plant && !isPreview
            ? PlantStackRules.CellColumn(x) : -1;
        AiEnabled = aiEnabled;
        IsPreview = isPreview;
        CanBeEaten = true;
        Phase = ActorPhase.Idle;
        RemoveRequested = false;
        AgeTicks = 0;
        AttackCooldown = 0;
        BurstRemaining = 0;
        BurstTimer = 0;
        RecentlyEatenCountdown = 0;
        EatenFlashCountdown = 0;
        RecentlyEatenSetTick = -1;
        EatenFlashSetTick = -1;
        BungeePhase = 0;
        BungeeTargetCol = -1;
        BungeeTargetPlantHandle = 0;
        BungeeRelatedHandle = 0;
        BungeeCarrierHandle = 0;
        LastPortalX = -1;
        BungeeAnimElapsed = 0;
        BungeeDropImmune = false;
        OnBungeeState = 0;
        BungeeCleanupDone = false;
        BungeeHitUmbrella = false;
        BungeeProjectileLayer = false;
        BungeeAirdropLayer = false;
        JustGotShotCounter = 0;
        ShieldJustGotShotCounter = 0;
        ShieldRecoilCounter = 0;
        EatAnimTime = 0f;
        EatAnimLastTime = -1f;
        EatRestartPending = false;
        DeathWalkPreludePending = false;
        State = 0;
        StateTimer = 0;
        SquashStartX = 0;
        SquashStartY = 0;
        SquashGroundY = 0;
        SquashTargetX = 0;
        SquashTargetColumn = 0;
        SquashLandingY = 0;
        SquashLookLeft = false;
        SquashDamageApplied = false;
        SquashRemovedOnWaterLanding = false;
        SquashHitCount = 0;
        Sleeping = false;
        WakeUpCounter = 0;
        YuckyFace = false; YuckyFaceCounter = 0;
        CatapultAnimationTime = 0f; CatapultSummonCounter = 0;
        UmbrellaAnimationTime = 0f; UmbrellaProjectileLayer = false;
        GargantuarAnimationTime = 0f; GargantuarPoleVariant = -1; ImpThrownAnimationTicks = 0; ImpVelocityX = 0f; ImpVelocityZ = 0f; ImpLandingAnimationTime = 0f; MarigoldEndingTicks = 0;
        Squished = false;
        SquishDisappearCountdown = 0;
        Variant = false;
        Vaulted = false;
        Falling = false;
        VaultBonkFalling = false;
        InPreVaultPhase = false;
        SpawnXIsPinned = true;
        GroanCounter = 0;
        VaultTicks = 0;
        VaultDurationTicks = 0;
        VaultElapsedTicks = 0;
        VaultAnimTime = 0f;
        VaultAnimLastTime = -1f;
        VaultPoleDropped = false;
        VaultSpeed = 0f;
        TargetHandle = 0;
        ChilledTicks = 0;
        MindControlled = false;
        InPool = false;
        PoolHeight = PoolHeight.Normal;
        IceTrapTicks = 0;
        FreezeImmune = false;
        DamageImmune = false;
        AnimTicksPerFrame = 12;
        MindControlAnimTicksPerFrame = 18;
        Speed = definition.Speed;
        ZombieScale = 1f;
        GroanPitchMin = 0f;
        GroanPitchMax = 0f;
        MaxHealth = definition.Health;
        Health = definition.Health;
        HelmetMaxHealth = 0;
        ShieldMaxHealth = 0;
        HelmetHealth = 0;
        ShieldHealth = 0;
        HelmetType = 0;
        ShieldType = 0;
        HasVisualMuzzle = false;
        MuzzleLocalX = definition.Muzzle?.FallbackX ?? 40f;
        MuzzleLocalY = definition.Muzzle?.FallbackY ?? -5f;
        VisualBound = false;
        ProjectileDefinition = null;
        KernelButterPending = false;
        ButteredCounter = 0;
        EatingActive = false;
        ClearWalkBlendPending = false;
        LadderCarrying = false;
        LadderPlacing = false;
        LadderPlacementTicks = 0;
        LadderPlacingAnimTicks = 0;
                LadderPlacingAnimTime = 0f;
                LadderPlacingLoopReached = false;
        LadderClimbActive = false;
        LadderUseCol = -1;
        ShotActive = false;
        ShotTick = 0;
        ShotFrame = 0f;
        ShotReleasePending = false;
        ShotsFired = 0;
        ShotGeneration = 0;
        PendingShotTick = 0;
        PendingShotFrame = 0f;
        PendingShotGeneration = 0;
        ActiveShoot = null;
        ActiveShotRangeFlags = null;
        PendingShotRangeFlags = null;
        CactusIdleSnapshotPending = false;
        SplitPeaFrontShotTick = -1;
        SplitPeaBackShotTick = -1;
        DiggerPhase = 0;
        HasPickaxe = false;
        Underground = false;
        OffGroundOnly = false;
        HideGroundShadow = false;
        AshCorpseExtraOffsetX = 0f;
        AshAnimationOverride = string.Empty;
        IsBurnedPhase = false;
        BurnedPhaseCounter = 0;
        Flying = false;
        FlyingHealth = 0;
        FlyingMaxHealth = 0;
        BlowingAway = false;
        HasObject = false;
        RowYOffset = 0f;
        // R52: source mZombieRect.mY data (Bungee 22; Pogo component later overrides its own).
        BodyTopOffset = definition.Melee?.BodyTop ?? 0f;
        PogoAnimationResetPending = false;
        ReleaseWalkPending = false;
        BalloonFlyingRateFps = 0f;
        ShadowAddsAltitude = false;
        GaitDriven = false;
        WalkAnimation = definition.Walk?.Animation ?? string.Empty;
        WalkFrameCursor = 0f;
        WalkFrame = definition.Walk?.StartFrame ?? 0;
        WalkRateFps = 0f;
        WalkDeltaX = 0f;
        WalkDustIntervalLast = -1f;
        WalkDustIntervalCurrent = -1f;
        WalkDustAdvanceTick = -2;
        WalkHardCutPending = false;
        IdleAnimation = string.Empty;
        IdleRateFps = 0f;
        IdleStartNormalized = 0f;
        IdleChosen = false;
        IdleSeeked = false;
        StateAnimationRateFps = -1f;
        StateAnimationRateState = -1;
        FuseAnimationRateFps = 0f;
        MineArmedRateFps = 0f;
        MineGlowFrameCount = PotatoMineLightRules.InitialFrameCount;
        PlantIdleRateFps = -1f;
        PlantInitializeRateFps = 0f;
        BodyAnimationRateFps = 0f;
        PlantBlink = null;
        PlantShakeOffsetX = 0f;
        PlantShakeOffsetY = 0f;
        SleepAnimationRateFps = 0f;
        SleepAnimationStartTime = 0f;
        SleepReanimX = 0f;
        SleepReanimY = 0f;
        SleepReanimFrozen = false;
        DroppedLoot = false;
        ArmDropped = false;
        HeadDropped = false;
        ArmDropPending = false;
        HeadDropPending = false;
        ArmDropParticleRequested = false;
        HeadDropParticleRequested = false;
        HelmetDropParticleSuppressed = false;
        ShieldDropParticleSuppressed = false;
        ImmediateBodyRemoval = false;
        _flagDropTriggered = false;
        DeathStarted = false;
        DeathAnimation = string.Empty;
        DeathRateFps = 0f;
        DeathAnimationTicks = 0;
        DeathTicks = 0;
        DeathAnimTime = 0f;
        DeathAnimLastTime = -1f;
        FallingSoundTriggered = false;
        CorpseFade = -1;
        AshDeathStarted = false;
        AshRateFactor = 1f;
        _eatingWhenKilled = false;
        MowerSquashStarted = false;
        MowerSquashTicks = 0;
        MowerSquashUpdates = 0;
        ResetNightZombieState();
        ResetGraveRiseState();
        _components.Clear();
    }

    /// <summary>
    /// Original Zombie::Initialize 876-883: after all per-type initialization (and after the
    /// port's ArmorComponent OnSpawn has filled the armor pools) LittleTrouble sets
    /// mScaleZombie=.5 and divides body/helmet/shield(/flying) health by 4 with integer
    /// truncation. Max health is the already-divided value (source assigns max=health here).
    /// </summary>
    public void ApplyRuntimeZombieScale(float scale, int healthDivisor)
    {
        if (!IsZombie)
            return;
        if (!float.IsFinite(scale) || scale <= 0f)
            throw new ArgumentOutOfRangeException(nameof(scale));
        ZombieScale = scale;
        // Zombie::Initialize calls UpdateAnimSpeed after the scale block: the _ground walk
        // playback rate is divided by mScaleZombie (WalkerComponent.ScaleAwareRate repeats
        // this every tick). Components have just computed the scale-1 rate in OnSpawn.
        if (scale != 1f && GaitDriven && WalkRateFps > 0f)
            WalkRateFps /= scale;
        if (healthDivisor <= 1)
            return;
        MaxHealth /= healthDivisor;
        Health = MaxHealth;
        if (HelmetMaxHealth > 0)
        {
            HelmetMaxHealth /= healthDivisor;
            HelmetHealth /= healthDivisor;
        }
        if (ShieldMaxHealth > 0)
        {
            ShieldMaxHealth /= healthDivisor;
            ShieldHealth /= healthDivisor;
        }
        // Zombie::Initialize 876-883: LittleTrouble also divides mFlyingHealth by 4.
        if (FlyingMaxHealth > 0)
        {
            FlyingMaxHealth /= healthDivisor;
            FlyingHealth /= healthDivisor;
        }
    }

    /// <summary>v1.0.21: per-spawn body health override (Final Boss challenge 60000; Zombie.cpp:697
    /// IsAdventureMode()?40000:60000). Called before component OnSpawn so BossComponent observes
    /// the variant health pool at initialization (no post-spawn damage-index jump).</summary>
    public void ApplyBodyHealthOverride(int health)
    {
        if (!IsZombie || health <= 0)
            return;
        MaxHealth = health;
        Health = health;
    }

    public void AddComponent(IActorComponent component) => _components.Add(component);

    public T? GetComponent<T>() where T : class, IActorComponent
    {
        foreach (var component in _components)
        {
            if (component is T typed)
                return typed;
        }

        return null;
    }

    public bool HasComponent(string type)
    {
        foreach (var component in _components)
        {
            if (string.Equals(component.Type, type, StringComparison.OrdinalIgnoreCase))
                return true;
        }

        return false;
    }

    /// <summary>Called every rendered frame by the Godot Actor; keeps the true reanim muzzle in sync.</summary>
    public void SetVisualMuzzle(float localX, float localY)
    {
        MuzzleLocalX = localX;
        MuzzleLocalY = localY;
        HasVisualMuzzle = true;
    }

    /// <summary>Applies/refreshes the chill countdown. Returns true only on a 0 → positive transition.</summary>
    public bool ApplyChill(int ticks, float speedFactor)
    {
        if (ticks <= 0)
            return false;
        var newlyChilled = ChilledTicks <= 0;
        ChilledTicks = Math.Max(ChilledTicks, ticks);
        ChillSpeedFactor = Math.Clamp(speedFactor, 0.05f, 1f);
        return newlyChilled;
    }

    /// <summary>1051 Plant::UpdateProductionPlant 1016-1021 (shared by MakesSun() and
    /// SEED_MARIGOLD through Plant.cpp:2589): after the launch counter is decremented, while
    /// it is <=100 the eaten-flash countdown is raised to
    /// max(old, round(TodAnimateCurve(100,0,counter,0,100,CURVE_LINEAR))) = max(old,100-counter).
    /// The same tick's Plant::Animate (3466-3468) then decrements it (Step plant tail).</summary>
    public void RefreshProductionFlash(int launchCounter, int glowTicks = 100)
    {
        if (glowTicks <= 0 || launchCounter > glowTicks)
            return;
        // TodAnimateCurveFloatTime -> TodCurveEvaluateClamped: age>=1 (launch counter
        // below 0, e.g. Marigold's legal initial roll 0 then -- = -1) returns the end 100.
        var glow = Math.Clamp(glowTicks - launchCounter, 0, glowTicks);
        if (glow > EatenFlashCountdown)
            EatenFlashCountdown = glow;
    }

    /// <summary>Original Plant::Animate 3453-3469 decrements both eaten countdowns once per
    /// 100 Hz update, AFTER UpdateAbilities/UpdateProductionPlant and BEFORE AnimateNuts.
    /// ActorSimulation.Step calls this in that exact Plant::Animate position. A countdown
    /// written by an event during hostTick N is already the post-Animate value when a
    /// non-plants-first legacy tick order visits the plant after the zombie, so it skips one
    /// decrement for that tick.</summary>
    public void TickEatenCountdowns(int hostTick = -1)
    {
        if (RecentlyEatenCountdown > 0 && !(hostTick >= 0 && RecentlyEatenSetTick == hostTick))
            RecentlyEatenCountdown--;
        if (EatenFlashCountdown > 0 && !(hostTick >= 0 && EatenFlashSetTick == hostTick))
            EatenFlashCountdown--;
    }

    /// <summary>Zombie::Update tail: the hit-flash / shield-flash / shield-recoil clocks each
    /// advance once per 100 Hz source tick (mJustGotShotCounter 25..1, shield 25..1, recoil 12..1).
    /// </summary>
    public void TickHitFlashCountdowns()
    {
        if (JustGotShotCounter > 0)
            JustGotShotCounter--;
        if (ShieldJustGotShotCounter > 0)
            ShieldJustGotShotCounter--;
        if (ShieldRecoilCounter > 0)
            ShieldRecoilCounter--;
    }

    /// <summary>
    /// Applies shield, then helmet, then body damage. Returns true when the body died.
    /// The threshold checks are the original UpdateDamageStates order: arm first, then
    /// head, both before PlayDeathAnim. The arm requires the remaining body health to be
    /// greater than zero (a single lethal hit can skip the arm but still drops the head).
    /// DamageFlags mirror the original TakeDamage routing: HelmetOnly takes the TakeHelmDamage
    /// path (helmet only, overflow discarded, never kills); BypassShield skips the shield;
    /// HitsShieldAndBody lets the shield absorb while still applying the full hit to armor/body.
    /// </summary>
    public bool ApplyDamage(int amount, DamageKind kind = DamageKind.Normal, DamageFlags flags = DamageFlags.None)
    {
        // R163: no blanket Imp thrown/landing immunity here. Zombie::TakeDamage (GOTY 8042)
        // never checks the phase; reach is the caller's EffectedByDamage gate. Thrown Imps are
        // an off-ground damage class (only masks with DAMAGES_OFF_GROUND=16 reach them; the
        // 127 Cherry/Doom/Jalapeno/Cob explosions do, a range-1 pea does not) and LANDING is
        // an ordinary target again. Lethal burn -> ApplyBurn immediate DieWithLoot and lethal
        // DoesntLeaveBody -> DieNoLoot, both without anim_death.
        // W5 M10 Zomboss: all damage reduces 40000 body HP but floors at 1; BossComponent
        // enters BossDie/Defeated when health<=1. No ordinary corpse/take-damage death path.
        if (IsBossZombie)
        {
            if (amount <= 0 || !IsAlive || Health <= 1) return false;
            // 1051 TakeBodyDamage 7771-7781: every non-DoesntCauseFlash hit also sets the
            // 25-tick mJustGotShotCounter (DrawReanim 5630-5636 additive flash), and
            // DAMAGE_FREEZE calls ApplyChill(false) (1000 ticks, 0.4 speed).
            if (!flags.HasFlag(DamageFlags.DoesntCauseFlash)) { JustGotShotCounter = 25; PendingBossShieldHitCues++; }
            if (flags.HasFlag(DamageFlags.Freeze)) ApplyChill(1000, 0.4f);
            Health = Math.Max(1, Health - amount);
            return false;
        }
        if (amount <= 0 || !IsAlive)
            return false;
        // W5 Zombie::EffectedByDamage 8107-8115: Bungee only AT_BOTTOM/GRABBING; an airdropped
        // zombie cannot be hit while HEIGHT_GETTING_BUNGEE_DROPPED.
        if (IsZombie && IsBungeeZombie && BungeePhase is not (6 or 7))
            return false;
        if (BungeeDropImmune)
            return false;
        if (kind == DamageKind.Eaten && (!CanBeEaten || IsAwakeChewImmune))
            return false;
        if (flags.HasFlag(DamageFlags.Burn))
            return ApplyBurn();
        // Zombie::TakeDamage 7977-7980 early return for PHASE_JACK_IN_THE_BOX_POPPING.
        // Burn is above on purpose: Zombie::ApplyBurn has no phase check. MowDown is also
        // above this gate: LawnMower::MowZombie calls Zombie::MowDown, never TakeDamage, so
        // a popping Jack can be flattened (PHASE_ZOMBIE_MOWERED stops its explosion).
        if (DamageImmune && kind != DamageKind.Mower)
            return false;
        if (flags.HasFlag(DamageFlags.HelmetOnly))
        {
            // Original Wall-nut Bowling helmet branch calls Zombie::TakeHelmDamage(900, 0)
            // directly. Its remaining damage is discarded: even a lethal-looking overkill
            // never enters body health or starts the death timeline.
            ApplyHelmetOnlyDamage(amount, flags);
            return false;
        }

        // R11-O2/Rounds24: ordinary MowDown 8625-8626 unconditionally calls DropShield(0U) and
        // DropHelm(0U) BEFORE type branches and the LawnMoweredZombie overlay. Do this before
        // generic damage arithmetic so high helmets (e.g. Z_32 Tallnut head 2200 > 1800) cannot
        // absorb the mower hit, and every normal-branch armor is dropped at T. Newspaper rip/
        // surprise/StopEating remains handled by ActorSimulation after this call (it captured
        // the pre-hit shield state before invoking us); presentation sees the cleared armor.
        if (kind == DamageKind.Mower && Definition.MowerSquash is not null)
        {
            if (ButteredCounter > 0) ButteredCounter = 0;
            if (ShieldHealth > 0 || ShieldType != 0)
            {
                ShieldHealth = 0;
                ShieldType = 0;
                ShieldDropParticleSuppressed = false;
                // R107 MowDown DropShield LADDER -> DetachShield 8859-8877: clear carrying
                // state before the wrapper StartWalkAnim(0) so ordinary .23..37 + Rand(2) run.
                if (Definition.Ladder is not null)
                {
                    LadderCarrying = false;
                    LadderPlacing = false;
                    LadderPlacementTicks = 0;
                    LadderPlacingAnimTicks = 0;
                LadderPlacingAnimTime = 0f;
                LadderPlacingLoopReached = false;
                    LadderClimbActive = false;
                    ComponentOwnsWalk = false;
                    WalkOverride = null;
                    WalkHardCutPending = true;
                    if (!EatingActive) Phase = ActorPhase.Walking;
                }
            }
            if (HelmetHealth > 0 || HelmetType != 0)
            {
                HelmetHealth = 0;
                HelmetType = 0;
                HelmetDropParticleSuppressed = false;
            }
        }

        var suppressFlash = flags.HasFlag(DamageFlags.DoesntCauseFlash);
        var remaining = amount;
        var shieldDepleted = false;
        if (ShieldHealth > 0 && !flags.HasFlag(DamageFlags.BypassShield))
        {
            var absorbed = Math.Min(ShieldHealth, remaining);
            ShieldHealth -= absorbed;
            remaining -= absorbed;
            shieldDepleted = ShieldHealth == 0;
            // Zombie::TakeShieldDamage (7607-7622): 25-tick shield flash, body counter clamped
            // to >=0 (a shield-only hit never starts a body flash), and the 12-tick recoil starts
            // only when the hit is not DoesntCauseFlash and does not also hit body/helmet.
            if (!suppressFlash)
            {
                ShieldJustGotShotCounter = 25;
                JustGotShotCounter = Math.Max(JustGotShotCounter, 0);
                if (!flags.HasFlag(DamageFlags.HitsShieldAndBody))
                    ShieldRecoilCounter = 12;
            }
            // Zombie::TakeDamage: DAMAGE_HITS_SHIELD_AND_BODY resets aDamageRemaining = theDamage
            // after TakeShieldDamage, so the full hit also reaches helmet/body.
            if (flags.HasFlag(DamageFlags.HitsShieldAndBody))
                remaining = amount;
        }

        var helmetDepleted = false;
        if (remaining > 0 && HelmetHealth > 0)
        {
            var absorbed = Math.Min(HelmetHealth, remaining);
            HelmetHealth -= absorbed;
            remaining -= absorbed;
            helmetDepleted = HelmetHealth == 0;
            // Zombie::TakeHelmDamage (7724-7729): a real helmet hit sets the 25-tick body flash.
            if (!suppressFlash)
                JustGotShotCounter = 25;
        }
        // DropShield / DropHelm set mShieldType / mHelmType to NONE when the layer reaches 0.
        // The projectile impact sound was already chosen from the pre-hit type (DoImpact
        // calls PlayImpactSound first), so the breaking hit keeps the armor sound and only
        // subsequent hits see the cleared class and fall back to the body/plain foley.
        if (shieldDepleted)
        {
            ShieldType = 0;
            // R106: DropShield LADDER -> DetachShield 8859-8877 sets PHASE_ZOMBIE_NORMAL
            // (no longer carrying/placing), restores outerarm and StartWalkAnim(0) unless
            // eating. The wrapper starts the walk/RNG; here clear the logical carrying mode.
            if (Definition.Ladder is not null)
            {
                // R126 R23-VIS-01: DetachShield only changes phase/arms/StartWalkAnim; it never
                // cancels HEIGHT_UP_LADDER. A carrying Z22 may already be climbing an existing
                // ladder while still owning its 500 shield. Preserve climb-active / walk ownership
                // so StepClimb continues altitude to90 and starts Falling; only non-climbing
                // ground drops clear them. WalkOverride is still cleared (ordinary StartWalkAnim
                // selection replaces the carry gait) and the climb advances with the new walk.
                var wasClimbingLadder = LadderClimbActive;
                LadderCarrying = false;
                LadderPlacing = false;
                LadderPlacementTicks = 0;
                LadderPlacingAnimTicks = 0;
                LadderPlacingAnimTime = 0f;
                LadderPlacingLoopReached = false;
                if (!wasClimbingLadder)
                {
                    LadderClimbActive = false;
                    ComponentOwnsWalk = false;
                }
                WalkOverride = null;
                WalkHardCutPending = true;
                if (EatingActive)
                {
                    // R107 DATA-01 / source DetachShield 8866-8871: eating restarts
                    // PlayZombieReanim("anim_eat",...,0) => mAnimTime=0, last=-1. Keep
                    // Attacking (no StartWalkAnim/RNG) and reset the eat cursor.
                    EatAnimTime = 0f;
                    EatAnimLastTime = -1f;
                    EatRestartPending = true; // R120 DetachShield PlayZombieReanim anim_eat LOOP blend20 at frame0 immediately
                }
                else
                {
                    // R126 R23-MECH-01: leaving the pre-beat fake Attacking(!EatingActive)
                    // anim_laddereat pose via DetachShield is the R112/R114 hard-cut exit:
                    // clear its residual blend snapshot. Never set this for real EatingActive
                    // (R120 must keep anim_eat StartBlend20 -> 19 frozen decay); ordinary walking
                    // and placing detaches also keep their existing blend state.
                    if (Phase == ActorPhase.Attacking) ClearWalkBlendPending = true;
                    Phase = ActorPhase.Walking;
                }
            }
        }
        if (helmetDepleted)
            HelmetType = 0;
        if (flags.HasFlag(DamageFlags.DoesntLeaveBody))
        {
            // Zombie::DropShield / DropHelm: the DoesntLeaveBody bit suppresses the drop
            // particle while still performing the armor depletion itself.
            if (shieldDepleted)
                ShieldDropParticleSuppressed = true;
            if (helmetDepleted)
                HelmetDropParticleSuppressed = true;
        }

        if (remaining > 0)
        {
            Health -= remaining;
            // Zombie::TakeBodyDamage (7828-7833): the body (and all base-group tracks such as
            // helmet/hair) flashes; helmet-only hits above already set the same counter.
            if (!suppressFlash)
                JustGotShotCounter = 25;
            // r116 3-6 ZOMBONI GetBodyDamageIndex: <1/3 max -> 2, <2/3 -> 1 (image override stage).
            if (Definition.HasComponent("zamboni"))
            {
                ZamboniDamageStage = Health < MaxHealth / 3 ? 2 : Health < (MaxHealth * 2) / 3 ? 1 : 0;
            }
            // Zombie::TakeBodyDamage 7877-7896: CATAPULT uses the same GetBodyDamageIndex
            // body image stages. Stage 1 swaps the siding; entering stage 2 emits the attached
            // ZAMBONI_SMOKE burst. (Presentation consumes CatapultDamageStage.)
            if (Definition.HasComponent("catapult"))
                CatapultDamageStage = Health < MaxHealth / 3 ? 2 : Health < (MaxHealth * 2) / 3 ? 1 : 0;
        }

        // r116 3-7 Zombie::TakeBodyDamage 7844-7857: a ZOMBONI body hit carrying DAMAGE_SPIKE
        // sets both damage2 overrides and calls ZamboniDeath(flags) at once, even when the body
        // health is still positive. ActorSimulation.ApplyDamage sees this transition and starts
        // the spike death (tire pop / wheelie / 280 tick countdown); normal deaths are unchanged.
        if (remaining > 0 && Definition.HasComponent("zamboni") && flags.HasFlag(DamageFlags.Spike))
        {
            if (Health < 0) Health = 0;
            ArmDropPending = false;
            HeadDropPending = false;
            _eatingWhenKilled = false;
            Phase = ActorPhase.Dying;
            return true;
        }
        // Zombie::TakeBodyDamage 7877-7884 -> CatapultDeath(6541-6560): every DAMAGE_SPIKE
        // hit and every lethal body hit goes through CatapultDeath instead of PlayDeathAnim.
        // Spike starts the 280-tick anim_bounce/tire/smoke dying state (Dying, not removed).
        // Other lethal hits are DieWithLoot immediate: no anim_death, just explosion FX.
        if (remaining > 0 && Definition.HasComponent("catapult") &&
            (flags.HasFlag(DamageFlags.Spike) || Health <= 0))
        {
            if (Health < 0) Health = 0;
            ArmDropPending = false;
            HeadDropPending = false;
            _eatingWhenKilled = false;
            if (flags.HasFlag(DamageFlags.Spike))
            {
                Phase = ActorPhase.Dying;
                CatapultSpikeDeathActive = true;
                CatapultSpikeDeathElapsed = 0;
                Speed = 0f;
                return true;
            }
            Phase = ActorPhase.Dead;
            RemoveRequested = true;
            ImmediateBodyRemoval = true;
            return true;
        }

        // Eating feedback is applied even on the lethal chew (Zombie::EatPlant sets
        // mRecentlyEatenCountdown=50 before the health<=0 -> SOUND_GULP + Die branch).
        if (kind == DamageKind.Eaten && IsPlant)
        {
            RecentlyEatenCountdown = 50;
        }

        // MowDown replaces the whole death path: it does not run the arm/head
        // critical thresholds (those belong to PlayDeathAnim / DropHead / DropArm).
        var mowerKill = kind == DamageKind.Mower && Definition.MowerSquash is not null;
        // r118 residual-b B-05: Zombie::CanLoseBodyParts 3493-3505 excludes IsBobsledTeamWithSled()
        // (GetBobsledPosition != -1: sliding/boarding/crashing). Arm/head threshold drops only
        // start once the sled team has crashed and the leftover walkers are detached.
        if (Definition.DamageStates is { } damageStates && !mowerKill && !IsBobsledTeamWithSled)
        {
            var suppressDropParticles = flags.HasFlag(DamageFlags.DoesntLeaveBody);
            // Zombie::DropArm guards: mShieldType DOOR/NEWSPAPER returns while the shield
            // is attached, and PHASE_NEWSPAPER_READING returns even after a BypassShield hit.
            // Both are evaluated AFTER the shield arithmetic above: a hit that breaks the
            // newspaper clears ShieldType and enters DropShield's MADDENING phase, so the
            // same hit may drop the arm when the remaining body health is in (0, 2/3 max).
            // The component's State is advanced on the next PreTick, so the reading gate
            // also requires the newspaper shield to still be present after this hit.
            var newspaperStillReading = Definition.Newspaper is not null &&
                                        State == NewspaperComponent.StateReading && ShieldHealth > 0;
            var armBlockedByShield = ArmorFoley.BlocksArmDrop(ShieldType);
            if (!ArmDropped && !armBlockedByShield && !newspaperStillReading && BodyHealth > 0 &&
                BodyHealth < (BodyMaxHealth * damageStates.ArmNumerator) / damageStates.ArmDenominator)
            {
                ArmDropped = true;
                if (!suppressDropParticles)
                {
                    ArmDropPending = true;
                    ArmDropParticleRequested = true;
                }
            }

            if (!HeadDropped &&
                BodyHealth < (BodyMaxHealth * damageStates.HeadNumerator) / damageStates.HeadDenominator)
            {
                // R106 Zombie::DropHead 3514-3523: losing the head first clears butter
                // immobilization (mButteredCounter=0, UpdateAnimSpeed) before mHasHead=false.
                if (ButteredCounter > 0) ButteredCounter = 0;
                HeadDropped = true;
                if (!suppressDropParticles)
                {
                    HeadDropPending = true;
                    HeadDropParticleRequested = true;
                    // DropHead calls DropFlag only after its DoesntLeaveBody early return.
                    if (Definition.Reanim?.Companion?.Drop is not null)
                        _flagDropTriggered = true;
                }
            }
        }

        if (Health <= 0)
        {
            // r116 3-6 ZOMBONI Zombie::TakeBodyDamage -> ZamboniDeath (6505-6539, non-spike):
            // AddPvzpParticle(ZAMBONI_EXPLOSION at mPos+80,60) then DieWithLoot() then
            // FOLEY_EXPLOSION. DieWithLoot is immediate (no anim_death); ActorSimulation reports
            // the explosion particle/cue for this RemoveRequested zamboni.
            if (Definition.HasComponent("zamboni"))
            {
                Health = 0;
                ArmDropPending = false;
                HeadDropPending = false;
                _eatingWhenKilled = false;
                Phase = ActorPhase.Dead;
                RemoveRequested = true;
                ImmediateBodyRemoval = true;
                return true;
            }
            Health = 0;
            // r116 3-8 Zombie::PlayDeathAnim 8918-8922: a DOLPHIN_RIDER killed in any phase other
            // than PHASE_DOLPHIN_WALKING_IN_POOL calls DieNoLoot immediately (no death clip, no
            // limb Drops, no StopEating reroll, not a corpse). Only WALKING_IN_POOL falls through
            // to the ordinary anim_death timeline.
            if (Definition.HasComponent("dolphinrider") && DolphinPhase != DolphinRiderPhase.WalkingInPool)
            {
                ArmDropPending = false;
                HeadDropPending = false;
                _eatingWhenKilled = false;
                Phase = ActorPhase.Dead;
                RemoveRequested = true;
                ImmediateBodyRemoval = true;
                return true;
            }
            // R111 true mIsEating (not the frame-event Attacking pose): a pre-beat zombie
            // has EatingActive=false; PlayDeathAnim's StopEating returns without RNG reroll.
            var wasEating = EatingActive;
            EatingActive = false;
            EatRestartPending = false; // R121: death/StopEating interruption invalidates a pending anim_eat restart
            if (wasEating)
            {
                // Zombie::PlayDeathAnim calls StopEating (0x52f440) BEFORE setting the
                // dying phase. StopEating clears mIsEating so the eating branch no longer
                // runs; mirror that by clearing the eat cursor/countdown here. BeginDeath
                // performs StopEating's StartWalkAnim(20) speed/walk reroll.
                _eatingWhenKilled = true;
                AttackCooldown = 0;
                EatAnimTime = 0f;
                EatAnimLastTime = -1f;
                WalkDeltaX = 0f;
            }
            Phase = ActorPhase.Dying;
            // Original PlayDeathAnim (GOTY 8941-8948): DAMAGE_DOESNT_LEAVE_BODY (0x12 burn
            // TakeDamage carries it) calls DieNoLoot immediately for ordinary zombies — no
            // normal death clip, no limb particles. Boss (0x19) and Gargantuars (0x17/0x20)
            // keep their normal death in the original and therefore fall through here.
            if (flags.HasFlag(DamageFlags.DoesntLeaveBody) &&
                Definition.LegacyIndex is not (0x19 or 0x17 or 0x20))
            {
                ArmDropPending = false;
                HeadDropPending = false;
                _eatingWhenKilled = false;
                Phase = ActorPhase.Dead;
                RemoveRequested = true;
                ImmediateBodyRemoval = true;
            }
            // r116 3-3 Zombie::PlayDeathAnim 8923-8927: a Snorkel killed on land
            // (PHASE_SNORKEL_WALKING) or while diving (PHASE_SNORKEL_INTO_POOL) DieNoLoot()s
            // at once — no death clip, no limb/armor particles, not a corpse.
            // R13-M01: that is the ordinary PlayDeathAnim branch ONLY. Ordinary MowDown normal
            // branch (mowerKill) adds LawnMoweredZombie and sets MOWERED; it never calls
            // PlayDeathAnim before UpdateMowered's 51-tick DieWithLoot. Do not let the Snorkel
            // immediate-DieNoLoot special swallow the mower squash.
            if (!mowerKill && Definition.HasComponent("snorkel") &&
                SnorkelPhase is SnorkelPhase.Walking or SnorkelPhase.IntoPool)
            {
                ArmDropPending = false;
                HeadDropPending = false;
                _eatingWhenKilled = false;
                Phase = ActorPhase.Dead;
                RemoveRequested = true;
                ImmediateBodyRemoval = true;
            }
            return true;
        }

        return false;
    }

    /// <summary>
    /// Zombie::ApplyBurn state transition (local 1.0.0.1051 FUN_00532b70). Returns true when
    /// the zombie died. BODY health (never shield/helmet) decides the branch:
    ///   mBodyHealth &gt;= BurnDefinition.Threshold (default 1800) OR boss type 0x19 →
    ///     TakeDamage(1800, 0x12) / profile.Damage, profile.Flags and return;
    ///   otherwise → charred death: AshDeathStarted, health 0, immediate removal (DieWithLoot).
    /// Shield/helmet health is left untouched by the charred branch (the original never calls
    /// DropShield/DropHelm/UpdateDamageStates there). ActorSimulation.ApplyBurn rolls the
    /// original RandRangeFloat(0.9, 1.1) rate factor from the shared host RNG.
    /// </summary>
    public bool ApplyBurn()
    {
        if (!IsAlive || !IsZombie || AshDeathStarted)
            return false;
        // R107 Zombie::ApplyBurn 8689: clears butter on entry (both charred and 1800-damage branches).
        if (ButteredCounter > 0) ButteredCounter = 0;
        EatingActive = false;
        EatRestartPending = false; // R121: burn interruption
        var profile = Definition.Burn ?? BurnDefinition.Default;
        if (BodyHealth >= profile.Threshold || Definition.LegacyIndex == 0x19)
            return ApplyDamage(profile.Damage, DamageKind.Explosion, profile.Flags);

        AshDeathStarted = true;
        AshRateFactor = 1f;
        ArmDropPending = false;
        HeadDropPending = false;
        _eatingWhenKilled = false;
        Health = 0;
        Phase = ActorPhase.Dead;
        RemoveRequested = true;
        return true;
    }

    /// <summary>ActorSimulation.ApplyBurn rolls the original charred rate multiplier once.</summary>
    public void SetAshRateFactor(float factor) => AshRateFactor = Math.Clamp(factor, 0.0001f, 100f);

    /// <summary>
    /// Zombie::DieWithLoot (local 1.0.0.1051 0x5302f0 → DieNoLoot 0x530510 + DropLoot 0x530170).
    /// Kills the zombie directly: DieNoLoot deletes body/overlay/special-head reanims, sets
    /// mDead and returns WITHOUT TakeDamage, armor drops, DropHead/DropArm, PlayDeathAnim or
    /// UpdateDeath/mZombieFade. Nothing here consumes RNG. The presentation sees
    /// ImmediateBodyRemoval and hides the sprite + shadow without playing anim_death; the
    /// bridge removes the actor at the end of this same 100 Hz tick. DropLoot's level-award
    /// part is owned by LevelRuntime (last-zombie reward); no regular coin drop exists in
    /// this runtime. Used generically by Chomper's swallow; callers decide eligibility.
    /// </summary>
    public bool DieWithLoot()
    {
        if ((!IsAlive && !IsBobsledBurned && !IsBurnedPhase && Phase != ActorPhase.Dying) || !IsZombie)
            return false;
        Health = 0;
        ArmDropPending = false;
        HeadDropPending = false;
        ArmDropParticleRequested = false;
        HeadDropParticleRequested = false;
        _eatingWhenKilled = false;
        DeathStarted = false;
        DeathAnimation = string.Empty;
        DeathTicks = 0;
        CorpseFade = -1;
        if (ButteredCounter > 0) ButteredCounter = 0; // R107 DieWithLoot/death clears butter overlay
        EatingActive = false;
        EatRestartPending = false; // R121: removal/death interruption
        ImmediateBodyRemoval = true;
        Phase = ActorPhase.Dead;
        RemoveRequested = true;
        return true;
    }

    /// <summary>
    /// Zombie::TakeHelmDamage path: subtract min(HelmetHealth, amount) from the helmet only.
    /// Overflow is discarded (no shield/body damage, no arm/head thresholds, no death).
    /// Returns the armor health actually absorbed (0 = no helmet target or invalid amount).
    /// Visual armor stages/drop react to HelmetHealth reaching zero on the next visual sync.
    /// </summary>
    public int ApplyHelmetOnlyDamage(int amount, DamageFlags flags = DamageFlags.None)
    {
        if (amount <= 0 || !IsAlive || HelmetHealth <= 0)
            return 0;
        // TakeHelmDamage(theDamage, flags) sets mJustGotShotCounter=25 unless DoesntCauseFlash.
        if (!flags.HasFlag(DamageFlags.DoesntCauseFlash))
            JustGotShotCounter = 25;
        var absorbed = Math.Min(HelmetHealth, amount);
        HelmetHealth -= absorbed;
        if (HelmetHealth == 0)
            HelmetType = 0; // DropHelm ends with mHelmType = HELMTYPE_NONE
        return absorbed;
    }

    /// <summary>
    /// Zombie::TakeShieldDamage arithmetic (local 0x530bc0 / GOTY 7607-7631): subtract
    /// min(ShieldHealth, amount) from the shield pool and discard the overflow. Helmet,
    /// body health, limb thresholds, phase and death are never touched, and a live zombie
    /// stays alive when its shield reaches zero (newspaper MAD is driven by the shield
    /// component on the next PreTick once ShieldHealth is zero). Also mirrors
    /// TakeShieldDamage's flash/recoil counters: 25-tick shield flash and 12-tick recoil
    /// unless DAMAGE_DOESNT_CAUSE_FLASH; HitsShieldAndBody skips recoil. Returns the actual
    /// shield HP absorbed (0 = no shield / invalid amount). Foley and newspaper drop
    /// side effects belong to ActorSimulation.ApplyShieldOnlyDamage.
    /// </summary>
    public int ApplyShieldOnlyDamage(int amount, DamageFlags flags = DamageFlags.None)
    {
        if (amount <= 0 || !IsAlive || !IsZombie || ShieldHealth <= 0)
            return 0;
        if (!flags.HasFlag(DamageFlags.DoesntCauseFlash))
        {
            ShieldJustGotShotCounter = 25;
            JustGotShotCounter = Math.Max(JustGotShotCounter, 0);
            if (!flags.HasFlag(DamageFlags.HitsShieldAndBody))
                ShieldRecoilCounter = 12;
        }
        var absorbed = Math.Min(ShieldHealth, amount);
        ShieldHealth -= absorbed;
        if (ShieldHealth == 0)
        {
            ShieldType = 0; // DropShield ends with mShieldType = SHIELDTYPE_NONE
            if (flags.HasFlag(DamageFlags.DoesntLeaveBody))
                ShieldDropParticleSuppressed = true;
        }
        return absorbed;
    }

    /// <summary>
    /// Zombie::PlayDeathAnim (GOTY 8959-8962) calls DropShield(1U) for every still-attached
    /// shield before the death clip starts. The original DropShield branch already owns
    /// StopEating, the detach tracks and the drop particle; this state transition is the
    /// remaining mShieldType = NONE / mShieldHealth = 0 tail shared by all shield classes
    /// (DetachShield 8846-8887). Returns the pre-drop shield type for the caller's cue routing.
    /// </summary>
    public int DropShieldAtDeath()
    {
        var shieldType = ShieldType;
        if (shieldType == 0)
            return 0;
        ShieldHealth = 0;
        ShieldType = 0;
        return shieldType;
    }

    /// <summary>Zombie::CanLoseBodyParts 3493-3505: part drops are skipped for vehicles,
    /// bungee/gargantuar/boss types, flying zombies and the sled team. Data decides whether
    /// this actor has head/arm tracks at all (DamageStates != null).</summary>
    public bool CanLoseBodyPartsForDrop => Definition.DamageStates is not null && !Flying && !IsBobsledTeamWithSled &&
        !Definition.HasComponent("zamboni") && !Definition.HasComponent("catapult") &&
        Definition.LegacyId is not ("BUNGEE_ZOMBIE" or "GARGANTUAR" or "REDEYE_GARGANTUAR" or "BOSS");

    /// <summary>Zombie::DropHead(0) for the MowDown puff branch (R6-D1): all guards of
    /// CanLoseBodyParts and mHasHead; sets the same persistent/pending/particle flags as the
    /// normal damage threshold drop so the next SyncVisualFrame creates the head particle.</summary>
    public bool DropHeadForMowDownPuff()
    {
        if (!CanLoseBodyPartsForDrop || HeadDropped)
            return false;
        HeadDropped = true;
        HeadDropPending = true;
        HeadDropParticleRequested = true;
        if (Definition.Reanim?.Companion?.Drop is not null)
            _flagDropTriggered = true;
        return true;
    }

    /// <summary>Zombie::DropArm(0) for the MowDown puff branch: sources 3885-3909 guards
    /// (CanLoseBodyParts, DOOR/NEWSPAPER shield attached blocks, Snorkel IntoPool / all
    /// DolphinRider phases / newspaper reading) plus mHasArm.</summary>
    public bool DropArmForMowDownPuff()
    {
        if (!CanLoseBodyPartsForDrop || ArmDropped)
            return false;
        if (ArmorFoley.BlocksArmDrop(ShieldType))
            return false;
        if (SnorkelPhase == SnorkelPhase.IntoPool || Definition.DolphinRider is not null)
            return false;
        if (Definition.Newspaper is not null && State == NewspaperComponent.StateReading && ShieldHealth > 0)
            return false;
        ArmDropped = true;
        ArmDropPending = true;
        ArmDropParticleRequested = true;
        return true;
    }

    /// <summary>Zombie::DropHelm(0) for the MowDown puff branch: clears attached helmet, letting
    /// ApplyArmorAppearance observe the depleted stage and emit the source armor particle.</summary>
    public bool DropHelmForMowDownPuff()
    {
        if (HelmetType == 0)
            return false;
        HelmetHealth = 0;
        HelmetType = 0;
        HelmetDropParticleSuppressed = false;
        return true;
    }

    /// <summary>Zombie::DropShield(0) for the MowDown puff branch: detaches any attached shield,
    /// allowing ApplyArmorAppearance to emit its depleted particle (flags 0 do not suppress).</summary>
    public int DropShieldForMowDownPuff()
    {
        var shieldType = ShieldType;
        if (shieldType == 0)
            return 0;
        ShieldHealth = 0;
        ShieldType = 0;
        ShieldDropParticleSuppressed = false;
        return shieldType;
    }

    public bool ConsumeArmDropPending()
    {
        if (!ArmDropPending)
            return false;
        ArmDropPending = false;
        return true;
    }

    public bool ConsumeHeadDropPending()
    {
        if (!HeadDropPending)
            return false;
        HeadDropPending = false;
        return true;
    }

    /// <summary>Zombie::DropHelm/DropShield skip the drop particle for DAMAGE_DOESNT_LEAVE_BODY.
    /// The Magnet-shroom removes the armor through the same depletion presentation (which hides
    /// the armor track and restores the hair tracks) but supplies its own magnet item instead
    /// of the DropHelm/DropShield particle, so it requests the same particle suppression.</summary>
    public void SuppressHelmetDropParticle() => HelmetDropParticleSuppressed = true;
    public void SuppressShieldDropParticle() => ShieldDropParticleSuppressed = true;

    /// <summary>
    /// Zombie::PlayDeathAnim selection (local 1.0.0.1051 0x533240). StartDeath/PlayDeathAnim
    /// first calls StopEating (0x52f440), which clears the eating flag and, when a body
    /// reanim exists, invokes StartWalkAnim(20): PickRandomSpeed then Rand(2) for walk clip,
    /// BEFORE the death rolls. For the default zombie rate RandRangeFloat(24, 30) is drawn
    /// before Rand(100); values &gt; 50 choose anim_death2 when the track exists, otherwise
    /// anim_death. PlayZombieReanim(track, PLAY_ONCE_AND_HOLD, blend 20, death rate).
    /// The clip is driven by 100 Hz ticks from 0 to frameCount, so 30/60/144 rendering
    /// cannot change it.
    /// </summary>
    public void BeginDeath(IActorHost host)
    {
        if (DeathStarted || MowerSquashStarted || RemoveRequested)
            return;
        // R107 Zombie::PlayDeathAnim 8918-8930 clears mButteredCounter on entering death.
        if (ButteredCounter > 0) ButteredCounter = 0;
        EatingActive = false; // PlayDeathAnim's StopEating clears mIsEating
        EatRestartPending = false; // R121: death/StopEating interruption

        // Zombie.cpp 8956: PlayDeathAnim first unconditionally kills attachments of type
        // REANIM_ZOMBIE_SURPRISE (AttachmentReanimTypeDie -> ReanimationDie). This must happen
        // before the later DropShield(1U) of PlayDeathAnim, which may create a fresh surprise.
        host.AttachmentReanimTypeDie(Handle, "Zombie_surprise");

        var stoppedEating = _eatingWhenKilled;
        _eatingWhenKilled = false;
        // r116 3-3 Zombie::StopEating 6811: Snorkel never calls StartWalkAnim (no speed / clip
        // reroll) — its pool eating phases are owned by SnorkelComponent.
        if (stoppedEating && !(Definition.HasComponent("snorkel") && ComponentOwnsWalk))
        {
            // StopEating -> StartWalkAnim(20) rerolls speed and walk clip even though this
            // death immediately replaces the clip. Keep the original RNG draw order for
            // the following death-rate and anim_death/anim_death2 draws.
            GetComponent<WalkerComponent>()?.RollStopEatingForDeath(this, host);
        }

        if (Definition.Death is not { } death)
            return;

        // R129 R27-MECH-02: PlayDeathAnim 8959-8962 drops any still-attached shield before
        // its DYING phase/death-rate rolls. A lethal BypassShield or HitsShieldAndBody hit can
        // leave the LADDER shield attached (normal TakeShieldDamage already handled the broken
        // case before BeginDeath). DropShield(1U) -> DetachShield LADDER non-eating branch does
        // StartWalkAnim(0): PickRandomSpeed float THEN Rand(2), both BEFORE death rate/Rand100.
        // Only this lethal death path; R127 partial non-lethal stays gated on actual drop.
        if (Definition.Ladder is not null && ShieldType == ArmorFoley.ShieldLadder && ShieldHealth > 0)
        {
            var wasClimbingLadderAtDeath = LadderClimbActive;
            LadderCarrying = false;
            LadderPlacing = false;
            LadderPlacementTicks = 0;
            LadderPlacingAnimTicks = 0;
            LadderPlacingAnimTime = 0f;
            LadderPlacingLoopReached = false;
            if (!wasClimbingLadderAtDeath)
                ComponentOwnsWalk = false;
            WalkOverride = null;
            WalkHardCutPending = true;
            _ = DropShieldAtDeath(); // PlayDeathAnim's DropShield(1U): clear shield type/health
            GetComponent<WalkerComponent>()?.StartWalkAnim(this, host); // speed + Rand(2) before death rolls
            DeathWalkPreludePending = true; // R130: present anim_walk frame0 hard-cut before death StartBlend20
        }

        // R129 R27-MECH-03: PlayDeathAnim 8976-8979 converts HEIGHT_UP_LADDER to
        // HEIGHT_FALLING. Preserve current Altitude/X; StepDeath then applies
        // UpdateZombieFalling (-1 altitude/tick) before death animation/cue each dying tick.
        // Also leaves an already-Falling zombie to continue its fall during the death clip.
        if (LadderClimbActive)
        {
            Falling = true;
            LadderClimbActive = false;
            ComponentOwnsWalk = false;
            WalkOverride = null;
        }

        DeathStarted = true;
        // A data row with min == max is PlayDeathAnim's fixed-rate branch (football 24.0f,
        // GOTY Zombie.cpp:8982-8985). It must not consume RandRangeFloat: the original only
        // takes the two random draws (rate then Rand(100)) in the generic 24..30fps else branch.
        DeathRateFps = death.RateMin == death.RateMax
            ? death.RateMin
            : death.RateMin + (float)host.Rng.NextFloatRange(death.RateMax - death.RateMin);
        // Zombie::PlayDeathAnim 9017 always consumes Rand(100) before checking whether
        // anim_death2 exists (9029). Zombie_paper has only anim_death (36 frames), so its
        // roll is still drawn but never selects an alternative clip.
        // v1.0.12 1051 Zombie.cpp 8956-8960: Gargantuar/Redeye play FOLEY_GARGANTUDEATH
        // in the fixed-rate death-rate branch, before the always-present Rand(100).
        if (!string.IsNullOrEmpty(death.DeathCue)) host.PlayCue(death.DeathCue);
        var deathAnimHit = host.Rng.NextBelow(100);
        var useAlternative = !string.IsNullOrWhiteSpace(death.AlternativeAnimation) &&
                             deathAnimHit > death.AlternativeThreshold;
        // r120 Zombie::PlayDeathAnim 9019-9023: mInPool && TrackExists(anim_waterdeath)
        // selects the water death clip. The rate and Rand(100) draws above are still
        // consumed first exactly like the source; the superlongdeath/death2 branches are
        // else-ifs and therefore never reached for an in-pool plain zombie.
        var useWater = InPool && !string.IsNullOrWhiteSpace(death.WaterAnimation);
        DeathAnimation = useWater ? death.WaterAnimation
            : useAlternative ? death.AlternativeAnimation : death.Animation;
        var frames = death.FramesFor(DeathAnimation);
        DeathAnimationTicks = Math.Max(1, (int)MathF.Ceiling(frames / MathF.Max(1f, DeathRateFps) * 100f));
        DeathTicks = 0;
        DeathAnimTime = 0f;
        DeathAnimLastTime = -1f;
        FallingSoundTriggered = false;
        CorpseFade = -1;
    }

    /// <summary>Frame cursor of the original one-shot death clip (0 .. frameCount-1).</summary>
    public float DeathAnimationFrame
    {
        get
        {
            if (Definition.Death is not { } death || string.IsNullOrEmpty(DeathAnimation))
                return 0f;
            var last = Math.Max(0f, death.FramesFor(DeathAnimation) - 1f);
            return Math.Min(last, DeathTicks * DeathRateFps / 100f);
        }
    }

    /// <summary>
    /// Zombie::UpdateDeath (0x5336b0) calls ShouldTriggerTimedEvent on the body
    /// reanimation before this tick's UpdateReanim. Reanimation::ShouldTriggerTimedEvent
    /// (0x473b70) requires mLastFrameTime > 0 and tests the half-open normal interval
    /// [last, current). For Z_01 the constants are 0.77 (anim_death) and 0.71
    /// (anim_death2) at local 0x67a198 / 0x67a19c; anim_superlongdeath is 0.788
    /// (0x67a1a0, checked first). The falling foley is 0x1c.
    /// Returns the cue name exactly once, when that timed event fires.
    /// </summary>
    public bool TryTakeDeathFallingCue(out string cue)
    {
        cue = string.Empty;
        // r120 Zombie::UpdateDeath 9101-9140 wraps the whole falling timed event in
        // `if (!mInPool)`: an in-pool death fades immediately and never plays the land
        // fall thud/falling cue.
        if (InPool || FallingSoundTriggered || !HasOriginalDeathTimeline || !DeathStarted || RemoveRequested)
            return false;
        var death = Definition.Death!;
        if (string.IsNullOrWhiteSpace(death.FallingSoundCue) || DeathAnimLastTime <= 0f || DeathRateFps <= 0f)
            return false;
        var eventTime = death.FallingSoundTimeFor(DeathAnimation);
        var last = DeathAnimLastTime;
        var current = DeathAnimTime;
        // PLAY_ONCE_AND_HOLD does not wrap, but keep the shared ShouldTriggerTimedEvent
        // interval rule for completeness (normal: [last,current), wrapped: [last,1) U [0,current)).
        var fired = current >= last
            ? eventTime >= last && eventTime < current
            : eventTime >= last || eventTime < current;
        if (!fired)
            return false;
        FallingSoundTriggered = true;
        cue = death.FallingSoundCue;
        return true;
    }

    /// <summary>
    /// UpdateDeath/Update: once the clip has held its last frame, mZombieFade starts at
    /// 100 and decrements once per 100 Hz tick; at 0 the zombie is removed (DieNoLoot).
    /// Returns true on the tick that asks the scene to remove this actor.
    /// </summary>
    public bool AdvanceDeathTimeline()
    {
        if (!HasOriginalDeathTimeline || !DeathStarted || RemoveRequested)
            return false;

        // R129 MECH OBS: source Zombie::Update calls UpdateDeath BEFORE UpdateReanim; the
        // clip's mLoopCount only becomes complete at the end of the tick that reaches animTime1.
        // Therefore hold/fade starts on the NEXT tick (mZombieFade=100 then decrements same tick),
        // and removal is clipTicks+100, not +99. wasClipComplete samples DeathAnimTime BEFORE
        // this tick's AdvanceDeathReanim; keep DeathAnimTime updating every dying tick.
        var wasClipComplete = DeathAnimTime >= 1f;
        AdvanceDeathReanim();
        DeathTicks++;
        if (DeathTicks < DeathAnimationTicks || !wasClipComplete)
            return false;

        if (CorpseFade < 0)
        {
            // r120 Zombie::UpdateDeath 9287-9289: mZombieFade = mInPool ? 10 : 100.
            // PoolHoldTicks already exists in data; it was never consumed before r120.
            CorpseFade = InPool ? Definition.Death!.PoolHoldTicks : Definition.Death!.HoldTicks;
            // The original UpdateDeath sets the fade and the same Update tick decrements it.
        }

        if (CorpseFade > 0)
            CorpseFade--;

        if (CorpseFade != 0)
            return false;

        RemoveRequested = true;
        Phase = ActorPhase.Dead;
        return true;
    }

    /// <summary>
    /// Reanimation::Update (0x471bc0) for the one-shot death clip: save the old
    /// mAnimTime as mLastFrameTime, then add mAnimRate * 0.01f / mFrameCount in
    /// float32. PLAY_ONCE_AND_HOLD clamps to 1.0 instead of wrapping.
    /// </summary>
    private void AdvanceDeathReanim()
    {
        if (Definition?.Death is not { } death || DeathRateFps <= 0f)
            return;
        var frames = death.FramesFor(DeathAnimation);
        if (frames <= 0)
            return;
        var step = DeathRateFps * 0.01f / frames;
        DeathAnimLastTime = DeathAnimTime;
        var next = DeathAnimTime + step;
        DeathAnimTime = next > 1f ? 1f : next;
    }

    /// <summary>
    /// Zombie::MowDown: enter PHASE_ZOMBIE_MOWERED with the body overlay driven from
    /// tick 0. Health is already zero; no normal death clip/fade is started.
    /// </summary>
    public bool BeginMowerSquash()
    {
        if (MowerSquashStarted || Definition.MowerSquash is not { } mower || RemoveRequested)
            return false;
        if (ButteredCounter > 0) ButteredCounter = 0; // R107 MowDown clears butter overlay/immobilization
        EatingActive = false;
        EatRestartPending = false; // R121: mower interruption
        MowerSquashStarted = true;
        MowerSquashTicks = 0;
        MowerSquashUpdates = 0;
        DeathStarted = false;
        DeathAnimation = string.Empty;
        CorpseFade = -1;
        _eatingWhenKilled = false;
        Health = 0;
        // R10-M01/R11-O1: Zombie::MowDown 8635-8643 calls DropHead(0) immediately for
        // NEWSPAPER, BALLOON and POGO before adding the LawnMoweredZombie overlay. Their heads
        // are therefore gone at T with the type-specific DropHead particle (+ extras) and
        // FOLEY_LIMBS_POP; at T+51 UpdateMowered DropHead(0) is a no-op and only DropArm runs.
        if (!HeadDropped && (Definition.Newspaper is not null || Definition.Balloon is not null || Definition.Pogo is not null))
        {
            HeadDropped = true;
            HeadDropPending = true;
            HeadDropParticleRequested = true;
        }
        // W4 Z_19: Zombie::MowDown 8640-8643 calls DropHead(0) then clears the POGO altitude.
        if (Definition.Pogo is not null)
            Altitude = 0f;
        // Zombie::MowDown 8631-8634: DropPole immediately at squash start (mHasObject=false);
        // presentation hides Definition.Vault.DropPoleHidePrefixes before the overlay.
        if (Definition.Vault is not null)
            VaultPoleDropped = true;
        // MowDown overwrites PHASE_JACK_IN_THE_BOX_POPPING: the TakeDamage immunity ends
        // with the phase (source checks mZombiePhase==POPPING, now MOWERED).
        DamageImmune = false;
        Phase = ActorPhase.Dying;
        return true;
    }

    /// <summary>
    /// UpdateMowered timing (EN 1.0.0.1051): Board::Update calls EffectSystem::Update (0x445890)
    /// which auto-updates every reanimation with mIsAttachment[+0x64]==0; MowDown leaves the
    /// LawnMoweredZombie overlay non-attachment. Zombie::Update (0x52AE60) starts with
    /// UpdateMowered (mLoopCount&gt;0) and ends with Zombie::UpdateReanim (0x52C310), which
    /// updates the overlay and the body again. So after the hit tick T (0 updates), every
    /// tick adds TWO overlay updates: T+1..T+50 reach 100 updates (mAnimTime 0.99999934),
    /// then the 101st update at the START of T+51 sets mLoopCount=1 and the same tick's
    /// UpdateMowered runs DropHead(0), DropArm(0), DieWithLoot. The body reanimation is an
    /// attachment (only its manual UpdateReanim call, once/tick). Returns true on T+51.
    /// </summary>
    public bool AdvanceMowerSquash()
    {
        if (!MowerSquashStarted || RemoveRequested)
            return false;
        var updateTicks = Math.Max(1, MowerUpdateTicks);
        if (MowerSquashUpdates >= updateTicks)
            return CompleteMowerSquash();

        // 1) Board::Update -> EffectSystem::Update: non-attachment reanimations are
        //    auto-updated once at the start of the tick.
        MowerSquashUpdates++;
        if (MowerSquashUpdates >= updateTicks)
        {
            // The 101st update lands at the start of T+51: mLoopCount=1, then this tick's
            // Zombie::Update runs UpdateMowered (DropHead/DropArm/DieWithLoot).
            return CompleteMowerSquash();
        }

        // 2) Zombie::UpdateReanim (0x52C310): the overlay is updated again at the end of
        //    the tick, and the still-walking body (attachment) advances once. Only world X
        //    movement stops during the squash.
        MowerSquashUpdates++;
        MowerSquashTicks++;
        AdvanceMowerBodyAnimation();
        return false;
    }

    private bool CompleteMowerSquash()
    {
        // Source order: DropHead(0); DropArm(0); DieWithLoot().
        if (Definition.DamageStates is not null)
        {
            if (!HeadDropped)
            {
                HeadDropped = true;
                HeadDropPending = true;
                HeadDropParticleRequested = true;
            }
            if (!ArmDropped)
            {
                ArmDropped = true;
                ArmDropPending = true;
                ArmDropParticleRequested = true;
            }
        }
        MowerSquashTicks = Math.Max(MowerSquashTicks + 1, MowerDurationTicks);
        RemoveRequested = true;
        Phase = ActorPhase.Dead;
        return true;
    }

    /// <summary>
    /// Continue the REANIM_LOOP walk cursor at mWalkRateFps while the mower overlay plays.
    /// Same frame-time step as WalkerComponent.AdvanceGait (rate/100 * (FrameCount-1)/FrameCount,
    /// wrap at FrameCount-1) but without any world X movement.
    /// </summary>
    private void AdvanceMowerBodyAnimation()
    {
        var walk = ActiveWalk;
        if (walk is null || walk.FrameCount <= 1 || WalkRateFps <= 0f)
            return;
        var span = walk.FrameCount - 1f;
        var position = WalkLocalFrame + WalkRateFps / 100f * (span / walk.FrameCount);
        while (position >= span)
            position -= span;
        while (position < 0f)
            position += span;
        var before = Math.Clamp((int)MathF.Floor(position), 0, walk.FrameCount - 2);
        WalkFrame = before;
        WalkFrameCursor = position - before;
    }

    /// <summary>Original draw luminance: alpha = clamp(255*mZombieFade/10, 0, 255).</summary>
    public float CorpseAlpha
    {
        get
        {
            if (CorpseFade < 0)
                return 1f;
            var divisor = Definition.Death?.FadeAlphaTicks ?? 10;
            if (divisor <= 0)
                return 1f; // optional hold mode: data sets FadeAlphaTicks=0
            return Math.Clamp(CorpseFade / (float)divisor, 0f, 1f);
        }
    }

    public void RequestRemove()
    {
        var firstRemoval = !RemoveRequested;
        RemoveRequested = true;
        Phase = ActorPhase.Dead;
        // R83 REVIEW19-MECH-01 (Plant.cpp 4955-4963 / Board.cpp 4035-4039): Plant::Die re-rolls
        // the now-exposed FlowerPot's animation rate on the shared board RNG at this exact
        // death point, before any later plant/zombie RNG consumer in the same tick. All death
        // paths (shovel, eat, explosion, Bungee, DoSpecial, etc.) converge on RequestRemove.
        if (firstRemoval && IsPlant && SimulationHost is { } host)
            FlowerPotComponent.RerollForUncoveredPotAfterPlantDeath(this, host);
    }

    public void MarkDying() => Phase = ActorPhase.Dying;
}

public interface IActorComponent
{
    string Type { get; }
    void OnSpawn(ActorInstance actor, ActorContext context);
    void Tick(ActorInstance actor, ActorContext context);
}

/// <summary>r139: optional second OnSpawn phase after ALL components' OnSpawn have run.
/// Dolphin Rider needs its WalkerComponent generic two speed rolls + Rand(2) first, then the
/// original type branch's PlayZombieReanim(anim_walkdolphin) + third PickRandomSpeed(.89..91).</summary>
public interface IPostSpawnActorComponent : IActorComponent
{
    void AfterSpawn(ActorInstance actor, ActorContext context);
}

/// <summary>W4: a component may react after the shared off-board LoadReanim (ChooseIdle) rolls.
/// Z_17 BALLOON_ZOMBIE draws its extra RandRangeFloat(8,10) + SetAnimRate after the idle rolls
/// (Zombie::Initialize 632-637 switch branch) - placing that draw in OnSpawn would swap the
/// shared RNG order against LoadReanim's Rand(4)/Rand(12..18)/Rand(0..0.99).</summary>
public interface IPostIdleChoiceActorComponent : IActorComponent
{
    void AfterIdleChoice(ActorInstance actor, ActorContext context);
}

/// <summary>Zombie::EatPlant 'triggered' seed family (Plant.cpp / Zombie.cpp 7065-7089): when a
/// zombie first reaches this plant in its chewing lifecycle the plant's special runs and no bite
/// damage is applied. BLOVER's DoSpecial is state-gated so repeat attempts are harmless.</summary>
public interface IOnEatAttemptActorComponent : IActorComponent
{
    void OnEatAttempt(ActorInstance plant, ActorInstance zombie, ActorContext context);
}
