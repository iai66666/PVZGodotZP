using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;
using PVZGodotZP.Presentation.Actors;

namespace PVZGodotZP.Level;

/// <summary>
/// v1.1.4 V114-cattail-preview: proof that an on-board Cattail never selects a target or fires
/// in seed-chooser previews / other non-SCENE_PLAYING phases. 1051 Plant::Update (2880-2902)
/// returns before UpdateAbilities unless the scene is SCENE_PLAYING (or the Wall-nut Bowling
/// intro). The port's Cattail offense lives in ShooterComponent.Tick -> HasLaunchTarget ->
/// host.TryGetCattailTarget (ShooterComponent.cs 140/223/244) and in ReleaseShot 1799; those
/// are reached only through ActorSimulation.Step. These checks count the calls directly with
/// a fake host and with the live ActorSceneBridge counter CattailTargetQueries.</summary>
public partial class LevelScene
{
    private sealed class CattailPreviewV114Host : IActorHost
    {
        public int Tick { get; set; }
        public bool IsNight => false;
        public Mt19937 Rng { get; }
        public bool BattlePhaseActive { get; set; } = true;
        public bool IsWallnutBowlingLevel { get; set; }
        public bool HasTarget { get; set; } = true;
        public ActorTarget Target { get; set; }
        public int CattailTargetQueries;
        public int ProjectileRequests;
        public int HomingProjectileRequests;
        public CattailPreviewV114Host(uint seed) { Rng = new Mt19937(seed); }
        public float GetRowY(int row) => 65f + row * 100f;
        public bool TryGetCattailTarget(ActorInstance actor, DamageRangeFlags flags, out ActorTarget target)
        {
            CattailTargetQueries++;
            if (!HasTarget) { target = default; return false; }
            target = Target;
            return true;
        }
        public bool TryGetZombieTarget(ActorInstance actor, out ActorTarget target) { target = default; return false; }
        public bool TryGetPlantTarget(ActorInstance actor, out ActorTarget target) { target = default; return false; }
        public void SpawnProjectileRequest(ActorInstance owner, ProjectileDefinition projectile, float x, float y, int row, int direction) => ProjectileRequests++;
        public void SpawnHomingProjectileRequest(ActorInstance owner, ProjectileDefinition projectile, float x, float y, int row, long targetHandle) => HomingProjectileRequests++;
        public void DamageRequest(ActorInstance source, ActorTarget target, int damage, DamageKind kind) { }
        public void ExplosionRequest(ActorInstance source, int damage, int radiusColumns, int radiusRows) { }
        public void SunRequest(ActorInstance source, int value, float x, float y) { }
        public void ChompRequest(ActorInstance source, ActorTarget target) { }
        public void ReportActorEvent(in ActorEvent evt) { }
        public void PlayCue(string cue) { }
    }

    private void RunCattailPreviewV114SelfTests()
    {
        var catalog = ActorCatalog.LoadEmbedded();
        var cattailDef = catalog.Plants.FirstOrDefault(d => d.LegacyId == "CATTAIL");
        if (cattailDef is null)
        {
            Check("v1.1.4 V114 CATTAIL actor definition exists", false);
            return;
        }

        // 1) Pure 100 Hz gate: a real on-board Cattail with a live target available to the host.
        var host = new CattailPreviewV114Host(0x114C01u)
        {
            BattlePhaseActive = false,
            HasTarget = true,
            Target = new ActorTarget(0x7A0001, new ActorId("Z_01"), 600f, 165f, 2, 200),
        };
        var cattail = ActorSimulation.Spawn(catalog, cattailDef, 0x114C001, 280f, 250f, 2, 3,
            aiEnabled: true, host: host);
        var cd0 = cattail.AttackCooldown;
        for (var i = 0; i < 240; i++) { host.Tick++; ActorSimulation.Step(cattail, host); }
        var frozenOk = host.CattailTargetQueries == 0 && host.ProjectileRequests == 0 &&
            host.HomingProjectileRequests == 0 && cattail.AttackCooldown == cd0 &&
            cattail.AgeTicks == 0 && !cattail.ShotActive;
        Check($"v1.1.4 V114 1051 Plant::Update 2880-2902 / G01 gate: on-board Cattail with a target available performs 0 TryGetCattailTarget queries and 0 shots across 240 non-Battle ticks; AttackCooldown/AgeTicks unchanged [queries={host.CattailTargetQueries} homing={host.HomingProjectileRequests} cd={cd0}->{cattail.AttackCooldown} age={cattail.AgeTicks}]",
            frozenOk); // details printed by V114 cattail preview gate line below
        GD.Print($"V114 cattail preview gate queries={host.CattailTargetQueries} homing={host.HomingProjectileRequests} cd={cd0}->{cattail.AttackCooldown} age={cattail.AgeTicks}");

        // 2) Battle control: the same actor resumes querying and fires a homing projectile.
        host.BattlePhaseActive = true;
        for (var i = 0; i < 900 && host.HomingProjectileRequests == 0; i++)
        {
            host.Tick++; ActorSimulation.Step(cattail, host);
        }
        var resumedOk = host.CattailTargetQueries > 0 && host.HomingProjectileRequests > 0 && cattail.AgeTicks > 0;
        Check($"v1.1.4 V114 Cattail control: in Battle the same actor queries TryGetCattailTarget again and releases its homing spike (no Cattail behaviour regression) [queries={host.CattailTargetQueries} homing={host.HomingProjectileRequests} age={cattail.AgeTicks} cd={cattail.AttackCooldown}]",
            resumedOk);
        GD.Print($"V114 cattail battle control queries={host.CattailTargetQueries} homing={host.HomingProjectileRequests} age={cattail.AgeTicks}");

        // 3) Live bridge/runtime: spawn a real Cattail and a real on-board zombie through the
        //    production bridge while Phase == Chooser; runtime.Step() 300 times (the real
        //    chooser branch only ticks preview actors) must make zero target queries and zero
        //    projectiles. Switching the phase to Battle resumes real Cattail target queries and
        //    real homing projectiles through the same bridge.
        if (_runtime is null || _bridge is not ActorSceneBridge liveBridge || !liveBridge.RendersVisuals)
        {
            Check("v1.1.4 V114 live bridge/runtime available for Cattail preview test", false);
            return;
        }
        var phase0 = _runtime.Phase;
        ActorSceneHandle cattailHandle = default;
        ActorSceneHandle zombieHandle = default;
        var spawnedCattail = false;
        var spawnedZombie = false;
        var projField = typeof(LevelRuntime).GetField("_projectiles", BindingFlags.Instance | BindingFlags.NonPublic);
        var projectileList = projField?.GetValue(_runtime) as List<BattleProjectile>;
        var projCount0 = projectileList?.Count ?? -1;
        try
        {
            var plantData = _runtime.Data.GetPlant("CATTAIL");
            if (plantData is null || !liveBridge.TryGetActorIdForSeed(plantData.SeedIndex, out var cattailActorId))
            {
                Check("v1.1.4 V114 live CATTAIL seed maps to an actor id", false);
                return;
            }
            InterpreterSetBacking(_runtime, "Phase", LevelPhase.Chooser);
            var q0 = liveBridge.CattailTargetQueries;
            var p0 = _runtime.Projectiles.Count;
            var x = BoardGeometry.GridToPixelX(3);
            var y = BoardGeometry.GridToPixelY(3, 2, _runtime.Plan.Terrain);
            cattailHandle = liveBridge.Spawn(new ActorSpawnRequest(cattailActorId, x, y, 2, true, false,
                string.Empty, Array.Empty<string>()));
            spawnedCattail = cattailHandle.Id != 0;
            zombieHandle = liveBridge.Spawn(new ActorSpawnRequest("Z_01", 660f, 165f, 1, true, false,
                string.Empty, Array.Empty<string>()));
            spawnedZombie = zombieHandle.Id != 0;
            var cattailState = liveBridge.TryGetActorState(cattailHandle.Id);
            var zombieState = liveBridge.TryGetActorState(zombieHandle.Id);
            if (cattailState is null || zombieState is null)
            {
                Check("v1.1.4 V114 live Cattail + zombie fixtures spawned", false);
                return;
            }
            var liveCd0 = cattailState.AttackCooldown;
            var liveAge0 = cattailState.AgeTicks;
            var zombieAge0 = zombieState.AgeTicks;
            for (var i = 0; i < 300; i++) _runtime.Step();
            var liveFrozenOk = liveBridge.CattailTargetQueries == q0 && _runtime.Projectiles.Count == p0 &&
                cattailState.AttackCooldown == liveCd0 && cattailState.AgeTicks == liveAge0 &&
                zombieState.AgeTicks == zombieAge0 && !cattailState.ShotActive && _runtime.Phase == LevelPhase.Chooser;
            Check($"v1.1.4 V114 live 1-1 Phase.Chooser: real on-board Cattail + real zombie on the lawn across 300 runtime.Step() -> bridge CattailTargetQueries unchanged (0), 0 projectiles, Cattail/zombie AttackCooldown/AgeTicks unchanged [queries {q0}->{liveBridge.CattailTargetQueries} projectiles {p0}->{_runtime.Projectiles.Count} cd={liveCd0}->{cattailState.AttackCooldown} age={liveAge0}->{cattailState.AgeTicks} zombieAge={zombieAge0}->{zombieState.AgeTicks}]",
                liveFrozenOk);
            GD.Print($"V114 cattail live chooser queries {q0}->{liveBridge.CattailTargetQueries} projectiles {p0}->{_runtime.Projectiles.Count} cd={liveCd0}->{cattailState.AttackCooldown} zombieAge {zombieAge0}->{zombieState.AgeTicks}");

            InterpreterSetBacking(_runtime, "Phase", LevelPhase.Battle);
            var qBattle0 = liveBridge.CattailTargetQueries;
            var bridgeTick = liveBridge.TickValue;
            for (var i = 0; i < 900 && _runtime.Projectiles.Count <= p0; i++) liveBridge.Tick(++bridgeTick);
            var liveResumedOk = liveBridge.CattailTargetQueries > qBattle0 && _runtime.Projectiles.Count > p0;
            Check($"v1.1.4 V114 live 1-1 control: with Phase.Battle the same Cattail queries the bridge again and its homing spike reaches the runtime projectile list (Cattail fires; resume path intact) [queries {qBattle0}->{liveBridge.CattailTargetQueries} projectiles {p0}->{_runtime.Projectiles.Count}]",
                liveResumedOk);
            GD.Print($"V114 cattail live battle queries {qBattle0}->{liveBridge.CattailTargetQueries} projectiles {p0}->{_runtime.Projectiles.Count}");
        }
        finally
        {
            if (spawnedZombie) liveBridge.Remove(zombieHandle);
            if (spawnedCattail) liveBridge.Remove(cattailHandle);
            if (projectileList is not null && projCount0 >= 0 && projectileList.Count > projCount0)
                projectileList.RemoveRange(projCount0, projectileList.Count - projCount0);
            InterpreterSetBacking(_runtime, "Phase", phase0);
        }
    }
}
