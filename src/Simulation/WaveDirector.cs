using PVZGodotZP.Core;
using PVZGodotZP.Data;

namespace PVZGodotZP.Simulation;

/// <summary>
/// Paces the per-level wave schedule. The mode and every tuning value come from
/// <see cref="LevelWaveSchedule"/> (interpreted from the level JSON):
/// explicit script (<c>waves.mode=script</c>) or point budget (<c>waves.mode=points</c>).
/// The point algorithm keeps the 1.0.0.1051 baseline pacing: first wave countdown from data,
/// normal interval normal+rand(range), after-flag interval, huge-wave warning, health-based early
/// advance and a whole wave spawn on one tick at x=780+rand(40) on a random playable row.
/// </summary>
public sealed class WaveDirector
{
    private readonly List<List<int>> _waves = new();
    private readonly List<int> _countdowns = new();
    private readonly LevelWaveSchedule _schedule;
    private readonly int[] _lastMoweredWave;
    private readonly double[] _rowSmoothA;
    private readonly double[] _rowSmoothB;

    public WaveDirector(World world)
    {
        ArgumentNullException.ThrowIfNull(world);
        _schedule = world.Plan.Waves;
        NumWaves = _schedule.WaveCount;
        var rowCount = Math.Max(1, world.Plan.Rows);
        _lastMoweredWave = Enumerable.Repeat(-100, rowCount).ToArray();
        _rowSmoothA = new double[rowCount];
        _rowSmoothB = new double[rowCount];

        if (_schedule.IsScript)
        {
            foreach (var wave in _schedule.ScriptWaves)
            {
                _waves.Add(new List<int>(wave.ZombieTypeIndices));
                _countdowns.Add(wave.CountdownTicks);
            }
        }
        else
        {
            var rules = _schedule.Points
                ?? throw new LevelInterpretationException(world.Plan.Id, "points wave mode without point rules");
            if (rules.Budgets.Count > 0)
            {
                var zombiesByTypeIndex = world.Data.Zombies.ToDictionary(zombie => zombie.TypeIndex);
                var composed = WaveBudgetComposer.Compose(rules, zombiesByTypeIndex, world.Rng);
                foreach (var wave in composed)
                {
                    _waves.Add(new List<int>(wave));
                }
            }
            else
            {
                Generate(world);
            }
        }

        ZombieCountDown = world.IsReplay && _schedule.FirstCountdownReplayTicks > 0
            ? _schedule.FirstCountdownReplayTicks
            : _schedule.FirstCountdownTicks;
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

    public void SetZombieCountdown(int countdown, int start)
    {
        ZombieCountDown = countdown;
        ZombieCountDownStart = start;
    }

    /// <summary>Records which wave was active when a mower was consumed; feeds the row weight.</summary>
    public void NoteMowerUsed(int row)
    {
        if (row >= 0 && row < _lastMoweredWave.Length)
        {
            _lastMoweredWave[row] = CurrentWave;
        }
    }

    public bool IsFlagWave(int waveIndex) => _schedule.IsFlagWave(waveIndex);

    public void Update(World world)
    {
        if (world.Phase != GamePhase.Playing || AllWavesSpawned)
        {
            return;
        }

        if (world.TutorialBlocksSpawning)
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

        if (!_schedule.IsScript && CurrentWave > 0 && ZombieCountDown > _schedule.HealthFloorCountdown &&
            ZombieCountDownStart - ZombieCountDown > _schedule.HealthMinElapsedTicks &&
            ZombieHealthToNextWave >= 0 &&
            SimQueries.TotalHealthInWave(world, CurrentWave - 1) <= ZombieHealthToNextWave)
        {
            ZombieCountDown = _schedule.HealthFloorCountdown;
        }

        if (ZombieCountDown == _schedule.HugeWaveTriggerCountdown && _schedule.IsHugeWave(CurrentWave))
        {
            world.Events.Enqueue(new SimEvent((int)SimEventType.HugeWave, default, CurrentWave));
            HugeWaveCountDown = _schedule.HugeWaveWarningTicks;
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

        if (_schedule.IsScript)
        {
            ZombieHealthToNextWave = RollHealthThreshold(world);
            ZombieCountDown = _countdowns[CurrentWave];
            ZombieCountDownStart = ZombieCountDown;
            return;
        }

        if (IsFlagWave(spawnedWave))
        {
            ZombieHealthToNextWave = 0;
            ZombieCountDown = _schedule.Points!.AfterFlagCountdown;
        }
        else
        {
            ZombieHealthToNextWave = RollHealthThreshold(world);
            ZombieCountDown = _schedule.Points!.NormalCountdown + world.Rng.NextBelow(_schedule.Points.CountdownRandomRange);
        }

        ZombieCountDownStart = ZombieCountDown;
    }

    private int RollHealthThreshold(World world)
    {
        // Original: int(randFloat(0.5, 0.65) * healthWaveStart) - one 31-bit RNG draw.
        var fraction = _schedule.HealthMinFraction +
                       world.Rng.NextFloatRange(_schedule.HealthMaxFraction - _schedule.HealthMinFraction);
        return (int)(fraction * ZombieHealthWaveStart);
    }

    private void SpawnWave(World world)
    {
        var wave = _waves[CurrentWave];
        var isFlag = IsFlagWave(CurrentWave);

        foreach (var typeIndex in wave)
        {
            var row = PickRowForNewZombie(world);
            // Spawn RNG order from WAVE_SYSTEM: row RandFloat -> variant Rand(5) -> x Rand(40).
            _ = world.Rng.NextBelow(5); // variant; cosmetic variants are not modelled yet
            var x = 780 + world.Rng.NextBelow(40);
            world.SpawnZombie(typeIndex, row, x, CurrentWave, isFlag);
        }

        world.Events.Enqueue(new SimEvent((int)SimEventType.WaveStarted, default, CurrentWave, wave.Count, isFlag ? 1 : 0));
        CurrentWave++;
    }

    private int PickRowForNewZombie(World world)
    {
        var rows = world.Plan.Rows;
        var playable = world.Plan.PlayableRows;
        if (playable.Count == 0)
        {
            return 0;
        }

        var weights = new double[rows];
        double weightSum = 0;
        for (var row = 0; row < rows; row++)
        {
            if (!playable.Contains(row))
            {
                continue;
            }

            var delta = CurrentWave - _lastMoweredWave[row];
            var weight = delta < 2 ? 0.01 : delta == 2 ? 0.5 : 1.0;
            weights[row] = weight;
            weightSum += weight;
        }

        if (weightSum <= 0)
        {
            return playable[0];
        }

        var scale = 1.0 / weightSum;
        var smoothed = new double[rows];
        double smoothSum = 0;
        for (var row = 0; row < rows; row++)
        {
            if (weights[row] <= 0)
            {
                continue;
            }

            smoothed[row] = Smooth(weights[row] * scale, _rowSmoothA[row], _rowSmoothB[row]);
            smoothSum += smoothed[row];
        }

        var roll = smoothSum > 0 ? world.Rng.NextFloatRange(smoothSum) : 0;
        var selected = -1;
        var cumulative = 0.0;
        for (var row = 0; row < rows; row++)
        {
            if (smoothed[row] <= 0)
            {
                continue;
            }

            cumulative += smoothed[row];
            if (cumulative > roll)
            {
                selected = row;
                break;
            }
        }

        if (selected < 0)
        {
            selected = playable[^1];
        }

        for (var row = 0; row < rows; row++)
        {
            if (weights[row] <= 0)
            {
                continue;
            }

            _rowSmoothA[row] += 1;
            _rowSmoothB[row] += 1;
        }

        _rowSmoothB[selected] = _rowSmoothA[selected];
        _rowSmoothA[selected] = 0;
        return selected;
    }

    private static double Smooth(double weight, double a, double b)
    {
        if (weight < 1e-6)
        {
            return 0;
        }

        var firstDenominator = (a + 1) - weight;
        var first = firstDenominator <= 0 ? 100.0 : (weight / firstDenominator) * 2 + 1;
        var secondDenominator = 2 * weight;
        var second = secondDenominator <= 0 ? 100.0 : (((b + 1) - 2 * weight) / secondDenominator) * 2 + 1;
        var t = first * 0.75 + second * 0.25;
        if (t < 0.01)
        {
            return weight * 0.01;
        }

        if (t >= 100)
        {
            t = 100;
        }

        return weight * t;
    }

    private void Generate(World world)
    {
        var points = _schedule.Points
            ?? throw new LevelInterpretationException(world.Plan.Id, "points wave mode without point rules");
        var allowed = points.AllowedZombieTypeIndices;

        for (var waveIndex = 0; waveIndex < NumWaves; waveIndex++)
        {
            var wave = new List<int>(SimConstants.MaxZombiesInWave);
            var budget = points.BasePoints + waveIndex / points.PointsEveryWaves * points.PointsStep;
            budget = (int)(budget * points.PointMultiplier);
            if (points.PointsByWave.TryGetValue(waveIndex, out var overridePoints))
            {
                budget = overridePoints;
            }

            var isFlag = IsFlagWave(waveIndex);
            var isFinal = waveIndex == NumWaves - 1;

            if (isFlag)
            {
                var plain = Math.Min(budget, points.FlagPlainZombieCap);
                budget = (int)(budget * points.FlagPointMultiplier);
                for (var i = 0; i < plain; i++)
                {
                    if (points.FlagPlainZombieTypeIndex >= 0)
                    {
                        wave.Add(points.FlagPlainZombieTypeIndex);
                    }
                }

                if (points.FlagZombieTypeIndex >= 0)
                {
                    wave.Add(points.FlagZombieTypeIndex);
                }
            }

            var introduced = points.IntroducedZombieTypeIndex;
            if (introduced >= 0 &&
                ((points.AddIntroducedAtHalf && waveIndex == NumWaves / 2) ||
                 (points.AddIntroducedAtFinal && isFinal)))
            {
                wave.Add(introduced);
            }

            if (isFinal && points.FinalWaveAddAllAllowed)
            {
                foreach (var typeIndex in allowed)
                {
                    if (!wave.Contains(typeIndex))
                    {
                        wave.Add(typeIndex);
                    }
                }
            }

            while (budget > 0 && wave.Count < points.MaxZombiesPerWave)
            {
                var picked = PickZombieType(world, allowed, waveIndex, budget);
                if (picked < 0)
                {
                    break;
                }

                wave.Add(picked);
                budget -= world.Data.GetZombie(picked).Value;
            }

            if (wave.Count > points.MaxZombiesPerWave)
            {
                wave.RemoveRange(points.MaxZombiesPerWave, wave.Count - points.MaxZombiesPerWave);
            }

            _waves.Add(wave);
        }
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
