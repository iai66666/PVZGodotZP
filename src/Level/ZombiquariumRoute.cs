using System;
using Godot;
using PVZGodotZP.Data;
using PVZGodotZP.UI.Menus;

namespace PVZGodotZP.Level;

/// <summary>
/// v1.0.21 ZOMBIQUARIUM scene route. 1051's GAMEMODE_CHALLENGE_ZOMBIQUARIUM is not a board-wave
/// mode, so it runs in its own Control scene (ZombiquariumScene) instead of LevelRuntime.
/// Integration point for LevelScene._Ready (one line, after the pending level id is resolved):
///     if (ZombiquariumRoute.TryEnter(this, _levelId, _playerName)) return;
/// StartupTransition.RequestBattle already faded out and is WaitingForBattle; ZombiquariumScene
/// calls StartupTransition.NotifyBattleReady() once its first frame is ready.
/// </summary>
public static class ZombiquariumRoute
{
    public const string ScenePath = "res://src/Scenes/ZombiquariumScene.tscn";
    private static string? _pendingLevelId;
    private static string? _pendingPlayerName;

    public static bool IsZombiquariumId(string? levelId) =>
        string.Equals(levelId?.Trim(), MiniGameCatalog.ZombiquariumLevelId, StringComparison.OrdinalIgnoreCase);

    /// <summary>True when the id names the standalone Zombiquarium mini-game.</summary>
    public static bool IsZombiquariumLevel(string? levelId) => IsZombiquariumId(levelId);

    /// <summary>
    /// Called by LevelScene._Ready. Stores the request and defers a scene change; returns true so
    /// the caller immediately stops building the (unused) LevelRuntime board.
    /// </summary>
    public static bool TryEnter(Node owner, string? levelId, string? playerName = null)
    {
        if (!IsZombiquariumId(levelId)) return false;
        _pendingLevelId = MiniGameCatalog.ZombiquariumLevelId;
        _pendingPlayerName = playerName;
        var tree = owner.GetTree();
        GD.Print($"ZOMBIQUARIUM route enter levelId={levelId} from={owner.Name} -> {ScenePath}");
        // Deferred: TryEnter is called from inside LevelScene._Ready while the tree is busy.
        tree?.CallDeferred("change_scene_to_file", ScenePath);
        return true;
    }

    /// <summary>ZombiquariumScene._Ready consumes the request once.</summary>
    public static string? ConsumePendingLevelId(out string? playerName)
    {
        playerName = _pendingPlayerName;
        var id = _pendingLevelId;
        _pendingLevelId = null;
        _pendingPlayerName = null;
        return id;
    }

    public static string? PendingLevelId => _pendingLevelId;

    /// <summary>Unified game-over / pause / win return for this mode.</summary>
    public static void ReturnToMiniGamePage(string source)
    {
        GD.Print($"ZOMBIQUARIUM return source={source} page={MiniGameCatalog.PageId}");
        ChallengeMenuRoute.ReturnToSelectPage(MiniGameCatalog.PageId);
    }
}