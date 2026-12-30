using PVZGodotZP.Core.ZenGarden;
using PVZGodotZP.UI.Menus;

namespace PVZGodotZP.Level;

/// <summary>
/// v1.0.8 Zen Garden access predicates shared by SelectorMenuScreen, the Award flow and
/// the ZenGardenScene.  They mirror the 1051 gates exactly:
///   CanShowZenGarden = !trial &amp;&amp; (HasFinishedAdventure() || mLevel &gt;= 45)
///   ShouldDoZenTuturialBeforeAdventure = !finished &amp;&amp; level == 45 &amp;&amp; numPottedPlants == 0
/// The AwardScreen route after clearing 5-4 is level == 45 regardless of plant count.
/// </summary>
public static class ZenGardenAccessRules
{
    public const int AdventureUnlockLevel = 45;

    // v1.0.28: the whole Zen Garden feature is removed from runtime. All entry/tutorial/need
    // predicates are closed; NumPottedPlants stays as a read-only compatibility helper for old
    // saves/probes. Keeping the names avoids breaking UI call sites while guaranteeing that no
    // Selector/Award/Store path can unlock or navigate to Zen Garden / Tree of Wisdom.
    public static bool CanShowZenGarden(UserProfile? profile, bool trialLocked = false) => false;

    public static int NumPottedPlants(UserProfile? profile) => profile?.ZenGarden?.Plants?.Count ?? 0;

    public static bool ShouldDoZenTutorial(UserProfile? profile) => false;

    /// <summary>AwardScreen::StartButtonPressed aLevel == 45 -&gt; Zen Garden tutorial route.</summary>
    // 1051 AwardScreen.cpp:390,445-451: `else if (aLevel == 45)` has NO finished check
    // (a finished-adventure replay that shows Award at 45 also goes to SetupForZenTutorial).
    public static bool ShouldAwardContinueGoToZenTutorial(UserProfile? profile) => false;

    public static bool PlantsNeedWater(UserProfile? profile, IZenClock clock) => false;
}
