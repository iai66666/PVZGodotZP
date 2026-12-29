using System;
using System.Collections.Generic;

namespace PVZGodotZP.Data;

// v1.0.21 Portal Combat (MiniGames row10 / page index 10, original
// GAMEMODE_CHALLENGE_PORTAL_COMBAT). Merged into MiniGameCatalog.cs by r165-minigame:
// register Playable(10, "PORTAL_COMBAT", PortalCombatLevelId, "Portal Combat", 15) and
// PortalCombatLevelId => BuildPortalCombat(entry, data, canSpawnYetis).
public static partial class MiniGameCatalog
{
    public const string PortalCombatLevelId = "MG-PORTAL_COMBAT";

    // 1051 source evidence (r165-survival/orig1051):
    //   Board.cpp 606-608 20 waves; 700-704 x2 points; 933-956 BACKGROUND_2_NIGHT;
    //   8871 StageHasGraveStones false (mode check); 8785-8787 conveyor bank;
    //   Challenge.cpp 507-510 StartLevel → PortalStart(); 1636-1639 conveyor x1.5;
    //   1807-1822 seed pool; 2594-2600 zombie pool (+Yeti 2743-2744 when CanSpawnYetis);
    //   2625-2628 row weights; 3143-3507 PortalStart/UpdatePortal/UpdatePortalCombat/
    //   MoveAPortal/portal targeting.
    public static LevelDefinition BuildPortalCombat(MiniGameMenuEntry entry, GameData data, bool canSpawnYetis = false)
    {
        ArgumentNullException.ThrowIfNull(entry);
        ArgumentNullException.ThrowIfNull(data);
        // Base 2-6 supplies BACKGROUND_2_NIGHT (5 rows, night lighting, no pool), the
        // cave/street preview scaffold and the no-Dave intro camera keyframes.
        var d = BaseClone("2-6", entry, data);
        d.IsMinigame = true;
        d.MinigameMode = "portal_combat";
        d.StartingSun = 50;
        d.CoinDropEnabled = true;
        // Board::StageHasGraveStones 8871: Portal Combat never places gravestones.
        d.Graves = null;
        // Music::StartGameMusic 699-706: no fog, StageIsNight true -> NIGHT_MOONGRAINS.
        d.Music = new LevelMusicDefinition { Track = "nightmusic", LoopOffsetSeconds = 0 };
        // Challenge::InitZombieWaves 2594-2600; Yeti appended by 2743-2744 when CanSpawnYetis().
        d.AllowedZombies = new List<string>
        {
            "ZOMBIE", "BUCKETHEAD_ZOMBIE", "FOOTBALL_ZOMBIE", "BALLOON_ZOMBIE",
        };
        if (canSpawnYetis)
            d.AllowedZombies.Add("ZOMBIE_YETI");
        ApplyMiniPointWaves(d, data, 20, 2.0);
        // Challenge::PortalStart 3176-3178: wave countdown 200 and conveyor counter 200.
        d.FirstCountdownReplay = 200;
        if (d.Waves is not null)
            d.Waves.FirstCountdown = 200;
        // Challenge::UpdateConveyorBelt 1636-1639/1807-1822.
        d.SeedBank = new LevelSeedBankDefinition { Mode = "conveyor", Capacity = 10 };
        d.ConveyorMode = "weighted_pool";
        d.Conveyor = BuildMiniConveyor(speedMultiplier: 1.5,
            initialCards: Array.Empty<string>(),
            pool: new (string CardId, int Weight)[]
            {
                ("PEASHOOTER", 25), ("REPEATER", 20), ("TORCHWOOD", 10),
                ("CACTUS", 15), ("WALL_NUT", 15), ("CHERRY_BOMB", 15),
            });
        if (d.Presentation is not null)
        {
            d.Presentation.ShowShovel = true;
            d.Presentation.ShovelAccess = "always";
            d.Presentation.ShowShovelInIntro = false;
            d.Presentation.ShovelTutorial = null;
        }
        if (d.Intro is not null)
        {
            // No Dave in standalone challenges: full standard 8380-tick intro.
            if (d.Intro.HouseLabel is not null)
                d.Intro.HouseLabel.TextKey = "PORTAL_COMBAT";
            d.Intro.DurationTicks = 8380;
            if (d.Intro.Music is not null)
                d.Intro.Music.FadeOutStartTick = 6550;
            if (d.Intro.StreetZombies is not null)
            {
                d.Intro.StreetZombies.Types = new List<string>
                    { "Z_01", "Z_03", "Z_08", "Z_17" };
                d.Intro.StreetZombies.Capacity = 10;
            }
        }
        d.Chooser = null;
        d.Dave = null;
        d.Tutorial = null;
        // Challenge::PortalStart 3143-3179: 2 square portals + 2 circle portals.
        d.PortalCombat = new LevelPortalCombatDefinition
        {
            Enabled = true,
            StartCounterTicks = 9000,
            RelocateEveryTicks = 6000,
            RelocateWarningTicks = 500,
            Portals = new List<LevelPortalSpawnDefinition>
            {
                new() { Kind = "square", Column = 2, Row = 0 },
                new() { Kind = "square", Column = 9, Row = 1 },
                new() { Kind = "circle", Column = 9, Row = 3 },
                new() { Kind = "circle", Column = 2, Row = 4 },
            },
        };
        return d;
    }

    /// <summary>Shared 1051 Challenge::UpdateConveyorBelt conveyor block: 10 slots, intervals
    /// 400/425/500/1000 selected by on-belt count, crowd weights (>=3→5, >=4→1), last-card
    /// half weight, LILY_PAD 0..18 linear ramp to weight 1 (Challenge.cpp 1857-1916).</summary>
    private static LevelConveyorDefinition BuildMiniConveyor(double speedMultiplier,
        IReadOnlyList<string> initialCards, IReadOnlyList<(string CardId, int Weight)> pool)
    {
        var conveyor = new LevelConveyorDefinition
        {
            Enabled = true,
            Free = true,
            SlotCapacity = 10,
            InitialCards = new List<string>(initialCards),
            StartCountdownTicks = 200,
            SpeedMultiplier = speedMultiplier,
            SpawnIntervalTicks = new LevelConveyorSpawnIntervalsDefinition
            {
                ByOnBeltCount = new List<LevelConveyorIntervalRuleDefinition>
                {
                    new() { Max = 4, Ticks = 400 },
                    new() { Max = 6, Ticks = 425 },
                    new() { Max = 8, Ticks = 500 },
                    new() { Max = 10, Ticks = 1000 },
                },
            },
            CrowdWeightRule = new LevelConveyorCrowdRuleDefinition { MinCountFor5 = 3, MinCountFor1 = 4 },
            LastCardHalfWeight = true,
            EntryOffsetX = 515,
            SpacingPx = 51,
            SlideTicksPerPixel = 4,
        };
        foreach (var item in pool)
        {
            var entry = new LevelConveyorPoolEntryDefinition { CardId = item.CardId, Weight = item.Weight };
            if (string.Equals(item.CardId, "LILY_PAD", StringComparison.OrdinalIgnoreCase))
                entry.CountWeightRamp = new LevelConveyorCountWeightRampDefinition
                { MinCount = 0, MaxCount = 18, EndWeight = 1 };
            conveyor.Pool.Add(entry);
        }
        return conveyor;
    }
}
