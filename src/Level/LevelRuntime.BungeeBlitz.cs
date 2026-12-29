using System;
using System.Collections.Generic;
using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;

namespace PVZGodotZP.Level;

public sealed partial class LevelRuntime
{
    private readonly List<int> _bungeeDropCarrierHandles = new();
    private readonly List<int> _bungeeDropDroppedHandles = new();
    public bool BungeeBlitzActive => Definition.BungeeBlitz is { Enabled: true };
    public IReadOnlyList<int> BungeeDropCarrierHandles => _bungeeDropCarrierHandles;
    public IReadOnlyList<int> BungeeDropDroppedHandles => _bungeeDropDroppedHandles;
    public int BungeeDropSpawnedCount => _bungeeDropDroppedHandles.Count;
    public int BungeeBlitzDirectBungeeCount { get; private set; }

    private void ResetBungeeBlitzState()
    {
        _bungeeDropCarrierHandles.Clear();
        _bungeeDropDroppedHandles.Clear();
        BungeeBlitzDirectBungeeCount = 0;
    }

    /// <summary>W5 M5 Board::SpawnZombieWave 4926-4945 BungeeBlitz branch. A fresh
    /// 25-cell SetupBungeeDrop grid (x4..8,y0..4 weight10000; picked cell then becomes1) is
    /// built once for the wave. BUNGEE/ZAMBONI AddZombie directly; every other composed
    /// zombie picks a weighted cell, consumes AddZombie(BUNGEE) + AddZombie(dropped) row/variant/
    /// X/groan rolls via SpawnZombieActor, then BungeeDropZombie binds carrier/cargo/X/Y/row.</summary>
    private void SpawnBungeeBlitzWave(int waveIndex, IReadOnlyList<int> typeIndices, List<int> spawned, List<int> spawnedRows)
    {
        if (Definition.BungeeBlitz is not { Enabled: true } bb) return;
        var cells = RoofSkyDropRules.SetupBungeeDrop();
        var cellWeights = new int[cells.Length];
        for (var i = 0; i < cells.Length; i++) cellWeights[i] = cells[i].Weight;
        var carrierId = string.Empty;
        foreach (var z in Data.Zombies)
        {
            if (!string.Equals(z.Id, bb.CarrierZombieId, StringComparison.OrdinalIgnoreCase)) continue;
            if (!Bridge.TryGetActorIdForZombie(z.TypeIndex, out carrierId)) carrierId = string.Empty;
            break;
        }
        var scene = Bridge as ActorSceneBridge;
        var isFlagWave = _waveSchedule.IsFlagWave(waveIndex);
        foreach (var typeIndex in typeIndices)
        {
            if (!Bridge.TryGetActorIdForZombie(typeIndex, out var actorId)) continue;
            var hasDefinition = Bridge.TryGetActorDefinition(actorId, out var zombieDefinition);
            var isCarrier = hasDefinition && string.Equals(zombieDefinition.LegacyId, bb.CarrierZombieId, StringComparison.OrdinalIgnoreCase);
            var isZamboni = hasDefinition && zombieDefinition.HasComponent("zamboni");
            if (isCarrier || isZamboni)
            {
                var directRow = _rowPicker.Pick(_rng, waveIndex, WaveCount);
                var direct = SpawnZombieActor(new ActorSpawnRequest(actorId, 0f, GetRowYForRow(Plan, directRow), directRow,
                    true, false, string.Empty, Array.Empty<string>(), RollInitializeSpawnX: true, IsFlagWave: isFlagWave,
                    Staged: false, WaveEntranceFade: true));
                if (direct.Id != 0)
                {
                    spawned.Add(direct.Id); spawnedRows.Add(directRow);
                    if (isCarrier) BungeeBlitzDirectBungeeCount++;
                }
                continue;
            }
            var cellPick = RoofSkyDropRules.PickWeightedIndex(cellWeights, _rng);
            if (cellPick < 0) break;
            cellWeights[cellPick] = 1;
            var col = cells[cellPick].X; var row = cells[cellPick].Y;
            // Board::AddZombie(BUNGEE) and AddZombie(dropped): each calls PickRowForNewZombie;
            // the carrier/drop row is immediately overwritten by BungeeDropZombie below.
            _ = _rowPicker.Pick(_rng, waveIndex, WaveCount);
            var carrierHandle = SpawnZombieActor(new ActorSpawnRequest(carrierId, 0f, GetRowYForRow(Plan, row), row,
                true, false, string.Empty, Array.Empty<string>(), RollInitializeSpawnX: true, IsFlagWave: isFlagWave,
                Staged: false, WaveEntranceFade: true));
            if (carrierHandle.Id == 0) break;
            _bungeeDropCarrierHandles.Add(carrierHandle.Id);
            _ = _rowPicker.Pick(_rng, waveIndex, WaveCount);
            var droppedHandle = SpawnZombieActor(new ActorSpawnRequest(actorId, 0f, GetRowYForRow(Plan, row), row,
                true, false, string.Empty, Array.Empty<string>(), RollInitializeSpawnX: true, IsFlagWave: isFlagWave,
                Staged: false, WaveEntranceFade: true));
            if (droppedHandle.Id == 0) break;
            if (scene is not null && scene.TryGetActorState(carrierHandle.Id) is { } carrier &&
                scene.TryGetActorState(droppedHandle.Id) is { } dropped)
            {
                BungeeComponent.BungeeDropZombie(carrier, dropped, col, row, scene);
                scene.ResyncSpawnedActorAfterStateOverride(carrierHandle.Id);
                scene.ResyncSpawnedActorAfterStateOverride(droppedHandle.Id);
            }
            _bungeeDropDroppedHandles.Add(droppedHandle.Id);
            spawned.Add(droppedHandle.Id); spawnedRows.Add(row);
            GD.Print($"LEVEL bungee drop wave={waveIndex}/{WaveCount} type={actorId} carrier={carrierHandle.Id} dropped={droppedHandle.Id} cell=({col},{row}) tick={BattleTick}");
        }
        GD.Print($"LEVEL bungee blitz wave={waveIndex}/{WaveCount} composed={typeIndices.Count} dropped={spawned.Count} directBungee={BungeeBlitzDirectBungeeCount} carriers={_bungeeDropCarrierHandles.Count} tick={BattleTick}");
    }
}
