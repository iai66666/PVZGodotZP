using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.Simulation;
using Xunit;

namespace PVZGodotZP.Core.Tests;

/// <summary>
/// Night vertical slice (2-1 evidence: work/pvz_research/evidence/night.md).
/// All behaviour is driven by level JSON / plant and zombie defs, never by level ids.
/// </summary>
public class NightLevelTests
{
    private static GameData Data => GameDataLoader.LoadEmbedded();

    [Fact]
    public void NightLevel_DisablesSkySun_DayLevelKeepsIt()
    {
        var night = new World(Data, 11, 12345);
        Assert.True(night.IsNightLevel);
        Assert.False(night.SkySunEnabled);
        Assert.Equal(0, night.SkySunCountdown);

        for (var tick = 0; tick < 3000; tick++)
        {
            night.Step();
        }

        var skySuns = 0;
        foreach (var (_, coin) in night.Coins.Active())
        {
            if (coin.Motion == CoinMoveKind.Sky)
            {
                skySuns++;
            }
        }

        Assert.Equal(0, skySuns);
        Assert.Equal(50, night.Sun); // JSON startingSun is unchanged for 2-1

        var day = new World(Data, 2, 12345);
        Assert.False(day.IsNightLevel);
        Assert.True(day.SkySunEnabled);
        Assert.InRange(day.SkySunCountdown, SimCombat.SkySunFirstMin, SimCombat.SkySunFirstMax - 1);
    }

    [Fact]
    public void Graves_AreSpawnedFromJson_AndBlockPlanting()
    {
        var world = new World(Data, 11, 7);

        Assert.Equal(4, world.Graves.Count);
        Assert.Equal(1, world.Graves.Count(grave => grave.Column == 6));
        Assert.Equal(1, world.Graves.Count(grave => grave.Column == 7));
        Assert.Equal(2, world.Graves.Count(grave => grave.Column == 8));
        Assert.All(world.Graves, grave => Assert.InRange(grave.Row, 0, world.Layout.Rows - 1));
        Assert.All(world.Graves, grave => Assert.InRange(grave.Counter, -49, 0));
        // Two gravestones in column 8 must occupy distinct rows (CanAddGraveStoneAt).
        Assert.Equal(2, world.Graves.Where(grave => grave.Column == 8).Select(grave => grave.Row).Distinct().Count());

        // 2-1 uses a chooser seed bank, so give the player a Puff-shroom card explicitly.
        world.SetCard(0, SimCombat.SeedPuffShroom, startCooldown: false);

        var grave = world.Graves[0];
        Assert.True(world.IsGraveAt(grave.Column, grave.Row));
        Assert.Null(world.TryPlant(0, grave.Column, grave.Row)); // grave blocks planting

        world.Sun = 0; // Puff-shroom must be plantable with 0 sun
        var planted = world.TryPlant(0, 0, 0);
        Assert.NotNull(planted);
        Assert.Equal(0, world.Sun);

        // 2-2 and 2-3 declare the same four grave sites.
        Assert.Equal(4, new World(Data, 12, 1).Graves.Count);
        Assert.Equal(4, new World(Data, 13, 1).Graves.Count);
        // Day levels have no graves in their JSON.
        Assert.Empty(new World(Data, 2, 1).Graves);
    }

    [Fact]
    public void PuffShroom_SleepsByDay_AttacksAtNight()
    {
        var puff = Data.GetPlant(SimCombat.SeedPuffShroom);
        Assert.Equal("PUFF_SHROOM", puff.Id);
        Assert.Equal(0, puff.Cost);
        Assert.True(puff.Nocturnal);
        Assert.Equal("PUFF", puff.Projectile);

        var day = new World(Data, 2, 1);
        var dayPuff = day.SpawnPlant(SimCombat.SeedPuffShroom, 0, 0);
        var dayZombie = day.SpawnZombie(SimCombat.ZombieNormal, 0, 200f);
        for (var tick = 0; tick < 200; tick++)
        {
            day.Step();
        }

        Assert.True(day.Plants.TryGet(dayPuff, out var sleeping));
        Assert.True(sleeping.Sleeping);
        Assert.True(day.Zombies.TryGet(dayZombie, out var dayTarget));
        Assert.Equal(270, dayTarget.Health);
        Assert.DoesNotContain(day.Events.Drain(), simEvent => simEvent.Type == (int)SimEventType.Shoot);

        var night = new World(Data, 11, 1);
        var nightPuff = night.SpawnPlant(SimCombat.SeedPuffShroom, 0, 0);
        var nightZombie = night.SpawnZombie(SimCombat.ZombieNormal, 0, 200f);
        for (var tick = 0; tick < 200; tick++)
        {
            night.Step();
        }

        Assert.True(night.Plants.TryGet(nightPuff, out var awake));
        Assert.False(awake.Sleeping);
        Assert.Contains(night.Events.Drain(),
            simEvent => simEvent.Type == (int)SimEventType.Shoot && simEvent.A == SimCombat.ProjectilePuff);
        Assert.True(night.Zombies.TryGet(nightZombie, out var nightTarget));
        Assert.True(nightTarget.Health < 270);
    }

    [Fact]
    public void NewspaperZombie_ShieldBreaksIntoMadSpeed()
    {
        var world = new World(Data, 11, 3);
        var newspaper = world.Data.GetZombie(SimCombat.ZombieNewspaper);
        Assert.Equal(270, newspaper.BodyHealth);
        Assert.Equal(150, newspaper.ShieldHealth);
        Assert.Equal(2, newspaper.Value);
        Assert.Equal(1000, newspaper.PickWeight);
        Assert.Equal(0.89, newspaper.ShieldBreakSpeedMin!.Value, 3);
        Assert.Equal(0.91, newspaper.ShieldBreakSpeedMax!.Value, 3);

        var id = world.SpawnZombie(SimCombat.ZombieNewspaper, 0, 600f);
        Assert.True(world.Zombies.TryGet(id, out var zombie));
        Assert.Equal(270, zombie.Health);
        Assert.Equal(150, zombie.ShieldHealth);
        Assert.Equal(ZombieShieldState.Reading, zombie.ShieldState);
        Assert.InRange(zombie.Speed, 0.23f, 0.37f);

        SimQueries.ApplyDamage(world, zombie, 150);
        Assert.Equal(0, zombie.ShieldHealth);
        Assert.Equal(270, zombie.Health); // shield absorbed the whole hit
        Assert.Equal(ZombieShieldState.Mad, zombie.ShieldState);
        Assert.InRange(zombie.Speed, 0.89f, 0.91f);
        Assert.Contains(world.Events.Drain(),
            simEvent => simEvent.Type == (int)SimEventType.ShieldBroken &&
                        simEvent.A == SimCombat.ZombieNewspaper &&
                        simEvent.B == zombie.Row);

        SimQueries.ApplyDamage(world, zombie, 20);
        Assert.Equal(250, zombie.Health);
    }
}
