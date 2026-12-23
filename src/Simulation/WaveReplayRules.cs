using System;
using System.Collections.Generic;
using System.Linq;
using PVZGodotZP.Data;

namespace PVZGodotZP.Simulation;

/// <summary>
/// r141 4-5 replay support: Board::PickZombieWaves (Board.cpp 600-797) for an
/// AdventureFinished profile. Source facts used:
///   * mNumWaves = gZombieWaves[level-1]; if (!firstTimeAdventure &amp;&amp; !miniBoss)
///     mNumWaves = mNumWaves &lt; 10 ? 20 : mNumWaves + 10  (4-5: 20 -&gt; 30)
///   * IsFlagWave / GetNumWavesPerFlag: firstTime=false =&gt; aWave % 10 == 9
///   * aZombiePoints = aWave * 2 / 5 + 1 (HasFinishedAdventure &amp;&amp; mLevel != 5; 4-5 != 5)
///   * flag: plain = min(points, 8); points = (int)(points * 2.5f); force plain NORMALs + FLAG;
///     PutZombieInWave subtracts each zombie's mZombieValue from the points
///   * point multiplier (4-5 x1); introduced zombie (-1 for 4-5)
///   * final wave PutInMissingZombies: ascending type order, any allowed type not yet in the
///     wave (the forced list; this runs BEFORE the random spend loop), excluding YETI
/// The generator only needs the wave *budgets*: random type picks remain WaveBudgetComposer's job.
/// It deliberately refuses an introduced-zombie level (its special half/final placement rules
/// differ by type and are outside the 4-5 replay scope).
/// </summary>
public static class WaveReplayRules
{
    public const int ReplayWavesPerFlag = 10;

    public static LevelWaveSchedule BuildFinishedAdventureSchedule(LevelWaveSchedule first, GameData data)
    {
        ArgumentNullException.ThrowIfNull(first);
        ArgumentNullException.ThrowIfNull(data);
        if (first.Mode != WaveMode.Points || first.Points is null)
            throw new InvalidOperationException("replay schedule generator requires a points schedule");
        var rules = first.Points;
        if (rules.IntroducedZombieTypeIndex >= 0)
            throw new InvalidOperationException(
                "finished-adventure schedule generator does not model an introduced zombie (4-5 has none)");
        var waveCount = first.WaveCount < 10 ? 20 : first.WaveCount + 10;
        var zombies = data.Zombies.ToDictionary(zombie => zombie.TypeIndex);
        var budgets = new List<PlannedWaveBudget>(waveCount);
        var flags = new bool[waveCount];
        for (var wave = 0; wave < waveCount; wave++)
        {
            var isFlag = wave % ReplayWavesPerFlag == ReplayWavesPerFlag - 1;
            flags[wave] = isFlag;
            var basePoints = wave * 2 / 5 + 1;
            var points = basePoints;
            var plain = 0;
            var forced = new List<int>();
            if (isFlag)
            {
                plain = Math.Min(points, rules.FlagPlainZombieCap);
                points = (int)(points * rules.FlagPointMultiplier);
                for (var n = 0; n < plain; n++)
                {
                    forced.Add(rules.FlagPlainZombieTypeIndex);
                    points -= zombies[rules.FlagPlainZombieTypeIndex].Value;
                }
                forced.Add(rules.FlagZombieTypeIndex);
                points -= zombies[rules.FlagZombieTypeIndex].Value;
            }
            var afterFlag = points;
            points = (int)(points * rules.PointMultiplier);
            var afterMultiply = points;
            var missing = new List<int>();
            if (wave == waveCount - 1 && rules.FinalWaveAddAllAllowed)
            {
                foreach (var typeIndex in rules.AllowedZombieTypeIndices.OrderBy(index => index))
                {
                    if (forced.Contains(typeIndex)) continue;
                    if (!zombies.TryGetValue(typeIndex, out var def)) continue;
                    // PutInMissingZombies skips ZOMBIE_YETI.
                    if (def.Id.Contains("YETI", StringComparison.OrdinalIgnoreCase)) continue;
                    missing.Add(typeIndex);
                    points -= def.Value;
                }
            }
            var afterMissing = points;
            budgets.Add(new PlannedWaveBudget
            {
                Index = wave,
                IsFlag = isFlag,
                BasePoints = basePoints,
                PlainNormals = plain,
                PointsAfterFlag = afterFlag,
                PointMultiplier = rules.PointMultiplier,
                PointsAfterMultiplier = afterMultiply,
                IntroZombieTypeIndex = -1,
                ForcedZombieTypeIndices = forced.ToArray(),
                MissingZombieTypeIndices = missing.ToArray(),
                PointsAfterMissing = afterMissing,
                SpendBudget = points,
            });
        }
        var replayRules = new ResolvedPointRules
        {
            PointMultiplier = rules.PointMultiplier,
            Budgets = budgets,
            BasePoints = rules.BasePoints,
            PointsEveryWaves = rules.PointsEveryWaves,
            PointsStep = rules.PointsStep,
            PointsByWave = rules.PointsByWave,
            MaxZombiesPerWave = rules.MaxZombiesPerWave,
            FlagWaveIndices = Enumerable.Range(0, waveCount).Where(i => flags[i]).ToArray(),
            FlagWaveEvery = ReplayWavesPerFlag,
            FlagPointMultiplier = rules.FlagPointMultiplier,
            FlagPlainZombieCap = rules.FlagPlainZombieCap,
            FlagPlainZombieTypeIndex = rules.FlagPlainZombieTypeIndex,
            FlagZombieTypeIndex = rules.FlagZombieTypeIndex,
            FinalWaveAddAllAllowed = rules.FinalWaveAddAllAllowed,
            AddIntroducedAtHalf = rules.AddIntroducedAtHalf,
            AddIntroducedAtFinal = rules.AddIntroducedAtFinal,
            IntroducedZombieTypeIndex = -1,
            NormalCountdown = rules.NormalCountdown,
            CountdownRandomRange = rules.CountdownRandomRange,
            AfterFlagCountdown = rules.AfterFlagCountdown,
            AllowedZombieTypeIndices = rules.AllowedZombieTypeIndices,
        };
        return new LevelWaveSchedule
        {
            Mode = WaveMode.Points,
            WaveCount = waveCount,
            FirstCountdownTicks = first.FirstCountdownTicks,
            FirstCountdownReplayTicks = first.FirstCountdownReplayTicks > 0
                ? first.FirstCountdownReplayTicks : first.FirstCountdownTicks,
            ScriptWaves = Array.Empty<PlannedWave>(),
            Points = replayRules,
            Flags = flags,
            HugeWaves = flags,
            HugeWaveWarningTicks = first.HugeWaveWarningTicks,
            HugeWaveTriggerCountdown = first.HugeWaveTriggerCountdown,
            HugeWaveWarningTextKey = first.HugeWaveWarningTextKey,
            HealthMinFraction = first.HealthMinFraction,
            HealthMaxFraction = first.HealthMaxFraction,
            HealthFloorCountdown = first.HealthFloorCountdown,
            HealthMinElapsedTicks = first.HealthMinElapsedTicks,
            SpawnStaggerTicks = first.SpawnStaggerTicks,
        };
    }

    /// <summary>First-time schedule rebuilt from the same source arithmetic. Used by tests to
    /// prove the budget generator matches the shipped first-time tables before trusting the
    /// 30-wave replay one.</summary>
    public static LevelWaveSchedule BuildFirstTimeScheduleForComparison(LevelWaveSchedule first, GameData data)
    {
        ArgumentNullException.ThrowIfNull(first);
        ArgumentNullException.ThrowIfNull(data);
        if (first.Mode != WaveMode.Points || first.Points is null)
            throw new InvalidOperationException("comparison generator requires a points schedule");
        var rules = first.Points;
        if (rules.IntroducedZombieTypeIndex >= 0)
            throw new InvalidOperationException("comparison generator does not model an introduced zombie");
        var waveCount = first.WaveCount;
        var zombies = data.Zombies.ToDictionary(zombie => zombie.TypeIndex);
        var budgets = new List<PlannedWaveBudget>(waveCount);
        for (var wave = 0; wave < waveCount; wave++)
        {
            var isFlag = wave < first.Flags.Count && first.Flags[wave];
            var basePoints = wave / 3 + 1;
            var points = basePoints;
            var plain = 0;
            var forced = new List<int>();
            if (isFlag)
            {
                plain = Math.Min(points, rules.FlagPlainZombieCap);
                points = (int)(points * rules.FlagPointMultiplier);
                for (var n = 0; n < plain; n++)
                {
                    forced.Add(rules.FlagPlainZombieTypeIndex);
                    points -= zombies[rules.FlagPlainZombieTypeIndex].Value;
                }
                forced.Add(rules.FlagZombieTypeIndex);
                points -= zombies[rules.FlagZombieTypeIndex].Value;
            }
            var afterFlag = points;
            points = (int)(points * rules.PointMultiplier);
            var afterMultiply = points;
            var missing = new List<int>();
            if (wave == waveCount - 1 && rules.FinalWaveAddAllAllowed)
            {
                foreach (var typeIndex in rules.AllowedZombieTypeIndices.OrderBy(index => index))
                {
                    if (forced.Contains(typeIndex)) continue;
                    if (!zombies.TryGetValue(typeIndex, out var def)) continue;
                    if (def.Id.Contains("YETI", StringComparison.OrdinalIgnoreCase)) continue;
                    missing.Add(typeIndex);
                    points -= def.Value;
                }
            }
            budgets.Add(new PlannedWaveBudget
            {
                Index = wave, IsFlag = isFlag, BasePoints = basePoints, PlainNormals = plain,
                PointsAfterFlag = afterFlag, PointMultiplier = rules.PointMultiplier,
                PointsAfterMultiplier = afterMultiply, IntroZombieTypeIndex = -1,
                ForcedZombieTypeIndices = forced.ToArray(), MissingZombieTypeIndices = missing.ToArray(),
                PointsAfterMissing = points, SpendBudget = points,
            });
        }
        var rebuilt = new ResolvedPointRules
        {
            PointMultiplier = rules.PointMultiplier, Budgets = budgets, BasePoints = rules.BasePoints,
            PointsEveryWaves = rules.PointsEveryWaves, PointsStep = rules.PointsStep,
            PointsByWave = rules.PointsByWave, MaxZombiesPerWave = rules.MaxZombiesPerWave,
            FlagWaveIndices = rules.FlagWaveIndices, FlagWaveEvery = rules.FlagWaveEvery,
            FlagPointMultiplier = rules.FlagPointMultiplier, FlagPlainZombieCap = rules.FlagPlainZombieCap,
            FlagPlainZombieTypeIndex = rules.FlagPlainZombieTypeIndex, FlagZombieTypeIndex = rules.FlagZombieTypeIndex,
            FinalWaveAddAllAllowed = rules.FinalWaveAddAllAllowed,
            AddIntroducedAtHalf = rules.AddIntroducedAtHalf, AddIntroducedAtFinal = rules.AddIntroducedAtFinal,
            IntroducedZombieTypeIndex = -1, NormalCountdown = rules.NormalCountdown,
            CountdownRandomRange = rules.CountdownRandomRange, AfterFlagCountdown = rules.AfterFlagCountdown,
            AllowedZombieTypeIndices = rules.AllowedZombieTypeIndices,
        };
        return new LevelWaveSchedule
        {
            Mode = WaveMode.Points, WaveCount = waveCount, FirstCountdownTicks = first.FirstCountdownTicks,
            FirstCountdownReplayTicks = first.FirstCountdownReplayTicks, ScriptWaves = Array.Empty<PlannedWave>(),
            Points = rebuilt, Flags = first.Flags.ToArray(), HugeWaves = first.HugeWaves.ToArray(),
            HugeWaveWarningTicks = first.HugeWaveWarningTicks,
            HugeWaveTriggerCountdown = first.HugeWaveTriggerCountdown,
            HugeWaveWarningTextKey = first.HugeWaveWarningTextKey,
            HealthMinFraction = first.HealthMinFraction, HealthMaxFraction = first.HealthMaxFraction,
            HealthFloorCountdown = first.HealthFloorCountdown, HealthMinElapsedTicks = first.HealthMinElapsedTicks,
            SpawnStaggerTicks = first.SpawnStaggerTicks,
        };
    }
}
