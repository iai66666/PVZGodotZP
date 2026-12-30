using System;
using System.Collections.Generic;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.UI.Menus;

namespace PVZGodotZP.Level;

public sealed partial class LevelScene
{
    /// <summary>v1.0.28 r165-minigame assertions (M02/M05/M10/M12/M14/M22-M31 codified; UI flows are
    /// verified separately by the 1x Gallery/Award/Zombiquarium/WnbSlot probes).</summary>
    private void RunMiniGameV128SelfTests()
    {
        // M05: EN 1.0.0.1051 gArtChallengeStarFruit (Challenge.cpp 279-286) is 13 cells, no (col1,row2).
        Check("v128 M05 Seeing Stars targets = 13 EN1051 cells (no col1,row2)",
            SeeingStarsRules.TargetCount == 13 && SeeingStarsRules.Cells.Count == 13 &&
            !SeeingStarsRules.IsTargetCell(1, 2) && SeeingStarsRules.IsTargetCell(2, 2) && SeeingStarsRules.IsTargetCell(6, 4));
        // M10/M12: GOT_TROPHY AwardScreen name line + description rule (>17 challenge-page trophies).
        var trophy17 = MiniGameChallengeRules.BuildAwardReward(MiniGameChallengeRules.Trophy, 17);
        var trophy18 = MiniGameChallengeRules.BuildAwardReward(MiniGameChallengeRules.Trophy, 18);
        var trophyUnlock = MiniGameChallengeRules.BuildAwardReward(MiniGameChallengeRules.Trophy);
        Check("v128 M10/M12 trophy reward: TROPHY name + <=17 CHALLENGE_UNLOCKED / >17 GET_MORE_TROPHIES",
            trophy17.EffectiveAwardNameKey == "TROPHY" && trophy17.AwardDescriptionKey == "CHALLENGE_UNLOCKED" &&
            trophy18.AwardDescriptionKey == "GET_MORE_TROPHIES" && trophyUnlock.AwardDescriptionKey == "CHALLENGE_UNLOCKED");
        // M14: gold sunflower AwardScreen art = cel1 centre (325,65) @0.6 -> top-left (277.9,-15.7).
        var gold = MiniGameChallengeRules.BuildAwardReward(MiniGameChallengeRules.GoldSunflower);
        Check("v128 M14 gold AwardScreen art geometry = (277.9,-15.7)@0.6 + GoldSunflower title/name/desc",
            gold.AwardArtX is float gx && gold.AwardArtY is float gy && Math.Abs(gx - 277.9f) < 0.01f && Math.Abs(gy + 15.7f) < 0.01f &&
            Math.Abs(gold.EffectiveAwardArtScale - 0.6f) < 0.001f && gold.AwardArt == "Sunflower_trophy_gold.png" &&
            gold.EffectiveAwardTitleKey == "BEAT_GAME_MESSAGE1" && gold.EffectiveAwardNameKey == "GOLD_SUNFLOWER_TROPHY" &&
            gold.EffectiveAwardDescriptionKey == "BEAT_GAME_MESSAGE2");
        // M13: wave-clear 48th stays gold; Challenge::SpawnLevelAward drops a plain trophy (AwardScreen converts).
        Check("v128 M13 award kinds: wave-clear 48th gold, SpawnLevelAward 48th trophy (screen converts)",
            MiniGameChallengeRules.SelectAwardKind(false, 47) == MiniGameChallengeRules.GoldSunflower &&
            MiniGameChallengeRules.SelectChallengeSpawnAwardKind(false) == MiniGameChallengeRules.Trophy &&
            MiniGameChallengeRules.SelectAwardKind(true, 47) == MiniGameChallengeRules.MoneyBag);
        // M23: menu=HUD CN_V2 name table used by LevelScene.DrawLevelLabel.
        Check("v128 M23 CN_V2 HUD/menu name: WALL_NUT_BOWLING = 坚果保龄球模式",
            ChallengeMenuStrings.Get("WALL_NUT_BOWLING", true) == "坚果保龄球模式" &&
            ChallengeMenuStrings.Get("WALL_NUT_BOWLING_EXTREME", true) == "坚果保龄球 2" &&
            ChallengeMenuStrings.Get("WHACK_A_ZOMBIE", true) == "捶僵尸");
        // M01: conveyor mNumPackets=10 -> GetSeedBankExtraWidth=153 -> shovel x=609.
        Check("v128 M01 conveyor shovel x = 456 + 153 = 609 (1051 GetSeedBankExtraWidth 10 packets)",
            SeedBankExtraWidth(10) == 153 && ShovelBankX + SeedBankExtraWidth(10) == 609f &&
            SeedBankExtraWidth(6) == 0 && SeedBankExtraWidth(7) == 60 && SeedBankExtraWidth(8) == 76 &&
            SeedBankExtraWidth(9) == 112);
        // M26-M31: CN_V2 UI overrides in LevelLocalization (only active in Chinese).
        if (_loc.IsChinese)
        {
            Check("v128 M22-M31 CN_V2 UI overrides (Slots/Beghouled/CHOMPER/umbrella/advice/names)",
                _loc.Text("MATCHES", "") == "比赛" &&
                _loc.Text("WALL_NUT_BOWLING", "") == "坚果保龄球模式" &&
                _loc.Text("SLOT_MACHINE_PULL_TOOLTIP", "") == "花费25点阳光拉动拉霸" &&
                _loc.Text("SLOT_MACHINE_SUN_TOOLTIP", "") == "太阳" &&
                _loc.Text("BEGHOULED_TALLNUT_UPGRADE_TOOLTIP", "") == "将所有的坚果墙升为高坚果" &&
                _loc.Text("CHOMPER", "") == "大嘴花" &&
                _loc.Text("UMBRELLA_LEAF_TOOLTIP", "") == "保护邻近的植物, 免受蹦极僵尸和投石车僵尸的攻击" &&
                _loc.Text("ADVICE_CLICK_SEED_PACKET", "") == "点击拾取种子包！" &&
                _loc.Text("ADVICE_NOT_PASSED_LINE", "") == "在红线的左边才能放坚果墙" &&
                _loc.Text("GIANT_WALLNUT", "") == "巨大坚果墙");
        }
    }
}
