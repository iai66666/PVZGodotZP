using System;
using System.Collections.Generic;

namespace PVZGodotZP.Data;

// v1.0.21 Beghouled / Beghouled Twist (MiniGames page indexes 4 and 8; original
// GAMEMODE_CHALLENGE_BEGHOULED / GAMEMODE_CHALLENGE_BEGHOULED_TWIST, Challenge.cpp 411-889).
// Merged into MiniGameCatalog.cs by r165-minigame: register Playable(4, "BEGHOULED",
// BeghouledLevelId, "Beghouled", 1) and Playable(8, "BEGHOULED_TWIST", BeghouledTwistLevelId,
// "Beghouled Twist", 20), and add the two ResolveDefinition switch cases.
public static partial class MiniGameCatalog
{
    public const string BeghouledLevelId = "MG-BEGHOULED";
    public const string BeghouledTwistLevelId = "MG-BEGHOULED_TWIST";

    public static LevelDefinition BuildBeghouled(MiniGameMenuEntry entry, GameData data, bool canSpawnYetis = false) =>
        BuildBeghouledCore(entry, data, twist: false);

    public static LevelDefinition BuildBeghouledTwist(MiniGameMenuEntry entry, GameData data, bool canSpawnYetis = false) =>
        BuildBeghouledCore(entry, data, twist: true);

    private static LevelDefinition BuildBeghouledCore(MiniGameMenuEntry entry, GameData data, bool twist)
    {
        ArgumentNullException.ThrowIfNull(entry);
        ArgumentNullException.ThrowIfNull(data);
        // v1.0.28 M21: 1051 Board::PickBackground 928-957 puts GAMEMODE_CHALLENGE_BEGHOULED and
        // BEGHOULED_TWIST in the BACKGROUND_2_NIGHT case (the old builder comment claimed 1-day).
        // CN_V2 reference mg_beghouled_a.png is the night street preview; 2-1 supplies the 5-row
        // night board (no sky sun, StageIsNight -> UpdateSunSpawning 5313-5328 returns), the night
        // scrolling intro, mower entry, READY SET PLANT and the Moongrains battle tune. All
        // minigame-specific fields are still replaced below.
        var d = BaseClone("2-1", entry, data);
        d.IsMinigame = true;
        d.MinigameMode = "beghouled";
        d.ConveyorMode = string.Empty;
        d.Conveyor = null;
        d.WallnutBowling = null;
        d.WhackAZombie = null;
        d.LittleTrouble = null;
        d.ScaryPotter = null;
        d.Survival = null;
        d.BungeeBlitz = null;
        d.Fog = null;
        d.StormyNight = null;
        d.Graves = null;
        d.PoolRise = null;
        d.CoinDropRule = null;
        d.Boss = null;
        // Board::InitLevel 1365-1369: both Beghouled modes start with mSunMoney = 0.
        d.StartingSun = 0;
        // Night levels have no sky sun in 1051 (UpdateSunSpawning 5313 returns on StageIsNight).
        d.SkySunEnabled = false;
        // Board::CanDropLoot 9232-9235 is true outside first-time adventure.
        d.CoinDropEnabled = true;
        // Challenge::InitZombieWaves 2397-2405.
        d.AllowedZombies = new List<string>
        {
            "ZOMBIE", "CONEHEAD_ZOMBIE", "BUCKETHEAD_ZOMBIE",
            "SCREEN_DOOR_ZOMBIE", "FOOTBALL_ZOMBIE", "NEWSPAPER_ZOMBIE",
        };
        // CutScene::IsNonScrollingCutscene 619-633 does NOT list Beghouled: the original plays the
        // standard 6000-tick day cutscene (pan right 1500..3500, pan left 4500..6000, bank slide
        // 4000..4250, bank right 4750..6000), then 550 ticks mower entry and 1830 ticks READY SET
        // PLANT = 8380 before Battle. 1-10's intro/lawn/readySetPlant already carry those exact
        // values; BaseClone removed Dave. The intro caption is the localized challenge name
        // (CutScene::StartLevelIntro 897-900), and the street preview uses the six allowed zombies
        // with the original aPreviewCapacity=10 (CutScene::PlaceStreetZombies 560-590).
        if (d.Intro?.HouseLabel is not null)
            d.Intro.HouseLabel.TextKey = entry.NameKey;
        if (d.Intro?.StreetZombies is { } street)
        {
            var previewActors = new List<string>();
            foreach (var zombieId in d.AllowedZombies)
            {
                var actorId = data.GetZombie(zombieId).ActorId;
                if (!string.IsNullOrWhiteSpace(actorId)) previewActors.Add(actorId);
            }
            if (previewActors.Count > 0)
            {
                street.Type = previewActors[0];
                street.Types = previewActors;
            }
            street.Capacity = 10;
        }
        // v1.0.28 M21: 1051 Music::StartGameMusic 703-706: StageIsNight (BACKGROUND_2_NIGHT) ->
        // MUSIC_TUNE_NIGHT_MOONGRAINS (the old mainmusic/grasswalk was the day tune).
        d.Music = new LevelMusicDefinition { Track = "nightmusic", LoopOffsetSeconds = 0.0, VolumeDb = d.Music?.VolumeDb ?? -6.0 };
        // Board::PickZombieWaves non-adventure else: 40 waves, aWave/3+1 points, flags 9/19/29/39,
        // multiplier 1.0, no final PutInMissingZombies. ZOMBIE_COUNTDOWN_FIRST_WAVE = 1800
        // (Board.cpp 77 / 1236), later waves 2500 + Rand(600), after flag 4500 (Board.cpp 5393-5403).
        ApplyMiniPointWaves(d, data, 40, 1.0);
        if (d.Waves is not null)
        {
            d.Waves.FirstCountdown = 1800;
            if (d.Waves.Points is not null)
            {
                d.Waves.Points.Countdown.Normal = 2500;
                d.Waves.Points.Countdown.RandomRange = 600;
                d.Waves.Points.Countdown.AfterFlag = 4500;
            }
            d.Waves.HealthAdvance.MinFraction = 0.5f;
            d.Waves.HealthAdvance.MaxFraction = 0.65f;
            d.Waves.HealthAdvance.FloorCountdown = 200;
            d.Waves.HealthAdvance.MinElapsedTicks = 400;
        }
        d.FirstCountdownReplay = 1800;
        // Board::InitLevel starts with mNumPackets = 0. Challenge::BeghouledScore 621-636 adds the
        // four fixed packets after the FIRST match (+ Crater when a crater exists); the runtime
        // builds those cards dynamically. Nothing is selectable or in the bank at battle start.
        d.SeedBank = new LevelSeedBankDefinition { Mode = "locked", Capacity = 5, Seeds = new List<string>() };
        d.Chooser = null;
        d.Dave = null;
        d.Tutorial = null;
        d.Completion = null;
        if (d.Presentation is not null)
        {
            d.Presentation.SodRows = new List<LevelSodRowDefinition>();
            d.Presentation.ShowShovel = false; // CutScene::ShowShovel excludes Beghouled.
            d.Presentation.ShowShovelInIntro = false;
            d.Presentation.ShovelTutorial = null;
            d.Presentation.SeedBankSlots = 5;
            d.Presentation.FlagMeter = "always";
            d.Presentation.WaveStartedSound = true;
        }
        if (d.Ui is not null)
        {
            d.Ui.Label = entry.DisplayName;
            d.Ui.LabelArt = string.Empty;
            d.Ui.LabelArtMeter = string.Empty;
        }
        return d;
    }
}
