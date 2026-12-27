using PVZGodotZP.Core;
using PVZGodotZP.Data;

namespace PVZGodotZP.Simulation;

/// <summary>Result of composing one Survival stage's 10/20-wave table (Board::PickZombieWaves).</summary>
public sealed class SurvivalStageComposition
{
    public int Stage { get; init; }
    public int WaveCount { get; init; }
    // R165 review1B: this is the value Board::GetSurvivalFlagsCompleted() returned while
    // PickZombieType ran during InitZombieWaves (mCurrentWave still == 20): 2*stage+1 for W=20
    // stage>0. Name kept for existing logs; new code should use FlagsCompletedDuringPick.
    public int FlagsCompletedAtStageStart { get; init; }
    public int FlagsCompletedDuringPick => FlagsCompletedAtStageStart;
    public IReadOnlyList<IReadOnlyList<int>> Waves { get; init; } = Array.Empty<IReadOnlyList<int>>();
    public IReadOnlyList<int> AllowedZombieTypeIndices { get; init; } = Array.Empty<int>();
    public IReadOnlySet<int> AllowedZombieTypes { get; init; } = new HashSet<int>();
}

/// <summary>
/// R165 pure copy of the 1.0.0.1051 Survival wave composition:
///  * Challenge::InitZombieWaves (2548-2566) + InitZombieWavesSurvival (2503-2538): the
///    per-stage allowed-zombie pool is drawn on a stage-local RNG seeded with
///    Board::GetLevelRandSeed (= player id + mBoardRandSeed + stage*101 + GameMode); the port
///    uses the runtime seed as the player-independent base.
///  * Board::PickZombieWaves (598, 653-660, 669-681): 10 waves (normal) / 20 (hard/endless),
///    stage 0 points wave/3+1, later stage points (stage*W+wave)*2/5+1, flag waves at 9/19
///    get min(points,8) plain zombies + a Flag zombie and points *= 2.5f.
///  * Board::PickZombieType (2446-2542): the survival weighting/caps, including the Endless
///    first-allowed-wave ramp, Gargantuar/Zamboni per-wave cap, Redeye caps/weight and the
///    Normal/Cone weight decay.
/// Only the original survival branches are ported; the Adventure/challenge-only multipliers
/// never apply to these 11 menu runs.
/// </summary>
public static class SurvivalWaveComposer
{
    // Original ZombieType enum values (ConstEnums.h), used by source-exact survival branches.
    public const int ZombieNormal = 0;
    public const int ZombieFlag = 1;
    public const int ZombieCone = 2;
    public const int ZombiePoleVaulter = 3;
    public const int ZombieBucket = 4;
    public const int ZombieNewspaper = 5;
    public const int ZombieScreenDoor = 6;
    public const int ZombieFootball = 7;
    public const int ZombieDancer = 8;
    public const int ZombieBackupDancer = 9;
    public const int ZombieDuckyTube = 10;
    public const int ZombieSnorkel = 11;
    public const int ZombieZamboni = 12;
    public const int ZombieBobsled = 13;
    public const int ZombieDolphin = 14;
    public const int ZombieJackInTheBox = 15;
    public const int ZombieBalloon = 16;
    public const int ZombieDigger = 17;
    public const int ZombiePogo = 18;
    public const int ZombieYeti = 19;
    public const int ZombieBungee = 20;
    public const int ZombieLadder = 21;
    public const int ZombieCatapult = 22;
    public const int ZombieGargantuar = 23;
    public const int ZombieImp = 24;
    public const int ZombieBoss = 25;
    public const int ZombiePeaHead = 26;
    public const int ZombieWallnutHead = 27;
    public const int ZombieJalapenoHead = 28;
    public const int ZombieGatlingHead = 29;
    public const int ZombieSquashHead = 30;
    public const int ZombieTallnutHead = 31;
    public const int ZombieRedeyeGargantuar = 32;
    public const int NumZombieTypes = 33;

    public const int MaxZombiesInWave = 50;
    public const int FirstWaveCountdownTicks = 1800;   // ZOMBIE_COUNTDOWN_FIRST_WAVE
    public const int NextStageFirstCountdownTicks = 600; // Board::InitZombieWaves survivalStage>0 (ZOMBIE_COUNTDOWN_RANGE)
    public const int BeforeRepickCountdownTicks = 5499; // ZOMBIE_COUNTDOWN_BEFORE_REPICK
    public const int StageClearCounterTicks = 500;      // mNextSurvivalStageCounter = 500 (FadeOutLevel)
    public const int FinalStageFadeTicks = 600;         // mBoardFadeOutCounter final survival survival
    public const int NormalWavesPerStage = 10;
    public const int HardWavesPerStage = 20;
    public const int NormalStagesToWin = 5;
    public const int HardStagesToWin = 5;
    public const int StartingSun = 50;
    public const int NightNormalGraveLimit = 8;
    public const int NightHardGraveLimit = 12;

    /// <summary>Board::GetNumWavesPerSurvivalStage: normal 10, hard/endless 20.</summary>
    public static int WavesPerStage(bool isNormal) => isNormal ? NormalWavesPerStage : HardWavesPerStage;

    /// <summary>Board::GetSurvivalFlagsCompleted at stage start / with currentWave passed in.</summary>
    public static int FlagsCompleted(int stage, int wavesPerStage, int currentWave) =>
        stage * (wavesPerStage / 10) + currentWave / 10;

    /// <summary>Board::IsFinalSurvivalStage (normal ≥5 flags, hard ≥10, endless never).</summary>
    public static bool IsFinalStage(bool isEndless, bool isHard, int stage, int wavesPerStage) =>
        !isEndless && wavesPerStage * (stage + 1) / 10 >= (isHard ? 10 : 5);

    /// <summary>Zombie::IsZombotany (six plant-headed zombies).</summary>
    public static bool IsZombotany(int type) => type is >= ZombiePeaHead and <= ZombieTallnutHead;

    /// <summary>Board::IsZombieTypeSpawnedOnly (backup dancer, bobsled team, imp).</summary>
    public static bool IsSpawnedOnly(int type) =>
        type is ZombieBackupDancer or ZombieBobsled or ZombieImp;

    /// <summary>Board::IsZombieTypePoolOnly.</summary>
    public static bool IsPoolOnly(int type) => type is ZombieSnorkel or ZombieDolphin;

    /// <summary>
    /// Challenge::InitZombieWaves (2548-2567): stage 0 = Normal+Cone (or +Bucket for Hard/Endless);
    /// later stages = Challenge::InitZombieWavesSurvival (local MTRand seeded GetLevelRandSeed).
    /// </summary>
    public static HashSet<int> BuildAllowedPool(
        bool isNormal, bool isEndless, int stage, int gameModeIndex, uint boardSeed,
        bool stageHasPool, bool stageHasRoof, bool stageHasGraveStones)
    {
        var allowed = new HashSet<int>();
        if (stage == 0)
        {
            allowed.Add(ZombieNormal);
            allowed.Add(ZombieCone);
            if (!isNormal) allowed.Add(ZombieBucket); // Hard + Endless
            return allowed;
        }

        allowed.Add(ZombieNormal);
        var rng = new Mt19937(unchecked(boardSeed + (uint)(stage * 101) + (uint)gameModeIndex));
        if (rng.NextBelow(5) == 0) allowed.Add(ZombieNewspaper);
        else allowed.Add(ZombieCone);

        var flagsCompleted = FlagsCompletedDuringPick(stage, isNormal ? NormalWavesPerStage : HardWavesPerStage);
        var capacity = Math.Min(stage + 1, 9);
        while (capacity > 0)
        {
            var z = rng.NextBelow(NumZombieTypes);
            if (allowed.Contains(z)) continue;
            if (IsPoolOnly(z) && !stageHasPool) continue;
            if (stageHasRoof && z is ZombieDigger or ZombieDancer) continue;
            if (stageHasGraveStones && z == ZombieZamboni) continue;
            if (!stageHasRoof && !isEndless && z == ZombieBungee) continue;
            if (flagsCompleted < 10 && z == ZombieRedeyeGargantuar) continue;
            if (isNormal && z > ZombieSnorkel) continue;
            if (IsSpawnedOnly(z) || IsZombotany(z) || z == ZombieDuckyTube || z == ZombieYeti) continue;
            allowed.Add(z);
            capacity--;
        }
        return allowed;
    }

    /// <summary>
    /// Compose one Survival stage's wave lists. Consumes the shared board RNG only for the
    /// weighted PickZombieType rolls (as PickZombieWaves did at Board init); the allowed-pool
    /// draw uses its own local MTRand, exactly like Challenge::InitZombieWavesSurvival.
    /// </summary>
    public static SurvivalStageComposition ComposeStage(
        bool isNormal, bool isHard, bool isEndless, int stage, int gameModeIndex,
        int wavesPerStage, uint boardSeed, bool stageHasPool, bool stageHasRoof,
        bool stageHasGraveStones, GameData data, Mt19937 boardRng)
    {
        ArgumentNullException.ThrowIfNull(data);
        ArgumentNullException.ThrowIfNull(boardRng);
        if (wavesPerStage is not (10 or 20))
            throw new ArgumentOutOfRangeException(nameof(wavesPerStage), "survival waves per stage is 10 or 20");
        if (isEndless && isNormal)
            throw new ArgumentException("endless cannot be normal");

        // Def values by typeIndex; original GetZombieDefinition(type).
        var zombies = data.Zombies.OrderBy(z => z.TypeIndex).ToArray();
        if (zombies.Length < NumZombieTypes)
            throw new InvalidOperationException($"survival composer needs {NumZombieTypes} zombie definitions, found {zombies.Length}");
        int Value(int type) => zombies[type].Value;
        int PickWeight(int type) => zombies[type].PickWeight;
        int FirstAllowedWave(int type) => zombies[type].FirstAllowedWave;

        var allowed = BuildAllowedPool(isNormal, isEndless, stage, gameModeIndex, boardSeed,
            stageHasPool, stageHasRoof, stageHasGraveStones);
        var allowedList = allowed.OrderBy(type => type).ToArray();
        var flagsCompleted = FlagsCompletedDuringPick(stage, wavesPerStage);
        var waves = new List<IReadOnlyList<int>>(wavesPerStage);
        // R165 review2: ZombiePickerInit (Board.cpp 620-621, 541-547) zeroes mAllWavesZombieTypeCount
        // ONCE before the wave loop. ZombiePickerInitForWave (630) only clears the per-wave
        // mZombieTypeCount; mAllWavesZombieTypeCount accumulates the whole stage via
        // PutZombieInWave (559) incl. flag-wave picks. PickZombieType's non-flag Redeye cap
        // (2483-2490) compares against this stage-wide total, so it must NOT be re-created per wave.
        var allWavesCounts = new int[NumZombieTypes];

        for (var wave = 0; wave < wavesPerStage; wave++)
        {
            var list = new List<int>();
            var counts = new int[NumZombieTypes];
            var isFlagWave = wave % 10 == 9;

            // Board::PickZombieWaves 653-660 (survival branch).
            int points;
            if (stage > 0) points = (stage * wavesPerStage + wave) * 2 / 5 + 1;
            else points = wave / 3 + 1;

            if (isFlagWave)
            {
                var plain = Math.Min(points, 8);
                points = (int)(points * 2.5f);
                for (var i = 0; i < plain; i++)
                {
                    list.Add(ZombieNormal);
                    counts[ZombieNormal]++;
                    allWavesCounts[ZombieNormal]++;
                    points -= Value(ZombieNormal);
                }
                list.Add(ZombieFlag);
                counts[ZombieFlag]++;
                allWavesCounts[ZombieFlag]++;
                points -= Value(ZombieFlag);
            }

            while (points > 0 && list.Count < MaxZombiesInWave)
            {
                var pick = PickZombieType(points, wave, flagsCompleted, isEndless, allowedList,
                    counts, allWavesCounts, Value, PickWeight, FirstAllowedWave, boardRng);
                list.Add(pick);
                counts[pick]++;
                allWavesCounts[pick]++;
                points -= Value(pick);
            }

            waves.Add(list);
        }

        return new SurvivalStageComposition
        {
            Stage = stage,
            WaveCount = wavesPerStage,
            FlagsCompletedAtStageStart = flagsCompleted,
            Waves = waves,
            AllowedZombieTypeIndices = allowedList,
            AllowedZombieTypes = allowed,
        };
    }

    /// <summary>R165 review1B (B): Board::GetSurvivalFlagsCompleted as observed DURING InitZombieWaves.
    /// InitSurvivalStage calls InitZombieWaves before mCurrentWave is reset; it is still the previous
    /// stage's mNumWaves (20). IsFlagWave(19) is true, mBoardFadeOutCounter &lt; 0 and
    /// mNextSurvivalStageCounter == 0, so Board.cpp 5140-5145 subtracts the just-spawned flag:
    /// aCurrentWave = 19 -> 19/10 = 1. Completion formula: stage*(W/10) + (W-1)/10.
    /// W=20 &amp; stage&gt;0 -> 2*stage+1 (stage4=9, 5=11, 6=13, 7=15, 8=17); W=10 -> stage (no
    /// numerical change); stage 0 (initial InitLevel, mCurrentWave==0) -> 0. Every PickZombieType
    /// call and InitZombieWavesSurvival's Redeye gate see this same value throughout the pick.</summary>
    public static int FlagsCompletedDuringPick(int stage, int wavesPerStage)
    {
        if (stage <= 0) return 0;
        return stage * (wavesPerStage / 10) + (wavesPerStage - 1) / 10;
    }

    /// <summary>Board::PickZombieType 2446-2542, only the survival branches.</summary>
    private static int PickZombieType(
        int points, int wave, int flagsCompleted, bool isEndless,
        IReadOnlyList<int> allowed, int[] counts, int[] allWavesCounts,
        Func<int, int> value, Func<int, int> pickWeight, Func<int, int> firstAllowedWave,
        Mt19937 rng)
    {
        var types = new int[allowed.Count];
        var weights = new int[allowed.Count];
        var n = 0;
        var isFlagWave = wave % 10 == 9;
        foreach (var type in allowed)
        {
            if (type == ZombieBungee && isEndless)
            {
                if (!isFlagWave) continue;
            }
            else
            {
                var first = firstAllowedWave(type);
                if (isEndless)
                {
                    var allowedWave = first - SurvivalEndlessSpawnRules.Curve(18, 50, flagsCompleted, 0, 15);
                    first = Math.Max(allowedWave, 1);
                }
                if (wave + 1 < first || points < value(type)) continue;
            }

            var weight = pickWeight(type);
            if (type is ZombieGargantuar or ZombieZamboni)
            {
                if (counts[type] >= SurvivalEndlessSpawnRules.Curve(10, 50, flagsCompleted, 2, 50)) continue;
            }
            else if (type == ZombieRedeyeGargantuar)
            {
                if (isFlagWave)
                {
                    if (counts[type] >= SurvivalEndlessSpawnRules.Curve(14, 100, flagsCompleted, 1, 50)) continue;
                }
                else
                {
                    if (allWavesCounts[type] >= SurvivalEndlessSpawnRules.Curve(10, 110, flagsCompleted, 1, 50)) continue;
                    weight = 1000;
                }
            }
            else if (type == ZombieNormal)
            {
                weight = SurvivalEndlessSpawnRules.Curve(10, 50, flagsCompleted, weight, weight / 10);
            }
            else if (type == ZombieCone)
            {
                weight = SurvivalEndlessSpawnRules.Curve(10, 50, flagsCompleted, weight, weight / 4);
            }

            types[n] = type; weights[n] = weight; n++;
        }

        if (n == 0)
            throw new InvalidOperationException(
                $"survival wave has no eligible zombie type: stage={flagsCompleted} wave={wave} points={points}");

        var total = 0;
        for (var i = 0; i < n; i++) total += Math.Max(0, weights[i]);
        if (total <= 0)
            throw new InvalidOperationException(
                $"survival wave total weight is zero: stage={flagsCompleted} wave={wave} points={points}");

        var roll = rng.NextBelow(total);
        for (var i = 0; i < n; i++)
        {
            roll -= Math.Max(0, weights[i]);
            if (roll < 0) return types[i];
        }
        return types[n - 1];
    }

    /// <summary>
    /// Board::PickGraveRisingZombieType (2413-2444) for a Survival stage: candidate order
    /// NORMAL, CONE (+PAIL when StageHasGraveStones is false); weights are the generic
    /// pickWeight, zeroed for a type not in the stage's allowed pool (NORMAL is exempt).
    /// The first-time-adventure startingLevel gate does not apply outside Adventure.
    /// </summary>
    public static IReadOnlyList<GraveRisingZombieCandidate> PickRisingCandidates(
        bool stageHasGraveStones, IReadOnlySet<int> allowed, GameData data)
    {
        int Weight(int type, bool alwaysAllowed)
        {
            if (!alwaysAllowed && !allowed.Contains(type)) return 0;
            var def = data.Zombies.FirstOrDefault(z => z.TypeIndex == type);
            return def is null ? 0 : Math.Max(0, def.PickWeight);
        }

        var result = new List<GraveRisingZombieCandidate>(3);
        var order = stageHasGraveStones
            ? new[] { ZombieNormal, ZombieCone }
            : new[] { ZombieNormal, ZombieCone, ZombieBucket };
        foreach (var type in order)
        {
            var weight = Weight(type, type == ZombieNormal);
            if (weight > 0) result.Add(new GraveRisingZombieCandidate(type, weight));
        }
        return result;
    }
}
