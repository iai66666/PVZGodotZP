using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.Simulation;

namespace PVZGodotZP.Level;

public sealed partial class LevelRuntime
{
    private void UpdateBattle(bool gameUpdateOnly = false)
    {
        if (Phase != LevelPhase.Battle)
            return;

        // r141 Board::UpdateGame 5662-5677 runs its fog-offset block at the top of UpdateGame
        // (before mMainCounter++ / UpdateZombieSpawning / the countdown decrement below).
        UpdateFogOffsetStep(isIntro: false);
        // B05-B07: the second Board::UpdateGame of GAMEMODE_CHALLENGE_SPEED (Challenge.cpp
        // 1949-1952) contains only UpdateGameObjects + fog offset + mMainCounter++ +
        // UpdateSunSpawning/UpdateZombieSpawning/UpdateIce/IceTrapCounter/FogBlownCountDown/
        // UpdateProgressMeter. Outer Board::Update work (EffectSystem/reanim, GridItems, Dave,
        // Challenge updates and UpdateLevelEndSequence) must stay once per 100 Hz tick.
        if (!gameUpdateOnly)
            DaveOnBattleStep();
        TrackLastAliveZombie();
        if (!gameUpdateOnly)
        {
            UpdateLevelAward();
            IncrementGraveCounters(); // Board::UpdateGridItems (outer, once)
            AdvanceCraters();         // Board::UpdateGridItems (outer, once)
        }
        AdvanceIce();
        if (!gameUpdateOnly)
            AdvanceFireImpacts(); // reanim-only EffectSystem timeline
        AdvanceCobCannonTargeting();
        // r118 residual-b B-01: Reanimation::Update for every REANIM_SPLASH. Sits after Bridge.Tick /
        // AdvanceMowers and before UpdateProjectiles, i.e. the same tick's EffectSystem::Update.
        if (!gameUpdateOnly)
            AdvanceSplashEffects();

        foreach (var card in _battleCards)
        {
            if (card.CooldownTicks > 0)
                card.CooldownTicks--;
        }
        // v1.0.23: Board::Update calls UpdateTutorial once per tick (before UpdateGame);
        // original timer/card-ready/first-wave advice logic lives in LevelRuntime.Tutorial.cs.
        if (!gameUpdateOnly)
            TutorialTick();

        UpdateSuns();
        // r66: Board::Update money coins after suns, then the HUD coin-bank fade counter.
        UpdateCoins();
        if (!gameUpdateOnly && _coinBankFadeTicks > 0)
            _coinBankFadeTicks--;
        // Original Board::Update ticks the particle systems before projectiles;
        // planting particles are spawned in the click handler and already had one
        // constructor Update, so this advances existing effects once per 100 Hz tick.
        if (!gameUpdateOnly)
        {
            _plantingParticles.Advance();
            AdvancePoolPlantingParticles();
        // Original Board::Update calls mEffectSystem->Update() before projectiles, so this
        // advances existing impact particles first; a projectile hit then spawns a new
        // system already advanced once by its constructor (first draw = t=0).
            AdvanceProjectileParticles();
        // r65 grave rise particle systems (ZombieRise / WhackAZombieRise): 100 Hz, one Step
        // per battle tick after the constructor's initial update.
            AdvanceGraveRiseParticles();
        // v1.0.8 Coin::Collect PARTICLE_PRESENT_PICKUP systems (present/chocolate pickup).
            AdvanceZenPickupParticles();
            FlushDancerRiseParticles();
        }
        UpdateProjectiles();
        TickModeBattle();
        // Normal-night final-wave grave risers tick before UpdateWaves spawns new zombies; a
        // freshly spawned riser therefore receives its first decrement on the next 100 Hz tick.
        TickFinalWaveGraveRisers();
        if (!gameUpdateOnly && AutoDemo)
            UpdateAutoDemo();
        UpdateWaves();
        // v1.0.21 Challenge::Update 1953-1956 -> UpdateRainingSeeds runs after Board::UpdateGame
        // waves, before the later Ice/fog/progress counters (same Challenge::Update block).
        if (!gameUpdateOnly)
            TickRainingSeedsAfterWaves();
        // Board::UpdateGame 5686-5697: after UpdateZombieSpawning (and UpdateIce) the board
        // Ice-shroom pool-freeze counter is decremented once per 100 Hz tick. IceZombies set
        // it during UpdateGameObjects (earlier this same Step), so 300 becomes 299 now.
        AdvanceBoardIceTrapCounter();
        // r141 Board::UpdateGame 5699-5702: after UpdateZombieSpawning/UpdateIce the fog countdown
        // is decremented once per 100 Hz battle tick; Board::UpdateFog then uses the NEW value.
        DecrementFogBlownCountdown();
        // Board::UpdateGame calls UpdateProgressMeter() after UpdateZombieSpawning() in
        // the same 100Hz tick. Board::mMainCounter maps to BattleTick (both increment once
        // per step; only the %5/%20 cadence is used, so the phase offset is irrelevant).
        UpdateProgressMeter();
        if (gameUpdateOnly)
            return;
        UpdateLoseCheck();
        // r119 Board::UpdateLevelEndSequence (PvZ-Portable Board.cpp:1757-1799) runs after
        // UpdateGame: during the award fade this pays one untriggered mower every 40 ticks
        // (first at collect tick 200) as a collected GOLD coin worth 5, bottom row first.
        AdvanceLevelEndSequenceMowerCoins();
        // r141 Board::Update -> Challenge::Update -> UpdateLevelEndSequence for ScaryPotter.
        if (ScaryPotterActive)
        {
            TryFinishScaryPotterIfComplete();
            UpdateScaryPotterEndSequence();
        }
        // R165 survival: Board::UpdateLevelEndSequence mNextSurvivalStageCounter 500 -> 0
        // (stage retire + next-stage chooser). Ticks after UpdateWaves like Challenge::Update.
        if (IsSurvivalMode)
            TickSurvivalStageCounter();
        if (IsLastStandMode)
            TickLastStandBattle();
        // r141 review F-03: the conveyor is NOT ticked here anymore. Board::Update order is
        // UpdateGame(UpdateZombieSpawning)→UpdateFog→Challenge::Update(Stormy→Rain→Conveyor);
        // Step calls UpdateStormyNightTick/UpdateRainTick/TickConveyorAfterWaves after fog.
    }

    /// <summary>
    /// Board::UpdateProgressMeter (GOTY Board.cpp:5447-5506; local 1.0.0.1051 confirmed
    /// by source-r9): visible after the first wave spawn; current-wave start is
    /// (mCurrentWave-1)*total/(mNumWaves-1), the next is mCurrentWave*total/(mNumWaves-1);
    /// inter-wave fraction is max(countdown elapsed fraction, wave-health damage fraction);
    /// length = round(lerp(current,next,fraction)), and the bar catches up +1 every 20
    /// ticks (every 5 when more than one wave length behind). Never a stair-step
    /// WaveIndex/WaveCount jump. For 1-1 the first-time-adventure flag test is false, so
    /// total=150 and no flags are drawn (ProgressMeterHasFlags false).
    /// </summary>
    private void UpdateProgressMeter()
    {
        // v1.0.21 SLOT_MACHINE: Challenge::UpdateSlotMachine 1776 replaces the wave-progress
        // meter with banked sun/2000 -> 0..150 (PvzpAnimateCurve linear, FloatRoundToInt).
        if (SlotMachineActive)
        {
            var slotSun = Math.Clamp(_battleSun, 0, 2000);
            _progressMeterWidth = (int)(150f * slotSun / 2000f + 0.5f);
            return;
        }
        // v1.0.28 I,Zombie: Challenge::IZombieUpdate 4913 sets mProgressMeterWidth =
        // TodAnimateCurve(0,5,score,0,150,CURVE_LINEAR); the wave meter formula never applies.
        if (IZombieActive)
        {
            _progressMeterWidth = Math.Clamp((int)(150f * _izombieScore / 5f), 0, 150);
            return;
        }
        // v1.0.21 Beghouled: Challenge::UpdateBeghouled 1297 drives mProgressMeterWidth from the
        // match score (0..75 -> 0..150); the wave-progress formula below must not overwrite it.
        if (BeghouledActive)
            return;
        // Board::UpdateProgressMeter 5447-5460: final Boss levels replace the wave meter entirely.
        // mProgressMeterWidth = 150*(mBodyMaxHealth-mBodyHealth)/mBodyMaxHealth while the boss is
        // alive; once dead it is pinned 150. This branch is intentionally before the wave-index
        // early return: 5-10 suppresses normal waves and its meter must be visible at full HP.
        if (IsBossLevelActive)
        {
            var boss = Bridge is ActorSceneBridge sceneBridge
                ? sceneBridge.TryGetActorState((int)_bossHandle) : null;
            if (boss is not null && boss.IsAlive && boss.State != BossComponent.Defeated && boss.MaxHealth > 0)
                _progressMeterWidth = Math.Clamp(150 * (boss.MaxHealth - boss.Health) / boss.MaxHealth, 0, 150);
            else
                _progressMeterWidth = 150;
            return;
        }
        if (_waveIndex == 0 || WaveCount <= 0)
            return;
        if (_flagRaiseCounter > 0)
            _flagRaiseCounter--;
        const int totalWidth = 150;
        var numWavesPerFlag = ProgressMeterWavesPerFlag;
        var hasFlags = ProgressMeterHasFlags;
        var widthBudget = totalWidth;
        if (hasFlags)
            widthBudget -= 12 * WaveCount / numWavesPerFlag;
        if (WaveCount <= 1)
        {
            // Not reachable for the migrated 1-1 (4 waves); keep the single-wave edge safe.
            if (BattleTick % 20 == 0 && _progressMeterWidth < totalWidth)
                _progressMeterWidth++;
            return;
        }
        var waveLength = widthBudget / (WaveCount - 1);
        var currentWaveLength = (_waveIndex - 1) * widthBudget / (WaveCount - 1);
        var nextWaveLength = _waveIndex * widthBudget / (WaveCount - 1);
        if (hasFlags)
        {
            var extraLength = _waveIndex / numWavesPerFlag * 12;
            currentWaveLength += extraLength;
            nextWaveLength += extraLength;
        }

        var fraction = _waveCountdownStart > 0
            ? (_waveCountdownStart - _waveCountdown) / (float)_waveCountdownStart
            : 0f;
        if (_zombieHealthToNextWave != -1)
        {
            var healthCurrent = TotalZombiesHealthInWave(_waveIndex - 1);
            var damageTarget = _zombieHealthWaveStart - _zombieHealthToNextWave;
            if (damageTarget < 1)
                damageTarget = 1;
            var healthFraction = (damageTarget - healthCurrent + _zombieHealthToNextWave) / (float)damageTarget;
            fraction = MathF.Max(healthFraction, fraction);
        }
        // Local 0x41443D..0x41448D rounds half away from zero (positive: floor(x + 0.5)),
        // not MathF.Round's banker's rounding. The product can be negative only on a
        // malformed state; floor(x + 0.5) also matches half-up for the positive range here.
        var scaled = (nextWaveLength - currentWaveLength) * fraction;
        var rounded = scaled >= 0f ? (int)MathF.Floor(scaled + 0.5f) : (int)MathF.Ceiling(scaled - 0.5f);
        var length = Math.Clamp(currentWaveLength + rounded, 1, totalWidth);
        var delta = length - _progressMeterWidth;
        // adjust every 20cs, or every 5cs when more than a wave length behind
        if ((delta > waveLength && BattleTick % 5 == 0) || (delta > 0 && BattleTick % 20 == 0))
            _progressMeterWidth++;
    }

    /// <summary>R160: existingsun-token motion only (Coin::Update for suns), split out of UpdateSuns so Intro10 can animate produced suns without UpdateSunSpawning's sky-sun roll (source UpdateSunSpawning returns for GAMEMODE_INTRO).</summary>
    private void AdvanceSunTokens()
    {
        for (var i = _suns.Count - 1; i >= 0; i--)
        {
            var sun = _suns[i];
            // Coin::Update order: fading -> collected flight -> fall/motion. Once mFadeCount is
            // active only UpdateFade runs (no motion, no extra disappear increments).
            if (sun.FadeTicks > 0)
            {
                sun = sun with { FadeTicks = sun.FadeTicks - 1 };
                if (sun.FadeTicks <= 0)
                {
                    _suns.RemoveAt(i);
                    continue;
                }
                _suns[i] = sun;
                continue;
            }
            if (sun.Collected)
            {
                // Coin::UpdateCollected: both axes move abs(delta)/21 toward the seed-bank sun
                // icon; money is credited only after the pre-move distance is < 8 px.
                var dx = SunCollectTarget.X - sun.X;
                var dy = SunCollectTarget.Y - sun.Y;
                var distance = MathF.Sqrt(dx * dx + dy * dy);
                if (distance < SunCoinRules.CollectArriveDistance)
                {
                    _battleSun += sun.Value;
                    _suns.RemoveAt(i);
                    SunCollectedCount++;
                    continue;
                }
                // R79 REVIEW15-MECH-01: source mCollectionDistance = this tick's PRE-move delta
                // distance. Save it on the moved token so SunSprite scale/alpha uses the same
                // value the runtime used to test arrival (post-move geometry must not leak in).
                _suns[i] = sun with
                {
                    X = sun.X + dx / SunCoinRules.CollectStepDivisor,
                    Y = sun.Y + dy / SunCoinRules.CollectStepDivisor,
                    CollectionDistance = distance,
                    HasCollectionDistance = true,
                };
                continue;
            }
            if (sun.Falling)
            {
                // COIN_MOTION_FROM_SKY: constant mVelY=0.67 until mGroundY (existing sky token
                // coordinates are kept; produced suns below use original COIN_MOTION_FROM_PLANT).
                var y = sun.Y + (sun.VelocityY <= 0f ? SunCoinRules.SkyVelocityY : sun.VelocityY);
                if (y >= sun.TargetY)
                    sun = sun with { Y = sun.TargetY, Falling = false, Grounded = true };
                else
                    sun = sun with { Y = y };
                _suns[i] = sun;
                continue;
            }
            if (sun.FromCoinMotion && !sun.Grounded)
            {
                // r66: COIN_MOTION_COIN sun (whack-a-zombie sun window). Coin.cpp UpdateFall:
                // posY+=velY; velY+=0.15; posX+=velX; bounce at 0/740 (centre 30..770), landing
                // snaps and the disappear counter starts at 1 on the landing tick. No scale growth.
                if (sun.Y + sun.VelocityY < sun.TargetY)
                {
                    var nextY = sun.Y + sun.VelocityY;
                    var nextVy = sun.VelocityY + 0.15f;
                    var nextX = sun.X + sun.VelocityX;
                    var nextVx = sun.VelocityX;
                    const float minCenterX = SunCoinRules.SunCenterOffset;
                    const float maxCenterX = 800f - SunCoinRules.CoinSize + SunCoinRules.SunCenterOffset;
                    if (nextX > maxCenterX)
                    {
                        nextX = maxCenterX;
                        nextVx = -0.4f - (float)_rng.NextFloatRange(0.4);
                    }
                    else if (nextX < minCenterX)
                    {
                        nextX = minCenterX;
                        nextVx = 0.4f + (float)_rng.NextFloatRange(0.4);
                    }
                    _suns[i] = sun with { X = nextX, Y = nextY, VelocityX = nextVx, VelocityY = nextVy };
                }
                else
                {
                    _suns[i] = sun with
                    {
                        X = MathF.Round(sun.X), Y = MathF.Round(sun.TargetY),
                        Grounded = true, Age = 1,
                    };
                }
                continue;
            }
            if (sun.FromPlant && !sun.Grounded)
            {
                // Coin::UpdateFall COIN_MOTION_FROM_PLANT (GOTY Coin.cpp:497-520,594-605):
                //   if (posY+velY < groundY) { posY+=velY; velY+=0.09; posX+=velX;
                //     clamp at BOARD_WIDTH-60 / 0 and reflect velX = ±(0.4+RandFloat(0.4)); }
                //   else { posY=groundY; posX=round(posX); }
                //   if (scale < GetSunScale()) scale += 0.02 else scale=GetSunScale();
                // r60 value curve with v1.0.12 large-sun anchor/cap (15->.5, 25->1, 50->1.5, >50->1.5);
                // CoinInitialize's 0.4 is multiplied by it in SpawnProducedSun.
                // SunToken uses reanim centre = coin top-left + (30,30), so X clamp is 30..770.
                if (sun.Y + sun.VelocityY < sun.TargetY)
                {
                    var nextY = sun.Y + sun.VelocityY;
                    var nextVy = sun.VelocityY + SunCoinRules.PlantGravity;
                    var nextX = sun.X + sun.VelocityX;
                    var nextVx = sun.VelocityX;
                    const float minCenterX = SunCoinRules.SunCenterOffset;
                    const float maxCenterX = 800f - SunCoinRules.CoinSize + SunCoinRules.SunCenterOffset;
                    if (nextX > maxCenterX)
                    {
                        nextX = maxCenterX;
                        nextVx = -SunCoinRules.PlantBounceMin - (float)_rng.NextFloatRange(SunCoinRules.PlantBounceRange);
                    }
                    else if (nextX < minCenterX)
                    {
                        nextX = minCenterX;
                        nextVx = SunCoinRules.PlantBounceMin + (float)_rng.NextFloatRange(SunCoinRules.PlantBounceRange);
                    }
                    sun = sun with { X = nextX, Y = nextY, VelocityX = nextVx, VelocityY = nextVy };
                }
                else
                {
                    var landingX = MathF.Round(sun.X);
                    sun = sun with { X = landingX, Y = MathF.Round(sun.TargetY), Grounded = true, Age = 0 };
                }
                // GOTY Coin.cpp:594-605: grow toward this value's full scale (not a global 1.0).
                sun = sun with { Scale = SunCoinRules.GrowProducedScale(sun.Scale, sun.Value) };
                _suns[i] = sun;
                continue;
            }

            // Grounded sun: Coin::UpdateFall's mDisappearCounter++ after mHitGround. Scale
            // growth for FROM_PLANT keeps running after it lands. At 750 ticks StartFade()
            // sets mFadeCount=15; the fade runs on the following ticks (above).
            // Coin.cpp 565-575 (1051): LAST_STAND while the challenge state is not ONSLAUGHT
            // skips the disappear counter and StartFade entirely (coins persist during prep).
            var lastStandPrep = IsLastStandMode && !_lastStandOnslaught;
            sun = sun with { Age = sun.Age + (lastStandPrep ? 0 : 1) };
            if (sun.FromPlant)
                sun = sun with { Scale = SunCoinRules.GrowProducedScale(sun.Scale, sun.Value) };
            if (!lastStandPrep && sun.Age >= SunCoinRules.SunDisappearTicks)
                sun = sun with { FadeTicks = SunCoinRules.SunFadeTicks };
            _suns[i] = sun;
        }

    }

    private void UpdateSuns()
    {
        AdvanceSunTokens();

        // Local 1051 UpdateSunSpawning 0x413a70 (0x413a73): skip only when tutorialState==13,
        // or tutorialState is 1/2 AND mPlants.mSize==0. State 3 is NOT skipped: its
        // sunCountDown=200 counts down and spawns the first sky sun while waiting for the
        // packet refresh. 1-2 states 5..8 never skip. (Zombie spawning is the {1,2,3,13}
        // set in UpdateZombieSpawning 0x413d00, driven by tutorial.blockSpawningStates.)
        if ((TutorialState is 1 or 2) && TutorialLivePlantCount() == 0)
            return;
        // HasConveyorBeltSeedBank: UpdateSunSpawning returns before the sky-sun roll.
        if (!UsesSkySun)
            return;
        // v1.0.28 Board::UpdateSunSpawning (1051 Board.cpp 5311-5320): StageIsNight() ||
        // HasLevelAwardDropped() returns before mSunCountDown-- / any sun RNG draw. The
        // countdown therefore pauses during an award drop and the survival stage clear.
        if (HasLevelAwardDropped)
            return;

        if (--_skySunCountdown > 0)
            return;
        // Local 1.0.0.1051 Board::UpdateSunSpawning (0x413a70; spawn path 0x413b85..0x413bec):
        //   x = Rand(550) + 100                      (draw x FIRST)
        //   n++ ; countdown = min(950, 425 + n*10) + Rand(275)   (draw timer SECOND)
        //   AddCoin(x, 60, COIN_SUN, FROM_SKY)
        // Coin ctor 0x430706 (motion 0): mVelY=0.67, mVelX=0, mGroundY = Rand(250) + 300
        //   (draw targetY THIRD). No playable-row draw is consumed for a sky sun.
        // r8b had the first two draws swapped, which fed the timer a different draw from
        // the shared stream (the GOTY reference draws the timer before x; local does not).
        var x = 100 + _rng.NextBelow(550);
        _skySunsFallen++;
        _skySunCountdown = Math.Min(950, 425 + _skySunsFallen * 10) + _rng.NextBelow(275);
        var targetY = 300 + _rng.NextBelow(250);
        // r109 Big Sun uses the same value rule as produced suns; the sky value 25 -> 50.
        var sunValue = EffectiveSunValue(25);
        var skySun = new SunToken(_nextSunId++, x, 60f, targetY, 0.67f, sunValue, 0, true, false,
            0f, SunCoinRules.SunScaleForValue(sunValue), DrawOrder: NextCoinDrawOrder());
        _suns.Add(AutoCollectSunIfEnabled(skySun));
        GD.Print($"LEVEL sky sun spawn n={_skySunsFallen} battleTick={BattleTick} x={x} y=60 targetY={targetY} value={sunValue} nextCountdown={_skySunCountdown}");
    }

    /// <summary>GUI 验收用自动演示：收已落地阳光，按教程种两株 P_01。不是生产逻辑。</summary>
    private void UpdateAutoDemo()
    {
        if (_boardMode is WallnutBowlingMode)
        {
            UpdateBowlingAutoDemo();
            return;
        }
        if (_conveyor != null)
        {
            UpdateConveyorAutoDemo();
            return;
        }
        if (Plan.PlayableRows.Count > 1)
        {
            // First-time 1-2 (and any future multi-row migrated level): a small deterministic
            // demo build order using only the real cards/sun/economy. 1-1 keeps its exact
            // two-P_01 tutorial demo below (single-row path is untouched).
            UpdateMultiRowAutoDemo();
            return;
        }
        if (_levelAwardActive && _levelAwardLanded && !_levelAwardCollecting && _levelAwardLandedTicks >= 60)
        {
            CollectLevelAward();
            return;
        }
        for (var i = 0; i < _suns.Count; i++)
        {
            var sun = _suns[i];
            if (sun.Falling || sun.Collected || sun.Age < 5)
                continue;
            // Let the collection flight run; money is added when it reaches (15,0).
            _suns[i] = sun with { Collected = true };
        }

        if (_plantsPlaced == 0 && BattleTick >= 10)
        {
            if (TutorialState == 1 && _battleCards.Count > 0)
                SelectBattleCard(0);
            TryPlant(0, 1, 2);
        }
        else if (_plantsPlaced == 1 && _battleSun >= 100 && _battleCards.Count > 0 &&
                 _battleCards[0].CooldownTicks <= 0)
        {
            if (TutorialState == 1)
                SelectBattleCard(0);
            TryPlant(0, 3, 2);
        }
    }

    /// <summary>Deterministic multi-row GUI/demo autoplay (not production AI): collect landed
    /// suns, then buy the next plan cell with real sun/card cooldown/terrain rules.
    /// Plan: sunflower mid, peashooter mid, sunflowers outer rows, peashooters outer rows,
    /// then a second line of peashooters on every playable row.</summary>
    private void UpdateMultiRowAutoDemo()
    {
        if (_levelAwardActive && _levelAwardLanded && !_levelAwardCollecting && _levelAwardLandedTicks >= 60)
        {
            CollectLevelAward();
            return;
        }
        for (var i = 0; i < _suns.Count; i++)
        {
            var sun = _suns[i];
            if (sun.Falling || sun.Collected || sun.Age < 5)
                continue;
            _suns[i] = sun with { Collected = true };
        }
        if (_autoPlantPlan == null)
            _autoPlantPlan = BuildMultiRowAutoPlantPlan();
        while (_autoPlantPlanIndex < _autoPlantPlan.Count)
        {
            var step = _autoPlantPlan[_autoPlantPlanIndex];
            var slot = -1;
            for (var i = 0; i < _battleCards.Count; i++)
            {
                if (string.Equals(_battleCards[i].SeedId, step.SeedId, StringComparison.Ordinal))
                {
                    slot = i;
                    break;
                }
            }
            if (slot < 0)
            {
                _autoPlantPlanIndex++;
                continue;
            }
            var card = _battleCards[slot];
        if (_battleSun < GetCurrentPlantCost(card) || card.CooldownTicks > 0)
                return;
            // TryPlant enforces the same terrain/occupancy/sun/cooldown rules as a real click.
            TryPlant(slot, step.Column, step.Row);
            _autoPlantPlanIndex++;
        }
    }

    private List<(string SeedId, int Column, int Row)> BuildMultiRowAutoPlantPlan()
    {
        var plan = new List<(string SeedId, int Column, int Row)>();
        var rows = Plan.PlayableRows.OrderBy(row => row).ToList();
        if (rows.Count == 0)
            return plan;
        if (!_battleCards.Any(card => string.Equals(card.SeedId, "PEASHOOTER", StringComparison.Ordinal)))
            return plan;
        var midRow = rows[rows.Count / 2];
        var canSunflower = _battleCards.Any(card => string.Equals(card.SeedId, "SUNFLOWER", StringComparison.Ordinal));
        if (canSunflower)
            plan.Add(("SUNFLOWER", 0, midRow));
        plan.Add(("PEASHOOTER", 1, midRow));
        if (canSunflower)
        {
            foreach (var row in rows)
            {
                if (row != midRow)
                    plan.Add(("SUNFLOWER", 0, row));
            }
        }
        foreach (var row in rows)
        {
            if (row != midRow)
                plan.Add(("PEASHOOTER", 1, row));
        }
        foreach (var column in new[] { 3, 2, 4 })
        {
            foreach (var row in rows)
                plan.Add(("PEASHOOTER", column, row));
        }
        return plan;
    }

    private static IReadOnlyList<ActorSnapshot> ProjectileSnapshots(IActorCombatBridge combat) =>
        combat is ActorSceneBridge liveBridge ? liveBridge.TickScopedSnapshots() : combat.SnapshotActors();

    private void UpdateProjectiles()
    {
        if (Bridge is not IActorCombatBridge combat)
            return;
        for (var i = _projectiles.Count - 1; i >= 0; i--)
        {
            // r60: one live object per original motion family (PeaProjectile / SnowPeaProjectile
            // / PuffProjectile). AdvanceMotion = Projectile::Update's mProjectileAge++ then
            // mPosX += mVelX. ExpiredAfterMotion = the CheckForCollision pre-checks that run
            // BEFORE FindCollisionTarget: MOTION_PUFF age>=75 -> Die(), then board bounds.
            var projectile = _projectiles[i];
            // R148 P48 COBBIG: dedicated free-fall/teleport/ground-impact route (never the
            // ordinary lobbed zombie collision/melon path below).
            if (projectile is CobBigProjectile cobBig)
            {
                cobBig.AdvanceCobMotion();
                // Ground hit only after the source teleport: initially Z=0 is numerically
                // greater than groundZ=-40, so the valid landed phase is Teleported && Z>-40.
                if (cobBig.Teleported && cobBig.Z > cobBig.Definition.LobbedGroundZ)
                {
                    var cx = cobBig.X + 80f;
                    var cy = cobBig.Y + 40f;
                    var burned = 0;
                    var clearedLadders = 0;
                    if (Bridge is ActorSceneBridge cobScene)
                    {
                        foreach (var snap in ProjectileSnapshots(combat))
                        {
                            // R151 M5/F-07: KillAllZombiesInRadius only skips mDead; Dying is
                            // still EffectedByDamage(127) and ApplyBurn handles it. Boss row
                            // deviation is forced to0. Geometry is the real per-type zombie rect.
                            if (!snap.IsZombie || snap.Phase == ActorPhase.Dead) continue;
                            if (!snap.IsBoss && Math.Abs(snap.Row - cobBig.TargetRow) > 1) continue;
                            if (!snap.EffectedByDamage(cobBig.RangeFlags)) continue;
                            if (!ExplosionGeometry.OverlapsZombieBody(cx, cy, 115f, snap.X, snap.Y, snap.Body,
                                    snap.Altitude, snap.BodyTopOffset, snap.BodyHeight))
                                continue;
                            if (cobScene.TryGetActorState(snap.Handle) is not { } zState) continue;
                            ActorSimulation.ApplyBurn(zState, (IActorHost)cobScene);
                            cobScene.InvalidateTickScopedSnapshots();
                            burned++;
                        }
                        // R151 M5/F-07 Board.cpp9404-9417: also GridItemDie every ladder in
                        // the 2*rowRange square centered at PixelToGrid impact (cx,cy), range1.
                        clearedLadders = KillLaddersInCobSquare(cx, cy, 1);
                    }
                    // R150 P48: DoImpact(nullptr) -> BlastMark in ground row slot + PopcornSplash z+1.
                    // R151 V5: BlastMark=ground layer targetRow renderOrder+2; PopcornSplash is
                    // on the projectile band renderOrder+1 (not generic row particle band).
                    ReportOwnerParticle(cobBig.OwnerHandle, "blastmark", cx, cy, RowBandZ.Ground(cobBig.TargetRow, 2));
                    ReportOwnerParticle(cobBig.OwnerHandle, "popcorn_splash", cx, cy, RowBandZ.Projectile(cobBig.TargetRow) + 1);
                    // R167 Projectile::DoImpact 813 PlayImpactSound(nullptr): COBBIG is not one of
                    // the type overrides (KERNEL/BUTTER/MELON/FIREBALL), so the generic FOLEY_SPLAT
                    // plays before the DoImpact particle/sound block's PlaySample(SOUND_DOOMSHROOM).
                    Audio.PlayCue("hit");
                    Audio.PlayCue("doomshroom");
                    RequestScreenShake(3, -4, 12);
                    if (CombatTrace.Enabled)
                        GD.Print($"LEVEL cob explosion id={cobBig.Id} center=({cx:F1},{cy:F1}) row={cobBig.TargetRow} hits={burned} laddersCleared={clearedLadders} flags={(int)cobBig.RangeFlags}");
                    _projectiles.RemoveAt(i);
                }
                continue;
            }
            // W5 P_33: MOTION_LOBBED has its own source update (UpdateLobMotion). Its collision
            // test needs the vertical zombie rect and may also hit the ground; it never uses
            // the straight/z-only collision path below.
            if (projectile is LobbedProjectile lob)
            {
                lob.AdvanceLobMotion();
                if (lob.CollisionAllowedThisTick)
                {
                    // W5 M6 Z_23 CATAPULT Basketball (zombie-team lobbed projectile). It never
                    // tests zombie bodies (its origin X+113 lies inside the Catapult). Projectile.cpp
                    // UpdateLobMotion 577-623: FindCollisionTargetPlant finds a same-row living plant
                    // by HORIZONTAL GetRectOverlap(projectileRect(mX,40), GetPlantRect)>8; it can hit
                    // while still descending (BASKETBALL minZ=60, never on the rising half). A plant
                    // hit subtracts 75, sets mEatenFlashCountdown=max(...,25), plays FOLEY_SPLAT and
                    // Die()s WITHOUT DoImpact: there is deliberately no particle/splat system.
                    if (lob.ProjectileId == "BASKETBALL")
                    {
                        if (Bridge is not ActorSceneBridge lobScene) continue;
                        var livePlants = new List<ActorInstance>();
                        foreach (var plantSnap in ProjectileSnapshots(combat))
                            if (plantSnap.IsPlant && lobScene.TryGetActorState(plantSnap.Handle) is { IsPlant: true } livePlant)
                                livePlants.Add(livePlant);
                        var plant = FindBasketballCollisionTargetPlant(livePlants, lob);
                        if (plant is not null)
                        {
                            var umbrella = UmbrellaComponent.FindUmbrellaPlant(livePlants,
                                PlantStackRules.CellColumn(plant), plant.Row);
                            if (umbrella is not null)
                            {
                                // 601-616: reflecting = FOLEY_SPLAT + top-layer UMBRELLA_REFLECT + Die.
                                // The original does not write a reverse velocity or a second flight.
                                // Triggered = no branch at all and the ball keeps flying this tick.
                                if (umbrella.State == UmbrellaComponent.StateReflecting)
                                {
                                    Audio.PlayCue("splat");
                                    ReportOwnerParticle(lob.OwnerHandle, "umbrella_reflect", lob.X + 20f, lob.Y + 20f,
                                        LevelLayerZ.TopParticle);
                                    if (CombatTrace.Enabled)
                                        GD.Print($"LEVEL umbrella reflect type=BASKETBALL x={lob.X:F1} umbrella={umbrella.Handle} state={umbrella.State}");
                                    _projectiles.RemoveAt(i);
                                }
                                else if (umbrella.State != UmbrellaComponent.StateTriggered)
                                {
                                    // v1.0.16 1051 Projectile.cpp:599: the Basketball umbrella
                                    // path is PlayFoley(FOLEY_UMBRELLA) only (no SOUND_BOING);
                                    // cue row = throw2.ogg, pitchRange2, shared board RNG.
                                    Audio.PlayCue("umbrella");
                                    umbrella.GetComponent<UmbrellaComponent>()?.TryTrigger(umbrella);
                                    lobScene.InvalidateTickScopedSnapshots();
                                    if (CombatTrace.Enabled)
                                        GD.Print($"LEVEL umbrella trigger type=BASKETBALL x={lob.X:F1} umbrella={umbrella.Handle}");
                                }
                                continue;
                            }
                            // 618-623: plant health -= damage; flash=max(old,25); FOLEY_SPLAT; Die().
                            plant.RefreshEatenFlash(25, Tick);
                            lobScene.InvalidateTickScopedSnapshots();
                            var healthBefore = plant.Health;
                            combat.ApplyDamageToActor((int)plant.Handle, lob.Damage, DamageKind.Normal,
                                lob.DamageFlagsOnHit(false));
                            Audio.PlayCue("splat");
                            if (CombatTrace.Enabled)
                                GD.Print($"LEVEL lob hit plant id={lob.Id} type=BASKETBALL damage={lob.Damage} hitX={lob.X:F1} plant={plant.Handle} healthBefore={healthBefore} healthAfter={plant.Health} flash={plant.EatenFlashCountdown}");
                            _projectiles.RemoveAt(i);
                            continue;
                        }
                        if (lob.HitGround)
                        {
                            // 634 DoImpact(nullptr): PlayImpactSound's generic FOLEY_SPLAT only.
                            // The DoImpact switch has no BASKETBALL case -> no particle system.
                            Audio.PlayCue("splat");
                            if (CombatTrace.Enabled)
                                GD.Print($"LEVEL lob ground id={lob.Id} type=BASKETBALL x={lob.X:F1} z={lob.Z:F1} row={lob.Row}");
                            _projectiles.RemoveAt(i);
                        }
                        continue;
                    }
                    ActorSnapshot? lobHit = null;
                    foreach (var candidate in ProjectileSnapshots(combat))
                    {
                        // R162 B09: Projectile::FindCollisionTarget 239 also accepts ZOMBIE_BOSS from any
                        // projectile row (aZombie->mZombieType == ZOMBIE_BOSS || aZombie->mRow == mRow);
                        // the same exemption the straight-projectile row gate already carries.
                        if (!candidate.IsZombie || !candidate.IsAlive || (!candidate.IsBoss && candidate.Row != lob.Row))
                            continue;
                        if (!candidate.EffectedByDamage(lob.RangeFlags))
                            continue;
                        if (!lob.OverlapsZombieLob(candidate.Row, candidate.X, candidate.Y, candidate.Altitude,
                                candidate.Body.Left, candidate.Body.Width, candidate.BodyTopOffset))
                            continue;
                        if (lobHit is { } previous && candidate.X >= previous.X)
                            continue;
                        lobHit = candidate;
                    }
                    if (lobHit is { } lobZombie)
                    {
                        var lobCues = new List<string>(3);
                        // R108 Projectile::PlayImpactSound 779-823: KERNEL→only kernel_splat;
                        // BUTTER→butter(+helmet), never generic splat; other lob types generic.
                        ArmorFoley.AppendProjectileImpactCues(lobCues, lobZombie.HelmetType, lob.ProjectileId);
                        foreach (var lobCue in lobCues) Audio.PlayCue(lobCue);
                        // W5 M9 MELON DoSplashDamage: direct80 + splash26 to row±1 rect-overlap>=0
                        // EffectedByDamage candidates (includes direct in the candidate scan);
                        // max80*7 cap formula; all use HITS_SHIELD_AND_BODY flags.
                        if (lob.Definition.Family == ProjectileFamily.Melon)
                        {
                            var melonTargets = new List<ActorSnapshot>();
                            foreach (var cand in ProjectileSnapshots(combat))
                                if (MelonSplashRules.IsHit(cand, lob)) melonTargets.Add(cand);
                            var others = 0;
                            foreach (var t in melonTargets) if (t.Handle != lobZombie.Handle) others++;
                            var splashDamage = MelonSplashRules.SplashForOthers(lob, others);
                            foreach (var t in melonTargets)
                            {
                                var dmg = t.Handle == lobZombie.Handle ? lob.Damage : splashDamage;
                                var damaged = combat.ApplyDamageToActor(t.Handle, dmg, DamageKind.Normal,
                                    lob.DamageFlagsOnHit(t.FireResistant));
                                // R146 P45 WINTERMELON: damage flags include DAMAGE_FREEZE in the
                                // source, so every target that actually takes this hit is chilled
                                // (direct80 and each splash26). Only first 0->positive plays frozen.
                                if (lob.Definition.ChillTicks > 0)
                                {
                                    var newlyChilled = combat.ApplyChillToActor(t.Handle, lob.Definition.ChillTicks,
                                        lob.Definition.ChillSpeedFactor);
                                    if (newlyChilled && !string.IsNullOrWhiteSpace(lob.Definition.ChillCue))
                                        Audio.PlayCue(lob.Definition.ChillCue);
                                }
                                if (CombatTrace.Enabled)
                                    GD.Print($"LEVEL melon splash target={t.Handle} damage={dmg} splash={t.Handle != lobZombie.Handle} row={t.Row} x={t.X:F1}");
                            }
                        }
                        else
                        {
                            combat.ApplyDamageToActor(lobZombie.Handle, lob.Damage, DamageKind.Normal,
                                lob.DamageFlagsOnHit(lobZombie.FireResistant));
                        }
                        // W5 M3 Projectile.cpp 897-906: BUTTER impact -> ApplyButter (400 ticks,
                        // immobilize) after damage; splat at lastX-20,lastY+63 below.
                        if (lob.ProjectileId == "BUTTER") combat.ApplyButterToActor(lobZombie.Handle);
                        // Projectile::DoImpact 892-896: CabbageSplat from the previous position
                        // (lastX-38,lastY+23); zombie branch attaches it with the generic
                        // AddAttachedParticle offset (52, clamp20..100) and no LOBBED x-shift.
                        SpawnProjectileHitParticles(lob, lob.X, lobZombie);
                        if (CombatTrace.Enabled)
                            GD.Print($"LEVEL lob hit id={lob.Id} type={lob.ProjectileId} damage={lob.Damage} " +
                                     $"flags={lob.DamageFlagsOnHit(lobZombie.FireResistant)} hitX={lob.CollisionX} hitY={lob.CollisionY} " +
                                     $"zX={lobZombie.X:F1} zHelmet={lobZombie.HelmetHealth} zHealth={lobZombie.Health} row={lob.Row}");
                        _projectiles.RemoveAt(i);
                        continue;
                    }
                    if (lob.HitGround)
                    {
                        // DoImpact(nullptr) still plays PlayImpactSound(nullptr) (R108: KERNEL
                        // kernel_splat / BUTTER butter / other lob types generic splat) and
                        // spawns PARTICLE_CABBAGE_SPLAT at (lastX-38,lastY+23).
                        var groundCues = new List<string>(2);
                        ArmorFoley.AppendProjectileImpactCues(groundCues, 0, lob.ProjectileId);
                        foreach (var groundCue in groundCues) Audio.PlayCue(groundCue);
                        SpawnProjectileHitParticles(lob, lob.X);
                        if (lob.Definition.Family == ProjectileFamily.Melon)
                        {
                            // DoImpact(nullptr): IsSplashDamage(MELON) is true, DoSplashDamage(nullptr)
                            // splashes every hit candidate with splash damage (no direct80).
                            var melonTargets = new List<ActorSnapshot>();
                            foreach (var cand in ProjectileSnapshots(combat))
                                if (MelonSplashRules.IsHit(cand, lob)) melonTargets.Add(cand);
                            var splashDamage = MelonSplashRules.SplashForOthers(lob, melonTargets.Count);
                            foreach (var t in melonTargets)
                            {
                                var damaged = combat.ApplyDamageToActor(t.Handle, splashDamage, DamageKind.Normal,
                                    lob.DamageFlagsOnHit(t.FireResistant));
                                if (lob.Definition.ChillTicks > 0)
                                {
                                    var newlyChilled = combat.ApplyChillToActor(t.Handle, lob.Definition.ChillTicks,
                                        lob.Definition.ChillSpeedFactor);
                                    if (newlyChilled && !string.IsNullOrWhiteSpace(lob.Definition.ChillCue))
                                        Audio.PlayCue(lob.Definition.ChillCue);
                                }
                                if (CombatTrace.Enabled)
                                    GD.Print($"LEVEL melon ground splash target={t.Handle} damage={splashDamage} row={t.Row} x={t.X:F1}");
                            }
                        }
                        if (CombatTrace.Enabled)
                            GD.Print($"LEVEL lob ground id={lob.Id} type={lob.ProjectileId} x={lob.X:F1} z={lob.Z:F1} row={lob.Row}");
                        _projectiles.RemoveAt(i);
                        continue;
                    }
                }
                continue;
            }
            if (projectile is HomingSpikeProjectile homingSteer)
            {
                // R147 P44 steering uses only the locked handle while it is alive and damage-
                // eligible (range flags 11). Target centre = zombieRect centre.
                // v1.0.29 Extra Balance: with CattailHomingRetarget ON, an invalid locked
                // target reuses the same CattailTargetingRules.Select as a fresh shot every
                // tick (owner Cattail centre anchor, projectile position fallback); with no
                // candidate the shot keeps its velocity and retries next tick. OFF retains the
                // original ClearTarget freeze/no-retarget behavior.
                var targetValid = false;
                foreach (var locked in ProjectileSnapshots(combat))
                {
                    if (locked.Handle != homingSteer.TargetHandle)
                        continue;
                    if (locked.IsZombie && locked.IsAlive && locked.EffectedByDamage(projectile.RangeFlags))
                    {
                        var center = CattailTargetingRules.TargetCenter(locked);
                        homingSteer.SetTargetCenter(center.X, center.Y);
                        targetValid = true;
                    }
                    break;
                }
                if (!targetValid)
                {
                    homingSteer.ClearTarget();
                    if (ExtraBalanceOptions.CattailHomingRetarget)
                    {
                        var oldHandle = homingSteer.TargetHandle;
                        var anchorX = projectile.X;
                        var anchorY = projectile.Y;
                        if (projectile.OwnerHandle != 0 && Bridge is ActorSceneBridge ownerBridge &&
                            ownerBridge.TryGetActorState((int)projectile.OwnerHandle) is { IsPlant: true, IsAlive: true } owner)
                        {
                            anchorX = owner.X + CattailTargetingRules.PlantCenterOffset;
                            anchorY = owner.Y + CattailTargetingRules.PlantCenterOffset;
                        }
                        if (CattailTargetingRules.Select(ProjectileSnapshots(combat), anchorX, anchorY,
                                projectile.RangeFlags) is { } newTarget)
                        {
                            var center = CattailTargetingRules.TargetCenter(newTarget);
                            homingSteer.Retarget(newTarget.Handle, center.X, center.Y);
                            targetValid = true;
                            if (CombatTrace.Enabled)
                                GD.Print($"LEVEL cattail homing retarget id={projectile.Id} old={oldHandle} " +
                                         $"new={newTarget.Handle} anchor=({anchorX:F1},{anchorY:F1}) " +
                                         $"center=({center.X:F1},{center.Y:F1})");
                        }
                    }
                }
            }
            projectile.AdvanceMotion();
            // r118: Pre-check against the real-view window (4:3 = original 0..800; 16:9 = the
            // visible world span + 50px right margin) so a projectile is not culled inside the
            // wider view. Age/Puff and every hit/fire-impact removal path below are unchanged.
            if (projectile.ExpiredAfterMotion(ProjectileWindow))
            {
                DetachProjectileTrail(projectile.Id);
                _projectiles.RemoveAt(i);
                continue;
            }
            // v1.0.21 ZOMBIE_PEA (ProjectileDefinition.AttacksPlants): Projectile::CheckForCollision
            // 311-325 tests FindCollisionTargetPlant instead of zombie bodies. Same-row live plants
            // (low plants excluded), horizontal GetRectOverlap > 8, then the eating-order top plant
            // of that cell; health -= 20, eaten flash 25, FOLEY_SPLAT, PARTICLE_PEA_SPLAT at
            // (mPosX-3, mPosY+17) renderOrder+1, Die. CheckForHighGround still runs afterwards.
            if (projectile.Definition.AttacksPlants)
            {
                if (TryHitPlantWithZombiePea(combat, projectile))
                {
                    DetachProjectileTrail(projectile.Id);
                    _projectiles.RemoveAt(i);
                    continue;
                }
                if (ProjectileCheckForHighGround(combat, projectile))
                {
                    _projectiles.RemoveAt(i);
                    continue;
                }
                projectile.AfterSurvivingTick(Plan.Terrain);
                continue;
            }
            // r116 3-3 Projectile.cpp:301 CheckForCollision early-out: a pea whose shadow is
            // more than 90 px below its flight Y skips the zombie collision test this tick
            // (Threepeater off-row peas). The shadow slope hand-off still runs after the tick.
            if (projectile.SuppressHitTest)
            {
                if (ProjectileCheckForHighGround(combat, projectile))
                {
                    _projectiles.RemoveAt(i);
                    continue;
                }
                projectile.AfterSurvivingTick(Plan.Terrain);
                continue;
            }

            // r116 3-8 Projectile::FindCollisionTarget 228-229: a straight PEA/SNOW_PEA about to
            // enter a live Torchwood's attack zone skips zombie collision this tick, so it reaches
            // the Torchwood and converts (the source "torchwood clip" trick).
            if (PeaAboutToHitTorchwood(combat, projectile))
            {
                if (ProjectileCheckForHighGround(combat, projectile))
                {
                    _projectiles.RemoveAt(i);
                    continue;
                }
                projectile.AfterSurvivingTick(Plan.Terrain);
                continue;
            }

            ActorSnapshot? hit = null;
            var homingHit = projectile as HomingSpikeProjectile;
            // v1.0.29: only straight Cactus Spike + ExtraBalanceOptions.CactusPiercing uses
            // the widened Ground|Flying eligibility and per-projectile already-hit set.
            var piercingSpike = CactusPiercingRules.IsActive(projectile) ? (SpikeProjectile)projectile : null;
            var collisionFlags = piercingSpike is null
                ? projectile.RangeFlags
                : CactusPiercingRules.EffectiveHitFlags(projectile.RangeFlags);
            foreach (var snapshot in ProjectileSnapshots(combat))
            {
                // R147 P44 MOTION_HOMING only collides with its locked handle (all rows allowed).
                // R162 B: Projectile::FindCollisionTarget 239 accepts ZOMBIE_BOSS from any
                // projectile row (aZombie->mZombieType == ZOMBIE_BOSS || mRow == mRow).
                if (!snapshot.IsZombie || !snapshot.IsAlive ||
                    (homingHit is null && !snapshot.IsBoss && snapshot.Row != projectile.Row))
                    continue;
                if (homingHit is not null &&
                    (!homingHit.HasTarget || snapshot.Handle != homingHit.TargetHandle))
                    continue;
                if (piercingSpike is not null && piercingSpike.HasPiercingHit(snapshot.Handle))
                    continue;
                // r60 Zombie::EffectedByDamage(mDamageRangeFlags): Ground flags cannot reach a
                // mid-vault zombie; mind-controlled zombies only for OnlyMindControlled sources.
                if (!snapshot.EffectedByDamage(collisionFlags))
                    continue;
                // Projectile::FindCollisionTarget 246-249: a STAR younger than 25 ticks with
                // mVelX >= 0 skips Digger targets (all of left-moving vx<0 is exempt).
                if (projectile is StarProjectile starShot && snapshot.StarEarlyDiggerSkip &&
                    StarTargetRules.SkipsEarlyDigger(starShot.AgeTicks, starShot.VelocityX))
                    continue;
                // GetProjectileRect() vs GetZombieRect(): the subclass owns the collision rect
                // (pea family extends 15 px left; Puff is a plain 40x40 rect, no left extend).
                // Touch (overlap == 0) counts, as in the original >= 0 test.
                if (homingHit is not null)
                {
                    // Projectile.cpp 280-292: strict vertical containment in target zombie rect
                    // + inclusive horizontal GetRectOverlap; never tests any other zombie.
                    if (!homingHit.OverlapsLockedTarget(snapshot.X, snapshot.Y, snapshot.Altitude,
                            snapshot.BodyTopOffset, snapshot.Body, snapshot.BodyHeight))
                        continue;
                }
                else if (!projectile.OverlapsZombieBody(snapshot.X, snapshot.Body))
                    continue;
                if (hit is { } previous && snapshot.X >= previous.X)
                    continue;
                hit = snapshot;
            }
            if (hit is { } zombie)
            {
                // r116 3-8 PROJECTILE_FIREBALL (FIRE_PEA): source DoImpact 825-940: FOLEY_IGNITE,
                // RemoveColdEffects on the direct target, DoSplashDamage (40 direct / 13 splash
                // same-row X..X+100 with the 40 cap, HITS_SHIELD_AND_BODY flags), small
                // REANIM_JALAPENO_FIRE effect and no splat particle; the projectile then dies.
                if (projectile is FirePeaProjectile firePea)
                {
                    ApplyFireballImpact(combat, firePea, zombie);
                    // Projectile::UpdateNormalMotion calls CheckForCollision() and then
                    // CheckForHighGround() (Projectile.cpp 737-738): if the slope threshold
                    // also fires on the hit tick, DoImpact(nullptr) runs once more.
                    if (projectile.CheckForHighGround(Plan.Terrain))
                        ApplyFireballImpact(combat, firePea, null);
                    DetachProjectileTrail(projectile.Id);
                    _projectiles.RemoveAt(i);
                    continue;
                }
                var piercingThird = false;
                if (piercingSpike is not null)
                {
                    piercingSpike.RecordPiercingHit(zombie.Handle);
                    piercingThird = CactusPiercingRules.IsThirdHit(piercingSpike.PiercingHitCount);
                    if (CombatTrace.Enabled)
                        GD.Print($"LEVEL cactus piercing hit id={projectile.Id} target={zombie.Handle} " +
                                 $"hitNo={piercingSpike.PiercingHitCount} third={piercingThird} damage={projectile.Damage}");
                }
                // Projectile::DoImpact 0x46e000 calls Projectile::PlayImpactSound 0x46dd30
                // BEFORE TakeDamage 0x5317c0. The helmet class sampled here is therefore the
                // pre-hit mHelmType: PAIL → FOLEY_SHIELD_HIT only; CONE/FOOTBALL/DIGGER →
                // FOLEY_PLASTIC_HIT then FOLEY_SPLAT; otherwise FOLEY_SPLAT. The hit that
                // breaks the armor still plays the armor cue; the next hit sees the cleared
                // HelmetType and plays the ordinary body splat. TakeShieldDamage adds its
                // own FOLEY_SHIELD_HIT for DOOR/LADDER inside ApplyDamageToActor below.
                // r45: always request the cues; silent replay still consumes the
                // FOLEY_SPLAT / FOLEY_PLASTIC_HIT / FOLEY_SHIELD_HIT pitch+guard+variant
                // draws on the shared board RNG (players are muted by the bridge).
                {
                    var impactCues = new List<string>(3);
                    // R108: same source projectile-type foley override for straight projectiles;
                    // PEA/SNOW/PUFF keep generic armor routing.
                    ArmorFoley.AppendProjectileImpactCues(impactCues, zombie.HelmetType, projectile.ProjectileId);
                    foreach (var impactCue in impactCues)
                        Audio.PlayCue(impactCue);
                }
                // Generic projectile chill (definition chillTicks=1000, x0.4).
                // R162 B: Projectile::DoImpact 840-841 passes DAMAGE_FREEZE into Zombie::TakeDamage
                // 7977-8004. TakeShieldDamage 7607-7670 has no freeze arm, and TakeHelmDamage
                // 7735-7737 / TakeBodyDamage 7835-7837 are only reached when damage remains after
                // the shield. A SNOW_PEA hit fully absorbed by an active ScreenDoor / Newspaper /
                // Ladder shield must therefore not chill; a breaking hit with leftover damage
                // (or BypassShield / HitsShieldAndBody) still does. Helmets always chill on a hit.
                // Zombie::ApplyChill 0x530950 plays FOLEY_FROZEN only on 0 → positive.
                var hitFlags = projectile.DamageFlagsOnHit(zombie.FireResistant);
                var shieldAbsorbsWholeHit = zombie.ShieldHealth > 0 &&
                    zombie.ShieldHealth >= projectile.Damage &&
                    !hitFlags.HasFlag(DamageFlags.BypassShield) &&
                    !hitFlags.HasFlag(DamageFlags.HitsShieldAndBody);
                if (projectile.ChillTicks > 0 && !shieldAbsorbsWholeHit)
                {
                    var newlyChilled = combat.ApplyChillToActor(zombie.Handle, projectile.ChillTicks,
                        projectile.ChillSpeedFactor);
                    if (newlyChilled && !string.IsNullOrWhiteSpace(projectile.ChillCue))
                        Audio.PlayCue(projectile.ChillCue);
                }
                combat.ApplyDamageToActor(zombie.Handle, projectile.Damage, DamageKind.Normal, hitFlags);
                SpawnProjectileHitParticles(projectile, projectile.X, zombie);
                if (piercingSpike is not null)
                {
                    if (!piercingThird)
                    {
                        // Extra Balance: first two distinct targets damage but do not consume
                        // the shot and do not spawn a splat. The hit tick itself never kills on
                        // high-ground (that check only followed the original lethal collision);
                        // later surviving ticks still run the normal high-ground/expiry path.
                        projectile.AfterSurvivingTick(Plan.Terrain);
                        continue;
                    }
                    SpawnCactusPiercingThirdHitParticles(projectile, zombie);
                    if (projectile.CheckForHighGround(Plan.Terrain))
                        ApplyProjectileGroundImpact(combat, projectile);
                    DetachProjectileTrail(projectile.Id);
                    _projectiles.RemoveAt(i);
                    continue;
                }
                // Same source order as above: CheckForHighGround still runs after CheckForCollision.
                if (projectile.CheckForHighGround(Plan.Terrain))
                    ApplyProjectileGroundImpact(combat, projectile);
                DetachProjectileTrail(projectile.Id);
                _projectiles.RemoveAt(i);
                continue;
            }
            // Projectile::UpdateNormalMotion 738: CheckForHighGround() runs after
            // CheckForCollision() on every surviving normal-motion tick. Its shadow-delta arm is
            // the source's roof-slope block: the shot keeps its launch mPosY while mShadowY has
            // followed the rising roof, and DoImpact(nullptr) fires when the delta is too small.
            // The second arm is CantHitHighGround() on a GRIDSQUARE_HIGH_GROUND cell.
            if (ProjectileCheckForHighGround(combat, projectile))
            {
                _projectiles.RemoveAt(i);
                continue;
            }
            // Projectile::UpdateMotion: mShadowY follows the row slope change, never mPosY.
            // Runs after CheckForHighGround, so the threshold reads the pre-slope-hand-off delta.
            projectile.AfterSurvivingTick(Plan.Terrain);
        }
        AdvanceProjectileTrails();
    }

    /// <summary>
    /// Projectile::CheckForHighGround (Projectile.cpp 353-390), source order: shadow-delta
    /// ground threshold (PEA/SNOWPEA/FIREBALL/SPIKE/COBBIG &lt; 28, STAR &lt; 23, PUFF &lt; 0),
    /// then the high-ground grid arm for CantHitHighGround(). A true result is DoImpact(nullptr):
    /// impact cues + world splat, or for FIREBALL the ignite cue + capped same-row splash + the
    /// small pop reanimation (no splat). Detaches the trail so the caller removes the projectile.
    /// </summary>
    // v1.0.21 Projectile.cpp 170-187 (FindCollisionTargetPlant for PROJECTILE_ZOMBIE_PEA) and
    // 311-325 (collision). Zombie peas cannot hit Puff-shroom, Sun-shroom, Potato Mine, Spikeweed,
    // Spikerock or Lily Pad; after the first overlapping plant they hit the TOPPLANT_EATING_ORDER
    // plant of that plant's column (pumpkin shell, then normal, then under plant).
    private static readonly HashSet<string> ZombiePeaIgnoredPlantIds = new(StringComparer.OrdinalIgnoreCase)
    {
        "PUFF_SHROOM", "SUN_SHROOM", "POTATO_MINE", "SPIKEWEED", "SPIKEROCK", "LILY_PAD",
    };

    private bool TryHitPlantWithZombiePea(IActorCombatBridge combat, BattleProjectile projectile)
    {
        if (Bridge is not ActorSceneBridge scene)
            return false;
        var plants = scene.PlantInstances;
        ActorInstance? firstHit = null;
        for (var i = 0; i < plants.Count; i++)
        {
            var plant = plants[i];
            if (plant is null || !plant.IsPlant || !plant.IsAlive || plant.RemoveRequested)
                continue;
            if (plant.Row != projectile.Row)
                continue;
            var seedId = !string.IsNullOrEmpty(plant.ImitaterTargetId)
                ? plant.ImitaterTargetId : plant.Definition.LegacyId;
            if (ZombiePeaIgnoredPlantIds.Contains(seedId))
                continue;
            var (rectLeft, rectWidth) = PlantStackRules.RectSpan(plant.Definition);
            var plantLeft = plant.X + rectLeft;
            var plantRight = plantLeft + rectWidth;
            var projectileLeft = projectile.X - 15f;
            var projectileRight = projectile.X + 40f;
            var overlap = MathF.Min(projectileRight, plantRight) - MathF.Max(projectileLeft, plantLeft);
            if (overlap > 8f)
            {
                firstHit = plant;
                break;
            }
        }
        if (firstHit is null)
            return false;
        var column = PlantStackRules.CellColumn(firstHit);
        var top = PlantStackRules.GetTopPlantAt(plants, column, firstHit.Row, PlantPriority.EatingOrder) ?? firstHit;
        if (top is null || !top.IsPlant || !top.IsAlive)
            return false;
        top.RefreshEatenFlash(25, Tick);
        scene.InvalidateTickScopedSnapshots();
        var healthBefore = top.Health;
        // No umbrella check in the source ZOMBIE_PEA branch: direct health subtraction.
        combat.ApplyDamageToActor((int)top.Handle, projectile.Damage, DamageKind.Normal);
        Audio.PlayCue("hit"); // FOLEY_SPLAT
        _projectileParticles.Spawn(ProjectileSplatKind.Pea, projectile.X - 3f, projectile.Y + 17f, projectile.Row);
        if (CombatTrace.Enabled)
            GD.Print($"LEVEL zombie pea hit plant id={projectile.Id} type={projectile.ProjectileId} damage={projectile.Damage} " +
                     $"hitX={projectile.X:F1} plant={top.Handle} column={column} healthBefore={healthBefore} healthAfter={top.Health} flash={top.EatenFlashCountdown}");
        return true;
    }

    /// <summary>
    /// v1.0.29 Extra Balance Cactus piercing third-hit splat. Original PROJECTILE_SPIKE
    /// has SplatKind None (no source splat), but the user-facing balance effect requires a
    /// visible hit/splash particle after the third distinct target. Reuse the existing
    /// original PeaSplat system at the third zombie hit, attached like a normal pea impact;
    /// the first two hits deliberately call only the no-op SPIKE SplatKind path.
    /// </summary>
    private void SpawnCactusPiercingThirdHitParticles(BattleProjectile projectile, ActorSnapshot zombie)
    {
        const ProjectileSplatKind kind = ProjectileSplatKind.Pea;
        var poolWalking = false;
        if (Bridge is ActorSceneBridge sceneBridge && sceneBridge.TryGetActorState(zombie.Handle) is { } zstate)
            poolWalking = zstate.SnorkelPhase == SnorkelPhase.WalkingInPool ||
                          zstate.DolphinPhase == DolphinRiderPhase.WalkingInPool;
        var (splatX, splatY) = ProjectileHitParticles.ZombieAttachedPosition(
            kind, projectile.X, projectile.Y, zombie.X, zombie.Y,
            lobbed: false, backwards: false, poolWalking: poolWalking);
        _projectileParticles.Spawn(kind, splatX, splatY, projectile.Row, zombie.Handle, zombie.X, zombie.Y);
        ProjectileHitCount++;
        LastProjectileHit = new ProjectileHitRecord(projectile.Id, projectile.ProjectileId, projectile.X,
            zombie.X, splatX, splatY, projectile.Row);
        if (CombatTrace.Enabled)
            GD.Print($"LEVEL cactus piercing third-hit splat id={projectile.Id} zX={zombie.X:F1} " +
                     $"splat=({splatX:F1},{splatY:F1}) row={projectile.Row}");
    }

    private bool ProjectileCheckForHighGround(IActorCombatBridge combat, BattleProjectile projectile)
    {
        if (!projectile.CheckForHighGround(Plan.Terrain))
            return false;
        ApplyProjectileGroundImpact(combat, projectile);
        DetachProjectileTrail(projectile.Id);
        return true;
    }

    private void ApplyProjectileGroundImpact(IActorCombatBridge combat, BattleProjectile projectile)
    {
        if (projectile is FirePeaProjectile fireball)
        {
            ApplyFireballImpact(combat, fireball, null);
            return;
        }
        var cues = new List<string>(2);
        ArmorFoley.AppendProjectileImpactCues(cues, 0, projectile.ProjectileId);
        foreach (var cue in cues) Audio.PlayCue(cue);
        SpawnProjectileHitParticles(projectile, projectile.X);
    }
}
