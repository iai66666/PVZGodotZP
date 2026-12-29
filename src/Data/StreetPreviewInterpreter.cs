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

    /// <summary>原版 PlaceStreetZombies 的预览容量（默认 10；数据 capacity 可给 18 等）。</summary>
    public int Capacity { get; init; }

    /// <summary>实际生成的预览数量；显式 Count 优先，否则等于 DerivedCount。</summary>
    public int Count { get; init; }

    /// <summary>按原版比例公式算出的数量（无显式 override 时的基准；池景 Zamboni 固定为大型一次）。</summary>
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

    /// <summary>多类型街景（streetZombies.types）的逐类型派生结果；单类型兼容路径也会有一项。</summary>
    public IReadOnlyList<StreetPreviewEntry> Entries { get; init; } = Array.Empty<StreetPreviewEntry>();

    /// <summary>按原版类型顺序展开后的每个预览槽 ActorId（长度 == Count）。</summary>
    public IReadOnlyList<string> ActorIds { get; init; } = Array.Empty<string>();

    /// <summary>v1.0.21: parallel to ActorIds; true for the pool-stage forced DUCKY_TUBE preview
    /// slot (CutScene::PlaceAZombie 131-139 may substitute a plant-head actor that must
    /// activate its pool water appearance for this slot only).</summary>
    public IReadOnlyList<bool> DuckyPreviewFlags { get; init; } = Array.Empty<bool>();
}

/// <summary>街景预览中某一僵尸类型的派生数量（原版 floor(c*10/total)，夹在 1..c）。</summary>
public sealed class StreetPreviewEntry
{
    public string ActorId { get; init; } = string.Empty;
    public int TypeIndex { get; init; } = -1;
    public int Count { get; init; }
    public int DerivedCount { get; init; }
    public int CandidateCount { get; init; }
    /// <summary>v1.0.21: this entry is the StageHasPool forced DUCKY_TUBE preview.</summary>
    public bool ForcedDuckyPreview { get; init; }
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
    /// <summary>5x5 原版街景网格最多 24 个可用落点，因而预览容量上限为 24。</summary>
    public const int MaxPreviewCapacity = 24;

    public static StreetPreviewPlan Interpret(
        LevelStreetZombiesDefinition street,
        LevelWaveSchedule waves,
        GameData data,
        uint seed = 0,
        IReadOnlyList<IReadOnlyList<int>>? composedWavePlan = null,
        bool poolStage = false,
        bool isStormyNight = false,
        bool bungeeBlitz = false,
        IReadOnlyList<int>? lastStandAllowedTypes = null)
    {
        ArgumentNullException.ThrowIfNull(street);
        ArgumentNullException.ThrowIfNull(waves);
        ArgumentNullException.ThrowIfNull(data);

        var capacity = street.Capacity;
        if (capacity is < 1 or > MaxPreviewCapacity)
        {
            throw new InvalidOperationException(
                $"streetZombies.capacity {capacity} outside 1..{MaxPreviewCapacity}");
        }

        if (street.Types is { Count: > 0 })
        {
            if (street.Count is not null)
                throw new InvalidOperationException(
                    "streetZombies.count override is only supported for the single-type streetZombies path; " +
                    "remove count or types");

            // Original CutScene::PlaceStreetZombies counts every non-flag candidate type from
            // the composed wave list, then per type places clamp(floor(c*10/total), 1, c)
            // preview zombies in ascending ZombieType order. Resolve explicit names but keep
            // that ordering and the single shared total (all candidate types).
            var resolvedTypes = new List<ZombieDef>();
            var seenTypes = new HashSet<int>();
            foreach (var identifier in street.Types)
            {
                var streetZombie = ResolveStreetZombie(identifier, data);
                if (seenTypes.Add(streetZombie.TypeIndex))
                    resolvedTypes.Add(streetZombie);
            }
            resolvedTypes.Sort((left, right) => left.TypeIndex.CompareTo(right.TypeIndex));

            var composedCandidates = CollectPreviewableCandidates(waves, data, seed, composedWavePlan, poolStage, isStormyNight);
            var countsByType = new Dictionary<int, int>();
            foreach (var candidateType in composedCandidates)
                countsByType[candidateType] = countsByType.GetValueOrDefault(candidateType) + 1;
            var totalCandidates = composedCandidates.Count;
            // R52 CutScene.cpp 535-540: every occurrence still increments aTotalZombieCount, but
            // ZOMBIE_BUNGEE (and BOBSLED) candidate counter is overwritten to 1 while scanning.
            // This cap is what feeds the preview-count clamp; keep raw totalCandidates intact.
            foreach (var candidateKey in countsByType.Keys.ToArray())
                if (StreetPreviewRules.IsBungeePreview(candidateKey))
                    countsByType[candidateKey] = 1;
            // CutScene::PlaceStreetZombies 536-546 (1051): LAST_STAND bumps every allowed
            // non-YETI type to at least one preview candidate. aTotalZombieCount is NOT
            // increased, so the small-pass clamp below still uses the raw composed total.
            // The original loop scans every allowed zombie type, not data.types; add the
            // missing allowed types so they take part in the ascending small pass.
            if (lastStandAllowedTypes is { Count: > 0 })
            {
                foreach (var allowedType in lastStandAllowedTypes)
                {
                    if (allowedType == StreetPreviewRules.LegacyZombieYeti)
                        continue;
                    countsByType[allowedType] = Math.Max(countsByType.GetValueOrDefault(allowedType), 1);
                    if (resolvedTypes.All(entry => entry.TypeIndex != allowedType))
                        resolvedTypes.Add(data.GetZombie(allowedType));
                }
                resolvedTypes.Sort((left, right) => left.TypeIndex.CompareTo(right.TypeIndex));
            }
            // r129: original PlaceStreetZombies first runs the large pass (one Zamboni if its
            // type is present, never its floor(c*capacity/total) share), then the small pass
            // in ascending ZombieType order. BOBSLED is skipped
            // from candidate totals/counts on the pool path (adventure rule; see rules).
            // StageHasPool (555-558) overwrites the DUCKY_TUBE counter to 1 after the total is
            // fixed: even if data.types does not name it, the original small pass still visits
            // ZOMBIE_DUCKY_TUBE at its ZombieType index (10) and places it once. Add that entry
            // here without touching composedCandidates / totalCandidates / countsByType.
            var entryTypes = new List<ZombieDef>(resolvedTypes);
            if (poolStage && resolvedTypes.All(entry => entry.TypeIndex != StreetPreviewRules.LegacyZombieDuckyTube))
            {
                entryTypes.Add(data.GetZombie(StreetPreviewRules.LegacyZombieDuckyTube));
                entryTypes.Sort((left, right) => left.TypeIndex.CompareTo(right.TypeIndex));
            }
            var largeEntries = new List<StreetPreviewEntry>();
            var smallEntries = new List<StreetPreviewEntry>(entryTypes.Count);
            foreach (var entryZombie in entryTypes)
            {
                var entryCandidateCount = countsByType.GetValueOrDefault(entryZombie.TypeIndex);
                int entryCount;
                if (StreetPreviewRules.IsLargeStreetPreviewZombie(entryZombie.TypeIndex))
                {
                    entryCount = entryCandidateCount > 0 ? 1 : 0;
                }
                else if (poolStage && StreetPreviewRules.IsStageHasPoolForcedPreview(entryZombie.TypeIndex))
                {
                    // CutScene.cpp 555-558 sets the counter to 1; the small pass 579-591 then
                    // clamps 1*capacity/aTotalZombieCount to [1,1] = 1. CandidateCount stays
                    // whatever the wave list really contributed (0 for the pool/fog data).
                    entryCount = 1;
                }
                else
                {
                    entryCount = entryCandidateCount == 0
                        ? 0
                        : Math.Min(entryCandidateCount, Math.Max(1, entryCandidateCount * capacity / totalCandidates));
                }
                var forcedDucky = poolStage && StreetPreviewRules.IsStageHasPoolForcedPreview(entryZombie.TypeIndex);
                var entry = new StreetPreviewEntry
                {
                    // ZomBotany 2 (CutScene::PlaceAZombie 131-139): the forced pool-stage
                    // DUCKY_TUBE preview is ZOMBIE_PEA_HEAD wearing the ducky tube.
                    ActorId = forcedDucky && !string.IsNullOrWhiteSpace(street.DuckyPreviewActorId)
                        ? street.DuckyPreviewActorId : EffectiveActorId(entryZombie),
                    TypeIndex = entryZombie.TypeIndex,
                    Count = entryCount,
                    DerivedCount = entryCount,
                    CandidateCount = entryCandidateCount,
                    ForcedDuckyPreview = forcedDucky,
                };
                if (StreetPreviewRules.IsLargeStreetPreviewZombie(entryZombie.TypeIndex))
                    largeEntries.Add(entry);
                else
                    smallEntries.Add(entry);
            }
            var entries = largeEntries.Concat(smallEntries).ToList();
            // W5 M5 CutScene.cpp 323-327: after every placed BUNGEE preview, Bungee Blitz
            // additionally places BUNGEE at columns1 and2 on that same preview row. The
            // plan's slot stream is expanded by two extra entries per BUNGEE preview.
            var previewActorIdsList = new List<string>();
            var previewDuckyFlags = new List<bool>();
            foreach (var entry in entries)
            {
                for (var i = 0; i < entry.Count; i++)
                {
                    previewActorIdsList.Add(entry.ActorId);
                    previewDuckyFlags.Add(entry.ForcedDuckyPreview);
                }
                if (bungeeBlitz && StreetPreviewRules.IsBungeePreview(entry.TypeIndex))
                {
                    previewActorIdsList.Add(entry.ActorId);
                    previewActorIdsList.Add(entry.ActorId);
                    previewDuckyFlags.Add(false);
                    previewDuckyFlags.Add(false);
                }
            }
            var previewActorIds = previewActorIdsList.ToArray();
            return new StreetPreviewPlan
            {
                ActorId = entries.Count > 0 ? entries[0].ActorId : string.Empty,
                TypeIndex = entries.Count > 0 ? entries[0].TypeIndex : -1,
                Capacity = capacity,
                Count = previewActorIds.Length,
                DerivedCount = previewActorIds.Length,
                IsDataOverride = false,
                CandidateCount = entries.Sum(entry => entry.CandidateCount),
                TotalCandidateCount = totalCandidates,
                CandidateTypeIndices = composedCandidates.ToArray(),
                CandidateCounts = countsByType,
                Entries = entries,
                ActorIds = previewActorIds,
                DuckyPreviewFlags = previewDuckyFlags.ToArray(),
            };
        }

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
                Capacity = capacity,
                Count = overrideCount,
                DerivedCount = 0,
                IsDataOverride = true,
                Entries = new[]
                {
                    new StreetPreviewEntry
                    {
                        ActorId = EffectiveActorId(zombie), TypeIndex = zombie.TypeIndex,
                        Count = overrideCount, DerivedCount = 0,
                    },
                },
                ActorIds = Enumerable.Repeat(EffectiveActorId(zombie), overrideCount).ToArray(),
            };
        }

        var candidates = CollectPreviewableCandidates(waves, data, seed, composedWavePlan, poolStage, isStormyNight);
        var counts = new Dictionary<int, int>();
        foreach (var typeIndex in candidates)
            counts[typeIndex] = counts.GetValueOrDefault(typeIndex) + 1;
        var candidateCount = counts.GetValueOrDefault(zombie.TypeIndex);
        var total = candidates.Count;
        var derivedCount = poolStage && StreetPreviewRules.IsStageHasPoolForcedPreview(zombie.TypeIndex)
            ? 1
            : candidateCount == 0
                ? 0
                : Math.Min(candidateCount, Math.Max(1, candidateCount * capacity / total));
        var derivedEntries = new List<StreetPreviewEntry>
        {
            new()
            {
                ActorId = EffectiveActorId(zombie), TypeIndex = zombie.TypeIndex,
                Count = derivedCount, DerivedCount = derivedCount, CandidateCount = candidateCount,
            },
        };
        if (poolStage && zombie.TypeIndex != StreetPreviewRules.LegacyZombieDuckyTube)
        {
            // Same StageHasPool forced entry as the multi-type path; the original loop does
            // not depend on streetZombies.types, so the single-type legacy shape gets it too.
            derivedEntries.Add(new StreetPreviewEntry
            {
                ActorId = !string.IsNullOrWhiteSpace(street.DuckyPreviewActorId)
                    ? street.DuckyPreviewActorId
                    : EffectiveActorId(data.GetZombie(StreetPreviewRules.LegacyZombieDuckyTube)),
                TypeIndex = StreetPreviewRules.LegacyZombieDuckyTube,
                Count = 1, DerivedCount = 1,
                CandidateCount = counts.GetValueOrDefault(StreetPreviewRules.LegacyZombieDuckyTube),
                ForcedDuckyPreview = true,
            });
            derivedEntries.Sort((left, right) =>
            {
                var leftPass = StreetPreviewRules.IsLargeStreetPreviewZombie(left.TypeIndex) ? 0 : 1;
                var rightPass = StreetPreviewRules.IsLargeStreetPreviewZombie(right.TypeIndex) ? 0 : 1;
                return leftPass != rightPass ? leftPass.CompareTo(rightPass) : left.TypeIndex.CompareTo(right.TypeIndex);
            });
        }
        var singlePreviewActorIds = derivedEntries.SelectMany(entry => Enumerable.Repeat(entry.ActorId, entry.Count)).ToArray();

        return new StreetPreviewPlan
        {
            ActorId = EffectiveActorId(zombie),
            TypeIndex = zombie.TypeIndex,
            Capacity = capacity,
            Count = singlePreviewActorIds.Length,
            DerivedCount = singlePreviewActorIds.Length,
            IsDataOverride = false,
            CandidateCount = derivedEntries.Sum(entry => entry.CandidateCount),
            TotalCandidateCount = total,
            CandidateTypeIndices = candidates.ToArray(),
            CandidateCounts = counts,
            Entries = derivedEntries,
            ActorIds = singlePreviewActorIds,
            DuckyPreviewFlags = derivedEntries.SelectMany(entry => Enumerable.Repeat(entry.ForcedDuckyPreview, entry.Count)).ToArray(),
        };
    }

    private static List<int> CollectPreviewableCandidates(LevelWaveSchedule waves, GameData data, uint seed,
        IReadOnlyList<IReadOnlyList<int>>? composedWavePlan, bool poolStage, bool isStormyNight)
    {
        var candidates = new List<int>();
        if (waves.Mode == WaveMode.Script)
        {
            if (composedWavePlan != null)
            {
                foreach (var wave in composedWavePlan)
                    foreach (var typeIndex in wave)
                        AddCandidate(typeIndex, waves, data, candidates, fromPoints: false, poolStage, isStormyNight);
                return candidates;
            }

            foreach (var wave in waves.ScriptWaves)
            {
                foreach (var typeIndex in wave.ZombieTypeIndices)
                    AddCandidate(typeIndex, waves, data, candidates, fromPoints: false, poolStage, isStormyNight);
            }
            return candidates;
        }

        if (waves.Mode == WaveMode.Points)
        {
            // Runtime passes the real PickZombieWaves schedule (already composed on the shared
            // board RNG after grave draws). PlaceStreetZombies counts candidates from that
            // actual wave table; only callers without a schedule fall back to replaying the
            // composer from `seed` on a private stream.
            if (composedWavePlan != null)
            {
                foreach (var wave in composedWavePlan)
                    foreach (var typeIndex in wave)
                        AddCandidate(typeIndex, waves, data, candidates, fromPoints: true, poolStage, isStormyNight);
                return candidates;
            }

            // Use a private deterministic stream for candidate composition. The runtime's
            // gameplay RNG is untouched, and 1-1/1-2 (only ZOMBIE is affordable) derive
            // exactly the 5 and 11 normal candidates seen in their composed battle waves.
            var previewRng = new Mt19937(seed);
            for (var waveIndex = 0; waveIndex < waves.WaveCount; waveIndex++)
            {
                var composed = WaveBudgetComposer.ComposeWave(waves, data, previewRng, waveIndex);
                foreach (var typeIndex in composed)
                    AddCandidate(typeIndex, waves, data, candidates, fromPoints: true, poolStage, isStormyNight);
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
        bool fromPoints,
        bool poolStage,
        bool isStormyNight)
    {
        _ = data.GetZombie(typeIndex);
        // CutScene::PlaceStreetZombies skips ZOMBIE_FLAG entirely. Points rules may name
        // another flag-wave zombie; it is equally excluded from both c and total.
        if (typeIndex == SimCombat.ZombieFlag ||
            (fromPoints && waves.Points is { } rules && typeIndex == rules.FlagZombieTypeIndex))
        {
            return;
        }
        // CutScene::PlaceStreetZombies 524-527: YETI is counted only on a Stormy Night stage
        // (the Stormy replay wave table is its only source); all other stages skip it.
        if (!isStormyNight && typeIndex == StreetPreviewRules.LegacyZombieYeti)
            return;
        // r129: original PlaceStreetZombies skips BOBSLED before incrementing either the
        // per-type candidate count or the shared total on the adventure pool path.
        if (poolStage && StreetPreviewRules.IsSkippedPoolCandidate(typeIndex))
            return;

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
