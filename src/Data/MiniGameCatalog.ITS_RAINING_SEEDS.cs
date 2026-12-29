using System;
using System.Collections.Generic;

namespace PVZGodotZP.Data;

// v1.0.21 It's Raining Seeds (MiniGames row3 / page index 3, original
// GAMEMODE_CHALLENGE_RAINING_SEEDS). Merged into MiniGameCatalog.cs by r165-minigame:
// register Playable(3, "ITS_RAINING_SEEDS", RainingSeedsLevelId, "It's Raining Seeds", 3)
// and "MG-ITS_RAINING_SEEDS" => BuildRainingSeeds(entry, data, canSpawnYetis).
public static partial class MiniGameCatalog
{
    public const string RainingSeedsLevelId = "MG-ITS_RAINING_SEEDS";

    // 1051 source evidence (work/coffee_ref_repo/src unless noted):
    //   Board.cpp 974-978 background 4 fog; 8625-8638 not conveyor; 8640-8653 no seed bank;
    //   LawnApp.cpp 2164-2175 IsChallengeWithoutSeedBank; 2032-2042 + Challenge.cpp 2777-2784
    //   Rain weather; Board.cpp 5203-5220 no sky sun; Challenge.cpp 119-123 InitLevel counter+rain;
    //   1683-1710 UpdateRainingSeeds; 2363-2373 8-type zombie pool; Board.cpp 598-795 40 waves.
    public static LevelDefinition BuildRainingSeeds(MiniGameMenuEntry entry, GameData data, bool canSpawnYetis = false)
    {
        ArgumentNullException.ThrowIfNull(entry);
        ArgumentNullException.ThrowIfNull(data);
        // Base 4-1 is the same BACKGROUND_4_FOG stage (6 rows incl. pool rows 2/3, fog overlay,
        // fog music, day-lawn light); we override every MiniGame difference below.
        var d = BaseClone("4-1", entry, data);
        d.IsMinigame = true;
        d.MinigameMode = "raining_seeds";
        // Board::InitLevel 1365-1385: non-adventure default starting sun 50, though the bank is hidden.
        d.StartingSun = 50;
        // LawnApp::IsChallengeWithoutSeedBank 2164-2175 + Board::GetNumSeedsInBank 8650-8653:
        // zero seed packets, no chooser; seeds only arrive as COIN_USABLE_SEED_PACKET.
        if (d.SeedBank is not null)
        {
            d.SeedBank.Mode = "locked";
            d.SeedBank.Seeds.Clear();
            d.SeedBank.Chooser = null;
            d.SeedBank.Capacity = 10;
        }
        // Board::UpdateSunSpawning 5203-5220 returns for RAINING_SEEDS: no sky sun rolls or drops.
        d.SkySunEnabled = false;
        d.RollInitialSkySun = false;
        // Board::CanDropLoot 9232-9235: non-adventure boards can drop money loot (loot coins are
        // unrelated to the disabled sky-sun path).
        d.CoinDropEnabled = true;
        // Challenge::InitZombieWaves 2363-2373; Yeti appended by 2489-2490 when CanSpawnYetis().
        var defaultPool = new List<string>
        {
            "ZOMBIE", "CONEHEAD_ZOMBIE", "BUCKETHEAD_ZOMBIE", "SCREEN_DOOR_ZOMBIE",
            "FOOTBALL_ZOMBIE", "NEWSPAPER_ZOMBIE", "JACK_IN_THE_BOX_ZOMBIE", "BUNGEE_ZOMBIE",
        };
        d.AllowedZombies = new List<string>(defaultPool);
        if (canSpawnYetis)
            d.AllowedZombies.Add("ZOMBIE_YETI");
        // Board::PickZombieWaves 598-795: 40 waves, aWave/3+1 points, flags at 9/19/29/39,
        // flag plain normals min(points,8)+FLAG, x1.0 mode multiplier, no final PutInMissingZombies.
        ApplyMiniPointWaves(d, data, 40, 1.0);
        // Board.cpp 77/1236: non-adventure first wave mZombieCountDown=1800 (StartLevel does not
        // override it for Raining Seeds).
        d.FirstCountdownReplay = 1800;
        if (d.Waves is not null)
            d.Waves.FirstCountdown = 1800;
        // CutScene::ShowShovel 1307-1323: Raining Seeds is not excluded and non-adventure shows it.
        if (d.Presentation is not null)
        {
            d.Presentation.ShowShovel = true;
            d.Presentation.ShovelAccess = "always";
            d.Presentation.ShowShovelInIntro = false;
            d.Presentation.ShovelTutorial = null;
        }
        // CutScene::StartLevelIntro 663-899: Raining Seeds is not in IsNonScrollingCutscene
        // 619-633, so the scrolling no-Dave intro still plays. mSodTime=0, mLawnMowerTime=550,
        // mGraveStoneTime=0, mFogTime computed from fog, mReadySetPlantTime=1830 (base 4-1);
        // house label is the challenge name (897-900). No seed chooser (no packets in the bank).
        d.Lawn = new LevelLawnDefinition { MowerEntryTicks = 550 };
        if (d.Intro is not null)
        {
            if (d.Intro.HouseLabel is not null)
                d.Intro.HouseLabel.TextKey = "ITS_RAINING_SEEDS";
            if (d.Intro.StreetZombies is { } street)
            {
                street.Type = defaultPool[0];
                street.Types = new List<string>(defaultPool);
                street.Count = null;
            }
        }
        d.Chooser = null;
        d.Dave = null;
        d.Tutorial = null;
        return d;
    }
}
