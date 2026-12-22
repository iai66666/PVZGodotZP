using System.Buffers.Binary;
using System.Text.Json;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>r142 SeedChooserScreen_Store: original Button2 geometry, visibility gate,
/// purchase-driven capacity and the official SHOP_BUTTON string/art resources.</summary>
public class ChooserStoreR142Tests
{
    [Fact]
    public void StoreButton_IsOriginalButton2Rect_AndDoesNotOverlapChooserWidgets()
    {
        var rect = SeedChooserLayout.StoreButton;
        Assert.Equal(680, rect.X);
        Assert.Equal(572, rect.Y);
        Assert.Equal(111, rect.Width);
        Assert.Equal(26, rect.Height);
        // Original SeedChooserScreen.cpp:96-99/126-140: Button2 is 111x26 at (560,572) for
        // Almanac (r123 moved to 22,553) and at (680,572) for Store in this layout.
        Assert.True(rect.X >= 0 && rect.Y >= 0 && rect.X + rect.Width <= 800 && rect.Y + rect.Height <= 600);
        foreach (var other in new[]
                 {
                     SeedChooserLayout.StartButton, SeedChooserLayout.AlmanacButton,
                     SeedChooserLayout.ReselectLastButton, SeedChooserLayout.MenuButton,
                     SeedChooserLayout.ImitaterButton, SeedChooserLayout.ImitaterAddOnRect,
                 })
        {
            var overlap = rect.X < other.X + other.Width && other.X < rect.X + rect.Width &&
                          rect.Y < other.Y + other.Height && other.Y < rect.Y + rect.Height;
            Assert.False(overlap, $"StoreButton overlaps {other}");
        }
        Assert.Equal(new ChooserRect(22, 553, 111, 26), SeedChooserLayout.AlmanacButton);
        Assert.Equal(new ChooserRect(331, 553, 111, 26), SeedChooserLayout.ReselectLastButton);
        Assert.Equal(new ChooserRect(154, 545, 156, 42), SeedChooserLayout.StartButton);
    }

    [Fact]
    public void StoreGate_MatchesCanShowStore_OnlyAtLevel25OrAdventureFinished()
    {
        var catalog = StoreCatalog.LoadEmbedded();
        Assert.Equal(25, catalog.Unlock.MinLevel);
        Assert.True(catalog.Unlock.OrAdventureFinished);
        Assert.False(StoreRules.CanShowStoreEntry(catalog, 21, false));
        Assert.False(StoreRules.CanShowStoreEntry(catalog, 24, false));
        Assert.True(StoreRules.CanShowStoreEntry(catalog, 25, false));
        Assert.True(StoreRules.CanShowStoreEntry(catalog, 1, true));
        Assert.True(StoreRules.ShouldForceOpenAfterAward(catalog, 25));
        Assert.False(StoreRules.ShouldForceOpenAfterAward(catalog, 24));
    }

    [Fact]
    public void PacketUpgradePurchase_ReevaluatesChooserCapacityFrom6To7()
    {
        var data = GameDataLoader.LoadEmbedded();
        var def = data.GetLevel(21).Definition; // 3-1 natural chooser level
        var unlocks = data.GetLevel(24).Definition.SeedBank.Chooser!.Pool.ToList();
        var profile = new SeedChooserProfile
        {
            Unlocks = unlocks, AdventureFinished = false, Purchases = 0, Level = 25, Coins = 1000,
        };
        var before = SeedChooserPolicy.Evaluate(data, def, profile, SeedChooserPolicyKind.UnlockCount);
        Assert.True(before.ShowChooser);
        Assert.Equal(6, before.EffectiveCapacity);
        Assert.Equal(6, before.Required);
        var afterProfile = new SeedChooserProfile
        {
            Unlocks = unlocks, AdventureFinished = false, Purchases = before.Purchases + 1, Level = 25,
            Coins = profile.Coins - 75,
        };
        var after = SeedChooserPolicy.Evaluate(data, def, afterProfile, SeedChooserPolicyKind.UnlockCount);
        Assert.True(after.ShowChooser);
        Assert.Equal(7, after.EffectiveCapacity);
        Assert.Equal(7, after.Required);
        Assert.True(after.Required > before.Required);
        Assert.Equal(before.Pool, after.Pool);
    }

    [Fact]
    public void OfficialShopButtonString_AndButton2Art_HaveOriginalValuesAndSize()
    {
        var en = LoadStrings(Path.Combine("assets_local", "generated", "startup_slice", "text", "LawnStrings_almanac_en.json"));
        Assert.Equal("SHOP", en.GetProperty("SHOP_BUTTON").GetString());
        var cn = LoadStrings(Path.Combine("assets_local", "generated", "startup_slice", "locale", "cn_shared", "strings", "LawnStrings.json"));
        Assert.Equal("商店", cn.GetProperty("SHOP_BUTTON").GetString());
        foreach (var file in new[] { "SeedChooser_Button2.png", "SeedChooser_Button2_Glow.png" })
        {
            var path = FindUpward(Path.Combine("assets_local", "generated", "startup_slice", "images", file));
            var header = new byte[24];
            using (var stream = File.OpenRead(path))
                Assert.Equal(24, stream.Read(header, 0, header.Length));
            Assert.Equal(111, BinaryPrimitives.ReadInt32BigEndian(header.AsSpan(16, 4)));
            Assert.Equal(26, BinaryPrimitives.ReadInt32BigEndian(header.AsSpan(20, 4)));
        }
    }

    private static JsonElement LoadStrings(string relativePath)
    {
        using var document = JsonDocument.Parse(File.ReadAllText(FindUpward(relativePath)));
        return document.RootElement.Clone();
    }

    private static string FindUpward(string relativePath)
    {
        foreach (var start in new[] { AppContext.BaseDirectory, Directory.GetCurrentDirectory() })
            for (var directory = new DirectoryInfo(start); directory != null; directory = directory.Parent)
            {
                var candidate = Path.Combine(directory.FullName, relativePath);
                if (File.Exists(candidate)) return candidate;
            }
        throw new FileNotFoundException($"Could not locate {relativePath} above the test output directory");
    }
}
