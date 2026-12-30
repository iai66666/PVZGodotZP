using System;
using System.Collections.Generic;
using PVZGodotZP.Core;

namespace PVZGodotZP.Actors;

/// <summary>W5 Z_21 BUNGEE_ZOMBIE 5-1 slice (PvZ-Portable Zombie.cpp 304-342, 1090-1400, 7384-7449).
/// Component owns target column/plant, altitude dive/rise, BungeeDropZombie landing/carrying,
/// stealing/lifting plant, death cleanup. Phases use the source ZombiePhase numbers 4..10.
/// The full umbrella interaction and 5-5 BungeeBlitz mode are out of this milestone.</summary>
public sealed class BungeeComponent : IActorComponent
{
    public const int Diving = 4;
    public const int DivingScreaming = 5;
    public const int AtBottom = 6;
    public const int Grabbing = 7;
    public const int Rising = 8;
    public const int HitOuchy = 9;
    public const int Cutscene = 10;
    public const int NotOnBungee = 0;
    public const int GettingGrabbed = 1;
    public const int RisingWithBungee = 2;
    private readonly float _initialAltitude;
    private readonly int _altitudeJitterMax;
    private readonly float _diveStep;
    private readonly float _screamAltitude;
    private readonly float _landingThreshold;
    private readonly float _grassstepAltitude;
    private readonly float _risingStep;
    private readonly float _risingExitAltitude;
    private readonly int _atBottomTicks;
    private readonly int _grabTicks;
    private readonly int _cutsceneTicks;
    // R62: Reanimator frame counts/rates for the four Bungee clips. One source 100Hz update
    // advances mAnimTime by .01*rate/frameCount; Zombie::ApplyAnimRate halves rate while
    // ChilledTicks>0 (24->12 idle/drop/grab, 36->18 raise). _grabTicks=63 remains only the
    // warm reference from the source loop duration; Grabbing exits on mAnimTime>=1 (mLoopCount).
    private const int DropFrames = 9;
    private const int RaiseFrames = 13;
    private const int IdleFrames = 20;
    private const int GrabFrames = 15;
    // R64 REVIEW7-MECH-01: source Reanimator.h has `float mAnimTime;` and
    // `constexpr const double SECONDS_PER_UPDATE = 0.01f;` (whose double value is
    // 0.009999999776482582). Every update is therefore
    //   mAnimTime = (float)((double)mAnimTime + (double)0.01f * mAnimRate / frames).
    // Accumulating exact decimal doubles changes the mixed warm→chilled threshold at k=50..62
    // by one tick. Keep every addition in float, with the rate rounded to float first.
    private const float SecondsPerUpdate = 0.01f;
    private const float AnimBaseRate = 24f;
    private const float DropRate = 24f;
    private const float IdleRate = 24f;
    private const float RaiseRate = 36f;
    private const float GrabRate = 24f;
    private static float AnimRate(ActorInstance a, float warmRate) => a.ChilledTicks > 0 ? warmRate * 0.5f : warmRate;
    private static float AdvanceAnim(ActorInstance a, float progress, float warmRate, int frames) =>
        (float)((double)progress + (double)SecondsPerUpdate * AnimRate(a, warmRate) / frames);
    // R66 REVIEW8-MECH-01 / Reanimator.cpp 433-447: REANIM_LOOP and LOOP_FULL_LAST_FRAME
    // advance as float then `while (mAnimTime >= 1.0f) { mLoopCount++; mAnimTime -= 1.0f; }`.
    // Keep the source add→compare→float-subtract path per update (not floor at presentation).
    private static float AdvanceLoopAnim(ActorInstance a, float progress, float warmRate, int frames)
    {
        var p = AdvanceAnim(a, progress, warmRate, frames);
        while (p >= 1.0f) p -= 1.0f;
        return p;
    }
    // ONCE_AND_HOLD never wraps: Reanimator.cpp 459-463 clamps mAnimTime to 1.0f when >=1.
    private static float AdvanceOnceAnim(ActorInstance a, float progress, float warmRate, int frames)
    {
        var p = AdvanceAnim(a, progress, warmRate, frames);
        return p >= 1.0f ? 1.0f : p;
    }

    public BungeeComponent(ComponentDefinition definition)
    {
        _initialAltitude = definition.GetFloat("initialAltitude", 3000f);
        _altitudeJitterMax = Math.Max(0, definition.GetInt("altitudeJitterMax", 150));
        _diveStep = definition.GetFloat("diveStep", 8f);
        _screamAltitude = definition.GetFloat("screamAltitude", 1500f);
        _landingThreshold = definition.GetFloat("landingThreshold", 40f);
        _grassstepAltitude = definition.GetFloat("grassstepAltitude", 2596f);
        _risingStep = definition.GetFloat("risingStep", 8f);
        _risingExitAltitude = definition.GetFloat("risingExitAltitude", 600f);
        _atBottomTicks = Math.Max(0, definition.GetInt("atBottomTicks", 300));
        _grabTicks = Math.Max(1, definition.GetInt("grabTicks", 63));
        _cutsceneTicks = Math.Max(0, definition.GetInt("cutsceneTicks", 200));
    }

    public string Type => "bungee";

    public void OnSpawn(ActorInstance actor, ActorContext context)
    {
        actor.ComponentOwnsWalk = true;
        actor.Variant = false; // Zombie.cpp 340: Bungee sets mVariant=false after the generic roll
        // Zombie::Initialize 240: generic PickRandomSpeed draws once before the type switch;
        // Bungee 307/309 then pins mVelX=0 and sets mAnimFrames=4.
        var lo = actor.Definition.SpeedMin;
        var hi = MathF.Max(lo, actor.Definition.SpeedMax);
        var rolledSpeed = hi > lo ? lo + (float)context.Rng.NextFloatRange(hi - lo) : lo;
        actor.Speed = 0f;
        actor.AnimTicksPerFrame = rolledSpeed < 0.3f ? 12 : 15;
        // 308: mAltitude = 3000 + RandRangeInt(0,150) (always drawn, preview included).
        actor.Altitude = _initialAltitude + context.Rng.NextBelow(_altitudeJitterMax + 1);
        actor.BungeeTargetCol = -1;
        actor.BungeeTargetPlantHandle = 0;
        actor.BungeeRelatedHandle = 0;
        actor.BungeeAnimElapsed = 0;
        actor.BungeeDropImmune = false;
        actor.OnBungeeState = NotOnBungee;
        if (actor.IsPreview)
        {
            // 322-325: off-board Bungee phase CUTSCENE, mPhaseCounter = RandRangeInt(0,200).
            actor.BungeePhase = Cutscene;
            actor.StateTimer = context.Rng.NextBelow(_cutsceneTicks + 1);
            // R52 source Zombie.cpp 1389-1395 CUTSCENE: altitude is the sine curve over
            // mPhaseCounter 200..0 (40 -> 0 -> 40; source formula evaluates the full sin wave).
            actor.Altitude = CutsceneAltitudeFor(actor.StateTimer);
            return;
        }
        PickBungeeZombieTarget(actor, context);
        if (actor.RemoveRequested || !actor.IsAlive)
            return;
        actor.BungeePhase = Diving; // 320
        actor.StateTimer = 0;
    }

    private static bool MakesSun(ActorInstance plant) =>
        plant.Definition.HasComponent("sunProducer");

    private static bool BungeeTargetExcluded(ActorInstance plant) =>
        plant.Definition.HasComponent("graveconsume") ||
        plant.Definition.HasComponent("cobCannon"); // R148: data-driven, legacyId is COB_CANNON (was stale COBCANNON)

    private static bool BungeeIsTargetingCell(IActorHost host, int column, int row)
    {
        var zombies = host.ZombieInstances;
        for (var i = 0; i < zombies.Count; i++)
        {
            var z = zombies[i];
            if (z is null || !z.IsZombie || !z.IsAlive) continue;
            if (z.IsBungeeZombie && z.Row == row && z.BungeeTargetCol == column) return true;
        }
        return false;
    }

    private static int CountBungeesTargetingSunFlowers(IActorHost host)
    {
        var count = 0;
        var zombies = host.ZombieInstances;
        var plants = host.PlantInstances;
        for (var i = 0; i < zombies.Count; i++)
        {
            var z = zombies[i];
            if (z is null || !z.IsZombie || !z.IsAlive || !z.IsBungeeZombie || z.BungeeTargetCol < 0) continue;
            var top = PlantStackRules.GetTopPlantAt(plants, z.BungeeTargetCol, z.Row, PlantPriority.BungeeOrder);
            if (top is not null && MakesSun(top)) count++;
        }
        return count;
    }

    /// <summary>Zombie::PickBungeeZombieTarget 1090-1151. onlyColumn = -1 picks any column
    /// (Zombie::Initialize 313); BossBungeeSpawn 9944 passes mTargetCol+i so the weighted pick
    /// is restricted to that column and sets mTargetCol/mRow/mPosX/mPosY together.</summary>
    public static void PickBungeeZombieTarget(ActorInstance actor, ActorContext context, int onlyColumn = -1)
    {
        var host = context.Host;
        var plants = host.PlantInstances;
        var sunFlowers = 0;
        for (var i = 0; i < plants.Count; i++)
            if (plants[i] is { IsPlant: true, IsAlive: true } p && MakesSun(p)) sunFlowers++;
        // 1093-1096: when all remaining sun flowers are already targeted, stop allowing them.
        var allowSunFlower = CountBungeesTargetingSunFlowers(host) != sunFlowers - 1;
        var picks = new List<(int X, int Y, int Weight)>(45);
        for (var x = 0; x < BoardGeometry.Columns; x++)
        {
            if (onlyColumn >= 0 && x != onlyColumn) continue;
            for (var y = 0; y < host.RowCount; y++)
            {
                if (host.HasGraveStoneAt(x, y)) continue;
                if (BoardGeometry.PlantRowFor(host.Terrain, y) == PlantRowType.Dirt) continue;
                var weight = 1;
                var plant = PlantStackRules.GetTopPlantAt(plants, x, y, PlantPriority.BungeeOrder);
                if (plant is not null)
                {
                    if (!allowSunFlower && MakesSun(plant)) continue;
                    if (BungeeTargetExcluded(plant)) continue;
                    weight = 10000; // 1126
                }
                if (BungeeIsTargetingCell(host, x, y)) continue;
                picks.Add((x, y, weight));
            }
        }
        if (picks.Count == 0)
        {
            // 1140-1144: no pickable cell -> DieNoLoot. (No umbrella/lily special cells exist here.)
            ActorSimulation.DieNoLoot(actor, host);
            return;
        }
        var total = 0;
        for (var i = 0; i < picks.Count; i++) total += picks[i].Weight;
        // PvzpPickFromWeightedGridArray 153-178: Rand(totalWeight), then subtract in order.
        var roll = context.Rng.NextBelow(total);
        var picked = picks[^1];
        for (var i = 0; i < picks.Count; i++)
        {
            roll -= picks[i].Weight;
            if (roll < 0) { picked = picks[i]; break; }
        }
        // 1147-1150: mTargetCol, SetRow, mPosX=GridToPixelX, mPosY=GetPosYBasedOnRow.
        actor.BungeeTargetCol = picked.X;
        actor.Row = picked.Y;
        actor.X = BoardGeometry.GridToPixelX(picked.X);
        actor.Y = host.GetZombieRowY(actor.X, picked.Y);
    }

    /// <summary>R52 Zombie.cpp 1389-1395: PvzpAnimateCurve(200,0,counter,40,0,CURVE_SIN_WAVE),
    /// int scale. mPhaseCounter is decremented only while not immobilized (4347-4350).</summary>
    public static float CutsceneAltitudeFor(int phaseCounter)
    {
        if (phaseCounter >= 200 || phaseCounter <= 0) return 40f;
        var t = (200f - phaseCounter) / 200f;
        var v = (0f - 40f) * MathF.Sin(2f * MathF.PI * t) + 40f;
        return MathF.Round(v, MidpointRounding.AwayFromZero);
    }

    /// <summary>R52 off-board preview update: source Zombie::Update still runs for IsOnBoard()
    /// false previews (4311-4375): mPhaseCounter--, UpdateZombieBungee CUTSCENE altitude curve,
    /// Animate() advances anim_drop loop. Driven by the 100 Hz LevelRuntime.Step, not wall-clock.</summary>
    public void TickPreview(ActorInstance actor)
    {
        if (!actor.IsPreview || !actor.IsAlive || actor.BungeePhase != Cutscene || actor.IceTrapTicks > 0)
            return;
        if (actor.StateTimer > 0) actor.StateTimer--;
        actor.BungeeAnimElapsed++;
        actor.BungeeAnimProgress = AdvanceLoopAnim(actor, actor.BungeeAnimProgress, DropRate, DropFrames);
        actor.Altitude = CutsceneAltitudeFor(actor.StateTimer);
        if (actor.StateTimer <= 0) actor.StateTimer = 200;
    }

    public void Tick(ActorInstance actor, ActorContext context)
    {
        if (actor.IsPreview || !actor.IsAlive)
            return;
        // R52 Zombie.cpp 1341-1343 UpdateZombieBungee: IsDeadOrDying() || IsImmobilizied()
        // returns before phase work; 4347-4350 also guards the mPhaseCounter decrement. IceTrap
        // counter itself is still decremented by the shared ActorSimulation Step top.
        if (actor.Immobilized)
            return;
        if (actor.StateTimer > 0)
            actor.StateTimer--; // 4347-4350 mPhaseCounter-- before UpdateZombieBungee
        // R62: mPhaseCounter (StateTimer) is NOT chilled; mAnimTime is. Each non-frozen tick
        // completes the preceding source UpdateReanim advance and applies the current update
        // at the chilled-adjusted rate. BungeeAnimElapsed stays the raw tick counter used by
        // existing presentation/regression probes; BungeeAnimProgress is the real anim clock.
        actor.BungeeAnimElapsed++;
        switch (actor.BungeePhase)
        {
            case Diving:
            case DivingScreaming:
                actor.BungeeAnimProgress = actor.BungeeRelatedHandle != 0
                    ? AdvanceOnceAnim(actor, actor.BungeeAnimProgress, RaiseRate, RaiseFrames)
                    : AdvanceLoopAnim(actor, actor.BungeeAnimProgress, DropRate, DropFrames);
                StepDiving(actor, context);
                if (actor.BungeePhase == AtBottom)
                {
                    // PlayZombieReanim(idle,blend5): reset mAnimTime=0, then mAnimTime=0.5, then
                    // this tick's UpdateReanim advances once at the current chilled rate.
                    actor.BungeeAnimProgress = AdvanceLoopAnim(actor, 0.5f, IdleRate, IdleFrames);
                }
                else if (actor.BungeePhase == Rising)
                {
                    // Cargo release plays anim_raise from 0 (Zombie.cpp 1260). The umbrella
                    // bounce (BungeeHitUmbrella) does NOT PlayZombieReanim: the anim_drop loop
                    // advance above is this tick's only update (GOTY 1051 1233-1245).
                    if (!actor.BungeeHitUmbrella)
                        actor.BungeeAnimProgress = AdvanceOnceAnim(actor, 0f, RaiseRate, RaiseFrames);
                }
                break;
            case AtBottom:
                if (actor.StateTimer <= 0)
                {
                    StealTarget(actor, context);
                    actor.BungeePhase = Grabbing;
                    actor.BungeeAnimElapsed = 0; // setter also clears progress
                    actor.BungeeAnimProgress = AdvanceOnceAnim(actor, 0f, GrabRate, GrabFrames); // same-tick UpdateReanim entry advance
                }
                else actor.BungeeAnimProgress = AdvanceLoopAnim(actor, actor.BungeeAnimProgress, IdleRate, IdleFrames);
                break;
            case Grabbing:
                // Source Zombie.cpp 1365-1372: exit when aBodyReanim->mLoopCount > 0. The
                // UpdateZombieBungee check runs BEFORE this tick's UpdateReanim, so it sees the
                // mAnimTime accumulated through previous ticks. Normal: 63*.016=1.008 -> T63;
                // chilled: 125*.008=1.0 -> T125. No fixed _grabTicks exit for chilled zombies.
                if (actor.BungeeAnimProgress >= 1.0f)
                {
                    LiftTarget(actor, context);
                    actor.BungeePhase = Rising;
                    actor.BungeeAnimElapsed = 0; // setter clears progress
                    actor.BungeeAnimProgress = AdvanceOnceAnim(actor, 0f, RaiseRate, RaiseFrames); // anim_raise starts this tick
                }
                else actor.BungeeAnimProgress = AdvanceOnceAnim(actor, actor.BungeeAnimProgress, GrabRate, GrabFrames);
                break;
            case Rising:
                if (actor.BungeeHitUmbrella)
                    actor.BungeeAnimProgress = AdvanceLoopAnim(actor, actor.BungeeAnimProgress, DropRate, DropFrames);
                else
                    actor.BungeeAnimProgress = AdvanceOnceAnim(actor, actor.BungeeAnimProgress, RaiseRate, RaiseFrames);
                actor.Altitude += _risingStep;
                if (actor.Altitude >= _risingExitAltitude)
                    ActorSimulation.DieNoLoot(actor, context.Host);
                break;
            case HitOuchy:
                actor.BungeeAnimProgress = AdvanceOnceAnim(actor, actor.BungeeAnimProgress, RaiseRate, RaiseFrames);
                if (actor.StateTimer <= 0)
                    ActorSimulation.DieWithLoot(actor, context.Host);
                break;
            case Cutscene:
                actor.BungeeAnimProgress = AdvanceLoopAnim(actor, actor.BungeeAnimProgress, DropRate, DropFrames);
                actor.Altitude = 40f; // previews are AI-disabled; no on-board actor enters CUTSCENE
                if (actor.StateTimer <= 0) actor.StateTimer = _cutsceneTicks;
                break;
        }
    }

    private void StepDiving(ActorInstance actor, ActorContext context)
    {
        var oldAltitude = actor.Altitude;
        actor.Altitude -= _diveStep;
        // 1350-1353: grassstep when the target marker reaches 3000-404 and there is no cargo.
        if (actor.BungeePhase == Diving && actor.Altitude <= _grassstepAltitude &&
            oldAltitude > _grassstepAltitude && actor.BungeeRelatedHandle == 0)
            context.Cue("grassstep");
        Landing(actor, context); // 1355
    }

    private void Landing(ActorInstance actor, ActorContext context)
    {
        // 1051 Zombie.cpp 1224-1228: diving scream below 1500 only when !IsFinalBossLevel().
        // The final Boss's own BossBungeeAttack (1051 line 9925) still plays the single scream at
        // attack start; the three summoned Bungees do not also emit this landing scream.
        if (actor.BungeePhase == Diving && actor.Altitude < _screamAltitude && !context.Host.IsFinalBossLevel)
        {
            // 1296 PlayFoley(FOLEY_BUNGEE_SCREAM): shared board RNG pitch/candidate draw. The
            // three source samples are installed in startup_slice/sounds (R50).
            context.Cue("bungee_scream");
            actor.BungeePhase = DivingScreaming;
        }
        if (actor.Altitude > _landingThreshold) return;
        // W5 M7 Zombie.cpp 1303-1316: within altitude<=40, FindUmbrellaPlant(targetCol,row).
        // Any live in-range umbrella bounces the Bungee: DoSpecial (if not already
        // triggered/reflecting), SOUND_BOING, phase RISING, hitUmbrella flag, TOP render layer.
        var umbrella = UmbrellaComponent.FindUmbrellaPlant(context.Host.PlantInstances, actor.BungeeTargetCol, actor.Row);
        if (umbrella is not null)
        {
            // 1051 BungeeLanding 1236-1237: PlaySample(SOUND_BOING) THEN
            // PlayFoley(FOLEY_UMBRELLA) (Foley row 73: throw2.ogg pitchRange2, shared RNG).
            context.Cue("boing");
            context.Cue("umbrella");
            umbrella.GetComponent<UmbrellaComponent>()?.TryTrigger(umbrella);
            actor.BungeePhase = Rising;
            actor.BungeeHitUmbrella = true;
            actor.BungeeProjectileLayer = true;
            // GOTY 1051 BungeeLanding 1233-1245: the umbrella branch does NOT call
            // PlayZombieReanim - the Diving anim_drop loop (frames 20..28, incl. body/shirt
            // coat tracks) keeps playing while the Bungee rises. Do not reset the animation
            // clock or switch to anim_raise here.
            return;
        }
        if (actor.Altitude > 0f) return;
        actor.Altitude = 0f;
        var dropped = actor.BungeeRelatedHandle != 0 ? context.Host.FindActor(actor.BungeeRelatedHandle) : null;
        if (dropped is { IsZombie: true, IsAlive: true } cargo)
        {
            // 1322-1331: release cargo -> HEIGHT_ZOMBIE_NORMAL, StartWalkAnim(0), rising.
            cargo.BungeeDropImmune = false;
            cargo.Phase = ActorPhase.Walking;
            cargo.GetComponent<WalkerComponent>()?.StartWalkAfterBungeeDrop(cargo, context.Host);
            actor.BungeeRelatedHandle = 0;
            actor.BungeePhase = Rising;
            actor.BungeeAnimElapsed = 0;
        }
        else
        {
            // 1332-1338: otherwise wait at the bottom, 300 ticks then grab.
            actor.BungeePhase = AtBottom;
            actor.StateTimer = _atBottomTicks;
            actor.BungeeAnimElapsed = 0;
        }
    }

    private static void StealTarget(ActorInstance actor, ActorContext context)
    {
        // 1234-1250: GetTopPlantAt(BUNGEE_ORDER); only a valid, not-NotOnGround plant whose
        // type is not COBCANNON/GRAVEBUSTER (BungeeTargetExcluded) reaches the inner branch
        // that writes mTargetPlantID and mRenderOrder=RENDER_LAYER_PROJECTILE (1247).
        // Empty target cells / held plants / excluded types leave the carrier at the initial
        // GRAVE_STONE+7 layer (Zombie.cpp 336-337,898).
        var top = PlantStackRules.GetTopPlantAt(context.Host.PlantInstances, actor.BungeeTargetCol,
            actor.Row, PlantPriority.BungeeOrder);
        if (top is null || PlantStackRules.IsNotOnGround(top)) return;
        if (BungeeTargetExcluded(top)) return;
        actor.BungeeProjectileLayer = true;
        actor.BungeeTargetPlantHandle = top.Handle;
        top.OnBungeeState = GettingGrabbed;
        top.BungeeCarrierHandle = actor.Handle;
    }

    private static void LiftTarget(ActorInstance actor, ActorContext context)
    {
        // 1252-1290: plant state RISING_WITH_BUNGEE, FOLEY_FLOOP, reanim rate 0.1.
        var plant = actor.BungeeTargetPlantHandle != 0
            ? context.Host.FindActor(actor.BungeeTargetPlantHandle) : null;
        if (plant is not { IsPlant: true }) return;
        plant.OnBungeeState = RisingWithBungee;
        context.Cue("floop");
        plant.BodyAnimationRateFps = 0.1f;
        // Zombie::BungeeLiftTarget 1215-1218: I,Zombie drops the sunflower's remaining sun
        // when the target starts rising with the bungee (mPlantHealth/40+1 at X+5*i,Y).
        context.Host.IZombiePlantDropRemainingSun(plant);
    }

    /// <summary>R52 source Zombie::BungeeDropPlant (7384-7402), called by ApplyBurn 8692 before
    /// the phase checks. Only GRABBING acts: reset GETTING_GRABBED back to NOT_ON_BUNGEE and
    /// clear the target relation. RISING stays held and is killed later by BungeeDie/cleanup.</summary>
    public static void DropPlantOnBurn(ActorInstance actor, IActorHost host)
    {
        if (actor is null || !actor.IsBungeeZombie || actor.BungeePhase != Grabbing)
            return;
        var plant = actor.BungeeTargetPlantHandle != 0 ? host.FindActor(actor.BungeeTargetPlantHandle) : null;
        if (plant is null) return;
        if (plant.OnBungeeState == GettingGrabbed) plant.OnBungeeState = NotOnBungee;
        else if (plant.OnBungeeState == RisingWithBungee) ActorSimulation.ApplyDamage(plant, 1_000_000, DamageKind.Chomp, host);
        plant.BungeeCarrierHandle = 0;
        actor.BungeeTargetPlantHandle = 0;
    }

    /// <summary>BungeeDie (7405-7424): phase GRABBING releases a grabbed plant; otherwise a
    /// target still attached while RISING_WITH_BUNGEE is killed. A carried airdrop zombie dies
    /// without loot. Idempotent via BungeeCleanupDone.</summary>
    public static void CleanupOnDeath(ActorInstance actor, IActorHost host)
    {
        if (actor is null || !actor.IsZombie || !actor.IsBungeeZombie || actor.BungeeCleanupDone)
            return;
        actor.BungeeCleanupDone = true;
        var plant = actor.BungeeTargetPlantHandle != 0 ? host.FindActor(actor.BungeeTargetPlantHandle) : null;
        if (actor.BungeePhase == Grabbing && plant is { IsPlant: true, IsAlive: true })
        {
            if (plant.OnBungeeState == GettingGrabbed) plant.OnBungeeState = NotOnBungee;
            plant.BungeeCarrierHandle = 0;
            plant = null; // BungeeDropPlant nulls mTargetPlantID for the GRABBING branch
        }
        if (plant is { IsPlant: true, IsAlive: true } && plant.OnBungeeState == RisingWithBungee)
        {
            plant.OnBungeeState = NotOnBungee;
            plant.BungeeCarrierHandle = 0;
            ActorSimulation.ApplyDamage(plant, 1_000_000, DamageKind.Chomp, host);
        }
        var dropped = actor.BungeeRelatedHandle != 0 ? host.FindActor(actor.BungeeRelatedHandle) : null;
        if (dropped is { IsZombie: true, IsAlive: true })
            ActorSimulation.DieNoLoot(dropped, host);
    }

    /// <summary>BungeeDropZombie (Zombie.cpp 1153-1168): carrier gets target col/row + relation,
    /// dropped zombie is positioned at carrier X-15 and becomes HEIGHT_GETTING_BUNGEE_DROPPED.
    /// Called by LevelRuntime.SpawnZombiesFromSky after both AddZombie initializations complete.</summary>
    public static void BungeeDropZombie(ActorInstance carrier, ActorInstance dropped, int gridX, int gridY, IActorHost host)
    {
        carrier.ComponentOwnsWalk = true;
        // R164: BungeeDropZombie 1156 SetRow(theGridY) -> SetRow rewrites mRenderOrder to
        // MakeRenderOrder(ZOMBIE,row,4) (8183-8189); the airdrop carrier leaves the init
        // GRAVE_STONE+7 layer and draws at the ordinary zombie body layer from here on.
        carrier.BungeeAirdropLayer = true;
        carrier.BungeeTargetCol = gridX;
        carrier.Row = gridY;
        carrier.X = BoardGeometry.GridToPixelX(gridX);
        carrier.Y = host.GetZombieRowY(carrier.X, gridY);
        carrier.BungeeRelatedHandle = dropped.Handle;
        dropped.BungeeCarrierHandle = carrier.Handle;
        carrier.BungeePhase = Diving;
        carrier.BungeeAnimElapsed = 0;
        dropped.X = carrier.X - 15f;
        dropped.Row = gridY;
        // R52 source 1164: `theDroppedZombie->mPosY = GetPosYBasedOnRow(theGridY)` is the
        // CARRIER's member call (Zombie.cpp 8006-8020 samples mPosX+40 of `this`). Use the
        // carrier's already computed Y, not dropped.X's lower roof slope (col4 differed 3.75px).
        dropped.Y = carrier.Y;
        dropped.BungeeDropImmune = true;
        dropped.Phase = ActorPhase.Idle;
        dropped.ComponentOwnsWalk = false;
        dropped.WalkBlocked = true;
    }
}
