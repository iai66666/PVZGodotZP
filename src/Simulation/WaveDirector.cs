using PVZGodotZP.Core;

namespace PVZGodotZP.Simulation;

/// <summary>
/// Generates and paces the 1.0.0.1051 adventure wave schedule:
/// first wave 1800 ticks (1-2 first play: 5000), normal interval 2500+rand(600),
/// 4500 after a flag, 750-tick huge-wave warning, health-based early advance,
/// whole wave spawned on one tick with x=780+rand(40) and a random row.
/// </summary>
public sealed class WaveDirector
{
    private readonly List<List<int>> _waves = new();
    private readonly List<int> _explicitCountdowns = new();
    private readonly bool _explicit;

    public WaveDirector(World world)
    {
        CurrentLevelIndex = world.Level.Index;
        if (world.Level.Waves.Count > 0)
        {
            _explicit = true;
            NumWaves = world.Level.Waves.Count;
            foreach (var wave in world.Level.Waves)
            {
                _waves.Add(new List<int>(wave.Zombies));
                _explicitCountdowns.Add(wave.CountdownTicks);
            }
            ZombieCountDown = _explicitCountdowns[0];
            ZombieCountDownStart = ZombieCountDown;
            return;
        }

        NumWaves = world.Level.WaveCount;
        Generate(world);
        ZombieCountDown = world.Level.FirstWaveCountdownTicks;
        ZombieCountDownStart = ZombieCountDown;
    }

    public int NumWaves { get; }
    public int CurrentWave { get; private set; }
    public bool AllWavesSpawned => CurrentWave >= NumWaves;

    public int ZombieCountDown { get; private set; }
    public int ZombieCountDownStart { get; private set; }
    public int HugeWaveCountDown { get; private set; }
    public int ZombieHealthToNextWave { get; private set; } = -1;
    public int ZombieHealthWaveStart { get; private set; }

    public IReadOnlyList<int> GetWave(int index) => _waves[index];

    public bool IsFlagWave(int waveIndex)
    {
        if (waveIndex < 0)
        {
            return false;
        }

        // Level 1 never shows a flag wave in the original.
        if (CurrentLevelIndex == 1)
        {
            return false;
        }

        var perFlag = NumWaves < 10 ? NumWaves : 10;
        return waveIndex % perFlag == perFlag - 1;
    }

    private int CurrentLevelIndex { get; set; }

    public void Update(World world)
    {
        if (world.Phase != GamePhase.Playing || AllWavesSpawned)
        {
            return;
        }

        if (HugeWaveCountDown > 0)
        {
            HugeWaveCountDown--;
            if (HugeWaveCountDown == 0)
            {
                ZombieCountDown = 1;
            }

            return;
        }

        ZombieCountDown--;

        if (!_explicit && CurrentWave > 0 && ZombieCountDown > 200 &&
            ZombieCountDownStart - ZombieCountDown > 400 &&
            ZombieHealthToNextWave >= 0 &&
            SimQueries.TotalHealthInWave(world, CurrentWave - 1) <= ZombieHealthToNextWave)
        {
            ZombieCountDown = 200;
        }

        if (ZombieCountDown == 5 && IsFlagWave(CurrentWave))
        {
            world.Events.Enqueue(new SimEvent((int)SimEventType.HugeWave, default, CurrentWave));
            HugeWaveCountDown = SimCombat.HugeWaveCountdown;
            return;
        }

        if (ZombieCountDown != 0)
        {
            return;
        }

        SpawnWave(world);

        var spawnedWave = CurrentWave - 1;
        ZombieHealthWaveStart = SimQueries.TotalHealthInWave(world, spawnedWave);

        if (AllWavesSpawned)
        {
            ZombieHealthToNextWave = 0;
            ZombieCountDown = 0;
            ZombieCountDownStart = 1;
            return;
        }

        if (_explicit)
        {
            var fraction = 0.5 + world.Rng.NextDouble() * 0.15;
            ZombieHealthToNextWave = (int)(fraction * ZombieHealthWaveStart);
            ZombieCountDown = _explicitCountdowns[CurrentWave];
            ZombieCountDownStart = ZombieCountDown;
            return;
        }

        if (IsFlagWave(spawnedWave))
        {
            ZombieHealthToNextWave = 0;
            ZombieCountDown = SimCombat.WaveCountdownAfterFlag;
        }
        else
        {
            var fraction = 0.5 + world.Rng.NextDouble() * 0.15;
            ZombieHealthToNextWave = (int)(fraction * ZombieHealthWaveStart);
            ZombieCountDown = SimCombat.WaveCountdownNormal + world.Rng.NextBelow(SimCombat.WaveCountdownRange);
        }

        ZombieCountDownStart = ZombieCountDown;
    }

    private void SpawnWave(World world)
    {
        var wave = _waves[CurrentWave];
        var isFlag = IsFlagWave(CurrentWave);

        foreach (var typeIndex in wave)
        {
            var row = world.GetRandomPlayableRow(); // TODO: original uses a smoothed row picker.
            var x = 780 + world.Rng.NextBelow(40);
            world.SpawnZombie(typeIndex, row, x, CurrentWave, isFlag);
        }

        world.Events.Enqueue(new SimEvent((int)SimEventType.WaveStarted, default, CurrentWave, wave.Count, isFlag ? 1 : 0));
        CurrentWave++;
    }

    private void Generate(World world)
    {
        CurrentLevelIndex = world.Level.Index;
        var allowed = GetAllowedZombieTypes(world);

        for (var waveIndex = 0; waveIndex < NumWaves; waveIndex++)
        {
            var wave = new List<int>(SimConstants.MaxZombiesInWave);
            var points = waveIndex / 3 + 1;
            var isFlag = IsFlagWave(waveIndex);
            var isFinal = waveIndex == NumWaves - 1;

            if (isFlag)
            {
                var plain = Math.Min(points, 8);
                points = (int)(points * 2.5f);
                for (var i = 0; i < plain; i++)
                {
                    wave.Add(SimCombat.ZombieNormal);
                }

                wave.Add(SimCombat.ZombieFlag);
            }

            var intro = GetIntroducedZombie(world);
            if (intro >= 0 && (waveIndex == NumWaves / 2 || isFinal))
            {
                wave.Add(intro);
            }

            if (isFinal)
            {
                foreach (var typeIndex in allowed)
                {
                    if (!wave.Contains(typeIndex))
                    {
                        wave.Add(typeIndex);
                    }
                }
            }

            while (points > 0 && wave.Count < SimConstants.MaxZombiesInWave)
            {
                var picked = PickZombieType(world, allowed, waveIndex, points);
                if (picked < 0)
                {
                    break;
                }

                wave.Add(picked);
                points -= world.Data.GetZombie(picked).Value;
            }

            if (wave.Count > SimConstants.MaxZombiesInWave)
            {
                wave.RemoveRange(SimConstants.MaxZombiesInWave, wave.Count - SimConstants.MaxZombiesInWave);
            }

            _waves.Add(wave);
        }
    }

    private static List<int> GetAllowedZombieTypes(World world)
    {
        var result = new List<int>();
        var level = world.Level;

        if (level.AllowedZombies.Count > 0)
        {
            foreach (var id in level.AllowedZombies)
            {
                var def = world.Data.GetZombie(id);
                if (def.PickWeight > 0)
                {
                    result.Add(def.TypeIndex);
                }
            }

            return result;
        }

        // Fallback for levels without an explicit allow list (levels 11..50 not yet modelled).
        foreach (var def in world.Data.Zombies)
        {
            if (def.PickWeight > 0 && def.StartingLevel <= level.Index)
            {
                result.Add(def.TypeIndex);
            }
        }

        return result;
    }

    private static int GetIntroducedZombie(World world)
    {
        if (world.Level.Index <= 2)
        {
            return -1;
        }

        foreach (var def in world.Data.Zombies)
        {
            if (def.PickWeight > 0 && def.StartingLevel == world.Level.Index)
            {
                return def.TypeIndex;
            }
        }

        return -1;
    }

    private static int PickZombieType(World world, IReadOnlyList<int> allowed, int waveIndex, int points)
    {
        var totalWeight = 0;
        foreach (var typeIndex in allowed)
        {
            var def = world.Data.GetZombie(typeIndex);
            if (def.FirstAllowedWave <= waveIndex + 1 && def.Value <= points)
            {
                totalWeight += def.PickWeight;
            }
        }

        if (totalWeight <= 0)
        {
            return -1;
        }

        var roll = world.Rng.NextBelow(totalWeight);
        foreach (var typeIndex in allowed)
        {
            var def = world.Data.GetZombie(typeIndex);
            if (def.FirstAllowedWave > waveIndex + 1 || def.Value > points)
            {
                continue;
            }

            roll -= def.PickWeight;
            if (roll < 0)
            {
                return typeIndex;
            }
        }

        return -1;
    }
}
