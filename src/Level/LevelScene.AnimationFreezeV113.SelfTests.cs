using System;
using System.Linq;
using System.Reflection;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Presentation.Actors;
using PVZGodotZP.Presentation.Reanim;

namespace PVZGodotZP.Level;

/// <summary>
/// v1.1.3 V113 preview animation freeze selftests. 1051 Plant::Update (Plant.cpp 2880-2902)
/// and Zombie::Update (Zombie.cpp 4198-4215) only run UpdateAbilities/Animate/UpdateReanim
/// while the scene is SCENE_PLAYING (plus the Wall-nut Bowling intro / intro Boss). G01 held
/// the 100 Hz ActorSimulation for those actors; these checks cover the presentation layer:
/// the per-frame scene sync, Actor.SetAnimationsFrozen, ActorSprite's whole-owner freeze and
/// the tick-driven plant visual clock (sleeping Zzz reanim) while Actor.Tick still runs in
/// SCENE_LEVEL_INTRO. No production behaviour is changed by this file.</summary>
public partial class LevelScene
{
    private void RunAnimationFreezeV113SelfTests()
    {
        // 1) Pure 1051 doUpdate gate matrix (the same helper the per-frame sync uses).
        var gateOk =
            !ShouldFreezeActorPresentation(LevelPhase.Battle, false, true, 3, false, false, false) &&
            !ShouldFreezeActorPresentation(LevelPhase.Battle, false, false, -1, true, false, false) &&
            ShouldFreezeActorPresentation(LevelPhase.Intro, false, true, 0, false, false, false) &&
            ShouldFreezeActorPresentation(LevelPhase.Chooser, false, true, 3, false, false, false) &&
            ShouldFreezeActorPresentation(LevelPhase.LawnLay, false, true, 0, false, false, false) &&
            ShouldFreezeActorPresentation(LevelPhase.ReadySetPlant, false, true, 0, false, false, false) &&
            ShouldFreezeActorPresentation(LevelPhase.Won, false, true, 0, false, false, false) &&
            ShouldFreezeActorPresentation(LevelPhase.Chooser, false, false, -1, true, false, false) &&
            ShouldFreezeActorPresentation(LevelPhase.Won, false, false, -1, true, false, false) &&
            !ShouldFreezeActorPresentation(LevelPhase.Chooser, false, true, 0, false, false, true) &&
            !ShouldFreezeActorPresentation(LevelPhase.Intro, false, true, 0, false, false, true) &&
            !ShouldFreezeActorPresentation(LevelPhase.Intro, true, true, 3, false, false, false) &&
            !ShouldFreezeActorPresentation(LevelPhase.Chooser, true, false, -1, true, false, false) &&
            !ShouldFreezeActorPresentation(LevelPhase.Chooser, false, true, -1, false, false, false) &&
            !ShouldFreezeActorPresentation(LevelPhase.Intro, false, false, -1, true, true, false) &&
            !ShouldFreezeActorPresentation(LevelPhase.Won, false, false, -1, true, true, false);
        Check("v1.1.3 V113 1051 Plant::Update 2880-2902 / Zombie::Update 4198-4215: on-board actors frozen in Intro/Chooser/LawnLay/ReadySetPlant/Award, active in Battle; Wall-nut Bowling intro plants, the intro Boss, off-board plants and preview actors stay exempt",
            gateOk);

        // 2) ActorSprite freezes every ReanimPlayer it owns (body, head, companion, extra heads,
        //    shoot head, pumpkin back, blink, glow, balloon propeller, ...) including nested
        //    players; re-syncing with true catches a player attached while still frozen; false
        //    restores. Stub players suffice here (no animation definition needed).
        var sprite = new ReanimActorSprite();
        var bodyStub = new ReanimPlayer { Name = "BodyStub", AutoAdvance = true };
        var nestedStub = new ReanimPlayer { Name = "NestedPlayerStub", AutoAdvance = true };
        var lateStub = new ReanimPlayer { Name = "LateAttachedStub", AutoAdvance = true };
        bodyStub.AddChild(nestedStub);
        sprite.AddChild(bodyStub);
        sprite.SetAnimationsFrozen(true);
        var spriteFrozen = sprite.AnimationsFrozen && bodyStub.IsFrozen && nestedStub.IsFrozen;
        sprite.AddChild(lateStub);
        sprite.SetAnimationsFrozen(true);
        var spriteLateFrozen = lateStub.IsFrozen;
        sprite.SetAnimationsFrozen(false);
        var spriteThawed = !sprite.AnimationsFrozen && !bodyStub.IsFrozen && !nestedStub.IsFrozen && !lateStub.IsFrozen;
        Check("v1.1.3 V113 ActorSprite.SetAnimationsFrozen holds every owned ReanimPlayer (main layers and nested extras), re-syncs a late-attached player while frozen, and restores all cursors on false",
            spriteFrozen && spriteLateFrozen && spriteThawed);
        GD.Print($"V113 freeze sprite frozen={spriteFrozen} lateFrozen={spriteLateFrozen} thawed={spriteThawed}");
        sprite.Free();

        // 3) Actor.SetAnimationsFrozen also holds direct ReanimPlayer children of the actor
        //    (PlantActor's sleeping Zzz overlay is AddChild'ed to the actor, not the sprite).
        var bareActor = new PlantActor();
        var sleepStub = new ReanimPlayer { Name = "SleepStub", AutoAdvance = false };
        bareActor.AddChild(sleepStub);
        bareActor.SetAnimationsFrozen(true);
        var actorChildFrozen = bareActor.AnimationsFrozen && sleepStub.IsFrozen;
        var lateSleepStub = new ReanimPlayer { Name = "LateSleepStub", AutoAdvance = false };
        bareActor.AddChild(lateSleepStub);
        bareActor.SetAnimationsFrozen(true);
        var lateActorChildFrozen = lateSleepStub.IsFrozen;
        bareActor.SetAnimationsFrozen(false);
        var actorChildThawed = !bareActor.AnimationsFrozen && !sleepStub.IsFrozen && !lateSleepStub.IsFrozen;
        Check("v1.1.3 V113 Actor.SetAnimationsFrozen holds direct actor-level ReanimPlayer children (sleeping Zzz), re-syncs a late child while frozen, and thaws on false",
            actorChildFrozen && lateActorChildFrozen && actorChildThawed);
        GD.Print($"V113 freeze actorChild frozen={actorChildFrozen} lateFrozen={lateActorChildFrozen} thawed={actorChildThawed}");
        bareActor.Free();

        // 4) Live scene: real on-board sleeping plant actor in _entityLayer. The scene sync
        //    freezes it in Chooser/Won (sprite + sleep player frozen, cursor held through
        //    Actor.Tick and a direct OnSimulationTick call), keeps a preview plant running, and
        //    thaws in Battle where the tick-driven Zzz advances again.
        if (_runtime is null || _bridge is not ActorSceneBridge liveBridge || !liveBridge.RendersVisuals ||
            _assets.ReanimLibrary is null)
        {
            Check("v1.1.3 V113 live runtime / bridge / reanim library available for presentation freeze test", false);
            return;
        }
        var sync = typeof(LevelScene).GetMethod("SyncActorAnimationFreeze", BindingFlags.Instance | BindingFlags.NonPublic);
        if (sync is null)
        {
            Check("v1.1.3 V113 SyncActorAnimationFreeze hook found", false);
            return;
        }
        var catalog = ActorCatalog.LoadEmbedded();
        var sleepDef = catalog.Plants.FirstOrDefault(p => p.PlantSleep is not null);
        var previewDef = catalog.Plants.FirstOrDefault();
        if (sleepDef is null || previewDef is null || !ActorId.TryParse(sleepDef.Id, out var sleepId) ||
            !ActorId.TryParse(previewDef.Id, out var previewId))
        {
            Check("v1.1.3 V113 sleeping plant + preview plant definitions resolvable", false);
            return;
        }
        var originalPhase = _runtime.Phase;
        Actor? actor = null;
        Actor? preview = null;
        try
        {
            var fakeHost = new InterpreterSelfTestHost(0x113F01u);
            var gridX = BoardGeometry.GridToPixelX(1);
            var gridY = BoardGeometry.GridToPixelY(1, 2, _runtime.Plan.Terrain);
            actor = Actor.Spawn(sleepId, catalog, _assets.ReanimLibrary!, gridX, gridY, 2, column: 1,
                aiEnabled: true, isPreview: false, host: fakeHost, parent: _entityLayer);
            preview = Actor.Spawn(previewId, catalog, _assets.ReanimLibrary!, BoardGeometry.GridToPixelX(0),
                BoardGeometry.GridToPixelY(0, 0, _runtime.Plan.Terrain), 0, column: 0,
                aiEnabled: false, isPreview: true, host: fakeHost, parent: _entityLayer);
            InterpreterSetBacking(_runtime, "Phase", LevelPhase.Battle);
            sync.Invoke(this, null);
            actor.SyncVisualFrame();
            var sleepField = typeof(PlantActor).GetField("_sleepPlayer", BindingFlags.Instance | BindingFlags.NonPublic);
            var onSimulationTick = typeof(PlantActor).GetMethod("OnSimulationTick", BindingFlags.Instance | BindingFlags.NonPublic);
            var sleepPlayer = sleepField?.GetValue(actor) as ReanimPlayer;
            if (sleepPlayer is null || onSimulationTick is null || actor.Sprite?.Body is null)
            {
                Check("v1.1.3 V113 live sleeping plant has Body + tick-driven SleepReanimation", false);
                return;
            }
            var cursor0 = sleepPlayer.Cursor;
            var headFrozenExpected = actor.Sprite.Head is null;
            // Chooser (terminal repick preview): freeze everything owned by the actor.
            InterpreterSetBacking(_runtime, "Phase", LevelPhase.Chooser);
            sync.Invoke(this, null);
            var chooserFrozen = actor.AnimationsFrozen && actor.Sprite.AnimationsFrozen &&
                actor.Sprite.Body.IsFrozen && sleepPlayer.IsFrozen && (headFrozenExpected || actor.Sprite.Head!.IsFrozen);
            var previewRunning = !preview.AnimationsFrozen && preview.Sprite is not null &&
                (preview.Sprite.Body is null || !preview.Sprite.Body.IsFrozen) && preview.Sprite.AnimationsFrozen == false;
            sleepPlayer.Advance(0.5f);
            for (var i = 0; i < 6; i++) actor.Tick(liveBridge);
            for (var i = 0; i < 6; i++) onSimulationTick.Invoke(actor, null);
            var chooserHeld = MathF.Abs(sleepPlayer.Cursor - cursor0) < 1e-6f;
            Check("v1.1.3 V113 Phase.Chooser: scene sync freezes the on-board plant (Actor, sprite, Body/Head, sleeping Zzz player); Actor.Tick + OnSimulationTick no longer advance the tick-driven Zzz cursor; the preview plant keeps animating",
                chooserFrozen && previewRunning && chooserHeld);
            GD.Print($"V113 freeze chooser frozen={chooserFrozen} previewRunning={previewRunning} zzzCursor {cursor0:F4}->{sleepPlayer.Cursor:F4} held={chooserHeld}");

            // Award (SCENE_AWARD) also does not run Plant::Update 2880-2902 for on-board plants.
            InterpreterSetBacking(_runtime, "Phase", LevelPhase.Won);
            sync.Invoke(this, null);
            var wonFrozen = actor.AnimationsFrozen && actor.Sprite.AnimationsFrozen && sleepPlayer.IsFrozen;
            for (var i = 0; i < 4; i++) onSimulationTick.Invoke(actor, null);
            var wonHeld = MathF.Abs(sleepPlayer.Cursor - cursor0) < 1e-6f;
            Check("v1.1.3 V113 Phase.Won (1051 SCENE_AWARD): on-board plant presentation stays frozen and its tick-driven Zzz cursor holds",
                wonFrozen && wonHeld);
            GD.Print($"V113 freeze won frozen={wonFrozen} held={wonHeld} zzzCursor={sleepPlayer.Cursor:F4}");

            // First Battle frame: everything thaws and the 100 Hz tick-driven Zzz resumes.
            InterpreterSetBacking(_runtime, "Phase", LevelPhase.Battle);
            sync.Invoke(this, null);
            for (var i = 0; i < 6; i++) onSimulationTick.Invoke(actor, null);
            var battleThawed = !actor.AnimationsFrozen && !actor.Sprite.AnimationsFrozen &&
                !actor.Sprite.Body.IsFrozen && !sleepPlayer.IsFrozen;
            var battleResumed = MathF.Abs(sleepPlayer.Cursor - cursor0) > 1e-6f;
            Check("v1.1.3 V113 Phase.Battle: scene sync thaws the plant (Actor/sprite/Body/sleep player) and the tick-driven Zzz advances again",
                battleThawed && battleResumed);
            GD.Print($"V113 freeze battle thawed={battleThawed} zzzCursor {cursor0:F4}->{sleepPlayer.Cursor:F4} advanced={battleResumed}");
        }
        finally
        {
            foreach (var fixture in new[] { actor, preview })
            {
                if (fixture is null || !GodotObject.IsInstanceValid(fixture))
                    continue;
                fixture.GetParent()?.RemoveChild(fixture);
                fixture.Free();
            }
            InterpreterSetBacking(_runtime, "Phase", originalPhase);
            sync.Invoke(this, null);
        }
    }
}
