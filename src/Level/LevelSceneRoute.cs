using System;
using System.Collections.Generic;
using System.Linq;
using PVZGodotZP.Data;

namespace PVZGodotZP.Level;

/// <summary>
/// Data-driven route gate for the unified LevelScene. schemaVersion only declares the JSON shape:
/// a level is executable only when that shape is v3+, its handler is implemented, its data
/// explicitly declares capabilities.levelScene=true, and the interpreter can compile it against
/// the loaded catalog into a LevelPlan. There is no level-id allowlist: ids are only looked up
/// in the catalog. Metadata-only v3 data (e.g. completion.finishesAdventure without a finished
/// runtime), legacy v2 and unhandled modes stay pending.
/// </summary>
public static class LevelSceneRoute
{
    public const string ScenePath = "res://src/Scenes/LevelScene.tscn";

    /// <summary>Oldest schema with the full LevelScene world description; v2 remains loadable for tools but is not routed.</summary>
    public const int FirstExecutableSchemaVersion = 3;

    /// <summary>Handlers implemented by the shared LevelScene/LevelRuntime. Add a mode only together with its runtime.</summary>
    private static readonly HashSet<string> ImplementedHandlers = new(StringComparer.Ordinal)
    {
        "adventure",
        "scary_potter", // R165 standalone CHALLENGE_PAGE_PUZZLE Vasebreaker (P-SP-1..9/ENDLESS)
        "survival", // R165 11 original Survival-page runs (separate SurvivalCatalog, index 101..111)
        "izombie", // v1.0.28 Puzzle-page I,Zombie (P-IZ-1..9/ENDLESS, ids izombie-1..9/izombie-endless)
    };

    /// <summary>Returns null when LevelScene can execute the level; otherwise the concrete capability gap.</summary>
    public static string? GetUnsupportedReason(LevelDefinition? definition, GameData? data)
    {
        if (definition is null)
            return "level definition is missing";
        if (!definition.IsDefined)
            return "level definition is empty";
        if (definition.SchemaVersion < FirstExecutableSchemaVersion)
            return $"schemaVersion {definition.SchemaVersion} is legacy; LevelScene needs v{FirstExecutableSchemaVersion}+";
        if (definition.HandlerId is not { } handler || !ImplementedHandlers.Contains(handler))
            return $"level handler '{definition.HandlerId}' has no LevelScene runtime";
        if (definition.Capabilities?.LevelScene != true)
            return "capabilities.levelScene is not enabled; level data is loadable but has no executable LevelScene capability";
        if (data is null)
            return "game data is not loaded";

        try
        {
            _ = LevelInterpreter.Interpret(definition, data);
            return null;
        }
        catch (Exception exception)
        {
            return "level cannot be interpreted: " + exception.Message;
        }
    }

    public static bool IsImplemented(LevelDefinition? definition, GameData? data) =>
        GetUnsupportedReason(definition, data) is null;

    public static bool IsImplemented(string? levelId, GameData? data)
    {
        if (string.IsNullOrWhiteSpace(levelId) || data is null)
            return false;
        var level = data.Levels.FirstOrDefault(candidate => string.Equals(candidate.Id, levelId, StringComparison.Ordinal));
        return level is not null && IsImplemented(level.Definition, data);
    }

    /// <summary>旧入口已删除；保留供诊断/测试区分“已路由/待迁移”。</summary>
    public static bool IsPendingMigration(LevelDefinition? definition, GameData? data) =>
        !IsImplemented(definition, data);

    public static bool IsPendingMigration(string? levelId, GameData? data) =>
        !IsImplemented(levelId, data);
}
