namespace PVZGodotZP.Core;

/// <summary>
/// 1051 Lawn/SeedPacket.cpp 1099-1147 SeedPacket::SetPacketType initial refresh state.
/// Early-return modes (1127-1131) leave mRefreshTime=0 / mRefreshing=false / mActive=true.
/// The condition order of 1132-1146 is kept literally: the first branch has
/// (IsUpgrade &amp;&amp; !IsSurvivalMode) || GetRefreshTime==5000, so the shipped 5000-refresh
/// upgrades also hit 3500 in Survival; the 8000 branch is unreachable for the shipped data
/// but retained because it is what 1051 contains.
/// </summary>
public static class SeedPacketRefreshRules
{
    /// <summary>1051 SeedPacket.cpp 1127-1131: set-packet type returns before assigning refresh.</summary>
    public static bool SkipsInitialRefresh(bool beghouled, bool beghouledTwist, bool zombiquarium,
        bool lastStand, bool izombie, bool scaryPotter, bool whackAZombie, bool survival, int survivalStage) =>
        beghouled || beghouledTwist || zombiquarium || lastStand || izombie || scaryPotter ||
        whackAZombie || (survival && survivalStage > 0);

    /// <summary>1051 SeedPacket.cpp 1132-1146 literal initial refresh value.</summary>
    public static int InitialRefreshTicks(bool isUpgrade, bool isSurvival, int refreshTicks)
    {
        if ((isUpgrade && !isSurvival) || refreshTicks == 5000) return 3500;
        if (isUpgrade && isSurvival) return 8000;
        if (refreshTicks == 3000) return 2000;
        return 0;
    }
}
