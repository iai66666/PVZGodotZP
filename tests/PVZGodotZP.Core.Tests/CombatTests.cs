using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.Simulation;
using Xunit;

namespace PVZGodotZP.Core.Tests;

public class CombatTests
{
    private static GameData Data => GameDataLoader.LoadEmbedded();

    [Fact]
    public void Level1_StartsWith50SunAndOneCard()
    {
        var world = new World(Data, 1, 1);

        Assert.Equal(50, world.Sun);
        Assert.True(world.Cards[0].Active);
        Assert.Equal(SimCombat.SeedPeashooter, world.Cards[0].SeedIndex);
        Assert.False(world.Cards[1].Active);
    }

    [Fact]
    public void Level1_OnlyCenterGrassRowIsPlayable()
    {
        var world = new World(Data, 1, 1);

        Assert.Equal(new[] { 2 }, world.PlayableRows);
        Assert.Null(world.TryPlant(0, 0, 0));
        world.Sun += 100; // The current peashooter costs 100; 1-1 starts with 50.
        Assert.NotNull(world.TryPlant(0, 0, 2));

        var mowerCount = 0;
        foreach (var (_, mower) in world.Mowers.Active())
        {
            mowerCount++;
            Assert.Equal(2, mower.Row);
        }

        Assert.Equal(1, mowerCount);
    }

    [Fact]
    public void TryPlant_DeductsSunStartsCooldownAndBlocksReplant()
    {
        var world = new World(Data, 1, 1);

        world.Sun += 100; // 1-1 starts with 50; make the 100-cost plant affordable.
        Assert.True(world.SelectCard(0));
        var id = world.TryPlantSelected(0, 2);

        Assert.NotNull(id);
        Assert.Equal(50, world.Sun);
        Assert.Equal(750, world.Cards[0].CooldownTicks);
        Assert.Equal(1, world.Plants.Count);
        Assert.Null(world.TryPlant(0, 1, 2));
    }

    [Fact]
    public void TryPlant_RepeaterCostsMoreThanStartingSun()
    {
        var world = new World(Data, 1, 1);
        world.SetCard(1, SimCombat.SeedRepeater, startCooldown: false); // 200 > 50

        Assert.Null(world.TryPlant(1, 0, 2));
        Assert.Equal(50, world.Sun);
    }

    [Fact]
    public void TryPlant_ExactCostIsAllowed()
    {
        var world = new World(Data, 1, 1);
        world.Sun += 100; // 1-1 starts with 50; make 150 the exact cost.
        world.SetCard(1, SimCombat.SeedCherryBomb, startCooldown: false); // 150 == sun

        Assert.NotNull(world.TryPlant(1, 0, 2));
        Assert.Equal(0, world.Sun);
    }

    [Fact]
    public void TryPlant_OccupiedCellFails()
    {
        var world = new World(Data, 1, 1);
        world.SpawnPlant(SimCombat.SeedPeashooter, 0, 2);
        world.SetCard(1, SimCombat.SeedPeashooter, startCooldown: false);

        Assert.Null(world.TryPlant(1, 0, 2));
    }

    [Fact]
    public void Shovel_RemovesPlantWithoutRefund()
    {
        var world = new World(Data, 1, 1);
        world.SpawnPlant(SimCombat.SeedPeashooter, 2, 1);

        Assert.True(world.TryShovel(2, 1));
        Assert.Equal(0, world.Plants.Count);
        Assert.False(world.TryShovel(2, 1));
    }

    [Fact]
    public void Peashooter_FirstHitDeals20Damage()
    {
        var world = new World(Data, 1, 1);
        world.SpawnPlant(SimCombat.SeedPeashooter, 0, 0);
        var zombieId = world.SpawnZombie(SimCombat.ZombieNormal, 0, 700f);

        for (var i = 0; i < 400; i++)
        {
            world.Step();
            if (world.Zombies.TryGet(zombieId, out var z) && z.Health < 270)
            {
                break;
            }
        }

        Assert.True(world.Zombies.TryGet(zombieId, out var zombie));
        Assert.Equal(250, zombie.Health);
    }

    [Fact]
    public void Peashooter_FiresEvery150Ticks()
    {
        var world = new World(Data, 1, 1);
        world.SpawnPlant(SimCombat.SeedPeashooter, 0, 0);
        world.SpawnZombie(SimCombat.ZombieNormal, 0, 700f);

        for (var i = 0; i < 600; i++)
        {
            world.Step();
        }

        var shots = world.Events.Drain().Count(e => e.Type == (int)SimEventType.Shoot);
        Assert.Equal(4, shots); // ticks 1, 151, 301, 451
    }

    [Fact]
    public void SnowPea_AppliesChill()
    {
        var world = new World(Data, 1, 1);
        world.SpawnPlant(SimCombat.SeedSnowPea, 0, 0);
        var zombieId = world.SpawnZombie(SimCombat.ZombieNormal, 0, 700f);

        for (var i = 0; i < 300; i++)
        {
            world.Step();
        }

        Assert.True(world.Zombies.TryGet(zombieId, out var zombie));
        Assert.InRange(zombie.ChilledTicks, 1, 1000);
    }

    [Fact]
    public void ConeHelmet_AbsorbsDamageBeforeBody()
    {
        var world = new World(Data, 1, 1);
        world.SpawnPlant(SimCombat.SeedPeashooter, 0, 0);
        var zombieId = world.SpawnZombie(SimCombat.ZombieCone, 0, 700f);

        for (var i = 0; i < 300; i++)
        {
            world.Step();
            if (world.Zombies.TryGet(zombieId, out var z) && z.HelmetHealth < 370)
            {
                break;
            }
        }

        Assert.True(world.Zombies.TryGet(zombieId, out var zombie));
        Assert.Equal(350, zombie.HelmetHealth);
        Assert.Equal(270, zombie.Health);
    }

    [Fact]
    public void Zombie_EatsAt100DamagePer100Ticks()
    {
        var world = new World(Data, 1, 1);
        var plantId = world.SpawnPlant(SimCombat.SeedWallNut, 1, 0);
        var zombieId = world.SpawnZombie(SimCombat.ZombieNormal, 0, 200f);

        for (var i = 0; i < 300 && world.Zombies.TryGet(zombieId, out var z) && z.Phase != ZombiePhase.Eating; i++)
        {
            world.Step();
        }

        Assert.True(world.Zombies.TryGet(zombieId, out var eater));
        Assert.Equal(ZombiePhase.Eating, eater.Phase);
        Assert.True(world.Plants.TryGet(plantId, out var plant));
        var before = plant.Health;

        for (var i = 0; i < 100; i++)
        {
            world.Step();
        }

        Assert.Equal(before - 100, plant.Health);
    }

    [Fact]
    public void PoleVaulter_JumpsOverPlantWithoutEatingIt()
    {
        var world = new World(Data, 1, 1);
        RemoveMower(world, 0);
        var plantId = world.SpawnPlant(SimCombat.SeedWallNut, 1, 0);
        var zombieId = world.SpawnZombie(SimCombat.ZombiePoleVaulter, 0, 200f);

        for (var i = 0; i < 160; i++)
        {
            world.Step();
        }

        Assert.True(world.Plants.TryGet(plantId, out var plant));
        Assert.False(plant.Dead);
        Assert.True(world.Zombies.TryGet(zombieId, out var zombie));
        Assert.True(zombie.Vaulted);
        Assert.True(zombie.X < 100f);
    }

    [Fact]
    public void CherryBomb_ExplodesAfter1200Ticks()
    {
        var world = new World(Data, 1, 1);
        var plantId = world.SpawnPlant(SimCombat.SeedCherryBomb, 1, 2);
        var zombieId = world.SpawnZombie(SimCombat.ZombieNormal, 2, 200f);
        world.Zombies.TryGet(zombieId, out var zombie);
        zombie!.Speed = 0f;

        for (var i = 0; i < 1200; i++)
        {
            world.Step();
        }

        Assert.False(world.Plants.TryGet(plantId, out _));
        Assert.False(world.Zombies.TryGet(zombieId, out _));
    }

    [Fact]
    public void PotatoMine_ArmsThenExplodesOnContact()
    {
        var world = new World(Data, 1, 1);
        var plantId = world.SpawnPlant(SimCombat.SeedPotatoMine, 2, 2);
        var zombieId = world.SpawnZombie(SimCombat.ZombieNormal, 2, 279f);
        world.Zombies.TryGet(zombieId, out var zombie);
        zombie!.Speed = 0f;

        for (var i = 0; i < 1600; i++)
        {
            world.Step();
        }

        Assert.False(world.Plants.TryGet(plantId, out _));
        Assert.False(world.Zombies.TryGet(zombieId, out _));
    }

    [Fact]
    public void Sunflower_ProducesSunBetween2350And2500Ticks()
    {
        var world = new World(Data, 1, 1);
        world.SpawnPlant(SimCombat.SeedSunflower, 0, 0);
        var firstPlantSunTick = -1;

        for (var i = 0; i < 2600; i++)
        {
            world.Step();
            if (firstPlantSunTick < 0)
            {
                foreach (var (_, coin) in world.Coins.Active())
                {
                    if (coin.Motion == CoinMoveKind.Plant)
                    {
                        firstPlantSunTick = world.Tick;
                        break;
                    }
                }
            }
        }

        Assert.InRange(firstPlantSunTick, SimCombat.SunflowerMin, SimCombat.SunflowerMax);
    }

    [Fact]
    public void SkySun_FirstSpawnIsBetween425And700Ticks()
    {
        var world = new World(Data, 2, 1);
        var firstSunTick = -1;

        for (var i = 0; i < 800; i++)
        {
            world.Step();
            if (firstSunTick < 0 && world.Coins.Count > 0)
            {
                firstSunTick = world.Tick;
            }
        }

        Assert.InRange(firstSunTick, SimCombat.SkySunFirstMin, SimCombat.SkySunFirstMax - 1);
    }

    [Fact]
    public void CollectSun_Adds25AndRemovesCoin()
    {
        var world = new World(Data, 2, 1);
        var guard = 0;
        while (world.Coins.Count == 0 && guard++ < 1000)
        {
            world.Step();
        }

        EntityId coinId = default;
        foreach (var (id, _) in world.Coins.Active())
        {
            coinId = id;
            break;
        }

        var before = world.Sun;
        Assert.True(world.CollectSun(coinId));
        Assert.Equal(before + 25, world.Sun);
        Assert.False(world.Coins.TryGet(coinId, out _));
    }

    [Fact]
    public void CardCooldown_UsesPlantRechargeTiers()
    {
        var world = new World(Data, 1, 1) { Sun = 10000 };
        world.SetCard(1, SimCombat.SeedWallNut, startCooldown: false);
        world.SetCard(2, SimCombat.SeedCherryBomb, startCooldown: false);

        Assert.NotNull(world.TryPlant(1, 0, 2));
        Assert.Equal(3000, world.Cards[1].CooldownTicks);

        Assert.NotNull(world.TryPlant(2, 1, 2));
        Assert.Equal(5000, world.Cards[2].CooldownTicks);
    }

    [Fact]
    public void BucketHelmet_AbsorbsDamageBeforeBody()
    {
        var world = new World(Data, 1, 1);
        world.SpawnPlant(SimCombat.SeedPeashooter, 0, 0);
        var zombieId = world.SpawnZombie(SimCombat.ZombieBucket, 0, 700f);

        for (var i = 0; i < 300; i++)
        {
            world.Step();
            if (world.Zombies.TryGet(zombieId, out var z) && z.HelmetHealth < 1100)
            {
                break;
            }
        }

        Assert.True(world.Zombies.TryGet(zombieId, out var zombie));
        Assert.Equal(1080, zombie.HelmetHealth);
        Assert.Equal(270, zombie.Health);
    }

    [Fact]
    public void Mower_TriggersOnZombieAndKillsIt()
    {
        var world = new World(Data, 1, 1);
        var zombieId = world.SpawnZombie(SimCombat.ZombieNormal, 2, 30f);

        world.Step();

        Assert.False(world.Zombies.TryGet(zombieId, out _));
        var events = world.Events.Drain();
        Assert.Contains(events, e => e.Type == (int)SimEventType.MowerTriggered);
        Assert.Contains(events, e => e.Type == (int)SimEventType.ZombieDied);
    }

    [Fact]
    public void Sun_Expires750TicksAfterLanding()
    {
        var world = new World(Data, 1, 1);
        var coinId = world.SpawnSun(100f, 60f, CoinMoveKind.Sky, 100f, 0.67f, 0f, 0f, 25);

        for (var i = 0; i < 200 && world.Coins.TryGet(coinId, out var coin) && coin.CoinState == CoinState.Falling; i++)
        {
            world.Step();
        }

        Assert.True(world.Coins.TryGet(coinId, out var landed));
        Assert.Equal(CoinState.Idle, landed.CoinState);

        for (var i = 0; i < SimCombat.SunLifeTicks - 1; i++)
        {
            world.Step();
        }

        Assert.True(world.Coins.TryGet(coinId, out _));
        world.Step();
        Assert.False(world.Coins.TryGet(coinId, out _));
    }

    [Fact]
    public void SecondSkySun_UsesGrowthFormulaRange()
    {
        var world = new World(Data, 2, 1);
        while (world.Coins.Count == 0)
        {
            world.Step();
        }

        Assert.InRange(world.SkySunCountdown, 435, 709);
    }
    [Fact]
    public void Chomper_SwallowsZombieAfterBite()
    {
        var world = new World(Data, 1, 1);
        var plantId = world.SpawnPlant(SimCombat.SeedChomper, 1, 0);
        var zombieId = world.SpawnZombie(SimCombat.ZombieNormal, 0, 200f);
        world.Zombies.TryGet(zombieId, out var zombie);
        zombie!.Speed = 0f;

        for (var i = 0; i < 60; i++)
        {
            world.Step();
        }

        Assert.False(world.Zombies.TryGet(zombieId, out _));
        Assert.True(world.Plants.TryGet(plantId, out var plant));
        Assert.Equal(2, plant.State); // digesting
    }

    [Fact]
    public void Repeater_FiresTwoPeasPerCycle()
    {
        var world = new World(Data, 1, 1);
        world.SpawnPlant(SimCombat.SeedRepeater, 0, 0);
        world.SpawnZombie(SimCombat.ZombieNormal, 0, 700f);

        for (var i = 0; i < 100; i++)
        {
            world.Step();
        }

        var shots = world.Events.Drain().Count(e => e.Type == (int)SimEventType.Shoot);
        Assert.Equal(2, shots); // tick 1 and the 15-tick burst
    }
    private static void RemoveMower(World world, int row)
    {
        var ids = new List<EntityId>();
        foreach (var (id, mower) in world.Mowers.Active())
        {
            if (mower.Row == row)
            {
                ids.Add(id);
            }
        }

        foreach (var id in ids)
        {
            world.Mowers.Free(id);
        }
    }
}
