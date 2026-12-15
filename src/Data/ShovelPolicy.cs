namespace PVZGodotZP.Data;

/// <summary>
/// 通用铲子解锁/显示规则（无关卡 id 分支）。
///
/// 原版 1.0.0.1051 的 CutScene::ShowShovel (FUN_0043c140) 只读模式与 Board.mLevel：
/// 非首轮冒险或 mLevel &gt; 4 才把 Board.mShowShovel(board+0x55f1) 置 true；1-5 的壁球手
/// 关卡另有 CutScene::StartLevelIntro 的显式置位。本项目把“已拿到铲子”建模为存档能力
/// token SHOVEL（1-4 奖励 LevelRewardDefinition.GetUnlockIds() 默认写入 profile.Unlocks），
/// 关卡则用通用开关 presentation.showShovel 声明允许铲子。HUD 显示/交互 = 关卡开关 && 已解锁；
/// 因此同一份存档在任何普通关卡（含 1-5、1-10、重玩 1-1）都走同一条规则，不按关卡号判断。
/// </summary>
public static class ShovelPolicy
{
    /// <summary>profile.Unlocks 中的铲子能力 token（与 1-4 奖励默认 UnlockIds 一致）。</summary>
    public const string UnlockId = "SHOVEL";
    /// <summary>presentation.shovelAccess 默认值：需要 profile.Unlocks 含 SHOVEL。</summary>
    public const string AccessUnlock = "unlock";
    /// <summary>
    /// presentation.shovelAccess：不看存档 token，只要关卡 ShowShovel 开启即可用。
    /// 原版 CutScene::StartLevelIntro 对 WallnutBowling 冒险关显式写 mShowShovel=true（1-5 首通教学），
    /// 与本项目“关卡能力独立于存档解锁”的通用字段等价；任何关卡都可在 JSON 中启用它。
    /// </summary>
    public const string AccessAlways = "always";

    /// <summary>Unlocks 是否包含铲子能力：去空白、大小写不敏感、忽略空项与 null。</summary>
    public static bool HasShovelUnlock(IEnumerable<string>? unlocks)
    {
        if (unlocks is null)
            return false;
        foreach (var unlock in unlocks)
        {
            if (string.Equals(unlock?.Trim(), UnlockId, StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }

    /// <summary>presentation.shovelAccess 是否为 always（去空白、大小写不敏感；未知值按默认 unlock 处理）。</summary>
    public static bool IsAlwaysAccess(string? access) =>
        string.Equals(access?.Trim(), AccessAlways, StringComparison.OrdinalIgnoreCase);

    /// <summary>null/空/未知的 access 均回退默认 unlock，绝不意外放开。</summary>
    public static bool IsUnlockAccess(string? access) => !IsAlwaysAccess(access);

    /// <summary>
    /// 关卡 presentation.showShovel 开关 + 通用 shovelAccess + 存档 SHOVEL 解锁：
    /// always → 只看关卡开关；unlock（默认） → 还需存档 token。
    /// </summary>
    public static bool IsAvailable(bool levelShovelEnabled, string? access, IEnumerable<string>? unlocks) =>
        levelShovelEnabled && (IsAlwaysAccess(access) || HasShovelUnlock(unlocks));

    /// <summary>与上同义的 bool 重载（LevelRuntime 在构造时已算出 token 是否存在）。</summary>
    public static bool IsAvailable(bool levelShovelEnabled, string? access, bool shovelUnlocked) =>
        levelShovelEnabled && (IsAlwaysAccess(access) || shovelUnlocked);

    /// <summary>默认 unlock 规则的旧重载：关卡开关 + 存档 SHOVEL 解锁同时成立。</summary>
    public static bool IsAvailable(bool levelShovelEnabled, IEnumerable<string>? unlocks) =>
        IsAvailable(levelShovelEnabled, AccessUnlock, unlocks);

    /// <summary>带空值的存档快照重载（LevelScene/Runtime 构造时 profile 可能缺省）。</summary>
    public static bool IsAvailable(bool levelShovelEnabled, SeedChooserProfile? profile) =>
        IsAvailable(levelShovelEnabled, profile?.Unlocks);
}
