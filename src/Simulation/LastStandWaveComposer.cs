using System;
using System.Collections.Generic;
using System.Linq;
using PVZGodotZP.Core;
using PVZGodotZP.Data;

namespace PVZGodotZP.Simulation;

/// <summary>One Last Stand stage's wave table and fixed allowed pool (10 zombie types).</summary>
public sealed class LastStandStageComposition
{
    public int Stage { get; init; }
    public int WaveCount { get; init; }
    public IReadOnlyList<IReadOnlyList<int>> Waves { get; init; } = Array.Empty<IReadOnlyList<int>>();
    public IReadOnlyList<int> AllowedZombieTypeIndices { get; init; } = Array.Empty<int>();
    /// <summary>Board::PickZombieWaves 651-653 base points per wave (before flag plain-normals/multiplier).</summary>
    public IReadOnlyList<int> BasePointsByWave { get; init; } = Array.Empty<int>();
    /// <summary>Flag-wave plain normal count min(points,8); 0 on normal waves. Flags at wave 9 only.</summary>
    public IReadOnlyList<int> PlainNormalsByWave { get; init; } = Array.Empty<int>();
}

/// <summary>
/// v1.0.21 1051 Last Stand wave composition (original GAMEMODE_CHALLENGE_LAST_STAND):
///  * Challenge::InitZombieWaves 2660-2671: fixed 10-type allowed pool for all 5 stages:
///    NORMAL, CONE, PAIL(Bucket), SCREEN_DOOR, FOOTBALL, NEWSPAPER, JACK_IN_THE_BOX,
///    POLE_VAULTING, DOLPHIN_RIDER, LADDER. There is no survival allowed-pool lottery and no
///    survival weighting/decay/cap (PickZombieType's survival branches check IsSurvivalMode).
///  * Board::GetNumWavesPerSurvivalStage 9757-9761: LAST_STAND -> 10 waves per stage.
///  * Board::PickZombieWaves 651-653: aZombiePoints = (stage*10 + wave + 10) * 2 / 5 + 1
///    (integer arithmetic, same for every stage, no +10 survival formula).
///  * flag wave (wave 9, IsFlagWave): plain normals min(points,8), aZombiePoints *= 2.5f
///    (int truncation), plus one ZOMBIE_FLAG; PutZombieInWave charges their values.
///  * remaining budget is spent with the generic PickZombieType (weighted by ZombieDef.PickWeight,
///    FirstAllowedWave and Value gates); WaveBudgetComposer is that same generic production path.
///  * standalone challenge: GetIntroducedZombieType returns INVALID (Adventure only), no
///    PutInMissingZombies, no Column/LittleTrouble/Stormy multipliers.
/// RNG: same shared board Mt19937 as the runtime; called at InitLevel stage0 and again at
/// LastStandCompletedStage (original InitZombieWaves -> PickZombieWaves for the next stage).
/// </summary>
public static class LastStandWaveComposer
{
    public static readonly int[] AllowedZombieTypeIndices =
    {
        SurvivalWaveComposer.ZombieNormal,
        SurvivalWaveComposer.ZombieCone,
        SurvivalWaveComposer.ZombiePoleVaulter,
        SurvivalWaveComposer.ZombieBucket,
        SurvivalWaveComposer.ZombieNewspaper,
        SurvivalWaveComposer.ZombieScreenDoor,
        SurvivalWaveComposer.ZombieFootball,
        SurvivalWaveComposer.ZombieDolphin,
        SurvivalWaveComposer.ZombieJackInTheBox,
        SurvivalWaveComposer.ZombieLadder,
    };

    /// <summary>Board::PickZombieWaves 651-653 (int math).</summary>
    public static int PointsForWave(int stage, int wave) => (stage * 10 + wave + 10) * 2 / 5 + 1;

    public static LastStandStageComposition ComposeStage(int stage, GameData data, Mt19937 rng)
    {
        ArgumentNullException.ThrowIfNull(data);
        ArgumentNullException.ThrowIfNull(rng);
        if (stage < 0) throw new ArgumentOutOfRangeException(nameof(stage));
        var byIndex = data.Zombies.ToDictionary(z => z.TypeIndex);
        var allowed = AllowedZombieTypeIndices.OrderBy(t => t).ToArray();
        foreach (var type in allowed)
            if (!byIndex.ContainsKey(type))
                throw new InvalidOperationException($"LastStand composer: missing zombie type {type}");
        int Value(int type) => byIndex[type].Value;

        const int waveCount = 10;
        var budgets = new List<PlannedWaveBudget>(waveCount);
        for (var wave = 0; wave < waveCount; wave++)
        {
            var isFlag = wave % 10 == 9;
            var basePoints = PointsForWave(stage, wave);
            var points = basePoints;
            var forced = new List<int>();
            var plain = 0;
            var afterFlag = points;
            if (isFlag)
            {
                plain = Math.Min(points, 8);             // aPlainZombiesNum = min(aZombiePoints, 8)
                points = (int)(points * 2.5f);            // aZombiePoints *= 2.5f (int truncation)
                afterFlag = points;
                for (var i = 0; i < plain; i++)
                {
                    forced.Add(SurvivalWaveComposer.ZombieNormal);
                    points -= Value(SurvivalWaveComposer.ZombieNormal);
                }
                forced.Add(SurvivalWaveComposer.ZombieFlag);
                points -= Value(SurvivalWaveComposer.ZombieFlag);
            }
            if (points < 0) throw new InvalidOperationException($"LastStand stage {stage} wave {wave}: negative spend {points}");
            budgets.Add(new PlannedWaveBudget
            {
                Index = wave,
                IsFlag = isFlag,
                BasePoints = basePoints,
                PlainNormals = plain,
                PointsAfterFlag = afterFlag,
                PointMultiplier = 1.0,
                PointsAfterMultiplier = points,
                IntroZombieTypeIndex = -1,                    // GetIntroducedZombieType: Adventure only
                ForcedZombieTypeIndices = forced,             // PutZombieInWave(normal x plain, flag)
                MissingZombieTypeIndices = Array.Empty<int>(), // PutInMissingZombies: Adventure only
                PointsAfterMissing = points,
                SpendBudget = points,
            });
        }

        var rules = new ResolvedPointRules
        {
            AllowedZombieTypeIndices = allowed,
            MaxZombiesPerWave = SurvivalWaveComposer.MaxZombiesInWave,
            Budgets = budgets,
            FlagWaveIndices = new[] { 9 },
            FlagWaveEvery = 10,
        };
        var waves = new List<IReadOnlyList<int>>(waveCount);
        foreach (var budget in budgets)
            waves.Add(WaveBudgetComposer.ComposeWave(rules, byIndex, rng, budget));
        return new LastStandStageComposition
        {
            Stage = stage,
            WaveCount = waveCount,
            Waves = waves,
            AllowedZombieTypeIndices = allowed,
            BasePointsByWave = budgets.Select(b => b.BasePoints).ToArray(),
            PlainNormalsByWave = budgets.Select(b => b.PlainNormals).ToArray(),
        };
    }
}
