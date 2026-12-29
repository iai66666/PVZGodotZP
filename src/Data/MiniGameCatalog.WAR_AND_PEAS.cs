using System;
using System.Collections.Generic;
using System.Linq;

namespace PVZGodotZP.Data;

// v1.0.21 ZomBotany (MiniGames row0 / page index 0, original GAMEMODE_CHALLENGE_WAR_AND_PEAS).
// Merged into MiniGameCatalog.cs by r165-minigame: register
// Playable(0, "WAR_AND_PEAS", WarAndPeasLevelId, "ZomBotany", 0) and
// WarAndPeasLevelId => BuildWarAndPeas(entry, data, canSpawnYetis).
//
// 1051 source evidence (unless noted: work/coffee_ref_repo/src):
//   Board::PickZombieWaves 625-629: 20 waves; 678-691: flag waves multiply points x2.5 but do NOT add
//   ZOMBIE_NORMAL/FLAG for WAR_AND_PEAS/WAR_AND_PEAS_2; 675: aWave/3+1; no mode multiplier;
//   GetIntroducedZombieType 2381 returns INVALID outside Adventure; PutInMissingZombies 750-753 is
//   Adventure-only. Challenge::InitZombieWaves 2435-2448: pool = PEA_HEAD + WALLNUT_HEAD (ZB2 adds
//   JALAPENO/GATLING/SQUASH/TALLNUT heads); 2489-2490 adds YETI when CanSpawnYetis().
//   PickBackground 911/924: day background1. Board::InitLevel 1365-1385: starting sun 50.
//   Board::InitLevel 1620-1625: coin drops allowed in non-adventure. CutScene::StartLevelIntro:
//   scrolling intro (not in IsNonScrollingCutscene 619-633), mower entry 550, ReadySetPlant 1830,
//   no Dave; house label = challenge name (897-900); StartLevel does not reset the first-wave
//   countdown -> Board::InitZombieWaves 1236 = 1800. CutScene::ShowShovel 1307-1323 shows shovel
//   outside first-time Adventure. Board::ChooseSeedsOnCurrentLevel 1639-1655: chooser is shown
//   (no conveyor, not challenge-without-seed-bank).
public static partial class MiniGameCatalog
{
    public const string WarAndPeasLevelId = "MG-WAR_AND_PEAS";

    public static LevelDefinition BuildWarAndPeas(MiniGameMenuEntry entry, GameData data, bool canSpawnYetis = false)
    {
        ArgumentNullException.ThrowIfNull(entry);
        ArgumentNullException.ThrowIfNull(data);
        // 1-8: daytime BACKGROUND_1_DAY, Index>7 so SeedChooserPolicy first-time policy always opens
        // the chooser (same as the original challenge), background1.jpg + grasswalk music.
        return BuildZomBotany(entry, data, "1-8", "WAR_AND_PEAS", 20,
            new List<string> { "ZOMBIE_PEA_HEAD", "ZOMBIE_WALLNUT_HEAD" }, canSpawnYetis, poolStage: false);
    }

    /// <summary>Shared builder for ZomBotany (20 waves, day) and ZomBotany 2 (30 waves, pool).</summary>
    private static LevelDefinition BuildZomBotany(MiniGameMenuEntry entry, GameData data, string baseLevelId,
        string challengeNameKey, int waveCount, List<string> allowed, bool canSpawnYetis, bool poolStage)
    {
        var d = BaseClone(baseLevelId, entry, data);
        // v1.0.21 A13: 1051 ZomBotany is a Community/Challenge GameMode, NOT AdventureMode, so
        // SeedChooserScreen::SeedChooserScreen 180-181 never runs CrazyDavePickSeeds (that branch
        // requires IsAdventureMode() && !IsFirstTimeAdventureMode()). Mark the run as a minigame
        // so LevelRuntime.ChooserAdventureReplay/ChooserIsFirstTimeAdventure stay false and the
        // chooser opens empty. "zom_botany" has no special board-rule class: the runtime's mode
        // switch falls back to AdventureMode (standard banked seed chooser, sun, mowers, sky sun).
        d.IsMinigame = true;
        d.MinigameMode = "zom_botany";
        d.StartingSun = 50;
        d.CoinDropEnabled = true; // Board::CanDropLoot 9232-9235 is true in non-adventure modes.
        // Challenge::InitZombieWaves 2435-2448 + 2489-2490 (Yeti excluded only for Whack/LittleTrouble).
        d.AllowedZombies = new List<string>(allowed);
        if (canSpawnYetis)
            d.AllowedZombies.Add("ZOMBIE_YETI");
        // Board::PickZombieWaves: 20/30 waves, no x1 multiplier, flags every 10th without the
        // ZOMBIE_NORMAL/FLAG injections. 1800-tick first countdown (non-adventure default).
        ApplyZomBotanyPointWaves(d, waveCount);
        d.FirstCountdownReplay = 1800;
        // Normal challenge seed bank: banked seeds, SeedChooserScreen with all unlocked plants.
        // policy=first-time: Index>7 (8 / 21) => chooser is always shown; target = min(capacity,
        // GetSeedsAvailable(), available) exactly like SeedChooserScreen's mNumPackets.
        d.SeedBank = new LevelSeedBankDefinition
        {
            Mode = "chooser",
            Capacity = 10,
            Seeds = new List<string>(),
            Chooser = null,
        };
        d.Chooser = new LevelChooserFlowDefinition
        {
            Policy = "first-time",
            Required = 0,
            Pool = new List<string>(),
            Music = string.Empty,
        };
        // CutScene::ShowShovel 1307-1323: not excluded, non-adventure => shovel shown.
        if (d.Presentation is not null)
        {
            d.Presentation.ShowShovel = true;
            d.Presentation.ShovelAccess = "always";
            d.Presentation.ShowShovelInIntro = false;
            d.Presentation.ShovelTutorial = null;
        }
        // StartLevelIntro: mSodTime=0 (not first-time adventure 1/2/4), mLawnMowerTime=550,
        // mGraveStoneTime=0, mFogTime=0, mBossTime=0, mReadySetPlantTime=1830 from the base JSON.
        d.Lawn = new LevelLawnDefinition { MowerEntryTicks = 550 };
        d.PoolRise = null; // SpawnZombiesFromGraves 4858-4861 returns for both ZomBotany modes.
        // Scrolling intro with the challenge title as house label (CutScene 897-900).
        if (d.Intro is not null)
        {
            if (d.Intro.HouseLabel is not null)
                d.Intro.HouseLabel.TextKey = challengeNameKey;
            if (d.Intro.StreetZombies is { } street)
            {
                street.Type = allowed[0];
                street.Types = new List<string>(allowed);
                street.Count = null;
                // CutScene::PlaceAZombie 131-139: ZomBotany 2 places the forced pool-stage
                // DUCKY_TUBE preview as ZOMBIE_PEA_HEAD wearing the ducky tube.
                if (poolStage)
                    street.DuckyPreviewActorId = "Z_27";
            }
        }
        return d;
    }

    /// <summary>
    /// Board::PickZombieWaves 598-795 for WAR_AND_PEAS / WAR_AND_PEAS_2:
    ///   points = wave / 3 + 1; flag waves (wave % 10 == 9) multiply points by 2.5 (int truncation)
    ///   and do NOT add the Flag zombie or plain normals (683-690). No further multiplier
    ///   (694-713). Intro zombie is INVALID outside Adventure (2381), and PutInMissingZombies is
    ///   Adventure-only (750-753). Only the ranked weighted spend remains.
    /// </summary>
    private static void ApplyZomBotanyPointWaves(LevelDefinition d, int waveCount)
    {
        if (d.Waves?.Points is null)
            throw new InvalidOperationException($"MiniGame {d.Id}: base definition has no points waves");
        var points = d.Waves.Points;
        var flags = Enumerable.Range(0, waveCount).Where(i => i % 10 == 9).ToList();
        var budgets = new List<LevelWaveBudgetDefinition>(waveCount);
        for (var wave = 0; wave < waveCount; wave++)
        {
            var isFlag = flags.Contains(wave);
            var basePoints = wave / 3 + 1;
            // aZombiePoints *= 2.5f -> (int)(points * 2.5f), then no forced ZOMBIE_NORMAL/FLAG.
            var spend = isFlag ? (int)(basePoints * 2.5f) : basePoints;
            budgets.Add(new LevelWaveBudgetDefinition
            {
                Index = wave,
                IsFlag = isFlag,
                BasePoints = basePoints,
                PlainNormals = 0,
                PointsAfterFlag = spend,
                PointMultiplier = 1.0,
                PointsAfterMultiplier = spend,
                IntroZombie = null,
                ForcedZombies = new List<string>(),
                MissingZombies = new List<string>(),
                PointsAfterMissing = spend,
                SpendBudget = spend,
            });
        }
        d.Waves.Count = waveCount;
        d.Waves.FirstCountdown = 1800;
        d.Waves.StartIndex = 0;
        if (d.Waves.Script is not null)
            d.Waves.Script.Clear();
        points.BasePoints = 1;
        points.PointsEveryWaves = 3;
        points.PointsStep = 1;
        points.FlagWaves = flags;
        points.FlagWaveEvery = 10;
        points.FlagPointMultiplier = 2.5;
        points.FlagPlainZombieCap = 8;
        points.FlagPlainZombie = "ZOMBIE";
        points.FlagZombie = "FLAG_ZOMBIE";
        points.FinalWaveAddAllAllowed = false;
        points.PointMultiplier = 1.0;
        points.ZombiePool = "allowedZombies";
        points.Countdown = new LevelCountdownDefinition
        {
            Normal = 2500,
            RandomRange = 600,
            AfterFlag = 4500,
        };
        points.Budgets = budgets;
        points.Introduction = new LevelIntroductionDefinition { Zombie = string.Empty, AddAtHalf = false, AddAtFinal = false };
    }
}
