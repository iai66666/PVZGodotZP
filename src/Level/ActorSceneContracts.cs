using Godot;
using PVZGodotZP.Core;
using PVZGodotZP.Actors;

namespace PVZGodotZP.Level;

/// <summary>
/// 预览/战斗 Actor 的场景适配契约。actor-runtime 提供 ActorCatalog + Actor/Sprite；
/// LevelScene 只通过本接口生成、启停 AI、移除、每 tick 推进，不直接引用旧 World/Entities。
/// </summary>
public interface IActorSceneBridge
{
    string Name { get; }
    bool RendersVisuals { get; }
    int ActiveCount { get; }
    IReadOnlyList<ActorSpawnRequest> SpawnRequests { get; }
    void Initialize(Node2D entityLayer, IActorSceneHost host);
    ActorSceneHandle Spawn(ActorSpawnRequest request);
    void SetAiEnabled(ActorSceneHandle handle, bool enabled);
    void Remove(ActorSceneHandle handle);
    /// <summary>Plant::mHighlighted presentation toggle; no-op for non-plant or unknown handles.</summary>
    void SetPlantHighlight(int handle, bool highlighted);
    void Tick(int tick);
    void Clear();
    bool TryGetActorIdForSeed(int seedIndex, out string actorId);
    bool TryGetActorIdForZombie(int typeIndex, out string actorId);
    /// <summary>Generic actor data lookup for runtime placement rules (e.g. ActorDefinition.Placement.RequiresGrave).</summary>
    bool TryGetActorDefinition(string actorId, out ActorDefinition definition)
    {
        definition = null!;
        return false;
    }
}

/// <summary>
/// r109 same-wave stagger support implemented by ActorSceneBridge. A wave trigger still runs the
/// complete original AddZombieInRow/Zombie::Initialize RNG draw block inside the trigger tick
/// (so variant/x/groan/speed/idle draws and wave health/threshold/countdown stay byte-identical);
/// the followers are created STAGED (hidden, not ticked, not in SnapshotActors/SpawnRequests and
/// not targetable) and are released onto the board one per interval tick by LevelRuntime.
/// Only bridges that implement this interface can stage; other/fake bridges keep the old all-at-once path.
/// </summary>
public interface IActorStagedSpawnBridge
{
    /// <summary>Number of created-but-not-yet-released wave zombies.</summary>
    int StagedActorCount { get; }
    /// <summary>Make the staged actor live/visible/ticking and record its SpawnRequest + Spawned event.</summary>
    bool ReleaseStagedActor(int handle);
    /// <summary>Armor-weighted Board::TotalZombiesHealthInWave contribution of a staged zombie (0 if not staged).</summary>
    int StagedZombieWaveHealth(int handle);
}

public readonly record struct ActorSpawnRequest(
    string ActorId,
    float WorldX,
    float WorldY,
    int Row,
    bool AiEnabled,
    bool IsPreview,
    string IdleAnimation,
    IReadOnlyList<string> HideTracks,
    // r44 / R43A-01. When true, ActorSimulation.Spawn executes the original Zombie::Initialize
    // placement roll (mPosX = data.InitializeSpawnX + Rand(data.InitializeSpawnXRandomRange),
    // +data.FlagWaveSpawnXBonus when IsFlagWave) on the shared RNG after the AddZombieInRow
    // variant draw and before the groan/speed rolls. WorldX then only is a pinned slot for
    // previews; the bridge records the actually spawned actor state X in SpawnRequests.
    bool RollInitializeSpawnX = false,
    bool IsFlagWave = false,
    // r45 / critic preview RNG: local CutScene::PlaceAZombie 0x439140 runs after this preview's
    // AddZombieInRow/Zombie::Initialize RNG draws. The bridge forwards this callback into
    // ActorSimulation.Spawn so street Y/X jitter is drawn at that exact interleaved point and
    // the final jittered WorldX/WorldY are stored in actor State, handle and SpawnRequests.
    // r46 / critic-r45-a R45A-03: the bridge replaces the request's pre-jitter WorldX/WorldY
    // with that final State position immediately after Actor.Spawn returns, before ZIndex or
    // any other presentation reads request.WorldY. WorldY is therefore the final jittered Y
    // in every presentation value, SpawnRequests, handle and event after the resolver runs.
    ActorPreviewPositionResolver? PreviewPosition = null,
    // r109: create the actor now (RNG/health identical to the original SpawnZombieWave loop)
    // but keep it hidden/non-ticking/untargetable until IActorStagedSpawnBridge.ReleaseStagedActor.
    // Only wave zombies after the first of their wave pass this flag.
    bool Staged = false,
    // r113: true ONLY for zombies created by LevelRuntime.SpawnWave (the normal wave generator
    // that rolls the right-entrance X). The scene bridge starts the 30-sim-tick alpha fade only
    // for these actors and only while the 16:9 wide stage is actually active. Preview, tutorial,
    // whack, grave-rise, summoned and explicit spawns leave this false and never fade.
    bool WaveEntranceFade = false,
    // LittleTrouble runtime Zombie::Initialize mScaleZombie / health divisor / groan pitch data.
    // Defaults are the ordinary zombie (scale 1, no division, no extra pitch draws).
    float ZombieScale = 1f,
    int ZombieHealthDivisor = 1,
    float GroanPitchMin = 0f,
    float GroanPitchMax = 0f,
    /// <summary>R149 P49: initial Imitater actor carries its chosen target canonical seed id;
    /// morphed target actor carries the same id with IsImitaterCopy=true.</summary>
    string ImitaterTargetId = "",
    bool IsImitaterCopy = false,
    /// <summary>R165 original SEED_LEFTPEATER (Vasebreaker-only): mirrored Repeater that shoots left.</summary>
    bool LeftFacingShooter = false,
    /// <summary>v1.0.21: per-spawn zombie body health override (Final Boss challenge 60000,
    /// Zombie.cpp:697). 0 = actor definition health. Applied before component OnSpawn.</summary>
    int BodyHealthOverride = 0,
    /// <summary>v1.0.21 ZomBotany 2: the forced pool-stage ducky preview substitute (Z_27) must
    /// activate its pool water appearance for this preview slot only (CutScene::PlaceAZombie
    /// assigns the Zombie_duckytube render group after AddZombieInRow).</summary>
    bool PreviewPoolAppearance = false);

public readonly record struct ActorSceneHandle(
    int Id,
    string ActorId,
    float WorldX,
    float WorldY,
    int Row,
    bool AiEnabled);

public readonly record struct ActorProjectileRequest(
    int OwnerActorId,
    string ProjectileId,
    float X,
    float Y,
    int Row,
    float VelocityX,
    int Damage,
    // r39: generic projectile behaviour copied from ProjectileDefinition by the actor bridge:
    // SnowPea chill (chillTicks 1000, speed x0.4) and PUFF max age (75 ticks → ~250 px range).
    int ChillTicks = 0,
    float ChillSpeedFactor = 1f,
    int MaxAgeTicks = 0,
    string ChillCue = "",
    // r60: ProjectileDefinition.RangeFlags (original Projectile::mDamageRangeFlags).
    // UpdateProjectiles filters targets with CombatEligibility.EffectedByDamage.
    DamageRangeFlags RangeFlags = DamageRangeFlags.Ground,
    // r60: the full definition (Motion/TrailParticle/Image/...); null for legacy manual requests.
    ProjectileDefinition? Definition = null,
    // r116 3-3 Threepeater MOTION_THREEPEATER (Plant::Fire 4725-4738 + Projectile::UpdateNormalMotion
    // 711-717): target-row projectile with a vertical velocity that decays *0.97 per tick and a
    // shadowY offset of +/-80 applied at spawn. Zero/false = ordinary straight projectile.
    float VelocityY = 0f,
    float ShadowOffsetY = 0f,
    bool ThreepeaterMotion = false,
    float VelocityYDecay = 0.97f,
    /// <summary>W4 P_30 PROJECTILE_STAR initial mRotationSpeed (Plant.cpp 922-944; ProjectileInitialize 142-149).</summary>
    float RotationSpeed = 0f,
    /// <summary>W5 P_33 MOTION_LOBBED: Plant::Fire 4719-4723 mVelZ/mAccZ and initial Z=0.</summary>
    float LobbedVelocityZ = 0f, float LobbedAccelerationZ = 0f,
    /// <summary>R147 P44: locked zombie handle for Projectile::mTargetZombieID homing motion.</summary>
    long TargetHandle = 0,
    /// <summary>R148 P48 COBBIG Fire: raw click target coords (targetX-47 then cobTargetX-40).</summary>
    float CobTargetX = 0f, float CobTargetY = 0f);

public readonly record struct ActorSceneEvent(string Kind, int ActorId, int Value, string Text);

public interface IActorSceneHost
{
    int Tick { get; }
    BoardLayout Layout { get; }
    Mt19937 Rng { get; }
    PlantTarget? TryFindPlantTarget(float worldX, int row);
    void SpawnProjectile(ActorProjectileRequest request);
    void Report(ActorSceneEvent sceneEvent);
    void PlayCue(string cue);
    /// <summary>r132: explicit caller semitone pitch (original PlayFoleyPitch). Default ignores.</summary>
    void PlayCue(string cue, float pitchSemitones) => PlayCue(cue);
    int NextRandom(int maxExclusive);
    void SpawnSun(int value, float worldX, float worldY);
    /// <summary>Coin::COIN_MOTION_FROM_PLANT sun: centre/velocity/ground target after the host's Rand draws.
    /// startScale is the pre-value-ratio CoinInitialize mScale (0.4); LevelRuntime multiplies it by SunScaleForValue(value).</summary>
    void SpawnProducedSun(int value, float centerX, float centerY, float velocityX, float velocityY, float groundY, float startScale);
}

public readonly record struct PlantTarget(int EntityId, float WorldX, float WorldY, int Row, int Health);

/// <summary>战斗查询用的 Actor 快照（只读；预览/战斗同一数据）。</summary>
public readonly record struct ActorSnapshot(
    int Handle,
    string ActorId,
    bool IsZombie,
    bool IsPlant,
    float X,
    float Y,
    int Row,
    int Health,
    bool IsAlive,
    bool HeadDropped = false,
    /// <summary>Sticky source PHASE_ZOMBIE_MOWERED flag; once set, mowers must not re-trigger MowZombie.</summary>
    bool MowerSquashStarted = false,
    /// <summary>Live armor values for generic combat routing (helmet/shield are separate layers).</summary>
    int HelmetHealth = 0,
    int HelmetMaxHealth = 0,
    int ShieldHealth = 0,
    int ShieldMaxHealth = 0,
    /// <summary>
    /// Active armor class currently absorbing hits: original mHelmType (+0xC4) / mShieldType
    /// (+0xD8). Already cleared to 0 once that layer's health reached zero, matching
    /// DropHelm/DropShield; sampled BEFORE damage it gives the original impact-sound class.
    /// </summary>
    int HelmetType = 0,
    int ShieldType = 0,
    /// <summary>Data-declared exclusion from Board::TotalZombiesHealthInWave (Bungee Z_21).</summary>
    bool ExcludeFromWaveHealth = false,
    /// <summary>r54 Hypno-shroom: player attacks/targeting ignore this zombie and it fights other zombies.</summary>
    bool MindControlled = false,
    /// <summary>r54 Ice-shroom frozen countdown (mIceTrapCounter) &gt; 0 while frozen.</summary>
    int IceTrapTicks = 0,
    /// <summary>r60: live ActorPhase for EffectedByDamage reach filtering (Vaulting =
    /// PHASE_POLEVAULTER_IN_VAULT: only DamageRangeFlags.OffGround attacks may hit it).</summary>
    ActorPhase Phase = ActorPhase.Idle,
    /// <summary>r61: data-driven Zombie::GetZombieRect horizontal body span relative to X
    /// (ActorDefinition.Melee.bodyLeft/bodyWidth: ordinary 36/42, Football 50/57). Not part of
    /// positional equality semantics beyond the record's own fields; defaults are ordinary.</summary>
    float BodyLeft = ZombieBodySpan.DefaultLeft,
    float BodyWidth = ZombieBodySpan.DefaultWidth,
    /// <summary>r116: true when this plant is an aquatic base-layer plant (actor placement
    /// isAquaticBase: LilyPad). A water cell can hold one base + one ordinary top plant.</summary>
    bool IsBasePlant = false,
    /// <summary>Zombie.cpp 8163 live Snorkel mInPool &amp;&amp; !mIsEating eligibility input.</summary>
    bool SourceSubmerged = false,
    /// <summary>Zombie.cpp 8466-8473 IsFireResistant (Zamboni/Catapult/Door/Ladder).</summary>
    bool FireResistant = false,
    /// <summary>r119: live mAltitude; Zombie::GetZombieRect top is State.Y - Altitude (mBodyY=-mAltitude).</summary>
    float Altitude = 0f,
    /// <summary>r144: generic Zombie::IsFlying() input (ActorInstance.Flying). Cactus PRIMARY
    /// flags=2 is the first user; no actor id / type name is consulted.</summary>
    bool Flying = false,
    /// <summary>W4 Z_18: PHASE_DIGGER_TUNNELING (only DAMAGES_UNDERGROUND reaches it).</summary>
    bool Underground = false,
    /// <summary>W4 Z_18: DIGGER_RISING / TUNNELING_PAUSE_WITHOUT_AXE / RISE_WITHOUT_AXE
    /// (only DAMAGES_OFF_GROUND reaches them).</summary>
    bool OffGroundOnly = false,
    /// <summary>W4 P_30: this zombie is a Digger; Projectile::FindCollisionTarget 246-249
    /// ignores PROJECTILE_STAR with age&lt;25 &amp;&amp; velX&gt;=0 against any Digger.</summary>
    bool StarEarlyDiggerSkip = false,
    /// <summary>r153 P_31: this plant occupies the pumpkin slot (Board::GetPlantsOnLawn
    /// 2223-2227: SEED_PUMPKINSHELL). Data-derived from the pumpkin component.</summary>
    bool IsPumpkinPlant = false,
    /// <summary>r141 Round9: Zombie::IsBobsledTeamWithSled() (GetBobsledPosition()!=-1 while the
    /// sled exists: ActorInstance.IsBobsledTeamWithSled = BobsledSlot>=0 and state Sliding/
    /// Boarding/Crashing/Burned). GridItem::RakeFindZombie 600 rejects the whole team with it.
    /// Necessary because the bobsled LEADER is Phase=Walking and passes EffectedByDamage(Ground)
    /// with its -50..275 sled body; only followers are Phase=SledRiding.</summary>
    bool IsBobsledTeamWithSled = false,
    // r166 Round13: source MowDown / mower gates (Zombie.cpp 8586-8617, LawnMower.cpp 219-235).
    /// <summary>PHASE_RISING_FROM_GRAVE / PHASE_DANCER_RISING (graveyard or backup-dancer rise).</summary>
    bool GraveRising = false,
    /// <summary>Source mInPool; a puff-branch condition for pool zombies.</summary>
    bool InPool = false,
    /// <summary>Zombie::IsTangleKelpTarget() = locked/dragged by TangleKelp; mower must skip it.</summary>
    bool IsTangleKelpTarget = false,
    /// <summary>Definition-level MowDown Puff types: Digger/Yeti/DolphinRider/Gargantuar/RedEye/Bungee/Imp.</summary>
    bool MowDownPuffType = false,
    /// <summary>Original ZOMBIE_BOSS type: mower loop and MowDown skip it.</summary>
    bool IsBoss = false,
    /// <summary>R7-01: READY/Idle mower cannot be triggered by a Bungee zombie.</summary>
    bool IsBungee = false,
    /// <summary>R7-D1: ZOMBIE_BALLOON requires mower horizontal overlap &gt;20 (not &gt;0).</summary>
    bool IsBalloon = false,
    /// <summary>R7-D2 source MowDown 8570-8584 special explosion branches before the Puff table.</summary>
    bool IsCatapult = false,
    bool IsZamboni = false,
    /// <summary>R16-M02: Lead Dancing Zombie (Definition.Dancer) — its mRenderOrder is body13,
    /// so +1/+2 puff effects map to DancerArm14 / slot15 rather than ordinary 11/12.</summary>
    bool IsDancer = false,
    /// <summary>W5 Z_21: source ZombiePhase numeric value (4..10 Bungee states); 6 AT_BOTTOM/7 GRABBING are hittable.</summary>
    int BungeePhase = 0,
    /// <summary>W5: HEIGHT_GETTING_BUNGEE_DROPPED (cannot be hit / walker paused).</summary>
    bool BungeeDropImmune = false,
    /// <summary>W5 R52: plant OnBungeeState (0 not on bungee, 1 getting grabbed, 2 rising with bungee).</summary>
    int OnBungeeState = 0,
    /// <summary>W5 R52: live mZombieRect top relative to Y (Pogo dynamic 17, Bungee data melee.bodyTop 22).</summary>
    float BodyTopOffset = 0f,
    /// <summary>W5 M4: plant mIsAsleep (Coffee Bean needs a sleeping normal plant at the cell).</summary>
    bool Sleeping = false,
    /// <summary>W5 M4: plant mWakeUpCounter>0 means the target is waking and is not a valid Coffee Bean target.</summary>
    int WakeUpCounter = 0,
    /// <summary>R163 GOTY Zombie::EffectedByDamage 8212-8226: live Imp PHASE_IMP_GETTING_THROWN
    /// (71) is an off-ground damage class: only range masks carrying DAMAGES_OFF_GROUND reach
    /// it. LANDING (72) is an ordinary target again.</summary>
    bool ImpThrownOffGroundOnly = false,
    /// <summary>R151 F-09: live GetZombieRect height from data (see ZombieMeleeRectDefinition.BodyHeight).</summary>
    float BodyHeight = 115f,
    bool OnHighGround = false,
    /// <summary>R163 Zombie::CheckForBoardEdge per-type edge (ActorDefinition.BoardEdgeX; Gargantuar -150).</summary>
    float BoardEdgeX = -100f,
    /// <summary>R163 Zombie.cpp 8117-8135: boss damage reach is restricted to its head-down
    /// phases 87/88/89. Snapshots are the hot path for plants/projectiles, so mirror the live
    /// CombatEligibility.IsBossDamageExposed result here; non-boss actors keep default true.</summary>
    bool BossExposed = true,
    /// <summary>v1.0.7: source ZombieInitialize aRenderOffset=8 (Dancer lead, Gargantuar,
    /// Redeye, Zamboni). Their whole composite is slot13, so mower puff/smoke effects must
    /// use slot13+1/+2 instead of ordinary zombie slot10+1/+2.</summary>
    bool HighRenderOffset = false)
{
    public bool HasHelmet => HelmetHealth > 0;
    /// <summary>Zombie::MowDown 8586-8617 Puff predicate (includes DYING via !IsAlive and all
    /// alive listed phases/types). The caller separately excludes MOWERED/Boss/TangleKelp and
    /// checks EffectedByDamage(127) before overlap (LawnMower.cpp 219-235).</summary>
    public bool IsMowDownPuff => CombatEligibility.IsMowDownPuff(IsAlive, MowDownPuffType, GraveRising, InPool,
        Flying, IsBobsledTeamWithSled, Phase);
    public bool HasShield => ShieldHealth > 0;
    public bool Frozen => IceTrapTicks > 0;
    /// <summary>Data horizontal body footprint used by every snapshot-based hit rule.</summary>
    public ZombieBodySpan Body => new(BodyLeft, BodyWidth);
    /// <summary>Original Zombie::EffectedByDamage reach gate against this snapshot.</summary>
    public bool EffectedByDamage(DamageRangeFlags rangeFlags)
    {
        if (IsBoss && !BossExposed) return false;
        if (ImpThrownOffGroundOnly) return rangeFlags.HasFlag(DamageRangeFlags.OffGround);
        if (IsBungee && BungeePhase is not (6 or 7))
            return false; // Zombie.cpp 8107-8110
        if (BungeeDropImmune)
            return false; // Zombie.cpp 8112-8115
        return CombatEligibility.EffectedByDamage(Phase, MindControlled, rangeFlags, SourceSubmerged, Flying,
            Underground, OffGroundOnly);
    }
}

/// <summary>r116 3-8 P_23 TORCHWOOD zone: one live torchwood plant's attack span, source row and
/// conversion contract (Plant.cpp GetPlantAttackRect WEAPON_PRIMARY 5180: mX+50, mY, 30, mHeight).
/// Column is the original mPlantCol used for Projectile::mHitTorchwoodGridX.</summary>
public readonly record struct TorchwoodZone(int Column, int Row, float AttackLeft, float AttackRight,
    string PeaProjectileId, string SnowPeaProjectileId, string FireProjectileId, string ConvertCue, string SnowConvertCue);

/// <summary>LevelScene 投射物池需要的伤害/查询接口。</summary>
public interface IActorCombatBridge
{
    /// <summary>r116 3-8: live TORCHWOOD attack zones in board order (empty for non-scene bridges).</summary>
    IReadOnlyList<TorchwoodZone> TorchwoodZones() => Array.Empty<TorchwoodZone>();
    /// <summary>r116 3-8: projectile definition lookup by id (PEA / FIRE_PEA conversion target).</summary>
    bool TryGetProjectileDefinition(string projectileId, out ProjectileDefinition definition) { definition = null!; return false; }
    /// <summary>r116 3-8: Zombie::RemoveColdEffects 8654-8666 on one actor handle (clears frozen trap + chill).</summary>
    bool RemoveColdEffectsFromActor(int handle) => false;
    /// <summary>W5 M3: Zombie::ApplyButter 8524-8532 on one actor handle. Returns true when applied.</summary>
    bool ApplyButterToActor(int handle) => false;
    IReadOnlyList<ActorSnapshot> SnapshotActors();
    bool ApplyDamageToActor(int handle, int damage, DamageKind kind);
    /// <summary>
    /// Flags-aware full damage (normal body path). Returns true when the body died.
    /// DamageFlags.HelmetOnly is the TakeHelmDamage path: only the helmet is reduced and
    /// overflow is discarded; it never returns true and never reports Died.
    /// </summary>
    bool ApplyDamageToActor(int handle, int damage, DamageKind kind, DamageFlags flags);
    /// <summary>
    /// Helmet-only hit (Zombie::TakeHelmDamage, e.g. Wall-nut Bowling 900 with a conehead):
    /// subtract up to damage from HelmetHealth only, discard all overflow. Returns the helmet
    /// HP actually absorbed; 0 means no valid target or no helmet (caller may fall back to
    /// ApplyDamageToActor(handle, 1800, DamageKind.Normal) for an unarmored target).
    /// </summary>
    int ApplyHelmetOnlyDamage(int handle, int damage);
    /// <summary>
    /// Shield-only hit (Zombie::TakeShieldDamage, e.g. Wall-nut Bowling 400 on a non-door
    /// shield): subtract up to damage from ShieldHealth only and discard all overflow. Body
    /// and helmet are never touched and the zombie is never killed by the overflow. Returns
    /// the shield HP actually absorbed; 0 means no valid target or no living shield.
    /// </summary>
    int ApplyShieldOnlyDamage(int handle, int damage);
    /// <summary>
    /// Immediate Zombie::DieWithLoot removal (no corpse/death clip). Used by generic instant
    /// kills such as Chomper and the whack_a_zombie hammer. Returns true when the actor died.
    /// </summary>
    bool KillActorWithLoot(int handle) => ApplyDamageToActor(handle, 1_000_000, DamageKind.Normal);
    /// <summary>r166: Zombie::MowDown puff-branch DropHead/Arm/Helm/Shield before immediate DieWithLoot.
    /// The scene bridge applies the part flags, reports Head/ArmDropped events and syncs visuals
    /// so limb/armor particles exist before removal. Default no-op for non-scene bridges.</summary>
    bool ApplyMowDownPuffDropParts(int handle) => false;
    /// <summary>
    /// Generic pixel-circle area damage: living zombies in rows |row - spec.Row| &lt;= RowSpan
    /// whose body rect overlaps (inclusive) the circle receive spec.Damage with spec.Kind/Flags.
    /// Pure damage (no scene report/FX); returns the number of matching targets.
    /// </summary>
    int ApplyAreaDamage(in AreaDamageSpec spec);

    /// <summary>
    /// SnowPea hit: apply the chill state (ActorInstance.ApplyChill → ChilledTicks max(remaining,
    /// ticks), speed factor clamped) to a living zombie. LevelRuntime calls this after a
    /// projectile with projectile.ChillTicks &gt; 0 hits; no-op for missing target.
    /// Returns true only when this hit changes the target from unchilled to chilled
    /// (Zombie::ApplyChill 0x530950 gates FOLEY_FROZEN on the old count being zero).
    /// </summary>
    bool ApplyChillToActor(int handle, int ticks, float speedFactor);

    /// <summary>
    /// r102 allocation-free board counts: living zombies (enemyOnly also excludes
    /// mind-controlled ones, i.e. Board::AreEnemyZombiesOnScreen). The default walks
    /// SnapshotActors() so non-scene bridges keep the exact snapshot order/semantics;
    /// ActorSceneBridge overrides it with a direct read of the same live actor states.
    /// </summary>
    int CountAliveZombies(bool enemyOnly = false)
    {
        var count = 0;
        foreach (var snapshot in SnapshotActors())
        {
            if (snapshot.IsZombie && snapshot.IsAlive && (!enemyOnly || !snapshot.MindControlled))
                count++;
        }
        return count;
    }

    /// <summary>
    /// r102 allocation-free TrackLastAliveZombie query: the X/Y of the last living zombie
    /// in board (spawn) order, exactly as scanning SnapshotActors() would yield. Returns
    /// false (leaving x/y at 0) when there is none. Default walks SnapshotActors().
    /// </summary>
    bool TryGetLastAliveZombie(out float x, out float y)
    {
        x = 0f; y = 0f;
        var found = false;
        foreach (var snapshot in SnapshotActors())
        {
            if (!snapshot.IsZombie || !snapshot.IsAlive)
                continue;
            x = snapshot.X;
            y = snapshot.Y;
            found = true;
        }
        return found;
    }

    /// <summary>
    /// v1.1.0 S22: centre of the last living zombie's Zombie::GetZombieRect()
    /// (Zombie.cpp 8258-8275), used by Zombie::TrySpawnLevelAward 7104-7106 for the
    /// trophy/money-bag/gold-sunflower drop:
    ///   centerX = (int)rect.mX + (int)rect.mWidth / 2
    ///   centerY = (int)rect.mY + (int)rect.mHeight / 2
    /// with rect = mirrored body span (IsWalkingBackwards) offset by mX and
    /// mY - mAltitude + mZombieRect.mY. Default: unsupported (callers keep the legacy
    /// X+40/Y+20 surrogate); ActorSceneBridge overrides with the exact live geometry.
    /// </summary>
    bool TryGetLastAliveZombieAwardCenter(out float x, out float y)
    {
        // Non-scene bridges keep the legacy X+40/Y+20 surrogate (same value the survival final
        // award used before v1.1.0).
        if (TryGetLastAliveZombie(out var zx, out var zy))
        {
            x = zx + 40f; y = zy + 20f; return true;
        }
        x = 0f; y = 0f; return false;
    }
}

/// <summary>actor-runtime 未接线前的空实现：记录请求、维持句柄，不渲染。</summary>
public sealed class NullActorSceneBridge : IActorSceneBridge
{
    private readonly List<ActorSpawnRequest> _requests = new();
    private readonly Dictionary<int, ActorSceneHandle> _handles = new();
    private int _nextId = 1;
    private Node2D? _entityLayer;
    private IActorSceneHost? _host;

    public string Name => "null-actor-bridge";
    public bool RendersVisuals => false;
    public int ActiveCount => _handles.Count;
    public IReadOnlyList<ActorSpawnRequest> SpawnRequests => _requests;

    public void Initialize(Node2D entityLayer, IActorSceneHost host)
    {
        _entityLayer = entityLayer;
        _host = host;
    }

    public ActorSceneHandle Spawn(ActorSpawnRequest request)
    {
        var handle = new ActorSceneHandle(_nextId++, request.ActorId, request.WorldX, request.WorldY,
            request.Row, request.AiEnabled);
        _requests.Add(request);
        _handles[handle.Id] = handle;
        GD.Print($"LEVEL actor request id={handle.ActorId} x={request.WorldX:F1} y={request.WorldY:F1} " +
                 $"row={request.Row} ai={request.AiEnabled} preview={request.IsPreview} idle={request.IdleAnimation}");
        return handle;
    }

    public void SetAiEnabled(ActorSceneHandle handle, bool enabled)
    {
        if (_handles.TryGetValue(handle.Id, out var current))
            _handles[handle.Id] = current with { AiEnabled = enabled };
    }

    public void Remove(ActorSceneHandle handle) => _handles.Remove(handle.Id);

    public void SetPlantHighlight(int handle, bool highlighted) { }

    public void Tick(int tick) => _ = _host;

    public bool TryGetActorIdForSeed(int seedIndex, out string actorId)
    {
        actorId = string.Empty;
        return false;
    }

    public bool TryGetActorIdForZombie(int typeIndex, out string actorId)
    {
        actorId = string.Empty;
        return false;
    }

    public void Clear()
    {
        _handles.Clear();
        _requests.Clear();
        _entityLayer = null;
        _host = null;
    }
}
