using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Simulation;

namespace PVZGodotZP.Level;

/// <summary>R154 B: controlled intro-prelude mode on the REAL LevelRuntime. It uses the
/// ordinary 3-1 pool plan/Bridge/ActorSimulation/update-projectiles; only waves, rewards,
/// natural sun and loss/progress are gated out. Fixed Intro10 actors and the 100 pre-updates
/// are driven through this runtime, never through a private projectile simulation.</summary>
public sealed partial class LevelRuntime
{
    private bool _intro10Diorama;
    private readonly List<ActorSceneHandle> _intro10Handles = new();
    public bool IsIntro10Diorama => _intro10Diorama;
    public IReadOnlyList<ActorSceneHandle> Intro10Handles => _intro10Handles;
    public int Intro10PreUpdateTicks { get; private set; }
    public int Intro10ConfiguredPlants { get; private set; }
    public int Intro10ConfiguredZombies { get; private set; }
    public int Intro10Hits { get; private set; }
    public int Intro10DamageEvents { get; private set; }

    public void PrepareIntro10Diorama(Intro10Definition data)
    {
        if (_intro10Diorama) return;
        Phase = LevelPhase.Battle;
        // Remove constructor-generated normal street previews; the fixed prelude owns the board.
        // Remove only the constructor's street previews; Bridge.Clear also nulls its host/layer
        // and is meant for teardown, not for reusing the real runtime bridge for fixed actors.
        if (Bridge is ActorSceneBridge previews)
            foreach (var preview in _previewHandles.ToArray()) previews.Remove(preview);
        _previewHandles.Clear(); _previewRemoved = true;
        _projectileRequests.Clear(); _actorEvents.Clear();
        _intro10Handles.Clear(); _plantHandles.Clear(); _intro10Diorama = true;
        BattleTick = 0; TimelineTick = 0;
        Intro10PreUpdateTicks = 0; Intro10Hits = 0; Intro10DamageEvents = 0;
        foreach (var plant in data.Plants)
        {
            var x = BoardGeometry.GridToPixelX(plant.GridX);
            var y = BoardGeometry.GridToPixelY(0, plant.GridY, Plan.Terrain);
            var h = Bridge.Spawn(new ActorSpawnRequest(plant.ActorId, x, y, plant.GridY, true, false, string.Empty, Array.Empty<string>()));
            if (h.Id != 0)
            {
                _intro10Handles.Add(h);
                // R160: the shared runtime's basketball-hit flash/umbrella lookup reads the
                // ordinary player-plant list; the fixed diorama's plants are real plants too.
                _plantHandles.Add(h);
                Intro10ConfiguredPlants++;
            }
        }
        foreach (var zombie in data.Zombies)
        {
            var y = BoardGeometry.GetZombiePosYBasedOnRow(zombie.X, zombie.Row, Plan.Terrain);
            var h = Bridge.Spawn(new ActorSpawnRequest(zombie.ActorId, zombie.X, y, zombie.Row, true, false, string.Empty, Array.Empty<string>()));
            if (h.Id != 0) { _intro10Handles.Add(h); Intro10ConfiguredZombies++; }
        }
        GD.Print($"INTRO10 REALRUNTIME prepared terrain={Plan.Terrain} plants={Intro10ConfiguredPlants}/{data.Plants.Count} zombies={Intro10ConfiguredZombies}/{data.Zombies.Count} bridge={Bridge.Name} preUpdateRequested={data.Intro.PreUpdateTicks}");
        for (var i = 0; i < data.Intro.PreUpdateTicks; i++) { Step(); Intro10PreUpdateTicks++; }
        DrainIntro10Events();
        GD.Print($"INTRO10 REALRUNTIME preUpdate done={Intro10PreUpdateTicks} tick={Tick} active={(Bridge as ActorSceneBridge)?.ActiveCount ?? 0} shots={ProjectileRequests.Count} hits={Intro10Hits} damage={Intro10DamageEvents}");
    }

    private void DrainIntro10Events()
    {
        for (var i = 0; i < _actorEvents.Count; i++)
        {
            if (string.Equals(_actorEvents[i].Kind, "Damaged", StringComparison.Ordinal)) { Intro10Hits++; Intro10DamageEvents++; }
        }
        GD.Print($"INTRO10 REALRUNTIME events drained hits={Intro10Hits} damage={Intro10DamageEvents}");
        _actorEvents.Clear();
    }

    // Real UpdateGameObjects / effect systems / projectile collision & damage path. Only
    // spawner/progression work is omitted; no motion, collision, hit test or damage is copied.
    private void StepIntro10Diorama()
    {
        BattleTick++;
        // R160 parity: follow LevelRuntime.UpdateBattle / Step's effect-order for every
        // visual system that can hold live state on the 1-0 pool board. Wave/reward/loss/
        // sky-sun-spawn remain gated (original GAMEMODE_INTRO also skips wave+sky spawning).
        AdvancePoolSparkly();
        AdvanceCraters();
        AdvanceIce();
        AdvanceFwoosh();
        AdvanceCobCannonTargeting();
        // R159: normal UpdateBattle calls AdvanceFireImpacts() before the effect systems.
        // Without it the Intro10 diorama created FireImpactEffect states (AnimTime=.25) but
        // never advanced them: REANIM_JALAPENO_FIRE froze on its first frame forever and
        // never retired (dozens of static flame sprites on screen). Advance once per real
        // 100Hz Step exactly like LevelScene; SyncFireImpactNodes then seeks the live cursor.
        AdvanceFireImpacts();
        AdvanceSplashEffects();
        // R160: sunflowers on the fixed board really produce suns; animate the existing sun
        // tokens exactly like UpdateBattle (UpdateSunSpawning's sky roll is INTRO-gated in
        // source and stays out of this path). Money coins drop from real zombie loot.
        AdvanceSunTokens();
        UpdateCoins();
        if (_coinBankFadeTicks > 0) _coinBankFadeTicks--;
        _plantingParticles.Advance(); AdvancePoolPlantingParticles();
        AdvanceProjectileParticles(); AdvanceGraveRiseParticles();
        AdvanceProjectileTrails();
        UpdateProjectiles();
        // ActorEvents are reports from the same real bridge event stream used by LevelScene.
        for (var i = 0; i < _actorEvents.Count; i++) if (string.Equals(_actorEvents[i].Kind, "Damaged", StringComparison.Ordinal)) { Intro10Hits++; Intro10DamageEvents++; }
        _actorEvents.Clear();
    }
}
