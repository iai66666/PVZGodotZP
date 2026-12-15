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
    public int Rows { get; init; }
    public IReadOnlyList<int> PlayableRows { get; init; } = Array.Empty<int>();

    /// <summary>Gravestone sites to spawn at board init (empty = none).</summary>
    public IReadOnlyList<GraveSitePlan> Graves { get; init; } = Array.Empty<GraveSitePlan>();

    public int StartingSun { get; init; }
    public CardSelectionMode CardSelection { get; init; }
    public IReadOnlyList<PlannedCard> Cards { get; init; } = Array.Empty<PlannedCard>();

    /// <summary>规则变体（仅驱动 LevelRuntime 构造；不改变 adventure 存档/奖励语义）。</summary>
    public bool IsMinigame { get; init; }
    public string MinigameMode { get; init; } = string.Empty;
    public string ConveyorMode { get; init; } = string.Empty;
    public int ChooserRequired { get; init; }
    public IReadOnlyList<int> ChooserPoolSeedIndices { get; init; } = Array.Empty<int>();
    public LevelWaveSchedule Waves { get; init; } = new();

    /// <summary>教学状态机（1-1）；null 表示没有教学脚本。</summary>
    public TutorialPlan? Tutorial { get; init; }

    public bool IsSingleLane => PlayableRows.Count == 1;

    /// <summary>推荐的高亮行（单行教学关用于提示/草皮定位）。</summary>
    public int PrimaryRow => PlayableRows.Count > 0 ? PlayableRows[0] : 0;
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
            StartingSun = definition.StartingSun,
            CardSelection = selectionMode,
            Cards = cards,
            IsMinigame = definition.IsMinigame,
            MinigameMode = minigameMode,
            ConveyorMode = conveyorMode,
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
