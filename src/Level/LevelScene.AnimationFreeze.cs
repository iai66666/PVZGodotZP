using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Presentation.Actors;

namespace PVZGodotZP.Level;

/// <summary>
/// v1.1.3 V113: presentation-layer freeze for on-board actors outside SCENE_PLAYING.
/// 1051 Plant::Update (Plant.cpp 2880-2902) runs UpdateAbilities/Animate/UpdateReanim only
/// while the scene is SCENE_PLAYING (plus the Wall-nut Bowling LEVEL_INTRO, Zen Garden and
/// upsell board exceptions), and Zombie::Update (Zombie.cpp 4198-4215) only while
/// SCENE_PLAYING (plus the intro Boss and the winner zombie). G01 froze the 100 Hz
/// ActorSimulation for exactly these actors, but the presentation clocks kept running:
/// ReanimPlayer.AutoAdvance advanced Body/Head/Companion per rendered frame and Actor._Process
/// kept calling SyncVisualFrame. This mirrors the G01 gate on the presentation side so the
/// lawn is visually still through the seed chooser / survival repick preview (and the award
/// screen), then resumes on the first Battle frame with every cursor preserved.
/// </summary>
public partial class LevelScene
{
    /// <summary>
    /// Apply the 1051 doUpdate actor gate to every live field actor (called once per scene
    /// frame right after AdvanceRuntime, before child Actor._Process runs). Exceptions kept
    /// from the source/G01: off-board preview actors (street cutscene, seed chooser preview),
    /// the Wall-nut Bowling level intro, the intro Boss; the house-entry loss cutscene keeps
    /// its own freeze (EnsureHouseEntryAnimationsFrozen) and the winner animation.
    /// </summary>
    private void SyncActorAnimationFreeze()
    {
        if (_runtime is null)
            return;
        var phase = _runtime.Phase;
        if (phase == LevelPhase.Lost || _runtime.HouseEntryActive || _houseAnimationsFrozen)
            return;
        var wallnutBowling = _runtime.WallnutBowlingActive;
        foreach (var child in _entityLayer.GetChildren())
        {
            if (child is not Actor actor || !GodotObject.IsInstanceValid(actor))
                continue;
            var state = actor.State;
            if (state is null)
                continue;
            var frozen = ShouldFreezeActorPresentation(phase, state.IsPreview, state.IsPlant,
                state.PlantCellColumn, state.IsZombie, state.IsBossZombie, wallnutBowling);
            actor.SetAnimationsFrozen(frozen);
        }
    }

    /// <summary>
    /// Pure form of the 1051 doUpdate gate used for both the per-frame sync and the
    /// V113 selftests. Mirrors ActorSimulation.Step's G01 gate exactly:
    ///  - Plant::Update 2883-2890: on-board plant updates only in SCENE_PLAYING; the
    ///    Wall-nut Bowling LEVEL_INTRO is the one port-relevant exception (Zen Garden /
    ///    upsell board do not exist as level scenes here); off-board plants always update.
    ///  - Zombie::Update 4203-4213: on-board non-boss zombie updates only in SCENE_PLAYING;
    ///    the Boss is the intro exception; off-board preview zombies always update.
    /// Port Phase.Battle is SCENE_PLAYING; Intro/Chooser/LawnLay/ReadySetPlant are
    /// SCENE_LEVEL_INTRO and Won is SCENE_AWARD (SCENE_ZOMBIES_WON / Lost is handled by the
    /// house-entry cutscene's own freeze and never reaches this function).
    /// </summary>
    internal static bool ShouldFreezeActorPresentation(
        LevelPhase phase, bool isPreview, bool isPlant, int plantCellColumn,
        bool isZombie, bool isBossZombie, bool wallnutBowling)
    {
        if (isPreview || phase == LevelPhase.Battle)
            return false;
        if (isPlant)
            return plantCellColumn >= 0 && !wallnutBowling;
        return isZombie && !isBossZombie;
    }
}
