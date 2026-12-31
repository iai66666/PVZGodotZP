using System;
using System.Collections.Generic;
using PVZGodotZP.Core;

namespace PVZGodotZP.Actors;

/// <summary>
/// Original CutScene::PlaceAZombie 0x439140 second phase: after AddZombieInRow/Zombie::Initialize
/// returned, the preview slot position is resolved. The callback consumes any remaining
/// placement draws (street grid jitter) at that exact point on the shared host RNG.
/// Its returned (X,Y) is written to the actor State before Actor.Bind and before the Spawned
/// event, so every presentation value (Position, ZIndex, SpawnRequests, handle) derives from
/// the final jittered position, never from the pre-jitter spawn arguments (r46 / R45A-03).
/// </summary>
public delegate (float X, float Y) ActorPreviewPositionResolver(IActorHost host);

/// <summary>
/// Steps one actor instance. The scene bridge can call this from Actor.Tick; the
/// headless tests call it directly. No entity pool or scene object is referenced.
/// </summary>
public static partial class ActorSimulation
{
    public static ActorInstance Spawn(
        ActorCatalog catalog,
        ActorDefinition definition,
        long handle,
        float x,
        float y,
        int row,
        int column,
        bool aiEnabled,
        IActorHost host,
        bool isPreview = false,
        bool rollInitializeSpawnX = false,
        bool isFlagWave = false,
        ActorPreviewPositionResolver? previewPosition = null,
        long relatedLeaderHandle = 0,
        int summonSlot = -1,
        float zombieScale = 1f,
        int zombieHealthDivisor = 1,
        float groanPitchMin = 0f,
        float groanPitchMax = 0f,
        int bodyHealthOverride = 0,
        bool previewPoolAppearance = false)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(definition);
        ArgumentNullException.ThrowIfNull(host);

        var actor = new ActorInstance();
        actor.Initialize(definition, handle, x, y, row, column, aiEnabled, isPreview);
        // v1.0.21 ZomBotany 2 forced pool ducky preview substitution (read by OnBound).
        actor.PreviewPoolWaterAppearance = previewPoolAppearance;
        // v1.0.21 Final Boss challenge: replace the body pool BEFORE any component OnSpawn reads it.
        if (actor.IsZombie && bodyHealthOverride > 0)
            actor.ApplyBodyHealthOverride(bodyHealthOverride);
        actor.SimulationHost = host; // R83: synchronous FlowerPot reroll during RequestRemove
        // Relation fields must be visible to component OnSpawn (BackupDancerComponent enters
        // DANCER_RISING when the summoner passes its leader handle + slot).
        actor.RelatedLeaderHandle = relatedLeaderHandle;
        actor.SummonSlot = summonSlot;
        // r44 / R43A-01: the original wave path pins nothing: Zombie::Initialize rolls its own
        // mPosX on the shared RNG. Scripted/unit spawns pass an explicit final x, and off-board
        // previews keep their street-slot coordinates, so those actors stay pinned after the
        // original rolls (which are still consumed).
        actor.SpawnXIsPinned = !rollInitializeSpawnX || isPreview;
        var context = new ActorContext(actor, host);

        // Original order: Board::AddZombieInRow rolls !Rand(5) before ZombieInitialize;
        // PickRandomSpeed (walker OnSpawn) happens inside ZombieInitialize afterwards.
        // Board::AddZombieInRow rolls !Rand(5) only for the lead being added. Bobsled's three
        // followers are created inside ZombieInitialize(theParentZombie), which passes
        // theVariant=false (Zombie.cpp 524-568); they must not consume another Rand(5).
        var isBobsledFollower = definition.HasComponent("bobsled") && relatedLeaderHandle != 0;
        if (!isBobsledFollower && actor.IsZombie)
        {
            // v1.1.3 tongue/Variant: Board::AddZombieInRow 2682 ALWAYS rolls !Rand(5) before
            // ZombieInitialize for every zombie (the three Bobsled followers are the only ones
            // that pass aVariant=false, Board.cpp 2689). Types whose Initialize case forces
            // mVariant=false (22 types; actors.json appearance.variantChance 0) still consume
            // this draw — they just never show anim_tongue or use the BRAINS groan pool. So the
            // roll stays first in the Initialize RNG order before x (Rand(40)) and groan.
            var variantRoll = host.Rng.NextBelow(5) == 0;
            actor.Variant = variantRoll && definition.Appearance is { VariantChance: > 0f };
        }

        // Local Zombie::Initialize 0x522597..0x522798: mPosX = 780 + Rand(40) (+40 on a flag
        // wave). This draw sits on the SAME shared RNG as the variant roll above and the
        // groan / speed rolls below: variant Rand(5) -> x Rand(40) -> groan Rand(101).
        // LevelRuntime used to draw x before calling Spawn, which swapped the x and variant
        // tokens (R43A-02). Only real Initialize placements pass rollInitializeSpawnX; an
        // explicit x (scripted probe/test spawn) is pinned and consumes no generic x draw.
        if (rollInitializeSpawnX && actor.IsZombie)
        {
            var rolledX = ZombieSpawnRules.RollInitializeX(definition, host.Rng, isFlagWave);
            if (!isPreview)
                actor.X = rolledX;
        }
        // r119 Zombie::Initialize: mPosX is final before mPosY = Zombie::GetPosYBasedOnRow(row).
        // This is the one spawn authority for every on-board zombie, including pinned/test
        // spawns and X rolls. Previews use CutScene street-slot coordinates instead.
        if (actor.IsZombie && !isPreview && row >= 0)
            actor.Y = host.GetZombieRowY(actor.X, row);

        // Local Zombie::Initialize 0x5225dd..0x52265b: mGroanCounter = Rand(101) + 400.
        // One shared board/global RNG draw for every zombie (off-board previews draw it
        // in the original Initialize too), placed after the variant + placement rolls and
        // before the first PickRandomSpeed at 0x52279d (walker OnSpawn below).
        if (actor.IsZombie)
            actor.GroanCounter = ZombieAudioRules.RollInitialCounter(host.Rng);

        // Attach all components first so OnSpawn can look up siblings (walker -> vault).
        var created = new List<IActorComponent>(definition.Components.Count);
        foreach (var componentDefinition in definition.Components)
        {
            var component = ActorComponentFactory.Create(componentDefinition, definition, catalog);
            if (component is null)
                continue;
            created.Add(component);
            actor.AddComponent(component);
        }

        // r57 / R56-A01-A02: PlantInitialize 0x45db60 order, read from local EN
        // ghidra_r21_plantall.txt:837-866 / GOTY Plant.cpp:162-184: every in-play plant with a
        // body reanim first draws the generic body rate RandRangeFloat(10,15), then the generic
        // blink countdown 400 + Rand(400), BEFORE the component OnSpawn rolls (mLaunchCounter
        // 0x45de... / MakesSun, fuse reverse_explosion Foley, self-owned timers). Previews are
        // seed packets, not Plant objects: they draw none of these tokens.
        if (actor.IsPlant && !isPreview)
        {
            PlantAnimationRates.BeginPlantInitialize(actor, host.Rng);
            PlantBlinkRules.BeginPlantInitialize(actor, host.Rng);
            // r59 / R57-A04: PlantInitialize 0x45db60 lines 868-876 / GOTY Plant.cpp:187-188.
            // For a nocturnal plant on a day board SetSleeping(true) runs HERE, after the
            // body-rate/blink draws and BEFORE the launch/first-sun counter rolls in OnSpawn
            // and before the switch tail (rate/blink overrides, Puff/Sun jitter). Its two
            // shared floats are the REANIM_SLEEPING rate 6..8 and start time 0..0.9. Night
            // boards take no branch and keep their previous RNG stream exactly.
            PlantSleepRules.BeginPlantInitialize(actor, host);
        }

        foreach (var component in created)
            component.OnSpawn(actor, context);

        // r139: source ZombieInitialize order for Dolphin Rider: generic PickRandomSpeed (before),
        // LoadReanim StartWalkAnim's second roll + Rand(2) (walker OnSpawn), THEN the type branch's
        // PlayZombieReanim(anim_walkdolphin) + third PickRandomSpeed(.89..91). Defer that last
        // branch until every OnSpawn ran so the shared RNG stream matches the original.
        foreach (var component in created)
            if (component is IPostSpawnActorComponent postSpawn)
                postSpawn.AfterSpawn(actor, context);

        // Original Zombie::Initialize 876-883 (LittleTrouble): after every type/component
        // OnSpawn has filled health and armor pools, apply mScaleZombie=.5 and divide the four
        // health pools by 4. Health division is integer truncation; MaxHealth becomes health.
        // Groan pitch window is the original UpdatePlaying 4592-4595 RandRangeFloat(40,50).
        if (actor.IsZombie && (!float.IsFinite(zombieScale) || zombieScale <= 0f))
            throw new ArgumentOutOfRangeException(nameof(zombieScale));
        if (actor.IsZombie && (MathF.Abs(zombieScale - 1f) > 1e-6f || zombieHealthDivisor > 1))
            actor.ApplyRuntimeZombieScale(zombieScale, zombieHealthDivisor);
        if (actor.IsZombie)
        {
            actor.GroanPitchMin = groanPitchMin;
            actor.GroanPitchMax = groanPitchMax;
        }

        // r116 3-6 ZombieInitialize switch placement overwrite (ZAMBONI 800+Rand(10), BOBSLED
        // leader 880): after the generic x/groan/walker speed rolls, before the appearance cue.
        // The draw is consumed for every spawn; only an unpinned live actor takes the value.
        if (definition.PostInitializeSpawnX is { } postInitializeX)
        {
            var postRoll = definition.PostInitializeSpawnXRandomRange > 0
                ? host.Rng.NextBelow(definition.PostInitializeSpawnXRandomRange)
                : 0;
            if (!isPreview && !actor.SpawnXIsPinned)
                actor.X = postInitializeX + postRoll;
        }

        // PlantInitialize switch tail (after the launch-counter roll): pea-family body-rate
        // override RandRangeFloat(15,20) / Potato Mine fixed 12 / nut-family blink override
        // 1000 + Rand(1000). Data-driven from BodyRate + Blink; no generic draw here.
        if (actor.IsPlant && !isPreview)
        {
            PlantAnimationRates.CompletePlantInitialize(actor, host.Rng);
            PlantBlinkRules.CompletePlantInitialize(actor, host.Rng);
            // r58: PlantInitialize switch tail (EN 0x45db60 lines 1032-1062 / GOTY
            // Plant.cpp:372-400): Puff-shroom Rand(10)-5 / Rand(6)-3, Sun-shroom
            // Rand(10)-5 / Rand(10)-5, X before Y, after the component OnSpawn counters.
            // Data-driven (ActorDefinition.PlantInitializeJitter); in-play plants only.
            PlantAnimateRng.ApplyInitializeJitter(actor, host.Rng);
        }

        // Original LoadReanim only runs the idle variant roll off-board. Preview/AI-disabled
        // actors use the same variants; battle on-board zombies start walking instead.
        if (isPreview)
        {
            ChooseIdle(actor, host);
            // W4 Z_17: the Balloon switch draws its off-board RandRangeFloat(8,10) AFTER
            // LoadReanim's idle rolls (ChooseIdle above). No other current actor declares this hook.
            for (var componentIndex = 0; componentIndex < created.Count; componentIndex++)
                if (created[componentIndex] is IPostIdleChoiceActorComponent postIdle)
                    postIdle.AfterIdleChoice(actor, context);
            // Local Zombie::Initialize calls LoadReanim before the type-3 branch at 0x522cb4.
            // Off-board LoadReanim made its idle rolls above; the branch then still consumes
            // its Rand(10) (+ clears mVariant for Z_05) even though IsOnBoard()==false skips
            // anim_run and the third PickRandomSpeed. The rolled X is discarded: the preview
            // keeps its street-slot pin. On-board actors run the same branch inside
            // WalkerComponent.OnSpawn right after the StartWalkAnim speed/Rand(2) rolls.
            if (ZombieSpawnRules.HasInitializeBranch(definition, definition.Vault))
                _ = ZombieSpawnRules.RollInitializeBranch(actor, host.Rng);
        }

        // Local Zombie::Initialize tail 0x524013..0x524029: IsOnBoard() (row != -2/-3) calls
        // PlayZombieAppearSound 0x530640 before UpdateReanim. Only the data-declared special
        // types (Zamboni / Dolphin Rider / Balloon) own an appear cue; ordinary zombies none.
        ZombieAudioRules.PlaySpawnAppearSound(actor, host);

        // Local CutScene::PlaceAZombie 0x439140: after AddZombieInRow -> Zombie::Initialize
        // returned (including the appear-sound tail), the preview zombie is written to its
        // street slot and then gets its Y/X jitter. That jitter is therefore interleaved
        // AFTER this actor's Initialize/LoadReanim draws and BEFORE the next preview's grid
        // pick; resolving it here keeps the actor's final X/Y in State, Spawned event, handle
        // and presentation position. Battle actors never pass a resolver.
        if (isPreview && previewPosition is not null)
        {
            var (resolvedX, resolvedY) = previewPosition(host);
            actor.X = resolvedX;
            actor.Y = resolvedY;
        }

        host.ReportActorEvent(new ActorEvent(
            ActorEventType.Spawned, actor.Handle, actor.ActorId, 0, definition.LegacyIndex, row, 0, actor.X, actor.Y));
        return actor;
    }

    /// <summary>R101: the off-board preview CutScene clock only. Source Board::Update still
    /// calls UpdateGameObjects/off-board Zombie::Update during mSeedChoosing; for the current
    /// preview set only Bungee owns a 100Hz state clock (StateTimer, BungeeAnimProgress,
    /// Altitude via BungeeComponent.TickPreview). No board Tick, wave, RNG or gameplay update
    /// is part of this method, so the chooser can drive it independently.</summary>
    public static void StepPreviewClock(ActorInstance actor)
    {
        if (actor is null || !actor.IsPreview || !actor.IsAlive)
            return;
        actor.GetComponent<BungeeComponent>()?.TickPreview(actor);
        // R145: original off-board Zombie::Update still runs UpdateZombiePogo for previews.
        actor.GetComponent<PogoComponent>()?.TickPreview(actor);
    }

    public static void Step(ActorInstance actor, IActorHost host)
    {
        if (actor is null || host is null)
            return;
        // v1.1.0 G01: 1051 Board::UpdateGameObjects calls every Plant::Update / Zombie::Update
        // in every scene, but each Update has its own scene gate:
        //   Plant::Update 2880-2902: on-board plants tick only in SCENE_PLAYING (plus the
        //     Wall-nut Bowling LEVEL_INTRO branch, the disabled Zen Garden and the upsell
        //     board). Off-board plants tick in every scene.
        //   Zombie::Update 4198-4215: on-board zombies tick only in SCENE_PLAYING; the boss is
        //     the one on-board exception during the LEVEL_INTRO cutscene, the winner zombie
        //     and every off-board (preview/UI) zombie keep updating.
        // The port's Bridge.Tick runs in Intro/LawnLay/ReadySetPlant (all source
        // SCENE_LEVEL_INTRO), so without this gate pre-placed plants (I,Zombie, roof pots)
        // and the previous survival stage's lawn (Cattail) shoot, produce sun and recharge
        // in the seed-chooser / preview. Previews are handled by the IsPreview preview-clock
        // branch below and are not affected. On-board = a real grid plant (PlantCellColumn
        // >= 0); every non-preview zombie is an on-board zombie in this model.
        if (!host.BattlePhaseActive && !actor.IsPreview)
        {
            if (actor.IsPlant)
            {
                if (actor.PlantCellColumn >= 0 && !host.IsWallnutBowlingLevel)
                    return;
            }
            else if (actor.IsZombie && !actor.IsBossZombie)
            {
                return;
            }
        }
        // Plant::Animate 3453-3469 decrements the eaten countdowns AFTER UpdateAbilities
        // (component ticks, incl. UpdateProductionPlant's glow refresh) and BEFORE AnimateNuts.
        // That call now lives in the plant tail below, exactly where Plant::Update 2880-2901
        // runs UpdateAbilities(); Animate();. Feeding it at the top made the production glow
        // start 1 tick early and last 2 ticks too long. Non-plant actors keep the top call
        // (their eaten-flash fields are unused).
        if (!actor.IsPlant)
            actor.TickEatenCountdowns(host.Tick);
        // Zombie::Update tail: the 25-tick hit flash / shield flash and the 12-tick shield
        // recoil are all 100 Hz countdowns independent of render FPS.
        actor.TickHitFlashCountdowns();
        // Zombie::Update -> UpdateBurn for a burned sled team: mPhaseCounter 300..0, then
        // DieWithLoot -> DieNoLoot -> BobsledDie kills the whole team without loot.
        if (actor.IsBobsledBurned)
        {
            StepBobsledBurn(actor, host);
            return;
        }
        // Zombie::UpdateBurn 4302-4309: PHASE_ZOMBIE_BURNED (non-sled / Yeti / !mHasHead /
        // flying branch) decrements mPhaseCounter then DieWithLoot at zero. UpdateBurn is
        // the ONLY per-tick action for that phase in source Update (4332-4335); no component,
        // walking, animation-rate or ambient-groan step runs while this flag is active.
        if (actor.IsBurnedPhase)
        {
            StepBurnedPhase(actor, host);
            return;
        }
        // Dying actors still have an original 100 Hz corpse timeline (mZombieFade).
        if (!actor.IsAlive)
        {
            if (actor.IsPlant) actor.TickEatenCountdowns(host.Tick);
            StepDeath(actor, host);
            return;
        }
        if (actor.IsPreview)
        {
            // R52: source off-board previews still update (Zombie::Update doUpdate true for
            // ZOMBIE_WAVE_CUTSCENE, 4311-4375). Only Bungee needs a state clock here; the
            // standard preview actors stay on their presentation idle as before.
            StepPreviewClock(actor);
            return;
        }
        if (!actor.AiEnabled)
        {
            if (actor.IsPlant) actor.TickEatenCountdowns(host.Tick);
            return;
        }

        actor.AgeTicks++;
        // Plant::Update -> UpdateAbilities 2519-2527/2542: a squished plant decrements its
        // disappear countdown, dies below zero, otherwise skips all plant abilities.
        // Plant::Animate 3420-3445 still runs the two cherry/jalapeno shake draws and stops.
        if (actor.IsPlant && actor.Squished)
        {
            PlantAnimateRng.TickAnimate(actor, host.Rng);
            // Squished plants still run Plant::Animate (so Cherry/Jalapeno keep the two body-shake
            // draws), but Plant::Squish already ran RemoveEffects: UpdateReanim has no body reanim.
            // ReanimShakeRules.ActiveEntry therefore returns null for Squished and consumes no
            // DoomShroom track draws (v1.0.27 A06).
            ReanimShakeRules.Tick(actor, host.Rng);
            // Plant::Animate still decrements countdowns before its mSquished early return.
            actor.TickEatenCountdowns(host.Tick);
            actor.SquishDisappearCountdown--;
            if (actor.SquishDisappearCountdown < 0)
            {
                actor.RequestRemove();
                host.ReportActorEvent(new ActorEvent(
                    ActorEventType.Died, actor.Handle, actor.ActorId, 0, actor.Definition.LegacyIndex, actor.Row, 0, actor.X, actor.Y));
            }
            return;
        }
        // Zombie::UpdatePlaying 0x52b340 top: ambient groan timer runs every 100 Hz tick
        // before any phase work (walking, eating, vaulting), using the shared board RNG.
        if (actor.IsZombie)
            ZombieAudioRules.StepAmbientGroan(actor, host);
        // GOTY Zombie::UpdatePlaying 4617-4625: mIceTrapCounter decrements first; reaching 0
        // calls RemoveIceTrap and AddAttachedParticle(mX+75,mY+106, ICE_TRAP_RELEASE). The
        // frozen zombie is skipped by WalkerComponent while the countdown is positive but
        // becomes actionable on the tick it reaches 0 (same order as UpdatePlaying).
        if (actor.IsZombie && actor.IceTrapTicks > 0)
        {
            actor.IceTrapTicks--;
            if (actor.IceTrapTicks == 0)
            {
                host.ReportActorEvent(new ActorEvent(ActorEventType.IceTrapReleased, actor.Handle,
                    actor.ActorId, 0, 0, 0, 0, actor.X + IceTrapRules.ReleaseParticleOffsetX,
                    actor.Y + IceTrapRules.ReleaseParticleOffsetY));
                host.ReportActorEvent(new ActorEvent(ActorEventType.Particle, actor.Handle,
                    actor.ActorId, 0, ActorRenderOrderRules.ZombieEffectZ(actor, 0), 0, 0,
                    actor.X + IceTrapRules.ReleaseParticleOffsetX,
                    actor.Y + IceTrapRules.ReleaseParticleOffsetY, 0, IceTrapRules.ReleaseParticle));
            }
        }
        // W5 M3 Zombie.cpp 4634-4640: buttered countdown decrements before actions; while
        // positive IsImmobilizied() skips UpdateActions/UpdateZombiePosition (Walker/Bungee).
        if (actor.IsZombie && actor.ButteredCounter > 0)
            actor.ButteredCounter--;
        if (actor.ChilledTicks > 0)
            actor.ChilledTicks--;

        var context = new ActorContext(actor, host);
        // R164 v1.0.6: the garlic yuck-animate tick is the source Animate() call, which runs
        // after UpdatePlaying (UpdateActions / UpdateZombiePosition). Remember whether the face
        // was already active at tick start so the tick that RAISES mYuckyFace (inside the eat
        // timed event during components) does not also increment the counter (source Animate
        // calls UpdateYuckyFace at its top, before the chew timed-event block sets it).
        var yuckyBefore = actor.IsZombie && actor.YuckyFace;
        // R107 Zombie::IsImmobilizied (Zombie.cpp 6591-6594) includes ButteredCounter>0.
        // UpdatePlaying 4649-4657 skips ALL UpdateActions/position/prey work while buttered:
        // globally suppress every component's PreTick/Tick (Jack song/timer, Digger tunnel,
        // Newspaper gasp, Dancer, Pogo, Balloon, Bobsled, Snorkel, Zamboni, Yeti, ...), not
        // merely Walker/Bungee/Ladder. Counters were already decremented at the top; the tick
        // that reaches 0 resumes actions.
        var butterFrozen = actor.IsZombie && actor.ButteredCounter > 0;
        // W5 M3 Zombie::UpdateActions -> UpdateClimbingLadder (4404-4433), before phase work.
        if (actor.IsZombie && actor.IsAlive && actor.LadderClimbActive)
            LadderClimbRules.StepClimb(actor, host);
        // Source order: mPhaseCounter/UpdateZombieDancer/Newspaper/Backup run before the
        // walking update in the same 100 Hz tick. Pre-tick components own those transitions
        // so the shared walker reads this tick's WalkBlocked / Speed / WalkOverride.
        // r102: index loops over the IReadOnlyList<IActorComponent> surface (a foreach over
        // the interface would box List<T>.Enumerator once per loop per actor per tick).
        var components = actor.Components;
        // R69 REVIEW10-MECH-01 / Plant.cpp 2542-2543: UpdateAbilities returns immediately when
        // mIsAsleep || mSquished || mOnBungeeState != NOT_ON_BUNGEE
        // (Sleeping is already checked inside each ability component.) A plant being grabbed
        // or lifted skips ALL ability updates: shooter AttackCooldown/UpdateShooting,
        // state countdowns, FlowerPot timers, etc. Plant::Animate/UpdateReanim still runs in
        // the post-component tail below, so the held pose/animation is not hard-frozen.
        var plantAbilitiesSkipped = actor.IsPlant && actor.OnBungeeState != 0;
        // R71 REVIEW11-MECH-02: Plant.cpp 2519-2527 DOINGSPECIAL mDisappearCountdown runs
        // BEFORE the 2542-2543 OnBungeeState gate. Even while held, Blover's pre-gate countdown
        // (and Die below zero) continues; its post-gate UpdateBlover timer stays frozen.
        // W5 M4 Plant.cpp 2529-2540: mWakeUpCounter decrements before the asleep/held ability
        // gate. At 60 plays FOLEY_WAKEUP, at 0 SetSleeping(false) (wake roll when applicable).
        if (actor.IsPlant && !actor.IsPreview && actor.IsAlive && actor.WakeUpCounter > 0)
        {
            actor.WakeUpCounter--;
            if (actor.WakeUpCounter == (actor.Definition.CoffeeBean?.WakeSoundAtCounter ?? 60))
                context.Cue(actor.Definition.CoffeeBean?.WakeSoundCue ?? "wakeup");
            if (actor.WakeUpCounter == 0)
                PlantSleepRules.WakeUp(actor, context.Host);
        }
        if (plantAbilitiesSkipped)
            actor.GetComponent<BloverComponent>()?.TickPreGate(actor, context);
        if (!plantAbilitiesSkipped && !butterFrozen)
        {
            for (var componentIndex = 0; componentIndex < components.Count; componentIndex++)
            {
                if (components[componentIndex] is IPreTickActorComponent preTick)
                    preTick.PreTick(actor, context);
            }
        }
        // r116 3-9: Zombie::UpdateActions -> UpdateZombieFalling 3327-3345, before the phase
        // components in the same tick. A TallNut-bonked pole-vaulter/dolphin rider has
        // Altitude 30 and height FALLING: -1 per awake tick until 0 (IceTrapTicks skips
        // UpdateActions in UpdatePlaying 4649). While Falling, CheckIfPreyCaught 6861 blocks
        // target acquisition (WalkerComponent gates on !Falling); movement still runs.
        if (actor.IsZombie && actor.IsAlive && actor.Falling && !actor.Immobilized)
            StepFalling(actor);
        if (!plantAbilitiesSkipped && !butterFrozen)
        {
            for (var componentIndex = 0; componentIndex < components.Count; componentIndex++)
                components[componentIndex].Tick(actor, context);
        }

        // r118 A-10: UpdateZombieBobsled clears the sled on the crash-terminal tick, then
        // UpdateZombiePosition/UpdateZombieWalking runs in that SAME source tick. Walker was
        // earlier in the component order and saw ComponentOwnsWalk=true, so run its one pass now.
        if (!butterFrozen && actor.BobsledReleaseWalkPending)
        {
            actor.BobsledReleaseWalkPending = false;
            actor.GetComponent<WalkerComponent>()?.Tick(actor, context);
        }
        // W4 Z_17: PHASE_BALLOON_POPPING -> PHASE_BALLOON_WALKING releases the shared walker
        // in UpdateZombieFlyer (UpdateActions) and UpdateZombiePosition runs in the same tick.
        if (!butterFrozen && actor.ReleaseWalkPending)
        {
            actor.ReleaseWalkPending = false;
            actor.GetComponent<WalkerComponent>()?.Tick(actor, context);
        }

        // r119 Zombie::UpdatePlaying 4649-4653 -> UpdateZombiePosition 4277-4287. After the
        // component phase movements changed mPosX, every awake normal-height zombie moves its
        // logical mPosY (State.Y) toward Zombie::GetPosYBasedOnRow(mRow) by at most 1 px/tick.
        // Flat rows keep a constant Y; the roof is a real slope and must not snap or be ignored.
        // Frozen / falling / grave-rising heights skip UpdateZombiePosition in the original.
        // R164 v1.0.6: UpdateYuckyFace (the source Animate call) now runs AFTER this stepper,
        // so its cnt170 SetRow drives the 1 px/tick slide starting on the NEXT tick exactly as
        // the source (Animate is after UpdateZombiePosition); no skip flag is needed any more.
        if (actor.IsZombie && actor.IsAlive && !actor.Immobilized && !actor.Falling && !actor.GraveRising &&
            !actor.BungeeDropImmune)
            StepZombieRowPosition(actor, host);

        // R164 v1.0.6: GOTY Zombie::Update calls Animate() after UpdatePlaying (UpdateActions /
        // UpdateZombiePosition): mAnimCounter++, then UpdateYuckyFace for every zombie kind.
        // Running it here (instead of inside the shared Walker TickActions) means a forced
        // garlic effect also advances for Catapult/Gargantuar/Boss/ComponentOwnsWalk zombies
        // (their walker TickActions early-return paths must not swallow it), and the cnt170
        // SetRow lands after this tick's UpdateZombiePosition. Animate's own top early-return
        // for IsImmobilizied is mirrored by !actor.Immobilized (yucky counter pauses frozen).
        if (yuckyBefore && actor.IsZombie && actor.IsAlive && actor.YuckyFace && !actor.Immobilized)
            actor.GetComponent<WalkerComponent>()?.UpdateYuckyFace(actor, context);

        // r116 3-4 P_20 TANGLE_KELP target: attached anim_grab 100 Hz cursor and the source
        // ZombieHeight::HEIGHT_DRAGGED_UNDER branch of UpdateZombiePool (altitude-- every
        // update while not ice-immobilized, Zombie.cpp:3295-3298).
        if (actor.IsZombie && actor.IsAlive && !actor.Immobilized)
            StepTangleKelpTarget(actor);

        // Plant::Animate (after UpdateAbilities -> component ticks): AnimateNuts' eaten
        // slowdown and its shared-RNG resume roll (GOTY Plant.cpp:3143-3154 / 0x464480),
        // then UpdateBlink 0x464410 / DoBlink 0x464230 on the same shared board RNG
        // (r57 / R56-A02). It runs for every awake in-play body-reanim plant.
        if (actor.IsPlant)
        {
            // r58: Plant::Animate 0x464db0 top (GOTY Plant.cpp:3420-3426): the two
            // RandRangeFloat(-1,1) shake draws happen before eaten countdowns / AnimateNuts /
            // UpdateBlink. Runs after the component ticks (UpdateAbilities) even when they
            // killed the plant this tick (DoSpecial -> Die still falls through to Animate).
            PlantAnimateRng.TickAnimate(actor, host.Rng);
            // 1051 Plant::Animate 3462-3469: decrement mRecentlyEatenCountdown and
            // mEatenFlashCountdown here (after UpdateProductionPlant raised the glow, before
            // AnimateNuts reads RecentlyEatenCountdown). Same tick as the source Plant::Update.
            actor.TickEatenCountdowns(host.Tick);
            PlantAnimationRates.TickAnimateNuts(actor, host);
            PlantBlinkRules.Tick(actor, host);
            // v1.0.10 plant body Reanimation::Update (end of Plant::UpdateReanim): the DoomShroom
            // anim_explode state's SetShakeOverride tracks consume two RandRangeFloat draws each
            // per tick on the shared board RNG (head1 +-1, head2 +-2, head3 +-2). Runs after the
            // component ticks and Animate/UpdateBlink, before the next actor's Plant::Update.
            ReanimShakeRules.Tick(actor, host.Rng);
        }

        // Zombie::UpdatePlaying @0x52B4D0..0x52B551 (local 1.0.0.1051): after the
        // normal updates, a headless zombie rolls global Rand(5) once per 100Hz tick;
        // on 0 it takes an extra TakeDamage(flags=9): 1 body HP for an ordinary zombie
        // (10 for type 0x13, 3 when mBodyMaxHealth >= 500). This happens in addition to
        // projectiles, so a headless Z_01 loses ~20 HP/s (mean 5 ticks per point).
        TryHeadlessBleed(actor, host);

        // Headless path: a visual-bound actor releases at the rendered frame; a pure
        // simulation releases on the same FireTick/Frame contract immediately.
        if (actor.ShotReleasePending && !actor.VisualBound)
        {
            ReleaseShot(actor, host, actor.MuzzleLocalX, actor.MuzzleLocalY);
        }

        // r116 3-3: a component may already have killed its own actor in this tick through
        // DieWithLoot (Snorkel head-drop while WALKING_IN_POOL, Zombie.cpp:3932-3935):
        // that path already set RemoveRequested and reported Died; never re-enter death.
        if (actor.Health <= 0 && actor.Phase != ActorPhase.Dying && !actor.RemoveRequested)
        {
            actor.GetComponent<JackInTheBoxComponent>()?.StopSongIfPlaying(actor, host);
            actor.GetComponent<DiggerComponent>()?.StopSoundIfPlaying(actor, host);
            actor.GetComponent<PogoComponent>()?.OnDeathStart(actor);
            actor.MarkDying();
            actor.BeginDeath(host);
            // r66: PlayDeathAnim -> DropLoot for the direct-health-zero path (original TakeDamage
            // reaches this after the same death-animation draws). Sticky mDroppedLoot keeps it once.
            if (actor.IsZombie)
                RequestZombieLoot(actor, host, ZombieLootReason.NormalDeath);
            // Plants have no death clip/timeline: Plant::Die sets mDead immediately.
            if (actor.IsPlant)
                actor.RequestRemove();
            host.ReportActorEvent(new ActorEvent(
                ActorEventType.Died, actor.Handle, actor.ActorId, 0, actor.Definition.LegacyIndex, actor.Row, 0, actor.X, actor.Y));
        }

        // GOTY Zombie::CheckForBoardEdge 4544-4550: ALL IsWalkingBackwards() && mPosX > 850
        // exit via DieNoLoot (no corpse, no normal death clip, no DropLoot roll/loot request).
        // IsWalkingBackwards covers mind control, Digger 33/36/37, and running Yeti; none of
        // them may go through DieWithLoot's DropLoot (that would add loot/RNG on escape).
        // R108 OBS: source UpdatePlaying 4649-4657 also gates CheckForBoardEdge behind
        // !IsImmobilizied(); a buttered/iced backwards walker must not exit while frozen.
        if (actor.IsZombie && actor.IsAlive && !actor.Immobilized &&
            ZombieAttackRules.IsWalkingBackwards(actor) && actor.X > MindControlledBoardExitX)
        {
            DieNoLoot(actor, host);
        }
        // r122 Zombie::UpdateReanim tail (5310-5327): the ZOMBIE_ZAMBONI body overlay shake
        // draws two RandRangeFloat values from the shared board RNG on every tick where it
        // applies (dying wheelie animTime 0.7..1 ease-out, or live body health < 200).
        if (actor.IsZombie && actor.Definition.HasComponent("zamboni"))
            ZamboniShakeRules.Tick(actor, host.Rng);
        // Zombie::UpdateReanim 5314-5327 also covers CATAPULT live low-health shake
        // (BodyHealth<200). Dying shake is ticked inside StepCatapultSpikeDeath.
        if (actor.IsZombie && actor.IsCatapultZombie)
            CatapultShakeRules.Tick(actor, host.Rng);
    }

    public static void StepDeath(ActorInstance actor, IActorHost host)
    {
        if (actor is null || host is null)
            return;
        // r116 3-7 Zombie::UpdateDeath 9258-9276: ZAMBONI spike death (PHASE_ZOMBIE_DYING)
        // counts its 280 ticks down, then emits Explosion2 (anim_wheelie2) or Explosion,
        // DieWithLoot (loot request + Died event) and removes the actor.
        if (actor.IsZombie && actor.ZamboniSpikeDeathActive)
        {
            StepZamboniSpikeDeath(actor, host);
            return;
        }
        // v1.0.7 Zombie::CatapultDeath(DAMAGE_SPIKE) / UpdateDeath 9277-9286: anim_bounce
        // dying state, tire-pop, attached smoke, then delayed catapult explosion at tick 280.
        if (actor.IsZombie && actor.IsCatapultZombie && actor.CatapultSpikeDeathActive)
        {
            StepCatapultSpikeDeath(actor, host);
            return;
        }
        // Zombie::DieNoLoot 7428 StopZombieSound also covers a death that skips the Step tail.
        actor.GetComponent<JackInTheBoxComponent>()?.StopSongIfPlaying(actor, host);
        actor.GetComponent<DiggerComponent>()?.StopSoundIfPlaying(actor, host);
        if (actor.IsPlant)
        {
            // Plant::Die (GOTY Plant.cpp:4932-4965) has no animation/fade; the board drops
            // the dead plant on this update. Never run the legacy 200-tick corpse fallback.
            if (!actor.RemoveRequested)
                actor.RequestRemove();
            return;
        }
        if (actor.MowerSquashStarted)
        {
            if (!actor.AdvanceMowerSquash())
                return;
            // UpdateMowered: DropHead/DropArm then DieWithLoot -> DropLoot. The regular MowDown
            // entry already consumed the one sticky loot request; this is a no-op in that case.
            RequestZombieLoot(actor, host, ZombieLootReason.MowerSquash);
            // UpdateMowered: DropHead(0), DropArm(0), DieWithLoot. Both drops play
            // FOLEY_LIMBS_POP in the original (same cue as the normal damage thresholds).
            var cue = actor.Definition.DamageStates?.SoundCue;
            if (actor.ConsumeHeadDropPending())
            {
                host.ReportActorEvent(new ActorEvent(
                    ActorEventType.HeadDropped, actor.Handle, actor.ActorId, 0, actor.Health, actor.MaxHealth, 0, actor.X, actor.Y));
                if (cue is { Length: > 0 } headCue)
                    host.PlayCue(headCue);
                // UpdateMowered DropHead(0) -> PogoBreak(0) (with the stick particle).
                if (actor.Definition.Pogo is not null)
                    actor.GetComponent<PogoComponent>()?.PogoBreak(actor, new ActorContext(actor, host), false);
            }
            if (actor.ConsumeArmDropPending())
            {
                host.ReportActorEvent(new ActorEvent(
                    ActorEventType.ArmDropped, actor.Handle, actor.ActorId, 0, actor.Health, actor.MaxHealth, 0, actor.X, actor.Y));
                if (cue is { Length: > 0 } armCue)
                    host.PlayCue(armCue);
            }
            host.ReportActorEvent(new ActorEvent(
                ActorEventType.Removed, actor.Handle, actor.ActorId, 0, 0, actor.Row, 0, actor.X, actor.Y));
            return;
        }
        // R129 R27-MECH-03 source UpdateDeath 9085-9088: a dying HEIGHT_FALLING zombie
        // runs UpdateZombieFalling (3327-3345, altitude -1/tick to ground) BEFORE the
        // death animation/cue advance. BeginDeath converted HEIGHT_UP_LADDER -> FALLING;
        // this also continues any already-falling death for ordinary zombies. No StepClimb/
        // ordinary StepFalling alive path is used after death.
        if (actor.Falling) StepFalling(actor);
        // v1.0.27 A04: Zombie::UpdateDeath 9061-9071 for GARGANTUAR / REDEYE GARGANTUAR.
        // ShouldTriggerTimedEvent(.89) -> ShakeBoard(0,3), else (.98) -> ShakeBoard(0,1).
        // UpdateDeath runs after UpdateZombieFalling and before UpdateReanim in the source, so
        // test the death cursor BEFORE AdvanceDeathTimeline advances it on this tick, using the
        // same [mLastFrameTime, mAnimTime) half-open interval as the falling cue.
        if (actor.Definition.HasComponent("gargantuar") && actor.HasOriginalDeathTimeline &&
            actor.DeathStarted && !actor.RemoveRequested && actor.DeathAnimLastTime > 0f &&
            actor.DeathRateFps > 0f)
        {
            if (GargantuarDeathShakeRules.Triggered(actor.DeathAnimLastTime, actor.DeathAnimTime) is { } deathShake)
                host.ScreenShakeRequest(deathShake.X, deathShake.Y, ScreenShakeRules.DefaultDurationTicks);
        }
        // Zombie::Animate -> UpdateDeath runs before UpdateReanim every dying tick.
        // Once the death clip passes the original normalized fall time, the body
        // hits the ground and plays FOLEY_ZOMBIE_FALLING (id 0x1c, two variants).
        if (actor.TryTakeDeathFallingCue(out var fallingCue))
        {
            host.PlayCue(fallingCue);
            // v1.0.12 1051 Zombie.cpp 9171-9175: Gargantuar gets a second FOLEY_THUMP
            // immediately after FOLEY_ZOMBIE_FALLING at .86 (data FallingExtraCue).
            if (actor.Definition.Death?.FallingExtraCue is { Length: > 0 } fallingExtraCue)
                host.PlayCue(fallingExtraCue);
        }
        if (!actor.AdvanceDeathTimeline())
            return;
        // Death timeline finished (DieWithLoot): BobsledDie removes any surviving team.
        KillBobsledTeamNoLoot(actor, host);
        host.ReportActorEvent(new ActorEvent(
            ActorEventType.Removed, actor.Handle, actor.ActorId, 0, 0, actor.Row, 0, actor.X, actor.Y));
    }

    /// <summary>Applies damage and reports the scene events consistently (battle and preview).</summary>
    public static bool ApplyDamage(ActorInstance actor, int amount, DamageKind kind, IActorHost host,
        DamageFlags flags = DamageFlags.None)
    {
        var requestedAmount = amount;
        if (flags.HasFlag(DamageFlags.Burn))
            return ApplyBurn(actor, host, kind);
        // Zombie::TakeDamage 7977-7980: IsDeadOrDying (including DYING/BURNED) returns before
        // shield/helmet/body and before any Damaged event. ApplyBurn above is the explicit
        // exception for DYING (source ApplyBurn -> immediate DieWithLoot).
        if (!actor.IsAlive)
            return false;
        // Zombie::TakeDamage 7977-7980: PHASE_JACK_IN_THE_BOX_POPPING returns before shield,
        // helmet, body or chance-to-chill arithmetic. ApplyBurn above is intentionally first.
        // R163: Zombie::MowDown (LawnMower::MowZombie) is NOT Zombie::TakeDamage — source
        // MowDown 8565-8652 never checks the PHASE_JACK_IN_THE_BOX_POPPING TakeDamage immunity;
        // the ordinary branch simply overwrites the phase to PHASE_ZOMBIE_MOWERED, which stops
        // the pop and the explosion. Only TakeDamage-kind hits are blocked by DamageImmune.
        if (actor.DamageImmune && kind != DamageKind.Mower)
            return false;
        if (kind == DamageKind.Eaten && (!actor.CanBeEaten || actor.IsAwakeChewImmune))
            return false;
        // W4 Z_17: Zombie::TakeDamage 7977-8004 spends IsFlying() on TakeFlyingDamage (7810-7826)
        // BEFORE any shield/helmet/body routing. It flashes unless DoesntCauseFlash, subtracts
        // min(mFlyingHealth, damage), calls LandFlyer when the pool reaches zero, and the
        // remaining damage falls through to the ordinary armor/body path below.
        if (actor.IsAlive && actor.Flying && amount > 0)
        {
            if (!flags.HasFlag(DamageFlags.DoesntCauseFlash))
                actor.JustGotShotCounter = 25;
            var actual = Math.Min(Math.Max(0, actor.FlyingHealth), amount);
            actor.FlyingHealth -= actual;
            amount -= actual;
            if (actor.FlyingHealth == 0)
            {
                LandBalloonFlyer(actor, flags, host);
                if (actor.RemoveRequested)
                {
                    host.ReportActorEvent(new ActorEvent(ActorEventType.Damaged, actor.Handle, actor.ActorId, 0,
                        requestedAmount, actor.Health, (int)kind, actor.X, actor.Y, (int)flags));
                    return true;
                }
            }
            if (amount <= 0)
            {
                host.ReportActorEvent(new ActorEvent(ActorEventType.Damaged, actor.Handle, actor.ActorId, 0,
                    requestedAmount, actor.Health, (int)kind, actor.X, actor.Y, (int)flags));
                return false;
            }
        }
        if (flags.HasFlag(DamageFlags.HelmetOnly))
        {
            ApplyHelmetOnlyDamage(actor, amount, host, flags);
            return false;
        }
        // Zombie::TakeShieldDamage 0x530bc0 plays FOLEY_SHIELD_HIT (0x2E) before subtracting
        // shield health when the layer is DOOR(1) or LADDER(3) and the flags contain neither
        // DAMAGE_DOESNT_CAUSE_FLASH(0x8) nor DAMAGE_HITS_SHIELD_AND_BODY(0x2). It belongs to
        // the damage routine itself (any source reaching TakeDamage plays it), unlike the
        // helmet cue which only Projectile::PlayImpactSound emits.
        // R12-M01: ordinary MowDown (LawnMower::MowZombie -> Zombie::MowDown) never goes
        // through TakeDamage/TakeShieldDamage; 8625-8626 directly DropShield(0)/DropHelm(0)
        // and those explicit drops play no shield-hit foley. Skip this cue/state for Mower here.
        var normalMowerDrop = kind == DamageKind.Mower && actor.Definition.MowerSquash is not null;
        if (actor.IsAlive && amount > 0 && actor.IsZombie && actor.ShieldHealth > 0 &&
            !normalMowerDrop && !flags.HasFlag(DamageFlags.BypassShield) &&
            ArmorFoley.PlaysShieldHit(actor.ShieldType, flags))
        {
            host.PlayCue(ArmorFoley.ShieldHitCue);
        }
        // Zombie::DropShield NEWSPAPER(2): when this hit reduces the shield to zero, the
        // drop plays FOLEY_NEWSPAPER_RIP (and the attached surprise) unless DoesntLeaveBody
        // or BypassShield is set. The shield type is still the pre-hit class here.
        var newspaperRip = actor.IsAlive && amount > 0 && actor.IsZombie && actor.ShieldHealth > 0 &&
                           actor.ShieldType == ArmorFoley.ShieldNewspaper &&
                           !flags.HasFlag(DamageFlags.BypassShield) &&
                           !flags.HasFlag(DamageFlags.DoesntLeaveBody);
        var wasEatingBeforeShieldDrop = actor.EatingActive;
        // R12-M01 follow-up: DropShield LADDER -> DetachShield 8859-8877 calls StartWalkAnim(0)
        // when not eating (PickRandomSpeed + Rand(2)); eating only plays anim_eat with no RNG.
        // The pre-clear inside ActorInstance.ApplyDamage removes ShieldType, so capture before.
        // R127 R24-MECH-01: source TakeShieldDamage 7607-7632 only calls DropShield ->
        // DetachShield -> StartWalkAnim(0) when mShieldHealth actually reaches 0. Capture the
        // pre-hit attached LADDER eligibility here, then require the post-hit shield value/type
        // below; a partial 20/200/499 hit must only reduce ShieldHealth (and stage image/cue).
        var ladderShieldWasAttached = actor.IsAlive && actor.Definition.Ladder is not null &&
                               actor.ShieldType == ArmorFoley.ShieldLadder && actor.ShieldHealth > 0 &&
                               (normalMowerDrop || (amount > 0 && !flags.HasFlag(DamageFlags.BypassShield)));
        var headBeforeDamage = actor.HeadDropped;
        // r116 3-6 Zombie::TakeBodyDamage ZAMBONI branch 7844-7856: every body hit without
        // DAMAGE_DOESNT_CAUSE_FLASH plays FOLEY_SHIELD_HIT (the vehicle clang).
        if (actor.IsZombie && actor.IsAlive && actor.Definition.HasComponent("zamboni") && amount > 0 &&
            !flags.HasFlag(DamageFlags.DoesntCauseFlash))
            host.PlayCue("shield_hit");
        // v1.1.0 V110-42: I,Zombie sunflower sun drop (Zombie::EatPlant 7020-7028) happens
        // BEFORE the bite's health decrement, so its AddCoin RNG draws sit at this eat beat.
        if (kind == DamageKind.Eaten && actor.IsPlant)
            host.IZombiePlantEatSunDrop(actor, amount);
        var died = actor.ApplyDamage(amount, kind, flags);
        if (ladderShieldWasAttached && actor.ShieldHealth <= 0 && actor.ShieldType == 0 && !wasEatingBeforeShieldDrop)
        {
            actor.GetComponent<WalkerComponent>()?.StartWalkAnim(actor, host);
            // R131 R29-MECH-01: flag whenever this shield-deplete StartWalkAnim(0) actually
            // switched State to the ordinary walk, not only if THIS hit was lethal. A same-tick
            // non-lethal shield break followed by a lethal hit (ShieldType already0 so BeginDeath's
            // detached-shield branch is skipped) must still present the pending walk0 before death.
            // Normal alive presentation consumes/clears this flag once Body has shown that walk.
            actor.DeathWalkPreludePending = true;
        }
        // R10-M01/D1: ordinary 51-tick MowDown (not a PlayDeathAnim death yet). Keep the
        // damage-side DropShield(0) StopEating / visible surprise effects alive for this path.
        var mowerSquashWillStart = died && kind == DamageKind.Mower && actor.Definition.MowerSquash is not null;
        // DieNoLoot (DAMAGE_DOESNT_LEAVE_BODY/normal immediate path) calls BobsledDie.
        if (died && actor.ImmediateBodyRemoval)
            KillBobsledTeamNoLoot(actor, host);
        if (newspaperRip && actor.ShieldHealth <= 0)
        {
            // DropShield NEWSPAPER calls StopEating BEFORE setting phase MADDENING and playing
            // the rip cue. StopEating -> StartWalkAnim(20) rolls PickRandomSpeed + Rand(2) on
            // the shared board RNG while the phase is still READING; keep that draw order.
            // R10-M01 static-risk: on the ordinary MowerSquash path the actor is already Dying
            // (not IsAlive) and BeginDeath is bypassed, so allow those two shared RNG draws here.
            if (wasEatingBeforeShieldDrop && (actor.IsAlive || mowerSquashWillStart))
            {
                actor.GetComponent<WalkerComponent>()?.RollStopEatingForDeath(actor, host);
                actor.Phase = ActorPhase.Walking;
                actor.AttackCooldown = 0;
                actor.EatAnimTime = 0f;
                actor.EatAnimLastTime = -1f;
                actor.WalkDeltaX = 0f;
            }
            host.PlayCue(ArmorFoley.NewspaperRipCue);
            // Zombie.cpp 7586-7590: DropShield(NEWSPAPER) flags 0 also calls
            // AddAttachedReanim(-11, 0, REANIM_ZOMBIE_SURPRISE) at raw mPos (no visual root).
            // R9-V2: if this same hit also killed the body (PlayDeathAnim), source creates the
            // surprise in TakeShieldDamage but PlayDeathAnim 8956 kills it before any draw.
            // Suppress that zero-frame new node. EXCEPTION: DamageKind.Mower with mowerSquash data
            // is the ordinary 51-tick MowDown (DropShield(0) then LawnMoweredZombie overlay,
            // no PlayDeathAnim until UpdateMowered completes), where the new surprise is visible
            // and dies with the actor at squash completion.
            if (!died || mowerSquashWillStart)
                ReportNewspaperSurprise(actor, host);
        }
        if (kind == DamageKind.Eaten && actor.IsPlant)
            actor.RecentlyEatenSetTick = host.Tick;
        host.ReportActorEvent(new ActorEvent(
            ActorEventType.Damaged, actor.Handle, actor.ActorId, 0, amount, actor.Health, (int)kind, actor.X, actor.Y,
            (int)flags));

        // r116 3-6 ZAMBONI ZamboniDeath (Zombie.cpp 6533-6539): AddPvzpParticle(ZAMBONI_EXPLOSION
        // at mPos+80,mPos+60, mRenderOrder+1) -> DieWithLoot() -> FOLEY_EXPLOSION. ActorInstance
        // already applied the immediate body removal; report the particle/cue and one loot roll.
        if (died && actor.IsZombie && actor.Definition.FindComponent("zamboni") is { } zamboniProfile)
        {
            if (flags.HasFlag(DamageFlags.Spike))
            {
                BeginZamboniSpikeDeath(actor, host, zamboniProfile);
                return true;
            }
            var explosionParticle = zamboniProfile.GetString("explosionParticle", "zamboni_explosion");
            if (explosionParticle.Length > 0)
            {
                host.ReportActorEvent(new ActorEvent(ActorEventType.Particle, actor.Handle, actor.ActorId, 0,
                    ActorRenderOrderRules.ZombieEffectZ(actor), 0, 0,
                    actor.X + zamboniProfile.GetFloat("explosionOffsetX", 80f),
                    actor.Y + zamboniProfile.GetFloat("explosionOffsetY", 60f), 0, explosionParticle));
            }
            host.PlayCue(zamboniProfile.GetString("explosionCue", "explosion"));
            RequestZombieLoot(actor, host, ZombieLootReason.DieWithLoot);
            host.ReportActorEvent(new ActorEvent(
                ActorEventType.Died, actor.Handle, actor.ActorId, 0, actor.Definition.LegacyIndex, actor.Row, 0,
                actor.X, actor.Y));
            return true;
        }

        // v1.0.7 Zombie::CatapultDeath 6541-6560: spike -> 280-tick anim_bounce death;
        // any other lethal body hit -> CATAPULT_EXPLOSION + immediate DieWithLoot, NO anim_death.
        if (died && actor.IsZombie && actor.Definition.FindComponent("catapult") is { } catapultProfile)
        {
            if (flags.HasFlag(DamageFlags.Spike))
            {
                BeginCatapultSpikeDeath(actor, host, catapultProfile);
                return true;
            }
            var capExplosion = catapultProfile.GetString("explosionParticle", "catapult_explosion");
            if (capExplosion.Length > 0)
                host.ReportActorEvent(new ActorEvent(ActorEventType.Particle, actor.Handle, actor.ActorId, 0,
                    ActorRenderOrderRules.ZombieEffectZ(actor), 0, 0,
                    actor.X + catapultProfile.GetFloat("explosionOffsetX", 80f),
                    actor.Y + catapultProfile.GetFloat("explosionOffsetY", 60f), 0, capExplosion));
            RequestZombieLoot(actor, host, ZombieLootReason.DieWithLoot);
            host.ReportActorEvent(new ActorEvent(ActorEventType.Died, actor.Handle, actor.ActorId, 0,
                actor.Definition.LegacyIndex, actor.Row, 0, actor.X, actor.Y));
            host.PlayCue(catapultProfile.GetString("explosionCue", "explosion"));
            return true;
        }

        // Zombie::MowDown is selected by the damage source, not by health thresholds:
        // no DropArm/DropHead, no anim_death; the body plays the LawnMoweredZombie overlay
        // and UpdateMowered removes it when the overlay finishes.
        if (died && kind == DamageKind.Mower && actor.BeginMowerSquash())
        {
            // R10-M01/V1: source ordinary MowDown 8635-8638 immediately DropHead(0) for
            // NEWSPAPER before the overlay. BeginMowerSquash set HeadDropped/HeadDropPending;
            // consume the pending head drop here (the mower hit happens after this tick's
            // actor Step, so it cannot wait until next Step) to report HeadDropped +
            // FOLEY_LIMBS_POP (DamageStates.SoundCue) on the same hit tick T. The newspaper
            // head uses damageStates.HeadParticle + glasses extra in presentation, not the
            // generic MowerSquash.HeadParticle. At T+51 HeadDropped is already true, so
            // CompleteMowerSquash only sets the Arm pending.
            if (actor.ConsumeHeadDropPending())
            {
                host.ReportActorEvent(new ActorEvent(
                    ActorEventType.HeadDropped, actor.Handle, actor.ActorId, 0, actor.Health, actor.MaxHealth, 0, actor.X, actor.Y));
                if (actor.Definition.DamageStates?.SoundCue is { Length: > 0 } headCue)
                    host.PlayCue(headCue);
                if (actor.Definition.Pogo is not null)
                {
                    actor.GetComponent<PogoComponent>()?.PogoBreak(actor, new ActorContext(actor, host), false);
                    // PogoBreak sets Phase=Walking for its normal plant-head path; MowDown sets
                    // PHASE_ZOMBIE_MOWERED after DropHead, which the port models as Dying +
                    // MowerSquashStarted. Restore Dying so the squash remains the active phase.
                    actor.Phase = ActorPhase.Dying;
                }
            }
            // r66 Zombie::MowDown ends with DropLoot() (after MOWERED is set, before UpdateMowered).
            RequestZombieLoot(actor, host, ZombieLootReason.MowerSquash);
            host.ReportActorEvent(new ActorEvent(
                ActorEventType.Died, actor.Handle, actor.ActorId, 0, actor.Definition.LegacyIndex, actor.Row, 0, actor.X, actor.Y));
            return true;
        }

        // Original DropArm/DropHead both play FOLEY_LIMBS_POP at the threshold-crossing tick.
        // The visual handler turns these events into the arm/head particle at the next sync.
        if (died && actor.IsPlant)
        {
            // Zombie::EatPlant (GOTY Zombie.cpp:7115-7121): health<=0 -> SOUND_GULP, then
            // Plant::Die() (mDead=true; no death reanim). Removing the plant here lets the
            // actor bridge drop its handle at the end of this same tick instead of waiting
            // for the 200-tick legacy expiry.
            if (kind == DamageKind.Eaten)
                host.PlayCue("gulp");
            // Plant::Die (Plant.cpp:4932-4941) TangleKelp branch: a live target is
            // DieWithLoot()ed when the plant dies from any other source (shovel, Doom...).
            ReleaseTangleKelpTargetOnPlantDeath(actor, host);
            actor.RequestRemove();
            host.ReportActorEvent(new ActorEvent(
                ActorEventType.Died, actor.Handle, actor.ActorId, 0, actor.Definition.LegacyIndex, actor.Row, 0, actor.X, actor.Y));
            return true;
        }

        if (actor.ConsumeArmDropPending())
        {
            host.ReportActorEvent(new ActorEvent(
                ActorEventType.ArmDropped, actor.Handle, actor.ActorId, 0, actor.Health, actor.MaxHealth, 0, actor.X, actor.Y));
            if (actor.Definition.DamageStates?.SoundCue is { Length: > 0 } armCue)
                host.PlayCue(armCue);
        }

        if (actor.ConsumeHeadDropPending())
        {
            host.ReportActorEvent(new ActorEvent(
                ActorEventType.HeadDropped, actor.Handle, actor.ActorId, 0, actor.Health, actor.MaxHealth, 0, actor.X, actor.Y));
            if (actor.Definition.DamageStates?.SoundCue is { Length: > 0 } headCue)
                host.PlayCue(headCue);
            // W4 Z_19: Zombie::DropHead 3566-3570 calls PogoBreak(theDamageFlags) for a POGO
            // (before the head particle); bit 16 suppresses the stick particle only.
            if (actor.Definition.Pogo is not null)
                actor.GetComponent<PogoComponent>()?.PogoBreak(actor, new ActorContext(actor, host),
                    flags.HasFlag(DamageFlags.DoesntLeaveBody));
        }

        // r66 Zombie::UpdateDamageStates: DropArm -> DropHead -> DropLoot happens as soon as the
        // head threshold is first crossed, BEFORE PlayDeathAnim's StopEating/death-rate rolls.
        // A lethal hit that crosses the threshold in the same TakeDamage reuses this one roll
        // (mDroppedLoot); a later DropLoot after PlayDeathAnim is then a no-op.
        if (actor.IsZombie && actor.HeadDropped && !headBeforeDamage)
        {
            RequestZombieLoot(actor, host, ZombieLootReason.HeadThreshold);
            // W4 Z_18: Zombie::UpdateDamageStates 3925 StopZombieSound on DropHead.
            actor.GetComponent<DiggerComponent>()?.StopSoundIfPlaying(actor, host);
        }

        if (died)
        {
            // R52 source BungeeDie is called from DieNoLoot at actual removal, not on the
            // lethal hit. Cleanup now lives in the removal path (bridge removal callback);
            // GRABBING/RISING plants stay attached through the dying/death timeline as source.
            actor.BeginDeath(host);
            // Zombie::PlayDeathAnim 8959-8962: DropShield(1U) for every still-attached shield
            // after StopEating and before the death reanim. The data-driven Death contract is
            // the project's PlayDeathAnim timeline; actors without it keep their legacy path.
            // Immediate DieNoLoot (DoesntLeaveBody) returns before DropShield in the original.
            if (actor.IsZombie && actor.HasOriginalDeathTimeline && !actor.ImmediateBodyRemoval &&
                !actor.MowerSquashStarted)
            {
                var droppedShieldType = actor.DropShieldAtDeath();
                // DropShield type NEWSPAPER always plays FOLEY_NEWSPAPER_RIP (GOTY 7586-7589)
                // for flags=1, including a BypassShield lethal hit whose newspaper was intact.
                if (droppedShieldType == ArmorFoley.ShieldNewspaper)
                {
                    host.PlayCue(ArmorFoley.NewspaperRipCue);
                    // PlayDeathAnim calls DropShield(1U): flags 1 has neither DoesntLeaveBody nor
                    // BypassShield, so the attached surprise is also emitted (raw mPos -11,0).
                    ReportNewspaperSurprise(actor, host);
                }
            }
            // r66: TakeDamage tail: PlayDeathAnim(theDamageFlags); DropLoot(); (after the death
            // clip/StopEating rolls). Sticky prevents a second Rand(30000) when HeadThreshold won.
            if (actor.IsZombie)
                RequestZombieLoot(actor, host, ZombieLootReason.NormalDeath);
            // W4 Z_19: Zombie::PlayDeathAnim 8951-8954 clears the POGO altitude before the
            // death clip starts; a bouncing pogo otherwise keeps its last flight altitude.
            actor.GetComponent<PogoComponent>()?.OnDeathStart(actor);
            host.ReportActorEvent(new ActorEvent(
                ActorEventType.Died, actor.Handle, actor.ActorId, 0, actor.Definition.LegacyIndex, actor.Row, 0, actor.X, actor.Y));
        }

        return died;
    }

    /// <summary>Plant::Squish 2321-2359 (Zamboni/Zombie::CheckSquish DRIVE_OVER):
    /// - awake CherryBomb/Jalapeno/DoomShroom/IceShroom call DoSpecial now;
    /// - awake PotatoMine not STATE_NOTREADY calls DoSpecial now;
    /// - Squash not STATE_NOTREADY is never squished (source returns);
    /// - otherwise mSquished=true, mDisappearCountdown=500, FOLEY_SQUISH, clear eaten feedback.
    /// The squish host bridge calls this per plant instead of dealing 1e6 damage. Returns true
    /// when the plant either ran DoSpecial or entered the 500-tick squished state.</summary>
    public static bool SquishPlant(ActorInstance plant, ActorContext context)
    {
        if (plant is null || !plant.IsPlant || !plant.IsAlive || plant.IsPreview || plant.Squished)
            return false;
        if (!plant.Sleeping)
        {
            if (plant.GetComponent<FuseExplosionComponent>() is { } fuse)
                return fuse.TriggerSpecial(plant, context);
            if (plant.GetComponent<DoomBlastComponent>() is { } doom)
                return doom.TriggerSpecial(plant, context);
            if (plant.GetComponent<IceBlastComponent>() is { } ice)
                return ice.TriggerSpecial(plant, context);
            if (plant.GetComponent<ProximityMineComponent>() is { } mine &&
                plant.State != ProximityMineComponent.StateBuried)
                return mine.TriggerSpecial(plant, context);
        }
        if (plant.GetComponent<SquashComponent>() is not null &&
            plant.State != SquashComponent.StateNotReady)
            return false;
        plant.Squished = true;
        plant.SquishDisappearCountdown = 500;
        plant.RecentlyEatenCountdown = 0;
        plant.EatenFlashCountdown = 0;
        context.Cue("squish");
        // Plant::Squish 2373-2376: I,Zombie drops the sunflower's remaining sun right here.
        context.Host.IZombiePlantDropRemainingSun(plant);
        return true;
    }

    /// <summary>
    /// Zombie::ApplyBurn bridge (local 1.0.0.1051 FUN_00532b70; Board::KillAllZombiesInRadius
    /// burn=true at 0x41d8a0). Uses BurnDefinition (optional per-actor "burn" data, defaults
    /// threshold 1800, damage 1800, flags 0x12 = HitsShieldAndBody|DoesntLeaveBody):
    ///   BODY health &gt;= Threshold (or boss type 0x19) → TakeDamage(profile.Damage, profile.Flags)
    ///     through the ordinary pipeline; no charred reanim. Armor routes exactly like TakeDamage.
    ///   BODY health &lt; Threshold → charred death: the threshold never reads shield/helmet
    ///     health; Health is not subtracted through armor. The zombie is removed at once
    ///     (DieWithLoot) while an independent Zombie_charred reanimation plays its 43-frame clip
    ///     at mAnimRate *= RandRangeFloat(RateMin, RateMax). That roll consumes one shared host
    ///     RNG draw and is stored in State.AshRateFactor for the presentation node.
    /// Armor health is left untouched on the charred branch.
    /// </summary>
    public static bool ApplyBurn(ActorInstance actor, IActorHost host, DamageKind kind = DamageKind.Explosion)
    {
        ArgumentNullException.ThrowIfNull(actor);
        ArgumentNullException.ThrowIfNull(host);
        // Zombie::ApplyBurn 8670 only rejects mDead / PHASE_ZOMBIE_BURNED. Dying is NOT
        // rejected here: the immediate phase table 8694-8711 sends DYING to DieWithLoot
        // (fire/explosion masks 127 include DAMAGES_DYING). Normal TakeDamage paths remain
        // IsAlive-gated; this is the ApplyBurn-only exception (R5-02).
        if (!actor.IsZombie || actor.RemoveRequested || actor.Phase == ActorPhase.Dead ||
            actor.IsBurnedPhase || actor.IsBobsledBurned || actor.AshDeathStarted)
            return false;
        if (!actor.IsAlive && actor.Phase != ActorPhase.Dying)
            return false;
        var profile = actor.Definition.Burn ?? BurnDefinition.Default;
        // Zombie::ApplyBurn 8673-8677: the BODY-health threshold / boss check is the FIRST
        // branch in the source; it TakeDamage()s and returns before any phase check.
        if (actor.BodyHealth >= profile.Threshold || actor.Definition.LegacyIndex == 0x19)
            return ApplyDamage(actor, profile.Damage, kind, host, profile.Flags);
        // Zombie::ApplyBurn 8685-8688: if mIceTrapCounter>0 RemoveIceTrap() (the trap counter only;
        // the chill count is cleared separately by BurnRow/FirePea RemoveColdEffects).
        if (actor.IceTrapTicks > 0)
            actor.IceTrapTicks = 0;
        // R52 Zombie.cpp 8692: BungeeDropPlant runs before the immediate/burned/charred branch.
        // GRABBING clears the grabbed plant/target relation; RISING remains held for BungeeDie.
        if (actor.IsBungeeZombie)
            BungeeComponent.DropPlantOnBurn(actor, host);
        // r122 Zombie::ApplyBurn 8694-8711: a zombie in one of those phases (or mInPool) calls
        // DieWithLoot() immediately: no charred reanimation, no RandRangeFloat(0.9,1.1) shared
        // RNG draw and no AshDeath event. DieWithLoot's regular DropLoot still runs.
        // Source order: this immediate table precedes the else-if that contains bobsled/flying/
        // headless/Yeti, so a DYING sled member takes DieWithLoot/BobsledDie, not BobsledBurn.
        if (ApplyBurnDiesImmediately(actor))
            return DieWithLoot(actor, host);
        // Zombie::ApplyBurn 8712-8724/8812-8815: a team that still owns its sled does not
        // spawn a charred corpse. Each member enters PHASE_ZOMBIE_BURNED (300 ticks), calls
        // DropLoot at that transition, and BobsledDie kills all members when the counter ends.
        if (actor.IsBobsledTeamWithSled)
            return ApplyBobsledTeamBurn(actor, host, kind, profile);
        if (actor.AshDeathStarted)
            return false;
        // W4 Z_17: Zombie::ApplyBurn 8712-8730: IsFlying() takes the PHASE_ZOMBIE_BURNED branch
        // instead of the charred corpse: SetAnimRate(0), mPhaseCounter=300, mJustGotShotCounter=0,
        // DropLoot, propeller stop. UpdateBurn 4302-4309 counts down and DieWithLoot at zero.
        if (actor.Flying)
        {
            BeginFlyingBalloonBurn(actor, host);
            host.ReportActorEvent(new ActorEvent(
                ActorEventType.Damaged, actor.Handle, actor.ActorId, 0, profile.Damage, 0, (int)kind, actor.X, actor.Y,
                (int)DamageFlags.Burn));
            return true;
        }
        // Zombie.cpp 8712-8730: ZombieType YETI / !mHasHead (and the unported Bungee/
        // Zombotany) take the SAME PHASE_ZOMBIE_BURNED branch as IsFlying: SetAnimRate(0),
        // phase BURNED, counter 300, JustGotShotCounter 0, DropLoot. The body stays alive-
        // looking (Health untouched, no charred reanimation, no AshDeath, NO shared RNG
        // RandRangeFloat(.9,1.1)); UpdateBurn counts down and DieWithLoot at zero.
        if (actor.HeadDropped || actor.Definition.Yeti is not null || actor.IsBungeeZombie)
        {
            BeginBurnedPhase(actor, host);
            host.ReportActorEvent(new ActorEvent(
                ActorEventType.Damaged, actor.Handle, actor.ActorId, 0, profile.Damage, 0, (int)kind, actor.X, actor.Y,
                (int)DamageFlags.Burn));
            return true;
        }
        if (!actor.ApplyBurn())
            return false;
        var rate = profile.RateMin + (float)host.Rng.NextFloatRange(profile.RateMax - profile.RateMin);
        actor.SetAshRateFactor(rate);
        if (actor.Definition.Digger is { } diggerBurn)
        {
            // W4 Z_18 Zombie::ApplyBurn 8745-8781: walking backwards shifts the charred X +14;
            // WALKING_WITHOUT_AXE selects anim_crumble_noaxe, otherwise anim_crumble.
            actor.AshCorpseExtraOffsetX = DiggerComponent.IsWalkingBackwards(actor)
                ? diggerBurn.CharredBackwardsOffsetX : 0f;
            actor.AshAnimationOverride = actor.State == DiggerComponent.StateWalkingWithoutAxe
                ? diggerBurn.CharredNoAxeAnimation : diggerBurn.CharredAnimation;
        }
        // r66 Zombie::ApplyBurn charred branch: after the RandRangeFloat(0.9,1.1) rate roll,
        // DieWithLoot() at the end of the branch raises DropLoot. Heavy/boss branch went through
        // ApplyDamage above and was already covered by the ordinary death call sites.
        RequestZombieLoot(actor, host, ZombieLootReason.AshDeath);
        host.ReportActorEvent(new ActorEvent(
            ActorEventType.Damaged, actor.Handle, actor.ActorId, 0, profile.Damage, 0, (int)kind, actor.X, actor.Y,
            (int)DamageFlags.Burn));
        host.ReportActorEvent(new ActorEvent(
            ActorEventType.AshDeath, actor.Handle, actor.ActorId, 0, (int)MathF.Round(rate * 1000f), 0, 0,
            actor.X + actor.Definition.VisualRootOffsetX + profile.OffsetX,
            actor.Y + actor.Definition.VisualRootOffsetY + profile.OffsetY, (int)DamageFlags.Burn));
        host.ReportActorEvent(new ActorEvent(
            ActorEventType.Died, actor.Handle, actor.ActorId, 0, actor.Definition.LegacyIndex, actor.Row, 0, actor.X, actor.Y));
        return true;
    }

    /// <summary>r122 Zombie::ApplyBurn 8694-8711 immediate-DieWithLoot conditions. All are
    /// phase/state predicates of this port's actor model (never an actor/level id):
    /// PHASE_ZOMBIE_DYING, PHASE_POLEVAULTER_IN_VAULT, PHASE_RISING_FROM_GRAVE,
    /// PHASE_DANCER_RISING, PHASE_DOLPHIN_INTO_POOL, PHASE_DOLPHIN_IN_JUMP,
    /// PHASE_DOLPHIN_RIDING, PHASE_SNORKEL_INTO_POOL, PHASE_ZOMBIE_MOWERED, or mInPool.
    /// (Unimplemented digger/imp/bungee phases have no actor in the roster.)</summary>
    private static bool ApplyBurnDiesImmediately(ActorInstance actor) =>
        actor.InPool || actor.GraveRising || actor.Underground || actor.OffGroundOnly || actor.MowerSquashStarted ||
        // R163 GOTY Zombie::ApplyBurn 8694-8711 lists PHASE_IMP_GETTING_THROWN in the immediate
        // DieWithLoot table: a thrown Imp is removed with no charred corpse / burn phase.
        (actor.IsZombie && actor.Definition.HasComponent("imp") && actor.State == ImpComponent.StateThrown) ||
        actor.Phase is ActorPhase.Vaulting or ActorPhase.Dying
            or ActorPhase.EnteringPool or ActorPhase.DolphinIntoPool or ActorPhase.DolphinRiding
            or ActorPhase.DolphinInJump;

    /// <summary>BobsledBurn 7362-7382 / ApplyBurn 8712-8724: leader first then followers 0..2, each once, each transitions to burned and raises its single DropLoot request.</summary>
    private static bool ApplyBobsledTeamBurn(ActorInstance actor, IActorHost host, DamageKind kind,
        BurnDefinition profile)
    {
        var team = BobsledTeamMembers(actor, host);
        var any = false;
        foreach (var member in team)
        {
            if (!member.IsAlive || member.IsBobsledBurned)
                continue;
            if (member.BodyHealth >= profile.Threshold || member.Definition.LegacyIndex == 0x19)
            {
                any |= ApplyDamage(member, profile.Damage, kind, host, profile.Flags);
                continue;
            }
            member.BeginBobsledBurned(300);
            RequestZombieLoot(member, host, ZombieLootReason.BobsledBurn);
            any = true;
        }
        return any;
    }

    /// <summary>UpdateBurn 4302-4308: decrement then DieWithLoot at zero.</summary>
    private static void StepBobsledBurn(ActorInstance actor, IActorHost host)
    {
        actor.AgeTicks++; // Zombie::Update 4315 also in PHASE_ZOMBIE_BURNED
        if (actor.BobsledPhaseCounter > 0)
            actor.BobsledPhaseCounter--;
        if (actor.BobsledPhaseCounter <= 0)
            DieWithLoot(actor, host);
    }

    /// <summary>Bobsled team in source order: leader then follower slots 0..2. Called before
    /// clearing relations; FindActor supplies the live actors.</summary>
    private static List<ActorInstance> BobsledTeamMembers(ActorInstance actor, IActorHost host)
    {
        var team = new List<ActorInstance>(4);
        if (!actor.IsZombie || !actor.Definition.HasComponent("bobsled"))
            return team;
        var leader = actor.BobsledLeaderHandle != 0 ? host.FindTeamActor(actor.BobsledLeaderHandle) : actor;
        if (leader is null)
            leader = actor;
        var seen = new HashSet<long>();
        void Add(ActorInstance? member)
        {
            if (member is null || !member.Definition.HasComponent("bobsled")) return;
            if (seen.Add(member.Handle)) team.Add(member);
        }
        Add(leader);
        Add(host.FindTeamActor(leader.BobsledFollower0));
        Add(host.FindTeamActor(leader.BobsledFollower1));
        Add(host.FindTeamActor(leader.BobsledFollower2));
        return team;
    }

    /// <summary>DieNoLoot 7426-7440 -> BobsledDie 7333-7360. actor already called DieWithLoot;
    /// kill every other still-alive team member with no loot/RNG and report each Died. The
    /// leader's follower IDs remain intact until the actor is removed, mirroring the source
    /// recursion guard (mDead set before BobsledDie).</summary>
    private static void KillBobsledTeamNoLoot(ActorInstance actor, IActorHost host)
    {
        if (!actor.IsZombie || !actor.Definition.HasComponent("bobsled") || !actor.IsBobsledTeamWithSled)
            return;
        var team = BobsledTeamMembers(actor, host);
        foreach (var member in team)
        {
            if (ReferenceEquals(member, actor) || member.RemoveRequested)
                continue;
            if (!member.DieWithLoot())
                continue;
            host.ReportActorEvent(new ActorEvent(
                ActorEventType.Died, member.Handle, member.ActorId, 0, member.Definition.LegacyIndex,
                member.Row, 0, member.X, member.Y));
        }
    }

    /// <summary>
    /// Zombie::TakeHelmDamage path (e.g. Wall-nut Bowling normal nut vs a helmeted zombie):
    /// subtract up to `damage` from the helmet only, discard any overflow, never damage body/
    /// limbs or report Died. Returns the armor HP actually absorbed and emits one Damaged
    /// event (A = absorbed, Flags = HelmetOnly) only when helmet health was reduced.
    /// </summary>
    public static int ApplyHelmetOnlyDamage(ActorInstance actor, int amount, IActorHost host,
        DamageFlags flags = DamageFlags.None)
    {
        ArgumentNullException.ThrowIfNull(actor);
        ArgumentNullException.ThrowIfNull(host);
        var absorbed = actor.ApplyHelmetOnlyDamage(amount, flags);
        if (absorbed <= 0)
            return 0;
        host.ReportActorEvent(new ActorEvent(
            ActorEventType.Damaged, actor.Handle, actor.ActorId, 0, absorbed, actor.Health,
            (int)DamageKind.Normal, actor.X, actor.Y, (int)DamageFlags.HelmetOnly));
        return absorbed;
    }

    /// <summary>
    /// Dedicated Zombie::TakeShieldDamage path (GOTY Zombie.cpp:7607-7631 + DropShield
    /// 7546-7604): used by Wall-nut Bowling's non-door shields, TakeShieldDamage(400, 0).
    /// Subtracts only the shield pool; the overflow is discarded and never reaches helmet
    /// or body. Mirrors TakeShieldDamage's own foley gate (DOOR/LADDER only, suppressed by
    /// DoesntCauseFlash / HitsShieldAndBody), the newspaper DropShield side effects
    /// (StopEating roll + FOLEY_NEWSPAPER_RIP when the shield reaches zero; the newspaper
    /// component enters MADDENING on its next PreTick from ShieldHealth == 0) and reports
    /// one Damaged event with the absorbed shield HP. Returns absorbed shield HP (0 = no
    /// living shield-bearing zombie / invalid amount), so the caller can discard overflow.
    /// </summary>
    public static int ApplyShieldOnlyDamage(ActorInstance actor, int amount, IActorHost host,
        DamageFlags flags = DamageFlags.None)
    {
        ArgumentNullException.ThrowIfNull(actor);
        ArgumentNullException.ThrowIfNull(host);
        if (amount <= 0 || !actor.IsAlive || !actor.IsZombie || actor.ShieldHealth <= 0)
            return 0;
        var shieldTypeBefore = actor.ShieldType;
        // TakeShieldDamage 0x530c50 plays FOLEY_SHIELD_HIT for DOOR/LADDER inside the
        // damage routine itself; NEWSPAPER is silent here (rip belongs to DropShield).
        if (ArmorFoley.PlaysShieldHit(shieldTypeBefore, flags))
            host.PlayCue(ArmorFoley.ShieldHitCue);
        var newspaperRip = shieldTypeBefore == ArmorFoley.ShieldNewspaper &&
                           !flags.HasFlag(DamageFlags.BypassShield) &&
                           !flags.HasFlag(DamageFlags.DoesntLeaveBody);
        var wasEatingBeforeShieldDrop = actor.EatingActive;
        var absorbed = actor.ApplyShieldOnlyDamage(amount, flags);
        if (absorbed <= 0)
            return 0;
        if (newspaperRip && actor.ShieldHealth <= 0)
        {
            // DropShield NEWSPAPER calls StopEating BEFORE switching phase to MADDENING
            // and playing the rip cue. StopEating -> StartWalkAnim(20) rolls speed + Rand(2)
            // on the shared RNG while the phase is still READING; keep that draw order.
            if (wasEatingBeforeShieldDrop && actor.IsAlive)
            {
                actor.GetComponent<WalkerComponent>()?.RollStopEatingForDeath(actor, host);
                actor.Phase = ActorPhase.Walking;
                actor.AttackCooldown = 0;
                actor.EatAnimTime = 0f;
                actor.EatAnimLastTime = -1f;
                actor.WalkDeltaX = 0f;
            }
            host.PlayCue(ArmorFoley.NewspaperRipCue);
            ReportNewspaperSurprise(actor, host);
        }
        host.ReportActorEvent(new ActorEvent(
            ActorEventType.Damaged, actor.Handle, actor.ActorId, 0, absorbed, actor.Health,
            (int)DamageKind.Normal, actor.X, actor.Y, (int)flags));
        return absorbed;
    }

    /// <summary>Choose the original off-board idle variant once (same Actor for preview and AI-disabled battle).</summary>
    public static void ChooseIdle(ActorInstance actor, IActorHost host)
    {
        if (actor.IdleChosen || actor.Definition.Idle is not { } idle)
            return;

        // Local LoadReanim 0x5244db..0x5244f5 (row == -2/-3): Rand(4) is drawn BEFORE the
        // anim_idle2 existence check. It must be consumed even when the definition has no
        // variant idle track (Z_05 idle.variantAnimation is empty): only the clip selection
        // is gated on the track existing, not the RNG draw.
        var variantRoll = host.Rng.NextBelow(4);
        var useVariant = !string.IsNullOrWhiteSpace(idle.VariantAnimation) && variantRoll > 0;
        actor.IdleAnimation = useVariant ? idle.VariantAnimation : idle.Animation;
        var min = useVariant ? idle.VariantRateMin : idle.AnimationRateMin;
        var max = useVariant ? idle.VariantRateMax : idle.AnimationRateMax;
        actor.IdleRateFps = min + (float)host.Rng.NextFloatRange(Math.Max(0f, max - min));
        actor.IdleStartNormalized = (float)host.Rng.NextFloatRange(idle.StartTimeMax);
        actor.IdleChosen = true;
    }

    /// <summary>Zombie::ApplyChill 7526-7544: CanBeChilled() gate first, then max(ticks) and
    /// speed factor. Returns true only on the 0→positive FOLEY_FROZEN transition.</summary>
    public static bool ApplyChill(ActorInstance actor, int ticks, float speedFactor) =>
        // The snow-pea chill is applied by the port before damage; the source applies it inside
        // TakeDamage's DAMAGE_FREEZE branch, which returns early in JACK POPPING (7977-7980).
        // IceBlastComponent calls zombie.ApplyChill directly (source HitIceTrap 8398), so the
        // original "chilled but never frozen" Ice-shroom state for a popping Jack is preserved.
        IceTrapRules.CanBeChilled(actor) && !actor.DamageImmune && actor.ApplyChill(ticks, speedFactor);

    /// <summary>W5 M3 Zombie::ApplyButter 8524-8532: sets mButteredCounter=400 unless the
    /// zombie cannot be frozen (dead/no head; zamboni/boss/tanglekelp/bobsled-with-sled/
    /// flying are excluded by the source). While positive IsImmobilizied skips actions.</summary>
    public static bool ApplyButter(ActorInstance actor, IActorHost? host = null)
    {
        // R106: source Zombie.cpp 8524-8532 uses the shared CanBeFrozen gate (CanBeChilled
        // plus phase exclusions; BUNGEE is allowed only in PHASE_BUNGEE_AT_BOTTOM). CATAPULT
        // is not excluded by ApplyButter; Only the explicit post-gate families below are.
        if (actor is null || !actor.IsZombie || actor.HeadDropped || !IceTrapRules.CanBeFrozen(actor))
            return false;
        if (actor.Definition.HasComponent("zamboni") || actor.IsBossZombie ||
            actor.IsTangleKelpTarget || actor.IsBobsledTeamWithSled || actor.Flying)
            return false;
        actor.ButteredCounter = 400;
        // Zombie::ApplyButter 8532-8537: the buttered zombie's mRelatedZombieID link is cleared
        // in both directions. For a BACKUP_DANCER this is the original leave-the-troupe bug:
        // its RelatedLeaderHandle becomes 0, so after the 400-tick thaw it no longer shares the
        // troupe chill (IsMovingAtChilledSpeed -> mRelatedZombieID) nor the group pause
        // (ZombieNotWalking -> mRelatedZombieID). The leader's mFollowerZombieID slot
        // (FollowerHandles[i]) is deliberately left pointing at it: source only nulls
        // mRelatedZombieID, never the leader's slot, so the slot is never resummoned and the
        // rest of the troupe still listens to that slot for pause/chill.
        if (actor.RelatedLeaderHandle != 0)
        {
            var butterRelated = host?.FindActor(actor.RelatedLeaderHandle);
            if (butterRelated is not null)
                butterRelated.RelatedLeaderHandle = 0;
            actor.RelatedLeaderHandle = 0;
            actor.SummonSlot = -1;
        }
        // :8561-8562 ApplyButter tail: UpdateAnimSpeed(); StopZombieSound();
        // Stop looping Jack/Digger/Dancer/Target cues now; buttered components stay frozen
        // (global butterFrozen gate in Step) until the 400-tick countdown reaches zero.
        if (host is not null) StopZombieSoundAtDieNoLoot(actor, host);
        // :8533-8538 clear a bungee related-zombie relation in both directions.
        if (actor.BungeeRelatedHandle != 0)
        {
            var related = host?.FindActor(actor.BungeeRelatedHandle);
            if (related is not null) related.BungeeRelatedHandle = 0;
            actor.BungeeRelatedHandle = 0;
        }
        // :8540-8547 POGO: reset altitude to ground (port has no reachable HIGH_GROUND cell).
        if (actor.Definition.Pogo is not null)
            actor.Altitude = 0f;
        // :8548-8562 BALLOON propeller off / Zombotany head rate0 / UpdateAnimSpeed /
        // StopZombieSound are presentation/runtime side effects; the CanBeFrozen gate above
        // already excludes a flying balloon (only a non-flying walking balloon can reach here).
        return true;
    }

    /// <summary>GOTY Zombie::CheckForBoardEdge 4546: IsWalkingBackwards() &amp;&amp; mPosX &gt; 850 → DieNoLoot.</summary>
    public const float MindControlledBoardExitX = 850f;

    /// <summary>
    /// GOTY Zombie::AnimateChewSound 4838-4849 Hypno-shroom trigger: FOLEY_FLOOP, plant Die,
    /// StartMindControlled(zombie) (SOUND_MINDCONTROLLED), PARTICLE_MIND_CONTROL at zombie+(60,40)
    /// with renderOrder+1, mVelX=0.17, mAnimTicksPerFrame=18. Called by WalkerComponent at the
    /// eat-reanim timed event while the plant is awake. Returns false when the plant is asleep
    /// or either actor is invalid/already controlled (then the normal chew path continues).
    /// </summary>
    public static bool Charm(ActorInstance? plant, ActorInstance? zombie, IActorHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        if (plant is null || zombie is null || !plant.IsPlant || !plant.IsAlive || plant.Sleeping)
            return false;
        if (!zombie.IsZombie || !zombie.IsAlive || zombie.MindControlled)
            return false;
        if (plant.GetComponent<CharmOnBiteComponent>() is not { } charm)
            return false;
        host.PlayCue(charm.CharmCue);
        // aPlant->Die(): no death animation, no gulp; Report Died keeps the scene event stream consistent.
        plant.RequestRemove();
        host.ReportActorEvent(new ActorEvent(ActorEventType.Died, plant.Handle, plant.ActorId, 0,
            plant.Definition.LegacyIndex, plant.Row, 0, plant.X, plant.Y));
        return StartMindControlled(zombie, host, charm);
    }

    /// <summary>GOTY Zombie::StartMindControlled 6991-7031 + AnimateChewSound 4843-4849 for the 2-x zombie set.</summary>
    public static bool StartMindControlled(ActorInstance? zombie, IActorHost host, CharmOnBiteComponent? charm = null)
    {
        ArgumentNullException.ThrowIfNull(host);
        if (zombie is null || !zombie.IsZombie || !zombie.IsAlive || zombie.MindControlled)
            return false;
        var controlCue = charm?.ControlCue ?? "mindcontrolled";
        if (controlCue.Length > 0)
            host.PlayCue(controlCue);
        zombie.MindControlled = true;
        // R164 Zombie::StartMindControlled 6991-7030: Dancer clears its mFollowerZombieID
        // slots (then re-summons as a charmed dancer); a backup clears its leader slot and
        // its own mRelatedZombieID. The dance state machine itself continues unchanged.
        NightZombieRules.OnStartMindControlled(zombie, host);
        zombie.Speed = charm?.CharmSpeed ?? 0.17f;
        zombie.MindControlAnimTicksPerFrame = charm?.AnimTicksPerFrame ?? 18;
        host.ReportActorEvent(new ActorEvent(ActorEventType.MindControlled, zombie.Handle, zombie.ActorId,
            0, 0, 0, 0, zombie.X, zombie.Y));
        var particle = charm?.Particle ?? "mind_control";
        if (!string.IsNullOrEmpty(particle))
        {
            var px = charm?.ParticleOffsetX ?? 60f;
            var py = charm?.ParticleOffsetY ?? 40f;
            var pz = charm?.ParticleZOffset ?? 1;
            host.ReportActorEvent(new ActorEvent(ActorEventType.Particle, zombie.Handle, zombie.ActorId, 0,
                ActorRenderOrderRules.ZombieEffectZ(zombie), 0, 0, zombie.X + px, zombie.Y + py, 0, particle));
        }
        return true;
    }

    /// <summary>Zombie::MowDown 8603-8616 puff branch, non-pool rows: DropHead(0), DropArm(0),
    /// DropHelm(0), DropShield(0) BEFORE DieWithLoot. Sets the same persistent/pending flags as
    /// the damage-threshold drops and reports the HeadDropped/ArmDropped events + limb-pop cue;
    /// the bridge then syncs visuals so limb and armor particles are created before the body is
    /// removed on the same tick. Guarded by the actor drop methods (CanLoseBodyParts etc).
    /// Pool rows skip all four Drop* calls exactly like source mPlantRow==PLANTROW_POOL.</summary>
    public static bool ApplyMowDownPuffDropParts(ActorInstance actor, IActorHost host)
    {
        if (actor is null || !actor.IsZombie || host is null)
            return false;
        if (host.IsWaterRow(actor.Row))
            return false;
        var any = false;
        var cue = actor.Definition.DamageStates?.SoundCue;
        if (actor.DropHeadForMowDownPuff())
        {
            host.ReportActorEvent(new ActorEvent(
                ActorEventType.HeadDropped, actor.Handle, actor.ActorId, 0, actor.Health, actor.MaxHealth, 0, actor.X, actor.Y));
            if (cue is { Length: > 0 } headCue) host.PlayCue(headCue);
            if (actor.Definition.Pogo is not null)
                actor.GetComponent<PogoComponent>()?.PogoBreak(actor, new ActorContext(actor, host), false);
            any = true;
        }
        if (actor.DropArmForMowDownPuff())
        {
            host.ReportActorEvent(new ActorEvent(
                ActorEventType.ArmDropped, actor.Handle, actor.ActorId, 0, actor.Health, actor.MaxHealth, 0, actor.X, actor.Y));
            if (cue is { Length: > 0 } armCue) host.PlayCue(armCue);
            any = true;
        }
        if (actor.DropHelmForMowDownPuff()) any = true;
        var droppedShield = actor.DropShieldForMowDownPuff();
        if (droppedShield != 0)
        {
            any = true;
            // R8-V2: MowDown DropShield(0) is followed in the SAME call stack by DieWithLoot ->
            // DieNoLoot -> AttachmentDie -> ReanimationDie; the source AddAttachedReanim surprise
            // is created and destroyed before any Update/Draw, so it is NEVER visible. Keep only
            // the audible rip cue (and shield depleted particle from ApplyArmorAppearance).
            if (droppedShield == ArmorFoley.ShieldNewspaper)
                host.PlayCue(ArmorFoley.NewspaperRipCue);
        }
        return any;
    }

    /// <summary>Zombie.cpp 7586-7590 DropShield(NEWSPAPER) flags 0/1: PlayFoley rip plus
    /// AddAttachedReanim(-11, 0, REANIM_ZOMBIE_SURPRISE). AddAttachedReanim 8366-8377 uses
    /// raw mPos (mX-11, mY+0), NOT the sprite visualRootOffset; this visible one-shot is only
    /// for the normal live-shield-break / death-DropShield paths (MowDown same-tick DieWithLoot
    /// kills its attachment before a frame; callers there must NOT use this helper).</summary>
    private static void ReportNewspaperSurprise(ActorInstance actor, IActorHost host)
    {
        host.ReportActorEvent(new ActorEvent(ActorEventType.OneShotReanim, actor.Handle, actor.ActorId, 0,
            RowBandZ.ZombieLimb(actor.Row), 0, 0, actor.X - 11f, actor.Y, 0, "Zombie_surprise||12|0", Attached: true));
    }

    /// <summary>
    /// Zombie::DieWithLoot for instant-removal attacks (Chomper bite; local 1.0.0.1051
    /// 0x4614f9 calls 0x5302f0). No damage pipeline, no death timeline, no limb/armor drops:
    /// the zombie state is dead + RemoveRequested at once so the bridge frees it this tick.
    /// Emits Died only (there is no Damaged event in the original DieWithLoot).
    /// </summary>
    public static bool DieWithLoot(ActorInstance actor, IActorHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        if (actor is null || !actor.IsZombie || actor.RemoveRequested ||
            !(actor.IsAlive || actor.IsBobsledBurned || actor.IsBurnedPhase || actor.Phase == ActorPhase.Dying))
            return false;
        // Zombie::DieWithLoot = DieNoLoot(); DropLoot(). StopZombieSound runs before mDead=false
        // in source DieNoLoot 7428; BobsledDie after mDead (7437-7440).
        StopZombieSoundAtDieNoLoot(actor, host);
        if (!actor.DieWithLoot())
            return false;
        BungeeComponent.CleanupOnDeath(actor, host);
        // DieNoLoot 7437-7440 -> BobsledDie 7333-7360: a sled-team member removed by
        // DieWithLoot kills the leader and all three followers too, without individual loot.
        KillBobsledTeamNoLoot(actor, host);
        // r66 Zombie::DieWithLoot = DieNoLoot(); DropLoot(); Chomper, hammer and board-edge
        // mind-control exits all land here and now get the one real drop roll.
        RequestZombieLoot(actor, host, ZombieLootReason.DieWithLoot);
        host.ReportActorEvent(new ActorEvent(
            ActorEventType.Died, actor.Handle, actor.ActorId, 0, actor.Definition.LegacyIndex, actor.Row, 0, actor.X, actor.Y));
        return true;
    }

    /// <summary>Zombie::DieNoLoot 7426-7449 (board-edge exit CheckForBoardEdge 4544-4550):
    /// StopZombieSound -> AttachmentDie -> mDead=true -> BobsledDie, with NO DropLoot request
    /// (no zombie loot RNG, no mKilledYeti diamonds). Unlike DieWithLoot, no RequestZombieLoot.</summary>
    public static void DieNoLoot(ActorInstance actor, IActorHost host)
    {
        if (actor is null || !actor.IsZombie || actor.RemoveRequested ||
            !(actor.IsAlive || actor.IsBobsledBurned || actor.IsBurnedPhase || actor.Phase == ActorPhase.Dying))
            return;
        StopZombieSoundAtDieNoLoot(actor, host);
        if (!actor.DieWithLoot())
            return;
        BungeeComponent.CleanupOnDeath(actor, host);
        KillBobsledTeamNoLoot(actor, host);
        host.ReportActorEvent(new ActorEvent(
            ActorEventType.Died, actor.Handle, actor.ActorId, 0, actor.Definition.LegacyIndex,
            actor.Row, 0, actor.X, actor.Y));
    }

    /// <summary>Zombie::StopZombieSound 7484-7524 as used by DieNoLoot/DieWithLoot (7428).
    /// Dancer/Backup share FOLEY_DANCER: stop only when no headed, on-board, non-dead
    /// Dancer/Backup remains in the live board list (the current actor still counts while
    /// DieNoLoot runs, exactly like source's pre-mDead scan). Jack and Digger stop their own
    /// song only when mPlayingSong (component flags) is true.</summary>
    private static void StopZombieSoundAtDieNoLoot(ActorInstance actor, IActorHost host)
    {
        if (actor.Definition.Dancer is not null || actor.Definition.BackupDancer is not null)
        {
            var stopDancer = true;
            var list = host.ZombieInstances;
            for (var i = 0; i < list.Count; i++)
            {
                var z = list[i];
                if (z is null || !z.IsZombie || z.IsPreview || z.RemoveRequested || z.HeadDropped || !z.IsAlive)
                    continue;
                if (z.Definition.Dancer is null && z.Definition.BackupDancer is null)
                    continue;
                stopDancer = false;
                break;
            }
            if (stopDancer)
                host.StopCue("dancer");
        }
        actor.GetComponent<JackInTheBoxComponent>()?.StopSongIfPlaying(actor, host);
        actor.GetComponent<DiggerComponent>()?.StopSoundIfPlaying(actor, host);
    }

    /// <summary>
    /// W4 Z_17 Zombie::LandFlyer(theDamageFlags) 1647-1664. When the first stage of the balloon
    /// is spent: unless DAMAGE_DOESNT_LEAVE_BODY and only when the phase is still
    /// PHASE_BALLOON_FLYING: PlaySample(SOUND_BALLOON_POP), phase=PHASE_BALLOON_POPPING,
    /// PlayZombieReanim("anim_pop", PLAY_ONCE_AND_HOLD, 20, 24.0f). After that, regardless of
    /// flags, a pool row calls DieWithLoot() immediately; otherwise HEIGHT_FALLING.
    /// The caller is TakeFlyingDamage when mFlyingHealth reaches 0 (but it also calls here
    /// when the health was already 0, exactly like the source).
    /// </summary>
    public static void LandBalloonFlyer(ActorInstance actor, DamageFlags damageFlags, IActorHost host)
    {
        var spec = actor.Definition.Balloon;
        if (spec is null) return;
        if (!damageFlags.HasFlag(DamageFlags.DoesntLeaveBody) && actor.State == BalloonComponent.StateFlying)
        {
            if (!string.IsNullOrEmpty(spec.PopCue)) host.PlayCue(spec.PopCue);
            actor.State = BalloonComponent.StatePopping;
            actor.StateTimer = spec.PopTicks;
            actor.Phase = ActorPhase.BalloonPopping;
        }
        if (host.IsWaterRow(actor.Row))
        {
            DieWithLoot(actor, host);
            return;
        }
        actor.Falling = true;
    }

    /// <summary>
    /// W4 Z_17 Zombie::ApplyBurn 8712-8730 IsFlying() branch (local 0x532... GOTY 8668-8816):
    /// no charred corpse. SetAnimRate(0) (presentation holds the current pose), phase =
    /// PHASE_ZOMBIE_BURNED, mPhaseCounter=300, mJustGotShotCounter=0, DropLoot(),
    /// BalloonPropellerHatSpin(false). UpdateBurn 4302-4309: mPhaseCounter-- until 0 ->
    /// DieWithLoot. IsFlying() becomes false once the phase is BURNED, so the balloon's shadow
    /// loses the altitude addend too.
    /// </summary>
    private static void BeginFlyingBalloonBurn(ActorInstance actor, IActorHost host)
    {
        actor.State = BalloonComponent.StateBurned;
        var burnTicks = actor.Definition.Balloon?.BurnTicks ?? 300;
        actor.StateTimer = burnTicks;
        // R5-01: IsFlying() uses the same PHASE_ZOMBIE_BURNED as Yeti/!mHasHead. Mark the
        // shared phase flag so IsAlive=false (source IsDeadOrDying includes BURNED), TakeDamage
        // and a second ApplyBurn both reject it, and StepBurn owns the 300-tick countdown.
        actor.IsBurnedPhase = true;
        actor.BurnedPhaseCounter = burnTicks;
        actor.Flying = false;
        actor.Falling = false;
        actor.ShadowAddsAltitude = false;
        actor.WalkBlocked = true;
        actor.ComponentOwnsWalk = true;
        actor.JustGotShotCounter = 0;
        RequestZombieLoot(actor, host, ZombieLootReason.AshDeath);
    }

    /// <summary>Zombie.cpp 8712-8730 non-flying PHASE_ZOMBIE_BURNED branch (Yeti, !mHasHead,
    /// bungee/zombotany): SetAnimRate(0), phase BURNED, mPhaseCounter=300, mJustGotShotCounter=0,
    /// DropLoot at the transition. The body/Health stays (not charred, not removed), no
    /// RandRangeFloat(.9,1.1) is consumed and no AshDeath is reported. UpdateBurn 4302-4309
    /// decrements BurnedPhaseCounter and DieWithLoot at 0.</summary>
    private static void BeginBurnedPhase(ActorInstance actor, IActorHost host)
    {
        actor.IsBurnedPhase = true;
        actor.BurnedPhaseCounter = 300;
        actor.JustGotShotCounter = 0;
        // SetAnimRate(0) equivalent: Step returns before components/animation ticks; also
        // hold the walker ownership/velocity so any presentational sync keeps the pose.
        actor.WalkBlocked = true;
        actor.ComponentOwnsWalk = true;
        actor.WalkDeltaX = 0f;
        RequestZombieLoot(actor, host, ZombieLootReason.AshDeath);
    }

    /// <summary>UpdateBurn 4302-4309: decrement; at zero DieWithLoot (DropLoot already sticky).</summary>
    private static void StepBurnedPhase(ActorInstance actor, IActorHost host)
    {
        // Zombie::Update 4315 increments mZombieAge even in PHASE_ZOMBIE_BURNED (Dancer
        // spotlight colour is a function of AgeTicks).
        actor.AgeTicks++;
        if (actor.State == BalloonComponent.StateBurned && actor.StateTimer > 0)
            actor.StateTimer--;
        if (actor.BurnedPhaseCounter > 0)
            actor.BurnedPhaseCounter--;
        if (actor.BurnedPhaseCounter <= 0)
            DieWithLoot(actor, host);
    }

    /// <summary>r116 3-4: one 100 Hz zombie tick for a TangleKelp target. The attached
    /// anim_grab reanimation advances on the grab tick clock; after DragUnder the source
    /// ZombieHeight::HEIGHT_DRAGGED_UNDER path subtracts 1 from mAltitude each tick
    /// (Zombie::UpdateZombiePool 3295-3298) while UpdateActions still runs (not frozen).
    /// Drawing uses -mAltitude for bodyY and includes it in the waterline clip formula.
    /// </summary>
    private static void StepTangleKelpTarget(ActorInstance actor)
    {
        if (actor.TangleKelpGrabberHandle != 0)
            actor.TangleKelpGrabTicks++;
        if (actor.TangleKelpDraggedUnder && actor.IceTrapTicks <= 0)
            actor.Altitude -= 1f;
    }

    /// <summary>r119: the mPosY half of Zombie::UpdateZombiePosition, shared by walkers and
    /// phase-driven zombies. The desired Y is sampled from the current mPosX; the source moves
    /// by at most 1 px per tick, so a roof walker trails the slope without a visible snap.</summary>
    private static void StepZombieRowPosition(ActorInstance actor, IActorHost host)
    {
        var desiredY = host.GetZombieRowY(actor.X, actor.Row) + actor.RowYOffset;
        actor.Y = BoardGeometry.StepZombiePosY(actor.Y, desiredY);
    }

    /// <summary>Zombie::UpdateZombieFalling (Zombie.cpp 3327-3345): mAltitude-- until &lt;= 0,
    /// then clamp to 0 and return to HEIGHT_ZOMBIE_NORMAL (Falling=false).</summary>
    private static void StepFalling(ActorInstance actor)
    {
        // r119: pole-vaulter TallNut bonk lowers mPosY by 30 (not mAltitude). Its source
        // HEIGHT_FALLING lasts only this next UpdateZombieFalling call (mAltitude 0 -> -1 -> 0);
        // the walker is unblocked immediately and UpdateZombiePosition restores mPosY by 1/tick.
        if (actor.VaultBonkFalling)
        {
            actor.VaultBonkFalling = false;
            actor.Falling = false;
            return;
        }
        actor.Altitude -= 1f;
        if (actor.Altitude <= 0f)
        {
            actor.Altitude = 0f;
            actor.Falling = false;
        }
    }

    /// <summary>Plant::Die 4934-4941: if an on-board TANGLE_KELP dies while holding a
    /// target, the target is DieWithLoot()ed. Any damage path that kills the plant
    /// (shovel, Doom-shroom's same-cell kill, explosion) reaches this once; the normal
    /// countdown-0 path has already removed the target itself.</summary>
    public static void ReleaseTangleKelpTargetOnPlantDeath(ActorInstance plant, IActorHost host)
    {
        if (plant is null || !plant.Definition.HasComponent("tangleKelp") || plant.TargetHandle == 0)
            return;
        var target = host.FindActor(plant.TargetHandle);
        plant.TargetHandle = 0;
        if (target is null || !target.IsZombie || !target.IsAlive)
            return;
        if (target.TangleKelpGrabberHandle == plant.Handle)
            target.TangleKelpGrabberHandle = 0;
        DieWithLoot(target, host);
    }

    /// <summary>
    /// r66: raises the original Zombie::DropLoot request at most once per actor life. Previews
    /// and plants never request. The host/scene owns the roll and coin creation; bare hosts
    /// inherit the no-op IActorHost method so legacy pure actor tests keep their RNG sequence.
    /// </summary>
    private static void RequestZombieLoot(ActorInstance actor, IActorHost host, ZombieLootReason reason)
    {
        if (actor is null || host is null || !actor.IsZombie || actor.IsPreview || actor.DroppedLoot)
            return;
        actor.MarkLootDropped();
        host.ZombieLootRequested(actor, reason);
    }

    /// <summary>
    /// Local Zombie::UpdatePlaying 0x52B4D0..0x52B551. Ordinary living headless zombies
    /// (Z_01: max body health 270 &lt; 500) take 1 extra body damage when Rand(5)==0. The
    /// roll uses the shared host RNG exactly like the original global Sexy::Rand(5); it
    /// therefore stays part of board RNG consumption.
    /// </summary>
    private static void TryHeadlessBleed(ActorInstance actor, IActorHost host)
    {
        if (!actor.IsZombie || !actor.HeadDropped || !actor.IsAlive)
            return;
        if (host.Rng.NextBelow(5) != 0)
            return;
        // High-body-health zombies (Yeti 1350, Gargantuar 3000, ...) bleed 3; others bleed 1.
        // The old Yeti-only legacyIndex==0x13 ? 10 branch was always overwritten by the
        // MaxHealth >= 500 rule for the catalog's Yeti (body 1350), so it was dead.
        var damage = actor.MaxHealth >= 500 ? 3 : 1;
        // Local EN Zombie::UpdatePlaying 0x52b4d0..0x52b551 calls TakeDamage(aDamage, 9U),
        // not a plain body hit: bit0 BYPASSES_SHIELD + bit3 DOESNT_CAUSE_FLASH. Without bit3
        // this random bleed reset JustGotShotCounter=25 roughly every five ticks, leaving a
        // headless zombie permanently grey/white after its decapitation hit instead of fading
        // to normal over the original 25 ticks.
        ApplyDamage(actor, damage, DamageKind.Normal, host,
            DamageFlags.BypassShield | DamageFlags.DoesntCauseFlash);
    }

    /// <summary>R87 REVIEW24-VIS-01 / Plant.cpp 4658-4660 Plant::Fire tail: if a live
    /// FlowerPot is at this plant's invariant mPlantCol/mRow, every Fire caller's originY
    /// is lowered by 5. Uses fixed PlantStackRules.CellColumn(state), never moving X or level id.</summary>
    public static float PlantFirePotOffsetY(ActorInstance actor, IActorHost host)
    {
        if (actor is null || host is null || !actor.IsPlant || actor.IsPreview)
            return 0f;
        return host.HasFlowerPotAt(PlantStackRules.CellColumn(actor), actor.Row) ? -5f : 0f;
    }

    /// <summary>Apply the source Plant::Fire flowerpot tail to an absolute origin Y.</summary>
    public static float AdjustPlantFireOriginY(ActorInstance actor, IActorHost host, float originY)
        => originY + PlantFirePotOffsetY(actor, host);

    /// <summary>
    /// Releases the pending shot at the animation frame where the original counter hits 1.
    /// The muzzle is sampled by <see cref="Presentation.Actors.Actor"/> at that same frame;
    /// headless callers pass the fallback/local muzzle.
    /// </summary>
    public static void ReleaseShot(ActorInstance actor, IActorHost host, float muzzleX, float muzzleY)
    {
        if (actor is null || host is null || !actor.ShotReleasePending)
            return;
        if (actor.ProjectileDefinition is not { } projectile)
            return;

        var shoot = actor.ActiveShoot ?? actor.Definition.Shoot;
        // R165 SEED_LEFTPEATER (Plant.cpp 4596-4602): mirrored REPEATER head origin is
        // mX - aOffsetX + 27 (vs +aOffsetX+24 right-facing); our sampled mirrored muzzle
        // therefore maps back to original +27 offset as muzzleX-29 (see Plant.cpp 2793-2797).
        var x = shoot?.OriginX is { } originX ? actor.X + originX
            : actor.X + (actor.LeftFacingShooter ? muzzleX - 29f : muzzleX);
        var y = shoot?.OriginY is { } originY ? actor.Y + originY : actor.Y + muzzleY;
        // R87: one Plant::Fire tail for all callers (lob and straight/other non-lob alike).
        y = AdjustPlantFireOriginY(actor, host, y);
        // The owed release carries the animation frame/counter at which it reached FireTick.
        // ShotTick/ShotFrame/ShotActive may already belong to the next Repeater animation
        // restarted by FindTargetAndFire in the same 100 Hz tick (local 0x45F8A0 counter==0
        // after 0x464820 fired the animation whose mShootingCounter just reached 1).
        var shotTick = actor.PendingShotTick;
        var shotFrame = actor.PendingShotFrame;
        var pendingGeneration = actor.PendingShotGeneration;
        var lobbedShot = false;
        var homingFired = true;
        if (projectile.Motion == ProjectileMotionKind.Homing)
        {
            // R147 P44 CATTAIL UpdateShooting 3237-3247: at mShootingCounter==19 (ShotTick31)
            // FindTargetZombie(row,PRIMARY) runs the Cattail all-row/flying-priority special
            // (not a row scan). Only a found target produces Fire(aZombie); a miss still lets
            // the already-started anim_shooting clip finish but has no Shot / throw cue.
            if (host.TryGetCattailTarget(actor, projectile.RangeFlags, out var homingTarget))
                host.SpawnHomingProjectileRequest(actor, projectile, x, y, actor.Row, homingTarget.Handle);
            else
                homingFired = false;
        }
        else if (projectile.Motion == ProjectileMotionKind.Lobbed && actor.GetComponent<ShooterComponent>() is { } lobbed)
        {
            // R52 Plant.cpp 4543 PlayFoley(THROW) runs BEFORE AddProjectile 4679 and its
            // ProjectileInitialize rotation RandRangeFloat (-0.08,-0.02) in LevelRuntime.Host.
            // The earlier order spawned (rotation draw) then cued (pitch/candidate draws) and
            // shifted every later shared-board RNG consumer. Cue first for LOBBED only.
            foreach (var cue in ShooterComponent.CuesFor(projectile))
                host.PlayCue(cue);
            // W5 P_33: Plant::UpdateShooting at counter==1 calls FindTargetZombie(mRow) and
            // Plant::Fire(aZombie) for the pult family; the arc is computed at this fire tick.
            lobbed.ReleaseLobbedShot(actor, host, x, y, projectile);
            lobbedShot = true;
        }
        else if (actor.PendingShotRangeFlags is { } pendingRangeFlags)
            host.SpawnProjectileRequest(actor, projectile, x, y, actor.Row, actor.LeftFacingShooter ? -1 : 1, pendingRangeFlags);
        else
            host.SpawnProjectileRequest(actor, projectile, x, y, actor.Row, actor.LeftFacingShooter ? -1 : 1);
        if (homingFired)
        {
            host.ReportActorEvent(new ActorEvent(
                ActorEventType.Shot, actor.Handle, actor.ActorId, 0, shotTick, (int)(shotFrame * 100f),
                0, x, y));
            if (!lobbedShot)
            {
                foreach (var cue in ShooterComponent.CuesFor(projectile))
                    host.PlayCue(cue);
            }
        }
        // r60 Plant::Fire seed 8 (Puff-shroom): AddPvzpParticle(originX+18, originY+13,
        // RENDER_LAYER_LAWN_MOWER row1, PARTICLE_PUFFSHROOM_MUZZLE); Scaredy-shroom uses
        // originX+27,originY+13 with the same particle. The offsets/z are data on ShootDefinition.
        if (shoot is { FireParticle.Length: > 0 })
        {
            var particleOriginX = shoot.OriginX ?? muzzleX;
            // Source computes muzzle particles after aOriginY -= 5, using the adjusted origin.
            var particleOriginY = (shoot.OriginY ?? muzzleY) + PlantFirePotOffsetY(actor, host);
            var fireParticleZIndex = shoot.FireParticleRowZSlot >= 0
                ? RowBandZ.At(actor.Row, shoot.FireParticleRowZSlot)
                : shoot.FireParticleZIndex;
            host.ReportActorEvent(new ActorEvent(ActorEventType.Particle, actor.Handle, actor.ActorId, 0,
                fireParticleZIndex, 0, 0, actor.X + particleOriginX + shoot.FireParticleOffsetX,
                actor.Y + particleOriginY + shoot.FireParticleOffsetY, 0, shoot.FireParticle));
        }
        actor.ShotReleasePending = false;
        // Only the animation that owed this release becomes idle. A new shot started
        // earlier in this same tick keeps ShotActive=true and its ShotTick=0.
        // A shooter with holdShotAfterRelease (Scaredy-shroom) stays in its shooting clip:
        // original UpdateShooting keeps mShootingCounter>0 until anim_shooting completes.
        var holdsShotClip = actor.GetComponent<ShooterComponent>()?.HoldsShotUntilClipEnd == true ||
                            actor.GetComponent<CactusComponent>()?.HoldsShotUntilClipEnd == true;
        if (actor.ShotGeneration == pendingGeneration && !holdsShotClip)
        {
            actor.ShotActive = false;
            // r57: body-layer shooting (Puff-shroom) finishes with PlayIdleAnim(def FPS) and
            // therefore returns to definition fps without a draw; head-layer shooters keep the
            // rolled body rate. (Scaredy holds its clip; its own sentinel path handles it.)
            PlantAnimationRates.OnBodyShootingClipCompleted(actor);
        }
        if (homingFired)
            actor.ShotsFired++;
    }

    public static void Remove(ActorInstance actor, IActorHost host)
    {
        if (actor.RemoveRequested)
            return;
        actor.RequestRemove();
        host.ReportActorEvent(new ActorEvent(
            ActorEventType.Removed, actor.Handle, actor.ActorId, 0, 0, actor.Row, 0, actor.X, actor.Y));
    }
}
