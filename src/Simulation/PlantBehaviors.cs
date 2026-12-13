using PVZGodotZP.Core;
using PVZGodotZP.Data;

namespace PVZGodotZP.Simulation;

/// <summary>One behavior primitive per plant family. Unimplemented plants fall back to a no-op.</summary>
public interface IPlantBehavior
{
    void Update(World world, PlantEntity plant);
}

public static class PlantBehaviorTable
{
    private static readonly IPlantBehavior NoOp = new NoOpPlantBehavior();

    private static readonly Dictionary<int, IPlantBehavior> Table = new()
    {
        [SimCombat.SeedPeashooter] = new ShooterBehavior(false, false),
        [SimCombat.SeedSnowPea] = new ShooterBehavior(true, false),
        [SimCombat.SeedRepeater] = new ShooterBehavior(false, true),
        [SimCombat.SeedSunflower] = new SunflowerBehavior(),
        [SimCombat.SeedCherryBomb] = new CherryBombBehavior(),
        [SimCombat.SeedPotatoMine] = new PotatoMineBehavior(),
        [SimCombat.SeedChomper] = new ChomperBehavior(),
        [SimCombat.SeedPuffShroom] = new ShooterBehavior(false, false, SimCombat.ProjectilePuff),
    };

    public static IPlantBehavior For(int seedIndex) =>
        Table.TryGetValue(seedIndex, out var behavior) ? behavior : NoOp;
}

public sealed class NoOpPlantBehavior : IPlantBehavior
{
    public void Update(World world, PlantEntity plant)
    {
        // Wall-nut and not-yet-implemented plants intentionally do nothing.
    }
}

/// <summary>Peashooter / Snow Pea / Repeater. Fires every LaunchRateTicks while a zombie is ahead in the row.</summary>
public sealed class ShooterBehavior : IPlantBehavior
{
    private readonly bool _snow;
    private readonly bool _repeater;
    private readonly int? _projectileType;

    public ShooterBehavior(bool snow, bool repeater, int? projectileType = null)
    {
        _snow = snow;
        _repeater = repeater;
        _projectileType = projectileType;
    }

    public void Update(World world, PlantEntity plant)
    {
        var def = world.Data.GetPlant(plant.SeedIndex);

        // Nocturnal plants (Puff-shroom) sleep on day levels; presentation reads Sleeping.
        if (def.Nocturnal && !world.IsNightLevel)
        {
            plant.Sleeping = true;
            return;
        }

        plant.Sleeping = false;

        if (plant.SecondaryCounter > 0)
        {
            plant.SecondaryCounter--;
            if (plant.SecondaryCounter == 0)
            {
                Fire(world, plant, def);
            }
        }

        if (plant.ActionCounter > 0)
        {
            plant.ActionCounter--;
        }

        if (plant.ActionCounter == 0 && SimQueries.HasZombieAhead(world, plant.Row, plant.X))
        {
            Fire(world, plant, def);
            plant.ActionCounter = def.LaunchRateTicks;
            if (_repeater)
            {
                plant.SecondaryCounter = SimCombat.RepeaterBurstDelayTicks;
            }
        }
    }

    private void Fire(World world, PlantEntity plant, PlantDef def)
    {
        var projectileType = _projectileType
            ?? (_snow ? SimCombat.ProjectileSnowPea : SimCombat.ProjectilePea);
        var damage = def.Damage > 0 ? def.Damage : SimCombat.PeaDamage;
        world.SpawnProjectile(projectileType, damage, plant.X + 40f, plant.Y - 5f, plant.Row);
        world.Events.Enqueue(new SimEvent((int)SimEventType.Shoot, plant.Id, projectileType));
    }
}

/// <summary>Produces 25 sun every 2350..2500 ticks. First production uses the same range.</summary>
public sealed class SunflowerBehavior : IPlantBehavior
{
    public void Update(World world, PlantEntity plant)
    {
        plant.ActionCounter--;
        if (plant.ActionCounter > 0)
        {
            return;
        }

        SimQueries.SpawnSunFromPlant(world, plant);
        plant.ActionCounter = world.Rng.NextRange(SimCombat.SunflowerMin, SimCombat.SunflowerMax + 1);
    }
}

/// <summary>Explodes after 1200 ticks for 1800 damage in a 3x3 area.</summary>
public sealed class CherryBombBehavior : IPlantBehavior
{
    public void Update(World world, PlantEntity plant)
    {
        plant.ActionCounter--;
        if (plant.ActionCounter > 0)
        {
            return;
        }

        SimQueries.Explode(world, plant, 1, 1, SimCombat.ExplosionDamage);
        world.RemovePlant(plant);
    }
}

/// <summary>Arms after 1500 ticks, then explodes when a zombie overlaps its cell.</summary>
public sealed class PotatoMineBehavior : IPlantBehavior
{
    public void Update(World world, PlantEntity plant)
    {
        if (plant.State == 0)
        {
            plant.ActionCounter--;
            if (plant.ActionCounter <= 0)
            {
                plant.State = 1;
            }

            return;
        }

        if (!TryFindZombieOnCell(world, plant, out _))
        {
            return;
        }

        SimQueries.Explode(world, plant, 0, 0, SimCombat.ExplosionDamage);
        world.RemovePlant(plant);
    }

    private static bool TryFindZombieOnCell(World world, PlantEntity plant, out ZombieEntity? found)
    {
        foreach (var (_, zombie) in world.Zombies.Active())
        {
            if (!zombie.Dead && zombie.Row == plant.Row &&
                zombie.X >= plant.X - 20f && zombie.X <= plant.X + 80f)
            {
                found = zombie;
                return true;
            }
        }

        found = null;
        return false;
    }
}

/// <summary>Swallows one zombie after a short bite, then digests for 4200 ticks.</summary>
public sealed class ChomperBehavior : IPlantBehavior
{
    public void Update(World world, PlantEntity plant)
    {
        if (plant.State == 2)
        {
            plant.ActionCounter--;
            if (plant.ActionCounter <= 0)
            {
                plant.State = 0;
            }

            return;
        }

        if (plant.State == 1)
        {
            plant.ActionCounter--;
            if (plant.ActionCounter > 0)
            {
                return;
            }

            if (world.Zombies.TryGet(plant.TargetId, out var target) && !target.Dead)
            {
                SimQueries.KillZombie(world, target);
                world.Events.Enqueue(new SimEvent((int)SimEventType.Chomp, plant.Id, target.TypeIndex, target.Row));
            }

            plant.TargetId = default;
            plant.State = 2;
            plant.ActionCounter = SimCombat.ChomperDigestTicks;
            return;
        }

        var found = SimQueries.FindChomperTarget(world, plant);
        if (found is null)
        {
            return;
        }

        plant.State = 1;
        plant.ActionCounter = SimCombat.ChomperBiteTicks;
        plant.TargetId = found.Id;
    }
}
