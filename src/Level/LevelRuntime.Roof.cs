using Godot;
using PVZGodotZP.Actors;
using PVZGodotZP.Core;

namespace PVZGodotZP.Level;

public sealed partial class LevelRuntime
{
    /// <summary>Number of pre-placed FlowerPots created by the most recent battle init.</summary>
    public int RoofFlowerPotsPlaced { get; private set; }

    /// <summary>
    /// W5 M1: CutScene::AddFlowerPots (1036-1070) via the M0 FlowerPotRules cell table.
    /// Called through the one-shot CutScene::PlaceLawnItems path (with PlaceRake), when the
    /// original pan-left/preview begins — not at battle initialization. Only on TerrainKind.Roof,
    /// so no old level RNG stream changes. Each pot is a real NewPlant: Bridge.Spawn runs
    /// PlantInitialize's body-rate/blink rolls and its Pot reanim; AddFlowerPots is silent.
    /// </summary>
    private void PlaceRoofFlowerPots()
    {
        RoofFlowerPotsPlaced = 0;
        if (Plan.Terrain != TerrainKind.Roof)
            return;
        var potPlant = Data.GetPlant("FLOWER_POT");
        if (!Bridge.TryGetActorIdForSeed(potPlant.SeedIndex, out var actorId) || string.IsNullOrEmpty(actorId))
            return;
        // CutScene::AddFlowerPots 1036-1058 runs with mBoard->mLevel == 0 in every Challenge
        // mode (Board::InitLevel: mLevel = IsAdventureMode() ? profile level : 0), so the
        // adventure 41/42/43..50 column branches do not apply. Column Like You See 'Em then
        // takes the explicit COLUMN branch = 8 columns (40 pots); other roof mini-games use
        // the StageHasRoof fallback = 3 columns. Adventure levels keep their inherited index.
        var sourceLevel = string.IsNullOrWhiteSpace(Plan.ChallengeModeId) ? Definition.Index : 0;
        var cells = FlowerPotRules.PreplacedRoofCells(sourceLevel, columnChallenge: ColumnLikeActive, stageHasRoof: true);
        foreach (var (gridX, gridY) in cells)
        {
            var x = BoardGeometry.GridToPixelX(gridX);
            var y = BoardGeometry.GridToPixelY(gridX, gridY, Plan.Terrain);
            var handle = Bridge.Spawn(new ActorSpawnRequest(actorId, x, y, gridY, true, false,
                string.Empty, Array.Empty<string>()));
            if (handle.Id == 0)
                continue;
            _plantHandles.Add(handle);
            RoofFlowerPotsPlaced++;
            GD.Print($"LEVEL preplaced flowerpot id={actorId} cell=({gridX},{gridY}) x={x} y={y} handle={handle.Id}");
        }
        GD.Print($"LEVEL preplaced flowerpots count={RoofFlowerPotsPlaced} levelIndex={Definition.Index}");
    }
}
