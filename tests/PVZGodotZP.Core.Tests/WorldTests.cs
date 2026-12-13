using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.Simulation;
using Xunit;

namespace PVZGodotZP.Core.Tests;

public class WorldTests
{
    private static GameData Data => GameDataLoader.LoadEmbedded();

    [Fact]
    public void Level1_StartsWith150SunAndFiveRows()
    {
        var world = new World(Data, 1, 12345);

        Assert.Equal(150, world.Sun);
        Assert.Equal(5, world.Layout.Rows);
        Assert.Equal(TerrainKind.Day, world.Layout.Terrain);
        Assert.Equal(0, world.Tick);
    }

    [Fact]
    public void CardCooldown_CountsDownAtOneTickPerStep()
    {
        var world = new World(Data, 1, 1);
        world.SetCard(0, 0); // peashooter, 750 ticks

        Assert.Equal(750, world.Cards[0].CooldownTicks);

        world.Step();
        Assert.Equal(749, world.Cards[0].CooldownTicks);

        for (var i = 0; i < 749; i++)
        {
            world.Step();
        }

        Assert.Equal(0, world.Cards[0].CooldownTicks);
        Assert.True(world.Cards[0].IsReady);
    }

    [Fact]
    public void SpawnPlant_UsesGridCoordinates()
    {
        var world = new World(Data, 1, 1);
        var id = world.SpawnPlant(0, 3, 2);

        Assert.True(world.Plants.TryGet(id, out var plant));
        Assert.Equal(280f, plant.X);
        Assert.Equal(280f, plant.Y);
        Assert.Equal(2, plant.Row);
        Assert.Equal(3, plant.Column);
        Assert.Equal(300, plant.Health);
    }

    [Fact]
    public void SpawnZombie_StartsRightOfLawnWithRandomOffset()
    {
        var world = new World(Data, 1, 77);
        var id = world.SpawnZombie(2, 0); // conehead

        Assert.True(world.Zombies.TryGet(id, out var zombie));
        Assert.InRange(zombie.X, 780f, 819f);
        Assert.Equal(80f, zombie.Y);
        Assert.Equal(270, zombie.Health);
        Assert.Equal(370, zombie.HelmetHealth);
    }

    [Fact]
    public void SpawnPlant_OutOfBoundsThrows()
    {
        var world = new World(Data, 1, 1);

        Assert.Throws<ArgumentOutOfRangeException>(() => world.SpawnPlant(0, 9, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => world.SpawnPlant(0, 0, 5));
    }

    [Fact]
    public void Pipeline_RunsSystemsInFixedOrder()
    {
        var world = new World(Data, 1, 1);
        var log = new List<SimSystemId>();
        var reverse = SimSystemOrder.Fixed.Reverse().ToArray();

        foreach (var id in reverse)
        {
            world.Pipeline.Set(id, new RecordingSystem(id, log));
        }

        world.Step();

        Assert.Equal(SimSystemOrder.Fixed, log);
    }

    [Fact]
    public void SameSeed_ProducesStableHashAfter1000Ticks()
    {
        var a = BuildSampleWorld(2026);
        var b = BuildSampleWorld(2026);

        Assert.Equal(1000, a.Tick);
        Assert.Equal(a.StateHash(), b.StateHash());
    }

    [Fact]
    public void DifferentSeed_ChangesSpawnPositionsAndHash()
    {
        var a = BuildSampleWorld(1);
        var b = BuildSampleWorld(2);

        Assert.NotEqual(a.StateHash(), b.StateHash());
    }

    [Fact]
    public void Hash_ChangesWhenStateChanges()
    {
        var world = new World(Data, 1, 1);
        var before = world.StateHash();
        world.Sun += 25;

        Assert.NotEqual(before, world.StateHash());
    }

    private static World BuildSampleWorld(uint seed)
    {
        var world = new World(Data, 1, seed);
        world.SetCard(0, 0);
        world.SetCard(1, 1);
        world.SpawnPlant(0, 0, 0);
        world.SpawnPlant(1, 1, 2);
        world.SpawnZombie(0, 0);
        world.SpawnZombie(2, 4);
        world.SpawnMower(0);
        world.SpawnCoin(0, 25, 100f, 60f);

        for (var i = 0; i < 1000; i++)
        {
            world.Step();
        }

        return world;
    }

    private sealed class RecordingSystem : ISimSystem
    {
        private readonly SimSystemId _id;
        private readonly List<SimSystemId> _log;

        public RecordingSystem(SimSystemId id, List<SimSystemId> log)
        {
            _id = id;
            _log = log;
        }

        public void Update(World world) => _log.Add(_id);
    }
}
