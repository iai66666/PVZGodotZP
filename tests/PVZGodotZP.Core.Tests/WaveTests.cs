using PVZGodotZP.Data;
using PVZGodotZP.Simulation;
using Xunit;

namespace PVZGodotZP.Core.Tests;

public class WaveTests
{
    private static GameData Data => GameDataLoader.LoadEmbedded();

    [Fact]
    public void Level1_HasFourWaves_Level2HasSix()
    {
        // 1.0.0.1051 gZombieWaves[0] == 4 (Ghidra 0x6A34E8); the old 5 came from a placeholder table.
        Assert.Equal(4, new World(Data, 1, 1).Waves.NumWaves);
        Assert.Equal(6, new World(Data, 2, 1).Waves.NumWaves);
    }

    [Fact]
    public void Level1_FirstWaveSpawnsOnTutorialCountdown100()
    {
        var world = new World(Data, 1, 1);
        UnlockLevel1Tutorial(world);

        for (var i = 0; i < 99; i++)
        {
            world.Step();
        }

        Assert.Equal(0, world.AliveZombieCount());

        world.Step();

        Assert.Equal(100, world.Tick);
        Assert.True(world.AliveZombieCount() > 0);
        Assert.Equal(world.Waves.GetWave(0).Count, world.AliveZombieCount());
    }

    [Fact]
    public void Level2_FirstWaveSpawnsOnTick5000()
    {
        var world = new World(Data, 2, 1);

        for (var i = 0; i < 4999; i++)
        {
            world.Step();
        }

        Assert.Equal(0, world.AliveZombieCount());
        world.Step();
        Assert.Equal(5000, world.Tick);
        Assert.True(world.AliveZombieCount() > 0);
    }

    [Fact]
    public void Level1_WavesContainOnlyPlainZombiesAndNoFlag()
    {
        var world = new World(Data, 1, 1);

        for (var wave = 0; wave < world.Waves.NumWaves; wave++)
        {
            var types = world.Waves.GetWave(wave);
            Assert.All(types, t => Assert.Equal(SimCombat.ZombieNormal, t));
        }
    }

    [Fact]
    public void Level2_FinalWaveContainsFlagZombie()
    {
        var world = new World(Data, 2, 1);
        var final = world.Waves.GetWave(world.Waves.NumWaves - 1);

        Assert.Contains(SimCombat.ZombieFlag, final);
    }

    [Fact]
    public void Level3_IntroducesConehead()
    {
        var world = new World(Data, 3, 1);
        var introWave = world.Waves.GetWave(world.Waves.NumWaves / 2);

        Assert.Contains(SimCombat.ZombieCone, introWave);
    }

    [Fact]
    public void Level6_IntroducesPoleVaulter_Level8Bucket()
    {
        var six = new World(Data, 6, 1);
        var eight = new World(Data, 8, 1);

        Assert.Contains(SimCombat.ZombiePoleVaulter, six.Waves.GetWave(six.Waves.NumWaves / 2));
        Assert.Contains(SimCombat.ZombieBucket, eight.Waves.GetWave(eight.Waves.NumWaves - 1));
    }

    [Fact]
    public void AllWavesRespectTheFiftyZombieLimit()
    {
        for (var level = 1; level <= 10; level++)
        {
            var world = new World(Data, level, 1);
            for (var wave = 0; wave < world.Waves.NumWaves; wave++)
            {
                // 1-1 has two authored zombie waves plus two empty pacing waves.
                Assert.InRange(world.Waves.GetWave(wave).Count, 0, 50);
            }
        }
    }

    [Fact]
    public void Levels1To10_HaveExplicitAllowedZombieLists()
    {
        for (var level = 1; level <= 10; level++)
        {
            Assert.NotEmpty(Data.GetLevel(level).AllowedZombies);
        }
    }

    [Fact]
    public void FirstWave_SetsHealthThresholdBetween50And65Percent()
    {
        var world = new World(Data, 1, 1);
        UnlockLevel1Tutorial(world);
        while (world.Tick < 100)
        {
            world.Step();
        }

        Assert.InRange(world.Waves.ZombieHealthToNextWave, 135, 175); // 0.5..0.65 * 270 HP
    }

    [Fact]
    public void WaveSpawn_EmitsWaveStartedEvent()
    {
        var world = new World(Data, 1, 1);
        UnlockLevel1Tutorial(world);
        while (world.Tick < 100)
        {
            world.Step();
        }

        var events = world.Events.Drain();
        Assert.Contains(events, e => e.Type == (int)SimEventType.WaveStarted && e.A == 0);
    }

    private static void UnlockLevel1Tutorial(World world)
    {
        world.SpawnPlant(SimCombat.SeedPeashooter, 4, 2);
        world.SpawnPlant(SimCombat.SeedPeashooter, 5, 2);
        Assert.Equal(4, world.TutorialState);
        Assert.Equal(100, world.Waves.ZombieCountDown);
    }
}
