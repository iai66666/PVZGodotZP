using System;
using Godot;

namespace PVZGodotZP.Level;

/// <summary>Process-local launch request carried across a scene change into ZenGardenScene.</summary>
public sealed class ZenLaunchRequest
{
    public string? ProfileName { get; init; }
    public bool Tutorial { get; init; }
    public string Source { get; init; } = "menu";
    public bool FromTreeOfWisdom { get; init; }
    public string? Probe { get; init; }
}

/// <summary>Launch request carried across a scene change into TreeOfWisdomScene.</summary>
public sealed class TreeOfWisdomLaunchRequest
{
    public string? ProfileName { get; init; }
    public bool FromZen { get; init; }
    public string Source { get; init; } = "zen";
}

/// <summary>
/// Scene router shared by the ZenGardenScene, TreeOfWisdomScene, the selector menu, the
/// award flow and the store's 'visit tree' result.  It only remembers a pending launch
/// request and swaps the current scene; it never owns game rules or profile mutations.
/// </summary>
public static class ZenGardenRouter
{
    public const string ZenScenePath = "res://src/Scenes/ZenGardenScene.tscn";
    public const string TreeOfWisdomScenePath = "res://src/Scenes/TreeOfWisdomScene.tscn";
    public const string MainMenuScenePath = "res://src/Scenes/MainMenu.tscn";

    private static ZenLaunchRequest? _pendingZen;
    private static TreeOfWisdomLaunchRequest? _pendingTree;

    public static ZenLaunchRequest? PendingZen => _pendingZen;
    public static TreeOfWisdomLaunchRequest? PendingTree => _pendingTree;

    /// <summary>Called once by ZenGardenScene._Ready; the request is consumed (null on a bare launch).</summary>
    public static ZenLaunchRequest? ConsumePendingZen()
    {
        var request = _pendingZen;
        _pendingZen = null;
        return request;
    }

    /// <summary>Called once by TreeOfWisdomScene._Ready.</summary>
    public static TreeOfWisdomLaunchRequest? ConsumePendingTree()
    {
        var request = _pendingTree;
        _pendingTree = null;
        return request;
    }

    public static void ClearPending()
    {
        _pendingZen = null;
        _pendingTree = null;
    }

    /// <summary>Non-mutating helper: remember a Zen launch without changing scene (probe/tests).</summary>
    public static void ArmZen(string? profileName = null, bool tutorial = false, string source = "menu",
        bool fromTreeOfWisdom = false, string? probe = null)
    {
        _pendingZen = new ZenLaunchRequest
        {
            ProfileName = profileName, Tutorial = tutorial, Source = source,
            FromTreeOfWisdom = fromTreeOfWisdom, Probe = probe,
        };
    }

    public static bool EnterZenGarden(string? profileName = null, bool tutorial = false, string source = "menu",
        bool fromTreeOfWisdom = false, string? probe = null)
    {
        ArmZen(profileName, tutorial, source, fromTreeOfWisdom, probe);
        GD.Print($"ZEN route -> zen profile={profileName ?? "(current)"} tutorial={tutorial} source={source} fromTree={fromTreeOfWisdom}");
        return ChangeSceneDeferred(ZenScenePath);
    }

    public static bool EnterTreeOfWisdom(string? profileName = null, bool fromZen = false, string source = "zen")
    {
        _pendingTree = new TreeOfWisdomLaunchRequest { ProfileName = profileName, FromZen = fromZen, Source = source };
        GD.Print($"ZEN route -> tree profile={profileName ?? "(current)"} fromZen={fromZen} source={source}");
        return ChangeSceneDeferred(TreeOfWisdomScenePath);
    }

    public static bool ReturnToMainMenu(string? profileName = null)
    {
        _pendingZen = null;
        _pendingTree = null;
        GD.Print($"ZEN route -> main menu profile={profileName ?? "(current)"}");
        return ChangeSceneDeferred(MainMenuScenePath);
    }

    private static bool ChangeSceneDeferred(string path)
    {
        if (Engine.GetMainLoop() is not SceneTree tree)
        {
            GD.PrintErr("ZEN route: SceneTree missing");
            return false;
        }
        // CallDeferred returns Variant (the deferred call's return value is not available here).
        tree.CallDeferred(SceneTree.MethodName.ChangeSceneToFile, path);
        return true;
    }
}
