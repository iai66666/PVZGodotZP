using System.Text.Json.Serialization;
using PVZGodotZP.Core;

namespace PVZGodotZP.Data;

/// <summary>
/// 单关完整定义（schema v1）。每关一个 JSON 文件，位于 <c>src/Data/Levels/{id}.json</c>。
/// 这是关卡数据的唯一来源；<see cref="LevelDef"/> 只是供模拟层/表现层使用的兼容投影。
/// 字段说明见 docs/LEVEL_FORMAT.md。
/// </summary>
public sealed class LevelDefinition
{
    /// <summary>当前 schema 版本；加载器拒绝其他版本并给出可定位错误。</summary>
    /// <remarks>
    /// v2 = 对齐 wave-re 逆向提案：waves.points.pointMultiplier / budgets[]、waves.firstCountdownReplay、
    /// tutorial.requiredPlants / blockSpawningStates / steps[].state / onEnter。
    ///
    /// v3 = 统一 LevelScene 的关卡开局描述（全部可选，旧 v2 关卡继续有效）：
    /// background / intro（相机 keyframe、街道预览僵尸、预览音乐、hugewave）、
    /// lawn（unsoddedRows / sodRows / sodRoll / 粒子）、chooser、readySetPlant。
    /// 新增字段只描述数据，不允许按关卡 id 在代码里分支。
    /// </remarks>
    public const int CurrentSchemaVersion = 3;

    /// <summary>加载器接受的 schema 版本；新关卡写 v3，既有 49 关仍是 v2 并继续加载。</summary>
    public static readonly int[] SupportedSchemaVersions = { 2, 3 };

    [JsonRequired] public int SchemaVersion { get; set; }

    /// <summary>全局关卡序号（1 起）。目录/嵌入加载后必须连续。</summary>
    [JsonRequired] public int Index { get; set; }

    /// <summary>稳定 id，推荐 <c>area-sub</c>（如 1-1），全局唯一。</summary>
    [JsonRequired] public string Id { get; set; } = string.Empty;

    [JsonRequired] public int Area { get; set; }
    [JsonRequired] public int Sub { get; set; }

    /// <summary>关卡模式：adventure（默认）/ tutorial。见 <see cref="LevelVocab.LevelTypes"/>。</summary>
    public string Type { get; set; } = "adventure";

    /// <summary>玩法 handler；空表示与 <see cref="Type"/> 相同。新玩法在此挂接。</summary>
    public string Handler { get; set; } = string.Empty;

    /// <summary>
    /// v3 可选：已实现的可执行能力声明，与只描述数据形状的 schemaVersion 解耦。
    /// 当前仅 capabilities.levelScene：必须显式 true 才允许共享 LevelScene 路由执行；
    /// 缺省/false 时数据仍可加载、解释和携带 completion 等元数据，但真实启动保持 pending。
    /// 不按关卡 id 特判。
    /// </summary>
    public LevelCapabilitiesDefinition? Capabilities { get; set; }

    /// <summary>选关/存档界面显示名；空则使用 <see cref="Id"/>。</summary>
    public string DisplayName { get; set; } = string.Empty;

    [JsonRequired] public LevelTerrainDefinition Terrain { get; set; } = new();

    /// <summary>Gravestone spawn sites; null/empty = no gravestones (night levels use this).</summary>
    public LevelGravesDefinition? Graves { get; set; }

    /// <summary>r118: source Board::SpawnZombiesFromPool count for the final-wave pool-rising
    /// group (SpawnZombieWave sets mRiseFromGraveCounter=200 on the last wave; at zero
    /// SpawnZombiesFromGraves -> SpawnZombiesFromPool). Source aCount is 2 for pool levels
    /// 21,22,31,32 and 3 for every other pool level; kept as per-level data instead of a
    /// level-id branch. null / Count 0 = no pool-rising group.</summary>
    public LevelPoolRiseDefinition? PoolRise { get; set; }

    /// <summary>
    /// r141: fog (Board::StageHasFog / LeftFogColumn / fog state). null = no fog.
    /// enabled must be true only on terrain.kind=fog (4-10 Stormy Night has a bg4-like terrain but
    /// StageHasFog()==false; its migrated data sets fog.enabled=false). schemaVersion>=3 levels with
    /// terrain.kind=fog must declare this block explicitly (see LevelValidator.ValidateFog).
    /// </summary>
    public LevelFogDefinition? Fog { get; set; }

    /// <summary>
    /// r141 4-10 Stormy Night block (LawnApp::IsStormyNightLevel). enabled=true selects the
    /// Challenge storm state machine + DrawWeather + conveyor-stage semantics; terrain stays
    /// fog-like bg4 rows 2/3 pool but fog.enabled MUST be false (Board::StageHasFog excludes it).
    /// </summary>
    public LevelStormyNightDefinition? StormyNight { get; set; }

    [JsonRequired] public int StartingSun { get; set; }

    /// <summary>
    /// r66 generic coin-loot switch (Board::CanDropLoot proxy). Default true so every migrated
    /// or future level enables random zombie coin drops; set false in data to opt a level out.
    /// No level id or ordinal is consulted here: r77 represents the original first-run 1-x
    /// no-coin gate purely as data (1-1..1-10 are false; 2-1..2-10 and later levels stay true).
    /// </summary>
    public bool CoinDropEnabled { get; set; } = true;

    /// <summary>r66 optional data-driven coin-drop variants (generic first-coin guarantee/
    /// first-time upgrade-cost cap). Null = plain original Rand(30000) table only.</summary>
    public LevelCoinDropRuleDefinition? CoinDropRule { get; set; }

    /// <summary>
    /// 通用天降阳光开关：控制运行时是否实际倒计时并生成天空阳光。
    /// null = 由地形推导（StageIsNight：仅 night/fog 关闭，其余 day/pool/roof 开启）；
    /// true/false = 数据显式覆盖。传送带/保龄球/Whack 等模式即使此开关为 true 也可不生成天降。
    /// 本字段不单独决定 Board::Initialize 是否抽取初始倒计时 RNG，那由 RollInitialSkySun 控制。
    /// </summary>
    public bool? SkySunEnabled { get; set; }

    /// <summary>
    /// 通用初始天空阳光倒计时 RNG 开关（Board::Initialize 的 425 + Rand(276)）。
    /// null = 由地形与原版 StageIsNight 推导：day/pool/roof 抽；night/fog 不抽；
    /// 另若显式 skySunEnabled=true 则默认也抽，使启用后的天降有合法首倒计时。
    /// true/false = 数据显式覆盖。与实际是否生成天降（SkySunEnabled + 棋盘模式/传送带）独立。
    /// </summary>
    public bool? RollInitialSkySun { get; set; }

    [JsonRequired] public LevelSeedBankDefinition SeedBank { get; set; } = new();

    /// <summary>允许出现的僵尸 id 列表（点数模式抽怪池；显式脚本模式仅用于校验/展示）。</summary>
    public List<string> AllowedZombies { get; set; } = new();

    /// <summary>
    /// 规则变体选择（不是原版 GameMode）：仅决定 LevelRuntime 构造哪一个棋盘规则实现。
    /// 1-5 为 true + wallnut_bowling；仍按 adventure 结算奖励/存档。
    /// </summary>
    public bool IsMinigame { get; set; }

    /// <summary>minigame 规则 id（空 = 普通冒险）；已知值见 LevelVocab.MinigameModes。</summary>
    public string MinigameMode { get; set; } = string.Empty;

    /// <summary>R165: non-empty only on the standalone MiniGames-page variants built by MiniGameCatalog.
    /// Unlike isMinigame/minigameMode (the board rule shared with adventure 1-5/2-5/3-5), this marks
    /// the entry as a CHALLENGE-mode run: no adventure progression/seed reward, a challenge trophy
    /// record on clear, and return to the MiniGames selector. [JsonIgnore] because the 50 adventure
    /// JSON files keep their original semantics; variants are built programmatically from data.</summary>
    [JsonIgnore] public string ChallengeModeId { get; set; } = string.Empty;

    /// <summary>R165 survival: full definition for the 11 original Survival-page runs (5 normal, 5 hard,
    /// 1 verified Endless = original GAMEMODE_SURVIVAL_ENDLESS_STAGE_3 pool). Null on adventure levels.
    /// The block carries the original GameMode numeric (GetLevelRandSeed) and stage shape; the
    /// wave table itself is recomposed per stage by Simulation.SurvivalWaveComposer from the
    /// original Challenge::InitZombieWavesSurvival / Board::PickZombieWaves rules.</summary>
    public LevelSurvivalDefinition? Survival { get; set; }

    /// <summary>v1.0.21 Last Stand (MiniGames row15) rule block; null on every other level.
    /// Built programmatically by MiniGameCatalog.BuildLastStand; the runtime reads it via
    /// LevelRuntime.IsLastStandMode. Not minigameMode-based: 1051 Last Stand is a Challenge mode,
    /// not a board-rule override, and shares the normal day-pool board / seed chooser.</summary>
    public LevelLastStandDefinition? LastStand { get; set; }

    /// <summary>卡牌供应模式：空 = seedBank；weighted_pool = 通用传送带。与 minigame 正交。</summary>
    public string ConveyorMode { get; set; } = string.Empty;

    /// <summary>通用传送带配置（conveyorMode 非空时使用）。</summary>
    public LevelConveyorDefinition? Conveyor { get; set; }

    /// <summary>W5 M5: Bungee Blitz 特殊生成模式（原版 IsBungeeBlitzLevel 的 5-5）。
    /// 所有非 BUNGEE/ZAMBONI 的波次僵尸经 BungeeDropZombie 空投；旗9 仅5 BUNGEE。</summary>
    public LevelBungeeBlitzDefinition? BungeeBlitz { get; set; }

    /// <summary>Wall-nut Bowling 规则参数（minigameMode=wallnut_bowling 时使用；缺省也可运行）。</summary>
    public LevelWallnutBowlingDefinition? WallnutBowling { get; set; }

    /// <summary>Whack-a-Zombie 通用 minigame 参数（minigameMode=whack_a_zombie 时必填且 enabled=true）。</summary>
    public LevelWhackAZombieDefinition? WhackAZombie { get; set; }

    /// <summary>Little Trouble 规则参数（minigameMode=little_trouble 时必填且 enabled=true）。
    /// 原版 LawnApp::IsLittleTroubleLevel / Zombie.cpp:876 / Board.cpp:5396。</summary>
    public LevelLittleTroubleDefinition? LittleTrouble { get; set; }

    /// <summary>r141 4-5 Scary Potter / Vasebreaker 规则参数（minigameMode=scary_potter 时必填且 enabled=true）。
    /// 原版 Board::IsScaryPotterLevel / Challenge::ScaryPotterPopulate (3457-3596). 三阶段 pot 组成、
    /// 禁用列、叶伪装数、锤子 reanim/层/rate 全部是数据；无关卡 id 分支。</summary>
    public LevelScaryPotterDefinition? ScaryPotter { get; set; }

    [JsonRequired] public LevelWavesDefinition Waves { get; set; } = new();

    /// <summary>显式教学脚本；null 表示没有额外教学。</summary>
    public LevelTutorialDefinition? Tutorial { get; set; }

    /// <summary>关卡内定时脚本事件（刷僵尸、提示、奖励阳光、播放音效等）。</summary>
    public List<LevelSpecialEventDefinition> SpecialEvents { get; set; } = new();

    /// <summary>通关奖励；null 表示没有奖励数据。</summary>
    public LevelRewardDefinition? Reward { get; set; }

    /// <summary>
    /// v3 可选：通关结算语义（数据驱动，不按关卡 id 分支）。缺省 = 只推进进度/奖励；
    /// completion.finishesAdventure=true 表示通关本关即完成一轮冒险（原版
    /// LawnApp::UpdatePlayerProfileForFinishingLevel 的 mFinishedAdventure++），结算时写入
    /// UserProfile.AdventureFinished。读取方（SeedChooserPolicy / Selector）策略不变。
    /// </summary>
    public LevelCompletionDefinition? Completion { get; set; }
    /// <summary>W5 M10 final boss challenge config (data-driven, no level-id branches).</summary>
    public LevelBossDefinition? Boss { get; set; }
    /// <summary>v1.0.21 Column Like You See 'Em (Row 11): plant one seed into the whole column,</summary>
    /// fixed 750-tick inter-wave countdown, and the source StartLevel wave skip. Data only.</summary>
    public LevelColumnLikeDefinition? ColumnLike { get; set; }
    /// <summary>v1.0.21 Bobsled Bonanza (Row 12): every non-pool row starts with a permanent</summary>
    /// ice trail (Challenge::StartLevel 206-216). Null on every other level.</summary>
    public LevelBobsledBonanzaDefinition? BobsledBonanza { get; set; }
    /// <summary>v1.0.21 Zombie Nimble Zombie Quick (Row 13): Challenge::Update 1949-1952</summary>
    /// calls Board::UpdateGame a second time per 100 Hz board update. Null elsewhere.</summary>
    public LevelSpeedChallengeDefinition? SpeedChallenge { get; set; }
    /// <summary>v1.0.21 Invisi-ghoul (Row 5): body+shadow invisibility, row-5 early-wave exclusion.</summary>
    public LevelInvisiGhoulDefinition? InvisiGhoul { get; set; }
    /// <summary>v1.0.21 Portal Combat (Row 10): 4 portals, relocation counters, row weights.</summary>
    public LevelPortalCombatDefinition? PortalCombat { get; set; }

    /// <summary>重玩时的首波倒计时（tick）；0 表示与 <see cref="Waves"/>.FirstCountdown 相同。
    /// 例如 1-2 首通 5000 / 重玩 1800。</summary>
    public int FirstCountdownReplay { get; set; }

    /// <summary>R94 W5 M2: opt this v3 level into the generic finished-adventure replay schedule
    /// (Board.cpp611-615 +10 waves, aWave*2/5+1 points, flags every10). Set only on 5-2 so old
    /// golden replay fixtures outside the W5 M2 scope keep their existing first-time schedules.</summary>
    public bool FinishedAdventureReplaySchedule { get; set; }

    /// <summary>下一关 id；空表示没有下一关。加载时校验引用存在。</summary>
    public string NextLevel { get; set; } = string.Empty;

    public LevelMusicDefinition Music { get; set; } = new();

    public LevelUiDefinition Ui { get; set; } = new();

    public LevelPresentationDefinition Presentation { get; set; } = new();

    /// <summary>v3：背景贴图与其舞台偏移（缺省时回落到 <see cref="Presentation"/>）。</summary>
    public LevelBackgroundDefinition? Background { get; set; }

    /// <summary>v3：关卡开局 intro（相机、街道预览、音乐、hugewave）。null 表示直接铺草。</summary>
    public LevelIntroDefinition? Intro { get; set; }

    /// <summary>v3/r67：可选 Crazy Dave 开场脚本、铲子互动教程、More-Sun Advice 与卡槽升级推销。
    /// null = 没有任何 Dave / 教学（1-1、1-2、2-10 的豁免默认值）。</summary>
    public LevelDaveDefinition? Dave { get; set; }

    /// <summary>v3：草坪铺设（未铺草行、草皮行、SodRoll、粒子）。null 表示背景已铺好。</summary>
    public LevelLawnDefinition? Lawn { get; set; }

    /// <summary>v3：可选选卡流程配置（策略/额外池/音乐）。是否显示由 SeedChooserPolicy 按存档派生。</summary>
    public LevelChooserFlowDefinition? Chooser { get; set; }

    /// <summary>v3：可选 READY SET PLANT；1-1/1-2 数据均 enabled=true（无教学产品规则；原版首通 level&lt;=2 为 0）。</summary>
    public LevelReadySetPlantDefinition? ReadySetPlant { get; set; }

    /// <summary>是否是一个真正加载过的定义（手工构造的空对象返回 false）。</summary>
    [JsonIgnore]
    public bool IsDefined => SchemaVersion > 0 && !string.IsNullOrEmpty(Id);

    /// <summary>实际使用的 handler id；<see cref="Handler"/> 为空时回落到 <see cref="Type"/>。</summary>
    [JsonIgnore]
    public string HandlerId => string.IsNullOrEmpty(Handler) ? Type : Handler;

    /// <summary>显示名；缺省时使用 id。</summary>
    [JsonIgnore]
    public string EffectiveDisplayName => string.IsNullOrEmpty(DisplayName) ? Id : DisplayName;
}

/// <summary>地形/棋盘布局。</summary>
public sealed class LevelTerrainDefinition
{
    /// <summary>地形：day / night / pool / fog / roof（见 <see cref="LevelVocab.TerrainKinds"/>）。</summary>
    [JsonRequired] public string Kind { get; set; } = "day";

    /// <summary>行数；0 表示按地形推导（day/night/roof=5，pool/fog=6）。</summary>
    public int Rows { get; set; }

    /// <summary>可种植/可出怪的行（0 起）；空表示全部行。</summary>
    public List<int> PlayableRows { get; set; } = new();
}

/// <summary>Gravestone spawn sites (schema v2). One entry per column; rows are chosen randomly at board init.</summary>
public sealed class LevelGravesDefinition
{
    public List<LevelGraveColumnDefinition> Columns { get; set; } = new();

    /// <summary>入场墓碑升起阶段时长（tick）；普通夜 1000，Whack 无入场升起=0。
    /// 只描述入场时间线，不改变 Columns 的随机格计划。0..2000。</summary>
    public int RevealTicks { get; set; }
}

/// <summary>r118: final-wave pool-rising zombie group (Board::SpawnZombiesFromPool aCount).</summary>
public sealed class LevelPoolRiseDefinition
{
    /// <summary>Source aCount: 2 for levels 21/22/31/32, 3 for every other pool level.</summary>
    public int Count { get; set; }
}

/// <summary>
/// r141: data-driven fog block replacing Board::StageHasFog / Board::LeftFogColumn.
///   enabled      - Board::StageHasFog (true only with terrain.kind=fog; 4-10 stormy sets false)
///   leftColumn   - Board::LeftFogColumn (0..8, 0-based; required when enabled=true)
///   rollInTick   - optional cutscene tick (ms) where CutScene::Update starts its fog roll-in
///                  countdown; null = original formula 5950 + sodTicks + graveStoneTicks + daveTicks
/// </summary>
public sealed class LevelFogDefinition
{
    public bool Enabled { get; set; } = true;
    public int LeftColumn { get; set; } = -1;
    public int? RollInTick { get; set; }

    /// <summary>
    /// r141 optional override of CutScene mFogTime (ticks) added before ReadySetPlant/BattleStart
    /// (CutScene.cpp 837-844/1286/1419). null = original formula
    /// FogRules.FogTimeTicks(sodTicks, lawn.MowerEntryTicks) (= 1950-sod-mower; fog levels have
    /// mSodTime 0, so 1400 with the default 550 mower entry). Ignored when Enabled=false.
    /// </summary>
    public int? FogTimeTicks { get; set; }
}

/// <summary>
/// r141 4-10 Stormy Night flag (Board StageHasFog excludes IsStormyNightLevel; Challenge.cpp
/// 124-129 / 200-204 / 1712-1762 state machine; DrawWeather 2777-2865; Music::StartGameMusic
/// 584-585 StopAllMusic). The source constants themselves live in Core.StormyNightRules;
/// this block is the per-level capability switch (never inferred from terrain alone).
/// </summary>
public sealed class LevelStormyNightDefinition
{
    public bool Enabled { get; set; } = true;
}

/// <summary>Gravestones for one board column.</summary>
public sealed class LevelGraveColumnDefinition
{

    /// <summary>Board column (0..8).</summary>
    public int Column { get; set; }

    /// <summary>Number of gravestones in this column (1..rows).</summary>
    public int Count { get; set; } = 1;

    /// <summary>Animation counter = -Rand(CounterRandomRange); original uses 50.</summary>
    public int CounterRandomRange { get; set; } = 50;
}

/// <summary>开局卡槽（seed bank）。</summary>
public sealed class LevelSeedBankDefinition
{
    /// <summary>locked（固定卡槽）/ auto（按数据自动填槽）/ chooser（玩家选卡）。见 <see cref="LevelVocab.SeedBankModes"/>。</summary>
    [JsonRequired] public string Mode { get; set; } = "locked";

    /// <summary>卡槽上限（1..10，默认 10）。</summary>
    public int Capacity { get; set; } = 10;

    /// <summary>明确的 SEED id 列表（locked/auto 模式按顺序放入卡槽）。</summary>
    public List<string> Seeds { get; set; } = new();

    /// <summary>chooser 模式的选卡规则；locked/auto 时可为 null。</summary>
    public LevelChooserDefinition? Chooser { get; set; }
}

/// <summary>选卡界面规则。</summary>
public sealed class LevelChooserDefinition
{
    /// <summary>必须选择的张数。</summary>
    public int Required { get; set; }

    /// <summary>可选卡池（SEED id 列表）；空表示全部已解锁植物。</summary>
    public List<string> Pool { get; set; } = new();
}

/// <summary>波次规则：显式脚本与点数预算二选一。</summary>
public sealed class LevelWavesDefinition
{
    /// <summary>r109: default same-wave stagger interval (100Hz ticks; 20 = 0.2 s per follower).</summary>
    public const int DefaultSpawnStaggerTicks = 20;

    /// <summary>script（显式脚本）/ points（点数预算）。</summary>
    [JsonRequired] public string Mode { get; set; } = "points";

    /// <summary>波数（script 模式必须等于 script 长度）。</summary>
    [JsonRequired] public int Count { get; set; }

    /// <summary>首波倒计时（tick）；script 模式必须等于第 0 波的 countdown。</summary>
    [JsonRequired] public int FirstCountdown { get; set; }
    /// <summary>v1.0.21: first wave index spawned at battle start (source Challenge::StartLevel</summary>
    /// Column sets mCurrentWave=9 before the 2400-tick first countdown). 0 = original start.</summary>
    public int StartIndex { get; set; }
    /// <summary>v1.0.21 B15: source mZombieCountDownStart for the first wave stays 1800
    /// (Board::InitZombieWaves 1247) when Challenge::StartLevel overrides only mZombieCountDown
    /// (Pogo 5500 / Bobsled 4500 / Column 2400). 0 = same as FirstCountdown.</summary>
    public int FirstCountdownStart { get; set; }

    /// <summary>显式波次脚本（script 模式必填）。</summary>
    public List<LevelScriptWaveDefinition> Script { get; set; } = new();

    /// <summary>点数预算规则（points 模式必填）。</summary>
    public LevelPointRulesDefinition? Points { get; set; }

    /// <summary>大波预警规则（两种模式共用）。</summary>
    public LevelHugeWaveDefinition HugeWave { get; set; } = new();

    /// <summary>血量阈值提前推进规则（points 模式生效）。</summary>
    public LevelHealthAdvanceDefinition HealthAdvance { get; set; } = new();

    /// <summary>r109 同一波内后续僵尸上板的错峰间隔（100Hz tick）。原版 1.0.0.1051 整波同 tick
    /// 创建（RNG/血量仍按原版在该 tick 一次消耗），16:9 扩展视野会看到整批瞬间出现；本字段让
    /// 后续僵尸以 Staged 方式预创建、每隔该 tick 释放上板。0 = 原版整波同 tick 上板。</summary>
    public int SpawnStaggerTicks { get; set; } = DefaultSpawnStaggerTicks;
}

/// <summary>脚本模式的一波：倒计时 + 精确僵尸列表。</summary>
public sealed class LevelScriptWaveDefinition
{
    /// <summary>本波距上一波出怪（第 0 波为开局）的 tick 数。</summary>
    public int Countdown { get; set; }

    /// <summary>是否旗帜波（影响旗帜僵尸起点、大波与 UI）。</summary>
    public bool Flag { get; set; }

    /// <summary>是否触发大波预警；null 表示跟随 <see cref="Flag"/>。</summary>
    public bool? HugeWave { get; set; }

    /// <summary>本波僵尸 id 列表（按生成顺序）。</summary>
    public List<string> Zombies { get; set; } = new();
}

/// <summary>大波预警规则。</summary>
public sealed class LevelHugeWaveDefinition
{
    /// <summary>大波预警时长（tick，默认 750）。</summary>
    public int WarningTicks { get; set; } = 750;

    /// <summary>倒计时走到该值（默认 5）时触发预警。</summary>
    public int TriggerAtCountdown { get; set; } = 5;

    /// <summary>大波/旗帜波预警期间显示的文案本地化 key（默认原版 [ADVICE_HUGE_WAVE]）；空字符串 = 不显示文字。仅预警期显示，隐藏与 WarningTicks 同周期。</summary>
    public string WarningTextKey { get; set; } = "ADVICE_HUGE_WAVE";
}

/// <summary>点数模式规则。默认值为 1.0.0.1051 现行生成算法的参数。</summary>
public sealed class LevelPointRulesDefinition
{
    /// <summary>第 0 波点数。</summary>
    public int BasePoints { get; set; } = 1;

    /// <summary>每多少波点数增长一次。</summary>
    public int PointsEveryWaves { get; set; } = 3;

    /// <summary>每次增长的点数。</summary>
    public int PointsStep { get; set; } = 1;

    /// <summary>逐波覆盖点数，键为波序号（0 起，JSON 字符串键）。</summary>
    public Dictionary<string, int> PointsByWave { get; set; } = new();

    /// <summary>每波僵尸数上限（默认 50）。</summary>
    public int MaxZombiesPerWave { get; set; } = 50;

    /// <summary>显式旗帜波序号；非空时忽略 <see cref="FlagWaveEvery"/>。</summary>
    public List<int> FlagWaves { get; set; } = new();

    /// <summary>每隔多少波出现旗帜波；0 表示没有旗帜波。
    /// 波数少于该值时按波数取模（与现行算法一致）。</summary>
    public int FlagWaveEvery { get; set; } = 10;

    /// <summary>旗帜波点数倍率。</summary>
    public double FlagPointMultiplier { get; set; } = 2.5;

    /// <summary>旗帜波先塞入的普通僵尸数上限。</summary>
    public int FlagPlainZombieCap { get; set; } = 8;

    /// <summary>旗帜波先塞入的普通僵尸 id。</summary>
    public string FlagPlainZombie { get; set; } = "ZOMBIE";

    /// <summary>旗帜波先塞入的旗帜僵尸 id；空表示不塞。</summary>
    public string FlagZombie { get; set; } = "FLAG_ZOMBIE";

    /// <summary>最后一波是否补齐本关允许的全部僵尸类型。</summary>
    public bool FinalWaveAddAllAllowed { get; set; } = true;
    /// <summary>1051 Board.cpp:2446: Pogo Party / Bobsled Bonanza / Air Raid skip the
    /// FirstAllowedWave and points &gt;= zombie value gate when picking wave zombies.</summary>
    public bool IgnoreValueAndFirstAllowedGate { get; set; }

    /// <summary>新僵尸登场（按起始关卡自动识别或显式指定）。</summary>
    public LevelIntroductionDefinition Introduction { get; set; } = new();

    /// <summary>普通波倒计时。</summary>
    public LevelCountdownDefinition Countdown { get; set; } = new();

    /// <summary>抽怪池策略：allowedZombies（默认）/ autoByStartingLevel。</summary>
    public string ZombiePool { get; set; } = "allowedZombies";

    /// <summary>关卡点数倍率（原版按关卡分支：1-5/3-5 ×4；1-10/2-10/3-10/4-10 ×3；5-5 ×2；其余 ×1）。</summary>
    public double PointMultiplier { get; set; } = 1.0;

    /// <summary>逐波预算（wave-re 逆向产物）。为空时表示该关只有公式参数，预算待补。</summary>
    public List<LevelWaveBudgetDefinition> Budgets { get; set; } = new();
}

/// <summary>
/// 逐波点数预算（1.0.0.1051 逆向）。字段与 wave-re 提案一致。
/// 接最终生成时的顺序：forcedZombies → missingZombies → 剩余 spendBudget 做加权补足；
/// basePoints/pointsAfterFlag/pointsAfterMultiplier/pointsAfterMissing 是逆向记账轨迹，
/// 供对拍与调试；运行时以 forcedZombies/missingZombies/spendBudget 为准。
/// </summary>
public sealed class LevelWaveBudgetDefinition
{
    /// <summary>波序号（0 起）。</summary>
    public int Index { get; set; }

    /// <summary>是否旗帜波。</summary>
    public bool IsFlag { get; set; }

    /// <summary>本波基础点数（wave/3+1 等公式的结果）。</summary>
    public int BasePoints { get; set; }

    /// <summary>旗帜波先塞入的普通僵尸数量（非旗帜波为 0）。</summary>
    public int PlainNormals { get; set; }

    /// <summary>加入普通/旗帜僵尸后的点数（逆向记账值）。</summary>
    public int PointsAfterFlag { get; set; }

    /// <summary>本波实际使用的点数倍率。</summary>
    public double PointMultiplier { get; set; } = 1.0;

    /// <summary>乘倍率后的点数（逆向记账值）。</summary>
    public int PointsAfterMultiplier { get; set; }

    /// <summary>本波登场僵尸 id；null 表示没有。</summary>
    public string? IntroZombie { get; set; }

    /// <summary>按顺序强制写入的僵尸 id（普通/旗帜/登场/巨人等）。</summary>
    public List<string> ForcedZombies { get; set; } = new();

    /// <summary>最后一波补齐的僵尸 id（原版 PutInMissingZombies）。</summary>
    public List<string> MissingZombies { get; set; } = new();

    /// <summary>补齐后的剩余点数（逆向记账值）。</summary>
    public int PointsAfterMissing { get; set; }

    /// <summary>本波剩余的加权抽取点数。</summary>
    public int SpendBudget { get; set; }
}

/// <summary>点数模式下的「新僵尸登场」规则。</summary>
public sealed class LevelIntroductionDefinition
{
    /// <summary>显式僵尸 id；空表示按 startingLevel == 关卡序号自动识别。</summary>
    public string Zombie { get; set; } = string.Empty;

    /// <summary>在中间波（NumWaves/2）加入。</summary>
    public bool AddAtHalf { get; set; } = true;

    /// <summary>在最后一波加入。</summary>
    public bool AddAtFinal { get; set; } = true;
}

/// <summary>点数模式的波次间隔。</summary>
public sealed class LevelCountdownDefinition
{
    /// <summary>普通波基础间隔（tick）。</summary>
    public int Normal { get; set; } = 2500;

    /// <summary>普通波随机附加范围（0..RandomRange）。</summary>
    public int RandomRange { get; set; } = 600;

    /// <summary>旗帜波后的间隔（tick）。</summary>
    public int AfterFlag { get; set; } = 4500;
}

/// <summary>血量阈值提前推进规则。</summary>
public sealed class LevelHealthAdvanceDefinition
{
    /// <summary>下一波血量阈值下限比例（默认 0.5）。</summary>
    public double MinFraction { get; set; } = 0.5;

    /// <summary>下一波血量阈值上限比例（默认 0.65）。</summary>
    public double MaxFraction { get; set; } = 0.65;

    /// <summary>提前推进后的倒计时下限（tick，默认 200）。</summary>
    public int FloorCountdown { get; set; } = 200;

    /// <summary>至少经过多少 tick 才允许提前推进（默认 400）。</summary>
    public int MinElapsedTicks { get; set; } = 400;
}

/// <summary>显式教学脚本（1-1 状态机）。</summary>
public sealed class LevelTutorialDefinition
{
    public bool Enabled { get; set; } = true;

    /// <summary>需要种下多少株植物才进入完成状态（1-1 = 2）。</summary>
    public int RequiredPlants { get; set; }

    /// <summary>这些教学状态下出怪倒计时不推进（1-1 = [1,2,3]）。</summary>
    public List<int> BlockSpawningStates { get; set; } = new();

    public List<LevelTutorialStepDefinition> Steps { get; set; } = new();

    // v1.0.23: original 1051 Board::SetTutorialState / UpdateTutorial (1-1 states 1-4,
    // 1-2 states 5-8). All texts, styles, timers, arrow slots and countdown overrides
    // come from this block; the runtime keeps only the original transition graph.
    public bool FirstAdventureOnly { get; set; } = true;
    /// <summary>Original tutorial family: "level1" (1-1) or "level2" (1-2).</summary>
    public string Kind { get; set; } = string.Empty;
    public int InitialState { get; set; }
    public int PlantsToComplete { get; set; } = 2;
    public int SunflowersToComplete { get; set; } = 3;
    public string SunflowerSeedId { get; set; } = "SUNFLOWER";
    public int SunflowerPacketSlot { get; set; } = 1;
    /// <summary>Per-state display/timer data. Several entries may share State; the first
    /// matching plant-count branch wins (MinPlants inclusive, MaxPlants inclusive, -1 = none).</summary>
    public List<LevelTutorialEntryDefinition> Entries { get; set; } = new();
    /// <summary>1-2 startup: DisplayAdvice(ADVICE_PLANT_SUNFLOWER1, TUTORIAL_LEVEL2) + timer=500.</summary>
    public LevelTutorialAdviceDefinition? StartAdvice { get; set; }
    public int StartTimerTicks { get; set; }
    /// <summary>UpdateTutorial timer==0: state 1 -> ADVICE_CLICK_PEASHOOTER + arrow 0;
    /// states 5/6/7 -> ADVICE_PLANT_SUNFLOWER2.</summary>
    public LevelTutorialAdviceDefinition? TimerAdvice { get; set; }
    /// <summary>1-2 states 5/6/7 while first wave not started and zombie countdown == 750.</summary>
    public LevelTutorialAdviceDefinition? FirstWaveAdvice { get; set; }
    public int FirstWaveCountdownTicks { get; set; } = 750;
    /// <summary>1051 Board::Plant state 6: planted SUNFLOWER and count == 2.</summary>
    public LevelTutorialAdviceDefinition? SecondSunflowerAdvice { get; set; }
    /// <summary>SeedPacket::Draw tutorial gray flash (GetFlashingColor(mainCounter,75)).</summary>
    public LevelTutorialFlashDefinition? Flash { get; set; }
}

/// <summary>v1.0.23 tutorial state entry (see LevelTutorialDefinition.Entries).</summary>
public sealed class LevelTutorialEntryDefinition
{
    public int State { get; set; }
    public int MinPlants { get; set; }
    public int MaxPlants { get; set; } = -1;
    public string AdviceKey { get; set; } = string.Empty;
    public string MessageStyle { get; set; } = string.Empty;
    public bool ClearAdvice { get; set; }
    /// <summary>-2 = leave unchanged, -1 = disarm, otherwise timer value.</summary>
    public int TimerTicks { get; set; } = -2;
    /// <summary>-2 = unchanged, -1 = TutorialArrowRemove, >= 0 = TutorialArrowShow at packet slot.</summary>
    public int ArrowSlot { get; set; } = -2;
    public int SunCountdownTicks { get; set; } = -1;
    public int ZombieCountdownTicks { get; set; } = -1;
    public int ZombieCountdownStartTicks { get; set; } = -1;
    /// <summary>Set both zombie countdown and start to this value when currentWave == 0.</summary>
    public int ZombieCountdownIfWaveZeroTicks { get; set; } = -1;
}

/// <summary>v1.0.23 tutorial advice descriptor: key + MessageStyle name.</summary>
public sealed class LevelTutorialAdviceDefinition
{
    public string AdviceKey { get; set; } = string.Empty;
    public string MessageStyle { get; set; } = string.Empty;
    public int ArrowSlot { get; set; } = -1;
}

/// <summary>v1.0.23 tutorial seed packet gray flash descriptor.</summary>
public sealed class LevelTutorialFlashDefinition
{
    public int State { get; set; }
    public int Slot { get; set; }
    public bool RequireTimerMinusOne { get; set; }
}

/// <summary>教学脚本的一步（状态 + 触发 + 动作）。</summary>
public sealed class LevelTutorialStepDefinition
{
    /// <summary>该步进入的教学状态号（0 起）。</summary>
    public int State { get; set; }

    /// <summary>触发条件，见 <see cref="LevelVocab.TutorialTriggers"/>。</summary>
    public string Trigger { get; set; } = "levelStart";

    /// <summary>trigger=tick 时的 tick 数；-1 表示不使用。</summary>
    public int AtTick { get; set; } = -1;

    /// <summary>trigger=waveStarted 时的波序号；-1 表示不使用。</summary>
    public int AtWave { get; set; } = -1;

    /// <summary>可选的提示文本（原版教学文案不在数据内，表现层可用本地化文本）。</summary>
    public string Text { get; set; } = string.Empty;

    /// <summary>动作，见 <see cref="LevelVocab.TutorialActions"/>。</summary>
    public string Action { get; set; } = "hint";

    /// <summary>需要高亮的 UI 区域，见 <see cref="LevelVocab.TutorialHighlights"/>；空表示无。</summary>
    public string Highlight { get; set; } = string.Empty;

    /// <summary>进入该状态时写入的计时器（1-1 用 200/100）。</summary>
    public LevelTutorialOnEnterDefinition? OnEnter { get; set; }
}

/// <summary>教学状态进入时写入的计时器（tick）。null = 不修改。</summary>
public sealed class LevelTutorialOnEnterDefinition
{
    /// <summary>天空阳光倒计时（1-1 状态 3 = 200）。</summary>
    public int? SunCountdownTicks { get; set; }

    /// <summary>僵尸出怪倒计时（1-1 状态 4 = 100）。</summary>
    public int? ZombieCountdownTicks { get; set; }

    /// <summary>僵尸出怪倒计时起点（用于血量阈值/进度显示）。</summary>
    public int? ZombieCountdownStartTicks { get; set; }
}

/// <summary>关卡内定时特殊事件。</summary>
public sealed class LevelSpecialEventDefinition
{
    /// <summary>事件类型，见 <see cref="LevelVocab.SpecialEventTypes"/>。</summary>
    public string Type { get; set; } = string.Empty;

    /// <summary>绝对 tick 触发；-1 表示不使用。</summary>
    public int AtTick { get; set; } = -1;

    /// <summary>该波开始时触发；-1 表示不使用。</summary>
    public int AtWave { get; set; } = -1;

    /// <summary>spawnZombie 的僵尸 id。</summary>
    public string Zombie { get; set; } = string.Empty;

    /// <summary>spawnZombie 的行；-1 表示随机可玩行。</summary>
    public int Row { get; set; } = -1;

    /// <summary>spawnZombie 的数量（默认 1）。</summary>
    public int Count { get; set; } = 1;

    /// <summary>grantSun 的阳光数量。</summary>
    public int Value { get; set; }

    /// <summary>hint 的文本。</summary>
    public string Text { get; set; } = string.Empty;

    /// <summary>playSound 的音效名。</summary>
    public string Sound { get; set; } = string.Empty;
}

/// <summary>
/// r66 optional coin-drop variant data (no level id in code). All limits are wave/currency
/// numbers from the reference's original first-time tutorial paths:
///   * FirstCoinGuaranteeAfterWave: when &gt;= 0 and !mDroppedFirstCoin and current wave &gt; value,
///     the already-consumed Rand(30000) result is replaced by FirstCoinForcedHit (original
///     first-time mLevel==11 forced 1000 = silver; data 2-1 uses 5/1000).
///   * FirstCoinUpgradeCostCap: original first-time 2-1 checks candidate value + 5*unusedMowers
///     + wallet + coins-in-flight &lt; next slot upgrade price. DISABLED by default so
///     2-1 still drops even with a saved wallet (r77 keeps this first-area rule);
///     a level can opt in by setting true in JSON and the generic rule is unit-tested.
///   * FirstCoinBouncyArrow: original first silver/gold of that first-time tutorial gets the
///     bouncy arrow and the extended 1500-tick disappear time; only first coin when guarantee fires.
/// </summary>
public sealed class LevelCoinDropRuleDefinition
{
    /// <summary>-1/null = no forced first coin. Otherwise current wave index must be &gt; this value.</summary>
    public int? FirstCoinGuaranteeAfterWave { get; set; }
    /// <summary>Replacement hit consumed AFTER Rand(30000) (original 1000).</summary>
    public int FirstCoinForcedHit { get; set; } = 1000;
    /// <summary>Opt-in original first-time 2-1 upgrade-cost cap (off by user rule).</summary>
    public bool FirstCoinUpgradeCostCap { get; set; }
    /// <summary>Original CoinGetsBouncyArrow + extended disappear time for the guaranteed coin.</summary>
    public bool FirstCoinBouncyArrow { get; set; } = true;
}

/// <summary>通关奖励。</summary>
public sealed class LevelRewardDefinition
{
    /// <summary>奖励的 SEED id 列表（解锁新植物）。非植物奖励不写 seeds。</summary>
    public List<string> Seeds { get; set; } = new();

    /// <summary>额外写入 profile.Unlocks 的非植物奖励 token（如 shovel 的 SHOVEL / 后续 profile 能力）。</summary>
    public List<string> UnlockIds { get; set; } = new();

    /// <summary>奖励金币数。</summary>
    public int Money { get; set; }

    /// <summary>奖励展示文本。</summary>
    public string Text { get; set; } = string.Empty;

    /// <summary>奖励类型：seed = 新植物卡包（默认）/ trophy = 奖杯 / note = 便条（黑场且默认不播 Award 音乐）/ shovel = 铁铲道具 / almanac = 郊区图鉴 / carkeys = 3-4 的疯狂戴夫车钥匙（AwardScreen 三行道具页，Continue 后打开商店）/ taco = 4-4 的 magic taco（COIN_TACO 掉落 + 三行 AwardScreen + 下一关商店 601→603 换 1 钻石）。</summary>
    public string Kind { get; set; } = "seed";

    /// <summary>奖励主 SeedId：掉落卡包与 AwardScreen 展示它；空 = Seeds 第一项。seed 类奖励使用。</summary>
    public string SeedId { get; set; } = string.Empty;

    /// <summary>掉落实物贴图（非 seed 类）：空 = trophy 用 trophy_hi_res.png、shovel 用 Shovel_hi_res.png、carkeys 用 CarKeys.png；seed 由 SeedPacketRenderer 按 SeedId 合成卡包。</summary>
    public string DropTexture { get; set; } = string.Empty;

    /// <summary>掉落绘制缩放；null = seed 1.0 / 普通 COIN_TROPHY 0.5 / money_bag 0.5 / gold_sunflower 0.6 / shovel 0.5。银向日葵由 reward JSON 显式 dropScale=0.6。</summary>
    public float? DropScale { get; set; }

    /// <summary>掉落实物横向 cel 数（原版 IMAGE_SUNFLOWER_TROPHY 两格条）；null/1 = 整张贴图。只控制掉落绘制，不影响 AwardScreen.awardArtCel*。</summary>
    public int? DropTextureCelCount { get; set; }

    /// <summary>掉落实物 0 基 cel 列号；仅 DropTextureCelCount &gt; 1 时生效（0=银向日葵，1=金向日葵）。</summary>
    public int DropTextureCel { get; set; }

    /// <summary>非 seed 掉落绘制贴图的最终视觉中心相对掉落原点的 X 偏移；null = 按 Kind 的原版 Coin::Draw 几何（shovel=38；note=39；almanac/carkeys/taco/watering_can=40；普通 COIN_TROPHY=41.5；money_bag=45.5；gold_sunflower=73.5）。本端口始终围绕视觉中心绘制，因此 scale==1 的原版左上角分支要换算成 top-left+半宽；不能用左上角当中心。</summary>
    public float? DropOffsetX { get; set; }

    /// <summary>非 seed 掉落绘制贴图的最终视觉中心相对掉落原点的 Y 偏移；null = 原版 Coin::Draw 几何（shovel=42.5；note=26；almanac/carkeys/taco/watering_can=40；普通 COIN_TROPHY=36.5；money_bag=46.5；gold_sunflower=134.5）。</summary>
    public float? DropOffsetY { get; set; }

    /// <summary>落物落地后附着的 pickup 粒子系统（原版 Coin::Update→AddTodParticle；所有 IsLevelAward 的 CoinGetsBouncyArrow=true）：空 = 按 Kind 默认（seed=seed_packet；shovel/note/almanac/carkeys/taco/watering_can/trophy/gold_sunflower/money_bag=award_pickup_arrow；其余 none）；none 可禁用。</summary>
    public string DropPickupEffect { get; set; } = string.Empty;

    /// <summary>落地 pickup 粒子系统原点相对掉落原点的 X 偏移；null = 原版 Coin::Update 508-529（seed=25；shovel/almanac/carkeys/taco/watering_can=40；note=39；普通 COIN_TROPHY=43.5=mWidth83/2+2；money_bag=47.5=mWidth91/2+2；gold_sunflower=72.5=mWidth157/2−6）。</summary>
    public float? DropPickupOffsetX { get; set; }

    /// <summary>落地 pickup 粒子系统原点相对掉落原点的 Y 偏移；null = seed=-25；shovel/almanac/carkeys/taco/watering_can=-20；note=-34；普通 COIN_TROPHY=-28.5；money_bag=-23=mHeight78/2−60−2；gold_sunflower=34.5=mHeight269/2−60−40（AwardPickupArrow glow emitter 再加 +62）。</summary>
    public float? DropPickupOffsetY { get; set; }

    /// <summary>收集飞行阶段 Award.xml 光束/光晕及目标点相对掉落原点的 X 偏移（原版 Coin::Collect 用 mWidth/2,mHeight/2）；null = 80px 特殊道具40；note39；seed25；普通 COIN_TROPHY 41.5；money_bag45.5；gold_sunflower78.5。</summary>
    public float? DropCollectCenterX { get; set; }

    /// <summary>收集飞行阶段 Award.xml 光束/光晕及目标点相对掉落原点的 Y 偏移；null = 80px 特殊道具40；note26；seed35；普通 COIN_TROPHY31.5；money_bag39；gold_sunflower134.5。</summary>
    public float? DropCollectCenterY { get; set; }

    /// <summary>关卡淡出填充色：null = 按 Kind 默认（note→black，其余→white）；white / black 可显式覆盖。</summary>
    public string? Fade { get; set; }

    /// <summary>AwardScreen 背景音乐 track id；null = 按呈现默认（paper note 静音，其余 zen_garden），空串 = 明确静音。</summary>
    public string? AwardMusic { get; set; }

    /// <summary>AwardScreen 标题本地化 key；空 = 按 Kind 默认（seed→NEW_PLANT / trophy→GOT_TROPHY / note→FOUND_NOTE / shovel→GOT_SHOVEL）。</summary>
    public string AwardTitleKey { get; set; } = string.Empty;

    /// <summary>AwardScreen 道具名本地化 key（DrawBottom 第二行）；空且非 shovel = 沿用旧通用图标页；shovel 默认 SHOVEL。</summary>
    public string AwardNameKey { get; set; } = string.Empty;

    /// <summary>AwardScreen 文案本地化 key（DrawBottom 第三行）；空且非 shovel = 回退旧的 Text 原文；shovel 默认 SHOVEL_DESCRIPTION。</summary>
    public string AwardDescriptionKey { get; set; } = string.Empty;

    /// <summary>AwardScreen 展示图；空 = shovel 用 Shovel_hi_res.png，其余回退 DropTexture。</summary>
    public string AwardArt { get; set; } = string.Empty;

    /// <summary>AwardScreen 展示图左上角 X（800×600 画布）；null = 水平居中。仅带 AwardNameKey 的三行道具页使用。</summary>
    public float? AwardArtX { get; set; }

    /// <summary>AwardScreen 展示图左上角 Y；null = 原版道具页的 137。</summary>
    public float? AwardArtY { get; set; }

    /// <summary>AwardScreen 展示图缩放；null = 1。</summary>
    public float? AwardArtScale { get; set; }

    /// <summary>AwardScreen 展示图横向 cel 数（原版 Image::mNumCols）；null/1 = 整张。>1 时只裁一个竖直 cel；
    /// 例如 5-10 的 Sunflower_trophy.png 为 2 列（0=银杯，1=金杯）。</summary>
    public int? AwardArtCelCount { get; set; }

    /// <summary>AwardScreen 展示图 cel 列号（0 基）；仅 AwardArtCelCount &gt; 1 时生效，默认 cel0。</summary>
    public int AwardArtCel { get; set; }

    /// <summary>AwardScreen 主按钮的 Y 偏移；null = paper note(AwardScreen::ctor &lt;IsPaperNote&gt; y+=20) 为 20，其余为 0。</summary>
    public float? AwardButtonOffsetY { get; set; }

    /// <summary>AwardScreen 主按钮的本地化 key；空 = carkeys 用 CONTINUE_BUTTON（原版 aLevel==25），其余 NEXT_LEVEL_BUTTON（数据驱动，如 almanac 用 VIEW_ALMANAC_BUTTON）。</summary>
    public string AwardButtonLabelKey { get; set; } = string.Empty;

    /// <summary>AwardScreen 主按钮的通用动作：空 = 直接进入下一关；"openAlmanac" = 先打开局内图鉴，关闭后继续下一关；"openStore" = 原版 3-4 的 Continue 先打开商店，关闭后继续下一关。</summary>
    public string AwardAction { get; set; } = string.Empty;

    /// <summary>AwardAction=openStore 时传给 StoreScreenOverlay 的内置对话起点（原版 StoreScreen::SetupForIntro(theDialogIndex)）：carkeys/aLevel25 = 301；taco/aLevel35 = 601。null = 按 Kind 默认。</summary>
    public int? AwardStoreIntro { get; set; }

    /// <summary>纸便条的逻辑 id（note1..note4/finalNote）；仅作数据/诊断标识，代码绝不按它选择关卡或分支。</summary>
    public string NoteId { get; set; } = string.Empty;

    /// <summary>AwardScreen note 页的放大背景贴图（AwardScreen::Draw：Background1/2 画到 800x600 的 (-700,-300,2800,1200) 区域）；空 = background1.jpg。</summary>
    public string NoteBackgroundTexture { get; set; } = string.Empty;
    public float? NoteBackgroundX { get; set; }
    public float? NoteBackgroundY { get; set; }
    public float? NoteBackgroundWidth { get; set; }
    public float? NoteBackgroundHeight { get; set; }

    /// <summary>便条纸本体 RGBA 贴图（原版 ZombieNote 的 JPEG 底色 + 下划线 PNG 纸形 alpha）；空 = ZombieNote.png。</summary>
    public string NotePaperTexture { get; set; } = string.Empty;
    public float? NotePaperX { get; set; }
    public float? NotePaperY { get; set; }

    /// <summary>便条正文的手写墨迹 RGBA 贴图（ZombieNote1..4 / Zombiefinalnote，原版 alphagrid 合成后的透明墨迹）；空 = 不使用图片正文。</summary>
    public string NoteTextTexture { get; set; } = string.Empty;
    public float? NoteTextX { get; set; }
    public float? NoteTextY { get; set; }

    /// <summary>可选正文 LawnStrings key（仅 NoteTextTexture 为空时作为纯文字回退；原版便条正文为本地化位图，没有可用的 LawnStrings key）。</summary>
    public string NoteTextKey { get; set; } = string.Empty;

    [JsonIgnore] public string EffectiveKind => string.IsNullOrWhiteSpace(Kind) ? "seed" : Kind.Trim().ToLowerInvariant();
    [JsonIgnore] public string EffectiveSeedId => !string.IsNullOrWhiteSpace(SeedId) ? SeedId.Trim() : Seeds.FirstOrDefault()?.Trim() ?? string.Empty;
    [JsonIgnore] public string EffectiveDropTexture => !string.IsNullOrWhiteSpace(DropTexture) ? DropTexture.Trim()
        : EffectiveKind switch { "trophy" => "trophy_hi_res.png", "money_bag" => "moneybag_hi_res.png", "shovel" => "Shovel_hi_res.png", "carkeys" => "CarKeys.png", "taco" => "Taco.png", "watering_can" => "WateringCan.png", _ => string.Empty };
    [JsonIgnore] public float EffectiveDropScale => DropScale ?? (EffectiveKind switch { "trophy" => 0.5f, "money_bag" => 0.5f, "gold_sunflower" => 0.6f, "shovel" => 0.5f, _ => 1.0f });
    // 非 seed 绘制以贴图中心相对 coin 原点定位。原版 COIN_NOTE_SMALL 78x52 以 coin+(0,0) 为左上角、scale=1，
    // 故可见中心 = coin+(39,26)；其 AwardPickupArrow 附着原点 = coin+(mWidth/2, mHeight/2-60) = coin+(39,-34)。
    // Coin.cpp:993 -> TodDrawImageCelCenterScaledF 750-760: at scale==1 the function calls
    // DrawImageF(image, posX, posY, srcRect) -> the position is the TOP-LEFT. This port's DrawAward
    // always draws around a centre, so scale-1 kinds store top-left+(w/2,h/2): 80x80 items
    // (almanac/carkeys/taco/watering_can) => coin+(40,40); note 78x52 => coin+(39,26).
    // At mScale>1 (collection flight) the original takes the centre branch around that same
    // visual centre, so these values are also right for the whole collect flight.
    // money_bag: Coin.cpp:272-277,903-909 mWidth=IMAGE_MONEYBAG 91x78; hi_res182x171@.5 with
    // aOffset(-mWidth/2,-mHeight/2)=(-45.5,-39) => visible centre coin+(45.5,46.5).
    // COIN_TROPHY (Coin.cpp:914-920): mWidth/mHeight=IMAGE_TROPHY 83x63; draws trophy_hi_res 166x136 at 0.5
    // with aOffset(-41.5,-31.5) around the tex centre => centre is coin+(41.5,36.5).
    // COIN_AWARD_GOLD_SUNFLOWER (Coin.cpp:927-933): IMAGE_SUNFLOWER_TROPHY cel1 157x269@.6, aOffsetX=-5 =>
    // visible centre coin+(73.5,134.5). Silver is a data record (5-10) with explicit same geometry except cel0.
    [JsonIgnore] public float EffectiveDropOffsetX => DropOffsetX ?? (EffectiveKind switch { "shovel" => 38f, "note" => 39f, "almanac" => 40f, "carkeys" => 40f, "taco" => 40f, "watering_can" => 40f, "trophy" => 41.5f, "money_bag" => 45.5f, "gold_sunflower" => 73.5f, _ => 25f });
    [JsonIgnore] public float EffectiveDropOffsetY => DropOffsetY ?? (EffectiveKind switch { "shovel" => 42.5f, "note" => 26f, "almanac" => 40f, "carkeys" => 40f, "taco" => 40f, "watering_can" => 40f, "trophy" => 36.5f, "money_bag" => 46.5f, "gold_sunflower" => 134.5f, _ => 35f });
    [JsonIgnore] public string EffectiveDropPickupEffect
    {
        get
        {
            if (!string.IsNullOrWhiteSpace(DropPickupEffect))
            {
                var effect = DropPickupEffect.Trim().ToLowerInvariant();
                return effect == "none" ? string.Empty : effect;
            }
            return EffectiveKind switch { "seed" => "seed_packet", "shovel" or "note" or "almanac" or "carkeys" or "taco" or "watering_can" or "trophy" or "gold_sunflower" or "money_bag" => "award_pickup_arrow", _ => string.Empty };
        }
    }
    // almanac: Coin::AddPickupParticle uses mWidth/2=40, mHeight/2-60=-20 for the 80x80 IMAGE_ALMANAC.
    // Coin::Update 508-529: COIN_TROPHY adds +2 in X (mWidth83/2+2=43.5), Y=mHeight63/2-60=-28.5.
    // Silver/gold sunflowers use mWidth157/2-6=72.5, mHeight269/2-60-40=34.5. Silver sets this explicitly in JSON.
    // money_bag: Coin.cpp:516-519 adds +2 X and -2 Y extra => (45.5+2,39-60-2)=(47.5,-23).
    [JsonIgnore] public float EffectiveDropPickupOffsetX => DropPickupOffsetX ?? (EffectiveKind switch { "seed" => 25f, "shovel" => 40f, "note" => 39f, "almanac" => 40f, "carkeys" => 40f, "taco" => 40f, "watering_can" => 40f, "trophy" => 43.5f, "money_bag" => 47.5f, "gold_sunflower" => 72.5f, _ => EffectiveDropOffsetX });
    [JsonIgnore] public float EffectiveDropPickupOffsetY => DropPickupOffsetY ?? (EffectiveKind switch { "seed" => -25f, "shovel" => -20f, "note" => -34f, "almanac" => -20f, "carkeys" => -20f, "taco" => -20f, "watering_can" => -20f, "trophy" => -28.5f, "money_bag" => -23f, "gold_sunflower" => 34.5f, _ => EffectiveDropOffsetY - 60f });
    // Coin::Collect: AddPvzpParticle(mPosX+mWidth/2, mPosY+mHeight/2, ..., PARTICLE_SEED_PACKET_PICKUP).
    // The collect-flight Award.xml system uses the coin's logical size: COIN_SHOVEL is 80x80 →
    // coin+(40,40). Seed packets and the other unchanged reward kinds keep coin+(25,35).
    // COIN_TROPHY mWidth/mHeight=83/63 => 41.5/31.5. Sunflower trophy mWidth/mHeight=157/269 => 78.5/134.5.
    // Coin::Collect uses the logical mWidth/2,mHeight/2 for every type: note78x52 =>39,26;
    // money_bag91x78 =>45.5,39. The scale-1 80x80 items already have 40,40; seed50x70 =>25,35.
    [JsonIgnore] public float EffectiveDropCollectCenterX => DropCollectCenterX ?? (EffectiveKind switch { "shovel" or "almanac" or "carkeys" or "taco" or "watering_can" => 40f, "note" => 39f, "trophy" => 41.5f, "money_bag" => 45.5f, "gold_sunflower" => 78.5f, _ => 25f });
    [JsonIgnore] public float EffectiveDropCollectCenterY => DropCollectCenterY ?? (EffectiveKind switch { "shovel" or "almanac" or "carkeys" or "taco" or "watering_can" => 40f, "note" => 26f, "trophy" => 31.5f, "money_bag" => 39f, "gold_sunflower" => 134.5f, _ => 35f });
    [JsonIgnore] public string EffectiveFade =>
        string.Equals(Fade?.Trim(), "black", StringComparison.OrdinalIgnoreCase) ||
        (string.IsNullOrWhiteSpace(Fade) && EffectiveKind == "note") ? "black" : "white";
    [JsonIgnore] public bool IsBlackFade => EffectiveFade == "black";
    /// <summary>原版 paper note 呈现（便条或显式黑场）：无 Zen Garden，AwardScreen 黑幕。</summary>
    [JsonIgnore] public bool IsPaperAward => EffectiveKind == "note" || IsBlackFade;
    /// <summary>原版非纸便条的新植物/特殊道具/奖杯 AwardScreen 都循环 Zen Garden；paper note 静音。空串可显式静音。</summary>
    [JsonIgnore] public string EffectiveAwardMusic => AwardMusic ?? (IsPaperAward ? string.Empty : "zen_garden");
    [JsonIgnore] public string EffectiveAwardTitleKey => !string.IsNullOrWhiteSpace(AwardTitleKey) ? AwardTitleKey.Trim()
        : EffectiveKind switch { "trophy" => "GOT_TROPHY", "note" => "FOUND_NOTE", "shovel" => "GOT_SHOVEL", "almanac" => "FOUND_SUBURBAN_ALMANAC", "carkeys" => "FOUND_KEYS", "taco" => "FOUND_TACO", "watering_can" => "FOUND_WATERING_CAN", _ => "NEW_PLANT" };
    [JsonIgnore] public string EffectiveAwardNameKey => !string.IsNullOrWhiteSpace(AwardNameKey) ? AwardNameKey.Trim()
        : EffectiveKind switch { "shovel" => "SHOVEL", "almanac" => "SUBURBAN_ALMANAC", "carkeys" => "KEYS", "taco" => "TACO", "watering_can" => "WATERING_CAN", _ => string.Empty };
    [JsonIgnore] public string EffectiveAwardDescriptionKey => !string.IsNullOrWhiteSpace(AwardDescriptionKey) ? AwardDescriptionKey.Trim()
        : EffectiveKind switch { "shovel" => "SHOVEL_DESCRIPTION", "almanac" => "SUBURBAN_ALMANAC_DESCRIPTION", "carkeys" => "KEYS_DESCRIPTION", "taco" => "TACO_DESCRIPTION", "watering_can" => "WATERING_CAN_DESCRIPTION", _ => string.Empty };
    [JsonIgnore] public string EffectiveAwardArt => !string.IsNullOrWhiteSpace(AwardArt) ? AwardArt.Trim()
        : EffectiveKind == "shovel" ? "Shovel_hi_res.png" : EffectiveDropTexture;
    // AwardScreen.cpp:355-359 draws IMAGE_ALMANAC at (BOARD_WIDTH/2-width/2, 160).
    [JsonIgnore] public string EffectiveAwardButtonLabelKey => !string.IsNullOrWhiteSpace(AwardButtonLabelKey) ? AwardButtonLabelKey.Trim()
        : EffectiveKind is "carkeys" or "taco" ? "CONTINUE_BUTTON" : string.Empty;
    [JsonIgnore] public string EffectiveAwardAction => !string.IsNullOrWhiteSpace(AwardAction) ? AwardAction.Trim()
        : EffectiveKind is "carkeys" or "taco" ? "openStore" : string.Empty;
    // StoreScreen::SetupForIntro(theDialogIndex): aLevel 25 car key -> 301; aLevel 35 taco -> 601.
    [JsonIgnore] public int EffectiveAwardStoreIntro => AwardStoreIntro ?? TacoRewardRules.DefaultStoreIntroForKind(EffectiveKind);
    [JsonIgnore] public float EffectiveAwardArtY => AwardArtY ?? (EffectiveKind is "almanac" or "carkeys" or "taco" ? 160f : 137f);
    [JsonIgnore] public float EffectiveAwardArtScale => AwardArtScale ?? 1f;
    [JsonIgnore] public bool HasDrop => EffectiveKind == "seed" ? !string.IsNullOrWhiteSpace(EffectiveSeedId) : !string.IsNullOrWhiteSpace(EffectiveDropTexture);
    [JsonIgnore] public float EffectiveAwardButtonOffsetY => AwardButtonOffsetY ?? (IsPaperAward ? 20f : 0f);
    [JsonIgnore] public string EffectiveNoteBackgroundTexture => !string.IsNullOrWhiteSpace(NoteBackgroundTexture) ? NoteBackgroundTexture.Trim() : "background1.jpg";
    [JsonIgnore] public float EffectiveNoteBackgroundX => NoteBackgroundX ?? -700f;
    [JsonIgnore] public float EffectiveNoteBackgroundY => NoteBackgroundY ?? -300f;
    [JsonIgnore] public float EffectiveNoteBackgroundWidth => NoteBackgroundWidth ?? 2800f;
    [JsonIgnore] public float EffectiveNoteBackgroundHeight => NoteBackgroundHeight ?? 1200f;
    [JsonIgnore] public string EffectiveNotePaperTexture => !string.IsNullOrWhiteSpace(NotePaperTexture) ? NotePaperTexture.Trim() : "ZombieNote.png";
    [JsonIgnore] public float EffectiveNotePaperX => NotePaperX ?? 80f;
    [JsonIgnore] public float EffectiveNotePaperY => NotePaperY ?? 80f;
    [JsonIgnore] public string EffectiveNoteTextTexture => !string.IsNullOrWhiteSpace(NoteTextTexture) ? NoteTextTexture.Trim() : string.Empty;
    [JsonIgnore] public float EffectiveNoteTextX => NoteTextX ?? 131f;
    [JsonIgnore] public float EffectiveNoteTextY => NoteTextY ?? 132f;

    /// <summary>结算解锁列表（去空白、大写、去重）；统一供存档写入使用，不按关卡/植物 id 特判。</summary>
    public IReadOnlyList<string> GetUnlockSeedIds()
    {
        var unlocks = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var seed in Seeds)
        {
            var normalized = (seed ?? string.Empty).Trim().ToUpperInvariant();
            if (normalized.Length == 0 || !seen.Add(normalized))
                continue;
            unlocks.Add(normalized);
        }
        return unlocks;
    }

    /// <summary>
    /// 结算写入 profile.Unlocks 的完整奖励解锁列表：Seeds（植物）+ UnlockIds（显式 profile 能力）+
    /// shovel kind 的默认能力 token SHOVEL。去空白、大写、大小写不敏感去重；不按关卡 id 或植物 id 特判。
    /// </summary>
    public IReadOnlyList<string> GetUnlockIds()
    {
        var unlocks = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        void Add(string? value)
        {
            var normalized = (value ?? string.Empty).Trim().ToUpperInvariant();
            if (normalized.Length > 0 && seen.Add(normalized))
                unlocks.Add(normalized);
        }
        foreach (var seed in Seeds)
            Add(seed);
        foreach (var unlock in UnlockIds)
            Add(unlock);
        if (EffectiveKind == "shovel")
            Add("SHOVEL");
        return unlocks;
    }
}

/// <summary>
/// 通关结算的通用语义（schema v3 可选字段）。只由关卡 JSON 的 completion 决定，不在代码中写
/// 关卡 id：finishesAdventure=true 的关卡通关后把 profile.AdventureFinished 置 true
/// （原版 mFinishedAdventure&gt;0）。读取方保持各自原有策略：SeedChooserPolicy 的默认
/// unlock-count 规则不变，RetailSeedsAvailable 返回 49；first-time 重玩进入选卡；
/// Selector 完成态按 AdventureFinished 解锁。
/// </summary>
public sealed class LevelBossDefinition
{
    public bool Enabled { get; set; }
    /// <summary>1051 Zombie.cpp:697: mBodyHealth = IsAdventureMode() ? 40000 : 60000.</summary>
    /// <summary>0 = use the actor definition's health (adventure 5-10 = 40000); the mini-game</summary>
    /// Final Boss variant sets 60000 so BossComponent sees the overridden pool at OnSpawn.</summary>
    public int BodyHealth { get; set; }
    public string ZombieActorId { get; set; } = "Z_26";
    public string BackgroundId { get; set; } = "BACKGROUND_6_BOSS";
    public bool Night { get; set; } = true;
    public bool SuppressNormalWaves { get; set; } = true;
    public int FirstClearDiamonds { get; set; } = 3;
    /// <summary>Replay credits/final note built from data for a finished-adventure boss run.</summary>
    public LevelRewardDefinition? ReplayReward { get; set; }
}

public sealed class LevelCompletionDefinition
{
    /// <summary>通关本关是否完成一轮冒险（原版 FINAL_LEVEL 结算 mFinishedAdventure++ → bool 持久化）。</summary>
    public bool FinishesAdventure { get; set; }
}

/// <summary>
/// 关卡可执行能力（schema v3 可选字段，通用且与关卡 id 无关）。schemaVersion 只表示
/// JSON 形状版本，不自动授予执行资格；运行时按能力声明决定是否可路由到共享 LevelScene。
/// </summary>
public sealed class LevelCapabilitiesDefinition
{
    /// <summary>共享 LevelScene 是否已实现并允许执行本关。必须显式 true；缺省 false。</summary>
    public bool LevelScene { get; set; }
}

/// <summary>关卡音乐。</summary>
public sealed class LevelMusicDefinition
{
    /// <summary>音乐资源名（不含扩展名）。</summary>
    public string Track { get; set; } = "mainmusic";

    /// <summary>循环起点（秒）；mainmusic 基线 50.050635。</summary>
    public double LoopOffsetSeconds { get; set; } = 50.050635;

    /// <summary>目标音量（dB）。</summary>
    public double VolumeDb { get; set; } = -6.0;
}

/// <summary>关卡 UI 文案/贴图。</summary>
public sealed class LevelUiDefinition
{
    /// <summary>关卡标签文本（如 "Level 1-1"）；空则按 id 生成。</summary>
    public string Label { get; set; } = string.Empty;

    /// <summary>关卡标签贴图（无旗帜进度条时）。</summary>
    public string LabelArt { get; set; } = string.Empty;

    /// <summary>关卡标签贴图（有旗帜进度条时）。</summary>
    public string LabelArtMeter { get; set; } = string.Empty;

    /// <summary>
    /// Legacy schema slot for level-specific baked packet PNGs (kept for reading old level
    /// files / validator compatibility only). r21: the runtime ignores this map completely —
    /// SeedPackets are composed from seeds.png + the plant's own reanim first frame + a
    /// Pico129 price read from PlantDef.Cost, so 1-1/1-2 carry no entries.
    /// </summary>
    public Dictionary<string, string> CardPackets { get; set; } = new();
}

/// <summary>表现参数（背景裁剪、草皮行、胜负贴图等）。</summary>
public sealed class LevelPresentationDefinition
{
    /// <summary>背景贴图文件名；空表示由表现层按地形选择。</summary>
    public string Background { get; set; } = string.Empty;

    /// <summary>背景绘制 X 偏移（逻辑像素，可为负）。</summary>
    public int BackgroundOffsetX { get; set; }

    /// <summary>背景绘制 Y 偏移（逻辑像素）。</summary>
    public int BackgroundOffsetY { get; set; }

    /// <summary>草皮行贴图（单行草坪等）。</summary>
    public List<LevelSodRowDefinition> SodRows { get; set; } = new();

    /// <summary>提示条（单行教学关）参数；null 表示不显示。</summary>
    public LevelHintBandDefinition? HintBand { get; set; }

    /// <summary>旗帜进度条显示策略：auto / always / never。</summary>
    public string FlagMeter { get; set; } = "auto";

    /// <summary>本关是否启用铲子（通用开关）。HUD 显示/交互 = 此开关 && profile.Unlocks 含 ShovelPolicy.UnlockId；不按关卡 id 判断。</summary>
    public bool ShowShovel { get; set; }

    /// <summary>
    /// 通用铲子可用规则（presentation.shovelAccess，任意关卡可启用）：
    /// "unlock"（默认）= 需要 profile.Unlocks 含 SHOVEL；"always" = 只受 ShowShovel 开关控制，
    /// 不看存档 token（原版 WallnutBowling 冒险关/CutScene::StartLevelIntro 显式 mShowShovel=true）。
    /// </summary>
    public string ShovelAccess { get; set; } = ShovelPolicy.AccessUnlock;

    /// <summary>首通是否播放原版 READY SET PLANT 音效（1-1 source=0）。</summary>
    public bool ReadySetPlantSound { get; set; } = true;

    /// <summary>可见种子槽数量（3/4/5/6/10）；0 表示按当前卡牌数自动选择。</summary>
    public int SeedBankSlots { get; set; }

    /// <summary>Optional scripted shovel tutorial (1-5): dialogue art, shovel art,
    /// and whether the seed bank is hidden until the shovel is picked up.</summary>
    public LevelShovelTutorialDefinition? ShovelTutorial { get; set; }

    /// <summary>r67: CutScene::StartLevelIntro sets mShowShovel=true for the adventure
    /// Wall-nut Bowling entry — the shovel bank is drawn at the top during the whole intro
    /// (even while the seed bank is still off-screen). Generic data flag for that path.</summary>
    public bool ShowShovelInIntro { get; set; }

    /// <summary>波次开始音效（1-1 教学关为 false）。</summary>
    public bool WaveStartedSound { get; set; } = false;

    /// <summary>胜利贴图文件名；空表示使用程序化面板。</summary>
    public string VictoryArt { get; set; } = string.Empty;

    /// <summary>失败贴图文件名；空表示使用程序化面板。</summary>
    public string GameOverArt { get; set; } = string.Empty;
}

public sealed class LevelShovelTutorialDefinition
{
    public bool HideSeedBank { get; set; }
    public string IntroArt { get; set; } = string.Empty;
    public string ShovelArt { get; set; } = string.Empty;
    public string HintText { get; set; } = string.Empty;
}

/// <summary>草皮行贴图。</summary>
public sealed class LevelSodRowDefinition
{
    /// <summary>行号（0 起）。</summary>
    public int Row { get; set; }

    /// <summary>
    /// true = 整张常驻绘制（不从 SodProgress 裁剪）；1-4 首通静态 sod3row 使用。
    /// false 时沿用既有覆盖/裁剪启发式（sod1row 静态垫底、sod3row 由 SodProgress 左到右揭示）。
    /// </summary>
    public bool Static { get; set; }

    /// <summary>贴图文件名。</summary>
    public string Texture { get; set; } = string.Empty;

    /// <summary>绘制 X（逻辑像素）。</summary>
    public int X { get; set; }

    /// <summary>绘制 Y（逻辑像素）。</summary>
    public int Y { get; set; }

    /// <summary>绘制宽度；0 表示使用贴图原始宽度。</summary>
    public int Width { get; set; }

    /// <summary>绘制高度；0 表示使用贴图原始高度。</summary>
    public int Height { get; set; }
}

/// <summary>提示条参数。</summary>
public sealed class LevelHintBandDefinition
{
    public int Y { get; set; } = 400;

    public int Height { get; set; } = 105;

    /// <summary>首个僵尸出现后隐藏（1-1 教学）。</summary>
    public bool HideAfterFirstZombie { get; set; }
}

// ---------------------------------------------------------------------------
// schema v3：LevelScene 开局数据（全部可选；旧 v2 关卡不受影响）
// ---------------------------------------------------------------------------

/// <summary>v3 背景：贴图 + 舞台偏移。舞台坐标 x=0 是战斗相机左边缘。</summary>
public sealed class LevelBackgroundDefinition
{
    /// <summary>W5 M10: BACKGROUND_6_BOSS data id; ordinary roof uses empty/default.</summary>
    public string Id { get; set; } = string.Empty;
    /// <summary>W5 M10: background6 boss stage is night (source StageIsNight includes bg6).</summary>
    public bool Night { get; set; }
    /// <summary>相对素材根 images/ 的文件名。</summary>
    public string Texture { get; set; } = string.Empty;

    /// <summary>背景贴图的舞台 X（原版 day 为 -220，即 IMAGE_BACKGROUND1 的 -BOARD_OFFSET）。</summary>
    public int OffsetX { get; set; }

    /// <summary>背景贴图的舞台 Y。</summary>
    public int OffsetY { get; set; }

    /// <summary>战斗相机 X（舞台坐标）；默认 0。</summary>
    public int CameraX { get; set; }
}

/// <summary>v3 关卡开局 intro：相机路径、街道预览、预览音乐、跨阶段音效。</summary>
public sealed class LevelIntroDefinition
{
    /// <summary>相机 keyframe（tick 相对 intro 开始）。</summary>
    public LevelCameraDefinition Camera { get; set; } = new();

    /// <summary>街道预览僵尸；null 表示没有街道预览。</summary>
    public LevelStreetZombiesDefinition? StreetZombies { get; set; }

    /// <summary>玩家房屋字幕；null 表示不显示。</summary>
    public LevelHouseLabelDefinition? HouseLabel { get; set; }

    /// <summary>预览音乐；null 表示沿用 1-0 音乐。</summary>
    public LevelPreviewMusicDefinition? Music { get; set; }

    /// <summary>跨阶段 hugewave 音效文件（cutscene 音效不随音乐淡出）。</summary>
    public string HugeWaveSound { get; set; } = "hugewave.ogg";

    /// <summary>跨阶段 siren 音效文件。</summary>
    public string SirenSound { get; set; } = "siren.ogg";

    /// <summary>intro 总长（tick）；0 = 由相机/铺草/READY 配置推导。</summary>
    public int DurationTicks { get; set; }
}

/// <summary>相机 keyframe 轨道。</summary>
public sealed class LevelCameraDefinition
{
    /// <summary>linear / easeInOut（原版 AnimateCurve EASE_IN_OUT）。</summary>
    public string Easing { get; set; } = "easeInOut";

    public List<LevelCameraKeyframeDefinition> Keyframes { get; set; } = new();
}

/// <summary>一个相机关键帧；X 为舞台相机坐标。</summary>
public sealed class LevelCameraKeyframeDefinition
{
    public int Tick { get; set; }

    public float X { get; set; }
}

/// <summary>街道预览僵尸：类型/数量/5x5 随机落点/隐藏附件。</summary>
public sealed class LevelStreetZombiesDefinition
{
    /// <summary>Actor 目录 id（1-1 = Z_01，普通僵尸；不会随机 cone/pail）。</summary>
    public string Type { get; set; } = "Z_01";

    /// <summary>
    /// 可选的混合街景预览类型列表（Actor 目录 id，如 ["Z_01","Z_02"]）。非空时按生成波表的
    /// 各类型候选数应用原版 floor(c*10/total) 比例（每类至少 1，至多候选数）；为空时保持单 Type 兼容路径。
    /// 池景（terrain.kind=pool）的列表应覆盖 allowedZombies；解释器按原版跳过 Bobsled、将 Zamboni
    /// 作为先手大型预览只放一次（详见 StreetPreviewRules）。
    /// </summary>
    public List<string> Types { get; set; } = new();

    /// <summary>v1.0.21 ZomBotany 2 (CutScene::PlaceAZombie 131-139): the pool stage's forced
    /// ZOMBIE_DUCKY_TUBE street preview is placed as ZOMBIE_PEA_HEAD with the "Zombie_duckytube"
    /// track shown. Non-empty swaps the forced ducky entry's actor id to this actor and activates
    /// that actor's pool water appearance for this preview slot only. Empty = original Z_11.</summary>
    public string DuckyPreviewActorId { get; set; } = string.Empty;

    /// <summary>
    /// 可选预览容量（原版 CutScene::PlaceStreetZombies 的 aPreviewCapacity）；缺省 10。
    /// 小 Boss 等特殊流程由数据显式给出（原版 18），多类型派生按该容量计算每类数量。
    /// </summary>
    public int Capacity { get; set; } = 10;

    /// <summary>
    /// 可选的数据 override（0..10）。缺省/null 时由 StreetPreviewInterpreter 从波表候选数推导：
    /// min(c, max(1, floor(c*10/total)))，total/c 均剔除旗手。0 可显式关闭预览。
    /// </summary>
    public int? Count { get; set; }

    /// <summary>落点网格列数（原版 5）。</summary>
    public int GridColumns { get; set; } = 5;

    /// <summary>落点网格行数（原版 5）。</summary>
    public int GridRows { get; set; } = 5;

    /// <summary>网格 (0,0) 的舞台 X（原版 830）。</summary>
    public int OriginX { get; set; } = 830;

    /// <summary>网格 (0,0) 的舞台 Y（原版 70）。</summary>
    public int OriginY { get; set; } = 70;

    /// <summary>网格 X 步长（原版 56）。</summary>
    public int StepX { get; set; } = 56;

    /// <summary>网格 Y 步长（原版 90）。</summary>
    public int StepY { get; set; } = 90;

    /// <summary>奇数列 Y 偏移（原版 +30）。</summary>
    public int OddColumnYOffset { get; set; } = 30;

    /// <summary>X 抖动上限（原版 Rand(15)，含 0..14）。</summary>
    public int JitterX { get; set; } = 15;

    /// <summary>Y 抖动上限（原版 Rand(15)，含 0..14）。</summary>
    public int JitterY { get; set; } = 15;

    /// <summary>X 抖动下限偏移（原版 LittleTrouble: Rand(50)-25 = 0..49 + (-25)）。</summary>
    public int JitterOffsetX { get; set; }

    /// <summary>Y 抖动下限偏移（原版 LittleTrouble: Rand(50)-25 = 0..49 + (-25)）。</summary>
    public int JitterOffsetY { get; set; }

    /// <summary>预览 idle 动画名。</summary>
    public string IdleAnimation { get; set; } = "anim_idle";

    /// <summary>intro 结束时移除预览实体（原版 RemoveCutsceneZombies；新架构默认 true）。</summary>
    public bool RemoveWhenIntroEnds { get; set; } = true;

    /// <summary>预览期间关闭 AI。</summary>
    public bool AiEnabled { get; set; }

    /// <summary>需要隐藏的 reanim 轨道（正常游戏无胡子/舌头；1-1 无 cone/pail）。</summary>
    public List<string> HideTracks { get; set; } = new();
}

/// <summary>玩家房屋字幕。</summary>
public sealed class LevelHouseLabelDefinition
{
    /// <summary>LawnStrings key（原版 [PLAYERS_HOUSE]）。</summary>
    public string TextKey { get; set; } = "PLAYERS_HOUSE";

    public int X { get; set; } = 385;
    public int Y { get; set; } = 500;

    /// <summary>开始淡出的 intro tick。</summary>
    public int FadeOutTick { get; set; } = 2900;

    /// <summary>淡出时长（tick）。</summary>
    public int FadeDurationTicks { get; set; } = 800;

    /// <summary>绘制缩放。</summary>
    public float Scale { get; set; } = 0.85f;
}

/// <summary>预览音乐（1-1 = chooseyourseeds.ogg，从曲首播放，之后按 loopOffset 循环）。</summary>
public sealed class LevelPreviewMusicDefinition
{
    public string Track { get; set; } = "bgm/chooseyourseeds.ogg";

    /// <summary>true = 从 0 秒播放；false = 直接用 loopOffset 起播。</summary>
    public bool FromStart { get; set; } = true;

    /// <summary>循环起点（秒）；chooseyourseeds = 3.598844（3.6 s 前奏只播一次）。</summary>
    public double LoopOffsetSeconds { get; set; } = 3.598844;

    public double VolumeDb { get; set; }

    /// <summary>淡入 tick（0 = 立即滿音量）。</summary>
    public int FadeInTicks { get; set; }

    /// <summary>开始淡出的 intro tick（-1 = 不淡出）。</summary>
    public int FadeOutStartTick { get; set; } = -1;

    /// <summary>淡出时长（tick）。</summary>
    public int FadeOutTicks { get; set; } = 200;
}

/// <summary>v3 草坪铺设：未铺草行、草皮行、SodRoll 与粒子。</summary>
public sealed class LevelLawnDefinition
{
    /// <summary>保持未铺草（泥土）的行；1-1 = [0,1,3,4]。</summary>
    public List<int> UnsoddedRows { get; set; } = new();

    /// <summary>草皮行（随 sodRoll 从左到右显现）。</summary>
    public List<LevelSodRowDefinition> SodRows { get; set; } = new();

    /// <summary>
    /// Intro/草皮时间线结束后的推车入场尾延时（100Hz tick，原版 mLawnMowerTime=550）。
    /// 1-3 首通 mSodTime=0 但仍消耗这 550 ticks（ReadyStart=6000+550=6550）。
    /// 仅当 Lawn 块存在时生效；旧 v2 无 Lawn 不受影响。
    /// </summary>
    public int MowerEntryTicks { get; set; } = 550;

    /// <summary>r141: optional explicit mower rows. Empty = every playable row. 4-5 mLevel35 is the
    /// source special case (Board.cpp 1628-1635) that gets a mower on all 6 rows although only
    /// rows 0..4 are plantable. Data-driven: no level id is ever consulted.</summary>
    public List<int> MowerRows { get; set; } = new();

    /// <summary>SodRoll 动画/音效；null 表示直接铺好。</summary>
    public LevelSodRollDefinition? SodRoll { get; set; }

    /// <summary>
    /// 与主 sodRoll 共用同一 start/end 进度的额外 SodRoll reanim（首通 1-2 原版在
    /// y=-102 与 y=+111 同时各放一条，x=0、同 order）。空表示只有主 roll。
    /// </summary>
    public List<LevelSodRollDefinition> ExtraSodRolls { get; set; } = new();

    /// <summary>铺草粒子。</summary>
    public List<LevelLawnParticleDefinition> Particles { get; set; } = new();

    /// <summary>
    /// 以 SodProgress 为宽度的原版贴图揭示窗口（1-4 首通：background1 源 (232,0) 宽 0..773
    /// 画到舞台 (12,0)，全高 600）。在所有 sodRows/静态草皮之后绘制。
    /// </summary>
    public List<LevelLawnRevealDefinition> Reveals { get; set; } = new();
}

/// <summary>铺草时的原版贴图揭示窗口：取纹理源矩形左侧 0..sourceWidth 的一段，按 SodProgress 线性揭示。</summary>
public sealed class LevelLawnRevealDefinition
{
    /// <summary>相对素材根 images/ 的文件名。</summary>
    public string Texture { get; set; } = string.Empty;

    /// <summary>绘制到舞台的 X（800 宽逻辑画布坐标，减去相机）。</summary>
    public int X { get; set; }

    public int Y { get; set; }

    /// <summary>源矩形左上角；源宽为满揭示时的最终宽度。</summary>
    public int SourceX { get; set; }

    public int SourceY { get; set; }

    public int SourceWidth { get; set; }

    public int SourceHeight { get; set; }
}

/// <summary>SodRoll 铺草卷。</summary>
public sealed class LevelSodRollDefinition
{
    public int StartTick { get; set; }

    public int EndTick { get; set; }

    /// <summary>reanim 定义名（SodRoll）。</summary>
    public string Reanim { get; set; } = "SodRoll";

    /// <summary>屏幕/舞台 X（原版 AddReanimation(0,0)）。</summary>
    public int X { get; set; }

    public int Y { get; set; }

    /// <summary>渲染层：top / lawn / ground。原版 RENDER_LAYER_TOP。</summary>
    public string Layer { get; set; } = "top";

    /// <summary>层内顺序；原版 reanim order 0、粒子 order 1。</summary>
    public int Order { get; set; }

    /// <summary>铺草 foley（原版 FOLEY_DIGGER = digger_zombie.ogg）。</summary>
    public string Foley { get; set; } = "digger_zombie.ogg";

    public double FoleyVolumeDb { get; set; } = -3;
}

/// <summary>铺草粒子。</summary>
public sealed class LevelLawnParticleDefinition
{
    /// <summary>粒子效果 id（sod_roll）。</summary>
    public string Effect { get; set; } = "sod_roll";

    public int X { get; set; }

    public int Y { get; set; }

    /// <summary>渲染层：top / lawn / ground。</summary>
    public string Layer { get; set; } = "top";

    public int Order { get; set; } = 1;
}

/// <summary>
/// v3 选卡弹窗流程配置。是否显示不再由静态 enabled 写死，而是由 SeedChooserPolicy 根据存档派生
/// （chooser.policy 可覆盖全局策略；为空时继承全局默认，默认 unlock-count）。
/// </summary>
public sealed class LevelChooserFlowDefinition
{
    /// <summary>关卡级策略覆盖：unlock-count / first-time；空 = 继承全局配置（PVZ_CHOOSER_POLICY 或内建 unlock-count）。</summary>
    public string Policy { get; set; } = string.Empty;

    /// <summary>仅 legacy 静态 chooser 的覆盖；策略模式的目标张数由 SeedChooserPolicy 按容量/原版 mNumPackets 派生。</summary>
    public int Required { get; set; }

    /// <summary>可选卡池过滤；空 = 全部 available（初始植物 + Unlocks 中有效的植物，按 seedIndex 排序）。</summary>
    public List<string> Pool { get; set; } = new();

    /// <summary>选卡背景音乐；空 = 沿用 intro.music。</summary>
    public string Music { get; set; } = string.Empty;
}

/// <summary>v3 READY SET PLANT；1-1 原版 source=0（关闭），但可配置。</summary>
public sealed class LevelReadySetPlantDefinition
{
    public bool Enabled { get; set; }

    /// <summary>v1.0.23 1051 CutScene::StartLevelIntro (source-12.md:170,187; flow:90-105):
    /// mReadySetPlantTime = 0 when mode0 + first-time adventure + mLevel &lt; 3; otherwise 1830.
    /// false = the configured Ready banner/cue only plays on replay (AdventureFinished),
    /// never in first-time adventure (1-1 / 1-2 → first-run Battle starts at lawn end 8550).</summary>
    public bool FirstAdventureEnabled { get; set; } = true;

    /// <summary>横幅时长（原版 TimeReadySetPlantEnd - Start = 1830 tick）。</summary>
    public int DurationTicks { get; set; } = 1830;

    /// <summary>音效文件（sounds/readysetplant.ogg）。</summary>
    public string Cue { get; set; } = "readysetplant.ogg";

    /// <summary>reanim 定义名；空 = 使用程序化 READY SET PLANT 文字绘制。</summary>
    public string Reanim { get; set; } = string.Empty;

    public int X { get; set; } = 400;

    public int Y { get; set; } = 324;

    /// <summary>READY 横幅原始图（12 fps 阶段：0-5 Ready / 6-11 Set / 12-21 Plant）。</summary>
    public string BannerReady { get; set; } = "StartReady.png";

    public string BannerSet { get; set; } = "StartSet.png";

    public string BannerPlant { get; set; } = "StartPlant.png";

    /// <summary>保留字段（旧设计字幕）。原版 ReadySetPlant 不绘制任何字幕，默认空。</summary>
    public string TextZh { get; set; } = string.Empty;

    /// <summary>保留字段（旧设计字幕）。原版不绘制；中文模式只使用汉化美术。</summary>
    public string TextEn { get; set; } = string.Empty;

    /// <summary>保留字段（旧字幕中心 Y）。不再读取。</summary>
    public int SubtitleY { get; set; } = 390;
}

/// <summary>通用 weighted-pool 传送带配置；算法由 LevelRuntime.Conveyor 驱动，池/权重/时序全部走数据。</summary>
public sealed class LevelConveyorDefinition
{
    public bool Enabled { get; set; } = true;

    /// <summary>true = 免费无冷却、不画阳光金额（conveyor 默认行为）。</summary>
    public bool Free { get; set; } = true;

    /// <summary>传送带最大卡数（原版 10）。</summary>
    public int SlotCapacity { get; set; } = 10;

    /// <summary>开局直接放入的卡（1-5: [WALL_NUT]；1-10: []）。</summary>
    public List<string> InitialCards { get; set; } = new();

    /// <summary>SCENE_PLAYING 开始后第一张生成前的等待 tick（1-5: 400；1-10: 200）。</summary>
    public int StartCountdownTicks { get; set; } = 200;

    /// <summary>生成间隔倍率（原版 mConveyorSpeedMultiplier；1-5/1-10 = 1）。</summary>
    public double SpeedMultiplier { get; set; } = 1.0;

    /// <summary>按当前在带卡数决定下一张生成间隔（原版 400/425/500/1000）。</summary>
    public LevelConveyorSpawnIntervalsDefinition SpawnIntervalTicks { get; set; } = new();

    /// <summary>加权抽卡池（cardId → 基础权重）。</summary>
    public List<LevelConveyorPoolEntryDefinition> Pool { get; set; } = new();

    /// <summary>池项数 &gt;2 时的拥挤权重规则（1-10: 同种卡≥3→权重5，≥4→权重1）。null=不启用。</summary>
    public LevelConveyorCrowdRuleDefinition? CrowdWeightRule { get; set; }

    /// <summary>池项数 &gt;2 且未命中拥挤规则时，候选等于上一张则权重整除 2（1-10: true）。</summary>
    public bool LastCardHalfWeight { get; set; }

    /// <summary>新卡初始右移偏移（原版 515 − 51*n）。</summary>
    public double EntryOffsetX { get; set; } = 515;

    public double SpacingPx { get; set; } = 51;

    /// <summary>每多少 tick 所有卡的 offsetX 左移 1px（原版 CONVEYOR_SPEED=4）。</summary>
    public int SlideTicksPerPixel { get; set; } = 4;
}

public sealed class LevelBungeeBlitzDefinition
{
    public bool Enabled { get; set; } = true;
    public string CarrierZombieId { get; set; } = "BUNGEE_ZOMBIE";
    public int ForcedCarrierCount { get; set; } = 5;
    public int DropFirstColumn { get; set; } = 4;
    public int DropLastColumn { get; set; } = 8;
    public int DropFirstRow { get; set; } = 0;
    public int DropLastRow { get; set; } = 4;
    public int FinalSkyDelayTicks { get; set; } = 200;
    public int FinalSkyCount { get; set; } = 3;
    public int FinalSkyPoints { get; set; } = 5;
}

public sealed class LevelConveyorSpawnIntervalsDefinition
{
    public List<LevelConveyorIntervalRuleDefinition> ByOnBeltCount { get; set; } = new();
}

public sealed class LevelConveyorIntervalRuleDefinition
{
    /// <summary>在带卡数 &lt;= Max 时采用该间隔（按列表顺序第一条匹配）。</summary>
    public int Max { get; set; }
    public int Ticks { get; set; }
}

public sealed class LevelConveyorPoolEntryDefinition
{
    /// <summary>CardCatalog canonical cardId（如 WALL_NUT / EXPLODE_O_NUT）。</summary>
    public string CardId { get; set; } = string.Empty;
    public int Weight { get; set; }

    /// <summary>true = 仅在还有未被覆盖的墓碑时可抽（墓数 &gt; 已种同卡 + 带上同卡数），否则该项权重归零。
    /// 目前用于 GRAVE_BUSTER（通用条件，不按关卡 id）。</summary>
    public bool RequiresUncoveredGraves { get; set; }

    /// <summary>按「带上同卡 + 已种同卡」总数线性衰减权重（原版 Challenge::UpdateConveyorBelt
    /// 的 SEED_LILYPAD 分支：PvzpAnimateCurve(0,18,total,weight,1,CURVE_LINEAR)）。null = 不衰减。</summary>
    public LevelConveyorCountWeightRampDefinition? CountWeightRamp { get; set; }
}

/// <summary>传送带卡池项的「总数 → 权重」线性曲线（起点权重取池项的 weight，终点为 endWeight）。</summary>
public sealed class LevelConveyorCountWeightRampDefinition
{
    /// <summary>曲线起点计数（原版 LilyPad: 0）。</summary>
    public int MinCount { get; set; }
    /// <summary>曲线终点计数（原版 LilyPad: 18）。</summary>
    public int MaxCount { get; set; } = 18;
    /// <summary>到达 MaxCount 时的整数权重（原版 LilyPad: 1）。</summary>
    public int EndWeight { get; set; } = 1;
}

public sealed class LevelConveyorCrowdRuleDefinition
{
    /// <summary>带上的同种卡数量 ≥ 此值时权重改为 5。</summary>
    public int MinCountFor5 { get; set; } = 3;
    /// <summary>带上的同种卡数量 ≥ 此值时权重改为 1（优先于 MinCountFor5）。</summary>
    public int MinCountFor1 { get; set; } = 4;
}

/// <summary>Wall-nut Bowling 规则参数。缺省值即原版 1-5 的通用规则。</summary>
public sealed class LevelWallnutBowlingDefinition
{
    public bool Enabled { get; set; } = true;

    /// <summary>可落卡的列；原版 1-5 仅 0..2。空 = 全部列。</summary>
    public List<int> AllowedColumns { get; set; } = new() { 0, 1, 2 };

    public bool ShowStripe { get; set; } = true;
    public string StripeTexture { get; set; } = "Wallnut_bowlingstripe.png";
    public int StripeX { get; set; } = 268;
    public int StripeY { get; set; } = 77;

    /// <summary>
    /// 红线在过场（Intro）阶段就显示：原版冒险 1-5 CutScene::StartLevelIntro 把 mShowBowlingLine
    /// 直接置 true（首通/重玩都可见）；挑战模式过场不置位，进入战斗 Challenge::StartLevel 才置位。
    /// 普通 bowling 数据缺省 false；1-5 的 wallnutBowling 块显式开启。</summary>
    public bool ShowStripeFromIntro { get; set; }

    /// <summary>滚动使用的 reanim 与层（Wallnut 的 _ground 是隐藏控制轨，决定全局帧范围 43..55）。</summary>
    public string RollReanim { get; set; } = "Wallnut";
    public string RollLayer { get; set; } = "_ground";
    /// <summary>原版 PlantInitialize: mAnimRate = RandRangeFloat(12, 18)（Wallnut / Explode-o-nut）。</summary>
    public float MinAnimRate { get; set; } = 12f;
    public float MaxAnimRate { get; set; } = 18f;
    /// <summary>普通植物影子（Plant::DrawShadow 通用分支）：86x36 plantshadow.png，根坐标(-3,+51)，不随滚动旋转。</summary>
    public string ShadowTexture { get; set; } = "plantshadow.png";
    public float ShadowOffsetX { get; set; } = -3f;
    public float ShadowOffsetY { get; set; } = 51f;
}

/// <summary>
/// Whack-a-Zombie 通用 minigame 参数。全部为数据字段；运行规则由 whack_a_zombie 模式实现，
/// 不按关卡 id 分支。仅 minigameMode=whack_a_zombie 时有效。
/// </summary>
public sealed class LevelWhackAZombieDefinition
{
    public bool Enabled { get; set; } = true;

    /// <summary>开局随机放置的墓碑数（原版 9；只在尚未有墓的格子上放置，先清除占格植物）。</summary>
    public int InitialGraves { get; set; } = 9;

    /// <summary>潮次开始时回补墓碑的目标下限（原版 5）。</summary>
    public int MinimumGraves { get; set; } = 5;

    /// <summary>每潮倒计时减到该值且 currentWave&gt;0 时回补墓碑（原版 100）。</summary>
    public int GraveRefillCountdown { get; set; } = 100;

    // 墓碑候选格矩形（含端点）：原版列 3..8、行 0..4。
    public int GraveColumnMin { get; set; } = 3;
    public int GraveColumnMax { get; set; } = 8;
    public int GraveRowMin { get; set; } = 0;
    public int GraveRowMax { get; set; } = 4;

    /// <summary>候选格已有植物/为空时的抽选权重（原版 1 / 100000）。</summary>
    public int OccupiedCellWeight { get; set; } = 1;
    public int EmptyCellWeight { get; set; } = 100000;

    /// <summary>潮次数（原版 8）；须与 waves.count 一致（waves.points.budgets 必须为空）。</summary>
    public int WaveCount { get; set; } = 8;

    /// <summary>SCENE_PLAYING 后首潮倒计时 tick（原版 200）；须与 waves.firstCountdown 一致。</summary>
    public int FirstWaveCountdown { get; set; } = 200;

    /// <summary>每潮间隔 tick（原版 2000）。</summary>
    public int WaveIntervalTicks { get; set; } = 2000;

    /// <summary>Whack 专用僵尸池（原版 ZOMBIE / CONEHEAD_ZOMBIE / BUCKETHEAD_ZOMBIE）；绕过 allowedLevels 矩阵。</summary>
    public List<string> AllowedZombies { get; set; } = new();

    public LevelWhackHammerDefinition Hammer { get; set; } = new();

    /// <summary>最终潮一次性生成数量（原版 20，与可用墓格取 min）。</summary>
    public int FinalWaveCount { get; set; } = 20;

    /// <summary>最终潮僵尸最大速度（原版 2）。</summary>
    public double FinalWaveMaxSpeed { get; set; } = 2.0;

    // 以下 4 个概率数组均按 phase=0..5 索引，长度必须为 6，值域 0..100。
    public List<int> DoubleChance { get; set; } = new();
    public List<int> TripleChance { get; set; } = new();
    public List<int> PailChance { get; set; } = new();
    public List<int> ConeChance { get; set; } = new();

    /// <summary>潮内分组倒计时随机范围的 [wave1, wave12] 线性曲线端点（起点/终点）。长度 2。</summary>
    public List<int> SpawnCounterStart { get; set; } = new();
    public List<int> SpawnCounterEnd { get; set; } = new();

    /// <summary>僵尸最大速度波次曲线的 [wave1, wave12] 端点（原版 [1, 3]）。长度 2。</summary>
    public List<double> MaxSpeedCurve { get; set; } = new();
}

public sealed class LevelWhackHammerDefinition
{
    /// <summary>锤击判定圆半径（像素，原版 45）。</summary>
    public float Radius { get; set; } = 45f;

    /// <summary>锤击圆心相对鼠标 Y 的偏移（像素，原版 -20）。</summary>
    public float CenterYOffset { get; set; } = -20f;

    /// <summary>命中头盔时对护甲造成的伤害（原版 900；不直接杀死本体）。</summary>
    public int HelmetDamage { get; set; } = 900;
}

/// <summary>Little Trouble 规则参数（3-5 小游戏；数据驱动，运行时不读关卡 id）。</summary>
public sealed class LevelLittleTroubleDefinition
{
    /// <summary>minigameMode=little_trouble 时必须为 true。</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>原版 Zombie::Initialize 876-883 mScaleZombie（0.5）；0 &lt; scale &lt;= 1。</summary>
    public float ZombieScale { get; set; } = 0.5f;

    /// <summary>原版 mBodyHealth/mHelmHealth/mShieldHealth/mFlyingHealth 的整数除数（4）。</summary>
    public int HealthDivisor { get; set; } = 4;

    /// <summary>原版 Board.cpp:5396-5399：非旗帜波后固定倒计时 750 tick（不抽 Rand(600)）。</summary>
    public int InterWaveCountdownTicks { get; set; } = 750;

    /// <summary>原版 Zombie::DropLoot 7301: Rand(4)!=0 跳过掉落；0 = 不启用（原版 4）。</summary>
    public int LootSkipDenominator { get; set; } = 4;

    /// <summary>原版 Zombie::UpdatePlaying 4592-4595: 小僵尸 groans 的 RandRangeFloat(40,50) pitch。
    /// 两者相等 = 不启用该额外抽签。</summary>
    public float GroanPitchMin { get; set; } = 40f;
    public float GroanPitchMax { get; set; } = 50f;
}

/// <summary>
/// r141 4-5 Scary Potter / Vasebreaker block. Pure data: the three adventure stages list their
/// disabled left columns and pot groups in Challenge::ScaryPotterPopulate order. Only SEED and
/// ZOMBIE pots exist in adventure 4-5 (no SCARYPOT_SUN group); the fixed one-packet seed bank
/// (CHERRYBOMB) stays declared in the normal seedBank block and is hidden by the mode at runtime.
/// </summary>
public sealed class LevelScaryPotterDefinition
{
    public bool Enabled { get; set; } = true;

    /// <summary>Hammer reanim definition name (original REANIM_HAMMER -> Hammer.reanim).</summary>
    public string HammerReanim { get; set; } = "Hammer";

    /// <summary>Layer played by ScaryPotterMalletPot. 1.0.0.1051 EN Hammer.reanim has anim_open_pot
    /// (frames 9..16, 8 frames); PvZ-Portable says anim_pot_open which does not exist in EN assets.</summary>
    public string HammerAnimation { get; set; } = "anim_open_pot";

    /// <summary>PlayReanim rate 40.0f; tick delay = FrameCount / (rate / 100) = 20 ticks.</summary>
    public float HammerAnimRate { get; set; } = 40f;

    /// <summary>ScaryPotterStart adventure advice keys (source 3762/3904).</summary>
    public string InitialAdviceKey { get; set; } = "ADVICE_USE_SHOVEL_ON_POTS";
    public string DestroyAdviceKey { get; set; } = "ADVICE_DESTROY_POTS_TO_FINISH_LEVEL";

    /// <summary>Adventure stages in mSurvivalStage order (0,1,2).</summary>
    public List<LevelScaryPotterStageDefinition> Stages { get; set; } = new();

    /// <summary>R165: standalone CHALLENGE_PAGE_PUZZLE Vasebreaker level (P-SP-1..9/ENDLESS).
    /// False for adventure 4-5. Puzzle levels have no mowers, no Dave stage link and their
    /// completion is handled by the puzzle menu rules (ChallengeScreen.cpp 275-296).</summary>
    public bool PuzzleMode { get; set; }

    /// <summary>Vasebreaker ENDLESS scaling block (Challenge.cpp 3724-3742); null otherwise.</summary>
    public LevelScaryPotterEndlessDefinition? Endless { get; set; }

    /// <summary>R165 SP1 first-time Crazy Dave dialogue start key (original 3000; CutScene.cpp
    /// 812-815 sets it only for SCARY_POTTER_1 and !HasBeatenChallenge). 0 = none.</summary>
    public int IntroDaveKey { get; set; }
}

/// <summary>R165 Vasebreaker ENDLESS: the single base stage is scaled per run-stage.</summary>
public sealed class LevelScaryPotterEndlessDefinition
{
    public bool Enabled { get; set; } = true;
    /// <summary>Vasebreaker ENDLESS awards at mSurvivalStage % AwardEveryStages == 0 (source 3836).</summary>
    public int AwardEveryStages { get; set; } = 10;
    /// <summary>extra = clamp(stage / ExtraGargantuarsEveryStages, 0, MaxExtraGargantuars).</summary>
    public int ExtraGargantuarsEveryStages { get; set; } = 10;
    public int MaxExtraGargantuars { get; set; } = 8;
    public string DiminishingZombieId { get; set; } = "ZOMBIE";
    public string GrowingZombieId { get; set; } = "GARGANTUAR";
}

public sealed class LevelScaryPotterStageDefinition
{
    /// <summary>Columns whose 5 cells start with weight 0 (ScaryPotterDontPlaceInCol).</summary>
    public List<int> DisabledColumns { get; set; } = new();

    /// <summary>Pot groups in ScaryPotterPlacePot call order (seed first then zombie, as source).</summary>
    public List<LevelScaryPotterPotGroupDefinition> Pots { get; set; } = new();

    /// <summary>ScaryPotterChangePotType(GRIDITEM_STATE_SCARY_POT_LEAF, n): seed pots only.</summary>
    public int LeafDisguises { get; set; }
}

public sealed class LevelScaryPotterPotGroupDefinition
{
    /// <summary>"seed", "zombie" or "sun" (SCARYPOT_SEED / SCARYPOT_ZOMBIE / SCARYPOT_SUN).</summary>
    public string Kind { get; set; } = "seed";
    /// <summary>Seed id for kind=seed (PEASHOOTER / SNOW_PEA / SQUASH / HYPNO_SHROOM).</summary>
    public string SeedId { get; set; } = string.Empty;
    /// <summary>Zombie id for kind=zombie (ZOMBIE / BUCKETHEAD_ZOMBIE / FOOTBALL_ZOMBIE / DANCING_ZOMBIE / JACK_IN_THE_BOX_ZOMBIE).</summary>
    public string ZombieId { get; set; } = string.Empty;
    public int Count { get; set; }
}

/// <summary>schema 中受控词的常量集合；新增取值时同步 docs/LEVEL_FORMAT.md。</summary>
public static class LevelVocab
{
    public static readonly string[] TerrainKinds = { "day", "night", "pool", "fog", "roof" };

    public static readonly string[] LevelTypes = { "adventure", "tutorial", "scary_potter", "survival", "izombie" };

    public static readonly string[] SeedBankModes = { "locked", "auto", "chooser", "conveyor" };

    /// <summary>isMinigame/minigameMode 已实现的棋盘规则 id。</summary>
    public static readonly string[] MinigameModes = { "wallnut_bowling", "whack_a_zombie", "little_trouble", "scary_potter", "last_stand", "beghouled", "raining_seeds", "seeing_stars", "slot_machine", "invisi_ghoul", "portal_combat", "zom_botany", "challenge", "izombie" };

    /// <summary>conveyorMode 已实现的传送带算法 id（不是关卡名）。</summary>
    public static readonly string[] ConveyorModes = { "weighted_pool" };

    /// <summary>选卡策略名：产品默认 unlock-count / 零售原版 first-time。见 <see cref="SeedChooserPolicy"/>。</summary>
    public static readonly string[] ChooserPolicies = SeedChooserPolicy.PolicyNames;

    /// <summary>Reward.Kind：新植物卡包 / 奖杯 / 便条 / 铁铲道具 / 郊区图鉴 / 疯狂戴夫车钥匙 / 4-4 magic taco。</summary>
    public static readonly string[] RewardKinds = { "seed", "trophy", "note", "shovel", "almanac", "carkeys", "taco", "watering_can" };

    /// <summary>Reward.AwardAction：空=下一关；openAlmanac=先打开局内图鉴再下一关；openStore=先打开商店再下一关。</summary>
    public static readonly string[] RewardActions = { "openAlmanac", "openStore" };

    /// <summary>Reward.Fade：White 关卡淡出 / Black 原版便条关卡淡出。</summary>
    public static readonly string[] RewardFades = { "white", "black" };

    /// <summary>Reward.DropPickupEffect：落物落地后原版粒子系统（空=按 Kind 默认）。</summary>
    public static readonly string[] RewardPickupEffects = { "none", "seed_packet", "award_pickup_arrow" };

    public static readonly string[] WaveModes = { "script", "points" };

    public static readonly string[] ZombiePoolStrategies = { "allowedZombies", "autoByStartingLevel" };

    public static readonly string[] FlagMeterModes = { "auto", "always", "never" };

    public static readonly string[] CameraEasings = { "linear", "easeInOut" };

    public static readonly string[] RenderLayerNames = { "ground", "lawn", "top" };

    public static readonly string[] TutorialTriggers =
    {
        "levelStart", "firstZombie", "zombieSpawned", "waveStarted",
        "plantSelected", "plantPlaced", "cardReady",
        "sunSpawned", "sunCollected", "tick",
    };

    public static readonly string[] TutorialActions = { "hint", "none", "hideHintBand", "showHintBand" };

    public static readonly string[] TutorialHighlights = { "", "seedbank", "lawn", "sun", "shovel" };

    public static readonly string[] SpecialEventTypes =
    {
        "spawnZombie", "hint", "grantSun", "playSound", "hugeWave",
    };

    public static bool Contains(string[] values, string? value) =>
        value is not null && Array.Exists(values, item => string.Equals(item, value, StringComparison.Ordinal));

    public static string Allowed(string[] values) => string.Join(", ", values);
}

/// <summary>R165 original Survival page run definition (ChallengeScreen.cpp gChallengeDefs, CHALLENGE_PAGE_SURVIVAL).</summary>
public sealed class LevelSurvivalDefinition
{
    public bool Enabled { get; set; }

    /// <summary>normal | hard | endless. Matches LawnApp::IsSurvivalNormal/Hard/Endless.</summary>
    public string Kind { get; set; } = "normal";

    /// <summary>1..5 = day/night/pool/fog/roof (PickBackground). Visible Endless is pool (3).</summary>
    public int TerrainStage { get; set; } = 1;

    /// <summary>Original GameMode enum value 1..15 (normal 1-5, hard 6-10, endless 11-15). Used by Board::GetLevelRandSeed.</summary>
    public int GameModeIndex { get; set; } = 1;

    /// <summary>Waves per stage: normal 10, hard/endless 20 (Board::GetNumWavesPerSurvivalStage).</summary>
    public int WavesPerStage { get; set; } = 10;

    /// <summary>Flags earned per completed stage: 1 normal, 2 hard/endless (W/10).</summary>
    public int FlagsPerStage { get; set; } = 1;

    /// <summary>Stages needed to finish: 5 for normal/hard; 0 = endless (IsFinalSurvivalStage always false).</summary>
    public int StagesToWin { get; set; } = 5;

    /// <summary>LawnStrings challenge name key, e.g. SURVIVAL_DAY_NORMAL.</summary>
    public string NameKey { get; set; } = string.Empty;

    /// <summary>ADVICE_SURVIVE_FLAGS (normal/hard) or ADVICE_SURVIVE_ENDLESS (endless) shown at stage 0.</summary>
    public string AdviceKey { get; set; } = "ADVICE_SURVIVE_FLAGS";

    /// <summary>Original ChallengeScreen page cell (row*5+col, icon cel from Survival_Thumbnails).</summary>
    public int MenuRow { get; set; }
    public int MenuCol { get; set; }
    public int IconIndex { get; set; }

    [JsonIgnore] public bool IsEndless => string.Equals(Kind, "endless", StringComparison.OrdinalIgnoreCase);
    [JsonIgnore] public bool IsHard => string.Equals(Kind, "hard", StringComparison.OrdinalIgnoreCase);
    [JsonIgnore] public bool IsNormal => string.Equals(Kind, "normal", StringComparison.OrdinalIgnoreCase);
}
