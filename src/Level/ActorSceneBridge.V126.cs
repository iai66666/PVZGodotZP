using System.Collections.Generic;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Presentation.Actors;

namespace PVZGodotZP.Level;

/// <summary>
/// v1.2.6 v1126-puzzle-transitions (interface requested by r165-vasebreaker / lead):
/// Challenge::PuzzleNextStageClear 的清场时刻。立即移除并释放当前 bridge 的全部 actor
/// （active + 正在死亡/尸体/焦尸/已 RemoveRequested + staged + pending + entityLayer 上
/// 残留的 Actor 孤儿节点；不看 IsAlive）。
/// 语义：不消耗 RNG（不调用 ActorInstance.RequestRemove，避免 FlowerPot 重新 roll）、
/// 不播音频、不写 profile、不触发任何 ActorSceneEvent（不走 Actor.Remove/ActorSimulation.Remove
/// 的 Removed 事件，也不走 Died/loot/死亡动画）。只调用 Actor.PrepareForRemoval() 释放
/// 附着 FX/移交手动肢体粒子，然后立即 RemoveChild + QueueFree，并清空全部 actor 队列与
/// 派生缓存/health overlay 标签。不动 _host/_entityLayer/_assets/_catalog，后续轮次可继续使用。
/// 全局 entityLayer 上的 LimbParticleNode/AshCorpseNode/OneShotReanimEffect/ParticleEffectNode
/// 由 runtime 侧 ClearTransientEffectsAndAudio 清理；actor 子树随节点释放一起消失。
/// 返回被移除的 actor 节点数。</summary>
public sealed partial class ActorSceneBridge
{
    public int RemoveAllActorsForPuzzleStageClear()
    {
        var removed = new HashSet<Actor>();
        var clear = new List<Actor>();
        void AddActor(Actor? actor)
        {
            if (actor == null || !GodotObject.IsInstanceValid(actor)) return;
            if (removed.Add(actor)) clear.Add(actor);
        }
        foreach (var pair in _actors) AddActor(pair.Value);
        foreach (var pair in _stagedActors) AddActor(pair.Value?.Actor);
        foreach (var actor in _pendingSummons) AddActor(actor);
        if (_entityLayer != null && GodotObject.IsInstanceValid(_entityLayer))
            foreach (var child in _entityLayer.GetChildren())
                if (child is Actor orphan) AddActor(orphan);

        var count = 0;
        foreach (var actor in clear)
        {
            if (!GodotObject.IsInstanceValid(actor)) continue;
            try { actor.PrepareForRemoval(); } catch { }
            var parent = actor.GetParent();
            if (parent != null) parent.RemoveChild(actor);
            actor.QueueFree();
            count++;
        }

        _actors.Clear();
        _stagedActors.Clear();
        _pendingSummons.Clear();
        _dyingTicks.Clear();
        _requests.Clear();
        _activeCount = 0;
        _anyMindControlledZombie = false;
        _stagingEventsSink = null;
        _snapshotCache = null;
        _tickSnapshotCache = null;
        _zombieInstancesCache = null;
        _plantInstancesCache = null;
        _tickDrivenChildren = null;
        _groundShadowItems.Clear();
        InvalidateActorLists();
        // Remove the health readout labels immediately (ClearHealthOverlayLabels only QueueFrees
        // them; the next-tick-empty contract wants them out of the row layers right now).
        ClearHealthOverlayLabels();
        foreach (var layer in _healthPlantLayers)
            RemoveHealthLabelsNowV126(layer);
        foreach (var layer in _healthZombieLayers)
            RemoveHealthLabelsNowV126(layer);
        return count;
    }

    private static void RemoveHealthLabelsNowV126(Node2D? layer)
    {
        if (layer == null || !GodotObject.IsInstanceValid(layer)) return;
        var labels = new List<Node>();
        foreach (var child in layer.GetChildren())
            if (child is HealthOverlayLabel) labels.Add(child);
        foreach (var label in labels)
        {
            if (!GodotObject.IsInstanceValid(label)) continue;
            layer.RemoveChild(label);
            label.QueueFree();
        }
    }
}
