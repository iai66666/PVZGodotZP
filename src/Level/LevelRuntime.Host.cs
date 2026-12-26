using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Data;
using PVZGodotZP.Simulation;

namespace PVZGodotZP.Level;

public sealed partial class LevelRuntime
{
    private void LogPhase(LevelPhase phase, string reason)
    {
        _phaseLog.Add($"{Tick}:{phase}:{reason}");
        GD.Print($"LEVEL phase={phase} tick={Tick} timeline={TimelineTick} battle={BattleTick} reason={reason}");
    }

    // IActorSceneHost -----------------------------------------------------------------
    public BoardLayout Layout => new(Plan.Terrain, Plan.Rows);
    public Mt19937 Rng => _rng;

    public PlantTarget? TryFindPlantTarget(float worldX, int row) => null;

    public void SpawnProjectile(ActorProjectileRequest request)
    {
        _projectileRequests.Add(request);
        var definition = ResolveProjectileDefinition(request);
        // ProjectileInitialize FUN_0046c730: mShadowY (+0x4C) is anchored to the ground row
        // at spawn (GridToPixelY + 67), never to the muzzle/flight height mPosY.
        var shadowY = ProjectileShadow.InitialShadowY(request.X, request.Row, Plan.Terrain);
        var onHighGround = ProjectileShadow.IsHighGround(Plan.Terrain, request.X, request.Row);
        // r116 3-3 Threepeater: Fire applies mShadowY += 80 (row above) / -= 80 (row below)
        // after ProjectileInitialize's target-row anchor; the vertical velocity starts there.
        shadowY += request.ShadowOffsetY;
        // ProjectileInitialize 142-149: PROJECTILE_STAR mShadowY += 15.0. CheckForHighGround's
        // STAR threshold (23) is measured from this delta, so it belongs to the projectile model,
        // not only to DrawShadow.
        if (definition.Family == ProjectileFamily.Star)
            shadowY += 15f;
        // W5 P_33 ProjectileInitialize 104-107: Cabbage/Butter roll mRotationSpeed =
        // RandRangeFloat(-0.08,-0.02) after setting mRotation = -7*PI/25. This draw happens at
        // the Fire/AddProjectile point, before any later board RNG consumer.
        var rotation = request.RotationSpeed;
        var rotationStart = 0f;
        if (definition.Motion == ProjectileMotionKind.Lobbed)
        {
            rotationStart = definition.LobbedRotationStart;
            var lo = definition.LobbedRotationSpeedMin;
            var hi = MathF.Max(lo, definition.LobbedRotationSpeedMax);
            rotation = hi > lo ? lo + (float)_rng.NextFloatRange(hi - lo) : lo;
        }
        var cobTargetX = request.CobTargetX - 87f;
        var cobTargetRow = definition.Family == ProjectileFamily.CobBig
            ? BoardGeometry.PixelToGridYKeepOnBoard((int)MathF.Truncate(request.CobTargetX - 47f),
                (int)MathF.Truncate(request.CobTargetY), Plan.Terrain, Plan.Rows)
            : 0;
        var projectile = BattleProjectile.Create(_nextProjectileId++, definition, request.X, request.Y,
            request.Row, request.VelocityX, request.Damage, shadowY, onHighGround, request.RangeFlags,
            request.VelocityY, request.ThreepeaterMotion, request.VelocityYDecay, rotation,
            Plan.Terrain, Plan.Rows, request.LobbedVelocityZ, request.LobbedAccelerationZ, rotationStart,
            request.TargetHandle, cobTargetX, cobTargetRow);
        projectile.OwnerHandle = request.OwnerActorId;
        _projectiles.Add(projectile);
        SpawnProjectileTrail(projectile);
    }

    private static ActorCatalog? _fallbackProjectileCatalog;

    /// <summary>r60: the bridge supplies the live ProjectileDefinition (Motion/Trail/Image/...);
    /// manual test requests without a definition fall back to the embedded catalog by id, and
    /// finally to a synthetic straight definition built from the request fields.</summary>
    private static ProjectileDefinition ResolveProjectileDefinition(ActorProjectileRequest request)
    {
        if (request.Definition is { } supplied)
            return supplied;
        _fallbackProjectileCatalog ??= ActorCatalog.LoadEmbedded();
        if (_fallbackProjectileCatalog.TryGetProjectile(request.ProjectileId, out var known))
            return known;
        return new ProjectileDefinition
        {
            Id = request.ProjectileId,
            Damage = request.Damage,
            Speed = MathF.Abs(request.VelocityX) > 0f ? MathF.Abs(request.VelocityX) : 3.33f,
            MaxAgeTicks = request.MaxAgeTicks,
            ChillTicks = request.ChillTicks,
            ChillSpeedFactor = request.ChillSpeedFactor,
            ChillCue = request.ChillCue,
            RangeFlags = request.RangeFlags,
        };
    }

    public void Report(ActorSceneEvent sceneEvent)
    {
        _actorEvents.Add(sceneEvent);
        if (string.Equals(sceneEvent.Kind, "HeadDropped", StringComparison.Ordinal))
            _headDroppedHandles.Add(sceneEvent.ActorId);
    }

    public void PlayCue(string cue) => PlayCue(cue, 0f);

    public void PlayCue(string cue, float pitchSemitones)
    {
        // Actor 组件的 cue 名是原型名；AudioDirector 的验收 cue 表用 shoot。
        cue = cue switch
        {
            "throw" => "shoot",
            "snow_pea" => "shoot",
            _ => cue,
        };
        // r45: always reach the bridge; a silent replay runs Foley RNG plans muted and drops
        // non-Foley cues without sound/CueLog/private RNG.
        Audio.PlayCue(cue, pitchSemitones);
    }

    public int NextRandom(int maxExclusive) => _rng.NextBelow(maxExclusive);
}
