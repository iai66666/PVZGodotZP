using PVZGodotZP.Core;

namespace PVZGodotZP.Data;

/// <summary>选卡模式。</summary>
public enum CardSelectionMode
{
    /// <summary>固定卡槽，玩家不能改。</summary>
    Locked,

    /// <summary>按数据自动填槽（无选卡界面）。</summary>
    Auto,

    /// <summary>玩家在选卡界面挑卡。</summary>
    Chooser,

    /// <summary>传送带供卡（seedBank.mode=conveyor）：无静态预选卡，运行时 Conveyor 生成。</summary>
    Conveyor,
}

/// <summary>波次模式。</summary>
public enum WaveMode
{
    /// <summary>显式脚本：逐波给定僵尸列表与倒计时。</summary>
    Script,

    /// <summary>点数预算：按点数/权重生成每一波。</summary>
    Points,
}

/// <summary>Gravestone site resolved from the level JSON (rows are picked at board init).</summary>
public sealed class GraveSitePlan
{
    public int Column { get; init; }
    public int Count { get; init; }
    public int CounterRandomRange { get; init; } = 50;
}

/// <summary>开局卡槽里的一张卡。</summary>
public sealed class PlannedCard
{
    public int Slot { get; init; }
    public int SeedIndex { get; init; }
    public string SeedId { get; init; } = string.Empty;
}

/// <summary>脚本模式的一波（zombie id 已解析成类型索引）。</summary>
public sealed class PlannedWave
{
    public int Index { get; init; }
    public int CountdownTicks { get; init; }
    public bool IsFlag { get; init; }
    public bool IsHugeWave { get; init; }
    public IReadOnlyList<int> ZombieTypeIndices { get; init; } = Array.Empty<int>();
}

/// <summary>逐波预算（zombie id 已解析成类型索引）。</summary>
public sealed class PlannedWaveBudget
{
    public int Index { get; init; }
    public bool IsFlag { get; init; }
    public int BasePoints { get; init; }
    public int PlainNormals { get; init; }
    public int PointsAfterFlag { get; init; }
    public double PointMultiplier { get; init; } = 1.0;
    public int PointsAfterMultiplier { get; init; }
    public int IntroZombieTypeIndex { get; init; } = -1;
    public IReadOnlyList<int> ForcedZombieTypeIndices { get; init; } = Array.Empty<int>();
    public IReadOnlyList<int> MissingZombieTypeIndices { get; init; } = Array.Empty<int>();
    public int PointsAfterMissing { get; init; }
    public int SpendBudget { get; init; }
}

/// <summary>点数模式的规则（已解析成类型索引/整数参数）。</summary>
public sealed class ResolvedPointRules
{
    public double PointMultiplier { get; init; } = 1.0;
    public IReadOnlyList<PlannedWaveBudget> Budgets { get; init; } = Array.Empty<PlannedWaveBudget>();
    public int BasePoints { get; init; } = 1;
    public int PointsEveryWaves { get; init; } = 3;
    public int PointsStep { get; init; } = 1;
    public IReadOnlyDictionary<int, int> PointsByWave { get; init; } = new Dictionary<int, int>();
    public int MaxZombiesPerWave { get; init; } = SimConstants.MaxZombiesInWave;
    public IReadOnlyList<int> FlagWaveIndices { get; init; } = Array.Empty<int>();
    public int FlagWaveEvery { get; init; } = 10;
    public double FlagPointMultiplier { get; init; } = 2.5;
    public int FlagPlainZombieCap { get; init; } = 8;
    public int FlagPlainZombieTypeIndex { get; init; } = SimCombat.ZombieNormal;
    public int FlagZombieTypeIndex { get; init; } = SimCombat.ZombieFlag;
    public bool FinalWaveAddAllAllowed { get; init; } = true;
    public bool AddIntroducedAtHalf { get; init; } = true;
    public bool AddIntroducedAtFinal { get; init; } = true;
    public int IntroducedZombieTypeIndex { get; init; } = -1;
    public int NormalCountdown { get; init; } = 2500;
    public int CountdownRandomRange { get; init; } = 600;
    public int AfterFlagCountdown { get; init; } = 4500;
    public IReadOnlyList<int> AllowedZombieTypeIndices { get; init; } = Array.Empty<int>();
}

/// <summary>解释后的波次计划：显式脚本或点数规则二选一。</summary>
public sealed class LevelWaveSchedule
{
    public WaveMode Mode { get; init; }
    public int WaveCount { get; init; }
    public int FirstCountdownTicks { get; init; }

    /// <summary>重玩首波倒计时；0 = 与 <see cref="FirstCountdownTicks"/> 相同。</summary>
    public int FirstCountdownReplayTicks { get; init; }
    public IReadOnlyList<PlannedWave> ScriptWaves { get; init; } = Array.Empty<PlannedWave>();
    public ResolvedPointRules? Points { get; init; }
    public IReadOnlyList<bool> Flags { get; init; } = Array.Empty<bool>();
    public IReadOnlyList<bool> HugeWaves { get; init; } = Array.Empty<bool>();
    public int HugeWaveWarningTicks { get; init; } = 750;
    public int HugeWaveTriggerCountdown { get; init; } = 5;
    /// <summary>大波/旗帜波预警期间显示的文案 key（空 = 不显示）；由 waves.hugeWave.warningTextKey 提供。</summary>
    public string HugeWaveWarningTextKey { get; init; } = "ADVICE_HUGE_WAVE";
    public double HealthMinFraction { get; init; } = 0.5;
    public double HealthMaxFraction { get; init; } = 0.65;
    public int HealthFloorCountdown { get; init; } = 200;
    public int HealthMinElapsedTicks { get; init; } = 400;
    /// <summary>r109 same-wave follower release interval (100Hz ticks); 0 = legacy same-tick wave.</summary>
    public int SpawnStaggerTicks { get; init; } = LevelWavesDefinition.DefaultSpawnStaggerTicks;

    public bool IsScript => Mode == WaveMode.Script;

    public bool IsFlagWave(int waveIndex) =>
        waveIndex >= 0 && waveIndex < Flags.Count && Flags[waveIndex];

    public bool IsHugeWave(int waveIndex) =>
        waveIndex >= 0 && waveIndex < HugeWaves.Count && HugeWaves[waveIndex];
}

/// <summary>
/// 解释后的单关运行时计划：模拟层只读这里，不再读 <see cref="LevelDef"/> 的散字段。
/// 由 <see cref="LevelInterpreter"/> 从 <see cref="LevelDefinition"/> 解析得到。
/// </summary>
public sealed class LevelPlan
{
    public LevelDefinition Definition { get; init; } = new();
    public int Index { get; init; }
    public int Area { get; init; }
    public int Sub { get; init; }
    public string Id { get; init; } = string.Empty;
    public string DisplayName { get; init; } = string.Empty;
    public string Handler { get; init; } = "adventure";
    public TerrainKind Terrain { get; init; }
    /// <summary>W5 M10: Board::StageIsNight, not just the terrain atlas. BACKGROUND_6_BOSS
    /// (5-10) is a night roof: definition.Background.Night carries the otherwise-lost palette.
    /// </summary>
    public bool IsStageNight => Terrain is TerrainKind.Night or TerrainKind.Fog || Definition.Background?.Night == true;
    public int Rows { get; init; }
    public IReadOnlyList<int> PlayableRows { get; init; } = Array.Empty<int>();

    /// <summary>Gravestone sites to spawn at board init (empty = none).</summary>
    public IReadOnlyList<GraveSitePlan> Graves { get; init; } = Array.Empty<GraveSitePlan>();

    /// <summary>
    /// r65 Zombie::SpawnZombiesFromGraves -> PickGraveRisingZombieType weighted pool. The
    /// original considers NORMAL then CONE (PAIL is appended only when the stage has no
    /// gravestones, which can never reach SpawnZombiesFromGraves); entries are resolved from
    /// the generic zombie definitions' pickWeight and startingLevel, never from a level id.
    /// </summary>
    public IReadOnlyList<GraveRisingZombieCandidate> GraveRisingZombies { get; init; } =
        Array.Empty<GraveRisingZombieCandidate>();

    /// <summary>r118: source Board::SpawnZombiesFromPool aCount (data PoolRise.Count; 0 = none).</summary>
    public int PoolRiseCount { get; init; }

    /// <summary>r118: Zombie::PickGraveRisingZombieType candidate pool for pool stages:
    /// NORMAL, CONE and (StageHasGraveStones false on pool) PAIL; weight = pickWeight, zeroed for
    /// a type not in AllowedZombies (NORMAL always kept) and for StartingLevel &gt; level index.</summary>
    public IReadOnlyList<GraveRisingZombieCandidate> PoolRiseZombies { get; init; } =
        Array.Empty<GraveRisingZombieCandidate>();

    /// <summary>r141: interpreted fog block; null = StageHasFog()==false (no fog state at all).</summary>
    public FogPlan? Fog { get; init; }

    /// <summary>r141 4-10: interpreted stormyNight block; null = not a Stormy Night level.</summary>
    public StormyNightPlan? StormyNight { get; init; }

    /// <summary>入场墓碑升起阶段时长（tick）；无 graves 时为 0。</summary>
    public int GraveRevealTicks { get; init; }

    public int StartingSun { get; init; }

    /// <summary>已解析的天降生成开关：数据显式覆盖优先，否则由 StageIsNight 推导（night/fog 关闭）。</summary>
    public bool SkySunEnabled { get; init; } = true;

    /// <summary>
    /// 已解析的初始天空阳光倒计时抽取开关。与运行时是否实际生成天降（UsesSkySun）分离：
    /// day/pool/roof 默认仍抽（含白天 conveyor/bowling）；night/fog 默认不抽。
    /// </summary>
    public bool RollsInitialSkySun { get; init; } = true;

    public CardSelectionMode CardSelection { get; init; }
    public IReadOnlyList<PlannedCard> Cards { get; init; } = Array.Empty<PlannedCard>();

    /// <summary>规则变体（仅驱动 LevelRuntime 构造；不改变 adventure 存档/奖励语义）。</summary>
    public bool IsMinigame { get; init; }
    public string MinigameMode { get; init; } = string.Empty;
    /// <summary>R165 standalone MiniGames-page variant key (empty on all adventure levels).</summary>
    public string ChallengeModeId { get; init; } = string.Empty;
    /// <summary>R165 survival block (null on every adventure/standalone-minigame definition).</summary>
    public LevelSurvivalDefinition? Survival { get; init; }
    public string ConveyorMode { get; init; } = string.Empty;

    /// <summary>scary_potter（4-5 Vasebreaker）已解析的三阶段 pot 配置；其余模式为 null。</summary>
    public ScaryPotterPlan? ScaryPotter { get; init; }

    /// <summary>whack_a_zombie 模式的已解析配置（僵尸 id 已解析为类型索引）；其余模式为 null。</summary>
    public WhackAZombiePlan? WhackAZombie { get; init; }

    /// <summary>little_trouble 模式的已解析规则（缩放/生命/间隔/掉落/音高）；其余模式为 null。</summary>
    public LittleTroublePlan? LittleTrouble { get; init; }

    public int ChooserRequired { get; init; }
    public IReadOnlyList<int> ChooserPoolSeedIndices { get; init; } = Array.Empty<int>();
    public LevelWaveSchedule Waves { get; init; } = new();

    /// <summary>教学状态机（1-1）；null 表示没有教学脚本。</summary>
    public TutorialPlan? Tutorial { get; init; }

    public bool IsSingleLane => PlayableRows.Count == 1;

    /// <summary>推荐的高亮行（单行教学关用于提示/草皮定位）。</summary>
    public int PrimaryRow => PlayableRows.Count > 0 ? PlayableRows[0] : 0;
}

/// <summary>One weighted grave-rising zombie option (generic type index + source pickWeight).</summary>
public readonly record struct GraveRisingZombieCandidate(int TypeIndex, int Weight);

/// <summary>r141: interpreted LevelDefinition.Fog (Board::StageHasFog / LeftFogColumn).</summary>
public sealed class FogPlan
{
    public bool Enabled { get; init; }
    /// <summary>0-based leftmost fog column; Board::LeftFogColumn (4/5/6 per level data).</summary>
    public int LeftColumn { get; init; }
    /// <summary>Optional explicit CutScene roll-in tick override (null = derived 5950+sod+grave+Dave).</summary>
    public int? RollInTickOverride { get; init; }
    /// <summary>r141 optional CutScene mFogTime override (null = FogRules.FogTimeTicks formula).</summary>
    public int? FogTimeTicksOverride { get; init; }
}

/// <summary>r141 interpreted LevelDefinition.StormyNight (enabled flag only; source timings live in Core.StormyNightRules).</summary>
public sealed class StormyNightPlan
{
    public bool Enabled { get; init; }
}

/// <summary>r141 Scary Potter / Vasebreaker 已解析参数（全部来自 scaryPotter JSON block）。</summary>
public sealed class ScaryPotterPlan
{
    public bool Enabled { get; init; }
    public string HammerReanim { get; init; } = "Hammer";
    public string HammerAnimation { get; init; } = "anim_open_pot";
    public float HammerAnimRate { get; init; } = 40f;
    public string InitialAdviceKey { get; init; } = "ADVICE_USE_SHOVEL_ON_POTS";
    public string DestroyAdviceKey { get; init; } = "ADVICE_DESTROY_POTS_TO_FINISH_LEVEL";
    public IReadOnlyList<ScaryPotterStagePlan> Stages { get; init; } = Array.Empty<ScaryPotterStagePlan>();
    /// <summary>R165 Puzzle-page Vasebreaker level (not adventure 4-5).</summary>
    public bool PuzzleMode { get; init; }
    /// <summary>SP1 first-time Crazy Dave opening message key (0 = none).</summary>
    public int IntroDaveKey { get; init; }
    /// <summary>R165 ENDLESS scaling rules; null for every other Scary Potter level.</summary>
    public ScaryPotterEndlessPlan? Endless { get; init; }
}

/// <summary>R165 Vasebreaker ENDLESS scaling (Challenge.cpp 3724-3742, 3836).</summary>
public sealed class ScaryPotterEndlessPlan
{
    public bool Enabled { get; init; }
    public int AwardEveryStages { get; init; } = 10;
    public int ExtraGargantuarsEveryStages { get; init; } = 10;
    public int MaxExtraGargantuars { get; init; } = 8;
    public string DiminishingZombieId { get; init; } = "ZOMBIE";
    public string GrowingZombieId { get; init; } = "GARGANTUAR";
}

public sealed class ScaryPotterStagePlan
{
    public IReadOnlyList<int> DisabledColumns { get; init; } = Array.Empty<int>();
    public IReadOnlyList<ScaryPotterPotGroupPlan> Pots { get; init; } = Array.Empty<ScaryPotterPotGroupPlan>();
    public int LeafDisguises { get; init; }
}

public sealed class ScaryPotterPotGroupPlan
{
    public bool IsSeed { get; init; }
    public int SeedIndex { get; init; } = -1;
    public string SeedId { get; init; } = string.Empty;
    public int ZombieTypeIndex { get; init; } = -1;
    public string ZombieId { get; init; } = string.Empty;
    /// <summary>SCARYPOT_SUN: Count suns 1..3 are rolled at population time, not here.</summary>
    public bool IsSun { get; init; }
    public int Count { get; init; }
}

/// <summary>Whack-a-Zombie 已解析参数（AllowedZombies 解析成稳定 type index）。</summary>
public sealed class WhackAZombiePlan
{
    public bool Enabled { get; init; }
    public int InitialGraves { get; init; }
    public int MinimumGraves { get; init; }
    public int GraveRefillCountdown { get; init; }
    public int GraveColumnMin { get; init; }
    public int GraveColumnMax { get; init; }
    public int GraveRowMin { get; init; }
    public int GraveRowMax { get; init; }
    public int OccupiedCellWeight { get; init; }
    public int EmptyCellWeight { get; init; }
    public int WaveCount { get; init; }
    public int FirstWaveCountdown { get; init; }
    public int WaveIntervalTicks { get; init; }
    public IReadOnlyList<int> AllowedZombieTypeIndices { get; init; } = Array.Empty<int>();
    public WhackHammerPlan Hammer { get; init; } = new();
    public int FinalWaveCount { get; init; }
    public double FinalWaveMaxSpeed { get; init; }
    public IReadOnlyList<int> DoubleChance { get; init; } = Array.Empty<int>();
    public IReadOnlyList<int> TripleChance { get; init; } = Array.Empty<int>();
    public IReadOnlyList<int> PailChance { get; init; } = Array.Empty<int>();
    public IReadOnlyList<int> ConeChance { get; init; } = Array.Empty<int>();
    public IReadOnlyList<int> SpawnCounterStart { get; init; } = Array.Empty<int>();
    public IReadOnlyList<int> SpawnCounterEnd { get; init; } = Array.Empty<int>();
    public IReadOnlyList<double> MaxSpeedCurve { get; init; } = Array.Empty<double>();
}

/// <summary>Little Trouble 已解析规则（纯数据；运行时/阶段逻辑只读这里）。</summary>
public sealed class LittleTroublePlan
{
    public bool Enabled { get; init; }
    public float ZombieScale { get; init; } = 0.5f;
    public int HealthDivisor { get; init; } = 4;
    public int InterWaveCountdownTicks { get; init; } = 750;
    public int LootSkipDenominator { get; init; } = 4;
    public float GroanPitchMin { get; init; } = 40f;
    public float GroanPitchMax { get; init; } = 50f;
}

public sealed class WhackHammerPlan
{
    public float Radius { get; init; }
    public float CenterYOffset { get; init; }
    public int HelmetDamage { get; init; }
}

/// <summary>教学脚本的一步（已解析）。</summary>
public sealed class TutorialStepPlan
{
    public int State { get; init; }
    public string Trigger { get; init; } = string.Empty;
    public string Action { get; init; } = string.Empty;
    public string Highlight { get; init; } = string.Empty;
    public int AtTick { get; init; } = -1;
    public int AtWave { get; init; } = -1;
    public string Text { get; init; } = string.Empty;
    public int? SunCountdownTicks { get; init; }
    public int? ZombieCountdownTicks { get; init; }
    public int? ZombieCountdownStartTicks { get; init; }
}

/// <summary>教学状态机（1-1）：阻塞出怪的状态、所需植物数与步骤。</summary>
public sealed class TutorialPlan
{
    public bool Enabled { get; init; }
    public int RequiredPlants { get; init; }
    public IReadOnlyList<int> BlockSpawningStates { get; init; } = Array.Empty<int>();
    public IReadOnlyList<TutorialStepPlan> Steps { get; init; } = Array.Empty<TutorialStepPlan>();

    public bool BlocksSpawning(int state) => Enabled && BlockSpawningStates.Contains(state);
}

/// <summary>关卡定义无法解释成运行时计划（通常是数据未经过校验就被使用）。</summary>
public sealed class LevelInterpretationException : Exception
{
    public LevelInterpretationException(string levelId, string message)
        : base($"Level '{levelId}' cannot be interpreted: {message}")
    {
        LevelId = levelId;
    }

    public string LevelId { get; }
}

/// <summary>
/// 关卡解释器：把 JSON 定义翻译成模拟层可直接消费的 <see cref="LevelPlan"/>。
/// 纯 C#，不依赖 Godot；所有 SEED/ZOMBIE id 在这里解析成稳定索引。
/// </summary>
public static class LevelInterpreter
{
    public static LevelPlan Interpret(LevelDef level, GameData data)
    {
        ArgumentNullException.ThrowIfNull(level);
        ArgumentNullException.ThrowIfNull(data);
        var definition = level.Definition is { } candidate && candidate.IsDefined
            ? candidate
            : FromLegacy(level, data);
        return Interpret(definition, data);
    }

    public static LevelPlan Interpret(LevelDefinition definition, GameData data)
    {
        ArgumentNullException.ThrowIfNull(definition);
        ArgumentNullException.ThrowIfNull(data);
        if (!definition.IsDefined)
        {
            throw new LevelInterpretationException("<undef>", "the level definition is empty (schemaVersion/id missing)");
        }

        var id = definition.Id;
        var terrain = ParseTerrainOrThrow(definition.Terrain?.Kind, id);
        var rows = EffectiveRows(definition.Terrain?.Kind, definition.Terrain?.Rows ?? 0);
        var playableRows = ResolvePlayableRows(definition, rows);
        var cards = ResolveCards(definition, data, out var selectionMode, out var chooserRequired, out var chooserPool);
        var minigameMode = (definition.MinigameMode ?? string.Empty).Trim().ToLowerInvariant();
        var conveyorMode = (definition.ConveyorMode ?? string.Empty).Trim().ToLowerInvariant();
        if (definition.IsMinigame)
        {
            if (!LevelVocab.Contains(LevelVocab.MinigameModes, minigameMode))
                throw new LevelInterpretationException(id,
                    $"unknown minigameMode '{definition.MinigameMode}'; known: {LevelVocab.Allowed(LevelVocab.MinigameModes)}");
        }
        else if (minigameMode.Length > 0)
        {
            throw new LevelInterpretationException(id,
                $"minigameMode '{minigameMode}' requires isMinigame=true");
        }
        if (conveyorMode.Length > 0)
        {
            if (!LevelVocab.Contains(LevelVocab.ConveyorModes, conveyorMode))
                throw new LevelInterpretationException(id,
                    $"unknown conveyorMode '{definition.ConveyorMode}'; known: {LevelVocab.Allowed(LevelVocab.ConveyorModes)}");
            if (definition.Conveyor is not { Enabled: true })
                throw new LevelInterpretationException(id,
                    "conveyorMode requires a conveyor block with enabled=true");
            // Conveyor完全接管供卡：即使别的关只加了 conveyorMode 而保留旧 seedBank，也不得再带静态卡/选卡池。
            cards = Array.Empty<PlannedCard>();
            selectionMode = CardSelectionMode.Conveyor;
            chooserRequired = 0;
            chooserPool = Array.Empty<int>();
        }

        if (minigameMode == "whack_a_zombie")
        {
            if (definition.WhackAZombie is not { Enabled: true })
                throw new LevelInterpretationException(id,
                    "minigameMode whack_a_zombie requires whackAZombie with enabled=true");
        }
        else if (definition.WhackAZombie is not null)
        {
            throw new LevelInterpretationException(id,
                "whackAZombie is only valid when minigameMode=whack_a_zombie");
        }

        if (minigameMode == "little_trouble")
        {
            if (definition.LittleTrouble is not { Enabled: true })
                throw new LevelInterpretationException(id,
                    "minigameMode little_trouble requires littleTrouble with enabled=true");
        }
        else if (definition.LittleTrouble is not null)
        {
            throw new LevelInterpretationException(id,
                "littleTrouble is only valid when minigameMode=little_trouble");
        }

        if (minigameMode == "scary_potter")
        {
            if (definition.ScaryPotter is not { Enabled: true })
                throw new LevelInterpretationException(id,
                    "minigameMode scary_potter requires scaryPotter with enabled=true");
        }
        else if (definition.ScaryPotter is not null)
        {
            throw new LevelInterpretationException(id,
                "scaryPotter is only valid when minigameMode=scary_potter");
        }

        // v1.0.21 LAST_STAND (MiniGames row15): challenge rules block required with the mode id.
        if (minigameMode == "last_stand")
        {
            if (definition.LastStand is not { Enabled: true })
                throw new LevelInterpretationException(id,
                    "minigameMode last_stand requires lastStand with enabled=true");
        }
        else if (definition.LastStand is not null)
        {
            throw new LevelInterpretationException(id,
                "lastStand is only valid when minigameMode=last_stand");
        }

        // Original Board::Initialize only skips the initial 425 + Rand(276) draw on
        // StageIsNight backgrounds (local asm skips background ids {1,3,5,6,8} =
        // night, fog, boss, mushroom garden, zombiquarium). Conveyor/bowling modes
        // still draw on non-night stages; actual sky-sun spawning is a separate gate.
        var stageIsNight = terrain is TerrainKind.Night or TerrainKind.Fog || definition.Background?.Night == true;
        var skySunEnabled = definition.SkySunEnabled ?? !stageIsNight;
        var rollsInitialSkySun = definition.RollInitialSkySun ?? (!stageIsNight || skySunEnabled);

        return new LevelPlan
        {
            Definition = definition,
            Index = definition.Index,
            Area = definition.Area,
            Sub = definition.Sub,
            Id = id,
            DisplayName = definition.EffectiveDisplayName,
            Handler = definition.HandlerId,
            Terrain = terrain,
            Rows = rows,
            PlayableRows = playableRows,
            Graves = ResolveGraves(definition),
            GraveRisingZombies = ResolveGraveRisingZombies(definition, data),
            PoolRiseCount = definition.PoolRise?.Count ?? 0,
            PoolRiseZombies = ResolvePoolRisingZombies(definition, data),
            GraveRevealTicks = definition.Graves is { } graves ? Math.Max(0, graves.RevealTicks) : 0,
            Fog = ResolveFog(definition, terrain, id),
            StormyNight = ResolveStormyNight(definition, terrain, id),
            StartingSun = definition.StartingSun,
            SkySunEnabled = skySunEnabled,
            RollsInitialSkySun = rollsInitialSkySun,
            CardSelection = selectionMode,
            Cards = cards,
            IsMinigame = definition.IsMinigame,
            MinigameMode = minigameMode,
            ChallengeModeId = definition.ChallengeModeId ?? string.Empty,
            Survival = definition.Survival,
            ConveyorMode = conveyorMode,
            WhackAZombie = ResolveWhackAZombie(definition, data, minigameMode),
            LittleTrouble = ResolveLittleTrouble(definition, minigameMode),
            ScaryPotter = ResolveScaryPotter(definition, data, minigameMode),
            ChooserRequired = chooserRequired,
            ChooserPoolSeedIndices = chooserPool,
            Waves = ResolveWaves(definition, data),
            Tutorial = ResolveTutorial(definition),
        };
    }

    /// <summary>把旧的 levels.json 记录（无 LevelDefinition）投影成 schema v1 定义。</summary>
    public static LevelDefinition FromLegacy(LevelDef level, GameData data)
    {
        ArgumentNullException.ThrowIfNull(level);
        ArgumentNullException.ThrowIfNull(data);
        var kind = level.Background.ToString().ToLowerInvariant();
        var rows = level.Rows > 0 ? level.Rows : BoardGeometry.RowsFor(level.Background);
        var capacity = Math.Min(Math.Max(level.AvailableSeedCount, 0), SimConstants.SeedBankCapacity);
        var seeds = data.Plants
            .OrderBy(plant => plant.SeedIndex)
            .Take(capacity)
            .Select(plant => plant.Id)
            .ToList();

        var waves = new LevelWavesDefinition
        {
            Count = level.WaveCount,
            FirstCountdown = level.FirstWaveCountdownTicks,
            HugeWave = new LevelHugeWaveDefinition(),
            HealthAdvance = new LevelHealthAdvanceDefinition(),
        };

        if (level.Waves.Count > 0)
        {
            waves.Mode = "script";
            // Legacy levels.json has no per-wave flag field; reproduce the old formula once
            // while converting. Live schema v2 data declares flags explicitly.
            var perFlag = Math.Min(Math.Max(level.WaveCount, 1), 10);
            for (var i = 0; i < level.Waves.Count; i++)
            {
                var legacyWave = level.Waves[i];
                var isFlag = level.Index != 1 && perFlag > 0 && i % perFlag == perFlag - 1;
                waves.Script.Add(new LevelScriptWaveDefinition
                {
                    Countdown = legacyWave.CountdownTicks,
                    Flag = isFlag,
                    Zombies = legacyWave.Zombies
                        .Select(typeIndex => data.GetZombie(typeIndex).Id)
                        .ToList(),
                });
            }

            if (waves.Script.Count > 0 && waves.FirstCountdown != waves.Script[0].Countdown)
            {
                waves.FirstCountdown = waves.Script[0].Countdown;
            }
        }
        else
        {
            waves.Mode = "points";
            waves.Points = new LevelPointRulesDefinition
            {
                ZombiePool = level.AllowedZombies.Count > 0 ? "allowedZombies" : "autoByStartingLevel",
            };
        }

        return new LevelDefinition
        {
            SchemaVersion = LevelDefinition.CurrentSchemaVersion,
            Index = level.Index,
            Id = level.Id,
            Area = level.Area,
            Sub = level.Sub,
            Type = "adventure",
            DisplayName = level.Id,
            Terrain = new LevelTerrainDefinition
            {
                Kind = kind,
                Rows = rows,
                PlayableRows = level.PlayableRows.ToList(),
            },
            StartingSun = level.StartingSun,
            SeedBank = new LevelSeedBankDefinition
            {
                Mode = "locked",
                Capacity = SimConstants.SeedBankCapacity,
                Seeds = seeds,
            },
            AllowedZombies = level.AllowedZombies.ToList(),
            Waves = waves,
            NextLevel = string.Empty,
            Music = new LevelMusicDefinition(),
            Ui = new LevelUiDefinition { Label = "Level " + level.Id },
            Presentation = new LevelPresentationDefinition
            {
                FlagMeter = "auto",
                GameOverArt = string.Empty,
            },
        };
    }

    public static bool TryParseTerrain(string? kind, out TerrainKind terrain)
    {
        switch (kind)
        {
            case "day": terrain = TerrainKind.Day; return true;
            case "night": terrain = TerrainKind.Night; return true;
            case "pool": terrain = TerrainKind.Pool; return true;
            case "fog": terrain = TerrainKind.Fog; return true;
            case "roof": terrain = TerrainKind.Roof; return true;
            default: terrain = TerrainKind.Day; return false;
        }
    }

    public static TerrainKind ParseTerrainOrThrow(string? kind, string levelId)
    {
        if (!TryParseTerrain(kind, out var terrain))
        {
            throw new LevelInterpretationException(levelId,
                $"unknown terrain kind '{kind}'; known: {LevelVocab.Allowed(LevelVocab.TerrainKinds)}");
        }

        return terrain;
    }

    /// <summary>行数：显式 rows 优先，否则按地形推导。</summary>
    public static int EffectiveRows(string? kind, int rows)
    {
        if (rows > 0)
        {
            return Math.Clamp(rows, 1, BoardGeometry.MaxRows);
        }

        return TryParseTerrain(kind, out var terrain)
            ? BoardGeometry.RowsFor(terrain)
            : BoardGeometry.MaxRows;
    }

    public static IReadOnlyList<int> ResolvePlayableRows(LevelDefinition definition, int rows)
    {
        var configured = definition.Terrain?.PlayableRows;
        if (configured is { Count: > 0 })
        {
            var resolved = new List<int>(configured.Count);
            foreach (var row in configured)
            {
                if (row >= 0 && row < rows && !resolved.Contains(row))
                {
                    resolved.Add(row);
                }
            }

            resolved.Sort();
            if (resolved.Count > 0)
            {
                return resolved;
            }
        }

        return Enumerable.Range(0, rows).ToArray();
    }

    /// <summary>
    /// r141: LevelDefinition.Fog -&gt; FogPlan. StageHasFog()==false is represented by null (no block
    /// or enabled=false). An enabled fog requires terrain.kind=fog and an explicit 0..8 leftColumn.
    /// Board::StageHasFog (8760-8763) also excludes Stormy Night / Invisi-ghoul; this port has no such
    /// mode yet, so migrated data writes fog.enabled=false for e.g. 4-10 instead of a level-id branch.
    /// </summary>
    private static FogPlan? ResolveFog(LevelDefinition definition, TerrainKind terrain, string id)
    {
        var fog = definition.Fog;
        if (fog is null || !fog.Enabled)
            return null;
        if (terrain != TerrainKind.Fog)
            throw new LevelInterpretationException(id,
                "fog.enabled=true requires terrain.kind=\"fog\" (Board::StageHasFog: background 4 only)");
        if (fog.LeftColumn is < 0 or >= BoardGeometry.Columns)
            throw new LevelInterpretationException(id,
                $"fog.leftColumn {fog.LeftColumn} outside 0..{BoardGeometry.Columns - 1} (Board::LeftFogColumn)");
        if (fog.RollInTick is < 0 or > 10_000_000)
            throw new LevelInterpretationException(id,
                $"fog.rollInTick {fog.RollInTick} outside 0..10000000");
        if (fog.FogTimeTicks is < -10_000_000 or > 10_000_000)
            throw new LevelInterpretationException(id,
                $"fog.fogTimeTicks {fog.FogTimeTicks} outside -10000000..10000000");
        return new FogPlan
        {
            Enabled = true,
            LeftColumn = fog.LeftColumn,
            RollInTickOverride = fog.RollInTick,
            FogTimeTicksOverride = fog.FogTimeTicks,
        };
    }

    /// <summary>
    /// r141 4-10 Stormy Night: enabled requires terrain.kind=fog with fog.enabled=false.
    /// Board::StageHasFog() (8760-8763) is false when IsStormyNightLevel(), while background 4
    /// still provides the six rows with 2/3 as POOL (Board.cpp 1054-1062).
    /// </summary>
    private static StormyNightPlan? ResolveStormyNight(LevelDefinition definition, TerrainKind terrain, string id)
    {
        if (definition.StormyNight is not { Enabled: true })
            return null;
        if (terrain != TerrainKind.Fog)
            throw new LevelInterpretationException(id,
                "stormyNight.enabled=true requires terrain.kind=\"fog\" (background 4 Stormy night: bg4 rows 2/3 pool)");
        if (definition.Fog is { Enabled: true })
            throw new LevelInterpretationException(id,
                "stormyNight.enabled=true requires fog.enabled=false (Board::StageHasFog excludes Stormy Night)");
        return new StormyNightPlan { Enabled = true };
    }

    private static IReadOnlyList<GraveSitePlan> ResolveGraves(LevelDefinition definition)
    {
        if (definition.Graves is null || definition.Graves.Columns.Count == 0)
        {
            return Array.Empty<GraveSitePlan>();
        }

        var sites = new List<GraveSitePlan>(definition.Graves.Columns.Count);
        foreach (var column in definition.Graves.Columns)
        {
            if (column.Count <= 0)
            {
                continue;
            }

            sites.Add(new GraveSitePlan
            {
                Column = column.Column,
                Count = column.Count,
                CounterRandomRange = Math.Max(0, column.CounterRandomRange),
            });
        }

        return sites;
    }

    private static IReadOnlyList<PlannedCard> ResolveCards(
        LevelDefinition definition,
        GameData data,
        out CardSelectionMode selectionMode,
        out int chooserRequired,
        out IReadOnlyList<int> chooserPool)
    {
        var bank = definition.SeedBank ?? new LevelSeedBankDefinition();
        chooserRequired = 0;
        chooserPool = Array.Empty<int>();
        var capacity = Math.Clamp(bank.Capacity, 1, SimConstants.SeedBankCapacity);

        switch (bank.Mode)
        {
            case "conveyor":
                selectionMode = CardSelectionMode.Conveyor;
                return Array.Empty<PlannedCard>();
            case "chooser":
                selectionMode = CardSelectionMode.Chooser;
                chooserRequired = bank.Chooser?.Required ?? 0;
                if (bank.Chooser is { Pool.Count: > 0 } chooser)
                {
                    chooserPool = chooser.Pool.Select(id => ResolvePlant(id, data, definition.Id)).Select(plant => plant.SeedIndex).ToArray();
                }
                else
                {
                    chooserPool = data.Plants.OrderBy(plant => plant.SeedIndex).Select(plant => plant.SeedIndex).ToArray();
                }

                return Array.Empty<PlannedCard>();
            case "auto":
                selectionMode = CardSelectionMode.Auto;
                break;
            default:
                selectionMode = CardSelectionMode.Locked;
                break;
        }

        var cards = new List<PlannedCard>();
        foreach (var seedId in bank.Seeds)
        {
            if (cards.Count >= capacity)
            {
                break;
            }

            var plant = ResolvePlant(seedId, data, definition.Id);
            cards.Add(new PlannedCard
            {
                Slot = cards.Count,
                SeedIndex = plant.SeedIndex,
                SeedId = plant.Id,
            });
        }

        return cards;
    }

    private static LevelWaveSchedule ResolveWaves(LevelDefinition definition, GameData data)
    {
        var waves = definition.Waves ?? new LevelWavesDefinition();
        var count = Math.Max(1, waves.Count);
        var hugeWarning = waves.HugeWave?.WarningTicks ?? 750;
        var hugeTrigger = waves.HugeWave?.TriggerAtCountdown ?? 5;
        var hugeWarningTextKey = (waves.HugeWave?.WarningTextKey ?? string.Empty).Trim();
        var health = waves.HealthAdvance ?? new LevelHealthAdvanceDefinition();

        if (string.Equals(waves.Mode, "script", StringComparison.Ordinal))
        {
            if (waves.Script.Count != count)
            {
                throw new LevelInterpretationException(definition.Id,
                    $"waves.script has {waves.Script.Count} waves but waves.count is {count}");
            }

            var planned = new List<PlannedWave>(count);
            var flags = new bool[count];
            var huge = new bool[count];
            for (var i = 0; i < count; i++)
            {
                var wave = waves.Script[i];
                var zombieTypes = new List<int>(wave.Zombies.Count);
                foreach (var zombieId in wave.Zombies)
                {
                    zombieTypes.Add(ResolveZombie(zombieId, data, definition.Id).TypeIndex);
                }

                var isFlag = wave.Flag;
                var isHuge = wave.HugeWave ?? isFlag;
                flags[i] = isFlag;
                huge[i] = isHuge;
                planned.Add(new PlannedWave
                {
                    Index = i,
                    CountdownTicks = wave.Countdown,
                    IsFlag = isFlag,
                    IsHugeWave = isHuge,
                    ZombieTypeIndices = zombieTypes,
                });
            }

            return new LevelWaveSchedule
            {
                Mode = WaveMode.Script,
                WaveCount = count,
                FirstCountdownTicks = waves.FirstCountdown,
                FirstCountdownReplayTicks = definition.FirstCountdownReplay > 0
                    ? definition.FirstCountdownReplay
                    : waves.FirstCountdown,
                ScriptWaves = planned,
                Points = null,
                Flags = flags,
                HugeWaves = huge,
                HugeWaveWarningTicks = hugeWarning,
                HugeWaveTriggerCountdown = hugeTrigger,
                HugeWaveWarningTextKey = hugeWarningTextKey,
                HealthMinFraction = health.MinFraction,
                HealthMaxFraction = health.MaxFraction,
                HealthFloorCountdown = health.FloorCountdown,
                HealthMinElapsedTicks = health.MinElapsedTicks,
                SpawnStaggerTicks = Math.Max(0, waves.SpawnStaggerTicks),
            };
        }

        if (string.Equals(waves.Mode, "points", StringComparison.Ordinal))
        {
            var rules = waves.Points ?? new LevelPointRulesDefinition();
            var flags = new bool[count];
            var budgets = ResolveBudgets(definition, data, rules);
            if (budgets.Count > 0)
            {
                // Budgets are authoritative when present (they carry the per-wave isFlag trace).
                foreach (var budget in budgets)
                {
                    if (budget.Index >= 0 && budget.Index < count)
                    {
                        flags[budget.Index] = budget.IsFlag;
                    }
                }
            }
            else if (rules.FlagWaves.Count > 0)
            {
                foreach (var index in rules.FlagWaves)
                {
                    if (index >= 0 && index < count)
                    {
                        flags[index] = true;
                    }
                }
            }
            else if (rules.FlagWaveEvery > 0)
            {
                var perFlag = Math.Min(count, rules.FlagWaveEvery);
                for (var i = 0; i < count; i++)
                {
                    flags[i] = i % perFlag == perFlag - 1;
                }
            }

            var allowed = ResolveAllowedZombies(definition, data, rules);
            var introduced = ResolveIntroducedZombie(definition, data, rules);
            var flagZombie = string.IsNullOrEmpty(rules.FlagZombie)
                ? -1
                : ResolveZombie(rules.FlagZombie, data, definition.Id).TypeIndex;
            var flagPlain = rules.FlagPlainZombieCap > 0 && !string.IsNullOrEmpty(rules.FlagPlainZombie)
                ? ResolveZombie(rules.FlagPlainZombie, data, definition.Id).TypeIndex
                : -1;

            var pointsByWave = new Dictionary<int, int>();
            foreach (var pair in rules.PointsByWave)
            {
                if (int.TryParse(pair.Key, out var waveIndex) && waveIndex >= 0 && waveIndex < count)
                {
                    pointsByWave[waveIndex] = pair.Value;
                }
            }

            var resolved = new ResolvedPointRules
            {
                PointMultiplier = rules.PointMultiplier,
                Budgets = budgets,
                BasePoints = rules.BasePoints,
                PointsEveryWaves = Math.Max(1, rules.PointsEveryWaves),
                PointsStep = rules.PointsStep,
                PointsByWave = pointsByWave,
                MaxZombiesPerWave = Math.Clamp(rules.MaxZombiesPerWave, 1, SimConstants.MaxZombiesInWave),
                FlagWaveIndices = rules.FlagWaves.ToArray(),
                FlagWaveEvery = rules.FlagWaveEvery,
                FlagPointMultiplier = rules.FlagPointMultiplier,
                FlagPlainZombieCap = rules.FlagPlainZombieCap,
                FlagPlainZombieTypeIndex = flagPlain,
                FlagZombieTypeIndex = flagZombie,
                FinalWaveAddAllAllowed = rules.FinalWaveAddAllAllowed,
                AddIntroducedAtHalf = rules.Introduction?.AddAtHalf ?? false,
                AddIntroducedAtFinal = rules.Introduction?.AddAtFinal ?? false,
                IntroducedZombieTypeIndex = introduced,
                NormalCountdown = rules.Countdown?.Normal ?? 2500,
                CountdownRandomRange = rules.Countdown?.RandomRange ?? 600,
                AfterFlagCountdown = rules.Countdown?.AfterFlag ?? 4500,
                AllowedZombieTypeIndices = allowed,
            };

            var huge = new bool[count];
            for (var i = 0; i < count; i++)
            {
                huge[i] = flags[i];
            }

            return new LevelWaveSchedule
            {
                Mode = WaveMode.Points,
                WaveCount = count,
                FirstCountdownTicks = waves.FirstCountdown,
                FirstCountdownReplayTicks = definition.FirstCountdownReplay > 0
                    ? definition.FirstCountdownReplay
                    : waves.FirstCountdown,
                ScriptWaves = Array.Empty<PlannedWave>(),
                Points = resolved,
                Flags = flags,
                HugeWaves = huge,
                HugeWaveWarningTicks = hugeWarning,
                HugeWaveTriggerCountdown = hugeTrigger,
                HugeWaveWarningTextKey = hugeWarningTextKey,
                HealthMinFraction = health.MinFraction,
                HealthMaxFraction = health.MaxFraction,
                HealthFloorCountdown = health.FloorCountdown,
                HealthMinElapsedTicks = health.MinElapsedTicks,
                SpawnStaggerTicks = Math.Max(0, waves.SpawnStaggerTicks),
            };
        }

        throw new LevelInterpretationException(definition.Id,
            $"unknown waves.mode '{waves.Mode}'; known: {LevelVocab.Allowed(LevelVocab.WaveModes)}");
    }

    private static IReadOnlyList<PlannedWaveBudget> ResolveBudgets(
        LevelDefinition definition,
        GameData data,
        LevelPointRulesDefinition rules)
    {
        if (rules.Budgets.Count == 0)
        {
            return Array.Empty<PlannedWaveBudget>();
        }

        var budgets = new List<PlannedWaveBudget>(rules.Budgets.Count);
        foreach (var budget in rules.Budgets)
        {
            budgets.Add(new PlannedWaveBudget
            {
                Index = budget.Index,
                IsFlag = budget.IsFlag,
                BasePoints = budget.BasePoints,
                PlainNormals = budget.PlainNormals,
                PointsAfterFlag = budget.PointsAfterFlag,
                PointMultiplier = budget.PointMultiplier,
                PointsAfterMultiplier = budget.PointsAfterMultiplier,
                IntroZombieTypeIndex = string.IsNullOrEmpty(budget.IntroZombie)
                    ? -1
                    : ResolveZombie(budget.IntroZombie!, data, definition.Id).TypeIndex,
                ForcedZombieTypeIndices = budget.ForcedZombies
                    .Select(zombieId => ResolveZombie(zombieId, data, definition.Id).TypeIndex)
                    .ToArray(),
                MissingZombieTypeIndices = budget.MissingZombies
                    .Select(zombieId => ResolveZombie(zombieId, data, definition.Id).TypeIndex)
                    .ToArray(),
                PointsAfterMissing = budget.PointsAfterMissing,
                SpendBudget = budget.SpendBudget,
            });
        }

        return budgets;
    }

    private static LittleTroublePlan? ResolveLittleTrouble(LevelDefinition definition, string minigameMode)
    {
        if (minigameMode != "little_trouble" || definition.LittleTrouble is not { } cfg)
            return null;
        return new LittleTroublePlan
        {
            Enabled = cfg.Enabled,
            ZombieScale = cfg.ZombieScale,
            HealthDivisor = cfg.HealthDivisor,
            InterWaveCountdownTicks = cfg.InterWaveCountdownTicks,
            LootSkipDenominator = cfg.LootSkipDenominator,
            GroanPitchMin = cfg.GroanPitchMin,
            GroanPitchMax = cfg.GroanPitchMax,
        };
    }

    private static ScaryPotterPlan? ResolveScaryPotter(LevelDefinition definition, GameData data, string minigameMode)
    {
        if (minigameMode != "scary_potter" || definition.ScaryPotter is not { } cfg)
            return null;
        if (cfg.Stages is null || cfg.Stages.Count == 0)
            throw new LevelInterpretationException(definition.Id, "scaryPotter requires at least one stage");
        var stages = new List<ScaryPotterStagePlan>(cfg.Stages.Count);
        foreach (var stage in cfg.Stages)
        {
            var pots = new List<ScaryPotterPotGroupPlan>(stage.Pots.Count);
            foreach (var group in stage.Pots)
            {
                var kind = (group.Kind ?? string.Empty).Trim().ToLowerInvariant();
                if (kind == "seed")
                {
                    // R165: original SEED_LEFTPEATER is the arrow-facing-mirrored twin of the
                    // Repeater (Plant.cpp 102, 2793-2797, 5174): same art/data/attack except it
                    // shoots left. It is a vase-only seed outside the 49-entry plant baseline, so
                    // resolve its stats from REPEATER and keep the runtime content id for the flag.
                    var leftPeater = string.Equals(group.SeedId, "LEFTPEATER", StringComparison.OrdinalIgnoreCase);
                    var plant = ResolvePlant(leftPeater ? "REPEATER" : group.SeedId, data, definition.Id);
                    pots.Add(new ScaryPotterPotGroupPlan
                    {
                        IsSeed = true, SeedIndex = plant.SeedIndex,
                        SeedId = leftPeater ? "LEFTPEATER" : plant.Id, Count = group.Count,
                    });
                }
                else if (kind == "zombie")
                {
                    var zombie = ResolveZombie(group.ZombieId, data, definition.Id);
                    pots.Add(new ScaryPotterPotGroupPlan
                    {
                        IsSeed = false, ZombieTypeIndex = zombie.TypeIndex, ZombieId = zombie.Id, Count = group.Count,
                    });
                }
                else if (kind == "sun")
                {
                    // SCARYPOT_SUN (Challenge.cpp 3497-3500): mSunCount = Rand(3)+1 at populate time.
                    pots.Add(new ScaryPotterPotGroupPlan { IsSun = true, Count = group.Count });
                }
                else
                {
                    throw new LevelInterpretationException(definition.Id,
                        $"scaryPotter pot kind '{group.Kind}' is not seed/zombie/sun");
                }
            }
            stages.Add(new ScaryPotterStagePlan
            {
                DisabledColumns = stage.DisabledColumns.ToArray(),
                Pots = pots,
                LeafDisguises = stage.LeafDisguises,
            });
        }
        return new ScaryPotterPlan
        {
            Enabled = cfg.Enabled,
            HammerReanim = cfg.HammerReanim,
            HammerAnimation = cfg.HammerAnimation,
            HammerAnimRate = cfg.HammerAnimRate,
            InitialAdviceKey = cfg.InitialAdviceKey,
            DestroyAdviceKey = cfg.DestroyAdviceKey,
            Stages = stages,
            PuzzleMode = cfg.PuzzleMode,
            IntroDaveKey = Math.Max(0, cfg.IntroDaveKey),
            Endless = cfg.Endless is { Enabled: true } endless
                ? new ScaryPotterEndlessPlan
                {
                    Enabled = true,
                    AwardEveryStages = endless.AwardEveryStages,
                    ExtraGargantuarsEveryStages = endless.ExtraGargantuarsEveryStages,
                    MaxExtraGargantuars = endless.MaxExtraGargantuars,
                    DiminishingZombieId = endless.DiminishingZombieId,
                    GrowingZombieId = endless.GrowingZombieId,
                }
                : null,
        };
    }

    private static WhackAZombiePlan? ResolveWhackAZombie(LevelDefinition definition, GameData data, string minigameMode)
    {
        if (minigameMode != "whack_a_zombie" || definition.WhackAZombie is not { } cfg)
            return null;
        if (cfg.Hammer is null || cfg.AllowedZombies is null || cfg.DoubleChance is null ||
            cfg.TripleChance is null || cfg.PailChance is null || cfg.ConeChance is null ||
            cfg.SpawnCounterStart is null || cfg.SpawnCounterEnd is null || cfg.MaxSpeedCurve is null)
            throw new LevelInterpretationException(definition.Id, "whackAZombie contains a null section/list");
        return new WhackAZombiePlan
        {
            Enabled = cfg.Enabled,
            InitialGraves = cfg.InitialGraves,
            MinimumGraves = cfg.MinimumGraves,
            GraveRefillCountdown = cfg.GraveRefillCountdown,
            GraveColumnMin = cfg.GraveColumnMin,
            GraveColumnMax = cfg.GraveColumnMax,
            GraveRowMin = cfg.GraveRowMin,
            GraveRowMax = cfg.GraveRowMax,
            OccupiedCellWeight = cfg.OccupiedCellWeight,
            EmptyCellWeight = cfg.EmptyCellWeight,
            WaveCount = cfg.WaveCount,
            FirstWaveCountdown = cfg.FirstWaveCountdown,
            WaveIntervalTicks = cfg.WaveIntervalTicks,
            AllowedZombieTypeIndices = cfg.AllowedZombies
                .Select(id => ResolveZombie(id, data, definition.Id).TypeIndex).ToArray(),
            Hammer = new WhackHammerPlan
            {
                Radius = cfg.Hammer.Radius,
                CenterYOffset = cfg.Hammer.CenterYOffset,
                HelmetDamage = cfg.Hammer.HelmetDamage,
            },
            FinalWaveCount = cfg.FinalWaveCount,
            FinalWaveMaxSpeed = cfg.FinalWaveMaxSpeed,
            DoubleChance = cfg.DoubleChance.ToArray(),
            TripleChance = cfg.TripleChance.ToArray(),
            PailChance = cfg.PailChance.ToArray(),
            ConeChance = cfg.ConeChance.ToArray(),
            SpawnCounterStart = cfg.SpawnCounterStart.ToArray(),
            SpawnCounterEnd = cfg.SpawnCounterEnd.ToArray(),
            MaxSpeedCurve = cfg.MaxSpeedCurve.ToArray(),
        };
    }

    private static TutorialPlan? ResolveTutorial(LevelDefinition definition)
    {
        var tutorial = definition.Tutorial;
        if (tutorial is null)
        {
            return null;
        }

        var steps = new List<TutorialStepPlan>(tutorial.Steps.Count);
        foreach (var step in tutorial.Steps)
        {
            steps.Add(new TutorialStepPlan
            {
                State = step.State,
                Trigger = step.Trigger,
                Action = step.Action,
                Highlight = step.Highlight,
                AtTick = step.AtTick,
                AtWave = step.AtWave,
                Text = step.Text,
                SunCountdownTicks = step.OnEnter?.SunCountdownTicks,
                ZombieCountdownTicks = step.OnEnter?.ZombieCountdownTicks,
                ZombieCountdownStartTicks = step.OnEnter?.ZombieCountdownStartTicks,
            });
        }

        return new TutorialPlan
        {
            Enabled = tutorial.Enabled,
            RequiredPlants = tutorial.RequiredPlants,
            BlockSpawningStates = tutorial.BlockSpawningStates.ToArray(),
            Steps = steps,
        };
    }

    private static IReadOnlyList<int> ResolveAllowedZombies(
        LevelDefinition definition,
        GameData data,
        LevelPointRulesDefinition rules)
    {
        var result = new List<int>();
        if (string.Equals(rules.ZombiePool, "autoByStartingLevel", StringComparison.Ordinal) ||
            (definition.AllowedZombies.Count == 0 && string.Equals(rules.ZombiePool, "allowedZombies", StringComparison.Ordinal)))
        {
            foreach (var zombie in data.Zombies.OrderBy(zombie => zombie.TypeIndex))
            {
                if (zombie.PickWeight > 0 && zombie.StartingLevel <= definition.Index)
                {
                    result.Add(zombie.TypeIndex);
                }
            }

            return result;
        }

        foreach (var zombieId in definition.AllowedZombies)
        {
            var zombie = ResolveZombie(zombieId, data, definition.Id);
            if (zombie.PickWeight > 0)
            {
                result.Add(zombie.TypeIndex);
            }
        }

        return result;
    }

    /// <summary>
    /// Zombie::PickGraveRisingZombieType's candidate order NORMAL, CONE with pickWeight from
    /// zombie data (PAIL is only appended without gravestones and is unreachable here). Local
    /// 2-1..2-10 allowed matrices include NORMAL and CONE; startingLevel still gates the
    /// first-time-adventure weight rule. No level/actor id branch occurs in the runtime.
    /// </summary>
    private static IReadOnlyList<GraveRisingZombieCandidate> ResolveGraveRisingZombies(
        LevelDefinition definition, GameData data)
    {
        var result = new List<GraveRisingZombieCandidate>(2);
        foreach (var typeIndex in new[] { SimCombat.ZombieNormal, SimCombat.ZombieCone })
        {
            var zombie = data.Zombies.FirstOrDefault(item => item.TypeIndex == typeIndex);
            if (zombie is null || zombie.PickWeight <= 0 || zombie.StartingLevel > definition.Index)
                continue;
            result.Add(new GraveRisingZombieCandidate(zombie.TypeIndex, zombie.PickWeight));
        }
        return result;
    }

    /// <summary>r118: Zombie::PickGraveRisingZombieType for a pool stage (StageHasGraveStones
    /// false): array NORMAL, CONE, PAIL with each generic pickWeight; weight 0 when the type is
    /// not allowed (NORMAL exempt) or StartingLevel > level index. Order NORMAL, CONE, PAIL;
    /// PvzpPickFromWeightedArray walks this order with one Rand(totalWeight) draw.</summary>
    private static IReadOnlyList<GraveRisingZombieCandidate> ResolvePoolRisingZombies(
        LevelDefinition definition, GameData data)
    {
        var allowed = new HashSet<string>(definition.AllowedZombies, StringComparer.OrdinalIgnoreCase);
        var result = new List<GraveRisingZombieCandidate>(3);
        foreach (var typeIndex in new[] { SimCombat.ZombieNormal, SimCombat.ZombieCone, SimCombat.ZombieBucket })
        {
            var zombie = data.Zombies.FirstOrDefault(item => item.TypeIndex == typeIndex);
            if (zombie is null || zombie.PickWeight <= 0 || zombie.StartingLevel > definition.Index)
                continue;
            if (typeIndex != SimCombat.ZombieNormal && !allowed.Contains(zombie.Id))
                continue;
            result.Add(new GraveRisingZombieCandidate(zombie.TypeIndex, zombie.PickWeight));
        }
        return result;
    }

    private static int ResolveIntroducedZombie(
        LevelDefinition definition,
        GameData data,
        LevelPointRulesDefinition rules)
    {
        var introduction = rules.Introduction;
        if (introduction is null || (!introduction.AddAtHalf && !introduction.AddAtFinal))
        {
            return -1;
        }

        if (!string.IsNullOrEmpty(introduction.Zombie))
        {
            return ResolveZombie(introduction.Zombie, data, definition.Id).TypeIndex;
        }

        // Auto-detect the "new zombie" of this level: the first drawable type whose
        // startingLevel equals the level index. The basic ZOMBIE never introduces itself
        // (this is what makes 1-1/1-2 have no introduction) - no level-id branch needed.
        foreach (var zombie in data.Zombies.OrderBy(zombie => zombie.TypeIndex))
        {
            if (zombie.PickWeight > 0 &&
                zombie.StartingLevel == definition.Index &&
                zombie.TypeIndex != SimCombat.ZombieNormal)
            {
                return zombie.TypeIndex;
            }
        }

        return -1;
    }

    private static PlantDef ResolvePlant(string seedId, GameData data, string levelId)
    {
        try
        {
            return data.GetPlant(seedId);
        }
        catch (KeyNotFoundException)
        {
            throw new LevelInterpretationException(levelId, $"unknown seed id '{seedId}'");
        }
    }

    private static ZombieDef ResolveZombie(string zombieId, GameData data, string levelId)
    {
        try
        {
            return data.GetZombie(zombieId);
        }
        catch (KeyNotFoundException)
        {
            throw new LevelInterpretationException(levelId, $"unknown zombie id '{zombieId}'");
        }
    }
}
