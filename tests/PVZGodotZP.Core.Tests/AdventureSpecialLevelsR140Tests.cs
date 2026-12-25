using System;
using System.Linq;
using PVZGodotZP.Data;
using PVZGodotZP.Level; // r141: missing namespace import made Core.Tests fail to compile (LevelSceneRoute)
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>r140: original adventure x-5 / x-10 are special seed-source levels. Every currently
/// routed level at Sub 5 or 10 must bypass the normal chooser UI; 1-5 wallnut bowling (conveyor),
/// 2-5 whack-a-zombie (locked 3 seeds), 3-5 little trouble (conveyor) and the tenth levels
/// (1-10/2-10/3-10 MiniBoss conveyors) all satisfy this. 3-10 was the one still incorrectly
/// carrying 3-9's 24-card chooser and firstCountdown1800.</summary>
public class AdventureSpecialLevelsR140Tests
{
    [Fact]
    public void RoutedFiveAndTenLevels_AreSpecialSeedSources_NoNormalChooser()
    {
        var data = GameDataLoader.LoadEmbedded();
        var specials = data.Levels
            .Where(l => LevelSceneRoute.IsImplemented(l.Definition, data) && (l.Definition.Sub == 5 || l.Definition.Sub == 10))
            .Select(l => l.Definition)
            .OrderBy(d => d.Index)
            .ToList();
        Assert.Equal(new[] { "1-5", "1-10", "2-5", "2-10", "3-5", "3-10", "4-5", "4-10", "5-5", "5-10" }, specials.Select(d => d.Id).ToArray());
        foreach (var def in specials)
        {
            var plan = LevelInterpreter.Interpret(def, data);
            Assert.NotNull(def.SeedBank);
            Assert.True(def.SeedBank.Chooser is null, def.Id + " must not have a seed chooser");
            Assert.NotEqual("chooser", def.SeedBank.Mode);
            Assert.NotEqual(CardSelectionMode.Chooser, plan.CardSelection);
            Assert.Equal(0, plan.ChooserRequired);
            Assert.Empty(plan.ChooserPoolSeedIndices);
        }

        Assert.Equal("wallnut_bowling", data.GetLevel(5).Definition.MinigameMode);
        Assert.Equal("whack_a_zombie", data.GetLevel(15).Definition.MinigameMode);
        Assert.Equal("little_trouble", data.GetLevel(25).Definition.MinigameMode);
        Assert.Equal("scary_potter", data.GetLevel(35).Definition.MinigameMode);

        foreach (var id in new[] { "1-5", "1-10", "2-10", "3-5", "3-10" })
        {
            var def = data.GetLevel(id == "1-5" ? 5 : id == "1-10" ? 10 : id == "2-10" ? 20 : id == "3-5" ? 25 : 30).Definition;
            var plan = LevelInterpreter.Interpret(def, data);
            Assert.Equal("conveyor", def.SeedBank.Mode);
            Assert.Equal(CardSelectionMode.Conveyor, plan.CardSelection);
            Assert.Equal("weighted_pool", plan.ConveyorMode);
            Assert.NotNull(def.Conveyor);
            Assert.True(def.Conveyor!.Enabled);
            Assert.True(def.Conveyor.Free);
            Assert.Equal(10, def.Conveyor.SlotCapacity);
        }
    }

    [Fact]
    public void Level310_IsConveyor_NotChooser_WithOriginalPoolWeightsAndTiming()
    {
        var data = GameDataLoader.LoadEmbedded();
        var def = data.GetLevel(30).Definition;
        var plan = LevelInterpreter.Interpret(def, data);
        Assert.Equal("3-10", def.Id);
        Assert.Equal("conveyor", def.SeedBank.Mode);
        Assert.Equal(CardSelectionMode.Conveyor, plan.CardSelection);
        Assert.Equal("weighted_pool", plan.ConveyorMode);
        Assert.Null(def.SeedBank.Chooser);
        Assert.Equal(10, def.Presentation!.SeedBankSlots);
        Assert.Equal(10, def.Conveyor!.SlotCapacity);
        Assert.Equal(100, plan.Waves.FirstCountdownTicks);
        Assert.Equal("conveyer", def.Music.Track);
        Assert.Equal(15.998549d, def.Music.LoopOffsetSeconds, 6);
    }
}
