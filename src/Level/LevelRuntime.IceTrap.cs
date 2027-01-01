using System.Collections.Generic;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;

namespace PVZGodotZP.Level;

/// <summary>r118: board-level Ice-shroom pool freeze (GOTY Board::mIceTrapCounter) and the
/// final-wave pool-rising group (Board::SpawnZombiesFromGraves -> SpawnZombiesFromPool).
/// Source evidence (PvZ-Portable src/Lawn):
///  * Plant::IceZombies 4204-4225 sets mBoard->mIceTrapCounter = 300 once per Ice-shroom.
///  * Board::UpdateGame 5686-5697 decrements it after UpdateZombieSpawning, once per 100 Hz tick.
///  * Board::Update 5799-5803 only advances mPoolEffect->mPoolCounter while it is 0, so the
///    whole water mesh/caustic animation freezes for those 300 ticks.
///  * Zombie::CheckForPool 6947-6953: while it is >0 a zombie reaching a pool square gets
///    mIceTrapCounter = mBoard->mIceTrapCounter + ApplyChill(true) (not in pool, ice sprite).
///  * Board::SpawnZombiesFromPool 4738-4741 returns without spawning while it is >0: the
///    final-wave three pool risers are cancelled ("ice cancels coral").
///  * SpawnZombieWave 4969-4972 arms mRiseFromGraveCounter=200 on the last wave of every
///    non-continuous board (adventure included: 3-10's wave 30). UpdateZombieSpawning
///    5286-5293 counts it down and calls SpawnZombiesFromGraves (4865-4873: pool stage ->
///    SpawnZombiesFromPool and return).
/// No level id, actor id or seed is read here: the per-level aCount comes from PoolRise.Count
/// and the candidate weights from the generic zombie definitions (PoolRiseZombies).</summary>
public sealed partial class LevelRuntime
{
    private int _boardIceTrapCounter;
    private readonly List<int> _poolRiseSpawnedHandles = new();

    /// <summary>Original Board::mIceTrapCounter (pool freeze countdown; 0 = water liquid).</summary>
    public int IceTrapCounter => _boardIceTrapCounter;
    /// <summary>Zombies created by SpawnZombiesFromPool this battle (final-wave pool risers).</summary>
    public IReadOnlyList<int> PoolRiseSpawnedHandles => _poolRiseSpawnedHandles;
    public int PoolRiseSpawnedTotal => _poolRiseSpawnedHandles.Count;
    /// <summary>True once a pool-rise pass was skipped because the pool was still frozen.</summary>
    public bool PoolRiseCancelledByIce { get; private set; }
    public int PoolRiseCancelledTick { get; private set; } = -1;

    /// <summary>Plant::IceZombies: mBoard->mIceTrapCounter = ticks (300).</summary>
    internal void RequestBoardIceTrap(int ticks)
    {
        if (ticks > 0) _boardIceTrapCounter = ticks;
    }

    private void ResetIceTrapRuntime()
    {
        _boardIceTrapCounter = 0;
        _poolRiseSpawnedHandles.Clear();
        PoolRiseCancelledByIce = false;
        PoolRiseCancelledTick = -1;
    }

    /// <summary>Board::UpdateGame 5686-5697: if (mIceTrapCounter > 0) mIceTrapCounter--; at 0 the
    /// pool sparkly particle was re-enabled (this port has no persistent pool sparkly system).
    /// Called after UpdateWaves (UpdateZombieSpawning) in the same 100 Hz step.</summary>
    private void AdvanceBoardIceTrapCounter()
    {
        if (_boardIceTrapCounter > 0) _boardIceTrapCounter--;
    }

    /// <summary>Board::SpawnZombiesFromPool 4738-4791. Three equal-weight grids from pool cells
    /// x=5..8, y=2..3 sampled without replacement; each pick is followed by one weighted
    /// PickGraveRisingZombieType draw (NORMAL, CONE, PAIL order with data pickWeight), then
    /// AddZombieInRow(type, gridY, currentWave) which consumes the normal variant/x/groan/speed
    /// init draws, then RiseFromGrave (pool branch: altitude -150..-40 over 50 ticks, mInPool,
    /// StartWalkAnim(0) -> PickRandomSpeed only because the mInPool branch skips Rand(2)).</summary>
    private void SpawnZombiesFromPool()
    {
        if (_boardIceTrapCounter > 0)
        {
            PoolRiseCancelledByIce = true;
            PoolRiseCancelledTick = BattleTick;
            GD.Print($"LEVEL pool rise cancelled by ice counter={_boardIceTrapCounter} tick={BattleTick} wave={_waveIndex}/{WaveCount}");
            return;
        }
        var count = Plan.PoolRiseCount;
        var candidates = IsSurvivalMode ? SurvivalRisingCandidates() : Plan.PoolRiseZombies;
        if (count <= 0 || candidates.Count == 0)
            return;
        const int gridCount = 8;
        var gridWeights = new int[gridCount];
        var gridX = new int[gridCount];
        var gridY = new int[gridCount];
        var gi = 0;
        for (var x = 5; x < 9; x++)
            for (var y = 2; y <= 3; y++)
            {
                gridX[gi] = x; gridY[gi] = y; gridWeights[gi] = 10000; gi++;
            }
        var spawned = 0;
        for (var i = 0; i < count; i++)
        {
            var g = WhackAZombieRules.PickWeightedIndex(gridWeights, _rng);
            if (g < 0) break;
            gridWeights[g] = 0;
            var typeWeights = new int[candidates.Count];
            for (var j = 0; j < candidates.Count; j++) typeWeights[j] = candidates[j].Weight;
            var tp = WhackAZombieRules.PickWeightedIndex(typeWeights, _rng);
            if (tp < 0) break;
            var typeIndex = candidates[tp].TypeIndex;
            if (!Bridge.TryGetActorIdForZombie(typeIndex, out var actorId)) break;
            var row = gridY[g];
            var worldX = BoardGeometry.GridToPixelX(gridX[g]) - 25f;
            var worldY = GetRowYForRow(Plan, row, worldX);
            var handle = SpawnZombieActor(new ActorSpawnRequest(actorId, worldX, worldY, row, true, false,
                string.Empty, System.Array.Empty<string>(), RollInitializeSpawnX: true));
            if (handle.Id == 0) break;
            BeginPoolGraveRise(handle.Id, worldX, worldY, row);
            _poolRiseSpawnedHandles.Add(handle.Id);
            spawned++;
            GD.Print($"LEVEL pool rise spawn type={actorId}({typeIndex}) handle={handle.Id} col={gridX[g]} row={row} x={worldX:F1} y={worldY:F1} tick={BattleTick}");
        }
        GD.Print($"LEVEL pool rise tick={BattleTick} wave={_waveIndex}/{WaveCount} spawned={spawned} count={count} total={_poolRiseSpawnedHandles.Count}");
    }

    /// <summary>Zombie::RiseFromGrave pool branch 8204-8249 + StartWalkAnim(0): mInPool,
    /// phaseCounter 50, altitude -150. StartWalkAnim's mInPool branch calls PickRandomSpeed
    /// (range .23...37 for PHASE_RISING_FROM_GRAVE) and skips the Rand(2) walk variant roll.
    /// PoolSplash(false) = REANIM_SPLASH at +23,+78 (OverrideScale .8,.8) and
    /// PARTICLE_PLANTING_POOL at +60,+120 (r122: stand-in pool_splash particle removed).</summary>
    private void BeginPoolGraveRise(int handle, float worldX, float worldY, int row)
    {
        var riseY = worldY;
        if (Bridge is ActorSceneBridge scene && scene.TryGetActorState(handle) is { } state)
        {
            state.X = worldX;
            // v1.2.2: RiseFromGrave mPosY=this->GetPosYBasedOnRow(theRow) includes type offset.
            riseY = worldY + state.RowYOffset;
            state.Y = riseY;
            state.Row = row;
            state.BeginPoolGraveRise(GraveRiseRules.PoolRiseTicks);
            var speed = (float)(0.23 + _rng.NextFloatRange(0.37f - 0.23f));
            state.Speed = speed;
            state.ApplyPoolSwimGait();
            scene.ResyncSpawnedActorAfterStateOverride(handle);
        }
        _finalWaveRising[handle] = GraveRiseRules.PoolRiseTicks;
        // r118 residual-b B-01: Zombie::RiseFromGrave pool branch 8248 calls PoolSplash(false):
        // REANIM_SPLASH at (mX+23,mY+78) OverrideScale(.8,.8) + PLANTING_POOL at (mX+60,mY+120).
        RequestSplash(worldX + 23f, riseY + 78f, RowBandZ.ZombieLimb(row), 0.8f, 0.8f);
        // r122: the r118-b Splash reanimation replaces the old pool_splash particle stand-in.
        SpawnGraveRiseParticles("planting_pool", worldX + 60f, riseY + 120f, row, handle);
    }
}
