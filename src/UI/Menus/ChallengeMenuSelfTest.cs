using System;
using System.Collections.Generic;
using System.IO;
using Godot;
using PVZGodotZP.Core;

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
        Check(pz.Count == 10, "puzzle.entries=10");
        Check(sv.Count == 11, "survival.entries=11");
        Check(ChallengeMenuCatalog.NormalizePage("minigames") == "minigames", "page.normalize.minigames");
        Check(ChallengeMenuCatalog.NormalizePage("puzzle") == "puzzle", "page.normalize.puzzle");
        Check(ChallengeMenuCatalog.NormalizePage("survival") == "survival", "page.normalize.survival");

        var playableMg = new List<string>();
        var playableIdx = new List<int>();
        for (var i = 0; i < mg.Count; i++)
        {
            if (!mg[i].Playable) continue;
            playableMg.Add(mg[i].LevelId);
            playableIdx.Add(i);
            Check(ChallengeMenuCatalog.TileRect(mg[i]) == new Rect2(38f + mg[i].Col * 155f, 93f + mg[i].Row * 119f, 104f, 115f),
                $"minigames.tile{i}.rect");
        }
        Check(string.Join(",", playableMg) == "MG-WALLNUT_BOWLING,MG-LITTLE_TROUBLE,MG-WHACK_A_ZOMBIE", "minigames.playable.ids");
        Check(string.Join(",", playableIdx) == "1,9,14", "minigames.playable.pageIndex");
        Check(mg[0].IsPlaceholder && mg[2].IsPlaceholder && mg[19].IsPlaceholder, "minigames.placeholders.notPlayable");
        Check(mg[1].NameKey == "WALL_NUT_BOWLING" && mg[9].NameKey == "LITTLE_TROUBLE" && mg[14].NameKey == "WHACK_A_ZOMBIE", "minigames.playable.nameKeys");
        Check(mg[1].IconIndex == 6 && mg[9].IconIndex == 12 && mg[14].IconIndex == 16 && mg[19].IconIndex == 19, "minigames.iconCels");
        Check(mg[14].Row == 2 && mg[14].Col == 4 && mg[9].Row == 1 && mg[9].Col == 4, "minigames.rowsCols");

        var pzAllPlayable = true; var pzIcons = true;
        for (var i = 0; i < pz.Count; i++)
        {
            pzAllPlayable &= pz[i].Playable && !pz[i].IsPlaceholder;
            pzIcons &= pz[i].IconIndex == 10;
            Check(pz[i].Row == i / 5 && pz[i].Col == i % 5, $"puzzle.tile{i}.rowCol");
            Check(ChallengeMenuCatalog.TileRect(pz[i]) == new Rect2(38f + (i % 5) * 155f, 93f + (i / 5) * 119f, 104f, 115f), $"puzzle.tile{i}.rect");
        }
        Check(pzAllPlayable, "puzzle.all10.playable");
        Check(pzIcons, "puzzle.icon10");
        Check(pz[0].LevelId == "P-SP-1" && pz[8].LevelId == "P-SP-9" && pz[9].LevelId == "P-SP-ENDLESS", "puzzle.levelIds");
        Check(pz[9].IsEndless && !pz[8].IsEndless && pz[9].NameKey == "SCARY_POTTER_ENDLESS", "puzzle.endlessCell");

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
        Check(ChallengeMenuStrings.Get("WALL_NUT_BOWLING", false) == "Wall-nut Bowling" && ChallengeMenuStrings.Get("WALL_NUT_BOWLING", true) == "坚果保龄球模式", "wallnut.name");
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
        Check(ChallengeMenuCatalog.IsBeaten(sv[0], 5) && !ChallengeMenuCatalog.IsBeaten(sv[0], 4), "beaten.normal.flags5");
        Check(ChallengeMenuCatalog.IsBeaten(sv[5], 10) && !ChallengeMenuCatalog.IsBeaten(sv[5], 9), "beaten.hard.flags10");
        Check(!ChallengeMenuCatalog.IsBeaten(sv[10], 999) && !ChallengeMenuCatalog.IsBeaten(pz[9], 999), "beaten.endless.neverTrophy");
        Check(!ChallengeMenuCatalog.IsBeaten(mg[0], 999), "beaten.placeholder.neverTrophy");
        Check(ChallengeMenuCatalog.RecordText(pz[9], 7, false) == "7 flags" && ChallengeMenuCatalog.RecordText(pz[9], 1, false) == "1 flag", "recordText.spEndless.en");
        Check(ChallengeMenuCatalog.RecordText(pz[9], 7, true) == "7轮", "recordText.spEndless.cn");
        Check(ChallengeMenuCatalog.RecordText(sv[10], 12, false) == "Longest\nStreak: 12", "recordText.survivalEndless.en");
        Check(ChallengeMenuCatalog.RecordText(sv[10], 12, true) == "最长连胜： 12", "recordText.survivalEndless.cn");
        Check(ChallengeMenuCatalog.RecordText(sv[0], 5, false) == string.Empty, "recordText.normal.none");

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
            afterFinish.AdventureClears = 2;
            UserProfileStore.Save(afterFinish);
            Check(UserProfileStore.LoadOrCreate().AdventureClears == 2, "adventureClears.roundtrip2");
            // Legacy profile JSON without the new properties must normalize to an empty record map
            // and (AdventureFinished=true) at least one clear.
            File.WriteAllText(temp, "{\"Version\":1,\"Current\":\"Old\",\"NextProfileId\":2,\"NextUseSeq\":2,\"Profiles\":[{\"Name\":\"Old\",\"Language\":\"en\",\"Level\":11,\"Unlocks\":[],\"AdventureFinished\":true,\"Id\":1,\"UseSeq\":1}]}");
            var legacy = UserProfileStore.LoadOrCreate();
            Check(legacy.Name == "Old" && legacy.Level == 11 && legacy.ChallengeRecords != null && legacy.ChallengeRecords.Count == 0, "record.legacy.normalizes.empty");
            Check(legacy.AdventureFinished && legacy.AdventureClears == 1, "adventureClears.legacyJsonFinished");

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

        GD.Print($"R165_MENU_SELFTEST pass={s_pass} fail={s_fail}");
        return s_fail == 0 ? 0 : 1;
    }
}
