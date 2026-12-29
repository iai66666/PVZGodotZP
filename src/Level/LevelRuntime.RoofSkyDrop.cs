using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;

namespace PVZGodotZP.Level;

public sealed partial class LevelRuntime
{
    private readonly List<int> _skyDropDroppedHandles = new();
    private readonly List<int> _skyDropCarrierHandles = new();
    public IReadOnlyList<int> SkyDropDroppedHandles => _skyDropDroppedHandles;
    public IReadOnlyList<int> SkyDropCarrierHandles => _skyDropCarrierHandles;
    public int SkyDropSpawnedCount => _skyDropDroppedHandles.Count;
    /// <summary>R163: true once a roof sky-drop pass was skipped because the board Ice-shroom
    /// freeze counter was still > 0 (the same gate as SpawnZombiesFromPool 4740).</summary>
    public bool SkyDropCancelledByIce { get; private set; }
    public int SkyDropCancelledTick { get; private set; } = -1;

    private void ResetRoofSkyDropState()
    {
        _skyDropDroppedHandles.Clear();
        _skyDropCarrierHandles.Clear();
        SkyDropCancelledByIce = false;
        SkyDropCancelledTick = -1;
        ResetBungeeBlitzState();
    }

    /// <summary>
    /// W5: Board::SpawnZombiesFromSky (Board.cpp 4822-4858) for TerrainKind.Roof.
    /// PickGraveRisingZombieType order NORMAL/CONE(/PAIL only if allowed-startingLevel) uses the
    /// data-resolved Plan.PoolRiseZombies; the drop grid is x=4..8,y=0..4 weight10000 and every
    /// picked cell's weight becomes 1. Per drop: type pick draws, weighted cell pick,
    /// AddZombie(BUNGEE) (row pick + full Initialize RNG), AddZombie(dropped) (same), then
    /// BungeeDropZombie binds relation and overrides carrier/dropped positions.
    /// </summary>
    private void SpawnZombiesFromSky()
    {
        if (_boardIceTrapCounter > 0)
        {
            SkyDropCancelledByIce = true;
            SkyDropCancelledTick = BattleTick;
            GD.Print($"LEVEL sky drop cancelled by ice counter={_boardIceTrapCounter} tick={BattleTick} wave={_waveIndex}/{WaveCount}");
            return;
        }
        var spec = BungeeBlitzActive
            ? new RoofSkyDropSpec(Definition.BungeeBlitz!.FinalSkyCount, Definition.BungeeBlitz.FinalSkyPoints)
            // 1051 Board::InitLevel 1377 sets mLevel=0 in every non-adventure mode, so
            // SpawnZombiesFromSky 4919-4959 takes the else branch (count 3 / points 7) for a
            // Challenge roof level (Column / Pogo Party / FINAL_BOSS); never the inherited
            // adventure Index (e.g. 5-1 index 41 gave count 2).
            : RoofSkyDropRules.ForLevel(string.IsNullOrWhiteSpace(Plan.ChallengeModeId) ? Definition.Index : 0);
        var cells = RoofSkyDropRules.SetupBungeeDrop();
        var cellWeights = new int[cells.Length];
        for (var i = 0; i < cells.Length; i++) cellWeights[i] = cells[i].Weight;
        var count = Math.Min(spec.Count, cells.Length);
        if (count <= 0)
            return;
        var bungeeType = -1;
        foreach (var zombie in Data.Zombies)
        {
            if (string.Equals(zombie.Id, "BUNGEE_ZOMBIE", StringComparison.OrdinalIgnoreCase))
            {
                bungeeType = zombie.TypeIndex;
                break;
            }
        }
        if (bungeeType < 0 || !Bridge.TryGetActorIdForZombie(bungeeType, out var bungeeId))
            return;
        var candidates = IsSurvivalMode ? SurvivalRisingCandidates() : Plan.PoolRiseZombies;
        if (candidates.Count == 0)
        {
            GD.Print($"LEVEL sky drop no candidates levelIndex={Definition.Index} count={count}");
            return;
        }
        var scene = Bridge as ActorSceneBridge;
        var spawnedThisCall = 0;
        for (var i = 0; i < count; i++)
        {
            var typeWeights = new int[candidates.Count];
            for (var j = 0; j < candidates.Count; j++) typeWeights[j] = candidates[j].Weight;
            var typePick = RoofSkyDropRules.PickWeightedIndex(typeWeights, _rng);
            if (typePick < 0)
                break;
            var droppedType = candidates[typePick].TypeIndex;
            if (!Bridge.TryGetActorIdForZombie(droppedType, out var droppedId) || string.IsNullOrEmpty(droppedId))
                break;
            var cellPick = RoofSkyDropRules.PickWeightedIndex(cellWeights, _rng);
            if (cellPick < 0)
                break;
            cellWeights[cellPick] = 1;
            var col = cells[cellPick].X;
            var row = cells[cellPick].Y;
            // Board::AddZombie calls PickRowForNewZombie before AddZombieInRow for both zombies;
            // the row result is discarded by BungeeDropZombie's later SetRow.
            _ = _rowPicker.Pick(_rng, _waveIndex, WaveCount);
            var carrierHandle = SpawnZombieActor(new ActorSpawnRequest(bungeeId, 0f, GetRowYForRow(Plan, row), row,
                true, false, string.Empty, Array.Empty<string>(), RollInitializeSpawnX: true));
            if (carrierHandle.Id == 0)
                break;
            _skyDropCarrierHandles.Add(carrierHandle.Id);
            _ = _rowPicker.Pick(_rng, _waveIndex, WaveCount);
            var droppedHandle = SpawnZombieActor(new ActorSpawnRequest(droppedId, 0f, GetRowYForRow(Plan, row), row,
                true, false, string.Empty, Array.Empty<string>(), RollInitializeSpawnX: true));
            if (droppedHandle.Id == 0)
                break;
            if (scene is not null && scene.TryGetActorState(carrierHandle.Id) is { } carrier &&
                scene.TryGetActorState(droppedHandle.Id) is { } dropped)
            {
                BungeeComponent.BungeeDropZombie(carrier, dropped, col, row, scene);
                scene.ResyncSpawnedActorAfterStateOverride(carrierHandle.Id);
                scene.ResyncSpawnedActorAfterStateOverride(droppedHandle.Id);
            }
            _skyDropDroppedHandles.Add(droppedHandle.Id);
            spawnedThisCall++;
            GD.Print($"LEVEL sky drop type={droppedId}({droppedType}) carrier={carrierHandle.Id} dropped={droppedHandle.Id} " +
                     $"cell=({col},{row}) x={BoardGeometry.GridToPixelX(col)} count={count} points={spec.Points} tick={BattleTick}");
        }
        GD.Print($"LEVEL sky drop done tick={BattleTick} wave={_waveIndex}/{WaveCount} spawned={spawnedThisCall} " +
                 $"total={SkyDropSpawnedCount} levelIndex={Definition.Index} count={count} points={spec.Points}");
    }
}
