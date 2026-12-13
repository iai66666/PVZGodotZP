using System.Text.Json.Nodes;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.Simulation;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>
/// Conformance against wave-re's Ghidra-derived composition vectors
/// (tests/PVZGodotZP.Core.Tests/Fixtures/wave_composition_vectors.json).
/// </summary>
public class WaveBudgetComposerTests
{
    [Fact]
    public void ComposesExactlyTheReverseEngineeredCompositionVectors()
    {
        var data = GameDataLoader.LoadEmbedded();
        var zombiesByType = data.Zombies.ToDictionary(zombie => zombie.TypeIndex);
        var fixturePath = Path.Combine(AppContext.BaseDirectory, "Fixtures", "wave_composition_vectors.json");
        Assert.True(File.Exists(fixturePath), $"missing fixture: {fixturePath}");

        var fixture = JsonNode.Parse(File.ReadAllText(fixturePath))!;
        var composition = fixture["composition"]!.AsArray();
        Assert.Equal(10, composition.Count);

        foreach (var vector in composition)
        {
            var levelId = vector!["level"]!.GetValue<string>();
            var seed = (uint)vector["seed"]!.GetValue<int>();
            var level = data.Levels.First(item => item.Id == levelId);
            var plan = LevelInterpreter.Interpret(level, data);
            Assert.NotNull(plan.Waves.Points);
            Assert.NotEmpty(plan.Waves.Points!.Budgets);

            var waves = WaveBudgetComposer.Compose(plan.Waves.Points, zombiesByType, new Mt19937(seed));
            var expected = vector["waves"]!.AsArray();
            Assert.Equal(expected.Count, waves.Count);

            for (var waveIndex = 0; waveIndex < expected.Count; waveIndex++)
            {
                var expectedIds = expected[waveIndex]!.AsArray()
                    .Select(node => node!.GetValue<string>())
                    .ToArray();
                var actualIds = waves[waveIndex]
                    .Select(typeIndex => data.GetZombie(typeIndex).Id)
                    .ToArray();
                Assert.Equal(expectedIds, actualIds);
            }
        }
    }

    [Fact]
    public void ComposerReturnsEmptyWhenBudgetsAreEmpty()
    {
        var data = GameDataLoader.LoadEmbedded();
        var rules = new ResolvedPointRules
        {
            Budgets = Array.Empty<PlannedWaveBudget>(),
            AllowedZombieTypeIndices = new[] { SimCombat.ZombieNormal },
        };

        var waves = WaveBudgetComposer.Compose(
            rules,
            data.Zombies.ToDictionary(zombie => zombie.TypeIndex),
            new Mt19937(1));

        Assert.Empty(waves);
    }
}
