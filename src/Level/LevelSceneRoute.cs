using System;
using System.Collections.Generic;

namespace PVZGodotZP.Level;

/// <summary>
/// 过渡期关卡路由：所有关卡入口都进新 LevelScene；已实现的关卡进入完整流程，
/// 未迁移关卡由 LevelScene 显示“重建中/尚未迁移”；旧场景已删除，不存在回退路径。
/// 完成全部关卡迁移后可删除本文件。
/// </summary>
public static class LevelSceneRoute
{
    public const string ScenePath = "res://src/Scenes/LevelScene.tscn";

    /// <summary>已经接到新 LevelScene 完整流程的关卡：1-1、首次冒险 1-2。</summary>
    private static readonly HashSet<string> ImplementedLevelIds = new(StringComparer.Ordinal)
    {
        "1-1",
        "1-2",
    };

    public static bool IsImplemented(string? levelId) =>
        levelId != null && ImplementedLevelIds.Contains(levelId);

    /// <summary>旧入口已删除；保留供诊断/测试区分“已实现/待迁移”。</summary>
    public static bool IsPendingMigration(string? levelId) => !IsImplemented(levelId);
}
