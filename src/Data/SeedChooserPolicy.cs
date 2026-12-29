using PVZGodotZP.Core;

namespace PVZGodotZP.Data;

/// <summary>可切换的选卡策略。</summary>
public enum SeedChooserPolicyKind
{
    /// <summary>产品默认：按当前可用植物数 vs 有效槽上限决定是否选卡。</summary>
    UnlockCount,

    /// <summary>零售 1.0.0.1051 原版：首轮冒险 Board.mLevel<=7 自动填卡，其余情况进入选卡。</summary>
    FirstTime,
}

/// <summary>
/// 选卡策略读取的存档快照。UserProfile 在表现层；这里是纯数据，供 Core 测试与 Godot 运行时共用。
/// </summary>
public sealed class SeedChooserProfile
{
    /// <summary>UserProfile.Unlocks：已解锁的奖励植物/模式 id（可含非植物 token、重复项）。</summary>
    public IReadOnlyList<string> Unlocks { get; init; } = Array.Empty<string>();

    /// <summary>UserProfile.AdventureFinished：原版 mFinishedAdventure>0（通关过冒险，不是“重玩过这一关”）。</summary>
    public bool AdventureFinished { get; init; }

    /// <summary>UserProfile.Purchases：已购卡槽升级档数（原版 mPurchases[STORE_ITEM_PACKET_UPGRADE]，正常 0..4）。</summary>
    public int Purchases { get; init; }

    /// <summary>UserProfile.Level：原版 PlayerInfo.mLevel（下一关序号/取得奖励的进度），用于 first-time 模式的 GetSeedsAvailable。</summary>
    public int Level { get; init; } = 1;

    /// <summary>r66/r67 UserProfile.Coins：钱包（内部金币单位，0..99999；$750 =&gt; 75）。Dave 推销条件读取。</summary>
    public int Coins { get; init; }

    /// <summary>r66/r67 UserProfile.DidntPurchasePacketUpgrade：累计拒绝推销次数（&lt; 2 才继续推销）。</summary>
    public int DidntPurchasePacketUpgrade { get; init; }
}

/// <summary>一次策略判定的完整结果，供 LevelRuntime 与 UI 共用。</summary>
public sealed class SeedChooserDecision
{
    public SeedChooserPolicyKind Policy { get; init; }
    public string PolicyName => SeedChooserPolicy.NameOf(Policy);
    public bool ShowChooser { get; init; }

    /// <summary>候选卡池（初始植物 + 存档 Unlocks 中有效的植物，按 seedIndex 排序，可受 chooser.pool 限制）。</summary>
    public IReadOnlyList<string> Pool { get; init; } = Array.Empty<string>();

    /// <summary>不选卡时自动装入卡槽的全部植物；选卡时为空。</summary>
    public IReadOnlyList<string> AutoSeeds { get; init; } = Array.Empty<string>();

    public int Required { get; init; }
    public int AvailableCount { get; init; }
    public int EffectiveCapacity { get; init; }
    public int BaseCapacity { get; init; }
    public int Purchases { get; init; }

    /// <summary>原版 GetSeedsAvailable 的快照值（first-time 模式的 mNumPackets 使用它；默认策略仅用于日志）。</summary>
    public int RetailSeedsAvailable { get; init; }

    public string Reason { get; init; } = string.Empty;
}

/// <summary>
/// 通用选卡策略（纯 C#，Core 可测）。
///
/// 默认 unlock-count（用户指定）：
///   available = {PEASHOOTER} ∪ Unlocks 中有效的植物 id，去重并按 seedIndex 排序；
///   effectiveCap = min(seedBank.capacity, 6 + Purchases)（容量最多 10）；
///   available > effectiveCap → SeedChooser，required=effectiveCap，pool=available；
///   available <= effectiveCap → 自动带入全部 available，跳过 SeedChooser。
///
/// first-time（零售原版 1.0.0.1051，source-r22 0x40bd30/0x41bee0/0x453ac0）：
///   普通冒险且首轮未通关（AdventureFinished=false）且 Board.mLevel(=关卡 Index)<=7 → 不选卡，
///   自动带入前 mNumPackets=min(6+Purchases, GetSeedsAvailable(profile.Level)) 张；
///   否则进入 SeedChooser，目标张数同样为 mNumPackets（按可用池/容量截断）。
/// 两种模式共用 LevelScene/SeedChooser 的同一套界面与选择逻辑；这里只决定“何时选、选几张、池是什么”。
/// </summary>
public static class SeedChooserPolicy
{
    public const string UnlockCountName = "unlock-count";
    public const string FirstTimeName = "first-time";
    public const string DefaultPolicyName = UnlockCountName;

    /// <summary>固定起始植物（原版 SeedType 0 / Peashooter）；不依赖 Unlocks 里是否重复写出。</summary>
    public const string StarterSeedId = "PEASHOOTER";

    /// <summary>原版基础卡槽数：6。</summary>
    public const int BaseSlots = 6;

    /// <summary>商店 PACKET_UPGRADE 正常最多 4 档（6..10）；读取存档时只按 6+Purchases 与数据上限夹取。</summary>
    public const int MaxPurchasedSlots = 4;

    /// <summary>原版 0x40bd30：首轮冒险 mLevel<=7 不选卡；>7 才选卡。</summary>
    public const int FirstTimeAutoMaxLevel = 7;

    /// <summary>环境变量：全局切换默认策略（unlock-count / first-time）。数据 chooser.policy 与 CLI --chooser-policy 优先级更高。</summary>
    public const string PolicyEnvironmentVariable = "PVZ_CHOOSER_POLICY";

    public static readonly string[] PolicyNames = { UnlockCountName, FirstTimeName };

    public static bool TryParsePolicy(string? value, out SeedChooserPolicyKind kind)
    {
        switch ((value ?? string.Empty).Trim().ToLowerInvariant())
        {
            case UnlockCountName:
                kind = SeedChooserPolicyKind.UnlockCount;
                return true;
            case FirstTimeName:
                kind = SeedChooserPolicyKind.FirstTime;
                return true;
            default:
                kind = SeedChooserPolicyKind.UnlockCount;
                return false;
        }
    }

    public static string NameOf(SeedChooserPolicyKind kind) =>
        kind == SeedChooserPolicyKind.FirstTime ? FirstTimeName : UnlockCountName;

    /// <summary>
    /// 解析生效策略：显式 CLI 覆盖 > 关卡数据 chooser.policy > 全局环境变量 > 内建默认 unlock-count。
    /// 空值/未知值视为未设置，未知值不会改写内建默认。
    /// </summary>
    public static SeedChooserPolicyKind ResolvePolicy(string? levelPolicy, string? cliOverride = null, string? environmentValue = null)
    {
        if (TryParsePolicy(cliOverride, out var cli)) return cli;
        if (TryParsePolicy(levelPolicy, out var level)) return level;
        if (TryParsePolicy(environmentValue, out var env)) return env;
        return SeedChooserPolicyKind.UnlockCount;
    }

    /// <summary>初始 Pea + Unlocks 中有效的植物 id（大小写不敏感、去重、忽略非植物 token），按 seedIndex 排序。</summary>
    public static IReadOnlyList<string> AvailableSeeds(GameData data, IReadOnlyList<string>? unlocks)
    {
        ArgumentNullException.ThrowIfNull(data);
        var unlocked = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (unlocks != null)
        {
            foreach (var id in unlocks)
            {
                if (!string.IsNullOrWhiteSpace(id)) unlocked.Add(id.Trim());
            }
        }

        var result = new List<string>();
        foreach (var plant in data.Plants.OrderBy(plant => plant.SeedIndex))
        {
            if (unlocked.Contains(plant.Id) ||
                string.Equals(plant.Id, StarterSeedId, StringComparison.OrdinalIgnoreCase))
            {
                result.Add(plant.Id);
            }
        }
        return result;
    }

    /// <summary>有效槽上限 = min(seedBank.capacity, 6 + max(0, Purchases))；容量固定夹在 1..10。</summary>
    public static int EffectiveCapacity(LevelDefinition definition, int purchases)
    {
        var bankCapacity = Math.Clamp(
            definition.SeedBank?.Capacity ?? SimConstants.SeedBankCapacity,
            1, SimConstants.SeedBankCapacity);
        return Math.Clamp(BaseSlots + Math.Max(0, purchases), 1, bankCapacity);
    }

    /// <summary>
    /// 原版 LawnApp::GetSeedsAvailable (0x453ac0) 的普通冒险公式。
    /// finishedAdventure>0 直接返回 49；否则按 PlayerInfo.mLevel 算奖励可用数（1→1, 2→2, …, 5→4, 8→7），上限 40。
    /// </summary>
    public static int RetailSeedsAvailable(SeedChooserProfile profile)
    {
        ArgumentNullException.ThrowIfNull(profile);
        if (profile.AdventureFinished) return 49;
        var level = Math.Clamp(profile.Level, 1, 50);
        var n = level - 1;
        var sub = n % 10 + 1;
        var award = sub + (n / 10) * 8;
        if (sub < 10)
        {
            if (sub > 4) award -= 1;
        }
        else
        {
            award -= 2;
        }
        return Math.Min(award, 40);
    }

    /// <summary>不做存档策略判定时，原版静态关卡数据（seedBank.mode=locked/auto/chooser）仍是回退来源。</summary>
    public static SeedChooserDecision? LegacyDecision(GameData data, LevelDefinition definition, LevelPlan plan)
    {
        if (plan.CardSelection == CardSelectionMode.Chooser)
        {
            var required = definition.Chooser?.Required > 0
                ? definition.Chooser.Required
                : plan.ChooserRequired;
            var pool = definition.Chooser?.Pool is { Count: > 0 } flowPool ? flowPool
                : definition.SeedBank?.Chooser?.Pool is { Count: > 0 } bankPool ? bankPool
                : plan.ChooserPoolSeedIndices.Select(index => data.GetPlant(index).Id).ToList();
            return new SeedChooserDecision
            {
                Policy = SeedChooserPolicyKind.UnlockCount,
                ShowChooser = true,
                Pool = pool.ToList(),
                Required = Math.Min(required, pool.Count),
                AvailableCount = pool.Count,
                EffectiveCapacity = definition.SeedBank?.Capacity ?? SimConstants.SeedBankCapacity,
                BaseCapacity = definition.SeedBank?.Capacity ?? SimConstants.SeedBankCapacity,
                Reason = "legacy-static",
            };
        }
        return null;
    }

    public static SeedChooserDecision Evaluate(
        GameData data,
        LevelDefinition definition,
        SeedChooserProfile profile,
        SeedChooserPolicyKind? policyOverride = null)
    {
        ArgumentNullException.ThrowIfNull(data);
        ArgumentNullException.ThrowIfNull(definition);
        ArgumentNullException.ThrowIfNull(profile);
        var policy = policyOverride ?? ResolvePolicy(definition.Chooser?.Policy);
        var available = AvailableSeeds(data, profile.Unlocks);
        var configuredPool = definition.Chooser?.Pool;
        // R165: finished-adventure replay uses the full unlocked pool (LawnApp::GetSeedsAvailable
        // returns 49 once HasFinishedAdventure(); the per-level chooser.pool is first-run unlock
        // data and must not filter a replay). Adventure only, never minigames/survival.
        var finishedAdventureReplay = profile.AdventureFinished &&
            string.Equals(definition.Type, "adventure", StringComparison.OrdinalIgnoreCase) &&
            !definition.IsMinigame && string.IsNullOrEmpty(definition.ChallengeModeId) &&
            definition.Survival is not { Enabled: true };
        IReadOnlyList<string> candidates = available;
        if (!finishedAdventureReplay && configuredPool is { Count: > 0 })
        {
            var allowed = new HashSet<string>(configuredPool, StringComparer.OrdinalIgnoreCase);
            var filtered = available.Where(allowed.Contains).ToList();
            if (filtered.Count > 0) candidates = filtered;
        }

        var baseCapacity = definition.SeedBank?.Capacity ?? SimConstants.SeedBankCapacity;
        var effectiveCapacity = EffectiveCapacity(definition, profile.Purchases);
        var retailAvailable = RetailSeedsAvailable(profile);
        var purchases = Math.Max(0, profile.Purchases);

        // R165 Survival: LawnApp::NewGame / Board::InitSurvivalStage ALWAYS calls
        // ShowSeedChooserScreen (604-612, 1277-1306). There is no retail first-time
        // adventure auto-fill for survival: the bank size is GetNumSeedsInBank() =
        // min(6 + STORE_ITEM_PACKET_UPGRADE, GetSeedsAvailable()) (Board.cpp 8791-8846).
        // The seed pool is the profile's unlocked plants; survival is not the unlock-count
        // flow that skips the chooser when everything fits.
        if (definition.Survival is { Enabled: true })
        {
            var survivalTarget = Math.Min(effectiveCapacity, candidates.Count);
            return new SeedChooserDecision
            {
                Policy = policy,
                ShowChooser = true,
                Pool = candidates,
                Required = survivalTarget,
                AutoSeeds = Array.Empty<string>(),
                AvailableCount = candidates.Count,
                EffectiveCapacity = effectiveCapacity,
                BaseCapacity = baseCapacity,
                Purchases = purchases,
                RetailSeedsAvailable = retailAvailable,
                Reason = $"survival: chooser always, target min(cap {effectiveCapacity}, available {candidates.Count}) = {survivalTarget}",
            };
        }

        // v1.0.21 LAST_STAND: SeedChooserScreen::SeedNotAllowedToPick 319-323 removes the five
        // sun-producing seeds from the chooser; normal challenge chooser (always shown; the
        // player picks up to the bank size from the unlocked seeds once those five are gone).
        if (definition.LastStand is { Enabled: true } lastStandRules)
        {
            IReadOnlyList<string> lastStandPool = candidates;
            if (lastStandRules.BannedSeeds is { Count: > 0 } bannedList)
            {
                var banned = new HashSet<string>(bannedList, StringComparer.OrdinalIgnoreCase);
                lastStandPool = candidates.Where(id => !banned.Contains(id)).ToList();
            }
            var lastStandTarget = Math.Min(effectiveCapacity, lastStandPool.Count);
            return new SeedChooserDecision
            {
                Policy = policy,
                ShowChooser = true,
                Pool = lastStandPool,
                Required = lastStandTarget,
                AutoSeeds = Array.Empty<string>(),
                AvailableCount = lastStandPool.Count,
                EffectiveCapacity = effectiveCapacity,
                BaseCapacity = baseCapacity,
                Purchases = purchases,
                RetailSeedsAvailable = retailAvailable,
                Reason = $"last_stand: chooser always, banned sun producers withheld, target min(cap {effectiveCapacity}, available {lastStandPool.Count}) = {lastStandTarget}",
            };
        }

        // v1.0.21 Seeing Stars: Board::ChooseSeedsOnCurrentLevel 1637-1652 is always true for
        // this non-adventure, non-conveyor, banked mode, and SeedChooserScreen ctor 192-202
        // force-banks STARFRUIT in slot 0 even when the profile has not unlocked it yet.
        if (string.Equals(definition.MinigameMode, "seeing_stars", StringComparison.OrdinalIgnoreCase))
        {
            var starsPool = candidates.ToList();
            if (!starsPool.Any(id => string.Equals(id, "STARFRUIT", StringComparison.OrdinalIgnoreCase)))
            {
                starsPool.Add("STARFRUIT");
                var seedOrder = data.Plants.ToDictionary(plant => plant.Id, plant => plant.SeedIndex,
                    StringComparer.OrdinalIgnoreCase);
                starsPool.Sort((left, right) => seedOrder.GetValueOrDefault(left, int.MaxValue)
                    .CompareTo(seedOrder.GetValueOrDefault(right, int.MaxValue)));
            }
            // SeedChooserScreen mNumPackets = min(6+purchases, GetSeedsAvailable()): the retail
            // count gates how many cards the bank holds even though this port normally uses the
            // unlocked pool size. For the forced-Starfruit fresh-profile edge this yields target 1.
            var starsTarget = Math.Min(Math.Min(effectiveCapacity, Math.Max(1, retailAvailable)), starsPool.Count);
            return new SeedChooserDecision
            {
                Policy = policy,
                ShowChooser = true,
                Pool = starsPool,
                Required = starsTarget,
                AutoSeeds = Array.Empty<string>(),
                AvailableCount = starsPool.Count,
                EffectiveCapacity = effectiveCapacity,
                BaseCapacity = baseCapacity,
                Purchases = purchases,
                RetailSeedsAvailable = retailAvailable,
                Reason = $"seeing_stars: chooser always, Starfruit forced into pool, target min(cap {effectiveCapacity}, pool {starsPool.Count}) = {starsTarget}",
            };
        }

        if (policy == SeedChooserPolicyKind.UnlockCount)
        {
            var show = candidates.Count > effectiveCapacity;
            return new SeedChooserDecision
            {
                Policy = policy,
                ShowChooser = show,
                Pool = candidates,
                Required = show ? effectiveCapacity : 0,
                AutoSeeds = show ? Array.Empty<string>() : candidates,
                AvailableCount = candidates.Count,
                EffectiveCapacity = effectiveCapacity,
                BaseCapacity = baseCapacity,
                Purchases = purchases,
                RetailSeedsAvailable = retailAvailable,
                Reason = show ? $"available {candidates.Count} > cap {effectiveCapacity}"
                              : $"available {candidates.Count} <= cap {effectiveCapacity}",
            };
        }

        // first-time（零售原版）：整轮冒险的首轮且 Board.mLevel>7 才选卡。
        var firstTimeAdventure = !profile.AdventureFinished;
        var originalAuto = firstTimeAdventure && definition.Index <= FirstTimeAutoMaxLevel;
        var target = Math.Min(Math.Min(effectiveCapacity, Math.Max(0, retailAvailable)), candidates.Count);
        if (originalAuto)
        {
            return new SeedChooserDecision
            {
                Policy = policy,
                ShowChooser = false,
                Pool = candidates,
                Required = 0,
                AutoSeeds = candidates.Take(target).ToList(),
                AvailableCount = candidates.Count,
                EffectiveCapacity = effectiveCapacity,
                BaseCapacity = baseCapacity,
                Purchases = purchases,
                RetailSeedsAvailable = retailAvailable,
                Reason = $"retail first-time adventure, level {definition.Index} <= {FirstTimeAutoMaxLevel}; auto {target}",
            };
        }

        return new SeedChooserDecision
        {
            Policy = policy,
            ShowChooser = true,
            Pool = candidates,
            Required = target,
            AutoSeeds = Array.Empty<string>(),
            AvailableCount = candidates.Count,
            EffectiveCapacity = effectiveCapacity,
            BaseCapacity = baseCapacity,
            Purchases = purchases,
            RetailSeedsAvailable = retailAvailable,
            Reason = profile.AdventureFinished
                ? "retail replay/finished adventure"
                : $"retail first-time adventure but level {definition.Index} > {FirstTimeAutoMaxLevel}",
        };
    }
}
