using System;
using System.Collections.Generic;

namespace PVZGodotZP.Data;

// v1.0.21 Last Stand (MiniGames row15, original GAMEMODE_CHALLENGE_LAST_STAND) definition builder.
// This file is merged into MiniGameCatalog.cs by r165-minigame: make MiniGameCatalog partial,
// register entry row15 as Playable(15, "LAST_STAND", LastStandLevelId, "Last Stand", 21), and add
// "MG-LAST_STAND" => BuildLastStand(entry, data) in ResolveDefinition. No other catalog edits.
public static partial class MiniGameCatalog
{
    public const string LastStandLevelId = "MG-LAST_STAND";

    /// <summary>
    /// Build the 1051 Last Stand challenge variant. Base: adventure 3-1 (day pool, 6 rows, normal
    /// scrolling intro + chooser). 1051 differences: starting sun 5000, no sky sun, no mowers,
    /// no Ready Set Plant banner (mReadySetPlantTime=0) but the normal 6000+550 mower-time intro,
    /// challenge-name house label, fixed 10-type pool, 10 waves per stage, 5 stages, LastStand block.
    /// </summary>
    public static LevelDefinition BuildLastStand(MiniGameMenuEntry entry, GameData data)
    {
        ArgumentNullException.ThrowIfNull(entry);
        ArgumentNullException.ThrowIfNull(data);
        var d = BaseClone("3-1", entry, data);
        d.IsMinigame = true;
        d.MinigameMode = "last_stand";

        var rules = new LevelLastStandDefinition { Enabled = true };
        // Board::InitLevel 1388-1391: mSunMoney = 5000.
        d.StartingSun = rules.StartingSun;
        // Board::UpdateSunSpawning 5311-5328: LAST_STAND never spawns sky suns (but Board::Initialize
        // still rolls the initial mSunCountDown; RollInitialSkySun stays at its data default).
        d.SkySunEnabled = false;
        // Challenge::InitZombieWaves 2660-2671: fixed 10-type pool for every stage.
        d.AllowedZombies = new List<string>(rules.AllowedZombies);
        // Board::SpawnZombiesFromPool 4826-4885 (1051): LAST_STAND is a challenge, so
        // Board::InitLevel leaves mLevel=0; the pool-count switch therefore takes the else
        // branch aCount=3. Base 3-1 carries the adventure count (2) in its poolRise data;
        // override it explicitly instead of inheriting the adventure value.
        d.PoolRise = new LevelPoolRiseDefinition { Count = 3 };

        // Board::PickZombieWaves 598-599,651-653,669-681: LAST_STAND uses 10 waves per stage,
        // special points (stage*10+wave+10)*2/5+1 and flag-wave plain normals/flag yet no flag
        // countdown rule. Fill the point-budget carrier so LevelInterpreter validates; runtime
        // replaces _waveZombiePlan with LastStandWaveComposer's source-exact per-stage tables.
        ApplyMiniPointWaves(d, data, rules.WavesPerStage, 1.0);
        if (d.Waves is not null)
        {
            d.Waves.FirstCountdown = rules.InitialCountdownTicks;
            if (d.Waves.Points is not null)
            {
                d.Waves.Points.FinalWaveAddAllAllowed = false;
                d.Waves.Points.Introduction = new LevelIntroductionDefinition
                {
                    Zombie = string.Empty, AddAtHalf = false, AddAtFinal = false,
                };
            }
        }
        d.FirstCountdownReplay = rules.InitialCountdownTicks;

        // CutScene::StartLevelIntro 717-727: LAST_STAND mReadySetPlantTime=0.
        if (d.ReadySetPlant is not null)
        {
            d.ReadySetPlant.Enabled = false;
            d.ReadySetPlant.DurationTicks = 0;
        }
        // Intro: mLawnMowerTime stays 550 even though there are no mowers (no mower entry actors
        // exist because InitializeMowers returns early for LAST_STAND). Standard scrolling intro.
        if (d.Lawn is not null) d.Lawn.MowerEntryTicks = 550;
        // CutScene::Update 880-900: non-adventure scrolling cutscene house sign = challenge name.
        if (d.Intro?.HouseLabel is not null)
            d.Intro.HouseLabel.TextKey = "LAST_STAND";
        // CutScene::ShowShovel: LAST_STAND is NOT in the exclusion list -> shovel is shown.
        if (d.Presentation is not null)
        {
            d.Presentation.ShowShovel = true;
            d.Presentation.ShovelAccess = "always";
        }
        // Seed chooser: original SeedNotAllowedToPick 319-323 bans the 5 sun producers from
        // being PICKED; they remain in the grid (grayed 115, unclickable, tooltip
        // NOT_ALLOWED_ON_THIS_LEVEL). SeedChooserPolicy keeps them in the live pool and the
        // scene marks them NotAllowed (v1.1.0 M33).
        if (d.SeedBank is not null)
        {
            d.SeedBank.Mode = "chooser";
            d.SeedBank.Capacity = Math.Clamp(d.SeedBank.Capacity, 1, 10);
            d.SeedBank.Chooser = new LevelChooserDefinition { Required = 0, Pool = new List<string>() };
        }
        d.Chooser = null;

        d.LastStand = rules;
        return d;
    }
}
