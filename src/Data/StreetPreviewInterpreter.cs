using PVZGodotZP.Core;
using PVZGodotZP.Simulation;

namespace PVZGodotZP.Data;

/// <summary>街道预览解释结果：由波表候选数推导，或由数据显式 override。</summary>
public sealed class StreetPreviewPlan
{
    /// <summary>最终预览 Actor 的稳定 ActorId（如 Z_01）。</summary>
    public string ActorId { get; init; } = string.Empty;

    /// <summary>最终预览 Actor 对应的僵尸类型索引。</summary>
    public int TypeIndex { get; init; } = -1;

    /// <summary>原版 PlaceStreetZombies 的预览容量（10）。</summary>
    public int Capacity { get; init; }

    /// <summary>实际生成的预览数量；显式 Count 优先，否则等于 DerivedCount。</summary>
    public int Count { get; init; }

    /// <summary>按原版比例公式算出的数量（无显式 override 时的基准）。</summary>
    public int DerivedCount { get; init; }

    /// <summary>数据里显式给出了 intro.streetZombies.count。</summary>
    public bool IsDataOverride { get; init; }

    /// <summary>所选预览类型在波表里的候选数（已剔除旗手）。</summary>
    public int CandidateCount { get; init; }

    /// <summary>全部可预览类型候选总数（已剔除旗手）。</summary>
    public int TotalCandidateCount { get; init; }

    /// <summary>按波次顺序展开的可预览候选类型索引（不含旗手）。</summary>
    public IReadOnlyList<int> CandidateTypeIndices { get; init; } = Array.Empty<int>();

    /// <summary>各类型候选数量（不含旗手）。</summary>
    public IReadOnlyDictionary<int, int> CandidateCounts { get; init; } = new Dictionary<int, int>();
}

/// <summary>
/// 街景预览解释器（原版 CutScene::PlaceStreetZombies）：
/// 从实际波表展开候选僵尸，跳过旗手，对每种类型按 capacity=10 计算比例：
/// count = min(c, max(1, floor(c * 10 / total)))。
/// 1-1/1-2 等单类型波表的数量完全来自预算表，不按关卡 id 分支。
/// 点数模式使用独立的预览 RNG 流重放生产侧的 WaveBudgetComposer；绝不消耗战斗 RNG。
/// 显式 count 是数据 override（0..10），给出时不依赖波表。
/// </summary>
public static class StreetPreviewInterpreter
{
    public const int PreviewCapacity = 10;

    public static StreetPreviewPlan Interpret(
        LevelStreetZombiesDefinition street,
        LevelWaveSchedule waves,
        GameData data,
        uint seed = 0)
    {
        ArgumentNullException.ThrowIfNull(street);
        ArgumentNullException.ThrowIfNull(waves);
        ArgumentNullException.ThrowIfNull(data);

        var zombie = ResolveStreetZombie(street.Type, data);
        if (street.Count is { } overrideCount)
        {
            if (overrideCount is < 0 or > PreviewCapacity)
            {
                throw new InvalidOperationException(
                    $"streetZombies.count {overrideCount} outside 0..{PreviewCapacity}");
            }

            return new StreetPreviewPlan
            {
                ActorId = EffectiveActorId(zombie),
                TypeIndex = zombie.TypeIndex,
                Capacity = PreviewCapacity,
                Count = overrideCount,
                DerivedCount = 0,
                IsDataOverride = true,
            };
        }

        var candidates = CollectPreviewableCandidates(waves, data, seed);
        var counts = new Dictionary<int, int>();
        foreach (var typeIndex in candidates)
            counts[typeIndex] = counts.GetValueOrDefault(typeIndex) + 1;
        var candidateCount = counts.GetValueOrDefault(zombie.TypeIndex);
        var total = candidates.Count;
        var derivedCount = candidateCount == 0
            ? 0
            : Math.Min(candidateCount, Math.Max(1, candidateCount * PreviewCapacity / total));

        return new StreetPreviewPlan
        {
            ActorId = EffectiveActorId(zombie),
            TypeIndex = zombie.TypeIndex,
            Capacity = PreviewCapacity,
            Count = derivedCount,
            DerivedCount = derivedCount,
            IsDataOverride = false,
            CandidateCount = candidateCount,
            TotalCandidateCount = total,
            CandidateTypeIndices = candidates.ToArray(),
            CandidateCounts = counts,
        };
    }

    private static List<int> CollectPreviewableCandidates(LevelWaveSchedule waves, GameData data, uint seed)
    {
        var candidates = new List<int>();
        if (waves.Mode == WaveMode.Script)
        {
            foreach (var wave in waves.ScriptWaves)
            {
                foreach (var typeIndex in wave.ZombieTypeIndices)
                    AddCandidate(typeIndex, waves, data, candidates, fromPoints: false);
            }
            return candidates;
        }

        if (waves.Mode == WaveMode.Points)
        {
            // Use a private deterministic stream for candidate composition. The runtime's
            // gameplay RNG is untouched, and 1-1/1-2 (only ZOMBIE is affordable) derive
            // exactly the 5 and 11 normal candidates seen in their composed battle waves.
            var previewRng = new Mt19937(seed);
            for (var waveIndex = 0; waveIndex < waves.WaveCount; waveIndex++)
            {
                var composed = WaveBudgetComposer.ComposeWave(waves, data, previewRng, waveIndex);
                foreach (var typeIndex in composed)
                    AddCandidate(typeIndex, waves, data, candidates, fromPoints: true);
            }
            return candidates;
        }

        throw new InvalidOperationException($"unknown wave mode '{waves.Mode}'");
    }

    private static void AddCandidate(
        int typeIndex,
        LevelWaveSchedule waves,
        GameData data,
        List<int> candidates,
        bool fromPoints)
    {
        _ = data.GetZombie(typeIndex);
        // CutScene::PlaceStreetZombies skips ZOMBIE_FLAG entirely. Points rules may name
        // another flag-wave zombie; it is equally excluded from both c and total.
        if (typeIndex == SimCombat.ZombieFlag ||
            (fromPoints && waves.Points is { } rules && typeIndex == rules.FlagZombieTypeIndex))
        {
            return;
        }

        candidates.Add(typeIndex);
    }

    private static ZombieDef ResolveStreetZombie(string identifier, GameData data)
    {
        if (!string.IsNullOrWhiteSpace(identifier))
        {
            foreach (var zombie in data.Zombies)
            {
                if (string.Equals(zombie.ActorId, identifier.Trim(), StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(zombie.Id, identifier.Trim(), StringComparison.OrdinalIgnoreCase))
                {
                    return zombie;
                }
            }
        }

        throw new InvalidOperationException(
            $"streetZombies.type '{identifier}' does not match any zombie ActorId/id");
    }

    private static string EffectiveActorId(ZombieDef zombie) =>
        string.IsNullOrWhiteSpace(zombie.ActorId) ? zombie.Id : zombie.ActorId;
}
