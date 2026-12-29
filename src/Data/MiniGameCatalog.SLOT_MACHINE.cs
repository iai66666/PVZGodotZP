using System;
using System.Collections.Generic;
using PVZGodotZP.Core;

namespace PVZGodotZP.Data;

/// <summary>
/// v1.0.21 SLOT_MACHINE (owner r165-mode-ui). Clones the full-lawn day level 1-9 and applies
/// the original 1051 Challenge::InitLevel / PickZombieWaves / InitZombieWaves differences:
/// day BACKGROUND_1, 50 starting sun, fixed three-packet bank SUNFLOWER/PEASHOOTER/SNOW_PEA,
/// allowed NORMAL/CONE/PAIL (+YETI when CanSpawnYetis), 40 point-budget waves at x1, first
/// countdown 1800. The board skips sky sun until the first paid pull and loops the final wave
/// forever until the player banks 2000 sun (LevelRuntime.SlotMachine.cs).
/// </summary>
public static partial class MiniGameCatalog
{
    public const string SlotMachineLevelId = "MG-SLOT_MACHINE";

    private static LevelDefinition BuildSlotMachine(MiniGameMenuEntry entry, GameData data, bool canSpawnYetis)
    {
        // Slot Machine is not a non-scrolling cutscene (CutScene::IsNonScrollingCutscene excludes it),
        // so keep the base day intro/ReadySetPlant; the original challenge house message is the
        // localized challenge name and the bank/board use BACKGROUND_1 with the normal full lawn.
        var d = BaseClone("1-9", entry, data);
        d.IsMinigame = true;
        d.MinigameMode = "slot_machine";
        // 1051 Board::PickBackground 1015-1022: BACKGROUND_1_DAY initializes all six
        // MAX_GRID_SIZE_Y rows: rows 0..4 PLANTROW_NORMAL and row 5 PLANTROW_DIRT. Slot is not
        // an adventure first-run/Resodded override, so its dedicated board keeps the full six-row
        // geometry (row picker/smooth array 6, row5 dirt) while only rows 0..4 are playable.
        // Do not collapse the board to the port's default 5-row day Plan: row5 is needed for
        // GridToPixelY(0,5)=580, the 6-entry row picker and the 1051 pixel-row contract.
        d.Terrain.Rows = 6;
        d.Terrain.PlayableRows = new List<int> { 0, 1, 2, 3, 4 };
        // Board::InitLevel default starting sun for non-adventure modes is 50.
        d.StartingSun = 50;
        d.CoinDropEnabled = true;
        // Board::InitLevel 1639-1654: the three slot packets are fixed (index order matters for
        // the third-reel weighting and payout evaluation).
        d.SeedBank = new LevelSeedBankDefinition
        {
            Mode = "locked",
            Capacity = 3,
            Seeds = new List<string> { "SUNFLOWER", "PEASHOOTER", "SNOW_PEA" },
        };
        if (d.Presentation is not null)
        {
            d.Presentation.SeedBankSlots = 3;
            // CutScene::ShowShovel 1307-1323 excludes Whack/Wallnut Bowling/Beghouled/Twist/
            // Zen/Zombiquarium/Tree/IZombie but NOT Slot Machine. The non-first-time adventure
            // branch sets mShowShovel=true at battle start; standalone Challenge entries always
            // take that branch, so the original Slot HUD has the shovel at GetShovelButtonRect
            // x=600. ShovelAccess=always represents that non-first-time branch without needing
            // a SHOVEL unlock token; the original does not show it during the intro cutscene.
            d.Presentation.ShowShovel = true;
            d.Presentation.ShowShovelInIntro = false;
            d.Presentation.ShovelAccess = "always";
            d.Presentation.ShovelTutorial = null;
        }
        // Challenge::InitZombieWaves default branch: NORMAL, CONE, PAIL; CanSpawnYetis adds YETI
        // for every challenge except Whack and LittleTrouble.
        d.AllowedZombies = new List<string> { "ZOMBIE", "CONEHEAD_ZOMBIE", "BUCKETHEAD_ZOMBIE" };
        AddMiniGameYeti(d, canSpawnYetis);
        // Board::PickZombieWaves non-adventure default: 40 waves, wave/3+1 points, flags every 10,
        // no challenge point multiplier. ApplyMiniPointWaves also clears the script list.
        ApplyMiniPointWaves(d, data, 40, 1.0);
        // Board::InitZombieWaves 1236-1239: non-adventure first countdown = 1800.
        d.Waves.FirstCountdown = 1800;
        d.FirstCountdownReplay = 1800;
        // CutScene::StartLevelIntro 872-900 for non-adventure/no-Dave displays the current
        // challenge name as the house message (NOT the adventure PLAYERS_HOUSE label).
        if (d.Intro?.HouseLabel is not null)
            d.Intro.HouseLabel.TextKey = "SLOT_MACHINE";
        return d;
    }
}
