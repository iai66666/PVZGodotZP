using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Presentation.Actors;
using PVZGodotZP.Presentation.Reanim;

namespace PVZGodotZP.Level;

/// <summary>
/// v1.1.3 V113-cleanup: the single "finished round / restart" transient cleanup entry.
/// Source boundaries it mirrors:
///  - Board::InitSurvivalStage (1051 Board.cpp 1277-1304) / CutScene::StartLevelIntro: the next
///    round starts in SCENE_LEVEL_INTRO on a board that no longer runs the old battle; the port
///    must not keep the old round's in-flight shots, particle/trail systems, one-shot reanim
///    effects, or looping foley (dancer music etc.) into the repick cutscene / next battle.
///  - RESTART_LEVEL / LawnApp::PreNewGame: the old Board (and with it every particle/reanim/
///    audio it owned) is destroyed before the fresh board; a scene reload alone leaves the
///    autoload AudioDirector's SFX/persistent/foley voices alive.
/// It never clears gameplay state that survives a survival stage (plants, sun, coins, mowers,
/// graves, craters, card cooldowns) and never touches the new round's music or UI clicks.
/// </summary>
public sealed partial class LevelRuntime
{
    /// <summary>1051 Board.cpp 3857-3879: the 23 AdviceType values Board::Plant clears on a
    /// successful planting. Board::ClearAdvice 1999-2006 only clears when the requested type
    /// is ADVICE_NONE or equals the displayed mHelpIndex, so these specific hints never clear
    /// the survival stage-clear message (ADVICE_MORE_ZOMBIES, mHelpIndex ADVICE_NONE).</summary>
    private static readonly HashSet<string> PlantingHintAdviceKeys = new(StringComparer.OrdinalIgnoreCase)
    {
        "ADVICE_PLANTING_NEED_SLEEPING", "ADVICE_CANT_PLANT_THERE", "ADVICE_PLANTING_NEEDS_GROUND",
        "ADVICE_PLANT_NOT_ON_WATER", "ADVICE_PLANT_NOT_ON_CRATER", "ADVICE_PLANT_NOT_ON_GRAVE",
        "ADVICE_PLANT_NEED_POT", "ADVICE_PLANT_WRONG_ART_TYPE", "ADVICE_PLANT_ONLY_ON_LILYPAD",
        "ADVICE_PLANT_ONLY_ON_MAGNETSHROOM", "ADVICE_PLANT_ONLY_ON_FUMESHROOM", "ADVICE_PLANT_ONLY_ON_KERNELPULT",
        "ADVICE_PLANT_ONLY_ON_SUNFLOWER", "ADVICE_PLANT_ONLY_ON_SPIKEWEED", "ADVICE_PLANT_ONLY_ON_MELONPULT",
        "ADVICE_PLANT_ONLY_ON_REPEATERS", "ADVICE_PLANT_NOT_PASSED_LINE", "ADVICE_PLANT_GRAVEBUSTERS_ON_GRAVES",
        "ADVICE_PLANT_LILYPAD_ON_WATER", "ADVICE_PLANT_TANGLEKELP_ON_WATER", "ADVICE_PLANT_SEASHROOM_ON_WATER",
        "ADVICE_PLANT_POTATOE_MINE_ON_LILY", "ADVICE_SURVIVE_FLAGS",
    };

    /// <summary>True iff the currently displayed board advice is one of the planting-hint
    /// AdviceTypes Board::Plant 3857-3879 clears. The survival stage-clear MORE_ZOMBIES key,
    /// WAVE/TUTORIAL/other advice and the empty key all return false.</summary>
    public static bool IsPlantingHintAdviceKey(string key) =>
        !string.IsNullOrEmpty(key) && PlantingHintAdviceKeys.Contains(key);

    /// <summary>Number of ClearTransientEffectsAndAudio calls (diagnostics/selftests).</summary>
    public int TransientCleanupCount { get; private set; }
    /// <summary>One-line summary of the most recent ClearTransientEffectsAndAudio call.</summary>
    public string LastTransientCleanupSummary { get; private set; } = string.Empty;

    /// <summary>
    /// v1.1.3 V113-cleanup unified entry. Clears: every runtime-owned transient effect list
    /// (in-flight projectiles + projectile trails/impact particles, planting/pool planting
    /// particles, pool sparkle, zen pickup particles, splash effects, fwoosh, fire impacts,
    /// rain/storm effects, portal particles, scary-potter shatter, whack pows, beghouled
    /// screen flashes, queued dancer-rise particles, screen shake/flash), every transient
    /// presentation node under the FX layer (OneShotReanimEffect / ParticleEffectNode /
    /// LimbParticleNode / AshCorpseNode — leaving living actors intact), and every transient
    /// gameplay sound via LevelAudioBridge → AudioDirector (board foley bank + DefaultBank
    /// foley loops such as FOLEY_DANCER, SFX one-shots, persistent sample slots; music states
    /// and the UI click pool are not touched).
    /// Callers: AdvanceSurvivalStage / StartSurvivalStageBattleMusic (next stage boundaries)
    /// and LevelScene.RestartLevel (all pause/game-over/resume restart paths).
    /// </summary>
    public void ClearTransientEffectsAndAudio(string reason)
    {
        var projectiles = _projectiles.Count;
        var trails = _projectileTrails.Count;
        var rain = _rainEffects.Count;
        var nodes = ClearTransientPresentationNodes();

        _projectiles.Clear();
        _projectileRequests.Clear();
        ClearProjectileTrails();
        _projectileParticles.Clear();
        _plantingParticles.Clear();
        _poolPlantingParticles.Clear();
        _poolSparklyParticles.Clear();
        _zenPickupParticles.Clear();
        ClearSplashEffects();
        ClearFwoosh();
        ClearFireImpacts();
        _rainEffects.Clear();
        _portalParticles.Clear();
        _scaryPotterShatterParticles.Clear();
        _whackPows.Clear();
        _beghouledScreenFlashes.Clear();
        _puzzleScreenFlashes.Clear();
        _pendingDancerRiseFx.Clear();
        _screenFlashes.Clear();
        ResetScreenEffects();

        var audioStopped = Audio.ClearTransientGameplayAudio(reason);
        TransientCleanupCount++;
        LastTransientCleanupSummary = $"reason={reason} projectiles={projectiles} trails={trails} rain={rain} " +
            $"presentationNodes={nodes} audioVoicesStopped={audioStopped}";
        GD.Print($"LEVEL transient cleanup {LastTransientCleanupSummary}");
    }

    // ---------------------------------------------------------------------------------------
    // v1.2.6 v1126-puzzle-transitions: PARTICLE_SCREEN_FLASH at RENDER_LAYER_TOP.
    // 1051 PuzzleNextStageClear / SpawnLevelAward both call
    // AddTodParticle(BOARD_WIDTH/2, BOARD_HEIGHT/2, RENDER_LAYER_TOP, PARTICLE_SCREEN_FLASH).
    // The old shared _scaryPotterShatterParticles list is the RENDER_LAYER_GROUND VaseShatter
    // layer (ZIndex -5, below actors) and is not even drawn/advanced by IZ; screen flashes now
    // live in this dedicated list drawn by the top-level scene ParticleStateLayer with
    // IncludeFullscreenParticles=true (particleFlags 512) and advanced once per Battle tick by
    // the IZ / SP / SeeingStars / SlotMachine mode ticks.
    // ---------------------------------------------------------------------------------------
    private readonly List<ParticleEffectState> _puzzleScreenFlashes = new();
    public IReadOnlyList<ParticleEffectState> PuzzleScreenFlashes => _puzzleScreenFlashes;
    public int PuzzleScreenFlashSpawnCount { get; private set; }

    private void AdvancePuzzleScreenFlashes()
    {
        for (var i = _puzzleScreenFlashes.Count - 1; i >= 0; i--)
        {
            var state = _puzzleScreenFlashes[i];
            if (!state.HasPresentedFirstFrame) continue;
            state.Step();
            if (state.Finished) _puzzleScreenFlashes.RemoveAt(i);
        }
    }

    /// <summary>Challenge::PuzzleNextStageClear sweep (Challenge.cpp 4297-4350): every on-board
    /// zombie including dying/burned/corpse phases DieNoLoot() (no death animation, no loot, no
    /// RNG), every on-board plant Die() (port RequestRemove), then the presentation is removed
    /// immediately: every actor node (active + dying/corpse + staged/pending children still
    /// parented under the entity layer) is detached/QueueFree'd, bridge dying counters / pending
    /// spawn requests / staged actors / health labels are cleared, and every transient FX list +
    /// global sibling FX node (LimbParticle/AshCorpse/OneShotReanim/ParticleEffectNode) +
    /// transient gameplay sound is cleared through ClearTransientEffectsAndAudio. Never touches
    /// living next-stage state (coins, pots, brains, cards) and never consumes the shared RNG
    /// (ActorSimulation.DieNoLoot / RequestRemove only).</summary>
    private int ClearPuzzleTransitionActorsAndEffects(string reason)
    {
        var removed = 0;
        if (Bridge is IActorHost host && Bridge is IActorCombatBridge)
        {
            // Materialise the lists first: DieNoLoot reports Died events but never mutates the
            // bridge lists synchronously; defensive ToList keeps this stable.
            foreach (var zombie in host.ZombieInstances.ToList())
            {
                if (zombie is null || !zombie.IsZombie || zombie.RemoveRequested) continue;
                if (!(zombie.IsAlive || zombie.IsBobsledBurned || zombie.IsBurnedPhase || zombie.Phase == ActorPhase.Dying)) continue;
                ActorSimulation.DieNoLoot(zombie, host);
            }
            foreach (var plant in host.PlantInstances.ToList())
            {
                if (plant is null || !plant.IsPlant || plant.RemoveRequested) continue;
                plant.RequestRemove();
            }
        }
        if (Bridge is ActorSceneBridge scene)
        {
            // r163 v1.2.6 ActorSceneBridge.RemoveAllActorsForPuzzleStageClear: removes every
            // active/staged/pending/leftover actor node immediately (incl. dying/corpse/burned),
            // clears _dyingTicks/_requests/_pendingSummons/_stagedActors, actor caches, ground
            // shadow items and health overlay labels; no RNG/audio/event.
            removed = scene.RemoveAllActorsForPuzzleStageClear();
        }
        // Clears projectiles/trails/persistent particle systems, the ground VaseShatter list,
        // every global transient FX sibling node and transient gameplay audio (music untouched).
        ClearTransientEffectsAndAudio(reason);
        return removed;
    }

    private int ClearTransientPresentationNodes()
    {
        if (_entityLayerForFx is null || !GodotObject.IsInstanceValid(_entityLayerForFx))
            return 0;
        var removed = 0;
        foreach (var child in _entityLayerForFx.GetChildren())
        {
            if (IsTransientPresentationNode(child))
            {
                _entityLayerForFx.RemoveChild(child);
                child.QueueFree();
                removed++;
            }
        }
        return removed;
    }

    private static bool IsTransientPresentationNode(Node node) =>
        node is OneShotReanimEffect or ParticleEffectNode or LimbParticleNode or AshCorpseNode;
}
