using System;
using System.Collections.Generic;

namespace PVZGodotZP.Data;

// v1.0.21 Invisi-ghoul (MiniGames row5 / page index 5, original GAMEMODE_CHALLENGE_INVISIGHOUL).
// Merged into MiniGameCatalog.cs by r165-minigame: register
// Playable(5, "INVISIGHOUL", InvisiGhoulLevelId, "Invisi-ghoul", 8) and
// InvisiGhoulLevelId => BuildInvisiGhoul(entry, data, canSpawnYetis).
public static partial class MiniGameCatalog
{
    public const string InvisiGhoulLevelId = "MG-INVISIGHOUL";

    // 1051 source evidence (r165-survival/orig1051):
    //   Board.cpp 607-608 20 waves; 972-980 background BACKGROUND_4_FOG; 701-704 x2 points;
    //   8917 StageHasFog false; 2630-2633 rows>3 excludes row 5; 8785-8787 conveyor bank;
    //   Challenge.cpp 377-382 AddSeed PEASHOOTER+ICESHROOM, counter=1000; 450-455 StartLevel
    //   countdown 200 + conveyor counter 200; 1636-1649 conveyor x2; 1839-1854 seed pool;
    //   2680-2688 zombie pool (+Yeti 2743-2744 when CanSpawnYetis);
    //   Zombie.cpp 6217-6227/9314 invisible body+shadow for battle zombies, previews visible.
    public static LevelDefinition BuildInvisiGhoul(MiniGameMenuEntry entry, GameData data, bool canSpawnYetis = false)
    {
        ArgumentNullException.ThrowIfNull(entry);
        ArgumentNullException.ThrowIfNull(data);
        // Base 4-1 supplies BACKGROUND_4_FOG (pool rows 2/3, night lighting), the 8380-tick
        // no-Dave scrolling intro, lawn mowers and ReadySetPlant. Every MiniGame diff is below.
        var d = BaseClone("4-1", entry, data);
        d.IsMinigame = true;
        d.MinigameMode = "invisi_ghoul";
        d.StartingSun = 50;
        // Board::CanDropLoot 9232-9235: non-adventure boards allow money coin loot.
        d.CoinDropEnabled = true;
        // Board::StageHasFog 8917: Invisi-ghoul uses BACKGROUND_4_FOG but suppresses the fog.
        d.Fog = null;
        // Music::StartGameMusic 699-706: StageHasFog false, StageIsNight true -> NIGHT_MOONGRAINS.
        d.Music = new LevelMusicDefinition { Track = "nightmusic", LoopOffsetSeconds = 0 };
        if (d.SeedBank is not null)
        {
            d.SeedBank.Mode = "conveyor";
            d.SeedBank.Seeds.Clear();
            d.SeedBank.Chooser = null;
            d.SeedBank.Capacity = 10;
        }
        // Challenge::InitZombieWaves 2680-2688; Yeti appended by 2743-2744 when CanSpawnYetis().
        d.AllowedZombies = new List<string>
        {
            "ZOMBIE", "CONEHEAD_ZOMBIE", "BUCKETHEAD_ZOMBIE",
            "DOLPHIN_RIDER_ZOMBIE", "ZOMBONI", "JACK_IN_THE_BOX_ZOMBIE",
        };
        if (canSpawnYetis)
            d.AllowedZombies.Add("ZOMBIE_YETI");
        // Board::PickZombieWaves: 20 waves, wave/3+1 points, flags at 9/19, flag plain
        // normals min(points,8)+FLAG, x2.0 multiplier, no Adventure PutInMissingZombies.
        ApplyMiniPointWaves(d, data, 20, 2.0);
        // Challenge::StartLevel 450-455: wave countdown 200 and conveyor counter 200.
        d.FirstCountdownReplay = 200;
        if (d.Waves is not null)
            d.Waves.FirstCountdown = 200;
        // Challenge::InitLevel 377-382 + UpdateConveyorBelt 1640-1642/1839-1854:
        // initial bank PEASHOOTER + ICESHROOM, conveyor speed x2, pool weights + LILY_PAD ramp.
        d.SeedBank = new LevelSeedBankDefinition { Mode = "conveyor", Capacity = 10 };
        d.ConveyorMode = "weighted_pool";
        d.Conveyor = BuildMiniConveyor(speedMultiplier: 2.0,
            initialCards: new[] { "PEASHOOTER", "ICE_SHROOM" },
            pool: new (string CardId, int Weight)[]
            {
                ("PEASHOOTER", 25), ("WALL_NUT", 15), ("KERNEL_PULT", 5),
                ("SQUASH", 15), ("LILY_PAD", 30), ("ICE_SHROOM", 10),
            });
        // Board::SpawnZombiesFromPool (non-adventure mLevel=0 → aCount 3).
        d.PoolRise = new LevelPoolRiseDefinition { Count = 3 };
        // CutScene::ShowShovel 1307-1323: Invisi-ghoul is not excluded; non-adventure shows it.
        if (d.Presentation is not null)
        {
            d.Presentation.ShowShovel = true;
            d.Presentation.ShovelAccess = "always";
            d.Presentation.ShowShovelInIntro = false;
            d.Presentation.ShovelTutorial = null;
        }
        // Non-Dave scrolling minigame: challenge title as house message (CutScene 881-910).
        if (d.Intro is not null)
        {
            if (d.Intro.HouseLabel is not null)
                d.Intro.HouseLabel.TextKey = "INVISIGHOUL";
            d.Intro.DurationTicks = 8380;
            if (d.Intro.Music is not null)
                d.Intro.Music.FadeOutStartTick = 6550;
            if (d.Intro.StreetZombies is not null)
                d.Intro.StreetZombies.Types = new List<string>
                    { "Z_01", "Z_02", "Z_03", "Z_15", "Z_13", "Z_16" };
        }
        d.Chooser = null;
        d.Dave = null;
        d.Tutorial = null;
        // Board.cpp 2630-2633 row-5 early-wave exclusion + Zombie.cpp 6217 invisibility.
        d.InvisiGhoul = new LevelInvisiGhoulDefinition
        {
            Enabled = true,
            BottomRowExcludedThroughWave = 3,
            HideBattleBodies = true,
        };
        return d;
    }
}
