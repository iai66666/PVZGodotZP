using System.Text.Json.Serialization;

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
    /// </remarks>
    public const int CurrentSchemaVersion = 2;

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

    /// <summary>选关/存档界面显示名；空则使用 <see cref="Id"/>。</summary>
    public string DisplayName { get; set; } = string.Empty;

    [JsonRequired] public LevelTerrainDefinition Terrain { get; set; } = new();

    /// <summary>Gravestone spawn sites; null/empty = no gravestones (night levels use this).</summary>
    public LevelGravesDefinition? Graves { get; set; }

    [JsonRequired] public int StartingSun { get; set; }

    [JsonRequired] public LevelSeedBankDefinition SeedBank { get; set; } = new();

    /// <summary>允许出现的僵尸 id 列表（点数模式抽怪池；显式脚本模式仅用于校验/展示）。</summary>
    public List<string> AllowedZombies { get; set; } = new();

    [JsonRequired] public LevelWavesDefinition Waves { get; set; } = new();

    /// <summary>显式教学脚本；null 表示没有额外教学。</summary>
    public LevelTutorialDefinition? Tutorial { get; set; }

    /// <summary>关卡内定时脚本事件（刷僵尸、提示、奖励阳光、播放音效等）。</summary>
    public List<LevelSpecialEventDefinition> SpecialEvents { get; set; } = new();

    /// <summary>通关奖励；null 表示没有奖励数据。</summary>
    public LevelRewardDefinition? Reward { get; set; }

    /// <summary>重玩时的首波倒计时（tick）；0 表示与 <see cref="Waves"/>.FirstCountdown 相同。
    /// 例如 1-2 首通 5000 / 重玩 1800。</summary>
    public int FirstCountdownReplay { get; set; }

    /// <summary>下一关 id；空表示没有下一关。加载时校验引用存在。</summary>
    public string NextLevel { get; set; } = string.Empty;

    public LevelMusicDefinition Music { get; set; } = new();

    public LevelUiDefinition Ui { get; set; } = new();

    public LevelPresentationDefinition Presentation { get; set; } = new();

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
    /// <summary>script（显式脚本）/ points（点数预算）。</summary>
    [JsonRequired] public string Mode { get; set; } = "points";

    /// <summary>波数（script 模式必须等于 script 长度）。</summary>
    [JsonRequired] public int Count { get; set; }

    /// <summary>首波倒计时（tick）；script 模式必须等于第 0 波的 countdown。</summary>
    [JsonRequired] public int FirstCountdown { get; set; }

    /// <summary>显式波次脚本（script 模式必填）。</summary>
    public List<LevelScriptWaveDefinition> Script { get; set; } = new();

    /// <summary>点数预算规则（points 模式必填）。</summary>
    public LevelPointRulesDefinition? Points { get; set; }

    /// <summary>大波预警规则（两种模式共用）。</summary>
    public LevelHugeWaveDefinition HugeWave { get; set; } = new();

    /// <summary>血量阈值提前推进规则（points 模式生效）。</summary>
    public LevelHealthAdvanceDefinition HealthAdvance { get; set; } = new();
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
/// 供对拍与调试，WaveDirector 以 forcedZombies/missingZombies/spendBudget 为准。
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

    /// <summary>这些教学状态下 WaveDirector 不推进出怪倒计时（1-1 = [1,2,3]）。</summary>
    public List<int> BlockSpawningStates { get; set; } = new();

    public List<LevelTutorialStepDefinition> Steps { get; set; } = new();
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

/// <summary>通关奖励。</summary>
public sealed class LevelRewardDefinition
{
    /// <summary>奖励的 SEED id 列表（解锁新植物）。</summary>
    public List<string> Seeds { get; set; } = new();

    /// <summary>奖励金币数。</summary>
    public int Money { get; set; }

    /// <summary>奖励展示文本。</summary>
    public string Text { get; set; } = string.Empty;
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

    /// <summary>按 SEED id 覆盖卡面贴图，如 { "PEASHOOTER": "packet_peashooter_1_2.png" }。</summary>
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

    /// <summary>是否显示铲子。</summary>
    public bool ShowShovel { get; set; }

    /// <summary>首通是否播放原版 READY SET PLANT 音效（1-1 source=0）。</summary>
    public bool ReadySetPlantSound { get; set; } = true;

    /// <summary>可见种子槽数量（3/4/5/6/10）；0 表示按当前卡牌数自动选择。</summary>
    public int SeedBankSlots { get; set; }

    /// <summary>Optional scripted shovel tutorial (1-5): dialogue art, shovel art,
    /// and whether the seed bank is hidden until the shovel is picked up.</summary>
    public LevelShovelTutorialDefinition? ShovelTutorial { get; set; }

    /// <summary>波次开始音效（1-1 教学关为 false）。</summary>
    public bool WaveStartedSound { get; set; } = true;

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

    /// <summary>贴图文件名。</summary>
    public string Texture { get; set; } = string.Empty;

    /// <summary>绘制 X（逻辑像素）。</summary>
    public int X { get; set; }

    /// <summary>绘制 Y（逻辑像素）。</summary>
    public int Y { get; set; }
}

/// <summary>提示条参数。</summary>
public sealed class LevelHintBandDefinition
{
    public int Y { get; set; } = 400;

    public int Height { get; set; } = 105;

    /// <summary>首个僵尸出现后隐藏（1-1 教学）。</summary>
    public bool HideAfterFirstZombie { get; set; }
}

/// <summary>schema 中受控词的常量集合；新增取值时同步 docs/LEVEL_FORMAT.md。</summary>
public static class LevelVocab
{
    public static readonly string[] TerrainKinds = { "day", "night", "pool", "fog", "roof" };

    public static readonly string[] LevelTypes = { "adventure", "tutorial" };

    public static readonly string[] SeedBankModes = { "locked", "auto", "chooser" };

    public static readonly string[] WaveModes = { "script", "points" };

    public static readonly string[] ZombiePoolStrategies = { "allowedZombies", "autoByStartingLevel" };

    public static readonly string[] FlagMeterModes = { "auto", "always", "never" };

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
