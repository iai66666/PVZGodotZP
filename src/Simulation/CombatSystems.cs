using PVZGodotZP.Core;

namespace PVZGodotZP.Simulation;

public sealed class PlantSystem : ISimSystem
{
    public static readonly PlantSystem Instance = new();

    public void Update(World world)
    {
        foreach (var (_, plant) in world.Plants.Active())
        {
            if (!plant.Dead)
            {
                PlantBehaviorTable.For(plant.SeedIndex).Update(world, plant);
            }
        }
    }
}

public sealed class ZombieSystem : ISimSystem
{
    public static readonly ZombieSystem Instance = new();

    public void Update(World world)
    {
        foreach (var (_, zombie) in world.Zombies.Active())
        {
            if (zombie.Dead || zombie.Phase == ZombiePhase.Dying)
            {
                continue;
            }

            Animate(zombie);

            if (zombie.ChilledTicks > 0)
            {
                zombie.ChilledTicks--;
            }

            if (zombie.Phase == ZombiePhase.Vaulting)
            {
                UpdateVault(world, zombie);
                continue;
            }

            if (zombie.Phase == ZombiePhase.Eating)
            {
                UpdateEating(world, zombie);
                continue;
            }

            UpdateWalking(world, zombie);
        }
    }

    private static void Animate(ZombieEntity zombie)
    {
        zombie.PrevFrame = zombie.Frame;
        zombie.AnimCounter++;
        if (zombie.Phase == ZombiePhase.Eating)
        {
            var frameLength = zombie.ChilledTicks > 0 ? 12 : 6;
            if (zombie.AnimCounter >= zombie.AnimFrames * frameLength)
                zombie.AnimCounter = 0;
            zombie.Frame = zombie.AnimCounter / frameLength;
            return;
        }

        var ticks = Math.Max(1, zombie.AnimTicksPerFrame);
        if (zombie.AnimCounter >= zombie.AnimFrames * ticks)
            zombie.AnimCounter = 0;
        zombie.Frame = zombie.AnimCounter / ticks;
    }

    private static void UpdateWalking(World world, ZombieEntity zombie)
    {
        var speedFactor = zombie.ChilledTicks > 0 ? SimCombat.ChilledSpeedFactor : 1.0f;
        zombie.X -= zombie.Speed * speedFactor;
        zombie.Y = BoardGeometry.GetPosYBasedOnRow(zombie.X, zombie.Row, world.Layout.Terrain);

        var plant = SimQueries.FindEatablePlant(world, zombie);
        if (plant is null)
        {
            return;
        }

        if (zombie.TypeIndex == SimCombat.ZombiePoleVaulter && !zombie.Vaulted)
        {
            zombie.Phase = ZombiePhase.Vaulting;
            zombie.VaultTicks = SimCombat.PoleVaultTicks;
            var targetX = plant.X - SimCombat.PoleVaultLandOffset;
            zombie.VaultSpeed = (targetX - zombie.X) / SimCombat.PoleVaultTicks;
            return;
        }

        zombie.Phase = ZombiePhase.Eating;
        zombie.EatingPlantId = plant.Id;
        zombie.EatCounter = 0;
    }

    private static void UpdateVault(World world, ZombieEntity zombie)
    {
        zombie.X += zombie.VaultSpeed;
        zombie.VaultTicks--;
        zombie.Y = BoardGeometry.GetPosYBasedOnRow(zombie.X, zombie.Row, world.Layout.Terrain);

        if (zombie.VaultTicks <= 0)
        {
            zombie.Phase = ZombiePhase.Walking;
            zombie.Vaulted = true;
        }
    }

    private static void UpdateEating(World world, ZombieEntity zombie)
    {
        if (!world.Plants.TryGet(zombie.EatingPlantId, out var plant) || plant.Dead)
        {
            zombie.Phase = ZombiePhase.Walking;
            zombie.EatingPlantId = default;
            return;
        }

        zombie.EatCounter++;
        if (zombie.EatCounter % SimCombat.TicksBetweenEats != 0)
        {
            return;
        }

        plant.Health -= SimCombat.DamagePerEat;
        if (plant.Health > 0)
        {
            return;
        }

        world.RemovePlant(plant, eaten: true);
        zombie.Phase = ZombiePhase.Walking;
        zombie.EatingPlantId = default;
    }
}

public sealed class ProjectileSystem : ISimSystem
{
    public static readonly ProjectileSystem Instance = new();

    public void Update(World world)
    {
        foreach (var (_, projectile) in world.Projectiles.Active())
        {
            if (projectile.Dead)
            {
                continue;
            }

            projectile.X += projectile.VelocityX;
            if (projectile.X > 900f)
            {
                projectile.Dead = true;
                continue;
            }

            var zombie = SimQueries.FindZombieHit(world, projectile.Row, projectile.X);
            if (zombie is null)
            {
                continue;
            }

            SimQueries.ApplyDamage(world, zombie, projectile.Damage, projectile.ProjectileType);
            if (projectile.ProjectileType == SimCombat.ProjectileSnowPea)
            {
                zombie.ChilledTicks = Math.Max(SimCombat.ChilledTicks, zombie.ChilledTicks);
            }

            projectile.Dead = true;
        }
    }
}

public sealed class CoinSystem : ISimSystem
{
    public static readonly CoinSystem Instance = new();

    public void Update(World world)
    {
        UpdateSkySpawn(world);
        UpdateCoins(world);
    }

    private static void UpdateSkySpawn(World world)
    {
        // Original 0x40B184: night/fog boards never spawn sky sun (World.SkySunEnabled).
        if (!world.SkySunEnabled)
        {
            return;
        }

        if (world.TutorialBlocksSun)
        {
            return;
        }

        world.SkySunCountdown--;
        if (world.SkySunCountdown > 0)
        {
            return;
        }

        world.SunsFallen++;
        var x = world.Rng.NextRange(100, 650);
        var groundY = 300 + world.Rng.NextBelow(250);
        world.SpawnSun(x, 60f, CoinMoveKind.Sky, groundY, SimCombat.SkySunVelocity, 0f, 0f, SimCombat.SunValue);

        var next = Math.Min(SimCombat.SkySunMax, SimCombat.SkySunBase + world.SunsFallen * SimCombat.SkySunGrowth)
            + world.Rng.NextBelow(SimCombat.SkySunRange);
        world.SkySunCountdown = next;
    }

    private static void UpdateCoins(World world)
    {
        foreach (var (_, coin) in world.Coins.Active())
        {
            if (coin.Dead)
            {
                continue;
            }

            if (coin.CoinState == CoinState.Falling)
            {
                coin.Y += coin.VelocityY;
                if (coin.Motion == CoinMoveKind.Plant)
                {
                    coin.VelocityY += coin.Gravity;
                    coin.X += coin.VelocityX;
                }

                if (coin.Y >= coin.TargetY)
                {
                    coin.Y = coin.TargetY;
                    coin.CoinState = CoinState.Idle;
                    coin.LifeTicks = SimCombat.SunLifeTicks;
                    if (world.AutoCollect)
                    {
                        world.CollectSun(coin.Id);
                    }
                }

                continue;
            }

            coin.LifeTicks--;
            if (coin.LifeTicks <= 0)
            {
                coin.Dead = true;
            }
        }
    }
}

public sealed class MowerSystem : ISimSystem
{
    public static readonly MowerSystem Instance = new();

    public void Update(World world)
    {
        foreach (var (_, mower) in world.Mowers.Active())
        {
            if (mower.Dead)
            {
                continue;
            }

            if (!mower.Triggered)
            {
                if (!HasZombiePastTrigger(world, mower.Row))
                {
                    continue;
                }

                mower.Triggered = true;
                mower.VelocityX = SimCombat.MowerSpeed;
                world.Waves.NoteMowerUsed(mower.Row);
                world.Events.Enqueue(new SimEvent((int)SimEventType.MowerTriggered, mower.Id, mower.Row));
            }

            mower.X += mower.VelocityX;
            foreach (var (_, zombie) in world.Zombies.Active())
            {
                if (!zombie.Dead && zombie.Row == mower.Row && zombie.X <= mower.X + 50f)
                {
                    SimQueries.KillZombie(world, zombie);
                }
            }

            if (mower.X > 820f)
            {
                mower.Dead = true;
            }
        }
    }

    private static bool HasZombiePastTrigger(World world, int row)
    {
        foreach (var (_, zombie) in world.Zombies.Active())
        {
            if (!zombie.Dead && zombie.Row == row && zombie.X < SimCombat.MowerTriggerX)
            {
                return true;
            }
        }

        return false;
    }
}
