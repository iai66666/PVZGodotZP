using System;
using System.Collections.Generic;
using PVZGodotZP.Core;

namespace PVZGodotZP.Actors;

/// <summary>r66: which original Zombie::DropLoot call site raised the request. The scene decides
/// what a drop resolves to; actor code only reports the semantic moment exactly once per life.</summary>
public enum ZombieLootReason
{
    HeadThreshold = 0,
    NormalDeath = 1,
    MowerSquash = 2,
    DieWithLoot = 3,
    AshDeath = 4,
    /// <summary>r87 Plant::UpdateGraveBuster completion: unconditional DropLootPiece at its data point.</summary>
    GraveConsume = 5,
    /// <summary>Bobsled team PHASE_ZOMBIE_BURNED branch: each member calls DropLoot at burn start.</summary>
    BobsledBurn = 6,
}

/// <summary>
/// The only contract between the actor runtime and a scene. LevelScene implements
/// this bridge; the actor code never references LevelScene, World or BattleScene.
/// </summary>
public interface IActorHost
{
    int Tick { get; }
    /// <summary>R20: Zombie::PlayDeathAnim 8956 AttachmentReanimTypeDie(mAttachmentID,
    /// REANIM_ZOMBIE_SURPRISE) — immediately kill presentation one-shots attached to this actor
    /// with this source reanimation type (before any new DropShieldAtDeath surprise). Bare
    /// simulation hosts inherit no-op.</summary>
    void AttachmentReanimTypeDie(long actorHandle, string reanimName) { }
    /// <summary>r118: Board::mMainCounter - 0 before the battle, +1 per 100 Hz Battle tick.
    /// Read only by presentation phases (PlantDrawHeightOffset pool floating sine); never RNG/logic.</summary>
    int MainCounter => Tick;
    /// <summary>v1.0.14: Scene is SCENE_PLAYING / LevelRuntime.Phase==Battle. The boss is
    /// added during CutScene (PlayBossEnter) but original UpdateBoss returns early in the
    /// intro and only runs BossPlayIdle after StartPlaying. Bare simulation hosts default
    /// true, preserving their pre-battle direct-step tests.</summary>
    bool BattlePhaseActive => true;
    bool IsNight { get; }
    /// <summary>v1.1.0 G01: 1051 Plant::Update (2880-2904) keeps an on-board plant updating during
    /// SCENE_LEVEL_INTRO only on a Wall-nut Bowling level (the other intro exceptions are the
    /// disabled Zen Garden and the upsell board). Every other intro/chooser/lawn-lay/ready
    /// phase freezes on-board plants; bare test hosts default false and keep their old
    /// BattlePhaseActive=true behaviour.</summary>
    bool IsWallnutBowlingLevel => false;
    Mt19937 Rng { get; }

    /// <summary>
    /// Board zombie-list size for Zombie::UpdatePlaying's ambient groan chance
    /// (local 0x52b34a..0x52b35c: Rand(board+0xA0 /* mZombies.mSize */) == 0, probability
    /// 1/size). The scene bridge reports the number of non-preview zombies still on the
    /// board; headless hosts simulating a single zombie inherit 1.
    /// </summary>
    int OnBoardZombieCount => 1;

    /// <summary>
    /// Board::HasLevelAwardDropped (local 0x413a40): true once the level award has dropped /
    /// the board is fading out. Ambient groans are then skipped and the counter is not
    /// reset (same as the original condition). Default false for bare simulation hosts.
    /// </summary>
    bool HasLevelAwardDropped => false;
    /// <summary>W5 M8: Marigold checks Board::mCurrentWave == mNumWaves to enter STATE_MARIGOLD_ENDING.</summary>
    bool IsFinalWaveStarted => false;
    /// <summary>v1.0.21 LAST_STAND Plant::UpdateProductionPlant 1013: true while the challenge
    /// state is not ONSLAUGHT, so sun and Marigold production return before decrementing
    /// mLaunchCounter. Bare hosts stay false.</summary>
    bool LastStandPreparationActive => false;

    /// <summary>Legacy row helper: logical zombie mPosY for this row at X=0 (original
    /// Zombie::GetPosYBasedOnRow). Flat terrains ignore X; real x-dependent roof slope callers
    /// use <see cref="GetZombieRowY"/> with the live zombie mPosX.</summary>
    float GetRowY(int row);

    /// <summary>r119: original Zombie::GetPosYBasedOnRow — logical mPosY for a zombie whose
    /// mPosX is <paramref name="zombiePosX"/>. The default preserves hand-written probe hosts
    /// that encode a fixed actor Y in GetRowY; real hosts override with the Board formula.</summary>
    float GetZombieRowY(float zombiePosX, int row) => GetRowY(row);

    /// <summary>GridItem query for plant components: is there a live gravestone in (column,row)?</summary>
    bool HasGraveStoneAt(int column, int row) => false;

    /// <summary>Consume the live gravestone at PixelToGridX(worldX),row. True only when one was cleared.</summary>
    bool TryConsumeGraveStoneAt(float worldX, int row) => false;
    /// <summary>W5 M3 GridItem_LADDER store: live ladder at cell (Board::GetLadderAt).</summary>
    bool HasLadderAt(int column, int row) => false;
    /// <summary>Board::AddALadder for Z22 placing completion. False when no host grid store.</summary>
    bool AddLadderAt(int column, int row) => false;

    /// <summary>Rows on the current board (5 for every night lawn). Used by row-bound actor relations.</summary>
    int RowCount => 5;
    /// <summary>W5: board terrain for Bungee dirt-cell filtering; bare hosts default to Day.</summary>
    TerrainKind Terrain => TerrainKind.Day;
    /// <summary>R163 original Board::mLevel (0-based adventure index): LevelPlan.Index is 1-based.
    /// Used by Gargantuar Initialize level-48 forced-default-prop rule; -1 for bare test hosts.</summary>
    int OriginalLevelIndex => -1;

    /// <summary>v1.0.16: original LawnApp::IsFinalBossLevel (1051 LawnApp.cpp 2212-2220:
    /// GAMEMODE_CHALLENGE_FINAL_BOSS or adventure mLevel==50). Port's final Boss levels have
    /// Boss.Enabled (only 5-10 in adventure data); regular 5-5 BungeeBlitz has no Boss block.
    /// Gates BungeeLanding scream, DrawBungeeTarget and DrawBungeeCord top clip.</summary>
    bool IsFinalBossLevel => false;
    /// <summary>v1.0.16: original Board::GetBossZombie for Bungee DrawBungeeCord (1051 lines
    /// 5777-5793). Null for test hosts / no live boss.</summary>
    ActorInstance? FindBossZombie() => null;

    /// <summary>r116: true when the given board row is a pool water row (BoardGeometry.IsWaterRow).
    /// Bare/headless hosts and the legacy 20 levels inherit false.</summary>
    bool IsWaterRow(int row) => false;
    /// <summary>r116 3-2: board cell origin X used by Squash trajectory math (Plant::mStartRow/mPlantCol).
    /// Bare hosts use the Day board's 40+80*column; LevelRuntime's bridge supplies its actual terrain.</summary>
    int GetGridPixelX(int column) => BoardGeometry.GridToPixelX(column);
    /// <summary>r116 3-2: board cell origin Y used by Squash trajectory math (GridToPixelY).</summary>
    int GetGridPixelY(int column, int row) => BoardGeometry.GridToPixelY(column, row, TerrainKind.Day);

    /// <summary>Board::GetPosYBasedOnRow (Board.cpp 8943-8957): flat rows use GridToPixelY(0,row),
    /// the roof adds its slope for x&lt;440. Board::DoFwoosh samples this per flame.</summary>
    float GetBoardPosYBasedOnRow(float posX, int row) =>
        BoardGeometry.GetPosYBasedOnRow(posX, row, Terrain);

    /// <summary>Board::CountZombiesOnScreen (on-board, living, non-preview zombies in the visible band). Defaults to the board list size.</summary>
    int ZombiesOnScreenCount => OnBoardZombieCount;

    /// <summary>Generic relation lookup by handle (dancer followers / summoned backup validation); null when absent or dead/removed.</summary>
    ActorInstance? FindActor(long handle) => null;
    /// <summary>r118 A-09: look up a Bobsled team member even while PHASE_ZOMBIE_BURNED</summary>
    ActorInstance? FindTeamActor(long handle) => FindActor(handle);

    /// <summary>
    /// r94: original Zombie::DrawDancerReanim tests mApp-&gt;mGameScene != SCENE_ZOMBIES_WON.
    /// True while the house-entry cutscene / lost screen is the active game scene. Bare hosts
    /// and previews inherit false.
    /// </summary>
    bool ZombiesWonScene => false;

    /// <summary>
    /// Spawn an actor owned by another actor (original Zombie::SummonBackupDancer): explicit x/row,
    /// relatedLeaderHandle + slot already set before component OnSpawn, and Initialize RNG draws
    /// consumed like any zombie spawn. Returns 0 when the row cannot hold it or the spawn fails.
    /// </summary>
    long SpawnSummonedZombie(ActorInstance leader, string actorId, int row, float x, int slot) => 0;

    /// <summary>R164 Board::RowCanHaveZombieType (Board.cpp 2517-2570) for a summoned actor:
    /// unsodded/non-playable row, pool/high-ground type eligibility, current-wave pool rule,
    /// bobsled ice, row-0 Gargantuar and Dancer neighbour rules. Zombie::SummonBackupDancer
    /// 2815-2818 returns NULL (no AddZombie, no RNG, no foley) when this is false.
    /// Bare hosts only know the row count.</summary>
    bool RowCanHaveZombieType(string actorId, int row) => row >= 0 && row < RowCount;

    /// <summary>
    /// r94: called immediately after SpawnSummonedZombie actually created a backup actor.
    /// Original Zombie::SummonBackupDancer then adds PARTICLE_DANCER_RISE at its position
    /// (row-owned particle layer) and plays FOLEY_GRAVESTONE_RUMBLE. Failed summons never
    /// call this. Hosts that do not run presentation inherit the no-op.
    /// </summary>
    void BackupDancerSummoned(ActorInstance leader, ActorInstance backup) { }

    /// <summary>Plant-side query: the zombie this shooter should target.</summary>
    bool TryGetZombieTarget(ActorInstance actor, out ActorTarget target);

    /// <summary>
    /// r60 original Plant::FindTargetZombie for ranged plant weapons (GetPlantAttackRect):
    /// every same-row living zombie that passes EffectedByDamage(rangeFlags) and whose ordinary
    /// body rect [zX+36,zX+78] has signed horizontal overlap &gt;= 0 with [attackLeft, attackRight];
    /// leftmost qualifying zombie wins. Headless zombies stay valid targets for shooters.
    /// Bare hosts inherit the legacy-nearest-target fallback so existing mocked hosts keep working.
    /// </summary>
    bool TryGetZombieTargetInAttackSpan(ActorInstance actor, float attackLeft, float attackRight,
        DamageRangeFlags rangeFlags, out ActorTarget target)
    {
        target = default;
        if (!TryGetZombieTarget(actor, out target))
            return false;
        if (target.Row != actor.Row)
            return false;
        return RangedAttackTargetRules.Qualifies(attackLeft, attackRight, target.X,
            ZombieAttackRules.BodyForTarget(target, ZombieInstances));
    }

    /// <summary>
    /// r116 3-3 Threepeater: same FindTargetZombie attack-span scan as
    /// <see cref="TryGetZombieTargetInAttackSpan"/> but for an explicit board row (the plant's
    /// own row, rowAbove and rowBelow). Bare hosts scan ZombieInstances with the exact source
    /// predicate: living, same row, EffectedByDamage(rangeFlags), body-span overlap &gt;= 0,
    /// leftmost wins. The scene bridge overrides it to read its live actor dictionary.
    /// </summary>
    bool TryGetZombieTargetInRow(int row, float attackLeft, float attackRight,
        DamageRangeFlags rangeFlags, out ActorTarget target)
    {
        target = default;
        ActorInstance? best = null;
        var list = ZombieInstances;
        for (var i = 0; i < list.Count; i++)
        {
            var other = list[i];
            if (other is null || !other.IsZombie || !other.IsAlive || other.Row != row)
                continue;
            if (!CombatEligibility.EffectedByDamage(other, rangeFlags))
                continue;
            if (!RangedAttackTargetRules.Qualifies(attackLeft, attackRight, other.X, ZombieBodySpan.From(other)))
                continue;
            if (best is null || other.X < best.X)
                best = other;
        }
        if (best is null)
            return false;
        target = new ActorTarget(best.Handle, best.ActorId, best.X, best.Y, best.Row, best.Health,
            best.Definition, best.CanBeEaten, best.Sleeping);
        return true;
    }

    /// <summary>
    /// r116 3-3 Threepeater off-row pea spawn (Plant::Fire MOTION_THREEPEATER): the projectile is
    /// created on the TARGET row with the same origin (mX+45,mY+10), initial vertical velocity
    /// (+/-3.0), shadowY offset (+/-80) and the per-tick 0.97 velocity decay. Hosts without the
    /// extended scene request inherit a plain straight spawn on that row (headless tests still
    /// observe the right row/damage); ActorSceneBridge forwards the full motion to the runtime.
    /// </summary>
    void SpawnThreepeaterProjectileRequest(ActorInstance owner, ProjectileDefinition projectile,
        float x, float y, int row, float velocityY, float shadowOffsetY, float velocityDecay)
    {
        SpawnProjectileRequest(owner, projectile, x, y, row, 1);
    }

    /// <summary>W4 P_30 STARFRUIT (Plant.cpp 922-944): PROJECTILE_STAR with independent
    /// velocityX/velocityY and the per-projectile rotationSpeed already rolled from the shared
    /// board RNG (+-RandRangeFloat(.05,.1)). Bare hosts fall back to a straight spawn.</summary>
    void SpawnStarfruitProjectileRequest(ActorInstance owner, ProjectileDefinition projectile,
        float x, float y, int row, float velocityX, float velocityY, DamageRangeFlags rangeFlags, float rotationSpeed)
    {
        SpawnProjectileRequest(owner, projectile, x, y, row, velocityX < 0f ? -1 : 1, rangeFlags);
    }

    /// <summary>
    /// Fume-shroom generic row-area attack (Plant::DoRowAreaDamage called from Fire).
    /// Applies <paramref name="spec"/> to every living zombie of the source's row whose body
    /// rect overlaps [AttackLeft, AttackRight] with strict positive overlap and returns the
    /// hit count. The flags travel with each hit (HitsShieldAndBody = 0b10 for Fume).
    /// Bare hosts inherit a no-op; the scene bridge applies the real damage pipeline.
    /// </summary>
    int RowAreaDamageRequest(ActorInstance source, in RowAreaDamageSpec spec) => 0;

    /// <summary>
    /// r116 3-2 P18 SQUASH: apply SquashDamageSpec to every same-row living zombie passing
    /// effcted-by-damage reach and the source per-victim overlap threshold (football -20).
    /// Returns the number of zombie hits applied in board order. Bare hosts inherit 0.
    /// </summary>
    int SquashDamageRequest(ActorInstance source, in SquashDamageSpec spec) => 0;

    /// <summary>
    /// r60 per-victim ordering: Plant::DoRowAreaDamage calls TakeDamage then PlayFoley(FOLEY_SPLAT)
    /// for EACH hit inside the loop, before Plant::Fire plays FOLEY_FUME. Hosts that implement the
    /// real pipeline override this overload and invoke <paramref name="onHit"/> immediately after
    /// each ApplyDamageToActor. Bare/mocked hosts inherit the legacy count then N callback order.
    /// </summary>
    /// <summary>R146 P43 GLOOM_SHROOM 3-row strict-rectangle damage; real bridge overrides.</summary>
    int GloomAreaDamageRequest(ActorInstance source, in GloomAreaDamageSpec spec, Action? onHit) => 0;

    /// <summary>R146 P43 GLOOM_SHROOM FindTargetZombie gate: any eligible zombie in the 3-row rect.</summary>
    bool GloomAreaHasTarget(ActorInstance source, in GloomAreaDamageSpec spec) => false;

    /// <summary>R147 P44 CATTAIL FindTargetZombie special: all rows, EffectedByDamage(flags),
    /// weight = -Distance2D(actor.X+40,actor.Y+40,zombie body center) + flying?10000:0;
    /// strict > keeps first board-order target on ties. Bare hosts have no zombie target.</summary>
    bool TryGetCattailTarget(ActorInstance actor, DamageRangeFlags flags, out ActorTarget target)
    {
        target = default;
        return false;
    }

    /// <summary>v1.0.21 Portal Combat: FindTargetZombie 4841-4869 swaps the same-row gate
    /// for CanTargetZombieWithPortals for PEASHOOTER/CACTUS/REPEATER and skips the attack
    /// rect overlap test. Bare hosts keep the ordinary path.</summary>
    bool UsesPortalCombatTargeting => false;
    bool TryGetPortalCombatTarget(ActorInstance actor, DamageRangeFlags rangeFlags, out ActorTarget target)
    {
        target = default;
        return false;
    }

    /// <summary>v1.0.21 Invisi-ghoul: Zombie::Draw 6217 skips the body reanim and HasShadow
    /// 9314 is false for battle zombies. Preview actors stay visible. Default true.</summary>
    bool IsZombieBodyRenderVisible(ActorInstance state) => true;

    /// <summary>R147 P44: spawn PROJECTILE_HOMING_SPIKE with locked target handle. Initial
    /// VelocityX=2, VelocityY=0, range flags 11; the runtime steers only this locked target.</summary>
    void SpawnHomingProjectileRequest(ActorInstance owner, ProjectileDefinition projectile, float x, float y,
        int row, long targetHandle) { }

    /// <summary>R147 P46: current live money coin view in creation order (no sun tokens).</summary>
    IReadOnlyList<GoldMagnetCoinInfo> GoldMagnetCoins() => Array.Empty<GoldMagnetCoinInfo>();

    /// <summary>Coin::Die without scoring: remove the absorbed coin from the live coin list.</summary>
    bool GoldMagnetTakeCoin(int coinId) => false;

    /// <summary>Gold magnet item arrival: AddCoins(value) + mCoinsCollected += value;
    /// FOLEY_COIN is requested by the component. Must NOT increment mLevelCoinsCollected.</summary>
    void GoldMagnetCreditRequest(int value) { }

    /// <summary>Board::ShowCoinBank: mCoinBankFadeCount = 1000.</summary>
    void GoldMagnetShowBankRequest() { }

    /// <summary>R148 P48 COBBIG Fire: origin=mX-44,mY-184; velX=.001,velZ=-8,accZ=0;
    /// target click coords produce cob targetX=clickX-87 and target row from clickX-47,clickY.</summary>
    void SpawnCobProjectileRequest(ActorInstance owner, ProjectileDefinition projectile, float x, float y,
        float clickTargetX, float clickTargetY) { }

    /// <summary>R149 P49 Plant::ImitaterMorph: remove this Imitater Die() and AddPlant the
    /// chosen target at the same cell with mImitaterType=SEED_IMITATER marker/filter.</summary>
    void ReplaceImitaterRequest(ActorInstance actor) { }

    int RowAreaDamageRequest(ActorInstance source, in RowAreaDamageSpec spec, Action? onHit)
    {
        var hits = RowAreaDamageRequest(source, in spec);
        for (var i = 0; i < hits; i++)
            onHit?.Invoke();
        return hits;
    }

    /// <summary>
    /// Scaredy-shroom threat query: original UpdateScaredyShroom scans every zombie for
    /// |row - actor.Row| &lt;= rowSpan and GetCircleRectOverlap(centerX, centerY, radius,
    /// GetZombieRect()). The scene bridge checks the generic zombie body rect
    /// (ExplosionGeometry.OverlapsZombieBody); bare hosts inherit "no threat".
    /// </summary>
    bool TryGetZombieNearPoint(ActorInstance actor, float centerX, float centerY,
        float radiusPixels, int rowSpan, out ActorTarget target)
    {
        target = default;
        return false;
    }

    /// <summary>
    /// Original Plant::FindTargetZombie horizontal overlap test for melee-trigger plants
    /// (r40): Plant attack rect [attackLeft, attackRight] against the ordinary zombie body
    /// rect x+36..x+78, same row, living and headed. A zombie already in its eating phase
    /// is allowed to overlap by up to <paramref name="eatingExtraRange"/> pixels outside
    /// the plant rect (Plant.cpp aExtraRange=30 for Potato Mine), and the leftmost target
    /// wins (highest -aZombieRect.mX weight). Hosts that only implement the legacy nearest-
    /// target query inherit this non-eating geometric check.
    /// R162 B: <paramref name="rangeFlags"/> is the caller's GetDamageRangeFlags (POTATO_MINE
    /// data = 77). Every candidate is gated through the shared Zombie::EffectedByDamage
    /// predicate, like PvZ-Portable Plant::FindTargetZombie does before its rect test; without
    /// it an airborne Balloon (Flying, not in 77) made an armed mine detonate with no damage.
    /// </summary>
    bool TryGetZombieTargetInRange(ActorInstance actor, float attackLeft, float attackRight,
        float eatingExtraRange, DamageRangeFlags rangeFlags, out ActorTarget target)
    {
        if (!TryGetZombieTarget(actor, out target))
            return false;
        if (rangeFlags != 0)
        {
            var zombies = ZombieInstances;
            for (var i = 0; i < zombies.Count; i++)
                if (zombies[i] is { } z && z.Handle == target.Handle)
                    return CombatEligibility.EffectedByDamage(z, rangeFlags);
        }
        var body = ZombieAttackRules.BodyForTarget(target, ZombieInstances);
        var zombieLeft = target.X + body.Left;
        var overlap = MathF.Min(attackRight, zombieLeft + body.Width) - MathF.Max(attackLeft, zombieLeft);
        return overlap >= 0f;
    }

    /// <summary>
    /// Original Plant::FindTargetZombie horizontal-overlap selection for the melee-consume
    /// attack rect (local 1.0.0.1051 0x4675c0, called by Plant::UpdateChomper 0x461320).
    /// Same-row living headed zombies qualify when GetRectOverlap(attackRect, zombieRect)
    /// is at least -extraRange, or -eatingExtraRange while the zombie is in its eating pose
    /// (mIsEating / ActorPhase.Attacking). The leftmost qualifying zombie body wins. Hosts
    /// that only implement the legacy nearest-target query inherit a single-target
    /// geometric fallback with the wider of the two allowances.
    /// </summary>
    bool TryGetZombieTargetInAttackRect(ActorInstance actor, float attackLeft, float attackRight,
        float extraRange, float eatingExtraRange, out ActorTarget target)
    {
        if (!TryGetZombieTarget(actor, out target))
            return false;
        var allowed = MathF.Max(MathF.Max(0f, extraRange), MathF.Max(0f, eatingExtraRange));
        return MeleeTargetRules.IsInRange(attackLeft, attackRight, target.X, allowed,
            ZombieAttackRules.BodyForTarget(target, ZombieInstances));
    }

    /// <summary>Zombie-side query: the plant this walker should eat.</summary>
    bool TryGetPlantTarget(ActorInstance actor, out ActorTarget target);

    /// <summary>r153: attack-type-qualified Zombie::FindPlantTarget (Zombie.cpp 6429-6448).
    /// CHEW is the eating-order target; VAULT keeps only the normal-position plant
    /// (Zombie.cpp 6417-6424). Bare hosts that only implement the two-argument query keep
    /// their old CHEW answer and have no VAULT target.</summary>
    bool TryGetPlantTarget(ActorInstance actor, ZombiePlantAttackType attackType, out ActorTarget target)
    {
        if (attackType == ZombiePlantAttackType.Chew)
            return TryGetPlantTarget(actor, out target);
        // Headless legacy hosts have no plant list: keep their two-argument answer for VAULT
        // too (before pumpkins a walker's VAULT and CHEW candidates were always the same plant).
        // A host that does expose PlantInstances gets the real four-slot VAULT rule.
        var plants = PlantInstances;
        if (plants.Count == 0)
            return TryGetPlantTarget(actor, out target);
        target = default;
        var found = PlantStackRules.FindPlantTarget(actor, attackType, plants, this);
        if (found is null)
            return false;
        target = new ActorTarget(found.Handle, found.ActorId, found.X, found.Y, found.Row, found.Health,
            found.Definition, found.CanBeEaten, found.Sleeping);
        return true;
    }

    /// <summary>v1.1.0 I,Zombie: Challenge::IZombieGetBrainTarget(this) != null. The host applies
    /// the exact source exclusion list and 1051 GetZombieAttackRect (PRE_VAULT 50+mX, Balloon +25,
    /// WalkingBackwards/Bungee null) and is the only place the brain's chew flash is armed.
    /// Default false keeps every non-IZ host unchanged.</summary>
    bool IZombieBrainInReach(ActorInstance actor) => false;

    /// <summary>v1.1.0 I,Zombie: Challenge::IZombieEatBrain(this) on the global eat beat
    /// (mZombieAge % TICKS_BETWEEN_EATS == 0, chilled x2): brain counter-- and score at 0.
    /// Called by WalkerComponent only when IZombieBrainInReach is true.</summary>
    void IZombieBrainBite(ActorInstance actor) { }

    /// <summary>v1.1.10 I,Zombie: Zombie::AnimateChewEffect 4786-4792 — at the eat-reanim
    /// timed events (0.14/0.68) a zombie chewing a brain refreshes that brain's
    /// mTransparentCounter = max(cur, 25) and returns (never a plant flash). Returns true when
    /// a live brain target was found and armed.</summary>
    bool IZombieBrainChewEffect(ActorInstance actor) => false;

    /// <summary>v1.2.3 I,Zombie: Zombie::UpdateZombieGargantuar doSmash 2234-2240 —
    /// IZombieGetBrainTarget(this) != null. Kept separate from IZombieBrainInReach because the
    /// eater exclusion list (IZombieCanEatBrain) explicitly excludes GARGANTUAR/REDEYE.
    /// Default false keeps every non-IZ host unchanged.</summary>
    bool IZombieGargantuarBrainInReach(ActorInstance actor) => false;

    /// <summary>v1.2.3 I,Zombie: Gargantuar smash .64 timed event (1051 Zombie.cpp 2114-2121):
    /// IZombieGetBrainTarget(this) → IZombieSquishBrain(brain) (squish cue + score). Called by
    /// GargantuarComponent BEFORE FOLEY_THUMP/ShakeBoard (1051 order 2124-2125). Default false.</summary>
    bool IZombieGargantuarSquishBrainTimedEvent(ActorInstance actor) => false;

    /// <summary>v1.1.0 V110-42: Zombie::EatPlant 7020-7028 I,Zombie sunflower stage drop. Called
    /// from the damage pipeline BEFORE the bite health decrement so the AddCoin RNG draws happen
    /// at the same eat-call point as 1051. amount is the bite damage about to be applied.</summary>
    void IZombiePlantEatSunDrop(ActorInstance plant, int amount) { }

    /// <summary>v1.1.0 V110-42: Challenge::IZombiePlantDropRemainingSun 4952-4962
    /// (Plant::Squish 2375 / Zombie::BungeeLiftTarget 1217): drop health/40+1 sun coins at
    /// plant.X + 5*i, plant.Y. Called at the exact Squish / Bungee lift call sites.</summary>
    void IZombiePlantDropRemainingSun(ActorInstance plant) { }

    /// <summary>All on-board zombie instances in original board-list (spawn) order. Ice-shroom
    /// IceZombies iterates every zombie; bare hosts have none.</summary>
    IReadOnlyList<ActorInstance> ZombieInstances => Array.Empty<ActorInstance>();

    /// <summary>W4 4-1 Z_16 Jack KillAllPlantsInRadius iteration set. The scene bridge returns
    /// its plant list in board order; bare hosts inherit none.</summary>
    IReadOnlyList<ActorInstance> PlantInstances => Array.Empty<ActorInstance>();

    /// <summary>W4 4-1 Jack (Zombie.cpp 2063-2071, Board.cpp 9372-9420): KillAllZombiesInRadius.
    /// Default implements the exact source predicate over ZombieInstances (EffectedByDamage flags,
    /// row span and inclusive circle-body overlap; burn=true calls ApplyBurn directly and is NOT
    /// blocked by popping damage immunity). Returns the number of qualifying zombies.</summary>
    int KillAllZombiesInRadiusRequest(ActorInstance source, float centerX, float centerY,
        float radiusPixels, int rowSpan, bool burn, int damageFlagsRaw)
    {
        var flags = (DamageRangeFlags)damageFlagsRaw;
        var hits = 0;
        var zombies = ZombieInstances;
        for (var i = 0; i < zombies.Count; i++)
        {
            var z = zombies[i];
            if (z is null || !z.IsZombie || !z.IsAlive) continue;
            if (Math.Abs(z.Row - source.Row) > rowSpan) continue;
            if (!CombatEligibility.EffectedByDamage(z, flags)) continue;
            if (!ExplosionGeometry.OverlapsZombieBody(centerX, centerY, radiusPixels, z.X, z.Y,
                    ZombieBodySpan.From(z), z.Altitude)) continue;
            if (burn)
                ActorSimulation.ApplyBurn(z, this);
            else
                ActorSimulation.ApplyDamage(z, 1800, DamageKind.Explosion, this,
                    DamageFlags.HitsShieldAndBody | DamageFlags.DoesntLeaveBody);
            hits++;
        }
        return hits;
    }

    /// <summary>W4 4-1 Jack (Zombie.cpp 2070, Board.cpp 9034-9049): KillAllPlantsInRadius with
    /// GetCircleRectOverlap against Plant::GetPlantRect (PlantStackRules: data rect; TALLNUT
    /// mX+10/w80, PUMPKIN mX/w100, default mX+10/w60). Returns the number of live plants that
    /// overlapped.</summary>
    int KillAllPlantsInRadiusRequest(ActorInstance source, float centerX, float centerY, float radiusPixels)
    {
        _ = source;
        var hits = 0;
        var plants = PlantInstances;
        for (var i = 0; i < plants.Count; i++)
        {
            var plant = plants[i];
            if (plant is null || !plant.IsPlant || !plant.IsAlive) continue;
            if (!PlantStackRules.CircleOverlapsPlant(plant, centerX, centerY, radiusPixels)) continue;
            ActorSimulation.ApplyDamage(plant, 1_000_000, DamageKind.Explosion, this);
            hits++;
        }
        return hits;
    }

    /// <summary>W4 4-1 Jack (Zombie.cpp 2077-2080): Challenge::ScaryPotterJackExplode chain.
    /// 4-5 (Vasebreaker) is not implemented; a future mode host overrides this. Default no-op.</summary>
    void ScaryPotterJackExplodeRequest(ActorInstance source, float centerX, float centerY) { }

    /// <summary>LawnApp::IsScaryPotterLevel. Used only by Z_16 Initialize to force
    /// mPhaseCounter=10 (Zombie.cpp 512-515). Default false; a future 4-5 host overrides.</summary>
    bool IsScaryPotterLevel => false;

    /// <summary>Zombie::FindZombieTarget for the chewing zombie (r54 Hypno): living zombie in
    /// the same row with the opposite mind-controlled state whose body rect overlaps this
    /// zombie attack rect by >=20, or by >=0 while it is eating. First in board order wins.
    /// The default implementation uses ZombieInstances so simple headless hosts work too.</summary>
    bool TryGetZombieFoodTarget(ActorInstance actor, out ActorTarget target) =>
        ZombieMeleeRules.TryFindFoodTarget(actor, ZombieInstances, out target);

    /// <summary>Doom-shroom KillAllPlantsNearDoom: every living plant in the same cell Dies.
    /// Bare hosts ignore the request.</summary>
    void KillPlantsInCellRequest(ActorInstance source, float worldX, int row) { }

    /// <summary>Doom-shroom AddACrater at PixelToGridX(worldX),row with a GridItem counter
    /// of durationTicks (18000); the runtime owns blocking/drawing/expiry.</summary>
    void CraterRequest(ActorInstance source, float worldX, int row, int durationTicks) { }

    void SpawnProjectileRequest(ActorInstance owner, ProjectileDefinition projectile, float x, float y, int row, int direction);
    /// <summary>W5 P_33 MOTION_LOBBED request (Plant::Fire 4682-4723): source-computed arc values
    /// from the fire-tick target. Bare hosts inherit a straight fallback so legacy unit hosts still compile.</summary>
    void SpawnLobbedProjectileRequest(ActorInstance owner, ProjectileDefinition projectile, float x, float y,
        int row, float velocityX, float velocityY, float velocityZ, float accelerationZ, DamageRangeFlags rangeFlags) =>
        SpawnProjectileRequest(owner, projectile, x, y, row, 1, rangeFlags);
    /// <summary>r144: per-shot mDamageRangeFlags override (Plant::Fire 4680 sets the projectile's
    /// flags from GetDamageRangeFlags(thePlantWeapon), e.g. Cactus low=1 / high=2). Hosts that
    /// do not override keep their old behaviour and the projectile definition's RangeFlags.</summary>
    void SpawnProjectileRequest(ActorInstance owner, ProjectileDefinition projectile, float x, float y, int row,
        int direction, DamageRangeFlags rangeFlags) => SpawnProjectileRequest(owner, projectile, x, y, row, direction);
    void DamageRequest(ActorInstance source, ActorTarget target, int damage, DamageKind kind);
    void ExplosionRequest(ActorInstance source, int damage, int radiusColumns, int radiusRows);
    /// <summary>
    /// Pixel-geometry explosion (r24). Hosts that only implement the legacy column overload
    /// inherit this default, which forwards the legacy approximation.
    /// </summary>
    void ExplosionRequest(ActorInstance source, in ExplosionSpec spec) =>
        ExplosionRequest(source, spec.Damage, spec.LegacyRadiusColumns, spec.LegacyRadiusRows);
    void SunRequest(ActorInstance source, int value, float x, float y);
    /// <summary>W5 M8 Marigold single silver/gold coin (Board::AddCoin at mX,mY, COIN_MOTION_COIN).</summary>
    void MarigoldCoinRequest(ActorInstance source, bool gold) { }
    /// <summary>W5 M10 final Boss defeated: host handles other zombies, first-clear/replay award.</summary>
    void BossDefeated(ActorInstance boss) { }
    void ChompRequest(ActorInstance source, ActorTarget target);
    /// <summary>
    /// r66 Zombie::DropLoot entry: called once per zombie life at the original semantic point
    /// (head threshold, normal death after PlayDeathAnim, MowDown squash start, DieWithLoot, or
    /// the charred burn branch). Hosts without a coin board accept the default no-op; the
    /// scene host consumes the shared board RNG (Rand(30000) and CoinInitialize draws).
    /// </summary>
    void ZombieLootRequested(ActorInstance actor, ZombieLootReason reason) { }
    /// <summary>
    /// r87 generic Board::DropLootPiece entry for non-zombie sources. posX/posY are the
    /// source's (thePosX,thePosY) point before DropLootPiece's money -40 shift; dropFactor is
    /// the source argument (graveConsume: mX+offsetX,mY+offsetY,12). The host owns the shared
    /// Rand(30000), CoinRules classification and AddCoin; hosts without a coin board no-op.
    /// </summary>
    void RequestLootPiece(float posX, float posY, int dropFactor, ZombieLootReason reason) { }
    void ReportActorEvent(in ActorEvent evt);
    void PlayCue(string cue);
    /// <summary>W4 4-1 StopZombieSound: stop a looping Foley cue started by this actor's host
    /// (FOLEY_JACKINTHEBOX). The scene bridge routes this to AudioDirector.StopFoleyCue; bare
    /// hosts inherit a no-op.</summary>
    void StopCue(string cue) { }
    /// <summary>r132: explicit caller semitone pitch (original PlayFoleyPitch). Default ignores.</summary>
    void PlayCue(string cue, float pitchSemitones) => PlayCue(cue);
    /// <summary>v1.0.14: original PlaySample non-Foley path (RVthrow, bossexplosion, cutscene
    /// bungee_scream). Must NOT consume the shared Foley RNG; LevelRuntime bridge forwards to
    /// LevelAudioBridge.PlaySfx, bare hosts ignore.</summary>
    void PlaySampleSfx(string id, float volumeDb = 0f) { }
    /// <summary>v1.0.14 1051 BossDie at BossStartDeath: wipe all other zombies and fade boss
    /// music immediately, while the 1.88s 24fps head-leave retract is still playing.</summary>
    void BossDeathStarted(ActorInstance boss) { }
    /// <summary>r114 original Board::ShakeBoard(amountX, amountY) for a deterministic 100 Hz
    /// tick count (12 on every shipped call site). Presentation-only: must never consume RNG,
    /// change hit boxes/logical X/Y or enter saves. Bare hosts inherit the no-op.</summary>
    void ScreenShakeRequest(int amountX, int amountY, int ticks) { }
    /// <summary>r114 original PARTICLE_FULLSCREEN explosion flash request. Only Doom (purple)
    /// and Ice (blue) ask for it; the renderer derives duration/colour from ExplosionFlashRules
    /// and the MenuSettings.ExplosionFlashEnabled accessibility gate. Purely presentational.</summary>
    void ScreenFlashRequest(ExplosionFlashKind kind) { }

    /// <summary>
    /// r135: actor-root-local mouth centre of one attached head layer (index into
    /// Reanim.AttachmentLayers / ActorSprite.ExtraHeads data order) in the head's CURRENT
    /// visual shoot pose: the layer's mouthTrack cel centre transformed by that head player's
    /// reanim track matrix + the body attach overlay, scaled by the actor sprite and offset by
    /// its draw position (same basis as the Peashooter muzzle). Presentation hosts implement
    /// this from the live ActorSprite; bare/headless hosts inherit false, in which case the
    /// port-only edge-lane compensation pea keeps the original mX+45,mY+10 origin.
    /// </summary>
    bool TryGetHeadMouthPoint(ActorInstance actor, int headLayerIndex, out ActorPoint point)
    {
        point = default;
        return false;
    }

    /// <summary>
    /// W4: original Zombie::GetTrackPosition (Zombie.cpp 9565-9580) = body Reanimation's
    /// GetTrackMatrix(track).m02/m12 + mPosX/mPosY, i.e. the track's image-centre point
    /// (ReanimPlayer.GetTrackCenterLocal). Used by PogoBreak's PARTICLE_ZOMBIE_POGO at the
    /// stick track centre and by Magnet-shroom MagnetShroomAttactItem's GetTrackPosition
    /// origins (bucket, football helmet, screendoor, pogo stick, jack box, pickaxe).
    /// Presentation hosts return the live ActorSprite body pose; bare/headless hosts inherit
    /// false and callers fall back to their documented actor-origin offsets.
    /// </summary>
    bool TryGetActorTrackCenter(ActorInstance actor, string track, out ActorPoint point)
    {
        point = default;
        return false;
    }

    /// <summary>v1.0.21 ZomBotany: raw reanim track translation in stage world = Actor.X/Y + the
    /// body reanim's current track transform origin (mTransX/mTransY), WITHOUT the visual-root
    /// overlay or half-cel centre. Zombie.cpp UpdateZombiePeaHead 2345-2350 / UpdateZombieGatlingHead
    /// 2465-2470 build their projectile origin from mPosX + aTransform.mTransX and mPosY +
    /// aTransform.mTransY. Bare hosts inherit false and components use their fallback offset.</summary>
    bool TryGetActorTrackOrigin(ActorInstance actor, string track, out ActorPoint point)
    {
        point = default;
        return false;
    }

    /// <summary>W4 P_32: placed ladder GridItem candidates (Board::mGridItems GRIDITEM_LADDER).
    /// No live ladder-grid store exists in the project's W4 slice (LADDER_ZOMBIE is dataOnly and
    /// absent from every W4 allowed list), so the base host has none; tests / a future grid
    /// implementation can supply candidates and receive MagnetLadderRequest (GridItemDie).</summary>
    IReadOnlyList<MagnetLadderItem> MagnetLadders => Array.Empty<MagnetLadderItem>();

    bool TryFindMagnetLadder(ActorInstance plant, out IReadOnlyList<MagnetLadderItem> ladders)
    {
        ladders = MagnetLadders;
        return ladders.Count > 0;
    }

    /// <summary>Magnet-shroom placed-ladder branch (Plant.cpp 2149): GridItemDie of the picked ladder.</summary>
    void MagnetLadderRequest(ActorInstance plant, in MagnetLadderItem ladder) { }

    /// <summary>
    /// r136: centre of the projectile's drawn sprite relative to its logical (X,Y) position.
    /// Must come from the real presentation draw frame: the resolved projectile texture size
    /// plus BattleProjectile.ResolveDraw(width,height) (PEA's 28x28 texture -> (14,14)); never a
    /// hardcoded pixel constant. ShooterComponent subtracts this only from the port-only
    /// compensated straight pea's head-mouth origin so the pea BODY centre starts at the mouth
    /// opening (r135 used the mouth cel centre as top-left, leaving the body 14x14 down-right).
    /// Bare hosts inherit false; both this and TryGetHeadMouthPoint must succeed before the
    /// mouth origin is used, otherwise the compensated pea keeps its original mX+45,mY+10.
    /// </summary>
    bool TryGetProjectileDrawCenterOffset(ProjectileDefinition projectile, out ActorPoint offset)
    {
        offset = default;
        return false;
    }

    /// <summary>r118 residual-b B-01: original AddReanimation(x, y, renderOrder, REANIM_SPLASH)
    /// with optional OverrideScale. Presentation-only: consumes no board RNG and changes no
    /// logical position/hit box.</summary>
    void SplashRequest(float x, float y, int zIndex, float scaleX, float scaleY) { }

    // ---------------------------------------------------------------------------------
    // r116 3-6 JALAPENO / ZOMBONI / BOBSLED host requests
    // ---------------------------------------------------------------------------------
    /// <summary>Plant::BurnRow (Zombie.cpp 4227-4257): every same-row living zombie whose
    /// EffectedByDamage(rangeFlags) passes gets RemoveColdEffects() then ApplyBurn().
    /// Whole row, no geometry/radius limit (off-board exclusion is the caller's EffectedByDamage).
    /// Returns the number of zombies that passed the reach gate.</summary>
    int RowBurnRequest(ActorInstance source, int row, DamageRangeFlags rangeFlags) => 0;

    /// <summary>Board::DoFwoosh (Board.cpp 9281-9306): presentation-only 12-flame dragon fire.
    /// The caller already consumed the per-flame shared RNG draws.</summary>
    void FwooshRequest(ActorInstance source, in FwooshSpec spec) { }

    /// <summary>Jalapeno DoSpecial: Board::mIceTimer[mRow] = 20 (fast melt).</summary>
    void SetIceTimerRequest(int row, int ticks) { }

    /// <summary>GOTY Plant::IceZombies 4213: mBoard->mIceTrapCounter = ticks (300). The board
    /// counter is the pool-ice gate: PoolEffect mPoolCounter stops, CheckForPool freezes a
    /// zombie reaching the water edge with this countdown, SpawnZombiesFromPool is cancelled.</summary>
    void BoardIceTrapRequest(int ticks) { }

    /// <summary>Board::mIceTrapCounter read (0 = water not frozen). Bare hosts inherit 0.</summary>
    int BoardIceTrapTicks => 0;

    /// <summary>Zombie::UpdateZamboni ice trail: mIceMinX[row]=min(mIceMinX[row], iceX) and when
    /// iceX < 800 mIceTimer[row]=3000 (Board.cpp 4041-4058).</summary>
    void ZamboniIceRequest(ActorInstance source, int row, float iceX) { }

    /// <summary>Board::mIceTimer[row] != 0 row gate for ZOMBIE_BOBSLED (Board.cpp 2555).</summary>
    bool HasIceAtRow(int row) => false;

    /// <summary>Board::mIceTimer[row] read for the Bobsled ice refresh (max(500, current)).</summary>
    int IceTimerAtRow(int row) => 0;
    /// <summary>Board::mIceMinX[row] read for the Bobsled "past the ice end" damage gate.</summary>
    float IceMinXAtRow(int row) => 800f;
    /// <summary>mBoard-&gt;mIceTimer[row] = max(mIceTimer[row], ticks) (UpdateZombieBobsled 2693).</summary>
    void EnsureIceTimerAtLeast(int row, int ticks) { }

    /// <summary>Board::CanAddBobSled (Board.cpp 2625-2635): any row has mIceTimer &gt; 0 and
    /// mIceMinX &lt; 700. When false a composed ZOMBIE_BOBSLED is replaced by 4 normal zombies
    /// (Board::SpawnZombieWave 4955-4961).</summary>
    bool CanAddBobSled() => false;

    /// <summary>Zombie::CheckSquish / SquishAllInSquare: squish every plant of the cell the
    /// rolling Zamboni's attack rectangle overlaps by &gt;= 20 (Plant::Squish). Returns the
    /// number of squished plants.</summary>
    /// <param name="selectedTargetHandle">R163 extra: the plant found by FindPlantTarget at the
    /// hammer event (Spikerock special only when this is the Spikerock itself; a Spikerock inside
    /// a Pumpkin is skipped by SquishAllInSquare without damage or counter).</param>
    /// <param name="driveOver">R163 Zombie.cpp 6391-6410 SquishAllInSquare(theAttackType):
    /// ATTACKTYPE_DRIVE_OVER skips IsSpiky plants (Zomboni CheckSquish and Boss fire/iceball)
    /// and SEED_SPIKEROCK is never passed to Squish for any attack type. Gargantuar/REDEYE
    /// SMASH passes its FindPlantTarget(CHEW) handle in selectedTargetHandle: that Spikerock
    /// takes 20 Gargantuar damage + SpikeRockTakeDamage(50), and the rest of the cell is
    /// squished only when the rock dies (1051 Zombie.cpp 2089-2097). Boss stomp/RV callers
    /// use this host method for direct Plant::Squish(all plants) behaviour with driveOver=false.</param>
    int SquishPlantsInCellRequest(ActorInstance source, int column, int row, int selectedTargetHandle = 0, bool driveOver = false) => 0;

    /// <summary>R163 Board::PickRowForNewZombie(theZombieType) (Board.cpp 2572-2621) for a
    /// component summoner: Zombie::BossSpawnAttack (Zombie.cpp 9813) passes ZOMBIE_NORMAL
    /// ("Z_01"). The LevelRuntime host routes it through the SAME shared six-row
    /// mRowPickingArray / mWaveRowGotLawnMowered smooth picker as the normal wave spawner
    /// (0.01 recently mowered, 0.5 at delta 2, 1.0 otherwise), consuming one RandFloat draw.
    /// Bare hosts inherit a uniform fallback. Returns a 0-based board row.</summary>
    int PickRowForNewZombie(string zombieActorId) => Rng.NextBelow(RowCount);

    /// <summary>R163 Zombie::UpdateBossFireball (Zombie.cpp 10152-10161) mower sweep: for
    /// every mower in <paramref name="row"/> whose mPosX is strictly inside
    /// (fireballX, fireballX+50), call LawnMower::SquishMower. SquishMower does NOT write
    /// mWaveRowGotLawnMowered (only StartMower does). Returns the number squished.</summary>
    int BossFireballMowerRequest(ActorInstance source, int row, float fireballX) => 0;

    /// <summary>Zombie::CheckSquish(DRIVE_OVER) row scan: the first same-row plant whose
    /// Plant::GetPlantRect overlap with the zombie attack rect is &gt;= 20 gets its whole cell
    /// squished (SquishAllInSquare). Returns the squished plant count.</summary>
    int SquishRequest(ActorInstance source, int row) => 0;

    // ---------------------------------------------------------------------------------
    // r116 3-7 P_22 SPIKEWEED / ZAMBONI DAMAGE_SPIKE host requests
    // ---------------------------------------------------------------------------------
    /// <summary>Plant::DoRowAreaDamage for Spikeweed: one board-order scan of the same-row
    /// living zombies passing EffectedByDamage(rangeFlags) with STRICTLY positive body overlap
    /// against [AttackLeft, AttackRight]; each hit applies spec.Damage with spec.Flags (33 =
    /// BypassShield|Spike) and plays the splat foley. A victim whose ActorDefinition declares
    /// SpikeReaction takes the override damage and reports DestroysPlant (plain Spikeweed Die).
    /// Bare/test hosts inherit zero.</summary>
    SpikeweedAttackResult SpikeweedAttackRequest(ActorInstance source, in SpikeweedAttackSpec spec) => SpikeweedAttackResult.None;

    // ---------------------------------------------------------------------------------
    // r116 3-8 P_23 TORCHWOOD host request
    // ---------------------------------------------------------------------------------
    /// <summary>Plant::UpdateTorchwood (Plant.cpp 1378-1403): the torchwood plant's own 100 Hz
    /// update scans the live projectile pool for same-row PEA/SNOW_PEA whose rect overlaps its
    /// attack rect by >= 10 and converts them (PEA -> FIRE_PEA, SNOW_PEA -> PEA). The scene host
    /// (LevelRuntime) owns the pool. Bare/test hosts record the call and inherit a no-op.</summary>
    void TorchwoodConvertRequest(ActorInstance source) { }
    /// <summary>W4 P_28 Blover: Plant::BlowAwayFliers 4276 writes mBoard-&gt;mFogBlownCountDown=4000
    /// unconditionally (even when the level has no fog). The LevelRuntime bridge forwards to
    /// LevelRuntime.BlowFogWithBlover(); bare hosts inherit a no-op.</summary>
    void BloverBlowRequest(ActorInstance source) { }
    /// <summary>W5 P_33: Board::GetFlowerPotAt(column,row) live (not bungee-grabbed) FlowerPot.
    /// Used by Plant::Fire 4658-4660 mY-5 and PlantDrawHeightOffset 3576-3580.</summary>
    bool HasFlowerPotAt(int column, int row) => false;
    /// <summary>W5: true when a live non-FlowerPot plant stands in this cell; FlowerPot's body
    /// anim rate is 0 while covered (Plant.cpp 495-500) and re-rolled 10..15 when uncovered
    /// (Plant::Die 4955-4963).</summary>
    bool HasPlantAbovePotAt(int column, int row) => false;
}

/// <summary>Headless/default host: deterministic tick + RNG, records requests, no targets.</summary>
public class NullActorHost : IActorHost
{
    public NullActorHost(uint seed = 1u)
    {
        Rng = new Mt19937(seed);
    }

    public int Tick { get; private set; }
    public bool IsNight { get; set; }
    /// <summary>r116: optional terrain for headless presence/geometry probes; legacy Day default is unchanged.</summary>
    public TerrainKind Terrain { get; set; } = TerrainKind.Day;
    public Mt19937 Rng { get; }
    public List<ProjectileRequest> Projectiles { get; } = new();
    public List<ActorEvent> Events { get; } = new();
    public List<SunRequest> Suns { get; } = new();
    public List<ExplosionRequest> Explosions { get; } = new();
    public List<ExplosionSpec> ExplosionSpecs { get; } = new();
    public List<ChompRequest> Chomps { get; } = new();
    public List<RowAreaDamageSpec> RowAreaDamageRequests { get; } = new();
    public List<SquashDamageSpec> SquashDamageRequests { get; } = new();
    public List<(ActorInstance Source, ActorTarget Target, int Damage)> DamageRequests { get; } = new();
    public List<string> Cues { get; } = new();
    public bool IsFinalWaveStarted { get; set; }
    public List<(bool Gold, float X, float Y)> MarigoldCoins { get; } = new();
    public List<ActorInstance> Zombies { get; } = new();
    public IReadOnlyList<ActorInstance> ZombieInstances => Zombies;
    /// <summary>W4 4-1: plant-side list for KillAllPlantsInRadius tests/host defaults.</summary>
    public List<ActorInstance> Plants { get; } = new();
    public IReadOnlyList<ActorInstance> PlantInstances => Plants;
    /// <summary>W4 4-1: 4-5 ScaryPotter Initialize hook (Zombie.cpp 512-515).</summary>
    public bool IsScaryPotterLevel { get; set; }
    /// <summary>W4 4-1: StopZombieSound requests recorded by bare-host tests.</summary>
    public List<string> StopCues { get; } = new();
    public void StopCue(string cue) => StopCues.Add(cue);
    public List<(ActorInstance Source, float WorldX, int Row, int DurationTicks)> CraterRequests { get; } = new();
    public List<(ActorInstance Source, float WorldX, int Row)> KillPlantsInCellRequests { get; } = new();
    /// <summary>r66 drop-loot requests for pure actor-simulation tests (no coin board here).</summary>
    public List<(long Handle, ZombieLootReason Reason)> LootRequests { get; } = new();
    /// <summary>r87 generic world-point DropLootPiece requests (graveConsume component tests).</summary>
    public List<(float PosX, float PosY, int DropFactor, ZombieLootReason Reason)> LootPieceRequests { get; } = new();
    /// <summary>r114 headless request recording: last-wins is the runtime's job.</summary>
    public List<(int AmountX, int AmountY, int Ticks)> ScreenShakeRequests { get; } = new();
    public List<ExplosionFlashKind> ScreenFlashRequests { get; } = new();
    /// <summary>r118 residual-b: REANIM_SPLASH requests recorded by bare-host probes.</summary>
    public List<(float X, float Y, int ZIndex, float ScaleX, float ScaleY)> SplashRequests { get; } = new();
    public List<(long Source, int Row, DamageRangeFlags Flags)> RowBurnRequests { get; } = new();
    public List<FwooshSpec> FwooshRequests { get; } = new();
    public List<(int Row, int Ticks)> IceTimerRequests { get; } = new();
    public List<(long Source, int Row, float IceX)> ZamboniIceRequests { get; } = new();
    public List<(long Source, int Column, int Row)> SquishRequests { get; } = new();
    /// <summary>r116 3-7 headless request recording: Spikeweed DoRowAreaDamage calls.</summary>
    public List<SpikeweedAttackSpec> SpikeweedAttackRequests { get; } = new();
    /// <summary>r116 3-8: TorchwoodComponent.Tick calls in board order (headless recording).</summary>
    public List<ActorInstance> TorchwoodConvertRequests { get; } = new();
    /// <summary>W4 P_28: count of Blover fog-blow requests received by this bare host.</summary>
    public int BloverBlowRequests { get; private set; }
    public void BloverBlowRequest(ActorInstance source) => BloverBlowRequests++;
    public virtual void TorchwoodConvertRequest(ActorInstance source) => TorchwoodConvertRequests.Add(source);
    public SpikeweedAttackResult NextSpikeweedResult { get; set; } = SpikeweedAttackResult.None;
    public HashSet<int> IceRows { get; } = new();
    public bool CanAddBobSledFlag { get; set; }

    public void Advance() => Tick++;

    // r119: original Zombie::Initialize/PickRandomSpeed mPosY anchor = Board row Y - 30
    // (never Board::GridToPixelY without the zombie-specific offset).
    public float GetRowY(int row) => BoardGeometry.GetZombiePosYBasedOnRow(0f, row, Terrain);
    public float GetZombieRowY(float zombiePosX, int row) =>
        BoardGeometry.GetZombiePosYBasedOnRow(zombiePosX, row, Terrain);
    public bool IsWaterRow(int row) => BoardGeometry.IsWaterRow(Terrain, row);
    /// <summary>r116 3-4: bare-host relation lookup for TangleKelp's DieWithLoot / DragUnder.</summary>
    public ActorInstance? FindActor(long handle)
    {
        for (var i = 0; i < Zombies.Count; i++)
            if (Zombies[i] is { IsZombie: true, IsAlive: true } zombie && zombie.Handle == handle)
                return zombie;
        return null;
    }
    public ActorInstance? FindTeamActor(long handle)
    {
        for (var i = 0; i < Zombies.Count; i++)
            if (Zombies[i] is { IsZombie: true } zombie && !zombie.RemoveRequested && zombie.Handle == handle)
                return zombie;
        return null;
    }
    public int GetGridPixelX(int column) => BoardGeometry.GridToPixelX(column);
    public int GetGridPixelY(int column, int row) => BoardGeometry.GridToPixelY(column, row, Terrain);

    public virtual bool TryGetZombieTarget(ActorInstance actor, out ActorTarget target)
    {
        target = default;
        return false;
    }

    /// <summary>r116 3-7: class-level copy of the IActorHost default so a pure headless host
    /// (SpikeHost in the spikeweed tests) can override it with a synthetic target.</summary>
    public virtual bool TryGetZombieTargetInAttackSpan(ActorInstance actor, float attackLeft, float attackRight,
        DamageRangeFlags rangeFlags, out ActorTarget target)
    {
        target = default;
        if (!TryGetZombieTarget(actor, out target))
            return false;
        if (target.Row != actor.Row)
            return false;
        return RangedAttackTargetRules.Qualifies(attackLeft, attackRight, target.X,
            ZombieAttackRules.BodyForTarget(target, ZombieInstances));
    }

    public virtual bool TryGetPlantTarget(ActorInstance actor, out ActorTarget target)
    {
        target = default;
        return false;
    }

    public void SpawnProjectileRequest(ActorInstance owner, ProjectileDefinition projectile, float x, float y, int row, int direction)
    {
        Projectiles.Add(new ProjectileRequest(owner.Handle, owner.ActorId, projectile.Id, projectile.Damage > 0 ? projectile.Damage : owner.Definition.Damage, x, y, row, direction));
    }

    public readonly record struct StarShot(long Owner, string ProjectileId, float X, float Y, int Row,
        float VelocityX, float VelocityY, DamageRangeFlags RangeFlags, float RotationSpeed);
    public List<StarShot> StarShots { get; } = new();
    public void SpawnStarfruitProjectileRequest(ActorInstance owner, ProjectileDefinition projectile,
        float x, float y, int row, float velocityX, float velocityY, DamageRangeFlags rangeFlags, float rotationSpeed) =>
        StarShots.Add(new StarShot(owner.Handle, projectile.Id, x, y, row, velocityX, velocityY, rangeFlags, rotationSpeed));

    public void DamageRequest(ActorInstance source, ActorTarget target, int damage, DamageKind kind) =>
        DamageRequests.Add((source, target, damage));

    public void ExplosionRequest(ActorInstance source, int damage, int radiusColumns, int radiusRows) =>
        Explosions.Add(new ExplosionRequest(source.Handle, damage, radiusColumns, radiusRows, source.X, source.Y, source.Row));

    public void ExplosionRequest(ActorInstance source, in ExplosionSpec spec)
    {
        ExplosionSpecs.Add(spec);
        Explosions.Add(new ExplosionRequest(source.Handle, spec.Damage, spec.LegacyRadiusColumns, spec.LegacyRadiusRows,
            spec.CenterX, spec.CenterY, spec.Row));
    }

    public void MarigoldCoinRequest(ActorInstance source, bool gold) => MarigoldCoins.Add((gold, source.X, source.Y));
    public virtual long SpawnSummonedZombie(ActorInstance leader, string actorId, int row, float x, int slot) => 0;
    public bool BossWasDefeated { get; private set; }
    public void BossDefeated(ActorInstance boss) { _ = boss; BossWasDefeated = true; }
    public void SunRequest(ActorInstance source, int value, float x, float y) =>
        Suns.Add(new SunRequest(source.Handle, value, x, y));

    public void ChompRequest(ActorInstance source, ActorTarget target) =>
        Chomps.Add(new ChompRequest(source.Handle, target.Handle, source.X, source.Y, source.Row));

    public void ZombieLootRequested(ActorInstance actor, ZombieLootReason reason) =>
        LootRequests.Add((actor.Handle, reason));
    public void RequestLootPiece(float posX, float posY, int dropFactor, ZombieLootReason reason) =>
        LootPieceRequests.Add((posX, posY, dropFactor, reason));

    public void KillPlantsInCellRequest(ActorInstance source, float worldX, int row) =>
        KillPlantsInCellRequests.Add((source, worldX, row));

    public void CraterRequest(ActorInstance source, float worldX, int row, int durationTicks) =>
        CraterRequests.Add((source, worldX, row, durationTicks));

    public int RowAreaDamageRequest(ActorInstance source, in RowAreaDamageSpec spec)
    {
        RowAreaDamageRequests.Add(spec);
        return 0;
    }

    public int SquashDamageRequest(ActorInstance source, in SquashDamageSpec spec)
    {
        SquashDamageRequests.Add(spec);
        return 0;
    }

    public void ReportActorEvent(in ActorEvent evt) => Events.Add(evt);

    public void PlayCue(string cue) => Cues.Add(cue);
    public void ScreenShakeRequest(int amountX, int amountY, int ticks) => ScreenShakeRequests.Add((amountX, amountY, ticks));
    public void ScreenFlashRequest(ExplosionFlashKind kind) => ScreenFlashRequests.Add(kind);
    public void SplashRequest(float x, float y, int zIndex, float scaleX, float scaleY) =>
        SplashRequests.Add((x, y, zIndex, scaleX, scaleY));

    public virtual int RowBurnRequest(ActorInstance source, int row, DamageRangeFlags rangeFlags)
    {
        RowBurnRequests.Add((source.Handle, row, rangeFlags));
        return 0;
    }

    public virtual void FwooshRequest(ActorInstance source, in FwooshSpec spec) => FwooshRequests.Add(spec);
    public virtual void SetIceTimerRequest(int row, int ticks) => IceTimerRequests.Add((row, ticks));
    public virtual void ZamboniIceRequest(ActorInstance source, int row, float iceX) =>
        ZamboniIceRequests.Add((source.Handle, row, iceX));

    public virtual int IceTimerAtRow(int row) => 0;
    public virtual float IceMinXAtRow(int row) => 800f;
    public virtual void EnsureIceTimerAtLeast(int row, int ticks) { }

    public bool HasIceAtRow(int row) => IceRows.Contains(row);
    public bool CanAddBobSled() => CanAddBobSledFlag;
    public virtual int SquishPlantsInCellRequest(ActorInstance source, int column, int row, int selectedTargetHandle = 0, bool driveOver = false)
    {
        SquishRequests.Add((source.Handle, column, row));
        return 0;
    }

    public virtual int SquishRequest(ActorInstance source, int row)
    {
        SquishRequests.Add((source.Handle, -1, row));
        return 0;
    }

    public virtual SpikeweedAttackResult SpikeweedAttackRequest(ActorInstance source, in SpikeweedAttackSpec spec)
    {
        SpikeweedAttackRequests.Add(spec);
        return NextSpikeweedResult;
    }
}
