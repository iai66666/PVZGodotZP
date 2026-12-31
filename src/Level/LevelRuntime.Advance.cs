using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.Simulation;

namespace PVZGodotZP.Level;

public sealed partial class LevelRuntime
{
    // r128: cache the clock callback so Advance does not allocate a closure (64 B, measured)
    // on every rendered frame. The delegate only captures this runtime and Step is stable.
    private Action<int>? _stepCallback;

    public void Advance(double deltaSeconds)
    {
        // R102: in Chooser the ONE SimClock continues to drive preview-only CutScene ticks
        // (Step→StepChooserPreviewActors). It must NOT freeze here while a second chooser
        // UI accumulator also drives the same previews on the handoff frame.
        var ticks = _clock.Advance(deltaSeconds, _stepCallback ??= _ => Step());
        // r111: report the real fixed-step ticks produced by production advancement. The
        // persistent stats overlay uses this instead of estimating TPS from wall-clock time.
        if (ticks > 0)
            SimulationTicksAdvanced?.Invoke(ticks);
    }

    /// <summary>R101: chooser-phase 100Hz preview clock only. Source Board::Update still runs
    /// UpdateGameObjects for off-board Zombies while mSeedChoosing; here we tick ONLY the
    /// preview actors' CutScene clock (not Tick++, wave/countdown, plant/zombie AI,
    /// Bridge.Tick or any gameplay). Must be called once per 100Hz chooser tick.
    /// v1.0.13: after stepping the state, also run the same per-tick visual pass that
    /// Bridge.Tick -> Actor.Tick(host) performs for intro/board actors. The chooser skips
    /// Bridge.Tick, so Bungee's time-seeked ReanimPlayer and ActorSprite.SetAltitude stayed
    /// frozen at their spawn values even though StateTimer/Altitude/BungeeAnimProgress were
    /// already advancing every tick.</summary>
    public void StepChooserPreviewActors()
    {
        if (Phase != LevelPhase.Chooser || Bridge is not ActorSceneBridge scene)
            return;
        foreach (var handle in _previewHandles)
        {
            var actor = scene.TryGetActorState(handle.Id);
            if (actor is not null && actor.IsPreview)
            {
                ActorSimulation.StepPreviewClock(actor);
                scene.ApplyPreviewVisualState(handle.Id);
            }
        }
    }

    /// <summary>固定 tick 推进（自测/截帧时用，不依赖真实时间）。</summary>
    public void Step()
    {
        // v1.1.5 V115-02/04: 1051 Board.cpp 5917 mEffectCounter++ on every non-paused tick
        // regardless of scene. Step() is the non-paused 100 Hz entry (the pause menu uses
        // AdvancePaused), so incrementing here covers Intro/Chooser/LawnLay/Ready/Battle,
        // Award (Won) and ZombiesWon/GameOver (Lost) while paused ticks stay frozen.
        // 1051 mTimeStopCounter is never assigned (only initialised 0 at Board.cpp:102), so no
        // time-stop freeze exists in the original to mirror.
        _effectCounter++;
        if (Phase == LevelPhase.Lost)
        {
            // SCENE_ZOMBIES_WON / GameOver still runs EffectSystem::Update and
            // Challenge::Update -> UpdateStormyNight/UpdateRain while gameplay is frozen
            // (Board.cpp 5878/5917/5933; Challenge.cpp 2140-2155 before the scene check).
            AdvanceRainEffects();
            if (IsStormyNight || RainingSeedsActive)
            {
                UpdateStormyNightTick(paused: false);
                UpdateRainTick();
            }
            return;
        }
        // v1.1.0 G02: 1051 Board::Update 5879 runs mAdvice->Update() in every scene that the
        // board updates (SCENE_LEVEL_INTRO before the chooser, the seed chooser itself,
        // SCENE_PLAYING, SCENE_AWARD), and only mPaused skips it (5858-5864). The chooser
        // does not pause the board (CutScene::StartSeedChooser only sets mSeedChoosing and
        // widget focus), so MessageWidget::Update 174-192 keeps decrementing mDuration once
        // per 100 Hz tick while the player picks seeds. Tick before every phase early-return
        // so a HINT_FAST/BIG_MIDDLE/SLOT_MACHINE/HINT_TALL etc. label expires at its source time
        // (500/1500/750 ticks) instead of freezing on the chooser. mPaused never reaches
        // Step() (LevelScene calls AdvancePaused); the 10000-tick STAY style never decrements
        // in MessageWidget::Update (mDuration < 10000) and stays gated by BoardAdviceSticky.
        TickBoardAdvice();
        // v1.1.0 V110-81: 1051 Board::Update 5886-5889 decrements mOutOfMoneyCounter once per
        // 100 Hz update after mAdvice->Update 5879 / UpdateTutorial 5880. Board::Update skips it
        // only when mPaused (5858-5864 early return); Step() is never called while paused, and
        // this sits beside TickBoardAdvice so Intro/Chooser/LawnLay/ReadySetPlant/Battle/Award
        // all tick it exactly like the source (SCENE_LEVEL_INTRO chooser included).
        _outOfMoneyCounter = DecrementOutOfMoneyCounter(_outOfMoneyCounter);
        // v1.1.0 G06: 1051 Board::Update -> UpdateGame -> UpdateGameObjects runs in every
        // non-paused scene. Projectile::Update 930-936 increments mProjectileAge before its
        // non-SCENE_PLAYING early return; LawnMower::Update 161-171 runs MOWER_SQUISHED before
        // its scene gate. Tick both here for all non-Battle phases (Battle runs them in
        // UpdateProjectiles / AdvanceMowerCombat; SCENE_ZOMBIES_WON house entry in its block).
        // No projectile motion/collision and no other mower state work is added.
        if (Phase != LevelPhase.Battle)
        {
            AdvanceSquishedMowers();
            AdvanceProjectileAgesNonBattle();
        }
        if (Phase == LevelPhase.Chooser)
        {
            // R102 W5M2-R12-MECH-01/DATA-01: one preview tick per logical SimClock tick,
            // including the handoff frame's steps after Phase switches Intro→Chooser.
            // No Tick++, TimelineTick, wave, Bridge.Tick, AI or other gameplay.
            // v1.1.0 G03: 1051 still runs the Board::Update outer presentation work while
            // CutScene::mSeedChoosing holds SCENE_LEVEL_INTRO at 4250:
            //   - mApp->mEffectSystem->Update() (Board.cpp 5878): live reanim/particle
            //     timelines continue behind the chooser (rain splashes/circles, pool
            //     sparkle, leftover planting/impact/splash/grave-rise/zen-pickup systems);
            //   - Board::Update 5918-5927: mPoolEffect->mPoolCounter++ (pool water phase,
            //     suppressed for IsSurvivalRepick) and the perpetual PARTICLE_POOL_SPARKLY;
            //   - mChallenge->Update() (Board.cpp 5933 -> Challenge.cpp 2137-2158):
            //     UpdateStormyNight() always, UpdateRain() for stormy/raining-seeds, then
            //     the source returns because the scene is not SCENE_PLAYING.
            // None of this touches sun/coins/projectiles/cooldowns/waves or actor AI.
            AdvanceRainEffects();
            AdvanceNonBattleEffectSystems();
            if (BoardGeometry.HasPool(Plan.Terrain) && _boardIceTrapCounter == 0 && !_survivalRepickCutscene)
                PoolEffectCounter++;
            AdvancePoolSparkly();
            StepChooserPreviewActors();
            if (IsStormyNight || RainingSeedsActive)
            {
                UpdateStormyNightTick(paused: false);
                UpdateRainTick();
            }
            return;
        }
        if (Phase == LevelPhase.Won)
        {
            // AwardScreen::Draw fades in over its mFadeInCounter (180 ticks).
            ResetScreenEffects(); // r114: no board shake/flash over the AwardScreen
            AwardScreenTicks++;
            // v1.1.0 G05: 1051 SCENE_AWARD keeps updating the Board widget underneath the
            // AwardScreen: Board::Update still calls mEffectSystem->Update (5878), the pool
            // water counter/sparkly (5918-5927), and Challenge::Update -> UpdateStormyNight /
            // UpdateRain (5933 -> Challenge.cpp 2139-2158). UpdateGame returns after
            // UpdateGameObjects because the scene is not SCENE_PLAYING, so sun/wave/AI stay
            // frozen. Advance the same presentation-only timelines during the award fade-in.
            AdvanceRainEffects();
            AdvanceNonBattleEffectSystems();
            if (BoardGeometry.HasPool(Plan.Terrain) && _boardIceTrapCounter == 0 && !_survivalRepickCutscene)
                PoolEffectCounter++;
            AdvancePoolSparkly();
            if (IsStormyNight || RainingSeedsActive)
            {
                UpdateStormyNightTick(paused: false);
                UpdateRainTick();
            }
            // v1.1.0 G05 (lead ruling): 1051 Coin::Update 718-722 explicitly allows
            // SCENE_PLAYING and SCENE_AWARD; during the AwardScreen the board's remaining
            // coins keep falling, reaching their bank target and crediting the wallet
            // (ScoreCoin persists to the profile). Call the same coin update while Phase.Won.
            // Suns/waves/AI stay stopped because UpdateGame never reaches its PLAYING-only
            // block (Board.cpp 5797-5798); Coin::Update itself has no PLAYING-only work.
            UpdateCoins();
            // v1.1.0 G07: 1051 Board::Update 5880 calls UpdateTutorial in every scene
            // (SCENE_AWARD included). The port's tutorial state machine starts on the first
            // Battle tick (Board::UpdateGame 5822-5834 / _tutorialStarted), so only its
            // post-start timer/advice branch continues here; nothing is started in Won.
            TutorialTick();
            return;
        }
        Tick++;
        if (_intro10Diorama)
        {
            // R154 B: real bridge actor tick + real projectile collision/damage/effect systems.
            if (BoardGeometry.HasPool(Plan.Terrain) && _boardIceTrapCounter == 0) PoolEffectCounter++;
            Bridge.Tick(Tick);
            (Bridge as ActorSceneBridge)?.RefreshHighGroundStates(Plan.Terrain);
            StepIntro10Diorama();
            return;
        }
        // EffectSystem::Update (Board.cpp:5760) advances live rain splash/circle reanims before
        // this tick's Challenge::Update spawns new ones; newly spawned effects first advance
        // next tick. Runs for every non-paused simulated phase.
        AdvanceRainEffects();
        // v1.1.0 G03: EffectSystem::Update also advances the non-rain effect timelines in
        // every non-paused SCENE_LEVEL_INTRO phase (Intro/LawnLay/ReadySetPlant). UpdateBattle
        // already advances them in Battle; the chooser branch above does it for Chooser.
        if (Phase != LevelPhase.Battle)
            AdvanceNonBattleEffectSystems();
        // r116: Board::Update mPoolEffect->mPoolCounter++ for pool stages (visual water phase).
        // r118: Board::Update 5800 only advances it while mIceTrapCounter == 0 (the Ice-shroom
        // pool freeze stops the water mesh/caustic animation for the 300-tick board countdown).
        // v1.1.0: 1051 Board::Update 5918 also excludes CutScene::IsSurvivalRepick() (survival
        // mode, survival stage > 0, still in SCENE_LEVEL_INTRO) — the repick intro/chooser
        // keeps the pool water frozen until the stage's SCENE_PLAYING begins.
        if (BoardGeometry.HasPool(Plan.Terrain) && _boardIceTrapCounter == 0 && !_survivalRepickCutscene)
            PoolEffectCounter++;
        // r118: Board::Update creates the perpetual PARTICLE_POOL_SPARKLY whenever its id is NULL
        // (and UpdateGameObjects steps the effect system in every scene before SCENE_PLAYING).
        AdvancePoolSparkly();
        if (_houseEntryActive)
        {
            // CutScene::UpdateZombiesWon: the board/actor bridge is frozen; only the
            // 11000 ms loss cutscene advances (pan / chomp / scream / reanim / shake).
            ResetScreenEffects(); // r114: board shake/flash never freezes over the loss cutscene
            // 1051 SCENE_ZOMBIES_WON still runs UpdateGameObjects: Projectile::Update's
            // pre-gate mProjectileAge++ and LawnMower::Update's MOWER_SQUISHED branch.
            AdvanceSquishedMowers();
            AdvanceProjectileAgesNonBattle();
            // Board::Update -> Challenge::Update still runs in SCENE_ZOMBIES_WON: stormy
            // counter==0 selects FLASH_3 (100..200) instead of the playing branch.
            UpdateStormyNightTick(paused: false);
            UpdateRainTick();
            UpdateHouseEntry();
            // r141: SCENE_ZOMBIES_WON still calls Board::UpdateGame's fog offset block (non-intro
            // branch, before its early return) and Board::UpdateFog; only countdown-- is skipped.
            UpdateFogOffsetStep(isIntro: false);
            UpdateFogGridStep();
            return;
        }
        // r114: same placement as original Board::Update (mShakeCounter block before UpdateGame):
        // a request raised later this tick keeps offset 0 on its trigger tick and bounces from
        // the next 100 Hz Step. Also ages the Doom/Ice screen flashes. Presentation-only.
        AdvanceScreenEffects();
        // r141 Round8: Board::Update calls UpdateGridItems() at 5811 BEFORE UpdateGame at 5813.
        // GridItem::Update (rakes included, on ANY level) runs its attached reanimation and
        // UpdateRake on the pre-zombie-movement snapshot; Challenge::Update / hammer / usable
        // seeds stay later in UpdateBattle. The list is empty for levels without a placed rake.
        UpdateScaryPotterRakes();
        // v1.0.15 1051 Board::Update order: mApp->mEffectSystem->Update() (every reanimation's
        // mAnimTime advance) and Board::UpdateFwoosh() run BEFORE UpdateGame -> UpdateGameObjects
        // -> Plant::Update -> DoSpecial -> Board::DoFwoosh. This call was in UpdateBattle after
        // Bridge.Tick, so the shared mFwooshCountDown and the anim_flame cursor advanced one
        // tick early (anim_done switch at D+52 instead of D+53; new flames never showed frame 0).
        if (Phase == LevelPhase.Battle) AdvanceFwoosh();
        // v1.0.14: original StartPlaying at tick18880 is inside CutScene::Update; Board::Update
        // then runs the first full actor Update in SCENE_PLAYING on that SAME tick. The port
        // used to Bridge.Tick before the switch (Ready phase, BattlePhaseActive=false) and only
        // moved Enter→Idle at 1889. On the transition tick only, defer one Bridge.Tick until
        // StartBattle has switched Phase, exactly once (no double tick).
        // v1.0.21 Board::Update 5929-5931: UpdateGridItems (portal reanimations / particle
        // creation / Die) runs BEFORE UpdateGameObjects (Bridge.Tick) in the same tick.
        UpdatePortalGridItems();
        var deferBattleBridgeTick = Phase == LevelPhase.ReadySetPlant && _battleUpdateOnTransitionTick &&
                                    TimelineTick + 10 >= _battleStartTick;
        if (!deferBattleBridgeTick)
        {
            Bridge.Tick(Tick);
            // R152 F-09: refresh real mOnHighGround after zombie movement using the same grid
            // predicates as Plant::IsOnHighGround / Zombie::IsOnHighGround.
            (Bridge as ActorSceneBridge)?.RefreshHighGroundStates(Plan.Terrain);
            CleanupLaddersWithoutPlants();
            AdvanceMowers();
        }

        var cutsceneFogTick = false;
        var ranBattleStep = false;
        switch (Phase)
        {
            case LevelPhase.Intro:
                // CutScene::Update: mCutsceneTime stops while a Dave message is current, a
                // shovel tutorial state is active, or a modal (upsell) waits for its answer.
                if (!DaveTimelineFrozen)
                {
                    TimelineTick += 10; // original CutScene time units: 10 per 100 Hz update (ms)
                    cutsceneFogTick = true;
                }
                DaveOnIntroStep();
                if (!DaveTimelineFrozen)
                    ApplyDaveTimelineJump();
                AdvanceAudioTimeline();
                AdvanceBossIntroTimeline();
                if (ChooserEnabled && _cameraTrack != null && !_chooserConfirmed &&
                    TimelineTick >= ChooserEntryTick)
                {
                    // CutScene::Update stops at TimeSeedChoserSlideOnEnd (4250 ms) when the
                    // chooser is fully on screen; mSeedChoosing freezes this timeline/camera.
                    ChooserEntrySimClockTick = _clock.Tick;
                    Phase = LevelPhase.Chooser;
                    LogPhase(Phase, "cutscene checkpoint -> chooser wait");
                    break;
                }
                if (TimelineTick >= _introEndTick)
                    EnterAfterIntro();
                break;
            case LevelPhase.LawnLay:
                TimelineTick += 10;
                cutsceneFogTick = true;
                AdvanceAudioTimeline();
                AdvanceBossIntroTimeline();
                if (TimelineTick >= _lawnEndTick)
                    EnterReadyOrBattle();
                break;
            case LevelPhase.ReadySetPlant:
                TimelineTick += 10;
                cutsceneFogTick = true;
                PlayReadyCueOnce();
                if (TimelineTick >= _battleStartTick)
                {
                    StartBattle();
                    if (deferBattleBridgeTick && Phase == LevelPhase.Battle)
                    {
                        // First BattlePhaseActive actor tick at 18880 (not 1889). Then the
                        // existing post-switch block below runs BattleTick++/UpdateBattle once.
                        Bridge.Tick(Tick);
                        (Bridge as ActorSceneBridge)?.RefreshHighGroundStates(Plan.Terrain);
                        CleanupLaddersWithoutPlants();
                        AdvanceMowers();
                    }
                }
                break;
            case LevelPhase.Battle:
                TimelineTick = Math.Max(TimelineTick, _battleStartTick);
                BattleTick++;
                ranBattleStep = true;
                UpdateBattle();
                // Original Music::UpdateMusicBurst uses CountZombiesOnScreen, not
                // all active actors; plants must not start the drum burst. Step() is
                // one 100 Hz tick, so pass 1 (BattleTick is elapsed time, not a delta).
                if (!ResumeAudioSilent) Audio.TickMusicBurst(AliveZombieCount, 1, false, false);
                // Challenge::Update 1949-1952: SPEED mode runs Board::UpdateGame a second time.
                RunSpeedSecondGameUpdate();
                break;
        }
        // r141 review6 F-08: source CutScene::Update calls StartPlaying() (Board::StartLevel,
        // mGameScene=PLAYING) and RETURNS; Board::Update then continues in the SAME tick:
        // mEffectSystem->Update, UpdateGame (mMainCounter++, UpdateZombieSpawning -> mZombieCountDown--),
        // UpdateFog, mChallenge->Update (stormy -> rain -> conveyor). Every transition into
        // Battle from a cutscene/ready phase therefore runs the first full Battle update here.
        // CutScene::Update returned before AnimateBoard, so cutsceneFogTick is suppressed for
        // this tick (no double fog decrement). BattleTick now equals mMainCounter (1 on this
        // first Battle update tick); wave countdown and conveyor counter both go 200 -> 199.
        // r141 F-08 compat: a legacy snapshot replay (and the session restored from it) uses the
        // old convention where this tick left BattleTick at 0 and the first UpdateBattle waited
        // for the next Step. cutsceneFogTick then stays true exactly like the pre-F-08 code path.
        if (Phase == LevelPhase.Battle && !ranBattleStep && _battleUpdateOnTransitionTick)
        {
            cutsceneFogTick = false;
            BattleTick++;
            ranBattleStep = true;
            UpdateBattle();
            if (!ResumeAudioSilent) Audio.TickMusicBurst(AliveZombieCount, 1, false, false);
            RunSpeedSecondGameUpdate();
        }
        // CutScene::AnimateBoard 1225-1228: at aTimePanLeftStart (= TimePanLeftStart 4500 +
        // mCrazyDaveTime) PlaceLawnItems -> PlaceRake for chooser levels. mPlacedLawnItems is
        // the one-shot guard; no-chooser/non-scrolling levels already ran it in the ctor.
        if (ChooserEnabled && _chooserConfirmed && !_rakeLawnItemsPlaced &&
            TimelineTick >= 4500 + _daveShiftTicks)
            EnsureCutSceneRakePlaced();
        if (Phase is LevelPhase.Intro or LevelPhase.LawnLay or LevelPhase.ReadySetPlant)
            AdvanceGraveTimelineTick();
        // CutScene::Update -> AnimateBoard storm flash: immediately after the timeline advance
        // (aTimePanRightEnd-1000 and aTimePanLeftEnd, both shifted by mCrazyDaveTime).
        if (Phase is LevelPhase.Intro or LevelPhase.LawnLay or LevelPhase.ReadySetPlant)
            CheckStormyNightCutsceneFlash();
        // r141 fog, original per-100Hz-tick order: CutScene::Update decrements the roll-in
        // countdown (only while the cutscene timeline really advanced) BEFORE Board::UpdateGame
        // evaluates the intro offset curve, then Board::UpdateFog refills/clears the grid after it.
        if (cutsceneFogTick)
            AdvanceFogCutsceneTick();
        if (Phase == LevelPhase.Battle)
        {
            // UpdateBattle already ran UpdateGame's offset block and countdown-- this tick.
            UpdateFogGridStep();
        }
        else if (Phase is LevelPhase.Intro or LevelPhase.LawnLay or LevelPhase.ReadySetPlant)
        {
            UpdateFogOffsetStep(isIntro: true);
            UpdateFogGridStep();
        }
        // Board::Update always ends with mChallenge->Update: UpdateStormyNight → UpdateRain →
        // (if PLAYING) UpdateConveyorBelt. On the transition tick the full UpdateBattle block
        // above has already run, so UpdateWaves/ice/fog counters and stormy/rain/conveyor all
        // step in source order on this same tick (r141 review6 F-08).
        if ((IsStormyNight || RainingSeedsActive) &&
            Phase is LevelPhase.Intro or LevelPhase.LawnLay or LevelPhase.ReadySetPlant or LevelPhase.Battle)
        {
            UpdateStormyNightTick(paused: false);
            UpdateRainTick();
        }
        if (ranBattleStep && Phase == LevelPhase.Battle)
        {
            TickConveyorAfterWaves();
            // Challenge::Update 2204-2207: UpdatePortalCombat runs after conveyor in the same
            // end-of-Board::Update challenge block.
            TickPortalCombatAfterWaves();
        }
    }

    /// <summary>v1.1.0 G02: one 100 Hz MessageWidget::Update tick for the board advice channel.
    /// 1051 MessageWidget.cpp 174-192: while mDuration &lt; 10000 and &gt; 0, decrement once per
    /// Board::Update (any scene; only mPaused skips it), and at 0 set MESSAGE_STYLE_OFF and
    /// clear. STAY styles hold 10000 and never decrement, hence the BoardAdviceSticky guard.
    /// The single board advice channel backs tutorial/Dave/plant warnings/unlock/present
    /// messages; they all expire by this same source duration.</summary>
    private void TickBoardAdvice()
    {
        if (BoardAdviceTicksRemaining <= 0 || BoardAdviceSticky)
            return;
        BoardAdviceTicksRemaining--;
        if (BoardAdviceTicksRemaining != 0)
            return;
        BoardAdviceKey = string.Empty;
        BoardAdviceText = string.Empty;
        BoardAdviceTallUnlock = false;
        BoardAdviceSlotMachine = false;
        BoardAdviceBigMiddleFast = false;
        BoardAdviceBigMiddle = false;
        _boardAdviceStyle = BoardAdviceStyle.HintFast;
    }

    /// <summary>v1.1.0 G03: the EffectSystem::Update portion of 1051 Board::Update 5878 for
    /// the non-paused scenes that are not SCENE_PLAYING. These lists are presentation-only
    /// reanim/particle timelines (no RNG, no gameplay); the battle path in UpdateBattle
    /// already advances the same lists, so this is called only when Phase != Battle and from
    /// the chooser branch. Newly spawned systems created later in the tick keep their
    /// constructor first update and advance here on the next tick, as in the source.
    /// </summary>
    private void AdvanceNonBattleEffectSystems()
    {
        AdvanceFireImpacts();
        AdvanceSplashEffects();
        _plantingParticles.Advance();
        AdvancePoolPlantingParticles();
        AdvanceProjectileParticles();
        AdvanceGraveRiseParticles();
        AdvanceZenPickupParticles();
        FlushDancerRiseParticles();
    }

    /// <summary>v1.1.0 G06: the pre-gate `mProjectileAge++` of 1051 Projectile::Update
    /// 930-936 for the non-Battle scenes (Intro/Chooser/LawnLay/ReadySetPlant/Award and the
    /// SCENE_ZOMBIES_WON house-entry block). Motion/collision stay in Battle's UpdateProjectiles.</summary>
    private void AdvanceProjectileAgesNonBattle()
    {
        for (var i = 0; i < _projectiles.Count; i++)
            _projectiles[i].AdvanceAgeOnly();
    }

    private void AdvanceAudioTimeline()
    {
        var music = Definition.Intro?.Music;
        var fadeStartTick = music?.FadeOutStartTick ?? -1;
        if (DaveMusicOverrideActive && fadeStartTick >= 0)
            fadeStartTick += _daveShiftTicks;
        if (!_previewFadeTriggered && music != null && fadeStartTick >= 0 && TimelineTick >= fadeStartTick)
        {
            _previewFadeTriggered = true;
            if (IsBossLevelActive && _introBossMusicStarted)
            {
                // R165 B3 CutScene.cpp 1280-1294: on the final boss the theme was already switched
                // to Brainiac Maniac at aTimeSeedBankOnStart and ReadySetPlant must NOT FadeOut it.
                GD.Print($"LEVEL preview music fade-out skipped tick={TimelineTick} (final boss: theme already switched)");
            }
            else
            {
                // FadeOutTicks is a 100 Hz tick count, exactly like the original Music::FadeOut
                // counter (CutScene.cpp:1293 FadeOut(150); Music.cpp:543-552 decrements it once per
                // 100 Hz update).  r118 fixes the previous /1000 (10x too short) conversion.
                var fadeSeconds = Math.Max(0.05f, music.FadeOutTicks / 100f);
                if (!ResumeAudioSilent) Audio.StopMusic(fadeSeconds);
                GD.Print($"LEVEL preview music fade-out tick={TimelineTick} fade={fadeSeconds:F2}s");
            }
        }

        if (!_sodFoleyPlayed && HasSod && TimelineTick >= SodStartTick)
        {
            _sodFoleyPlayed = true;
            var foley = Definition.Lawn?.SodRoll?.Foley;
            // CutScene.cpp TimeRollSodStart: PlayFoley(FOLEY_DIGGER 0x21), flags LOOP|ONE_AT_A_TIME,
            // pitchRange 0, single candidate digger_zombie.ogg -> shared board RNG on first start.
            // r45: always request; silent replay executes the plan muted so resume stays in sync.
            if (!string.IsNullOrWhiteSpace(foley))
                Audio.PlayCue("foley_digger");
            GD.Print($"LEVEL sod start tick={TimelineTick} foley={foley}");
        }
        // r46: CutScene::TimeRollSodEnd -> StopFoley(FOLEY_DIGGER 0x21). FOLEYFLAGS_LOOP keeps
        // the slot active for the whole roll; end it in this same 100 Hz timeline on both real
        // play and silent replay so the tick schedule never depends on wall-clock playback.
        if (_sodFoleyPlayed && !_sodFoleyStopped && TimelineTick >= SodEndTick)
        {
            _sodFoleyStopped = true;
            Audio.StopFoleyCue("foley_digger");
            GD.Print($"LEVEL sod end tick={TimelineTick} foley_digger stop");
        }
    }

    private void EnterAfterIntro()
    {
        if (ChooserEnabled && !_chooserConfirmed)
        {
            ChooserEntrySimClockTick = _clock.Tick;
            Phase = LevelPhase.Chooser;
            LogPhase(Phase, "cutscene checkpoint -> chooser wait");
            return;
        }
        if (HasLawnLay)
        {
            Phase = LevelPhase.LawnLay;
            LogPhase(Phase, "intro end -> lawn lay");
            return;
        }
        EnterReadyOrBattle();
    }

    public void ConfirmChooser(IReadOnlyList<string> selected) => ConfirmChooser(selected, string.Empty);

    /// <summary>R149 P49: same as ConfirmChooser but carries the IMITATER chosen target id
    /// (only used if selected contains IMITATER; seedIndex must be in 0..39). Old callers with
    /// no Imitater remain source/RNG-identical.</summary>
    public void ConfirmChooser(IReadOnlyList<string> selected, string imitaterTargetId)
    {
        if (Phase != LevelPhase.Chooser)
            return;
        _chooserImitaterTargetId = NormalizeImitaterTarget(selected, imitaterTargetId);
        _chooserSelected.Clear();
        _chooserSelected.AddRange(selected);
        LogResumeAction("chooser", items: selected, imitaterTargetId: _chooserImitaterTargetId);
        // Let's Rock: resume the SAME CutScene timeline from the 4250 ms checkpoint.
        // 4260..4500 holds the street preview while the panel slides off; 4500..6000 pans
        // left via the intro camera track, 4750..6000 shifts the bank 0->10 and darkens
        // 255->128; sod/mower/Ready use their existing absolute timeline ticks.
        _chooserConfirmed = true;
        _chooserConfirmTick = Tick;
        if (IsSurvivalMode && _survivalRepickPending)
        {
            // CutScene::EndSeedChooser: mCutsceneTime returns to the 4250 checkpoint and the
            // SAME timeline resumes -> 4250..4750 chooser slides off, 4500..6000 pan-left, then
            // (fog time) READY SET PLANT 1830 ticks and Battle. Seed bank is rebuilt now.
            _survivalRepickPending = false;
            ApplySurvivalRepickCards();
            Phase = LevelPhase.LawnLay;
            LogPhase(Phase, "survival repick chooser confirmed -> resume cutscene pan-left");
            return;
        }
        if (HasLawnLay || (_cameraTrack != null && TimelineTick < _introEndTick))
        {
            Phase = LevelPhase.LawnLay;
            LogPhase(Phase, "chooser confirmed -> resume cutscene/lawn lay");
        }
        else
        {
            EnterReadyOrBattle();
            // No pan-left cutscene remains in this branch: CutScene::PlaceLawnItems was still
            // called on the pan-left / fast-forward path before reaching the board.
            EnsureCutSceneRakePlaced();
        }
    }

    private void PlayReadyCueOnce()
    {
        if (_readyCuePlayed) return;
        _readyCuePlayed = true;
        var ready = Definition.ReadySetPlant;
        if (_readySetPlantActive && ready != null)
        {
            GD.Print($"LEVEL ready banner cue={ready.Cue} banner={ready.BannerReady}/{ready.BannerSet}/{ready.BannerPlant} " +
                     "subtitle=(none; localized art only)");
            if (!ResumeAudioSilent) Audio.PlaySfx(ready.Cue, 0f);
        }
    }

    private void EnterReadyOrBattle()
    {
        if (_readySetPlantActive)
        {
            Phase = LevelPhase.ReadySetPlant;
            LogPhase(Phase, "lawn lay done -> ready set plant");
            // CutScene::AnimateBoard 1329-1337 plays SOUND_READYSETPLANT in the same 17050 tick
            // as AddReanimation(400,324), not one 100Hz Step later.
            PlayReadyCueOnce();
            return;
        }
        StartBattle();
    }

    private void StartBattle()
    {
        Phase = LevelPhase.Battle;
        TimelineTick = Math.Max(TimelineTick, _battleStartTick);
        LogPhase(Phase, "battle start");
        if (_previewSpawned && !_previewRemoved)
        {
            var remove = Definition.Intro?.StreetZombies?.RemoveWhenIntroEnds ?? true;
            foreach (var handle in _previewHandles)
            {
                if (remove)
                    Bridge.Remove(handle);
                else
                    Bridge.SetAiEnabled(handle, true);
            }
            if (remove)
                _previewRemoved = true;
        }
        if (!_battleMusicStarted)
        {
            _battleMusicStarted = true;
            InitializeBattle();
            StartPortalCombatLevel();
            // Source StartLevel runs inside CutScene::Update before Board::Update's
            // UpdateGridItems: the newly opened portals advance their first reanim tick now.
            UpdatePortalGridItems();
            StartStormyNightBattle();
            if (IsStormyNight)
            {
                // Music::StartGameMusic 584-585: IsStormyNightLevel -> StopAllMusic(), no BGM.
                if (!ResumeAudioSilent) Audio.StopMusic(0f);
                GD.Print("LEVEL battle music none (Stormy Night StopAllMusic)");
            }
            else
            {
                var music = Definition.Music;
                if (!ResumeAudioSilent)
                    Audio.PlayLevelMusic(music.Track, music.LoopOffsetSeconds, (float)music.VolumeDb, 0.5f);
                GD.Print($"LEVEL battle music track={music.Track} loopOffset={music.LoopOffsetSeconds:F6}");
            }
        }
        if (IsSurvivalMode && _survivalStage == 0)
            ShowSurvivalOpeningAdvice();
        if (IsLastStandMode && _lastStandStage == 0 && !_lastStandOpeningAdviceShown)
            ShowLastStandOpeningAdvice();
        if (IsSurvivalMode && _survivalRepickCutscene)
        {
            _survivalRepickCutscene = false;
            _survivalRepickCameraTrack = null;
            StartSurvivalStageBattleMusic();
            GD.Print($"LEVEL survival repick cutscene end -> battle stage={_survivalStage} timeline={TimelineTick}");
        }
    }

    private List<LevelSceneMath.StreetZombieSlot> SpawnPreviewActors(LevelStreetZombiesDefinition street)
    {
        _previewSpawned = true;
        var actorIds = StreetPreview?.ActorIds ?? Array.Empty<string>();
        // Same Board::StageHasPool predicate as the interpreter call in the constructor:
        // fog is a pool background for the street cell/jitter rules and the DUCKY entry.
        var poolStage = BoardGeometry.HasPool(Plan.Terrain);
        var roofStage = Plan.Terrain == TerrainKind.Roof;
        // R54 source CutScene.cpp 172-180: CanShowAlmanac() = finished || level>=15;
        // CanShowStore() = finished || seen-upsell || level>=25. 5-1 (Index 41, first run) is true.
        var canShowAlmanac = _daveAdventureFinished || Definition.Index >= 15;
        var canShowStore = _daveAdventureFinished || Definition.Index >= 25;
        // M1/W5 scope: apply the row4 branch on ROOF street previews only. Pre-W5 non-roof
        // golden replay snapshots were captured before this source rule was ported and are a
        // frozen compatibility contract (docs/SAVE_COMPATIBILITY.md); keep their legacy RNG.
        var row4XOnly = roofStage && (canShowAlmanac || canShowStore);
        var available = LevelSceneMath.CreateStreetZombieCells(street.GridColumns, street.GridRows);
        var count = Math.Clamp(StreetPreview?.Count ?? 0, 0, available.Count);
        var slots = new List<LevelSceneMath.StreetZombieSlot>(count);
        for (var i = 0; i < count; i++)
        {
            // 0x43a625..0x43a66c: one 0x439590 per preview, in ascending legacy type order
            // (large Zamboni first on r129 pool previews). Its 0x4394a0 slot pick is the FIRST
            // draw of this preview and must happen before the actor's Initialize draws.
            var actorId = i < actorIds.Count && !string.IsNullOrWhiteSpace(actorIds[i])
                ? actorIds[i]
                : street.Type;
            var actorTypeIndex = Data.Zombies.FirstOrDefault(zombie =>
                string.Equals(zombie.ActorId, actorId, StringComparison.OrdinalIgnoreCase))?.TypeIndex ?? -1;
            var isBungeePreview = StreetPreviewRules.IsBungeePreview(actorTypeIndex);
            // v1.0.21 ZomBotany 2: this preview slot is the forced pool-stage ducky preview mapped
            // to a plant-head actor; activate its ducky-tube water appearance for this slot.
            var isForcedDuckyPreview = StreetPreview?.DuckyPreviewFlags is { } duckyFlags &&
                i < duckyFlags.Count && duckyFlags[i];
            // R52/R54 CutScene.cpp 268-273/310-313/139-196: Bungee preview does NOT pick a grid
            // cell and does NOT occupy one, but PlaceAZombie still runs the generic post-Initialize
            // jitter else-branch (Y then X Rand(15)) before 183-189 overrides it to (950,50),
            // row0, ground layer. R54 keeps those two discarded draws in the shared RNG stream.
            var cell = isBungeePreview
                ? new LevelSceneMath.StreetZombieCell(0, 0)
                : LevelSceneMath.PickStreetZombieCell(available, _rng, actorTypeIndex,
                    street.GridColumns, street.GridRows, poolStage, roofStage);
            var (baseX, baseY) = isBungeePreview
                ? (950f, 50f)
                : LevelSceneMath.StreetZombieBasePosition(cell,
                    street.OriginX, street.OriginY, street.StepX, street.StepY, street.OddColumnYOffset);
            // 0x439140: AddZombieInRow/Zombie::Initialize (variant/x/groan/speed/idle/branch)
            // returns first, THEN the jitter Y/X Rand(15) draws and the slot coordinates are
            // written. ActorSimulation resolves that final position at this exact point so
            // the next preview's cell pick follows this preview's jitter.
            LevelSceneMath.StreetZombieSlot resolvedSlot = isBungeePreview
                ? new LevelSceneMath.StreetZombieSlot(0, 0, 950f, 50f)
                : default;
            var hasResolvedSlot = isBungeePreview;
            var request = new ActorSpawnRequest(
                actorId,
                baseX,
                baseY,
                isBungeePreview ? 0 : -2,
                street.AiEnabled,
                true,
                street.IdleAnimation,
                street.HideTracks,
                // r44: original off-board LoadReanim zombies still run Zombie::Initialize, so
                // the generic x Rand(40) and the Z_05 branch Rand(10) are consumed from the
                // shared RNG; the rolled X is then discarded and the street-slot X stays pinned.
                RollInitializeSpawnX: true,
                PreviewPoolAppearance: isForcedDuckyPreview,
                PreviewPosition: host =>
                {
                    if (isBungeePreview)
                    {
                        // R54 source PlaceAZombie 139-180: AddZombieInRow/Initialize returns, roof
                        // correction has no branch exit, gridY=0 falls to else: Rand(15) Y then X
                        // (discarded), then 183-189 pins Bungee (950,50)/row0/GROUND.
                        if (street.JitterY > 0) host.Rng.NextBelow(street.JitterY);
                        if (street.JitterX > 0) host.Rng.NextBelow(street.JitterX);
                        return (950f, 50f);
                    }
                    // r129/r52: pool/roof type offset/no-jitter rules applied after Initialize RNG.
                    resolvedSlot = LevelSceneMath.ApplyStreetZombieJitter(cell, street.OriginX, street.OriginY,
                        street.StepX, street.StepY, street.OddColumnYOffset, street.JitterX, street.JitterY,
                        host.Rng, actorTypeIndex, poolStage, street.JitterOffsetX, street.JitterOffsetY, roofStage, row4XOnly);
                    hasResolvedSlot = true;
                    return (resolvedSlot.X, resolvedSlot.Y);
                });
            var handle = SpawnZombieActor(request);
            _previewHandles.Add(handle);
            slots.Add(hasResolvedSlot
                ? resolvedSlot
                : new LevelSceneMath.StreetZombieSlot(cell.Column, cell.Row, baseX, baseY));
        }
        var mix = StreetPreview is { Entries.Count: > 0 } previewPlan
            ? string.Join(",", previewPlan.Entries.Select(entry =>
                $"{entry.ActorId}x{entry.Count}(c={entry.CandidateCount})"))
            : street.Type;
        GD.Print($"LEVEL street preview actors={_previewHandles.Count} type={street.Type} types=[{mix}] " +
                 $"aiEnabled={street.AiEnabled} removeAtBattle={street.RemoveWhenIntroEnds} " +
                 $"hideTracks={street.HideTracks.Count}");
        GD.Print($"LEVEL street preview layout seed={_seed} count={slots.Count} " +
                 $"source={(StreetPreview?.IsDataOverride == true ? "override" : "waves")} " +
                 $"candidates={StreetPreview?.CandidateCount}/{StreetPreview?.TotalCandidateCount} " +
                 $"candidateCounts=[{string.Join(",", (StreetPreview?.CandidateCounts ?? new Dictionary<int, int>()).OrderBy(pair => pair.Key).Select(pair => $"{pair.Key}:{pair.Value}"))}] " +
                 $"slots=[{string.Join(";", slots.Select(slot => $"({slot.Column},{slot.Row})@{slot.X},{slot.Y}"))}]");
        return slots;
    }

    /// <summary>Independent deterministic stream per level + street preview slot.</summary>
    public static uint PreviewActorSeed(uint levelSeed, int levelIndex, int slotIndex)
    {
        unchecked
        {
            var x = levelSeed ^ 0x9E3779B9u;
            x ^= (uint)levelIndex * 0x85EBCA6Bu;
            x ^= (uint)(slotIndex + 1) * 0xC2B2AE35u;
            x = (x ^ (x >> 16)) * 0x7FEB352Du;
            x = (x ^ (x >> 15)) * 0x846CA68Bu;
            return x ^ (x >> 16);
        }
    }

    private void StartPreviewMusic()
    {
        var music = Definition.Intro?.Music;
        if (music == null)
            return;
        if (!ResumeAudioSilent)
        {
            // Only hold the timeline fade when this level's data enables READY SET PLANT.
            // The bridge flushes the deferred stop on the configured cue (or battle music).
            var ready = _readySetPlantActive ? Definition.ReadySetPlant : null;
            var holdStopUntilReady = ready != null;
            var readyCue = ready?.Cue ?? string.Empty;
            // r67: mCrazyDaveTime > 0 switches the intro tune to Crazy Dave main theme
            // (MUSIC_TUNE_TITLE_CRAZY_DAVE_MAIN_THEME, tune7) from the top, loop point 0.
            var track = DaveMusicOverrideActive ? DaveMusicTrack : music.Track;
            var loopOffset = DaveMusicOverrideActive ? 0.0 : music.LoopOffsetSeconds;
            var startAt = music.FromStart || DaveMusicOverrideActive ? 0.0 : loopOffset;
            Audio.PlayPreviewMusic(track, loopOffset, (float)music.VolumeDb,
                music.FadeInTicks / 1000f, startAt, holdStopUntilReady, readyCue);
        }
        GD.Print($"LEVEL preview music track={(DaveMusicOverrideActive ? DaveMusicTrack : music.Track)} fromStart={music.FromStart || DaveMusicOverrideActive} " +
                 $"loopOffset={(DaveMusicOverrideActive ? 0.0 : music.LoopOffsetSeconds):F6} daveTheme={DaveMusicOverrideActive}");
    }

    /// <summary>把时间线快进到指定 tick（截图/自测）；保持阶段切换与音频事件顺序。</summary>
    public void SeekTo(int timelineTick)
    {
        if (timelineTick < 0)
            return;
        var guard = 0;
        while (TimelineTick < timelineTick && Phase is not (LevelPhase.Battle or LevelPhase.Chooser) && guard++ < 1_000_000)
        {
            var beforeTick = TimelineTick;
            var beforePhase = Phase;
            Step();
            // r67 dev/seek fast-forward: a fresh runtime stops the cutscene clock on Dave's
            // message / shovel tutorial. SeekTo is a probe/screenshot fast-forward (never live
            // input), so consume the pending dialogue/tutorial without waiting for clicks.
            if (TimelineTick == beforeTick && Phase == beforePhase && (DaveTimelineFrozen || DaveDialogueActive))
                DevSkipDaveToIdle();
        }
        // A target beyond the battle start seeks inside the battle timeline (100 Hz ticks).
        if (Phase is LevelPhase.Battle or LevelPhase.Won or LevelPhase.Lost && timelineTick > _battleStartTick)
        {
            var battleTarget = timelineTick - _battleStartTick;
            guard = 0;
            while (BattleTick < battleTarget && Phase == LevelPhase.Battle && guard++ < 1_000_000)
                Step();
        }
    }

    public void SkipIntro()
    {
        if (Phase == LevelPhase.Intro)
        {
            // r141 CutScene.cpp 1009-1013: a fast-forwarded intro zeroes the fog countdown/offset.
            SkipIntroFogRollIn();
            if (ChooserEnabled && _cameraTrack != null && !_chooserConfirmed)
            {
                TimelineTick = ChooserEntryTick;
                ChooserEntrySimClockTick = _clock.Tick;
                Phase = LevelPhase.Chooser;
                LogPhase(Phase, "skip -> cutscene checkpoint chooser wait");
            }
            else
            {
                TimelineTick = _introEndTick;
                EnterAfterIntro();
            }
            LogResumeAction("skipintro");
        }
    }

    public void SkipToBattle()
    {
        var guard = 0;
        while (Phase != LevelPhase.Battle && guard++ < 1_000_000)
            Step();
    }

    public void TriggerHugeWave()
    {
        HugeWaveCueCount++;
        if (!ResumeAudioSilent) Audio.PlaySfxPersistent("hugewave", -8f);
        GD.Print($"LEVEL hugewave cue count={HugeWaveCueCount} phase={Phase} (persistent across phases)");
    }

    /// <summary>阳光收集：按用户 bug 要求不生成 +25 文本/粒子。</summary>
    public void CollectSun(int value)
    {
        _ = value;
        SunCollectedCount++;
        // Intentionally no floating text / particle burst (LevelSceneMath.SunCollect).
    }
}
