
using System.Collections.Generic;

namespace PVZGodotZP.Data;

/// <summary>
/// v1.0.21 Last Stand (MiniGames row15; original GAMEMODE_CHALLENGE_LAST_STAND).
/// Data contract for the programmatic MG-LAST_STAND variant. The 1051 rules are:
///  * 5000 starting sun, no lawn mowers, no sky sun, no sun-producing seeds in chooser;
///  * 5 stages x 10 waves, each stage starts in PREP: waves do not count down, seed packets
///    do not recharge after planting, and the player presses START_ONSLAUGHT (stage 0) /
///    CONTINUE_ONSLAUGHT (stage >= 1) to begin (Board::UpdateZombieSpawning 5445-5507,
///    Challenge::LastStandUpdate 5224-5246, SeedPacket::WasPlanted 867-872);
///  * starting an onslaught sets mZombieCountDown=10; each spawned wave gets fixed 750 countdown;
///    every wave has stage-dependent points (stage*10+wave+10)*2/5+1; the pool is the 10 types
///    in AllowedZombies; after any wave the next-wave threshold is 50-65% health (generic);
///  * last enemy dead: non-final stage -> FadeOutLevel + LastStandCompletedStage: 500 counter,
///    10 sun coins, hugewave, SUCCESSFULLY_DEFENDED, stage++, instant card refresh, recompose;
///    the next CONTINUE becomes available when counter reaches 0; final stage (4) -> WinLevel.
/// </summary>
public sealed class LevelLastStandDefinition
{
    public bool Enabled { get; set; } = true;
    public int Stages { get; set; } = 5;
    public int WavesPerStage { get; set; } = 10;
    public int StartingSun { get; set; } = 5000;
    public int InitialCountdownTicks { get; set; } = 10;
    public int InterWaveCountdownTicks { get; set; } = 750;
    public int StageClearCounterTicks { get; set; } = 500;
    /// <summary>Challenge::InitZombieWaves 2660-2671 fixed 10-type last stand pool.</summary>
    public List<string> AllowedZombies { get; set; } = new()
    {
        "ZOMBIE", "CONEHEAD_ZOMBIE", "BUCKETHEAD_ZOMBIE", "SCREEN_DOOR_ZOMBIE", "FOOTBALL_ZOMBIE",
        "NEWSPAPER_ZOMBIE", "JACK_IN_THE_BOX_ZOMBIE", "POLE_VAULTING_ZOMBIE", "DOLPHIN_RIDER_ZOMBIE",
        "LADDER_ZOMBIE",
    };
    /// <summary>SeedChooserScreen::SeedNotAllowedToPick 319-323 (the 5 sun-producer seeds).
    /// They stay in the chooser as grayed-115, unclickable packets (with
    /// NOT_ALLOWED_ON_THIS_LEVEL) and are not valid Imitater targets; they are NOT removed
    /// from the grid (v1.1.0 M33).</summary>
    public List<string> BannedSeeds { get; set; } = new()
    {
        "SUNFLOWER", "SUN_SHROOM", "TWIN_SUNFLOWER", "SEA_SHROOM", "PUFF_SHROOM",
    };
}
