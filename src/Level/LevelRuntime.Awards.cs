using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.Simulation;

namespace PVZGodotZP.Level;

public sealed partial class LevelRuntime
{
    // CoinMotion::COIN_MOTION_FROM_BOSS for the 5-10 boss award (1051 Zombie::TrySpawnLevelAward 7194-7198).
    private bool _levelAwardFromBoss;
    public bool LevelAwardFromBoss => _levelAwardFromBoss;
    public float LevelAwardGroundY => _levelAwardGroundY;
    // v1.0.27 C01: CutScene::UpdateZombiesWon SetShakeOverride('ZombiesWon',1.0) at
    // t==7000, 0.0 at t==8000. Reanimation::Update samples two RandRangeFloat(-1,1)
    // draws for every track whose mShakeOverride != 0, once per 100 Hz update. The
    // draws come from a CLONE of the runtime RNG taken when the loss cutscene starts:
    // visually identical global-stream semantics at this point, but presentation never
    // advances/mutates the gameplay RNG. After t==8000 the last sampled offset is HELD
    // (mShakeX/mShakeY are not cleared by SetShakeOverride 0); anim_screen hides the
    // ZombiesWon track at t==11000.
    private Mt19937? _houseEntryShakeRng;
    private float _houseEntryShakeX;
    private float _houseEntryShakeY;
    private int _houseEntryShakeDrawTicks;
    public float HouseEntryShakeX => _houseEntryShakeX;
    public float HouseEntryShakeY => _houseEntryShakeY;
    public int HouseEntryShakeDrawTicks => _houseEntryShakeDrawTicks;

    private void BeginHouseEntry(ActorSnapshot zombie)
    {
        ResetScreenEffects(); // r114: a board shake / flash never freezes into the loss cutscene
        // v1.0.27 C02: Board::ZombiesWon 5131 ClearAdvice(ADVICE_NONE). The 1-1 tutorial
        // "点击拾取种子" hint stayed pinned over the whole cutscene and the GameOver dialog.
        ClearBoardAdvice();
        _houseEntryShakeRng = _rng.Clone();
        _houseEntryShakeX = 0f;
        _houseEntryShakeY = 0f;
        _houseEntryShakeDrawTicks = 0;
        _houseEntryActive = true;
        _houseEntryTicks = 0;
        _houseEntryRow = 2;             // WalkIntoHouse: day lawn forces row 2 / mPosY=290
        _houseEntryHandle = zombie.Handle;
        _houseEntryStartX = zombie.X;
        _boardShiftX = 0f;
        _houseEntryChompCount = 0;
        _houseEntryScreamPlayed = false;
        _selectedCard = -1;             // RefreshSeedPacketFromCursor
        _shovelSelected = false;
        // CutScene::StartZombiesWon (0x43c3c0): StopAllMusic + StopAllZombieSounds +
        // SOUND_LOSEMUSIC at mCutsceneTime==0, menu button hidden. SFX voices stay live.
        PlayStartZombiesWonMusic();
        GD.Print($"LEVEL zombie enters house handle={zombie.Handle} row={zombie.Row}->2 " +
                 $"x={zombie.X:F1} (WalkIntoHouse; anim_walk continues, LOSEMUSIC starts now)");
        // Zombie::WalkIntoHouse keeps the real actor alive in mZombies (frozen board).
        // LevelScene now owns its presentation (anim_walk continues, forced to row 2 /
        // y=290 (State.Y is source mPosY directly), shown only when CutScene::ShowZombieWalking t>1500);
        // it must NOT be removed here or the walk-in would be a disconnected copy.
    }

    /// <summary>CutScene::UpdateZombiesWon — one 100Hz Step, mCutsceneTime += 10 (ms).</summary>
    private void UpdateHouseEntry()
    {
        _houseEntryTicks += 10;
        var t = _houseEntryTicks;

        // 1500 < t <= 3500: mBoard->Move(CalcPosition(1500,3500,0,220),0);
        // CalcPosition = PvzpAnimateCurve(..., CURVE_EASE_IN_OUT) = S(S(u)).
        if (t > HouseEntryPanStartMs && t <= HouseEntryPanEndMs)
        {
            var u = Math.Clamp((t - HouseEntryPanStartMs) / (float)(HouseEntryPanEndMs - HouseEntryPanStartMs), 0f, 1f);
            var eased = u * u * (3f - 2f * u);
            eased = eased * eased * (3f - 2f * eased);
            _boardShiftX = HouseEntryBoardOffset * eased;
        }
        else if (t > HouseEntryPanEndMs)
        {
            _boardShiftX = HouseEntryBoardOffset;
        }

        // source-r8: machine code at 0x43c476 loads mCutsceneTime and compares it (strict ==)
        // with [0x6aa284]-0x384 = 5100 and [0x6aa284]-0x190 = 5600. Both are multiples of the
        // +10 ms step, so both hit. (Ghidra's int* pointer arithmetic displayed the old
        // -100/-225 element counts; the byte immediates are -0x384/-0x190.) Each hit calls
        // PlayFoley(FOLEY_CHOMP, id 5): random chomp/chomp2 variant, not a fixed chomp.ogg.
        if ((t == HouseEntryChomp1Ms || t == HouseEntryChomp2Ms) && _houseEntryChompCount < 2)
        {
            _houseEntryChompCount++;
            Audio.PlayCue("chomp");
            GD.Print($"LEVEL house entry chomp #{_houseEntryChompCount}/2 FOLEY_CHOMP(id=5) t={t}ms");
        }

        // source-r8 0x43c5db..0x43c62b: at t==6000, after the ZombiesWon reanim is created
        // and SetFramesForLayer("ZombiesWon") ran, PlayFoley(FOLEY_SCREAM, id 0x55).
        if (t == HouseEntryScreamMs && !_houseEntryScreamPlayed)
        {
            _houseEntryScreamPlayed = true;
            // Reanim object itself is created by LevelScene from HouseEntryReanimFrame;
            // source also plays FOLEY_SCREAM at this exact ms.
            Audio.PlayCue("scream");
            GD.Print($"LEVEL house entry ZombiesWon reanim x=-220 rate=12 anim=ZombiesWon + scream FOLEY_SCREAM(id=0x55) t={t}ms");
        }

        if (t == HouseEntryShakeStartMs)
            GD.Print($"LEVEL house entry SetShakeOverride(ZombiesWon,1.0) t={t}ms");
        if (t == HouseEntryShakeEndMs)
            GD.Print($"LEVEL house entry SetShakeOverride(ZombiesWon,0.0) t={t}ms");
        // EffectSystem::Update after CutScene::Update: Reanimation::Update runs on the
        // same 7000 ms tick after the override is set. 100 Hz-only draws => 30/60 fps
        // windows see the same 100 sampled (x,y) pairs. No draw at 8000; hold 7990 value.
        if (t is >= HouseEntryShakeStartMs and < HouseEntryShakeEndMs)
        {
            _houseEntryShakeRng ??= _rng.Clone();
            _houseEntryShakeX = (float)(_houseEntryShakeRng.NextFloatRange(2.0) - 1.0);
            _houseEntryShakeY = (float)(_houseEntryShakeRng.NextFloatRange(2.0) - 1.0);
            _houseEntryShakeDrawTicks++;
        }

        if (t >= HouseEntryScreenMs)
        {
            GD.Print($"LEVEL house entry anim_screen + GameOverDialog t={t}ms row={_houseEntryRow} " +
                     $"startX={_houseEntryStartX:F1}");
            _houseEntryActive = false;
            EnterGameOver();
        }
    }
    private void EnterGameOver()
    {
        if (Phase != LevelPhase.Battle)
            return;
        Phase = LevelPhase.Lost;
        ResetScreenEffects();
        LogPhase(Phase, "zombie entered the house");
    }

    private void WinLevel()
    {
        if (Phase != LevelPhase.Battle || _levelAwardActive || _levelAwardCollecting)
            return;
        // R165 standalone MiniGames: no seed packet and no adventure reward. Zombie::TrySpawnLevelAward
        // 7248-7261 drops a trophy (first clear) or a money bag (replay) on the shared award path.
        if (IsMiniGameMode)
        {
            BeginMiniGameLevelAward();
            return;
        }
        // R165 Survival: only the final normal/hard stage reaches WinLevel; the last zombie
        // drops a trophy/money bag via the shared award path (Zombie::TrySpawnLevelAward).
        // Non-final stages go through the 500-tick SurvivalBeginStageFadeOut path instead.
        if (IsSurvivalMode)
        {
            if (IsFinalSurvivalStage)
                BeginSurvivalFinalAward();
            return;
        }
        // R165 finished-adventure replay: Zombie::TrySpawnLevelAward 7202-7206 -> COIN_AWARD_MONEY_BAG
        // (5-1..5-8 drop money bag instead of the first-clear seed packet / watering can 5-4).
        // 5-9 note and the 5-10 boss keep their own reward paths.
        var reward = SelectedAdventureWinReward();
        if (reward is null || !reward.HasDrop)
        {
            // r119: original 3-4 still has a level-award coin and runs Board::FadeOutLevel
            // after it is collected. The port has no reward data for 3-4 (r115/r116), so
            // there is no packet to drop or click - never fabricate an award plant - but
            // the FadeOutLevel timing (600-tick white fade, mower payout, lightfill) runs
            // exactly as on the packet-collect path, then completes into Phase.Won.
            BeginNoRewardFadeOut();
            return;
        }
        // Zombie::TrySpawnLevelAward: coin at the defeated zombie's rect centre;
        // CoinMotion::COIN_MOTION_COIN throws it up, it then falls with gravity.
        BeginLevelAward(reward, _lastZombieX + 40f, _lastZombieY + 20f);
    }

    /// <summary>v1.1.8: the single reward-selection point WinLevel uses. Finished-adventure
    /// replays of non-note/non-boss adventure levels (now areas 1-4 too) drop the money bag
    /// instead of re-granting the first-clear seed/ability; everything else keeps Definition.Reward.</summary>
    internal LevelRewardDefinition? SelectedAdventureWinReward() =>
        AdventureReplaySkipsAwardScreen
            ? MiniGameChallengeRules.BuildAwardReward(MiniGameChallengeRules.MoneyBag)
            : Definition.Reward;

    /// <summary>
    /// r119: Board::FadeOutLevel for a level whose data has no reward packet (3-4).
    /// _levelAwardActive stays false (no packet, no award particles/text/music): this is
    /// the same 600-tick white fade, the same mower->gold payout, the same SOUND_LIGHTFILL
    /// at fade tick 300 and the same Phase.Won transition as CollectLevelAward.
    /// </summary>
    private void BeginNoRewardFadeOut()
    {
        if (_levelAwardCollecting)
            return;
        _levelAwardCollecting = true;
        _levelAwardCollectTicks = 0;
        _levelAwardFadeTotal = 600;
        _levelAwardReward = null;
        _levelAwardSeedId = string.Empty;
        _levelAwardLanded = false;
        _levelAwardAge = 0;
        // Board::FadeOutLevel Board.cpp:1918-1928: arm the mower payout and auto-collect money.
        ArmMowerCoinsForLevelFadeOut();
        AutoCollectMoneyAfterLevelAward();
        _selectedCard = -1;
        _shovelSelected = false;
        StartWinMusic();
        GD.Print("LEVEL no-reward fade-out start ticks=600 (Board::FadeOutLevel; reward=null, no award plant fabricated)");
    }

    // v1.1.0 S22: Zombie::GetZombieRect() centre of the last living zombie (survival final
    // award drop only). Kept separate from _lastZombieX/Y so the shared +40/+20 surrogate
    // used by LastStand / minigame / generic WinLevel paths is untouched.
    private float _lastZombieAwardCenterX = 440f;
    private float _lastZombieAwardCenterY = 260f;

    private void TrackLastAliveZombie()
    {
        if (Bridge is not IActorCombatBridge combat)
            return;
        if (combat.TryGetLastAliveZombie(out var x, out var y))
        {
            _lastZombieX = x;
            _lastZombieY = y;
        }
        // The award centre is the last ENEMY zombie's rect centre; keep the last known
        // value when only mind-controlled zombies remain alive.
        if (combat.TryGetLastAliveZombieAwardCenter(out var centerX, out var centerY))
        {
            _lastZombieAwardCenterX = centerX;
            _lastZombieAwardCenterY = centerY;
        }
    }

    private void BeginLevelAward(LevelRewardDefinition reward, float x, float y, bool fromBoss = false)
    {
        if (_levelAwardActive || reward is null || !reward.HasDrop)
            return;
        _levelAwardActive = true;
        _levelAwardLanded = false;
        _levelAwardCollecting = false;
        _levelAwardReward = reward;
        _levelAwardSeedId = reward.EffectiveKind == "seed" ? reward.EffectiveSeedId : string.Empty;
        _levelAwardFromBoss = fromBoss;
        // EN 1051 Challenge::SpawnLevelAward 2265-2266 and Zombie::TrySpawnLevelAward 7202-7203
        // both PlayFoley(FOLEY_SPAWN_SUN) BEFORE AddCoin, i.e. before CoinInitialize draws
        // velocity/ground from the shared board RNG. Exactly one unconditional cue (silent replay
        // still runs the Foley RNG plan inside PlayCue); callers must not issue a second one.
        Audio.PlayCue("spawn_sun");
        if (fromBoss)
        {
            // 1051 Coin.cpp:362-368 (COIN_MOTION_FROM_BOSS): fixed spawn position/velocity,
            // independent of the boss centre; no RNG draw. Only COIN_AWARD_SILVER_SUNFLOWER
            // starts at y=130, every other boss award (replay money bag) at y=245.
            var silverSunflower = reward.EffectiveKind == "trophy" && reward.DropTextureCelCount == 2 && reward.DropTextureCel == 0;
            _levelAwardX = 750f;
            _levelAwardY = silverSunflower ? 130f : 245f;
            _levelAwardVelX = -3f;
            _levelAwardVelY = -5f;
            _levelAwardGroundY = _levelAwardY + 40f;
        }
        else
        {
            _levelAwardX = x;
            _levelAwardY = y;
            _levelAwardVelX = -0.5f + (float)_rng.NextFloatRange(1.0);
            _levelAwardVelY = -3.0f - (float)_rng.NextFloatRange(2.0);
            // Coin::CoinInitialize: ground = clamp(y+45+Rand(20),80,521) then -30 for
            // COIN_FINAL_SEED_PACKET.
            _levelAwardGroundY = Math.Clamp(y + 45f + _rng.NextBelow(20), 80f, 521f) - 30f;
        }
        _levelAwardScale = 1f;
        _levelAwardAge = 0;
        _levelAwardLandedTicks = 0;
        _levelAwardCollectTicks = 0;
        _levelAwardFadeTotal = reward.IsBlackFade ? 500 : 600;
        _levelAwardCollectStartX = _levelAwardX;
        _levelAwardCollectStartY = _levelAwardY;
        GD.Print($"LEVEL level award dropped kind={reward.EffectiveKind} seed={_levelAwardSeedId} " +
                 $"texture={reward.EffectiveDropTexture} x={_levelAwardX:F1} y={_levelAwardY:F1} fromBoss={fromBoss} " +
                 $"vel=({_levelAwardVelX:F3},{_levelAwardVelY:F3}) ground={_levelAwardGroundY:F1}");
    }

    private void UpdateLevelAward()
    {
        if (!_levelAwardActive)
        {
            if (_levelAwardCollecting)
                AdvanceNoRewardFadeOut();
            return;
        }
        _levelAwardAge++;
        if (_levelAwardCollecting)
        {
            _levelAwardCollectTicks++;
            var moveT = Math.Clamp(_levelAwardCollectTicks / 350f, 0f, 1f);
            var moveEase = 1f - (1f - moveT) * (1f - moveT); // CURVE_EASE_OUT
            // Coin::UpdateCollected: aDestX=400-mWidth/2, aDestY=200-mHeight/2. The port has
            // no single mWidth/mHeight token for award drops, so the data-derived logical
            // centre (collectCenter = mWidth/2,mHeight/2) is used: seed 25/35 -> (375,165),
            // shovel/almanac/carkeys 40/40 -> (360,160) = the original AwardScreen art top-left.
            var collectReward = _levelAwardReward ?? Definition.Reward;
            var collectDestX = 400f - (collectReward?.EffectiveDropCollectCenterX ?? 25f);
            var collectDestY = 200f - (collectReward?.EffectiveDropCollectCenterY ?? 35f);
            _levelAwardX = _levelAwardCollectStartX + (collectDestX - _levelAwardCollectStartX) * moveEase;
            _levelAwardY = _levelAwardCollectStartY + (collectDestY - _levelAwardCollectStartY) * moveEase;
            var growT = Math.Clamp(_levelAwardCollectTicks / 400f, 0f, 1f);
            var growEase = growT * growT * (3f - 2f * growT); // CURVE_EASE_IN_OUT
            _levelAwardScale = 1.01f + (2.0f - 1.01f) * growEase;
            if (_levelAwardCollectTicks == 300 && !ResumeAudioSilent && _levelAwardReward?.IsBlackFade != true)
                Audio.PlaySfx("lightfill.ogg", -5f);
            if (_levelAwardCollectTicks >= _levelAwardFadeTotal)
            {
                _levelAwardActive = false;
                _levelAwardCollecting = false;
                CompleteLevel();
            }
            return;
        }

        if (!_levelAwardLanded)
        {
            if (_levelAwardY + _levelAwardVelY < _levelAwardGroundY)
            {
                _levelAwardY += _levelAwardVelY;
                _levelAwardVelY += 0.15f; // CoinMotion::COIN_MOTION_COIN / FROM_BOSS gravity
                _levelAwardX += _levelAwardVelX;
                // Coin.cpp:494-504: FROM_BOSS skips the right-edge clamp; the left clamp still applies.
                if (!_levelAwardFromBoss && _levelAwardX > 800f - 50f)
                {
                    _levelAwardX = 800f - 50f;
                    _levelAwardVelX = -0.4f - (float)_rng.NextFloatRange(0.4);
                }
                else if (_levelAwardX < 0f)
                {
                    _levelAwardX = 0f;
                    _levelAwardVelX = 0.4f + (float)_rng.NextFloatRange(0.4);
                }
            }
            else
            {
                _levelAwardY = _levelAwardGroundY;
                _levelAwardX = MathF.Round(_levelAwardX);
                _levelAwardLanded = true;
                _levelAwardLandedTicks = 0;
                GD.Print($"LEVEL level award landed x={_levelAwardX:F0} y={_levelAwardY:F0} " +
                         $"age={_levelAwardAge} (PARTICLE_SEED_PACKET glow)");
            }
            return;
        }

        _levelAwardLandedTicks++;
        if (LevelAwardAutoCollect && _levelAwardLandedTicks >= 60)
            CollectLevelAward();
    }

    /// <summary>r119: one 100 Hz tick of the reward-less Board::FadeOutLevel counter (600->0).</summary>
    private void AdvanceNoRewardFadeOut()
    {
        _levelAwardCollectTicks++;
        if (_levelAwardCollectTicks == 300 && !ResumeAudioSilent)
            Audio.PlaySfx("lightfill.ogg", -5f);
        if (_levelAwardCollectTicks >= _levelAwardFadeTotal)
        {
            _levelAwardCollecting = false;
            CompleteLevel();
        }
    }

    /// <summary>Coin::MouseDown for the level award: collect sounds, start board fade.</summary>
    public bool CollectLevelAward()
    {
        if (!_levelAwardActive || _levelAwardCollecting || Phase != LevelPhase.Battle)
            return false;
        _levelAwardCollecting = true;
        _levelAwardCollectTicks = 0;
        _levelAwardFadeTotal = _levelAwardReward?.IsBlackFade == true ? 500 : 600;
        // r119 Board::FadeOutLevel (PvZ-Portable Board.cpp:1918-1921): arm the mower -> gold
        // coin payout when Board::CanDropLoot() (Definition.CoinDropEnabled, the r66/r77 proxy).
        // 200 ticks after this collect the first untriggered mower is paid, then one every 40.
        ArmMowerCoinsForLevelFadeOut();
        // r66 Coin::TryAutoCollectAfterLevelAward: FadeOutLevel auto-collects every standing
        // money coin (FROM_PRESENT sub-coins keep their own age-80 auto-collect).
        AutoCollectMoneyAfterLevelAward();
        // FadeOutLevel -> RefreshSeedPacketFromCursor: a plant held in the cursor is
        // dropped when the victory packet is collected.
        _selectedCard = -1;
        _shovelSelected = false;
        _levelAwardCollectStartX = _levelAwardX;
        _levelAwardCollectStartY = _levelAwardY;
        // Coin::Collect: first-time 3-4 (like 3-8/4-8) plays SOUND_TAP2 only; the default
        // seed-lift path is unchanged for every other reward. Carkeys is the sole 3-4 token.
        // Coin.cpp:1203-1206: first-time adventure mLevel 24/34/44 play SOUND_TAP2 only, so the
        // taco (COIN_TACO, level 34 first-time) also has no SOUND_SEEDLIFT.
        var collectingKind = _levelAwardReward?.EffectiveKind ?? "seed";
        if (IsMiniGameMode)
        {
            // Coin.cpp 1207-1216: MiniGame trophy/money bag/gold sunflower fan out real collectible coins at
            // Collect() time; their age-80 auto-collect credits the wallet through ScoreCoin.
            ResolveMiniGameAwardCollection();
        }
        else if (collectingKind is "money_bag" or "trophy" or "gold_sunflower")
        {
            // R165 replay COIN_AWARD_MONEY_BAG and the standalone puzzle-page trophy / 48th
            // gold sunflower: Coin.cpp Collect fan-out, never seed-lift/tap2.
            ResolveMiniGameAwardCollection();
        }
        else
        {
            // Coin.cpp 1203-1206: first-time adventure 24/34/44 plays SOUND_TAP2 only -> the 5-4
            // WATERING_CAN first clear (44) has no seed-lift sound either (taco=34, carkeys=24).
            if (!ResumeAudioSilent && collectingKind is not ("carkeys" or "taco" or "watering_can")) Audio.PlaySfx("seedlift.ogg", -3f);
            if (!ResumeAudioSilent) Audio.PlaySfx("tap2.ogg", -6f);
        }
        StartWinMusic();
        LogResumeAction("award");
        var collectReward = _levelAwardReward ?? Definition.Reward;
        var logDestX = 400f - (collectReward?.EffectiveDropCollectCenterX ?? 25f);
        var logDestY = 200f - (collectReward?.EffectiveDropCollectCenterY ?? 35f);
        GD.Print($"LEVEL level award collected kind={_levelAwardReward?.EffectiveKind ?? "seed"} seed={_levelAwardSeedId} " +
                 $"from=({_levelAwardCollectStartX:F1},{_levelAwardCollectStartY:F1}) -> ({logDestX:F0},{logDestY:F0})");
        return true;
    }

    private void StartWinMusic()
    {
        if (_winMusicStarted)
            return;
        _winMusicStarted = true;
        // Board::FadeOutLevel 1856-1868: StopAllMusic (immediate, no fade) then FOLEY_WINMUSIC.
        if (!ResumeAudioSilent) Audio.StopMusic(0f);
        // PlayCue("win") is the one persistent SOUND_WINMUSIC path. The old extra
        // PlaySfx("winmusic.ogg", -3f) started the same OGG a second time in the SFX pool.
        Audio.PlayCue("win");
    }

    private void CompleteLevel()
    {
        if (Phase != LevelPhase.Battle)
            return;
        StartWinMusic();
        Phase = LevelPhase.Won;
        ResetScreenEffects();
        _shovelSelected = false;
        AwardScreenTicks = 0;
        // GOTY AwardScreen ctor (0x405780): normal plant awards call
        // MakeSureMusicIsPlaying(MUSIC_TUNE_ZEN_GARDEN) after the board is destroyed.
        // The pickup's FOLEY_WINMUSIC is only 4.421 s and this Phase is reached at the end
        // of the board fade (600 ticks ordinary, 500 ticks paper note), so it has already
        // ended before this tune begins.
        // The track is Reward.AwardMusic: null = paper note silent / all other awards zen_garden,
        // empty = explicitly silent (paper notes). No ordinal/level-id rule.
        // R165 MiniGame reward/music come from the dynamically selected trophy or money bag.
        // R165: AwardScreenReward keeps the dropped item (e.g. 5-10 replay money bag) apart from the
        // screen's reward record (credits note). MiniGame/Survival award drops are unchanged.
        var reward = AwardScreenReward;
        // Original only constructs AwardScreen when a new trophy is unlocked after AdventureFinished.
        // The other MiniGame outcomes return to the select page without starting Zen Garden music.
        // R165: finished-adventure replay (5-1..5-8) has NO AwardScreen -> no Zen Garden tune.
        var awardMusic = IsMiniGameMode && !MiniGameAwardScreenExpected
            ? string.Empty
            : AdventureReplaySkipsAwardScreen ? string.Empty
            : reward?.EffectiveAwardMusic ?? string.Empty;
        if (!ResumeAudioSilent)
        {
            if (!string.IsNullOrWhiteSpace(awardMusic))
                Audio.PlayAwardMusic(awardMusic, 0f, 0f);
            else if (reward != null)
                Audio.StopMusic(0f); // AwardScreen ctor: IsPaperNote() => StopAllMusic (no Zen Garden).
            if (reward?.IsPaperAward == true)
                Audio.PlayCue("paper"); // AwardScreen ctor: PlayFoley(FOLEY_PAPER 86, pitch 0) shared board RNG.
        }
        LogPhase(Phase, "all waves cleared");
    }

    /// <summary>Test/demo hook: run the full 11000 ms source WalkIntoHouse cutscene without an actor.</summary>
    public bool StartHouseEntryForTest(int row = 2, float startX = -100f)
    {
        if (_houseEntryActive || Phase != LevelPhase.Battle)
            return false;
        _houseEntryActive = true;
        _houseEntryTicks = 0;
        ClearBoardAdvice(); // v1.0.27 C02: same Board::ZombiesWon ClearAdvice as BeginHouseEntry
        _houseEntryShakeRng = _rng.Clone();
        _houseEntryShakeX = 0f;
        _houseEntryShakeY = 0f;
        _houseEntryShakeDrawTicks = 0;
        _houseEntryRow = 2;             // WalkIntoHouse forces row 2 / y 290
        _houseEntryHandle = 0;
        _houseEntryStartX = startX;
        _boardShiftX = 0f;
        _houseEntryChompCount = 0;
        _houseEntryScreamPlayed = false;
        _selectedCard = -1;
        _shovelSelected = false;
        // In real play the row's mower has already been spent before a house entry.
        if (_mowers.TryGetValue(row, out var mower))
            mower.Phase = MowerPhase.Finished;
        PlayStartZombiesWonMusic();
        GD.Print($"LEVEL house entry TEST start row={row}->2 startX={startX:F1}");
        return true;
    }

    /// <summary>
    /// CutScene::StartZombiesWon (0x43c3c0): StopAllMusic, StopAllZombieSounds, then
    /// PlaySample(SOUND_LOSEMUSIC) — once at mCutsceneTime==0 (not at 6000 ms).
    /// StopAllZombieSounds (0x413220) only stops the looping zombie songs owned by
    /// StopZombieSound (dancer / Jack-in-the-box / Digger); one-shot ambient groans are
    /// not tracked there. This runtime has no looping zombie-song voices yet, so SFX
    /// voices stay live.
    /// </summary>
    private void PlayStartZombiesWonMusic()
    {
        if (!ResumeAudioSilent) Audio.StopMusic(0f);
        Audio.PlayCue("lose");
        GD.Print("LEVEL house entry t=0 StartZombiesWon -> StopAllMusic + SOUND_LOSEMUSIC (lose)");
    }

    /// <summary>Test/demo hook: real zombie walk-in (mower already spent) to exercise BeginHouseEntry.</summary>
    public bool SpawnHouseEntryZombieForTest(float x = -99f, int row = 2)
    {
        if (Phase != LevelPhase.Battle)
            return false;
        if (_mowers.TryGetValue(row, out var mower))
            mower.Phase = MowerPhase.Finished;
        return SpawnZombieAtForTest("Z_01", x, row);
    }

    /// <summary>Test/demo hook: spawn a live zombie at a given x/row (mower/entry evidence).</summary>
    public bool SpawnZombieAtForTest(string actorId, float x, int row)
    {
        if (Phase != LevelPhase.Battle)
            return false;
        var handle = SpawnZombieActor(new ActorSpawnRequest(actorId, x, GetRowYForRow(Plan, row, x), row,
            true, false, string.Empty, Array.Empty<string>()));
        return handle.Id != 0;
    }

    /// <summary>Module test hook: place the reward packet exactly as the last zombie would.</summary>
    public bool StartLevelAwardForTest(float x, float y)
    {
        if (_levelAwardActive || Phase != LevelPhase.Battle)
            return false;
        if (Definition.Reward is not { HasDrop: true } reward)
            return false;
        BeginLevelAward(reward, x, y);
        return true;
    }

    private void LoseLevel()
    {
        if (Phase != LevelPhase.Battle)
            return;
        Phase = LevelPhase.Lost;
        LogPhase(Phase, "zombie reached the house");
        if (!ResumeAudioSilent) Audio.StopMusic(0f);
        Audio.PlayCue("lose");
    }

    /// <summary>r119: original Zombie::GetPosYBasedOnRow for an on-board spawn at mPosX=x.</summary>
    private static float GetRowYForRow(LevelPlan plan, int row, float zombiePosX = 0f) =>
        BoardGeometry.GetZombiePosYBasedOnRow(zombiePosX, row, plan.Terrain);
}
