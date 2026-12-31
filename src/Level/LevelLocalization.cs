using System.Text.Json;
using Godot;
using PVZGodotZP.Data;
using PVZGodotZP.UI.Menus;
using PVZGodotZP.UI.Startup;

namespace PVZGodotZP.Level;

/// <summary>
/// LevelScene 的本地化：中文优先接 StartupLocalization + 中文 LawnStrings，
/// 英文回退。只读已验收的字符串/字体资源，不修改启动/菜单流程。
/// </summary>
public sealed class LevelLocalization
{
    private static readonly Dictionary<string, string> EnglishDefaults = new(StringComparer.OrdinalIgnoreCase)
    {
        ["ADVICE_CLICK_SEED_PACKET"] = "Click on a seed packet to pick it up!",
        ["ADVICE_CLICK_ON_GRASS"] = "Click on the grass to plant your seed!",
        ["ADVICE_CLICK_ON_SUN"] = "Collect sun and defend your lawn!",
        ["ADVICE_ZOMBIE_ONSLAUGHT"] = "A huge wave of zombies is approaching!",
        ["NOT_ENOUGH_SUN"] = "Not enough sun!",
        ["ADVICE_SEED_REFRESH"] = "This seed packet is recharging!",
        ["ADVICE_CLICK_PEASHOOTER"] = "Click the Peashooter seed packet!",
        ["ADVICE_PLANTED_PEASHOOTER"] = "Nice work!",
        ["ADVICE_ENOUGH_SUN"] = "Sun is coming. Collect it for your next plant!",
        // v1.0.23 original 1051 EN LawnStrings for the 1-2 sunflower tutorial (styles TUTORIAL_LEVEL2).
        ["ADVICE_PLANT_SUNFLOWER1"] = "Sunflowers are an extremely important plant!",
        ["ADVICE_PLANT_SUNFLOWER2"] = "Try to plant at least 3 of them!",
        ["ADVICE_PLANT_SUNFLOWER3"] = "Planting at least 3 sunflowers improves your\nchances of surviving a zombie attack!",
        ["ADVICE_MORE_SUNFLOWERS"] = "The more sunflowers you have,\nthe faster you can grow plants!",
        ["ADVICE_CANT_AFFORD_PLANT"] = "You need more sun to plant this!",
        ["CHOOSE_YOUR_PLANTS"] = "CHOOSE YOUR PLANTS!",
        ["LETS_ROCK"] = "LET'S ROCK!",
        // r123 bottom bar: moved Almanac button label (user screenshot: 查看图鉴) + new reselect button.
        ["VIEW_ALMANAC_BUTTON"] = "VIEW ALMANAC",
        ["RESELECT_LAST_BUTTON"] = "RESELECT",
        ["SHOP_BUTTON"] = "SHOP",
        ["READY_SET_PLANT"] = "READY! SET! PLANT!",
        ["CHOOSER_HELP"] = "Select {COUNT} more plant(s) for Level {LEVEL}",
        ["LEVEL"] = "Level",
        ["WIN"] = "LEVEL COMPLETE!",
        ["LOSE"] = "ZOMBIES ATE YOUR BRAINS!",
        ["FOUND_KEYS"] = "You found Crazy Dave's car key!",
        ["KEYS"] = "Crazy Dave's Car Key",
        ["KEYS_DESCRIPTION"] = "Now you can visit\nCrazy Dave's shop!",
        ["CONTINUE_BUTTON"] = "Continue",
        ["SHOVEL_TOOLTIP"] = "remove a plant",
        // r118: original LawnStrings water-planting advice (Board::MouseDownWithPlant 3640-3760).
        ["ADVICE_PLANT_NOT_ON_WATER"] = "Plant a lily pad first",
        ["ADVICE_LILYPAD_ON_WATER"] = "Lily pads can only be planted in water",
        ["ADVICE_TANGLEKELP_ON_WATER"] = "Tangle kelp can only be planted in water",
        ["ADVICE_SEASHROOM_ON_WATER"] = "Sea-shrooms can only be planted in water",
        ["ADVICE_POTATO_MINE_ON_LILY"] = "Potato mines can't be planted on lily pads",
        ["ADVICE_PLANTING_NEEDS_GROUND"] = "Spikeweeds can only be planted on solid ground",
        // R52 Board.cpp 3720-3729: first roof adventure / replay roof pot advice.
        ["ADVICE_PLANT_NEED_POT1"] = "You can only plant in flower pots",
        ["ADVICE_PLANT_NEED_POT2"] = "Plant a flower pot first",
        // R165 survival fallbacks (matches original EN LawnStrings).
        ["ADVICE_SURVIVE_FLAGS"] = "Can you survive for {FLAGS} flags?",
        ["ADVICE_SURVIVE_ENDLESS"] = "How many flags can you survive?",
        ["ADVICE_MORE_ZOMBIES"] = "More zombies approaching!",
        // R165 5-5 Bungee Blitz flag-wave hint (original EN LawnStrings ADVICE_BUNGEES_INCOMING).
        ["ADVICE_BUNGEES_INCOMING"] = "Bungees incoming!!!",
        // v1.0.21 Seeing Stars (original EN LawnStrings): StartLevel hint + wrong-art planting hint.
        ["ADVICE_FILL_IN_STARFRUIT"] = "Fill in all the outlined spaces with starfruit!",
        ["ADVICE_PORTAL_RELOCATING"] = "Portal Relocating...",
        ["INVISIGHOUL"] = "Invisi-ghoul",
        ["PORTAL_COMBAT"] = "Portal Combat",
        // v1.0.21 nitpick B10/B11: original EN LawnStrings challenge names used by the
        // in-level HUD / cutscene (Board::DrawLevel / CutScene non-adventure name).
        ["WALL_NUT_BOWLING_EXTREME"] = "Wall-nut Bowling 2",
        ["ZOMBIES_ON_SPEED"] = "Zombie Nimble Zombie Quick",
        ["ADVICE_WRONG_ART_TYPE"] = "You can only plant {SEED} seeds there",
        ["SURVIVAL_DEATH_MESSAGE"] = "You survived for {FLAGS}\nbefore dying a\nGRUESOME ZOMBIE DEATH!!!",
        ["SUCCESSFULLY_DEFENDED"] = "Successfully defended {FLAGS}",
        ["ONE_FLAG"] = "1 flag",
        ["COUNT_FLAGS"] = "{COUNT} flags",
        ["LONGEST_STREAK"] = "Longest\nStreak: {STREAK}",
        // v1.0.21 LAST_STAND (1051 LawnStrings keys).
        ["LAST_STAND"] = "Last Stand",
        ["START_ONSLAUGHT"] = "Start Onslaught",
        ["CONTINUE_ONSLAUGHT"] = "Continue Onslaught",
        ["LAST_STAND_DEATH_MESSAGE"] = "You survived for {FLAGS}!!",
        // v1.0.21 SLOT_MACHINE (1051 LawnStrings keys).
        ["SLOT_MACHINE"] = "Slot Machine",
        ["SLOT_MACHINE_PULL_TOOLTIP"] = "Costs 25 sun for pull",
        ["SLOT_MACHINE_SUN_TOOLTIP"] = "Sun",
        ["SLOT_MACHINE_DIAMOND_TOOLTIP"] = "Diamond",
        ["ADVICE_SLOT_MACHINE_PULL"] = "Pull handle for new seeds!",
        ["ADVICE_SLOT_MACHINE_COLLECT_SUN"] = "Get {SCORE} sun to pass the level",
        ["ADVICE_SLOT_MACHINE_SPIN_AGAIN"] = "Spin Again!",
        ["ADVICE_SLOT_MACHINE_2_DIAMONDS"] = "Two of a kind! Diamonds!",
        ["ADVICE_SLOT_MACHINE_2_SUNS"] = "Two of a kind! Bonus sun!",
        ["ADVICE_SLOT_MACHINE_2_OF_A_KIND"] = "Two of a kind! Free plant!",
        ["ADVICE_SLOT_MACHINE_DIAMOND_JACKPOT"] = "Diamond Jackpot!",
        ["ADVICE_SLOT_MACHINE_SUN_JACKPOT"] = "Sun Jackpot!",
        ["ADVICE_SLOT_MACHINE_3_OF_A_KIND"] = "Three of a kind! 3 free plants!",
        ["ADVICE_ALMOST_THERE"] = "Almost there!",
        ["SUN"] = "Sun",
    };

    private static readonly Dictionary<string, string> ChineseDefaults = new(StringComparer.OrdinalIgnoreCase)
    {
        ["ADVICE_CLICK_SEED_PACKET"] = "请点击种子卡片拾取种子！",
        ["ADVICE_CLICK_ON_GRASS"] = "点击草地种下你的植物！",
        ["ADVICE_CLICK_ON_SUN"] = "收集阳光，保卫你的草坪！",
        ["ADVICE_ZOMBIE_ONSLAUGHT"] = "一大波僵尸正在接近！",
        ["NOT_ENOUGH_SUN"] = "阳光不足！",
        ["ADVICE_SEED_REFRESH"] = "这张种子卡片正在冷却！",
        ["ADVICE_CLICK_PEASHOOTER"] = "点击豌豆射手，选择一株！",
        ["ADVICE_PLANTED_PEASHOOTER"] = "干得漂亮！",
        ["ADVICE_ENOUGH_SUN"] = "太阳来了，为下一株植物收集阳光吧！",
        ["ADVICE_CANT_AFFORD_PLANT"] = "需要更多阳光才能种下它！",
        ["CHOOSE_YOUR_PLANTS"] = "选择你的植物！",
        ["LETS_ROCK"] = "开始吧！",
        ["VIEW_ALMANAC_BUTTON"] = "查看图鉴",
        ["RESELECT_LAST_BUTTON"] = "重选上次卡牌",
        ["SHOP_BUTTON"] = "商店",
        ["READY_SET_PLANT"] = "准备！安放！种植！",
        ["CHOOSER_HELP"] = "请为第 {LEVEL} 关再选 {COUNT} 株植物",
        ["LEVEL"] = "关卡",
        ["WIN"] = "关卡完成！",
        ["LOSE"] = "僵尸吃掉了你的脑子！",
        ["FOUND_KEYS"] = "你发现了疯狂戴夫的车钥匙！",
        ["KEYS"] = "疯狂戴夫的车钥匙",
        ["KEYS_DESCRIPTION"] = "现在你可以访问疯狂戴夫的商店！",
        ["CONTINUE_BUTTON"] = "继续",
        ["SHOVEL_TOOLTIP"] = "挪走植物",
        ["ADVICE_PLANT_NOT_ON_WATER"] = "请先种睡莲",
        ["ADVICE_LILYPAD_ON_WATER"] = "睡莲只能种在水里",
        ["ADVICE_TANGLEKELP_ON_WATER"] = "缠绕水草只能种在水里",
        ["ADVICE_SEASHROOM_ON_WATER"] = "海蘑菇只能种在水里",
        ["ADVICE_POTATO_MINE_ON_LILY"] = "土豆类不能种在睡莲上",
        ["ADVICE_PLANTING_NEEDS_GROUND"] = "地刺只能种在坚固的地面上",
        ["ADVICE_PLANT_NEED_POT1"] = "你只能种在花盆里",
        ["ADVICE_PLANT_NEED_POT2"] = "请先种花盆",
        // R165 生存模式兜底文案（原版 CN LawnStrings 语义）。
        ["ADVICE_SURVIVE_FLAGS"] = "你能坚持到第{FLAGS}波攻击吗？",
        ["ADVICE_SURVIVE_ENDLESS"] = "你能守住多少波攻击？",
        ["ADVICE_MORE_ZOMBIES"] = "更多的僵尸要来了！",
        // v1.0.21 Seeing Stars 中文兜底（原版 CN LawnStrings 同文）。
        ["ADVICE_FILL_IN_STARFRUIT"] = "用杨桃填满外线区域！",
        ["ADVICE_PORTAL_RELOCATING"] = "传送门正在移动...",
        ["INVISIGHOUL"] = "隐形食脑者",
        ["PORTAL_COMBAT"] = "保护传送门",
        ["ADVICE_WRONG_ART_TYPE"] = "你把{SEED}的种子种在那里",
        // v1.0.21 小游戏 HUD 关卡标题中文兜底（与 ChallengeMenuStrings 一致）。
        ["ITS_RAINING_SEEDS"] = "雨中种植物",
        ["SEEING_STARS"] = "看星星",
        ["SURVIVAL_DEATH_MESSAGE"] = "你存活了{FLAGS}，现在接受可怕的僵尸死亡吧！！！",
        ["SUCCESSFULLY_DEFENDED"] = "成功守住了 {FLAGS}",
        ["ONE_FLAG"] = "1波",
        ["COUNT_FLAGS"] = "{COUNT}波",
        ["LONGEST_STREAK"] = "最长连胜：{STREAK}",
        // v1.0.21 LAST_STAND 官方中文 LawnStrings。
        ["LAST_STAND"] = "谁笑到最后",
        ["START_ONSLAUGHT"] = "展开攻击",
        ["CONTINUE_ONSLAUGHT"] = "继续猛攻",
        ["LAST_STAND_DEATH_MESSAGE"] = "你活了下来，只用了{FLAGS}！！",
        // v1.0.21 SLOT_MACHINE 官方中文 LawnStrings。
        ["SLOT_MACHINE"] = "老虎机",
        ["SLOT_MACHINE_PULL_TOOLTIP"] = "花费25点阳光拉动拉霸",
        ["SLOT_MACHINE_SUN_TOOLTIP"] = "太阳",
        ["SLOT_MACHINE_DIAMOND_TOOLTIP"] = "钻石",
        ["ADVICE_SLOT_MACHINE_PULL"] = "拉动把手就有新的种子！",
        ["ADVICE_SLOT_MACHINE_COLLECT_SUN"] = "收集{SCORE}点阳光即可过关",
        ["ADVICE_SLOT_MACHINE_SPIN_AGAIN"] = "再拉一次！",
        ["ADVICE_SLOT_MACHINE_2_DIAMONDS"] = "两个相同图案！钻石！",
        ["ADVICE_SLOT_MACHINE_2_SUNS"] = "2个相同图案！奖励阳光！",
        ["ADVICE_SLOT_MACHINE_2_OF_A_KIND"] = "2个相同图案！免费植物送上！",
        ["ADVICE_SLOT_MACHINE_DIAMOND_JACKPOT"] = "钻石头等奖！",
        ["ADVICE_SLOT_MACHINE_SUN_JACKPOT"] = "阳光头等奖！",
        ["ADVICE_SLOT_MACHINE_3_OF_A_KIND"] = "3个同一种植物！3株免费的植物！",
        ["ADVICE_ALMOST_THERE"] = "就要成功了！",
        ["SUN"] = "太阳",
        // v1.0.24 i18n-level: zombie preview tooltip / houseLabel / survival nameKey.
        // The 1051 CN V2 LawnStrings has no entries for the six plant-head zombie types
        // (their original mZombieName is unused for names). These six are 补译 from the
        // official CN plant names (PEASHOOTER 豌豆射手, WALL_NUT 坚果墙, JALAPENO 火爆辣椒,
        // GATLING_PEA 机枪射手, SQUASH 窝瓜, TALL_NUT 高坚果) + 僵尸.
        ["ZOMBIE_PEA_HEAD"] = "豌豆射手僵尸",
        ["ZOMBIE_WALLNUT_HEAD"] = "坚果墙僵尸",
        ["ZOMBIE_JALAPENO_HEAD"] = "火爆辣椒僵尸",
        ["ZOMBIE_GATLING_HEAD"] = "机枪射手僵尸",
        ["ZOMBIE_SQUASH_HEAD"] = "窝瓜僵尸",
        ["ZOMBIE_TALLNUT_HEAD"] = "高坚果僵尸",
        // Official CN V2 LawnStrings [REDEYED_GARGANTUAR] = 暴走伽刚特尔 (the actor data key
        // REDEYE_GARGANTUAR is one D short of the original table key; CN maps it here, EN
        // keeps its existing humanized fallback "Redeye Gargantuar").
        ["REDEYE_GARGANTUAR"] = "暴走伽刚特尔",
    };

    private readonly Dictionary<string, string> _lawnStrings = new(StringComparer.OrdinalIgnoreCase);
    /// <summary>v1.0.28 M26-M31 / V128-30..35: CN_V2 is the UI-text canon for in-level HUD/tooltips/advice
    /// (the CN_V2 install's properties/LawnStrings.txt, GBK). The port cn_shared JSON is the
    /// 图鉴加强 variant and differs for these runtime UI keys; 图鉴/植物描述 remain cn_shared.
    /// Checked before _lawnStrings when IsChinese so menu/HUD/advice all use CN_V2 values.</summary>
    private static readonly Dictionary<string, string> ChineseV2UiOverrides = new(StringComparer.OrdinalIgnoreCase)
    {
        ["ADVICE_CLICK_SEED_PACKET"] = "点击拾取种子包！",
        ["ADVICE_NOT_PASSED_LINE"] = "在红线的左边才能放坚果墙",
        ["SLOT_MACHINE_PULL_TOOLTIP"] = "花费25点阳光拉动拉霸",
        ["SLOT_MACHINE_SUN_TOOLTIP"] = "太阳",
        ["BEGHOULED_TALLNUT_UPGRADE_TOOLTIP"] = "将所有的坚果墙升为高坚果",
        ["CHOMPER"] = "大嘴花",
        ["UMBRELLA_LEAF_TOOLTIP"] = "保护邻近的植物, 免受蹦极僵尸和投石车僵尸的攻击",
        ["GIANT_WALLNUT"] = "巨大坚果墙",
        ["MATCHES"] = "比赛",
        ["WALL_NUT_BOWLING"] = "坚果保龄球模式",
    };
    // English fallback data (/text/LawnStrings_en.json) is limited to seed names/tooltips and
    // reward titles so existing English menu/HUD defaults are not changed.
    private static readonly HashSet<string> EnglishRewardKeys = new(StringComparer.OrdinalIgnoreCase)
    {
        "NEW_PLANT", "GOT_TROPHY", "GOT_SHOVEL", "FOUND_NOTE", "TROPHY",
        "SHOVEL", "SHOVEL_DESCRIPTION",
        "SHOVEL_TOOLTIP",
        "NEXT_LEVEL_BUTTON", "AWARD_MAIN_MENU_BUTTON", "ADVICE_HUGE_WAVE",
        // v1.0.16 1051 CreditScreen DrawFinalCredits/PauseCredits/buttons.
        "ROLL_CREDITS", "CREDITS_GAMENAME", "CREDITS_NAMES1", "CREDITS_ROLES1", "CREDITS_NAMES2",
        "CREDITS_ROLES2", "CREDITS_THANKS", "CREDITS_REPLAY_BUTTON", "CREDITS_MAIN_MENU_BUTTON",
        "CREDITS_PAUSE_HEADER", "CREDITS_PAUSE_BODY", "CREDITS_RESUME_BUTTON", "MAIN_MENU_BUTTON",
        // R165 Survival page + runtime advice/score strings (official EN almanac table keys).
        "SURVIVAL_DAY_NORMAL", "SURVIVAL_NIGHT_NORMAL", "SURVIVAL_POOL_NORMAL",
        "SURVIVAL_FOG_NORMAL", "SURVIVAL_ROOF_NORMAL", "SURVIVAL_DAY_HARD",
        "SURVIVAL_NIGHT_HARD", "SURVIVAL_POOL_HARD", "SURVIVAL_FOG_HARD",
        "SURVIVAL_ROOF_HARD", "SURVIVAL_POOL_ENDLESS", "SURVIVAL_DAY_ENDLESS",
        "SURVIVAL_NIGHT_ENDLESS", "SURVIVAL_FOG_ENDLESS", "SURVIVAL_ROOF_ENDLESS",
        // R167 original unlock-present tall advice keys (Coin::UpdateCollected 691-713).
        "UNLOCKED_MINIGAMES", "UNLOCKED_PUZZLE_MODE", "UNLOCKED_SURVIVAL_MODE",
        "SURVIVAL_LOCKED_MESSAGE", "SURVIVAL_DEATH_MESSAGE", "SUCCESSFULLY_DEFENDED",
        "ONE_FLAG", "COUNT_FLAGS", "LONGEST_STREAK", "FLAGS_COMPLETED", "ADVICE_MORE_ZOMBIES",
        "TROPHY", "YOU_UNLOCKED_A_SURVIVAL", "YOU_UNLOCKED_ENDLESS_SURVIVAL",
        "EARN_MORE_TROPHIES_FOR_ENDLESS_SURVIVAL",
        // v1.0.21 LAST_STAND strings (official EN LawnStrings table).
        "LAST_STAND", "START_ONSLAUGHT", "CONTINUE_ONSLAUGHT", "LAST_STAND_DEATH_MESSAGE",
        // v1.0.21 SLOT_MACHINE strings (official EN LawnStrings table where present).
        "SLOT_MACHINE", "SLOT_MACHINE_PULL_TOOLTIP", "SLOT_MACHINE_SUN_TOOLTIP",
        "SLOT_MACHINE_DIAMOND_TOOLTIP", "ADVICE_SLOT_MACHINE_PULL", "ADVICE_SLOT_MACHINE_COLLECT_SUN",
        "ADVICE_SLOT_MACHINE_SPIN_AGAIN", "ADVICE_SLOT_MACHINE_2_DIAMONDS", "ADVICE_SLOT_MACHINE_2_SUNS",
        "ADVICE_SLOT_MACHINE_2_OF_A_KIND", "ADVICE_SLOT_MACHINE_DIAMOND_JACKPOT", "ADVICE_SLOT_MACHINE_SUN_JACKPOT",
        "ADVICE_SLOT_MACHINE_3_OF_A_KIND", "ADVICE_ALMOST_THERE", "SUN",
        // r86: AwardScreen almanac reward + SeedChooser ALMANAC button (official EN table).
        "FOUND_SUBURBAN_ALMANAC", "SUBURBAN_ALMANAC", "SUBURBAN_ALMANAC_DESCRIPTION",
        "VIEW_ALMANAC_BUTTON", "ALMANAC_BUTTON",
        // r142 SeedChooserScreen_Store button label (official EN table SHOP / CN 商店).
        "SHOP_BUTTON",
        // r132: 3-4 COIN_CARKEYS AwardScreen (DrawBottom title/name/description + CONTINUE).
        "FOUND_KEYS", "KEYS", "KEYS_DESCRIPTION", "CONTINUE_BUTTON",
        // r141: 4-4 Taco AwardScreen (aLevel 35 DrawBottom; original EN almanac table keys).
        "FOUND_TACO", "TACO", "TACO_DESCRIPTION",
        // r92: preview-zombie tooltip label (Board::UpdateToolTip SetLabel("[CLICK_TO_VIEW]")).
        "CLICK_TO_VIEW",
        // R94 W5 M2: official English chooser advice/warnings/dialog strings live in the full
        // LawnStrings_almanac_en.json table (SeedChooserScreen.cpp 556-565, 610-696, 882-909).
        "CRAZY_DAVE_WANTS", "NOCTURNAL_WARNING", "NOT_RECOMMENDED_FOR_LEVEL",
        "SEED_CHOOSER_SEEING_STARS_WARNING", "SEED_CHOOSER_PUFFSHROOM_WARNING",
        "SEED_CHOOSER_SUN_WARNING", "SEED_CHOOSER_NIGHT_SUN_WARNING", "SEED_CHOOSER_LILY_WARNING",
        "SEED_CHOOSER_POOL_WARNING", "SEED_CHOOSER_ROOF_WARNING",
        "SEED_CHOOSER_ART_WALLNUT_WARNING", "SEED_CHOOSER_ART_2_WARNING",
        "SEED_CHOOSER_FLYER_WARNING", "SEED_CHOOSER_UPGRADE_WARNING",
        "DIALOG_WARNING", "DIALOG_BUTTON_YES", "DIALOG_BUTTON_NO", "REPICK_BUTTON",
        "NOT_ALLOWED_ON_THIS_LEVEL", "FULL_VERSION_ONLY",
    };
    private readonly StartupLocalization? _startup;
    private readonly StartupAssets? _startupBundle;
    private readonly string _assetsRoot;

    public LevelLocalization(LevelAssets assets)
    {
        _assetsRoot = assets.AssetRoot;
        var requested = StartupLanguage.GetCommandLineOverride();
        if (string.IsNullOrWhiteSpace(requested))
        {
            try
            {
                // v1.1.7 first-run: this ctor runs during TitleScene loading; it must never create
                // or write a profile (LawnApp.cpp 1245-1260 leaves mPlayerInfo null). Pure read;
                // with no local profile use the OS/session language.
                requested = UserProfileStore.CurrentOrNull()?.Language ??
                            UserProfileStore.ResolveStartupLanguage();
            }
            catch (Exception exception)
            {
                GD.PushWarning($"LEVEL locale: profile read failed ({exception.Message}); using OS locale");
                requested = StartupLanguage.DetectOsLanguage();
            }
        }

        try
        {
            var startup = new StartupAssets();
            _startupBundle = startup;
            // Load localized reanim/art and strings exactly like the accepted menus; this
            // validates the same startup_slice root but does not modify any menu file.
            startup.Validate();
            startup.LoadLocalization(requested);
            _startup = startup.Localization;
        }
        catch (Exception exception)
        {
            GD.PushWarning($"LEVEL locale: StartupLocalization failed ({exception.Message}); English fallback");
        }

        IsChinese = _startup?.IsChinese == true;
        if (!IsChinese)
        {
            LoadEnglishRewardStrings();
            return;
        }

        foreach (var path in Candidates(requested))
        {
            if (!File.Exists(path))
                continue;
            try
            {
                using var document = JsonDocument.Parse(File.ReadAllText(path));
                foreach (var property in document.RootElement.EnumerateObject())
                {
                    if (property.Value.ValueKind == JsonValueKind.String)
                        _lawnStrings[property.Name] = property.Value.GetString() ?? string.Empty;
                }
                break;
            }
            catch (Exception exception)
            {
                GD.PushWarning($"LEVEL locale: LawnStrings {path} failed: {exception.Message}");
            }
        }
        // v1.1.0 V110-71/72: tracked CN_V2 overrides on top of the generated cn_shared table
        // (covers advice / Dave / seed-chooser warnings / HUD names even after asset regeneration).
        CnV2StringOverrides.Apply(_lawnStrings);
        GD.Print($"LEVEL locale language={_startup?.Language ?? "en"} chinese={IsChinese} " +
                 $"lawnKeys={_lawnStrings.Count}");
    }

    public bool IsChinese { get; }

    /// <summary>r106: shared startup localization instance, reused by the in-level MoreSettings page.</summary>
    public StartupLocalization? Startup => _startup;
    /// <summary>r132: same validated menu bundle, reused by the AwardScreen in-level store overlay.</summary>
    public StartupAssets? StartupBundle => _startupBundle;

    public MenuFont? HintFont => _startup?.HintFont ?? null;

    public MenuFont? SmallFont => _startup?.SmallFont ?? null;

    public MenuFont? LabelFont => _startup?.SmallFont ?? _startup?.HintFont;

    public string LevelLabel(string levelId)
    {
        if (!IsChinese)
            return $"Level {levelId}";
        var level = Text("LEVEL", "关卡");
        return $"{level} {levelId}";
    }

    public string PlayerHouse(string playerName)
    {
        if (_startup != null)
            return _startup.PlayerHouse(playerName);
        return $"{playerName}'s House";
    }

    public string Text(string key, string englishFallback)
    {
        if (IsChinese && ChineseV2UiOverrides.TryGetValue(key, out var cnV2Ui))
            return cnV2Ui;
        if (_lawnStrings.TryGetValue(key, out var lawn) && !string.IsNullOrEmpty(lawn))
            return lawn;
        if (IsChinese && ChineseDefaults.TryGetValue(key, out var chinese))
            return chinese;
        if (_startup != null)
        {
            var value = _startup.Get(key, string.Empty);
            if (!string.IsNullOrEmpty(value) && !string.Equals(value, key, StringComparison.Ordinal))
                return value;
        }
        if (EnglishDefaults.TryGetValue(key, out var english))
            return english;
        return englishFallback;
    }

    /// <summary>r67: raw [CRAZY_DAVE_n] text (with tokens/control words) from the active locale.
    /// English comes from the original EN LawnStrings (added to text/LawnStrings_en.json);
    /// Chinese from the repaired cn_shared LawnStrings.json. Missing key = end of dialogue.</summary>
    public bool TryCrazyDaveText(int index, out string text)
    {
        text = string.Empty;
        var key = "CRAZY_DAVE_" + index.ToString(System.Globalization.CultureInfo.InvariantCulture);
        if (_lawnStrings.TryGetValue(key, out var value) && !string.IsNullOrEmpty(value))
        {
            text = value;
            return true;
        }
        return false;
    }

    /// <summary>Hard-coded click prompt (not the CLICK_TO_CONTINUE key): EN lower-case,
    /// CN 4-character "点击继续"; original draws both with FONT_PICO129 at (424,160).</summary>
    public string DaveClickToContinue => IsChinese ? "点击继续" : "click to continue";

    public string ChooserHelp(int required, string levelId) =>
        Text("CHOOSER_HELP", "Select {COUNT} more plant(s) for Level {LEVEL}")
            .Replace("{COUNT}", required.ToString(), StringComparison.Ordinal)
            .Replace("{LEVEL}", levelId, StringComparison.Ordinal);

    /// <summary>Loads original English [SEED]/[SEED_TOOLTIP] and award title strings from data.</summary>
    private void LoadEnglishRewardStrings()
    {
        var path = Path.Combine(_assetsRoot, "text", "LawnStrings_en.json");
        if (!File.Exists(path))
            return;
        try
        {
            using var document = JsonDocument.Parse(File.ReadAllText(path));
            var root = document.RootElement;
            foreach (var property in root.EnumerateObject())
            {
                if (property.Value.ValueKind != JsonValueKind.String)
                    continue;
                var key = property.Name;
                var isSeedName = root.TryGetProperty(key + "_TOOLTIP", out _);
                var isSeedTooltip = key.EndsWith("_TOOLTIP", StringComparison.OrdinalIgnoreCase);
                // r67: Dave dialogue + tutorial advice + upsell dialog strings for English.
                var isDave = key.StartsWith("CRAZY_DAVE_", StringComparison.OrdinalIgnoreCase) ||
                             key.StartsWith("ADVICE_", StringComparison.OrdinalIgnoreCase) ||
                             key.StartsWith("UPGRADE_", StringComparison.OrdinalIgnoreCase) ||
                             key.StartsWith("DIALOG_BUTTON_", StringComparison.OrdinalIgnoreCase) ||
                             string.Equals(key, "CLICK_TO_CONTINUE", StringComparison.OrdinalIgnoreCase);
                if (!isSeedName && !isSeedTooltip && !EnglishRewardKeys.Contains(key) && !isDave)
                    continue;
                _lawnStrings[key] = property.Value.GetString() ?? string.Empty;
            }
            GD.Print($"LEVEL locale English seed/reward strings={_lawnStrings.Count}");
        }
        catch (Exception exception)
        {
            GD.PushWarning($"LEVEL locale: English LawnStrings {path} failed: {exception.Message}");
        }
        // r86: the official almanac/reward keys live in the full English almanac table, not in
        // the small LawnStrings_en.json excerpt. Load only the reward keys listed above.
        var almanacPath = Path.Combine(_assetsRoot, "text", "LawnStrings_almanac_en.json");
        if (!File.Exists(almanacPath))
            return;
        try
        {
            using var document = JsonDocument.Parse(File.ReadAllText(almanacPath));
            foreach (var property in document.RootElement.EnumerateObject())
            {
                if (property.Value.ValueKind != JsonValueKind.String || !EnglishRewardKeys.Contains(property.Name))
                    continue;
                _lawnStrings[property.Name] = property.Value.GetString() ?? string.Empty;
            }
        }
        catch (Exception exception)
        {
            GD.PushWarning($"LEVEL locale: English almanac strings {almanacPath} failed: {exception.Message}");
        }
    }

    private IEnumerable<string> Candidates(string requested)
    {
        var shared = Path.Combine(_assetsRoot, "locale", "cn_shared", "strings", "LawnStrings.json");
        yield return shared;
        foreach (var language in new[] { requested, "zh-Hans", "zh-Hant" })
        {
            if (string.IsNullOrWhiteSpace(language))
                continue;
            yield return Path.Combine(_assetsRoot, "locale", language, "strings", "LawnStrings.json");
            yield return Path.Combine(_assetsRoot, "locale", language, "LawnStrings.json");
        }
    }
}
