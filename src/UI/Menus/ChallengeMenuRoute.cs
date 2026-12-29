using System;
using Godot;
using PVZGodotZP.UI.Startup;

namespace PVZGodotZP.UI.Menus;

/// <summary>
/// R165: navigation shared by the three ChallengeScreen-style select pages and the mode
/// runtimes. A tile click calls StartChallenge(page, levelId): the page is remembered as the
/// return destination, then the unified StartupTransition.RequestBattle(levelId) loads LevelScene.
/// ReturnToSelectPage (GameOver/pause/AwardScreen primary button/no-award finishes) now loads the
/// dedicated ChallengeSelect scene directly, mirroring 1051 ShowChallengeScreen: ChallengeScreen
/// is constructed in SCENE_CHALLENGE without a GameSelector, so the tombstone menu's rise
/// animation and dirt_rise/grave audio never play on a victory return (v1.0.18). The normal
/// MainMenu.tscn path still consumes a pending page for any legacy caller.
/// The pending page is process-local and consumed once, so an ordinary main-menu launch is unaffected.
/// </summary>
public static class ChallengeMenuRoute
{
    public const string MainMenuScenePath = "res://src/Scenes/MainMenu.tscn";
    public const string ChallengeSelectScenePath = "res://src/Scenes/ChallengeSelect.tscn";
    private static string? _pendingPage;

    /// <summary>Page that the next MainMenu load should reopen (null when none). For probes.</summary>
    public static string? PendingPage => _pendingPage;

    public static string NormalizePage(string? page) => ChallengeMenuCatalog.NormalizePage(page);

    /// <summary>Remember the select page before entering a mode level (also used by legacy callers).</summary>
    public static void RememberSelectPage(string page)
    {
        var canonical = NormalizePage(page);
        if (canonical.Length > 0)
            _pendingPage = canonical;
    }

    /// <summary>SelectorMenuScreen._Ready calls this exactly once per main-menu load.</summary>
    public static string? ConsumePendingPage()
    {
        var page = _pendingPage;
        _pendingPage = null;
        return page;
    }

    public static void ClearPendingPage() => _pendingPage = null;

    /// <summary>
    /// Enters one of the R165 modes. Returns false when the autoload is missing or a fade is
    /// already running (the caller then keeps its select page interactive).
    /// </summary>
    public static bool StartChallenge(string page, string? levelId)
    {
        var canonical = NormalizePage(page);
        if (canonical.Length == 0 || string.IsNullOrWhiteSpace(levelId))
            return false;
        var transition = StartupTransition.Instance;
        if (transition == null)
        {
            GD.PrintErr("CHALLENGE route: StartupTransition autoload missing");
            return false;
        }
        if (transition.IsTransitioning)
        {
            GD.Print($"CHALLENGE route ignored: transition already running (page={canonical} level=({levelId}))");
            return false;
        }
        _pendingPage = canonical;
        GD.Print($"CHALLENGE start page={canonical} levelId={levelId}");
        transition.RequestBattle(levelId!.Trim());
        return true;
    }

    /// <summary>
    /// Mode runtime helper: go back to the same select page. Sets the pending page and changes
    /// scene to the dedicated ChallengeSelect scene (1051 ShowChallengeScreen(ChallengePage));
    /// no GameSelector/tombstone menu is loaded or played.
    /// </summary>
    public static void ReturnToSelectPage(string page)
    {
        var canonical = NormalizePage(page);
        if (canonical.Length == 0)
        {
            GD.PrintErr($"CHALLENGE route: unknown select page '{page}'");
            return;
        }
        _pendingPage = canonical;
        GD.Print($"CHALLENGE return -> select page={canonical}");
        if (Engine.GetMainLoop() is SceneTree tree)
            tree.ChangeSceneToFile(ChallengeSelectScenePath);
        else
            GD.PrintErr("CHALLENGE route: SceneTree missing");
    }
}
