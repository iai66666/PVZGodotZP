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
    private int _riseFromGraveCounter;
    private int _graveRiseParticleSpawnCount;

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

    /// <summary>Active runtime-owned grave-rise particle systems for a row (100 Hz simulation).</summary>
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
        foreach (var row in _graveRiseFxByRow)
            row.Clear();
        _whackRising.Clear();
    }

    /// <summary>
    /// Original Zombie::RiseFromGrave non-pool branch: AddPvzpParticle(mPosX+60, mPosY+110,
    /// MakeRenderOrder(RENDER_LAYER_PARTICLE,row,0), PARTICLE_ZOMBIE_RISE or
    /// PARTICLE_WHACK_A_ZOMBIE_RISE). mPosY = Zombie::GetPosYBasedOnRow = board row Y - 30;
    /// r87 callers pass the final centre from BoardGeometry.GetZombieRiseParticleY (includes
    /// the original high-ground -30). state.Y's -40 actor snapshot is not used.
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
            state.Y = graveY;
            state.Row = graveRow;
            state.BeginGraveRise(GraveRiseRules.NormalPhaseTicks);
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
        var candidates = Plan.GraveRisingZombies;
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
            var graveY = GetRowYForRow(Plan, grave.Row);
            var handle = Bridge.Spawn(new ActorSpawnRequest(actorId, graveX, GetRowYForRow(Plan, pickedRow),
                pickedRow, true, false, string.Empty, Array.Empty<string>(), RollInitializeSpawnX: true));
            if (handle.Id == 0)
                break;
            Audio.PlayCue("gravestone_rumble");
            // r87: mPosY is Zombie::GetPosYBasedOnRow (board Y - 30), not Board::GetPosYBasedOnRow.
            var particleY = BoardGeometry.GetZombieRiseParticleY(graveX, grave.Row, Plan.Terrain);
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
