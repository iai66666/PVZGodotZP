using System.Text.Json;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>r67 CrazyDave rules/data gates: strings/voice/animation selection + per-level scripts.</summary>
public class DaveRulesR67Tests
{
    private static GameData Data => GameDataLoader.LoadEmbedded();

    private static readonly int[] RequiredKeys =
    {
        201, 202, 203, 204, 205, 206, 207, 401, 402, 403, 404, 405, 406,
        1401, 1402, 1501, 1502, 1503, 1510, 1511, 1520, 1551, 1552, 1553, 1560, 1570,
        2400, 2401, 2402, 2403, 2404, 2405, 2406, 2410, 2411, 2412, 2413, 2414, 2415,
    };

    private static string FindUpward(string relative)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        for (var i = 0; i < 12 && dir != null; i++, dir = dir.Parent)
        {
            var hit = Path.Combine(dir.FullName, relative);
            if (File.Exists(hit)) return hit;
        }
        throw new FileNotFoundException(relative);
    }

    private static Dictionary<string, string> LoadStrings(string relative)
    {
        var path = FindUpward(relative);
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var p in doc.RootElement.EnumerateObject())
            if (p.Value.ValueKind == JsonValueKind.String)
                result[p.Name] = p.Value.GetString() ?? "";
        return result;
    }

    [Fact]
    public void AllDaveKeys_ExistInEnglishAndChinese_WithOriginalMarkers()
    {
        var en = LoadStrings(Path.Combine("assets_local", "generated", "startup_slice", "text", "LawnStrings_en.json"));
        var cn = LoadStrings(Path.Combine("assets_local", "generated", "startup_slice", "locale", "cn_shared", "strings", "LawnStrings.json"));
        foreach (var index in RequiredKeys)
        {
            var key = DaveRules.KeyFor(index);
            Assert.True(en.TryGetValue(key, out var e) && !string.IsNullOrWhiteSpace(e), "EN " + key);
            Assert.True(cn.TryGetValue(key, out var c) && !string.IsNullOrWhiteSpace(c), "CN " + key);
            // the historical CN file swallowed the next key into 1552/2411/2413; repaired data
            // must never contain an embedded [CRAZY_DAVE_n] header.
            Assert.DoesNotContain("[CRAZY_DAVE_", c);
            Assert.DoesNotContain("[CRAZY_DAVE_", e);
        }
        Assert.Equal("LET THE DIGGING COMMENCE!{MOUTH_SMALL_OH} {SCREAM}", en["CRAZY_DAVE_2406"]);
        Assert.Equal("开始挖吧！{MOUTH_SMALL_OH} {SCREAM}", cn["CRAZY_DAVE_2406"]);
        Assert.Equal("我们去玩保龄球！{MOUTH_SMALL_SMILE}", cn["CRAZY_DAVE_2411"]);
        Assert.Contains("{SHOW_WALLNUT}", cn["CRAZY_DAVE_2412"]);
        Assert.Contains("{SHAKE}", cn["CRAZY_DAVE_2414"]);
        Assert.Equal(175, en.Keys.Count(k => k.Length > 0 && char.IsDigit(k[^1]) && k.StartsWith("CRAZY_DAVE_", StringComparison.Ordinal)));
        Assert.Equal(175, cn.Keys.Count(k => k.Length > 0 && char.IsDigit(k[^1]) && k.StartsWith("CRAZY_DAVE_", StringComparison.Ordinal)));
        foreach (var advice in new[] { "ADVICE_PLANT_SUNFLOWER4", "ADVICE_PLANT_SUNFLOWER5", "ADVICE_CLICK_SHOVEL", "ADVICE_CLICK_PLANT", "ADVICE_KEEP_DIGGING", "UPGRADE_DIALOG_BODY", "DIALOG_BUTTON_YES", "DIALOG_BUTTON_NO" })
        {
            Assert.True(en.ContainsKey(advice) && !string.IsNullOrWhiteSpace(en[advice]), "EN " + advice);
            Assert.True(cn.ContainsKey(advice) && !string.IsNullOrWhiteSpace(cn[advice]), "CN " + advice);
        }
    }

    [Fact]
    public void Classify_MatchesOriginalTagPriority_AndEnglishBytes()
    {
        var s405 = DaveRules.Classify("{SHOW_HAMMER}And instead of a shovel, it's a mallet.", false);
        Assert.Equal(("anim_talk_handing", "hammer", DaveVoiceFamily.Long), (s405.Animation, s405.HandProp, s405.Voice!.Value));
        Assert.True(s405.Handing);
        var s406 = DaveRules.Classify("And instead of ME, it's YOU! {MOUTH_BIG_SMILE} {SCREAM}", false);
        Assert.Equal(("anim_smalltalk", DaveVoiceFamily.Scream), (s406.Animation, s406.Voice!.Value));
        Assert.Equal("IMAGE_REANIM_CRAZYDAVE_MOUTH1", DaveRules.MouthSymbol("And instead of ME, it's YOU! {MOUTH_BIG_SMILE} {SCREAM}"));
        var wallnut = DaveRules.Classify("{SHOW_WALLNUT}HERE, TAKE THIS WALL-NUT!!", false);
        Assert.Equal(("anim_talk_handing", "wallnut", DaveVoiceFamily.Scream2), (wallnut.Animation, wallnut.HandProp, wallnut.Voice!.Value));
        var shake = DaveRules.Classify("{SHAKE}Because I'm CRAAAZY!!!!!{MOUTH_BIG_SMILE}", false);
        Assert.Equal(("anim_crazy", DaveVoiceFamily.Crazy, true), (shake.Animation, shake.Voice!.Value, shake.Shake));
        Assert.Equal("IMAGE_REANIM_CRAZYDAVE_MOUTH1", DaveRules.MouthSymbol("{SHAKE}Because I'm CRAAAZY!!!!!{MOUTH_BIG_SMILE}"));
        var scream2 = DaveRules.Classify("x {SCREAM2}", false);
        Assert.Equal(("anim_mediumtalk", DaveVoiceFamily.Scream2), (scream2.Animation, scream2.Voice!.Value));
        var noClick = DaveRules.Classify("{NO_CLICK}How's that sound?", false);
        Assert.True(noClick.NoClick);
        var noSound = DaveRules.Classify("{NO_SOUND}Evening, {PLAYER_NAME}.", false);
        Assert.Null(noSound.Voice);
        // r139: StoreScreenOverlay is the only opt-in: shipped store hover lines all carry
        // {NO_SOUND}; ignoring it there gives them the usual byte-length voice family without
        // changing global/default (level-intro) semantics.
        Assert.True(noSound.NoSound);
        var spoken = DaveRules.Classify("{NO_SOUND}{NO_CLICK}This extra seed slot will let you choose 7 plants per level!", false, ignoreNoSound: true);
        Assert.NotNull(spoken.Voice);
        Assert.True(spoken.NoClick);
        Assert.False(spoken.NoSound);
        Assert.Equal("anim_blahblah", spoken.Animation);
        var ignoreShort = DaveRules.Classify("{NO_SOUND}{NO_CLICK}Hi!", false, ignoreNoSound: true);
        Assert.Equal(DaveVoiceFamily.Short, ignoreShort.Voice);
        // byte-length buckets: <23 short, 23..51 long, >=52 extra long; {control words} not counted.
        Assert.Equal(DaveVoiceFamily.Short, DaveRules.Classify(new string('a', 22), false).Voice);
        Assert.Equal(DaveVoiceFamily.Long, DaveRules.Classify(new string('a', 23), false).Voice);
        Assert.Equal(DaveVoiceFamily.Long, DaveRules.Classify(new string('a', 51), false).Voice);
        Assert.Equal(DaveVoiceFamily.ExtraLong, DaveRules.Classify(new string('a', 52), false).Voice);
        Assert.Equal(DaveVoiceFamily.Short, DaveRules.Classify("{MOUTH_BIG_OH}" + new string('a', 22) + "{MOUTH_SMALL_OH}", false).Voice);
        Assert.Equal("anim_blahblah", DaveRules.Classify(new string('a', 52), false).Animation);
        // CN uses original multibyte byte length: 11 hanzi = 22 bytes -> short; 12 = 24 -> long.
        Assert.Equal(DaveVoiceFamily.Short, DaveRules.Classify(new string('汉', 11), true).Voice);
        Assert.Equal(DaveVoiceFamily.Long, DaveRules.Classify(new string('汉', 12), true).Voice);
        Assert.Equal(DaveVoiceFamily.ExtraLong, DaveRules.Classify(new string('汉', 26), true).Voice);
    }

    [Fact]
    public void Classify_RealChineseLines_UseGbkByteLengths()
    {
        var cn = LoadStrings(Path.Combine("assets_local", "generated", "startup_slice", "locale", "cn_shared", "strings", "LawnStrings.json"));
        // 2400 CN: 8 hanzi+punctuation = 18 bytes < 23 -> smalltalk/SHORT.
        Assert.Equal("anim_smalltalk", DaveRules.Classify(cn["CRAZY_DAVE_2400"], true).Animation);
        // 2406 CN: ~18 bytes but SCREAM forces smalltalk with SCREAM voice.
        Assert.Equal(DaveVoiceFamily.Scream, DaveRules.Classify(cn["CRAZY_DAVE_2406"], true).Voice);
        // 2411 CN with MOUTH tag only: still short.
        Assert.Equal("anim_smalltalk", DaveRules.Classify(cn["CRAZY_DAVE_2411"], true).Animation);
        // 2403 CN "听好，我有个惊喜要给你。" = 12 full-width chars = 24 GBK bytes -> long/short? 24 >= 23 -> LONG.
        Assert.Equal(24, DaveRules.VisibleByteCount(cn["CRAZY_DAVE_2403"], true));
        Assert.Equal("anim_mediumtalk", DaveRules.Classify(cn["CRAZY_DAVE_2403"], true).Animation);
        Assert.Equal(DaveVoiceFamily.Long, DaveRules.Classify(cn["CRAZY_DAVE_2403"], true).Voice);
    }

    [Fact]
    public void Tokens_AreReplacedBeforeVoiceLengthAndDisplayStripsTags()
    {
        Assert.Equal("Evening, Daisy.", DaveRules.ResolveTokens("Evening, {PLAYER_NAME}.", "Daisy", 0, 0));
        Assert.Equal("Hey, you've collected $750 in coins so far!",
            DaveRules.ResolveTokens("Hey, you've collected {MONEY} in coins so far!", "Daisy", 75, 0));
        Assert.Equal("When you collect $5000, I'll sell you something really neat-o!",
            DaveRules.ResolveTokens("When you collect {UPGRADE_COST}, I'll sell you something really neat-o!", "Daisy", 500, 1));
        Assert.Equal("Ok goody, now for the surprise...", DaveRules.DisplayText("Ok goody, now for the surprise...\n"));
        Assert.Equal("HERE, TAKE THIS WALL-NUT!!", DaveRules.DisplayText("{SHOW_WALLNUT}HERE, TAKE THIS WALL-NUT!!"));
        Assert.Equal("我们去玩保龄球！", DaveRules.DisplayText("我们去玩保龄球！{MOUTH_SMALL_SMILE}"));
        // player-name length changes the EN 201 byte count => animation bucket like the original.
        var shortName = DaveRules.ResolveTokens("Evening, {PLAYER_NAME}.", "Al", 0, 0);
        var longName = DaveRules.ResolveTokens("Evening, {PLAYER_NAME}.", "ABCDEFGHIJKLMNOP", 0, 0);
        Assert.Equal(DaveVoiceFamily.Short, DaveRules.Classify(shortName, false).Voice);
        Assert.Equal(DaveVoiceFamily.Long, DaveRules.Classify(longName, false).Voice);
    }

    [Fact]
    public void VoicePicker_NeverRepeatsAdjacentVariant_AndUsesOriginalFileNames()
    {
        var picker = new DaveVoicePicker(20261217u);
        foreach (var family in new[] { DaveVoiceFamily.Short, DaveVoiceFamily.Long, DaveVoiceFamily.ExtraLong })
        {
            var files = DaveRules.VoiceFiles(family);
            Assert.Equal(3, files.Count);
            var previous = string.Empty;
            for (var i = 0; i < 60; i++)
            {
                var chosen = picker.Pick(family);
                Assert.Contains(chosen, files);
                Assert.NotEqual(previous, chosen);
                previous = chosen;
            }
        }
        Assert.Equal(new[] { "crazydavescream.ogg" }, DaveRules.VoiceFiles(DaveVoiceFamily.Scream));
        Assert.Equal(new[] { "crazydavescream2.ogg" }, DaveRules.VoiceFiles(DaveVoiceFamily.Scream2));
        Assert.Equal(new[] { "crazydavecrazy.ogg" }, DaveRules.VoiceFiles(DaveVoiceFamily.Crazy));
        Assert.Equal(12, new[] { DaveVoiceFamily.Short, DaveVoiceFamily.Long, DaveVoiceFamily.ExtraLong, DaveVoiceFamily.Crazy, DaveVoiceFamily.Scream, DaveVoiceFamily.Scream2 }.Sum(f => DaveRules.VoiceFiles(f).Count));
    }

    [Fact]
    public void UpsellHelpers_UseOriginalTierEligibilityAndPrices()
    {
        Assert.True(DaveRules.CanGetPacketUpgrade(0, 75, 0));
        Assert.True(DaveRules.CanGetPacketUpgrade(0, 500, 1));
        Assert.False(DaveRules.CanGetPacketUpgrade(0, 74, 0));
        Assert.False(DaveRules.CanGetPacketUpgrade(0, 75, 2));
        Assert.False(DaveRules.CanGetPacketUpgrade(1, 75, 0));
        Assert.True(DaveRules.CanGetSecondPacketUpgrade(1, 500, 1));
        Assert.False(DaveRules.CanGetSecondPacketUpgrade(1, 499, 0));
        Assert.False(DaveRules.CanGetSecondPacketUpgrade(0, 500, 0));
        Assert.False(DaveRules.CanGetSecondPacketUpgrade(1, 500, 2));
        Assert.Equal(new[] { 75, 500, 2000, 8000 }, new[] { 0, 1, 2, 3 }.Select(CoinRules.GetPacketUpgradeCost).ToArray());
        Assert.Equal("$750", DaveRules.Money(75));
        Assert.Equal("$5000", DaveRules.Money(500));
        Assert.Equal("$10,000", DaveRules.Money(1000));
    }

    [Fact]
    public void Levels_CarryExpectedDaveScripts_AndExemptOnesHaveNone()
    {
        var data = Data;
        foreach (var id in new[] { "1-1", "1-2", "2-10" })
        {
            var def = data.Levels.First(l => l.Id == id).Definition;
            Assert.True(def.Dave == null, id + " must have no Dave/tutorial config");
        }
        foreach (var id in new[] { "1-3", "1-4", "1-6", "1-7" })
        {
            var def = data.Levels.First(l => l.Id == id).Definition;
            Assert.NotNull(def.Dave?.MoreSun);
            Assert.True(def.Dave!.MoreSun!.Enabled);
            Assert.Empty(def.Dave.Variants);
            Assert.Equal(4, def.Dave.MoreSun.MinWaveExclusive);
            Assert.Equal(1, def.Dave.MoreSun.SlotIndex);
            Assert.Equal(3, def.Dave.MoreSun.TriggerBelowCount);
            Assert.Equal(500, def.Dave.MoreSun.TimerTicks);
            Assert.Equal("ADVICE_PLANT_SUNFLOWER4", def.Dave.MoreSun.StartAdviceKey);
            Assert.Equal("ADVICE_PLANT_SUNFLOWER5", def.Dave.MoreSun.FinishedAdviceKey);
        }
        var l15 = data.Levels.First(l => l.Id == "1-5").Definition;
        Assert.Equal(new[] { "shovel-resume", "shovel-first", "replay" }, l15.Dave!.Variants.Select(v => v.Id).ToArray());
        Assert.Equal(2410, l15.Dave.Variants[0].StartKey);
        Assert.Equal("tutorialCompleted:shovel_clear", l15.Dave.Variants[0].When!.AfterEvent);
        Assert.Equal(2400, l15.Dave.Variants[1].StartKey);
        Assert.Equal(2411, l15.Dave.Variants[2].StartKey);
        Assert.Equal(3, l15.Dave.Variants[1].Preseed.Count);
        Assert.Equal(new[] { (5, 1), (7, 2), (6, 3) },
            l15.Dave.Variants[1].Preseed.Select(p => (p.Column, p.Row)).ToArray());
        Assert.All(l15.Dave.Variants[1].Preseed, p => Assert.Equal("PEASHOOTER", p.SeedId));
        var hook = Assert.Single(l15.Dave.Variants[1].Hooks);
        Assert.Equal((2406, "advance"), (hook.Key, hook.Trigger));
        Assert.Equal(new[] { "beginTutorial:shovel_clear", "leave" }, hook.Actions.ToArray());
        Assert.Equal(15, l15.Dave.ShovelTutorial!.PickupState);
        Assert.Equal(18, l15.Dave.ShovelTutorial.CompletedState);
        Assert.Equal(1500, l15.Dave.ShovelTutorial.RewindTimelineTick);
        Assert.True(l15.Dave.NonScrollingCutscene);
        Assert.Equal("crazy_dave", l15.Intro!.Music!.Track);
        Assert.False(l15.ReadySetPlant!.Enabled);
        Assert.False(l15.WallnutBowling!.ShowStripeFromIntro);

        var l25 = data.Levels.First(l => l.Id == "2-5").Definition;
        var wv = Assert.Single(l25.Dave!.Variants);
        Assert.Equal(401, wv.StartKey);
        Assert.Null(wv.When);
        Assert.Equal(new[] { (405, "showBowlingLine"), (406, "enableGraves") },
            wv.Hooks.OrderBy(h => h.Key).Select(h => (h.Key, h.Actions[0])).ToArray());
        Assert.Equal("crazy_dave", l25.Intro!.Music!.Track);
        Assert.True(l25.Dave.NonScrollingCutscene);
        Assert.Equal(9050, l25.Intro.DurationTicks);

        Assert.Equal(201, data.Levels.First(l => l.Id == "2-1").Definition.Dave!.Variants.Single().StartKey);
        Assert.Equal(1401, data.Levels.First(l => l.Id == "2-2").Definition.Dave!.Variants.Single().StartKey);
        foreach (var id in new[] { "2-3", "2-4" })
        {
            var v = data.Levels.First(l => l.Id == id).Definition.Dave!;
            var only = Assert.Single(v.Variants);
            Assert.Equal(1501, only.StartKey);
            Assert.Equal((0, 75, 1), (only.When!.PurchasesEquals!.Value, only.When.MinCoins!.Value, only.When.MaxDeclines!.Value));
            Assert.True(only.When.FirstAdventure == true);
            Assert.Equal(1503, only.Hooks.Single().Key);
            Assert.Equal(new[] { "offerUpgrade:tier7" }, only.Hooks.Single().Actions.ToArray());
            var offer = Assert.Single(v.UpgradeOffers);
            Assert.Equal((1510, 1520), (offer.YesKey, offer.NoKey));
        }
        foreach (var id in new[] { "2-6", "2-7", "2-8", "2-9" })
        {
            var v = data.Levels.First(l => l.Id == id).Definition.Dave!;
            Assert.Equal(new[] { 1501, 1551 }, v.Variants.Select(x => x.StartKey).ToArray());
            Assert.Equal((1, 500, 1), (v.Variants[1].When!.PurchasesEquals!.Value, v.Variants[1].When.MinCoins!.Value, v.Variants[1].When.MaxDeclines!.Value));
            Assert.Equal(new[] { 1510, 1520, 1560, 1570 }, v.UpgradeOffers.SelectMany(o => new[] { o.YesKey, o.NoKey }).ToArray());
        }
    }
}
