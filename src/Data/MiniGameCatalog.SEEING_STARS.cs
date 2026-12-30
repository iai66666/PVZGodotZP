using System;
using System.Collections.Generic;

namespace PVZGodotZP.Data;

// v1.0.21 Seeing Stars (MiniGames row6 / page index 6, original
// GAMEMODE_CHALLENGE_SEEING_STARS). Merged into MiniGameCatalog.cs by r165-minigame:
// register Playable(6, "SEEING_STARS", SeeingStarsLevelId, "Seeing Stars", 5)
// and "MG-SEEING_STARS" => BuildSeeingStars(entry, data, canSpawnYetis).
public static partial class MiniGameCatalog
{
    public const string SeeingStarsLevelId = "MG-SEEING_STARS";

    // 1051 source evidence: Challenge.cpp 259-262 StartLevel advice, 1990-2002 GetArtChallengeSeed,
    // 2039-2060 CheckForCompleteArtChallenge, 2062-2085 DrawArtChallenge, 2184-2196 PlantAdded,
    // 2227-2241 CanPlantAt, EN1051 Challenge.cpp 279-286 gArtChallengeStarFruit (13 Starfruits;
    // M05 fixed from the Portable header copy's 14), LawnApp.cpp
    // 2032-2053 IsArtChallenge/IsContinuousChallenge, Board.cpp 914 day background, 598-795
    // non-adventure 40 waves, SeedChooserScreen.cpp 192-202 forced slot-0 Starfruit.
    public static LevelDefinition BuildSeeingStars(MiniGameMenuEntry entry, GameData data, bool canSpawnYetis = false)
    {
        ArgumentNullException.ThrowIfNull(entry);
        ArgumentNullException.ThrowIfNull(data);
        // Base 1-1 contributes BACKGROUND_1_DAY terrain, sky-sun/day defaults, ready-set-plant and
        // day music; the definition below overrides every MiniGame-specific field.
        var d = BaseClone("1-1", entry, data);
        d.IsMinigame = true;
        d.MinigameMode = "seeing_stars";
        // Base 1-1 carries terrain.playableRows=[2] (its unsodded first-run lawn). Seeing Stars
        // is a normal challenge day lawn: every 5 rows is plantable/spawnable (the art outline
        // itself spans rows 0..4).
        d.Terrain.PlayableRows = new List<int> { 0, 1, 2, 3, 4 };
        // Board::InitLevel 1365-1385: non-adventure default starting sun 50.
        d.StartingSun = 50;
        // ChooseSeedsOnCurrentLevel 1637-1652 is true (not without-seed-bank, not conveyor, not
        // first-time adventure); the chooser always opens. Required starts at 6 like mNumPackets =
        // min(6+purchases, GetSeedsAvailable); SeedChooserPolicy overrides Required live using
        // effective capacity and forces STARFRUIT into the pool.
        if (d.SeedBank is not null)
        {
            d.SeedBank.Mode = "chooser";
            d.SeedBank.Seeds.Clear();
            d.SeedBank.Capacity = 10;
            d.SeedBank.Chooser = new LevelChooserDefinition { Required = 6, Pool = new List<string>() };
        }
        // Board::CanDropLoot 9232-9235: non-adventure allows random money coin loot.
        d.CoinDropEnabled = true;
        // Challenge::InitZombieWaves falls through to the default else 2482-2487: NORMAL/CONE/PAIL,
        // plus YETI from 2489-2490 when CanSpawnYetis().
        var defaultPool = new List<string>
        {
            "ZOMBIE", "CONEHEAD_ZOMBIE", "BUCKETHEAD_ZOMBIE",
        };
        d.AllowedZombies = new List<string>(defaultPool);
        if (canSpawnYetis)
            d.AllowedZombies.Add("ZOMBIE_YETI");
        // Board::PickZombieWaves: 40 waves, aWave/3+1 points, flags at 9/19/29/39, x1.0 multiplier,
        // no final PutInMissingZombies. IsContinuousChallenge recycles the final wave; only the
        // 13-Starfruit art pattern drops the award (never wave exhaustion).
        ApplyMiniPointWaves(d, data, 40, 1.0);
        d.FirstCountdownReplay = 1800;
        if (d.Waves is not null)
            d.Waves.FirstCountdown = 1800;
        // CutScene::ShowShovel 1307-1323: Seeing Stars is not excluded; non-adventure shows it.
        if (d.Presentation is not null)
        {
            d.Presentation.ShowShovel = true;
            d.Presentation.ShovelAccess = "always";
            d.Presentation.ShowShovelInIntro = false;
            d.Presentation.ShovelTutorial = null;
        }
        // CutScene::StartLevelIntro 663-899: Seeing Stars is not in IsNonScrollingCutscene
        // 619-633, so the no-Dave scrolling intro plays before the chooser. The first-time 1-1
        // sod roll does not apply (mSodTime=0): keep the full lawn grown with only the 550-tick
        // mower entry, then the 1830-tick Ready Set Plant from base 1-1. House label is the
        // challenge name (897-900).
        d.Lawn = new LevelLawnDefinition { MowerEntryTicks = 550 };
        if (d.Intro is not null)
        {
            if (d.Intro.HouseLabel is not null)
                d.Intro.HouseLabel.TextKey = "SEEING_STARS";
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
