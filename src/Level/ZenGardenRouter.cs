using System;
using Godot;
using PVZGodotZP.Core.ZenGarden;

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
        // v1.0.28: no launch request may be staged while Zen runtime is disabled.
        if (!ZenGardenFeatureGate.RuntimeEnabled)
        {
            _pendingZen = null;
            _pendingTree = null;
            GD.Print($"ZEN route BLOCKED (disabled) arm profile={profileName ?? "(current)"} source={source}");
            return;
        }
        _pendingZen = new ZenLaunchRequest
        {
            ProfileName = profileName, Tutorial = tutorial, Source = source,
            FromTreeOfWisdom = fromTreeOfWisdom, Probe = probe,
        };
    }

    public static bool EnterZenGarden(string? profileName = null, bool tutorial = false, string source = "menu",
        bool fromTreeOfWisdom = false, string? probe = null)
    {
        // v1.0.28: Zen Garden entry is disabled for every source (selector/award/store/ToW).
        _pendingZen = null;
        _pendingTree = null;
        GD.Print($"ZEN route BLOCKED (disabled) -> zen profile={profileName ?? "(current)"} tutorial={tutorial} source={source} fromTree={fromTreeOfWisdom}");
        return false;
    }

    public static bool EnterTreeOfWisdom(string? profileName = null, bool fromZen = false, string source = "zen")
    {
        // v1.0.28: Tree of Wisdom entry is disabled for every source.
        _pendingZen = null;
        _pendingTree = null;
        GD.Print($"ZEN route BLOCKED (disabled) -> tree profile={profileName ?? "(current)"} fromZen={fromZen} source={source}");
        return false;
    }

    /// <summary>Boot/dev --scene guard: direct loading of the removed Zen scenes is refused.</summary>
    public static bool IsDisabledScenePath(string? scenePath)
    {
        if (ZenGardenFeatureGate.RuntimeEnabled || string.IsNullOrWhiteSpace(scenePath))
            return false;
        var key = scenePath.Trim();
        return string.Equals(key, ZenScenePath, StringComparison.OrdinalIgnoreCase) ||
               string.Equals(key, TreeOfWisdomScenePath, StringComparison.OrdinalIgnoreCase);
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
