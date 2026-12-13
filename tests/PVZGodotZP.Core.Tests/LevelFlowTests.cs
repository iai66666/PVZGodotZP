using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.Simulation;
using Xunit;

namespace PVZGodotZP.Core.Tests;

public class LevelFlowTests
{
    private static GameData Data => GameDataLoader.LoadEmbedded();

    [Fact]
    public void Level1_WithoutPlanting_EventuallyLoses()
    {
        var world = new World(Data, 1, 1234);

        while (world.Phase == GamePhase.Playing && world.Tick < 40000)
        {
            world.Step();
        }

        Assert.Equal(GamePhase.Lost, world.Phase);
        Assert.Contains(world.Events.Drain(), e => e.Type == (int)SimEventType.LevelLost);
    }

    [Fact]
    public void Level1_AutoPlay_EventuallyWins()
    {
        var world = new World(Data, 1, 7);
        world.AutoCollect = true;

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
