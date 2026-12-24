using PVZGodotZP.Core;

namespace PVZGodotZP.Data;

/// <summary>
/// r129: CutScene::PlaceStreetZombies type-specific rules used by the real-window pool
/// previews. These are original zombie-type capabilities, never level-id branches. The
/// types are the original ZombieType numbers (== ZombieDef.TypeIndex).
/// </summary>
public static class StreetPreviewRules
{
    public const int LegacyZombieZamboni = 12;
    public const int LegacyZombieBobsled = 13;
    public const int LegacyZombiePoleVaulter = 3;
    public const int LegacyZombieDuckyTube = 10;
    /// <summary>ZombieType index 19: CutScene::PlaceStreetZombies 524-527 counts Yeti only on a
    /// Stormy Night stage (the Stormy replay wave list is its only source).</summary>
    public const int LegacyZombieYeti = 19;
    /// <summary>ZombieType 20 ZOMBIE_BUNGEE: street preview is specially placed at (950,50),
    /// does not pick/occupy a street grid cell, and its candidate counter is clamped to 1.</summary>
    public const int LegacyZombieBungee = 20;
    public static bool IsBungeePreview(int typeIndex) => typeIndex == LegacyZombieBungee;
    public static bool IsSinglePreviewCandidate(int typeIndex) =>
        typeIndex == LegacyZombieBungee || typeIndex == LegacyZombieBobsled;

    /// <summary>
    /// CutScene::PlaceStreetZombies 555-558 (PvZ-Portable d8be0dc): after the candidate-count
    /// pass and the Last Stand adjustment, StageHasPool() (= Pool or Fog; Board.cpp 8734-8737)
    /// overwrites aZombieTypeCount[ZOMBIE_DUCKY_TUBE] = 1. That counter is then fed through
    /// the small-zombie loop 579-591: clamp(1 * capacity / aTotalZombieCount, 1, 1) = 1.
    /// The total was already fixed in 506-542, so the forced entry keeps its candidate
    /// count at 0 (the wave list does not contain it) and aTotalZombieCount is unchanged.
    /// ZOMBIE_DUCKY_TUBE is ZombieType index 10 (ConstEnums.h 1341-1357), so the entry
    /// sorts in the small pass by that original TypeIndex, never appended at the end.
    /// </summary>
    public static bool IsStageHasPoolForcedPreview(int typeIndex) => typeIndex == LegacyZombieDuckyTube;

    /// <summary>
    /// Original CutScene::PlaceStreetZombies places a Gargantuar/Zamboni once in the
    /// large pass (independent of its wave candidate count). Only Zamboni is implemented
    /// and reachable from the current street-preview data; Gargantuar/Redeye are dataOnly
    /// and their 2x2 occupancy is deliberately not advertised here.
    /// </summary>
    public static bool IsLargeStreetPreviewZombie(int typeIndex) => typeIndex == LegacyZombieZamboni;

    /// <summary>
    /// Original PlaceStreetZombies skips ZOMBIE_BOBSLED from both candidate counts and
    /// placement outside Bobsled Bonanza (a challenge mode not modelled by LevelScene).
    /// Pool 3-6/3-7/3-9/3-10 still allow it in actual waves; the street preview must not
    /// spawn a bare Bobsled team as a normal idle prop.
    /// </summary>
    public static bool IsSkippedPoolCandidate(int typeIndex) => typeIndex == LegacyZombieBobsled;

    /// <summary>
    /// Original CutScene::CanZombieGoInGridSpot for the pool path. The generic legacy
    /// street math (CreateStreetZombieCells) only removes (4,0); the type-aware pick adds:
    /// - ALL types on a pool stage: x=0 is not a legal street start (CutScene.cpp 233-236,
    ///   inside the gridX != 4 branch, before the type checks); in particular DUCKY_TUBE
    ///   (TypeIndex 10) sees the same 19-cell generic pool grid, never column 0;
    /// - Zamboni: rightmost original column only (it faces left and spans 153 px);
    /// - Pole vaulter: x=0 and, on a pool stage, x=1 are not legal street starts;
    /// - Bobsled (if a future mode opts it in): x=0/1 are not legal on a pool stage.
    /// Non-pool previews keep the previous port rule so old 1-x/2-x layouts do not move.
    /// </summary>
    public static bool CanUseGridCell(
        int typeIndex,
        int gridColumns,
        int gridRows,
        int column,
        int row,
        bool poolStage,
        bool roofStage = false)
    {
        if (column < 0 || row < 0 || column >= gridColumns || row >= gridRows)
            return false;
        if (column == LevelSceneMath.StreetForbiddenColumn && row == LevelSceneMath.StreetForbiddenRow)
            return false;
        // R52 CutScene.cpp 239-242: StageHasRoof also forbids (0,0) in addition to generic (4,0).
        if (roofStage && column == 0 && row == 0)
            return false;
        if (!poolStage)
            return true;
        // CutScene.cpp 219-237: for every gridX != 4 with StageHasPool(), x=0 returns false
        // before the type switch (r144 correction: r129 only applied this to Pole/Bobsled).
        // No actor type is exempt; DUCKY_TUBE (index 10) is a generic small-pass type.
        if (column == 0)
            return false;
        if (typeIndex == LegacyZombieZamboni)
            return column == LevelSceneMath.StreetForbiddenColumn && row != LevelSceneMath.StreetForbiddenRow;
        if (typeIndex == LegacyZombiePoleVaulter || typeIndex == LegacyZombieBobsled)
            return column != 1;
        return true;
    }

    /// <summary>
    /// Original PlaceAZombie's ZOMBONI adjustment is raw slot minus (30,10), and its if/else
    /// branch never reaches the Rand(15) Y/X jitter. The port keeps that no-jitter rule and
    /// moves the 153px-wide vehicle + driver 22px further left (offset -52 instead of -30):
    /// the original anchor 1024 at the 800px chooser puts the measured reanim silhouette
    /// (to x+178 world px) outside both 800 and 1066-wide visible strips. That is a fit-only
    /// adjustment, the rightmost legal column and row are unchanged. Returns true when this
    /// slot is adjusted.
    /// </summary>
    public static bool TryGetSpecialSlotOffset(int typeIndex, bool poolStage, out float offsetX, out float offsetY)
    {
        if (poolStage && typeIndex == LegacyZombieZamboni)
        {
            offsetX = -52f;
            offsetY = -10f;
            return true;
        }
        offsetX = 0f;
        offsetY = 0f;
        return false;
    }
}
