using Godot;
using PVZGodotZP.Core;
using PVZGodotZP.Actors;

namespace PVZGodotZP.Level;

/// <summary>
/// 预览/战斗 Actor 的场景适配契约。actor-runtime 提供 ActorCatalog + Actor/Sprite；
/// LevelScene 只通过本接口生成、启停 AI、移除、每 tick 推进，不直接引用旧 World/Entities。
/// </summary>
public interface IActorSceneBridge
{
    string Name { get; }
    bool RendersVisuals { get; }
    int ActiveCount { get; }
    IReadOnlyList<ActorSpawnRequest> SpawnRequests { get; }
    void Initialize(Node2D entityLayer, IActorSceneHost host);
    ActorSceneHandle Spawn(ActorSpawnRequest request);
    void SetAiEnabled(ActorSceneHandle handle, bool enabled);
    void Remove(ActorSceneHandle handle);
    void Tick(int tick);
    void Clear();
    bool TryGetActorIdForSeed(int seedIndex, out string actorId);
    bool TryGetActorIdForZombie(int typeIndex, out string actorId);
}

public readonly record struct ActorSpawnRequest(
    string ActorId,
    float WorldX,
    float WorldY,
    int Row,
    bool AiEnabled,
    bool IsPreview,
    string IdleAnimation,
    IReadOnlyList<string> HideTracks);

public readonly record struct ActorSceneHandle(
    int Id,
    string ActorId,
    float WorldX,
    float WorldY,
    int Row,
    bool AiEnabled);

public readonly record struct ActorProjectileRequest(
    int OwnerActorId,
    string ProjectileId,
    float X,
    float Y,
    int Row,
    float VelocityX,
    int Damage);

public readonly record struct ActorSceneEvent(string Kind, int ActorId, int Value, string Text);

public interface IActorSceneHost
{
    int Tick { get; }
    BoardLayout Layout { get; }
    Mt19937 Rng { get; }
    PlantTarget? TryFindPlantTarget(float worldX, int row);
    void SpawnProjectile(ActorProjectileRequest request);
    void Report(ActorSceneEvent sceneEvent);
    void PlayCue(string cue);
    int NextRandom(int maxExclusive);
    void SpawnSun(int value, float worldX, float worldY);
    /// <summary>Coin::COIN_MOTION_FROM_PLANT sun: centre/velocity/ground target/initial scale after the host's Rand draws.</summary>
    void SpawnProducedSun(int value, float centerX, float centerY, float velocityX, float velocityY, float groundY, float startScale);
}

public readonly record struct PlantTarget(int EntityId, float WorldX, float WorldY, int Row, int Health);

/// <summary>战斗查询用的 Actor 快照（只读；预览/战斗同一数据）。</summary>
public readonly record struct ActorSnapshot(
    int Handle,
    string ActorId,
    bool IsZombie,
    bool IsPlant,
    float X,
    float Y,
    int Row,
    int Health,
    bool IsAlive,
    bool HeadDropped = false,
    /// <summary>Sticky source PHASE_ZOMBIE_MOWERED flag; once set, mowers must not re-trigger MowZombie.</summary>
    bool MowerSquashStarted = false);

/// <summary>LevelScene 投射物池需要的伤害/查询接口。</summary>
public interface IActorCombatBridge
{
    IReadOnlyList<ActorSnapshot> SnapshotActors();
    bool ApplyDamageToActor(int handle, int damage, DamageKind kind);
}

/// <summary>actor-runtime 未接线前的空实现：记录请求、维持句柄，不渲染。</summary>
public sealed class NullActorSceneBridge : IActorSceneBridge
{
    private readonly List<ActorSpawnRequest> _requests = new();
    private readonly Dictionary<int, ActorSceneHandle> _handles = new();
    private int _nextId = 1;
    private Node2D? _entityLayer;
    private IActorSceneHost? _host;

    public string Name => "null-actor-bridge";
    public bool RendersVisuals => false;
    public int ActiveCount => _handles.Count;
    public IReadOnlyList<ActorSpawnRequest> SpawnRequests => _requests;

    public void Initialize(Node2D entityLayer, IActorSceneHost host)
    {
        _entityLayer = entityLayer;
        _host = host;
    }

    public ActorSceneHandle Spawn(ActorSpawnRequest request)
    {
        var handle = new ActorSceneHandle(_nextId++, request.ActorId, request.WorldX, request.WorldY,
            request.Row, request.AiEnabled);
        _requests.Add(request);
        _handles[handle.Id] = handle;
        GD.Print($"LEVEL actor request id={handle.ActorId} x={request.WorldX:F1} y={request.WorldY:F1} " +
                 $"row={request.Row} ai={request.AiEnabled} preview={request.IsPreview} idle={request.IdleAnimation}");
        return handle;
    }

    public void SetAiEnabled(ActorSceneHandle handle, bool enabled)
    {
        if (_handles.TryGetValue(handle.Id, out var current))
            _handles[handle.Id] = current with { AiEnabled = enabled };
    }

    public void Remove(ActorSceneHandle handle) => _handles.Remove(handle.Id);

    public void Tick(int tick) => _ = _host;

    public bool TryGetActorIdForSeed(int seedIndex, out string actorId)
    {
        actorId = string.Empty;
        return false;
    }

    public bool TryGetActorIdForZombie(int typeIndex, out string actorId)
    {
        actorId = string.Empty;
        return false;
    }

    public void Clear()
    {
        _handles.Clear();
        _requests.Clear();
        _entityLayer = null;
        _host = null;
    }
}
