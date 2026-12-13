using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.Simulation;
using Xunit;

namespace PVZGodotZP.Core.Tests;

public class LevelFlowTests
{
    private static GameData Data => GameDataLoader.LoadEmbedded();

    [Fact]
    public void Level1_WithoutPlanting_TutorialBlocksSpawning()
    {
        var world = new World(Data, 1, 1234);

        while (world.Phase == GamePhase.Playing && world.Tick < 5000)
        {
            world.Step();
        }

        Assert.Equal(GamePhase.Playing, world.Phase);
        Assert.Equal(1, world.TutorialState);
        Assert.True(world.TutorialBlocksSpawning);
        Assert.Equal(0, world.AliveZombieCount());
        Assert.Equal(0, world.SunsFallen);
    }

    [Fact]
    public void Level1_Tutorial_FirstPlantSunThenSecondPlantCountdown100()
    {
        var world = new World(Data, 1, 1);
        world.Sun += 100; // 1-1 starts with 50; make the first 100-cost plant testable.
        Assert.True(world.SelectCard(0));
        Assert.Equal(2, world.TutorialState);
        Assert.NotNull(world.TryPlant(0, 4, 2));
        Assert.Equal(3, world.TutorialState);
        Assert.Equal(200, world.SkySunCountdown);
        Assert.True(world.TutorialBlocksSpawning);

        world.SpawnPlant(SimCombat.SeedPeashooter, 5, 2);
        Assert.Equal(4, world.TutorialState);
        Assert.False(world.TutorialBlocksSpawning);
        Assert.Equal(100, world.Waves.ZombieCountDown);
        Assert.Equal(100, world.Waves.ZombieCountDownStart);

        for (var i = 0; i < 100; i++)
        {
            world.Step();
        }

        Assert.Equal(1, world.Waves.CurrentWave);
        Assert.True(world.AliveZombieCount() > 0);
    }

    [Fact]
    public void FirstCountdownReplay_IsUsedOnReplayWorld()
    {
        var first = new World(Data, 2, 1);
        var replay = new World(Data, 2, 1, replay: true);
        Assert.Equal(5000, first.Waves.ZombieCountDown);
        Assert.Equal(1800, replay.Waves.ZombieCountDown);
        Assert.Equal(1800, new World(Data, 1, 1).Waves.ZombieCountDown);
        Assert.Equal(1800, new World(Data, 1, 1, replay: true).Waves.ZombieCountDown);
    }

    [Fact]
    public void Level1_WaveBudgets_ComposeFourWaves()
    {
        var world = new World(Data, 1, 1);
        var counts = Enumerable.Range(0, world.Waves.NumWaves)
            .Select(index => world.Waves.GetWave(index).Count)
            .ToArray();
        Assert.Equal(new[] { 1, 1, 1, 2 }, counts);
        Assert.Equal(5, counts.Sum());
    }

    [Fact]
    public void Level1_AutoPlay_EventuallyWins()
    {
        var world = new World(Data, 1, 7);
        world.AutoCollect = true;
        world.Sun += 100; // 1-1 starts with 50; seed the existing auto-play loop.

        while (world.Phase == GamePhase.Playing && world.Tick < 60000)
        {
            TryAutoPlant(world);
            world.Step();
        }

        Assert.Equal(GamePhase.Won, world.Phase);
        Assert.Contains(world.Events.Drain(), e => e.Type == (int)SimEventType.LevelWon);
    }

    [Fact]
    public void SameSeedAndSameAutoPlay_ProducesSameHash()
    {
        var a = RunAutoPlay(11, 6000);
        var b = RunAutoPlay(11, 6000);

        Assert.Equal(a.StateHash(), b.StateHash());
    }

    [Fact]
    public void DifferentSeed_ChangesHash()
    {
        Assert.NotEqual(RunAutoPlay(11, 2000).StateHash(), RunAutoPlay(12, 2000).StateHash());
    }

    private static World RunAutoPlay(uint seed, int ticks)
    {
        var world = new World(Data, 1, seed);
        world.AutoCollect = true;

        for (var i = 0; i < ticks && world.Phase == GamePhase.Playing; i++)
        {
            TryAutoPlant(world);
            world.Step();
        }

        return world;
    }

    private static void TryAutoPlant(World world)
    {
        if (world.Sun < 100)
        {
            return;
        }

        // Prefer a row that currently has a zombie; otherwise fill the first empty cell.
        foreach (var (_, zombie) in world.Zombies.Active())
        {
            if (zombie.Dead)
            {
                continue;
            }

            if (TryPlantInRow(world, zombie.Row))
            {
                return;
            }
        }

        for (var row = 0; row < world.Layout.Rows; row++)
        {
            if (TryPlantInRow(world, row))
            {
                return;
            }
        }
    }

    private static bool TryPlantInRow(World world, int row)
    {
        for (var column = 0; column < 3; column++)
        {
            if (SimQueries.FindPlantAt(world, column, row) is null && world.TryPlant(0, column, row) is not null)
            {
                return true;
            }
        }

        return false;
    }
}
