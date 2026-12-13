using PVZGodotZP.Core;

namespace PVZGodotZP.Simulation;

/// <summary>Hit-test and damage helpers shared by systems and plant behaviors.</summary>
public static class SimQueries
{
    public static bool HasZombieAhead(World world, int row, float x)
    {
        foreach (var (_, zombie) in world.Zombies.Active())
        {
            if (!zombie.Dead && zombie.Row == row && zombie.X > x + 10)
            {
                return true;
            }
        }

        return false;
    }

    public static ZombieEntity? FindZombieHit(World world, int row, float projectileX)
    {
        ZombieEntity? best = null;
        foreach (var (_, zombie) in world.Zombies.Active())
        {
            if (zombie.Dead || zombie.Row != row)
            {
                continue;
            }

            // Zombie hitbox is approximately [X-20, X+80]; take the leftmost overlapping zombie.
            if (projectileX >= zombie.X - 20f && projectileX <= zombie.X + 80f && (best is null || zombie.X < best.X))
            {
                best = zombie;
            }
        }

        return best;
    }

    public static PlantEntity? FindEatablePlant(World world, ZombieEntity zombie)
    {
        PlantEntity? best = null;
        foreach (var (_, plant) in world.Plants.Active())
        {
            if (plant.Dead || plant.Row != zombie.Row)
            {
                continue;
            }

            var overlap = Math.Min(zombie.X + 40f, plant.X + 60f) - Math.Max(zombie.X - 20f, plant.X);
            if (overlap >= 20f && (best is null || plant.X > best.X))
            {
                best = plant;
            }
        }

        return best;
    }

    public static PlantEntity? FindPlantAt(World world, int column, int row)
    {
        foreach (var (_, plant) in world.Plants.Active())
        {
            if (!plant.Dead && plant.Column == column && plant.Row == row)
            {
                return plant;
            }
        }

        return null;
    }

    public static ZombieEntity? FindChomperTarget(World world, PlantEntity plant)
    {
        ZombieEntity? best = null;
        foreach (var (_, zombie) in world.Zombies.Active())
        {
            if (zombie.Dead || zombie.Row != plant.Row)
            {
                continue;
            }

            if (zombie.X >= plant.X - 20f && zombie.X <= plant.X + 140f && (best is null || zombie.X < best.X))
            {
                best = zombie;
            }
        }

        return best;
    }

    /// <summary>Helmet/shield absorb damage before body health. Emits Hit / ZombieDied events.</summary>
    public static void ApplyDamage(World world, ZombieEntity zombie, int damage, int cause = 0)
    {
        if (zombie.Dead || damage <= 0)
        {
            return;
        }

        var remaining = damage;
        if (zombie.HelmetHealth > 0)
        {
            var absorbed = Math.Min(zombie.HelmetHealth, remaining);
            zombie.HelmetHealth -= absorbed;
            remaining -= absorbed;
        }

        if (remaining > 0 && zombie.ShieldHealth > 0)
        {
            var absorbed = Math.Min(zombie.ShieldHealth, remaining);
            zombie.ShieldHealth -= absorbed;
            remaining -= absorbed;
        }

        if (remaining > 0)
        {
            zombie.Health -= remaining;
        }

        world.Events.Enqueue(new SimEvent((int)SimEventType.Hit, zombie.Id, damage, zombie.Health, cause));

        if (zombie.Health <= 0)
        {
            KillZombie(world, zombie);
        }
    }

    public static void KillZombie(World world, ZombieEntity zombie)
    {
        if (zombie.Dead)
        {
            return;
        }

        zombie.Health = 0;
        zombie.Dead = true;
        zombie.Phase = ZombiePhase.Dying;
        world.Events.Enqueue(new SimEvent((int)SimEventType.ZombieDied, zombie.Id, zombie.TypeIndex, zombie.Row));
    }

    public static int TotalHealthInWave(World world, int waveIndex)
    {
        var total = 0;
        foreach (var (_, zombie) in world.Zombies.Active())
        {
            if (!zombie.Dead && zombie.FromWave == waveIndex)
            {
                total += zombie.Health + zombie.HelmetHealth + (int)(zombie.ShieldHealth * 0.2f);
            }
        }

        return total;
    }

    public static void SpawnSunFromPlant(World world, PlantEntity plant)
    {
        var x = plant.X;
        var y = plant.Y;
        world.SpawnSun(
            x,
            y,
            CoinMoveKind.Plant,
            y + 15 + world.Rng.NextBelow(20),
            -(1.7f + (float)world.Rng.NextDouble() * 1.7f),
            -0.4f + (float)world.Rng.NextDouble() * 0.8f,
            0.09f,
            SimCombat.SunValue);
    }

    public static void Explode(World world, PlantEntity plant, int rowRadius, int columnRadius, int damage)
    {
        var centerX = plant.X + 40f;
        world.Events.Enqueue(new SimEvent((int)SimEventType.Explosion, plant.Id, (int)centerX, plant.Row));

        foreach (var (_, zombie) in world.Zombies.Active())
        {
            if (zombie.Dead || Math.Abs(zombie.Row - plant.Row) > rowRadius)
            {
                continue;
            }

            if (zombie.X >= plant.X - columnRadius * 80f && zombie.X <= plant.X + 80f + columnRadius * 80f)
            {
                ApplyDamage(world, zombie, damage, 2);
            }
        }
    }
}
