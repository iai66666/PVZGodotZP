using System;
using System.Collections.Generic;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;

namespace PVZGodotZP.Level;

/// <summary>
/// r65 generic grave-rise runtime shared by the two original entry points:
///  * normal night final wave: Board::SpawnZombieWave sets mRiseFromGraveCounter=200 only when
///    currentWave == numWaves-1; UpdateZombieSpawning decrements it (even after mCurrentWave
///    reaches mNumWaves) and at zero calls SpawnZombiesFromGraves -> one weighted NORMAL/CONE
///    per live gravestone with counter>=100, AddZombie (row pick + normal Initialize draws),
///    then RiseFromGrave (X=gridX-25, row=grave row, altitude -200, phaseCounter 150).
///  * Whack-a-Zombie: every wave/group zombie already calls RiseFromGrave and overrides the
///    phase counter to 50 before its speed roll (LevelRuntime.Whack.cs).
/// No level id/ordinal branch exists here; LevelPlan carries the weighted candidate data.
/// </summary>
public sealed partial class LevelRuntime
{
    private readonly Dictionary<int, int> _finalWaveRising = new();
    private readonly List<int> _finalWaveGraveSpawnedHandles = new();
    private readonly List<ParticleEffectState>[] _graveRiseFxByRow = CreateGraveRiseFxRows();
    // r94: SummonBackupDancer adds PARTICLE_DANCER_RISE during Bridge.Tick, which runs before
    // this tick's particle update. Queue until after AdvanceGraveRiseParticles so a freshly
    // spawned state has exactly one constructor Update (age 0) on its spawn tick, like a
    // system added from UpdateBattle after the particle phase.
    private readonly List<DancerRiseRequest> _pendingDancerRiseFx = new();
    private readonly record struct DancerRiseRequest(float CenterX, float CenterY, int Row, long Handle);
    private int _riseFromGraveCounter;
    private int _graveRiseParticleSpawnCount;
    private int _graveStoneParticleSpawnCount;
    private int _dancerRiseParticleSpawnCount;
    /// <summary>ParticleSystemDefinition key for 1051 PARTICLE_GRAVE_STONE_RISE (GridItem.cpp 429).</summary>
    public const string GraveStoneRiseParticleName = "grave_stone_rise";

    private static List<ParticleEffectState>[] CreateGraveRiseFxRows()
    {
        var rows = new List<ParticleEffectState>[BoardGeometry.MaxRows];
        for (var i = 0; i < rows.Length; i++)
            rows[i] = new List<ParticleEffectState>();
        return rows;
    }

    /// <summary>Original Board::mRiseFromGraveCounter (normal-night final wave only; 0 = idle).</summary>
    public int FinalWaveGraveRiseCountdown => _riseFromGraveCounter;
    /// <summary>Normal-night final-wave grave risers still counting down their 150-tick phase.</summary>
    public int FinalWaveRisingCount => _finalWaveRising.Count;
    /// <summary>Zombies spawned by SpawnZombiesFromGraves this battle (does not include normal wave zombies).</summary>
    public int FinalWaveGraveSpawnedTotal => _finalWaveGraveSpawnedHandles.Count;
    public IReadOnlyList<int> FinalWaveGraveSpawnedHandles => _finalWaveGraveSpawnedHandles;
    /// <summary>100 Hz particle systems created by grave rise (ZombieRise / WhackAZombieRise).</summary>
    public int GraveRiseParticleSystemsSpawned => _graveRiseParticleSpawnCount;
    /// <summary>r94 100 Hz PARTICLE_DANCER_RISE systems created by successful backup summons.</summary>
    public int DancerRiseParticleSystemsSpawned => _dancerRiseParticleSpawnCount;
    /// <summary>v1.0.28 100 Hz PARTICLE_GRAVE_STONE_RISE systems from GridItem::AddGraveStoneParticles.</summary>
    public int GraveStoneParticleSystemsSpawned => _graveStoneParticleSpawnCount;

    /// <summary>Active runtime-owned row particle systems for the grave-rise layer (100 Hz simulation):
    /// zombie_rise / whack_a_zombie_rise and r94 summoned-backup dancer_rise share this original
    /// RENDER_LAYER_PARTICLE row slot. GraveRiseParticleSystemsSpawned still counts only grave rise.</summary>
    public IReadOnlyList<ParticleEffectState> GraveRiseParticlesForRow(int row) =>
        row >= 0 && row < _graveRiseFxByRow.Length
            ? _graveRiseFxByRow[row]
            : Array.Empty<ParticleEffectState>();

    /// <summary>Per-battle reset; called before InitializeModeBattle (Whack's own reset follows).</summary>
    private void ResetGraveRiseRuntime()
    {
        _finalWaveRising.Clear();
        _finalWaveGraveSpawnedHandles.Clear();
        _riseFromGraveCounter = 0;
        _graveRiseParticleSpawnCount = 0;
        _graveStoneParticleSpawnCount = 0;
        _dancerRiseParticleSpawnCount = 0;
        _pendingDancerRiseFx.Clear();
        foreach (var row in _graveRiseFxByRow)
            row.Clear();
        _whackRising.Clear();
    }

    /// <summary>
    /// Original Zombie::RiseFromGrave non-pool branch: AddPvzpParticle(mPosX+60, mPosY+110,
    /// MakeRenderOrder(RENDER_LAYER_PARTICLE,row,0), PARTICLE_ZOMBIE_RISE or
    /// PARTICLE_WHACK_A_ZOMBIE_RISE). mPosY = Zombie::GetPosYBasedOnRow = board row Y - 30;
    /// r87 callers pass the final centre from BoardGeometry.GetZombieRiseParticleY (includes
    /// the source -30 and its high-ground branch; no terrain/roof cell is high ground, so
    /// that branch is false on the roof). state.Y's -40 actor snapshot is not used.
    /// </summary>
    private void SpawnGraveRiseParticles(string particleName, float particleX, float particleY, int row, int handle)
    {
        if (!ParticleCatalog.TryGet(particleName, out var definition))
        {
            GD.PushWarning($"LEVEL grave rise particle '{particleName}' missing from ParticleCatalog");
            return;
        }
        if (row < 0 || row >= _graveRiseFxByRow.Length)
            return;
        var seed = unchecked((uint)(BattleTick + 1) * 2654435761u ^ (uint)handle * 2246822519u ^
            (uint)_graveRiseParticleSpawnCount * 3266489917u ^ 0x47524156u);
        var state = new ParticleEffectState(definition, particleX, particleY, seed);
        _graveRiseFxByRow[row].Add(state);
        _graveRiseParticleSpawnCount++;
        GD.Print($"LEVEL grave rise particle system={particleName} row={row} handle={handle} " +
                 $"x={particleX:F1} y={particleY:F1} emitters={definition.Emitters.Count} live={state.LiveParticleCount}");
    }

    /// <summary>v1.0.28 GridItem::AddGraveStoneParticles (1051 GridItem.cpp 423-431):
    /// AddTodParticle(GridToPixelX(col)+14+celOffsetX, GridToPixelY(col,row)+78+celOffsetY,
    /// mRenderOrder+1, PARTICLE_GRAVE_STONE_RISE) then PlayFoley(FOLEY_DIRT_RISE, pitch 5).
    /// The original render order is GRAVE_STONE row +4 (below plants); this port steps the
    /// converted GraveStoneRise system in the existing per-row grave particle list drawn by
    /// RowBandZ.Particle(row) (same as zombie_rise/dancer_rise). Caller must pass a live grave.
    /// Only the Foley call uses the shared board RNG (pitch/guard/slot), as in the original.</summary>
    internal void AddGraveStoneParticles(GraveRuntime grave)
    {
        if (grave is null || !grave.IsAlive)
            return;
        var particleX = BoardGeometry.GridToPixelX(grave.Column) + 14f + grave.CelOffsetX;
        var particleY = BoardGeometry.GridToPixelY(grave.Column, grave.Row, Plan.Terrain) + 78f + grave.CelOffsetY;
        SpawnGraveStoneRiseParticles(grave.Row, particleX, particleY, grave.Column * 16 + grave.Row);
        Audio.PlayCue("dirt_rise"); // FOLEY_DIRT_RISE id 0x50, pitch 5
    }

    /// <summary>CutScene::AddGraveStoneParticles (1051 CutScene.cpp 1034-1044): one
    /// GridItem::AddGraveStoneParticles call for every live gravestone, in grid-item order.
    /// Used by the timed night reveal (CutScene.cpp 1246-1250) and by Crazy Dave message 406
    /// (CutScene.cpp 1690-1694).</summary>
    internal void AddGraveStoneParticlesForAllLiveGraves()
    {
        foreach (var grave in _graves)
        {
            if (grave.IsAlive)
                AddGraveStoneParticles(grave);
        }
    }

    private void SpawnGraveStoneRiseParticles(int row, float particleX, float particleY, int cellKey)
    {
        if (!ParticleCatalog.TryGet(GraveStoneRiseParticleName, out var definition))
        {
            GD.PushWarning($"LEVEL grave stone particle '{GraveStoneRiseParticleName}' missing from ParticleCatalog");
            return;
        }
        if (row < 0 || row >= _graveRiseFxByRow.Length)
            return;
        var seed = unchecked((uint)(BattleTick + 1) * 2246822519u ^ (uint)cellKey * 3266489917u ^
            (uint)_graveStoneParticleSpawnCount * 2654435761u ^ 0x47535253u);
        var state = new ParticleEffectState(definition, particleX, particleY, seed);
        _graveRiseFxByRow[row].Add(state);
        _graveStoneParticleSpawnCount++;
        GD.Print($"LEVEL grave stone particle system={GraveStoneRiseParticleName} col={cellKey / 16} row={row} " +
                 $"x={particleX:F1} y={particleY:F1} emitters={definition.Emitters.Count} live={state.LiveParticleCount} tick={BattleTick}");
    }

    /// <summary>Original Board::Update 100 Hz particle updates; new systems already ran their constructor Update.</summary>
    private void AdvanceGraveRiseParticles()
    {
        for (var row = 0; row < _graveRiseFxByRow.Length; row++)
        {
            var list = _graveRiseFxByRow[row];
            for (var i = list.Count - 1; i >= 0; i--)
            {
                var state = list[i];
                state.Step();
                if (state.Finished)
                    list.RemoveAt(i);
            }
        }
    }

    /// <summary>
    /// r94: Zombie::SummonBackupDancer success tail (PvZ-Portable Zombie.cpp:2838-2846):
    /// AddPvzpParticle(int(mPosX)+60, int(mPosY)+110, RENDER_LAYER_PARTICLE,row,0,
    /// PARTICLE_DANCER_RISE), then FOLEY_GRAVESTONE_RUMBLE (the component plays the cue).
    /// State.Y is the row-top-40 snapshot while source mPosY = GetPosYBasedOnRow(theRow), hence
    /// the shared GetZombieRiseParticleY helper (already includes the source -30 and the roof
    /// high-ground branch, which never fires because roof rows are PLANTROW_NORMAL) is the
    /// single correct ground/roof anchor. Calling does not touch board RNG.
    /// </summary>
    internal void RequestDancerRiseParticle(ActorInstance backup)
    {
        if (backup is null || !backup.IsZombie || backup.Row < 0 || backup.Row >= _graveRiseFxByRow.Length)
            return;
        var particleX = (float)MathF.Truncate(backup.X) + 60f;
        var particleY = BoardGeometry.GetZombieRiseParticleY(backup.X, backup.Row, Plan.Terrain);
        _pendingDancerRiseFx.Add(new DancerRiseRequest(particleX, particleY, backup.Row, backup.Handle));
    }

    /// <summary>Materialise the r94 summons queued during Bridge.Tick after this tick's particle step.</summary>
    private void FlushDancerRiseParticles()
    {
        if (_pendingDancerRiseFx.Count == 0)
            return;
        try
        {
            if (!ParticleCatalog.TryGet("dancer_rise", out var definition))
            {
                GD.PushWarning("LEVEL dancer rise particle 'dancer_rise' missing from ParticleCatalog");
                return;
            }
            foreach (var request in _pendingDancerRiseFx)
            {
                var seed = unchecked((uint)(BattleTick + 1) * 2654435761u ^
                    (uint)request.Handle * 2246822519u ^
                    (uint)_dancerRiseParticleSpawnCount * 3266489917u ^ 0x44524953u);
                var state = new ParticleEffectState(definition, request.CenterX, request.CenterY, seed);
                _graveRiseFxByRow[request.Row].Add(state);
                _dancerRiseParticleSpawnCount++;
                GD.Print($"LEVEL dancer rise particle system=dancer_rise row={request.Row} handle={request.Handle} " +
                         $"x={request.CenterX:F1} y={request.CenterY:F1} emitters={definition.Emitters.Count} live={state.LiveParticleCount}");
            }
        }
        finally
        {
            _pendingDancerRiseFx.Clear();
        }
    }

    /// <summary>
    /// Shared Zombie::Update rise countdown: decrement phaseCounter, interpolate altitude from
    /// mPhaseCounter (-200 clamped for >50 then linear to 0 over the last 50), clear walking
    /// block at zero. Dying/removed actors leave the rise list like the original dead-zombie skip.
    /// </summary>
    private void TickGraveRisers(Dictionary<int, int> rising)
    {
        if (rising.Count == 0)
            return;
        var scene = Bridge as ActorSceneBridge;
        List<int>? finished = null;
        foreach (var handle in rising.Keys.ToList())
        {
            var state = scene?.TryGetActorState(handle);
            if (state is null || !state.IsAlive)
            {
                (finished ??= new List<int>()).Add(handle);
                continue;
            }
            var stillRising = state.AdvanceGraveRise();
            if (!stillRising)
                (finished ??= new List<int>()).Add(handle);
            else
                rising[handle] = state.StateTimer;
        }
        if (finished is null)
            return;
        foreach (var handle in finished)
            rising.Remove(handle);
    }

    private void TickFinalWaveGraveRisers()
    {
        if (_finalWaveRising.Count > 0)
            TickGraveRisers(_finalWaveRising);
    }

    /// <summary>Zombie::RiseFromGrave + the normal-night caller defaults (phaseCounter stays 150).</summary>
    private void BeginFinalWaveGraveRise(int handle, float graveX, float graveY, int graveRow)
    {
        if (Bridge is ActorSceneBridge scene && scene.TryGetActorState(handle) is { } state)
        {
            state.X = graveX;
            // v1.2.2: RiseFromGrave mPosY=this->GetPosYBasedOnRow(theRow), including type offset.
            state.Y = graveY + state.RowYOffset;
            state.Row = graveRow;
            state.BeginGraveRise(GraveRiseRules.NormalPhaseTicks);
            scene.ResyncSpawnedActorAfterStateOverride(handle);
        }
        _finalWaveRising[handle] = GraveRiseRules.NormalPhaseTicks;
    }

    /// <summary>
    /// Board::SpawnZombiesFromGraves: iterate live gravestones in creation order; counter>=100
    /// only. For each: PickGraveRisingZombieType consumes one weighted board RNG draw;
    /// AddZombie consumes PickRowForNewZombie + normal variant/X/groan/speed rolls; then
    /// RiseFromGrave overrides X/row/Y/pose and plays gravestone_rumble + zombie_rise particle.
    /// </summary>
    private void SpawnZombiesFromGraves()
    {
        // Whack-a-Zombie overrides the spawner completely; normal night / fog boards only.
        if (WhackAZombieActive || _levelAwardActive)
            return;
        // W5: Board::SpawnZombiesFromGraves 4865-4868: StageHasRoof -> SpawnZombiesFromSky.
        if (Plan.Terrain == TerrainKind.Roof)
        {
            SpawnZombiesFromSky();
            return;
        }
        // Board::SpawnZombiesFromGraves 4869-4873: StageHasPool -> SpawnZombiesFromPool and
        // return. The pool pass is the source's final-wave three-zombie group and the one the
        // frozen pool water cancels (board IceTrapCounter > 0).
        if (BoardGeometry.HasPool(Plan.Terrain))
        {
            SpawnZombiesFromPool();
            return;
        }
        var candidates = IsSurvivalMode ? SurvivalRisingCandidates() : Plan.GraveRisingZombies;
        var weights = new int[candidates.Count];
        var spawnedThisCall = 0;
        foreach (var grave in _graves)
        {
            if (!grave.IsAlive || grave.Counter < GravePlacementRules.MaxRiseCounter)
                continue;
            for (var i = 0; i < candidates.Count; i++)
                weights[i] = candidates[i].Weight;
            var pick = WhackAZombieRules.PickWeightedIndex(weights, _rng);
            if (pick < 0)
                break;
            var typeIndex = candidates[pick].TypeIndex;
            if (!Bridge.TryGetActorIdForZombie(typeIndex, out var actorId))
                break;
            // Board::AddZombie -> PickRowForNewZombie: one smooth-picker draw, then the
            // normal Initialize rolls happen inside Bridge.Spawn. RiseFromGrave overrides
            // the row/position afterwards (the row pick draw is still required for RNG parity).
            var pickedRow = _rowPicker.Pick(_rng, _waveIndex, WaveCount);
            var graveX = BoardGeometry.GridToPixelX(grave.Column) - 25f;
            var graveY = GetRowYForRow(Plan, grave.Row, graveX);
            var handle = SpawnZombieActor(new ActorSpawnRequest(actorId, graveX, GetRowYForRow(Plan, pickedRow),
                pickedRow, true, false, string.Empty, Array.Empty<string>(), RollInitializeSpawnX: true));
            if (handle.Id == 0)
                break;
            Audio.PlayCue("gravestone_rumble");
            // r87: mPosY is Zombie::GetPosYBasedOnRow (board Y - 30), not Board::GetPosYBasedOnRow.
            // v1.2.2: special zombie types (POGO -16 / BALLOON -30) add their RowYOffset to
            // both the logical mPosY and RiseFromGrave's mPosY+110 particle origin.
            var riseOffset = (Bridge as ActorSceneBridge)?.TryGetActorState(handle.Id)?.RowYOffset ?? 0f;
            var particleY = BoardGeometry.GetZombieRiseParticleY(graveX, grave.Row, Plan.Terrain) + riseOffset;
            SpawnGraveRiseParticles("zombie_rise", graveX + 60f, particleY, grave.Row, handle.Id);
            BeginFinalWaveGraveRise(handle.Id, graveX, graveY, grave.Row);
            _finalWaveGraveSpawnedHandles.Add(handle.Id);
            spawnedThisCall++;
            GD.Print($"LEVEL grave rise spawn type={actorId}({typeIndex}) handle={handle.Id} col={grave.Column} row={grave.Row} " +
                     $"x={graveX:F1} y={graveY:F1} phase={GraveRiseRules.NormalPhaseTicks} pickedRow={pickedRow} tick={BattleTick}");
        }
        GD.Print($"LEVEL final wave grave rise tick={BattleTick} wave={_waveIndex}/{WaveCount} spawned={spawnedThisCall} " +
                 $"total={FinalWaveGraveSpawnedTotal} rising={_finalWaveRising.Count} graves={GraveCount} particles={GraveRiseParticleSystemsSpawned}");
    }
}
