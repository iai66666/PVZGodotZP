using System;
using PVZGodotZP.Core;

namespace PVZGodotZP.Actors;

/// <summary>R163 GARGANTUAR Z_24 / REDEYE Z_33 (Zombie.cpp 416-459, 2085-2291).
/// Normal movement: shared WalkerComponent gait (AdvanceGargantuarGait) so anim_walk and
/// _ground step advance exactly like every walker; the phase checks below run before that
/// gait, mirroring UpdateActions(UpdateZombieGargantuar) -> UpdateZombiePosition order.
/// Throwing: HasObject &amp;&amp; Health &lt; MaxHealth/2 &amp;&amp; X-360&gt;40 -> State 69,
/// anim_throw @24fps once; at .74 hide Imp/whiterope (presentation, HasObject=false) and
/// spawn Imp at X-133, Altitude 88, state 71, velX 3, velZ=.5*(distance/velX)*gravity;
/// roof distance -=180 min -140; non-roof min 40; &gt;140 subtract RandFloat(0..100).
/// Smashing (1051 non-FIX UpdateZombieGargantuar 2218-2248): doSmash = FindPlantTarget(CHEW)
/// first, else I,Zombie IZombieGetBrainTarget(this) -> State70 anim_smash @16fps once; at .64
/// SquishAllInSquare(CHEW) (bridge owns Spikerock 20 self damage / 50 rock damage), then
/// I,Zombie IZombieSquishBrain at the same timed event (2114-2121), then FOLEY_THUMP +
/// ShakeBoard(0,3) unconditionally (2124-2125); blend 20 back to the walking gait. The .64
/// block is guarded by _fired, which every smash entry (plant OR IZ brain) resets to false.
/// v1.2.3: the IZ runtime used to set PHASE_SMASHING directly, leaving _fired=true from an
/// earlier plant smash/throw so the brain smash lost its thump+shake; the brain paths now go
/// through the same component entry/timed event via IActorHost IZombieGargantuar* hooks.
/// R164: PVZP_DO_FIX_BUGS is NOT defined for this port, so a
/// normal Gargantuar never attacks charmed zombies and a charmed one still smashes plants,
/// throwing a plain forward Imp at X-133 (never a charmed Imp at X+180).
/// Immobilized (ice/butter) returns before any phase logic; Chilled halves clip rate.</summary>
public sealed class GargantuarComponent : IActorComponent, IPreTickActorComponent
{
    public const int StateNormal = 0;
    public const int StateThrowing = 69;
    public const int StateSmashing = 70;
    private readonly float _smashAt; private readonly float _throwAt;
    private readonly float _smashStep; private readonly float _throwStep;
    private readonly string _impActorId; private readonly float _impGravity;
    private readonly int _poleDefaultLevelIndex;
    private bool _fired;
    public GargantuarComponent(ComponentDefinition definition, ActorDefinition actor, ActorCatalog catalog)
    {
        _ = actor; _ = catalog;
        _smashAt = definition.GetFloat("smashTime", 0.64f);
        _throwAt = definition.GetFloat("throwTime", 0.74f);
        _smashStep = definition.GetFloat("smashRateFps", 16f) / (definition.GetFloat("smashFrames", 33f) * 100f);
        _throwStep = definition.GetFloat("throwRateFps", 24f) / (definition.GetFloat("throwFrames", 34f) * 100f);
        _impActorId = definition.GetString("impActorId", "Z_25");
        _impGravity = definition.GetFloat("impGravity", 0.05f);
        _poleDefaultLevelIndex = definition.GetInt("poleDefaultLevelIndex", 48);
    }
    public string Type => "gargantuar";

    public void OnSpawn(ActorInstance actor, ActorContext context)
    {
        actor.State = StateNormal; actor.HasObject = true; actor.GargantuarAnimationTime = 0f; actor.ComponentOwnsWalk = false; _fired = false;
        actor.Variant = false; // Zombie.cpp 427 mVariant=false (generic Rand(5) roll already consumed by Spawn)
        // ZombieInitialize 431-450: int aPoleHit = Rand(100) is drawn unconditionally (even
        // previews and level 48, where the variant stays 0). var default version: null = pole.
        var roll = context.Host.Rng.NextBelow(100);
        var spec = actor.Definition.GargantuarAppearance;
        var variant = -1;
        if (spec is not null && !actor.IsPreview && context.Host.OriginalLevelIndex != _poleDefaultLevelIndex)
        {
            for (var i = 0; i < spec.HeldVariants.Count; i++)
            {
                if (roll < spec.HeldVariants[i].RollBelow) { variant = i; break; }
            }
        }
        actor.GargantuarPoleVariant = variant;
    }

    public void PreTick(ActorInstance actor, ActorContext context)
    { _ = context; actor.ComponentOwnsWalk = actor.State is StateSmashing or StateThrowing; }

    public void Tick(ActorInstance actor, ActorContext context)
    {
        if (actor.IsPreview || !actor.AiEnabled || !actor.IsAlive) return;
        if (actor.Phase is ActorPhase.Dying or ActorPhase.Dead || actor.Immobilized) return;
        if (actor.State == StateNormal)
        {
            // UpdateZombieGargantuar 2227-2290 runs before UpdateZombiePosition; the tick that
            // enters a phase does not walk (ZombieNotWalking includes both phases).
            if (actor.HasObject && actor.Health < actor.MaxHealth / 2 && actor.X - 360f > 40f)
            { actor.State = StateThrowing; actor.GargantuarAnimationTime = 0f; actor.ComponentOwnsWalk = true; _fired = false; return; }
            // R164: original #else path — there is no mind-controlled zombie branch. A
            // Gargantuar only ever tests FindPlantTarget(CHEW) here, so it never attacks
            // charmed zombies (normal or charmed Gargantuar both smash plants only).
            if (context.Host.TryGetPlantTarget(actor, out _) ||
                context.Host.IZombieGargantuarBrainInReach(actor))
            {
                actor.State = StateSmashing; actor.GargantuarAnimationTime = 0f; actor.ComponentOwnsWalk = true; _fired = false;
                // v1.0.12 1051 Zombie.cpp 2246: entering the smash clip plays FOLEY_LOW_GROAN
                // (plant or IZ brain doSmash, exactly once per smash entry).
                context.Host.PlayCue("zombie_low_groan");
                return;
            }
            actor.GetComponent<WalkerComponent>()?.AdvanceGargantuarGait(actor);
            return;
        }
        if (actor.State == StateSmashing)
        {
            actor.WalkDeltaX = 0f;
            actor.GargantuarAnimationTime = Math.Min(1f, actor.GargantuarAnimationTime + _smashStep * (actor.ChilledTicks > 0 ? 0.5f : 1f));
            if (!_fired && actor.GargantuarAnimationTime >= _smashAt)
            {
                _fired = true;
                // R164: original 2104-2121 (PVZP_DO_FIX_BUGS not defined): the smash timed
                // event always re-queries FindPlantTarget(CHEW) → SquishAllInSquare(plants).
                if (context.Host.TryGetPlantTarget(actor, out var food))
                {
                    ActorInstance? foodActor = null;
                    foreach (var p in context.Host.PlantInstances) if (p.Handle == food.Handle) { foodActor = p; break; }
                    var col = foodActor is not null ? PlantStackRules.CellColumn(foodActor) : BoardGeometry.PixelToGridX((int)food.X);
                    // Host's SquishAllInSquare(CHEW) (1051 Zombie.cpp 2089-2097): when the
                    // selected target is a Spikerock, the host applies the 20 Gargantuar self
                    // damage + SpikeRockTakeDamage(50) and squishes the rest of the cell ONLY if
                    // that rock died; for any other target it squishes the cell (Spikerock
                    // itself is never Squished by SquishAllInSquare 6496).
                    context.Host.SquishPlantsInCellRequest(actor, col, actor.Row, (int)food.Handle);
                }
                // v1.2.3 1051 Zombie.cpp 2114-2121: I,Zombie IZombieGetBrainTarget(this) ->
                // IZombieSquishBrain(brain), at the same .64 timed event as the plant squish and
                // BEFORE FOLEY_THUMP/ShakeBoard (2124-2125). No brain target -> no squish cue,
                // but thump+shake still run unconditionally below.
                context.Host.IZombieGargantuarSquishBrainTimedEvent(actor);
                context.Host.PlayCue("thump");
                context.ScreenShake(0, 3, 12);
            }
            if (actor.GargantuarAnimationTime >= 1f)
            {
                actor.State = StateNormal; actor.GargantuarAnimationTime = 0f; actor.ComponentOwnsWalk = false;
                actor.GetComponent<WalkerComponent>()?.StartWalkAnim(actor, context.Host, 20);
            }
            return;
        }
        if (actor.State == StateThrowing)
        {
            actor.WalkDeltaX = 0f;
            actor.GargantuarAnimationTime = Math.Min(1f, actor.GargantuarAnimationTime + _throwStep * (actor.ChilledTicks > 0 ? 0.5f : 1f));
            if (!_fired && actor.GargantuarAnimationTime >= _throwAt)
            {
                _fired = true; actor.HasObject = false;
                // v1.0.12 1051 Zombie.cpp 2146: FOLEY_SWING at the .74 throw release, before AddZombie.
                context.Host.PlayCue("swing");
                var distance = actor.X - 360f;
                if (context.Host.Terrain == TerrainKind.Roof)
                { distance -= 180f; if (distance < -140f) distance = -140f; }
                else if (distance < 40f) distance = 40f;
                if (distance > 140f) distance -= (float)context.Rng.NextFloatRange(100f);
                var handle = context.Host.SpawnSummonedZombie(actor, _impActorId, actor.Row, actor.X - 133f, 0);
                var imp = context.Host.FindActor(handle);
                if (imp is { IsZombie: true, IsAlive: true })
                {
                    var throwVelocityX = 3f;
                    // R164: original #else (2198-2214, PVZP_DO_FIX_BUGS not defined): a charmed
                    // Gargantuar still throws a plain Imp at X-133 with velX=3 (never charmed).
                    // v1.2.2: 1051 Zombie.cpp 2168 aZombieImp->mPosY = this->GetPosYBasedOnRow(mRow):
                    // the Gargantuar's own mPosX+40 and RowYOffset (not the lagging actor.Y, and
                    // not the Imp's offset).
                    imp.X = actor.X - 133f; imp.Y = context.Host.GetZombieRowY(actor.X, actor.Row) + actor.RowYOffset; imp.Row = actor.Row;
                    imp.Altitude = 88f; imp.State = ImpComponent.StateThrown; imp.HasObject = false; imp.ComponentOwnsWalk = true;
                    imp.ChilledTicks = actor.ChilledTicks;
                    imp.ShadowAddsAltitude = true;
                    imp.ImpVelocityX = throwVelocityX;
                    imp.ImpVelocityZ = 0.5f * (distance / throwVelocityX) * _impGravity;
                    imp.ImpLandingAnimationTime = 0f; imp.ImpThrownAnimationTicks = 0;
                    imp.Phase = ActorPhase.Walking;
                    // v1.0.12 1051 Zombie.cpp 2196: FOLEY_IMP after the Imp is fully placed.
                    context.Host.PlayCue("zombie_imp");
                }
            }
            if (actor.GargantuarAnimationTime >= 1f)
            {
                actor.State = StateNormal; actor.GargantuarAnimationTime = 0f; actor.ComponentOwnsWalk = false;
                actor.GetComponent<WalkerComponent>()?.StartWalkAnim(actor, context.Host, 20);
            }
        }
    }
}
