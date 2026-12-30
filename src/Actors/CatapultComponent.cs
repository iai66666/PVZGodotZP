using System;
using PVZGodotZP.Core;

namespace PVZGodotZP.Actors;

/// <summary>W5 M6 Z_23 CATAPULT_ZOMBIE (Zombie.cpp 1527-1645):
/// normal walks until X&lt;=650 with a valid catapult target and summonCounter&gt;0 ->
/// PHASE_CATAPULT_LAUNCHING=67 / mPhaseCounter=300 / anim_shoot PLAY_ONCE_AND_HOLD 24fps.
/// Timed event 0.545 fires BASKETBALL from (X+113,Y-44) with the source lob velocities.
/// anim_shoot completes at mAnimTime1 -> summonCounter-- (hide basketball tracks at4..1);
/// 0 -> normal walk@6fps else PHASE_CATAPULT_RELOADING=68 anim_idle@12fps; reloading
/// waits mPhaseCounter==0 then launches again if a target exists, else normal walk.</summary>
public sealed class CatapultComponent : IActorComponent, IPreTickActorComponent
{
    public const int StateNormal = 0;
    public const int StateLaunching = 67;
    public const int StateReloading = 68;
    private readonly ComponentDefinition _def;
    private readonly ProjectileDefinition _projectile;
    private readonly int _summonDefault;
    private readonly int _launchCounter;
    private readonly float _fireAt;
    private readonly float _rateFps;
    private readonly int _shootFrames;
    private readonly float _originX, _originY;
    // Zombie::PlayZombieReanim records mOriginalAnimRate (Zombie.cpp 2904-2909).
    // CatapultInitialize (1051 line405 / PvZ-Portable 473-488) starts anim_walk at 5.5fps;
    // after the first anim_shoot -> anim_idle@12 -> reload it returns to anim_walk at 6.0fps.
    private readonly float _initialWalkRateFps;
    private readonly float _postShotWalkRateFps;
    private readonly float _idleRateFps;
    private readonly float _previewIdleRateFps;
    private bool _fired;
    public CatapultComponent(ComponentDefinition definition, ActorDefinition actor, ActorCatalog catalog)
    {
        _def = definition;
        _summonDefault = Math.Max(1, definition.GetInt("summonCounter", 20));
        _launchCounter = Math.Max(1, definition.GetInt("launchPhaseCounter", 300));
        _fireAt = definition.GetFloat("fireTime", 0.545f);
        _rateFps = definition.GetFloat("shootRateFps", 24f);
        _shootFrames = Math.Max(1, definition.GetInt("shootFrames", 32));
        _originX = definition.GetFloat("fireOriginX", 113f);
        _originY = definition.GetFloat("fireOriginY", -44f);
        _initialWalkRateFps = definition.GetFloat("initialWalkRateFps", 5.5f);
        _postShotWalkRateFps = definition.GetFloat("postShotWalkRateFps", 6.0f);
        _idleRateFps = definition.GetFloat("idleRateFps", 12.0f);
        _previewIdleRateFps = definition.GetFloat("previewIdleRateFps", 8.0f);
        var projectileId = definition.GetString("projectile", "BASKETBALL");
        if (!catalog.TryGetProjectile(projectileId, out _projectile))
            throw new InvalidOperationException($"{actor.Id} catapult projectile '{projectileId}' is missing");
    }
    public string Type => "catapult";
    public ProjectileDefinition Projectile => _projectile;
    public void OnSpawn(ActorInstance actor, ActorContext context)
    {
        _ = context;
        actor.State = StateNormal;
        actor.StateTimer = 0;
        actor.CatapultAnimationTime = 0f;
        actor.CatapultSummonCounter = _summonDefault;
        actor.ComponentOwnsWalk = false;
        actor.CatapultDamageStage = 0;
        actor.CatapultSpikeDeathActive = false;
        actor.CatapultSpikeDeathTicks = 0;
        actor.CatapultSpikeDeathElapsed = 0;
        actor.CatapultShakeX = 0f;
        actor.CatapultShakeY = 0f;
        // ZombieInitialize 473-488: IsOnBoard ? anim_walk@5.5 : anim_idle@8.0.
        actor.CatapultOriginalAnimRateFps = actor.IsPreview ? _previewIdleRateFps : _initialWalkRateFps;
        _fired = false;
    }
    public void PreTick(ActorInstance actor, ActorContext context)
    {
        _ = context;
        // Catapult holds still during launching/reloading; the walker also early-returns
        // for IsCatapultZombie, so this flag also suppresses any walk-gait consumption.
        actor.ComponentOwnsWalk = actor.State is StateLaunching or StateReloading;
    }
    public void Tick(ActorInstance actor, ActorContext context)
    {
        if (actor.IsPreview || !actor.AiEnabled || !actor.IsAlive) return;
        if (actor.Phase is ActorPhase.Dying or ActorPhase.Dead) return;
        if (actor.Immobilized) return;
        if (actor.State is StateLaunching or StateReloading && actor.StateTimer > 0) actor.StateTimer--;
        if (actor.State == StateNormal)
        {
            var step = actor.Speed * (actor.ChilledTicks > 0 ? 0.4f : 1f);
            if (step > 0f) actor.X -= step;
            if (actor.X <= 650f && actor.CatapultSummonCounter > 0 && FindCatapultTarget(actor, context.Host) is not null)
                BeginLaunch(actor);
        }
        else if (actor.State == StateLaunching)
        {
            var step = _rateFps / (_shootFrames * 100f);
            if (actor.ChilledTicks > 0) step *= 0.5f;
            actor.CatapultAnimationTime = Math.Min(1f, actor.CatapultAnimationTime + step);
            if (!_fired && actor.CatapultAnimationTime >= _fireAt)
            {
                _fired = true;
                var target = FindCatapultTarget(actor, context.Host);
                FireCatapult(actor, target, context);
            }
            if (actor.CatapultAnimationTime >= 1f)
            {
                actor.CatapultSummonCounter = Math.Max(0, actor.CatapultSummonCounter - 1);
                actor.CatapultAnimationTime = 0f;
                _fired = false;
                if (actor.CatapultSummonCounter == 0)
                {
                    actor.State = StateNormal;
                    actor.ComponentOwnsWalk = false;
                    // Zombie.cpp 1620 / 1051 line1556: PlayZombieReanim anim_walk 6.0 after all balls thrown.
                    actor.CatapultOriginalAnimRateFps = _postShotWalkRateFps;
                }
                else
                {
                    actor.State = StateReloading;
                    actor.ComponentOwnsWalk = true;
                    // Zombie.cpp 1625: anim_idle 12.0fps during reloading.
                    actor.CatapultOriginalAnimRateFps = _idleRateFps;
                }
            }
        }
        else if (actor.State == StateReloading && actor.StateTimer == 0)
        {
            if (FindCatapultTarget(actor, context.Host) is not null) BeginLaunch(actor);
            else
            {
                actor.State = StateNormal; actor.CatapultAnimationTime = 0f; actor.ComponentOwnsWalk = false;
                // Zombie.cpp 1641 / 1051 line1577: reloaded and no target -> anim_walk 6.0fps.
                actor.CatapultOriginalAnimRateFps = _postShotWalkRateFps;
            }
        }
        // R162 B08 P2: Zombie::UpdateZombiePosition -> UpdateZombieWalking (ZombieNotWalking()
        // returns for PHASE_CATAPULT_LAUNCHING/RELOADING, suppressing only movement) ->
        // CheckForZombieStep 4250-4256 -> CheckSquish(ATTACKTYPE_DRIVE_OVER) 6562-6589.
        // CheckForZombieStep is unconditional for ZOMBIE_CATAPULT, so the drive-over squish
        // also runs on the tick that turns Launching (BeginLaunch), during Launching and
        // during Reloading - not only in StateNormal. (R162 group-08 GARLIC/MARIGOLD x CATAPULT.)
        context.Host.SquishRequest(actor, actor.Row);
    }
    private void BeginLaunch(ActorInstance actor)
    {
        actor.State = StateLaunching;
        actor.StateTimer = _launchCounter;
        actor.CatapultAnimationTime = 0f;
        actor.ComponentOwnsWalk = true;
        actor.Phase = ActorPhase.Walking;
        // Zombie.cpp 1587/1637: anim_shoot PLAY_ONCE_AND_HOLD 24.0fps (blend 0 first, 20 after reload).
        actor.CatapultOriginalAnimRateFps = _rateFps;
        _fired = false;
    }
    /// <summary>Zombie.cpp 1559-1577: loop mPlants in board order; same row, zombie X>=plant.X+100,
    /// !NotOnGround, !IsSpiky; keep the smallest plantCol and return GetTopPlantAt(col,row,CATAPULT_ORDER).</summary>
    public static ActorInstance? FindCatapultTarget(ActorInstance actor, IActorHost host)
    {
        var plants = host.PlantInstances;
        ActorInstance? best = null;
        var bestCol = int.MaxValue;
        for (var i = 0; i < plants.Count; i++)
        {
            var p = plants[i];
            if (p is null || !p.IsPlant || !p.IsAlive || p.RemoveRequested || p.Row != actor.Row) continue;
            if (actor.X < p.X + 100f) continue;
            if (PlantStackRules.IsNotOnGround(p)) continue;
            if (PlantStackRules.IsSpiky(p)) continue; // 1051 Zombie.cpp 1502 !aPlant->IsSpiky()
            var col = PlantStackRules.CellColumn(p);
            if (col >= bestCol) continue;
            var top = PlantStackRules.GetTopPlantAt(plants, col, actor.Row, PlantPriority.CatapultOrder);
            if (top is null || !top.IsPlant || !top.IsAlive || PlantStackRules.IsNotOnGround(top)) continue;
            bestCol = col; best = top;
        }
        return best;
    }
    /// <summary>Zombie.cpp 1527-1556 ZombieCatapultFire. Range uses origin (X+113,Y-44),
    /// target plant X/Y (or X-300,0 when null); rangeX=originX-targetX-20 clamp40;
    /// vx=-rangeX/120, vy=0, vz=rangeY/120-7, accZ=.115. FOLEY_BASKETBALL -> 'basketball' cue.</summary>
    private void FireCatapult(ActorInstance actor, ActorInstance? target, ActorContext context)
    {
        var ox = actor.X + _originX; var oy = actor.Y + _originY;
        var tx = target?.X ?? actor.X - 300f; var ty = target?.Y ?? 0f;
        var rangeX = MathF.Max(40f, ox - tx - 20f);
        var rangeY = ty - oy;
        context.Cue("basketball");
        context.Host.SpawnLobbedProjectileRequest(actor, _projectile, ox, oy, actor.Row, -rangeX / 120f, 0f,
            rangeY / 120f - 7f, 0.115f, (DamageRangeFlags)13);
        context.Report(ActorEventType.Shot, target?.Handle ?? 0, 0, 0, 0, ox, oy);
    }
}
