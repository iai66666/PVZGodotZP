using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.Simulation;

namespace PVZGodotZP.Level;

/// <summary>1-1 原版教程状态：PICK_UP → PLANT → REFRESH → COMPLETED。</summary>
public enum LevelTutorialStage
{
    None,
    PickUp,
    Plant,
    Refresh,
    Completed,
}

/// <summary>
/// 原版 LawnMower 状态机（FUN_00458000 / FUN_004586E0）：
/// 0 入场滚动 -160 → -21（250 ms = 25 个 100 Hz Step，smoothstep 调用两次）；1 待机（reanim 不推进）；
/// 2 触发后向右 3.33 px/tick 滚动并以 anim_normal 轮子动画辗压同行僵尸；
/// 3 越过 x=800 后隐藏（原版 FUN_00458D10）。
/// </summary>
public enum MowerPhase
{
    Hidden,
    Intro,
    Idle,
    Running,
    Finished,
    /// <summary>R163 LawnMowerState::MOWER_SQUISHED (boss fireball only): 500-tick
    /// mSquishedCounter then Die(); inert, not a mower-loss protection event.</summary>
    Squished,
}

/// <summary>r116: original LawnMower::MowerHeight for the pool cleaner (LAWNMOWER_POOL).</summary>
public enum PoolMowerHeight
{
    Land = 0,
    DownToPool = 1,
    InPool = 2,
    UpToLand = 3,
}

/// <summary>
/// LevelScene 的唯一时间线/阶段机。Intro(街道相机) → 可选选卡(等待) → LawnLay(铺草+推车/卡槽入场)
/// → 可选 ReadySetPlant → Battle。相机/铺草/音乐/音效全部由 LevelDefinition v3 驱动，不按关卡 id 分支。
///
/// 预览 Actor 与战斗 Actor 走同一个 <see cref="IActorSceneBridge"/>：intro 生成时 AiEnabled=false、
/// idle；intro 结束按数据移除或启用 AI。投射物池与伤害回调归 LevelScene（本类只发请求）。
/// </summary>
public sealed partial class LevelRuntime : IActorSceneHost
{
    /// <summary>r111: number of fixed 100 Hz ticks really executed by LevelRuntime.Advance.</summary>
    public static event Action<int>? SimulationTicksAdvanced;

    private readonly SimClock _clock = new();
    private readonly Mt19937 _rng;
    private readonly uint _seed;
    // r41/B17: original Board::InitLevel → PickZombieWaves (0x4092e0) fills the whole
    // mZombiesInWave[wave] table once before any battle RNG draw. SpawnWave only reads this.
    private IReadOnlyList<IReadOnlyList<int>> _waveZombiePlan; // R165: survival recomposes it per stage
    // r160: effective wave schedule for this run: Plan.Waves normally; an AdventureFinished
    // profile with Level >= ZOMBIE_YETI.StartingLevel on a Stormy Stage replays the source
    // 30-wave schedule (index 15 Yeti). Runtime readers use this field; Plan.Waves stays the
    // immutable interpreter output.
    private LevelWaveSchedule _waveSchedule;
    // r160: Board::mKilledYeti (Zombie::DropLoot 7290-7293 sets it for a defeated Yeti).
    private bool _killedYeti;
    private readonly List<ActorSceneHandle> _previewHandles = new();
    private readonly List<ActorProjectileRequest> _projectileRequests = new();
    private readonly List<ActorSceneEvent> _actorEvents = new();
    private readonly List<string> _phaseLog = new();
    private readonly LevelSceneMath.CameraTrack? _cameraTrack;
    // R165: non-readonly so the survival repick cutscene can recompute source timings
    // (IsSurvivalRepick: no sod/graves/mower; ReadySetPlant still 1830; fog recalculated).
    private int _introEndTick;
    private int _sodStartTick;
    private int _sodEndTick;
    private int _lawnEndTick;
    private int _readyStartTick;
    // v1.0.23: effective ReadySetPlant gate (1051 first-time adventure levels 1/2 have mReady=0).
    private bool _readySetPlantActive;
    private int _battleStartTick;
    private bool _previewSpawned;
    private bool _previewRemoved;
    private bool _previewFadeTriggered;
    private bool _battleMusicStarted;
    private bool _readyCuePlayed;
    private bool _sodFoleyPlayed;
    private bool _sodFoleyStopped;
    private string _houseLabel = string.Empty;
    // r41: seed choosing is a CutScene freeze checkpoint (source-r41 / critic B01).
    // Intro holds the street-preview camera at TimelineTick=4250 while Phase==Chooser;
    // Let's Rock resumes the SAME cutscene timeline (pan-left 4500..6000, bank 4750..6000,
    // sod/mower at their existing absolute ticks) instead of starting a second animation.
    private bool _chooserConfirmed;
    private int _chooserConfirmTick = -1;

    public LevelRuntime(
        GameData data,
        LevelDefinition definition,
        LevelPlan plan,
        LevelAssets assets,
        LevelAudioBridge audio,
        IActorSceneBridge bridge,
        Node2D entityLayer,
        uint seed = 20261213,
        string playerName = "Player",
        bool deferStartupAudio = false,
        SeedChooserProfile? chooserProfile = null,
        SeedChooserPolicyKind? chooserPolicy = null,
        int walletCoins = 0,
        int purchases = 0,
        long coinsEarnedTotal = 0,
        LevelDaveResumeBinding? daveResume = null,
        bool poolCleanerOwned = false,
        int rakeCharges = 0,
        bool sawYeti = false,
        bool roofCleanerOwned = false,
        bool miniGamePreviouslyBeaten = false,
        bool miniGameAdventureFinished = false,
        int miniGameTotalTrophiesBefore = 0,
        int miniGamePageTrophiesBefore = 0,
        bool survivalPreviouslyBeaten = false,
        int survivalTrophiesBefore = 0,
        bool survivalAdventureFinished = false,
        int survivalPageTrophiesBefore = 0,
        bool vasebreakerPreviouslyBeaten = false,
        int survivalPlayerId = 0,
        bool izombiePreviouslyBeaten = false,
        bool firstAidPurchased = false)
    {
        PoolCleanerOwned = poolCleanerOwned;
        RoofCleanerOwned = roofCleanerOwned;
        FirstAidPurchased = firstAidPurchased;
        SawYetiBeforePick = sawYeti;
        _deferResumeAudio = deferStartupAudio;
        Data = data;
        Definition = definition;
        Plan = plan;
        _miniGamePreviouslyBeatenAtStart = miniGamePreviouslyBeaten;
        _miniGameAdventureFinishedAtStart = miniGameAdventureFinished || chooserProfile?.AdventureFinished == true;
        _miniGameTotalTrophiesBefore = Math.Max(0, miniGameTotalTrophiesBefore);
        _miniGamePageTrophiesBefore = Math.Max(0, miniGamePageTrophiesBefore);
        _survivalPreviouslyBeatenAtStart = survivalPreviouslyBeaten;
        _survivalTrophiesBeforeAtStart = Math.Max(0, survivalTrophiesBefore);
        _survivalAdventureFinishedAtStart = survivalAdventureFinished || chooserProfile?.AdventureFinished == true;
        _survivalPageTrophiesBeforeAtStart = Math.Max(0, survivalPageTrophiesBefore);
        _vasebreakerPreviouslyBeatenAtStart = vasebreakerPreviouslyBeaten;
        _izombiePreviouslyBeatenAtStart = izombiePreviouslyBeaten;
        _izombieCanSpawnYetis = chooserProfile is { } izYetiProfile &&
            StormyNightRules.CanSpawnYetis(izYetiProfile.AdventureFinished, izYetiProfile.Level);
        _survivalPlayerId = survivalPlayerId;
        // r141 Round8: profile.StorePurchases["RAKE"] (0..3 charges) feeds Board::PlaceRake on
        // EVERY level, not only ScaryPotter; Board::PlaceRake 1564-1614 consumes one charge
        // when CutScene::PlaceLawnItems calls it. Non-RAKE levels capture 0 (WhenWritingDefault).
        _scaryPotterRakeChargesAtStart = Math.Max(0, rakeCharges);
        _scaryPotterRakeCharges = _scaryPotterRakeChargesAtStart;
        Assets = assets;
        Audio = audio;
        Bridge = bridge;
        // R75 REVIEW13-VIS-02: runtime is the single owner of tick-order mode. Every fresh
        // LevelRuntime starts source plants-first (field initializer true) and must reset the
        // possibly reused shared bridge flag to that default. RebuildActorsAndRuntime creates
        // a new runtime over the same bridge; without this, a late-failed legacy replay left
        // PreserveLegacyInsertionTickOrder=true while the new runtime reported true (leak).
        if (Bridge is ActorSceneBridge freshOrderBridge)
            freshOrderBridge.PreserveLegacyInsertionTickOrder = !_plantsFirstTickOrder;
        _entityLayerForFx = entityLayer;
        _seed = seed;
        _rng = new Mt19937(seed);
        // r66: persisted wallet snapshot + slot-upgrade tier loaded with the profile. These
        // survive InitializeBattle; only per-battle coin lists/counters reset there.
        InitializeCoinRuntime(walletCoins, purchases, coinsEarnedTotal);
        // r44 / R43A-02b,c: AudioDirector Foley variant/pitch draws and its <10 update
        // replay guard consume THIS shared board generator and the monotonic 100 Hz Tick
        // (local 0x515188 call 0x5af400, 0x515262/PlayZombieAppearSound 0x5af410, 0x514fe0).
        Audio.BindBoardRandom(_rng, () => Tick);
        // r45: silent until the ready cue / after a successful resume replay. Foley cues still
        // consume the shared board RNG while muted (LevelAudioBridge.PlayCue -> audible:false).
        Audio.SetOutputSilent(deferStartupAudio);
        // Board::InitLevel → PickBackground creates gravestones before InitZombieWaves →
        // PickZombieWaves. Only levels with graves consume these draws (day levels: zero draws).
        InitializeGraves(chooserProfile);
        // r41/B17: compose the complete wave table on the fresh board RNG as the first consumer,
        // exactly where original InitLevel→InitZombieWaves→PickZombieWaves runs (before CutScene
        // preview placement, sky-sun countdown and all battle draws). Composition is never
        // interleaved with spawn row/x/threshold/countdown RNG again.
        // whack_a_zombie never consumes normal point budgets (2-5 ships waves as an empty
        // count/first-countdown carrier only): its spawning lives in LevelRuntime.Whack.cs.
        var waveSchedule = Plan.Waves;
        // B29: 1051 Board::InitZombieWaves 1223 calls PickZombieWaves for Whack too (12 challenge
        // waves; the composed table is unused by WhackAZombieSpawning but its weighted picks are
        // part of the shared RNG stream). Adventure 2-5 still ships an 8-wave carrier with no
        // budgets; that legacy path stays empty until the adventure data gets the same table.
        var whackWaveTableReady = waveSchedule.Mode == WaveMode.Points &&
            (waveSchedule.Points?.Budgets.Count ?? 0) >= waveSchedule.WaveCount;
        if (WhackAZombieActive && !whackWaveTableReady)
            _waveZombiePlan = Array.Empty<IReadOnlyList<int>>();
        else if (IsSurvivalMode)
        {
            // R165 survival: stage 0 allowed pool is Normal+Cone (+Bucket for hard/endless),
            // composed on the shared board RNG before previews exactly like InitZombieWaves ->
            // PickZombieWaves. ApplySurvivalStageWaves replaces the interpreter budgets.
            ApplySurvivalStageWaves(0);
        }
        else if (IsLastStandMode)
        {
            // v1.0.21 Last Stand: PickZombieWaves on the shared board RNG before previews,
            // 10-wave stage0 with the fixed 10-type pool. Re-applied at each stage transition.
            ApplyLastStandStageWaves(0);
        }
        else
        {
            // r141 4-5: an AdventureFinished profile replays PickZombieWaves with 30 waves
            // (gZombieWaves[34]=20 → +10, replay points wave*2/5+1, flags every 10). These
            // budgets still consume the shared board RNG before ScaryPotterPopulate, so the
            // replay pot layout must come from the 30-wave schedule, not the first-time table.
            if (ScaryPotterActive && chooserProfile?.AdventureFinished == true &&
                Plan.Waves.Mode == WaveMode.Points)
                waveSchedule = WaveReplayRules.BuildFinishedAdventureSchedule(Plan.Waves, Data);
            // r160 W4 Stormy replay: Board::PickZombieWaves 611-615 (+10 waves for a
            // non-first-time adventure), 728-734 (introduced YETI only at aWave == mNumWaves/2)
            // and LawnApp::CanSpawnYetis 2423-2427. Selected by the data Stormy block and the
            // profile snapshot, never by a level-id literal. R3-D1 source order: Board.cpp
            // 1222 PickZombieWaves() reads mApp->mSawYeti (!mSawYeti guard at 728-733), and
            // only afterwards 1227 sets mApp->mSawYeti=false. So the one-shot restart carry
            // (LawnApp 1000-1008: mSawYeti=mBoard->mKilledYeti) suppresses the index15 Yeti
            // for exactly this board; it is consumed here and never consulted again.
            else if (IsStormyNight && chooserProfile is { } yetiProfile &&
                     Plan.Waves.Mode == WaveMode.Points &&
                     StormyNightRules.CanSpawnYetis(yetiProfile.AdventureFinished, yetiProfile.Level))
            {
                waveSchedule = WaveReplayRules.BuildFinishedAdventureStormySchedule(Plan.Waves, Data, sawYeti);
                YetiReplaySuppressed = sawYeti;
            }
            // R94 Board.cpp611-615/671-674: any finished-adventure adventure replay has
            // 30 waves, aWave*2/5+1 points and flags 9/19/29. The 4-5/4-10 branches above
            // retain their special pre-composition needs; this generic branch covers 5-2
            // (introduced=-1) without touching the introduced-BUNGEE 5-1 boundary.
            // R165: finished-adventure replay for W5 (5-1..5-10 opt-in via finishedAdventureReplaySchedule).
            // Board::PickZombieWaves replay: +10 waves, aWave*2/5+1 points, flags every 10; the
            // introduced zombie is added at N/2 + final (5-1 BUNGEE 20 waves, 5-3 LADDER, 5-6
            // CATAPULT, 5-8 GARGANTUAR 30 waves), 5-5 BungeeBlitz flag waves carry 5 BUNGEE and
            // double points, 5-10's final wave adds GARGANTUAR beside the introduced BOSS.
            else if (chooserProfile?.AdventureFinished == true && Definition.FinishedAdventureReplaySchedule &&
                     !Plan.IsMinigame && string.Equals(Plan.Handler, "adventure", StringComparison.OrdinalIgnoreCase) &&
                     Plan.Waves.Mode == WaveMode.Points)
                waveSchedule = WaveReplayRules.BuildFinishedAdventureSchedule(Plan.Waves, Data,
                    bungeeBlitz: Definition.BungeeBlitz is { Enabled: true },
                    finalBossLevel: Definition.Boss is { Enabled: true });
        _waveZombiePlan = WaveBudgetComposer.ComposeSchedule(waveSchedule, Data, _rng,
            Definition.Waves.Points?.IgnoreValueAndFirstAllowedGate == true);
        }
        _waveSchedule = waveSchedule;
        GD.Print($"LEVEL wave plan pregenerated seed={_seed} mode={waveSchedule.Mode} " +
                 $"waves={_waveZombiePlan.Count} counts=[{string.Join(",", _waveZombiePlan.Select(wave => wave.Count))}]");
        // 通用铲子能力：1-4 奖励写入 profile.Unlocks 的 SHOVEL token（无关卡 id 分支）。
        _shovelUnlocked = ShovelPolicy.HasShovelUnlock(chooserProfile?.Unlocks);
        InitializeModes();
        // r141 Board::InitLevel -> Challenge::InitLevel -> ScaryPotterPopulate (stage 0) runs
        // after InitZombieWaves (the composed wave table above) and before CutScene previews.
        InitializeScaryPotterLevel();
        // v1.0.21 Board::InitLevel -> Challenge::InitLevel Raining Seeds (counter 100 + FOLEY_RAIN)
        // runs in the same InitLevel window before the stormy branch.
        InitializeRainingSeedsLevel();
        // r141 Board::InitLevel → Challenge::InitLevel (stormy FLASH_2/100 + FOLEY_RAIN) runs
        // after the composed wave table and before CutScene preview placement.
        InitializeStormyNightLevel();
        // 选卡策略（默认 unlock-count；可切 first-time）：由存档快照在运行时派生，
        // 不再读取静态 chooser.enabled。未提供存档快照时保留原静态 seedBank 回退（Core 测试用）。
        // v1.0.21 Raining Seeds needs the player profile (GetSeedsAvailable / HasSeedType) even
        // though its board has no seed chooser.
        if (!UsesSeedChooser && RainingSeedsActive)
            _chooserProfileSnapshot = BuildEffectiveChooserProfile(chooserProfile);
        if (UsesSeedChooser)
        {
            // r70: keep an owned copy of the profile inputs so a live Dave YES that is
            // persisted mid-intro can re-evaluate the same chooser gate immediately.
            _chooserPolicyOverride = chooserPolicy;
            _chooserProfileSnapshot = BuildEffectiveChooserProfile(chooserProfile);
            // R98 cleanup: one Evaluate per chooser construction (R97 draft had a duplicate identical call).
            _chooserDecision = _chooserProfileSnapshot != null
                ? SeedChooserPolicy.Evaluate(data, definition, _chooserProfileSnapshot, chooserPolicy)
                : SeedChooserPolicy.LegacyDecision(data, definition, plan);
            _autoCardSeedIds = _chooserDecision is { ShowChooser: false }
                ? _chooserDecision.AutoSeeds
                : _chooserDecision == null
                    ? plan.Cards.Select(card => card.SeedId).ToArray()
                    : Array.Empty<string>();
        }
        else
        {
            _chooserDecision = null;
            // Fixed/locked seed banks (e.g. whack_a_zombie's 3 cards) never show a chooser but
            // still bring their planned cards; conveyor keeps building its belt at runtime.
            _autoCardSeedIds = plan.CardSelection == CardSelectionMode.Locked
                ? plan.Cards.Select(card => card.SeedId).ToArray()
                : Array.Empty<string>();
            GD.Print($"LEVEL mode skips seed chooser board={_boardMode.Id} conveyor={_conveyor != null} lockedCards=[{string.Join(",", _autoCardSeedIds)}]");
        }
        if (_chooserDecision != null)
        {
            GD.Print($"LEVEL chooser decision policy={_chooserDecision.PolicyName} show={_chooserDecision.ShowChooser} " +
                     $"available={_chooserDecision.AvailableCount} cap={_chooserDecision.EffectiveCapacity} " +
                     $"baseCap={_chooserDecision.BaseCapacity} purchases={_chooserDecision.Purchases} " +
                     $"required={_chooserDecision.Required} retailAvailable={_chooserDecision.RetailSeedsAvailable} " +
                     $"pool=[{string.Join(",", _chooserDecision.Pool)}] auto=[{string.Join(",", _autoCardSeedIds)}] " +
                     $"reason={_chooserDecision.Reason}");
        }
        Bridge.Initialize(entityLayer, this);
        // v1.0.28 Board::InitLevel -> Challenge::InitLevel -> IZombieInitLevel (after the
        // 40-wave PickZombieWaves RNG above). Spawns plants through the bridge, so it must run
        // after Bridge.Initialize; no RNG consumer sits between the wave composition and here.
        InitializeIZombieLevel();
        // r67: select the Dave variant from the live profile snapshot BEFORE timeline-derived
        // fields are computed; an active script shifts every cutscene boundary by mCrazyDaveTime
        // (2500) exactly like CutScene::AnimateBoard (base + aShift).
        InitializeDave(chooserProfile, playerName, daveResume);

        var intro = definition.Intro;
        _cameraTrack = intro?.Camera.Keyframes is { Count: > 0 } keyframes
            ? new LevelSceneMath.CameraTrack(keyframes, intro.Camera.Easing)
            : null;
        _introEndTick = (_cameraTrack?.LastTick ?? 0) + _daveShiftTicks;
        var lawn = definition.Lawn;
        _sodStartTick = lawn?.SodRoll != null ? lawn.SodRoll.StartTick + _daveShiftTicks : _introEndTick;
        _sodEndTick = lawn?.SodRoll != null ? lawn.SodRoll.EndTick + _daveShiftTicks : _sodStartTick;
        var hasSod = lawn?.SodRoll != null && _sodEndTick > _sodStartTick;
        // Source CutScene total = intro (6000) + mower entry (mLawnMowerTime=550) + sodTime
        // (2000 on first-time 1-1/1-2/1-4, 0 on 1-3). Timed data sodRoll is 6000..8000,
        // so ReadyStart = max(introEnd, sodEnd) + graveRevealTicks + mowerEntryTicks.
        // Night cutscene: intro 6000 → graves 1000 (graves.revealTicks) → mower 550 → ready 1830.
        var mowerEntryTicks = lawn is null ? 0 : Math.Max(0, lawn.MowerEntryTicks);
        var graveRevealTicks = _graves.Count > 0 ? Math.Max(0, Plan.GraveRevealTicks) : 0;
        // r141 CutScene.cpp 837-844: mFogTime = TimeFogRollIn - mSodTime - mLawnMowerTime
        // - TimeReadySetPlantStart + 2000 when StageHasFog (0 otherwise). It is added to
        // aTimeReadySetPlant (1286) and aTimeStart (1419), i.e. ReadySetPlantStart/BattleStart
        // move later by mFogTime, while aTimeFogRollIn (1251) does NOT include it.
        // Fog levels have mSodTime 0 (only first-time adventure levels 1/2/4 roll sod, 679-688),
        // so with the 550 mower entry mFogTime = 1400; ReadyStart 7950, BattleStart 9780
        // (+ DaveShift 2500 -> 10450 / 12280). Data override: fog.fogTimeTicks.
        var sodTicks = hasSod ? _sodEndTick - _sodStartTick : 0;
        _fogShiftTicks = StageHasFog
            ? Plan.Fog!.FogTimeTicksOverride ?? FogRules.FogTimeTicks(sodTicks, mowerEntryTicks)
            : 0;
        var graveRevealStart = hasSod ? Math.Max(_introEndTick, _sodEndTick) : _introEndTick;
        ConfigureGraveReveal(graveRevealStart, graveRevealTicks);
        _lawnEndTick = (hasSod ? Math.Max(_introEndTick, _sodEndTick) : _introEndTick) +
                        graveRevealTicks + mowerEntryTicks + _fogShiftTicks;
        // R165 B3 CutScene.cpp 848/1270-1287/1419: final boss mBossTime=4000 is added after
        // the mower segment and before ReadySetPlant. PlayBossEnter fires at the OLD lawn end
        // (TimeReadySetPlantStart + mLawnMowerTime + mCrazyDaveTime), then 4000 of boss entrance.
        _bossIntroTicks = IsBossLevelActive ? BossIntroTimeTicks : 0;
        _bossEnterTick = _bossIntroTicks > 0 ? _lawnEndTick : 0;
        _lawnEndTick += _bossIntroTicks;
        _readyStartTick = _lawnEndTick;
        var ready = definition.ReadySetPlant;
        // 1051 StartLevelIntro: mReadySetPlantTime = 0 for mode0 + first-time adventure + mLevel < 3
        // (1-1/1-2 data: readySetPlant.enabled=true for replay, firstAdventureEnabled=false).
        // First-run Battle therefore starts at lawn end 8550, exactly like the original 8550 total.
        _readySetPlantActive = IsReadySetPlantActive(ready, IsFirstTimeAdventureMode);
        _battleStartTick = _readyStartTick + (_readySetPlantActive ? Math.Max(1, ready!.DurationTicks) : 0);
        // r141: Board::InitLevel fog initial state (countdown=200, offset=1065-left*80) runs before
        // the cutscene, exactly like the original LawnApp -> Board::InitLevel call.
        InitializeFogForLevel(graveRevealTicks);
        _houseLabel = string.IsNullOrWhiteSpace(intro?.HouseLabel?.TextKey)
            ? string.Empty
            : assets.PlayerHouse(playerName);
        // CutScene::Update 883-885: survival's house sign is the original challenge name.
        if (IsSurvivalMode)
            _houseLabel = assets.Localization.Text(SurvivalDefinition!.NameKey, Definition.DisplayName);
        // CutScene.cpp 897-900: non-adventure scrolling cutscene uses the challenge title, not [PLAYERS_HOUSE].
        // Little Trouble is the only MiniGame variant that keeps a scrolling intro (Wallnut/Whack cancel it).
        if (IsMiniGameMode && intro?.HouseLabel is not null)
            _houseLabel = assets.Localization.Text(intro.HouseLabel.TextKey, Definition.DisplayName);

        if (IsBossLevelActive)
        {
            // v1.0.14 1051 CutScene::PlaceStreetZombies 487-492: final boss sets mPlacedZombies
            // then returns unconditionally. The stale generic streetZombies block in old
            // 5-10 data must not spawn a normal Z_01 (or consume preview RNG); the only
            // legitimate pre-battle zombie is the real Z_26 PlayBossEnter anim_enter.
            StreetPreview = null;
            StreetSlots = Array.Empty<LevelSceneMath.StreetZombieSlot>();
        }
        else if (intro?.StreetZombies is { } street)
        {
            // CutScene::PlaceStreetZombies counts the already composed mZombiesInWave table.
            // Reuse the runtime's real PickZombieWaves schedule (after grave RNG draws) instead
            // of recomposing from the raw seed, which would differ on night levels with graves.
            // r129/r144: pool previews use the original type-aware placement / large-pass rules.
            // StageHasPool() is Board.cpp 8734-8737 BACKGROUND_3_POOL || BACKGROUND_4_FOG, so
            // the shared BoardGeometry.HasPool predicate (Pool|Fog) is the only stage gate; no
            // level-id branch and no string terrain-name switch.
            var poolStage = BoardGeometry.HasPool(Plan.Terrain);
            StreetPreview = StreetPreviewInterpreter.Interpret(street, _waveSchedule, Data, _seed, _waveZombiePlan, poolStage, IsStormyNight, BungeeBlitzActive,
                IsLastStandMode ? LastStandAllowedZombieTypeIndices : null);
            if (StreetPreview.Count > 0)
            {
                // r45 / critic preview RNG: local CutScene::PlaceStreetZombies calls
                // 0x439590 per preview -> 0x4394a0 picks its grid cell -> 0x439140 runs
                // AddZombieInRow/Zombie::Initialize and then that zombie's Y/X jitter.
                // SpawnPreviewActors interleaves exactly that sequence on the shared _rng.
                StreetSlots = SpawnPreviewActors(street);
            }
            else
            {
                StreetSlots = Array.Empty<LevelSceneMath.StreetZombieSlot>();
            }
        }
        else
        {
            StreetPreview = null;
            StreetSlots = Array.Empty<LevelSceneMath.StreetZombieSlot>();
        }

        Phase = _introEndTick > 0 && intro != null ? LevelPhase.Intro
            : ChooserEnabled ? LevelPhase.Chooser
            : HasLawnLay ? LevelPhase.LawnLay
            : _readySetPlantActive ? LevelPhase.ReadySetPlant
            : LevelPhase.Battle;
        InitializeMowers();
        // r141 Round8 CutScene::PlaceLawnItems 594-612 (mPlacedLawnItems guard) calls
        // mBoard->PlaceRake() during StartLevelIntro. 4-5: StartLevelIntro 865-869 calls
        // PreloadResources (which does PlaceStreetZombies, already run above) then
        // PlaceLawnItems → InitLawnMowers/AddFlowerPots/PlaceRake; stage0 pots were populated
        // earlier by Challenge::InitLevel. Ordinary no-chooser levels reach PlaceLawnItems in
        // CutScene::Update 1384-1387 after the same place; chooser levels reach it at the
        // pan-left point / ConfirmChooser fallback (handled in Advance.cs). One guard for all.
        if (!ChooserEnabled) EnsureCutSceneRakePlaced();
        // r141: a runtime constructed directly into Battle has no intro cutscene: CutScene's
        // fast-forward block sets countdown=0 / offset=0 (CutScene.cpp 1009-1013).
        if (Phase == LevelPhase.Battle)
            SkipIntroFogRollIn();
        LogPhase(Phase, "constructor");

        if (Phase == LevelPhase.Battle)
            StartBattle();
        else
            StartPreviewMusic();
    }

    public GameData Data { get; }
    public LevelDefinition Definition { get; }
    public LevelPlan Plan { get; }
    public LevelAssets Assets { get; }
    public LevelAudioBridge Audio { get; }
    public IActorSceneBridge Bridge { get; }
    public LevelPhase Phase { get; private set; }
    /// <summary>r118: original PlayerInfo::mPurchases[STORE_ITEM_POOL_CLEANER] != 0.
    /// LawnMowerInitialize uses LAWNMOWER_POOL only when this is true; otherwise the water
    /// rows get an ordinary LawnMower (which falls into the water and dies at mPosX > 50).</summary>
    public bool PoolCleanerOwned { get; }
    /// <summary>W5: GameConfig StoreItem STORE_ITEM_ROOF_CLEANER purchased; without it a roof board
    /// has no mowers at all (Board.cpp InitLawnMowers 1616-1637).</summary>
    public bool RoofCleanerOwned { get; }
    /// <summary>v1.1.3 V113-firstaid: 1051 Board::CanPlantAt 2882 reads
    /// mApp->mPlayerInfo->mPurchases[STORE_ITEM_FIRSTAID] > 0. LevelScene passes the persisted
    /// UserProfile.StorePurchases value (FIRSTAID store item, 200 coins); never Unlocks.</summary>
    public bool FirstAidPurchased { get; }

    public int Tick { get; private set; }
    /// <summary>R103: the one authoritative logical 100Hz counter (SimClock.Tick); continues
    /// through Chooser preview-only ticks. Chooser UI uses this, not a delta accumulator.</summary>
    public int SimulationClockTick => _clock.Tick;
    /// <summary>R104: SimClock.Tick at the natural Intro→Chooser transition; chooser UI ages
    /// since slide start (25 logical ticks earlier) plus any later ticks in the same frame.</summary>
    public int ChooserEntrySimClockTick { get; private set; }
    public int TimelineTick { get; private set; }
    public int BattleTick { get; private set; }
    public uint Seed => _seed;

    // R165: private set so the survival repick cutscene can re-run CutScene::PlaceStreetZombies
    // against the newly composed stage wave table.
    public IReadOnlyList<LevelSceneMath.StreetZombieSlot> StreetSlots { get; private set; }
    public StreetPreviewPlan? StreetPreview { get; private set; }
    public IReadOnlyList<ActorSceneHandle> PreviewHandles => _previewHandles;
    public IReadOnlyList<ActorProjectileRequest> ProjectileRequests => _projectileRequests;
    public IReadOnlyList<ActorSceneEvent> ActorEvents => _actorEvents;
    public IReadOnlyList<string> PhaseLog => _phaseLog;
    public bool PreviewSpawned => _previewSpawned;
    public bool PreviewRemoved => _previewRemoved;

    public int IntroEndTick => _introEndTick;
    public int SodStartTick => _sodStartTick;
    public int SodEndTick => _sodEndTick;
    public int LawnEndTick => _lawnEndTick;
    public int ReadySetPlantStartTick => _readyStartTick;
    public int BattleStartTick => _battleStartTick;
    public bool ChooserEnabled => _chooserDecision is { ShowChooser: true };
    /// <summary>W5 M2: finished-adventure adventure replay. Source SeedChooserScreen ctor runs
    /// CrazyDavePickSeeds only for IsAdventureMode() &amp;&amp; !IsFirstTimeAdventureMode().</summary>
    public bool ChooserAdventureReplay => _chooserProfileSnapshot is { AdventureFinished: true } && !Plan.IsMinigame &&
        string.Equals(Plan.Handler, "adventure", StringComparison.OrdinalIgnoreCase);
    /// <summary>R94: source IsFirstTimeAdventureMode() for chooser warning branches (first-time
    /// mLevel11/mLevel21 specially named warnings only; finished replay/other modes use generic).</summary>
    public bool ChooserIsFirstTimeAdventure => _chooserProfileSnapshot is not { AdventureFinished: true } && !Plan.IsMinigame &&
        string.Equals(Plan.Handler, "adventure", StringComparison.OrdinalIgnoreCase);
    /// <summary>v1.1.0 M35: SeedChooserScreen::Has7Rows 1051 255-262 reads the PROFILE
    /// (HasFinishedAdventure / GATLINGPEA purchase / Twin..Gold purchases), never the chooser
    /// pool. 5 rows = 40 cells, 6 rows = 48 cells; the grid layout must use this live value.
    /// </summary>
    public bool ChooserSevenRows => SeedChooserLayout.Has7Rows(
        _chooserProfileSnapshot?.AdventureFinished == true,
        _chooserProfileSnapshot?.Unlocks);
    /// <summary>R96/R97: the ONLY place that turns a persisted/loaded chooser profile into the live
    /// runtime snapshot. W5 this milestone is first-time only (WORLD5_SCOPE); a finished profile
    /// opening an Area5 level must fall back to that level's first-run data pool / AdventureFinished=false.
    /// Used by the initial constructor AND every live rebuild (chooser-store Back, Dave upsell), so
    /// returning from SHOP cannot re-expose pool49/auto-picks or mark the chooser replay.
    /// W4/W1-W3 profiles are copied unchanged.</summary>
    private SeedChooserProfile? BuildEffectiveChooserProfile(SeedChooserProfile? profile)
    {
        if (profile == null) return null;
        // R165: W5 finished-adventure replay restored (R96 first-run fallback removed): keep the
        // real AdventureFinished flag and the profile's unlocked seeds so pool49 / Dave auto-pick /
        // replay wave schedule / replay dialogue variants are reachable again for 5-1..5-10.
        return new SeedChooserProfile
        {
            Unlocks = profile.Unlocks.ToArray(),
            AdventureFinished = profile.AdventureFinished,
            Purchases = profile.Purchases,
            Level = profile.Level,
            Coins = profile.Coins,
            DidntPurchasePacketUpgrade = profile.DidntPurchasePacketUpgrade,
        };
    }
    /// <summary>本次运行时的选卡判定（策略/池/目标张数/自动卡）；null 仅出现在旧的无存档回退路径。</summary>
    public SeedChooserDecision? ChooserDecision => _chooserDecision;
    public IReadOnlyList<string> ChooserPoolSeedIds => _chooserDecision?.Pool ?? Array.Empty<string>();
    public int ChooserRequiredCount => _chooserDecision is { ShowChooser: true } decision ? decision.Required : 0;
    /// <summary>不选卡时自动装入卡槽的植物（选卡模式为空，确认选择后走 ChooserSelected）。</summary>
    public IReadOnlyList<string> AutoCardSeedIds => _autoCardSeedIds;
    public bool ReadySetPlantEnabled => _readySetPlantActive;

    /// <summary>1051 CutScene::StartLevelIntro mReadySetPlantTime rule: 0 for first-time
    /// adventure on levels 1/2 (data.firstAdventureEnabled=false); Ready still plays on replay (
    /// AdventureFinished → firstTimeAdventure=false). Pure predicate for selftests.</summary>
    public static bool IsReadySetPlantActive(LevelReadySetPlantDefinition? ready, bool firstTimeAdventure) =>
        ready is { Enabled: true } r && (!firstTimeAdventure || r.FirstAdventureEnabled);
    public bool HasSod => Definition.Lawn?.SodRoll != null && _sodEndTick > _sodStartTick;
    /// <summary>Post-intro lawn sequence exists: a timed sod reveal and/or a mower-entry tail</summary>
    public bool HasLawnLay => _lawnEndTick > _introEndTick;
    public bool BattleMusicStarted => _battleMusicStarted;
    public bool PreviewMusicFaded => _previewFadeTriggered;
    public int HugeWaveCueCount { get; private set; }
    public int SunCollectedCount { get; private set; }
    public int SunFloatingTextCount { get; private set; }
    public int SunParticleBurstCount { get; private set; }
    public string HouseLabel => _houseLabel;
    public IReadOnlyList<string> ChooserSelected => _chooserSelected;

    private readonly List<string> _chooserSelected = new();
    // r70: refreshed in place by SyncPersistedProfileAfterDaveAnswer (same-run tier purchase).
    private SeedChooserDecision? _chooserDecision;
    private IReadOnlyList<string> _autoCardSeedIds;
    private SeedChooserProfile? _chooserProfileSnapshot;
    private SeedChooserPolicyKind? _chooserPolicyOverride;
    private readonly List<BattleCardState> _battleCards = new();
    private readonly List<SunToken> _suns = new();
    private readonly List<BattleProjectile> _projectiles = new();
    private readonly List<ActorSceneHandle> _plantHandles = new();
    private int _battleSun;
    private int _selectedCard = -1;
    // 原版 mCursorObject: 种子卡与铲子互斥；mPlantsShoveled 是 Board 的通用计数。
    private bool _shovelSelected;
    private int _plantsShoveled;
    private readonly bool _shovelUnlocked;
    private int _skySunCountdown;
    // Board::mNumSunsFallen: only sky suns (not sunflower suns / collected coins).
    private int _skySunsFallen;
    private int _waveIndex;
    // 1051 Board::mTotalSpawnedWaves (+0x5580): incremented alongside mCurrentWave at the end of
    // Board::SpawnZombieWave but NEVER reset by the continuous-challenge recycle or survival stage
    // reseed. DropLootPiece's >70 wave cutoff reads this counter, not mCurrentWave.
    private int _totalSpawnedWaves;
    private int _waveCountdown;
    private int _waveCountdownStart;
    private int _hugeWaveCountdown;
    private int _finalWaveCueCountdown;
    // BattleTick when NextWaveComing added REANIM_FINAL_WAVE (ABOVE_UI, 0,30); -1 = never.
    // The banner is a one-shot 23-frame @12fps reanim: 1.92 s = 192 x 100Hz ticks.
    private int _finalWaveBannerTick = -1;
    private int _zombieHealthWaveStart;
    private int _zombieHealthToNextWave = -1;
    private int _waveIncomingCount;
    private bool _finalWaveAnnounced;
    private readonly Dictionary<int, List<int>> _waveZombieHandles = new();
    // r109 same-wave stagger (see LevelRuntime.Waves.cs): followers already created by the bridge
    // in the wave trigger tick and waiting for their ReleaseTick to become live board actors.
    // Empty when the stagger is disabled (legacy snapshot replay / interval 0 / non-staging bridge).
    private readonly List<PendingWaveSpawn> _pendingWaveSpawns = new();
    private int _waveSpawnStaggerTicks;
    private bool _legacyWaveSpawnTiming;
    // -1 = not a snapshot replay (use Plan.Waves.SpawnStaggerTicks); >=0 = interval recorded
    // by the replayed snapshot (applied when the replay reaches Battle/InitializeBattle).
    private int _replayedWaveSpawnStaggerTicks = -1;
    // r141 review6 F-08 follow-up: true for a fresh/live runtime and snapshots captured from it
    // (the Battle transition tick also performs the first full Battle update: BattleTick=1 on
    // that tick). A legacy snapshot (missing BattleUpdateOnTransitionTick) is replayed with the
    // pre-F-08 transition-tick convention; the restored session keeps that convention so its
    // BattleTick/global Tick relationship stays the one the snapshot was captured with.
    private bool _battleUpdateOnTransitionTick = true;
    // R73 snapshot compatibility: fresh/live runtimes tick plants before zombies (source board
    // order) and capture PlantsFirstTickOrder=true. Old snapshots omit it → false = legacy
    // insertion order. ReplayMidlevelSnapshot remembers the snapshot's mode so a re-capture of
    // that resumed session serializes the same convention (and old recaptures stay byte-identical).
    private bool _plantsFirstTickOrder = true;
    public bool PlantsFirstTickOrder => _plantsFirstTickOrder;
    private readonly record struct PendingWaveSpawn(int Handle, int WaveIndex, int ReleaseTick, int OrderInWave);
    // r40: Board::PickRowForNewZombie (FUN_0040dc50) smooth 6-row array + mWaveRowGotLawnMowered.
    // Shared by every level; rebuilt in InitializeBattle (Board::Init: last=second=0, mowerWave=-100).
    private WaveRowPicker _rowPicker = null!;
    // Board::UpdateProgressMeter (source-r9 local 1.0.0.1051; GOTY Board.cpp:5447-5506):
    // the HUD meter is a continuous 0..150 counter, NOT WaveIndex/WaveCount. It only
    // starts once the first wave has spawned (mCurrentWave != 0 -> mProgressMeterWidth>0
    // -> HasProgressMeter). Flags use the extra 12px slots and a 100-tick raise counter.
    private int _progressMeterWidth;
    private int _flagRaiseCounter;
    private int _plantsPlaced;
    private int _nextSunId = 1;
    private int _nextProjectileId = 1;
    private List<(string SeedId, int Column, int Row)>? _autoPlantPlan;
    private int _autoPlantPlanIndex;
    // v1.0.23: 1-1/1-2 tutorial runtime state moved to LevelRuntime.Tutorial.cs
    // (_tutorialState 0..8, _tutorialTimer, _tutorialArrowSlot, ...).

    // 原版 LawnMower（FUN_00458000 / FUN_004586E0 / FUN_00458A80）：
    // 每行一辆；入场 -160 → -21，待机静止，触发后 3.33 px/tick 向右并辗压同行僵尸。
    private readonly Dictionary<int, MowerRuntime> _mowers = new();
    private const float MowerSpeed = 3.33f;
    // r116 original LawnMower.cpp: LAWNMOWER_POOL moves 2.5 px/tick; StartMower sets mAnimRate=35.
    private const float MowerPoolSpeed = 2.5f;
    private const float MowerPoolAnimRateFps = 35f;
    // Source CutScene: each mower rolls in for 250 ms = 25 x 100 Hz Steps (not 1000 ms);
    // start ticks 8150/8200/8250 for 1-2 rows3/2/1 -> Idle 8400/8450/8500 before Battle8550.
    private const int MowerIntroTicks = 25;
    private const float MowerIntroFrom = -160f;
    private const float MowerIntroTo = -21f;
    private const float MowerRightBoundary = 800f;
    // FUN_004586E0 / GetLawnMowerAttackRect: Rect(mPosX, mPosY, 50, 80) vs Zombie::GetZombieRect
    // (mZombieRect = Rect(36, 0, 42, 115) for Z_01, bodyY=0): positive overlap only.
    private const float MowerAttackWidth = 50f;
    private const float MowerAttackHeight = 80f;
    private const float MowerYOffset = 23f; // mPosY = GetPosYBasedOnRow(mPosX+40,row) + 23

    // source-r8（local 1.0.0.1051 机器码 0x43c476..0x43c62b 重新校准，Ghidra 的旧 int* 指针
    // 算术把常量显示成 -100/-225，实际字节偏移是 -0x190/-0x384）：Board::ZombiesWon →
    // CutScene::StartZombiesWon/UpdateZombiesWon。普通僵尸 mPosX<=-100 且 mHasHead 才触发
    // （Zombie_CheckForBoardEdge 0x52b280）；mCutsceneTime 单位 ms，每 100Hz tick +10，总 11000 ms：
    //   t==0           StopAllMusic + StopAllZombieSounds + SOUND_LOSEMUSIC，菜单隐藏；
    //   1500<t<=3500   Board 右移 0→220（CalcPosition EASE_IN_OUT）露房子；
    //   t==5100, 5600  两次严格相等 PlayFoley(FOLEY_CHOMP)：[0x6aa284]-0x384 / -0x190，
    //                  [0x6aa284]=[0x6a5004]+2500=3500+2500=6000；
    //   t==6000        创建 ZombiesWon reanim @x=-220, rate=12, PLAY_ONCE_AND_HOLD, fullscreen
    //                  染黑，随后 PlayFoley(FOLEY_SCREAM)（eax=0x55）；
    //   t==7000/8000   SetShakeOverride;
    //   t==11000       SetFramesForLayer(anim_screen) + GameOverDialog。
    // 僵尸不换专用动画：WalkIntoHouse 强制 row2/y290 并继续 anim_walk。
    private bool _houseEntryActive;
    private int _houseEntryTicks; // mCutsceneTime: ms (10 per 100Hz Step)
    private int _houseEntryRow = -1;
    private int _houseEntryHandle;
    private float _houseEntryStartX = -100f;
    private float _boardShiftX;
    private int _houseEntryChompCount;
    private bool _houseEntryScreamPlayed;
    private const int HouseEntryPanStartMs = 1500;
    private const int HouseEntryPanEndMs = 3500;
    private const int HouseEntryChomp1Ms = 5100; // 6000 - 0x384 (900)
    private const int HouseEntryChomp2Ms = 5600; // 6000 - 0x190 (400)
    private const int HouseEntryScreamMs = 6000;
    private const int HouseEntryShakeStartMs = 7000;
    private const int HouseEntryShakeEndMs = 8000;
    private const int HouseEntryScreenMs = 11000;
    private const int HouseEntryLoseTick = HouseEntryScreenMs;
    private const float HouseEntryBoardOffset = 220f;
    private const float ZombieBoardEdgeX = -100f; // Zombie::CheckForBoardEdge ordinary zombie
    private const float HouseEntryWalkPixelsPerMs = 0.03f; // 0.3 px per 100Hz tick
    // Zombie::CheckForBoardEdge (source-r8 0x52b280): only a zombie with mHasHead!=0 starts
    // ZombiesWon. A headless zombie (mHasHead==0) does NOT trigger the loss cutscene; once
    // mX <= edge+70 it takes TakeDamage(1800, 9) instead. ActorSnapshot carries no head
    // flag, so the bridge's HeadDropped scene event records the handle here.
    private const float ZombieHeadlessEdgeDamageRange = 70f;
    private readonly HashSet<int> _headDroppedHandles = new();

    // Level award (CoinType::COIN_FINAL_SEED_PACKET): the new-plant packet is thrown
    // by the last zombie, falls on the lawn and is clicked; it then flies to the
    // screen middle while growing to 2x before the AwardScreen appears.
    private bool _levelAwardActive;
    private bool _levelAwardLanded;
    private bool _levelAwardCollecting;
    private bool _winMusicStarted;
    private string _levelAwardSeedId = string.Empty;
    private LevelRewardDefinition? _levelAwardReward;
    private float _levelAwardX;
    private float _levelAwardY;
    private float _levelAwardVelX;
    private float _levelAwardVelY;
    private float _levelAwardGroundY;
    private float _levelAwardScale = 1f;
    private int _levelAwardAge;
    private int _levelAwardLandedTicks;
    private int _levelAwardCollectTicks;
    // Board::FadeOutLevel timing comes from the reward kind: paper-note black fades last 500 ticks,
    // ordinary white fades 600. Both spend the final 200 ticks fading in the curtain.
    private int _levelAwardFadeTotal = 600;
    private float _levelAwardCollectStartX;
    private float _levelAwardCollectStartY;
    private float _lastZombieX = 400f;
    private float _lastZombieY = 240f;

    public int Sun => _battleSun;
    /// <summary>
    /// v1.1.3 v113-suncarry: 1051 Board::mSunMoney is created once in Board::Board 1386-1402 and
    /// is neither reset by Board::InitSurvivalStage 1277-1304 nor Board::StartLevel 1684-1706.
    /// SeedBank::Draw SeedPacket.cpp 962-972 draws max(mSunMoney,0) with the same value in the
    /// chooser preview bank, the pan-left/LawnLay/Ready bank and the battle HUD. The port only
    /// seeds _battleSun when InitializeBattle runs (battle start), so before the first battle
    /// the displayed bank value is the level's startingSun; from a survival stage>0 onward it is
    /// the carried _battleSun in every phase (Intro/Chooser/LawnLay/ReadySetPlant/Battle/Won).
    /// </summary>
    public static int ResolveSeedBankDisplaySun(LevelPhase phase, bool isSurvivalMode, int survivalStage,
        int battleSun, int startingSun) =>
        phase == LevelPhase.Battle || (isSurvivalMode && survivalStage > 0) ? battleSun : startingSun;
    /// <summary>True displayed bank sun (SeedBank::Draw mSunMoney) for HUD/preview draws.</summary>
    public int SeedBankDisplaySun => ResolveSeedBankDisplaySun(Phase, IsSurvivalMode, _survivalStage, _battleSun, Plan.StartingSun);
    /// <summary>Board::CountSunBeingCollected: sun already picked up and flying to the bank.</summary>
    public int SunBeingCollected
    {
        get
        {
            var sum = 0;
            foreach (var sun in _suns)
                if (sun.Collected)
                    sum += sun.Value;
            return sum;
        }
    }
    /// <summary>Board::CanTakeSunMoney input: banked sun + CountSunBeingCollected().</summary>
    public int SpendableSun => _battleSun + SunBeingCollected;
    public IReadOnlyList<BattleCardState> BattleCards => _battleCards;
    public IReadOnlyList<SunToken> Suns => _suns;
    /// <summary>Number of natural sky suns that have fallen this battle (original mNumSunsFallen).</summary>
    public int SkySunsFallen => _skySunsFallen;
    /// <summary>Ticks until the next sky sun drop (mSunCountDown after the last spawn).</summary>
    public int SkySunCountdown => _skySunCountdown;
    public IReadOnlyList<BattleProjectile> Projectiles => _projectiles;
    public int SelectedCard => _selectedCard;
    /// <summary>光标是否正持有铲子（原版 CURSOR_TYPE_SHOVEL）。</summary>
    public bool ShovelSelected => _shovelSelected;
    /// <summary>关卡数据 presentation.showShovel：本关是否允许铲子（通用开关）。</summary>
    public bool ShovelEnabled => Definition.Presentation?.ShowShovel == true;
    /// <summary>存档 Unlocks 是否含 SHOVEL 能力（1-4 奖励解锁）。</summary>
    public bool ShovelUnlocked => _shovelUnlocked;
    /// <summary>presentation.shovelAccess：unlock（默认需 token）/ always（只看关卡开关；原版 1-5 首通显式显示）。</summary>
    public string ShovelAccess =>
        string.IsNullOrWhiteSpace(Definition.Presentation?.ShovelAccess)
            ? ShovelPolicy.AccessUnlock
            : Definition.Presentation!.ShovelAccess;
    /// <summary>
    /// 原版 CutScene::ShowShovel 的 HUD 显示条件在本项目的通用化：
    /// 关卡允许铲子 &&（shovelAccess=always 或已从 1-4 奖励写入存档能力 SHOVEL），不按关卡 id 特判。
    /// </summary>
    public bool ShovelAvailable => ShovelPolicy.IsAvailable(ShovelEnabled, ShovelAccess, _shovelUnlocked);
    /// <summary>原版 Board::mPlantsShoveled：本局已用铲子挖掉的植物数。</summary>
    public int PlantsShoveled => _plantsShoveled;
    public int PlantsPlaced => _plantsPlaced;
    public int WaveIndex => _waveIndex;
    /// <summary>Board::mTotalSpawnedWaves: total waves spawned on this board (never reset by
    /// continuous-challenge saturation or survival stage transitions).</summary>
    public int TotalSpawnedWaves => _totalSpawnedWaves;
    public int WaveCount => _waveSchedule.WaveCount;
    /// <summary>Effective wave schedule for this run (Plan.Waves, or the 30-wave Stormy replay).</summary>
    public LevelWaveSchedule WaveSchedule => _waveSchedule;
    /// <summary>Board::mKilledYeti: a Yeti DropLoot happened in this board (source 7290-7293).</summary>
    public bool KilledYeti => _killedYeti;
    /// <summary>r160 R3-D1: LawnApp::mSawYeti one-shot input for PickZombieWaves. Set from the
    /// previous board's mKilledYeti by the restart action (LawnApp 1000-1008 / NewOptionsDialog
    /// 374-381); Board::InitZombieWaves 1222 picks waves BEFORE 1227 clears it. Diagnostic only:
    /// the schedule/preview are the authoritative result of this board's one-shot read.</summary>
    public bool SawYetiBeforePick { get; }
    /// <summary>True when a Stormy replay board skipped the index15 YETI because the restart carry was set.</summary>
    public bool YetiReplaySuppressed { get; private set; }
    /// <summary>Board::AddZombieInRow 2645-2648 ReportAchievement(Zombologist) for a wave-spawned
    /// Yeti on the adventure level equal to its data startingLevel (4-10); recorded once per award.</summary>
    public bool ZombologistAwarded { get; private set; }
    public int ZombologistAwardCount { get; private set; }
    /// <summary>r109: 100Hz interval between same-wave followers becoming live (0 = legacy same-tick wave).</summary>
    public int WaveSpawnStaggerTicks => _waveSpawnStaggerTicks;
    /// <summary>r109: wave followers already created (RNG/health accounted) but not yet live on the board.</summary>
    public int PendingWaveSpawnCount => _pendingWaveSpawns.Count;
    /// <summary>r41/B17: whole wave table composed at level init (original PickZombieWaves); each entry is one wave's zombie type-index list.</summary>
    public IReadOnlyList<IReadOnlyList<int>> WaveZombiePlan => _waveZombiePlan;
    public int WaveCountdown => _waveCountdown;
    /// <summary>本轮波次倒计时起点（原版 mZombieCountDownStart）；血量提前按 elapsed 判断。</summary>
    public int WaveCountdownStart => _waveCountdownStart;
    /// <summary>本波生成时的存活总血（原版 mZombieHealthWaveStart）。</summary>
    public int ZombieHealthWaveStart => _zombieHealthWaveStart;
    /// <summary>下一波提前触发阈值（原版 mZombieHealthToNextWave；-1 = 未设置）。</summary>
    public int ZombieHealthToNextWave => _zombieHealthToNextWave;
    /// <summary>Original Board::mProgressMeterWidth: continuous 0..150 HUD progress (0 = hidden).</summary>
    public int ProgressMeterWidth => _progressMeterWidth;
    /// <summary>Original Board::mFlagRaiseCounter (FLAG_RAISE_TIME=100): flag raise animation on a flag wave.</summary>
    public int FlagRaiseCounter => _flagRaiseCounter;
    /// <summary>v1.0.28 M20 / 1051 Board::ProgressMeterHasFlags 6659-6674: false for
    /// Whack-a-Zombie, Final Boss, Beghouled, Beghouled Twist, Slot Machine, Squirrel and IZombie
    /// (in addition to the 1-1 first-time rule). The old port only excluded the Boss, so the
    /// Slot Machine (40 waves, flags 9/19/29/39) and Whack (12 waves, flag 9) drew red flags that
    /// the original never draws. The final Boss still returns false (no flags on the health bar).</summary>
    public bool ProgressMeterHasFlags => !IsBossLevelActive && !SlotMachineActive && !BeghouledActive &&
        !WhackAZombieActive && !IZombieActive && _waveSchedule.Flags.Any(flag => flag);
    /// <summary>Original Board::HasProgressMeter 6636-6656: Beghouled/Twist, final Boss, Slot
    /// Machine, Squirrel and IZombie always show the meter; for everyone else mProgressMeterWidth==0
    /// hides it and IsContinuousChallenge hides it (M20: Seeing Stars is an art challenge,
    /// IsArtChallenge 2088-2097 -> IsContinuousChallenge 2076-2086, so the wave meter must never
    /// appear even after the first wave; the old port showed it once width &gt; 0).</summary>
    public bool ProgressMeterVisible => Phase == LevelPhase.Battle && (BeghouledActive || IsBossLevelActive ||
        SlotMachineActive || IZombieActive || (!SeeingStarsActive && _progressMeterWidth > 0));
    /// <summary>Original Board::GetNumWavesPerFlag: first-time adventure &lt;10 waves -> mNumWaves, else 10.</summary>
    public int ProgressMeterWavesPerFlag => WaveCount < 10 ? Math.Max(1, WaveCount) : 10;
    /// <summary>Non-zero while the original 750-tick huge-wave warning freezes the countdown.</summary>
    public int HugeWaveCountdown => _hugeWaveCountdown;
    /// <summary>True only during the huge-wave warning window (750 ticks by default, source MessageWidget duration).</summary>
    public bool HugeWaveWarningActive => Phase == LevelPhase.Battle && _hugeWaveCountdown > 0;
    /// <summary>文案 key from waves.hugeWave.warningTextKey (empty = no warning text).</summary>
    public string HugeWaveWarningTextKey => _waveSchedule.HugeWaveWarningTextKey;
    /// <summary>Number of original NextWaveComing triggers (5 ticks before each spawn).</summary>
    public int WaveIncomingCount => _waveIncomingCount;
    /// <summary>True once the original final-wave announcement fired (HUD-owned banner/sound).</summary>
    public bool FinalWaveAnnounced => _finalWaveAnnounced;
    /// <summary>Source: REANIM_FINAL_WAVE has 23 frames at 12 fps (1.9167 s = 192 ticks).</summary>
    public const int FinalWaveBannerDurationTicks = 192;
    /// <summary>Battle ticks since NextWaveComing added the FinalWave banner; -1 before it exists.</summary>
    public int FinalWaveBannerAge => _finalWaveBannerTick < 0 ? -1 : Math.Max(0, BattleTick - _finalWaveBannerTick);
    /// <summary>Visible for the one-shot FinalWave reanim during Battle (alpha reaches 0 at frame 22).</summary>
    public bool FinalWaveBannerActive =>
        Phase == LevelPhase.Battle && _finalWaveBannerTick >= 0 &&
        BattleTick - _finalWaveBannerTick < FinalWaveBannerDurationTicks;
    /// <summary>Legacy 1-1 stage view of the original numeric tutorial state (1..4).</summary>
    public LevelTutorialStage TutorialStage => _tutorialState switch
    {
        1 => LevelTutorialStage.PickUp,
        2 => LevelTutorialStage.Plant,
        3 => LevelTutorialStage.Refresh,
        4 => LevelTutorialStage.Completed,
        _ => LevelTutorialStage.None,
    };
    public string TutorialHintKey => _tutorialState switch
    {
        1 => TutorialLivePlantCount() == 0 ? "ADVICE_CLICK_SEED_PACKET" : "ADVICE_ENOUGH_SUN",
        2 => "ADVICE_CLICK_ON_GRASS",
        3 => "ADVICE_PLANTED_PEASHOOTER",
        4 => "ADVICE_ZOMBIE_ONSLAUGHT",
        _ => string.Empty,
    };
    /// <summary>任一推车已经触发（原版 mower 一旦滚出就消失，不再保护该行）。</summary>
    public bool MowerUsed => _mowers.Values.Any(mower =>
        mower.Phase is MowerPhase.Running or MowerPhase.Finished or MowerPhase.Squished);
    public bool HouseEntryActive => _houseEntryActive;
    /// <summary>CutScene mCutsceneTime in ms (0..11000).</summary>
    public int HouseEntryTicks => _houseEntryTicks;
    public int HouseEntryRow => _houseEntryRow;
    public int HouseEntryHandle => _houseEntryHandle;
    public float HouseEntryStartX => _houseEntryStartX;
    /// <summary>Board::Move x offset: 0→220 during 1500..3500 ms, then stays 220.</summary>
    public float BoardShiftX => _boardShiftX;
    /// <summary>r107: full raw CutScene board-shift distance (220). Presentation may remap it to the covered span.</summary>
    public float HouseEntryBoardShiftMax => HouseEntryBoardOffset;
    public bool HouseEntryScreenLayer => _houseEntryActive && _houseEntryTicks >= HouseEntryScreamMs;
    public bool HouseEntryShakeActive => _houseEntryActive && _houseEntryTicks is >= HouseEntryShakeStartMs and < HouseEntryShakeEndMs;
    public int HouseEntryChompCount => _houseEntryChompCount;
    public bool HouseEntryScreamPlayed => _houseEntryScreamPlayed;
    public int HouseEntryReanimFrame
    {
        get
        {
            if (!_houseEntryActive || _houseEntryTicks < HouseEntryScreamMs) return -1;
            // REANIM_ZOMBIES_WON mAnimRate=12 fps from 6000ms; 24 frames then hold until 11000ms.
            return Math.Min(23, (_houseEntryTicks - HouseEntryScreamMs) * 12 / 1000);
        }
    }
    /// <summary>mCutsceneTime>=11000: SetFramesForLayer("anim_screen") (single frame 24).</summary>
    public bool HouseEntryScreenShown => _houseEntryTicks >= HouseEntryScreenMs;
    public bool AutoDemo { get; set; }

    public bool LevelAwardActive => _levelAwardActive;
    public bool LevelAwardLanded => _levelAwardLanded;
    public bool LevelAwardCollecting => _levelAwardCollecting;
    /// <summary>v1.0.28 Board::HasLevelAwardDropped (1051 Board.cpp 5304-5308):
    /// mLevelAwardSpawned || mNextSurvivalStageCounter &gt; 0 || mBoardFadeOutCounter &gt;= 0.
    /// The port flags cover the dropped/collecting award (LevelAwardActive/Collecting), the
    /// Won phase, and the survival non-final stage clear: Zombie::TrySpawnLevelAward 7101 sets
    /// mLevelAwardSpawned=true before FadeOutLevel sets the 500-tick mNextSurvivalStageCounter.
    /// While true: plant sun production, sky suns and ambient groans stop (Plant.cpp 999,
    /// Board.cpp 5314, Zombie.cpp 4480).</summary>
    public bool HasLevelAwardDropped =>
        _levelAwardActive || _levelAwardCollecting || Phase == LevelPhase.Won ||
        (IsSurvivalMode && (_survivalNextStageCounter > 0 || _survivalFadeOutStarted || _survivalFinalAwardStarted));
    public bool LevelAwardAutoCollect { get; set; }
    public string LevelAwardSeedId => _levelAwardSeedId;
    /// <summary>当前掉落的通用 Reward 定义（kind/seed/drop/award 全部由数据派生）。</summary>
    public LevelRewardDefinition? LevelAwardReward => _levelAwardReward;
    public string LevelAwardKind => _levelAwardReward?.EffectiveKind ?? string.Empty;
    public float LevelAwardX => _levelAwardX;
    public float LevelAwardY => _levelAwardY;
    public float LevelAwardScale => _levelAwardScale;
    public int LevelAwardAge => _levelAwardAge;
    public int LevelAwardLandedTicks => _levelAwardLandedTicks;
    public int AwardScreenTicks { get; private set; }

    /// <summary>Board::DrawFadeOut: 0 until the final 200 ticks of the reward fade, then 0→1 linearly.
    /// Black/note fades end at collect tick 500 (start 300), ordinary fades at 600 (start 400).</summary>
    public float LevelAwardFadeAlpha
    {
        get
        {
            if (!_levelAwardCollecting)
                return 0f;
            var fadeStart = _levelAwardFadeTotal - 200;
            var t = Math.Clamp((_levelAwardCollectTicks - fadeStart) / 200f, 0f, 1f);
            return t; // Board::DrawFadeOut uses CURVE_LINEAR
        }
    }

    /// <summary>
    /// Sun flight endpoint in board/screen coordinates. LevelScene sets this to the
    /// SeedBank sun-icon center; the user rule is "end on the sun icon, not (15,0)".
    /// </summary>
    public Vector2 SunCollectTarget { get; set; } = new(15f, 0f);

    public int AliveZombieCount
    {
        get
        {
            if (Bridge is not IActorCombatBridge combat)
                return 0;
            return combat.CountAliveZombies();
        }
    }

    /// <summary>r54 Board::AreEnemyZombiesOnScreen equivalent: living zombies that are not
    /// mind-controlled. Win checks use this; music/hints keep counting every living zombie.</summary>
    public int AliveEnemyZombieCount
    {
        get
        {
            if (Bridge is not IActorCombatBridge combat)
                return 0;
            return combat.CountAliveZombies(enemyOnly: true);
        }
    }

    public float CameraX
    {
        get
        {
            // R165 survival repick cutscene: same CutScene track but IsScrolledLeftAtStart()==false
            // so the opening plateau is 0 instead of -BOARD_OFFSET (board starts un-scrolled).
            var cameraTrack = _survivalRepickCutscene && _survivalRepickCameraTrack != null
                ? _survivalRepickCameraTrack : _cameraTrack;
            // Chooser levels freeze TimelineTick at 4250 (camera x=380, right-shifted street
            // preview). After Let's Rock the SAME track resumes: 4250..4500 holds 380, then
            // the keyframes pan-left 4500..6000 to the lawn x=0; Battle stays at 0.
            if (cameraTrack != null && ChooserEnabled)
                return cameraTrack.Evaluate(EffectiveCutsceneTick);
            if (Phase == LevelPhase.Intro && cameraTrack != null)
                return cameraTrack.Evaluate(EffectiveCutsceneTick);
            return cameraTrack?.Evaluate(Math.Max(0, _introEndTick - _daveShiftTicks)) ?? 0f;
        }
    }

    public float BattleCameraX => Definition.Background?.CameraX ?? 0f;

    /// <summary>Camera X held at the CutScene checkpoint while choosing seeds (380 for the standard track).</summary>
    public float ChooserPreviewCameraX => _cameraTrack != null ? _cameraTrack.ChooserPreviewX : BattleCameraX;

    /// <summary>Data-derived CutScene pan-left span in 100 Hz ticks (150 for the standard track).</summary>
    public int ChooserCameraPanTicks => _cameraTrack?.ChooserPanTicks ?? 0;

    /// <summary>CutScene freezes at TimeSeedChoserSlideOnEnd (4250 ms) while choosing seeds.</summary>
    public int ChooserEntryTick =>
        _cameraTrack != null && ChooserEnabled
            ? Math.Min(SeedChooserLayout.ChooserSlideOnCutsceneEndTick + _daveShiftTicks, _introEndTick)
            : 0;

    /// <summary>Sliding panel/bank is due during Intro's 4000..4250 window so it is fully in at the freeze.</summary>
    public bool ChooserSlideOnDue =>
        ChooserEnabled && Phase == LevelPhase.Intro && _cameraTrack != null && !_chooserConfirmed &&
        EffectiveCutsceneTick >= SeedChooserLayout.ChooserSlideOnCutsceneStartTick &&
        TimelineTick < ChooserEntryTick;

    public bool ChooserConfirmed => _chooserConfirmed;

    /// <summary>
    /// True when the lawn has a timed reveal but no SodRoll reanim (first-time 1-2:
    /// sod1row static + sod3row clipped from the left). schedule only uses the SodRoll
    /// start/end ticks in that case; the "none" sentinel keeps LevelValidator's
    /// non-empty reanim rule without loading a roll animation.
    /// </summary>
    public bool HasSodRollAnimation =>
        Definition.Lawn?.SodRoll is { } roll &&
        !string.Equals(roll.Reanim, "none", StringComparison.OrdinalIgnoreCase);

    public float SodProgress
    {
        get
        {
            var lawn = Definition.Lawn;
            if (lawn == null)
                return 0f;
            // A sodded lawn without a roll timeline is already fully grown (static rows).
            if (lawn.SodRoll == null)
                return lawn.SodRows.Count > 0 || lawn.Reveals.Count > 0 ? 1f : 0f;
            if (Phase == LevelPhase.Chooser)
                return 0f;
            // Normal-level reveals can start inside the intro timeline (first-time 1-2);
            // for 1-1 SodStartTick == IntroEndTick, so this is still 0 throughout Intro.
            return LevelSceneMath.SodProgress(0, SodStartTick, SodEndTick, Math.Min(TimelineTick, SodEndTick));
        }
    }

    public bool SodRollVisible =>
        Definition.Lawn?.SodRoll != null &&
        TimelineTick >= SodStartTick && TimelineTick < SodEndTick &&
        Phase != LevelPhase.Chooser;

    /// <summary>Only run the sod-roll dirt burst for a real SodRoll with configured particles.</summary>
    public bool SodParticlesActive =>
        HasSodRollAnimation && SodRollVisible && Definition.Lawn?.Particles.Count > 0;

    public float SeedBankSlideOffsetY
    {
        get
        {
            if (ScaryPotterActive)
                return Phase is LevelPhase.Intro or LevelPhase.Chooser ? -87f : _scaryPotterSeedBankY;
            // v1.0.28 I,Zombie: IZ1's first-clear Dave intro keeps the bank off-screen; after
            // the intro it slides in 8500..8750 (port Battle ticks 0..250). IZ2..9/ENDLESS take
            // CutScene::CancelIntro's Move(10,0) so it is on screen on the first Battle tick.
            if (IZombieActive)
            {
                if (Phase is LevelPhase.Intro or LevelPhase.Chooser) return -87f;
                // IZ1 first-clear: CutScene::AnimateBoard 8500..8750 (after IntroEnd=8500 and
                // before BattleStart=9050 with the 550-tick mower entry) slides the bank in.
                // IZ2..9/ENDLESS took CancelIntro -> Move(10,0): _izombieSeedBankY is already 0.
                if (_izombieSeedBankY < 0f)
                    return Mathf.Lerp(-87f, 0f,
                        Math.Clamp((TimelineTick - _introEndTick) / 250f, 0f, 1f));
                return _izombieSeedBankY;
            }
            // v1.0.21 LawnApp::IsChallengeWithoutSeedBank + CutScene skips the seed-bank slide-in:
            // the bank (and sun counter) stays at mY=-87 for the whole Raining Seeds run.
            if (RainingSeedsActive)
                return -87f;
            // v1.0.21 Beghouled/Twist standalone: the intro is cancelled and the battle begins with
            // the (initially empty) seed bank already on screen, as after the original cutscene.
            if (BeghouledActive)
                return 0f;
            // R165 standalone Wallnut Bowling has its intro cancelled (CutScene::CancelIntro):
            // the original fast-forward calls Move(..., 0) before battle, so the conveyor bank is
            // already on screen on the first Battle tick. Without this, Intro=null would leave
            // the bank off-screen for 250 battle ticks even though waves start at tick 200.
            if (IsMiniGameMode && WallnutBowlingActive)
                return 0f;
            // R165 standalone Whack: Challenge::Update 1925-1935 keeps the bank off-screen after
            // CancelIntro (IsChallengeWithoutSeedBank) and slides it up 2 px/tick only when sun>0.
            if (IsMiniGameMode && WhackAZombieActive)
                return _miniWhackSeedBankY;
            if (Phase is LevelPhase.Intro or LevelPhase.Chooser)
                return -87f;
            // CutScene::AnimateBoard: the bank is already on screen at y=0 throughout a
            // chooser level (the chooser draws from it), so after Let's Rock the HUD bank must
            // stay at y=0; only non-chooser cutscenes slide it on after the sod (6000+ mSodTime).
            if (ChooserEnabled)
                return 0f;
            // Source CutScene: seed bank slides on at 6000 + mSodTime (1-3: 6000..6250;
            // 1-1/1-2/1-4: 8000..8250). With no timed roll SodEndTick == IntroEndTick.
            var start = SodEndTick;
            var end = start + 250;
            if (TimelineTick <= start)
                return -87f;
            if (TimelineTick >= end)
                return 0f;
            return Mathf.Lerp(-87f, 0f, (TimelineTick - start) / 250f);
        }
    }

    /// <summary>
    /// CutScene::AnimateBoard seed-bank X. Before/while choosing the bank is at mX=0; after
    /// Let's Rock the HUD bank moves to mX=10 (SEED_BANK_OFFSET_X_END) over the original
    /// 4750..6000 ms window (CURVE_EASE_OUT, 125 ticks). Non-chooser levels use the battle inset.
    /// </summary>
    public float SeedBankOffsetX
    {
        get
        {
            if (!ChooserEnabled)
                return SeedChooserLayout.SeedBankOffsetXEnd;
            if (!_chooserConfirmed)
                return SeedChooserLayout.SeedBankOffsetX;
            if (_cameraTrack != null)
                return SeedChooserLayout.BankOffsetXAtCutsceneTick(EffectiveCutsceneTick);
            // Levels without an intro camera track (non-migrated chooser fixtures): elapsed fallback.
            return SeedChooserLayout.BankOffsetXForExit(Math.Max(0, Tick - Math.Max(0, _chooserConfirmTick)));
        }
    }

    /// <summary>
    /// SeedPacket::Draw grayness from mSeedBank->mCutSceneDarken while gameScene != PLAYING:
    /// 255 until the bank right-shift starts at 4750 ms, then EASE_OUT to 128 at 6000 ms
    /// (CutScene.cpp L1170-1173; local source-r41 §3). Battle resolves normal styles.
    /// </summary>
    public int SeedBankCutsceneDarken
    {
        get
        {
            if (!ChooserEnabled || Phase == LevelPhase.Battle || !_chooserConfirmed)
                return SeedChooserLayout.BankCutSceneDarkenStart;
            if (_cameraTrack != null)
                return SeedChooserLayout.BankDarkenAtCutsceneTick(EffectiveCutsceneTick);
            return SeedChooserLayout.BankDarkenForExit(Math.Max(0, Tick - Math.Max(0, _chooserConfirmTick)));
        }
    }

    public float HouseLabelAlpha
    {
        get
        {
            var label = Definition.Intro?.HouseLabel;
            if (label == null || Phase is not (LevelPhase.Intro or LevelPhase.Chooser))
                return 0f;
            // CutScene::StartLevelIntro: no PLAYERS_HOUSE message while mCrazyDaveTime > 0.
            if (_daveShiftTicks > 0)
                return 0f;
            if (TimelineTick <= label.FadeOutTick)
                return 1f;
            var duration = Math.Max(1, label.FadeDurationTicks);
            var t = Math.Clamp((TimelineTick - label.FadeOutTick) / (float)duration, 0f, 1f);
            return 1f - t * t * (3f - 2f * t);
        }
    }

    public bool ReadyBannerVisible =>
        Phase == LevelPhase.ReadySetPlant && _readySetPlantActive;

    public bool ChooserOpen => Phase == LevelPhase.Chooser;
}
