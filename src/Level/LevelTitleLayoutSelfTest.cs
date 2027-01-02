using System;
using System.IO;
using Godot;
using PVZGodotZP.UI.Menus;
using PVZGodotZP.UI.Startup;

namespace PVZGodotZP.Level;

/// <summary>v1.2.4 v1124-title-overlap headless geometry gate, invoked from ChallengeMenuSelfTest
/// (the existing --challenge-selftest). Uses the shipped fonts (CN cn36 = gdi42 font3 at 1/2 with
/// cell_w; EN HouseofTerror16 fill page) and the 1051 challenge display names for all 51
/// non-adventure levels (20 MiniGames + 11 Survival + 10 Scary Potter + 10 I, Zombie), asserting
/// the right-aligned title ink never touches the progress meter (FlagMeter frame at x>=600) and
/// stays inside the 800x600 screen, with and without the meter, in EN and CN_V2 (zh-Hans).</summary>
public static class LevelTitleLayoutSelfTest
{
    public static void Run(Action<bool, string> check)
    {
        check(LevelTitleLayout.RightAligned(false) && !LevelTitleLayout.RightAligned(true),
            "titleOverlap.rightAlignedOnlyNonAdventure");
        check(LevelTitleLayout.RightX(false) == 780f && LevelTitleLayout.RightX(true) == 593f &&
              LevelTitleLayout.MeterFrameRect == new Rect2(600f, 575f, 158f, 27f),
            "titleOverlap.anchor.noMeter=780.meter=593.frame=(600,575,158,27)");
        check(LevelTitleLayout.EndlessStreak(0, 0) == 0 && LevelTitleLayout.EndlessStreak(0, 500) == 1 &&
              LevelTitleLayout.EndlessStreak(1, 0) == 1 && LevelTitleLayout.EndlessStreak(11, 0) == 11 &&
              LevelTitleLayout.EndlessStreak(11, 500) == 12,
            "titleOverlap.endlessStreak.stagePlusFade+1");
        check(LevelTitleLayout.EndlessTitle("NAME", 0, 0, "{STREAK} streak") == "NAME" &&
              LevelTitleLayout.EndlessTitle("NAME", 1, 0, "{STREAK} streak") == "NAME - 1 streak" &&
              LevelTitleLayout.EndlessTitle("NAME", 0, 500, "{STREAK} streak") == "NAME - 1 streak" &&
              LevelTitleLayout.EndlessTitle("NAME", 11, 0, "{STREAK} streak") == "NAME - 11 streak",
            "titleOverlap.endlessTitle.suffixOnlyWhenStreak>0");

        check(LevelTitleLayout.FlagsTitle("NAME", 0, "1 flag", "{COUNT} flags", "{FLAGS} completed") == "NAME" &&
              LevelTitleLayout.FlagsTitle("NAME", 1, "1 flag", "{COUNT} flags", "{FLAGS} completed") == "NAME - 1 flag completed" &&
              LevelTitleLayout.FlagsTitle("NAME", 3, "1 flag", "{COUNT} flags", "{FLAGS} completed") == "NAME - 3 flags completed" &&
              LevelTitleLayout.FlagsTitle("生存模式：白天", 0, "1轮", "{COUNT}轮", "{FLAGS}完成") == "生存模式：白天" &&
              LevelTitleLayout.FlagsTitle("生存模式：白天", 1, "1轮", "{COUNT}轮", "{FLAGS}完成") == "生存模式：白天 - 1轮完成" &&
              LevelTitleLayout.FlagsTitle("生存模式：白天", 12, "1轮", "{COUNT}轮", "{FLAGS}完成") == "生存模式：白天 - 12轮完成",
            "titleOverlap.flagsTitle.suffixOnlyWhenCompleted>0");

        StartupAssets? assets = null;
        MenuFont? zhFont = null;
        MenuFont? enFont = null;
        try
        {
            assets = new StartupAssets();
            if (assets.Validate())
            {
                assets.LoadLocalization("zh-Hans");
                zhFont = assets.Font("cn36");
                var root = assets.RootPath;
                var fnt = Path.Combine(root, "fonts", "HouseofTerror16.fnt");
                var fill = Path.Combine(root, "fonts", "HouseofTerror16_fill_page.png");
                if (File.Exists(fnt) && File.Exists(fill))
                {
                    var menu = new MenuAssets(root);
                    enFont = MenuFont.Load(fnt, menu,
                        c => new Color(1f, 1f, 1f, Math.Max(c.R, Math.Max(c.G, c.B))), fill);
                }
            }
        }
        catch (Exception exception)
        {
            GD.PushWarning($"LEVEL title overlap selftest: font load failed ({exception.Message})");
        }
        check(zhFont != null && enFont != null,
            $"titleOverlap.fonts.cn36={zhFont?.Name ?? "-"} enHouseofTerror16Fill={enFont?.Name ?? "-"}");
        if (zhFont == null || enFont == null)
            return;

        var pages = new[] { ChallengeMenuCatalog.PageMinigames, ChallengeMenuCatalog.PageSurvival, ChallengeMenuCatalog.PagePuzzle };
        var total = 0; var missingNames = 0; var overlapFailures = 0; var screenFailures = 0;
        foreach (var page in pages)
        {
            var entries = ChallengeMenuCatalog.EntriesFor(page);
            for (var i = 0; i < entries.Count; i++)
            {
                var entry = entries[i];
                total++;
                foreach (var chinese in new[] { false, true })
                {
                    var lang = chinese ? "zh" : "en";
                    var has = ChallengeMenuStrings.Has(entry.NameKey, chinese);
                    var name = ChallengeMenuStrings.Get(entry.NameKey, chinese, string.Empty);
                    if (!has || string.IsNullOrEmpty(name))
                    {
                        missingNames++;
                        check(false, $"titleOverlap.nameMissing.{page}.{i}.{lang}=[{entry.NameKey}]=[{name}]");
                        continue;
                    }
                    var font = chinese ? zhFont : enFont;
                    for (var m = 0; m < 2; m++)
                    {
                        var meter = m == 1;
                        var ink = LevelTitleLayout.InkRect(font, name, chinese, meter);
                        var fits = LevelTitleLayout.FitsScreen(ink, chinese, meter);
                        var clear = !meter || (!LevelTitleLayout.OverlapsMeter(ink) && ink.End.X < 600f);
                        if (!clear) overlapFailures++;
                        if (!fits) screenFailures++;
                        check(fits && clear,
                            $"titleOverlap.{page}.{i}.{entry.LevelId}.{lang}.meter{(meter ? 1 : 0)} :: x={ink.Position.X:0.0}..{ink.End.X:0.0} y={ink.Position.Y:0.0}..{ink.End.Y:0.0} [{name}]");
                    }
                }
            }
        }
        check(total == 51, $"titleOverlap.levels.all51={total}");
        check(missingNames == 0, $"titleOverlap.nameMissing=0 (failures={missingNames})");
        check(overlapFailures == 0, $"titleOverlap.overlaps=0 (failures={overlapFailures})");
        check(screenFailures == 0, $"titleOverlap.screenFailures=0 (failures={screenFailures})");

        // Survival / Last Stand with completed flags>0 (1051 Board.cpp 6813-6832): the appended
        // suffix must stay clear of the meter too, for 1 flag and for 12 flags (two digits).
        foreach (var chinese in new[] { false, true })
        {
            var lang = chinese ? "zh" : "en";
            var font = chinese ? zhFont : enFont;
            var oneFlag = chinese ? "1轮" : "1 flag";
            var countFlags = chinese ? "{COUNT}轮" : "{COUNT} flags";
            var completed = chinese ? "{FLAGS}完成" : "{FLAGS} completed";
            foreach (var (label, key) in new[] { ("survival", "SURVIVAL_DAY_HARD"), ("lastStand", "LAST_STAND") })
            {
                var baseName = ChallengeMenuStrings.Get(key, chinese, string.Empty);
                foreach (var flags in new[] { 1, 12 })
                {
                    var text = LevelTitleLayout.FlagsTitle(baseName, flags, oneFlag, countFlags, completed);
                    for (var m = 0; m < 2; m++)
                    {
                        var meter = m == 1;
                        var ink = LevelTitleLayout.InkRect(font, text, chinese, meter);
                        var ok = LevelTitleLayout.FitsScreen(ink, chinese, meter) &&
                                 (!meter || (!LevelTitleLayout.OverlapsMeter(ink) && ink.End.X < 600f));
                        check(ok,
                            $"titleOverlap.flags.{label}.{lang}.{flags}.meter{(meter ? 1 : 0)} :: x={ink.Position.X:0.0}..{ink.End.X:0.0} y={ink.Position.Y:0.0}..{ink.End.Y:0.0} [{text}]");
                    }
                }
            }
        }

        // Endless I, Zombie and Endless Scary Potter: real localised names + ENDLESS_STREAK
        // template, streak 0 / 1 / 12 / (stage 0 + fade counter +1), CN and EN, both anchors.
        foreach (var chinese in new[] { false, true })
        {
            var lang = chinese ? "zh" : "en";
            var font = chinese ? zhFont : enFont;
            var streakTemplate = chinese ? "连胜： {STREAK} " : "{STREAK} streak";
            foreach (var item in new[] { ("iz", "I_ZOMBIE_ENDLESS"), ("sp", "SCARY_POTTER_ENDLESS") })
            {
                var name = ChallengeMenuStrings.Get(item.Item2, chinese, string.Empty);
                var has = ChallengeMenuStrings.Has(item.Item2, chinese);
                check(has && name.Length > 0, $"titleOverlap.{item.Item1}Endless.{lang}.name=[{name}]");
                var s0 = LevelTitleLayout.EndlessTitle(name, 0, 0, streakTemplate);
                var s1 = LevelTitleLayout.EndlessTitle(name, 1, 0, streakTemplate);
                var sf = LevelTitleLayout.EndlessTitle(name, 0, 500, streakTemplate);
                var s12 = LevelTitleLayout.EndlessTitle(name, 12, 0, streakTemplate);
                check(s0 == name && !s0.Contains(" - "),
                    $"titleOverlap.{item.Item1}Endless.{lang}.streak0.noSuffix=[{s0}]");
                check(s1 == name + " - " + streakTemplate.Replace("{STREAK}", "1") &&
                      sf == name + " - " + streakTemplate.Replace("{STREAK}", "1") &&
                      s12 == name + " - " + streakTemplate.Replace("{STREAK}", "12"),
                    $"titleOverlap.{item.Item1}Endless.{lang}.streak1/12+fade=[{s12}]");
                foreach (var text in new[] { s0, s1, sf, s12 })
                {
                    for (var m = 0; m < 2; m++)
                    {
                        var meter = m == 1;
                        var ink = LevelTitleLayout.InkRect(font, text, chinese, meter);
                        var ok = LevelTitleLayout.FitsScreen(ink, chinese, meter) &&
                                 (!meter || (!LevelTitleLayout.OverlapsMeter(ink) && ink.End.X < 600f));
                        check(ok,
                            $"titleOverlap.{item.Item1}Endless.{lang}.{(meter ? "meter" : "nometer")}.len{text.Length} :: x={ink.Position.X:0.0}..{ink.End.X:0.0} y={ink.Position.Y:0.0}..{ink.End.Y:0.0} [{text}]");
                    }
                }
            }
        }
    }
}
