using System;
using System.Collections.Generic;
using System.IO;
using Godot;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.Level;
using PVZGodotZP.UI.Startup;

namespace PVZGodotZP.UI.Menus;

/// <summary>
/// R165 headless gate: `-- --scene=res://src/Scenes/MainMenu.tscn --challenge-selftest`.
/// Checks the copied source layout numbers, the per-page scope (20/3, 10, 11), verbatim
/// strings, original trophy thresholds and ChallengeRecords save/reload through a temp path.
/// </summary>
public static class ChallengeMenuSelfTest
{
    private static int s_pass;
    private static int s_fail;

    private static void Check(bool ok, string name)
    {
        if (ok) { s_pass++; GD.Print($"R165_MENU_CHECK PASS {name}"); }
        else { s_fail++; GD.PrintErr($"R165_MENU_CHECK FAIL {name}"); }
    }

    public static int Run()
    {
        s_pass = 0; s_fail = 0;
        var mg = ChallengeMenuCatalog.EntriesFor(ChallengeMenuCatalog.PageMinigames);
        var pz = ChallengeMenuCatalog.EntriesFor(ChallengeMenuCatalog.PagePuzzle);
        var sv = ChallengeMenuCatalog.EntriesFor(ChallengeMenuCatalog.PageSurvival);
        Check(mg.Count == 20, "minigames.entries=20");
        Check(pz.Count == 20, "puzzle.entries=20 (10 Scary Potter + 10 I, Zombie)");
        Check(sv.Count == 11, "survival.entries=11");
        Check(ChallengeMenuCatalog.NormalizePage("minigames") == "minigames", "page.normalize.minigames");
        Check(ChallengeMenuCatalog.NormalizePage("puzzle") == "puzzle", "page.normalize.puzzle");
        Check(ChallengeMenuCatalog.NormalizePage("survival") == "survival", "page.normalize.survival");

        for (var i = 0; i < mg.Count; i++)
        {
            Check(ChallengeMenuCatalog.TileRect(mg[i]) == new Rect2(38f + mg[i].Col * 155f, 93f + mg[i].Row * 119f, 104f, 115f),
                $"minigames.tile{i}.rect");
        }
        // v1.0.21: r165-minigame is making all 20 entries playable (MG-<KEY> record ids keep the
        // original gChallengeDefs row-major order). These checks name the three classic cells
        // without assuming the other 17 are still placeholders.
        Check(mg[1].Playable && mg[1].LevelId == "MG-WALLNUT_BOWLING", "minigames.wallnut.playable");
        Check(mg[9].Playable && mg[9].LevelId == "MG-LITTLE_TROUBLE", "minigames.littletrouble.playable");
        Check(mg[14].Playable && mg[14].LevelId == "MG-WHACK_A_ZOMBIE", "minigames.whack.playable");
        Check(mg[1].NameKey == "WALL_NUT_BOWLING" && mg[9].NameKey == "LITTLE_TROUBLE" && mg[14].NameKey == "WHACK_A_ZOMBIE", "minigames.playable.nameKeys");
        Check(mg[1].IconIndex == 6 && mg[9].IconIndex == 12 && mg[14].IconIndex == 16 && mg[19].IconIndex == 19, "minigames.iconCels");
        Check(mg[14].Row == 2 && mg[14].Col == 4 && mg[9].Row == 1 && mg[9].Col == 4, "minigames.rowsCols");

        var pzAllPlayable = true; var pzIcons = true;
        for (var i = 0; i < pz.Count; i++)
        {
            pzAllPlayable &= pz[i].Playable && !pz[i].IsPlaceholder;
            pzIcons &= pz[i].IconIndex == (i < 10 ? 10 : 11);
            Check(pz[i].Row == i / 5 && pz[i].Col == i % 5, $"puzzle.tile{i}.rowCol");
            Check(ChallengeMenuCatalog.TileRect(pz[i]) == new Rect2(38f + (i % 5) * 155f, 93f + (i / 5) * 119f, 104f, 115f), $"puzzle.tile{i}.rect");
        }
        Check(pzAllPlayable, "puzzle.all20.playable");
        Check(pzIcons, "puzzle.icon10.sp / icon11.iz");
        Check(pz[0].LevelId == "P-SP-1" && pz[8].LevelId == "P-SP-9" && pz[9].LevelId == "P-SP-ENDLESS", "puzzle.levelIds.sp");
        Check(pz[9].IsEndless && !pz[8].IsEndless && pz[9].NameKey == "SCARY_POTTER_ENDLESS", "puzzle.endlessCell.sp");
        Check(pz[10].LevelId == "izombie-1" && pz[18].LevelId == "izombie-9" && pz[19].LevelId == "izombie-endless", "puzzle.levelIds.iz");
        Check(pz[10].NameKey == "I_ZOMBIE_1" && pz[18].NameKey == "I_ZOMBIE_9" && pz[19].NameKey == "I_ZOMBIE_ENDLESS", "puzzle.nameKeys.iz");
        Check(pz[10].Row == 2 && pz[10].Col == 0 && pz[14].Row == 2 && pz[14].Col == 4 && pz[15].Row == 3 && pz[15].Col == 0 && pz[19].Row == 3 && pz[19].Col == 4, "puzzle.rowsCols.iz");
        Check(!pz[18].IsEndless && pz[19].IsEndless && !ChallengeMenuCatalog.IsBeaten(pz[19], 999), "puzzle.endlessCell.iz");

        var svAllPlayable = true;
        for (var i = 0; i < sv.Count; i++) svAllPlayable &= sv[i].Playable && !sv[i].IsPlaceholder;
        Check(svAllPlayable, "survival.all11.playable");
        Check(sv[0].LevelId == "survival-day" && sv[4].LevelId == "survival-roof" && sv[5].LevelId == "survival-day-hard" && sv[9].LevelId == "survival-roof-hard" && sv[10].LevelId == "survival-endless", "survival.levelIds");
        Check(sv[10].Row == 2 && sv[10].Col == 2 && sv[10].IconIndex == 10 && sv[10].IsEndless, "survival.endless.r2c2.icon10");
        Check(ChallengeMenuCatalog.TileRect(sv[10]) == new Rect2(348f, 415f, 104f, 115f), "survival.endless.rect=348,415,104,115");
        Check(ChallengeMenuCatalog.TileRect(sv[0]) == new Rect2(38f, 125f, 104f, 115f), "survival.first.rect=38,125,104,115");
        Check(sv[5].Row == 1 && sv[5].IconIndex == 5 && sv[5].NameKey == "SURVIVAL_DAY_HARD", "survival.hard.row1");

        var lb = ChallengeMenuCatalog.EntriesFor(ChallengeMenuCatalog.PageLimbo);
        Check(lb.Count == 20, "limbo.entries=20");
        var limboAllLocked = true;
        for (var i = 0; i < lb.Count; i++)
        {
            limboAllLocked &= !lb[i].Playable && lb[i].IsPlaceholder && string.IsNullOrEmpty(lb[i].LevelId);
            Check(lb[i].Page == ChallengeMenuPage.Limbo && lb[i].Row == i / 5 && lb[i].Col == i % 5, $"limbo.tile{i}.rowCol");
            Check(ChallengeMenuCatalog.TileRect(lb[i]) == new Rect2(38f + (i % 5) * 155f, 93f + (i / 5) * 119f, 104f, 115f), $"limbo.tile{i}.rect");
        }
        Check(limboAllLocked, "limbo.all20.lockedPlaceholder");
        Check(lb[0].IconIndex == 0 && lb[4].IconIndex == 4 && lb[9].IconIndex == 11 && lb[10].IconIndex == 10 && lb[11].IconIndex == 13 && lb[12].IconIndex == 9 && lb[14].IconIndex == 10 && lb[15].IconIndex == 10 && lb[19].IconIndex == 10, "limbo.iconCels");
        Check(lb[14].NameKey == "Tree of Wisdom" && lb[13].NameKey == "Squirrel" && lb[19].NameKey == "Upsell" && lb[15].NameKey == "SURVIVAL_DAY_ENDLESS" && lb[18].NameKey == "SURVIVAL_ROOF_ENDLESS", "limbo.nameKeys");
        Check(ChallengeMenuCatalog.TitleKeyFor("limbo") == "PICK_CHALLENGE", "limbo.titleKey=PICK_CHALLENGE");
        Check(ChallengeMenuCatalog.TrophyTotalFor("limbo") == 0 && ChallengeMenuCatalog.TrophiesGot("limbo", null) == 0, "limbo.trophies=0");
        Check(ChallengeMenuCatalog.NormalizePage("limbo") == "limbo", "page.normalize.limbo");
        Check(string.Join(",", ChallengeMenuCatalog.PageTabOrder) == "survival,minigames,limbo,puzzle", "pageTabs.order=originalEnum");
        Check(ChallengeMenuCatalog.PageTabCount == 4, "pageTabs.count=4");
        Check(ChallengeMenuCatalog.PageTabRect(0) == new Rect2(200f, 540f, 100f, 75f) && ChallengeMenuCatalog.PageTabRect(1) == new Rect2(300f, 540f, 100f, 75f) && ChallengeMenuCatalog.PageTabRect(2) == new Rect2(400f, 540f, 100f, 75f) && ChallengeMenuCatalog.PageTabRect(3) == new Rect2(500f, 540f, 100f, 75f), "pageTabs.rects.200+100i,540,100,75");
        Check(ChallengeMenuCatalog.PageTabLabel(0, false) == "PAGE 0" && ChallengeMenuCatalog.PageTabLabel(1, false) == "PAGE 1" && ChallengeMenuCatalog.PageTabLabel(2, false) == "Limbo Page" && ChallengeMenuCatalog.PageTabLabel(3, false) == "PAGE 3", "pageTabs.labels.en");
        Check(ChallengeMenuCatalog.PageTabLabel(0, true) == "第 0 页" && ChallengeMenuCatalog.PageTabLabel(1, true) == "第 1 页" && ChallengeMenuCatalog.PageTabLabel(2, true) == "Limbo Page" && ChallengeMenuCatalog.PageTabLabel(3, true) == "第 3 页", "pageTabs.labels.cn");
        Check(ChallengeMenuCatalog.IsPageTabCurrent(2, "limbo") && ChallengeMenuCatalog.IsPageTabCurrent(0, "survival") && !ChallengeMenuCatalog.IsPageTabCurrent(0, "limbo"), "pageTabs.currentTab");
        Check(!ChallengeMenuCatalog.ShowPageButtons(false, "minigames") && !ChallengeMenuCatalog.ShowPageButtons(false, "limbo") && !ChallengeMenuCatalog.ShowPageButtons(false, "survival") && !ChallengeMenuCatalog.ShowPageButtons(false, "puzzle"), "pageTabs.showPageButtons.cheatKeysFalse=defaultHidden");
        Check(ChallengeMenuCatalog.ShowPageButtons(true, "minigames") && ChallengeMenuCatalog.ShowPageButtons(true, "limbo") && !ChallengeMenuCatalog.ShowPageButtons(true, "survival") && !ChallengeMenuCatalog.ShowPageButtons(true, "puzzle"), "pageTabs.showPageButtons.cheatOnlyOnChallengeOrLimbo");
        var anyDefaultTabVisible = false;
        foreach (var page in ChallengeMenuCatalog.PageIds)
            for (var tab = 0; tab < 4; tab++)
                anyDefaultTabVisible |= ChallengeMenuCatalog.IsPageTabVisible(tab, page, false);
        Check(!anyDefaultTabVisible, "pageTabs.defaultNoneVisibleOnEveryPage");
        Check(!ChallengeMenuCatalog.IsPageTabVisible(0, "minigames", true) && ChallengeMenuCatalog.IsPageTabVisible(1, "minigames", true) && ChallengeMenuCatalog.IsPageTabVisible(2, "minigames", true) && !ChallengeMenuCatalog.IsPageTabVisible(3, "minigames", true), "pageTabs.cheatOnChallenge=[1,2]");
        Check(!ChallengeMenuCatalog.IsPageTabVisible(0, "limbo", true) && ChallengeMenuCatalog.IsPageTabVisible(1, "limbo", true) && ChallengeMenuCatalog.IsPageTabVisible(2, "limbo", true) && !ChallengeMenuCatalog.IsPageTabVisible(3, "limbo", true), "pageTabs.cheatOnLimbo=[1,2]");
        Check(!ChallengeMenuCatalog.IsPageTabVisible(1, "minigames", false, true) && ChallengeMenuCatalog.IsPageTabVisible(2, "minigames", false, true), "pageTabs.limboUnlockOnlyShowsLimbo");
        Check(ChallengeMenuCatalog.IsPageTabVisible(2, "puzzle", false, true) && !ChallengeMenuCatalog.IsPageTabVisible(1, "puzzle", false, true), "pageTabs.limboUnlockOnlyOnAnyPage");

        foreach (var page in ChallengeMenuCatalog.PageIds)
        {
            var missing = new List<string>();
            foreach (var entry in ChallengeMenuCatalog.EntriesFor(page))
            {
                if (!ChallengeMenuStrings.Has(entry.NameKey, false) || !ChallengeMenuStrings.Has(entry.NameKey, true))
                    missing.Add(entry.NameKey);
            }
            Check(missing.Count == 0, $"{page}.nameKeys.exist.en+cn missing={string.Join(",", missing)}");
        }
        Check(ChallengeMenuStrings.Get("PICK_AREA", false) == "Survival" && ChallengeMenuStrings.Get("PICK_CHALLENGE", false) == "Mini-Games" && ChallengeMenuStrings.Get("SCARY_POTTER", false) == "Puzzle", "titles.en");
        Check(ChallengeMenuStrings.Get("PICK_AREA", true) == "生存模式" && ChallengeMenuStrings.Get("PICK_CHALLENGE", true) == "迷你游戏" && ChallengeMenuStrings.Get("SCARY_POTTER", true) == "解谜模式", "titles.cn");
        Check(ChallengeMenuStrings.Get("BACK_TO_MENU", false) == "Back to Menu" && ChallengeMenuStrings.Get("BACK_TO_MENU", true) == "返回菜单", "backLabel");
        Check(ChallengeMenuStrings.Get("WALL_NUT_BOWLING", false) == "Wall-nut Bowling" && ChallengeMenuStrings.Get("WALL_NUT_BOWLING", true) == "坚果保龄球模式", "wallnut.name.cn=坚果保龄球模式 (CN_V2 reference; HUD source is LevelLocalization)");
        // v1.0.28 reference follow-up: these CN values are the actual CN_V2 LawnStrings
        // (properties/LawnStrings.txt). v103's 7-key list matched the port's cn_shared JSON
        // from a different 图鉴加强 CN install; CN_V2 screenshots (mg_list.png) show the same
        // values below. Menu uses ChallengeMenuStrings; the in-level HUD reads LevelLocalization
        // (cn_shared JSON) and is owned by the minigame/level team.
        Check(ChallengeMenuStrings.Get("ART_CHALLENGE_WALL_NUT", true) == "坚果保龄球 艺术锦标赛" &&
              ChallengeMenuStrings.Get("ART_CHALLENGE_SUNFLOWER", true) == "挑战 种太阳花的艺术" &&
              ChallengeMenuStrings.Get("HIGH_GRAVITY", true) == "超乎寻常的压力" &&
              ChallengeMenuStrings.Get("GRAVE_DANGER", true) == "坟墓模式", "cnStrings.cnv2.fourNames");
        Check(ChallengeMenuStrings.Get("ONE_MORE_SCARY_POTTER_TOOLTIP", true) == "再打一次砸花瓶模式, 以战利品来解锁" &&
              ChallengeMenuStrings.Get("ONE_MORE_SURVIVAL_TOOLTIP", true) == "再打一次生存模式, 以战利品来解锁" &&
              ChallengeMenuStrings.Get("ONE_MORE_CHALLENGE_TOOLTIP", true) == "再完成1个迷你他游戏来解锁", "cnStrings.cnv2.oneMoreTooltips(CN_V2 LawnStrings verbatim: 迷你他)");
        Check(ChallengeMenuStrings.Get("I_ZOMBIE_1", false) == "I, Zombie" && ChallengeMenuStrings.Get("I_ZOMBIE_9", false) == "All your brainz r belong to us" &&
              ChallengeMenuStrings.Get("I_ZOMBIE_ENDLESS", false) == "I, Zombie Endless" && ChallengeMenuStrings.Get("ONE_MORE_IZOMBIE_TOOLTIP", false) == "Earn 1 more I, Zombie trophy to unlock", "izStrings.en");
        Check(ChallengeMenuStrings.Get("I_ZOMBIE_1", true) == "我是僵尸！" && ChallengeMenuStrings.Get("I_ZOMBIE_9", true) == "你所有大脑 都是属于我的" &&
              ChallengeMenuStrings.Get("I_ZOMBIE_ENDLESS", true) == "我是僵尸无尽版" && ChallengeMenuStrings.Get("ONE_MORE_IZOMBIE_TOOLTIP", true) == "再打一次我是僵尸模式, 以战利品来解锁", "izStrings.cn");
        Check(ChallengeMenuStrings.Get("LITTLE_TROUBLE", false) == "Big Trouble Little Zombie" && ChallengeMenuStrings.Get("WHACK_A_ZOMBIE", false) == "Whack a Zombie", "minigame.names");
        Check(ChallengeMenuStrings.Get("CHALLENGE_NOT_AVAILABLE", true) == "本版本未开放该小游戏", "placeholderNotice.cn");
        Check(ChallengeMenuCatalog.TitleKeyFor("minigames") == "PICK_CHALLENGE" && ChallengeMenuCatalog.TitleKeyFor("puzzle") == "SCARY_POTTER" && ChallengeMenuCatalog.TitleKeyFor("survival") == "PICK_AREA", "titleKeys");
        Check(ChallengeMenuCatalog.TrophyTotalFor("minigames") == 20 && ChallengeMenuCatalog.TrophyTotalFor("puzzle") == 18 && ChallengeMenuCatalog.TrophyTotalFor("survival") == 10, "trophyTotals.original20/18/10");

        var records = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
        {
            ["MG-WALLNUT_BOWLING"] = 1,
            ["P-SP-1"] = 1, ["P-SP-2"] = 1, ["P-SP-ENDLESS"] = 7,
            ["survival-day"] = 5, ["survival-night"] = 10, ["survival-night-hard"] = 9, ["survival-endless"] = 12,
        };
        Check(ChallengeMenuCatalog.TrophiesGot("minigames", records) == 1, "trophies.minigames.1/20");
        Check(ChallengeMenuCatalog.TrophiesGot("puzzle", records) == 2, "trophies.puzzle.2/18");
        Check(ChallengeMenuCatalog.TrophiesGot("survival", records) == 2, "trophies.survival.2/10(night10>=5,hard9<10)");
        // v1.0.21 nitpick B13: the 48th-trophy gold sunflower uses GetNumTrophies(SURVIVAL)+
        // GetNumTrophies(CHALLENGE)+GetNumTrophies(PUZZLE) (LawnApp.cpp 3273-3277). Other
        // ChallengeRecords keys (partial survival flags, endless streaks, TREE_OF_WISDOM,
        // unknown modes) are not trophies; the old MiniGameTrophyCount counted them all.
        Check(ChallengeMenuCatalog.TrophiesAllPages(records) == 5, "trophies.allPages=1+2+2(partial/endless junk ignored)");
        Check(ChallengeMenuCatalog.TrophiesAllPages(null) == 0, "trophies.allPages.null=0");
        var partialOnly = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
        {
            ["survival-day"] = 4, ["survival-day-hard"] = 9, ["survival-endless"] = 12,
            ["P-SP-ENDLESS"] = 5, ["TREE_OF_WISDOM"] = 1,
        };
        Check(ChallengeMenuCatalog.TrophiesAllPages(partialOnly) == 0 && partialOnly.Count == 5,
            "trophies.allPages.partialEndlessTree=0(oldCount=5)");
        // v1.0.28: 20 Mini-Games + 10 Survival + 18 Puzzle (9 Scary Potter + 9 I, Zombie) = 48.
        var all48 = MiniGameRecs(20);
        foreach (var pair in SurvivalRecs(5, 5)) all48[pair.Key] = pair.Value;
        for (var i = 1; i <= 9; i++) all48["P-SP-" + i] = 1;
        for (var i = 1; i <= 9; i++) all48["izombie-" + i] = 1;
        Check(ChallengeMenuCatalog.TrophiesAllPages(all48) == 48, "trophies.allPages.20MG+10survival+9SP+9IZ=48");
        var junk47 = new Dictionary<string, int>(all48, StringComparer.OrdinalIgnoreCase);
        junk47["survival-endless"] = 12;
        junk47["P-SP-ENDLESS"] = 5;
        junk47["izombie-endless"] = 9;
        junk47["TREE_OF_WISDOM"] = 1;
        for (var i = 1; i <= 5; i++) junk47["UNKNOWN_MODE_" + i] = 1;
        Check(junk47.Count == 57 && ChallengeMenuCatalog.TrophiesAllPages(junk47) == 48,
            "trophies.allPages.ignore9nonTrophyKeys(oldCount=57,new=48)");
        var trophies47 = new Dictionary<string, int>(all48, StringComparer.OrdinalIgnoreCase);
        trophies47.Remove("izombie-9");
        Check(ChallengeMenuCatalog.TrophiesAllPages(trophies47) == 47,
            "trophies.allPages.oneShort=47 (missing izombie-9)");
        Check(MiniGameChallengeRules.SelectAwardKind(false, 47) == MiniGameChallengeRules.GoldSunflower &&
              MiniGameChallengeRules.SelectAwardKind(false, ChallengeMenuCatalog.TrophiesAllPages(trophies47)) == MiniGameChallengeRules.GoldSunflower &&
              MiniGameChallengeRules.SelectAwardKind(false, 46) == MiniGameChallengeRules.Trophy,
            "trophies.goldSunflowerAtTrue47th (48th reachable with 48 catalogued)");
        // ---------------- v1.0.26/v1.0.28 main-menu silver/gold sunflower trophy ----------------
        Check(ChallengeMenuCatalog.TrophiesAvailable("minigames") == 20 &&
              ChallengeMenuCatalog.TrophiesAvailable("survival") == 10 &&
              ChallengeMenuCatalog.TrophiesAvailable("puzzle") == 18 &&
              ChallengeMenuCatalog.TrophiesAvailable() == 48, "trophy.available.20+10+18=48");
        Check(ChallengeMenuCatalog.OriginalGoldSunflowerTrophyTotal == 48 &&
              ChallengeMenuCatalog.TrophiesNeedForGoldSunflowerOriginal(all48) == 0 &&
              ChallengeMenuCatalog.TrophiesNeedForGoldSunflowerOriginal(trophies47) == 1, "trophy.original48.48/47");
        Check(ChallengeMenuCatalog.TrophiesNeedForGoldSunflower(all48) == 0 &&
              ChallengeMenuCatalog.TrophiesNeedForGoldSunflower(null) == 48 &&
              ChallengeMenuCatalog.TrophiesNeedForGoldSunflower(trophies47) == 1, "trophy.needPortAdapted.48/47");
        Check(ChallengeMenuCatalog.EarnedGoldTrophy(true, all48) && !ChallengeMenuCatalog.EarnedGoldTrophy(false, all48) &&
              !ChallengeMenuCatalog.EarnedGoldTrophy(true, trophies47) && ChallengeMenuCatalog.EarnedGoldTrophy(true, junk47) &&
              ChallengeMenuCatalog.TrophiesAllPages(junk47) == 48 && !ChallengeMenuCatalog.EarnedGoldTrophy(true, partialOnly) &&
              ChallengeMenuCatalog.TrophiesAllPages(trophies47) == 47, "trophy.goldRequiresFinishedAndAll48(47/junk=false)");
        Check(MainMenuTrophyRules.HasTrophy(new UserProfile { AdventureFinished = true }) &&
              !MainMenuTrophyRules.HasTrophy(new UserProfile()) &&
              MainMenuTrophyRules.AdventureClears(new UserProfile { AdventureFinished = true, AdventureClears = 0 }) == 1 &&
              MainMenuTrophyRules.AdventureClears(new UserProfile { AdventureFinished = true, AdventureClears = 3 }) == 3,
            "trophy.hasTrophyAndClears1051");
        Check(MainMenuTrophyRules.Pluralize(1, "You've finished \nadventure 1 time!", "You've finished \nadventure {COUNT} times!") == "You've finished \nadventure 1 time!" &&
              MainMenuTrophyRules.Pluralize(2, "You've finished \nadventure 1 time!", "You've finished \nadventure {COUNT} times!") == "You've finished \nadventure 2 times!" &&
              MainMenuTrophyRules.Pluralize(3, "你已经完成1次冒险咯!", "你已经完成{COUNT} 次冒险！") == "你已经完成3 次冒险！" &&
              MainMenuTrophyRules.Pluralize(0, "ONE {COUNT}", "N {COUNT}") == "N 0", "trophy.pluralizeLawnApp3262");
        Check(ChallengeMenuCatalog.IsBeaten(sv[0], 5) && !ChallengeMenuCatalog.IsBeaten(sv[0], 4), "beaten.normal.flags5");
        Check(ChallengeMenuCatalog.IsBeaten(sv[5], 10) && !ChallengeMenuCatalog.IsBeaten(sv[5], 9), "beaten.hard.flags10");
        Check(!ChallengeMenuCatalog.IsBeaten(sv[10], 999) && !ChallengeMenuCatalog.IsBeaten(pz[9], 999), "beaten.endless.neverTrophy");
        // v1.0.21: HasBeatenChallenge depends only on the persisted record, never on Playable.
        Check(ChallengeMenuCatalog.IsBeaten(mg[0], 1) && !ChallengeMenuCatalog.IsBeaten(lb[0], 1), "beaten.recordDriven.limboExcluded");
        Check(ChallengeMenuCatalog.RecordText(pz[9], 7, false) == "7 flags" && ChallengeMenuCatalog.RecordText(pz[9], 1, false) == "1 flag", "recordText.spEndless.en");
        Check(ChallengeMenuCatalog.RecordText(pz[9], 7, true) == "7轮", "recordText.spEndless.cn");
        Check(ChallengeMenuCatalog.RecordText(sv[10], 12, false) == "Longest\nStreak: 12", "recordText.survivalEndless.en");
        Check(ChallengeMenuCatalog.RecordText(sv[10], 12, true) == "最长连胜： 12", "recordText.survivalEndless.cn");
        Check(ChallengeMenuCatalog.RecordText(sv[0], 5, false) == string.Empty, "recordText.normal.none");

        // ---------------- v1.0.21 1051 ChallengeScreen unlock gating (MoreTrophiesNeeded etc.) ----------------
        var rec0 = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        Check(GateString("minigames", false, rec0) == "UUUL" + new string('B', 16), "gate.minigames.fresh.preAdventure=UUUL+16B");
        Check(GateString("minigames", true, rec0) == "UUUL" + new string('B', 16), "gate.minigames.fresh.postAdventure.prefix3=UUUL+16B");
        Check(GateString("survival", false, rec0) == "UUUL" + new string('B', 7), "gate.survival.fresh.preAdventure");
        Check(GateString("survival", true, rec0) == "UUUL" + new string('B', 7), "gate.survival.fresh.postAdventure");
        // Puzzle now has 20 cells: first 10 Scary Potter, then IZ1..IZ3 unlocked, IZ4.. hidden.
        Check(GateString("puzzle", false, rec0) == "UL" + new string('B', 8) + "UL" + new string('B', 8), "gate.puzzle.fresh.preAdventure=SP1+lockSP2+blank + IZ1+lockIZ2+blank");
        Check(GateString("puzzle", true, rec0) == "UL" + new string('B', 8) + "UL" + new string('B', 8), "gate.puzzle.fresh.postAdventure + IZ1+lockIZ2+blank");
        var mg2 = RecsByIds("MG-WAR_AND_PEAS", "MG-WALLNUT_BOWLING");
        Check(GateString("minigames", true, mg2) == "UUUUUL" + new string('B', 14), "gate.minigames.2trophies.prefix5");
        Check(GateString("minigames", false, mg2) == "UUUL" + new string('B', 16), "gate.minigames.2trophies.preAdventureUnchanged");
        Check(GateString("minigames", true, MiniGameRecs(16)) == new string('U', 19) + "L", "gate.minigames.16trophies.prefix19.idx19Lock");
        Check(GateString("minigames", true, MiniGameRecs(17)) == new string('U', 20), "gate.minigames.17trophies.all20Unlocked");
        Check(GateString("survival", true, SurvivalRecs(5, 0)) == "UUUUUUUULBB", "gate.survival.5trophies.prefix8.endlessBlank");
        Check(GateString("survival", true, SurvivalRecs(5, 1)) == "UUUUUUUUULB", "gate.survival.6trophies.idx9Lock.endlessBlank");
        Check(GateString("survival", true, SurvivalRecs(5, 2)) == "UUUUUUUUUUL", "gate.survival.7trophies.endlessNeedsOneSpecial");
        Check(GateString("survival", true, SurvivalRecs(4, 5)) == "UUUUUUUUUUL", "gate.survival.9trophies.endlessLock");
        Check(GateString("survival", true, SurvivalRecs(5, 5)) == "UUUUUUUUUUU", "gate.survival.10trophies.endlessUnlocked");
        Check(GateString("survival", false, SurvivalRecs(5, 5)) == "UUUL" + new string('B', 7), "gate.survival.10trophies.preAdventureStill3");
        Check(GateString("puzzle", false, RecsByIds("P-SP-1")) == "UUL" + new string('B', 7) + "UL" + new string('B', 8), "gate.puzzle.1done");
        Check(GateString("puzzle", false, RecsByIds("P-SP-1", "P-SP-2")) == "UUUL" + new string('B', 6) + "UL" + new string('B', 8), "gate.puzzle.2done.SP4Lock");
        Check(GateString("puzzle", false, RecsByIds("P-SP-1", "P-SP-2", "P-SP-3")) == "UUUL" + new string('B', 6) + "UL" + new string('B', 8), "gate.puzzle.3done.preAdventure.SP5plusBlank");
        Check(GateString("puzzle", true, RecsByIds("P-SP-1", "P-SP-2", "P-SP-3")) == "UUUUL" + new string('B', 5) + "UL" + new string('B', 8), "gate.puzzle.3done.postAdventure.prefix4");
        Check(GateString("puzzle", true, RecsByIds("P-SP-1", "P-SP-2", "P-SP-3", "P-SP-4", "P-SP-5", "P-SP-6", "P-SP-7", "P-SP-8")) == "UUUUUUUUUL" + "UL" + new string('B', 8), "gate.puzzle.8done.prefix9.endlessLock");
        Check(GateString("puzzle", true, RecsByIds("P-SP-1", "P-SP-2", "P-SP-3", "P-SP-4", "P-SP-5", "P-SP-6", "P-SP-7", "P-SP-8", "P-SP-9")) == new string('U', 10) + "UL" + new string('B', 8), "gate.puzzle.9done.SPallUnlocked(SP_ENDLESS needs0) + IZ1+lockIZ2+blank");
        Check(GateString("puzzle", true, RecsByIds("P-SP-ENDLESS")) == "UL" + new string('B', 8) + "UL" + new string('B', 8), "gate.puzzle.endlessRecordNeverTrophy");
        // v1.0.28 I, Zombie gates (1051 ChallengeScreen.cpp 282-300): restored by the exact
        // completed-IZ count; pre-adventure IZ4 needs FINISH_ADVENTURE once 3 IZ are beaten.
        Check(GateString("puzzle", false, RecsByIds("izombie-1", "izombie-2", "izombie-3")) == "UL" + new string('B', 8) + "UUUL" + new string('B', 6), "gate.puzzle.iz.3done.preAdventure.IZ4Lock");
        Check(GateString("puzzle", true, RecsByIds("izombie-1", "izombie-2", "izombie-3")) == "UL" + new string('B', 8) + "UUUUL" + new string('B', 5), "gate.puzzle.iz.3done.postAdventure.IZ4Unlocked.IZ5Lock");
        Check(GateString("puzzle", false, RecsByIds("izombie-1", "izombie-2")) == "UL" + new string('B', 8) + "UUUL" + new string('B', 6), "gate.puzzle.iz.2done.preAdventure.IZ3OneTrophy");
        Check(GateString("puzzle", true, RecsByIds("izombie-1", "izombie-2", "izombie-3", "izombie-4", "izombie-5", "izombie-6", "izombie-7", "izombie-8", "izombie-9")) == "UL" + new string('B', 8) + new string('U', 10), "gate.puzzle.iz.9done.postAdventure.endlessUnlocked");
        Check(ChallengeMenuCatalog.IZombieBeatenCount(RecsByIds("izombie-1", "izombie-2", "izombie-3", "izombie-endless")) == 3 &&
              ChallengeMenuCatalog.ScaryPotterBeatenCount(RecsByIds("izombie-1", "izombie-2", "P-SP-1")) == 1, "gate.puzzle.spAndIzCountersSeparate");
        Check(GateString("puzzle", false, RecsByIds("izombie-1", "izombie-2", "izombie-3")) == "UL" + new string('B', 8) + "UUUL" + new string('B', 6) &&
              ChallengeMenuCatalog.UnlockTooltipKey(pz[13], false, RecsByIds("izombie-1", "izombie-2", "izombie-3")) == "FINISH_ADVENTURE_TOOLTIP" &&
              ChallengeMenuCatalog.UnlockTooltipKey(pz[13], true, RecsByIds("izombie-1", "izombie-2")) == "ONE_MORE_IZOMBIE_TOOLTIP" &&
              ChallengeMenuCatalog.UnlockTooltipKey(pz[14], true, RecsByIds("izombie-1", "izombie-2", "izombie-3")) == "ONE_MORE_IZOMBIE_TOOLTIP", "tooltip.puzzle.iz4.finishAdventure / oneMoreI,Zombie");
        Check(ChallengeMenuCatalog.AccomplishmentsNeeded(pz[10], true, rec0, true) == 2 &&
              ChallengeMenuCatalog.AccomplishmentsNeeded(pz[19], true, rec0, true) == 2, "gate.puzzle.iz.trialLockedAllHidden");
        Check(ChallengeMenuCatalog.UnlockTooltipKey(pz[1], false, rec0) == "ONE_MORE_SCARY_POTTER_TOOLTIP", "tooltip.puzzle.oneMoreSP");
        Check(ChallengeMenuCatalog.UnlockTooltipKey(pz[3], false, RecsByIds("P-SP-1", "P-SP-2")) == "FINISH_ADVENTURE_TOOLTIP", "tooltip.puzzle.SP4.finishAdventure");
        Check(ChallengeMenuCatalog.UnlockTooltipKey(pz[3], true, RecsByIds("P-SP-1", "P-SP-2")) == "ONE_MORE_SCARY_POTTER_TOOLTIP", "tooltip.puzzle.SP4.postAdventure.oneMore");
        Check(ChallengeMenuCatalog.UnlockTooltipKey(mg[3], false, rec0) == "FINISH_ADVENTURE_TOOLTIP", "tooltip.minigames.preAdventure");
        Check(ChallengeMenuCatalog.UnlockTooltipKey(mg[3], true, rec0) == "ONE_MORE_CHALLENGE_TOOLTIP", "tooltip.minigames.oneMoreChallenge");
        Check(ChallengeMenuCatalog.UnlockTooltipKey(sv[3], false, rec0) == "FINISH_ADVENTURE_TOOLTIP", "tooltip.survival.preAdventure");
        Check(ChallengeMenuCatalog.UnlockTooltipKey(sv[3], true, rec0) == "ONE_MORE_SURVIVAL_TOOLTIP", "tooltip.survival.oneMoreSurvival");
        Check(ChallengeMenuCatalog.UnlockTooltipKey(sv[10], true, SurvivalRecs(5, 2)) == "10_SURVIVAL_TOOLTIP", "tooltip.survivalEndless.10Trophies");
        Check(ChallengeMenuCatalog.UnlockTooltipKey(sv[10], true, SurvivalRecs(5, 1)) == string.Empty, "tooltip.survivalEndless.hiddenNone");
        Check(ChallengeMenuCatalog.HighestUnlockedEntryIndex("minigames", false, rec0) == 2 &&
              ChallengeMenuCatalog.HighestUnlockedEntryIndex("minigames", true, mg2) == 4 &&
              ChallengeMenuCatalog.HighestUnlockedEntryIndex("survival", true, SurvivalRecs(5, 5)) == 10 &&
              ChallengeMenuCatalog.HighestUnlockedEntryIndex("survival", true, SurvivalRecs(5, 2)) == 9 &&
              ChallengeMenuCatalog.HighestUnlockedEntryIndex("puzzle", false, rec0) == 10 &&
              ChallengeMenuCatalog.HighestUnlockedEntryIndex("puzzle", true, RecsByIds("P-SP-1", "P-SP-2", "P-SP-3")) == 10,
              "gate.highestUnlockedEntryIndex=" + "2,4,10,9,10,10 (IZ1 is cell 10; IZ2 needs one)");
        // Exhaustive parity with the pre-existing per-mode parity helpers (MiniGameCatalog/SurvivalCatalog).
        var mgParity = true;
        for (var fin = 0; fin < 2; fin++)
        {
            for (var t = 0; t <= 20; t++)
            {
                var dict = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
                for (var k = 0; k < t && k < mg.Count; k++) dict[mg[k].LevelId] = 1;
                for (var i = 0; i < mg.Count; i++)
                {
                    var expected = MiniGameCatalog.MoreTrophiesNeededOriginal(i, fin == 1, t);
                    var actual = ChallengeMenuCatalog.MoreTrophiesNeeded(mg[i], fin == 1, dict);
                    mgParity &= expected == actual;
                }
            }
        }
        Check(mgParity, "gate.parity.MiniGameCatalog.MoreTrophiesNeededOriginal(0..20 trophies, pre/post)");
        var svParity = true;
        var svCatalog = SurvivalCatalog.Entries;
        for (var fin = 0; fin < 2; fin++)
        {
            for (var t = 0; t <= 10; t++)
            {
                var dict = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
                for (var k = 0; k < t; k++)
                {
                    var e = sv[k < 5 ? k : 5 + (k - 5)];
                    dict[e.LevelId] = k < 5 ? 5 : 10;
                }
                for (var i = 0; i < sv.Count; i++)
                {
                    var cat = svCatalog.First(item => item.LevelId == sv[i].LevelId);
                    svParity &= ChallengeMenuCatalog.MoreTrophiesNeeded(sv[i], fin == 1, dict) == SurvivalCatalog.MoreTrophiesNeededOriginal(cat, fin == 1, t);
                    svParity &= ChallengeMenuCatalog.AccomplishmentsNeeded(sv[i], fin == 1, dict) == SurvivalCatalog.AccomplishmentsNeededOriginal(cat, fin == 1, t);
                }
            }
        }
        Check(svParity, "gate.parity.SurvivalCatalog(0..10 trophies, pre/post)");

        // ChallengeRecords round trip in an isolated temp profile file.
        var previous = System.Environment.GetEnvironmentVariable("PVZ_PROFILE_PATH");
        var temp = Path.Combine(Path.GetTempPath(), $"pvz-r165-menu-selftest-{System.Environment.ProcessId}.json");
        try
        {
            System.Environment.SetEnvironmentVariable("PVZ_PROFILE_PATH", temp);
            var profile = UserProfileStore.LoadOrCreate(true, "Tester", "en");
            Check(profile.ChallengeRecords != null && profile.ChallengeRecords.Count == 0, "profile.fresh.challengeRecords.empty");
            Check(profile.AdventureClears == 0, "profile.fresh.adventureClears.empty");
            Check(UserProfileStore.RecordChallenge("MG-WALLNUT_BOWLING", 1, ChallengeRecordUpdate.Add) == 1, "record.add 1");
            Check(UserProfileStore.RecordChallenge("MG-WALLNUT_BOWLING", 1, ChallengeRecordUpdate.Add) == 2, "record.add 2");
            Check(UserProfileStore.RecordChallenge("survival-day", 3, ChallengeRecordUpdate.Maximum) == 3, "record.max 3");
            Check(UserProfileStore.RecordChallenge("survival-day", 5, ChallengeRecordUpdate.Maximum) == 5, "record.max 5");
            Check(UserProfileStore.RecordChallenge("survival-day", 4, ChallengeRecordUpdate.Maximum) == 5, "record.max keeps 5");
            var reloaded = UserProfileStore.LoadOrCreate();
            Check(reloaded.ChallengeRecords.TryGetValue("MG-WALLNUT_BOWLING", out var wins) && wins == 2, "record.reload mini=2");
            Check(reloaded.ChallengeRecords.TryGetValue("survival-day", out var flags) && flags == 5, "record.reload survival=5");
            Check(reloaded.Name == "Tester" && reloaded.Level == 1, "record.reload.otherFields");
            Check(ChallengeMenuCatalog.TrophiesGot("survival", reloaded.ChallengeRecords) == 1, "record.reload.trophy");
            // R165 AdventureClears: an old AdventureFinished=true profile (clears missing/0) is at least 1.
            reloaded.AdventureFinished = true;
            reloaded.AdventureClears = 0;
            UserProfileStore.Save(reloaded);
            var afterFinish = UserProfileStore.LoadOrCreate();
            Check(afterFinish.AdventureClears == 1, "adventureClears.finishedLegacyNormalizedTo1");
            afterFinish.HasNewMiniGame = true;
            afterFinish.HasNewScaryPotter = true;
            afterFinish.HasNewSurvival = true;
            afterFinish.HasNewIZombie = true; // v1.2.1: independent PlayerInfo::mHasNewIZombie
            UserProfileStore.Save(afterFinish);
            var flagsReloaded = UserProfileStore.LoadOrCreate();
            Check(flagsReloaded.HasNewMiniGame && flagsReloaded.HasNewScaryPotter && flagsReloaded.HasNewSurvival &&
                  flagsReloaded.HasNewIZombie,
                "profile.hasNewUnlockFlags.roundtrip (incl HasNewIZombie)");
            // 1051 UpdatePlayerProfileForFinishingLevel 1403-1418: !HasBeatenChallenge before plus
            // the Scary Potter 3 exception (no mHasNewScaryPotter before AdventureFinished).
            Check(ChallengeMenuCatalog.MarksNewScaryPotter("P-SP-1", false, 0) &&
                  ChallengeMenuCatalog.MarksNewScaryPotter("P-SP-2", false, 0) &&
                  ChallengeMenuCatalog.MarksNewScaryPotter("P-SP-4", false, 0),
                "newflag.scaryPotter.preAdventure.firstTwoAndLaterStages");
            Check(!ChallengeMenuCatalog.MarksNewScaryPotter("P-SP-3", false, 0) &&
                  ChallengeMenuCatalog.MarksNewScaryPotter("P-SP-3", true, 0) &&
                  !ChallengeMenuCatalog.MarksNewScaryPotter("P-SP-1", true, 1),
                "newflag.scaryPotter.sp3OnlyBlockedBeforeAdventureAndNotAfterReplay");

            // ---------------- v1.2.1 I, Zombie unlock flag + Puzzle subpage filtering ----------------
            // 1051 LawnApp.cpp 1403-1422: first-time non-endless IZ clear sets mHasNewIZombie;
            // I_ZOMBIE_3 before AdventureFinished is excluded; replays (recordBefore>0) never set it.
            Check(ChallengeMenuCatalog.MarksNewIZombie("izombie-1", false, 0) &&
                  ChallengeMenuCatalog.MarksNewIZombie("izombie-2", false, 0) &&
                  ChallengeMenuCatalog.MarksNewIZombie("izombie-4", false, 0) &&
                  ChallengeMenuCatalog.MarksNewIZombie("izombie-3", true, 0),
                "newflag.izombie.firstClear.iz3OnlyBlockedBeforeAdventure");
            Check(!ChallengeMenuCatalog.MarksNewIZombie("izombie-3", false, 0) &&
                  !ChallengeMenuCatalog.MarksNewIZombie("izombie-1", true, 1) &&
                  !ChallengeMenuCatalog.MarksNewIZombie("izombie-2", false, 2),
                "newflag.izombie.iz3PreAdventure.replay.neverSet");
            Check(!ChallengeMenuCatalog.MarksNewScaryPotter("izombie-3", false, 0) &&
                  ChallengeMenuCatalog.MarksNewScaryPotter("izombie-3", true, 0) &&
                  !ChallengeMenuCatalog.MarksNewScaryPotter("izombie-3", true, 1),
                "newflag.scaryPotter.alsoExcludesIz3BeforeAdventureOnly");
            // 1051 ChallengeScreen::SetUnlockChallengeIndex 214-233 Puzzle subpage filter:
            // Scary Potter -> page 0..9 only, I, Zombie -> page 10..19 only.
            var iz3rec = RecsByIds("izombie-1", "izombie-2", "izombie-3");
            Check(ChallengeMenuCatalog.HighestUnlockedPuzzleIndex(true, false, iz3rec) == 12 &&
                  ChallengeMenuCatalog.HighestUnlockedPuzzleIndex(false, false, iz3rec) == 0,
                "puzzleUnlock.highest.izPreAdventure: iz highest=12; sp subpage ignores iz rows");
            var sp3rec = RecsByIds("P-SP-1", "P-SP-2", "P-SP-3");
            Check(ChallengeMenuCatalog.HighestUnlockedPuzzleIndex(false, true, sp3rec) == 3 &&
                  ChallengeMenuCatalog.HighestUnlockedPuzzleIndex(true, true, sp3rec) == 10 &&
                  ChallengeMenuCatalog.HighestUnlockedPuzzleIndex(false, false, sp3rec) == 2,
                "puzzleUnlock.highest.spOnly: sp highest=3(post)/2(pre); iz subpage never returns a sp cell");
            // ChallengeMenuScreen._Ready -> BeginPendingUnlockAnimation's Puzzle decision.
            flagsReloaded.ChallengeRecords["P-SP-1"] = 1;
            flagsReloaded.ChallengeRecords["P-SP-2"] = 1;
            flagsReloaded.ChallengeRecords["P-SP-3"] = 1;
            flagsReloaded.ChallengeRecords["izombie-1"] = 1;
            flagsReloaded.ChallengeRecords["izombie-2"] = 1;
            flagsReloaded.HasNewScaryPotter = true;
            flagsReloaded.HasNewIZombie = true;
            var tookPuzzle = ChallengeMenuScreen.TryTakePendingPuzzleUnlock(flagsReloaded, true, out var unlockIdx, out var unlockIz);
            Check(tookPuzzle && !unlockIz && unlockIdx == 3 && !flagsReloaded.HasNewScaryPotter && flagsReloaded.HasNewIZombie,
                "puzzleUnlock.take.spFirst: index=3 (SP highest unlocked), SP consumed, IZ kept");
            UserProfileStore.Save(flagsReloaded);
            var afterPuzzleSave = UserProfileStore.LoadOrCreate();
            Check(afterPuzzleSave.HasNewIZombie && !afterPuzzleSave.HasNewScaryPotter,
                "puzzleUnlock.persist.afterSpTake: IZ flag survives save, SP consumed");
            var tookIz = ChallengeMenuScreen.TryTakePendingPuzzleUnlock(afterPuzzleSave, true, out var izUnlockIdx, out var izUnlockFlag);
            Check(tookIz && izUnlockFlag && izUnlockIdx == 12 && izUnlockIdx >= 10 && izUnlockIdx <= 19 &&
                  !afterPuzzleSave.HasNewIZombie,
                "puzzleUnlock.take.izNext: index=12 (IZ subpage highest, izombie-3 row2 col2), IZ consumed");
            UserProfileStore.Save(afterPuzzleSave);
            var afterIzSave = UserProfileStore.LoadOrCreate();
            Check(!afterIzSave.HasNewIZombie && !afterIzSave.HasNewScaryPotter,
                "puzzleUnlock.persist.afterIzTake: both flags false on reload");
            var izOnlyProfile = new UserProfile { Name = "IzOnly", AdventureFinished = true };
            izOnlyProfile.ChallengeRecords["izombie-1"] = 1;
            izOnlyProfile.HasNewIZombie = true;
            var tookIzOnly = ChallengeMenuScreen.TryTakePendingPuzzleUnlock(izOnlyProfile, true, out var izOnlyIdx, out var izOnlyFlag);
            Check(tookIzOnly && izOnlyFlag && izOnlyIdx >= 10 &&
                  izOnlyIdx == ChallengeMenuCatalog.HighestUnlockedPuzzleIndex(true, true, izOnlyProfile.ChallengeRecords),
                $"puzzleUnlock.take.izOnlyHasNewIZombie.index={izOnlyIdx} (IZ row2/3, never SP 0..9)");
            // MarksNewIZombie -> field -> Save -> Load (LevelScene.IZombie.PersistIZombieCompletion path).
            afterIzSave.HasNewIZombie = ChallengeMenuCatalog.MarksNewIZombie("izombie-1", afterIzSave.AdventureFinished, 0);
            UserProfileStore.Save(afterIzSave);
            Check(UserProfileStore.LoadOrCreate().HasNewIZombie, "newflag.izombie.sets.profile.field.persisted");
            afterFinish.AdventureClears = 2;
            UserProfileStore.Save(afterFinish);
            Check(UserProfileStore.LoadOrCreate().AdventureClears == 2, "adventureClears.roundtrip2");
            // Legacy profile JSON without the new properties must normalize to an empty record map
            // and (AdventureFinished=true) at least one clear.
            File.WriteAllText(temp, "{\"Version\":1,\"Current\":\"Old\",\"NextProfileId\":2,\"NextUseSeq\":2,\"Profiles\":[{\"Name\":\"Old\",\"Language\":\"en\",\"Level\":11,\"Unlocks\":[],\"AdventureFinished\":true,\"Id\":1,\"UseSeq\":1}]}");
            var legacy = UserProfileStore.LoadOrCreate();
            Check(legacy.Name == "Old" && legacy.Level == 11 && legacy.ChallengeRecords != null && legacy.ChallengeRecords.Count == 0, "record.legacy.normalizes.empty");
            Check(legacy.AdventureFinished && legacy.AdventureClears == 1, "adventureClears.legacyJsonFinished");
            Check(!legacy.HasNewScaryPotter && !legacy.HasNewIZombie && !legacy.HasNewMiniGame && !legacy.HasNewSurvival,
                "profile.legacyFlags.missingHasNewIZombieDefaultsFalse");

            // ---------------- R166 mode unlock flags / legacy Unlocks tokens ----------------
            var r166Fresh = new UserProfile();
            Check(!r166Fresh.HasUnlockedMinigames && !r166Fresh.HasUnlockedPuzzleMode && !r166Fresh.HasUnlockedSurvivalMode,
                "r166.fresh.flagsAllFalse");
            Check(!ModeUnlockRules.IsModeUnlocked(r166Fresh, ModeUnlockKind.Minigames) &&
                  !ModeUnlockRules.IsModeUnlocked(r166Fresh, ModeUnlockKind.Puzzle) &&
                  !ModeUnlockRules.IsModeUnlocked(r166Fresh, ModeUnlockKind.Survival), "r166.fresh.allLocked");
            r166Fresh.HasUnlockedMinigames = true;
            Check(ModeUnlockRules.IsModeUnlocked(r166Fresh, ModeUnlockKind.Minigames) &&
                  !ModeUnlockRules.IsModeUnlocked(r166Fresh, ModeUnlockKind.Puzzle) &&
                  !ModeUnlockRules.IsModeUnlocked(r166Fresh, ModeUnlockKind.Survival), "r166.flag.minigamesOnly");
            r166Fresh.HasUnlockedPuzzleMode = true;
            Check(ModeUnlockRules.IsModeUnlocked(r166Fresh, ModeUnlockKind.Puzzle) &&
                  !ModeUnlockRules.IsModeUnlocked(r166Fresh, ModeUnlockKind.Survival), "r166.flag.puzzleOnlyAdds");
            r166Fresh.HasUnlockedSurvivalMode = true;
            Check(ModeUnlockRules.IsModeUnlocked(r166Fresh, ModeUnlockKind.Survival), "r166.flag.survival");
            var r166Finished = new UserProfile { AdventureFinished = true };
            Check(ModeUnlockRules.IsModeUnlocked(r166Finished, ModeUnlockKind.Minigames) &&
                  ModeUnlockRules.IsModeUnlocked(r166Finished, ModeUnlockKind.Puzzle) &&
                  ModeUnlockRules.IsModeUnlocked(r166Finished, ModeUnlockKind.Survival), "r166.finished.unlocksAll");
            var r166SeedOnly = new UserProfile { Unlocks = new List<string> { "SUNFLOWER", "SLOT_UPGRADE", "TREE_OF_WISDOM" } };
            Check(!ModeUnlockRules.IsModeUnlocked(r166SeedOnly, ModeUnlockKind.Minigames) &&
                  !ModeUnlockRules.IsModeUnlocked(r166SeedOnly, ModeUnlockKind.Puzzle) &&
                  !ModeUnlockRules.IsModeUnlocked(r166SeedOnly, ModeUnlockKind.Survival), "r166.tokens.ordinarySeedsDoNotUnlock");
            var r166Tokens = new UserProfile { Unlocks = new List<string> { "minigames", "PUZZLE_MODE" } };
            Check(ModeUnlockRules.IsModeUnlocked(r166Tokens, ModeUnlockKind.Minigames) &&
                  ModeUnlockRules.IsModeUnlocked(r166Tokens, ModeUnlockKind.Puzzle) &&
                  !ModeUnlockRules.IsModeUnlocked(r166Tokens, ModeUnlockKind.Survival), "r166.tokens.caseInsensitiveMatch");
            Check(ModeUnlockRules.PromoteLegacyUnlockTokens(r166Tokens) && r166Tokens.HasUnlockedMinigames &&
                  r166Tokens.HasUnlockedPuzzleMode && !r166Tokens.HasUnlockedSurvivalMode, "r166.tokens.promotedToFlags");
            Check(!ModeUnlockRules.PromoteLegacyUnlockTokens(r166Tokens), "r166.tokens.promotionIdempotent");
            File.WriteAllText(temp, "{\"Version\":1,\"Current\":\"Old\",\"NextProfileId\":2,\"NextUseSeq\":2,\"Profiles\":[{\"Name\":\"Old\",\"Language\":\"en\",\"Level\":23,\"Unlocks\":[\"MINIGAMES\",\"SURVIVAL_MODE\"],\"AdventureFinished\":false,\"Id\":1,\"UseSeq\":1}]}");
            var r166TokenLegacy = UserProfileStore.LoadOrCreate();
            Check(r166TokenLegacy.HasUnlockedMinigames && r166TokenLegacy.HasUnlockedSurvivalMode &&
                  !r166TokenLegacy.HasUnlockedPuzzleMode, "r166.legacyJson.tokensPromotedIntoFlags");
            Check(ModeUnlockRules.IsModeUnlocked(r166TokenLegacy, ModeUnlockKind.Minigames) &&
                  ModeUnlockRules.IsModeUnlocked(r166TokenLegacy, ModeUnlockKind.Survival) &&
                  !ModeUnlockRules.IsModeUnlocked(r166TokenLegacy, ModeUnlockKind.Puzzle), "r166.legacyJson.modeLocks");
            UserProfileStore.Save(r166TokenLegacy);
            var r166Reload = UserProfileStore.LoadOrCreate();
            Check(r166Reload.HasUnlockedMinigames && r166Reload.HasUnlockedSurvivalMode &&
                  !r166Reload.HasUnlockedPuzzleMode, "r166.roundtrip.flagPersistence");
            var r166Clone = r166Reload.Clone();
            r166Clone.HasUnlockedMinigames = false;
            Check(r166Reload.HasUnlockedMinigames && !r166Clone.HasUnlockedMinigames && r166Clone.HasUnlockedSurvivalMode,
                "r166.clone.copiesFlagsIndependently");
            Check(ModeUnlockRules.MidwavePresentKind(ModeUnlockRules.MinigamesAdventureIndex) == CoinKind.PresentMinigames &&
                  ModeUnlockRules.MidwavePresentKind(ModeUnlockRules.PuzzleAdventureIndex) == CoinKind.PresentPuzzleMode &&
                  ModeUnlockRules.MidwavePresentKind(21) == null && ModeUnlockRules.MidwavePresentKind(23) == null,
                "r166.present.onlyLevels22and36");
            Check(ModeUnlockRules.KindForPresent(CoinKind.PresentMinigames) == ModeUnlockKind.Minigames &&
                  ModeUnlockRules.KindForPresent(CoinKind.PresentPuzzleMode) == ModeUnlockKind.Puzzle &&
                  ModeUnlockRules.KindForPresent(CoinKind.AwardPresent) == ModeUnlockKind.None, "r166.present.kindMapping");
            Check(CoinRules.IsAwardItem(CoinKind.PresentMinigames) && CoinRules.IsAwardItem(CoinKind.PresentPuzzleMode) &&
                  CoinRules.IsModeUnlockPresent(CoinKind.PresentMinigames) && CoinRules.IsModeUnlockPresent(CoinKind.PresentPuzzleMode) &&
                  !CoinRules.IsModeUnlockPresent(CoinKind.AwardPresent), "r166.present.coinRulesClassification");
        }
        catch (Exception exception)
        {
            Check(false, "record.roundtrip.exception " + exception.Message);
        }
        finally
        {
            System.Environment.SetEnvironmentVariable("PVZ_PROFILE_PATH", previous);
            try { if (File.Exists(temp)) File.Delete(temp); } catch { }
        }

        // ---------------- v1.0.26 trophy tooltip localization (real tables) ----------------
        try
        {
            var enAssets = new StartupAssets();
            enAssets.Validate();
            enAssets.LoadLocalization("en");
            var enLoc = enAssets.Localization;
            Check(enLoc != null && !enLoc.IsChinese &&
                  enLoc.Get("SILVER_SUNFLOWER_TOOLTIP") == "Collect all the trophies in mini-games, puzzle, & survival to get the Gold Sunflower Trophy!" &&
                  enLoc.Get("GOLD_SUNFLOWER_TOOLTIP") == "You've finished \nadventure 1 time!" &&
                  enLoc.Get("GOLD_SUNFLOWER_TOOLTIP_PLURAL") == "You've finished \nadventure {COUNT} times!",
                "trophy.localization.enDefaults");
            var zhAssets = new StartupAssets();
            zhAssets.Validate();
            zhAssets.LoadLocalization("zh-Hans");
            var zhLoc = zhAssets.Localization;
            Check(zhLoc != null && zhLoc.IsChinese &&
                  // v1.1.0 V110-72: CN_V2 LawnStrings raw values carry the original padding space.
                  zhLoc.Get("SILVER_SUNFLOWER_TOOLTIP") == "收集齐所有迷你游戏, 解谜模式和生存模式里的战利品, 将获得金色向日葵! " &&
                  zhLoc.Get("GOLD_SUNFLOWER_TOOLTIP") == "你已经完成1次冒险咯! " &&
                  zhLoc.Get("GOLD_SUNFLOWER_TOOLTIP_PLURAL") == "你已经完成{COUNT} 次冒险！",
                "trophy.localization.zhLawnStrings");
            // v1.0.27 LawnDialog confirmations (port rewatch prompt + 1051 ConfirmQuit / shared buttons).
            Check(enLoc != null && enLoc.Get("CREDITS_REWATCH_HEADER") == "Credits" &&
                  enLoc.Get("CREDITS_REWATCH_BODY") == "Watch the credits again?" &&
                  enLoc.Get("DIALOG_BUTTON_YES") == "YES" && enLoc.Get("DIALOG_BUTTON_NO") == "NO" &&
                  enLoc.Get("DIALOG_BUTTON_OK") == "OK" && enLoc.Get("DIALOG_BUTTON_CANCEL") == "CANCEL" &&
                  enLoc.Get("QUIT_HEADER") == "Quit" && enLoc.Get("QUIT_MESSAGE") == "Are you sure you wish to \nquit the game?" &&
                  enLoc.Get("QUIT_BUTTON") == "Quit", "v127.localization.enConfirmKeys");
            Check(zhLoc != null && zhLoc.Get("CREDITS_REWATCH_HEADER") == "制作人员名单" &&
                  zhLoc.Get("CREDITS_REWATCH_BODY") == "再看一次制作人员名单？" &&
                  zhLoc.Get("DIALOG_BUTTON_YES") == "是" && zhLoc.Get("DIALOG_BUTTON_NO") == "否" &&
                  zhLoc.Get("DIALOG_BUTTON_CANCEL") == "取消" &&
                  zhLoc.Get("QUIT_HEADER") == "退出 " && zhLoc.Get("QUIT_MESSAGE") == "确定要退出游戏吗？" &&
                  zhLoc.Get("QUIT_BUTTON") == "退出游戏", "v127.localization.zhConfirmKeys");
            // v1.1.0 V110-71/72: tracked CnV2StringOverrides (the gitignored cn_shared table cannot be the only fix).
            var overrideDescriptions = 0;
            foreach (var key in CnV2StringOverrides.Values.Keys)
                if (key.EndsWith("_DESCRIPTION", StringComparison.OrdinalIgnoreCase)) overrideDescriptions++;
            Check(CnV2StringOverrides.TotalKeyCount == 203 && CnV2StringOverrides.ContentKeyCount == 119 &&
                  CnV2StringOverrides.PaddingKeyCount == 82 && CnV2StringOverrides.AddedKeyCount == 2 &&
                  overrideDescriptions == 75 && CnV2StringOverrides.Values.Count == 203,
                $"cnv2.override.table203(content119,padding82,added2,desc75) actual={CnV2StringOverrides.Values.Count}/{overrideDescriptions}");
            var oldTable = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["WALL_NUT"] = "坚果",
                ["ADVICE_CLICK_SEED_PACKET"] = "点击拾取种子！",
                ["CRAZY_DAVE_2412"] = "{SHOW_WALLNUT}\n嘿，拿好这个坚果！",
                ["POTATO_MINE"] = "土豆雷",
                ["SUBURBAN_ALMANAC_PLANTS"] = "图鉴——植物",
                ["QUIT_HEADER"] = "退出",
            };
            CnV2StringOverrides.Apply(oldTable);
            Check(oldTable["WALL_NUT"] == "坚果墙" &&
                  oldTable["ADVICE_CLICK_SEED_PACKET"] == "点击拾取种子包！" &&
                  oldTable["CRAZY_DAVE_2412"] == "{SHOW_WALLNUT}\n嘿，拿好这个坚果墙！" &&
                  oldTable["POTATO_MINE"] == "土豆雷 " &&
                  oldTable["SUBURBAN_ALMANAC_PLANTS"] == " 图鉴——植物" &&
                  oldTable["QUIT_HEADER"] == "退出 " &&
                  oldTable.ContainsKey("CREDITS_NAMES2") && oldTable.ContainsKey("TREE_OF_WISDOM_101"),
                "cnv2.override.applyOnOldGeneratedTable");
            // StartupLocalization is the actual startup loader: after its whitelist load + tracked
            // override these non-whitelisted CN_V2 keys must resolve (with raw padding).
            Check(zhLoc != null &&
                  zhLoc.Get("ADVICE_CLICK_SEED_PACKET") == "点击拾取种子包！" &&
                  zhLoc.Get("ADVICE_FILL_IN_WALLNUTS") == "用坚果墙填满所有的外线区域！" &&
                  zhLoc.Get("CRAZY_DAVE_2412") == "{SHOW_WALLNUT}\n嘿，拿好这个坚果墙！" &&
                  zhLoc.Get("CRAZY_DAVE_1520") == "真TMD扫兴啊，伙计！" &&
                  zhLoc.Get("SLOT_MACHINE_SUN_TOOLTIP") == "太阳" &&
                  zhLoc.Get("POTATO_MINE") == "土豆雷 " &&
                  zhLoc.Get("SUBURBAN_ALMANAC_PLANTS") == " 图鉴——植物" &&
                  zhLoc.Get("CREDITS_ROLES1")?.EndsWith("WRITING  背景设计/界面设计/脚本", StringComparison.Ordinal) == true &&
                  zhLoc.Get("TREE_OF_WISDOM_101") is { Length: > 0 },
                "cnv2.override.startupLoader.applied(rawPadding,nonWhitelisted,addedKeys)");
        }
        catch (Exception exception)
        {
            Check(false, "trophy.localization.exception " + exception.Message);
        }

        // ---------------- v1.1.0 V128-48: 1051 ChallengeScreen.cpp 437-467 name split ----------------
        // The source counts std::string bytes, not glyphs: 1 per ASCII char, 2 per GBK CJK glyph
        // in CN_V2 (std::string MBCS build; the English build is ASCII so bytes == chars there).
        // Only the 13-unit threshold + space split exist. No measured width, no CJK character
        // breaking. Measured against CN_V2 reference shots (docs/evidence/v1.0.28/reference/shots):
        //   mg_list.png r0c1 坚果保龄球模式 (14 units, no space) top y=170 vs neighbours y=178
        //   => long-name baseline y+88 (port used to draw y+96 because 7 glyphs < 13);
        //   mg_list.png r2c1 你看， 他们像柱子一样 (21 units) is drawn on two lines;
        //   mg_list.png r3c4 僵王博士的复仇 (14 units, no space) top y=527 vs neighbours y=535;
        //   sv_list.png normal 生存模式：白天 (14 units) top y=202 (neighbours ENDLESS baseline
        //   y+96 would be 210); sv hard/endless names wrapped at their single space (347..372).
        Check(ChallengeMenuCatalog.NameUnitLength("植物僵尸") == 8 &&
              ChallengeMenuCatalog.NameUnitLength("坚果保龄球模式") == 14 &&
              ChallengeMenuCatalog.NameUnitLength("宝石迷阵转转看") == 14 &&
              ChallengeMenuCatalog.NameUnitLength("僵王博士的复仇") == 14 &&
              ChallengeMenuCatalog.NameUnitLength("Survival: Day (Hard)") == 20,
            "nameUnits.gbk2bytesPerCjk(8/14/14/14/20)");
        Check(ChallengeMenuCatalog.NameUnitLength("植物僵尸") < 13 &&
              ChallengeMenuCatalog.NameUnitLength("坚果保龄球模式") >= 13 &&
              ChallengeMenuCatalog.NameUnitLength("植物僵尸植物x") == 13,
            "nameUnits.threshold13(includes6Cjk+ascii=13)");
        Check(ChallengeMenuCatalog.NameLines("Short", false) == ("Short", string.Empty), "nameLines.short<13.unchanged");
        var cnNoSpace7 = "宝石迷阵转转看";
        Check(ChallengeMenuCatalog.NameLines(cnNoSpace7, false) == (cnNoSpace7, string.Empty),
            "nameLines.cn.7glyphsNoSpace(14units).staysOneLineAtY88(noWidthBreak)");
        Check(ChallengeMenuCatalog.NameLines("你看， 他们像柱子一样", false) == ("你看，", "他们像柱子一样"),
            "nameLines.cn.mgList.r2c1.spaceFallback(21units,halfPos9>space6)");
        Check(ChallengeMenuCatalog.NameLines("你能把 它 挖出来吗？", false) == ("你能把 它", "挖出来吗？"),
            "nameLines.cn.secondSpaceAtHalfPos9Wins");
        var cnDayHard = ChallengeMenuStrings.Get("SURVIVAL_DAY_HARD", true);
        Check(cnDayHard == "生存模式：白天 (困难)" && ChallengeMenuCatalog.NameUnitLength(cnDayHard) == 21 &&
              ChallengeMenuCatalog.NameLines(cnDayHard, true) == ("生存模式：白天", "(困难)") ,
            "nameLines.cn.survival.hard.splitsAtSpace(14)afterHalfPos7");
        var cnDayEndless = ChallengeMenuStrings.Get("SURVIVAL_DAY_ENDLESS", true);
        Check(cnDayEndless == "生存模式：白天 (无尽的)" && ChallengeMenuCatalog.NameUnitLength(cnDayEndless) == 23 &&
              ChallengeMenuCatalog.NameLines(cnDayEndless, true) == ("生存模式：白天", "(无尽的)") ,
            "nameLines.cn.survival.endless.splitsAtSpace(14)");
        var cnNoSpace = "生存模式困难无空格测试名称";
        Check(ChallengeMenuCatalog.NameUnitLength(cnNoSpace) >= 13 && !cnNoSpace.Contains(' ') &&
              ChallengeMenuCatalog.NameLines(cnNoSpace, true) == (cnNoSpace, string.Empty),
            "nameLines.cn.longNoSpace.staysOneLine(noWidthBreak)");
        var enHard = ChallengeMenuStrings.Get("SURVIVAL_DAY_HARD", false);
        Check(enHard == "Survival: Day (Hard)" && ChallengeMenuCatalog.NameLines(enHard, true) == ("Survival:", "Day (Hard)") ,
            "nameLines.en.survival.hard.splitsAtSpaceAfter7(9)");
        var enNoSpace = "Supercalifragilistic";
        Check(ChallengeMenuCatalog.NameLines(enNoSpace, false) == (enNoSpace, string.Empty),
            "nameLines.en.longNoSpace.staysOneLine");
        // 13 units exactly: halfPos=5; first space at>=5 wins, earlier spaces are fallback only.
        Check(ChallengeMenuCatalog.NameLines("ab cd efghijk", false) == ("ab cd", "efghijk"),
            "nameLines.len13.spaceAtHalfPos5");
        Check(ChallengeMenuCatalog.NameLines("abcdef ghijkl", false) == ("abcdef", "ghijkl"),
            "nameLines.len13.spaceAt6");
        // Survival-enabled halfPos=7: space at 4 ignored when a later space exists; with no space
        // at/after 7 the first space (index 4) is used as fallback.
        Check(ChallengeMenuCatalog.NameLines("abcd efgh ijkl", true) == ("abcd efgh", "ijkl") &&
              ChallengeMenuCatalog.NameLines("abcd efghijklmn", true) == ("abcd", "efghijklmn"),
            "nameLines.survival.halfPos7.laterOrFallbackFirst");
        Check(ChallengeMenuCatalog.NameLines("", true) == (string.Empty, string.Empty), "nameLines.empty");

        // ---------------- v1.2.4 v1124-title-overlap: 51 challenge titles vs the progress meter ----------------
        LevelTitleLayoutSelfTest.Run(Check);

        GD.Print($"R165_MENU_SELFTEST pass={s_pass} fail={s_fail}");
        return s_fail == 0 ? 0 : 1;
    }

    private static Dictionary<string, int> RecsByIds(params string[] levelIds)
    {
        var d = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var id in levelIds) d[id] = 1;
        return d;
    }

    private static Dictionary<string, int> SurvivalRecs(int normalTrophies, int hardTrophies)
    {
        var d = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var sv = ChallengeMenuCatalog.EntriesFor(ChallengeMenuCatalog.PageSurvival);
        for (var i = 0; i < normalTrophies && i < 5; i++) d[sv[i].LevelId] = 5;
        for (var i = 0; i < hardTrophies && i < 5; i++) d[sv[5 + i].LevelId] = 10;
        return d;
    }

    private static Dictionary<string, int> MiniGameRecs(int trophies)
    {
        var d = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var mg = ChallengeMenuCatalog.EntriesFor(ChallengeMenuCatalog.PageMinigames);
        for (var i = 0; i < trophies && i < mg.Count; i++) d[mg[i].LevelId] = 1;
        return d;
    }

    private static string GateString(string page, bool adventureFinished, IReadOnlyDictionary<string, int>? records)
    {
        var chars = new List<char>();
        foreach (var entry in ChallengeMenuCatalog.EntriesFor(page))
        {
            chars.Add(ChallengeMenuCatalog.GateFor(entry, adventureFinished, records) switch
            {
                ChallengeGate.Unlocked => 'U',
                ChallengeGate.NeedsOneTrophy => 'L',
                _ => 'B',
            });
        }
        return new string(chars.ToArray());
    }
}
