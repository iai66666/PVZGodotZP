using PVZGodotZP.Core;

namespace PVZGodotZP.Level;

/// <summary>v1.1.0 (r130-purple) selftests: SeedPacket::SetPacketType initial refresh rules.
/// Source: D:\all\项目\DSH工作区\v108_orig_utf8\Lawn\SeedPacket.cpp 1099-1147.</summary>
public partial class LevelScene
{
    private void RunPurpleSelfTests()
    {
        // P01: SetPacketType returns before assigning refresh for these modes (1051 1127-1131).
        Check("v1.1.0 P01 SetPacketType early-return modes: Beghouled/Twist/Zombiquarium/LastStand/IZ/ScaryPotter/Whack/survival stage>0",
            SeedPacketRefreshRules.SkipsInitialRefresh(true, false, false, false, false, false, false, false, 0) &&
            SeedPacketRefreshRules.SkipsInitialRefresh(false, true, false, false, false, false, false, false, 0) &&
            SeedPacketRefreshRules.SkipsInitialRefresh(false, false, true, false, false, false, false, false, 0) &&
            SeedPacketRefreshRules.SkipsInitialRefresh(false, false, false, true, false, false, false, false, 0) &&
            SeedPacketRefreshRules.SkipsInitialRefresh(false, false, false, false, true, false, false, false, 0) &&
            SeedPacketRefreshRules.SkipsInitialRefresh(false, false, false, false, false, true, false, false, 0) &&
            SeedPacketRefreshRules.SkipsInitialRefresh(false, false, false, false, false, false, true, false, 0) &&
            SeedPacketRefreshRules.SkipsInitialRefresh(false, false, false, false, false, false, false, true, 1) &&
            !SeedPacketRefreshRules.SkipsInitialRefresh(false, false, false, false, false, false, false, true, 0) &&
            !SeedPacketRefreshRules.SkipsInitialRefresh(false, false, false, false, false, false, false, false, 0));

        // P01/P02: initial refresh values (1051 1132-1146). 5000->3500; 3000->2000; otherwise 0.
        var purple = new[] { "GATLING_PEA", "TWIN_SUNFLOWER", "GLOOM_SHROOM", "CATTAIL",
            "WINTER_MELON", "GOLD_MAGNET", "SPIKEROCK", "COB_CANNON" };
        var all3500 = true;
        var allSurvival3500 = true;
        foreach (var id in purple)
        {
            if (LevelRuntime.InitialPacketCooldownTicks(false, id, 5000) != 3500) all3500 = false;
            // 1051's first branch has `|| GetRefreshTime==5000`, so the 8000 branch is unreachable
            // for the shipped 5000-refresh upgrades. P02: survival upgrades also start at 3500.
            if (LevelRuntime.InitialPacketCooldownTicks(true, id, 5000) != 3500) allSurvival3500 = false;
        }
        Check("v1.1.0 P02 1051 SetPacketType order: all 8 upgrade seeds initial 3500 in normal AND Survival",
            all3500 && allSurvival3500);
        Check("v1.1.0 P02 1051 literal order: only non-5000 survival upgrade reaches 8000 branch; 3000->2000; 750->0",
            SeedPacketRefreshRules.InitialRefreshTicks(true, false, 5000) == 3500 &&
            SeedPacketRefreshRules.InitialRefreshTicks(true, true, 5000) == 3500 &&
            SeedPacketRefreshRules.InitialRefreshTicks(true, true, 4000) == 8000 &&
            SeedPacketRefreshRules.InitialRefreshTicks(false, false, 3000) == 2000 &&
            SeedPacketRefreshRules.InitialRefreshTicks(false, true, 3000) == 2000 &&
            SeedPacketRefreshRules.InitialRefreshTicks(false, true, 5000) == 3500 &&
            SeedPacketRefreshRules.InitialRefreshTicks(false, false, 750) == 0);
    }
}
