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
/// R165: also models the introduced zombie at N/2 + final wave, 5-5 BungeeBlitz flag waves
/// (5 BUNGEE each, x2 points) and the 5-10 final boss/GARGANTUAR wave; random picks stay in
/// WaveBudgetComposer.
/// </summary>
public static class WaveReplayRules
{
    public const int ReplayWavesPerFlag = 10;

    public static LevelWaveSchedule BuildFinishedAdventureSchedule(LevelWaveSchedule first, GameData data,
        bool bungeeBlitz = false, bool finalBossLevel = false)
    {
        ArgumentNullException.ThrowIfNull(first);
        ArgumentNullException.ThrowIfNull(data);
        if (first.Mode != WaveMode.Points || first.Points is null)
            throw new InvalidOperationException("replay schedule generator requires a points schedule");
        var rules = first.Points;
        var waveCount = first.WaveCount < 10 ? 20 : first.WaveCount + 10;
        var zombies = data.Zombies.ToDictionary(zombie => zombie.TypeIndex);
        var budgets = new List<PlannedWaveBudget>(waveCount);
        var flags = new bool[waveCount];
        // R165: finished-adventure replay on W5 (source Board.cpp 640/724-739): the introduced
        // zombie (GetIntroducedZombieType = first type with startingLevel == mLevel) is inserted
        // at aWave == mNumWaves/2 and at the final wave (DUCKY_TUBE excluded; YETI/DIGGER/BALLOON
        // never occur on W5). Value is charged to the same points balance.
        var introType = rules.IntroducedZombieTypeIndex;
        var introIsDucky = introType >= 0 && zombies.TryGetValue(introType, out var introDef) &&
            string.Equals(introDef.Id, "DUCKY_TUBE_ZOMBIE", StringComparison.Ordinal);
        var supportsIntro = introType >= 0 && !introIsDucky;
        if (supportsIntro && !zombies.ContainsKey(introType))
            throw new InvalidOperationException($"replay introduced zombie {introType} has no definition");
        var bungeeType = -1;
        if (bungeeBlitz)
        {
            bungeeType = data.Zombies.FirstOrDefault(zombie => string.Equals(zombie.Id, "BUNGEE_ZOMBIE", StringComparison.Ordinal))?.TypeIndex ?? -1;
            if (bungeeType < 0) throw new InvalidOperationException("replay BungeeBlitz requires BUNGEE_ZOMBIE definition");
        }
        var gargType = -1;
        if (finalBossLevel)
        {
            gargType = data.Zombies.FirstOrDefault(zombie => string.Equals(zombie.Id, "GARGANTUAR", StringComparison.Ordinal))?.TypeIndex ?? -1;
            if (gargType < 0) throw new InvalidOperationException("replay level 50 requires GARGANTUAR definition");
        }
        for (var wave = 0; wave < waveCount; wave++)
        {
            var isFlag = wave % ReplayWavesPerFlag == ReplayWavesPerFlag - 1;
            flags[wave] = isFlag;
            var basePoints = wave * 2 / 5 + 1;
            var points = basePoints;
            var plain = 0;
            var forced = new List<int>();
            var afterFlag = points;
            var afterMultiply = points;
            var afterMissing = points;
            var introAdded = -1;
            var bungeeSkip = false;
            // Board::PickZombieWaves 648-657: adventure 5-5 BungeeBlitz adds 5 BUNGEE at the top of
            // every flag wave. Non-final flag waves stop there. The points assignment after this
            // block overwrites the picker balance, so the final flag wave continues from basePoints.
            if (bungeeBlitz && isFlag)
            {
                for (var i = 0; i < 5; i++) forced.Add(bungeeType);
                if (wave != waveCount - 1)
                {
                    bungeeSkip = true;
                }
            }
            if (!bungeeSkip)
            {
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
                afterFlag = points;
                points = (int)(points * rules.PointMultiplier);
                afterMultiply = points;
                var spawnIntro = supportsIntro && (wave == waveCount / 2 || wave == waveCount - 1);
                if (spawnIntro)
                {
                    forced.Add(introType);
                    points -= zombies[introType].Value;
                    introAdded = introType;
                }
                if (finalBossLevel && wave == waveCount - 1)
                {
                    forced.Add(gargType);
                    points -= zombies[gargType].Value;
                }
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
                afterMissing = points;
                budgets.Add(new PlannedWaveBudget
                {
                    Index = wave,
                    IsFlag = isFlag,
                    BasePoints = basePoints,
                    PlainNormals = plain,
                    PointsAfterFlag = afterFlag,
                    PointMultiplier = rules.PointMultiplier,
                    PointsAfterMultiplier = afterMultiply,
                    IntroZombieTypeIndex = introAdded,
                    ForcedZombieTypeIndices = forced.ToArray(),
                    MissingZombieTypeIndices = missing.ToArray(),
                    PointsAfterMissing = afterMissing,
                    SpendBudget = Math.Max(0, points),
                });
            }
            else
            {
                budgets.Add(new PlannedWaveBudget
                {
                    Index = wave,
                    IsFlag = isFlag,
                    BasePoints = basePoints,
                    PlainNormals = 0,
                    PointsAfterFlag = 0,
                    PointMultiplier = rules.PointMultiplier,
                    PointsAfterMultiplier = 0,
                    IntroZombieTypeIndex = -1,
                    ForcedZombieTypeIndices = forced.ToArray(),
                    MissingZombieTypeIndices = Array.Empty<int>(),
                    PointsAfterMissing = 0,
                    SpendBudget = 0,
                });
            }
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
            IntroducedZombieTypeIndex = supportsIntro ? introType : -1,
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
            HugeWaves = flags.ToArray(),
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

    /// <summary>
    /// r141 4-10 Stormy Night replay schedule: source Board::PickZombieWaves for
    /// HasFinishedAdventure + mLevel=40 (CanSpawnYetis true): 20 + 10 = 30 waves
    /// (Board.cpp:612-615), base points aWave*2/5+1 (673), same flag rules as replay, ×3
    /// point multiplier (708-711). The introduced zombie is ZOMBIE_YETI; it is put into the
    /// wave only at aWave == mNumWaves/2 (index 15, 730) and not at the final wave; its
    /// value 4 is subtracted from that wave's spend budget (PutZombieInWave). Missing-zombie
    /// final-wave fill skips YETI (PutInMissingZombies) and allowed zombies remain the 7
    /// non-Yeti types. The returned budget at index15 is the replay formula with Yeti forced
    /// (spend 21-4=17); index29 is a 30-wave flag wave with the usual six missing types.
    /// R3-D1: Board::InitZombieWaves 1222 calls PickZombieWaves() and only afterwards, 1227,
    /// clears mApp->mSawYeti. PickZombieWaves 728-734 places the index15 YETI only when
    /// !mSawYeti. The one-shot sawYeti carry (LawnApp 1000-1008 restart: mSawYeti =
    /// mBoard->mKilledYeti) therefore suppresses the index15 Yeti for exactly this board and
    /// the 30-wave table is otherwise unchanged (build the plain replay schedule).
    /// </summary>
    public static LevelWaveSchedule BuildFinishedAdventureStormySchedule(LevelWaveSchedule first,
        GameData data, bool sawYeti = false)
    {
        ArgumentNullException.ThrowIfNull(first);
        ArgumentNullException.ThrowIfNull(data);
        var baseSchedule = BuildFinishedAdventureSchedule(first, data);
        if (sawYeti)
            return baseSchedule;
        var yeti = data.Zombies.FirstOrDefault(zombie =>
            string.Equals(zombie.Id, "ZOMBIE_YETI", StringComparison.Ordinal))
            ?? throw new InvalidOperationException("ZOMBIE_YETI definition missing; cannot build a Stormy replay schedule");
        var rules = baseSchedule.Points!;
        var waveCount = baseSchedule.WaveCount;
        var half = waveCount / 2;
        var budgets = new List<PlannedWaveBudget>(rules.Budgets.Count);
        foreach (var budget in rules.Budgets)
        {
            if (budget.Index != half)
            {
                budgets.Add(budget);
                continue;
            }
            var forced = new List<int>(budget.ForcedZombieTypeIndices) { yeti.TypeIndex };
            var afterMissing = budget.PointsAfterMissing - yeti.Value;
            budgets.Add(new PlannedWaveBudget
            {
                Index = budget.Index,
                IsFlag = budget.IsFlag,
                BasePoints = budget.BasePoints,
                PlainNormals = budget.PlainNormals,
                PointsAfterFlag = budget.PointsAfterFlag,
                PointMultiplier = budget.PointMultiplier,
                PointsAfterMultiplier = budget.PointsAfterMultiplier,
                IntroZombieTypeIndex = yeti.TypeIndex,
                ForcedZombieTypeIndices = forced.ToArray(),
                MissingZombieTypeIndices = budget.MissingZombieTypeIndices.ToArray(),
                PointsAfterMissing = afterMissing,
                SpendBudget = afterMissing,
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
            FlagWaveIndices = rules.FlagWaveIndices,
            FlagWaveEvery = rules.FlagWaveEvery,
            FlagPointMultiplier = rules.FlagPointMultiplier,
            FlagPlainZombieCap = rules.FlagPlainZombieCap,
            FlagPlainZombieTypeIndex = rules.FlagPlainZombieTypeIndex,
            FlagZombieTypeIndex = rules.FlagZombieTypeIndex,
            FinalWaveAddAllAllowed = rules.FinalWaveAddAllAllowed,
            AddIntroducedAtHalf = true,
            AddIntroducedAtFinal = false,
            IntroducedZombieTypeIndex = yeti.TypeIndex,
            NormalCountdown = rules.NormalCountdown,
            CountdownRandomRange = rules.CountdownRandomRange,
            AfterFlagCountdown = rules.AfterFlagCountdown,
            AllowedZombieTypeIndices = rules.AllowedZombieTypeIndices,
        };
        return new LevelWaveSchedule
        {
            Mode = WaveMode.Points,
            WaveCount = waveCount,
            FirstCountdownTicks = baseSchedule.FirstCountdownTicks,
            FirstCountdownReplayTicks = baseSchedule.FirstCountdownReplayTicks,
            ScriptWaves = Array.Empty<PlannedWave>(),
            Points = replayRules,
            Flags = baseSchedule.Flags,
            HugeWaves = baseSchedule.HugeWaves,
            HugeWaveWarningTicks = baseSchedule.HugeWaveWarningTicks,
            HugeWaveTriggerCountdown = baseSchedule.HugeWaveTriggerCountdown,
            HugeWaveWarningTextKey = baseSchedule.HugeWaveWarningTextKey,
            HealthMinFraction = baseSchedule.HealthMinFraction,
            HealthMaxFraction = baseSchedule.HealthMaxFraction,
            HealthFloorCountdown = baseSchedule.HealthFloorCountdown,
            HealthMinElapsedTicks = baseSchedule.HealthMinElapsedTicks,
            SpawnStaggerTicks = baseSchedule.SpawnStaggerTicks,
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