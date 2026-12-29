using System;
using System.Collections.Generic;

namespace PVZGodotZP.Data;

// v1.0.21 ZomBotany 2 (MiniGames row3 col1 = page index 16, original
// GAMEMODE_CHALLENGE_WAR_AND_PEAS_2). Merged into MiniGameCatalog.cs by r165-minigame:
// register Playable(16, "WAR_AND_PEAS_2", WarAndPeas2LevelId, "ZomBotany 2", 0) and
// WarAndPeas2LevelId => BuildWarAndPeas2(entry, data, canSpawnYetis).
//
// 1051 source evidence (work/coffee_ref_repo/src):
//   Board::PickZombieWaves 630-633: 30 waves; 683-690: flag waves only x2.5, no Flag/normal
//   injection; No mode multiplier; no Adventure introduction/missing zombies.
//   Challenge::InitZombieWaves 2440-2448: pool = PEA_HEAD, WALLNUT_HEAD, JALAPENO_HEAD,
//   GATLING_HEAD, SQUASH_HEAD, TALLNUT_HEAD; 2489-2490 adds YETI when CanSpawnYetis().
//   PickBackground 965-969: BACKGROUND_3_POOL (waterygraves, 6 rows, pool rows 2/3).
//   Zombie::ZombieTypeCanGoInPool 8288-8298 allows every plant-head type in the pool.
//   Board::InitLevel: startingSun 50, coin drops on. CutScene scrolling intro + challenge title
//   house label; PoolSplash/ducky appearance applies to pool-row spawns automatically.
public static partial class MiniGameCatalog
{
    public const string WarAndPeas2LevelId = "MG-WAR_AND_PEAS_2";

    public static LevelDefinition BuildWarAndPeas2(MiniGameMenuEntry entry, GameData data, bool canSpawnYetis = false)
    {
        ArgumentNullException.ThrowIfNull(entry);
        ArgumentNullException.ThrowIfNull(data);
        // 3-1: pool (background3.jpg, 6 rows, waterygraves) and Index 21 (>7 => chooser always).
        return BuildZomBotany(entry, data, "3-1", "WAR_AND_PEAS_2", 30,
            new List<string>
            {
                "ZOMBIE_PEA_HEAD", "ZOMBIE_WALLNUT_HEAD", "ZOMBIE_JALAPENO_HEAD",
                "ZOMBIE_GATLING_HEAD", "ZOMBIE_SQUASH_HEAD", "ZOMBIE_TALLNUT_HEAD",
            }, canSpawnYetis, poolStage: true);
    }
}
