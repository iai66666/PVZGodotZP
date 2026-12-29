namespace PVZGodotZP.Data;

/// <summary>v1.0.21 Column Like You See 'Em rules (1051 Challenge.cpp InitLevel/StartLevel/
/// UpdateConveyorBelt, Board.cpp 3892-3918/5394). Data block, no level-id branches.</summary>
public sealed class LevelColumnLikeDefinition
{
    public bool Enabled { get; set; } = true;
    /// <summary>Board.cpp:5396-5399 with 5394: fixed 750-tick non-flag inter-wave countdown.</summary>
    public int InterWaveCountdownTicks { get; set; } = 750;
}

/// <summary>v1.0.21 Bobsled Bonanza: Challenge::StartLevel 206-216 sets every non-pool row's
/// mIceMinX=400 and mIceTimer=0x7FFFFFFF at battle start (never expires).</summary>
public sealed class LevelBobsledBonanzaDefinition
{
    public bool Enabled { get; set; } = true;
    public float IceMinX { get; set; } = 400f;
    public int IceTicks { get; set; } = 2147483647;
    public bool ExcludePoolRows { get; set; } = true;
}

/// <summary>v1.0.21 Zombies on Speed: Challenge::Update 1949-1952 executes Board::UpdateGame
/// twice per board update while in SCENE_PLAYING.</summary>
public sealed class LevelSpeedChallengeDefinition
{
    public bool Enabled { get; set; } = true;
}
