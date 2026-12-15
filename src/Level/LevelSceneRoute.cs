using System;
using System.Collections.Generic;
using System.Linq;
using PVZGodotZP.Data;

namespace PVZGodotZP.Level;

/// <summary>
/// Data-driven route gate for the unified LevelScene. A level is executable only when its JSON
/// schema carries the complete LevelScene opening world (v3+) and the interpreter can compile
/// it against the loaded catalog into a LevelPlan. There is no level-id allowlist: ids are only
/// looked up in the catalog, and unsupported content (legacy v2, unhandled modes) stays pending.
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
