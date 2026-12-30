using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.Simulation;

namespace PVZGodotZP.Level;

public sealed partial class LevelRuntime
{
    public MowerPhase MowerPhaseFor(int row) =>
        _mowers.TryGetValue(row, out var mower) ? mower.Phase : MowerPhase.Hidden;

    public bool IsMowerVisible(int row) =>
        MowerPhaseFor(row) is MowerPhase.Intro or MowerPhase.Idle or MowerPhase.Running
            or MowerPhase.Squished;

    public float MowerX(int row) =>
        _mowers.TryGetValue(row, out var mower) ? mower.X : MowerIntroFrom;
    /// <summary>r119: live source mPosY of the mower (flat rows = rowTop+23; roof follows its init/run rules).</summary>
    public float MowerY(int row) =>
        _mowers.TryGetValue(row, out var mower) ? mower.Y : 0f;

    public int MowerKills(int row) => _mowers.TryGetValue(row, out var mower) ? mower.Kills : 0;
    public int MowerChompTicks(int row) => _mowers.TryGetValue(row, out var mower) ? mower.ChompTicks : 0;
    public int MowerRunTicks(int row) => _mowers.TryGetValue(row, out var mower) ? mower.RunTicks : 0;
    public float MowerLastSpeed(int row) => _mowers.TryGetValue(row, out var mower) ? mower.Speed : 0f;
    // r116 PoolCleaner accessors (presentation + probes).
    public bool MowerIsPoolCleaner(int row) => _mowers.TryGetValue(row, out var mower) && mower.IsPoolCleaner;
    public bool MowerIsRoofCleaner(int row) => _mowers.TryGetValue(row, out var mower) && mower.IsRoofCleaner;
    public float MowerAltitude(int row) => _mowers.TryGetValue(row, out var mower) ? mower.Altitude : 0f;
    public PoolMowerHeight MowerPoolHeight(int row) => _mowers.TryGetValue(row, out var mower) ? mower.PoolHeight : PoolMowerHeight.Land;
    public string MowerAnimation(int row) => _mowers.TryGetValue(row, out var mower) ? mower.Animation : "anim_normal";
    public bool MowerAnimationHolds(int row) => _mowers.TryGetValue(row, out var mower) && mower.AnimationHolds;

    /// <summary>
    /// 原版 FUN_004586E0：状态 2/3 每 tick 调用 FUN_00471BC0 推进 reanim；车轮在
    /// anim_normal（mFrameCount=17）上按 StartMower 写入的 mAnimRate=70 推进。
    /// Reanimation::Update：mAnimTime += 70*0.01/17，到 1 回绕；GetFrameTime 的
    /// REANIM_LOOP span=mFrameCount-1=16，所以 cursor=mAnimTime*16（0.6588 帧/tick，
    /// 17/70s=24.2857 tick 一圈）。这里给 LevelScene 一个确定性的光标（0..16），
    /// 30/60 fps 截图与 SeekTo 都不依赖墙钟。
    /// </summary>
    public float MowerAnimFrame(int row) =>
        _mowers.TryGetValue(row, out var mower) && mower.Phase == MowerPhase.Running
            ? mower.AnimFrame
            : _mowers.TryGetValue(row, out var squished) && squished.Phase == MowerPhase.Squished
                ? squished.SquishAnimFrame
            : 0f;

    /// <summary>当前 mAnimTime（0..1），仅供探针/自测对拍（r13）。</summary>
    public float MowerAnimTime(int row) =>
        _mowers.TryGetValue(row, out var mower) && mower.Phase == MowerPhase.Running
            ? mower.AnimTime
            : _mowers.TryGetValue(row, out var squished) && squished.Phase == MowerPhase.Squished
                ? squished.SquishAnimTime
            : 0f;

    private const float MowerAnimRateFps = 70f;
    private const int MowerAnimFrameCount = 17;

    /// <summary>
    /// 0x471BC0 Reanimation::Update: mAnimTime += mAnimRate*0.01f/mFrameCount (float32);
    /// REANIM_LOOP(loopType 0) wraps at 1. 0x472D90 GetFrameTime uses span=mFrameCount-1
    /// for loopType 0 (only 1/4/5 FULL_LAST_FRAME use mFrameCount), so cursor=animTime*16.
    /// </summary>
    private static void AdvanceMowerAnimation(MowerRuntime mower)
    {
        if (mower.IsPoolCleaner)
        {
            // Reanimation::Update: mAnimTime += mAnimRate*0.01/mFrameCount at mAnimRate 35.
            // anim_land/anim_water loop (span FrameCount-1); anim_suck/anim_landsuck hold at 1.
            var frames = PoolCleanerFrameCount(mower.Animation);
            mower.AnimTime += MowerPoolAnimRateFps * 0.01f / frames;
            if (mower.AnimationHolds)
            {
                if (mower.AnimTime > 1f)
                    mower.AnimTime = 1f;
                mower.AnimFrame = mower.AnimTime * frames;
            }
            else
            {
                while (mower.AnimTime >= 1f)
                    mower.AnimTime -= 1f;
                mower.AnimFrame = mower.AnimTime * (frames - 1);
            }
            return;
        }
        // R50 RoofCleaner: source RoofCleaner reanim has no named clips; timeline 9 frames and
        // StartMower mAnimRate=70. Reanimation::Update uses frameCount=9; GetFrameTime span=8.
        var frameCount = mower.IsRoofCleaner ? 9 : MowerAnimFrameCount;
        mower.AnimTime += MowerAnimRateFps * 0.01f / frameCount;
        while (mower.AnimTime >= 1f)
            mower.AnimTime -= 1f;
        mower.AnimFrame = mower.AnimTime * (frameCount - 1);
    }

    private void InitializeMowers()
    {
        _mowers.Clear();
        if (!_boardMode.UsesMowers || IsLastStandMode)
            return;
        // Board::InitLawnMowers 1616-1637: StageHasRoof() && !mPurchases[STORE_ITEM_ROOF_CLEANER]
        // returns immediately: a roof board without the shop upgrade has NO mowers at all.
        if (Plan.Terrain == TerrainKind.Roof && !RoofCleanerOwned)
            return;
        // r141: optional data mower rows. 4-5 mLevel35 has mowers on all 6 rows while only
        // rows 0..4 are playable (Board.cpp 1628-1635). Empty = every playable row as before.
        var mowerRows = Definition.Lawn?.MowerRows is { Count: > 0 } explicitRows
            ? explicitRows : Plan.PlayableRows;
        foreach (var row in mowerRows)
        {
            var waterRow = BoardGeometry.IsWaterRow(Plan.Terrain, row);
            // r118 LawnMowerInitialize (LawnMower.cpp:48-63): LAWNMOWER_POOL only when the row is
            // PLANTROW_POOL AND mPurchases[STORE_ITEM_POOL_CLEANER] is set. Otherwise the water
            // row gets an ordinary LAWNMOWER_LAWN; LawnMower::Update 260-268 makes that land
            // mower splash and Die() when it reaches mPosX > 50, so it cannot clear the pool.
            var poolCleaner = waterRow && PoolCleanerOwned;
            var roofCleaner = Plan.Terrain == TerrainKind.Roof && RoofCleanerOwned;
            _mowers[row] = new MowerRuntime
            {
                Row = row,
                Phase = MowerPhase.Hidden,
                X = MowerIntroFrom,
                Y = BoardGeometry.GetPosYBasedOnRow(MowerIntroFrom + 40f, row, Plan.Terrain) + MowerYOffset,
                IsPoolCleaner = poolCleaner,
                IsRoofCleaner = roofCleaner,
                Animation = poolCleaner ? "anim_land" : "anim_normal",
            };
        }
    }

    private static int PoolCleanerFrameCount(string animation) => animation switch
    {
        "anim_land" => 11,
        "anim_water" => 12,
        "anim_suck" => 24,
        "anim_landsuck" => 23,
        _ => 11,
    };

    private static void SetPoolMowerAnimation(MowerRuntime mower, string animation, bool holds)
    {
        mower.Animation = animation;
        mower.AnimationHolds = holds;
        mower.AnimTime = 0f;
        mower.AnimFrame = 0f;
    }

    /// <summary>r116: original LawnMower::UpdatePool (PvZ-Portable LawnMower.cpp:89-143).</summary>
    private void UpdatePoolMower(MowerRuntime mower)
    {
        var mowerY = mower.Y;
        var inPoolRange = mower.X > 26f && mower.X < 660f;
        switch (mower.PoolHeight)
        {
            case PoolMowerHeight.Land when inPoolRange:
                // LawnMower::UpdatePool 98-105: REANIM_SPLASH(x, y+25, renderOrder+1, 1.2x0.8) +
                // PLANTING_POOL at (x+50,y+42) + FOLEY_ZOMBIESPLASH. r118 residual-b B-01.
                RequestSplash(mower.X, mowerY + 25f, RowBandZ.Mower(mower.Row), 1.2f, 0.8f);
                SpawnPoolPlantingParticle(mower.X + 50f, mowerY + 42f, mower.Row);
                Audio.PlayCue("foley_zombiesplash");
                mower.PoolHeight = PoolMowerHeight.DownToPool;
                break;
            case PoolMowerHeight.DownToPool:
                mower.Altitude -= 2f;
                if (mower.Altitude <= -28f)
                {
                    mower.Altitude = 0f;
                    mower.PoolHeight = PoolMowerHeight.InPool;
                    SetPoolMowerAnimation(mower, "anim_water", holds: false);
                }
                break;
            case PoolMowerHeight.InPool:
                if (!inPoolRange)
                {
                    mower.Altitude = -28f;
                    mower.PoolHeight = PoolMowerHeight.UpToLand;
                    // r118 residual-b B-01: LawnMower.cpp 122-125 REANIM_SPLASH(x,y+25) 1.2x0.8.
                    RequestSplash(mower.X, mowerY + 25f, RowBandZ.Mower(mower.Row), 1.2f, 0.8f);
                    SpawnPoolPlantingParticle(mower.X + 50f, mowerY + 42f, mower.Row);
                    // LawnMower::UpdatePool 116-127: exiting the pool plays FOLEY_PLANT_WATER.
                    Audio.PlayCue("plant_water");
                    SetPoolMowerAnimation(mower, "anim_land", holds: false);
                }
                else if (mower.AnimationHolds && mower.AnimTime >= 1f)
                {
                    // original: PLAY_ONCE_AND_HOLD anim_suck completes -> anim_water loop.
                    SetPoolMowerAnimation(mower, "anim_water", holds: false);
                }
                break;
            case PoolMowerHeight.UpToLand:
                mower.Altitude += 2f;
                if (mower.Altitude >= 0f)
                {
                    mower.Altitude = 0f;
                    mower.PoolHeight = PoolMowerHeight.Land;
                }
                break;
        }
    }

    /// <summary>
    /// 原版 FUN_004586E0 状态 0：mCounter/100 做两次 smoothstep，mPosX = e*139-160；
    /// counter==100 切状态 1（待机，reanim 不推进）。入场在 LawnLay/Ready 阶段就开始，
    /// 所以不能等 InitializeBattle。
    /// </summary>
    /// <summary>v1.1.0 G06: 1051 LawnMower::Update 161-171 — MOWER_SQUISHED decrements
    /// mSquishedCounter and Die()s at 0 BEFORE the SCENE_PLAYING gate, so it ticks in every
    /// non-paused scene (Intro, Chooser, LawnLay, ReadySetPlant, AWARD, SCENE_ZOMBIES_WON).
    /// It never writes mWaveRowGotLawnMowered (no mower-loss protection).</summary>
    private void AdvanceSquishedMower(MowerRuntime mower)
    {
        if (mower.Phase != MowerPhase.Squished)
            return;
        mower.SquishedTicks--;
        if (mower.SquishedTicks > 0)
            return;
        mower.Phase = MowerPhase.Finished;
        GD.Print($"LEVEL squished mower gone row={mower.Row} tick={BattleTick} " +
                 $"mowerWave={_rowPicker.MowerWave(mower.Row)} (Die: still no protection write)");
    }

    /// <summary>v1.1.0 G06: the MOWER_SQUISHED branch for all non-Battle phases and the
    /// SCENE_ZOMBIES_WON house-entry block; AdvanceMowerCombat uses the single-mower form for
    /// the Battle path (including Portal Combat's second Update of a teleported mower).</summary>
    private void AdvanceSquishedMowers()
    {
        foreach (var mower in _mowers.Values)
            AdvanceSquishedMower(mower);
    }

    private void AdvanceMowers()
    {
        if (Phase is LevelPhase.Intro or LevelPhase.Chooser)
            return;
        foreach (var mower in _mowers.Values)
        {
            if (mower.Phase == MowerPhase.Hidden)
            {
                var start = MowerStartTick(mower.Row);
                if (TimelineTick < start)
                    continue;
                // SeekTo/--start-phase may jump past the 25-tick intro; keep the
                // deterministic curve instead of snapping to idle.
                var elapsed = (int)((TimelineTick - start) / 10f);
                mower.Phase = MowerPhase.Intro;
                mower.IntroTicks = Math.Max(0, elapsed);
                mower.X = MowerIntroFrom;
            }

            if (mower.Phase != MowerPhase.Intro)
                continue;
            mower.IntroTicks++;
            var t = Math.Clamp(mower.IntroTicks / (float)MowerIntroTicks, 0f, 1f);
            var eased = t * t * (3f - 2f * t);
            eased = eased * eased * (3f - 2f * eased);
            mower.X = MowerIntroFrom + (MowerIntroTo - MowerIntroFrom) * eased;
            if (mower.IntroTicks >= MowerIntroTicks)
            {
                mower.Phase = MowerPhase.Idle;
                mower.X = MowerIntroTo;
            }
        }

        if (Phase != LevelPhase.Battle || Bridge is not IActorCombatBridge combat)
            return;
        AdvanceMowerCombat(combat);
    }

    private void AdvanceMowerCombat(IActorCombatBridge combat, MowerRuntime? onlyMower = null)
    {
        foreach (var mower in _mowers.Values)
        {
            // v1.0.21 Challenge::UpdatePortal mower branch calls mower->Update() once for the
            // teleported mower in the same Challenge::Update tick (onlyMower = that instance).
            if (onlyMower is not null && !ReferenceEquals(mower, onlyMower))
                continue;
            // R163 LawnMower::Update 182-190: MOWER_SQUISHED is handled before any collision
            // scan / movement: decrement mSquishedCounter, Die() at 0, then return. The squished
            // mower never triggers StartMower, so it never writes mWaveRowGotLawnMowered.
        if (mower.Phase == MowerPhase.Squished)
        {
            AdvanceSquishedMower(mower);
            continue;
        }
            // Only READY (Idle) or already running mowers participate; Hidden/Intro/Finished
            // (e.g. a spent row mower from the selftest house-entry hook) must not fall into
            // the non-Idle branch below as if they were Running.
            if (mower.Phase is not (MowerPhase.Idle or MowerPhase.Running))
                continue;
            // LawnMower.cpp 208-236 walks mBoard->mZombies ONCE in list order. R10-M02:
            // the previous port had a READY pass then a fresh Running pass from snapshot[0];
            // an earlier headless zombie skipped while READY was wrongly re-hit after a later
            // zombie changed the mower state. Keep one ordered pass: while READY, skipped
            // earlier entries are never revisited; after a later entry triggers StartMower,
            // only REMAINING entries use TRIGGERED semantics (chomp=50).
            foreach (var snapshot in combat.SnapshotActors())
            {
                if (mower.Phase == MowerPhase.Idle)
                {
                    // FUN_004586E0: READY state + overlap >0 triggers StartMower() +
                    // mChompCounter=25 + MowZombie. READY skips headless/Bungee (the
                    // state-dependent part is also in MowerOverlapsZombie); once this loop
                    // advances past such an entry it is never revisited this tick.
                    if (snapshot.HeadDropped || snapshot.MowerSquashStarted ||
                        !MowerOverlapsZombie(mower, snapshot))
                        continue;
                    StartMower(mower, snapshot.X);
                    mower.ChompTicks = 25;
                    MowZombie(mower, snapshot, combat);
                    continue; // next ordered entry sees mower.Phase == Running
                }
                // Running/TRIGGERED collisions are tested BEFORE the move; sticky MOWERED
                // (51-tick squash) skips without resetting ChompTicks to 50 every tick.
                if (snapshot.MowerSquashStarted || !MowerOverlapsZombie(mower, snapshot))
                    continue;
                mower.ChompTicks = 50;
                MowZombie(mower, snapshot, combat);
            }

            if (mower.Phase != MowerPhase.Running)
                continue;
            mower.RunTicks++;

            // FUN_004586E0: every tick after collisions, decrement chompCounter and
            // evaluate PvzpAnimateCurveFloat(50, 0, chomp, 3.33, 1.0, CURVE_BOUNCE_SLOW_MIDDLE).
            // That curve gives a real deceleration/recovery window instead of a flat 1.0 px
            // crawl: with chomp=25 the hit tick is already ~1.00 px, then it eases back to
            // 3.33 px/tick; a re-trigger (chomp=50) starts fast and decelerates through 1.0.
            var speed = MowerSpeed;
            var baseSpeed = mower.IsPoolCleaner ? MowerPoolSpeed : MowerSpeed;
            speed = baseSpeed;
            if (mower.ChompTicks > 0)
            {
                mower.ChompTicks--;
                speed = MowerBounceSlowMiddleSpeed(mower.ChompTicks, baseSpeed);
            }
            mower.Speed = speed;
            mower.X += speed;
            // LawnMower::Update 253-254: mPosY follows the live mPosX after each triggered move.
            mower.Y = BoardGeometry.GetPosYBasedOnRow(mower.X + 40f, mower.Row, Plan.Terrain) + MowerYOffset;
            AdvanceMowerAnimation(mower);
            if (mower.IsPoolCleaner)
                UpdatePoolMower(mower);
            // RoofCleaner has no pool height/altitude machine; it rolls on the roof with normal
            // MowZombie (LawnMower.cpp 343-354 only changes draw translation, not movement).
            // r118 LawnMower::Update (LawnMower.cpp:260-268): an ordinary LAWNMOWER_LAWN on a
            // pool row splashes at mPosX > 50 (planting_pool at mPosX+50, mPosY+67), plays
            // SOUND_ZOMBIE_ENTERING_WATER and Die()s - it cannot keep clearing that row.
            if (!mower.IsPoolCleaner && BoardGeometry.IsWaterRow(Plan.Terrain, mower.Row) && mower.X > 50f)
            {
                var waterMowerY = mower.Y;
                // r118 residual-b B-01: LawnMower.cpp 262-264 REANIM_SPLASH(x,y+25) 1.2x0.8.
                RequestSplash(mower.X, waterMowerY + 25f, RowBandZ.Mower(mower.Row), 1.2f, 0.8f);
                SpawnPoolPlantingParticle(mower.X + 50f, waterMowerY + 67f, mower.Row);
                Audio.PlayCue("zombie_entering_water");
                mower.Phase = MowerPhase.Finished;
                mower.X = 50f;
                GD.Print($"LEVEL lawn mower fell into pool row={mower.Row} x={mower.X:F1} tick={BattleTick}");
                continue;
            }
            if (mower.X > MowerRightBoundary)
            {
                mower.Phase = MowerPhase.Finished;
                mower.X = MowerRightBoundary;
                GD.Print($"LEVEL mower finished row={mower.Row} kills={mower.Kills} tick={BattleTick}");
            }
        }
    }

    /// <summary>
    /// LawnMower::Update per-zombie gate: !dead, same row, not already MOWERED and
    /// Rect(mPosX, mPosY, 50, 80) vs Zombie::GetZombieRect overlapping by > 0 pixels.
    /// r119: both rectangles use the source mPosY anchors, never the row-top surrogate:
    /// mowerY = Board::GetPosYBasedOnRow(mower.X+40,row)+23; zombie top = State.Y - Altitude
    /// (GetZombieRect mBodyY = -mAltitude) with the live data body span. ActorSnapshot.X is mX.
    /// </summary>
    private bool MowerOverlapsZombie(MowerRuntime mower, in ActorSnapshot zombie)
    {
        // LawnMower::Update gate: only mDead/MOWERED are excluded; Dying and the burned phases
        // still overlap/are reachable through DAMAGES_DYING (127 includes bit5). Phase Dead is
        // this port's mDead; Phase Dying / IsBurnedPhase / IsBobsledBurned have IsAlive=false.
        // LawnMower.cpp 211-223: skip mDead, Boss, different row, MOWERED, TangleKelp targets,
        // and anything EffectedByDamage(127) rejects (notably MindControlled: mask 127 has no
        // DAMAGES_ONLY_MINDCONTROLLED bit, so a hypnotized zombie cannot trigger/be hit by mower).
        if (!zombie.IsZombie || zombie.Phase == ActorPhase.Dead || zombie.IsBoss || zombie.MowerSquashStarted ||
            zombie.Row != mower.Row || zombie.IsTangleKelpTarget ||
            !zombie.EffectedByDamage(DamageRangeFlags.All))
            return false;
        // LawnMower.cpp 229-232: a READY (Idle) mower cannot be triggered by a headless zombie
        // or a Bungee zombie; a running mower can still hit them. (R7-01)
        if (mower.Phase == MowerPhase.Idle && !CombatEligibility.MowerReadyCanTrigger(zombie.HeadDropped, zombie.IsBungee))
            return false;
        // r119: use the mower state mPosY. On flat rows it is rowTop+23 (and r118 PoolCleaner
        // idle/running draw anchors are unchanged); on roof READY keeps its initialized mPosY
        // while TRIGGERED updates it from live mPosX in AdvanceMowerCombat.
        var mowerY = mower.Y;
        var zombieLeft = zombie.X + zombie.BodyLeft;
        var zombieTop = zombie.Y - zombie.Altitude;
        var overlapX = MathF.Min(mower.X + MowerAttackWidth, zombieLeft + zombie.BodyWidth) -
                       MathF.Max(mower.X, zombieLeft);
        var overlapY = MathF.Min(mowerY + MowerAttackHeight, zombieTop + ProjectileCollision.ZombieBodyHeight) -
                       MathF.Max(mowerY, zombieTop);
        // LawnMower.cpp 226-227 GetRectOverlap is horizontal only; Balloon requires >20,
        // every other zombie >0. Port also keeps its existing >0 vertical-touch check.
        var minOverlap = CombatEligibility.MowerOverlapThreshold(zombie.IsBalloon);
        return overlapX > minOverlap && overlapY > 0f;
    }

    private void StartMower(MowerRuntime mower, float zombieX)
    {
        // Source-r40 LawnMower::StartMower FUN_00458da0: board+0x5f0+row*4 = mCurrentWave
        // (0-based count of already-spawned waves = _waveIndex) before state 2 is written.
        _rowPicker.RecordMowerTriggered(mower.Row, _waveIndex);
        mower.Phase = MowerPhase.Running;
        mower.RunTicks = 0;
        // LawnMower::StartMower 384-406: LAWNMOWER_POOL -> FOLEY_POOL_CLEANER (36, pitch 2);
        // land rows keep FOLEY_LAWNMOWER (2, pitch 10).
        Audio.PlayCue(mower.IsPoolCleaner ? "pool_cleaner" : "mower");
        GD.Print($"LEVEL mower triggered row={mower.Row} zombieX={zombieX:F1} " +
                 $"x={mower.X:F1} (LawnMower state 2, anim_normal)");
    }

    private void MowZombie(MowerRuntime mower, ActorSnapshot snapshot, IActorCombatBridge combat)
    {
        if (mower.IsPoolCleaner)
        {
            // LawnMower::MowZombie LAWNMOWER_POOL: anim_suck (in pool) / anim_landsuck
            // PLAY_ONCE_AND_HOLD at mAnimRate 35, then Zombie::DieWithLoot (no mower squash).
            // Source 157-172 plays FOLEY_SHOOP (64, pitchRange -5) before choosing the clip.
            Audio.PlayCue("shoop");
            var clip = mower.PoolHeight == PoolMowerHeight.InPool ? "anim_suck" : "anim_landsuck";
            SetPoolMowerAnimation(mower, clip, holds: true);
            var killed = combat.KillActorWithLoot(snapshot.Handle);
            if (killed)
                mower.Kills++;
            GD.Print($"LEVEL pool cleaner kill row={mower.Row} zombieX={snapshot.X:F1} mowerX={mower.X:F1} " +
                     $"chomp={mower.ChompTicks} clip={clip} killed={killed}");
            return;
        }
        // LawnMower::MowZombie (FUN_00458540): FOLEY_SPLAT + Zombie::MowDown. The Mower
        // damage starts the LawnMoweredZombie locator overlay (mIsAttachment=false): each
        // tick EffectSystem::Update + Zombie::UpdateReanim update it twice. T+1..T+50 give
        // 100 updates (mAnimTime .99999934); the 101st at the start of T+51 sets loopCount
        // and the same tick's UpdateMowered runs DropHead/DropArm -> DieWithLoot (source-r13).
        Audio.PlayCue("mower_splat");
        // Zombie::MowDown 8586-8616: DYING and PHASE_ZOMBIE_BURNED take the puff branch:
        // no LawnMoweredZombie overlay, immediate DieWithLoot (DropLoot) at once. The normal
        // TakeDamage path would reject IsDeadOrDying at 7979, so MowZombie must dispatch here.
        // Zombie::MowDown 8570-8584: CATAPULT and ZAMBONI explode immediately BEFORE the Puff
        // table and never get LawnMoweredZombie squash: AddParticle(CATAPULT_EXPLOSION at
        // X+80,Y+60,z=row+1 / ZAMBONI_EXPLOSION), PlayFoley(FOLEY_EXPLOSION), DieWithLoot.
        if (snapshot.IsCatapult || snapshot.IsZamboni)
        {
            if (combat is IActorHost specialFxHost)
            {
                specialFxHost.ReportActorEvent(new ActorEvent(ActorEventType.Particle,
                    snapshot.Handle, new ActorId(snapshot.ActorId), 0,
                    RowBandZ.At(snapshot.Row, (snapshot.HighRenderOffset ? RowBandZ.DancerBodySlot : RowBandZ.ZombieBodySlot) + 1), 0, 0,
                    snapshot.X + 80f, snapshot.Y + 60f, 0,
                    snapshot.IsCatapult ? "catapult_explosion" : "zamboni_explosion"));
                specialFxHost.PlayCue("explosion");
            }
            var exploded = combat.KillActorWithLoot(snapshot.Handle);
            if (exploded) mower.Kills++;
            GD.Print($"LEVEL mower special explosion kill row={mower.Row} zombieX={snapshot.X:F1} mowerX={mower.X:F1} " +
                     $"chomp={mower.ChompTicks} killed={exploded} type={(snapshot.IsCatapult ? "catapult" : "zamboni")}");
            return;
        }

        // Zombie::MowDown 8586-8617 Puff table is NOT only !IsAlive: alive Vaulting/grave/
        // dancer-rise/Snorkel-dive/Digger/Yeti/Dolphin/Gargantuar/Imp/Bungee/sled/Flying/InPool
        // also puff+Drop*+DieWithLoot immediately (no 51-tick MowerSquash overlay).
        if (snapshot.IsMowDownPuff)
        {
            // Source 8603-8606: REANIM_PUFF at (X-73,Y-56,row z+2) and PARTICLE_MOWER_CLOUD
            // at (X+110,Y,row z+1). Puff|anim_puff bound by R6-V1; mower_cloud is decoded from
            // EN MowerCloud.xml.compiled and merged into particles.json (r166).
            if (combat is IActorHost fxHost)
            {
                fxHost.ReportActorEvent(new ActorEvent(ActorEventType.OneShotReanim,
                    snapshot.Handle, new ActorId(snapshot.ActorId), 0,
                    RowBandZ.At(snapshot.Row, (snapshot.HighRenderOffset ? RowBandZ.DancerBodySlot : RowBandZ.ZombieBodySlot) + 2), 0, 0,
                    snapshot.X - 73f, snapshot.Y - 56f, 0, "Puff|anim_puff|12|0"));
                fxHost.ReportActorEvent(new ActorEvent(ActorEventType.Particle,
                    snapshot.Handle, new ActorId(snapshot.ActorId), 0,
                    RowBandZ.At(snapshot.Row, (snapshot.HighRenderOffset ? RowBandZ.DancerBodySlot : RowBandZ.ZombieBodySlot) + 1), 0, 0,
                    snapshot.X + 110f, snapshot.Y, 0, "mower_cloud"));
            }
            // Source 8607-8613 non-pool rows: DropHead(0), DropArm(0), DropHelm(0), DropShield(0)
            // before DieWithLoot. The bridge sets flags/reports drops and syncs visuals so the
            // limb/armor particle nodes survive the body's same-tick removal.
            combat.ApplyMowDownPuffDropParts(snapshot.Handle);
            var puffKilled = combat.KillActorWithLoot(snapshot.Handle);
            if (puffKilled) mower.Kills++;
            GD.Print($"LEVEL mower puff kill row={mower.Row} zombieX={snapshot.X:F1} mowerX={mower.X:F1} " +
                     $"chomp={mower.ChompTicks} killed={puffKilled}");
            return;
        }
        combat.ApplyDamageToActor(snapshot.Handle, 1800, DamageKind.Mower);
        mower.Kills++;
        GD.Print($"LEVEL mower kill row={mower.Row} zombieX={snapshot.X:F1} mowerX={mower.X:F1} " +
                 $"chomp={mower.ChompTicks}");
    }

    /// <summary>
    /// PvzpAnimateCurveFloat(50, 0, chompCounter, 3.33f, 1.0f, CURVE_BOUNCE_SLOW_MIDDLE):
    /// t=(chomp-50)/(0-50); bounce=1-|2t-1|; warped=2*bounce-bounce^2; lerp from 3.33 to 1.
    /// </summary>
    public static float MowerBounceSlowMiddleSpeed(int chompCounter, float baseSpeed = MowerSpeed)
    {
        var t = Math.Clamp((chompCounter - 50f) / (0f - 50f), 0f, 1f);
        var bounce = 1f - MathF.Abs(2f * t - 1f);
        var warped = 2f * bounce - bounce * bounce;
        return (1f - baseSpeed) * warped + baseSpeed;
    }

    public float MowerStartTick(int row)
    {
        if (Phase is LevelPhase.Intro or LevelPhase.Chooser)
            return int.MaxValue;
        // Source TimeLawnMowerStart[row] = 6300 - 50*row, shifted by mSodTime when a sod
        // reveal runs (1-3 mSodTime=0 -> 6150..6250; 1-1/1-2/1-4 -> 8100..8300 range).
        var sodEnd = HasSod ? SodEndTick : _introEndTick;
        var start = sodEnd + (6300 - 50 * row) - 6000;
        return Math.Max(0, Math.Min(start, _battleStartTick - 100));
    }
}
