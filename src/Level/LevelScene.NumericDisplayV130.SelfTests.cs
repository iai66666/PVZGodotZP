using System;
using System.Collections.Generic;
using System.Globalization;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.UI.Menus;

namespace PVZGodotZP.Level;

/// <summary>v1.3.0 v130-numeric-display: display text must be computed from the same runtime
/// constant/data that drives the win/charge logic (no display-side copy). Covers:
///   * Beghouled progress denominator = LevelRuntime.BeghouledWinningScore; intro bank sun =
///     the level plan's StartingSun (MiniGameCatalog.BEGHOULED 0);
///   * Zombiquarium progress denominator / {SCORE} advice = ZombiquariumSimulation.WinningScore;
///   * Slot progress denominator = LevelRuntime.SlotMachineWinningScore (single runtime const);
///   * I,Zombie progress denominator = IZombieRules.BrainCount;
///   * Almanac cost/recharge = live runtime PlantDef (plants.json / GameData.Plants), with a
///     simulated plants.json edit followed by the Almanac stats, while the almanac.json copy is
///     still 49/49 equal to the runtime rows today.
/// Runs at the end of the clean 1-1 selftest; pure checks only, never mutates the live runtime/data.</summary>
public partial class LevelScene
{
    private void RunNumericDisplayV130SelfTests()
    {
        void Expect(string name, bool ok, string detail = "")
        {
            Check(ok ? "v1.3.0 numeric display: " + name : "v1.3.0 numeric display: " + name + " | " + detail, ok);
        }

        // ---------- A. progress/price-adjacent display text reads the runtime constant ----------
        var beghouledScore = 73;
        var beghouledWord = "比赛";
        var beghouledExpected = beghouledScore.ToString(CultureInfo.InvariantCulture) + " / " +
            LevelRuntime.BeghouledWinningScore.ToString(CultureInfo.InvariantCulture) + " " + beghouledWord;
        var beghouledText = BeghouledProgressText(beghouledScore, beghouledWord);
        var beghouledWinText = BeghouledProgressText(LevelRuntime.BeghouledWinningScore, "Matches");
        Expect("Beghouled progress text denominator = LevelRuntime.BeghouledWinningScore (same const as score cap/almost-there/progress width); 73/比赛 -> " + beghouledExpected,
            beghouledText == beghouledExpected &&
            beghouledWinText == LevelRuntime.BeghouledWinningScore.ToString(CultureInfo.InvariantCulture) + " / " +
                LevelRuntime.BeghouledWinningScore.ToString(CultureInfo.InvariantCulture) + " Matches",
            beghouledText + " | " + beghouledWinText);
        Expect("Beghouled intro bank sun = the level plan StartingSun (MiniGameCatalog.BEGHOULED sets 0), not a display literal",
            BeghouledStartingSunText(0) == "0" && BeghouledStartingSunText(237) == "237" &&
            BeghouledStartingSunText(_plan.StartingSun) == _plan.StartingSun.ToString(CultureInfo.InvariantCulture),
            BeghouledStartingSunText(_plan.StartingSun));

        var winningScore = ZombiquariumSimulation.WinningScore;
        var winningText = winningScore.ToString(CultureInfo.InvariantCulture);
        Expect("Zombiquarium progress label denominator = ZombiquariumSimulation.WinningScore, clamped 0..WinningScore; also 50/太阳 and over-cap",
            ZombiquariumScene.ProgressMeterText(50, "太阳") == "50 / " + winningText + " 太阳" &&
            ZombiquariumScene.ProgressMeterText(winningScore + 500, "sun") == winningText + " / " + winningText + " sun" &&
            ZombiquariumScene.ProgressMeterText(-7, "SUN") == "0 / " + winningText + " SUN",
            ZombiquariumScene.ProgressMeterText(50, "太阳"));
        Expect("Zombiquarium {SCORE} advice token = ZombiquariumSimulation.WinningScore",
            ZombiquariumScene.ResolveAdviceScore("Get {SCORE} sun to pass the level") == "Get " + winningText + " sun to pass the level" &&
            ZombiquariumScene.ResolveAdviceScore("Almost there!") == "Almost there!",
            ZombiquariumScene.ResolveAdviceScore("Get {SCORE} sun to pass the level"));

        var slotMax = LevelRuntime.SlotMachineWinningScore;
        var slotMaxText = slotMax.ToString(CultureInfo.InvariantCulture);
        Expect("Slot progress label denominator = LevelRuntime.SlotMachineWinningScore (CN compact 50/2000 太阳, EN 50 / 2000 SUN, clamp includes the same constant)",
            SlotMachineProgressText(50, "太阳", compactSlash: true) == "50/" + slotMaxText + " 太阳" &&
            SlotMachineProgressText(50, "SUN", compactSlash: false) == "50 / " + slotMaxText + " SUN" &&
            SlotMachineProgressText(slotMax + 77, "SUN", compactSlash: false) == slotMaxText + " / " + slotMaxText + " SUN",
            SlotMachineProgressText(50, "太阳", compactSlash: true) + " | " +
                SlotMachineProgressText(slotMax + 77, "SUN", compactSlash: false));

        var brainCountText = IZombieRules.BrainCount.ToString(CultureInfo.InvariantCulture);
        Expect("I,Zombie progress label denominator = IZombieRules.BrainCount (3/5 brains, 5/5 脑子)",
            IZombieProgressText(3, "brains") == "3 / " + brainCountText + " brains" &&
            IZombieProgressText(IZombieRules.BrainCount, "脑子") == brainCountText + " / " + brainCountText + " 脑子",
            IZombieProgressText(3, "brains"));

        // ---------- B. Almanac Cost/Recharge reads the live runtime PlantDef ----------
        var runtimePlants = _data.Plants;
        var almanacPlants = AlmanacCatalog.Embedded.Plants;
        var parityOk = runtimePlants.Count == 49 && almanacPlants.Count == 49;
        var parityDetail = "runtime=" + runtimePlants.Count + " almanac=" + almanacPlants.Count + " ";
        var statsOk = true;
        foreach (var almanacPlant in almanacPlants)
        {
            PlantDef? runtimePlant = null;
            for (var i = 0; i < runtimePlants.Count; i++)
            {
                if (string.Equals(runtimePlants[i].Id, almanacPlant.Id, StringComparison.OrdinalIgnoreCase))
                {
                    runtimePlant = runtimePlants[i];
                    break;
                }
            }
            if (runtimePlant == null)
            {
                parityOk = false;
                statsOk = false;
                parityDetail += almanacPlant.Id + ":missing;";
                continue;
            }
            if (almanacPlant.Cost != runtimePlant.Cost || almanacPlant.RechargeTicks != runtimePlant.RechargeTicks)
            {
                parityOk = false;
                parityDetail += almanacPlant.Id + ":copy=" + almanacPlant.Cost + "/" + almanacPlant.RechargeTicks +
                    " runtime=" + runtimePlant.Cost + "/" + runtimePlant.RechargeTicks + ";";
            }
            var stats = AlmanacOverlay.RuntimePlantStats(almanacPlant, runtimePlants);
            if (stats.Cost != runtimePlant.Cost || stats.RechargeTicks != runtimePlant.RechargeTicks)
            {
                statsOk = false;
                parityDetail += almanacPlant.Id + ":stats=" + stats.Cost + "/" + stats.RechargeTicks + ";";
            }
        }
        Expect("Almanac Cost/Recharge stats = live runtime PlantDef for all 49; almanac.json copy is still 49/49 equal to plants.json today",
            parityOk && statsOk, parityDetail);

        var peashooterAlmanac = almanacPlants.Find(p => string.Equals(p.Id, "PEASHOOTER", StringComparison.OrdinalIgnoreCase));
        var modifiedRuntime = new List<PlantDef>
        {
            new() { SeedIndex = 0, Id = "PEASHOOTER", Cost = 777, RechargeTicks = 123 },
        };
        var modifiedStats = peashooterAlmanac == null ? default : AlmanacOverlay.RuntimePlantStats(peashooterAlmanac, modifiedRuntime);
        Expect("simulated plants.json edit (PEASHOOTER 100/750 -> 777/123) is followed by the Almanac Cost/Recharge stats; the almanac.json copy no longer wins",
            peashooterAlmanac != null && peashooterAlmanac.Cost == 100 && peashooterAlmanac.RechargeTicks == 750 &&
            modifiedStats.Cost == 777 && modifiedStats.RechargeTicks == 123,
            peashooterAlmanac == null ? "PEASHOOTER missing" : "copy=" + peashooterAlmanac.Cost + "/" + peashooterAlmanac.RechargeTicks +
                " stats=" + modifiedStats.Cost + "/" + modifiedStats.RechargeTicks);
        var fallbackStats = peashooterAlmanac == null ? default : AlmanacOverlay.RuntimePlantStats(peashooterAlmanac, new List<PlantDef>());
        Expect("Almanac stats falls back to the almanac.json row only when the runtime PlantDef row is absent (100/750)",
            peashooterAlmanac != null && fallbackStats.Cost == 100 && fallbackStats.RechargeTicks == 750,
            peashooterAlmanac == null ? "PEASHOOTER missing" : "fallback=" + fallbackStats.Cost + "/" + fallbackStats.RechargeTicks);
    }
}
