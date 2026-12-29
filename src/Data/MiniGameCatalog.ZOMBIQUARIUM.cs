using System;
using System.Collections.Generic;

namespace PVZGodotZP.Data;

// v1.0.21 Zombiquarium (MiniGames page index 7, row 1 col 2). Original 1051:
// GameMode::GAMEMODE_CHALLENGE_ZOMBIQUARIUM. The playable board is the dedicated
// ZombiquariumScene (src/Level/ZombiquariumScene.cs, routed by ZombiquariumRoute);
// this catalog partial only registers the id, supplies the metadata definition used by
// MiniGameCatalog.ResolveDefinition / LevelProjection, and keeps the menu/tally contract.
// r165-minigame merge: add Playable(7, "ZOMBIQUARIUM", ZombiquariumLevelId, "Zombiquarium", 7)
// and the ResolveDefinition case `ZombiquariumLevelId => BuildZombiquarium(entry, data, canSpawnYetis)`.
public static partial class MiniGameCatalog
{
    public const string ZombiquariumLevelId = "MG-ZOMBIQUARIUM";

    public static bool IsZombiquariumId(string? levelId) =>
        string.Equals(levelId?.Trim(), ZombiquariumLevelId, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// 1051 metadata for the dedicated aquarium scene. Nothing in this LevelDefinition drives the
    /// aquarium board (ZombiquariumSimulation does), but keeping it a valid, complete LevelDefinition
    /// means LevelProjection, profile records and the MiniGame catalog/validation tooling work unchanged.
    /// Base 1-5 is the full five-row daytime board; every 1-5 mode block is removed below.
    /// </summary>
    public static LevelDefinition BuildZombiquarium(MiniGameMenuEntry entry, GameData data, bool canSpawnYetis = false)
    {
        ArgumentNullException.ThrowIfNull(entry);
        ArgumentNullException.ThrowIfNull(data);
        var d = BaseClone("1-5", entry, data);
        d.IsMinigame = true;
        d.MinigameMode = "zombiquarium";
        d.ConveyorMode = string.Empty;
        d.Conveyor = null;
        d.WallnutBowling = null;
        d.WhackAZombie = null;
        d.LittleTrouble = null;
        d.ScaryPotter = null;
        d.Survival = null;
        d.LastStand = null;
        d.BungeeBlitz = null;
        d.Fog = null;
        d.StormyNight = null;
        d.Graves = null;
        d.PoolRise = null;
        d.CoinDropRule = null;
        d.Boss = null;
        d.ColumnLike = null;
        d.BobsledBonanza = null;
        d.SpeedChallenge = null;
        d.InvisiGhoul = null;
        d.PortalCombat = null;
        d.ReadySetPlant = null;
        // Board::InitLevel 1371-1403: not Beghouled/Scary/Whack/LastStand/I-Zombie/first-time 1-1 -> 50.
        d.StartingSun = 50;
        // Board::CanDropLoot is true outside first-run adventure; Zombie::DropLoot 7232 returns early
        // for ZOMBIQUARIUM, and no zombies die with loot in this mode anyway.
        d.CoinDropEnabled = true;
        // Only the aquarium Snorkel exists; the dedicated scene spawns it directly.
        d.AllowedZombies = new List<string> { "ZOMBIE_SNORKEL" };
        // Board::GetNumSeedsInBank -> 2 fixed packets: ZOMBIQUARIUM_SNORKLE, ZOMBIQUARIUM_TROPHY
        // (Board.cpp 1552-1556). They are drawn by ZombiquariumScene, not by LevelRuntime.
        d.SeedBank = new LevelSeedBankDefinition { Mode = "locked", Capacity = 2, Seeds = new List<string>() };
        d.Chooser = null;
        d.Dave = null;
        d.Intro = null;
        d.Lawn = null;
        d.Tutorial = null;
        // StageIsNight (Board.cpp 8854-8862) includes BACKGROUND_ZOMBIQUARIUM -> Music::StartGameMusic
        // picks MUSIC_TUNE_NIGHT_MOONGRAINS. The scene starts nightmusic.ogg itself.
        d.Music.Track = "nightmusic";
        d.Music.LoopOffsetSeconds = 0;
        if (d.Presentation is not null)
        {
            d.Presentation.ShowShovel = false;
            d.Presentation.ShowShovelInIntro = false;
            d.Presentation.ShovelAccess = ShovelPolicy.AccessUnlock;
            d.Presentation.ShovelTutorial = null;
        }
        return d;
    }
}