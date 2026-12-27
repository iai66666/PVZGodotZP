using System;
using System.Collections.Generic;

namespace PVZGodotZP.UI.Menus;

/// <summary>
/// R165 ChallengeScreen text. Every title/name below is copied verbatim from the 1.0.0.1051
/// LawnStrings (EN base + CN V2 GB18030 text) captured in docs/evidence/R165/menus;
/// CHALLENGE_NOT_AVAILABLE is the only port-added notice (for the 17 unimplemented MiniGames
/// placeholders, which must not pretend to be original trophy-locked content).
/// </summary>
public static class ChallengeMenuStrings
{
    private static readonly Dictionary<string, string> English = new(StringComparer.OrdinalIgnoreCase)
    {
        ["PICK_AREA"] = "Survival",
        ["PICK_CHALLENGE"] = "Mini-Games",
        ["SCARY_POTTER"] = "Puzzle",
        ["BACK_TO_MENU"] = "Back to Menu",
        ["WALL_NUT_BOWLING"] = "Wall-nut Bowling",
        ["LITTLE_TROUBLE"] = "Big Trouble Little Zombie",
        ["WHACK_A_ZOMBIE"] = "Whack a Zombie",
        ["WAR_AND_PEAS"] = "ZomBotany",
        ["SLOT_MACHINE"] = "Slot Machine",
        ["ITS_RAINING_SEEDS"] = "It's Raining Seeds",
        ["BEGHOULED"] = "Beghouled",
        ["INVISIGHOUL"] = "Invisi-ghoul",
        ["SEEING_STARS"] = "Seeing Stars",
        ["ZOMBIQUARIUM"] = "Zombiquarium",
        ["BEGHOULED_TWIST"] = "Beghouled Twist",
        ["PORTAL_COMBAT"] = "Portal Combat",
        ["COLUMN_AS_YOU_SEE_EM"] = "Column Like You See 'Em",
        ["BOBSLED_BONANZA"] = "Bobsled Bonanza",
        ["ZOMBIES_ON_SPEED"] = "Zombie Nimble Zombie Quick",
        ["LAST_STAND"] = "Last Stand",
        ["WAR_AND_PEAS_2"] = "ZomBotany 2",
        ["WALL_NUT_BOWLING_EXTREME"] = "Wall-nut Bowling 2",
        ["POGO_PARTY"] = "Pogo Party",
        ["FINAL_BOSS"] = "Dr. Zomboss's Revenge",
        ["SURVIVAL_DAY_NORMAL"] = "Survival: Day",
        ["SURVIVAL_NIGHT_NORMAL"] = "Survival: Night",
        ["SURVIVAL_POOL_NORMAL"] = "Survival: Pool",
        ["SURVIVAL_FOG_NORMAL"] = "Survival: Fog",
        ["SURVIVAL_ROOF_NORMAL"] = "Survival: Roof",
        ["SURVIVAL_DAY_HARD"] = "Survival: Day (Hard)",
        ["SURVIVAL_NIGHT_HARD"] = "Survival: Night (Hard)",
        ["SURVIVAL_POOL_HARD"] = "Survival: Pool (Hard)",
        ["SURVIVAL_FOG_HARD"] = "Survival: Fog (Hard)",
        ["SURVIVAL_ROOF_HARD"] = "Survival: Roof (Hard)",
        ["SURVIVAL_POOL_ENDLESS"] = "Survival: Endless",
        ["SCARY_POTTER_1"] = "Vasebreaker",
        ["SCARY_POTTER_2"] = "To the Left",
        ["SCARY_POTTER_3"] = "Third Vase",
        ["SCARY_POTTER_4"] = "Chain Reaction",
        ["SCARY_POTTER_5"] = "M is for Metal",
        ["SCARY_POTTER_6"] = "Scary Potter",
        ["SCARY_POTTER_7"] = "Hokey Pokey",
        ["SCARY_POTTER_8"] = "Another Chain Reaction",
        ["SCARY_POTTER_9"] = "Ace of Vase",
        ["SCARY_POTTER_ENDLESS"] = "Vasebreaker Endless",
        ["FINISH_ADVENTURE_TOOLTIP"] = "Finish adventure mode to unlock",
        ["ONE_MORE_SCARY_POTTER_TOOLTIP"] = "Earn 1 more vasebreaker trophy to unlock",
        ["ONE_MORE_SURVIVAL_TOOLTIP"] = "Earn 1 more survival trophy to unlock",
        ["ONE_MORE_CHALLENGE_TOOLTIP"] = "Complete 1 more mini-game to unlock",
        ["10_SURVIVAL_TOOLTIP"] = "Earn 10 survival trophies to unlock",
        ["LONGEST_STREAK"] = "Longest\nStreak: {STREAK}",
        ["COUNT_FLAGS"] = "{COUNT} flags",
        ["ONE_FLAG"] = "1 flag",
        ["CHALLENGE_NOT_AVAILABLE"] = "This mini-game is not available in this build.",
    };

    private static readonly Dictionary<string, string> Chinese = new(StringComparer.OrdinalIgnoreCase)
    {
        ["PICK_AREA"] = "生存模式",
        ["PICK_CHALLENGE"] = "迷你游戏",
        ["SCARY_POTTER"] = "解谜模式",
        ["BACK_TO_MENU"] = "返回菜单",
        ["WALL_NUT_BOWLING"] = "坚果保龄球模式",
        ["LITTLE_TROUBLE"] = "小僵尸大麻烦",
        ["WHACK_A_ZOMBIE"] = "捶僵尸",
        ["WAR_AND_PEAS"] = "植物僵尸",
        ["SLOT_MACHINE"] = "老虎机",
        ["ITS_RAINING_SEEDS"] = "雨中种植物",
        ["BEGHOULED"] = "宝石迷阵",
        ["INVISIGHOUL"] = "隐形食脑者",
        ["SEEING_STARS"] = "看星星",
        ["ZOMBIQUARIUM"] = "僵尸水族馆",
        ["BEGHOULED_TWIST"] = "宝石迷阵转转看",
        ["PORTAL_COMBAT"] = "保护传送门",
        ["COLUMN_AS_YOU_SEE_EM"] = "你看， 他们像柱子一样",
        ["BOBSLED_BONANZA"] = "雪橇区",
        ["ZOMBIES_ON_SPEED"] = "僵尸快跑",
        ["LAST_STAND"] = "谁笑到最后",
        ["WAR_AND_PEAS_2"] = "植物僵尸 2",
        ["WALL_NUT_BOWLING_EXTREME"] = "坚果保龄球 2",
        ["POGO_PARTY"] = "跳跳舞会",
        ["FINAL_BOSS"] = "僵王博士的复仇",
        ["SURVIVAL_DAY_NORMAL"] = "生存模式：白天",
        ["SURVIVAL_NIGHT_NORMAL"] = "生存模式：黑夜",
        ["SURVIVAL_POOL_NORMAL"] = "生存模式：泳池",
        ["SURVIVAL_FOG_NORMAL"] = "生存模式：浓雾",
        ["SURVIVAL_ROOF_NORMAL"] = "生存模式：屋顶",
        ["SURVIVAL_DAY_HARD"] = "生存模式：白天 (困难)",
        ["SURVIVAL_NIGHT_HARD"] = "生存模式：黑夜 (困难)",
        ["SURVIVAL_POOL_HARD"] = "生存模式：泳池 (困难)",
        ["SURVIVAL_FOG_HARD"] = "生存模式：浓雾 (困难)",
        ["SURVIVAL_ROOF_HARD"] = "生存模式：屋顶 (困难)",
        ["SURVIVAL_POOL_ENDLESS"] = "生存模式：泳池 (无尽版)",
        ["SCARY_POTTER_1"] = "破罐者",
        ["SCARY_POTTER_2"] = "全部留下",
        ["SCARY_POTTER_3"] = "第3个罐子",
        ["SCARY_POTTER_4"] = "连锁反应",
        ["SCARY_POTTER_5"] = "M的意思是金属",
        ["SCARY_POTTER_6"] = "胆怯的制陶工",
        ["SCARY_POTTER_7"] = "变戏法",
        ["SCARY_POTTER_8"] = "另一个连锁反应",
        ["SCARY_POTTER_9"] = "罐子王牌",
        ["SCARY_POTTER_ENDLESS"] = "无尽的试炼",
        ["FINISH_ADVENTURE_TOOLTIP"] = "完成冒险模式来解锁",
        ["ONE_MORE_SCARY_POTTER_TOOLTIP"] = "再打一次砸花瓶模式, 以战利品来解锁",
        ["ONE_MORE_SURVIVAL_TOOLTIP"] = "再打一次生存模式, 以战利品来解锁",
        ["ONE_MORE_CHALLENGE_TOOLTIP"] = "再完成1个迷你他游戏来解锁",
        ["10_SURVIVAL_TOOLTIP"] = "获得10个生存模式战利品来解锁",
        ["LONGEST_STREAK"] = "最长连胜： {STREAK}",
        ["COUNT_FLAGS"] = "{COUNT}轮",
        ["ONE_FLAG"] = "1轮",
        ["CHALLENGE_NOT_AVAILABLE"] = "本版本未开放该小游戏",
    };

    public static string Get(string key, bool chinese, string? fallback = null)
    {
        if (chinese && Chinese.TryGetValue(key, out var cnText) && !string.IsNullOrEmpty(cnText))
            return cnText;
        if (English.TryGetValue(key, out var enText) && !string.IsNullOrEmpty(enText))
            return enText;
        return fallback ?? key;
    }

    public static bool Has(string key, bool chinese) =>
        chinese ? Chinese.ContainsKey(key) : English.ContainsKey(key);
}
