using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.UI.Menus;

namespace PVZGodotZP.Level;

/// <summary>v1.3.0 v130-price-display (r95): every seed-packet price shows the real price data.
/// 1051 anchors: SeedPacket::Draw 618 aCost = mBoard->GetCurrentPlantCost(mPacketType,
/// mImitaterType) -> grayness 651 & DrawSeedPacket(..., aDrawCost, true /*theUseCurrentCost*/);
/// DrawSeedPacket 537-554: when mBoard && PlantUsesAcceleratedPricing(aSeedType) [aSeedType is
/// the copied target for an Imitater packet, lines 268-272] theUseCurrentCost ? "%d" %
/// GetCurrentPlantCost(theSeedType, theImitaterType) : "%d+" % GetCost(aSeedType, theImitaterType),
/// else "%d" % Plant::GetCost(aSeedType, theImitaterType). Board.cpp 9785-9799:
/// PlantUsesAcceleratedPricing = Plant::IsUpgrade(seed) && IsSurvivalEndless(mode);
/// GetCurrentPlantCost = Plant::GetCost(theSeedType, theImitaterType) + (accelerated ?
/// CountPlantByType(theSeedType) * 50 : 0). 1051 non-battle callers (SeedChooserScreen 363/402/413,
/// ImitaterDialog 90, AwardScreen 199-200, AlmanacDialog 292) all pass drawCost=true,
/// theUseCurrentCost=false; the battle seed bank passes true. Board::Plant 3884 charges
/// GetCurrentPlantCost(GetSeedTypeInCursor()) where an Imitater cursor yields the copied target
/// seed, so an Imitater copy of an upgrade plant in Survival Endless is charged the target
/// current cost while its packet keeps GetCurrentPlantCost(SEED_IMITATER, target) = target base
/// (the original 1051 asymmetry; GetPlantingCost vs GetCurrentPlantCost). Assertions below pin:
/// the runtime pricing helpers, the battle seed-bank override (CardHudState.Cost ==
/// GetCurrentPlantCost(card)), the "+" form for theUseCurrentCost=false callers, the grayness
/// threshold at the current cost, live PlantDef.Cost data edits reflected in display + charge in
/// the same frame, Imitater target-base rules, IZ/Beghouled/Zombiquarium data costs, and the CN
/// cn12-plus-Pico129 "+" glyph fallback metrics.</summary>
public partial class LevelScene
{
    private void RunPriceDisplayV130SelfTests()
    {
        var renderer = _packetRenderer;
        var catalog = renderer.CardCatalog;
        var data = _data;
        void Expect(string name, bool ok, string detail = "")
        {
            Check(ok ? "v1130 price display: " + name : "v1130 price display: " + name + " | " + detail, ok);
        }
        int PlantCost(string seedId)
        {
            for (var i = 0; i < data.Plants.Count; i++)
                if (string.Equals(data.Plants[i].Id, seedId, StringComparison.OrdinalIgnoreCase)) return data.Plants[i].Cost;
            return -1;
        }
        int StyleGray(bool inBattle, int sun, int? cost)
        {
            return SeedPacketPresentation.BattleStyle(inBattle, sun, cost, false, 0, 0, drawCost: true).Grayness;
        }

        // ---------- A. data integrity: IZ / Beghouled / Zombiquarium costs unchanged ----------
        var izRows = new (string Id, int Cost)[]
        {
            ("ZOMBIE", 50), ("CONEHEAD_ZOMBIE", 75), ("BUCKETHEAD_ZOMBIE", 125), ("POLE_VAULTING_ZOMBIE", 75),
            ("SCREEN_DOOR_ZOMBIE", 100), ("FOOTBALL_ZOMBIE", 175), ("DANCING_ZOMBIE", 350), ("ZOMBONI", 175),
            ("BALLOON_ZOMBIE", 150), ("DIGGER_ZOMBIE", 125), ("POGO_ZOMBIE", 200), ("BUNGEE_ZOMBIE", 125),
            ("LADDER_ZOMBIE", 150), ("GARGANTUAR", 300), ("IMP", 50),
        };
        var izOk = izRows.Length == 15;
        var izDetail = "";
        foreach (var row in izRows)
        {
            var gameOk = IZombieRules.Seeds.TryGetValue(row.Id, out var seed) && seed.Cost == row.Cost;
            var cardOk = catalog.TryGet(row.Id, out var id) && id.Cost == row.Cost;
            var text = renderer.ResolveDisplayCostText(row.Id, "", null, false);
            if (!gameOk || !cardOk || text != SeedPacketLayout.CostText(row.Cost))
            {
                izOk = false;
                izDetail += row.Id + ":" + gameOk + "/" + cardOk + "/" + text + " ";
            }
        }
        Expect("IZ 15 zombie card costs unchanged = IZombieRules.Seeds = cards.json identities = 1051 Plant::GetCost (50/75/125/75/100/175/350/175/150/125/200/125/150/300/50); price text = data, no plus", izOk, izDetail);
        var customOk =
            renderer.ResolveDisplayCostText("REPEATER", "", 1000, false) == "1000" &&
            renderer.ResolveDisplayCostText("FUME_SHROOM", "", 500, false) == "500" &&
            renderer.ResolveDisplayCostText("TALL_NUT", "", 250, false) == "250" &&
            renderer.ResolveDisplayCostText("BEGHOULED_SHUFFLE", "", 100, false) == "100" &&
            renderer.ResolveDisplayCostText("BEGHOULED_CRATER", "", 200, false) == "200" &&
            renderer.ResolveDisplayCostText("ZOMBIQUARIUM_SNORKEL", "", ZombiquariumSimulation.SnorkelCost, false) == "100" &&
            renderer.ResolveDisplayCostText("ZOMBIQUARIUM_TROPHY", "", ZombiquariumSimulation.TrophyCost, false) == "1000" &&
            ZombiquariumSimulation.SnorkelCost == 100 && ZombiquariumSimulation.TrophyCost == 1000;
        Expect("custom-priced packets keep their charged value via displayCostOverride: Beghouled 1000/500/250/100/200, Zombiquarium 100/1000; override text never falls back to adventure PlantDef.Cost", customOk);
        var megaGatling = renderer.ResolveDisplayCostText("GATLING_PEA", "", null, false);
        var winter = renderer.ResolveDisplayCostText("WINTER_MELON", "", null, false);
        Expect("renderer base price reads live plants.json: GATLING_PEA 250, WINTER_MELON 200 (no board/plus -> plain digits)", megaGatling == "250" && winter == "200" && PlantCost("GATLING_PEA") == 250 && PlantCost("WINTER_MELON") == 200, megaGatling + "/" + winter);

        // ---------- B. current 1-1 adventure runtime: non-endless never accelerates ----------
        var rt = _runtime!;
        // The headless 1-1 selftest may not have reached Battle yet, so use packet fixtures with
        // the exact BattleCardState shape AddBattleCard creates (Cost = live PlantDef.Cost).
        var advCard = new BattleCardState { Slot = 0, CardId = "PEASHOOTER", SeedId = "PEASHOOTER", Cost = 100, ShowPrice = true };
        var advUpgrade = new BattleCardState { Slot = 1, CardId = "GATLING_PEA", SeedId = "GATLING_PEA", Cost = 250, ShowPrice = true };
        var advBase = renderer.FindCost(advCard.SeedId) ?? -1;
        var advOk = !rt.SurvivalIsEndless && rt.GetCurrentPlantCost(advCard) == rt.GetPlantingCost(advCard) &&
            rt.GetCurrentPlantCost(advCard) == advBase && rt.GetCurrentPlantCost(advUpgrade) == rt.GetPlantingCost(advUpgrade) &&
            rt.GetCurrentPlantCost(advUpgrade) == 250 &&
            renderer.ResolveDisplayCostText(advCard.SeedId, "", rt.GetCurrentPlantCost(advCard), false) == SeedPacketLayout.CostText(advBase) &&
            !rt.PacketUsesAcceleratedPricing("GATLING_PEA") &&
            renderer.ResolveDisplayCostText("GATLING_PEA", "", null, rt.PacketUsesAcceleratedPricing("GATLING_PEA")) == "250" &&
            rt.GetCurrentPlantCost("GATLING_PEA") == 250 && rt.GetCurrentPlantCost("WINTER_MELON") == 200 &&
            rt.GetCurrentPlantCost("PEASHOOTER") == 100;
        Expect("adventure 1-1 (non-endless): battle card GetCurrentPlantCost(card) == GetPlantingCost(card) == live PlantDef.Cost; upgrade seeds stay base 250/200; PacketUsesAcceleratedPricing false -> no plus", advOk,
            advCard == null ? "no battle card" : advCard.SeedId + " cost=" + rt.GetCurrentPlantCost(advCard) + " base=" + advBase);

        // ---------- C. Survival Endless live runtime ----------
        var savedSelection = _chooserSelection.ToList();
        var savedPolicy = _chooserPolicyOverride;
        var beforeLevel = _levelId;
        try
        {
            GargV1123LoadLevel("survival-endless");
            // 1051 ImitaterDialog only offers target seeds 0..<SEED_GATLINGPEA, so the real
            // Imitater card here copies a normal seed; the upgrade-target pricing rule is
            // checked below with the pure helper / a BattleCardState fixture.
            var selected = new[] { "GATLING_PEA", "REPEATER", "IMITATER", "PEASHOOTER", "SUNFLOWER", "WALL_NUT" };
            _chooserSelection.Clear();
            _chooserSelection.AddRange(selected);
            _chooserPolicyOverride = "";
            RebuildActorsAndRuntime();
            var srt = _runtime!;
            srt.AutoDemo = false;
            srt.SeekTo(srt.IntroEndTick);
            SettleChooserForTest();
            var chooserOk = srt.Phase == LevelPhase.Chooser && srt.SurvivalIsEndless;
            srt.ConfirmChooser(selected, "WALL_NUT");
            var guard = 0;
            while (srt.Phase != LevelPhase.Battle && guard++ < 200000) srt.Step();
            var gatling = srt.BattleCards.FirstOrDefault(c => c.SeedId == "GATLING_PEA");
            var repeater = srt.BattleCards.FirstOrDefault(c => c.SeedId == "REPEATER");
            var imit = srt.BattleCards.FirstOrDefault(c => c.SeedId == "IMITATER");
            var peashooter = srt.BattleCards.FirstOrDefault(c => c.SeedId == "PEASHOOTER");
            var setupOk = chooserOk && srt.Phase == LevelPhase.Battle && gatling != null && repeater != null && imit != null && peashooter != null && imit.ImitaterTargetId == "WALL_NUT";
            Expect("survival-endless runtime fixture: SurvivalIsEndless, chooser confirmed with GATLING_PEA/REPEATER/IMITATER(target WALL_NUT)/PEASHOOTER/SUNFLOWER/WALL_NUT, reached Battle", setupOk,
                $"chooser={chooserOk} phase={srt.Phase} endless={srt.SurvivalIsEndless} cards=[{string.Join(",", srt.BattleCards.Select(c => c.SeedId + ":" + c.ImitaterTargetId))}]");
            if (setupOk)
            {
                // Huge sun so planting always succeeds; refresh-ready cards.
                GargV1123SetField(srt, "_battleSun", 100000);
                foreach (var c in srt.BattleCards) c.CooldownTicks = 0;
                var c0 = srt.GetCurrentPlantCost(gatling!);
                var p0 = srt.GetPlantingCost(gatling!);
                var count0 = srt.CountLivePlantsBySeed("GATLING_PEA");
                var sunBefore1 = srt.SpendableSun;
                foreach (var c in srt.BattleCards) c.CooldownTicks = 0; // seeding cooldown refreshed after WasPlanted
                var rep1 = srt.TryPlant(repeater!.Slot, 2, 0);
                foreach (var c in srt.BattleCards) c.CooldownTicks = 0;
                var gat1 = rep1 && srt.TryPlant(gatling!.Slot, 2, 0);
                var sunAfter1 = srt.SpendableSun;
                var count1 = srt.CountLivePlantsBySeed("GATLING_PEA");
                var c1 = srt.GetCurrentPlantCost(gatling!);
                var p1 = srt.GetPlantingCost(gatling!);
                foreach (var c in srt.BattleCards) c.CooldownTicks = 0;
                var rep2 = srt.TryPlant(repeater!.Slot, 3, 0);
                var sunBefore2 = srt.SpendableSun;
                foreach (var c in srt.BattleCards) c.CooldownTicks = 0;
                var gat2 = rep2 && srt.TryPlant(gatling!.Slot, 3, 0);
                var sunAfter2 = srt.SpendableSun;
                var count2 = srt.CountLivePlantsBySeed("GATLING_PEA");
                var c2 = srt.GetCurrentPlantCost(gatling!);
                var p2 = srt.GetPlantingCost(gatling!);
                GD.Print($"V1130 price: endless planted GATLING_PEA {count0}->{count1}->{count2} cost {c0}/{c1}/{c2} planting {p0}/{p1}/{p2} sun1 {sunBefore1}->{sunAfter1} sun2 {sunBefore2}->{sunAfter2} planted={rep1}/{gat1}/{rep2}/{gat2}");
                Expect("survival endless upgrade GATLING_PEA (base 250): planted 0/1/2 -> GetCurrentPlantCost(card) 250/300/350 and GetPlantingCost(card) 250/300/350 (same source, +50 per living upgrade plant)", setupOk && count0 == 0 && count1 == 1 && count2 == 2 && c0 == 250 && c1 == 300 && c2 == 350 && p0 == c0 && p1 == c1 && p2 == c2,
                    $"counts={count0}/{count1}/{count2} cost={c0}/{c1}/{c2} planting={p0}/{p1}/{p2} planted={rep1}/{gat1}/{rep2}/{gat2}");
                Expect("survival endless charge (TryPlant sun deduction) == GetPlantingCost == GetCurrentPlantCost: REPEATER 200 + GATLING_PEA 250 first, then (one GATLING alive) second GATLING_PEA 300", sunBefore1 - sunAfter1 == 200 + 250 && sunBefore2 - sunAfter2 == 300,
                    $"sunDelta1={sunBefore1 - sunAfter1} sunDelta2={sunBefore2 - sunAfter2}");
                // The battle seed bank CardHudState is the display source: Cost == GetCurrentPlantCost(card) -> text "350".
                var hudStates = CurrentCardHudStates();
                var hudGatling = hudStates.FirstOrDefault(s => s.SeedId == "GATLING_PEA");
                var bankText = hudGatling.SeedId != null
                    ? renderer.ResolveDisplayCostText("GATLING_PEA", "", hudGatling.Cost, false)
                    : "";
                var grayAt250 = StyleGray(true, 250, hudGatling.SeedId != null ? hudGatling.Cost : null);
                var grayAt349 = StyleGray(true, 349, hudGatling.SeedId != null ? hudGatling.Cost : null);
                var grayAt350 = StyleGray(true, 350, hudGatling.SeedId != null ? hudGatling.Cost : null);
                Expect("battle seed bank display: CardHudState.Cost == GetCurrentPlantCost(card)==350; price text with displayCostOverride = '350' (no plus); grayness threshold at current price: sun 250/349 -> 128, sun 350 -> 255", hudGatling.SeedId != null && hudGatling.Cost == c2 && bankText == "350" && grayAt250 == 128 && grayAt349 == 128 && grayAt350 == 255,
                    $"hud={(hudGatling.SeedId != null ? hudGatling.Cost : -1)} text={bankText} gray={grayAt250}/{grayAt349}/{grayAt350}");
                // Real Imitater card copies WALL_NUT (ImitaterDialog target range 0..39): target base 50,
                // not accelerated; and a BattleCardState fixture for the 1051 DrawSeedPacket
                // upgrade-target rule (Imitater->GATLING_PEA, unreachable through the real dialog but
                // implemented by 1051 SeedPacket.cpp 268-272/540): packet/bank current price = target
                // base 250 (never +50), chooser theUseCurrentCost=false = "250+", while 1051
                // Board::Plant charges the copied target current cost (GetPlantingCost = 350).
                var imitCost = srt.GetCurrentPlantCost(imit!);
                var imitPlanting = srt.GetPlantingCost(imit!);
                var imitTargetPlus = srt.PacketUsesAcceleratedPricing("IMITATER", "GATLING_PEA");
                var imitChooserText = renderer.ResolveDisplayCostText("IMITATER", "GATLING_PEA", null, imitTargetPlus);
                var imitBankText = renderer.ResolveDisplayCostText("IMITATER", "GATLING_PEA", 250, false);
                var imitRealChooser = renderer.ResolveDisplayCostText("IMITATER", "WALL_NUT", null, srt.PacketUsesAcceleratedPricing("IMITATER", "WALL_NUT"));
                var imitUpgradeFixture = new BattleCardState { Slot = 91, CardId = "IMITATER", SeedId = "IMITATER", ImitaterTargetId = "GATLING_PEA", Cost = 250, ShowPrice = true };
                var imitFixtureCur = srt.GetCurrentPlantCost(imitUpgradeFixture);
                var imitFixtureCharge = srt.GetPlantingCost(imitUpgradeFixture);
                Expect("Imitater: real card target WALL_NUT -> GetCurrentPlantCost==GetPlantingCost==50, chooser '50' no plus; 1051 upgrade-target rule (fixture IMITATER->GATLING_PEA): packet price 250 (target base, no +50) / bank text '250', chooser '250+', Board::Plant charge 350 (1051 asymmetry)", imitCost == 50 && imitPlanting == 50 && imitRealChooser == "50" && !srt.PacketUsesAcceleratedPricing("IMITATER", "WALL_NUT") && imitTargetPlus && imitChooserText == "250+" && imitBankText == "250" && imitFixtureCur == 250 && imitFixtureCharge == 350,
                    $"real={imitCost}/{imitPlanting}/{imitRealChooser} targetPlus={imitTargetPlus} chooser='{imitChooserText}' bank='{imitBankText}' fixture={imitFixtureCur}/{imitFixtureCharge}");
                // Chooser (theUseCurrentCost=false) forms: upgrade seeds show base+"+" in endless; non-upgrade/no-endless never "+".
                var chooserG = renderer.ResolveDisplayCostText("GATLING_PEA", "", null, srt.PacketUsesAcceleratedPricing("GATLING_PEA"));
                var chooserW = renderer.ResolveDisplayCostText("WINTER_MELON", "", null, srt.PacketUsesAcceleratedPricing("WINTER_MELON"));
                var chooserP = renderer.ResolveDisplayCostText("PEASHOOTER", "", null, srt.PacketUsesAcceleratedPricing("PEASHOOTER"));
                Expect("chooser/award/almanac theUseCurrentCost=false form in Survival Endless: GATLING_PEA '250+', WINTER_MELON '200+' (upgrade seeds), PEASHOOTER '100' (no plus)", chooserG == "250+" && chooserW == "200+" && chooserP == "100" && srt.PacketUsesAcceleratedPricing("GATLING_PEA") && srt.PacketUsesAcceleratedPricing("WINTER_MELON") && !srt.PacketUsesAcceleratedPricing("PEASHOOTER"),
                    $"G='{chooserG}' W='{chooserW}' P='{chooserP}'");
                // Non-upgrade plants are never accelerated even in endless: plant 2 peashooters, price stays 100.
                var pea0 = srt.GetCurrentPlantCost(peashooter!);
                foreach (var c in srt.BattleCards) c.CooldownTicks = 0;
                var peaA = srt.TryPlant(peashooter!.Slot, 4, 0);
                foreach (var c in srt.BattleCards) c.CooldownTicks = 0;
                srt.TryPlant(peashooter!.Slot, 5, 0);
                var peaCount = srt.CountLivePlantsBySeed("PEASHOOTER");
                var pea1 = srt.GetCurrentPlantCost(peashooter!);
                var peaPlanting = srt.GetPlantingCost(peashooter!);
                Expect("non-upgrade PEASHOOTER in Survival Endless with 2 planted: stays 100 (GetCurrentPlantCost == GetPlantingCost == base), no plus", pea0 == 100 && peaA && peaCount >= 2 && pea1 == 100 && peaPlanting == 100 && !srt.PacketUsesAcceleratedPricing("PEASHOOTER"),
                    $"pea0={pea0} planted={peaA} count={peaCount} pea1={pea1} planting={peaPlanting}");
                // ---------- D. simulated live data edit: display + charge + card-find follow in the same frame ----------
                var gatlingPlant = data.Plants.First(p => p.Id == "GATLING_PEA");
                var savedCost = gatlingPlant.Cost;
                try
                {
                    gatlingPlant.Cost = 777;
                    var liveCur = srt.GetCurrentPlantCost(gatling!);          // 777 + 50*2 = 877
                    var livePlanting = srt.GetPlantingCost(gatling!);          // same 877
                    var liveFind = renderer.FindCost("GATLING_PEA");           // 777
                    var liveBankText = renderer.ResolveDisplayCostText("GATLING_PEA", "", liveCur, false); // "877"
                    var liveChooser = renderer.ResolveDisplayCostText("GATLING_PEA", "", null, srt.PacketUsesAcceleratedPricing("GATLING_PEA")); // "777+"
                    var livePre = srt.GetCurrentPlantCost("GATLING_PEA");      // 877 (1051 string overload)
                    var liveHud = CurrentCardHudStates().FirstOrDefault(s => s.SeedId == "GATLING_PEA"); // 877
                    var liveImit = srt.GetCurrentPlantCost(imit!);             // WALL_NUT target base 50 (not the edited seed)
                    var liveImitUpgradeCur = srt.GetCurrentPlantCost(imitUpgradeFixture); // Imitater->GATLING_PEA live base 777
                    var liveImitUpgradeCharge = srt.GetPlantingCost(imitUpgradeFixture); // target current 777+50*2 = 877
                    Expect("live data edit (PlantDef.Cost 250->777) same frame: GetCurrentPlantCost(card)==GetPlantingCost(card)==877 (777+50*2), pre-battle string overload==877, CardHudState.Cost==877, bank text '877', chooser text '777+', FindCost==777, WALL_NUT Imitater stays 50, fixture Imitater->GATLING_PEA current 777 / charge 877", liveCur == 877 && livePlanting == 877 && liveFind == 777 && liveBankText == "877" && liveChooser == "777+" && livePre == 877 && liveHud.SeedId != null && liveHud.Cost == 877 && liveImit == 50 && liveImitUpgradeCur == 777 && liveImitUpgradeCharge == 877,
                        $"cur={liveCur} planting={livePlanting} find={liveFind} bank='{liveBankText}' chooser='{liveChooser}' pre={livePre} hud={(liveHud.SeedId != null ? liveHud.Cost : -1)} imit={liveImit}");
                }
                finally
                {
                    gatlingPlant.Cost = savedCost;
                }
                var restored = srt.GetCurrentPlantCost(gatling!) == 350 && renderer.FindCost("GATLING_PEA") == 250 && renderer.ResolveDisplayCostText("GATLING_PEA", "", null, true) == "250+";
                Expect("after restoring PlantDef.Cost: GetCurrentPlantCost(card)==350, FindCost==250, chooser text '250+'", restored);
                // ---------- E. CN / EN price "+" glyph metrics ----------
                var cnFont = _assets.Font("cn12");
                var pico = _assets.Font("Pico129");
                var cnCoversPlus = cnFont?.Covers("+") ?? true;
                var picoHasPlus = false;
                MenuFont.GlyphMetrics picoPlus = default;
                if (pico != null) picoHasPlus = pico.TryGetGlyph('+', out picoPlus);
                var digitAdvanceCn = cnFont != null ? CnV2FontText.Measure(cnFont, "250", 1f) : -1f;
                var plusAdvance = picoHasPlus ? Math.Max(1, picoPlus.XAdvance - 1) : -1;
                var cnOriginX = SeedPacketLayout.CostOriginX(0f, digitAdvanceCn + plusAdvance, 1f);
                var enAdvance = pico != null ? pico.Measure("250+", 1f) : -1f;
                var enOriginX = SeedPacketLayout.CostOriginX(0f, enAdvance, 1f);
                var cnDigitGlyphW = cnFont != null && cnFont.TryGetGlyph('2', out var cnTwo) ? Math.Max(1, cnTwo.XAdvance - 1) : -1;
                GD.Print($"V1130 fonts: cn12 coversPlus={cnCoversPlus} picoPlus={picoHasPlus} picoPlusAdvance={plusAdvance} cnDigitCellW={cnDigitGlyphW} cnDigits={digitAdvanceCn} cnOriginX={cnOriginX} enMeasure250+={enAdvance} enOriginX={enOriginX}");
                Expect("CN_V2 cn12 price face has NO '+' glyph (U+002B absent); 1051 Pico129 '+' exists with cell_w 6 == cn12 digit cell_w 6; mixed '250+' advance 18+6=24 -> right anchor origin x+8 (right edge x+32); EN Pico129 '250+' measure 28 -> origin x+4", !cnCoversPlus && picoHasPlus && plusAdvance == 6 && cnDigitGlyphW == 6 && digitAdvanceCn == 18f && cnOriginX == 8f && enAdvance == 28f && enOriginX == 4f,
                    $"cnPlus={cnCoversPlus} pico={picoHasPlus} plusAdv={plusAdvance} cellW={cnDigitGlyphW} cnAdv={digitAdvanceCn} cnOrigin={cnOriginX} enAdv={enAdvance} enOrigin={enOriginX}");
            }
        }
        catch (Exception exception)
        {
            Expect("survival-endless fixture ran without exception", false, exception.GetType().Name + ": " + exception.Message);
            GD.PrintErr("V1130 price selftest EX " + exception);
        }
        finally
        {
            _chooserSelection.Clear();
            _chooserSelection.AddRange(savedSelection);
            _chooserPolicyOverride = savedPolicy;
            GargV1123LoadLevel(beforeLevel);
        }
    }
}
