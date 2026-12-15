using PVZGodotZP.Core;
using PVZGodotZP.Data;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>r22-chooser2: 通用选卡策略（默认 unlock-count / 可切零售 first-time）纯逻辑门禁。</summary>
public class SeedChooserPolicyTests
{
    private static GameData Data => GameDataLoader.LoadEmbedded();

    private static SeedChooserProfile Profile(int level, bool finished, int purchases, params string[] unlocks) =>
        new() { Level = level, AdventureFinished = finished, Purchases = purchases, Unlocks = unlocks };

    private static SeedChooserDecision Evaluate(GameData data, int levelIndex, SeedChooserProfile profile,
        SeedChooserPolicyKind? policy = null) =>
        SeedChooserPolicy.Evaluate(data, data.GetLevel(levelIndex).Definition, profile, policy);

    private static readonly string[] FivePlants =
    {
        "SUNFLOWER", "CHERRY_BOMB", "WALL_NUT", "POTATO_MINE", "SNOW_PEA",
    };

    [Fact]
    public void DefaultPolicy_IsUnlockCount_AndEmbedded11_12_HaveNoStaticChooserFlag()
    {
        var data = Data;
        Assert.Equal("unlock-count", SeedChooserPolicy.DefaultPolicyName);
        Assert.Equal(SeedChooserPolicyKind.UnlockCount, SeedChooserPolicy.ResolvePolicy(null));
        Assert.Equal(SeedChooserPolicyKind.UnlockCount, SeedChooserPolicy.ResolvePolicy(""));
        Assert.Equal(SeedChooserPolicyKind.UnlockCount, SeedChooserPolicy.ResolvePolicy(null, null, null));
        Assert.Null(data.GetLevel(1).Definition.Chooser);
        Assert.Null(data.GetLevel(2).Definition.Chooser);
        // 旧静态快照仍在 JSON 中作为无存档回退，但运行时会按策略判定。
        Assert.Equal("locked", data.GetLevel(1).Definition.SeedBank.Mode);
        Assert.Equal(new[] { "PEASHOOTER" }, data.GetLevel(1).Definition.SeedBank.Seeds);
        Assert.Equal(new[] { "PEASHOOTER", "SUNFLOWER" }, data.GetLevel(2).Definition.SeedBank.Seeds);
    }

    [Fact]
    public void FreshNewProfile_11And12_AutoAll_NoChooser()
    {
        var data = Data;
        var d11 = Evaluate(data, 1, Profile(1, false, 0));
        Assert.Equal(SeedChooserPolicyKind.UnlockCount, d11.Policy);
        Assert.False(d11.ShowChooser);
        Assert.Equal(1, d11.AvailableCount);
        Assert.Equal(6, d11.EffectiveCapacity);
        Assert.Equal(0, d11.Required);
        Assert.Equal(new[] { "PEASHOOTER" }, d11.Pool);
        Assert.Equal(new[] { "PEASHOOTER" }, d11.AutoSeeds);
        Assert.Equal(1, d11.RetailSeedsAvailable);

        var d12 = Evaluate(data, 2, Profile(2, false, 0, "SUNFLOWER"));
        Assert.False(d12.ShowChooser);
        Assert.Equal(2, d12.AvailableCount);
        Assert.Equal(0, d12.Required);
        Assert.Equal(new[] { "PEASHOOTER", "SUNFLOWER" }, d12.Pool);
        Assert.Equal(new[] { "PEASHOOTER", "SUNFLOWER" }, d12.AutoSeeds);
        Assert.Equal(2, d12.RetailSeedsAvailable);
    }

    [Fact]
    public void UnlockCount_BoundaryCap6_EqualAutoAll_OneOverShowsChooser()
    {
        var data = Data;
        var atCap = Evaluate(data, 1, Profile(1, false, 0, FivePlants));
        Assert.False(atCap.ShowChooser);
        Assert.Equal(6, atCap.AvailableCount);
        Assert.Equal(6, atCap.EffectiveCapacity);
        Assert.Equal(0, atCap.Required);
        Assert.Equal(new[]
        {
            "PEASHOOTER", "SUNFLOWER", "CHERRY_BOMB", "WALL_NUT", "POTATO_MINE", "SNOW_PEA",
        }, atCap.AutoSeeds);

        var over = Evaluate(data, 1, Profile(1, false, 0, FivePlants.Concat(new[] { "CHOMPER" }).ToArray()));
        Assert.True(over.ShowChooser);
        Assert.Equal(7, over.AvailableCount);
        Assert.Equal(6, over.EffectiveCapacity);
        Assert.Equal(6, over.Required);
        Assert.Equal(7, over.Pool.Count);
        Assert.Empty(over.AutoSeeds);
        Assert.Equal("CHOMPER", over.Pool[^1]);
    }

    [Fact]
    public void UnlockCount_MultiUnlocks_DedupeCaseAndIgnoreNonPlantTokens()
    {
        var messy = new[]
        {
            "sunflower", "SUNFLOWER", "CHERRY_BOMB", "WALL_NUT", "POTATO_MINE", "SNOW_PEA",
            "CHOMPER", "REPEATER", "MINIGAMES", "SLOT_UPGRADE", "WALLNUT", "PEASHOOTER",
        };
        var decision = Evaluate(Data, 1, Profile(1, false, 0, messy));
        Assert.True(decision.ShowChooser);
        Assert.Equal(8, decision.AvailableCount);
        Assert.Equal(6, decision.Required);
        Assert.Equal(new[]
        {
            "PEASHOOTER", "SUNFLOWER", "CHERRY_BOMB", "WALL_NUT", "POTATO_MINE", "SNOW_PEA",
            "CHOMPER", "REPEATER",
        }, decision.Pool);
        Assert.DoesNotContain("MINIGAMES", decision.Pool);
        Assert.DoesNotContain("SLOT_UPGRADE", decision.Pool);
        Assert.DoesNotContain("WALLNUT", decision.Pool);
        Assert.Equal(1, decision.Pool.Count(id => id == "PEASHOOTER"));
        Assert.Equal(1, decision.Pool.Count(id => id == "SUNFLOWER"));
    }

    [Fact]
    public void UnlockCount_All49Available_ChooserCapsAt6_AndAvailableOrderIsSeedIndex()
    {
        var data = Data;
        var allUnlocked = data.Plants.Select(plant => plant.Id).Reverse().ToArray();
        var decision = Evaluate(data, 1, Profile(1, false, 0, allUnlocked));
        Assert.True(decision.ShowChooser);
        Assert.Equal(49, decision.AvailableCount);
        Assert.Equal(6, decision.Required);
        Assert.Equal(data.Plants.OrderBy(plant => plant.SeedIndex).Select(plant => plant.Id), decision.Pool);
    }

    [Fact]
    public void Purchases_ExtendCapacity6PlusUpToDataCap10_AndBoundaryDecidesChooser()
    {
        var data = Data;
        var sixUnlocked = FivePlants.Concat(new[] { "CHOMPER" }).ToArray(); // + PEASHOOTER = 7 available
        var sevenUnlocked = sixUnlocked.Concat(new[] { "REPEATER" }).ToArray(); // + PEASHOOTER = 8 available
        var tenUnlocked = sevenUnlocked.Concat(new[]
        {
            "PUFF_SHROOM", "SUN_SHROOM", "FUME_SHROOM",
        }).ToArray(); // + PEASHOOTER = 11 available

        var p1AtCap = Evaluate(data, 1, Profile(1, false, 1, sixUnlocked));
        Assert.False(p1AtCap.ShowChooser);
        Assert.Equal(7, p1AtCap.EffectiveCapacity);
        Assert.Equal(7, p1AtCap.AvailableCount);
        Assert.Equal(sixUnlocked.Prepend("PEASHOOTER"), p1AtCap.AutoSeeds);
        Assert.Equal(1, p1AtCap.Purchases);

        var p1Over = Evaluate(data, 1, Profile(1, false, 1, sevenUnlocked));
        Assert.True(p1Over.ShowChooser);
        Assert.Equal(7, p1Over.EffectiveCapacity);
        Assert.Equal(8, p1Over.AvailableCount);
        Assert.Equal(7, p1Over.Required);
        Assert.Empty(p1Over.AutoSeeds);

        var p4AtCap = Evaluate(data, 1, Profile(1, false, 4, sevenUnlocked.Concat(new[] { "PUFF_SHROOM", "SUN_SHROOM" }).ToArray()));
        Assert.False(p4AtCap.ShowChooser);
        Assert.Equal(10, p4AtCap.EffectiveCapacity);
        Assert.Equal(10, p4AtCap.AvailableCount);
        Assert.Equal(10, p4AtCap.AutoSeeds.Count);

        var p4Over = Evaluate(data, 1, Profile(1, false, 4, tenUnlocked));
        Assert.True(p4Over.ShowChooser);
        Assert.Equal(10, p4Over.EffectiveCapacity);
        Assert.Equal(11, p4Over.AvailableCount);
        Assert.Equal(10, p4Over.Required);

        var cheatPurchases = Evaluate(data, 1, Profile(1, false, 99, tenUnlocked));
        Assert.True(cheatPurchases.ShowChooser);
        Assert.Equal(10, cheatPurchases.EffectiveCapacity);
        Assert.Equal(10, cheatPurchases.Required);
    }

    [Fact]
    public void DataCapacity_StillCapsEffectiveSlots_ForCustomLevels()
    {
        var data = Data;
        var definition = data.GetLevel(1).Definition;
        definition.SeedBank.Capacity = 8;
        var eight = FivePlants.Concat(new[] { "CHOMPER", "REPEATER" }).ToArray(); // + PEASHOOTER = 8
        var atDataCap = SeedChooserPolicy.Evaluate(data, definition, Profile(1, false, 4, eight));
        Assert.Equal(8, atDataCap.EffectiveCapacity);
        Assert.False(atDataCap.ShowChooser);
        Assert.Equal(8, atDataCap.AutoSeeds.Count);
        var over = SeedChooserPolicy.Evaluate(data, definition
            , Profile(1, false, 4, eight.Concat(new[] { "PUFF_SHROOM" }).ToArray()));
        Assert.Equal(8, over.Required);
        Assert.Equal(9, over.Pool.Count);
    }

    [Fact]
    public void FirstTime_RetailPredicate_LowFirstRunAuto_Level8OrFinishedChooser()
    {
        var data = Data;
        var sevenAvailable = FivePlants.Concat(new[] { "CHOMPER" }).ToArray();

        // 普通新档首轮 1-1：不选卡，自动 mNumPackets=min(6, GetSeedsAvailable(1)=1)。
        var fresh11 = Evaluate(data, 1, Profile(1, false, 0), SeedChooserPolicyKind.FirstTime);
        Assert.Equal(SeedChooserPolicyKind.FirstTime, fresh11.Policy);
        Assert.False(fresh11.ShowChooser);
        Assert.Equal(new[] { "PEASHOOTER" }, fresh11.AutoSeeds);
        Assert.Equal(1, fresh11.RetailSeedsAvailable);

        // 普通新档首轮 1-2（profile.Level=2）：GetSeedsAvailable=2，自动两卡。
        var fresh12 = Evaluate(data, 2, Profile(2, false, 0, "SUNFLOWER"), SeedChooserPolicyKind.FirstTime);
        Assert.False(fresh12.ShowChooser);
        Assert.Equal(new[] { "PEASHOOTER", "SUNFLOWER" }, fresh12.AutoSeeds);
        Assert.Equal(2, fresh12.RetailSeedsAvailable);

        // 原版 0x40bd30 依据的是关卡序号>7，而不是 unlocked>cap；1-8 即使全装得下也选卡。
        var firstTime8 = Evaluate(data, 8, Profile(8, false, 1, sevenAvailable), SeedChooserPolicyKind.FirstTime);
        Assert.True(firstTime8.ShowChooser);
        Assert.Equal(7, firstTime8.AvailableCount);
        Assert.Equal(7, firstTime8.EffectiveCapacity);
        Assert.Equal(7, firstTime8.Required);
        Assert.Equal(7, firstTime8.RetailSeedsAvailable);
        var product8 = Evaluate(data, 8, Profile(8, false, 1, sevenAvailable), SeedChooserPolicyKind.UnlockCount);
        Assert.False(product8.ShowChooser);
        Assert.Equal(7, product8.AutoSeeds.Count);

        // 通关过整轮冒险（AdventureFinished=true）后重玩 1-1：原版总是选卡，GetSeedsAvailable=49。
        var replay11 = Evaluate(data, 1, Profile(50, true, 0, "SUNFLOWER"), SeedChooserPolicyKind.FirstTime);
        Assert.True(replay11.ShowChooser);
        Assert.Equal(49, replay11.RetailSeedsAvailable);
        Assert.Equal(2, replay11.Required);
        Assert.Equal(new[] { "PEASHOOTER", "SUNFLOWER" }, replay11.Pool);
    }

    [Fact]
    public void FirstTime_CheatUnlocksAtFirstPass11_DoesNotFollowUnlockCount_AndUsesRetailNumPackets()
    {
        var data = Data;
        var sixUnlocked = FivePlants.Concat(new[] { "CHOMPER" }).ToArray(); // 7 available > cap 6
        var unlockCount = Evaluate(data, 1, Profile(1, false, 0, sixUnlocked), SeedChooserPolicyKind.UnlockCount);
        Assert.True(unlockCount.ShowChooser);
        var firstTime = Evaluate(data, 1, Profile(1, false, 0, sixUnlocked), SeedChooserPolicyKind.FirstTime);
        Assert.False(firstTime.ShowChooser);
        Assert.Equal(7, firstTime.AvailableCount);
        Assert.Equal(1, firstTime.RetailSeedsAvailable);
        Assert.Equal(new[] { "PEASHOOTER" }, firstTime.AutoSeeds);

        // 同一个首轮 1-1 关卡但存档进度已到 profile.Level=8：mNumPackets=min(cap6, GetSeedsAvailable(8)=7)=6，
        // 原版自动装前 6 个 seedIndex，不多带第 7 个。
        var progressed = Evaluate(data, 1, Profile(8, false, 0, sixUnlocked), SeedChooserPolicyKind.FirstTime);
        Assert.False(progressed.ShowChooser);
        Assert.Equal(6, progressed.AutoSeeds.Count);
        Assert.Equal(new[]
        {
            "PEASHOOTER", "SUNFLOWER", "CHERRY_BOMB", "WALL_NUT", "POTATO_MINE", "SNOW_PEA",
        }, progressed.AutoSeeds);
        Assert.DoesNotContain("CHOMPER", progressed.AutoSeeds);
    }

    [Fact]
    public void FirstTime_RetailGetSeedsAvailable_MatchesLocalFormulaTable()
    {
        var expected = new (int Level, int Seeds)[]
        {
            (1, 1), (2, 2), (3, 3), (4, 4), (5, 4), (6, 5), (7, 6), (8, 7), (9, 8), (10, 8),
            (11, 9), (20, 16), (50, 40),
        };
        foreach (var (level, seeds) in expected)
        {
            Assert.Equal(seeds, SeedChooserPolicy.RetailSeedsAvailable(new SeedChooserProfile { Level = level }));
        }
        Assert.Equal(49, SeedChooserPolicy.RetailSeedsAvailable(new SeedChooserProfile
        {
            Level = 3, AdventureFinished = true,
        }));
    }

    [Fact]
    public void PolicyPrecedence_CliOverridesDataOverridesGlobalEnvDefaultsUnlockCount()
    {
        Assert.Equal(SeedChooserPolicyKind.UnlockCount, SeedChooserPolicy.ResolvePolicy(null, null, null));
        Assert.Equal(SeedChooserPolicyKind.FirstTime, SeedChooserPolicy.ResolvePolicy(null, null, "first-time"));
        Assert.Equal(SeedChooserPolicyKind.FirstTime,
            SeedChooserPolicy.ResolvePolicy("first-time", null, "unlock-count"));
        Assert.Equal(SeedChooserPolicyKind.UnlockCount,
            SeedChooserPolicy.ResolvePolicy("first-time", "unlock-count", "first-time"));
        Assert.Equal(SeedChooserPolicyKind.UnlockCount,
            SeedChooserPolicy.ResolvePolicy("not-a-policy", "", "also-bad"));

        var data = Data;
        var definition = data.GetLevel(1).Definition;
        definition.Chooser = new LevelChooserFlowDefinition { Policy = "first-time" };
        var profile = Profile(1, false, 0, FivePlants.Concat(new[] { "CHOMPER" }).ToArray());
        var fromData = SeedChooserPolicy.Evaluate(data, definition, profile);
        Assert.Equal(SeedChooserPolicyKind.FirstTime, fromData.Policy);
        Assert.False(fromData.ShowChooser);
        var cliOverride = SeedChooserPolicy.Evaluate(data, definition, profile, SeedChooserPolicyKind.UnlockCount);
        Assert.Equal(SeedChooserPolicyKind.UnlockCount, cliOverride.Policy);
        Assert.True(cliOverride.ShowChooser);
    }

    [Fact]
    public void LegacyStaticFallback_RemainsAvailableOnlyWhenNoProfileSnapshotIsProvided()
    {
        var data = Data;
        var level1 = data.GetLevel(1).Definition;
        var plan1 = LevelInterpreter.Interpret(level1, data);
        Assert.Null(SeedChooserPolicy.LegacyDecision(data, level1, plan1));
        var level8 = data.GetLevel(8).Definition;
        var plan8 = LevelInterpreter.Interpret(level8, data);
        var legacy8 = SeedChooserPolicy.LegacyDecision(data, level8, plan8);
        Assert.NotNull(legacy8);
        Assert.True(legacy8!.ShowChooser);
        Assert.Equal(6, legacy8.Required);
        Assert.Equal(7, legacy8.Pool.Count);
        Assert.Equal(7, legacy8.Pool.Distinct().Count());
    }
}
