using System.Collections.Generic;

namespace PVZGodotZP.Data;

/// <summary>v1.0.21 Invisi-ghoul (MiniGames row5 / page index 5). 1051 Challenge.cpp
/// 2680-2688 pool, Board.cpp 2630-2633 row-5 early-wave exclusion, Zombie.cpp 6217-6227
/// 9314 body+shadow invisibility. Built programmatically by MiniGameCatalog.BuildInvisiGhoul.</summary>
public sealed class LevelInvisiGhoulDefinition
{
    public bool Enabled { get; set; } = true;
    /// <summary>Board.cpp 2630: mCurrentWave &lt;= 3 (0-based wave index) excludes row 5.</summary>
    public int BottomRowExcludedThroughWave { get; set; } = 3;
    /// <summary>Zombie.cpp 6217: every battle actor (FromWave != ZOMBIE_WAVE_UI) skips its body
    /// reanim; HasShadow 9314 is false; previews stay visible.</summary>
    public bool HideBattleBodies { get; set; } = true;
}

/// <summary>One original Challenge::PortalStart portal square. Kind = "square" | "circle".</summary>
public sealed class LevelPortalSpawnDefinition
{
    public string Kind { get; set; } = "circle";
    public int Column { get; set; }
    public int Row { get; set; }
}

/// <summary>v1.0.21 Portal Combat (MiniGames row10 / page index 10). 1051 Challenge.cpp
/// 3143-3507 PortalStart/UpdatePortal/UpdatePortalCombat/MoveAPortal/row weights/targeting.
/// Built programmatically by MiniGameCatalog.BuildPortalCombat.</summary>
public sealed class LevelPortalCombatDefinition
{
    public bool Enabled { get; set; } = true;
    /// <summary>Challenge::PortalStart sets mChallengeStateCounter=9000.</summary>
    public int StartCounterTicks { get; set; } = 9000;
    /// <summary>UpdatePortalCombat resets mChallengeStateCounter=6000 after MoveAPortal.</summary>
    public int RelocateEveryTicks { get; set; } = 6000;
    /// <summary>UpdatePortalCombat 3354: counter==500 displays ADVICE_PORTAL_RELOCATING.</summary>
    public int RelocateWarningTicks { get; set; } = 500;
    public List<LevelPortalSpawnDefinition> Portals { get; set; } = new();
    /// <summary>PortalCombatRowSpawnWeight: below 5 mower distance → 0.01.</summary>
    public float RowWeightNearMower { get; set; } = 0.01f;
    /// <summary>... else a row with an open portal → 1.0.</summary>
    public float RowWeightWithPortal { get; set; } = 1.0f;
    /// <summary>... otherwise → 0.2.</summary>
    public float RowWeightWithoutPortal { get; set; } = 0.2f;
}
