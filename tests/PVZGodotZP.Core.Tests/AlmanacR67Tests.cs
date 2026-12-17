using System;
using System.Collections.Generic;
using System.Linq;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>r67-almanac: catalog integrity, unlock/visibility/description rules (original
/// ZombieIsShown / ZombieHasDescription / ZombieHasSilhouette semantics with persistent seen
/// sets), and LawnStrings inline markup/wrapping.</summary>
public class AlmanacR67Tests
{
    private static AlmanacCatalog Catalog() => AlmanacCatalog.Embedded;

    [Fact]
    public void Catalog_Embedded_Has49Plants26ZombiesInOriginalOrder()
    {
        var c = Catalog();
        Assert.Equal(49, c.Plants.Count);
        Assert.Equal(26, c.Zombies.Count);
        Assert.Equal(Enumerable.Range(0, 49), c.Plants.Select(p => p.SeedIndex));
        Assert.Equal(Enumerable.Range(0, 26), c.Zombies.Select(z => z.TypeIndex));
        Assert.Equal(15, c.Unlock.Level);
        Assert.True(c.Unlock.FinishedAdventureAlso);
        Assert.Equal("PEASHOOTER", c.StarterSeedId);
        Assert.Equal("SUNFLOWER", c.IndexPlantId);
        Assert.Equal(0, c.IndexZombieType);
        Assert.All(c.Plants, p =>
        {
            Assert.False(string.IsNullOrWhiteSpace(p.Reanim));
            Assert.Equal(p.Id, p.NameKey);
            Assert.Equal(p.Id + "_DESCRIPTION", p.DescriptionKey);
        });
        Assert.All(c.Zombies, z =>
        {
            Assert.False(string.IsNullOrWhiteSpace(z.Reanim));
            Assert.Equal(z.Id, z.NameKey);
            Assert.Equal(z.Id + "_DESCRIPTION", z.DescriptionKey);
        });
        // dataOnly plants included: e.g. Squash, TallNut, CobCannon, Imitater have static reanim data.
        Assert.Equal("Squash", c.GetPlant(17)!.Reanim);
        Assert.Equal("Tallnut", c.GetPlant(23)!.Reanim);
        Assert.Equal("CobCannon", c.GetPlant(47)!.Reanim);
        Assert.Equal("Imitater", c.GetPlant(48)!.Reanim);
        Assert.True(c.GetPlant(48)!.UseImitaterCell);
        Assert.True(c.GetPlant(48)!.HideStats);
        Assert.False(c.GetPlant(0)!.UseImitaterCell);
    }

    [Fact]
    public void Catalog_CostsRechargeAndGround_MatchOriginalTables()
    {
        var c = Catalog();
        var data = GameDataLoader.LoadEmbedded();
        foreach (var def in data.Plants)
        {
            var p = c.GetPlant(def.SeedIndex);
            Assert.NotNull(p);
            Assert.Equal(def.Id, p!.Id);
            Assert.Equal(def.Cost, p.Cost);
            Assert.Equal(def.RechargeTicks, p.RechargeTicks);
        }
        // Original IsNocturnal + pool/roof ground choices from AlmanacDialog::DrawPlants.
        Assert.Equal("night", c.GetPlant(8)!.Ground);   // Puff-shroom
        Assert.Equal("pool", c.GetPlant(16)!.Ground);   // Lily Pad
        Assert.Equal("nightPool", c.GetPlant(24)!.Ground); // Sea-shroom
        Assert.Equal("roof", c.GetPlant(33)!.Ground);   // Flower Pot
        Assert.Equal("day", c.GetPlant(0)!.Ground);
        Assert.Equal("night", c.GetPlant(11)!.Ground);  // Grave Buster
        Assert.Equal("night", c.GetPlant(25)!.Ground);  // Plantern
        // Zomboni / Bobsled ice ground.
        Assert.Equal("ice", c.GetZombie(12)!.Ground);
        Assert.Equal("ice", c.GetZombie(13)!.Ground);
        Assert.Equal("day", c.GetZombie(0)!.Ground);
        // Recharge labels: 750 short / 3000 long / otherwise very long.
        Assert.Equal("WAIT_TIME_SHORT", AlmanacRules.RechargeKey(750));
        Assert.Equal("WAIT_TIME_LONG", AlmanacRules.RechargeKey(3000));
        Assert.Equal("WAIT_TIME_VERY_LONG", AlmanacRules.RechargeKey(5000));
    }

    [Fact]
    public void Catalog_ZombieStartingLevelsAndSpawnOnly_MatchOriginal()
    {
        var c = Catalog();
        int[] expectedStarts = { 1, 1, 3, 6, 8, 11, 13, 16, 18, 18, 21, 23, 26, 26, 28, 31, 33, 36, 38, 40, 41, 43, 46, 48, 48, 50 };
        Assert.Equal(expectedStarts, c.Zombies.Select(z => z.StartingLevel));
        Assert.Equal(new[] { 9, 13, 24 }, c.Zombies.Where(z => z.SpawnOnly).Select(z => z.TypeIndex));
        Assert.True(c.GetZombie(19)!.SilhouetteOnly); // Yeti only
        Assert.Equal(1, c.Zombies.Count(z => z.SilhouetteOnly));
        // Grid: 5 per row + Boss special (2,5).
        Assert.Equal((2, 5), (c.GetZombie(25)!.GridCol, c.GetZombie(25)!.GridRow));
        Assert.Equal((0, 0), (c.GetZombie(0)!.GridCol, c.GetZombie(0)!.GridRow));
        Assert.Equal(372f, c.GetZombie(12)!.DescriptionY); // Zomboni
        Assert.Equal(377f, c.GetZombie(0)!.DescriptionY);
        Assert.Equal("Zombie_FlagPole", c.GetZombie(1)!.Secondary?.Reanim);
        Assert.Equal("Zombie_Boss_driver", c.GetZombie(25)!.Secondary?.Reanim);
        Assert.Equal("Zombie_catapult", c.GetZombie(22)!.Reanim);
        Assert.Equal("Zombie_gargantuar", c.GetZombie(23)!.Reanim);
        Assert.Equal("Zombie_boss", c.GetZombie(25)!.Reanim);
    }

    [Fact]
    public void CanShowAlmanac_UnlockIsLevel15OrFinishedAdventure()
    {
        var c = Catalog();
        Assert.False(AlmanacRules.CanShowAlmanac(c, 1, false));
        Assert.False(AlmanacRules.CanShowAlmanac(c, 14, false));
        Assert.True(AlmanacRules.CanShowAlmanac(c, 15, false));   // completed 2-4 -> next ordinal 15
        Assert.True(AlmanacRules.CanShowAlmanac(c, 30, false));
        Assert.True(AlmanacRules.CanShowAlmanac(c, 1, true));
        // First-run popup only when the threshold is crossed.
        Assert.False(AlmanacRules.ShouldQueuePopup(c, 13, false, 14, false));
        Assert.True(AlmanacRules.ShouldQueuePopup(c, 14, false, 15, false));
        Assert.False(AlmanacRules.ShouldQueuePopup(c, 15, false, 16, false));
        Assert.False(AlmanacRules.ShouldQueuePopup(c, 20, false, 21, false));
        Assert.True(AlmanacRules.ShouldQueuePopup(c, 5, false, 6, true));
        Assert.False(AlmanacRules.ShouldQueuePopup(c, 5, true, 6, true));
    }

    [Fact]
    public void HasSeedType_StarterUnlocksSeenPlants_CaseInsensitive()
    {
        var c = Catalog();
        Assert.True(AlmanacRules.HasSeedType(c, 0, null));                 // Peashooter starter
        Assert.False(AlmanacRules.HasSeedType(c, 1, null));
        Assert.True(AlmanacRules.HasSeedType(c, 1, new[] { "sunflower" }));
        Assert.True(AlmanacRules.HasSeedType(c, 2, new[] { " SUNFLOWER ", "CHERRY_BOMB" }));
        Assert.False(AlmanacRules.HasSeedType(c, 3, new[] { "SUNFLOWER", "CHERRY_BOMB" }));
        Assert.True(AlmanacRules.HasSeedType(c, 3, Array.Empty<string>(), new[] { "WALL_NUT" }));
        Assert.Equal(new[] { 0, 1, 2 }, AlmanacRules.VisibleSeedIndexes(c, new[] { "SUNFLOWER", "CHERRY_BOMB" }));
        // No shop / dataOnly plant appears from progress alone.
        Assert.DoesNotContain(40, AlmanacRules.VisibleSeedIndexes(c, new[] { "SUNFLOWER", "CHERRY_BOMB" }));
        Assert.Contains(40, AlmanacRules.VisibleSeedIndexes(c, new[] { "GATLING_PEA" }));
        Assert.False(AlmanacRules.ContainsToken(null, "X"));
        Assert.False(AlmanacRules.ContainsToken(new[] { "A" }, " "));
    }

    [Fact]
    public void ZombieShown_AndDescribed_AreSeparateRules()
    {
        var c = Catalog();
        // Level 14 (= 2-4 in progress before completing it): Screen Door (debut 13) is shown and
        // described, Football (debut 16) is not shown yet.
        Assert.Equal(new[] { 0, 1, 2, 3, 4, 5, 6 }, AlmanacRules.VisibleZombieTypes(c, 14, false, null));
        var football = c.GetZombie(7)!;
        Assert.False(AlmanacRules.IsZombieShown(football, 14, false, null));
        Assert.False(AlmanacRules.ZombieHasDescription(football, 14, false, null));

        // On a normal zombie's debut level the window is shown immediately, but its
        // description stays "(not encountered yet)" until it is defeated once.
        var screenDoor = c.GetZombie(6)!; // StartingLevel 13
        Assert.True(AlmanacRules.IsZombieShown(screenDoor, 13, false, null));
        Assert.False(AlmanacRules.ZombieHasDescription(screenDoor, 13, false, null));
        Assert.True(AlmanacRules.ZombieHasDescription(screenDoor, 13, false, new[] { "SCREEN_DOOR_ZOMBIE" }));
        Assert.True(AlmanacRules.ZombieHasDescription(screenDoor, 13, false, new[] { "screen_door_zombie" }));
        // Passing its debut level (Level > start) auto-provides the description.
        Assert.True(AlmanacRules.ZombieHasDescription(screenDoor, 14, false, null));
        Assert.False(AlmanacRules.IsZombieShown(screenDoor, 12, false, null));
    }

    [Fact]
    public void SpawnOnlyZombies_NeedDefeatOnDebutLevel()
    {
        var c = Catalog();
        foreach (var type in new[] { 9, 13, 24 })
        {
            var def = c.GetZombie(type)!;
            Assert.True(def.SpawnOnly);
            Assert.False(AlmanacRules.IsZombieShown(def, def.StartingLevel, false, null));
            Assert.False(AlmanacRules.IsZombieShown(def, def.StartingLevel, false, new[] { "SOMETHING_ELSE" }));
            Assert.True(AlmanacRules.IsZombieShown(def, def.StartingLevel, false, new[] { def.Id }));
            Assert.True(AlmanacRules.IsZombieShown(def, def.StartingLevel + 1, false, null));
            Assert.True(AlmanacRules.ZombieHasDescription(def, def.StartingLevel + 1, false, null));
        }
        // Dancer (non spawn-only) is visible on its debut level 18, Backup Dancer is not.
        Assert.True(AlmanacRules.IsZombieShown(c.GetZombie(8)!, 18, false, null));
        Assert.False(AlmanacRules.IsZombieShown(c.GetZombie(9)!, 18, false, null));
        Assert.True(AlmanacRules.IsZombieShown(c.GetZombie(9)!, 18, false, new[] { "BACKUP_DANCER" }));
    }

    [Fact]
    public void FinishedAdventure_ShowsAll_IncludingYetiSilhouetteRules()
    {
        var c = Catalog();
        Assert.Equal(Enumerable.Range(0, 26), AlmanacRules.VisibleZombieTypes(c, 1, true, null));
        var yeti = c.GetZombie(19)!;
        // finished but Level < 40: silhouette shown, name "???" (UI), no description.
        Assert.True(AlmanacRules.ZombieHasSilhouette(yeti, 1, true));
        Assert.False(AlmanacRules.CanSpawnYetiLike(1, true, yeti));
        Assert.True(AlmanacRules.IsZombieShown(yeti, 1, true, null));
        Assert.False(AlmanacRules.ZombieHasDescription(yeti, 1, true, null));
        // Before finishing: silhouette from the level after its debut level (>40) .
        Assert.False(AlmanacRules.ZombieHasSilhouette(yeti, 40, false));
        Assert.True(AlmanacRules.ZombieHasSilhouette(yeti, 41, false));
        Assert.False(AlmanacRules.IsZombieShown(yeti, 39, false, null));
        Assert.True(AlmanacRules.IsZombieShown(yeti, 41, false, null));
        Assert.False(AlmanacRules.ZombieHasDescription(yeti, 41, false, null)); // can't spawn yet
        // finished + Level 40: can spawn -> not silhouette; description still needs defeat at debut.
        Assert.False(AlmanacRules.ZombieHasSilhouette(yeti, 40, true));
        Assert.True(AlmanacRules.CanSpawnYetiLike(40, true, yeti));
        Assert.False(AlmanacRules.ZombieHasDescription(yeti, 40, true, null));
        Assert.True(AlmanacRules.ZombieHasDescription(yeti, 40, true, new[] { "ZOMBIE_YETI" }));
        Assert.True(AlmanacRules.ZombieHasDescription(yeti, 41, true, null));
        // Every other zombie described once finished.
        Assert.All(c.Zombies.Where(z => !z.SilhouetteOnly),
            z => Assert.True(AlmanacRules.ZombieHasDescription(z, 1, true, null)));
    }

    [Fact]
    public void LawnStringsMarkup_StripsUnknownCodes_AndTranslatesTonesAndShortLines()
    {
        var tokens = LawnTextMarkup.Tokenize("A{KEYWORD}B{STAT}C{270}D\nE{SHORTLINE}\nF{NOCTURNAL}G{AQUATIC}H{METAL}I{FLAVOR}J");
        Assert.DoesNotContain(tokens, t => t.Text == "{" || t.Text == "2" || t.Text == "}" || t.Text == "7" || t.Text == "0");
        Assert.Equal("A", tokens[0].Text);
        Assert.Equal(LawnTextTone.Normal, tokens[0].Tone);
        Assert.Equal(LawnTextTone.Keyword, tokens[1].Tone);
        Assert.Equal(LawnTextTone.Stat, tokens[3].Tone);
        Assert.Equal(LawnTextTone.Stat, tokens[4].Tone);  // {270} unknown: state unchanged
        var newlineA = tokens.First(t => t.IsLineBreak);
        Assert.Equal(0, newlineA.LineSpacingOffset);
        Assert.Equal(LawnTextTone.Stat, newlineA.Tone);
        var shortLine = tokens.Where(t => t.IsLineBreak).Skip(1).First();
        Assert.Equal(-9, shortLine.LineSpacingOffset);
        Assert.Equal(LawnTextTone.Nocturnal, tokens.Single(t => t.Text == "G").Tone);
        Assert.Equal(LawnTextTone.Aquatic, tokens.Single(t => t.Text == "H").Tone);
        Assert.Equal(LawnTextTone.Stat, tokens.Single(t => t.Text == "I").Tone);
        Assert.Equal(LawnTextTone.Flavor, tokens.Single(t => t.Text == "J").Tone);
        Assert.Empty(LawnTextMarkup.Tokenize(""));
        Assert.Empty(LawnTextMarkup.Tokenize(null));
        // CR is skipped; unknown incomplete brace is literal text.
        Assert.Equal(new[] { "A", "B" }, LawnTextMarkup.Tokenize("A\rB").Select(t => t.Text));
        Assert.Equal("{X", string.Concat(LawnTextMarkup.Tokenize("{X").Select(t => t.Text)));
    }

    [Fact]
    public void LawnTextLayout_WrapsAtSpacesAndCjk_WithShortLineOffsets()
    {
        static float Measure(string s) => s.Length * 10f;
        var lines = LawnTextLayout.Wrap(LawnTextMarkup.Tokenize("hello world again"), 100f, Measure);
        Assert.Equal(new[] { "hello", "world", "again" }, lines.Select(l => l.Text));
        // Hard break when a single word is longer than the box.
        var hard = LawnTextLayout.Wrap(LawnTextMarkup.Tokenize("abcdefgh"), 50f, Measure);
        Assert.Equal(new[] { "abcde", "fgh" }, hard.Select(l => l.Text));
        // Explicit newline + {SHORTLINE} blank separator with -9 offset; then STAT tone.
        var shortLines = LawnTextLayout.Wrap(
            LawnTextMarkup.Tokenize("one\n{SHORTLINE}\n{KEYWORD}two{STAT} three\n{FLAVOR}flavor"), 1000f, Measure);
        Assert.Equal(new[] { "one", "", "twothree", "flavor" }, shortLines.Select(l => l.Text).Select(s => s.Replace(" ", string.Empty)));
        Assert.Equal(0, shortLines[0].LineSpacingOffset);
        Assert.Equal(-9, shortLines[1].LineSpacingOffset);
        Assert.Equal(0, shortLines[2].LineSpacingOffset);
        Assert.Equal(LawnTextTone.Keyword, shortLines[2].Runs[0].Tone);
        Assert.Equal(LawnTextTone.Stat, shortLines[2].Runs[^1].Tone);
        Assert.Equal(LawnTextTone.Flavor, shortLines[3].Runs[0].Tone);
        // CJK line breaks between characters, not in the middle of a surrogate-free ASCII run.
        var cjk = LawnTextLayout.Wrap(LawnTextMarkup.Tokenize("一二三四五六"), 30f, Measure);
        Assert.Equal(new[] { "一二三", "四五六" }, cjk.Select(l => l.Text));
        Assert.Empty(LawnTextLayout.Wrap(new List<LawnTextToken>(), 100f, Measure));
        // {SHORTLINE} consumes no width.
        var noWidth = LawnTextLayout.Wrap(LawnTextMarkup.Tokenize("AB{SHORTLINE}CD"), 1000f, Measure);
        Assert.Single(noWidth);
        Assert.Equal("ABCD", noWidth[0].Text);
    }
}
