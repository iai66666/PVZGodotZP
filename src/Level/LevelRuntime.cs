using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.Simulation;

namespace PVZGodotZP.Level;

public enum LevelPhase
{
    Intro,
    Chooser,
    LawnLay,
    ReadySetPlant,
    Battle,
    Won,
    Lost,
}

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
    private readonly SimClock _clock = new();
    private readonly Mt19937 _rng;
    private readonly uint _seed;
    // r41/B17: original Board::InitLevel → PickZombieWaves (0x4092e0) fills the whole
    // mZombiesInWave[wave] table once before any battle RNG draw. SpawnWave only reads this.
    private readonly IReadOnlyList<IReadOnlyList<int>> _waveZombiePlan;
    private readonly List<ActorSceneHandle> _previewHandles = new();
    private readonly List<ActorProjectileRequest> _projectileRequests = new();
    private readonly List<ActorSceneEvent> _actorEvents = new();
    private readonly List<string> _phaseLog = new();
    private readonly LevelSceneMath.CameraTrack? _cameraTrack;
    private readonly int _introEndTick;
    private readonly int _sodStartTick;
    private readonly int _sodEndTick;
    private readonly int _lawnEndTick;
    private readonly int _readyStartTick;
    private readonly int _battleStartTick;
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
        LevelDaveResumeBinding? daveResume = null)
    {
        _deferResumeAudio = deferStartupAudio;
        Data = data;
        Definition = definition;
        Plan = plan;
        Assets = assets;
        Audio = audio;
        Bridge = bridge;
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
        if (WhackAZombieActive)
            _waveZombiePlan = Array.Empty<IReadOnlyList<int>>();
        else
            _waveZombiePlan = WaveBudgetComposer.ComposeSchedule(Plan.Waves, Data, _rng);
        GD.Print($"LEVEL wave plan pregenerated seed={_seed} mode={Plan.Waves.Mode} " +
                 $"waves={_waveZombiePlan.Count} counts=[{string.Join(",", _waveZombiePlan.Select(wave => wave.Count))}]");
        // 通用铲子能力：1-4 奖励写入 profile.Unlocks 的 SHOVEL token（无关卡 id 分支）。
        _shovelUnlocked = ShovelPolicy.HasShovelUnlock(chooserProfile?.Unlocks);
        InitializeModes();
        // 选卡策略（默认 unlock-count；可切 first-time）：由存档快照在运行时派生，
        // 不再读取静态 chooser.enabled。未提供存档快照时保留原静态 seedBank 回退（Core 测试用）。
        if (UsesSeedChooser)
        {
            // r70: keep an owned copy of the profile inputs so a live Dave YES that is
            // persisted mid-intro can re-evaluate the same chooser gate immediately.
            _chooserPolicyOverride = chooserPolicy;
            _chooserProfileSnapshot = chooserProfile == null
                ? null
                : new SeedChooserProfile
                {
                    Unlocks = chooserProfile.Unlocks.ToArray(),
                    AdventureFinished = chooserProfile.AdventureFinished,
                    Purchases = chooserProfile.Purchases,
                    Level = chooserProfile.Level,
                    Coins = chooserProfile.Coins,
                    DidntPurchasePacketUpgrade = chooserProfile.DidntPurchasePacketUpgrade,
                };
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
        var graveRevealStart = hasSod ? Math.Max(_introEndTick, _sodEndTick) : _introEndTick;
        ConfigureGraveReveal(graveRevealStart, graveRevealTicks);
        _lawnEndTick = (hasSod ? Math.Max(_introEndTick, _sodEndTick) : _introEndTick) +
                        graveRevealTicks + mowerEntryTicks;
        _readyStartTick = _lawnEndTick;
        var ready = definition.ReadySetPlant;
        _battleStartTick = _readyStartTick + (ready is { Enabled: true } ? Math.Max(1, ready.DurationTicks) : 0);
        _houseLabel = string.IsNullOrWhiteSpace(intro?.HouseLabel?.TextKey)
            ? string.Empty
            : assets.PlayerHouse(playerName);

        if (intro?.StreetZombies is { } street)
        {
            // CutScene::PlaceStreetZombies counts the already composed mZombiesInWave table.
            // Reuse the runtime's real PickZombieWaves schedule (after grave RNG draws) instead
            // of recomposing from the raw seed, which would differ on night levels with graves.
            StreetPreview = StreetPreviewInterpreter.Interpret(street, Plan.Waves, Data, _seed, _waveZombiePlan);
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
            : ready is { Enabled: true } ? LevelPhase.ReadySetPlant
            : LevelPhase.Battle;
        InitializeMowers();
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
    public int Tick { get; private set; }
    public int TimelineTick { get; private set; }
    public int BattleTick { get; private set; }
    public uint Seed => _seed;

    public IReadOnlyList<LevelSceneMath.StreetZombieSlot> StreetSlots { get; }
    public StreetPreviewPlan? StreetPreview { get; }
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
    /// <summary>本次运行时的选卡判定（策略/池/目标张数/自动卡）；null 仅出现在旧的无存档回退路径。</summary>
    public SeedChooserDecision? ChooserDecision => _chooserDecision;
    public IReadOnlyList<string> ChooserPoolSeedIds => _chooserDecision?.Pool ?? Array.Empty<string>();
    public int ChooserRequiredCount => _chooserDecision is { ShowChooser: true } decision ? decision.Required : 0;
    /// <summary>不选卡时自动装入卡槽的植物（选卡模式为空，确认选择后走 ChooserSelected）。</summary>
    public IReadOnlyList<string> AutoCardSeedIds => _autoCardSeedIds;
    public bool ReadySetPlantEnabled => Definition.ReadySetPlant is { Enabled: true };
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
    private bool _tutorialBlocks;
    private LevelTutorialStage _tutorialStage = LevelTutorialStage.None;

    // 原版 LawnMower（FUN_00458000 / FUN_004586E0 / FUN_00458A80）：
    // 每行一辆；入场 -160 → -21，待机静止，触发后 3.33 px/tick 向右并辗压同行僵尸。
    private readonly Dictionary<int, MowerRuntime> _mowers = new();
    private const float MowerSpeed = 3.33f;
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
    public int WaveCount => Plan.Waves.WaveCount;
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
    /// <summary>Original Board::ProgressMeterHasFlags: 1-1 first-time adventure draws no flags.</summary>
    public bool ProgressMeterHasFlags => Plan.Waves.Flags.Any(flag => flag);
    /// <summary>Original Board::GetNumWavesPerFlag: first-time adventure &lt;10 waves -> mNumWaves, else 10.</summary>
    public int ProgressMeterWavesPerFlag => WaveCount < 10 ? Math.Max(1, WaveCount) : 10;
    /// <summary>Non-zero while the original 750-tick huge-wave warning freezes the countdown.</summary>
    public int HugeWaveCountdown => _hugeWaveCountdown;
    /// <summary>True only during the huge-wave warning window (750 ticks by default, source MessageWidget duration).</summary>
    public bool HugeWaveWarningActive => Phase == LevelPhase.Battle && _hugeWaveCountdown > 0;
    /// <summary>文案 key from waves.hugeWave.warningTextKey (empty = no warning text).</summary>
    public string HugeWaveWarningTextKey => Plan.Waves.HugeWaveWarningTextKey;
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
    public bool TutorialBlocksSpawning => _tutorialBlocks;
    public LevelTutorialStage TutorialStage => _tutorialStage;
    public string TutorialHintKey => _tutorialStage switch
    {
        LevelTutorialStage.PickUp => _plantsPlaced == 0
            ? "ADVICE_CLICK_PEASHOOTER"
            : "ADVICE_ENOUGH_SUN",
        LevelTutorialStage.Plant => "ADVICE_CLICK_ON_GRASS",
        LevelTutorialStage.Refresh => "ADVICE_PLANTED_PEASHOOTER",
        LevelTutorialStage.Completed => "ADVICE_ZOMBIE_ONSLAUGHT",
        _ => string.Empty,
    };
    /// <summary>任一推车已经触发（原版 mower 一旦滚出就消失，不再保护该行）。</summary>
    public bool MowerUsed => _mowers.Values.Any(mower =>
        mower.Phase is MowerPhase.Running or MowerPhase.Finished);
    public bool HouseEntryActive => _houseEntryActive;
    /// <summary>CutScene mCutsceneTime in ms (0..11000).</summary>
    public int HouseEntryTicks => _houseEntryTicks;
    public int HouseEntryRow => _houseEntryRow;
    public int HouseEntryHandle => _houseEntryHandle;
    public float HouseEntryStartX => _houseEntryStartX;
    /// <summary>Board::Move x offset: 0→220 during 1500..3500 ms, then stays 220.</summary>
    public float BoardShiftX => _boardShiftX;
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
            var count = 0;
            foreach (var snapshot in combat.SnapshotActors())
            {
                if (snapshot.IsZombie && snapshot.IsAlive)
                    count++;
            }
            return count;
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
            var count = 0;
            foreach (var snapshot in combat.SnapshotActors())
            {
                if (snapshot.IsZombie && snapshot.IsAlive && !snapshot.MindControlled)
                    count++;
            }
            return count;
        }
    }

    public float CameraX
    {
        get
        {
            // Chooser levels freeze TimelineTick at 4250 (camera x=380, right-shifted street
            // preview). After Let's Rock the SAME track resumes: 4250..4500 holds 380, then
            // the keyframes pan-left 4500..6000 to the lawn x=0; Battle stays at 0.
            if (_cameraTrack != null && ChooserEnabled)
                return _cameraTrack.Evaluate(EffectiveCutsceneTick);
            if (Phase == LevelPhase.Intro && _cameraTrack != null)
                return _cameraTrack.Evaluate(EffectiveCutsceneTick);
            return _cameraTrack?.Evaluate(Math.Max(0, _introEndTick - _daveShiftTicks)) ?? 0f;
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

    public MowerPhase MowerPhaseFor(int row) =>
        _mowers.TryGetValue(row, out var mower) ? mower.Phase : MowerPhase.Hidden;

    public bool IsMowerVisible(int row) =>
        MowerPhaseFor(row) is MowerPhase.Intro or MowerPhase.Idle or MowerPhase.Running;

    public float MowerX(int row) =>
        _mowers.TryGetValue(row, out var mower) ? mower.X : MowerIntroFrom;

    public int MowerKills(int row) => _mowers.TryGetValue(row, out var mower) ? mower.Kills : 0;
    public int MowerChompTicks(int row) => _mowers.TryGetValue(row, out var mower) ? mower.ChompTicks : 0;
    public int MowerRunTicks(int row) => _mowers.TryGetValue(row, out var mower) ? mower.RunTicks : 0;
    public float MowerLastSpeed(int row) => _mowers.TryGetValue(row, out var mower) ? mower.Speed : 0f;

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
            : 0f;

    /// <summary>当前 mAnimTime（0..1），仅供探针/自测对拍（r13）。</summary>
    public float MowerAnimTime(int row) =>
        _mowers.TryGetValue(row, out var mower) && mower.Phase == MowerPhase.Running
            ? mower.AnimTime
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
        mower.AnimTime += MowerAnimRateFps * 0.01f / MowerAnimFrameCount;
        while (mower.AnimTime >= 1f)
            mower.AnimTime -= 1f;
        mower.AnimFrame = mower.AnimTime * (MowerAnimFrameCount - 1);
    }

    private void InitializeMowers()
    {
        _mowers.Clear();
        if (!_boardMode.UsesMowers)
            return;
        foreach (var row in Plan.PlayableRows)
        {
            _mowers[row] = new MowerRuntime
            {
                Row = row,
                Phase = MowerPhase.Hidden,
                X = MowerIntroFrom,
            };
        }
    }

    /// <summary>
    /// 原版 FUN_004586E0 状态 0：mCounter/100 做两次 smoothstep，mPosX = e*139-160；
    /// counter==100 切状态 1（待机，reanim 不推进）。入场在 LawnLay/Ready 阶段就开始，
    /// 所以不能等 InitializeBattle。
    /// </summary>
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

    private void AdvanceMowerCombat(IActorCombatBridge combat)
    {
        foreach (var mower in _mowers.Values)
        {
            if (mower.Phase == MowerPhase.Idle)
            {
                // FUN_004586E0: a zombie whose GetZombieRect overlaps GetLawnMowerAttackRect
                // by >0 triggers LawnMower::MowZombie. Its READY branch is StartMower() +
                // mChompCounter = 25 + zombie->MowDown() (no early x<40 trigger).
                // READY (state==1) skips a still-living zombie whose head is gone
                // (mHasHead==0): Zombie::MowDown drops the head only at T+51. The
                // Running (state==2) branch below deliberately does NOT apply this gate.
                foreach (var snapshot in combat.SnapshotActors())
                {
                    if (snapshot.HeadDropped || snapshot.MowerSquashStarted ||
                        !MowerOverlapsZombie(mower, snapshot))
                        continue;
                    StartMower(mower, snapshot.X);
                    mower.ChompTicks = 25;
                    MowZombie(mower, snapshot, combat);
                    break;
                }
            }

            if (mower.Phase != MowerPhase.Running)
                continue;
            mower.RunTicks++;
            // FUN_004586E0: collisions are tested BEFORE the move. A running mower that
            // touches another zombie calls MowZombie's TRIGGERED branch (chomp=50).
            foreach (var snapshot in combat.SnapshotActors())
            {
                // LawnMower::Update's TRIGGERED branch skips dead/MOWERED zombies too.
                // A squash lasts 51 ticks after health has already reached zero (101 overlay
                // update calls, 2 per tick: EffectSystem auto-update + Zombie::UpdateReanim), so the
                // overlap test must use the sticky MOWERED state rather than re-triggering
                // MowZombie (which would reset ChompTicks to 50 every tick).
                if (snapshot.MowerSquashStarted || !MowerOverlapsZombie(mower, snapshot))
                    continue;
                mower.ChompTicks = 50;
                MowZombie(mower, snapshot, combat);
            }

            // FUN_004586E0: every tick after collisions, decrement chompCounter and
            // evaluate PvzpAnimateCurveFloat(50, 0, chomp, 3.33, 1.0, CURVE_BOUNCE_SLOW_MIDDLE).
            // That curve gives a real deceleration/recovery window instead of a flat 1.0 px
            // crawl: with chomp=25 the hit tick is already ~1.00 px, then it eases back to
            // 3.33 px/tick; a re-trigger (chomp=50) starts fast and decelerates through 1.0.
            var speed = MowerSpeed;
            if (mower.ChompTicks > 0)
            {
                mower.ChompTicks--;
                speed = MowerBounceSlowMiddleSpeed(mower.ChompTicks);
            }
            mower.Speed = speed;
            mower.X += speed;
            AdvanceMowerAnimation(mower);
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
    /// Zombie::mZombieRect = (mX+bodyLeft, rowY, bodyWidth, 115) from the actor data
    /// (ordinary 36/42, Football 50/57; bodyY 0); mower mPosY = GetPosYBasedOnRow(row) + 23.
    /// ActorSnapshot.X is the zombie mX.
    /// </summary>
    private bool MowerOverlapsZombie(MowerRuntime mower, in ActorSnapshot zombie)
    {
        if (!zombie.IsZombie || !zombie.IsAlive || zombie.MowerSquashStarted ||
            zombie.Row != mower.Row)
            return false;
        var rowTop = BoardGeometry.GridToPixelY(0, mower.Row, Plan.Terrain);
        var mowerY = rowTop + MowerYOffset;
        var zombieLeft = zombie.X + zombie.BodyLeft;
        var zombieTop = rowTop;
        var overlapX = MathF.Min(mower.X + MowerAttackWidth, zombieLeft + zombie.BodyWidth) -
                       MathF.Max(mower.X, zombieLeft);
        var overlapY = MathF.Min(mowerY + MowerAttackHeight, zombieTop + ProjectileCollision.ZombieBodyHeight) -
                       MathF.Max(mowerY, zombieTop);
        return overlapX > 0f && overlapY > 0f;
    }

    private void StartMower(MowerRuntime mower, float zombieX)
    {
        // Source-r40 LawnMower::StartMower FUN_00458da0: board+0x5f0+row*4 = mCurrentWave
        // (0-based count of already-spawned waves = _waveIndex) before state 2 is written.
        _rowPicker.RecordMowerTriggered(mower.Row, _waveIndex);
        mower.Phase = MowerPhase.Running;
        mower.RunTicks = 0;
        Audio.PlayCue("mower");
        GD.Print($"LEVEL mower triggered row={mower.Row} zombieX={zombieX:F1} " +
                 $"x={mower.X:F1} (LawnMower state 2, anim_normal)");
    }

    private void MowZombie(MowerRuntime mower, ActorSnapshot snapshot, IActorCombatBridge combat)
    {
        // LawnMower::MowZombie (FUN_00458540): FOLEY_SPLAT + Zombie::MowDown. The Mower
        // damage starts the LawnMoweredZombie locator overlay (mIsAttachment=false): each
        // tick EffectSystem::Update + Zombie::UpdateReanim update it twice. T+1..T+50 give
        // 100 updates (mAnimTime .99999934); the 101st at the start of T+51 sets loopCount
        // and the same tick's UpdateMowered runs DropHead/DropArm -> DieWithLoot (source-r13).
        Audio.PlayCue("mower_splat");
        combat.ApplyDamageToActor(snapshot.Handle, 1800, DamageKind.Mower);
        mower.Kills++;
        GD.Print($"LEVEL mower kill row={mower.Row} zombieX={snapshot.X:F1} mowerX={mower.X:F1} " +
                 $"chomp={mower.ChompTicks}");
    }

    /// <summary>
    /// PvzpAnimateCurveFloat(50, 0, chompCounter, 3.33f, 1.0f, CURVE_BOUNCE_SLOW_MIDDLE):
    /// t=(chomp-50)/(0-50); bounce=1-|2t-1|; warped=2*bounce-bounce^2; lerp from 3.33 to 1.
    /// </summary>
    public static float MowerBounceSlowMiddleSpeed(int chompCounter)
    {
        var t = Math.Clamp((chompCounter - 50f) / (0f - 50f), 0f, 1f);
        var bounce = 1f - MathF.Abs(2f * t - 1f);
        var warped = 2f * bounce - bounce * bounce;
        return (1f - MowerSpeed) * warped + MowerSpeed;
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
        Phase == LevelPhase.ReadySetPlant && Definition.ReadySetPlant is { Enabled: true };

    public bool ChooserOpen => Phase == LevelPhase.Chooser;

    public void Advance(double deltaSeconds)
    {
        if (Phase is LevelPhase.Chooser or LevelPhase.Lost)
            return;
        _clock.Advance(deltaSeconds, _ => Step());
    }

    /// <summary>固定 tick 推进（自测/截帧时用，不依赖真实时间）。</summary>
    public void Step()
    {
        if (Phase is LevelPhase.Chooser or LevelPhase.Lost)
            return;
        if (Phase == LevelPhase.Won)
        {
            // AwardScreen::Draw fades in over its mFadeInCounter (180 ticks).
            AwardScreenTicks++;
            return;
        }
        Tick++;
        if (_houseEntryActive)
        {
            // CutScene::UpdateZombiesWon: the board/actor bridge is frozen; only the
            // 11000 ms loss cutscene advances (pan / chomp / scream / reanim / shake).
            UpdateHouseEntry();
            return;
        }
        Bridge.Tick(Tick);
        AdvanceMowers();

        switch (Phase)
        {
            case LevelPhase.Intro:
                // CutScene::Update: mCutsceneTime stops while a Dave message is current, a
                // shovel tutorial state is active, or a modal (upsell) waits for its answer.
                if (!DaveTimelineFrozen)
                    TimelineTick += 10; // original CutScene time units: 10 per 100 Hz update (ms)
                DaveOnIntroStep();
                if (!DaveTimelineFrozen)
                    ApplyDaveTimelineJump();
                AdvanceAudioTimeline();
                if (ChooserEnabled && _cameraTrack != null && !_chooserConfirmed &&
                    TimelineTick >= ChooserEntryTick)
                {
                    // CutScene::Update stops at TimeSeedChoserSlideOnEnd (4250 ms) when the
                    // chooser is fully on screen; mSeedChoosing freezes this timeline/camera.
                    Phase = LevelPhase.Chooser;
                    LogPhase(Phase, "cutscene checkpoint -> chooser wait");
                    break;
                }
                if (TimelineTick >= _introEndTick)
                    EnterAfterIntro();
                break;
            case LevelPhase.LawnLay:
                TimelineTick += 10;
                AdvanceAudioTimeline();
                if (TimelineTick >= _lawnEndTick)
                    EnterReadyOrBattle();
                break;
            case LevelPhase.ReadySetPlant:
                TimelineTick += 10;
                if (!_readyCuePlayed)
                {
                    _readyCuePlayed = true;
                    var ready = Definition.ReadySetPlant;
                    if (ready is { Enabled: true })
                    {
                        GD.Print($"LEVEL ready banner cue={ready.Cue} banner={ready.BannerReady}/{ready.BannerSet}/{ready.BannerPlant} " +
                                 "subtitle=(none; localized art only)");
                        if (!ResumeAudioSilent) Audio.PlaySfx(ready.Cue, 0f);
                    }
                }
                if (TimelineTick >= _battleStartTick)
                    StartBattle();
                break;
            case LevelPhase.Battle:
                TimelineTick = Math.Max(TimelineTick, _battleStartTick);
                BattleTick++;
                UpdateBattle();
                // Original Music::UpdateMusicBurst uses CountZombiesOnScreen, not
                // all active actors; plants must not start the drum burst. Step() is
                // one 100 Hz tick, so pass 1 (BattleTick is elapsed time, not a delta).
                if (!ResumeAudioSilent) Audio.TickMusicBurst(AliveZombieCount, 1, false, false);
                break;
        }
        if (Phase is LevelPhase.Intro or LevelPhase.LawnLay or LevelPhase.ReadySetPlant)
            AdvanceGraveTimelineTick();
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
            if (!ResumeAudioSilent) Audio.StopMusic(Math.Max(0.05f, music.FadeOutTicks / 1000f));
            GD.Print($"LEVEL preview music fade-out tick={TimelineTick} fade={music.FadeOutTicks / 1000f:F2}s");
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

    public void ConfirmChooser(IReadOnlyList<string> selected)
    {
        if (Phase != LevelPhase.Chooser)
            return;
        _chooserSelected.Clear();
        _chooserSelected.AddRange(selected);
        LogResumeAction("chooser", items: selected);
        // Let's Rock: resume the SAME CutScene timeline from the 4250 ms checkpoint.
        // 4260..4500 holds the street preview while the panel slides off; 4500..6000 pans
        // left via the intro camera track, 4750..6000 shifts the bank 0->10 and darkens
        // 255->128; sod/mower/Ready use their existing absolute timeline ticks.
        _chooserConfirmed = true;
        _chooserConfirmTick = Tick;
        if (HasLawnLay || (_cameraTrack != null && TimelineTick < _introEndTick))
        {
            Phase = LevelPhase.LawnLay;
            LogPhase(Phase, "chooser confirmed -> resume cutscene/lawn lay");
        }
        else
        {
            EnterReadyOrBattle();
        }
    }

    private void EnterReadyOrBattle()
    {
        if (Definition.ReadySetPlant is { Enabled: true })
        {
            Phase = LevelPhase.ReadySetPlant;
            LogPhase(Phase, "lawn lay done -> ready set plant");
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
            var music = Definition.Music;
            if (!ResumeAudioSilent)
                Audio.PlayLevelMusic(music.Track, music.LoopOffsetSeconds, (float)music.VolumeDb, 0.5f);
            GD.Print($"LEVEL battle music track={music.Track} loopOffset={music.LoopOffsetSeconds:F6}");
        }
    }

    private List<LevelSceneMath.StreetZombieSlot> SpawnPreviewActors(LevelStreetZombiesDefinition street)
    {
        _previewSpawned = true;
        var actorIds = StreetPreview?.ActorIds ?? Array.Empty<string>();
        var available = LevelSceneMath.CreateStreetZombieCells(street.GridColumns, street.GridRows);
        var count = Math.Clamp(StreetPreview?.Count ?? 0, 0, available.Count);
        var slots = new List<LevelSceneMath.StreetZombieSlot>(count);
        for (var i = 0; i < count; i++)
        {
            // 0x43a625..0x43a66c: one 0x439590 per preview, in ascending legacy type order.
            // Its 0x4394a0 slot pick (0x511570 -> Rand(available.Count)) is the FIRST draw
            // of this preview and must happen before the actor's Initialize draws.
            var cell = LevelSceneMath.PickStreetZombieCell(available, _rng);
            var (baseX, baseY) = LevelSceneMath.StreetZombieBasePosition(cell,
                street.OriginX, street.OriginY, street.StepX, street.StepY, street.OddColumnYOffset);
            var actorId = i < actorIds.Count && !string.IsNullOrWhiteSpace(actorIds[i])
                ? actorIds[i]
                : street.Type;
            // 0x439140: AddZombieInRow/Zombie::Initialize (variant/x/groan/speed/idle/branch)
            // returns first, THEN the jitter Y/X Rand(15) draws and the slot coordinates are
            // written. ActorSimulation resolves that final position at this exact point so
            // the next preview's cell pick follows this preview's jitter.
            LevelSceneMath.StreetZombieSlot resolvedSlot = default;
            var hasResolvedSlot = false;
            var request = new ActorSpawnRequest(
                actorId,
                baseX,
                baseY,
                -2,
                street.AiEnabled,
                true,
                street.IdleAnimation,
                street.HideTracks,
                // r44: original off-board LoadReanim zombies still run Zombie::Initialize, so
                // the generic x Rand(40) and the Z_05 branch Rand(10) are consumed from the
                // shared RNG; the rolled X is then discarded and the street-slot X stays pinned.
                RollInitializeSpawnX: true,
                PreviewPosition: host =>
                {
                    resolvedSlot = LevelSceneMath.ApplyStreetZombieJitter(cell, street.OriginX, street.OriginY,
                        street.StepX, street.StepY, street.OddColumnYOffset, street.JitterX, street.JitterY,
                        host.Rng);
                    hasResolvedSlot = true;
                    return (resolvedSlot.X, resolvedSlot.Y);
                });
            var handle = Bridge.Spawn(request);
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
            var ready = Definition.ReadySetPlant is { Enabled: true } enabledReady ? enabledReady : null;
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
            if (ChooserEnabled && _cameraTrack != null && !_chooserConfirmed)
            {
                TimelineTick = ChooserEntryTick;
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


    // ---------------------------------------------------------------------
    // Battle (1-1 slice; Actor runtime owns actors, LevelScene owns pools)
    // ---------------------------------------------------------------------
    private void InitializeBattle()
    {
        _battleCards.Clear();
        _suns.Clear();
        ResetCoinsForBattle();
        _projectiles.Clear();
        ClearProjectileTrails();
        _projectileParticles.Clear();
        ResetGraveRiseRuntime();
        ClearCraters();
        _battleSun = Plan.StartingSun;
        var index = 0;
        if (_chooserSelected.Count > 0)
        {
            foreach (var seedId in _chooserSelected)
            {
                AddBattleCard(index++, seedId);
            }
        }
        else
        {
            // 自动模式带入策略给出的全部 available（普通新档 1-1=[PEASHOOTER], 1-2=[PEASHOOTER,SUNFLOWER]）。
            // 策略判定进入选卡但未选择时 _autoCardSeedIds 为空，不再回落到静态快照卡。
            foreach (var seedId in _autoCardSeedIds)
            {
                AddBattleCard(index++, seedId);
            }
        }

        // Local Board::Initialize 0x40b1ac..0x40b1bb: 425 + Rand(276), then n=0.
        // This RNG draw is gated only by the generic stage-night data (night/fog skip it),
        // NOT by UsesSkySun: daytime conveyor/wallnut-bowling still consume this draw even
        // though UpdateSkySun (UsesSkySun) later suppresses actual sky suns.
        // Explicit skySunEnabled=true on a night-like stage keeps its countdown valid via
        // Plan.RollsInitialSkySun; explicit rollInitialSkySun can override independently.
        _skySunCountdown = Plan.RollsInitialSkySun ? _rng.NextRange(425, 701) : 0;
        _skySunsFallen = 0;
        GD.Print($"LEVEL sky sun init n={_skySunsFallen} countdown={_skySunCountdown} seed={_seed}");
        _plantingParticles.Clear();
        _waveCountdown = Plan.Waves.FirstCountdownTicks;
        _waveCountdownStart = _waveCountdown;
        _waveIndex = 0;
        _progressMeterWidth = 0;
        _flagRaiseCounter = 0;
        _hugeWaveCountdown = 0;
        _finalWaveCueCountdown = 0;
        _finalWaveBannerTick = -1;
        _zombieHealthWaveStart = 0;
        _zombieHealthToNextWave = -1;
        _waveIncomingCount = 0;
        _finalWaveAnnounced = false;
        _waveZombieHandles.Clear();
        // Source-r40 Board::Init: mRowPickingArray entries 0..5 get mItem=row, weight=800,
        // last=second=0; mWaveRowGotLawnMowered=0xffffff9c (-100). Weight 800 is overwritten
        // by PickRowForNewZombie before the first selection; only counters and mower waves persist.
        _rowPicker = new WaveRowPicker(Plan.Rows, Plan.PlayableRows);
        _plantsPlaced = 0;
        _selectedCard = -1;
        _shovelSelected = false;
        _plantsShoveled = 0;
        _tutorialBlocks = Plan.Tutorial is { Enabled: true } tutorial && tutorial.RequiredPlants > 0;
        _tutorialStage = _tutorialBlocks ? LevelTutorialStage.PickUp : LevelTutorialStage.None;
        _houseEntryActive = false;
        _houseEntryTicks = 0;
        _houseEntryRow = -1;
        InitializeModeBattle();
        PrepareGravesForBattle();
        GD.Print($"LEVEL battle init sun={_battleSun} cards=[{string.Join(",", _battleCards.Select(c => c.SeedId))}] " +
                 $"waves={WaveCount} firstCountdown={_waveCountdown} tutorialBlock={_tutorialBlocks}");
    }

    private void AddBattleCard(int slot, string seedId)
    {
        if (string.IsNullOrWhiteSpace(seedId))
            return;
        try
        {
            var plant = Data.GetPlant(seedId);
            Bridge.TryGetActorIdForSeed(plant.SeedIndex, out var actorId);
            _battleCards.Add(new BattleCardState
            {
                Slot = slot,
                CardId = plant.Id,
                SeedId = plant.Id,
                SeedIndex = plant.SeedIndex,
                ActorId = actorId,
                Cost = plant.Cost,
                RechargeTicks = plant.RechargeTicks,
                ShowPrice = true,
            });
        }
        catch (KeyNotFoundException)
        {
            GD.PrintErr($"LEVEL battle card unknown seed '{seedId}'");
        }
    }

    /// <summary>
    /// SeedPacket::CanPickUp's availability/payment gate for one packet, in the original
    /// MouseDown order: !mActive first, then cooldown, then CanTakeSunMoney(cost). Conveyor
    /// packets bypass both recharge and price. r80: price uses SpendableSun
    /// (Board::CanTakeSunMoney = mSunMoney + CountSunBeingCollected), not only banked sun.
    /// </summary>
    public CardPickupResult GetCardPickupResult(int slot)
    {
        if (slot < 0 || slot >= _battleCards.Count)
            return CardPickupResult.Unavailable;
        var card = _battleCards[slot];
        if (!card.Active)
            return CardPickupResult.Inactive;
        if (card.FromConveyor)
            return CardPickupResult.Ok;
        if (card.CooldownTicks > 0)
            return CardPickupResult.Cooldown;
        if (SpendableSun < card.Cost)
            return CardPickupResult.NotEnoughSun;
        return CardPickupResult.Ok;
    }

    public bool SelectBattleCard(int slot)
    {
        if (slot < 0 || slot >= _battleCards.Count)
            return false;
        // 铲子在光标中时 Board::MouseDown 走 MouseDownWithTool，不会直接抓卡；
        // 调用方（输入层）必须先走 CancelBattleSelection 的落铲分支。
        if (_shovelSelected)
            return false;
        var card = _battleCards[slot];
        // SeedPacket::CanPickUp/MouseDown: HasConveyorBeltSeedBank() bypasses the sun-price
        // check; conveyor packets never enter mRefreshing (refreshTime stays 0).
        // r80: shared SeedPacket::CanPickUp gate: inactive -> cooldown -> CanTakeSunMoney
        // (banked + CountSunBeingCollected), never only the banked _battleSun.
        if (GetCardPickupResult(slot) != CardPickupResult.Ok)
            return false;
        // Mouse ownership before SeedPacket::MouseDown: with a plant in the cursor the
        // board click never reaches another SeedPacket. Clicking the selected slot again
        // (or any non-plantable UI/blank area) drops the cursor with FOLEY_DROP (tap2.ogg).
        if (_selectedCard == slot)
        {
            CancelBattleSelection();
            return true;
        }
        if (_selectedCard >= 0)
            CancelBattleSelection();
        _selectedCard = slot;
        if (_tutorialStage == LevelTutorialStage.PickUp)
            _tutorialStage = LevelTutorialStage.Plant;
        Audio.PlayCue("card");
        LogResumeAction("select", a: slot);
        if (Phase == LevelPhase.Battle) DaveOnBattleCardSelected(slot, card.SeedId);
        return true;
    }

    /// <summary>
    /// RefreshSeedPacketFromCursor / cursor drop. The original plays FOLEY_DROP for
    /// right-click and off-grid left-click, but ESC only refreshes the packet silently.
    /// </summary>
    public void CancelBattleSelection(bool playDropSound = true)
    {
        if (_selectedCard < 0 && !_shovelSelected)
            return;
        _selectedCard = -1;
        _shovelSelected = false;
        // r45: FOLEY_DROP (type 0x09, pitch 0, Rand(1)) -> shared board RNG; muted on replay.
        if (playDropSound) Audio.PlayCue("drop");
        LogResumeAction("cancel");
        if (Phase == LevelPhase.Battle) DaveOnBattleCursorCleared();
        else if (Phase == LevelPhase.Intro) DaveOnShovelCursorCleared();
    }

    /// <summary>
    /// 原版 Board::PickUpTool(OBJECT_TYPE_SHOVEL)：抬起铲子进入 CURSOR_TYPE_SHOVEL。
    /// 仅在战斗阶段、关卡允许且存档已解锁 SHOVEL、且没有种子卡在光标时可用；
    /// 音效为 FOLEY_SHOVEL → shovel.ogg。点击铲子失败不改变当前光标。
    /// </summary>
    public bool SelectShovel()
    {
        // r67: PickUpTool allows the intro when the 1-5 shovel tutorial is active
        // (CutScene::IsInShovelTutorial gate in the original).
        var introTutorial = Phase == LevelPhase.Intro && DaveShovelTutorialActive;
        if ((Phase != LevelPhase.Battle && !introTutorial) || !ShovelAvailable || _selectedCard >= 0 || _shovelSelected)
            return false;
        if (_houseEntryActive || _levelAwardCollecting)
            return false;
        _shovelSelected = true;
        Audio.PlayCue("shovel");
        LogResumeAction("shovel");
        GD.Print($"LEVEL shovel picked up tick={Tick}");
        DaveOnShovelPickedUp();
        return true;
    }

    /// <summary>
    /// 原版 Board::MouseDownWithTool / ToolHitTest：铲子左键点击。
    /// 命中本格活植物：FOLEY_USE_SHOVEL(plant2.ogg)、mPlantsShoveled++、Plant::Die 立即移除（无 gulp/无死亡动画），
    /// 随后无论命中与否 ClearCursor；空点或铲子按钮自身播放 FOLEY_DROP(tap2.ogg)。
    /// 返回 true 当且仅当真的挖掉了一株植物。
    /// </summary>
    public bool TryUseShovelAt(Vector2 position)
    {
        var introTutorial = Phase == LevelPhase.Intro && DaveShovelTutorialActive;
        if (!_shovelSelected || (Phase != LevelPhase.Battle && !introTutorial) || _houseEntryActive || _levelAwardCollecting)
            return false;
        var plant = FindShovelTarget(position);
        if (plant.HasValue && Bridge is IActorCombatBridge combat &&
            combat.ApplyDamageToActor(plant.Value.Handle, 1_000_000, DamageKind.Shovel))
        {
            _plantsShoveled++;
            _shovelSelected = false;
            Audio.PlayCue("use_shovel");
            LogResumeAction("dig", x: position.X, y: position.Y);
            GD.Print($"LEVEL shovel dug plant handle={plant.Value.Handle} id={plant.Value.ActorId} " +
                     $"at=({position.X:F0},{position.Y:F0}) total={_plantsShoveled}");
            if (Phase == LevelPhase.Intro) DaveOnShovelDug();
            return true;
        }
        // ToolHitTest == null → FOLEY_DROP then ClearCursor（没有植物时空点取消）。
        _shovelSelected = false;
        Audio.PlayCue("drop"); // FOLEY_DROP (r45 shared board RNG)
        LogResumeAction("cancel");
        if (Phase == LevelPhase.Intro) DaveOnShovelCursorCleared();
        return false;
    }

    /// <summary>
    /// Board::ToolHitTest / MouseHitTestPlant 的通用格子命中：PixelToGridX/Y 定位格，
    /// 取该格内坐标匹配的活植物（本项目每格最多一株）。屋顶/泳池由 BoardGeometry 处理。
    /// 铲子点击与持铲悬停高亮共用这一只读查询（Board::MouseHitTestPlant）。
    /// </summary>
    public ActorSnapshot? FindShovelTarget(Vector2 position)
    {
        if (Bridge is not IActorCombatBridge combat)
            return null;
        var gridX = BoardGeometry.PixelToGridX((int)MathF.Floor(position.X));
        var gridY = BoardGeometry.PixelToGridY((int)MathF.Floor(position.X), (int)MathF.Floor(position.Y),
            Plan.Terrain, Plan.Rows);
        if (gridX < 0 || gridY < 0)
            return null;
        var plantX = BoardGeometry.GridToPixelX(gridX);
        ActorSnapshot? best = null;
        foreach (var snapshot in combat.SnapshotActors())
        {
            if (!snapshot.IsPlant || !snapshot.IsAlive || snapshot.Row != gridY ||
                Math.Abs(snapshot.X - plantX) >= 30f)
                continue;
            // TOPPLANT_DIGGING_ORDER: normal plant before under-plant; same cell has at most one here.
            best ??= snapshot;
        }
        return best;
    }

    public bool TryPlantSelected(int gridX, int gridY) =>
        _selectedCard >= 0 && _boardMode.TryUseCard(_selectedCard, gridX, gridY);

    /// <summary>CursorPreview::Update: only show the translucent plant when
    /// Board::CanPlantAt(gridX, gridY, seed) == PLANTING_OK (same predicate as TryPlant).</summary>
    public bool CanPlantSelectedAt(int gridX, int gridY) =>
        _selectedCard >= 0 && _boardMode.CanUseCard(_selectedCard, gridX, gridY);

    /// <summary>
    /// Terrain-only planting predicate: true for a sod/plantable cell of this level.
    /// It ignores occupancy, sun and card recharge. r15 product rule (source-r15): a
    /// click on bare DIRT/NONE turf inside the grid drops the seed cursor with
    /// FOLEY_DROP / tap2.ogg, while a failed planting attempt on an occupied, recharging
    /// or unaffordable SOD cell keeps the cursor. Only the turf is classified here —
    /// never CanPlantAt != OK.
    /// </summary>
    public bool IsPlantableTerrain(int gridX, int gridY)
    {
        if (gridX < 0 || gridX >= BoardGeometry.Columns || gridY < 0 || gridY >= Plan.Rows)
            return false;
        if (!_boardMode.IsCellAllowed(gridX, gridY))
            return false;
        var lawn = Plan.Definition.Lawn;
        if (lawn != null)
        {
            if (lawn.SodRows.Count > 0)
            {
                // 1-4 first-time: rows 0/4 are outside the static sod3row but become grass
                // through the background1 reveal window; all five playable rows are plantable.
                return Plan.PlayableRows.Contains(gridY) &&
                       (lawn.SodRows.Any(row => row.Row == gridY) || LawnRevealCoversRow(lawn, gridY));
            }
            if (lawn.UnsoddedRows.Contains(gridY))
                return false;
        }
        return Plan.PlayableRows.Contains(gridY);
    }

    private bool LawnRevealCoversRow(LevelLawnDefinition lawn, int row)
    {
        if (lawn.Reveals.Count == 0)
            return false;
        var leftEdge = BoardGeometry.GridToPixelX(0);
        var rightEdge = BoardGeometry.GridToPixelX(BoardGeometry.Columns - 1) + BoardGeometry.ColumnWidth;
        var top = BoardGeometry.GridToPixelY(0, row, Plan.Terrain);
        var bottom = row + 1 < Plan.Rows
            ? BoardGeometry.GridToPixelY(0, row + 1, Plan.Terrain)
            : top + (Plan.Terrain is TerrainKind.Pool or TerrainKind.Fog ? BoardGeometry.RowHeightPool : BoardGeometry.RowHeightNormal);
        return lawn.Reveals.Any(reveal =>
            reveal.SourceWidth > 0 && reveal.SourceHeight > 0 &&
            reveal.X <= leftEdge && reveal.X + reveal.SourceWidth >= rightEdge &&
            reveal.Y <= top && reveal.Y + reveal.SourceHeight >= bottom);
    }

    private bool CanPlant(int slot, int gridX, int gridY)
    {
        if (Phase != LevelPhase.Battle || slot < 0 || slot >= _battleCards.Count)
            return false;
        var card = _battleCards[slot];
        // A conveyor packet is free (aDrawCost=false): its pick-up/plant gate ignores sun and
        // recharge like SeedPacket::CanPickUp's HasConveyorBeltSeedBank() bypass.
        // r80: same shared gate as SelectBattleCard, including sun already in bank flight.
        if (GetCardPickupResult(slot) != CardPickupResult.Ok)
            return false;
        if (!IsPlantableTerrain(gridX, gridY) || string.IsNullOrEmpty(card.ActorId))
            return false;
        // Generic Board::CanPlantAt grave rule: only cards whose actor data declares
        // placement.requiresGrave may go on a live gravestone; every other card is rejected
        // there. A grave-dependent card is rejected on empty cells. The grave itself is not
        // consumed here: the plant's own component clears it after its eat task completes.
        var hasGrave = HasGraveAt(gridX, gridY);
        var requiresGrave = Bridge.TryGetActorDefinition(card.ActorId, out var actorDefinition) &&
                            actorDefinition.Placement?.RequiresGrave == true;
        if (requiresGrave != hasGrave)
            return false;
        // GOTY Board::CanPlantAt: GetCraterAt(theGridX,theGridY) -> PLANTING_NOT_ON_CRATER.
        if (HasCraterAt(gridX, gridY))
            return false;
        var plantX = BoardGeometry.GridToPixelX(gridX);
        return FindPlantSnapshotAt(plantX, gridY) == null;
    }

    public bool TryPlant(int slot, int gridX, int gridY)
    {
        if (!CanPlant(slot, gridX, gridY))
            return false;
        var card = _battleCards[slot];

        var plantX = BoardGeometry.GridToPixelX(gridX);
        // r60: original PlantInitialize mPos=(GridToPixelX, GridToPixelY) with mY=rowY.
        // PlantDrawHeightOffset is presentation-only (ActorSprite), not part of State.Y.
        var rowY = BoardGeometry.GridToPixelY(0, gridY, Plan.Terrain);
        var handle = Bridge.Spawn(new ActorSpawnRequest(card.ActorId, plantX, rowY, gridY,
            true, false, string.Empty, Array.Empty<string>()));
        if (handle.Id == 0)
            return false;

        _plantHandles.Add(handle);
        _battleSun -= card.Cost;
        card.CooldownTicks = card.RechargeTicks;
        _selectedCard = -1;
        _plantsPlaced++;
        Audio.PlayCue("plant_placed");
        LogResumeAction("plant", a: slot, b: gridX, c: gridY);
        // Board::AddPlant -> DoPlantingEffects (GOTY reference Board.cpp L2055-2096;
        // decoded compiled/particles/Planting.xml). Day-land, non-flying plant:
        // GridToPixelX(grid)+41 / GridToPixelY(grid)+74 on RENDER_LAYER_TOP.
        _plantingParticles.Spawn(BoardGeometry.GridToPixelX(gridX) + 41f,
            BoardGeometry.GridToPixelY(gridX, gridY, Plan.Terrain) + 74f, gridY);
        if (card.FromConveyor)
            _conveyor?.OnCardUsed(slot);
        if (_tutorialStage == LevelTutorialStage.PickUp)
            _tutorialStage = LevelTutorialStage.Plant;
        OnPlantPlaced();
        GD.Print($"LEVEL plant id={card.ActorId} slot={slot} grid=({gridX},{gridY}) sunLeft={_battleSun} " +
                 $"plantsPlaced={_plantsPlaced}");
        return true;
    }

    private ActorSnapshot? FindPlantSnapshotAt(float plantX, int row)
    {
        if (Bridge is not IActorCombatBridge combat)
            return null;
        foreach (var snapshot in combat.SnapshotActors())
        {
            if (snapshot.IsPlant && snapshot.IsAlive && snapshot.Row == row &&
                Math.Abs(snapshot.X - plantX) < 30f)
                return snapshot;
        }
        return null;
    }

    private void OnPlantPlaced()
    {
        DaveOnBattlePlantPlaced();
        if (!_tutorialBlocks || _tutorialStage == LevelTutorialStage.None ||
            Plan.Tutorial is not { Enabled: true } tutorial)
            return;
        if (_tutorialStage == LevelTutorialStage.Plant && _plantsPlaced == 1)
        {
            var first = tutorial.Steps.FirstOrDefault(step => step.SunCountdownTicks is not null);
            if (first?.SunCountdownTicks is { } sunTicks)
                _skySunCountdown = Math.Max(1, sunTicks);
            _tutorialStage = LevelTutorialStage.Refresh;
            GD.Print($"LEVEL tutorial PICK_UP -> PLANT -> REFRESH sunCountDown={_skySunCountdown}");
            return;
        }
        if (_plantsPlaced < tutorial.RequiredPlants)
            return;
        _tutorialBlocks = false;
        _tutorialStage = LevelTutorialStage.Completed;
        var release = tutorial.Steps.FirstOrDefault(step =>
            step.Trigger == "plantPlaced" && step.ZombieCountdownTicks is not null);
        if (release?.ZombieCountdownTicks is { } zombieTicks)
            _waveCountdown = Math.Min(_waveCountdown, Math.Max(1, zombieTicks));
        else
            _waveCountdown = Math.Min(_waveCountdown, 99);
        // 原版教学状态 4：zombieCountdown = zombieCountdownStart = 100，血量提前按新起点算。
        _waveCountdownStart = _waveCountdown;
        // Keep the same countdown curve if the tutorial path is enabled later.
        if (UsesSkySun)
            _skySunCountdown = Math.Min(950, 425 + _skySunsFallen * 10) + _rng.NextBelow(275);
        GD.Print($"LEVEL tutorial COMPLETED plants={_plantsPlaced} -> zombie countdown={_waveCountdown}");
    }

    /// <summary>Coin::MouseHitTest sun eligibility (unchanged radius). Shared with the r72
    /// click resolver so suns follow the same original topmost-coin selection as money.</summary>
    private bool SunHitTest(in SunToken sun, Vector2 position)
    {
        if (sun.Collected || sun.FadeTicks > 0)
            return false;
        return new Vector2(sun.X, sun.Y).DistanceTo(position) <= 34f;
    }

    /// <summary>点击阳光：只加阳光，不生成 +25 文本/粒子（用户 bug 约束）。</summary>
    /// r72: Board::MouseHitTest uses &gt;= over mCoins, so an equal render-order tie goes to the
    /// later-created (topmost) coin. Scan suns newest-first as well.
    public bool CollectSunAt(Vector2 position)
    {
        for (var i = _suns.Count - 1; i >= 0; i--)
        {
            var sun = _suns[i];
            if (!SunHitTest(in sun, position))
                continue;
            // Coin::UpdateCollected: fly to (15,0); AddSunMoney only after distance < 8.
            _suns[i] = sun with { Collected = true };
            // User requirement: the pickup sound must fire at the mouse click, not after
            // the flight; the sun value is still added only when the flight completes.
            Audio.PlayCue("sun_collected");
            LogResumeAction("sun", x: position.X, y: position.Y);
            return true;
        }
        return false;
    }

    /// <summary>Static grounded sun for tests/demo hooks; X/Y are the Sun reanim centre.</summary>
    public void SpawnSun(int value, float worldX, float worldY)
    {
        // A full (non-produced) sun is drawn at its value's GetSunScale equivalent (25 -> 1).
        _suns.Add(new SunToken(_nextSunId++, worldX, worldY, worldY, 0f, value, 0, false, false,
            0f, SunCoinRules.SunScaleForValue(value), FromPlant: false, Grounded: true, FadeTicks: 0,
            DrawOrder: NextCoinDrawOrder()));
    }

    /// <summary>IActorSceneHost: a freshly produced Coin with FROM_PLANT pop already rolled.
    /// <paramref name="startScale"/> is the pre-value-ratio CoinInitialize mScale (0.4): the
    /// token's stored mScale is startScale * SunScaleForValue(value), mirroring the original
    /// "set 0.4 then multiply GetSunScale" order (15 -> .2, 25 -> .4, 50 -> .8, 123 -> 1.968).</summary>
    public void SpawnProducedSun(int value, float centerX, float centerY, float velocityX, float velocityY,
        float groundY, float startScale)
    {
        var initialScale = startScale * SunCoinRules.SunScaleForValue(value);
        _suns.Add(new SunToken(_nextSunId++, centerX, centerY, groundY, velocityY, value, 0,
            Falling: false, Collected: false, VelocityX: velocityX, Scale: initialScale,
            FromPlant: true, Grounded: false, FadeTicks: 0, DrawOrder: NextCoinDrawOrder()));
        GD.Print($"LEVEL plant sun spawn value={value} x={centerX:F1} y={centerY:F1} " +
                 $"vel=({velocityX:F3},{velocityY:F3}) groundY={groundY:F1} scale={initialScale:F3}");
    }

    private void UpdateBattle()
    {
        if (Phase != LevelPhase.Battle)
            return;

        DaveOnBattleStep();
        TrackLastAliveZombie();
        UpdateLevelAward();
        IncrementGraveCounters();
        AdvanceCraters();

        foreach (var card in _battleCards)
        {
            if (card.CooldownTicks > 0)
                card.CooldownTicks--;
        }
        if (_tutorialStage == LevelTutorialStage.Refresh &&
            (_battleCards.Count == 0 || _battleCards[0].CooldownTicks <= 0))
        {
            _tutorialStage = LevelTutorialStage.PickUp;
            GD.Print("LEVEL tutorial REFRESH -> PICK_UP");
        }

        UpdateSuns();
        // r66: Board::Update money coins after suns, then the HUD coin-bank fade counter.
        UpdateCoins();
        if (_coinBankFadeTicks > 0)
            _coinBankFadeTicks--;
        // Original Board::Update ticks the particle systems before projectiles;
        // planting particles are spawned in the click handler and already had one
        // constructor Update, so this advances existing effects once per 100 Hz tick.
        _plantingParticles.Advance();
        // Original Board::Update calls mEffectSystem->Update() before projectiles, so this
        // advances existing impact particles first; a projectile hit then spawns a new
        // system already advanced once by its constructor (first draw = t=0).
        AdvanceProjectileParticles();
        // r65 grave rise particle systems (ZombieRise / WhackAZombieRise): 100 Hz, one Step
        // per battle tick after the constructor's initial update.
        AdvanceGraveRiseParticles();
        FlushDancerRiseParticles();
        UpdateProjectiles();
        TickModeBattle();
        // Normal-night final-wave grave risers tick before UpdateWaves spawns new zombies; a
        // freshly spawned riser therefore receives its first decrement on the next 100 Hz tick.
        TickFinalWaveGraveRisers();
        if (AutoDemo)
            UpdateAutoDemo();
        UpdateWaves();
        // Board::UpdateGame calls UpdateProgressMeter() after UpdateZombieSpawning() in
        // the same 100Hz tick. Board::mMainCounter maps to BattleTick (both increment once
        // per step; only the %5/%20 cadence is used, so the phase offset is irrelevant).
        UpdateProgressMeter();
        UpdateLoseCheck();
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

    private void UpdateSuns()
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
                _suns[i] = sun with
                {
                    X = sun.X + dx / SunCoinRules.CollectStepDivisor,
                    Y = sun.Y + dy / SunCoinRules.CollectStepDivisor,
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
                // r60: GetSunScale is the value curve (15->.5, 25->1, 50->2, 123->4.92);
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
            sun = sun with { Age = sun.Age + 1 };
            if (sun.FromPlant)
                sun = sun with { Scale = SunCoinRules.GrowProducedScale(sun.Scale, sun.Value) };
            if (sun.Age >= SunCoinRules.SunDisappearTicks)
                sun = sun with { FadeTicks = SunCoinRules.SunFadeTicks };
            _suns[i] = sun;
        }

        // Tutorial PICK_UP/PLANT before the first plant: no random sky sun.
        if (_tutorialBlocks && _plantsPlaced == 0 &&
            _tutorialStage is LevelTutorialStage.PickUp or LevelTutorialStage.Plant)
            return;
        // HasConveyorBeltSeedBank: UpdateSunSpawning returns before the sky-sun roll.
        if (!UsesSkySun)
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
        _suns.Add(new SunToken(_nextSunId++, x, 60f, targetY, 0.67f, 25, 0, true, false,
            0f, SunCoinRules.SunScaleForValue(25), DrawOrder: NextCoinDrawOrder()));
        GD.Print($"LEVEL sky sun spawn n={_skySunsFallen} battleTick={BattleTick} x={x} y=60 targetY={targetY} nextCountdown={_skySunCountdown}");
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
            if (_tutorialStage == LevelTutorialStage.PickUp && _battleCards.Count > 0)
                SelectBattleCard(0);
            TryPlant(0, 1, 2);
        }
        else if (_plantsPlaced == 1 && _battleSun >= 100 && _battleCards.Count > 0 &&
                 _battleCards[0].CooldownTicks <= 0)
        {
            if (_tutorialStage == LevelTutorialStage.PickUp)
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
            if (_battleSun < card.Cost || card.CooldownTicks > 0)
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
            projectile.AdvanceMotion();
            if (projectile.ExpiredAfterMotion())
            {
                DetachProjectileTrail(projectile.Id);
                _projectiles.RemoveAt(i);
                continue;
            }

            ActorSnapshot? hit = null;
            foreach (var snapshot in combat.SnapshotActors())
            {
                if (!snapshot.IsZombie || !snapshot.IsAlive || snapshot.Row != projectile.Row)
                    continue;
                // r60 Zombie::EffectedByDamage(mDamageRangeFlags): Ground flags cannot reach a
                // mid-vault zombie; mind-controlled zombies only for OnlyMindControlled sources.
                if (!CombatEligibility.EffectedByDamage(snapshot.Phase, snapshot.MindControlled, projectile.RangeFlags))
                    continue;
                // GetProjectileRect() vs GetZombieRect(): the subclass owns the collision rect
                // (pea family extends 15 px left; Puff is a plain 40x40 rect, no left extend).
                // Touch (overlap == 0) counts, as in the original >= 0 test.
                if (!projectile.OverlapsZombieBody(snapshot.X, snapshot.Body))
                    continue;
                if (hit is { } previous && snapshot.X >= previous.X)
                    continue;
                hit = snapshot;
            }
            if (hit is { } zombie)
            {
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
                    var impactCues = new List<string>(2);
                    ArmorFoley.AppendProjectileImpactCues(impactCues, zombie.HelmetType);
                    foreach (var impactCue in impactCues)
                        Audio.PlayCue(impactCue);
                }
                // Generic projectile chill (definition chillTicks=1000, x0.4).
                // Zombie::ApplyChill 0x530950 plays FOLEY_FROZEN only on 0 → positive.
                if (projectile.ChillTicks > 0)
                {
                    var newlyChilled = combat.ApplyChillToActor(zombie.Handle, projectile.ChillTicks,
                        projectile.ChillSpeedFactor);
                    if (newlyChilled && !string.IsNullOrWhiteSpace(projectile.ChillCue))
                        Audio.PlayCue(projectile.ChillCue);
                }
                combat.ApplyDamageToActor(zombie.Handle, projectile.Damage, DamageKind.Normal);
                SpawnProjectileHitParticles(projectile, projectile.X, zombie);
                DetachProjectileTrail(projectile.Id);
                _projectiles.RemoveAt(i);
                continue;
            }
            // Projectile::UpdateMotion: mShadowY follows the row slope change, never mPosY.
            // Pea/snow update their ground shadow; PuffProjectile has no shadow (no-op).
            projectile.AfterSurvivingTick(Plan.Terrain);
        }
        AdvanceProjectileTrails();
    }

    /// <summary>
    /// 原版 Board::UpdateZombieSpawning 的波次节奏（1.0.0.1051 §7）：
    /// huge-wave 警告冻结倒计时；上一波剩余血降到 rand(0.5,0.65)*本波血 之后，
    /// 只要已过 400 tick 就把倒计时压到 200 tick（“不拖”的动态提前），
    /// 否则普通波 2500+Rand(600)、下一波是旗帜波时 4500。每 tick 顺序与原版一致：
    /// 警告 → 倒计时-- → 血量提前 → 5 tick 触发 → 0 生成。
    /// </summary>
    private void UpdateWaves()
    {
        // Generic whack_a_zombie mode: original Challenge::WhackAZombieSpawning replaces
        // Board::UpdateZombieSpawning entirely; normal point budgets are never read.
        if (WhackAZombieActive)
        {
            UpdateWhackWaves();
            return;
        }
        if (_levelAwardActive)
            return;
        // 原版 mFinalWaveSoundCounter 在函数最前面递减（最后一波后 _waveIndex 已到头）。
        if (_finalWaveCueCountdown > 0)
        {
            _finalWaveCueCountdown--;
            if (_finalWaveCueCountdown == 0)
            {
                _finalWaveAnnounced = true;
                // Board::NextWaveComing: SOUND_FINALWAVE fires 60 ticks after REANIM_FINAL_WAVE.
                if (!ResumeAudioSilent) Audio.PlaySfx("finalwave.ogg", -8f);
                GD.Print($"LEVEL final wave announced wave={_waveIndex}/{WaveCount} tick={BattleTick} " +
                         "sfx=finalwave.ogg");
            }
        }
        // Board::UpdateZombieSpawning 5286-5293: decremented at the top of the tick, before
        // the mCurrentWave==mNumWaves early return. At zero the grave pass spawns one rising
        // zombie for each valid stone, independent of the normal wave table.
        if (_riseFromGraveCounter > 0)
        {
            _riseFromGraveCounter--;
            if (_riseFromGraveCounter == 0)
                SpawnZombiesFromGraves();
        }

        if (AliveEnemyZombieCount == 0 && _waveIndex >= WaveCount && WaveCount > 0)
        {
            WinLevel();
            return;
        }
        if (_waveIndex >= WaveCount)
            return;
        if (_tutorialBlocks)
            return;

        var waves = Plan.Waves;

        // 原版 mHugeWaveCountDown：警告期间不推进出怪倒计时。
        if (_hugeWaveCountdown > 0)
        {
            _hugeWaveCountdown--;
            if (_hugeWaveCountdown == 0)
            {
                GD.Print($"LEVEL huge wave warning ended battle={BattleTick} wave={_waveIndex + 1}/{WaveCount}");
                NextWaveComing();
                _waveCountdown = 1;
            }
            else
            {
                var warning = Math.Max(1, waves.HugeWaveWarningTicks);
                if (_hugeWaveCountdown == Math.Max(0, warning - 25))
                {
                    // 原版在 mHugeWaveCountDown == 725（750-25）播放 SOUND_HUGE_WAVE。
                    TriggerHugeWave();
                }
                else if (_hugeWaveCountdown == Math.Max(0, warning - 350))
                {
                    // Grasswalk 音乐在 400（750-350）进入 huge burst。
                    if (!ResumeAudioSilent) Audio.TickMusicBurst(AliveZombieCount, 1, false, true);
                }
            }
            return;
        }

        _waveCountdown--;

        var floor = Math.Clamp(waves.HealthFloorCountdown, 1, 100_000);
        var elapsed = _waveCountdownStart - _waveCountdown;
        if (_waveCountdown > floor &&
            elapsed > Math.Max(0, waves.HealthMinElapsedTicks) &&
            _zombieHealthToNextWave >= 0)
        {
            var waveHealth = TotalZombiesHealthInWave(_waveIndex - 1);
            if (waveHealth <= _zombieHealthToNextWave)
            {
                _waveCountdown = floor;
                GD.Print($"LEVEL wave advance battle={BattleTick} health={waveHealth} " +
                         $"threshold={_zombieHealthToNextWave} elapsed={elapsed} -> countdown={_waveCountdown}");
            }
        }

        var trigger = Math.Clamp(waves.HugeWaveTriggerCountdown, 1, 100_000);
        if (_waveCountdown == trigger)
        {
            if (waves.IsFlagWave(_waveIndex) || waves.IsHugeWave(_waveIndex))
            {
                _hugeWaveCountdown = Math.Max(1, waves.HugeWaveWarningTicks);
                GD.Print($"LEVEL huge wave warning battle={BattleTick} wave={_waveIndex + 1}/{WaveCount} " +
                         $"ticks={_hugeWaveCountdown} flag={waves.IsFlagWave(_waveIndex)} " +
                         $"textKey={waves.HugeWaveWarningTextKey}");
                return;
            }
            NextWaveComing();
        }

        if (_waveCountdown > 0)
            return;

        SpawnWave(_waveIndex);
    }

    /// <summary>
    /// 原版 Board::NextWaveComing：生成前 5 tick 的提示点（第一波 awoga、旗帜波 siren、
    /// 最后一波 final wave）。HUD 横幅/音效归 HUD/Audio，本类只推进可观测状态。
    /// </summary>
    private void NextWaveComing()
    {
        _waveIncomingCount++;
        var incoming = _waveIndex;
        var isFinal = incoming + 1 >= WaveCount;
        // Whack boards have no flag waves; NextWaveComing plays the siren for the wave
        // entering the final wave (mCurrentWave == mNumWaves - 1).
        var incomingFlag = WhackAZombieActive ? incoming == WaveCount - 1 : Plan.Waves.IsFlagWave(incoming);
        // Source-r12b: NextWaveComing plays awooga only for the very first wave and
        // siren only for the incoming flag wave; ordinary later waves are silent.
        if (!ResumeAudioSilent)
        {
            if (incoming == 0)
                Audio.PlaySfx("awooga.ogg", -10f);
            else if (incomingFlag)
                Audio.PlaySfx(Definition.Intro?.SirenSound ?? "siren.ogg", -13f);
        }
        GD.Print($"LEVEL next wave coming battle={BattleTick} wave={incoming + 1}/{WaveCount} " +
                 $"final={isFinal} flag={incomingFlag}");
        if (isFinal)
        {
            // Source-12b §6.2: NextWaveComing at huge==0 adds
            // AddReanimation(0,30,ABOVE_UI,order0,FinalWave) and sets the 60-tick
            // finalwave.ogg timer. The banner is one-shot 23f@12fps = 192 ticks.
            _finalWaveBannerTick = BattleTick;
            _finalWaveCueCountdown = 60;
            GD.Print($"LEVEL final wave banner added battle={BattleTick} x=0 y=30 layer=above_ui reanim=FinalWave");
        }
    }

    private void SpawnWave(int waveIndex)
    {
        // r41/B17: use the table precomposed at init (original PickZombieWaves / mZombiesInWave).
        // SpawnWave must not spend composition RNG: only row/x/threshold/countdown draws remain,
        // identical to the original battle consuming the already-filled wave table.
        var typeIndices = _waveZombiePlan[waveIndex];
        var spawned = new List<int>(typeIndices.Count);
        var spawnedRows = new List<int>(typeIndices.Count);
        // r44 / R43A-01: Board::SpawnZombieWave -> AddZombieInRow -> Zombie::Initialize now
        // draws variant Rand(5) -> x Rand(40) (+40 on a flag wave) -> groan Rand(101) inside
        // the actor spawn on the SAME shared RNG. LevelRuntime must NOT draw x here before
        // Bridge.Spawn: that swapped the original variant and x tokens (R43A-02). The data
        // flags RollInitializeSpawnX + IsFlagWave carry the wave context; the bridge records
        // the actually rolled X in SpawnRequests.
        var isFlagWave = Plan.Waves.IsFlagWave(waveIndex);
        foreach (var typeIndex in typeIndices)
        {
            if (!Bridge.TryGetActorIdForZombie(typeIndex, out var actorId))
                continue;
            // Source-r40 Board::PickRowForNewZombie FUN_0040dc50: smooth six-row array, not a
            // uniform draw. Each pick immediately advances last/second so the NEXT zombie of the
            // same wave already sees updated counters; recently mowered rows use 0.01/0.5/1.0.
            // One RandFloat draw per pick, the same 31-bit draw count as the replaced row pick.
            var row = _rowPicker.Pick(_rng, waveIndex, WaveCount);
            spawnedRows.Add(row);
            var handle = Bridge.Spawn(new ActorSpawnRequest(actorId, 0f, GetRowYForRow(Plan, row), row, true, false,
                string.Empty, Array.Empty<string>(), RollInitializeSpawnX: true, IsFlagWave: isFlagWave));
            if (handle.Id != 0)
                spawned.Add(handle.Id);
        }
        _waveZombieHandles[waveIndex] = spawned;
        _waveIndex++;
        // Board::SpawnZombieWave 4969-4972: only the real final wave (currentWave ==
        // mNumWaves-1 at spawn time; not every flag wave) schedules the extra grave pass.
        if (waveIndex == WaveCount - 1)
        {
            _riseFromGraveCounter = GraveRiseRules.FinalWaveDelayTicks;
            GD.Print($"LEVEL grave rise scheduled wave={waveIndex + 1}/{WaveCount} tick={BattleTick} " +
                     $"delay={_riseFromGraveCounter} candidates={Plan.GraveRisingZombies.Count}");
        }

        var waves = Plan.Waves;
        var points = waves.Points;
        var isFlag = waves.IsFlagWave(waveIndex);
        var isHuge = waves.IsHugeWave(waveIndex);
        // 旗帜/大波音效由 750-tick 警告期在 725 播放（原版）；只有未启用警告的脚本波在此补。
        if ((isHuge || isFlag) && waves.HugeWaveTriggerCountdown <= 0)
            TriggerHugeWave();
        if (Definition.Presentation?.WaveStartedSound == true)
            Audio.PlayCue("wave_started");
        // r43 / R42A2-02: no per-wave groan. Original Board::SpawnZombieWave has no zombie
        // sound; every on-board zombie owns its own Foley — PlayZombieAppearSound at
        // Initialize for Zamboni/Dolphin/Balloon, then the per-zombie mGroanCounter ambient
        // groan rolled in Zombie::UpdatePlaying (ActorSimulation.Spawn / Step).

        // 原版 SpawnZombieWave 之后记账：本波存活总血、下一波提前阈值、下一段间隔。
        _zombieHealthWaveStart = TotalZombiesHealthInWave(waveIndex);
        if (isFlag)
            _flagRaiseCounter = 100; // FLAG_RAISE_TIME (Board::SpawnZombieWave)
        int countdown;
        // source-r22: Board::SpawnZombieWave increments mCurrentWave first; the following
        // UpdateZombieSpawning branch calls IsFlagWave with that incremented index. So
        // threshold=0/countdown=4500 is the segment BEFORE an upcoming flag wave, not after
        // spawning one. Out of range (after the final wave) is not flagged and rolls normally.
        var nextIsFlag = waves.IsFlagWave(_waveIndex);
        if (nextIsFlag)
        {
            _zombieHealthToNextWave = 0;
            countdown = Math.Max(1, points?.AfterFlagCountdown ?? 4500);
        }
        else
        {
            _zombieHealthToNextWave = RollHealthThreshold(_zombieHealthWaveStart);
            var range = Math.Max(1, points?.CountdownRandomRange ?? 600);
            countdown = Math.Max(1, (points?.NormalCountdown ?? 2500) + _rng.NextBelow(range));
        }
        _waveCountdown = countdown;
        _waveCountdownStart = countdown;
        GD.Print($"LEVEL wave battle={BattleTick} wave={_waveIndex}/{WaveCount} zombies={spawned.Count} " +
                 $"rows=[{string.Join(",", spawnedRows)}] " +
                 $"huge={isHuge || isFlag} health={_zombieHealthWaveStart} " +
                 $"threshold={_zombieHealthToNextWave} nextCountdown={_waveCountdown} " +
                 $"start={_waveCountdownStart}");
    }

    /// <summary>
    /// 原版 Board::TotalZombiesHealthInWave 0x412E30：只统计该波仍未死亡僵尸的当前分层血量，
    /// 每只累加 (int)(body + mHelmHealth + acc + mShieldHealth * 0.2f) + mFlyingHealth。
    /// 防具是独立池：盔全算、盾只按 20% 计入波次总血（不是 body-only，也不是全盾）。
    /// 原版还排除 Bungee（本工程由 ActorDefinition.ExcludeFromWaveHealth 数据标志声明，仅 Z_21）；
    /// 同波由 _waveZombieHandles 限定，未死由 snapshot.IsAlive 限定（含Dying/Dead/Mowered/charred）。
    /// 魅惑、related zombie、flyingHealth 在本工程尚无对应状态，未计入本函数。
    /// 常量 0x6793E8=(double)0.2f，__ftol2 截断；公式见 Actors/ArmorRules.cs ArmorHealth。
    /// </summary>
    private int TotalZombiesHealthInWave(int waveIndex)
    {
        if (waveIndex < 0 || Bridge is not IActorCombatBridge combat ||
            !_waveZombieHandles.TryGetValue(waveIndex, out var handles) || handles.Count == 0)
            return 0;
        var total = 0;
        foreach (var snapshot in combat.SnapshotActors())
        {
            if (!snapshot.IsZombie || !snapshot.IsAlive || snapshot.ExcludeFromWaveHealth)
                continue;
            if (handles.Contains(snapshot.Handle))
                total += ArmorHealth.WaveHealth(Math.Max(0, snapshot.Health),
                    Math.Max(0, snapshot.HelmetHealth), Math.Max(0, snapshot.ShieldHealth));
        }
        return total;
    }

    /// <summary>原版 RandRangeFloat(0.5,0.65) * 本波总血 → int；每次一次 31-bit RNG draw。</summary>
    private int RollHealthThreshold(int waveHealth)
    {
        if (waveHealth <= 0)
            return 0;
        var waves = Plan.Waves;
        var min = Math.Clamp(waves.HealthMinFraction, 0.0, 1.0);
        var max = Math.Clamp(waves.HealthMaxFraction, min, 1.0);
        return (int)((min + _rng.NextFloatRange(max - min)) * waveHealth);
    }

    /// <summary>
    /// Zombie::CheckForBoardEdge (普通僵尸 mPosX &lt;= -100) → Board::ZombiesWon → WalkIntoHouse。
    /// 有推车的行由 AdvanceMowerCombat 先处理（推车触发/压扁），不进家。
    /// </summary>
    private void UpdateLoseCheck()
    {
        if (Bridge is not IActorCombatBridge combat || _houseEntryActive)
            return;
        foreach (var snapshot in combat.SnapshotActors())
        {
            if (!snapshot.IsZombie || !snapshot.IsAlive)
                continue;
            if (snapshot.MindControlled)
                continue; // Zombie::CheckForBoardEdge: backwards walkers never enter the house
            // source-r8 Zombie::CheckForBoardEdge (0x52b280):
            //   if (mX <= edge && mHasHead)        -> Board::ZombiesWon (0x413400)
            //   if (mX <= edge+70 && !mHasHead)    -> TakeDamage(1800, 9)
            // A headless zombie therefore never starts the loss cutscene; it is finished
            // 70px past the ordinary board edge (before reaching edge -100).
            if (_headDroppedHandles.Contains(snapshot.Handle))
            {
                if (snapshot.X <= ZombieBoardEdgeX + ZombieHeadlessEdgeDamageRange)
                    combat.ApplyDamageToActor(snapshot.Handle, 1800, DamageKind.Normal);
                continue;
            }
            if (snapshot.X > ZombieBoardEdgeX)
                continue;
            if (MowerPhaseFor(snapshot.Row) is MowerPhase.Idle or MowerPhase.Running or MowerPhase.Intro)
                continue;
            BeginHouseEntry(snapshot);
            return;
        }
    }

    private void BeginHouseEntry(ActorSnapshot zombie)
    {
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
        // y=290 [our origin y=250], shown only when CutScene::ShowZombieWalking t>1500);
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
        LogPhase(Phase, "zombie entered the house");
    }

    private void WinLevel()
    {
        if (Phase != LevelPhase.Battle || _levelAwardActive)
            return;
        var reward = Definition.Reward;
        if (reward is null || !reward.HasDrop)
        {
            CompleteLevel();
            return;
        }
        // Zombie::TrySpawnLevelAward: coin at the defeated zombie's rect centre;
        // CoinMotion::COIN_MOTION_COIN throws it up, it then falls with gravity.
        BeginLevelAward(reward, _lastZombieX + 40f, _lastZombieY + 20f);
    }

    private void TrackLastAliveZombie()
    {
        if (Bridge is not IActorCombatBridge combat)
            return;
        foreach (var snapshot in combat.SnapshotActors())
        {
            if (!snapshot.IsZombie || !snapshot.IsAlive)
                continue;
            _lastZombieX = snapshot.X;
            _lastZombieY = snapshot.Y;
        }
    }

    private void BeginLevelAward(LevelRewardDefinition reward, float x, float y)
    {
        if (_levelAwardActive || reward is null || !reward.HasDrop)
            return;
        _levelAwardActive = true;
        _levelAwardLanded = false;
        _levelAwardCollecting = false;
        _levelAwardReward = reward;
        _levelAwardSeedId = reward.EffectiveKind == "seed" ? reward.EffectiveSeedId : string.Empty;
        _levelAwardX = x;
        _levelAwardY = y;
        _levelAwardVelX = -0.5f + (float)_rng.NextFloatRange(1.0);
        _levelAwardVelY = -3.0f - (float)_rng.NextFloatRange(2.0);
        // Coin::CoinInitialize: ground = clamp(y+45+Rand(20),80,521) then -30 for
        // COIN_FINAL_SEED_PACKET.
        _levelAwardGroundY = Math.Clamp(y + 45f + _rng.NextBelow(20), 80f, 521f) - 30f;
        _levelAwardScale = 1f;
        _levelAwardAge = 0;
        _levelAwardLandedTicks = 0;
        _levelAwardCollectTicks = 0;
        _levelAwardFadeTotal = reward.IsBlackFade ? 500 : 600;
        _levelAwardCollectStartX = x;
        _levelAwardCollectStartY = y;
        // Zombie::TrySpawnLevelAward: PlayFoley(FOLEY_SPAWN_SUN 0x04, SOUND_THROW, pitch range 10).
        // r45: wrapper RandFloat(10) then (if core accepts) Rand(1) on the shared board RNG;
        // silent replay still consumes both. Replaces the old private 0.9..1.1 manual pitch.
        Audio.PlayCue("spawn_sun");
        GD.Print($"LEVEL level award dropped kind={reward.EffectiveKind} seed={_levelAwardSeedId} " +
                 $"texture={reward.EffectiveDropTexture} x={x:F1} y={y:F1} " +
                 $"vel=({_levelAwardVelX:F3},{_levelAwardVelY:F3}) ground={_levelAwardGroundY:F1}");
    }

    private void UpdateLevelAward()
    {
        if (!_levelAwardActive)
            return;
        _levelAwardAge++;
        if (_levelAwardCollecting)
        {
            _levelAwardCollectTicks++;
            var moveT = Math.Clamp(_levelAwardCollectTicks / 350f, 0f, 1f);
            var moveEase = 1f - (1f - moveT) * (1f - moveT); // CURVE_EASE_OUT
            _levelAwardX = _levelAwardCollectStartX + (400f - 25f - _levelAwardCollectStartX) * moveEase;
            _levelAwardY = _levelAwardCollectStartY + (200f - 35f - _levelAwardCollectStartY) * moveEase;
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
                _levelAwardVelY += 0.15f; // CoinMotion::COIN_MOTION_COIN gravity
                _levelAwardX += _levelAwardVelX;
                if (_levelAwardX > 800f - 50f)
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

    /// <summary>Coin::MouseDown for the level award: SeedLift + Tap2, start board fade.</summary>
    public bool CollectLevelAward()
    {
        if (!_levelAwardActive || _levelAwardCollecting || Phase != LevelPhase.Battle)
            return false;
        _levelAwardCollecting = true;
        _levelAwardCollectTicks = 0;
        _levelAwardFadeTotal = _levelAwardReward?.IsBlackFade == true ? 500 : 600;
        // r66 Coin::TryAutoCollectAfterLevelAward: FadeOutLevel auto-collects every standing
        // money coin (FROM_PRESENT sub-coins keep their own age-80 auto-collect).
        AutoCollectMoneyAfterLevelAward();
        // FadeOutLevel -> RefreshSeedPacketFromCursor: a plant held in the cursor is
        // dropped when the victory packet is collected.
        _selectedCard = -1;
        _shovelSelected = false;
        _levelAwardCollectStartX = _levelAwardX;
        _levelAwardCollectStartY = _levelAwardY;
        if (!ResumeAudioSilent) Audio.PlaySfx("seedlift.ogg", -3f);
        if (!ResumeAudioSilent) Audio.PlaySfx("tap2.ogg", -6f);
        StartWinMusic();
        LogResumeAction("award");
        GD.Print($"LEVEL level award collected seed={_levelAwardSeedId} " +
                 $"from=({_levelAwardCollectStartX:F1},{_levelAwardCollectStartY:F1}) -> (375,165)");
        return true;
    }

    private void StartWinMusic()
    {
        if (_winMusicStarted)
            return;
        _winMusicStarted = true;
        // Board::FadeOutLevel: StopAllMusic then FOLEY_WINMUSIC.
        if (!ResumeAudioSilent) Audio.StopMusic(0.5f);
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
        _shovelSelected = false;
        AwardScreenTicks = 0;
        // GOTY AwardScreen ctor (0x405780): normal plant awards call
        // MakeSureMusicIsPlaying(MUSIC_TUNE_ZEN_GARDEN) after the board is destroyed.
        // The pickup's FOLEY_WINMUSIC is only 4.421 s and this Phase is reached at the end
        // of the board fade (600 ticks ordinary, 500 ticks paper note), so it has already
        // ended before this tune begins.
        // The track is Reward.AwardMusic: null = paper note silent / all other awards zen_garden,
        // empty = explicitly silent (paper notes). No ordinal/level-id rule.
        var reward = Definition.Reward;
        var awardMusic = reward?.EffectiveAwardMusic ?? string.Empty;
        if (!ResumeAudioSilent)
        {
            if (!string.IsNullOrWhiteSpace(awardMusic))
                Audio.PlayAwardMusic(awardMusic, 0f, 0f);
            else if (reward != null)
                Audio.StopMusic(0f); // AwardScreen ctor: IsPaperNote() => StopAllMusic (no Zen Garden).
            if (reward?.IsPaperAward == true)
                Audio.PlaySfx("paper.ogg", 0f); // AwardScreen ctor: PlayFoley(FOLEY_PAPER) -> SOUND_PAPER once.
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
        if (!ResumeAudioSilent) Audio.StopMusic(0.5f);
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
        var handle = Bridge.Spawn(new ActorSpawnRequest(actorId, x, GetRowYForRow(Plan, row), row,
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
        if (!ResumeAudioSilent) Audio.StopMusic(0.5f);
        Audio.PlayCue("lose");
    }

    private static float GetRowYForRow(LevelPlan plan, int row) =>
        BoardGeometry.GridToPixelY(0, row, plan.Terrain) - 40f;

    private void LogPhase(LevelPhase phase, string reason)
    {
        _phaseLog.Add($"{Tick}:{phase}:{reason}");
        GD.Print($"LEVEL phase={phase} tick={Tick} timeline={TimelineTick} battle={BattleTick} reason={reason}");
    }

    // IActorSceneHost -----------------------------------------------------------------
    public BoardLayout Layout => new(Plan.Terrain, Plan.Rows);
    public Mt19937 Rng => _rng;

    public PlantTarget? TryFindPlantTarget(float worldX, int row) => null;

    public void SpawnProjectile(ActorProjectileRequest request)
    {
        _projectileRequests.Add(request);
        var definition = ResolveProjectileDefinition(request);
        // ProjectileInitialize FUN_0046c730: mShadowY (+0x4C) is anchored to the ground row
        // at spawn (GridToPixelY + 67), never to the muzzle/flight height mPosY.
        var shadowY = ProjectileShadow.InitialShadowY(request.X, request.Row, Plan.Terrain);
        var onHighGround = ProjectileShadow.IsHighGround(Plan.Terrain, request.X, request.Row);
        var projectile = BattleProjectile.Create(_nextProjectileId++, definition, request.X, request.Y,
            request.Row, request.VelocityX, request.Damage, shadowY, onHighGround, request.RangeFlags);
        _projectiles.Add(projectile);
        SpawnProjectileTrail(projectile);
    }

    private static ActorCatalog? _fallbackProjectileCatalog;

    /// <summary>r60: the bridge supplies the live ProjectileDefinition (Motion/Trail/Image/...);
    /// manual test requests without a definition fall back to the embedded catalog by id, and
    /// finally to a synthetic straight definition built from the request fields.</summary>
    private static ProjectileDefinition ResolveProjectileDefinition(ActorProjectileRequest request)
    {
        if (request.Definition is { } supplied)
            return supplied;
        _fallbackProjectileCatalog ??= ActorCatalog.LoadEmbedded();
        if (_fallbackProjectileCatalog.TryGetProjectile(request.ProjectileId, out var known))
            return known;
        return new ProjectileDefinition
        {
            Id = request.ProjectileId,
            Damage = request.Damage,
            Speed = MathF.Abs(request.VelocityX) > 0f ? MathF.Abs(request.VelocityX) : 3.33f,
            MaxAgeTicks = request.MaxAgeTicks,
            ChillTicks = request.ChillTicks,
            ChillSpeedFactor = request.ChillSpeedFactor,
            ChillCue = request.ChillCue,
            RangeFlags = request.RangeFlags,
        };
    }

    public void Report(ActorSceneEvent sceneEvent)
    {
        _actorEvents.Add(sceneEvent);
        if (string.Equals(sceneEvent.Kind, "HeadDropped", StringComparison.Ordinal))
            _headDroppedHandles.Add(sceneEvent.ActorId);
    }

    public void PlayCue(string cue)
    {
        // Actor 组件的 cue 名是原型名；AudioDirector 的验收 cue 表用 shoot。
        cue = cue switch
        {
            "throw" => "shoot",
            "snow_pea" => "shoot",
            _ => cue,
        };
        // r45: always reach the bridge; a silent replay runs Foley RNG plans muted and drops
        // non-Foley cues without sound/CueLog/private RNG.
        Audio.PlayCue(cue);
    }

    public int NextRandom(int maxExclusive) => _rng.NextBelow(maxExclusive);
}

/// <summary>
/// SeedPacket::CanPickUp outcome (r80). MouseDown checks !mActive before CanTakeSunMoney;
/// this project keeps the refresh counter as CooldownTicks, so both are reported separately.
/// Unavailable = no such battle card slot. Conveyor packets are always Ok here.
/// </summary>
public enum CardPickupResult
{
    Ok,
    Inactive,
    Cooldown,
    NotEnoughSun,
    Unavailable,
}

/// <summary>战斗卡槽状态（由 LevelDefinition seedBank / chooser 选择生成）。</summary>
public sealed class BattleCardState
{
    public int Slot { get; set; }
    /// <summary>CardCatalog canonical id (plant seedId or non-Actor card id like EXPLODE_O_NUT).</summary>
    public string CardId { get; init; } = string.Empty;
    public string SeedId { get; init; } = string.Empty;
    public int SeedIndex { get; init; }
    public string ActorId { get; init; } = string.Empty;
    public int Cost { get; init; }
    public int RechargeTicks { get; init; }
    public int CooldownTicks { get; set; }
    public bool ShowPrice { get; init; } = true;
    public bool FromConveyor { get; init; }
    /// <summary>Conveyor entry slide offset (drawn at 91 + 50*slot + OffsetX); 0 for normal seed bank.</summary>
    public float OffsetX { get; set; }
    public bool Active => !string.IsNullOrEmpty(CardId) || !string.IsNullOrEmpty(ActorId);
    public bool Ready => Active && CooldownTicks <= 0;
}

// r60: BattleProjectile is now the abstract class hierarchy in Actors/BattleProjectiles.cs
// (PeaProjectile / SnowPeaProjectile / PuffProjectile). The old flat record struct is gone.

/// <summary>
/// 原版 LawnMower 的运行时状态（FUN_00458000 / FUN_004586E0）：
/// mPosX/mPosY、mCounter（入场 0..100）、状态、击杀数。
/// </summary>
public sealed class MowerRuntime
{
    public int Row;
    public MowerPhase Phase = MowerPhase.Hidden;
    public float X = -160f;
    public int IntroTicks;
    public int RunTicks;
    public int ChompTicks;
    public int Kills;
    /// <summary>Reanimation::Update 的 float32 mAnimTime（0..1，REANIM_LOOP 回绕）。</summary>
    public float AnimTime;
    /// <summary>GetFrameTime 光标（REANIM_LOOP span=16；0..16）。</summary>
    public float AnimFrame;
    /// <summary>Last tick's mower speed after the bounce-slow-middle curve (px/tick).</summary>
    public float Speed;
}
